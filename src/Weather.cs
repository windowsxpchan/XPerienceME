using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

namespace XPerienceME
{
    /// <summary>Small downloads. Windows XP can't open modern encrypted connections, so the built-in sources all answer over plain HTTP.</summary>
    internal static class Net
    {
        public static byte[] Get(string url)
        {
            Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https") throw new IOException("That isn't a web address.");
            try
            {
                HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.UserAgent = "XPerienceME"; q.Timeout = q.ReadWriteTimeout = 15000; q.MaximumAutomaticRedirections = 4; q.AutomaticDecompression = DecompressionMethods.GZip; // .NET 2.0 misreads what servers call "deflate"
                using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream m = new MemoryStream())
                {
                    byte[] b = new byte[16384]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 4 << 20) throw new IOException("The answer was too long."); } return m.ToArray();
                }
            }
            catch (WebException e)
            {
                if (e.Status == WebExceptionStatus.SecureChannelFailure || e.Status == WebExceptionStatus.TrustFailure || e.Status == WebExceptionStatus.SendFailure) throw new IOException("This address needs a newer secure connection than Windows XP has.", e);
                throw new IOException(e.Status == WebExceptionStatus.NameResolutionFailure || e.Status == WebExceptionStatus.ConnectFailure ? "No internet connection." : e.Status == WebExceptionStatus.Timeout ? "The server took too long to answer." : "The server didn't answer properly.", e);
            }
        }
        /// <summary>The unencrypted address of a page or picture. Sites that insist on encryption send Windows XP away, and that is reported.</summary>
        public static string Plain(string url) { return Environment.OSVersion.Version.Major < 6 && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "http://" + url.Substring(8) : url; }
        /// <summary>Runs work off the window's thread, then finishes on it. The second step gets null, or what went wrong.</summary>
        public static void Work(Control ui, MethodInvoker work, Setter<string> done)
        {
            Thread t = new Thread(delegate()
            {
                string err = null; try { work(); } catch (IOException e) { err = e.Message; } catch (FormatException) { err = "The answer couldn't be read."; } catch (XmlException) { err = "This address isn't a news feed."; } catch (Exception e) { Log.Error("Download", e); err = "The answer couldn't be read."; } // whatever a server sends, it must never end the shell
                try { if (!ui.IsDisposed && ui.IsHandleCreated) ui.BeginInvoke(new MethodInvoker(delegate { done(err); })); } catch (InvalidOperationException) { } // the window closed meanwhile
            }); t.IsBackground = true; t.Start();
        }
    }

    /// <summary>Just enough JSON for the weather service: objects, lists, text, numbers, true, false and null.</summary>
    internal class Json
    {
        readonly string s; int i; Json(string t) { s = t; }
        public static Dictionary<string, object> Parse(string t) { return (Dictionary<string, object>)new Json(t).Value(0); }
        void Skip() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; if (i >= s.Length) throw new FormatException(); }
        object Value(int deep)
        {
            if (deep > 20) throw new FormatException(); Skip(); char c = s[i];
            if (c == '{') { Dictionary<string, object> d = new Dictionary<string, object>(); i++; Skip(); if (s[i] == '}') { i++; return d; } for (; ; ) { Skip(); string k = Text(); Skip(); if (s[i++] != ':') throw new FormatException(); d[k] = Value(deep + 1); Skip(); char e = s[i++]; if (e == '}') return d; if (e != ',') throw new FormatException(); } }
            if (c == '[') { List<object> l = new List<object>(); i++; Skip(); if (s[i] == ']') { i++; return l; } for (; ; ) { l.Add(Value(deep + 1)); Skip(); char e = s[i++]; if (e == ']') return l; if (e != ',') throw new FormatException(); } }
            if (c == '"') return Text(); int st = i; while (i < s.Length && ",]} \r\n\t".IndexOf(s[i]) < 0) i++; string w = s.Substring(st, i - st); if (w == "null") return null; if (w == "true") return true; if (w == "false") return false; return double.Parse(w, CultureInfo.InvariantCulture);
        }
        string Text()
        {
            if (s[i++] != '"') throw new FormatException(); StringBuilder b = new StringBuilder();
            for (; ; ) { if (i >= s.Length) throw new FormatException(); char c = s[i++]; if (c == '"') return b.ToString(); if (c != '\\') { b.Append(c); continue; } if (i >= s.Length) throw new FormatException(); c = s[i++]; if (c == 'u') { if (i + 4 > s.Length) throw new FormatException(); b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; } else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c); }
        }
    }

    internal class Forecast
    {
        public class Hour { public DateTime At; public int Code, Rain; public bool Day; public double Temp, Wind; }
        public class DayOf { public DateTime Date, Rise, Set; public int Code, Rain; public double High, Low, Uv, Wind; }
        public double Temp, Feels, Humidity, Wind, Pressure; public int Code; public bool Day, Fahrenheit; public TimeSpan Offset; public List<Hour> Hours = new List<Hour>(); public List<DayOf> Days = new List<DayOf>();
        /// <summary>The time at the chosen place.</summary>
        public DateTime Now { get { return DateTime.UtcNow + Offset; } }
        static double Num(object o) { return o == null ? 0 : (double)o; }
        static DateTime Time(object o) { return DateTime.Parse((string)o, CultureInfo.InvariantCulture); }
        public static Forecast Read(string text)
        {
            Dictionary<string, object> j = Json.Parse(text), c = (Dictionary<string, object>)j["current"], h = (Dictionary<string, object>)j["hourly"], d = (Dictionary<string, object>)j["daily"]; Forecast f = new Forecast();
            f.Offset = TimeSpan.FromSeconds(Num(j["utc_offset_seconds"])); f.Fahrenheit = ((string)((Dictionary<string, object>)j["current_units"])["temperature_2m"]).EndsWith("F"); f.Temp = Num(c["temperature_2m"]); f.Feels = Num(c["apparent_temperature"]); f.Humidity = Num(c["relative_humidity_2m"]); f.Wind = Num(c["wind_speed_10m"]); f.Pressure = Num(c["pressure_msl"]); f.Code = (int)Num(c["weather_code"]); f.Day = Num(c["is_day"]) > 0;
            List<object> t = (List<object>)h["time"], a = (List<object>)h["temperature_2m"], b = (List<object>)h["weather_code"], y = (List<object>)h["is_day"], r = (List<object>)h["precipitation_probability"], v = (List<object>)h["wind_speed_10m"];
            for (int i = 0; i < t.Count && i < a.Count && i < b.Count && i < y.Count && i < r.Count && i < v.Count; i++) { Hour k = new Hour(); k.At = Time(t[i]); k.Temp = Num(a[i]); k.Code = (int)Num(b[i]); k.Day = Num(y[i]) > 0; k.Rain = (int)Num(r[i]); k.Wind = Num(v[i]); f.Hours.Add(k); }
            t = (List<object>)d["time"]; a = (List<object>)d["temperature_2m_max"]; b = (List<object>)d["weather_code"]; y = (List<object>)d["temperature_2m_min"]; r = (List<object>)d["precipitation_probability_max"]; v = (List<object>)d["wind_speed_10m_max"]; List<object> up = (List<object>)d["sunrise"], down = (List<object>)d["sunset"], uv = (List<object>)d["uv_index_max"]; for (int i = 0; i < t.Count && i < a.Count && i < b.Count && i < y.Count && i < r.Count && i < v.Count && i < up.Count && i < down.Count && i < uv.Count; i++) { DayOf k = new DayOf(); k.Date = Time(t[i]); k.High = Num(a[i]); k.Low = Num(y[i]); k.Code = (int)Num(b[i]); k.Rain = (int)Num(r[i]); k.Wind = Num(v[i]); k.Uv = Num(uv[i]); k.Rise = up[i] == null ? DateTime.MinValue : Time(up[i]); k.Set = down[i] == null ? DateTime.MinValue : Time(down[i]); f.Days.Add(k); }
            return f;
        }
    }

    /// <summary>The weather at the place the user picked, from Open-Meteo. Nothing is requested until they pick one.</summary>
    internal static class Weather
    {
        public static Forecast Now; public static string Error; public static event MethodInvoker Changed; public static bool Busy;
        static DateTime good, tried; static string have = ""; static Control ui; static System.Windows.Forms.Timer timer;
        public static bool Chosen { get { return Settings.WeatherAt.Length > 0; } }
        static bool Fahrenheit { get { if (Settings.WeatherUnits != 0) return Settings.WeatherUnits == 2; try { return !RegionInfo.CurrentRegion.IsMetric; } catch (ArgumentException) { return false; } } }
        static string Key { get { return Settings.WeatherAt + (Fahrenheit ? "F" : "C"); } }
        static string Cache { get { return Path.Combine(Settings.Dir, "weather.txt"); } }
        public static void Start(Control c)
        {
            ui = c; string s = Util.ReadShared(Cache); int nl = s == null ? -1 : s.IndexOf('\n');
            if (nl > 0 && s.Substring(0, nl) == Key) try { Now = Forecast.Read(s.Substring(nl + 1)); good = File.GetLastWriteTimeUtc(Cache); have = Key; if ((DateTime.UtcNow - good).TotalHours > 6) Now = null; } catch (FormatException) { Now = null; } catch (InvalidCastException) { Now = null; } catch (KeyNotFoundException) { Now = null; }
            timer = new System.Windows.Forms.Timer(); timer.Interval = 60000; timer.Tick += delegate { Check(false); }; timer.Start(); Check(false);
        }
        static void Tell() { if (Changed != null) Changed(); }
        /// <summary>Asks for new figures when the old ones are half an hour old, belong to another place, or the user wants them.</summary>
        public static void Check(bool now)
        {
            if (ui == null || Busy) return; string key = Key; if (key != have) { Now = null; Error = null; good = tried = DateTime.MinValue; have = key; Tell(); } if (!Chosen || !Settings.ShowWidgets) return; if ((DateTime.UtcNow - good).TotalHours > 6 && Now != null) { Now = null; Tell(); }
            if (!now && ((DateTime.UtcNow - good).TotalMinutes < 30 || (DateTime.UtcNow - tried).TotalMinutes < 5)) return; tried = DateTime.UtcNow; Busy = true; string[] at = Settings.WeatherAt.Split(','); if (at.Length != 2) { Busy = false; return; }
            string url = "http://api.open-meteo.com/v1/forecast?latitude=" + Uri.EscapeDataString(at[0]) + "&longitude=" + Uri.EscapeDataString(at[1]) + "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m,pressure_msl&hourly=temperature_2m,weather_code,is_day,precipitation_probability,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,uv_index_max,precipitation_probability_max,wind_speed_10m_max&timezone=auto&forecast_days=10" + (Fahrenheit ? "&temperature_unit=fahrenheit&wind_speed_unit=mph" : "");
            Forecast f = null; Net.Work(ui, delegate { string t = Encoding.UTF8.GetString(Net.Get(url)); f = Forecast.Read(t); try { File.WriteAllText(Cache, key + "\n" + t); } catch (UnauthorizedAccessException) { } }, delegate(string err) { Busy = false; if (key != Key) { Check(true); return; } Error = err; if (err == null) { Now = f; good = DateTime.UtcNow; } else Log.Write("Weather: " + err); Tell(); });
        }
        public static string Degrees(double t) { return ((int)Math.Round(t)).ToString(CultureInfo.CurrentCulture) + "°"; }
        public static string Words(int c, bool day)
        {
            if (c == 0) return day ? "Sunny" : "Clear"; if (c == 1) return day ? "Mostly sunny" : "Mostly clear"; if (c == 2) return "Partly cloudy"; if (c == 3) return "Cloudy"; if (c < 50) return "Fog"; if (c < 58) return "Drizzle"; if (c == 66 || c == 67) return "Freezing rain"; if (c < 70) return c == 61 ? "Light rain" : c == 65 ? "Heavy rain" : "Rain"; if (c < 80) return c == 71 ? "Light snow" : c == 75 ? "Heavy snow" : "Snow"; if (c < 85) return "Showers"; if (c < 90) return "Snow showers"; return "Thunderstorm";
        }
        public static string Icon(int c, bool day) { return c == 0 ? day ? "w-sun" : "w-moon" : c < 3 ? day ? "w-partly" : "w-partly-night" : c == 3 ? "w-cloud" : c < 50 ? "w-fog" : c < 70 || c >= 80 && c < 85 ? "w-rain" : c < 90 ? "w-snow" : "w-storm"; }
    }

    internal class Story { public string Title = "", Link = "", Image = "", Summary = "", Body = ""; public DateTime When; }

    /// <summary>Headlines from an RSS or Atom feed the user chose.</summary>
    internal static class News
    {
        // Every source here serves whole stories and their pictures in a way Windows XP can still open.
        public static readonly string[] Sources = { "CBS News: top stories|http://www.cbsnews.com/latest/rss/main", "CBS News: world|http://www.cbsnews.com/latest/rss/world", "CBS News: US|http://www.cbsnews.com/latest/rss/us", "CBS News: technology|http://www.cbsnews.com/latest/rss/technology", "CBS News: health|http://www.cbsnews.com/latest/rss/health", "CBS News: science|http://www.cbsnews.com/latest/rss/science", "IGN: games|http://feeds.feedburner.com/ign/games-all", "IGN: films|http://feeds.feedburner.com/ign/movies-articles" };
        public static List<Story> Stories = new List<Story>(); public static string Error; public static bool Busy; static string have = ""; static DateTime got;
        public static string Name { get { foreach (string s in Sources) if (s.EndsWith("|" + Settings.NewsFeed)) return s.Split('|')[0]; Uri u; return Uri.TryCreate(Settings.NewsFeed, UriKind.Absolute, out u) ? u.Host : "News"; } }
        public static void Check(Control ui, bool now, MethodInvoker changed)
        {
            string url = Settings.NewsFeed; if (url != have) { Stories = new List<Story>(); foreach (Bitmap b in thumbs.Values) if (b != null && b != NoPicture) b.Dispose(); thumbs.Clear(); Error = null; have = url; got = DateTime.MinValue; } if (url.Length == 0 || Busy || !now && (DateTime.UtcNow - got).TotalMinutes < 15) return;
            Busy = true; List<Story> l = null; Net.Work(ui, delegate { try { byte[] b = Net.Get(url); l = Read(b); try { File.WriteAllBytes(Cache, b); } catch (UnauthorizedAccessException) { } } finally { Busy = false; } }, delegate(string err) { if (url != Settings.NewsFeed) return; Error = err; if (err == null) { Stories = l; got = DateTime.UtcNow; } else Log.Write("News: " + err); changed(); });
        }
        static string Child(XmlNode n, string name) { foreach (XmlNode c in n.ChildNodes) if (c.LocalName == name) return c.InnerText; return ""; }
        static string Plain(string s) { return Regex.Replace(Html.Decode(Html.Decode(Regex.Replace(s, "<[^>]*>", ""))), @"\s+", " ").Trim(); }
        static string Cache { get { return Path.Combine(Settings.Dir, "news.xml"); } }
        /// <summary>The headlines last downloaded, for the window that shows a story.</summary>
        public static List<Story> Saved() { try { return Read(File.ReadAllBytes(Cache)); } catch (IOException) { } catch (XmlException) { } catch (UnauthorizedAccessException) { } return new List<Story>(); }
        static readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>(); public static readonly Bitmap NoPicture = new Bitmap(1, 1); public const int ThumbW = 72, ThumbH = 50;
        /// <summary>A small picture for a headline, null while it loads, or NoPicture.</summary>
        public static Bitmap Thumb(Control ui, Story s, MethodInvoker changed)
        {
            string url = s.Image.Length > 0 ? s.Image : s.Link; Bitmap b; if (thumbs.TryGetValue(url, out b)) return b; thumbs[url] = null; string feed = have; Bitmap t = null;
            Net.Work(ui, delegate { using (Bitmap i = Article.Picture(s.Image.Length > 0 ? s.Image : Article.Lead(s.Link), 1600)) if (i != null) { t = new Bitmap(ThumbW, ThumbH); float k = Math.Max(ThumbW / (float)i.Width, ThumbH / (float)i.Height); using (Graphics g = Graphics.FromImage(t)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, (ThumbW - i.Width * k) / 2, (ThumbH - i.Height * k) / 3, i.Width * k, i.Height * k); } } }, delegate { if (feed != have) { if (t != null) t.Dispose(); return; } thumbs[url] = t ?? NoPicture; changed(); }); return null;
        }
        static string Picture(XmlNode n)
        {
            foreach (XmlNode x in n.ChildNodes)
            {
                XmlElement e = x as XmlElement; if (e == null) continue; string u = e.GetAttribute("url"), type = e.GetAttribute("type"), name = e.LocalName; bool pic = type.StartsWith("image") || e.GetAttribute("medium") == "image" || type.Length == 0 && Regex.IsMatch(u, @"\.(jpe?g|png|gif)", RegexOptions.IgnoreCase);
                if ((name == "content" || name == "enclosure") && u.Length > 0 && pic || name == "thumbnail" && u.Length > 0) return u; if (name == "image") { string i = e.InnerText.Trim(); if (i.StartsWith("http") && i.IndexOf(' ') < 0) return i; } if (name == "group") { string i = Picture(e); if (i.Length > 0) return i; }
            }
            return "";
        }
        public static List<Story> Read(byte[] b)
        {
            XmlDocument d = new XmlDocument(); d.XmlResolver = null; XmlReaderSettings o = new XmlReaderSettings(); o.XmlResolver = null; o.ProhibitDtd = true; using (MemoryStream m = new MemoryStream(b)) using (XmlReader r = XmlReader.Create(m, o)) d.Load(r); List<Story> l = new List<Story>();
            foreach (XmlNode n in d.SelectNodes("//*[local-name()='item' or local-name()='entry']"))
            {
                Story s = new Story(); s.Title = Plain(Child(n, "title")); s.Link = Child(n, "link").Trim(); if (s.Link.Length == 0) foreach (XmlNode c in n.ChildNodes) if (c.LocalName == "link" && c.Attributes["href"] != null) { s.Link = c.Attributes["href"].Value; break; }
                string w = Child(n, "pubDate"); if (w.Length == 0) w = Child(n, "published"); if (w.Length == 0) w = Child(n, "updated"); w = w.Trim().Replace(" EST", " -0500").Replace(" EDT", " -0400"); DateTime t; if (DateTime.TryParse(w, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)) s.When = t; s.Summary = Child(n, "description"); if (s.Summary.Length == 0) s.Summary = Child(n, "summary"); foreach (XmlNode c in n.ChildNodes) if ((c.LocalName == "encoded" || c.LocalName == "content") && c.InnerText.Length > s.Body.Length) s.Body = c.InnerText; s.Image = Picture(n); if (s.Image.Length == 0) { Match i = Regex.Match(s.Body + s.Summary, "<img[^>]*?\\ssrc=[\"']([^\"']+)"); if (i.Success) s.Image = Html.Decode(i.Groups[1].Value); } if (s.Title.Length > 0) l.Add(s); if (l.Count == 60) break;
            }
            if (l.Count == 0) throw new IOException("This address has no headlines."); Predicate<Story> video = delegate(Story s) { return s.Link.IndexOf("/video/") > 0 || s.Link.IndexOf("/videos/") > 0; }; // videos can't play here, so they only fill gaps
            if (l.Count - l.FindAll(video).Count >= 6) l.RemoveAll(video); if (l.Count > 20) l.RemoveRange(20, l.Count - 20); return l;
        }
        public static string Ago(DateTime t) { if (t == DateTime.MinValue) return ""; TimeSpan a = DateTime.UtcNow - t; return a.TotalMinutes < 60 ? Math.Max(1, (int)a.TotalMinutes) + " min ago" : a.TotalHours < 24 ? (int)a.TotalHours + " h ago" : (int)a.TotalDays + (a.TotalDays < 2 ? " day ago" : " days ago"); }
        public static void Open(string link) { Uri u; if (Uri.TryCreate(link, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https")) Shell.Start(null, u.AbsoluteUri, "", null, null); }
    }

    /// <summary>"/weather": finds a town and remembers it.</summary>
    internal class PlaceDialog : ChromeForm
    {
        readonly TextField box = new TextField("Town or city", "search"); readonly FlatButton go; readonly TextLabel note = new TextLabel("Type a town or city and press Enter."); readonly List<Control> found = new List<Control>(); int search;
        public PlaceDialog()
        {
            Text = "Choose a place"; SetIcon("w-partly"); Resizable = false; ClientSize = new Size(460, 420); go = new FlatButton("Search", null, delegate { Find(); }); go.Primary = true; go.SetBounds(356, TitleH + 10, 82, 32); box.SetBounds(22, TitleH + 10, 326, 32); note.Muted = true; note.SetBounds(22, TitleH + 54, 416, 24);
            TextLabel about = new TextLabel("The town you type and the place you pick are sent to Open-Meteo.com, unencrypted because Windows XP can't use its secure address. Nothing else is sent."); about.Muted = true; about.SetBounds(22, 364, 416, 48); FlatButton c = new FlatButton("Cancel", null, delegate { Close(); }); c.Visible = false; Controls.AddRange(new Control[] { box, go, note, about, c }); AcceptButton = go; CancelButton = c; ActiveControl = box.Box; Shown += delegate { Native.ForceForeground(Handle); box.Box.Focus(); };
        }
        void Find()
        {
            string q = box.Text.Trim(); if (q.Length < 2) return; int id = ++search; foreach (Control c in found) { Controls.Remove(c); c.Dispose(); } found.Clear(); note.Text = "Searching..."; List<string[]> l = new List<string[]>();
            Net.Work(this, delegate
            {
                object r; if (!Json.Parse(Encoding.UTF8.GetString(Net.Get("http://geocoding-api.open-meteo.com/v1/search?count=6&name=" + Uri.EscapeDataString(q)))).TryGetValue("results", out r)) return;
                foreach (object o in (List<object>)r) { Dictionary<string, object> d = (Dictionary<string, object>)o; object a, n; string w = d.TryGetValue("admin1", out a) && a != null ? (string)a : ""; if (d.TryGetValue("country", out n) && n != null) w += (w.Length > 0 ? ", " : "") + n; l.Add(new string[] { (string)d["name"], w, ((double)d["latitude"]).ToString("0.##", CultureInfo.InvariantCulture) + "," + ((double)d["longitude"]).ToString("0.##", CultureInfo.InvariantCulture) }); }
            }, delegate(string err)
            {
                if (id != search) return; note.Text = err ?? (l.Count == 0 ? "No place with that name was found." : "Which one?"); int y = TitleH + 82;
                foreach (string[] f in l) { string[] p = f; FlatButton b = new FlatButton((p[0] + (p[1].Length > 0 ? "  -  " + p[1] : "")).Replace("&", "&&"), null, delegate { Settings.Load(); Settings.WeatherPlace = p[0]; Settings.WeatherAt = p[2]; Settings.ShowWidgets = true; Settings.Save(); Close(); }); b.AlignLeft = true; b.SetBounds(22, y, 416, 34); y += 39; found.Add(b); Controls.Add(b); }
            });
        }
    }
}
