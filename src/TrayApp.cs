using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorTemp
{
    public class TrayApp : ApplicationContext
    {
        readonly Config cfg = Config.Load();
        readonly HpBios bios;
        readonly Sensors sensors;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly PowerWindow power;
        readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();
        readonly System.Threading.Timer workTimer;
        readonly object sync = new object();

        List<Reading> readings = new List<Reading>();
        int cycleIndex, cycleTick;
        IntPtr lastIconHandle = IntPtr.Zero;

        // estado
        bool? lidOpen = null;
        bool btTurnedOffByUs;
        bool wokeWithLidClosed; DateTime wokeAt;
        int overTempSecs;
        bool boosting, maxFanSetByUs;
        DateTime lastFanSend = DateTime.MinValue;
        string lastFanMode = null;
        FormSensores formSensores;
        TaskbarWidget widget;
        readonly NetSpeed net = new NetSpeed();
        BatteryInfo bat = new BatteryInfo();
        volatile bool quitRequested;
        BtDevices bt;   // dispositivos Bluetooth emparejados: conexión y batería (ver BtDevices.cs)
        // dispositivos conectados con % conocido (para la rotación de la fila 1 cuando no hay 3.ª fila)
        List<KeyValuePair<string, int>> btBat => bt == null ? new List<KeyValuePair<string, int>>() :
            bt.Connected.Where(d => d.Pct >= 0).Select(d => new KeyValuePair<string, int>(d.Name, d.Pct)).ToList();
        // 3.ª fila con los dispositivos Bluetooth: solo fuera de la barra (flotando o movido), donde hay alto
        bool Row3 => widget != null && (widget.Floating || widget.CustomPos.HasValue) && cfg.WidgetPower && cfg.WidgetBtRow;
        int workCount, powerIndex, powerTick;
        int adapter = -1;            // estado del cargador según el BIOS HP (-1 = no disponible)
        int adapterW = -1;           // potencia del adaptador en W (ADPW del firmware)
        byte[] fanLv;                // niveles de ventilador del BIOS (x100 rpm)
        double biosBatW = double.NaN; // W de la batería medidos por el BIOS (+ carga / − descarga)
        string batVA = "";          // voltaje y corriente reales de la batería (BIOS HP)
        int lastMv = -1, lastMa; byte lastBatC; // últimos valores crudos del BIOS para el registro de energía
        PowerLog plog;
        // detección de sensores "congelados": última vez que cambió cada valor
        readonly Dictionary<string, (float v, DateTime t)> lastChange = new Dictionary<string, (float, DateTime)>();
        bool IsStale(Reading r) => r.HasTemp && (r.Kind == Kind.Ram || r.Kind == Kind.Board) &&
                                   lastChange.TryGetValue(r.Key, out var lc) && (DateTime.Now - lc.t).TotalMinutes >= 10;
        string lastIconSig = "", lastWidgetSig = "", lastTip = "", lastTplSig = "";

        public TrayApp()
        {
            bios = new HpBios();
            sensors = new Sensors(bios);
            plog = new PowerLog(cfg);
            bt = new BtDevices();
            // Cierre ordenado pedido por el instalador al actualizar (restaura Bluetooth y ventiladores antes de salir)
            new Thread(() =>
            {
                try
                {
                    using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\MonitorTempSalir"))
                    { ev.WaitOne(); quitRequested = true; }
                }
                catch { }
            }) { IsBackground = true }.Start();
            bt.Changed += () => { lastWidgetSig = ""; lastTplSig = ""; };

            tray.Icon = Properties.AppIcon;
            tray.Visible = true; // siempre presente: con el indicador activo queda entre los íconos ocultos (^), para abrir el menú
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSensors(); };
            SetTip("Monitor de temperaturas: iniciando...");

            if (cfg.ShowWidget) CreateWidget();

            // al conectar/desconectar el cargador: leer batería y cargador al instante (sin esperar el ciclo)
            SystemEvents.PowerModeChanged += (s, e) =>
            {
                if (e.Mode != PowerModes.StatusChange) return;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(800);
                    if (bios.Available) adapter = bios.AdapterInfo(out adapterW);
                    biosBatW = double.NaN; // el valor del BIOS es de antes del cambio
                    bat = FixBattery(Battery.Read());
                    lastWidgetSig = "";
                });
            };

            power = new PowerWindow();
            power.LidChanged += OnLid;
            power.Suspending += OnSuspend;
            power.Resumed += OnResume;

            if (cfg.BlockBtWake && string.IsNullOrEmpty(cfg.BtWakeDisabled))
            { cfg.BtWakeDisabled = string.Join("|", Wake.DisableBtWake()); cfg.Save(); }

            workTimer = new System.Threading.Timer(_ => Work(), null, 500, 2000);
            uiTimer.Interval = 1000;
            uiTimer.Tick += (s, e) => UiTick();
            uiTimer.Start();

            // Sin indicador: el ícono queda siempre a la vista. Con indicador: queda entre los íconos ocultos (^).
            PromoteTrayIcon(!cfg.ShowWidget);
            new System.Threading.Timer(_ => PromoteTrayIcon(!cfg.ShowWidget), null, 8000, Timeout.Infinite);
            new System.Threading.Timer(_ => PromoteTrayIcon(!cfg.ShowWidget), null, 60000, Timeout.Infinite);
            Log.Write("Iniciado. BIOS HP: " + (bios.Available ? "sí" : "no"));
        }

        // ---------- trabajo de fondo (cada 2 s) ----------
        void Work()
        {
            if (!Monitor.TryEnter(sync)) return;
            try
            {
                var r = sensors.Read();
                foreach (var x in r.Where(x => x.HasTemp))
                    if (!lastChange.TryGetValue(x.Key, out var lc) || Math.Abs(lc.v - x.Value) >= 0.5f) lastChange[x.Key] = (x.Value, DateTime.Now);
                readings = r;
                if (workCount % 2 == 0) bat = FixBattery(Battery.Read());   // cada ~4 s
                if (workCount % 5 == 0 && bios.Available)              // cada ~10 s
                {
                    adapter = bios.AdapterInfo(out adapterW);
                    fanLv = bios.FanLevels();
                    if (workCount % 15 == 0) batDetails = bios.BatteryDetails();
                    var br = bios.BatteryRaw();
                    if (br != null && br.Length >= 0x10)
                    {
                        int mv = br[0x0C] | br[0x0D] << 8; short ma = (short)(br[0x0E] | br[0x0F] << 8);
                        batVA = $"{mv / 1000.0:0.00} V × {ma / 1000.0:0.00} A = {mv * ma / 1e6:0.0} W";
                        double w = mv * ma / 1e6; biosBatW = Math.Abs(w) < 300 ? w : double.NaN;
                        lastMv = mv; lastMa = ma; lastBatC = br[0x0A];
                    }
                }
                if (workCount % 5 == 0 && bat.HasBattery) LogPower(r, lastMv, lastMa, lastBatC); // registro de energía cada ~10 s
                workCount++;
                FanLogic(r);
                Protection(r);
            }
            catch (Exception ex) { Log.Write("Error: " + ex.Message); }
            finally { Monitor.Exit(sync); }
        }

        static float Hottest(IEnumerable<Reading> r) =>
            r.Where(x => x.HasTemp && (x.Kind == Kind.Cpu || x.Kind == Kind.GpuD || x.Kind == Kind.GpuI || x.Kind == Kind.Omen))
             .Select(x => x.Value).DefaultIfEmpty(0).Max();

        static bool DiskHot(IEnumerable<Reading> r) => r.Any(x => x.Kind == Kind.Ssd && x.Value >= 75);

        void FanLogic(List<Reading> r)
        {
            if (!bios.Available) return;
            float hot = Hottest(r);
            if (cfg.AutoBoost)
            {
                if (!boosting && hot >= cfg.BoostOn) { boosting = true; Log.Write($"Refuerzo de ventilador ON ({hot:0}°C)"); }
                else if (boosting && hot <= cfg.BoostOff) { boosting = false; Log.Write($"Refuerzo de ventilador OFF ({hot:0}°C)"); }
            }
            else boosting = false;

            string mode = boosting ? "max" : cfg.FanMode;
            bool changed = mode != lastFanMode; lastFanMode = mode;

            if (mode == "max")
            {
                if (changed || (DateTime.Now - lastFanSend).TotalSeconds > 30)
                { bios.SetMaxFan(true); maxFanSetByUs = true; lastFanSend = DateTime.Now; }
            }
            else
            {
                if (changed && maxFanSetByUs) { bios.SetMaxFan(false); maxFanSetByUs = false; }
                if (mode == "alto" || mode == "medio")
                {
                    byte lv = (byte)(mode == "alto" ? 50 : 40);
                    if (changed || (DateTime.Now - lastFanSend).TotalSeconds >= 10)
                    { bios.SetFanLevel(lv, lv); lastFanSend = DateTime.Now; }
                }
                // "auto": no se envía nada; el BIOS retoma el control solo (~2 min tras el último nivel forzado)
            }
        }

        void Protection(List<Reading> r)
        {
            if (lidOpen != false) { overTempSecs = 0; return; }
            float hot = Hottest(r);
            bool external = Displays.ExternalActive();

            if (cfg.OverTempSleep && !external && (hot >= cfg.OverTempLimit || DiskHot(r)))
            {
                overTempSecs += 2;
                if (overTempSecs >= cfg.OverTempSeconds)
                {
                    overTempSecs = 0;
                    Log.Write($"Tapa cerrada y {hot:0}°C durante {cfg.OverTempSeconds}s -> se apaga Bluetooth y se suspende");
                    BtOff();
                    Sleep.Now(cfg.Hibernate);
                    return;
                }
            }
            else overTempSecs = 0;

            // Despertó solo con la tapa cerrada (sin monitor externo): acción elegida, una vez por despertar
            if (wokeWithLidClosed && !external && cfg.LidWakeAction != "nada" &&
                (DateTime.Now - wokeAt).TotalSeconds >= Math.Max(4, cfg.LidWakeDelay))
            {
                wokeWithLidClosed = false;
                string a = cfg.LidWakeAction;
                Log.Write("El PC despertó con la tapa cerrada y sin monitor externo -> " + a);
                if (a == "suspender" || a == "hibernar") { BtOff(); Sleep.Now(a == "hibernar"); }
                else Alarm.Play(cfg.AlarmVolume, cfg.AlarmInternal, cfg.AlarmRepeats);
            }
        }

        // ---------- Bluetooth / tapa / suspensión ----------
        void BtOff()
        {
            if (btTurnedOffByUs) return;
            if (Bluetooth.IsOn() == true && Bluetooth.Set(false)) btTurnedOffByUs = true;
        }

        void BtRestore()
        {
            if (!btTurnedOffByUs) return;
            btTurnedOffByUs = false;
            Bluetooth.Set(true);
        }

        void OnLid(bool open)
        {
            bool first = lidOpen == null;
            lidOpen = open;
            if (first) return; // la primera notificación solo informa el estado actual
            Log.Write("Tapa " + (open ? "abierta" : "cerrada"));
            if (!open && cfg.BtOffOnLidClose) ThreadPool.QueueUserWorkItem(_ => BtOff());
            if (open) { wokeWithLidClosed = false; ThreadPool.QueueUserWorkItem(_ => BtRestore()); }
        }

        void OnSuspend()
        {
            Log.Write("Entrando en suspensión");
            if (cfg.BtOffOnLidClose) BtOff();
        }

        void OnResume()
        {
            wokeAt = DateTime.Now;
            bool closed = lidOpen == false;
            Log.Write("Reanudado. Tapa " + (closed ? "cerrada" : "abierta"));
            if (closed) wokeWithLidClosed = true;
            else ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(3000); BtRestore(); });
            // Lo que se hace si despertó solo con la tapa cerrada está en Protection(): espera LidWakeDelay (mín. 4 s),
            // porque si el usuario abrió la tapa para despertarlo, Windows avisa la tapa abierta un poco después.
            lastFanMode = null; // reenviar configuración de ventiladores
        }

        // ---------- interfaz ----------
        void UiTick()
        {
            if (quitRequested) { quitRequested = false; Log.Write("Cerrado por el instalador (actualización)"); Quit(); return; }
            net.Update();
            var hidden = HiddenSet();
            var r = readings.Where(x => !hidden.Contains(x.Key) && (x.Kind != Kind.Board || cfg.BoardInRotation)).ToList();
            if (++cycleTick >= Math.Max(1, cfg.CycleSeconds)) { cycleTick = 0; cycleIndex++; }
            Reading cur = r.Count > 0 ? r[cycleIndex % r.Count] : null;

            if (cur != null && widget == null && cur.HasTemp)
            {
                string sig = cur.Short + Math.Round(cur.Value) + cur.Severity + SystemInformation.SmallIconSize.Width;
                if (sig != lastIconSig) { lastIconSig = sig; SetIcon(cur.Short, cur.Value, cur.Severity); }
            }
            if (widget != null)
            {
                widget.Scale = cfg.WidgetSize == 1 ? 0.30f : cfg.WidgetSize == 3 ? 0.42f : 0.36f;
                var lines = BuildLines(cur);
                string tsig = widget.Scale + "|" + cfg.NetMbps + "|" + string.Join(",", readings.Select(x => x.Name)) + "|" + btBat.Count + cfg.BoardInRotation +
                              cfg.WidgetTemp + cfg.WidgetNet + cfg.WidgetPower + bat.HasBattery;
                if (tsig != lastTplSig) { lastTplSig = tsig; widget.SetTemplates(BuildTemplates()); }
                string sig = widget.Scale + "|" + string.Join("|", lines.Select(l => string.Join("", l.Select(x => x.Text + x.Fore.ToArgb() + x.Back?.ToArgb()))));
                if (sig != lastWidgetSig) { lastWidgetSig = sig; widget.SetLines(lines); }
            }

            var tip = new List<string>();
            if (r.Count == 0) tip.Add(sensors.CpuDriverOk ? "Leyendo sensores..." : "Falta el driver PawnIO (CPU)");
            tip.Add(string.Join("  ", readings.Select(x => x.HasTemp ? $"{x.Short} {x.Value:0}°" : $"{x.Short} {x.Load ?? 0:0}%")));
            tip.Add("Red ↓" + NetSpeed.Fmt(net.DownBps, cfg.NetMbps) + " ↑" + NetSpeed.Fmt(net.UpBps, cfg.NetMbps));
            if (bat.HasBattery) tip.Add(BatteryText());
            if (btTurnedOffByUs) tip.Add("BT apagado por protección");
            if (boosting) tip.Add("Ventilador: refuerzo");
            var tipText = string.Join("\n", tip);
            if (tipText != lastTip) { lastTip = tipText; SetTip(tipText); }
        }

        string BatteryText()
        {
            string s = "Batería " + (bat.Percent >= 0 ? bat.Percent + "%" : "");
            if (bat.Charging && bat.ChargeW > 0.1) s += $" · entran a la batería +{bat.ChargeW:0.0} W";
            else if (bat.Discharging || !bat.OnAc) s += $" · salen de la batería -{bat.DischargeW:0.0} W (consumo total del equipo)";
            else s += " (cargador, sin cargar)";
            return s;
        }

        // Watts que entrega el cargador: Windows no lo informa; se calcula un mínimo con lo medido
        string ChargerText()
        {
            if (!bat.OnAc) return "Cargador desconectado";
            double w = (bat.Charging ? bat.ChargeW : 0) + (sensors.CpuWatts ?? 0) + (sensors.GpuWatts ?? 0);
            string st = adapter >= 0 ? " · BIOS: " + HpBios.AdapterText(adapter) + (adapterW > 0 ? $", ADPW={adapterW}" : "") : "";
            return $"Entrada desde el cargador ≈ {InputEstimate():0} W (estimada: batería {(!double.IsNaN(biosBatW) ? biosBatW : bat.Charging ? bat.ChargeW : 0):+0;-0;0} + CPU {sensors.CpuWatts ?? 0:0} + GPU {sensors.GpuWatts ?? 0:0} + resto ~{BaseW:0} W){st}";
        }

        static Color SevColor(int sev) =>
            sev >= 3 ? Color.FromArgb(211, 47, 47) :
            sev == 2 ? Color.FromArgb(239, 108, 0) :
            sev == 1 ? Color.FromArgb(249, 168, 37) :
                       Color.FromArgb(46, 125, 50);
        static Color SevFore(int sev) => sev == 1 ? Color.Black : Color.White;

        static readonly Color White = Color.FromArgb(240, 240, 240), Gray = Color.FromArgb(170, 175, 185),
                              NetBlue = Color.FromArgb(110, 180, 255), ChargeGreen = Color.FromArgb(90, 210, 140);

        double netPeak = 1024 * 1024; // máximo reciente de descarga, para la barra de red

        static Seg Cell(string t, Color fore, bool right = false, float? bar = null, Color barColor = default(Color), Color? back = null) =>
            new Seg(t, fore, back) { Right = right, Bar = bar, BarColor = barColor };

        static Seg Span2(Seg c) { c.Span = 2; return c; }

        object shownItem;   // lo que muestra ahora la fila 1

        // Leyenda al pasar el mouse: explica cada celda con su valor actual
        string HoverLegend()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("FILA 1 (cambia cada " + cfg.CycleSeconds + " s):");
            if (shownItem is Reading r)
            {
                sb.Append("  " + r.Name + ": ");
                if (r.HasTemp) sb.Append((r.Approx ? "≈ " : "") + r.Value.ToString("0") + " °C" + (r.Approx ? " (aprox.: no tiene sensor propio, es la del chip del CPU)" : ""));
                else sb.Append("uso " + (r.Load?.ToString("0") ?? "—") + " %");
                if (r.Kind == Kind.Ssd && r.Load.HasValue) sb.Append(" · espacio usado " + r.Load.Value.ToString("0") + " %");
                else if (r.Kind == Kind.Ram && r.Load.HasValue) sb.Append(" · memoria usada " + r.Load.Value.ToString("0") + " %");
                else if (r.Kind == Kind.Omen && fanLv != null) sb.Append($" · ventiladores CPU {fanLv[0] * 100} rpm / GPU {fanLv[1] * 100} rpm");
                else if (r.Power.HasValue) sb.Append(" · consumo " + r.Power.Value.ToString("0") + " W");
                sb.AppendLine();
                sb.AppendLine("  Color: verde normal · amarillo tibio · naranjo caliente · rojo peligroso (según el tipo de componente)");
            }
            else if (shownItem is KeyValuePair<string, int> b) sb.AppendLine("  Bluetooth " + b.Key + ": batería " + b.Value + " %");
            sb.AppendLine("FILA 2:");
            if (cfg.WidgetNet) sb.AppendLine("  ↓ Velocidad de descarga: " + NetSpeed.Fmt(net.DownBps, cfg.NetMbps) + "  (subida " + NetSpeed.Fmt(net.UpBps, cfg.NetMbps) + ")");
            if (cfg.WidgetPower && bat.HasBattery)
            {
                sb.AppendLine("  Carga de la batería: " + (bat.Percent >= 0 ? bat.Percent + " %" : "—"));
                if (bat.Charging) sb.AppendLine("  Entra a la batería: +" + bat.ChargeW.ToString("0.0") + " W");
                else if (bat.Discharging || !bat.OnAc) sb.AppendLine("  Sale de la batería: -" + bat.DischargeW.ToString("0.0") + " W (= consumo total del equipo)");
                else sb.AppendLine("  Batería sin cargar ni descargar: 0 W");
                if (bat.OnAc) sb.AppendLine("  Rayo: entrada estimada desde el cargador ~" + InputEstimate().ToString("0") + " W" +
                                            (adapter == 2 ? " (cargador INSUFICIENTE según el BIOS)" : ""));
                else sb.AppendLine("  Rayo: sin cargador conectado");
            }
            sb.Append("Ctrl + clic izquierdo: todos los sensores · Ctrl + clic derecho: menú · Ctrl + arrastrar: mover");
            return sb.ToString();
        }

        // Si Windows entregó un valor inválido, usar el medido por el BIOS (voltaje × corriente de la batería)
        double winRawW = double.NaN; // lo que informa Windows, sin corregir (para el registro de energía)
        BatteryInfo FixBattery(BatteryInfo b)
        {
            winRawW = b.Invalid ? double.NaN : b.Charging ? b.ChargeW : b.Discharging ? -b.DischargeW : 0;
            // El BIOS HP mide directo en la batería (mV × mA, valor neto: + entra / − sale): es la fuente principal.
            // Windows (BatteryStatus) solo se usa si el BIOS no está disponible.
            if (!double.IsNaN(biosBatW))
            {
                b.Charging = b.OnAc && biosBatW > 0.1; b.ChargeW = b.Charging ? biosBatW : 0;
                b.Discharging = biosBatW < -0.1; b.DischargeW = b.Discharging ? -biosBatW : 0;
            }
            else if (b.Invalid)
            {
                if (biosBatW > 0.1 && b.OnAc) { b.Charging = true; b.ChargeW = biosBatW; }
                else if (biosBatW < -0.1) { b.Discharging = true; b.DischargeW = -biosBatW; }
            }
            b.ChargeW = Math.Min(b.ChargeW, 300); b.DischargeW = Math.Min(b.DischargeW, 300);
            return b;
        }

        // Watts con tope de 3 dígitos
        static string W0(double w) => Math.Min(999, Math.Max(0, Math.Round(Math.Abs(w)))).ToString("0");

        // Tercera celda de la fila 1, según el componente
        Seg ThirdCell(Reading r)
        {
            var useCol = Color.FromArgb(30, 95, 170);
            if ((r.Kind == Kind.Ssd || r.Kind == Kind.Ram) && r.HasTemp)                       // % de espacio usado / % de memoria usada
                return r.Load.HasValue
                    ? WithIcon(Cell(Math.Round(r.Load.Value) + "%", White, true, r.Load.Value / 100f, r.Load.Value >= 90 ? SevColor(2) : useCol), 'U')
                    : WithIcon(Cell("—", Gray, true, 0f, useCol), 'U');
            if (r.Kind == Kind.Omen)                                                              // velocidad de ventilador (rpm)
            {
                if (fanLv == null) return WithIcon(Cell("—", Gray, true, 0f, Color.FromArgb(0, 131, 143)), 'F');
                int rpm = Math.Max(fanLv[0], fanLv[1]) * 100;
                return WithIcon(Cell(rpm.ToString("0"), White, true, rpm / 6000f, Color.FromArgb(0, 131, 143)), 'F');
            }
            if (r.Power.HasValue && r.Power.Value >= 0.5)
                return Cell(W0(r.Power.Value) + "W", White, true, r.Power.Value / 150f, Color.FromArgb(120, 95, 160));
            return Cell("", Gray);
        }
        static Seg WithIcon(Seg c, char i) { c.Icon = i; return c; }

        // Entrada estimada desde el cargador: carga de la batería + CPU + GPU + ~12 W de pantalla, chipset, RAM, SSD y Wi-Fi.
        // Windows no informa la potencia real de entrada; se limita al máximo del adaptador si se conoce.
        // El "resto" se aprende midiendo sin cargador (ver PowerLog). ADPW no se usa como tope: con el cargador
        // USB-C el firmware informó 13 mientras entraban 20 W a la batería, así que no es una potencia confiable.
        double BaseW => cfg.RestW;
        double InputEstimate()
        {
            double b = !double.IsNaN(biosBatW) ? biosBatW : bat.Charging ? bat.ChargeW : bat.Discharging ? -bat.DischargeW : 0;
            return Math.Max(0, b + (sensors.CpuWatts ?? 0) + (sensors.GpuWatts ?? 0) + BaseW);
        }

        int learnSaves;
        void LogPower(List<Reading> r, int mv, int ma, byte batC)
        {
            var s = new PowerLog.Sample { T = DateTime.Now, OnAc = bat.OnAc, Pct = bat.Percent, Gads = adapter, Adpw = adapterW };
            if (mv > 0 && bios.Available) { s.BatV = mv / 1000.0; s.BatA = ma / 1000.0; s.BatW = mv * ma / 1e6; s.BatC = batC; if (Math.Abs(s.BatW) > 300) s.BatW = double.NaN; }
            s.WinW = winRawW;
            if (double.IsNaN(s.BatW) && !double.IsNaN(s.WinW)) s.BatW = s.WinW;   // equipos sin BIOS HP
            s.CpuW = sensors.CpuWatts ?? double.NaN; s.GpuW = sensors.GpuWatts ?? double.NaN;
            var cpu = r.FirstOrDefault(x => x.Kind == Kind.Cpu && x.HasTemp); if (cpu != null) s.CpuC = cpu.Value;
            var gpu = r.FirstOrDefault(x => x.Kind == Kind.GpuD && x.HasTemp); if (gpu != null) s.GpuC = gpu.Value;
            plog.Learn(s);
            plog.Compute(s);
            plog.Write(s);
            if (!s.OnAc && ++learnSaves % 30 == 0) cfg.Save();                    // guardar lo aprendido cada ~5 min
        }

        static float TempMax(Kind k) => k == Kind.GpuD ? 87 : k == Kind.Ssd ? 70 : (k == Kind.Cpu || k == Kind.GpuI) ? 100 : 80;

        // Tabla de 2 filas x 3 columnas:
        //   [nombre]   [62°  ███ ]  [35W ██ ]      <- rota: componentes y dispositivos Bluetooth
        //   [↓12.3M ██] [78% ████]  [+35W ██]      <- fija: red y batería
        List<List<Seg>> BuildLines(Reading cur)
        {
            var res = new List<List<Seg>>();
            if (cfg.WidgetTemp)
            {
                var hidden = HiddenSet();
                var items = new List<object>();
                items.AddRange(readings.Where(x => !hidden.Contains(x.Key) && (x.Kind != Kind.Board || cfg.BoardInRotation) && !IsStale(x)));
                if (cfg.WidgetPower && !Row3) foreach (var b in btBat) items.Add(b);
                var l1 = new List<Seg>();
                if (items.Count > 0)
                {
                    var it = items[cycleIndex % items.Count];
                    shownItem = it;
                    if (it is Reading r)
                    {
                        int sev = r.Severity;
                        l1.Add(Span2(Cell(r.Name, White)));
                        if (r.HasTemp) l1.Add(Cell((r.Approx ? "≈" : "") + Math.Round(r.Value) + "°", White, true, r.Value / TempMax(r.Kind), SevColor(sev)));
                        else l1.Add(r.Load.HasValue ? WithIcon(Cell(Math.Round(r.Load.Value) + "%", White, true, r.Load.Value / 100f, Color.FromArgb(30, 95, 170)), 'U')
                                                    : Cell("—", Gray, true, 0f)); // uso (sin sensor de temperatura)
                        l1.Add(ThirdCell(r));
                    }
                    else
                    {
                        var b = (KeyValuePair<string, int>)it;
                        int sev = b.Value <= 20 ? 3 : b.Value < 30 ? 2 : 0;
                        l1.Add(Span2(Cell(b.Key.Length > 12 ? b.Key.Substring(0, 12) : b.Key, White)));
                        l1.Add(Cell(b.Value + "%", White, true, b.Value / 100f, sev == 0 ? Color.FromArgb(46, 125, 50) : SevColor(sev)));
                        l1.Add(Cell("", Gray));
                    }
                }
                if (l1.Count > 0) res.Add(l1);
            }
            var l2 = new List<Seg>();
            if (cfg.WidgetNet)
            {
                netPeak = Math.Max(1024 * 1024, Math.Max(net.DownBps, netPeak * 0.995)); // se adapta lento
                l2.Add(Cell("↓" + NetSpeed.Short(net.DownBps, cfg.NetMbps), White, true, (float)(net.DownBps / netPeak), Color.FromArgb(30, 95, 170)));
            }
            else l2.Add(Cell("", Gray));
            if (cfg.WidgetPower && bat.HasBattery)
            {
                int p = Math.Max(0, bat.Percent);
                var pc = p <= 20 ? SevColor(3) : p < 30 ? SevColor(2) : Color.FromArgb(46, 125, 50);
                l2.Add(WithIcon(Cell(bat.Percent >= 0 ? p + "%" : "—", White, true, p / 100f, pc), 'B'));
                // energía que entra (+) o sale (−) de la batería
                if (bat.Charging && bat.ChargeW > 0.1)
                    l2.Add(WithIcon(Cell("+" + W0(bat.ChargeW) + "W", White, true, (float)(bat.ChargeW / 100), Color.FromArgb(0, 121, 107)), 'B'));
                else if (bat.Discharging || !bat.OnAc)
                {
                    double w = bat.DischargeW; int sev = w >= 80 ? 3 : w >= 50 ? 2 : w >= 25 ? 1 : 0;
                    l2.Add(WithIcon(Cell("-" + W0(w) + "W", White, true, (float)(w / 150), SevColor(sev)), 'B'));
                }
                else l2.Add(WithIcon(Cell("0W", White, true, 0f, Color.FromArgb(0, 121, 107)), 'B'));
                // energía que entra desde el cargador (estimada)
                if (bat.OnAc)
                {
                    double inW = InputEstimate();
                    var col = adapter == 2 ? SevColor(2) : Color.FromArgb(150, 110, 20);
                    l2.Add(WithIcon(Cell("~" + W0(inW) + "W", adapter == 2 ? Color.Black : White, true,
                                         (float)(inW / 150.0), col), 'P'));
                }
                else l2.Add(WithIcon(Cell("—", Gray, true, 0f, Color.FromArgb(55, 58, 66)), 'P'));
            }
            if (l2.Any(c => !string.IsNullOrEmpty(c.Text))) res.Add(l2);
            if (Row3)
            {
                // Fila 3: dispositivos Bluetooth conectados, de a 2 (si hay más, se turnan cada CycleSeconds)
                var devs = bt.Connected.OrderBy(d => d.Pct < 0).ThenBy(d => d.Name).ToList();   // con batería primero
                var l3 = new List<Seg>();
                if (devs.Count == 0)
                {
                    var c = Cell("Bluetooth: sin dispositivos conectados", Gray); c.Span = 4; c.Trim = c.Text.Length; l3.Add(c);
                }
                else
                {
                    int pages = (devs.Count + 1) / 2, page = cycleIndex % pages;
                    foreach (var d in devs.Skip(page * 2).Take(2))
                    {
                        string name = d.Name;
                        string val = d.Pct >= 0 ? d.Pct + "%" : "—";
                        var col = d.Pct < 0 ? Color.FromArgb(55, 58, 66) : d.Pct <= 20 ? SevColor(3) : d.Pct < 30 ? SevColor(2) : Color.FromArgb(46, 125, 50);
                        var c = WithIcon(Cell(name + "  " + val, d.Pct >= 0 ? White : Gray, false, d.Pct >= 0 ? d.Pct / 100f : 0f, col), 'T');
                        c.Span = devs.Count == 1 ? 4 : 2; c.Trim = name.Length;
                        l3.Add(c);
                    }
                }
                res.Add(l3);
            }
            return res;
        }

        // Textos más largos posibles por columna: fijan el ancho para que nada se mueva
        List<List<Seg>> BuildTemplates()
        {
            var t = new List<List<Seg>>();
            if (cfg.WidgetTemp)
            {
                foreach (var r in readings)
                    t.Add(new List<Seg> { Span2(Cell(r.Name, White)), Cell("≈100°", White, true, 0f),
                                          r.Kind == Kind.Omen ? WithIcon(Cell("6000", White, true, 0f), 'F') :
                                          (r.Kind == Kind.Ssd || r.Kind == Kind.Ram) ? WithIcon(Cell("100%", White, true, 0f), 'U') : Cell("150W", White, true, 0f) });
                if (cfg.WidgetPower)
                    foreach (var b in btBat)
                        t.Add(new List<Seg> { Span2(Cell(b.Key.Length > 12 ? b.Key.Substring(0, 12) : b.Key, White)), Cell("100%", White, true, 0f), Cell("", White) });
            }
            var l2 = new List<Seg> { Cell(cfg.WidgetNet ? "↓" + (cfg.NetMbps ? "999Mbps" : "999MB/s") : "", White, true, 0f) };
            if (cfg.WidgetPower && bat.HasBattery)   // en un PC sin batería no se reserva ese espacio
            {
                l2.Add(WithIcon(Cell("100%", White, true, 0f), 'B'));
                l2.Add(WithIcon(Cell("-150W", White, true, 0f), 'B'));
                l2.Add(WithIcon(Cell("~280W", White, true, 0f), 'P'));
            }
            t.Add(l2);
            return t;
        }

        void CreateWidget()
        {
            if (widget != null) return;
            widget = new TaskbarWidget();
            widget.LeftClick += ShowSensors;
            widget.RightClick += ShowMenuAtCursor;
            widget.HoverText = HoverLegend;
            ApplyWidgetOptions();
            widget.Moved += p =>
            {
                var scr = Screen.FromPoint(p).Bounds;
                cfg.WidgetPosRight = scr.Right - p.X; cfg.WidgetPosBottom = scr.Bottom - p.Y; cfg.Save();
            };
            tray.Icon = Properties.AppIcon; lastIconSig = "";
            widget.Show();
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        // Un menú abierto desde una ventana que no toma el foco no se cierra al hacer clic afuera,
        // salvo que el menú quede en primer plano (mismo arreglo que usan los íconos de bandeja).
        void ShowMenuAtCursor()
        {
            var m = tray.ContextMenuStrip;
            BuildMenu();
            m.Show(Cursor.Position);
            SetForegroundWindow(m.Handle);
            m.Focus();
        }

        List<string[]> batDetails = new List<string[]>();

        // Todo lo que se puede leer, agrupado: [grupo, componente, dato, valor]
        List<string[]> BuildAllRows()
        {
            var rows = new List<string[]>(sensors.Rows);
            // Ventiladores (BIOS HP)
            if (bios.Available)
            {
                var lv = bios.FanLevels();
                if (lv != null)
                {
                    rows.Add(new[] { "Ventiladores", "BIOS HP", "Ventilador CPU", "~" + lv[0] * 100 + " rpm" });
                    rows.Add(new[] { "Ventiladores", "BIOS HP", "Ventilador GPU", "~" + lv[1] * 100 + " rpm" });
                }
                var mx = bios.MaxFan();
                rows.Add(new[] { "Ventiladores", "MonitorTemp", "Modo", (boosting ? "refuerzo automático (máximo)" : cfg.FanMode) + (mx == true ? " · máximo activo en el BIOS" : "") });
            }
            // Batería
            if (bat.HasBattery)
            {
                rows.Add(new[] { "Batería", "Windows", "Carga", bat.Percent >= 0 ? bat.Percent + " %" : "?" });
                rows.Add(new[] { "Batería", bios.Available ? "BIOS HP" : "Windows", "Entra a la batería", bat.Charging ? $"+{bat.ChargeW:0.0} W" : "0 W" });
                rows.Add(new[] { "Batería", bios.Available ? "BIOS HP" : "Windows", "Sale de la batería", bat.Discharging ? $"-{bat.DischargeW:0.0} W" : "0 W" });
                foreach (var d in batDetails)
                    rows.Add(new[] { "Batería", "BIOS HP", d[0], Capturas.Privado && (d[0] == "Número de serie" || d[0] == "Etiqueta CT") ? "(oculto)" : d[1] });
            }
            // Cargador
            rows.Add(new[] { "Cargador", "Windows", "Conectado", bat.OnAc ? "Sí" : "No" });
            if (adapter >= 0) rows.Add(new[] { "Cargador", "BIOS HP", "Tipo / estado", HpBios.AdapterText(adapter) });
            if (adapterW > 0) rows.Add(new[] { "Cargador", "BIOS HP", "Código ADPW (sin confirmar si son W)", adapterW.ToString() });
            if (bat.OnAc) rows.Add(new[] { "Cargador", "Estimado", "Entrada desde el cargador", $"≈ {InputEstimate():0} W" });
            foreach (var e in plog.Summary()) rows.Add(new[] { "Energía (registro)", "MonitorTemp", e[0], e[1] });
            // Red
            rows.Add(new[] { "Red", "Todas las conexiones", "Descarga", NetSpeed.Fmt(net.DownBps, cfg.NetMbps) });
            rows.Add(new[] { "Red", "Todas las conexiones", "Subida", NetSpeed.Fmt(net.UpBps, cfg.NetMbps) });
            // Bluetooth
            foreach (var d in bt.All.OrderByDescending(x => x.Connected).ThenBy(x => x.Name))
                rows.Add(new[] { "Bluetooth", d.Name, d.Connected ? "Conectado · batería" : "Desconectado · último valor",
                                 (d.Pct >= 0 ? d.Pct + " %" : "sin dato") + (d.Pct >= 0 ? $"  ({d.Source}, {BtDevices.Age(d.LastPctTime)})" : "") });
            // Sensores sin actualizar
            foreach (var kv in lastChange.Where(k => readings.Any(r => r.Key == k.Key && (r.Kind == Kind.Ram || r.Kind == Kind.Board))))
                rows.Add(new[] { "Estado de sensores", readings.First(r => r.Key == kv.Key).Name, "Último cambio",
                                 kv.Value.t.ToString("HH:mm:ss") + ((DateTime.Now - kv.Value.t).TotalMinutes >= 10 ? "  (FIJO)" : "") });
            return rows;
        }

        FormAnalizador analizador;
        void ChargerDiagnostic()
        {
            if (analizador != null && !analizador.IsDisposed) { analizador.Activate(); return; }
            analizador = new FormAnalizador(bios, sync);
            analizador.Show();
        }

        void ApplyWidgetOptions()
        {
            if (widget == null) return;
            widget.Opacity255 = (byte)Math.Round(Math.Max(40, Math.Min(100, cfg.WidgetOpacity)) * 2.55);
            widget.ClickThrough = cfg.WidgetClickThrough;
            widget.HoverAlpha = (byte)Math.Round(Math.Max(0, Math.Min(100, cfg.WidgetHoverOpacity)) * 2.55);
            if (cfg.WidgetPosRight >= 0 && cfg.WidgetPosBottom >= 0)
            {
                var scr = Screen.PrimaryScreen.Bounds;
                widget.CustomPos = new Point(scr.Right - cfg.WidgetPosRight, scr.Bottom - cfg.WidgetPosBottom);
            }
            else widget.CustomPos = null;
            lastWidgetSig = "";
            if (widget.IsHandleCreated) widget.Render();
        }

        void DestroyWidget() { if (widget != null) { widget.Close(); widget.Dispose(); widget = null; } }

        HashSet<string> HiddenSet() => new HashSet<string>(cfg.Hidden.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));


        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        void SetIcon(string label, float temp, int sev)
        {
            int sz = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var bmp = new Bitmap(sz, sz))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                var bg = SevColor(sev);
                using (var path = Rounded(new RectangleF(0, 0, sz, sz), sz * 0.18f))
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                var fg = SevFore(sev);
                string num = Math.Round(temp).ToString("0");
                string lab = label.Length > 4 ? label.Substring(0, 4) : label;
                using (var fLab = new Font("Segoe UI", sz * (lab.Length > 3 ? 0.33f : 0.40f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fNum = new Font("Segoe UI", sz * (num.Length > 2 ? 0.52f : 0.64f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(fg))
                {
                    var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(lab, fLab, br, new RectangleF(-3, -sz * 0.03f, sz + 6, sz * 0.42f), c);
                    g.DrawString(num, fNum, br, new RectangleF(-3, sz * 0.34f, sz + 6, sz * 0.68f), c);
                }
                IntPtr h = bmp.GetHicon();
                tray.Icon = Icon.FromHandle(h);
                if (lastIconHandle != IntPtr.Zero) DestroyIcon(lastIconHandle);
                lastIconHandle = h;
            }
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        // NotifyIcon.Text en .NET Framework limita a 63 caracteres; Windows admite 127.
        void SetTip(string text)
        {
            if (text.Length > 127) text = text.Substring(0, 127);
            try
            {
                var t = typeof(NotifyIcon);
                t.GetField("text", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(tray, text);
                if ((bool)t.GetField("added", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tray))
                    t.GetMethod("UpdateIcon", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(tray, new object[] { true });
            }
            catch { tray.Text = text.Length > 63 ? text.Substring(0, 63) : text; }
        }

        // Menú compacto: textos cortos arriba y submenús; las explicaciones van en la ayuda emergente de cada opción.
        void BuildMenu()
        {
            var m = tray.ContextMenuStrip; m.Items.Clear(); m.ShowItemToolTips = true;
            var hidden = HiddenSet();

            // Estado (solo lectura)
            var est = Sub("Estado");
            foreach (var r in readings)
            {
                string val = r.HasTemp ? $"{(r.Approx ? "≈" : "")}{r.Value:0} °C" : $"uso {r.Load ?? 0:0} %";
                if (r.Power.HasValue) val += $" · {r.Power.Value:0} W";
                var it = Info(r.Name + "   " + val + (IsStale(r) ? "  (fijo)" : ""), r.Detail + (r.Extra.Count > 0 ? "\n" + string.Join("\n", r.Extra) : ""));
                if (r.Severity >= 2) it.ForeColor = SevColor(r.Severity);
                est.DropDownItems.Add(it);
            }
            if (!sensors.CpuDriverOk) est.DropDownItems.Add(Info("⚠ Falta el driver PawnIO (CPU)", "Sin PawnIO no se lee la temperatura del CPU."));
            est.DropDownItems.Add(new ToolStripSeparator());
            if (bat.HasBattery) est.DropDownItems.Add(Info(ShortBattery(), BatteryText()));
            if (bat.OnAc) est.DropDownItems.Add(Info($"Cargador ≈ {InputEstimate():0} W" + (adapter == 2 ? " (insuficiente)" : ""), ChargerText()));
            foreach (var d in bt.Connected) est.DropDownItems.Add(Info($"{d.Name}   " + (d.Pct >= 0 ? d.Pct + " %" : "—"), d.Pct >= 0 ? $"Batería según {d.Source}, {BtDevices.Age(d.LastPctTime)}" : "No informa batería"));
            est.DropDownItems.Add(Info("Red ↓ " + NetSpeed.Fmt(net.DownBps, cfg.NetMbps) + "  ↑ " + NetSpeed.Fmt(net.UpBps, cfg.NetMbps), null));
            m.Items.Add(est);

            // Qué rota en el indicador
            var rot = Sub("Componentes que rotan", "Marca los componentes que se turnan en la fila 1 del indicador.");
            foreach (var r in readings)
            {
                bool board = r.Kind == Kind.Board; string key = r.Key;
                var it = new ToolStripMenuItem(r.Name) { Checked = board ? cfg.BoardInRotation : !hidden.Contains(key), ToolTipText = r.Detail };
                if (board) it.Click += (s, e) => { cfg.BoardInRotation = !cfg.BoardInRotation; cfg.Save(); };
                else it.Click += (s, e) => { var h = HiddenSet(); if (!h.Remove(key)) h.Add(key); cfg.Hidden = string.Join(",", h); cfg.Save(); };
                rot.DropDownItems.Add(it);
            }
            rot.DropDownItems.Add(new ToolStripSeparator());
            var cyc = Sub("Cambiar cada");
            foreach (int sec in new[] { 2, 3, 5, 10 }) cyc.DropDownItems.Add(Radio(sec + " s", cfg.CycleSeconds == sec, () => cfg.CycleSeconds = sec));
            rot.DropDownItems.Add(cyc);
            m.Items.Add(rot);
            m.Items.Add(new ToolStripSeparator());

            // Ventiladores
            var fan = Sub("Ventiladores");
            if (!bios.Available) fan.DropDownItems.Add(Info("No disponible", "El BIOS HP no responde."));
            else
            {
                var lv = bios.FanLevels();
                if (lv != null) fan.DropDownItems.Add(Info($"CPU {lv[0] * 100} · GPU {lv[1] * 100} rpm", null));
                AddRadio(fan, "Automático", "auto");
                AddRadio(fan, "Medio (~4000 rpm)", "medio");
                AddRadio(fan, "Alto (~5000 rpm)", "alto");
                AddRadio(fan, "Máximo", "max");
                fan.DropDownItems.Add(new ToolStripSeparator());
                var b = Check($"Refuerzo a {cfg.BoostOn} °C", cfg.AutoBoost, v => cfg.AutoBoost = v);
                b.ToolTipText = $"Ventilador al máximo al llegar a {cfg.BoostOn} °C; vuelve a lo elegido bajo {cfg.BoostOff} °C.";
                fan.DropDownItems.Add(b);
                var thr = Sub("Temperatura de refuerzo");
                foreach (int t in new[] { 80, 85, 90, 95 }) thr.DropDownItems.Add(Radio(t + " °C", cfg.BoostOn == t, () => { cfg.BoostOn = t; cfg.BoostOff = t - 12; }));
                fan.DropDownItems.Add(thr);
            }
            m.Items.Add(fan);

            // Protección con la tapa cerrada
            var pro = Sub("Tapa cerrada", "Protección para cuando el notebook va en la mochila.");
            var bto = Check("Apagar Bluetooth", cfg.BtOffOnLidClose, v => cfg.BtOffOnLidClose = v);
            bto.ToolTipText = "Al cerrar la tapa o suspender. Se vuelve a encender al abrir la tapa (solo si lo apagó el programa).";
            pro.DropDownItems.Add(bto);
            var ot = Check($"Suspender sobre {cfg.OverTempLimit} °C", cfg.OverTempSleep, v => cfg.OverTempSleep = v);
            ot.ToolTipText = $"Con la tapa cerrada y sin monitor externo, si supera {cfg.OverTempLimit} °C durante {cfg.OverTempSeconds} s.";
            pro.DropDownItems.Add(ot);
            var lim = Sub("Límite de temperatura");
            foreach (int t in new[] { 70, 75, 80, 85, 90 }) lim.DropDownItems.Add(Radio(t + " °C", cfg.OverTempLimit == t, () => cfg.OverTempLimit = t));
            pro.DropDownItems.Add(lim);
            var hib = Check("Hibernar en vez de suspender", cfg.Hibernate, v => cfg.Hibernate = v);
            hib.ToolTipText = "Para la suspensión por temperatura. Hibernar apaga del todo: más seguro en la mochila.";
            pro.DropDownItems.Add(hib);
            pro.DropDownItems.Add(new ToolStripSeparator());
            var wake = Sub("Si despierta solo", "Qué hacer si el PC despierta con la tapa cerrada y sin monitor externo (ej. un mouse Bluetooth dentro de la mochila).");
            foreach (var t in new[] { Tuple.Create("alarma", "Sonar alarma"), Tuple.Create("suspender", "Volver a suspender (sin sonido)"), Tuple.Create("hibernar", "Hibernar (sin sonido)"), Tuple.Create("nada", "No hacer nada") })
                wake.DropDownItems.Add(Radio(t.Item2, cfg.LidWakeAction == t.Item1, () => cfg.LidWakeAction = t.Item1));
            wake.DropDownItems.Add(new ToolStripSeparator());
            var dl = Sub("Esperar antes", "Tiempo desde que despierta hasta actuar. Si en ese tiempo abres la tapa, no se hace nada.");
            foreach (int sec in new[] { 5, 10, 30, 60, 120 }) dl.DropDownItems.Add(Radio(sec < 60 ? sec + " s" : sec / 60 + " min", cfg.LidWakeDelay == sec, () => cfg.LidWakeDelay = sec));
            wake.DropDownItems.Add(dl);
            pro.DropDownItems.Add(wake);
            var bw = Check("Bluetooth no despierta el PC", cfg.BlockBtWake, v =>
            {
                cfg.BlockBtWake = v;
                if (v) cfg.BtWakeDisabled = string.Join("|", Wake.DisableBtWake());
                else { Wake.Restore(cfg.BtWakeDisabled.Split('|')); cfg.BtWakeDisabled = ""; }
            });
            bw.ToolTipText = "Quita a mouse y teclados Bluetooth el permiso de despertar el PC (powercfg). Se revierte al desmarcar.";
            pro.DropDownItems.Add(bw);
            pro.DropDownItems.Add(Info("Tapa " + (lidOpen == false ? "cerrada" : lidOpen == true ? "abierta" : "?") + (btTurnedOffByUs ? " · BT apagado" : ""), null));
            m.Items.Add(pro);

            // Alarma
            var al = Sub("Alarma");
            var avol = Sub("Volumen: " + cfg.AlarmVolume + " %", "Volumen al que suena la alarma. Después se restaura el volumen y el silencio que tenía el equipo.");
            foreach (int v in new[] { 25, 50, 75, 100 }) avol.DropDownItems.Add(Radio(v + " %", cfg.AlarmVolume == v, () => cfg.AlarmVolume = v));
            al.DropDownItems.Add(avol);
            var arep = Sub("Duración");
            foreach (var t in new[] { Tuple.Create(1, "Corta (~0,7 s)"), Tuple.Create(2, "Media (~1,4 s)"), Tuple.Create(4, "Larga (~2,8 s)") })
                arep.DropDownItems.Add(Radio(t.Item2, cfg.AlarmRepeats == t.Item1, () => cfg.AlarmRepeats = t.Item1));
            al.DropDownItems.Add(arep);
            var ain = Check("Solo parlantes del PC", cfg.AlarmInternal, v => cfg.AlarmInternal = v);
            ain.ToolTipText = "Suena en los parlantes del notebook aunque haya audio Bluetooth conectado. Desmarcado: usa la salida predeterminada.";
            al.DropDownItems.Add(ain);
            var tst = new ToolStripMenuItem("Probar");
            tst.Click += (s, e) => ThreadPool.QueueUserWorkItem(_ => Alarm.Play(cfg.AlarmVolume, cfg.AlarmInternal, cfg.AlarmRepeats));
            al.DropDownItems.Add(tst);
            m.Items.Add(al);

            // Indicador
            var wd = Sub("Indicador");
            wd.DropDownItems.Add(Check("Mostrar indicador", cfg.ShowWidget, v =>
            {
                cfg.ShowWidget = v;
                if (v) CreateWidget(); else { DestroyWidget(); lastIconSig = ""; }
                PromoteTrayIcon(!v);
            }));
            var tam = Sub("Tamaño");
            foreach (var t in new[] { Tuple.Create(1, "Pequeño"), Tuple.Create(2, "Mediano"), Tuple.Create(3, "Grande") })
                tam.DropDownItems.Add(Radio(t.Item2, cfg.WidgetSize == t.Item1, () => cfg.WidgetSize = t.Item1));
            wd.DropDownItems.Add(tam);
            var op = Sub("Transparencia");
            foreach (int t in new[] { 100, 85, 70, 55, 40 }) op.DropDownItems.Add(Radio(t == 100 ? "Opaco" : t + " % visible", cfg.WidgetOpacity == t, () => { cfg.WidgetOpacity = t; ApplyWidgetOptions(); }));
            wd.DropDownItems.Add(op);
            var hv = Sub("Con el mouse encima", "Opacidad cuando flota y el mouse está encima, sin Ctrl: para leer lo que hay debajo.");
            foreach (var t in new[] { Tuple.Create(10, "10 % visible"), Tuple.Create(25, "25 % visible"), Tuple.Create(50, "50 % visible"), Tuple.Create(0, "Sin cambio") })
                hv.DropDownItems.Add(Radio(t.Item2, cfg.WidgetHoverOpacity == t.Item1, () => { cfg.WidgetHoverOpacity = t.Item1; ApplyWidgetOptions(); }));
            wd.DropDownItems.Add(hv);
            wd.DropDownItems.Add(new ToolStripSeparator());
            wd.DropDownItems.Add(Check("Temperatura y W", cfg.WidgetTemp, v => cfg.WidgetTemp = v));
            wd.DropDownItems.Add(Check("Red", cfg.WidgetNet, v => cfg.WidgetNet = v));
            var nb = Check("Red en bits (Mbps)", cfg.NetMbps, v => cfg.NetMbps = v); nb.ToolTipText = "Como el plan de internet (Kbps/Mbps). Desmarcado: bytes (KB/s, MB/s), como las descargas.";
            wd.DropDownItems.Add(nb);
            wd.DropDownItems.Add(Check("Batería", cfg.WidgetPower, v => cfg.WidgetPower = v));
            var r3 = Check("Fila Bluetooth", cfg.WidgetBtRow, v => cfg.WidgetBtRow = v); r3.ToolTipText = "3.ª fila con la batería de los dispositivos Bluetooth conectados (cuando el indicador flota).";
            wd.DropDownItems.Add(r3);
            wd.DropDownItems.Add(new ToolStripSeparator());
            var ct = Check("Clics atraviesan", cfg.WidgetClickThrough, v => { cfg.WidgetClickThrough = v; ApplyWidgetOptions(); });
            ct.ToolTipText = "Los clics llegan a la ventana de abajo. Mantén Ctrl para usar el indicador: Ctrl+arrastrar mueve, Ctrl+clic derecho abre este menú.";
            wd.DropDownItems.Add(ct);
            var ap = new ToolStripMenuItem("Posición automática") { Enabled = cfg.WidgetPosRight >= 0, ToolTipText = "Deshace la posición elegida arrastrando con Ctrl." };
            ap.Click += (s, e) => { cfg.WidgetPosRight = cfg.WidgetPosBottom = -1; cfg.Save(); ApplyWidgetOptions(); };
            wd.DropDownItems.Add(ap);
            if (widget != null && widget.Floating && widget.CustomPos == null) wd.DropDownItems.Add(Info("Flotando: barra sin espacio", "No hay un hueco libre en la barra sin tapar botones, por eso flota encima."));
            m.Items.Add(wd);
            m.Items.Add(new ToolStripSeparator());

            var v1 = new ToolStripMenuItem("Ver sensores..."); v1.Click += (s, e) => ShowSensors(); m.Items.Add(v1);
            // Herramientas
            var tools = Sub("Herramientas");
            if (bios.Available) { var dg = new ToolStripMenuItem("Analizador USB-C...") { ToolTipText = "Lee cargador, batería, EC y tablas ACPI, y guarda una captura." }; dg.Click += (s, e) => ChargerDiagnostic(); tools.DropDownItems.Add(dg); }
            var lg = new ToolStripMenuItem("Registro de eventos"); lg.Click += (s, e) => { try { Process.Start("notepad.exe", "\"" + Path.Combine(Config.Dir, "registro.log") + "\""); } catch { } };
            tools.DropDownItems.Add(lg);
            var pl = Check("Registro de energía", cfg.PowerLog, v => cfg.PowerLog = v); pl.ToolTipText = "CSV cada 10 s: batería, consumo y entrada del cargador.";
            tools.DropDownItems.Add(pl);
            var cap = new ToolStripMenuItem("Capturas para el manual") { ToolTipText = "Fotografía el indicador, los menús, la ventana de sensores y el instalador, y guarda PNG en docs\\img del repositorio. Tarda ~30 s: no uses el mouse mientras tanto." };
            cap.Click += async (s, e) =>
            {
                await System.Threading.Tasks.Task.Delay(700);
                await Capturas.Run(widget, tray.ContextMenuStrip, BuildMenu, () => { ShowSensors(); return formSensores; },
                    msg => tray.ShowBalloonTip(5000, "Capturas listas", msg, ToolTipIcon.Info));
            };
            tools.DropDownItems.Add(cap);
            var po = new ToolStripMenuItem("Carpeta de registros"); po.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + Config.Dir + "\""); } catch { } };
            tools.DropDownItems.Add(po);
            m.Items.Add(tools);
            m.Items.Add(Check("Iniciar con Windows", StartupTask.Enabled(), v => StartupTask.SetEnabled(v)));
            var exit = new ToolStripMenuItem("Salir"); exit.Click += (s, e) => Quit(); m.Items.Add(exit);
        }

        static ToolStripMenuItem Sub(string text, string tip = null)
        {
            var i = new ToolStripMenuItem(text) { ToolTipText = tip };
            i.DropDown.MaximumSize = new Size(Screen.PrimaryScreen.WorkingArea.Width / 3, 0);
            if (i.DropDown is ToolStripDropDownMenu dm) dm.ShowItemToolTips = true;
            return i;
        }
        static ToolStripMenuItem Info(string text, string tip) => new ToolStripMenuItem(text) { Enabled = false, ToolTipText = tip };
        ToolStripMenuItem Radio(string text, bool on, Action set)
        {
            var i = new ToolStripMenuItem(text) { Checked = on };
            i.Click += (s, e) => { set(); cfg.Save(); };
            return i;
        }
        string ShortBattery()
        {
            string s = "Batería " + (bat.Percent >= 0 ? bat.Percent + " %" : "");
            if (bat.Charging && bat.ChargeW > 0.1) s += $" · +{bat.ChargeW:0} W";
            else if (bat.Discharging || !bat.OnAc) s += $" · −{bat.DischargeW:0} W";
            return s;
        }

        void AddRadio(ToolStripMenuItem parent, string text, string mode)
        {
            var i = new ToolStripMenuItem(text) { Checked = cfg.FanMode == mode };
            i.Click += (s, e) => { cfg.FanMode = mode; cfg.Save(); lastFanMode = null; ThreadPool.QueueUserWorkItem(_ => Work()); };
            parent.DropDownItems.Add(i);
        }

        ToolStripMenuItem Check(string text, bool value, Action<bool> set)
        {
            var i = new ToolStripMenuItem(text) { Checked = value };
            i.Click += (s, e) => { set(!value); cfg.Save(); };
            return i;
        }

        void ShowSensors()
        {
            if (formSensores == null || formSensores.IsDisposed) formSensores = new FormSensores(BuildAllRows, () => "");
            formSensores.Show(); formSensores.Activate();
        }

        static void PromoteTrayIcon(bool promote)
        {
            try
            {
                string exe = Application.ExecutablePath;
                using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", true))
                {
                    if (root == null) return;
                    foreach (var name in root.GetSubKeyNames())
                        using (var k = root.OpenSubKey(name, true))
                        {
                            var p = k?.GetValue("ExecutablePath") as string;
                            if (p != null && p.EndsWith("MonitorTemp.exe", StringComparison.OrdinalIgnoreCase) &&
                                !(k.GetValue("IsPromoted") is int v && v == (promote ? 1 : 0)))
                                k.SetValue("IsPromoted", promote ? 1 : 0, RegistryValueKind.DWord);
                        }
                }
            }
            catch { }
        }

        void Quit()
        {
            try { bt?.Dispose(); } catch { }
            uiTimer.Stop();
            workTimer.Dispose();
            lock (sync)
            {
                if (maxFanSetByUs) bios.SetMaxFan(false);
                BtRestore();
            }
            tray.Visible = false;
            DestroyWidget();
            sensors.Dispose();
            power.Dispose();
            Log.Write("Cerrado por el usuario");
            ExitThread();
        }
    }

    public static class Properties
    {
        public static Icon AppIcon
        {
            get { try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return SystemIcons.Information; } }
        }
    }

    public static class StartupTask
    {
        const string Name = "MonitorTemp";
        static string Run(string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true });
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000); return p.ExitCode == 0 ? o : null;
            }
            catch { return null; }
        }
        public static bool Enabled()
        {
            var xml = Run("/Query /TN " + Name + " /XML");
            return xml != null && xml.IndexOf("<Enabled>false</Enabled>", StringComparison.OrdinalIgnoreCase) < 0;
        }
        public static void SetEnabled(bool on) => Run("/Change /TN " + Name + (on ? " /ENABLE" : " /DISABLE"));
    }

    // Ventana oculta que recibe avisos de energía: tapa abierta/cerrada, suspensión y reanudación
    public class PowerWindow : NativeWindow, IDisposable
    {
        static readonly Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");
        const int WM_POWERBROADCAST = 0x0218, PBT_APMSUSPEND = 4, PBT_APMRESUMESUSPEND = 7,
                  PBT_APMRESUMEAUTOMATIC = 0x12, PBT_POWERSETTINGCHANGE = 0x8013;

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
        [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr h);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct POWERBROADCAST_SETTING { public Guid PowerSetting; public uint DataLength; public byte Data; }

        public event Action<bool> LidChanged;
        public event Action Suspending, Resumed;
        IntPtr reg; DateTime lastResume = DateTime.MinValue;

        public PowerWindow()
        {
            CreateHandle(new CreateParams { Caption = "MonitorTempPower" });
            var g = GUID_LIDSWITCH_STATE_CHANGE;
            reg = RegisterPowerSettingNotification(Handle, ref g, 0);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_POWERBROADCAST)
            {
                int ev = m.WParam.ToInt32();
                if (ev == PBT_POWERSETTINGCHANGE)
                {
                    var s = (POWERBROADCAST_SETTING)Marshal.PtrToStructure(m.LParam, typeof(POWERBROADCAST_SETTING));
                    if (s.PowerSetting == GUID_LIDSWITCH_STATE_CHANGE) LidChanged?.Invoke(s.Data != 0);
                }
                else if (ev == PBT_APMSUSPEND) Suspending?.Invoke();
                else if (ev == PBT_APMRESUMEAUTOMATIC || ev == PBT_APMRESUMESUSPEND)
                {
                    if ((DateTime.Now - lastResume).TotalSeconds > 5) { lastResume = DateTime.Now; Resumed?.Invoke(); }
                }
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (reg != IntPtr.Zero) UnregisterPowerSettingNotification(reg);
            DestroyHandle();
        }
    }

    public class FormSensores : Form
    {
        readonly ListView lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, ShowGroups = true };
        readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 2000 };

        public FormSensores(Func<List<string[]>> rows, Func<string> footer)
        {
            Text = "Monitor de temperaturas - todos los sensores";
            Icon = Properties.AppIcon;
            Size = new Size(860, 700);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            lv.Columns.Add("Componente", 280); lv.Columns.Add("Dato", 260); lv.Columns.Add("Valor", 270);
            Controls.Add(lv);
            var groups = new Dictionary<string, ListViewGroup>();
            Action refresh = () =>
            {
                var r = rows();
                string sig = string.Join("|", r.Select(x => x[0] + x[1] + x[2]));
                lv.BeginUpdate();
                if ((string)lv.Tag != sig)
                {
                    lv.Items.Clear(); lv.Groups.Clear(); groups.Clear();
                    foreach (var x in r)
                    {
                        if (!groups.TryGetValue(x[0], out var g)) { g = new ListViewGroup(x[0], x[0]); groups[x[0]] = g; lv.Groups.Add(g); }
                        lv.Items.Add(new ListViewItem(new[] { x[1], x[2], x[3] }, g));
                    }
                    lv.Tag = sig;
                }
                else for (int i = 0; i < r.Count; i++) lv.Items[i].SubItems[2].Text = r[i][3];
                lv.EndUpdate();
            };
            t.Tick += (s, e) => refresh();
            Shown += (s, e) => { refresh(); t.Start(); };
            FormClosed += (s, e) => t.Stop();
        }
    }
}
