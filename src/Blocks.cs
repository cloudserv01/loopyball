// Loopyblocks: pixel blocks that share the desktop with the ball. You can stack them, throw them and knock them over.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

// One thing that can move: the ball or a block. Pixels, with y pointing down.
class Body
{
    public double X, Y, Vx, Vy, A, W, Hw, Hh, R, Im, Ii, E, Mu, Damp, Tx, Ty, Pad, C = 1, S; public bool Ball, Drag, On = true, Sup; public int Side, Id; public Body Under; public Rectangle Area;
    public void Box(double hw, double hh, double mu) { Hw = hw; Hh = hh; R = Math.Sqrt(hw * hw + hh * hh); double m = 4 * hw * hh / 5000; Im = 1 / m; Ii = 3 / (m * (hw * hw + hh * hh)); E = 0.12; Mu = mu; }
    public void Round(double r) { Ball = true; R = Hw = Hh = r; Im = 5000 / (Math.PI * r * r * 0.7); Ii = 0; E = 0.52; Mu = 0; }
    public void Trig() { C = Math.Cos(A); S = Math.Sin(A); }
    public double Low { get { return Ball ? Y + R : Y + Math.Abs(Math.Sin(A)) * Hw + Math.Abs(Math.Cos(A)) * Hh; } }
}

// A small rigid body solver: many short steps, with impulses remembered between steps so that stacks stand still.
class World
{
    class Contact { public Body A, B; public double Px, Py, Nx, Ny, Sep, E, Mu, Pn, Pt, Mn, Mt, Bounce, Rax, Ray, Rbx, Rby; public long Key; }
    const double H = 1 / 240.0, G = 2600, Margin = 1; readonly List<Contact> now = new List<Contact>(); Dictionary<long, Contact> old = new Dictionary<long, Contact>(); double acc, slow; int ids;
    public readonly List<Body> All = new List<Body>(); public bool Asleep; public Action Rested;
    public void Add(Body b) { b.Id = ++ids; All.Add(b); Wake(); }
    public void Remove(Body b) { All.Remove(b); Wake(); }
    public void Wake() { Asleep = false; slow = 0; }

    public void Step(double dt)
    {
        if (Asleep) { acc = 0; return; }
        acc = Math.Min(acc + dt, H * 14); while (acc >= H) { acc -= H; Sub(); }
        bool still = true; foreach (Body b in All) if (b.On && (b.Drag || Math.Abs(b.Vx) + Math.Abs(b.Vy) > 12 || Math.Abs(b.W) * b.R > 12)) still = false;
        slow = still ? slow + dt : 0; if (slow < 0.5) return;
        Asleep = true; foreach (Body b in All) { b.Vx = b.Vy = b.W = 0; if (b.Ball) continue; double q = Math.Round(b.A / (Math.PI / 2)) * Math.PI / 2; if (Math.Abs(b.A - q) < 0.02) b.A = q; }
        if (Rested != null) Rested();
    }

