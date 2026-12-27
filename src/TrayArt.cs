using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Notification icons in one style: line drawings for the ones Windows adds, and a single-colour version of everybody else's.</summary>
    internal static class TrayArt
    {
        /// <summary>The line drawing for one of Windows' own icons, or null.</summary>
        static string Known(TrayIcon i)
        {
            string p = i.Key.Substring(0, i.Key.LastIndexOf(':')).ToLowerInvariant(), c = i.Class;
            switch (p)
            {
                case "wscntfy": return "shield"; case "wuauclt": return "refresh"; case "msmsgs": return "chat"; case "taskmgr": return "chart"; case "msimn": return "bell"; case "spoolsv": return "print";
            }
            if (p != "xperienceme" && p != "explorer") return null;
            if (c == "Connections Tray") return "wired"; if (c == "SystemTray_Main") return i.Id == 1227 ? "volume" : i.Id == 1226 ? "usb" : i.Id == 1225 ? "battery" : null;
            return null;
        }
        /// <summary>Windows' own speaker, which is left out while XPerienceME shows one.</summary>
        public static bool Spare(TrayIcon i) { return Settings.ShowVolume && i.Id == 1227 && i.Class == "SystemTray_Main"; }
        class Look { public Bitmap Mono; public Color For; public int Mark; } // Mark: 1 a red cross or stop, 2 a yellow warning
        static readonly Dictionary<Image, Look> looks = new Dictionary<Image, Look>();
        public static void Forget(Image i) { Look l; if (i != null && looks.TryGetValue(i, out l)) { l.Mono.Dispose(); looks.Remove(i); } }

        /// <summary>One colour, keeping the shading: what stands out against the bar in the original also stands out here.</summary>
        static Look Make(Image src, Color ink)
        {
            Look l = new Look(); l.For = ink; Bitmap b = new Bitmap(16, 16, PixelFormat.Format32bppArgb); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, 16, 16); }
            Color[] px = new Color[256]; int lo = 255, hi = 0, seen = 0, red = 0, yellow = 0;
            for (int k = 0; k < 256; k++) { Color c = px[k] = b.GetPixel(k % 16, k / 16); if (c.A < 40) continue; seen++; int y = (c.R * 30 + c.G * 59 + c.B * 11) / 100; lo = Math.Min(lo, y); hi = Math.Max(hi, y); if (c.R > 180 && c.G < 90 && c.B < 90) red++; else if (c.R > 200 && c.G > 160 && c.B < 90) yellow++; }
            l.Mark = red >= 8 ? 1 : yellow >= 14 ? 2 : 0; bool light = ink.GetBrightness() > .5f; int span = hi - lo;
            for (int k = 0; k < 256; k++)
            {
                Color c = px[k]; if (c.A == 0) continue; float t = 1; if (span > 24) { float y = ((c.R * 30 + c.G * 59 + c.B * 11) / 100f - lo) / span; t = .22f + .78f * (light ? y : 1 - y); }
                b.SetPixel(k % 16, k / 16, Color.FromArgb(Util.Clamp((int)(c.A * t), 0, 255), ink));
            }
            l.Mono = b; return l;
        }
        public static void Draw(Graphics g, TrayIcon i, Rectangle r)
        {
            Rectangle at = new Rectangle(r.X + (r.Width - 16) / 2, r.Y + (r.Height - 16) / 2, 16, 16); if (!Settings.ModernTray) { g.DrawImage(i.Picture, at); return; }
            Color ink = Theme.BarText; Look l; if (!looks.TryGetValue(i.Picture, out l) || l.For.ToArgb() != ink.ToArgb()) { Forget(i.Picture); if (looks.Count > 200) { foreach (Look o in looks.Values) o.Mono.Dispose(); looks.Clear(); } looks[i.Picture] = l = Make(i.Picture, ink); }
            string n = Known(i); if (n == null) { g.DrawImageUnscaled(l.Mono, at.X, at.Y); return; }
            if (n == "volume" && l.Mark == 1) { Ico.DrawGlyph(g, "mute", r, 16, ink); return; }
            if (n == "battery") { Battery(g, at, ink); return; }
            Ico.DrawGlyph(g, n, r, 16, ink); if (l.Mark == 0) return;
            Rectangle m = new Rectangle(at.Right - 7, at.Bottom - 7, 8, 8); Theme.Fill(g, l.Mark == 1 ? Color.FromArgb(232, 72, 60) : Color.FromArgb(255, 183, 50), m, 4);
        }
        static void Battery(Graphics g, Rectangle r, Color ink)
        {
            PowerStatus p = SystemInformation.PowerStatus; float v = Math.Max(0, Math.Min(1, p.BatteryLifePercent)); bool plug = p.PowerLineStatus == PowerLineStatus.Online; Color c = v < .15f && !plug ? Color.FromArgb(232, 72, 60) : ink;
            Theme.Stroke(g, ink, new Rectangle(r.X, r.Y + 4, 14, 9), 2); Theme.Fill(g, ink, new Rectangle(r.X + 14, r.Y + 7, 2, 3), 0); Theme.Fill(g, plug ? Color.FromArgb(56, 214, 122) : c, new Rectangle(r.X + 2, r.Y + 6, Math.Max(1, (int)(10 * v)), 5), 1);
        }
    }

    /// <summary>The taskbar's tooltip. The .NET one stays blank there, because its window belongs to one that never takes the focus.</summary>
    internal class Hint : Form
    {
        readonly Timer wait = new Timer(); string text = ""; Rectangle at; readonly Taskbar bar; Size inner; int age; const TextFormatFlags Fl = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
        public Hint(Taskbar b)
        {
            bar = b; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            wait.Interval = 100; wait.Tick += delegate { Step(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE; p.ClassStyle |= 0x20000; return p; } }
        /// <summary>Sets what to say about the thing at this place; an empty text puts the tooltip away.</summary>
        public void Say(string s, Rectangle where)
        {
            bool was = Visible; if (was) Hide(); text = (s ?? "").Trim(); at = where; age = was ? 4 : 0; if (text.Length == 0) wait.Stop(); else wait.Start(); // moving along the bar shows the next one sooner
        }
        /// <summary>Changes the words without starting again.</summary>
        public void Update(string s) { s = (s ?? "").Trim(); if (s.Length == 0 || s == text || text.Length == 0) return; text = s; if (Visible) Place(); }
        void Step()
        {
            age++; if (!Visible) { if (age < 6) return; if (Control.MouseButtons != MouseButtons.None || !at.Contains(Cursor.Position)) { wait.Stop(); return; } Place(); Show(); Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); age = 6; return; }
            if (!at.Contains(Cursor.Position) || age > 90) { wait.Stop(); Hide(); }
        }
        void Place()
        {
            inner = TextRenderer.MeasureText(text, Theme.Font, new Size(320, 2000), Fl); Size = new Size(inner.Width + 20, inner.Height + 12); Location = bar.PopupAt(Size, new Rectangle(at.X + at.Width / 2 - Width / 2, at.Y, at.Width, at.Height));
            Region old = Region; Region = Settings.CornerRadius > 0 ? new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Math.Min(6, Settings.CornerRadius))) : null; if (old != null) old.Dispose(); Invalidate();
        }
        protected override void OnPaintBackground(PaintEventArgs e) { using (SolidBrush b = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(b, ClientRectangle); }
        protected override void OnPaint(PaintEventArgs e) { Theme.Stroke(e.Graphics, Theme.Border, ClientRectangle, Math.Min(6, Settings.CornerRadius)); TextRenderer.DrawText(e.Graphics, text, Theme.Font, new Rectangle(10, 6, inner.Width + 2, inner.Height + 2), Theme.Text, Fl); }
        protected override void Dispose(bool d) { if (d) wait.Dispose(); base.Dispose(d); }
    }
}
