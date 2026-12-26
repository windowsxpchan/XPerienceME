using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>"/forecast": the whole forecast. Now, one day hour by hour, and ten days to pick from.</summary>
    internal class ForecastWindow : ChromeForm
    {
        readonly ForecastView view = new ForecastView(); readonly FlatButton place, again;
        public ForecastWindow()
        {
            Text = "Weather"; SetIcon("w-partly"); Size = new Size(900, 660); MinimumSize = new Size(700, 560); place = new FlatButton("Change place", "home", delegate { Shell.Tool("/weather"); }); again = new FlatButton("Refresh", "refresh", delegate { Weather.Check(true); view.Invalidate(); }); place.Quiet = again.Quiet = true; Controls.AddRange(new Control[] { view, place, again }); ActiveControl = view; Lay();
            Weather.Changed += delegate { if (!IsDisposed) { Text = Title; Invalidate(); view.Fresh(); } }; Load += delegate { Weather.Start(this); Text = Title; view.Fresh(); }; Shown += delegate { Native.ForceForeground(Handle); view.Focus(); };
        }
        static string Title { get { return Settings.WeatherPlace.Length > 0 ? "Weather in " + Settings.WeatherPlace : "Weather"; } }
        void Lay() { if (again == null) return; int r = Width - 14, y = TitleH + 2; foreach (FlatButton b in new FlatButton[] { again, place }) { r -= b.Measure(); b.SetBounds(r, y, b.Measure(), 30); r -= 4; } view.SetBounds(14, y + 36, Width - 28, Height - y - 48); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Lay(); }
        public override void OnTheme() { base.OnTheme(); Lay(); Text = Title; Weather.Check(false); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Theme.Draw(e.Graphics, Weather.Error != null ? "Couldn't update: " + Weather.Error : "Weather data by Open-Meteo.com", Theme.Small, new Rectangle(18, TitleH + 8, Width / 2, 20), Theme.Sub, Theme.Left); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { Close(); return true; } if (k == Keys.Left || k == Keys.Right) { view.Pick(view.Day + (k == Keys.Left ? -1 : 1)); return true; } if (k == Keys.F5) { Weather.Check(true); return true; } return base.ProcessCmdKey(ref m, k); }
    }

    internal class ForecastView : Paintable
    {
        public int Day; int over = -1, hour = -1; Rectangle plot, week; readonly Font big = new Font(Theme.Font.FontFamily, 36f);
        public ForecastView() { SetStyle(ControlStyles.Selectable, true); }
        protected override void Dispose(bool d) { if (d) big.Dispose(); base.Dispose(d); }
        static List<Forecast.DayOf> Days { get { return Weather.Now == null ? new List<Forecast.DayOf>() : Weather.Now.Days.FindAll(delegate(Forecast.DayOf d) { return d.Date >= Weather.Now.Now.Date; }); } }
        public void Fresh() { Day = Util.Clamp(Day, 0, Math.Max(0, Days.Count - 1)); Invalidate(); }
        public void Pick(int d) { if (d < 0 || d >= Days.Count) return; Day = d; hour = -1; Invalidate(); }
        static List<Forecast.Hour> HoursOf(DateTime d) { return Weather.Now.Hours.FindAll(delegate(Forecast.Hour h) { return h.At.Date == d; }); }
        static void Card(Graphics g, Rectangle r) { Theme.Fill(g, Theme.Card, r, Theme.Radius(9)); Theme.Stroke(g, Theme.CardLine, r, Theme.Radius(9)); }
        static string Speed(double v) { return Math.Round(v) + (Weather.Now.Fahrenheit ? " mph" : " km/h"); }
        static string Clock(DateTime t) { return t == DateTime.MinValue ? "-" : t.ToString("t"); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Forecast f = Weather.Now; List<Forecast.DayOf> days = Days; plot = week = Rectangle.Empty;
            if (f == null || days.Count == 0) { Theme.Draw(g, !Weather.Chosen ? "Choose a place to see its forecast." : Weather.Error ?? "Getting the forecast...", Theme.Font, ClientRectangle, Theme.Sub, Theme.Center); return; }
            Day = Util.Clamp(Day, 0, days.Count - 1); Forecast.DayOf d = days[Day];
            Rectangle top = new Rectangle(0, 0, Width - 1, 124), low = new Rectangle(0, Height - 143, Width - 1, 142), mid = new Rectangle(0, 134, Width - 1, low.Y - 144); Card(g, top); Card(g, mid); Card(g, low);

            // now
            g.DrawImage(Ico.Get(Weather.Icon(f.Code, f.Day), 72), 22, 26, 72, 72); string deg = Weather.Degrees(f.Temp); int dw = TextRenderer.MeasureText(deg, big).Width; Theme.Draw(g, deg, big, new Rectangle(106, 26, dw + 8, 72), Theme.Text, Theme.Left & ~TextFormatFlags.EndEllipsis); int x = 118 + dw;
            Theme.Draw(g, Weather.Words(f.Code, f.Day), Theme.Title, new Rectangle(x, 36, 170, 26), Theme.Text, Theme.Left); Theme.Draw(g, "Feels like " + Weather.Degrees(f.Feels), Theme.Font, new Rectangle(x, 64, 170, 20), Theme.Sub, Theme.Left);
            string[] facts = { "Wind", Speed(f.Wind), "Humidity", Math.Round(f.Humidity) + "%", "Pressure", Math.Round(f.Pressure) + " hPa", "UV today", days[0].Uv.ToString("0.#"), "Sunrise", Clock(days[0].Rise), "Sunset", Clock(days[0].Set) }; int fx = x + 176, fw = Math.Max(70, (Width - 16 - fx) / 3);
            for (int i = 0; i < 6; i++) { Rectangle r = new Rectangle(fx + i % 3 * fw, 20 + i / 3 * 46, fw - 6, 18); Theme.Draw(g, facts[i * 2], Theme.Small, r, Theme.Sub, Theme.Left); r.Y += 17; r.Height = 20; Theme.Draw(g, facts[i * 2 + 1], Theme.Bold, r, Theme.Text, Theme.Left); }

            Hours(g, mid, f, d);

            // ten days
            int n = days.Count, cw = (Width - 16) / n; week = new Rectangle(8, low.Y + 6, cw * n, low.Height - 12);
            for (int i = 0; i < n; i++)
            {
                Rectangle c = new Rectangle(week.X + i * cw + 2, week.Y, cw - 4, week.Height); if (i == Day) Theme.Fill(g, Theme.Select, c, Theme.Radius(7)); else if (i == over) Theme.Fill(g, Theme.Hover, c, Theme.Radius(7)); Forecast.DayOf k = days[i];
                Theme.Draw(g, k.Date == f.Now.Date ? "Today" : k.Date.ToString("ddd d"), i == Day ? Theme.Bold : Theme.Font, new Rectangle(c.X, c.Y + 5, c.Width, 20), Theme.Text, Theme.Center); g.DrawImage(Ico.Get(Weather.Icon(k.Code, true), 32), c.X + (c.Width - 32) / 2, c.Y + 28, 32, 32);
                Theme.Draw(g, Weather.Degrees(k.High), Theme.Bold, new Rectangle(c.X, c.Y + 64, c.Width, 18), Theme.Text, Theme.Center); Theme.Draw(g, Weather.Degrees(k.Low), Theme.Font, new Rectangle(c.X, c.Y + 82, c.Width, 18), Theme.Sub, Theme.Center); Theme.Draw(g, k.Rain + "% rain", Theme.Small, new Rectangle(c.X, c.Y + 103, c.Width, 16), Theme.Sub, Theme.Center);
            }
        }
        // Temperature and rain have different scales, so each has its own strip over the same hours.
        void Hours(Graphics g, Rectangle r, Forecast f, Forecast.DayOf d)
        {
            Theme.Draw(g, d.Date.ToString("dddd, d MMMM"), Theme.Bold, new Rectangle(r.X + 16, r.Y + 8, 300, 24), Theme.Text, Theme.Left); Theme.Draw(g, Weather.Words(d.Code, true) + "   Wind up to " + Speed(d.Wind) + "   Sun " + Clock(d.Rise) + " - " + Clock(d.Set), Theme.Font, new Rectangle(r.X + 320, r.Y + 8, r.Width - 336, 24), Theme.Sub, Theme.Left | TextFormatFlags.Right);
            List<Forecast.Hour> h = HoursOf(d.Date); if (h.Count < 2) return; int left = r.X + 70, w = r.Width - 100, rainH = 34, bottom = r.Bottom - 26, rainY = bottom - rainH, tTop = r.Y + 82, tBottom = rainY - 26; plot = new Rectangle(left, r.Y + 36, w, bottom - r.Y - 36); float step = w / (float)(h.Count - 1);
            double min = double.MaxValue, max = double.MinValue; foreach (Forecast.Hour k in h) { min = Math.Min(min, k.Temp); max = Math.Max(max, k.Temp); } double lo = Math.Floor(min - 1), hi = Math.Ceiling(max + 1); PointF[] p = new PointF[h.Count]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(left + i * step, (float)(tBottom - (h[i].Temp - lo) / (hi - lo) * (tBottom - tTop)));
            Color line = Settings.DarkMode ? Theme.Mix(Theme.Accent, Color.White, .4) : Theme.Accent, rain = Settings.DarkMode ? Color.FromArgb(108, 176, 245) : Color.FromArgb(44, 123, 224); using (Pen q = new Pen(Color.FromArgb(60, Theme.Sub))) { g.DrawLine(q, left - 12, tBottom, left + w + 12, tBottom); g.DrawLine(q, left - 12, bottom, left + w + 12, bottom); }
            Theme.Draw(g, Weather.Degrees(hi), Theme.Small, new Rectangle(r.X + 16, tTop - 8, 40, 16), Theme.Sub, Theme.Left); Theme.Draw(g, Weather.Degrees(lo), Theme.Small, new Rectangle(r.X + 16, tBottom - 8, 40, 16), Theme.Sub, Theme.Left); Theme.Draw(g, "Chance of rain", Theme.Small, new Rectangle(left - 12, rainY - 21, 160, 16), Theme.Sub, Theme.Left); Theme.Draw(g, "100%", Theme.Small, new Rectangle(r.X + 16, rainY - 6, 40, 16), Theme.Sub, Theme.Left);
            int bw = Math.Max(4, (int)step - 4); g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < h.Count; i++) { int bh = h[i].Rain * rainH / 100; if (bh > 0) { int bx = (int)(p[i].X - bw / 2f); Theme.Fill(g, i == hour ? rain : Color.FromArgb(170, rain), new Rectangle(bx, bottom - bh, bw, bh), Math.Min(3, bh / 2)); } }
            g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath a = new GraphicsPath()) { a.AddLines(p); a.AddLine(p[p.Length - 1].X, tBottom, left, tBottom); a.CloseFigure(); using (SolidBrush b = new SolidBrush(Color.FromArgb(34, line))) g.FillPath(b, a); } using (Pen q = new Pen(line, 2f)) { q.LineJoin = LineJoin.Round; g.DrawLines(q, p); }
            DateTime now = f.Now; if (now.Date == d.Date) { float nx = left + (float)(now.TimeOfDay.TotalHours * step); if (nx <= left + w) using (Pen q = new Pen(Theme.Sub)) { q.DashStyle = DashStyle.Dot; g.DrawLine(q, nx, tTop - 4, nx, bottom); } }
            g.SmoothingMode = SmoothingMode.None; for (int i = 0; i < h.Count; i += 3) { int cx = (int)p[i].X; g.DrawImage(Ico.Get(Weather.Icon(h[i].Code, h[i].Day), 24), cx - 12, r.Y + 36, 24, 24); Theme.Draw(g, Weather.Degrees(h[i].Temp), Theme.Font, new Rectangle(cx - 22, (int)p[i].Y - 21, 44, 18), Theme.Text, Theme.Center); Theme.Draw(g, h[i].At.ToString("t").Replace(":00", ""), Theme.Small, new Rectangle(cx - 30, bottom + 5, 60, 16), Theme.Sub, Theme.Center); }
            if (hour < 0 || hour >= h.Count) return; Forecast.Hour o = h[hour]; PointF at = p[hour]; using (Pen q = new Pen(Theme.Sub)) g.DrawLine(q, at.X, tTop - 4, at.X, bottom); g.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush b = new SolidBrush(Theme.Surface)) g.FillEllipse(b, at.X - 6, at.Y - 6, 12, 12); using (SolidBrush b = new SolidBrush(line)) g.FillEllipse(b, at.X - 4, at.Y - 4, 8, 8); g.SmoothingMode = SmoothingMode.None;
            Rectangle tip = new Rectangle((int)at.X + 14, tTop + 2, 158, 76); if (tip.Right > r.Right - 8) tip.X = (int)at.X - 14 - tip.Width; Theme.Fill(g, Theme.Surface, tip, Theme.Radius(6)); Theme.Stroke(g, Theme.Border, tip, Theme.Radius(6)); int ty = tip.Y + 6; Theme.Draw(g, Weather.Degrees(o.Temp) + "  " + Weather.Words(o.Code, o.Day), Theme.Bold, new Rectangle(tip.X + 10, ty, tip.Width - 14, 18), Theme.Text, Theme.Left); Theme.Draw(g, o.At.ToString("t"), Theme.Small, new Rectangle(tip.X + 10, ty + 18, 140, 16), Theme.Sub, Theme.Left); Theme.Draw(g, o.Rain + "% chance of rain", Theme.Small, new Rectangle(tip.X + 10, ty + 33, 140, 16), Theme.Sub, Theme.Left); Theme.Draw(g, "Wind " + Speed(o.Wind), Theme.Small, new Rectangle(tip.X + 10, ty + 48, 140, 16), Theme.Sub, Theme.Left);
        }
        int DayAt(Point p) { return week.Contains(p) && Days.Count > 0 ? Math.Min(Days.Count - 1, (p.X - week.X) * Days.Count / week.Width) : -1; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int o = DayAt(e.Location), h = -1; List<Forecast.DayOf> d = Days; if (Rectangle.Inflate(plot, 12, 0).Contains(e.Location) && d.Count > Day) { int n = HoursOf(d[Day].Date).Count; if (n > 1) h = Util.Clamp((int)Math.Round((e.X - plot.X) / (plot.Width / (double)(n - 1))), 0, n - 1); } if (o != over || h != hour) { over = o; hour = h; Cursor = o >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { over = hour = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { int d = DayAt(e.Location); if (e.Button == MouseButtons.Left && d >= 0) Pick(d); base.OnMouseDown(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { Pick(Day - Math.Sign(e.Delta)); base.OnMouseWheel(e); }
    }
}
