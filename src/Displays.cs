using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>One monitor socket of a graphics card, used or not.</summary>
    internal class Monitor
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string text; public int flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string key; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, int i, ref DEVICE d, int flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref Native.DEVMODE m, IntPtr w, int flags, IntPtr p);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, IntPtr m, IntPtr w, int flags, IntPtr p);
        const int Position = 0x20, Bits = 0x40000, Pels = 0x180000, Hertz = 0x400000, Store = 1, Test = 2, Primary_ = 0x10, Later = 0x10000000;
        public string Name, Card, Model; public bool On, Primary; public Native.DEVMODE Now; public int Number;
        static Native.DEVMODE New() { Native.DEVMODE d = new Native.DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE)); return d; }
        static DEVICE Dev() { DEVICE d = new DEVICE(); d.cb = Marshal.SizeOf(typeof(DEVICE)); return d; }
        public static List<Monitor> All()
        {
            List<Monitor> l = new List<Monitor>(); DEVICE d = Dev(); for (int i = 0; EnumDisplayDevices(null, i, ref d, 0); i++, d = Dev())
            {
                if ((d.flags & 8) != 0) continue; Monitor m = new Monitor(); m.Name = d.name; m.Card = d.text; m.On = (d.flags & 1) != 0; m.Primary = (d.flags & 4) != 0; m.Number = l.Count + 1; DEVICE s = Dev(); m.Model = EnumDisplayDevices(d.name, 0, ref s, 0) && s.text.Length > 0 ? s.text : "Monitor"; m.Now = New(); if (m.On && !Native.EnumDisplaySettings(d.name, -1, ref m.Now)) continue; l.Add(m);
            } return l;
        }
        public Rectangle Bounds { get { return new Rectangle(Now.dmPositionX, Now.dmPositionY, Now.dmPelsWidth, Now.dmPelsHeight); } }
        /// <summary>Every mode its driver offers that Windows is usable in, smallest first.</summary>
        public List<Native.DEVMODE> Modes() { List<Native.DEVMODE> l = new List<Native.DEVMODE>(); Native.DEVMODE m = New(); for (int i = 0; Native.EnumDisplaySettings(Name, i, ref m); i++, m = New()) if (m.dmPelsWidth >= 640 && m.dmPelsHeight >= 480 && m.dmBitsPerPel >= 8) l.Add(m); l.Sort(delegate(Native.DEVMODE a, Native.DEVMODE b) { int c = a.dmPelsWidth.CompareTo(b.dmPelsWidth); if (c == 0) c = a.dmPelsHeight.CompareTo(b.dmPelsHeight); if (c == 0) c = a.dmBitsPerPel.CompareTo(b.dmBitsPerPel); return c != 0 ? c : a.dmDisplayFrequency.CompareTo(b.dmDisplayFrequency); }); return l; }
        /// <summary>Switches to a mode, now or for good. False when the driver refuses.</summary>
        public bool Use(Native.DEVMODE m, bool keep) { m.dmFields = Pels | Bits | (m.dmDisplayFrequency > 1 ? Hertz : 0); return ChangeDisplaySettingsEx(Name, ref m, IntPtr.Zero, Test, IntPtr.Zero) == 0 && ChangeDisplaySettingsEx(Name, ref m, IntPtr.Zero, keep ? Store : 0, IntPtr.Zero) == 0; }
        bool Put(int x, int y, int w, int h, int extra) { Native.DEVMODE m = New(); m.dmFields = Position | (w >= 0 ? Pels : 0); m.dmPositionX = x; m.dmPositionY = y; if (w > 0) { m.dmFields |= Bits; m.dmPelsWidth = w; m.dmPelsHeight = h; m.dmBitsPerPel = 32; } return ChangeDisplaySettingsEx(Name, ref m, IntPtr.Zero, Store | Later | extra, IntPtr.Zero) == 0; }
        static void Apply() { ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); }
        /// <summary>Adds this monitor to the desktop, right of the others, or takes it off.</summary>
        public bool Turn(bool on, List<Monitor> all) { int right = 0, w = 1024, h = 768; foreach (Monitor m in all) if (m.On && m != this) right = Math.Max(right, m.Bounds.Right); if (on) { List<Native.DEVMODE> l = Modes(); if (l.Count == 0) return false; if (!l.Exists(delegate(Native.DEVMODE d) { return d.dmPelsWidth == 1024 && d.dmPelsHeight == 768; })) { w = l[0].dmPelsWidth; h = l[0].dmPelsHeight; } } bool ok = Put(on ? right : 0, 0, on ? w : 0, on ? h : 0, 0); Apply(); return ok; }
        /// <summary>Places the monitors. The main one always sits at 0, 0, so all others move with it.</summary>
        public static bool Arrange(List<Monitor> all, Dictionary<Monitor, Point> at, Monitor main)
        {
            bool ok = true; Point o = at[main]; List<Monitor> order = all.FindAll(delegate(Monitor m) { return m.On; }); order.Remove(main); order.Insert(0, main); foreach (Monitor m in order) ok &= m.Put(at[m].X - o.X, at[m].Y - o.Y, -1, 0, m == main ? Primary_ : 0); Apply(); return ok;
        }
    }

    /// <summary>The monitors as they stand on the desk. Drag them to match.</summary>
    internal class MonitorMap : Paintable
    {
        readonly List<Monitor> all; readonly Dictionary<Monitor, Point> at = new Dictionary<Monitor, Point>(); public Monitor Picked; public event MethodInvoker Selected; public event MethodInvoker Moved; Monitor drag; Point from, home; double k = 1; Point off; bool moved; readonly Bitmap paper; readonly Font big = new Font(Theme.Font.FontFamily, 26f, FontStyle.Bold);
        public MonitorMap(List<Monitor> l, Monitor sel)
        {
            all = l; Picked = sel; Tag = "wide"; Height = 210; int right = 0; foreach (Monitor m in l) if (m.On) { at[m] = m.Bounds.Location; right = Math.Max(right, m.Bounds.Right); } foreach (Monitor m in l) if (!m.On) { at[m] = new Point(right + 60, 0); right += 1084; } string w = Wallpaper.Current; try { if (w.Length > 0 && File.Exists(w)) using (Image i = Image.FromFile(w)) paper = Ico.Resize(i, 320, Math.Max(1, i.Height * 320 / i.Width)); } catch (OutOfMemoryException) { } // GDI+ says this about damaged pictures
        }
        protected override void Dispose(bool d) { if (d) { big.Dispose(); if (paper != null) paper.Dispose(); } base.Dispose(d); }
        public Dictionary<Monitor, Point> Places { get { return at; } }
        Size SizeOf(Monitor m) { return m.On ? m.Bounds.Size : new Size(1024, 768); }
        void Scale() { Rectangle u = Rectangle.Empty; foreach (Monitor m in all) { Rectangle r = new Rectangle(at[m], SizeOf(m)); u = u.IsEmpty ? r : Rectangle.Union(u, r); } if (u.IsEmpty) return; k = Math.Min((Width - 60) / (double)u.Width, 150.0 / u.Height); off = new Point((int)((Width - u.Width * k) / 2 - u.X * k), (int)((Height - 14 - u.Height * k) / 2 - u.Y * k)); }
        Rectangle Box(Monitor m) { Size s = SizeOf(m); return new Rectangle(off.X + (int)(at[m].X * k), off.Y + (int)(at[m].Y * k), (int)(s.Width * k) - 3, (int)(s.Height * k) - 3); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; if (drag == null) Scale(); Theme.Fill(g, Theme.Card, ClientRectangle, Theme.Radius(8)); Theme.Stroke(g, Theme.CardLine, ClientRectangle, Theme.Radius(8));
            foreach (Monitor m in all)
            {
                Rectangle r = Box(m); int rad = Theme.Radius(6); if (m.On && paper != null) { using (TextureBrush b = new TextureBrush(paper, WrapMode.Clamp)) using (GraphicsPath p = Theme.Round(new RectangleF(r.X, r.Y, r.Width, r.Height), Math.Max(1, rad))) { float z = Math.Max(r.Width / (float)paper.Width, r.Height / (float)paper.Height); b.TranslateTransform(r.X, r.Y); b.ScaleTransform(z, z); g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, p); g.SmoothingMode = SmoothingMode.None; } }
                else Theme.Fill(g, m.On ? Theme.Accent : Theme.Mix(Theme.Surface, Theme.Sub, .25), r, rad); Theme.Stroke(g, m == Picked ? Theme.Accent : Theme.Border, r, rad); if (m == Picked) Theme.Stroke(g, Theme.Accent, Rectangle.Inflate(r, -1, -1), rad); Color ink = m.On ? Color.White : Theme.Sub; Rectangle t = r; t.Offset(1, 1); if (m.On) Theme.Draw(g, "" + m.Number, big, t, Color.Black, Theme.Center); Theme.Draw(g, "" + m.Number, big, r, ink, Theme.Center); if (!m.On) Theme.Draw(g, "Off", Theme.Small, new Rectangle(r.X, r.Bottom - 22, r.Width, 18), Theme.Sub, Theme.Center);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); for (int i = all.Count - 1; i >= 0; i--) if (Box(all[i]).Contains(e.Location)) { Monitor m = all[i]; if (m != Picked) { Picked = m; Invalidate(); if (Selected != null) Selected(); return; } if (m.On && all.FindAll(delegate(Monitor x) { return x.On; }).Count > 1) { drag = m; from = e.Location; home = at[m]; moved = false; } return; } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag == null) return; at[drag] = new Point(home.X + (int)((e.X - from.X) / k), home.Y + (int)((e.Y - from.Y) / k)); if (Math.Abs(e.X - from.X) + Math.Abs(e.Y - from.Y) > 4) moved = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (drag == null) return; Monitor m = drag; drag = null; if (!moved) { at[m] = home; Invalidate(); return; } Dock_(m); Invalidate(); if (Moved != null) Moved(); }
        /// <summary>Monitors must touch without overlapping, so it goes to the nearest free side of another one.</summary>
        void Dock_(Monitor m)
        {
            Rectangle r = new Rectangle(at[m], SizeOf(m)); Point best = home; double d = double.MaxValue; List<Rectangle> rest = new List<Rectangle>(); foreach (Monitor o in all) if (o != m && o.On) rest.Add(new Rectangle(at[o], SizeOf(o)));
            foreach (Rectangle o in rest) for (int side = 0; side < 4; side++)
                {
                    int x = side == 0 ? o.X - r.Width : side == 1 ? o.Right : Util.Clamp(r.X, o.X - r.Width + 40, o.Right - 40), y = side == 2 ? o.Y - r.Height : side == 3 ? o.Bottom : Util.Clamp(r.Y, o.Y - r.Height + 40, o.Bottom - 40); if (side < 2) y = Near(y, o.Y, o.Bottom - r.Height); else x = Near(x, o.X, o.Right - r.Width); Rectangle c = new Rectangle(x, y, r.Width, r.Height); if (rest.Exists(delegate(Rectangle q) { return q.IntersectsWith(c); })) continue; double far = Math.Pow(x - r.X, 2) + Math.Pow(y - r.Y, 2); if (far < d) { d = far; best = c.Location; }
                } at[m] = best;
        }
        static int Near(int v, int a, int b) { return Math.Abs(v - a) < 90 ? a : Math.Abs(v - b) < 90 ? b : v; }
    }

    internal static class ScreenSavers
    {
        const string Key = @"Control Panel\Desktop"; [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, int flags); [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr h); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int LoadString(IntPtr h, int id, StringBuilder s, int n);
        public static string Get(string v) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? "" : Convert.ToString(k.GetValue(v, "")); }
        public static void Set(string v, string s) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) if (s == null) k.DeleteValue(v, false); else k.SetValue(v, s); }
        public static string Current { get { return Environment.ExpandEnvironmentVariables(Get("SCRNSAVE.EXE")); } }
        public static List<KeyValuePair<string, string>> All()
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); List<string> seen = new List<string>(); foreach (string d in new string[] { Setup.Dir, Environment.SystemDirectory, Environment.GetEnvironmentVariable("SystemRoot") }) if (Directory.Exists(d)) try { foreach (string f in Directory.GetFiles(d, "*.scr")) { string b = Path.GetFileName(f).ToLowerInvariant(); if (seen.Contains(b)) continue; seen.Add(b); l.Add(new KeyValuePair<string, string>(f, Name(f))); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            string c = Current; if (c.Length > 0 && File.Exists(c) && !l.Exists(delegate(KeyValuePair<string, string> k) { return Util.Same(Path.GetFileName(k.Key), Path.GetFileName(c)); })) l.Add(new KeyValuePair<string, string>(c, Name(c))); l.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.Compare(a.Value, b.Value, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        /// <summary>A screen saver keeps its name in text number 1.</summary>
        static string Name(string f) { IntPtr h = LoadLibraryEx(f, IntPtr.Zero, 2); if (h != IntPtr.Zero) try { StringBuilder s = new StringBuilder(128); if (LoadString(h, 1, s, 128) > 0 && s.ToString().Trim().Length > 0) return s.ToString().Trim(); } finally { FreeLibrary(h); } return Path.GetFileNameWithoutExtension(f); }
        public static Process Run(string f, string args) { try { ProcessStartInfo i = new ProcessStartInfo(f, args); i.UseShellExecute = false; return Process.Start(i); } catch (System.ComponentModel.Win32Exception e) { Log.Error("Screen saver " + f, e); return null; } }
    }

    /// <summary>A little monitor that runs the chosen screen saver.</summary>
    internal class SaverPreview : Paintable
    {
        readonly Panel glass = new Panel(); readonly string file; Process p;
        public SaverPreview(string f) { file = f; Size = new Size(184, 150); glass.BackColor = Color.Black; glass.SetBounds(16, 14, 152, 112); Controls.Add(glass); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (file.Length > 0 && File.Exists(file) && p == null) BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) p = ScreenSavers.Run(file, "/p " + glass.Handle.ToInt32()); })); }
        /// <summary>Two copies of a screen saver get in each other's way.</summary>
        public void Halt() { if (p == null) return; try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.Dispose(); p = null; glass.Invalidate(); }
        protected override void Dispose(bool d) { if (d) Halt(); base.Dispose(d); }
        protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; Theme.Fill(g, Theme.Mix(Theme.Surface, Theme.Sub, .45), new Rectangle(74, 134, 36, 10), 0); Theme.Fill(g, Theme.Mix(Theme.Surface, Theme.Sub, .45), new Rectangle(56, 143, 72, 6), 3); Theme.Fill(g, Color.FromArgb(24, 26, 32), new Rectangle(6, 4, 172, 132), 8); Theme.Stroke(g, Theme.Mix(Theme.Surface, Theme.Sub, .45), new Rectangle(6, 4, 172, 132), 8); }
    }

    internal static class DisplayPage
    {
        static string picked;
        static int Read(uint get) { int v = 0; Native.SpiInt(get, 0, ref v, 0); return v; }
        static void Effect(SettingsPage p, string t, string d, uint get, uint set, bool inParam) { Toggle g = new Toggle(Read(get) != 0); g.Changed += delegate { int v = g.Checked ? 1 : 0; Native.SpiPtr(set, inParam ? (uint)v : 0, new IntPtr(inParam ? 0 : v), 3); }; p.Row(t, d, g); }
        [DllImport("powrprof")] static extern int CallNtPowerInformation(int level, IntPtr i, int ci, byte[] o, int co);
        /// <summary>Seconds until the monitor turns off on mains power, 0 for never, -1 unknown.</summary>
        static int MonitorOff() { byte[] b = new byte[232]; try { return CallNtPowerInformation(0, IntPtr.Zero, 0, b, b.Length) == 0 ? BitConverter.ToInt32(b, 192) : -1; } catch (DllNotFoundException) { return -1; } catch (EntryPointNotFoundException) { return -1; } }
        static void SetMonitorOff(int minutes)
        {
            string id = "", name = ""; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\PowerCfg")) if (k != null) id = Convert.ToString(k.GetValue("CurrentPowerPolicy", "")); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\PowerCfg\PowerPolicies\" + id)) if (k != null) name = Convert.ToString(k.GetValue("Name", "")); if (name.Length == 0) return;
            try { ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/change \"" + name + "\" /monitor-timeout-ac " + minutes); i.UseShellExecute = false; i.CreateNoWindow = true; using (Process p = Process.Start(i)) if (!p.WaitForExit(5000) || p.ExitCode != 0) Log.Write("powercfg didn't change the monitor timeout"); } catch (System.ComponentModel.Win32Exception e) { Log.Error("powercfg", e); }
        }
        static string Minutes(int m) { return m == 0 ? "Never" : m == 1 ? "1 minute" : m < 60 ? m + " minutes" : m == 60 ? "1 hour" : m % 60 == 0 ? m / 60 + " hours" : m / 60 + " h " + m % 60 + " min"; }
        static void Pick(SettingsPage p, string t, string d, int[] all, int now, Setter<int> set) { List<int> l = new List<int>(all); if (!l.Contains(now)) { l.Add(now); l.Sort(); if (l.Remove(0)) l.Add(0); } p.Pick(t, d, l.ConvertAll<string>(Minutes).ToArray(), l.IndexOf(now), delegate(int i) { set(l[i]); }); }

        public static Control Page(ControlPanel w)
        {
            SettingsPage p = new SettingsPage(); p.Title("Display", null); List<Monitor> all = Monitor.All(); Monitor m = all.Find(delegate(Monitor x) { return x.Name == picked; }) ?? all.Find(delegate(Monitor x) { return x.Primary; }); MethodInvoker again = delegate { w.Defer("display"); };
            if (m != null)
            {
                bool several = all.Count > 1; if (several) p.Row("", "Click a monitor to change it. Drag them to match how they stand on your desk", null); MonitorMap map = new MonitorMap(all, m); map.Selected += delegate { picked = map.Picked.Name; again(); }; map.Moved += delegate { if (!Monitor.Arrange(all, map.Places, all.Find(delegate(Monitor x) { return x.Primary; }))) Msg.Show(w, "Display", "The display driver rejected that arrangement.", "error"); again(); }; p.Wide(map); p.Section(several ? "Monitor " + m.Number : "Monitor"); p.Row(m.Model, "Connected to " + m.Card + (m.Primary && several ? ". This is the main monitor" : ""), Holder(m, all, w, again));
                if (m.On)
                {
                    List<Native.DEVMODE> modes = m.Modes(); Native.DEVMODE now = m.Now; List<string> sizes = new List<string>(), deep = new List<string>(), rate = new List<string>(); List<Native.DEVMODE> sm = new List<Native.DEVMODE>(), dm = new List<Native.DEVMODE>(), rm = new List<Native.DEVMODE>();
                    foreach (Native.DEVMODE x in modes)
                    {
                        bool size = x.dmPelsWidth == now.dmPelsWidth && x.dmPelsHeight == now.dmPelsHeight, bits = x.dmBitsPerPel == now.dmBitsPerPel; string s = x.dmPelsWidth + " x " + x.dmPelsHeight; int at = sizes.IndexOf(s); if (at < 0) { sizes.Add(s); sm.Add(x); } else if (bits && (sm[at].dmBitsPerPel != now.dmBitsPerPel || x.dmDisplayFrequency == now.dmDisplayFrequency)) sm[at] = x;
                        if (size) { s = x.dmBitsPerPel == 32 ? "Highest (32-bit)" : x.dmBitsPerPel == 24 ? "High (24-bit)" : x.dmBitsPerPel == 16 ? "Medium (16-bit)" : "256 colours"; at = deep.IndexOf(s); if (at < 0) { deep.Add(s); dm.Add(x); } else if (x.dmDisplayFrequency == now.dmDisplayFrequency) dm[at] = x; } if (size && bits && x.dmDisplayFrequency > 1 && !rate.Contains(x.dmDisplayFrequency + " Hz")) { rate.Add(x.dmDisplayFrequency + " Hz"); rm.Add(x); }
                    }
                    Setter<Native.DEVMODE> go = delegate(Native.DEVMODE t) { if (!m.Use(t, false)) { Msg.Show(w, "Display", "The display driver rejected that setting.", "error"); again(); return; } bool keep = ControlPanel.KeepMode(w); if (keep) m.Use(t, true); else m.Use(now, true); again(); };
                    p.Pick("Screen resolution", null, sizes.ToArray(), sizes.IndexOf(now.dmPelsWidth + " x " + now.dmPelsHeight), delegate(int i) { go(sm[i]); }); p.Pick("Colours", null, deep.ToArray(), dm.FindIndex(delegate(Native.DEVMODE x) { return x.dmBitsPerPel == now.dmBitsPerPel; }), delegate(int i) { go(dm[i]); }); if (rate.Count > 0) p.Pick("Refresh rate", "Higher flickers less on older monitors", rate.ToArray(), rate.IndexOf(now.dmDisplayFrequency + " Hz"), delegate(int i) { go(rm[i]); });
                }
            }
            p.Section("Look"); p.Link("Wallpaper", "A picture, a web page or a plain colour", "Open", delegate { w.Go("desktop"); }); p.Link("Themes and colours", "Colours, dark mode, fonts and icons", "Open", delegate { w.Go("personalise"); });

            p.Section("Screen saver"); List<KeyValuePair<string, string>> l = ScreenSavers.All(); string cur = ScreenSavers.Current; int sel = cur.Length == 0 ? -1 : l.FindIndex(delegate(KeyValuePair<string, string> k) { return Util.Same(Path.GetFileName(k.Key), Path.GetFileName(cur)); }); List<string> names = new List<string>(); names.Add("None"); foreach (KeyValuePair<string, string> k in l) names.Add(k.Value); string file = sel < 0 ? "" : l[sel].Key;
            Panel h = new GlassPanel(); h.BackColor = Theme.Back; h.Size = new Size(200, 192); SaverPreview pic = new SaverPreview(file); pic.Location = new Point(8, 0); FlatButton full = new FlatButton("Preview", "play", null), opt = new FlatButton("Settings...", null, null); full.Enabled = opt.Enabled = file.Length > 0; int bw = full.Width + 8 + opt.Width; full.Location = new Point((200 - bw) / 2, 160); opt.Location = new Point(full.Right + 8, 160); h.Controls.AddRange(new Control[] { pic, full, opt });
            Setter<string> wait = delegate(string a) { pic.Halt(); Process r = ScreenSavers.Run(file, a); if (r == null) { again(); return; } r.EnableRaisingEvents = true; r.Exited += delegate { try { w.BeginInvoke(new MethodInvoker(delegate { r.Dispose(); w.Defer("display"); })); } catch (InvalidOperationException) { } }; }; full.Click += delegate { wait("/s"); }; opt.Click += delegate { wait("/c:" + w.Handle.ToInt32()); };
            p.Row("Preview", file.Length == 0 ? "No screen saver is chosen" : names[sel + 1], h); p.Pick("Screen saver", null, names.ToArray(), sel + 1, delegate(int i) { ScreenSavers.Set("SCRNSAVE.EXE", i == 0 ? null : l[i - 1].Key); Native.SpiPtr(17, i == 0 ? 0u : 1u, IntPtr.Zero, 3); again(); });
            if (file.Length > 0) { int s; if (!int.TryParse(ScreenSavers.Get("ScreenSaveTimeOut"), out s)) s = 600; Pick(p, "Start after", "Without mouse or keyboard use", new int[] { 1, 2, 3, 5, 10, 15, 20, 30, 45, 60, 120 }, Math.Max(1, s / 60), delegate(int v) { Native.SpiPtr(15, (uint)v * 60, IntPtr.Zero, 3); ScreenSavers.Set("ScreenSaveTimeOut", "" + v * 60); }); Toggle t = new Toggle(ScreenSavers.Get("ScreenSaverIsSecure") == "1"); t.Changed += delegate { ScreenSavers.Set("ScreenSaverIsSecure", t.Checked ? "1" : "0"); Native.SpiPtr(17, 1, IntPtr.Zero, 3); }; p.Row("Ask who is there afterwards", "Shows the logon screen, with your password if you have one", t); }

            p.Section("Power"); int off = MonitorOff(); if (off >= 0) Pick(p, "Turn off the monitor after", null, new int[] { 1, 2, 3, 5, 10, 15, 20, 25, 30, 45, 60, 120, 180, 240, 300, 0 }, off / 60, delegate(int v) { SetMonitorOff(v); again(); }); p.Link("Power options", "Standby, hibernation and the power button", "Open", delegate { Shell.StartOriginal(w, "powercfg.cpl"); });

            p.Section("Effects"); int smooth = Read(0x4A) == 0 ? 0 : Read(0x200A) == 2 ? 2 : 1; p.Pick("Smooth edges of text", "ClearType looks best on flat screens", new string[] { "Off", "Standard", "ClearType" }, smooth, delegate(int i) { Native.SpiPtr(0x4B, i == 0 ? 0u : 1u, IntPtr.Zero, 3); if (i > 0) Native.SpiPtr(0x200B, 0, new IntPtr(i), 3); });
            Effect(p, "Show windows while dragging", "Off shows only an outline", 0x26, 0x25, true); Effect(p, "Animate menus", null, 0x1002, 0x1003, false); Effect(p, "Shadows under menus", null, 0x1024, 0x1025, false); Effect(p, "Underline shortcut letters", "Off shows them only while you hold Alt", 0x100A, 0x100B, false);

            p.Section("More"); p.Link("Classic colours and fonts", "Windows' own Appearance page, for older programs", "Open", delegate { Shell.StartOriginal(w, "desk.cpl,,2"); }); p.Link("Graphics card and text size", "Windows' own Settings page. Choose Advanced there", "Open", delegate { Shell.StartOriginal(w, "desk.cpl,,3"); }); return p;
        }
        static Control Holder(Monitor m, List<Monitor> all, ControlPanel w, MethodInvoker again)
        {
            if (all.Count < 2 || m.Primary) return new TextLabel(""); Panel h = new GlassPanel(); h.BackColor = Theme.Back; FlatButton a = new FlatButton(m.On ? "Turn off" : "Extend desktop here", null, delegate { if (!m.Turn(!m.On, all)) Msg.Show(w, "Display", "The display driver rejected that.", "error"); again(); }), b = new FlatButton("Make main", null, delegate { Dictionary<Monitor, Point> at = new Dictionary<Monitor, Point>(); foreach (Monitor x in all) if (x.On) at[x] = x.Bounds.Location; if (!Monitor.Arrange(all, at, m)) Msg.Show(w, "Display", "The display driver rejected that.", "error"); again(); }); h.Controls.Add(a); if (m.On) { h.Controls.Add(b); b.Left = a.Right + 8; } h.Size = new Size(m.On ? b.Right : a.Right, 30); return h;
        }
    }
}
