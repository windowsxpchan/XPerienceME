using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>"/shots folder": renders each window to PNG with sample data, for the README and for checking layouts without installing.</summary>
    internal static class Shots
    {
        static string dir;
        public static int Run(string to)
        {
            Glass.Offline = true; dir = to.Length > 0 ? Path.GetFullPath(to) : Path.Combine(Settings.Dir, "shots"); Directory.CreateDirectory(dir);
            // Sample folder, so no picture shows anybody's real files.
            string demo = Path.Combine(Path.GetTempPath(), "XPerienceME Demo"); Directory.CreateDirectory(demo); foreach (string d in new string[] { "Holiday photos", "Projects", "Music" }) Directory.CreateDirectory(Path.Combine(demo, d)); foreach (string f in new string[] { "Budget.xls", "Letter.doc", "Notes.txt", "Manual.pdf", "Song.mp3", "Clip.avi", "Site.htm", "Backup.zip", "Slides.ppt", "Photo.jpg", "script.vbs" }) { string p = Path.Combine(demo, f); if (!File.Exists(p)) File.WriteAllBytes(p, new byte[2345]); }
            foreach (string v in new string[] { "Icons", "Details" }) { Settings.ExplorerView = v; Shot(new ExplorerWindow(demo, null), "explorer-" + v.ToLowerInvariant()); } Settings.ExplorerView = "Icons"; Shot(new RunDialog("notepad"), "run"); Shot(new PowerDialog(false), "power"); Shot(new SetupForm(), "setup");
            foreach (string s in new string[] { "home", "personalise", "taskbar", "start", "desktop", "explorer", "screens", "shell", "display", "mouse", "datetime" }) Shot(new ControlPanel(s), "control-" + s);
            foreach (string t in new string[] { "Daylight", "Midnight" }) { Theme.ApplyPreset(Array.Find(Theme.Presets, delegate(Theme.Preset p) { return p.Name == t; })); Theme.Apply(); foreach (string e in new string[] { "Bottom", "Left" }) { Settings.TaskbarEdge = e; Bar("taskbar-" + t.ToLowerInvariant() + "-" + e.ToLowerInvariant()); } } Settings.TaskbarEdge = "Bottom"; Shot(new ControlPanel("personalise"), "control-dark"); Sheet(); return 0;
        }
        /// <summary>"/shot control:system out.png" or "/shot C:\folder out.png": one live window, for debugging.</summary>
        public static int One(string what, string file)
        {
            Form f = what.StartsWith("control:") ? (Form)new ControlPanel(what.Substring(8)) : new ExplorerWindow(what, null); dir = Path.GetDirectoryName(Path.GetFullPath(file)); Shot(f, Path.GetFileNameWithoutExtension(file)); return 0;
        }
        static void Bar(string name)
        {
            using (Taskbar b = new Taskbar(false))
            {
                foreach (string s in new string[] { "My Documents|explorer|documents", "Untitled - Notepad|notepad|text", "Internet Explorer|iexplore|internet" }) { string[] f = s.Split('|'); TaskWin t = new TaskWin(); t.H = new IntPtr(1 + b.Tasks.Count); t.Title = f[0]; t.App = f[1]; t.Px = Settings.TaskbarIconSize; t.Picture = Ico.Get(f[2], t.Px); b.Tasks.Add(t); } b.Location = new Point(-5000, -5000); b.Opacity = 1; b.Show(); b.LayoutBar(); Pump(300); Save(b, name); Settings.Animations = false; b.Start.Popup(new Point(-5000, -5000)); Pump(1500); Save(b.Start, name.Replace("taskbar", "start")); b.Start.Hide();
            }
        }
        static void Shot(Form f, string name) { using (f) { f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-5000, -5000); f.Show(); Pump(900); Save(f, name); } }
        static void Pump(int ms) { int t = Environment.TickCount; while (Environment.TickCount - t < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } }
        static void Save(Form f, string name) { using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.Combine(dir, name + ".png")); } }
        public static int Icons(string file) { dir = Path.GetDirectoryName(Path.GetFullPath(file)); Sheet(); return 0; }
        static void Sheet() { List<string> n = new List<string>(Ico.Names()); int per = 14; using (Bitmap b = new Bitmap(per * 76, (n.Count + per - 1) / per * 76)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); for (int i = 0; i < n.Count; i++) { int x = i % per * 76, y = i / per * 76; g.DrawImage(Ico.Get(n[i], 48), x + 4, y + 14, 48, 48); g.DrawImage(Ico.Get(n[i], 16), x + 56, y + 46, 16, 16); } } b.Save(Path.Combine(dir, "icons.png")); } }
    }
}
