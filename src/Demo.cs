// Draws the pictures for the README and the program icon, without a desktop.
// Loopyball.exe demo <folder>
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class Demo
{
    const double Dt = 1 / 25.0;

    static int[] Backdrop(int w, int h, int bar)
    {
        using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                using (LinearGradientBrush sky = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(38, 30, 62), Color.FromArgb(232, 112, 84), 90f)) g.FillRectangle(sky, 0, 0, w, h);
                Random r = new Random(7); int x = 0;
                while (x < w) { int bw = 34 + r.Next(46), bh = 40 + r.Next(h / 3); using (SolidBrush s = new SolidBrush(Color.FromArgb(34 + r.Next(10), 26 + r.Next(6), 48 + r.Next(10)))) g.FillRectangle(s, x, h - bar - bh, bw, bh); x += bw + r.Next(8); }
                if (bar > 0) using (SolidBrush s = new SolidBrush(Color.FromArgb(28, 28, 31))) g.FillRectangle(s, 0, h - bar, w, bar);
            }
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); int[] px = new int[w * h];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); return px;
        }
    }
    static void Save(Renderer r, string dir, int i) { using (Bitmap b = r.ToBitmap()) b.Save(Path.Combine(dir, i.ToString("0000") + ".png"), ImageFormat.Png); }
    static string Sub(string dir, string n) { string p = Path.Combine(dir, n); if (Directory.Exists(p)) Directory.Delete(p, true); Directory.CreateDirectory(p); return p; }
    static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
    static Quat Face(double a, double b) { return Quat.Axis(0, 1, 0, a) * Quat.Axis(1, 0, 0, 0.1 + b); }
    static double Lid(double t) { return t < 0 ? 0 : t < 0.35 ? 1.22 * Ease(t / 0.35) : t < 1.7 ? 1.22 : 1.22 * (1 - Ease((t - 1.7) / 0.3)); }

    static void Ball(Renderer r, double x, double y, double R, double ground, Quat q, Skin k, double open, double glow)
    {
        double lift = ground - R - y; if (lift < R * 1.1) r.Shadow(x, ground, R * 0.92, R * 0.17, 0.42 * (1 - lift / (R * 1.1)));
        if (open > 0.05) r.Glow(x, y - R * 0.35, R * 1.9 * Math.Min(1, open), 0.72, 0.9, 1, 0.85 * Math.Min(1, open));
        r.Ball(x, y, R, q, k, open, glow, 0);
        if (open > 0.05) r.Glow(x, y - R * 0.18, R * 0.85 * Math.Min(1, open), 1, 1, 1, 0.75);
    }

    static void Play(string dir)
    {
        int w = 640, h = 250, bar = 30; int[] bg = Backdrop(w, h, bar); Renderer r = new Renderer(w, h); double R = 40, g = h - bar + 1, x = 110, y = -40, vx = 150, vy = 0; Quat q = Face(0, 0); Skin k = Skin.All[0];
        for (int i = 0; i < 245; i++)
        {
            double t = i * Dt, open = 0, glow = 0;
            if (t < 3.0) for (int n = 0; n < 8; n++) { double d = Dt / 8; vy += 1700 * d; x += vx * d; y += vy * d; q = (Quat.Axis(0, 0, 1, -vx * d / R) * q).Norm(); if (y > g - R) { y = g - R; vy = vy > 90 ? -vy * 0.55 : 0; if (vy == 0) vx *= 1 - 2 * d; } }
            else if (t < 4.6) { y = g - R; q = Quat.Toward(q, Face(Math.Sin((t - 3) * 3.6) * 0.6, 0), 0.22); }
            else if (t < 7.2) { double u = t - 4.6, ph = u % 0.85, amp = ph < 0.5 && u < 2.55 ? Math.Sin(ph / 0.5 * Math.PI * 2) * 0.42 * (1 - ph) : 0; q = Quat.Axis(0, 0, 1, amp) * Quat.Axis(1, 0, 0, 0.12); glow = ph < 0.5 ? 0.9 : 0.25; }
            else { open = Lid(t - 7.4); q = Quat.Toward(q, Quat.Axis(1, 0, 0, 0.2), 0.3); }
            Array.Copy(bg, r.Px, bg.Length); Ball(r, x, y, R, g, q, k, open, glow); Save(r, dir, i);
        }
    }

    // blocks drop into a pyramid, then the ball knocks it over
    static void Stack(string dir)
    {
        int w = 640, h = 300, bar = 30; int[] bg = Backdrop(w, h, bar); Renderer r = new Renderer(w, h); World u = new World(); Rectangle a = new Rectangle(0, 0, w, h - bar + 1); System.Collections.Generic.List<Body> l = new System.Collections.Generic.List<Body>();
        foreach (Kind k in Kind.All) { Body b = new Body(); b.Box(24, 24 * k.Tall, k.Mu); b.Pad = 48 * Kind.Deep; l.Add(b); }
        Arrange.Pyramid(l, a, 0); double[] home = new double[l.Count]; for (int i = 0; i < l.Count; i++) { home[i] = l[i].X - 60; l[i].On = false; u.Add(l[i]); }
        Body o = new Body(); o.Round(32); o.Area = a; o.Damp = 0.8; o.X = -200; o.On = false; u.Add(o); Quat q = Face(0, 0);
        for (int i = 0; i < 210; i++)
        {
            for (int j = 0; j < l.Count; j++) if (i == 4 + j * 7) { l[j].On = true; l[j].X = home[j]; l[j].Y = -40; u.Wake(); }
            if (i == 108) { o.On = true; o.X = 34; o.Y = 60; o.Vx = 1050; o.Vy = -120; u.Wake(); }
            double was = o.X; u.Step(Dt / 2); u.Step(Dt / 2); q = (Quat.Axis(0, 0, 1, -(o.X - was) / o.R) * q).Norm(); Array.Copy(bg, r.Px, bg.Length);
            System.Collections.Generic.List<Body> z = new System.Collections.Generic.List<Body>(u.All); z.Sort(delegate(Body c, Body d) { return (c.X - c.Y).CompareTo(d.X - d.Y); });
            foreach (Body b in z) { if (!b.On) continue; if (b.Ball) Ball(r, b.X, b.Y, b.R, a.Bottom, q, Skin.All[0], 0, 0); else { double lift = a.Bottom - b.Low; if (lift < 16) r.Shadow(b.X + 6, a.Bottom - 1, 34, 5, 0.45 * (1 - Math.Max(0, lift) / 16)); Kind.All[l.IndexOf(b)].Draw(r, Math.Round(b.X), Math.Round(b.Y), b.A, b.Hw, b.Hh); } }
            Save(r, dir, i);
        }
    }

    // the whole thing on a desktop: blocks, ball and the Loopyblocks window
    static void Desktop(string file)
    {
        int w = 1100, h = 620, bar = 40; Renderer r = new Renderer(w, h); Array.Copy(Backdrop(w, h, bar), r.Px, w * h); Rectangle a = new Rectangle(0, 0, w, h - bar + 1); System.Collections.Generic.List<Body> l = new System.Collections.Generic.List<Body>();
        foreach (Kind k in Kind.All) { Body b = new Body(); b.Box(40, 40 * k.Tall, k.Mu); b.Pad = 80 * Kind.Deep; l.Add(b); }
        Arrange.Pyramid(l, a, w); double move = 215 - w * 0.26; r.Shadow(215, a.Bottom, 215, 8, 0.45);
        for (int i = 0; i < l.Count; i++) { Body b = l[i]; Kind.All[i].Draw(r, Math.Round(b.X + move), Math.Round(b.Y + (b.Y < a.Bottom - 300 ? 0 : 1)), 0, b.Hw, b.Hh); }
        Ball(r, 520, a.Bottom - 48, 48, a.Bottom, Face(0.25, -0.1), Skin.All[0], 0, 0); bool[] on = new bool[Kind.All.Length]; for (int i = 0; i < on.Length; i++) on[i] = true;
        using (Bitmap b = r.ToBitmap()) using (Bitmap m = BlockPanel.Picture(1, on, 6, -1, 0.35, "CLICK A BLOCK TO TURN IT ON OR OFF")) { using (Graphics g = Graphics.FromImage(b)) g.DrawImage(m, 560, 70, m.Width, m.Height); b.Save(file, ImageFormat.Png); }
    }
    static void Every(string file)
    {
        int w = 1100, h = 300; Renderer r = new Renderer(w, h); Array.Copy(Backdrop(w, h, 0), r.Px, w * h);
        for (int i = 0; i < Kind.All.Length; i++) { Kind k = Kind.All[i]; double x = 100 + i % 5 * 215, y = i < 5 ? 88 : 224, e = 44; r.Shadow(x + 10, y + e, 62, 9, 0.45); k.Draw(r, x, y + e - e * k.Tall, 0, e, e * k.Tall); }
        using (Bitmap b = r.ToBitmap()) b.Save(file, ImageFormat.Png);
    }

    static void Looks(string dir)
    {
        int w = 640, h = 160; int[] bg = Backdrop(w, h, 0); Renderer[] one = new Renderer[Skin.All.Length]; Renderer r = new Renderer(w, h);
        for (int i = 0; i < 75; i++)
        {
            double a = i / 75.0 * Math.PI * 2; Array.Copy(bg, r.Px, bg.Length);
            for (int s = 0; s < one.Length; s++) Ball(r, 72 + s * 124, 78, 48, 128, Quat.Axis(1, 0, 0, 0.32) * Quat.Axis(0, 1, 0, a + s * 0.25), Skin.All[s], 0, 0);
            Save(r, dir, i);
        }
    }

    static void Stats(string file)
    {
        int w = 300, h = 300, bar = 30; Renderer r = new Renderer(w, h); Array.Copy(Backdrop(w, h, bar), r.Px, w * h); Ball(r, 150, h - bar + 1 - 48, 48, h - bar + 1, Face(0, 0), Skin.All[0], 0, 0);
        using (Bitmap b = r.ToBitmap()) using (Bitmap s = Bubble.Draw(new string[] { "20:15  FRI 1 MAY", "CPU 8%", "RAM 7/32 GB", "UP  2H 31M" }))
        { using (Graphics g = Graphics.FromImage(b)) g.DrawImage(s, 150 - s.Width / 2, h - bar + 1 - 96 - 8 - s.Height, s.Width, s.Height); b.Save(file, ImageFormat.Png); }
    }
    static void Menu(string file)
    {
        Settings c = new Settings(); c.Hidden = false; c.Blocks = false; Pet p = new Pet(c, 0); p.menu.Show(-3000, -3000); System.Windows.Forms.Application.DoEvents();
        foreach (System.Windows.Forms.ToolStripItem i in p.menu.Items) if (i.Text == "Start with Windows") ((System.Windows.Forms.ToolStripMenuItem)i).Checked = true;
        using (Bitmap b = new Bitmap(p.menu.Width, p.menu.Height)) { p.menu.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(file, ImageFormat.Png); }
        p.HideTray(); p.menu.Close();
    }

    static void Icon(string file)
    {
        int[] sizes = { 16, 24, 32, 48, 256 }; byte[][] png = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            int z = sizes[i]; Renderer r = new Renderer(z * 4, z * 4); r.Ball(z * 2, z * 2, z * 1.9, Quat.Axis(0, 1, 0, -0.2) * Quat.Axis(1, 0, 0, 0.18), Skin.All[0], 0, 0, 0);
            using (Bitmap big = r.ToBitmap()) using (Bitmap b = new Bitmap(z, z, PixelFormat.Format32bppArgb)) using (MemoryStream m = new MemoryStream())
            { using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(big, 0, 0, z, z); } b.Save(m, ImageFormat.Png); png[i] = m.ToArray(); if (z == 256) b.Save(Path.ChangeExtension(file, ".png"), ImageFormat.Png); }
        }
        using (BinaryWriter o = new BinaryWriter(File.Create(file)))
        {
            o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { o.Write((byte)(sizes[i] & 255)); o.Write((byte)(sizes[i] & 255)); o.Write((short)0); o.Write((short)1); o.Write((short)32); o.Write(png[i].Length); o.Write(at); at += png[i].Length; }
            foreach (byte[] p in png) o.Write(p);
        }
    }

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir); Icon(Path.Combine(dir, "app.ico")); Stats(Path.Combine(dir, "stats.png")); using (Bitmap b = BlockPanel.Picture(2, new bool[] { true, true, true, true, false, true, true, true, false, true }, 6, -1, 0.35, "CLICK A BLOCK TO TURN IT ON OR OFF")) b.Save(Path.Combine(dir, "panel.png"), ImageFormat.Png); Menu(Path.Combine(dir, "menu.png")); Desktop(Path.Combine(dir, "desktop.png")); Every(Path.Combine(dir, "every-block.png")); Play(Sub(dir, "play")); Looks(Sub(dir, "looks")); Stack(Sub(dir, "blocks"));
    }
}
