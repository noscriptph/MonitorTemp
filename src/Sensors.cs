using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using LibreHardwareMonitor.Hardware;

namespace MonitorTemp
{
    public enum Kind { Cpu, GpuI, GpuD, Ssd, Ram, Omen, Board }

    public class Reading
    {
        public string Key;     // identificador estable (para ocultar/mostrar en la rotación)
        public string Short;   // texto corto para el ícono cuadrado de la bandeja (máx. 4 letras)
        public string Name;    // nombre para el indicador ancho: "CPU", "GPU NVIDIA", "SSD C:"...
        public string Detail;  // nombre completo del componente
        public Kind Kind;
        public float Value;    // °C
        public float? Power;   // W, si el componente informa su consumo
        public float? Load;    // % de uso (se muestra cuando no hay sensor de temperatura, ej. GPU Intel)
        public bool HasTemp => !float.IsNaN(Value);
        public bool Approx;    // temperatura aproximada (ej. GPU Intel = chip del CPU)
        public List<string> Extra = new List<string>();

        // 0 = normal, 1 = tibio, 2 = caliente, 3 = peligroso. Umbrales según el tipo de componente.
        public int Severity
        {
            get
            {
                float[] t;
                switch (Kind)
                {
                    case Kind.Cpu: case Kind.GpuI: t = new float[] { 70, 85, 95 }; break;   // Intel HX: TjMax 100 °C
                    case Kind.GpuD: t = new float[] { 70, 80, 87 }; break;                 // RTX laptop: límite ~87 °C
                    case Kind.Ssd: t = new float[] { 50, 60, 70 }; break;                  // NVMe: se frena sobre ~70 °C
                    case Kind.Ram: t = new float[] { 60, 70, 80 }; break;
                    default: t = new float[] { 60, 70, 80 }; break;                        // placa / ACPI / sensor OMEN
                }
                if (float.IsNaN(Value)) return 0;
                return Value >= t[2] ? 3 : Value >= t[1] ? 2 : Value >= t[0] ? 1 : 0;
            }
        }
    }

    // Lee las temperaturas como LibreHardwareMonitor, FanControl, HWiNFO:
    // CPU por registros MSR (driver PawnIO), GPU NVIDIA por NVAPI, discos por SMART,
    // más el sensor del BIOS HP (OMEN) y las zonas térmicas ACPI de la placa.
    public class Sensors : IDisposable
    {
        readonly Computer pc;
        readonly HpBios bios;
        public bool CpuDriverOk { get; private set; } = true;
        public List<string[]> Rows { get; private set; } = new List<string[]>();
        Dictionary<string, string> letters = new Dictionary<string, string>();
        DateTime lettersAt = DateTime.MinValue;
        int tick; List<Reading> acpiCache = new List<Reading>(); List<string[]> acpiRows = new List<string[]>();

        public Sensors(HpBios bios)
        {
            this.bios = bios;
            pc = new Computer
            {
                IsCpuEnabled = true, IsGpuEnabled = true, IsStorageEnabled = true,
                IsMotherboardEnabled = true, IsMemoryEnabled = true,
                IsControllerEnabled = false, IsNetworkEnabled = false, IsBatteryEnabled = false, IsPsuEnabled = false,
            };
            try { pc.Open(); } catch (Exception ex) { Log.Write("Error al abrir sensores: " + ex.Message); }
        }

        // Excluye umbrales (límite, crítico, advertencia): no son temperaturas actuales
        static bool IsThreshold(string n) =>
            n.IndexOf("Limit", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Threshold", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Resolution", StringComparison.OrdinalIgnoreCase) >= 0 || n.EndsWith(" High", StringComparison.OrdinalIgnoreCase) ||
            n.EndsWith(" Low", StringComparison.OrdinalIgnoreCase);

        static IEnumerable<ISensor> Temps(IHardware h) =>
            h.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value > 0 && s.Value < 130 && !IsThreshold(s.Name))
             .Concat(h.SubHardware.SelectMany(Temps));

        static IEnumerable<ISensor> Powers(IHardware h) =>
            h.Sensors.Where(s => s.SensorType == SensorType.Power && s.Value.HasValue && s.Value >= 0 && s.Value < 1000)
             .Concat(h.SubHardware.SelectMany(Powers));

