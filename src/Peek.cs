using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Pictures of other programs' windows. Windows XP keeps none, so they are taken when needed.</summary>
    internal static class WindowPicture
    {
        [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        [DllImport("user32")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [StructLayout(LayoutKind.Sequential)] struct TitleInfo { public int cb; public Native.RECT rc; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] state; }
        [DllImport("user32")] static extern bool GetTitleBarInfo(IntPtr h, ref TitleInfo t);
        static readonly Dictionary<IntPtr, Bitmap> last = new Dictionary<IntPtr, Bitmap>(); const int Keep = 320;

        public static Rectangle Bounds(IntPtr h) { Native.RECT r; if (!Native.GetWindowRect(h, out r)) return Rectangle.Empty; Rectangle b = r.ToRectangle(); return Native.IsZoomed(h) ? Rectangle.Intersect(b, Screen.FromHandle(h).WorkingArea) : b; }
        static bool Console(IntPtr h) { StringBuilder s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString() == "ConsoleWindowClass"; }
        /// <summary>Keeps a small picture of the window in front, for when it is minimised later.</summary>
        public static void Remember(IntPtr h)
        {
            Rectangle r = Bounds(h); if (r.Width < 20 || r.Height < 20 || Native.IsIconic(h)) return; float k = Math.Min(1f, Math.Min(Keep / (float)r.Width, Keep / (float)r.Height));
            Bitmap b = Glass.Shot(r, new Size(Math.Max(1, (int)(r.Width * k)), Math.Max(1, (int)(r.Height * k)))), old; if (last.TryGetValue(h, out old)) old.Dispose(); last[h] = b;
        }
        public static void Forget() { List<IntPtr> gone = new List<IntPtr>(); foreach (IntPtr h in last.Keys) if (!Native.IsWindow(h)) gone.Add(h); foreach (IntPtr h in gone) { last[h].Dispose(); last.Remove(h); } }
        /// <summary>The window as it looks now, or its last known picture, or null. The caller disposes it.</summary>
        public static Bitmap Take(IntPtr h, bool onTop)
        {
            Rectangle r = Bounds(h); Bitmap old; if (Native.IsIconic(h) || r.Width < 1 || r.Height < 1 || IsHungAppWindow(h) || !onTop && Console(h)) return last.TryGetValue(h, out old) ? new Bitmap(old) : null; // consoles can't draw themselves on request
            if (onTop) return Glass.Shot(r, r.Size);
            Native.RECT w; Native.GetWindowRect(h, out w); Rectangle full = w.ToRectangle(); Bitmap b = new Bitmap(full.Width, full.Height, PixelFormat.Format32bppRgb); bool ok;
            using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); ok = PrintWindow(h, dc, 0); g.ReleaseHdc(dc); if (ok) Dress(g, h, full); }
            if (!ok) { b.Dispose(); return last.TryGetValue(h, out old) ? new Bitmap(old) : null; } if (r == full) return b;
            using (b) return b.Clone(new Rectangle(r.X - full.X, r.Y - full.Y, r.Width, r.Height), PixelFormat.Format32bppRgb);
        }
        /// <summary>The window draws XP's own title bar in its picture; ours goes over it.</summary>
        static void Dress(Graphics g, IntPtr h, Rectangle full)
        {
            if (!Settings.MatchWindows || (Native.GetWindowLong(h, Native.GWL_STYLE) & 0xC00000) != 0xC00000) return; TitleInfo t = new TitleInfo(); t.cb = Marshal.SizeOf(typeof(TitleInfo)); if (!GetTitleBarInfo(h, ref t)) return;
            Rectangle tb = t.rc.ToRectangle(); int cap = tb.Bottom - full.Y; if (tb.Height < 8 || cap > 70) return; Color back = Theme.TitleBack(true), fg = Theme.On(back); if (Settings.Glass) using (Bitmap u = Glass.Under(new Rectangle(full.X, full.Y, full.Width, cap), back, Glass.Alpha)) g.DrawImage(u, new Rectangle(0, 0, full.Width, cap)); else using (SolidBrush s = new SolidBrush(back)) g.FillRectangle(s, 0, 0, full.Width, cap);
            Image i = WindowList.Sized(h, 16); int y = (cap - 16) / 2; if (i != null) g.DrawImage(i, 10, y, 16, 16); using (StringFormat f = new StringFormat(StringFormatFlags.NoWrap)) using (SolidBrush s = new SolidBrush(fg)) { f.LineAlignment = StringAlignment.Center; f.Trimming = StringTrimming.EllipsisCharacter; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.DrawString(Native.WindowText(h), Theme.Font, s, new RectangleF(33, 0, Math.Max(10, full.Width - 180), cap), f); } // GDI text smears on a picture
            string[] n = { "close", "max", "min" }; for (int k = 0; k < 3; k++) Ico.DrawGlyph(g, n[k], new Rectangle(full.Width - 40 - k * 44, 0, 34, cap), 12, fg);
        }
    }

    /// <summary>Lies over every window and shows the desktop, with the windows as sheets of glass and at most one of them in full.</summary>
    internal class PeekSheet : Form
    {
        Bitmap art; readonly Timer fade = new Timer(); double goal; /* never quite 1: Windows Forms would drop the layered style, and a click-through window is not painted without it */ public IntPtr Target; public bool On { get { return goal > 0; } }
        public PeekSheet() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Peek"; Opacity = 0; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true); fade.Interval = 15; fade.Tick += delegate { Step(); }; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20; return p; } }
        void Step() { double o = Opacity + (goal > Opacity ? .2 : -.25); if (goal > 0 ? o >= goal : o <= 0) { fade.Stop(); o = goal; } Opacity = o; if (o <= 0) { Hide(); if (art != null) art.Dispose(); art = null; } }
        /// <summary>target: the window to show in full, or zero for the desktop alone. above: a window that has to stay in front.</summary>
        public void Reveal(Form desktop, Rectangle bar, IntPtr target, IntPtr above)
        {
            Rectangle s = Util.Primary; if (bar.Width > bar.Height) { if (bar.Y > s.Y) s.Height = bar.Y - s.Y; else s = Rectangle.FromLTRB(s.X, bar.Bottom, s.Right, s.Bottom); } else if (bar.X > s.X) s.Width = bar.X - s.X; else s = Rectangle.FromLTRB(bar.Right, s.Y, s.Right, s.Bottom);
            Bitmap b = Draw(desktop, s, target); if (b == null) return; if (art != null) art.Dispose(); art = b; Target = target; goal = .996; Bounds = s; if (!Visible) { Opacity = 0; Show(); } Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); if (above != IntPtr.Zero) Native.SetWindowPos(above, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); Invalidate(); Update(); fade.Start();
        }
        public void Cease() { if (goal == 0) return; goal = 0; Target = IntPtr.Zero; fade.Start(); }
        public void Gone() { goal = 0; Target = IntPtr.Zero; fade.Stop(); Opacity = 0; Hide(); }
        static Bitmap Draw(Form desktop, Rectangle s, IntPtr target)
        {
            Bitmap pic = null; if (target != IntPtr.Zero) { pic = WindowPicture.Take(target, false); if (pic == null) return null; }
            Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb); using (pic) using (Graphics g = Graphics.FromImage(b))
            {
                if (desktop != null) using (Bitmap d = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppRgb)) { desktop.DrawToBitmap(d, new Rectangle(0, 0, d.Width, d.Height)); g.DrawImage(d, desktop.Left - s.X, desktop.Top - s.Y, d.Width, d.Height); } else g.Clear(SystemColors.Desktop);
                List<IntPtr> l = WindowList.All(); l.Reverse(); g.SmoothingMode = SmoothingMode.AntiAlias; // the list runs from front to back
                foreach (IntPtr h in l)
                {
                    if (h == target || Native.IsIconic(h)) continue; Rectangle r = WindowPicture.Bounds(h); r.Offset(-s.X, -s.Y); if (r.Width < 30 || r.Height < 30) continue;
                    using (GraphicsPath p = Theme.Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), Math.Max(1, Settings.CornerRadius))) using (LinearGradientBrush f = new LinearGradientBrush(Rectangle.Inflate(r, 1, 1), Color.FromArgb(54, Color.White), Color.FromArgb(12, Color.White), 55f)) using (Pen o = new Pen(Color.FromArgb(70, Color.Black), 3)) using (Pen n = new Pen(Color.FromArgb(190, Color.White))) { g.FillPath(f, p); g.DrawPath(o, p); g.DrawPath(n, p); }
                }
                if (pic != null)
                {
                    Rectangle r = Native.IsIconic(target) ? new Rectangle((s.Width - pic.Width * 2) / 2, (s.Height - pic.Height * 2) / 2, pic.Width * 2, pic.Height * 2) : WindowPicture.Bounds(target); if (!Native.IsIconic(target)) r.Offset(-s.X, -s.Y);
                    for (int i = 6; i > 0; i--) using (GraphicsPath p = Theme.Round(new RectangleF(r.X - i, r.Y - i + 3, r.Width + i * 2, r.Height + i * 2), 8)) using (SolidBrush f = new SolidBrush(Color.FromArgb(14, Color.Black))) g.FillPath(f, p); g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    if ((Native.GetWindowLong(target, Native.GWL_STYLE) & 0xC00000) == 0xC00000 || Native.IsZoomed(target)) g.DrawImage(pic, r); else using (GraphicsPath p = Theme.Round(r, Math.Max(1, Settings.CornerRadius))) { g.SetClip(p); g.DrawImage(pic, r); g.ResetClip(); } // our own windows have round corners, which a picture shows as black
                }
            }
            return b;
        }
        protected override void OnPaint(PaintEventArgs e) { if (art != null) e.Graphics.DrawImageUnscaled(art, 0, 0); else e.Graphics.Clear(SystemColors.Desktop); }
        protected override void Dispose(bool d) { if (d) { fade.Dispose(); if (art != null) art.Dispose(); } base.Dispose(d); }
    }

    /// <summary>The row of window pictures above a taskbar button.</summary>
    internal class PeekStrip : Form, IGlass
    {
        class Cell { public TaskWin W; public Bitmap Pic; public Rectangle R, Close; }
        readonly Taskbar bar; readonly PeekSheet sheet; readonly List<Cell> cells = new List<Cell>(); readonly Timer watch = new Timer(); Cell hot; bool onClose; int away, rest; Rectangle anchor; Bitmap back; const int Top0 = 34, Gap = 8;
        public Bitmap Backdrop() { return back; }
        public PeekStrip(Taskbar b, PeekSheet s) { bar = b; sheet = s; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Window previews"; TopMost = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); watch.Interval = 50; watch.Tick += delegate { Watch(); }; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE; p.ClassStyle |= 0x20000; return p; } }
        public void Open(List<TaskWin> l, Rectangle at)
        {
            bool was = Visible; if (was) Hide(); Clear(); anchor = at; IntPtr front = Native.GetForegroundWindow(); int room = Util.Primary.Width - 24, w = Math.Max(110, Math.Min(214, room / Math.Max(1, l.Count) - Gap)), h = Top0 + (w - 16) * 5 / 8 + 8, x = Gap;
            foreach (TaskWin t in l) { if (x + w + Gap > room) break; Cell c = new Cell(); c.W = t; c.R = new Rectangle(x, Gap, w, h); c.Close = new Rectangle(c.R.Right - 28, c.R.Y + 5, 24, 24); x += w + Gap; using (Bitmap p = WindowPicture.Take(t.H, t.H == front && !was)) if (p != null) c.Pic = Fit(p, new Size(w - 16, h - Top0 - 8)); cells.Add(c); }
            Size = new Size(x, h + Gap * 2); Location = bar.PopupAt(Size, new Rectangle(at.X + at.Width / 2 - Width / 2, at.Y, at.Width, at.Height)); if (back != null) back.Dispose(); back = null; using (Bitmap s = Glass.Snap()) if (s != null) back = Glass.Behind(s, Bounds, Theme.Back, Glass.Alpha);
            if (Settings.CornerRadius > 0) Region = new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Settings.CornerRadius)); hot = null; away = rest = 0; BackColor = Theme.Back; Show(); Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); watch.Start();
        }
        static Bitmap Fit(Bitmap p, Size z) { float k = Math.Min(1f, Math.Min(z.Width / (float)p.Width, z.Height / (float)p.Height)); return Ico.Resize(p, Math.Max(1, (int)(p.Width * k)), Math.Max(1, (int)(p.Height * k))); }
        void Clear() { foreach (Cell c in cells) if (c.Pic != null) c.Pic.Dispose(); cells.Clear(); hot = null; }
        public void Dismiss() { watch.Stop(); if (Visible) Hide(); sheet.Cease(); }
        /// <summary>Follows the pointer, because a window that never gets the focus can't rely on being told when it leaves.</summary>
        void Watch()
        {
            Point p = Cursor.Position; bool mine = Bounds.Contains(p), stay = mine || anchor.Contains(p) || Rectangle.Union(anchor, new Rectangle(anchor.X, Top, anchor.Width, Math.Max(1, Height))).Contains(p); if (!stay) { if (++away > 5) Dismiss(); return; } away = 0;
            Point c = PointToClient(p); Cell n = mine ? cells.Find(delegate(Cell x) { return x.R.Contains(c); }) : null; bool k = n != null && n.Close.Contains(c); if (n != hot || k != onClose) { if (n != hot) rest = 0; hot = n; onClose = k; Invalidate(); }
            if (hot == null) { sheet.Cease(); return; } if (Settings.PeekWindows && sheet.Target != hot.W.H && ++rest == (sheet.On ? 3 : 9)) sheet.Reveal(bar.Desktop, bar.Home, hot.W.H, Handle);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); Cell c = cells.Find(delegate(Cell x) { return x.R.Contains(e.Location); }); if (c == null) return;
            if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Left && c.Close.Contains(e.Location)) { WindowList.Close(c.W.H); Dismiss(); } else if (e.Button == MouseButtons.Left) { watch.Stop(); Hide(); WindowList.Activate(c.W.H); sheet.Cease(); }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, Theme.Back); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; foreach (Cell c in cells)
            {
                if (c == hot) Theme.Fill(g, Theme.Hover, c.R, Theme.Radius(8)); if (c.W.Picture != null) g.DrawImage(c.W.Picture, new Rectangle(c.R.X + 10, c.R.Y + 9, 16, 16)); Theme.Draw(g, c.W.Title, Theme.Font, new Rectangle(c.R.X + 32, c.R.Y, c.R.Width - 64, Top0), Theme.Text, Theme.Left);
                if (c == hot) { if (onClose) Theme.Fill(g, Theme.Danger, c.Close, 5); Ico.DrawGlyph(g, "close", c.Close, 11, onClose ? Color.White : Theme.Text); }
                Rectangle a = new Rectangle(c.R.X + 8, c.R.Y + Top0, c.R.Width - 16, c.R.Height - Top0 - 8); if (c.Pic != null) { Rectangle r = new Rectangle(a.X + (a.Width - c.Pic.Width) / 2, a.Y + (a.Height - c.Pic.Height) / 2, c.Pic.Width, c.Pic.Height); g.DrawImage(c.Pic, r); using (Pen n = new Pen(Color.FromArgb(60, Theme.Text))) g.DrawRectangle(n, r.X, r.Y, r.Width - 1, r.Height - 1); }
                else { Theme.Fill(g, Theme.Card, a, Theme.Radius(6)); Image i = c.W.Picture; if (i != null) g.DrawImage(i, new Rectangle(a.X + (a.Width - 32) / 2, a.Y + (a.Height - 32) / 2, 32, 32)); }
            }
            Theme.Stroke(g, Theme.Border, ClientRectangle, Settings.CornerRadius);
        }
        protected override void Dispose(bool d) { if (d) { watch.Dispose(); Clear(); if (back != null) back.Dispose(); } base.Dispose(d); }
    }
}
