using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>One page of settings: a scrolling column of labelled rows.</summary>
    internal class SettingsPage : Panel, IThemed, IUnder
    {
        readonly List<Control[]> rows = new List<Control[]>(); // label, description, editor (any may be null)
        int scroll, contentH, grab = -1; bool overBar;
        public SettingsPage() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Dock = DockStyle.Fill; OnTheme(); }
        /// <summary>How far down the page is scrolled.</summary>
        public int Scrolled { get { return scroll; } set { int v = Util.Clamp(value, 0, Math.Max(0, contentH - ClientSize.Height)); if (v == scroll) return; scroll = v; PerformLayout(); Invalidate(true); Update(); } }
        Rectangle Thumb { get { int h = ClientSize.Height; if (contentH <= h || h < 40) return Rectangle.Empty; int t = Math.Max(36, h * h / contentH); return new Rectangle(ClientSize.Width - 10, (h - t) * scroll / (contentH - h), 6, t); } }
        protected override void OnPaint(PaintEventArgs e) { Rectangle t = Thumb; if (!t.IsEmpty) Theme.Fill(e.Graphics, Theme.Mix(Theme.Back, Theme.Sub, overBar || grab >= 0 ? .75 : .4), t, 3); base.OnPaint(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { Scrolled = scroll - Math.Sign(e.Delta) * 96; base.OnMouseWheel(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Rectangle t = Thumb; if (!t.IsEmpty && e.X >= t.X - 6) { if (e.Y >= t.Y && e.Y < t.Bottom) grab = e.Y - t.Y; else Scrolled = scroll + (e.Y < t.Y ? -1 : 1) * ClientSize.Height * 8 / 10; } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { Rectangle t = Thumb; bool o = !t.IsEmpty && e.X >= t.X - 6; if (o != overBar) { overBar = o; Invalidate(); } if (grab >= 0 && !t.IsEmpty) Scrolled = (e.Y - grab) * (contentH - ClientSize.Height) / Math.Max(1, ClientSize.Height - t.Height); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { grab = -1; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { overBar = false; Invalidate(); base.OnMouseLeave(e); }
        void Reveal(Control c) { int y = PointToClient(c.PointToScreen(Point.Empty)).Y; if (y < 0) Scrolled = scroll + y - 20; else if (y + c.Height > ClientSize.Height) Scrolled = scroll + y + c.Height - ClientSize.Height + 20; }
        void Watch(Control c) { c.Enter += delegate { if (MouseButtons == MouseButtons.None) Reveal(c); }; }
        readonly List<Rectangle> cards = new List<Rectangle>();
        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Fill(this, e.Graphics, e.ClipRectangle, BackColor); }
        public void PaintUnder(Graphics g) { foreach (Rectangle c in cards) if (c.Bottom > 0 && c.Y < Height) { Theme.Fill(g, Theme.Card, c, Theme.Radius(8)); Theme.Stroke(g, Theme.CardLine, c, Theme.Radius(8)); } }
        /// <summary>A row of cards that wraps, as tall as it needs to be.</summary>
        public FlowLayoutPanel Cards() { FlowLayoutPanel f = new GlassFlow(); f.Tag = "fill"; f.BackColor = Theme.Back; return f; }
        public void OnTheme() { BackColor = Theme.Back; ForeColor = Theme.Text; Font = Theme.Font; }
        public void Title(string t, string d) { TextLabel l = new TextLabel(t); l.Heading = true; Put(l, d, null); }
        public void Section(string t) { TextLabel l = new TextLabel(t); l.Strong = true; Put(l, null, null); }
        public void Row(string t, string d, Control c) { Put(new TextLabel(t), d, c); }
        public void Wide(Control c) { Put(null, null, c); }
        void Put(TextLabel l, string d, Control c) { TextLabel m = null; if (!string.IsNullOrEmpty(d)) { m = new TextLabel(d); m.Muted = true; } rows.Add(new Control[] { l, m, c }); foreach (Control x in new Control[] { l, m, c }) if (x != null) { Controls.Add(x); if (x == c) Watch(x); } }
        public void Check(string t, string d, bool on, Setter<bool> set) { Toggle g = new Toggle(on); g.Changed += delegate { set(g.Checked); Settings.Save(); }; Row(t, d, g); }
        public void Slide(string t, string d, int lo, int hi, int v, string suffix, Setter<int> set) { Slider s = new Slider(lo, hi, v); s.Suffix = suffix; s.Width = 240; s.Released += delegate { set(s.Value); Settings.Save(); }; Row(t, d, s); }
        public Dropdown Pick(string t, string d, string[] o, int sel, Setter<int> set) { Dropdown x = new Dropdown(o, sel); x.Changed += delegate { set(x.Index); }; Row(t, d, x); return x; }
        public void Link(string t, string d, string button, MethodInvoker go) { Row(t, d, new FlatButton(button, null, delegate { go(); })); }
        protected override void OnLayout(LayoutEventArgs e)
        {
            int w = Math.Min(760, ClientSize.Width - 48), y = 14 - scroll, x = 24; if (w < 100) return; cards.Clear();
            foreach (Control[] r in rows)
            {
                TextLabel l = (TextLabel)r[0], d = (TextLabel)r[1]; Control c = r[2]; if (l == null && c != null) { if (c.Tag as string == "fill") { int count = c.Controls.Count, cw0 = count == 0 ? 1 : c.Controls[0].Width + c.Controls[0].Margin.Horizontal, ch0 = count == 0 ? 0 : c.Controls[0].Height + c.Controls[0].Margin.Vertical, per = Math.Max(1, w / cw0); c.Size = new Size(w, (count + per - 1) / per * ch0); } c.Location = new Point(x, y); y += c.Height + 12; continue; }
                if (l.Text.Length > 0 && c != null)
                {
                    // A setting: text on the left, its control on the right, on a card.
                    int iw = Math.Max(60, w - c.Width - 48), lh = l.HeightFor(iw), dh = d == null ? 0 : d.HeightFor(iw), th = Math.Max(lh + dh, c.Height) + 20; cards.Add(new Rectangle(x, y, w, th)); int ty = y + (th - lh - dh) / 2; l.SetBounds(x + 16, ty, iw, lh); if (d != null) d.SetBounds(x + 16, ty + lh, iw, dh); c.Location = new Point(x + w - c.Width - 16, y + (th - c.Height) / 2); y += th + 5; continue;
                }
                int cw = c == null ? 0 : c.Width + 16, tw = Math.Max(140, w - cw), h = l.HeightFor(tw), top = y; if (l.Strong) y += 10; if (c != null && d == null) y += Math.Max(0, (c.Height - h) / 2); l.SetBounds(x, y, tw, h); y += h; if (d != null) { int dh = d.HeightFor(tw); d.SetBounds(x, y, tw, dh); y += dh; } if (c != null) { c.Location = new Point(x + w - c.Width, top + Math.Max(0, (y - top - c.Height) / 2)); y = Math.Max(y, top + c.Height); } y += 12;
            }
            contentH = y + scroll + 10; int most = Math.Max(0, contentH - ClientSize.Height); if (scroll > most) { scroll = most; OnLayout(e); return; } base.OnLayout(e);
        }
    }
    internal delegate void Setter<T>(T v);

    internal class ControlPanel : ChromeForm
    {
        /// <summary>id -> title, icon, description. The Start menu searches these too.</summary>
        public static readonly List<KeyValuePair<string, string[]>> Index = BuildIndex();
        static List<KeyValuePair<string, string[]>> BuildIndex()
        {
            List<KeyValuePair<string, string[]>> l = new List<KeyValuePair<string, string[]>>(); string[] a = {
                "personalise|Personalise|palette|Colours, dark mode, fonts, icons", "taskbar|Taskbar|taskbar|Position, size, tray, clock", "widgets|Widgets|widgets|Weather, news and other cards", "start|Start Menu|start|Size, pinned programs, links", "desktop|Desktop|desktop|Wallpaper and icons", "explorer|Files and Folders|folder|Views, hidden files, menus", "screens|Logon and Boot|logon|Choose a style for each screen", "shell|Shell|gear|Startup, shortcuts, backup, uninstall",
                "display|Display|display|Resolution, screen saver, effects", "sound|Sound|sound|Volume and sound schemes", "mouse|Mouse|mouse|Speed, buttons, double-click", "keyboard|Keyboard|keyboard|Repeat rate and delay", "programs|Add or Remove Programs|programs|Uninstall or change programs", "datetime|Date and Time|clock|Clock, time zone, region", "system|System|system|Computer details and tools", "all|All Control Panel Items|control|Every Windows control panel" };
            foreach (string s in a) { string[] f = s.Split('|'); l.Add(new KeyValuePair<string, string[]>(f[0], new string[] { f[1], f[2], f[3] })); } return l;
        }
        class NavItem : Paintable
        {
            public string Id, Icon; public bool On; public NavItem(string id, string t, string i) { Id = id; Text = t; Icon = i; Dock = DockStyle.Top; Height = 32; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e) { Rectangle r = new Rectangle(6, 1, Width - 12, 30); if (On || hot || Ring) Theme.Fill(e.Graphics, On ? Theme.Select : Theme.Hover, r, Theme.Radius(6)); if (On) Theme.Fill(e.Graphics, Theme.Accent, new Rectangle(6, 8, 3, 16), 1); e.Graphics.DrawImage(Ico.Get(Icon, 16), 18, 8, 16, 16); Theme.Draw(e.Graphics, Text, On ? Theme.Bold : Theme.Font, new Rectangle(42, 0, Width - 50, 32), Theme.Text, Theme.Left); }
        }
        readonly Panel side = new GlassPanel(), body = new GlassPanel(); readonly List<NavItem> nav = new List<NavItem>(); string current; Control page;

        public ControlPanel(string start)
        {
            Text = "Control Panel"; SetIcon("control"); Size = new Size(940, 640); MinimumSize = new Size(680, 420); side.Dock = DockStyle.Left; side.Width = 210; side.AutoScroll = true; body.Dock = DockStyle.Fill; Controls.Add(body); Controls.Add(side);
            nav.Add(new NavItem("home", "Home", "computer")); foreach (KeyValuePair<string, string[]> k in Index) nav.Add(new NavItem(k.Key, k.Value[0], k.Value[1])); for (int i = nav.Count - 1; i >= 0; i--) { NavItem n = nav[i]; n.Click += delegate { Go(n.Id); }; side.Controls.Add(n); } for (int i = 0; i < nav.Count; i++) nav[i].TabIndex = i;
            Ui.Restyle(this); Go(nav.Exists(delegate(NavItem n) { return n.Id == start; }) ? start : "home");
        }
        protected override void SettingsChanged() { if (current == "personalise" || current == "widgets") Defer(current); }
        void Defer(string id) { BeginInvoke(new MethodInvoker(delegate { if (current == id) Go(id); })); }
        public void Go(string id)
        {
            int keep = id == current && page is SettingsPage ? ((SettingsPage)page).Scrolled : 0; current = id; foreach (NavItem n in nav) { n.On = n.Id == id; n.Invalidate(); } Control old = page; body.SuspendLayout();
            switch (id) { case "home": page = Home(); break; case "personalise": page = Personalise(); break; case "taskbar": page = TaskbarPage(); break; case "start": page = StartPage(); break; case "widgets": page = WidgetsPage(); break; case "desktop": page = DesktopPage(); break; case "explorer": page = ExplorerPage(); break; case "screens": page = ScreensPage(); break; case "shell": page = ShellPage(); break; case "display": page = DisplayPage(); break; case "sound": page = SoundPage(); break; case "mouse": page = MousePage(); break; case "keyboard": page = KeyboardPage(); break; case "programs": page = Programs(); break; case "datetime": page = DatePage(); break; case "system": page = SystemPage(); break; default: page = AllItems(); break; }
            page.Dock = DockStyle.Fill; body.Controls.Add(page); page.BringToFront(); if (old != null) { body.Controls.Remove(old); BeginInvokeDispose(old); } body.ResumeLayout(true); if (keep != 0) { page.PerformLayout(); ((SettingsPage)page).Scrolled = keep; }
        }
        void BeginInvokeDispose(Control c) { if (IsHandleCreated) BeginInvoke(new MethodInvoker(c.Dispose)); else c.Dispose(); } // the old page may be running the click that replaced it

        Control Home()
        {
            ItemView v = new ItemView(); v.Mode = ViewMode.Tiles; v.IconSize = 48; v.SingleClick = true; v.MultiSelect = false; v.AllowDrop = false; List<ViewItem> l = new List<ViewItem>(); int n = 0;
            foreach (KeyValuePair<string, string[]> k in Index) { ViewItem i = new ViewItem(); i.Name = k.Value[0]; i.Detail = k.Value[2]; i.Icon = k.Value[1]; i.Tag = k.Key; i.Group = n++ < 8 ? "Make it yours" : "Windows settings"; l.Add(i); }
            string[] more = { "Printers and Faxes|printers|Printers|Add and manage printers", "Network Connections|connect|Connections|Connections and adapters", "Scheduled Tasks|tasks|Tasks|Run programs on a schedule", "Administrative Tools|admin|AdminTools|Services, events, disks" }; foreach (string s in more) { string[] f = s.Split('|'); ViewItem i = new ViewItem(); i.Name = f[0]; i.Icon = f[1]; i.Detail = f[3]; i.Tag = Places.Find(f[2]); i.Group = "Folders"; l.Add(i); }
            v.OnTheme(); v.BackColor = Theme.Back; v.SetItems(l, false); v.Activated += delegate(ViewItem i) { Places.Place p = i.Tag as Places.Place; if (p != null) Places.Open(p, this); else Go((string)i.Tag); }; return v;
        }
        /// <summary>Drawn icons for the stock XP control panels; anything else keeps the icon it shipped with.</summary>
        static string CplIcon(string n)
        {
            n = n.ToLowerInvariant(); string[] m = { "access|accessibility", "hardware|hardware", "add or remove|programs", "admin|admin", "date|clock", "display|display", "folder|folder", "font|fonts", "game|game", "internet opt|internet", "keyboard|keyboard", "mouse|mouse", "wireless|network", "network|connect", "phone|phone", "power|power", "printer|printers", "region|region", "scanner|scanner", "schedul|tasks", "security|security", "sound|sound", "speech|sound", "system|system", "taskbar|taskbar", "user acc|user", "firewall|firewall", "automatic up|security" }; foreach (string s in m) { string[] f = s.Split('|'); if (n.IndexOf(f[0]) >= 0) return f[1]; } return null;
        }
        Control AllItems()
        {
            ItemView v = new ItemView(); v.Mode = ViewMode.Icons; v.IconSize = 48; v.SingleClick = Settings.SingleClick; v.MultiSelect = false; v.AllowDrop = false; v.EmptyText = "Windows returned no control panels."; List<ViewItem> l = new List<ViewItem>(); Cursor = Cursors.WaitCursor;
            try { foreach (Shell.NamespaceItem s in Shell.Enumerate(Places.ControlRoot, 48)) { ViewItem i = new ViewItem(); i.Name = s.Name; i.Tag = s; i.Icon = Settings.ModernIcons ? CplIcon(s.Name) : null; i.Picture = s.Icon; i.PictureSize = 48; l.Add(i); } } finally { Cursor = Cursors.Default; }
            v.OnTheme(); v.BackColor = Theme.Back; v.SetItems(l, false); v.Activated += delegate(ViewItem i) { Shell.OpenId(this, ((Shell.NamespaceItem)i.Tag).Id); }; return v;
        }

        // ---- appearance ----
        Control Personalise()
        {
            SettingsPage p = new SettingsPage(); p.Title("Personalise", "Changes apply straight away to the taskbar, Start menu and every open window."); FlowLayoutPanel f = p.Cards(); List<Theme.Preset> mine = Theme.Custom();
            foreach (Theme.Preset x in Theme.Presets) { Theme.Preset q = x; PresetCard c = new PresetCard(q); c.Click += delegate { Theme.ApplyPreset(q); Settings.Save(); }; f.Controls.Add(c); } p.Section("Themes"); p.Wide(f); FlowLayoutPanel own = p.Cards(); foreach (Theme.Preset x in mine) { Theme.Preset q = x; PresetCard c = new PresetCard(q); c.Click += delegate { Theme.ApplyPreset(q); Settings.Save(); }; own.Controls.Add(c); } if (mine.Count > 0) { p.Section("Your themes"); p.Wide(own); }
            Panel sv = new GlassPanel(); sv.Size = new Size(300, 32); sv.BackColor = Theme.Back; TextField nm = new TextField("Theme name", null); nm.SetBounds(0, 1, 200, 30); sv.Controls.Add(nm); bool named = mine.Exists(delegate(Theme.Preset t) { return Util.Same(t.Name, Settings.Preset); }); MethodInvoker save = delegate { if (nm.Text.Trim().Length > 0) Theme.SaveCustom(nm.Text, false); }; FlatButton sb = new FlatButton("Save", "save", delegate { save(); }); sb.SetBounds(208, 1, 90, 30); sv.Controls.Add(sb); nm.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; save(); } }; p.Row("Save these colours as a theme", "Keeps the three colours and dark mode below", sv); if (named) p.Link("Delete \"" + Settings.Preset + "\"", null, "Delete", delegate { string t = Settings.Preset; Settings.Preset = "Custom"; Theme.SaveCustom(t, true); });
            p.Check("Dark mode", "Dark windows and menus", Settings.DarkMode, delegate(bool v) { Settings.DarkMode = v; Settings.Preset = "Custom"; }); p.Section("Colours"); p.Row("", "Pick a swatch, or type any hex code such as #7A5CFF and press Enter", null); Colour(p, "Accent", Settings.Accent, delegate(string s) { Settings.Accent = s; }); Colour(p, "Taskbar", Settings.TaskbarColor, delegate(string s) { Settings.TaskbarColor = s; }); Colour(p, "Start button", Settings.StartButtonColor, delegate(string s) { Settings.StartButtonColor = s; });
            p.Section("Glass"); p.Check("Glass effect", "Windows, menus and the taskbar let what is behind them show through, blurred", Settings.Glass, delegate(bool v) { Settings.Glass = v; }); p.Slide("Tint", "Lower lets more through. It is raised by itself where text would be hard to read", 5, 95, Settings.GlassStrength, "%", delegate(int v) { Settings.GlassStrength = v; });
            p.Section("Other programs"); p.Check("Match other programs", "Modern title bars and matching colours, using only XP's own settings", Settings.MatchWindows, delegate(bool v) { Settings.MatchWindows = v; }); int wait = SysFiles.Waiting; bool sty = Settings.WindowsStyle && (wait == 1 || wait == 0 && SysFiles.Patched); Toggle bt = new Toggle(sty); bt.Changed += delegate { StyleSwitch(bt.Checked); }; p.Row("Buttons, scroll bars and tabs", wait == 1 ? "Starts after you restart Windows" : wait == -1 ? "The original file goes back when you restart Windows" : "Changes one Windows file, uxtheme.dll, for this PC. The original is backed up first", bt);
            if (sty) p.Check("Dark buttons and windows too", "Follows dark mode. Turn off if a program shows text you can't read", Settings.DarkPrograms, delegate(bool v) { Settings.DarkPrograms = v; }); Toggle ic = new Toggle(SysIcons.On); ic.Changed += delegate { Admin(ic.Checked ? new MethodInvoker(SysIcons.Enable) : SysIcons.Restore); Defer("personalise"); }; p.Row("Folder and drive icons", "Modern icons in other programs, for every account. No Windows files are changed", ic); TextField ex = new TextField("e.g. winamp|photoshop", null); ex.Width = 240; ex.Text = Settings.PlainPrograms; ex.Box.LostFocus += delegate { if (ex.Text != Settings.PlainPrograms) { Settings.PlainPrograms = ex.Text; Settings.Save(); } }; p.Row("Leave these programs alone", "Program names, separated by |", ex); p.Check("Snap windows", "Drag to a screen edge or corner, or press Windows key + arrows", Settings.SnapWindows, delegate(bool v) { Settings.SnapWindows = v; });
            p.Section("Text and shape"); List<string> fonts = new List<string>(); fonts.Add("Automatic"); foreach (string n in new string[] { "Tahoma", "Segoe UI", "Trebuchet MS", "Verdana", "Arial", "Calibri", "Franklin Gothic Medium", "Georgia" }) if (Theme.HasFont(n)) fonts.Add(n); if (Settings.FontName.Length > 0 && !fonts.Contains(Settings.FontName)) fonts.Add(Settings.FontName);
            p.Pick("Font", null, fonts.ToArray(), Settings.FontName.Length == 0 ? 0 : fonts.IndexOf(Settings.FontName), delegate(int i) { Settings.FontName = i == 0 ? "" : fonts[i]; Settings.Save(); }); p.Slide("Text size", null, 7, 14, Settings.FontSize, " pt", delegate(int v) { Settings.FontSize = v; }); p.Slide("Corner roundness", null, 0, 16, Settings.CornerRadius, " px", delegate(int v) { Settings.CornerRadius = v; });
            p.Check("Animations", "Fade menus in. Turn off on slow or virtual graphics", Settings.Animations, delegate(bool v) { Settings.Animations = v; }); int sm = 0, ct = 0; Native.SpiInt(0x4A, 0, ref sm, 0); Native.SpiInt(0x200A, 0, ref ct, 0); Toggle cl = new Toggle(sm != 0 && ct == 2); cl.Changed += delegate { SmoothText(cl.Checked); }; p.Row("ClearType text", "Smooth fonts for the whole of Windows", cl);
            p.Section("Icons"); p.Check("Modern icons", "Off uses the original Windows icons", Settings.ModernIcons, delegate(bool v) { Settings.ModernIcons = v; }); p.Link("Custom icon pack", "Put name.png files in this folder (for example folder.png). Use Export to get every name.", "Open folder", delegate { string d = Path.Combine(Settings.Dir, "Icons"); Directory.CreateDirectory(d); Shell.Explore(d); }); p.Link("Export built-in icons", "Saves each one as a 128 px PNG to use as a template", "Export", delegate { string d = Path.Combine(Settings.Dir, "Icon templates"); Directory.CreateDirectory(d); foreach (string n in Ico.Names()) Ico.Get(n, 128).Save(Path.Combine(d, n + ".png")); Shell.Explore(d); }); p.Link("Windows visual style", "The buttons and boxes inside other programs follow the Windows XP theme set here", "Open Themes", delegate { Shell.Start(this, "control.exe", "desk.cpl,,2", null, null); }); return p;
        }
        bool Admin(MethodInvoker m)
        {
            string err = null; Cursor = Cursors.WaitCursor; try { m(); } catch (UnauthorizedAccessException) { err = "This needs an administrator account."; } catch (System.Security.SecurityException) { err = "This needs an administrator account."; } catch (IOException e) { err = e.Message; }
            Cursor = Cursors.Default; if (err != null) Msg.Show(this, "Match other programs", err, "error"); return err == null;
        }
        void StyleSwitch(bool on)
        {
            if (on && !SysFiles.Patched && !Msg.Confirm(this, "Change a Windows file?", "Windows XP only accepts styles signed by Microsoft. XPerienceME changes a few bytes of uxtheme.dll so it accepts this one. The original is kept in " + SysFiles.BackupDir + " and goes back when you turn this off or remove XPerienceME.", "Change it", false)) { Defer("personalise"); return; }
            if (Admin(on ? new MethodInvoker(SysFiles.Enable) : SysFiles.Restore)) { Settings.WindowsStyle = on; Settings.Save(); int w = SysFiles.Waiting; if (w != 0 && Msg.Confirm(this, "Restart Windows", w > 0 ? "Buttons and scroll bars will match after a restart. Save your work first." : "Windows puts the original file back during a restart. Save your work first.", "Restart now", false)) { Power.Restart(); return; } } Defer("personalise");
        }
        static void SmoothText(bool on) { Native.SpiPtr(0x4B, on ? 1u : 0u, IntPtr.Zero, 3); if (on) Native.SpiPtr(0x200B, 0, new IntPtr(2), 3); }
        class StyleCard : Paintable
        {
            readonly Bitmap pic; readonly bool on; public StyleCard(string t, Bitmap p, bool sel) { Text = t; pic = p; on = sel; Size = new Size(168, 134); SetStyle(ControlStyles.Selectable, true); TabStop = true; }
            protected override void Dispose(bool d) { if (d) pic.Dispose(); base.Dispose(d); }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; g.DrawImage(pic, 4, 4, 160, 100); Theme.Stroke(g, on ? Theme.Accent : hot || Ring ? Theme.Sub : Theme.Border, new Rectangle(2, 2, 164, 104), 3); if (on) Theme.Stroke(g, Theme.Accent, new Rectangle(1, 1, 166, 106), 4); Theme.Draw(g, Text, on ? Theme.Bold : Theme.Font, new Rectangle(0, 108, 168, 22), Theme.Text, Theme.Center); }
        }
        class PresetCard : Paintable
        {
            readonly Theme.Preset p; public PresetCard(Theme.Preset x) { p = x; Size = new Size(84, 66); SetStyle(ControlStyles.Selectable, true); TabStop = true; }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; Rectangle r = new Rectangle(1, 1, 82, 42); Theme.Fill(g, p.Dark ? Color.FromArgb(35, 38, 45) : Color.White, r, Theme.Radius(6)); Theme.Fill(g, Theme.Parse(p.Accent, Color.Blue), new Rectangle(10, 9, 34, 6), 3); Theme.Fill(g, Color.FromArgb(150, 160, 178), new Rectangle(10, 19, 50, 4), 2); Theme.Fill(g, Theme.Parse(p.Bar, Color.Blue), new Rectangle(1, 31, 82, 12), 0); Theme.Fill(g, Theme.Parse(p.Start, Color.Green), new Rectangle(4, 33, 20, 8), 3); bool on = Settings.Preset == p.Name; Theme.Stroke(g, on || hot || Ring ? Theme.Accent : Theme.Border, new Rectangle(0, 0, 84, 44), Theme.Radius(6)); Theme.Draw(g, p.Name, on ? Theme.Bold : Theme.Font, new Rectangle(0, 46, 84, 20), Theme.Text, Theme.Center); }
        }
        void Colour(SettingsPage p, string name, string val, Setter<string> set)
        {
            Panel h = new GlassPanel(); h.Size = new Size(405, 32); h.BackColor = Theme.Back; int x = 0; Color cur = Theme.Parse(val, Color.Blue); foreach (string c in new string[] { "#2F6BFF", "#1FC7A6", "#2E8B57", "#FF7A45", "#D83A4E", "#9A4DDB", "#EDF1F9", "#12151C" }) { string v = c; Swatch s = new Swatch(Theme.Parse(c, Color.Blue)); Color sv = s.Value; s.Selected = sv.ToArgb() == cur.ToArgb(); s.Location = new Point(x, 1); x += 31; s.Click += delegate { set(v); Settings.Preset = "Custom"; Settings.Save(); }; h.Controls.Add(s); }
            TextField hx = new TextField("#RRGGBB", null); hx.SetBounds(x + 4, 1, 84, 30); hx.Text = val.ToUpperInvariant(); hx.Box.MaxLength = 7; h.Controls.Add(hx); MethodInvoker use = delegate { string v = Theme.CleanHex(hx.Text); if (v == null) { hx.Text = val.ToUpperInvariant(); return; } if (Util.Same(v, val)) return; set(v); Settings.Preset = "Custom"; Settings.Save(); };
            hx.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; use(); } }; hx.Box.LostFocus += delegate { use(); };
            FlatButton b = new FlatButton("More", null, delegate { using (ColorDialog d = new ColorDialog()) { d.Color = cur; d.FullOpen = true; if (d.ShowDialog(this) == DialogResult.OK) { set(Theme.Hex(d.Color)); Settings.Preset = "Custom"; Settings.Save(); } } }); b.SetBounds(x + 94, 1, 60, 30); h.Controls.Add(b); p.Row(name, null, h);
        }
        Control TaskbarPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Taskbar", null); string[] e = { "Bottom", "Top", "Left", "Right" }; p.Pick("Position", null, e, Array.FindIndex(e, delegate(string s) { return Util.Same(s, Settings.TaskbarEdge); }), delegate(int i) { Settings.TaskbarEdge = e[i]; Settings.Save(); }); p.Slide("Size", null, 28, 80, Settings.TaskbarSize, " px", delegate(int v) { Settings.TaskbarSize = v; }); p.Slide("Opacity", null, 40, 100, Settings.TaskbarOpacity, "%", delegate(int v) { Settings.TaskbarOpacity = v; }); p.Check("Auto-hide", null, Settings.AutoHide, delegate(bool v) { Settings.AutoHide = v; }); p.Check("Keep on top of other windows", null, Settings.AlwaysOnTop, delegate(bool v) { Settings.AlwaysOnTop = v; });
            p.Slide("Icon size", null, 16, 48, Settings.TaskbarIconSize, " px", delegate(int v) { Settings.TaskbarIconSize = v; }); p.Section("Toolbars"); p.Check("Address", "Open folders, programs and web addresses from the taskbar", Settings.ShowAddressBar, delegate(bool v) { Settings.ShowAddressBar = v; }); p.Check("Links", "Your Internet Explorer links as a menu", Settings.ShowLinksBar, delegate(bool v) { Settings.ShowLinksBar = v; }); foreach (string fd in Settings.List(Settings.FolderBars)) { string d = fd; p.Link(Path.GetFileName(d.TrimEnd('\\')), d, "Remove", delegate { List<string> l = Settings.List(Settings.FolderBars); l.Remove(d); Settings.FolderBars = Settings.Join(l); Settings.Save(); Defer("taskbar"); }); } p.Link("Add a folder", "Its files and folders open as a menu", "Choose...", delegate { using (FolderBrowserDialog d = new FolderBrowserDialog()) if (d.ShowDialog(this) == DialogResult.OK) { List<string> l = Settings.List(Settings.FolderBars); if (!l.Contains(d.SelectedPath)) l.Add(d.SelectedPath); Settings.FolderBars = Settings.Join(l); Settings.Save(); Defer("taskbar"); } });
            p.Section("Peek"); p.Check("Window previews", "Rest on a taskbar button to see its windows", Settings.WindowPreviews, delegate(bool v) { Settings.WindowPreviews = v; }); p.Check("Aero Peek", "Rest on a preview to see that window alone, or on the end of the taskbar to see the desktop", Settings.PeekWindows, delegate(bool v) { Settings.PeekWindows = v; }); p.Section("Buttons"); p.Check("Show window titles", "Off shows icons only", Settings.ShowLabels, delegate(bool v) { Settings.ShowLabels = v; }); p.Check("Centre buttons", "Start and your programs sit in the middle", Settings.CenterTasks, delegate(bool v) { Settings.CenterTasks = v; }); p.Check("Group similar buttons", "When the taskbar gets full", Settings.GroupTasks, delegate(bool v) { Settings.GroupTasks = v; }); p.Check("Quick Launch", null, Settings.ShowQuickLaunch, delegate(bool v) { Settings.ShowQuickLaunch = v; }); p.Check("Show desktop strip", "At the far end of the taskbar", Settings.ShowDesktopButton, delegate(bool v) { Settings.ShowDesktopButton = v; });
            p.Section("Notification area"); p.Check("Clock", null, Settings.ShowClock, delegate(bool v) { Settings.ShowClock = v; }); p.Check("Date under the clock", null, Settings.ShowDate, delegate(bool v) { Settings.ShowDate = v; }); p.Check("Seconds", null, Settings.ShowSeconds, delegate(bool v) { Settings.ShowSeconds = v; }); p.Check("Volume button", null, Settings.ShowVolume, delegate(bool v) { Settings.ShowVolume = v; }); p.Check("Hide extra icons", null, Settings.HideTrayOverflow, delegate(bool v) { Settings.HideTrayOverflow = v; }); p.Slide("Icons always shown", null, 0, 20, Settings.TrayVisibleIcons, "", delegate(int v) { Settings.TrayVisibleIcons = v; }); p.Slide("Notification time", null, 2, 30, Settings.ToastSeconds, " s", delegate(int v) { Settings.ToastSeconds = v; }); return p;
        }
        Control WidgetsPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Widgets", "Click the weather on the taskbar, or press Win+W, to open them."); p.Check("Show on the taskbar", null, Settings.ShowWidgets, delegate(bool v) { Settings.ShowWidgets = v; });
            p.Section("Weather"); p.Link("Place", Settings.WeatherPlace.Length > 0 ? Settings.WeatherPlace : "None chosen, so nothing is downloaded", "Choose...", delegate { Shell.Tool("/weather"); }); if (Settings.WeatherAt.Length > 0) p.Link("Stop using the weather", null, "Forget place", delegate { Settings.WeatherAt = Settings.WeatherPlace = ""; Settings.Save(); }); p.Pick("Units", null, new string[] { "As in Windows", "Celsius", "Fahrenheit" }, Util.Clamp(Settings.WeatherUnits, 0, 2), delegate(int i) { Settings.WeatherUnits = i; Settings.Save(); });
            p.Section("News"); List<string> names = new List<string>(), urls = new List<string>(); names.Add("None"); urls.Add(""); foreach (string s in News.Sources) { names.Add(s.Split('|')[0]); urls.Add(s.Split('|')[1]); } int at = urls.IndexOf(Settings.NewsFeed); if (at < 0) { names.Add("Your own"); urls.Add(Settings.NewsFeed); at = urls.Count - 1; } p.Pick("Source", null, names.ToArray(), at, delegate(int i) { Settings.NewsFeed = urls[i]; Settings.Save(); });
            TextField t = new TextField("http://...", null); t.Width = 260; t.Text = at < 0 || at > News.Sources.Length ? Settings.NewsFeed : ""; t.Box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode != Keys.Enter) return; e.SuppressKeyPress = true; Settings.NewsFeed = t.Text.Trim(); Settings.Save(); }; p.Row("Your own feed", "An RSS or Atom address, then Enter. Most https addresses don't work on Windows XP", t);
            p.Section("Cards"); List<string> on = Settings.List(Settings.Widgets); foreach (string k in WidgetsFlyout.Kinds) { string[] f = k.Split('|'); p.Check(f[1], f[2], on.Contains(f[0]), delegate(bool v) { List<string> l = new List<string>(), was = Settings.List(Settings.Widgets); foreach (string q in WidgetsFlyout.Kinds) { string id = q.Split('|')[0]; if (id == f[0] ? v : was.Contains(id)) l.Add(id); } Settings.Widgets = Settings.Join(l); }); } return p;
        }
        Control StartPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Start Menu", null); p.Pick("Layout", null, new string[] { "Modern", "Classic two columns" }, Settings.ModernStart ? 0 : 1, delegate(int i) { Settings.ModernStart = i == 0; Settings.Save(); }); TextField t = new TextField("None", null); t.Width = 200; t.Text = Settings.StartText; t.Box.LostFocus += delegate { if (t.Text != Settings.StartText) { Settings.StartText = t.Text; Settings.Save(); } }; p.Row("Button text", "Empty shows only the picture", t);
            p.Link("Button picture", Settings.StartImage.Length > 0 ? Settings.StartImage : "Using the built-in picture", "Choose...", delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = "Pictures|*.png;*.bmp;*.gif;*.jpg;*.ico"; if (d.ShowDialog(this) == DialogResult.OK) { Settings.StartImage = d.FileName; Settings.Save(); Defer("start"); } } }); if (Settings.StartImage.Length > 0) p.Link("", null, "Use built-in", delegate { Settings.StartImage = ""; Settings.Save(); Defer("start"); }); p.Slide("Width", null, 420, 900, Settings.StartWidth, " px", delegate(int v) { Settings.StartWidth = v; }); p.Slide("Height", null, 420, 1000, Settings.StartHeight, " px", delegate(int v) { Settings.StartHeight = v; }); p.Slide("Frequent programs", null, 0, 20, Settings.StartFrequentCount, "", delegate(int v) { Settings.StartFrequentCount = v; });
            p.Check("Show recent files", "Under Recommended in the modern layout", Settings.StartRecent, delegate(bool v) { Settings.StartRecent = v; }); p.Link("Forget frequently used programs", null, "Clear list", delegate { ProgramIndex.ClearUsage(); Settings.Save(); }); p.Section("Places"); List<string> on = Settings.List(Settings.StartLinks); foreach (Places.Place x in Places.All) { string id = x.Id; p.Check(x.Text, null, on.Contains(id), delegate(bool v) { List<string> l = Settings.List(Settings.StartLinks); if (v) l.Add(id); else l.Remove(id); Settings.StartLinks = Settings.Join(l); }); } p.Link("Restore the original order", null, "Restore", delegate { Settings.StartLinks = "Documents|Recent|Pictures|Music|Computer|Network|-|Control|Defaults|Connect|Printers|-|Help|Search|Run"; Settings.Save(); Defer("start"); }); return p;
        }
        Control DesktopPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Desktop", null); string cur = Wallpaper.Current; PictureBox pic = new PictureBox(); pic.Size = new Size(240, 135); pic.BackColor = SystemColors.Desktop; pic.SizeMode = PictureBoxSizeMode.Zoom; if (cur.Length > 0 && File.Exists(cur)) try { using (Image i = Image.FromFile(cur)) { double k = 240.0 / i.Width; pic.Image = Ico.Resize(i, 240, Math.Max(1, (int)(i.Height * k))); } } catch (OutOfMemoryException) { Log.Write("Wallpaper preview failed"); } p.Row("Wallpaper", cur.Length == 0 ? "None" : cur, pic);
            p.Link("Choose a picture", "BMP, JPG, PNG or GIF", "Browse...", delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = "Pictures|*.bmp;*.jpg;*.jpeg;*.png;*.gif"; string w = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), @"Web\Wallpaper"); if (Directory.Exists(w)) d.InitialDirectory = w; if (d.ShowDialog(this) == DialogResult.OK) { Wallpaper.Set(d.FileName, 10); Defer("desktop"); } } }); p.Link("XPerienceME wallpaper", "Drawn for your screen in your accent colour", "Use it", delegate { Glass.UsePaper(); Defer("desktop"); }); p.Link("No wallpaper", "Use a plain colour", "Remove", delegate { Wallpaper.Set("", 0); Defer("desktop"); }); int[] st = { 10, 6, 2, 0, 1 }; p.Pick("Fit", null, new string[] { "Fill", "Fit", "Stretch", "Centre", "Tile" }, Math.Max(0, Array.IndexOf(st, Wallpaper.Style)), delegate(int i) { Wallpaper.Set(cur, st[i]); });
            p.Section("Icons"); p.Check("Show desktop icons", null, Settings.ShowDesktopIcons, delegate(bool v) { Settings.ShowDesktopIcons = v; }); p.Slide("Icon size", null, 24, 128, Settings.DesktopIconSize, " px", delegate(int v) { Settings.DesktopIconSize = v; }); p.Check("Align to grid", null, Settings.SnapToGrid, delegate(bool v) { Settings.SnapToGrid = v; }); List<string> on = Settings.List(Settings.DesktopSystemIcons); foreach (string s in new string[] { "Computer", "Documents", "Network", "Recycle", "Internet", "Control" }) { string id = s; p.Check(Places.Find(s).Text, null, on.Contains(s), delegate(bool v) { List<string> l = Settings.List(Settings.DesktopSystemIcons); if (v) l.Add(id); else l.Remove(id); Settings.DesktopSystemIcons = Settings.Join(l); }); } return p;
        }
        Control ExplorerPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Files and Folders", null); p.Check("Hidden files", null, Settings.ShowHidden, delegate(bool v) { Settings.ShowHidden = v; }); p.Check("Protected system files", "Showing these makes it easier to break Windows by accident", Settings.ShowSystemFiles, delegate(bool v) { Settings.ShowSystemFiles = v; }); p.Check("File extensions", null, Settings.ShowExtensions, delegate(bool v) { Settings.ShowExtensions = v; }); p.Check("Picture thumbnails", null, Settings.ShowThumbnails, delegate(bool v) { Settings.ShowThumbnails = v; }); p.Check("Open items with a single click", null, Settings.SingleClick, delegate(bool v) { Settings.SingleClick = v; }); p.Check("Task pane", null, Settings.ExplorerPane, delegate(bool v) { Settings.ExplorerPane = v; }); p.Check("Folder tree", null, Settings.ExplorerFolders, delegate(bool v) { Settings.ExplorerFolders = v; }); p.Check("Always use the full Windows right-click menu", "Holding Shift does the same once", Settings.ClassicContextMenu, delegate(bool v) { Settings.ClassicContextMenu = v; }); p.Check("Ask before moving items to the Recycle Bin", null, Settings.ConfirmDelete, delegate(bool v) { Settings.ConfirmDelete = v; });
            Toggle t = new Toggle(Setup.IsFileManager); t.Changed += delegate { Setup.SetFileManager(t.Checked); }; p.Row("Open folders from other programs here", "Makes XPerienceME the default folder program for your account", t); return p;
        }
        Control ScreensPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Logon and Boot", "These change for every account on this PC and need an administrator."); bool logon = Screens.LogonOn, boot = Screens.BootOn;
            p.Section("Logon screen"); Toggle a = new Toggle(logon); a.Changed += delegate { Change(a.Checked ? new MethodInvoker(Screens.EnableLogon) : Screens.DisableLogon); }; p.Row("Modern logon screen", "Shown at the next logon", a);
            FlowLayoutPanel ls = p.Cards(); foreach (string n in Screens.LogonStyles) { string v = n; StyleCard c = new StyleCard(n, Screens.LogonPreview(n), Util.Same(n, Settings.LogonStyle)); c.Click += delegate { Settings.LogonStyle = v; Settings.Save(); if (Screens.LogonOn) Change(Screens.EnableLogon); else Defer("screens"); }; ls.Controls.Add(c); } p.Wide(ls);
            p.Link("Match my wallpaper and colours", "Uses your current wallpaper, accent colour and screen size", logon ? "Update" : "Turn on", delegate { Change(Screens.EnableLogon); });
            p.Check("Follow my theme", "The logo, both screens and the XPerienceME wallpaper take new colours soon after you change them", Settings.ScreensFollow, delegate(bool v) { Settings.ScreensFollow = v; });
            p.Section("Boot screen"); Toggle b = new Toggle(boot); b.Changed += delegate { Change(b.Checked ? new MethodInvoker(Screens.EnableBoot) : Screens.DisableBoot); }; p.Row("Modern boot screen", "Adds an entry to the boot menu and keeps the original one, shown for 3 seconds", b);
            FlowLayoutPanel bs = p.Cards(); foreach (string n in Screens.BootStyles) { string v = n; StyleCard c = new StyleCard(n, Screens.BootPreview(n), Util.Same(n, Settings.BootStyle)); c.Click += delegate { Settings.BootStyle = v; Settings.Save(); if (Screens.BootOn) Change(Screens.EnableBoot); else Defer("screens"); }; bs.Controls.Add(c); } p.Wide(bs); return p;
        }
        void Change(MethodInvoker m)
        {
            string err = null; Cursor = Cursors.WaitCursor; try { m(); } catch (UnauthorizedAccessException) { err = "This needs an administrator account."; } catch (System.Security.SecurityException) { err = "This needs an administrator account."; } catch (IOException e) { err = e.Message; }
            Cursor = Cursors.Default; if (err != null) Msg.Show(this, "Logon and Boot", err, "error"); Defer("screens");
        }
        Control ShellPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Shell", Setup.IsShell ? "XPerienceME is the shell for your account." : "Windows Explorer is still the shell for your account."); p.Check("Run startup programs", "Run keys and Startup folders, as Explorer does", Settings.RunStartupItems, delegate(bool v) { Settings.RunStartupItems = v; }); p.Check("Windows-key shortcuts", null, Settings.WinKeyHotkeys, delegate(bool v) { Settings.WinKeyHotkeys = v; }); p.Check("AutoPlay", "Ask what to do with new discs and drives. Programs on them never start by themselves", Settings.DeviceNotifications, delegate(bool v) { Settings.DeviceNotifications = v; }); if (Settings.AutoPlay.Length > 0) p.Link("AutoPlay choices", "Kinds of disc and drive you chose an action for", "Forget them", delegate { Settings.AutoPlay = ""; Settings.Save(); Defer("shell"); });
            p.Section("Your configuration"); p.Link("Export settings", null, "Export...", delegate { using (SaveFileDialog d = new SaveFileDialog()) { d.FileName = "XPerienceME.ini"; d.Filter = "Settings|*.ini"; if (d.ShowDialog(this) == DialogResult.OK) Settings.SaveTo(d.FileName); } }); p.Link("Import settings", null, "Import...", delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = "Settings|*.ini"; if (d.ShowDialog(this) == DialogResult.OK) { Settings.LoadFrom(d.FileName); Settings.Save(); } } }); p.Link("Settings folder", Settings.Dir, "Open", delegate { Shell.Explore(Settings.Dir); });
            p.Section("Switch shell"); if (Setup.IsShell) p.Link("Go back to Windows Explorer", "Takes effect at your next logon. Your settings are kept.", "Switch back", delegate { if (Msg.Confirm(this, "Switch back", "Use Windows Explorer as your shell from the next logon?", "Switch back", false)) { Setup.Disable(); Defer("shell"); } }); else p.Link("Use XPerienceME as your shell", "Takes effect at your next logon", "Switch", delegate { Setup.Enable(); Defer("shell"); }); return p;
        }

        // ---- Windows settings ----
        Control DisplayPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Display", null); List<string> names = new List<string>(); List<Native.DEVMODE> modes = new List<Native.DEVMODE>(); Native.DEVMODE cur = Dm(); Native.EnumDisplaySettings(null, -1, ref cur); Native.DEVMODE m = Dm(); int sel = -1;
            for (int i = 0; Native.EnumDisplaySettings(null, i, ref m); i++) { if (m.dmBitsPerPel != cur.dmBitsPerPel || m.dmPelsWidth < 640) continue; string n = m.dmPelsWidth + " x " + m.dmPelsHeight; if (names.Contains(n)) continue; if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight) sel = names.Count; names.Add(n); modes.Add(m); }
            p.Pick("Screen resolution", cur.dmBitsPerPel + "-bit colour, " + cur.dmDisplayFrequency + " Hz", names.ToArray(), sel, delegate(int i) { SetMode(modes[i], cur); });
            p.Link("Screen saver", null, "Settings...", delegate { Shell.Start(this, "control.exe", "desk.cpl,,1", null, null); }); p.Link("Colours, effects and fonts", "Classic appearance settings for other programs", "Settings...", delegate { Shell.Start(this, "control.exe", "desk.cpl,,2", null, null); }); p.Link("Monitors and advanced options", null, "Settings...", delegate { Shell.Start(this, "control.exe", "desk.cpl,,3", null, null); }); p.Link("Power options", null, "Settings...", delegate { Shell.Start(this, "control.exe", "powercfg.cpl", null, null); }); return p;
        }
        static Native.DEVMODE Dm() { Native.DEVMODE d = new Native.DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE)); return d; }
        void SetMode(Native.DEVMODE m, Native.DEVMODE old)
        {
            m.dmFields = 0x180000; if (Native.ChangeDisplaySettings(ref m, 2) != 0 || Native.ChangeDisplaySettings(ref m, 0) != 0) { Msg.Show(this, "Display", "The display driver rejected that resolution.", "error"); Defer("display"); return; }
            bool keep = KeepDialog.Ask(this); old.dmFields = 0x180000; if (keep) Native.ChangeDisplaySettings(ref m, 1); else Native.ChangeDisplaySettings(ref old, 0); Defer("display");
        }
        class KeepDialog : ChromeForm
        {
            public static bool Ask(Form o) { using (KeepDialog d = new KeepDialog()) return d.ShowDialog(o) == DialogResult.OK; } int left = 15;
            KeepDialog() { Resizable = ShowMin = false; Text = "Display"; SetIcon("display"); ClientSize = new Size(380, 150); StartPosition = FormStartPosition.CenterScreen; TextLabel l = new TextLabel("Keep this resolution?"); l.SetBounds(24, 50, 330, 40); FlatButton k = new FlatButton("Keep", null, null), r = new FlatButton("Revert", null, null); k.Primary = true; k.DialogResult = DialogResult.OK; r.DialogResult = DialogResult.Cancel; k.SetBounds(176, 104, 86, 30); r.SetBounds(270, 104, 86, 30); Controls.AddRange(new Control[] { l, k, r }); CancelButton = r; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 1000; EventHandler h = delegate { l.Text = "Keep this resolution? It goes back in " + left + " seconds."; if (left-- == 0) DialogResult = DialogResult.Cancel; }; t.Tick += h; h(null, null); t.Start(); FormClosed += delegate { t.Dispose(); }; }
        }
        Control SoundPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Sound", null); bool ok = Mixer.Available; Slider s = new Slider(0, 100, Mixer.Volume); s.Suffix = "%"; s.Width = 280; s.Enabled = ok; s.Changed += delegate { Mixer.Volume = s.Value; }; s.Released += delegate { System.Media.SystemSounds.Beep.Play(); }; p.Row("Master volume", ok ? null : "No sound device was found", s); Toggle t = new Toggle(Mixer.Muted); t.Enabled = ok; t.Changed += delegate { Mixer.Muted = t.Checked; }; p.Row("Mute", null, t); p.Link("Volume for each source", null, "Open mixer", delegate { Shell.Start(this, "sndvol32.exe", "", null, null); }); p.Link("Sound schemes, devices and speakers", null, "Settings...", delegate { Shell.Start(this, "control.exe", "mmsys.cpl", null, null); }); return p;
        }
        Control MousePage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Mouse", null); int sp = 10; Native.SpiInt(0x70, 0, ref sp, 0); int[] acc = new int[3]; Native.SpiInts(3, 0, acc, 0); Slider s = new Slider(1, 20, sp); s.Width = 240; s.Released += delegate { Native.SpiPtr(0x71, 0, new IntPtr(s.Value), 3); }; p.Row("Pointer speed", null, s); Toggle a = new Toggle(acc[2] != 0); a.Changed += delegate { Native.SpiInts(4, 0, a.Checked ? new int[] { 6, 10, 1 } : new int[] { 0, 0, 0 }, 3); }; p.Row("Enhance pointer precision", null, a);
            Toggle w = new Toggle(SystemInformation.MouseButtonsSwapped); w.Changed += delegate { Native.SpiPtr(0x21, w.Checked ? 1u : 0u, IntPtr.Zero, 3); }; p.Row("Swap left and right buttons", null, w); Slider d = new Slider(200, 900, Native.GetDoubleClickTime()); d.Width = 240; d.Suffix = " ms"; d.Released += delegate { Native.SpiPtr(0x20, (uint)d.Value, IntPtr.Zero, 3); }; p.Row("Double-click time", "Lower needs a faster double-click", d); Slider l = new Slider(1, 20, Util.Clamp(SystemInformation.MouseWheelScrollLines, 1, 20)); l.Width = 240; l.Released += delegate { Native.SpiPtr(0x69, (uint)l.Value, IntPtr.Zero, 3); }; p.Row("Lines per wheel notch", null, l); p.Link("Pointers and hardware", null, "Settings...", delegate { Shell.Start(this, "control.exe", "main.cpl,,1", null, null); }); return p;
        }
        Control KeyboardPage()
        {
            SettingsPage p = new SettingsPage(); p.Title("Keyboard", null); Slider s = new Slider(0, 31, SystemInformation.KeyboardSpeed), d = new Slider(0, 3, SystemInformation.KeyboardDelay); s.Width = d.Width = 240; s.Released += delegate { Native.SpiPtr(0x0B, (uint)s.Value, IntPtr.Zero, 3); }; d.Released += delegate { Native.SpiPtr(0x17, (uint)d.Value, IntPtr.Zero, 3); }; p.Row("Repeat rate", null, s); p.Row("Repeat delay", "0 is shortest", d); p.Row("Try it here", null, Try()); p.Link("Languages and layouts", null, "Settings...", delegate { Shell.Start(this, "control.exe", "intl.cpl,,1", null, null); }); p.Link("Keyboard hardware", null, "Settings...", delegate { Shell.Start(this, "control.exe", "main.cpl,@1", null, null); }); return p;
        }
        static TextField Try() { TextField t = new TextField("Hold a key down", null); t.Width = 240; return t; }
        Control DatePage()
        {
            SettingsPage p = new SettingsPage(); p.Title(DateTime.Now.ToString("t"), DateTime.Now.ToString("D")); TimeZone z = TimeZone.CurrentTimeZone; p.Section("Time zone"); p.Row(z.IsDaylightSavingTime(DateTime.Now) ? z.DaylightName : z.StandardName, "UTC " + (z.GetUtcOffset(DateTime.Now) < TimeSpan.Zero ? "-" : "+") + z.GetUtcOffset(DateTime.Now).Duration().ToString().Substring(0, 5), null); p.Link("Set the date, time or zone", "Also Internet time", "Change...", delegate { Shell.Start(this, "control.exe", "timedate.cpl", null, null); }); p.Section("Region"); p.Row(CultureInfo.CurrentCulture.DisplayName, "Example: " + (1234567.89).ToString("N") + ", " + DateTime.Now.ToShortDateString(), null); p.Link("Formats and languages", null, "Change...", delegate { Shell.Start(this, "control.exe", "intl.cpl", null, null); }); p.Check("Seconds on the taskbar clock", null, Settings.ShowSeconds, delegate(bool v) { Settings.ShowSeconds = v; }); return p;
        }
        static string Reg(string key, string val) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(key)) return k == null ? "" : Convert.ToString(k.GetValue(val, "")).Trim(); }
        Control SystemPage()
        {
            SettingsPage p = new SettingsPage(); const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"; p.Title(Environment.MachineName, null); p.Section("Windows"); p.Row(Reg(cv, "ProductName"), (Environment.OSVersion.ServicePack + "  Build " + Environment.OSVersion.Version.Build).Trim(), null); string own = Reg(cv, "RegisteredOwner"); if (own.Length > 0) p.Row("Registered to", (own + "  " + Reg(cv, "RegisteredOrganization")).Trim(), null);
            Native.MEMORYSTATUSEX m = new Native.MEMORYSTATUSEX(); m.dwLength = Marshal.SizeOf(m); Native.GlobalMemoryStatusEx(ref m); TimeSpan up = TimeSpan.FromMilliseconds((uint)Environment.TickCount); p.Section("Computer"); p.Row("Processor", Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") + (Environment.ProcessorCount > 1 ? "  (" + Environment.ProcessorCount + " logical processors)" : ""), null); p.Row("Memory", Util.FormatSize((long)m.ullTotalPhys) + ", " + Util.FormatSize((long)m.ullAvailPhys) + " free", null); p.Row("Running for", (up.Days > 0 ? up.Days + " days " : "") + up.Hours + " h " + up.Minutes + " min", null); p.Row("Shell", "XPerienceME " + Application.ProductVersion + " on .NET " + Environment.Version, null);
            p.Section("Tools"); string[] t = { "Computer name, hardware, restore and remote|System Properties|sysdm.cpl", "Devices and drivers|Device Manager|devmgmt.msc", "Disks, users, services and events|Computer Management|compmgmt.msc", "Undo changes to Windows|System Restore|%SystemRoot%\\system32\\restore\\rstrui.exe", "Free up space|Disk Cleanup|cleanmgr.exe", "Firewall, updates and virus protection|Security Center|wscui.cpl", "Accounts and passwords|User Accounts|nusrmgr.cpl", "Edit the registry|Registry Editor|regedit.exe" };
            foreach (string s in t) { string[] f = s.Split('|'); p.Link(f[1], f[0], "Open", delegate { string c = Environment.ExpandEnvironmentVariables(f[2]); if (c.EndsWith(".cpl")) Shell.Start(this, "control.exe", c, null, null); else Shell.Start(this, c, "", null, null); }); } return p;
        }

        // ---- programs ----
        class Prog { public string Name, Cmd, Modify, Msi; }
        Control Programs()
        {
            Panel host = new GlassPanel(); host.BackColor = Theme.Back; Panel top = new GlassPanel(); top.Dock = DockStyle.Top; top.Height = 48; ItemView v = new ItemView(); v.Dock = DockStyle.Fill; v.Mode = ViewMode.Details; v.MultiSelect = false; v.AllowDrop = false; v.Columns = new string[] { "Program", "Publisher", "Version", "Size" }; v.ColWidths = new int[] { 290, 170, 100, 80 }; TextField q = new TextField("Search programs", "search"); q.SetBounds(8, 9, 200, 30); FlatButton rem = new FlatButton("Uninstall", "delete", null), ch = new FlatButton("Change", "props", null), win = new FlatButton("Windows components", null, delegate { Shell.Start(this, "sysocmgr.exe", "/y /i:" + Environment.GetEnvironmentVariable("SystemRoot") + "\\inf\\sysoc.inf", null, null); });
            rem.Location = new Point(218, 9); ch.Location = new Point(rem.Right + 8, 9); win.Location = new Point(ch.Right + 8, 9); top.Controls.AddRange(new Control[] { q, rem, ch, win }); host.Controls.Add(v); host.Controls.Add(top); List<ViewItem> all = Installed(); MethodInvoker show = delegate { string s = q.Text.Trim(); v.SetItems(all.FindAll(delegate(ViewItem i) { return i.Name.IndexOf(s, StringComparison.CurrentCultureIgnoreCase) >= 0; }), false); }; q.Box.TextChanged += delegate { show(); };
            MethodInvoker btn = delegate { Prog p = v.Selection.Count == 1 ? (Prog)v.Selection[0].Tag : null; rem.Enabled = p != null && (p.Cmd.Length > 0 || p.Msi != null); ch.Enabled = p != null && (p.Modify.Length > 0 || p.Msi != null); }; v.SelectionChanged += delegate { btn(); }; v.EmptyText = "No programs found."; Ui.Restyle(host); v.BackColor = Theme.Back; show(); btn();
            MethodInvoker un = delegate { if (v.Selection.Count == 0) return; Prog p = (Prog)v.Selection[0].Tag; if (!Msg.Confirm(this, "Uninstall", "Start the uninstaller for " + p.Name + "?", "Uninstall", true)) return; if (p.Msi != null) Shell.Start(this, "msiexec.exe", "/x" + p.Msi, null, null); else Shell.RunCommand(this, p.Cmd, null); }; rem.Click += delegate { un(); }; v.Activated += delegate { un(); }; ch.Click += delegate { Prog p = (Prog)v.Selection[0].Tag; if (p.Msi != null) Shell.Start(this, "msiexec.exe", "/i" + p.Msi, null, null); else Shell.RunCommand(this, p.Modify, null); }; return host;
        }
        static List<ViewItem> Installed()
        {
            List<ViewItem> l = new List<ViewItem>(); foreach (RegistryKey root in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser }) using (RegistryKey u = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if (u == null) continue; foreach (string n in u.GetSubKeyNames()) using (RegistryKey k = u.OpenSubKey(n))
                {
                    if (k == null) continue; string name = Str(k, "DisplayName"); if (name.Length == 0 || Str(k, "SystemComponent") == "1" || Str(k, "ParentKeyName").Length > 0) continue; Prog p = new Prog(); p.Name = name; p.Cmd = Str(k, "UninstallString"); p.Modify = Str(k, "ModifyPath"); if (Str(k, "WindowsInstaller") == "1" && n.StartsWith("{")) p.Msi = n;
                    ViewItem i = new ViewItem(); i.Name = name; i.Icon = "programs"; i.Tag = p; i.CanRename = false; long kb; long.TryParse(Str(k, "EstimatedSize"), out kb); i.Cols = new string[] { Str(k, "Publisher"), Str(k, "DisplayVersion"), kb > 0 ? Util.FormatSize(kb * 1024) : "" }; l.Add(i);
                }
            } l.Sort(delegate(ViewItem a, ViewItem b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        static string Str(RegistryKey k, string v) { return Convert.ToString(k.GetValue(v, "")).Trim(); }
    }
}
