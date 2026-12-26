using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace XPerienceME
{
    /// <summary>The logo, drawn in the colours of the current theme.</summary>
    internal static class Brand
    {
        static Color Between(Color c, double lo, double hi) { for (int i = 0; i < 24 && Theme.Luma(c) < lo; i++) c = Theme.Mix(c, Color.White, .08); for (int i = 0; i < 24 && Theme.Luma(c) > hi; i++) c = Theme.Mix(c, Color.Black, .08); return c; }
        static Color Main { get { return Between(Theme.Accent, .22, .62); } } // a near-white or near-black accent would hide the X or the tile
        static Color Second { get { Color a = Theme.Accent, s = Theme.StartBtn; return Math.Abs(a.R - s.R) + Math.Abs(a.G - s.G) + Math.Abs(a.B - s.B) < 90 ? Theme.Mix(Main, Color.Black, .28) : Between(s, .14, .55); } }
        public static Color Sky { get { return Theme.Mix(Main, Color.Black, .34); } }
        public static Color Horizon { get { return Theme.Mix(Main, Color.White, .42); } }
        public static Color Hill { get { return Second; } }
        public static Color HillDark { get { return Theme.Mix(Second, Color.Black, .4); } }
        public static Color Spark { get { return Theme.Mix(Main, Color.White, .64); } }
        /// <summary>The accent, light enough to stand out on black.</summary>
        public static Color Glow { get { return Between(Theme.Accent, .45, .9); } }
        public static string Key { get { return Theme.Accent.ToArgb().ToString("X") + Theme.StartBtn.ToArgb().ToString("X"); } }

        public static Bitmap Logo(int size)
        {
            using (Bitmap b = new Bitmap(512, 512, PixelFormat.Format32bppArgb))
            {
                Rectangle all = new Rectangle(0, 0, 512, 512); using (Bitmap art = new Bitmap(512, 512, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(art)) using (LinearGradientBrush sky = new LinearGradientBrush(all, Sky, Horizon, 90f)) using (LinearGradientBrush far = new LinearGradientBrush(all, Hill, HillDark, 90f)) using (LinearGradientBrush near = new LinearGradientBrush(new Rectangle(0, 330, 512, 190), Theme.Mix(Hill, Color.White, .16), HillDark, 90f))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias; g.FillRectangle(sky, all); Land(g, far, 372, 120, 300, 250, 310, 400); Land(g, near, 440, 170, 420, 300, 330, 338);
                        using (Pen shade = Line(Color.FromArgb(56, Theme.Mix(Sky, Color.Black, .5)))) { g.DrawLine(shade, 160, 164, 352, 356); g.DrawLine(shade, 352, 164, 160, 356); }
                        using (Pen white = Line(Color.White)) using (Pen spark = Line(Spark)) { g.DrawLine(white, 160, 152, 352, 344); g.DrawLine(white, 160, 344, 218, 286); g.DrawLine(spark, 294, 210, 352, 152); }
                    }
                    using (Graphics g = Graphics.FromImage(b)) using (TextureBrush t = new TextureBrush(art)) using (GraphicsPath p = Theme.Round(new RectangleF(16, 16, 480, 480), 112)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(t, p); }
                }
                return Ico.Resize(b, size, size);
            }
        }
        static Pen Line(Color c) { Pen p = new Pen(c, 74); p.StartCap = p.EndCap = LineCap.Round; return p; }
        static void Land(Graphics g, Brush b, int y0, int x1, int y1, int x2, int y2, int y3) { using (GraphicsPath p = new GraphicsPath()) { p.AddBezier(0, y0, x1, y1, x2, y2, 512, y3); p.AddLine(512, y3, 512, 512); p.AddLine(512, 512, 0, 512); p.CloseFigure(); g.FillPath(b, p); } }

        /// <summary>The sixteen colours of the boot screen: greys for the lettering, the rest from the theme.</summary>
        public static Color[] BootPalette()
        {
            Color k = Color.Black, w = Color.White, a = Glow;
            return new Color[] { k, Theme.Mix(k, a, .3), Color.FromArgb(70, 70, 70), Theme.Mix(k, a, .6), HillDark, Theme.Mix(Sky, Horizon, .2), Color.FromArgb(126, 126, 126), Theme.Mix(Hill, HillDark, .4), a, Sky, Theme.Mix(Sky, Horizon, .4), Theme.Mix(Sky, Horizon, .8), Spark, Color.FromArgb(188, 188, 188), Theme.Mix(Sky, Horizon, .6), w };
        }
    }
}
