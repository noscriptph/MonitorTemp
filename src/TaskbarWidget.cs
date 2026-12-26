using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MonitorTemp
{
    // Celda de la tabla del indicador. Columnas de ancho fijo; números alineados a la derecha.
    public class Seg
    {
        public string Text; public Color Fore; public Color? Back;
        public bool Right;          // alinear a la derecha (números)
        public float? Bar;          // 0..1: barra de capacidad dibujada detrás del texto
        public Color BarColor;
        public int Span = 1;        // columnas que ocupa (el nombre de la fila 1 ocupa 2)
        public int Trim;            // si > 0: largo de la parte recortable (nombre); el resto (ej. " 80%") nunca se recorta
        public char Icon;           // 'B' batería · 'P' rayo (entrada) · 'F' ventilador · 'U' uso (torta); dibujados a mano
        public Seg(string t, Color f, Color? b = null) { Text = t; Fore = f; Back = b; }
    }

    // Indicador ancho sobre la barra de tareas, a la izquierda de la bandeja de notificaciones.
    // Ventana en capas (transparencia por píxel), siempre encima, sin foco y sin botón en la barra.
    public class TaskbarWidget : Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        const uint SWP_NOMOVE = 2, SWP_NOSIZE = 1, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

        [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pt, ref SIZE sz, IntPtr src, ref POINT ptSrc, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }

        List<List<Seg>> lines = new List<List<Seg>>();
        public float Scale = 0.36f; // tamaño de letra respecto del alto de la barra
        public event Action LeftClick, RightClick;
        public Func<string> HoverText;              // leyenda que explica cada celda

        // --- Opciones de interacción ---
        public byte Opacity255 = 255;               // transparencia de todo el indicador (255 = opaco)
        public bool ClickThrough = true;            // los clics pasan a lo que está debajo; con Ctrl se usa el indicador
        public Point? CustomPos;                    // posición elegida arrastrando (null = automática)
        public event Action<Point> Moved;           // al soltar después de arrastrar
        public bool Floating { get; private set; }  // true si no cabía en la barra y flota encima de ella
        public byte HoverAlpha = 26;                // opacidad con el mouse encima (flotante, sin Ctrl). 0 = no cambia
        bool dimNow;
        [DllImport("user32.dll", EntryPoint = "UpdateLayeredWindow")]
        static extern bool UpdateLayeredAlpha(IntPtr h, IntPtr dst, IntPtr pt, IntPtr sz, IntPtr src, IntPtr ptSrc, int key, ref BLEND b, int flags);
        byte EffectiveAlpha => dimNow ? HoverAlpha : Math.Max((byte)40, Opacity255);
        void SetAlphaOnly()
        {
            var bl = new BLEND { Op = 0, Flags = 0, Alpha = EffectiveAlpha, Format = 1 };
            UpdateLayeredAlpha(Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref bl, 2);
        }

        const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        readonly Timer inputPoll = new Timer { Interval = 120 };
        bool transparentNow, dragging, dragMoved;
        Point dragStart, winStart;
        Point lastPos;

        // Activa o desactiva el paso de clics según Ctrl y la posición del mouse (barato: 2 llamadas cada 120 ms)
        void PollInput()
        {
            if (IsDisposed || !IsHandleCreated) return;
            bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
            var c = Cursor.Position;
            bool over = GetWindowRect(Handle, out var wr) && c.X >= wr.L && c.X < wr.R && c.Y >= wr.T && c.Y < wr.B;
            bool wantTransparent = ClickThrough && !dragging && !(ctrl && over);
            // Flotando sobre las ventanas: con el mouse encima (sin Ctrl) se vuelve casi invisible para leer lo de abajo
            bool dim = HoverAlpha > 0 && over && !ctrl && !dragging && (Floating || CustomPos.HasValue) && !Capturas.Privado;
            if (dim != dimNow) { dimNow = dim; SetAlphaOnly(); if (dim) tip.Hide(this); }
            if (wantTransparent == transparentNow) return;
            transparentNow = wantTransparent;
            int ex = GetWindowLong(Handle, GWL_EXSTYLE);
            SetWindowLong(Handle, GWL_EXSTYLE, wantTransparent ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragging = true; dragMoved = false; dragStart = Cursor.Position; winStart = lastPos;
            Capture = true;
        }
        readonly ToolTip tip = new ToolTip { ShowAlways = true, InitialDelay = 400, AutoPopDelay = 30000, ReshowDelay = 200 };
        DateTime lastTip = DateTime.MinValue;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                var c = Cursor.Position;
                if (!dragMoved && Math.Abs(c.X - dragStart.X) + Math.Abs(c.Y - dragStart.Y) < 5) return;
                dragMoved = true; tip.Hide(this);
                CustomPos = new Point(winStart.X + c.X - dragStart.X, winStart.Y + c.Y - dragStart.Y);
                SetWindowPos(Handle, HWND_TOPMOST, CustomPos.Value.X, CustomPos.Value.Y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                lastPos = CustomPos.Value;
                return;
            }
            if ((DateTime.Now - lastTip).TotalMilliseconds < 1500 || HoverText == null) return;
            lastTip = DateTime.Now;
            string t = HoverText();
            if (!string.IsNullOrEmpty(t)) tip.Show(t, this, e.X + 12, -8 - 20 * t.Split((char)10).Length, 30000);
        }
        // Para las capturas del manual: mostrar la leyenda sin mouse encima y saber dónde quedó
        Rectangle legendRect;
        public void ShowLegendNow()
        {
            string t = HoverText?.Invoke(); if (string.IsNullOrEmpty(t)) return;
            int lines = t.Split((char)10).Length, y = -8 - 20 * lines;
            tip.Show(t, this, 12, y, 30000);
            var sz = TextRenderer.MeasureText(t, SystemFonts.StatusFont);
            var p = PointToScreen(new Point(12, y));
            legendRect = new Rectangle(p.X - 4, p.Y - 4, sz.Width + 24, sz.Height + 20);
        }
        public Rectangle LegendBounds() => legendRect;
        public void HideLegend() { tip.Hide(this); legendRect = Rectangle.Empty; }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); tip.Hide(this); lastTip = DateTime.MinValue; }
        readonly Timer keeper = new Timer { Interval = 1000 };
        readonly TaskbarLayout layout = new TaskbarLayout();   // zonas ocupadas de la barra (botones de ventanas, Inicio...)

        public TaskbarWidget()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            keeper.Tick += (s, e) => KeepOnTaskbar();
            keeper.Start();
            inputPoll.Tick += (s, e) => PollInput();
            inputPoll.Start();
            // reaccionar al instante cuando cambia la ventana activa (sin esperar al temporizador)
            fgProc = (h, ev, hwnd, o, ch, th, t) => { try { BeginInvoke(new Action(KeepOnTaskbar)); } catch { } };
            HandleCreated += (s, e) => { if (fgHook == IntPtr.Zero) fgHook = SetWinEventHook(3, 3, IntPtr.Zero, fgProc, 0, 0, 0); layout.HookWindowEvents(); }; // EVENT_SYSTEM_FOREGROUND
            // si cambian los botones de la barra (se abre o cierra una ventana), reubicar el indicador
            layout.Changed += () => { try { if (IsHandleCreated) BeginInvoke(new Action(Render)); } catch { } };
            FormClosed += (s, e) => { layout.Dispose(); inputPoll.Stop(); keeper.Stop(); };
            HandleDestroyed += (s, e) => { if (fgHook != IntPtr.Zero) { UnhookWinEvent(fgHook); fgHook = IntPtr.Zero; } };
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | (ClickThrough ? WS_EX_TRANSPARENT : 0); transparentNow = ClickThrough; return cp; }
        }
        protected override bool ShowWithoutActivation => true;

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                bool moved = dragMoved; dragging = false; Capture = false;
                if (moved) { Moved?.Invoke(CustomPos ?? lastPos); return; }
                LeftClick?.Invoke();
            }
            else if (e.Button == MouseButtons.Right) RightClick?.Invoke();
        }

        List<List<Seg>> templates = new List<List<Seg>>();
        float[] colW; float fixedScale;
        // Textos "más largos posibles": fijan el ancho para que el recuadro no cambie de tamaño
        public void SetTemplates(List<List<Seg>> t) { templates = t; colW = null; } // ancho fijo según las plantillas
        public void SetLines(List<List<Seg>> l) { lines = l; Render(); }

        Rectangle TaskbarRect(out int notifyLeft)
        {
            notifyLeft = -1;
            var tb = FindWindow("Shell_TrayWnd", null);
            if (tb == IntPtr.Zero || !GetWindowRect(tb, out var r)) return Rectangle.Empty;
            var nt = FindWindowEx(tb, IntPtr.Zero, "TrayNotifyWnd", null);
            if (nt != IntPtr.Zero && GetWindowRect(nt, out var n) && n.R - n.L > 20) notifyLeft = n.L;
            return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        WinEventProc fgProc; IntPtr fgHook;

        // Procesos del propio Windows: sus paneles (íconos ocultos, Inicio, búsqueda...) a veces ocupan toda la
        // pantalla siendo transparentes; nunca deben ocultar el indicador.
        static readonly HashSet<string> ShellProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp", "TextInputHost", "ShellHost", "LockApp", "MonitorTemp" };
        readonly Dictionary<uint, string> procCache = new Dictionary<uint, string>();

        string ProcName(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (procCache.TryGetValue(pid, out var n)) return n;
            try { n = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { n = ""; }
            if (procCache.Count > 200) procCache.Clear();
            procCache[pid] = n; return n;
        }

        bool ForegroundIsFullscreen()
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle) return false;
            var sb = new System.Text.StringBuilder(64); GetClassName(fg, sb, 64);
            string c = sb.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return false;
            if (ShellProcs.Contains(ProcName(fg))) return false;
            if (!GetWindowRect(fg, out var r)) return false;
            var scr = Screen.FromHandle(fg).Bounds;
            return r.L <= scr.Left && r.T <= scr.Top && r.R >= scr.Right && r.B >= scr.Bottom;
        }

        int lastW, lastH, lastNotify;

        // Barra de tareas con ocultación automática: cuando se esconde queda casi fuera de la pantalla
        bool TaskbarHidden()
        {
            var tb = TaskbarRect(out _);
            if (tb.IsEmpty) return false;
            var scr = Screen.FromRectangle(tb).Bounds;
            var vis = Rectangle.Intersect(tb, scr);
            return vis.Width * vis.Height < tb.Width * tb.Height / 2;
        }
        void KeepOnTaskbar()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;   // cerrándose: el temporizador puede llegar tarde
            if (ForegroundIsFullscreen() || TaskbarHidden()) { if (Visible) Hide(); return; }
            if (!Visible) { Show(); Render(); }
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            var tb = TaskbarRect(out int nl);
            if (tb.Height != lastH || tb.Width != lastW || nl != lastNotify) Render(); // la bandeja cambió de ancho
        }

        public void Render()
        {
            if (!IsHandleCreated || lines.Count == 0) return;
            var tb = TaskbarRect(out int notifyLeft);
            if (tb.IsEmpty) return;
            if (tb.Width <= tb.Height) { RenderVertical(tb, notifyLeft); return; } // barra de tareas a un costado
            if (fixedScale != Scale || lastH != tb.Height) { colW = null; fixedScale = Scale; }
            lastW = tb.Width; lastH = tb.Height; lastNotify = notifyLeft;

            int h = Math.Max(24, tb.Height - Math.Max(4, tb.Height / 8));
            float fs = Math.Max(10f, tb.Height * Scale);
            int pad = Math.Max(3, h / 10), gap = Math.Max(3, h / 12);
            using (var font = new Font("Segoe UI Semibold", fs, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var tmp = new Bitmap(1, 1))
            using (var g0 = Graphics.FromImage(tmp))
            {
                g0.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var fmt = new StringFormat(StringFormat.GenericTypographic);
                fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
                float cellPad = fs * 0.28f;
                float iconW = fs * 0.75f;
                Func<Seg, float> segW = sg => g0.MeasureString(sg.Text ?? "", font, 1000, fmt).Width + cellPad * 2 + (sg.Icon != 0 ? iconW : 0);

                // ancho de cada columna = el mayor de todos los textos posibles; solo crece
                int cols = Math.Max(lines.Count > 0 ? lines.Max(l => l.Sum(x => x.Span)) : 0, templates.Count > 0 ? templates.Max(l => l.Sum(x => x.Span)) : 0);
                if (colW == null || colW.Length < cols) { var n = new float[cols]; if (colW != null) Array.Copy(colW, n, colW.Length); colW = n; }
                // El ancho sale SOLO de los textos más largos permitidos (plantillas): un valor puntual raro
                // nunca cambia el tamaño. Sin plantillas (al arrancar) se usan las líneas actuales.
                var sizing = templates.Count > 0 ? templates : lines;
                // primero celdas simples, después las que ocupan varias columnas (agrandan la última si no caben)
                foreach (var ln in sizing)
                { int c = 0; foreach (var sg in ln) { if (sg.Span == 1) colW[c] = Math.Max(colW[c], segW(sg)); c += sg.Span; } }
                foreach (var ln in sizing)
                {
                    int c = 0;
                    foreach (var sg in ln)
                    {
                        if (sg.Span > 1)
                        {
                            float have = 0; for (int k = c; k < c + sg.Span; k++) have += colW[k];
                            have += gap * (sg.Span - 1);
                            float need = segW(sg);
                            if (need > have) colW[c + sg.Span - 1] += need - have;
                        }
                        c += sg.Span;
                    }
                }
                int total = (int)Math.Ceiling(colW.Take(cols).Sum() + gap * (cols - 1)) + pad * 2;
                float lineH = (h - pad * 2 - gap) / 2f;     // alto de fila: el mismo con 2 o 3 filas

                // Ubicación (antes de dibujar: decide si caben 3 filas). Lugar preferido: pegado a la bandeja.
                // Si ahí tapa botones de ventanas abiertas, el hueco libre más cercano; si no hay, flota encima.
                int right = notifyLeft > 0 ? notifyLeft - Math.Max(6, h / 5) : tb.Right - (int)(tb.Height * 6.5);
                int px = layout.PlaceX(tb.Left + 4, right, total, Math.Max(4, h / 8), tb);
                Floating = px < 0;
                bool free = Floating || CustomPos.HasValue;              // fuera de la barra: hay alto para la 3.ª fila
                int rows = Math.Min(lines.Count, free ? 3 : 2);
                int hh = (int)Math.Ceiling(pad * 2 + rows * lineH + gap * (rows - 1));
                int py = tb.Top + (tb.Height - h) / 2;
                if (Floating)
                {
                    px = tb.Right - total - Math.Max(6, h / 5);
                    var scr = Screen.FromRectangle(tb).Bounds;
                    py = tb.Top > scr.Top + scr.Height / 2 ? tb.Top - hh - 4 : tb.Bottom + 4;
                }
                else if (CustomPos.HasValue) py = tb.Top - hh - 4;      // Apply usa CustomPos de todos modos

                using (var bmp = new Bitmap(total, hh, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var path = Rounded(new RectangleF(0.5f, 0.5f, total - 1, hh - 1), h * 0.16f))
                    using (var bg = new SolidBrush(Color.FromArgb(235, 22, 24, 28))) g.FillPath(bg, path);
                    float textH = font.GetHeight(g);
                    using (var shadow = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    for (int i = 0; i < rows; i++)
                    {
                        float x = pad, y0 = pad + i * (lineH + gap);
                        int col = 0;
                        foreach (var sg in lines[i])
                        {
                            float w = 0; for (int k = col; k < col + sg.Span && k < colW.Length; k++) w += colW[k];
                            w += gap * (sg.Span - 1); col += sg.Span;
                            var cell = new RectangleF(x, y0, w, lineH);
                            if (sg.Back.HasValue || sg.Bar.HasValue)
                            {
                                using (var cp = Rounded(cell, lineH * 0.22f))
                                {
                                    using (var cb = new SolidBrush(sg.Back ?? Color.FromArgb(55, 58, 66))) g.FillPath(cb, cp);
                                    if (sg.Bar.HasValue && sg.Bar.Value > 0)
                                    {
                                        var clip = g.Clip; g.SetClip(cp);
                                        using (var bb = new SolidBrush(sg.BarColor))
                                            g.FillRectangle(bb, cell.X, cell.Y, cell.Width * Math.Min(1f, sg.Bar.Value), cell.Height);
                                        g.Clip = clip;
                                    }
                                }
                            }
                            if (!string.IsNullOrEmpty(sg.Text))
                            {
                                // Si el texto no cabe (ej. nombre largo de un dispositivo), se recorta con "…"
                                string txt = sg.Text;
                                float avail = w - cellPad * 2 - (sg.Icon != 0 ? iconW : 0);
                                float tw = g.MeasureString(txt, font, 1000, fmt).Width;
                                if (tw > avail && sg.Trim > 0)
                                {
                                    string head = txt.Substring(0, sg.Trim), tail = txt.Substring(sg.Trim);
                                    while (head.Length > 1 && g.MeasureString(head + "…" + tail, font, 1000, fmt).Width > avail) head = head.Substring(0, head.Length - 1);
                                    txt = head.TrimEnd() + "…" + tail; tw = g.MeasureString(txt, font, 1000, fmt).Width;
                                }
                                float tx = sg.Right ? x + w - cellPad - tw : x + cellPad + (sg.Icon != 0 ? iconW : 0);
                                float ty = y0 + (lineH - textH) / 2f;
                                if (sg.Icon != 0) DrawIcon(g, sg.Icon, x + cellPad * 0.7f, y0 + lineH * 0.18f, iconW * 0.85f, lineH * 0.64f, sg.Fore);
                                if (sg.Bar.HasValue) g.DrawString(txt, font, shadow, tx + 1, ty + 1, fmt);
                                using (var br = new SolidBrush(sg.Fore)) g.DrawString(txt, font, br, tx, ty, fmt);
                            }
                            x += w + gap;
                        }
                    }
                    Apply(bmp, px, py);
                }
            }
        }

        // Barra de tareas vertical (a la izquierda o derecha): una columna, un dato por fila, sobre la bandeja
        int notifyTopCache = -1;
        void RenderVertical(Rectangle tb, int _)
        {
            lastW = tb.Width; lastH = tb.Height;
            var tbh = FindWindow("Shell_TrayWnd", null);
            int notifyTop = -1;
            var nt = FindWindowEx(tbh, IntPtr.Zero, "TrayNotifyWnd", null);
            if (nt != IntPtr.Zero && GetWindowRect(nt, out var n) && n.B - n.T > 20) notifyTop = n.T;
            notifyTopCache = notifyTop; lastNotify = notifyTop;

            var rows = new List<Seg>();
            foreach (var ln in lines) foreach (var c in ln) if (!string.IsNullOrEmpty(c.Text)) rows.Add(c);
            if (rows.Count == 0) return;
            var tplRows = new List<Seg>();
            foreach (var ln in templates) foreach (var c in ln) if (!string.IsNullOrEmpty(c.Text)) tplRows.Add(c);

            int margin = Math.Max(3, tb.Width / 16);
            int w = tb.Width - margin * 2;
            float fs = Math.Max(9f, tb.Width * Scale * 0.62f);
            var fmt = new StringFormat(StringFormat.GenericTypographic);
            fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            using (var tmp = new Bitmap(1, 1))
            using (var g0 = Graphics.FromImage(tmp))
            {
                // achicar la letra hasta que el texto más largo quepa en el ancho de la barra
                for (int k = 0; k < 20; k++)
                {
                    using (var f = new Font("Segoe UI Semibold", fs, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        float max = rows.Concat(tplRows).Max(r => g0.MeasureString(r.Text, f, 1000, fmt).Width) + fs * 0.5f;
                        if (max <= w || fs <= 9f) break;
                    }
                    fs *= 0.92f;
                }
            }
            using (var font = new Font("Segoe UI Semibold", fs, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                float lineH = font.GetHeight() * 1.25f, gap = Math.Max(2, lineH / 8);
                int maxRows = Math.Max(rows.Count, tplRows.Count > 0 ? Math.Min(6, tplRows.Count) : rows.Count);
                int h = (int)Math.Ceiling(rows.Count * (lineH + gap) + gap * 2);
                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                using (var shadow = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var path = Rounded(new RectangleF(0.5f, 0.5f, w - 1, h - 1), w * 0.12f))
                    using (var bg = new SolidBrush(Color.FromArgb(235, 22, 24, 28))) g.FillPath(bg, path);
                    float y = gap;
                    foreach (var sg in rows)
                    {
                        var cell = new RectangleF(gap, y, w - gap * 2, lineH);
                        if (sg.Back.HasValue || sg.Bar.HasValue)
                            using (var cp = Rounded(cell, lineH * 0.22f))
                            {
                                using (var cb = new SolidBrush(sg.Back ?? Color.FromArgb(55, 58, 66))) g.FillPath(cb, cp);
                                if (sg.Bar.HasValue && sg.Bar.Value > 0)
                                {
                                    var clip = g.Clip; g.SetClip(cp);
                                    using (var bb = new SolidBrush(sg.BarColor)) g.FillRectangle(bb, cell.X, cell.Y, cell.Width * Math.Min(1f, sg.Bar.Value), cell.Height);
                                    g.Clip = clip;
                                }
                            }
                        if (sg.Icon != 0) DrawIcon(g, sg.Icon, cell.X + 2, cell.Y + lineH * 0.18f, lineH * 0.55f, lineH * 0.64f, sg.Fore);
                        var c = new StringFormat(fmt) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        if (sg.Bar.HasValue) g.DrawString(sg.Text, font, shadow, new RectangleF(cell.X + 1, cell.Y + 1, cell.Width, cell.Height), c);
                        using (var br = new SolidBrush(sg.Fore)) g.DrawString(sg.Text, font, br, cell, c);
                        y += lineH + gap;
                    }
                    int px = tb.Left + margin;
                    int py = notifyTop > 0 ? notifyTop - h - margin * 2 : tb.Bottom - h - (int)(tb.Width * 6.5);
                    Apply(bmp, px, py);
                }
            }
        }

        // Íconos vectoriales: batería y rayo (no dependen de fuentes de emoji)
        static void DrawIcon(Graphics g, char kind, float x, float y, float w, float h, Color c)
        {
            using (var pen = new Pen(c, Math.Max(1f, h * 0.11f)))
            using (var br = new SolidBrush(c))
            {
                if (kind == 'F')        // ventilador: 3 aspas
                {
                    float cx = x + w / 2, cy = y + h / 2, rr = Math.Min(w, h) / 2;
                    for (int k = 0; k < 3; k++)
                        g.FillPie(br, cx - rr, cy - rr, rr * 2, rr * 2, k * 120 - 20, 55);
                    using (var hub = new SolidBrush(Color.FromArgb(40, 40, 40))) g.FillEllipse(hub, cx - rr * 0.25f, cy - rr * 0.25f, rr * 0.5f, rr * 0.5f);
                }
                else if (kind == 'U')   // uso: torta con un sector lleno
                {
                    float cx = x + w / 2, cy = y + h / 2, rr = Math.Min(w, h) / 2 * 0.9f;
                    g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2, rr * 2);
                    g.FillPie(br, cx - rr, cy - rr, rr * 2, rr * 2, -90, 230);
                }
                else if (kind == 'T')   // símbolo Bluetooth (runa)
                {
                    float cx = x + w / 2, s2 = Math.Min(w, h * 0.55f) / 2;
                    var pts = new[] { new PointF(cx - s2, y + h * 0.28f), new PointF(cx + s2, y + h * 0.70f), new PointF(cx, y + h * 0.97f),
                                      new PointF(cx, y + h * 0.03f), new PointF(cx + s2, y + h * 0.30f), new PointF(cx - s2, y + h * 0.72f) };
                    g.DrawLines(pen, pts);
                }
                else if (kind == 'B')
                {
                    float bw = w * 0.55f, bx = x + (w - bw) / 2f;
                    g.DrawRectangle(pen, bx, y + h * 0.14f, bw, h * 0.84f);
                    g.FillRectangle(br, bx + bw * 0.3f, y, bw * 0.4f, h * 0.14f);
                    g.FillRectangle(br, bx + bw * 0.22f, y + h * 0.45f, bw * 0.56f, h * 0.45f);
                }
                else
                {
                    var pts = new[] {
                        new PointF(x + w * 0.62f, y), new PointF(x + w * 0.15f, y + h * 0.58f), new PointF(x + w * 0.48f, y + h * 0.58f),
                        new PointF(x + w * 0.35f, y + h), new PointF(x + w * 0.85f, y + h * 0.40f), new PointF(x + w * 0.52f, y + h * 0.40f) };
                    g.FillPolygon(br, pts);
                }
            }
        }

        Bitmap lastBmp;
        public Bitmap LastBitmap() { lock (this) return lastBmp == null ? null : (Bitmap)lastBmp.Clone(); }   // para las capturas del manual

        void Apply(Bitmap bmp, int x, int y)
        {
            lock (this) { lastBmp?.Dispose(); lastBmp = (Bitmap)bmp.Clone(); }
            if (CustomPos.HasValue)
            {
                // posición elegida arrastrando, siempre dentro de alguna pantalla
                var c = CustomPos.Value;
                var scr = Screen.FromPoint(c).Bounds;
                x = Math.Max(scr.Left, Math.Min(c.X, scr.Right - bmp.Width));
                y = Math.Max(scr.Top, Math.Min(c.Y, scr.Bottom - bmp.Height));
            }
            lastPos = new Point(x, y);
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
            IntPtr hb = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hb);
            try
            {
                var size = new SIZE(bmp.Width, bmp.Height); var src = new POINT(0, 0); var pos = new POINT(x, y);
                var bl = new BLEND { Op = 0, Flags = 0, Alpha = EffectiveAlpha, Format = 1 };
                UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref bl, 2);
            }
            finally { SelectObject(mem, old); DeleteObject(hb); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen); }
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }
}
