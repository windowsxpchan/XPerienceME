using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>
    /// The one Windows file XPerienceME can change, and only when asked: uxtheme.dll, which refuses visual styles that
    /// Microsoft hasn't signed. Five bytes make that check say yes, and the space
    /// that frees holds a few more that give labels in tabbed dialogs the system's text colour, which XP leaves at black. The original is copied and verified first, Windows
    /// swaps the files itself while it restarts, and Restore puts the original back the same way.
    /// </summary>
    internal static class SysFiles
    {
        const string Session = @"SYSTEM\CurrentControlSet\Control\Session Manager", Pending = "PendingFileRenameOperations";
        static string Sys { get { return Environment.SystemDirectory; } }
        static string File1 { get { return Path.Combine(Sys, "uxtheme.dll"); } }
        static string[] Targets { get { return new string[] { Path.Combine(Sys, @"dllcache\uxtheme.dll"), File1 }; } } // the copy Windows repairs from goes first
        public static string BackupDir { get { return Path.Combine(Setup.Dir, "Backup"); } }
        public static string Backup { get { return Path.Combine(BackupDir, "uxtheme.dll"); } }
        // Start of the signature check; -1 stands for an address that differs between versions.
        static readonly int[] check = { 0x8B, 0xFF, 0x55, 0x8B, 0xEC, 0x81, 0xEC, 0x88, 0, 0, 0, 0xA1, -1, -1, -1, -1, 0x89, 0x45, 0xFC, 0x8B, 0x45, 0x08, 0x56, 0x57, 0x8B, 0xF9, 0x89, 0x85, 0x78, 0xFF, 0xFF, 0xFF, 0xE8 };
        static readonly byte[] yes = { 0x33, 0xC0, 0xC2, 0x08, 0x00 }; // xor eax,eax / ret 8
        // call here / pop ecx / push ecx / push 8 / call [ecx+GetSysColor] / pop ecx / push eax / push [esi+8] / call [ecx+SetTextColor] / jmp back
        static readonly byte[] ink = { 0xE8, 0, 0, 0, 0, 0x59, 0x51, 0x6A, 0x08, 0xFF, 0x91, 0, 0, 0, 0, 0x59, 0x50, 0xFF, 0x76, 0x08, 0xFF, 0x91, 0, 0, 0, 0, 0xE9, 0, 0, 0, 0 };
        const int InkAt = 16; // inside the check, past its one absolute address
        // The end of the code that prepares such a label: SetBkColor(dc, GetSysColor(COLOR_BTNFACE)), then the jump that ink takes over.
        static readonly int[] label = { 0x6A, 0x00, 0xF7, 0xD8, 0x50, 0x8B, 0x45, 0xF0, 0xF7, 0xD8, 0x50, 0x57, 0xFF, 0x15, -1, -1, -1, -1, 0x6A, 0x0F, 0xFF, 0x15, -1, -1, -1, -1, 0x50, 0x57, 0xFF, 0x15, -1, -1, -1, -1, 0x8B, 0x7D, 0x0C, 0x89, 0x5E, 0x20, 0xE9 };
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string a, string b, int f);

        static int Find(byte[] f, bool changed)
        {
            int[] p = (int[])check.Clone(); if (changed) { for (int i = 0; i < yes.Length; i++) p[i] = yes[i]; for (int i = InkAt; i < p.Length; i++) p[i] = i < InkAt + 11 ? ink[i - InkAt] : -1; } return Find(f, p);
        }
        /// <summary>Where a pattern stands, or -1 unless it is there exactly once.</summary>
        static int Find(byte[] f, int[] p)
        {
            int hit = -1; for (int i = 0; i + p.Length <= f.Length; i++)
            {
                int k = 0; while (k < p.Length && (p[k] < 0 || f[i + k] == p[k])) k++; if (k < p.Length) continue; if (hit >= 0) return -1; hit = i;
            }
            return hit;
        }
        static int Int(byte[] f, int at) { return BitConverter.ToInt32(f, at); }
        static int Section(byte[] f, int at, bool fromFile)
        {
            int pe = Int(f, 0x3C), n = BitConverter.ToUInt16(f, pe + 6), t = pe + 24 + BitConverter.ToUInt16(f, pe + 20); for (int i = 0; i < n; i++, t += 40) { int va = Int(f, t + 12), size = Int(f, t + 16), raw = Int(f, t + 20), from = fromFile ? raw : va; if (at >= from && at < from + size) return at - from + (fromFile ? va : raw); } throw new IOException("uxtheme.dll has an unexpected layout, so it was left alone.");
        }
        /// <summary>The address, relative to the start of the DLL, where it keeps its pointer to an imported function.</summary>
        static int Import(byte[] f, string name)
        {
            int pe = Int(f, 0x3C); for (int d = Section(f, Int(f, pe + 24 + 104), false); Int(f, d + 12) != 0; d += 20) for (int k = 0, look = Section(f, Int(f, d), false); Int(f, look + k) != 0; k += 4)
            {
                int n = Int(f, look + k); if (n < 0) continue; n = Section(f, n, false) + 2; int c = 0; while (c < name.Length && f[n + c] == name[c]) c++; if (c == name.Length && f[n + c] == 0) return Int(f, d + 16) + k;
            }
            throw new IOException("uxtheme.dll has an unexpected layout, so it was left alone.");
        }
        static void Change(byte[] f, int at)
        {
            int l = Find(f, label); if (l < 0) throw new IOException(Unknown); l += label.Length; int cave = at + InkAt, here = Section(f, cave, true) + 5, back = l + 4 + Int(f, l); byte[] c = (byte[])ink.Clone();
            BitConverter.GetBytes(Import(f, "GetSysColor") - here).CopyTo(c, 11); BitConverter.GetBytes(Import(f, "SetTextColor") - here).CopyTo(c, 22); BitConverter.GetBytes(back - (cave + c.Length)).CopyTo(c, 27);
            yes.CopyTo(f, at); c.CopyTo(f, cave); BitConverter.GetBytes(cave - (l + 4)).CopyTo(f, l); Sum(f);
        }
        const string Unknown = "This version of uxtheme.dll isn't one XPerienceME knows, so it was left alone.";
        static bool? cached;
        /// <summary>Whether this session's uxtheme.dll accepts our style. It can only change with a restart.</summary>
        public static bool Patched { get { if (!cached.HasValue) try { cached = Find(File.ReadAllBytes(File1), true) >= 0; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return cached.Value; } }
        /// <summary>1: will be changed at the next restart, -1: will be restored, 0: nothing is waiting.</summary>
        public static int Waiting { get { string n = New(File1); if (!Scheduled(n)) return 0; try { return Find(File.ReadAllBytes(n), true) >= 0 ? 1 : -1; } catch (IOException) { return 0; } } }
        static string New(string t) { return Path.Combine(Path.GetDirectoryName(t), "uxtheme.xpme"); }

        public static void Enable()
        {
            Setup.RequireXp(); if (Waiting == 1) return; if (Waiting == -1) { Cancel(); if (Patched) return; } if (Patched) return;
            byte[] f = File.ReadAllBytes(File1); int at = Find(f, false); if (at < 0) throw new IOException(Unknown); byte[] n = (byte[])f.Clone(); Change(n, at);
            Directory.CreateDirectory(BackupDir); if (File.Exists(Backup)) File.SetAttributes(Backup, FileAttributes.Normal); File.Copy(File1, Backup, true); if (!Same(File.ReadAllBytes(Backup), f)) throw new IOException("The backup of uxtheme.dll couldn't be verified, so nothing was changed.");
            Schedule(n);
        }
        public static void Restore()
        {
            if (Waiting == -1) return; if (Waiting == 1) Cancel(); if (!Patched) return;
            if (!File.Exists(Backup)) throw new IOException("The backup is missing: " + Backup + ". Windows can restore the file with sfc /scannow."); byte[] b = File.ReadAllBytes(Backup); if (Find(b, false) < 0) throw new IOException("The backup of uxtheme.dll is damaged. Windows can restore the file with sfc /scannow.");
            Schedule(b);
        }
        static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// <summary>The header checksum, which Windows verifies for some system files.</summary>
        static void Sum(byte[] f)
        {
            int at = BitConverter.ToInt32(f, 0x3C) + 24 + 64; BitConverter.GetBytes(0).CopyTo(f, at); long s = 0; for (int i = 0; i < f.Length; i += 2) { s += i + 1 < f.Length ? BitConverter.ToUInt16(f, i) : f[i]; s = (s & 0xFFFF) + (s >> 16); } s = (s & 0xFFFF) + (s >> 16); BitConverter.GetBytes((int)(s + f.Length)).CopyTo(f, at);
        }
        static void Schedule(byte[] data)
        {
            foreach (string t in Targets) if (t == File1 || File.Exists(t)) { string n = New(t); File.WriteAllBytes(n, data); File.SetLastWriteTimeUtc(n, File.GetLastWriteTimeUtc(Backup)); if (!Same(File.ReadAllBytes(n), data)) throw new IOException("Windows didn't write " + n + " correctly, so nothing was changed."); }
            foreach (string t in Targets) if (File.Exists(New(t)) && !MoveFileEx(New(t), t, 5)) { Cancel(); throw new IOException("Windows didn't accept the change."); }
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Session, true)) k.SetValue("AllowProtectedRenames", 1); // Windows clears this itself once it has restarted
        }
        static bool Scheduled(string n)
        {
            if (!File.Exists(n)) return false; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Session)) { string[] v = k == null ? null : k.GetValue(Pending) as string[]; if (v != null) for (int i = 0; i + 1 < v.Length; i += 2) if (Util.Same(v[i], @"\??\" + n) && v[i + 1].Length > 0) return true; } return false;
        }
        static void Cancel()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Session, true))
            {
                string[] v = k.GetValue(Pending) as string[]; if (v != null && v.Length % 2 == 0)
                {
                    List<string> keep = new List<string>(); for (int i = 0; i < v.Length; i += 2) { bool ours = false; foreach (string t in Targets) ours |= Util.Same(v[i], @"\??\" + New(t)); if (!ours) { keep.Add(v[i]); keep.Add(v[i + 1]); } }
                    if (keep.Count == 0) { k.DeleteValue(Pending); k.DeleteValue("AllowProtectedRenames", false); } else if (keep.Count < v.Length) k.SetValue(Pending, keep.ToArray(), RegistryValueKind.MultiString);
                }
            }
            foreach (string t in Targets) if (File.Exists(New(t))) File.Delete(New(t));
        }
    }

    /// <summary>Our icons for folders, drives and the desktop places in other programs, through the "Shell Icons" list Windows keeps for this.</summary>
    internal static class SysIcons
    {
        const string Explorer = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", List = Explorer + @"\Shell Icons", Own = @"SOFTWARE\XPerienceME\Icons";
        static readonly string[] map = { "0|file", "2|app", "3|folder", "4|folder", "5|drive-floppy", "6|drive-floppy", "7|drive-usb", "8|drive", "9|drive-net", "10|drive-net", "11|drive-cd", "12|drive", "13|network", "15|computer", "16|printers", "17|network", "18|network", "19|programs", "20|documents", "21|control", "22|search", "23|help", "24|run", "31|recycle", "32|recycle-full", "34|desktop", "35|control", "36|programs", "37|printers", "38|fonts", "39|taskbar", "40|music", "43|favorites" };
        static readonly string[] places = { "{20D04FE0-3AEA-1069-A2D8-08002B30309D}||computer", "{450D8FBA-AD25-11D0-98A8-0800361B1103}||documents", "{208D2C60-3AEA-1069-A2D7-08002B30309D}||network", "{645FF040-5081-101B-9F08-00AA002F954E}||recycle", "{645FF040-5081-101B-9F08-00AA002F954E}|Empty|recycle", "{645FF040-5081-101B-9F08-00AA002F954E}|Full|recycle-full" };
        static string Dir { get { return Path.Combine(Setup.Dir, "Icons"); } }
        public static bool On { get { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Own)) return k != null; } }
        [DllImport("shell32")] static extern void SHChangeNotify(int ev, uint f, IntPtr a, IntPtr b);
        static string Place(string id) { return @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\" + id + @"\DefaultIcon"; }

        public static void Enable()
        {
            Setup.RequireXp(); Directory.CreateDirectory(Dir); List<string> done = new List<string>(); bool fresh = !On;
            foreach (string m in map) Write(m.Split('|')[1], done); foreach (string m in places) Write(m.Split('|')[2], done);
            using (RegistryKey own = Registry.LocalMachine.CreateSubKey(Own)) using (RegistryKey k = Registry.LocalMachine.CreateSubKey(List)) foreach (string m in map)
            {
                string[] f = m.Split('|'); if (!done.Contains(f[1])) continue; object was = k.GetValue(f[0], null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (fresh && was != null) own.SetValue(f[0], was); k.SetValue(f[0], Path.Combine(Dir, f[1] + ".ico") + ",0");
            }
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(@"Software\XPerienceME\Icons")) foreach (string m in places)
            {
                string[] f = m.Split('|'); if (!done.Contains(f[2])) continue; using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Place(f[0]))) { object was = k.GetValue(f[1], null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (was != null && Convert.ToString(was).IndexOf(Dir, StringComparison.OrdinalIgnoreCase) < 0) own.SetValue(f[0] + "|" + f[1], was); k.SetValue(f[1], Path.Combine(Dir, f[2] + ".ico") + ",0"); }
            }
            Types(done); Tell();
        }
        /// <summary>Gives this account's documents the same pictures, but only types whose picture comes from Windows. One that belongs to another program keeps it.</summary>
        static void Types(List<string> done)
        {
            string win = Environment.GetEnvironmentVariable("SystemRoot"), pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); using (RegistryKey own = Registry.CurrentUser.CreateSubKey(@"Software\XPerienceME\Icons")) foreach (KeyValuePair<string, string> t in Ico.Types)
            {
                string id; using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(t.Key)) id = k == null ? "" : Convert.ToString(k.GetValue("", "")); if (id.Length == 0 || id.IndexOf('\\') >= 0) continue; string was; using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(id + @"\DefaultIcon")) { if (k == null) continue; was = Environment.ExpandEnvironmentVariables(Convert.ToString(k.GetValue("", ""))).Trim('"'); }
                bool ours = was.StartsWith(Dir, StringComparison.OrdinalIgnoreCase), theirs = was.IndexOf('\\') < 0 && was.IndexOf('%') < 0; foreach (string s in new string[] { win, pf + @"\Windows ", pf + @"\Internet Explorer", pf + @"\Outlook Express", pf + @"\NetMeeting" }) if (was.StartsWith(s, StringComparison.OrdinalIgnoreCase)) theirs = true; if (was.IndexOf('%') >= 0 || !ours && !theirs) continue; Write(t.Value, done); if (!done.Contains(t.Value)) continue;
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + id + @"\DefaultIcon")) { object old = k.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (own.GetValue("type|" + id) == null) own.SetValue("type|" + id, old ?? ""); k.SetValue("", Path.Combine(Dir, t.Value + ".ico") + ",0"); }
            }
        }
        static void Untype()
        {
            using (RegistryKey own = Registry.CurrentUser.OpenSubKey(@"Software\XPerienceME\Icons")) foreach (string n in own.GetValueNames())
            {
                if (!n.StartsWith("type|")) continue; string id = @"Software\Classes\" + n.Substring(5), was = Convert.ToString(own.GetValue(n, "", RegistryValueOptions.DoNotExpandEnvironmentNames)); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(id + @"\DefaultIcon", true)) { if (k == null) continue; if (Convert.ToString(k.GetValue("")).IndexOf(Dir, StringComparison.OrdinalIgnoreCase) < 0) continue; if (was.Length > 0) { k.SetValue("", was, was.IndexOf('%') >= 0 ? RegistryValueKind.ExpandString : RegistryValueKind.String); continue; } }
                Registry.CurrentUser.DeleteSubKey(id + @"\DefaultIcon", false); bool empty; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(id)) empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0; if (empty) Registry.CurrentUser.DeleteSubKey(id, false);
            }
        }
        public static void Restore()
        {

            if (Registry.CurrentUser.OpenSubKey(@"Software\XPerienceME\Icons") != null)
            {
                using (RegistryKey own = Registry.CurrentUser.OpenSubKey(@"Software\XPerienceME\Icons")) foreach (string m in places) { string[] f = m.Split('|'); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Place(f[0]), true)) { if (k == null) continue; object was = own.GetValue(f[0] + "|" + f[1]); if (was == null) k.DeleteValue(f[1], false); else k.SetValue(f[1], was); } }
                Untype(); Registry.CurrentUser.DeleteSubKeyTree(@"Software\XPerienceME\Icons");
            }
            if (On)
            {
                using (RegistryKey own = Registry.LocalMachine.OpenSubKey(Own)) using (RegistryKey k = Registry.LocalMachine.CreateSubKey(List)) foreach (string m in map) { string n = m.Split('|')[0]; object was = own.GetValue(n); if (was == null) k.DeleteValue(n, false); else k.SetValue(n, was); }
                Registry.LocalMachine.DeleteSubKeyTree(Own);
            }
            Tell();
        }
        static void Tell()
        {
            string c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IconCache.db"); try { if (File.Exists(c)) { File.SetAttributes(c, FileAttributes.Normal); File.Delete(c); } } catch (IOException) { } catch (UnauthorizedAccessException) { } // rebuilt by Windows
            SHChangeNotify(0x8000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        static void Write(string name, List<string> done)
        {
            if (done.Contains(name) || !Ico.Has(name)) return; int[] px = { 16, 24, 32, 48 }; List<byte[]> pics = new List<byte[]>();
            foreach (int s in px) using (Bitmap b = new Bitmap(Ico.Get(name, s)))
            {
                byte[] d = Screens.Dib(b, true, PixelFormat.Format32bppArgb), o = new byte[d.Length + (s + 31) / 32 * 4 * s]; d.CopyTo(o, 0); BitConverter.GetBytes(s * 2).CopyTo(o, 8); pics.Add(o); // the empty mask doubles the height
            }
            using (BinaryWriter w = new BinaryWriter(File.Create(Path.Combine(Dir, name + ".ico"))))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)px.Length); int at = 6 + 16 * px.Length; for (int i = 0; i < px.Length; i++) { w.Write((byte)px[i]); w.Write((byte)px[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pics[i].Length); w.Write(at); at += pics[i].Length; } foreach (byte[] p in pics) w.Write(p);
            }
            done.Add(name);
        }
    }
}
