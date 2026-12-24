// Loopyball: an animated 3D ball that lives on the desktop and hides in the tray.
// Everything is drawn by a small ray tracer into a transparent window. No other files are needed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Loopyball")]
[assembly: AssemblyProduct("Loopyball")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; public P(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Blend { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] public struct BmiHeader { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, Xp, Yp, Used, Important; }
    [StructLayout(LayoutKind.Sequential)] public struct LastInput { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] public class Mem { public uint Length = 64, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }

    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref P pos, ref P size, IntPtr src, ref P srcPos, int key, ref Blend b, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BmiHeader b, int usage, out IntPtr bits, IntPtr sec, int off);
    [DllImport("gdi32.dll")] public static extern IntPtr AddFontMemResourceEx(IntPtr p, int len, IntPtr r, ref uint n);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    public static string Class(IntPtr h) { StringBuilder s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LastInput l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int s);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx([In, Out] Mem m);
    [DllImport("kernel32.dll")] public static extern bool AttachConsole(int pid);
}

struct V3
{
    public double X, Y, Z;
    public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
    public double Dot(V3 o) { return X * o.X + Y * o.Y + Z * o.Z; }
    public V3 Norm() { double l = Math.Sqrt(Dot(this)); return new V3(X / l, Y / l, Z / l); }
}

struct Quat
{
    public double W, X, Y, Z;
    public Quat(double w, double x, double y, double z) { W = w; X = x; Y = y; Z = z; }
    public static Quat Axis(double x, double y, double z, double a) { double s = Math.Sin(a / 2); return new Quat(Math.Cos(a / 2), x * s, y * s, z * s); }
    public static Quat operator *(Quat a, Quat b)
    {
        return new Quat(a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z, a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);
    }
    public Quat Norm() { double l = Math.Sqrt(W * W + X * X + Y * Y + Z * Z); return new Quat(W / l, X / l, Y / l, Z / l); }
    public double Dot(Quat o) { return W * o.W + X * o.X + Y * o.Y + Z * o.Z; }
    public static Quat Toward(Quat a, Quat b, double t)
    {
        if (a.Dot(b) < 0) b = new Quat(-b.W, -b.X, -b.Y, -b.Z);
        return new Quat(a.W + (b.W - a.W) * t, a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t).Norm();
    }
    // rows of the ball-to-view matrix
    public double[] Matrix()
    {
        return new double[] {
            1 - 2 * (Y * Y + Z * Z), 2 * (X * Y - W * Z), 2 * (X * Z + W * Y),
            2 * (X * Y + W * Z), 1 - 2 * (X * X + Z * Z), 2 * (Y * Z - W * X),
            2 * (X * Z - W * Y), 2 * (Y * Z + W * X), 1 - 2 * (X * X + Y * Y) };
    }
}

class Skin
{
    public string Id, Name; public double[] Top, Mark, Bottom, Band; public int Pattern;
    static double[] C(int r, int g, int b) { return new double[] { r / 255.0, g / 255.0, b / 255.0 }; }
    public static readonly Skin[] All = {
        new Skin { Id = "red", Name = "Classic red", Top = C(226, 32, 36), Mark = C(226, 32, 36), Bottom = C(240, 240, 242), Band = C(24, 24, 27), Pattern = 0 },
        new Skin { Id = "blue", Name = "Blue and red", Top = C(30, 104, 206), Mark = C(222, 40, 44), Bottom = C(240, 240, 242), Band = C(24, 24, 27), Pattern = 1 },
        new Skin { Id = "gold", Name = "Black and gold", Top = C(44, 44, 50), Mark = C(250, 190, 24), Bottom = C(240, 240, 242), Band = C(20, 20, 23), Pattern = 1 },
        new Skin { Id = "purple", Name = "Purple", Top = C(112, 46, 160), Mark = C(238, 92, 168), Bottom = C(240, 240, 242), Band = C(24, 24, 27), Pattern = 2 },
        new Skin { Id = "loopy", Name = "Loopy gray and orange", Top = C(255, 106, 19), Mark = C(255, 158, 68), Bottom = C(150, 150, 156), Band = C(30, 30, 33), Pattern = 0 } };
    public static Skin Find(string id) { foreach (Skin s in All) if (s.Id == id) return s; return All[0]; }
}

// Draws the ball. Pixels are premultiplied BGRA.
class Renderer
{
    public int W, H; public int[] Px;
    static readonly V3 L = new V3(-0.42, 0.74, 0.62).Norm();
    static readonly V3 Hv = new V3(L.X, L.Y, L.Z + 1).Norm();
    double cacheR = -1; int cacheN; float[] cShade, cAdd;

    public Renderer(int w, int h) { W = w; H = h; Px = new int[w * h]; }
    public void Clear() { Array.Clear(Px, 0, Px.Length); }

    static double Step(double a, double b, double x) { if (x <= a) return 0; if (x >= b) return 1; x = (x - a) / (b - a); return x * x * (3 - 2 * x); }
    static double Mix(double a, double b, double t) { return a + (b - a) * t; }

    static void Light(double x, double y, double z, out double shade, out double add)
    {
        double d = x * L.X + y * L.Y + z * L.Z;
        double wrap = Math.Max(0, (d + 0.30) / 1.30);
        shade = 0.34 + 0.80 * wrap * wrap + 0.30 * Math.Max(0, -y) * (0.35 + 0.65 * z);
        double s = Math.Max(0, x * Hv.X + y * Hv.Y + z * Hv.Z);
        add = 0.55 * Math.Pow(s, 90);
        // soft window reflection, upper left
        double rx = 2 * z * x, ry = 2 * z * y;
        add += 0.30 * Step(-0.92, -0.72, rx) * (1 - Step(-0.34, -0.20, rx)) * Step(0.34, 0.46, ry) * (1 - Step(0.80, 0.94, ry));
        double f = 1 - Math.Max(0, z); add += 0.20 * f * f * f * (0.35 + 0.65 * Math.Max(0, y + 0.3));
    }

    static void Surface(Skin k, double x, double y, double z, double w, double glow, out double r, out double g, out double b, out double gloss)
    {
        double[] t = k.Top, m = k.Mark, o = k.Bottom, n = k.Band; double mk = 0;
        if (y > 0)
        {
            if (k.Pattern == 1) { double q = Math.Abs(Math.Abs(x) - 0.52); mk = (1 - Step(0.12 - w, 0.12 + w, q)) * Step(0.20 - w, 0.20 + w, y); }
            else if (k.Pattern == 2) { double q = Math.Abs(x) * 0.66 + y * 0.62 + z * 0.42; mk = Step(0.93 - w * 0.4, 0.93 + w * 0.4, q); }
        }
        double up = Step(-w, w, y);
        r = Mix(o[0], Mix(t[0], m[0], mk), up); g = Mix(o[1], Mix(t[1], m[1], mk), up); b = Mix(o[2], Mix(t[2], m[2], mk), up);
        gloss = 1;
        double a = Math.Abs(y);
        double seam = 1 - 0.38 * (1 - Step(0.07, 0.17, a));
        double q2 = z > 0 ? Math.Sqrt(x * x + y * y) : 9;
        if (q2 < 0.5) seam *= 1 - 0.38 * (1 - Step(0.31, 0.42, q2));
        r *= seam; g *= seam; b *= seam;
        double band = 1 - Step(0.07 - w, 0.07 + w, a);
        if (q2 < 0.5) band = Math.Max(band, 1 - Step(0.315 - w, 0.315 + w, q2));
        r = Mix(r, n[0], band); g = Mix(g, n[1], band); b = Mix(b, n[2], band); gloss = Mix(1, 0.75, band);
        if (q2 < 0.3)
        {
            double btn = 1 - Step(0.215 - w, 0.215 + w, q2), ring = (1 - Step(0.018, 0.018 + 2 * w, Math.Abs(q2 - 0.135))) * 0.42;
            double e = 1 - 0.30 * Step(0.165, 0.215, q2);
            double br = 0.95 * e - ring, bg = 0.95 * e - ring, bb = 0.97 * e - ring;
            if (glow > 0 && q2 < 0.135) { br = Mix(br, 1.35, glow); bg = Mix(bg, 0.16, glow); bb = Mix(bb, 0.12, glow); }
            r = Mix(r, br, btn); g = Mix(g, bg, btn); b = Mix(b, bb, btn);
        }
    }

