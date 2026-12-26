using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MonitorTemp
{
    // Herramientas > Capturas para el manual: la app se fotografía a sí misma (indicador, leyenda, menús,
    // ventana de sensores e instalador) y guarda PNG en docs\img del repositorio (o %APPDATA%\MonitorTemp\capturas).
    // Se hace desde la propia app porque corre como administrador: así ve sus ventanas y las del instalador.
    // Los datos personales de la batería (número de serie, etiqueta CT) se ocultan en las capturas.
    public static class Capturas
    {
        public static bool Privado;   // true mientras se capturan: oculta número de serie y etiqueta CT

        public static string Folder
        {
            get
            {
                string repo = Path.Combine(DiagCharger.RepoDir ?? "", "docs", "img");
                return DiagCharger.RepoDir != null ? repo : Path.Combine(Config.Dir, "capturas");
            }
        }

        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        static Rectangle WinRect(IntPtr h) => GetWindowRect(h, out var r) ? Rectangle.FromLTRB(r.L, r.T, r.R, r.B) : Rectangle.Empty;
        // Rectángulo visible real (sin el borde invisible de Windows 10/11 que deja ver el fondo)
        static Rectangle FrameRect(IntPtr h) =>
            DwmGetWindowAttribute(h, 9 /*DWMWA_EXTENDED_FRAME_BOUNDS*/, out var r, Marshal.SizeOf(typeof(RECT))) == 0 ? Rectangle.FromLTRB(r.L, r.T, r.R, r.B) : WinRect(h);

        static Bitmap Grab(Rectangle r)
        {
            r.Intersect(SystemInformation.VirtualScreen);
            var bmp = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy);
            return bmp;
        }

        // Junta varias piezas (ventanas) en una imagen con fondo transparente: solo se ve lo de cada ventana.
        static void SaveComposite(string name, params (Rectangle where, Bitmap img)[] parts)
        {
            parts = parts.Where(p => p.img != null && !p.where.IsEmpty).ToArray();
            if (parts.Length == 0) return;
            var all = parts.Select(p => p.where).Aggregate(Rectangle.Union);
            using (var canvas = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(canvas))
                {
                    g.Clear(Color.Transparent);
                    foreach (var p in parts) g.DrawImage(p.img, p.where.X - all.X, p.where.Y - all.Y, p.where.Width, p.where.Height);
                }
                Directory.CreateDirectory(Folder);
                canvas.Save(Path.Combine(Folder, name), ImageFormat.Png);
            }
            foreach (var p in parts) p.img.Dispose();
        }

        static (Rectangle, Bitmap) Win(IntPtr h, bool frame = false) { var r = frame ? FrameRect(h) : WinRect(h); return (r, Grab(r)); }

        static IntPtr FindTooltip()
        {
            uint me = (uint)Process.GetCurrentProcess().Id; IntPtr found = IntPtr.Zero;
            EnumWindows((h, p) =>
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != me || !IsWindowVisible(h)) return true;
                var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64);
                if (sb.ToString() == "tooltips_class32") { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        static Task Wait(int ms) => Task.Delay(ms);

        // Recuadro tipo ayuda emergente de Windows (fondo claro, borde gris), con transparencia alrededor
        static Bitmap DrawLegend(string text, int dpi)
        {
            float px = 13f * dpi / 96f;
            using (var font = new Font("Segoe UI", px, GraphicsUnit.Pixel))
            {
                var sz = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix);
                int pad = (int)(8f * dpi / 96f);
                var bmp = new Bitmap(sz.Width + pad * 2, sz.Height + pad * 2, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    var r = new RectangleF(0.5f, 0.5f, bmp.Width - 1, bmp.Height - 1);
                    using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        float d = 8f * dpi / 96f;
                        path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                        path.CloseFigure();
                        using (var bg = new SolidBrush(Color.FromArgb(249, 249, 249))) g.FillPath(bg, path);
                        using (var pen = new Pen(Color.FromArgb(200, 200, 200))) g.DrawPath(pen, path);
                    }
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    TextRenderer.DrawText(g, text, font, new Point(pad, pad), Color.FromArgb(30, 30, 30), Color.FromArgb(249, 249, 249), TextFormatFlags.NoPrefix);
                }
                return bmp;
            }
        }

        // Secuencia completa; se ejecuta en el hilo de UI (await libera la interfaz entre pasos).
        public static async Task Run(TaskbarWidget widget, ContextMenuStrip menu, Action buildMenu, Func<Form> openSensors, Action<string> done)
        {
            var saved = new List<string>();
            Privado = true;
            try
            {
                // 1) Menú principal y cada submenú (cada ventana recortada, fondo transparente)
                buildMenu();
                var area = Screen.PrimaryScreen.WorkingArea;
                menu.Show(new Point(area.Left + area.Width / 3, area.Top + area.Height / 6));
                await Wait(600);
                SaveComposite("menu.png", Win(menu.Handle)); saved.Add("menu.png");
                foreach (var it in menu.Items.OfType<ToolStripMenuItem>().Where(i => i.HasDropDownItems).ToList())
                {
                    it.ShowDropDown();
                    await Wait(500);
                    string n = "menu-" + Slug(it.Text) + ".png";
                    SaveComposite(n, Win(menu.Handle), Win(it.DropDown.Handle)); saved.Add(n);
                    if (it.Text == "Tapa cerrada" || it.Text == "Alarma")
                    {
                        var target = it.Text == "Tapa cerrada"
                            ? it.DropDownItems.OfType<ToolStripMenuItem>().FirstOrDefault(x => x.Text == "Si despierta solo")
                            : it.DropDownItems.OfType<ToolStripMenuItem>().FirstOrDefault(x => x.HasDropDownItems);
                        if (target != null)
                        {
                            target.ShowDropDown(); await Wait(500);
                            string n2 = it.Text == "Alarma" ? "menu-alarma-volumen.png" : "menu-tapa-cerrada-si-despierta-solo.png";
                            SaveComposite(n2, Win(menu.Handle), Win(it.DropDown.Handle), Win(target.DropDown.Handle)); saved.Add(n2);
                            target.HideDropDown();
                        }
                    }
                    it.HideDropDown();
                    await Wait(200);
                }
                menu.Close();
                await Wait(400);

                // 2) Indicador: su propio dibujo, con transparencia real (sin lo que haya detrás)
                if (widget != null && widget.Visible)
                {
                    var wb = widget.LastBitmap();
                    if (wb != null)
                    {
                        var wr = new Rectangle(WinRect(widget.Handle).Location, wb.Size);
                        SaveComposite("indicador.png", (wr, wb)); saved.Add("indicador.png");
                        // leyenda: se dibuja con el mismo texto que muestra la ayuda emergente, sobre el indicador
                        string text = widget.HoverText?.Invoke();
                        if (!string.IsNullOrEmpty(text))
                        {
                            var leg = DrawLegend(text, widget.DeviceDpi);
                            var wb2 = widget.LastBitmap();
                            var lr = new Rectangle(wr.X, wr.Y - leg.Height - 6, leg.Width, leg.Height);
                            SaveComposite("leyenda.png", (lr, leg), (wr, wb2)); saved.Add("leyenda.png");
                        }
                    }
                }

                // 3) Ventana de sensores
                var f = openSensors();
                await Wait(2500);
                SaveComposite("sensores.png", Win(f.Handle, true)); saved.Add("sensores.png");
                f.Close();

                // 4) Instalador (ventana inicial, sin instalar nada)
                string setup = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "MonitorTemp-Setup.exe");
                if (File.Exists(setup))
                {
                    var p = Process.Start(setup);
                    for (int i = 0; i < 40 && (p.MainWindowHandle == IntPtr.Zero || !IsWindowVisible(p.MainWindowHandle)); i++) { await Wait(250); p.Refresh(); }
                    await Wait(800);
                    if (p.MainWindowHandle != IntPtr.Zero) { SaveComposite("instalador.png", Win(p.MainWindowHandle, true)); saved.Add("instalador.png"); }
                    try { p.CloseMainWindow(); if (!p.WaitForExit(2000)) p.Kill(); } catch { }
                }
                try { File.Delete(Path.Combine(Folder, "indicador-en-barra.png")); } catch { }
            }
            catch (Exception ex) { Log.Write("Capturas: " + ex.Message); }
            finally { Privado = false; }
            Log.Write($"Capturas para el manual: {saved.Count} imágenes en {Folder}");
            done($"{saved.Count} capturas guardadas en:\n{Folder}");
        }

        static string Slug(string s)
        {
            var map = new Dictionary<char, char> { { 'á', 'a' }, { 'é', 'e' }, { 'í', 'i' }, { 'ó', 'o' }, { 'ú', 'u' }, { 'ñ', 'n' } };
            var chars = s.ToLowerInvariant().Select(c => map.TryGetValue(c, out var r) ? r : c).Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
            return string.Join("-", new string(chars).Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
