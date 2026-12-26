using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>What can be done with a new disc or drive. The list comes from Windows, so programs that add themselves to AutoPlay appear too.</summary>
    internal static class AutoPlay
    {
        public class Choice { public string Id, Text, By, Icon; public MethodInvoker Go; }
        const string Handlers = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers";
        [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder o, int n, IntPtr r);

        /// <summary>Music, DVD, Pictures, Songs, Videos, Mixed or Files.</summary>
        public static string KindOf(string root)
        {
            if (Directory.Exists(Path.Combine(root, "VIDEO_TS"))) return "DVD"; int pic = 0, song = 0, film = 0, seen = 0; Stack<string> todo = new Stack<string>(); todo.Push(root); bool cd = new DriveInfo(root).DriveType == DriveType.CDRom;
            while (todo.Count > 0 && seen < 1500)
            {
                string d = todo.Pop(); string[] files, dirs; try { files = Directory.GetFiles(d); dirs = Directory.GetDirectories(d); } catch (UnauthorizedAccessException) { continue; }
                foreach (string f in files) { seen++; string x = Path.GetExtension(f); if (cd && d == root && Util.Same(x, ".cda")) return "Music"; string k = Ico.ForExtension(x); if (k == "image") pic++; else if (k == "audio") song++; else if (k == "video") film++; } if (d.Split('\\').Length < 5) foreach (string s in dirs) todo.Push(s);
            }
            int kinds = (pic > 0 ? 1 : 0) + (song > 0 ? 1 : 0) + (film > 0 ? 1 : 0); return kinds == 0 ? "Files" : kinds > 1 ? "Mixed" : pic > 0 ? "Pictures" : song > 0 ? "Songs" : "Videos";
        }
        public static string Words(string kind) { switch (kind) { case "Music": return "audio CDs"; case "DVD": return "DVD films"; case "Pictures": return "drives with pictures"; case "Songs": return "drives with music files"; case "Videos": return "drives with video files"; case "Mixed": return "drives with mixed content"; default: return "this kind of drive"; } }
        static string EventOf(string kind) { switch (kind) { case "Music": return "PlayCDAudioOnArrival"; case "DVD": return "PlayDVDMovieOnArrival"; case "Pictures": return "ShowPicturesOnArrival"; case "Songs": return "PlayMusicFilesOnArrival"; case "Videos": return "PlayVideoFilesOnArrival"; case "Mixed": return "MixedContentOnArrival"; default: return null; } }
        static string Text(RegistryKey k, string v) { string s = Convert.ToString(k.GetValue(v, "")); if (!s.StartsWith("@")) return s; StringBuilder b = new StringBuilder(512); return SHLoadIndirectString(s, b, 512, IntPtr.Zero) == 0 ? b.ToString() : ""; }

        public static List<Choice> Choices(string root, string kind)
        {
            List<Choice> l = new List<Choice>(); string ev = EventOf(kind);
            if (ev != null) using (RegistryKey e = Registry.LocalMachine.OpenSubKey(Handlers + @"\EventHandlers\" + ev)) if (e != null) foreach (string n in e.GetValueNames())
            {
                if (n.Length == 0 || n == "MSOpenFolder" || n == "MSTakeNoAction" || n.StartsWith("MSPrompt")) continue;
                using (RegistryKey h = Registry.LocalMachine.OpenSubKey(Handlers + @"\Handlers\" + n))
                {
                    if (h == null) continue; string prog = Convert.ToString(h.GetValue("InvokeProgID", "")), verb = Convert.ToString(h.GetValue("InvokeVerb", "")), what = Text(h, "Action"); if (prog.Length == 0 || verb.Length == 0 || what.Length == 0) continue;
                    using (RegistryKey c = Registry.ClassesRoot.OpenSubKey(prog + @"\shell\" + verb)) if (c == null) continue;
                    Choice o = new Choice(); o.Id = n; o.Text = what; o.By = Text(h, "Provider"); o.Icon = kind == "Pictures" ? "pictures" : kind == "Videos" || kind == "DVD" ? "videos" : "music"; o.Go = delegate { Invoke(prog, verb, root); }; l.Add(o);
                }
            }
            if (new DriveInfo(root).DriveType == DriveType.CDRom) { string p = Program(root); if (p != null) { Choice o = new Choice(); o.Id = ""; o.Text = "Run " + p; o.By = "The program on this disc. Only run it if you trust the disc"; o.Icon = "programs"; o.Go = delegate { Start(p, root); }; l.Add(o); } }
            Choice f = new Choice(); f.Id = "open"; f.Text = "Open folder to view files"; f.By = "XPerienceME"; f.Icon = "folder"; f.Go = delegate { Shell.Explore(root); }; l.Add(f); Choice z = new Choice(); z.Id = "nothing"; z.Text = "Take no action"; z.By = ""; z.Icon = null; z.Go = delegate { }; l.Add(z); return l;
        }
        static void Invoke(string prog, string verb, string root)
        {
            Native.SHELLEXECUTEINFO i = new Native.SHELLEXECUTEINFO(); i.cbSize = Marshal.SizeOf(typeof(Native.SHELLEXECUTEINFO)); i.fMask = 1; i.lpClass = prog; i.lpVerb = verb; i.lpFile = root; i.nShow = 1; if (!Native.ShellExecuteEx(ref i)) Log.Write("AutoPlay failed (" + Marshal.GetLastWin32Error() + "): " + prog + " " + verb);
        }
        /// <summary>The command a disc asks for in autorun.inf. It is only ever shown as a choice.</summary>
        static string Program(string root)
        {
            string s = Util.ReadShared(Path.Combine(root, "autorun.inf")); if (s == null) return null; bool inside = false; foreach (string raw in s.Split('\n')) { string q = raw.Trim(); if (q.StartsWith("[")) inside = Util.Same(q, "[autorun]"); int e = q.IndexOf('='); if (inside && e > 0 && Util.Same(q.Substring(0, e).Trim(), "open") && q.Length > e + 1) return q.Substring(e + 1).Trim(); } return null;
        }
        static void Start(string cmd, string root) { string file = cmd, args = ""; if (cmd.StartsWith("\"") && cmd.IndexOf('"', 1) > 0) { int q = cmd.IndexOf('"', 1); file = cmd.Substring(1, q - 1); args = cmd.Substring(q + 1).Trim(); } else { int sp = cmd.IndexOf(' '); if (sp > 0) { file = cmd.Substring(0, sp); args = cmd.Substring(sp + 1).Trim(); } } string full = Path.Combine(root, file.TrimStart('\\')); Shell.Start(null, File.Exists(full) ? full : file, args, root, null); }

        // ---- remembered answers, one "kind=id" each ----
        public static string Remembered(string kind) { foreach (string s in Settings.List(Settings.AutoPlay)) if (s.StartsWith(kind + "=")) return s.Substring(kind.Length + 1); return null; }
        public static void Remember(string kind, string id) { Settings.Load(); List<string> l = Settings.List(Settings.AutoPlay); l.RemoveAll(delegate(string s) { return s.StartsWith(kind + "="); }); if (id != null) l.Add(kind + "=" + id); Settings.AutoPlay = Settings.Join(l); Settings.Save(); }

        /// <summary>A drive has arrived: do what the user chose for its kind, or offer the choices.</summary>
        public static void Arrived(Form ui, string root)
        {
            string kind = "Files", label = ""; Net.Work(ui, delegate { try { label = new DriveInfo(root).VolumeLabel; kind = KindOf(root); } catch (UnauthorizedAccessException) { } }, delegate(string err)
            {
                string id = err == null ? Remembered(kind) : null; if (id != null) { Choice c = Choices(root, kind).Find(delegate(Choice k) { return k.Id == id; }); if (c != null) { c.Go(); return; } }
                Toast.Show(label.Length > 0 ? label + " (" + root + ")" : "New drive (" + root + ")", kind == "Files" ? "Click to choose what to do with it." : "Click to choose what happens with " + Words(kind) + ".", Ico.ForDrive(root), null, delegate { Shell.Tool("/autoplay " + Util.Quote(root)); }, null);
            });
        }
    }

    internal class AutoPlayDialog : ChromeForm
    {
        class Row : Paintable
        {
            readonly AutoPlay.Choice c; public Row(AutoPlay.Choice o, MethodInvoker go) { c = o; Height = 50; SetStyle(ControlStyles.Selectable, true); TabStop = true; Click += delegate { go(); }; }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; Theme.Fill(g, hot || Focused ? Theme.Hover : Theme.Card, ClientRectangle, Theme.Radius(8)); Theme.Stroke(g, Ring ? Theme.Accent : Theme.CardLine, ClientRectangle, Theme.Radius(8)); if (c.Icon != null) g.DrawImage(Ico.Get(c.Icon, 32), 12, 9, 32, 32); else Ico.DrawGlyph(g, "close", new Rectangle(12, 9, 32, 32), 18, Theme.Sub); bool two = c.By.Length > 0; Theme.Draw(g, c.Text, Theme.Font, new Rectangle(56, two ? 6 : 0, Width - 66, two ? 20 : Height), Theme.Text, Theme.Left); if (two) Theme.Draw(g, c.By, Theme.Small, new Rectangle(56, 26, Width - 66, 18), Theme.Sub, Theme.Left); }
        }
        public AutoPlayDialog(string root) : this(root, null) { }
        public AutoPlayDialog(string root, string kind)
        {
            string label = ""; try { label = new DriveInfo(root).VolumeLabel; if (kind == null) kind = AutoPlay.KindOf(root); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (kind == null) kind = "Files";
            Text = "AutoPlay"; SetIcon(Ico.ForDrive(root)); Resizable = ShowMin = false; List<AutoPlay.Choice> l = AutoPlay.Choices(root, kind); int y = TitleH + 40; TextLabel t = new TextLabel((label.Length > 0 ? label + " (" + root + ")" : root) + "  What do you want to do?"); t.SetBounds(22, TitleH + 8, 380, 24); Controls.Add(t); Toggle keep = new Toggle(false);
            foreach (AutoPlay.Choice o in l) { AutoPlay.Choice c = o; Row r = new Row(c, delegate { if (keep.Checked && c.Id.Length > 0) AutoPlay.Remember(kind, c.Id); Hide(); c.Go(); Close(); }); r.SetBounds(22, y, 380, 50); y += 56; Controls.Add(r); }
            TextLabel k = new TextLabel("Always do this for " + AutoPlay.Words(kind)); k.SetBounds(76, y + 9, 326, 20); keep.Location = new Point(22, y + 8); Controls.Add(keep); Controls.Add(k); FlatButton x = new FlatButton("Cancel", null, delegate { Close(); }); x.Visible = false; Controls.Add(x); CancelButton = x; ClientSize = new Size(424, y + 46); Shown += delegate { Native.ForceForeground(Handle); };
        }
    }

    /// <summary>Writing CDs with Windows' own service: files wait in its staging folder until its wizard writes them.</summary>
    internal static class Burner
    {
        [ComImport, Guid("3d73a659-e5d0-4d42-afc0-5121ba425c8d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICDBurn { [PreserveSig] int GetRecorderDriveLetter([MarshalAs(UnmanagedType.LPWStr)] StringBuilder d, uint n); [PreserveSig] int Burn(IntPtr h); [PreserveSig] int HasRecordableDrive(out int yes); }
        static object Make() { try { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("fbeb8a05-beee-4442-804e-409d6c4515e9"))); } catch (COMException) { return null; } }
        static string drive; static readonly object gate = new object();
        /// <summary>The recorder's root, such as "D:\", or "" when there is none. The first call can take a moment.</summary>
        public static string Drive
        {
            get
            {
                lock (gate)
                {
                    if (drive != null) return drive; drive = ""; bool cd = false; foreach (DriveInfo d in DriveInfo.GetDrives()) cd |= d.DriveType == DriveType.CDRom; if (!cd) return drive; object o = Make(); if (o == null) return drive;
                    try { ICDBurn b = o as ICDBurn; int yes; StringBuilder s = new StringBuilder(4); if (b != null && b.HasRecordableDrive(out yes) == 0 && yes != 0 && b.GetRecorderDriveLetter(s, 4) == 0 && s.Length > 0) drive = s.ToString().Substring(0, 1).ToUpperInvariant() + ":\\"; } finally { Marshal.ReleaseComObject(o); } return drive;
                }
            }
        }
        public static string Stage { get { return Util.Folder(0x803B); } } // created when missing
        public static bool Waiting { get { string s = Stage; try { return s.Length > 0 && Directory.Exists(s) && new List<string>(Directory.GetFileSystemEntries(s)).Exists(delegate(string f) { return !Util.Same(Path.GetFileName(f), "desktop.ini"); }); } catch (IOException) { return false; } } }
        /// <summary>"/burn": Windows' CD Writing Wizard.</summary>
        public static int Burn()
        {
            object o = Drive.Length == 0 ? null : Make(); if (o == null) { Msg.Show(null, "CD writing", "Windows found no drive that can write CDs.", "drive-cd"); return 1; }
            using (Form f = new Form()) { f.ShowInTaskbar = false; f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterScreen; f.Size = new Size(1, 1); f.Opacity = 0; f.Show(); Native.ForceForeground(f.Handle); try { int hr = ((ICDBurn)o).Burn(f.Handle); if (hr < 0) Log.Write("CD writing wizard: 0x" + hr.ToString("X8")); return hr < 0 ? 1 : 0; } finally { Marshal.ReleaseComObject(o); } }
        }
    }
}