    public static int Pack(double r, double g, double b, double a)
    {
        int A = (int)(a * 255 + 0.5); if (A <= 0) return 0; if (A > 255) A = 255;
        int R = (int)(Math.Min(1, r) * a * 255 + 0.5), G = (int)(Math.Min(1, g) * a * 255 + 0.5), B = (int)(Math.Min(1, b) * a * 255 + 0.5);
        return (A << 24) | (Math.Max(0, R) << 16) | (Math.Max(0, G) << 8) | Math.Max(0, B);
    }

    public void Over(int i, int s)
    {
        int a = (s >> 24) & 255; if (a == 0) return; if (a == 255) { Px[i] = s; return; }
        int d = Px[i], k = 255 - a;
        int A = a + ((d >> 24) & 255) * k / 255, R = ((s >> 16) & 255) + ((d >> 16) & 255) * k / 255, G = ((s >> 8) & 255) + ((d >> 8) & 255) * k / 255, B = (s & 255) + (d & 255) * k / 255;
        Px[i] = (A << 24) | (R << 16) | (G << 8) | B;
    }

    public void Shadow(double cx, double cy, double rx, double ry, double alpha)
    {
        for (int y = Math.Max(0, (int)(cy - ry)); y < Math.Min(H, cy + ry + 1); y++)
            for (int x = Math.Max(0, (int)(cx - rx)); x < Math.Min(W, cx + rx + 1); x++)
            {
                double u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, q = 1 - u * u - v * v;
                if (q > 0) Over(y * W + x, Pack(0, 0, 0, alpha * q * q));
            }
    }

    public void Glow(double cx, double cy, double rad, double r, double g, double b, double alpha)
    {
        for (int y = Math.Max(0, (int)(cy - rad)); y < Math.Min(H, cy + rad + 1); y++)
            for (int x = Math.Max(0, (int)(cx - rad)); x < Math.Min(W, cx + rad + 1); x++)
            {
                double u = (x + 0.5 - cx) / rad, v = (y + 0.5 - cy) / rad, q = 1 - Math.Sqrt(u * u + v * v);
                if (q > 0) Over(y * W + x, Pack(r, g, b, Math.Min(1, alpha * q * q)));
            }
    }

    public void Block(double x, double y, double s, double r, double g, double b, double alpha)
    {
        int c = Pack(r, g, b, alpha), x0 = (int)Math.Round(x), y0 = (int)Math.Round(y), n = Math.Max(1, (int)Math.Round(s));
        for (int j = y0; j < y0 + n; j++) for (int i = x0; i < x0 + n; i++) if (i >= 0 && j >= 0 && i < W && j < H) Over(j * W + i, c);
    }

    public void Ball(double cx, double cy, double R, Quat q, Skin k, double open, double glow, double heat)
    {
        if (open > 0.001) { Open(cx, cy, R, q, k, open, glow, heat); return; }
        double[] m = q.Matrix();
        int n = (int)Math.Ceiling(R) + 1, x0 = (int)Math.Floor(cx) - n, y0 = (int)Math.Floor(cy) - n;
        double fx = cx - Math.Floor(cx), fy = cy - Math.Floor(cy);
        // lighting never turns with the ball, so it is worked out once per size
        bool cached = Math.Abs(cacheR - R) < 1e-9;
        if (!cached) { cacheN = 2 * n + 1; cShade = new float[cacheN * cacheN]; cAdd = new float[cacheN * cacheN]; }
        for (int j = 0; j < 2 * n + 1; j++)
            for (int i = 0; i < 2 * n + 1; i++)
            {
                int o = j * cacheN + i; double dx, dy, nz, sh, ad;
                if (!cached)
                {
                    dx = (i - n + 0.0) / R; dy = (n - j + 0.0) / R; double l = Math.Sqrt(dx * dx + dy * dy);
                    if (l > 1) { dx /= l; dy /= l; }
                    nz = Math.Sqrt(Math.Max(0, 1 - dx * dx - dy * dy)); Light(dx, dy, nz, out sh, out ad); cShade[o] = (float)sh; cAdd[o] = (float)ad;
                }
                int X = x0 + i, Y = y0 + j; if (X < 0 || Y < 0 || X >= W || Y >= H) continue;
                dx = (i - n + 0.5 - fx) / R; dy = -(j - n + 0.5 - fy) / R;
                double r = Math.Sqrt(dx * dx + dy * dy), cov = (1 - r) * R + 0.5; if (cov <= 0) continue; if (cov > 1) cov = 1;
                if (r > 1) { dx /= r; dy /= r; r = 1; }
                nz = Math.Sqrt(Math.Max(0, 1 - r * r));
                double lx = m[0] * dx + m[3] * dy + m[6] * nz, ly = m[1] * dx + m[4] * dy + m[7] * nz, lz = m[2] * dx + m[5] * dy + m[8] * nz;
                double cr, cg, cb, gl; Surface(k, lx, ly, lz, 0.8 / R / Math.Max(0.3, nz), glow, out cr, out cg, out cb, out gl);
                sh = cShade[o]; ad = cAdd[o] * gl;
                Over(Y * W + X, Pack(cr * sh * (1 + heat * 0.5) + ad + heat * 0.18, cg * sh * (1 - heat * 0.45) + ad, cb * sh * (1 - heat * 0.5) + ad, cov));
            }
        cacheR = R;
    }

    // Lid open: two half shells, the upper one turned about a hinge at the back.
    void Open(double cx, double cy, double R, Quat q, Skin k, double ang, double glow, double heat)
    {
        double[] m = q.Matrix(); double c = Math.Cos(ang), s = Math.Sin(ang);
        int x0 = Math.Max(0, (int)(cx - 2.1 * R)), x1 = Math.Min(W - 1, (int)(cx + 2.1 * R)), y0 = Math.Max(0, (int)(cy - 2.9 * R)), y1 = Math.Min(H - 1, (int)(cy + 1.1 * R + 1));
        double lit = Math.Min(1, ang / 0.6);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double ar = 0, ag = 0, ab = 0; int hit = 0;
                for (int e = 0; e < 4; e++)
                {
                    double dx = (x + 0.25 + 0.5 * (e & 1) - cx) / R, dy = (cy - y - 0.25 - 0.5 * (e >> 1)) / R;
                    double ox = m[0] * dx + m[3] * dy, oy = m[1] * dx + m[4] * dy, oz = m[2] * dx + m[5] * dy, vx = m[6], vy = m[7], vz = m[8];
                    double best = -9, px = 0, py = 0, pz = 0; bool lid = false, inside = false;
                    double d2 = 1 - (dx * dx + dy * dy);
                    if (d2 > 0)
                    {
                        double t = Math.Sqrt(d2);
                        for (int u = 0; u < 2; u++) { double tt = u == 0 ? t : -t, Y = oy + tt * vy; if (Y <= 0 && tt > best) { best = tt; px = ox + tt * vx; py = Y; pz = oz + tt * vz; inside = u == 1; } }
                    }
                    // ray in the lid's own space
                    double hz = oz + 1, ly = oy * c - hz * s, lz = oy * s + hz * c - 1, wy = vy * c - vz * s, wz = vy * s + vz * c;
                    double B = ox * vx + ly * wy + lz * wz, D = B * B - (ox * ox + ly * ly + lz * lz - 1);
                    if (D > 0)
                    {
                        double t = Math.Sqrt(D);
                        for (int u = 0; u < 2; u++) { double tt = u == 0 ? -B + t : -B - t, Y = ly + tt * wy; if (Y >= 0 && tt > best) { best = tt; px = ox + tt * vx; py = Y; pz = lz + tt * wz; inside = u == 1; lid = true; } }
                    }
                    if (best < -8) continue;
                    hit++;
                    double cr, cg, cb, gl, nx = px, ny = py, nz = pz;
                    if (lid) { ny = py * c + pz * s; nz = -py * s + pz * c; }
                    double Nx = m[0] * nx + m[1] * ny + m[2] * nz, Ny = m[3] * nx + m[4] * ny + m[5] * nz, Nz = m[6] * nx + m[7] * ny + m[8] * nz;
                    if (inside)
                    {
                        double f = 0.30 + 0.70 * lit * (1 - 0.55 * Math.Abs(py)); double rim = 1 - Step(0.05, 0.09, Math.Abs(py)); if (lid) { double depth = Math.Max(0, Nz * Nz); f *= 0.78 - 0.42 * depth + 0.25 * Math.Max(0, -Ny); lit = 0.35 * Math.Min(1, ang / 0.6); } else lit = Math.Min(1, ang / 0.6);
                        ar += Mix(0.62 * f + 0.25 * lit, 0.10, rim); ag += Mix(0.80 * f + 0.22 * lit, 0.10, rim); ab += Mix(0.95 * f + 0.20 * lit, 0.12, rim);
                    }
                    else
                    {
                        double sh, ad; Surface(k, px, py, pz, 0.5 / R / Math.Max(0.3, Math.Abs(Nz)), glow, out cr, out cg, out cb, out gl); Light(Nx, Ny, Math.Max(0, Nz), out sh, out ad); ad *= gl;
                        ar += Math.Min(1, cr * sh * (1 + heat * 0.5) + ad); ag += Math.Min(1, cg * sh * (1 - heat * 0.45) + ad); ab += Math.Min(1, cb * sh * (1 - heat * 0.5) + ad);
                    }
                }
                if (hit > 0) Over(y * W + x, Pack(ar / hit, ag / hit, ab / hit, hit / 4.0));
            }
    }

    public Bitmap ToBitmap()
    {
        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppPArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        Marshal.Copy(Px, 0, d.Scan0, Px.Length); b.UnlockBits(d); return b;
    }
}