        static float? Pw(List<ISensor> p, params string[] names)
        {
            foreach (var n in names)
            {
                var s = p.FirstOrDefault(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (s != null) return s.Value;
            }
            return null;
        }

        public float? CpuWatts { get; private set; }
        public float? GpuWatts { get; private set; }

        static string Fmt(ISensor s) => s.Name + ": " + Math.Round(s.Value.Value) + "°C";

        static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        // N.º de disco físico de Windows -> letras ("C: D:"), por WMI (disco -> particiones -> unidades). Respaldo.
        Dictionary<int, string> lettersByIndex = new Dictionary<int, string>();
        void RefreshLetters()
        {
            if ((DateTime.Now - lettersAt).TotalSeconds < 60) return;
            lettersAt = DateTime.Now;
            var map = new Dictionary<int, List<string>>();
            try
            {
                // Clase de almacenamiento moderna: número de disco y letra directo, sin asociaciones
                using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
                    foreach (ManagementObject p in q.Get())
                    {
                        int dn = Convert.ToInt32(p["DiskNumber"]);
                        char dl = Convert.ToChar(p["DriveLetter"] ?? '\0');
                        if (!char.IsLetter(dl)) continue;
                        if (!map.TryGetValue(dn, out var l)) map[dn] = l = new List<string>();
                        l.Add(char.ToUpperInvariant(dl) + ":");
                    }
            }
            catch (Exception ex) { Log.Write("No se pudieron leer las letras de unidad (MSFT_Partition): " + ex.Message); }
            lettersByIndex = map.ToDictionary(k => k.Key, k => string.Join(" ", k.Value.OrderBy(x => x)));
        }

        // Letras del disco: primero desde la propia librería (DiskInfoToolkit: Storage.Partitions[].DriveLetter),
        // si no, por el número de disco físico (Storage.DriveNumber) contra WMI.
        string LettersFor(IHardware h)
        {
            try
            {
                const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var st = h.GetType().GetProperty("Storage", BF)?.GetValue(h);
                if (st != null)
                {
                    var ls = new List<string>();
                    if (st.GetType().GetProperty("Partitions", BF)?.GetValue(st) is System.Collections.IEnumerable parts)
                        foreach (var p in parts)
                        {
                            var dl = p?.GetType().GetProperty("DriveLetter", BF)?.GetValue(p);
                            string t = dl?.ToString().Trim().TrimEnd(':', '\\');
                            if (!string.IsNullOrEmpty(t) && t != "\0" && char.IsLetter(t[0])) ls.Add(t.Substring(0, 1).ToUpperInvariant() + ":");
                        }
                    if (ls.Count > 0) { ls.Sort(); return string.Join(" ", ls.Distinct()); }
                    var dn = st.GetType().GetProperty("DriveNumber", BF)?.GetValue(st);
                    if (dn != null && lettersByIndex.TryGetValue(Convert.ToInt32(dn), out var w) && w.Length > 0) return w;
                }
            }
            catch (Exception ex) { Log.Write("Letras de disco: " + ex.Message); }
            return "";
        }

        public List<Reading> Read()
        {
            var list = new List<Reading>();
            var rows = new List<string[]>();
            var rank = new Dictionary<string, int>();
            int ssd = 0, gpuI = 0, gpuD = 0;
            float? cpuW = null, gpuW = null, cpuGfxW = null, memLoad = null, cpuPkg = null;
            RefreshLetters();
            bool slow = tick++ % 5 == 0; // discos, RAM, placa y ACPI cambian lento: cada ~10 s
            try
            {
                foreach (var h in pc.Hardware)
                {
                    bool slowHw = h.HardwareType == HardwareType.Storage || h.HardwareType == HardwareType.Memory || h.HardwareType == HardwareType.Motherboard;
                    if (!slowHw || slow) { try { h.Update(); foreach (var sh in h.SubHardware) sh.Update(); } catch { continue; } }
                    var t = Temps(h).ToList();
                    var pw = Powers(h).ToList();
                    rank[h.Name] = h.HardwareType == HardwareType.Cpu ? 0 : h.HardwareType == HardwareType.GpuIntel ? 1 :
                                   (h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuAmd) ? 2 :
                                   h.HardwareType == HardwareType.Storage ? 4 : h.HardwareType == HardwareType.Memory ? 5 : 6;
                    foreach (var s in t) rows.Add(new[] { "Temperaturas", h.Name, s.Name, Math.Round(s.Value.Value, 1) + " °C" });
                    foreach (var s in pw) rows.Add(new[] { "Consumo", h.Name, s.Name, Math.Round(s.Value.Value, 1) + " W" });
                    if (h.HardwareType == HardwareType.Cpu || h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.Memory || h.HardwareType == HardwareType.Storage)
                        foreach (var l in h.Sensors.Where(x => x.SensorType == SensorType.Load && x.Value.HasValue &&
                                 (x.Name.IndexOf("Total", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0 && h.HardwareType != HardwareType.Cpu ||
                                  x.Name.IndexOf("Memory", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("Used Space", StringComparison.OrdinalIgnoreCase) >= 0)))
                            rows.Add(new[] { "Uso", h.Name, l.Name, Math.Round(l.Value.Value) + " %" });
                    foreach (var f in h.Sensors.Concat(h.SubHardware.SelectMany(x => x.Sensors)).Where(x => x.SensorType == SensorType.Fan && x.Value.HasValue))
                        rows.Add(new[] { "Ventiladores", h.Name, f.Name, Math.Round(f.Value.Value) + " rpm" });

                    if (h.HardwareType == HardwareType.Cpu)
                    {
                        if (t.Count == 0) { CpuDriverOk = false; continue; }
                        CpuDriverOk = true;
                        var main = t.FirstOrDefault(s => s.Name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0)
                                ?? t.FirstOrDefault(s => s.Name.IndexOf("Tctl", StringComparison.OrdinalIgnoreCase) >= 0)
                                ?? t.FirstOrDefault(s => s.Name.IndexOf("Max", StringComparison.OrdinalIgnoreCase) >= 0)
                                ?? t.OrderByDescending(s => s.Value).First();
                        var r = new Reading { Key = "CPU", Short = "CPU", Name = "CPU", Kind = Kind.Cpu, Detail = h.Name, Value = main.Value.Value,
                                              Power = Pw(pw, "CPU Package", "Package") };
                        cpuW = r.Power; cpuPkg = r.Value;
                        cpuGfxW = Pw(pw, "CPU Graphics", "Graphics");
                        var hot = t.Where(s => s.Name.StartsWith("P-Core") || s.Name.StartsWith("E-Core") || s.Name.StartsWith("CPU Core"));
                        if (hot.Any()) { var m = hot.OrderByDescending(s => s.Value).First(); r.Extra.Add("Núcleo más caliente (" + m.Name + "): " + Math.Round(m.Value.Value) + "°C"); }
                        list.Add(r);
                        var gt = t.FirstOrDefault(s => s.Name.IndexOf("Graphics", StringComparison.OrdinalIgnoreCase) >= 0 || s.Name.StartsWith("GT"));
                        if (gt != null) list.Add(new Reading { Key = "GPUi", Short = "GPUi", Name = "GPU Intel", Kind = Kind.GpuI, Detail = h.Name + " (gráfica integrada)", Value = gt.Value.Value,
                                                               Power = Pw(pw, "CPU Graphics", "Graphics") });
                    }
                    else if (h.HardwareType == HardwareType.GpuIntel && t.Count == 0)
                    {
                        // La GPU Intel integrada no tiene sensor de temperatura propio (comparte chip con el CPU):
                        // se muestra su uso (%) y su consumo (W)
                        if (list.Any(x => x.Kind == Kind.GpuI)) continue;
                        var loads = h.Sensors.Concat(h.SubHardware.SelectMany(x => x.Sensors))
                                     .Where(x => x.SensorType == SensorType.Load && x.Value.HasValue).ToList();
                        foreach (var l in loads) rows.Add(new[] { "Uso", h.Name, l.Name, Math.Round(l.Value.Value) + " %" });
                        var ld = loads.FirstOrDefault(x => x.Name.Equals("D3D 3D", StringComparison.OrdinalIgnoreCase))
                              ?? loads.FirstOrDefault(x => x.Name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                              ?? loads.OrderByDescending(x => x.Value).FirstOrDefault();
                        list.Add(new Reading { Key = "GPUi", Short = "GPUi", Name = "GPU Intel", Kind = Kind.GpuI, Value = cpuPkg ?? float.NaN, Approx = cpuPkg.HasValue,
                            Detail = h.Name + " (integrada en el chip del CPU: no tiene sensor propio, se muestra ≈ la temperatura del chip)",
                            Load = ld?.Value, Power = Pw(pw, "GPU Power", "GPU Package") ?? cpuGfxW });
                    }
                    else if (h.HardwareType == HardwareType.GpuIntel || h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuAmd)
                    {
                        if (t.Count == 0) continue;
                        bool integrated = h.HardwareType == HardwareType.GpuIntel ||
                                          (h.HardwareType == HardwareType.GpuAmd && h.Name.IndexOf("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) >= 0);
                        var main = t.FirstOrDefault(s => s.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase)) ?? t.OrderByDescending(s => s.Value).First();
                        string brand = h.HardwareType == HardwareType.GpuNvidia ? "NVIDIA" : h.HardwareType == HardwareType.GpuAmd ? "AMD" : "Intel";
                        var r = integrated
                            ? new Reading { Key = "GPUi" + (++gpuI > 1 ? gpuI.ToString() : ""), Short = "GPUi", Name = "GPU " + brand, Kind = Kind.GpuI }
                            : new Reading { Key = "GPUd" + (++gpuD > 1 ? gpuD.ToString() : ""), Short = "GPUd", Name = "GPU " + brand, Kind = Kind.GpuD };
                        r.Detail = h.Name; r.Value = main.Value.Value;
                        r.Power = Pw(pw, "GPU Package", "GPU Board Power", "GPU Power", "GPU Total", "GPU Core");
                        if (!integrated) gpuW = (gpuW ?? 0) + (r.Power ?? 0);
                        foreach (var s in t.Where(s => s != main)) r.Extra.Add(Fmt(s));
                        list.Add(r);
                    }
                    else if (h.HardwareType == HardwareType.Storage)
                    {
                        if (t.Count == 0) continue;
                        var main = t.FirstOrDefault(s => s.Name.Equals("Temperature", StringComparison.OrdinalIgnoreCase)) ?? t.First();
                        ssd++;
                        string lt = LettersFor(h);
                        string first = lt.Split(' ').FirstOrDefault() ?? "";
                        var r = new Reading
                        {
                            Key = "SSD:" + Norm(h.Name) + ":" + ssd,
                            Short = first.Length > 0 ? first : "SSD" + ssd,
                            Name = "SSD " + (lt.Length > 0 ? lt : ssd.ToString()),
                            Kind = Kind.Ssd, Detail = h.Name + (lt.Length > 0 ? "  (" + lt + ")" : ""), Value = main.Value.Value
                        };
                        foreach (var s in t.Where(s => s != main)) r.Extra.Add(Fmt(s));
                        var used = h.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Value.HasValue && x.Name.IndexOf("Used Space", StringComparison.OrdinalIgnoreCase) >= 0);
                        if (used != null) r.Load = used.Value;
                        list.Add(r);
                    }
                    else if (h.HardwareType == HardwareType.Memory)
                    {
                        // "Generic Memory" trae el % de uso; los módulos (DIMM) traen la temperatura del sensor SPD
                        var ml = h.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Load && x.Value.HasValue && x.Name.Equals("Memory", StringComparison.OrdinalIgnoreCase));
                        if (ml != null) memLoad = ml.Value;
                        if (t.Count == 0) continue;
                        var m = t.OrderByDescending(s => s.Value).First(); // ya sin umbrales: temperatura actual más alta de los módulos
                        var ram = list.FirstOrDefault(x => x.Key == "RAM");
                        if (ram == null) list.Add(new Reading { Key = "RAM", Short = "RAM", Name = "RAM", Kind = Kind.Ram, Detail = h.Name + " (sensor " + m.Name + ")", Value = m.Value.Value });
                        else if (m.Value.Value > ram.Value) ram.Value = m.Value.Value;
                    }
                    else if (h.HardwareType == HardwareType.Motherboard)
                    {
                        if (t.Count == 0) continue;
                        var m = t.OrderByDescending(s => s.Value).First();
                        var r = new Reading { Key = "PLACA", Short = "PLC", Name = "Placa", Kind = Kind.Board, Detail = h.Name + " - " + m.Name, Value = m.Value.Value };
                        foreach (var s in t.Where(s => s != m)) r.Extra.Add(Fmt(s));
                        list.Add(r);
                    }
                }
            }
            catch (Exception ex) { Log.Write("Error leyendo sensores: " + ex.Message); }

            var ramR = list.FirstOrDefault(x => x.Key == "RAM");
            if (ramR != null) ramR.Load = memLoad;
            else if (memLoad.HasValue) list.Add(new Reading { Key = "RAM", Short = "RAM", Name = "RAM", Kind = Kind.Ram, Value = float.NaN, Load = memLoad, Detail = "Memoria (sin sensor de temperatura)" });

            var hp = bios?.Temperature();
            if (hp.HasValue)
            {
                rows.Add(new[] { "Temperaturas", "BIOS HP OMEN", "Sensor térmico (controla los ventiladores)", hp.Value + " °C" });
                list.Add(new Reading { Key = "OMEN", Short = "OMEN", Name = "OMEN", Kind = Kind.Omen, Detail = "Sensor térmico del BIOS HP (es el que usa para mover los ventiladores)", Value = hp.Value });
            }

            // Zonas térmicas ACPI: sensores que la placa/BIOS informa a Windows (zona del chipset o chasis).
            if (slow)
            {
                acpiCache = new List<Reading>(); acpiRows = new List<string[]>();
                try
                {
                    using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                    {
                        int n = 0;
                        foreach (ManagementObject o in q.Get())
                        {
                            double c = Convert.ToDouble(o["CurrentTemperature"]) / 10.0 - 273.15;
                            if (c <= 5 || c >= 120) continue;
                            n++;
                            string zone = o["InstanceName"].ToString();
                            // "ACPI\ThermalZone\TZ00_0" -> "TZ00"
                            string tz = zone.Split('\\').Last(); int us = tz.LastIndexOf('_'); if (us > 0) tz = tz.Substring(0, us);
                            acpiRows.Add(new[] { "Temperaturas", "Placa: zona térmica ACPI", tz + "  (" + zone + ")", Math.Round(c, 1) + " °C" });
                            acpiCache.Add(new Reading { Key = "ACPI" + n, Short = "PL" + n, Name = "Placa (" + tz + ")", Kind = Kind.Board,
                                Detail = "Zona térmica ACPI " + tz + ": sensor genérico de la placa que informa el BIOS (chasis/chipset), poco preciso", Value = (float)c });
                        }
                    }
                }
                catch { }
            }
            list.AddRange(acpiCache); rows.AddRange(acpiRows);
            rank["BIOS HP OMEN"] = 3; rank["Placa: zona térmica ACPI"] = 7;
            // Orden fijo: CPU, GPU Intel, GPU dedicada, OMEN, SSD (por letra), RAM, placa
            Func<Reading, int> order = r => r.Kind == Kind.Cpu ? 0 : r.Kind == Kind.GpuI ? 1 : r.Kind == Kind.GpuD ? 2 :
                                             r.Kind == Kind.Omen ? 3 : r.Kind == Kind.Ssd ? 4 : r.Kind == Kind.Ram ? 5 : 6;
            list = list.Select((r, i) => new { r, i })
                       .OrderBy(x => order(x.r))
                       .ThenBy(x => x.r.Kind == Kind.Ssd && x.r.Short.EndsWith(":") ? x.r.Short : "~" + x.i.ToString("D3"))
                       .ThenBy(x => x.i).Select(x => x.r).ToList();
            string[] gorder = { "Temperaturas", "Consumo", "Uso", "Ventiladores" };
            rows = rows.Select((r, i) => new { r, i })
                       .OrderBy(x => Array.IndexOf(gorder, x.r[0]) < 0 ? 99 : Array.IndexOf(gorder, x.r[0]))
                       .ThenBy(x => rank.TryGetValue(x.r[1], out var k) ? k : 6).ThenBy(x => x.i).Select(x => x.r).ToList();
            Rows = rows;
            CpuWatts = cpuW; GpuWatts = gpuW;
            return list;
        }

        public void Dispose() { try { pc.Close(); } catch { } }
    }
}
