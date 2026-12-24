// The Loopyblocks window: an inventory that shows every block. Click a slot to turn that block on or off.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class BlockPanel : Layer
{
    public const int W = 500, H = 330, Stack = 100, DropIn = 101, AllOn = 102, AllOff = 103, Shut = 104; const int Slots = 10;
    static readonly string[] Words = { "STACK UP", "DROP IN", "ALL ON", "ALL OFF" };
    static readonly Color Orange = Color.FromArgb(255, 106, 19), Lime = Color.FromArgb(150, 224, 74), Ink = Color.FromArgb(24, 18, 30), Back = Color.FromArgb(52, 42, 62), Pale = Color.FromArgb(236, 230, 240), Dim = Color.FromArgb(132, 120, 144);
    readonly Func<string, bool> isOn; readonly Func<string> note; readonly Action<int> act; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); int z = 1, hot = -1, down = -1; double turn; bool placed, moving; Point grab; int left, top;

    public BlockPanel(Func<string, bool> on, Func<string> foot, Action<int> a)
    {
        isOn = on; note = foot; act = a; Text = "Loopyblocks"; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) z = Math.Max(1, (int)Math.Round(g.DpiX / 96));
        timer.Interval = 40; timer.Tick += delegate { turn += 0.04; Redraw(); };
    }
    public void Open(Rectangle area)
    {
        if (!placed || !area.IntersectsWith(new Rectangle(left, top, W * z, 40 * z))) { left = area.Left + (area.Width - W * z) / 2; top = area.Top + (area.Height - H * z) / 2; placed = true; }
        hot = down = -1; Redraw(); if (!Visible) Show(); Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }
    public void Shutdown() { timer.Stop(); moving = false; Hide(); }
    public void Redraw()
    {
        bool[] on = new bool[Slots]; for (int i = 0; i < Slots; i++) on[i] = isOn(Kind.All[i].Id);
        using (Bitmap b = Picture(z, on, hot, down, turn, note()))
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); int[] px = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); Present(px, b.Width, b.Height, left, top);
        }
    }

    static Rectangle Slot(int i) { return new Rectangle(18 + i % 5 * 94, 50 + i / 5 * 106, 88, 100); }
    static Rectangle Button(int i) { return new Rectangle(18 + i * 118, 268, 110, 28); }
    static readonly Rectangle Cross = new Rectangle(462, 10, 22, 22);
    static int At(Point p)
    {
        for (int i = 0; i < Slots; i++) if (Slot(i).Contains(p)) return i; for (int i = 0; i < 4; i++) if (Button(i).Contains(p)) return Stack + i; return Cross.Contains(p) ? Shut : -1;
    }
    Point Spot(MouseEventArgs e) { return new Point(e.X / z, e.Y / z); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (moving) { Point c = Cursor.Position; left = c.X - grab.X; top = c.Y - grab.Y; Redraw(); return; }
        int n = At(Spot(e)); Cursor = n >= 0 ? Cursors.Hand : Cursors.Default; if (n == hot) return; hot = n; turn = 0; if (n >= 0 && n < Slots) timer.Start(); else timer.Stop(); Redraw();
    }
    protected override void OnMouseLeave(EventArgs e) { if (moving) return; hot = down = -1; timer.Stop(); if (Visible) Redraw(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return; Point p = Spot(e); down = At(p); if (down < 0 && p.Y < 42) { moving = true; Point c = Cursor.Position; grab = new Point(c.X - left, c.Y - top); Capture = true; } Redraw();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return; moving = false; int n = At(Spot(e)), was = down; down = -1; if (n >= 0 && n == was) { if (n == Shut) { Shutdown(); return; } act(n); } if (Visible) Redraw();
    }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) moving = false; }
    protected override void Dispose(bool d) { if (d) timer.Dispose(); base.Dispose(d); }

    // ---- drawing ----
    static void Fill(Graphics g, Color c, int x, int y, int w, int h) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h); }
    static Color Tint(Color c, double k) { return Color.FromArgb(c.A, (int)Math.Max(0, Math.Min(255, c.R * k)), (int)Math.Max(0, Math.Min(255, c.G * k)), (int)Math.Max(0, Math.Min(255, c.B * k))); }
    // a chunky box with cut corners, a light top edge and a dark bottom edge
    static void Plate(Graphics g, Rectangle r, Color c, bool pressed)
    {
        Fill(g, Ink, r.X + 2, r.Y, r.Width - 4, r.Height); Fill(g, Ink, r.X, r.Y + 2, r.Width, r.Height - 4); Fill(g, c, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Fill(g, Tint(c, pressed ? 0.7 : 1.35), r.X + 2, r.Y + 2, r.Width - 4, 2); Fill(g, Tint(c, pressed ? 1.2 : 0.65), r.X + 2, r.Bottom - 5, r.Width - 4, 3);
    }
    static void Write(Graphics g, string s, Font f, Color c, int mid, int y)
    {
        float w = s.Length * 8; int x = (int)(mid - w / 2); using (SolidBrush d = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.DrawString(s, f, d, x + 1, y + 1, StringFormat.GenericTypographic); using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, StringFormat.GenericTypographic);
    }
    static readonly ImageAttributes Gray = MakeGray();
    static ImageAttributes MakeGray()
    {
        ImageAttributes a = new ImageAttributes(); a.SetColorMatrix(new ColorMatrix(new float[][] { new float[] { 0.22f, 0.22f, 0.24f, 0, 0 }, new float[] { 0.40f, 0.40f, 0.42f, 0, 0 }, new float[] { 0.10f, 0.10f, 0.12f, 0, 0 }, new float[] { 0, 0, 0, 0.55f, 0 }, new float[] { 0, 0, 0, 0, 1 } })); return a;
    }
    public static Bitmap Picture(int z, bool[] on, int hot, int down, double turn, string foot)
    {
        Bitmap b = new Bitmap(W * z, H * z, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) using (Font f = new Font(Bubble.Family(), 8, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            g.ScaleTransform(z, z); g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; g.InterpolationMode = InterpolationMode.NearestNeighbor;
            Plate(g, new Rectangle(0, 0, W, H), Back, false); Fill(g, Tint(Back, 0.8), 8, 42, W - 16, H - 52);
            Fill(g, Orange, 2, 4, W - 4, 34); Fill(g, Tint(Orange, 1.3), 2, 2, W - 4, 2); Fill(g, Tint(Orange, 0.62), 2, 36, W - 4, 3); Write(g, "LOOPYBLOCKS", f, Color.White, W / 2, 17);
            Plate(g, Cross, hot == Shut ? Color.FromArgb(232, 60, 52) : Color.FromArgb(178, 62, 20), down == Shut); Write(g, "X", f, Color.White, Cross.X + 11, Cross.Y + 7);
            for (int i = 0; i < Slots; i++)
            {
                Kind k = Kind.All[i]; Rectangle r = Slot(i); bool over = hot == i; Color c = on[i] ? Color.FromArgb(92, 74, 110) : Color.FromArgb(50, 41, 58); if (over) c = Tint(c, 1.18);
                Plate(g, r, c, down == i); if (on[i]) { Fill(g, Lime, r.X + 2, r.Bottom - 5, r.Width - 4, 3); }
                Fill(g, Ink, r.Right - 17, r.Y + 7, 10, 10); Fill(g, on[i] ? Lime : Color.FromArgb(84, 72, 94), r.Right - 15, r.Y + 9, 6, 6);
                Renderer p = new Renderer(80 * z, 74 * z); double e = 20 * z, tilt = over ? Math.Sin(turn * 3) * 0.32 : 0; p.Shadow(41 * z, 62 * z, 27 * z, 5 * z, 0.45); k.Draw(p, 35 * z, (62 - 20 * k.Tall) * z - (over ? 3 * z : 0), tilt, e, e * k.Tall);
                using (Bitmap m = p.ToBitmap()) g.DrawImage(m, new Rectangle(r.X + 4, r.Y + 6, 80, 74), 0, 0, m.Width, m.Height, GraphicsUnit.Pixel, on[i] ? null : Gray);
                Write(g, k.Name.ToUpperInvariant(), f, on[i] ? Pale : Dim, r.X + r.Width / 2, r.Y + 83);
            }
            for (int i = 0; i < 4; i++) { Rectangle r = Button(i); bool over = hot == Stack + i, press = down == Stack + i; Color c = i < 2 ? Orange : Color.FromArgb(104, 86, 122); Plate(g, r, over ? Tint(c, 1.15) : c, press); Write(g, Words[i], f, Color.White, r.X + r.Width / 2, r.Y + (press ? 11 : 10)); }
            Write(g, foot, f, Dim, W / 2, 307);
        }
        return b;
    }
}
