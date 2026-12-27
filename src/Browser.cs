using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>One page. The engine keeps the page itself; this holds what the window shows about it.</summary>
    internal class Tab
    {
        public string Id, Session = "", Title = "", Url = ""; public bool Busy, Back, Forward, Full; public int World; public string Asks = ""; public DateTime Closing; public string Safe = ""; public Bitmap Pic; public string PicUrl = ""; public BrowserWindow Win; public Rectangle At, X;
        public string Name { get { return Browser.IsStart(Url) ? "New tab" : Title.Length > 0 ? Title : Url.Length > 0 ? Url : "New tab"; } }
    }

    /// <summary>Every browser window of this session, sharing one engine.</summary>
    internal static class Browser
    {
        class Ear : NativeWindow
        {
            public Ear() { CreateParams p = new CreateParams(); p.Caption = Caller; CreateHandle(p); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_COPYDATA) { Native.COPYDATASTRUCT c = (Native.COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(Native.COPYDATASTRUCT)); if (c.dwData.ToInt32() == 0x5850 && c.cbData >= 0 && c.cbData < 70000) { string u = Marshal.PtrToStringUni(c.lpData, c.cbData / 2); host.BeginInvoke(new MethodInvoker(delegate { Arrive(u); })); m.Result = new IntPtr(1); return; } } base.WndProc(ref m);
            }
        }
        const string Caller = "XPerienceME.Browser"; public static readonly List<BrowserWindow> Windows = new List<BrowserWindow>(); public static readonly List<Tab> Tabs = new List<Tab>(); public static Engine Core; static Control host; static bool leaving; static readonly List<IntPtr> taken = new List<IntPtr>(); static readonly List<string> secret = new List<string>();
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, ref Native.COPYDATASTRUCT c);
        [DllImport("user32")] static extern bool AllowSetForegroundWindow(int pid);
        public static int Run(string what)
        {
            if (!Engine.Ready) { Application.Run(new ControlPanel("browser")); return 0; }
            IntPtr h = Native.FindWindow(null, Caller); if (h != IntPtr.Zero) { int pid; Native.GetWindowThreadProcessId(h, out pid); AllowSetForegroundWindow(pid); IntPtr s = Marshal.StringToHGlobalUni(what); try { Native.COPYDATASTRUCT c = new Native.COPYDATASTRUCT(); c.dwData = new IntPtr(0x5850); c.cbData = what.Length * 2; c.lpData = s; if (SendMessage(h, Native.WM_COPYDATA, IntPtr.Zero, ref c) != IntPtr.Zero) return 0; } finally { Marshal.FreeHGlobal(s); } }
            host = new Control(); host.CreateControl(); IntPtr force = host.Handle; Ear ear = new Ear(); Web.Read(); Core = new Engine(host); Core.Event += Hear; Core.Ended += delegate { if (!leaving) Crashed(); }; if (what == "--reopen") { what = ""; try { waiting.AddRange(File.ReadAllLines(Again)); File.Delete(Again); } catch (IOException) { } if (waiting.Count > 0) { what = waiting[0]; waiting.RemoveAt(0); } } Core.Start(what.Length > 0 ? Web.Address(what) : Settings.WebHome.Length > 0 ? Web.Address(Settings.WebHome) : Start());
            Core.Call("Target.setDiscoverTargets", new Pack("discover", true), null, null); Downloads(null); Application.Run(new ApplicationContext()); ear.DestroyHandle(); if (Reopen) Shell.Tool("/browse --reopen"); return 0;
        }
        static void Arrive(string what) { BrowserWindow w = Windows.Find(delegate(BrowserWindow x) { return !x.Private; }); if (what.Length == 0 || w == null) NewWindow(what.Length == 0 ? null : Web.Address(what), false); else { w.Open(Web.Address(what)); if (w.WindowState == FormWindowState.Minimized) w.WindowState = FormWindowState.Normal; Native.ForceForeground(w.Handle); } }
        static string Again { get { return Path.Combine(Engine.Profile, "reopen.txt"); } } static readonly List<string> waiting = new List<string>(); public static bool Leaving { get { return leaving; } }
        /// <summary>The engine stopped by itself. Offers the open pages again, leaving out private ones.</summary>
        static void Crashed()
        {
            if (!Engine.Ready || Tabs.TrueForAll(delegate(Tab t) { return DateTime.Now - t.Closing < TimeSpan.FromSeconds(20); })) { Finish(); return; } // closing the last tab ends the engine, sometimes before it has said so
            Log.Write("The browser engine ended unexpectedly"); List<string> l = new List<string>(); foreach (Tab t in Tabs) if (t.Win != null && !t.Win.Private && !IsStart(t.Url) && t.Url.Length > 0) l.Add(t.Url); bool again = Windows.Count > 0 && Msg.Confirm(Windows[0], "The browser stopped", l.Count > 0 ? "Something went wrong and the browser had to close. Open your pages again?" : "Something went wrong and the browser had to close. Open it again?", "Open again", false); if (again) try { File.WriteAllLines(Again, l.ToArray()); } catch (IOException) { again = false; } Finish(); if (again) Reopen = true;
        }
        static bool Reopen;
        public static void Rest(BrowserWindow w) { foreach (string u in waiting) w.Open(u); waiting.Clear(); }
        static void Finish() { if (leaving) return; leaving = true; foreach (BrowserWindow w in Windows.ToArray()) w.Hide(); Core.Stop(); Web.Write(); Application.Exit(); }
        public static void Downloads(string context)
        {
            string d = Settings.WebDownloads; if (d.Length == 0) d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Downloads"); try { Directory.CreateDirectory(d); } catch (IOException) { d = Path.GetTempPath(); } catch (UnauthorizedAccessException) { d = Path.GetTempPath(); }
            Pack p = new Pack("behavior", "allow", "downloadPath", d, "eventsEnabled", true); if (context != null) p["browserContextId"] = context; Core.Call("Browser.setDownloadBehavior", p, null, null); Folder = d;
        }
        public static string Folder = "";
        public static void NewWindow(string url, bool hidden)
        {
            if (hidden) { Core.Call("Target.createBrowserContext", new Pack("disposeOnDetach", true), null, delegate(Dictionary<string, object> r) { if (r == null) return; string c = Pack.Str(r, "browserContextId"); secret.Add(c); Downloads(c); Core.Call("Target.createTarget", new Pack("url", url ?? Start(true), "newWindow", true, "browserContextId", c, "left", -4000, "top", -4000, "width", 900, "height", 600), null, null); }); return; }
            Core.Call("Target.createTarget", new Pack("url", url ?? (Settings.WebHome.Length > 0 ? Web.Address(Settings.WebHome) : Start()), "newWindow", true, "left", -4000, "top", -4000, "width", 900, "height", 600), null, null);
        }

        // ---- the first page ----
        static string StartFile(bool hidden) { return Path.Combine(Engine.Profile, hidden ? "private.html" : "start.html"); }
        public static bool IsStart(string u) { return u.EndsWith("/XPerienceME/Browser/start.html", StringComparison.OrdinalIgnoreCase) || u.EndsWith("/XPerienceME/Browser/private.html", StringComparison.OrdinalIgnoreCase) || u.StartsWith("chrome://newtab") || u.StartsWith("chrome://new-tab-page") || u == "about:blank"; }
        public static string Start() { return Start(false); }
        public static string Start(bool hidden) { try { Directory.CreateDirectory(Engine.Profile); File.WriteAllText(StartFile(hidden), Web.StartPage(hidden), new UTF8Encoding(true)); } catch (IOException) { } return new Uri(StartFile(hidden)).AbsoluteUri; }

        // ---- what the engine says ----
        static Tab Of(string id) { return Tabs.Find(delegate(Tab t) { return t.Id == id; }); }
        // Asked in a world of its own beside the page, so a page can neither see nor answer these questions.
        const string AskIcon = "(()=>{const l=[...document.querySelectorAll('link[rel~=\"icon\" i],link[rel=\"apple-touch-icon\" i]')].filter(x=>!/svg/i.test(x.type+x.href));return l.length?l[0].href:/^http/.test(location.protocol)?location.origin+'/favicon.ico':''})()", AskState = "document.visibilityState+(document.fullscreenElement?' full':'')";
        internal static void Ask(Tab t, string js, Setter<string> f)
        {
            if (t.Session.Length == 0) return; Setter<int> go = delegate(int w) { Core.Call("Runtime.evaluate", new Pack("expression", js, "contextId", w, "returnByValue", true), t.Session, delegate(Dictionary<string, object> r) { if (r == null) t.World = 0; else f(Pack.Str(Pack.Obj(r, "result"), "value")); }); }; if (t.World != 0) { go(t.World); return; }
            Core.Call("Page.createIsolatedWorld", new Pack("frameId", t.Id, "worldName", "xpme"), t.Session, delegate(Dictionary<string, object> r) { if (r != null) go(t.World = (int)Pack.Num(r, "executionContextId")); });
        }
        /// <summary>Finds out whether the page switched tabs by itself or filled the screen with a video.</summary>
        public static void Peek(Tab t, bool looking) { Ask(t, AskState, delegate(string v) { if (t.Win == null || v.Length == 0) return; if (looking) { if (v.StartsWith("visible")) t.Win.Shown(t); return; } bool full = v.EndsWith(" full"); if (full != t.Full) { t.Full = full; t.Win.Wide(full); } if (v.StartsWith("hidden")) t.Win.Search(); }); }
        static void Hear(string session, string method, Dictionary<string, object> a)
        {
            switch (method)
            {
                case "Target.targetCreated": case "Target.targetInfoChanged": Info(Pack.Obj(a, "targetInfo")); return;
                case "Target.targetDestroyed": Gone(Pack.Str(a, "targetId")); return;
                case "Target.targetCrashed": { Tab c = Of(Pack.Str(a, "targetId")); if (c != null) { c.Busy = false; c.Win.Refresh(c); } return; }
                case "Browser.downloadWillBegin": { Fetch l = new Fetch(); l.Id = Pack.Str(a, "guid"); l.Name = Pack.Str(a, "suggestedFilename"); l.Url = Pack.Str(a, "url"); Fetch.All.Add(l); BrowserWindow w = Windows.Find(delegate(BrowserWindow x) { return x.ContainsFocus || Form.ActiveForm == x; }) ?? (Windows.Count > 0 ? Windows[0] : null); if (w != null) { l.Win = w; w.Loads(); } return; }
                case "Browser.downloadProgress": { string id = Pack.Str(a, "guid"); Fetch l = Fetch.All.Find(delegate(Fetch x) { return x.Id == id; }); if (l == null) return; l.Got = Pack.Num(a, "receivedBytes"); l.Size = Pack.Num(a, "totalBytes"); l.State = Pack.Str(a, "state"); if (Pack.Str(a, "filePath").Length > 0) l.File = Pack.Str(a, "filePath"); if (l.Win != null && !l.Win.IsDisposed) l.Win.Loads(); return; }
            }
            Tab t = Tabs.Find(delegate(Tab x) { return x.Session.Length > 0 && x.Session == session; }); if (t == null) return; switch (method)
            {
                case "Page.frameStartedLoading": if (Pack.Str(a, "frameId") == t.Id) { t.Busy = true; t.Win.Refresh(t); } break;
                case "Page.frameStoppedLoading": if (Pack.Str(a, "frameId") == t.Id) { t.Busy = false; Ask(t, AskIcon, delegate(string v) { if (v != t.PicUrl) { t.PicUrl = v; Icon(t, v); } }); if (!t.Win.Private) Web.Visit(t.Url, t.Title); Trail(t); } break;
                case "Page.frameNavigated": { Dictionary<string, object> f = Pack.Obj(a, "frame"); if (Pack.Str(f, "id") == t.Id) { t.PicUrl = ""; t.Pic = null; t.World = 0; t.Url = Pack.Str(f, "url") + Pack.Str(f, "urlFragment"); if (Pack.Str(f, "unreachableUrl").Length > 0) t.Url = Pack.Str(f, "unreachableUrl"); t.Safe = ""; if (t.Full) { t.Full = false; t.Win.Wide(false); } Trail(t); } break; }
                case "Page.javascriptDialogOpening": { t.Asks = Pack.Str(a, "type"); t.Win.Hear(); if (t.Asks == "prompt") { string m = Pack.Str(a, "message"), d = Pack.Str(a, "defaultPrompt"); t.Win.BeginInvoke(new MethodInvoker(delegate { if (t.Win == null || t.Asks.Length == 0) return; string v = Prompt.Ask(t.Win, "This page asks", m, d, "OK"); Answer(t, v != null, v); })); } break; }
                case "Page.javascriptDialogClosed": t.Asks = ""; t.Win.Hear(); break;
                case "Page.navigatedWithinDocument": if (Pack.Str(a, "frameId") == t.Id) { t.Url = Pack.Str(a, "url"); Trail(t); } break;
                case "Security.visibleSecurityStateChanged": t.Safe = Pack.Str(Pack.Obj(a, "visibleSecurityState"), "securityState"); t.Win.Refresh(t); break;
            }
        }
        static void Info(Dictionary<string, object> i)
        {
            if (Pack.Str(i, "type") != "page") return; string id = Pack.Str(i, "targetId"), url = Pack.Str(i, "url"); if (url.StartsWith("devtools://")) return; Tab t = Of(id); if (t != null) { t.Title = Pack.Str(i, "title"); if (t.Title == url || t.Title == "XPerienceME") t.Title = ""; if (t.Win != null) { t.Win.Refresh(t); if (!t.Win.Private && !t.Busy) Web.Visit(t.Url, t.Title); } return; }
            t = new Tab(); t.Id = id; t.Url = url; t.Title = ""; Tabs.Add(t); bool hidden = secret.Contains(Pack.Str(i, "browserContextId")); Core.Call("Browser.getWindowForTarget", new Pack("targetId", id), null, delegate(Dictionary<string, object> r) { if (r == null || !Tabs.Contains(t)) { Tabs.Remove(t); return; } int n = (int)Pack.Num(r, "windowId"); BrowserWindow w = Windows.Find(delegate(BrowserWindow x) { return x.Number == n; }); if (w == null) { w = new BrowserWindow(n, hidden, Pack.Obj(r, "bounds")); Windows.Add(w); } t.Win = w; w.Add(t); Attach(t); });
        }
        static void Attach(Tab t)
        {
            Core.Call("Target.attachToTarget", new Pack("targetId", t.Id, "flatten", true), null, delegate(Dictionary<string, object> r)
            {
                if (r == null) return; string s = t.Session = Pack.Str(r, "sessionId"); Core.Call("Page.enable", null, s, null); Core.Call("Security.enable", null, s, null); if (t.Win.Private) Core.Call("Page.addScriptToEvaluateOnNewDocument", new Pack("source", "try{const s=new CSSStyleSheet;s.replaceSync('@layer xpme{button:enabled,select:enabled,input:is([type=button],[type=submit],[type=reset]):enabled{color:light-dark(#000,#fff)}}');document.adoptedStyleSheets=[s,...document.adoptedStyleSheets]}catch(e){}", "worldName", "xpme"), s, null); Look(t); Trail(t);
            });
        }
        public static void Look(Tab t) { if (t.Session.Length > 0) Core.Call("Emulation.setEmulatedMedia", new Pack("features", new object[] { new Pack("name", "prefers-color-scheme", "value", Settings.DarkMode ? "dark" : "light"), new Pack("name", "forced-colors", "value", "none") }), t.Session, null); }
        /// <summary>A page's message is drawn inside the page and never gets the keyboard there, so Enter and Esc are passed on from here.</summary>
        public static void Answer(Tab t, bool yes, string text) { if (yes && t.Closing != DateTime.MinValue) t.Closing = DateTime.Now; if (t.Asks.Length > 0) Core.Call("Page.handleJavaScriptDialog", text == null ? new Pack("accept", yes) : new Pack("accept", yes, "promptText", text), t.Session, null); }
        static void Trail(Tab t)
        {
            t.Win.Refresh(t); Core.Call("Page.getNavigationHistory", null, t.Session, delegate(Dictionary<string, object> r) { if (r == null) return; List<object> all = Pack.List(r, "entries"); int at = (int)Pack.Num(r, "currentIndex"), n = all.Count; if ((t.Url.Length == 0 || t.Url == "about:blank") && at >= 0 && at < n) t.Url = Pack.Str((Dictionary<string, object>)all[at], "url"); t.Back = at > 0; t.Forward = at < n - 1; if (t.Win != null) t.Win.Refresh(t); });
        }
        public static void Step(Tab t, int by) { Core.Call("Page.getNavigationHistory", null, t.Session, delegate(Dictionary<string, object> r) { if (r == null) return; List<object> l = Pack.List(r, "entries"); int at = (int)Pack.Num(r, "currentIndex") + by; if (at >= 0 && at < l.Count) Core.Call("Page.navigateToHistoryEntry", new Pack("entryId", (int)Pack.Num((Dictionary<string, object>)l[at], "id")), t.Session, null); }); }
        static void Icon(Tab t, string url)
        {
            t.Pic = null; if (url.StartsWith("data:image/")) { int c = url.IndexOf(";base64,"); if (c > 0) try { Picture(t, Convert.FromBase64String(url.Substring(c + 8))); } catch (FormatException) { } return; } if (!url.StartsWith("http")) { t.Win.Refresh(t); return; }
            Core.Call("Network.loadNetworkResource", new Pack("frameId", t.Id, "url", url, "options", new Pack("disableCache", false, "includeCredentials", false)), t.Session, delegate(Dictionary<string, object> r) { Dictionary<string, object> x = Pack.Obj(r, "resource"); string s = Pack.Str(x, "stream"); if (s.Length == 0) return; Core.Call("IO.read", new Pack("handle", s, "size", 300000), t.Session, delegate(Dictionary<string, object> d) { Core.Call("IO.close", new Pack("handle", s), t.Session, null); if (d == null || t.PicUrl != url) return; object b; d.TryGetValue("base64Encoded", out b); try { if (b is bool && (bool)b) Picture(t, Convert.FromBase64String(Pack.Str(d, "data"))); } catch (FormatException) { } }); });
        }
        static void Picture(Tab t, byte[] b)
        {
            try { if (b.Length > 6 && b[0] == 0 && b[2] == 1) { using (Icon i = new Icon(new MemoryStream(b), 16, 16)) using (Bitmap m = i.ToBitmap()) t.Pic = Ico.Resize(m, 16, 16); } else using (Image i = Image.FromStream(new MemoryStream(b))) if (i.Width <= 2048 && i.Height <= 2048) t.Pic = Ico.Resize(i, 16, 16); } catch (ArgumentException) { } catch (OutOfMemoryException) { } catch (ExternalException) { } if (t.Win != null) t.Win.Refresh(t);
        }
        static void Gone(string id) { Tab t = Of(id); if (t == null) return; Tabs.Remove(t); BrowserWindow w = t.Win; if (w == null) return; w.Drop(t); if (w.Count == 0) { Windows.Remove(w); w.Done(); if (Windows.Count == 0) Finish(); } }

        /// <summary>The engine's own window for one of ours. It is the new one, or the one in the right place if several are new.</summary>
        public static IntPtr FindFrame(Dictionary<string, object> b)
        {
            IntPtr best = IntPtr.Zero; int score = int.MaxValue; taken.RemoveAll(delegate(IntPtr h) { return !Native.IsWindow(h); }); Native.EnumWindows(delegate(IntPtr h, IntPtr l) { int pid; Native.GetWindowThreadProcessId(h, out pid); if (pid != Core.Pid || !Native.IsWindowVisible(h) || taken.Contains(h) || Native.GetWindow(h, 4) != IntPtr.Zero || !Native.ClassName(h).StartsWith("Chrome_WidgetWin_")) return true; Native.RECT r; Native.GetWindowRect(h, out r); int d = Math.Abs(r.Left - (int)Pack.Num(b, "left")) + Math.Abs(r.Top - (int)Pack.Num(b, "top")) + Math.Abs(r.Right - r.Left - (int)Pack.Num(b, "width")); if (d < score) { score = d; best = h; } return true; }, IntPtr.Zero); if (best != IntPtr.Zero) taken.Add(best); return best;
        }
    }

    internal class Fetch
    {
        public static readonly List<Fetch> All = new List<Fetch>(); public string Id = "", Name = "", Url = "", File = "", State = "inProgress"; public double Got, Size; public BrowserWindow Win; public bool Gone;
        public string Where { get { return File.Length > 0 ? File : Path.Combine(Browser.Folder, Name); } } public bool Done { get { return State == "completed"; } }
        public string Status { get { return Done ? Util.FormatSize((long)Got) : State == "canceled" ? "Stopped" : Size > 0 ? (int)(Got * 100 / Size) + "% of " + Util.FormatSize((long)Size) : Util.FormatSize((long)Got); } }
    }

    internal class BrowserWindow : ChromeForm
    {
        [DllImport("user32")] static extern IntPtr SetParent(IntPtr c, IntPtr p);
        [DllImport("user32")] static extern IntPtr SetFocus(IntPtr h);
        [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
        class Strip : GlassPanel
        {
            readonly BrowserWindow w; Tab over, held; bool onX, onAdd; Rectangle add; public Strip(BrowserWindow b) { w = b; }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; int n = w.tabs.Count, x = 2, room = Width - 44, each = Math.Max(34, Math.Min(210, n == 0 ? 210 : room / n)); foreach (Tab t in w.tabs)
                {
                    t.At = new Rectangle(x, 6, each - 4, Height - 8); x += each; bool on = t == w.cur, wide = t.At.Width > 70; t.X = wide || on ? new Rectangle(t.At.Right - 24, t.At.Y + (t.At.Height - 18) / 2, 18, 18) : Rectangle.Empty; if (on || t == over) Theme.Fill(g, on ? Theme.Card : Theme.Hover, t.At, Theme.Radius(8)); if (on) { Theme.Stroke(g, Theme.CardLine, t.At, Theme.Radius(8)); Theme.Fill(g, Theme.Accent, new Rectangle(t.At.X + 10, t.At.Bottom - 3, t.At.Width - 20, 2), 1); }
                    int tx = t.At.X + 8; if (t.At.Width > 44 || !on) { Rectangle p = new Rectangle(tx, t.At.Y + (t.At.Height - 16) / 2, 16, 16); if (t.Busy) { Rectangle b = Rectangle.Inflate(p, -1, -1); using (Pen k = new Pen(Theme.Accent, 2)) { System.Drawing.Drawing2D.SmoothingMode m = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.DrawArc(k, b, w.turn, 260); g.SmoothingMode = m; } } else g.DrawImage(t.Pic ?? Ico.Get("internet", 16), p); tx += 22; }
                    if (wide) Theme.Draw(g, t.Name, on ? Theme.Bold : Theme.Font, new Rectangle(tx, t.At.Y, t.X.Left - tx - 2, t.At.Height), on ? Theme.Text : Theme.Sub, Theme.Left); if (!t.X.IsEmpty && (on || t == over)) { if (t == over && onX) Theme.Fill(g, Theme.Press, t.X, 5); Ico.DrawGlyph(g, "close", t.X, 11, Theme.Sub); }
                }
                add = new Rectangle(x, 8, 28, Height - 12); if (onAdd) Theme.Fill(g, Theme.Hover, add, Theme.Radius(6)); Ico.DrawGlyph(g, "add", add, 14, Theme.Text);
            }
            Tab Under(Point p) { return w.tabs.Find(delegate(Tab t) { return t.At.Contains(p); }); }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                Tab o = Under(e.Location); if (held != null && e.Button == MouseButtons.Left && o != null && o != held) { int a = w.tabs.IndexOf(held), b = w.tabs.IndexOf(o); bool past = b > a ? e.X > o.At.X + o.At.Width / 2 : e.X < o.At.X + o.At.Width / 2; if (past) { w.tabs.RemoveAt(a); w.tabs.Insert(b, held); Invalidate(); } }
                bool x = o != null && o.X.Contains(e.Location), ad = add.Contains(e.Location); if (o != over || x != onX || ad != onAdd) { over = o; onX = x; onAdd = ad; Invalidate(); w.tip.SetToolTip(this, o == null ? ad ? "New tab (Ctrl+T)" : "" : o.Name); } base.OnMouseMove(e);
            }
            protected override void OnMouseLeave(EventArgs e) { over = null; onAdd = onX = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { Tab t = Under(e.Location); if (e.Button == MouseButtons.Left && t != null && !t.X.Contains(e.Location)) { held = t; w.Pick(t); } base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                Tab h = held, t = Under(e.Location); held = null; base.OnMouseUp(e); if (e.Button == MouseButtons.Right && t != null) { ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, "Reload", "refresh", delegate { w.Reload(t); }); Ui.Item(m.Items, "Duplicate", "copy", delegate { w.Open(t.Url); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Close tab", "close", delegate { w.Shut(t); }); Ui.Item(m.Items, "Close other tabs", null, delegate { foreach (Tab k in w.tabs.ToArray()) if (k != t) w.Shut(k); }).Enabled = w.tabs.Count > 1; m.Show(this, e.Location); return; }
                if (h != null) return; if (t != null && (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Left && t.X.Contains(e.Location))) w.Shut(t); else if (e.Button == MouseButtons.Left && add.Contains(e.Location)) w.Open(null);
            }
            protected override void WndProc(ref Message m) { if (m.Msg == Native.WM_NCHITTEST) { Point p = PointToClient(Native.PointFrom(m.LParam)); if (p.Y < 5 || Under(p) == null && !add.Contains(p)) { m.Result = new IntPtr(-1); return; } } base.WndProc(ref m); } // the empty part moves the window
        }
        class Bar : GlassPanel { public BrowserWindow W; protected override void OnPaint(PaintEventArgs e) { Tab t = W.cur; if (t == null || !t.Busy) return; int w = Width / 4, x = (int)((W.turn / 360.0) * (Width + w)) - w; Theme.Fill(e.Graphics, Theme.Accent, new Rectangle(x, Height - 2, w, 2), 1); } }

        public readonly int Number; public readonly bool Private; readonly List<Tab> tabs = new List<Tab>(); Tab cur; IntPtr frame; readonly Strip strip; readonly Bar bar = new Bar(); readonly GlassPanel host = new GlassPanel(), foot = new GlassPanel(); readonly TextField url; readonly FlatButton back, fwd, load, star, safe; readonly ToolTip tip = new ToolTip(); readonly Timer clock = new Timer(), settle = new Timer(), watch = new Timer(); int turn; bool wide, byKey, shutting, typing; GlassPanel seek; TextField seekBox; Label seekNo; Rectangle was; FormWindowState wasState;
        public int Count { get { return tabs.Count; } }
        public BrowserWindow(int number, bool hidden, Dictionary<string, object> b)
        {
            Number = number; Private = hidden; Text = "Internet"; SetIcon("internet"); Size = Settings.WebWidth > 300 ? new Size(Settings.WebWidth, Settings.WebHeight) : new Size(980, 680); MinimumSize = new Size(460, 300); strip = new Strip(this); strip.BackColor = Theme.Back;
            back = Btn("back", "Back (Alt+Left)", delegate { Browser.Step(cur, -1); }); fwd = Btn("forward", "Forward (Alt+Right)", delegate { Browser.Step(cur, 1); }); load = Btn("refresh", "Reload (F5)", delegate { if (cur.Busy) Browser.Core.Call("Page.stopLoading", null, cur.Session, null); else Reload(cur); }); FlatButton home = Btn("home", "Home", delegate { Go(Settings.WebHome.Length > 0 ? Web.Address(Settings.WebHome) : Browser.Start(Private)); });
            safe = Btn("lock", "", delegate { Trust(); }); url = new TextField("Search or type an address", null); star = Btn("star", "Add to Favorites (Ctrl+D)", delegate { Star(); }); FlatButton favs = Btn("grid", "Favorites", null), more = Btn("menu", "More", null); favs.Click += delegate { ContextMenuStrip m = Ui.Menu(); Web.Menu(m.Items, Web.Favorites, Go, 0); if (m.Items.Count == 0) Ui.Item(m.Items, "Press the star to add this page", "star", null).Enabled = false; m.Show(favs, new Point(favs.Width - m.PreferredSize.Width, favs.Height + 2)); }; more.Click += delegate { More(more); };
            bar.W = this; bar.Height = 42; bar.Dock = DockStyle.Top; bar.Controls.AddRange(new Control[] { back, fwd, load, home, safe, url, star, favs, more }); bar.Resize += delegate { int r = bar.ClientSize.Width - 2; more.Location = new Point(r - 32, 6); favs.Location = new Point(r - 66, 6); star.Location = new Point(r - 100, 6); back.Location = new Point(2, 6); fwd.Location = new Point(36, 6); load.Location = new Point(70, 6); home.Location = new Point(104, 6); safe.Location = new Point(140, 6); url.SetBounds(174, 6, Math.Max(60, r - 104 - 174), 30); };
            url.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; string s = url.Text.Trim(); if (s.Length == 0) return; typing = false; if (e.Alt) Open(Web.Address(s)); else { Go(Web.Address(s)); Front(); } } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; typing = false; Address(); Front(); } }; url.Box.GotFocus += delegate { if (cur != null && !typing) { url.Text = Browser.IsStart(cur.Url) ? "" : cur.Url; typing = true; } BeginInvoke(new MethodInvoker(url.Box.SelectAll)); }; url.Box.LostFocus += delegate { typing = false; Address(); }; url.Box.AutoCompleteMode = AutoCompleteMode.Suggest; url.Box.AutoCompleteSource = AutoCompleteSource.CustomSource; url.Box.AutoCompleteCustomSource = Web.Hints();
            foot.Dock = DockStyle.Bottom; foot.Height = 44; foot.Visible = false; host.Dock = DockStyle.Fill; host.Resize += delegate { Fit(); }; Controls.AddRange(new Control[] { host, bar, foot, strip }); Ui.Restyle(this); foreach (Control c in new Control[] { bar, foot, host }) c.BackColor = Theme.Back; clock.Interval = 80; clock.Tick += delegate { turn = (turn + 24) % 360; bool busy = false; foreach (Tab t in tabs) busy |= t.Busy; strip.Invalidate(); bar.Invalidate(new Rectangle(0, bar.Height - 2, bar.Width, 2)); if (!busy) clock.Stop(); }; watch.Interval = 400; watch.Tick += delegate { Browser.Core.Hush(); Hold(); if (cur != null && frame != IntPtr.Zero && WindowState != FormWindowState.Minimized) Browser.Peek(cur, false); }; watch.Start(); settle.Interval = 150; settle.Tick += delegate { settle.Stop(); Nudge(); };
            int tries = 0; Timer find = new Timer(); find.Interval = 60; find.Tick += delegate { frame = Browser.FindFrame(b); if (frame == IntPtr.Zero && ++tries < 100) return; find.Dispose(); if (frame == IntPtr.Zero) Log.Write("Browser: the engine's window didn't appear"); else Adopt(); }; find.Start(); Show(); Native.ForceForeground(Handle);
        }
        FlatButton Btn(string glyph, string hint, MethodInvoker go) { FlatButton b = new FlatButton("", glyph, null); b.Quiet = true; b.Size = new Size(32, 30); b.TabStop = false; if (go != null) b.Click += delegate { if (cur != null) go(); }; if (hint.Length > 0) tip.SetToolTip(b, hint); return b; }

        // ---- the engine's window inside ours ----
        void Adopt()
        {
            if (IsDisposed || !Native.IsWindow(frame)) return; int st = Native.GetWindowLong(frame, -16); Native.SetWindowLong(frame, -16, st & ~unchecked((int)0x80CF0000) | 0x40000000); SetParent(frame, host.Handle); Fit(); Native.ShowWindow(frame, 5); if (cur != null && Browser.IsStart(cur.Url)) url.Box.Focus(); else Front(); Browser.Rest(this); Timer wake = new Timer(); int n = 0; wake.Interval = 400; wake.Tick += delegate { if (++n > 3 || IsDisposed || frame == IntPtr.Zero) { wake.Dispose(); return; } Fit(1); Fit(0); }; wake.Start(); // a page that loaded while the window was still outside the screen has not been drawn
        }
        void Fit() { Fit(0); }
        [DllImport("user32")] static extern bool EnumChildWindows(IntPtr w, Native.EnumProc f, IntPtr l);
        Padding hide = new Padding(8, 80, 8, 8);
        /// <summary>
        /// The engine's own tabs and address bar lie just outside the part of its window that shows. How much there is to hide
        /// differs between windows and pop-ups, so it is measured: the pages are windows of their own inside the engine's.
        /// </summary>
        bool Measure()
        {
            Native.RECT f; Native.GetWindowRect(frame, out f); int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
            EnumChildWindows(frame, delegate(IntPtr h, IntPtr x) { Native.RECT c; if (Native.IsWindowVisible(h) && Native.ClassName(h) == "Chrome_RenderWidgetHostHWND" && Native.GetWindowRect(h, out c) && c.Right - c.Left > 1 && c.Bottom - c.Top > 1) { l = Math.Min(l, c.Left); t = Math.Min(t, c.Top); r = Math.Max(r, c.Right); b = Math.Max(b, c.Bottom); } return true; }, IntPtr.Zero);
            if (l == int.MaxValue) return false; Padding n = new Padding(Math.Max(0, l - f.Left), Math.Max(0, t - f.Top), Math.Max(0, f.Right - r), Math.Max(0, f.Bottom - b)); if (n == hide || n.Vertical > 400) return false; hide = n; return true;
        }
        void Fit(int less)
        {
            if (frame == IntPtr.Zero || WindowState == FormWindowState.Minimized) return; Measure(); Native.MoveWindow(frame, -hide.Left, -hide.Top, host.ClientSize.Width + hide.Horizontal, host.ClientSize.Height + hide.Vertical - less, true);
        }
        /// <summary>Follows changes of the engine's own: a notice above the page, a page that fills the screen.</summary>
        void Hold()
        {
            if (frame == IntPtr.Zero || WindowState == FormWindowState.Minimized || !Native.IsWindowVisible(Handle)) return; bool moved = Measure(); Native.RECT f; Native.GetWindowRect(frame, out f); Point o = host.PointToScreen(Point.Empty); if (moved || f.Left != o.X - hide.Left || f.Top != o.Y - hide.Top || f.Right - f.Left != host.ClientSize.Width + hide.Horizontal || f.Bottom - f.Top != host.ClientSize.Height + hide.Vertical) Fit(0);
        }
        /// <summary>The engine learns where its window is on the screen only when it moves inside ours, and its menus open from there.</summary>
        void Nudge() { if (frame == IntPtr.Zero) return; Native.SetWindowPos(frame, IntPtr.Zero, 1 - hide.Left, -hide.Top, 0, 0, 0x15); Native.SetWindowPos(frame, IntPtr.Zero, -hide.Left, -hide.Top, 0, 0, 0x15); }
        void Front() { if (frame != IntPtr.Zero) { host.Focus(); Awake(true); SetFocus(frame); } }
        /// <summary>Windows tells only outer windows that they are active, and the engine ignores its shortcuts until it hears so.</summary>
        void Awake(bool on) { if (frame != IntPtr.Zero) { Native.PostMessage(frame, 0x86, new IntPtr(on ? 1 : 0), IntPtr.Zero); Native.PostMessage(frame, 6, new IntPtr(on ? 1 : 0), IntPtr.Zero); } }
        protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); if (settle != null) { settle.Stop(); settle.Start(); } }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (strip != null) strip.SetBounds(6, 0, Math.Max(40, Width - 150), TitleH); if (settle != null) { settle.Stop(); settle.Start(); } }
        static readonly int[] keys = { 2, 'T', 2, 'W', 2, 'L', 2, 'N', 6, 'N', 2, 'D', 2, 'J', 2, 'H', 2, 9, 6, 9, 0, 0x7A, 1, 'D', 0, 0x75, 0, 0x74, 2, 'R', 1, 0x24, 2, 'F', 2, 'P', 2, 'S', 2, 0xBB, 2, 0x6B, 2, 0xBD, 2, 0x6D, 2, '0', 2, 0x60 }; // the engine leaves out its own shortcuts while it is inside another window
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); Hear(); for (int i = 0; i < keys.Length; i += 2) Native.RegisterHotKey(Handle, i, (uint)keys[i], (uint)keys[i + 1]); for (int i = 1; i < 10; i++) Native.RegisterHotKey(Handle, 100 + i, 2, (uint)('0' + i)); if (frame != IntPtr.Zero && !typing) BeginInvoke(new MethodInvoker(delegate { if (!url.Box.Focused) Front(); })); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Loose(); Awake(false); }
        public void Hear() { UnregisterHotKey(Handle, 200); UnregisterHotKey(Handle, 201); if (cur == null || cur.Asks.Length == 0 || cur.Asks == "prompt" || Form.ActiveForm != this) return; Native.RegisterHotKey(Handle, 200, 0, 0x0D); Native.RegisterHotKey(Handle, 201, 0, 0x1B); }
        void Loose() { UnregisterHotKey(Handle, 200); UnregisterHotKey(Handle, 201); for (int i = 0; i < keys.Length; i += 2) UnregisterHotKey(Handle, i); for (int i = 1; i < 10; i++) UnregisterHotKey(Handle, 100 + i); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) { int k = m.WParam.ToInt32(); if (cur == null) return; if (k == 200 || k == 201) { Browser.Answer(cur, k == 200, null); return; } if (k > 100) { int n = k == 109 ? tabs.Count - 1 : k - 101; if (n < tabs.Count) Pick(tabs[n]); return; } int v = keys[k + 1], mod = keys[k], at = tabs.IndexOf(cur); switch (v) { case 'T': Open(null); break; case 'W': Shut(cur); break; case 'L': case 0x75: url.Box.Focus(); url.Box.SelectAll(); break; case 'N': Browser.NewWindow(null, mod == 6); break; case 'D': if (mod == 1) { url.Box.Focus(); url.Box.SelectAll(); } else Star(); break; case 'J': Shell.Open(this, Browser.Folder); break; case 'H': Open("chrome://history"); break; case 9: Pick(tabs[(at + (mod == 6 ? tabs.Count - 1 : 1)) % tabs.Count]); break; case 0x7A: byKey = !byKey; Wide(byKey); break; case 0x74: case 'R': Reload(cur); break; case 'F': Seek(); break; case 'P': Print(); break; case 'S': SavePage(); break; case 0xBB: case 0x6B: Zoom(1); break; case 0xBD: case 0x6D: Zoom(-1); break; case '0': case 0x60: Zoom(0); break; case 0x24: Go(Settings.WebHome.Length > 0 ? Web.Address(Settings.WebHome) : Browser.Start(Private)); break; } return; }
            base.WndProc(ref m);
        }
        /// <summary>Fills the whole screen for F11 and for videos.</summary>
        public void Wide(bool on)
        {
            on = on || byKey || cur != null && cur.Full; if (on == wide) return; wide = on; if (on) { wasState = WindowState; if (wasState != FormWindowState.Normal) WindowState = FormWindowState.Normal; was = Bounds; } bar.Visible = strip.Visible = !on; if (on) { foot.Visible = false; if (seek != null) seek.Visible = false; } else Loads(); Padding = on ? new Padding(0) : new Padding(6, TitleH, 6, 6); TopMost = on; if (on) Bounds = Screen.FromControl(this).Bounds; else { Bounds = was; if (wasState == FormWindowState.Maximized) WindowState = wasState; } PerformLayout(); Fit(); Front();
        }
        public override void OnTheme() { base.OnTheme(); if (strip == null) return; foreach (Control c in new Control[] { bar, foot, host, strip }) c.BackColor = Theme.Back; foreach (Tab t in tabs) Browser.Look(t); }

        // ---- tabs ----
        public void Add(Tab t) { tabs.Add(t); if (cur == null) cur = t; Refresh(t); }
        public new void Shown(Tab t) { if (cur == t || !tabs.Contains(t)) return; cur = t; typing = false; Refresh(t); if (Browser.IsStart(t.Url)) url.Box.Focus(); }
        public void Search() { foreach (Tab t in tabs) if (t != cur) Browser.Peek(t, true); }
        public void Drop(Tab t) { int k = tabs.IndexOf(t); tabs.Remove(t); if (cur == t) { cur = tabs.Count == 0 ? null : tabs[Math.Min(k, tabs.Count - 1)]; if (cur != null) Pick(cur); } strip.Invalidate(); }
        void Pick(Tab t) { cur = t; typing = false; Browser.Core.Call("Target.activateTarget", new Pack("targetId", t.Id), null, delegate { if (cur == t && !typing) Front(); }); Refresh(t); }
        void Shut(Tab t) { t.Closing = DateTime.Now; Browser.Core.Call("Page.close", null, t.Session, null); }
        void Reload(Tab t) { Browser.Core.Call("Page.reload", null, t.Session, null); }
        void Go(string u) { if (cur == null) return; if (u.StartsWith("chrome://settings") || cur.Session.Length == 0) { Open(u); return; } Browser.Core.Call("Page.navigate", new Pack("url", u), cur.Session, null); }
        public void Open(string u)
        {
            MethodInvoker make = delegate { bool blank = u == null; Browser.Core.Call("Target.createTarget", new Pack("url", u ?? Browser.Start(Private)), null, delegate(Dictionary<string, object> r) { if (r == null) return; string id = Pack.Str(r, "targetId"); Browser.Core.Call("Target.activateTarget", new Pack("targetId", id), null, delegate { Tab t = tabs.Find(delegate(Tab x) { return x.Id == id; }); if (t != null) { cur = t; Refresh(t); } if (blank) { typing = false; url.Text = ""; url.Box.Focus(); } }); }); };
            if (Private) { Browser.Core.Call("Runtime.evaluate", new Pack("expression", "window.open(" + Pack.Quote(u ?? Browser.Start(true)) + ",'_blank','noopener')", "userGesture", true), cur.Session, null); return; } if (cur != null) Browser.Core.Call("Target.activateTarget", new Pack("targetId", cur.Id), null, delegate { make(); }); else make(); // a new tab joins the window used last
        }
        public void Refresh(Tab t)
        {
            if (t.Busy && !clock.Enabled) clock.Start(); strip.Invalidate(); if (t != cur || t == null) return; Text = t.Name + (Private ? " (Private)" : "") + " - Internet"; back.Enabled = t.Back; fwd.Enabled = t.Forward; load.Glyph = t.Busy ? "close" : "refresh"; bool st = Browser.IsStart(t.Url), ok = t.Safe == "secure"; safe.Glyph = st ? "search" : ok ? "lock" : t.Url.StartsWith("http") ? "unlock" : "note"; tip.SetToolTip(safe, st ? "" : ok ? "This connection is private" : t.Url.StartsWith("http") ? "This connection isn't private" : ""); star.Glyph = Web.Starred(t.Url) != null ? "starred" : "star"; foreach (Control c in bar.Controls) c.Invalidate(); Address();
        }
        void Address() { Hear(); if (cur == null || typing) return; string u = Browser.IsStart(cur.Url) ? "" : cur.Url; if (u.StartsWith("https://")) u = u.Substring(8); if (u.EndsWith("/") && u.IndexOf('/') == u.Length - 1) u = u.Substring(0, u.Length - 1); if (url.Text != u) url.Text = u; }
        void Trust() { if (Browser.IsStart(cur.Url)) { url.Box.Focus(); return; } bool ok = cur.Safe == "secure"; string h; try { h = new Uri(cur.Url).Host; } catch (UriFormatException) { h = cur.Url; } Msg.Show(this, ok ? "Private connection" : "Not private", ok ? "Your connection to " + h + " is encrypted, so nobody on the way can read or change what you send. It doesn't mean the site itself is honest." : "What you send to " + h + " could be read or changed by others. Don't type passwords or card numbers here.", ok ? "security" : "warning"); }
        void Star() { string f = Web.Starred(cur.Url); if (Browser.IsStart(cur.Url)) return; if (f != null) { if (!Msg.Confirm(this, "Remove favorite", "Remove " + Path.GetFileNameWithoutExtension(f) + " from Favorites?", "Remove", false)) return; Web.Unstar(f); } else { string n = Prompt.Ask(this, "Add to Favorites", "Name", cur.Name, "Add"); if (string.IsNullOrEmpty(n)) return; Web.Star(n, cur.Url); } Refresh(cur); }
        /// <summary>The bar for finding words on the page.</summary>
        void Seek()
        {
            if (seek == null)
            {
                seek = new GlassPanel(); seek.BackColor = Theme.Back; seek.Dock = DockStyle.Top; seek.Height = 40; seekBox = new TextField("Find on this page", "search"); seekBox.SetBounds(2, 4, 300, 30); seekNo = new Label(); seekNo.AutoSize = true; seekNo.BackColor = Color.Transparent; seekNo.ForeColor = Theme.Sub; seekNo.Location = new Point(386, 12);
                FlatButton up = Btn("up", "Previous (Shift+Enter)", delegate { Look(true, false); }), down = Btn("down", "Next (Enter)", delegate { Look(false, false); }), shut = Btn("close", "Close (Esc)", delegate { SeekOff(); }); up.Location = new Point(308, 4); down.Location = new Point(342, 4); shut.Anchor = AnchorStyles.Top | AnchorStyles.Right; shut.Location = new Point(seek.Width - 34, 4);
                seek.Controls.AddRange(new Control[] { seekBox, up, down, seekNo, shut }); seekBox.Box.TextChanged += delegate { Look(false, true); };
                seekBox.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Look(e.Shift, false); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; SeekOff(); } };
                Controls.Add(seek); Controls.SetChildIndex(seek, 1);
            }
            seek.Visible = true; seekBox.Box.Focus(); seekBox.Box.SelectAll();
        }
        void SeekOff() { if (seek != null) seek.Visible = false; Front(); }
        void Look(bool back, bool fresh)
        {
            string q = seekBox.Text; if (q.Length == 0) { seekNo.Text = ""; return; }
            Browser.Ask(cur, "(()=>{" + (fresh ? "const s=getSelection();if(s.rangeCount)s.collapseToStart();" : "") + "return window.find(" + Pack.Quote(q) + ",false," + (back ? "true" : "false") + ",true)?'y':'n'})()", delegate(string v) { if (!IsDisposed) seekNo.Text = v == "n" ? "Not found" : ""; });
        }
        void Print() { Front(); Browser.Core.Call("Runtime.evaluate", new Pack("expression", "setTimeout(()=>print(),0)"), cur.Session, null); }
        void SavePage()
        {
            Tab t = cur; Browser.Core.Call("Page.captureSnapshot", new Pack("format", "mhtml"), t.Session, delegate(Dictionary<string, object> r)
            {
                if (IsDisposed) return; if (r == null) { Msg.Show(this, "This page can't be saved", "The browser couldn't make a copy of it.", "warning"); return; } string n = t.Title; foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' '); if (n.Length > 80) n = n.Substring(0, 80);
                using (SaveFileDialog d = new SaveFileDialog()) { d.Filter = "Web page with its pictures|*.mhtml"; d.DefaultExt = "mhtml"; d.FileName = n.Trim(); if (d.ShowDialog(this) != DialogResult.OK) return; try { File.WriteAllText(d.FileName, Pack.Str(r, "data"), new UTF8Encoding(false)); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Msg.Show(this, "The page wasn't saved", e.Message, "warning"); } }
            });
        }
        /// <summary>One step larger or smaller, or back to normal. The engine zooms for Ctrl and the mouse wheel, and remembers it for the site.</summary>
        void Zoom(int way) { Tab t = cur; if (way != 0) Wheel(way); else Normal(t, 12); }
        [DllImport("user32")] static extern bool GetKeyboardState(byte[] k);
        [DllImport("user32")] static extern bool SetKeyboardState(byte[] k);
        void Wheel(int way)
        {
            if (frame == IntPtr.Zero) return; Front(); byte[] was = new byte[256], now; GetKeyboardState(was); now = (byte[])was.Clone(); for (int i = 0x10; i < 0x13; i++) now[i] = 0; for (int i = 0xA0; i < 0xA6; i++) now[i] = 0; now[0x11] = now[0xA2] = 0x80; Point at = host.PointToScreen(new Point(4, host.ClientSize.Height / 2)); IntPtr r;
            SetKeyboardState(now); try { Native.SendMessageTimeout(frame, 0x20A, new IntPtr((way > 0 ? 120 : -120) << 16 | 8), new IntPtr(at.Y << 16 | at.X & 0xFFFF), 2, 500, out r); } finally { SetKeyboardState(was); }
        }
        void Normal(Tab t, int left)
        {
            Browser.Ask(t, "''+Math.round(devicePixelRatio*100)", delegate(string v) { int z; if (IsDisposed || left == 0 || t != cur || !int.TryParse(v, out z)) return; using (Graphics g = CreateGraphics()) z = (int)(z * 96 / g.DpiX); if (Math.Abs(z - 100) < 3) return; Wheel(z > 100 ? -1 : 1); Timer w = new Timer(); w.Interval = 250; w.Tick += delegate { w.Dispose(); Normal(t, left - 1); }; w.Start(); });
        }
        void More(Control at)
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; Key(t, "New tab", "add", "Ctrl+T", delegate { Open(null); }); Key(t, "New window", "open", "Ctrl+N", delegate { Browser.NewWindow(null, false); }); Key(t, "New private window", "shield", "Ctrl+Shift+N", delegate { Browser.NewWindow(null, true); }); Ui.Sep(t); Key(t, "History", "note", "Ctrl+H", delegate { Open("chrome://history"); }); Key(t, "Downloads", "save", "Ctrl+J", delegate { Shell.Open(this, Browser.Folder); }); Ui.Item(t, "Clear browsing data...", "delete", delegate { if (!Msg.Confirm(this, "Clear browsing data", "Clear the addresses XPerienceME suggests, and open the page where you choose what else to remove?", "Clear", false)) return; Web.Forget(); foreach (BrowserWindow w in Browser.Windows) w.url.Box.AutoCompleteCustomSource = Web.Hints(); Open("chrome://settings/clearBrowserData"); }); Ui.Sep(t);
            Key(t, "Find on this page", "search", "Ctrl+F", delegate { Seek(); }); Key(t, "Print...", "print", "Ctrl+P", delegate { Print(); }); Key(t, "Save page as...", null, "Ctrl+S", delegate { SavePage(); }); Key(t, "Zoom in", null, "Ctrl+Plus", delegate { Zoom(1); }); Key(t, "Zoom out", null, "Ctrl+Minus", delegate { Zoom(-1); }); Key(t, "Normal size", null, "Ctrl+0", delegate { Zoom(0); }); Key(t, "Full screen", "max", "F11", delegate { byKey = !byKey; Wide(byKey); }); Ui.Sep(t);
            Ui.Item(t, "Open in Internet Explorer", "open", delegate { WinApps.Original(this, "iexplore.exe", cur.Url); }).Enabled = cur.Url.StartsWith("http") && File.Exists(WinApps.Real("iexplore.exe") ?? ""); Ui.Item(t, "Browser settings", "gear", delegate { Shell.Tool("/control browser"); }); Ui.Item(t, "Site settings and extensions", null, delegate { Open("chrome://settings"); }); Ui.Item(t, "About", null, delegate { Msg.Show(this, "About", "Pages are shown by Supermium " + Engine.Version + ", made by win32ss from the Chromium project's open source code. The window around them is XPerienceME.", "internet"); }); m.Show(at, new Point(at.Width - m.PreferredSize.Width, at.Height + 2));
        }
        static void Key(ToolStripItemCollection t, string s, string glyph, string key, MethodInvoker go) { Ui.Item(t, s, glyph, go).ShortcutKeyDisplayString = key; }

        // ---- downloads ----
        public void Loads()
        {
            List<Fetch> l = Fetch.All.FindAll(delegate(Fetch x) { return x.Win == this && !x.Gone; }); if (l.Count > 4) l.RemoveRange(0, l.Count - 4); foot.Visible = l.Count > 0 && !wide; if (l.Count == 0) return; string sig = ""; foreach (Fetch d in l) sig += d.Id + d.State; if ((string)foot.Tag == sig) { foreach (Control c in foot.Controls) { Fetch d = c.Tag as Fetch; if (d != null) { c.Text = Label(d); c.Invalidate(); } } return; } foot.Tag = sig; foreach (Control c in new List<Control>(Each(foot))) { foot.Controls.Remove(c); c.Dispose(); } int x0 = 2; foreach (Fetch d in l)
            {
                Fetch k = d; FlatButton b = new FlatButton(Label(d), d.Done ? "check" : d.State == "canceled" ? "close" : "save", null); b.Tag = d; b.Chevron = true; b.Width = 210; b.Location = new Point(x0, 8); x0 += 216; b.Click += delegate { ContextMenuStrip m = Ui.Menu(); if (k.Done) { Ui.Item(m.Items, "Open", "open", delegate { OpenLoad(k); }); Ui.Item(m.Items, "Show in folder", "newfolder", delegate { Shell.Open(this, Path.GetDirectoryName(k.Where)); }); } else if (k.State == "inProgress") Ui.Item(m.Items, "Stop", "stop", delegate { Browser.Core.Call("Browser.cancelDownload", new Pack("guid", k.Id), null, null); }); else Ui.Item(m.Items, "Try again", "refresh", delegate { k.Gone = true; Go(k.Url); Loads(); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Hide", "close", delegate { k.Gone = true; foot.Tag = null; Loads(); }); m.Show(b, new Point(0, -m.PreferredSize.Height - 2)); }; foot.Controls.Add(b);
            }
            FlatButton hide = new FlatButton("", "close", delegate { foreach (Fetch d in l) if (d.State != "inProgress") d.Gone = true; foot.Tag = null; Loads(); }); hide.Quiet = true; hide.Size = new Size(30, 28); hide.Anchor = AnchorStyles.Top | AnchorStyles.Right; hide.Location = new Point(foot.ClientSize.Width - 32, 8); foot.Controls.Add(hide); hide.BringToFront();
        }
        static IEnumerable<Control> Each(Control c) { foreach (Control k in c.Controls) yield return k; }
        static string Label(Fetch d) { string n = d.Name.Length > 20 ? d.Name.Substring(0, 13) + "..." + d.Name.Substring(d.Name.Length - 5) : d.Name; return n + "  " + d.Status; }
        void OpenLoad(Fetch d) { if (!File.Exists(d.Where)) { Msg.Show(this, "Downloads", "This file has been moved or deleted.", "warning"); return; } string x = Path.GetExtension(d.Where).ToLowerInvariant(); if (".exe.msi.bat.cmd.com.scr.vbs.js.pif.reg.hta.cpl.jar.msp.wsf.lnk.".IndexOf(x + ".") >= 0 && x.Length > 0) { string h; try { h = new Uri(d.Url).Host; } catch (UriFormatException) { h = "the internet"; } if (!Msg.Confirm(this, "Run this program?", d.Name + " came from " + h + ". Programs can change or damage your computer. Run it only if you trust where it came from.", "Run", true)) return; } Shell.Open(this, d.Where); }

        // ---- closing ----
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Remember(); if (!Browser.Leaving && tabs.Count > 0 && Browser.Windows.Contains(this)) { if (e.CloseReason != CloseReason.WindowsShutDown) { e.Cancel = true; if (shutting) return; if (tabs.Count > 1 && !Msg.Confirm(this, "Close all tabs?", "This window has " + tabs.Count + " tabs open.", "Close all", false)) return; shutting = true; foreach (Tab t in tabs.ToArray()) Shut(t); Timer again = new Timer(); again.Interval = 1500; again.Tick += delegate { again.Dispose(); shutting = false; }; again.Start(); } } base.OnFormClosing(e); // a page may ask to stay, so the window goes only once its tabs have
        }
        void Remember() { if (wide || WindowState == FormWindowState.Minimized) return; Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; if (r.Width == Settings.WebWidth && r.Height == Settings.WebHeight) return; Settings.WebWidth = r.Width; Settings.WebHeight = r.Height; Settings.Save(); }
        public void Done() { Loose(); clock.Dispose(); settle.Dispose(); watch.Dispose(); tip.Dispose(); frame = IntPtr.Zero; Close(); Dispose(); }
    }

    /// <summary>Addresses, favourites and the first page. Favourites are the same ones Internet Explorer uses.</summary>
    internal static class Web
    {
        public static readonly string[] Engines = { "DuckDuckGo|https://duckduckgo.com/?q=", "Google|https://www.google.com/search?q=", "Bing|https://www.bing.com/search?q=", "Startpage|https://www.startpage.com/do/search?q=", "Ecosia|https://www.ecosia.org/search?q=" };
        public static string SearchUrl { get { foreach (string s in Engines) if (s.StartsWith(Settings.WebSearch + "|")) return s.Split('|')[1]; return Engines[0].Split('|')[1]; } }
        public static string Address(string s)
        {
            s = s.Trim().Trim('"'); if (s.Length == 0) return Browser.Start(); string low = s.ToLowerInvariant(); foreach (string p in new string[] { "http://", "https://", "file:", "chrome://", "about:", "view-source:", "chrome-extension://" }) if (low.StartsWith(p)) return s; if (s.Length > 2 && (s[1] == ':' && (s[2] == '\\' || s[2] == '/') || s.StartsWith("\\\\"))) try { return new Uri(s).AbsoluteUri; } catch (UriFormatException) { }
            string host = s.Split('/', '?', '#')[0]; int port = host.LastIndexOf(':'); int n; if (port > 0 && int.TryParse(host.Substring(port + 1), out n)) host = host.Substring(0, port); bool site = s.IndexOf(' ') < 0 && host.IndexOf(':') < 0 && (Util.Same(host, "localhost") || port > 0 && host.Length > 0 || host.IndexOf('.') > 0 && !host.EndsWith(".") && host.IndexOf("..") < 0 && !low.StartsWith("javascript"));
            return site ? (Util.Same(host, "localhost") || System.Text.RegularExpressions.Regex.IsMatch(host, @"^(127|10|192\.168)\.[\d.]+$") ? "http://" : "https://") + s : SearchUrl + Uri.EscapeDataString(s);
        }
        // ---- favourites ----
        public static string Favorites { get { return Environment.GetFolderPath(Environment.SpecialFolder.Favorites); } }
        static string UrlOf(string f) { try { bool on = false; foreach (string s in File.ReadAllLines(f, Encoding.Default)) { if (s.StartsWith("[")) on = Util.Same(s.Trim(), "[InternetShortcut]"); else if (on && s.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) return s.Substring(4).Trim(); } } catch (IOException) { } catch (UnauthorizedAccessException) { } return ""; }
        static string[] Files(string d, bool all) { try { return Directory.Exists(d) ? Directory.GetFiles(d, "*.url", all ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly) : new string[0]; } catch (IOException) { return new string[0]; } catch (UnauthorizedAccessException) { return new string[0]; } }
        static bool Page(string u) { return u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase); }
        static Dictionary<string, string> stars; static DateTime starsAt;
        public static string Starred(string u) { if (stars == null || DateTime.Now - starsAt > TimeSpan.FromSeconds(20)) { stars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string f in Files(Favorites, true)) stars[UrlOf(f).TrimEnd('/')] = f; starsAt = DateTime.Now; } string r; return stars.TryGetValue(u.TrimEnd('/'), out r) && u.Length > 0 ? r : null; }
        public static void Star(string name, string u) { foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' '); name = name.Trim('.', ' '); if (name.Length > 80) name = name.Substring(0, 80).Trim(); if (name.Length == 0) name = "Favorite"; try { Directory.CreateDirectory(Favorites); File.WriteAllText(FileOps.Unique(Favorites, name, ".url"), "[InternetShortcut]\r\nURL=" + new Uri(u).AbsoluteUri + "\r\n", Encoding.Default); } catch (IOException e) { Log.Error("Favorite", e); } catch (UnauthorizedAccessException e) { Log.Error("Favorite", e); } catch (UriFormatException) { } stars = null; }
        public static void Unstar(string f) { FileOps.Delete(null, new List<string>(new string[] { f }), false); stars = null; }
        public static void Menu(ToolStripItemCollection t, string dir, Setter<string> go, int deep)
        {
            string[] ds; try { ds = Directory.Exists(dir) ? Directory.GetDirectories(dir) : new string[0]; } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; } int n = 0;
            foreach (string d in ds) { if (deep > 3 || ++n > 40) break; ToolStripMenuItem i = Ui.Item(t, Path.GetFileName(d).Replace("&", "&&"), "newfolder", null); Menu(i.DropDownItems, d, go, deep + 1); if (i.DropDownItems.Count == 0) t.Remove(i); } foreach (string f in Files(dir, false)) { if (++n > 60) break; string u = UrlOf(f); if (Page(u)) Ui.Item(t, Path.GetFileNameWithoutExtension(f).Replace("&", "&&"), "star", delegate { go(u); }); }
        }
        // ---- places visited, for suggestions ----
        class Seen { public string Url, Title; public int Times; } static readonly List<Seen> seen = new List<Seen>(); static bool changed;
        static string Book { get { return Path.Combine(Engine.Profile, "visited.txt"); } }
        public static void Read() { try { if (File.Exists(Book)) foreach (string s in File.ReadAllLines(Book)) { string[] f = s.Split('\t'); int n; if (f.Length == 3 && int.TryParse(f[0], out n)) { Seen x = new Seen(); x.Times = n; x.Url = f[1]; x.Title = f[2]; seen.Add(x); } } } catch (IOException) { } }
        public static void Write() { if (!changed) return; try { StringBuilder b = new StringBuilder(); foreach (Seen s in seen) b.Append(s.Times).Append('\t').Append(s.Url).Append('\t').AppendLine(s.Title.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')); File.WriteAllText(Book, b.ToString()); changed = false; } catch (IOException e) { Log.Error("Visited pages", e); } }
        static string last = "";
        public static void Visit(string u, string title) { if (!Page(u) || u.Length > 500 || title.Length == 0 || u == last) return; last = u; Seen s = seen.Find(delegate(Seen x) { return x.Url == u; }); if (s != null) seen.Remove(s); else { s = new Seen(); s.Url = u; } s.Times++; s.Title = title; seen.Add(s); if (seen.Count > 500) seen.RemoveAt(0); changed = true; Write(); }
        public static void Forget() { seen.Clear(); last = ""; changed = true; Write(); }
        public static AutoCompleteStringCollection Hints() { AutoCompleteStringCollection c = new AutoCompleteStringCollection(); foreach (Seen s in seen) { string u = s.Url; c.Add(u); int k = u.IndexOf("://"); if (k > 0) { u = u.Substring(k + 3); c.Add(u); if (u.StartsWith("www.")) c.Add(u.Substring(4)); } } return c; }
        static string Html(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }
        static string Css(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }
        public static string StartPage(bool hidden)
        {
            StringBuilder b = new StringBuilder(); if (!hidden) { List<string> used = new List<string>(); foreach (string f in Files(Favorites, false)) if (used.Count < 8 && Page(UrlOf(f))) Tile(b, UrlOf(f), Path.GetFileNameWithoutExtension(f), used); List<Seen> top = new List<Seen>(seen); top.Sort(delegate(Seen x, Seen y) { return y.Times.CompareTo(x.Times); }); foreach (Seen s in top) if (used.Count < 12) Tile(b, s.Url, s.Title, used); }
            string act = SearchUrl.Substring(0, SearchUrl.IndexOf('?')), q = SearchUrl.Substring(SearchUrl.IndexOf('?') + 1).TrimEnd('='); bool dk = Settings.DarkMode; Color ac = Theme.Accent;
            return "<!doctype html><meta charset=utf-8><meta name=color-scheme content=" + (dk ? "dark" : "light") + "><title>New tab</title><style>*{box-sizing:border-box}body{margin:0;min-height:100vh;font:15px Tahoma,sans-serif;color:" + Css(Theme.Text) + ";background:radial-gradient(900px 500px at 85% -10%," + Css(Theme.Mix(Theme.Back, ac, dk ? .55 : .4)) + ",transparent),radial-gradient(800px 500px at 0 110%," + Css(Theme.Mix(Theme.Back, ac, dk ? .3 : .22)) + ",transparent)," + Css(Theme.Back) + ";display:flex;flex-direction:column;align-items:center;padding:12vh 20px 40px}h1{font-weight:400;font-size:30px;margin:0 0 26px}form{width:min(620px,100%)}input{width:100%;height:50px;border-radius:25px;border:1px solid " + (dk ? "#ffffff2e" : "#0000001f") + ";background:" + (dk ? "#ffffff17" : "#ffffffb8") + ";color:inherit;font:inherit;padding:0 24px;outline:0}input:focus{border-color:" + Css(ac) + "}main{display:grid;grid-template-columns:repeat(auto-fill,minmax(130px,1fr));gap:12px;width:min(760px,100%);margin-top:40px}a{display:flex;flex-direction:column;align-items:center;gap:10px;padding:18px 10px;border-radius:12px;text-decoration:none;color:inherit;background:" + (dk ? "#ffffff0f" : "#ffffff8c") + ";border:1px solid " + (dk ? "#ffffff1a" : "#00000012") + "}a:hover,a:focus-visible{background:" + (dk ? "#ffffff26" : "#ffffffe0") + "}b{width:40px;height:40px;border-radius:10px;display:grid;place-items:center;font-size:19px;color:" + Css(Theme.On(ac)) + ";background:" + Css(ac) + "}span{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:13px}p{max-width:560px;text-align:center;line-height:1.6;opacity:.8}</style><h1>" + (hidden ? "Private window" : "Where to?") + "</h1><form action=\"" + Html(act) + "\"><input name=\"" + q + "\" placeholder=\"Search with " + Html(Settings.WebSearch) + "\" autocomplete=off aria-label=Search></form>" + (hidden ? "<p>Pages you visit here, their cookies and what you type are forgotten when you close this window. Files you download stay. Your internet provider and the sites themselves can still see your visit.</p>" : "<main>" + b + "</main>");
        }
        static void Tile(StringBuilder b, string u, string name, List<string> used) { string h; try { h = new Uri(u).Host; } catch (UriFormatException) { return; } if (h.StartsWith("www.")) h = h.Substring(4); if (h.Length == 0 || used.Contains(h)) return; used.Add(h); b.Append("<a href=\"" + Html(u) + "\" title=\"" + Html(u) + "\"><b>" + Html(h.Substring(0, 1).ToUpperInvariant()) + "</b><span>" + Html(name.Length > 0 ? name : h) + "</span></a>"); }
    }

    /// <summary>Makes links, web pages and Internet Explorer's own shortcuts open here. Everything changed is noted down first and can be put back.</summary>
    internal static class WebLinks
    {
        const string IeMain = @"Software\Microsoft\Internet Explorer\Main", Growth = "TabProcGrowth", Own = @"Software\XPerienceME\Browser", Classes = @"Software\Classes\"; static readonly string[] verbs = { @"http\shell\open", @"https\shell\open", @"htmlfile\shell\open", @"htmlfile\shell\opennew", @"mhtmlfile\shell\open", @"mhtmlfile\shell\opennew" };
        public static bool On { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Own)) return k != null; } }
        [DllImport("shell32")] static extern void SHChangeNotify(int ev, uint f, IntPtr a, IntPtr b);
        public static void Enable()
        {
            Setup.RequireXp(); if (!Engine.Ready) throw new IOException("Add the browser engine first."); bool fresh = !On; using (RegistryKey own = Registry.CurrentUser.CreateSubKey(Own)) foreach (string v in verbs) foreach (string part in new string[] { "command", "ddeexec" })
            {
                string path = Classes + v + "\\" + part; if (fresh) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path)) { object was = k == null ? null : k.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (was != null) own.SetValue(path, was); } using (RegistryKey k = Registry.CurrentUser.CreateSubKey(path)) k.SetValue("", part == "command" ? "\"" + Setup.ExePath + "\" /browse \"%1\"" : ""); // an empty ddeexec stops Windows from asking Internet Explorer to do it
            }
            // Internet Explorer starts itself again for its tabs, which the replacement would catch, and it then waits for them forever. One process for all avoids that.
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(Own)) using (RegistryKey m = Registry.CurrentUser.CreateSubKey(IeMain)) { if (fresh) { object was = m.GetValue(Growth); if (was != null) own.SetValue(Growth, was); } m.SetValue(Growth, 0); }
            WinApps.Hook("iexplore.exe"); SHChangeNotify(0x8000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        public static void Restore()
        {
            WinApps.Unhook("iexplore.exe"); if (!On) return; using (RegistryKey own = Registry.CurrentUser.OpenSubKey(Own)) foreach (string v in verbs) foreach (string part in new string[] { "command", "ddeexec" })
            {
                string path = Classes + v + "\\" + part; object was = own.GetValue(path, null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (was != null) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(path)) k.SetValue("", was); continue; } for (string p = path; p.Length > Classes.Length; p = p.Substring(0, p.LastIndexOf('\\'))) { bool empty; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(p)) empty = k != null && (p == path ? k.SubKeyCount == 0 : k.SubKeyCount == 0 && k.ValueCount == 0); if (!empty) break; Registry.CurrentUser.DeleteSubKey(p, false); }
            }
            using (RegistryKey own = Registry.CurrentUser.OpenSubKey(Own)) using (RegistryKey m = Registry.CurrentUser.CreateSubKey(IeMain)) { object was = own.GetValue(Growth); if (was != null) m.SetValue(Growth, was); else m.DeleteValue(Growth, false); }
            Registry.CurrentUser.DeleteSubKeyTree(Own); SHChangeNotify(0x8000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        public static Control Page(ControlPanel w)
        {
            SettingsPage p = new SettingsPage(); p.Title("Browser", "A modern browser in place of Internet Explorer. Supermium shows the pages, and XPerienceME provides the window"); bool ready = Engine.Ready; FlatButton add = new FlatButton(ready ? "Change..." : "Choose file...", null, null); if (!ready) add.Primary = true; add.Click += delegate
            {
                string f = ready ? null : Engine.Find(); if (f == null || !Msg.Confirm(w, "Add the browser engine", "Use " + f + "?", "Use it", false)) using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = "Supermium zip file|*.zip"; d.Title = "Choose supermium_..._32_nonsetup.zip"; if (d.ShowDialog(w) != DialogResult.OK) return; f = d.FileName; } add.Enabled = false; add.Text = "Adding..."; add.Invalidate(); Net.Work(w, delegate { Engine.Install(f); }, delegate(string err) { if (err != null) Msg.Show(w, "Couldn't add it", err, "error"); else if (!On && Msg.Confirm(w, "Use the new browser?", "Open links, web pages and Internet Explorer's shortcuts in the new browser?", "Use it", false)) w.Allow(new MethodInvoker(Enable)); w.Defer("browser"); });
            }; p.Row(ready ? "Supermium " + Engine.Version : "The browser engine isn't here yet", ready ? "By win32ss, from the Chromium project's open source code" : "On a newer computer, open github.com/win32ss/supermium/releases and download the file ending in 32_nonsetup.zip. Bring it here on a USB stick and choose it", add); if (!ready) return p;
            Toggle t = new Toggle(On && WinApps.Hooked("iexplore.exe")); t.Changed += delegate { w.Allow(t.Checked ? new MethodInvoker(Enable) : Restore); w.Defer("browser"); }; p.Row("Replace Internet Explorer", "Links, web pages and its shortcuts open here. Internet Explorer stays for sites that need it", t); p.Link("Open the browser", null, "Open", delegate { Shell.Tool("/browse"); });
            p.Section("Browsing"); string[] en = Array.ConvertAll<string, string>(Web.Engines, delegate(string s) { return s.Split('|')[0]; }); p.Pick("Search with", "Used when you type words instead of an address", en, Math.Max(0, Array.IndexOf(en, Settings.WebSearch)), delegate(int i) { Settings.WebSearch = en[i]; }); TextField h = new TextField("New tab page", null); h.Width = 230; h.Text = Settings.WebHome; h.Box.Leave += delegate { if (h.Text.Trim() != Settings.WebHome) { Settings.WebHome = h.Text.Trim(); Settings.Save(); } }; p.Row("Home page", "Leave empty for the page with your favorites", h);
            p.Link("Save downloads in", Settings.WebDownloads.Length > 0 ? Settings.WebDownloads : "My Documents\\Downloads", "Change...", delegate { using (FolderBrowserDialog d = new FolderBrowserDialog()) if (d.ShowDialog(w) == DialogResult.OK) { Settings.WebDownloads = d.SelectedPath; Settings.Save(); w.Defer("browser"); } }); p.Check("Use the graphics card", "Turn off if pages stay blank or flicker. Takes effect the next time the browser starts", Settings.WebGpu, delegate(bool v) { Settings.WebGpu = v; }); return p;
        }
    }
}
