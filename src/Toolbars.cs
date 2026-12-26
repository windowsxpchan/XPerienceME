using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>The Address toolbar: a box on the taskbar that opens folders, programs and web addresses.</summary>
    internal class AddressBar : TextField
    {
        readonly Taskbar bar; bool completes;
        public AddressBar(Taskbar b) : base("Address", "search")
        {
            bar = b; Pill = true; Box.MouseDown += delegate { Grab(); };
            Box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Text = ""; bar.Focus(); }
                if (e.KeyCode != Keys.Enter) return; e.SuppressKeyPress = true; string c = Text.Trim(); if (c.Length == 0) return; if (Shell.RunCommand(null, Shell.FromUrl(c), null)) { RunDialog.Remember(c); Text = ""; bar.Focus(); } else Box.SelectAll();
            };
        }
        /// <summary>The taskbar never takes the focus by itself, so the box has to ask for it.</summary>
        void Grab() { if (!Box.Focused || Native.GetForegroundWindow() != bar.Handle) { Native.ForceForeground(bar.Handle); Box.Focus(); Box.SelectAll(); } if (!completes) { completes = true; Native.SHAutoComplete(Box.Handle, 0x10000001 | 2); } }
        protected override void OnMouseDown(MouseEventArgs e) { Grab(); }
        protected override void OnPaintBackground(PaintEventArgs e) { bar.PaintBack(e.Graphics, Location, ClientRectangle); }
    }

    /// <summary>A folder shown as a menu whose subfolders open as further menus. Each level is read only when it opens.</summary>
    internal static class FolderMenu
    {
        const int Most = 200;
        public static ContextMenuStrip Build(string dir, Control host) { ContextMenuStrip m = Ui.Menu(); Fill(m.Items, dir, m.Renderer, host, null); m.MaximumSize = new Size(0, Util.Primary.Height - 80); return m; }
        static string Name(string f) { string n = Path.GetFileName(f), e = Path.GetExtension(f); if (Util.Same(e, ".lnk") || Util.Same(e, ".url") || !Settings.ShowExtensions && e.Length > 0) n = Path.GetFileNameWithoutExtension(f); if (n.Length > 60) n = n.Substring(0, 57) + "..."; return n.Replace("&", "&&"); }
        static bool Seen(string f) { try { FileAttributes a = File.GetAttributes(f); return ((a & FileAttributes.Hidden) == 0 || Settings.ShowHidden) && ((a & FileAttributes.System) == 0 || Settings.ShowSystemFiles || (a & FileAttributes.Directory) != 0); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// <param name="pick">What to do with a folder that is clicked, or null to list files too and open anything.</param>
        public static void Fill(ToolStripItemCollection t, string dir, ToolStripRenderer skin, Control host, Setter<string> pick)
        {
            string[] dirs, files; try { dirs = Directory.GetDirectories(dir); files = pick != null ? new string[0] : Directory.GetFiles(dir); } catch (IOException e) { Ui.Item(t, e.Message.Replace("&", "&&"), null, null).Enabled = false; return; } catch (UnauthorizedAccessException) { Ui.Item(t, "You don't have permission to open this folder", null, null).Enabled = false; return; }
            Array.Sort(dirs, StringComparer.CurrentCultureIgnoreCase); Array.Sort(files, StringComparer.CurrentCultureIgnoreCase); if (pick == null) { Ui.Item(t, "Open folder", "open", delegate { Shell.Explore(dir); }); Ui.Sep(t); } int n = 0;
            foreach (string s in dirs)
            {
                if (!Seen(s)) continue; if (n++ >= Most) break; string d = s; ToolStripMenuItem i = Ui.Item(t, Name(d), null, null); i.Image = Ico.Get(Ico.ForPath(d, true) ?? "folder", 16); if (pick != null) { i.Click += delegate { pick(d); }; continue; }
                i.DropDown.Renderer = skin; i.DropDown.MaximumSize = new Size(0, Util.Primary.Height - 80); i.DropDownItems.Add("..."); bool full = false; i.DropDownOpening += delegate { if (full) return; full = true; i.DropDownItems.Clear(); Fill(i.DropDownItems, d, skin, host, null); };
            }
            foreach (string s in files) { if (!Seen(s)) continue; if (n++ >= Most) break; string f = s; ToolStripMenuItem i = Ui.Item(t, Name(f), null, delegate { Shell.Open(null, f); }); i.Image = IconLoader.Request(f, false, 16, false, host, delegate(Image p) { if (!i.IsDisposed) i.Image = p; }); }
            if (n > Most) Ui.Item(t, "More...", "more", delegate { if (pick != null) pick(dir); else Shell.Explore(dir); }); if (n == 0) Ui.Item(t, "(Empty)", null, null).Enabled = false;
        }
        /// <summary>Puts shortcuts to dropped files in a folder. Existing shortcuts are copied.</summary>
        public static void Link(string[] files, string dir)
        {
            Directory.CreateDirectory(dir); foreach (string s in files) try { string x = Path.GetExtension(s); if (Util.Same(x, ".lnk") || Util.Same(x, ".url")) File.Copy(s, FileOps.Unique(dir, Path.GetFileNameWithoutExtension(s), x)); else Shell.CreateLink(FileOps.Unique(dir, Path.GetFileNameWithoutExtension(s), ".lnk"), s, "", ""); } catch (IOException e) { Log.Error("Toolbar", e); } catch (UnauthorizedAccessException e) { Log.Error("Toolbar", e); }
        }
    }

    /// <summary>The address box's resting face: each folder of the path is a button, and each arrow lists the folders inside.</summary>
    internal class CrumbBar : Paintable
    {
        class Crumb { public string Text, Target; public Rectangle R, Arrow; } readonly List<Crumb> crumbs = new List<Crumb>(); string path = "", title = ""; Crumb over; bool onArrow, menu; public event Setter<string> Go; public event MethodInvoker Edit;
        public CrumbBar() { Cursor = Cursors.Default; }
        public void Show(string p, string t)
        {
            path = p; title = t; crumbs.Clear(); over = null; Add("My Computer", Places.Computer);
            if (p.StartsWith("::")) { if (p != Places.Computer) { crumbs.Clear(); Add(t, p); } }
            else if (p.StartsWith("\\\\")) { crumbs.Clear(); string[] f = p.Trim('\\').Split('\\'); string at = "\\\\" + f[0]; Add(f[0], at); for (int i = 1; i < f.Length; i++) Add(f[i], at += "\\" + f[i]); }
            else { string at = ""; foreach (string f in p.TrimEnd('\\').Split('\\')) { at = at.Length == 0 ? f + "\\" : Path.Combine(at, f); Add(f, at); } }
            Invalidate();
        }
        void Add(string t, string p) { Crumb c = new Crumb(); c.Text = t; c.Target = p; crumbs.Add(c); }
        void Place()
        {
            int need = 0; int[] w = new int[crumbs.Count]; for (int i = 0; i < w.Length; i++) { w[i] = TextRenderer.MeasureText(crumbs[i].Text, Theme.Font).Width + 8; need += w[i] + 18; crumbs[i].R = crumbs[i].Arrow = Rectangle.Empty; }
            int first = 0, room = Width - 40; while (first < w.Length - 1 && need > room) need -= w[first++] + 18; int x = 6; for (int i = first; i < w.Length; i++) { int k = Math.Min(w[i], room - 18); crumbs[i].R = new Rectangle(x, 3, k, Height - 6); crumbs[i].Arrow = new Rectangle(x + k, 3, 18, Height - 6); x += k + 18; }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { base.OnPaintBackground(e); Theme.Fill(e.Graphics, Theme.Surface, ClientRectangle, Theme.Radius(6)); Theme.Stroke(e.Graphics, Theme.Border, ClientRectangle, Theme.Radius(6)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Place(); foreach (Crumb c in crumbs) { if (c.R.IsEmpty) continue; if (c == over) Theme.Fill(e.Graphics, Theme.Hover, onArrow ? c.Arrow : c.R, Theme.Radius(5)); Theme.Draw(e.Graphics, c.Text, Theme.Font, c.R, Theme.Text, Theme.Center); if (Opens(c)) Ico.DrawGlyph(e.Graphics, menu && c == over && onArrow ? "down" : "right", c.Arrow, 9, Theme.Sub); }
        }
        static bool Opens(Crumb c) { return !c.Target.StartsWith("::") || c.Target == Places.Computer; }
        protected override void OnMouseMove(MouseEventArgs e) { if (menu) return; Crumb c = crumbs.Find(delegate(Crumb k) { return k.R.Contains(e.Location) || Opens(k) && k.Arrow.Contains(e.Location); }); bool a = c != null && c.Arrow.Contains(e.Location); if (c != over || a != onArrow) { over = c; onArrow = a; Cursor = c == null ? Cursors.IBeam : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { if (!menu) over = null; base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (e.Button != MouseButtons.Left) return; Crumb c = over; if (c == null) { if (Edit != null) Edit(); return; } if (!onArrow) { if (Go != null) Go(c.Target); return; }
            ContextMenuStrip m = Ui.Menu(); m.MaximumSize = new Size(0, 420); Setter<string> go = delegate(string p) { if (Go != null) Go(p); };
            if (c.Target == Places.Computer) foreach (DriveInfo d in DriveInfo.GetDrives()) { string root = d.Name; Ui.Item(m.Items, root.TrimEnd('\\'), Ico.ForDrive(root), delegate { go(root); }); } else FolderMenu.Fill(m.Items, c.Target, m.Renderer, this, go);
            menu = true; m.Closed += delegate { menu = false; over = null; Invalidate(); }; Invalidate(); m.Show(this, c.Arrow.X, Height + 2);
        }
    }
}
