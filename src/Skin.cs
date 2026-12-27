using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>
    /// Matches other programs to the theme using only settings Windows XP offers itself: system colours, title bar size
    /// and fonts. The user's own values are kept in the registry first and put back by Restore.
    /// </summary>
    internal static class Skin
    {
        const string Own = @"Software\XPerienceME\Skin", ColorKey = @"Control Panel\Colors"; const int MetricsSize = 500, CaptionH = 30;
        static readonly string[] names = { "ActiveTitle", "InactiveTitle", "TitleText", "InactiveTitleText", "GradientActiveTitle", "GradientInactiveTitle", "ActiveBorder", "InactiveBorder", "Hilight", "HilightText", "HotTrackingColor", "Menu", "MenuBar", "MenuHilight", "ButtonFace", "ButtonShadow", "ButtonLight", "InfoWindow", "InfoText", "Scrollbar", "AppWorkspace", "Window", "WindowText", "WindowFrame", "MenuText", "ButtonText", "GrayText", "ButtonHilight", "ButtonDkShadow" };
        static readonly string[] styled = { "ActiveCaption", "InactiveCaption", "CaptionText", "InactiveCaptionText", "GradientActiveCaption", "GradientInactiveCaption", "ActiveBorder", "InactiveBorder", "Highlight", "HighlightText", "HotTracking", "Menu", "MenuBar", "MenuHilight", "Btnface", "BtnShadow", "Light3d", "InfoBk", "InfoText", "Scrollbar", "AppWorkspace", "Window", "WindowText", "WindowFrame", "MenuText", "BtnText", "GrayText", "BtnHighlight", "DkShadow3d" }; // the same colours by the names a visual style uses
        static readonly int[] ids = { 2, 3, 9, 19, 27, 28, 10, 11, 13, 14, 26, 4, 30, 29, 15, 16, 22, 24, 23, 0, 12, 5, 8, 6, 7, 18, 17, 20, 21 };
        [DllImport("user32")] static extern bool SetSysColors(int n, int[] id, int[] c);
        [DllImport("user32")] static extern int GetSysColor(int i);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] static extern bool SpiBytes(uint a, uint p, [In, Out] byte[] b, uint f);

        public static bool On { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Own)) return k != null; } }
        public static void Apply()
        {
            Color a = Theme.Accent, face = Theme.Mix(Color.FromArgb(243, 244, 247), a, .02), title = Theme.TitleBack(true), idle = Theme.TitleBack(false), hi = Theme.Luma(a) > .55 ? Theme.Mix(a, Color.Black, .25) : a;
            Color[] c = { title, idle, Theme.On(title), Color.Gray, title, idle, title, idle, hi, Color.White, Theme.Mix(hi, Color.Black, .1), Color.White, face, hi, face, Theme.Mix(face, Color.Black, .3), Theme.Mix(face, Color.Black, .07), Color.White, Color.FromArgb(32, 38, 52), Theme.Mix(face, Color.Black, .04), Theme.Mix(face, Color.Black, .18) };
            byte[] m = Sane(Metrics()); bool fresh = !On;
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(Own)) using (RegistryKey reg = Registry.CurrentUser.CreateSubKey(ColorKey))
            {
                foreach (int i in ids) if (own.GetValue("Color" + i) == null) own.SetValue("Color" + i, GetSysColor(i)); if (fresh) { own.SetValue("Metrics", m, RegistryValueKind.Binary); own.SetValue("Animate", Animation); }
                bool style = false; try { style = Style.Sync(); } catch (IOException e) { Log.Error("Style", e); } catch (UnauthorizedAccessException e) { Log.Error("Style", e); } // after the user's own values are safe, because a style changes them too
                int[] v = new int[ids.Length]; bool change = false; for (int i = 0; i < v.Length; i++) { Color x = style ? Style.SysColor(styled[i]) : i < c.Length ? c[i] : ColorTranslator.FromWin32((int)own.GetValue("Color" + ids[i])); v[i] = ColorTranslator.ToWin32(x); change |= GetSysColor(ids[i]) != v[i]; reg.SetValue(names[i], x.R + " " + x.G + " " + x.B); }
                if (change) SetSysColors(v.Length, ids, v);
                byte[] n = Sane((byte[])((byte[])own.GetValue("Metrics", m)).Clone()); Put(n, 20, CaptionH); if (Settings.FontName.Length > 0 && Theme.HasFont(Settings.FontName)) foreach (int at in new int[] { 24, 124, 224, 316, 408 }) Face(n, at + 28, Settings.FontName); SetMetrics(n);
                if (Animation != 0) Animation = 0; // the zoom animation draws the old title bar
            }
        }
        public static void Restore()
        {
            Style.Restore(); if (!On) return;
            using (RegistryKey own = Registry.CurrentUser.OpenSubKey(Own)) using (RegistryKey reg = Registry.CurrentUser.CreateSubKey(ColorKey))
            {
                List<int> id = new List<int>(), v = new List<int>(); for (int i = 0; i < ids.Length; i++) { object o = own.GetValue("Color" + ids[i]); if (o == null) continue; Color c = ColorTranslator.FromWin32((int)o); id.Add(ids[i]); v.Add((int)o); reg.SetValue(names[i], c.R + " " + c.G + " " + c.B); }
                SetSysColors(id.Count, id.ToArray(), v.ToArray()); byte[] m = own.GetValue("Metrics") as byte[]; if (m != null && m.Length == MetricsSize) { m = Sane(m); SetMetrics(m); System.Threading.Thread.Sleep(700); int w = BitConverter.ToInt32(Metrics(), 16); if (w != BitConverter.ToInt32(m, 16)) Log.Write("Title bar button width came back as " + w); SetMetrics(m); } // Windows may still be applying the style Animation = Convert.ToInt32(own.GetValue("Animate", 1));
            }
            Registry.CurrentUser.DeleteSubKeyTree(Own);
        }
        static byte[] Metrics() { byte[] b = new byte[MetricsSize]; Put(b, 0, MetricsSize); if (!SpiBytes(0x29, MetricsSize, b, 0)) throw new IOException("Windows didn't return its window metrics."); return b; }
        /// <summary>
        /// Switching styles leaves title bar buttons 25 wide, where a new Windows account has 18. Small icons take their size from
        /// it, so the notification area and taskbar would stay too large after XPerienceME is gone.
        /// </summary>
        static byte[] Sane(byte[] b)
        {
            if (BitConverter.ToInt32(b, 16) != 25 || BitConverter.ToInt32(b, 20) != 25) return b; int v;
            using (RegistryKey k = Registry.Users.OpenSubKey(@".DEFAULT\Control Panel\Desktop\WindowMetrics")) if (k != null && int.TryParse(Convert.ToString(k.GetValue("CaptionWidth", "")), out v) && v < 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Put(b, 16, (int)Math.Round(-v * g.DpiX / 1440)); return b;
        }
        static void SetMetrics(byte[] want) { byte[] now = Metrics(); for (int i = 0; i < now.Length; i++) if (now[i] != want[i]) { SpiBytes(0x2A, MetricsSize, want, 3); return; } }
        static int Animation { get { int[] a = { 8, 0 }; Native.SpiInts(0x48, 8, a, 0); return a[1]; } set { Native.SpiInts(0x49, 8, new int[] { 8, value }, 3); } }
        static void Put(byte[] b, int at, int v) { BitConverter.GetBytes(v).CopyTo(b, at); }
        static void Face(byte[] b, int at, string f) { Array.Clear(b, at, 64); byte[] s = Encoding.Unicode.GetBytes(f.Length > 31 ? f.Substring(0, 31) : f); s.CopyTo(b, at); }
    }

    /// <summary>A window that is see-through where its controls let it be.</summary>
    internal interface IGlass { Bitmap Backdrop(); }
    /// <summary>A container that draws something, such as cards, underneath its controls.</summary>
    internal interface IUnder { void PaintUnder(Graphics g); }

    /// <summary>A soft copy of the wallpaper behind the taskbar and Start menu, and the wallpaper XPerienceME draws itself.</summary>
    internal static class Glass
    {
        static Bitmap small; static string key;
        /// <summary>The wallpaper shrunk to a few pixels; stretched back up it reads as a heavy blur.</summary>
        public static Bitmap Small()
        {
            string f = Wallpaper.Current, k = f + "|" + (f.Length > 0 && File.Exists(f) ? File.GetLastWriteTime(f).Ticks : 0) + "|" + SystemColors.Desktop.ToArgb(); if (k == key) return small;
            Bitmap s = new Bitmap(40, 30, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(s)) using (ImageAttributes a = new ImageAttributes())
            {
                g.Clear(SystemColors.Desktop); a.SetColorMatrix(Vivid()); a.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (f.Length > 0 && File.Exists(f)) try { using (Image i = Image.FromFile(f)) g.DrawImage(i, new Rectangle(0, 0, 40, 30), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a); } catch (OutOfMemoryException) { Log.Write("Wallpaper unreadable: " + f); }
            }
            if (small != null) small.Dispose(); small = s; key = k; return s;
        }
        // Blurring dulls colours, so they are strengthened again, as frosted glass does in newer versions of Windows.
        const float Boost = 1.45f;
        static ColorMatrix Vivid() { float r = (1 - Boost) * .3f, g = (1 - Boost) * .59f, b = (1 - Boost) * .11f; return new ColorMatrix(new float[][] { new float[] { r + Boost, r, r, 0, 0 }, new float[] { g, g + Boost, g, 0, 0 }, new float[] { b, b, b + Boost, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }); }
        public static int Alpha { get { return Settings.GlassStrength * 255 / 100; } }
        /// <summary>Set while drawing sample pictures, so none of them shows the real screen.</summary>
        public static bool Offline;

        [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32")] static extern int SetStretchBltMode(IntPtr dc, int m);
        [DllImport("gdi32")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int sw, int sh, uint op);
        /// <summary>What is on the screen right now, shrunk and blurred. Taken just before a menu or pop-up opens over it.</summary>
        public static Bitmap Snap()
        {
            if (!Settings.Glass) return null; if (Offline) return new Bitmap(Small()); Rectangle v = SystemInformation.VirtualScreen; Bitmap b = new Bitmap(Math.Max(8, v.Width / 8), Math.Max(8, v.Height / 8), PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b)) { IntPtr to = g.GetHdc(), from = GetDC(IntPtr.Zero); SetStretchBltMode(to, 4); StretchBlt(to, 0, 0, b.Width, b.Height, from, v.X, v.Y, v.Width, v.Height, 0x40CC0020); ReleaseDC(IntPtr.Zero, from); g.ReleaseHdc(to); }
            Soften(b, 3, 2); return b;
        }
        /// <summary>Part of the screen at any size, sharp.</summary>
        public static Bitmap Shot(Rectangle r, Size z)
        {
            Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppRgb); using (Graphics g = Graphics.FromImage(b)) { IntPtr to = g.GetHdc(), from = GetDC(IntPtr.Zero); SetStretchBltMode(to, 4); StretchBlt(to, 0, 0, z.Width, z.Height, from, r.X, r.Y, r.Width, r.Height, 0x40CC0020); ReleaseDC(IntPtr.Zero, from); g.ReleaseHdc(to); } return b;
        }
        static void Soften(Bitmap b, int r, int passes)
        {
            int w = b.Width, h = b.Height; BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb); int[] p = new int[w * h], q = new int[w * h]; Marshal.Copy(d.Scan0, p, 0, p.Length);
            for (int i = 0; i < passes; i++) { Run(p, q, w, h, r); Run(q, p, h, w, r); }
            for (int i = 0; i < p.Length; i++) { int c = p[i], R = c >> 16 & 255, G = c >> 8 & 255, B = c & 255, l = (77 * R + 151 * G + 28 * B) >> 8; p[i] = Strong(R, l) << 16 | Strong(G, l) << 8 | Strong(B, l); }
            Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d);
        }
        static int Strong(int c, int l) { return Util.Clamp(l + (int)((c - l) * Boost), 0, 255); }
        /// <summary>Averages each row with its neighbours and turns the picture on its side, so a second run does the columns.</summary>
        static void Run(int[] p, int[] q, int w, int h, int r)
        {
            int n = r * 2 + 1; for (int y = 0; y < h; y++)
            {
                int R = 0, G = 0, B = 0, at = y * w; for (int k = -r; k <= r; k++) { int c = p[at + Util.Clamp(k, 0, w - 1)]; R += c >> 16 & 255; G += c >> 8 & 255; B += c & 255; }
                for (int x = 0; x < w; x++) { q[x * h + y] = R / n << 16 | G / n << 8 | B / n; int a = p[at + Math.Min(w - 1, x + r + 1)], o = p[at + Math.Max(0, x - r)]; R += (a >> 16 & 255) - (o >> 16 & 255); G += (a >> 8 & 255) - (o >> 8 & 255); B += (a & 255) - (o & 255); }
            }
        }
        /// <summary>The blurred wallpaper as it lies under part of the screen, tinted.</summary>
        public static Bitmap Under(Rectangle part, Color tint, int strength) { return Make(Small(), Util.Primary, part, tint, strength); }
        /// <summary>Part of a picture taken by Snap, tinted.</summary>
        public static Bitmap Behind(Bitmap snap, Rectangle part, Color tint, int strength) { return Make(snap, Offline ? Util.Primary : SystemInformation.VirtualScreen, part, tint, strength); }
        static Bitmap Make(Bitmap m, Rectangle all, Rectangle part, Color tint, int strength)
        {
            if (Offline) part.Location = new Point(all.Width / 6, all.Height / 5); float kx = m.Width / (float)all.Width, ky = m.Height / (float)all.Height; Bitmap b = new Bitmap(Math.Max(1, part.Width), Math.Max(1, part.Height), PixelFormat.Format32bppPArgb);
            // Text stays readable over any background: the tint gets stronger where the picture is too dark for a light theme, or too light for a dark one.
            double t = Theme.Luma(tint), lo = 1, hi = 0, need = 0; for (int i = 0; i < 48; i++) { double l = Theme.Luma(m.GetPixel(Util.Clamp((int)((part.X - all.X + (i % 8 + .5f) * part.Width / 8) * kx), 0, m.Width - 1), Util.Clamp((int)((part.Y - all.Y + (i / 8 + .5f) * part.Height / 6) * ky), 0, m.Height - 1))); lo = Math.Min(lo, l); hi = Math.Max(hi, l); }
            if (t > .6 && lo < .66) need = (.66 - lo) / Math.Max(.05, t - lo); else if (t < .45 && hi > .36) need = (hi - .36) / Math.Max(.05, hi - t); strength = Math.Min(250, Math.Max(strength, (int)(255 * Math.Min(.96, need))));
            using (Graphics g = Graphics.FromImage(b)) using (ImageAttributes a = new ImageAttributes()) using (SolidBrush f = new SolidBrush(Color.FromArgb(strength, tint)))
            {
                a.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; Rectangle z = new Rectangle(0, 0, b.Width, b.Height);
                g.DrawImage(m, z, (part.X - all.X) * kx, (part.Y - all.Y) * ky, part.Width * kx, part.Height * ky, GraphicsUnit.Pixel, a); g.FillRectangle(f, z); g.PixelOffsetMode = PixelOffsetMode.None; g.FillRectangle(Grain(), z);
            }
            return b;
        }
        static TextureBrush grain;
        /// <summary>A faint speckle, which hides the bands a smooth blur shows on 16-bit displays.</summary>
        static Brush Grain()
        {
            if (grain != null) return grain; Bitmap b = new Bitmap(64, 64, PixelFormat.Format32bppArgb); Random n = new Random(7); for (int i = 0; i < 4096; i++) { int v = n.Next(-5, 6); b.SetPixel(i % 64, i / 64, Color.FromArgb(Math.Abs(v), v < 0 ? Color.Black : Color.White)); } return grain = new TextureBrush(b);
        }
        /// <summary>Paints what lies behind a control: its window's glass, or a plain colour, then any cards it sits on.</summary>
        public static void Fill(Control c, Graphics g, Rectangle clip, Color solid)
        {
            Form f = c as Form ?? c.FindForm(); IGlass i = f as IGlass; Bitmap b = i == null ? null : i.Backdrop(); int x = 0, y = 0; for (Control q = c; q != null && q != f; q = q.Parent) { x += q.Left; y += q.Top; }
            if (b == null) using (SolidBrush s = new SolidBrush(solid)) g.FillRectangle(s, clip); else { CompositingMode m = g.CompositingMode; g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(b, clip, new Rectangle(clip.X + x, clip.Y + y, clip.Width, clip.Height), GraphicsUnit.Pixel); g.CompositingMode = m; }
            x = y = 0; for (Control q = c; q != null && q != f; q = q.Parent) { IUnder u = q as IUnder; if (u != null) { GraphicsState st = g.Save(); g.TranslateTransform(-x, -y); u.PaintUnder(g); g.Restore(st); } x += q.Left; y += q.Top; }
        }
        public static string PaperFile { get { return Path.Combine(Settings.Dir, "wallpaper.bmp"); } }
        /// <summary>Draws a wallpaper in the theme's accent colour and uses it.</summary>
        public static void UsePaper()
        {
            using (Bitmap b = Paper(Util.Primary.Size, Theme.Accent, Settings.DarkMode)) b.Save(PaperFile, ImageFormat.Bmp);
            if (!Util.Same(Wallpaper.Current, PaperFile)) { Settings.OldWallpaper = Wallpaper.Current; Settings.OldWallpaperStyle = Wallpaper.Style; } Wallpaper.Set(PaperFile, 10); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(PaperKey)) k.SetValue("Paper", PaperLook);
        }
        const string PaperKey = @"Software\XPerienceME"; static string PaperLook { get { return "2|" + Settings.Accent + "|" + Settings.DarkMode + "|" + Util.Primary.Size; } }
        /// <summary>True when our own wallpaper is in use but was drawn for other colours. The user's own pictures are never replaced.</summary>
        public static bool PaperStale { get { if (!Util.Same(Wallpaper.Current, PaperFile)) return false; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PaperKey)) return k == null || Convert.ToString(k.GetValue("Paper", "")) != PaperLook; } }
        public static void RestorePaper() { if (Util.Same(Wallpaper.Current, PaperFile)) Wallpaper.Set(File.Exists(Settings.OldWallpaper) ? Settings.OldWallpaper : "", Settings.OldWallpaperStyle); }
        public static Bitmap Paper(Size z, Color ac, bool dark)
        {
            Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format24bppRgb); Color warm = Beside(ac, 48), cool = Beside(ac, -34), lo = dark ? Theme.Mix(ac, Color.FromArgb(8, 10, 18), .90) : Theme.Mix(ac, Color.White, .72), hi = dark ? Theme.Mix(cool, Color.FromArgb(12, 14, 26), .74) : Theme.Mix(cool, Color.White, .45);
            using (Graphics g = Graphics.FromImage(b)) using (LinearGradientBrush back = new LinearGradientBrush(new Rectangle(-1, -1, z.Width + 2, z.Height + 2), lo, hi, 65f))
            {
                g.FillRectangle(back, 0, 0, z.Width, z.Height); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; float w = z.Width, h = z.Height;
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f, y = h * (.44f + t * .10f), lift = h * (.42f - t * .52f), end = h * (.12f + t * .20f), wide = h * (.30f - t * .02f); Color c = t < .5f ? Theme.Mix(cool, ac, t * 2) : Theme.Mix(ac, warm, t * 2 - 1);
                    using (GraphicsPath p = new GraphicsPath()) using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(-2, 0, w + 4, h), Color.FromArgb(dark ? 60 : 80, c), Color.FromArgb(dark ? 165 : 190, Theme.Mix(c, Color.White, dark ? .06 : .16)), 12f))
                    {
                        p.AddBezier(-20, y + h * .30f, w * .28f, y + lift + h * .22f, w * .55f, y - lift, w + 20, end); p.AddLine(w + 20, end, w + 20, end + wide * 1.5f); p.AddBezier(w + 20, end + wide * 1.5f, w * .62f, y - lift + wide * 1.4f, w * .34f, y + lift + h * .5f, -20, y + h * .30f + wide * 1.8f); p.CloseFigure(); f.WrapMode = WrapMode.TileFlipXY; g.FillPath(f, p);
                    }
                }
            }
            return b;
        }
        /// <summary>Turns a colour round the wheel, for a second colour that belongs with the accent.</summary>
        /// <summary>A neighbouring colour that keeps clear of olive, the one hue that looks muddy once darkened.</summary>
        public static Color Beside(Color c, float deg) { float h = c.GetHue(), to = (h + deg + 360) % 360; return Turn(c, to <= 42 || to >= 100 ? deg : (deg > 0 ? 42 : 100) - h); }
        public static Color Turn(Color c, float deg)
        {
            float h = (c.GetHue() + deg + 360) % 360, s = Math.Max(.35f, c.GetSaturation()), l = c.GetBrightness(), k = s * Math.Min(l, 1 - l); int[] v = new int[3]; int[] n = { 0, 8, 4 };
            for (int i = 0; i < 3; i++) { float q = (n[i] + h / 30) % 12; v[i] = Util.Clamp((int)(255 * (l - k * Math.Max(-1, Math.Min(Math.Min(q - 3, 9 - q), 1)))), 0, 255); } return Color.FromArgb(v[0], v[1], v[2]);
        }
    }
}
