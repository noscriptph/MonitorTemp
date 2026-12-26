using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace MonitorTemp
{
    public class BatteryInfo
    {
        public int Percent = -1;        // %
        public bool OnAc;               // cargador conectado
        public bool Charging, Discharging;
        public double ChargeW, DischargeW; // W (sensor de la batería)
        public bool HasBattery;
        public bool Invalid;            // Windows entregó un valor fuera de rango (se usa el del BIOS)
    }

    public static class Battery
    {
        static double SafeMw(object v)
        {
            try
            {
                double mw = Convert.ToDouble(v ?? 0);
                if (double.IsNaN(mw) || mw < 0 || mw > 300000) return -1;
                return mw / 1000.0;
            }
            catch { return -1; }
        }

        public static BatteryInfo Read()
        {
            var b = new BatteryInfo();
            try
            {
                var ps = SystemInformation.PowerStatus;
                b.OnAc = ps.PowerLineStatus == PowerLineStatus.Online;
                b.HasBattery = ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
                if (ps.BatteryLifePercent >= 0 && ps.BatteryLifePercent <= 1) b.Percent = (int)Math.Round(ps.BatteryLifePercent * 100);
                using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT Charging, Discharging, ChargeRate, DischargeRate, PowerOnline FROM BatteryStatus"))
                    foreach (ManagementObject o in q.Get())
                    {
                        b.Charging |= o["Charging"] is bool c && c;
                        b.Discharging |= o["Discharging"] is bool d && d;
                        // mW -> W. En cambios de estado Windows puede entregar valores inválidos
                        // (0x80000000 / 0xFFFFFFFF = "desconocido"): fuera de 0..300 W se descartan
                        double cr = SafeMw(o["ChargeRate"]), dr = SafeMw(o["DischargeRate"]);
                        if (cr < 0 || dr < 0) b.Invalid = true;
                        b.ChargeW += Math.Max(0, cr); b.DischargeW += Math.Max(0, dr);
                        b.OnAc |= o["PowerOnline"] is bool on && on;
                    }
            }
            catch { }
            if (!b.OnAc) { b.Charging = false; b.ChargeW = 0; }        // evita valores viejos al desenchufar
            if (b.OnAc && !b.Charging) b.DischargeW = 0;
            return b;
        }
    }

    public class NetSpeed
    {
        long lastRx = -1, lastTx = -1; DateTime lastAt;
        public double DownBps, UpBps; // bytes/s

        public void Update()
        {
            try
            {
                long rx = 0, tx = 0;
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up) continue;
                    if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string d = (n.Description + " " + n.Name).ToLowerInvariant();
                    // evitar contar dos veces el tráfico de adaptadores virtuales (Hyper-V, WSL, Docker, VPN)
                    if (d.Contains("hyper-v") || d.Contains("vethernet") || d.Contains("wsl") || d.Contains("virtual") || d.Contains("docker") || d.Contains("vpn") || d.Contains("tap-")) continue;
                    var s = n.GetIPStatistics();
                    rx += s.BytesReceived; tx += s.BytesSent;
                }
                var now = DateTime.Now;
                if (lastRx >= 0)
                {
                    double dt = (now - lastAt).TotalSeconds;
                    if (dt > 0.2) { DownBps = Math.Max(0, (rx - lastRx) / dt); UpBps = Math.Max(0, (tx - lastTx) / dt); }
                }
                lastRx = rx; lastTx = tx; lastAt = now;
            }
            catch { }
        }

        // versión corta para el indicador, con unidad explícita:
        //   bytes por segundo: 850KB/s / 12MB/s      bits por segundo: 850Kbps / 98Mbps
        public static string Short(double bps, bool mbps)
        {
            if (mbps)
            {
                double m = bps * 8 / 1e6;
                return m >= 10 ? m.ToString("0") + "Mbps" : m >= 1 ? m.ToString("0.0") + "Mbps" : (bps * 8 / 1e3).ToString("0") + "Kbps";
            }
            double mb = bps / (1024.0 * 1024);
            return mb >= 10 ? mb.ToString("0") + "MB/s" : mb >= 1 ? mb.ToString("0.0") + "MB/s" : (bps / 1024).ToString("0") + "KB/s";
        }

        public static string Fmt(double bps, bool mbps)
        {
            if (mbps)
            {
                double m = bps * 8 / 1e6;
                return m >= 100 ? m.ToString("0") + " Mbps" : m >= 1 ? m.ToString("0.0") + " Mbps" : (bps * 8 / 1e3).ToString("0") + " kbps";
            }
            double mb = bps / (1024.0 * 1024);
            return mb >= 100 ? mb.ToString("0") + " MB/s" : mb >= 1 ? mb.ToString("0.0") + " MB/s" : (bps / 1024).ToString("0") + " KB/s";
        }
    }

    // La batería de dispositivos Bluetooth está en BtDevices.cs
}
