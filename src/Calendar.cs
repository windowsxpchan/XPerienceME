using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>One entry in the calendar, which may repeat.</summary>
    internal class CalEvent
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12), Title = "", Note = "", Paper = ""; public DateTime Start; public int Length = 60, Repeat, Remind; public bool AllDay;
        public static readonly string[] Repeats = { "Doesn't repeat", "Every day", "Every week", "Every month", "Every year" }, Reminders_ = { "No pop-up", "When it starts", "5 minutes before, and when it starts", "15 minutes before, and when it starts", "1 hour before, and when it starts", "1 day before, and when it starts" }; public static readonly int[] RemindAt = { -1, 0, 5, 15, 60, 1440 };
        static string Pack(string s) { return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }
        static string Unpack(string s) { StringBuilder b = new StringBuilder(); for (int i = 0; i < s.Length; i++) if (s[i] == '\\' && i + 1 < s.Length) { char c = s[++i]; b.Append(c == 't' ? "\t" : c == 'n' ? "\r\n" : "" + c); } else b.Append(s[i]); return b.ToString(); }
        string Line() { return string.Join("\t", new string[] { "E", Id, Start.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), "" + Length, "" + AllDay, "" + Repeat, "" + Remind, Paper, Pack(Title), Pack(Note) }); }
        static CalEvent Parse(string[] f)
        {
            if (f.Length != 10 || f[0] != "E") return null; CalEvent e = new CalEvent(); e.Id = f[1]; if (!DateTime.TryParseExact(f[2], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out e.Start)) return null; if (!int.TryParse(f[3], out e.Length) || !bool.TryParse(f[4], out e.AllDay) || !int.TryParse(f[5], out e.Repeat) || !int.TryParse(f[6], out e.Remind)) return null; e.Length = Util.Clamp(e.Length, 0, 1440); e.Repeat = Util.Clamp(e.Repeat, 0, 4); e.Paper = Theme.CleanHex(f[7]) ?? ""; e.Title = Unpack(f[8]); e.Note = Unpack(f[9]); return e;
        }
        public Color Color { get { return Theme.Parse(Paper, Theme.Accent); } }
        public string When(DateTime at) { return AllDay ? "All day" : at.ToString("t") + (Length > 0 ? " - " + at.AddMinutes(Length).ToString("t") : ""); }
        DateTime Nth(int n) { return Repeat == 1 ? Start.AddDays(n) : Repeat == 2 ? Start.AddDays(7.0 * n) : Repeat == 3 ? Start.AddMonths(n) : Start.AddYears(n); }
        /// <summary>The times this begins from one moment up to, but not including, another.</summary>
        public IEnumerable<DateTime> Between(DateTime a, DateTime b)
        {
            if (Repeat == 0) { if (Start >= a && Start < b) yield return Start; yield break; } int n = a <= Start ? 0 : Math.Max(0, (int)((a - Start).TotalDays / (Repeat == 1 ? 1 : Repeat == 2 ? 7 : Repeat == 3 ? 31 : 366)) - 1);
            for (; ; n++) { if (Start.Year + (Repeat == 4 ? n : Repeat == 3 ? n / 12 : 0) > 9990) yield break; DateTime t = Nth(n); if (t >= b) yield break; if (t >= a) yield return t; }
        }

        // ---- the file ----
        static string File_ { get { return Path.Combine(Settings.Dir, "calendar.txt"); } }
        static List<CalEvent> all; static DateTime read;
        /// <summary>Every entry. Read again only when another window changed the file.</summary>
        public static List<CalEvent> All { get { DateTime t = File.Exists(File_) ? File.GetLastWriteTimeUtc(File_) : DateTime.MinValue; if (all == null || t != read) { List<CalEvent> l = Load(); if (l != null) { all = l; read = t; } } return all ?? new List<CalEvent>(); } }
        public static DateTime Version { get { return File.Exists(File_) ? File.GetLastWriteTimeUtc(File_) : DateTime.MinValue; } }
        static List<CalEvent> Load() { string t = Util.ReadShared(File_); if (t == null) return File.Exists(File_) ? null : new List<CalEvent>(); List<CalEvent> l = new List<CalEvent>(); foreach (string s in t.Split('\n')) { CalEvent e = Parse(s.TrimEnd('\r').Split('\t')); if (e != null) l.Add(e); } return l; }
        /// <summary>Adds or replaces an entry, or takes it out. Returns an error to show, or null.</summary>
        public static string Store(CalEvent e, bool remove)
        {
            using (Mutex m = new Mutex(false, "XPerienceME.Calendar"))
            {
                bool mine; try { mine = m.WaitOne(3000, false); } catch (AbandonedMutexException) { mine = true; } if (!mine) return "The calendar is busy. Try again."; try
                {
                    List<CalEvent> l = Load(); if (l == null) return "The calendar file can't be read, so nothing was changed."; int at = l.FindIndex(delegate(CalEvent x) { return x.Id == e.Id; }); if (remove) { if (at >= 0) l.RemoveAt(at); } else if (at >= 0) l[at] = e; else l.Add(e); StringBuilder s = new StringBuilder(); foreach (CalEvent x in l) s.Append(x.Line()).Append("\r\n");
                    string tmp = File_ + ".tmp"; File.WriteAllText(tmp, s.ToString(), Encoding.UTF8); if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_); all = null; return null;
                }
                catch (IOException x) { return x.Message; } catch (UnauthorizedAccessException x) { return x.Message; } finally { m.ReleaseMutex(); }
            }
        }
        public class Hit { public CalEvent Event; public DateTime At; }
        /// <summary>What begins on the days from a up to b, in order. All day entries come first.</summary>
        public static List<Hit> On(DateTime a, DateTime b)
        {
            List<Hit> l = new List<Hit>(); foreach (CalEvent e in All) foreach (DateTime t in e.Between(a, b)) { Hit h = new Hit(); h.Event = e; h.At = t; l.Add(h); }
            l.Sort(delegate(Hit x, Hit y) { int c = x.At.Date.CompareTo(y.At.Date); if (c == 0) c = y.Event.AllDay.CompareTo(x.Event.AllDay); if (c == 0) c = x.At.CompareTo(y.At); return c != 0 ? c : string.Compare(x.Event.Title, y.Event.Title, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        public static Dictionary<DateTime, List<Hit>> Days(DateTime a, DateTime b) { Dictionary<DateTime, List<Hit>> d = new Dictionary<DateTime, List<Hit>>(); foreach (Hit h in On(a, b)) { List<Hit> l; if (!d.TryGetValue(h.At.Date, out l)) d[h.At.Date] = l = new List<Hit>(); l.Add(h); } return d; }
        /// <summary>Up to three dots under a day that has something on it.</summary>
        public static void Dots(Graphics g, List<Hit> l, int cx, int y, Color? one) { int n = Math.Min(3, l.Count), x = cx - (n * 6 - 2) / 2; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; for (int i = 0; i < n; i++, x += 6) using (SolidBrush b = new SolidBrush(one ?? l[i].Event.Color)) g.FillEllipse(b, x, y, 4, 4); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None; }
        /// <summary>The first day shown on a month's page.</summary>
        public static DateTime First(DateTime month) { return month.AddDays(-(((int)month.DayOfWeek - (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek + 7) % 7)); }
        public static string DayName(int i) { DateTimeFormatInfo f = CultureInfo.CurrentCulture.DateTimeFormat; return f.GetAbbreviatedDayName((DayOfWeek)(((int)f.FirstDayOfWeek + i) % 7)); }
        public static string Near(DateTime d) { int n = (d.Date - DateTime.Today).Days; return n == 0 ? "Today" : n == 1 ? "Tomorrow" : n == -1 ? "Yesterday" : n > 1 && n < 7 ? d.ToString("dddd") : d.ToString("ddd d MMM"); }
        public static string Tag(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    }

    /// <summary>Runs in the shell and puts a pop-up on the desktop when something in the calendar is due.</summary>
    internal static class Reminders
    {
        class Late { public string Id; public DateTime At, Due; public bool Shown; }
        static DateTime seen, looked; static bool loaded; static readonly List<Late> snoozed = new List<Late>(); static string File_ { get { return Path.Combine(Settings.Dir, "calendar-seen.txt"); } } const string F = "yyyy-MM-dd HH:mm:ss";
        static DateTime Time(string s) { DateTime t; return DateTime.TryParseExact(s, F, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue; }
        static string Time(DateTime t) { return t.ToString(F, CultureInfo.InvariantCulture); }
        static void Load() { loaded = true; seen = DateTime.Now; string t = Util.ReadShared(File_); if (t == null) return; foreach (string s in t.Split('\n')) { string[] f = s.TrimEnd('\r').Split('\t'); if (f.Length == 2 && f[0] == "T") { DateTime d = Time(f[1]); if (d != DateTime.MinValue) seen = d; } else if (f.Length == 4 && f[0] == "S") { Late l = new Late(); l.Id = f[1]; l.At = Time(f[2]); l.Due = Time(f[3]); snoozed.Add(l); } } }
        static void Save() { StringBuilder s = new StringBuilder("T\t" + Time(seen) + "\r\n"); foreach (Late l in snoozed) s.Append("S\t" + l.Id + "\t" + Time(l.At) + "\t" + Time(l.Due) + "\r\n"); try { File.WriteAllText(File_, s.ToString()); } catch (IOException e) { Log.Error("Saving reminders", e); } catch (UnauthorizedAccessException e) { Log.Error("Saving reminders", e); } }
        /// <summary>Called every second. Looks at most every few seconds.</summary>
        public static void Check()
        {
            DateTime now = DateTime.Now; if (Math.Abs((now - looked).TotalSeconds) < 3) return; looked = now; if (!loaded) Load(); if (seen > now) seen = now; if (seen < now.AddDays(-1)) seen = now.AddDays(-1); // not a week of missed pop-ups after a holiday
            bool save = false; List<CalEvent> all = CalEvent.All;
            foreach (CalEvent e in all)
            {
                if (e.Remind < 0) continue; int lead = e.AllDay ? -540 : 0; // all day entries pop up at nine
                foreach (DateTime t in e.Between(seen.AddDays(-1), now.AddMinutes(e.Remind + 1))) { DateTime s = t.AddMinutes(-lead), early = s.AddMinutes(-e.Remind); if (s > seen && s <= now) { Pop(e, t, true); save = true; } else if (e.Remind > 0 && early > seen && early <= now) { Pop(e, t, false); save = true; } }
            }
            foreach (Late l in snoozed.ToArray()) if (l.Due <= now && !l.Shown) { snoozed.Remove(l); save = true; CalEvent e = all.Find(delegate(CalEvent x) { return x.Id == l.Id; }); if (e != null) Pop(e, l.At, l.At <= now); } bool minute = seen.Minute != now.Minute; seen = now; if (save || minute && all.Count > 0) Save();
        }
        /// <summary>A pop-up stays on the list until it is answered, so a restart shows it again.</summary>
        static void Pop(CalEvent e, DateTime at, bool now) { snoozed.RemoveAll(delegate(Late x) { return x.Id == e.Id && x.At == at; }); Late l = new Late(); l.Id = e.Id; l.At = at; l.Due = DateTime.Now; l.Shown = true; snoozed.Add(l); ReminderPopup.Show(e, at, now); }
        public static void Done(CalEvent e, DateTime at) { snoozed.RemoveAll(delegate(Late x) { return x.Id == e.Id && x.At == at; }); Save(); }
        public static void Snooze(CalEvent e, DateTime at, DateTime due) { Done(e, at); Late l = new Late(); l.Id = e.Id; l.At = at; l.Due = due; snoozed.Add(l); Save(); }
    }

    /// <summary>The desktop pop-up for an event. It stays until it is answered and never takes the keyboard.</summary>
    internal class ReminderPopup : Form
    {
        static readonly List<ReminderPopup> open = new List<ReminderPopup>(); readonly CalEvent ev; readonly DateTime at; readonly bool now; Bitmap behind, back; Rectangle backAt; int hot = -1; readonly int textH; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); static readonly string[] names = { "Dismiss", "Snooze" };
        ReminderPopup(CalEvent e, DateTime a, bool n)
        {
            ev = e; at = a; now = n; Text = "Reminder"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); textH = e.Note.Length == 0 ? 0 : Math.Min(66, TextRenderer.MeasureText(e.Note, Theme.Font, new Size(284, 1000), Theme.Wrap).Height + 6); Size = new Size(372, 132 + textH); if (Settings.CornerRadius > 0) Region = new Region(Theme.Round(new RectangleF(0, 0, Width, Height), Settings.CornerRadius)); t.Interval = 20000; t.Tick += delegate { Invalidate(); }; t.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; p.ClassStyle |= 0x20000; return p; } }
        public static void Show(CalEvent e, DateTime at, bool now)
        {
            foreach (ReminderPopup o in open.ToArray()) if (o.ev.Id == e.Id && o.at == at) o.Close(); if (open.Count >= 4) open[0].Answer(); ReminderPopup p = new ReminderPopup(e, at, now); p.behind = Glass.Snap(); open.Add(p); Stack(); p.Show(); Native.SetWindowPos(p.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); System.Media.SystemSounds.Exclamation.Play(); Tell();
        }
        /// <summary>While the account is locked, what is due shows on the lock screen too.</summary>
        public static void Switched(Microsoft.Win32.SessionSwitchReason r)
        {
            bool on = r == Microsoft.Win32.SessionSwitchReason.SessionLock || r == Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect, off = r == Microsoft.Win32.SessionSwitchReason.SessionUnlock || r == Microsoft.Win32.SessionSwitchReason.ConsoleConnect; if (!on && !off) return; bool was = LockScreen.Locked; LockScreen.Locked = on; Tell(); if (!was || !off) return; System.Windows.Forms.Timer w = new System.Windows.Forms.Timer(); w.Interval = 1500; w.Tick += delegate { ReminderPopup[] l = open.ToArray(); if (w.Interval > 1000 && l.Length > 0) { foreach (ReminderPopup p in l) p.Hide(); w.Interval = 400; return; } w.Dispose(); foreach (ReminderPopup p in l) p.Fresh(); }; w.Start(); // the desktop needs a moment to be drawn again
        }
        static void Tell() { List<string[]> l = new List<string[]>(); for (int i = open.Count - 1; i >= 0 && l.Count < LockScreen.Most; i--) { ReminderPopup p = open[i]; l.Add(new string[] { p.ev.Title, (p.When.Date == DateTime.Today ? "" : CalEvent.Near(p.When) + "  -  ") + p.ev.When(p.When), ColorTranslator.ToHtml(p.ev.Color) }); } LockScreen.Tell(l); }
        /// <summary>The glass was taken from a screen that could not be seen, so it is taken again.</summary>
        void Fresh() { if (behind != null) behind.Dispose(); behind = Glass.Snap(); backAt = Rectangle.Empty; Show(); Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x13); }
        static void Stack() { Rectangle w = Screen.PrimaryScreen.WorkingArea; int y = w.Top + 16; foreach (ReminderPopup p in open) { p.Location = new Point(w.Right - p.Width - 16, y); y += p.Height + 10; } } // top right, clear of ordinary notifications
        protected override void OnFormClosed(FormClosedEventArgs e) { t.Dispose(); if (behind != null) behind.Dispose(); if (back != null) back.Dispose(); behind = back = null; open.Remove(this); Stack(); Tell(); base.OnFormClosed(e); }
        Rectangle Btn(int i) { return new Rectangle(Width - 16 - 100 * (i + 1) - 8 * i, Height - 44, 100, 30); }
        DateTime When { get { return at; } } string Due { get { if (ev.AllDay) return CalEvent.Near(at) + ", all day"; int m = (int)Math.Ceiling((at - DateTime.Now).TotalMinutes); return (m > 0 ? m < 60 ? "In " + m + (m == 1 ? " minute" : " minutes") : m < 1440 ? "In " + (m + 30) / 60 + (m < 90 ? " hour" : " hours") : CalEvent.Near(at) : m > -2 ? "Now" : at.Date == DateTime.Today ? "Started" : CalEvent.Near(at)) + "  -  " + ev.When(at); } }
        protected override void OnMouseMove(MouseEventArgs e) { int h = -1; for (int i = 0; i < 2; i++) if (Btn(i).Contains(e.Location)) h = i; if (h != hot) { hot = h; Invalidate(); } Cursor = e.Y < Height - 48 ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (e.Button != MouseButtons.Left) return; if (Btn(0).Contains(e.Location)) { Answer(); return; }
            if (Btn(1).Contains(e.Location)) { ContextMenuStrip m = Ui.Menu(); int[] w = { 5, 10, 30, 60, 1440 }; string[] n = { "5 minutes", "10 minutes", "30 minutes", "1 hour", "Tomorrow" }; for (int i = 0; i < w.Length; i++) { int k = w[i]; Ui.Item(m.Items, n[i], null, delegate { Reminders.Snooze(ev, at, DateTime.Now.AddMinutes(k)); Close(); }); } m.Show(this, new Point(Btn(1).X, Btn(1).Bottom + 2)); return; } if (e.Y < Height - 48) { Shell.Tool("/calendar " + CalEvent.Tag(at)); Answer(); }
        }
        void Answer() { Reminders.Done(ev, at); Close(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; if (behind != null && backAt != Bounds) { if (back != null) back.Dispose(); backAt = Bounds; back = Glass.Behind(behind, Bounds, Theme.Surface, Glass.Alpha); } if (back != null) g.DrawImage(back, new Rectangle(Point.Empty, back.Size)); else g.Clear(Theme.Surface); Theme.Fill(g, ev.Color, new Rectangle(0, 0, 5, Height), 0);
            g.DrawImage(Ico.Get("clock", 40), 18, 18, 40, 40); Theme.Draw(g, ev.Title, Theme.Title, new Rectangle(70, 14, Width - 84, 26), Theme.Text, Theme.Left); Theme.Draw(g, Due, Theme.Bold, new Rectangle(70, 42, Width - 84, 20), now ? Theme.Accent : Theme.Sub, Theme.Left); if (textH > 0) Theme.Draw(g, ev.Note, Theme.Font, new Rectangle(70, 66, Width - 88, textH), Theme.Text, Theme.Wrap);
            for (int i = 0; i < 2; i++) { Rectangle r = Btn(i); bool main = i == 0; Color c = main ? Theme.Accent : hot == i ? Theme.Hover : Theme.Card; if (main && hot == i) c = Theme.Mix(c, Color.Black, .1); Theme.Fill(g, c, r, Theme.Radius(6)); if (!main) Theme.Stroke(g, Theme.CardLine, r, Theme.Radius(6)); Theme.Draw(g, names[i], Theme.Font, r, main ? Theme.OnAccent : Theme.Text, Theme.Center); } Theme.Stroke(g, Theme.Border, ClientRectangle, Settings.CornerRadius);
        }
    }

    /// <summary>"/calendar [yyyy-MM-dd [new]]": a whole month, and one day in detail.</summary>
    internal class CalendarWindow : ChromeForm
    {
        readonly CalendarView view; readonly FlatButton back, next, today, add; DateTime version; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
        public CalendarWindow(string day, bool create)
        {
            DateTime d; if (!DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) d = DateTime.Today; Text = "Calendar"; SetIcon("clock"); Size = new Size(960, 640); MinimumSize = new Size(700, 480); view = new CalendarView(d); back = new FlatButton("", "left", delegate { view.Turn(-1); }); next = new FlatButton("", "right", delegate { view.Turn(1); }); today = new FlatButton("Today", null, delegate { view.Go(DateTime.Today); }); add = new FlatButton("New event", "add", delegate { New(view.Day); }); add.Primary = true; back.Quiet = next.Quiet = true; Controls.AddRange(new Control[] { back, next, today, add, view }); ActiveControl = view; Lay();
            view.Changed += delegate { Invalidate(); }; view.Create += New; view.Edit += Edit; view.Delete += Remove; version = CalEvent.Version; t.Interval = 1500; t.Tick += delegate { DateTime v = CalEvent.Version; if (v != version) { version = v; view.Invalidate(); } }; t.Start(); Shown += delegate { Native.ForceForeground(Handle); view.Focus(); if (create) New(d); };
        }
        protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
        void Lay() { if (add == null) return; int y = TitleH + 4; back.SetBounds(16, y, 32, 30); next.SetBounds(50, y, 32, 30); add.Location = new Point(Width - 16 - add.Width, y); today.Location = new Point(add.Left - 8 - today.Width, y); view.SetBounds(16, y + 40, Width - 32, Height - y - 56); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Lay(); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (view != null) Theme.Draw(e.Graphics, view.Month.ToString("y"), Theme.Head, new Rectangle(94, TitleH + 2, Math.Max(10, today.Left - 104), 34), Theme.Text, Theme.Left); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; } if (k == (Keys.Control | Keys.N)) { New(view.Day); return true; } if (view.Focused) { int d = k == Keys.Left ? -1 : k == Keys.Right ? 1 : k == Keys.Up ? -7 : k == Keys.Down ? 7 : 0; if (d != 0) { view.Go(view.Day.AddDays(d)); return true; } if (k == Keys.PageUp || k == Keys.PageDown) { view.Turn(k == Keys.PageUp ? -1 : 1); return true; } if (k == Keys.Home) { view.Go(DateTime.Today); return true; } if (k == Keys.Enter) { New(view.Day); return true; } } return base.ProcessCmdKey(ref m, k);
        }
        void New(DateTime d) { CalEvent e = new CalEvent(); DateTime n = DateTime.Now; e.Start = d.Date.AddHours(d.Date == DateTime.Today ? Math.Min(23, n.Hour + 1) : 9); using (EventDialog x = new EventDialog(e, true)) if (x.ShowDialog(this) == DialogResult.OK) view.Go(e.Start.Date); }
        void Edit(CalEvent.Hit h) { using (EventDialog x = new EventDialog(h.Event, false)) x.ShowDialog(this); view.Invalidate(); }
        void Remove(CalEvent.Hit h) { Delete(this, h.Event); view.Invalidate(); }
        public static bool Delete(Form o, CalEvent e) { if (!Msg.Confirm(o, "Delete event", "Delete " + e.Title + "?" + (e.Repeat > 0 ? " It repeats, and every one of them will go." : ""), "Delete", true)) return false; string err = CalEvent.Store(e, true); if (err != null) Msg.Show(o, "Calendar", err, "error"); return err == null; }
    }

    internal class CalendarView : Paintable
    {
        DateTime day, month; public DateTime Day { get { return day; } private set { day = value; } } public DateTime Month { get { return month; } private set { month = value; } } public event MethodInvoker Changed; public event Setter<DateTime> Create; public event Setter<CalEvent.Hit> Edit, Delete; const int Head = 26; int side; readonly List<KeyValuePair<Rectangle, CalEvent.Hit>> chips = new List<KeyValuePair<Rectangle, CalEvent.Hit>>(); Rectangle hotR; int scroll, tall; Rectangle list;
        public CalendarView(DateTime d) { SetStyle(ControlStyles.Selectable, true); Day = d.Date; Month = new DateTime(d.Year, d.Month, 1); }
        public void Go(DateTime d) { if (d.Year < 1902 || d.Year > 9000) return; Day = d.Date; Month = new DateTime(d.Year, d.Month, 1); scroll = 0; Invalidate(); if (Changed != null) Changed(); }
        public void Turn(int n) { Go(Day.AddMonths(n)); }
        int CellW { get { return (Width - side - 14) / 7; } } int CellH { get { return Math.Max(20, (Height - Head) / 6); } }
        Rectangle Cell(int i) { return new Rectangle(i % 7 * CellW, Head + i / 7 * CellH, CellW - 4, CellH - 4); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; side = Util.Clamp(Width / 3, 220, 300); chips.Clear(); int rad = Theme.Radius(6), line = Theme.Small.Height + 4; DateTime first = CalEvent.First(Month); Dictionary<DateTime, List<CalEvent.Hit>> days = CalEvent.Days(first, first.AddDays(42)); for (int i = 0; i < 7; i++) Theme.Draw(g, CalEvent.DayName(i), Theme.Small, new Rectangle(i * CellW + 8, 0, CellW - 10, Head), Theme.Sub, Theme.Left);
            for (int i = 0; i < 42; i++)
            {
                DateTime d = first.AddDays(i); Rectangle r = Cell(i); bool inside = d.Month == Month.Month, sel = d == Day; if (inside || sel) Theme.Fill(g, sel ? Theme.Select : Theme.Card, r, rad); Theme.Stroke(g, sel ? Theme.Accent : Theme.CardLine, r, rad); Rectangle n = new Rectangle(r.X + 5, r.Y + 4, 24, 20); if (d == DateTime.Today) { Theme.Fill(g, Theme.Accent, n, Theme.Radius(10)); Theme.Draw(g, "" + d.Day, Theme.Bold, n, Theme.OnAccent, Theme.Center); } else Theme.Draw(g, "" + d.Day, Theme.Font, n, inside ? Theme.Text : Theme.Mix(Theme.Back, Theme.Sub, .6), Theme.Center);
                List<CalEvent.Hit> l; if (!days.TryGetValue(d, out l)) continue; int room = Math.Max(0, (r.Height - 27) / (line + 2)); if (room == 0) { CalEvent.Dots(g, l, r.Right - 14, r.Y + 12, null); continue; } int show = l.Count <= room ? l.Count : room - 1; for (int k = 0; k < show; k++) { Rectangle c = new Rectangle(r.X + 4, r.Y + 26 + k * (line + 2), r.Width - 8, line); Chip(g, c, l[k], Theme.Small, (l[k].Event.AllDay ? "" : l[k].At.ToString("t").Replace(":00", "") + " ") + l[k].Event.Title); } if (show < l.Count) Theme.Draw(g, "+" + (l.Count - show) + " more", Theme.Small, new Rectangle(r.X + 8, r.Y + 26 + show * (line + 2), r.Width - 12, line), Theme.Sub, Theme.Left);
            }
            // the chosen day
            Rectangle p = new Rectangle(Width - side, 0, side - 1, Height - 1); Theme.Fill(g, Theme.Card, p, Theme.Radius(9)); Theme.Stroke(g, Theme.CardLine, p, Theme.Radius(9)); Theme.Draw(g, CalEvent.Near(Day), Theme.Title, new Rectangle(p.X + 16, 12, side - 30, 26), Theme.Text, Theme.Left); Theme.Draw(g, Day.ToString("D"), Theme.Font, new Rectangle(p.X + 16, 38, side - 30, 20), Theme.Sub, Theme.Left);
            List<CalEvent.Hit> t; list = new Rectangle(p.X + 10, 68, side - 20, Math.Max(0, Height - 80)); if (!days.TryGetValue(Day, out t)) { Theme.Draw(g, "Nothing planned. Double-click a day or press Enter to add something.", Theme.Font, new Rectangle(p.X + 16, 72, side - 32, 60), Theme.Sub, Theme.Wrap); tall = 0; return; } g.SetClip(list); Theme.ClipText = true; int y = list.Y - scroll; try
            {
                foreach (CalEvent.Hit h in t)
                {
                    int nh = h.Event.Note.Length == 0 ? 0 : Math.Min(80, TextRenderer.MeasureText(h.Event.Note, Theme.Small, new Size(list.Width - 28, 1000), Theme.Wrap).Height + 4); Rectangle c = new Rectangle(list.X, y, list.Width, 48 + nh); Rectangle v = Rectangle.Intersect(c, list); if (v.Height > 0) { if (v == hotR) Theme.Fill(g, Theme.Hover, c, rad); Theme.Fill(g, h.Event.Color, new Rectangle(c.X + 4, c.Y + 7, 4, c.Height - 14), 2); Theme.Draw(g, h.Event.Title, Theme.Bold, new Rectangle(c.X + 16, c.Y + 5, c.Width - 22, 20), Theme.Text, Theme.Left); Theme.Draw(g, h.Event.When(h.At) + (h.Event.Repeat > 0 ? "  -  " + CalEvent.Repeats[h.Event.Repeat].ToLowerInvariant() : ""), Theme.Small, new Rectangle(c.X + 16, c.Y + 25, c.Width - 22, 18), Theme.Sub, Theme.Left); if (nh > 0) Theme.Draw(g, h.Event.Note, Theme.Small, new Rectangle(c.X + 16, c.Y + 43, c.Width - 24, nh), Theme.Text, Theme.Wrap); chips.Add(new KeyValuePair<Rectangle, CalEvent.Hit>(v, h)); } y += c.Height + 4;
                }
            }
            finally { Theme.ClipText = false; g.ResetClip(); } tall = y + scroll - list.Y;
        }
        void Chip(Graphics g, Rectangle r, CalEvent.Hit h, Font f, string s) { Color c = h.Event.Color; Theme.Fill(g, Color.FromArgb(r == hotR ? 150 : 95, c), r, Theme.Radius(4)); Theme.Fill(g, c, new Rectangle(r.X, r.Y, 3, r.Height), 0); Theme.Draw(g, s, f, new Rectangle(r.X + 7, r.Y, r.Width - 9, r.Height), Theme.Text, Theme.Left); chips.Add(new KeyValuePair<Rectangle, CalEvent.Hit>(r, h)); }
        int At(Point p, out Rectangle r) { for (int i = 0; i < chips.Count; i++) if (chips[i].Key.Contains(p)) { r = chips[i].Key; return i; } r = Rectangle.Empty; return -1; }
        DateTime? DayAt(Point p) { for (int i = 0; i < 42; i++) if (Cell(i).Contains(p)) return CalEvent.First(Month).AddDays(i); return null; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Rectangle r; At(e.Location, out r); if (r != hotR) { hotR = r; Cursor = r.IsEmpty ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (list.Contains(e.Location)) { scroll = Util.Clamp(scroll - Math.Sign(e.Delta) * 48, 0, Math.Max(0, tall - list.Height)); Invalidate(); } else Turn(e.Delta > 0 ? -1 : 1); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); Rectangle r; int i = At(e.Location, out r); if (i >= 0) { CalEvent.Hit h = chips[i].Value; if (e.Button == MouseButtons.Left) { if (h.At.Date != Day) Go(h.At.Date); Edit(h); } else if (e.Button == MouseButtons.Right) { ContextMenuStrip m = Ui.Menu(); Ui.Item(m.Items, "Edit...", "props", delegate { Edit(h); }).Font = Theme.Bold; Ui.Item(m.Items, "Delete", "delete", delegate { Delete(h); }); m.Show(this, e.Location); } return; }
            DateTime? d = DayAt(e.Location); if (d == null) return; if (d.Value != Day) Go(d.Value); if (e.Button == MouseButtons.Right) { ContextMenuStrip m = Ui.Menu(); DateTime v = d.Value; Ui.Item(m.Items, "New event...", "add", delegate { Create(v); }); m.Show(this, e.Location); }
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); Rectangle r; if (e.Button == MouseButtons.Left && At(e.Location, out r) < 0 && (DayAt(e.Location) != null || list.Contains(e.Location))) { DateTime v = Day; BeginInvoke(new MethodInvoker(delegate { Create(v); })); } }
    }

    /// <summary>A month to pick a date from.</summary>
    internal class DatePick : FlatButton
    {
        DateTime day; public event MethodInvoker Picked; public DatePick(DateTime d) { Chevron = true; AlignLeft = true; Width = 250; Day = d; } public DateTime Day { get { return day; } set { day = value.Date; Text = day.ToString("D"); } }
        protected override void OnClick(EventArgs e) { ToolStripDropDown d = new ToolStripDropDown(); d.Padding = new Padding(1); d.BackColor = Theme.Surface; Page p = new Page(day); ToolStripControlHost h = new ToolStripControlHost(p); h.Margin = h.Padding = Padding.Empty; h.AutoSize = false; h.Size = p.Size; d.Items.Add(h); p.Chosen += delegate(DateTime v) { d.Close(); Day = v; if (Picked != null) Picked(); }; d.Show(this, 0, Height + 2); p.Focus(); }
        class Page : Control
        {
            DateTime month, day; int hot = -1; const int C = 34; public event Setter<DateTime> Chosen; public Page(DateTime d) { day = d; month = new DateTime(d.Year, d.Month, 1); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); Size = new Size(C * 7 + 16, 34 + 22 + 28 * 6 + 10); }
            Rectangle Cell(int i) { return new Rectangle(8 + i % 7 * C + 2, 56 + i / 7 * 28, C - 4, 26); } Rectangle Nav(int i) { return new Rectangle(Width - 70 + i * 32, 4, 28, 26); }
            protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; g.Clear(Theme.Surface); Theme.Draw(g, month.ToString("y"), Theme.Bold, new Rectangle(14, 4, 160, 26), Theme.Text, Theme.Left); Ico.DrawGlyph(g, "left", Nav(0), 14, Theme.Text); Ico.DrawGlyph(g, "right", Nav(1), 14, Theme.Text); DateTime f = CalEvent.First(month); for (int i = 0; i < 7; i++) Theme.Draw(g, CalEvent.DayName(i), Theme.Small, new Rectangle(8 + i * C, 34, C, 20), Theme.Sub, Theme.Center); for (int i = 0; i < 42; i++) { DateTime d = f.AddDays(i); Rectangle r = Cell(i); if (d == day) Theme.Fill(g, Theme.Accent, r, Theme.Radius(6)); else if (i == hot) Theme.Fill(g, Theme.Hover, r, Theme.Radius(6)); Theme.Draw(g, "" + d.Day, d == DateTime.Today ? Theme.Bold : Theme.Font, r, d == day ? Theme.OnAccent : d.Month == month.Month ? Theme.Text : Theme.Sub, Theme.Center); } }
            protected override void OnMouseMove(MouseEventArgs e) { int h = -1; for (int i = 0; i < 42; i++) if (Cell(i).Contains(e.Location)) h = i; if (h != hot) { hot = h; Invalidate(); } }
            protected override void OnMouseWheel(MouseEventArgs e) { month = month.AddMonths(e.Delta > 0 ? -1 : 1); Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { for (int i = 0; i < 2; i++) if (Nav(i).Contains(e.Location)) { month = month.AddMonths(i * 2 - 1); Invalidate(); return; } if (hot >= 0) Chosen(CalEvent.First(month).AddDays(hot)); }
        }
    }

    /// <summary>Everything about one entry.</summary>
    internal class EventDialog : ChromeForm
    {
        readonly CalEvent ev; readonly TextField title = new TextField("What is it?", null), from = new TextField("", null), to = new TextField("", null); readonly TextBox note = new TextBox(); readonly DatePick day; readonly Toggle all; string paper;
        static bool Clock(string s, out TimeSpan t) { DateTime d; t = TimeSpan.Zero; s = s.Trim(); int h; if (int.TryParse(s, out h) && h >= 0 && h < 24) { t = TimeSpan.FromHours(h); return true; } if (!DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out d) || d.Date != DateTime.MinValue) return false; t = d.TimeOfDay; return true; }
        static string Clock(TimeSpan t) { return DateTime.MinValue.Add(TimeSpan.FromMinutes((t.TotalMinutes + 1440) % 1440)).ToString("t"); }
        void Step(TextField f, bool both) { f.Width = 96; f.Box.KeyDown += delegate(object o, KeyEventArgs e) { TimeSpan t; if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down || !Clock(f.Text, out t)) return; e.SuppressKeyPress = true; Shift(f, both, t.Add(TimeSpan.FromMinutes(e.KeyCode == Keys.Up ? 15 : -15))); }; TimeSpan last; Clock(f.Text, out last); f.Box.Leave += delegate { TimeSpan t; if (!Clock(f.Text, out t)) { f.Text = Clock(start); return; } if (both && t != start) Shift(f, true, t); else f.Text = Clock(t); }; }
        TimeSpan start; void Shift(TextField f, bool both, TimeSpan t) { TimeSpan end; if (both && Clock(to.Text, out end)) to.Text = Clock(end + (t - start)); f.Text = Clock(t); if (both) Clock(f.Text, out start); }
        public EventDialog(CalEvent e, bool fresh)
        {
            ev = e; paper = e.Paper; Text = fresh ? "New event" : "Edit event"; SetIcon("clock"); Resizable = ShowMin = ShowInTaskbar = false; ClientSize = new Size(580, Math.Min(606, Screen.PrimaryScreen.WorkingArea.Height)); StartPosition = FormStartPosition.CenterParent; SettingsPage p = new SettingsPage(); start = e.Start.TimeOfDay; title.Width = 330; title.Text = e.Title; title.Box.MaxLength = 200; p.Row("Title", null, title); day = new DatePick(e.Start); p.Row("Date", null, day);
            all = new Toggle(e.AllDay); p.Row("All day", null, all); from.Text = Clock(start); to.Text = Clock(start.Add(TimeSpan.FromMinutes(e.Length))); Step(from, true); Step(to, false); Panel h = new GlassPanel(); h.BackColor = Theme.Back; h.Size = new Size(222, 30); TextLabel dash = new TextLabel("to"); dash.SetBounds(103, 6, 20, 20); to.Left = 126; h.Controls.AddRange(new Control[] { from, dash, to }); p.Row("Time", "Up and Down change it by 15 minutes", h); all.Changed += delegate { from.Enabled = to.Enabled = !all.Checked; }; from.Enabled = to.Enabled = !e.AllDay;
            Dropdown rep = new Dropdown(CalEvent.Repeats, e.Repeat); rep.Width = 250; p.Row("Repeat", null, rep); Dropdown rem = new Dropdown(CalEvent.Reminders_, Math.Max(0, Array.IndexOf(CalEvent.RemindAt, e.Remind))); rem.Width = 290; p.Row("Pop-up on the desktop", null, rem);
            Panel cs = new GlassPanel(); cs.BackColor = Theme.Back; int x = 0; foreach (string s in new string[] { "", "#2F6BFF", "#1FA37A", "#D8871E", "#D83A4E", "#8B52D6", "#6B7688" }) { string v = s; Swatch w = new Swatch(Theme.Parse(s, Theme.Accent)); w.Left = x; x += 36; w.Selected = Util.Same(s, paper); w.Click += delegate { paper = v; foreach (Control c in cs.Controls) { ((Swatch)c).Selected = c == w; c.Invalidate(); } }; cs.Controls.Add(w); } cs.Size = new Size(x - 6, 30); p.Row("Colour", null, cs);
            note.Multiline = true; note.AcceptsReturn = true; note.ScrollBars = ScrollBars.Vertical; note.BorderStyle = BorderStyle.FixedSingle; note.Size = new Size(330, 80); note.Text = e.Note; note.BackColor = Theme.Surface; note.ForeColor = Theme.Text; note.Font = Theme.Font; p.Row("Notes", null, note);
            Panel foot = new GlassPanel(); foot.BackColor = Theme.Back; foot.Dock = DockStyle.Bottom; foot.Height = 54; FlatButton ok = new FlatButton("Save", null, null), no = new FlatButton("Cancel", null, null); ok.Primary = true; ok.Width = no.Width = 92; no.DialogResult = DialogResult.Cancel; no.Location = new Point(ClientSize.Width - 24 - 92, 10); ok.Location = new Point(no.Left - 100, 10); foot.Controls.AddRange(new Control[] { ok, no }); if (!fresh) { FlatButton del = new FlatButton("Delete", "delete", delegate { if (CalendarWindow.Delete(this, ev)) DialogResult = DialogResult.OK; }); del.Location = new Point(24, 10); foot.Controls.Add(del); }
            Controls.Add(p); Controls.Add(foot); p.BringToFront(); CancelButton = no; ActiveControl = title.Box; title.Box.KeyDown += delegate(object o, KeyEventArgs k) { if (k.KeyCode == Keys.Enter) { k.SuppressKeyPress = true; ok.PerformClick(); } }; Shown += delegate { note.BackColor = Theme.Surface; title.Box.Focus(); };
            ok.Click += delegate
            {
                TimeSpan a, b; if (title.Text.Trim().Length == 0) { Msg.Show(this, Text, "Give the event a title first.", "info"); title.Box.Focus(); return; } if (!Clock(from.Text, out a) || !Clock(to.Text, out b)) { Msg.Show(this, Text, "Type the times like " + Clock(TimeSpan.FromMinutes(870)) + ".", "info"); return; }
                CalEvent n = new CalEvent(); n.Id = ev.Id; n.Title = title.Text.Trim(); n.Note = note.Text.Trim(); n.AllDay = all.Checked; n.Start = day.Day + (n.AllDay ? TimeSpan.Zero : a); n.Length = n.AllDay ? 0 : (int)((b - a).TotalMinutes + 1440) % 1440; n.Repeat = rep.Index; n.Remind = CalEvent.RemindAt[rem.Index]; n.Paper = paper; string err = CalEvent.Store(n, false); if (err != null) { Msg.Show(this, "Calendar", err, "error"); return; } ev.Start = n.Start; DialogResult = DialogResult.OK;
            };
        }
    }
}
