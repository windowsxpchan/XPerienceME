using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>
    /// Calendar events on the lock screen. Windows keeps that screen on a desktop of its own that only the system may
    /// use, so a small service puts the cards there. While an account is locked, its shell writes what is due to a file
    /// in that account's settings folder. The service reads it with that account's own rights, takes plain text from it
    /// and nothing else, and shows it in a process that accepts no input beyond a click that hides it.
    /// </summary>
    internal static class LockScreen
    {
        const string Name = "XPerienceMELock", FileName = "lockscreen.txt"; public const int Most = 4;
        public static readonly string[] Choices = { "Show the title and time", "Only say that something is due", "Show nothing" };

        // ---- the shell's side ----
        public static bool Locked; static string File_ { get { return Path.Combine(Settings.Dir, FileName); } }
        /// <summary>Tells the service what to show: title, time and colour of each event. An empty list clears the lock screen.</summary>
        public static void Tell(List<string[]> l)
        {
            try
            {
                if (!Locked || l.Count == 0 || Settings.LockEvents >= 2) { if (File.Exists(File_)) File.Delete(File_); return; }
                StringBuilder s = new StringBuilder("1\t" + Settings.DarkMode + "\t" + ColorTranslator.ToHtml(Theme.Accent) + "\r\n"); foreach (string[] c in l) s.Append(Flat(Settings.LockEvents == 1 ? "Calendar event" : c[0]) + "\t" + Flat(c[1]) + "\t" + c[2] + "\r\n"); File.WriteAllText(File_, s.ToString(), Encoding.UTF8);
            }
            catch (IOException e) { Log.Error("Lock screen", e); } catch (UnauthorizedAccessException e) { Log.Error("Lock screen", e); }
        }
        [DllImport("wtsapi32", SetLastError = true)] static extern bool WTSRegisterSessionNotification(IntPtr h, int f);
        static IntPtr heard;
        /// <summary>Asks to hear about locking. Right after a cold start Windows is not ready for that yet, so the taskbar keeps asking until it is.</summary>
        public static void Listen(IntPtr h)
        {
            if (heard == h || !WTSRegisterSessionNotification(h, 0)) return; heard = h; IntPtr d = OpenInputDesktop(0, false, 1); if (d != IntPtr.Zero) CloseDesktop(d); else ReminderPopup.Switched(Microsoft.Win32.SessionSwitchReason.SessionLock); // locked before Windows was ready to say so
        }
        [DllImport("user32", SetLastError = true)] static extern IntPtr OpenInputDesktop(int f, bool inherit, int access); [DllImport("user32")] static extern bool CloseDesktop(IntPtr d);
        public const int WM_WTSSESSION_CHANGE = 0x2B1;
        static string Flat(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s) { if (b.Length == 120) break; b.Append(char.IsControl(c) ? ' ' : c); } return b.ToString(); }

        // ---- the service ----
        public static bool Installed { get { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name)) return k != null; } }
        static int Sc(string a) { ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), a); i.UseShellExecute = false; i.CreateNoWindow = true; try { using (Process p = Process.Start(i)) return p.WaitForExit(15000) ? p.ExitCode : -1; } catch (Win32Exception e) { Log.Error("sc", e); return -1; } }
        /// <summary>Lets go of the program file, before it is replaced or removed.</summary>
        public static void Halt() { if (!Installed) return; try { using (ServiceController c = new ServiceController(Name)) if (c.Status != ServiceControllerStatus.Stopped) { c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)); } } catch (InvalidOperationException e) { Log.Error("Lock screen service", e); } catch (System.ServiceProcess.TimeoutException e) { Log.Error("Lock screen service", e); } }
        public static void Install() { if (!Installed) { int r = Sc("create " + Name + " binPath= \"" + Setup.ExePath + " /lockservice\" start= auto DisplayName= \"XPerienceME lock screen\""); if (r != 0) { Log.Write("The lock screen service couldn't be added (" + r + ")"); return; } Sc("description " + Name + " \"Shows calendar events that are due on the lock screen.\""); } Sc("start " + Name); }
        public static void Remove() { if (!Installed) return; Halt(); int r = Sc("delete " + Name); if (r != 0) Log.Write("The lock screen service couldn't be removed (" + r + ")"); }

        public class Service : ServiceBase
        {
            System.Threading.Timer t; Process card; string shown = ""; readonly object gate = new object();
            public Service() { ServiceName = Name; CanHandleSessionChangeEvent = true; CanShutdown = true; AutoLog = false; }
            protected override void OnStart(string[] a) { t = new System.Threading.Timer(delegate { Look(); }, null, 2000, 2000); }
            protected override void OnStop() { lock (gate) { if (t != null) t.Dispose(); t = null; Clear(); } }
            protected override void OnShutdown() { OnStop(); }
            protected override void OnSessionChange(SessionChangeDescription c)
            {
                lock (gate) if (t != null) t.Change(300, 2000); // sooner than the next look
            }
            void Clear() { shown = ""; if (card == null) return; try { if (!card.HasExited) card.Kill(); } catch (InvalidOperationException) { } catch (Win32Exception) { } card.Dispose(); card = null; }
            void Look()
            {
                lock (gate)
                {
                    if (t == null) return; StringBuilder s = new StringBuilder(); int n = 0;
                    foreach (int id in Sessions()) { string f = Read(id); if (f == null) continue; string[] l = f.Split('\n'), h = l[0].TrimEnd('\r').Split('\t'); if (h.Length != 3 || h[0] != "1") continue; if (s.Length == 0) s.Append(l[0].TrimEnd('\r')).Append('\n'); for (int i = 1; i < l.Length && n < Most; i++) if (l[i].Split('\t').Length == 3) { s.Append(l[i].TrimEnd('\r')).Append('\n'); n++; } }
                    int at = WTSGetActiveConsoleSessionId(); string key = n == 0 || at < 0 ? "" : at + "|" + s; if (key == shown) return; Clear(); if (key.Length > 0 && Start(at, Convert.ToBase64String(Encoding.UTF8.GetBytes(s.ToString())))) shown = key;
                }
            }
            /// <summary>Accounts that are logged on. Only a locked one has the file, and it is looked for rather than waiting to be told, since a service that starts early misses that.</summary>
            static List<int> Sessions()
            {
                List<int> l = new List<int>(); IntPtr p; int n; if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out p, out n)) return l; for (int i = 0; i < n; i++) l.Add(Marshal.ReadInt32(p, i * 12)); WTSFreeMemory(p); return l;
            }
            /// <summary>Reads the file as the account it belongs to, never with the service's own rights.</summary>
            static string Read(int session)
            {
                IntPtr u; if (!WTSQueryUserToken(session, out u)) return null; try
                {
                    StringBuilder d = new StringBuilder(260); if (SHGetFolderPath(IntPtr.Zero, 0x1A, u, 0, d) != 0) return null;
                    using (WindowsImpersonationContext c = WindowsIdentity.Impersonate(u)) try { string f = Path.Combine(Path.Combine(d.ToString(), "XPerienceME"), FileName); if (!File.Exists(f)) return null; using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] b = new byte[4096]; int n = s.Read(b, 0, b.Length); return Encoding.UTF8.GetString(b, 0, n).TrimStart('\uFEFF'); } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } finally { c.Undo(); }
                }
                finally { CloseHandle(u); }
            }
            bool Start(int session, string text)
            {
                IntPtr me, copy = IntPtr.Zero; if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0xF01FF, out me)) return false; try
                {
                    if (!DuplicateTokenEx(me, 0xF01FF, IntPtr.Zero, 2, 1, out copy) || !SetTokenInformation(copy, 12, ref session, 4)) return false; STARTUPINFO i = new STARTUPINFO(); i.cb = Marshal.SizeOf(typeof(STARTUPINFO)); i.lpDesktop = @"WinSta0\Winlogon"; PROCESS_INFORMATION p;
                    if (!CreateProcessAsUser(copy, Setup.ExePath, new StringBuilder("\"" + Setup.ExePath + "\" /lockcard " + Process.GetCurrentProcess().Id + " " + text), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, Setup.Dir, ref i, out p)) return false; CloseHandle(p.hThread); try { card = Process.GetProcessById(p.dwProcessId); IntPtr keep = card.Handle; } catch (ArgumentException) { card = null; } CloseHandle(p.hProcess); return card != null;
                }
                finally { CloseHandle(me); if (copy != IntPtr.Zero) CloseHandle(copy); }
            }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
        [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
        [DllImport("kernel32")] static extern int WTSGetActiveConsoleSessionId(); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("wtsapi32", EntryPoint = "WTSEnumerateSessionsW", SetLastError = true)] static extern bool WTSEnumerateSessions(IntPtr s, int r, int v, out IntPtr p, out int n); [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p); [DllImport("wtsapi32", SetLastError = true)] static extern bool WTSQueryUserToken(int s, out IntPtr t);
        [DllImport("shell32", EntryPoint = "SHGetFolderPathW", CharSet = CharSet.Unicode)] static extern int SHGetFolderPath(IntPtr w, int id, IntPtr token, int f, StringBuilder p);
        [DllImport("advapi32", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, int a, out IntPtr t); [DllImport("advapi32", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr t, int a, IntPtr sa, int level, int type, out IntPtr n); [DllImport("advapi32", SetLastError = true)] static extern bool SetTokenInformation(IntPtr t, int c, ref int v, int n);
        [DllImport("advapi32", EntryPoint = "CreateProcessAsUserW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessAsUser(IntPtr t, string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, int f, IntPtr env, string dir, ref STARTUPINFO i, out PROCESS_INFORMATION p);

        // ---- the card ----
        public static int Card(string parent, string text)
        {
            int id; string s; if (!int.TryParse(parent, out id)) return 1; try { s = Encoding.UTF8.GetString(Convert.FromBase64String(text)); } catch (FormatException) { return 1; } string[] l = s.Split('\n'), h = l[0].Split('\t'); if (h.Length != 3) return 1; Settings.DarkMode = h[1] == "True"; Settings.Accent = Theme.CleanHex(h[2]) ?? Settings.Accent; Theme.Apply(); List<string[]> c = new List<string[]>(); for (int i = 1; i < l.Length && c.Count < Most; i++) { string[] f = l[i].Split('\t'); if (f.Length == 3) c.Add(f); } if (c.Count == 0) return 1; using (Cards w = new Cards(id, c)) Application.Run(w); return 0;
        }
        class Cards : Form
        {
            const int H = 78, Gap = 10; readonly List<string[]> all; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); Bitmap back;
            public Cards(int parent, List<string[]> l)
            {
                all = l; Text = "Calendar"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Rectangle s = Screen.PrimaryScreen.Bounds; Bounds = new Rectangle(s.Right - 372 - 16, s.Y + 16, 372, l.Count * (H + Gap) - Gap);
                Region r = new Region(); r.MakeEmpty(); for (int i = 0; i < l.Count; i++) r.Union(Theme.Round(Box(i), Math.Max(1, Settings.CornerRadius))); Region = r; using (Bitmap b = Glass.Snap()) if (b != null) back = Glass.Behind(b, Bounds, Theme.Surface, Glass.Alpha);
                t.Interval = 1000; t.Tick += delegate { try { using (Process p = Process.GetProcessById(parent)) if (p.HasExited) Close(); } catch (ArgumentException) { Close(); return; } Top_(); }; t.Start();
            }
            void Top_() { Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); }
            static RectangleF Box(int i) { return new RectangleF(0, i * (H + Gap), 372, H); }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; return p; } }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Hide(); t.Stop(); } // the event itself still waits on the desktop
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; if (back != null) g.DrawImage(back, new Rectangle(Point.Empty, back.Size)); else g.Clear(Theme.Surface);
                for (int i = 0; i < all.Count; i++) { int y = i * (H + Gap); Theme.Fill(g, Theme.Parse(all[i][2], Theme.Accent), new Rectangle(0, y, 5, H), 0); g.DrawImage(Ico.Get("clock", 40), 18, y + 19, 40, 40); Theme.Draw(g, all[i][0], Theme.Title, new Rectangle(70, y + 14, 288, 26), Theme.Text, Theme.Left); Theme.Draw(g, all[i][1], Theme.Bold, new Rectangle(70, y + 42, 288, 20), Theme.Sub, Theme.Left); Theme.Stroke(g, Theme.Border, new Rectangle(0, y, 372, H), Settings.CornerRadius); }
            }
            protected override void Dispose(bool d) { if (d) { t.Dispose(); if (back != null) back.Dispose(); } base.Dispose(d); }
        }
    }
}
