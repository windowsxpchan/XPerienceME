using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    internal delegate void PathEvent(string path);

    /// <summary>Hosts Windows' own folder view for places that are not plain folders: Recycle Bin, Network, Printers, Fonts, zip files...</summary>
    [ComVisible(true)]
    internal class NativeView : Panel, IShellBrowser, IMessageFilter
    {
        IShellView view; IntPtr pidl; IntPtr hwnd; public event PathEvent Browse; public string DisplayName = "";
        public NativeView() { Application.AddMessageFilter(this); }
        public bool Open(string path)
        {
            Clear(); pidl = Shell.Pidl(path); if (pidl == IntPtr.Zero) return false; IShellFolder desk, folder = null; Native.SHGetDesktopFolder(out desk);
            try
            {
                Guid iid = typeof(IShellFolder).GUID; IntPtr p; if (desk.BindToObject(pidl, IntPtr.Zero, ref iid, out p) != 0) return false; folder = (IShellFolder)Marshal.GetObjectForIUnknown(p); Marshal.Release(p);
                Guid vid = typeof(IShellView).GUID; if (folder.CreateViewObject(Handle, ref vid, out p) != 0) return false; view = (IShellView)Marshal.GetObjectForIUnknown(p); Marshal.Release(p);
                FOLDERSETTINGS fs = new FOLDERSETTINGS(); fs.ViewMode = 6; fs.Flags = 0x12200; /* no XP task pane: ours is beside it */ Native.RECT r = new Native.RECT(ClientRectangle); int hr = view.CreateViewWindow(IntPtr.Zero, ref fs, this, ref r, out hwnd); if (hr != 0) { Log.Write("CreateViewWindow 0x" + hr.ToString("X") + " " + path); view = null; return false; }
                view.UIActivate(1); DisplayName = Shell.PidlName(pidl, 0); return true;
            }
            finally { if (folder != null) Marshal.ReleaseComObject(folder); Marshal.ReleaseComObject(desk); }
        }
        public void Clear() { if (view != null) { view.UIActivate(0); view.DestroyViewWindow(); Marshal.ReleaseComObject(view); view = null; hwnd = IntPtr.Zero; } if (pidl != IntPtr.Zero) { Native.ILFree(pidl); pidl = IntPtr.Zero; } }
        public void Reload() { if (view != null) view.Refresh(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (hwnd != IntPtr.Zero) Native.MoveWindow(hwnd, 0, 0, Width, Height, true); }
        protected override void Dispose(bool d) { if (d) { Application.RemoveMessageFilter(this); Clear(); } base.Dispose(d); }
        bool IMessageFilter.PreFilterMessage(ref Message m) { return view != null && Visible && m.Msg >= 0x100 && m.Msg <= 0x109 && hwnd != IntPtr.Zero && IsChild(hwnd, m.HWnd) && Translate(ref m); }
        bool Translate(ref Message m) { MSG g = new MSG(); g.h = m.HWnd; g.m = m.Msg; g.w = m.WParam; g.l = m.LParam; IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(MSG))); try { Marshal.StructureToPtr(g, p, false); return view.TranslateAccelerator(p) == 0; } finally { Marshal.FreeHGlobal(p); } }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public int m; public IntPtr w, l; public int time, x, y; }
        [DllImport("user32")] static extern bool IsChild(IntPtr p, IntPtr c);

        const int NOTIMPL = unchecked((int)0x80004001);
        int IShellBrowser.GetWindow(out IntPtr h) { h = Handle; return 0; }
        int IShellBrowser.ContextSensitiveHelp(bool f) { return NOTIMPL; }
        int IShellBrowser.InsertMenusSB(IntPtr s, IntPtr w) { return NOTIMPL; }
        int IShellBrowser.SetMenuSB(IntPtr s, IntPtr h, IntPtr a) { return NOTIMPL; }
        int IShellBrowser.RemoveMenusSB(IntPtr s) { return NOTIMPL; }
        int IShellBrowser.SetStatusTextSB(IntPtr t) { return 0; }
        int IShellBrowser.EnableModelessSB(bool f) { return 0; }
        int IShellBrowser.TranslateAcceleratorSB(IntPtr m, short id) { return 1; }
        int IShellBrowser.BrowseObject(IntPtr p, uint flags)
        {
            IntPtr abs; if ((flags & 0x2000) != 0) { abs = Native.ILClone(pidl); Native.ILRemoveLastID(abs); } else abs = (flags & 0x1000) != 0 ? Native.ILCombine(pidl, p) : Native.ILClone(p);
            string name = Shell.PidlName(abs, 0x8000); Native.ILFree(abs); if (name.Length == 0) return unchecked((int)0x80004005);
            BeginInvoke(new MethodInvoker(delegate { if (Browse != null) Browse(name); })); return 0; // navigate after the view has returned
        }
        int IShellBrowser.GetViewStateStream(int m, out IntPtr s) { s = IntPtr.Zero; return NOTIMPL; }
        int IShellBrowser.GetControlWindow(int id, out IntPtr h) { h = IntPtr.Zero; return NOTIMPL; }
        int IShellBrowser.SendControlMsg(int id, int m, IntPtr w, IntPtr l, IntPtr r) { return NOTIMPL; }
        int IShellBrowser.QueryActiveShellView(out IntPtr v) { if (view == null) { v = IntPtr.Zero; return unchecked((int)0x80004005); } v = Marshal.GetComInterfaceForObject(view, typeof(IShellView)); return 0; }
        int IShellBrowser.OnViewWindowActive(IntPtr v) { return 0; }
        int IShellBrowser.SetToolbarItems(IntPtr b, int n, int f) { return 0; }
    }

    /// <summary>Folder tree for the "Folders" bar.</summary>
    internal class FolderTree : TreeView, IThemed
    {
        public event PathEvent Picked;
        public FolderTree()
        {
            BorderStyle = BorderStyle.None; HideSelection = false; ShowLines = false; ItemHeight = 24; FullRowSelect = true; ImageList = new ImageList(); ImageList.ColorDepth = ColorDepth.Depth32Bit; ImageList.ImageSize = new Size(16, 16); OnTheme();
            foreach (string n in new string[] { "folder", "documents", "computer", "desktop", "drive", "drive-system", "drive-cd", "drive-usb", "drive-net", "floppy", "network", "recycle" }) ImageList.Images.Add(n, Ico.Get(n, 16));
            Node(Nodes, "Desktop", Places.DesktopDir, "desktop"); Node(Nodes, "My Documents", Places.Documents, "documents"); TreeNode c = Node(Nodes, "My Computer", Places.Computer, "computer"); Node(Nodes, "My Network Places", Places.Network, "network"); Node(Nodes, "Recycle Bin", Places.RecycleBin, "recycle"); c.Expand();
        }
        public void OnTheme() { BackColor = Theme.Raised; ForeColor = Theme.Text; Font = Theme.Font; LineColor = Theme.Border; }
        static TreeNode Node(TreeNodeCollection into, string t, string path, string icon) { TreeNode n = new TreeNode(t); n.Tag = path; n.ImageKey = n.SelectedImageKey = icon; if (path != Places.Network && path != Places.RecycleBin) n.Nodes.Add("..."); into.Add(n); return n; }
        protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
        {
            TreeNode n = e.Node; if (n.Nodes.Count == 1 && n.Nodes[0].Tag == null)
            {
                n.Nodes.Clear(); string p = (string)n.Tag; if (p == Places.Computer) { foreach (DriveInfo d in DriveInfo.GetDrives()) Node(n.Nodes, d.Name, d.Name, Ico.ForDrive(d.Name)); }
                else try { string[] l = Directory.GetDirectories(p); Array.Sort(l, StringComparer.CurrentCultureIgnoreCase); foreach (string d in l) if (Settings.ShowHidden || (File.GetAttributes(d) & FileAttributes.Hidden) == 0) Node(n.Nodes, Path.GetFileName(d), d, "folder"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            } base.OnBeforeExpand(e);
        }
        protected override void OnAfterSelect(TreeViewEventArgs e) { base.OnAfterSelect(e); if (e.Action != TreeViewAction.Unknown && Picked != null) Picked((string)e.Node.Tag); }
    }

    /// <summary>The blue task pane from XP, modernised: tasks that fit the selection, places, and details.</summary>
    internal class TaskPane : Paintable
    {
        class Link { public string Text, Icon; public MethodInvoker Go; public Rectangle R; public bool Head; } readonly List<Link> links = new List<Link>(); int hotI = -1; public string DetailTitle = "", DetailText = ""; public Image DetailPicture;
        public void Clear() { links.Clear(); } public void Head(string t) { Link l = new Link(); l.Text = t; l.Head = true; links.Add(l); }
        public void Add(string t, string i, MethodInvoker go) { Link l = new Link(); l.Text = t; l.Icon = i; l.Go = go; links.Add(l); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; int y = 6; if (!Settings.Glass) g.Clear(Theme.Raised); foreach (Link l in links)
            {
                if (l.Head) { y += 8; Theme.Draw(g, l.Text, Theme.Bold, new Rectangle(14, y, Width - 20, 24), Theme.Accent, Theme.Left); y += 26; continue; } l.R = new Rectangle(6, y, Width - 12, 26); if (links.IndexOf(l) == hotI) Theme.Fill(g, Theme.Hover, l.R, Theme.Radius(5));
                Rectangle ir = new Rectangle(14, y + 5, 16, 16); g.DrawImage(Ico.Has(l.Icon) ? Ico.Get(l.Icon, 16) : Ico.Glyph(l.Icon, 16, Theme.Text), ir); Theme.Draw(g, l.Text, Theme.Font, new Rectangle(36, y, Width - 44, 26), Theme.Text, Theme.Left); y += 27;
            }
            if (DetailTitle.Length > 0) { y += 8; Theme.Draw(g, "Details", Theme.Bold, new Rectangle(14, y, Width - 20, 24), Theme.Accent, Theme.Left); y += 28; if (DetailPicture != null) { g.DrawImage(DetailPicture, 14, y, 48, 48); y += 54; } Theme.Draw(g, DetailTitle, Theme.Bold, new Rectangle(14, y, Width - 24, 36), Theme.Text, Theme.Wrap); y += 36; Theme.Draw(g, DetailText, Theme.Font, new Rectangle(14, y, Width - 24, 90), Theme.Sub, Theme.Wrap); }
        }
        int At(Point p) { return links.FindIndex(delegate(Link l) { return !l.Head && l.R.Contains(p); }); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hotI) { hotI = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotI = -1; base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { int h = At(e.Location); base.OnMouseUp(e); if (h >= 0 && e.Button == MouseButtons.Left) links[h].Go(); }
    }

    internal class ExplorerWindow : ChromeForm
    {
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Snap.SetProp(Handle, "XPerienceME.Explorer", new IntPtr(1)); } // tells the taskbar what to pin
        readonly ItemView view = new ItemView(); readonly NativeView native = new NativeView(); readonly TaskPane pane = new TaskPane(); readonly FolderTree tree = new FolderTree(); readonly Panel nav = new GlassPanel(), cmd = new GlassPanel(); readonly TextLabel status = new TextLabel("");
        readonly TextField address = new TextField("Type a path", "folder"), search = new TextField("Search this folder", "search"); readonly CrumbBar crumbs = new CrumbBar(); FlatButton back, fwd, up, folders, viewBtn, menuBtn; readonly List<FlatButton> selCmds = new List<FlatButton>(); FlatButton pasteBtn, newBtn;
        readonly List<string> hist = new List<string>(); int pos = -1; string path = "", renameNext, selectNext; FileSystemWatcher watch; readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer(); volatile int searchId; int loadId; bool searching, isNative;

        public ExplorerWindow(string start, string query)
        {
            SetIcon("folder"); Text = "Explorer"; Size = new Size(920, 620); MinimumSize = new Size(560, 360);
            nav.Dock = DockStyle.Top; nav.Height = 40; cmd.Dock = DockStyle.Top; cmd.Height = 38; status.Dock = DockStyle.Bottom; status.Height = 24; status.Muted = true; status.Padding = new Padding(8, 0, 0, 0); pane.Dock = DockStyle.Left; pane.Width = 208; tree.Dock = DockStyle.Left; tree.Width = 230; view.Dock = DockStyle.Fill; native.Dock = DockStyle.Fill; native.Visible = false;
            Controls.AddRange(new Control[] { view, native, tree, pane, status, cmd, nav });
            back = Nav("back", delegate { Go(pos - 1); }, 2); fwd = Nav("forward", delegate { Go(pos + 1); }, 36); up = Nav("up", delegate { Up(); }, 70); Nav("refresh", delegate { Reload(true); }, 104); nav.Controls.Add(crumbs); nav.Controls.Add(address); nav.Controls.Add(search); nav.Resize += delegate { search.SetBounds(nav.Width - 206, 4, 200, 30); address.SetBounds(142, 4, nav.Width - 356, 30); crumbs.Bounds = address.Bounds; };
            address.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Typed(address.Text); } else if (e.KeyCode == Keys.Escape) { address.Text = Pretty(path); view.Focus(); } }; address.Box.GotFocus += delegate { crumbs.Visible = false; BeginInvoke(new MethodInvoker(address.Box.SelectAll)); }; address.Box.LostFocus += delegate { crumbs.Visible = true; }; address.Box.HandleCreated += delegate { Native.SHAutoComplete(address.Box.Handle, 0x10000001); }; crumbs.Go += delegate(string p) { Navigate(p); view.Focus(); }; crumbs.Edit += delegate { address.Box.Focus(); };
            search.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(search.Text); } else if (e.KeyCode == Keys.Escape) { search.Text = ""; Reload(false); } };
            int x = 4; menuBtn = Cmd("", "menu", delegate { MainMenu(); }, ref x); folders = Cmd("Folders", "tree", delegate { Settings.ExplorerFolders = !Settings.ExplorerFolders; Settings.Save(); Panes(); }, ref x); newBtn = Cmd("New folder", "newfolder", delegate { NewFolder(); }, ref x); selCmds.Add(Cmd("Cut", "cut", delegate { FileOps.SetClipboard(Sel(), true); Buttons(); }, ref x)); selCmds.Add(Cmd("Copy", "copy", delegate { FileOps.SetClipboard(Sel(), false); Buttons(); }, ref x));
            pasteBtn = Cmd("Paste", "paste", delegate { FileOps.Paste(this, path); }, ref x); selCmds.Add(Cmd("Rename", "rename", delegate { if (view.Selection.Count > 0) view.BeginEdit(view.Selection[0]); }, ref x)); selCmds.Add(Cmd("Delete", "delete", delegate { FileOps.Delete(this, Sel(), Util.ShiftDown); }, ref x)); viewBtn = Cmd("View", "grid", delegate { ViewMenu(); }, ref x); viewBtn.Chevron = true; viewBtn.Width = viewBtn.Measure();
            view.Columns = FileItems.Columns; view.ColWidths = new int[] { 280, 90, 150, 150 }; view.Activated += Open; view.MenuWanted += ItemMenu; view.Renamed += Rename; view.SelectionChanged += delegate { Selected(); }; view.ColumnClicked += delegate { List<ViewItem> l = new List<ViewItem>(view.Items); if (path != Places.Computer) { FileItems.Sort(l, view.SortCol, view.SortDesc); view.SetItems(l, true); } }; view.GetDropDir = delegate(ViewItem i) { return i != null && i.IsDir ? i.Path : i != null || path.StartsWith("::") || isNative ? null : path; };
            view.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Back) { Up(); e.Handled = true; } else FileItems.Key(view, e, path.StartsWith("::") ? null : path); };
            tree.Picked += delegate(string p) { Navigate(p); }; native.Browse += delegate(string p) { Navigate(p); }; refresh.Interval = 350; refresh.Tick += delegate { refresh.Stop(); Reload(true); };
            Ui.Restyle(this); Apply(); Load += delegate { Navigate(start); if (query != null) { search.Text = query; if (query.Length > 0) Search(query); else search.Box.Focus(); } else view.Focus(); };
        }
        FlatButton Nav(string g, EventHandler h, int x) { FlatButton b = new FlatButton("", g, h); b.Quiet = true; b.SetBounds(x, 4, 32, 30); nav.Controls.Add(b); return b; }
        FlatButton Cmd(string t, string g, EventHandler h, ref int x) { FlatButton b = new FlatButton(t, g, h); b.Quiet = true; b.Location = new Point(x, 3); if (t.Length == 0) b.Width = 34; x += b.Width + 2; cmd.Controls.Add(b); return b; }
        protected override void SettingsChanged() { Apply(); Reload(true); }
        void Apply() { try { view.Mode = (ViewMode)Enum.Parse(typeof(ViewMode), Settings.ExplorerView, true); } catch (ArgumentException) { view.Mode = ViewMode.Icons; } view.IconSize = view.Mode == ViewMode.Tiles ? 48 : Settings.ExplorerIconSize; view.Thumbs = Settings.ShowThumbnails; view.SingleClick = Settings.SingleClick; Panes(); }
        void Panes() { folders.Toggled = Settings.ExplorerFolders; folders.Invalidate(); tree.Visible = Settings.ExplorerFolders; pane.Visible = Settings.ExplorerPane && !Settings.ExplorerFolders; }
        List<string> Sel() { return FileItems.Paths(view.Selection); }

        // ---- navigation ----
        static string Pretty(string p) { if (p == Places.Computer) return "My Computer"; foreach (Places.Place x in Places.All) if (Util.Same(x.Target, p) && p.StartsWith("::")) return x.Text; return p; }
        static string Resolve(string t)
        {
            t = Shell.FromUrl(Environment.ExpandEnvironmentVariables(t.Trim().Trim('"'))); foreach (Places.Place p in Places.All) if (Util.Same(p.Text, t) && (p.Target.StartsWith("::") || p.Target.IndexOf(":\\") == 1)) return p.Target; if (Util.Same(t, "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")) return Places.Computer; if (t.Length == 2 && t[1] == ':') t += "\\"; return t;
        }
        void Typed(string t) { string p = Resolve(t); if (p.Length == 0) return; if (p.StartsWith("::") || p.StartsWith("\\\\") || Directory.Exists(p) || IsZip(p)) { Navigate(p); view.Focus(); } else Shell.RunCommand(this, t, null); }
        static bool IsZip(string p) { return Util.Same(Path.GetExtension(p), ".zip") && File.Exists(p); }
        public void Navigate(string p) { p = Resolve(p); if (pos >= 0 && Util.Same(hist[pos], p)) { Reload(true); return; } if (pos < hist.Count - 1) hist.RemoveRange(pos + 1, hist.Count - pos - 1); hist.Add(p); pos = hist.Count - 1; Show(p); }
        void Go(int i) { if (i < 0 || i >= hist.Count) return; pos = i; Show(hist[i]); }
        void Up()
        {
            if (path == Places.Computer) return; if (path.StartsWith("::")) { Navigate(Places.Computer); return; } string p = Path.GetDirectoryName(path.TrimEnd('\\')); selectNext = path; if (path.Length <= 3 || p == null) Navigate(Places.Computer); else Navigate(p);
        }
        void Show(string p)
        {
            path = p; searchId++; searching = false; search.Text = ""; address.Text = Pretty(p); if (watch != null) { watch.Dispose(); watch = null; }
            bool plain = p == Places.Computer || (!p.StartsWith("::") && !IsZip(p) && !Util.Same(p.TrimEnd('\\'), Places.Fonts) && !(p.StartsWith("\\\\") && p.Trim('\\').IndexOf('\\') < 0)); isNative = !plain; string icon = p == Places.Computer ? "computer" : plain ? Ico.ForPath(p, true) ?? "folder" : IsZip(p) ? "archive" : "folder"; foreach (Places.Place x in Places.All) if (Util.Same(x.Target, p)) icon = x.Icon; SetIcon(icon); Text = p == Places.Computer ? "My Computer" : p.Length <= 3 ? p : Pretty(p.StartsWith("::") ? p : Path.GetFileName(p.TrimEnd('\\'))); address.Glyph = null; address.OnTheme(); crumbs.Show(p, Pretty(p));
            native.Visible = !plain; view.Visible = plain;
            if (!plain) { bool ok = native.Open(p); if (ok) { if (native.DisplayName.Length > 0) { Text = native.DisplayName; if (p.StartsWith("::")) { address.Text = Text; crumbs.Show(p, Text); } } } else { native.Visible = false; view.Visible = true; view.EmptyText = "Windows couldn't open this location."; view.SetItems(new List<ViewItem>(), false); } Buttons(); BuildPane(); status.Text = ""; return; }
            native.Clear(); view.SetItems(new List<ViewItem>(), false); Reload(false);
            if (p != Places.Computer) try { watch = new FileSystemWatcher(p); watch.SynchronizingObject = this; FileSystemEventHandler h = delegate { refresh.Stop(); refresh.Start(); }; watch.Created += h; watch.Deleted += h; watch.Changed += h; watch.Renamed += delegate { refresh.Stop(); refresh.Start(); }; watch.EnableRaisingEvents = true; } catch (ArgumentException) { watch = null; } catch (IOException) { watch = null; }
        }
        void Reload(bool keep)
        {
            if (searching) return; if (isNative) { native.Reload(); return; } if (path.Length == 0) return; if (path == Places.Computer) { Computer(keep); return; } int id = ++loadId; string p = path; if (!keep) { view.EmptyText = "Loading..."; view.Invalidate(); }
            int sc = view.SortCol; bool sd = view.SortDesc;
            FileOps.Background(delegate
            {
                List<ViewItem> l = null; string err = null; try { l = FileItems.List(p); FileItems.Sort(l, sc, sd); } catch (IOException e) { err = e.Message; } catch (UnauthorizedAccessException e) { err = e.Message; }
                if (IsDisposed) return; BeginInvoke(new MethodInvoker(delegate
                {
                    if (id != loadId || p != path || searching) return; view.EmptyText = err ?? "This folder is empty."; view.SetItems(l ?? new List<ViewItem>(), keep); foreach (ViewItem i in view.Items) { if (selectNext != null && Util.Same(i.Path.TrimEnd('\\'), selectNext.TrimEnd('\\'))) { view.SelectOnly(i); break; } } selectNext = null;
                    if (renameNext != null) foreach (ViewItem i in view.Items) if (Util.Same(i.Path, renameNext)) { renameNext = null; view.SelectOnly(i); view.BeginEdit(i); break; } Selected();
                }));
            });
        }
        void Computer(bool keep)
        {
            int id = ++loadId; if (!keep) view.EmptyText = "Loading...";
            FileOps.Background(delegate
            {
                List<ViewItem> l = new List<ViewItem>(); foreach (string f in new string[] { Places.Documents, Places.SharedDocuments }) if (f.Length > 0 && Directory.Exists(f)) { ViewItem i = new ViewItem(); i.Path = f; i.Name = f == Places.Documents ? Environment.UserName + "'s Documents" : "Shared Documents"; i.IsDir = true; i.CanRename = false; i.Icon = "documents"; i.Detail = "File Folder"; i.Cols = new string[] { "", "File Folder", "" }; i.Group = "Files stored on this computer"; l.Add(i); }
                List<ViewItem> hard = new List<ViewItem>(), rem = new List<ViewItem>(), net = new List<ViewItem>();
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    ViewItem i = new ViewItem(); i.Path = d.Name; i.IsDir = true; i.CanRename = false; i.Icon = Ico.ForDrive(d.Name); string kind = d.DriveType == DriveType.CDRom ? "CD Drive" : d.DriveType == DriveType.Network ? "Network Drive" : i.Icon == "floppy" ? "3½ Floppy" : d.DriveType == DriveType.Removable ? "Removable Disk" : "Local Disk", label = ""; long total = 0, free = 0;
                    if (i.Icon != "floppy") try { if (d.IsReady) { label = d.VolumeLabel; total = d.TotalSize; free = d.TotalFreeSpace; } } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    i.Name = (label.Length > 0 ? label : kind) + " (" + d.Name.TrimEnd('\\') + ")"; i.Detail = total > 0 ? Util.FormatSize(free) + " free of " + Util.FormatSize(total) : kind; if (total > 0 && d.DriveType != DriveType.CDRom) i.Fill = 1 - free / (double)total; i.Size = total; i.Cols = new string[] { total > 0 ? Util.FormatSize(total) : "", kind, "" }; List<ViewItem> to = d.DriveType == DriveType.Network ? net : d.DriveType == DriveType.Fixed ? hard : rem; i.Group = to == net ? "Network drives" : to == hard ? "Hard disk drives" : "Devices with removable storage"; to.Add(i);
                }
                l.AddRange(hard); l.AddRange(rem); l.AddRange(net); if (IsDisposed) return; BeginInvoke(new MethodInvoker(delegate { if (id != loadId || path != Places.Computer) return; if (view.Mode == ViewMode.Icons) { view.Mode = ViewMode.Tiles; view.IconSize = 48; } view.EmptyText = ""; view.SetItems(l, keep); Selected(); }));
            });
        }
        void Open(ViewItem i) { if (i.IsDir || IsZip(i.Path)) { if (path == Places.Computer) Apply(); Navigate(i.Path); } else { string t = Util.Same(Path.GetExtension(i.Path), ".lnk") ? Shell.LinkTarget(i.Path) : ""; if (t.Length > 0 && Directory.Exists(t)) Navigate(t); else Shell.Open(this, i.Path); } }
        void Rename(ViewItem i, string n) { FileOps.Rename(this, i.Path, FileItems.FullName(i, n)); Reload(true); }
        void NewFolder() { string p = FileOps.NewFolder(this, path); if (p != null) { renameNext = p; Reload(true); } }

        // ---- search ----
        void Search(string q)
        {
            q = q.Trim(); if (q.Length == 0) { searching = false; Reload(false); return; } int id = ++searchId; loadId++; searching = true; if (isNative) { native.Visible = false; view.Visible = true; isNative = false; } List<string> roots = new List<string>(); if (path.StartsWith("::") || path.Length == 0) { foreach (DriveInfo d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Fixed) roots.Add(d.Name); } else roots.Add(path);
            view.EmptyText = "Searching..."; view.SetItems(new List<ViewItem>(), false); Text = "Search results"; string pat = q.IndexOfAny(new char[] { '*', '?' }) >= 0 ? q : null; List<ViewItem> all = new List<ViewItem>();
            Thread t = new Thread(delegate()
            {
                int last = Environment.TickCount; Stack<string> todo = new Stack<string>(roots); int seen = 0; System.Text.RegularExpressions.Regex rx = pat == null ? null : new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(pat).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                while (todo.Count > 0 && searchId == id && all.Count < 5000)
                {
                    string d = todo.Pop(); try
                    {
                        foreach (FileSystemInfo f in new DirectoryInfo(d).GetFileSystemInfos())
                        {
                            seen++; if ((f.Attributes & FileAttributes.Directory) != 0 && (f.Attributes & FileAttributes.ReparsePoint) == 0) todo.Push(f.FullName); if ((f.Attributes & FileAttributes.Hidden) != 0 && !Settings.ShowHidden) continue;
                            if (rx != null ? rx.IsMatch(f.Name) : f.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) { ViewItem i = FileItems.Make(f); i.Detail = d; i.Cols[1] = d; lock (all) all.Add(i); }
                        }
                    }
                    catch (IOException) { } catch (UnauthorizedAccessException) { } // folders we may not read are skipped
                    if (Environment.TickCount - last > 500) { last = Environment.TickCount; Post(id, all, seen, false); }
                }
                Post(id, all, seen, true);
            }); t.IsBackground = true; t.Start();
        }
        void Post(int id, List<ViewItem> all, int seen, bool done)
        {
            List<ViewItem> copy; lock (all) copy = new List<ViewItem>(all); try { BeginInvoke(new MethodInvoker(delegate { if (id != searchId) return; if (done) view.EmptyText = "No files match."; if (copy.Count != view.Items.Count || done) view.SetItems(copy, true); status.Text = "   " + copy.Count + " found, " + seen + " items checked" + (done ? "" : "..."); })); } catch (InvalidOperationException) { }
        }

        // ---- state shown around the view ----
        void Buttons() { bool file = !path.StartsWith("::") && !isNative; back.Enabled = pos > 0; fwd.Enabled = pos < hist.Count - 1; up.Enabled = path != Places.Computer; bool s = !isNative && Sel().Count > 0 && path != Places.Computer; foreach (FlatButton b in selCmds) b.Enabled = s; pasteBtn.Enabled = file && FileOps.CanPaste(); newBtn.Enabled = file && !searching; viewBtn.Enabled = !isNative; }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (back != null) Buttons(); }
        void Selected()
        {
            List<ViewItem> s = view.Selection; if (!searching) { long sz = 0; foreach (ViewItem i in s) if (!i.IsDir) sz += i.Size; status.Text = "   " + (s.Count == 0 ? view.Items.Count + " items" : s.Count + " of " + view.Items.Count + " selected" + (sz > 0 ? ", " + Util.FormatSize(sz) : "")); }
            pane.DetailTitle = ""; pane.DetailPicture = null; if (s.Count == 1) { ViewItem i = s[0]; pane.DetailTitle = i.Name; pane.DetailText = i.Detail + (i.Time > DateTime.MinValue ? "\nModified " + i.Time.ToString("g") : ""); pane.DetailPicture = i.Icon != null ? Ico.Get(i.Icon, 48) : i.Picture != null && i.PictureSize <= 48 ? i.Picture : IconLoader.Request(i.Path, i.IsDir, 48, true, pane, delegate(Image im) { pane.DetailPicture = im; pane.Invalidate(); }); } Buttons(); BuildPane();
        }
        void BuildPane()
        {
            pane.Clear(); List<string> s = Sel();
            if (path == Places.Computer) { pane.Head("System Tasks"); pane.Add("System information", "system", delegate { Shell.Tool("/control system"); }); pane.Add("Add or remove programs", "programs", delegate { Shell.Tool("/control programs"); }); pane.Add("Change a setting", "control", delegate { Shell.Tool("/control"); }); pane.Add("Map network drive", "drive-net", delegate { Native.WNetConnectionDialog(Handle, 1); }); }
            else if (path == Places.RecycleBin) { pane.Head("Recycle Bin Tasks"); pane.Add("Empty the Recycle Bin", "recycle", delegate { if (Msg.Confirm(this, "Empty Recycle Bin", "Permanently delete everything in the Recycle Bin? This can't be undone.", "Empty bin", true)) { Native.SHEmptyRecycleBin(Handle, null, 7); native.Reload(); } }); }
            else if (!isNative)
            {
                pane.Head("File and Folder Tasks"); if (s.Count == 0) { pane.Add("Make a new folder", "newfolder", NewFolder); }
                else { if (s.Count == 1) pane.Add("Rename this item", "rename", delegate { if (view.Selection.Count > 0) view.BeginEdit(view.Selection[0]); }); pane.Add("Move to...", "forward", delegate { To(true); }); pane.Add("Copy to...", "copy", delegate { To(false); }); pane.Add("Delete", "delete", delegate { FileOps.Delete(this, Sel(), false); }); }
                if (Util.Same(path, Places.Pictures) || Util.Same(path, Places.CommonPictures)) pane.Add("Set as wallpaper", "display", delegate { foreach (string f in Sel()) if (Ico.ForExtension(Path.GetExtension(f)) == "image") { Wallpaper.Set(f, 10); break; } });
            }
            if (Util.Same(path, Burner.Stage) || path.Length == 3 && new DriveInfo(path).DriveType == DriveType.CDRom && Util.Same(path, Burner.Drive))
            {
                bool wait = Burner.Waiting; pane.Head("CD Writing Tasks"); if (wait) pane.Add("Write these files to CD", "drive-cd", delegate { Shell.Tool("/burn"); }); if (wait && !Util.Same(path, Burner.Stage)) pane.Add("Show files ready to be written", "folder", delegate { Navigate(Burner.Stage); });
                if (wait) pane.Add("Delete temporary files", "delete", delegate { if (Msg.Confirm(this, "Delete temporary files", "Delete the copies waiting to be written to the CD? Your original files stay where they are.", "Delete", true)) { List<string> l = new List<string>(Directory.GetFileSystemEntries(Burner.Stage)); l.RemoveAll(delegate(string f) { return Util.Same(Path.GetFileName(f), "desktop.ini"); }); FileOps.Delete(this, l, true); } }); else pane.Add("Copy files here to write them", "info", delegate { });
            }
            pane.Head("Other Places"); foreach (string id in new string[] { "Computer", "Documents", "Pictures", "Music", "Network", "Recycle", "Control" }) { Places.Place p = Places.Find(id); if (Util.Same(p.Target, path) || p.Target.Length == 0) continue; pane.Add(p.Text, p.Icon, delegate { if (p.Target.StartsWith("tool:")) Places.Open(p, this); else Navigate(p.Target); }); } pane.Invalidate();
        }
        void To(bool move) { using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = (move ? "Move" : "Copy") + " the selected items to:"; if (d.ShowDialog(this) == DialogResult.OK) FileOps.Transfer(this, Sel().ToArray(), d.SelectedPath, move); } }

        // ---- menus ----
        void ItemMenu(ViewItem i, Point at)
        {
            if (i != null) { if (path == Places.Computer) { NativeMenu.Show(view, new string[] { i.Path }, at); return; } FileItems.Menu(view, i, at, delegate { List<ViewItem> s = view.Selection; if (s.Count == 1) Open(s[0]); else foreach (ViewItem k in s) Shell.Open(this, k.Path); }); return; }
            ContextMenuStrip m = Ui.Menu(); ViewItems(Ui.Item(m.Items, "View", "grid", null)); ToolStripMenuItem so = Ui.Item(m.Items, "Arrange by", "details", null); so.DropDown.Renderer = m.Renderer; for (int k = 0; k < 4; k++) { int c = k; Ui.Check(so.DropDownItems, FileItems.Columns[k], view.SortCol == k, delegate { view.SortCol = c; Reload(true); }); } Ui.Item(m.Items, "Refresh", "refresh", delegate { Reload(true); });
            if (!path.StartsWith("::")) { Ui.Sep(m.Items); Ui.Item(m.Items, "Paste", "paste", delegate { FileOps.Paste(this, path); }).Enabled = FileOps.CanPaste(); FileItems.NewMenu(m.Items, view, path, delegate(ViewItem n) { renameNext = n.Path; Reload(true); }); Ui.Sep(m.Items); Ui.Item(m.Items, "All Windows options...", "more", delegate { NativeMenu.ShowBackground(view, path, at); }); Ui.Item(m.Items, "Properties", "props", delegate { Shell.Start(this, path, null, null, "properties"); }); } m.Show(at);
        }
        void ViewItems(ToolStripMenuItem into) { into.DropDown.Renderer = new MenuSkin(); ViewInto(into.DropDownItems); }
        void ViewInto(ToolStripItemCollection t)
        {
            Mode(t, "Thumbnails", ViewMode.Icons, 96); Mode(t, "Large icons", ViewMode.Icons, 72); Mode(t, "Icons", ViewMode.Icons, 48); Mode(t, "Tiles", ViewMode.Tiles, 0); Mode(t, "List", ViewMode.List, 0); Mode(t, "Details", ViewMode.Details, 0);
            Ui.Sep(t); Ui.Check(t, "Task pane", Settings.ExplorerPane, delegate { Settings.ExplorerPane = !Settings.ExplorerPane; Settings.Save(); }); Ui.Check(t, "Folder tree", Settings.ExplorerFolders, delegate { Settings.ExplorerFolders = !Settings.ExplorerFolders; Settings.Save(); }); Ui.Check(t, "Hidden files", Settings.ShowHidden, delegate { Settings.ShowHidden = !Settings.ShowHidden; Settings.Save(); }); Ui.Check(t, "File extensions", Settings.ShowExtensions, delegate { Settings.ShowExtensions = !Settings.ShowExtensions; Settings.Save(); });
        }
        void Mode(ToolStripItemCollection t, string n, ViewMode v, int px) { bool on = view.Mode == v && (px == 0 || Settings.ExplorerIconSize == px); Ui.Check(t, n, on, delegate { Settings.ExplorerView = v.ToString(); if (px > 0) Settings.ExplorerIconSize = px; Settings.Save(); }); }
        void ViewMenu() { ContextMenuStrip m = Ui.Menu(); ViewInto(m.Items); m.Show(viewBtn, 0, viewBtn.Height + 2); }
        void MainMenu()
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; Ui.Item(t, "New window", "add", delegate { Shell.Explore(path); }); Ui.Item(t, "Select all", "check", view.SelectAll); Ui.Item(t, "Invert selection", null, view.Invert); Ui.Sep(t); ToolStripMenuItem f = Ui.Item(t, "Favorites", "folder", null); f.DropDown.Renderer = m.Renderer;
            if (Directory.Exists(Places.Favorites)) foreach (string u in Directory.GetFiles(Places.Favorites, "*.*")) { string p = u; if (Util.Same(Path.GetExtension(p), ".url") || Util.Same(Path.GetExtension(p), ".lnk")) Ui.Item(f.DropDownItems, Path.GetFileNameWithoutExtension(p).Replace("&", "&&"), "internet", delegate { Shell.Open(this, p); }); }
            if (!path.StartsWith("::")) { Ui.Sep(f.DropDownItems); Ui.Item(f.DropDownItems, "Add this folder", "add", delegate { FileOps.MakeShortcut(this, path, Places.Favorites); }); } Ui.Sep(t);
            Ui.Item(t, "Map network drive...", "drive-net", delegate { Native.WNetConnectionDialog(Handle, 1); }); Ui.Item(t, "Disconnect network drive...", "eject", delegate { Native.WNetDisconnectDialog(Handle, 1); }); if (!path.StartsWith("::")) Ui.Item(t, "Command Prompt here", "code", delegate { Shell.Start(this, "cmd.exe", "", path, null); }); Ui.Item(t, "Open in classic Explorer", "folder", delegate { Shell.Start(this, "explorer.exe", path.StartsWith("::") ? (path == Places.Computer ? "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}" : path) : Util.Quote(path), null, null); });
            Ui.Sep(t); Ui.Item(t, "Folder settings", "folder", delegate { Shell.Tool("/control explorer"); }); Ui.Item(t, "Classic Folder Options", "props", delegate { Shell.Start(this, "rundll32.exe", "shell32.dll,Options_RunDLL 0", null, null); }); m.Show(menuBtn, 0, menuBtn.Height + 2);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            switch (k)
            {
                case Keys.F5: Reload(true); return true; case Keys.Alt | Keys.Left: Go(pos - 1); return true; case Keys.Alt | Keys.Right: Go(pos + 1); return true; case Keys.Alt | Keys.Up: Up(); return true; case Keys.Alt | Keys.D: case Keys.F4: address.Box.Focus(); return true; case Keys.F3: case Keys.Control | Keys.F: case Keys.Control | Keys.E: search.Box.Focus(); return true; case Keys.Control | Keys.N: Shell.Explore(path); return true; case Keys.Control | Keys.W: Close(); return true;
            } return base.ProcessCmdKey(ref m, k);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x319) { int c = ((int)m.LParam >> 16) & 0xFFF; if (c == 1) { Go(pos - 1); m.Result = new IntPtr(1); return; } if (c == 2) { Go(pos + 1); m.Result = new IntPtr(1); return; } } // back / forward mouse buttons
            if (m.Msg == Native.WM_DEVICECHANGE && path == Places.Computer) { refresh.Stop(); refresh.Start(); } base.WndProc(ref m);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { searchId++; if (watch != null) watch.Dispose(); base.OnFormClosed(e); }
    }
}
