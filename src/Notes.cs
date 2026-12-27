using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>What a sticky note looks like and says.</summary>
    internal class NoteData
    {
        public Rectangle R = new Rectangle(0, 0, 240, 220); public string Text = "", Paper = "#FFE27A", Ink = "", Face = ""; public int Points = 11, Tint = 82; public bool Bold, Italic, Locked;
        /// <summary>One line: the look first, then the text with its line breaks escaped.</summary>
        public string Line() { return string.Join("\t", new string[] { "" + R.X, "" + R.Y, "" + R.Width, "" + R.Height, Paper, Ink, Face, "" + Points, "" + Tint, "" + Bold, "" + Italic, "" + Locked, Text.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n").Replace("\t", "\\t") }); }
        public static NoteData Parse(string s)
        {
            string[] f = s.TrimEnd('\r', '\n').Split('\t'); if (f.Length != 13) return null; NoteData n = new NoteData();
            try { n.R = new Rectangle(int.Parse(f[0]), int.Parse(f[1]), Math.Max(StickyNote.Least.Width, int.Parse(f[2])), Math.Max(StickyNote.Least.Height, int.Parse(f[3]))); n.Points = Util.Clamp(int.Parse(f[7]), 7, 72); n.Tint = Util.Clamp(int.Parse(f[8]), 10, 100); n.Bold = bool.Parse(f[9]); n.Italic = bool.Parse(f[10]); n.Locked = bool.Parse(f[11]); } catch (FormatException) { return null; } catch (OverflowException) { return null; }
            n.Paper = Theme.CleanHex(f[4]) ?? n.Paper; n.Ink = Theme.CleanHex(f[5]) ?? ""; n.Face = f[6]; StringBuilder t = new StringBuilder(); string x = f[12]; for (int i = 0; i < x.Length; i++) if (x[i] == '\\' && i + 1 < x.Length) { char c = x[++i]; t.Append(c == 'n' ? "\r\n" : c == 't' ? "\t" : c.ToString()); } else t.Append(x[i]); n.Text = t.ToString(); return n;
        }
        public Color Color { get { return Theme.Parse(Paper, Color.Khaki); } }
        public Color TextColor { get { return Ink.Length > 0 ? Theme.Parse(Ink, Color.Black) : Theme.On(Color); } }
        public Font Font() { string n = Face.Length > 0 && Theme.HasFont(Face) ? Face : Theme.Font.Name; foreach (FontStyle s in new FontStyle[] { (Bold ? FontStyle.Bold : 0) | (Italic ? FontStyle.Italic : 0), FontStyle.Regular, FontStyle.Bold, FontStyle.Italic }) try { return new Font(n, Points, s); } catch (ArgumentException) { } return new Font("Tahoma", Points); } // some fonts lack a regular style
        public void LookLike(NoteData o) { Paper = o.Paper; Ink = o.Ink; Face = o.Face; Points = o.Points; Tint = o.Tint; Bold = o.Bold; Italic = o.Italic; R.Size = o.R.Size; }
    }

    /// <summary>The notes on the desktop, kept in notes.txt.</summary>
    internal class Notes
    {
        readonly Control host; readonly List<StickyNote> all = new List<StickyNote>(); readonly System.Windows.Forms.Timer save = new System.Windows.Forms.Timer(); bool unread;
        public delegate Bitmap PaperOf(); public readonly PaperOf Paper;
        static string File_ { get { return Path.Combine(Settings.Dir, "notes.txt"); } }
        public Notes(Control h, PaperOf p) { host = h; Paper = p; save.Interval = 700; save.Tick += delegate { Flush(); }; }
        public void Load()
        {
            string t = Util.ReadShared(File_); if (t == null) { unread = File.Exists(File_); return; } foreach (string l in t.Split('\n')) { NoteData d = NoteData.Parse(l); if (d != null) Put(d); }
        }
        StickyNote Put(NoteData d) { StickyNote n = new StickyNote(this, d); all.Add(n); n.Visible = Settings.ShowNotes; host.Controls.Add(n); n.BringToFront(); n.Keep(); return n; }
        public void Add(Point screen, NoteData like)
        {
            NoteData d = new NoteData(); NoteData def = NoteData.Parse(Settings.NoteStyle.Replace('|', '\t')); if (like != null || def != null) d.LookLike(like ?? def); d.R.Location = host.PointToClient(screen); if (!Settings.ShowNotes) { Settings.ShowNotes = true; Settings.Save(); Changed(); } Put(d).Edit(); Dirty();
        }
        public void Remove(StickyNote n) { all.Remove(n); host.Controls.Remove(n); n.Dispose(); Dirty(); }
        public void Top(StickyNote n) { if (all[all.Count - 1] != n) { all.Remove(n); all.Add(n); Dirty(); } n.BringToFront(); }
        public void Changed() { foreach (StickyNote n in all) { n.Visible = Settings.ShowNotes; n.Keep(); n.Stale(); } }
        public int Count { get { return all.Count; } }
        public void Shift(Size by) { foreach (StickyNote n in all) n.Data.R.Location += by; Changed(); Flush(); }
        public void Dirty() { save.Stop(); save.Start(); }
        public void Flush()
        {
            save.Stop(); if (unread) { Log.Write("notes.txt couldn't be read, so it isn't overwritten"); return; } StringBuilder s = new StringBuilder(); foreach (StickyNote n in all) s.Append(n.Data.Line()).Append("\r\n"); string tmp = File_ + ".tmp";
            try { File.WriteAllText(tmp, s.ToString(), Encoding.UTF8); if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_); } catch (IOException e) { Log.Error("Saving notes", e); } catch (UnauthorizedAccessException e) { Log.Error("Saving notes", e); }
        }
    }

    /// <summary>A note lying on the desktop: drag it to move it, drag its edges to resize it, click it to write.</summary>
    internal class StickyNote : Control
    {
        public static readonly Size Least = new Size(170, 100); public static readonly string[] Papers = { "Yellow|#FFE27A", "Peach|#FFC09A", "Pink|#FFB3CC", "Lavender|#CDB8FF", "Sky|#A9D8FF", "Mint|#A8EBC8", "White|#F7F8FB", "Graphite|#2B2F38" };
        const int Shade = 7, Bar = 32; readonly Notes notes; public readonly NoteData Data; TextBox edit; Bitmap back; Rectangle backAt; string backLook; bool over; int hot = -1, grip, scroll, textH; Point from; Rectangle start; bool moved; NoteStyle style;
        static readonly string[] glyphs = { "close", "more", "add" };
        public StickyNote(Notes n, NoteData d) { notes = n; Data = d; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Bounds = d.R; }
        protected override void Dispose(bool d) { if (d) { if (back != null) back.Dispose(); back = null; if (style != null) style.Close(); } base.Dispose(d); }
        /// <summary>Keeps the note where it can be reached, for example after a change to a smaller screen.</summary>
        public void Keep() { Rectangle a = Screen.FromPoint(Parent.PointToScreen(Data.R.Location)).WorkingArea; a.Offset(-Parent.PointToScreen(Point.Empty).X, -Parent.PointToScreen(Point.Empty).Y); Rectangle r = Data.R; r.Width = Math.Min(r.Width, a.Width); r.Height = Math.Min(r.Height, a.Height); r.X = Util.Clamp(r.X, a.X - r.Width + 60, a.Right - 60); r.Y = Util.Clamp(r.Y, a.Y, a.Bottom - 40); Bounds = r; }
        protected override void OnMove(EventArgs e) { base.OnMove(e); Invalidate(); } // its shadow and glass depend on where it lies
        public void Stale() { backLook = null; Invalidate(); }
        /// <summary>After the look changed.</summary>
        public void Restyle() { Bounds = Data.R; if (edit != null) Dress(); Stale(); notes.Dirty(); }
        Rectangle Sheet { get { return new Rectangle(Shade, Shade - 3, Width - Shade * 2, Height - Shade * 2); } }
        Rectangle Body { get { Rectangle r = Sheet; return new Rectangle(r.X + 13, r.Y + Bar, r.Width - 26, r.Height - Bar - 12); } }
        Rectangle Btn(int i) { return new Rectangle(Sheet.Right - 30 * (i + 1) - 1, Sheet.Y + 3, 28, 26); }

        // ---- painting ----
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Color c = Data.Color, ink = Data.TextColor; Rectangle s = Sheet; int rad = Settings.CornerRadius; int tint = edit != null ? 100 : Data.Tint; string look = Data.Paper + tint + Settings.Glass + rad;
            if (back == null || backAt != Bounds || look != backLook)
            {
                if (back != null) back.Dispose(); backAt = Bounds; backLook = look; back = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics b = Graphics.FromImage(back))
                {
                    Bitmap paper = notes.Paper(); if (paper != null) b.DrawImage(paper, ClientRectangle, Bounds, GraphicsUnit.Pixel); else b.Clear(SystemColors.Desktop); b.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int i = Shade; i > 0; i--) using (GraphicsPath p = Theme.Round(new RectangleF(s.X - i, s.Y - i + 3, s.Width + i * 2, s.Height + i * 2), rad + i)) using (SolidBrush d = new SolidBrush(Color.FromArgb(8, 0, 0, 0))) b.FillPath(d, p);
                    Rectangle at = Parent.RectangleToScreen(new Rectangle(Left + s.X, Top + s.Y, s.Width, s.Height)); using (Bitmap glass = Settings.Glass && tint < 100 ? Glass.Under(at, c, tint * 255 / 100) : null) using (Brush f = glass == null ? (Brush)new SolidBrush(c) : new TextureBrush(glass)) using (GraphicsPath p = Theme.Round(s, rad))
                    {
                        if (glass != null) ((TextureBrush)f).TranslateTransform(s.X, s.Y); b.FillPath(f, p); GraphicsState st = b.Save(); b.SetClip(p); using (SolidBrush h = new SolidBrush(Color.FromArgb(26, Theme.Luma(c) > .5 ? Color.Black : Color.White))) b.FillRectangle(h, s.X, s.Y, s.Width, Bar - 3); b.Restore(st);
                        using (Pen line = new Pen(Color.FromArgb(110, Color.White))) using (GraphicsPath q = Theme.Round(new RectangleF(s.X + .5f, s.Y + .5f, s.Width - 1, s.Height - 1), rad)) b.DrawPath(line, q);
                    }
                }
            }
            g.DrawImage(back, new Rectangle(Point.Empty, back.Size)); Color faint = Theme.Mix(c, ink, .7);
            if (over || edit != null) for (int i = 0; i < glyphs.Length; i++) { Rectangle r = Btn(i); if (hot == i) Theme.Fill(g, i == 0 ? Theme.Danger : Color.FromArgb(40, ink), r, Theme.Radius(6)); Ico.DrawGlyph(g, glyphs[i], r, 14, hot == i && i == 0 ? Color.White : faint); }
            if (edit == null)
            {
                Rectangle t = Body; bool empty = Data.Text.Length == 0; using (Font f = Data.Font())
                {
                    string x = empty ? "Click to write" : Data.Text; const TextFormatFlags how = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding | TextFormatFlags.ExpandTabs; textH = TextRenderer.MeasureText(g, x, f, new Size(t.Width, 100000), how).Height; scroll = Util.Clamp(scroll, 0, Math.Max(0, textH - t.Height));
                    Region clip = g.Clip; g.SetClip(t); Theme.ClipText = true; Theme.Draw(g, x, f, new Rectangle(t.X, t.Y - scroll, t.Width, textH + 4), empty ? faint : ink, how); Theme.ClipText = false; g.Clip = clip;
                }
                if (textH > t.Height) { int th = Math.Max(20, t.Height * t.Height / textH); Theme.Fill(g, Color.FromArgb(90, ink), new Rectangle(s.Right - 8, t.Y + (t.Height - th) * scroll / (textH - t.Height), 3, th), 1); }
            }
            if (over && !Data.Locked) using (Pen p = new Pen(Color.FromArgb(120, ink))) for (int i = 4; i <= 10; i += 3) g.DrawLine(p, s.Right - 4 - i, s.Bottom - 5, s.Right - 5, s.Bottom - 4 - i);
        }

        // ---- writing ----
        void Dress() { edit.BackColor = Data.Color; edit.ForeColor = Data.TextColor; Font old = edit.Font; edit.Font = Data.Font(); edit.Bounds = Body; }
        public void Edit()
        {
            if (edit != null) { edit.Focus(); return; } edit = new TextBox(); edit.Multiline = true; edit.AcceptsReturn = edit.AcceptsTab = true; edit.BorderStyle = BorderStyle.None; edit.Text = Data.Text; Dress(); edit.TextChanged += delegate { Data.Text = edit.Text; notes.Dirty(); };
            edit.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Done(); } else if (e.Control && e.KeyCode == Keys.A) { e.SuppressKeyPress = true; edit.SelectAll(); } else if (e.Control && e.KeyCode == Keys.N) { e.SuppressKeyPress = true; Another(); } }; edit.LostFocus += delegate { if (IsHandleCreated) BeginInvoke(new MethodInvoker(Done)); };
            Controls.Add(edit); edit.Select(edit.TextLength, 0); Form f = FindForm(); if (f != null) { Native.ForceForeground(f.Handle); f.ActiveControl = edit; } edit.Focus(); Invalidate();
        }
        void Done() { if (edit == null) return; TextBox t = edit; edit = null; Data.Text = t.Text; Controls.Remove(t); t.Dispose(); notes.Dirty(); Invalidate(); }
        void Another() { Done(); notes.Add(Parent.PointToScreen(new Point(Left + 28, Top + 28)), Data); }
        void Delete() { if (Data.Text.Trim().Length == 0 || Msg.Confirm(FindForm(), "Delete note", "Delete this note? This can't be undone.", "Delete", true)) notes.Remove(this); }

        // ---- mouse ----
        /// <summary>1 left, 2 right, 4 bottom, 8 move. Sides add up at the corners.</summary>
        int Part(Point p) { if (Data.Locked) return 0; Rectangle s = Sheet; int k = (p.X < s.X + 6 ? 1 : p.X > s.Right - 7 ? 2 : 0) | (p.Y > s.Bottom - 7 ? 4 : 0); if (p.X > s.Right - 16 && p.Y > s.Bottom - 16) k = 6; return k != 0 ? k : 8; }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); notes.Top(this); if (e.Button != MouseButtons.Left) return; moved = false; from = Cursor.Position; start = Bounds; if (hot < 0) grip = Part(e.Location); if (edit != null && hot < 0) Done(); if (edit == null) Focus();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (grip != 0 && e.Button == MouseButtons.Left)
            {
                int dx = Cursor.Position.X - from.X, dy = Cursor.Position.Y - from.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return; moved = true; Rectangle r = start;
                if (grip == 8) r.Offset(dx, dy); if ((grip & 1) != 0) { int w = Math.Max(Least.Width, start.Width - dx); r.X = start.Right - w; r.Width = w; } if ((grip & 2) != 0) r.Width = Math.Max(Least.Width, start.Width + dx); if ((grip & 4) != 0) r.Height = Math.Max(Least.Height, start.Height + dy);
                if (r != Bounds) { Bounds = r; Update(); Parent.Update(); } return;
            }
            int h = -1; for (int i = 0; i < glyphs.Length; i++) if (Btn(i).Contains(e.Location)) h = i; int k = h >= 0 ? 0 : Part(e.Location); Cursor = k == 6 ? Cursors.SizeNWSE : k == 5 ? Cursors.SizeNESW : k == 1 || k == 2 ? Cursors.SizeWE : k == 4 ? Cursors.SizeNS : (k == 0 || k == 8) && h < 0 && Body.Contains(e.Location) ? Cursors.IBeam : Cursors.Default; if (h != hot || !over) { hot = h; over = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); grip = 0; if (moved) { moved = false; Data.R = Bounds; Keep(); Data.R = Bounds; notes.Dirty(); return; } if (e.Button == MouseButtons.Right) { Menu(PointToScreen(e.Location)); return; } if (e.Button != MouseButtons.Left) return;
            if (hot == 0) Delete(); else if (hot == 1) Menu(PointToScreen(new Point(Btn(1).X, Btn(1).Bottom + 2))); else if (hot == 2) Another(); else if (Body.Contains(e.Location)) Edit();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = ClientRectangle.Contains(PointToClient(Cursor.Position)); hot = -1; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll -= Math.Sign(e.Delta) * 40; Invalidate(); base.OnMouseWheel(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.F2) Edit(); else if (e.KeyCode == Keys.Delete) Delete(); base.OnKeyDown(e); }
        static Image Dot(Color c) { Bitmap b = new Bitmap(16, 16); using (Graphics g = Graphics.FromImage(b)) { Theme.Fill(g, c, new Rectangle(1, 1, 14, 14), 7); Theme.Stroke(g, Theme.Mix(c, Color.Black, .25), new Rectangle(1, 1, 14, 14), 7); } return b; }
        void Menu(Point at)
        {
            ContextMenuStrip m = Ui.Menu(); ToolStripMenuItem co = Ui.Item(m.Items, "Colour", "palette", null); co.DropDown.Renderer = m.Renderer; foreach (string s in Papers) { string[] f = s.Split('|'); Ui.Item(co.DropDownItems, f[0] + (Util.Same(f[1], Data.Paper) ? "  (current)" : ""), null, delegate { Data.Paper = f[1]; Restyle(); }).Image = Dot(Theme.Parse(f[1], Color.Khaki)); } Ui.Sep(co.DropDownItems); Ui.Item(co.DropDownItems, "Custom...", "more", Customise);
            ToolStripMenuItem sz = Ui.Item(m.Items, "Note size", "max", null); sz.DropDown.Renderer = m.Renderer; foreach (string s in new string[] { "Small|180|150", "Medium|240|220", "Large|340|320", "Wide|420|200" }) { string[] f = s.Split('|'); Size z = new Size(int.Parse(f[1]), int.Parse(f[2])); Ui.Check(sz.DropDownItems, f[0], Data.R.Size == z, delegate { Data.R.Size = z; Restyle(); }); }
            ToolStripMenuItem tx = Ui.Item(m.Items, "Text size", "rename", null); tx.DropDown.Renderer = m.Renderer; foreach (int n in new int[] { 9, 11, 14, 18, 24, 36 }) { int v = n; Ui.Check(tx.DropDownItems, n + " pt", Data.Points == n, delegate { Data.Points = v; Restyle(); }); }
            Ui.Item(m.Items, "Customise...", "props", Customise); Ui.Sep(m.Items); Ui.Item(m.Items, "Copy text", "copy", delegate { try { Clipboard.SetText(Data.Text); } catch (System.Runtime.InteropServices.ExternalException) { Msg.Show(FindForm(), "Copy text", "Another program is using the clipboard. Try again.", "warning"); } }).Enabled = Data.Text.Length > 0; Ui.Item(m.Items, Data.Locked ? "Unlock position" : "Lock position", Data.Locked ? "unlock" : "lock", delegate { Data.Locked = !Data.Locked; notes.Dirty(); Invalidate(); }); Ui.Item(m.Items, "New note like this", "add", Another); Ui.Sep(m.Items); Ui.Item(m.Items, "Delete note", "delete", Delete); m.Show(at);
        }
        void Customise() { Done(); if (style != null) { style.Activate(); return; } style = new NoteStyle(this); style.FormClosed += delegate { style = null; }; style.Show(); Native.ForceForeground(style.Handle); }
    }

    /// <summary>Every option of one note. The note itself is the preview.</summary>
    internal class NoteStyle : StyleWindow
    {
        readonly StickyNote note; public NoteStyle(StickyNote n) : base(n, "Customise note") { note = n; Fill(0); }
        protected override void Use() { note.Restyle(); }
        protected override void Build(SettingsPage page)
        {
            NoteData d = note.Data; page.Section("Note"); Colours("Colour", d.Paper, StickyNote.Papers, delegate(string v) { d.Paper = v; }); Slide("Tint", "Lower lets more of the wallpaper through", 10, 100, d.Tint, "%", delegate(int v) { d.Tint = v; }); Slide("Width", null, StickyNote.Least.Width, 900, d.R.Width, " px", delegate(int v) { d.R.Width = v; }); Slide("Height", null, StickyNote.Least.Height, 700, d.R.Height, " px", delegate(int v) { d.R.Height = v; });
            page.Section("Text"); List<string> f = new List<string>(); f.Add("Same as Windows"); foreach (FontFamily x in FontFamily.Families) if (x.Name.Length > 0) f.Add(x.Name); int sel = d.Face.Length == 0 ? 0 : f.IndexOf(d.Face); page.Pick("Font", null, f.ToArray(), Math.Max(0, sel), delegate(int i) { d.Face = i == 0 ? "" : f[i]; Use(); }); Slide("Text size", null, 7, 72, d.Points, " pt", delegate(int v) { d.Points = v; });
            Flip("Bold", d.Bold, delegate(bool v) { d.Bold = v; }); Flip("Italic", d.Italic, delegate(bool v) { d.Italic = v; }); Colours("Text colour", d.Ink, new string[] { "Black|#18202E", "White|#FFFFFF", "Blue|#1D4FD8", "Red|#C62828", "Green|#1B7F46", "Purple|#7A2FC0" }, delegate(string v) { d.Ink = v; }); page.Link("Automatic text colour", "Black or white, whichever is easier to read", "Use", delegate { d.Ink = ""; Use(); Again(); });
            page.Section("New notes"); page.Link("Use this look for new notes", null, "Use", delegate { NoteData k = new NoteData(); k.LookLike(d); Settings.NoteStyle = k.Line().Replace('\t', '|'); Settings.Save(); });
        }
    }

    /// <summary>A window with the options of one thing on the desktop, opened beside it.</summary>
    internal abstract class StyleWindow : ChromeForm
    {
        SettingsPage page;
        protected StyleWindow(Control n, string title)
        {
            Text = title; SetIcon("palette"); Size = new Size(640, 640); MinimumSize = new Size(600, 360);
            Rectangle w = Screen.FromControl(n).WorkingArea, r = n.Parent.RectangleToScreen(n.Bounds); StartPosition = FormStartPosition.Manual; Height = Math.Min(Height, w.Height); Location = new Point(w.Right - r.Right >= r.X - w.X ? Math.Min(r.Right + 16, w.Right - Width) : Math.Max(w.X, r.X - 16 - Width), Util.Clamp(r.Y, w.Y, Math.Max(w.Y, w.Bottom - Height)));
        }
        protected abstract void Use(); protected abstract void Build(SettingsPage page);
        protected void Again() { int at = page.Scrolled; BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) Fill(at); })); }
        protected void Fill(int at) { SettingsPage old = page; page = new SettingsPage(); Build(page); Controls.Add(page); page.BringToFront(); page.PerformLayout(); page.Scrolled = at; if (old != null) { Controls.Remove(old); old.Dispose(); } }
        protected void Slide(string t, string x, int lo, int hi, int v, string unit, Setter<int> set) { Slider s = new Slider(lo, hi, v); s.Suffix = unit; s.Width = 250; s.Changed += delegate { set(s.Value); Use(); }; page.Row(t, x, s); }
        protected void Flip(string t, bool v, Setter<bool> set) { Toggle g = new Toggle(v); g.Changed += delegate { set(g.Checked); Use(); }; page.Row(t, null, g); }
        protected void Colours(string t, string now, string[] of, Setter<string> set)
        {
            Panel h = new GlassPanel(); h.BackColor = Theme.Back; int x = 0; foreach (string s in of) { string v = s.Split('|')[1]; Swatch w = new Swatch(Theme.Parse(v, Color.White)); w.Selected = Util.Same(v, now); w.Location = new Point(x, 1); x += 31; w.Click += delegate { set(v); Use(); Again(); }; h.Controls.Add(w); }
            TextField hx = new TextField("#RRGGBB", null); hx.SetBounds(x + 4, 1, 84, 30); hx.Text = now; hx.Box.MaxLength = 7; MethodInvoker go = delegate { string v = Theme.CleanHex(hx.Text); if (v == null) { hx.Text = now; return; } if (Util.Same(v, now)) return; set(v); Use(); Again(); }; hx.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; go(); } }; h.Controls.Add(hx);
            FlatButton b = new FlatButton("More", null, delegate { using (ColorDialog d = new ColorDialog()) { d.Color = Theme.Parse(now, Color.White); d.FullOpen = true; if (d.ShowDialog(this) == DialogResult.OK) { set(Theme.Hex(d.Color)); Use(); Again(); } } }); b.SetBounds(x + 94, 1, 60, 30); h.Controls.Add(b); h.Size = new Size(x + 154, 32); page.Row(t, null, h);
        }
    }
}
