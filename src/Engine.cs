using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace XPerienceME
{
    /// <summary>A small message object that can be written as JSON.</summary>
    internal class Pack : Dictionary<string, object>
    {
        public Pack(params object[] kv) { for (int i = 0; i + 1 < kv.Length; i += 2) this[(string)kv[i]] = kv[i + 1]; }
        public override string ToString() { StringBuilder b = new StringBuilder(); Write(b, this); return b.ToString(); }
        public static string Quote(string s) { StringBuilder b = new StringBuilder(); Write(b, s); return b.ToString(); }
        static void Write(StringBuilder b, object o)
        {
            if (o == null) { b.Append("null"); return; } if (o is bool) { b.Append((bool)o ? "true" : "false"); return; } string s = o as string;
            if (s != null) { b.Append('"'); foreach (char c in s) { if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < 32 || c == '<' || c > 126) b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); } b.Append('"'); return; }
            IDictionary<string, object> d = o as IDictionary<string, object>; if (d != null) { b.Append('{'); bool first = true; foreach (KeyValuePair<string, object> k in d) { if (!first) b.Append(','); first = false; Write(b, k.Key); b.Append(':'); Write(b, k.Value); } b.Append('}'); return; }
            Array a = o as Array; if (a != null) { b.Append('['); for (int i = 0; i < a.Length; i++) { if (i > 0) b.Append(','); Write(b, a.GetValue(i)); } b.Append(']'); return; } b.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
        }
        public static string Str(IDictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v is string ? (string)v : ""; }
        public static double Num(IDictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v is double ? (double)v : 0; }
        public static Dictionary<string, object> Obj(IDictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null; }
        public static List<object> List(IDictionary<string, object> d, string k) { object v; List<object> l = d != null && d.TryGetValue(k, out v) ? v as List<object> : null; return l ?? new List<object>(); }
    }

    /// <summary>
    /// Runs Supermium, the Chromium build that still works on Windows XP, and talks to it. The conversation goes through a private
    /// pair of pipes that only the two programs hold, so no other program or web page can take control of the browser.
    /// </summary>
    internal class Engine
    {
        [StructLayout(LayoutKind.Sequential)] struct SECURITY { public int cb; public IntPtr sd; public int inherit; }
        [DllImport("kernel32", SetLastError = true)] static extern bool CreatePipe(out IntPtr r, out IntPtr w, ref SECURITY s, int size);
        [DllImport("kernel32")] static extern bool SetHandleInformation(IntPtr h, int mask, int flags);
        public delegate void Heard(string session, string method, Dictionary<string, object> args); public event Heard Event; public event MethodInvoker Ended;
        readonly Control ui; readonly bool desk; readonly Dictionary<int, Setter<Dictionary<string, object>>> waiting = new Dictionary<int, Setter<Dictionary<string, object>>>(); Process p; FileStream to, from; int last; bool over;
        public static string Home { get { return Path.Combine(Setup.Dir, "Browser"); } }
        public static string Exe { get { return Path.Combine(Home, "chrome.exe"); } }
        public static bool Ready { get { return File.Exists(Exe) && File.Exists(Path.Combine(Home, "installed.txt")); } }
        public static string Version { get { try { return Ready ? FileVersionInfo.GetVersionInfo(Exe).ProductVersion : ""; } catch (IOException) { return ""; } } }
        public static string Profile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"XPerienceME\Browser"); } }
        public int Pid { get { return p.Id; } }
        public Engine(Control c) : this(c, false) { }
        /// <summary>The desktop has an engine of its own, without a window and with its own profile, so the browser can come and go beside it.</summary>
        public Engine(Control c, bool desktop) { ui = c; desk = desktop; }
        static string DeskProfile { get { return Path.Combine(Path.GetDirectoryName(Profile), "Desktop"); } }

        /// <summary>A crash can leave the old engine behind, and it would hold on to the profile.</summary>
        static void Clear(int who)
        {
            Dictionary<int, int> up = Parents(); int me = Process.GetCurrentProcess().Id, s = Process.GetCurrentProcess().SessionId, shell = 0; if (Native.GetShellWindow() != IntPtr.Zero) Native.GetWindowThreadProcessId(Native.GetShellWindow(), out shell); Dictionary<int, Process> ours = new Dictionary<int, Process>();
            foreach (Process x in Process.GetProcessesByName("chrome")) { bool keep = false; try { keep = x.SessionId == s && Util.Same(x.MainModule.FileName, Exe); if (keep) ours[x.Id] = x; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } if (!keep) x.Dispose(); }
            foreach (KeyValuePair<int, Process> k in ours) using (k.Value)
            {
                int top = k.Key, owner; for (int i = 0; i < 20 && up.TryGetValue(top, out owner) && ours.ContainsKey(owner) && owner != top; i++) top = owner; if (!up.TryGetValue(top, out owner)) owner = 0;
                if (who == ForBrowser && owner == shell && shell != 0 || who == ForDesktop && owner != me && up.ContainsKey(owner)) continue; try { k.Value.Kill(); k.Value.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            }
        }
        const int ForBrowser = 0, ForDesktop = 1, All = 2;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ENTRY { public int size, usage, pid; public IntPtr heap; public int module, threads, parent, pri, flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe; }
        [DllImport("kernel32")] static extern IntPtr CreateToolhelp32Snapshot(int what, int pid);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref ENTRY e);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref ENTRY e);
        /// <summary>Every running program and the one that started it.</summary>
        static Dictionary<int, int> Parents() { Dictionary<int, int> d = new Dictionary<int, int>(); IntPtr h = CreateToolhelp32Snapshot(2, 0); if (h == new IntPtr(-1)) return d; ENTRY e = new ENTRY(); e.size = Marshal.SizeOf(e); for (bool more = Process32FirstW(h, ref e); more; more = Process32NextW(h, ref e)) d[e.pid] = e.parent; Native.CloseHandle(h); return d; }
        public void Start(string url)
        {
            Clear(desk ? ForDesktop : ForBrowser); Directory.CreateDirectory(desk ? DeskProfile : Profile); SECURITY s = new SECURITY(); s.cb = Marshal.SizeOf(s); s.inherit = 1; IntPtr inR, inW, outR, outW; if (!CreatePipe(out inR, out inW, ref s, 0) || !CreatePipe(out outR, out outW, ref s, 0)) throw new IOException("Windows couldn't make a pipe."); SetHandleInformation(inW, 1, 0); SetHandleInformation(outR, 1, 0);
            if (!desk) Quiet(); ProcessStartInfo i = new ProcessStartInfo(Exe, desk ? "--headless --disable-gpu --mute-audio --hide-scrollbars --remote-debugging-pipe --remote-debugging-io-pipes=" + inR + "," + outW + " --user-data-dir=\"" + DeskProfile + "\" --no-first-run --no-default-browser-check --process-per-site --renderer-process-limit=3 --disable-features=Translate --window-size=800,600 " + url : "--disable-blink-features=AutomationControlled --remote-debugging-pipe --remote-debugging-io-pipes=" + inR + "," + outW + " --user-data-dir=\"" + Profile + "\" --load-extension=\"" + Fix() + "\" --no-first-run --no-default-browser-check --hide-crash-restore-bubble --window-position=-4000,-4000 --window-size=900,600 --process-per-site --disable-features=Translate,CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows" + (Settings.WebGpu && CanGpu ? "" : " --disable-gpu") + " --new-window \"" + url.Replace("\"", "%22") + "\""); i.UseShellExecute = false; i.WorkingDirectory = Home;
            try { p = Process.Start(i); if (desk) try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } } finally { Native.CloseHandle(inR); Native.CloseHandle(outW); }
            to = new FileStream(new SafeFileHandle(inW, true), FileAccess.Write, 1); from = new FileStream(new SafeFileHandle(outR, true), FileAccess.Read, 1); Thread t = new Thread(Listen); t.IsBackground = true; t.Start(); t = new Thread(Calm); t.IsBackground = true; t.Priority = ThreadPriority.Highest; t.Start();
        }
        void Listen()
        {
            byte[] b = new byte[1 << 16]; MemoryStream m = new MemoryStream(); try
            {
                int n; while ((n = from.Read(b, 0, b.Length)) > 0) { int at = 0; for (int k = 0; k < n; k++) if (b[k] == 0) { m.Write(b, at, k - at); at = k + 1; string s = Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length); m.SetLength(0); Hear(s); } m.Write(b, at, n - at); }
            }
            catch (IOException) { } catch (ObjectDisposedException) { }
            Post(delegate { if (!over) { over = true; if (Ended != null) Ended(); } });
        }
        void Post(MethodInvoker m) { try { if (ui.IsHandleCreated && !ui.IsDisposed) ui.BeginInvoke(m); } catch (InvalidOperationException) { } }
        void Hear(string s)
        {
            Dictionary<string, object> d; try { d = Json.Parse(s); } catch (FormatException) { Log.Write("Browser: unreadable message"); return; } catch (InvalidCastException) { return; }
            Post(delegate
            {
                try
                {
                    if (d.ContainsKey("id")) { int id = (int)Pack.Num(d, "id"); Setter<Dictionary<string, object>> f; if (waiting.TryGetValue(id, out f)) { waiting.Remove(id); Dictionary<string, object> e = Pack.Obj(d, "error"); if (e != null && f == null) Log.Write("Browser: " + Pack.Str(e, "message")); if (f != null) f(e != null ? null : Pack.Obj(d, "result") ?? new Dictionary<string, object>()); } }
                    else if (Event != null) Event(Pack.Str(d, "sessionId"), Pack.Str(d, "method"), Pack.Obj(d, "params") ?? new Dictionary<string, object>());
                }
                catch (Exception e) { Log.Error("Browser message", e); } // one odd page must not end every tab
            });
        }
        /// <summary>
        /// The engine draws in a process that puts itself above everything else. Without a graphics card to help, a small loading
        /// animation then takes a whole one-core computer, and the page behind it, and Windows, stop. There it now goes last, which only costs frames; with more cores it is an equal.
        /// </summary>
        void Calm()
        {
            ProcessPriorityClass want = Environment.ProcessorCount == 1 ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;
            for (int n = 0; !over; n++)
            {
                foreach (Process x in Process.GetProcessesByName("chrome")) using (x) try { if (x.PriorityClass == ProcessPriorityClass.AboveNormal && Util.Same(x.MainModule.FileName, Exe)) x.PriorityClass = want; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                Thread.Sleep(n < 60 ? 250 : 2000);
            }
        }
        public void Call(string method, Pack args, string session, Setter<Dictionary<string, object>> done)
        {
            if (over || to == null) return; int id = ++last; waiting[id] = done; Pack m = new Pack("id", id, "method", method, "params", args ?? new Pack()); if (!string.IsNullOrEmpty(session)) m["sessionId"] = session;
            byte[] b = Encoding.UTF8.GetBytes(m.ToString() + "\0"); try { to.Write(b, 0, b.Length); to.Flush(); } catch (IOException) { } catch (ObjectDisposedException) { }
        }
        /// <summary>Our window has its own bar for downloads, so the engine's pop-up for them is switched off in its settings.</summary>
        static void Quiet()
        {
            const string Off = "\"partial_view_enabled\":false", Group = "\"download_bubble\":{"; string f = Path.Combine(Path.Combine(Profile, "Default"), "Preferences"), s;
            try
            {
                s = File.Exists(f) ? File.ReadAllText(f) : "{}"; if (s.Contains(Off) || !s.StartsWith("{")) return; if (s.Contains("\"partial_view_enabled\":true")) s = s.Replace("\"partial_view_enabled\":true", Off);
                else { int at = s.IndexOf(Group); if (at >= 0) { at += Group.Length; s = s.Insert(at, Off + (s[at] == '}' ? "" : ",")); } else s = s.Insert(1, Group + Off + "}" + (s[1] == '}' ? "" : ",")); }
                Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, s, new UTF8Encoding(false));
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        /// <summary>
        /// The part of Supermium that fills in for functions Windows XP lacks still shows its author's test message when one is
        /// used, mostly while closing, and the engine waits behind it. This answers that one message and no other.
        /// </summary>
        public void Hush()
        {
            if (p == null) return; int own; try { own = p.Id; } catch (InvalidOperationException) { return; }
            Native.EnumWindows(delegate(IntPtr h, IntPtr l) { int pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == own && Native.ClassName(h) == "#32770" && Native.WindowText(h).IndexOf("kernel32_progwrp", StringComparison.OrdinalIgnoreCase) >= 0) { Native.ShowWindow(h, 0); Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); } return true; }, IntPtr.Zero);
        }
        /// <summary>Lets the text on plain buttons and fields follow the page. The engine takes those colours from Windows, where the dark style makes them light. A layer loses to any rule of the page itself.</summary>
        const string Css = "@layer xpme{button:enabled,input:enabled,select:enabled,textarea:enabled{color:light-dark(#000,#fff)}input:not([type=button],[type=submit],[type=reset],[type=image],[type=range],[type=checkbox],[type=radio],[type=color],[type=file]),textarea,select{background-color:light-dark(#fff,#3b3b3b)}input[type=file],input[type=range],input[type=image]{color:inherit}}";
        /// <summary>The same for pages without that extension.</summary>
        public static readonly string FixScript = "try{const s=new CSSStyleSheet;s.replaceSync(" + Pack.Quote(Css) + ");document.adoptedStyleSheets=[s,...document.adoptedStyleSheets]}catch(e){}";
        static string Fix()
        {
            string d = Path.Combine(Profile, "Colours"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "manifest.json"), "{\"manifest_version\":3,\"name\":\"XPerienceME colours\",\"version\":\"1.0\",\"description\":\"Keeps plain buttons and text boxes readable when Windows uses dark colours.\",\"content_scripts\":[{\"matches\":[\"<all_urls>\"],\"css\":[\"c.css\"],\"all_frames\":true,\"match_about_blank\":true,\"run_at\":\"document_start\"}]}");
            File.WriteAllText(Path.Combine(d, "c.css"), Css); return d;
        }
        /// <summary>Lets the engine save its cookies and history before it goes.</summary>
        public void Stop() { Call("Browser.close", null, null, null); over = true; try { for (int i = 0; p != null && i < 500; i++) { if (p.WaitForExit(20)) return; Hush(); } if (p != null) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }

        // ---- putting it on the computer ----
        /// <summary>Drawing with the graphics card needs a Microsoft file that only Supermium's own archive has.</summary>
        public static bool CanGpu { get { return File.Exists(Path.Combine(Home, "d3dcompiler_47.dll")); } }
        /// <summary>The engine that comes with the installer, unless it is already in place.</summary>
        public static string Newer() { string f = Find(); if (f == null || !Path.GetFileName(f).StartsWith(Ours, StringComparison.OrdinalIgnoreCase)) return null; try { return Ready && File.ReadAllText(Path.Combine(Home, "installed.txt")).Contains(Path.GetFileName(f)) ? null : f; } catch (IOException) { return null; } }
        const string Ours = "XPerienceME-browser";
        /// <summary>The engine beside the installer, or Supermium's own archive there or on the desktop, if there is one.</summary>
        public static string Find()
        {
            foreach (string d in new string[] { Application.StartupPath, Path.Combine(Application.StartupPath, "redist"), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Personal) }) foreach (string name in new string[] { Ours + "*.zip", "supermium*32*.zip" }) try { if (Directory.Exists(d)) { string[] f = Directory.GetFiles(d, name); if (f.Length > 0) return f[f.Length - 1]; } } catch (IOException) { } catch (UnauthorizedAccessException) { } return null;
        }
        /// <summary>Tells an open browser window that its engine is going away on purpose.</summary>
        static void Unmark() { string f = Path.Combine(Home, "installed.txt"); if (File.Exists(f)) File.Delete(f); }
        public static void Install(string zip)
        {
            string next = Home + ".new"; if (Directory.Exists(next)) Directory.Delete(next, true); Directory.CreateDirectory(next); try { Unzip(zip, "Supermium/", next); if (!File.Exists(Path.Combine(next, "chrome.exe"))) throw new IOException("This isn't Supermium's 32-bit zip file."); if (Is64(Path.Combine(next, "chrome.exe"))) throw new IOException("This is the 64-bit version. Windows XP needs the one with 32 in its name."); if (!Scrap()) throw new IOException("The browser is still in use. Close it and try again."); Directory.Move(next, Home); File.WriteAllText(Path.Combine(Home, "installed.txt"), Path.GetFileName(zip) + "\r\nSupermium by win32ss, https://github.com/win32ss/supermium\r\nBased on Chromium, Copyright The Chromium Authors. Licences: open chrome://credits in the browser, and see the Licences folder here.\r\n"); }
            finally { if (Directory.Exists(next)) Directory.Delete(next, true); }
        }
        public static void Remove() { if (!Scrap()) Setup.TreeLater(Home); }
        /// <summary>Files stay locked for a moment after the engine is stopped, so this keeps trying for a few seconds.</summary>
        static bool Scrap()
        {
            Unmark(); for (int i = 0; ; i++) { Clear(All); if (!Directory.Exists(Home)) return true; try { Directory.Delete(Home, true); return true; } catch (IOException) { } catch (UnauthorizedAccessException) { } if (i == 25) return false; System.Threading.Thread.Sleep(200); }
        }
        static bool Is64(string f) { using (FileStream s = File.OpenRead(f)) using (BinaryReader r = new BinaryReader(s)) { s.Position = 0x3C; s.Position = r.ReadInt32() + 4; return r.ReadUInt16() != 0x14C; } }
        static void Unzip(string zip, string inside, string dest)
        {
            using (FileStream s = File.OpenRead(zip)) using (BinaryReader r = new BinaryReader(s))
            {
                long end = -1; byte[] tail = new byte[Math.Min(s.Length, 66000)]; s.Position = s.Length - tail.Length; int got = 0, n; while (got < tail.Length && (n = s.Read(tail, got, tail.Length - got)) > 0) got += n; for (int k = got - 22; k >= 0; k--) if (tail[k] == 0x50 && tail[k + 1] == 0x4B && tail[k + 2] == 5 && tail[k + 3] == 6) { end = k; break; } if (end < 0) throw new IOException("This zip file is damaged or incomplete. Download it again.");
                int count = BitConverter.ToUInt16(tail, (int)end + 10); s.Position = BitConverter.ToUInt32(tail, (int)end + 16); byte[] b = new byte[1 << 17]; string root = Path.GetFullPath(dest) + "\\"; bool any = false;
                for (int i = 0; i < count; i++)
                {
                    if (r.ReadInt32() != 0x02014B50) throw new IOException("This zip file is damaged. Download it again."); s.Position += 6; int how = r.ReadUInt16(); s.Position += 4; uint crc = r.ReadUInt32(), packed = r.ReadUInt32(), size = r.ReadUInt32(); int nl = r.ReadUInt16(), xl = r.ReadUInt16(), cl = r.ReadUInt16(); s.Position += 8; long at = r.ReadUInt32(); string name = Encoding.UTF8.GetString(r.ReadBytes(nl)).Replace('\\', '/'); long next = s.Position + xl + cl;
                    if (name.StartsWith(inside, StringComparison.OrdinalIgnoreCase) && !name.EndsWith("/") && !name.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("uninstall.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        string f = Path.GetFullPath(Path.Combine(dest, name.Substring(inside.Length))); if (!f.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException("This zip file isn't safe to unpack."); Directory.CreateDirectory(Path.GetDirectoryName(f)); s.Position = at + 26; int l1 = r.ReadUInt16(), l2 = r.ReadUInt16(); s.Position += l1 + l2; any = true;
                        if (how != 0 && how != 8) throw new IOException("This zip file uses a compression Windows XP can't read."); Stream from = how == 8 ? new DeflateStream(s, CompressionMode.Decompress, true) : (Stream)s; long left = size; uint sum = 0xFFFFFFFF; using (FileStream o = File.Create(f)) while (left > 0 && (n = from.Read(b, 0, (int)Math.Min(b.Length, left))) > 0) { o.Write(b, 0, n); sum = Crc(sum, b, n); left -= n; } if (left > 0 || ~sum != crc) throw new IOException("This zip file is damaged. Download it again."); if (how == 8) from.Dispose();
                    }
                    s.Position = next;
                }
                if (!any) throw new IOException("This isn't Supermium's 32-bit zip file. Look for the one ending in nonsetup.zip.");
            }
        }
        static uint[] table; static uint Crc(uint c, byte[] b, int n) { if (table == null) { uint[] t = new uint[256]; for (uint i = 0; i < 256; i++) { uint v = i; for (int k = 0; k < 8; k++) v = (v & 1) != 0 ? 0xEDB88320 ^ (v >> 1) : v >> 1; t[i] = v; } table = t; } for (int i = 0; i < n; i++) c = table[(c ^ b[i]) & 255] ^ (c >> 8); return c; }
    }
}
