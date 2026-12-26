using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    internal class ProgramNode { public string Name = "", Path = ""; public bool IsDir, Open; public List<ProgramNode> Kids = new List<ProgramNode>(); }

    /// <summary>The merged All Users + current user program tree, scanned in the background and refreshed when it changes on disk.</summary>
    internal static class ProgramIndex
    {
        public static ProgramNode Root = new ProgramNode(); public static List<ProgramNode> Flat = new List<ProgramNode>(); static volatile bool dirty = true; static bool busy, watching;
        static readonly Dictionary<string, int> usage = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); static string UsageFile { get { return System.IO.Path.Combine(Settings.Dir, "usage.txt"); } }
        public static void Refresh(Control owner, MethodInvoker done)
        {
            if (!dirty || busy) return; busy = true; dirty = false; Thread t = new Thread(delegate() { Scan(); try { owner.BeginInvoke(new MethodInvoker(delegate { busy = false; done(); })); } catch (InvalidOperationException) { busy = false; } }); t.IsBackground = true; t.Start();
        }
        public static void Scan()
        {
            ProgramNode r = new ProgramNode(); List<ProgramNode> flat = new List<ProgramNode>();
            foreach (string d in new string[] { Places.CommonPrograms, Places.Programs }) Merge(r, d, 0);
            foreach (string d in new string[] { Places.CommonStartMenu, Places.StartMenu }) try { if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d)) AddFile(r, f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Sort(r); Flatten(r, flat); Root = r; Flat = flat;
            if (!watching) { watching = true; foreach (string d in new string[] { Places.CommonStartMenu, Places.StartMenu }) if (Directory.Exists(d)) { FileSystemWatcher w = new FileSystemWatcher(d); w.IncludeSubdirectories = true; FileSystemEventHandler h = delegate { dirty = true; }; w.Created += h; w.Deleted += h; w.Renamed += delegate { dirty = true; }; w.EnableRaisingEvents = true; GC.KeepAlive(w); keep.Add(w); } }
        }
        static readonly List<FileSystemWatcher> keep = new List<FileSystemWatcher>();
        static void Merge(ProgramNode into, string dir, int depth)
        {
            if (depth > 8 || !Directory.Exists(dir)) return;
            try
            {
                foreach (string d in Directory.GetDirectories(dir)) { string n = System.IO.Path.GetFileName(d); ProgramNode k = into.Kids.Find(delegate(ProgramNode x) { return x.IsDir && Util.Same(x.Name, n); }); if (k == null) { k = new ProgramNode(); k.Name = n; k.Path = d; k.IsDir = true; into.Kids.Add(k); } Merge(k, d, depth + 1); }
                foreach (string f in Directory.GetFiles(dir)) AddFile(into, f);
            }
            catch (IOException e) { Log.Error("Program scan", e); } catch (UnauthorizedAccessException) { }
        }
        static void AddFile(ProgramNode into, string f)
        {
            string n = System.IO.Path.GetFileName(f); if (Util.Same(n, "desktop.ini") || (File.GetAttributes(f) & FileAttributes.Hidden) != 0) return; ProgramNode k = new ProgramNode(); k.Name = System.IO.Path.GetFileNameWithoutExtension(f); k.Path = f;
            if (!into.Kids.Exists(delegate(ProgramNode x) { return !x.IsDir && Util.Same(x.Name, k.Name); })) into.Kids.Add(k);
        }
        static void Sort(ProgramNode n) { n.Kids.Sort(delegate(ProgramNode a, ProgramNode b) { return a.IsDir != b.IsDir ? (a.IsDir ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); foreach (ProgramNode k in n.Kids) if (k.IsDir) Sort(k); }
        static void Flatten(ProgramNode n, List<ProgramNode> l) { foreach (ProgramNode k in n.Kids) if (k.IsDir) Flatten(k, l); else l.Add(k); }
        public static string FindPath(string name) { ProgramNode n = Flat.Find(delegate(ProgramNode x) { return Util.Same(x.Name, name); }); return n == null ? null : n.Path; }

        public static void LoadUsage() { usage.Clear(); string t = Util.ReadShared(UsageFile); if (t != null) foreach (string l in t.Split('\n')) { string[] f = l.Trim().Split('\t'); int c; if (f.Length == 2 && int.TryParse(f[1], out c)) usage[f[0]] = c; } }
        public static void Used(string path) { int c; usage.TryGetValue(path, out c); usage[path] = c + 1; SaveUsage(); }
        public static void Forget(string path) { usage[path] = 0; SaveUsage(); }
        public static void ClearUsage() { usage.Clear(); SaveUsage(); }
        static void SaveUsage() { StringBuilder s = new StringBuilder(); foreach (KeyValuePair<string, int> k in usage) s.Append(k.Key).Append('\t').Append(k.Value).Append("\r\n"); try { File.WriteAllText(UsageFile, s.ToString(), Encoding.UTF8); } catch (IOException e) { Log.Error("Usage", e); } }
        public static List<string> Frequent(int n, List<string> except)
        {
            List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>(usage); l.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); }); List<string> r = new List<string>();
            foreach (KeyValuePair<string, int> k in l) if (r.Count < n && k.Value > 0 && File.Exists(k.Key) && !except.Contains(k.Key)) r.Add(k.Key);
            foreach (string s in new string[] { "Windows Media Player", "Notepad", "Command Prompt", "Calculator", "Paint", "Windows Explorer", "Tour Windows XP", "Files and Settings Transfer Wizard" }) { if (r.Count >= n) break; string p = FindPath(s); int c; if (p != null && !r.Contains(p) && !except.Contains(p) && !(usage.TryGetValue(p, out c) && c == 0)) r.Add(p); } return r;
        }
    }

    internal class StartMenu : Form, IGlass
    {
        enum Page { Home, All, Search }
        class Row { public Rectangle R; public string Text, Path, Icon, Glyph; public string Sub; public bool Bold, Line, Left, Footer, Tile, Label, Chip, Round; public int Indent; public ProgramNode Node; public Places.Place Place; public MethodInvoker Go; }
        readonly Taskbar bar; readonly List<Row> rows = new List<Row>(); readonly TextField box = new TextField("Search programs or type a command", "search"); Page page; int scroll, contentH, sel = -1; Rectangle listArea; Image face; string faceKey; bool closing; int leftW;
        const int FootH = 58; static bool Modern { get { return Settings.ModernStart; } } static int HeadH { get { return Modern ? 76 : 64; } } Bitmap back; readonly List<string[]> recent = new List<string[]>(); readonly ToolTip tip = new ToolTip();

        public StartMenu(Taskbar b)
        {
            bar = b; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; KeyPreview = true; AutoScaleMode = AutoScaleMode.None; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Controls.Add(box); box.Box.TextChanged += delegate { page = box.Text.Trim().Length > 0 ? Page.Search : Page.Home; scroll = 0; Build(); sel = page == Page.Search ? FirstLeft() : -1; Invalidate(); }; ProgramIndex.LoadUsage(); Restyle();
        }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW; p.ClassStyle |= 0x20000; return p; } }
        public Bitmap Backdrop() { return Modern && back != null && back.Size == Size ? back : null; }
        static int WantHeight { get { return Math.Min(Settings.StartHeight, Screen.PrimaryScreen.WorkingArea.Height - 20); } }
        public void Fit() { if (Height != WantHeight) Restyle(); }
        public void Restyle()
        {
            Size = new Size(Settings.StartWidth, WantHeight); BackColor = Modern ? Theme.Back : Theme.Surface; leftW = Modern ? Width : Width * 54 / 100; box.Pill = Modern; box.OnTheme(); if (Modern) box.SetBounds(26, 24, Width - 52, 38); else box.SetBounds(12, Height - FootH + 14, leftW - 24, 30);
            Region old = Region; Region = Settings.CornerRadius == 0 ? null : new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Settings.CornerRadius)); if (old != null) old.Dispose(); Build(); Invalidate();
        }
        public void Popup(Point at)
        {
            page = Page.Home; scroll = 0; sel = -1; box.Text = ""; Location = at; if (back != null) back.Dispose(); back = null; if (Modern) { using (Bitmap s = Glass.Snap()) if (s != null) back = Glass.Behind(s, Bounds, Theme.Back, Glass.Alpha); Recent(); } Build(); closing = false; Bitmap was = null; if (Settings.Animations) { was = Glass.Shot(Bounds, Size); entering = was; box.Visible = false; } Show(); Native.ForceForeground(Handle); box.Box.Focus(); if (!Visible) Log.Write("Start closed while opening");
            if (was != null) { using (was) Arrive(was, bar.EdgeIndex == 1 ? -24 : 24); entering = null; box.Visible = true; box.Box.Focus(); Invalidate(true); Update(); }
            ProgramIndex.Refresh(this, delegate { Seed(); Build(); Invalidate(); });
        }
        Bitmap entering; // the screen as it was, while the menu slides in
        [System.Runtime.InteropServices.DllImport("msimg32")] static extern bool AlphaBlend(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int sw, int sh, int blend);
        [System.Runtime.InteropServices.DllImport("gdi32")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int op);
        [System.Runtime.InteropServices.DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr h); [System.Runtime.InteropServices.DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, int[] info, int use, out IntPtr bits, IntPtr map, int at);
        /// <summary>A picture in ordinary memory: mixing pictures that live on the graphics card is slow.</summary>
        static IntPtr Plain(int w, int h) { IntPtr bits; return CreateDIBSection(IntPtr.Zero, new int[] { 40, w, -h, 1 | 32 << 16, 0, 0, 0, 0, 0, 0, 0 }, 0, out bits, IntPtr.Zero, 0); } [System.Runtime.InteropServices.DllImport("gdi32")] static extern bool DeleteDC(IntPtr h); [System.Runtime.InteropServices.DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [System.Runtime.InteropServices.DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
        /// <summary>Fades and slides the menu in. Windows XP is slow at moving see-through windows, so each step is mixed from two pictures and drawn in place. Steps go by the clock: a slow PC shows fewer of them, not a longer animation.</summary>
        void Arrive(Bitmap was, int far)
        {
            const int Long = 170, Copy = 0xCC0020; int W = Width, H = Height; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            using (Graphics s = CreateGraphics())
            {
                IntPtr to = s.GetHdc(), a = CreateCompatibleDC(to), b = CreateCompatibleDC(to), m = CreateCompatibleDC(to), ha = Plain(W, H), hb = Plain(W, H), hm = Plain(W, H), oa = SelectObject(a, ha), ob = SelectObject(b, hb), om = SelectObject(m, hm);
                entering = null; using (Graphics g = Graphics.FromHdc(a)) g.DrawImage(was, new Rectangle(0, 0, W, H)); using (Graphics g = Graphics.FromHdc(b)) { OnPaint(new PaintEventArgs(g, ClientRectangle)); box.PaintFace(g); } w.Reset(); w.Start();
                for (double t = 0; t < 1; )
                {
                    long began = w.ElapsedMilliseconds;                     t = Math.Min(1, (w.ElapsedMilliseconds + 8) / (double)Long); double k = 1 - (1 - t) * (1 - t) * (1 - t); int y = (int)Math.Round(far * (1 - k)), top = Math.Max(0, y), h = H - Math.Abs(y);
                    BitBlt(m, 0, 0, W, H, a, 0, 0, Copy); AlphaBlend(m, 0, top, W, h, b, 0, Math.Max(0, -y), W, h, (int)(255 * Math.Min(1, k * 1.1)) << 16); BitBlt(to, 0, 0, W, H, m, 0, 0, Copy); if (w.ElapsedMilliseconds - began < 6) System.Threading.Thread.Sleep(1);
                }
                SelectObject(a, oa); SelectObject(b, ob); SelectObject(m, om); foreach (IntPtr o in new IntPtr[] { ha, hb, hm }) DeleteObject(o); foreach (IntPtr o in new IntPtr[] { a, b, m }) DeleteDC(o); s.ReleaseHdc(to);
            }
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ProgramIndex.Refresh(this, delegate { Seed(); Build(); }); }
        static void Seed()
        {
            if (Settings.PinsSeeded) return; Settings.PinsSeeded = true; List<string> l = Settings.List(Settings.PinnedPrograms); foreach (string n in new string[] { "Internet Explorer", "Outlook Express", "Windows Media Player", "Windows Movie Maker", "Notepad", "Calculator", "Paint", "Command Prompt" }) { string p = ProgramIndex.FindPath(n); if (p != null && !l.Contains(p)) l.Add(p); } Settings.PinnedPrograms = Settings.Join(l); Settings.SaveTo(Settings.FilePath);
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!closing && !menuOpen) { closing = true; Hide(); } }
        bool menuOpen;

        // ---- content ----
        Row Add(Rectangle r, string text) { Row x = new Row(); x.R = r; x.Text = text; rows.Add(x); return x; }
        public void ShowPage(string p) { page = p == "all" ? Page.All : Page.Home; Build(); Invalidate(); }
        void Build()
        {
            rows.Clear(); int top = HeadH + 8, bottom = Height - FootH; listArea = new Rectangle(0, top, leftW, bottom - top - 40); int y = top - scroll, w = leftW - 16, big = 42, small = 27;
            if (Modern) { listArea = new Rectangle(0, top, Width, bottom - top); if (page == Page.Home) ModernHome(ref y); else if (page == Page.All) ModernAll(ref y); else { Row b = Add(new Rectangle(Pad + 6, y, 200, 26), "Best match"); b.Label = b.Left = b.Bold = true; y += 30; Results(ref y, Width - Pad * 2, 40); } contentH = y + scroll - top; ModernRest(); return; }
            else if (page == Page.Home)
            {
                List<string> pins = Settings.List(Settings.PinnedPrograms); foreach (string p in pins) { Row r = Add(new Rectangle(8, y, w, big), Path.GetFileNameWithoutExtension(p)); r.Path = p; r.Bold = true; r.Left = true; y += big; }
                if (pins.Count > 0) { Add(new Rectangle(16, y + 4, w - 16, 1), "").Line = true; rows[rows.Count - 1].Left = true; y += 9; }
                foreach (string p in ProgramIndex.Frequent(Settings.StartFrequentCount, pins)) { if (y + big > listArea.Bottom + scroll) break; Row r = Add(new Rectangle(8, y, w, big), Path.GetFileNameWithoutExtension(p)); r.Path = p; r.Left = true; y += big; }
            }
            else if (page == Page.All) Tree(ProgramIndex.Root, 0, ref y, w, small);
            else Results(ref y, w, small + 5);
            contentH = y + scroll - top;
            Row all = Add(new Rectangle(8, bottom - 36, w, 32), page == Page.Home ? "All Programs" : "Back"); all.Glyph = page == Page.Home ? "right" : "left"; all.Bold = true; all.Left = true; all.Footer = true; all.Go = delegate { bool h = page == Page.Home; if (box.Text.Length > 0) box.Text = ""; page = h ? Page.All : Page.Home; scroll = 0; sel = -1; Build(); Invalidate(); };
            y = top; int rx = leftW + 8, rw = Width - leftW - 16; List<string> links = Settings.List(Settings.StartLinks); int n = 0, seps = 0; foreach (string l in links) if (l == "-") seps++; else n++; int rh = n == 0 ? 0 : Util.Clamp((bottom - top - seps * 9) / n, 22, 33);
            foreach (string l in links)
            {
                if (l == "-") { Add(new Rectangle(rx + 8, y + 4, rw - 16, 1), "").Line = true; y += 9; continue; } Places.Place p = Places.Find(l); if (p == null || y + rh > bottom) continue; Row r = Add(new Rectangle(rx, y, rw, rh), p.Text); r.Place = p; r.Icon = p.Icon; r.Bold = p.Id == "Documents" || p.Id == "Computer" || p.Id == "Pictures" || p.Id == "Music"; y += rh;
            }
            int bx = Width - 12; Foot("power", "Turn Off", "/power off", ref bx); Foot("logoff", "Log Off", "/power logoff", ref bx);
        }
        const int Pad = 26;
        void Head(string t, int y, string button, string glyph, MethodInvoker go)
        {
            Row l = Add(new Rectangle(Pad + 6, y, 300, 28), t); l.Label = l.Left = l.Bold = true; if (button == null) return; int w = TextRenderer.MeasureText(button, Theme.Font).Width + 44; Row b = Add(new Rectangle(Width - Pad - w, y, w, 28), button); b.Glyph = glyph; b.Left = b.Chip = true; b.Go = go;
        }
        void To(Page p) { page = p; scroll = 0; sel = -1; Build(); Invalidate(); }
        /// <summary>The newest documents, with how long ago each was opened. Read once each time the menu opens.</summary>
        void Recent()
        {
            recent.Clear(); if (!Settings.StartRecent || !Directory.Exists(Places.Recent)) return; try
            {
                FileInfo[] f = new DirectoryInfo(Places.Recent).GetFiles("*.lnk"); Array.Sort(f, delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                foreach (FileInfo x in f) { if (recent.Count >= 4) break; string n = Path.GetFileNameWithoutExtension(x.Name); if (Path.GetExtension(n).Length > 1) recent.Add(new string[] { x.FullName, n, Ago(DateTime.Now - x.LastWriteTime) }); }
            }
            catch (IOException e) { Log.Error("Recent documents", e); } catch (UnauthorizedAccessException e) { Log.Error("Recent documents", e); }
        }
        static string Ago(TimeSpan t) { return t.TotalMinutes < 2 ? "Just now" : t.TotalHours < 1 ? (int)t.TotalMinutes + " minutes ago" : t.TotalHours < 2 ? "1 hour ago" : t.TotalDays < 1 ? (int)t.TotalHours + " hours ago" : t.TotalDays < 2 ? "Yesterday" : (int)t.TotalDays + " days ago"; }
        void ModernHome(ref int y)
        {
            int full = Width - Pad * 2; Head("Pinned", y, "All programs", "right", delegate { To(Page.All); }); y += 38; List<string> pins = Settings.List(Settings.PinnedPrograms); int cols = Math.Max(4, full / 102), cw = full / cols, n = 0; const int ch = 88;
            foreach (string p in pins) { Row r = Add(new Rectangle(Pad + n % cols * cw + 2, y + n / cols * ch, cw - 4, ch - 4), Path.GetFileNameWithoutExtension(p)); r.Path = p; r.Left = r.Tile = true; n++; } if (n == 0) { Row e = Add(new Rectangle(Pad + 6, y, full, 40), "Right-click a program to pin it here"); e.Label = e.Left = true; n = 1; } y += (n + cols - 1) / cols * ch + 10;
            List<string[]> l = new List<string[]>(recent); foreach (string p in ProgramIndex.Frequent(Settings.StartFrequentCount, pins)) if (l.Count < 6) l.Add(new string[] { p, Path.GetFileNameWithoutExtension(p), "Program" });
            if (l.Count > 0) { Head("Recommended", y, null, null, null); y += 34; int w = full / 2; for (n = 0; n < l.Count; n++) { Row r = Add(new Rectangle(Pad + n % 2 * w, y + n / 2 * 52, w - 6, 48), l[n][1]); r.Path = l[n][0]; r.Sub = l[n][2]; r.Left = true; } y += (n + 1) / 2 * 52 + 10; }
            List<string> links = Settings.List(Settings.StartLinks); links.RemoveAll(delegate(string s) { return s == "-" || Places.Find(s) == null; }); if (links.Count == 0) return; Head("Places", y, null, null, null); y += 36; int x = Pad + 2;
            foreach (string s in links) { Places.Place p = Places.Find(s); int w = TextRenderer.MeasureText(p.Text, Theme.Font).Width + 44; if (x > Pad + 2 && x + w > Width - Pad) { x = Pad + 2; y += 40; } Row r = Add(new Rectangle(x, y, w, 34), p.Text); r.Place = p; r.Icon = p.Icon; r.Left = r.Chip = true; x += w + 7; } y += 48;
        }
        void ModernAll(ref int y)
        {
            Head("All programs", y, "Back", "left", delegate { To(Page.Home); }); y += 38; string letter = null; List<ProgramNode> az = new List<ProgramNode>(ProgramIndex.Root.Kids); az.Sort(delegate(ProgramNode a, ProgramNode b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            foreach (ProgramNode k in az)
            {
                string c = k.Name.Length == 0 || !char.IsLetter(k.Name[0]) ? "#" : k.Name.Substring(0, 1).ToUpper(); if (c != letter) { letter = c; Row h = Add(new Rectangle(Pad + 10, y, 60, 30), c); h.Label = h.Left = true; y += 30; } Node(k, 0, ref y);
            }
        }
        void Node(ProgramNode k, int depth, ref int y)
        {
            Row r = Add(new Rectangle(Pad, y, Width - Pad * 2, 40), k.Name); r.Node = k; r.Path = k.Path; r.Indent = depth * 26; r.Left = true; if (k.IsDir) { r.Icon = k.Open ? "folder-open" : "folder"; r.Glyph = k.Open ? "uparrow" : "down"; } y += 41; if (k.IsDir && k.Open) foreach (ProgramNode c in k.Kids) Node(c, depth + 1, ref y);
        }
        void ModernRest()
        {
            int x = Width - Pad; Quick("power", "Turn off or restart", "/power off", ref x); Quick("logoff", "Log off or lock", "/power logoff", ref x); Quick("gear", "Control Panel", "/control", ref x);
            Row u = Add(new Rectangle(Pad - 4, Height - FootH + 8, TextRenderer.MeasureText(Environment.UserName, Theme.Bold).Width + 62, 42), Environment.UserName); u.Footer = true; u.Go = delegate { Hide(); Shell.Start(null, "control.exe", "nusrmgr.cpl", null, null); }; u.Glyph = "user";
        }
        void Quick(string g, string t, string args, ref int x) { x -= 40; Row r = Add(new Rectangle(x, Height - FootH + 9, 40, 40), t); r.Glyph = g; r.Footer = r.Round = true; r.Go = delegate { Hide(); Shell.Tool(args); }; x -= 4; }
        void Foot(string g, string t, string args, ref int x) { int w = TextRenderer.MeasureText(t, Theme.Font).Width + 44; x -= w; Row r = Add(new Rectangle(x, Height - FootH + 13, w, 32), t); r.Glyph = g; r.Footer = true; r.Go = delegate { Hide(); Shell.Tool(args); }; x -= 6; }
        void Tree(ProgramNode n, int depth, ref int y, int w, int h) { foreach (ProgramNode k in n.Kids) { Row r = Add(new Rectangle(8, y, w, h), k.Name); r.Node = k; r.Path = k.Path; r.Indent = depth * 16; r.Left = true; if (k.IsDir) r.Icon = k.Open ? "folder-open" : "folder"; y += h; if (k.IsDir && k.Open) Tree(k, depth + 1, ref y, w, h); } }
        void Results(ref int y, int w, int h)
        {
            string q = box.Text.Trim(); List<ProgramNode> hit = new List<ProgramNode>(); foreach (ProgramNode p in ProgramIndex.Flat) if (Score(p.Name, q) > 0) hit.Add(p); hit.Sort(delegate(ProgramNode a, ProgramNode b) { int c = Score(b.Name, q).CompareTo(Score(a.Name, q)); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            int lx = Modern ? Pad : 8, at = rows.Count;
            for (int i = 0; i < hit.Count && i < 30; i++) { Row r = Add(new Rectangle(lx, y, w, h), hit[i].Name); r.Path = hit[i].Path; r.Left = true; y += h; }
            foreach (Places.Place p in Places.All) if (Score(p.Text, q) > 0) { Row r = Add(new Rectangle(lx, y, w, h), p.Text); r.Place = p; r.Icon = p.Icon; r.Left = true; y += h; }
            foreach (KeyValuePair<string, string[]> c in ControlPanel.Index) if (Score(c.Value[0], q) > 0) { string id = c.Key; Row r = Add(new Rectangle(lx, y, w, h), c.Value[0]); r.Icon = c.Value[1]; r.Left = true; r.Go = delegate { Hide(); Shell.Tool("/control " + id); }; y += h; }
            Row run = Add(new Rectangle(lx, y, w, h), "Run \"" + q + "\""); run.Icon = "run"; run.Left = true; run.Go = delegate { Hide(); if (Shell.RunCommand(null, q, null)) RunDialog.Remember(q); }; y += h;
            Row fs = Add(new Rectangle(lx, y, w, h), "Search files for \"" + q + "\""); fs.Icon = "search"; fs.Left = true; fs.Go = delegate { Hide(); Shell.Tool("/search " + Util.Quote(q)); }; y += h;
            if (Modern) { bool first = true; foreach (Row r in rows) if (!r.Label) { r.R.Y += first ? 0 : 58; if (first) { r.R.Height = 58; r.Sub = r.Path != null ? "Program" : r.Place != null ? "Place" : r.Icon == "run" ? "Command" : "Control Panel"; first = false; } } y += 58; Row more = Add(new Rectangle(Pad + 6, listArea.Y - scroll + 96, 200, 26), "More results"); more.Label = more.Left = more.Bold = true; }
        }
        static int Score(string name, string q) { int i = name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase); return i < 0 ? 0 : i == 0 ? 3 : name[i - 1] == ' ' ? 2 : 1; }

        // ---- painting ----
        Image Face()
        {
            string dir = Path.Combine(Places.CommonAppData, @"Microsoft\User Account Pictures"), f = Path.Combine(dir, Environment.UserName + ".bmp"); if (!File.Exists(f)) f = Path.Combine(dir, "guest.bmp"); string key = f + (File.Exists(f) ? File.GetLastWriteTime(f).Ticks : 0); if (key == faceKey) return face; faceKey = key; face = null;
            if (File.Exists(f) && !f.EndsWith("guest.bmp")) try { using (Image i = Image.FromFile(f)) face = Ico.Resize(i, 44, 44); } catch (OutOfMemoryException) { Log.Write("User picture unreadable"); } if (face == null) face = Ico.Get("user", 44); return face;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (entering != null) { e.Graphics.DrawImage(entering, ClientRectangle); return; } if (Modern) { PaintModern(e.Graphics); return; } Graphics g = e.Graphics; g.Clear(Theme.Surface); using (SolidBrush b = new SolidBrush(Theme.Raised)) g.FillRectangle(b, leftW, HeadH, Width - leftW, Height);
            Rectangle hd = new Rectangle(0, 0, Width, HeadH); using (LinearGradientBrush b = new LinearGradientBrush(hd, Theme.Mix(Theme.Bar, Color.White, .12), Theme.Bar, 0f)) g.FillRectangle(b, hd);
            using (GraphicsPath p = Theme.Round(new RectangleF(12, 10, 44, 44), Theme.Radius(8))) { GraphicsState s = g.Save(); g.SetClip(p, CombineMode.Intersect); g.DrawImage(Face(), 12, 10, 44, 44); g.Restore(s); } Theme.Draw(g, Environment.UserName, Theme.Title, new Rectangle(66, 0, Width - 80, HeadH), Theme.BarText, Theme.Left);
            Region clip = g.Clip; for (int i = 0; i < rows.Count; i++) { Row r = rows[i]; bool list = r.Left && !r.Footer; if (list) g.SetClip(listArea); Theme.ClipText = list; PaintRow(g, r, i == sel); Theme.ClipText = false; if (list) g.Clip = clip; }
            if (contentH > listArea.Height) { int th = Math.Max(30, listArea.Height * listArea.Height / contentH), ty = listArea.Y + (listArea.Height - th) * scroll / Math.Max(1, contentH - listArea.Height); Theme.Fill(g, Theme.Mix(Theme.Surface, Theme.Sub, .5), new Rectangle(leftW - 6, ty, 4, th), 2); }
            using (Pen p = new Pen(Theme.Border)) { g.DrawLine(p, 0, Height - FootH, Width, Height - FootH); g.DrawLine(p, 16, Height - FootH - 40, leftW - 16, Height - FootH - 40); } Theme.Stroke(g, Theme.Mix(Theme.Border, Theme.Bar, .5), ClientRectangle, Settings.CornerRadius);
        }
        void PaintModern(Graphics g)
        {
            Rectangle all = new Rectangle(Point.Empty, Size); if (back != null && back.Size == Size) g.DrawImage(back, all); else g.Clear(Theme.Back); Rectangle foot = new Rectangle(0, Height - FootH, Width, FootH);
            using (SolidBrush b = new SolidBrush(Settings.DarkMode ? Color.FromArgb(70, Color.Black) : Color.FromArgb(70, Color.White))) g.FillRectangle(b, foot); using (Pen p = new Pen(Theme.CardLine)) g.DrawLine(p, 0, foot.Y, Width, foot.Y);
            Region clip = g.Clip; for (int i = 0; i < rows.Count; i++) { Row r = rows[i]; bool list = !r.Footer; if (list && (r.R.Bottom < listArea.Y || r.R.Y > listArea.Bottom)) continue; if (list) g.SetClip(listArea); Theme.ClipText = list; PaintRow(g, r, i == sel); Theme.ClipText = false; if (list) g.Clip = clip; }
            if (contentH > listArea.Height) { int th = Math.Max(30, listArea.Height * listArea.Height / contentH), ty = listArea.Y + (listArea.Height - th) * scroll / Math.Max(1, contentH - listArea.Height); Theme.Fill(g, Color.FromArgb(120, Theme.Sub), new Rectangle(Width - 9, ty, 4, th), 2); }
            Theme.Stroke(g, Color.FromArgb(Settings.DarkMode ? 40 : 170, Color.White), Rectangle.Inflate(all, -1, -1), Math.Max(0, Settings.CornerRadius - 1)); Theme.Stroke(g, Theme.Mix(Theme.Border, Theme.Text, .15), all, Settings.CornerRadius);
        }
        /// <summary>The parts only the modern layout has. Returns false for rows both layouts draw the same way.</summary>
        bool PaintNew(Graphics g, Row r, bool s)
        {
            int px = 32; if (r.Footer && !r.Round)
            {
                if (s) Theme.Fill(g, Theme.Card, r.R, Theme.Radius(8)); Rectangle c = new Rectangle(r.R.X + 6, r.R.Y + 5, 32, 32); using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(c); GraphicsState st = g.Save(); g.SetClip(p, CombineMode.Intersect); g.DrawImage(Face(), c); g.Restore(st); } SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; using (Pen o = new Pen(Theme.Mix(Theme.Back, Theme.Sub, .35), 1.6f)) g.DrawEllipse(o, c); g.SmoothingMode = m; Theme.Draw(g, r.Text, Theme.Bold, new Rectangle(c.Right + 10, r.R.Y, r.R.Right - c.Right - 10, r.R.Height), Theme.Text, Theme.Left); return true;
            }
            if (r.Round) { if (s) { Theme.Fill(g, r.Glyph == "power" ? Theme.Danger : Theme.Card, r.R, Theme.Radius(8)); if (r.Glyph != "power") Theme.Stroke(g, Theme.CardLine, r.R, Theme.Radius(8)); } Ico.DrawGlyph(g, r.Glyph, r.R, 18, s && r.Glyph == "power" ? Color.White : Theme.Text); return true; }
            if (r.Chip)
            {
                int rad = Settings.CornerRadius > 0 ? r.R.Height / 2 : 0; Theme.Fill(g, Theme.Card, r.R, rad); if (s) Theme.Fill(g, Theme.Hover, r.R, rad); Theme.Stroke(g, s ? Color.FromArgb(150, Theme.Accent) : Theme.CardLine, r.R, rad); bool end = r.Glyph == "right"; Rectangle ir = new Rectangle(end ? r.R.Right - 27 : r.R.X + 12, r.R.Y + (r.R.Height - 16) / 2, 16, 16);
                if (r.Glyph != null) Ico.DrawGlyph(g, r.Glyph, ir, 12, Theme.Sub); else g.DrawImage(Ico.Get(r.Icon, 16), ir); Theme.Draw(g, r.Text, Theme.Font, end ? new Rectangle(r.R.X + 14, r.R.Y, r.R.Width - 38, r.R.Height) : new Rectangle(ir.Right + 5, r.R.Y, r.R.Right - ir.Right - 8, r.R.Height), Theme.Text, Theme.Left); return true;
            }
            bool big = r.R.Height > 50; if (big && !r.Tile) { Theme.Fill(g, Theme.Card, r.R, Theme.Radius(8)); Theme.Stroke(g, Theme.CardLine, r.R, Theme.Radius(8)); }
            if (s) { Theme.Fill(g, Settings.DarkMode ? Theme.Card : Color.FromArgb(150, Color.White), r.R, Theme.Radius(8)); if (!r.Tile) Theme.Fill(g, Theme.Hover, r.R, Theme.Radius(8)); Theme.Stroke(g, Theme.CardLine, r.R, Theme.Radius(8)); }
            if (r.Tile)
            {
                g.DrawImage(IconLoader.Request(r.Path, false, px, false, this, delegate { Invalidate(); }), new Rectangle(r.R.X + (r.R.Width - px) / 2, r.R.Y + 12, px, px)); Theme.Draw(g, r.Text, Theme.Small, new Rectangle(r.R.X + 4, r.R.Y + 50, r.R.Width - 8, r.R.Height - 51), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix); return true;
            }
            px = r.Sub != null ? 32 : 24; Rectangle at = new Rectangle(r.R.X + 10 + r.Indent, r.R.Y + (r.R.Height - px) / 2, px, px); Image i = r.Icon != null ? Ico.Get(r.Icon, px) : IconLoader.Request(r.Path, false, px, false, this, delegate { Invalidate(); }); g.DrawImage(i, at); Rectangle t = new Rectangle(at.Right + 12, r.R.Y, r.R.Right - at.Right - (r.Glyph != null ? 40 : 18), r.R.Height);
            if (r.Glyph != null) Ico.DrawGlyph(g, r.Glyph, new Rectangle(r.R.Right - 34, r.R.Y, 24, r.R.Height), 12, Theme.Sub); if (r.Sub == null) { Theme.Draw(g, r.Text, Theme.Font, t, Theme.Text, Theme.Left); return true; }
            int mid = r.R.Y + r.R.Height / 2; Theme.Draw(g, r.Text, big ? Theme.Bold : Theme.Font, new Rectangle(t.X, mid - 19, t.Width, 20), Theme.Text, Theme.Left); Theme.Draw(g, r.Sub, Theme.Small, new Rectangle(t.X, mid, t.Width, 18), Theme.Sub, Theme.Left); return true;
        }
        void PaintRow(Graphics g, Row r, bool s)
        {
            if (r.Label) { Theme.Draw(g, r.Text, r.Bold ? Theme.Bold : Theme.Font, r.R, r.Bold ? Theme.Text : Theme.Sub, Theme.Left); return; } if (Modern && !r.Line && PaintNew(g, r, s)) return;
            if (r.Tile)
            {
                if (s) Theme.Fill(g, Theme.Hover, r.R, Theme.Radius(8)); Image ti = IconLoader.Request(r.Path, false, 32, false, this, delegate { Invalidate(); }); g.DrawImage(ti, new Rectangle(r.R.X + (r.R.Width - 32) / 2, r.R.Y + 10, 32, 32));
                Theme.Draw(g, r.Text, Theme.Small, new Rectangle(r.R.X + 3, r.R.Y + 47, r.R.Width - 6, r.R.Height - 48), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix); return;
            }
            if (r.Line) { using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, r.R.X, r.R.Y, r.R.Right, r.R.Y); return; } if (s) Theme.Fill(g, r.Left ? Theme.Hover : Theme.Select, r.R, Theme.Radius(6)); int px = r.R.Height >= 40 ? 32 : r.R.Height >= 30 && !r.Left ? 24 : 16, x = r.R.X + 8 + r.Indent; Font f = r.Bold ? Theme.Bold : Theme.Font;
            if (r.Glyph != null) { bool end = r.Glyph == "right"; Ico.DrawGlyph(g, r.Glyph, end ? new Rectangle(r.R.Right - 28, r.R.Y, 20, r.R.Height) : new Rectangle(x, r.R.Y, 16, r.R.Height), 16, r.Glyph == "power" ? Theme.Danger : r.Footer && r.Left ? Theme.Accent : Theme.Text); if (end) { Theme.Draw(g, r.Text, f, new Rectangle(x, r.R.Y, r.R.Width - 40, r.R.Height), Theme.Text, Theme.Left); return; } }
            else { Image i = r.Icon != null ? Ico.Get(r.Icon, px) : IconLoader.Request(r.Path, false, px, false, this, delegate { Invalidate(); }); g.DrawImage(i, new Rectangle(x, r.R.Y + (r.R.Height - px) / 2, px, px)); }
            Theme.Draw(g, r.Text, f, new Rectangle(x + px + 6, r.R.Y, r.R.Right - x - px - 8, r.R.Height), Theme.Text, Theme.Left);
        }

        // ---- input ----
        int At(Point p) { for (int i = 0; i < rows.Count; i++) { Row r = rows[i]; if (!r.Line && !r.Label && r.R.Contains(p) && (!r.Left || r.Footer || listArea.Contains(p))) return i; } return -1; }
        Point last; protected override void OnMouseMove(MouseEventArgs e) { if (e.Location == last) return; last = e.Location; int h = At(e.Location); if (h != sel) { sel = h; tip.SetToolTip(this, h >= 0 && rows[h].Round ? rows[h].Text : null); Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { int i = At(e.Location); if (i >= 0) { if (e.Button == MouseButtons.Right) RowMenu(rows[i], PointToScreen(e.Location)); else if (e.Button == MouseButtons.Left) Go(rows[i]); } base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll = Util.Clamp(scroll - Math.Sign(e.Delta) * 81, 0, Math.Max(0, contentH - listArea.Height)); Build(); sel = At(PointToClient(Cursor.Position)); Invalidate(); }
        int FirstLeft() { return rows.FindIndex(delegate(Row r) { return r.Left && !r.Line && !r.Label; }); }
        void Go(Row r)
        {
            if (r.Go != null) { r.Go(); return; } if (r.Node != null && r.Node.IsDir) { r.Node.Open = !r.Node.Open; Build(); Invalidate(); return; }
            if (r.Place != null) { if (r.Place.Target.StartsWith("menu:")) { FilesMenu(r); return; } Hide(); Places.Open(r.Place, null); return; } Hide(); if (!recent.Exists(delegate(string[] d) { return d[0] == r.Path; })) ProgramIndex.Used(r.Path); Shell.Open(null, r.Path);
        }
        void FilesMenu(Row r)
        {
            bool recent = r.Place.Id == "Recent"; ContextMenuStrip m = Ui.Menu(); string dir = recent ? Places.Recent : Places.Favorites; List<FileInfo> l = new List<FileInfo>(); if (Directory.Exists(dir)) l.AddRange(new DirectoryInfo(dir).GetFiles(recent ? "*.lnk" : "*.url")); if (recent) l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
            for (int i = 0; i < l.Count && i < 15; i++) { string f = l[i].FullName; string n = Path.GetFileNameWithoutExtension(f); string ic = recent ? Ico.ForExtension(Path.GetExtension(n)) ?? "file" : "internet"; Ui.Item(m.Items, n.Replace("&", "&&"), ic, delegate { Hide(); Shell.Open(null, f); }); }
            if (l.Count == 0) Ui.Item(m.Items, "(Empty)", null, null).Enabled = false; Ui.Sep(m.Items); if (recent) Ui.Item(m.Items, "Clear list", "delete", delegate { foreach (FileInfo f in l) try { f.Delete(); } catch (IOException) { } }); Ui.Item(m.Items, "Open folder", "folder", delegate { Hide(); Shell.Explore(dir); }); Pop(m, PointToScreen(new Point(r.R.Right, r.R.Y)));
        }
        void Pop(ContextMenuStrip m, Point at) { menuOpen = true; m.Closed += delegate { menuOpen = false; BeginInvoke(new MethodInvoker(delegate { if (Visible && Form.ActiveForm != this) Hide(); })); }; m.Show(at); }
        void RowMenu(Row r, Point at)
        {
            if (r.Path == null || r.Go != null) return; ContextMenuStrip m = Ui.Menu(); string p = r.Path; Ui.Item(m.Items, r.Node != null && r.Node.IsDir ? "Expand" : "Open", "open", delegate { Go(r); }).Font = Theme.Bold;
            if (r.Node == null || !r.Node.IsDir)
            {
                List<string> pins = Settings.List(Settings.PinnedPrograms); bool on = pins.Contains(p); Ui.Item(m.Items, "Run as...", "user", delegate { Hide(); Shell.Start(null, p, "", null, "runas"); }); Ui.Sep(m.Items);
                Ui.Item(m.Items, on ? "Unpin from Start menu" : "Pin to Start menu", "pin", delegate { if (on) pins.Remove(p); else pins.Add(p); Settings.PinnedPrograms = Settings.Join(pins); Settings.Save(); Build(); Invalidate(); });
                Ui.Item(m.Items, "Add to Quick Launch", "add", delegate { Directory.CreateDirectory(Places.QuickLaunch); try { File.Copy(p, Path.Combine(Places.QuickLaunch, Path.GetFileName(p)), true); } catch (IOException e) { Log.Error("Quick launch", e); } }); if (page == Page.Home && !on) Ui.Item(m.Items, "Remove from this list", "close", delegate { ProgramIndex.Forget(p); Build(); Invalidate(); });
            }
            if (recent.Exists(delegate(string[] d) { return d[0] == p; })) { m.Items.Clear(); Ui.Item(m.Items, "Open", "open", delegate { Go(r); }).Font = Theme.Bold; Ui.Item(m.Items, "Remove from this list", "close", delegate { try { File.Delete(p); } catch (IOException e) { Log.Error("Recent documents", e); } catch (UnauthorizedAccessException e) { Log.Error("Recent documents", e); } Recent(); Build(); Invalidate(); }); Ui.Item(m.Items, "Don't show recent files here", null, delegate { Settings.StartRecent = false; Settings.Save(); Recent(); Build(); Invalidate(); }); Pop(m, at); return; }
            Ui.Sep(m.Items); Ui.Item(m.Items, "Open file location", "folder", delegate { Hide(); Shell.Explore(Shell.SafeDir(p)); }); Ui.Item(m.Items, "All Windows options...", "more", delegate { menuOpen = true; try { NativeMenu.Show(this, new string[] { p }, at); } finally { menuOpen = false; } }); Ui.Item(m.Items, "Properties", "props", delegate { Hide(); Shell.Start(null, p, null, null, "properties"); }); Pop(m, at);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { if (box.Text.Length > 0) box.Text = ""; else if (page != Page.Home) ShowPage("home"); else Hide(); return true; } if (k == Keys.Enter) { if (sel >= 0 && sel < rows.Count) Go(rows[sel]); return true; } if (Modern && page == Page.Home && box.Text.Length == 0 && (k == Keys.Down || k == Keys.Up || k == Keys.Left || k == Keys.Right)) { Near(k); return true; } if (k == Keys.Down || k == Keys.Up) { Step(k == Keys.Down ? 1 : -1); return true; }
            if ((k == Keys.Left || k == Keys.Right) && box.Text.Length == 0) { bool left = k == Keys.Left; if (sel >= 0 && rows[sel].Node != null && rows[sel].Node.IsDir && rows[sel].Node.Open == left) { rows[sel].Node.Open = !left; Build(); } else sel = rows.FindIndex(delegate(Row r) { return !r.Line && !r.Label && r.Left == left; }); Invalidate(); return true; }
            if (k == (Keys.Alt | Keys.F4)) { Hide(); return true; } return base.ProcessCmdKey(ref m, k);
        }
        /// <summary>Arrow keys on the grid: the closest item in that direction.</summary>
        void Near(Keys k)
        {
            if (sel < 0) { sel = rows.FindIndex(delegate(Row r) { return r.Tile; }); if (sel < 0) sel = FirstLeft(); Invalidate(); return; }
            Point c = Mid(rows[sel].R); int best = -1, score = int.MaxValue; for (int i = 0; i < rows.Count; i++) { Row r = rows[i]; if (i == sel || r.Line || r.Label) continue; Point m = Mid(r.R); int dx = m.X - c.X, dy = m.Y - c.Y, a = k == Keys.Right ? dx : k == Keys.Left ? -dx : k == Keys.Down ? dy : -dy, b = Math.Abs(k == Keys.Left || k == Keys.Right ? dy : dx); if (a > 4 && a + b * 3 < score) { score = a + b * 3; best = i; } } if (best < 0) return; sel = best; Show(rows[best]);
        }
        static Point Mid(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }
        void Show(Row r) { if (r.Left && !r.Footer) { int dy = r.R.Bottom > listArea.Bottom ? r.R.Bottom - listArea.Bottom : r.R.Top < listArea.Top ? r.R.Top - listArea.Top : 0; if (dy != 0) { scroll = Util.Clamp(scroll + dy, 0, Math.Max(0, contentH - listArea.Height)); Build(); } } Invalidate(); }
        void Step(int d)
        {
            if (rows.Count == 0) return; bool col = sel < 0 || rows[sel].Left; int i = sel < 0 ? (d > 0 ? -1 : rows.Count) : sel; for (int n = 0; n < rows.Count; n++) { i = (i + d + rows.Count) % rows.Count; if (!rows[i].Line && !rows[i].Label && rows[i].Left == col) break; } sel = i; Row r = rows[i];
            if (r.Left && !r.Footer) { int dy = r.R.Bottom > listArea.Bottom ? r.R.Bottom - listArea.Bottom : r.R.Top < listArea.Top ? r.R.Top - listArea.Top : 0; if (dy != 0) { scroll += dy; Build(); } } Invalidate();
        }
    }
}
