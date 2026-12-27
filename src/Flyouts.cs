using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>Master volume through the XP mixer API.</summary>
    internal static class Mixer
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        struct LINE
        {
            public int cb, dst, src, id, flags; public IntPtr user; public int type, channels, connections, controls; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)] public string shortName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string name;
            public int tType, tDevice; public short mid, pid; public int ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string pname;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        struct CONTROL { public int cb, id, type, flags, multiple; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)] public string shortName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string name; public int min, max, b2, b3, b4, b5, m0, m1, m2, m3, m4, m5; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct CONTROLS { public int cb, lineId, type, count, cbCtl; public IntPtr ctl; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct DETAILS { public int cb, id, channels; public IntPtr owner; public int cbDetails; public IntPtr data; }
        [DllImport("winmm")] static extern int mixerOpen(out IntPtr h, int id, IntPtr cb, IntPtr inst, int f);
        [DllImport("winmm")] static extern int mixerClose(IntPtr h);
        [DllImport("winmm", EntryPoint = "mixerGetLineInfoW", CharSet = CharSet.Unicode)] static extern int mixerGetLineInfo(IntPtr h, ref LINE l, int f);
        [DllImport("winmm", EntryPoint = "mixerGetLineControlsW", CharSet = CharSet.Unicode)] static extern int mixerGetLineControls(IntPtr h, ref CONTROLS c, int f);
        [DllImport("winmm", EntryPoint = "mixerGetControlDetailsW")] static extern int mixerGetControlDetails(IntPtr h, ref DETAILS d, int f);
        [DllImport("winmm")] static extern int mixerSetControlDetails(IntPtr h, ref DETAILS d, int f);
        const int VOLUME = 0x50030001, MUTE = 0x20010002;

        /// <summary>One thing that makes or takes in sound, such as the CD player or a microphone.</summary>
        public class Line { public int Id = -1, Dev = -1, Channels = 1; public bool Rec, Main; public string Name = ""; }
        static int Open(bool rec, int dev, out IntPtr h) { int r = mixerOpen(out h, dev >= 0 ? dev : Sounds.Preferred(rec), IntPtr.Zero, IntPtr.Zero, rec ? 0x20000000 : 0x10000000); return r == 0 ? 0 : mixerOpen(out h, 0, IntPtr.Zero, IntPtr.Zero, 0); } // the mixer that belongs to the chosen device
        public static List<Line> Lines(bool rec) { return Lines(rec, -1); }
        public static List<Line> Lines(bool rec, int dev)
        {
            List<Line> l = new List<Line>(); IntPtr h; if (Open(rec, dev, out h) != 0) return l; try
            {
                LINE d = new LINE(); d.cb = Marshal.SizeOf(typeof(LINE)); d.type = rec ? 7 : 4; if (mixerGetLineInfo(h, ref d, 3) != 0) return l; int n = d.connections; Add(l, d, rec, true, dev);
                for (int i = 0; i < n; i++) { LINE s = new LINE(); s.cb = d.cb; s.dst = d.dst; s.src = i; if (mixerGetLineInfo(h, ref s, 1) == 0) Add(l, s, rec, false, dev); }
            }
            finally { mixerClose(h); } return l.FindAll(delegate(Line x) { return x.Main && !rec || Level(x) >= 0; });
        }
        static void Add(List<Line> l, LINE d, bool rec, bool main, int dev) { Line x = new Line(); x.Dev = dev; x.Channels = d.channels; x.Id = d.id; x.Rec = rec; x.Main = main; x.Name = d.name; l.Add(x); }
        /// <summary>0 to 100, or -1 when this line has no volume.</summary>
        public static int Level(Line l) { int v = 0, m; return Access(l, VOLUME, false, ref v, out m) && m > 0 ? (int)Math.Round(v * 100.0 / m) : -1; }
        /// <summary>Left and right volume of a stereo line, 0 to 65535.</summary>
        static bool Pair(Line w, bool set, ref int a, ref int b)
        {
            IntPtr h; if (w.Channels != 2 || Open(w.Rec, w.Dev, out h) != 0) return false; IntPtr pc = IntPtr.Zero, pv = IntPtr.Zero; try
            {
                int cb = Marshal.SizeOf(typeof(CONTROL)); pc = Marshal.AllocHGlobal(cb); CONTROLS c = new CONTROLS(); c.cb = Marshal.SizeOf(typeof(CONTROLS)); c.lineId = w.Id; c.type = VOLUME; c.count = 1; c.cbCtl = cb; c.ctl = pc; if (mixerGetLineControls(h, ref c, 2) != 0) return false; CONTROL k = (CONTROL)Marshal.PtrToStructure(pc, typeof(CONTROL)); if ((k.flags & 1) != 0 || k.max <= 0) return false;
                pv = Marshal.AllocHGlobal(8); DETAILS d = new DETAILS(); d.cb = Marshal.SizeOf(typeof(DETAILS)); d.id = k.id; d.channels = 2; d.cbDetails = 4; d.data = pv; if (set) { Marshal.WriteInt32(pv, 0, (int)((long)a * k.max / 65535)); Marshal.WriteInt32(pv, 4, (int)((long)b * k.max / 65535)); return mixerSetControlDetails(h, ref d, 0) == 0; }
                if (mixerGetControlDetails(h, ref d, 0) != 0) return false; a = (int)(Marshal.ReadInt32(pv, 0) * 65535L / k.max); b = (int)(Marshal.ReadInt32(pv, 4) * 65535L / k.max); return true;
            }
            finally { if (pc != IntPtr.Zero) Marshal.FreeHGlobal(pc); if (pv != IntPtr.Zero) Marshal.FreeHGlobal(pv); mixerClose(h); }
        }
        /// <summary>-100 left only, 0 even, 100 right only. Null when the line has no balance.</summary>
        public static int? Balance(Line l) { int a = 0, b = 0; if (!Pair(l, false, ref a, ref b)) return null; int m = Math.Max(a, b); return m == 0 ? 0 : a >= b ? -(100 - (int)Math.Round(b * 100.0 / m)) : 100 - (int)Math.Round(a * 100.0 / m); }
        public static void SetBalance(Line l, int v) { int a = 0, b = 0; if (!Pair(l, false, ref a, ref b)) return; int m = Math.Max(a, b); a = v > 0 ? m * (100 - v) / 100 : m; b = v < 0 ? m * (100 + v) / 100 : m; Pair(l, true, ref a, ref b); }
        const int MUX = 0x70010001, MIXER = 0x71010001;
        /// <summary>The control that chooses which source is recorded. value is a source line; set makes it the one.</summary>
        static int Choice(Line l, bool set)
        {
            IntPtr h; if (Open(true, l.Dev, out h) != 0) return -1; List<IntPtr> mem = new List<IntPtr>(); try
            {
                LINE d = new LINE(); d.cb = Marshal.SizeOf(typeof(LINE)); d.type = 7; if (mixerGetLineInfo(h, ref d, 3) != 0) return -1; int cb = Marshal.SizeOf(typeof(CONTROL)); IntPtr pc = Marshal.AllocHGlobal(cb); mem.Add(pc); CONTROLS c = new CONTROLS(); c.cb = Marshal.SizeOf(typeof(CONTROLS)); c.lineId = d.id; c.type = MUX; c.count = 1; c.cbCtl = cb; c.ctl = pc; if (mixerGetLineControls(h, ref c, 2) != 0) { c.type = MIXER; if (mixerGetLineControls(h, ref c, 2) != 0) return -1; }
                CONTROL k = (CONTROL)Marshal.PtrToStructure(pc, typeof(CONTROL)); int n = k.multiple; if (n < 1 || n > 64) return -1; const int TEXT = 136; IntPtr pt = Marshal.AllocHGlobal(TEXT * n), pv = Marshal.AllocHGlobal(4 * n); mem.Add(pt); mem.Add(pv); DETAILS t = new DETAILS(); t.cb = Marshal.SizeOf(typeof(DETAILS)); t.id = k.id; t.channels = 1; t.owner = new IntPtr(n); t.cbDetails = TEXT; t.data = pt; if (mixerGetControlDetails(h, ref t, 1) != 0) return -1; int at = -1; for (int i = 0; i < n; i++) if (Marshal.ReadInt32(pt, i * TEXT) == l.Id) at = i; if (at < 0) return -1;
                t.cbDetails = 4; t.data = pv; if (mixerGetControlDetails(h, ref t, 0) != 0) return -1; if (!set) return Marshal.ReadInt32(pv, at * 4) != 0 ? 1 : 0; for (int i = 0; i < n; i++) Marshal.WriteInt32(pv, i * 4, i == at ? 1 : 0); return mixerSetControlDetails(h, ref t, 0) == 0 ? 1 : -1;
            }
            finally { foreach (IntPtr p in mem) Marshal.FreeHGlobal(p); mixerClose(h); }
        }
        /// <summary>1 when this source is recorded, 0 when not, -1 when the card has no choice.</summary>
        public static int Picked(Line l) { return Choice(l, false); }
        public static void Pick(Line l) { Choice(l, true); }
        public static void SetLevel(Line l, int v) { int? was = Balance(l); if (was.HasValue && was.Value != 0) { int b = was.Value, a = Util.Clamp(v, 0, 100) * 65535 / 100, c = a; if (b > 0) a = a * (100 - b) / 100; else c = c * (100 + b) / 100; if (v > 0 && Pair(l, true, ref a, ref c)) return; } int m; v = Util.Clamp(v, 0, 100); Access(l, VOLUME, true, ref v, out m); }
        /// <summary>1 muted, 0 not, -1 when it can't be.</summary>
        public static int Silent(Line l) { int v = 0, m; return Access(l, MUTE, false, ref v, out m) ? v != 0 ? 1 : 0 : -1; }
        public static void Silence(Line l, bool on) { int v = on ? 1 : 0, m; Access(l, MUTE, true, ref v, out m); }
        static readonly Line Master = new Line();
        static bool Access(int type, bool set, ref int value, out int max) { return Access(Master, type, set, ref value, out max); }
        static bool Access(Line which, int type, bool set, ref int value, out int max)
        {
            max = 65535; IntPtr h; if (Open(which.Rec, which.Dev, out h) != 0) return false; IntPtr pc = IntPtr.Zero, pv = IntPtr.Zero;
            try
            {
                LINE l = new LINE(); l.cb = Marshal.SizeOf(typeof(LINE)); l.type = 4; l.id = which.Id; if (mixerGetLineInfo(h, ref l, which.Id == -1 ? 3 : 2) != 0) return false; int cb = Marshal.SizeOf(typeof(CONTROL)); pc = Marshal.AllocHGlobal(cb);
                CONTROLS c = new CONTROLS(); c.cb = Marshal.SizeOf(typeof(CONTROLS)); c.lineId = l.id; c.type = type; c.count = 1; c.cbCtl = cb; c.ctl = pc; if (mixerGetLineControls(h, ref c, 2) != 0) return false;
                CONTROL k = (CONTROL)Marshal.PtrToStructure(pc, typeof(CONTROL)); if (type == VOLUME) max = k.max; pv = Marshal.AllocHGlobal(4); DETAILS d = new DETAILS(); d.cb = Marshal.SizeOf(typeof(DETAILS)); d.id = k.id; d.channels = 1; d.cbDetails = 4; d.data = pv;
                if (set) { Marshal.WriteInt32(pv, type == VOLUME ? (int)((long)value * max / 100) : value); return mixerSetControlDetails(h, ref d, 0) == 0; } if (mixerGetControlDetails(h, ref d, 0) != 0) return false; value = Marshal.ReadInt32(pv); return true;
            }
            finally { if (pc != IntPtr.Zero) Marshal.FreeHGlobal(pc); if (pv != IntPtr.Zero) Marshal.FreeHGlobal(pv); mixerClose(h); }
        }
        public static bool Available { get { int v = 0, m; return Access(VOLUME, false, ref v, out m); } }
        public static int Volume { get { int v = 0, m; return Access(VOLUME, false, ref v, out m) && m > 0 ? (int)Math.Round(v * 100.0 / m) : 0; } set { int v = Util.Clamp(value, 0, 100), m; Access(VOLUME, true, ref v, out m); } }
        public static bool Muted { get { int v = 0, m; return Access(MUTE, false, ref v, out m) && v != 0; } set { int v = value ? 1 : 0, m; Access(MUTE, true, ref v, out m); } }
    }

    internal class Flyout : Form, IGlass
    {
        public Flyout() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; AutoScaleMode = AutoScaleMode.None; KeyPreview = true; BackColor = Theme.Back; ForeColor = Theme.Text; Font = Theme.Font; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW; p.ClassStyle |= 0x20000; return p; } }
        protected void Shape() { if (Settings.CornerRadius > 0) Region = new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Settings.CornerRadius)); }
        Bitmap back; public Bitmap Backdrop() { return back; }
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); }
        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); if (back != null) back.Dispose(); back = null; }
        public void ShowAt(Taskbar b, Rectangle anchor) { Location = b.PopupAt(Size, anchor); using (Bitmap s = Glass.Snap()) if (s != null) back = Glass.Behind(s, Bounds, Theme.Back, Glass.Alpha); Shape(); Show(); Native.ForceForeground(Handle); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!IsDisposed && !Disposing) BeginInvoke(new MethodInvoker(Close)); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e) { Theme.Stroke(e.Graphics, Theme.Border, ClientRectangle, Settings.CornerRadius); }
    }

    internal class CalendarFlyout : Flyout
    {
        DateTime month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), day = DateTime.Today; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); const int C = 42, X0 = 14, Y0 = 128, Rows = 3; int hot = -1;
        public CalendarFlyout()
        {
            Size = new Size(X0 * 2 + C * 7, Y0 + 30 * 6 + 36 + Rows * 28 + 52); FlatButton p = new FlatButton("", "left", delegate { month = month.AddMonths(-1); Invalidate(); }), n = new FlatButton("", "right", delegate { month = month.AddMonths(1); Invalidate(); }); p.Quiet = n.Quiet = true; p.SetBounds(Width - 82, 72, 30, 28); n.SetBounds(Width - 48, 72, 30, 28);
            FlatButton a = new FlatButton("Add event", "add", delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(day) + " new"); }), o = new FlatButton("Calendar", "open", delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(day)); }), s = new FlatButton("", "gear", delegate { Close(); Shell.Tool("/control datetime"); }); a.Primary = true; s.Quiet = true; a.Location = new Point(X0, Height - 42); o.Location = new Point(a.Right + 8, a.Top); s.SetBounds(Width - X0 - 32, a.Top, 32, 30); ToolTip tip = new ToolTip(); tip.SetToolTip(s, "Date and time settings"); Disposed += delegate { tip.Dispose(); }; Controls.AddRange(new Control[] { p, n, a, o, s }); t.Interval = 1000; t.Tick += delegate { Invalidate(new Rectangle(0, 0, Width, 66)); }; t.Start();
        }
        protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
        protected override void OnMouseWheel(MouseEventArgs e) { month = month.AddMonths(e.Delta > 0 ? -1 : 1); Invalidate(); }
        static Rectangle Cell(int i) { return new Rectangle(X0 + i % 7 * C + 2, Y0 + i / 7 * 30, C - 4, 28); }
        Rectangle Row(int i) { return new Rectangle(X0 - 4, Y0 + 180 + 32 + i * 28, Width - X0 * 2 + 8, 27); }
        /// <summary>0 to 41 a day, 100 and up an event.</summary>
        int At(Point p) { for (int i = 0; i < 42; i++) if (Cell(i).Contains(p)) return i; int n = CalEvent.On(day, day.AddDays(1)).Count; for (int i = 0; i < Rows && i < n; i++) if (Row(i).Contains(p)) return 100 + i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Cursor = h < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); int h = At(e.Location); if (h >= 100) { Close(); Shell.Tool("/calendar " + CalEvent.Tag(day)); } else if (h >= 0) { day = CalEvent.First(month).AddDays(h); if (day.Month != month.Month) month = new DateTime(day.Year, day.Month, 1); Invalidate(); } }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (e.Button == MouseButtons.Left && At(e.Location) >= 0 && At(e.Location) < 100) { DateTime d = day; BeginInvoke(new MethodInvoker(delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(d) + " new"); })); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; DateTime now = DateTime.Now; Theme.Draw(g, now.ToString("T"), Theme.Head, new Rectangle(X0, 8, Width - 20, 32), Theme.Text, Theme.Left); Theme.Draw(g, now.ToString("D"), Theme.Font, new Rectangle(X0, 40, Width - 20, 20), Theme.Accent, Theme.Left); Theme.Draw(g, month.ToString("y"), Theme.Bold, new Rectangle(X0, 72, 180, 28), Theme.Text, Theme.Left);
            for (int i = 0; i < 7; i++) Theme.Draw(g, CalEvent.DayName(i), Theme.Small, new Rectangle(X0 + i * C, 104, C, 22), Theme.Sub, Theme.Center); DateTime first = CalEvent.First(month); Dictionary<DateTime, List<CalEvent.Hit>> days = CalEvent.Days(first, first.AddDays(42)); List<CalEvent.Hit> l;
            for (int i = 0; i < 42; i++) { DateTime d = first.AddDays(i); Rectangle r = Cell(i); bool today = d == DateTime.Today; if (today) Theme.Fill(g, Theme.Accent, r, Theme.Radius(6)); else if (hot == i) Theme.Fill(g, Theme.Hover, r, Theme.Radius(6)); if (d == day) Theme.Stroke(g, today ? Theme.Text : Theme.Accent, r, Theme.Radius(6)); Theme.Draw(g, d.Day.ToString(), today ? Theme.Bold : Theme.Font, r, today ? Theme.OnAccent : d.Month == month.Month ? Theme.Text : Theme.Mix(Theme.Surface, Theme.Sub, .55), Theme.Center); if (days.TryGetValue(d, out l)) CalEvent.Dots(g, l, r.X + r.Width / 2, r.Bottom - 6, today ? (Color?)Theme.OnAccent : null); }
            int y = Y0 + 180 + 4; using (Pen p = new Pen(Theme.CardLine)) g.DrawLine(p, X0, y, Width - X0, y); Theme.Draw(g, CalEvent.Near(day), Theme.Bold, new Rectangle(X0, y + 4, Width - X0 * 2, 22), Theme.Text, Theme.Left); l = CalEvent.On(day, day.AddDays(1)); if (l.Count == 0) Theme.Draw(g, "Nothing planned", Theme.Font, new Rectangle(X0, y + 28, Width - X0 * 2, 22), Theme.Sub, Theme.Left);
            for (int i = 0; i < Rows && i < l.Count; i++) { Rectangle r = Row(i); if (hot == 100 + i) Theme.Fill(g, Theme.Hover, r, Theme.Radius(6)); if (i == Rows - 1 && l.Count > Rows) { Theme.Draw(g, "+" + (l.Count - i) + " more", Theme.Font, new Rectangle(r.X + 16, r.Y, r.Width - 20, r.Height), Theme.Sub, Theme.Left); break; } Theme.Fill(g, l[i].Event.Color, new Rectangle(r.X + 4, r.Y + 6, 4, r.Height - 12), 2); Theme.Draw(g, l[i].Event.Title, Theme.Font, new Rectangle(r.X + 16, r.Y, r.Width - 96, r.Height), Theme.Text, Theme.Left); Theme.Draw(g, l[i].Event.AllDay ? "All day" : l[i].At.ToString("t"), Theme.Small, new Rectangle(r.Right - 76, r.Y, 70, r.Height), Theme.Sub, Theme.Left | TextFormatFlags.Right); } base.OnPaint(e);
        }
    }

    internal class VolumeFlyout : Flyout
    {
        public VolumeFlyout(MethodInvoker changed)
        {
            Size = new Size(300, 100); bool ok = Mixer.Available; FlatButton m = new FlatButton("", Mixer.Muted ? "mute" : "volume", null); m.Quiet = true; m.SetBounds(12, 14, 34, 32); m.Click += delegate { Mixer.Muted = !Mixer.Muted; m.Glyph = Mixer.Muted ? "mute" : "volume"; m.Invalidate(); changed(); };
            Slider s = new Slider(0, 100, Mixer.Volume); s.SetBounds(50, 18, 238, 24); s.Suffix = "%"; s.Changed += delegate { Mixer.Volume = s.Value; }; s.Released += delegate { System.Media.SystemSounds.Beep.Play(); };
            FlatButton o = new FlatButton(ok ? "Open volume control" : "No sound device found", "props", delegate { Close(); Shell.Tool("/control sound"); }); o.Location = new Point(12, 58); o.Enabled = m.Enabled = s.Enabled = ok; Controls.AddRange(new Control[] { m, s, o });
        }
    }

    /// <summary>Replaces tray balloons. Toasts stack above the taskbar and never take focus.</summary>
    internal class Toast : Form
    {
        static readonly List<Toast> open = new List<Toast>(); public static Taskbar Bar; readonly string title, text, icon; readonly Image pic; readonly MethodInvoker click, timeout; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); bool used; int textH;
        Toast(string ti, string tx, string ic, Image p, MethodInvoker c, MethodInvoker to)
        {
            title = ti; text = tx; icon = ic; pic = p; click = c; timeout = to; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            textH = Math.Min(120, TextRenderer.MeasureText(text, Theme.Font, new Size(262, 1000), Theme.Wrap).Height + 4); Size = new Size(350, 14 + (title.Length > 0 ? 24 : 0) + Math.Max(textH, 32) + 14); if (Settings.CornerRadius > 0) Region = new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Settings.CornerRadius));
            t.Interval = Settings.ToastSeconds * 1000; t.Tick += delegate { if (Bounds.Contains(Cursor.Position)) return; if (!used && timeout != null) timeout(); used = true; Close(); }; t.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; p.ClassStyle |= 0x20000; return p; } }
        public static void Show(string title, string text, string icon, Image pic, MethodInvoker click, MethodInvoker timeout) { if (Bar == null) return; if (open.Count >= 5) open[0].Close(); Toast n = new Toast(title, text, icon, pic, click, timeout); n.behind = Glass.Snap(); open.Add(n); Stack(); n.Show(); Native.SetWindowPos(n.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); }
        Bitmap behind, back; Rectangle backAt;
        static void Stack() { Rectangle w = Screen.PrimaryScreen.WorkingArea; bool top = Bar.EdgeIndex == 1; int y = top ? w.Top + 10 : w.Bottom - 10; foreach (Toast t in open) { int x = Bar.EdgeIndex == 0 ? w.Left + 10 : w.Right - t.Width - 10; if (!top) y -= t.Height; t.Location = new Point(x, y); if (top) y += t.Height + 8; else y -= 8; } }
        protected override void OnFormClosed(FormClosedEventArgs e) { t.Dispose(); if (behind != null) behind.Dispose(); if (back != null) back.Dispose(); behind = back = null; open.Remove(this); Stack(); base.OnFormClosed(e); }
        protected override void OnMouseUp(MouseEventArgs e) { bool x = e.X > Width - 34 && e.Y < 34; if (!x && !used && click != null) click(); used = true; Close(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; if (behind != null && backAt != Bounds) { if (back != null) back.Dispose(); backAt = Bounds; back = Glass.Behind(behind, Bounds, Theme.Surface, Glass.Alpha); } if (back != null) g.DrawImage(back, new Rectangle(Point.Empty, back.Size)); else g.Clear(Theme.Surface); Theme.Fill(g, icon == "error" ? Theme.Danger : Theme.Accent, new Rectangle(0, 0, 4, Height), 0); Image i = icon != null ? Ico.Get(icon, 32) : pic; if (i != null) g.DrawImage(i, 16 + (32 - Math.Min(32, i.Width)) / 2, 16, Math.Min(32, i.Width), Math.Min(32, i.Height));
            int y = 14; if (title.Length > 0) { Theme.Draw(g, title, Theme.Bold, new Rectangle(60, y, Width - 100, 20), Theme.Text, Theme.Left); y += 24; } Theme.Draw(g, text, Theme.Font, new Rectangle(60, y, 262, textH), Theme.Text, Theme.Wrap); Ico.DrawGlyph(g, "close", new Rectangle(Width - 32, 8, 24, 24), 12, Theme.Sub); Theme.Stroke(g, Theme.Border, ClientRectangle, Settings.CornerRadius);
        }
    }

    internal class PowerDialog : ChromeForm
    {
        class Big : Paintable
        {
            public string Glyph; public Color Tint; public Big(string g, string t, Color c, MethodInvoker go) { Glyph = g; Text = t; Tint = c; Size = new Size(100, 104); SetStyle(ControlStyles.Selectable, true); TabStop = true; Click += delegate { go(); }; }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; if (hot || Focused) Theme.Fill(g, Theme.Hover, ClientRectangle, Theme.Radius(8)); Rectangle r = new Rectangle((Width - 56) / 2, 10, 56, 56); Theme.Fill(g, down ? Theme.Mix(Tint, Color.Black, .2) : Tint, r, 14); Ico.DrawGlyph(g, Glyph, r, 30, Color.White); Theme.Draw(g, Text, Theme.Font, new Rectangle(0, 72, Width, 24), Theme.Text, Theme.Center); }
        }
        public PowerDialog(bool logoff)
        {
            Resizable = false; ShowMin = false; ShowInTaskbar = false; TopMost = true; SetIcon(logoff ? "user" : "power"); Text = logoff ? "Log off Windows" : "Turn off computer"; Color amber = Color.FromArgb(222, 142, 28), red = Color.FromArgb(207, 58, 46), green = Color.FromArgb(63, 155, 58), blue = Color.FromArgb(44, 107, 224); List<Big> l = new List<Big>();
            if (logoff) { l.Add(new Big("lock", "Lock", blue, delegate { Close(); Native.LockWorkStation(); })); l.Add(new Big("switch", "Switch user", green, delegate { Close(); Power.SwitchUser(); })); l.Add(new Big("logoff", "Log off", amber, delegate { Close(); Power.LogOff(); })); }
            else { l.Add(new Big("sleep", "Stand by", amber, delegate { Close(); Power.Suspend(false); })); l.Add(new Big("save", "Hibernate", blue, delegate { Close(); Power.Suspend(true); })); l.Add(new Big("power", "Turn off", red, delegate { Close(); Power.TurnOff(); })); l.Add(new Big("restart", "Restart", green, delegate { Close(); Power.Restart(); })); }
            int x = 22; foreach (Big b in l) { b.Location = new Point(x, TitleH + 14); x += 108; Controls.Add(b); } ClientSize = new Size(x + 14, TitleH + 186); FlatButton c = new FlatButton("Cancel", null, delegate { Close(); }); c.Width = 90; c.Location = new Point(Width - 112, Height - 46); Controls.Add(c); CancelButton = c; ActiveControl = logoff ? l[2] : l[2];
            Shown += delegate { Native.ForceForeground(Handle); };
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); }
    }

    internal class RunDialog : ChromeForm
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU"; readonly TextField box = new TextField("Program, folder, document or web address", null); readonly FlatButton ok, admin, history; readonly PictureBox pic = new GlassPicture();
        public RunDialog() : this(null) { }
        public RunDialog(string preset)
        {
            Text = "Run"; Resizable = false; ShowMin = false; SetIcon("run"); ClientSize = new Size(460, 206); TopMost = true; Rectangle w = Screen.PrimaryScreen.WorkingArea; StartPosition = FormStartPosition.Manual; Location = new Point(w.X + 16, w.Bottom - Height - 16);
            pic.Image = Ico.Get("run", 48); pic.SetBounds(22, TitleH + 8, 48, 48); TextLabel l = new TextLabel("Type the name of a program, folder, document or Internet resource, and Windows will open it for you."); l.SetBounds(84, TitleH + 12, 350, 44); box.SetBounds(22, TitleH + 66, 380, 32);
            history = new FlatButton("", "down", delegate { Recent(); }); history.SetBounds(406, TitleH + 66, 32, 32); admin = new FlatButton("Run as...", "user", delegate { Go("runas"); }); admin.Location = new Point(22, Height - 48); FlatButton br = new FlatButton("Browse...", null, delegate { Browse(); }), ca = new FlatButton("Cancel", null, delegate { Close(); }); ok = new FlatButton("OK", null, delegate { Go(null); }); ok.Primary = true;
            ok.SetBounds(166, Height - 48, 86, 30); ca.SetBounds(259, Height - 48, 86, 30); br.SetBounds(352, Height - 48, 86, 30); Controls.AddRange(new Control[] { box, history, admin, ok, ca, br, pic, l }); AcceptButton = ok; CancelButton = ca; List<string> m = Mru(); if (preset != null) box.Text = preset; else if (m.Count > 0) { box.Text = m[0]; box.Box.SelectAll(); }
            box.Box.TextChanged += delegate { ok.Enabled = admin.Enabled = box.Text.Trim().Length > 0; }; ok.Enabled = admin.Enabled = box.Text.Length > 0; ActiveControl = box.Box; Shown += delegate { Native.ForceForeground(Handle); box.Box.Focus(); Native.SHAutoComplete(box.Box.Handle, 0x10000001 | 2); };
        }
        /// <summary>The same history classic explorer keeps, so entries survive switching shells.</summary>
        public static List<string> Mru()
        {
            List<string> r = new List<string>(); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) { if (k == null) return r; foreach (char c in Convert.ToString(k.GetValue("MRUList", ""))) { string v = k.GetValue(c.ToString()) as string; if (v == null) continue; r.Add(v.EndsWith("\\1") ? v.Substring(0, v.Length - 2) : v); } } return r;
        }
        public static void Remember(string cmd)
        {
            List<string> l = Mru(); l.RemoveAll(delegate(string s) { return Util.Same(s, cmd); }); l.Insert(0, cmd); if (l.Count > 26) l.RemoveRange(26, l.Count - 26);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) { string order = ""; for (int i = 0; i < l.Count; i++) { char c = (char)('a' + i); order += c; k.SetValue(c.ToString(), l[i] + "\\1"); } k.SetValue("MRUList", order); }
        }
        void Recent() { ContextMenuStrip m = Ui.Menu(); foreach (string s in Mru()) { string v = s; Ui.Item(m.Items, s.Replace("&", "&&"), null, delegate { box.Text = v; box.Box.Focus(); box.Box.SelectAll(); }); } if (m.Items.Count == 0) Ui.Item(m.Items, "(No history yet)", null, null).Enabled = false; m.MinimumSize = new Size(416, 0); m.Show(box, 0, box.Height + 2); }
        void Browse() { using (OpenFileDialog d = new OpenFileDialog()) { d.Title = "Browse"; d.Filter = "Programs|*.exe;*.pif;*.com;*.bat;*.cmd|All Files|*.*"; if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.FileName.IndexOf(' ') >= 0 ? "\"" + d.FileName + "\"" : d.FileName; } }
        void Go(string verb) { string c = box.Text.Trim(); if (c.Length == 0) return; if (Shell.RunCommand(this, c, verb)) { Remember(c); Close(); } else { box.Box.Focus(); box.Box.SelectAll(); } }
    }
}
