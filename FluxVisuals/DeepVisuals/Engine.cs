using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DeepVisuals
{
    /// <summary>Where snow can lie: top edge of a window, taskbar, icon...</summary>
    class Spec { public string Key; public float X, Y, Cap; public int W, Above; public bool Pass; }

    class Surf
    {
        public const int S = 2; // px per height-map column
        public string Key; public float X, Y, Cap, Seed; public int W; public bool Pass, Alive = true;
        public float[] H = new float[0]; public bool[] Vis = new bool[0];
        public Surf(string key) { Key = key; Seed = (key.GetHashCode() & 255) / 40f; }

        public void Place(float x, float y, int w)
        {
            X = x; Y = y; W = w; int n = w / S + 1;
            if (H.Length != n) { var h = new float[n]; Array.Copy(H, h, Math.Min(n, H.Length)); H = h; }
            if (Vis.Length != n) Vis = new bool[n];
        }
        public int Col(float px) => Math.Clamp((int)((px - X) / S), 0, H.Length - 1);
        public float CapAt(int c) => Cap * (0.8f + 0.2f * MathF.Sin(c * 0.11f + Seed));
        public void Bump(int c, float a) { if (c >= 0 && c < H.Length) H[c] += a; }
        public void Add(int c, float a)
        {
            if (H[c] >= CapAt(c)) return;
            Bump(c, a * .5f); Bump(c - 1, a * .2f); Bump(c + 1, a * .2f); Bump(c - 2, a * .05f); Bump(c + 2, a * .05f);
        }
    }

    class Flake { public float X, Y, Vy, R, Ph, Fr; }

    // State: 0 = held by mouse, 1 = falling, 2 = resting (on a surface or on another ball)
    class Ball { public float X, Y, R, Vy, Off; public int State; public Surf S; public Ball Above, Below; }

    class Puff { public float X, Y, Vx, Vy, R, Life, Max; }

    class Engine
    {
        const float MaxR = 52;       // biggest snowball possible
        const float Deposit = 4f;    // snow added per flake (growth speed)
        readonly int W, H;
        readonly Random rnd = new();
        readonly List<Flake> flakes = new();
        readonly List<Ball> balls = new();
        readonly Dictionary<string, Surf> map = new();
        List<Surf> surfs = new();
        List<RectangleF> wins = new();
        Ball held; bool grow, plow; float hx, hy, time, sweep = -1, plowX, plowF, plowY;
        readonly List<Puff> puffs = new();
        readonly SolidBrush[] pb = Enumerable.Range(1, 8).Select(i => new SolidBrush(Color.FromArgb(i * 28, 255, 255, 255))).ToArray();

        readonly Brush[] fb = { new SolidBrush(Color.FromArgb(150, 255, 255, 255)), new SolidBrush(Color.FromArgb(205, 255, 255, 255)), Brushes.White };
        readonly SolidBrush snow = new(Color.FromArgb(255, 244, 249, 255));
        readonly Pen rim = new(Color.White, 1.6f), shade = new(Color.FromArgb(70, 90, 120, 170), 2f);

        public Engine(int w, int h)
        {
            W = w; H = h;
            for (int i = 0; i < w / 5; i++) { var f = new Flake(); Reset(f, true); flakes.Add(f); }
        }

        float Rnd() => (float)rnd.NextDouble();

        void Reset(Flake f, bool anywhere)
        {
            f.R = 1.2f + Rnd() * 2.4f; f.X = Rnd() * W; f.Y = anywhere ? Rnd() * H : -6;
            f.Vy = 30 + f.R * 18 + Rnd() * 20; f.Ph = Rnd() * 6.28f; f.Fr = .8f + Rnd();
        }

        // ---------- surfaces ----------
        public void Sync(List<RectangleF> w, List<Spec> specs)
        {
            wins = w; var seen = new HashSet<string>(); var list = new List<Surf>();
            foreach (var sp in specs)
            {
                if (sp.W < 8 || !seen.Add(sp.Key)) continue;
                if (!map.TryGetValue(sp.Key, out var s)) map[sp.Key] = s = new Surf(sp.Key);
                s.Cap = sp.Cap; s.Pass = sp.Pass; s.Place(sp.X, sp.Y, sp.W);
                for (int c = 0; c < s.H.Length; c++)
                {
                    float px = s.X + c * Surf.S; bool v = px >= 0 && px < W;
                    for (int k = 0; k < sp.Above && v; k++)
                    {
                        var r = wins[k];
                        if (px >= r.Left && px < r.Right && sp.Y + 2 >= r.Top && sp.Y + 2 < r.Bottom) v = false;
                    }
                    s.Vis[c] = v;
                }
                list.Add(s);
            }
            foreach (var key in map.Keys.Where(x => !seen.Contains(x)).ToList()) { map[key].Alive = false; map.Remove(key); }
            surfs = list;
        }

        Surf Ground(float x, float y0, float y1, bool ball, out int cc, out float gg)
        {
            Surf best = null; cc = 0; gg = 0;
            foreach (var s in surfs)
            {
                if (x < s.X || x >= s.X + s.W) continue;
                int c = s.Col(x); if (!s.Vis[c]) continue;
                float g = s.Y - s.H[c];
                if (y0 > g + 1 || y1 < g) continue;
                if (!ball && s.Pass && s.H[c] >= s.CapAt(c)) continue; // full: snow falls through
                if (best == null || g < gg) { best = s; cc = c; gg = g; }
            }
            return best;
        }

        static void Relax(Surf s) // angle of repose: steep snow slides down / off the edge
        {
            var h = s.H; int n = h.Length; const float M = 1.15f;
            for (int i = 0; i < n; i++)
            {
                float d = h[i] - (i > 0 ? h[i - 1] : 0);
                if (d > M) { float m = (d - M) * .3f; h[i] -= m; if (i > 0) h[i - 1] += m; }
                d = h[i] - (i < n - 1 ? h[i + 1] : 0);
                if (d > M) { float m = (d - M) * .3f; h[i] -= m; if (i < n - 1) h[i + 1] += m; }
            }
        }

        public void Clear() { if (sweep < 0) { sweep = 0; held = null; } }      // snow is blown away by a wave
        public void StartPlow() { if (!plow) { plow = true; plowX = -70; plowF = -10; } }

        // ---------- simulation ----------
        public void Update(float dt)
        {
            time += dt; float wind = 14 * MathF.Sin(time * .2f);
            foreach (var f in flakes)
            {
                f.Ph += dt * f.Fr; f.X += (MathF.Sin(f.Ph) * 12 + wind) * dt;
                float ny = f.Y + f.Vy * dt;
                var s = Ground(f.X, f.Y + f.R, ny + f.R, false, out int c, out _);
                if (s != null) { s.Add(c, Deposit); Reset(f, false); }
                else { f.Y = ny; if (f.Y > H + 10 || f.X < -20 || f.X > W + 20) Reset(f, false); }
            }
            foreach (var s in surfs) Relax(s);
            UpdateBalls(dt); Fx(dt);
        }

        float Take(float x, float y, float rad, float amt)
        {
            float got = 0;
            foreach (var s in surfs)
            {
                if (MathF.Abs(s.Y - y) > rad + 40 || x + rad < s.X || x - rad > s.X + s.W) continue;
                int a = s.Col(x - rad), b = s.Col(x + rad); float per = amt / (b - a + 1);
                for (int c = a; c <= b; c++) { float t = Math.Min(s.H[c], per); s.H[c] -= t; got += t; }
            }
            return got;
        }

        static int Depth(Ball o) { int d = 1; for (var q = o; q.Below != null; q = q.Below) d++; return d; }

        void UpdateBalls(float dt)
        {
            for (int i = 0; i < balls.Count; i++)
            {
                var b = balls[i]; if (b == held) continue;
                if (b.State == 1) Fall(b, dt); else if (b.State == 2) Rest(b);
                if (b.Y > H + 300)
                {
                    if (b.Below != null) b.Below.Above = null;
                    if (b.Above != null) b.Above.Below = null;
                    balls.RemoveAt(i--);
                }
            }
        }

        void Rest(Ball b)
        {
            if (b.Below != null) { var l = b.Below; b.X = l.X; b.Y = l.Y - (l.R + b.R) * .8f; return; }
            var s = b.S;
            if (s != null && s.Alive)
            {
                b.X = s.X + b.Off; int c = s.Col(b.X);
                if (s.Vis[c]) { b.Y = s.Y - s.H[c] - b.R * .85f; return; }
            }
            b.S = null; b.State = 1; b.Vy = 0; // surface vanished -> fall
        }

        void Fall(Ball b, float dt)
        {
            b.Vy += 1100 * dt; float ny = b.Y + b.Vy * dt;
            foreach (var o in balls)
            {
                if (o == b || o.State != 2 || o.Above != null) continue;
                float top = o.Y - o.R, dx = b.X - o.X;
                if (MathF.Abs(dx) < o.R + b.R * .3f && b.Y + b.R <= top + 8 && ny + b.R >= top - 2)
                {
                    // stacking rule: upper ball must be noticeably smaller, max 3 balls
                    if (b.R <= o.R * .85f && MathF.Abs(dx) < o.R * .7f && Depth(o) < 3)
                    { b.Below = o; o.Above = b; b.State = 2; b.S = null; b.Vy = 0; return; }
                    b.X = o.X + (dx >= 0 ? 1 : -1) * (o.R + b.R + 3); // doesn't fit: rolls off
                }
            }
            var s = Ground(b.X, b.Y + b.R * .85f, ny + b.R * .85f, true, out _, out float g);
            if (s != null) { b.S = s; b.Off = b.X - s.X; b.State = 2; b.Vy = 0; b.Y = g - b.R * .85f; }
            else b.Y = ny;
        }

        // ---------- effects: reset wave, snowplow, puffs ----------
        void Burst(float x, float y, int n, float vx, float up, float sp)
        {
            for (int i = 0; i < n; i++)
            {
                float l = .5f + Rnd() * .8f;
                puffs.Add(new Puff { X = x + Rnd() * 4, Y = y, Vx = vx + (Rnd() - .5f) * sp, Vy = -Rnd() * up, R = 1.4f + Rnd() * 2.6f, Life = l, Max = l });
            }
        }

        void Fx(float dt)
        {
            if (sweep >= 0)
            {
                float p = sweep; sweep += MathF.Max(W, 500) * .9f * dt;
                foreach (var s in surfs)
                    for (int c = 0; c < s.H.Length; c++)
                    {
                        float px = s.X + c * Surf.S;
                        if (px < p || px >= sweep || s.H[c] <= .4f) continue;
                        if (c % 3 == 0) Burst(px, s.Y - s.H[c], (int)MathF.Ceiling(s.H[c] / 5), 90, 150, 160);
                        s.H[c] = 0;
                    }
                for (int i = balls.Count - 1; i >= 0; i--)
                {
                    var b = balls[i]; if (b.X < p || b.X >= sweep) continue;
                    Burst(b.X, b.Y, 18, 90, 200, 220);
                    if (b.Below != null) b.Below.Above = null;
                    if (b.Above != null) b.Above.Below = null;
                    if (b == held) held = null;
                    balls.RemoveAt(i);
                }
                if (sweep > W + 80) sweep = -1;
            }
            if (plow) // drives along the taskbar row and clears it, icons included
            {
                float f = plowX + 60; plowY = H;
                foreach (var s in surfs)
                {
                    if (s.Key == "tb") plowY = s.Y;
                    if (!(s.Key == "tb" || s.Key == "floor" || s.Key[0] == 't')) continue;
                    for (int c = 0; c < s.H.Length; c++)
                    {
                        float px = s.X + c * Surf.S;
                        if (px < plowF || px >= f + 8 || s.H[c] <= .4f) continue;
                        if (c % 2 == 0) Burst(px, s.Y - s.H[c], (int)MathF.Ceiling(s.H[c] / 4), 170, 220, 120);
                        s.H[c] = 0;
                    }
                }
                plowF = f + 8; plowX += MathF.Max(140, W / 7f) * dt;
                if (plowX > W + 20) plow = false;
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var q = puffs[i]; q.Vy += 520 * dt; q.X += q.Vx * dt; q.Y += q.Vy * dt;
                if ((q.Life -= dt) <= 0) puffs.RemoveAt(i);
            }
        }

        // ---------- mouse (Ctrl+Alt + LMB) ----------
        public bool Down(int x, int y)
        {
            for (int i = balls.Count - 1; i >= 0; i--)
            {
                var b = balls[i];
                if (b.State != 2 || b.Above != null || MathF.Sqrt((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y)) > b.R) continue;
                if (b.Below != null) { b.Below.Above = null; b.Below = null; }
                b.S = null; b.State = 0; held = b; grow = false; hx = b.X - x; hy = b.Y - y; return true;
            }
            foreach (var s in surfs)
            {
                if (x < s.X || x >= s.X + s.W) continue;
                int c = s.Col(x);
                if (!s.Vis[c] || s.H[c] < 2.5f || y < s.Y - s.H[c] - 8 || y > s.Y + 6) continue;
                var nb = new Ball { X = x, Y = y, R = 7, State = 0 }; balls.Add(nb);
                held = nb; grow = true; hx = hy = 0; return true;
            }
            return false;
        }
        public void Move(int x, int y)
        {
            if (held == null) return;
            float nx = x + hx, ny = y + hy, d = MathF.Sqrt((nx - held.X) * (nx - held.X) + (ny - held.Y) * (ny - held.Y));
            held.X = nx; held.Y = ny;
            if (grow && d > 0) // the ball grows only while you drag it over snow
                held.R = Math.Min(MaxR, held.R + Take(nx, ny, held.R, d * 1.3f) / (.25f * held.R + 4));
        }
        public bool Up() { if (held == null) return false; held.State = 1; held.Vy = 0; held = null; return true; }

        // ---------- rendering ----------
        public void Draw(Graphics g)
        {
            foreach (var s in surfs) Pile(g, s);
            DrawPlow(g);
            foreach (var b in balls.OrderByDescending(b => b.Y).ToList()) DrawBall(g, b);
            foreach (var q in puffs)
            {
                float k = q.Life / q.Max, r = q.R * (.4f + .6f * k);
                g.FillEllipse(pb[Math.Clamp((int)(k * 8), 0, 7)], q.X - r, q.Y - r, r * 2, r * 2);
            }
            if (sweep >= 0) // soft glow riding the wave
                using (var wb = new LinearGradientBrush(new RectangleF(sweep - 90, 0, 110, H), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), LinearGradientMode.Horizontal))
                    g.FillRectangle(wb, sweep - 90, 0, 110, H);
            foreach (var f in flakes) g.FillEllipse(fb[f.R < 2 ? 0 : f.R < 3 ? 1 : 2], f.X - f.R, f.Y - f.R, f.R * 2, f.R * 2);
        }

        void Pile(Graphics g, Surf s)
        {
            int n = s.H.Length, i = 0;
            while (i < n)
            {
                while (i < n && !(s.Vis[i] && s.H[i] > .4f)) i++;
                int a = i;
                while (i < n && s.Vis[i] && s.H[i] > .4f) i++;
                int len = i - a; if (len < 2) continue;
                var pts = new PointF[len + 2];
                for (int k = 0; k < len; k++)
                {
                    int c = a + k;
                    float h = (s.H[Math.Max(0, c - 1)] + 2 * s.H[c] + s.H[Math.Min(n - 1, c + 1)]) / 4;
                    pts[k] = new PointF(s.X + c * Surf.S, s.Y - h);
                }
                pts[len] = new PointF(pts[len - 1].X, s.Y + 1); pts[len + 1] = new PointF(pts[0].X, s.Y + 1);
                g.FillPolygon(snow, pts);
                var top = new PointF[len]; Array.Copy(pts, top, len);
                g.DrawLines(rim, top);
                g.DrawLine(shade, pts[0].X, s.Y + 1, pts[len - 1].X, s.Y + 1);
            }
        }

        void DrawPlow(Graphics g)
        {
            if (!plow) return;
            float x = plowX, y = plowY;
            using (var orange = new SolidBrush(Color.FromArgb(242, 165, 22)))
            {
                g.FillRectangle(orange, x, y - 26, 46, 16);
                g.FillRectangle(orange, x + 26, y - 38, 20, 14);
            }
            g.FillRectangle(Brushes.LightSkyBlue, x + 32, y - 35, 11, 8);
            g.FillPolygon(Brushes.SlateGray, new[] { new PointF(x + 50, y - 32), new PointF(x + 62, y - 26), new PointF(x + 62, y - 4), new PointF(x + 50, y - 8) });
            g.FillEllipse(Brushes.Black, x + 3, y - 14, 14, 14); g.FillEllipse(Brushes.Black, x + 29, y - 14, 14, 14);
            g.FillEllipse(((int)(time * 6) & 1) == 0 ? Brushes.Red : Brushes.Gold, x + 33, y - 45, 6, 6);
        }

        static void Dot(Graphics g, Brush br, float x, float y, float r) => g.FillEllipse(br, x - r, y - r, r * 2, r * 2);

        void DrawBall(Graphics g, Ball b)
        {
            float r = b.R, x = b.X, y = b.Y;
            if (b.Below == null && b.State == 2)
                using (var sh = new SolidBrush(Color.FromArgb(55, 30, 50, 90))) g.FillEllipse(sh, x - r * .95f, y + r * .75f, r * 1.9f, r * .4f);
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(x - r, y - r, 2 * r, 2 * r);
                using var pg = new PathGradientBrush(gp)
                {
                    CenterPoint = new PointF(x - r * .3f, y - r * .4f), CenterColor = Color.White,
                    SurroundColors = new[] { Color.FromArgb(255, 190, 210, 235) }
                };
                g.FillPath(pg, gp);
            }
            bool top = b.Above == null, bot = b.Below == null;
            if (top && bot) return; // a lone ball, not a snowman yet
            if (top)
            {
                Dot(g, Brushes.Black, x - r * .32f, y - r * .15f, r * .09f); Dot(g, Brushes.Black, x + r * .32f, y - r * .15f, r * .09f);
                g.FillPolygon(Brushes.DarkOrange, new[] { new PointF(x, y - r * .02f), new PointF(x + r * .75f, y + r * .14f), new PointF(x, y + r * .2f) });
                for (int i = -2; i <= 2; i++) Dot(g, Brushes.Black, x + i * r * .13f, y + r * (.45f - .04f * i * i), r * .05f);
                if (b.Below.Below != null) // 3 balls -> hat
                {
                    g.FillRectangle(Brushes.Black, x - r * .95f, y - r * .95f, r * 1.9f, r * .16f);
                    g.FillRectangle(Brushes.Black, x - r * .55f, y - r * 1.75f, r * 1.1f, r * .9f);
                }
            }
            else
            {
                for (int i = -1; i <= 1; i++) Dot(g, Brushes.Black, x, y + i * r * .38f, r * .08f);
                if (!bot) using (var p = new Pen(Color.SaddleBrown, Math.Max(2f, r * .09f)))
                {
                    g.DrawLine(p, x - r * .85f, y - r * .1f, x - r * 1.9f, y - r * .9f);
                    g.DrawLine(p, x + r * .85f, y - r * .1f, x + r * 1.9f, y - r * .9f);
                }
            }
        }
    }
}