    void Sub()
    {
        foreach (Body b in All)
        {
            b.Trig(); if (!b.On) continue;
            if (b.Drag)
            {
                double k = 0.3 / H, v = 4000; b.Vx = (b.Tx - b.X) * k; b.Vy = (b.Ty - b.Y) * k; double l = Math.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy); if (l > v) { b.Vx *= v / l; b.Vy *= v / l; }
                double q = Math.Round(b.A / (Math.PI / 2)) * Math.PI / 2; b.W = Math.Max(-9, Math.Min(9, (q - b.A) * 16)); // held blocks turn flat, which makes stacking easy
            }
            else { b.Vy += G * H; if (b.Sup) b.Vx *= Math.Max(0, 1 - b.Damp * H); }
        }
        now.Clear();
        for (int i = 0; i < All.Count; i++)
        {
            Body a = All[i]; if (!a.On) continue; Walls(a);
            for (int j = i + 1; j < All.Count; j++)
            {
                Body b = All[j]; if (!b.On) continue; double dx = b.X - a.X, dy = b.Y - a.Y, r = a.R + b.R + Margin; if (dx * dx + dy * dy > r * r) continue;
                if (a.Ball) RoundBox(a, b); else if (b.Ball) RoundBox(b, a); else BoxBox(a, b);
            }
        }
        Dictionary<long, Contact> next = new Dictionary<long, Contact>();
        foreach (Contact c in now) { Contact o; if (old.TryGetValue(c.Key, out o)) { c.Pn = o.Pn; c.Pt = o.Pt; } Ready(c); next[c.Key] = c; }
        old = next;
        foreach (Contact c in now) Push(c, c.Nx * c.Pn - c.Ny * c.Pt, c.Ny * c.Pn + c.Nx * c.Pt);
        for (int n = 0; n < 14; n++) foreach (Contact c in now) Solve(c, true);
        foreach (Body b in All) if (b.On) { b.X += b.Vx * H; b.Y += b.Vy * H; b.A += b.W * H; }
        for (int n = 0; n < 5; n++) foreach (Contact c in now) Solve(c, false);
        foreach (Body b in All) { b.Sup = false; b.Side = 0; b.Under = null; }
        foreach (Contact c in now)
        {
            if (c.Pn <= 0) continue;
            if (c.Ny < -0.5) { c.B.Sup = true; if (c.B.Ball) c.B.Under = c.A; }
            if (c.B.Ball && c.A != null && Math.Abs(c.Nx) > 0.5) c.B.Side = c.Nx > 0 ? -1 : 1;
            if (c.A == null || !c.B.Ball || Math.Abs(c.Ny) < 0.9) continue;
            // a ball and a block never balance on each other
            if (c.Ny < 0) { if (Math.Abs(c.B.Vx) < 160) c.B.Vx += 320 * H * OffDir(c.B, c.A); }
            else if (!c.A.Drag && Math.Abs(c.A.Vx) < 160) c.A.Vx += 420 * H * (c.A.X >= c.B.X ? 1 : -1);
        }
    }
    static int OffDir(Body ball, Body on)
    {
        int d = Math.Abs(ball.Vx) > 5 ? Math.Sign(ball.Vx) : ball.X >= on.X ? 1 : -1; double room = d > 0 ? ball.Area.Right - on.X - on.R : on.X - on.R - ball.Area.Left;
        return room < 2 * ball.R ? -d : d;
    }

    void Hit(Body a, Body b, double px, double py, double nx, double ny, double sep, int f)
    {
        Contact c = new Contact(); c.A = a; c.B = b; c.Px = px; c.Py = py; c.Nx = nx; c.Ny = ny; c.Sep = sep; c.Key = ((long)(a == null ? 0 : a.Id) << 40) | ((long)b.Id << 16) | (long)(uint)f;
        c.E = a == null ? b.E : Math.Max(a.E, b.E) * (b.Ball || a.Ball ? 0.7 : 1); c.Mu = a == null ? b.Mu : Math.Sqrt(a.Mu * b.Mu); now.Add(c);
    }
    void Walls(Body b)
    {
        int n = b.Ball ? 1 : 4;
        for (int i = 0; i < n; i++)
        {
            double x = b.X, y = b.Y, r = b.Ball ? b.R : 0; if (!b.Ball) { double u = (i & 1) == 0 ? -b.Hw : b.Hw, v = i < 2 ? -b.Hh : b.Hh; x += b.C * u - b.S * v; y += b.S * u + b.C * v; }
            double s = b.Area.Bottom - y - r; if (s < Margin) Hit(null, b, x, y + r, 0, -1, s, i);
            if (b.Drag) continue;
            s = x - r - b.Area.Left; if (s < Margin) Hit(null, b, x - r, y, 1, 0, s, 4 + i);
            s = b.Area.Right - b.Pad - x - r; if (s < Margin) Hit(null, b, x + r, y, -1, 0, s, 8 + i);
            s = y - r - b.Area.Top; if (s < Margin && b.Vy < 0 && b.Y > b.Area.Top) Hit(null, b, x, y - r, 0, 1, s, 12 + i);
        }
    }
    void RoundBox(Body o, Body b)
    {
        double dx = o.X - b.X, dy = o.Y - b.Y, lx = b.C * dx + b.S * dy, ly = -b.S * dx + b.C * dy, qx = Math.Max(-b.Hw, Math.Min(b.Hw, lx)), qy = Math.Max(-b.Hh, Math.Min(b.Hh, ly)), ex = lx - qx, ey = ly - qy, d = Math.Sqrt(ex * ex + ey * ey), sep;
        if (d > 1e-6) { ex /= d; ey /= d; sep = d - o.R; }
        else if (b.Hw - Math.Abs(lx) < b.Hh - Math.Abs(ly)) { ex = lx < 0 ? -1 : 1; ey = 0; sep = Math.Abs(lx) - b.Hw - o.R; qx = ex * b.Hw; }
        else { ex = 0; ey = ly < 0 ? -1 : 1; sep = Math.Abs(ly) - b.Hh - o.R; qy = ey * b.Hh; }
        if (sep < Margin) Hit(b, o, b.X + b.C * qx - b.S * qy, b.Y + b.S * qx + b.C * qy, b.C * ex - b.S * ey, b.S * ex + b.C * ey, sep, 0);
    }
    // how far apart two boxes are along the sides of the first one
    static double Gap(Body a, Body b, out int axis, out int sign)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, lx = a.C * dx + a.S * dy, ly = -a.S * dx + a.C * dy, c = Math.Abs(a.C * b.C + a.S * b.S), s = Math.Abs(a.C * b.S - a.S * b.C);
        double gx = Math.Abs(lx) - a.Hw - c * b.Hw - s * b.Hh, gy = Math.Abs(ly) - a.Hh - s * b.Hw - c * b.Hh;
        if (gx > gy) { axis = 0; sign = lx < 0 ? -1 : 1; return gx; } axis = 1; sign = ly < 0 ? -1 : 1; return gy;
    }
    void BoxBox(Body a, Body b)
    {
        int xa, sa, xb, sb; double ga = Gap(a, b, out xa, out sa); if (ga > Margin) return; double gb = Gap(b, a, out xb, out sb); if (gb > Margin) return;
        bool flip = gb > ga + 0.2; Body r = flip ? b : a, o = flip ? a : b; int ax = flip ? xb : xa, sg = flip ? sb : sa;
        double nx = ax == 0 ? r.C * sg : -r.S * sg, ny = ax == 0 ? r.S * sg : r.C * sg, tx = -ny, ty = nx, h = ax == 0 ? r.Hw : r.Hh, w = ax == 0 ? r.Hh : r.Hw;
        // the side of the other box that faces this one
        double u = nx * o.C + ny * o.S, v = -nx * o.S + ny * o.C, x1, y1, x2, y2; int side;
        if (Math.Abs(u) > Math.Abs(v)) { double e = u > 0 ? -o.Hw : o.Hw; x1 = e; y1 = -o.Hh; x2 = e; y2 = o.Hh; side = u > 0 ? 0 : 1; } else { double e = v > 0 ? -o.Hh : o.Hh; x1 = -o.Hw; y1 = e; x2 = o.Hw; y2 = e; side = v > 0 ? 2 : 3; }
        double ax1 = o.X + o.C * x1 - o.S * y1 - r.X, ay1 = o.Y + o.S * x1 + o.C * y1 - r.Y, ax2 = o.X + o.C * x2 - o.S * y2 - r.X, ay2 = o.Y + o.S * x2 + o.C * y2 - r.Y;
        double t1 = ax1 * tx + ay1 * ty, t2 = ax2 * tx + ay2 * ty, d1 = ax1 * nx + ay1 * ny - h, d2 = ax2 * nx + ay2 * ny - h; if (Math.Abs(t2 - t1) < 1e-9) return;
        if (Math.Max(t1, t2) < -w || Math.Min(t1, t2) > w) return;
        for (int i = 0; i < 2; i++)
        {
            double t = i == 0 ? t1 : t2, k = Math.Max(-w, Math.Min(w, t)), d = d1 + (d2 - d1) * (k - t1) / (t2 - t1); if (d > Margin) continue;
            double px = r.X + tx * k + nx * (h + d), py = r.Y + ty * k + ny * (h + d); int f = (flip ? 128 : 0) | (ax << 5) | (sg > 0 ? 16 : 0) | (side << 1) | i;
            if (flip) Hit(a, b, px, py, -nx, -ny, d, f); else Hit(a, b, px, py, nx, ny, d, f);
        }
    }

    static void Ready(Contact c)
    {
        Body a = c.A, b = c.B; c.Rbx = c.Px - b.X; c.Rby = c.Py - b.Y; double kn = b.Im, kt = b.Im, r = c.Rbx * c.Ny - c.Rby * c.Nx, s = c.Rbx * c.Nx + c.Rby * c.Ny; kn += r * r * b.Ii; kt += s * s * b.Ii;
        if (a != null) { c.Rax = c.Px - a.X; c.Ray = c.Py - a.Y; r = c.Rax * c.Ny - c.Ray * c.Nx; s = c.Rax * c.Nx + c.Ray * c.Ny; kn += a.Im + r * r * a.Ii; kt += a.Im + s * s * a.Ii; }
        c.Mn = 1 / kn; c.Mt = 1 / kt; double vx, vy; Speed(c, out vx, out vy); double vn = vx * c.Nx + vy * c.Ny; c.Bounce = vn < (b.Ball ? -90 : -200) ? -c.E * vn : 0;
    }
    static void Speed(Contact c, out double vx, out double vy) { Body a = c.A, b = c.B; vx = b.Vx - b.W * c.Rby; vy = b.Vy + b.W * c.Rbx; if (a != null) { vx -= a.Vx - a.W * c.Ray; vy -= a.Vy + a.W * c.Rax; } }
    static void Push(Contact c, double px, double py)
    {
        Body a = c.A, b = c.B; b.Vx += px * b.Im; b.Vy += py * b.Im; b.W += (c.Rbx * py - c.Rby * px) * b.Ii;
        if (a != null) { a.Vx -= px * a.Im; a.Vy -= py * a.Im; a.W -= (c.Rax * py - c.Ray * px) * a.Ii; }
    }
    static void Solve(Contact c, bool fix)
    {
        double want = c.Sep > 0 ? -c.Sep / H : fix ? Math.Min(300, 0.2 / H * Math.Max(0, -c.Sep - 0.3)) : 0; if (!fix && c.Sep > 0) return; if (c.Bounce > 0 && c.Bounce > want) want = c.Bounce;
        double vx, vy; Speed(c, out vx, out vy); double p = Math.Max(0, c.Pn + c.Mn * (want - vx * c.Nx - vy * c.Ny)), d = p - c.Pn; c.Pn = p; Push(c, c.Nx * d, c.Ny * d);
        if (c.Mu <= 0) return; Speed(c, out vx, out vy); double m = c.Mu * c.Pn, t = Math.Max(-m, Math.Min(m, c.Pt - c.Mt * (-vx * c.Ny + vy * c.Nx))); d = t - c.Pt; c.Pt = t; Push(c, -c.Ny * d, c.Nx * d);
    }
}

