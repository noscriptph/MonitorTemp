using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorTemp
{
    // Diagnóstico del cargador: guarda lo necesario para encontrar dónde guarda el EC de este HP
    // el contrato USB-C Power Delivery (voltaje, corriente, potencia), comparando capturas con distintos cargadores.
    public static class DiagCharger
    {
        // En el notebook del usuario va al repositorio; en otros PC, a %APPDATA%\MonitorTemp\diagnostico
        public static string RepoDir => Directory.Exists(@"D:\PROYECTOS\repositorios\MonitorTemp") ? @"D:\PROYECTOS\repositorios\MonitorTemp" : null;
        public static string Folder => Directory.Exists(@"D:\PROYECTOS\repositorios\MonitorTemp")
            ? @"D:\PROYECTOS\repositorios\MonitorTemp\diagnostico"
            : Path.Combine(Config.Dir, "diagnostico");

        // Lectura del EC por los puertos ACPI estándar 0x62/0x66 usando el driver PawnIO (solo lectura).
        static byte[] ReadEc(StringBuilder log, Action<int, string> progress)
        {
            var mutex = new Mutex(false, @"Global\Access_EC"); // mismo candado que usan LibreHardwareMonitor, OmenMon, HWiNFO
            bool got = false;
            LibreHardwareMonitor.PawnIo.LpcAcpiEc ec = null;
            try
            {
                got = mutex.WaitOne(500);
                ec = new LibreHardwareMonitor.PawnIo.LpcAcpiEc();
                var data = new byte[256];
                int fails = 0;
                for (int r = 0; r < 256; r++)
                {
                    if ((r & 15) == 0) progress?.Invoke(35 + r * 50 / 256, $"Leyendo registros del EC ({r}/256)...");
                    int v = ReadByte(ec, (byte)r);
                    if (v < 0) { fails++; data[r] = 0; } else data[r] = (byte)v;
                }
                log.AppendLine($"EC leído: 256 registros, {fails} fallidos" + (got ? "" : " (sin candado Access_EC)"));
                return data;
            }
            catch (Exception ex) { log.AppendLine("EC: no se pudo leer: " + ex.Message); return null; }
            finally
            {
                try { ec?.Close(); } catch { }
                if (got) mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }

        const byte SC = 0x66, DATA = 0x62, IBF = 0x02, OBF = 0x01, RD_EC = 0x80;

        static bool Wait(LibreHardwareMonitor.PawnIo.LpcAcpiEc ec, byte mask, bool set)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 20)       // máx. 20 ms por espera
            {
                byte st = ec.ReadPort(SC);
                if (((st & mask) != 0) == set) return true;
                Thread.SpinWait(200);
            }
            return false;
        }

        static int ReadByte(LibreHardwareMonitor.PawnIo.LpcAcpiEc ec, byte reg)
        {
            for (int t = 0; t < 3; t++)
            {
                if (!Wait(ec, IBF, false)) continue;
                ec.WritePort(SC, RD_EC);
                if (!Wait(ec, IBF, false)) continue;
                ec.WritePort(DATA, reg);
                if (!Wait(ec, OBF, true)) continue;
                return ec.ReadPort(DATA);
            }
            return -1;
        }

        // Tablas ACPI que Windows guarda en el registro (DSDT, FACP, RSDT...). La DSDT contiene los nombres de los campos del EC.
        static void DumpAcpiTables(string dir, StringBuilder log)
        {
            try
            {
                using (var acpi = Registry.LocalMachine.OpenSubKey(@"HARDWARE\ACPI"))
                    foreach (var table in acpi.GetSubKeyNames())
                        using (var t = acpi.OpenSubKey(table))
                            foreach (var oem in t.GetSubKeyNames())
                                using (var o = t.OpenSubKey(oem))
                                    foreach (var id in o.GetSubKeyNames())
                                        using (var i = o.OpenSubKey(id))
                                            foreach (var rev in i.GetSubKeyNames())
                                                using (var rk = i.OpenSubKey(rev))
                                                    if (rk.GetValue("00000000") is byte[] b)
                                                    {
                                                        File.WriteAllBytes(Path.Combine(dir, $"{table}_{oem}_{id}_{rev}.aml".Replace(' ', '_')), b);
                                                        log.AppendLine($"ACPI {table} {oem} {id} rev {rev}: {b.Length} bytes");
                                                    }
            }
            catch (Exception ex) { log.AppendLine("ACPI: " + ex.Message); }
        }

        static string Hex(byte[] b) => b == null ? "(sin datos)" : string.Join(" ", b.Select(x => x.ToString("X2")));

        static string HexTable(byte[] b)
        {
            if (b == null) return "(sin datos)";
            var sb = new StringBuilder("     00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F\r\n");
            for (int r = 0; r < b.Length; r += 16)
                sb.AppendLine(r.ToString("X2") + ":  " + string.Join(" ", b.Skip(r).Take(16).Select(x => x.ToString("X2"))));
            return sb.ToString();
        }

        public class Result
        {
            public string Dir, Summary;
            public List<string[]> Rows = new List<string[]>(); // [dato, valor, explicación]
        }

        public static Result Capture(HpBios bios, string label, Action<int, string> progress = null)
        {
            var res = new Result();
            progress?.Invoke(2, "Preparando...");
            string dir = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "_" + label);
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            log.AppendLine("Diagnóstico de cargador - " + DateTime.Now + " - etiqueta: " + label);

            progress?.Invoke(5, "Consultando Windows y la batería...");
            var ps = SystemInformation.PowerStatus;
            log.AppendLine($"Windows: cargador {(ps.PowerLineStatus)}, batería {ps.BatteryLifePercent:P0}, estado {ps.BatteryChargeStatus}");
            var bat = Battery.Read();
            log.AppendLine($"BatteryStatus WMI: cargando={bat.Charging} {bat.ChargeW:0.0} W, descargando={bat.Discharging} {bat.DischargeW:0.0} W");

            progress?.Invoke(12, "Consultando el BIOS HP (adaptador)...");
            int ad = bios.AdapterInfo(out int adW);
            res.Rows.Add(new[] { "Cargador conectado", ps.PowerLineStatus == PowerLineStatus.Online ? "Sí" : "No", "Según Windows" });
            res.Rows.Add(new[] { "Tipo / estado (BIOS, GADS)", ad + " = " + HpBios.AdapterText(ad), "1 = original OK · 2 = insuficiente · 3 = batería · 5 = USB-C/PD" });
            res.Rows.Add(new[] { "Potencia del adaptador (ADPW)", adW > 0 ? adW + " W" : "no informada", "Lo que el cargador puede entregar como máximo" });
            res.Rows.Add(new[] { "Entra a la batería (Windows)", bat.Charging ? $"+{bat.ChargeW:0.0} W" : bat.Discharging ? $"-{bat.DischargeW:0.0} W (sale)" : "0 W", "Medido por el chip de la batería" });
            log.AppendLine($"BIOS HP adaptador (GSAS, Cmd1 0x0F): GADS={ad} ({HpBios.AdapterText(ad)}), ADPW={adW} W");
            var br = bios.BatteryRaw();
            if (br != null && br.Length >= 0x10)
            {
                int mv = br[0x0C] | br[0x0D] << 8; short ma = (short)(br[0x0E] | br[0x0F] << 8);
                log.AppendLine($"BIOS HP batería: {mv} mV, {ma} mA  => {mv * ma / 1e6:0.0} W, temp {br[0x0A]} °C");
                res.Rows.Add(new[] { "Batería (BIOS)", $"{mv / 1000.0:0.00} V × {ma / 1000.0:0.00} A = {mv * ma / 1e6:0.0} W", $"Temperatura de la batería {br[0x0A]} °C" });
            }
            File.WriteAllText(Path.Combine(dir, "bios_bateria_7.txt"), Hex(br));
            File.WriteAllText(Path.Combine(dir, "bios_sistema_28.txt"), Hex(bios.SystemRaw()));

            progress?.Invoke(22, "Buscando el controlador USB-C (UCSI)...");
            // Dispositivos USB-C / UCSI
            bool ucsi = false;
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID, Status FROM Win32_PnPEntity"))
                    foreach (ManagementObject o in q.Get())
                    {
                        string n = (o["Name"] ?? "").ToString(), id = (o["PNPDeviceID"] ?? "").ToString();
                        if ((n + id).IndexOf("UCSI", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Connector Manager", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            id.StartsWith(@"ACPI\USBC", StringComparison.OrdinalIgnoreCase) || n.IndexOf("Type-C", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Billboard", StringComparison.OrdinalIgnoreCase) >= 0)
                        { log.AppendLine($"USB-C: {n} | {id} | {o["Status"]}"); if (id.StartsWith(@"ACPI\USBC", StringComparison.OrdinalIgnoreCase)) ucsi = true; }
                    }
            }
            catch (Exception ex) { log.AppendLine("USB-C: " + ex.Message); }

            res.Rows.Add(new[] { "Controlador USB-C (UCSI)", ucsi ? "Presente (ACPI\\USBC000)" : "No encontrado", "Negocia Power Delivery con el cargador" });
            progress?.Invoke(35, "Leyendo registros del EC...");
            var ecData = ReadEc(log, progress);
            if (ecData != null)
            {
                File.WriteAllBytes(Path.Combine(dir, "ec.bin"), ecData);
                File.WriteAllText(Path.Combine(dir, "ec.txt"), HexTable(ecData));
                // Campos del EC según la DSDT de HP (región H2RM, 0xFD400600)
                byte b84 = ecData[0x84], b98 = ecData[0x98];
                log.AppendLine($"EC 0x84: RPWR={b84 & 1} ADID={(b84 >> 1) & 7} BTAP={(b84 >> 4) & 3}");
                log.AppendLine($"EC 0x98: PDAD={b98 & 1} PDAN={(b98 >> 1) & 1} PDAH={(b98 >> 2) & 1} PDAL={(b98 >> 3) & 1}");
                res.Rows.Add(new[] { "Adaptador PD detectado (EC PDAD)", (b98 & 1) == 1 ? "Sí" : "No", "Bit 0 del registro 0x98" });
                res.Rows.Add(new[] { "PD de baja potencia (EC PDAL)", ((b98 >> 3) & 1) == 1 ? "Sí" : "No", "Bit 3 de 0x98: el cargador no alcanza para uso pesado" });
                res.Rows.Add(new[] { "PD alta potencia / no válido (PDAH / PDAN)", $"{(b98 >> 2) & 1} / {(b98 >> 1) & 1}", "Bits 2 y 1 de 0x98" });
                res.Rows.Add(new[] { "ID del adaptador (EC ADID)", ((b84 >> 1) & 7).ToString(), "Registro 0x84, bits 1-3" });
                log.AppendLine($"EC temperaturas: IRTP={ecData[0xDA]} DTMP={ecData[0xDB]} LTMP={ecData[0xDC]} PCH(0xE3)={ecData[0xE3]} °C");
            }
            else res.Rows.Add(new[] { "Registros del EC", "No se pudieron leer", "El EC estaba ocupado; vuelve a intentar" });
            progress?.Invoke(88, "Guardando tablas ACPI...");
            DumpAcpiTables(dir, log);
            File.WriteAllText(Path.Combine(dir, "resumen.txt"), log.ToString());
            Log.Write("Diagnóstico de cargador guardado en " + dir);
            progress?.Invoke(100, "Listo");
            res.Dir = dir; res.Summary = log.ToString();
            return res;
        }
    }

    // Ventana del analizador: barra de progreso mientras lee y luego la tabla de resultados
    public class FormAnalizador : Form
    {
        readonly ProgressBar bar = new ProgressBar { Dock = DockStyle.Top, Height = 22, Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
        readonly Label step = new Label { Dock = DockStyle.Top, Height = 26, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, Text = "Iniciando..." };
        readonly ListView lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, Visible = false };
        readonly Button open = new Button { Text = "Abrir carpeta de la captura", Dock = DockStyle.Bottom, Height = 32, Enabled = false };

        public FormAnalizador(HpBios bios, object sync)
        {
            Text = "Analizador de carga USB-C / Power Delivery";
            Icon = Properties.AppIcon;
            Size = new System.Drawing.Size(820, 460);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new System.Drawing.Font("Segoe UI", 9.5f);
            Padding = new Padding(8);
            lv.Columns.Add("Dato", 250); lv.Columns.Add("Valor", 250); lv.Columns.Add("Qué significa", 290);
            Controls.Add(lv); Controls.Add(open); Controls.Add(step); Controls.Add(bar);

            // etiqueta automática según lo conectado
            var ps = SystemInformation.PowerStatus;
            int ad = bios.AdapterInfo(out _);
            string label = ps.PowerLineStatus != PowerLineStatus.Online ? "bateria" : ad == 5 ? "usbc" : ad == 1 ? "original" : "cargador" + ad;

            string dir = null;
            open.Click += (s, e) => { if (dir != null) try { System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\""); } catch { } };
            Shown += (s, e) => ThreadPool.QueueUserWorkItem(_ =>
            {
                DiagCharger.Result r = null;
                try
                {
                    lock (sync)
                        r = DiagCharger.Capture(bios, label, (pct, txt) =>
                        {
                            try { BeginInvoke(new Action(() => { bar.Value = Math.Max(0, Math.Min(100, pct)); step.Text = txt; })); } catch { }
                        });
                }
                catch (Exception ex) { try { BeginInvoke(new Action(() => step.Text = "Error: " + ex.Message)); } catch { } return; }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        dir = r.Dir;
                        bar.Visible = false;
                        step.Text = "Captura \"" + label + "\" guardada. Haz otra con el otro cargador para comparar.";
                        foreach (var row in r.Rows) lv.Items.Add(new ListViewItem(row));
                        lv.Visible = true; open.Enabled = true;
                    }));
                }
                catch { }
            });
        }
    }
}
