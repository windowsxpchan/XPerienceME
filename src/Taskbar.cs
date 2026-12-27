using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    internal class TaskWin { public IntPtr H; public string Title = "", App = "", Exe, Args = ""; public Image Picture; public int Px; public bool Flash; }

    internal static class WindowList
    {
        /// <summary>The same rule Windows uses for taskbar buttons: visible, unowned (or app-window), not a tool window.</summary>
        public static bool Wanted(IntPtr h)
        {
            if (!Native.IsWindowVisible(h)) return false; int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE); if ((ex & Native.WS_EX_APPWINDOW) != 0) return true;
            return (ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) == 0 && Native.GetWindow(h, 4) == IntPtr.Zero && Native.WindowText(h).Length > 0 && h != Native.GetShellWindow();
        }
        public static List<IntPtr> All() { List<IntPtr> l = new List<IntPtr>(); Native.EnumWindows(delegate(IntPtr h, IntPtr p) { if (Wanted(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        public static Image IconOf(IntPtr h, int size)
        {
            IntPtr r; int[] order = size > 16 ? new int[] { 1, 2, 0 } : new int[] { 2, 0, 1 };
            foreach (int k in order) { if (Native.SendMessageTimeout(h, Native.WM_GETICON, new IntPtr(k), IntPtr.Zero, 2, 80, out r) == IntPtr.Zero) break; Image i = Ico.FromHandle(r, false); if (i != null) return i; }
            foreach (int k in size > 16 ? new int[] { -14, -34 } : new int[] { -34, -14 }) { Image i = Ico.FromHandle(Native.GetClassLong(h, k), false); if (i != null) return i; } return null;
        }
        public static Image Sized(IntPtr h, int px) { string own = Settings.ModernIcons ? IconArt.ForWindow(h) : null; if (own != null) return Ico.Get(own, px); Image i = IconOf(h, px); return i == null || i.Width == px ? i : Ico.Resize(i, px, px); }
        public static string AppOf(IntPtr h) { int pid; Native.GetWindowThreadProcessId(h, out pid); try { using (Process p = Process.GetProcessById(pid)) { if (p.ProcessName != "XPerienceME") return p.ProcessName; string t = Native.WindowText(h); string own = WinApps.Behind(t); return own != null ? own : t == "Run" || t == "Control Panel" ? t : "Explorer"; } } catch (ArgumentException) { return pid.ToString(); } catch (InvalidOperationException) { return pid.ToString(); } }
        public static void Activate(IntPtr h) { if (Native.IsIconic(h)) Native.ShowWindowAsync(h, 9); Native.ForceForeground(Native.GetLastActivePopup(h)); }
        public static void Close(IntPtr h) { Native.PostMessage(h, Native.WM_SYSCOMMAND, new IntPtr(0xF060), IntPtr.Zero); }
    }

    /// <summary>Programs pinned to the taskbar. Each is a shortcut in Quick Launch, so they are the same ones Windows Explorer shows.</summary>
    internal static class Pins
    {
        static readonly Dictionary<string, string[]> links = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        public static void Forget() { links.Clear(); }
        static string[] Read(string f) { string[] r; if (!links.TryGetValue(f, out r)) links[f] = r = Util.Same(Path.GetExtension(f), ".lnk") ? new string[] { Shell.LinkTarget(f), Shell.LinkArgs(f) } : new string[] { "", "" }; return r; }
        /// <summary>The program behind a window, or null when starting it again would not bring the same thing back.</summary>
        public static string Program(IntPtr h, out string args)
        {
            args = ""; int pid; Native.GetWindowThreadProcessId(h, out pid); string exe;
            try { using (Process p = Process.GetProcessById(pid)) exe = p.MainModule.FileName; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } catch (System.ComponentModel.Win32Exception) { return null; }
            if (Util.Same(Path.GetFileName(exe), Path.GetFileName(Shell.Exe))) { string t = Native.WindowText(h), own = WinApps.Behind(t); if (own != null) { string f = WinApps.Hooked(own + ".exe") ? WinApps.Real(own + ".exe") : null; if (f != null) return f; args = "/" + (own == "msinfo32" ? "sysinfo" : own == "iexplore" ? "browse" : own); return Shell.Exe; } args = t == "Control Panel" ? "/control" : t == "Run" ? "/run" : Snap.GetProp(h, "XPerienceME.Explorer") != IntPtr.Zero ? "/explore" : ""; return args.Length > 0 ? Shell.Exe : null; }
            foreach (string s in new string[] { "rundll32.exe", "java.exe", "javaw.exe", "wscript.exe" }) if (Util.Same(Path.GetFileName(exe), s)) return null; return exe;
        }
        public static string NameOf(string exe, string args)
        {
            if (args.Length > 0) return args == "/control" ? "Control Panel" : args == "/run" ? "Run" : args == "/taskmgr" ? "Task Manager" : args == "/notepad" ? "Notepad" : args == "/browse" ? "Internet" : args == "/sysinfo" ? "System Information" : "File Explorer"; string n = null;
            try { n = FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch (IOException) { } n = n == null ? "" : n.Trim(); foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' '); return n.Length > 0 && n.Length < 60 ? n : Path.GetFileNameWithoutExtension(exe);
        }
        static string[] Files() { try { return Directory.Exists(Places.QuickLaunch) ? Directory.GetFiles(Places.QuickLaunch) : new string[0]; } catch (IOException) { return new string[0]; } catch (UnauthorizedAccessException) { return new string[0]; } }
        public static bool Starts(string f, TaskWin t) { string[] r = Read(f); return t.Exe != null && Util.Same(r[0], t.Exe) && Util.Same(r[1], t.Args); }
        public static List<string> Matching(string exe, string args) { List<string> l = new List<string>(); foreach (string f in Files()) { string[] r = Read(f); if (Util.Same(r[0], exe) && Util.Same(r[1], args)) l.Add(f); } return l; }
        /// <summary>The pins that start the same thing as a Start menu shortcut.</summary>
        public static List<string> Like(string lnk) { string t = Util.Same(Path.GetExtension(lnk), ".lnk") ? Shell.LinkTarget(lnk) : ""; if (t.Length > 0) return Matching(t, Shell.LinkArgs(lnk)); List<string> l = new List<string>(); foreach (string f in Files()) if (Util.Same(Path.GetFileName(f), Path.GetFileName(lnk))) l.Add(f); return l; }
        public static void Add(string exe, string args, string name)
        {
            string from = null; if (args.Length == 0) foreach (ProgramNode n in ProgramIndex.Flat) if (Util.Same(Path.GetExtension(n.Path), ".lnk") && Util.Same(Shell.LinkTarget(n.Path), exe) && Shell.LinkArgs(n.Path).Length == 0) { from = n.Path; break; } // its Start menu shortcut has the better name
            if (from != null) { AddLink(from); return; }
            try { Directory.CreateDirectory(Places.QuickLaunch); Shell.CreateLink(FileOps.Unique(Places.QuickLaunch, name, ".lnk"), exe, args, ""); } catch (IOException e) { Log.Error("Pin", e); } catch (UnauthorizedAccessException e) { Log.Error("Pin", e); } catch (COMException e) { Log.Error("Pin", e); } Show();
        }
        public static void AddLink(string lnk) { FolderMenu.Link(new string[] { lnk }, Places.QuickLaunch); Show(); }
        static void Show() { if (!Settings.ShowQuickLaunch) { Settings.ShowQuickLaunch = true; Settings.Save(); } }
        /// <summary>Our own icon for a pin, or null for the shortcut's.</summary>
        public static string Icon(string f)
        {
            if (f.EndsWith(".scf", StringComparison.OrdinalIgnoreCase)) return "desktop"; string[] r = Read(f); if (!Util.Same(r[0], Shell.Exe)) return null; return r[1] == "/control" ? "control" : r[1] == "/run" ? "run" : r[1] == "/explore" ? "folder" : r[1] == "/taskmgr" ? "taskmgr" : r[1] == "/notepad" ? "notepad" : r[1] == "/browse" ? "internet" : r[1] == "/sysinfo" ? "system" : null;
        }
    }

    internal class Taskbar : Form
    {
        class Zone { public Rectangle R; public string Kind; public object Data; public string Tip = ""; }
        readonly bool real; readonly List<Zone> zones = new List<Zone>(); readonly List<TaskWin> tasks = new List<TaskWin>(); Zone hot, down; readonly Hint tip;
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer(), hide = new System.Windows.Forms.Timer(), hover = new System.Windows.Forms.Timer(); int shellHook, ticks; bool registered, tucked, trayOpen, fullscreen; string clockText = "", dateText = ""; IntPtr activeWnd;
        List<string> quick = new List<string>(); FileSystemWatcher quickWatch; readonly List<IntPtr> minimised = new List<IntPtr>(); Hotkeys keys;
        public TrayHost Tray; public StartMenu Start; public DesktopForm Desktop; DateTime startClosed;
        readonly System.Windows.Forms.Timer rest = new System.Windows.Forms.Timer(), follow = new System.Windows.Forms.Timer(); PeekSheet sheet; PeekStrip strip; bool peeking;
        AddressBar address; WidgetsFlyout widgets; DateTime widgetsClosed;
        public Rectangle Home; public List<TaskWin> Tasks { get { return tasks; } }

        public Taskbar(bool isReal)
        {
            real = isReal; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = Settings.AlwaysOnTop; Text = "Taskbar"; AllowDrop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Start = new StartMenu(this); Start.VisibleChanged += delegate { if (!Start.Visible) startClosed = DateTime.Now; Invalidate(); };
            clock.Interval = 1000; clock.Tick += delegate { Tick(); }; hide.Interval = 120; hide.Tick += delegate { AutoHideTick(); }; rest.Interval = 380; rest.Tick += delegate { rest.Stop(); Rested(); }; follow.Tick += delegate { if (follow.Interval == 700) { follow.Interval = 3500; if (Settings.ScreensFollow && Setup.IsShell && XPerienceME.Glass.PaperStale) { try { XPerienceME.Glass.UsePaper(); } catch (System.Runtime.InteropServices.ExternalException x) { Log.Error("Wallpaper", x); } if (Desktop != null) Desktop.SettingsChanged(); paperVersion++; Invalidate(); } return; } follow.Stop(); Follow(); }; hover.Interval = 600; hover.Tick += delegate { hover.Stop(); if (hot != null && hot.Kind == "task") WindowList.Activate(((List<TaskWin>)hot.Data)[0].H); };
            address = new AddressBar(this); address.TabStop = address.Box.TabStop = false; address.Visible = false; Controls.Add(address); Weather.Changed += delegate { if (!IsDisposed) LayoutBar(); }; if (real) Load += delegate { Weather.Start(this); };
            tip = new Hint(this); LoadQuick(); Place();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE; return p; } }
        public int EdgeIndex { get { switch (Settings.TaskbarEdge.ToLowerInvariant()) { case "left": return 0; case "top": return 1; case "right": return 2; default: return 3; } } }
        static int Px { get { return Settings.TaskbarIconSize; } }
        bool Vert { get { return EdgeIndex == 0 || EdgeIndex == 2; } }
        int Thick { get { return Vert ? (Settings.ShowLabels ? Math.Max(140, Settings.TaskbarSize * 3) : Math.Max(56, Settings.TaskbarSize)) : Settings.TaskbarSize; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); if (!real) return;
            Native.MINIMIZEDMETRICS m = new Native.MINIMIZEDMETRICS(); m.cbSize = 20; Native.SpiMin(0x2B, 20, ref m, 0); m.iArrange = 8; Native.SpiMin(0x2C, 20, ref m, 0); // ARW_HIDE: required for shell hooks, hides minimised stubs
            Native.SetTaskmanWindow(Handle); shellHook = Native.RegisterWindowMessage("SHELLHOOK"); registered = Native.RegisterShellHookWindow(Handle); if (!registered) Log.Write("RegisterShellHookWindow failed; polling instead");
        }
        protected override void OnLoad(EventArgs e) { base.OnLoad(e); if (real) { SyncTasks(); keys = new Hotkeys(this); keys.Apply(); } Tick(); clock.Start(); Helper(); if (Settings.AutoHide && real) hide.Start(); }
        public void Shutdown() { if (keys != null) keys.Dispose(); if (registered) Native.DeregisterShellHookWindow(Handle); if (Tray != null) Tray.StopServices(); }

        // ---- the process that dresses and snaps other programs' windows ----
        Process helper; int helperStarts;
        void Helper()
        {
            if (!real) return; bool want = Setup.IsShell && (Settings.MatchWindows || Settings.SnapWindows), alive = helper != null && !helper.HasExited; if (!Settings.MatchWindows && !alive) Skin.Restore(); if (!want || alive) return; if (helperStarts >= 5) return; helperStarts++;
            try { using (Process me = Process.GetCurrentProcess()) { ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath, "/frames " + me.Id); i.UseShellExecute = false; helper = Process.Start(i); } } catch (System.ComponentModel.Win32Exception e) { Log.Error("Window helper", e); }
        }

        // ---- position ----
        public void Place()
        {
            Rectangle s = real ? Util.Primary : new Rectangle(0, 0, 1280, 800); screen = Util.Primary; int t = Thick;
            switch (EdgeIndex) { case 0: Home = new Rectangle(s.X, s.Y, t, s.Height); break; case 1: Home = new Rectangle(s.X, s.Y, s.Width, t); break; case 2: Home = new Rectangle(s.Right - t, s.Y, t, s.Height); break; default: Home = new Rectangle(s.X, s.Bottom - t, s.Width, t); break; }
            tucked = false; Bounds = Home; double op = Settings.TaskbarOpacity / 100.0; if (Opacity != op) Opacity = op; TopMost = Settings.AlwaysOnTop && !fullscreen; if (Tray != null) Native.SetWindowPos(Tray.Handle, IntPtr.Zero, Home.X, Home.Y, Home.Width, Home.Height, 0x14); LayoutBar();
        }
        Rectangle screen;
        public void UpdateWorkArea() { if (!real || Tray == null) return; Native.RECT r = new Native.RECT(Tray.RemainingAll()); if (Screen.PrimaryScreen.WorkingArea != r.ToRectangle()) Native.SpiRect(0x2F, 0, ref r, 2); }
        void AutoHideTick()
        {
            if (!Settings.AutoHide) { hide.Stop(); return; } bool over = (tucked ? Edge(3) : Rectangle.Inflate(Home, 4, 4)).Contains(Cursor.Position), keep = over || Start.Visible || Form.ActiveForm is Flyout || ToolMenuOpen || address.ContainsFocus;
            if (keep == tucked) { tucked = !keep; Bounds = tucked ? Edge(2) : Home; if (!tucked) { if (TopMost) Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); LayoutBar(); } }
        }
        bool ToolMenuOpen; Rectangle Edge(int n) { switch (EdgeIndex) { case 0: return new Rectangle(Home.X, Home.Y, n, Home.Height); case 1: return new Rectangle(Home.X, Home.Y, Home.Width, n); case 2: return new Rectangle(Home.Right - n, Home.Y, n, Home.Height); default: return new Rectangle(Home.X, Home.Bottom - n, Home.Width, n); } }
        public Point PopupAt(Size z, Rectangle anchor)
        {
            Rectangle s = real ? Util.Primary : Screen.PrimaryScreen.WorkingArea; int x, y; const int gap = 6;
            if (Vert) { x = EdgeIndex == 0 ? Home.Right + gap : Home.Left - z.Width - gap; y = anchor.Y; } else { x = anchor.X; y = EdgeIndex == 1 ? Home.Bottom + gap : Home.Top - z.Height - gap; }
            return new Point(Util.Clamp(x, s.X + gap, Math.Max(s.X + gap, s.Right - z.Width - gap)), Util.Clamp(y, s.Y + gap, Math.Max(s.Y + gap, s.Bottom - z.Height - gap)));
        }
        public void Reload() { Settings.Load(); Theme.Apply(); SettingsChanged(); if (Desktop != null) Desktop.SettingsChanged(); }
        public void SettingsChanged() { paperVersion++; if (real) { follow.Stop(); follow.Interval = 700; follow.Start(); } Helper(); address.OnTheme(); LoadQuick(); Place(); Weather.Check(false); UpdateWorkArea(); if (keys != null) keys.Apply(); if (Settings.AutoHide && real) hide.Start(); Tick(); Start.Restyle(); Invalidate(); }

        // ---- layout ----
        void Add(string kind, Rectangle r, object data, string t) { Zone z = new Zone(); z.Kind = kind; z.R = r; z.Data = data; z.Tip = t; zones.Add(z); }
        List<List<TaskWin>> Grouped(bool on)
        {
            List<List<TaskWin>> g = new List<List<TaskWin>>(); foreach (TaskWin t in tasks) { TaskWin me = t; List<TaskWin> l = on ? g.Find(delegate(List<TaskWin> x) { return x[0].App == me.App; }) : null; if (l == null) { l = new List<TaskWin>(); g.Add(l); } l.Add(t); } return g;
        }
        Font StartFont { get { return new Font(Theme.Font.FontFamily, Math.Min(15f, Settings.TaskbarSize * 0.24f), FontStyle.Bold); } }
        public void LayoutBar()
        {
            string hk = hot == null ? null : hot.Kind; Rectangle hr = hot == null ? Rectangle.Empty : hot.R; zones.Clear(); if (tucked) return; int W = Home.Width, H = Home.Height, sw = 0;
            if (Settings.ShowStartText && Settings.StartText.Length > 0) using (Font f = StartFont) sw = TextRenderer.MeasureText(Settings.StartText, f).Width + 2;
            List<TrayIcon> vis = new List<TrayIcon>(); int hidden = 0;
            if (Tray != null) { List<string> hid = Settings.List(Settings.HiddenTrayIcons); int shown = 0; for (int k = Tray.Icons.Count - 1; k >= 0; k--) { TrayIcon i = Tray.Icons[k]; if (i.Hidden || i.Picture == null || TrayArt.Spare(i)) continue; bool h = hid.Contains(i.Key) || (Settings.HideTrayOverflow && shown >= Settings.TrayVisibleIcons); if (h) hidden++; else shown++; if (!h || trayOpen) vis.Insert(0, i); } }
            Size ct = Size.Empty; if (Settings.ShowClock) { ct = TextRenderer.MeasureText(clockText.Length == 0 ? "00:00" : clockText, Theme.Font); Size d = TextRenderer.MeasureText(dateText, Theme.Font); if (Settings.ShowDate) ct = new Size(Math.Max(ct.Width, d.Width), ct.Height); }
            List<FolderBar> bars = Bars(); Rectangle box = Rectangle.Empty;
            if (Vert)
            {
                int y = 0, b = H; int sh = Math.Max(40, Settings.TaskbarSize); Add("start", new Rectangle(4, 4, W - 8, sh - 4), null, "Start"); y = sh + 6;
                if (Settings.ShowQuickLaunch) { int x = 6; foreach (string q in quick) { if (x + 28 > W - 2) { x = 6; y += 28; } Add("quick", new Rectangle(x, y, 28, 28), q, Path.GetFileNameWithoutExtension(q)); x += 28; } if (quick.Count > 0) y += 34; }
                if (Settings.ShowDesktopButton) { b -= 8; Add("desktop", new Rectangle(0, b, W, 8), null, "Show desktop"); }
                if (Settings.ShowClock) { int ch = Theme.Font.Height * 2 + 10; b -= ch; Add("clock", new Rectangle(2, b, W - 4, ch), null, DateTime.Now.ToLongDateString()); }
                int cells = vis.Count + (hidden > 0 ? 1 : 0) + (Settings.ShowVolume ? 1 : 0), per = Math.Max(1, (W - 8) / 24), rows = (cells + per - 1) / per; b -= rows * 24 + 4; int n = 0;
                if (hidden > 0) { Add("chevron", new Rectangle(4, b, 24, 24), null, trayOpen ? "Hide" : "Show hidden icons"); n++; } foreach (TrayIcon i in vis) { Add("tray", new Rectangle(4 + n % per * 24, b + n / per * 24, 24, 24), i, i.Tip); n++; } if (Settings.ShowVolume) Add("volume", new Rectangle(4 + n % per * 24, b + n / per * 24, 24, 24), null, "Volume");
                if (Settings.ShowWidgets) { int wh = Weather.Now != null && W < 100 ? Px + Theme.Font.Height + 10 : 38; b -= wh + 2; Add("widgets", new Rectangle(4, b, W - 8, wh), null, WidgetTip); } for (int k = bars.Count - 1; k >= 0; k--) { b -= 30; Add("folder", new Rectangle(4, b, W - 8, 28), bars[k], bars[k].Name); } if (Settings.ShowAddressBar) { b -= 34; if (W >= 120) box = new Rectangle(5, b + 2, W - 10, 28); else Add("address", new Rectangle(4, b, W - 8, 32), null, "Address"); }
                int room = b - y - 6, bh = 34; List<List<TaskWin>> g = Grouped(false); if (Settings.GroupTasks && g.Count * bh > room) g = Grouped(true); if (g.Count > 0) bh = Math.Max(18, Math.Min(bh, room / g.Count)); foreach (List<TaskWin> l in g) { Add("task", new Rectangle(4, y, W - 8, bh - 3), l, TaskTip(l)); y += bh; }
            }
            else
            {
                int st = sw > 0 ? Px + sw + 28 : H - 4, qw = Px + 16, x = 4, r = W, right;
                if (Settings.ShowDesktopButton) { r -= 9; Add("desktop", new Rectangle(r, 0, 9, H), null, "Show desktop"); }
                if (Settings.ShowClock) { r -= ct.Width + 14; Add("clock", new Rectangle(r, 3, ct.Width + 12, H - 6), null, DateTime.Now.ToLongDateString()); } if (Settings.ShowVolume) { r -= 26; Add("volume", new Rectangle(r, (H - 26) / 2, 26, 26), null, "Volume"); }
                for (int k = vis.Count - 1; k >= 0; k--) { r -= 24; Add("tray", new Rectangle(r, (H - 26) / 2, 24, 26), vis[k], vis[k].Tip); } if (hidden > 0) { r -= 22; Add("chevron", new Rectangle(r, (H - 26) / 2, 22, 26), null, trayOpen ? "Hide" : "Show hidden icons"); }
                int left = 4; if (Settings.ShowWidgets) { int ww = WidgetWidth; if (Settings.CenterTasks) { Add("widgets", new Rectangle(4, 4, ww, H - 8), null, WidgetTip); left += ww + 4; } else { r -= ww + 4; Add("widgets", new Rectangle(r, 4, ww, H - 8), null, WidgetTip); } } x = left;
                bool tight = W < 900; for (int k = bars.Count - 1; k >= 0; k--) { int fw = tight ? 34 : Math.Min(150, TextRenderer.MeasureText(bars[k].Name, Theme.Font).Width + 36); r -= fw + 2; Add("folder", new Rectangle(r, 4, fw, H - 8), bars[k], bars[k].Name); } if (Settings.ShowAddressBar) { int aw = Util.Clamp(W / 6, 120, 220), ah = Math.Min(30, H - 6); r -= aw + 8; box = new Rectangle(r, (H - ah) / 2, aw, ah); }
                right = r - 10; int fix = st + 4 + (Settings.ShowQuickLaunch && quick.Count > 0 ? quick.Count * qw + 6 : 0), room = right - x - fix, pref = Settings.ShowLabels ? 176 : H; List<List<TaskWin>> g = Grouped(false); if (Settings.GroupTasks && g.Count > 0 && (!Settings.ShowLabels || room / g.Count < Math.Min(pref, 100))) g = Grouped(true);
                // Without labels a pinned program and its windows share one place, as on newer Windows.
                Dictionary<string, List<List<TaskWin>>> open = new Dictionary<string, List<List<TaskWin>>>(); List<List<TaskWin>> loose = new List<List<TaskWin>>(g);
                if (!Settings.ShowLabels && Settings.ShowQuickLaunch) foreach (string q in quick) { string me = q; List<List<TaskWin>> its = loose.FindAll(delegate(List<TaskWin> l) { return Pins.Starts(me, l[0]); }); if (its.Count == 0) continue; open[q] = its; foreach (List<TaskWin> l in its) loose.Remove(l); fix -= qw; room += qw; }
                int bw = g.Count == 0 ? 0 : Math.Max(24, Math.Min(pref, room / g.Count)); if (Settings.CenterTasks) x = Math.Max(x, Math.Min((W - fix - bw * g.Count) / 2, right - fix - bw * g.Count));
                Add("start", new Rectangle(x, 4, st, H - 8), null, "Start"); x += st + 4; if (Settings.ShowQuickLaunch && quick.Count > 0) { foreach (string q in quick) { if (open.ContainsKey(q)) { foreach (List<TaskWin> l in open[q]) { Add("task", new Rectangle(x, 4, bw - 3, H - 8), l, TaskTip(l)); x += bw; } continue; } Add("quick", new Rectangle(x, 4, qw - 2, H - 8), q, Path.GetFileNameWithoutExtension(q)); x += qw; } x += 6; }
                foreach (List<TaskWin> l in loose) { Add("task", new Rectangle(x, 4, bw - 3, H - 8), l, TaskTip(l)); x += bw; }
            }
            if (!box.IsEmpty) address.Bounds = box; address.Visible = !box.IsEmpty;
            hot = zones.Find(delegate(Zone z) { return z.Kind == hk && z.R == hr; }); Invalidate();
        }
        // ---- toolbars and widgets ----
        class FolderBar { public string Dir, Name, Icon; }
        List<FolderBar> Bars()
        {
            List<FolderBar> l = new List<FolderBar>(); if (Settings.ShowLinksBar) { FolderBar b = new FolderBar(); b.Name = "Links"; b.Dir = LinksDir; b.Icon = "internet"; l.Add(b); }
            foreach (string d in Settings.List(Settings.FolderBars)) { FolderBar b = new FolderBar(); b.Dir = d; b.Name = Util.Same(d, Places.DesktopDir) ? "Desktop" : Path.GetFileName(d.TrimEnd('\\')); if (b.Name.Length == 0) b.Name = d; b.Icon = Util.Same(d, Places.DesktopDir) ? "desktop" : Ico.ForPath(d, true) ?? "folder"; l.Add(b); } return l;
        }
        static string LinksDir { get { return Path.Combine(Places.Favorites, "Links"); } }
        string WidgetTip { get { return Weather.Now == null ? "Widgets" : Settings.WeatherPlace + ": " + Weather.Degrees(Weather.Now.Temp) + ", " + Weather.Words(Weather.Now.Code, Weather.Now.Day); } }
        int WidgetWidth { get { if (Weather.Now == null) return Px + 18; string w = Weather.Words(Weather.Now.Code, Weather.Now.Day); return Px + 24 + Math.Max(TextRenderer.MeasureText(Weather.Degrees(Weather.Now.Temp), Theme.Font).Width, Settings.TaskbarSize < 38 ? 0 : TextRenderer.MeasureText(w, Theme.Font).Width); } }
        void PaintWidget(Graphics g, Rectangle r)
        {
            Forecast f = Weather.Now; if (f == null) { Rectangle q = new Rectangle(r.X + (r.Width - Px) / 2, r.Y + (r.Height - Px) / 2, Px, Px); g.DrawImage(Ico.Get(Weather.Chosen ? "w-partly" : "widgets", Px), q); return; }
            if (Vert && Width < 100) { g.DrawImage(Ico.Get(Weather.Icon(f.Code, f.Day), Px), new Rectangle(r.X + (r.Width - Px) / 2, r.Y + 4, Px, Px)); Theme.Draw(g, Weather.Degrees(f.Temp), Theme.Font, new Rectangle(r.X, r.Y + Px + 5, r.Width, Theme.Font.Height), Theme.BarText, Theme.Center); return; }
            int x = r.X + 7, tx = x + Px + 5, fh = Theme.Font.Height; g.DrawImage(Ico.Get(Weather.Icon(f.Code, f.Day), Px), new Rectangle(x, r.Y + (r.Height - Px) / 2, Px, Px)); Rectangle t = new Rectangle(tx, r.Y, r.Right - tx, r.Height);
            if (r.Height < fh * 2 - 2) { Theme.Draw(g, Weather.Degrees(f.Temp), Theme.Font, t, Theme.BarText, Theme.Left); return; } t.Y += (r.Height - fh * 2) / 2; t.Height = fh; Theme.Draw(g, Weather.Degrees(f.Temp), Theme.Font, t, Theme.BarText, Theme.Left); t.Y += fh; Theme.Draw(g, Weather.Words(f.Code, f.Day), Theme.Font, t, Theme.Mix(Theme.BarText, Theme.Bar, .3), Theme.Left);
        }
        public void ToggleWidgets()
        {
            if (widgets != null && !widgets.IsDisposed) { widgets.Close(); return; } if ((DateTime.Now - widgetsClosed).TotalMilliseconds < 250) return; if (tucked) { tucked = false; Bounds = Home; LayoutBar(); }
            Zone z = zones.Find(delegate(Zone x) { return x.Kind == "widgets"; }); widgets = new WidgetsFlyout(); widgets.FormClosed += delegate { widgets = null; widgetsClosed = DateTime.Now; }; widgets.ShowAt(this, RectangleToScreen(z == null ? new Rectangle(4, 4, 40, 40) : z.R));
        }
        void OpenBar(FolderBar b, Rectangle anchor)
        {
            if (b.Name == "Links" && !Directory.Exists(b.Dir)) Directory.CreateDirectory(b.Dir); ContextMenuStrip m = FolderMenu.Build(b.Dir, this); Popup(m, PopupAt(m.PreferredSize, anchor));
        }
        void AddBar() { using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = "Choose a folder to show as a toolbar."; if (d.ShowDialog() == DialogResult.OK) SetBar(d.SelectedPath, true); } }
        static void SetBar(string dir, bool on) { List<string> l = Settings.List(Settings.FolderBars); l.RemoveAll(delegate(string s) { return Util.Same(s, dir); }); if (on) l.Add(dir); Settings.FolderBars = Settings.Join(l); Settings.Save(); }
        static string TaskTip(List<TaskWin> l) { return l.Count == 1 ? l[0].Title : l.Count + " windows"; }

        // ---- painting ----
        Bitmap glass; string glassKey;
        /// <summary>Paints the bar's own background inside a control that sits on it.</summary>
        public void PaintBack(Graphics g, Point at, Rectangle clip) { if (glass != null && Settings.Glass) g.DrawImage(glass, clip, new Rectangle(at.X + clip.X, at.Y + clip.Y, clip.Width, clip.Height), GraphicsUnit.Pixel); else using (SolidBrush b = new SolidBrush(Theme.Bar)) g.FillRectangle(b, clip); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!Settings.Glass) { using (SolidBrush b = new SolidBrush(Theme.Bar)) e.Graphics.FillRectangle(b, ClientRectangle); return; }
            string k = Home + Settings.TaskbarColor + Settings.GlassStrength + "|" + Wallpaper.Current + paperVersion; if (k != glassKey || glass == null) { if (glass != null) glass.Dispose(); glass = XPerienceME.Glass.Under(Home, Theme.Bar, XPerienceME.Glass.Alpha); glassKey = k; } e.Graphics.DrawImage(glass, new Rectangle(Point.Empty, glass.Size));
        }
        int paperVersion;
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Color line = Theme.Mix(Theme.Bar, Theme.BarText, .14); Rectangle inner = EdgeIndex == 3 ? new Rectangle(0, 0, Width, 1) : EdgeIndex == 1 ? new Rectangle(0, Height - 1, Width, 1) : EdgeIndex == 0 ? new Rectangle(Width - 1, 0, 1, Height) : new Rectangle(0, 0, 1, Height); using (SolidBrush b = new SolidBrush(line)) g.FillRectangle(b, inner);
            foreach (Zone z in zones)
            {
                bool h = z == hot, d = z == down; Rectangle r = z.R; int rad = Theme.Radius(7);
                switch (z.Kind)
                {
                    case "start":
                        bool words = Settings.ShowStartText && Settings.StartText.Length > 0; if (Start.Visible || d || h) Theme.Fill(g, Start.Visible || d ? Theme.BarActive : Theme.BarHover, r, rad); Rectangle si = new Rectangle(words ? r.X + 10 : r.X + (r.Width - Px) / 2, r.Y + (r.Height - Px) / 2, Px, Px);
                        Image sp = StartPicture(); if (sp != null) g.DrawImage(sp, si); else Ico.DrawGlyph(g, "tiles", si, Px, Theme.StartBtn);
                        if (words) using (Font f = StartFont) Theme.Draw(g, Settings.StartText, f, new Rectangle(si.Right + 6, r.Y, r.Right - si.Right - 8, r.Height), Theme.BarText, Theme.Left & ~TextFormatFlags.EndEllipsis);
                        break;
                    case "quick": if (h) Theme.Fill(g, Theme.BarHover, r, rad); string q = (string)z.Data; int qp = Math.Min(Px, r.Width - 4); string own = Pins.Icon(q); Image qi = own != null ? Ico.Get(own, qp) : IconLoader.Request(q, false, qp, false, this, delegate { Invalidate(); }); g.DrawImage(qi, r.X + (r.Width - qp) / 2, r.Y + (r.Height - qp) / 2, qp, qp); break;
                    case "task": PaintTask(g, z, h, rad); break;
                    case "tray": if (h) Theme.Fill(g, Theme.BarHover, r, rad); TrayArt.Draw(g, (TrayIcon)z.Data, r); break;
                    case "volume": if (h) Theme.Fill(g, Theme.BarHover, r, rad); Ico.DrawGlyph(g, Mixer.Muted ? "mute" : "volume", r, 18, Theme.BarText); break;
                    case "widgets": if (h || widgets != null) Theme.Fill(g, widgets != null ? Theme.BarActive : Theme.BarHover, r, rad); PaintWidget(g, r); break;
                    case "address": if (h) Theme.Fill(g, Theme.BarHover, r, rad); Ico.DrawGlyph(g, "search", r, 18, Theme.BarText); break;
                    case "folder": if (h) Theme.Fill(g, Theme.BarHover, r, rad); FolderBar fb = (FolderBar)z.Data; bool named = r.Width > 60; g.DrawImage(Ico.Get(fb.Icon, 16), named ? r.X + 8 : r.X + (r.Width - 16) / 2, r.Y + (r.Height - 16) / 2, 16, 16); if (named) Theme.Draw(g, fb.Name, Theme.Font, new Rectangle(r.X + 27, r.Y, r.Width - 30, r.Height), Theme.BarText, Theme.Left); break;
                    case "chevron": if (h) Theme.Fill(g, Theme.BarHover, r, rad); Ico.DrawGlyph(g, trayOpen ? "right" : "left", r, 14, Theme.BarText); break;
                    case "desktop": if (h) using (SolidBrush b = new SolidBrush(Theme.BarActive)) g.FillRectangle(b, r); using (SolidBrush b = new SolidBrush(line)) g.FillRectangle(b, Vert ? new Rectangle(r.X + 6, r.Y, r.Width - 12, 1) : new Rectangle(r.X, r.Y + 8, 1, r.Height - 16)); break;
                    case "clock":
                        if (h) Theme.Fill(g, Theme.BarHover, r, rad); int fh = Theme.Font.Height; bool two = Settings.ShowDate && r.Height >= fh * 2 - 2; TextFormatFlags cf = Theme.Center & ~TextFormatFlags.EndEllipsis;
                        string date = dateText; Font cfn = Theme.Font; if (Vert && Math.Max(TextRenderer.MeasureText(clockText, cfn).Width, TextRenderer.MeasureText(date, cfn).Width) > r.Width) { cfn = Theme.Small; date = DateTime.Now.ToString(System.Text.RegularExpressions.Regex.Replace(System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern, "^y+[^dM]*|[^dM]*y+.*$", "").PadLeft(3)).Trim(); }
                        if (two) { int y = r.Y + (r.Height - fh * 2) / 2; Theme.Draw(g, clockText, cfn, new Rectangle(r.X, y, r.Width, fh), Theme.BarText, cf); Theme.Draw(g, date, cfn, new Rectangle(r.X, y + fh, r.Width, fh), Theme.BarText, cf); } else Theme.Draw(g, clockText, Theme.Font, r, Theme.BarText, cf); break;
                }
            }
        }
        Image startPic; string startPicPath;
        Image StartPicture()
        {
            if (startPicPath == Settings.StartImage) return startPic; startPicPath = Settings.StartImage; startPic = null; if (startPicPath.Length > 0 && File.Exists(startPicPath)) try { using (Image i = Image.FromFile(startPicPath)) startPic = Ico.Resize(i, 48, 48); } catch (OutOfMemoryException) { Log.Write("Start image unreadable"); } return startPic;
        }
        void PaintTask(Graphics g, Zone z, bool h, int rad)
        {
            List<TaskWin> l = (List<TaskWin>)z.Data; Rectangle r = z.R; bool act = false, flash = false; foreach (TaskWin t in l) { act |= t.H == activeWnd; flash |= t.Flash; }
            Color back = flash ? Color.FromArgb(232, 126, 32) : act ? Theme.BarActive : h ? Theme.BarHover : Theme.Bar, fg = Theme.On(back); if (flash || act || h) Theme.Fill(g, back, r, rad); Color mark = flash ? fg : act ? Theme.StartBtn : Theme.Mix(Theme.Bar, Theme.BarText, .5); int mw = act ? 16 : 6;
            if (Vert) Theme.Fill(g, mark, new Rectangle(EdgeIndex == 0 ? r.X : r.Right - 3, r.Y + (r.Height - mw) / 2, 3, mw), 1); else Theme.Fill(g, mark, new Rectangle(r.X + (r.Width - mw) / 2, r.Bottom - 3, mw, 3), 1);
            bool label = Settings.ShowLabels && r.Width > 50; int px = Math.Min(Px, r.Height - 6); Image i = l[0].Picture ?? Ico.Get("programs", px); int ix = label ? r.X + 8 : r.X + (r.Width - px) / 2; g.DrawImage(i, new Rectangle(ix, r.Y + (r.Height - px) / 2 - (label || Vert ? 0 : 1), px, px));
            if (label) Theme.Draw(g, l.Count == 1 ? l[0].Title : l[0].App, Theme.Font, new Rectangle(ix + px + 6, r.Y, r.Width - px - 18 - (l.Count > 1 ? 22 : 0), r.Height), fg, Theme.Left);
            if (l.Count > 1) { Rectangle c = new Rectangle(r.Right - 20, label ? r.Y + (r.Height - 16) / 2 : r.Y + 2, 16, 16); Theme.Fill(g, Theme.Accent, c, 8); Theme.Draw(g, l.Count.ToString(), Theme.Small, c, Theme.OnAccent, Theme.Center); }
        }

        // ---- windows ----
        void SyncTasks()
        {
            List<IntPtr> now = WindowList.All(); bool ch = tasks.RemoveAll(delegate(TaskWin t) { return !now.Contains(t.H); }) > 0;
            foreach (IntPtr h in now) { IntPtr w = h; TaskWin t = tasks.Find(delegate(TaskWin x) { return x.H == w; }); if (t == null) { t = new TaskWin(); t.H = h; t.App = WindowList.AppOf(h); t.Exe = Pins.Program(h, out t.Args); t.Px = Px; t.Picture = WindowList.Sized(h, Px); tasks.Add(t); ch = true; } if (t.Px != Px || t.Picture == null) { t.Px = Px; t.Picture = WindowList.Sized(h, Px); ch = true; } string s = Native.WindowText(h); if (s != t.Title) { t.Title = s; ch = true; } }
            if (ch) LayoutBar();
        }
        void OnFocused(IntPtr h) { if (WindowList.Wanted(h)) { activeWnd = h; TaskWin t = tasks.Find(delegate(TaskWin x) { return x.H == h; }); if (t != null) t.Flash = false; } else if (h != Handle) activeWnd = IntPtr.Zero; Invalidate(); }
        void OnShellHook(int code, IntPtr h)
        {
            if (code == 1 || code == 2 || code == 4 || code == 0x8004) { SyncTasks(); if (code == 4 || code == 0x8004) OnFocused(h); } else if (code == 6 || code == 0x8006) { TaskWin t = tasks.Find(delegate(TaskWin x) { return x.H == h; }); if (t != null) { t.Title = Native.WindowText(h); t.Px = Px; t.Picture = WindowList.Sized(h, Px) ?? t.Picture; if (code == 0x8006) t.Flash = true; LayoutBar(); } else SyncTasks(); }
            else if (code == 12) { int c = ((int)h >> 16) & 0xFFF; if (c == 8) { Mixer.Muted = !Mixer.Muted; Invalidate(); } else if (c == 9 || c == 10) { Mixer.Volume += c == 9 ? -4 : 4; Invalidate(); } }
        }
        void Tick()
        {
            DateTime n = DateTime.Now; string t = n.ToString(Settings.ShowSeconds ? "T" : "t"), d = n.ToShortDateString(); if (t != clockText || d != dateText) { bool grow = t.Length != clockText.Length || d.Length != dateText.Length; clockText = t; dateText = d; if (grow) LayoutBar(); else Invalidate(); }
            if (!real) return; LockScreen.Listen(Handle); Reminders.Check(); if (!tucked && !Home.IsEmpty && screen != Util.Primary) { Place(); UpdateWorkArea(); } SyncTasks(); if (++ticks % 5 == 0) { if (Tray != null) Tray.Sweep(); Helper(); WindowPicture.Forget(); } IntPtr f = Native.GetForegroundWindow(); if (f != IntPtr.Zero && f != activeWnd) OnFocused(f);
            if (Settings.WindowPreviews && ticks > 6 && ticks % 2 == 0 && f != IntPtr.Zero && WindowList.Wanted(f) && (sheet == null || !sheet.Visible) && !Start.Visible && !ToolMenuOpen) WindowPicture.Remember(f);
            // Step aside for full-screen programs, come back afterwards.
            Native.RECT r; bool fs = f != IntPtr.Zero && (Desktop == null || f != Desktop.Handle) && f != Handle && WindowList.Wanted(f) && (Native.GetWindowLong(f, Native.GWL_STYLE) & 0xC00000) != 0xC00000 && Native.GetWindowRect(f, out r) && r.ToRectangle().Contains(Util.Primary);
            if (fs != fullscreen) { fullscreen = fs; TopMost = Settings.AlwaysOnTop && !fs; if (fs) Native.SetWindowPos(Handle, Native.HWND_BOTTOM, 0, 0, 0, 0, 0x13); }
        }
        public void ToggleDesktop()
        {
            if (minimised.Count > 0) { for (int i = minimised.Count - 1; i >= 0; i--) if (Native.IsWindow(minimised[i]) && Native.IsIconic(minimised[i])) Native.ShowWindowAsync(minimised[i], 9); minimised.Clear(); return; } MinimiseAll();
        }
        public void MinimiseAll() { minimised.Clear(); foreach (IntPtr h in WindowList.All()) if (!Native.IsIconic(h)) { minimised.Add(h); Native.ShowWindowAsync(h, 6); } if (Desktop != null) { Native.SetForegroundWindow(Desktop.Handle); Desktop.Icons.Focus(); } }
        public void RestoreAll() { if (minimised.Count > 0) ToggleDesktop(); }

        // ---- quick launch ----
        void LoadQuick()
        {
            quick.Clear(); Pins.Forget(); if (!real) return; string d = Places.QuickLaunch; if (!Directory.Exists(d)) return;
            foreach (string f in Directory.GetFiles(d)) if (!Util.Same(Path.GetFileName(f), "desktop.ini")) quick.Add(f); Dictionary<string, DateTime> born = new Dictionary<string, DateTime>(); foreach (string f in quick) born[f] = File.GetCreationTimeUtc(f); quick.Sort(delegate(string a, string b) { int c = born[a].CompareTo(born[b]); return c != 0 ? c : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase); }); // new pins go last
            if (quickWatch == null) { quickWatch = new FileSystemWatcher(d); quickWatch.SynchronizingObject = this; FileSystemEventHandler h = delegate { LoadQuick(); LayoutBar(); }; quickWatch.Created += h; quickWatch.Deleted += h; quickWatch.Renamed += delegate { LoadQuick(); LayoutBar(); }; if (IsHandleCreated) quickWatch.EnableRaisingEvents = true; else Load += delegate { quickWatch.EnableRaisingEvents = true; }; }
        }
        protected override void OnDragOver(DragEventArgs e) { base.OnDragOver(e); Hot(PointToClient(new Point(e.X, e.Y))); e.Effect = hot != null && hot.Kind == "task" ? DragDropEffects.None : e.Data.GetDataPresent(DataFormats.FileDrop) && (hot == null || hot.Kind == "quick" || hot.Kind == "folder") ? e.AllowedEffect & (DragDropEffects.Link | DragDropEffects.Copy) : DragDropEffects.None; }
        protected override void OnDragLeave(EventArgs e) { hover.Stop(); Hot(new Point(-1, -1)); base.OnDragLeave(e); }
        protected override void OnDragDrop(DragEventArgs e)
        {
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; FolderMenu.Link(f, hot != null && hot.Kind == "folder" ? ((FolderBar)hot.Data).Dir : Places.QuickLaunch); LoadQuick(); LayoutBar();
        }

        // ---- peek ----
        bool Quiet { get { return !real || tucked || Start.Visible || ToolMenuOpen || Form.ActiveForm is Flyout || MouseButtons != MouseButtons.None; } }
        void Rested()
        {
            if (hot == null || Quiet) return; if (sheet == null) { sheet = new PeekSheet(); strip = new PeekStrip(this, sheet); }
            if (hot.Kind == "task" && Settings.WindowPreviews) strip.Open((List<TaskWin>)hot.Data, RectangleToScreen(hot.R)); else if (hot.Kind == "desktop" && Settings.PeekWindows && tasks.Exists(delegate(TaskWin t) { return !Native.IsIconic(t.H); })) { peeking = true; tip.Say("", Rectangle.Empty); sheet.Reveal(Desktop, Home, IntPtr.Zero, IntPtr.Zero); }
        }
        void EndPeek(bool now) { rest.Stop(); if (sheet == null) return; if (now) { strip.Dismiss(); sheet.Gone(); } else if (peeking) sheet.Cease(); peeking = false; }
        /// <summary>Redraws the logon and boot screens in the new colours, in a process of its own and only once the changes have settled.</summary>
        void Follow()
        {
            try { if (!Settings.ScreensFollow || !Setup.IsShell || !Screens.Stale) return; ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath, "/screens refresh"); i.UseShellExecute = false; using (Process p = Process.Start(i)) p.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (System.ComponentModel.Win32Exception e) { Log.Error("Screen refresh", e); } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { }
        }

        // ---- mouse ----
        void Hot(Point p) { Zone z = zones.Find(delegate(Zone x) { return x.R.Contains(p); }); if (z == hot) return; hot = z; hover.Stop(); EndPeek(false); if (z != null && (z.Kind == "task" || z.Kind == "desktop")) rest.Start(); if (z != null && z.Kind == "task" && MouseButtons == MouseButtons.Left && down == null) hover.Start(); if (z == null || z.Kind == "task" && Settings.WindowPreviews || Quiet) tip.Say("", Rectangle.Empty); else tip.Say(z.Tip.Length == 0 && z.Data is TrayIcon ? ((TrayIcon)z.Data).Key.Split(':')[0] : z.Tip, RectangleToScreen(z.R)); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { Hot(e.Location); if (hot != null && hot.Kind == "tray") Tray.Mouse((TrayIcon)hot.Data, 0x200); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot(new Point(-1, -1)); base.OnMouseLeave(e); }
        static int Code(MouseButtons b, int dn) { return b == MouseButtons.Left ? 0x201 + dn : b == MouseButtons.Right ? 0x204 + dn : 0x207 + dn; }
        protected override void OnMouseDown(MouseEventArgs e)
        { tip.Say("", Rectangle.Empty);
            EndPeek(true); Hot(e.Location); rest.Stop(); down = hot; Invalidate(); if (hot == null) return;
            if (hot.Kind == "tray") { if (e.Clicks < 2) Tray.Mouse((TrayIcon)hot.Data, Code(e.Button, 0)); else Tray.Mouse((TrayIcon)hot.Data, Code(e.Button, 2)); } else if (hot.Kind == "start" && e.Button == MouseButtons.Left) ToggleStart();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            Zone d = down; down = null; Invalidate(); Hot(e.Location); Point at = PointToScreen(e.Location); if (hot == null) { if (e.Button == MouseButtons.Right) BarMenu(at); return; }
            if (hot.Kind == "tray") { Tray.Mouse((TrayIcon)hot.Data, Code(e.Button, 1)); return; } if (d == null || d.Kind != hot.Kind || d.R != hot.R) return; Rectangle anchor = RectangleToScreen(hot.R);
            if (hot.Kind == "task") { TaskClick((List<TaskWin>)hot.Data, e.Button, at); return; }
            if (e.Button == MouseButtons.Right)
            {
                if (hot.Kind == "folder") { FolderBar b = (FolderBar)hot.Data; ContextMenuStrip s = Ui.Menu(); Ui.Item(s.Items, "Open folder", "open", delegate { Directory.CreateDirectory(b.Dir); Shell.Explore(b.Dir); }); Ui.Item(s.Items, "Close toolbar", "close", delegate { if (b.Name == "Links" && Util.Same(b.Dir, LinksDir)) { Settings.ShowLinksBar = false; Settings.Save(); } else SetBar(b.Dir, false); }); Popup(s, at); return; }
                if (hot.Kind == "widgets") { ContextMenuStrip s = Ui.Menu(); if (Weather.Chosen) Ui.Item(s.Items, "Full forecast", "open", delegate { Shell.Tool("/forecast"); }); Ui.Item(s.Items, "Choose a place...", "home", delegate { Shell.Tool("/weather"); }); Ui.Item(s.Items, "Refresh", "refresh", delegate { Weather.Check(true); }).Enabled = Weather.Chosen; Ui.Sep(s.Items); Ui.Item(s.Items, "Hide widgets", "close", delegate { Settings.ShowWidgets = false; Settings.Save(); }); Ui.Item(s.Items, "Widget settings", "gear", delegate { Shell.Tool("/control widgets"); }); Popup(s, at); return; }
                if (hot.Kind == "quick") { PinMenu((string)hot.Data, at); return; }
                if (hot.Kind == "start") { ContextMenuStrip s = Ui.Menu(); Ui.Item(s.Items, "Open", "open", delegate { Shell.Explore(Places.StartMenu); }); Ui.Item(s.Items, "Open All Users", "user", delegate { Shell.Explore(Places.CommonStartMenu); }); Ui.Item(s.Items, "Search...", "search", delegate { Shell.Tool("/search"); }); Ui.Sep(s.Items); Ui.Item(s.Items, "Start menu settings", "start", delegate { Shell.Tool("/control start"); }); Popup(s, at); return; }
                BarMenu(at); return;
            }
            if (e.Button != MouseButtons.Left) return;
            switch (hot.Kind)
            {
                case "quick": OpenPin((string)hot.Data); break;
                case "widgets": ToggleWidgets(); break; case "address": Shell.Tool("/run"); break; case "folder": OpenBar((FolderBar)hot.Data, anchor); break;
                case "desktop": ToggleDesktop(); break; case "chevron": trayOpen = !trayOpen; LayoutBar(); break; case "clock": new CalendarFlyout().ShowAt(this, anchor); break; case "volume": new VolumeFlyout(delegate { Invalidate(); }).ShowAt(this, anchor); break;
            }
        }
        void Popup(ContextMenuStrip m, Point at) { ToolMenuOpen = true; m.Closed += delegate { ToolMenuOpen = false; }; Native.ForceForeground(Handle); m.Show(at); }
        void TaskClick(List<TaskWin> l, MouseButtons b, Point at)
        {
            if (b == MouseButtons.Middle) { foreach (TaskWin t in l) WindowList.Close(t.H); return; }
            if (l.Count == 1)
            {
                TaskWin t = l[0]; if (b == MouseButtons.Right) { if (Util.ShiftDown) SystemMenu(t.H, at); else WindowMenu(t, at); return; }
                if (t.H == activeWnd && !Native.IsIconic(t.H)) Native.ShowWindowAsync(t.H, 6); else WindowList.Activate(t.H); return;
            }
            ContextMenuStrip m = Ui.Menu();
            if (b == MouseButtons.Right) { AppItems(m.Items, l[0]); Ui.Item(m.Items, "Cascade", null, delegate { Arrange(l, 0); }); Ui.Item(m.Items, "Tile side by side", null, delegate { Arrange(l, 1); }); Ui.Item(m.Items, "Tile stacked", null, delegate { Arrange(l, 2); }); Ui.Item(m.Items, "Minimise group", "min", delegate { foreach (TaskWin t in l) Native.ShowWindowAsync(t.H, 6); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Close group", "close", delegate { foreach (TaskWin t in l) WindowList.Close(t.H); }); }
            else foreach (TaskWin t in l) { TaskWin w = t; ToolStripMenuItem i = Ui.Item(m.Items, w.Title.Length > 60 ? w.Title.Substring(0, 60) + "..." : w.Title.Replace("&", "&&"), null, delegate { WindowList.Activate(w.H); }); i.Image = w.Picture; } Popup(m, at);
        }
        /// <summary>The window's own system menu, with anything the program added to it.</summary>
        static void SystemMenu(IntPtr h, Point at) { Native.ForceForeground(h); Native.PostMessage(h, 0x313, IntPtr.Zero, Native.LParam(at.X, at.Y)); }
        void WindowMenu(TaskWin t, Point at)
        {
            ContextMenuStrip m = Ui.Menu(); AppItems(m.Items, t); IntPtr h = t.H; int style = Native.GetWindowLong(h, Native.GWL_STYLE); bool min = Native.IsIconic(h), max = Native.IsZoomed(h);
            if (min || max) Ui.Item(m.Items, "Restore", "restore", delegate { Native.ShowWindowAsync(h, 9); Native.ForceForeground(h); }); if (!min && (style & 0x20000) != 0) Ui.Item(m.Items, "Minimise", "min", delegate { Native.ShowWindowAsync(h, 6); }); if (!max && (style & 0x10000) != 0) Ui.Item(m.Items, "Maximise", "max", delegate { Native.ShowWindowAsync(h, 3); Native.ForceForeground(h); });
            Ui.Item(m.Items, "More window options...", "more", delegate { SystemMenu(h, at); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Close window", "close", delegate { WindowList.Close(h); }); Popup(m, at);
        }
        void AppItems(ToolStripItemCollection t, TaskWin w)
        {
            string args = w.Args, exe = w.Exe; if (exe == null) return; string name = Pins.NameOf(exe, args); List<string> on = Pins.Matching(exe, args);
            ToolStripMenuItem i = Ui.Item(t, name.Replace("&", "&&"), null, delegate { Shell.Start(null, exe, args, Shell.SafeDir(exe), null); }); i.Image = w.Picture; i.Font = Theme.Bold; i.ToolTipText = "Open another one";
            if (on.Count > 0) Ui.Item(t, "Unpin from taskbar", "unpin", delegate { Unpin(on); }); else Ui.Item(t, "Pin to taskbar", "pin", delegate { Pins.Add(exe, args, name); LoadQuick(); LayoutBar(); }); Ui.Sep(t);
        }
        void Unpin(List<string> files) { foreach (string f in files) quick.Remove(f); LayoutBar(); FileOps.Recycle(files); }
        void PinMenu(string f, Point at)
        {
            bool scf = f.EndsWith(".scf", StringComparison.OrdinalIgnoreCase); ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, scf ? "Show the desktop" : "Open", scf ? "desktop" : "open", delegate { OpenPin(f); }).Font = Theme.Bold;
            if (!scf) Ui.Item(m.Items, "Run as...", "user", delegate { Shell.Start(null, f, "", null, "runas"); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Unpin from taskbar", "unpin", delegate { Unpin(new List<string>(new string[] { f })); }); Ui.Sep(m.Items);
            Ui.Item(m.Items, "All Windows options...", "more", delegate { NativeMenu.Show(this, new string[] { f }, at); }); Ui.Item(m.Items, "Properties", "props", delegate { Shell.Start(null, f, null, null, "properties"); }); Popup(m, at);
        }
        void OpenPin(string q) { if (q.EndsWith("Show Desktop.scf", StringComparison.OrdinalIgnoreCase)) ToggleDesktop(); else Shell.Open(null, q); }
        static void Arrange(List<TaskWin> l, int how)
        {
            IntPtr mem = Marshal.AllocHGlobal(4 * l.Count); try { for (int i = 0; i < l.Count; i++) { if (Native.IsIconic(l[i].H)) Native.ShowWindow(l[i].H, 9); Marshal.WriteInt32(mem, i * 4, (int)l[i].H); } if (how == 0) Native.CascadeWindows(IntPtr.Zero, 2, IntPtr.Zero, l.Count, mem); else Native.TileWindows(IntPtr.Zero, how == 1 ? 0u : 1u, IntPtr.Zero, l.Count, mem); } finally { Marshal.FreeHGlobal(mem); }
        }
        void BarMenu(Point at)
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; ToolStripMenuItem s = Ui.Item(t, "Toolbars", "grid", null); s.DropDown.Renderer = m.Renderer;
            Ui.Check(s.DropDownItems, "Quick Launch", Settings.ShowQuickLaunch, delegate { Settings.ShowQuickLaunch = !Settings.ShowQuickLaunch; Settings.Save(); }); Ui.Check(s.DropDownItems, "Volume", Settings.ShowVolume, delegate { Settings.ShowVolume = !Settings.ShowVolume; Settings.Save(); }); Ui.Check(s.DropDownItems, "Clock", Settings.ShowClock, delegate { Settings.ShowClock = !Settings.ShowClock; Settings.Save(); }); Ui.Item(s.DropDownItems, "Open Quick Launch folder", "folder", delegate { Shell.Explore(Places.QuickLaunch); });
            Ui.Sep(s.DropDownItems); Ui.Check(s.DropDownItems, "Widgets", Settings.ShowWidgets, delegate { Settings.ShowWidgets = !Settings.ShowWidgets; Settings.Save(); }); Ui.Check(s.DropDownItems, "Address", Settings.ShowAddressBar, delegate { Settings.ShowAddressBar = !Settings.ShowAddressBar; Settings.Save(); }); Ui.Check(s.DropDownItems, "Links", Settings.ShowLinksBar, delegate { Settings.ShowLinksBar = !Settings.ShowLinksBar; Settings.Save(); }); List<string> own = Settings.List(Settings.FolderBars); bool dk = own.Exists(delegate(string x) { return Util.Same(x, Places.DesktopDir); }); Ui.Check(s.DropDownItems, "Desktop", dk, delegate { SetBar(Places.DesktopDir, !dk); });
            foreach (string o in own) { string d = o; if (!Util.Same(d, Places.DesktopDir)) Ui.Check(s.DropDownItems, d.Replace("&", "&&"), true, delegate { SetBar(d, false); }); } Ui.Item(s.DropDownItems, "New toolbar...", "newfolder", AddBar);
            ToolStripMenuItem p = Ui.Item(t, "Position", "desktop", null); p.DropDown.Renderer = m.Renderer; foreach (string ed in new string[] { "Bottom", "Top", "Left", "Right" }) { string v = ed; Ui.Check(p.DropDownItems, ed, Util.Same(Settings.TaskbarEdge, ed), delegate { Settings.TaskbarEdge = v; Settings.Save(); }); }
            Ui.Sep(t); Ui.Item(t, "Cascade windows", null, delegate { Native.CascadeWindows(IntPtr.Zero, 2, IntPtr.Zero, 0, IntPtr.Zero); }); Ui.Item(t, "Tile side by side", null, delegate { Native.TileWindows(IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero); }); Ui.Item(t, "Tile stacked", null, delegate { Native.TileWindows(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero); }); Ui.Item(t, "Show the desktop", "desktop", ToggleDesktop);
            Ui.Sep(t); Ui.Item(t, "Task Manager", "details", delegate { Shell.Tool("/taskmgr"); }); Ui.Item(t, "Restart shell", "refresh", delegate { Program.Leave(Program.ExitRestart); }); Ui.Sep(t); Ui.Item(t, "Taskbar settings", "taskbar", delegate { Shell.Tool("/control taskbar"); }); Popup(m, at);
        }

        // ---- start ----
        int lastToggle;
        public void ToggleStart()
        {
            // Windows, our keyboard hook and a click that closes the menu can all report the same key press.
            int now = Environment.TickCount; if (now - lastToggle < 250) return; lastToggle = now; if (Start.Visible) { Start.Hide(); return; } if ((DateTime.Now - startClosed).TotalMilliseconds < 200) return;
            if (tucked) { tucked = false; Bounds = Home; LayoutBar(); } Start.Fit(); Start.Popup(PopupAt(Start.Size, Settings.CenterTasks && !Vert ? new Rectangle(Home.X + (Home.Width - Start.Width) / 2, Home.Y, 60, 40) : new Rectangle(Home.X, Home.Y, 60, 40))); lastToggle = Environment.TickCount; // building the menu can outlast the 250 ms window
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == LockScreen.WM_WTSSESSION_CHANGE) ReminderPopup.Switched((Microsoft.Win32.SessionSwitchReason)(int)m.WParam);
            if (shellHook != 0 && m.Msg == shellHook) { OnShellHook((int)m.WParam, m.LParam); return; }
            if (m.Msg == Settings.ChangedMessage && Tray == null) Reload();
            if (m.Msg == Native.WM_HOTKEY && keys != null) { keys.Pressed((int)m.WParam); return; }
            if (m.Msg == Native.WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == 0xF130) { ToggleStart(); return; }
            if (m.Msg == Native.WM_DISPLAYCHANGE && IsHandleCreated && real) BeginInvoke(new MethodInvoker(delegate { Place(); UpdateWorkArea(); }));
            if (m.Msg == Native.WM_DEVICECHANGE && real && Tray == null) Devices.Changed((int)m.WParam, m.LParam); if (m.Msg == Native.WM_CLOSE) return; if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }
    }

    /// <summary>Windows-key shortcuts, shortcut-file hotkeys and the lone Windows key.</summary>
    internal class Hotkeys : IDisposable
    {
        readonly Taskbar bar; readonly Dictionary<int, MethodInvoker> map = new Dictionary<int, MethodInvoker>(); int next = 100; readonly Native.HookProc proc; IntPtr hook; bool winDown, other; uint thread;
        public Hotkeys(Taskbar b) { bar = b; proc = Key; Thread t = new Thread(HookThread); t.IsBackground = true; t.Start(); }
        // The hook lives on its own thread so a busy taskbar never delays typing in other programs.
        void HookThread() { thread = (uint)Native.GetCurrentThreadId(); hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0); if (hook == IntPtr.Zero) Log.Write("Keyboard hook failed"); Application.Run(); Native.UnhookWindowsHookEx(hook); }
        IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            if (code == 0)
            {
                int vk = Marshal.ReadInt32(l), msg = (int)w; bool dn = msg == 0x100 || msg == 0x104, win = vk == 0x5B || vk == 0x5C;
                if (win && dn) { if (!winDown) other = false; winDown = true; } else if (win) { winDown = false; if (!other && Settings.WinKeyHotkeys) bar.BeginInvoke(new MethodInvoker(bar.ToggleStart)); } else if (dn && winDown) other = true;
            }
            return Native.CallNextHookEx(hook, code, w, l);
        }
        void Add(uint mod, Keys k, MethodInvoker a) { int id = next++; if (Native.RegisterHotKey(bar.Handle, id, mod, (uint)k)) map[id] = a; else Log.Write("Hotkey taken: " + mod + "+" + k); }
        void Clear() { foreach (int id in map.Keys) Native.UnregisterHotKey(bar.Handle, id); map.Clear(); }
        public void Apply()
        {
            Clear();
            if (Settings.WinKeyHotkeys)
            {
                Add(8, Keys.R, delegate { Shell.Tool("/run"); }); Add(8, Keys.E, delegate { Shell.Explore(Places.Computer); }); Add(8, Keys.D, bar.ToggleDesktop); Add(8, Keys.M, bar.MinimiseAll); Add(12, Keys.M, bar.RestoreAll); Add(8, Keys.F, delegate { Shell.Tool("/search"); });
                Add(8, Keys.Pause, delegate { Shell.Tool("/control system"); }); Add(8, Keys.F1, delegate { Places.Open(Places.Find("Help"), null); }); Add(8, Keys.I, delegate { Shell.Tool("/control"); }); Add(8, Keys.W, bar.ToggleWidgets);
                if (Settings.SnapWindows) foreach (Keys k in new Keys[] { Keys.Left, Keys.Right, Keys.Up, Keys.Down }) { Keys w = k; Add(8, k, delegate { Snap.Key(w); }); }
            }
            FileOps.Background(delegate
            {
                List<string> links = new List<string>(); foreach (string d in new string[] { Places.StartMenu, Places.CommonStartMenu }) if (Directory.Exists(d)) links.AddRange(Directory.GetFiles(d, "*.lnk", SearchOption.AllDirectories)); foreach (string d in new string[] { Places.DesktopDir, Places.CommonDesktop }) if (Directory.Exists(d)) links.AddRange(Directory.GetFiles(d, "*.lnk"));
                foreach (string f in links) { short k = Shell.LinkHotkey(f); if (k == 0) continue; string file = f; int m = (k >> 8) & 7; uint mod = (uint)((m & 1) << 2 | (m & 2) | (m & 4) >> 2); if (!bar.IsDisposed) bar.BeginInvoke(new MethodInvoker(delegate { Add(mod, (Keys)(k & 0xFF), delegate { Shell.Open(null, file); }); })); }
            });
        }
        public void Pressed(int id) { MethodInvoker a; if (map.TryGetValue(id, out a)) a(); }
        public void Dispose() { Clear(); if (thread != 0) Native.PostThreadMessage(thread, 0x12, IntPtr.Zero, IntPtr.Zero); }
    }

    internal static class Devices
    {
        // XP does not reliably broadcast a disc change to a replacement shell, so CD drives are checked in the background.
        static readonly Dictionary<string, bool> discs = new Dictionary<string, bool>(); static System.Threading.Timer watch; static bool looking;
        public static void Watch(Form ui)
        {
            Native.SetErrorMode(1); // no "insert a disk" boxes
            watch = new System.Threading.Timer(delegate
            {
                if (looking) return; looking = true;
                try { foreach (DriveInfo d in DriveInfo.GetDrives()) { if (d.DriveType != DriveType.CDRom) continue; bool now = d.IsReady, was; bool seen = discs.TryGetValue(d.Name, out was); discs[d.Name] = now; string root = d.Name; if (seen && now && !was && Settings.DeviceNotifications && !ui.IsDisposed) ui.BeginInvoke(new MethodInvoker(delegate { AutoPlay.Arrived(ui, root); })); } }
                catch (IOException) { } catch (InvalidOperationException) { } // drive removed, or the shell is closing
                looking = false;
            }, null, 2000, 3000);
        }
        /// <summary>Offers choices for newly inserted drives. Never runs autorun.inf by itself.</summary>
        public static void Changed(int what, IntPtr l)
        {
            if (what != 0x8000 || l == IntPtr.Zero || !Settings.DeviceNotifications || Marshal.ReadInt32(l, 4) != 2) return; int mask = Marshal.ReadInt32(l, 12);
            for (int i = 0; i < 26; i++) if ((mask & (1 << i)) != 0)
            {
                string root = (char)('A' + i) + ":\\"; if (new DriveInfo(root).DriveType != DriveType.CDRom && Toast.Bar != null) AutoPlay.Arrived(Toast.Bar, root);
            }
        }
    }
}