// The look of one block: 16 x 16 pixel pictures, all drawn here.
class Kind
{
    public string Id, Name; public int[] Front, Side, Top, Bottom; public double Tall = 1, Mu = 0.7;
    delegate int Dot(int x, int y, int n);
    static int[] Make(int seed, Dot f) { Random r = new Random(seed); int[] t = new int[256]; for (int i = 0; i < 256; i++) t[i] = f(i & 15, i >> 4, r.Next(100)); return t; }
    static int Of(int n, params int[] c) { return c[n * c.Length / 100]; }
    static int Dirt(int n) { return Of(n, 0x7A5236, 0x8A5F40, 0x8A5F40, 0x6B4630, 0x976B4A); }
    static int Leaf(int n) { return Of(n, 0x5FA83A, 0x6DBB44, 0x54983A, 0x6DBB44, 0x7CC94F); }
    static int Rock(int x, int y, int n) { return Of((n + ((x / 3 * 7 + y / 2 * 5) % 4) * 14) % 100, 0x7E8086, 0x8A8C92, 0x85878D, 0x74767C, 0x94969B); }
    static int Bark(int x, int n) { return x % 4 == 0 ? Of(n, 0x3F2C1B, 0x4A3421) : Of(n, 0x6A4B2D, 0x5E4227, 0x745433); }
    static int Board(int x, int y, int n) { if (y % 4 == 3) return 0x7C5A32; int j = (y / 4 % 2 == 0) ? 11 : 4; if (x == j) return 0x8A6539; return Of(n, 0xC0935A, 0xB4884F, 0xC89C63, 0xB4884F); }
    static int Brick(int x, int y, int n) { if (y % 4 == 3 || (x + (y / 4 % 2) * 4) % 8 == 7) return 0xB9ADA2; return Of(n, 0xA8493A, 0x9A4034, 0xB35544); }
    static int Red(int n) { return Of(n, 0xD23A2E, 0xC63327, 0xDB4639); }
    static int Rind(int x, int n) { int k = Math.Abs(x % 5 - 2); return k == 2 ? 0xB65A12 : Of(n, 0xE07B1C, 0xE8872A, 0xDA7418); }
    static int Frost(int x, int y, int n) { int k = (x + y) % 13; return k == 0 ? 0xE9F8FF : k == 1 && n < 50 ? 0xD5F0FF : Of(n, 0x9CCDF2, 0xA6D4F5, 0x94C6EE); }
    static bool Pic(string s, int w, int x, int y) { int h = s.Length / w; return x >= 0 && y >= 0 && x < w && y < h && s[y * w + x] == '1'; }
    static Kind New(string id, string name, int[] side, int[] top, int[] bottom) { return new Kind { Id = id, Name = name, Front = side, Side = side, Top = top, Bottom = bottom }; }