class Settings
{
    public string Skin = "red"; public int Size = 96; public bool Roam = true, Top = false, Stats = true, ClickThrough = false, HideFull = true, Hidden = false, Blocks = true; public double X = 0.72; public string BlocksOff = "", Places = "";
    static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loopyball"); } }
    static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }
    public static Settings Load()
    {
        Settings s = new Settings();
        try
        {
            foreach (string line in File.ReadAllLines(FilePath))
            {
                int i = line.IndexOf('='); if (i < 1) continue; string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); bool on = v == "1"; double d;
                if (k == "skin") s.Skin = v; else if (k == "blocks") s.Blocks = on; else if (k == "blocksoff") s.BlocksOff = v; else if (k == "blockplaces") s.Places = v; else if (k == "roam") s.Roam = on; else if (k == "alwaysontop") s.Top = on; else if (k == "stats") s.Stats = on;
                else if (k == "clickthrough") s.ClickThrough = on; else if (k == "hidefullscreen") s.HideFull = on; else if (k == "hidden") s.Hidden = on;
                else if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { if (k == "size") s.Size = Math.Max(40, Math.Min(260, (int)d)); else if (k == "x") s.X = Math.Max(0, Math.Min(1, d)); }
            }
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
        return s;
    }
    public bool IsOn(string id) { return Array.IndexOf(BlocksOff.Split(','), id) < 0; }
    public void Turn(string id, bool on) { List<string> l = new List<string>(BlocksOff.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); l.Remove(id); if (!on) l.Add(id); BlocksOff = string.Join(",", l.ToArray()); }
    static string B(bool b) { return b ? "1" : "0"; }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(FilePath, new string[] { "skin=" + Skin, "size=" + Size, "roam=" + B(Roam), "alwaysontop=" + B(Top), "stats=" + B(Stats), "clickthrough=" + B(ClickThrough), "hidefullscreen=" + B(HideFull), "hidden=" + B(Hidden), "blocks=" + B(Blocks), "blocksoff=" + BlocksOff, "blockplaces=" + Places, "x=" + X.ToString("0.000", CultureInfo.InvariantCulture) });
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

// A click-friendly transparent window that shows a pixel buffer.
class Layer : Form
{
    IntPtr dc, dib, bits, old; int bw, bh;
    public Layer() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = "Loopyball"; }
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x80 | 0x08000000; return c; } }
    protected override bool ShowWithoutActivation { get { return true; } }
    public void Present(int[] px, int w, int h, int x, int y)
    {
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        try
        {
            if (w != bw || h != bh) { FreeDib(); Make(screen, w, h); }
            Marshal.Copy(px, 0, bits, w * h);
            Native.P pos = new Native.P(x, y), size = new Native.P(w, h), zero = new Native.P(0, 0); Native.Blend b = new Native.Blend(); b.Alpha = 255; b.Format = 1;
            Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, dc, ref zero, 0, ref b, 2);
        }
        finally { Native.ReleaseDC(IntPtr.Zero, screen); }
    }
    void Make(IntPtr screen, int w, int h)
    {
        Native.BmiHeader b = new Native.BmiHeader(); b.Size = 40; b.Width = w; b.Height = -h; b.Planes = 1; b.Bits = 32;
        dc = Native.CreateCompatibleDC(screen); dib = Native.CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0); old = Native.SelectObject(dc, dib); bw = w; bh = h;
    }
    void FreeDib() { if (dc == IntPtr.Zero) return; Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); dc = IntPtr.Zero; bw = bh = 0; }
    protected override void Dispose(bool d) { FreeDib(); base.Dispose(d); }
}

class Bubble : Layer
{
    static PrivateFontCollection fonts = new PrivateFontCollection(); static FontFamily family;
    public static FontFamily Family()
    {
        if (family != null) return family;
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("font.ttf"))
            {
                byte[] d = new byte[s.Length]; s.Read(d, 0, d.Length); IntPtr p = Marshal.AllocCoTaskMem(d.Length); Marshal.Copy(d, 0, p, d.Length);
                fonts.AddMemoryFont(p, d.Length); family = fonts.Families[0];
            }
        }
        catch (Exception) { family = FontFamily.GenericMonospace; }
        return family;
    }
    public static Bitmap Draw(string[] lines)
    {
        using (Font f = new Font(Family(), 8, FontStyle.Regular, GraphicsUnit.Pixel))
        using (Bitmap probe = new Bitmap(1, 1)) using (Graphics pg = Graphics.FromImage(probe))
        {
            int w = 0; foreach (string l in lines) w = Math.Max(w, (int)Math.Ceiling(pg.MeasureString(l, f, 999, StringFormat.GenericTypographic).Width));
            w += 24; int h = lines.Length * 15 + 15;
            Bitmap b = new Bitmap(w, h + 7, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) using (SolidBrush bg = new SolidBrush(Color.FromArgb(232, 18, 18, 20))) using (SolidBrush or = new SolidBrush(Color.FromArgb(255, 106, 19))) using (SolidBrush tx = new SolidBrush(Color.FromArgb(222, 222, 222)))
            {
                g.Clear(Color.Transparent); g.FillRectangle(bg, 0, 0, w, h); g.FillRectangle(or, 0, 0, w, 2);
                g.FillPolygon(bg, new Point[] { new Point(w / 2 - 7, h), new Point(w / 2 + 7, h), new Point(w / 2, h + 7) });
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < lines.Length; i++) g.DrawString(lines[i], f, i == 0 ? or : tx, 12, 11 + i * 15, StringFormat.GenericTypographic);
            }
            return b;
        }
    }
    public void Say(string[] lines, int cx, int bottom, Rectangle area)
    {
        using (Bitmap b = Draw(lines))
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); int[] px = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d);
            int x = Math.Max(area.Left + 4, Math.Min(area.Right - b.Width - 4, cx - b.Width / 2));
            if (!Visible) Show(); Present(px, b.Width, b.Height, x, Math.Max(area.Top + 4, bottom - b.Height)); Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
    }
}

// Hidden window that receives commands from a second copy of the program.
class Inbox : NativeWindow
{
    public const string Name = "Loopyball.Inbox"; readonly uint msg; readonly Action<int> go;
    public Inbox(uint m, Action<int> a) { msg = m; go = a; CreateParams c = new CreateParams(); c.Caption = Name; CreateHandle(c); }
    protected override void WndProc(ref Message m) { if (msg != 0 && m.Msg == (int)msg) go((int)m.WParam); else base.WndProc(ref m); }
}

