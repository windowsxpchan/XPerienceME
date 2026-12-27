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
    /// The logon and boot screens. Both are built on this PC from its own Windows files and kept beside them:
    /// logonui.exe and the kernel are copied and only the copies change. Windows is pointed at the copies by the
    /// UIHost value and by an extra boot.ini entry, and the original entry stays in the boot menu.
    /// </summary>
    internal static class Screens
    {
        const string Winlogon = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", Own = @"SOFTWARE\XPerienceME", KernelName = "xpmekrnl.exe", BootTag = "/KERNEL=" + KernelName;
        static string Sys { get { return Environment.SystemDirectory; } }
        static string LogonExe { get { return Path.Combine(Setup.Dir, "logonui.exe"); } }
        static string KernelExe { get { return Path.Combine(Sys, KernelName); } }

        /// <summary>Glass: blurred wallpaper. Side panel: sharp wallpaper, accounts on the left. Midnight and Daylight: a glow in the accent colour.</summary>
        public static readonly string[] LogonStyles = { "Glass", "Side panel", "Midnight", "Daylight" }, BootStyles = { "Logo", "Wordmark", "Horizon", "Orbit" };
        static bool Light { get { return Settings.LogonStyle == "Daylight"; } } static bool SideBySide { get { return Settings.LogonStyle == "Side panel"; } } static Color Ink { get { return Light ? Color.FromArgb(28, 36, 54) : Color.White; } }
        static string Rgb(Color c) { return "rgb(" + c.R + "," + c.G + "," + c.B + ")"; }
        delegate T Maker<T>(); static T With<T>(ref string field, string v, Maker<T> m) { string old = field; field = v; try { return m(); } finally { field = old; } }

        // ---- logon ----
        public static bool LogonOn { get { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Winlogon)) return k != null && Util.Same(Convert.ToString(k.GetValue("UIHost", "")), LogonExe); } }
        // Kept beside the settings needed to undo the change, so the screens are rebuilt only when their look is out of date.
        static string LogonLook { get { string w = Wallpaper.Current; return Settings.LogonStyle + "|" + Brand.Key + "|" + Settings.DarkMode + "|" + w + "|" + (w.Length > 0 && File.Exists(w) ? File.GetLastWriteTime(w).Ticks : 0) + "|" + Util.Primary.Size; } }
        static string BootLook { get { return "2|" + Settings.BootStyle + "|" + Brand.Key; } }
        static string Done(string n) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Own)) return k == null ? "" : Convert.ToString(k.GetValue(n, "")); }
        static bool LogonStale { get { return LogonOn && (!File.Exists(LogonExe) || Done("LogonLook") != LogonLook); } } static bool BootStale { get { return Hooked && (!File.Exists(KernelExe) || Done("BootLook") != BootLook); } }
        public static bool Stale { get { return LogonStale || BootStale; } }
        public static void Refresh() { if (LogonStale) EnableLogon(); if (BootStale) EnableBoot(); }
        /// <summary>One process at a time: the shell may be refreshing while the Control Panel changes a style.</summary>
        static void Alone(System.Windows.Forms.MethodInvoker m) { using (System.Threading.Mutex x = new System.Threading.Mutex(false, "XPerienceME.Screens")) { bool mine; try { mine = x.WaitOne(60000, false); } catch (System.Threading.AbandonedMutexException) { mine = true; } if (!mine) throw new IOException("The logon and boot screens are still being updated. Try again in a minute."); try { m(); } finally { x.ReleaseMutex(); } } }
        public static void EnableLogon() { Alone(MakeLogon); }
        public static void EnableBoot() { Alone(MakeBoot); }
        static void MakeLogon()
        {
            Setup.RequireXp(); Directory.CreateDirectory(Setup.Dir); string tmp = LogonExe + ".new"; BuildLogon(Path.Combine(Sys, "logonui.exe"), tmp, Util.Primary.Size); Replace(tmp, LogonExe);
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Winlogon, true)) using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own))
            {
                object old = k.GetValue("UIHost", "logonui.exe", RegistryValueOptions.DoNotExpandEnvironmentNames); if (!Util.Same(Convert.ToString(old), LogonExe)) own.SetValue("UIHost", old); k.SetValue("UIHost", LogonExe, RegistryValueKind.ExpandString); own.SetValue("LogonLook", LogonLook); ClearType(own, true);
            }
        }
        /// <summary>The logon and lock screens run as the system, which has a font setting of its own.</summary>
        static void ClearType(RegistryKey own, bool on)
        {
            using (RegistryKey k = Registry.Users.OpenSubKey(@".DEFAULT\Control Panel\Desktop", true))
            {
                if (k == null) return; string[] n = { "FontSmoothing", "FontSmoothingType" };
                if (on) { if (own.GetValue("OldSmoothing") == null) own.SetValue("OldSmoothing", k.GetValue(n[0], "") + "|" + k.GetValue(n[1], "")); k.SetValue(n[0], "2"); k.SetValue(n[1], 2, RegistryValueKind.DWord); return; }
                string[] old = Convert.ToString(own.GetValue("OldSmoothing", "")).Split('|'); if (old.Length != 2) return; if (old[0].Length > 0) k.SetValue(n[0], old[0]); else k.DeleteValue(n[0], false); int t; if (int.TryParse(old[1], out t)) k.SetValue(n[1], t, RegistryValueKind.DWord); else k.DeleteValue(n[1], false); own.DeleteValue("OldSmoothing", false);
            }
        }
        public static void DisableLogon()
        {
            using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own)) ClearType(own, false); if (!LogonOn) return; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Winlogon, true)) using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own)) k.SetValue("UIHost", own.GetValue("UIHost", "logonui.exe"), RegistryValueKind.ExpandString);
        }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string a, string b, int f);
        /// <summary>One step where Windows allows it, so there is never a moment without the file; the long way round while the old one is in use.</summary>
        static void Replace(string from, string to) { if (MoveFileEx(from, to, 9)) return; string old = to + ".old"; if (File.Exists(old)) File.Delete(old); if (File.Exists(to)) File.Move(to, old); File.Move(from, to); }

        delegate bool LangProc(IntPtr h, IntPtr type, IntPtr name, ushort lang, IntPtr p);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, int flags);
        [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool EnumResourceLanguages(IntPtr h, IntPtr type, IntPtr name, LangProc p, IntPtr l);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr BeginUpdateResource(string f, bool delete);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] d, int size);
        [DllImport("kernel32", SetLastError = true)] static extern bool EndUpdateResource(IntPtr h, bool discard);

        public static void BuildLogon(string src, string dst, Size screen)
        {
            Dictionary<int, byte[]> pics = new Dictionary<int, byte[]>(); Color ac = Theme.Accent;
            using (Bitmap b = Backdrop(screen)) pics[100] = Dib(b, false, PixelFormat.Format24bppRgb);
            pics[102] = Straight(30, 28, delegate(Graphics g) { Theme.Fill(g, Color.White, new Rectangle(0, 0, 30, 28), 6); });
            pics[103] = Round("forward", ac); pics[104] = Round("forward", ControlPaint.Light(ac, .4f)); pics[105] = Round("help", Soft(70)); pics[106] = Round("help", Soft(120));
            pics[107] = Round("power", Color.FromArgb(214, 66, 52)); pics[121] = Round("power", Color.FromArgb(236, 92, 78)); pics[108] = Round("eject", Soft(70)); pics[122] = Round("eject", Soft(120));
            pics[109] = Glyph("down", 17); pics[110] = Glyph("up", 17); pics[111] = Straight(17, 40, delegate(Graphics g) { Theme.Fill(g, Color.FromArgb(110, Ink), new Rectangle(6, 0, 5, 40), 2); });
            pics[112] = Tile(52, 70); pics[115] = Tile(24, 34); pics[113] = Frame(Color.FromArgb(Light ? 60 : 120, Ink)); pics[119] = Frame(Light ? ac : Color.White);
            pics[123] = Art(72, 72, delegate(Graphics g) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(Ico.Get("logo", 72), 0, 0, 72, 72); });

            File.Copy(src, dst, true); File.SetAttributes(dst, FileAttributes.Normal); IntPtr type = Marshal.StringToHGlobalUni("UIFILE");
            try
            {
                IntPtr lib = LoadLibraryEx(dst, IntPtr.Zero, 2); if (lib == IntPtr.Zero) throw new IOException("Can't read " + src); int lang = -1;
                EnumResourceLanguages(lib, type, new IntPtr(1000), delegate(IntPtr h, IntPtr t, IntPtr n, ushort l, IntPtr p) { lang = l; return false; }, IntPtr.Zero); FreeLibrary(lib);
                if (lang < 0) throw new IOException("This version of the Windows logon screen isn't supported.");
                IntPtr u = BeginUpdateResource(dst, false); if (u == IntPtr.Zero) throw new IOException("Can't change " + dst); bool ok = true; byte[] ui = Encoding.ASCII.GetBytes(Layout());
                ok &= UpdateResource(u, type, new IntPtr(1000), (ushort)lang, ui, ui.Length); foreach (KeyValuePair<int, byte[]> k in pics) ok &= UpdateResource(u, new IntPtr(2), new IntPtr(k.Key), (ushort)lang, k.Value, k.Value.Length);
                if (!EndUpdateResource(u, !ok) || !ok) throw new IOException("Windows couldn't update the copy of the logon screen.");
            }
            finally { Marshal.FreeHGlobal(type); }
        }
        static string Layout()
        {
            string s; using (StreamReader r = new StreamReader(typeof(Screens).Assembly.GetManifestResourceStream("logon.ui"))) s = r.ReadToEnd(); StringBuilder o = new StringBuilder(); s = s.Replace("{TEXT}", Rgb(Ink)).Replace("{SUB}", Rgb(Light ? Color.FromArgb(74, 86, 110) : Color.FromArgb(214, 224, 240))).Replace("{PLACE}", SideBySide ? "layoutpos=left width=420rp" : "layoutpos=client");
            foreach (string line in s.Replace("\r", "").Split('\n')) if (line.StartsWith("@accounts ")) o.Append(Accounts(line.Substring(10).Trim())); else o.Append(line).Append("\r\n"); return o.ToString();
        }
        static string Accounts(string name)
        {
            return "<style resid=" + name + @">
    element { background: argb(0,0,0,0); fontface: rcstr(2); }
    selector { padding: rect(0rp,8rp,5rp,8rp); }
    logonaccount { cursor: hand; background: argb(0,0,0,0); }
    logonaccount [logonstate=1] { cursor: arrow; }
    element [id=atom(userpane)] { padding: rect(8rp,9rp,12rp,15rp); borderthickness: rect(8,8,8,8); bordercolor: argb(0,0,0,0); fontsize: 13pt; background: rcbmp(115,7,255,0,0,1,0); }
    element [id=atom(userpane)][selected] { background: rcbmp(112,7,255,0,0,1,0); }
    element [id=atom(pictureframe)] { background: rcbmp(113,7,255,0,0,1,0); borderthickness: rect(5,5,5,5); margin: rect(0,0,10rp,0); }
    element [id=atom(pictureframe)][mousefocused] { background: rcbmp(119,7,255,0,0,1,0); }
    element [id=atom(pictureframe)][selected] { background: rcbmp(119,7,255,0,0,1,0); }
    element [id=atom(username)] { foreground: " + Rgb(Ink) + @"; contentalign: endellipsis; }
    button [class=""status""] { background: argb(0,0,0,0); foreground: " + Rgb(Light ? Color.FromArgb(74, 86, 110) : Color.FromArgb(214, 224, 240)) + @"; fontsize: 8pt; contentalign: wrapleft; }
    button [class=""status""][mousefocused] { fontstyle: underline; }
    button [class=""status""][keyfocused] { fontstyle: underline; }
</style>
".Replace("\r", "").Replace("\n", "\r\n");
        }

        static Color Soft(int a) { return Light ? Color.FromArgb(Math.Min(255, a + 90), 96, 110, 140) : Color.FromArgb(a, 255, 255, 255); }
        static Bitmap Backdrop(Size z)
        {
            Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format24bppRgb); Rectangle all = new Rectangle(Point.Empty, z); Color ac = Theme.Accent;
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; string f = Wallpaper.Current; bool have = f.Length > 0 && File.Exists(f);
                if (Settings.LogonStyle == "Midnight" || Light)
                {
                    Color far = Light ? Theme.Mix(ac, Color.White, .93) : Color.FromArgb(9, 11, 17); g.Clear(far); Glow(g, new RectangleF(-z.Width * .3f, -z.Height * .5f, z.Width, z.Height * 1.2f), Theme.Mix(ac, far, Light ? .45 : .5)); Glow(g, new RectangleF(z.Width * .45f, z.Height * .35f, z.Width * .9f, z.Height * 1.1f), Theme.Mix(XPerienceME.Glass.Beside(ac, 48), far, Light ? .5 : .62)); return b;
                }
                if (SideBySide)
                {
                    bool done = false; if (have) try { using (Image i = Image.FromFile(f)) { double k = Math.Max(z.Width / (double)i.Width, z.Height / (double)i.Height); int w = (int)Math.Ceiling(i.Width * k), h = (int)Math.Ceiling(i.Height * k); g.DrawImage(i, (z.Width - w) / 2, (z.Height - h) / 2, w, h); done = true; } } catch (OutOfMemoryException) { } if (!done) g.DrawImage(XPerienceME.Glass.Small(), all);
                    int pw = Math.Min(420, z.Width); Rectangle side = new Rectangle(0, 0, pw, z.Height); using (Bitmap s = XPerienceME.Glass.Under(new Rectangle(Util.Primary.Location, new Size(Util.Primary.Width * pw / z.Width, Util.Primary.Height)), Color.FromArgb(10, 16, 30), 176)) g.DrawImage(s, side); using (LinearGradientBrush lo = new LinearGradientBrush(new Rectangle(0, z.Height - 111, z.Width, 111), Color.FromArgb(0, 8, 14, 28), Color.FromArgb(170, 8, 14, 28), 90f)) g.FillRectangle(lo, new Rectangle(pw, z.Height - 110, z.Width - pw, 110)); return b;
                }
                using (ImageAttributes a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); if (have) g.DrawImage(XPerienceME.Glass.Small(), all, 0, 0, 40, 30, GraphicsUnit.Pixel, a); else using (LinearGradientBrush br = new LinearGradientBrush(all, Theme.Mix(ac, Color.White, .1), Theme.Mix(ac, Color.Black, .6), 60f)) g.FillRectangle(br, all); }
                using (LinearGradientBrush br = new LinearGradientBrush(all, Color.FromArgb(110, 8, 18, 40), Color.FromArgb(175, 8, 18, 40), 90f)) g.FillRectangle(br, all);
            }
            return b;
        }
        static void Glow(Graphics g, RectangleF r, Color c)
        {
            using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(r); using (PathGradientBrush b = new PathGradientBrush(p)) { b.CenterColor = c; b.SurroundColors = new Color[] { Color.FromArgb(0, c) }; b.SetSigmaBellShape(1f); g.FillPath(b, p); } }
        }
        /// <summary>A small picture of a style for Control Panel, drawn from the same backdrop.</summary>
        public static Bitmap LogonPreview(string style)
        {
            return With<Bitmap>(ref Settings.LogonStyle, style, delegate
            {
                Bitmap o = new Bitmap(320, 200); using (Bitmap b = Backdrop(new Size(1024, 640))) using (Graphics g = Graphics.FromImage(o))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, 320, 200); g.SmoothingMode = SmoothingMode.AntiAlias; int cx = SideBySide ? 65 : 160; g.DrawImage(Ico.Get("logo", 48), cx - 15, 18, 30, 30);
                    for (int i = 0; i < 2; i++) { Theme.Fill(g, Color.FromArgb(i == 0 ? 60 : 30, Ink), new Rectangle(cx - 52, 64 + i * 42, 104, 36), 6); Theme.Fill(g, i == 0 ? Theme.Accent : Theme.Mix(Theme.Accent, Color.Gray, .6), new Rectangle(cx - 46, 70 + i * 42, 24, 24), 4); Theme.Fill(g, Ink, new Rectangle(cx - 14, 72 + i * 42, 46, 5), 2); } Theme.Fill(g, Color.FromArgb(214, 66, 52), new Rectangle(12, 178, 12, 12), 6);
                }
                return o;
            });
        }
        delegate void Painter(Graphics g);
        static byte[] Straight(int w, int h, Painter p) { using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; p(g); } return Dib(b, true, PixelFormat.Format32bppArgb); } } // stretched pictures: the logon screen multiplies in the alpha itself
        static byte[] Art(int w, int h, Painter p) { using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; p(g); } return Dib(b, true, PixelFormat.Format32bppPArgb); } }
        static byte[] Round(string glyph, Color c) { return Art(28, 28, delegate(Graphics g) { using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, 1, 1, 25.5f, 25.5f); if (glyph != "help") Ico.DrawGlyph(g, glyph, new Rectangle(0, 0, 28, 28), 16, Color.White); else using (Font f = new Font("Tahoma", 15, FontStyle.Bold, GraphicsUnit.Pixel)) using (StringFormat s = new StringFormat()) { s.Alignment = s.LineAlignment = StringAlignment.Center; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.DrawString("?", f, Brushes.White, new RectangleF(0, 0, 27.5f, 28), s); } }); }
        static byte[] Glyph(string glyph, int n) { return Art(n, n, delegate(Graphics g) { Ico.DrawGlyph(g, glyph, new Rectangle(0, 0, n, n), 12, Ink); }); }
        static byte[] Tile(int fill, int line) { return Straight(40, 40, delegate(Graphics g) { using (GraphicsPath p = Theme.Round(new RectangleF(.5f, .5f, 38, 38), 7)) using (SolidBrush b = new SolidBrush(Light ? Color.FromArgb(Math.Min(255, 90 + fill * 2), 255, 255, 255) : Color.FromArgb(fill, 255, 255, 255))) using (Pen n = new Pen(Color.FromArgb(line, Light ? Theme.Accent : Color.White))) { g.FillPath(b, p); g.DrawPath(n, p); } }); }
        static byte[] Frame(Color c) { return Straight(58, 58, delegate(Graphics g) { using (GraphicsPath p = Theme.Round(new RectangleF(2, 2, 54, 54), 5)) using (Pen n = new Pen(c, 2)) g.DrawPath(n, p); }); }
        /// <summary>A bottom-up DIB without the file header, the form bitmap resources use.</summary>
        internal static byte[] Dib(Bitmap b, bool alpha, PixelFormat kind)
        {
            int bpp = alpha ? 32 : 24, stride = (b.Width * bpp + 31) / 32 * 4; byte[] o = new byte[40 + stride * b.Height]; Put(o, 0, 40); Put(o, 4, b.Width); Put(o, 8, b.Height); o[12] = 1; o[14] = (byte)bpp; Put(o, 20, stride * b.Height);
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, kind);
            for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), o, 40 + (b.Height - 1 - y) * stride, b.Width * bpp / 8); b.UnlockBits(d); return o;
        }
        static void Put(byte[] b, int at, int v) { BitConverter.GetBytes(v).CopyTo(b, at); }

        // ---- boot ----
        static string BootIni { get { return Path.Combine(Path.GetPathRoot(Sys), "boot.ini"); } } // assumes the boot drive is the Windows drive; EnableBoot refuses if boot.ini is not there
        public static bool BootOn { get { return File.Exists(KernelExe) && Hooked; } }
        static bool Hooked { get { try { return File.Exists(BootIni) && File.ReadAllText(BootIni, Encoding.Default).IndexOf(BootTag, StringComparison.OrdinalIgnoreCase) >= 0; } catch (UnauthorizedAccessException) { return false; } } }
        static void MakeBoot()
        {
            Setup.RequireXp(); bool pae; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management")) pae = k != null && Convert.ToInt32(k.GetValue("PhysicalAddressExtension", 0)) == 1;
            if (!File.Exists(BootIni)) throw new IOException("boot.ini wasn't found, so the boot screen can't be changed."); string now = File.ReadAllText(BootIni, Encoding.Default), ini = Unhook(now), hooked = Hook(ini); // checks boot.ini before anything is written
            string tmp = KernelExe + ".new"; BuildKernel(Path.Combine(Sys, pae ? "ntkrnlpa.exe" : "ntoskrnl.exe"), tmp); Replace(tmp, KernelExe);
            using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own)) { if (now.IndexOf(BootTag, StringComparison.OrdinalIgnoreCase) < 0) own.SetValue("BootIni", ini); own.SetValue("BootLook", BootLook); } if (hooked != now) WriteIni(hooked); // a second change must not replace the saved original
        }
        public static void DisableBoot()
        {
            if (!File.Exists(BootIni)) return; string now = File.ReadAllText(BootIni, Encoding.Default); if (now.IndexOf(BootTag, StringComparison.OrdinalIgnoreCase) < 0) return; string clean = Unhook(now);
            using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own)) { string t = Timeout(Convert.ToString(own.GetValue("BootIni", ""))); if (t != null) clean = SetTimeout(clean, t); } WriteIni(clean);
        }
        static void WriteIni(string s)
        {
            FileAttributes a = File.GetAttributes(BootIni); string tmp = BootIni + ".new"; File.WriteAllText(tmp, s, Encoding.Default); if (File.ReadAllText(tmp, Encoding.Default) != s) throw new IOException("boot.ini couldn't be written.");
            File.SetAttributes(BootIni, FileAttributes.Normal); try { File.Copy(tmp, BootIni, true); } finally { File.SetAttributes(BootIni, a); File.Delete(tmp); }
        }
        static string[] Lines(string s) { return s.Replace("\r", "").TrimEnd('\n').Split('\n'); }
        static string Join(List<string> l) { return string.Join("\r\n", l.ToArray()) + "\r\n"; }
        static string Unhook(string s) { List<string> l = new List<string>(); foreach (string x in Lines(s)) if (x.IndexOf(BootTag, StringComparison.OrdinalIgnoreCase) < 0) l.Add(x); return Join(l); }
        static string Timeout(string s) { foreach (string x in Lines(s)) if (x.Trim().StartsWith("timeout", StringComparison.OrdinalIgnoreCase) && x.IndexOf('=') > 0) return x.Substring(x.IndexOf('=') + 1).Trim(); return null; }
        static string SetTimeout(string s, string v) { List<string> l = new List<string>(); foreach (string x in Lines(s)) l.Add(x.Trim().StartsWith("timeout", StringComparison.OrdinalIgnoreCase) ? "timeout=" + v : x); return Join(l); }
        /// <summary>Copies the default entry in front of itself. Both share a path, and Windows starts the first match.</summary>
        internal static string Hook(string s)
        {
            string def = null; bool os = false; List<string> l = new List<string>(); foreach (string x in Lines(s)) if (x.Trim().StartsWith("default", StringComparison.OrdinalIgnoreCase) && x.IndexOf('=') > 0) def = x.Substring(x.IndexOf('=') + 1).Trim();
            bool done = false; foreach (string x in Lines(s))
            {
                string t = x.Trim(); if (t.StartsWith("[")) os = Util.Same(t, "[operating systems]");
                if (os && !done && def != null && t.StartsWith(def + "=", StringComparison.OrdinalIgnoreCase))
                {
                    if (t.IndexOf("/KERNEL=", StringComparison.OrdinalIgnoreCase) >= 0) throw new IOException("The default boot entry already uses a custom kernel, so it was left alone.");
                    int q = t.IndexOf('"'), e = q < 0 ? -1 : t.IndexOf('"', q + 1); if (e < 0) break; l.Add(t.Substring(0, e) + " (XPerienceME)" + t.Substring(e) + " " + BootTag); done = true;
                }
                l.Add(x);
            }
            if (!done) throw new IOException("The default entry in boot.ini wasn't recognised, so it was left alone."); return SetTimeout(Join(l), "3");
        }

        /// <summary>
        /// Swaps the boot picture and progress blocks inside a copy of the kernel. The new data must fit the space
        /// of the old, so nothing in the file moves; only the checksum, which the boot loader verifies, is updated.
        /// </summary>
        public static void BuildKernel(string src, string dst)
        {
            byte[] f = File.ReadAllBytes(src); int pe = BitConverter.ToInt32(f, 0x3C), opt = pe + 24, sects = BitConverter.ToUInt16(f, pe + 6), sect = opt + BitConverter.ToUInt16(f, pe + 20);
            if (BitConverter.ToInt32(f, pe) != 0x4550 || BitConverter.ToUInt16(f, opt) != 0x10B) throw new IOException("Unsupported kernel file."); int rva = BitConverter.ToInt32(f, opt + 96 + 16), res = Raw(f, sect, sects, rva);
            int[] pic = Find(f, res, sect, sects, 1), five = Find(f, res, sect, sects, 5), bar = Find(f, res, sect, sects, 8);
            if (Bad(f, pic, 640, 480) || Bad(f, bar, 22, 9) || five == null || five[1] < 104) throw new IOException("This version of Windows has a different boot screen, so it was left alone.");
            Color[] pal = new Color[16]; for (int i = 0; i < 15; i++) { int p = five[0] + 40 + (i + 1) * 4; pal[i] = Color.FromArgb(f[p + 2], f[p + 1], f[p]); } pal[15] = Color.White; // the kernel fades this palette in; bitmap 5 carries the same one shifted by one
            int at = Table(f, five[0] + 44, res); if (at > 0) { pal = Brand.BootPalette(); for (int i = 0; i < 16; i++) { f[at + i * 4] = pal[i].B; f[at + i * 4 + 1] = pal[i].G; f[at + i * 4 + 2] = pal[i].R; } } // otherwise the nearest of the original colours are used
            using (Bitmap b = BootPicture()) Store(f, pic, b, pal, at == 0); using (Bitmap b = BootBlocks()) Store(f, bar, b, pal, false);
            Put(f, opt + 64, 0); long sum = 0; for (int i = 0; i < f.Length; i += 2) { sum += i + 1 < f.Length ? BitConverter.ToUInt16(f, i) : f[i]; sum = (sum & 0xFFFF) + (sum >> 16); } sum = (sum & 0xFFFF) + (sum >> 16); Put(f, opt + 64, (int)(sum + f.Length)); File.WriteAllBytes(dst, f);
        }
        /// <summary>Finds the palette the kernel shows, by its colours. It lies before the resources; zero unless there is exactly one.</summary>
        static int Table(byte[] f, int like, int end)
        {
            int hit = 0; for (int i = 0; i + 64 <= end; i += 4) { int k = 0; while (k < 60 && f[i + k] == f[like + k]) k++; if (k < 60) continue; if (hit > 0) return 0; hit = i; } return hit;
        }
        static bool Bad(byte[] f, int[] r, int w, int h) { return r == null || r[1] < 104 || BitConverter.ToInt32(f, r[0]) != 40 || BitConverter.ToInt32(f, r[0] + 4) != w || BitConverter.ToInt32(f, r[0] + 8) != h || BitConverter.ToUInt16(f, r[0] + 14) != 4 || BitConverter.ToInt32(f, r[0] + 16) != 2; }
        static int Raw(byte[] f, int sect, int n, int rva) { for (int i = 0; i < n; i++) { int s = sect + i * 40, va = BitConverter.ToInt32(f, s + 12); if (rva >= va && rva < va + Math.Max(BitConverter.ToInt32(f, s + 8), BitConverter.ToInt32(f, s + 16))) return rva - va + BitConverter.ToInt32(f, s + 20); } throw new IOException("Unsupported kernel file."); }
        static int Sub(byte[] f, int dir, int id) { int named = BitConverter.ToUInt16(f, dir + 12), ids = BitConverter.ToUInt16(f, dir + 14); for (int i = named; i < named + ids; i++) if (id < 0 || BitConverter.ToInt32(f, dir + 16 + i * 8) == id) return BitConverter.ToInt32(f, dir + 20 + i * 8) & 0x7FFFFFFF; return -1; }
        static int[] Find(byte[] f, int res, int sect, int n, int id)
        {
            int t = Sub(f, res, 2); if (t < 0) return null; int m = Sub(f, res + t, id); if (m < 0) return null; int l = Sub(f, res + m, -1); if (l < 0) return null; return new int[] { Raw(f, sect, n, BitConverter.ToInt32(f, res + l)), BitConverter.ToInt32(f, res + l + 4) };
        }
        static void Store(byte[] f, int[] r, Bitmap b, Color[] pal, bool dither)
        {
            byte[] d = Rle4(b, pal, dither); if (d.Length > r[1] - 104 && dither) d = Rle4(b, pal, false); if (d.Length > r[1] - 104) throw new IOException("The boot picture is too detailed to fit.");
            Array.Clear(f, r[0] + 104, r[1] - 104); d.CopyTo(f, r[0] + 104); Put(f, r[0] + 20, d.Length); // the resource's own palette stays black, as Windows expects
        }
        static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        static int Near(Color[] pal, int r, int g, int b) { int best = 0, d = int.MaxValue; for (int i = 0; i < 16; i++) { int x = pal[i].R - r, y = pal[i].G - g, z = pal[i].B - b, e = x * x * 3 + y * y * 4 + z * z * 2; if (e < d) { d = e; best = i; } } return best; }
        internal static byte[] Rle4(Bitmap b, Color[] pal, bool dither)
        {
            List<byte> o = new List<byte>(); int w = b.Width; int[] row = new int[w];
            for (int y = b.Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < w; x++) { Color c = b.GetPixel(x, y); int n = dither && c.R + c.G + c.B > 60 && c.GetSaturation() > .25f ? (Bayer[(y & 3) * 4 + (x & 3)] - 8) * 4 : 0; row[x] = Near(pal, c.R + n, c.G + n, c.B + n); }
                for (int x = 0; x < w; )
                {
                    int p = row[x], q = x + 1 < w ? row[x + 1] : p, n = 1; while (x + n < w && n < 254 && row[x + n] == (n % 2 == 0 ? p : q)) n++; o.Add((byte)n); o.Add((byte)(p << 4 | q)); x += n;
                }
                o.Add(0); o.Add((byte)(y == 0 ? 1 : 0));
            }
            return o.ToArray();
        }
        // The kernel paints its moving blocks over x 254 to 381, y 353 to 363, so every style leaves that strip free. Flat shapes keep the picture small enough to fit.
        internal static Bitmap BootPicture()
        {
            Bitmap b = new Bitmap(640, 480, PixelFormat.Format24bppRgb); string style = Settings.BootStyle;
            using (Graphics g = Graphics.FromImage(b)) using (Font big = new Font("Tahoma", style == "Wordmark" ? 46 : 30, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat()) using (SolidBrush blue = new SolidBrush(Brand.Glow))
            {
                g.Clear(Color.Black); g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; f.Alignment = StringAlignment.Center;
                if (style == "Wordmark") { g.DrawString("XPerienceME", big, Brushes.White, new RectangleF(70, 196, 500, 60), f); g.FillRectangle(blue, 300, 266, 40, 3); return b; }
                if (style == "Orbit")
                {
                    g.SmoothingMode = SmoothingMode.None; int[] d = { 236, 190 }; for (int i = 0; i < 2; i++) using (Pen p = new Pen(i == 0 ? Theme.Mix(Color.Black, Brand.Glow, .6) : Brand.Glow, 2)) g.DrawArc(p, 318 - d[i] / 2, 178 - d[i] / 2, d[i], d[i], i * 150 - 60, 250); g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(blue, 415, 100, 14, 14); g.FillEllipse(Brushes.White, 222, 194, 10, 10); g.DrawImage(Ico.Get("logo", 128), 270, 130, 96, 96); return b;
                }
                if (style == "Horizon")
                {
                    g.SmoothingMode = SmoothingMode.None; Color[] c = { Theme.Mix(Color.Black, Brand.Glow, .6), Brand.Glow }; for (int i = 0; i < 2; i++) using (SolidBrush s = new SolidBrush(c[i])) g.FillEllipse(s, -260 + i * 30, 392 + i * 26, 1160 - i * 60, 460); g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawString("XPerienceME", big, Brushes.White, new RectangleF(120, 226, 400, 44), f); g.DrawImage(Ico.Get("logo", 128), 282, 136, 76, 76); return b;
                }
                g.DrawImage(Ico.Get("logo", 128), 268, 126, 104, 104); g.DrawString("XPerienceME", big, Brushes.White, new RectangleF(120, 252, 400, 44), f);
                using (GraphicsPath p = Theme.Round(new RectangleF(254, 353, 127, 10), 5)) using (Pen n = new Pen(Color.FromArgb(70, 70, 70))) g.DrawPath(n, p);
            }
            return b;
        }
        internal static Bitmap BootBlocks()
        {
            string style = Settings.BootStyle; Bitmap b = new Bitmap(22, 9, PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(b)) using (SolidBrush s = new SolidBrush(style == "Wordmark" ? Color.White : Brand.Glow))
            {
                g.Clear(Color.Black); if (style == "Wordmark") { g.FillRectangle(s, 0, 4, 22, 2); return b; } if (style == "Orbit") { for (int i = 0; i < 3; i++) g.FillRectangle(s, 1 + i * 8, 3, 4, 4); return b; }
                g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Theme.Round(new RectangleF(0, 2, 21, 5), 2.5f)) g.FillPath(s, p);
            }
            return b;
        }
        public static Bitmap BootPreview(string style)
        {
            return With<Bitmap>(ref Settings.BootStyle, style, delegate { Bitmap o = new Bitmap(320, 200); using (Bitmap b = BootPicture()) using (Bitmap k = BootBlocks()) using (Graphics g = Graphics.FromImage(o)) { using (Graphics h = Graphics.FromImage(b)) h.DrawImage(k, 296, 354, 22, 9); g.Clear(Color.Black); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new Rectangle(0, 0, 320, 200), 0, 40, 640, 400, GraphicsUnit.Pixel); } return o; });
        }

        // ---- both ----
        public static bool Offered { get { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Own)) return k != null; } }
        public static void Remove() { DisableLogon(); DisableBoot(); }
        public static readonly string[] Files = { "logonui.exe", "logonui.exe.old" };
        public static string[] KernelFiles { get { return new string[] { KernelExe, KernelExe + ".old" }; } }
        public static void Forget() { if (Offered) Registry.LocalMachine.DeleteSubKeyTree(Own); }
        /// <summary>Development check: builds both files from copies in one folder into another.</summary>
        public static int Build(string from, string to)
        {
            Directory.CreateDirectory(to); foreach (string t in LogonStyles) { Settings.LogonStyle = t; if (File.Exists(Path.Combine(from, "logonui.exe"))) BuildLogon(Path.Combine(from, "logonui.exe"), Path.Combine(to, "logonui-" + t + ".exe"), new Size(1024, 768)); using (Bitmap b = LogonPreview(t)) b.Save(Path.Combine(to, "logon-" + t + ".png")); }
            foreach (string t in BootStyles) { Settings.BootStyle = t; using (Bitmap b = BootPicture()) b.Save(Path.Combine(to, "boot-" + t + ".png")); foreach (string k in new string[] { "ntoskrnl.exe", "ntkrnlpa.exe", "ntkrnlmp.exe" }) if (File.Exists(Path.Combine(from, k))) BuildKernel(Path.Combine(from, k), Path.Combine(to, t + "-" + k)); } return 0;
        }
    }
}
