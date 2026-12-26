using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace MonitorTemp
{
    // Dispositivos Bluetooth emparejados: nombre, si están conectados y su % de batería.
    //
    // De dónde sale la batería (en orden):
    //  1) La propiedad que Windows guarda en el dispositivo: DEVPKEY {104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2.
    //     Es la misma que muestra Configuración > Bluetooth. Windows la actualiza solo: en audífonos por el
    //     perfil manos libres (HFP, comando AT+IPHONEACCEV / +BIEV) y en mouse/teclados BLE leyendo su
    //     servicio de batería. Se lee con SetupAPI (rápido, sin WMI).
    //  2) Si el dispositivo es BLE, está conectado y Windows no tiene el dato: lectura directa del servicio
    //     GATT de batería (0x180F, característica 0x2A19) con la API WinRT, en tiempo real.
    // Conectado / desconectado: "System.Devices.Aep.IsConnected" del punto de asociación (WinRT DeviceInformation).
    // Historial: cada cambio de % o de conexión se agrega a %APPDATA%\MonitorTemp\bluetooth_historial.csv,
    // y el último valor conocido se recuerda aunque el dispositivo se apague.
    public class BtDevice
    {
        public string Name = "";
        public string Container = "";
        public bool Connected;
        public bool IsLe;
        public int Pct = -1;
        public string Source = "";       // "Windows" o "GATT"
        public DateTime LastPctTime;      // cuándo se obtuvo el último %
        public string AepId;
        public bool NeedsSlowRead;
        public BtDevice Copy() => (BtDevice)MemberwiseClone();
    }

    public class BtDevices : IDisposable
    {
        readonly object l = new object();
        Dictionary<string, BtDevice> devs = new Dictionary<string, BtDevice>(StringComparer.OrdinalIgnoreCase);
        readonly Timer timer;
        int running;
        public event Action Changed;
        static string StateFile => Path.Combine(Config.Dir, "bluetooth_ultimo.txt");
        static string HistFile => Path.Combine(Config.Dir, "bluetooth_historial.csv");

        // Observador de Windows: avisa cada dispositivo emparejado en cuanto lo detecta y cada vez que se conecta o
        // desconecta (FindAllAsync, en cambio, en este equipo tardaba ~30 s en devolver la lista completa).
        DeviceWatcher watcher;
        readonly Dictionary<string, DeviceInformation> aeps = new Dictionary<string, DeviceInformation>();
        DateTime lastKick = DateTime.MinValue;

        public BtDevices()
        {
            LoadState();
            timer = new Timer(_ => Refresh(), null, 2000, 30000);   // batería cada 30 s (y al cambiar algo)
            try
            {
                watcher = DeviceInformation.CreateWatcher(Aqs, Props, DeviceInformationKind.AssociationEndpoint);
                watcher.Added += (w, di) => { lock (aeps) aeps[di.Id] = di; Kick(); };
                watcher.Updated += (w, u) => { lock (aeps) if (aeps.TryGetValue(u.Id, out var di)) di.Update(u); Kick(); };
                watcher.Removed += (w, u) => { lock (aeps) aeps.Remove(u.Id); Kick(); };
                watcher.Start();
            }
            catch (Exception ex) { Log.Write("Bluetooth (observador): " + ex.Message); }
        }

        void Kick()
        {
            // varios avisos seguidos (al iniciar llegan todos juntos): una sola lectura 400 ms después
            lastKick = DateTime.Now;
            timer.Change(400, 30000);
        }

        public void RefreshSoon() => timer.Change(1500, 30000);

        public List<BtDevice> All { get { lock (l) return devs.Values.Select(d => d.Copy()).ToList(); } }
        public List<BtDevice> Connected => All.Where(d => d.Connected).OrderBy(d => d.Name).ToList();


        void Refresh()
        {
            if (Interlocked.Exchange(ref running, 1) == 1) return;
            try
            {
                var aeps = Snapshot();                                   // nombre, conexión, contenedor (del observador)
                var bat = ReadWindowsBattery();                          // contenedor -> %
                bool changed = false;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in aeps)
                {
                    string key = string.IsNullOrEmpty(a.Container) ? a.Name : a.Container;
                    if (seen.Contains(key)) { if (a.Connected) lock (l) if (devs.TryGetValue(key, out var dd)) dd.Connected = true; continue; } // BT clásico + BLE del mismo equipo
                    seen.Add(key);
                    BtDevice d;
                    lock (l) { if (!devs.TryGetValue(key, out d)) { d = new BtDevice { Container = key }; devs[key] = d; changed = true; } }
                    bool wasConn = d.Connected; int wasPct = d.Pct;
                    d.Name = a.Name; d.IsLe = a.IsLe; d.AepId = a.Id; d.Connected = a.Connected;
                    if (bat.TryGetValue(key, out int p) || bat.TryGetValue(a.Name, out p))
                    { d.Pct = p; d.Source = "Windows"; d.LastPctTime = DateTime.Now; d.NeedsSlowRead = false; }
                    else d.NeedsSlowRead = d.Connected;
                    if (wasConn != d.Connected || wasPct != d.Pct) { changed = true; History(d); }
                }
                // los que ya no aparecen (desemparejados o quitados) quedan como desconectados
                lock (l) foreach (var d in devs.Values.Where(x => x.Connected && !seen.Contains(x.Container)).ToList())
                    { d.Connected = false; changed = true; History(d); }
                // 1.ª fase: publicar ya la conexión y el % de Windows (no esperar las lecturas lentas)
                if (changed) { SaveState(); Changed?.Invoke(); changed = false; }

                // 2.ª fase: lecturas directas, cada una con tiempo máximo, para los conectados sin dato de Windows
                List<BtDevice> slow; lock (l) slow = devs.Values.Where(x => x.NeedsSlowRead).ToList();
                foreach (var d in slow)
                {
                    int wasPct = d.Pct; int v = -1; string src = "";
                    if (SonyPad.Matches(d.Name)) { v = SonyPad.ReadBattery(out bool chg); src = chg ? "control (cargando)" : "control"; }
                    else if (d.IsLe && d.AepId != null) { v = WithTimeout(ReadGatt(d.AepId), 4000); src = "GATT"; }
                    if (v >= 0) { d.Pct = v; d.Source = src; d.LastPctTime = DateTime.Now; }
                    if (wasPct != d.Pct) { changed = true; History(d); }
                }
                if (changed) { SaveState(); Changed?.Invoke(); }
            }
            catch (Exception ex) { Log.Write("Bluetooth (dispositivos): " + (ex.InnerException?.Message ?? ex.Message)); }
            finally { Interlocked.Exchange(ref running, 0); }
        }

        class Aep { public string Id, Name, Container; public bool Connected, IsLe; }

        const string ProtoClassic = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
        const string ProtoLe = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";

        static readonly string Aqs = "(System.Devices.Aep.ProtocolId:=\"" + ProtoClassic + "\" OR System.Devices.Aep.ProtocolId:=\"" + ProtoLe + "\")" +
                                     " AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";
        static readonly string[] Props = { "System.Devices.Aep.IsConnected", "System.Devices.Aep.ContainerId", "System.Devices.Aep.ProtocolId" };

        List<Aep> Snapshot()
        {
            List<DeviceInformation> found; lock (aeps) found = aeps.Values.ToList();
            var r = new List<Aep>();
            foreach (var di in found)
            {
                object c, cont, proto;
                di.Properties.TryGetValue("System.Devices.Aep.IsConnected", out c);
                di.Properties.TryGetValue("System.Devices.Aep.ContainerId", out cont);
                di.Properties.TryGetValue("System.Devices.Aep.ProtocolId", out proto);
                r.Add(new Aep
                {
                    Id = di.Id, Name = string.IsNullOrWhiteSpace(di.Name) ? "Bluetooth" : di.Name.Trim(),
                    Connected = c is bool b && b,
                    Container = cont is Guid g ? g.ToString("B") : cont?.ToString() ?? "",
                    IsLe = proto != null && proto.ToString().Equals(ProtoLe, StringComparison.OrdinalIgnoreCase) || (proto is Guid pg && pg.ToString("B").Equals(ProtoLe, StringComparison.OrdinalIgnoreCase))
                });
            }
            return r;
        }

        static int WithTimeout(Task<int> t, int ms)
        {
            try { return t.Wait(ms) ? t.Result : -1; } catch { return -1; }
        }

        // Lectura directa del servicio de batería BLE (tiempo real). -1 si no se puede.
        static async Task<int> ReadGatt(string aepId)
        {
            BluetoothLEDevice dev = null;
            try
            {
                dev = await BluetoothLEDevice.FromIdAsync(aepId);
                if (dev == null || dev.ConnectionStatus != BluetoothConnectionStatus.Connected) return -1;
                var sr = await dev.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Cached);
                if (sr.Status != GattCommunicationStatus.Success || sr.Services.Count == 0) return -1;
                using (var svc = sr.Services[0])
                {
                    var cr = await svc.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached);
                    if (cr.Status != GattCommunicationStatus.Success || cr.Characteristics.Count == 0) return -1;
                    var v = await cr.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Uncached);
                    if (v.Status != GattCommunicationStatus.Success || v.Value.Length < 1) return -1;
                    var b = new byte[1];
                    using (var rd = Windows.Storage.Streams.DataReader.FromBuffer(v.Value)) b[0] = rd.ReadByte();
                    return b[0] <= 100 ? b[0] : -1;
                }
            }
            catch { return -1; }
            finally { dev?.Dispose(); }
        }

        // ---- SetupAPI: % de batería que Windows guardó en cada dispositivo (por contenedor y por nombre) ----
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(IntPtr guid, string enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint i, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA d, ref DEVPROPKEY key, out uint type, byte[] buf, uint size, out uint req, uint flags);
        const uint DIGCF_PRESENT = 2, DIGCF_ALLCLASSES = 4;
        static DEVPROPKEY KeyBattery = new DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
        static DEVPROPKEY KeyContainer = new DEVPROPKEY("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2);
        static DEVPROPKEY KeyFriendly = new DEVPROPKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        static DEVPROPKEY KeyDesc = new DEVPROPKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);

        static Dictionary<string, int> ReadWindowsBattery()
        {
            var res = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var en in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE", "BTHHFENUM" })
            {
                IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, en, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
                if (set == IntPtr.Zero || set == new IntPtr(-1)) continue;
                try
                {
                    var d = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                    for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                    {
                        var b = Prop(set, ref d, KeyBattery);
                        if (b == null || b.Length < 1 || b[0] > 100) continue;
                        int pct = b[0];
                        var c = Prop(set, ref d, KeyContainer);
                        if (c != null && c.Length >= 16) res[new Guid(c.Take(16).ToArray()).ToString("B")] = pct;
                        string name = Str(Prop(set, ref d, KeyFriendly)) ?? Str(Prop(set, ref d, KeyDesc));
                        if (!string.IsNullOrEmpty(name)) res[name] = pct;
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
            }
            return res;
        }

        static byte[] Prop(IntPtr set, ref SP_DEVINFO_DATA d, DEVPROPKEY k)
        {
            SetupDiGetDevicePropertyW(set, ref d, ref k, out _, null, 0, out uint need, 0);
            if (need == 0 || need > 4096) return null;
            var buf = new byte[need];
            return SetupDiGetDevicePropertyW(set, ref d, ref k, out _, buf, need, out _, 0) ? buf : null;
        }
        static string Str(byte[] b) => b == null ? null : Encoding.Unicode.GetString(b).TrimEnd('\0').Trim();

        // ---- historial y último valor conocido ----
        void History(BtDevice d)
        {
            try
            {
                bool nuevo = !File.Exists(HistFile);
                string line = string.Join(";", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), d.Name.Replace(";", ","), d.Connected ? "1" : "0",
                                          d.Pct >= 0 ? d.Pct.ToString() : "", d.Source);
                File.AppendAllText(HistFile, (nuevo ? "fecha_hora;dispositivo;conectado;bateria_pct;fuente" + Environment.NewLine : "") + line + Environment.NewLine, new UTF8Encoding(true));
            }
            catch { }
        }

        void SaveState()
        {
            try
            {
                var sb = new StringBuilder();
                lock (l) foreach (var d in devs.Values)
                        if (d.Pct >= 0) sb.AppendLine(string.Join("\t", d.Container, d.Name, d.Pct, d.LastPctTime.Ticks, d.Source));
                File.WriteAllText(StateFile, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        void LoadState()
        {
            try
            {
                if (!File.Exists(StateFile)) return;
                foreach (var ln in File.ReadAllLines(StateFile))
                {
                    var p = ln.Split('\t');
                    if (p.Length < 5 || !int.TryParse(p[2], out int pct) || !long.TryParse(p[3], out long t)) continue;
                    devs[p[0]] = new BtDevice { Container = p[0], Name = p[1], Pct = pct, LastPctTime = new DateTime(t), Source = p[4] };
                }
            }
            catch { }
        }

        public static string Age(DateTime t)
        {
            if (t == DateTime.MinValue) return "";
            var s = DateTime.Now - t;
            if (s.TotalMinutes < 2) return "ahora";
            if (s.TotalMinutes < 60) return $"hace {s.TotalMinutes:0} min";
            if (s.TotalHours < 48) return $"hace {s.TotalHours:0} h";
            return $"hace {s.TotalDays:0} días";
        }

        public void Dispose() { timer.Dispose(); try { watcher?.Stop(); } catch { } }
    }

    // Controles de PlayStation (DualSense, DualSense Edge, DualShock 4): informan la batería solo dentro de su
    // reporte HID, no a Windows. Se lee con HidSharp (viene con LibreHardwareMonitor), en modo compartido.
    // Por Bluetooth el control manda un reporte corto (0x01) hasta que alguien pide el reporte de función 0x05
    // (calibración); desde ahí manda el completo (0x31 DualSense / 0x11 DualShock 4), como hacen Steam y DS4Windows.
    //   DualSense: byte 53 del reporte USB (54 por BT): nibble bajo = nivel 0–10, nibble alto = 0 descarga / 1 carga / 2 lleno.
    //   DualShock 4: byte 30 (USB) / 32 (BT): nibble bajo = nivel, bit 4 = cable conectado.
    static class SonyPad
    {
        const int Sony = 0x054C;
        static readonly int[] DualSense = { 0x0CE6, 0x0DF2 }, Ds4 = { 0x05C4, 0x09CC };

        public static bool Matches(string name) =>
            name.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Wireless Controller", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("DUALSHOCK", StringComparison.OrdinalIgnoreCase) >= 0;

        public static int ReadBattery(out bool charging)
        {
            charging = false;
            try
            {
                foreach (var dev in HidSharp.DeviceList.Local.GetHidDevices(Sony))
                {
                    bool ds = DualSense.Contains(dev.ProductID), d4 = Ds4.Contains(dev.ProductID);
                    if (!ds && !d4) continue;
                    if (!dev.TryOpen(out HidSharp.HidStream st)) continue;
                    using (st)
                    {
                        st.ReadTimeout = 600;
                        int inLen = dev.GetMaxInputReportLength();
                        bool bt = inLen > 64;   // por Bluetooth el reporte completo es de 78 bytes
                        if (bt)
                        {
                            try { var f = new byte[Math.Max(41, dev.GetMaxFeatureReportLength())]; f[0] = 0x05; st.GetFeature(f); } catch { }
                        }
                        var buf = new byte[inLen];
                        for (int i = 0; i < 12; i++)
                        {
                            int n; try { n = st.Read(buf, 0, buf.Length); } catch { break; }
                            if (n < 33) continue;
                            if (ds)
                            {
                                int idx = buf[0] == 0x31 ? 54 : buf[0] == 0x01 && n >= 64 && !bt ? 53 : -1;
                                if (idx < 0 || idx >= n) continue;
                                int lvl = buf[idx] & 0x0F, stt = buf[idx] >> 4;
                                charging = stt == 1;
                                return stt == 2 ? 100 : Math.Min(100, lvl * 10 + 5);
                            }
                            else
                            {
                                int idx = buf[0] == 0x11 ? 32 : buf[0] == 0x01 && !bt ? 30 : -1;
                                if (idx < 0 || idx >= n) continue;
                                int lvl = buf[idx] & 0x0F; bool cable = (buf[idx] & 0x10) != 0;
                                charging = cable && lvl < 11;
                                return Math.Min(100, cable ? lvl * 100 / 11 : lvl * 10 + 5);
                            }
                        }
                    }
                }
            }
            catch { }
            return -1;
        }
    }
}
