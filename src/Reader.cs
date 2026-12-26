using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>A forgiving HTML parser: enough to find the story in a web page. Nothing in the page ever runs.</summary>
    internal class Html
    {
        public string Tag = "", Attrs = "", Text; public Html Up; public List<Html> Kids = new List<Html>(); public double Score;
        const string Void = " area base br col embed hr img input link meta param source track wbr ", Raw = " script style noscript svg template iframe textarea object ";
        static readonly Dictionary<string, string> named = Names();
        static Dictionary<string, string> Names()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(); string[] p = "amp & lt < gt > quot \" apos ' nbsp \u00A0 rsquo \u2019 lsquo \u2018 rdquo \u201D ldquo \u201C ndash \u2013 mdash \u2014 hellip \u2026 bull \u2022 middot \u00B7 copy \u00A9 reg \u00AE trade \u2122 deg \u00B0 pound \u00A3 euro \u20AC cent \u00A2 yen \u00A5 eacute \u00E9 egrave \u00E8 aacute \u00E1 agrave \u00E0 iacute \u00ED oacute \u00F3 uacute \u00FA ntilde \u00F1 ccedil \u00E7 auml \u00E4 ouml \u00F6 uuml \u00FC szlig \u00DF frac12 \u00BD times \u00D7".Split(' ');
            for (int i = 0; i + 1 < p.Length; i += 2) d[p[i]] = p[i + 1]; return d;
        }
        public static string Decode(string s)
        {
            return s.IndexOf('&') < 0 ? s : Regex.Replace(s, "&(#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[a-zA-Z0-9]{2,8});", delegate(Match m)
            {
                string k = m.Groups[1].Value, v; if (k[0] != '#') return named.TryGetValue(k, out v) ? v : m.Value; bool hex = k[1] == 'x' || k[1] == 'X'; int c = int.Parse(k.Substring(hex ? 2 : 1), hex ? NumberStyles.HexNumber : NumberStyles.None); return c < 32 || c > 0x10FFFF || c >= 0xD800 && c < 0xE000 ? " " : char.ConvertFromUtf32(c);
            });
        }
        public string Attr(string name) { Match m = Regex.Match(Attrs, "(?:^|\\s)" + name + "\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s\"'>]+))", RegexOptions.IgnoreCase); return m.Success ? Decode(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).Trim() : ""; }
        public static Html Parse(string s)
        {
            Html root = new Html(), at = root; int i = 0, deep = 0;
            while (i < s.Length)
            {
                int lt = s.IndexOf('<', i); if (lt < 0) lt = s.Length; if (lt > i) at.Add("", null, s.Substring(i, lt - i)); if (lt >= s.Length) break; i = lt;
                if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0) { int e = s.IndexOf("-->", i + 4, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 3; continue; }
                int n = i + 1; bool shut = n < s.Length && s[n] == '/'; if (shut) n++; int a = n; while (n < s.Length && (char.IsLetterOrDigit(s[n]) || s[n] == '-')) n++;
                if (n == a) { if (n < s.Length && (s[n] == '!' || s[n] == '?')) { int e = s.IndexOf('>', n); i = e < 0 ? s.Length : e + 1; } else { at.Add("", null, "<"); i++; } continue; }
                string tag = s.Substring(a, n - a).ToLowerInvariant(); int end = n; char q = '\0'; while (end < s.Length && (q != '\0' || s[end] != '>')) { char c = s[end]; if (q != '\0') { if (c == q) q = '\0'; } else if ((c == '"' || c == '\'') && s[end - 1] == '=') q = c; end++; }
                string attrs = s.Substring(n, end - n); i = Math.Min(s.Length, end + 1);
                if (shut) { int up = 0; Html t = at; while (t != root && t.Tag != tag) { t = t.Up; up++; } if (t != root) { at = t.Up; deep -= up + 1; } continue; }
                if (Raw.IndexOf(" " + tag + " ") >= 0) { if (attrs.EndsWith("/")) continue; int e = s.IndexOf("</" + tag, i, StringComparison.OrdinalIgnoreCase); if (e < 0) { i = s.Length; break; } e = s.IndexOf('>', e); i = e < 0 ? s.Length : e + 1; continue; }
                if ((tag == "p" || tag == "li") && at.Tag == tag) { at = at.Up; deep--; } Html k = at.Add(tag, attrs, null); if (Void.IndexOf(" " + tag + " ") < 0 && !attrs.EndsWith("/") && deep < 200) { at = k; deep++; }
            }
            return root;
        }
        Html Add(string tag, string attrs, string text) { Html k = new Html(); k.Tag = tag; k.Attrs = attrs ?? ""; k.Text = text; k.Up = this; Kids.Add(k); return k; }
        static readonly Regex junk = new Regex(@"(^|[\s_-])(ads?|advert\w*|related|recirc\w*|promo\w*|newsletter\w*|share|sharing|social|comments?|footer|sidebar|breadcrumbs?|subscribe\w*|cookie\w*|consent|recommend\w*|trending|most-popular|print-only|hidden|toolbar|byline|tags)([\s_-]|$)", RegexOptions.IgnoreCase);
        public bool Junk { get { if (Tag.Length == 0) return false; if (Tag == "nav" || Tag == "aside" || Tag == "footer" || Tag == "form" || Tag == "button" || Tag == "head" || Tag == "select") return true; return Attrs.Length > 0 && Tag != "body" && Tag != "html" && Tag != "img" && Tag != "p" && (junk.IsMatch(Attr("class")) || junk.IsMatch(Attr("id"))); } }
        public int Length { get { if (Text != null) return Text.Trim().Length; int n = 0; foreach (Html k in Kids) n += k.Length; return n; } }
        /// <summary>The part of the page with the most text in paragraphs.</summary>
        public Html Story()
        {
            Html best = null; Rate(this, ref best); if (best == null) return null; Html u = best.Up; if (u != null && u.Kids.Exists(delegate(Html k) { return k.Tag == "p" && k.Length > 60; }) && u.Tag != "body") return u; return best;
        }
        static void Rate(Html n, ref Html best)
        {
            if (n.Junk) return; foreach (Html k in n.Kids) { if (k.Tag == "p") { int l = k.Length; if (l > 25) { n.Score += l; if (n.Up != null) n.Up.Score += l / 3.0; } } if (k.Text == null) Rate(k, ref best); } if (n.Tag.Length > 0 && (best == null || n.Score > best.Score) && n.Score > 0) best = n;
        }
        public string Meta(string name) { foreach (Html k in Kids) { if (k.Tag == "meta" && (k.Attr("property") == name || k.Attr("name") == name)) return k.Attr("content"); if (k.Text == null) { string s = k.Meta(name); if (s.Length > 0) return s; } } return ""; }
    }

    internal enum Part { Text, Head, Quote, Item, Caption, Picture, Note }
    internal class Block { public Part Kind; public string Text = "", Url; public Bitmap Image; public Rectangle R; }

    /// <summary>Turns a story from the feed, or from its web page, into plain blocks of text and pictures.</summary>
    internal static class Article
    {
        class Maker
        {
            public readonly List<Block> Out = new List<Block>(); readonly StringBuilder b = new StringBuilder(); readonly Uri at; public Maker(Uri u) { at = u; }
            public void Flush(Part k) { string s = Regex.Replace(b.ToString(), "[ \\t\\r\\f\\u00A0\\u200B]+", " "); s = Regex.Replace(s, " ?\\n ?", "\n"); s = Regex.Replace(s, "\\n{2,}", "\n").Trim(); b.Length = 0; if (s.Length == 0) return; Block x = new Block(); x.Kind = k; x.Text = s; Out.Add(x); }
            public void Picture(string src)
            {
                Uri u; if (src.Length == 0 || src.StartsWith("data:") || !(at == null ? Uri.TryCreate(src, UriKind.Absolute, out u) : Uri.TryCreate(at, src, out u)) || u.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) return; string s = u.GetLeftPart(UriPartial.Query); if (Out.Exists(delegate(Block o) { return o.Url == s; }) || Out.Count > 400) return; Block x = new Block(); x.Kind = Part.Picture; x.Url = s; Out.Add(x);
            }
            public void Walk(Html n, Part k)
            {
                foreach (Html c in n.Kids)
                {
                    if (c.Text != null) { b.Append(Html.Decode(c.Text.Replace('\n', ' '))); continue; } if (c.Junk) continue;
                    switch (c.Tag)
                    {
                        case "br": b.Append('\n'); break;
                        case "img": int w, h; if (int.TryParse(c.Attr("width"), out w) && w < 100 || int.TryParse(c.Attr("height"), out h) && h < 60) break; string s = c.Attr("src"); if (s.Length == 0 || s.StartsWith("data:")) s = c.Attr("data-src"); Flush(k); Picture(s); break;
                        case "h1": case "h2": case "h3": case "h4": case "h5": case "h6": Block_(c, k, Part.Head); break; case "blockquote": Block_(c, k, Part.Quote); break; case "li": Block_(c, k, Part.Item); break; case "figcaption": Block_(c, k, Part.Caption); break;
                        case "p": case "div": case "section": case "article": case "figure": case "ul": case "ol": case "table": case "tr": case "main": case "header": case "hr": case "pre": case "dl": case "dt": case "dd": Block_(c, k, k); break;
                        case "td": case "th": Walk(c, k); b.Append("   "); break; default: Walk(c, k); break;
                    }
                }
            }
            void Block_(Html c, Part outer, Part inner) { Flush(outer); Walk(c, inner); Flush(inner); }
        }
        static string Decode(byte[] b) { Match m = Regex.Match(Encoding.ASCII.GetString(b, 0, Math.Min(b.Length, 4096)), "charset\\s*=\\s*[\"']?([\\w-]+)", RegexOptions.IgnoreCase); if (m.Success) try { return Encoding.GetEncoding(m.Groups[1].Value).GetString(b); } catch (ArgumentException) { } return Encoding.UTF8.GetString(b); }
        public static List<Block> From(string html, Uri at) { Maker m = new Maker(at); m.Walk(Html.Parse(html), Part.Text); m.Flush(Part.Text); return m.Out; }
        public static List<Block> Page(string html, Uri at, string title)
        {
            Html h = Html.Parse(html), s = h.Story(); Maker m = new Maker(at); if (s != null) { m.Walk(s, Part.Text); m.Flush(Part.Text); } m.Out.RemoveAll(delegate(Block b) { return b.Kind == Part.Head && string.Equals(b.Text, title, StringComparison.OrdinalIgnoreCase); });
            string og = h.Meta("og:image"); if (og.Length > 0 && og.ToLowerInvariant().IndexOf("logo") < 0 && !m.Out.Exists(delegate(Block b) { return b.Kind == Part.Picture; })) { Maker p = new Maker(at); p.Picture(og); m.Out.InsertRange(0, p.Out); } return m.Out;
        }
        public static int Words(List<Block> l) { int n = 0; foreach (Block b in l) if (b.Kind != Part.Caption) n += b.Text.Length; return n; }
        /// <summary>Runs off the window's thread. Always returns something to read, even when the page can't be opened.</summary>
        public static List<Block> Load(Story s)
        {
            Uri u; Uri.TryCreate(s.Link, UriKind.Absolute, out u); string why = "This story is only a summary here."; List<Block> l = new List<Block>();
            if (s.Body.Length > 1500) l = From(s.Body, u); if (Words(l) > 900) return l;
            try { byte[] b = Net.Get(Net.Plain(s.Link)); l = Page(Decode(b), u, s.Title); if (Words(l) > 350) return l; if (s.Link.IndexOf("/video") > 0) why = "This story is a video, which can't be played here."; }
            catch (IOException e) { l.Clear(); why = "The full story can't be shown here. " + e.Message; }
            List<Block> r = From(s.Body.Length > s.Summary.Length ? s.Body : s.Summary, u); if (Words(l) > Words(r)) r = l; else foreach (Block p in l) if (p.Kind == Part.Picture && !r.Exists(delegate(Block b) { return b.Kind == Part.Picture; })) r.Insert(0, p);
            if (s.Image.Length > 0 && !r.Exists(delegate(Block b) { return b.Kind == Part.Picture; })) { Block p = new Block(); p.Kind = Part.Picture; p.Url = s.Image; r.Insert(0, p); }
            Block n = new Block(); n.Kind = Part.Note; n.Text = why; r.Add(n); return r;
        }
        /// <summary>The main picture of a page, for feeds that leave pictures out.</summary>
        public static string Lead(string link) { string s = Html.Parse(Decode(Net.Get(Net.Plain(link)))).Meta("og:image"); return s.ToLowerInvariant().IndexOf("logo") >= 0 ? "" : s; }
        public static Bitmap Picture(string url, int w)
        {
            if (url.Length == 0) return null;
            try { using (MemoryStream m = new MemoryStream(Net.Get(Net.Plain(url)))) using (Image i = Image.FromStream(m)) { if (i.Width < 40 || i.Height < 30) return null; float k = Math.Min(1f, w / (float)i.Width); Bitmap b = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, b.Width, b.Height)); } return b; } }
            catch (ArgumentException) { return null; } catch (IOException) { return null; } catch (OutOfMemoryException) { return null; } catch (System.Runtime.InteropServices.ExternalException) { return null; } // formats Windows XP can't draw
        }
    }

    /// <summary>The page of an article: text, pictures, scrolling, and a closer look at a picture.</summary>
    internal class ArticleView : Paintable
    {
        const int Most = 1200; public Story Story; List<Block> blocks = new List<Block>(); int scroll, content, grab = -1, load; Block zoom; Font body, bold, title, small; bool ready; Rectangle head, meta;
        const TextFormatFlags Flow = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        public ArticleView() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Fonts(); }
        void Fonts() { foreach (Font f in new Font[] { body, bold, title, small }) if (f != null) f.Dispose(); float s = 10.5f + Util.Clamp(Settings.ArticleText, -2, 6); FontFamily n = Theme.Font.FontFamily; body = new Font(n, s); bold = new Font(n, s + 1.5f, FontStyle.Bold); title = new Font(n, s + 8.5f); small = new Font(n, Math.Max(8, s - 2)); }
        public override void OnTheme() { Fonts(); base.OnTheme(); Place(); }
        protected override void Dispose(bool d) { if (d) { load++; Clear(); body.Dispose(); bold.Dispose(); title.Dispose(); small.Dispose(); } base.Dispose(d); }
        void Clear() { foreach (Block b in blocks) if (b.Image != null) b.Image.Dispose(); blocks = new List<Block>(); zoom = null; }
        public void Open(Story s)
        {
            Clear(); Story = s; scroll = 0; ready = false; int id = ++load; Place(); List<Block> l = null;
            Net.Work(this, delegate { l = Article.Load(s); }, delegate(string err)
            {
                if (id != load) return; ready = true; if (l == null) { Block n = new Block(); n.Kind = Part.Note; n.Text = err; l = new List<Block>(); l.Add(n); } blocks = l; Place(); Queue<Block> q = new Queue<Block>(); foreach (Block b in l) if (b.Kind == Part.Picture && q.Count < 40) q.Enqueue(b); Next(q, id); Next(q, id);
            });
        }
        void Next(Queue<Block> q, int id)
        {
            if (q.Count == 0 || id != load) return; Block b = q.Dequeue(); Bitmap i = null; Net.Work(this, delegate { i = Article.Picture(b.Url, Most); }, delegate(string err)
            {
                if (id != load) { if (i != null) i.Dispose(); return; } int was = b.R.Bottom, y = scroll; if (i == null) { int n = blocks.IndexOf(b); blocks.Remove(b); if (n >= 0 && n < blocks.Count && blocks[n].Kind == Part.Caption) blocks.RemoveAt(n); } else b.Image = i; int all = content; Place(); if (was > 0 && was <= y) Scrolled(y + content - all); Next(q, id); // what is being read stays where it is
            });
        }
        /// <summary>Finds a place for every block, down one column that is comfortable to read.</summary>
        void Place()
        {
            if (Story == null || Width < 60) return; int w = Math.Min(720, Width - 56), x = (Width - w) / 2, y = 22; head = new Rectangle(x, y, w, High(Story.Title, title, w)); y = head.Bottom + 8; meta = new Rectangle(x, y, w, small.Height + 4); y = meta.Bottom + 16;
            foreach (Block b in blocks)
            {
                if (b.Kind == Part.Picture) { if (b.Image == null) { b.R = new Rectangle(x, y, w, 0); continue; } int iw = Math.Min(w, b.Image.Width), ih = b.Image.Height * iw / b.Image.Width; if (ih > 560) { iw = iw * 560 / ih; ih = 560; } b.R = new Rectangle(x + (w - iw) / 2, y, iw, ih); y += ih + 12; continue; }
                int pad = b.Kind == Part.Quote || b.Kind == Part.Item ? 20 : b.Kind == Part.Note ? 14 : 0; if (b.Kind == Part.Head) y += 6; int h = High(b.Text, FontOf(b), w - pad * (b.Kind == Part.Note ? 2 : 1)); b.R = new Rectangle(x, y, w, h + (b.Kind == Part.Note ? 24 : 0)); y = b.R.Bottom + (b.Kind == Part.Item ? 6 : b.Kind == Part.Head ? 8 : 14);
            }
            content = y + 20; scroll = Util.Clamp(scroll, 0, Math.Max(0, content - Height)); Invalidate();
        }
        Font FontOf(Block b) { return b.Kind == Part.Head ? bold : b.Kind == Part.Caption ? small : body; }
        static int High(string s, Font f, int w) { return TextRenderer.MeasureText(s, f, new Size(w, int.MaxValue), Flow).Height; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Place(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle all = ClientRectangle; if (zoom != null) { g.Clear(Color.FromArgb(18, 18, 22)); g.InterpolationMode = InterpolationMode.HighQualityBicubic; double k = Math.Min(2, Math.Min((Width - 24) / (double)zoom.Image.Width, (Height - 24) / (double)zoom.Image.Height)); int zw = (int)(zoom.Image.Width * k), zh = (int)(zoom.Image.Height * k); g.DrawImage(zoom.Image, (Width - zw) / 2, (Height - zh) / 2, zw, zh); return; }
            Theme.Fill(g, Color.FromArgb(Settings.Glass ? 215 : 255, Theme.Surface), all, Theme.Radius(8)); if (Story == null) return; Put(g, Story.Title, title, head, Theme.Text); Put(g, News.Name + (Story.When == DateTime.MinValue ? "" : "  ·  " + Story.When.ToLocalTime().ToString("f")), small, meta, Theme.Sub);
            if (!ready) Put(g, "Opening the story...", body, new Rectangle(meta.X, meta.Bottom + 16, meta.Width, 40), Theme.Sub);
            foreach (Block b in blocks)
            {
                Rectangle r = b.R; r.Y -= scroll; if (r.Bottom < 0 || r.Y > Height) continue;
                switch (b.Kind)
                {
                    case Part.Picture: if (b.Image != null) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b.Image, r); } break;
                    case Part.Quote: Theme.Fill(g, Theme.Accent, new Rectangle(r.X, r.Y, 3, r.Height), 1); Put(g, b.Text, body, new Rectangle(b.R.X + 20, b.R.Y, r.Width - 20, r.Height), Theme.Text); break;
                    case Part.Item: Theme.Fill(g, Theme.Accent, new Rectangle(r.X + 6, r.Y + body.Height / 2 - 2, 5, 5), 2); Put(g, b.Text, body, new Rectangle(b.R.X + 20, b.R.Y, r.Width - 20, r.Height), Theme.Text); break;
                    case Part.Note: Theme.Fill(g, Theme.Card, r, Theme.Radius(8)); Theme.Stroke(g, Theme.Border, r, Theme.Radius(8)); Put(g, b.Text, body, new Rectangle(b.R.X + 14, b.R.Y + 12, r.Width - 28, r.Height - 24), Theme.Sub); break;
                    default: Put(g, b.Text, FontOf(b), b.R, b.Kind == Part.Caption ? Theme.Sub : Theme.Text); break;
                }
            }
            Rectangle t = Thumb; if (!t.IsEmpty) Theme.Fill(g, Theme.Mix(Theme.Surface, Theme.Sub, grab >= 0 ? .8 : .5), t, 3);
        }
        void Put(Graphics g, string s, Font f, Rectangle r, Color c) { r.Y -= scroll; TextRenderer.DrawText(g, s, f, r, c, Flow); }
        Rectangle Thumb { get { if (content <= Height) return Rectangle.Empty; int h = Math.Max(36, Height * Height / content); return new Rectangle(Width - 10, (Height - h) * scroll / (content - Height), 6, h); } }
        void Scrolled(int v) { v = Util.Clamp(v, 0, Math.Max(0, content - Height)); if (v != scroll) { scroll = v; Invalidate(); } }
        Block Over(Point p) { p.Y += scroll; return blocks.Find(delegate(Block b) { return b.Image != null && b.R.Contains(p); }); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (zoom == null) Scrolled(scroll - e.Delta * 100 / 120); base.OnMouseWheel(e); }
        protected override void OnMouseMove(MouseEventArgs e) { Rectangle t = Thumb; if (grab >= 0) Scrolled((e.Y - grab) * (content - Height) / Math.Max(1, Height - t.Height)); else Cursor = zoom != null || Over(e.Location) != null ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Rectangle t = Thumb; if (zoom == null && e.Button == MouseButtons.Left && !t.IsEmpty && e.X >= t.X - 6) { if (e.Y >= t.Y && e.Y < t.Bottom) grab = e.Y - t.Y; else Scrolled(scroll + (e.Y < t.Y ? -1 : 1) * (Height - 40)); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool dragged = grab >= 0; grab = -1; base.OnMouseUp(e); if (dragged) return; Block b = zoom ?? Over(e.Location); if (e.Button == MouseButtons.Right) { Menu(b, PointToScreen(e.Location)); return; } if (e.Button == MouseButtons.Left) { zoom = zoom != null ? null : b; Invalidate(); }
        }
        public bool Unzoom() { if (zoom == null) return false; zoom = null; Invalidate(); return true; }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (zoom == null) switch (e.KeyCode) { case Keys.Down: Scrolled(scroll + 60); break; case Keys.Up: Scrolled(scroll - 60); break; case Keys.Space: case Keys.PageDown: Scrolled(scroll + (e.Shift ? -1 : 1) * (Height - 40)); break; case Keys.PageUp: Scrolled(scroll - Height + 40); break; case Keys.Home: Scrolled(0); break; case Keys.End: Scrolled(content); break; } base.OnKeyDown(e);
        }
        static void Copy(string s) { try { Clipboard.SetText(s); } catch (System.Runtime.InteropServices.ExternalException) { } }
        void Menu(Block b, Point at)
        {
            ContextMenuStrip m = Ui.Menu(); if (b != null) { Ui.Item(m.Items, "Save picture as...", "save", delegate { SavePicture(b); }); Ui.Item(m.Items, "Copy picture", "copy", delegate { try { Clipboard.SetImage(b.Image); } catch (System.Runtime.InteropServices.ExternalException) { } }); Ui.Sep(m.Items); }
            Ui.Item(m.Items, "Copy article text", "copy", delegate { StringBuilder t = new StringBuilder(Story.Title + "\r\n\r\n"); foreach (Block k in blocks) if (k.Text.Length > 0 && k.Kind != Part.Note) t.Append(k.Text.Replace("\n", "\r\n")).Append("\r\n\r\n"); Copy(t.ToString()); }); Ui.Item(m.Items, "Copy link", "copy", delegate { Copy(Story.Link); }); m.Show(at);
        }
        void SavePicture(Block b)
        {
            using (SaveFileDialog d = new SaveFileDialog()) { d.Filter = "JPEG picture|*.jpg|PNG picture|*.png"; d.InitialDirectory = Places.Pictures; d.FileName = "Picture.jpg"; if (d.ShowDialog(FindForm()) != DialogResult.OK) return; try { b.Image.Save(d.FileName, d.FileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? System.Drawing.Imaging.ImageFormat.Png : System.Drawing.Imaging.ImageFormat.Jpeg); } catch (System.Runtime.InteropServices.ExternalException x) { Log.Error("Save picture", x); Msg.Show(FindForm(), "Save picture", "The picture couldn't be saved there.", "warning"); } }
        }
    }

    /// <summary>"/article link": reads a story from the news card without a web browser.</summary>
    internal class ReaderWindow : ChromeForm
    {
        readonly ArticleView view = new ArticleView(); readonly List<Story> all; int at; readonly FlatButton prev, next, less, more, web; readonly TextLabel where = new TextLabel("");
        public ReaderWindow(string link)
        {
            Text = "News"; SetIcon("news"); Size = new Size(860, 680); MinimumSize = new Size(460, 320); all = News.Saved(); at = all.FindIndex(delegate(Story s) { return s.Link == link; }); if (at < 0) { Story s = new Story(); s.Title = s.Link = link; all.Insert(0, s); at = 0; }
            prev = new FlatButton("Previous", "left", delegate { Go(at - 1); }); next = new FlatButton("Next", "right", delegate { Go(at + 1); }); less = new FlatButton("A-", null, delegate { Bigger(-1); }); more = new FlatButton("A+", null, delegate { Bigger(1); }); web = new FlatButton("Open in browser", "internet", delegate { News.Open(all[at].Link); }); web.Glyph = "open"; foreach (FlatButton b in new FlatButton[] { prev, next, less, more, web }) { b.Quiet = true; b.TabStop = false; } where.Muted = true;
            ToolTip tip = new ToolTip(); tip.SetToolTip(less, "Smaller text"); tip.SetToolTip(more, "Larger text"); Disposed += delegate { tip.Dispose(); }; Controls.AddRange(new Control[] { view, prev, next, where, less, more, web }); ActiveControl = view; Lay(); Shown += delegate { Native.ForceForeground(Handle); view.Focus(); Go(at); };
        }
        void Lay() { if (web == null) return; int y = TitleH + 2, x = 10; foreach (FlatButton b in new FlatButton[] { prev, next }) { b.SetBounds(x, y, b.Measure(), 30); x += b.Width + 4; } where.SetBounds(x + 6, y + 6, 110, 20); int r = Width - 10; foreach (FlatButton b in new FlatButton[] { web, more, less }) { r -= b.Measure(); b.SetBounds(r, y, b.Measure(), 30); r -= 4; } view.SetBounds(10, y + 36, Width - 20, Height - y - 46); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Lay(); }
        public override void OnTheme() { base.OnTheme(); Lay(); }
        void Go(int i) { if (i < 0 || i >= all.Count) return; at = i; Text = all[at].Title; prev.Enabled = at > 0; next.Enabled = at < all.Count - 1; where.Text = (at + 1) + " of " + all.Count; Invalidate(); view.Open(all[at]); view.Focus(); }
        void Bigger(int d) { Settings.Load(); Settings.ArticleText = Util.Clamp(Settings.ArticleText + d, -2, 6); Settings.Save(); view.OnTheme(); view.Focus(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            switch (k) { case Keys.Escape: if (!view.Unzoom()) Close(); return true; case Keys.Left: case Keys.Alt | Keys.Left: Go(at - 1); return true; case Keys.Right: case Keys.Alt | Keys.Right: Go(at + 1); return true; case Keys.Control | Keys.Oemplus: case Keys.Control | Keys.Add: Bigger(1); return true; case Keys.Control | Keys.OemMinus: case Keys.Control | Keys.Subtract: Bigger(-1); return true; } return base.ProcessCmdKey(ref m, k);
        }
    }
}
