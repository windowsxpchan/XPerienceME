using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>The panel behind the weather button: a column or two of cards.</summary>
    internal class WidgetsFlyout : Flyout
    {
        class Hit { public Rectangle R; public MethodInvoker Go; }
        class Card { public string Kind; public Rectangle R; }
        public static readonly string[] Kinds = { "Weather|Weather|Now, the next hours and five days", "News|News|Headlines from a source you choose", "PC|This computer|Processor, memory and disk", "Calendar|Calendar|This month and your next events", "Photos|Photos|A picture from My Pictures" };
        const int Col = 324, Gap = 12, Head = 62; readonly List<Card> cards = new List<Card>(); readonly List<Hit> hits = new List<Hit>(); Hit hot, down; int scroll, content, grab = -1; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); readonly MethodInvoker weather;
        long idle, busy; int cpu = -1; Bitmap photo; string photoFile = ""; bool photoLooked; readonly Font big = new Font(Theme.Font.FontFamily, 30f);

        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        public WidgetsFlyout()
        {
            Text = "Widgets"; Rectangle w = Screen.PrimaryScreen.WorkingArea; int cols = w.Width >= Col * 2 + Gap * 3 + 40 ? 2 : 1; Width = Col * cols + Gap * (cols + 1) + 8; Arrange(cols); Height = Math.Min(w.Height - 12, Head + content + Gap);
            FlatButton s = new FlatButton("", "gear", delegate { Close(); Shell.Tool("/control widgets"); }), r = new FlatButton("", "refresh", delegate { Weather.Check(true); News.Check(this, true, Invalidate); NextPhoto(); Invalidate(); }); s.Quiet = r.Quiet = true; s.SetBounds(Width - 48, 14, 34, 34); r.SetBounds(Width - 86, 14, 34, 34); Controls.Add(r); Controls.Add(s); ToolTip tip = new ToolTip(); tip.SetToolTip(s, "Widget settings"); tip.SetToolTip(r, "Refresh"); Disposed += delegate { tip.Dispose(); };
            weather = delegate { if (!IsDisposed) Invalidate(); }; Weather.Changed += weather; Sample(); t.Interval = 1500; t.Tick += delegate { Sample(); foreach (Card c in cards) if (c.Kind == "PC") Invalidate(Moved(c.R)); }; t.Start();
            Load += delegate { Weather.Check(false); if (Shows("News")) News.Check(this, false, Invalidate); if (Shows("Photos")) NextPhoto(); };
        }
        protected override void Dispose(bool d) { if (d) { Weather.Changed -= weather; t.Dispose(); big.Dispose(); if (photo != null) photo.Dispose(); photo = null; } base.Dispose(d); }
        static bool Shows(string k) { return Settings.List(Settings.Widgets).Contains(k); }
        void Arrange(int cols)
        {
            int[] y = new int[cols]; cards.Clear();
            foreach (string k in Settings.List(Settings.Widgets)) { int h = k == "Weather" ? Weather.Chosen ? 296 : 132 : k == "News" ? Settings.NewsFeed.Length > 0 ? 390 : 72 + News.Sources.Length * 32 : k == "PC" ? 156 : k == "Calendar" ? 292 : k == "Photos" ? 210 : 0; if (h == 0) continue; int c = 0; for (int i = 1; i < cols; i++) if (y[i] < y[c]) c = i; Card n = new Card(); n.Kind = k; n.R = new Rectangle(Gap + c * (Col + Gap), Head + y[c], Col, h); y[c] += h + Gap; cards.Add(n); }
            content = 0; foreach (int v in y) content = Math.Max(content, v); if (cards.Count == 0) content = 120;
        }
        void Again() { Arrange(Width > Col * 2 ? 2 : 1); Scrolled(scroll); Invalidate(); }

        // ---- scrolling ----
        int Room { get { return Height - Head - 6; } }
        Rectangle Moved(Rectangle r) { r.Y -= scroll; return r; }
        void Scrolled(int v) { v = Util.Clamp(v, 0, Math.Max(0, content - Room)); if (v != scroll) { scroll = v; hot = null; Invalidate(); } }
        Rectangle Thumb { get { if (content <= Room) return Rectangle.Empty; int h = Math.Max(36, Room * Room / content); return new Rectangle(Width - 9, Head + (Room - h) * scroll / (content - Room), 5, h); } }
        protected override void OnMouseWheel(MouseEventArgs e) { Scrolled(scroll - Math.Sign(e.Delta) * 90); base.OnMouseWheel(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Down) Scrolled(scroll + 60); else if (e.KeyCode == Keys.Up) Scrolled(scroll - 60); else if (e.KeyCode == Keys.PageDown) Scrolled(scroll + Room); else if (e.KeyCode == Keys.PageUp) Scrolled(scroll - Room); base.OnKeyDown(e); }
        Hit At(Point p) { return p.Y < Head || p.Y > Height - 6 ? null : hits.Find(delegate(Hit h) { return h.R.Contains(p); }); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Rectangle b = Thumb; if (grab >= 0 && !b.IsEmpty) { Scrolled((e.Y - grab - Head) * (content - Room) / Math.Max(1, Room - b.Height)); return; }
            Hit h = At(e.Location); if ((h == null) != (hot == null) || h != null && h.R != hot.R) { hot = h; Cursor = h == null ? Cursors.Default : Cursors.Hand; Invalidate(); } base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { if (hot != null) { hot = null; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Rectangle b = Thumb; if (e.Button == MouseButtons.Left && !b.IsEmpty && e.X >= b.X - 4 && b.Top <= e.Y && e.Y < b.Bottom) grab = e.Y - b.Y; else if (e.Button == MouseButtons.Left) down = At(e.Location); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { grab = -1; Hit h = At(e.Location), d = down; down = null; if (h != null && d != null && h.R == d.R) h.Go(); base.OnMouseUp(e); }

        // ---- what the cards show ----
        void Sample()
        {
            long i, k, u; if (!GetSystemTimes(out i, out k, out u)) return; long all = k + u; if (busy != 0 && all > busy) cpu = Util.Clamp((int)(100 - (i - idle) * 100 / (all - busy)), 0, 100); idle = i; busy = all;
        }
        static readonly Random dice = new Random();
        void NextPhoto()
        {
            if (Glass.Offline) return; Bitmap b = null; string f = "", last = photoFile;
            Net.Work(this, delegate
            {
                List<string> l = new List<string>(); foreach (string d in new string[] { Places.Pictures, Places.CommonPictures }) Look(d, l, 0); if (l.Count > 1) l.Remove(last); if (l.Count == 0) return; f = l[dice.Next(l.Count)];
                try { using (Image i = Image.FromFile(f)) { b = new Bitmap(Col, 210); float k = Math.Max(Col / (float)i.Width, 210f / i.Height); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(i, (Col - i.Width * k) / 2, (210 - i.Height * k) / 2, i.Width * k, i.Height * k); } } } catch (OutOfMemoryException) { b = null; } // GDI+ says this about damaged pictures
            }, delegate { photoLooked = true; if (b != null) { if (photo != null) photo.Dispose(); photo = b; photoFile = f; } Invalidate(); });
        }
        static void Look(string dir, List<string> l, int deep)
        {
            if (dir.Length == 0 || deep > 3 || l.Count > 400 || !Directory.Exists(dir)) return; try { foreach (string f in Directory.GetFiles(dir)) if (Ico.ForExtension(Path.GetExtension(f)) == "image") l.Add(f); foreach (string d in Directory.GetDirectories(dir)) Look(d, l, deep + 1); } catch (UnauthorizedAccessException) { } catch (IOException) { }
        }

        // ---- painting ----
        void Spot(Graphics g, Rectangle r, MethodInvoker go, bool show) { Hit h = new Hit(); h.R = r; h.Go = go; hits.Add(h); if (show && hot != null && hot.R == r) Theme.Fill(g, Theme.Hover, r, Theme.Radius(6)); }
        void Button(Graphics g, string s, int x, int y, MethodInvoker go) { Rectangle r = new Rectangle(x, y, TextRenderer.MeasureText(s, Theme.Font).Width + 22, 30); Theme.Fill(g, (Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .5) : Theme.Accent), r, Theme.Radius(6)); Hit h = new Hit(); h.R = r; h.Go = go; hits.Add(h); Theme.Draw(g, s, Theme.Font, r, Theme.OnAccent, Theme.Center); }
        static string Greeting { get { int h = DateTime.Now.Hour; return h < 5 ? "Good night" : h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening"; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; hits.Clear(); Theme.Draw(g, Greeting, Theme.Title, new Rectangle(18, 10, 300, 24), Theme.Text, Theme.Left); Theme.Draw(g, DateTime.Now.ToString("D"), Theme.Font, new Rectangle(18, 34, 380, 20), Theme.Sub, Theme.Left);
            Rectangle room = new Rectangle(0, Head, Width, Room); g.SetClip(room, CombineMode.Intersect); Theme.ClipText = true;
            try
            {
                foreach (Card c in cards)
                {
                    Rectangle r = Moved(c.R); if (r.Bottom < Head || r.Y > Height) continue; int rad = Theme.Radius(9); if (c.Kind != "Photos" || photo == null) { Theme.Fill(g, Theme.Card, r, rad); Theme.Stroke(g, Theme.CardLine, r, rad); }
                    switch (c.Kind) { case "Weather": PaintWeather(g, r); break; case "News": PaintNews(g, r); break; case "PC": PaintPc(g, r); break; case "Calendar": PaintMonth(g, r); break; case "Photos": PaintPhoto(g, r, rad); break; }
                }
                if (cards.Count == 0) Button(g, "Choose widgets", 18, Head + 20, delegate { Close(); Shell.Tool("/control widgets"); });
            }
            finally { Theme.ClipText = false; g.ResetClip(); }
            Rectangle b = Thumb; if (!b.IsEmpty) Theme.Fill(g, Theme.Mix(Theme.Back, Theme.Sub, .6), b, 2); base.OnPaint(e);
        }
        void PaintWeather(Graphics g, Rectangle r)
        {
            int x = r.X + 16, w = r.Width - 32; Forecast f = Weather.Now;
            if (!Weather.Chosen) { g.DrawImage(Ico.Get("w-partly", 48), x, r.Y + 18, 48, 48); Theme.Draw(g, "Choose your town to see its weather here and on the taskbar.", Theme.Font, new Rectangle(x + 62, r.Y + 20, w - 62, 46), Theme.Text, Theme.Wrap); Button(g, "Choose a place", x, r.Y + 86, delegate { Close(); Shell.Tool("/weather"); }); return; }
            Spot(g, r, delegate { Close(); Shell.Tool("/forecast"); }, true); Ico.DrawGlyph(g, "right", new Rectangle(r.Right - 36, r.Y + 9, 24, 24), 12, Theme.Sub); Theme.Draw(g, Settings.WeatherPlace, Theme.Bold, new Rectangle(x, r.Y + 8, w, 26), Theme.Text, Theme.Left);
            if (f == null) { Theme.Draw(g, Weather.Busy || Weather.Error == null ? "Getting the weather..." : Weather.Error, Theme.Font, new Rectangle(x, r.Y + 40, w, 60), Theme.Sub, Theme.Wrap); return; }
            g.DrawImage(Ico.Get(Weather.Icon(f.Code, f.Day), 64), x, r.Y + 38, 64, 64); string deg = Weather.Degrees(f.Temp); int dw = TextRenderer.MeasureText(deg, big).Width; Theme.Draw(g, deg, big, new Rectangle(x + 70, r.Y + 40, dw + 8, 60), Theme.Text, Theme.Left & ~TextFormatFlags.EndEllipsis); int tx = x + 78 + dw, tw = r.Right - 12 - tx;
            Theme.Draw(g, Weather.Words(f.Code, f.Day), Theme.Bold, new Rectangle(tx, r.Y + 42, tw, 18), Theme.Text, Theme.Left); Theme.Draw(g, "Feels like " + Weather.Degrees(f.Feels), Theme.Small, new Rectangle(tx, r.Y + 61, tw, 16), Theme.Sub, Theme.Left); Theme.Draw(g, "Wind " + Math.Round(f.Wind) + (f.Fahrenheit ? " mph" : " km/h") + ", " + Math.Round(f.Humidity) + "%", Theme.Small, new Rectangle(tx, r.Y + 78, tw, 16), Theme.Sub, Theme.Left);
            DateTime now = f.Now; List<Forecast.Hour> h = f.Hours.FindAll(delegate(Forecast.Hour k) { return k.At > now; }); int cw = w / 6; for (int i = 0; i < 6 && i * 2 < h.Count; i++) { Forecast.Hour k = h[i * 2]; int cx = x + i * cw; Theme.Draw(g, k.At.ToString("t").Replace(":00", ""), Theme.Small, new Rectangle(cx, r.Y + 112, cw, 16), Theme.Sub, Theme.Center); g.DrawImage(Ico.Get(Weather.Icon(k.Code, k.Day), 24), cx + (cw - 24) / 2, r.Y + 130, 24, 24); Theme.Draw(g, Weather.Degrees(k.Temp), Theme.Font, new Rectangle(cx, r.Y + 155, cw, 18), Theme.Text, Theme.Center); if (k.Rain >= 10) Theme.Draw(g, k.Rain + "%", Theme.Small, new Rectangle(cx, r.Y + 172, cw, 14), (Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .5) : Theme.Accent), Theme.Center); }
            using (Pen p = new Pen(Theme.CardLine)) g.DrawLine(p, x, r.Y + 191, x + w, r.Y + 191); List<Forecast.DayOf> d = f.Days.FindAll(delegate(Forecast.DayOf k) { return k.Date >= now.Date; }); cw = w / 5;
            for (int i = 0; i < 5 && i < d.Count; i++) { int cx = x + i * cw; Theme.Draw(g, d[i].Date == now.Date ? "Today" : d[i].Date.ToString("ddd"), Theme.Small, new Rectangle(cx, r.Y + 196, cw, 16), Theme.Sub, Theme.Center); g.DrawImage(Ico.Get(Weather.Icon(d[i].Code, true), 24), cx + (cw - 24) / 2, r.Y + 214, 24, 24); Theme.Draw(g, Weather.Degrees(d[i].High), Theme.Bold, new Rectangle(cx, r.Y + 239, cw / 2 + 3, 18), Theme.Text, Theme.Center); Theme.Draw(g, Weather.Degrees(d[i].Low), Theme.Font, new Rectangle(cx + cw / 2 - 2, r.Y + 239, cw / 2 + 2, 18), Theme.Sub, Theme.Center); }
            Theme.Draw(g, Weather.Error != null ? "Couldn't update: " + Weather.Error : "Weather data by Open-Meteo.com", Theme.Small, new Rectangle(x, r.Bottom - 28, w, 18), Theme.Sub, Theme.Left);
        }
        void PaintNews(Graphics g, Rectangle r)
        {
            int x = r.X + 16, w = r.Width - 32;
            if (Settings.NewsFeed.Length == 0) { Theme.Draw(g, "News", Theme.Bold, new Rectangle(x, r.Y + 8, w, 26), Theme.Text, Theme.Left); Theme.Draw(g, "Choose a source. You can add your own in settings.", Theme.Small, new Rectangle(x, r.Y + 32, w, 20), Theme.Sub, Theme.Left); int sy = r.Y + 58; foreach (string s in News.Sources) { string[] f = s.Split('|'); Rectangle b = new Rectangle(x - 8, sy, w + 16, 30); Spot(g, b, delegate { Settings.NewsFeed = f[1]; Settings.Save(); Again(); News.Check(this, true, Invalidate); }, true); Theme.Draw(g, f[0], Theme.Font, new Rectangle(x, sy, w, 30), Theme.Text, Theme.Left); sy += 32; } return; }
            Theme.Draw(g, News.Name, Theme.Bold, new Rectangle(x, r.Y + 8, w, 26), Theme.Text, Theme.Left); int y = r.Y + 38; List<Story> l = News.Stories;
            if (l.Count == 0) { Theme.Draw(g, News.Error ?? "Getting the headlines...", Theme.Font, new Rectangle(x, y, w, 60), Theme.Sub, Theme.Wrap); return; }
            for (int i = 0; i < l.Count && y + 56 <= r.Bottom - 6; i++) { Story s = l[i]; Spot(g, new Rectangle(x - 8, y, w + 16, 56), delegate { Close(); Shell.Tool("/article \"" + s.Link.Replace("\"", "%22") + "\""); }, true); int tw = w; Bitmap pic = News.Thumb(this, s, Invalidate);
                if (pic != News.NoPicture) { tw -= News.ThumbW + 10; Rectangle q = new Rectangle(r.Right - 16 - News.ThumbW, y + 3, News.ThumbW, News.ThumbH); int qr = Math.Max(1, Theme.Radius(5)); if (pic == null) Theme.Fill(g, Color.FromArgb(40, Theme.Sub), q, qr); else using (TextureBrush b = new TextureBrush(pic)) using (GraphicsPath path = Theme.Round(new RectangleF(q.X, q.Y, q.Width - 1, q.Height - 1), qr)) { b.TranslateTransform(q.X, q.Y); g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, path); g.SmoothingMode = SmoothingMode.None; } }
                int lh = Theme.Font.Height; Theme.Draw(g, s.Title, Theme.Font, new Rectangle(x, y + 3, tw, lh * 2 + 1), Theme.Text, Theme.Wrap | TextFormatFlags.TextBoxControl); int used = Math.Min(lh * 2, TextRenderer.MeasureText(s.Title, Theme.Font, new Size(tw, 1000), Theme.Wrap).Height); Theme.Draw(g, News.Ago(s.When), Theme.Small, new Rectangle(x, y + 4 + used, tw, 16), Theme.Sub, Theme.Left); y += 57; }
        }
        void PaintPc(Graphics g, Rectangle r)
        {
            int x = r.X + 16, w = r.Width - 32; Spot(g, new Rectangle(x - 6, r.Y + 8, w + 12, 26), delegate { Close(); Shell.Tool("/taskmgr performance"); }, true); Theme.Draw(g, "This computer", Theme.Bold, new Rectangle(x, r.Y + 8, w, 26), Theme.Text, Theme.Left);
            Native.MEMORYSTATUSEX m = new Native.MEMORYSTATUSEX(); m.dwLength = Marshal.SizeOf(m); Native.GlobalMemoryStatusEx(ref m); double used = m.ullTotalPhys == 0 ? 0 : 1 - m.ullAvailPhys / (double)m.ullTotalPhys; string root = Path.GetPathRoot(Environment.SystemDirectory); double full = 0; string free = ""; try { DriveInfo d = new DriveInfo(root); full = 1 - d.TotalFreeSpace / (double)d.TotalSize; free = Util.FormatSize(d.TotalFreeSpace) + " free"; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Bar(g, x, r.Y + 40, w, "Processor", cpu < 0 ? "" : cpu + "%", Math.Max(0, cpu) / 100.0); Bar(g, x, r.Y + 76, w, "Memory", Util.FormatSize((long)m.ullAvailPhys) + " free", used); Bar(g, x, r.Y + 112, w, "Disk " + root.TrimEnd('\\'), free, full);
        }
        static void Bar(Graphics g, int x, int y, int w, string a, string b, double v) { Theme.Draw(g, a, Theme.Font, new Rectangle(x, y, w / 2, 18), Theme.Text, Theme.Left); Theme.Draw(g, b, Theme.Font, new Rectangle(x + w / 2, y, w - w / 2, 18), Theme.Sub, Theme.Left & ~TextFormatFlags.EndEllipsis | TextFormatFlags.Right); Theme.Fill(g, Color.FromArgb(50, Theme.Sub), new Rectangle(x, y + 22, w, 5), 2); if (v > 0) Theme.Fill(g, v > .92 ? Theme.Danger : (Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .5) : Theme.Accent), new Rectangle(x, y + 22, Math.Max(5, (int)(w * Math.Min(1, v))), 5), 2); }
        void PaintMonth(Graphics g, Rectangle r)
        {
            int x = r.X + 16, w = r.Width - 32, c = w / 7; DateTime n = DateTime.Today, m = new DateTime(n.Year, n.Month, 1), first = CalEvent.First(m); Color ac = Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .5) : Theme.Accent; Rectangle plus = new Rectangle(r.Right - 66, r.Y + 7, 28, 28); Spot(g, plus, delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(DateTime.Today) + " new"); }, true); Ico.DrawGlyph(g, "add", plus, 14, Theme.Text); Dictionary<DateTime, List<CalEvent.Hit>> days = CalEvent.Days(m, m.AddMonths(1));
            Theme.Draw(g, m.ToString("y"), Theme.Bold, new Rectangle(x, r.Y + 8, w - 60, 26), Theme.Text, Theme.Left); Ico.DrawGlyph(g, "right", new Rectangle(r.Right - 36, r.Y + 9, 24, 24), 12, Theme.Sub); for (int i = 0; i < 7; i++) Theme.Draw(g, CalEvent.DayName(i), Theme.Small, new Rectangle(x + i * c, r.Y + 36, c, 18), Theme.Sub, Theme.Center);
            for (int i = 0; i < 42; i++) { DateTime d = first.AddDays(i); if (d.Month != m.Month) continue; Rectangle q = new Rectangle(x + i % 7 * c + (c - 26) / 2, r.Y + 56 + i / 7 * 28, 26, 26); Spot(g, q, delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(d)); }, true); if (d == n) Theme.Fill(g, ac, q, 13); Theme.Draw(g, d.Day.ToString(), d == n ? Theme.Bold : Theme.Font, q, d == n ? Theme.OnAccent : Theme.Text, Theme.Center); List<CalEvent.Hit> l; if (days.TryGetValue(d, out l)) CalEvent.Dots(g, l, q.X + 13, q.Bottom - 5, d == n ? (Color?)Theme.OnAccent : null); }
            List<CalEvent.Hit> next = CalEvent.On(n, n.AddDays(60)).FindAll(delegate(CalEvent.Hit h) { return h.Event.AllDay ? h.At >= DateTime.Today : h.At.AddMinutes(h.Event.Length) > DateTime.Now; }); int y = r.Y + 230; using (Pen p = new Pen(Theme.CardLine)) g.DrawLine(p, x, y - 3, x + w, y - 3); if (next.Count == 0) Theme.Draw(g, "Nothing coming up. Click a day to add something.", Theme.Font, new Rectangle(x, y + 4, w, 44), Theme.Sub, Theme.Wrap);
            for (int i = 0; i < 2 && i < next.Count; i++, y += 27) { CalEvent.Hit h = next[i]; Rectangle q = new Rectangle(x - 6, y, w + 12, 26); Spot(g, q, delegate { Close(); Shell.Tool("/calendar " + CalEvent.Tag(h.At)); }, true); Theme.Fill(g, h.Event.Color, new Rectangle(x, y + 6, 4, 14), 2); Theme.Draw(g, h.Event.Title, Theme.Bold, new Rectangle(x + 12, y, w - 142, 26), Theme.Text, Theme.Left); Theme.Draw(g, CalEvent.Near(h.At) + (h.Event.AllDay ? "" : " " + h.At.ToString("t")), Theme.Small, new Rectangle(x + w - 128, y, 128, 26), Theme.Sub, Theme.Left | TextFormatFlags.Right); }
            Spot(g, new Rectangle(r.X, r.Y, r.Width, 36), delegate { Close(); Shell.Tool("/calendar"); }, false);
        }
        void PaintPhoto(Graphics g, Rectangle r, int rad)
        {
            if (photo == null) { Theme.Draw(g, "Photos", Theme.Bold, new Rectangle(r.X + 16, r.Y + 8, r.Width - 32, 26), Theme.Text, Theme.Left); Theme.Draw(g, photoLooked ? "Pictures you put in My Pictures appear here." : "", Theme.Font, new Rectangle(r.X + 16, r.Y + 38, r.Width - 32, 60), Theme.Sub, Theme.Wrap); return; }
            using (TextureBrush b = new TextureBrush(photo)) using (GraphicsPath p = Theme.Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), Math.Max(1, rad))) { b.TranslateTransform(r.X, r.Y); g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, p); g.SmoothingMode = SmoothingMode.None; } string file = photoFile; Spot(g, r, delegate { Close(); Shell.Open(null, file); }, false);
        }
    }
}
