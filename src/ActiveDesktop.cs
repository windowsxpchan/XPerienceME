using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>One web page on the desktop, kept as a line of webitems.txt.</summary>
    internal class WebData
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12), Url = "", Name = ""; public Rectangle R = new Rectangle(0, 0, 480, 390); public int Every = 30, Zoom = 100; public bool Locked;
        /// <summary>Minutes between two refreshes. 0 keeps the page running, -1 waits to be asked.</summary>
        public static readonly int[] Times = { 0, 5, 15, 30, 60, 360, 1440, -1 };
        public static readonly string[] TimeNames = { "Live", "Every 5 minutes", "Every 15 minutes", "Every 30 minutes", "Every hour", "Every 6 hours", "Every day", "Only when I ask" };
        static string Clean(string s) { return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
        public string Line() { return string.Join("\t", new string[] { Id, Clean(Url), Clean(Name), "" + R.X, "" + R.Y, "" + R.Width, "" + R.Height, "" + Every, "" + Zoom, "" + Locked }); }
        public static WebData Parse(string s)
        {
            string[] f = s.Trim('\r', '\n').Split('\t'); if (f.Length != 10 || f[0].Length == 0 || !IsPage(f[1])) return null; foreach (char c in f[0]) if (!char.IsLetterOrDigit(c)) return null; WebData d = new WebData(); d.Id = f[0]; d.Url = f[1]; d.Name = f[2];
            try { d.R = new Rectangle(int.Parse(f[3]), int.Parse(f[4]), Util.Clamp(int.Parse(f[5]), WebItem.Least.Width, 4000), Util.Clamp(int.Parse(f[6]), WebItem.Least.Height, 4000)); d.Every = int.Parse(f[7]); d.Zoom = Util.Clamp(int.Parse(f[8]), 25, 300); d.Locked = bool.Parse(f[9]); } catch (FormatException) { return null; } catch (OverflowException) { return null; }
            if (Array.IndexOf(Times, d.Every) < 0) d.Every = 30; return d;
        }
        /// <summary>Only addresses that show a page. Anything else could start something.</summary>
        public static bool IsPage(string u) { foreach (string p in new string[] { "http://", "https://", "file:///" }) if (u.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        public string Title { get { if (Name.Length > 0) return Name; return Host(Url); } }
        public static string Host(string url) { try { Uri u = new Uri(url); return u.IsFile ? Path.GetFileName(u.LocalPath) : u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host; } catch (UriFormatException) { return url; } }

        static string File_ { get { return Path.Combine(Settings.Dir, "webitems.txt"); } }
        /// <summary>Every item, or null when the file is there but can't be read, so that it isn't replaced by an empty one.</summary>
        public static List<WebData> ReadAll() { string t = Util.ReadShared(File_); if (t == null) return File.Exists(File_) ? null : new List<WebData>(); List<WebData> l = new List<WebData>(); foreach (string s in t.Split('\n')) { WebData d = Parse(s); if (d != null) l.Add(d); } return l; }
        public delegate void Change(List<WebData> all);
        /// <summary>The desktop and the settings windows are separate programs, so each change starts from what the file says now.</summary>
        public static void Edit(Change c)
        {
            using (Mutex m = new Mutex(false, "XPerienceME.WebItems"))
            {
                bool mine = false; try { try { mine = m.WaitOne(3000, false); } catch (AbandonedMutexException) { mine = true; } List<WebData> l = ReadAll(); if (l == null) { Log.Write("webitems.txt couldn't be read, so it isn't overwritten"); return; } c(l); StringBuilder s = new StringBuilder(); foreach (WebData d in l) s.Append(d.Line()).Append("\r\n"); string tmp = File_ + ".tmp"; File.WriteAllText(tmp, s.ToString(), Encoding.UTF8); if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_); }
                catch (IOException e) { Log.Error("Saving web items", e); } catch (UnauthorizedAccessException e) { Log.Error("Saving web items", e); } finally { if (mine) m.ReleaseMutex(); }
            }
        }
        public void Keep() { Edit(delegate(List<WebData> l) { int i = l.FindIndex(delegate(WebData x) { return x.Id == Id; }); if (i >= 0) l[i] = this; else l.Add(this); }); }
        public void Forget() { Edit(delegate(List<WebData> l) { l.RemoveAll(delegate(WebData x) { return x.Id == Id; }); }); }
    }

    /// <summary>A page the engine draws without a window. Its picture is all the desktop needs.</summary>
    internal class LivePage
    {
        public string Url, Key; public Size Size; public int Every, Zoom; public DateTime Due; public Bitmap Pic; public string Title = "", Error; public bool Closed;
        public event MethodInvoker Painted;
        internal string Target = "", Session = ""; internal DateTime Began, Loaded; internal bool Busy, Shooting, Frozen; internal int Ack = -1;
        internal bool Open { get { return Busy || Target.Length > 0; } }
        public bool Live { get { return Every == 0; } }
        public bool Loading { get { return Busy; } }
        public string Cache { get { return Path.Combine(Folder, Key + ".jpg"); } }
        internal string TitleFile { get { return Path.Combine(Folder, Key + ".txt"); } }
        public static string Folder { get { return Path.Combine(Settings.Dir, "Web"); } }
        /// <summary>Shows the last picture until the page has been drawn again.</summary>
        public void Recall() { try { if (File.Exists(TitleFile)) Title = File.ReadAllText(TitleFile, Encoding.UTF8); if (File.Exists(Cache)) Show(File.ReadAllBytes(Cache)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public bool Show(byte[] b)
        {
            Bitmap n; try { using (Image i = Image.FromStream(new MemoryStream(b))) { n = new Bitmap(i.Width, i.Height, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(n)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(i, new Rectangle(0, 0, n.Width, n.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel); } } } catch (ArgumentException) { return false; } catch (OutOfMemoryException) { return false; } catch (System.Runtime.InteropServices.ExternalException) { return false; }
            if (Pic != null) Pic.Dispose(); Pic = n; Tell(); return true;
        }
        public void Tell() { if (Painted != null) Painted(); }
    }

    /// <summary>
    /// Runs one windowless engine for all web pages on the desktop. It draws one page at a time and leaves again when no page
    /// is live, so pages that refresh now and then cost no memory in between.
    /// </summary>
    internal class WebHost
    {
        readonly Control ui; readonly List<LivePage> pages = new List<LivePage>(); readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer(), acks = new System.Windows.Forms.Timer(); Engine engine; DateTime from, idle; volatile bool stopping; bool covered, ended; int failures; string agent = "";
        public WebHost(Control c)
        {
            ui = c; from = DateTime.UtcNow.AddSeconds(Environment.TickCount < 180000 ? 20 : 3); // other things matter more while Windows is still starting
            tick.Interval = 1000; tick.Tick += delegate { Tick(); }; acks.Interval = 90; acks.Tick += delegate { Acks(); };
        }
        public void Add(LivePage p) { pages.Add(p); p.Recall(); p.Due = p.Pic != null && !p.Live ? (p.Every < 0 ? DateTime.MaxValue : Written(p.Cache).AddMinutes(p.Every)) : DateTime.MinValue; tick.Start(); }
        static DateTime Written(string f) { try { DateTime t = File.GetLastWriteTimeUtc(f); return t > DateTime.UtcNow ? DateTime.MinValue : t; } catch (IOException) { return DateTime.MinValue; } }
        public void Remove(LivePage p, bool forget) { Shut(p); p.Closed = true; pages.Remove(p); if (p.Pic != null) { p.Pic.Dispose(); p.Pic = null; } if (forget) try { File.Delete(p.Cache); File.Delete(p.TitleFile); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public void Refresh(LivePage p) { Shut(p); p.Error = null; p.Due = DateTime.MinValue; from = DateTime.MinValue; failures = 0; if (Engine.Ready) p.Busy = false; p.Tell(); tick.Start(); Tick(); }
        public void Stop() { ended = true; tick.Stop(); acks.Stop(); Engine e = engine; engine = null; if (e != null) e.Call("Browser.close", null, null, null); }
        void Shut(LivePage p) { if (engine != null && p.Target.Length > 0) engine.Call("Target.closeTarget", new Pack("targetId", p.Target), null, delegate { }); Reset(p); }
        static void Reset(LivePage p) { p.Target = p.Session = ""; p.Busy = p.Shooting = p.Frozen = false; p.Ack = -1; p.Loaded = DateTime.MinValue; }

        /// <summary>True when a window fills the only screen, so nobody can see the desktop.</summary>
        bool Hidden()
        {
            if (Screen.AllScreens.Length > 1) return false; IntPtr h = Native.GetForegroundWindow(); if (h == IntPtr.Zero || h == ui.FindForm().Handle || !Native.IsWindowVisible(h) || Native.ClassName(h) == "Shell_TrayWnd") return false;
            Native.RECT r; Native.GetWindowRect(h, out r); Rectangle w = Screen.PrimaryScreen.WorkingArea; return r.Left <= w.X && r.Top <= w.Y && r.Right >= w.Right && r.Bottom >= w.Bottom;
        }
        void Tick()
        {
            DateTime now = DateTime.UtcNow; if (ended || now < from) return; bool was = covered; covered = Hidden(); if (engine != null) engine.Hush();
            if (covered != was) foreach (LivePage p in pages) if (p.Session.Length > 0 && !p.Busy) Freeze(p);
            LivePage busy = pages.Find(delegate(LivePage p) { return p.Busy; });
            if (busy != null) { double s = (now - busy.Began).TotalSeconds; if (busy.Loaded != DateTime.MinValue && (now - busy.Loaded).TotalSeconds >= 3 && !busy.Shooting || busy.Loaded == DateTime.MinValue && s > 45 && busy.Session.Length > 0 && !busy.Shooting) Shoot(busy); else if (s > 90) Fail(busy, "This page took too long to load."); return; }
            LivePage next = pages.Find(delegate(LivePage p) { return !p.Open && now >= p.Due && (!covered || p.Pic == null); });
            if (next != null) { if (Engine.Ready && !stopping) { idle = now; Begin(next); } return; }
            if (engine == null || pages.Exists(delegate(LivePage p) { return p.Open; })) { idle = now; return; } if ((now - idle).TotalSeconds < 8) return;
            Engine e = engine; engine = null; stopping = true; e.Ended -= Ended; Thread t = new Thread(delegate() { try { e.Stop(); } finally { stopping = false; } }); t.IsBackground = true; t.Start();
        }
        void Begin(LivePage p)
        {
            Reset(p); p.Busy = true; p.Began = DateTime.UtcNow; p.Tell();
            if (engine == null)
            {
                Engine e = new Engine(ui, true); e.Event += Hear; e.Ended += Ended; try { e.Start("about:blank"); } catch (IOException x) { Broken(x); return; } catch (System.ComponentModel.Win32Exception x) { Broken(x); return; } catch (UnauthorizedAccessException x) { Broken(x); return; } engine = e;
                e.Call("Browser.setDownloadBehavior", new Pack("behavior", "deny"), null, null); e.Call("Target.setDiscoverTargets", new Pack("discover", true), null, null); e.Call("Browser.getVersion", null, null, delegate(Dictionary<string, object> r) { agent = Pack.Str(r, "userAgent").Replace("HeadlessChrome", "Chrome"); });
            }
            Engine n = engine; int z = p.Zoom; Size css = new Size(Math.Max(1, p.Size.Width * 100 / z), Math.Max(1, p.Size.Height * 100 / z));
            n.Call("Target.createTarget", new Pack("url", "about:blank", "newWindow", true, "width", css.Width, "height", css.Height), null, delegate(Dictionary<string, object> r)
            {
                string id = Pack.Str(r, "targetId"); if (id.Length == 0) { Fail(p, "The browser couldn't open this page."); return; } if (p.Closed || !p.Busy || engine != n) { n.Call("Target.closeTarget", new Pack("targetId", id), null, delegate { }); return; } p.Target = id;
                n.Call("Target.attachToTarget", new Pack("targetId", id, "flatten", true), null, delegate(Dictionary<string, object> a)
                {
                    if (p.Target != id) return; string s = p.Session = Pack.Str(a, "sessionId"); if (s.Length == 0) { Fail(p, "The browser couldn't open this page."); return; }
                    n.Call("Page.enable", null, s, null); Measure(p); if (agent.Length > 0) n.Call("Network.setUserAgentOverride", new Pack("userAgent", agent), s, null); n.Call("Emulation.setEmulatedMedia", new Pack("features", new object[] { new Pack("name", "prefers-color-scheme", "value", Settings.DarkMode ? "dark" : "light") }), s, null);
                    n.Call("Page.addScriptToEvaluateOnNewDocument", new Pack("source", Engine.FixScript, "worldName", "xpme"), s, null); if (p.Live) n.Call("Page.addScriptToEvaluateOnNewDocument", new Pack("source", Links), s, null);
                    n.Call("Page.navigate", new Pack("url", p.Url), s, delegate(Dictionary<string, object> v) { if (p.Session != s) return; string x = v == null ? "Bad address" : Pack.Str(v, "errorText"); if (x.Length > 0) Fail(p, Plain(x)); });
                });
            });
        }
        /// <summary>A link that leaves the page asks for a new window, which then opens in the browser. The item keeps showing its own page.</summary>
        const string Links = "addEventListener('click',e=>{if(!e.isTrusted||e.defaultPrevented)return;const a=e.target.closest&&e.target.closest('a[href]');if(!a||!/^https?:$/.test(a.protocol))return;if(a.origin===location.origin&&a.pathname===location.pathname&&a.search===location.search)return;e.preventDefault();window.open(a.href)})";
        static string Plain(string e) { return e.IndexOf("INTERNET_DISCONNECTED") >= 0 || e.IndexOf("NAME_NOT_RESOLVED") >= 0 ? "There is no connection to this page." : e.IndexOf("FILE_NOT_FOUND") >= 0 ? "This file is no longer there." : e.IndexOf("CERT_") >= 0 ? "This site's security certificate isn't valid." : "This page didn't load (" + e.Replace("net::", "") + ")."; }
        void Measure(LivePage p) { engine.Call("Emulation.setDeviceMetricsOverride", new Pack("width", Math.Max(1, p.Size.Width * 100 / p.Zoom), "height", Math.Max(1, p.Size.Height * 100 / p.Zoom), "deviceScaleFactor", p.Zoom / 100.0, "mobile", false), p.Session, null); }
        void Cast(LivePage p) { engine.Call("Page.startScreencast", new Pack("format", "jpeg", "quality", 85, "maxWidth", p.Size.Width, "maxHeight", p.Size.Height), p.Session, null); }
        /// <summary>After the item changed size.</summary>
        public void Resize(LivePage p, Size z) { if (z == p.Size) return; p.Size = z; if (engine != null && p.Live && !p.Busy && p.Session.Length > 0) { engine.Call("Page.stopScreencast", null, p.Session, null); p.Ack = -1; Measure(p); Cast(p); } else Refresh(p); }
        void Freeze(LivePage p) { if (engine == null || p.Frozen == covered) return; p.Frozen = covered; p.Ack = -1; if (covered) engine.Call("Page.stopScreencast", null, p.Session, null); else Cast(p); }
        void Shoot(LivePage p)
        {
            p.Shooting = true; string s = p.Session; Engine e = engine; if (e == null) return; e.Call("Runtime.evaluate", new Pack("expression", "document.title"), s, delegate(Dictionary<string, object> r) { if (p.Session == s) p.Title = Pack.Str(Pack.Obj(r, "result"), "value").Trim(); });
            e.Call("Page.captureScreenshot", new Pack("format", "jpeg", "quality", 90), s, delegate(Dictionary<string, object> r)
            {
                if (p.Session != s || !p.Busy) return; byte[] b; try { b = Convert.FromBase64String(Pack.Str(r, "data")); } catch (FormatException) { b = new byte[0]; } p.Error = null; failures = 0; if (b.Length == 0 || !p.Show(b)) { Fail(p, "The browser couldn't draw this page."); return; }
                try { Directory.CreateDirectory(LivePage.Folder); File.WriteAllBytes(p.Cache, b); File.WriteAllText(p.TitleFile, p.Title, Encoding.UTF8); } catch (IOException x) { Log.Error("Web item picture", x); } catch (UnauthorizedAccessException x) { Log.Error("Web item picture", x); }
                p.Busy = false; if (p.Live) { Cast(p); Freeze(p); acks.Start(); } else { Shut(p); p.Due = p.Every < 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(p.Every); } p.Tell();
            });
        }
        void Fail(LivePage p, string why) { Log.Write("Web item: " + why); Shut(p); p.Error = why; p.Due = DateTime.UtcNow.AddMinutes(p.Every > 0 ? Math.Min(5, p.Every) : 5); p.Tell(); }
        void Broken(Exception e) { Log.Error("Desktop web engine", e); Ended(); }
        /// <summary>The engine stopped by itself, or Setup is replacing it. Waits longer each time.</summary>
        void Ended() { engine = null; failures++; from = DateTime.UtcNow.AddMinutes(Math.Min(30, failures * failures)); foreach (LivePage p in pages) if (p.Open) { Reset(p); p.Due = DateTime.MinValue; p.Tell(); } Log.Write("Desktop web engine ended, " + failures); }
        void Acks()
        {
            if (engine == null) { acks.Stop(); return; } if (covered) return; foreach (LivePage p in pages) if (p.Ack >= 0 && p.Session.Length > 0) { engine.Call("Page.screencastFrameAck", new Pack("sessionId", p.Ack), p.Session, null); p.Ack = -1; }
        }
        void Hear(string session, string method, Dictionary<string, object> a)
        {
            if (engine == null) return; if (method == "Target.targetCreated") { Dictionary<string, object> i = Pack.Obj(a, "targetInfo"); if (Pack.Str(i, "type") == "page" && Pack.Str(i, "openerId").Length > 0) engine.Call("Target.closeTarget", new Pack("targetId", Pack.Str(i, "targetId")), null, delegate { }); return; }
            LivePage p = pages.Find(delegate(LivePage x) { return x.Session.Length > 0 && x.Session == session; }); if (p == null) return; switch (method)
            {
                case "Page.loadEventFired": if (p.Loaded == DateTime.MinValue) p.Loaded = DateTime.UtcNow; break;
                case "Page.javascriptDialogOpening": engine.Call("Page.handleJavaScriptDialog", new Pack("accept", Pack.Str(a, "type") == "beforeunload"), session, delegate { }); break;
                case "Page.windowOpen": { object g; string u = Pack.Str(a, "url"); if (a.TryGetValue("userGesture", out g) && g is bool && (bool)g && (u.StartsWith("http://") || u.StartsWith("https://"))) Visit(u); break; }
                case "Page.screencastFrame": p.Ack = (int)Pack.Num(a, "sessionId"); if (!p.Busy) try { p.Show(Convert.FromBase64String(Pack.Str(a, "data"))); } catch (FormatException) { } break;
                case "Inspector.targetCrashed": Fail(p, "This page stopped working."); break;
            }
        }
        public static void Visit(string url) { Shell.Tool("/browse \"" + url.Replace("\"", "%22") + "\""); }

        // ---- the mouse and keyboard, for live pages ----
        public bool Reach(LivePage p) { return p.Live && engine != null && !p.Busy && p.Session.Length > 0; }
        public void Mouse(LivePage p, string what, Point at, MouseButtons b, int clicks, int wheel)
        {
            if (!Reach(p)) return; string n = b == MouseButtons.Left ? "left" : "none"; Pack k = new Pack("type", what, "x", at.X * 100.0 / p.Zoom, "y", at.Y * 100.0 / p.Zoom, "button", n, "buttons", b == MouseButtons.Left && what != "mouseReleased" ? 1 : 0, "clickCount", clicks); if (what == "mouseWheel") { k["deltaX"] = 0; k["deltaY"] = wheel; } engine.Call("Input.dispatchMouseEvent", k, p.Session, delegate { });
        }
        public void Type(LivePage p, string s) { if (Reach(p)) engine.Call("Input.insertText", new Pack("text", s), p.Session, delegate { }); }
        public void Press(LivePage p, KeyEventArgs e)
        {
            if (!Reach(p)) return; string key, code = null; switch (e.KeyCode) { case Keys.Enter: key = "Enter"; break; case Keys.Back: key = "Backspace"; break; case Keys.Tab: key = "Tab"; break; case Keys.Escape: key = "Escape"; break; case Keys.Delete: key = "Delete"; break; case Keys.Home: key = "Home"; break; case Keys.End: key = "End"; break; case Keys.PageUp: key = "PageUp"; break; case Keys.PageDown: key = "PageDown"; break; case Keys.Left: key = "ArrowLeft"; break; case Keys.Right: key = "ArrowRight"; break; case Keys.Up: key = "ArrowUp"; break; case Keys.Down: key = "ArrowDown"; break; default: return; }
            code = key; Pack d = new Pack("type", key == "Enter" ? "keyDown" : "rawKeyDown", "key", key, "code", code, "windowsVirtualKeyCode", (int)e.KeyCode, "modifiers", (e.Alt ? 1 : 0) | (e.Control ? 2 : 0) | (e.Shift ? 8 : 0)); if (key == "Enter") d["text"] = "\r"; engine.Call("Input.dispatchKeyEvent", d, p.Session, delegate { }); d["type"] = "keyUp"; d.Remove("text"); engine.Call("Input.dispatchKeyEvent", d, p.Session, delegate { }); e.Handled = true;
        }
    }

    /// <summary>The web pages lying on the desktop, and the one behind it all.</summary>
    internal class ActiveDesktop
    {
        readonly Control view; public readonly Notes.PaperOf Paper; public readonly WebHost Host; readonly List<WebItem> all = new List<WebItem>(); LivePage back; string backKey = "";
        public ActiveDesktop(Control v, Notes.PaperOf p) { view = v; Paper = p; Host = new WebHost(v); }
        public int Count { get { return all.Count; } }
        public void Changed()
        {
            List<WebData> l = Settings.ShowWebItems ? WebData.ReadAll() : new List<WebData>(); if (l != null)
            {
                foreach (WebItem i in all.ToArray()) if (!l.Exists(delegate(WebData d) { return d.Id == i.Data.Id; })) { all.Remove(i); Host.Remove(i.Page, Settings.ShowWebItems); view.Controls.Remove(i); i.Dispose(); }
                foreach (WebData d in l) { WebData n = d; WebItem i = all.Find(delegate(WebItem x) { return x.Data.Id == n.Id; }); if (i == null) { i = new WebItem(this, n); all.Add(i); view.Controls.Add(i); i.SendToBack(); i.Keep(); } else i.Use(n); }
            }
            Behind();
        }
        void Behind()
        {
            if (back != null && WebPaper.Replaced) WebPaper.Clear(); Size z = Util.Primary.Size; string k = Settings.WebPaperUrl.Length == 0 || !WebData.IsPage(Settings.WebPaperUrl) ? "" : Settings.WebPaperUrl + "|" + Settings.WebPaperZoom + "|" + z; if (k == backKey) { if (back != null && back.Every != Settings.WebPaperEvery) { back.Every = Settings.WebPaperEvery; back.Due = back.Every < 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(back.Every); } return; }
            if (back != null) Host.Remove(back, true); back = null; backKey = k; if (k.Length == 0) return; LivePage p = back = new LivePage(); p.Url = Settings.WebPaperUrl; p.Key = "wallpaper"; p.Size = z; p.Zoom = Util.Clamp(Settings.WebPaperZoom, 25, 300); p.Every = Math.Max(-1, Settings.WebPaperEvery); if (p.Every == 0) p.Every = 5; bool first = !Settings.WebPaperOn;
            Host.Add(p); if (first || p.Pic == null || p.Pic.Size != z) p.Due = DateTime.MinValue; Bitmap had = p.Pic; p.Painted += delegate { if (p == back && !p.Closed && p.Pic != null && p.Pic != had) { had = p.Pic; WebPaper.Use(p.Pic); } };
        }
        public void Refresh() { if (back != null) Host.Refresh(back); foreach (WebItem i in all) Host.Refresh(i.Page); }
        public void Stale() { foreach (WebItem i in all) i.Stale(); }
        public void Stop() { Host.Stop(); }
    }

    /// <summary>A web page as the wallpaper. Its picture becomes an ordinary wallpaper, so glass, the logon screen and other programs follow it.</summary>
    internal static class WebPaper
    {
        static string File_ { get { return Path.Combine(Settings.Dir, "webpage.bmp"); } }
        public static bool On { get { return Settings.WebPaperUrl.Length > 0; } }
        /// <summary>The user chose another wallpaper since.</summary>
        public static bool Replaced { get { return On && Settings.WebPaperOn && !Util.Same(Wallpaper.Current, File_); } }
        public static void Use(Bitmap b)
        {
            string tmp = File_ + ".tmp"; try { using (Bitmap c = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(c)) g.DrawImage(b, new Rectangle(0, 0, c.Width, c.Height)); c.Save(tmp, ImageFormat.Bmp); } if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_); }
            catch (IOException e) { Log.Error("Web wallpaper", e); return; } catch (UnauthorizedAccessException e) { Log.Error("Web wallpaper", e); return; } catch (System.Runtime.InteropServices.ExternalException e) { Log.Error("Web wallpaper", e); return; }
            if (!Util.Same(Wallpaper.Current, File_)) { Settings.WebPaperOld = Wallpaper.Current; Settings.WebPaperOldStyle = Wallpaper.Style; } Settings.WebPaperOn = true; Wallpaper.Set(File_, 2);
        }
        public static void Clear() { Settings.WebPaperUrl = ""; Settings.WebPaperOn = false; Settings.Save(); }
        /// <summary>Brings the earlier wallpaper back.</summary>
        public static void Stop() { Settings.WebPaperUrl = ""; Settings.WebPaperOn = false; if (Util.Same(Wallpaper.Current, File_)) Wallpaper.Set(File.Exists(Settings.WebPaperOld) ? Settings.WebPaperOld : "", Settings.WebPaperOldStyle); else Settings.Save(); }
    }

    /// <summary>A web page lying on the desktop. Its bar shows while the mouse is over it: drag that to move it, or an edge to resize it.</summary>
    internal class WebItem : Control
    {
        public static readonly Size Least = new Size(180, 130); const int Bar = 30, Edge = 5; static readonly string[] glyphs = { "close", "more", "refresh" };
        readonly ActiveDesktop desk; public WebData Data; public readonly LivePage Page; Bitmap back; Rectangle backAt; bool over, moved, pressed; int hot = -1, grip, movedAt; Point from; Rectangle start;
        public WebItem(ActiveDesktop a, WebData d)
        {
            desk = a; Data = d; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Bounds = d.R;
            Page = new LivePage(); Page.Key = d.Id; Page.Url = d.Url; Page.Every = d.Every; Page.Zoom = d.Zoom; Page.Size = Sheet.Size; Page.Painted += delegate { if (!IsDisposed) Invalidate(over ? ClientRectangle : Sheet); }; desk.Host.Add(Page);
        }
        protected override void Dispose(bool d) { if (d && back != null) { back.Dispose(); back = null; } base.Dispose(d); }
        Rectangle Sheet { get { return new Rectangle(Edge, Bar, Math.Max(1, Width - Edge * 2), Math.Max(1, Height - Bar - Edge)); } }
        Rectangle Btn(int i) { return new Rectangle(Width - Edge - 30 * (i + 1), 1, 28, Bar - 4); }
        string Title { get { return Data.Name.Length > 0 ? Data.Name : Page.Title.Length > 0 ? Page.Title : Data.Title; } }
        public void Stale() { if (back != null) back.Dispose(); back = null; Invalidate(); }
        protected override void OnMove(EventArgs e) { base.OnMove(e); Invalidate(); }
        /// <summary>Keeps the item within reach, for example after a change to a smaller screen.</summary>
        public void Keep() { Point o = Parent.PointToScreen(Point.Empty); Rectangle a = Screen.FromPoint(new Point(o.X + Data.R.X + Data.R.Width / 2, o.Y + Data.R.Y)).WorkingArea, r = Data.R; a.Offset(-o.X, -o.Y); r.Width = Math.Min(r.Width, a.Width); r.Height = Math.Min(r.Height, a.Height); r.X = Util.Clamp(r.X, a.X - r.Width + 80, a.Right - 80); r.Y = Util.Clamp(r.Y, a.Y, a.Bottom - Bar); if (r != Bounds) { Bounds = r; desk.Host.Resize(Page, Sheet.Size); } }
        /// <summary>Takes over what the settings window saved.</summary>
        public void Use(WebData d)
        {
            if (grip != 0) return; bool again = d.Url != Data.Url || d.Zoom != Data.Zoom || d.Every != Data.Every && (d.Every == 0 || Data.Every == 0); bool time = d.Every != Data.Every; Data = d; Page.Url = d.Url; Page.Every = d.Every; Page.Zoom = d.Zoom; if (again) Page.Title = ""; Keep(); Stale(); if (again) desk.Host.Refresh(Page); else if (time) Page.Due = d.Every < 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(d.Every);
        }
        void Save() { Data.Keep(); }

        // ---- painting ----
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; int rad = Settings.CornerRadius; Rectangle s = Sheet; if (back == null || backAt != Bounds) { if (back != null) back.Dispose(); backAt = Bounds; back = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb); using (Graphics b = Graphics.FromImage(back)) { Bitmap paper = desk.Paper(); if (paper != null) b.DrawImage(paper, ClientRectangle, Bounds, GraphicsUnit.Pixel); else b.Clear(SystemColors.Desktop); } }
            g.DrawImage(back, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            if (over)
            {
                using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, Width, Height), rad)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (Bitmap glass = Settings.Glass ? Glass.Under(Parent.RectangleToScreen(Bounds), Theme.Back, Glass.Alpha) : null) using (Brush f = glass == null ? (Brush)new SolidBrush(Theme.Back) : new TextureBrush(glass)) g.FillPath(f, p); g.SmoothingMode = SmoothingMode.None; }
                Theme.Stroke(g, Theme.Border, ClientRectangle, rad); Theme.Draw(g, Title, Theme.Font, new Rectangle(12, 0, Math.Max(1, Btn(2).X - 16), Bar), Theme.Text, Theme.Left);
                for (int i = 0; i < glyphs.Length; i++) { Rectangle r = Btn(i); if (hot == i) Theme.Fill(g, i == 0 ? Theme.Danger : Color.FromArgb(40, Theme.Text), r, Theme.Radius(6)); Ico.DrawGlyph(g, glyphs[i], r, 14, hot == i && i == 0 ? Color.White : Theme.Sub); }
            }
            Bitmap pic = Page.Pic; using (GraphicsPath p = Theme.Round(new RectangleF(s.X, s.Y, s.Width, s.Height), Math.Max(0, rad - 3)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; if (pic == null) using (SolidBrush b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
                else using (TextureBrush b = new TextureBrush(pic, WrapMode.Clamp)) { b.TranslateTransform(s.X, s.Y); if (pic.Size != s.Size) b.ScaleTransform(s.Width / (float)pic.Width, s.Height / (float)pic.Height); g.FillPath(b, p); }
                g.SmoothingMode = SmoothingMode.None;
            }
            if (pic == null) { string t = !Engine.Ready ? "Web pages need the XPerienceME browser. Click to add it." : Page.Error ?? "Loading " + Data.Title + "..."; Theme.Draw(g, t, Theme.Font, Rectangle.Inflate(s, -16, -16), Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); }
            else if (over && (Page.Error != null || Page.Loading)) { string t = Page.Error == null ? "Refreshing..." : Page.Error + " This is the last picture."; Rectangle r = new Rectangle(s.X + 8, s.Bottom - 34, s.Width - 16, 26); Theme.Fill(g, Color.FromArgb(225, Theme.Back), r, Theme.Radius(6)); Theme.Draw(g, t, Theme.Font, Rectangle.Inflate(r, -10, 0), Theme.Text, Theme.Left); }
        }

        // ---- mouse ----
        /// <summary>1 left, 2 right, 4 bottom, 8 move. Sides add up at the corners.</summary>
        int Part(Point p) { if (Data.Locked) return 0; int k = (p.X < Edge ? 1 : p.X >= Width - Edge ? 2 : 0) | (p.Y >= Height - Edge ? 4 : 0); if (p.Y >= Height - 14 && k == 2 || p.X >= Width - 14 && k == 4) k = 6; if (p.Y >= Height - 14 && k == 1 || p.X < 14 && k == 4) k = 5; return k != 0 ? k : p.Y < Bar ? 8 : 0; }
        Point In(Point p) { return new Point(p.X - Sheet.X, p.Y - Sheet.Y); }
        protected override bool IsInputKey(Keys k) { return desk.Host.Reach(Page) || base.IsInputKey(k); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); BringToFront(); foreach (Control c in Parent.Controls) if (c is StickyNote) { SendBehindNotes(); break; } if (e.Button != MouseButtons.Left) return; from = Cursor.Position; start = Bounds; moved = false; Form f = FindForm(); if (f != null) { Native.ForceForeground(f.Handle); f.ActiveControl = this; } Focus();
            if (hot >= 0) return; grip = Part(e.Location); if (grip == 0 && Sheet.Contains(e.Location)) { pressed = true; desk.Host.Mouse(Page, "mousePressed", In(e.Location), e.Button, e.Clicks, 0); }
        }
        void SendBehindNotes() { List<Control> notes = new List<Control>(); foreach (Control c in Parent.Controls) if (c is StickyNote) notes.Add(c); for (int i = notes.Count - 1; i >= 0; i--) notes[i].BringToFront(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (grip != 0 && e.Button == MouseButtons.Left)
            {
                int dx = Cursor.Position.X - from.X, dy = Cursor.Position.Y - from.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return; moved = true; Rectangle r = start;
                if (grip == 8) r.Offset(dx, dy); if ((grip & 1) != 0) { int w = Math.Max(Least.Width, start.Width - dx); r.X = start.Right - w; r.Width = w; } if ((grip & 2) != 0) r.Width = Math.Max(Least.Width, start.Width + dx); if ((grip & 4) != 0) r.Height = Math.Max(Least.Height, start.Height + dy); if (r != Bounds) { Bounds = r; Update(); Parent.Update(); } return;
            }
            int h = -1; for (int i = 0; i < glyphs.Length; i++) if (Btn(i).Contains(e.Location)) h = i; int k = h >= 0 || pressed ? 0 : Part(e.Location); bool page = h < 0 && k == 0 && Sheet.Contains(e.Location); Cursor = k == 6 ? Cursors.SizeNWSE : k == 5 ? Cursors.SizeNESW : k == 1 || k == 2 ? Cursors.SizeWE : k == 4 ? Cursors.SizeNS : page && !desk.Host.Reach(Page) ? Cursors.Hand : Cursors.Default; if (h != hot || !over) { hot = h; over = true; Invalidate(); }
            if ((page || pressed) && Environment.TickCount - movedAt > 40) { movedAt = Environment.TickCount; desk.Host.Mouse(Page, "mouseMoved", In(e.Location), e.Button, 0, 0); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); bool drag = grip != 0 && moved; grip = 0; moved = false; if (drag) { Data.R = Bounds; Keep(); Data.R = Bounds; Save(); desk.Host.Resize(Page, Sheet.Size); return; } if (e.Button == MouseButtons.Right) { Menu(PointToScreen(e.Location)); return; } if (e.Button != MouseButtons.Left) return;
            bool was = pressed; pressed = false; if (was) { if (!Engine.Ready) Shell.Tool("/control browser"); else if (Page.Live) desk.Host.Mouse(Page, "mouseReleased", In(e.Location), e.Button, Math.Max(1, e.Clicks), 0); else if (Sheet.Contains(e.Location)) WebHost.Visit(Data.Url); return; }
            if (hot == 0) Remove(); else if (hot == 1) Menu(PointToScreen(new Point(Btn(1).X, Btn(1).Bottom + 2))); else if (hot == 2) desk.Host.Refresh(Page);
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = ClientRectangle.Contains(PointToClient(Cursor.Position)); hot = -1; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (Sheet.Contains(e.Location)) desk.Host.Mouse(Page, "mouseWheel", In(e.Location), MouseButtons.None, 0, -e.Delta); base.OnMouseWheel(e); }
        protected override void OnKeyDown(KeyEventArgs e) { desk.Host.Press(Page, e); if (e.KeyCode == Keys.F5) desk.Host.Refresh(Page); base.OnKeyDown(e); }
        protected override void OnKeyPress(KeyPressEventArgs e) { if (e.KeyChar >= ' ' && e.KeyChar != 127) desk.Host.Type(Page, e.KeyChar.ToString()); base.OnKeyPress(e); }
        void Remove() { if (Msg.Confirm(FindForm(), "Remove web page", "Remove " + Title + " from the desktop?", "Remove", false)) { Data.Forget(); desk.Changed(); } }
        void Menu(Point at)
        {
            ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, "Open in browser", "open", delegate { WebHost.Visit(Data.Url); }); Ui.Item(m.Items, "Refresh now", "refresh", delegate { desk.Host.Refresh(Page); }); Ui.Sep(m.Items);
            ToolStripMenuItem r = Ui.Item(m.Items, "Refresh", "restart", null); r.DropDown.Renderer = m.Renderer; for (int i = 0; i < WebData.Times.Length; i++) { int v = WebData.Times[i]; Ui.Check(r.DropDownItems, WebData.TimeNames[i], Data.Every == v, delegate { With(delegate(WebData d) { d.Every = v; }); }); }
            ToolStripMenuItem z = Ui.Item(m.Items, "Zoom", "search", null); z.DropDown.Renderer = m.Renderer; foreach (int n in new int[] { 50, 75, 100, 125, 150 }) { int v = n; Ui.Check(z.DropDownItems, n + "%", Data.Zoom == n, delegate { With(delegate(WebData d) { d.Zoom = v; }); }); }
            Ui.Item(m.Items, "Edit...", "props", delegate { Shell.Tool("/webitem " + Data.Id); }); Ui.Item(m.Items, Data.Locked ? "Unlock position" : "Lock position", Data.Locked ? "unlock" : "lock", delegate { With(delegate(WebData d) { d.Locked = !d.Locked; }); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Remove from desktop", "delete", Remove); m.Show(at);
        }
        void With(Setter<WebData> set) { WebData d = WebData.Parse(Data.Line()); set(d); d.Keep(); Use(d); }
    }

    /// <summary>Adds or changes a web page on the desktop, or picks the one for the wallpaper.</summary>
    internal class WebItemDialog : ChromeForm
    {
        public WebItemDialog(WebData d, bool paper)
        {
            bool isNew = !paper && d.Url.Length == 0; Text = paper ? "Web page as wallpaper" : isNew ? "Add a web page" : "Edit web page"; SetIcon("internet"); Resizable = false; ShowMin = false; ClientSize = new Size(480, paper ? 306 : 352); int y = TitleH + 8;
            TextField url = new TextField("Web address, or an HTML file", null), name = new TextField("Uses the page's own name", null); url.Text = d.Url.StartsWith("file:///") ? new Uri(d.Url).LocalPath : d.Url; name.Text = d.Name; Label("Page", y); url.SetBounds(130, y, 236, 32); FlatButton pick = new FlatButton("Browse...", null, delegate { using (OpenFileDialog o = new OpenFileDialog()) { o.Title = "Choose a page"; o.Filter = "Web pages|*.htm;*.html;*.svg|All files|*.*"; if (o.ShowDialog(this) == DialogResult.OK) url.Text = o.FileName; } }); pick.SetBounds(374, y, 84, 32); y += 42;
            if (!paper) { Label("Name", y); name.SetBounds(130, y, 328, 32); Controls.Add(name); y += 42; }
            List<int> times = new List<int>(WebData.Times); List<string> names = new List<string>(WebData.TimeNames); if (paper) { times.RemoveAt(0); names.RemoveAt(0); } Dropdown every = new Dropdown(names.ToArray(), Math.Max(0, times.IndexOf(d.Every))); Label("Refresh", y); every.SetBounds(130, y, 200, 32); y += 42;
            Slider zoom = new Slider(25, 200, d.Zoom); zoom.Suffix = "%"; Label("Zoom", y); zoom.SetBounds(130, y + 4, 328, 24); y += 42;
            TextLabel note = new TextLabel((paper ? "" : "Live keeps the page running so you can click and type in it. It needs more memory than the other choices. ") + "Pages load on their own while you use Windows, and don't share sign-ins with the browser."); note.Muted = true; note.SetBounds(22, y, 436, 52);
            FlatButton ok = new FlatButton(isNew ? "Add" : paper ? "Use it" : "Save", null, null), ca = new FlatButton("Cancel", null, delegate { Close(); }); ok.Primary = true; ok.SetBounds(276, ClientSize.Height - 46, 86, 32); ca.SetBounds(372, ClientSize.Height - 46, 86, 32);
            ok.Click += delegate
            {
                string t = url.Text.Trim(), u = t.Length == 0 ? "" : Web.Address(t); if (!WebData.IsPage(u) || t.IndexOf(' ') >= 0 && !u.StartsWith("file:")) { note.Muted = false; note.Text = "Type a web address, such as example.com, or choose an HTML file."; note.Invalidate(); url.Box.Focus(); return; }
                if (paper) { Settings.Load(); Settings.WebPaperUrl = u; Settings.WebPaperEvery = times[every.Index]; Settings.WebPaperZoom = zoom.Value; Settings.WebPaperOn = false; }
                else { List<WebData> l = WebData.ReadAll(); WebData now = l == null ? null : l.Find(delegate(WebData x) { return x.Id == d.Id; }); if (now != null) { d.R = now.R; d.Locked = now.Locked; } d.Url = u; d.Name = name.Text.Trim(); d.Every = times[every.Index]; d.Zoom = zoom.Value; d.Keep(); Settings.Load(); Settings.ShowWebItems = true; }
                Settings.Save(); if (!Engine.Ready) { Msg.Show(this, "Add the browser", "Web pages on the desktop are drawn by the XPerienceME browser, which isn't installed yet. Add it in Control Panel > Browser.", "info"); Shell.Tool("/control browser"); } Close();
            };
            Controls.AddRange(new Control[] { url, pick, every, zoom, note, ok, ca }); AcceptButton = ok; CancelButton = ca; ActiveControl = url.Box; Shown += delegate { Native.ForceForeground(Handle); url.Box.Focus(); url.Box.SelectAll(); };
        }
        void Label(string t, int y) { TextLabel l = new TextLabel(t); l.SetBounds(22, y + 7, 104, 22); Controls.Add(l); }
        public static int Run(string what, string x, string y)
        {
            WebData d = null; if (what == "wallpaper") { d = new WebData(); d.Url = Settings.WebPaperUrl; d.Every = Settings.WebPaperEvery; d.Zoom = Settings.WebPaperZoom; Application.Run(new WebItemDialog(d, true)); return 0; }
            if (what != "new" && what.Length > 0) { List<WebData> l = WebData.ReadAll(); d = l == null ? null : l.Find(delegate(WebData i) { return i.Id == what; }); if (d == null) return 1; } else { d = new WebData(); int a, b; Rectangle w = Screen.PrimaryScreen.WorkingArea, v = SystemInformation.VirtualScreen; if (int.TryParse(x, out a) && int.TryParse(y, out b)) { w = Screen.FromPoint(new Point(a + v.X, b + v.Y)).WorkingArea; d.R.Location = new Point(Math.Max(w.X - v.X, Math.Min(a, w.Right - v.X - d.R.Width)), Math.Max(w.Y - v.Y, Math.Min(b, w.Bottom - v.Y - d.R.Height))); } else d.R.Location = new Point(w.Right - d.R.Width - 24 - v.X, w.Y + 24 - v.Y); }
            Application.Run(new WebItemDialog(d, false)); return 0;
        }
    }
}
