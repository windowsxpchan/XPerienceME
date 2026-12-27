using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>
    /// Modern title bars for other programs. Four thin click-through windows lie over each program's title bar and borders,
    /// so the real frame underneath still does the moving, sizing and closing, and nothing is loaded into the program.
    /// This runs as its own process: if it stops, windows simply look like Windows XP again.
    /// </summary>
    internal class Frames : NativeWindow
    {
        delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [StructLayout(LayoutKind.Sequential)] struct TitleInfo { public int cb; public Native.RECT rc; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] state; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32")] static extern IntPtr SetWinEventHook(uint lo, uint hi, IntPtr mod, EventProc p, int pid, int tid, uint flags);
        [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32")] static extern bool GetTitleBarInfo(IntPtr h, ref TitleInfo t);
        [DllImport("user32")] static extern bool ClientToScreen(IntPtr h, ref Native.POINT p);
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Native.POINT p);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Native.POINT at, ref Native.POINT size, IntPtr src, ref Native.POINT from, int key, ref Blend b, int f);

        class Layer : NativeWindow
        {
            public Layer() { CreateParams p = new CreateParams(); p.Caption = ""; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x20 | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE; p.X = p.Y = -9000; p.Width = p.Height = 1; CreateHandle(p); }
            protected override void WndProc(ref Message m) { if (m.Msg == Native.WM_NCHITTEST) { m.Result = new IntPtr(-1); return; } base.WndProc(ref m); }
            public void Show(Bitmap b, Rectangle r)
            {
                IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bmp);
                try { Native.POINT at = Pt(r.X, r.Y), z = Pt(r.Width, r.Height), o = Pt(0, 0); Blend n = new Blend(); n.Alpha = 255; n.Format = 1; UpdateLayeredWindow(Handle, screen, ref at, ref z, dc, ref o, 0, ref n, 2); }
                finally { SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
            }
        }
        class Btn { public int Code, Right, Width; } // distance from the window's right edge
        class Frame
        {
            public IntPtr H; public Layer[] L = { new Layer(), new Layer(), new Layer(), new Layer() }; public Rectangle R; public string Key = ""; public bool Shown; public List<Btn> Buttons = new List<Btn>(); public int Cap, Edge; public Image Icon; public string Title = "";
            public bool Mine(IntPtr h) { foreach (Layer l in L) if (l.Handle == h) return true; return false; }
            public void Hide() { if (!Shown) return; Shown = false; foreach (Layer l in L) Native.ShowWindow(l.Handle, 0); }
            public void Dispose() { foreach (Layer l in L) l.DestroyHandle(); }
        }
        static Native.POINT Pt(int x, int y) { Native.POINT p = new Native.POINT(); p.X = x; p.Y = y; return p; }

        readonly Dictionary<IntPtr, Frame> frames = new Dictionary<IntPtr, Frame>(); readonly Dictionary<string, List<Btn>> hits = new Dictionary<string, List<Btn>>(); readonly Dictionary<IntPtr, bool> refused = new Dictionary<IntPtr, bool>();
        readonly List<IntPtr> hooks = new List<IntPtr>(); readonly EventProc proc; readonly System.Windows.Forms.Timer pointer = new System.Windows.Forms.Timer(), sweep = new System.Windows.Forms.Timer(), settle = new System.Windows.Forms.Timer(); readonly Process parent; IntPtr front, hotWnd; int hotBtn; Point last; bool queued; const int WM_SYNC = 0x8001;

        public static int Run(string pid)
        {
            Process p = null; int n; if (int.TryParse(pid, out n)) try { p = Process.GetProcessById(n); } catch (ArgumentException) { return 0; }
            Dress(); try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch (System.ComponentModel.Win32Exception) { }
            Frames f = new Frames(p); Application.Run(); f.Stop(); return 0;
        }
        static void Dress() { try { if (Settings.MatchWindows && Setup.IsShell) Skin.Apply(); else Skin.Restore(); } catch (System.IO.IOException e) { Log.Error("Skin", e); } catch (UnauthorizedAccessException e) { Log.Error("Skin", e); } }
        /// <summary>"/windows file": the visible windows from top to bottom, for bug reports.</summary>
        public static int Dump(string file)
        {
            System.Text.StringBuilder s = new System.Text.StringBuilder(); IntPtr p = Native.GetWindow(Native.GetForegroundWindow(), 0); for (int i = 0; p != IntPtr.Zero && i < 400; i++, p = Native.GetWindow(p, 2)) if (Native.IsWindowVisible(p)) { Native.RECT r; Native.GetWindowRect(p, out r); s.Append(p.ToString("X")).Append(p == Native.GetForegroundWindow() ? "*" : " ").Append(Above(p) ? "T " : "  ").Append(r.ToRectangle().X + "," + r.ToRectangle().Y + " " + r.ToRectangle().Width + "x" + r.ToRectangle().Height).Append(" ").Append(WindowList.AppOf(p)).Append(" ").Append(Native.WindowText(p)).Append("\r\n"); } System.IO.File.WriteAllText(file, s.ToString()); return 0;
        }
        Frames(Process owner)
        {
            parent = owner; CreateParams c = new CreateParams(); c.Caption = "XPerienceME frames"; c.ExStyle = Native.WS_EX_TOOLWINDOW; c.Style = unchecked((int)0x80000000); CreateHandle(c); proc = OnEvent; front = Native.GetForegroundWindow();
            foreach (uint[] r in new uint[][] { new uint[] { 3, 3 }, new uint[] { 0xA, 0xB }, new uint[] { 0x16, 0x17 }, new uint[] { 0x8001, 0x8004 }, new uint[] { 0x800B, 0x800C } }) hooks.Add(SetWinEventHook(r[0], r[1], IntPtr.Zero, proc, 0, 0, 2));
            settle.Interval = 800; settle.Tick += delegate { settle.Stop(); Dress(); }; // building a style takes a moment, so wait until a slider stops moving
            pointer.Interval = 40; pointer.Tick += delegate { Pointer(); }; pointer.Start(); sweep.Interval = 1500; sweep.Tick += delegate { if (parent != null && parent.HasExited) { Application.ExitThread(); return; } Sync(); }; sweep.Start(); Sync();
        }
        void Stop() { foreach (IntPtr h in hooks) UnhookWinEvent(h); foreach (Frame f in frames.Values) f.Dispose(); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYNC) { queued = false; Sync(); return; } if (m.Msg == Settings.ChangedMessage) { Reload(); return; } if (m.Msg == Native.WM_DISPLAYCHANGE || m.Msg == 0x31A) { hits.Clear(); Later(); } base.WndProc(ref m);
        }
        void Reload()
        {
            Settings.Load(); Theme.Apply(); if (!Setup.IsShell || !Settings.MatchWindows && !Settings.SnapWindows) { Dress(); Application.ExitThread(); return; } if (Style.Wanted) { settle.Stop(); settle.Start(); } else Dress(); hits.Clear(); refused.Clear(); foreach (Frame f in frames.Values) f.Key = ""; Later();
        }
        void Later() { if (queued) return; queued = true; Native.PostMessage(Handle, WM_SYNC, IntPtr.Zero, IntPtr.Zero); }

        void OnEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 && ev != 0x8004) return; Frame f; frames.TryGetValue(h, out f);
            switch (ev)
            {
                case 3: IntPtr was = front; front = h; Frame o; if (frames.TryGetValue(was, out o)) Place(o); if (f != null) Place(f); else Later(); break;
                case 0xA: DragStart(h); break; case 0xB: DragEnd(h); if (f != null) { f.Key = ""; Place(f); } break;
                case 0x8001: refused.Remove(h); if (f != null) { frames.Remove(h); f.Dispose(); } break;
                case 0x8003: case 0x16: if (f != null) f.Hide(); break;
                case 0x800B: if (f != null) Place(f); break;
                case 0x800C: if (f != null) { f.Title = Native.WindowText(h); Place(f); } break;
                case 0x8002: case 0x17: if (Native.GetParent(h) == IntPtr.Zero || f != null) Later(); break;
                default: Later(); break;
            }
        }
        /// <summary>Every visible window with a standard title bar has a frame, and every frame sits directly above its window.</summary>
        void Sync()
        {
            List<IntPtr> now = new List<IntPtr>(); Native.EnumWindows(delegate(IntPtr h, IntPtr p) { if (Settings.MatchWindows && Standard(h)) now.Add(h); return true; }, IntPtr.Zero); front = Native.GetForegroundWindow();
            foreach (IntPtr h in new List<IntPtr>(frames.Keys)) if (!now.Contains(h)) { frames[h].Dispose(); frames.Remove(h); }
            if (busy) { Later(); return; } foreach (IntPtr h in now) { Frame f; if (!frames.TryGetValue(h, out f)) { f = new Frame(); f.H = h; f.Title = Native.WindowText(h); f.Icon = Icon(h); frames[h] = f; } Native.RECT l; if (f.Shown && Native.GetWindowRect(f.L[0].Handle, out l) && l.ToRectangle() != new Rectangle(f.R.X, f.R.Y, f.R.Width, f.Cap)) f.Key = ""; Place(f); }
        }
        static Image Icon(IntPtr h) { string own = Settings.ModernIcons ? IconArt.ForWindow(h) : null; if (own != null) return Ico.Get(own, 16); Image i = WindowList.IconOf(h, 16); return i == null || i.Width == 16 ? i : Ico.Resize(i, 16, 16); }
        bool Standard(IntPtr h)
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || (Native.GetWindowLong(h, Native.GWL_STYLE) & 0xC00000) != 0xC00000) return false; bool no; if (refused.TryGetValue(h, out no)) return !no;
            if (Settings.PlainPrograms.Length > 0) { string app = WindowList.AppOf(h); foreach (string s in Settings.List(Settings.PlainPrograms)) if (Util.Same(s, app) || Util.Same(s, app + ".exe")) no = true; } refused[h] = no; return !no;
        }

        bool busy;
        void Place(Frame f)
        {
            if (busy) { Later(); return; } busy = true; try { Fit(f); } finally { busy = false; } // Windows can deliver another event while a program is being asked something
        }
        void Fit(Frame f)
        {
            Native.RECT wr; TitleInfo t = new TitleInfo(); t.cb = Marshal.SizeOf(typeof(TitleInfo)); if (!Native.IsWindowVisible(f.H) || Native.IsIconic(f.H) || !Native.GetWindowRect(f.H, out wr) || !GetTitleBarInfo(f.H, ref t)) { f.Hide(); return; }
            Rectangle r = wr.ToRectangle(), tb = t.rc.ToRectangle(); int cap = tb.Bottom - r.Top, edge = Border(f.H); Native.POINT cl = Pt(0, 0); ClientToScreen(f.H, ref cl);
            if (tb.Height < 8 || cap < 8 || cap > 70 || edge < 0 || edge > 20 || cl.Y < tb.Bottom - 2 || r.Width < 60 || r.Height < cap) { if (Settings.LogFrames) Log.Write("Frame skipped: " + f.Title + " " + r + " bar " + tb + " edge " + edge + " client " + cl.Y); f.Hide(); return; } // the program draws its own title bar
            Rectangle prev = f.R; f.R = r; bool zoom = Native.IsZoomed(f.H), same = f.Shown && r.Size == prev.Size && cap == f.Cap; int style = Native.GetWindowLong(f.H, Native.GWL_STYLE), ex = Native.GetWindowLong(f.H, Native.GWL_EXSTYLE);
            string kind = (style & 0x4F0000) + "," + (ex & 0x481) + "," + cap + "," + zoom; string key = kind + "|" + (f.H == front) + "|" + (hotWnd == f.H ? hotBtn : 0) + "|" + f.Title; Rectangle top = new Rectangle(r.X, r.Y, r.Width, cap); int off = zoom ? Math.Max(0, Screen.FromHandle(f.H).Bounds.Y - r.Y) : 0;
            Rectangle[] at = { top, new Rectangle(r.X, r.Y + cap, edge, r.Height - cap - edge), new Rectangle(r.Right - edge, r.Y + cap, edge, r.Height - cap - edge), new Rectangle(r.X, r.Bottom - edge, r.Width, edge) };
            if (!same || key != f.Key)
            {
                f.Buttons = Buttons(f.H, kind, r, cap); f.Cap = cap; f.Edge = edge; try { using (Bitmap b = Paint(f, top.Size, off, zoom, style, ex)) f.L[0].Show(b, top); if (!zoom && edge > 0 && (!same || key.Split('|')[1] != Part(f.Key))) for (int i = 1; i < 4; i++) if (at[i].Width > 0 && at[i].Height > 0) using (Bitmap b = Side(at[i], i, f.H == front)) f.L[i].Show(b, at[i]); } catch (ArgumentException e) { Log.Error("Frame of " + r.Size, e); f.Hide(); return; } f.Key = key;
            }
            else if (r != prev) for (int i = 0; i < 4; i++) Native.SetWindowPos(f.L[i].Handle, IntPtr.Zero, at[i].X, at[i].Y, 0, 0, 0x15);
            Stack(f, zoom || edge == 0 ? 1 : 4);
        }
        // GetTitleBarInfo leaves the icon out of the rectangle, so the border width comes from GetWindowInfo.
        [DllImport("user32")] static extern bool GetWindowInfo(IntPtr h, [In, Out] int[] info);
        static int Border(IntPtr h) { int[] i = new int[15]; i[0] = 60; return GetWindowInfo(h, i) ? i[12] : 0; }
        static string Part(string key) { string[] s = key.Split('|'); return s.Length > 1 ? s[1] : ""; }
        void Stack(Frame f, int n)
        {
            if (f.Shown && Chained(f, n)) return; IntPtr p = Native.GetWindow(f.H, 3);
            while (p != IntPtr.Zero && f.Mine(p)) p = Native.GetWindow(p, 3); bool top = Above(f.H); IntPtr after = p == IntPtr.Zero ? top ? Native.HWND_TOPMOST : IntPtr.Zero : p; // naming the neighbour above matters: Windows ignores "to the top" from a background process while another program is active
            for (int i = 0; i < 4; i++) { if (i >= n) { Native.ShowWindow(f.L[i].Handle, 0); continue; } Native.SetWindowPos(f.L[i].Handle, after, 0, 0, 0, 0, 0x13 | 0x40); if (Above(f.L[i].Handle) && !top) Native.SetWindowPos(f.L[i].Handle, Native.HWND_NOTOPMOST, 0, 0, 0, 0, 0x13); after = f.L[i].Handle; } f.Shown = true;
            if (!Chained(f, n)) { Native.SetWindowPos(f.H, f.L[n - 1].Handle, 0, 0, 0, 0, 0x4013); if (Settings.LogFrames) Log.Write("Frame order repaired: " + f.Title); } // nudges the window under its frame instead
        }
        /// <summary>True when the layers lie directly over the window, ignoring hidden windows in between.</summary>
        static bool Chained(Frame f, int n)
        {
            IntPtr p = f.H; for (int i = 0; i < n; i++) { do p = Native.GetWindow(p, 3); while (p != IntPtr.Zero && !Native.IsWindowVisible(p)); if (!f.Mine(p)) return false; } return true;
        }
        static bool Above(IntPtr h) { return (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0; }

        /// <summary>Asks the window which button lies where, so ours are drawn exactly over the real ones. The answer holds for every window of the same kind.</summary>
        List<Btn> Buttons(IntPtr h, string kind, Rectangle r, int cap)
        {
            List<Btn> l; if (hits.TryGetValue(kind, out l)) return l; l = new List<Btn>(); if ((Native.GetWindowLong(h, Native.GWL_STYLE) & 0x80000) == 0) return hits[kind] = l; Btn cur = null; int y = r.Top + cap * 6 / 10;
            for (int d = 3; d < 150 && d < r.Width; d++) { IntPtr res; if (Native.SendMessageTimeout(h, Native.WM_NCHITTEST, IntPtr.Zero, Native.LParam(r.Right - d, y), 2, 100, out res) == IntPtr.Zero) return l; int c = (int)res; if (c != 8 && c != 9 && c != 20 && c != 21) { cur = null; continue; } if (cur == null || cur.Code != c) { cur = new Btn(); cur.Code = c; cur.Right = d - 1; l.Add(cur); } cur.Width++; }
            if (l.Count > 0) hits[kind] = l; return l;
        }
        void Pointer()
        {
            Point p = Cursor.Position; Drag(p); if (p == last) return; last = p; IntPtr h = GetAncestor(WindowFromPoint(Pt(p.X, p.Y)), 2); Frame f; int hot = 0; if (frames.TryGetValue(h, out f) && f.Shown && p.Y < f.R.Y + f.Cap && p.Y >= f.R.Y + 2) { int d = f.R.Right - p.X; foreach (Btn b in f.Buttons) if (d > b.Right && d <= b.Right + b.Width) hot = b.Code; }
            if (h == hotWnd && hot == hotBtn) return; Frame old; IntPtr was = hotWnd; hotWnd = h; hotBtn = hot; if (was != h && frames.TryGetValue(was, out old)) Place(old); if (f != null) Place(f);
        }

        // ---- snapping ----
        IntPtr drag, pressed; Rectangle dragFrom; bool sizing, wasDown; Point pressAt; SnapPreview sheet; Snap.Zone zone;
        void DragStart(IntPtr h)
        {
            if (!Settings.SnapWindows || !Snap.Can(h)) return; Native.RECT r; Native.GetWindowRect(h, out r); drag = h; dragFrom = r.ToRectangle(); zone = Snap.Zone.None; Point p = Cursor.Position; sizing = (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x40000) == 0 && (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x10000) == 0;
        }
        /// <summary>Follows the pointer during a drag, and pulls a maximised or snapped window loose when its title bar is dragged.</summary>
        void Drag(Point p)
        {
            if (!Settings.SnapWindows) return; bool down = (Native.GetAsyncKeyState(Native.GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0;
            if (down && !wasDown) { pressAt = p; IntPtr h = GetAncestor(WindowFromPoint(Pt(p.X, p.Y)), 2), res; pressed = Snap.Can(h) && (Native.IsZoomed(h) || Snap.Of(h) != Snap.Zone.None) && Native.SendMessageTimeout(h, Native.WM_NCHITTEST, IntPtr.Zero, Native.LParam(p.X, p.Y), 2, 100, out res) != IntPtr.Zero && (int)res == 2 ? h : IntPtr.Zero; } wasDown = down;
            if (pressed != IntPtr.Zero && down && Math.Abs(p.X - pressAt.X) + Math.Abs(p.Y - pressAt.Y) > 8)
            {
                IntPtr h = pressed; pressed = IntPtr.Zero; bool moving = drag == h; if (moving) Native.PostMessage(h, 0x1F, IntPtr.Zero, IntPtr.Zero); drag = IntPtr.Zero; if (Snap.Loosen(h, p)) { Native.PostMessage(h, Native.WM_NCLBUTTONDOWN, new IntPtr(2), Native.LParam(p.X, p.Y)); return; }
            }
            if (!down) pressed = IntPtr.Zero; if (drag == IntPtr.Zero) return; Native.RECT r; if (!Native.GetWindowRect(drag, out r)) { drag = IntPtr.Zero; return; } if (r.ToRectangle().Size != dragFrom.Size) sizing = true;
            zone = sizing || !down || r.ToRectangle() == dragFrom ? Snap.Zone.None : Snap.At(p); if (sheet == null) sheet = new SnapPreview(); sheet.At(zone == Snap.Zone.None ? Rectangle.Empty : Snap.Area(zone, Screen.FromPoint(p)));
        }
        void DragEnd(IntPtr h)
        {
            if (sheet != null) sheet.At(Rectangle.Empty); if (h != drag) return; drag = IntPtr.Zero; Native.RECT r; if (sizing || !Native.GetWindowRect(h, out r) || r.ToRectangle().Size != dragFrom.Size || r.ToRectangle() == dragFrom) return; // cancelled with Esc, or resized
            Point p = Cursor.Position; Snap.Zone z = Snap.At(p); if (z != Snap.Zone.None) Snap.To(h, z, Screen.FromPoint(p), dragFrom);
        }

        // ---- painting ----
        Bitmap Paint(Frame f, Size z, int off, bool zoom, int style, int ex)
        {
            bool on = f.H == front; Color back = Theme.TitleBack(on); Bitmap under = Settings.Glass ? Glass.Under(new Rectangle(f.R.Location, z), back, Glass.Alpha + (on ? 0 : 25)) : null; Color ink = on ? Theme.On(back) : Theme.Mix(Theme.On(back), back, .45); Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) using (Brush fill = under == null ? (Brush)new SolidBrush(back) : new TextureBrush(under)) using (SolidBrush text = new SolidBrush(ink)) using (Pen line = new Pen(Theme.TitleLine(on)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; g.PixelOffsetMode = PixelOffsetMode.Half;
                if (zoom || Square(f.H)) { g.FillRectangle(fill, 0, 0, z.Width, z.Height); if (!zoom) g.DrawLines(line, new PointF[] { new PointF(.5f, z.Height), new PointF(.5f, .5f), new PointF(z.Width - .5f, .5f), new PointF(z.Width - .5f, z.Height) }); } else using (GraphicsPath p = Corner(new RectangleF(0, 0, z.Width, z.Height + 20), 6)) using (GraphicsPath q = Corner(new RectangleF(.5f, .5f, z.Width - 1, z.Height + 20), 6)) { g.FillPath(fill, p); g.DrawPath(line, q); }
                int y = off, h = z.Height - off, x = f.Edge + 6 + (zoom ? 2 : 0), stop = z.Width - f.Edge - 4; bool tool = (ex & Native.WS_EX_TOOLWINDOW) != 0;
                foreach (Btn n in f.Buttons)
                {
                    Rectangle r = new Rectangle(z.Width - n.Right - n.Width, y + 3, n.Width, h - 6); stop = Math.Min(stop, r.X); bool hot = hotWnd == f.H && hotBtn == n.Code, dead = n.Code == 8 && (style & 0x20000) == 0 || n.Code == 9 && (style & 0x10000) == 0; Color c = dead ? Theme.Mix(ink, back, .65) : ink;
                    if (hot && !dead) { Theme.Fill(g, n.Code == 20 ? Theme.Danger : Theme.Mix(back, ink, .12), Rectangle.Inflate(r, -1, 0), 5); if (n.Code == 20) c = Color.White; }
                    if (n.Code == 21) using (StringFormat s = new StringFormat()) using (SolidBrush w = new SolidBrush(c)) { s.Alignment = s.LineAlignment = StringAlignment.Center; g.DrawString("?", Theme.Bold, w, r, s); } else Ico.DrawGlyph(g, n.Code == 20 ? "close" : n.Code == 8 ? "min" : zoom ? "restore" : "max", r, Math.Min(tool ? 12 : 16, Math.Min(r.Width, r.Height)), c);
                }
                if (f.Icon != null && (ex & 0x81) == 0 && (style & 0x80000) != 0) { g.DrawImage(f.Icon, new Rectangle(x, y + (h - 16) / 2, 16, 16)); x += 23; }
                using (StringFormat s = new StringFormat(StringFormatFlags.NoWrap)) { s.Trimming = StringTrimming.EllipsisCharacter; s.LineAlignment = StringAlignment.Center; s.HotkeyPrefix = HotkeyPrefix.None; g.DrawString(f.Title, Theme.Font, text, new RectangleF(x, y + 1, Math.Max(1, stop - x - 6), h), s); }
            }
            if (under != null) under.Dispose(); return b;
        }
        // Console windows are never themed by Windows XP, so theirs have square corners.
        [DllImport("user32")] static extern int GetWindowRgn(IntPtr h, IntPtr rgn);
        [DllImport("gdi32")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
        static bool Square(IntPtr h) { IntPtr r = CreateRectRgn(0, 0, 0, 0); try { return GetWindowRgn(h, r) == 0; } finally { DeleteObject(r); } }
        static GraphicsPath Corner(RectangleF r, float d) { GraphicsPath p = new GraphicsPath(); p.AddArc(r.X, r.Y, d * 2, d * 2, 180, 90); p.AddArc(r.Right - d * 2, r.Y, d * 2, d * 2, 270, 90); p.AddLine(r.Right, r.Bottom, r.X, r.Bottom); p.CloseFigure(); return p; }
        static Bitmap Side(Rectangle z, int which, bool on)
        {
            Bitmap b = Settings.Glass ? Glass.Under(z, Theme.TitleBack(on), Glass.Alpha + (on ? 0 : 25)) : new Bitmap(z.Width, z.Height, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) using (SolidBrush line = new SolidBrush(Theme.TitleLine(on)))
            { if (!Settings.Glass) g.Clear(Theme.TitleBack(on)); if (which != 2) g.FillRectangle(line, 0, 0, 1, z.Height); if (which != 1) g.FillRectangle(line, z.Width - 1, 0, 1, z.Height); if (which == 3) g.FillRectangle(line, 0, z.Height - 1, z.Width, 1); } return b;
        }
    }
}
