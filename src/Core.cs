using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    internal static class Log
    {
        static readonly object gate = new object();
        public static string FilePath { get { return Path.Combine(Settings.Dir, "log.txt"); } }
        public static void Write(string s)
        {
            lock (gate)
            {
                try
                {
                    FileInfo f = new FileInfo(FilePath);
                    if (f.Exists && f.Length > 512 * 1024) f.Delete();
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + s + "\r\n");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        public static void Error(string where, Exception e) { Write("ERROR " + where + ": " + e); }
    }

    /// <summary>Every public static field here is one line of settings.ini. Add a field and it is saved and loaded automatically.</summary>
    internal static class Settings
    {
        // Appearance
        public static int Look = 0; // which version of the default look this file was saved with
        public static string Preset = "Daylight";
        public static bool DarkMode = false;
        public static string Accent = "#2F6BFF";
        public static string TaskbarColor = "#EDF1F9";
        public static string StartButtonColor = "#2F6BFF";
        public static string FontName = "";
        public static int FontSize = 9;
        public static int CornerRadius = 10;
        public static bool Animations = true;
        public static bool ModernIcons = true;
        public static string CustomThemes = "";
        public static bool Glass = true;
        public static int GlassStrength = 45;
        public static string OldWallpaper = "";
        public static int OldWallpaperStyle = 2;
        // Other programs
        public static bool MatchWindows = true;
        public static bool WindowsStyle = true; // only takes effect once uxtheme.dll accepts it, see SysFiles
        public static bool DarkPrograms = true;
        public static bool SnapWindows = true;
        public static bool WindowPreviews = true;
        public static bool PeekWindows = true;
        public static bool ScreensFollow = true;
        public static string PlainPrograms = "";
        public static bool LogFrames = false; // for bug reports
        // Logon and boot
        public static string LogonStyle = "Glass";
        public static string BootStyle = "Logo";
        // Taskbar
        public static string TaskbarEdge = "Bottom";
        public static int TaskbarSize = 48;
        public static int TaskbarIconSize = 24;
        public static int TaskbarOpacity = 100;
        public static bool AutoHide = false;
        public static bool AlwaysOnTop = true;
        public static bool ShowLabels = false;
        public static bool CenterTasks = true;
        public static bool GroupTasks = true;
        public static bool ShowQuickLaunch = true;
        public static bool ShowDesktopButton = true;
        public static bool ShowVolume = true;
        public static bool ModernTray = true;
        public static bool TaskOnTop = false;
        public static string WebHome = ""; // empty is our own first page
        public static string WebSearch = "DuckDuckGo";
        public static string WebDownloads = "";
        public static bool WebGpu = true;
        public static int WebWidth = 0;
        public static int WebHeight = 0;
        public static bool TaskEveryone = true;
        public static int TaskSpeed = 1500; // milliseconds between readings, 0 is paused
        public static string PadFont = "Lucida Console";
        public static int PadSize = 10;
        public static int PadStyle = 0;
        public static bool PadWrap = true;
        public static bool PadStatus = true;
        public static bool ShowClock = true;
        public static bool ShowDate = true;
        public static bool ShowSeconds = false;
        public static bool HideTrayOverflow = true;
        public static bool ShowAddressBar = false;
        public static bool ShowLinksBar = false;
        public static string FolderBars = "";
        public static int TrayVisibleIcons = 5;
        public static string HiddenTrayIcons = "";
        // Widgets
        public static bool ShowWidgets = true;
        public static string Widgets = "Weather|News|PC|Calendar|Photos";
        public static string WeatherPlace = "";
        public static string WeatherAt = ""; // latitude,longitude
        public static int WeatherUnits = 0; // 0 follows the Windows region, 1 Celsius, 2 Fahrenheit
        public static string NewsFeed = "";
        public static int ArticleText = 0; // points added to the size of article text
        // Start menu
        public static string StartText = "";
        public static bool ModernStart = true;
        public static bool ShowStartText = true;
        public static string StartImage = "";
        public static int StartWidth = 680;
        public static int StartHeight = 720;
        public static int StartFrequentCount = 7;
        public static bool StartRecent = true;
        public static string PinnedPrograms = "";
        public static bool PinsSeeded = false;
        public static string StartLinks = "Documents|Recent|Pictures|Music|Computer|Network|-|Control|Defaults|Connect|Printers|-|Help|Search|Run";
        // Desktop
        public static bool ManageWallpaper = true;
        public static bool ShowDesktopIcons = true;
        public static string DesktopSystemIcons = "Computer|Documents|Network|Recycle";
        public static int DesktopIconSize = 48;
        public static bool SnapToGrid = true;
        public static bool ShowNotes = true;
        public static string NoteStyle = "";
        public static int LockEvents = 0;
        public static int SaverStyle = 0;
        public static bool SaverClock = true;
        public static bool SaverDate = true;
        public static bool ShowFences = true;
        public static bool FencePeek = true;
        public static bool FenceQuickHide = true;
        public static bool ShowWebItems = true;
        public static string WebPaperUrl = "";
        public static int WebPaperEvery = 60;
        public static int WebPaperZoom = 100;
        public static bool WebPaperOn = false;
        public static string WebPaperOld = "";
        public static int WebPaperOldStyle = 2;
        // File explorer
        public static bool ShowHidden = false;
        public static bool ShowSystemFiles = false;
        public static bool ShowExtensions = true;
        public static bool SingleClick = false;
        public static bool ClassicContextMenu = false;
        public static bool ConfirmDelete = true;
        public static bool ExplorerFolders = false;
        public static bool ExplorerPane = true;
        public static bool ShowThumbnails = true;
        public static string ExplorerView = "Icons";
        public static int ExplorerIconSize = 48;
        public static string ExplorerHome = "::computer";
        // Shell
        public static bool RunStartupItems = true;
        public static bool WinKeyHotkeys = true;
        public static bool DeviceNotifications = true;
        public static int ToastSeconds = 6;
        public static string AutoPlay = "";

        public static readonly int ChangedMessage = Native.RegisterWindowMessage("XPerienceME.SettingsChanged");
        static string dir;
        public static string Dir
        {
            get
            {
                if (dir == null)
                {
                    string over = Environment.GetEnvironmentVariable("XPERIENCEME_DATA");
                    dir = !string.IsNullOrEmpty(over) ? over : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XPerienceME");
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }
        public static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        static IEnumerable<FieldInfo> Fields()
        {
            foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (!f.IsInitOnly && !f.IsLiteral) yield return f;
        }

        public static void Load() { LoadFrom(FilePath); }
        public static void LoadFrom(string file)
        {
            string text = Util.ReadShared(file);
            if (text != null)
            {
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in text.Split('\n'))
                {
                    string t = line.Trim(); int eq = t.IndexOf('=');
                    if (eq > 0 && t[0] != ';') map[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim();
                }
                foreach (FieldInfo f in Fields())
                {
                    string v; if (!map.TryGetValue(f.Name, out v)) continue;
                    int n; bool b;
                    if (f.FieldType == typeof(int)) { if (int.TryParse(v, out n)) f.SetValue(null, n); }
                    else if (f.FieldType == typeof(bool)) { if (bool.TryParse(v, out b)) f.SetValue(null, b); }
                    else f.SetValue(null, v);
                }
            }
            if (Look < 2)
            {
                // Files from before the modern look: keep every choice except the old defaults.
                if (Util.Same(Preset, "Luna")) { Theme.ApplyPreset(Theme.Presets[0]); if (TaskbarSize == 42) TaskbarSize = 48; if (CornerRadius == 8) CornerRadius = 10; ShowLabels = false; CenterTasks = true; if (StartWidth == 500 && StartHeight == 580) { StartWidth = 640; StartHeight = 600; } }
                if (Util.Same(StartText, "start")) StartText = ""; PinsSeeded = false; Look = 2;
            }
            if (Look < 3) { if (GlassStrength == 72) GlassStrength = 45; if (StartWidth == 640 && StartHeight == 600) { StartWidth = 680; StartHeight = 720; } Look = 3; }
            TaskbarIconSize = Util.Clamp(TaskbarIconSize, 16, 48); GlassStrength = Util.Clamp(GlassStrength, 5, 95); TaskbarSize = Util.Clamp(TaskbarSize, 28, 96); TaskbarOpacity = Util.Clamp(TaskbarOpacity, 40, 100);
            CornerRadius = Util.Clamp(CornerRadius, 0, 16); FontSize = Util.Clamp(FontSize, 7, 14);
            StartWidth = Util.Clamp(StartWidth, 420, 900); StartHeight = Util.Clamp(StartHeight, 420, 1000);
            StartFrequentCount = Util.Clamp(StartFrequentCount, 0, 20);
            DesktopIconSize = Util.Clamp(DesktopIconSize, 24, 128); ExplorerIconSize = Util.Clamp(ExplorerIconSize, 32, 160);
            TrayVisibleIcons = Util.Clamp(TrayVisibleIcons, 0, 50); ToastSeconds = Util.Clamp(ToastSeconds, 2, 60);
        }

        /// <summary>Saves, then tells every running toolkit window to re-read the file.</summary>
        public static void Save()
        {
            SaveTo(FilePath);
            Native.PostMessage(Native.HWND_BROADCAST, ChangedMessage, IntPtr.Zero, IntPtr.Zero);
        }
        public static void SaveTo(string file)
        {
            StringBuilder s = new StringBuilder("; XPerienceME settings. Edit by hand if you like; the shell reloads on Save in Control Panel or at next logon.\r\n");
            foreach (FieldInfo f in Fields()) s.Append(f.Name).Append('=').Append(f.GetValue(null)).Append("\r\n");
            string tmp = file + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
            // The shell and a settings window can save at the same moment.
            for (int i = 0; ; i++)
                try { File.WriteAllText(tmp, s.ToString(), Encoding.UTF8); if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file); return; }
                catch (IOException e) { if (i == 9) { Log.Error("Settings.Save", e); return; } System.Threading.Thread.Sleep(30); }
                catch (UnauthorizedAccessException e) { if (i == 9) { Log.Error("Settings.Save", e); return; } System.Threading.Thread.Sleep(30); }
        }
        public static List<string> List(string v)
        {
            List<string> r = new List<string>();
            foreach (string p in v.Split('|')) if (p.Trim().Length > 0) r.Add(p.Trim());
            return r;
        }
        public static string Join(List<string> l) { return string.Join("|", l.ToArray()); }
    }

    internal static class Util
    {
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static string ReadShared(string file)
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    if (!File.Exists(file)) { if (i == 0) { System.Threading.Thread.Sleep(20); continue; } return null; }
                    using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (StreamReader r = new StreamReader(fs, Encoding.UTF8)) return r.ReadToEnd();
                }
                catch (IOException) { System.Threading.Thread.Sleep(30); }
                catch (UnauthorizedAccessException) { return null; }
            }
            return null;
        }
        public static string FormatSize(long b)
        {
            if (b < 1024) return b + " bytes";
            string[] u = { "KB", "MB", "GB", "TB" }; double v = b / 1024.0; int i = 0;
            while (v >= 1024 && i < 3) { v /= 1024; i++; }
            return v.ToString(v < 10 ? "0.##" : v < 100 ? "0.#" : "0") + " " + u[i];
        }
        public static string Quote(string s) { return "\"" + s.TrimEnd('\\') + (s.EndsWith("\\") ? "\\\\" : "") + "\""; }
        public static string Folder(int csidl)
        {
            StringBuilder s = new StringBuilder(260);
            return Native.SHGetFolderPath(IntPtr.Zero, csidl, IntPtr.Zero, 0, s) == 0 ? s.ToString() : "";
        }
        /// <summary>The primary monitor. Asks Windows each time, because .NET's own list lags behind a resolution change.</summary>
        public static Rectangle Primary { get { return new Rectangle(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1)); } }
        public static bool ShiftDown { get { return (Native.GetAsyncKeyState(0x10) & 0x8000) != 0; } }
        public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }

    internal static class Theme
    {
        /// <summary>Buttons and cards on glass, and their edges.</summary>
        public static Color Card, CardLine;
        public static Color Back, Surface, Raised, Text, Sub, Border, Accent, OnAccent, Hover, Press, Select, Danger;
        public static Color Bar, BarText, BarHover, BarActive, StartBtn, StartText;
        public static Font Font, Bold, Small, Title, Head;

        public class Preset
        {
            public string Name; public bool Dark; public string Accent, Bar, Start;
            public Preset(string n, bool d, string a, string b, string s) { Name = n; Dark = d; Accent = a; Bar = b; Start = s; }
        }
        public static readonly Preset[] Presets = {
            new Preset("Daylight", false, "#2F6BFF", "#EDF1F9", "#2F6BFF"),
            new Preset("Midnight", true, "#5B8DFF", "#12151C", "#5B8DFF"),
            new Preset("Aurora", true, "#1FC7A6", "#0F1C22", "#1FC7A6"),
            new Preset("Orchid", false, "#9A4DDB", "#F4EEF9", "#9A4DDB"),
            new Preset("Ember", true, "#FF7A45", "#1D1513", "#FF7A45"),
            new Preset("Forest", false, "#2E8B57", "#EDF4EF", "#2E8B57"),
            new Preset("Luna", false, "#2C6BE0", "#1D4FB4", "#3F9B3A"),
            new Preset("Olive", false, "#6F8A3C", "#59703A", "#B5652B"),
            new Preset("Silver", false, "#5B6B94", "#DDE0EA", "#5F9F5A"),
            new Preset("Royale", false, "#1F7FC4", "#0F3E6E", "#2F9E63"),
            new Preset("Noir", true, "#5B93F5", "#14171D", "#2F6FD8"),
            new Preset("Zune", true, "#E8772E", "#26231F", "#D8621C"),
            new Preset("Classic", false, "#0A5A6E", "#D4D0C8", "#D4D0C8"),
        };
        public static void ApplyPreset(Preset p)
        {
            Settings.Preset = p.Name; Settings.DarkMode = p.Dark; Settings.Accent = p.Accent; Settings.TaskbarColor = p.Bar; Settings.StartButtonColor = p.Start;
        }

        /// <summary>The user's saved themes, one "name;dark;accent;taskbar;start" each.</summary>
        public static List<Preset> Custom()
        {
            List<Preset> l = new List<Preset>(); foreach (string s in Settings.List(Settings.CustomThemes)) { string[] f = s.Split(';'); bool d; if (f.Length == 5 && bool.TryParse(f[1], out d)) l.Add(new Preset(f[0], d, f[2], f[3], f[4])); } return l;
        }
        public static void SaveCustom(string name, bool remove)
        {
            name = name.Replace('|', ' ').Replace(';', ' ').Trim(); if (name.Length == 0) return; List<string> l = Settings.List(Settings.CustomThemes); l.RemoveAll(delegate(string s) { return Util.Same(s.Split(';')[0], name); });
            if (!remove) { l.Add(name + ";" + Settings.DarkMode + ";" + Settings.Accent + ";" + Settings.TaskbarColor + ";" + Settings.StartButtonColor); Settings.Preset = name; } Settings.CustomThemes = Settings.Join(l); Settings.Save();
        }
        /// <summary>Accepts #RGB, #RRGGBB and both without the #. Returns null for anything else.</summary>
        public static string CleanHex(string s)
        {
            s = s.Trim().TrimStart('#'); if (s.Length != 3 && s.Length != 6) return null; foreach (char c in s) if (!Uri.IsHexDigit(c)) return null;
            if (s.Length == 3) s = "" + s[0] + s[0] + s[1] + s[1] + s[2] + s[2]; return "#" + s.ToUpperInvariant();
        }
        public static Color TitleBack(bool active) { return Mix(Back, active ? Accent : Border, active ? Settings.DarkMode ? .10 : .07 : .12); }
        public static Color TitleLine(bool active) { return active ? Mix(Border, Accent, .55) : Border; }

        public static Color Parse(string s, Color fallback)
        {
            try { return string.IsNullOrEmpty(s) ? fallback : ColorTranslator.FromHtml(s); }
            catch (Exception) { return fallback; } // FromHtml throws bare Exception for malformed text
        }
        public static string Hex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }
        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        public static double Luma(Color c) { return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255; }
        public static Color On(Color c) { return Luma(c) > 0.62 ? Color.FromArgb(24, 30, 42) : Color.White; }

        public static void Apply()
        {
            bool d = Settings.DarkMode;
            Accent = Parse(Settings.Accent, Color.FromArgb(44, 107, 224)); OnAccent = On(Accent);
            Surface = d ? Color.FromArgb(35, 38, 45) : Color.White;
            Back = Mix(d ? Color.FromArgb(25, 27, 32) : Color.FromArgb(244, 246, 250), Accent, 0.03);
            Raised = Mix(Surface, d ? Color.White : Accent, d ? 0.06 : 0.05);
            Text = d ? Color.FromArgb(238, 240, 245) : Color.FromArgb(24, 32, 50);
            Sub = d ? Color.FromArgb(160, 168, 182) : Color.FromArgb(88, 100, 124);
            Border = d ? Color.FromArgb(58, 63, 73) : Color.FromArgb(208, 216, 229);
            Hover = Mix(Surface, Accent, d ? 0.20 : 0.10); Press = Mix(Surface, Accent, d ? 0.34 : 0.22); Select = Mix(Surface, Accent, d ? 0.42 : 0.20);
            Card = Surface; CardLine = Border;
            if (Settings.Glass) { Sub = d ? Color.FromArgb(186, 193, 206) : Color.FromArgb(66, 77, 100); Card = Color.FromArgb(d ? 20 : 120, Color.White); CardLine = d ? Color.FromArgb(28, Color.White) : Color.FromArgb(26, 20, 30, 60); Hover = Color.FromArgb(d ? 52 : 36, Accent); Press = Color.FromArgb(d ? 80 : 62, Accent); Select = Color.FromArgb(d ? 100 : 58, Accent); }
            Danger = Color.FromArgb(207, 58, 46);
            Bar = Parse(Settings.TaskbarColor, Color.FromArgb(29, 79, 180)); BarText = On(Bar);
            BarHover = Mix(Bar, BarText, 0.12); BarActive = Mix(Bar, BarText, 0.24);
            StartBtn = Parse(Settings.StartButtonColor, Color.FromArgb(63, 155, 58)); StartText = On(StartBtn);
            string name = Settings.FontName;
            if (name.Length == 0 || !HasFont(name)) name = HasFont("Segoe UI") ? "Segoe UI" : "Tahoma";
            float s = Settings.FontSize;
            Font = new Font(name, s); Bold = new Font(name, s, FontStyle.Bold); Small = new Font(name, Math.Max(7f, s - 1)); Title = new Font(name, s + 3, FontStyle.Bold); Head = new Font(name, s + 8);
        }
        public static bool HasFont(string n)
        {
            using (InstalledFontCollection c = new InstalledFontCollection())
                foreach (FontFamily f in c.Families) if (Util.Same(f.Name, n)) return true;
            return false;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        public static int Radius(int max) { return Math.Min(Settings.CornerRadius, max); }
        public static void Fill(Graphics g, Color c, Rectangle r, int rad)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (SolidBrush b = new SolidBrush(c))
            {
                if (rad <= 0) { g.FillRectangle(b, r); return; }
                SmoothingMode old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Round(new RectangleF(r.X - .5f, r.Y - .5f, r.Width, r.Height), rad)) g.FillPath(b, p);
                g.SmoothingMode = old;
            }
        }
        public static void Stroke(Graphics g, Color c, Rectangle r, int rad)
        {
            using (Pen pen = new Pen(c))
            {
                SmoothingMode old = g.SmoothingMode; g.SmoothingMode = rad > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
                using (GraphicsPath p = Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), rad)) g.DrawPath(pen, p);
                g.SmoothingMode = old;
            }
        }
        public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        public const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        public const TextFormatFlags Wrap = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        public static bool ClipText; // GDI text ignores the Graphics clip unless asked
        // Letters such as T start a pixel or two further right than others, and GDI pads each font differently. Lines under each other look uneven unless both are taken out.
        static readonly Dictionary<string, int> ink = new Dictionary<string, int>();
        static int Ink(char ch, Font f)
        {
            string k = ch + f.Name + f.Size + (int)f.Style; int v; lock (ink) if (ink.TryGetValue(k, out v)) return v; v = 0; int h = f.Height + 4;
            using (Bitmap b = new Bitmap(h + 8, h)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); TextRenderer.DrawText(g, ch.ToString(), f, new Point(4, 0), Color.Black, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); } for (int x = 0; x < b.Width; x++) for (int y = 0; y < h; y++) if (b.GetPixel(x, y).G < 170) { v = x - 4; x = b.Width; break; } } lock (ink) ink[k] = v; return v;
        }
        public static void Draw(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags fl)
        {
            const TextFormatFlags other = TextFormatFlags.HorizontalCenter | TextFormatFlags.Right | TextFormatFlags.WordBreak; if ((fl & other) == 0 && !string.IsNullOrEmpty(s) && (fl & TextFormatFlags.HidePrefix) == 0) { fl |= TextFormatFlags.NoPadding; int d = 3 - Ink(s[0], f); r.X += d; r.Width -= d + 2; }
            Put(g, s, f, r, c, fl);
        }
        static void Put(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags fl) { TextRenderer.DrawText(g, s, f, r, c, ClipText ? fl | TextFormatFlags.PreserveGraphicsClipping : fl); }
    }
}
