using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>What lies on the desktop, from the bottom up: fences, web pages, sticky notes.</summary>
    internal static class Layers
    {
        static int Rank(Control c) { return c is Fence ? 0 : c is WebItem ? 1 : c is StickyNote ? 2 : 3; }
        public static void Raise(Control c)
        {
            Control host = c.Parent; if (host == null) return; c.BringToFront(); int me = Rank(c); List<Control> up = new List<Control>(); foreach (Control x in host.Controls) if (x != c && Rank(x) > me) up.Add(x); up.Reverse();
            up.Sort(delegate(Control a, Control b) { int k = Rank(a).CompareTo(Rank(b)); return k != 0 ? k : host.Controls.GetChildIndex(b).CompareTo(host.Controls.GetChildIndex(a)); }); foreach (Control x in up) x.BringToFront();
        }
    }

    internal class FenceData
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12), Title = "New fence", Paper = "", Rule = "", Folder = ""; public Rectangle R = new Rectangle(0, 0, 320, 240); public bool Rolled, Locked, Small; public int Tint = 45, Sort = -1; public readonly List<string> Items = new List<string>();
        static string Clean(string s) { return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
        public string Line() { return string.Join("\t", new string[] { "F", Id, Clean(Title), "" + R.X, "" + R.Y, "" + R.Width, "" + R.Height, "" + Rolled, "" + Locked, "" + Small, Paper, "" + Tint, "" + Sort, Rule, Folder }); }
        public static FenceData Parse(string[] f)
        {
            if (f.Length != 15) return null; FenceData d = new FenceData(); d.Id = f[1]; d.Title = f[2]; try { d.R = new Rectangle(int.Parse(f[3]), int.Parse(f[4]), Math.Max(Fence.Least.Width, int.Parse(f[5])), Math.Max(Fence.Least.Height, int.Parse(f[6]))); d.Rolled = bool.Parse(f[7]); d.Locked = bool.Parse(f[8]); d.Small = bool.Parse(f[9]); d.Tint = Util.Clamp(int.Parse(f[11]), 5, 100); d.Sort = Util.Clamp(int.Parse(f[12]), -1, 3); } catch (FormatException) { return null; } catch (OverflowException) { return null; }
            d.Paper = Theme.CleanHex(f[10]) ?? ""; d.Rule = f[13]; d.Folder = f[14]; return d;
        }
        public Color Color { get { return Theme.Parse(Paper, Theme.Back); } }
        public int IndexOf(string path) { return Items.FindIndex(delegate(string s) { return Util.Same(s, path); }); }
    }

    /// <summary>The fences on the desktop and which icons belong in them, kept in fences.txt. The files themselves never move.</summary>
    internal class Fences
    {
        public delegate void MenuOf(ItemView v, ViewItem i, Point at);
        public static readonly string[] Rules = { "Nothing", "Programs and shortcuts", "Folders", "Pictures", "Documents and other files", "Everything" }, RuleIds = { "", "programs", "folders", "pictures", "documents", "all" };
        readonly Control host; public readonly Notes.PaperOf Paper; readonly MethodInvoker reload; public readonly ItemEvent Open; public readonly MenuOf ItemMenu; public readonly RenameEvent Rename; readonly List<Fence> all = new List<Fence>(); readonly List<string> loose = new List<string>(); readonly Dictionary<string, DateTime> coming = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly System.Windows.Forms.Timer save = new System.Windows.Forms.Timer(), peek = new System.Windows.Forms.Timer(); bool unread; public bool Away;
        static string File_ { get { return Path.Combine(Settings.Dir, "fences.txt"); } }
        public Fences(Control h, Notes.PaperOf p, MethodInvoker r, ItemEvent open, MenuOf menu, RenameEvent rename) { host = h; Paper = p; reload = r; Open = open; ItemMenu = menu; Rename = rename; save.Interval = 700; save.Tick += delegate { Flush(); }; peek.Interval = 200; peek.Tick += delegate { Peek(); }; }
        public int Count { get { return all.Count; } }
        public List<Fence> All { get { return all; } }
        bool Shown { get { return Settings.ShowFences && !Away; } }

        public void Load()
        {
            string t = Util.ReadShared(File_); if (t == null) { unread = File.Exists(File_); return; } FenceData d = null;
            foreach (string l in t.Split('\n')) { string[] f = l.TrimEnd('\r').Split('\t'); if (f[0] == "F") { d = FenceData.Parse(f); if (d != null) Put(d); } else if (f[0] == "I" && f.Length == 2 && d != null) d.Items.Add(f[1]); else if (f[0] == "L" && f.Length == 2) loose.Add(f[1]); }
        }
        public void Shift(Size by) { foreach (Fence f in all) f.Data.R.Location += by; Changed(); Flush(); }
        public void Dirty() { save.Stop(); save.Start(); }
        public void Flush()
        {
            save.Stop(); if (unread) { Log.Write("fences.txt couldn't be read, so it isn't overwritten"); return; } if (all.Count == 0 && !File.Exists(File_)) return; StringBuilder s = new StringBuilder(); foreach (Fence f in all) { s.Append(f.Data.Line()).Append("\r\n"); foreach (string p in f.Data.Items) s.Append("I\t").Append(p).Append("\r\n"); } foreach (string p in loose) s.Append("L\t").Append(p).Append("\r\n"); string tmp = File_ + ".tmp";
            try { File.WriteAllText(tmp, s.ToString(), Encoding.UTF8); if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_); } catch (IOException e) { Log.Error("Saving fences", e); } catch (UnauthorizedAccessException e) { Log.Error("Saving fences", e); }
        }
        Fence Put(FenceData d) { Fence f = new Fence(this, d); f.Visible = Shown; all.Add(f); host.Controls.Add(f); Layers.Raise(f); f.Keep(); if (d.Rolled) peek.Start(); return f; }
        public Fence Add(FenceData d, List<ViewItem> with, bool name)
        {
            if (!Settings.ShowFences) { Settings.ShowFences = true; Settings.Save(); } Fence f = Put(d); f.Data.R = f.Bounds; if (with != null) Assign(f, with, 0); reload(); Dirty(); if (name) f.EditTitle(); return f;
        }
        public void Remove(Fence f) { all.Remove(f); host.Controls.Remove(f); f.Dispose(); Dirty(); reload(); }
        public void RemoveAll() { foreach (Fence f in all.ToArray()) { all.Remove(f); host.Controls.Remove(f); f.Dispose(); } loose.Clear(); Dirty(); reload(); }
        public void Changed() { foreach (Fence f in all) { f.Visible = Shown; f.Keep(); f.Look(); } }
        public void Stale() { foreach (Fence f in all) f.Stale(); }
        public void Reload() { reload(); }
        public void Rolled() { if (all.Exists(delegate(Fence f) { return f.Data.Rolled; })) peek.Start(); }

        // ---- which icon goes where ----
        void Assign(Fence f, List<ViewItem> l, int at)
        {
            foreach (ViewItem i in l) { int old = f.Data.IndexOf(i.Path); if (old >= 0 && old < at) at--; foreach (Fence x in all) x.Data.Items.RemoveAll(delegate(string s) { return Util.Same(s, i.Path); }); loose.RemoveAll(delegate(string s) { return Util.Same(s, i.Path); }); }
            at = Util.Clamp(at, 0, f.Data.Items.Count); foreach (ViewItem i in l) f.Data.Items.Insert(at++, i.Path); Dirty();
        }
        /// <summary>Icons dropped on a fence, from the desktop or another fence.</summary>
        public void Take(Fence f, List<ViewItem> l, Point at) { int n = f.View.IndexAt(at); string before = n < f.View.Items.Count ? f.View.Items[n].Path : null; int k = before == null ? f.Data.Items.Count : f.Data.IndexOf(before); if (l.Exists(delegate(ViewItem i) { return i.Path == before; })) k = f.Data.IndexOf(before); if (f.View.Items.Contains(l[0])) f.Data.Sort = -1; Assign(f, l, k < 0 ? f.Data.Items.Count : k); reload(); }
        /// <summary>Icons dragged back onto the desktop. A rule doesn't fetch these again.</summary>
        public void Release(List<ViewItem> l) { foreach (ViewItem i in l) { string p = i.Path; foreach (Fence x in all) x.Data.Items.RemoveAll(delegate(string s) { return Util.Same(s, p); }); if (!loose.Exists(delegate(string s) { return Util.Same(s, p); })) loose.Add(p); } Dirty(); }
        /// <summary>Files from another folder were dropped on a fence. They get their place before they arrive.</summary>
        public void Expect(Fence f, string[] files) { foreach (string s in files) { string p = Path.Combine(Places.DesktopDir, Path.GetFileName(s)); if (File.Exists(p) || Directory.Exists(p)) continue; if (f.Data.IndexOf(p) < 0) f.Data.Items.Add(p); coming[p] = DateTime.UtcNow; } }
        public void Renamed(string from, string to) { foreach (Fence f in all) { int i = f.Data.IndexOf(from); if (i >= 0) { f.Data.Items[i] = to; Dirty(); } } int k = loose.FindIndex(delegate(string s) { return Util.Same(s, from); }); if (k >= 0) { loose[k] = to; Dirty(); } }
        static string KindOf(ViewItem i) { if (i.Tag != null) return "system"; if (i.IsDir) return "folders"; string e = Path.GetExtension(i.Path).ToLowerInvariant(); return e == ".lnk" || e == ".url" || e == ".exe" || e == ".pif" ? "programs" : Ico.ForExtension(e) == "image" ? "pictures" : "documents"; }
        /// <summary>Moves the icons that belong in a fence from the desktop's list into that fence.</summary>
        public void Share(List<ViewItem> l)
        {
            foreach (Fence f in all) f.Visible = Shown; if (!Settings.ShowFences) return; Dictionary<string, Fence> home = new Dictionary<string, Fence>(StringComparer.OrdinalIgnoreCase); Dictionary<string, Fence> rule = new Dictionary<string, Fence>(); Dictionary<Fence, List<ViewItem>> got = new Dictionary<Fence, List<ViewItem>>();
            foreach (Fence f in all) { if (f.Data.Folder.Length > 0) { f.Fill(); continue; } got[f] = new List<ViewItem>(); foreach (string p in f.Data.Items) home[p] = f; if (f.Data.Rule.Length > 0 && !rule.ContainsKey(f.Data.Rule)) rule[f.Data.Rule] = f; } if (got.Count == 0) return;
            foreach (ViewItem i in l.ToArray())
            {
                Fence f; string p = i.Path; if (!home.TryGetValue(p, out f)) { string k = KindOf(i); if (k == "system" || rule.Count == 0 || loose.Exists(delegate(string s) { return Util.Same(s, p); }) || !rule.TryGetValue(k, out f) && !rule.TryGetValue("all", out f)) continue; f.Data.Items.Add(p); Dirty(); } got[f].Add(i); l.Remove(i);
            }
            foreach (KeyValuePair<Fence, List<ViewItem>> g in got)
            {
                FenceData d = g.Key.Data; Dictionary<string, int> at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); for (int n = 0; n < d.Items.Count; n++) at[d.Items[n]] = n; if (d.Sort >= 0) SortItems(g.Value, d.Sort); else g.Value.Sort(delegate(ViewItem a, ViewItem b) { return at[a.Path].CompareTo(at[b.Path]); }); g.Key.View.SetItems(g.Value, true);
                if (l.Count + g.Value.Count > 0 && Settings.ShowDesktopIcons) { int had = d.Items.Count; d.Items.RemoveAll(delegate(string p) { DateTime t; return !p.StartsWith("::") && p.IndexOf('\\') == 2 && p.StartsWith(Places.DesktopDir, StringComparison.OrdinalIgnoreCase) && !File.Exists(p) && !Directory.Exists(p) && !(coming.TryGetValue(p, out t) && (DateTime.UtcNow - t).TotalMinutes < 30); }); if (d.Items.Count != had) Dirty(); }
            }
        }
        public static void SortItems(List<ViewItem> l, int by) { List<ViewItem> sys = l.FindAll(delegate(ViewItem i) { return i.Tag != null; }), rest = l.FindAll(delegate(ViewItem i) { return i.Tag == null; }); FileItems.Sort(rest, by, false); l.Clear(); l.AddRange(sys); l.AddRange(rest); }
        /// <summary>Where fences cover the desktop, so that loose icons are put beside them.</summary>
        public bool Covers(Rectangle cell) { if (Settings.ShowFences) foreach (Fence f in all) { Rectangle r = Rectangle.Intersect(f.Bounds, cell); if (r.Width > 12 && r.Height > 12) return true; } return false; }
        public void Selected(ItemView v, ItemView desktop) { if (v != desktop) desktop.SelectNone(); foreach (Fence f in all) if (f.View != v) f.View.SelectNone(); }

        /// <summary>One fence for each kind of loose icon, down the right side of the screen.</summary>
        public void Organise(List<ViewItem> icons, Rectangle area)
        {
            string[] names = { "Programs", "Folders", "Pictures", "Documents" }, kinds = { "programs", "folders", "pictures", "documents" }; int x = area.Right, y = area.Y; Size c = new Size(Math.Max(Settings.DesktopIconSize + 36, 88), Settings.DesktopIconSize + Theme.Font.Height * 2 + 18); int w = c.Width * 3 + 34; x -= w;
            foreach (Fence f in all) if (f.Bounds.Right > x && f.Bounds.IntersectsWith(new Rectangle(x, area.Y, w, area.Height))) x = Math.Max(area.X, f.Bounds.X - w - 10);
            for (int k = 0; k < kinds.Length; k++)
            {
                string kind = kinds[k]; List<ViewItem> l = icons.FindAll(delegate(ViewItem i) { return KindOf(i) == kind; }); if (l.Count == 0) continue; Fence have = all.Find(delegate(Fence f) { return f.Data.Rule == kind; }); FileItems.Sort(l, 0, false); if (have != null) { Assign(have, l, have.Data.Items.Count); continue; }
                int rows = Util.Clamp((l.Count + 2) / 3, 1, 3), h = Fence.Bar + rows * c.Height + 22; if (y > area.Y && y + h > area.Bottom) { y = area.Y; x = Math.Max(area.X, x - w - 10); } FenceData d = new FenceData(); d.Title = names[k]; d.Rule = kind; d.R = new Rectangle(x, y, w, Math.Min(h, area.Height)); Assign(Put(d), l, 0); y += h + 10;
            }
            if (!Settings.ShowFences) { Settings.ShowFences = true; Settings.Save(); } reload(); Dirty();
        }

        // ---- rolled up fences open while the mouse is on them ----
        void Peek()
        {
            bool any = false; Point p = Cursor.Position; IntPtr on = Native.WindowFromPoint(p); foreach (Fence f in all) if (f.Data.Rolled) { any = true; if (!f.Visible) continue; bool over = f.RectangleToScreen(f.ClientRectangle).Contains(p) && (on == f.Handle || on == f.View.Handle); f.Hover(over && (Settings.FencePeek || (Control.MouseButtons != MouseButtons.None && !f.Moving))); } if (!any) peek.Stop();
        }
        /// <summary>Lines an edge up with the screen or another fence when it comes close.</summary>
        public int Snap(Fence me, int v, bool across, bool far)
        {
            Rectangle a = Screen.FromControl(me).WorkingArea; a = host.RectangleToClient(a); int best = v, d = 11; List<int> to = new List<int>(); if (across) { to.Add(a.X + 8); to.Add(a.Right - 8); } else { to.Add(a.Y + 8); to.Add(a.Bottom - 8); }
            foreach (Fence f in all) if (f != me) { Rectangle r = f.Bounds; int lo = across ? r.X : r.Y, hi = across ? r.Right : r.Bottom; to.Add(lo); to.Add(hi); to.Add(far ? lo - 10 : hi + 10); } foreach (int t in to) if (Math.Abs(t - v) < d) { d = Math.Abs(t - v); best = t; } return best;
        }
    }

    internal class FenceView : ItemView
    {
        readonly Fence fence; public FenceView(Fence f) { fence = f; }
        protected override Color TextColor { get { return fence.Ink; } }
        protected override void PaintBack(Graphics g, Rectangle clip) { Rectangle from = clip; from.Offset(Left, Top); g.DrawImage(fence.Back(), clip, from, GraphicsUnit.Pixel); }
    }

    /// <summary>A titled area on the desktop that holds icons, or shows what is in a folder.</summary>
    internal class Fence : Control
    {
        public const int Bar = 34; const int Pad = 5; public static readonly Size Least = new Size(150, 110); static readonly string[] glyphs = { "more", "uparrow" };
        readonly Fences fences; public readonly FenceData Data; public readonly FenceView View; Bitmap back; Rectangle backAt; string backLook; bool over, moved, open; int hot = -1, grip, seen; Point from; Rectangle start; TextBox edit; FenceStyle style; FileSystemWatcher watch; readonly System.Windows.Forms.Timer away = new System.Windows.Forms.Timer(), later = new System.Windows.Forms.Timer();
        public Fence(Fences f, FenceData d)
        {
            fences = f; Data = d; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); AllowDrop = true; View = new FenceView(this); View.Family = d.Folder.Length == 0; Controls.Add(View); Bounds = d.R;
            View.Activated += delegate(ViewItem i) { fences.Open(i); }; View.MenuWanted += delegate(ViewItem i, Point at) { if (i == null) Menu(at); else fences.ItemMenu(View, i, at); }; View.Renamed += delegate(ViewItem i, string n) { fences.Rename(i, n); if (Portal) Fill(); }; View.GetDropDir = delegate(ViewItem i) { return i == null ? Dir : i.Path == Places.RecycleBin || i.IsDir && !i.Path.StartsWith("::") ? i.Path : null; };
            View.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.F5) fences.Reload(); else FileItems.Key(View, e, Dir); }; View.Take = delegate(ItemView who, List<ViewItem> l, Point at) { fences.Take(this, l, at); }; View.Dropping += delegate(string[] l) { if (!Portal) fences.Expect(this, l); }; View.MouseDown += delegate { Top_(); }; View.MouseMove += delegate { Over(true); }; View.MouseLeave += delegate { Over(Inside); };
            away.Interval = 400; away.Tick += delegate { IntPtr on = Native.WindowFromPoint(Cursor.Position); if (on == Handle || on == View.Handle) return; away.Stop(); hot = -1; Over(false); }; later.Interval = 300; later.Tick += delegate { later.Stop(); Fill(); }; Look();
        }
        protected override void Dispose(bool d) { if (d) { later.Dispose(); away.Dispose(); if (watch != null) watch.Dispose(); if (back != null) back.Dispose(); back = null; if (style != null) style.Close(); } base.Dispose(d); }
        public bool Portal { get { return Data.Folder.Length > 0; } }
        string Dir { get { return Portal ? Data.Folder : Places.DesktopDir; } }
        public bool Moving { get { return grip != 0; } }
        public Color Ink { get { return Data.Paper.Length == 0 ? Theme.Text : Theme.On(Data.Color); } }
        bool Inside { get { return ClientRectangle.Contains(PointToClient(Cursor.Position)); } }
        bool Closed { get { return Data.Rolled && !open; } }
        void Over(bool v) { if (over != v) { over = v; Invalidate(); } if (v) away.Start(); }
        void Top_() { Layers.Raise(this); fences.Selected(View, (ItemView)Parent); }

        // ---- contents ----
        /// <summary>Reads the folder this fence shows.</summary>
        public void Fill()
        {
            if (!Portal) return; List<ViewItem> l = new List<ViewItem>(); try { l = FileItems.List(Data.Folder); View.EmptyText = "This folder is empty"; if (watch == null) { watch = new FileSystemWatcher(Data.Folder); watch.SynchronizingObject = Parent; FileSystemEventHandler h = delegate { if (!IsDisposed) { later.Stop(); later.Start(); } }; watch.Created += h; watch.Deleted += h; watch.Changed += h; watch.Renamed += delegate { h(null, null); }; watch.Error += delegate { if (watch != null) watch.Dispose(); watch = null; }; watch.EnableRaisingEvents = true; } }
            catch (IOException) { View.EmptyText = "This folder isn't available"; } catch (UnauthorizedAccessException) { View.EmptyText = "Windows doesn't allow access to this folder"; } catch (ArgumentException) { View.EmptyText = "This folder isn't available"; } FileItems.Sort(l, Math.Max(0, Data.Sort), false); View.SetItems(l, true);
        }
        public void Look()
        {
            View.Mode = Data.Small ? ViewMode.List : ViewMode.Icons; View.IconSize = Settings.DesktopIconSize; View.SingleClick = Settings.SingleClick; View.Thumbs = Settings.ShowThumbnails; if (!Portal) View.EmptyText = "Drag icons here"; View.OnTheme(); if (edit != null) Dress(); Stale();
        }
        /// <summary>After the look changed.</summary>
        public void Restyle() { Keep(); Look(); fences.Dirty(); fences.Reload(); }
        public void Stale() { backLook = null; Invalidate(true); }
        Rectangle Now(Rectangle r) { if (Closed) r.Height = Bar; return r; }
        /// <summary>Keeps the fence within reach, for example after a change to a smaller screen.</summary>
        public void Keep() { if (Parent == null) return; Rectangle a = Parent.RectangleToClient(Screen.FromPoint(Parent.PointToScreen(new Point(Data.R.X + Data.R.Width / 2, Data.R.Y))).WorkingArea), r = Data.R; r.Width = Math.Min(r.Width, a.Width); r.Height = Math.Min(r.Height, a.Height); r.X = Util.Clamp(r.X, a.X - r.Width + 80, a.Right - 80); r.Y = Util.Clamp(r.Y, a.Y, a.Bottom - Bar); Bounds = Now(r); }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (View == null) return; View.Visible = !Closed; if (!Closed) View.SetBounds(Pad, Bar, Math.Max(1, Width - Pad * 2), Math.Max(1, Height - Bar - Pad)); }
        protected override void OnMove(EventArgs e) { base.OnMove(e); Invalidate(true); }

        // ---- rolling up ----
        void Roll() { Data.Rolled = !Data.Rolled; open = false; Keep(); PerformLayout(); fences.Dirty(); if (Data.Rolled) { seen = -6; fences.Rolled(); } }
        /// <summary>Called a few times a second for a rolled up fence.</summary>
        public void Hover(bool on)
        {
            if (Moving || edit != null || View.Editing) return; if (on == open) { seen = Math.Min(seen, 0); return; } if (++seen < (on ? 2 : 3)) return; seen = 0; open = on; if (on) Layers.Raise(this); Keep(); PerformLayout();
        }

        // ---- painting ----
        /// <summary>The wallpaper under the fence with its glass on top. The icons are painted over it.</summary>
        public Bitmap Back()
        {
            string look = Data.Paper + Data.Tint + Settings.Glass + Settings.CornerRadius + Theme.Back.ToArgb(); if (back != null && backAt == Bounds && look == backLook) return back;
            if (back != null) back.Dispose(); backAt = Bounds; backLook = look; back = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb); Color c = Data.Color; int a = Data.Tint * 255 / 100;
            using (Graphics b = Graphics.FromImage(back))
            {
                Bitmap paper = fences.Paper(); if (paper != null) b.DrawImage(paper, ClientRectangle, Bounds, GraphicsUnit.Pixel); else b.Clear(SystemColors.Desktop); b.SmoothingMode = SmoothingMode.AntiAlias; RectangleF s = new RectangleF(.5f, .5f, Width - 1, Height - 1);
                using (Bitmap glass = Settings.Glass && Data.Tint < 100 ? Glass.Under(Parent.RectangleToScreen(Bounds), c, a) : null) using (Brush f = glass == null ? (Brush)new SolidBrush(Color.FromArgb(Settings.Glass ? 255 : a, c)) : new TextureBrush(glass)) using (GraphicsPath p = Theme.Round(s, Settings.CornerRadius))
                {
                    b.FillPath(f, p); if (!Closed) { GraphicsState st = b.Save(); b.SetClip(p); using (SolidBrush h = new SolidBrush(Color.FromArgb(22, Theme.On(c)))) b.FillRectangle(h, 0, 0, Width, Bar - 4); b.Restore(st); } using (Pen line = new Pen(Color.FromArgb(70, Color.White))) b.DrawPath(line, p);
                }
            }
            return back;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.DrawImage(Back(), e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel); int h = Closed ? Bar : Bar - 4, right = over ? Btn(glyphs.Length - 1).X - 4 : Width - 12; if (edit == null) Theme.Draw(g, Data.Title, Theme.Bold, new Rectangle(12, 0, Math.Max(1, right - 12), h), Ink, Theme.Left);
            if (over) for (int i = 0; i < glyphs.Length; i++) { Rectangle r = Btn(i); if (hot == i) Theme.Fill(g, Color.FromArgb(45, Ink), r, Theme.Radius(6)); Ico.DrawGlyph(g, i == 1 && Data.Rolled ? "down" : glyphs[i], r, 14, Ink); }
            if (over && !Data.Locked && !Closed) using (Pen p = new Pen(Color.FromArgb(120, Ink))) for (int i = 4; i <= 10; i += 3) g.DrawLine(p, Width - 3 - i, Height - 4, Width - 4, Height - 3 - i);
        }
        Rectangle Btn(int i) { return new Rectangle(Width - Pad - 30 * (i + 1), 2, 28, Bar - 8); }

        // ---- the title ----
        void Dress() { edit.BackColor = Theme.Surface; edit.ForeColor = Theme.Text; edit.Font = Theme.Bold; edit.SetBounds(9, 6, Math.Max(40, Width - 80), 20); }
        public void EditTitle()
        {
            if (edit != null) return; TextBox t = edit = new TextBox(); t.BorderStyle = BorderStyle.FixedSingle; t.Text = Data.Title; Dress(); bool done = false; Setter<bool> end = delegate(bool keep) { if (done) return; done = true; edit = null; if (keep && t.Text.Trim().Length > 0) { Data.Title = t.Text.Trim(); fences.Dirty(); } Controls.Remove(t); t.Dispose(); Invalidate(); };
            t.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; end(e.KeyCode == Keys.Enter); } }; t.LostFocus += delegate { if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { end(true); })); }; Controls.Add(t); t.BringToFront(); Form f = FindForm(); if (f != null) { Native.ForceForeground(f.Handle); f.ActiveControl = t; } t.Focus(); t.SelectAll(); Invalidate();
        }

        // ---- mouse ----
        /// <summary>1 left, 2 right, 4 bottom, 8 move. Sides add up at the corners.</summary>
        int Part(Point p) { if (Data.Locked) return 0; int k = p.X < Pad ? 1 : p.X >= Width - Pad ? 2 : 0; if (!Closed) { if (p.Y >= Height - Pad) k |= 4; if (p.Y >= Height - 14 && k == 2 || p.X >= Width - 14 && k == 4) k = 6; if (p.Y >= Height - 14 && k == 1 || p.X < 14 && k == 4) k = 5; } return k != 0 ? k : 8; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Top_(); View.SelectNone(); View.Focus(); if (e.Button != MouseButtons.Left || hot >= 0) return; from = Cursor.Position; start = Bounds; moved = false; grip = Part(e.Location); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (grip != 0 && e.Button == MouseButtons.Left)
            {
                int dx = Cursor.Position.X - from.X, dy = Cursor.Position.Y - from.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return; moved = true; Rectangle r = start; bool free = (ModifierKeys & Keys.Alt) != 0;
                if (grip == 8) { r.Offset(dx, dy); if (!free) { int x = fences.Snap(this, r.X, true, false), x2 = fences.Snap(this, r.Right, true, true) - r.Width, y = fences.Snap(this, r.Y, false, false), y2 = fences.Snap(this, r.Bottom, false, true) - r.Height; r.X = x != r.X ? x : x2; r.Y = y != r.Y ? y : y2; } }
                if ((grip & 1) != 0) { int x = start.X + dx; if (!free) x = fences.Snap(this, x, true, false); int w = Math.Max(Least.Width, start.Right - x); r.X = start.Right - w; r.Width = w; } if ((grip & 2) != 0) { int x = start.Right + dx; if (!free) x = fences.Snap(this, x, true, true); r.Width = Math.Max(Least.Width, x - start.X); } if ((grip & 4) != 0) { int y = start.Bottom + dy; if (!free) y = fences.Snap(this, y, false, true); r.Height = Math.Max(Least.Height, y - start.Y); } if (r != Bounds) { Bounds = r; Update(); View.Update(); Parent.Update(); } return;
            }
            int h = -1; for (int i = 0; i < glyphs.Length; i++) if (Btn(i).Contains(e.Location)) h = i; int k = h >= 0 ? 0 : Part(e.Location); Cursor = k == 6 ? Cursors.SizeNWSE : k == 5 ? Cursors.SizeNESW : k == 1 || k == 2 ? Cursors.SizeWE : k == 4 ? Cursors.SizeNS : Cursors.Default; if (h != hot || !over) { hot = h; Over(true); Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); bool drag = grip != 0 && moved; grip = 0; moved = false; if (drag) { Rectangle r = Bounds; if (Closed) r.Height = Data.R.Height; Data.R = r; Keep(); r = Bounds; if (Closed) r.Height = Data.R.Height; Data.R = r; fences.Dirty(); fences.Reload(); return; }
            if (e.Button == MouseButtons.Right) Menu(PointToScreen(e.Location)); else if (e.Button == MouseButtons.Left && hot == 0) Menu(PointToScreen(new Point(Btn(0).X, Btn(0).Bottom + 2))); else if (e.Button == MouseButtons.Left && hot == 1) Roll();
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (e.Button == MouseButtons.Left && hot < 0 && e.Y < Bar) { grip = 0; Roll(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; over = Inside; Invalidate(); }
        protected override void OnDragOver(DragEventArgs e) { e.Effect = DragDropEffects.None; base.OnDragOver(e); }
        void Menu(Point at)
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; if (Portal) Ui.Item(t, "Open folder", "open", delegate { Shell.Explore(Data.Folder); }); Ui.Item(t, "Rename", "rename", EditTitle); Ui.Item(t, Data.Rolled ? "Unroll" : "Roll up", Data.Rolled ? "down" : "uparrow", Roll);
            ToolStripMenuItem v = Ui.Item(t, "View", "grid", null); v.DropDown.Renderer = m.Renderer; Ui.Check(v.DropDownItems, "Icons", !Data.Small, delegate { Data.Small = false; Restyle(); }); Ui.Check(v.DropDownItems, "Small list", Data.Small, delegate { Data.Small = true; Restyle(); });
            ToolStripMenuItem s = Ui.Item(t, "Sort by", "details", null); s.DropDown.Renderer = m.Renderer; if (!Portal) Ui.Check(s.DropDownItems, "My own order", Data.Sort < 0, delegate { Data.Sort = -1; Restyle(); }); for (int k = 0; k < 4; k++) { int c = k; Ui.Check(s.DropDownItems, FileItems.Columns[k], Data.Sort == k || Portal && k == 0 && Data.Sort < 0, delegate { Data.Sort = c; Restyle(); }); }
            if (!Portal) { ToolStripMenuItem r = Ui.Item(t, "Collect automatically", "tree", null); r.DropDown.Renderer = m.Renderer; for (int k = 0; k < Fences.Rules.Length; k++) { string id = Fences.RuleIds[k]; Ui.Check(r.DropDownItems, Fences.Rules[k], Data.Rule == id, delegate { SetRule(id); }); } }
            Ui.Sep(t); if (Portal) { FileItems.NewMenu(t, View, Data.Folder, delegate { Fill(); }); Ui.Item(t, "Paste", "paste", delegate { FileOps.Paste(View, Data.Folder); }).Enabled = FileOps.CanPaste(); Ui.Sep(t); }
            Ui.Item(t, "Customise...", "props", Customise); Ui.Item(t, Data.Locked ? "Unlock position" : "Lock position", Data.Locked ? "unlock" : "lock", delegate { Data.Locked = !Data.Locked; fences.Dirty(); Invalidate(); }); Ui.Sep(t); Ui.Item(t, "Remove fence", "delete", delegate { if (Msg.Confirm(FindForm(), "Remove fence", Portal ? "Remove " + Data.Title + "? The folder and its files stay where they are." : "Remove " + Data.Title + "? Its icons go back to the desktop.", "Remove", false)) fences.Remove(this); }); m.Show(at);
        }
        /// <summary>Only one fence collects each kind.</summary>
        public void SetRule(string id) { if (id.Length > 0) foreach (Fence f in fences.All) if (f.Data.Rule == id) f.Data.Rule = ""; Data.Rule = id; Restyle(); }
        void Customise() { if (style != null) { style.Activate(); return; } style = new FenceStyle(this); style.FormClosed += delegate { style = null; }; style.Show(); Native.ForceForeground(style.Handle); }
    }

    /// <summary>Every option of one fence. The fence itself is the preview.</summary>
    internal class FenceStyle : StyleWindow
    {
        readonly Fence fence; public FenceStyle(Fence f) : base(f, "Customise fence") { fence = f; Fill(0); }
        protected override void Use() { fence.Restyle(); }
        protected override void Build(SettingsPage page)
        {
            FenceData d = fence.Data; page.Section("Fence"); TextField n = new TextField("Name", null); n.Width = 250; n.Text = d.Title; n.Box.TextChanged += delegate { if (n.Text.Trim().Length > 0) { d.Title = n.Text.Trim(); Use(); } }; page.Row("Name", null, n);
            Colours("Colour", d.Paper, new string[] { "Slate|#2A3344", "Blue|#1F5FBF", "Teal|#137C74", "Green|#3B7D34", "Amber|#B87412", "Red|#A93232", "Purple|#6B3FA8", "White|#F3F5F9" }, delegate(string v) { d.Paper = v; }); page.Link("Follow the theme", "Uses the colour of XPerienceME's windows", "Use", delegate { d.Paper = ""; Use(); Again(); });
            Slide("Tint", "Lower lets more of the wallpaper through", 5, 100, d.Tint, "%", delegate(int v) { d.Tint = v; }); Slide("Width", null, Fence.Least.Width, 1200, d.R.Width, " px", delegate(int v) { d.R.Width = v; }); Slide("Height", null, Fence.Least.Height, 1000, d.R.Height, " px", delegate(int v) { d.R.Height = v; });
            page.Section("Icons"); Flip("Small list", d.Small, delegate(bool v) { d.Small = v; }); if (!fence.Portal) page.Pick("Collect automatically", "New icons of this kind go into this fence by themselves", Fences.Rules, Math.Max(0, Array.IndexOf(Fences.RuleIds, d.Rule)), delegate(int i) { fence.SetRule(Fences.RuleIds[i]); }); else page.Row("Folder", d.Folder, null);
        }
    }
}