    public static readonly Kind[] All = Build();
    static Kind[] Build()
    {
        int[] dirt = Make(1, delegate(int x, int y, int n) { return Dirt(n); }), rock = Make(2, Rock), planks = Make(3, Board), bricks = Make(4, Brick), frost = Make(5, Frost), slab = Make(6, delegate(int x, int y, int n) { return y == 0 || y == 7 || x == 0 || x == 15 ? 0x8B8D92 : Of(n, 0xABADB2, 0xB2B4B9, 0xA5A7AC); });
        int[] rings = Make(7, delegate(int x, int y, int n) { int d = (int)Math.Max(Math.Abs(x - 7.5), Math.Abs(y - 7.5)); return d == 7 ? Bark(x + y, n) : d % 2 == 0 ? 0xB98D55 : 0xCDA269; });
        int[] fuse = Make(8, delegate(int x, int y, int n) { double d = (x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5); return d < 3 ? 0x2A2A2C : d < 9 ? 0xE9E4DA : Red(n); });
        int[] cap = Make(9, delegate(int x, int y, int n) { double d = (x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5); return d < 5 ? Of(n, 0x5E7A2C, 0x4F6A24) : Rind(x, n); }), rind = Make(10, delegate(int x, int y, int n) { return Rind(x, n); });
        Kind pumpkin = New("pumpkin", "Pumpkin", rind, cap, rind);
        // the grin: two slanted eyes and a zigzag mouth
        const string grin = "011000000110011100001110011110011110000000000000110000000011111011110111011111111110000110011000";
        pumpkin.Front = Make(10, delegate(int x, int y, int n) { return Pic(grin, 12, x - 2, y - 4) ? (y > 11 ? 0xFFD24A : 0xFFE27A) : Rind(x, n); });
        const string boom = "110011101110101101010101010111110010101010111101010101010101110011101110101"; // B O O M, 15 x 5
        Kind bang = New("boom", "Boom box", Make(11, delegate(int x, int y, int n) { return y >= 5 && y <= 11 ? Pic(boom, 15, x, y - 6) ? 0x1E1E20 : 0xEFEAE0 : x % 4 == 3 ? 0xA5261D : Red(n); }), fuse, Make(12, delegate(int x, int y, int n) { return Red(n); }));
        Kind half = New("slab", "Stone slab", slab, Make(13, delegate(int x, int y, int n) { return y == 0 || y == 15 || x == 0 || x == 15 ? 0x9A9CA1 : Of(n, 0xB8BABF, 0xBFC1C6, 0xB1B3B8); }), slab); half.Tall = 0.5;
        Kind ice = New("ice", "Ice", frost, frost, frost); ice.Mu = 0.3;
        return new Kind[] {
            New("grass", "Grass", Make(14, delegate(int x, int y, int n) { return y < 3 + (x * 7 % 5) % 3 ? Leaf(n) : Dirt(n); }), Make(15, delegate(int x, int y, int n) { return Leaf(n); }), dirt),
            New("stone", "Stone", rock, rock, rock), New("log", "Log", Make(16, delegate(int x, int y, int n) { return Bark(x + (y / 5 % 2), n); }), rings, rings), New("planks", "Planks", planks, planks, planks), New("bricks", "Bricks", bricks, bricks, bricks),
            New("gem", "Gem ore", Gem(rock), Gem(rock), Gem(rock)), pumpkin, bang, ice, half };
    }
    static int[] Gem(int[] rock)
    {
        int[] t = (int[])rock.Clone(), at = { 2, 2, 9, 1, 6, 6, 12, 7, 2, 10, 9, 12 };
        for (int i = 0; i < at.Length; i += 2) for (int j = 0; j < 9; j++) { int x = at[i] + j % 3, y = at[i + 1] + j / 3; if (j == 2 || j == 6) continue; t[y * 16 + x] = j == 0 ? 0xD8FFFA : j == 8 ? 0x1E9C95 : j % 2 == 0 ? 0x35D6C8 : 0x6FEFE3; }
        return t;
    }

