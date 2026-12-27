using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Reads and writes text files without changing their encoding or line endings.</summary>
    internal static class TextFile
    {
        public static readonly string[] Names = { "ANSI", "UTF-8", "UTF-8 with BOM", "UTF-16 LE", "UTF-16 BE" };
        static Encoding Of(int k) { switch (k) { case 1: return new UTF8Encoding(false); case 2: return new UTF8Encoding(true); case 3: return new UnicodeEncoding(false, true); case 4: return new UnicodeEncoding(true, true); default: return Encoding.Default; } }
        public static string Read(string f, out int enc, out string eol)
        {
            byte[] b; using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b = new byte[s.Length]; int at = 0, n; while (at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0) at += n; }
            int skip = 0; if (b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { enc = 2; skip = 3; } else if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) { enc = 3; skip = 2; } else if (b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF) { enc = 4; skip = 2; } else enc = Guess(b);
            string t = Of(enc).GetString(b, skip, b.Length - skip); int lf = t.IndexOf('\n'); eol = lf < 0 ? (t.IndexOf('\r') >= 0 ? "\r" : "\r\n") : lf > 0 && t[lf - 1] == '\r' ? "\r\n" : "\n"; return t.Replace("\r\n", "\n").Replace('\r', '\n');
        }
        static int Guess(byte[] b)
        {
            int n = Math.Min(b.Length, 1 << 16), odd = 0, wide = 0; for (int i = 1; i < n; i += 2) if (b[i] == 0) odd++; if (n > 3 && odd > n / 4) return 3;
            for (int i = 0; i < b.Length; i++) { if (b[i] < 0x80) continue; int more = b[i] >= 0xC2 && b[i] < 0xE0 ? 1 : b[i] >= 0xE0 && b[i] < 0xF0 ? 2 : b[i] >= 0xF0 && b[i] < 0xF5 ? 3 : 0; if (more == 0 || i + more >= b.Length) return 0; while (more-- > 0) if ((b[++i] & 0xC0) != 0x80) return 0; wide++; } return wide > 0 ? 1 : 0;
        }
        public static bool Fits(string t, int enc) { return enc != 0 || Encoding.Default.GetString(Encoding.Default.GetBytes(t)) == t; }
        /// <summary>Writes beside the file first, so running out of space can't leave half a file behind.</summary>
        public static void Write(string f, string text, int enc, string eol)
        {
            Encoding e = Of(enc); byte[] head = e.GetPreamble(), body = e.GetBytes(eol == "\n" ? text : text.Replace("\n", eol)); if (enc == 0) head = new byte[0]; string dir = Path.GetDirectoryName(f), tmp = Path.Combine(dir, "~" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            if (!File.Exists(f)) { using (FileStream s = File.Create(f)) { s.Write(head, 0, head.Length); s.Write(body, 0, body.Length); } return; }
            if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) throw new UnauthorizedAccessException("This file is read-only. Use Save as to keep your changes in another file.");
            bool side = true; try { using (FileStream s = File.Create(tmp)) { s.Write(head, 0, head.Length); s.Write(body, 0, body.Length); } } catch (UnauthorizedAccessException) { side = false; } // a folder may allow changing a file but not adding one
            if (!side) { using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Write)) { s.Write(head, 0, head.Length); s.Write(body, 0, body.Length); s.SetLength(head.Length + body.Length); } return; }
            try { using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Write)) { s.Write(head, 0, head.Length); s.Write(body, 0, body.Length); s.SetLength(head.Length + body.Length); } } finally { File.Delete(tmp); } // the same file is kept, with its permissions and dates
        }
    }

    /// <summary>A plain text box with many steps of undo.</summary>
    internal class PlainBox : RichTextBox
    {
        public PlainBox() { BorderStyle = BorderStyle.None; AcceptsTab = true; DetectUrls = false; HideSelection = false; ScrollBars = RichTextBoxScrollBars.Both; ShortcutsEnabled = true; AllowDrop = true; MaxLength = int.MaxValue; }
        protected override void OnHandleCreated(EventArgs e) { string t = Text; if (TextLength > 0) base.Text = ""; Native.SendMessage(Handle, 0x459, new IntPtr(1 | 8), IntPtr.Zero); base.OnHandleCreated(e); if (t.Length > 0) base.Text = t; Indent(); } // plain text, many undo steps
        public void Indent() { if (IsHandleCreated) SelectionIndent = 0; }
        public int Line { get { return GetLineFromCharIndex(SelectionStart); } }
    }

    internal class NotepadWindow : ChromeForm
    {
        class Doc { public PlainBox Box; public string File = "", Eol = "\r\n"; public int Enc; public bool Dirty, Loading; public Rectangle Tab, X; public string Name { get { return File.Length > 0 ? Path.GetFileName(File) : "Untitled"; } } }
        class TabStrip : Paintable
        {
            readonly NotepadWindow w; Doc over; bool onX, onAdd; Rectangle add; public TabStrip(NotepadWindow n) { w = n; Dock = DockStyle.Top; Height = 36; }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; int x = 4, each = Math.Max(60, Math.Min(200, (Width - 50) / Math.Max(1, w.docs.Count))); foreach (Doc d in w.docs)
                {
                    d.Tab = new Rectangle(x, 3, each - 4, 30); d.X = new Rectangle(d.Tab.Right - 26, 8, 20, 20); x += each; bool on = d == w.cur; if (on || d == over) Theme.Fill(g, on ? Theme.Card : Theme.Hover, d.Tab, Theme.Radius(7)); if (on) { Theme.Stroke(g, Theme.CardLine, d.Tab, Theme.Radius(7)); Theme.Fill(g, Theme.Accent, new Rectangle(d.Tab.X + 10, d.Tab.Bottom - 3, d.Tab.Width - 20, 2), 1); }
                    Theme.Draw(g, d.Name, on ? Theme.Bold : Theme.Font, new Rectangle(d.Tab.X + 10, d.Tab.Y, d.Tab.Width - 40, d.Tab.Height), on ? Theme.Text : Theme.Sub, Theme.Left); bool h = d == over && onX; if (h) Theme.Fill(g, Theme.Press, d.X, 5); if (d.Dirty && !h) Theme.Fill(g, Theme.Sub, new Rectangle(d.X.X + 6, d.X.Y + 6, 8, 8), 4); else if (on || d == over) Ico.DrawGlyph(g, "close", d.X, 11, Theme.Sub);
                }
                add = new Rectangle(x + 2, 5, 28, 26); if (onAdd) Theme.Fill(g, Theme.Hover, add, Theme.Radius(6)); Ico.DrawGlyph(g, "add", add, 14, Theme.Text);
            }
            protected override void OnMouseMove(MouseEventArgs e) { Doc o = w.docs.Find(delegate(Doc d) { return d.Tab.Contains(e.Location); }); bool x = o != null && o.X.Contains(e.Location), a = add.Contains(e.Location); if (o != over || x != onX || a != onAdd) { over = o; onX = x; onAdd = a; Invalidate(); } base.OnMouseMove(e); }
            protected override void OnMouseLeave(EventArgs e) { over = null; onAdd = false; base.OnMouseLeave(e); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (add.Contains(e.Location)) w.New(); else if (over != null) { if (e.Button == MouseButtons.Middle || onX) w.Shut(over); else w.Show(over); } }
        }
        readonly List<Doc> docs = new List<Doc>(); Doc cur; readonly TabStrip tabs; readonly Panel bar = new GlassPanel(), host = new Panel(), findBar = new GlassPanel(); readonly TextLabel where = new TextLabel(""); readonly FlatButton enc, zoom, eol; readonly Panel foot = new GlassPanel(); readonly TextField what = new TextField("Find", "search"), with = new TextField("Replace with", null); readonly Toggle match = new Toggle(false); readonly TextLabel found = new TextLabel(""); readonly FlatButton one, every; bool replacing; PageSettings page = new PageSettings();
        const string Types = "Text Documents (*.txt)|*.txt|All Files|*.*";

        public NotepadWindow(string file, bool print)
        {
            Text = "Notepad"; SetIcon("notepad"); Size = new Size(760, 540); MinimumSize = new Size(420, 260); AllowDrop = true; tabs = new TabStrip(this); bar.Dock = DockStyle.Top; bar.Height = 36; host.Dock = DockStyle.Fill; host.Padding = new Padding(8, 6, 2, 2); findBar.Dock = DockStyle.Top; findBar.Height = 42; findBar.Visible = false; foot.Dock = DockStyle.Bottom; foot.Height = 28; foot.Visible = Settings.PadStatus;
            int x = 6; foreach (string s in new string[] { "File", "Edit", "View" }) { string n = s; FlatButton b = new FlatButton(s, null, null); b.Quiet = true; b.Location = new Point(x, 3); x += b.Width + 2; b.Click += delegate { Open(n, b); }; bar.Controls.Add(b); }
            enc = new FlatButton("ANSI", null, delegate { Encodings(); }); eol = new FlatButton("Windows (CRLF)", null, delegate { Endings(); }); zoom = new FlatButton("100%", null, delegate { Zoom(1f); }); foreach (FlatButton b in new FlatButton[] { enc, eol, zoom }) { b.Quiet = true; b.Height = 24; foot.Controls.Add(b); } where.Muted = true; foot.Controls.Add(where); foot.Resize += delegate { Feet(); };
            FlatButton up = new FlatButton("", "uparrow", delegate { Find(false); }), dn = new FlatButton("", "down", delegate { Find(true); }), cl = new FlatButton("", "close", delegate { Finder(false, false); }); one = new FlatButton("Replace", null, delegate { ReplaceOne(); }); every = new FlatButton("Replace all", null, delegate { ReplaceAll(); }); TextLabel mc = new TextLabel("Match case");
            findBar.Controls.AddRange(new Control[] { what, up, dn, match, mc, found, cl, with, one, every }); findBar.Resize += delegate { int w = findBar.ClientSize.Width; what.SetBounds(8, 6, 220, 30); up.SetBounds(232, 6, 30, 30); dn.SetBounds(264, 6, 30, 30); match.Location = new Point(306, 10); mc.SetBounds(356, 13, 74, 20); found.SetBounds(434, 13, Math.Max(10, w - 480), 20); cl.SetBounds(w - 38, 6, 30, 30); with.SetBounds(8, 42, 220, 30); one.Location = new Point(232, 42); every.Location = new Point(one.Right + 6, 42); }; found.Muted = true;
            what.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Find(!e.Shift); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Finder(false, false); } }; with.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ReplaceOne(); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Finder(false, false); } };
            int ti = 0; foreach (Control c in new Control[] { what, with, one, every, up, dn, match, cl }) c.TabIndex = ti++; Controls.AddRange(new Control[] { host, findBar, bar, tabs, foot }); Ui.Restyle(this); Face(); foreach (Control c in new Control[] { bar, findBar, foot }) c.BackColor = Theme.Back; New();
            DragEnter += Entering; DragDrop += Dropped; if (file.Length > 0) Load(file, true); Shown += delegate { Feet(); Native.ForceForeground(Handle); if (cur != null) cur.Box.Focus(); if (print) { Print(false); Close(); } };
        }
        static void Entering(object o, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : e.Data.GetDataPresent(DataFormats.UnicodeText) ? e.AllowedEffect & (DragDropEffects.Move | DragDropEffects.Copy) : DragDropEffects.None; }
        void Dropped(object o, DragEventArgs e) { string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; foreach (string s in f) if (File.Exists(s)) Load(s, false); }
        Font Letter() { try { return new Font(Settings.PadFont, Settings.PadSize, (FontStyle)Settings.PadStyle); } catch (ArgumentException) { return new Font("Lucida Console", 10); } }
        void Face() { host.BackColor = Theme.Surface; foreach (Doc d in docs) { d.Box.BackColor = Theme.Surface; d.Box.ForeColor = Theme.Text; Font f = Letter(); if (!f.Equals(d.Box.Font)) { bool l = d.Loading; d.Loading = true; d.Box.Font = f; d.Loading = l; } } }
        public override void OnTheme() { base.OnTheme(); if (tabs == null) return; Face(); foreach (Control c in new Control[] { bar, findBar, foot }) c.BackColor = Theme.Back; }

        // ---- documents ----
        void New()
        {
            Doc d = new Doc(); PlainBox b = d.Box = new PlainBox(); b.Dock = DockStyle.Fill; b.WordWrap = Settings.PadWrap; b.Font = Letter(); b.BackColor = Theme.Surface; b.ForeColor = Theme.Text; b.TextChanged += delegate { if (d.Loading || d.Dirty) return; d.Dirty = true; tabs.Invalidate(); Caption(); }; b.SelectionChanged += delegate { if (d == cur) Feet(); }; b.DragEnter += Entering; b.DragDrop += Dropped; b.MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Right) EditMenu(b, e.Location); };
            docs.Add(d); host.Controls.Add(b); Show(d);
        }
        void Show(Doc d) { cur = d; d.Box.Visible = true; d.Box.BringToFront(); foreach (Doc o in docs) if (o != d) o.Box.Visible = false; d.Box.Focus(); tabs.Invalidate(); Caption(); Feet(); found.Text = ""; }
        void Caption() { Text = (cur.Dirty ? "*" : "") + cur.Name + " - Notepad"; }
        bool Shut(Doc d)
        {
            if (d.Dirty && (d.File.Length > 0 || d.Box.TextLength > 0)) { Show(d); int r = Keep.Ask(this, d.Name); if (r == 0 || r == 1 && !Save(d, false)) return false; }
            int k = docs.IndexOf(d); docs.Remove(d); host.Controls.Remove(d.Box); d.Box.Dispose(); if (docs.Count == 0) { if (!closing) { closing = true; Close(); } } else if (d == cur) Show(docs[Math.Min(k, docs.Count - 1)]); else tabs.Invalidate(); return true;
        }
        bool closing;
        protected override void OnFormClosing(FormClosingEventArgs e) { if (!closing) { closing = true; while (docs.Count > 0) if (!Shut(cur)) { e.Cancel = true; closing = false; break; } } base.OnFormClosing(e); }
        new void Load(string f, bool create)
        {
            try { f = Path.GetFullPath(f); } catch (ArgumentException) { Msg.Show(this, "Notepad", "\"" + f + "\" isn't a file name Windows can use.", "error"); return; } catch (NotSupportedException) { Msg.Show(this, "Notepad", "\"" + f + "\" isn't a file name Windows can use.", "error"); return; }
            if (!File.Exists(f) && File.Exists(f + ".txt")) f += ".txt"; Doc o = docs.Find(delegate(Doc k) { return Util.Same(k.File, f); }); if (o != null) { Show(o); return; }
            if (!File.Exists(f)) { if (!create || !Msg.Confirm(this, "Notepad", "There is no file called " + Path.GetFileName(f) + " yet. Create it?", "Create", false)) return; if (Path.GetExtension(f).Length == 0) f += ".txt"; try { File.Create(f).Close(); } catch (IOException e) { Msg.Show(this, "Notepad", e.Message, "error"); return; } catch (UnauthorizedAccessException e) { Msg.Show(this, "Notepad", e.Message, "error"); return; } }
            int en; string eo, t; Cursor = Cursors.WaitCursor; try { t = TextFile.Read(f, out en, out eo); } catch (IOException e) { Msg.Show(this, "Notepad", e.Message, "error"); return; } catch (UnauthorizedAccessException e) { Msg.Show(this, "Notepad", e.Message, "error"); return; } catch (OutOfMemoryException) { Msg.Show(this, "Notepad", "This file is too big to open here.", "error"); return; } finally { Cursor = Cursors.Default; }
            if (cur.Dirty || cur.File.Length > 0 || cur.Box.TextLength > 0) New(); Doc d = cur; d.File = f; d.Enc = en; d.Eol = eo; d.Loading = true; d.Box.Text = t.Replace("\0", " "); if (t.StartsWith(".LOG\n") || t == ".LOG") { d.Loading = false; d.Box.Select(d.Box.TextLength, 0); d.Box.SelectedText = "\n" + DateTime.Now.ToString("t") + " " + DateTime.Now.ToString("d") + "\n"; } else d.Box.Select(0, 0); d.Loading = false; d.Box.ClearUndo(); if (!t.StartsWith(".LOG")) d.Dirty = false; Show(d);
        }
        bool Save(Doc d, bool ask)
        {
            string f = d.File; int en = d.Enc; if (ask || f.Length == 0) using (SaveFileDialog s = new SaveFileDialog()) { s.Filter = Types; s.DefaultExt = "txt"; s.FileName = f.Length > 0 ? Path.GetFileName(f) : "*.txt"; if (f.Length > 0) s.InitialDirectory = Path.GetDirectoryName(f); if (s.ShowDialog(this) != DialogResult.OK) return false; f = s.FileName; }
            string t = d.Box.Text; if (!TextFile.Fits(t, en)) { if (!Msg.Confirm(this, "Save as UTF-8?", "Some characters can't be saved as ANSI and would turn into question marks. UTF-8 keeps them all.", "Use UTF-8", false)) return false; en = 2; }
            try { TextFile.Write(f, t, en, d.Eol); } catch (IOException e) { Msg.Show(this, "Couldn't save", e.Message, "error"); return false; } catch (UnauthorizedAccessException e) { Msg.Show(this, "Couldn't save", e.Message, "error"); return false; }
            d.File = f; d.Enc = en; d.Dirty = false; tabs.Invalidate(); Caption(); Feet(); return true;
        }

        // ---- menus ----
        ToolStripMenuItem Key(ToolStripItemCollection t, string s, string glyph, string key, MethodInvoker go) { ToolStripMenuItem i = Ui.Item(t, s, glyph, go); i.ShortcutKeyDisplayString = key; return i; }
        void Open(string n, Control at)
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; PlainBox b = cur.Box; if (n == "Edit") { EditItems(t, b); }
            else if (n == "File")
            {
                Key(t, "New tab", "add", "Ctrl+N", New); Key(t, "New window", "open", "Ctrl+Shift+N", delegate { Shell.Tool("/notepad"); }); Key(t, "Open...", "folder", "Ctrl+O", Browse); Ui.Sep(t); Key(t, "Save", "save", "Ctrl+S", delegate { Save(cur, false); }); Key(t, "Save as...", null, "Ctrl+Shift+S", delegate { Save(cur, true); }); Ui.Sep(t); Ui.Item(t, "Page setup...", null, delegate { try { using (PageSetupDialog d = new PageSetupDialog()) { d.PageSettings = page; d.ShowDialog(this); } } catch (InvalidPrinterException) { Msg.Show(this, "Page setup", "Add a printer first.", "printers"); } }); Key(t, "Print...", "print", "Ctrl+P", delegate { Print(true); }); Ui.Sep(t); Key(t, "Close tab", "close", "Ctrl+W", delegate { Shut(cur); }); Ui.Item(t, "Exit", null, Close);
            }
            else
            {
                Ui.Check(t, "Word wrap", Settings.PadWrap, delegate { Settings.PadWrap = !Settings.PadWrap; Settings.Save(); foreach (Doc d in docs) { bool l = d.Loading; d.Loading = true; d.Box.WordWrap = Settings.PadWrap; d.Loading = l; } }); Ui.Item(t, "Font...", "fonts", delegate { using (FontDialog d = new FontDialog()) { d.Font = Letter(); d.AllowVerticalFonts = false; d.ShowEffects = false; if (d.ShowDialog(this) != DialogResult.OK) return; Settings.PadFont = d.Font.Name; Settings.PadSize = (int)Math.Round(d.Font.SizeInPoints); Settings.PadStyle = (int)d.Font.Style; Settings.Save(); Face(); } });
                Ui.Sep(t); Key(t, "Zoom in", "add", "Ctrl+Plus", delegate { Zoom(b.ZoomFactor + .1f); }); Key(t, "Zoom out", "min", "Ctrl+Minus", delegate { Zoom(b.ZoomFactor - .1f); }); Key(t, "Normal size", null, "Ctrl+0", delegate { Zoom(1f); }); Ui.Sep(t); Ui.Check(t, "Status bar", Settings.PadStatus, delegate { Settings.PadStatus = foot.Visible = !foot.Visible; Settings.Save(); }); Ui.Sep(t); Ui.Item(t, "Windows' own Notepad", "open", delegate { if (cur.Dirty && !Save(cur, false)) return; WinApps.Original(this, "notepad.exe", cur.File); });
            }
            m.Show(at, 0, at.Height + 2);
        }
        void EditItems(ToolStripItemCollection t, PlainBox b)
        {
            bool sel = b.SelectionLength > 0; Key(t, "Undo", "undo", "Ctrl+Z", delegate { b.Undo(); }).Enabled = b.CanUndo; Key(t, "Redo", null, "Ctrl+Y", delegate { b.Redo(); }).Enabled = b.CanRedo; Ui.Sep(t); Key(t, "Cut", "cut", "Ctrl+X", delegate { b.Cut(); }).Enabled = sel; Key(t, "Copy", "copy", "Ctrl+C", delegate { b.Copy(); }).Enabled = sel; Key(t, "Paste", "paste", "Ctrl+V", delegate { Paste(); }).Enabled = Clipboard.ContainsText(); Key(t, "Delete", "delete", "Del", delegate { b.SelectedText = ""; }).Enabled = sel; Ui.Sep(t);
            Key(t, "Find...", "search", "Ctrl+F", delegate { Finder(true, false); }); Key(t, "Find next", null, "F3", delegate { Find(true); }).Enabled = what.Text.Length > 0; Key(t, "Replace...", "rename", "Ctrl+H", delegate { Finder(true, true); }); Key(t, "Go to line...", null, "Ctrl+G", GoTo); Ui.Sep(t); Key(t, "Select all", null, "Ctrl+A", delegate { b.SelectAll(); }); Key(t, "Time and date", "clock", "F5", Stamp);
        }
        void EditMenu(PlainBox b, Point at) { ContextMenuStrip m = Ui.Menu(); EditItems(m.Items, b); m.Show(b, at); }
        void Browse() { using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = Types; d.Multiselect = true; if (cur.File.Length > 0) d.InitialDirectory = Path.GetDirectoryName(cur.File); if (d.ShowDialog(this) == DialogResult.OK) foreach (string f in d.FileNames) Load(f, false); } }
        void Paste() { cur.Box.Paste(DataFormats.GetFormat(DataFormats.UnicodeText)); }
        void Stamp() { cur.Box.SelectedText = DateTime.Now.ToString("t") + " " + DateTime.Now.ToString("d"); }
        void Zoom(float z) { cur.Box.ZoomFactor = Math.Max(.5f, Math.Min(5f, z)); Feet(); }
        void GoTo() { string s = Prompt.Ask(this, "Go to line", "Line number", (Row(cur.Box, cur.Box.SelectionStart) + 1).ToString(), "Go"); int n; if (s == null || !int.TryParse(s, out n)) return; string t = cur.Box.Text; int at = 0; for (int k = 1; k < n; k++) { int e = t.IndexOf('\n', at); if (e < 0) break; at = e + 1; } cur.Box.Select(at, 0); cur.Box.ScrollToCaret(); cur.Box.Focus(); }
        static int Row(PlainBox b, int at) { int n = 0; string t = b.Text; for (int k = 0; k < at && k < t.Length; k++) if (t[k] == '\n') n++; return n; }
        void Encodings() { ContextMenuStrip m = Ui.Menu(); for (int i = 0; i < TextFile.Names.Length; i++) { int k = i; Ui.Check(m.Items, "Save as " + TextFile.Names[i], cur.Enc == i, delegate { if (cur.Enc == k) return; cur.Enc = k; Touch(); }); } m.Show(enc, new Point(0, -m.PreferredSize.Height - 2)); }
        void Endings() { ContextMenuStrip m = Ui.Menu(); foreach (string s in new string[] { "Windows (CRLF)|\r\n", "Unix (LF)|\n", "Old Mac (CR)|\r" }) { string[] f = s.Split('|'); Ui.Check(m.Items, f[0], cur.Eol == f[1], delegate { if (cur.Eol == f[1]) return; cur.Eol = f[1]; Touch(); }); } m.Show(eol, new Point(0, -m.PreferredSize.Height - 2)); }
        void Touch() { cur.Dirty = true; tabs.Invalidate(); Caption(); Feet(); }
        readonly Timer calm = new Timer();
        void Feet()
        {
            if (cur == null || !foot.Visible) return; if (calm.Tag == null) { calm.Tag = calm; calm.Interval = 250; calm.Tick += delegate { calm.Stop(); Feet2(); }; } calm.Stop(); calm.Start(); // counting lines on every key would slow down big files, and reading the text splits up undo
        }
        void Feet2()
        {
            if (cur == null || IsDisposed || docs.Count == 0) return; PlainBox b = cur.Box; int at = b.SelectionStart; string t = b.Text; int ln = 1, last = -1; for (int k = 0; k < at && k < t.Length; k++) if (t[k] == '\n') { ln++; last = k; }
            where.Text = "Ln " + ln + ", Col " + (at - last) + (b.SelectionLength > 0 ? "     " + b.SelectionLength + " selected" : "     " + t.Length + " characters"); int x = foot.ClientSize.Width - 6; foreach (FlatButton f in new FlatButton[] { enc, eol, zoom }) { f.Text = f == enc ? TextFile.Names[cur.Enc] : f == eol ? (cur.Eol == "\n" ? "Unix (LF)" : cur.Eol == "\r" ? "Old Mac (CR)" : "Windows (CRLF)") : Math.Round(b.ZoomFactor * 100) + "%"; f.Width = f.Measure(); x -= f.Width; f.Location = new Point(x, 2); } where.SetBounds(12, 4, Math.Max(10, x - 20), 20); foot.Invalidate(true);
        }

        // ---- find ----
        void Finder(bool on, bool replace)
        {
            replacing = replace; findBar.Visible = on; if (!on) { cur.Box.Focus(); return; } findBar.Height = replace ? 78 : 42; with.Visible = one.Visible = every.Visible = replace; found.Text = ""; if (cur.Box.SelectionLength > 0 && cur.Box.SelectionLength < 200 && cur.Box.SelectedText.IndexOf('\n') < 0) what.Text = cur.Box.SelectedText; what.Box.Focus(); what.Box.SelectAll();
        }
        StringComparison How { get { return match.Checked ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase; } }
        bool Find(bool down)
        {
            string q = what.Text; if (q.Length == 0) { Finder(true, replacing); return false; } PlainBox b = cur.Box; string t = b.Text; int at = b.SelectionStart, k; bool round = false;
            if (down) { int from = Math.Min(t.Length, at + b.SelectionLength); k = t.IndexOf(q, from, How); if (k < 0) { k = t.IndexOf(q, How); round = true; } } else { k = at > 0 ? t.LastIndexOf(q, at - 1, How) : -1; if (k < 0) { k = t.LastIndexOf(q, How); round = true; } }
            if (k < 0) { found.Text = "Not found"; return false; } b.Select(k, q.Length); b.ScrollToCaret(); found.Text = round ? (down ? "Continued from the top" : "Continued from the end") : ""; return true;
        }
        void ReplaceOne() { PlainBox b = cur.Box; if (what.Text.Length > 0 && string.Equals(b.SelectedText, what.Text, How)) b.SelectedText = with.Text; Find(true); }
        void ReplaceAll()
        {
            string q = what.Text, t = cur.Box.Text; if (q.Length == 0) return; StringBuilder s = new StringBuilder(); int at = 0, k, n = 0; while ((k = t.IndexOf(q, at, How)) >= 0) { s.Append(t, at, k - at); s.Append(with.Text); at = k + q.Length; n++; } if (n > 0) { s.Append(t, at, t.Length - at); cur.Box.SelectAll(); cur.Box.SelectedText = s.ToString(); cur.Box.Select(0, 0); } found.Text = n == 1 ? "1 replaced" : n + " replaced"; // one undo step
        }

        // ---- printing ----
        void Print(bool ask)
        {
            string left = cur.Box.Text; int no = 1; Font f = Letter(); using (PrintDocument d = new PrintDocument())
            {
                d.DocumentName = cur.Name; d.DefaultPageSettings = page; d.PrintPage += delegate(object o, PrintPageEventArgs e)
                {
                    int used, lines; RectangleF r = e.MarginBounds; using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic)) { sf.FormatFlags |= StringFormatFlags.LineLimit; sf.Trimming = StringTrimming.Word; sf.SetTabStops(0, new float[] { f.SizeInPoints * 5 }); e.Graphics.MeasureString(left, f, r.Size, sf, out used, out lines); e.Graphics.DrawString(left.Substring(0, used), f, Brushes.Black, r, sf); using (StringFormat c = new StringFormat()) { c.Alignment = StringAlignment.Center; e.Graphics.DrawString(cur.Name, f, Brushes.Black, new RectangleF(r.X, r.Y - 50, r.Width, 40), c); e.Graphics.DrawString("Page " + no++, f, Brushes.Black, new RectangleF(r.X, r.Bottom + 20, r.Width, 40), c); } } left = left.Substring(used); e.HasMorePages = used > 0 && left.Length > 0;
                };
                try { if (ask) using (PrintDialog p = new PrintDialog()) { p.Document = d; if (p.ShowDialog(this) != DialogResult.OK) return; } d.Print(); } catch (InvalidPrinterException) { Msg.Show(this, "Print", "Add a printer first.", "printers"); } catch (System.ComponentModel.Win32Exception e) { Msg.Show(this, "Print", e.Message, "error"); }
            }
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            switch (k)
            {
                case Keys.Control | Keys.N: case Keys.Control | Keys.T: New(); return true; case Keys.Control | Keys.Shift | Keys.N: Shell.Tool("/notepad"); return true; case Keys.Control | Keys.O: Browse(); return true; case Keys.Control | Keys.S: Save(cur, false); return true; case Keys.Control | Keys.Shift | Keys.S: Save(cur, true); return true; case Keys.Control | Keys.P: Print(true); return true; case Keys.Control | Keys.W: Shut(cur); return true;
                case Keys.Control | Keys.F: Finder(true, false); return true; case Keys.Control | Keys.H: Finder(true, true); return true; case Keys.F3: Find(true); return true; case Keys.Shift | Keys.F3: Find(false); return true; case Keys.Control | Keys.G: GoTo(); return true; case Keys.F5: Stamp(); return true; case Keys.Control | Keys.Tab: Show(docs[(docs.IndexOf(cur) + 1) % docs.Count]); return true; case Keys.Control | Keys.Shift | Keys.Tab: Show(docs[(docs.IndexOf(cur) + docs.Count - 1) % docs.Count]); return true;
                case Keys.Control | Keys.Oemplus: case Keys.Control | Keys.Add: Zoom(cur.Box.ZoomFactor + .1f); return true; case Keys.Control | Keys.OemMinus: case Keys.Control | Keys.Subtract: Zoom(cur.Box.ZoomFactor - .1f); return true; case Keys.Control | Keys.D0: Zoom(1f); return true;
                case Keys.Control | Keys.V: case Keys.Shift | Keys.Insert: if (cur.Box.Focused) { Paste(); return true; } break; case Keys.Control | Keys.L: case Keys.Control | Keys.E: case Keys.Control | Keys.R: case Keys.Control | Keys.J: case Keys.Control | Keys.D1: case Keys.Control | Keys.D2: case Keys.Control | Keys.D5: return true; // rich text keys that plain text has no use for
                case Keys.Escape: if (findBar.Visible) { Finder(false, false); return true; } break;
            }
            return base.ProcessCmdKey(ref m, k);
        }
        protected override void Dispose(bool d) { if (d) calm.Dispose(); base.Dispose(d); }

        class Keep : ChromeForm
        {
            Keep(string n)
            {
                Text = "Notepad"; Resizable = ShowMin = ShowInTaskbar = false; SetIcon("notepad"); ClientSize = new Size(420, 150); StartPosition = FormStartPosition.CenterParent; TextLabel l = new TextLabel("Save your changes to " + n + "?"); l.SetBounds(24, TitleH + 14, 372, 40); FlatButton s = new FlatButton("Save", null, null), d = new FlatButton("Don't save", null, null), c = new FlatButton("Cancel", null, null); s.Primary = true; s.DialogResult = DialogResult.Yes; d.DialogResult = DialogResult.No; c.DialogResult = DialogResult.Cancel;
                s.SetBounds(102, 106, 94, 30); d.SetBounds(202, 106, 94, 30); c.SetBounds(302, 106, 94, 30); Controls.AddRange(new Control[] { l, s, d, c }); AcceptButton = s; CancelButton = c; ActiveControl = s;
            }
            public static int Ask(Form o, string n) { using (Keep k = new Keep(n)) { DialogResult r = k.ShowDialog(o); return r == DialogResult.Yes ? 1 : r == DialogResult.No ? 2 : 0; } } // 0 cancel, 1 save, 2 discard
        }
    }
}
