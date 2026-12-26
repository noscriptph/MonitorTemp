using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MonitorTemp
{
    // Registro de energía en CSV: carga / descarga de la batería contra el consumo del PC,
    // para deducir cuánto entrega realmente el cargador.
    //
    // Idea: Windows no mide la entrada del cargador, pero sí se puede calcular:
    //   entrada del cargador = consumo del PC + potencia que entra a la batería
    // El consumo del PC con cargador no se mide directo; se estima como CPU + GPU + "resto".
    // El "resto" (pantalla, chipset, RAM, SSD, Wi-Fi, ventiladores, pérdidas) se APRENDE
    // cuando el PC funciona solo con batería: ahí el consumo total sí se mide (lo que sale de la batería).
    public class PowerLog
    {
        public class Sample
        {
            public DateTime T;
            public bool OnAc;
            public int Pct = -1;
            public double BatV = double.NaN, BatA = double.NaN, BatW = double.NaN; // BIOS: + entra / − sale
            public double WinW = double.NaN;                                      // Windows: + carga / − descarga
            public double CpuW = double.NaN, GpuW = double.NaN;
            public double RestW, PcW = double.NaN, InW = double.NaN;
            public double CpuC = double.NaN, GpuC = double.NaN, BatC = double.NaN;
            public int Gads = -1, Adpw = -1;
        }

        public static string Folder => Path.Combine(Config.Dir, "energia");
        readonly Config cfg;
        readonly object l = new object();
        readonly List<Sample> recent = new List<Sample>();   // última hora, para el resumen

        public PowerLog(Config cfg) { this.cfg = cfg; }

        public string TodayFile => Path.Combine(Folder, "energia_" + DateTime.Now.ToString("yyyy-MM-dd") + ".csv");

        const string Header = "fecha_hora;cargador;bateria_pct;bat_V;bat_A;bat_W_bios;bat_W_windows;cpu_W;gpu_W;resto_W;consumo_pc_W;entrada_cargador_W;cpu_C;gpu_C;bat_C;GADS;ADPW;consumo_medido";

        // Aprende el consumo "resto" cuando no hay cargador (promedio móvil lento).
        public void Learn(Sample s)
        {
            if (s.OnAc || double.IsNaN(s.BatW) || s.BatW > -1) return;
            double total = -s.BatW;
            double rest = total - (double.IsNaN(s.CpuW) ? 0 : s.CpuW) - (double.IsNaN(s.GpuW) ? 0 : s.GpuW);
            if (rest < 2 || rest > 80) return;                               // valores absurdos: se ignoran
            cfg.RestW = Math.Round(cfg.RestW * 0.9 + rest * 0.1, 2);        // ~10 muestras para adaptarse
            cfg.RestLearned = true;
        }

        // Completa consumo y entrada a partir de lo medido.
        public void Compute(Sample s)
        {
            s.RestW = cfg.RestW;
            if (!s.OnAc && !double.IsNaN(s.BatW))
            {
                s.PcW = Math.Max(0, -s.BatW);                                  // sin cargador: lo que sale de la batería ES el consumo
                s.InW = 0;
            }
            else
            {
                s.PcW = (double.IsNaN(s.CpuW) ? 0 : s.CpuW) + (double.IsNaN(s.GpuW) ? 0 : s.GpuW) + s.RestW;
                double b = !double.IsNaN(s.BatW) ? s.BatW : !double.IsNaN(s.WinW) ? s.WinW : 0;
                s.InW = s.OnAc ? Math.Max(0, s.PcW + b) : 0;                   // si el cargador no alcanza, b es negativo
            }
        }

        public void Write(Sample s)
        {
            lock (l)
            {
                recent.Add(s);
                recent.RemoveAll(x => (s.T - x.T).TotalMinutes > 60);
                if (!cfg.PowerLog) return;
                try
                {
                    Directory.CreateDirectory(Folder);
                    string f = TodayFile;
                    bool nuevo = !File.Exists(f);
                    var c = CultureInfo.GetCultureInfo("es-CL");             // coma decimal y ; como separador (abre bien en Excel en español)
                    Func<double, string> n = v => double.IsNaN(v) ? "" : v.ToString("0.0", c);
                    Func<double, string> n2 = v => double.IsNaN(v) ? "" : v.ToString("0.000", c);
                    string line = string.Join(";", new[] {
                        s.T.ToString("yyyy-MM-dd HH:mm:ss"), s.OnAc ? "1" : "0", s.Pct >= 0 ? s.Pct.ToString() : "",
                        n2(s.BatV), n2(s.BatA), n(s.BatW), n(s.WinW), n(s.CpuW), n(s.GpuW), n(s.RestW), n(s.PcW), n(s.InW),
                        n(s.CpuC), n(s.GpuC), n(s.BatC), s.Gads >= 0 ? s.Gads.ToString() : "", s.Adpw >= 0 ? s.Adpw.ToString() : "",
                        s.OnAc ? "estimado" : "medido" });
                    File.AppendAllText(f, (nuevo ? Header + Environment.NewLine : "") + line + Environment.NewLine, new UTF8Encoding(true));
                }
                catch (Exception ex) { Log.Write("Registro de energía: " + ex.Message); }
            }
        }

        public Sample Last { get { lock (l) return recent.LastOrDefault(); } }

        // Resumen de la última hora para la ventana de sensores: [dato, valor]
        public List<string[]> Summary()
        {
            var r = new List<string[]>();
            List<Sample> ac, dc;
            lock (l) { ac = recent.Where(x => x.OnAc && !double.IsNaN(x.InW)).ToList(); dc = recent.Where(x => !x.OnAc && !double.IsNaN(x.PcW)).ToList(); }
            r.Add(new[] { "Consumo \"resto\" aprendido", $"{cfg.RestW:0.0} W" + (cfg.RestLearned ? " (medido sin cargador)" : " (valor inicial; se ajusta al usar sin cargador)") });
            if (dc.Count > 0)
                r.Add(new[] { "Sin cargador (última hora): consumo medido", $"prom. {dc.Average(x => x.PcW):0.0} W · máx. {dc.Max(x => x.PcW):0.0} W ({dc.Count} muestras)" });
            if (ac.Count > 0)
            {
                r.Add(new[] { "Con cargador (última hora): entrada estimada", $"prom. {ac.Average(x => x.InW):0.0} W · máx. {ac.Max(x => x.InW):0.0} W ({ac.Count} muestras)" });
                var batIn = ac.Where(x => !double.IsNaN(x.BatW)).ToList();
                if (batIn.Count > 0) r.Add(new[] { "Con cargador: a la batería", $"prom. {batIn.Average(x => x.BatW):+0.0;-0.0} W · máx. {batIn.Max(x => x.BatW):+0.0;-0.0} W" });
                int sale = ac.Count(x => !double.IsNaN(x.BatW) && x.BatW < -1);
                if (sale > 0) r.Add(new[] { "Con cargador pero descargando", $"{sale} de {ac.Count} muestras: el cargador NO alcanzó para el consumo" });
            }
            r.Add(new[] { "Archivo", TodayFile });
            return r;
        }
    }
}
