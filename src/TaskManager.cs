using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Every running process, read in one call so nothing is hidden for lack of rights.</summary>
    internal static class ProcessList
    {
        public class Proc
        {
            public int Pid, Parent, Session, Threads, Handles, Priority; public long Created, Times, Last, Memory; public double Cpu; public string Name = "", User = "", File = "", About = ""; public bool Seen, Asked;
            public string Key { get { return Pid + ":" + Created; } }
        }
        [DllImport("ntdll")] static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("psapi", CharSet = CharSet.Unicode)] static extern int GetModuleFileNameEx(IntPtr p, IntPtr m, System.Text.StringBuilder s, int n);
        [StructLayout(LayoutKind.Sequential)] struct WTSPROC { public int Session, Pid; public IntPtr Name, Sid; }
        [DllImport("wtsapi32", EntryPoint = "WTSEnumerateProcessesW")] static extern bool WTSEnumerateProcesses(IntPtr srv, int r, int ver, out IntPtr p, out int n);
        [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p);
        static readonly Dictionary<string, Proc> all = new Dictionary<string, Proc>(); static readonly Dictionary<string, string> names = new Dictionary<string, string>(); static long lastAt; static IntPtr buf; static int size = 1 << 17;

        public static List<Proc> Read()
        {
            int need; if (buf == IntPtr.Zero) buf = Marshal.AllocHGlobal(size); int hr; while ((hr = NtQuerySystemInformation(5, buf, size, out need)) == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buf); size = Math.Max(size * 2, need + 8192); buf = Marshal.AllocHGlobal(size); }
            long now = DateTime.UtcNow.Ticks, span = now - lastAt; bool first = lastAt == 0; lastAt = now; foreach (Proc p in all.Values) p.Seen = false; bool fresh = false; if (hr != 0) return new List<Proc>(all.Values);
            for (long at = buf.ToInt32(); ; )
            {
                IntPtr e = new IntPtr(at); int pid = Marshal.ReadInt32(e, 68); long made = Marshal.ReadInt64(e, 32); string key = pid + ":" + made; Proc p; if (!all.TryGetValue(key, out p))
                {
                    p = new Proc(); p.Pid = pid; p.Created = made; p.Parent = Marshal.ReadInt32(e, 72); p.Session = Marshal.ReadInt32(e, 80); int len = Marshal.ReadInt16(e, 56); IntPtr s = Marshal.ReadIntPtr(e, 60); p.Name = pid == 0 ? "System Idle Process" : s == IntPtr.Zero ? "System" : Marshal.PtrToStringUni(s, len / 2); all[key] = p; fresh = true; p.Last = -1;
                }
                p.Seen = true; p.Threads = Marshal.ReadInt32(e, 4); p.Priority = Marshal.ReadInt32(e, 64); p.Handles = Marshal.ReadInt32(e, 76); p.Memory = (uint)Marshal.ReadInt32(e, 104); p.Times = Marshal.ReadInt64(e, 40) + Marshal.ReadInt64(e, 48);
                p.Cpu = first || p.Last < 0 || span <= 0 ? 0 : Math.Max(0, Math.Min(100, (p.Times - p.Last) * 100.0 / span / Environment.ProcessorCount)); p.Last = p.Times; int next = Marshal.ReadInt32(e, 0); if (next == 0) break; at += next;
            }
            List<string> gone = new List<string>(); foreach (KeyValuePair<string, Proc> k in all) if (!k.Value.Seen) gone.Add(k.Key); foreach (string k in gone) all.Remove(k);
            if (fresh) Owners(); int left = 6; foreach (Proc p in all.Values) if (!p.Asked && left > 0) { left--; About(p); } // a few at a time keeps the window quick
            return new List<Proc>(all.Values);
        }
        static void Owners()
        {
            IntPtr l; int n; if (!WTSEnumerateProcesses(IntPtr.Zero, 0, 1, out l, out n)) return; Dictionary<int, string> by = new Dictionary<int, string>(); int cb = Marshal.SizeOf(typeof(WTSPROC));
            try { for (int i = 0; i < n; i++) { WTSPROC w = (WTSPROC)Marshal.PtrToStructure(new IntPtr(l.ToInt32() + i * cb), typeof(WTSPROC)); by[w.Pid] = w.Pid == 0 ? "SYSTEM" : UserOf(w.Sid); } } finally { WTSFreeMemory(l); }
            foreach (Proc p in all.Values) if (p.User.Length == 0 && by.ContainsKey(p.Pid)) p.User = by[p.Pid];
        }
        static string UserOf(IntPtr sid)
        {
            if (sid == IntPtr.Zero) return ""; SecurityIdentifier s = new SecurityIdentifier(sid); string v; if (names.TryGetValue(s.Value, out v)) return v;
            try { v = s.Translate(typeof(NTAccount)).Value; v = v.Substring(v.IndexOf('\\') + 1); } catch (IdentityNotMappedException) { v = s.Value; } catch (SystemException) { v = s.Value; } return names[s.Value] = v;
        }
        static void About(Proc p)
        {
            p.Asked = true; if (p.Pid < 8) { p.About = p.Pid == 0 ? "Time the processor is not used" : "Windows"; return; } IntPtr h = OpenProcess(0x410, false, p.Pid); if (h == IntPtr.Zero) return;
            try { System.Text.StringBuilder s = new System.Text.StringBuilder(520); if (GetModuleFileNameEx(h, IntPtr.Zero, s, 520) > 0) { string f = s.ToString(); if (f.StartsWith(@"\??\")) f = f.Substring(4); if (f.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) f = Environment.GetEnvironmentVariable("SystemRoot") + f.Substring(11); p.File = f; } } finally { CloseHandle(h); }
            try { if (p.File.Length > 0) p.About = (FileVersionInfo.GetVersionInfo(p.File).FileDescription ?? "").Trim(); } catch (FileNotFoundException) { } catch (ArgumentException) { }
        }
    }

    /// <summary>A line that moves along as readings arrive.</summary>
    internal class Graph : Paintable
    {
        public const int Keep = 60; readonly List<float> v = new List<float>(); public float Max; public string Now = "", Detail = ""; public Converter<float, string> Say; int over = -1; Rectangle plot;
        public Graph(string title, float max) { Text = title; Max = max; }
        public void Add(float x) { v.Add(x); if (v.Count > Keep) v.RemoveAt(0); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { int o = plot.Contains(e.Location) ? (int)Math.Round((plot.Right - e.X) * (Keep - 1.0) / plot.Width) : -1; if (o != over) { over = o; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { over = -1; base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle r = ClientRectangle; Theme.Fill(g, Theme.Card, r, Theme.Radius(8)); Theme.Stroke(g, Theme.CardLine, r, Theme.Radius(8));
            Theme.Draw(g, Text, Theme.Bold, new Rectangle(14, 8, 120, 20), Theme.Text, Theme.Left); Theme.Draw(g, Detail, Theme.Small, new Rectangle(134, 9, r.Width - 250, 20), Theme.Sub, Theme.Left); Theme.Draw(g, Now, Theme.Bold, new Rectangle(r.Right - 124, 8, 110, 20), Theme.Text, Theme.Left | TextFormatFlags.Right);
            plot = new Rectangle(14, 34, r.Width - 28, r.Height - 46); if (plot.Height < 20) return; float max = Max; if (max <= 0) { max = 10240; foreach (float x in v) while (x > max) max *= 2; }
            using (Pen q = new Pen(Color.FromArgb(46, Theme.Sub))) for (int i = 0; i <= 4; i++) { int y = plot.Bottom - plot.Height * i / 4; g.DrawLine(q, plot.X, y, plot.Right, y); }
            if (v.Count > 1)
            {
                PointF[] p = new PointF[v.Count]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(plot.Right - (p.Length - 1 - i) * plot.Width / (Keep - 1f), plot.Bottom - Math.Min(1, v[i] / max) * plot.Height); Color line = Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .35) : Theme.Accent; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath a = new GraphicsPath()) { a.AddLines(p); a.AddLine(p[p.Length - 1].X, plot.Bottom, p[0].X, plot.Bottom); a.CloseFigure(); using (SolidBrush b = new SolidBrush(Color.FromArgb(40, line))) g.FillPath(b, a); } using (Pen q = new Pen(line, 2f)) { q.LineJoin = LineJoin.Round; g.DrawLines(q, p); }
                int k = v.Count - 1 - over; if (over >= 0 && k >= 0) { PointF at = p[k]; using (Pen q = new Pen(Theme.Sub)) g.DrawLine(q, at.X, plot.Y, at.X, plot.Bottom); using (SolidBrush b = new SolidBrush(line)) g.FillEllipse(b, at.X - 4, at.Y - 4, 8, 8); string s = Say(v[k]); int w = TextRenderer.MeasureText(s, Theme.Bold).Width + 16; Rectangle t = new Rectangle((int)Math.Max(plot.X, Math.Min(plot.Right - w, at.X - w / 2)), plot.Y + 2, w, 22); Theme.Fill(g, Theme.Surface, t, 5); Theme.Stroke(g, Theme.Border, t, 5); Theme.Draw(g, s, Theme.Bold, t, Theme.Text, Theme.Center); }
                g.SmoothingMode = SmoothingMode.None;
            }
        }
    }

    internal class TaskWindow : ChromeForm
    {
        [DllImport("user32")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)] struct PERF { public int cb; public uint Commit, Limit, Peak, Physical, Available, Cache, Kernel, Paged, Nonpaged, Page; public int Handles, Processes, Threads; }
        [DllImport("psapi")] static extern bool GetPerformanceInfo(ref PERF p, int cb);
        [StructLayout(LayoutKind.Sequential)] struct SESSION { public int Id; public IntPtr Station; public int State; }
        [DllImport("wtsapi32", EntryPoint = "WTSEnumerateSessionsW")] static extern bool WTSEnumerateSessions(IntPtr srv, int r, int ver, out IntPtr p, out int n);
        [DllImport("wtsapi32", EntryPoint = "WTSQuerySessionInformationW")] static extern bool WTSQuerySessionInformation(IntPtr srv, int id, int what, out IntPtr p, out int n);
        [DllImport("wtsapi32")] static extern bool WTSLogoffSession(IntPtr srv, int id, bool wait);
        [DllImport("wtsapi32", EntryPoint = "WTSSendMessageW", CharSet = CharSet.Unicode)] static extern bool WTSSendMessage(IntPtr srv, int id, string title, int tb, string text, int xb, int style, int timeout, out int resp, bool wait);
        [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p);

        readonly Panel side = new GlassPanel(), top = new GlassPanel(), body = new GlassPanel(); readonly TextLabel foot = new TextLabel(""); readonly List<ControlPanel.NavItem> nav = new List<ControlPanel.NavItem>(); readonly TextField find = new TextField("Search", "search"); readonly FlatButton go = new FlatButton("", null, null), run, more;
        readonly ItemView view = new ItemView(); readonly Panel perf = new GlassPanel(); readonly Graph cpu = new Graph("Processor", 100), mem = new Graph("Memory", 100), net = new Graph("Network", 0); readonly Timer tick = new Timer(); string page = ""; readonly Dictionary<string, ViewItem> live = new Dictionary<string, ViewItem>(); long idle, busy, bytes = -1; int bytesAt; double load; bool showing;
        List<ProcessList.Proc> procs = new List<ProcessList.Proc>(); static readonly string[] vital = { "system idle process", "system", "smss.exe", "csrss.exe", "winlogon.exe", "lsass.exe", "services.exe" };

        public TaskWindow(string start)
        {
            Text = "Task Manager"; SetIcon("taskmgr"); Size = new Size(800, 540); MinimumSize = new Size(600, 380); TopMost = Settings.TaskOnTop; side.Dock = DockStyle.Left; side.Width = 168; top.Dock = DockStyle.Top; top.Height = 46; body.Dock = DockStyle.Fill; foot.Dock = DockStyle.Bottom; foot.Muted = true; foot.Height = 22;
            string[] pages = { "processes|Processes|taskmgr", "apps|Applications|app", "performance|Performance|monitor", "users|Users|users", "services|Services|gear" }; foreach (string s in pages) { string[] f = s.Split('|'); ControlPanel.NavItem n = new ControlPanel.NavItem(f[0], f[1], f[2]); n.Click += delegate { Go(n.Id); }; nav.Add(n); } for (int i = nav.Count - 1; i >= 0; i--) side.Controls.Add(nav[i]);
            run = new FlatButton("New task", "add", delegate { new RunDialog().Show(); }); more = new FlatButton("", "more", delegate { More(); }); find.Box.TextChanged += delegate { Fill(); }; go.Click += delegate { Act(); }; top.Controls.AddRange(new Control[] { find, run, more, go }); top.Resize += delegate { Bar(); };
            view.Dock = DockStyle.Fill; view.Mode = ViewMode.Details; view.AllowDrop = false; view.MultiSelect = true; view.ColumnClicked += delegate { Fill(); }; view.SelectionChanged += delegate { Buttons(); }; view.MenuWanted += Menu2; view.Activated += delegate { if (page == "apps") SwitchTo(); };
            view.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) { e.Handled = true; Act(); } }; perf.Dock = DockStyle.Fill; perf.Resize += delegate { Lay(); }; perf.Controls.AddRange(new Control[] { cpu, mem, net }); cpu.Say = mem.Say = delegate(float x) { return Math.Round(x) + "%"; }; net.Say = delegate(float x) { return Util.FormatSize((long)x) + "/s"; };
            body.Controls.Add(view); body.Controls.Add(perf); Controls.AddRange(new Control[] { body, top, foot, side }); Ui.Restyle(this); foreach (Control c in new Control[] { side, top, body, perf }) c.BackColor = Theme.Back;
            tick.Tick += delegate { Read(); }; Speed(); Go(start.Length > 0 && Array.Exists(pages, delegate(string s) { return s.StartsWith(start + "|"); }) ? start : "processes"); Shown += delegate { Native.ForceForeground(Handle); }; KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.F5) Read(); else if (e.Control && e.KeyCode == Keys.F) find.Box.Focus(); };
        }
        void Speed() { tick.Stop(); if (Settings.TaskSpeed > 0) { tick.Interval = Math.Max(500, Settings.TaskSpeed); tick.Start(); } }
        protected override void Dispose(bool d) { if (d) tick.Dispose(); base.Dispose(d); }
        void Lay() { int w = perf.ClientSize.Width - 12, h = (perf.ClientSize.Height - 20) / 3; if (h < 40) return; cpu.SetBounds(6, 2, w, h); mem.SetBounds(6, h + 10, w, h); net.SetBounds(6, h * 2 + 18, w, h); }
        void Bar() { int r = top.ClientSize.Width - 6; more.SetBounds(r - 34, 8, 34, 30); run.Location = new Point(more.Left - run.Width - 6, 8); go.Width = go.Measure(); go.Location = new Point(run.Left - go.Width - 6, 8); find.SetBounds(6, 8, Math.Max(80, Math.Min(260, (go.Visible ? go.Left : run.Left) - 14)), 30); }

        void Go(string id)
        {
            page = id; foreach (ControlPanel.NavItem n in nav) { n.On = n.Id == id; n.Invalidate(); } live.Clear(); view.SetItems(new List<ViewItem>(), false); bool p = id == "performance"; perf.Visible = p; view.Visible = !p; find.Visible = !p; find.Text = ""; go.Visible = !p; go.Primary = true; go.Dangerous = id != "services" && id != "users";
            string[] c; int[] w; switch (id)
            {
                case "apps": c = new string[] { "Application", "Status" }; w = new int[] { 420, 140 }; go.Text = "End task"; go.Glyph = "close"; break;
                case "users": c = new string[] { "User", "Session", "Status" }; w = new int[] { 240, 100, 160 }; go.Text = "Log off"; go.Glyph = "logoff"; break;
                case "services": c = new string[] { "Service", "Status", "Name", "Description" }; w = new int[] { 260, 90, 120, 130 }; go.Text = "Start"; go.Glyph = "play"; break;
                default: c = new string[] { "Name", "CPU", "Memory", "User", "PID", "Description" }; w = new int[] { 180, 60, 84, 96, 60, 180 }; go.Text = "End process"; go.Glyph = "close"; break;
            }
            view.Columns = c; view.ColWidths = w; view.SortCol = 0; view.SortDesc = false; if (id == "processes") { view.SortCol = 2; view.SortDesc = true; } view.EmptyText = id == "apps" ? "No windows are open." : "Nothing found."; Bar(); Read(); Buttons();
        }

        // ---- readings ----
        void Read()
        {
            long i, k, u; if (GetSystemTimes(out i, out k, out u)) { long a = k + u; if (busy != 0 && a > busy) load = Math.Max(0, Math.Min(100, 100 - (i - idle) * 100.0 / (a - busy))); idle = i; busy = a; }
            procs = ProcessList.Read(); PERF p = new PERF(); p.cb = Marshal.SizeOf(typeof(PERF)); GetPerformanceInfo(ref p, p.cb); long pg = p.Page == 0 ? 4096 : p.Page, total = p.Physical * pg, used = total - p.Available * pg; double m = total == 0 ? 0 : used * 100.0 / total; long rx = 0;
            try { foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) if (n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.OperationalStatus == OperationalStatus.Up) { IPv4InterfaceStatistics s = n.GetIPv4Statistics(); rx += s.BytesReceived + s.BytesSent; } } catch (NetworkInformationException) { }
            int now = Environment.TickCount; float rate = bytes < 0 || rx < bytes ? 0 : (rx - bytes) * 1000f / Math.Max(1, now - bytesAt); bytes = rx; bytesAt = now;
            cpu.Now = Math.Round(load) + "%"; cpu.Detail = p.Processes + " processes, " + p.Threads + " threads, " + p.Handles + " handles"; cpu.Add((float)load); mem.Now = Math.Round(m) + "%"; mem.Detail = Util.FormatSize(used) + " of " + Util.FormatSize(total) + " in use, " + Util.FormatSize(p.Cache * pg) + " cached, " + Util.FormatSize(p.Commit * pg) + " committed"; mem.Add((float)m); net.Now = Util.FormatSize((long)rate) + "/s"; net.Detail = "Sent and received by every connection"; net.Add(rate);
            foot.Text = "   " + procs.Count + " processes     CPU " + cpu.Now + "     Memory " + mem.Now; if (page != "performance") Fill();
        }
        static string Status(IntPtr h) { return IsHungAppWindow(h) ? "Not responding" : "Running"; }
        ViewItem Row(string key, string name, string icon, params string[] cols)
        {
            ViewItem i; if (!live.TryGetValue(key, out i)) { i = new ViewItem(); i.Path = "::" + key; i.CanRename = false; live[key] = i; } i.Name = name; if (icon != null) i.Icon = icon; i.Cols = cols; return i;
        }
        void Fill()
        {
            if (page.Length == 0 || showing) return; showing = true; List<ViewItem> l = new List<ViewItem>(); string q = find.Text.Trim(); try
            {
                if (page == "processes") foreach (ProcessList.Proc p in procs)
                {
                    if (p.Pid == 0 || !Settings.TaskEveryone && p.Session != mine) continue; ViewItem i = Row(p.Key, p.Name, null, p.Cpu < .05 ? "0%" : p.Cpu.ToString("0.0") + "%", Util.FormatSize(p.Memory), p.User, p.Pid.ToString(), p.About); i.Tag = p;
                    if (i.Icon == null && (i.Picture == null || i.IsDir != p.Asked)) { i.IsDir = p.Asked; i.PictureSize = 16; string own = Settings.ModernIcons ? IconArt.ForProgram(p.File) : null; if (own != null) i.Icon = own; else if (p.File.Length > 0) { ViewItem it = i; i.Picture = IconLoader.Request(p.File, false, 16, false, view, delegate(Image im) { it.Picture = im; view.Invalidate(); }); } else i.Picture = Ico.Get("gear", 16); } // IsDir remembers whether the file was known when the picture was chosen
                    l.Add(i);
                }
                else if (page == "apps") foreach (IntPtr h in WindowList.All()) { if (h == Handle) continue; ViewItem i = Row(h.ToString(), Native.WindowText(h), null, Status(h)); i.Tag = h; if (i.Picture == null) { i.PictureSize = 16; i.Picture = WindowList.Sized(h, 16) ?? Ico.Get("app", 16); } l.Add(i); }
                else if (page == "users") l.AddRange(Sessions()); else if (page == "services") l.AddRange(Services());
            }
            finally { showing = false; }
            if (q.Length > 0) l = l.FindAll(delegate(ViewItem i) { return (i.Name + " " + string.Join(" ", i.Cols)).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; });
            int c = view.SortCol; bool d = view.SortDesc; l.Sort(delegate(ViewItem a, ViewItem b) { int r = Order(a, b, c); if (d) r = -r; return r != 0 ? r : string.Compare(a.Path, b.Path, StringComparison.Ordinal); });
            bool lost = false; foreach (ViewItem i in view.Items) if (i.Selected && !l.Contains(i)) { i.Selected = false; lost = true; } view.Items = l; view.Arrange(); if (lost || page == "services") Buttons();
        }
        static readonly int mine = Process.GetCurrentProcess().SessionId;
        static int Order(ViewItem a, ViewItem b, int c)
        {
            ProcessList.Proc x = a.Tag as ProcessList.Proc, y = b.Tag as ProcessList.Proc; if (x != null && y != null) { if (c == 1) return x.Cpu.CompareTo(y.Cpu); if (c == 2) return x.Memory.CompareTo(y.Memory); if (c == 4) return x.Pid.CompareTo(y.Pid); }
            return string.Compare(c == 0 ? a.Name : a.Cols[c - 1], c == 0 ? b.Name : b.Cols[c - 1], StringComparison.CurrentCultureIgnoreCase);
        }
        static string Ask(int id, int what) { IntPtr p; int n; if (!WTSQuerySessionInformation(IntPtr.Zero, id, what, out p, out n)) return ""; try { return Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); } }
        List<ViewItem> Sessions()
        {
            List<ViewItem> l = new List<ViewItem>(); IntPtr p; int n; if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out p, out n)) return l;
            try { for (int i = 0; i < n; i++) { SESSION s = (SESSION)Marshal.PtrToStructure(new IntPtr(p.ToInt32() + i * Marshal.SizeOf(typeof(SESSION))), typeof(SESSION)); string u = Ask(s.Id, 5); if (u.Length == 0) continue; ViewItem v = Row("s" + s.Id, u, "user", Marshal.PtrToStringUni(s.Station) + " (" + s.Id + ")", s.State == 0 ? "Active" : s.State == 4 ? "Disconnected" : "Connected"); v.Tag = s.Id; l.Add(v); } } finally { WTSFreeMemory(p); } return l;
        }
        List<ViewItem> services; int servicesAt;
        List<ViewItem> Services()
        {
            if (services != null && live.Count > 0 && Environment.TickCount - servicesAt < 4000) return new List<ViewItem>(services); servicesAt = Environment.TickCount; services = new List<ViewItem>();
            foreach (ServiceController s in ServiceController.GetServices()) using (s) { ViewItem i = Row("v" + s.ServiceName, s.DisplayName, "gear", Word(s.Status), s.ServiceName, live.ContainsKey("v" + s.ServiceName) && live["v" + s.ServiceName].Detail.Length > 0 ? live["v" + s.ServiceName].Detail : About(s.ServiceName)); i.Detail = i.Cols[2]; i.Faded = s.Status == ServiceControllerStatus.Stopped; i.Tag = s.ServiceName; services.Add(i); } return new List<ViewItem>(services);
        }
        static string About(string n) { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + n)) { string s = k == null ? "" : Convert.ToString(k.GetValue("Description", "")); return s.StartsWith("@") || s.Length == 0 ? " " : s; } }
        static string Word(ServiceControllerStatus s) { switch (s) { case ServiceControllerStatus.Running: return "Running"; case ServiceControllerStatus.Stopped: return "Stopped"; case ServiceControllerStatus.Paused: return "Paused"; case ServiceControllerStatus.StartPending: return "Starting"; case ServiceControllerStatus.StopPending: return "Stopping"; default: return s.ToString(); } }

        // ---- actions ----
        void Buttons()
        {
            List<ViewItem> s = view.Selection; bool on = s.Count > 0; if (page == "services") { on = s.Count == 1; bool r = on && s[0].Cols[0] == "Running"; string t = r ? "Stop" : "Start"; if (go.Text != t) { go.Text = t; go.Glyph = r ? "stop" : "play"; Bar(); } } if (page == "users") on = s.Count == 1; if (go.Enabled != on) go.Enabled = on;
        }
        void Act()
        {
            List<ViewItem> s = view.Selection; if (s.Count == 0) return;
            if (page == "processes") End(s, false); else if (page == "apps") foreach (ViewItem i in s) EndApp((IntPtr)i.Tag, i.Name); else if (page == "services") { if (s[0].Cols[0] == "Running") Service(s[0], "stop"); else Service(s[0], "start"); }
            else if (page == "users" && Msg.Confirm(this, "Log off", "Log off " + s[0].Name + "? Anything they haven't saved will be lost.", "Log off", true)) if (!WTSLogoffSession(IntPtr.Zero, (int)s[0].Tag, false)) Fail("Log off");
        }
        void Fail(string what) { int e = Marshal.GetLastWin32Error(); Msg.Show(this, what, e == 5 ? "Windows refused. This may need an administrator account." : new Win32Exception(e).Message, "error"); }
        void EndApp(IntPtr h, string name)
        {
            if (!Native.IsWindow(h)) return; if (!IsHungAppWindow(h)) { WindowList.Close(h); return; } int pid; Native.GetWindowThreadProcessId(h, out pid);
            if (Msg.Confirm(this, "Not responding", name + " is not responding. End it now? Anything not saved in it will be lost.", "End now", true)) { string err = Kill(pid); if (err != null) Msg.Show(this, "Task Manager", err, "error"); Read(); }
        }
        static string Kill(int pid)
        {
            try { using (Process p = Process.GetProcessById(pid)) p.Kill(); return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
            catch (Win32Exception) { try { Process.EnterDebugMode(); using (Process p = Process.GetProcessById(pid)) p.Kill(); return null; } catch (Win32Exception e) { return e.Message; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } finally { try { Process.LeaveDebugMode(); } catch (Win32Exception) { } } } // services need the extra right an administrator can ask for
        }
        static bool Vital(ProcessList.Proc p) { return p.Pid < 8 || Array.IndexOf(vital, p.Name.ToLowerInvariant()) >= 0; }
        void End(List<ViewItem> s, bool tree)
        {
            List<ProcessList.Proc> l = new List<ProcessList.Proc>(); foreach (ViewItem i in s) l.Add((ProcessList.Proc)i.Tag); if (tree) for (int k = 0; k < l.Count; k++) foreach (ProcessList.Proc p in procs) if (p.Parent == l[k].Pid && p.Created >= l[k].Created && !l.Contains(p)) l.Add(p); // Windows reuses numbers, so a child has to be younger
            ProcessList.Proc v = l.Find(Vital); if (v != null) { Msg.Show(this, "End process", v.Name + " is part of Windows. Windows would stop working without it, so it can't be ended here.", "warning"); return; }
            string what = l.Count == 1 ? l[0].Name : l.Count + " processes"; if (!Msg.Confirm(this, tree ? "End process tree" : "End process", "End " + what + "? Anything not saved in " + (l.Count == 1 ? "it" : "them") + " will be lost.", "End", true)) return;
            string err = null; int bad = 0; foreach (ProcessList.Proc p in l) { string e = Kill(p.Pid); if (e != null) { err = p.Name + ": " + e; bad++; } } if (err != null) Msg.Show(this, "End process", bad > 1 ? bad + " processes couldn't be ended. " + err : err, "error"); Read();
        }
        void Service(ViewItem i, string what)
        {
            string n = (string)i.Tag; if (what != "start" && !Msg.Confirm(this, what == "stop" ? "Stop service" : "Restart service", (what == "stop" ? "Stop " : "Restart ") + i.Name + "? Programs that use it may stop working properly.", what == "stop" ? "Stop" : "Restart", true)) return; Cursor = Cursors.WaitCursor; string err = null;
            Net.Work(this, delegate { try { using (ServiceController c = new ServiceController(n)) { if (what != "start") { c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); } if (what != "stop") { c.Start(); c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20)); } } } catch (InvalidOperationException e) { err = e.InnerException != null ? e.InnerException.Message : e.Message; } catch (System.ServiceProcess.TimeoutException) { err = "The service is taking a long time to answer."; } },
                delegate { Cursor = Cursors.Default; services = null; Fill(); if (err != null) Msg.Show(this, i.Name, err, "error"); });
        }
        void SwitchTo() { List<ViewItem> s = view.Selection; if (s.Count > 0) { WindowList.Activate((IntPtr)s[0].Tag); if (!Settings.TaskOnTop) WindowState = FormWindowState.Minimized; } }
        void Menu2(ViewItem i, Point at)
        {
            if (i == null) return; List<ViewItem> s = view.Selection; ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items;
            if (page == "apps") { Ui.Item(t, "Switch to", "open", delegate { SwitchTo(); }).Font = Theme.Bold; Ui.Item(t, "Minimise", "min", delegate { foreach (ViewItem k in s) Native.ShowWindowAsync((IntPtr)k.Tag, 6); }); Ui.Item(t, "Go to process", "taskmgr", delegate { int pid; Native.GetWindowThreadProcessId((IntPtr)i.Tag, out pid); Go("processes"); ViewItem f = view.Items.Find(delegate(ViewItem k) { return ((ProcessList.Proc)k.Tag).Pid == pid; }); if (f != null) view.SelectOnly(f); }); Ui.Sep(t); Ui.Item(t, "End task", "close", delegate { Act(); }); }
            else if (page == "services") { bool r = i.Cols[0] == "Running"; Ui.Item(t, "Start", "play", delegate { Service(i, "start"); }).Enabled = !r; Ui.Item(t, "Stop", "stop", delegate { Service(i, "stop"); }).Enabled = r; Ui.Item(t, "Restart", "refresh", delegate { Service(i, "restart"); }).Enabled = r; Ui.Sep(t); Ui.Item(t, "Open Services", "gear", delegate { Shell.Start(this, "services.msc", "", null, null); }); }
            else if (page == "users") { int id = (int)i.Tag; Ui.Item(t, "Disconnect", "eject", delegate { if (!Native.WTSDisconnectSession(IntPtr.Zero, id, false)) Fail("Disconnect"); }); Ui.Item(t, "Send a message...", "chat", delegate { string x = Prompt.Ask(this, "Message to " + i.Name, "They see it on their screen straight away.", "", "Send"); int resp; if (x != null && x.Length > 0 && !WTSSendMessage(IntPtr.Zero, id, "Message from " + Environment.UserName, ("Message from " + Environment.UserName).Length * 2, x, x.Length * 2, 0x40, 0, out resp, false)) Fail("Message"); }); Ui.Sep(t); Ui.Item(t, "Log off", "logoff", delegate { Act(); }); }
            else
            {
                ProcessList.Proc p = (ProcessList.Proc)i.Tag; Ui.Item(t, "End process", "close", delegate { Act(); }).Font = Theme.Bold; Ui.Item(t, "End process tree", "tree", delegate { End(s, true); }); Ui.Sep(t); ToolStripMenuItem pr = Ui.Item(t, "Priority", "chart", null); string[] w = { "Realtime|256", "High|128", "Above normal|32768", "Normal|32", "Below normal|16384", "Low|64" }; int cur = 0; try { using (Process x = Process.GetProcessById(p.Pid)) cur = (int)x.PriorityClass; } catch (Win32Exception) { pr.Enabled = false; } catch (ArgumentException) { pr.Enabled = false; } catch (InvalidOperationException) { pr.Enabled = false; }
                foreach (string k in w) { string[] f = k.Split('|'); int c = int.Parse(f[1]); Ui.Check(pr.DropDownItems, f[0], c == cur, delegate { SetPriority(p, c, f[0]); }); } if (Environment.ProcessorCount > 1) { ToolStripMenuItem a = Ui.Item(t, "Processors it may use", "hardware", null); int mask = Affinity(p, 0); if (mask == 0) a.Enabled = false; for (int k = 0; k < Environment.ProcessorCount && k < 31; k++) { int bit = 1 << k; Ui.Check(a.DropDownItems, "CPU " + k, (mask & bit) != 0, delegate { if ((mask ^ bit) != 0) Affinity(p, mask ^ bit); }); } }
                Ui.Sep(t); bool has = p.File.Length > 0; Ui.Item(t, "Open file location", "folder", delegate { Shell.Explore(Path.GetDirectoryName(p.File)); }).Enabled = has; Ui.Item(t, "Copy path", "copy", delegate { Clipboard.SetText(p.File); }).Enabled = has; Ui.Item(t, "Properties", "props", delegate { Shell.Start(this, p.File, null, null, "properties"); }).Enabled = has;
            }
            m.Show(at);
        }
        static int Affinity(ProcessList.Proc p, int set) { try { using (Process x = Process.GetProcessById(p.Pid)) { if (set != 0) x.ProcessorAffinity = new IntPtr(set); return x.ProcessorAffinity.ToInt32(); } } catch (Win32Exception) { return 0; } catch (ArgumentException) { return 0; } catch (InvalidOperationException) { return 0; } }
        void SetPriority(ProcessList.Proc p, int c, string word)
        {
            if (c == 256 && !Msg.Confirm(this, "Priority", "Realtime priority can stop the mouse, keyboard and everything else from responding. Use it for " + p.Name + " anyway?", "Use realtime", true)) return;
            try { using (Process x = Process.GetProcessById(p.Pid)) x.PriorityClass = (ProcessPriorityClass)c; } catch (Win32Exception e) { Msg.Show(this, "Priority", e.Message, "error"); } catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
        void More()
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; Ui.Check(t, "Always on top", Settings.TaskOnTop, delegate { TopMost = Settings.TaskOnTop = !Settings.TaskOnTop; Settings.Save(); }); Ui.Check(t, "Processes from all users", Settings.TaskEveryone, delegate { Settings.TaskEveryone = !Settings.TaskEveryone; Settings.Save(); Fill(); });
            ToolStripMenuItem s = Ui.Item(t, "Update speed", "clock", null); string[] w = { "High|500", "Normal|1500", "Low|4000", "Paused|0" }; foreach (string k in w) { string[] f = k.Split('|'); int v = int.Parse(f[1]); Ui.Check(s.DropDownItems, f[0], Settings.TaskSpeed == v, delegate { Settings.TaskSpeed = v; Settings.Save(); Speed(); }); } Ui.Item(t, "Refresh now", "refresh", delegate { Read(); }); Ui.Sep(t); Ui.Item(t, "Windows' own Task Manager", "open", delegate { WinApps.Original(this, "taskmgr.exe", ""); }); m.Show(more, new Point(more.Width - m.PreferredSize.Width, more.Height + 2));
        }
        public override void OnTheme() { base.OnTheme(); if (perf != null) view.BackColor = Theme.Surface; }
    }

    /// <summary>Asks for one line of text; null when cancelled.</summary>
    internal class Prompt : ChromeForm
    {
        readonly TextField box;
        Prompt(string title, string text, string preset, string ok, bool secret)
        {
            Text = title; Resizable = ShowMin = ShowInTaskbar = false; SetIcon("info"); TextLabel l = new TextLabel(text); l.Muted = true; int h = l.HeightFor(372); ClientSize = new Size(420, TitleH + h + 104); l.SetBounds(24, TitleH + 6, 372, h); box = new TextField("", null); box.SetBounds(24, TitleH + h + 14, 372, 32); box.Text = preset; box.Box.UseSystemPasswordChar = secret; box.Box.SelectAll();
            FlatButton o = new FlatButton(ok, null, null), c = new FlatButton("Cancel", null, null); o.Primary = true; o.DialogResult = DialogResult.OK; c.DialogResult = DialogResult.Cancel; o.Width = c.Width = Math.Max(90, o.Width); c.Location = new Point(396 - c.Width, ClientSize.Height - 44); o.Location = new Point(c.Left - 8 - o.Width, c.Top); Controls.AddRange(new Control[] { l, box, o, c }); AcceptButton = o; CancelButton = c; ActiveControl = box.Box; StartPosition = FormStartPosition.CenterParent;
        }
        public static string Ask(Form owner, string title, string text, string preset, string ok) { using (Prompt p = new Prompt(title, text, preset, ok, false)) return p.ShowDialog(owner) == DialogResult.OK ? p.box.Text.Trim() : null; }
    }
}
