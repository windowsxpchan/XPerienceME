using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace XPerienceME
{
    /// <summary>The people who can log on to this computer, through Windows' own account functions. Passwords go straight to Windows and are never kept or logged.</summary>
    internal static class Accounts
    {
        public class Person { public string Login = "", Full = "", Hint = ""; public bool Admin, Disabled, BuiltIn, Guest, Me; public string Name { get { return Full.Length > 0 ? Full : Login; } } }
        [StructLayout(LayoutKind.Sequential)] struct INFO23 { public IntPtr name, full, comment; public int flags; public IntPtr sid; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO1 { public string name, password; public int age, priv; public string home, comment; public int flags; public string script; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TEXT { public string s; }
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserEnum(string srv, int level, int filter, out IntPtr buf, int max, out int read, out int total, ref int resume);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserGetInfo(string srv, string user, int level, out IntPtr buf);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserAdd(string srv, int level, ref INFO1 u, out int bad);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserDel(string srv, string user);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserSetInfo(string srv, string user, int level, ref TEXT t, out int bad);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetUserChangePassword(string domain, string user, string was, string now);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetLocalGroupAddMembers(string srv, string group, int level, ref IntPtr sid, int n);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetLocalGroupDelMembers(string srv, string group, int level, ref IntPtr sid, int n);
        [DllImport("netapi32", CharSet = CharSet.Unicode)] static extern int NetLocalGroupGetMembers(string srv, string group, int level, out IntPtr buf, int max, out int read, out int total, ref int resume);
        [DllImport("netapi32")] static extern int NetApiBufferFree(IntPtr p);
        const string Hints = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Hints\";

        static void Check(int code)
        {
            if (code == 0) return; string s; switch (code)
            {
                case 5: s = "This needs an administrator account."; break; case 86: s = "The current password isn't right."; break; case 2224: s = "There is already an account with that name."; break; case 2221: s = "That account no longer exists."; break; case 2245: s = "The password doesn't meet this computer's rules for length, history or complexity."; break; case 2202: case 1315: s = "That name can't be used."; break; case 2452: s = "The last administrator account can't be deleted."; break;
                case 1351: case 1355: s = "Windows couldn't reach the domain."; break; case 1327: s = "Windows' security rules don't allow this."; break; default: s = new Win32Exception(code).Message; break;
            }
            throw new IOException(s);
        }
        static string Group(string sid) { string s = new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value; return s.Substring(s.IndexOf('\\') + 1); } // these names differ between languages
        static string Admins { get { return Group("S-1-5-32-544"); } }
        static string Users { get { return Group("S-1-5-32-545"); } }
        static List<string> Members(string group)
        {
            List<string> l = new List<string>(); IntPtr b; int n, t, r = 0; if (NetLocalGroupGetMembers(null, group, 0, out b, -1, out n, out t, ref r) != 0) return l; try { for (int i = 0; i < n; i++) l.Add(new SecurityIdentifier(Marshal.ReadIntPtr(b, i * 4)).Value); } finally { NetApiBufferFree(b); } return l;
        }
        static SecurityIdentifier SidOf(string login) { IntPtr p; Check(NetUserGetInfo(null, login, 23, out p)); try { return new SecurityIdentifier(((INFO23)Marshal.PtrToStructure(p, typeof(INFO23))).sid); } finally { NetApiBufferFree(p); } }
        static void Join(string login, string group, bool add)
        {
            SecurityIdentifier s = SidOf(login); byte[] b = new byte[s.BinaryLength]; s.GetBinaryForm(b, 0); GCHandle h = GCHandle.Alloc(b, GCHandleType.Pinned); try { IntPtr p = h.AddrOfPinnedObject(); int e = add ? NetLocalGroupAddMembers(null, group, 0, ref p, 1) : NetLocalGroupDelMembers(null, group, 0, ref p, 1); if (e != 1378 && e != 1377) Check(e); } finally { h.Free(); } // already in it, or already out of it
        }
        static bool Hidden(string login) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\SpecialAccounts\UserList")) { object v = k == null ? null : k.GetValue(login); return v is int && (int)v == 0; } }
        /// <summary>The accounts people use. Ones Windows keeps for itself are left out, and so is the built-in administrator while another one exists.</summary>
        public static List<Person> All()
        {
            List<Person> l = new List<Person>(); IntPtr b; int n, t, r = 0; Check(NetUserEnum(null, 0, 2, out b, -1, out n, out t, ref r)); List<string> names = new List<string>(); try { for (int i = 0; i < n; i++) names.Add(Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 4))); } finally { NetApiBufferFree(b); }
            List<string> adm = Members(Admins); string me = WindowsIdentity.GetCurrent().User.Value; foreach (string s in names)
            {
                IntPtr p; if (NetUserGetInfo(null, s, 23, out p) != 0) continue; try
                {
                    INFO23 i = (INFO23)Marshal.PtrToStructure(p, typeof(INFO23)); string sid = new SecurityIdentifier(i.sid).Value; Person x = new Person(); x.Login = s; x.Full = (Marshal.PtrToStringUni(i.full) ?? "").Trim(); x.Disabled = (i.flags & 2) != 0; x.Admin = adm.Contains(sid); x.BuiltIn = sid.EndsWith("-500"); x.Guest = sid.EndsWith("-501"); x.Me = sid == me;
                    if (x.Guest || Hidden(s) || x.Disabled && !x.BuiltIn && !x.Admin && (s.StartsWith("SUPPORT_") || s == "HelpAssistant")) continue; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Hints + s)) if (k != null) x.Hint = Convert.ToString(k.GetValue("", "")); l.Add(x);
                }
                finally { NetApiBufferFree(p); }
            }
            if (l.Exists(delegate(Person x) { return x.Admin && !x.BuiltIn && !x.Disabled; })) l.RemoveAll(delegate(Person x) { return x.BuiltIn && !x.Me; }); l.Sort(delegate(Person x, Person y) { return x.Me != y.Me ? (x.Me ? -1 : 1) : string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        /// <summary>Is this the only administrator anybody could still log on as?</summary>
        public static bool Last(Person p) { return p.Admin && !All().Exists(delegate(Person x) { return x.Admin && !x.Disabled && !x.BuiltIn && !Util.Same(x.Login, p.Login); }); }
        static void Text(string login, int level, string v) { TEXT t = new TEXT(); t.s = v; int bad; Check(NetUserSetInfo(null, login, level, ref t, out bad)); }
        public static void Rename(Person p, string name) { Text(p.Login, 1011, name); }
        public static string Bad(string n) { return n.Length == 0 ? "Type a name." : n.Length > 20 ? "Use 20 characters or fewer." : n.IndexOfAny("\"/\\[]:;|=,+*?<>@".ToCharArray()) >= 0 ? "A name can't contain any of these: \" / \\ [ ] : ; | = , + * ? < > @" : n.Trim('.', ' ').Length == 0 ? "A name needs more than dots and spaces." : Util.Same(n, Environment.MachineName) ? "That is the name of this computer." : null; }
        public static void Create(string name, bool admin)
        {
            INFO1 u = new INFO1(); u.name = name; u.password = ""; u.priv = 1; u.flags = 0x10201; int bad; Check(NetUserAdd(null, 1, ref u, out bad)); // a normal account whose password never expires, as Windows' own page makes them
            try { Join(name, admin ? Admins : Users, true); } catch (IOException) { NetUserDel(null, name); throw; }
        }
        public static void Type(Person p, bool admin) { if (admin) Join(p.Login, Admins, true); else { Join(p.Login, Users, true); Join(p.Login, Admins, false); } }
        public static void Delete(Person p) { Check(NetUserDel(null, p.Login)); Forget(Hints + p.Login); string f = PictureFile(p.Login); if (File.Exists(f)) File.Delete(f); }
        static void Forget(string s) { using (RegistryKey x = Registry.LocalMachine.OpenSubKey(s)) if (x == null) return; Registry.LocalMachine.DeleteSubKeyTree(s); }
        /// <summary>Changes your own password with the old one, so your encrypted files stay readable, or sets somebody else's.</summary>
        public static void Password(Person p, string was, string now, string hint)
        {
            if (p.Me) Check(NetUserChangePassword(null, p.Login, was, now)); else Text(p.Login, 1003, now);
            try { using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Hints + p.Login)) k.SetValue("", hint); } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } // only an administrator can leave a hint
        }
        static string PictureDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\User Account Pictures"); } }
        public static string PictureFile(string login) { return Path.Combine(PictureDir, login + ".bmp"); }
        public static string Gallery { get { return Path.Combine(PictureDir, "Default Pictures"); } }
        public static Bitmap Picture(Person p, int px)
        {
            string f = PictureFile(p.Login); if (File.Exists(f)) try { using (Image i = Image.FromStream(new MemoryStream(File.ReadAllBytes(f)))) return Ico.Resize(i, px, px); } catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return new Bitmap(Ico.Get("user", px));
        }
        public static void SetPicture(Person p, string from)
        {
            try { using (Image i = Image.FromFile(from)) using (Bitmap b = new Bitmap(48, 48, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; int s = Math.Min(i.Width, i.Height); g.DrawImage(i, new Rectangle(0, 0, 48, 48), (i.Width - s) / 2, (i.Height - s) / 2, s, s, GraphicsUnit.Pixel); } b.Save(PictureFile(p.Login), ImageFormat.Bmp); } }
            catch (OutOfMemoryException) { throw new IOException("That file isn't a picture Windows can read."); } catch (ExternalException) { throw new IOException("Windows couldn't save the picture. This may need an administrator account."); }
        }

        // ---- how people log on: Windows' own component keeps these settings right ----
        static object Machine(string member, BindingFlags how, params object[] args) { Type t = System.Type.GetTypeFromProgID("Shell.LocalMachine"); object o = Activator.CreateInstance(t); try { return t.InvokeMember(member, how, null, o, args); } catch (TargetInvocationException e) { throw new IOException(e.InnerException == null ? e.Message : e.InnerException.Message); } finally { Marshal.ReleaseComObject(o); } }
        public static bool Guest { get { return (bool)Machine("isGuestEnabled", BindingFlags.GetProperty, 1); } set { Machine(value ? "EnableGuest" : "DisableGuest", BindingFlags.InvokeMethod, 1); } }
        public static bool Welcome { get { return (bool)Machine("isFriendlyUIEnabled", BindingFlags.GetProperty); } set { Machine("isFriendlyUIEnabled", BindingFlags.SetProperty, value); } }
        public static bool Switching { get { return (bool)Machine("isMultipleUsersEnabled", BindingFlags.GetProperty); } set { Machine("isMultipleUsersEnabled", BindingFlags.SetProperty, value); } }

        // ---- the page ----
        class Card : Paintable
        {
            readonly Person p; readonly Bitmap pic; public Card(Person x) { p = x; pic = Picture(x, 48); Size = new Size(364, 72); Margin = new Padding(0, 0, 8, 8); SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Text = x.Name; }
            protected override void Dispose(bool d) { if (d) pic.Dispose(); base.Dispose(d); }
            protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; Theme.Fill(g, hot ? Theme.Hover : Theme.Card, ClientRectangle, Theme.Radius(8)); Theme.Stroke(g, Ring ? Theme.Accent : Theme.CardLine, ClientRectangle, Theme.Radius(8)); Face(g, pic, new Rectangle(14, 12, 48, 48));
                Theme.Draw(g, p.Name, Theme.Bold, new Rectangle(76, 14, Width - 116, 22), Theme.Text, Theme.Left); Theme.Draw(g, (p.Admin ? "Administrator" : "Limited account") + (p.Disabled ? ", turned off" : p.Me ? ", signed in" : ""), Theme.Font, new Rectangle(76, 36, Width - 116, 20), Theme.Sub, Theme.Left); Ico.DrawGlyph(g, "right", new Rectangle(Width - 34, 0, 20, Height), 14, Theme.Sub);
            }
        }
        public static void Face(Graphics g, Bitmap b, Rectangle r) { using (System.Drawing.TextureBrush t = new TextureBrush(b)) { t.TranslateTransform(r.X, r.Y); System.Drawing.Drawing2D.SmoothingMode m = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.FillEllipse(t, r); g.SmoothingMode = m; } }
        public static bool Try(Form w, string title, MethodInvoker m)
        {
            string err = null; try { m(); } catch (IOException e) { err = e.Message; } catch (UnauthorizedAccessException) { err = "This needs an administrator account."; } catch (System.Security.SecurityException) { err = "This needs an administrator account."; } catch (COMException e) { err = e.Message; } if (err != null) Msg.Show(w, title, err, "error"); return err == null;
        }
        public static Control Page(ControlPanel w)
        {
            SettingsPage p = new SettingsPage(); bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); p.Title("User Accounts", admin ? "Choose an account to change its name, picture, password or type" : "You can change your own picture and password. The rest needs an administrator account."); List<Person> l = new List<Person>(); string err = null; try { l = All(); } catch (IOException e) { err = e.Message; }
            if (err != null) p.Row("The accounts couldn't be read", err, null); FlowLayoutPanel f = p.Cards(); foreach (Person x in l) { Person who = x; Card c = new Card(x); c.Enabled = admin || x.Me; c.Click += delegate { using (AccountWindow a = new AccountWindow(who, admin)) a.ShowDialog(w); w.Defer("users"); }; f.Controls.Add(c); } p.Wide(f);
            if (!admin) return p; p.Link("Add somebody", "They get their own desktop, documents and settings", "Create account...", delegate { using (NewAccount n = new NewAccount()) if (n.ShowDialog(w) == DialogResult.OK) w.Defer("users"); });
            try
            {
                p.Section("Logging on"); Switch(p, w, "Guest", "Visitors can log on without an account of their own. They can't open your password-protected files", Guest, delegate(bool v) { Guest = v; }); bool wel = Welcome; Switch(p, w, "Welcome screen", "Pick a picture to log on. Off asks for a user name and password instead", wel, delegate(bool v) { Welcome = v; }); if (wel) Switch(p, w, "Fast user switching", "Somebody else can log on without closing your programs", Switching, delegate(bool v) { Switching = v; });
            }
            catch (IOException e) { Log.Write("Logon options: " + e.Message); } catch (COMException e) { Log.Write("Logon options: " + e.Message); }
            p.Section("More"); p.Link("Logon and boot screens", "Choose how they look", "Open", delegate { w.Go("screens"); }); p.Link("Network passwords and .NET Passport", "Windows' own User Accounts", "Open", delegate { Shell.StartOriginal(w, "nusrmgr.cpl"); }); return p;
        }
        static void Switch(SettingsPage p, ControlPanel w, string t, string d, bool on, Setter<bool> set) { Toggle g = new Toggle(on); g.Changed += delegate { if (!Try(w, t, delegate { set(g.Checked); })) g.Checked = !g.Checked; else w.Defer("users"); }; p.Row(t, d, g); }
    }

    internal class NewAccount : ChromeForm
    {
        public NewAccount()
        {
            Text = "Create an account"; Resizable = ShowMin = ShowInTaskbar = false; SetIcon("users"); ClientSize = new Size(440, 262); StartPosition = FormStartPosition.CenterParent; TextLabel a = new TextLabel("Name"), b = new TextLabel("They can install programs and change settings that affect everybody. Leave this off for children and visitors."), t = new TextLabel("Administrator"); a.Strong = t.Strong = true; b.Muted = true; TextField n = new TextField("For example Sam", null); n.Box.MaxLength = 20; Toggle ad = new Toggle(false);
            a.SetBounds(24, TitleH + 8, 390, 22); n.SetBounds(24, TitleH + 32, 392, 32); t.SetBounds(24, TitleH + 82, 300, 22); ad.Location = new Point(372, TitleH + 82); b.SetBounds(24, TitleH + 106, 330, 54); FlatButton o = new FlatButton("Create", null, null), c = new FlatButton("Cancel", null, null); o.Primary = true; c.DialogResult = DialogResult.Cancel; o.SetBounds(222, 218, 94, 30); c.SetBounds(322, 218, 94, 30);
            o.Click += delegate { string s = n.Text.Trim(), bad = Accounts.Bad(s); if (bad != null) { Msg.Show(this, "Create an account", bad, "warning"); n.Box.Focus(); return; } if (Accounts.Try(this, "Create an account", delegate { Accounts.Create(s, ad.Checked); })) DialogResult = DialogResult.OK; }; Controls.AddRange(new Control[] { a, n, t, ad, b, o, c }); AcceptButton = o; CancelButton = c; ActiveControl = n.Box;
        }
    }

    internal class AccountWindow : ChromeForm
    {
        readonly Accounts.Person p; readonly bool admin; readonly SettingsPage page = new SettingsPage(); Bitmap pic;
        class Head : Paintable { readonly AccountWindow w; public Head(AccountWindow a) { w = a; Size = new Size(400, 72); } protected override void OnPaint(PaintEventArgs e) { Accounts.Face(e.Graphics, w.pic, new Rectangle(0, 4, 64, 64)); Theme.Draw(e.Graphics, w.p.Name, Theme.Head, new Rectangle(80, 10, Width - 84, 30), Theme.Text, Theme.Left); Theme.Draw(e.Graphics, (w.p.Admin ? "Administrator" : "Limited account") + (Util.Same(w.p.Name, w.p.Login) ? "" : ", logs on as " + w.p.Login), Theme.Font, new Rectangle(80, 40, Width - 84, 20), Theme.Sub, Theme.Left); } }
        public AccountWindow(Accounts.Person x, bool adm)
        {
            p = x; admin = adm; Text = x.Name; SetIcon("user"); ShowMin = ShowInTaskbar = false; Resizable = false; ClientSize = new Size(560, 470); StartPosition = FormStartPosition.CenterParent; pic = Accounts.Picture(x, 64); page.Wide(new Head(this)); page.Link("Picture", "Shown on the logon screen and in the Start menu", "Change...", Picture); page.Link("Password", p.Me ? "You need the current one, if there is one" : "Set a new one, or leave it empty for none", "Change...", delegate { using (PasswordWindow w = new PasswordWindow(p)) w.ShowDialog(this); });
            if (admin)
            {
                page.Link("Name", "The name people see. The name used to log on by typing stays " + p.Login, "Change...", delegate { string s = Prompt.Ask(this, "Change name", "New name for " + p.Name, p.Name, "Change"); if (string.IsNullOrEmpty(s) || s == p.Name) return; string bad = Accounts.Bad(s); if (bad != null) { Msg.Show(this, "Change name", bad, "warning"); return; } if (Accounts.Try(this, "Change name", delegate { Accounts.Rename(p, s); })) { p.Full = s; Text = s; page.Invalidate(true); } });
                Toggle t = new Toggle(p.Admin); t.Changed += delegate { if (p.Admin && Accounts.Last(p)) { t.Checked = true; Msg.Show(this, "Account type", "This is the only administrator. Make somebody else one first, or nobody could manage this computer.", "warning"); return; } if (Accounts.Try(this, "Account type", delegate { Accounts.Type(p, t.Checked); })) { p.Admin = t.Checked; page.Invalidate(true); } else t.Checked = !t.Checked; }; page.Row("Administrator", "Can install programs and change everybody's settings. Takes effect at the next logon", t);
                if (!p.Me && !p.BuiltIn) { FlatButton d = new FlatButton("Delete...", null, delegate { Remove(); }); page.Row("Delete this account", "The files stay on this computer", d); }
            }
            page.BackColor = Theme.Back; Controls.Add(page); Ui.Restyle(this);
        }
        protected override void Dispose(bool d) { base.Dispose(d); if (d && pic != null) { pic.Dispose(); pic = null; } }
        void Picture()
        {
            using (OpenFileDialog d = new OpenFileDialog()) { d.Title = "Choose a picture"; d.Filter = "Pictures|*.bmp;*.jpg;*.jpeg;*.png;*.gif|All Files|*.*"; if (Directory.Exists(Accounts.Gallery)) d.InitialDirectory = Accounts.Gallery; if (d.ShowDialog(this) != DialogResult.OK || !Accounts.Try(this, "Change picture", delegate { Accounts.SetPicture(p, d.FileName); })) return; pic.Dispose(); pic = Accounts.Picture(p, 64); page.Invalidate(true); }
        }
        void Remove()
        {
            if (Accounts.Last(p)) { Msg.Show(this, "Delete account", "This is the only administrator, so it can't be deleted.", "warning"); return; } if (WTS.LoggedOn(p.Login)) { Msg.Show(this, "Delete account", p.Name + " is still logged on. Log them off first.", "warning"); return; }
            if (!Msg.Confirm(this, "Delete account", "Delete " + p.Name + "? They won't be able to log on, and this can't be undone. Files they encrypted can't be opened afterwards. Their other files stay in the Documents and Settings folder.", "Delete account", true)) return; if (Accounts.Try(this, "Delete account", delegate { Accounts.Delete(p); })) Close();
        }
    }

    internal static class WTS
    {
        [StructLayout(LayoutKind.Sequential)] struct SESSION { public int Id; public IntPtr Station; public int State; }
        [DllImport("wtsapi32", EntryPoint = "WTSEnumerateSessionsW")] static extern bool WTSEnumerateSessions(IntPtr srv, int r, int ver, out IntPtr p, out int n);
        [DllImport("wtsapi32", EntryPoint = "WTSQuerySessionInformationW")] static extern bool WTSQuerySessionInformation(IntPtr srv, int id, int what, out IntPtr p, out int n);
        [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p);
        public static bool LoggedOn(string login)
        {
            IntPtr p; int n; if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out p, out n)) return false; try { for (int i = 0; i < n; i++) { SESSION s = (SESSION)Marshal.PtrToStructure(new IntPtr(p.ToInt32() + i * Marshal.SizeOf(typeof(SESSION))), typeof(SESSION)); IntPtr q; int c; if (!WTSQuerySessionInformation(IntPtr.Zero, s.Id, 5, out q, out c)) continue; string u = Marshal.PtrToStringUni(q); WTSFreeMemory(q); if (Util.Same(u, login)) return true; } } finally { WTSFreeMemory(p); } return false;
        }
    }

    internal class PasswordWindow : ChromeForm
    {
        static TextField Secret(string s) { TextField t = new TextField(s, null); t.Box.UseSystemPasswordChar = true; return t; }
        public PasswordWindow(Accounts.Person p)
        {
            Text = "Password for " + p.Name; Resizable = ShowMin = ShowInTaskbar = false; SetIcon("security"); StartPosition = FormStartPosition.CenterParent; TextField was = Secret("Current password (empty if there is none)"), now = Secret("New password (empty for none)"), again = Secret("New password again"), hint = new TextField("Hint everybody can see (optional)", null); hint.Text = p.Hint; int y = TitleH + 8;
            if (!p.Me) { TextLabel w = new TextLabel(p.Name + " may lose access to files they encrypted and to passwords saved in Internet Explorer. If they know the current password, it's safer for them to change it themselves."); w.Muted = true; int h = w.HeightFor(392); w.SetBounds(24, y, 392, h); Controls.Add(w); y += h + 12; } foreach (TextField t in p.Me ? new TextField[] { was, now, again, hint } : new TextField[] { now, again, hint }) { t.SetBounds(24, y, 392, 32); Controls.Add(t); y += 40; }
            ClientSize = new Size(440, y + 56); FlatButton o = new FlatButton("Change", null, null), c = new FlatButton("Cancel", null, null); o.Primary = true; c.DialogResult = DialogResult.Cancel; o.SetBounds(222, y + 12, 94, 30); c.SetBounds(322, y + 12, 94, 30); Controls.Add(o); Controls.Add(c); AcceptButton = o; CancelButton = c; ActiveControl = p.Me ? was.Box : now.Box;
            o.Click += delegate
            {
                if (now.Text != again.Text) { Msg.Show(this, Text, "The two new passwords aren't the same.", "warning"); again.Box.Focus(); again.Box.SelectAll(); return; } if (hint.Text.Length > 0 && now.Text.Length > 0 && hint.Text.IndexOf(now.Text, StringComparison.CurrentCultureIgnoreCase) >= 0) { Msg.Show(this, Text, "The hint gives the password away. Everybody who uses this computer can see it.", "warning"); hint.Box.Focus(); return; }
                if (now.Text.Length == 0 && !Msg.Confirm(this, "No password?", "Anybody at this computer could log on as " + p.Name + ".", "Use no password", true)) return;
                if (Accounts.Try(this, Text, delegate { Accounts.Password(p, was.Text, now.Text, now.Text.Length == 0 ? "" : hint.Text.Trim()); })) { p.Hint = now.Text.Length == 0 ? "" : hint.Text.Trim(); was.Text = now.Text = again.Text = ""; DialogResult = DialogResult.OK; }
            };
        }
    }
}
