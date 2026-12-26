using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace MonitorTemp
{
    // Averigua qué partes de la barra de tareas están ocupadas (Inicio, búsqueda, widgets, botones de las
    // ventanas abiertas) para que el indicador se ubique en un espacio libre y nunca los tape.
    //
    // Windows 11 dibuja la barra con XAML: los botones no son ventanas, así que FindWindow no los ve.
    // Se leen con UI Automation (la misma API que usan los lectores de pantalla). La consulta se hace en
    // segundo plano, cada 3 s y cuando se abre o cierra una ventana, y solo avisa si algo cambió.
    public class TaskbarLayout : IDisposable
    {
        public event Action Changed;
        List<Rectangle> busy = new List<Rectangle>();
        readonly object l = new object();
        readonly Timer timer;
        int running;
        string lastSig = "";
        public bool Ok { get; private set; } = true;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string w);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        WinEventProc proc; IntPtr hook;
        DateTime lastKick = DateTime.MinValue;

        public TaskbarLayout()
        {
            timer = new Timer(_ => Scan(), null, 500, 3000);
        }

        // Llamar desde el hilo de UI: avisa al instante cuando aparece o desaparece una ventana (botón nuevo en la barra).
        public void HookWindowEvents()
        {
            if (hook != IntPtr.Zero) return;
            proc = (h, ev, hwnd, o, ch, th, t) =>
            {
                if (o != 0) return;                                   // solo ventanas, no objetos internos
                if ((DateTime.Now - lastKick).TotalMilliseconds < 300) return;
                lastKick = DateTime.Now;
                timer.Change(400, 3000);                              // la barra tarda un poco en reacomodar sus botones
            };
            // EVENT_OBJECT_SHOW (0x8002) .. EVENT_OBJECT_HIDE (0x8003), y DESTROY (0x8001): fuera de contexto, sin costo
            hook = SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, proc, 0, 0, 0);
        }

        public List<Rectangle> Busy { get { lock (l) return new List<Rectangle>(busy); } }

        void Scan()
        {
            if (Interlocked.Exchange(ref running, 1) == 1) return;
            try
            {
                var tb = FindWindow("Shell_TrayWnd", null);
                if (tb == IntPtr.Zero) return;
                var root = AutomationElement.FromHandle(tb);
                var cond = new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem));
                var found = root.FindAll(TreeScope.Descendants, cond);
                var list = new List<Rectangle>();
                foreach (AutomationElement e in found)
                {
                    try
                    {
                        var r = e.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width < 4 || r.Height < 4 || double.IsInfinity(r.Width)) continue;
                        list.Add(new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height));
                    }
                    catch { }
                }
                string sig = string.Join("|", list.OrderBy(r => r.X).Select(r => r.X + "," + r.Width));
                lock (l) busy = list;
                Ok = true;
                if (sig != lastSig) { lastSig = sig; Changed?.Invoke(); }
            }
            catch { Ok = false; }
            finally { Interlocked.Exchange(ref running, 0); }
        }

        // Elige la posición X para un indicador de ancho w entre [left, right) de la barra (horizontal).
        // Prefiere el lugar pegado a la bandeja; si ahí tapa algo, usa el hueco libre más cercano a la bandeja
        // donde quepa. Si no cabe en ninguno, devuelve -1.
        public int PlaceX(int left, int right, int w, int margin, Rectangle tb)
        {
            var ivs = Busy.Where(r => r.Bottom > tb.Top && r.Top < tb.Bottom && r.Right > left && r.Left < right)
                          .Select(r => new { L = r.Left - margin, R = r.Right + margin })
                          .OrderBy(r => r.L).ToList();
            // unir intervalos ocupados
            var merged = new List<int[]>();
            foreach (var iv in ivs)
            {
                if (merged.Count > 0 && iv.L <= merged[merged.Count - 1][1]) merged[merged.Count - 1][1] = Math.Max(merged[merged.Count - 1][1], iv.R);
                else merged.Add(new[] { iv.L, iv.R });
            }
            // huecos libres, de derecha a izquierda (el más cercano a la bandeja primero)
            int cursor = right;
            for (int i = merged.Count - 1; i >= -1; i--)
            {
                int gapL = i >= 0 ? merged[i][1] : left;
                int gapR = cursor;
                if (gapR - gapL >= w) return gapR - w;
                if (i >= 0) cursor = Math.Min(cursor, merged[i][0]);
            }
            return -1;
        }

        public void Dispose()
        {
            timer.Dispose();
            if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; }
        }
    }
}
