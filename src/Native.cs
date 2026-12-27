using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace XPerienceME
{
    /// <summary>Win32 declarations. The toolkit is always built x86, so handles are 32-bit.</summary>
    internal static class Native
    {
        public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public RECT(Rectangle r) { Left = r.Left; Top = r.Top; Right = r.Right; Bottom = r.Bottom; }
            public Rectangle ToRectangle() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); }
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        public struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX
        {
            public int cbSize; public int style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MINMAXINFO { public POINT Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MINIMIZEDMETRICS { public int cbSize, iWidth, iHorzGap, iVertGap, iArrange; }
        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        public struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd; public uint wFunc;
            public IntPtr pFrom, pTo;
            public ushort fFlags; public int fAborted; public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHELLEXECUTEINFO
        {
            public int cbSize; public uint fMask; public IntPtr hwnd;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpVerb;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpFile;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpParameters;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpDirectory;
            public int nShow; public IntPtr hInstApp, lpIDList;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpClass;
            public IntPtr hkeyClass; public uint dwHotKey; public IntPtr hIcon, hProcess;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public int dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullExt;
        }

        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 8;
        public const int WM_COPYDATA = 0x4A, WM_SYSCOMMAND = 0x112, WM_HOTKEY = 0x312, WM_SETTINGCHANGE = 0x1A, WM_DISPLAYCHANGE = 0x7E,
            WM_DEVICECHANGE = 0x219, WM_WINDOWPOSCHANGING = 0x46, WM_NCHITTEST = 0x84, WM_GETMINMAXINFO = 0x24, WM_NCLBUTTONDOWN = 0xA1,
            WM_INITMENUPOPUP = 0x117, WM_DRAWITEM = 0x2B, WM_MEASUREITEM = 0x2C, WM_MENUCHAR = 0x120, WM_GETICON = 0x7F, WM_CLOSE = 0x10,
            WM_ERASEBKGND = 0x14, WM_ENDSESSION = 0x16;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1), HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2), HWND_BROADCAST = new IntPtr(0xFFFF);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;

        [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
        [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr CreateWindowEx(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32")] public static extern IntPtr WindowFromPoint(System.Drawing.Point p);
        [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32")] public static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32", EntryPoint = "GetClassLongW")] public static extern IntPtr GetClassLong(IntPtr h, int i);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32")] public static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("kernel32")] public static extern int SetErrorMode(int m);
        [DllImport("user32")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32")] public static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
        [DllImport("user32")] public static extern bool AttachThreadInput(int a, int b, bool f);
        [DllImport("kernel32")] public static extern int GetCurrentThreadId();
        [DllImport("user32")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool repaint);
        [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr res);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] public static extern IntPtr SendMessageTimeoutStr(IntPtr h, int m, IntPtr w, string l, uint f, uint t, out IntPtr res);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32")] public static extern bool RegisterShellHookWindow(IntPtr h);
        [DllImport("user32")] public static extern bool DeregisterShellHookWindow(IntPtr h);
        [DllImport("user32", SetLastError = true)] public static extern bool SetShellWindow(IntPtr h);
        [DllImport("user32")] public static extern IntPtr GetShellWindow();
        [DllImport("user32")] public static extern bool SetTaskmanWindow(IntPtr h);
        [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, int tid);
        [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] public static extern bool PostThreadMessage(uint id, int m, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr hk, int code, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32")] public static extern bool ReleaseCapture();
        [DllImport("user32")] public static extern IntPtr CopyIcon(IntPtr h);
        [DllImport("user32")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32")] public static extern bool LockWorkStation();
        [DllImport("user32", SetLastError = true)] public static extern bool ExitWindowsEx(uint f, uint reason);
        [DllImport("user32")] public static extern IntPtr CreatePopupMenu();
        [DllImport("user32")] public static extern bool DestroyMenu(IntPtr h);
        [DllImport("user32")] public static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);
        [DllImport("user32")] public static extern ushort CascadeWindows(IntPtr parent, uint how, IntPtr rc, int n, IntPtr kids);
        [DllImport("user32")] public static extern ushort TileWindows(IntPtr parent, uint how, IntPtr rc, int n, IntPtr kids);
        [DllImport("user32")] public static extern int GetDoubleClickTime();
        [DllImport("user32")] public static extern bool SetDoubleClickTime(int ms);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SpiRect(uint a, uint p, ref RECT r, uint f);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SpiMin(uint a, uint p, ref MINIMIZEDMETRICS r, uint f);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)] public static extern bool SpiStr(uint a, uint p, string s, uint f);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SpiPtr(uint a, uint p, IntPtr v, uint f);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SpiInt(uint a, uint p, ref int v, uint f);
        [DllImport("user32", EntryPoint = "SystemParametersInfoW")] public static extern bool SpiInts(uint a, uint p, [In, Out] int[] v, uint f);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int ChangeDisplaySettings(ref DEVMODE dm, uint f);

        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string p, uint attr, ref SHFILEINFO i, int cb, uint f);
        [DllImport("shell32", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")] public static extern IntPtr SHGetFileInfoPidl(IntPtr p, uint attr, ref SHFILEINFO i, int cb, uint f);
        [DllImport("shell32", EntryPoint = "#727")] public static extern int SHGetImageList(int which, ref Guid iid, out IntPtr himl);
        [DllImport("comctl32")] public static extern IntPtr ImageList_GetIcon(IntPtr himl, int i, uint f);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        [DllImport("shell32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO i);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint f);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHParseDisplayName(string n, IntPtr bc, out IntPtr pidl, uint sfgao, out uint attrs);
        [DllImport("shell32")] public static extern int SHBindToParent(IntPtr pidl, ref Guid iid, out IntPtr ppv, out IntPtr last);
        [DllImport("shell32")] public static extern int SHGetDesktopFolder(out IShellFolder f);
        [DllImport("shell32")] public static extern int SHGetSpecialFolderLocation(IntPtr h, int csidl, out IntPtr pidl);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHGetFolderPath(IntPtr h, int csidl, IntPtr tok, int fl, StringBuilder s);
        [DllImport("shell32")] public static extern IntPtr ILCombine(IntPtr a, IntPtr b);
        [DllImport("shell32")] public static extern IntPtr ILClone(IntPtr a);
        [DllImport("shell32")] public static extern bool ILRemoveLastID(IntPtr a);
        [DllImport("shell32")] public static extern void ILFree(IntPtr a);
        [DllImport("shell32", EntryPoint = "#521")] public static extern IntPtr SHLockShared(IntPtr h, int pid);
        [DllImport("shell32", EntryPoint = "#522")] public static extern bool SHUnlockShared(IntPtr p);
        [DllImport("shdocvw", EntryPoint = "#118")] public static extern void ShellDDEInit(bool init);
        [DllImport("shlwapi", CharSet = CharSet.Unicode)] public static extern int StrRetToBuf(IntPtr strret, IntPtr pidl, StringBuilder s, int n);
        [DllImport("shlwapi", CharSet = CharSet.Unicode)] public static extern int StrCmpLogicalW(string a, string b);
        [DllImport("shlwapi")] public static extern int SHAutoComplete(IntPtr h, uint f);

        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr OpenEvent(uint a, bool inh, string n);
        [DllImport("kernel32")] public static extern bool SetEvent(IntPtr h);
        [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern ushort GlobalFindAtom(string s);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern ushort GlobalAddAtom(string s);
        [DllImport("kernel32")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
        [DllImport("advapi32")] public static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
        [DllImport("advapi32", CharSet = CharSet.Unicode)] public static extern bool LookupPrivilegeValue(string s, string n, out long luid);
        [DllImport("wtsapi32")] public static extern bool WTSDisconnectSession(IntPtr srv, int sess, bool wait);
        [DllImport("mpr")] public static extern int WNetConnectionDialog(IntPtr h, int type);
        [DllImport("mpr")] public static extern int WNetDisconnectDialog(IntPtr h, int type);

        public static string WindowText(IntPtr h) { StringBuilder s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
        public static string ClassName(IntPtr h) { StringBuilder s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
        public static IntPtr LParam(int x, int y) { return new IntPtr((y << 16) | (x & 0xFFFF)); }
        public static Point PointFrom(IntPtr l) { int v = unchecked((int)l.ToInt64()); return new Point((short)(v & 0xFFFF), (short)(v >> 16)); }

        /// <summary>Activates a window even when another process owns the foreground.</summary>
        public static void ForceForeground(IntPtr h)
        {
            // Joining input queues comes last: leaving one again can deactivate the window that was just activated.
            BringWindowToTop(h); if (GetForegroundWindow() == h || (SetForegroundWindow(h) && GetForegroundWindow() == h)) return;
            keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero); // an unassigned key: Windows lets the sender of the last input take the foreground
            if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
            int pid; IntPtr fg = GetForegroundWindow(); int other = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out pid), me = GetCurrentThreadId();
            if (other == 0 || other == me || !AttachThreadInput(me, other, true)) return;
            SetForegroundWindow(h); AttachThreadInput(me, other, false); Log.Write("Foreground taken by attaching, now ours: " + (GetForegroundWindow() == h));
        }

        public static bool EnablePrivilege(string name)
        {
            IntPtr tok; if (!OpenProcessToken(GetCurrentProcess(), 0x28, out tok)) return false;
            // The LUID is only 4-byte aligned in TOKEN_PRIVILEGES, so the struct is passed as raw integers.
            try { long luid; if (!LookupPrivilegeValue(null, name, out luid)) return false; return AdjustPrivilegeRaw(tok, luid); }
            finally { CloseHandle(tok); }
        }
        [DllImport("advapi32", EntryPoint = "AdjustTokenPrivileges", SetLastError = true)] static extern bool AdjustRaw(IntPtr t, bool d, int[] n, int l, IntPtr p, IntPtr r);
        static bool AdjustPrivilegeRaw(IntPtr tok, long luid)
        {
            int[] raw = new int[] { 1, unchecked((int)luid), (int)(luid >> 32), 2 };
            return AdjustRaw(tok, false, raw, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0;
        }
    }

    // ---- Shell COM interfaces ------------------------------------------------------------

    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellFolder // arrays need LPArray: .NET passes a SAFEARRAY to COM otherwise, which crashes the shell
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr bc, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr eaten, out IntPtr pidl, IntPtr attrs);
        [PreserveSig] int EnumObjects(IntPtr hwnd, int flags, out IEnumIDList e);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr bc, ref Guid iid, out IntPtr ppv);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr bc, ref Guid iid, out IntPtr ppv);
        [PreserveSig] int CompareIDs(IntPtr l, IntPtr a, IntPtr b);
        [PreserveSig] int CreateViewObject(IntPtr hwnd, ref Guid iid, out IntPtr ppv);
        [PreserveSig] int GetAttributesOf(int n, [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] pidls, ref uint attrs);
        [PreserveSig] int GetUIObjectOf(IntPtr hwnd, int n, [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] pidls, ref Guid iid, IntPtr res, out IntPtr ppv);
        [PreserveSig] int GetDisplayNameOf(IntPtr pidl, int flags, IntPtr strret);
        [PreserveSig] int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string name, int flags, out IntPtr pidlOut);
    }
    [ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumIDList
    {
        [PreserveSig] int Next(int n, out IntPtr pidl, out int got);
        [PreserveSig] int Skip(int n);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IntPtr e);
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct CMINVOKECOMMANDINFO
    {
        public int cbSize, fMask; public IntPtr hwnd, lpVerb;
        [MarshalAs(UnmanagedType.LPStr)] public string lpParameters;
        [MarshalAs(UnmanagedType.LPStr)] public string lpDirectory;
        public int nShow, dwHotKey; public IntPtr hIcon;
    }
    [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr menu, uint index, int first, int last, uint flags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFO i);
        [PreserveSig] int GetCommandString(IntPtr id, uint flags, IntPtr res, IntPtr buf, int n);
    }
    [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu2
    {
        [PreserveSig] int QueryContextMenu(IntPtr menu, uint index, int first, int last, uint flags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFO i);
        [PreserveSig] int GetCommandString(IntPtr id, uint flags, IntPtr res, IntPtr buf, int n);
        [PreserveSig] int HandleMenuMsg(int m, IntPtr w, IntPtr l);
    }
    [ComImport, Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr menu, uint index, int first, int last, uint flags);
        [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFO i);
        [PreserveSig] int GetCommandString(IntPtr id, uint flags, IntPtr res, IntPtr buf, int n);
        [PreserveSig] int HandleMenuMsg(int m, IntPtr w, IntPtr l);
        [PreserveSig] int HandleMenuMsg2(int m, IntPtr w, IntPtr l, out IntPtr res);
    }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr fd, int flags);
        void GetIDList(out IntPtr pidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short hk);
        void SetHotkey(short hk);
        void GetShowCmd(out int c);
        void SetShowCmd(int c);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, int r);
        void Resolve(IntPtr h, int f);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLinkObject { }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FOLDERSETTINGS { public int ViewMode, Flags; }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellView
    {
        [PreserveSig] int GetWindow(out IntPtr h);
        [PreserveSig] int ContextSensitiveHelp(bool f);
        [PreserveSig] int TranslateAccelerator(IntPtr msg);
        [PreserveSig] int EnableModeless(bool f);
        [PreserveSig] int UIActivate(int state);
        [PreserveSig] int Refresh();
        [PreserveSig] int CreateViewWindow(IntPtr prev, ref FOLDERSETTINGS fs, [MarshalAs(UnmanagedType.Interface)] IShellBrowser sb, ref Native.RECT r, out IntPtr h);
        [PreserveSig] int DestroyViewWindow();
        [PreserveSig] int GetCurrentInfo(out FOLDERSETTINGS fs);
        [PreserveSig] int AddPropertySheetPages(int r, IntPtr f, IntPtr l);
        [PreserveSig] int SaveViewState();
        [PreserveSig] int SelectItem(IntPtr pidl, int flags);
        [PreserveSig] int GetItemObject(int item, ref Guid iid, out IntPtr ppv);
    }
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellBrowser
    {
        [PreserveSig] int GetWindow(out IntPtr h);
        [PreserveSig] int ContextSensitiveHelp(bool f);
        [PreserveSig] int InsertMenusSB(IntPtr shared, IntPtr widths);
        [PreserveSig] int SetMenuSB(IntPtr shared, IntPtr hole, IntPtr active);
        [PreserveSig] int RemoveMenusSB(IntPtr shared);
        [PreserveSig] int SetStatusTextSB(IntPtr text);
        [PreserveSig] int EnableModelessSB(bool f);
        [PreserveSig] int TranslateAcceleratorSB(IntPtr msg, short id);
        [PreserveSig] int BrowseObject(IntPtr pidl, uint flags);
        [PreserveSig] int GetViewStateStream(int mode, out IntPtr stream);
        [PreserveSig] int GetControlWindow(int id, out IntPtr h);
        [PreserveSig] int SendControlMsg(int id, int msg, IntPtr w, IntPtr l, IntPtr res);
        [PreserveSig] int QueryActiveShellView(out IntPtr view);
        [PreserveSig] int OnViewWindowActive(IntPtr view);
        [PreserveSig] int SetToolbarItems(IntPtr buttons, int n, int flags);
    }
    [ComImport, Guid("B722BCCB-4E68-101B-A2BC-00AA00404770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleCommandTarget
    {
        [PreserveSig] int QueryStatus(IntPtr grp, int n, IntPtr cmds, IntPtr text);
        [PreserveSig] int Exec(ref Guid grp, int id, int opt, IntPtr i, IntPtr o);
    }
}
