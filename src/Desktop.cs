using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    internal static class Wallpaper
    {
        public static string Current { get { return Read("Wallpaper"); } }
        static string Read(string v) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) return k == null ? "" : Convert.ToString(k.GetValue(v, "")); }
        /// <summary>style: 0 centre, 1 tile, 2 stretch, 10 fill (fill is ours; other shells read it as centre).</summary>
        public static int Style { get { if (Read("TileWallpaper") == "1") return 1; int s; return int.TryParse(Read("WallpaperStyle"), out s) ? s : 2; } }
        public static void Set(string file, int style)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
            {
                k.SetValue("Wallpaper", file); k.SetValue("TileWallpaper", style == 1 ? "1" : "0"); k.SetValue("WallpaperStyle", style == 1 ? "0" : style.ToString());
            }
            // XP itself only accepts .bmp here; our desktop paints any picture format from the registry value.
            if (file.Length == 0 || Util.Same(Path.GetExtension(file), ".bmp")) Native.SpiStr(20, 0, file, 3);
            Settings.Save();
        }
        public static Bitmap Render(Rectangle all, Screen[] screens)
        {
            Bitmap b = new Bitmap(Math.Max(1, all.Width), Math.Max(1, all.Height), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(SystemColors.Desktop); string f = Current; if (f.Length == 0 || !File.Exists(f)) return b;
                try
                {
                    using (Image i = Image.FromFile(f)) foreach (Screen s in screens)
                    {
                        Rectangle r = s.Bounds; r.Offset(-all.X, -all.Y); g.SetClip(r); int st = Style; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (st == 1) { for (int y = r.Y; y < r.Bottom; y += i.Height) for (int x = r.X; x < r.Right; x += i.Width) g.DrawImage(i, x, y, i.Width, i.Height); }
                        else if (st == 2) g.DrawImage(i, r);
                        else if (st == 10 || st == 6) { double kx = r.Width / (double)i.Width, ky = r.Height / (double)i.Height, k = st == 10 ? Math.Max(kx, ky) : Math.Min(kx, ky); int w = (int)Math.Ceiling(i.Width * k), h = (int)Math.Ceiling(i.Height * k); g.DrawImage(i, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h); }
                        else g.DrawImage(i, r.X + (r.Width - i.Width) / 2, r.Y + (r.Height - i.Height) / 2, i.Width, i.Height);
                    }
                }
                catch (OutOfMemoryException) { Log.Write("Wallpaper unreadable: " + f); }
                g.ResetClip();
            }
            return b;
        }
    }

    internal class DesktopForm : Form
    {
        class View : ItemView
        {
            public Bitmap Paper; protected override void PaintBack(Graphics g, Rectangle clip) { if (Paper != null) { CompositingMode m = g.CompositingMode; g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(Paper, clip, clip, GraphicsUnit.Pixel); g.CompositingMode = m; } else g.Clear(SystemColors.Desktop); }
        }
        readonly View view = new View(); readonly List<FileSystemWatcher> watch = new List<FileSystemWatcher>(); readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer(), bin = new System.Windows.Forms.Timer();
        readonly Dictionary<string, Point> saved = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase); string paperKey, renameNext; bool binFull; Notes notes; ActiveDesktop web; Fences fences;
        static string PosFile { get { return Path.Combine(Settings.Dir, "desktop-icons.txt"); } }
        public ItemView Icons { get { return view; } }

        public DesktopForm()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = "Program Manager"; AutoScaleMode = AutoScaleMode.None;
            view.Dock = DockStyle.Fill; view.FreeLayout = true; Controls.Add(view);
            view.Activated += Open; view.MenuWanted += ShowMenu; view.Renamed += Rename; view.ItemsMoved += delegate { Moved(); }; view.Family = true; view.Take = FromFence; view.BandMenu += Drawn; view.MouseDown += delegate { fences.Selected(view, view); };
            view.MouseDoubleClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left && Settings.FenceQuickHide && fences.Count > 0 && Settings.ShowFences && view.HitTest(e.Location) == null) { fences.Away = !fences.Away; Reload(); } };
            view.GetDropDir = delegate(ViewItem i) { return i == null ? Places.DesktopDir : i.Path == Places.RecycleBin || (i.IsDir && !i.Path.StartsWith("::")) ? i.Path : null; };
            view.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.F5) Reload(); else FileItems.Key(view, e, Places.DesktopDir); };
            refresh.Interval = 300; refresh.Tick += delegate { refresh.Stop(); Reload(); };
            bin.Interval = 5000; bin.Tick += delegate { bool f = Shell.RecycleHasItems(); if (f != binFull) { binFull = f; Reload(); } };
            LoadPositions(); notes = new Notes(view, delegate { return view.Paper; }); fences = new Fences(view, delegate { return view.Paper; }, Reload, Open, delegate(ItemView v, ViewItem i, Point at) { IconMenu(v, i, at); }, Rename); web = new ActiveDesktop(view, delegate { return view.Paper; }); Fit();
        }
        protected override void Dispose(bool d) { if (d && notes != null) notes.Flush(); if (d && fences != null) fences.Flush(); if (d && web != null) web.Stop(); base.Dispose(d); }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW; return p; } }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e); binFull = Shell.RecycleHasItems(); fences.Load(); bin.Start(); web.Changed(); notes.Load(); loaded = true; Follow(); Reload();
            foreach (string d in new string[] { Places.DesktopDir, Places.CommonDesktop })
                if (Directory.Exists(d))
                {
                    FileSystemWatcher w = new FileSystemWatcher(d); w.SynchronizingObject = this; w.Created += Changed; w.Deleted += Changed; w.Changed += Changed; w.Renamed += delegate(object o, RenamedEventArgs a) { fences.Renamed(a.OldFullPath, a.FullPath); Changed(null, null); }; w.EnableRaisingEvents = true; watch.Add(w);
                }
        }
        void Changed(object s, FileSystemEventArgs e) { refresh.Stop(); refresh.Start(); }
        // Everything is placed from the corner of all monitors together. That corner moves when a monitor is added or
        // moved to the left of the main one, or above it, so everything moves along and stays on the monitor it was on.
        bool loaded; static string OriginFile { get { return Path.Combine(Settings.Dir, "desktop-origin.txt"); } }
        void Follow()
        {
            if (!loaded) return; Rectangle v = SystemInformation.VirtualScreen; string t = Util.ReadShared(OriginFile), now = -v.X + "\t" + -v.Y; if (t != null && t.Trim() == now) return; string[] f = (t ?? "").Trim().Split('\t'); int x, y;
            try { File.WriteAllText(OriginFile, now); } catch (IOException e) { Log.Error("Desktop origin", e); return; } catch (UnauthorizedAccessException e) { Log.Error("Desktop origin", e); return; } if (f.Length != 2 || !int.TryParse(f[0], out x) || !int.TryParse(f[1], out y)) return;
            Size by = new Size(-v.X - x, -v.Y - y); foreach (string k in new List<string>(saved.Keys)) saved[k] += by; fences.Shift(by); notes.Shift(by); WebData.Shift(by); web.Changed(); Reload(); SavePositions();
        }
        public void Fit()
        {
            Rectangle r = SystemInformation.VirtualScreen; Bounds = r; Follow(); string wp = Wallpaper.Current, key = r + wp + (wp.Length > 0 && File.Exists(wp) ? File.GetLastWriteTime(wp).Ticks : 0) + Wallpaper.Style + SystemColors.Desktop.ToArgb() + Screen.AllScreens.Length;
            if (key != paperKey) { paperKey = key; Bitmap old = view.Paper; view.Paper = Wallpaper.Render(r, Screen.AllScreens); if (old != null) old.Dispose(); if (web != null) web.Stale(); if (fences != null) fences.Stale(); }
        }
        public void Reload()
        {
            view.IconSize = Settings.DesktopIconSize; view.SingleClick = Settings.SingleClick; view.Thumbs = Settings.ShowThumbnails; List<ViewItem> l = new List<ViewItem>();
            if (Settings.ShowDesktopIcons)
            {
                foreach (string id in Settings.List(Settings.DesktopSystemIcons))
                {
                    Places.Place p = Places.Find(id); if (p == null) continue; ViewItem i = new ViewItem(); i.Name = p.Text; i.Tag = p; i.IsDir = p.Target.IndexOf('\\') == 2 || p.Target.StartsWith("::"); i.CanRename = false;
                    i.Path = p.Target == Places.Computer ? "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}" : p.Target; i.Icon = p.Id == "Recycle" && binFull ? "recycle-full" : p.Icon; l.Add(i);
                }
                List<ViewItem> f = new List<ViewItem>();
                foreach (string d in new string[] { Places.DesktopDir, Places.CommonDesktop }) try { if (Directory.Exists(d)) f.AddRange(FileItems.List(d)); } catch (IOException e) { Log.Error("Desktop", e); } catch (UnauthorizedAccessException e) { Log.Error("Desktop", e); }
                FileItems.Sort(f, 0, false); l.AddRange(f);
            }
            fences.Share(l); if (fences.Away && Settings.ShowFences) l.Clear(); Position(l); view.SetItems(l, true);
            if (renameNext != null) foreach (ViewItem i in l) if (Util.Same(i.Path, renameNext)) { renameNext = null; view.SelectOnly(i); view.BeginEdit(i); break; }
        }
        Rectangle Area { get { Rectangle a = Screen.PrimaryScreen.WorkingArea; a.Offset(-Left, -Top); a.Inflate(-8, -8); return a; } }
        void Position(List<ViewItem> l)
        {
            Size c = view.Cell; c.Width += 4; c.Height += 4; Rectangle a = Area; Dictionary<Point, bool> used = new Dictionary<Point, bool>(); int rows = Math.Max(1, a.Height / c.Height);
            List<ViewItem> todo = new List<ViewItem>();
            foreach (ViewItem i in l)
            {
                Point p; if (!saved.TryGetValue(i.Path, out p) || !new Rectangle(Point.Empty, Size).Contains(p.X + 20, p.Y + 20) || fences.Covers(new Rectangle(p, view.Cell))) { todo.Add(i); continue; }
                i.Pos = p; used[Slot(p, a, c)] = true;
            }
            int n = 0; foreach (ViewItem i in todo) { Point s; do { s = new Point(n / rows, n % rows); n++; } while (used.ContainsKey(s) || n < 2000 && fences.Covers(new Rectangle(a.X + s.X * c.Width, a.Y + s.Y * c.Height, view.Cell.Width, view.Cell.Height))); i.Pos = new Point(a.X + s.X * c.Width, a.Y + s.Y * c.Height); used[s] = true; }
        }
        static Point Slot(Point p, Rectangle a, Size c) { return new Point((int)Math.Round((p.X - a.X) / (double)c.Width), (int)Math.Round((p.Y - a.Y) / (double)c.Height)); }
        void Moved()
        {
            Size c = view.Cell; c.Width += 4; c.Height += 4; Rectangle a = Area;
            if (Settings.SnapToGrid)
            {
                Dictionary<Point, bool> used = new Dictionary<Point, bool>(); foreach (ViewItem i in view.Items) if (!i.Selected) used[Slot(i.Pos, a, c)] = true;
                foreach (ViewItem i in view.Selection) { Point s = Slot(i.Pos, a, c); s.X = Math.Max(0, s.X); s.Y = Math.Max(0, s.Y); while (used.ContainsKey(s)) { s.Y++; if ((s.Y + 1) * c.Height > a.Height) { s.Y = 0; s.X++; } } used[s] = true; i.Pos = new Point(a.X + s.X * c.Width, a.Y + s.Y * c.Height); }
            }
            SavePositions();
        }
        void SavePositions()
        {
            StringBuilder s = new StringBuilder(); foreach (ViewItem i in view.Items) { saved[i.Path] = i.Pos; s.Append(i.Path).Append('\t').Append(i.Pos.X).Append('\t').Append(i.Pos.Y).Append("\r\n"); }
            try { File.WriteAllText(PosFile, s.ToString(), Encoding.UTF8); } catch (IOException e) { Log.Error("Icon positions", e); }
        }
        void LoadPositions() { string t = Util.ReadShared(PosFile); if (t == null) return; foreach (string l in t.Split('\n')) { string[] f = l.Trim().Split('\t'); int x, y; if (f.Length == 3 && int.TryParse(f[1], out x) && int.TryParse(f[2], out y)) saved[f[0]] = new Point(x, y); } }
        void AutoArrange(int by) { List<ViewItem> l = new List<ViewItem>(view.Items); int sys = l.FindAll(delegate(ViewItem i) { return i.Tag != null; }).Count; List<ViewItem> f = l.GetRange(sys, l.Count - sys); FileItems.Sort(f, by, false); l.RemoveRange(sys, l.Count - sys); l.AddRange(f); saved.Clear(); Position(l); view.SetItems(l, true); SavePositions(); }
        void Open(ViewItem i) { Places.Place p = i.Tag as Places.Place; if (p != null) Places.Open(p, this); else Shell.Open(this, i.Path); }
        void Rename(ViewItem i, string n) { string full = FileItems.FullName(i, n); if (FileOps.Rename(this, i.Path, full)) { string to = Path.Combine(Shell.SafeDir(i.Path), full); saved[to] = i.Pos; fences.Renamed(i.Path, to); } Reload(); }
        /// <summary>Icons dragged out of a fence onto the desktop.</summary>
        void FromFence(ItemView from, List<ViewItem> l, Point at)
        {
            fences.Release(l); Size c = view.Cell; for (int k = 0; k < l.Count; k++) saved[l[k].Path] = new Point(at.X - c.Width / 2 + k % 4 * (c.Width + 4), at.Y - c.Height / 2 + k / 4 * (c.Height + 4)); Reload(); foreach (ViewItem i in view.Items) i.Selected = l.Exists(delegate(ViewItem x) { return x.Path == i.Path; }); Moved(); view.Arrange();
        }
        /// <summary>A rectangle drawn on the desktop with the right mouse button.</summary>
        void Drawn(Rectangle r, Point at)
        {
            if (r.Width < 60 || r.Height < 50) { ShowMenu(null, at); return; } List<ViewItem> l = view.Selection; ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, l.Count > 0 ? "New fence with these icons" : "New fence here", "grid", delegate { NewFence(r, l); }); Ui.Item(m.Items, "New fence that shows a folder...", "folder", delegate { NewPortal(r); }); m.Show(at);
        }
        void NewFence(Rectangle r, List<ViewItem> with) { FenceData d = new FenceData(); r.Width = Math.Max(r.Width, Fence.Least.Width); r.Height = Math.Max(r.Height, Fence.Least.Height); d.R = r; fences.Add(d, with, true); }
        void NewPortal(Rectangle r) { using (FolderBrowserDialog b = new FolderBrowserDialog()) { b.Description = "Choose the folder this fence shows"; b.SelectedPath = Places.Documents; if (b.ShowDialog(this) != DialogResult.OK) return; FenceData d = new FenceData(); r.Width = Math.Max(r.Width, Fence.Least.Width); r.Height = Math.Max(r.Height, Fence.Least.Height); d.R = r; d.Folder = b.SelectedPath; d.Title = Path.GetFileName(b.SelectedPath); if (d.Title.Length == 0) d.Title = b.SelectedPath; fences.Add(d, null, false); } }
        void ShowMenu(ViewItem i, Point at) { IconMenu(view, i, at); }
        void IconMenu(ItemView from, ViewItem i, Point at)
        {
            if (i != null)
            {
                Places.Place p = i.Tag as Places.Place; if (p == null) { FileItems.Menu(from, i, at, delegate { foreach (ViewItem s in from.Selection) Open(s); }); return; }
                ContextMenuStrip c = Ui.Menu(); Ui.Item(c.Items, "Open", "open", delegate { Open(i); }).Font = Theme.Bold;
                if (p.Id == "Recycle") Ui.Item(c.Items, "Empty Recycle Bin", "delete", delegate { if (Msg.Confirm(this, "Empty Recycle Bin", "Permanently delete everything in the Recycle Bin? This can't be undone.", "Empty bin", true)) FileOps.Background(delegate { Native.SHEmptyRecycleBin(IntPtr.Zero, null, 7); }); }).Enabled = binFull;
                if (p.Id == "Computer") { Ui.Item(c.Items, "Manage", "props", delegate { Shell.Start(this, "compmgmt.msc", "/s", null, null); }); Ui.Item(c.Items, "System properties", "props", delegate { Shell.Tool("/control system"); }); }
                if (p.Id == "Computer" || p.Id == "Network") { Ui.Sep(c.Items); Ui.Item(c.Items, "Map network drive...", "drive-net", delegate { Native.WNetConnectionDialog(Handle, 1); }); Ui.Item(c.Items, "Disconnect network drive...", "eject", delegate { Native.WNetDisconnectDialog(Handle, 1); }); }
                Ui.Sep(c.Items); Ui.Item(c.Items, "Remove from desktop", "close", delegate { List<string> l = Settings.List(Settings.DesktopSystemIcons); l.RemoveAll(delegate(string s) { return Util.Same(s, p.Id); }); Settings.DesktopSystemIcons = Settings.Join(l); Settings.Save(); });
                if (i.Path.StartsWith("::") || i.IsDir) Ui.Item(c.Items, "All Windows options...", "more", delegate { NativeMenu.Show(this, new string[] { i.Path }, at); });
                c.Show(at); return;
            }
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; ToolStripMenuItem vw = Ui.Item(t, "View", "grid", null); vw.DropDown.Renderer = m.Renderer;
            foreach (int sz in new int[] { 32, 48, 72, 96 }) { int z = sz; Ui.Check(vw.DropDownItems, sz == 32 ? "Small icons" : sz == 48 ? "Medium icons" : sz == 72 ? "Large icons" : "Extra large icons", Settings.DesktopIconSize == sz, delegate { Settings.DesktopIconSize = z; saved.Clear(); Settings.Save(); }); }
            Ui.Sep(vw.DropDownItems); Ui.Check(vw.DropDownItems, "Align to grid", Settings.SnapToGrid, delegate { Settings.SnapToGrid = !Settings.SnapToGrid; Settings.Save(); }); Ui.Check(vw.DropDownItems, "Show desktop icons", Settings.ShowDesktopIcons, delegate { Settings.ShowDesktopIcons = !Settings.ShowDesktopIcons; Settings.Save(); }); if (notes.Count > 0) Ui.Check(vw.DropDownItems, "Show sticky notes", Settings.ShowNotes, delegate { Settings.ShowNotes = !Settings.ShowNotes; Settings.Save(); }); if (web.Count > 0 || !Settings.ShowWebItems) Ui.Check(vw.DropDownItems, "Show web pages", Settings.ShowWebItems, delegate { Settings.ShowWebItems = !Settings.ShowWebItems; Settings.Save(); });
            ToolStripMenuItem so = Ui.Item(t, "Arrange by", "details", null); so.DropDown.Renderer = m.Renderer; for (int k = 0; k < 4; k++) { int c = k; Ui.Item(so.DropDownItems, FileItems.Columns[k], null, delegate { AutoArrange(c); }); }
            Ui.Item(t, "Refresh", "refresh", delegate { Reload(); web.Refresh(); }); Ui.Sep(t); Ui.Item(t, "Paste", "paste", delegate { FileOps.Paste(this, Places.DesktopDir); }).Enabled = FileOps.CanPaste();
            Ui.Item(t, "New sticky note", "note", delegate { notes.Add(at, null); }); Ui.Item(t, "New web page...", "internet", delegate { Point w = PointToClient(at); Shell.Tool("/webitem new " + w.X + " " + w.Y); }); ToolStripMenuItem fe = Ui.Item(t, "Fences", "tiles", null); fe.DropDown.Renderer = m.Renderer; Rectangle spot = new Rectangle(PointToClient(at), new Size(320, 240)); Rectangle wa = RectangleToClient(Screen.FromPoint(at).WorkingArea); spot.X = Math.Max(wa.X, Math.Min(spot.X, wa.Right - spot.Width - 8)); spot.Y = Math.Max(wa.Y, Math.Min(spot.Y, wa.Bottom - spot.Height - 8));
            Ui.Item(fe.DropDownItems, "New fence", "add", delegate { NewFence(spot, null); }); Ui.Item(fe.DropDownItems, "New fence that shows a folder...", "folder", delegate { NewPortal(spot); }); Ui.Item(fe.DropDownItems, "Sort icons into fences", "tree", delegate { fences.Organise(new List<ViewItem>(view.Items), Area); });
            if (fences.Count > 0) { Ui.Sep(fe.DropDownItems); Ui.Check(fe.DropDownItems, "Show fences", Settings.ShowFences, delegate { Settings.ShowFences = !Settings.ShowFences; fences.Away = false; Settings.Save(); }); Ui.Item(fe.DropDownItems, "Remove all fences...", "delete", delegate { if (Msg.Confirm(this, "Remove all fences", "Remove every fence? The icons go back to the desktop, and no files are deleted.", "Remove", true)) fences.RemoveAll(); }); }
            FileItems.NewMenu(t, view, Places.DesktopDir, delegate(ViewItem n) { renameNext = n.Path; Reload(); });
            Ui.Sep(t); Ui.Item(t, "Display settings", "display", delegate { Shell.Tool("/control display"); }); Ui.Item(t, "Personalise", "palette", delegate { Shell.Tool("/control personalise"); }); m.Show(at);
        }
        public void SettingsChanged() { Fit(); fences.Changed(); Reload(); web.Changed(); notes.Changed(); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_WINDOWPOSCHANGING)
            {
                Native.WINDOWPOS w = (Native.WINDOWPOS)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(Native.WINDOWPOS)); w.hwndInsertAfter = Native.HWND_BOTTOM; w.flags &= ~Native.SWP_NOZORDER; System.Runtime.InteropServices.Marshal.StructureToPtr(w, m.LParam, false);
            }
            if (m.Msg == Native.WM_DISPLAYCHANGE || m.Msg == Native.WM_SETTINGCHANGE) { if (IsHandleCreated) BeginInvoke(new MethodInvoker(SettingsChanged)); }
            if (m.Msg == Native.WM_CLOSE) return; // Alt+F4 on the desktop is handled as "turn off" by the shell, never as a close
            if (m.Msg == Native.WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == 0xF060) { Shell.Tool("/power off"); return; }
            base.WndProc(ref m);
        }
    }
}
