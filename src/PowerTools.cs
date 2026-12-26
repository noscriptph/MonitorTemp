using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Radios;

namespace MonitorTemp
{
    public static class Bluetooth
    {
        static async Task<List<Radio>> BtRadios()
        {
            try { await Radio.RequestAccessAsync(); } catch { }
            var all = await Radio.GetRadiosAsync();
            return all.Where(r => r.Kind == RadioKind.Bluetooth).ToList();
        }

        public static bool? IsOn()
        {
            try
            {
                var r = Task.Run(BtRadios).Result;
                if (r.Count == 0) return null;
                return r.Any(x => x.State == RadioState.On);
            }
            catch (Exception ex) { Log.Write("Bluetooth (estado): " + ex.Message); return null; }
        }

        public static bool Set(bool on)
        {
            try
            {
                var ok = Task.Run(async () =>
                {
                    bool all = true;
                    foreach (var r in await BtRadios())
                    {
                        var res = await r.SetStateAsync(on ? RadioState.On : RadioState.Off);
                        if (res != RadioAccessStatus.Allowed) all = false;
                    }
                    return all;
                }).Wait(5000);
                Log.Write("Bluetooth " + (on ? "encendido" : "apagado"));
                return ok;
            }
            catch (Exception ex) { Log.Write("Bluetooth (cambio): " + ex.Message); return false; }
        }
    }

    public static class Wake
    {
        static string PowerCfg(string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("powercfg.exe", args)
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000); return o;
            }
            catch { return ""; }
        }

        static bool IsBt(string name) =>
            name.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0;

        // Quita el permiso de despertar el PC a los dispositivos Bluetooth (radio, mouse, teclado BT).
        public static List<string> DisableBtWake()
        {
            var done = new List<string>();
            foreach (var line in PowerCfg("/devicequery wake_armed").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
                if (IsBt(line)) { PowerCfg("/devicedisablewake \"" + line + "\""); done.Add(line); }
            Log.Write("Despertar por Bluetooth desactivado en: " + string.Join("; ", done));
            return done;
        }

        public static void Restore(IEnumerable<string> devices)
        {
            foreach (var d in devices.Where(x => !string.IsNullOrWhiteSpace(x)))
                PowerCfg("/deviceenablewake \"" + d + "\"");
        }
    }

    public static class Displays
    {
        // true si hay algún monitor externo activo (HDMI, DisplayPort, USB-C...)
        public static bool ExternalActive()
        {
            try
            {
                using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT Active, VideoOutputTechnology FROM WmiMonitorConnectionParams"))
                    foreach (ManagementObject o in q.Get())
                    {
                        if (!(o["Active"] is bool a) || !a) continue;
                        long tech = Convert.ToInt64(o["VideoOutputTechnology"]);
                        // internos: 0x80000000 (INTERNAL), 6 (LVDS), 11 (DP integrado/eDP), 13 (UDI integrado)
                        if (tech != 0x80000000L && tech != -2147483648L && tech != 6 && tech != 11 && tech != 13) return true;
                    }
            }
            catch { }
            return false;
        }
    }

    public static class Sleep
    {
        public static void Now(bool hibernate)
        {
            Log.Write(hibernate ? "Hibernando" : "Suspendiendo");
            bool ok = Application.SetSuspendState(hibernate ? PowerState.Hibernate : PowerState.Suspend, false, false);
            if (!ok && !hibernate)
            {
                Log.Write("La suspensión falló; se intenta hibernar");
                Application.SetSuspendState(PowerState.Hibernate, false, false);
            }
        }
    }

    // Alarma corta: grupos de tres pitidos agudos (2000/2600/2000 Hz). El sonido se genera en memoria.
    // Suena en los parlantes del PC al volumen elegido y después deja el volumen como estaba (AlarmAudio).
    public static class Alarm
    {
        const int Rate = 22050;

        static short[] Build(int repeats)
        {
            var samples = new List<short>();
            for (int rep = 0; rep < Math.Max(1, repeats); rep++)
            {
                foreach (int f in new[] { 2000, 2600, 2000 })
                {
                    int n = Rate * 130 / 1000;
                    for (int i = 0; i < n; i++)
                    {
                        double env = Math.Min(1.0, Math.Min(i, n - i) / (Rate * 0.005));   // sin chasquidos
                        samples.Add((short)(Math.Sin(2 * Math.PI * f * i / Rate) * 30000 * env));
                    }
                    for (int i = 0; i < Rate * 50 / 1000; i++) samples.Add(0);
                }
                for (int i = 0; i < Rate * 150 / 1000; i++) samples.Add(0);
            }
            return samples.ToArray();
        }

        static readonly object busy = new object();

        public static void Play(int volumePct, bool internalSpeakers, int repeats)
        {
            if (!System.Threading.Monitor.TryEnter(busy)) return;   // no superponer alarmas
            try
            {
                var pcm = Build(repeats);
                string where = AlarmAudio.Play(pcm, Rate, volumePct, internalSpeakers);
                Log.Write($"Alarma: sonó en \"{where}\" al {volumePct} % (volumen restaurado)");
            }
            catch (Exception ex) { Log.Write("Alarma: " + ex.Message); }
            finally { System.Threading.Monitor.Exit(busy); }
        }
    }
}
