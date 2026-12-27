using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>Well known folders and the named places used by the Start menu, desktop and explorer.</summary>
    internal static class Places
    {
        public static readonly string DesktopDir = Util.Folder(0x10), CommonDesktop = Util.Folder(0x19), Documents = Util.Folder(5),
            Pictures = Util.Folder(0x27), CommonPictures = Util.Folder(0x36), Music = Util.Folder(0xD), CommonMusic = Util.Folder(0x35), Videos = Util.Folder(0xE),
            Fonts = Util.Folder(0x14), Recent = Util.Folder(8), SendTo = Util.Folder(9), StartMenu = Util.Folder(0xB), CommonStartMenu = Util.Folder(0x16),
            Programs = Util.Folder(2), CommonPrograms = Util.Folder(0x17), Startup = Util.Folder(7), CommonStartup = Util.Folder(0x18),
            SharedDocuments = Util.Folder(0x2E), Favorites = Util.Folder(6), AppData = Util.Folder(0x1A), CommonAppData = Util.Folder(0x23);
        public static string QuickLaunch { get { return Path.Combine(AppData, @"Microsoft\Internet Explorer\Quick Launch"); } }

        public const string Computer = "::computer";
        public const string RecycleBin = "::{645FF040-5081-101B-9F08-00AA002F954E}";
        public const string Network = "::{208D2C60-3AEA-1069-A2D7-08002B30309D}";
        public const string ControlRoot = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}\\::{21EC2020-3AEA-1069-A2DD-08002B30309D}";
        public const string Printers = ControlRoot + "\\::{2227A280-3AEA-1069-A2DE-08002B30309D}";
        public const string Connections = ControlRoot + "\\::{7007ACC7-3202-11D1-AAD2-00805FC1270E}";
        public const string Tasks = ControlRoot + "\\::{D6277990-4C6A-11CF-8D87-00AA0060F5BF}";

        public class Place { public string Id, Text, Icon, Target; public Place(string i, string t, string ic, string tg) { Id = i; Text = t; Icon = ic; Target = tg; } }
        public static readonly Place[] All = {
            new Place("Documents", "My Documents", "documents", Documents),
            new Place("Recent", "My Recent Documents", "recent", "menu:recent"),
            new Place("Pictures", "My Pictures", "pictures", Pictures),
            new Place("Music", "My Music", "music", Music),
            new Place("Videos", "My Videos", "videos", Videos),
            new Place("Favorites", "Favorites", "folder", "menu:favorites"),
            new Place("Computer", "My Computer", "computer", Computer),
            new Place("Network", "My Network Places", "network", Network),
            new Place("Recycle", "Recycle Bin", "recycle", RecycleBin),
            new Place("Internet", "Internet Explorer", "internet", "iexplore.exe"),
            new Place("Control", "Control Panel", "control", "tool:/control"),
            new Place("Defaults", "Set Program Access and Defaults", "defaults", "cmd:control.exe appwiz.cpl,,3"),
            new Place("Connect", "Connect To", "connect", Connections),
            new Place("Printers", "Printers and Faxes", "printers", Printers),
            new Place("AdminTools", "Administrative Tools", "admin", Util.Folder(0x2F)),
            new Place("Tasks", "Scheduled Tasks", "tasks", Tasks),
            new Place("Help", "Help and Support", "help", "cmd:helpctr.exe"),
            new Place("Search", "Search", "search", "tool:/search"),
            new Place("Run", "Run...", "run", "tool:/run"),
        };
        public static Place Find(string id) { foreach (Place p in All) if (Util.Same(p.Id, id)) return p; return null; }
        public static void Open(Place p, IWin32Window owner)
        {
            if (p.Target.StartsWith("tool:")) Shell.Tool(p.Target.Substring(5));
            else if (p.Target.StartsWith("cmd:"))
            {
                string c = p.Target.Substring(4); int sp = c.IndexOf(' ');
                Shell.Start(owner, sp < 0 ? c : c.Substring(0, sp), sp < 0 ? "" : c.Substring(sp + 1), null, null);
            }
            else if (p.Id == "Internet") Shell.Start(owner, p.Target, "", null, null);
            else Shell.Explore(p.Target);
        }
    }

    internal static class Shell
    {
        public static string Exe { get { return Application.ExecutablePath; } }

        /// <summary>Starts another toolkit window (its own process, so one window can never take down the taskbar).</summary>
        public static void Tool(string args)
        {
            try
            {
                ProcessStartInfo i = new ProcessStartInfo(Exe, args); i.UseShellExecute = false;
                using (Process p = Process.Start(i)) if (p != null) Native.AllowSetForegroundWindow(p.Id);
            }
            catch (Win32Exception e) { Log.Error("Tool " + args, e); }
        }
        public static void Explore(string path) { Tool("/explore " + Util.Quote(path)); }

        /// <summary>ShellExecuteEx with the shell's own error messages. Returns false when nothing was started.</summary>
        public static bool Start(IWin32Window owner, string file, string args, string dir, string verb) { string page = verb == null ? WinApps.PageFor(file, args) : null; if (page != null) { Tool("/control " + page); return true; } if (verb == null && IsExplorer(file)) { Explore(ExplorerFolder(args ?? "")); return true; } return Start(owner, file, args, dir, verb, false); }
        /// <summary>Opens Windows' own control panel, not the page that stands in for it.</summary>
        public static void StartOriginal(IWin32Window owner, string cpl) { Start(owner, "rundll32.exe", "shell32.dll,Control_RunDLL " + cpl, null, null, false); }
        public static bool Start(IWin32Window owner, string file, string args, string dir, string verb, bool quiet)
        {
            Native.SHELLEXECUTEINFO i = new Native.SHELLEXECUTEINFO(); i.cbSize = Marshal.SizeOf(typeof(Native.SHELLEXECUTEINFO));
            i.fMask = (verb == "properties" ? 0xCu : 0u) | (quiet ? 0x400u : 0u); i.lpVerb = verb; i.lpFile = file; i.lpParameters = args; i.lpDirectory = dir; i.nShow = 1;
            if (owner != null) i.hwnd = owner.Handle;
            bool ok = Native.ShellExecuteEx(ref i);
            if (!ok) Log.Write("ShellExecuteEx failed (" + Marshal.GetLastWin32Error() + "): " + file + " " + args);
            return ok;
        }
        public static void OpenPidl(IWin32Window owner, IntPtr pidl)
        {
            Native.SHELLEXECUTEINFO i = new Native.SHELLEXECUTEINFO(); i.cbSize = Marshal.SizeOf(typeof(Native.SHELLEXECUTEINFO));
            i.fMask = 0xC; i.lpIDList = pidl; i.nShow = 1; if (owner != null) i.hwnd = owner.Handle;
            Native.ShellExecuteEx(ref i);
        }
        /// <summary>Opens folders in our explorer and everything else with its associated program.</summary>
        public static void Open(IWin32Window owner, string path)
        {
            if (path.StartsWith("::") || Directory.Exists(path)) { Explore(path); return; }
            if (Util.Same(Path.GetExtension(path), ".lnk"))
            {
                string t = LinkTarget(path);
                if (t.Length > 0 && Directory.Exists(t)) { Explore(t); return; } if (IsExplorer(t)) { Explore(ExplorerFolder(LinkArgs(path))); return; }
            }
            Start(owner, path, "", SafeDir(path), null);
        }
        /// <summary>Windows' explorer.exe shows nothing while another program is the shell, so anything that starts it opens our own window.</summary>
        static bool IsExplorer(string f) { f = (f ?? "").Trim().Trim('"'); return Util.Same(f, "explorer") || Util.Same(f, "explorer.exe") || Util.Same(f, Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "explorer.exe")); }
        /// <summary>The folder in explorer.exe's own switches, such as "/e,C:\Games" or "/select,C:\a.txt".</summary>
        static string ExplorerFolder(string args)
        {
            bool pick = false; foreach (string part in args.Split(',')) { string s = part.Trim().Trim('"'); while (s.StartsWith("/")) { int sp = s.IndexOf(' '); if (Util.Same(sp < 0 ? s : s.Substring(0, sp), "/select")) pick = true; s = sp < 0 ? "" : s.Substring(sp + 1).Trim().Trim('"'); } if (s.Length == 0) continue; s = FromUrl(Environment.ExpandEnvironmentVariables(s)); if (pick && !s.StartsWith("::")) s = SafeDir(s) ?? s; if (s.StartsWith("::") || Directory.Exists(s)) return s; } return Places.Documents;
        }
        public static string SafeDir(string path) { try { return Path.GetDirectoryName(path); } catch (ArgumentException) { return null; } }

        public static string LinkTarget(string lnk)
        {
            try
            {
                IShellLinkW l = (IShellLinkW)new ShellLinkObject();
                try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(lnk, 0); StringBuilder s = new StringBuilder(260); l.GetPath(s, 260, IntPtr.Zero, 0); return s.ToString(); }
                finally { Marshal.ReleaseComObject(l); }
            }
            catch (COMException) { return ""; }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
        public static string LinkArgs(string lnk)
        {
            try
            {
                IShellLinkW l = (IShellLinkW)new ShellLinkObject();
                try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(lnk, 0); StringBuilder s = new StringBuilder(1024); l.GetArguments(s, 1024); return s.ToString().Trim(); }
                finally { Marshal.ReleaseComObject(l); }
            }
            catch (COMException) { return ""; }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
        public static short LinkHotkey(string lnk)
        {
            try
            {
                IShellLinkW l = (IShellLinkW)new ShellLinkObject();
                try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(lnk, 0); short k; l.GetHotkey(out k); return k; }
                finally { Marshal.ReleaseComObject(l); }
            }
            catch (COMException) { return 0; }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }
        public static void CreateLink(string lnk, string target, string args, string desc)
        {
            IShellLinkW l = (IShellLinkW)new ShellLinkObject();
            try
            {
                l.SetPath(target); l.SetArguments(args); l.SetDescription(desc); string d = SafeDir(target); if (d != null) l.SetWorkingDirectory(d);
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(lnk, true);
            }
            finally { Marshal.ReleaseComObject(l); }
        }

        /// <summary>Splits "program args" the way the Run dialog does: quotes first, then the longest existing file.</summary>
        public static void SplitCommand(string s, out string file, out string args)
        {
            s = Environment.ExpandEnvironmentVariables(s.Trim()); args = "";
            if (s.StartsWith("\""))
            {
                int q = s.IndexOf('"', 1);
                if (q > 0) { file = s.Substring(1, q - 1); args = s.Substring(q + 1).Trim(); return; }
            }
            file = s;
            if (File.Exists(s) || Directory.Exists(s)) return;
            for (int i = s.IndexOf(' '); i > 0; i = s.IndexOf(' ', i + 1))
            {
                string f = s.Substring(0, i);
                if (File.Exists(f) || File.Exists(f + ".exe")) { file = f; args = s.Substring(i + 1).Trim(); return; }
            }
            int sp = s.IndexOf(' ');
            if (sp > 0) { file = s.Substring(0, sp); args = s.Substring(sp + 1).Trim(); }
        }
        /// <summary>Turns file:///C:/My%20Files into C:\My Files and leaves everything else alone.</summary>
        public static string FromUrl(string s) { Uri u; return s.Trim().StartsWith("file:", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(s.Trim(), UriKind.Absolute, out u) ? u.LocalPath : s; }
        public static bool RunCommand(IWin32Window owner, string cmd, string verb)
        {
            string low = cmd.Trim().ToLowerInvariant();
            if (low == "control" || low == "control.exe") { Tool("/control"); return true; }
            if (low == "taskmgr" || low == "taskmgr.exe") { Tool("/taskmgr"); return true; }
            if (low == "explorer" || low == "explorer.exe") { Explore(Places.Documents); return true; }
            string f, a; SplitCommand(cmd, out f, out a);
            string to = a.Trim().Trim('"'); if (verb == null && (Util.Same(f, "explorer") || Util.Same(f, "explorer.exe")) && to.Length > 0 && Directory.Exists(to)) f = to;
            if (Directory.Exists(f) && verb == null) { Explore(Path.GetFullPath(f)); return true; }
            if (f.StartsWith("::")) { Explore(f); return true; }
            return Start(owner, f, a, Places.Documents.Length > 0 ? Environment.GetFolderPath(Environment.SpecialFolder.Personal) : null, verb);
        }

        public static IntPtr Pidl(string path)
        {
            if (path == Places.Computer) path = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
            IntPtr p; uint a;
            int csidl = path == Places.ControlRoot ? 3 : path == Places.Printers ? 4 : path == Places.RecycleBin ? 0xA : path == Places.Network ? 0x12 : path == Places.Connections ? 0x31 : -1; // some Windows versions only resolve these by number
            if (csidl >= 0 && Native.SHGetSpecialFolderLocation(IntPtr.Zero, csidl, out p) == 0 && p != IntPtr.Zero) return p;
            return Native.SHParseDisplayName(path, IntPtr.Zero, out p, 0, out a) == 0 ? p : IntPtr.Zero;
        }
        public static string PidlName(IntPtr pidl, int flags)
        {
            Guid iid = typeof(IShellFolder).GUID; IntPtr ppv, last;
            if (Native.SHBindToParent(pidl, ref iid, out ppv, out last) != 0) return "";
            IShellFolder f = (IShellFolder)Marshal.GetObjectForIUnknown(ppv); Marshal.Release(ppv);
            try { return NameOf(f, last, flags); } finally { Marshal.ReleaseComObject(f); }
        }
        public static string NameOf(IShellFolder f, IntPtr child, int flags)
        {
            IntPtr sr = Marshal.AllocCoTaskMem(272);
            try
            {
                for (int i = 0; i < 272; i += 4) Marshal.WriteInt32(sr, i, 0);
                if (f.GetDisplayNameOf(child, flags, sr) != 0) return "";
                StringBuilder s = new StringBuilder(1024); return Native.StrRetToBuf(sr, child, s, 1024) == 0 ? s.ToString() : "";
            }
            finally { Marshal.FreeCoTaskMem(sr); }
        }

        public class NamespaceItem { public string Name, Parse; public Image Icon; public byte[] Id; }
        /// <summary>Children of a shell folder such as Control Panel, with absolute ID lists that can be opened later.</summary>
        public static List<NamespaceItem> Enumerate(string parse, int iconSize)
        {
            List<NamespaceItem> r = new List<NamespaceItem>(); IntPtr root = Pidl(parse); if (root == IntPtr.Zero) return r;
            IShellFolder desk = null, folder = null; IEnumIDList en = null;
            try
            {
                Native.SHGetDesktopFolder(out desk); Guid iid = typeof(IShellFolder).GUID; IntPtr ppv;
                if (desk.BindToObject(root, IntPtr.Zero, ref iid, out ppv) != 0) return r;
                folder = (IShellFolder)Marshal.GetObjectForIUnknown(ppv); Marshal.Release(ppv);
                if (folder.EnumObjects(IntPtr.Zero, 0x60, out en) != 0 || en == null) return r;
                IntPtr c; int got;
                while (en.Next(1, out c, out got) == 0 && got == 1)
                {
                    IntPtr abs = Native.ILCombine(root, c);
                    NamespaceItem n = new NamespaceItem(); n.Name = NameOf(folder, c, 0); n.Parse = NameOf(folder, c, 0x8000); n.Icon = Ico.ShellIcon(null, abs, iconSize);
                    int len = 0, cb; while ((cb = (ushort)Marshal.ReadInt16(abs, len)) != 0) len += cb;
                    n.Id = new byte[len + 2]; Marshal.Copy(abs, n.Id, 0, len + 2);
                    Native.ILFree(abs); Native.ILFree(c); if (n.Name.Length > 0) r.Add(n);
                }
            }
            finally
            {
                if (en != null) Marshal.ReleaseComObject(en); if (folder != null) Marshal.ReleaseComObject(folder); if (desk != null) Marshal.ReleaseComObject(desk);
                Native.ILFree(root);
            }
            r.Sort(delegate(NamespaceItem a, NamespaceItem b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return r;
        }
        public static void OpenId(IWin32Window owner, byte[] id)
        {
            IntPtr p = Marshal.AllocCoTaskMem(id.Length);
            try { Marshal.Copy(id, 0, p, id.Length); OpenPidl(owner, p); } finally { Marshal.FreeCoTaskMem(p); }
        }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, byte[] info);
        public static bool RecycleHasItems()
        {
            byte[] q = new byte[20]; q[0] = 20; // SHQUERYRBINFO is byte-packed on x86: size, bytes used, item count
            return SHQueryRecycleBin(null, q) == 0 && BitConverter.ToInt64(q, 12) > 0;
        }
    }

    internal static class FileOps
    {
        const uint MOVE = 1, COPY = 2, DELETE = 3, RENAME = 4;
        static bool Op(IWin32Window owner, uint f, IEnumerable<string> from, string to, ushort flags)
        {
            StringBuilder s = new StringBuilder(); foreach (string p in from) s.Append(p).Append('\0'); s.Append('\0');
            Native.SHFILEOPSTRUCT o = new Native.SHFILEOPSTRUCT(); o.hwnd = owner == null ? IntPtr.Zero : owner.Handle; o.wFunc = f; o.fFlags = flags;
            o.pFrom = Marshal.StringToHGlobalUni(s.ToString()); o.pTo = to == null ? IntPtr.Zero : Marshal.StringToHGlobalUni(to + "\0\0");
            try { return Native.SHFileOperation(ref o) == 0 && o.fAborted == 0; }
            finally { Marshal.FreeHGlobal(o.pFrom); if (o.pTo != IntPtr.Zero) Marshal.FreeHGlobal(o.pTo); }
        }
        public static void Transfer(IWin32Window owner, string[] files, string dest, bool move)
        {
            if (files.Length == 0) return;
            // Windows can't copy straight to a blank CD: files wait in a staging folder until the CD Writing Wizard runs.
            if (dest.Length >= 3 && new DriveInfo(dest).DriveType == DriveType.CDRom && Util.Same(Burner.Drive, dest.Substring(0, 3))) { string stage = Burner.Stage; Background(delegate { if (Op(null, COPY, files, stage, 0x40 | 0x200)) Shell.Explore(stage); }); return; }
            bool sameDir = true; foreach (string f in files) if (!Util.Same((Shell.SafeDir(f) ?? "").TrimEnd('\\'), dest.TrimEnd('\\'))) sameDir = false;
            if (move && sameDir) return;
            // File work runs on its own thread so the shell stays responsive during long copies.
            Background(delegate { Op(null, move ? MOVE : COPY, files, dest, (ushort)(0x40 | 0x200 | (sameDir ? 8 : 0))); });
        }
        public static void Background(MethodInvoker m)
        {
            Thread t = new Thread(delegate() { try { m(); } catch (Exception e) { Log.Error("Background", e); } });
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        public static void Delete(IWin32Window owner, List<string> files, bool permanent)
        {
            if (files.Count == 0) return;
            string what = files.Count == 1 ? "\"" + Path.GetFileName(files[0]) + "\"" : files.Count + " items";
            if (permanent) { if (!Msg.Confirm(owner, "Delete permanently", "Permanently delete " + what + "? This can't be undone.", "Delete", true)) return; }
            else if (Settings.ConfirmDelete && !Msg.Confirm(owner, "Move to Recycle Bin", "Move " + what + " to the Recycle Bin?", "Move to bin", false)) return;
            // FOF_NOCONFIRMATION, plus FOF_WANTNUKEWARNING so Windows still warns when the bin can't hold an item.
            Background(delegate { Op(null, DELETE, files, null, (ushort)(0x10 | (permanent ? 0 : 0x40 | 0x4000))); });
        }
        /// <summary>Moves files to the Recycle Bin without asking first.</summary>
        public static void Recycle(List<string> files) { if (files.Count > 0) Background(delegate { Op(null, DELETE, files, null, 0x10 | 0x40 | 0x4000); }); }
        public static bool Rename(IWin32Window owner, string path, string newName)
        {
            string dir = Shell.SafeDir(path); newName = newName.Trim();
            if (dir == null || newName.Length == 0 || newName == Path.GetFileName(path)) return false;
            if (newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Msg.Show(owner, "Rename", "A file name can't contain any of these characters:  \\ / : * ? \" < > |", "warning"); return false; }
            return Op(owner, RENAME, new string[] { path }, Path.Combine(dir, newName), 0x40);
        }
        public static string Unique(string dir, string name, string ext)
        {
            string p = Path.Combine(dir, name + ext);
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, name + " (" + i + ")" + ext);
            return p;
        }
        public static string NewFolder(IWin32Window owner, string dir)
        {
            string p = Unique(dir, "New Folder", "");
            try { Directory.CreateDirectory(p); return p; }
            catch (IOException e) { Msg.Show(owner, "New folder", e.Message, "error"); }
            catch (UnauthorizedAccessException e) { Msg.Show(owner, "New folder", e.Message, "error"); }
            return null;
        }
        public static void SetClipboard(List<string> files, bool cut)
        {
            if (files.Count == 0) return;
            StringCollection c = new StringCollection(); c.AddRange(files.ToArray());
            DataObject d = new DataObject(); d.SetFileDropList(c);
            d.SetData("Preferred DropEffect", new MemoryStream(new byte[] { (byte)(cut ? 2 : 5), 0, 0, 0 }));
            try { Clipboard.SetDataObject(d, true); } catch (ExternalException e) { Log.Error("Clipboard", e); }
        }
        public static bool CanPaste() { try { return Clipboard.ContainsFileDropList(); } catch (ExternalException) { return false; } }
        public static void Paste(IWin32Window owner, string dir)
        {
            try
            {
                IDataObject d = Clipboard.GetDataObject(); if (d == null) return;
                string[] f = d.GetData(DataFormats.FileDrop) as string[]; if (f == null) return;
                MemoryStream m = d.GetData("Preferred DropEffect") as MemoryStream; bool cut = m != null && (m.ReadByte() & 2) != 0;
                Transfer(owner, f, dir, cut); if (cut) Clipboard.Clear();
            }
            catch (ExternalException e) { Log.Error("Paste", e); }
        }
        public static DragDropEffects Effect(DragEventArgs e, string dest)
        {
            if (dest == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return DragDropEffects.None;
            DragDropEffects want;
            if ((e.KeyState & 12) == 12 || (e.KeyState & 32) != 0) want = DragDropEffects.Link;
            else if ((e.KeyState & 8) != 0) want = DragDropEffects.Copy;
            else if ((e.KeyState & 4) != 0) want = DragDropEffects.Move;
            else
            {
                string[] f = e.Data.GetData(DataFormats.FileDrop) as string[];
                want = f != null && f.Length > 0 && Util.Same(Path.GetPathRoot(f[0]), Path.GetPathRoot(dest)) ? DragDropEffects.Move : DragDropEffects.Copy;
            }
            return (e.AllowedEffect & want) != 0 ? want : e.AllowedEffect & DragDropEffects.Copy;
        }
        public static void Drop(IWin32Window owner, DragEventArgs e, string dest)
        {
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null || dest == null) return;
            DragDropEffects k = Effect(e, dest);
            if (k == DragDropEffects.Link) foreach (string s in f) MakeShortcut(owner, s, dest);
            else if (k != DragDropEffects.None) Transfer(owner, f, dest, k == DragDropEffects.Move);
        }
        public static void MakeShortcut(IWin32Window owner, string target, string dir)
        {
            string n = Path.GetFileNameWithoutExtension(target); if (n.Length == 0) n = "Drive " + target.Substring(0, 1);
            try { Shell.CreateLink(Unique(dir, "Shortcut to " + n, ".lnk"), target, "", ""); }
            catch (COMException ex) { Msg.Show(owner, "Create shortcut", ex.Message, "error"); }
            catch (UnauthorizedAccessException ex) { Msg.Show(owner, "Create shortcut", ex.Message, "error"); }
        }
    }

    /// <summary>The full Windows context menu, including every installed shell extension.</summary>
    internal class NativeMenu : NativeWindow
    {
        IContextMenu2 cm2; IContextMenu3 cm3;
        /// <summary>Shows the menu for items in one folder. Returns the chosen verb when the caller must handle it ("rename"), otherwise null.</summary>
        public static string Show(Control owner, IList<string> paths, Point screen)
        {
            List<IntPtr> pidls = new List<IntPtr>(); IShellFolder parent = null;
            try
            {
                IntPtr[] kids = new IntPtr[paths.Count];
                for (int i = 0; i < paths.Count; i++)
                {
                    IntPtr p = Shell.Pidl(paths[i]); if (p == IntPtr.Zero) return null; pidls.Add(p);
                    Guid iid = typeof(IShellFolder).GUID; IntPtr ppv, last;
                    if (Native.SHBindToParent(p, ref iid, out ppv, out last) != 0) return null;
                    kids[i] = last; if (parent == null) parent = (IShellFolder)Marshal.GetObjectForIUnknown(ppv); Marshal.Release(ppv);
                }
                Guid cmid = typeof(IContextMenu).GUID; IntPtr pcm;
                if (parent.GetUIObjectOf(owner.Handle, kids.Length, kids, ref cmid, IntPtr.Zero, out pcm) != 0) return null;
                object o = Marshal.GetObjectForIUnknown(pcm); Marshal.Release(pcm);
                return new NativeMenu().Track(owner, (IContextMenu)o, o, screen, 0x10, 0);
            }
            finally { foreach (IntPtr p in pidls) Native.ILFree(p); if (parent != null) Marshal.ReleaseComObject(parent); }
        }
        /// <summary>Folder background menu (New, Paste, Properties and extensions).</summary>
        public static void ShowBackground(Control owner, string dir, Point screen)
        {
            IntPtr pidl = Shell.Pidl(dir); if (pidl == IntPtr.Zero) return;
            IShellFolder desk, f = null; Native.SHGetDesktopFolder(out desk);
            try
            {
                Guid iid = typeof(IShellFolder).GUID; IntPtr ppv; if (desk.BindToObject(pidl, IntPtr.Zero, ref iid, out ppv) != 0) return;
                f = (IShellFolder)Marshal.GetObjectForIUnknown(ppv); Marshal.Release(ppv);
                Guid cmid = typeof(IContextMenu).GUID; IntPtr pcm; if (f.CreateViewObject(owner.Handle, ref cmid, out pcm) != 0) return;
                object o = Marshal.GetObjectForIUnknown(pcm); Marshal.Release(pcm);
                new NativeMenu().Track(owner, (IContextMenu)o, o, screen, 0, 0);
            }
            finally { Native.ILFree(pidl); if (f != null) Marshal.ReleaseComObject(f); Marshal.ReleaseComObject(desk); }
        }
        string Track(Control owner, IContextMenu cm, object raw, Point at, uint flags, int unused)
        {
            IntPtr menu = Native.CreatePopupMenu(); IntPtr buf = IntPtr.Zero;
            try
            {
                if (Util.ShiftDown) flags |= 0x100;
                cm.QueryContextMenu(menu, 0, 1, 0x7FFF, flags);
                cm2 = raw as IContextMenu2; cm3 = raw as IContextMenu3;
                CreateParams cp = new CreateParams(); cp.Style = unchecked((int)0x80000000); cp.ExStyle = Native.WS_EX_TOOLWINDOW; CreateHandle(cp);
                Native.ForceForeground(Handle);
                int id = Native.TrackPopupMenuEx(menu, 0x102, at.X, at.Y, Handle, IntPtr.Zero);
                if (id <= 0) return null;
                buf = Marshal.AllocCoTaskMem(520); Marshal.WriteInt32(buf, 0);
                string verb = cm.GetCommandString(new IntPtr(id - 1), 4, IntPtr.Zero, buf, 260) == 0 ? Marshal.PtrToStringUni(buf) : "";
                if (verb == "rename") return verb;
                CMINVOKECOMMANDINFO ci = new CMINVOKECOMMANDINFO(); ci.cbSize = Marshal.SizeOf(typeof(CMINVOKECOMMANDINFO));
                ci.hwnd = owner.IsDisposed ? IntPtr.Zero : owner.Handle; ci.lpVerb = new IntPtr(id - 1); ci.nShow = 1;
                cm.InvokeCommand(ref ci);
                return null;
            }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeCoTaskMem(buf);
                Native.DestroyMenu(menu); if (Handle != IntPtr.Zero) DestroyHandle(); Marshal.ReleaseComObject(raw);
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MENUCHAR && cm3 != null) { IntPtr r; if (cm3.HandleMenuMsg2(m.Msg, m.WParam, m.LParam, out r) == 0) { m.Result = r; return; } }
            if ((m.Msg == Native.WM_INITMENUPOPUP || m.Msg == Native.WM_DRAWITEM || m.Msg == Native.WM_MEASUREITEM) && cm2 != null)
                if (cm2.HandleMenuMsg(m.Msg, m.WParam, m.LParam) == 0) { m.Result = m.Msg == Native.WM_INITMENUPOPUP ? IntPtr.Zero : new IntPtr(1); return; }
            base.WndProc(ref m);
        }
    }

    internal static class Power
    {
        public static void Exit(uint flags)
        {
            if (flags != 0) Native.EnablePrivilege("SeShutdownPrivilege");
            if (!Native.ExitWindowsEx(flags, 0x80000000)) Log.Write("ExitWindowsEx failed " + Marshal.GetLastWin32Error());
        }
        public static void LogOff() { Exit(0); }
        public static void Restart() { Exit(2); }
        public static void TurnOff() { Exit(1 | 8); }
        public static void Suspend(bool hibernate)
        {
            Native.EnablePrivilege("SeShutdownPrivilege");
            Application.SetSuspendState(hibernate ? PowerState.Hibernate : PowerState.Suspend, false, false);
        }
        public static void SwitchUser() { if (!Native.WTSDisconnectSession(IntPtr.Zero, -1, false)) Native.LockWorkStation(); }
    }
}
