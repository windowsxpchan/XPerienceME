using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>
    /// Vector icon set, drawn in code so it is crisp at every size. Any icon can be replaced by dropping
    /// name.png into the Icons folder beside XPerienceME.exe or in the user's XPerienceME data folder.
    /// Drawing language (';' separated): F fill, G top,bottom gradient, B the same but diagonal, S colour,width stroke, '-' clears, '*' is the tint colour.
    /// Shapes: R x y w h radius | O cx cy r | E x y w h | P polygon | L polyline | C bezier | A arc | D pie.
    /// </summary>
    internal static class Ico
    {
        static readonly Dictionary<string, string> color = new Dictionary<string, string>();   // 48 x 48
        static readonly Dictionary<string, string> glyph = new Dictionary<string, string>();   // 24 x 24
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly object gate = new object();


        static Ico()
        {
            IconArt.Draw(color);

            // Tray
            glyph["wired"] = "R 3.5 4.5 17 11.5 1.5;L 8 20 16 20;L 12 16.5 12 20;L 7.5 10 10 10;L 14 10 16.5 10";
            glyph["usb"] = "R 8 9.5 8 11 1.8;R 9.5 3.5 5 6 .5;L 12 13 12 16";
            glyph["shield"] = "P 12 3 19.5 6 19 13 16 17.8 12 21 8 17.8 5 13 4.5 6";
            glyph["bell"] = "C 5 17 8 14 5 5 12 4.5;C 12 4.5 19 5 16 14 19 17;L 5 17 19 17;L 10.5 20 13.5 20";
            glyph["chat"] = "L 5 5 19 5 19 15.5 11 15.5 7 19.5 7 15.5 5 15.5 5 5";
            glyph["play"] = "S-;F*;P 7 4.5 19 12 7 19.5";
            glyph["stop"] = "S-;F*;R 6 6 12 12 1.5";
            glyph["chart"] = "L 3.5 13 8 13 10.5 5 14 19 16.5 11 20.5 11";
            glyph["undo"] = "L 9 5 4.5 9.5 9 14;L 4.5 9.5 14 9.5;A 9 9.5 10.5 9.5 -90 180;L 14 19 9 19";
            glyph["key"] = "O 8 15.5 4;L 11 12.5 19 4.5;L 16 7.5 19 10.5";
            glyph["print"] = "L 7 8 7 4 17 4 17 8;R 4 8 16 8 1.5;R 7 13.5 10 6.5 .5";
            glyph["star"] = "L 12 3.5 14.6 9 20.5 9.8 16.2 13.9 17.3 19.8 12 17 6.7 19.8 7.8 13.9 3.5 9.8 9.4 9 12 3.5";
            glyph["starred"] = "F *; P 12 3 14.7 8.8 21 9.6 16.4 14 17.6 20.3 12 17.2 6.4 20.3 7.6 14 3 9.6 9.3 8.8";
            glyph["back"] = "L 11 5 4 12 11 19;L 4 12 20 12";
            glyph["forward"] = "L 13 5 20 12 13 19;L 20 12 4 12";
            glyph["up"] = "L 5 11 12 4 19 11;L 12 4 12 20";
            glyph["refresh"] = "A 4.5 4.5 15 15 -40 300;L 20 3.5 19 9 13.6 8";
            glyph["close"] = "L 6 6 18 18;L 18 6 6 18";
            glyph["min"] = "L 5 13 19 13";
            glyph["max"] = "R 5.5 5.5 13 13 1";
            glyph["restore"] = "R 4.5 8.5 11 11 1;L 8.5 8 8.5 4.5 19.5 4.5 19.5 15.5 16 15.5";
            glyph["down"] = "L 5 9 12 16 19 9";
            glyph["right"] = "L 9 5 16 12 9 19";
            glyph["left"] = "L 15 5 8 12 15 19";
            glyph["uparrow"] = "L 5 15 12 8 19 15";
            glyph["search"] = "O 10 10 6;L 14.6 14.6 20 20";
            glyph["note"] = "L 4 4 20 4 20 14 14 20 4 20 4 4;L 20 14 14 14 14 20;L 8 9 16 9";
            glyph["gear"] = "O 12 12 3;O 12 12 6.6;L 12 2.8 12 5.4;L 12 18.6 12 21.2;L 2.8 12 5.4 12;L 18.6 12 21.2 12;L 5.5 5.5 7.3 7.3;L 16.7 16.7 18.5 18.5;L 5.5 18.5 7.3 16.7;L 16.7 7.3 18.5 5.5";
            glyph["power"] = "A 4.5 5 15 15 -50 280;L 12 3 12 11";
            glyph["restart"] = "A 4.5 4.5 15 15 -40 300;L 20 3.5 19 9 13.6 8;S-;F*;O 12 12 2.4";
            glyph["sleep"] = "C 14 4 5 4 3 17 13 20;C 13 20 17 21 20 18 20.5 15.5;C 20.5 15.5 13 17 10 10 14 4";
            glyph["lock"] = "R 5 11 14 9 2;A 8 4 8 13 180 180;L 12 15 12 16.5";
            glyph["unlock"] = "R 5 11 14 9 2;A 8 3 8 13 180 150;L 12 15 12 16.5";
            glyph["widgets"] = "R 4 4 7 9 1.5;R 13 4 7 5 1.5;R 4 15 7 5 1.5;R 13 11 7 9 1.5";
            glyph["logoff"] = "L 13 4 5 4 5 20 13 20;L 10 12 21 12;L 17 8 21 12 17 16";
            glyph["switch"] = "O 8 8 3;A 3 13 10 10 180 180;L 14 9 21 9;L 18.4 6 21 9 18.4 12;L 21 16 14 16;L 16.6 13 14 16 16.6 19";
            glyph["menu"] = "L 4 7 20 7;L 4 12 20 12;L 4 17 20 17";
            glyph["more"] = "S-;F*;O 5 12 1.7;O 12 12 1.7;O 19 12 1.7";
            glyph["cut"] = "O 6.5 18 2.6;O 17.5 18 2.6;L 8 16 17 4;L 16 16 7 4";
            glyph["copy"] = "R 8.5 8.5 11 11 1.5;L 5 15 4.5 15 4.5 4.5 15 4.5 15 5";
            glyph["paste"] = "R 5 5 14 15.5 1.5;S*,3.4;L 9.5 5 14.5 5;S*,1.7;L 9 11 15 11;L 9 15 15 15";
            glyph["delete"] = "L 4 7 20 7;L 6.5 7 7.5 20 16.5 20 17.5 7;L 9 6.5 9 4 15 4 15 6.5;L 10.4 10.5 10.7 16.5;L 13.6 10.5 13.3 16.5";
            glyph["rename"] = "L 5 19 6 15 16 5 19 8 9 18 5 19";
            glyph["newfolder"] = "L 13 19 4 19 4 5 9.5 5 11.5 7.5 20 7.5 20 12;L 18 14.5 18 21.5;L 14.5 18 21.5 18";
            glyph["grid"] = "R 4.5 4.5 6 6 1;R 13.5 4.5 6 6 1;R 4.5 13.5 6 6 1;R 13.5 13.5 6 6 1";
            glyph["details"] = "L 4 6 6 6;L 9 6 20 6;L 4 12 6 12;L 9 12 20 12;L 4 18 6 18;L 9 18 20 18";
            glyph["tree"] = "L 5 4 5 18 10 18;L 5 9 10 9;R 11 6.5 8 5 1;R 11 15.5 8 5 1";
            glyph["volume"] = "P 4 9.5 7.5 9.5 12 5.5 12 18.5 7.5 14.5 4 14.5;A 10.5 8 7 8 -50 100;A 9 5 12 14 -50 100";
            glyph["mute"] = "P 4 9.5 7.5 9.5 12 5.5 12 18.5 7.5 14.5 4 14.5;L 15.5 9.5 20.5 14.5;L 20.5 9.5 15.5 14.5";
            glyph["unpin"] = "L 8.5 4 15.5 4;L 9.5 4 9 11 6.5 14 17.5 14 15 11 14.5 4;L 12 14 12 20.5;L 4 4 20 20";
            glyph["pin"] = "L 8.5 4 15.5 4;L 9.5 4 9 11 6.5 14 17.5 14 15 11 14.5 4;L 12 14 12 20.5";
            glyph["check"] = "L 5 12.5 10 17.5 19 7";
            glyph["home"] = "L 3.5 12 12 4 20.5 12;L 6 10 6 20 18 20 18 10";
            glyph["desktop"] = "R 3.5 5 17 11.5 1.5;L 8 20 16 20;L 12 16.5 12 20";
            glyph["user"] = "O 12 8 4;A 4.5 14 15 15 180 180";
            glyph["add"] = "L 12 5 12 19;L 5 12 19 12";
            glyph["save"] = "R 4.5 5 15 14 2;L 12 8 12 15.5;L 8.5 12.5 12 16 15.5 12.5";
            glyph["shortcut"] = "S*,2.6;L 6 18 17 7;L 8 6 18 6 18 16";
            glyph["props"] = "O 12 12 8;L 12 11 12 16;S-;F*;O 12 7.8 1.2";
            glyph["open"] = "R 4.5 6 15 13 1.5;L 4.5 10 19.5 10";
            glyph["eject"] = "P 5 13 12 5 19 13;L 5 18 19 18";
            glyph["tiles"] = "S-;F*;R 3 3 8.2 8.2 2;R 12.8 3 8.2 8.2 2;R 3 12.8 8.2 8.2 2;R 12.8 12.8 8.2 8.2 2";
            glyph["orb"] = "S-;F*;P 3 6.2 10.8 5 10.8 11.4 3 11.6;P 12.2 4.8 21 3.4 21 11.2 12.2 11.4;P 3 12.8 10.8 12.8 10.8 19.2 3 18;P 12.2 12.8 21 12.9 21 20.8 12.2 19.4";
        }

        public static IEnumerable<string> Names() { foreach (string k in color.Keys) yield return k; }
        public static bool Has(string n) { return color.ContainsKey(n); }

        /// <summary>Full-colour icon. The bitmap is shared, so callers must not dispose it.</summary>
        public static Bitmap Get(string name, int size)
        {
            string key = name + "@" + size + (name == "logo" ? Brand.Key : ""); Bitmap b;
            lock (gate)
            {
                if (cache.TryGetValue(key, out b)) return b;
                b = Custom(name, size);
                if (b == null && name == "logo") b = Brand.Logo(size);
                if (b == null) { string d; b = Render(color.TryGetValue(name, out d) ? d : color["file"], size, 48, Color.Black, false); }
                cache[key] = b; return b;
            }
        }
        public static Bitmap Glyph(string name, int size, Color c)
        {
            string key = "g:" + name + "@" + size + c.ToArgb(); Bitmap b;
            lock (gate)
            {
                if (cache.TryGetValue(key, out b)) return b;
                string d; b = Render(glyph.TryGetValue(name, out d) ? d : glyph["more"], size, 24, c, true);
                cache[key] = b; return b;
            }
        }
        public static void DrawGlyph(Graphics g, string name, Rectangle r, int size, Color c)
        {
            g.DrawImageUnscaled(Glyph(name, size, c), r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2);
        }
        static Bitmap Custom(string name, int size)
        {
            foreach (string dir in new string[] { Path.Combine(Settings.Dir, "Icons"), Path.Combine(Application.StartupPath, "Icons") })
            {
                string f = Path.Combine(dir, name + ".png");
                if (!File.Exists(f)) continue;
                try { using (Image i = Image.FromFile(f)) return Resize(i, size, size); }
                catch (OutOfMemoryException) { Log.Write("Unreadable icon " + f); } // GDI+ reports bad images this way
            }
            return null;
        }
        public static Bitmap Resize(Image i, int w, int h)
        {
            Bitmap b = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(i, new Rectangle(0, 0, w, h), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel);
            }
            return b;
        }

        static Bitmap Render(string d, int size, int grid, Color tint, bool isGlyph)
        {
            Bitmap b = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / (float)grid, size / (float)grid);
                Color f1 = Color.Empty, f2 = Color.Empty, sc = isGlyph ? tint : Color.Empty; float sw = isGlyph ? 1.7f : 1, turn = 90f;
                foreach (string raw in d.Split(';'))
                {
                    string c = raw.Trim(); if (c.Length == 0) continue;
                    string rest = c.Substring(1).Trim();
                    switch (c[0])
                    {
                        case 'F': f1 = f2 = Col(rest, tint); turn = 90f; continue;
                        case 'G': case 'B': turn = c[0] == 'B' ? 50f : 90f; f1 = Col(rest.Split(',')[0], tint); f2 = Col(rest.Split(',')[1], tint); continue;
                        case 'S': string[] s = rest.Split(','); sc = Col(s[0], tint); if (s.Length > 1) sw = Num(s[1]); continue;
                    }
                    string[] a = rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); float[] v = new float[a.Length];
                    for (int i = 0; i < v.Length; i++) v[i] = Num(a[i]);
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        bool open = false;
                        switch (c[0])
                        {
                            case 'R': p.AddPath(Theme.Round(new RectangleF(v[0], v[1], v[2], v[3]), v[4]), false); break;
                            case 'O': p.AddEllipse(v[0] - v[2], v[1] - v[2], v[2] * 2, v[2] * 2); break;
                            case 'E': p.AddEllipse(v[0], v[1], v[2], v[3]); break;
                            case 'P': p.AddPolygon(Pts(v)); break;
                            case 'L': p.AddLines(Pts(v)); open = true; break;
                            case 'C': p.AddBezier(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7]); open = true; break;
                            case 'A': p.AddArc(v[0], v[1], v[2], v[3], v[4], v[5]); open = true; break;
                            case 'D': p.AddPie(v[0], v[1], v[2], v[3], v[4], v[5]); break;
                        }
                        if (!open && !f1.IsEmpty)
                        {
                            RectangleF bb = p.GetBounds(); bb.Inflate(0.5f, 0.5f);
                            using (LinearGradientBrush br = new LinearGradientBrush(bb, f1, f2, turn)) g.FillPath(br, p);
                        }
                        if (!sc.IsEmpty)
                            using (Pen pen = new Pen(sc, sw)) { pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
                    }
                }
            }
            return b;
        }
        static PointF[] Pts(float[] v) { PointF[] p = new PointF[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(v[i * 2], v[i * 2 + 1]); return p; }
        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        static Color Col(string s, Color tint) { s = s.Trim(); return s == "-" ? Color.Empty : s == "*" ? tint : s.Length == 9 ? Color.FromArgb(int.Parse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture)) : ColorTranslator.FromHtml(s); }

        // ---- choosing an icon for a file ------------------------------------------------

        static readonly Dictionary<string, string> byExt = BuildExt();
        static Dictionary<string, string> BuildExt()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] defs = {
                "text:txt log ini inf cfg md nfo diz csv", "word:doc docx rtf wri odt dot", "sheet:xls xlsx ods xlt", "slides:ppt pptx pps odp", "pdf:pdf",
                "image:jpg jpeg png gif bmp tif tiff webp dib emf wmf", "audio:mp3 wav wma ogg flac mid midi m4a aac cda", "video:avi wmv mpg mpeg mp4 mkv mov asf flv m4v",
                "archive:zip rar 7z cab tar gz bz2 iso", "code:cs c cpp h js vbs py java php xml json css reg ps1 sql", "web:htm html mht url_",
                "gear:dll sys ocx drv vxd dat bin db manifest cat inf_ cpl", "setup:msi msp", "script:bat cmd", "help-file:chm hlp", "font:ttf ttc otf fon" };
            foreach (string s in defs) { string[] kv = s.Split(':'); foreach (string e in kv[1].Split(' ')) m["." + e] = kv[0]; }
            return m;
        }
        public static IEnumerable<KeyValuePair<string, string>> Types { get { return byExt; } }
        public static string ForExtension(string ext) { string v; return byExt.TryGetValue(ext, out v) ? v : null; }

        public static string ForDrive(string root)
        {
            try
            {
                switch (new DriveInfo(root).DriveType)
                {
                    case DriveType.CDRom: return "drive-cd";
                    case DriveType.Network: return "drive-net";
                    case DriveType.Removable: return root.ToUpperInvariant()[0] <= 'B' ? "floppy" : "drive-usb";
                }
                string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
                return sys.Length > 0 && char.ToUpperInvariant(sys[0]) == char.ToUpperInvariant(root[0]) ? "drive-system" : "drive";
            }
            catch (ArgumentException) { return "drive-net"; }
        }
        /// <summary>Name of a drawn icon for this path, or null when the shell's own icon should be used.</summary>
        public static string ForPath(string path, bool isDir)
        {
            if (!Settings.ModernIcons) return null;
            if (isDir)
            {
                if (path.Length <= 3) return ForDrive(path);
                string p = path.TrimEnd('\\');
                if (Util.Same(p, Places.Documents)) return "documents";
                if (Util.Same(p, Places.Pictures) || Util.Same(p, Places.CommonPictures)) return "pictures";
                if (Util.Same(p, Places.Music) || Util.Same(p, Places.CommonMusic)) return "music";
                if (Util.Same(p, Places.Videos)) return "videos";
                if (Util.Same(p, Places.DesktopDir)) return "desktop";
                if (Util.Same(p, Places.Fonts)) return "fonts";
                return "folder";
            }
            string ext = Path.GetExtension(path), own = IconArt.ForProgram(path); if (own != null) return own;
            if (ext.Length == 0) return "file";
            if (Util.Same(ext, ".lnk")) return ForLink(path);
            return ForExtension(ext);
        }

        static readonly Dictionary<string, string> links = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The drawn icon for what a shortcut opens, or null when it should show its own.</summary>
        static string ForLink(string f)
        {
            string v; lock (links) if (links.TryGetValue(f, out v)) return v;
            string t = Shell.LinkTarget(f); v = null;
            if (t.Length > 0) { if (Util.Same(t, Shell.Exe)) v = Pins.Icon(f); else { string n = Path.GetFileName(t).ToLowerInvariant(), a = n == "rundll32.exe" || n == "control.exe" || n == "mmc.exe" ? Shell.LinkArgs(f) : ""; if (a.Length > 0) foreach (string w in a.Split(' ', ',')) { v = IconArt.ForProgram(w.Trim('"')); if (v != null) break; } if (v == null && n != "rundll32.exe") v = IconArt.ForProgram(t); if (v == null && Util.Same(Path.GetExtension(t), ".msc")) v = "admin"; } }
            lock (links) { if (links.Count > 2000) links.Clear(); links[f] = v; } return v;
        }

        public static Image FromHandle(IntPtr h, bool destroy)

        {
            if (h == IntPtr.Zero) return null;
            try { using (Icon i = Icon.FromHandle(h)) return i.ToBitmap(); }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            finally { if (destroy) Native.DestroyIcon(h); }
        }
        public static Image ShellIcon(string path, IntPtr pidl, int size)
        {
            Native.SHFILEINFO fi = new Native.SHFILEINFO(); int cb = Marshal.SizeOf(typeof(Native.SHFILEINFO));
            // Image lists give the icon without the big XP shortcut arrow; ItemView adds a small one.
            {
                uint fl = 0x4000; // SHGFI_SYSICONINDEX
                IntPtr ok = pidl != IntPtr.Zero ? Native.SHGetFileInfoPidl(pidl, 0, ref fi, cb, fl | 8) : Native.SHGetFileInfo(path, 0, ref fi, cb, fl);
                Guid iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); IntPtr list;
                if (ok != IntPtr.Zero && Native.SHGetImageList(size > 32 ? 2 : size > 16 ? 0 : 1, ref iid, out list) == 0)
                {
                    Image i = FromHandle(Native.ImageList_GetIcon(list, fi.iIcon, 1), true);
                    if (i != null) return i;
                }
            }
            uint f = 0x100u | (size <= 16 ? 1u : 0u);
            if (pidl != IntPtr.Zero) Native.SHGetFileInfoPidl(pidl, 0, ref fi, cb, f | 8); else Native.SHGetFileInfo(path, 0, ref fi, cb, f);
            return FromHandle(fi.hIcon, true);
        }
    }

    internal delegate void ImageReady(Image i);

    /// <summary>One background STA thread that extracts shell icons and thumbnails, newest request first.</summary>
    internal static class IconLoader
    {
        class Job { public string Path; public bool Dir, Thumb; public int Size; public Control Target; public ImageReady Done; }
        static readonly LinkedList<Job> jobs = new LinkedList<Job>();
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        static Thread worker;

        /// <summary>Returns an icon at once when one is drawn or cached; otherwise queues it and returns a placeholder.</summary>
        public static Image Request(string path, bool dir, int size, bool thumb, Control target, ImageReady done)
        {
            string name = Ico.ForPath(path, dir);
            bool wantThumb = thumb && !dir && size >= 48 && Ico.ForExtension(Path.GetExtension(path)) == "image";
            if (name != null && !wantThumb) return Ico.Get(name, size);
            string key = path + "|" + size; Image img;
            lock (jobs)
            {
                if (!wantThumb && cache.TryGetValue(key, out img)) return img;
                Job j = new Job(); j.Path = path; j.Dir = dir; j.Size = size; j.Thumb = wantThumb; j.Target = target; j.Done = done;
                jobs.AddFirst(j);
                if (worker == null) { worker = new Thread(Run); worker.IsBackground = true; worker.SetApartmentState(ApartmentState.STA); worker.Priority = ThreadPriority.BelowNormal; worker.Start(); }
                System.Threading.Monitor.Pulse(jobs);
            }
            return Ico.Get(name != null ? name : dir ? "folder" : "file", size);
        }
        static void Run()
        {
            while (true)
            {
                Job j;
                lock (jobs) { while (jobs.Count == 0) System.Threading.Monitor.Wait(jobs); j = jobs.First.Value; jobs.RemoveFirst(); }
                if (j.Target.IsDisposed) continue;
                Image img = null;
                try
                {
                    if (j.Thumb) img = Thumbnail(j.Path, j.Size);
                    if (img == null && !j.Thumb)
                    {
                        img = Ico.ShellIcon(j.Path, IntPtr.Zero, j.Size);
                        if (img != null) lock (jobs) { if (cache.Count > 1500) cache.Clear(); cache[j.Path + "|" + j.Size] = img; }
                    }
                    if (img != null && j.Target.IsHandleCreated) j.Target.BeginInvoke(j.Done, img);
                }
                catch (InvalidOperationException) { } // target closed between the check and BeginInvoke
                catch (Exception e) { Log.Error("IconLoader " + j.Path, e); } // a bad file must not stop later icons
            }
        }
        static Image Thumbnail(string path, int size)
        {
            try
            {
                if (new FileInfo(path).Length > 40 * 1024 * 1024) return null;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image i = Image.FromStream(fs, false, false))
                {
                    double k = Math.Min((size - 2) / (double)i.Width, (size - 2) / (double)i.Height); if (k > 1) k = 1;
                    int w = Math.Max(1, (int)(i.Width * k)), h = Math.Max(1, (int)(i.Height * k));
                    Bitmap b = new Bitmap(size, size);
                    using (Bitmap s = Ico.Resize(i, w, h)) using (Graphics g = Graphics.FromImage(b)) g.DrawImage(s, (size - w) / 2, (size - h) / 2, w, h);
                    return b;
                }
            }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
