using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XPerienceME
{
    internal interface IThemed { void OnTheme(); }

    internal static class Ui
    {
        public static void Restyle(Control c)
        {
            IThemed t = c as IThemed;
            if (t != null) t.OnTheme(); else { c.BackColor = Theme.Back; c.ForeColor = Theme.Text; c.Font = Theme.Font; }
            foreach (Control k in c.Controls) Restyle(k);
            c.Invalidate();
        }
        public static ContextMenuStrip Menu()
        {
            ContextMenuStrip m = new ContextMenuStrip(); MenuSkin skin = new MenuSkin(); m.Renderer = skin; m.Opening += delegate { skin.Snap(); }; m.Disposed += delegate { skin.Clear(); }; m.Font = Theme.Font; m.ShowImageMargin = true; m.ImageScalingSize = new Size(16, 16);
            m.Closed += delegate { System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 2000; t.Tick += delegate { t.Dispose(); m.Dispose(); }; t.Start(); };
            return m;
        }
        public static ToolStripMenuItem Item(ToolStripItemCollection into, string text, string glyph, MethodInvoker act)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text); i.ForeColor = Theme.Text; i.Padding = new Padding(0, 3, 0, 3);
            if (glyph != null) i.Image = Ico.Has(glyph) ? Ico.Get(glyph, 16) : Ico.Glyph(glyph, 16, Theme.Text);
            if (act != null) i.Click += delegate { act(); };
            into.Add(i); return i;
        }
        public static ToolStripMenuItem Check(ToolStripItemCollection into, string text, bool on, MethodInvoker act) { return Item(into, text, on ? "check" : null, act); }
        public static void Sep(ToolStripItemCollection into) { if (into.Count > 0 && !(into[into.Count - 1] is ToolStripSeparator)) into.Add(new ToolStripSeparator()); }
        public static void Drag(Form f) { Native.ReleaseCapture(); Native.SendMessage(f.Handle, Native.WM_NCLBUTTONDOWN, new IntPtr(2), IntPtr.Zero); }
    }

    internal class MenuSkin : ToolStripRenderer
    {
        class Sheet { public Rectangle At; public Bitmap Back; } Bitmap behind; readonly System.Collections.Generic.Dictionary<ToolStrip, Sheet> sheets = new System.Collections.Generic.Dictionary<ToolStrip, Sheet>();
        public void Snap() { Clear(); behind = Glass.Snap(); }
        public void Clear() { foreach (Sheet s in sheets.Values) if (s.Back != null) s.Back.Dispose(); sheets.Clear(); if (behind != null) behind.Dispose(); behind = null; }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            ToolStrip t = e.ToolStrip; Sheet s; if (!sheets.TryGetValue(t, out s)) sheets[t] = s = new Sheet();
            if (s.At != t.Bounds) { s.At = t.Bounds; if (s.Back != null) s.Back.Dispose(); s.Back = behind == null ? null : Glass.Behind(behind, t.Bounds, Theme.Surface, Glass.Alpha + 20); int r = Theme.Radius(8); Region old = t.Region; t.Region = r == 0 ? null : new Region(Theme.Round(new RectangleF(0, 0, t.Width, t.Height), r)); if (old != null) old.Dispose(); }
            if (s.Back != null) e.Graphics.DrawImage(s.Back, new Rectangle(Point.Empty, s.Back.Size)); else using (SolidBrush b = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { Theme.Stroke(e.Graphics, Theme.Border, new Rectangle(Point.Empty, e.ToolStrip.Size), Theme.Radius(8)); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected && e.Item.Enabled) Theme.Fill(e.Graphics, Theme.Hover, new Rectangle(4, 1, e.Item.Width - 7, e.Item.Height - 2), Theme.Radius(5));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Mix(Theme.Surface, Theme.Sub, 0.55); base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Sub; base.OnRenderArrow(e); }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) { if (e.Image != null) { Rectangle r = e.ImageRectangle; r.Offset(3, -2); e.Graphics.DrawImage(e.Image, r); } }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2); }
    }

    internal class Paintable : Control, IThemed
    {
        protected bool hot, down;
        public Paintable() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        public virtual void OnTheme() { Font = Theme.Font; Invalidate(); }
        protected Color Under { get { return Parent == null ? Theme.Back : Parent.BackColor; } }
        protected override void OnPaintBackground(PaintEventArgs e) { Color u = Under; if (u.ToArgb() == Theme.Back.ToArgb()) Glass.Fill(this, e.Graphics, e.ClipRectangle, u); else using (SolidBrush b = new SolidBrush(u)) e.Graphics.FillRectangle(b, ClientRectangle); }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; if (CanSelect) Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected bool Ring { get { return Focused && ShowFocusCues; } }
    }

    internal class GlassPanel : Panel
    {
        public GlassPanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); }
    }
    internal class GlassFlow : FlowLayoutPanel
    {
        public GlassFlow() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); }
    }
    internal class GlassPicture : PictureBox { protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); } }

    internal class FlatButton : Paintable, IButtonControl
    {
        public string Glyph, Icon = null; public bool Primary, Quiet, Toggled, Dangerous, AlignLeft, Chevron; DialogResult dr;
        public FlatButton() { SetStyle(ControlStyles.Selectable, true); SetStyle(ControlStyles.StandardClick, true); Font = Theme.Font; Height = 30; TabStop = true; }
        public FlatButton(string text, string gl, EventHandler click) : this() { Text = text; Glyph = gl; if (click != null) Click += click; Width = Measure(); }
        public int Measure() { return (Text.Length > 0 ? TextRenderer.MeasureText(Text, Theme.Font).Width + 18 : 14) + (Glyph != null || Icon != null ? 20 : 0) + (Chevron ? 16 : 0); }
        public DialogResult DialogResult { get { return dr; } set { dr = value; } }
        public void NotifyDefault(bool v) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { Form f = FindForm(); if (dr != DialogResult.None && f != null) f.DialogResult = dr; base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; PerformClick(); } base.OnKeyDown(e); }
        protected override bool ProcessMnemonic(char c) { if (IsMnemonic(c, Text) && Enabled && Visible) { PerformClick(); return true; } return base.ProcessMnemonic(c); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle r = ClientRectangle; int rad = Theme.Radius(6);
            Color face = Primary ? (Dangerous ? Theme.Danger : Theme.Accent) : Theme.Card, fg = Primary ? Theme.On(face) : Theme.Text;
            if (!Enabled) { fg = Theme.Mix(Theme.Surface, Theme.Sub, Settings.Glass ? 0.68 : 0.55); face = Primary ? Theme.Border : face; }
            else if (Primary) face = Theme.Mix(face, Color.Black, down ? 0.18 : hot ? 0.08 : 0);
            else if (Toggled) face = Theme.Select; else if (down) face = Theme.Press; else if (hot) face = Theme.Hover;
            if (!Quiet || ((hot || Toggled || down) && Enabled)) Theme.Fill(g, face, r, rad);
            if (!Quiet && !Primary) Theme.Stroke(g, Theme.CardLine, r, rad);
            if (Ring) Theme.Stroke(g, Primary ? fg : Theme.Accent, Rectangle.Inflate(r, -2, -2), rad);
            int x = AlignLeft ? 10 : 0;
            if (Glyph != null || Icon != null)
            {
                Rectangle ir = Text.Length == 0 ? r : new Rectangle(9, 0, 16, r.Height); x = Text.Length == 0 ? 0 : 28;
                if (Icon != null) g.DrawImage(Ico.Get(Icon, 16), ir.X + (ir.Width - 16) / 2, ir.Y + (ir.Height - 16) / 2, 16, 16); else Ico.DrawGlyph(g, Glyph, ir, 16, fg);
            }
            Rectangle tr = new Rectangle(x, 0, r.Width - x - (Chevron ? 20 : x > 0 && !AlignLeft ? 6 : 0), r.Height);
            if (Chevron) Ico.DrawGlyph(g, "down", new Rectangle(r.Right - 20, 0, 14, r.Height), 10, Theme.Sub);
            if (Text.Length > 0) Theme.Draw(g, Text, Font, tr, fg, (x > 0 || AlignLeft ? Theme.Left : Theme.Center) & ~TextFormatFlags.NoPrefix | (ShowKeyboardCues ? 0 : TextFormatFlags.HidePrefix));
        }
    }

    internal class Toggle : Paintable
    {
        bool on; public event EventHandler Changed;
        public Toggle(bool v) { on = v; Size = new Size(44, 22); SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public bool Checked { get { return on; } set { on = value; Invalidate(); } }
        void Flip() { on = !on; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { Flip(); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Flip(); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = new Rectangle(1, 1, 42, 20); Graphics g = e.Graphics;
            Theme.Fill(g, on ? Theme.Accent : Theme.Surface, r, 10); if (!on) Theme.Stroke(g, Theme.Sub, r, 10); if (Ring) Theme.Stroke(g, Theme.Text, ClientRectangle, 11);
            g.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush b = new SolidBrush(on ? Theme.OnAccent : Theme.Sub)) g.FillEllipse(b, on ? 25 : 5, 5, 12, 12);
        }
    }

    internal class Slider : Paintable
    {
        public int Min, Max; int val; public event EventHandler Changed, Released; public string Suffix = "";
        public Slider(int min, int max, int v) { Min = min; Max = Math.Max(min + 1, max); val = Util.Clamp(v, Min, Max); Size = new Size(200, 24); SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public int Value { get { return val; } set { val = Util.Clamp(value, Min, Max); Invalidate(); } }
        int TrackW { get { return Width - 16 - (Suffix == null ? 0 : 46); } }
        void Set(int v, bool done) { v = Util.Clamp(v, Min, Max); if (v != val) { val = v; Refresh(); if (Changed != null) Changed(this, EventArgs.Empty); } if (done && Released != null) Released(this, EventArgs.Empty); }
        int At(int x) { return Min + (int)Math.Round((x - 8) * (double)(Max - Min) / TrackW); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Set(At(e.X), false); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Set(At(e.X), false); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Set(val, true); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { int st = Math.Max(1, (Max - Min) / 20); if (e.KeyCode == Keys.Left) Set(val - st, true); if (e.KeyCode == Keys.Right) Set(val + st, true); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; int w = TrackW, y = Height / 2, x = 8 + (int)((val - Min) * (double)w / (Max - Min));
            Theme.Fill(g, Theme.Border, new Rectangle(8, y - 2, w, 4), 2); Theme.Fill(g, Theme.Accent, new Rectangle(8, y - 2, x - 8, 4), 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, x - 8, y - 8, 15, 15);
            using (SolidBrush b = new SolidBrush(Ring || hot ? Theme.Mix(Theme.Accent, Color.White, .35) : Theme.OnAccent)) g.FillEllipse(b, x - 4, y - 4, 7, 7);
            if (Suffix != null) Theme.Draw(g, val + Suffix, Theme.Font, new Rectangle(w + 18, 0, 46, Height), Theme.Sub, Theme.Left);
        }
    }

    internal class Dropdown : FlatButton
    {
        public string[] Options; int idx; public event EventHandler Changed;
        public Dropdown(string[] o, int sel) { Options = o; Chevron = true; AlignLeft = true; Width = 200; Index = sel; }
        public int Index { get { return idx; } set { idx = value; Text = idx >= 0 && idx < Options.Length ? Options[idx].Replace("&", "&&") : ""; } }
        protected override void OnClick(EventArgs e)
        {
            ContextMenuStrip m = Ui.Menu(); m.MaximumSize = new Size(0, 420);
            for (int i = 0; i < Options.Length; i++) { int k = i; Ui.Check(m.Items, Options[i].Replace("&", "&&"), i == idx, delegate { Index = k; if (Changed != null) Changed(this, EventArgs.Empty); }); }
            m.MinimumSize = new Size(Width, 0); m.Show(this, 0, Height + 2);
        }
    }

    /// <summary>Draws its own prompt: XP's cue banner is unreliable.</summary>
    internal class PromptBox : TextBox
    {
        public string Prompt = "";
        public override Color BackColor { get { return Theme.Surface; } set { base.BackColor = value; } } // always matches the field around it
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (TextLength < 2) Invalidate(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == (Keys.Control | Keys.A)) { SelectAll(); return true; } return base.ProcessCmdKey(ref m, k); } // .NET 2.0 leaves Ctrl+A out
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0xF && TextLength == 0 && Prompt.Length > 0) using (Graphics g = Graphics.FromHwnd(Handle)) Theme.Draw(g, Prompt, Font, new Rectangle(2, 0, Width - 2, Height), Theme.Sub, Theme.Left);
        }
    }

    /// <summary>Text box with a rounded border and a prompt shown while empty.</summary>
    internal class TextField : Paintable
    {
        public readonly PromptBox Box = new PromptBox(); public string Glyph; public bool Pill; public string Prompt { get { return Box.Prompt; } set { Box.Prompt = value; Box.Invalidate(); } }
        public TextField(string prompt, string glyph)
        {
            Prompt = prompt; Glyph = glyph; Box.BorderStyle = BorderStyle.None;  Controls.Add(Box); Height = 30; OnTheme();
            Box.GotFocus += delegate { Invalidate(); }; Box.LostFocus += delegate { Invalidate(); }; Box.TextChanged += delegate { Invalidate(); };
        }
        public override string Text { get { return Box.Text; } set { Box.Text = value; } }
        public override void OnTheme() { Font = Theme.Font; Box.Font = Theme.Font; Box.BackColor = Theme.Surface; Box.ForeColor = Theme.Text; Place(); Invalidate(); }
        /// <summary>Draws the empty field into its window's picture.</summary>
        public void PaintFace(Graphics g) { g.TranslateTransform(Left, Top); OnPaint(new PaintEventArgs(g, ClientRectangle)); g.ResetTransform(); Theme.Draw(g, Box.Prompt, Font, new Rectangle(Left + Box.Left + 2, Top + Box.Top, Box.Width - 2, Box.Height), Theme.Sub, Theme.Left); }
        void Place() { int x = (Glyph == null ? 9 : 30) + (Pill ? 8 : 0); Box.SetBounds(x, (Height - Box.PreferredHeight) / 2 + 1, Math.Max(10, Width - x - 9), Box.PreferredHeight); }
        protected override void OnResize(EventArgs e) { Place(); base.OnResize(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); }
        protected override void OnGotFocus(EventArgs e) { Box.Focus(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            int rad = Pill && Settings.CornerRadius > 0 ? Height / 2 : Theme.Radius(6); Theme.Fill(e.Graphics, Theme.Surface, ClientRectangle, rad); Theme.Stroke(e.Graphics, Box.Focused ? Theme.Accent : Theme.Border, ClientRectangle, rad);
            if (Glyph != null) Ico.DrawGlyph(e.Graphics, Glyph, new Rectangle(Pill ? 14 : 8, 0, 16, Height), 16, Theme.Sub);
        }
    }

    internal class Swatch : Paintable
    {
        public Color Value; public bool Selected;
        public Swatch(Color c) { Value = c; Size = new Size(30, 30); SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Fill(e.Graphics, Value, new Rectangle(3, 3, 24, 24), Theme.Radius(5)); Theme.Stroke(e.Graphics, Theme.Mix(Value, Theme.Text, .25), new Rectangle(3, 3, 24, 24), Theme.Radius(5));
            if (Selected || hot || Ring) Theme.Stroke(e.Graphics, Selected ? Theme.Text : Theme.Sub, ClientRectangle, Theme.Radius(7));
        }
    }

    internal class TextLabel : Paintable
    {
        public bool Muted, Heading, Strong;
        public TextLabel(string t) { Text = t; Height = 20; }
        public Font Face { get { return Heading ? Theme.Head : Strong ? Theme.Bold : Theme.Font; } }
        public int HeightFor(int w) { return TextRenderer.MeasureText(Text, Face, new Size(w, 10000), Theme.Wrap).Height + 2; }
        protected override void OnPaint(PaintEventArgs e) { Theme.Draw(e.Graphics, Text, Face, ClientRectangle, Muted ? Theme.Sub : Theme.Text, Theme.Wrap); }
    }

    /// <summary>Borderless window with a themed title bar, rounded corners, edge resizing and correct maximise behaviour.</summary>
    internal class ChromeForm : Form, IThemed, IGlass
    {
        public const int TitleH = 38;
        public bool Resizable = true, ShowMin = true; public string TitleIcon = "folder"; public string Subtitle = "";
        int hotBtn = -1, downBtn = -1; bool active = true;
        public ChromeForm()
        {
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(6, TitleH, 6, 6); BackColor = Theme.Back; ForeColor = Theme.Text; Font = Theme.Font;
        }
        Bitmap mica; Rectangle micaAt; bool moving;
        /// <summary>The wallpaper showing through this window. It stays put during a drag and lines up again when the drag ends.</summary>
        public Bitmap Backdrop()
        {
            if (!Settings.Glass || Width < 1 || Height < 1) return null; if (mica != null && mica.Size == Size && (moving || micaAt == Bounds)) return mica;
            if (mica != null) mica.Dispose(); micaAt = Bounds; return mica = Glass.Under(Bounds, Theme.Back, Glass.Alpha);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); }
        protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); if (!moving && Visible && Settings.Glass) Invalidate(true); }
        protected override void Dispose(bool d) { base.Dispose(d); if (d && mica != null) { mica.Dispose(); mica = null; } }
        public virtual void OnTheme() { micaAt = Rectangle.Empty; BackColor = Theme.Back; ForeColor = Theme.Text; Font = Theme.Font; Shape(); }
        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ClassStyle |= 0x20000; p.Style |= 0x80000 | (ShowMin ? 0x20000 : 0) | (Resizable ? 0x10000 : 0); return p; }
        }
        protected void SetIcon(string name)
        {
            TitleIcon = name; IntPtr h = Ico.Get(name, 32).GetHicon(); // freed with the process: the form keeps using the handle
            Icon = Icon.FromHandle(h);
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Shape(); }
        protected override void OnLoad(EventArgs e)
        {
            Rectangle w = Screen.FromControl(this).WorkingArea; // small XP screens: never open larger than the space available
            if (Resizable && Left > -4000 && (Width > w.Width || Height > w.Height)) { MinimumSize = new Size(Math.Min(MinimumSize.Width, w.Width), Math.Min(MinimumSize.Height, w.Height)); Size = new Size(Math.Min(Width, w.Width), Math.Min(Height, w.Height)); Location = new Point(w.X + (w.Width - Width) / 2, w.Y + (w.Height - Height) / 2); }
            base.OnLoad(e);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Shape(); }
        void Shape()
        {
            if (!IsHandleCreated || WindowState == FormWindowState.Minimized) return;
            Region old = Region; int r = WindowState == FormWindowState.Maximized ? 0 : Settings.CornerRadius;
            if (r == 0) Region = null; else using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, Width, Height), r)) Region = new Region(p);
            if (old != null) old.Dispose();
        }
        int Buttons { get { return 1 + (Resizable ? 1 : 0) + (ShowMin ? 1 : 0); } }
        Rectangle Btn(int i) { return new Rectangle(Width - 44 * (i + 1) - 2, 2, 42, TitleH - 8); } // 0 close, then max, then min
        int BtnAt(Point p) { for (int i = 0; i < Buttons; i++) if (Btn(i).Contains(p)) return i; return -1; }
        string BtnGlyph(int i) { return i == 0 ? "close" : i == 1 && Resizable ? (WindowState == FormWindowState.Maximized ? "restore" : "max") : "min"; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = BtnAt(e.Location); if (h != hotBtn) { hotBtn = h; Invalidate(new Rectangle(0, 0, Width, TitleH)); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotBtn = downBtn = -1; Invalidate(new Rectangle(0, 0, Width, TitleH)); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { downBtn = BtnAt(e.Location); Invalidate(new Rectangle(0, 0, Width, TitleH)); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int d = downBtn; downBtn = -1; Invalidate(new Rectangle(0, 0, Width, TitleH));
            if (e.Button == MouseButtons.Left && d >= 0 && d == BtnAt(e.Location))
            {
                string g = BtnGlyph(d);
                if (g == "close") Close(); else if (g == "min") WindowState = FormWindowState.Minimized;
                else WindowState = g == "max" ? FormWindowState.Maximized : FormWindowState.Normal;
            }
            base.OnMouseUp(e);
        }
        protected override void OnActivated(EventArgs e) { active = true; Invalidate(); base.OnActivated(e); }
        protected override void OnDeactivate(EventArgs e) { active = false; Invalidate(); base.OnDeactivate(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(new Rectangle(0, 0, Width, TitleH)); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImage(Ico.Get(TitleIcon, 16), 12, 11, 16, 16);
            Theme.Draw(g, Text, Theme.Bold, new Rectangle(34, 0, Width - 44 * Buttons - 44, TitleH), active ? Theme.Text : Theme.Sub, Theme.Left);
            for (int i = 0; i < Buttons; i++)
            {
                Rectangle r = Btn(i); bool h = hotBtn == i; Color fg = active ? Theme.Text : Theme.Sub;
                if (h) { Theme.Fill(g, i == 0 ? (downBtn == i ? Theme.Mix(Theme.Danger, Color.Black, .2) : Theme.Danger) : downBtn == i ? Theme.Press : Theme.Hover, r, Theme.Radius(6)); if (i == 0) fg = Color.White; }
                Ico.DrawGlyph(g, BtnGlyph(i), r, 14, fg);
            }
            if (WindowState != FormWindowState.Maximized) Theme.Stroke(g, active ? Theme.Mix(Theme.Border, Theme.Accent, .55) : Theme.Border, ClientRectangle, Settings.CornerRadius);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Settings.ChangedMessage) { Settings.Load(); Theme.Apply(); Ui.Restyle(this); SettingsChanged(); }
            if (m.Msg == 0x231) moving = true; if (m.Msg == 0x232) { moving = false; if (micaAt != Bounds) Invalidate(true); } if (m.Msg == Native.WM_SETTINGCHANGE) { micaAt = Rectangle.Empty; Invalidate(true); }
            if (m.Msg == Native.WM_NCHITTEST)
            {
                Point p = PointToClient(Native.PointFrom(m.LParam)); const int b = 6;
                if (Resizable && WindowState == FormWindowState.Normal)
                {
                    bool l = p.X < b, r = p.X >= Width - b, t = p.Y < b, d = p.Y >= Height - b;
                    int h = t ? (l ? 13 : r ? 14 : 12) : d ? (l ? 16 : r ? 17 : 15) : l ? 10 : r ? 11 : 0;
                    if (h != 0) { m.Result = new IntPtr(h); return; }
                }
                m.Result = new IntPtr(p.Y < TitleH && BtnAt(p) < 0 ? 2 : 1); return;
            }
            if (m.Msg == Native.WM_GETMINMAXINFO)
            {
                Native.MINMAXINFO i = (Native.MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(Native.MINMAXINFO)); Screen s = Screen.FromHandle(Handle);
                i.MaxPosition.X = s.WorkingArea.X - s.Bounds.X; i.MaxPosition.Y = s.WorkingArea.Y - s.Bounds.Y; i.MaxSize.X = s.WorkingArea.Width; i.MaxSize.Y = s.WorkingArea.Height;
                i.MinTrack.X = MinimumSize.Width; i.MinTrack.Y = MinimumSize.Height; Marshal.StructureToPtr(i, m.LParam, false); return;
            }
            // Keep the caption painted by us even when the visual style tries to draw it.
            if (m.Msg == 0x85 || m.Msg == 0xAE || m.Msg == 0xAF) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == 0x86) { m.Result = new IntPtr(1); return; }
            base.WndProc(ref m);
        }
        protected virtual void SettingsChanged() { }
    }

    internal class Msg : ChromeForm
    {
        Msg(string title, string text, string icon, string ok, string cancel, bool danger)
        {
            Text = title; Resizable = false; ShowMin = false; SetIcon(icon); ShowInTaskbar = false; BackColor = Theme.Back;
            int w = 420, tw = w - 100; Size m = TextRenderer.MeasureText(text, Theme.Font, new Size(tw, 2000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); int th = Math.Max(48, m.Height + 6);
            ClientSize = new Size(w, TitleH + th + 76);
            PictureBox p = new GlassPicture(); p.Image = Ico.Get(icon, 48); p.SetBounds(22, TitleH + 10, 48, 48); Controls.Add(p);
            TextLabel l = new TextLabel(text); l.SetBounds(84, TitleH + 14, tw, th); Controls.Add(l);
            FlatButton b = new FlatButton(ok, null, null); b.Primary = true; b.Dangerous = danger; b.Width = Math.Max(90, b.Width); b.DialogResult = DialogResult.OK; Controls.Add(b);
            int x = w - 18 - b.Width; int y = ClientSize.Height - 46;
            if (cancel != null) { FlatButton c = new FlatButton(cancel, null, null); c.Width = Math.Max(90, c.Width); c.DialogResult = DialogResult.Cancel; c.Location = new Point(w - 18 - c.Width, y); x = c.Left - 8 - b.Width; Controls.Add(c); CancelButton = c; }
            else CancelButton = b;
            b.Location = new Point(x, y); AcceptButton = b; ActiveControl = b;
        }
        static DialogResult Run(IWin32Window owner, Msg f)
        {
            using (f)
            {
                Form o = owner as Form; Control c = owner as Control; if (o == null && c != null) o = c.FindForm();
                if (o == null || o is DesktopForm || o is Taskbar) { f.TopMost = true; f.Shown += delegate { Native.ForceForeground(f.Handle); }; return f.ShowDialog(); }
                f.StartPosition = FormStartPosition.CenterParent; return f.ShowDialog(o);
            }
        }
        public static void Show(IWin32Window owner, string title, string text, string icon) { Run(owner, new Msg(title, text, icon, "OK", null, false)); }
        public static bool Confirm(IWin32Window owner, string title, string text, string ok, bool danger) { return Run(owner, new Msg(title, text, danger ? "warning" : "help", ok, "Cancel", danger)) == DialogResult.OK; }
    }
}
