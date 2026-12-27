using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Plays a test chime through one device, and listens to one microphone.</summary>
    internal static class Wave
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct FORMAT { public short tag, channels; public int rate, bytes; public short align, bits, extra; }
        [DllImport("winmm")] static extern int waveOutOpen(out IntPtr h, int dev, ref FORMAT f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm")] static extern int waveOutClose(IntPtr h);
        [DllImport("winmm")] static extern int waveInOpen(out IntPtr h, int dev, ref FORMAT f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int cb);
        [DllImport("winmm")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm")] static extern int waveInClose(IntPtr h);
        const int Hdr = 32, Flags = 16; // WAVEHDR: data, length, recorded, user, flags, loops, next, reserved
        static FORMAT Pcm(int channels, int rate) { FORMAT f = new FORMAT(); f.tag = 1; f.channels = (short)channels; f.rate = rate; f.bits = 16; f.align = (short)(channels * 2); f.bytes = rate * f.align; return f; }
        static IntPtr Header(int bytes) { IntPtr p = Marshal.AllocHGlobal(Hdr + bytes); for (int i = 0; i < Hdr; i += 4) Marshal.WriteInt32(p, i, 0); Marshal.WriteIntPtr(p, 0, new IntPtr(p.ToInt32() + Hdr)); Marshal.WriteInt32(p, 4, bytes); return p; }

        /// <summary>A chime from the left speaker, then the right one. The callback gets an error to show, or null.</summary>
        public static void Chime(int dev, Control owner, Setter<string> done)
        {
            Thread t = new Thread(delegate()
            {
                string err = null; IntPtr h, p = IntPtr.Zero; const int rate = 22050; FORMAT f = Pcm(2, rate); int n = rate * 13 / 10;
                if (waveOutOpen(out h, dev, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) err = "Windows can't play through this device. Another program may be using it.";
                else
                {
                    try
                    {
                        short[] s = new short[n * 2]; for (int i = 0; i < n; i++) for (int side = 0; side < 2; side++) { int at = i - side * rate * 6 / 10; if (at < 0) continue; double sec = at / (double)rate, v = Math.Exp(-sec * 7) * Math.Min(1, at / 60.0), note = side == 0 ? 659.3 : 880; s[i * 2 + side] = (short)(v * 9000 * (Math.Sin(6.28319 * note * sec) + .35 * Math.Sin(6.28319 * note * 2 * sec))); }
                        p = Header(s.Length * 2); Marshal.Copy(s, 0, new IntPtr(p.ToInt32() + Hdr), s.Length); if (waveOutPrepareHeader(h, p, Hdr) != 0 || waveOutWrite(h, p, Hdr) != 0) err = "Windows couldn't play the test sound.";
                        else for (int w = 0; w < 60 && (Marshal.ReadInt32(p, Flags) & 1) == 0; w++) Thread.Sleep(50);
                    }
                    finally { waveOutReset(h); if (p != IntPtr.Zero) { waveOutUnprepareHeader(h, p, Hdr); Marshal.FreeHGlobal(p); } waveOutClose(h); }
                }
                try { owner.BeginInvoke(new MethodInvoker(delegate { done(err); })); } catch (InvalidOperationException) { } // the window closed meanwhile
            }); t.IsBackground = true; t.Start();
        }

        /// <summary>How loud the microphone is right now. Nothing is kept.</summary>
        public class Listener : IDisposable
        {
            IntPtr h; readonly IntPtr[] bufs = new IntPtr[2]; const int Bytes = 1764; readonly short[] s = new short[Bytes / 2];
            public static Listener Open(int dev) { Listener l = new Listener(); FORMAT f = Pcm(1, 11025); if (waveInOpen(out l.h, dev, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return null; for (int i = 0; i < 2; i++) { l.bufs[i] = Header(Bytes); waveInPrepareHeader(l.h, l.bufs[i], Hdr); waveInAddBuffer(l.h, l.bufs[i], Hdr); } waveInStart(l.h); return l; }
            /// <summary>0 to 100, or -1 when nothing new arrived.</summary>
            public int Level() { int top = -1; foreach (IntPtr p in bufs) if ((Marshal.ReadInt32(p, Flags) & 1) != 0) { int n = Marshal.ReadInt32(p, 8) / 2; Marshal.Copy(new IntPtr(p.ToInt32() + Hdr), s, 0, Math.Min(n, s.Length)); for (int i = 0; i < n && i < s.Length; i++) top = Math.Max(top, Math.Abs((int)s[i])); waveInAddBuffer(h, p, Hdr); } return top < 0 ? -1 : top < 33 ? 0 : Util.Clamp((int)(100 + 20 * Math.Log10(top / 32768.0) * 100 / 60), 0, 100); }
            public void Dispose() { if (h == IntPtr.Zero) return; waveInReset(h); foreach (IntPtr p in bufs) { waveInUnprepareHeader(h, p, Hdr); Marshal.FreeHGlobal(p); } waveInClose(h); h = IntPtr.Zero; }
        }

        [ComImport, Guid("279AFA83-4981-11CE-A521-0020AF0BE560"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDirectSound { void CreateSoundBuffer(); void GetCaps(); void DuplicateSoundBuffer(); [PreserveSig] int SetCooperativeLevel(IntPtr w, int level); void Compact(); [PreserveSig] int GetSpeakerConfig(out int c); [PreserveSig] int SetSpeakerConfig(int c); }
        [DllImport("dsound")] static extern int DirectSoundCreate(IntPtr dev, out IDirectSound ds, IntPtr outer);
        public static readonly string[] Setups = { "Headphones", "Stereo speakers", "Four speakers", "5.1 surround", "7.1 surround" }; static readonly int[] codes = { 1, 4, 3, 6, 7 };
        /// <summary>Which speakers games and players should mix for. -1 when the driver doesn't say.</summary>
        public static int Setup(IntPtr w, int set)
        {
            IDirectSound d = null; try { if (DirectSoundCreate(IntPtr.Zero, out d, IntPtr.Zero) != 0) return -1; d.SetCooperativeLevel(w, 1); if (set >= 0) return d.SetSpeakerConfig(codes[set] | (codes[set] == 4 ? 20 << 16 : 0)); int c; return d.GetSpeakerConfig(out c) != 0 ? -1 : (c & 0xFF) == 2 ? 1 : Array.IndexOf(codes, c & 0xFF); }
            catch (DllNotFoundException) { return -1; } catch (COMException) { return -1; } finally { if (d != null) Marshal.ReleaseComObject(d); }
        }
    }

    /// <summary>One speaker or microphone on the Sound page.</summary>
    internal class DeviceCard : Paintable, IUnder
    {
        readonly string sub; readonly bool rec, main; readonly Slider level; readonly FlatButton mute, test, use; readonly System.Windows.Forms.Timer hear = new System.Windows.Forms.Timer(); Wave.Listener mic; int loud, peak;
        public DeviceCard(ControlPanel w, string name, int id, bool r, bool def, MethodInvoker chosen)
        {
            Text = name; rec = r; main = def; sub = def ? r ? "Programs record from here" : "Programs play through here" : "Ready to use"; Tag = "wide"; Height = 104; List<Mixer.Line> l = Mixer.Lines(r, id); Mixer.Line m = l.Find(delegate(Mixer.Line x) { return x.Main && Mixer.Level(x) >= 0; }) ?? (r ? l.Find(delegate(Mixer.Line x) { return x.Main || Mixer.Picked(x) == 1; }) ?? (l.Count > 0 ? l[0] : null) : null);
            test = new FlatButton(r ? "Listen" : "Test", r ? "volume" : "play", null); test.Click += delegate { if (rec) Listen(w, id); else { test.Enabled = false; Wave.Chime(id, this, delegate(string e) { if (IsDisposed) return; test.Enabled = true; if (e != null) Msg.Show(w, "Test sound", e, "error"); }); } }; Controls.Add(test);
            if (!def) { use = new FlatButton("Use this one", "check", delegate { chosen(); }); Controls.Add(use); }
            if (m != null) { int v = Mixer.Level(m); level = new Slider(0, 100, Math.Max(0, v)); level.Suffix = "%"; level.Enabled = v >= 0; level.Changed += delegate { Mixer.SetLevel(m, level.Value); }; if (!r && def) level.Released += delegate { System.Media.SystemSounds.Beep.Play(); }; int s = Mixer.Silent(m); mute = new FlatButton("", s == 1 ? "mute" : "volume", null); mute.Quiet = true; mute.Enabled = s >= 0; mute.Click += delegate { Mixer.Silence(m, Mixer.Silent(m) != 1); mute.Glyph = Mixer.Silent(m) == 1 ? "mute" : "volume"; mute.Invalidate(); }; Controls.Add(level); Controls.Add(mute); }
            hear.Interval = 60; hear.Tick += delegate { int v = mic == null ? 0 : mic.Level(); if (v >= 0) { loud = Math.Max(v, loud - 7); peak = Math.Max(loud, peak - 1); Invalidate(new Rectangle(66, 56, Width - 80, 40)); } }; Lay();
        }
        protected override void Dispose(bool d) { if (d) { hear.Dispose(); if (mic != null) mic.Dispose(); mic = null; } base.Dispose(d); }
        void Listen(ControlPanel w, int id)
        {
            if (mic != null) { hear.Stop(); mic.Dispose(); mic = null; loud = peak = 0; } else { mic = Wave.Listener.Open(id); if (mic == null) { Msg.Show(w, "Microphone", "Windows can't listen to this device. Another program may be using it.", "error"); return; } hear.Start(); } test.Text = mic == null ? "Listen" : "Stop"; test.Glyph = mic == null ? "volume" : "close"; if (level != null) level.Visible = mute.Visible = mic == null; Lay(); Invalidate();
        }
        void Lay() { if (test == null) return; int x = Width - 14; foreach (FlatButton b in new FlatButton[] { test, use }) if (b != null) { b.Width = b.Measure(); b.Location = new Point(x -= b.Width, 13); x -= 8; } if (level != null) { mute.SetBounds(62, 60, 32, 30); level.SetBounds(98, 63, Math.Max(80, Width - 112), 24); } }
        public void PaintUnder(Graphics g) { Rectangle r = ClientRectangle; Theme.Fill(g, Theme.Card, r, Theme.Radius(8)); Theme.Stroke(g, main ? Theme.Accent : Theme.CardLine, r, Theme.Radius(8)); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Lay(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.DrawImage(Ico.Get(rec ? "recorder" : "sound", 40), 14, 12, 40, 40); int w = (use ?? test).Left - 74;
            Theme.Draw(g, Text, Theme.Bold, new Rectangle(66, 11, w, 20), Theme.Text, Theme.Left); Theme.Draw(g, sub, Theme.Font, new Rectangle(66, 31, w, 18), main ? Theme.Accent : Theme.Sub, Theme.Left);
            if (mic != null) { Rectangle b = new Rectangle(66, 64, Width - 84, 8); Theme.Fill(g, Theme.Mix(Theme.Surface, Theme.Sub, .3), b, 4); if (loud > 1) Theme.Fill(g, Theme.Accent, new Rectangle(b.X, b.Y, Math.Max(8, b.Width * loud / 100), 8), 4); if (peak > 1) Theme.Fill(g, Theme.Text, new Rectangle(b.X + (b.Width - 2) * peak / 100, b.Y - 2, 2, 12), 0); Theme.Draw(g, peak < 8 ? "Say something. The bar moves when you're heard." : peak > 92 ? "Very loud. Lower the level a little." : "You can be heard.", Theme.Font, new Rectangle(66, 76, Width - 84, 20), Theme.Sub, Theme.Left); }
            else if (level == null) Theme.Draw(g, "This device has no level to set.", Theme.Font, new Rectangle(66, 64, Width - 84, 22), Theme.Sub, Theme.Left);
        }
    }
}
