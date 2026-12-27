using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>
    /// The screen saver: light in the theme's colours, with a clock. Windows runs a copy of this program named
    /// XPerienceME.scr with /s to show it, /p and a window to draw a preview in that window, and /c for its settings.
    /// </summary>
    internal static class Saver
    {
        const string Key = @"Software\XPerienceME", Old = "OldSaver"; public static readonly string[] Styles = { "Waves", "Glow" };
        public static string Path_ { get { return Path.Combine(Setup.Dir, "XPerienceME.scr"); } }
        public static bool Here { get { return Util.Same(Path.GetExtension(Application.ExecutablePath), ".scr"); } }
        public static int Run(string[] a)
        {
            string c = a.Length > 0 ? a[0].Trim().ToLowerInvariant() : "/c", rest = a.Length > 1 ? a[1] : c.Length > 3 ? c.Substring(3) : ""; if (c.Length > 1 && c[0] == '-') c = "/" + c.Substring(1);
            if (c.StartsWith("/s")) { using (Show s = new Show()) Application.Run(s); return 0; }
            if (c.StartsWith("/p") || c.StartsWith("/l")) { int h; if (!int.TryParse(rest, out h) || !IsWindow(new IntPtr(h))) return 1; using (Little l = new Little(new IntPtr(h))) Application.Run(l); return 0; }
            Application.Run(new SaverDialog()); return 0;
        }
        [DllImport("user32")] internal static extern bool IsWindow(IntPtr h); [DllImport("user32")] internal static extern bool GetClientRect(IntPtr h, out Native.RECT r);

        /// <summary>Puts the current program in place as the screen saver file.</summary>
        public static void Place() { string d = Path_; if (File.Exists(d)) try { File.SetAttributes(d, FileAttributes.Normal); File.Delete(d); } catch (UnauthorizedAccessException) { File.Move(d, Path.Combine(Setup.Dir, "x" + DateTime.Now.Ticks + ".old")); } File.Copy(Setup.ExePath, d, true); }
        /// <summary>Replaces Windows' own logo screen saver, once. A different one, or none, was the user's choice and stays.</summary>
        public static void Adopt()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) { if (k.GetValue(Old) != null || !File.Exists(Path_)) return; string was = ScreenSavers.Get("SCRNSAVE.EXE"); k.SetValue(Old, was); if (!Util.Same(Path.GetFileName(was), "logon.scr")) return; }
            ScreenSavers.Set("SCRNSAVE.EXE", Path_); Native.SpiPtr(17, 1, IntPtr.Zero, 3);
        }
        public static void Restore()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
            {
                string was = Convert.ToString(k.GetValue(Old, "")); k.DeleteValue(Old, false); if (!Util.Same(Path.GetFileName(ScreenSavers.Current), "XPerienceME.scr")) return;
                if (was.Length == 0 || Util.Same(Path.GetFileName(was), "XPerienceME.scr")) was = Path.Combine(Environment.SystemDirectory, "logon.scr"); ScreenSavers.Set("SCRNSAVE.EXE", was);
            }
        }

        /// <summary>Draws the picture. The light is drawn small and stretched, which is both soft and quick enough for an old computer.</summary>
        internal class Scene : IDisposable
        {
            readonly Bitmap low; readonly Size z; readonly DateTime began = DateTime.Now; readonly Color lo, hi, ac, warm, cool; readonly int style = Settings.SaverStyle; Bitmap clock; string shown; readonly double seed;
            public Scene(Size s)
            {
                z = s; int w = Util.Clamp(s.Width / 3, 48, 420); low = new Bitmap(w, Math.Max(24, w * s.Height / Math.Max(1, s.Width)), PixelFormat.Format32bppRgb); ac = Theme.Accent; if (Theme.Luma(ac) < .16) ac = Theme.Mix(ac, Color.White, .3); warm = Glass.Beside(ac, 48); cool = Glass.Beside(ac, -34); lo = Theme.Mix(ac, Color.FromArgb(5, 7, 13), .94); hi = Theme.Mix(cool, Color.FromArgb(8, 10, 20), .82); seed = new Random().NextDouble() * 200;
            }
            public void Dispose() { low.Dispose(); if (clock != null) clock.Dispose(); }
            static float Sin(double v) { return (float)Math.Sin(v); }
            public void Light()
            {
                double t = (DateTime.Now - began).TotalSeconds + seed; float w = low.Width, h = low.Height; Rectangle all = new Rectangle(-1, -1, low.Width + 2, low.Height + 2);
                using (Graphics g = Graphics.FromImage(low)) using (LinearGradientBrush back = new LinearGradientBrush(all, lo, hi, 65f))
                {
                    g.FillRectangle(back, all); g.SmoothingMode = SmoothingMode.AntiAlias; if (style == 1) { Glow(g, t, w, h); return; }
                    for (int i = 0; i < 6; i++)
                    {
                        float k = i / 5f, y = h * (.36f + k * .09f + .10f * Sin(t * .11 + k * 1.9)), lift = h * (.34f * Sin(t * .083 + k * 1.3) + .10f * Sin(t * .19 + k * 3)), end = h * (.30f + k * .10f + .18f * Sin(t * .097 + 2 + k * 1.6)), wide = h * (.20f + .07f * Sin(t * .13 + k * 2.4)), a = w * (.28f + .08f * Sin(t * .071 + k)), b = w * (.66f + .08f * Sin(t * .089 + k * 2));
                        Color c = k < .5f ? Theme.Mix(cool, ac, k * 2) : Theme.Mix(ac, warm, k * 2 - 1);
                        using (GraphicsPath p = new GraphicsPath()) using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(-2, 0, w + 4, h), Color.FromArgb(18, c), Color.FromArgb(125, c), 12f + 8 * Sin(t * .05 + i)))
                        {
                            p.AddBezier(-6, y, a, y + lift, b, y - lift, w + 6, end); p.AddLine(w + 6, end, w + 6, end + wide); p.AddBezier(w + 6, end + wide, b, y - lift + wide * 1.5f, a, y + lift + wide * 1.7f, -6, y + wide * 1.2f); p.CloseFigure(); f.WrapMode = WrapMode.TileFlipXY; g.FillPath(f, p);
                        }
                    }
                }
            }
            void Glow(Graphics g, double t, float w, float h)
            {
                for (int i = 0; i < 6; i++)
                {
                    float r = h * (.34f + .07f * (i % 3) + .06f * Sin(t * .14 + i * 2)), x = w * (.5f + .48f * Sin(t * (.050 + i * .007) + i * 1.7)), y = h * (.5f + .44f * Sin(t * (.061 + i * .009) + i * 2.9 + 1)); Color c = i % 3 == 0 ? ac : i % 3 == 1 ? cool : warm;
                    using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(x - r, y - r, r * 2, r * 2); using (PathGradientBrush b = new PathGradientBrush(p)) { b.CenterColor = Color.FromArgb(150, c); b.SurroundColors = new Color[] { Color.FromArgb(0, c) }; b.SetSigmaBellShape(1f); g.FillPath(b, p); } }
                }
            }
            public void Paint(Graphics g, Rectangle r, bool time)
            {
                g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(low, r, 0, 0, low.Width, low.Height, GraphicsUnit.Pixel); g.CompositingMode = CompositingMode.SourceOver; if (!time || !Settings.SaverClock && !Settings.SaverDate) return;
                string now = (Settings.SaverClock ? DateTime.Now.ToString("t") : "") + "\n" + (Settings.SaverDate ? DateTime.Now.ToString("D") : ""); if (now != shown) { shown = now; if (clock != null) clock.Dispose(); clock = Write(now, r.Size); }
                double t = (DateTime.Now - began).TotalSeconds + seed; int mx = r.Width - clock.Width, my = r.Height - clock.Height; g.DrawImage(clock, r.X + mx / 2 + (int)(mx * .30 * Math.Sin(t * .021)), r.Y + my / 2 + (int)(my * .30 * Math.Sin(t * .033 + 1)), clock.Width, clock.Height); // always on the move, so nothing burns in
            }
            static Bitmap Write(string s, Size r)
            {
                string[] p = s.Split('\n'); float big = Math.Max(7, r.Height / 5.6f), small = Math.Max(4, r.Height / 27f); using (Font a = new Font(Theme.Font.FontFamily, big, FontStyle.Regular, GraphicsUnit.Pixel)) using (Font b = new Font(Theme.Font.FontFamily, small, FontStyle.Regular, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic))
                {
                    f.FormatFlags |= StringFormatFlags.NoWrap; SizeF x, y; using (Bitmap q = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(q)) { x = p[0].Length > 0 ? g.MeasureString(p[0], a, 9999, f) : SizeF.Empty; y = p[1].Length > 0 ? g.MeasureString(p[1], b, 9999, f) : SizeF.Empty; } int pad = Math.Max(2, r.Height / 90), w = (int)Math.Max(x.Width, y.Width) + pad * 4, h = (int)(x.Height + y.Height) + pad * 3; Bitmap m = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(m)) { g.TextRenderingHint = TextRenderingHint.AntiAlias; for (int i = 0; i < 2; i++) { int o = i == 0 ? Math.Max(1, r.Height / 350) : 0; using (SolidBrush k = new SolidBrush(i == 0 ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(240, 255, 255, 255))) using (SolidBrush d = new SolidBrush(i == 0 ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(205, 255, 255, 255))) { if (p[0].Length > 0) g.DrawString(p[0], a, k, (w - x.Width) / 2 + o, pad + o, f); if (p[1].Length > 0) g.DrawString(p[1], b, d, (w - y.Width) / 2 + o, pad + x.Height + o, f); } } } return m;
                }
            }
        }

        /// <summary>One black window per monitor. The first one runs the show and any sign of life ends it.</summary>
        class Show : Form
        {
            readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); readonly List<Show> more = new List<Show>(); readonly Show first; readonly Scene scene; Point from; bool seen; readonly DateTime born = DateTime.Now;
            public Show() : this(null, Screen.PrimaryScreen.Bounds) { foreach (Screen s in Screen.AllScreens) if (!s.Primary) more.Add(new Show(this, s.Bounds)); t.Interval = 40; t.Tick += delegate { scene.Light(); Invalidate(); Update(); foreach (Show s in more) { s.Invalidate(); s.Update(); } }; }
            Show(Show f, Rectangle r) { first = f; scene = f == null ? new Scene(r.Size) : f.scene; Text = "XPerienceME"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; BackColor = Color.Black; Bounds = r; KeyPreview = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true); if (f == null) scene.Light(); }
            protected override void OnShown(EventArgs e) { base.OnShown(e); if (first != null) return; Cursor.Hide(); foreach (Show s in more) s.Show(this); Native.ForceForeground(Handle); t.Start(); }
            static bool Far(Point a, Point b) { return Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) > 10; }
            void End() { if (first != null) { first.End(); return; } if (!t.Enabled) return; t.Stop(); Cursor.Show(); Close(); }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Point p = Cursor.Position; Show f = first ?? this; if (!f.seen) { f.seen = true; f.from = p; } else if (Far(p, f.from)) End(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); End(); }
            protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); End(); }
            protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); End(); }
            protected override void OnPaint(PaintEventArgs e) { scene.Paint(e.Graphics, ClientRectangle, first == null); }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x112 && (m.WParam.ToInt32() & 0xFFF0) == 0xF140) return; if (m.Msg == 0x1C && m.WParam == IntPtr.Zero && first == null && (DateTime.Now - born).TotalSeconds > 2) BeginInvoke(new MethodInvoker(End)); base.WndProc(ref m); } // no second screen saver on top, and out of the way when another program comes forward
            protected override void Dispose(bool d) { if (d && first == null) { t.Dispose(); foreach (Show s in more) s.Dispose(); scene.Dispose(); } base.Dispose(d); }
        }

        /// <summary>The preview inside another program's window. It ends when that window goes.</summary>
        class Little : ApplicationContext
        {
            readonly Pane pane; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); readonly IntPtr host;
            public Little(IntPtr h) { host = h; Native.RECT r; GetClientRect(h, out r); pane = new Pane(h, new Size(Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top))); t.Interval = 60; t.Tick += delegate { if (!IsWindow(host) || !IsWindow(pane.Handle)) { t.Stop(); ExitThread(); return; } pane.Step(); }; t.Start(); }
            protected override void Dispose(bool d) { if (d) { t.Dispose(); pane.Dispose(); } base.Dispose(d); }
            class Pane : Control
            {
                readonly IntPtr parent; readonly Scene scene; public Pane(IntPtr p, Size z) { parent = p; scene = new Scene(z); scene.Light(); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true); Size = z; CreateControl(); }
                protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.Parent = parent; c.Style = 0x50000000; return c; } }
                public void Step() { scene.Light(); Invalidate(); Update(); }
                protected override void OnPaint(PaintEventArgs e) { scene.Paint(e.Graphics, ClientRectangle, true); }
                protected override void Dispose(bool d) { if (d) scene.Dispose(); base.Dispose(d); }
            }
        }
    }

    /// <summary>What the screen saver shows.</summary>
    internal class SaverDialog : ChromeForm
    {
        public SaverDialog()
        {
            Text = "Screen saver settings"; SetIcon("display"); Resizable = ShowMin = false; ClientSize = new Size(500, 300); StartPosition = FormStartPosition.CenterScreen; SettingsPage p = new SettingsPage(); Dropdown s = new Dropdown(Saver.Styles, Util.Clamp(Settings.SaverStyle, 0, Saver.Styles.Length - 1)); s.Width = 160; p.Row("Style", "Both use the colours of your theme", s); Toggle c = new Toggle(Settings.SaverClock), d = new Toggle(Settings.SaverDate); p.Row("Show the time", null, c); p.Row("Show the date", null, d);
            Panel foot = new GlassPanel(); foot.BackColor = Theme.Back; foot.Dock = DockStyle.Bottom; foot.Height = 54; FlatButton ok = new FlatButton("OK", null, null), no = new FlatButton("Cancel", null, null); ok.Primary = true; ok.Width = no.Width = 92; no.Location = new Point(ClientSize.Width - 24 - 92, 10); ok.Location = new Point(no.Left - 100, 10); foot.Controls.AddRange(new Control[] { ok, no }); Controls.Add(p); Controls.Add(foot); p.BringToFront(); AcceptButton = ok; CancelButton = no; no.Click += delegate { Close(); };
            ok.Click += delegate { Settings.Load(); Settings.SaverStyle = s.Index; Settings.SaverClock = c.Checked; Settings.SaverDate = d.Checked; Settings.Save(); Close(); }; Shown += delegate { Native.ForceForeground(Handle); };
        }
    }
}