    public const double Deep = 0.26; // how far the back of a block is shifted up and to the right
    // Draws a turned block. (cx, cy) is the middle of its front.
    public void Draw(Renderer r, double cx, double cy, double a, double hw, double hh)
    {
        double e = 2 * hw, D = Deep * e, c = Math.Cos(a), s = Math.Sin(a), rad = Math.Sqrt(hw * hw + hh * hh) + 1, dx = (-c + s) * D, dy = (s + c) * D;
        for (int y = Math.Max(0, (int)(cy - rad - D)); y < Math.Min(r.H, cy + rad + 1); y++)
            for (int x = Math.Max(0, (int)(cx - rad)); x < Math.Min(r.W, cx + rad + D + 1); x++)
            {
                double R = 0, G = 0, B = 0; int hit = 0;
                for (int k = 0; k < 4; k++)
                {
                    double qx = x + 0.25 + 0.5 * (k & 1) - cx, qy = y + 0.25 + 0.5 * (k >> 1) - cy, px = qx * c + qy * s, py = -qx * s + qy * c, t0 = 0, t1 = 1; int face = 0;
                    if (!Cut(px, dx, hw, 1, ref t0, ref t1, ref face) || !Cut(py, dy, hh, 2, ref t0, ref t1, ref face)) continue;
                    double u, v, light; int[] tex;
                    if (face == 0) { u = (px + hw) / e; v = (py + hh) / e; tex = Front; light = Math.Min(Math.Min(hw - Math.Abs(px), hh - Math.Abs(py)), 9) < 1 ? 0.80 : 0.94; }
                    else if (face == 1) { int g = dx > 0 ? -1 : 1; u = g > 0 ? t0 : 1 - t0; v = (py + dy * t0 + hh) / e; tex = Side; light = 0.80 - 0.30 * g * s - 0.12 * g * c; }
                    else { int g = dy > 0 ? -1 : 1; u = (px + dx * t0 + hw) / e; v = 1 - t0; tex = g < 0 ? Top : Bottom; light = 0.80 - 0.30 * g * c + 0.12 * g * s; }
                    int q = tex[Math.Max(0, Math.Min(15, (int)(v * 16))) * 16 + Math.Max(0, Math.Min(15, (int)(u * 16)))]; hit++; R += ((q >> 16) & 255) * light; G += ((q >> 8) & 255) * light; B += (q & 255) * light;
                }
                if (hit > 0) r.Over(y * r.W + x, Renderer.Pack(R / hit / 255, G / hit / 255, B / hit / 255, hit / 4.0));
            }
    }
    static bool Cut(double p, double d, double h, int id, ref double t0, ref double t1, ref int face)
    {
        if (Math.Abs(d) < 1e-9) return Math.Abs(p) <= h; double a = (-h - p) / d, b = (h - p) / d; if (a > b) { double t = a; a = b; b = t; }
        if (a > t0) { t0 = a; face = id; } if (b < t1) t1 = b; return t0 <= t1;
    }
    public void Icon(ToolStripMenuItem i) { Renderer r = new Renderer(16, 16); Draw(r, 6.5, Tall < 1 ? 10 : 9.5, 0, 6, 6 * Tall); i.Image = r.ToBitmap(); }
}

