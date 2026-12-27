using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace XPerienceME
{
    internal enum ViewMode { Icons, Tiles, List, Details }

    internal class ViewItem
    {
        public string Name = "", Path = "", Detail = "", Icon, Group;   // Icon: name of a drawn icon, or null to derive it from Path
        public string[] Cols; public bool IsDir, Faded, CanRename = true; public long Size; public DateTime Time; public double Fill = -1; public object Tag;
        public Image Picture; public int PictureSize; public Rectangle Bounds; public bool Selected; public Point Pos;
    }
    internal delegate void ItemEvent(ViewItem i);
    internal delegate void MenuEvent(ViewItem i, Point screen);
    internal delegate void RenameEvent(ViewItem i, string name);

    /// <summary>The one list control behind the desktop, file explorer and Control Panel.</summary>
    internal class ItemView : Paintable
    {
        public List<ViewItem> Items = new List<ViewItem>();
        public ViewMode Mode = ViewMode.Icons; public int IconSize = 48; public string[] Columns = new string[0]; public int[] ColWidths = new int[0];
        public bool FreeLayout, SingleClick, Thumbs, MultiSelect = true; public string EmptyText = ""; public int SortCol; public bool SortDesc;
        public event ItemEvent Activated; public event MenuEvent MenuWanted; public event RenameEvent Renamed; public event EventHandler SelectionChanged, ItemsMoved; public event ItemEvent ColumnClicked;
        /// <summary>Views that share the desktop's icons, so dragging between them changes the place and not the file.</summary>
        public bool Family; public delegate void Taker(ItemView from, List<ViewItem> items, Point at); public Taker Take; public event Setter<string[]> Dropping; public delegate void BandEvent(Rectangle r, Point screen); public event BandEvent BandMenu; public bool Editing { get { return edit != null; } }
        /// <summary>Where in the order something dropped at this point belongs.</summary>
        public int IndexAt(Point p) { for (int k = 0; k < Items.Count; k++) { Rectangle r = OnScreen(Items[k]); if (p.Y < r.Top || p.Y < r.Bottom && p.X < r.X + r.Width / 2) return k; } return Items.Count; }
        public DropTarget GetDropDir; public delegate string DropTarget(ViewItem over);

        int scroll, content; ViewItem hotItem, focus, anchor, dropItem; TextBox edit; ViewItem editing;
        Point press; bool pressed, dragging, band, thumbDrag; Rectangle bandRect; int thumbOff; ViewItem pressItem; bool deferSelect; static ItemView dragSource;
        string typed = ""; int typedAt; int sizingCol = -1; readonly ToolTip tip = new ToolTip();
        const int Head = 28, Bar = 12;

        public ItemView() { SetStyle(ControlStyles.Selectable, true); TabStop = true; AllowDrop = true; Font = Theme.Font; }
        bool Details { get { return Mode == ViewMode.Details; } }
        int Top0 { get { return Details ? Head : 0; } }
        protected virtual Color TextColor { get { return Theme.Text; } }

        public void SetItems(List<ViewItem> list, bool keep)
        {
            Dictionary<string, ViewItem> old = new Dictionary<string, ViewItem>(StringComparer.OrdinalIgnoreCase);
            if (keep) foreach (ViewItem i in Items) if (i.Path.Length > 0) old[i.Path] = i; else { } 
            EndEdit(false); string f = focus == null ? null : focus.Path; focus = anchor = hotItem = dropItem = null; if (!keep) scroll = 0;
            foreach (ViewItem i in list)
            {
                ViewItem o; if (!old.TryGetValue(i.Path, out o)) continue;
                i.Selected = o.Selected; if (o.Time == i.Time && o.Icon == i.Icon) { i.Picture = o.Picture; i.PictureSize = o.PictureSize; }
                if (f != null && i.Path == f) focus = anchor = i;
            }
            Items = list; Arrange(); FireSelection();
        }
        public List<ViewItem> Selection { get { List<ViewItem> r = new List<ViewItem>(); foreach (ViewItem i in Items) if (i.Selected) r.Add(i); return r; } }
        void FireSelection() { if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty); }
        public void SelectAll() { foreach (ViewItem i in Items) i.Selected = true; Invalidate(); FireSelection(); }
        public void Invert() { foreach (ViewItem i in Items) i.Selected = !i.Selected; Invalidate(); FireSelection(); }
        public void SelectOnly(ViewItem it) { foreach (ViewItem i in Items) i.Selected = i == it; focus = anchor = it; if (it != null) Reveal(it); Invalidate(); FireSelection(); }

        public Size Cell
        {
            get
            {
                int fh = Theme.Font.Height;
                switch (Mode)
                {
                    case ViewMode.Icons: return new Size(Math.Max(IconSize + 36, 88), IconSize + fh * 2 + 18);
                    case ViewMode.Tiles: return new Size(250, Math.Max(56, IconSize + 14));
                    case ViewMode.List: return new Size(230, Math.Max(24, fh + 8));
                    default: return new Size(100, Math.Max(26, fh + 9));
                }
            }
        }
        int IconPx { get { return Mode == ViewMode.Icons || Mode == ViewMode.Tiles ? IconSize : 16; } }
        public void Arrange()
        {
            Size c = Cell; int y = 6, w = Math.Max(1, Width - Bar - 8);
            if (FreeLayout) { foreach (ViewItem i in Items) i.Bounds = new Rectangle(i.Pos, c); content = 0; Invalidate(); return; }
            int cols = Details ? 1 : Math.Max(1, w / c.Width), step = Details ? w : w / cols, col = 0; string g = null;
            foreach (ViewItem i in Items)
            {
                if (i.Group != null && i.Group != g) { if (col > 0) { y += c.Height; col = 0; } g = i.Group; y += 30; }
                i.Bounds = Details ? new Rectangle(4, y, w, c.Height) : new Rectangle(6 + col * step, y, Math.Min(step, c.Width + 60) - 4, c.Height - 2);
                if (++col >= cols) { col = 0; y += c.Height; }
            }
            if (col > 0) y += c.Height;
            content = y + 6; ClampScroll(); Invalidate();
        }
        void ClampScroll() { scroll = Util.Clamp(scroll, 0, Math.Max(0, content - (Height - Top0))); }
        protected override void OnResize(EventArgs e) { Arrange(); base.OnResize(e); }
        public override void OnTheme() { base.OnTheme(); BackColor = Theme.Surface; Arrange(); }
        Rectangle OnScreen(ViewItem i) { Rectangle r = i.Bounds; r.Y += Top0 - scroll; return r; }
        void Reveal(ViewItem i)
        {
            if (FreeLayout) return; int v = Height - Top0;
            if (i.Bounds.Top < scroll) scroll = i.Bounds.Top - 4; else if (i.Bounds.Bottom > scroll + v) scroll = i.Bounds.Bottom - v + 4; ClampScroll(); Invalidate();
        }
        public ViewItem HitTest(Point p)
        {
            if (p.Y < Top0) return null;
            for (int k = Items.Count - 1; k >= 0; k--) if (OnScreen(Items[k]).Contains(p)) return Items[k];
            return null;
        }

        // ---- painting ----
        protected virtual void PaintBack(Graphics g, Rectangle clip) { if (Settings.Glass && FindForm() is IGlass) { Glass.Fill(this, g, clip, Theme.Back); if (BackColor.ToArgb() == Theme.Surface.ToArgb()) using (SolidBrush v = new SolidBrush(Color.FromArgb(Settings.DarkMode ? 70 : 140, Theme.Surface))) g.FillRectangle(v, clip); return; } using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, clip); }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        Image PictureFor(ViewItem i)
        {
            int px = IconPx;
            if (i.Icon != null) return Ico.Get(i.Icon, px);
            if (i.Picture != null && i.PictureSize == px) return i.Picture;
            i.PictureSize = px;
            if (i.Path.Length == 0) return i.Picture = Ico.Get("file", px);
            i.Picture = IconLoader.Request(i.Path, i.IsDir, px, Thumbs, this, delegate(Image img) { if (i.PictureSize == px) { i.Picture = img; Invalidate(OnScreen(i)); } });
            return i.Picture;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; PaintBack(g, e.ClipRectangle);
            if (Items.Count == 0 && EmptyText.Length > 0) Theme.Draw(g, EmptyText, Theme.Font, new Rectangle(0, 40, Width, 30), Theme.Sub, Theme.Center);
            string grp = null;
            foreach (ViewItem i in Items)
            {
                Rectangle r = OnScreen(i);
                if (i.Group != null && i.Group != grp)
                {
                    grp = i.Group; Rectangle gr = new Rectangle(12, r.Y - 28, Width - 40, 24);
                    if (gr.Bottom > 0 && gr.Top < Height) Theme.Draw(g, grp, Theme.Bold, gr, Theme.Accent, Theme.Left);
                }
                if (r.IntersectsWith(e.ClipRectangle)) PaintItem(g, i, r);
            }
            if (Details) PaintHeader(g);
            if (band) { using (SolidBrush b = new SolidBrush(Color.FromArgb(50, Theme.Accent))) g.FillRectangle(b, bandRect); Theme.Stroke(g, Theme.Accent, bandRect, 0); }
            Rectangle t = Thumb(); if (!t.IsEmpty) Theme.Fill(g, thumbDrag ? Theme.Sub : Theme.Mix(BackColor, Theme.Sub, .45), t, 3);
        }
        void PaintHeader(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, 0, 0, Width, Head);
            int x = 10;
            for (int k = 0; k < Columns.Length; k++)
            {
                Theme.Draw(g, Columns[k], Theme.Font, new Rectangle(x, 0, ColWidths[k] - 22, Head), Theme.Sub, Theme.Left);
                if (SortCol == k) Ico.DrawGlyph(g, SortDesc ? "down" : "uparrow", new Rectangle(x + ColWidths[k] - 22, 0, 12, Head), 10, Theme.Sub);
                x += ColWidths[k]; using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, x - 6, 7, x - 6, Head - 8);
            }
            using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, Head - 1, Width, Head - 1);
        }
        void PaintItem(Graphics g, ViewItem i, Rectangle r)
        {
            int rad = Theme.Radius(6); bool cut = i.Faded, sel = i.Selected; Color fg = TextColor;
            if (FreeLayout)
            {
                if (sel || i == hotItem || i == dropItem) { SmoothingMode sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Theme.Round(r, rad)) using (SolidBrush b = new SolidBrush(Color.FromArgb(sel || i == dropItem ? 120 : 55, sel ? Theme.Accent : Color.White))) g.FillPath(b, p); g.SmoothingMode = sm; }
            }
            else if (sel || i == dropItem) Theme.Fill(g, Focused || i == dropItem ? Theme.Select : Theme.Mix(BackColor, Theme.Sub, .2), r, rad);
            else if (i == hotItem) Theme.Fill(g, Theme.Hover, r, rad);
            if (i == focus && Focused && ShowFocusCues) Theme.Stroke(g, Theme.Accent, r, rad);
            Image img = PictureFor(i); int px = IconPx; Rectangle ir, tr;
            if (Mode == ViewMode.Icons) { ir = new Rectangle(r.X + (r.Width - px) / 2, r.Y + 6, px, px); tr = new Rectangle(r.X + 3, ir.Bottom + 4, r.Width - 6, r.Bottom - ir.Bottom - 5); }
            else { ir = new Rectangle(r.X + 8, r.Y + (r.Height - px) / 2, px, px); tr = new Rectangle(ir.Right + 8, r.Y, r.Right - ir.Right - 12, r.Height); }
            if (img != null)
            {
                int iw = Math.Min(px, img.Width), ih = Math.Min(px, img.Height); Rectangle d = new Rectangle(ir.X + (px - iw) / 2, ir.Y + (px - ih) / 2, iw, ih);
                if (cut) using (System.Drawing.Imaging.ImageAttributes a = new System.Drawing.Imaging.ImageAttributes()) { System.Drawing.Imaging.ColorMatrix m = new System.Drawing.Imaging.ColorMatrix(); m.Matrix33 = .5f; a.SetColorMatrix(m); g.DrawImage(img, d, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, a); }
                else g.DrawImage(img, d);
            }
            if (i.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { int a = px >= 48 ? 16 : px >= 32 ? 12 : 8; Rectangle ar = new Rectangle(ir.X, ir.Bottom - a, a, a); Theme.Fill(g, Color.White, ar, 3); Theme.Stroke(g, Theme.Border, ar, 3); Ico.DrawGlyph(g, "shortcut", ar, a - 2, Color.FromArgb(44, 107, 224)); }
            if (i == editing) return;
            if (Mode == ViewMode.Icons)
            {
                TextFormatFlags f = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl;
                if (FreeLayout) { Rectangle sh = tr; sh.Offset(1, 1); Theme.Draw(g, i.Name, Theme.Font, sh, Color.FromArgb(20, 24, 32), f); fg = Color.White; }
                Theme.Draw(g, i.Name, Theme.Font, tr, fg, f);
            }
            else if (Mode == ViewMode.Tiles)
            {
                int fh = Theme.Font.Height; bool bar = i.Fill >= 0; int h = fh * 2 + (bar ? 10 : 2), y = r.Y + (r.Height - h) / 2;
                Theme.Draw(g, i.Name, Theme.Font, new Rectangle(tr.X, y, tr.Width, fh + 1), fg, Theme.Left);
                if (bar) { Rectangle b = new Rectangle(tr.X + 2, y + fh + 3, tr.Width - 8, 6); Theme.Fill(g, Theme.Border, b, 3); b.Width = Math.Max(6, (int)(b.Width * Math.Min(1, i.Fill))); Theme.Fill(g, i.Fill > .9 ? Theme.Danger : Theme.Accent, b, 3); y += 9; }
                Theme.Draw(g, i.Detail, Theme.Small, new Rectangle(tr.X, y + fh + 1, tr.Width, fh + 1), Theme.Sub, Theme.Left);
            }
            else if (Details)
            {
                int x = 10; for (int k = 0; k < Columns.Length; k++)
                {
                    string s = k == 0 ? i.Name : i.Cols != null && k - 1 < i.Cols.Length ? i.Cols[k - 1] : ""; int off = k == 0 ? tr.X - 10 : 0;
                    Theme.Draw(g, s, Theme.Font, new Rectangle(x + off, r.Y, ColWidths[k] - off - 12, r.Height), k == 0 ? fg : Theme.Sub, Theme.Left); x += ColWidths[k];
                }
            }
            else Theme.Draw(g, i.Name, Theme.Font, tr, fg, Theme.Left);
        }

        // ---- scrolling ----
        Rectangle Thumb()
        {
            int v = Height - Top0; if (FreeLayout || content <= v || v < 30) return Rectangle.Empty;
            int h = Math.Max(30, (int)((long)v * v / content)), y = Top0 + (int)((long)(v - h) * scroll / (content - v)); return new Rectangle(Width - 9, y + 2, 6, h - 4);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { if (!FreeLayout) { EndEdit(true); scroll -= Math.Sign(e.Delta) * Math.Max(48, Cell.Height); ClampScroll(); Invalidate(); } base.OnMouseWheel(e); }

        // ---- mouse ----
        int ColumnEdge(int px) { int x = 10; for (int k = 0; k < Columns.Length; k++) { x += ColWidths[k]; if (Math.Abs(px - (x - 6)) < 5) return k; } return -1; }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            EndEdit(true); base.OnMouseDown(e); press = e.Location; pressItem = HitTest(e.Location); deferSelect = false;
            if (e.Button == MouseButtons.Left && Details && e.Y < Head)
            {
                sizingCol = ColumnEdge(e.X); if (sizingCol >= 0) return;
                int x = 10; for (int k = 0; k < Columns.Length; x += ColWidths[k++]) if (e.X >= x && e.X < x + ColWidths[k]) { if (SortCol == k) SortDesc = !SortDesc; else { SortCol = k; SortDesc = false; } if (ColumnClicked != null) ColumnClicked(null); Invalidate(); break; }
                return;
            }
            Rectangle t = Thumb();
            if (e.Button == MouseButtons.Left && !t.IsEmpty && e.X >= Width - Bar)
            {
                if (e.Y >= t.Top && e.Y <= t.Bottom) { thumbDrag = true; thumbOff = e.Y - t.Top; } else { scroll += (e.Y < t.Top ? -1 : 1) * (Height - Top0); ClampScroll(); } Invalidate(); return;
            }
            bool ctrl = (ModifierKeys & Keys.Control) != 0, shift = (ModifierKeys & Keys.Shift) != 0;
            if (pressItem == null) { if (!ctrl && !shift) SelectNone(); pressed = e.Button == MouseButtons.Left || BandMenu != null && e.Button == MouseButtons.Right; return; }
            pressed = e.Button == MouseButtons.Left || e.Button == MouseButtons.Right;
            if (shift && MultiSelect && e.Button == MouseButtons.Left) Range(pressItem, ctrl);
            else if (ctrl && MultiSelect && e.Button == MouseButtons.Left) { pressItem.Selected = !pressItem.Selected; focus = anchor = pressItem; Invalidate(); FireSelection(); }
            else if (!pressItem.Selected) SelectOnly(pressItem);
            else { deferSelect = e.Button == MouseButtons.Left; focus = pressItem; }
        }
        public void SelectNone() { bool any = false; foreach (ViewItem i in Items) { any |= i.Selected; i.Selected = false; } if (any) { Invalidate(); FireSelection(); } }
        void Range(ViewItem to, bool add)
        {
            int a = Math.Max(0, Items.IndexOf(anchor)), b = Items.IndexOf(to); if (a > b) { int t = a; a = b; b = t; }
            for (int k = 0; k < Items.Count; k++) Items[k].Selected = (add && Items[k].Selected) || (k >= a && k <= b);
            focus = to; Reveal(to); Invalidate(); FireSelection();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (sizingCol >= 0) { int x = 10; for (int k = 0; k < sizingCol; k++) x += ColWidths[k]; ColWidths[sizingCol] = Math.Max(50, e.X - x + 6); Invalidate(); return; }
            if (thumbDrag) { Rectangle t = Thumb(); int v = Height - Top0; scroll = (int)((long)(e.Y - thumbOff - Top0) * (content - v) / Math.Max(1, v - t.Height - 4)); ClampScroll(); Invalidate(); return; }
            if (pressed && !dragging && !band && (Math.Abs(e.X - press.X) > SystemInformation.DragSize.Width || Math.Abs(e.Y - press.Y) > SystemInformation.DragSize.Height))
            {
                if (pressItem == null) { if (MultiSelect) band = true; } else { BeginDrag(); return; }
            }
            if (band)
            {
                bandRect = Rectangle.FromLTRB(Math.Min(press.X, e.X), Math.Min(press.Y, e.Y), Math.Max(press.X, e.X), Math.Max(press.Y, e.Y)); bool ctrl = (ModifierKeys & Keys.Control) != 0;
                foreach (ViewItem i in Items) { bool hit = OnScreen(i).IntersectsWith(bandRect); i.Selected = hit || (ctrl && i.Selected); }
                Invalidate(); return;
            }
            Cursor = Details && e.Y < Head && ColumnEdge(e.X) >= 0 ? Cursors.VSplit : Cursors.Default;
            ViewItem h = HitTest(e.Location);
            if (h != hotItem) { if (hotItem != null) Invalidate(OnScreen(hotItem)); hotItem = h; if (h != null) Invalidate(OnScreen(h)); if (SingleClick && h != null) Cursor = Cursors.Hand; tip.SetToolTip(this, h == null ? "" : TipFor(h)); }
        }
        static string TipFor(ViewItem i) { string s = i.Name; if (i.Detail.Length > 0) s += "\n" + i.Detail; if (i.Cols != null) foreach (string c in i.Cols) if (!string.IsNullOrEmpty(c) && i.Detail.IndexOf(c) < 0) s += "\n" + c; return s; }
        protected override void OnMouseLeave(EventArgs e) { hotItem = null; base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool wasBand = band, wasBar = thumbDrag || sizingCol >= 0; pressed = band = thumbDrag = dragging = false; sizingCol = -1; base.OnMouseUp(e);
            if (wasBand) { Invalidate(); FireSelection(); if (e.Button == MouseButtons.Right && BandMenu != null) BandMenu(bandRect, PointToScreen(e.Location)); return; } if (wasBar) return;
            if (deferSelect && pressItem != null && HitTest(e.Location) == pressItem) SelectOnly(pressItem); deferSelect = false;
            if (e.Button == MouseButtons.Right && e.Y >= Top0 && MenuWanted != null) MenuWanted(HitTest(e.Location), PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Left && SingleClick && pressItem != null && ModifierKeys == Keys.None && HitTest(e.Location) == pressItem) Fire(pressItem);
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); ViewItem i = HitTest(e.Location); if (!SingleClick && e.Button == MouseButtons.Left && i != null) { pressed = false; Fire(i); } }
        void Fire(ViewItem i) { if (Activated != null) Activated(i); }

        // ---- drag and drop ----
        void BeginDrag()
        {
            dragging = true; System.Collections.Specialized.StringCollection c = new System.Collections.Specialized.StringCollection();
            foreach (ViewItem i in Selection) if (i.Path.Length > 0 && !i.Path.StartsWith("::")) c.Add(i.Path);
            DataObject d = new DataObject(); if (c.Count > 0) d.SetFileDropList(c); else if (!FreeLayout && !Family) { dragging = pressed = false; return; } else d.SetData("XPerienceME.Icons", "1");
            dragSource = this; try { DoDragDrop(d, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } finally { dragSource = null; dragging = pressed = false; deferSelect = false; }
        }
        ViewItem DropOn(DragEventArgs e) { ViewItem i = HitTest(PointToClient(new Point(e.X, e.Y))); return i != null && !(dragSource == this && i.Selected) && GetDropDir != null && GetDropDir(i) != null ? i : null; }
        protected override void OnDragOver(DragEventArgs e)
        {
            ViewItem over = DropOn(e); if (over != dropItem) { dropItem = over; Invalidate(); }
            if (over == null && Family && dragSource != null && dragSource.Family) e.Effect = DragDropEffects.Move; else if (over == null && dragSource == this) e.Effect = FreeLayout ? DragDropEffects.Move : DragDropEffects.None;
            else e.Effect = GetDropDir == null ? DragDropEffects.None : over != null && over.Path == Places.RecycleBin ? (e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Move : DragDropEffects.None) : FileOps.Effect(e, GetDropDir(over));
        }
        protected override void OnDragLeave(EventArgs e) { dropItem = null; Invalidate(); base.OnDragLeave(e); }
        protected override void OnDragDrop(DragEventArgs e)
        {
            ViewItem over = DropOn(e); dropItem = null; Invalidate(); Point p = PointToClient(new Point(e.X, e.Y));
            if (over == null && Family && dragSource != null && dragSource.Family && !(dragSource == this && FreeLayout)) { ItemView from = dragSource; List<ViewItem> l = from.Selection; if (l.Count > 0 && Take != null) BeginInvoke(new MethodInvoker(delegate { Take(from, l, p); })); return; }
            if (over == null && dragSource == this)
            {
                if (!FreeLayout) return;
                foreach (ViewItem i in Selection) i.Pos = new Point(i.Pos.X + p.X - press.X, i.Pos.Y + p.Y - press.Y);
                if (ItemsMoved != null) ItemsMoved(this, EventArgs.Empty); Arrange(); return;
            }
            if (over != null && over.Path == Places.RecycleBin) { string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) FileOps.Delete(this, new List<string>(f), false); return; }
            if (over == null && Dropping != null) { string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Dropping(f); } if (GetDropDir != null) FileOps.Drop(this, e, GetDropDir(over));
        }

        // ---- keyboard ----
        protected override bool IsInputKey(Keys k) { switch (k & Keys.KeyCode) { case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right: case Keys.Home: case Keys.End: return true; } return base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled || Items.Count == 0) return;
            if (e.KeyCode == Keys.Enter && !e.Alt) { foreach (ViewItem s in Selection) Fire(s); e.Handled = true; return; }
            if (e.KeyCode == Keys.F2 && focus != null) { BeginEdit(focus); return; }
            if (e.Control && e.KeyCode == Keys.A && MultiSelect) { SelectAll(); return; }
            if (e.KeyCode == Keys.Apps && MenuWanted != null) { ViewItem f = focus != null && focus.Selected ? focus : null; MenuWanted(f, PointToScreen(f == null ? new Point(20, 40) : new Point(OnScreen(f).X + 20, OnScreen(f).Y + 20))); return; }
            ViewItem to = Next(e.KeyCode); if (to == null) return;
            if (e.Shift && MultiSelect) { if (anchor == null) anchor = focus; Range(to, false); } else SelectOnly(to); e.Handled = true;
        }
        ViewItem Next(Keys k)
        {
            if (k == Keys.Home) return Items[0]; if (k == Keys.End) return Items[Items.Count - 1];
            if (k == Keys.PageDown || k == Keys.PageUp) { int n = Math.Max(1, (Height - Top0) / Cell.Height) * (Details ? 1 : Math.Max(1, (Width - 20) / Cell.Width)); return Items[Util.Clamp(Items.IndexOf(focus) + (k == Keys.PageDown ? n : -n), 0, Items.Count - 1)]; }
            if (k != Keys.Left && k != Keys.Right && k != Keys.Up && k != Keys.Down) return null; if (focus == null) return Items[0];
            // Nearest item in the arrow's direction; works for grids, groups and free desktop positions alike.
            Point c = Mid(focus); ViewItem best = null; double bd = double.MaxValue;
            foreach (ViewItem i in Items)
            {
                Point p = Mid(i); int dx = p.X - c.X, dy = p.Y - c.Y; bool hz = k == Keys.Left || k == Keys.Right; int along = k == Keys.Left ? -dx : k == Keys.Right ? dx : k == Keys.Up ? -dy : dy, off = Math.Abs(hz ? dy : dx);
                if (along <= 4 || (hz && off > Cell.Height / 2)) continue; double d = along + off * 3.0; if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        static Point Mid(ViewItem i) { return new Point(i.Bounds.X + i.Bounds.Width / 2, i.Bounds.Y + i.Bounds.Height / 2); }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e); if (e.KeyChar < 32 || Items.Count == 0) return;
            if (Environment.TickCount - typedAt > 900) typed = ""; typedAt = Environment.TickCount; typed += e.KeyChar; int st = Math.Max(0, Items.IndexOf(focus)) + (typed.Length == 1 ? 1 : 0);
            for (int k = 0; k < Items.Count; k++) { ViewItem i = Items[(st + k) % Items.Count]; if (i.Name.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase)) { SelectOnly(i); break; } }
        }

        // ---- rename ----
        public void BeginEdit(ViewItem i)
        {
            if (i == null || !i.CanRename || Renamed == null) return; EndEdit(false); Reveal(i); editing = i; Rectangle r = OnScreen(i); int px = IconPx;
            edit = new TextBox(); edit.Font = Theme.Font; edit.BorderStyle = BorderStyle.FixedSingle; edit.BackColor = Theme.Surface; edit.ForeColor = Theme.Text; edit.Text = i.Name;
            if (Mode == ViewMode.Icons) { edit.TextAlign = HorizontalAlignment.Center; edit.SetBounds(r.X, r.Y + px + 8, r.Width, 20); } else edit.SetBounds(r.X + px + 12, r.Y + (Mode == ViewMode.Tiles ? 8 : 2), Math.Min(260, r.Width - px - 16), 20);
            edit.KeyDown += delegate(object s, KeyEventArgs k) { if (k.KeyCode == Keys.Enter) { k.SuppressKeyPress = true; EndEdit(true); } else if (k.KeyCode == Keys.Escape) { k.SuppressKeyPress = true; EndEdit(false); } };
            edit.LostFocus += delegate { EndEdit(true); };
            Controls.Add(edit); edit.Focus(); int dot = i.IsDir ? -1 : i.Name.LastIndexOf('.'); if (dot > 0) edit.Select(0, dot); else edit.SelectAll(); Invalidate();
        }
        void EndEdit(bool commit)
        {
            if (edit == null) return; TextBox t = edit; ViewItem i = editing; edit = null; editing = null; string s = t.Text; bool had = t.Focused; Controls.Remove(t); t.Dispose(); if (had) Focus(); Invalidate();
            if (commit && s != i.Name && s.Trim().Length > 0) Renamed(i, s);
        }
        protected override void Dispose(bool d) { if (d) tip.Dispose(); base.Dispose(d); }
    }

    /// <summary>File-item behaviour shared by the desktop and explorer: listing, menus and keyboard commands.</summary>
    internal static class FileItems
    {
        public static readonly string[] Columns = { "Name", "Size", "Type", "Date modified" };
        static readonly Dictionary<string, string> types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string TypeName(string path, bool dir)
        {
            if (dir) return "File Folder"; string ext = Path.GetExtension(path), t; if (types.TryGetValue(ext, out t)) return t;
            Native.SHFILEINFO fi = new Native.SHFILEINFO(); Native.SHGetFileInfo("x" + ext, 0x80, ref fi, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.SHFILEINFO)), 0x410); return types[ext] = fi.szTypeName ?? "";
        }
        public static ViewItem Make(FileSystemInfo f)
        {
            ViewItem i = new ViewItem(); i.Path = f.FullName; i.IsDir = (f.Attributes & FileAttributes.Directory) != 0; i.Name = f.Name; i.Faded = (f.Attributes & FileAttributes.Hidden) != 0; i.Time = f.LastWriteTime;
            string ext = i.IsDir ? "" : Path.GetExtension(f.Name); bool link = Util.Same(ext, ".lnk") || Util.Same(ext, ".url") || Util.Same(ext, ".pif");
            if (!i.IsDir && f.Name.Length > ext.Length && (link || !Settings.ShowExtensions)) i.Name = f.Name.Substring(0, f.Name.Length - ext.Length);
            FileInfo fi = f as FileInfo; if (fi != null) i.Size = fi.Length;
            string type = TypeName(f.FullName, i.IsDir); i.Detail = i.IsDir ? type : type + ", " + Util.FormatSize(i.Size); i.Cols = new string[] { i.IsDir ? "" : Util.FormatSize(i.Size), type, i.Time.ToString("g") }; return i;
        }
        public static List<ViewItem> List(string dir)
        {
            List<ViewItem> r = new List<ViewItem>();
            foreach (FileSystemInfo f in new DirectoryInfo(dir).GetFileSystemInfos())
            {
                bool hid = (f.Attributes & FileAttributes.Hidden) != 0, sys = (f.Attributes & FileAttributes.System) != 0;
                if (hid && sys ? !Settings.ShowSystemFiles : hid && !Settings.ShowHidden) continue; if (Util.Same(f.Name, "desktop.ini") && !Settings.ShowSystemFiles) continue;
                try { r.Add(Make(f)); } catch (IOException) { } // vanished while listing
            }
            return r;
        }
        public static void Sort(List<ViewItem> l, int col, bool desc)
        {
            l.Sort(delegate(ViewItem a, ViewItem b)
            {
                if (a.IsDir != b.IsDir) return a.IsDir ? -1 : 1; int c = 0;
                if (col == 1) c = a.Size.CompareTo(b.Size); else if (col == 2) c = string.Compare(a.Cols[1], b.Cols[1], StringComparison.CurrentCultureIgnoreCase); else if (col == 3) c = a.Time.CompareTo(b.Time);
                if (c == 0) c = Native.StrCmpLogicalW(a.Name, b.Name); return desc ? -c : c;
            });
        }
        /// <summary>Keeps a hidden extension when the user renames only the visible part.</summary>
        public static string FullName(ViewItem i, string typed) { string real = Path.GetFileName(i.Path); return !i.IsDir && real != i.Name && real.StartsWith(i.Name, StringComparison.OrdinalIgnoreCase) ? typed + real.Substring(i.Name.Length) : typed; }
        public static List<string> Paths(List<ViewItem> l) { List<string> r = new List<string>(); foreach (ViewItem i in l) if (i.Path.Length > 0 && !i.Path.StartsWith("::")) r.Add(i.Path); return r; }

        public static bool Key(ItemView v, KeyEventArgs e, string dir)
        {
            List<string> p = Paths(v.Selection);
            if (e.Control && e.KeyCode == Keys.C) FileOps.SetClipboard(p, false); else if (e.Control && e.KeyCode == Keys.X) FileOps.SetClipboard(p, true);
            else if (e.Control && e.KeyCode == Keys.V) { if (dir == null) return false; FileOps.Paste(v, dir); }
            else if (e.KeyCode == Keys.Delete) FileOps.Delete(v, p, e.Shift);
            else if (e.Alt && e.KeyCode == Keys.Enter) { if (v.Selection.Count > 0) Shell.Start(v, v.Selection[0].Path, null, null, "properties"); else return false; }
            else return false; e.Handled = true; e.SuppressKeyPress = true; return true;
        }
        public static void Menu(ItemView v, ViewItem hit, Point at, MethodInvoker open)
        {
            List<string> p = new List<string>(); foreach (ViewItem s in v.Selection) if (s.Path.Length > 0) p.Add(s.Path); if (p.Count == 0) return;
            if (Settings.ClassicContextMenu || Util.ShiftDown || p[0].StartsWith("::")) { Classic(v, p, hit, at); return; }
            ContextMenuStrip m = Ui.Menu(); ToolStripItemCollection t = m.Items; string one = p[0]; bool dir = hit.IsDir; string ext = Path.GetExtension(one).ToLowerInvariant();
            Ui.Item(t, "Open", "open", open).Font = Theme.Bold;
            if (dir) Ui.Item(t, "Open in new window", "max", delegate { Shell.Explore(one); });
            if (!dir && (ext == ".exe" || ext == ".lnk" || ext == ".bat" || ext == ".cmd" || ext == ".msc" || ext == ".cpl")) Ui.Item(t, "Run as...", "user", delegate { Shell.Start(v, one, "", Shell.SafeDir(one), "runas"); });
            if (!dir) Ui.Item(t, "Open with...", "programs", delegate { Shell.Start(v, "rundll32.exe", "shell32.dll,OpenAs_RunDLL " + one, null, null); });
            Ui.Sep(t); Ui.Item(t, "Cut", "cut", delegate { FileOps.SetClipboard(p, true); }); Ui.Item(t, "Copy", "copy", delegate { FileOps.SetClipboard(p, false); });
            if (dir) Ui.Item(t, "Paste into folder", "paste", delegate { FileOps.Paste(v, one); }).Enabled = FileOps.CanPaste();
            Ui.Sep(t); ToolStripMenuItem send = Ui.Item(t, "Send to", "forward", null);
            Ui.Item(send.DropDownItems, "Desktop (create shortcut)", "desktop", delegate { foreach (string s in p) FileOps.MakeShortcut(v, s, Places.DesktopDir); });
            foreach (DriveInfo d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Removable || d.DriveType == DriveType.Network || d.DriveType == DriveType.CDRom && Util.Same(d.Name, Burner.Drive)) { string root = d.Name; Ui.Item(send.DropDownItems, "Drive " + root, Ico.ForDrive(root), delegate { FileOps.Transfer(v, p.ToArray(), root, false); }); }
            Ui.Item(send.DropDownItems, "My Documents", "documents", delegate { FileOps.Transfer(v, p.ToArray(), Places.Documents, false); });
            if (Directory.Exists(Places.SendTo)) foreach (string s in Directory.GetFiles(Places.SendTo, "*.lnk")) { string ln = s; string q = ""; foreach (string f in p) q += Util.Quote(f) + " "; Ui.Item(send.DropDownItems, Path.GetFileNameWithoutExtension(ln), null, delegate { Shell.Start(v, ln, q.Trim(), null, null); }); }
            ((ToolStripDropDownMenu)send.DropDown).Renderer = m.Renderer;
            Ui.Item(t, "Create shortcut", "add", delegate { foreach (string s in p) FileOps.MakeShortcut(v, s, Shell.SafeDir(s) ?? Places.DesktopDir); });
            Ui.Item(t, "Delete", "delete", delegate { FileOps.Delete(v, p, false); }); if (p.Count == 1) Ui.Item(t, "Rename", "rename", delegate { v.BeginEdit(hit); });
            Ui.Sep(t); Ui.Item(t, "All Windows options...", "more", delegate { Classic(v, p, hit, at); }); Ui.Item(t, "Properties", "props", delegate { if (p.Count == 1) Shell.Start(v, one, null, null, "properties"); else Classic(v, p, hit, at); });
            m.Show(at);
        }
        static void Classic(ItemView v, List<string> p, ViewItem hit, Point at)
        {
            // The shell can only build one menu for items that share a parent folder.
            string par = p[0].StartsWith("::") ? "" : Shell.SafeDir(p[0]); List<string> same = p.FindAll(delegate(string s) { return Util.Same(s.StartsWith("::") ? "" : Shell.SafeDir(s), par); });
            if (par == "") same = p.GetRange(0, 1);
            if (NativeMenu.Show(v, same, at) == "rename") v.BeginEdit(hit);
        }
        public static void NewMenu(ToolStripItemCollection t, ItemView v, string dir, ItemEvent created)
        {
            ToolStripMenuItem n = Ui.Item(t, "New", "add", null); n.DropDown.Renderer = new MenuSkin();
            Ui.Item(n.DropDownItems, "Folder", "folder", delegate { string p = FileOps.NewFolder(v, dir); if (p != null) { ViewItem i = new ViewItem(); i.Path = p; created(i); } });
            Ui.Item(n.DropDownItems, "Shortcut...", "add", delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Title = "Choose the item the shortcut should open"; d.DereferenceLinks = true; if (d.ShowDialog() == DialogResult.OK) FileOps.MakeShortcut(v, d.FileName, dir); } });
            Ui.Sep(n.DropDownItems);
            string[] kinds = { "Text Document|.txt|text", "Bitmap Image|.bmp|image", "Rich Text Document|.rtf|word" };
            foreach (string k in kinds)
            {
                string[] f = k.Split('|');
                Ui.Item(n.DropDownItems, f[0], f[2], delegate
                {
                    string p = FileOps.Unique(dir, "New " + f[0], f[1]);
                    try { File.WriteAllText(p, f[1] == ".rtf" ? "{\\rtf1}" : ""); ViewItem i = new ViewItem(); i.Path = p; created(i); }
                    catch (IOException e) { Msg.Show(v, "New file", e.Message, "error"); } catch (UnauthorizedAccessException e) { Msg.Show(v, "New file", e.Message, "error"); }
                });
            }
            Ui.Sep(n.DropDownItems); Ui.Item(n.DropDownItems, "More (Windows menu)...", "more", delegate { NativeMenu.ShowBackground(v, dir, Cursor.Position); });
        }
    }
}
