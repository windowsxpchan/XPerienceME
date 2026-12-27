using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("XPerienceME")]
[assembly: AssemblyProduct("XPerienceME")]
[assembly: AssemblyDescription("A modern, customisable shell for Windows XP")]
[assembly: AssemblyVersion("0.5.0.0")]
[assembly: AssemblyFileVersion("0.5.0.0")]

namespace XPerienceME
{
    internal static class Program
    {
        public const int ExitRestart = 10, ExitExplorer = 20, ExitDone = 30; static int exit; static Taskbar bar;

        [STAThread]
        static int Main(string[] a)
        {
            string cmd = a.Length > 0 ? a[0].ToLowerInvariant() : "", arg = a.Length > 1 ? a[1] : ""; if (cmd == "/lockservice") { System.ServiceProcess.ServiceBase.Run(new LockScreen.Service()); return 0; } Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Error("UI", e.Exception); }; AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("FATAL " + e.ExceptionObject); }; Settings.Load(); Theme.Apply();
            if (Saver.Here) return Saver.Run(a);
            switch (cmd)
            {
                case "": if (Setup.InstalledHere) return Guard(); Application.Run(new SetupForm()); return 0;
                case "/frames": return Frames.Run(arg); case "/windows": return Frames.Dump(arg); case "/guard": return Guard(); case "/shell": return RunShell();
                case "/install": return Setup.Run(delegate { Setup.Install(true); }); case "/uninstall": case "/setup": Application.Run(new SetupForm()); return 0; case "/disable": return Setup.Run(Setup.Disable);
                case "/explore": Application.Run(new ExplorerWindow(arg.Length > 0 ? arg : Settings.ExplorerHome, null)); return 0; case "/search": Application.Run(new ExplorerWindow(Places.Computer, arg)); return 0;
                case "/screens": return arg == "on" ? Setup.Run(delegate { Screens.EnableLogon(); Screens.EnableBoot(); }) : arg == "logon" ? Setup.Run(Screens.EnableLogon) : arg == "refresh" ? Setup.Run(Screens.Refresh) : arg == "off" ? Setup.Run(Screens.Remove) : Screens.Build(arg, a[2]); case "/run": Application.Run(new RunDialog()); return 0; case "/weather": Application.Run(new PlaceDialog()); return 0; case "/webitem": return WebItemDialog.Run(arg, a.Length > 3 ? a[2] : "", a.Length > 3 ? a[3] : ""); case "/autoplay": Application.Run(new AutoPlayDialog(arg)); return 0; case "/forecast": Application.Run(new ForecastWindow()); return 0; case "/article": Application.Run(new ReaderWindow(arg)); return 0; case "/burn": return Burner.Burn(); case "/control": Application.Run(new ControlPanel(arg)); return 0; case "/power": Application.Run(new PowerDialog(arg == "logoff")); return 0; case "/shots": return Shots.Run(arg); case "/shot": return Shots.One(arg, a.Length > 2 ? a[2] : "shot.png");
                case "/app": return WinApps.Run(a); case "/taskmgr": return WinApps.Tasks(arg); case "/notepad": return WinApps.Notes(string.Join(" ", a, 1, a.Length - 1)); case "/sysinfo": Application.Run(new SystemInfoWindow()); return 0;
                case "/programs": return arg == "on" || arg == "off" ? Setup.Run(arg == "on" ? new MethodInvoker(WinApps.Enable) : WinApps.Restore) : 2;
                case "/browse": return Browser.Run(string.Join(" ", a, 1, a.Length - 1)); case "/weblinks": return arg == "on" || arg == "off" ? Setup.Run(arg == "on" ? new MethodInvoker(WebLinks.Enable) : WebLinks.Restore) : 2; case "/engine": return Setup.Run(delegate { Engine.Install(string.Join(" ", a, 1, a.Length - 1)); });
                case "/lockcard": return a.Length > 2 ? LockScreen.Card(arg, a[2]) : 2; case "/calendar": Application.Run(new CalendarWindow(arg, a.Length > 2 && a[2] == "new")); return 0;
                case "/icons": return Shots.Icons(arg);
                case "/style": return arg == "on" || arg == "off" ? Setup.Run(delegate { Setup.Match(arg == "on"); }) : 2;
            }
            Application.Run(new ExplorerWindow(a[0], null)); return 0;
        }

        /// <summary>
        /// The process Windows starts at logon. It runs the shell as a child, restarts it after a crash, and
        /// falls back to Windows Explorer when it keeps failing or when Shift is held, so the user is never locked out.
        /// </summary>
        static int Guard()
        {
            if (Util.ShiftDown) { Log.Write("Shift held at logon: starting Windows Explorer"); StartExplorer(); return 0; } Queue<DateTime> falls = new Queue<DateTime>(); bool first = true;
            while (true)
            {
                int code; ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath, "/shell"); i.UseShellExecute = false; using (Process p = Process.Start(i)) { Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); if (first && ShiftHeld(p)) { Log.Write("Shift held after logon: starting Windows Explorer"); try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { } StartExplorer(); return 0; } first = false; p.WaitForExit(); code = p.ExitCode; } Log.Write("Shell ended with code " + code);
                if (code == ExitDone || Native.GetSystemMetrics(0x2000) != 0) return 0; /* logging off; anything else unexpected is a crash, even code 0 */ if (code == ExitExplorer) { StartExplorer(); return 0; } if (code == ExitRestart) continue;
                falls.Enqueue(DateTime.Now); while (falls.Count > 0 && (DateTime.Now - falls.Peek()).TotalSeconds > 60) falls.Dequeue(); if (falls.Count >= 3) { StartExplorer(); MessageBox.Show("XPerienceME stopped three times in a minute, so Windows Explorer has been started instead.\n\nDetails: " + Log.FilePath, "XPerienceME", MessageBoxButtons.OK, MessageBoxIcon.Warning); return 1; }
            }
        }
        // A key pressed on the Welcome screen only shows up here once it repeats, so watch for the first seconds.
        static bool ShiftHeld(Process p) { int held = 0; for (int t = 0; t < 5000; t += 50) { if (p.WaitForExit(50)) return false; held = Util.ShiftDown ? held + 50 : 0; if (held >= 500) return true; } return false; }
        static void StartExplorer() { Process.Start(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "explorer.exe")); }
        public static void Leave(int code) { exit = code; if (bar != null) bar.Shutdown(); Application.Exit(); }

        // Windows refuses an owned window, and ShowInTaskbar = false gives a form a hidden owner.
        static void ClaimShell(Form desk) { Native.SetWindowLong(desk.Handle, -8, 0); if (!Native.SetShellWindow(desk.Handle)) Log.Write("SetShellWindow failed, error " + Marshal.GetLastWin32Error()); }
        static int RunShell()
        {
            if (Native.GetShellWindow() != IntPtr.Zero || Native.FindWindow("Shell_TrayWnd", null) != IntPtr.Zero) { MessageBox.Show("Another shell is already running, so XPerienceME can't take over this session.\n\nUse Switch in Control Panel > Shell, then log off and on.", "XPerienceME"); return ExitDone; }
            Log.Write("Shell starting, " + Environment.OSVersion + ", .NET " + Environment.Version); foreach (string n in new string[] { "msgina: ShellReadyEvent", "Global\\msgina: ShellReadyEvent" }) { IntPtr h = Native.OpenEvent(2, false, n); if (h != IntPtr.Zero) { Native.SetEvent(h); Native.CloseHandle(h); } } // lets the Welcome screen close
            DesktopForm desk = new DesktopForm(); desk.Show(); ClaimShell(desk); bar = new Taskbar(true); bar.Desktop = desk; Toast.Bar = bar; TrayHost tray = new TrayHost(bar); if (tray.Create()) { bar.Tray = tray; tray.Changed += delegate { bar.LayoutBar(); }; } else Log.Write("Tray host unavailable");
            bar.Show(); bar.Place(); bar.UpdateWorkArea(); tray.Announce(); SystemEvents.SessionEnding += delegate { exit = ExitDone; }; SystemEvents.SessionSwitch += delegate(object o, SessionSwitchEventArgs e) { ReminderPopup.Switched(e.Reason); };
            System.Windows.Forms.Timer late = new System.Windows.Forms.Timer(); late.Interval = 300; late.Tick += delegate { late.Dispose(); tray.StartServices(); Devices.Watch(bar); try { Native.ShellDDEInit(true); } catch (EntryPointNotFoundException) { Log.Write("Shell DDE not available"); } if (Settings.RunStartupItems) Startup.Run(); }; late.Start();
            ApplicationContext ctx = new ApplicationContext(); Application.Run(ctx); return exit;
        }
    }

    /// <summary>Runs everything Explorer would run at logon, once per session.</summary>
    internal static class Startup
    {
        const string Cv = @"Software\Microsoft\Windows\CurrentVersion\";
        public static void Run()
        {
            const string mark = "XPerienceME.StartupDone"; if (Native.GlobalFindAtom(mark) != 0) return; Native.GlobalAddAtom(mark); if (Util.ShiftDown) return;
            FileOps.Background(delegate
            {
                Once(Registry.LocalMachine, true); Keys(Registry.LocalMachine, Cv + @"Policies\Explorer\Run"); Keys(Registry.LocalMachine, Cv + "Run"); Keys(Registry.CurrentUser, Cv + @"Policies\Explorer\Run"); Keys(Registry.CurrentUser, Cv + "Run");
                foreach (string d in new string[] { Places.CommonStartup, Places.Startup }) if (d.Length > 0 && Directory.Exists(d)) foreach (string f in Directory.GetFiles(d)) if (!Util.Same(Path.GetFileName(f), "desktop.ini") && (File.GetAttributes(f) & FileAttributes.Hidden) == 0) Shell.Start(null, f, "", d, null, true); Once(Registry.CurrentUser, false);
            });
        }
        static void Keys(RegistryKey root, string path) { using (RegistryKey k = root.OpenSubKey(path)) { if (k == null) return; foreach (string n in k.GetValueNames()) Exec(Convert.ToString(k.GetValue(n))); } }
        static void Once(RegistryKey root, bool wait)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(Cv + "RunOnce", true)) { if (k == null) return; foreach (string n in k.GetValueNames()) { string c = Convert.ToString(k.GetValue(n)); bool after = n.StartsWith("!"); if (!after) k.DeleteValue(n, false); Process p = Exec(c); if (p != null) { if (wait) p.WaitForExit(120000); p.Dispose(); } if (after) k.DeleteValue(n, false); } }
            }
            catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } // limited users can't write HKLM; Windows runs those for an administrator
        }
        static Process Exec(string cmd)
        {
            if (cmd.Trim().Length == 0) return null; string f, a; Shell.SplitCommand(cmd, out f, out a); Log.Write("Startup: " + cmd);
            try { ProcessStartInfo i = new ProcessStartInfo(f, a); i.ErrorDialog = false; string d = Shell.SafeDir(f); if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) i.WorkingDirectory = d; return Process.Start(i); }
            catch (System.ComponentModel.Win32Exception e) { Log.Write("Startup failed: " + cmd + ": " + e.Message); return null; } catch (FileNotFoundException e) { Log.Write("Startup failed: " + cmd + ": " + e.Message); return null; }
        }
    }

    /// <summary>
    /// Installs per user through the "custom user interface" policy value. The machine-wide Winlogon shell stays
    /// explorer.exe, so other accounts are unaffected and removal is one registry value.
    /// </summary>
    internal static class Setup
    {
        const string PolicyKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\System", UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\XPerienceME";
        public static string Dir { get { return Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "XPerienceME"); } } // no spaces, so the shell command needs no quoting
        public static string ExePath { get { return Path.Combine(Dir, "XPerienceME.exe"); } } public static bool InstalledHere { get { return Util.Same(Application.StartupPath, Dir); } }
        public static bool IsShell { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PolicyKey)) return k != null && Convert.ToString(k.GetValue("Shell", "")).IndexOf("XPerienceME.exe", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public static int Run(MethodInvoker m) { try { m(); return 0; } catch (UnauthorizedAccessException e) { Log.Error("Setup", e); return 5; } catch (IOException e) { Log.Error("Setup", e); return 1; } catch (System.Security.SecurityException e) { Log.Error("Setup", e); return 5; } }
        public static void RequireXp() { Version v = Environment.OSVersion.Version; if (v.Major != 5 || v.Minor < 1) throw new IOException("XPerienceME replaces the shell on Windows XP and Server 2003 only. This is " + Environment.OSVersion.VersionString + "."); }
        public static void Install(bool enable)
        {
            RequireXp(); Unschedule(); LockScreen.Halt(); Directory.CreateDirectory(Dir); if (!InstalledHere) { foreach (string f in new string[] { "XPerienceME.exe", "README.md", "LICENSE" }) { string s = Path.Combine(Application.StartupPath, f); if (File.Exists(s)) { string d = Path.Combine(Dir, f); if (File.Exists(d)) { string old = d + ".old"; if (File.Exists(old)) File.Delete(old); File.Move(d, old); } File.Copy(s, d, true); File.SetAttributes(d, FileAttributes.Normal); } } }
            Saver.Place(); LockScreen.Install(); using (RegistryKey k = Registry.LocalMachine.CreateSubKey(UninstKey)) { k.SetValue("DisplayName", "XPerienceME"); k.SetValue("DisplayVersion", Application.ProductVersion); k.SetValue("Publisher", "XPerienceME"); k.SetValue("DisplayIcon", ExePath); k.SetValue("UninstallString", ExePath + " /uninstall"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); }
            string group = Path.Combine(Places.CommonPrograms, "XPerienceME"); Directory.CreateDirectory(group); Shell.CreateLink(Path.Combine(group, "XPerienceME Settings.lnk"), ExePath, "/control", "Customise XPerienceME"); Shell.CreateLink(Path.Combine(group, "Calendar.lnk"), ExePath, "/calendar", "Events and reminders"); Shell.CreateLink(Path.Combine(group, "Remove XPerienceME.lnk"), ExePath, "/uninstall", "Switch back to Windows Explorer");
            string ngen = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "ngen.exe"); if (File.Exists(ngen)) { ProcessStartInfo i = new ProcessStartInfo(ngen, "install \"" + ExePath + "\" /nologo"); i.CreateNoWindow = true; i.UseShellExecute = false; using (Process p = Process.Start(i)) p.WaitForExit(120000); } if (WinApps.On) WinApps.Enable(); if (enable) Enable(); // precompiled code roughly halves start time
        }
        public static void Enable() { RequireXp(); if (!File.Exists(ExePath)) throw new IOException("Install XPerienceME first."); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(PolicyKey)) k.SetValue("Shell", ExePath); SetFileManager(true); string w = Path.GetFileName(Wallpaper.Current); if (w.Length == 0 || Util.Same(w, "Bliss.bmp")) Glass.UsePaper(); Saver.Adopt(); /* only ever replaces the stock wallpaper */ }
        public static void Disable() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PolicyKey, true)) if (k != null && IsShell) k.DeleteValue("Shell", false); SetFileManager(false); Skin.Restore(); if (WebPaper.On) WebPaper.Stop(); Glass.RestorePaper(); Saver.Restore(); foreach (MethodInvoker m in new MethodInvoker[] { WebLinks.Restore, WinApps.Restore, SysIcons.Restore, Screens.Remove, SysFiles.Restore, LockScreen.Remove }) try { m(); } catch (UnauthorizedAccessException) { Log.Write(m.Method.DeclaringType.Name + " needs an administrator to change back"); } catch (System.Security.SecurityException) { Log.Write(m.Method.DeclaringType.Name + " needs an administrator to change back"); } }
        /// <summary>The parts of other programs that need an administrator: buttons and scroll bars (after a restart) and icons.</summary>
        public static void Match(bool on) { if (on) { WinApps.Enable(); SysFiles.Enable(); SysIcons.Enable(); } else { WinApps.Restore(); SysIcons.Restore(); SysFiles.Restore(); } }
        /// <summary>
        /// Uninstall asks Windows to delete the files at the next restart. Installing again before that restart has to take
        /// the request back, or the restart would delete the new files. Only our own entries are touched.
        /// </summary>
        static void Unschedule()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager", true))
            {
                string[] v = k == null ? null : k.GetValue("PendingFileRenameOperations") as string[]; if (v == null || v.Length % 2 != 0) return; List<string> keep = new List<string>();
                for (int i = 0; i < v.Length; i += 2) { string f = v[i].StartsWith(@"\??\") ? v[i].Substring(4) : v[i]; bool ours = Util.Same(f, Dir) || f.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase); foreach (string x in Screens.KernelFiles) ours |= Util.Same(f, x); if (ours && v[i + 1].Length == 0) continue; keep.Add(v[i]); keep.Add(v[i + 1]); }
                if (keep.Count == v.Length) return; if (keep.Count == 0) k.DeleteValue("PendingFileRenameOperations"); else k.SetValue("PendingFileRenameOperations", keep.ToArray(), RegistryValueKind.MultiString);
            }
        }
        public static void Uninstall()
        {
            Disable(); Engine.Remove(); Screens.Forget(); foreach (string x in Screens.KernelFiles) if (File.Exists(x)) MoveFileEx(x, null, 4); try { string g = Path.Combine(Places.CommonPrograms, "XPerienceME"); if (Directory.Exists(g)) Directory.Delete(g, true); Registry.LocalMachine.DeleteSubKeyTree(UninstKey); } catch (ArgumentException) { } // already removed
            // Program files are in use until the next restart; ask Windows to remove them then.
            foreach (string f in new string[] { "XPerienceME.exe.old", "XPerienceME.exe", "XPerienceME.scr", "README.md", "README.md.old", "LICENSE", "LICENSE.old", Screens.Files[0], Screens.Files[1] }) MoveLater(f); if (Directory.Exists(Dir)) foreach (string f in Directory.GetFiles(Dir, "x*.old")) MoveFileEx(f, null, 4); foreach (string n in new string[] { "Icons", "Originals" }) TreeLater(Path.Combine(Dir, n));
            if (SysFiles.Waiting != -1) { MoveLater(@"Backup\uxtheme.dll"); MoveLater("Backup"); } MoveLater(""); // the backup stays until Windows has really put the original back
        }
        /// <summary>Has Windows remove a folder and all it holds during the next restart.</summary>
        public static void TreeLater(string d) { if (!Directory.Exists(d)) return; foreach (string f in Directory.GetFiles(d)) MoveFileEx(f, null, 4); foreach (string x in Directory.GetDirectories(d)) TreeLater(x); MoveFileEx(d, null, 4); }
        static void MoveLater(string f) { string p = f.Length == 0 ? Dir : Path.Combine(Dir, f); if (File.Exists(p) || Directory.Exists(p)) MoveFileEx(p, null, 4); }
        [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool MoveFileEx(string a, string b, int f);

        // Folder double-clicks in other programs: a per-user verb on Directory and Drive, removed again on uninstall.
        const string Verb = "XPerienceME";
        public static bool IsFileManager { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Directory\shell")) return k != null && Util.Same(Convert.ToString(k.GetValue("")), Verb); } }
        public static void SetFileManager(bool on)
        {
            foreach (string c in new string[] { "Directory", "Drive" }) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + c + @"\shell"))
            {
                if (on) { k.SetValue("", Verb); using (RegistryKey v = k.CreateSubKey(Verb)) v.SetValue("", "Open"); using (RegistryKey v = k.CreateSubKey(Verb + @"\command")) v.SetValue("", "\"" + (File.Exists(ExePath) ? ExePath : Application.ExecutablePath) + "\" /explore \"%1\""); }
                else { if (Util.Same(Convert.ToString(k.GetValue("")), Verb)) k.DeleteValue("", false); if (Array.IndexOf(k.GetSubKeyNames(), Verb) >= 0) k.DeleteSubKeyTree(Verb); }
            }
        }
    }

    internal class SetupForm : ChromeForm
    {
        public SetupForm()
        {
            Text = "XPerienceME Setup"; SetIcon("logo"); Resizable = false; ClientSize = new Size(520, 362); bool on = Setup.IsShell, there = File.Exists(Setup.ExePath), update = on && !Setup.InstalledHere; GlassPicture p = new GlassPicture(); p.Image = Ico.Get("logo", 72); p.SetBounds(26, 60, 72, 72); Controls.Add(p); TextLabel h = new TextLabel("XPerienceME"); h.Heading = true; h.SetBounds(116, 58, 380, 34); Controls.Add(h);
            TextLabel t = new TextLabel(update ? "XPerienceME is already your shell. Update replaces it with this copy and keeps your settings." : on ? "XPerienceME is your shell. You can switch back to Windows Explorer, or remove XPerienceME completely." : "Replaces the taskbar, Start menu, desktop, file explorer, Run and Control Panel for your account. Windows Explorer stays installed."); t.SetBounds(116, 94, 380, 66); Controls.Add(t);
            TextLabel s = new TextLabel("If something goes wrong, hold Shift while logging on to start Windows Explorer instead."); s.Muted = true; s.SetBounds(116, 160, 380, 40); Controls.Add(s); string zip = Engine.Find(); bool offer = (!on || update) && (zip != null || Engine.Ready); int y = offer ? 338 : 302; if (offer) ClientSize = new Size(520, 398); FlatButton close = new FlatButton("Close", null, delegate { Close(); }); close.SetBounds(410, y, 84, 32); Controls.Add(close); CancelButton = close;
            Toggle look = new Toggle(!update || Screens.LogonOn || Screens.BootOn || !Screens.Offered); if (!on || update) { look.Location = new Point(116, 216); Controls.Add(look); TextLabel lk = new TextLabel("Modern logon and boot screens, for all accounts"); lk.SetBounds(170, 216, 330, 22); Controls.Add(lk); }
            Toggle match = new Toggle(SysFiles.Patched && SysFiles.Waiting != -1 || SysFiles.Waiting == 1); if (!on || update) { match.Location = new Point(116, 246); Controls.Add(match); TextLabel mt = new TextLabel("Matching buttons, scroll bars and icons in other programs. Changes one Windows file, after backing it up"); mt.SetBounds(170, 246, 330, 40); Controls.Add(mt); }
            Toggle web = new Toggle(WebLinks.On || !Engine.Ready); if (offer) { web.Location = new Point(116, 290); Controls.Add(web); TextLabel wt = new TextLabel("Modern web browser in place of Internet Explorer, using Supermium's engine"); wt.SetBounds(170, 290, 330, 40); Controls.Add(wt); }
            FlatButton go = new FlatButton(update ? "Update" : on ? "Switch back" : there ? "Install again" : "Install", null, delegate { Do(on && !update ? new MethodInvoker(Setup.Disable) : delegate { Setup.Install(true); Look(look.Checked); Setup.Match(match.Checked); if (offer) Web(web.Checked, zip); }, update ? "The new version starts at the next logon." : on ? "Windows Explorer will be your shell at the next logon." : "XPerienceME will be your shell at the next logon."); }); go.Primary = true; go.SetBounds(284, y, 118, 32); Controls.Add(go); if (there) { FlatButton rm = new FlatButton("Remove completely", "delete", delegate { if (Msg.Confirm(this, "Remove XPerienceME", "Remove XPerienceME and go back to Windows Explorer? Your settings, and the browser's history and cookies, stay in your profile folder.", "Remove", true)) Do(Setup.Uninstall, "XPerienceME will be gone after you restart Windows."); }); rm.Location = new Point(26, y); Controls.Add(rm); } AcceptButton = go;
        }
        static void Web(bool on, string zip)
        {
            if (!on) { WebLinks.Restore(); return; }
            try { if (!Engine.Ready || Engine.Newer() != null) Engine.Install(zip); WebLinks.Enable(); } catch (IOException e) { throw new IOException("XPerienceME is installed and starts at the next logon, but the browser wasn't added. " + e.Message); }
        }
        static void Look(bool on)
        {
            if (!on) { Screens.Remove(); return; }
            try { Screens.EnableLogon(); Screens.EnableBoot(); } catch (IOException e) { throw new IOException("XPerienceME is installed and starts at the next logon, but the logon or boot screen wasn't changed. " + e.Message); }
        }
        void Do(MethodInvoker m, string done)
        {
            string err = null; Cursor = Cursors.WaitCursor; try { m(); } catch (UnauthorizedAccessException) { err = "Setup needs an administrator account."; } catch (System.Security.SecurityException) { err = "Setup needs an administrator account."; } catch (IOException e) { err = e.Message; } Cursor = Cursors.Default; if (err != null) { Msg.Show(this, "XPerienceME Setup", err, "error"); return; } bool boot = SysFiles.Waiting != 0; if (Msg.Confirm(this, "Done", boot ? done.Replace("at the next logon", "after you restart Windows") + " Restart now?" : done + " Log off now?", boot ? "Restart" : "Log off", false)) { if (boot) Power.Restart(); else Power.LogOff(); } Close();
        }
    }
}