// A window that stays at the bottom, on the desktop, and never takes focus.
class DeskLayer : Layer
{
    public static bool Pin; // true while nothing may raise these windows above other programs
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
        if (m.Msg == 0x46 && Pin)
        {
            int flags = System.Runtime.InteropServices.Marshal.ReadInt32(m.LParam, IntPtr.Size * 2 + 16);
            if ((flags & 4) == 0 && System.Runtime.InteropServices.Marshal.ReadIntPtr(m.LParam, IntPtr.Size) != new IntPtr(-2)) System.Runtime.InteropServices.Marshal.WriteIntPtr(m.LParam, IntPtr.Size, new IntPtr(1));
        }
        base.WndProc(ref m);
    }
    public void Through(bool on) { int v = Native.GetWindowLong(Handle, -20); Native.SetWindowLong(Handle, -20, on ? v | 0x20 : v & ~0x20); }
}

class BlockWindow : DeskLayer
{
    public readonly Kind Kind; public readonly Body B = new Body(); readonly World world; readonly Action<BlockWindow, MouseButtons> menu; Renderer ren; double drawnA = 99, drawnLift = -1, ox, oy; int px = int.MinValue, py; bool held; Point grab; readonly double[] trail = new double[12]; Point lastP; long lastT;
    public BlockWindow(Kind k, int edge, World w, Action<BlockWindow, MouseButtons> m) { Kind = k; world = w; menu = m; Text = "Loopyblock"; SetEdge(edge); }
    public void SetEdge(int edge)
    {
        B.Box(edge / 2.0, edge / 2.0 * Kind.Tall, Kind.Mu); B.Pad = edge * Kind.Deep; ox = Math.Ceiling(B.R) + 3; oy = Math.Ceiling(B.R + B.Pad) + 3;
        ren = new Renderer((int)(ox + B.R + B.Pad) + 6, (int)(oy + B.R + edge * 0.12) + 6); drawnA = 99;
    }
    public void Paint3D()
    {
        double e = 2 * B.Hw, lift = Math.Max(0, Math.Round(B.Area.Bottom - B.Low)); if (lift > e * 0.4) lift = e;
        bool turned = Math.Abs(B.A - drawnA) > 0.0005 || lift != drawnLift; int nx = (int)Math.Round(B.X - ox), ny = (int)Math.Round(B.Y - oy); if (!turned && nx == px && ny == py) return;
        if (turned) { ren.Clear(); if (lift < e) ren.Shadow(ox + B.Pad * 0.45, oy + (B.Low - B.Y) + lift - 1, B.Hw * 1.4, e * 0.10, 0.45 * (1 - lift / (e * 0.45))); Kind.Draw(ren, ox, oy, B.A, B.Hw, B.Hh); drawnA = B.A; drawnLift = lift; }
        px = nx; py = ny; Present(ren.Px, ren.W, ren.H, nx, ny);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return; Point p = Cursor.Position; grab = new Point((int)(p.X - B.X), (int)(p.Y - B.Y)); held = true; Capture = true; lastP = p; lastT = Environment.TickCount; Array.Clear(trail, 0, 12); B.Tx = B.X; B.Ty = B.Y;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!held) return; Point p = Cursor.Position; if (!B.Drag) { if (Math.Abs(p.X - lastP.X) + Math.Abs(p.Y - lastP.Y) < 4) return; B.Drag = true; world.Wake(); }
    }
    // called on every frame while the block is held
    public void Follow(double dt)
    {
        if (!B.Drag) return; Point p = Cursor.Position; B.Area = Screen.FromPoint(p).WorkingArea; Array.Copy(trail, 2, trail, 0, 10); trail[10] = dt > 0 ? (p.X - lastP.X) / dt : 0; trail[11] = dt > 0 ? (p.Y - lastP.Y) / dt : 0; lastP = p; B.Tx = p.X - grab.X; B.Ty = p.Y - grab.Y; world.Wake();
    }
    void Drop(bool toss)
    {
        held = false; if (!B.Drag) return; B.Drag = false; double a = 0, b = 0; for (int i = 0; i < 12; i += 2) { a += trail[i] / 6; b += trail[i + 1] / 6; }
        if (!toss || Math.Abs(a) + Math.Abs(b) < 120) { a = 0; b = 0; } B.Vx = Math.Max(-2600, Math.Min(2600, a)); B.Vy = Math.Max(-2600, Math.Min(2600, b)); B.W = 0;
        B.X = Math.Max(B.Area.Left + B.Hw, Math.Min(B.Area.Right - B.Pad - B.Hw, B.X)); world.Wake();
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Drop(true); Capture = false; } else menu(this, e.Button); }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (held && !Capture) Drop(false); }
}

