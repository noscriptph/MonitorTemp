using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;

namespace MonitorTemp
{
    // Interfaz WMI del BIOS de HP (root\wmi: hpqBIntM.hpqBIOSInt*), la misma que usa OMEN Gaming Hub.
    // Comandos documentados por el proyecto OmenMon (GPL-3, solo se usa la información, no su código).
    public class HpBios
    {
        const uint CMD = 0x20008;
        static readonly byte[] Sign = { 0x53, 0x45, 0x43, 0x55 }; // "SECU"
        ManagementObject methods;
        ManagementClass dataClass;
        readonly object sync = new object();

        public bool Available { get; private set; }

        public HpBios()
        {
            try
            {
                var scope = new ManagementScope(@"root\wmi");
                scope.Connect();
                string step = "clase hpqBDataIn";
                try { dataClass = new ManagementClass(scope, new ManagementPath("hpqBDataIn"), null); dataClass.Get(); }
                catch (Exception e1) { throw new Exception(step + ": " + e1.Message); }
                // La instancia cambia según el equipo (ACPI\PNP0C14\0_0, ..\1_0, etc.): se busca la que exista
                using (var q = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM hpqBIntM")))
                    foreach (ManagementObject o in q.Get()) { methods = o; break; }
                if (methods == null) throw new Exception("no existe la clase hpqBIntM (no es un HP o falta el driver WMI del BIOS)");
                Log.Write("BIOS HP: instancia " + methods["InstanceName"]);
                int rc = Send(0x10, new byte[4], 4, out _); // cantidad de ventiladores
                Available = rc == 0;
                Log.Write("BIOS HP: prueba de comando 0x10 -> código " + rc);
            }
            catch (Exception ex) { Available = false; Log.Write("BIOS HP no disponible: " + ex.Message); }
        }

        int Send(uint type, byte[] data, int outSize, out byte[] outData) => Send(CMD, type, data, outSize, out outData);

        public int Send(uint cmd, uint type, byte[] data, int outSize, out byte[] outData)
        {
            outData = new byte[outSize];
            lock (sync)
            {
                try
                {
                    var input = dataClass.CreateInstance();
                    input["Sign"] = Sign;
                    input["Command"] = cmd;
                    input["CommandType"] = type;
                    input["Size"] = (uint)(data?.Length ?? 0);
                    if (data != null) input["hpqBData"] = data;
                    var inParams = methods.GetMethodParameters("hpqBIOSInt" + outSize);
                    inParams["InData"] = input;
                    var res = methods.InvokeMethod("hpqBIOSInt" + outSize, inParams, null);
                    var od = res["OutData"] as ManagementBaseObject;
                    if (od == null) return -1;
                    if (outSize > 0 && od["Data"] is byte[] b) outData = b;
                    return Convert.ToInt32(od["rwReturnCode"]);
                }
                catch { return -1; }
            }
        }

        // Estado del "Smart Power Adapter" (Cmd 1, tipo 0x0F; ver OmenMon y parche hp-wmi para OMEN Insyde)
        //  0 = no soportado, 1 = potencia suficiente, 2 = insuficiente, 3 = en batería, 4 = falla, 0xFF = error
        public int AdapterStatus() => AdapterInfo(out _);

        // Método GSAS del firmware (SSDT de HP): devuelve [GADS (estado), 0xAE, 0, ADPW (potencia del adaptador en W)]
        public int AdapterInfo(out int watts)
        {
            watts = -1;
            if (!Available) return -1;
            if (Send(1, 0x0F, new byte[4], 4, out var o) != 0 || o.Length < 4) return -1;
            if (o[3] > 0) watts = o[3];
            return o[0];
        }

        public static string AdapterText(int st) =>
            st == 1 ? "potencia suficiente" : st == 2 ? "potencia INSUFICIENTE (cargador de baja potencia)" :
            st == 3 ? "sin cargador (batería)" : st == 4 ? "el cargador no funciona" : st == 0 ? "no informado por el BIOS" :
            st == 5 ? "USB-C / Power Delivery (código 5)" : "código " + st;

        // Datos crudos de la batería (Cmd 1, tipo 7): 0x0C voltaje mV, 0x0E corriente mA (con signo), 0x0A temp °C
        public byte[] BatteryRaw() => Available && Send(1, 7, new byte[] { 0 }, 128, out var o) == 0 ? o : null;

        // Batería completa (Cmd 1, tipo 7 → método GBTI). Formato documentado en StandaloneHPBatteryReader.
        public List<string[]> BatteryDetails()
        {
            var o = BatteryRaw();
            var r = new List<string[]>();
            if (o == null || o.Length < 0x60) return r;
            Func<int, int> u16 = i => o[i] | o[i + 1] << 8;
            Func<int, int, string> str = (i, n) =>
                new string(System.Text.Encoding.ASCII.GetString(o, i, Math.Min(n, o.Length - i)).TakeWhile(c => c != '\0').Where(c => c >= 32 && c < 127).ToArray()).Trim();
            int design = u16(0x00), full = u16(0x02), rem = u16(0x04), cyc = u16(0x08), mv = u16(0x0C), dv = u16(0x10);
            short ma = (short)u16(0x0E);
            r.Add(new[] { "Capacidad de diseño", $"{design} mAh  ({design * dv / 1e6:0.0} Wh)" });
            r.Add(new[] { "Capacidad completa actual", $"{full} mAh  ({full * dv / 1e6:0.0} Wh)" });
            if (design > 0) r.Add(new[] { "Salud", $"{100.0 * full / design:0.0} %  (desgaste {100 - 100.0 * full / design:0.0} %)" });
            r.Add(new[] { "Carga restante", $"{rem} mAh  ({(full > 0 ? 100.0 * rem / full : 0):0} %)" });
            r.Add(new[] { "Ciclos de carga", cyc.ToString() });
            r.Add(new[] { "Voltaje / corriente", $"{mv / 1000.0:0.000} V  ×  {ma / 1000.0:0.000} A  =  {mv * ma / 1e6:0.0} W" + (ma > 0 ? " (cargando)" : ma < 0 ? " (descargando)" : "") });
            r.Add(new[] { "Voltaje de diseño", $"{dv / 1000.0:0.00} V" });
            r.Add(new[] { "Temperatura de la batería", $"{o[0x0A]} °C" });
            var cells = new List<int>();
            for (int i = 0; i < 4; i++) { int c = u16(0x14 + i * 2); if (c > 1000 && c < 5000) cells.Add(c); }
            if (cells.Count > 0)
                r.Add(new[] { $"Celdas ({cells.Count})", string.Join("  ", cells.Select(c => (c / 1000.0).ToString("0.000") + " V")) + $"   (diferencia {cells.Max() - cells.Min()} mV)" });
            r.Add(new[] { "Error máximo del medidor", $"{o[0x06]} %" });
            r.Add(new[] { "Estado (palabra SBS)", "0x" + u16(0x12).ToString("X4") });
            string sn = str(0x1C, 16), mf = str(0x2C, 18), ct = str(0x3E, 16), gauge = str(0x4F, 7), chem = str(0x56, 4);
            if (sn.Length > 0) r.Add(new[] { "Número de serie", sn });
            if (mf.Length > 0) r.Add(new[] { "Fabricante / código", mf });
            if (ct.Length > 0) r.Add(new[] { "Etiqueta CT", ct });
            if (gauge.Length > 0) r.Add(new[] { "Chip medidor", gauge });
            if (chem.Length > 0) r.Add(new[] { "Química", chem });
            int d = u16(0x5C);
            if (d > 0) { int y = 1980 + (d >> 9), m = (d >> 5) & 0x0F, dd = d & 0x1F; if (m >= 1 && m <= 12) r.Add(new[] { "Fecha de fabricación", $"{dd:00}-{m:00}-{y}" }); }
            return r;
        }

        // Datos de diseño del sistema (tipo 0x28), para diagnóstico
        public byte[] SystemRaw() => Available && Send(0x28, new byte[4], 128, out var o) == 0 ? o : null;

        public int? Temperature()
        {
            if (!Available) return null;
            return Send(0x23, new byte[] { 1, 0, 0, 0 }, 4, out var o) == 0 && o.Length > 0 && o[0] > 0 && o[0] < 120 ? o[0] : (int?)null;
        }

        public byte[] FanLevels()
        {
            if (!Available) return null;
            return Send(0x2D, new byte[4], 128, out var o) == 0 && o.Length >= 2 ? new[] { o[0], o[1] } : null;
        }

        public bool? MaxFan()
        {
            if (!Available) return null;
            return Send(0x26, new byte[4], 4, out var o) == 0 && o.Length > 0 ? (o[0] & 1) == 1 : (bool?)null;
        }

        public bool SetMaxFan(bool on) => Available && Send(0x27, new byte[] { (byte)(on ? 1 : 0), 0, 0, 0 }, 0, out _) == 0;

        // Nivel en cientos de RPM aprox. (ej. 40 = ~4000 rpm). El BIOS lo mantiene ~2 min; hay que reenviarlo.
        public bool SetFanLevel(byte cpu, byte gpu) => Available && Send(0x2E, new byte[] { cpu, gpu, 0, 0 }, 0, out _) == 0;
    }
}
