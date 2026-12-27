using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>
    /// A visual style, so that buttons, scroll bars, tabs and menus in every program match the theme. It is made on this PC
    /// from its own Luna style: a copy whose pictures are redrawn or recoloured and whose colour lists are rewritten.
    /// Windows only loads it once SysFiles has made it accept styles Microsoft hasn't signed.
    /// </summary>
    internal static class Style
    {
        const string Own = @"Software\XPerienceME\Style", Manager = @"Software\Microsoft\Windows\CurrentVersion\ThemeManager"; const int Version = 6;
        delegate bool NameProc(IntPtr h, IntPtr type, IntPtr name, IntPtr p); delegate bool LangProc(IntPtr h, IntPtr type, IntPtr name, ushort lang, IntPtr p);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, int flags);
        [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool EnumResourceNames(IntPtr h, IntPtr type, NameProc p, IntPtr l);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool EnumResourceLanguages(IntPtr h, IntPtr type, string name, LangProc p, IntPtr l);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindResourceEx(IntPtr h, IntPtr type, string name, ushort lang);
        [DllImport("kernel32")] static extern IntPtr LoadResource(IntPtr h, IntPtr r);
        [DllImport("kernel32")] static extern IntPtr LockResource(IntPtr r);
        [DllImport("kernel32")] static extern int SizeofResource(IntPtr h, IntPtr r);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr BeginUpdateResource(string f, bool delete);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, string name, ushort lang, byte[] d, int size);
        [DllImport("kernel32", SetLastError = true)] static extern bool EndUpdateResource(IntPtr h, bool discard);
        [DllImport("uxtheme", EntryPoint = "#65", CharSet = CharSet.Unicode)] static extern int SetSystemVisualStyle(string file, string color, string size, int f);

        static string Luna { get { return Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), @"Resources\Themes\Luna\Luna.msstyles"); } }
        static string Dir { get { return Path.Combine(Settings.Dir, "Style"); } }
        public static bool Wanted { get { return Settings.MatchWindows && Settings.WindowsStyle && Setup.IsShell && SysFiles.Patched; } }
        public static bool On { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Own)) return k != null; } }
        public static bool Dark { get { return Settings.DarkMode && Settings.DarkPrograms; } }

        // ---- colours ----
        public static Color Face, Window, Text, Dim, Line, Accent, Title, Idle, TitleText, Track, Raised;
        public static void Colours()
        {
            Color a = Theme.Accent; bool d = Dark; Accent = d ? (Theme.Luma(a) < .4 ? Theme.Mix(a, Color.White, .25) : a) : Theme.Luma(a) > .55 ? Theme.Mix(a, Color.Black, .25) : a;
            Face = Theme.Mix(d ? Color.FromArgb(38, 41, 48) : Color.FromArgb(243, 244, 247), a, .02); Window = d ? Color.FromArgb(28, 30, 36) : Color.White; Text = d ? Color.FromArgb(238, 240, 245) : Color.FromArgb(24, 32, 50);
            Dim = Theme.Mix(Text, Face, .55); Line = d ? Color.FromArgb(78, 84, 96) : Color.FromArgb(186, 194, 208); Track = Theme.Mix(Face, d ? Color.Black : Color.White, d ? .14 : .3); Raised = d ? Color.FromArgb(56, 61, 71) : Color.FromArgb(253, 253, 255);
            Title = Theme.TitleBack(true); Idle = Theme.TitleBack(false); if (Settings.DarkMode != d) { Title = Theme.Mix(Face, a, .07); Idle = Face; } TitleText = Theme.On(Title);
        }
        static Color Map(Color c)
        {
            double l = Theme.Luma(c), s = (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) / 255.0; float h = c.GetHue();
            if (s < .16 || h > 25 && h < 75 && s < .32) return Theme.Mix(Text, Window, l);
            if (l > .5) return Theme.Mix(Accent, Window, Math.Min(1, (l - .5) * 2)); return Theme.Mix(Dark ? Theme.Mix(Accent, Color.White, .45) : Theme.Mix(Accent, Color.Black, .5), Accent, l * 2);
        }
        static bool Key(Color c) { return c.R == 255 && c.G == 0 && (c.B == 255 || c.B == 0); } // the two "see-through" colours Luna uses

        // ---- applying ----
        static string Stamp { get { Colours(); return Version + "|" + Face.ToArgb() + "|" + Window.ToArgb() + "|" + Accent.ToArgb() + "|" + Title.ToArgb() + "|" + Settings.CornerRadius; } }
        /// <summary>Turns the style on, off or renews it, whichever the settings call for. Returns true if it is on.</summary>
        public static bool Sync()
        {
            if (!Wanted) { Restore(); return false; }
            string want = Stamp, now = null, file = null; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Own)) if (k != null) { now = Convert.ToString(k.GetValue("Stamp", "")); file = Convert.ToString(k.GetValue("File", "")); }
            if (now == want && File.Exists(file) && Util.Same(Active("DllName"), file) && Active("ThemeActive") == "1") return true;
            if (!File.Exists(Luna)) { Log.Write("No Luna style to build from"); return false; } Directory.CreateDirectory(Dir);
            string next = Path.Combine(Dir, Util.Same(Path.GetFileName(file ?? ""), "XPerienceME.msstyles") ? "XPerienceME2.msstyles" : "XPerienceME.msstyles"); // the one in use may be locked
            DateTime t = DateTime.Now; Build(Luna, next);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Own)) { if (now == null) foreach (string n in new string[] { "ThemeActive", "DllName", "ColorName", "SizeName" }) k.SetValue("Was" + n, Active(n)); k.SetValue("File", next); k.SetValue("Stamp", want); }
            int hr = SetSystemVisualStyle(next, "NormalColor", "NormalSize", 0); Log.Write("Style built and applied in " + (int)(DateTime.Now - t).TotalMilliseconds + " ms, hr=0x" + hr.ToString("X")); if (hr < 0) { Restore(); return false; } Web(Dark); return true;
        }
        /// <summary>Web pages often set only a text or only a background colour, so Internet Explorer keeps white pages while the style is dark.</summary>
        static void Web(bool dark)
        {
            const string ie = @"Software\Microsoft\Internet Explorer\"; string[] at = { ie + "Main", ie + "Settings", ie + "Settings" }, name = { "Use_DlgBox_Colors", "Background Color", "Text Color" }, want = { "no", "255,255,255", "0,0,0" };
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(Own))
            {
                bool set = own.GetValue("Web") != null; if (set == dark) return;
                for (int i = 0; i < 3; i++) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(at[i]))
                {
                    if (dark) { object was = k.GetValue(name[i]); if (was != null) own.SetValue("Web" + i, was); k.SetValue(name[i], want[i]); }
                    else { object was = own.GetValue("Web" + i); if (was == null) k.DeleteValue(name[i], false); else k.SetValue(name[i], was); own.DeleteValue("Web" + i, false); }
                }
                if (dark) own.SetValue("Web", 1); else own.DeleteValue("Web");
            }
        }
        static string Active(string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Manager)) return k == null ? "" : Convert.ToString(k.GetValue(n, "")); }
        public static void Restore()
        {
            string on, f, c, z; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Own)) { if (k == null) return; on = Convert.ToString(k.GetValue("WasThemeActive", "1")); f = Convert.ToString(k.GetValue("WasDllName", "")); c = Convert.ToString(k.GetValue("WasColorName", "NormalColor")); z = Convert.ToString(k.GetValue("WasSizeName", "NormalSize")); }
            Web(false); int hr = on == "1" && File.Exists(f) ? SetSystemVisualStyle(f, c, z, 0) : SetSystemVisualStyle(null, null, null, 0); Log.Write("Style restored, hr=0x" + hr.ToString("X")); Registry.CurrentUser.DeleteSubKeyTree(Own);
            foreach (string n in new string[] { "XPerienceME.msstyles", "XPerienceME2.msstyles" }) try { File.Delete(Path.Combine(Dir, n)); } catch (IOException) { } catch (UnauthorizedAccessException) { } // still open somewhere; replaced next time
        }

        // ---- building ----
        class Res { public IntPtr Type; public string Name; public ushort Lang; public byte[] Data; }
        static void Build(string src, string dst)
        {
            Colours(); List<Res> all = new List<Res>(); IntPtr text = Marshal.StringToHGlobalUni("TEXTFILE"), pic = new IntPtr(2);
            try
            {
                File.Copy(src, dst, true); File.SetAttributes(dst, FileAttributes.Normal); IntPtr lib = LoadLibraryEx(dst, IntPtr.Zero, 2); if (lib == IntPtr.Zero) throw new IOException("Can't read " + src);
                try
                {
                    foreach (IntPtr type in new IntPtr[] { pic, text })
                    {
                        List<string> names = new List<string>(); EnumResourceNames(lib, type, delegate(IntPtr h, IntPtr t, IntPtr n, IntPtr p) { if ((n.ToInt64() >> 16) != 0) names.Add(Marshal.PtrToStringUni(n)); return true; }, IntPtr.Zero);
                        foreach (string n in names)
                        {
                            if (type == pic ? !n.StartsWith("BLUE_") : !n.EndsWith("BLUE_INI") && n != "THEMES_INI") continue; int lang = -1; EnumResourceLanguages(lib, type, n, delegate(IntPtr h, IntPtr t, IntPtr nn, ushort l, IntPtr p) { lang = l; return false; }, IntPtr.Zero); if (lang < 0) continue;
                            IntPtr r = FindResourceEx(lib, type, n, (ushort)lang); if (r == IntPtr.Zero) continue; byte[] b = new byte[SizeofResource(lib, r)]; Marshal.Copy(LockResource(LoadResource(lib, r)), b, 0, b.Length);
                            Res x = new Res(); x.Type = type; x.Name = n; x.Lang = (ushort)lang; x.Data = type == pic ? Picture(n.Substring(5).Replace("_BMP", ""), b) : Encoding.Unicode.GetBytes(n == "THEMES_INI" ? About(Encoding.Unicode.GetString(b)) : Colour(Encoding.Unicode.GetString(b))); all.Add(x);
                        }
                    }
                }
                finally { FreeLibrary(lib); }
                if (all.Count < 100) throw new IOException("The Luna style on this PC isn't the one XPerienceME knows, so it was left alone.");
                IntPtr u = BeginUpdateResource(dst, false); if (u == IntPtr.Zero) throw new IOException("Can't change " + dst); bool ok = true; foreach (Res x in all) ok &= UpdateResource(u, x.Type, x.Name, x.Lang, x.Data, x.Data.Length);
                if (!EndUpdateResource(u, !ok) || !ok) throw new IOException("Windows couldn't write the style.");
            }
            finally { Marshal.FreeHGlobal(text); }
        }
        static string About(string s) { return new Regex(@"(?m)^(DisplayName|ToolTip|ThemeName)([ \t]*=[ \t]*)[^\r\n]*").Replace(s, "$1$2XPerienceME", 3); }
        static string Say(Color c) { return c.R + " " + c.G + " " + c.B; }
        static readonly Regex triple = new Regex(@"\b(\d{1,3}) +(\d{1,3}) +(\d{1,3})\b(?! *,)");
        /// <summary>The colours Windows gives to programs that draw things themselves, by the names a style uses.</summary>
        static Dictionary<string, Color> Palette()
        {
            Dictionary<string, Color> d = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase); d["Window"] = Window; d["WindowText"] = Text; d["WindowFrame"] = Line; d["MenuBar"] = Face; d["Menu"] = Dark ? Theme.Mix(Face, Window, .5) : Color.White; d["MenuText"] = Text; d["Btnface"] = Face; d["BtnText"] = Text; d["Highlight"] = Accent; d["HighlightText"] = Theme.On(Accent); d["MenuHilight"] = Accent; d["HotTracking"] = Accent;
            d["ActiveCaption"] = d["GradientActiveCaption"] = d["ActiveBorder"] = Title; d["InactiveCaption"] = d["GradientInactiveCaption"] = d["InactiveBorder"] = Idle; d["CaptionText"] = TitleText; d["InactiveCaptionText"] = Dim; d["BtnShadow"] = Dark ? Color.FromArgb(112, 118, 132) : Theme.Mix(Face, Color.Black, .35); /* XP writes the menus of inactive windows in this */ d["GrayText"] = Dim; d["BtnHighlight"] = Dark ? Color.FromArgb(54, 58, 67) : Color.White; d["DkShadow3d"] = Dark ? Color.FromArgb(16, 17, 21) : Theme.Mix(Face, Color.Black, .55); d["Light3d"] = Dark ? Color.FromArgb(50, 54, 63) : Theme.Mix(Face, Color.Black, .07);
            d["InfoBk"] = Raised; d["InfoText"] = Text; d["Scrollbar"] = Track; d["AppWorkspace"] = Dark ? Color.FromArgb(22, 24, 28) : Theme.Mix(Face, Color.Black, .18); return d;
        }
        public static Color SysColor(string name) { return Palette()[name]; }
        static string Colour(string s)
        {
            StringBuilder o = new StringBuilder(); string sect = ""; Dictionary<string, Color> sys = Palette();
            foreach (string raw in s.Split('\n'))
            {
                string line = raw.TrimEnd('\r'), t = line.Trim(); int eq = t.IndexOf('='); string key = eq > 0 ? t.Substring(0, eq).Trim() : "";
                if (t.StartsWith("[")) { sect = t.ToLowerInvariant(); o.Append(line).Append("\r\n"); if (sect.StartsWith("[sysmetrics]")) foreach (KeyValuePair<string, Color> k in sys) o.Append(k.Key).Append(" = ").Append(Say(k.Value)).Append("\r\n"); if (sect.StartsWith("[globals]")) o.Append("TextColor = ").Append(Say(Text)).Append("\r\n"); /* labels, tabs and status bars, which Luna leaves at black */ continue; }
                if (sect.StartsWith("[globals]") && Util.Same(key, "TextColor")) continue;
                if (t.StartsWith(";") || eq < 0) { o.Append(line).Append("\r\n"); continue; }
                if (sect.StartsWith("[sysmetrics]")) { if (sys.ContainsKey(key)) continue; if (Util.Same(key, "Background")) { o.Append(line).Append("\r\n"); continue; } if (Util.Same(key, "CaptionFont")) line = Regex.Replace(line, "=[^,]*,", "= Tahoma,"); }
                else if (Util.Same(key, "TextShadowType")) line = key + " = None";
                else if (sect.StartsWith("[progress]") && Util.Same(key, "ProgressSpaceSize")) line = key + "=0"; // one solid bar instead of blocks
                else if (sect.StartsWith("[window") && Util.Same(key, "TextColor")) line = key + " = " + Say(sect.IndexOf("inactive") >= 0 ? Dim : TitleText);
                else line = triple.Replace(line, delegate(Match m)
                {
                    Color c = Color.FromArgb(Math.Min(255, int.Parse(m.Groups[1].Value)), Math.Min(255, int.Parse(m.Groups[2].Value)), Math.Min(255, int.Parse(m.Groups[3].Value)));
                    if (key.StartsWith("TransparentColor", StringComparison.OrdinalIgnoreCase) && (Key(c) || c.ToArgb() == Color.Black.ToArgb())) return m.Value; if (c.R == 127 && c.G == 157 && c.B == 185) return Say(Line); return Say(Map(c));
                });
                o.Append(line).Append("\r\n");
            }
            return o.ToString();
        }

        // ---- pictures ----
        delegate void Cell(Graphics g, Rectangle r, int i);
        static byte[] Strip(int w, int h, int n, bool see, Cell c)
        {
            int ch = h / n; using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) for (int i = 0; i < n; i++) { Rectangle r = new Rectangle(0, i * ch, w, ch); g.SetClip(r); g.SmoothingMode = SmoothingMode.AntiAlias; c(g, r, i); }
                return Screens.Dib(b, see, see ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb);
            }
        }
        static void Flood(Graphics g, Rectangle r, Color c) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r); }
        static void Box(Graphics g, Rectangle r, Color fill, Color line, int rad)
        {
            using (GraphicsPath p = Theme.Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), Theme.Radius(rad))) { using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p); using (Pen n = new Pen(line)) g.DrawPath(n, p); }
        }
        static Color Tint(Color b, double t) { return Theme.Mix(b, Accent, t); }
        static void Arrow(Graphics g, RectangleF r, int dir, Color c)
        {
            float x = r.X + (r.Width - 1) / 2, y = r.Y + (r.Height - 1) / 2, a = Math.Max(2.4f, Math.Min(r.Width, r.Height) * .32f), b = a / 2; PointF[] p = dir == 0 ? new PointF[] { new PointF(x - a, y + b), new PointF(x, y - b), new PointF(x + a, y + b) } : dir == 1 ? new PointF[] { new PointF(x - a, y - b), new PointF(x, y + b), new PointF(x + a, y - b) } : dir == 2 ? new PointF[] { new PointF(x + b, y - a), new PointF(x - b, y), new PointF(x + b, y + a) } : new PointF[] { new PointF(x - b, y - a), new PointF(x + b, y), new PointF(x - b, y + a) };
            using (Pen n = new Pen(c, 1.5f)) g.DrawLines(n, p);
        }
        /// <summary>Draws the controls people look at most and recolours everything else. The size of every picture stays the same.</summary>
        static byte[] Picture(string n, byte[] d)
        {
            int w = BitConverter.ToInt32(d, 4), h = BitConverter.ToInt32(d, 8), bpp = BitConverter.ToUInt16(d, 14); if (bpp == 1 || BitConverter.ToInt32(d, 16) != 0) return d; Color pane = Dark ? Face : Color.FromArgb(251, 252, 254);
            if (n == "BUTTON") return Strip(w, h, 5, true, delegate(Graphics g, Rectangle r, int i) { Box(g, r, i == 1 ? Tint(Raised, .12) : i == 2 ? Tint(Raised, .26) : i == 3 ? Face : Raised, i == 3 ? Theme.Mix(Line, Face, .5) : i == 4 ? Accent : i == 0 ? Line : Tint(Line, .6), 5); });
            if (n.StartsWith("CHECKBOX")) return Strip(w, h, 12, true, delegate(Graphics g, Rectangle r, int i)
            {
                int s = i % 4; bool on = i >= 4; Color fill = s == 3 ? Face : on ? Theme.Mix(Accent, Color.Black, s == 2 ? .25 : s == 1 ? .1 : 0) : s == 0 ? Window : Tint(Window, s == 1 ? .14 : .28); Box(g, r, fill, s == 3 ? Theme.Mix(Line, Face, .5) : on ? fill : s == 0 ? Theme.Mix(Line, Text, .25) : Accent, Math.Max(3, w / 5)); if (!on) return;
                using (Pen p = new Pen(s == 3 ? Dim : Theme.On(Accent), w / 7f)) if (i >= 8) g.DrawLine(p, r.X + w * .27f, r.Y + (w - 1) / 2f, r.X + w * .66f, r.Y + (w - 1) / 2f); else g.DrawLines(p, new PointF[] { new PointF(r.X + w * .22f, r.Y + w * .48f), new PointF(r.X + w * .4f, r.Y + w * .66f), new PointF(r.X + w * .72f, r.Y + w * .28f) });
            });
            if (n.StartsWith("RADIOBUTTON")) return Strip(w, h, 8, true, delegate(Graphics g, Rectangle r, int i)
            {
                int s = i % 4; bool on = i >= 4; Color fill = s == 3 ? Face : on ? Theme.Mix(Accent, Color.Black, s == 2 ? .25 : s == 1 ? .1 : 0) : s == 0 ? Window : Tint(Window, s == 1 ? .14 : .28); using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, r.X, r.Y, w - 1, w - 1); using (Pen p = new Pen(s == 3 ? Theme.Mix(Line, Face, .5) : on ? fill : s == 0 ? Theme.Mix(Line, Text, .25) : Accent)) g.DrawEllipse(p, r.X, r.Y, w - 1, w - 1);
                if (on) { float q = w * .38f, o = (w - 1 - q) / 2; using (SolidBrush b = new SolidBrush(s == 3 ? Dim : Theme.On(Accent))) g.FillEllipse(b, r.X + o, r.Y + o, q, q); }
            });
            if (n == "COMBOBUTTON" || n.StartsWith("SPINBUTTONBACKGROUND")) return Strip(w, h, 4, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, Window); if (n == "COMBOBUTTON" && (i == 0 || i == 3)) return; Color f = i == 0 ? Face : i == 1 ? Tint(Window, .18) : i == 2 ? Tint(Window, .34) : Window; Flood(g, r, f); });
            if (n == "COMBOBUTTONGLYPH") return Strip(w, h, 4, true, delegate(Graphics g, Rectangle r, int i) { Arrow(g, r, 1, i == 3 ? Dim : Text); });
            if (n.EndsWith("SCROLLARROWS")) return Strip(w, h, 16, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, i % 4 == 1 ? Tint(Track, .16) : i % 4 == 2 ? Tint(Track, .32) : Track); });
            if (n.IndexOf("SCROLLARROWGLYPHS") >= 0) return Strip(w, h, 16, true, delegate(Graphics g, Rectangle r, int i) { Arrow(g, r, i / 4, i % 4 == 3 ? Theme.Mix(Dim, Track, .5) : i % 4 == 0 ? Theme.Mix(Text, Track, .3) : Text); });
            if (n.IndexOf("SCROLLSHAFT") >= 0) return Strip(w, h, 4, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, i == 2 ? Theme.Mix(Track, Text, .08) : Track); });
            if (n.IndexOf("SCROLLTHUMBGRIPPER") >= 0) return Strip(w, h, 1, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, Color.Fuchsia); });
            if (n.IndexOf("SCROLLTHUMB") >= 0) return Strip(w, h, 4, false, delegate(Graphics g, Rectangle r, int i)
            {
                Flood(g, r, Track); if (i == 3) return; bool v = n.EndsWith("VERTICAL"); int t = i == 0 ? 6 : 8; RectangleF p = v ? new RectangleF(r.X + (r.Width - t) / 2f, r.Y + 1, t, r.Height - 2) : new RectangleF(r.X + 1, r.Y + (r.Height - t) / 2f, r.Width - 2, t);
                using (GraphicsPath q = Theme.Round(p, t / 2f)) using (SolidBrush b = new SolidBrush(i == 0 ? Theme.Mix(Track, Text, .38) : i == 1 ? Theme.Mix(Track, Accent, .8) : Accent)) g.FillPath(b, q);
            });
            if (n.StartsWith("PROGRESSTRACK")) return Strip(w, h, 1, true, delegate(Graphics g, Rectangle r, int i) { Box(g, r, Theme.Mix(Face, Text, .08), Line, 3); });
            if (n.StartsWith("PROGRESSCHUNK")) return Strip(w, h, 1, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, Accent); });
            if (n.StartsWith("TABITEM")) return Strip(w, h, 5, true, delegate(Graphics g, Rectangle r, int i)
            {
                bool sel = i == 2 || i == 4; Rectangle q = new Rectangle(r.X, r.Y, r.Width, r.Height + 6); Box(g, q, sel ? pane : i == 1 ? Tint(Raised, .12) : Theme.Mix(Face, Text, Dark ? .05 : .04), Line, 4); if (sel) Flood(g, new Rectangle(r.X + 3, r.Y, r.Width - 6, 2), Accent);
            });
            if (n == "TABPANEEDGE") return Strip(w, h, 1, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, Line); Flood(g, Rectangle.Inflate(r, -1, -1), pane); });
            if (n.StartsWith("TABBACKGROUND")) return Strip(w, h, 1, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, pane); });
            if (n.StartsWith("LISTVIEWHEADER")) { bool bg = n.EndsWith("BACKGROUND"); return Strip(w, h, bg ? 1 : 5, false, delegate(Graphics g, Rectangle r, int i) { Color f = Theme.Mix(Window, Face, .6); Flood(g, r, i == 1 ? Tint(f, .12) : i == 2 ? Tint(f, .26) : f); Flood(g, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), Line); if (!bg) Flood(g, new Rectangle(r.Right - 1, r.Y + 3, 1, r.Height - 7), Line); }); }
            if (n.StartsWith("TRACKBAR")) return Strip(w, h, 5, true, delegate(Graphics g, Rectangle r, int i)
            {
                bool flat = r.Width > r.Height; float t = Math.Min(r.Width, r.Height) - 3; RectangleF q = flat ? new RectangleF(r.X + 1, r.Y + (r.Height - t) / 2, r.Width - 3, t) : new RectangleF(r.X + (r.Width - t) / 2, r.Y + 1, t, r.Height - 3);
                using (GraphicsPath p = Theme.Round(q, t / 2)) using (SolidBrush b = new SolidBrush(i == 4 ? Dim : i == 1 ? Theme.Mix(Accent, Color.White, .2) : i == 2 ? Theme.Mix(Accent, Color.Black, .2) : Accent)) g.FillPath(b, p);
            });
            if (n.StartsWith("TOOLBARBUTTONS") && n.IndexOf("GLYPH") < 0 || n.StartsWith("EXPLORERBARTOOLBARBUTTONS") || n == "PLACEBARBUTTONS") return Strip(w, h, 6, true, delegate(Graphics g, Rectangle r, int i) { if (i == 0 || i == 3) return; Color c = Color.FromArgb(i == 1 ? 46 : i == 4 ? 66 : 96, Accent); Box(g, r, c, Color.FromArgb(120, Accent), 4); });
            if (n == "TOOLBARBACKGROUND" || n == "STATUSBACKGROUND" || n == "EXPLORERBARTOOLBARBACKGROUND") return Strip(w, h, 1, false, delegate(Graphics g, Rectangle r, int i) { Flood(g, r, Face); });
            if (n == "GROUPBOX") return Strip(w, h, 1, true, delegate(Graphics g, Rectangle r, int i) { Box(g, r, Color.Transparent, Line, 4); });
            if (n == "CAPTIONBUTTON" || n == "CLOSEBUTTON" || n == "SMALLCLOSEBUTTON") return Strip(w, h, 8, true, delegate(Graphics g, Rectangle r, int i) { int s = i % 4; if (s == 0 || s == 3) return; Color c = n == "CAPTIONBUTTON" ? TitleText : Theme.Danger; Box(g, r, Color.FromArgb(n == "CAPTIONBUTTON" ? s == 1 ? 36 : 60 : s == 1 ? 255 : 200, c), Color.Transparent, 4); });
            foreach (string k in new string[] { "CLOSEGLYPH", "SMALLCLOSEGLYPH", "MAXIMIZEGLYPH", "MINIMIZEGLYPH", "RESTOREGLYPH", "HELPGLYPH" }) if (n.StartsWith(k)) return Strip(w, h, 8, true, delegate(Graphics g, Rectangle r, int i)
            {
                int s = i % 4; Color c = s == 3 || i == 4 ? Dim : k.EndsWith("CLOSEGLYPH") && (s == 1 || s == 2) ? Color.White : TitleText; float a = w * .24f, x = r.X, y = r.Y, m = w - 1; g.SmoothingMode = k.EndsWith("CLOSEGLYPH") ? SmoothingMode.AntiAlias : SmoothingMode.None;
                using (Pen p = new Pen(c, w > 15 ? 2 : 1)) if (k.EndsWith("CLOSEGLYPH")) { g.DrawLine(p, x + a, y + a, x + m - a, y + m - a); g.DrawLine(p, x + m - a, y + a, x + a, y + m - a); } else if (k == "MINIMIZEGLYPH") g.DrawLine(p, x + a, y + m / 2, x + m - a, y + m / 2); else if (k == "MAXIMIZEGLYPH") g.DrawRectangle(p, x + a, y + a, m - a * 2, m - a * 2); else if (k == "RESTOREGLYPH") { g.DrawRectangle(p, x + a, y + a + 2, m - a * 2 - 2, m - a * 2 - 2); g.DrawLines(p, new PointF[] { new PointF(x + a + 2, y + a), new PointF(x + m - a, y + a), new PointF(x + m - a, y + m - a - 2) }); } else using (Font f = new Font("Tahoma", w * .72f, FontStyle.Bold, GraphicsUnit.Pixel)) using (SolidBrush b = new SolidBrush(c)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = global::System.Drawing.Text.TextRenderingHint.AntiAlias; SizeF z = g.MeasureString("?", f, 99, StringFormat.GenericTypographic); g.DrawString("?", f, b, x + (w - z.Width) / 2, y + (w - z.Height) / 2, StringFormat.GenericTypographic); }
            });
            return Recolour(d, w, h, bpp, n.StartsWith("FRAME") || n.StartsWith("SMALLFRAME"));
        }
        /// <summary>Changes only colours, keeping shapes and see-through parts. Window frames become one flat colour, active above inactive.</summary>
        static byte[] Recolour(byte[] d, int w, int h, int bpp, bool frame)
        {
            int used = BitConverter.ToInt32(d, 32), pal = bpp > 8 ? 0 : used == 0 ? 1 << bpp : used, at = 40 + pal * 4, stride = (w * bpp + 31) / 32 * 4; byte[] o = (byte[])d.Clone(); if (d.Length < at + stride * h) return d;
            if (!frame)
            {
                for (int i = 0; i < pal; i++) Swap(o, 40 + i * 4); if (bpp >= 24) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Swap(o, at + y * stride + x * bpp / 8); return o;
            }
            if (bpp != 8 && bpp != 24) return d; int os = (w * 24 + 31) / 32 * 4; byte[] f = new byte[40 + os * h]; Array.Copy(d, f, 40); f[14] = 24; for (int i = 20; i < 40; i++) f[i] = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int p = bpp == 8 ? 40 + d[at + y * stride + x] * 4 : at + y * stride + x * 3, q = 40 + y * os + x * 3; Color c = Color.FromArgb(d[p + 2], d[p + 1], d[p]); if (!Key(c)) c = y >= h / 2 ? Title : Idle; f[q] = c.B; f[q + 1] = c.G; f[q + 2] = c.R; // rows are stored bottom first
            }
            return f;
        }
        static void Swap(byte[] o, int p) { Color c = Color.FromArgb(o[p + 2], o[p + 1], o[p]); if (Key(c)) return; c = Map(c); o[p] = c.B; o[p + 1] = c.G; o[p + 2] = c.R; }
    }
}
