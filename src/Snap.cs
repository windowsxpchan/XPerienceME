using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>Snaps windows to halves and quarters of the screen. The size from before is kept on the window itself, so the taskbar and the frame process share it.</summary>
    internal static class Snap
    {
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        public enum Zone { None, Left, Right, TopLeft, TopRight, BottomLeft, BottomRight, Max }
        const string P = "XPerienceME.Snap";

        public static bool Can(IntPtr h) { return h != IntPtr.Zero && (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x40000000) == 0 && (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x50000) != 0 && Native.IsWindowVisible(h) && WindowList.Wanted(h); }
        public static Zone Of(IntPtr h) { int z = (int)GetProp(h, P); if (z == 0) return Zone.None; Native.RECT r; Native.GetWindowRect(h, out r); return r.ToRectangle() == Area((Zone)z, Screen.FromHandle(h)) ? (Zone)z : Zone.None; }
        public static Rectangle Area(Zone z, Screen s)
        {
            Rectangle a = s.WorkingArea; int w = a.Width / 2, h = a.Height / 2;
            switch (z) { case Zone.Left: return new Rectangle(a.X, a.Y, w, a.Height); case Zone.Right: return new Rectangle(a.X + w, a.Y, a.Width - w, a.Height); case Zone.TopLeft: return new Rectangle(a.X, a.Y, w, h); case Zone.TopRight: return new Rectangle(a.X + w, a.Y, a.Width - w, h); case Zone.BottomLeft: return new Rectangle(a.X, a.Y + h, w, a.Height - h); case Zone.BottomRight: return new Rectangle(a.X + w, a.Y + h, a.Width - w, a.Height - h); default: return a; }
        }
        /// <summary>The zone the pointer asks for while a window is dragged.</summary>
        public static Zone At(Point p)
        {
            Rectangle b = Screen.FromPoint(p).Bounds; const int e = 6; int corner = b.Height / 6; bool l = p.X <= b.X + e, r = p.X >= b.Right - 1 - e;
            if (l || r) { if (p.Y < b.Y + corner) return l ? Zone.TopLeft : Zone.TopRight; if (p.Y > b.Bottom - corner) return l ? Zone.BottomLeft : Zone.BottomRight; return l ? Zone.Left : Zone.Right; } return p.Y <= b.Y + e ? Zone.Max : Zone.None;
        }
        static void Remember(IntPtr h, Rectangle r) { SetProp(h, P + "X", new IntPtr(r.X + 100000)); SetProp(h, P + "Y", new IntPtr(r.Y + 100000)); SetProp(h, P + "W", new IntPtr(r.Width)); SetProp(h, P + "H", new IntPtr(r.Height)); }
        public static Rectangle Before(IntPtr h) { int w = (int)GetProp(h, P + "W"); return w == 0 ? Rectangle.Empty : new Rectangle((int)GetProp(h, P + "X") - 100000, (int)GetProp(h, P + "Y") - 100000, w, (int)GetProp(h, P + "H")); }
        static void Forget(IntPtr h) { foreach (string s in new string[] { "", "X", "Y", "W", "H" }) RemoveProp(h, P + s); }
        public static void To(IntPtr h, Zone z, Screen s, Rectangle before)
        {
            if (Of(h) == Zone.None && !Native.IsZoomed(h)) { if (before.IsEmpty) { Native.RECT r; Native.GetWindowRect(h, out r); before = r.ToRectangle(); } Remember(h, before); }
            if (z == Zone.Max) { if (!before.IsEmpty) Move(h, before); SetProp(h, P, IntPtr.Zero); Native.ShowWindowAsync(h, 3); return; } if (Native.IsZoomed(h)) Native.ShowWindow(h, 9); SetProp(h, P, new IntPtr((int)z)); Move(h, Area(z, s));
        }
        static void Move(IntPtr h, Rectangle r) { Native.SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x4014); }
        public static void Back(IntPtr h) { Rectangle r = Before(h); if (Native.IsZoomed(h)) { Native.ShowWindowAsync(h, 9); return; } if (!r.IsEmpty) Move(h, r); Forget(h); }
        /// <summary>Puts a snapped window back to its own size under the pointer, as a drag begins.</summary>
        public static bool Loosen(IntPtr h, Point p)
        {
            Native.RECT c; Native.GetWindowRect(h, out c); Rectangle now = c.ToRectangle(), r = Before(h); bool zoom = Native.IsZoomed(h); if (!zoom && (GetProp(h, P) == IntPtr.Zero || r.IsEmpty)) return false; // not Of(h): the drag may have moved it already
            if (zoom) { Native.ShowWindow(h, 9); Native.GetWindowRect(h, out c); r = c.ToRectangle(); } r.X = p.X - (int)((long)(p.X - now.X) * r.Width / Math.Max(1, now.Width)); r.Y = p.Y - Math.Min(p.Y - Math.Max(now.Y, Screen.FromPoint(p).Bounds.Y), 24); Native.SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x14); Forget(h); return true;
        }
        public static void Key(Keys k)
        {
            IntPtr h = Native.GetForegroundWindow(); if (!Can(h)) return; Zone z = Of(h); bool max = Native.IsZoomed(h), fit = (Native.GetWindowLong(h, Native.GWL_STYLE) & 0x40000) != 0; Screen s = Screen.FromHandle(h);
            if (k == Keys.Up) { if (fit && z == Zone.Left) To(h, Zone.TopLeft, s, Rectangle.Empty); else if (fit && z == Zone.Right) To(h, Zone.TopRight, s, Rectangle.Empty); else if (z == Zone.BottomLeft) To(h, Zone.Left, s, Rectangle.Empty); else if (z == Zone.BottomRight) To(h, Zone.Right, s, Rectangle.Empty); else if ((Native.GetWindowLong(h, Native.GWL_STYLE) & 0x10000) != 0) Native.ShowWindowAsync(h, 3); return; }
            if (k == Keys.Down) { if (max) Native.ShowWindowAsync(h, 9); else if (z == Zone.Left) To(h, Zone.BottomLeft, s, Rectangle.Empty); else if (z == Zone.Right) To(h, Zone.BottomRight, s, Rectangle.Empty); else if (z == Zone.TopLeft) To(h, Zone.Left, s, Rectangle.Empty); else if (z == Zone.TopRight) To(h, Zone.Right, s, Rectangle.Empty); else if (z != Zone.None) Back(h); else Native.ShowWindowAsync(h, 6); return; }
            if (!fit) return; bool left = k == Keys.Left; if (!max && (z == (left ? Zone.Right : Zone.Left))) { Back(h); return; } To(h, z == (left ? Zone.TopRight : Zone.TopLeft) ? (left ? Zone.TopLeft : Zone.TopRight) : z == (left ? Zone.BottomRight : Zone.BottomLeft) ? (left ? Zone.BottomLeft : Zone.BottomRight) : left ? Zone.Left : Zone.Right, s, Rectangle.Empty);
        }
    }

    /// <summary>The translucent sheet that shows where a dragged window will land.</summary>
    internal class SnapPreview : Form
    {
        public SnapPreview() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; Opacity = .34; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x80020; return p; } }
        public void At(Rectangle r)
        {
            if (r.IsEmpty) { if (Visible) Hide(); return; } r.Inflate(-8, -8); if (Visible && Bounds == r) return; BackColor = Theme.Accent; Bounds = r; Region old = Region; using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, r.Width, r.Height), Math.Max(4, Settings.CornerRadius))) Region = new Region(p); if (old != null) old.Dispose(); if (!Visible) Show(); Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) { using (Pen p = new Pen(Color.White, 3)) using (GraphicsPath q = Theme.Round(new RectangleF(1.5f, 1.5f, Width - 4, Height - 4), Math.Max(4, Settings.CornerRadius))) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.DrawPath(p, q); } }
    }
}
