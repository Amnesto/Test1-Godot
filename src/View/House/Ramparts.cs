using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 能上人的城墙。尺寸全从 WallTop 来，和士兵踩的、子弹碰的是同一份；相邻两段按角平分线对齐，转角不露缝。
    // 各地的样子：中国砖城（垛口、射孔、马面、城楼）、朝鲜石城（宽垛、三个枪眼）、顺化（炮口垛墙）、夯土城、
    // 特洛伊（石基往里收、上头土坯）、叙利亚和亚述的土坯城（圆头垛、阶梯垛）、印加的大石墙
    sealed class Ramparts(Town town, LandData land)
    {
        enum Mer : byte { None, Flat, Step, Round, Wide, Gun, Rough }
        sealed class Sty { public string Body, Foot, Para, Pave, Arch; public Vector3 C, Cf, Cp, Cv, Ca; public float Bat, Fh, Mw, Gw, Sill, Mh; public Mer M; public bool Hole, Cope, Lintel, Kiosk, Rail; public int Tiers = 1; public float Bump; public Vector3 Roof = V3(.13f, .135f, .14f), Ridge = V3(.17f, .17f, .165f); public float Big; }                                            // Big：墙身石块的大小，0 照贴图本来的
        readonly HashSet<string> _used = []; public IEnumerable<string> Used => _used;

        public void Build()
        {
            var W = land.Houses.Where(h => h.Top != null && h.Rec >= 0).ToArray(); if (W.Length == 0) return; var o = new (int, Geo, Geo)[W.Length]; Parallel.For(0, W.Length, i => { var a = new Geo(null) { Raw = true }; var b = new Geo(null) { Raw = true }; var s = Of(W[i]); new Piece(land, W[i], s, a, false).Make(); new Piece(land, W[i], s, b, true).Make(); o[i] = (W[i].Rec, a, b); });
            foreach (var (_, a, _) in o) foreach (var v in a.V) if ((v.L & 31) != Skin.None) _used.Add(Skin.Keys[v.L & 31]); town.Put([.. o]);
        }

        Sty Of(House h)
        {
            string z = land.Zone; bool gate = h.K == "gate"; if (h.Wk is "inca" or "poly") return new Sty { Body = "poly", Foot = "poly", Para = "poly", Pave = "stony", C = V3(.31f, .30f, .275f), Cf = V3(.33f, .32f, .29f), Cp = V3(.30f, .29f, .265f), Cv = V3(.27f, .24f, .17f), Bat = .34f, Fh = 1.9f, M = Mer.None, Bump = .10f, Big = 9f };
            if (h.Wk == "earth" || h.Wk == "mud" && z == "ct" && !gate) return new Sty { Body = "clay", Foot = "clay", Para = "clay", Pave = "clay", C = V3(.33f, .25f, .155f), Cf = V3(.29f, .22f, .14f), Cp = V3(.34f, .26f, .165f), Cv = V3(.31f, .24f, .155f), Bat = .42f, Fh = .7f, M = Mer.Rough, Sill = .45f, Mh = .8f, Mw = 1.7f, Gw = .5f, Bump = .14f };
            if (z == "ko") return new Sty { Body = "pale", Foot = "pale", Para = "pale", Pave = "stony", Arch = "pale", Big = 3.9f, C = V3(.335f, .32f, .285f), Cf = V3(.30f, .285f, .255f), Cp = V3(.36f, .345f, .31f), Cv = V3(.27f, .245f, .20f), Ca = V3(.40f, .385f, .345f), Bat = .3f, Fh = 1.1f, M = Mer.Wide, Mw = 3.3f, Gw = .32f, Sill = .55f, Mh = 1.35f, Hole = true, Cope = true, Rail = true, Kiosk = false };
            if (z == "vh") return new Sty { Body = "brick", Foot = "pale", Para = "brick", Pave = "brick", Arch = "pale", C = V3(.165f, .145f, .115f), Cf = V3(.20f, .19f, .16f), Cp = V3(.18f, .155f, .12f), Cv = V3(.19f, .15f, .11f), Ca = V3(.33f, .31f, .25f), Bat = .3f, Fh = .8f, M = Mer.Gun, Mw = 3.2f, Gw = .8f, Sill = .7f, Mh = 1.4f, Cope = true, Rail = true, Tiers = 2, Roof = V3(.27f, .10f, .055f), Ridge = V3(.42f, .39f, .31f) };
            if (z == "an") return new Sty { Body = "adobe", Foot = "ashlar", Para = "adobe", Pave = "clay", Arch = "ashlar", C = V3(.42f, .32f, .205f), Cf = V3(.46f, .41f, .315f), Cp = V3(.44f, .335f, .215f), Cv = V3(.36f, .28f, .185f), Ca = V3(.48f, .43f, .33f), Bat = .55f, Fh = 4.2f, M = Mer.Flat, Mw = 1.35f, Gw = .75f, Sill = .75f, Mh = 1.6f, Lintel = true };
            if (z == "me") return new Sty { Body = "adobe", Foot = "ashlar", Para = "adobe", Pave = "brick", Arch = "brick", C = V3(.43f, .33f, .215f), Cf = V3(.44f, .41f, .345f), Cp = V3(.45f, .35f, .23f), Cv = V3(.36f, .27f, .18f), Ca = V3(.40f, .29f, .18f), Bat = .25f, Fh = 2.3f, M = Mer.Step, Mw = 1.7f, Gw = .45f, Sill = .7f, Mh = 1.75f };
            if (h.Wk == "mud" && z != "ct") return new Sty { Body = "adobe", Foot = "rubble", Para = "adobe", Pave = "clay", Arch = "adobe", C = V3(.45f, .355f, .235f), Cf = V3(.38f, .33f, .25f), Cp = V3(.46f, .365f, .245f), Cv = V3(.37f, .29f, .19f), Ca = V3(.42f, .33f, .22f), Bat = .35f, Fh = 1, M = Mer.Round, Mw = 1.25f, Gw = .5f, Sill = .7f, Mh = 1.65f };
            return new Sty { Body = "brick", Foot = "pale", Para = "brick", Pave = "brick", Arch = "brick", C = V3(.215f, .21f, .195f), Cf = V3(.30f, .29f, .265f), Cp = V3(.235f, .23f, .215f), Cv = V3(.22f, .21f, .19f), Ca = V3(.26f, .25f, .23f), Bat = .38f, Fh = .9f, M = Mer.Flat, Mw = 1.45f, Gw = .5f, Sill = .8f, Mh = 1.75f, Hole = true, Cope = true, Kiosk = h.Seg % 8 == 2, Rail = true, Tiers = z == "ct" && h.D > 10.5f ? 2 : 1 };
        }

        sealed class Piece
        {
            readonly LandData D; readonly House h; readonly WallTop t; readonly Sty s; readonly Geo g; readonly bool far; readonly float[] _x = new float[2], _k = new float[2]; readonly bool[] _free = new bool[2], _gate = new bool[2]; readonly float low, d2;
            public Piece(LandData d, House q, Sty y, Geo o, bool f)
            {
                D = d; h = q; t = q.Top; s = y; g = o; far = f; d2 = h.D / 2; g.At(V3(h.X, h.By, h.Z), h.A); float u = 0; var R = t.Run.H; for (int i = 0; i < t.At; i++) u += d.Houses[R[i]].W; g.Uo = V3(u, h.By, 0); low = 0; for (float a = -.5f; a <= .51f; a += .25f) for (int e = -1; e <= 1; e++) { h.World(a * h.W, e * (d2 + .6f), out float x, out float z); low = MathF.Min(low, d.Bare(x, z) - h.By); } low -= .5f;
                for (int e = 0; e < 2; e++) Joint(e);
            }
            // 这一头怎么和下一段接：_x 中线上到哪儿，_k 每往外一米多出多少（角平分线）
            void Joint(int e)
            {
                float sg = e == 0 ? -1 : 1; h.World(sg * h.W / 2, 0, out float px, out float pz); var R = t.Run.H; int n = R.Length; House b = null; float bd = 6, bx = 0, bz = 0; for (int q = -1; q <= 1; q += 2) { int j = t.At + q; if (t.Run.Ring) j = (j + n) % n; if (j < 0 || j >= n || R[j] == h.I) continue; var o = D.Houses[R[j]]; for (int f = -1; f <= 1; f += 2) { o.World(f * o.W / 2, 0, out float x, out float z); float d = M0.Hyp(x - px, z - pz); if (d < bd) { bd = d; b = o; bx = x; bz = z; } } }
                _x[e] = sg * h.W / 2; if (b == null) { _free[e] = true; return; } if (b.K == "gate" && h.K != "gate") { h.Local(bx, bz, out float a, out _); _x[e] = sg * (MathF.Max(h.W / 2, a * sg) + .5f); _gate[e] = true; return; } if (h.K == "gate") return;
                float nx = h.S + b.S, nz = h.C + b.C, l = M0.Hyp(nx, nz); if (l < .5f) { _free[e] = true; return; } nx /= l; nz /= l; h.Local((px + bx) / 2, (pz + bz) / 2, out float mx, out _); float al = nx * h.C - nz * h.S, ou = nx * h.S + nz * h.C; _x[e] = mx; _k[e] = Math.Clamp(al / MathF.Max(ou, .2f), -1.6f, 1.6f);
            }
            float X(int e, float z) => _x[e] + _k[e] * z; float At(float q, float z) => X(0, z) + (X(1, z) - X(0, z)) * q; float Y(float x) => t.Y(x); float J(float a, float b) => .9f + .2f * H2(MathF.Round(a * 7) + h.I * 13, MathF.Round(b * 5), 3);
            void F(string k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 col, float lo = 1, float hi = 1) { float sc = s.Big > 0 && k == s.Body ? s.Big : 0; Span<float> A = [lo, lo, hi, hi]; if ((b - a).LengthSquared() < 1e-6f) g.Face(k, [a, c, d], col, A, sc); else g.Face(k, [a, b, c, d], col, A, sc); }

            public void Make() { if (h.K == "gate") Gate(); else { Body(); Outer(); Inner(); Pave(); if (t.Bz > 0) Bastion(); foreach (var q in t.St) Stairs(q); } }

            // 墙身两面。下头是石脚，往上收
            void Body()
            {
                int n = far ? 2 : Math.Max(3, (int)(h.W / 2.3f)); float fh = MathF.Min(s.Fh, h.H * .62f); for (int i = 0; i < n; i++) for (int side = 1; side >= -1; side -= 2)
                    {
                        float q0 = (float)i / n, q1 = (i + 1f) / n, bat = side > 0 ? s.Bat : s.Bat * .25f; Vector3 P(float q, float y, float o = 0) { float z = side * (d2 + bat * Math.Clamp(1 - y / MathF.Max(1, h.H), 0, 1.1f) + o); return V3(At(q, z), y, z); } void Q(string k, float y0, float y1, Vector3 c, float a0, float a1, float o = 0) { if (side > 0) F(k, P(q0, y0, o), P(q1, y0, o), P(q1, y1, o), P(q0, y1, o), c, a0, a1); else F(k, P(q1, y0, o), P(q0, y0, o), P(q0, y1, o), P(q1, y1, o), c, a0, a1); }
                        float w = s.Bump * (H2(i, h.I, 9) - .3f); string kf = side > 0 ? s.Foot : s.Body == "adobe" ? s.Foot : s.Body; float f = side > 0 ? fh : fh * .6f; Q(kf, low, 0, s.Cf * .8f, .55f, .7f, .06f + w); Q(kf, 0, f, s.Cf * J(i, side), .72f, .95f, .06f + w); if (!far) { var a = P(q0, f, .06f + w); var b = P(q1, f, .06f + w); var c = P(q1, f); var d = P(q0, f); if (side > 0) F(s.Foot, a, b, c, d, s.Cf * 1.05f); else F(s.Foot, b, a, d, c, s.Cf * 1.05f); }
                        float ya = Y(At(q0, side * d2)), yb = Y(At(q1, side * d2)), m = f + (MathF.Min(ya, yb) - f) * .55f; Q(s.Body, f, m, s.C * J(i + 9, side + 2), .9f, .98f, w * .4f); var tp0 = P(q0, 0); float zt = side * d2; var A = P(q0, m, w * .4f); var B = P(q1, m, w * .4f); var C = V3(At(q1, zt), yb, zt); var E = V3(At(q0, zt), ya, zt); if (side > 0) F(s.Body, A, B, C, E, s.C * J(i + 5, side + 7), .98f, 1); else F(s.Body, B, A, E, C, s.C * J(i + 5, side + 7), .98f, 1);
                    }
                for (int e = 0; e < 2; e++) if (_free[e]) { float a = X(e, -d2), b = X(e, d2), y = Y(_x[e]); if (e == 1) F(s.Body, V3(b, low, d2), V3(a, low, -d2), V3(a, y, -d2), V3(b, y, d2), s.C, .7f); else F(s.Body, V3(a, low, -d2), V3(b, low, d2), V3(b, y, d2), V3(a, y, -d2), s.C, .7f); }
            }
            void Pave()
            {
                int n = far ? 2 : Math.Max(3, (int)(h.W / 2.4f)); float z0 = t.ParIn > 0 ? t.Zi : -d2, z1 = t.Zo; for (int i = 0; i < n; i++) { float q0 = (float)i / n, q1 = (i + 1f) / n; float X0(float q, float z) => At(q, z); var a = V3(X0(q0, z1), Y(X0(q0, z1)), z1); var b = V3(X0(q1, z1), Y(X0(q1, z1)), z1); var c = V3(X0(q1, z0), Y(X0(q1, z0)), z0); var d = V3(X0(q0, z0), Y(X0(q0, z0)), z0); g.Face(s.Pave, [a, b, c, d], s.Cv * J(i, 31), [.78f, .78f, .95f, .95f]); }
            }

            // ---- 垛墙 ----
            // 一段沿 u 方向、厚 th、朝 n 的矮墙，轮廓由 p（u,y）给，逆时针
            void Ext(string k, ReadOnlySpan<Vector2> p, Vector3 o, Vector3 u, Vector3 n, float th, Vector3 col, bool back = true)
            {
                int m = p.Length; Span<Vector3> f = stackalloc Vector3[m], b = stackalloc Vector3[m], r = stackalloc Vector3[m]; Span<float> A = stackalloc float[m]; Span<float> A2 = stackalloc float[m]; for (int i = 0; i < m; i++) { b[i] = o + u * p[i].X + Vector3.Up * p[i].Y; f[i] = b[i] + n * th; A[i] = p[i].Y < .1f ? .86f : 1; } for (int i = 0; i < m; i++) { r[i] = b[m - 1 - i]; A2[i] = A[m - 1 - i]; }
                g.Face(k, f, col, A); if (back) g.Face(k, r, col * .96f, A2); for (int i = 0; i < m; i++) { int j = (i + 1) % m; if (p[i].Y < .01f && p[j].Y < .01f) continue; g.Face(k, [f[i], b[i], b[j], f[j]], col * (p[i].Y == p[j].Y ? 1.06f : .97f)); }
            }
            // 一个垛子：中心 o（墙的里沿、走道那么高），u 沿墙 n 朝外，宽 w 厚 th
            void Merlon(Vector3 o, Vector3 u, Vector3 n, float w, float th, int id)
            {
                float a = s.Sill, H = s.Mh, e = w / 2; var c = s.Cp * (.92f + .16f * H2(id, h.I, 17)); switch (s.M)
                {
                    case Mer.Step: { float q = (H - a) / 3; if (far) Ext(s.Para, [new(-e, a), new(e, a), new(0, H)], o, u, n, th, c); else Ext(s.Para, [new(-e, a), new(e, a), new(e, a + q), new(e * .64f, a + q), new(e * .64f, a + q * 2), new(e * .28f, a + q * 2), new(e * .28f, H), new(-e * .28f, H), new(-e * .28f, a + q * 2), new(-e * .64f, a + q * 2), new(-e * .64f, a + q), new(-e, a + q)], o, u, n, th, c); return; }
                    case Mer.Round: { Span<Vector2> p = stackalloc Vector2[far ? 6 : 10]; p[0] = new(-e, a); p[1] = new(e, a); int m = p.Length - 2; for (int i = 0; i < m; i++) { float q = MathF.PI * i / (m - 1); p[i + 2] = new(MathF.Cos(q) * e, a + (H - a) * (.25f + .75f * MathF.Sin(q))); } Ext(s.Para, p, o, u, n, th, c); return; }
                    case Mer.Rough: { float r0 = H2(id, h.I, 1) * .3f, r1 = H2(id, h.I, 2) * .35f, r2 = H2(id, h.I, 4) * .3f; Ext(s.Para, [new(-e, a), new(e, a), new(e * .94f, H - .12f - r0), new(e * .3f, H + .05f - r1), new(-e * .4f, H + .1f - r2), new(-e * .92f, H - .2f - r1)], o, u, n, th, c); return; }
                }
                Ext(s.Para, [new(-e, a), new(e, a), new(e, H), new(-e, H)], o, u, n, th, c); if (s.Cope && !far) { var q = o - n * .05f; Ext(s.M == Mer.Wide ? "pale" : s.Para, [new(-e - .05f, H), new(e + .05f, H), new(e + .05f, H + .1f), new(-e - .05f, H + .1f)], q, u, n, th + .1f, s.M == Mer.Gun ? s.Ca : c * 1.12f); }
                if (!s.Hole || far || w < .9f) return; int k = s.M == Mer.Wide ? 3 : 1; for (int i = 0; i < k; i++) { float x = (i - (k - 1) / 2f) * w * .3f, y = k > 1 ? .78f : 1.02f, v = .1f, up = k > 1 ? .11f : .15f; foreach (var (p, m) in new[] { (o + n * (th + .012f), 1), (o - n * .012f, -1) }) { Vector3 P(float a1, float b1) => p + u * (x + a1 * m) + Vector3.Up * (y + b1); g.Face(null, [P(-v, -up), P(v, -up), P(v, up), P(-v, up)], V3(.018f, .016f, .014f)); } }
            }
            // 沿墙的一道垛墙，从 a 到 b；两头要是段的尽头就按角平分线切，正好切在垛子中间
            void Crest(float a, float b, bool ea, bool eb)
            {
                float z0 = t.Zo, z1 = d2, len = b - a; if (len < .2f) return; float Xa(float z) => ea ? X(0, z) : a; float Xb(float z) => eb ? X(1, z) : b; void Pr(string k, Func<float, float> l, Func<float, float> r, float y0, float y1, Vector3 c, bool sl, bool sr)
                {
                    float A(float x, float y) => Y(x) + y; Vector3 P(Func<float, float> f, float z, float y) => V3(f(z), A(f(z), y), z); F(k, P(l, z1, y0), P(r, z1, y0), P(r, z1, y1), P(l, z1, y1), c, .9f); F(k, P(r, z0, y0), P(l, z0, y0), P(l, z0, y1), P(r, z0, y1), c * .96f, .85f); F(k, P(l, z1, y1), P(r, z1, y1), P(r, z0, y1), P(l, z0, y1), c * 1.06f); if (sr) F(k, P(r, z1, y0), P(r, z0, y0), P(r, z0, y1), P(r, z1, y1), c * .97f); if (sl) F(k, P(l, z0, y0), P(l, z1, y0), P(l, z1, y1), P(l, z0, y1), c * .97f);
                }
                if (s.M == Mer.None) { int q = far ? 1 : Math.Max(1, (int)(len / 1.6f)); for (int i = 0; i < q; i++) { float u = (float)i / q, v = (i + 1f) / q; Pr(s.Para, z => Xa(z) + (Xb(z) - Xa(z)) * u, z => Xa(z) + (Xb(z) - Xa(z)) * v, 0, t.Par + (far ? 0 : .22f * (H2(i, h.I, 8) - .5f)), s.Cp * J(i, 3), !far || i == 0, !far || i == q - 1); } return; }
                int n = Math.Max(1, (int)MathF.Round(len / (s.Mw + s.Gw))); float per = len / n, w = per - s.Gw, mz = (z0 + z1) / 2; if (w < .3f) return; Pr(s.Para, Xa, Xb, 0, s.Sill, s.Cp, !ea || _free[0], !eb || _free[1]); bool cut = s.M is Mer.Flat or Mer.Wide or Mer.Gun or Mer.Rough; if (!cut) { for (int i = 0; i < n; i++) { float c = a + (i + .5f) * per; Merlon(V3(c, Y(c), z0), Vector3.Right, Vector3.Back, w, z1 - z0, i); } return; } // 圆头、阶梯形的垛子不能从中间切开，接头落在两个垛子当中
                for (int i = 0; i <= n; i++)
                {
                    float c = a + i * per, l = MathF.Max(a, c - w / 2), r = MathF.Min(b, c + w / 2); if (i > 0 && i < n) { Merlon(V3(c, Y(c), z0), Vector3.Right, Vector3.Back, w, z1 - z0, i); continue; } if (i == 0) Pr(s.Para, Xa, z => r, s.Sill, s.Mh, s.Cp, !ea || _free[0], true); else Pr(s.Para, z => l, Xb, s.Sill, s.Mh, s.Cp, true, !eb || _free[1]);
                }
            }
            void Outer() { if (t.Bz > 0) { Crest(X(0, d2), -WallTop.BW, true, false); Crest(WallTop.BW, X(1, d2), false, true); } else Crest(X(0, d2), X(1, d2), true, true); }
            // 里侧的矮护墙，台阶口留开
            void Inner()
            {
                if (t.ParIn <= 0) return; float c0 = 1e9f, c1 = 1e9f; if (t.St.Length > 0) { float u = t.St[0].U1, q = MathF.Sign(t.St[0].U1 - t.St[0].U0); c0 = MathF.Min(u - q * 1.3f, u + q * .3f); c1 = MathF.Max(u - q * 1.3f, u + q * .3f); }
                float a = X(0, -d2), b = X(1, -d2), H = t.ParIn; if (c1 > a && c0 < b) { if (c0 - a > .2f) Seg(a, c0, true, false); if (b - c1 > .2f) Seg(c1, b, false, true); } else Seg(a, b, true, true);
                void Seg(float l, float r, bool el, bool er)
                {
                    float z0 = -d2, z1 = t.Zi; float L(float z) => el ? X(0, z) : l; float R(float z) => er ? X(1, z) : r; Vector3 P(float x, float y, float z) => V3(x, Y(x) + y, z); var c = s.Cp; F(s.Para, P(L(z1), 0, z1), P(R(z1), 0, z1), P(R(z1), H, z1), P(L(z1), H, z1), c * .97f, .85f); F(s.Para, P(R(z0), 0, z0), P(L(z0), 0, z0), P(L(z0), H, z0), P(R(z0), H, z0), c); F(s.Para, P(L(z1), H, z1), P(R(z1), H, z1), P(R(z0), H, z0), P(L(z0), H, z0), c * 1.08f);
                    if (!er || _free[1]) F(s.Para, P(R(z1), 0, z1), P(R(z0), 0, z0), P(R(z0), H, z0), P(R(z1), H, z1), c); if (!el || _free[0]) F(s.Para, P(L(z0), 0, z0), P(L(z1), 0, z1), P(L(z1), H, z1), P(L(z0), H, z0), c);
                }
            }
            // 突出去的墩台（马面）
            void Bastion()
            {
                float w = WallTop.BW, z0 = d2 - .3f, z1 = d2 + t.Bz, y = Y(0), b = s.Bat, fh = MathF.Min(s.Fh, h.H * .62f); void Side(float y0, float y1, string k, Vector3 c, float o, float a0) { float e0 = b * Math.Clamp(1 - y0 / h.H, 0, 1.1f) + o, e1 = b * Math.Clamp(1 - y1 / h.H, 0, 1.1f) + o; int n = far ? 1 : 2; for (int i = 0; i < n; i++) { float u0 = -1 + 2f * i / n, u1 = -1 + 2f * (i + 1) / n; F(k, V3(u0 * (w + e0), y0, z1 + e0), V3(u1 * (w + e0), y0, z1 + e0), V3(u1 * (w + e1), y1, z1 + e1), V3(u0 * (w + e1), y1, z1 + e1), c * J(i, 51), a0); } F(k, V3(w + e0, y0, z1 + e0), V3(w + e0, y0, z0), V3(w + e1, y1, z0), V3(w + e1, y1, z1 + e1), c * J(3, 52), a0); F(k, V3(-w - e0, y0, z0), V3(-w - e0, y0, z1 + e0), V3(-w - e1, y1, z1 + e1), V3(-w - e1, y1, z0), c * J(4, 53), a0); }
                Side(low - .4f, 0, s.Foot, s.Cf * .8f, .06f, .55f); Side(0, fh, s.Foot, s.Cf, .06f, .72f); Side(fh, y, s.Body, s.C, 0, .92f); float z = z1; { float e1 = b * Math.Clamp(1 - fh / h.H, 0, 1.1f), e0 = e1 + .06f; F(s.Foot, V3(-w - e0, fh, z1 + e0), V3(w + e0, fh, z1 + e0), V3(w + e1, fh, z1 + e1), V3(-w - e1, fh, z1 + e1), s.Cf * 1.05f); for (int q = -1; q <= 1; q += 2) { var p0 = V3(q * (w + e0), fh, z1 + e0); var p1 = V3(q * (w + e0), fh, z0); var p2 = V3(q * (w + e1), fh, z0); var p3 = V3(q * (w + e1), fh, z1 + e1); if (q > 0) F(s.Foot, p0, p1, p2, p3, s.Cf * 1.05f); else F(s.Foot, p1, p0, p3, p2, s.Cf * 1.05f); } } F(s.Pave, V3(-w, y, z), V3(w, y, z), V3(w, y, t.Zo), V3(-w, y, t.Zo), s.Cv);
                const float th = .5f; void Run(Vector3 o, Vector3 u, Vector3 n, float len, bool end) { if (s.M == Mer.None) { Ext(s.Para, [new(0, 0), new(len, 0), new(len, t.Par), new(0, t.Par)], o, u, n, th, s.Cp); return; } Ext(s.Para, [new(0, 0), new(len, 0), new(len, s.Sill), new(0, s.Sill)], o, u, n, th, s.Cp); int k = Math.Max(1, (int)MathF.Round((len + s.Gw) / (MathF.Min(s.Mw, 1.5f) + s.Gw))); float p = (len + s.Gw) / k; for (int i = 0; i < k; i++) Merlon(o + u * (p * (i + .5f) - s.Gw / 2), u, n, p - s.Gw, th, i + 40); }
                Run(V3(-w, y, z1 - th), Vector3.Right, Vector3.Back, w * 2, true); Run(V3(w - th, y, z1 - th), Vector3.Forward, Vector3.Right, z1 - th - t.Zo, false); Run(V3(-w + th, y, t.Zo), Vector3.Back, Vector3.Left, z1 - th - t.Zo, false);
                if (s.Kiosk) { float cz = (t.Zo + z1) / 2 - .1f; var red = V3(.27f, .05f, .03f); for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) { Joinery.Post(g, "plank", i * 1.75f, y, cz + j * 1.25f, 2.5f, .12f, red, far); } for (int j = -1; j <= 1; j += 2) { g.Beam("plank", V3(-1.9f, y + 2.4f, cz + j * 1.25f), V3(1.9f, y + 2.4f, cz + j * 1.25f), .14f, .22f, V3(.05f, .12f, .10f)); g.Beam("plank", V3(j * 1.75f, y + 2.4f, cz - 1.4f), V3(j * 1.75f, y + 2.4f, cz + 1.4f), .14f, .22f, V3(.05f, .12f, .10f)); } Joinery.Roof(g, 0, cz, y + 2.55f, 2.5f, 2.0f, 1.35f, .9f, .6f, "tile", s.Roof, s.Ridge, .22f, far, .1f, "plaster", null, .6f); }
            }
            // 上城的台阶，贴在里侧
            void Stairs(WallStair q)
            {
                float dir = MathF.Sign(q.U1 - q.U0), run = MathF.Abs(q.U1 - q.U0), top = Y(q.U1), z1 = -d2, z0 = -d2 - q.W; int n = far ? 5 : Math.Max(4, (int)MathF.Ceiling(top / .235f)); var c = s.Foot == "ashlar" || s.Foot == "pale" ? s.Cf : s.C; string k = s.Foot == "ashlar" || s.Foot == "pale" ? s.Foot : s.Body == "adobe" ? "adobe" : s.Body; h.World(q.U0 - dir * .6f, z0, out float wx, out float wz); float gy = MathF.Min(0, D.Bare(wx, wz) - h.By) - .3f;
                float U(int i) => q.U0 + dir * run * i / n; float V(int i) => top * i / n; for (int i = 0; i < n; i++)
                {
                    float a = U(i), b = U(i + 1), y0 = V(i), y1 = V(i + 1), l = MathF.Min(a, b), r = MathF.Max(a, b); var cc = c * J(i, 61); F(k, V3(l, y1, z1), V3(r, y1, z1), V3(r, y1, z0), V3(l, y1, z0), cc * 1.08f, .9f, 1); if (dir > 0) F(k, V3(a, y0 - .02f, z0), V3(a, y0 - .02f, z1), V3(a, y1, z1), V3(a, y1, z0), cc * .85f, .7f, .95f); else F(k, V3(a, y0 - .02f, z1), V3(a, y0 - .02f, z0), V3(a, y1, z0), V3(a, y1, z1), cc * .85f, .7f, .95f); // 踏面、踢面
                    F(k, V3(r, MathF.Min(low, gy), z0), V3(l, MathF.Min(low, gy), z0), V3(l, y1, z0), V3(r, y1, z0), c * J(i / 4, 62), .7f, .95f);
                }
                { float a = q.U1, b = MathF.Min(low, gy); if (dir > 0) F(k, V3(a, b, z1), V3(a, b, z0), V3(a, top, z0), V3(a, top, z1), c, .7f); else F(k, V3(a, b, z0), V3(a, b, z1), V3(a, top, z1), V3(a, top, z0), c, .7f); }
                if (!s.Rail) return; float th = .2f, hh = .55f, u0 = q.U0 + dir * .1f, u1 = q.U1; Vector3 P(float u, float y, float z) => V3(u, top * MathF.Abs(u - q.U0) / run + y, z); float L = dir > 0 ? u0 : u1, Rr = dir > 0 ? u1 : u0; F(s.Para, P(Rr, -.1f, z0 - .04f), P(L, -.1f, z0 - .04f), P(L, hh, z0 - .04f), P(Rr, hh, z0 - .04f), s.Cp); F(s.Para, P(L, 0, z0 + th), P(Rr, 0, z0 + th), P(Rr, hh, z0 + th), P(L, hh, z0 + th), s.Cp * .95f, .8f); F("pale", P(L, hh, z0 + th), P(Rr, hh, z0 + th), P(Rr, hh, z0 - .04f), P(L, hh, z0 - .04f), s.Cf * 1.1f); foreach (float u in new[] { u0, u1 }) { bool right = u == Rr; if (right) F(s.Para, P(u, -.1f, z0 + th), P(u, -.1f, z0 - .04f), P(u, hh, z0 - .04f), P(u, hh, z0 + th), s.Cp); else F(s.Para, P(u, -.1f, z0 - .04f), P(u, -.1f, z0 + th), P(u, hh, z0 + th), P(u, hh, z0 - .04f), s.Cp); }
            }

            // ---------- 城门 ----------
            void Gate()
            {
                float w = h.W / 2, y = Y(0), gh = LandState.GapH(h), pw = LandState.GapW(h) / 2 - .25f, sp = s.Lintel ? gh : gh * .52f, rise = gh - sp, fh = MathF.Min(s.Fh, h.H * .62f); string k = s.Body; var col = s.C; int M = s.Lintel ? 1 : far ? 6 : 14;
                float A(float x) => sp + rise * MathF.Sqrt(MathF.Max(0, 1 - x / pw * (x / pw))); for (int e = 1; e >= -1; e -= 2)
                {
                    void Q(string m, float x0, float x1, float a0, float a1, float b0, float b1, Vector3 c, float lo, float hi, float o = 0) { float z = e * (d2 + o); if (e > 0) F(m, V3(x0, a0, z), V3(x1, a1, z), V3(x1, b1, z), V3(x0, b0, z), c, lo, hi); else F(m, V3(x1, a1, z), V3(x0, a0, z), V3(x0, b0, z), V3(x1, b1, z), c, lo, hi); }
                    for (int q = -1; q <= 1; q += 2) { int n = far ? 1 : 3; for (int i = 0; i < n; i++) { float a = pw + (w - pw) * i / n, b = pw + (w - pw) * (i + 1) / n, b2 = i == n - 1 ? b + .06f : b, l = q > 0 ? a : -b, r = q > 0 ? b : -a; Q(s.Foot, q > 0 ? a : -b2, q > 0 ? b2 : -a, low, low, fh, fh, s.Cf * J(i, e + 70), .62f, .95f, .06f); if (!far) { float z = e * d2, z2 = e * (d2 + .06f); if (e > 0) F(s.Foot, V3(l, fh, z2), V3(r, fh, z2), V3(r, fh, z), V3(l, fh, z), s.Cf); else F(s.Foot, V3(r, fh, z2), V3(l, fh, z2), V3(l, fh, z), V3(r, fh, z), s.Cf); } Q(k, l, r, fh, fh, gh, gh, col * J(i + 3, e + 71), .94f, 1); Q(k, l, r, gh, gh, y, y, col * J(i + 6, e + 72), 1, 1); } }
                    for (int j = 0; j < M; j++) { float x0 = s.Lintel ? -pw : -pw * MathF.Cos(MathF.PI * j / M), x1 = s.Lintel ? pw : -pw * MathF.Cos(MathF.PI * (j + 1) / M); Q(k, x0, x1, s.Lintel ? gh : A(x0), s.Lintel ? gh : A(x1), y, y, col * J(j / 4, e + 73), .97f, 1); }
                    if (!far && !s.Lintel) { int V = Math.Max(15, (int)(pw * 7) | 1); int rings = s.Arch == "brick" ? 2 : 1; for (int r = 0; r < rings; r++) for (int j = 0; j < V; j++) { float a0 = MathF.PI * (j + .05f) / V, a1 = MathF.PI * (j + .95f) / V, t0 = r * .34f + .01f, t1 = t0 + (rings > 1 ? .31f : .5f) + (j == V / 2 && rings == 1 ? .15f : 0), o = .07f - r * .025f; Vector3 R(float a, float q, float zz) { float cs = -MathF.Cos(a), sn = MathF.Sin(a); return V3(cs * (pw + q), sp + sn * (rise + q), e * (d2 + zz)); } var c = s.Ca * (.88f + .24f * H2(j, r + e * 3, 5)); var p0 = R(a0, t0, o); var p1 = R(a1, t0, o); var p2 = R(a1, t1, o); var p3 = R(a0, t1, o); var q2 = R(a1, t1, 0); var q3 = R(a0, t1, 0); if (e > 0) { F(s.Arch, p0, p1, p2, p3, c); F(s.Arch, p3, p2, q2, q3, c); } else { F(s.Arch, p1, p0, p3, p2, c); F(s.Arch, p2, p3, q3, q2, c); } } }
                    if (s.Lintel) { g.Box("plank", 0, gh - .02f, e * (d2 + .03f), pw * 2 + 1.6f, .42f, .3f, V3(.15f, .10f, .06f)); }
                    if (!far && s.Cope && y - gh > .9f) { float yy = gh + .22f, hh = MathF.Min(.7f, y - gh - .35f), z = e * (d2 + .1f); g.Box("pale", 0, yy + (rise > 0 ? .25f : 0), z, 2.2f, hh, .12f, V3(.34f, .32f, .28f)); } // 门额
                }
                // 门洞里头
                int nz = far ? 1 : 4; for (int q = 0; q < nz; q++) { float za = -d2 + h.D * q / nz - (q == 0 ? .06f : 0), zb = -d2 + h.D * (q + 1) / nz + (q == nz - 1 ? .06f : 0), sh = .42f + .3f * MathF.Abs(2f * (q + .5f) / nz - 1); for (int j = 0; j < M; j++) { float x0 = s.Lintel ? -pw : -pw * MathF.Cos(MathF.PI * j / M), x1 = s.Lintel ? pw : -pw * MathF.Cos(MathF.PI * (j + 1) / M), a0 = s.Lintel ? gh : A(x0), a1 = s.Lintel ? gh : A(x1); F(s.Lintel ? "plank" : s.Arch, V3(x0, a0, za), V3(x1, a1, za), V3(x1, a1, zb), V3(x0, a0, zb), (s.Lintel ? V3(.17f, .12f, .07f) : s.Ca) * .8f, sh, sh); } F(s.Foot, V3(-pw, low, zb), V3(-pw, low, za), V3(-pw, sp, za), V3(-pw, sp, zb), s.Cf * .85f, sh, sh); F(s.Foot, V3(pw, low, za), V3(pw, low, zb), V3(pw, sp, zb), V3(pw, sp, za), s.Cf * .85f, sh, sh); }
                // 门扇：敞开，贴着两边的墙
                for (int q = -1; q <= 1; q += 2) { float dh = sp + rise * .2f - .05f, lw = MathF.Min(pw - .1f, 2.7f), x = q * (pw - .16f), z = s.Lintel ? 1 : .6f; var c = s.Lintel ? V3(.16f, .105f, .06f) : V3(.15f, .035f, .022f); g.Box("plank", x, 0, z + lw / 2, .14f, dh, lw, c, .8f); if (!far) { for (int i = 0; i < 3; i++) g.Box(null, x - q * .08f, dh * (.18f + .3f * i), z + lw / 2, .03f, .12f, lw, V3(.05f, .045f, .04f)); g.Box("plank", x, 0, z - .1f, .26f, dh + .1f, .22f, c * .7f, .8f); } }
                // 两侧
                for (int q = -1; q <= 1; q += 2) { int n = far ? 1 : 3; for (int i = 0; i < n; i++) { float za = -d2 + h.D * i / n, zb = -d2 + h.D * (i + 1) / n, x = q * w, x2 = q * (w + .06f), a2 = i == 0 ? za - .06f : za, c2 = i == n - 1 ? zb + .06f : zb; if (q > 0) { F(s.Foot, V3(x2, low, c2), V3(x2, low, a2), V3(x2, fh, a2), V3(x2, fh, c2), s.Cf, .62f); F(s.Foot, V3(x2, fh, c2), V3(x2, fh, a2), V3(x, fh, a2), V3(x, fh, c2), s.Cf); F(k, V3(x, fh, zb), V3(x, fh, za), V3(x, y, za), V3(x, y, zb), col * J(i, 81), .94f); } else { F(s.Foot, V3(x2, low, a2), V3(x2, low, c2), V3(x2, fh, c2), V3(x2, fh, a2), s.Cf, .62f); F(s.Foot, V3(x2, fh, a2), V3(x2, fh, c2), V3(x, fh, c2), V3(x, fh, a2), s.Cf); F(k, V3(x, fh, za), V3(x, fh, zb), V3(x, y, zb), V3(x, y, za), col * J(i, 82), .94f); } } }
                F(s.Pave, V3(-w, y, d2), V3(w, y, d2), V3(w, y, -d2), V3(-w, y, -d2), s.Cv, .9f, .9f);
                void Run(Vector3 o, Vector3 u, Vector3 n, float len, float th) { if (len < .3f) return; Ext(s.Para, [new(0, 0), new(len, 0), new(len, s.Sill), new(0, s.Sill)], o, u, n, th, s.Cp); int c = Math.Max(1, (int)MathF.Round((len + s.Gw) / (MathF.Min(s.Mw, 2.4f) + s.Gw))); float p = (len + s.Gw) / c; if (p - s.Gw < .25f) return; for (int i = 0; i < c; i++) Merlon(o + u * (p * (i + .5f) - s.Gw / 2), u, n, p - s.Gw, th, i + 70); }
                float po = d2 - t.Zo; Run(V3(-w, y, t.Zo), Vector3.Right, Vector3.Back, 2 * w, po); Run(V3(w, y, -t.Zo), Vector3.Left, Vector3.Forward, 2 * w, po); foreach (int q in new[] { -1, 1 }) { float nd = t.Nd; if (q > 0) { Run(V3(w - .5f, y, t.Zo), Vector3.Forward, Vector3.Right, t.Zo - nd, .5f); Run(V3(w - .5f, y, -nd), Vector3.Forward, Vector3.Right, t.Zo - nd, .5f); } else { Run(V3(-w + .5f, y, nd), Vector3.Back, Vector3.Left, t.Zo - nd, .5f); Run(V3(-w + .5f, y, -t.Zo), Vector3.Back, Vector3.Left, t.Zo - nd, .5f); } }
                if (t.Hall) Hall(y);
            }
            // 城楼：台基、两排柱子、槅扇、翘角屋顶；大城门两层檐
            void Hall(float y)
            {
                var red = V3(.29f, .05f, .03f); var green = V3(.045f, .13f, .11f); var wood = V3(.21f, .045f, .03f); float cw = 5, cd = 2.15f, H = 2.75f, yb = y + .22f; g.Box("pale", 0, y, 0, 11.2f, .22f, 5.2f, V3(.36f, .345f, .31f)); const int B = 5; for (int i = 0; i <= B; i++) for (int j = -1; j <= 1; j += 2) { float x = -cw + 2 * cw * i / B; if (!far) g.Box("pale", x, yb, j * cd, .44f, .1f, .44f, V3(.4f, .385f, .35f)); Joinery.Post(g, "plank", x, yb, j * cd, H, .15f, red, far); }
                for (int i = -1; i <= 1; i += 2) { g.Beam("plank", V3(-cw - .3f, yb + H - .14f, i * cd), V3(cw + .3f, yb + H - .14f, i * cd), .16f, .3f, green); g.Beam("plank", V3(i * cw, yb + H - .14f, -cd - .3f), V3(i * cw, yb + H - .14f, cd + .3f), .16f, .3f, green); if (!far) { int n = 11; for (int q = 0; q < n; q++) { float x = -cw + 2 * cw * q / (n - 1); g.Box("plank", x, yb + H, i * (cd + .12f), .26f, .18f, .5f, green * 1.2f); g.Box("plank", x, yb + H + .18f, i * (cd + .25f), .5f, .14f, .7f, V3(.07f, .10f, .16f)); } } }
                const float bw = 4.6f, bd = 1.6f; float bh = H + .25f; for (int j = -1; j <= 1; j += 2) { for (int i = 0; i < B; i++) { float a = -bw + 2 * bw * i / B, b = -bw + 2 * bw * (i + 1) / B; if (i == 2) { float z = j * (bd - .35f); if (j > 0) F(null, V3(a, yb, z), V3(b, yb, z), V3(b, yb + bh, z), V3(a, yb + bh, z), V3(.02f, .014f, .012f)); else F(null, V3(b, yb, z), V3(a, yb, z), V3(a, yb + bh, z), V3(b, yb + bh, z), V3(.02f, .014f, .012f)); } else Joinery.Lattice(g, a, b, yb, bh, j * bd, j, wood, far); } F("plaster", V3(j * bw, yb, j * bd), V3(j * bw, yb, -j * bd), V3(j * bw, yb + bh, -j * bd), V3(j * bw, yb + bh, j * bd), V3(.30f, .07f, .045f)); }
                float ye = yb + H + .32f; if (s.Tiers > 1)
                {
                    float iw = 4.2f, id = 1.45f; Joinery.Skirt(g, ye, cw + 1.35f, cd + 1.35f, iw, id, 1.15f, "tile", s.Roof, s.Ridge, .3f, far); float y2 = ye + 1.1f, h2 = 1.7f; for (int j = -1; j <= 1; j += 2) { for (int i = 0; i < B; i++) Joinery.Lattice(g, -iw + 2 * iw * i / B, -iw + 2 * iw * (i + 1) / B, y2, h2, j * id, j, wood, far); F("plank", V3(j * iw, y2, j * id), V3(j * iw, y2, -j * id), V3(j * iw, y2 + h2, -j * id), V3(j * iw, y2 + h2, j * id), wood); } for (int i = 0; i <= B; i++) for (int j = -1; j <= 1; j += 2) Joinery.Post(g, "plank", -iw + 2 * iw * i / B, y2, j * (id + .05f), h2, .12f, red, far); for (int i = -1; i <= 1; i += 2) g.Beam("plank", V3(-iw - .3f, y2 + h2, i * (id + .1f)), V3(iw + .3f, y2 + h2, i * (id + .1f)), .2f, .3f, green); Joinery.Roof(g, 0, 0, y2 + h2 + .1f, iw + 1.25f, id + 1.3f, 2, iw - .3f, .42f, "tile", s.Roof, s.Ridge, .34f, far);
                }
                else Joinery.Roof(g, 0, 0, ye, cw + 1.35f, cd + 1.35f, 2.5f, cw - .5f, .42f, "tile", s.Roof, s.Ridge, .36f, far);
            }
        }
    }
}