// Where new or tidied blocks go.
static class Arrange
{
    public static int Edge(int ball) { return Math.Max(32, (int)(ball * 0.75 / 16 + 0.5) * 16); }
    public static void DropIn(IList<Body> l, Rectangle a, Random r)
    {
        int n = l.Count; int[] slot = new int[n]; for (int i = 0; i < n; i++) { int j = r.Next(i + 1); slot[i] = slot[j]; slot[j] = i; }
        for (int i = 0; i < n; i++) { Body b = l[i]; double w = (a.Width - b.Pad - 4 * b.Hw) / n; b.Area = a; b.X = a.Left + 2 * b.Hw + w * (slot[i] + 0.5); b.Y = a.Top - b.Hw * (2 + i * 1.5); b.Vx = b.Vy = 0; b.A = (r.NextDouble() - 0.5) * 0.8; b.W = (r.NextDouble() - 0.5) * 3; }
    }
    public static void Pyramid(IList<Body> l, Rectangle a, double ball)
    {
        if (l.Count == 0) return; int n = 1; while (n * (n + 1) / 2 < l.Count) n++; double e = 2 * l[0].Hw + 1, mid = a.Left + a.Width * (ball < a.Left + a.Width / 2 ? 0.74 : 0.26); int i = 0;
        for (int row = 0; row < n; row++) for (int k = 0; k < n - row && i < l.Count; k++, i++) { Body b = l[i]; b.Area = a; b.X = mid + (k - (n - row - 1) / 2.0) * e; b.Y = a.Bottom - row * e - b.Hh - 1; b.Vx = b.Vy = b.W = b.A = 0; }
    }
}