class Pet : DeskLayer
{
    enum S { Idle, Roll, Air, Drag, Wobble, Open, ToTray, FromTray, Tray }
    class Dot { public double X, Y, Vx, Vy, Life, Max, Size; public int Kind; }

    readonly Settings cfg; readonly Bubble bubble = new Bubble(); readonly NotifyIcon tray = new NotifyIcon(); readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Random rnd = new Random(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly List<Dot> dots = new List<Dot>(); readonly Inbox inbox;
    internal readonly ContextMenuStrip menu = new ContextMenuStrip();
    Renderer ren; Icon[] icons; int iconAt = -1; double iconNext = 4, iconStart = -1;
    S st = S.Idle; double stT; double R, dragX, dragY, target, last, nextAct = 3, nextSlow, hoverT, heat, open, scale = 1, glow, trayFromX, trayFromY; Quat q = Quat.Axis(1, 0, 0, 0.12); Skin skin;
    readonly World world = new World(); readonly Body me = new Body(); readonly List<BlockWindow> blocks = new List<BlockWindow>(); List<DeskLayer> order = new List<DeskLayer>(); readonly ContextMenuStrip blockMenu = new ContextMenuStrip(); BlockWindow picked;
    double x { get { return me.X; } set { me.X = value; } } double y { get { return me.Y; } set { me.Y = value; } } double vx { get { return me.Vx; } set { me.Vx = value; } } double vy { get { return me.Vy; } set { me.Vy = value; } } Rectangle area { get { return me.Area; } set { me.Area = value; } }
    bool full, asleep, dirty = true, held, moved, bubbleOn; Point grab, downAt; double[] trail = new double[12]; int hot; long pi, pk, pu; double cpu; int frames; double busy;

    public Pet(Settings s, uint m)
    {
        cfg = s; inbox = new Inbox(m, Command); skin = Skin.Find(s.Skin); R = s.Size / 2.0; me.Round(R); world.Add(me); area = Screen.PrimaryScreen.WorkingArea; x = area.Left + R + (area.Width - 2 * R) * s.X; y = Ground; Native.GetSystemTimes(out pi, out pk, out pu);
        Build(); BuildMenu(); MakeIcons(); tray.Text = "Loopyball"; tray.Icon = icons[0]; tray.ContextMenuStrip = menu; tray.Visible = true;
        tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Toggle(); };
        if (s.Hidden) { st = S.Tray; scale = 0; } else { y = area.Top - R; Go(S.Air); }
        timer.Tick += delegate { Tick(); }; timer.Interval = 15; timer.Start();
        SystemEvents.DisplaySettingsChanged += DisplayChanged; SyncBlocks(); world.Rested = SaveBlocks;
    }
    double Ground { get { return area.Bottom - R; } }
    void DisplayChanged(object o, EventArgs e) { area = Screen.PrimaryScreen.WorkingArea; Clamp(); if (st == S.Idle || st == S.Roll || st == S.Wobble) Go(S.Air); Fence(); }
    void Clamp() { x = Math.Max(area.Left + R, Math.Min(area.Right - R, x)); y = Math.Max(area.Top - R, Math.Min(Ground, y)); }
    void Build() { ren = new Renderer((int)(R * 4.4) + 4, (int)(R * 4.3) + 4); dirty = true; }
    void Go(S s) { st = s; stT = 0; dirty = true; me.On = s != S.ToTray && s != S.FromTray && s != S.Tray; me.Drag = s == S.Drag; me.Damp = s == S.Air ? 1.8 : s == S.Roll ? 0 : 8; world.Wake(); }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Styles(); }
    void Styles()
    {
        Through(cfg.ClickThrough); foreach (BlockWindow b in blocks) b.Through(cfg.ClickThrough); lifted = false; Layers();
    }
    // Things further right and higher up are drawn in front, so that stacked blocks overlap correctly.
    double Front(DeskLayer w) { Body b = w == this ? me : ((BlockWindow)w).B; return b.X - b.Y; }
    void Layers()
    {
        order = new List<DeskLayer>(); order.Add(this); foreach (BlockWindow b in blocks) order.Add(b); order.Sort(delegate(DeskLayer a, DeskLayer b) { return Front(b).CompareTo(Front(a)); });
        Pin = !cfg.Top && !lifted; if (Pin) foreach (DeskLayer w in order) { Native.SetWindowPos(w.Handle, new IntPtr(-2), 0, 0, 0, 0, 0x13); Native.SetWindowPos(w.Handle, new IntPtr(1), 0, 0, 0, 0, 0x13); }
        else for (int i = order.Count - 1; i >= 0; i--) { Native.SetWindowPos(order[i].Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); Native.SetWindowPos(order[i].Handle, IntPtr.Zero, 0, 0, 0, 0, 0x13); }
    }
    void CheckOrder()
    {
        if (menu.Visible || blockMenu.Visible) return;
        for (int i = 0; i < order.Count; i++) for (int j = i + 1; j < order.Count; j++)
            {
                if (Front(order[i]) > Front(order[j]) - 2) continue; Body a = order[i] == this ? me : ((BlockWindow)order[i]).B, b = order[j] == this ? me : ((BlockWindow)order[j]).B;
                if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < (a.R + b.R) * 2) { Layers(); return; }
            }
    }

    // The ball stays on the desktop, behind every open window. "Show desktop" raises the desktop itself, so the ball is lifted with it.
    bool lifted; double nextLayer;
    void KeepOnDesktop()
    {
        if (cfg.Top) return;
        string f = Native.Class(Native.GetForegroundWindow()); bool desk = f == "WorkerW" || f == "Progman";
        if (!lifted && (desk || f == "Shell_TrayWnd") && DesktopAbove()) { lifted = true; Layers(); }
        else if (lifted && !desk && f != "Shell_TrayWnd") { lifted = false; Layers(); }
    }
    bool DesktopAbove()
    {
        int n = 0; for (IntPtr h = Native.GetWindow(Handle, 3); h != IntPtr.Zero && n++ < 2000; h = Native.GetWindow(h, 3)) if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return true;
        return false;
    }

    // ---- blocks ----
    static CultureInfo Inv { get { return CultureInfo.InvariantCulture; } }
    // Opens and closes block windows so that they match the settings.
    void SyncBlocks()
    {
        bool see = st != S.Tray && st != S.ToTray && !full; int edge = Arrange.Edge(cfg.Size); List<Body> fresh = new List<Body>();
        for (int i = blocks.Count - 1; i >= 0; i--) if (!cfg.Blocks || !cfg.IsOn(blocks[i].Kind.Id)) { BlockWindow w = blocks[i]; blocks.RemoveAt(i); order.Remove(w); world.Remove(w.B); w.Dispose(); }
        if (cfg.Blocks && see) foreach (Kind k in Kind.All)
            {
                Kind id = k; if (!cfg.IsOn(k.Id) || blocks.Exists(delegate(BlockWindow o) { return o.Kind == id; })) continue;
                BlockWindow w = new BlockWindow(k, edge, world, BlockClick); if (!Restore(w, edge)) fresh.Add(w.B); blocks.Add(w); world.Add(w.B); w.Through(cfg.ClickThrough);
            }
        Arrange.DropIn(fresh, Screen.PrimaryScreen.WorkingArea, rnd); foreach (BlockWindow w in blocks) { w.Paint3D(); if (w.Visible != see) w.Visible = see; }
        world.Wake(); Layers(); if (panel != null && panel.Visible) { if (full) panel.Shutdown(); else panel.Redraw(); }
    }
    // ---- the Loopyblocks window ----
    BlockPanel panel;
    void OpenPanel()
    {
        if (panel == null) panel = new BlockPanel(delegate(string id) { return cfg.Blocks && cfg.IsOn(id); }, delegate { return st == S.Tray || st == S.ToTray ? "HIDDEN WITH THE BALL. CLICK ITS TRAY ICON." : "CLICK A BLOCK TO TURN IT ON OR OFF"; }, PanelClick);
        panel.Open(Screen.FromPoint(Cursor.Position).WorkingArea);
    }
    void PanelClick(int n)
    {
        if (n == BlockPanel.Stack || n == BlockPanel.DropIn) { if (st != S.Tray) Tidy(n == BlockPanel.Stack); return; }
        if (n == BlockPanel.AllOn) cfg.BlocksOff = ""; else if (n == BlockPanel.AllOff || !cfg.Blocks) foreach (Kind k in Kind.All) cfg.Turn(k.Id, false);
        if (n < Kind.All.Length) { string id = Kind.All[n].Id; cfg.Turn(id, !cfg.IsOn(id)); }
        cfg.Blocks = true; cfg.Save(); SyncBlocks();
    }
    bool Restore(BlockWindow w, int edge)
    {
        foreach (string s in cfg.Places.Split(';'))
        {
            string[] f = s.Split(' '); double a, b, c; if (f.Length != 5 || f[0] != w.Kind.Id || f[1] != edge.ToString(Inv) || !double.TryParse(f[2], NumberStyles.Float, Inv, out a) || !double.TryParse(f[3], NumberStyles.Float, Inv, out b) || !double.TryParse(f[4], NumberStyles.Float, Inv, out c)) continue;
            Rectangle r = Screen.FromPoint(new Point((int)Lim(a, 1e6), (int)Lim(b, 1e6))).WorkingArea; w.B.X = a; w.B.Y = b; w.B.A = c; w.B.Area = r; return a > r.Left && a < r.Right - w.B.Pad && b > r.Top && w.B.Low < r.Bottom + 3;
        }
        return false;
    }
    void SaveBlocks()
    {
        if (blocks.Count == 0) return; List<string> l = new List<string>(); foreach (BlockWindow w in blocks) l.Add(string.Format(Inv, "{0} {1:0} {2:0.0} {3:0.0} {4:0.0000}", w.Kind.Id, 2 * w.B.Hw, w.B.X, w.B.Y, w.B.A));
        string s = string.Join(";", l.ToArray()); if (s != cfg.Places) { cfg.Places = s; cfg.Save(); }
    }
    void Tidy(bool stack)
    {
        List<Body> l = new List<Body>(); foreach (BlockWindow w in blocks) l.Add(w.B); Rectangle a = Screen.PrimaryScreen.WorkingArea; if (stack) Arrange.Pyramid(l, a, x); else Arrange.DropIn(l, a, rnd); world.Wake();
    }
    void BlockClick(BlockWindow w, MouseButtons b)
    {
        picked = w; if (b == MouseButtons.Middle) PutAway(); else if (b == MouseButtons.Right) { HideBubble(); blockMenu.Items[0].Text = "Put away " + w.Kind.Name.ToLowerInvariant(); Native.SetForegroundWindow(Handle); blockMenu.Show(Cursor.Position); }
    }
    void PutAway() { if (picked == null) return; cfg.Turn(picked.Kind.Id, false); cfg.Save(); picked = null; BeginInvoke(new Action(SyncBlocks)); }
    void ShowBlocks(bool on) { cfg.Blocks = on; cfg.Save(); SyncBlocks(); }
    // keeps blocks on a screen that exists after the taskbar or a monitor changed
    void Fence()
    {
        foreach (BlockWindow w in blocks) { Body b = w.B; if (b.Drag) continue; Rectangle a = Screen.FromPoint(new Point((int)b.X, (int)Math.Max(b.Y, b.Area.Top))).WorkingArea; if (a == b.Area) continue; b.Area = a; b.X = Math.Max(a.Left + b.Hw, Math.Min(a.Right - b.Pad - b.Hw, b.X)); b.Y = Math.Min(b.Y, a.Bottom - b.Hh); world.Wake(); }
    }
    static double Wide(Body b) { return Math.Abs(Math.Cos(b.A)) * b.Hw + Math.Abs(Math.Sin(b.A)) * b.Hh; }
    // how far the ball can roll by itself without bumping into something you built
    double Clear(double to)
    {
        foreach (BlockWindow w in blocks) { Body b = w.B; double gap = Wide(b) + R * 1.15; if (b.Low < y - R * 0.5) continue; if (b.X > x && to > b.X - gap) to = Math.Max(x, b.X - gap); if (b.X < x && to < b.X + gap) to = Math.Min(x, b.X + gap); }
        return to;
    }
    double FreeY(double at) { double v = Ground; foreach (BlockWindow w in blocks) if (Math.Abs(w.B.X - at) < Wide(w.B) + R) v = Math.Min(v, w.B.Y - w.B.R - R); return v; }

    // ---- menu ----
    ToolStripMenuItem Item(ToolStripItemCollection to, string t, EventHandler a) { ToolStripMenuItem i = new ToolStripMenuItem(t); if (a != null) i.Click += a; to.Add(i); return i; }
    void Check(string t, Func<bool> get, Action<bool> set) { ToolStripMenuItem i = Item(menu.Items, t, null); i.Click += delegate { set(!get()); cfg.Save(); }; menu.Opening += delegate { i.Checked = get(); }; }
    void BuildMenu()
    {
        ToolStripMenuItem show = Item(menu.Items, "Minimize to tray", delegate { Toggle(); }); show.Font = new Font(show.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem play = Item(menu.Items, "Play", null);
        Item(play.DropDownItems, "Open", delegate { Do("open"); }); Item(play.DropDownItems, "Wobble", delegate { Do("wobble"); }); Item(play.DropDownItems, "Hop", delegate { Do("hop"); }); Item(play.DropDownItems, "Roll", delegate { Do("roll"); });
        ToolStripMenuItem look = Item(menu.Items, "Look", null);
        foreach (Skin s in Skin.All) { Skin k = s; ToolStripMenuItem i = Item(look.DropDownItems, k.Name, delegate { SetSkin(k.Id); }); menu.Opening += delegate { i.Checked = cfg.Skin == k.Id; }; }
        ToolStripMenuItem size = Item(menu.Items, "Size", null);
        string[] n = { "Small", "Medium", "Large", "Huge" }; int[] v = { 64, 96, 136, 190 };
        for (int j = 0; j < n.Length; j++) { int z = v[j]; ToolStripMenuItem i = Item(size.DropDownItems, n[j], delegate { SetSize(z); }); menu.Opening += delegate { i.Checked = cfg.Size == z; }; }
        Item(menu.Items, "Loopyblocks...", delegate { OpenPanel(); });
        Item(blockMenu.Items, "Put away", delegate { PutAway(); }); blockMenu.Items.Add(new ToolStripSeparator()); Item(blockMenu.Items, "Stack them up", delegate { Tidy(true); }); Item(blockMenu.Items, "Drop them in", delegate { Tidy(false); }); blockMenu.Items.Add(new ToolStripSeparator()); Item(blockMenu.Items, "Loopyblocks...", delegate { OpenPanel(); }); Item(blockMenu.Items, "Hide all Loopyblocks", delegate { BeginInvoke(new Action(delegate { ShowBlocks(false); })); });
        menu.Items.Add(new ToolStripSeparator());
        Check("Roam around", delegate { return cfg.Roam; }, delegate(bool b) { cfg.Roam = b; });
        Check("Show PC stats on hover", delegate { return cfg.Stats; }, delegate(bool b) { cfg.Stats = b; });
        Check("Always on top", delegate { return cfg.Top; }, delegate(bool b) { cfg.Top = b; Styles(); });
        Check("Click through", delegate { return cfg.ClickThrough; }, delegate(bool b) { cfg.ClickThrough = b; Styles(); });
        Check("Hide during full-screen games", delegate { return cfg.HideFull; }, delegate(bool b) { cfg.HideFull = b; });
        Check("Start with Windows", Program.GetAuto, Program.SetAuto);
        menu.Items.Add(new ToolStripSeparator()); Item(menu.Items, "Exit", delegate { Quit(); });
        menu.Opening += delegate { show.Text = st == S.Tray ? "Show Loopyball" : "Minimize to tray"; play.Enabled = st != S.Tray; };
    }
    void SetSkin(string id) { cfg.Skin = id; skin = Skin.Find(id); cfg.Save(); MakeIcons(); tray.Icon = icons[0]; Puff(14, 0); dirty = true; }
    void SetSize(int z) { cfg.Size = z; R = z / 2.0; cfg.Save(); me.Round(R); Build(); Clamp(); if (st != S.Tray) Go(S.Air); foreach (BlockWindow b in blocks) b.SetEdge(Arrange.Edge(z)); Tidy(false); }
    void Quit() { cfg.X = (x - area.Left - R) / Math.Max(1, area.Width - 2 * R); cfg.X = Math.Max(0, Math.Min(1, cfg.X)); SaveBlocks(); cfg.Save(); timer.Stop(); tray.Visible = false; SystemEvents.DisplaySettingsChanged -= DisplayChanged; Application.Exit(); }
    internal void HideTray() { timer.Stop(); tray.Visible = false; }
    public void Toggle()
    {
        if (st == S.Tray) { cfg.Hidden = false; Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x57); trayFromX = x; trayFromY = FreeY(x); open = 0; q = Quat.Axis(1, 0, 0, 0.12); Go(S.FromTray); }
        else { cfg.Hidden = true; trayFromX = x; trayFromY = y; HideBubble(); held = false; Go(S.ToTray); SyncBlocks(); }
        cfg.Save(); if (panel != null && panel.Visible) panel.Redraw();
    }
    public void Do(string a) { Do(a, false); }
    void Do(string a, bool auto)
    {
        if (st == S.Tray || st == S.ToTray || st == S.FromTray || st == S.Drag) return; asleep = false; open = 0;
        if (a == "open") Go(S.Open); else if (a == "wobble") Go(S.Wobble); else if (a == "hop") Hop(620);
        else if (a == "roll") { target = area.Left + R + rnd.NextDouble() * (area.Width - 2 * R); if (Math.Abs(target - x) < 4 * R) target = x > area.Left + area.Width / 2 ? x - 6 * R : x + 6 * R; target = Math.Max(area.Left + R, Math.Min(area.Right - R, target)); if (st == S.Idle && auto) { target = Clear(target); if (Math.Abs(target - x) < R) return; } Go(S.Roll); }
    }
    void Hop(double v) { vy = -v; vx = Math.Abs(Clear(x + 3 * R) - x) < 2.9 * R || Math.Abs(Clear(x - 3 * R) - x) < 2.9 * R ? 0 : (rnd.NextDouble() - 0.5) * 160; Go(S.Air); }
    void Puff(int n, int kind)
    {
        for (int i = 0; i < n; i++) { double a = rnd.NextDouble() * Math.PI * 2, v = R * (1.2 + rnd.NextDouble() * 2.2); dots.Add(new Dot { X = 0, Y = -R * 0.2, Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v - R, Max = 0.5 + rnd.NextDouble() * 0.5, Size = Math.Max(2, R * 0.07 * (0.7 + rnd.NextDouble())), Kind = kind }); }
    }

    // ---- mouse ----
    bool OnBall(Point p) { double a = p.X - x, b = p.Y - y; return a * a + b * b <= R * R * 1.1; }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Point p = Cursor.Position; if (!OnBall(p) && open <= 0) return;
        if (e.Button == MouseButtons.Left && st != S.ToTray && st != S.FromTray) { held = true; moved = false; downAt = p; grab = new Point((int)(p.X - x), (int)(p.Y - y)); Capture = true; asleep = false; }
        else if (e.Button == MouseButtons.Middle) Toggle();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!held) return; Point p = Cursor.Position;
        if (!moved && Math.Abs(p.X - downAt.X) + Math.Abs(p.Y - downAt.Y) > 5) { moved = true; open = 0; HideBubble(); for (int i = 0; i < trail.Length; i++) trail[i] = 0; dragX = x; dragY = y; me.Tx = x; me.Ty = y; Go(S.Drag); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { HideBubble(); Native.SetForegroundWindow(Handle); menu.Show(Cursor.Position); return; }
        if (e.Button != MouseButtons.Left || !held) return; held = false; Capture = false;
        if (moved) { area = Screen.FromPoint(new Point((int)x, (int)y)).WorkingArea; double a = 0, b = 0; for (int i = 0; i < 12; i += 2) { a += trail[i]; b += trail[i + 1]; } vx = Lim(a / 6, 2600); vy = Lim(b / 6, 2600); Clamp(); Go(S.Air); }
        else if (st != S.Open) Hop(520);
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { held = false; y = Math.Min(y, Ground); Do("open"); } }
    static double Lim(double v, double m) { return Math.Max(-m, Math.Min(m, v)); }
    void HideBubble() { if (bubbleOn) { bubble.Hide(); bubbleOn = false; } hoverT = 0; }

    void Command(int c)
    {
        {
            if (c == 1) Quit(); else if (c == 2) { if (st == S.Tray) Toggle(); } else if (c == 3) { if (st != S.Tray && st != S.ToTray) Toggle(); }
            else if (c == 4) Do("open"); else if (c == 5) Do("wobble"); else if (c == 6) Do("hop"); else if (c == 7) Do("roll"); else if (c == 8) Status(); else if (c == 9) Tidy(true); else if (c == 10) Tidy(false); else if (c == 11) ShowBlocks(!cfg.Blocks); else if (c == 12) OpenPanel();
            else if (c >= 20 && c < 20 + Skin.All.Length) SetSkin(Skin.All[c - 20].Id);
        }
    }
    void Status()
    {
        string l = string.Format(Inv, " resting={0} blocks={1}", world.Asleep, blocks.Count); foreach (BlockWindow w in blocks) l += string.Format(Inv, "\r\n{0} x={1:0} y={2:0} angle={3:0.00} visible={4}", w.Kind.Id, w.B.X, w.B.Y, w.B.A, w.Visible);
        try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "loopyball-status.txt"), string.Format(CultureInfo.InvariantCulture, "state={0} x={1:0} y={2:0} ground={3:0} scale={4:0.00} asleep={5} hidden_fullscreen={6} frames={7} avg_frame_ms={8:0.00} cpu={9:0} hover={10:0.00} bubble={11}/{12} menu={13} held={14} onball={15} pointer={16} ontop={17} lifted={18}", st, x, y, Ground, scale, asleep, full, frames, frames > 0 ? busy / frames : 0, cpu, hoverT, bubbleOn, bubble.Visible, menu.Visible, held, OnBall(Cursor.Position), Cursor.Position, cfg.Top, lifted) + l); } catch (IOException) { }
    }

    // ---- life ----
    void Slow()
    {
        long i, k, u; Native.GetSystemTimes(out i, out k, out u); double tot = (k - pk) + (u - pu); if (tot > 0) cpu = 100 * (tot - (i - pi)) / tot; pi = i; pk = k; pu = u;
        hot = cpu > 88 ? hot + 1 : 0;
        int n; bool f = cfg.HideFull && Native.SHQueryUserNotificationState(out n) == 0 && (n == 2 || n == 3 || n == 4);
        if (f != full) { full = f; if (st != S.Tray) { if (full) { HideBubble(); Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x97); } else { Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x57); dirty = true; } SyncBlocks(); } }
        Native.LastInput l = new Native.LastInput(); l.Size = 8; Native.GetLastInputInfo(ref l); double idle = unchecked((uint)Environment.TickCount - l.Time) / 1000.0;
        bool z = idle > 300 && st == S.Idle; if (z != asleep) { asleep = z; dirty = true; }
        Rectangle a = Screen.FromPoint(new Point((int)x, (int)Math.Max(area.Top, y))).WorkingArea; if (a != area && st != S.Drag) { area = a; if (st == S.Idle) Go(S.Air); }
        Fence(); if (cfg.Top && !full && st != S.Tray) for (int j = order.Count - 1; j >= 0; j--) Native.SetWindowPos(order[j].Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        if (bubbleOn) Stats();
    }
    void Stats()
    {
        Native.Mem m = new Native.Mem(); Native.GlobalMemoryStatusEx(m); TimeSpan up = TimeSpan.FromMilliseconds(Environment.TickCount & int.MaxValue);
        bubble.Say(new string[] { DateTime.Now.ToString("HH:mm  ddd d MMM", CultureInfo.InvariantCulture).ToUpperInvariant(), "CPU " + cpu.ToString("0") + "%", "RAM " + ((m.Total - m.Avail) / 1073741824.0).ToString("0") + "/" + (m.Total / 1073741824.0).ToString("0") + " GB", "UP  " + (int)up.TotalHours + "H " + up.Minutes + "M" }, (int)x, (int)(y - R - 8), area); bubbleOn = true;
    }

    void Tick()
    {
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last); last = now; stT += dt;
        if (now > nextSlow) { nextSlow = now + 1; Slow(); }
        if (st == S.Tray) { TrayAnim(now); timer.Interval = iconStart >= 0 ? 60 : 250; return; }
        if (full) { timer.Interval = 500; return; }
        if (now > nextLayer) { nextLayer = now + 0.25; KeepOnDesktop(); }
        double want = hot >= 3 ? 1 : 0; if (Math.Abs(heat - want) > 0.01) { heat += (want - heat) * Math.Min(1, dt * 2); dirty = true; } else heat = want;
        glow = 0; scale = 1; bool still = false;
        switch (st)
        {
            case S.Idle: still = Idle(dt, now); break;
            case S.Roll:
                double dir = Math.Sign(target - x), left = Math.Abs(target - x), top = Math.Min(R * 5.5, Math.Sqrt(2 * R * 7 * left) + 6);
                vx = Lim(vx + dir * R * 9 * dt, top); if (left < 1.5 || stT > 12 || (me.Side != 0 && me.Side == dir && stT > 0.1)) { vx = 0; nextAct = now + 4 + rnd.NextDouble() * 10; Go(S.Idle); break; }
                break;
            case S.Air: if (me.Sup && Math.Abs(vx) + Math.Abs(vy) < 14 && (me.Under == null || stT > 8)) { vx = 0; nextAct = now + 4 + rnd.NextDouble() * 9; Go(S.Idle); } break;
            case S.Drag:
                Point p = Cursor.Position; double nx = p.X - grab.X, ny = p.Y - grab.Y; Array.Copy(trail, 2, trail, 0, 10); trail[10] = dt > 0 ? (nx - dragX) / dt : 0; trail[11] = dt > 0 ? (ny - dragY) / dt : 0; area = Screen.FromPoint(p).WorkingArea;
                q = (Quat.Axis(0, 0, 1, Lim(-(nx - dragX) * 0.012, 0.2)) * q).Norm(); q = Quat.Toward(q, Face(p), Math.Min(1, dt * 6)); dragX = me.Tx = nx; dragY = me.Ty = ny; break;
            case S.Wobble:
                double per = 0.85, ph = stT % per, amp = ph < 0.5 && stT < per * 3 ? Math.Sin(ph / 0.5 * Math.PI * 2) * 0.42 * (1 - ph) : 0; int beat = (int)(stT / per);
                q = Quat.Axis(0, 0, 1, amp) * Quat.Axis(1, 0, 0, 0.12); x += 0; glow = stT < per * 3 ? (ph < 0.5 ? 0.9 : 0.25) : 0;
                if (beat == 3 && stT - dt < per * 3) Puff(12, 0);
                if (stT > per * 3 + 0.9) { nextAct = now + 6 + rnd.NextDouble() * 12; Go(S.Idle); } break;
            case S.Open:
                q = Quat.Toward(q, Quat.Axis(1, 0, 0, 0.20), Math.Min(1, dt * 9)); double t = stT - 0.25; const double max = 1.22;
                open = t < 0 ? 0 : t < 0.35 ? max * Ease(t / 0.35) : t < 1.7 ? max + Math.Sin(t * 9) * 0.02 : t < 2.0 ? max * (1 - Ease((t - 1.7) / 0.3)) : 0; glow = t < 0 ? 1 : 0;
                if (t >= 0.08 && t - dt < 0.08) Puff(26, 1); if (t > 0.3 && t < 1.6 && rnd.NextDouble() < dt * 16) dots.Add(new Dot { X = (rnd.NextDouble() - 0.5) * R, Y = 0, Vx = (rnd.NextDouble() - 0.5) * R * 0.6, Vy = -R * (1 + rnd.NextDouble()), Max = 0.9, Size = Math.Max(2, R * 0.06), Kind = 1 });
                if (t > 2.1) { open = 0; nextAct = now + 8 + rnd.NextDouble() * 12; Go(S.Idle); } break;
            case S.ToTray:
            case S.FromTray:
                double u = Ease(Math.Min(1, stT / 0.5)); if (st == S.FromTray) u = 1 - u; Rectangle b = Screen.PrimaryScreen.Bounds; double tx = b.Right - 180, ty = b.Bottom - 24;
                x = trayFromX + (tx - trayFromX) * u; y = trayFromY + (ty - trayFromY) * u - Math.Sin(u * Math.PI) * R * 1.5; scale = Math.Max(0.12, 1 - u * 0.88); q = Quat.Axis(0, 0, 1, -u * 9) * Quat.Axis(1, 0, 0, 0.12);
                if (stT >= 0.5) { x = trayFromX; y = trayFromY; if (st == S.ToTray) { dots.Clear(); Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x97); st = S.Tray; iconNext = now; return; } scale = 1; vy = 0; vx = 0; Go(S.Air); SyncBlocks(); } break;
        }
        foreach (BlockWindow w in blocks) w.Follow(dt);
        if (!world.Asleep)
        {
            double wasX = x, wasY = y; world.Step(dt); if (st == S.Air || st == S.Roll) Turn(x - wasX); if (Math.Abs(x - wasX) + Math.Abs(y - wasY) > 0.01) dirty = true;
            if ((st == S.Idle || st == S.Wobble || st == S.Open) && Math.Abs(vx) + Math.Abs(vy) > 60) { open = 0; HideBubble(); Go(S.Air); } // something hit it, or the thing under it is gone
            CheckOrder(); foreach (BlockWindow w in blocks) w.Paint3D();
        }
        for (int i = dots.Count - 1; i >= 0; i--) { Dot d = dots[i]; d.Life += dt; d.X += d.Vx * dt; d.Y += d.Vy * dt; if (d.Kind == 0) d.Vy += R * 5 * dt; if (d.Life > d.Max) dots.RemoveAt(i); dirty = true; }
        Hover(dt); if (!still) dirty = true;
        if (dirty) { long t0 = Stopwatch.GetTimestamp(); Draw(now); busy += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; frames++; dirty = false; timer.Interval = asleep ? 60 : 15; }
        else timer.Interval = asleep ? 120 : 40; if (!world.Asleep) timer.Interval = 15;
    }
    static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
    void Turn(double px) { q = (Quat.Axis(0, 0, 1, -px / R) * q).Norm(); }
    // the button looks toward the pointer
    Quat Face(Point p) { double a = Lim((p.X - x) / 420.0, 1) * 0.62, b = Lim((p.Y - y) / 420.0, 1) * 0.42; return Quat.Axis(0, 1, 0, a) * Quat.Axis(1, 0, 0, 0.10 + b); }

    bool Idle(double dt, double now)
    {
        if (asleep) { q = Quat.Toward(q, Quat.Axis(0, 0, 1, 0.22) * Quat.Axis(1, 0, 0, 0.42), Math.Min(1, dt * 2)); if (rnd.NextDouble() < dt * 0.7) dots.Add(new Dot { X = R * 0.4, Y = -R * 0.8, Vx = R * 0.25, Vy = -R * 0.45, Max = 2.4, Size = Math.Max(2, R * 0.05), Kind = 2 }); return dots.Count == 0; }
        Quat w = Face(Cursor.Position); bool near = Math.Abs(q.Dot(w)) > 0.99999; if (!near) q = Quat.Toward(q, w, Math.Min(1, dt * 5));
        if (hot >= 3) { q = Quat.Axis(0, 0, 1, Math.Sin(now * 40) * 0.02) * q; near = false; }
        if (now > nextAct && !held)
        {
            nextAct = now + 9 + rnd.NextDouble() * 16; int r = rnd.Next(100);
            if (r < 45) { if (cfg.Roam) Do("roll", true); } else if (r < 68) Do("hop"); else if (r < 92) Do("wobble"); else Do("open");
        }
        return near;
    }
    void Hover(double dt)
    {
        bool on = cfg.Stats && !cfg.ClickThrough && !held && !menu.Visible && (st == S.Idle) && OnBall(Cursor.Position) && Native.WindowFromPoint(Cursor.Position) == Handle;
        if (!on) { if (bubbleOn) HideBubble(); hoverT = 0; return; }
        hoverT += dt; if (hoverT > 0.45 && !bubbleOn) Stats();
    }

    void Draw(double now)
    {
        double r = R * scale, cx = ren.W / 2.0, cy = ren.H - R * 1.28; ren.Clear();
        double lift = Ground - y; if (scale == 1 && lift < R * 1.1) ren.Shadow(cx, cy + R + lift - R * 0.02, R * (0.92 - lift / R * 0.25), R * 0.17, 0.42 * (1 - lift / (R * 1.1)));
        if (open > 0.05) { double g = Math.Min(1, open); ren.Glow(cx, cy - R * 0.35, R * 1.9 * g, 0.72, 0.90, 1.0, 0.85 * g); }
        ren.Ball(cx, cy, r, q, skin, open, glow, heat);
        if (open > 0.05) ren.Glow(cx, cy - R * 0.18, R * 0.85 * Math.Min(1, open), 1, 1, 1, 0.75);
        foreach (Dot d in dots)
        {
            double a = 1 - d.Life / d.Max, X = cx + d.X, Y = cy + d.Y;
            if (d.Kind == 2) { string z = "11111000100010001000111110"; int s = Math.Max(1, (int)Math.Round(d.Size * (0.7 + 0.5 * d.Life / d.Max))); X = Math.Round(X); Y = Math.Round(Y); a = Math.Min(1, a * 1.6) * 0.9; for (int i = 0; i < 25; i++) if (z[i] == '1') ren.Block(X + (i % 5) * s, Y + (i / 5) * s, s, 0.92, 0.92, 0.96, a); }
            else if (d.Kind == 1) ren.Block(X, Y, d.Size, 0.80, 0.94, 1, a); else ren.Block(X, Y, d.Size, 1, 0.78, 0.25, a);
        }
        Present(ren.Px, ren.W, ren.H, (int)Math.Round(x - cx), (int)Math.Round(y - cy));
    }

    // ---- tray icon ----
    void MakeIcons()
    {
        Icon[] n = new Icon[17]; int z = Math.Max(16, SystemInformation.SmallIconSize.Width);
        for (int i = 0; i < n.Length; i++) { double a = i == 0 ? 0 : Math.Sin(i / 8.0 * Math.PI) * 0.5 * (1 - i / 17.0); n[i] = MakeIcon(z, skin, a, i > 0 && i % 8 < 4 ? 1 : 0); }
        Icon[] o = icons; icons = n; iconAt = -1; if (o != null) { tray.Icon = n[0]; foreach (Icon i in o) { IntPtr h = i.Handle; i.Dispose(); Native.DestroyIcon(h); } }
    }
    public static Icon MakeIcon(int z, Skin k, double a, double g)
    {
        Renderer r = new Renderer(z * 4, z * 4); r.Ball(z * 2, z * 2, z * 1.9, Quat.Axis(0, 0, 1, a) * Quat.Axis(1, 0, 0, 0.1), k, 0, g, 0);
        using (Bitmap big = r.ToBitmap()) using (Bitmap b = new Bitmap(z, z, PixelFormat.Format32bppArgb)) { using (Graphics gr = Graphics.FromImage(b)) { gr.InterpolationMode = InterpolationMode.HighQualityBicubic; gr.PixelOffsetMode = PixelOffsetMode.HighQuality; gr.DrawImage(big, 0, 0, z, z); } return Icon.FromHandle(b.GetHicon()); }
    }
    void TrayAnim(double now)
    {
        if (iconStart < 0) { if (now < iconNext) return; iconStart = now; }
        int f = (int)((now - iconStart) / 0.06); if (f >= icons.Length) { f = 0; iconStart = -1; iconNext = now + 6; }
        if (f != iconAt) { tray.Icon = icons[f]; iconAt = f; }
    }
}

