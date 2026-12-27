using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>
    /// Opens XPerienceME's Task Manager, Notepad, Sound page and System Information wherever Windows would start its own.
    /// Windows looks up a replacement in its registry before starting a program, so no program file is changed. The
    /// originals stay where they are, and a copy under another name can always be opened from the new windows.
    /// </summary>
    internal static class WinApps
    {
        const string Options = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\", Own = @"SOFTWARE\XPerienceME\Programs";
        static readonly string[] names = { "taskmgr.exe", "notepad.exe", "sndvol32.exe", "msinfo32.exe", "control.exe" };
        public static bool Hooked(string n) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Options + n)) { string s = k == null ? null : k.GetValue("Debugger") as string; return s != null && s.EndsWith("/app"); } }
        static string Copies { get { return Path.Combine(Setup.Dir, "Originals"); } }
        static string Copy(string exe) { return Path.Combine(Copies, "Windows " + exe); }
        /// <summary>The program of Windows' that one of our windows stands in for, going by its title.</summary>
        public static string Behind(string title) { return title == "Task Manager" ? "taskmgr" : title.EndsWith(" - Internet") || title == "Internet" ? "iexplore" : title == "System Information" ? "msinfo32" : title.EndsWith(" - Notepad") ? "notepad" : null; }
        public static string Real(string exe)
        {
            string w = Environment.GetEnvironmentVariable("SystemRoot"); foreach (string f in new string[] { Path.Combine(Environment.SystemDirectory, exe), Path.Combine(w, exe), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), @"Microsoft Shared\MSInfo\" + exe), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Internet Explorer\" + exe) }) if (File.Exists(f)) return f; return null;
        }
        public static bool On { get { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Own)) return k != null; } }
        static string Command { get { return "\"" + Path.Combine(Setup.Dir, "XPerienceME.exe") + "\" /app"; } }
        public static void Enable()
        {
            Setup.RequireXp(); Registry.LocalMachine.CreateSubKey(Own).Close(); foreach (string n in names) Hook(n);
        }
        public static void Hook(string n)
        {
            string f = Real(n); if (f == null) return; if (!Util.Same(n, "iexplore.exe")) { Directory.CreateDirectory(Copies); File.Copy(f, Copy(n), true); }
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Options + n)) { string was = k.GetValue("Debugger") as string; if (!string.IsNullOrEmpty(was) && !was.EndsWith("/app")) { Log.Write(n + " already has a replacement, left as it is"); return; } k.SetValue("Debugger", Command); }
        }
        public static void Unhook(string n)
        {
            bool empty; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Options + n, true)) { if (k == null) return; string was = k.GetValue("Debugger") as string; if (was != null && was.EndsWith("/app")) k.DeleteValue("Debugger"); empty = k.ValueCount == 0 && k.SubKeyCount == 0; } if (empty) Registry.LocalMachine.DeleteSubKey(Options + n, false);
        }
        public static void Restore()
        {
            foreach (string n in names) Unhook(n);
            if (On) Registry.LocalMachine.DeleteSubKeyTree(Own);
        }
        /// <summary>Starts Windows' own program, past the replacement.</summary>
        public static void Original(IWin32Window owner, string exe, string args)
        {
            if (Util.Same(exe, "iexplore.exe")) { Explorer(args, false); return; }
            string f = Hooked(exe) && File.Exists(Copy(exe)) ? Copy(exe) : Real(exe) ?? exe; Shell.Start(owner, f, args.Length > 0 && args[0] != '/' && args[0] != '-' && args[0] != '"' ? "\"" + args + "\"" : args, null, null);
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUP { public int cb; public string r, desk, title; public int x, y, w, h, cw, ch, fill, flags; public short show, n; public IntPtr r2, i, o, e; }
        [StructLayout(LayoutKind.Sequential)] struct STARTED { public IntPtr Process, Thread; public int Pid, Tid; }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref STARTUP s, out STARTED p);
        [DllImport("kernel32")] static extern bool DebugSetProcessKillOnExit(bool kill);
        [DllImport("kernel32")] static extern bool DebugActiveProcessStop(int pid);
        [DllImport("kernel32")] static extern int ResumeThread(IntPtr t);
        [DllImport("kernel32")] static extern int WaitForSingleObject(IntPtr h, int ms);
        /// <summary>
        /// Internet Explorer only runs from its own folder under its own name, so a copy is no use. Windows skips the replacement
        /// for a program started by a debugger, so this starts it as one and lets go before it has run anything.
        /// </summary>
        static void Explorer(string args, bool wait)
        {
            string f = Real("iexplore.exe"); if (f == null) { Log.Write("Internet Explorer isn't installed"); return; } if (args.StartsWith("http", StringComparison.OrdinalIgnoreCase) && args.IndexOf(' ') < 0) args = "\"" + args + "\"";
            STARTUP s = new STARTUP(); s.cb = Marshal.SizeOf(typeof(STARTUP)); STARTED p; if (!CreateProcess(f, new StringBuilder("\"" + f + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 6, IntPtr.Zero, Path.GetDirectoryName(f), ref s, out p)) { Log.Write("Internet Explorer didn't start: " + Marshal.GetLastWin32Error()); return; }
            DebugSetProcessKillOnExit(false); DebugActiveProcessStop(p.Pid); ResumeThread(p.Thread); if (wait) WaitForSingleObject(p.Process, -1); Native.CloseHandle(p.Thread); Native.CloseHandle(p.Process);
        }
        /// <summary>"/app C:\...\notepad.exe file": Windows adds the program it was asked for and everything after it.</summary>
        public static int Run(string[] a)
        {
            if (a.Length < 2) return 2; string exe = Path.GetFileName(a[1]).ToLowerInvariant(), rest = Rest(a[1]);
            try { return Dispatch(exe, rest); }
            catch (Exception e) { Log.Error("Replacing " + exe, e); Original(null, exe, rest); return 1; } // a fault here must not leave the user without a Task Manager
        }
        static int Dispatch(string exe, string rest)
        {
            switch (exe)
            {
                case "taskmgr.exe": return Tasks(""); case "notepad.exe": return Notes(rest); case "sndvol32.exe": Application.Run(new ControlPanel("sound")); return 0;
                case "iexplore.exe": if (rest.StartsWith("SCODEF:", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("-Embedding", StringComparison.OrdinalIgnoreCase)) { Explorer(rest, true); return 0; } if (!Engine.Ready || rest.StartsWith("/") || rest.StartsWith("-") && !Util.Same(rest, "-nohome")) { Original(null, exe, rest); return 0; } return Browser.Run(rest.StartsWith("-") ? "" : rest.Trim('"')); // other programs start it with switches to use its parts
                case "control.exe": string page = rest.Length == 0 ? "home" : PageFor(exe, rest); if (page != null) { Application.Run(new ControlPanel(page)); return 0; } if (rest.IndexOf(".cpl", StringComparison.OrdinalIgnoreCase) > 0) { Shell.StartOriginal(null, rest); return 0; } break;
                case "msinfo32.exe": if (rest.Length > 0) { Original(null, exe, rest); return 0; } Application.Run(new SystemInfoWindow()); return 0; // its switches write reports
            }
            Original(null, exe, rest); return 0;
        }
        /// <summary>Everything after the program's name, as it was typed.</summary>
        static string Rest(string after) { string c = Environment.CommandLine; int i = c.IndexOf(after, c.IndexOf("/app", StringComparison.OrdinalIgnoreCase) + 4, StringComparison.OrdinalIgnoreCase); if (i < 0) return ""; return c.Substring(i + after.Length).TrimStart('"').Trim(); }
        public static int Tasks(string page)
        {
            IntPtr h = Native.FindWindow(null, "Task Manager"); if (h != IntPtr.Zero && WindowList.AppOf(h) == "taskmgr") { WindowList.Activate(h); return 0; } Application.Run(new TaskWindow(page)); return 0;
        }
        public static int Notes(string rest)
        {
            bool print = false; foreach (string s in new string[] { "/p ", "/a ", "/w " }) if (rest.StartsWith(s, StringComparison.OrdinalIgnoreCase)) { print = s == "/p "; rest = rest.Substring(3).Trim(); } Application.Run(new NotepadWindow(rest.Trim().Trim('"'), print)); return 0; // file names may hold spaces without quotes
        }
        /// <summary>Settings pages of ours that stand in for one of Windows' control panels.</summary>
        public static string PageFor(string file, string args)
        {
            string n = Path.GetFileName((file ?? "").Trim('"')).ToLowerInvariant(), a = (args ?? "").Trim().ToLowerInvariant(); if (n == "rundll32" || n == "rundll32.exe") { int i = a.IndexOf("control_rundll"); if (i < 0 || (i = a.IndexOf(' ', i)) < 0) return null; a = a.Substring(i + 1).Trim(); n = "control"; }
            if (n == "control" || n == "control.exe") { if (a == "userpasswords") return "users"; if (a == "desktop" || a == "color") return a == "color" ? "personalise" : "display"; n = a.Replace("\"", ""); int c = n.IndexOfAny(new char[] { ',', ' ' }); if (c > 0) n = n.Substring(0, c); n = Path.GetFileName(n); } else if (a.Length > 0) return null; return n == "desk.cpl" ? "display" : n == "nusrmgr.cpl" ? "users" : n == "mmsys.cpl" ? "sound" : null;
        }
    }

    /// <summary>Playback and recording devices, and the sounds Windows plays.</summary>
    internal static class Sounds
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct CAPS { public short mid, pid; public int ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; public int formats; public short channels, reserved; public int support; }
        [DllImport("winmm")] static extern int waveOutGetNumDevs();
        [DllImport("winmm")] static extern int waveInGetNumDevs();
        [DllImport("winmm", EntryPoint = "waveOutGetDevCapsW", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCaps(IntPtr id, ref CAPS c, int cb);
        [DllImport("winmm", EntryPoint = "waveInGetDevCapsW", CharSet = CharSet.Unicode)] static extern int waveInGetDevCaps(IntPtr id, ref CAPS c, int cb);
        const string Mapper = @"Software\Microsoft\Multimedia\Sound Mapper";
        public static List<string> Devices(bool rec) { List<string> l = new List<string>(); int n = rec ? waveInGetNumDevs() : waveOutGetNumDevs(); for (int i = 0; i < n; i++) { CAPS c = new CAPS(); int cb = Marshal.SizeOf(c); if ((rec ? waveInGetDevCaps(new IntPtr(i), ref c, cb) : waveOutGetDevCaps(new IntPtr(i), ref c, cb)) == 0) l.Add(c.name); } return l; }
        /// <summary>The number of the device programs use unless told otherwise.</summary>
        public static int Preferred(bool rec) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Mapper)) return k == null ? 0 : Math.Max(0, Devices(rec).IndexOf(Convert.ToString(k.GetValue(rec ? "Record" : "Playback", "")))); }
        public static void Prefer(bool rec, int id) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Mapper)) k.SetValue(rec ? "Record" : "Playback", Devices(rec)[id]); }

        const string Root = @"AppEvents\Schemes";
        public class Event { public string Key, Name; }
        static string Read(string key) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? "" : Convert.ToString(k.GetValue("", "")); }
        public static List<KeyValuePair<string, string>> Schemes() { List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + @"\Names")) if (k != null) foreach (string n in k.GetSubKeyNames()) { string s = Read(Root + @"\Names\" + n); if (s.Length > 0) l.Add(new KeyValuePair<string, string>(n, s)); } return l; }
        public static string Scheme { get { return Read(Root); } }
        public static List<Event> Events()
        {
            List<Event> l = new List<Event>(); using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Root + @"\Apps")) if (r != null) foreach (string app in r.GetSubKeyNames()) using (RegistryKey a = r.OpenSubKey(app)) foreach (string e in a.GetSubKeyNames()) { string n = Read(@"AppEvents\EventLabels\" + e); if (n.Length == 0) continue; Event v = new Event(); v.Key = Root + @"\Apps\" + app + "\\" + e; v.Name = n; l.Add(v); }
            l.Sort(delegate(Event a, Event b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        public static string FileOf(Event e) { string f = Environment.ExpandEnvironmentVariables(Read(e.Key + @"\.Current")); return f.Length > 0 && f.IndexOf('\\') < 0 ? Path.Combine(Environment.GetEnvironmentVariable("SystemRoot") + @"\Media", f) : f; }
        public static void Set(Event e, string f) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(e.Key + @"\.Current")) k.SetValue("", f, RegistryValueKind.ExpandString); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root)) k.SetValue("", ".Current"); }
        public static void Use(string scheme)
        {
            foreach (Event e in Events()) { object v = ""; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(e.Key + "\\" + scheme)) if (k != null) v = k.GetValue("", "", RegistryValueOptions.DoNotExpandEnvironmentNames); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(e.Key + @"\.Current")) k.SetValue("", v, RegistryValueKind.ExpandString); } using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root)) k.SetValue("", scheme);
        }
        public static void Play(string f) { try { using (System.Media.SoundPlayer p = new System.Media.SoundPlayer(f)) p.Play(); } catch (FileNotFoundException) { } catch (InvalidOperationException) { } catch (TimeoutException) { } }

        static void Level(SettingsPage p, string name, string hint, Mixer.Line l)
        {
            Panel h = new GlassPanel(); h.Size = new Size(300, 30); h.BackColor = Theme.Back; int v = Mixer.Level(l); Slider s = new Slider(0, 100, Math.Max(0, v)); s.Suffix = "%"; s.SetBounds(0, 3, 256, 24); s.Enabled = v >= 0; s.Changed += delegate { Mixer.SetLevel(l, s.Value); }; if (l.Main) s.Released += delegate { System.Media.SystemSounds.Beep.Play(); }; int m = Mixer.Silent(l); FlatButton b = new FlatButton("", m == 1 ? "mute" : "volume", null); b.Quiet = true; b.Enabled = m >= 0; b.SetBounds(266, 0, 34, 30); b.Click += delegate { int now = Mixer.Silent(l); Mixer.Silence(l, now != 1); b.Glyph = Mixer.Silent(l) == 1 ? "mute" : "volume"; b.Invalidate(); }; h.Controls.Add(s); h.Controls.Add(b); p.Row(name, hint, h);
        }
        public static Control Page(ControlPanel w)
        {
            SettingsPage p = new SettingsPage(); p.Title("Sound", null); List<string> outs = Devices(false), ins = Devices(true); if (outs.Count == 0) p.Row("No sound device was found", "Check that its driver is installed", new FlatButton("Device Manager", null, delegate { Shell.Start(w, "devmgmt.msc", "", null, null); }));
            else
            {
                p.Section("Play sound through"); int def = Math.Min(outs.Count - 1, Preferred(false)); for (int i = 0; i < outs.Count; i++) { int k = i; p.Wide(new DeviceCard(w, outs[i], i, false, i == def, delegate { Prefer(false, k); w.Defer("sound"); })); }
                List<Mixer.Line> l = Mixer.Lines(false); Mixer.Line master = l.Find(delegate(Mixer.Line x) { return x.Main; }); int? bal = master == null ? null : Mixer.Balance(master); if (bal.HasValue) { Slider s = new Slider(-100, 100, bal.Value); s.Suffix = null; s.Width = 240; s.Changed += delegate { Mixer.SetBalance(master, Math.Abs(s.Value) < 6 ? 0 : s.Value); }; s.Released += delegate { System.Media.SystemSounds.Beep.Play(); }; p.Row("Balance", "Left and right speaker", s); }
                int spk = Wave.Setup(w.Handle, -1); if (spk >= 0) p.Pick("Speakers", "Games and players mix their sound for these", Wave.Setups, spk, delegate(int i) { if (Wave.Setup(w.Handle, i) < 0) Msg.Show(w, "Speakers", "The sound driver rejected that.", "error"); w.Defer("sound"); });
                l.Remove(master); if (l.Count > 0) { p.Section("Volume of each source"); foreach (Mixer.Line x in l) Level(p, x.Name, null, x); }
                if (ins.Count > 0)
                {
                    p.Section("Record with"); def = Math.Min(ins.Count - 1, Preferred(true)); for (int i = 0; i < ins.Count; i++) { int k = i; p.Wide(new DeviceCard(w, ins[i], i, true, i == def, delegate { Prefer(true, k); w.Defer("sound"); })); }
                    List<Mixer.Line> r = Mixer.Lines(true).FindAll(delegate(Mixer.Line x) { return !x.Main; }); List<Mixer.Line> pick = r.FindAll(delegate(Mixer.Line x) { return Mixer.Picked(x) >= 0; }); if (pick.Count > 1) p.Pick("Record from", "The socket or program sound to record", pick.ConvertAll<string>(delegate(Mixer.Line x) { return x.Name; }).ToArray(), pick.FindIndex(delegate(Mixer.Line x) { return Mixer.Picked(x) == 1; }), delegate(int i) { Mixer.Pick(pick[i]); w.Defer("sound"); });
                    if (r.Count > 1) { p.Section("Recording level of each source"); foreach (Mixer.Line x in r) Level(p, x.Name, null, x); }
                }

            }
            p.Section("Sounds Windows plays"); List<KeyValuePair<string, string>> sc = Schemes(); string cur = Scheme; int at = sc.FindIndex(delegate(KeyValuePair<string, string> k) { return Util.Same(k.Key, cur); }); List<string> sn = new List<string>(); foreach (KeyValuePair<string, string> k in sc) sn.Add(k.Value); if (at < 0) { sn.Add("My own choice"); at = sn.Count - 1; }
            p.Pick("Sound scheme", null, sn.ToArray(), at, delegate(int i) { if (i >= sc.Count) return; if (Util.Same(cur, ".Current") && !Msg.Confirm(w, "Change sound scheme", "The sounds you chose yourself will be replaced by " + sc[i].Value + ".", "Change", false)) { w.Defer("sound"); return; } Use(sc[i].Key); w.Defer("sound"); });
            List<Event> ev = Events(); if (ev.Count > 0)
            {
                string[] en = ev.ConvertAll<string>(delegate(Event e) { return e.Name; }).ToArray(); Dropdown d = new Dropdown(en, Math.Max(0, Math.Min(picked, en.Length - 1))); d.Width = 230; p.Row("When this happens", null, d); Panel h = new GlassPanel(); h.Size = new Size(230, 30); h.BackColor = Theme.Back; TextLabel name = new TextLabel(""); FlatButton pl = new FlatButton("Play", "play", null), br = new FlatButton("Browse...", null, null), no = new FlatButton("None", null, null); pl.Location = new Point(0, 0); br.Location = new Point(pl.Right + 6, 0); no.Location = new Point(br.Right + 6, 0); h.Width = no.Right; h.Controls.AddRange(new Control[] { pl, br, no }); p.Row("Play this sound", " ", h);
                TextLabel hint = null; foreach (Control c in p.Controls) if (c is TextLabel && c.Text == " ") hint = (TextLabel)c; MethodInvoker show = delegate { picked = d.Index; string f = FileOf(ev[d.Index]); hint.Text = f.Length == 0 ? "No sound" : Path.GetFileName(f); pl.Enabled = f.Length > 0; no.Enabled = f.Length > 0; }; show(); d.Changed += delegate { show(); };
                pl.Click += delegate { Play(FileOf(ev[d.Index])); }; no.Click += delegate { Set(ev[d.Index], ""); w.Defer("sound"); }; br.Click += delegate { using (OpenFileDialog o = new OpenFileDialog()) { o.Filter = "Sounds (*.wav)|*.wav"; o.InitialDirectory = Environment.GetEnvironmentVariable("SystemRoot") + @"\Media"; if (o.ShowDialog(w) == DialogResult.OK) { Set(ev[d.Index], o.FileName); Play(o.FileName); w.Defer("sound"); } } };
            }
            p.Section("More"); p.Link("Voice and hardware", "Windows' own Sounds and Audio Devices", "Open", delegate { Shell.StartOriginal(w, "mmsys.cpl"); }); p.Link("Volume Control", "Windows' own mixer, with balance and recording sources", "Open", delegate { WinApps.Original(w, "sndvol32.exe", ""); }); return p;
        }
        static int picked;
    }
}
