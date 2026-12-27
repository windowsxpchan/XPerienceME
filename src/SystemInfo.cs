using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Management;
using System.Text;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Everything Windows knows about this computer, a page at a time. Each page is read in the background when it is opened.</summary>
    internal class SystemInfoWindow : ChromeForm
    {
        // id | title | icon | class | column=property:format ...; one row per object when there are columns, or one row per property when "list" is given
        static readonly string[] pages = {
            "summary|Summary|system", "cpu|Processor|hardware|Win32_Processor|list|Name=Name|Maker=Manufacturer|Description=Description|Speed=MaxClockSpeed:mhz|Speed now=CurrentClockSpeed:mhz|Socket=SocketDesignation|Level 2 cache=L2CacheSize:kb|Data width=DataWidth:bit",
            "board|Motherboard and BIOS|hardware|Win32_BaseBoard,Win32_BIOS|list|Maker=Manufacturer|Product=Product|Name=Name|Version=Version|BIOS version=SMBIOSBIOSVersion|Date=ReleaseDate:date", "memory|Memory|hardware|Win32_PhysicalMemory|Slot=DeviceLocator|Size=Capacity:b|Speed=Speed:mhz|Bank=BankLabel",
            "drives|Drives|drive|Win32_LogicalDisk|Drive=DeviceID|Name=VolumeName|Type=Description|Format=FileSystem|Size=Size:b|Free=FreeSpace:b", "disks|Disks|drive|Win32_DiskDrive|Model=Model|Size=Size:b|Connection=InterfaceType|Partitions=Partitions", "display|Display|display|Win32_VideoController|list|Name=Name|Maker=AdapterCompatibility|Memory=AdapterRAM:b|Mode=VideoModeDescription|Refresh rate=CurrentRefreshRate:hz|Driver=DriverVersion|Driver date=DriverDate:date",
            "sound|Sound|sound|Win32_SoundDevice|Device=Name|Maker=Manufacturer|Status=Status", "network|Network|network|Win32_NetworkAdapterConfiguration WHERE IPEnabled=TRUE|list|Adapter=Description|Address=IPAddress|Subnet mask=IPSubnet|Gateway=DefaultIPGateway|DNS servers=DNSServerSearchOrder|DHCP=DHCPEnabled:yes|DHCP server=DHCPServer|Hardware address=MACAddress",
            "printers|Printers|printers|Win32_Printer|Name=Name|Driver=DriverName|Port=PortName|Default=Default:yes", "usb|USB|drive-usb|Win32_USBController|Device=Name|Maker=Manufacturer|Status=Status", "devices|Devices with a problem|warning|Win32_PnPEntity WHERE ConfigManagerErrorCode<>0|Device=Name|Maker=Manufacturer|Problem=ConfigManagerErrorCode:problem|ID=DeviceID",
            "drivers|Drivers|gear|Win32_SystemDriver|Name=DisplayName|State=State|Starts=StartMode|File=PathName", "services|Services|gear|Win32_Service|Name=DisplayName|State=State|Starts=StartMode|Runs as=StartName|File=PathName", "startup|Startup programs|programs|Win32_StartupCommand|Name=Name|Command=Command|User=User|From=Location", "shares|Shared folders|folder|Win32_Share|Name=Name|Folder=Path|Description=Description", "updates|Installed updates|update|Win32_QuickFixEngineering|Update=HotFixID|Description=Description|Installed=InstalledOn|By=InstalledBy", "environment|Environment variables|text|Win32_Environment|Name=Name|Value=VariableValue|User=UserName" };
        readonly Panel side = new GlassPanel(), top = new GlassPanel(), body = new GlassPanel(); readonly List<ControlPanel.NavItem> nav = new List<ControlPanel.NavItem>(); readonly TextField find = new TextField("Search this page", "search"); readonly ItemView view = new ItemView(); readonly FlatButton save, more; readonly Dictionary<string, List<ViewItem>> known = new Dictionary<string, List<ViewItem>>(); string page = "";

        public SystemInfoWindow()
        {
            Text = "System Information"; SetIcon("system"); Size = new Size(860, 540); MinimumSize = new Size(600, 360); side.Dock = DockStyle.Left; side.Width = 206; side.AutoScroll = true; top.Dock = DockStyle.Top; top.Height = 46; body.Dock = DockStyle.Fill; view.Dock = DockStyle.Fill; view.Mode = ViewMode.Details; view.AllowDrop = false;
            foreach (string s in pages) { string[] f = s.Split('|'); ControlPanel.NavItem n = new ControlPanel.NavItem(f[0], f[1], f[2]); n.Height = 30; n.Click += delegate { Go(n.Id); }; nav.Add(n); } for (int i = nav.Count - 1; i >= 0; i--) side.Controls.Add(nav[i]);
            save = new FlatButton("Save as text...", "save", delegate { Export(); }); more = new FlatButton("", "more", delegate { ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, "Copy this page", "copy", delegate { Clipboard.SetText(Write(page)); }); Ui.Item(m.Items, "Refresh", "refresh", delegate { known.Remove(page); Go(page); }); Ui.Sep(m.Items); Ui.Item(m.Items, "Device Manager", "hardware", delegate { Shell.Start(this, "devmgmt.msc", "", null, null); }); Ui.Item(m.Items, "DirectX diagnostics", "game", delegate { Shell.Start(this, "dxdiag.exe", "", null, null); }); Ui.Item(m.Items, "Windows' own System Information", "open", delegate { WinApps.Original(this, "msinfo32.exe", ""); }); m.Show(more, new Point(more.Width - m.PreferredSize.Width, more.Height + 2)); });
            top.Controls.AddRange(new Control[] { find, save, more }); top.Resize += delegate { int r = top.ClientSize.Width - 6; more.SetBounds(r - 34, 8, 34, 30); save.Location = new Point(more.Left - save.Width - 6, 8); find.SetBounds(6, 8, Math.Max(80, Math.Min(280, save.Left - 14)), 30); }; find.Box.TextChanged += delegate { Fill(); };
            view.ColumnClicked += delegate { Fill(); }; view.MenuWanted += delegate(ViewItem i, Point at) { if (i == null) return; ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, "Copy", "copy", delegate { StringBuilder b = new StringBuilder(); foreach (ViewItem k in view.Selection) b.AppendLine(k.Name + "\t" + string.Join("\t", k.Cols)); Clipboard.SetText(b.ToString()); }); m.Show(at); };
            body.Controls.Add(view); Controls.AddRange(new Control[] { body, top, side }); Ui.Restyle(this); foreach (Control c in new Control[] { side, top, body }) c.BackColor = Theme.Back; Shown += delegate { Native.ForceForeground(Handle); Go("summary"); };
        }
        static string[] Def(string id) { return Array.Find(pages, delegate(string s) { return s.StartsWith(id + "|"); }).Split('|'); }
        static List<string> Columns(string id) { string[] f = Def(id); List<string> l = new List<string>(); if (f.Length < 5 || f[4] == "list") { l.Add("Item"); l.Add("Value"); return l; } for (int i = 4; i < f.Length; i++) l.Add(f[i].Split('=')[0]); return l; }
        void Go(string id)
        {
            page = id; foreach (ControlPanel.NavItem n in nav) { n.On = n.Id == id; n.Invalidate(); } List<string> c = Columns(id); int w = Math.Max(400, view.Width - 30); int[] ws = new int[c.Count]; bool two = c.Count == 2; for (int i = 0; i < ws.Length; i++) ws[i] = two ? (i == 0 ? 170 : w - 170) : i == 0 ? w * 34 / 100 : w * 66 / 100 / (c.Count - 1); view.Columns = c.ToArray(); view.ColWidths = ws; view.SortCol = two ? -1 : 0; view.SortDesc = false; find.Text = "";
            if (known.ContainsKey(id)) { Fill(); return; } view.EmptyText = "Reading..."; view.SetItems(new List<ViewItem>(), false); List<ViewItem> got = null; Net.Work(this, delegate { got = Read(id); }, delegate(string err) { if (err != null) Log.Write("System information, " + id + ": " + err); known[id] = got ?? new List<ViewItem>(); if (page == id) { view.EmptyText = err != null ? "Windows couldn't answer: " + err : id == "devices" ? "Every device is working." : "Nothing to show."; Fill(); } });
        }
        void Fill()
        {
            List<ViewItem> l; if (!known.TryGetValue(page, out l)) return; string q = find.Text.Trim(); l = l.FindAll(delegate(ViewItem i) { return q.Length == 0 || (i.Name + " " + string.Join(" ", i.Cols)).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; }); int c = view.SortCol; bool d = view.SortDesc;
            if (c >= 0) l.Sort(delegate(ViewItem a, ViewItem b) { int r = string.Compare(c == 0 ? a.Name : a.Cols[c - 1], c == 0 ? b.Name : b.Cols[c - 1], StringComparison.CurrentCultureIgnoreCase); return d ? -r : r; }); view.SetItems(l, false);
        }
        static ViewItem Row(string icon, string name, params string[] cols) { ViewItem i = new ViewItem(); i.Name = name; i.Icon = icon; i.Cols = cols; i.CanRename = false; return i; }

        // ---- reading ----
        static string Show(object v, string how)
        {
            if (v == null) return ""; Array a = v as Array; if (a != null) { List<string> l = new List<string>(); foreach (object o in a) l.Add(Convert.ToString(o)); return string.Join(", ", l.ToArray()); } string s = Convert.ToString(v).Trim(); long n; if (s.Length == 0) return "";
            switch (how)
            {
                case "b": return long.TryParse(s, out n) ? Util.FormatSize(n) : s; case "kb": return long.TryParse(s, out n) ? (n == 0 ? "" : Util.FormatSize(n * 1024)) : s; case "mhz": return s == "0" ? "" : s + " MHz"; case "hz": return s == "0" ? "" : s + " Hz"; case "bit": return s + "-bit"; case "yes": return s == "True" ? "Yes" : "No";
                case "date": try { return ManagementDateTimeConverter.ToDateTime(s).ToShortDateString(); } catch (ArgumentException) { return s; }
                case "problem": switch (s) { case "1": return "Not set up"; case "10": return "Can't start"; case "14": return "Needs a restart"; case "18": return "Reinstall its driver"; case "22": return "Turned off"; case "24": return "Not present"; case "28": return "No driver installed"; case "31": return "Not working properly"; default: return "Problem code " + s; }
            }
            return s;
        }
        static IEnumerable<ManagementObject> Ask(string what) { using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT * FROM " + what)) using (ManagementObjectCollection r = q.Get()) foreach (ManagementObject o in r) { yield return o; o.Dispose(); } }
        static object Get(ManagementObject o, string p) { try { return o[p]; } catch (ManagementException) { return null; } } // not every version of Windows has every property
        static List<ViewItem> Read(string id)
        {
            if (id == "summary") return Summary(); string[] f = Def(id); List<ViewItem> l = new List<ViewItem>(); bool list = f[4] == "list"; int n = 0;
            foreach (string cls in f[3].Split(',')) foreach (ManagementObject o in Ask(cls))
            {
                if (list) { if (n++ > 0) l.Add(Row("file", " ", "")); for (int i = 5; i < f.Length; i++) { string[] kv = f[i].Split('='), pf = kv[1].Split(':'); string v = Show(Get(o, pf[0]), pf.Length > 1 ? pf[1] : ""); if (v.Length > 0) l.Add(Row(f[2], kv[0], v)); } }
                else { List<string> v = new List<string>(); for (int i = 4; i < f.Length; i++) { string[] pf = f[i].Split('=')[1].Split(':'); v.Add(Show(Get(o, pf[0]), pf.Length > 1 ? pf[1] : "")); } string name = v[0]; v.RemoveAt(0); if (name.Length > 0) l.Add(Row(f[2], name, v.ToArray())); }
            }
            return l;
        }
        static List<ViewItem> Summary()
        {
            List<ViewItem> l = new List<ViewItem>(); foreach (ManagementObject o in Ask("Win32_OperatingSystem"))
            {
                l.Add(Row("system", "Windows", Show(Get(o, "Caption"), ""))); l.Add(Row("system", "Version", Show(Get(o, "Version"), "") + " " + Show(Get(o, "CSDVersion"), ""))); l.Add(Row("clock", "Installed", Show(Get(o, "InstallDate"), "date"))); try { l.Add(Row("clock", "Started", ManagementDateTimeConverter.ToDateTime(Show(Get(o, "LastBootUpTime"), "")).ToString("g"))); } catch (ArgumentException) { }
                l.Add(Row("folder", "Windows folder", Show(Get(o, "WindowsDirectory"), ""))); l.Add(Row("hardware", "Memory", Show(Get(o, "TotalVisibleMemorySize"), "kb") + ", " + Show(Get(o, "FreePhysicalMemory"), "kb") + " free")); l.Add(Row("hardware", "With page file", Show(Get(o, "TotalVirtualMemorySize"), "kb") + ", " + Show(Get(o, "FreeVirtualMemory"), "kb") + " free"));
            }
            foreach (ManagementObject o in Ask("Win32_ComputerSystem")) { l.Add(Row("computer", "Computer name", Show(Get(o, "Name"), ""))); l.Add(Row("computer", "Maker and model", (Show(Get(o, "Manufacturer"), "") + " " + Show(Get(o, "Model"), "")).Trim())); l.Add(Row("network", "Workgroup or domain", Show(Get(o, "Domain"), ""))); l.Add(Row("user", "Signed in", Environment.UserName)); }
            foreach (ManagementObject o in Ask("Win32_Processor")) l.Add(Row("hardware", "Processor", Show(Get(o, "Name"), "") + ", " + Show(Get(o, "MaxClockSpeed"), "mhz"))); foreach (ManagementObject o in Ask("Win32_BIOS")) l.Add(Row("hardware", "BIOS", Show(Get(o, "Manufacturer"), "") + " " + Show(Get(o, "SMBIOSBIOSVersion"), "")));
            foreach (ManagementObject o in Ask("Win32_VideoController")) l.Add(Row("display", "Display", Show(Get(o, "Name"), ""))); l.Add(Row("region", "Time zone", TimeZone.CurrentTimeZone.StandardName)); l.Add(Row("gear", ".NET and shell", Environment.Version + ", XPerienceME " + Application.ProductVersion)); return l;
        }

        // ---- saving ----
        string Write(string id) { List<ViewItem> l; StringBuilder b = new StringBuilder(); b.AppendLine("[" + Def(id)[1] + "]").AppendLine(); if (known.TryGetValue(id, out l)) { List<string> c = Columns(id); if (c.Count > 2) b.AppendLine(string.Join("\t", c.ToArray())); foreach (ViewItem i in l) b.AppendLine((i.Name + "\t" + string.Join("\t", i.Cols)).Trim()); } return b.AppendLine().ToString(); }
        void Export()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Text file (*.txt)|*.txt"; d.FileName = "System information.txt"; if (d.ShowDialog(this) != DialogResult.OK) return; string f = d.FileName; save.Enabled = false; save.Text = "Reading..."; Dictionary<string, List<ViewItem>> got = new Dictionary<string, List<ViewItem>>(); List<string> todo = new List<string>(); foreach (string s in pages) { string id = s.Split('|')[0]; if (!known.ContainsKey(id)) todo.Add(id); }
                Net.Work(this, delegate { foreach (string id in todo) try { got[id] = Read(id); } catch (ManagementException e) { Log.Write("System information, " + id + ": " + e.Message); } }, delegate(string err) { foreach (KeyValuePair<string, List<ViewItem>> k in got) known[k.Key] = k.Value; StringBuilder b = new StringBuilder(); foreach (string s in pages) b.Append(Write(s.Split('|')[0])); save.Enabled = true; save.Text = "Save as text..."; try { File.WriteAllText(f, b.ToString(), new UTF8Encoding(true)); } catch (IOException e) { Msg.Show(this, "Couldn't save", e.Message, "error"); } catch (UnauthorizedAccessException e) { Msg.Show(this, "Couldn't save", e.Message, "error"); } });
            }
        }
    }
}