static class Program
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool GetAuto() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Loopyball") != null; }
    public static void SetAuto(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (on) k.SetValue("Loopyball", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("Loopyball", false); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        string a = args.Length > 0 ? args[0].ToLowerInvariant().TrimStart('-', '/') : "";
        if (a == "demo") { Demo.Run(args.Length > 1 ? args[1] : "demo"); return 0; }
        if (a == "render") { Render(args.Length > 1 ? args[1] : "."); return 0; }
        if (a == "autostart") { SetAuto(args.Length < 2 || args[1] != "off"); return 0; }
        uint msg = Native.RegisterWindowMessage("Loopyball.Command.1"); string[] cmds = { "stop", "show", "hide", "open", "wobble", "hop", "roll", "status", "stack", "drop", "blocks", "panel" };
        int c = Array.IndexOf(cmds, a) + 1; if (a == "look" && args.Length > 1) for (int i = 0; i < Skin.All.Length; i++) if (Skin.All[i].Id == args[1]) c = 20 + i;
        bool first; using (Mutex m = new Mutex(true, "Local\\Loopyball.One", out first))
        {
            if (!first) { Native.PostMessage(Native.FindWindow(null, Inbox.Name), msg, new IntPtr(c == 0 ? 2 : c), IntPtr.Zero); return 0; }
            if (c == 1 || c == 8) return 0;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "loopyball-errors.txt"), DateTime.Now.ToString("s") + " " + e.Exception + "\r\n"); } catch (IOException) { } };
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Pet p = new Pet(Settings.Load(), msg); IntPtr h = p.Handle; if (!Settings.Load().Hidden) p.Show();
            Application.Run(); p.Dispose(); GC.KeepAlive(h);
        }
        return 0;
    }

    // pictures of every look and pose, for checking without a desktop
    static void Render(string dir)
    {
        Directory.CreateDirectory(dir); double R = 90; int w = 420, h = 420, n = Skin.All.Length;
        using (Bitmap sheet = new Bitmap(w * n, h * 2)) using (Graphics g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(70, 84, 104));
            for (int i = 0; i < n; i++) for (int j = 0; j < 2; j++)
                {
                    Renderer r = new Renderer(w, h); r.Shadow(w / 2, h - 60 + R * 0.35, R * 0.92, R * 0.17, 0.42); double op = j == 0 ? 0 : 1.22;
                    if (op > 0) r.Glow(w / 2, h - 118 - R * 0.35, R * 1.9, 0.72, 0.9, 1, 0.85);
                    r.Ball(w / 2, h - 118, R, (j == 0 ? Quat.Axis(0, 1, 0, -0.35 + i * 0.17) : Quat.Axis(0, 1, 0, 0)) * Quat.Axis(1, 0, 0, 0.2), Skin.All[i], op, 0, 0);
                    if (op > 0) r.Glow(w / 2, h - 118 - R * 0.18, R * 0.85, 1, 1, 1, 0.75);
                    using (Bitmap b = r.ToBitmap()) g.DrawImage(b, i * w, j * h, w, h);
                }
            sheet.Save(Path.Combine(dir, "looks.png"), ImageFormat.Png);
        }
        Renderer t = new Renderer(214, 210); t.Ball(107, 140, 48, Quat.Axis(1, 0, 0, 0.12), Skin.All[0], 0, 0, 0); Stopwatch s = Stopwatch.StartNew(); for (int i = 0; i < 200; i++) { t.Clear(); t.Ball(107, 140, 48, Quat.Axis(0, 0, 1, i * 0.1), Skin.All[0], 0, 0, 0); }
        double closed = s.Elapsed.TotalMilliseconds / 200; s.Restart(); for (int i = 0; i < 40; i++) { t.Clear(); t.Ball(107, 140, 48, Quat.Axis(1, 0, 0, 0.2), Skin.All[0], 1.5, 0, 0); }
        File.WriteAllText(Path.Combine(dir, "timing.txt"), string.Format(CultureInfo.InvariantCulture, "medium ball: closed {0:0.00} ms, open {1:0.00} ms per frame", closed, s.Elapsed.TotalMilliseconds / 40));
    }
}
