using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    internal class TrayIcon { public IntPtr Wnd; public int Id, Callback, Version; public Image Picture; public string Tip = "", Key = "", Class = ""; public bool Hidden; }

    /// <summary>
    /// Owns the hidden Shell_TrayWnd window that Shell_NotifyIcon and SHAppBarMessage talk to,
    /// and hosts Windows' own tray objects (volume, network, safe removal, power).
    /// </summary>
    internal class TrayHost
    {
        public readonly List<TrayIcon> Icons = new List<TrayIcon>(); public event EventHandler Changed; public IntPtr Handle;
        class AppBar { public IntPtr Wnd; public int Callback, Edge = -1; public Rectangle R; }
        readonly List<AppBar> bars = new List<AppBar>(); readonly Native.WndProc proc; readonly List<object> services = new List<object>(); readonly Taskbar bar;

        public TrayHost(Taskbar b) { bar = b; proc = Proc; }
        public bool Create()
        {
            IntPtr inst = Native.GetModuleHandle(null);
            foreach (string n in new string[] { "Shell_TrayWnd", "TrayNotifyWnd" })
            {
                Native.WNDCLASSEX c = new Native.WNDCLASSEX(); c.cbSize = Marshal.SizeOf(typeof(Native.WNDCLASSEX)); c.lpfnWndProc = proc; c.hInstance = inst; c.lpszClassName = n;
                if (Native.RegisterClassEx(ref c) == 0) { Log.Write("RegisterClassEx " + n + " failed " + Marshal.GetLastWin32Error()); return false; }
            }
            Handle = Native.CreateWindowEx(Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST, "Shell_TrayWnd", "", unchecked((int)0x80000000), 0, 0, 10, 10, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            if (Handle == IntPtr.Zero) return false;
            Native.CreateWindowEx(0, "TrayNotifyWnd", "", 0x40000000, 0, 0, 10, 10, Handle, IntPtr.Zero, inst, IntPtr.Zero); return true;
        }
        public void Announce() { Native.PostMessage(Native.HWND_BROADCAST, Native.RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero); }

        static readonly Guid ShellService = new Guid("000214D2-0000-0000-C000-000000000046");
        public void StartServices()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\ShellServiceObjectDelayLoad"))
            {
                if (k == null) return;
                foreach (string n in k.GetValueNames())
                    try
                    {
                        object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(Convert.ToString(k.GetValue(n)))));
                        IOleCommandTarget t = o as IOleCommandTarget; if (t == null) continue; Guid g = ShellService; int hr = t.Exec(ref g, 2, 0, IntPtr.Zero, IntPtr.Zero); services.Add(o); Log.Write("Tray service " + n + " started, hr=0x" + hr.ToString("X"));
                    }
                    catch (Exception e) { Log.Error("Tray service " + n, e); } // third-party COM can fail any way it likes; the shell must still start
            }
        }
        public void StopServices()
        {
            foreach (object o in services) try { Guid g = ShellService; ((IOleCommandTarget)o).Exec(ref g, 3, 0, IntPtr.Zero, IntPtr.Zero); Marshal.ReleaseComObject(o); } catch (Exception e) { Log.Error("Stop tray service", e); }
            services.Clear();
        }

        IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            try
            {
                if (m == Native.WM_COPYDATA)
                {
                    Native.COPYDATASTRUCT c = (Native.COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(Native.COPYDATASTRUCT));
                    if (c.dwData == new IntPtr(1) && c.cbData >= 32) return Notify(c.lpData, c.cbData) ? new IntPtr(1) : IntPtr.Zero;
                    if (c.dwData == IntPtr.Zero && c.cbData >= 48) return AppBarMsg(c.lpData);
                    return IntPtr.Zero;
                }
                if (m == Native.WM_SYSCOMMAND && ((int)w & 0xFFF0) == 0xF130) { bar.ToggleStart(); return IntPtr.Zero; }
                if (m == Settings.ChangedMessage) { bar.Reload(); return IntPtr.Zero; } // broadcasts skip the taskbar form, which has a hidden owner
                if (m == Native.WM_DEVICECHANGE) Devices.Changed((int)w, l);
            }
            catch (Exception e) { Log.Error("TrayHost", e); return IntPtr.Zero; } // never let one bad caller unwind into native code
            return Native.DefWindowProc(h, m, w, l);
        }

        static string Str(IntPtr p, int off, int chars, int limit)
        {
            StringBuilder s = new StringBuilder(); for (int i = 0; i < chars && off + i * 2 + 1 < limit; i++) { char c = (char)Marshal.ReadInt16(p, off + i * 2); if (c == 0) break; s.Append(c); } return s.ToString();
        }
        bool Notify(IntPtr data, int size)
        {
            // Payload: signature, NIM_* message, then NOTIFYICONDATAW with 32-bit handles.
            int msg = Marshal.ReadInt32(data, 4), n = 8, cb = Marshal.ReadInt32(data, n), lim = Math.Min(size, n + cb); if (cb < 24) return false;
            IntPtr wnd = new IntPtr(Marshal.ReadInt32(data, n + 4)); int id = Marshal.ReadInt32(data, n + 8), flags = Marshal.ReadInt32(data, n + 12);
            TrayIcon i = Icons.Find(delegate(TrayIcon t) { return t.Wnd == wnd && t.Id == id; });
            if (msg == 2) { if (i == null) return false; Icons.Remove(i); Fire(); return true; }
            if (msg == 3) return i != null;
            if (msg == 4) { if (i == null || lim < n + 804) return false; i.Version = Marshal.ReadInt32(data, n + 800); return true; }
            if (msg == 0) { if (i != null || !Native.IsWindow(wnd)) return false; i = new TrayIcon(); i.Wnd = wnd; i.Id = id; int pid; Native.GetWindowThreadProcessId(wnd, out pid); i.Key = ProcName(pid) + ":" + id; i.Class = Native.ClassName(wnd); Icons.Add(i); Log.Write("Tray icon " + i.Key + " from " + i.Class); }
            else if (msg != 1 || i == null) return false;
            if ((flags & 1) != 0) i.Callback = Marshal.ReadInt32(data, n + 16);
            if ((flags & 2) != 0) { IntPtr copy = Native.CopyIcon(new IntPtr(Marshal.ReadInt32(data, n + 20))); TrayArt.Forget(i.Picture); i.Picture = Ico.FromHandle(copy, true); }
            if ((flags & 4) != 0) i.Tip = Str(data, n + 24, cb <= 152 ? 64 : 128, lim);
            if ((flags & 8) != 0 && lim >= n + 288 && (Marshal.ReadInt32(data, n + 284) & 1) != 0) i.Hidden = (Marshal.ReadInt32(data, n + 280) & 1) != 0;
            if ((flags & 16) != 0 && lim >= n + 936)
            {
                string text = Str(data, n + 288, 256, lim), title = Str(data, n + 804, 64, lim); int kind = Marshal.ReadInt32(data, n + 932) & 15; TrayIcon src = i;
                if (text.Length > 0) { Post(src, 0x402); Toast.Show(title, text, kind == 1 ? "info" : kind == 2 ? "warning" : kind == 3 ? "error" : null, i.Picture, delegate { Post(src, 0x405); }, delegate { Post(src, 0x404); }); }
            }
            Fire(); return true;
        }
        static string ProcName(int pid) { try { using (System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById(pid)) return p.ProcessName; } catch (ArgumentException) { return "?"; } catch (InvalidOperationException) { return "?"; } }
        void Fire() { if (Changed != null) Changed(this, EventArgs.Empty); }
        public void Post(TrayIcon i, int mouse) { if (i.Callback != 0) Native.PostMessage(i.Wnd, i.Callback, new IntPtr(i.Id), new IntPtr(mouse)); }
        /// <summary>Forwards a mouse message; also drops icons whose program has died.</summary>
        public void Mouse(TrayIcon i, int msg)
        {
            if (!Native.IsWindow(i.Wnd)) { Icons.Remove(i); Fire(); return; }
            int pid; Native.GetWindowThreadProcessId(i.Wnd, out pid); if (msg != 0x200) Native.AllowSetForegroundWindow(pid); Post(i, msg);
            if (i.Version >= 3) { if (msg == 0x205) Post(i, 0x7B); if (msg == 0x202) Post(i, 0x400); }
        }
        public void Sweep() { int n = Icons.RemoveAll(delegate(TrayIcon i) { return !Native.IsWindow(i.Wnd); }), b = bars.RemoveAll(delegate(AppBar a) { return !Native.IsWindow(a.Wnd); }); if (n > 0) Fire(); if (b > 0) bar.UpdateWorkArea(); }

        // ---- application desktop toolbars ----
        IntPtr AppBarMsg(IntPtr d)
        {
            IntPtr wnd = new IntPtr(Marshal.ReadInt32(d, 4)); int cbk = Marshal.ReadInt32(d, 8), edge = Marshal.ReadInt32(d, 12), msg = Marshal.ReadInt32(d, 36), pid = Marshal.ReadInt32(d, 44); IntPtr shared = new IntPtr(Marshal.ReadInt32(d, 40));
            Rectangle r = Rectangle.FromLTRB(Marshal.ReadInt32(d, 16), Marshal.ReadInt32(d, 20), Marshal.ReadInt32(d, 24), Marshal.ReadInt32(d, 28)); AppBar a = bars.Find(delegate(AppBar x) { return x.Wnd == wnd; });
            switch (msg)
            {
                case 0: if (a != null) return IntPtr.Zero; a = new AppBar(); a.Wnd = wnd; a.Callback = cbk; bars.Add(a); return new IntPtr(1);
                case 1: if (a != null) { bars.Remove(a); bar.UpdateWorkArea(); Tell(null); } return new IntPtr(1);
                case 2: case 3:
                    if (a == null) return IntPtr.Zero; Rectangle w = Remaining(a); int cx = r.Width, cy = r.Height;
                    r = edge == 0 ? new Rectangle(w.X, w.Y, cx, w.Height) : edge == 1 ? new Rectangle(w.X, w.Y, w.Width, cy) : edge == 2 ? new Rectangle(w.Right - cx, w.Y, cx, w.Height) : new Rectangle(w.X, w.Bottom - cy, w.Width, cy);
                    if (msg == 3) { bool moved = a.R != r || a.Edge != edge; a.R = r; a.Edge = edge; if (moved) { bar.UpdateWorkArea(); Tell(a); } } Reply(shared, pid, edge, r); return new IntPtr(1);
                case 4: return new IntPtr((Settings.AutoHide ? 1 : 0) | (Settings.AlwaysOnTop ? 2 : 0));
                case 5: Reply(shared, pid, bar.EdgeIndex, bar.Home); return new IntPtr(1);
                case 7: return Settings.AutoHide && edge == bar.EdgeIndex ? Handle : IntPtr.Zero;
                case 8: return new IntPtr(1);
            }
            return new IntPtr(1);
        }
        static void Reply(IntPtr shared, int pid, int edge, Rectangle r)
        {
            IntPtr p = shared == IntPtr.Zero ? IntPtr.Zero : Native.SHLockShared(shared, pid); if (p == IntPtr.Zero) return;
            Marshal.WriteInt32(p, 12, edge); Marshal.WriteInt32(p, 16, r.Left); Marshal.WriteInt32(p, 20, r.Top); Marshal.WriteInt32(p, 24, r.Right); Marshal.WriteInt32(p, 28, r.Bottom); Native.SHUnlockShared(p);
        }
        void Tell(AppBar except) { foreach (AppBar a in bars) if (a != except && a.Callback != 0) Native.PostMessage(a.Wnd, a.Callback, new IntPtr(1), IntPtr.Zero); }
        /// <summary>Primary screen minus the taskbar and every docked bar registered before the given one.</summary>
        public Rectangle RemainingAll() { return Remaining(null); }
        Rectangle Remaining(AppBar upTo)
        {
            Rectangle w = Util.Primary; if (!Settings.AutoHide) w = Cut(w, bar.EdgeIndex, bar.Home);
            foreach (AppBar a in bars) { if (a == upTo) break; if (a.Edge >= 0 && Util.Primary.IntersectsWith(a.R)) w = Cut(w, a.Edge, a.R); } return w;
        }
        static Rectangle Cut(Rectangle w, int e, Rectangle r)
        {
            switch (e) { case 0: return Rectangle.FromLTRB(Math.Max(w.Left, r.Right), w.Top, w.Right, w.Bottom); case 1: return Rectangle.FromLTRB(w.Left, Math.Max(w.Top, r.Bottom), w.Right, w.Bottom); case 2: return Rectangle.FromLTRB(w.Left, w.Top, Math.Min(w.Right, r.Left), w.Bottom); default: return Rectangle.FromLTRB(w.Left, w.Top, w.Right, Math.Min(w.Bottom, r.Top)); }
        }
    }
}
