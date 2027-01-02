using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 各地各年代的民房，开战前现搭。墙面、门窗的位置和尺寸照 House（士兵躲的、子弹穿的是同一份），变的是墙料、木作、屋顶和零碎。
    // 哪座房子搭成什么样由 LandData.Local 定（House.Look），样子的画法在 Homes.Looks.cs
    sealed class Homes(Town town, LandData land)
    {
        readonly HashSet<string> _used = []; public IEnumerable<string> Used => _used;
        public void Build()
        {
            var W = land.Houses.Where(h => h.Look != null && h.Rec >= 0).ToArray(); if (W.Length == 0 && land.Zone != "de") return; var fl = Flues(); var o = new (int, Geo, Geo)[W.Length];
            Parallel.For(0, W.Length, i => { var a = new Geo(null) { Raw = true }; var b = new Geo(null) { Raw = true }; new Hut(W[i], land, a, false, fl).Make(); new Hut(W[i], land, b, true, fl).Make(); o[i] = (W[i].Rec, a, b); });
            var all = o.ToList(); if (land.Year > 1950 && land.Zone == "de") Bales(all); foreach (var (_, a, _) in all) foreach (var v in a.V) if ((v.L & 31) < Skin.Keys.Length) _used.Add(Skin.Keys[v.L & 31]); town.Put(all, land);
        }
        // 战后的德国没有圆草垛和木轮车了：换成圆草捆，新世纪的裹着白塑料膜
        void Bales(List<(int, Geo, Geo)> o)
        {
            var R = town.Ricks(); if (R.Count == 0) return; town.Sweep(R); var a = new Geo(null) { Raw = true }; var b = new Geo(null) { Raw = true }; foreach (var (p, cart) in R) { if (cart) continue; float yaw = H2(p.X, p.Z, 1) * 6.28f; bool wrap = land.Year > 1995 && H2(p.X, p.Z, 2) < .7f; foreach (var (g, far) in new[] { (a, false), (b, true) }) { g.At(p, yaw); for (int k = 0; k < 5; k++) { float u = (k < 3 ? k - 1 : k - 3.5f) * 1.42f, y = k < 3 ? 0 : 1.18f; Roll(g, u, y, wrap, far, k); } } } o.Add((-1, a, b));
            static void Roll(Geo g, float u, float y, bool wrap, bool far, int id)
            {
                int n = far ? 8 : 18; const float r = .7f, l = .62f; var c = (wrap ? V3(.56f, .57f, .55f) : V3(.33f, .26f, .13f)) * (.88f + .2f * H2(id, u, 4)); string k = wrap ? null : "thatch"; Vector3 P(int i, float z) { var (s, q) = MathF.SinCos(i * MathF.Tau / n); return V3(u + s * r, y + r * .97f - q * r, z); }
                for (int i = 0; i < n; i++) g.Face(k, [P(i, l), P(i, -l), P(i + 1, -l), P(i + 1, l)], c, default, 0, wrap ? (byte)120 : (byte)235); var f = new Vector3[n]; for (int i = 0; i < n; i++) f[i] = P(i, l); g.Face(k, f, c * .85f); for (int i = 0; i < n; i++) f[i] = P(n - 1 - i, -l); g.Face(k, f, c * .85f);
            }
        }
        // 地图文件里冒烟的地方就是原来的烟囱，新搭的烟囱还立在那儿
        List<Vector3> Flues() { var o = new List<Vector3>(); if (town.Js.TryGetProperty("smoke", out var e) && e.ValueKind == JsonValueKind.Array) foreach (var q in e.EnumerateArray()) { var p = V3(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle()); o.Add(p + Went(land, p.X, p.Z)); } return o; }
    }

    // 搭一座房子用的工具。房屋坐标：x 沿正面，z 朝正面外，y 从室内地坪算起
    sealed partial class Hut
    {
        readonly House h; readonly LandData land; readonly Geo g; readonly bool far; readonly float W2, D2, H, Lo, Rg; readonly List<Vector3> flues = [];
        public Hut(House h, LandData land, Geo g, bool far, List<Vector3> fl)
        {
            this.h = h; this.land = land; this.g = g; this.far = far; W2 = h.W / 2; D2 = h.D / 2; H = h.H; Lo = -h.Gd - .4f; Rg = h.H + h.Pr * D2; g.At(V3(h.X, h.By, h.Z), h.A);
            foreach (var p in fl) { h.Local(p.X, p.Z, out float x, out float z); if (MathF.Abs(x) < W2 + .4f && MathF.Abs(z) < D2 + .4f) flues.Add(V3(x, p.Y - h.By, z)); }
        }
        float R(int k) => H2(h.X * .37f, h.Z * .53f, k); bool Roll(int k, float p) => R(k) < p;
        static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        Vector3 Tone(Vector3 c, int k, float by = .25f) => c * (1 - by / 2 + by * R(k));
        float L(int s) => (s & 1) == 0 ? W2 : D2;

        // 第 s 面墙上的点：u 沿墙（0、2 面顺 +x，1、3 面顺 +z），o 离墙面多远
        Vector3 P(int s, float u, float y, float o) => s switch { 0 => V3(u, y, D2 + o), 1 => V3(W2 + o, y, u), 2 => V3(u, y, -D2 - o), _ => V3(-W2 - o, y, u) };
        void F4(int s, string k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 col, float lo = 1, float hi = 1, byte ro = 235, bool turn = false) { if (s is 0 or 3) g.Face(k, [a, b, c, d], col, [lo, lo, hi, hi], 0, ro, turn); else g.Face(k, [d, c, b, a], col, [hi, hi, lo, lo], 0, ro, turn); }
        void Q(int s, float u0, float u1, float y0, float y1, float o, string k, Vector3 c, float lo = 1, float hi = 1, byte ro = 235, bool turn = false) => F4(s, k, P(s, u0, y0, o), P(s, u1, y0, o), P(s, u1, y1, o), P(s, u0, y1, o), c, lo, hi, ro, turn);
        // 贴在墙上的一根料：从 (u0,y0) 到 (u1,y1)，宽 w，凸出 t
        void Bar(int s, float u0, float y0, float u1, float y1, float w, float t, string k, Vector3 c, float o = 0)
        {
            float du = u1 - u0, dy = y1 - y0, l = MathF.Sqrt(du * du + dy * dy); if (l < .01f) return; float nu = -dy / l * w / 2, ny = du / l * w / 2; bool tn = MathF.Abs(du) > MathF.Abs(dy); Vector3 a = P(s, u0 - nu, y0 - ny, o + t), b = P(s, u1 - nu, y1 - ny, o + t), e = P(s, u1 + nu, y1 + ny, o + t), d = P(s, u0 + nu, y0 + ny, o + t); F4(s, k, a, b, e, d, c, 1, 1, 235, tn);
            if (far || t < .025f) return; var i = P(s, 0, 0, 0) - P(s, 0, 0, t); F4(s, k, d, e, e + i, d + i, c, 1, .8f, 235, tn); F4(s, k, a + i, b + i, b, a, c * .8f, .7f, .8f, 235, tn);
        }
        // 四面墙
        void Walls(string k, Vector3 c, float y0, float y1, string kf = null, Vector3 cf = default) { for (int s = 0; s < 4; s++) { bool f = s == 0 && kf != null; Q(s, -L(s), L(s), y0, y1, 0, f ? kf : k, f ? cf : c, y0 < .5f ? .82f : 1, 1); } }
        // 绕房子一圈凸出来的带子（墙脚、腰线），碰上门窗断开
        void Band(float y0, float y1, float o, string k, Vector3 c, bool top = true, int only = -1)
        {
            for (int s = 0; s < 4; s++)
            {
                if (only >= 0 && s != only) continue; float a = -L(s) - ((s & 1) == 0 ? o : 0), e = L(s) + ((s & 1) == 0 ? o : 0), u = a; foreach (var q in h.Ops.Where(q => q.Side == s && q.Y < y1 && q.Y + q.H > y0).OrderBy(q => q.U)) { Put(u, q.U - q.W / 2 - .04f); u = MathF.Max(u, q.U + q.W / 2 + .04f); } Put(u, e);
                void Put(float p, float r) { if (r - p < .02f) return; Q(s, p, r, y0, y1, o, k, c, y0 < .2f ? .78f : 1, 1); if (far || o < .015f) return; if (top) F4(s, k, P(s, p, y1, o), P(s, r, y1, o), P(s, r, y1, 0), P(s, p, y1, 0), c * 1.1f); }
            }
        }
        // 山墙尖：墙面往上到屋脊。pts 是屋面在山墙处的高度
        void Gable(string k, Vector3 c, Func<float, float> y = null, float o = 0)
        {
            y ??= z => H + (D2 - MathF.Abs(z)) * h.Pr; int n = far ? 1 : 3; for (int s = 1; s < 4; s += 2) { var v = new List<Vector3> { P(s, -D2, H, o), P(s, D2, H, o) }; for (int i = 1; i <= 2 * n; i++) { float z = D2 - D2 * i / n; float yy = y(z); if (i < 2 * n && yy > H + .01f) v.Add(P(s, z, yy, o)); } if (s == 1) v.Reverse(); g.Face(k, v.ToArray(), c); }
        }
        // 直坡两面顶：e 檐口伸出，v 山墙伸出，t 厚。bell 檐口翘起一点
        void Pitch(string k, Vector3 c, float e, float v, float t, Vector3 edge, Vector3 ridge, float rw = .22f, string ek = "plank")
        {
            float p = h.Pr, up = t * MathF.Sqrt(1 + p * p), x = W2 + v, yE = H - e * p + up, yR = Rg + up; for (int s = 1; s >= -1; s -= 2)
            {
                float z = s * (D2 + e); Vector3 a = V3(-s * x, yE, z), b = V3(s * x, yE, z), q = V3(s * x, yR, 0), d = V3(-s * x, yR, 0); g.Face(k, [a, b, q, d], c); var n = V3(0, -up, 0); g.Face(ek, [a + n, b + n, b, a], edge, default, 0, 235, true); if (!far) g.Face("plank", [b + n, a + n, V3(-s * x, H, s * D2), V3(s * x, H, s * D2)], edge * .5f, [.7f, .7f, .5f, .5f], 0, 235, true);
                g.Face(ek, [b + n, q + n, q, b], edge, default, 0, 235, true); g.Face(ek, [q + n - V3(s * 2 * x, 0, 0), a + n, a, d], edge, default, 0, 235, true); if (!far) { g.Face("plank", [q + n, b + n, V3(s * W2, yE - up, z), V3(s * W2, Rg, 0)], edge * .5f); g.Face("plank", [a + n, d + n, V3(-s * W2, Rg, 0), V3(-s * W2, yE - up, z)], edge * .5f); }
            }
            if (rw > 0) g.Beam(k == "thatch" ? "thatch" : null, V3(-x, yR, 0), V3(x, yR, 0), rw, rw * .6f, ridge);
        }
        // 四坡顶
        void Hip(string k, Vector3 c, float e, float t, Vector3 edge, Vector3 ridge)
        {
            float p = h.Pr, x = W2 + e, z = D2 + e, y = H - e * p + t, r = MathF.Max(.05f, W2 - D2), yR = Rg + t; Vector3 A = V3(-x, y, z), B = V3(x, y, z), C = V3(x, y, -z), D = V3(-x, y, -z), E = V3(-r, yR, 0), F = V3(r, yR, 0); g.Face(k, [A, B, F, E], c); g.Face(k, [C, D, E, F], c); g.Face(k, [B, C, F], c); g.Face(k, [D, A, E], c); var n = V3(0, -t, 0);
            Span<Vector3> V = [A, B, C, D]; for (int i = 0; i < 4; i++) { var a = V[i]; var b = V[(i + 1) & 3]; g.Face("plank", [a + n, b + n, b, a], edge, default, 0, 235, true); } if (!far) g.Face("plank", [D + n, C + n, B + n, A + n], edge * .5f);
            g.Beam(null, E, F, .2f, .16f, ridge); g.Beam(null, A, E, .18f, .14f, ridge); g.Beam(null, B, F, .18f, .14f, ridge); g.Beam(null, C, F, .18f, .14f, ridge); g.Beam(null, D, E, .18f, .14f, ridge);
        }
        // 一张弯面：p[i,j]，i 往右、j 往上。法线按邻点算，圆的地方是圆的
        void Sheet(Vector3[,] p, string k, Vector3 c, float ao = 1)
        {
            int n = p.GetLength(0), m = p.GetLength(1); byte ly = g.Lay(k); int ki = Skin.K(k ?? ""); float sc = 1 / (ki >= 0 ? Skin.Sc[ki] : 1); uint col = Pk(c, ao); int o = g.V.Count; var U = new float[n]; for (int i = 1; i < n; i++) U[i] = U[i - 1] + (p[i, m / 2] - p[i - 1, m / 2]).Length();
            for (int i = 0; i < n; i++) { float v = 0; for (int j = 0; j < m; j++) { if (j > 0) v += (p[i, j] - p[i, j - 1]).Length(); var a = p[Math.Min(n - 1, i + 1), j] - p[Math.Max(0, i - 1), j]; var b = p[i, Math.Min(m - 1, j + 1)] - p[i, Math.Max(0, j - 1)]; var q = a.Cross(b); q = q.LengthSquared() < 1e-9f ? Vector3.Up : q.Normalized(); g.Add(p[i, j], q, new Vector2(U[i] * sc, -v * sc), col, ly); } }
            for (int i = 0; i + 1 < n; i++) for (int j = 0; j + 1 < m; j++) { int a = o + i * m + j, b = a + m; g.Tri(a, b, b + 1); g.Tri(a, b + 1, a + 1); }
        }
        // 草顶（两面坡）：厚，檐口圆，屋脊上压一道
        void Straw(Vector3 c, float e, float v, float t)
        {
            float p = h.Pr, up = t * MathF.Sqrt(1 + p * p), x = W2 + v; float Un(float z) => H + (D2 - MathF.Abs(z)) * p + .01f; var z_ = new List<(float z, float y)>(); float ze = D2 + e; z_.Add((ze, Un(ze))); z_.Add((ze + .05f, Un(ze) + up * .5f)); z_.Add((ze - .10f, Un(ze - .1f) + up)); if (!far) { z_.Add((ze * .66f, Un(ze * .66f) + up)); z_.Add((ze * .33f, Un(ze * .33f) + up)); } z_.Add((.22f, Un(.22f) + up)); z_.Add((0, Un(.1f) + up)); for (int i = z_.Count - 2; i >= 0; i--) z_.Add((-z_[i].z, z_[i].y));
            int nu = far ? 2 : Math.Max(4, (int)(x * .9f)); var q = new Vector3[nu, z_.Count]; for (int i = 0; i < nu; i++) { float xx = -x + 2 * x * i / (nu - 1); for (int j = 0; j < z_.Count; j++) { float w = far ? 0 : (H2(i, j, h.I) - .5f) * .07f; q[i, j] = V3(xx, z_[j].y + w, z_[j].z); } } Sheet(q, "thatch", c);
            for (int s = -1; s <= 1; s += 2) for (int j = 0; j + 1 < z_.Count; j++) { var a = V3(s * x, z_[j].y, z_[j].z); var b = V3(s * x, z_[j + 1].y, z_[j + 1].z); var a1 = V3(s * x, MathF.Min(a.Y, Un(a.Z)), a.Z); var b1 = V3(s * x, MathF.Min(b.Y, Un(b.Z)), b.Z); if (s > 0) g.Face("thatch", [a1, b1, b, a], c * .75f); else g.Face("thatch", [b1, a1, a, b], c * .75f); } if (far) return;
            for (int s = -1; s <= 1; s += 2) { var a = V3(-x, Un(ze), s * ze); var b = V3(x, Un(ze), s * ze); var d = V3(x, H, s * D2); var f = V3(-x, H, s * D2); if (s > 0) g.Face("thatch", [b, a, f, d], c * .4f); else g.Face("thatch", [a, b, d, f], c * .4f); }
            for (int s = -1; s <= 1; s += 2) for (int f = -1; f <= 1; f += 2) { Vector3 a = V3(s * x, Un(ze), f * ze), b = V3(s * x, Un(0), 0), d = V3(s * W2, Un(0), 0), q_ = V3(s * W2, Un(ze), f * ze); if (s * f > 0) g.Face("thatch", [q_, d, b, a], c * .4f); else g.Face("thatch", [a, b, d, q_], c * .4f); } // 挑出山墙的那截的底面
            float yr = Un(0) + up - .02f; for (int s = -1; s <= 1; s += 2) { var a = V3(-x * .99f, yr + .07f, 0); var b = V3(x * .99f, yr + .07f, 0); var d = V3(0, -.42f * p, s * .42f); if (s > 0) g.Face("thatch", [a + d, b + d, b, a], c * .82f); else g.Face("thatch", [b + d, a + d, a, b], c * .82f); g.Beam(null, a + d * .8f + V3(0, .02f, 0), b + d * .8f + V3(0, .02f, 0), .035f, .03f, c * .45f); }
        }
        // 圆草顶：四面都圆下来（朝鲜的草房）
        void Dome(Vector3 c, float e, float t, float rise)
        {
            float hw = W2 + e, hd = D2 + e, r = MathF.Min(hw, hd * 1.15f), y0 = H - .22f; int n = far ? 9 : 19, m = far ? 7 : 13; var q = new Vector3[n, m]; for (int i = 0; i < n; i++)
            {
                float w = -MathF.Cos(MathF.PI * i / (n - 1)), x = hw * (w * .55f + .45f * MathF.Sign(w) * MathF.Pow(MathF.Abs(w), .8f)); if (i == 0) x = -hw; if (i == n - 1) x = hw; float k = MathF.Max(0, (MathF.Abs(x) - (hw - r)) / r), s = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(k, 3.2f))); for (int j = 0; j < m; j++)
                {
                    float u = j == 0 || j == 1 ? 1 : j == m - 1 || j == m - 2 ? -1 : 1 - 2f * (j - 1) / (m - 3); u = MathF.Sign(u) * MathF.Pow(MathF.Abs(u), .85f); float top = (1 - MathF.Pow(MathF.Abs(u), 1.9f)) * MathF.Pow(s, .75f) * rise; float y = y0 + t + top + (far ? 0 : (H2(i, j, h.I) - .5f) * .06f); if (j == 0 || j == m - 1) y = y0; q[i, j] = V3(x, y, u * hd * s + ((j == 1) ? .05f : j == m - 2 ? -.05f : 0)); // 头一排、末一排是檐口的下沿
                }
            }
            Sheet(q, "thatch", c); for (int i = 0; i + 1 < n; i++) g.Face("thatch", [q[i, 0], q[i, m - 1], q[i + 1, m - 1], q[i + 1, 0]], c * .35f); if (far) return;
            for (int j = 3; j < m - 3; j += 2) for (int i = 1; i + 2 < n; i++) g.Beam(null, q[i, j] + V3(0, .02f, 0), q[i + 1, j] + V3(0, .02f, 0), .03f, .03f, c * .42f, 1, false); for (int i = 2; i < n - 2; i += 2) for (int j = 1; j + 2 < m; j++) g.Beam(null, q[i, j] + V3(0, .02f, 0), q[i, j + 1] + V3(0, .02f, 0), .03f, .03f, c * .42f, 1, false); // 压草的绳网
        }

        // ---- 门窗 ----
        static readonly Vector3 Dark = V3(.035f, .042f, .05f); const byte Gl = 60;
        // 玻璃窗：框、棂条、窗台；trim 墙上的一圈边
        void Pane(Opening q, Vector3 fr, int nx, int ny, float fw = .06f, float trim = 0, Vector3 tc = default, string tk = null, bool sill = true)
        {
            int s = q.Side; float a = q.U - q.W / 2, b = q.U + q.W / 2, c = q.Y, d = q.Y + q.H; if (trim > 0) { if (far) Q(s, a - trim, b + trim, c - trim * .6f, d + trim, .012f, tk, tc); else { Bar(s, a - trim / 2, c, a - trim / 2, d + trim, trim, .035f, tk, tc); Bar(s, b + trim / 2, c, b + trim / 2, d + trim, trim, .035f, tk, tc); Bar(s, a, d + trim / 2, b, d + trim / 2, trim, .035f, tk, tc); } }
            if (far) { Q(s, a, b, c, d, .02f, null, fr); Q(s, a + fw, b - fw, c + fw, d - fw, .03f, null, Dark, 1, .8f, Gl); return; }
            Q(s, a, b, c, d, .006f, null, Dark, 1, .62f, Gl); Bar(s, a + fw / 2, c, a + fw / 2, d, fw, .03f, null, fr); Bar(s, b - fw / 2, c, b - fw / 2, d, fw, .03f, null, fr); Bar(s, a + fw, c + fw / 2, b - fw, c + fw / 2, fw, .03f, null, fr); Bar(s, a + fw, d - fw / 2, b - fw, d - fw / 2, fw, .03f, null, fr);
            for (int i = 1; i < nx; i++) { float u = a + (b - a) * i / nx; Bar(s, u, c + fw, u, d - fw, i * 2 == nx ? fw : .025f, i * 2 == nx ? .03f : .018f, null, fr); } for (int i = 1; i < ny; i++) { float y = c + (d - c) * i / ny; Bar(s, a + fw, y, b - fw, y, .025f, .018f, null, fr); }
            if (sill) Bar(s, a - .08f, c - .05f, b + .08f, c - .05f, .09f, .11f, tk, trim > 0 ? tc : fr);
        }
        // 纸糊的棂子窗
        void Paper(int s, float a, float b, float c, float d, Vector3 wood, Vector3 paper, int nx, int ny, float fw = .07f)
        {
            if (far) { Q(s, a, b, c, d, .02f, null, wood); Q(s, a + fw, b - fw, c + fw, d - fw, .03f, null, paper * .8f); return; } Q(s, a, b, c, d, .008f, null, paper, 1, .8f); Bar(s, a + fw / 2, c, a + fw / 2, d, fw, .05f, "plank", wood); Bar(s, b - fw / 2, c, b - fw / 2, d, fw, .05f, "plank", wood); Bar(s, a + fw, c + fw / 2, b - fw, c + fw / 2, fw, .05f, "plank", wood); Bar(s, a + fw, d - fw / 2, b - fw, d - fw / 2, fw, .05f, "plank", wood);
            for (int i = 1; i < nx; i++) { float u = a + fw + (b - a - 2 * fw) * i / nx; Q(s, u - .013f, u + .013f, c + fw, d - fw, .022f, null, wood); } for (int i = 1; i < ny; i++) { float y = c + fw + (d - c - 2 * fw) * i / ny; Q(s, a + fw, b - fw, y - .013f, y + .013f, .024f, null, wood); }
        }
        // 木板门，leaf 几扇
        void Door(Opening q, Vector3 c, Vector3 fr, int leaf = 1, string k = "plank", bool ring = false, float fw = .1f)
        {
            int s = q.Side; float a = q.U - q.W / 2, b = q.U + q.W / 2, y = q.Y, d = q.Y + q.H; Q(s, a, b, y, d, .012f, k, c, .8f, 1); if (far) return; Bar(s, a - fw / 2 + .02f, y - .05f, a - fw / 2 + .02f, d + fw, fw, .07f, "plank", fr); Bar(s, b + fw / 2 - .02f, y - .05f, b + fw / 2 - .02f, d + fw, fw, .07f, "plank", fr); Bar(s, a - fw, d + fw / 2 - .02f, b + fw, d + fw / 2 - .02f, fw, .08f, "plank", fr);
            for (int i = 1; i < leaf; i++) { float u = a + (b - a) * i / leaf; Q(s, u - .012f, u + .012f, y, d, .02f, null, c * .25f); } if (leaf == 1) { Bar(s, a + .06f, y + .35f, b - .06f, y + .35f, .1f, .03f, "plank", c * .8f); Bar(s, a + .06f, d - .35f, b - .06f, d - .35f, .1f, .03f, "plank", c * .8f); } if (ring) for (int e = -1; e <= 1; e += 2) Bar(s, q.U + e * .13f, y + 1.02f, q.U + e * .13f, y + 1.16f, .05f, .04f, null, V3(.20f, .14f, .05f));
        }
        // 百叶、木板窗扇，开着贴在两边
        void Shut(Opening q, Vector3 c, bool louver, float w = 0)
        {
            int s = q.Side; w = w > 0 ? w : q.W / 2; float g0 = .05f; for (int e = -1; e <= 1; e += 2) { float a = e < 0 ? q.U - q.W / 2 - g0 - w : q.U + q.W / 2 + g0, b = a + w; if (a < -L(s) + .02f || b > L(s) - .02f) continue; if (far) { Q(s, a, b, q.Y, q.Y + q.H, .03f, null, c); continue; } Bar(s, (a + b) / 2, q.Y, (a + b) / 2, q.Y + q.H, w, .045f, louver ? null : "plank", c); if (louver) { int n = (int)(q.H / .11f); for (int i = 1; i < n; i++) { float y = q.Y + q.H * i / n; Q(s, a + .06f, b - .06f, y - .016f, y + .016f, .048f, null, c * .45f); } } else { Bar(s, a + .03f, q.Y + q.H * .2f, b - .03f, q.Y + q.H * .2f, .07f, .025f, "plank", c * .7f, .045f); Bar(s, a + .03f, q.Y + q.H * .8f, b - .03f, q.Y + q.H * .8f, .07f, .025f, "plank", c * .7f, .045f); } }
        }
        // 门口的台阶
        void Steps(string k, Vector3 c, float wide = .5f) { foreach (var q in h.Ops) if (q.Door) Step(q, k, c, wide); }
        void Step(Opening q, string k, Vector3 c, float wide = .5f) { var p = P(q.Side, q.U, Lo, .28f); bool z = (q.Side & 1) == 0; float w = q.W + wide, d = .62f; g.Box(k, p.X, Lo, p.Z, z ? w : d, q.Y - .01f - Lo, z ? d : w, c); }
        // 烟囱：地图里冒烟的地方
        void Stack(string k, Vector3 c, float w, float d, bool pots)
        {
            foreach (var f in flues) { float y0 = MathF.Min(H, H + (D2 - MathF.Abs(f.Z)) * h.Pr) - .3f, y1 = MathF.Max(f.Y - (pots ? .35f : .05f), MathF.Max(Rg + .35f, y0 + 1)); g.Box(k, f.X, y0, f.Z, w, y1 - y0, d, c); if (far) continue; g.Box(k, f.X, y1 - .22f, f.Z, w + .1f, .14f, d + .1f, c * .9f); if (pots) for (int i = -1; i <= 1; i += 2) Joinery.Post(g, null, f.X + i * w * .22f, y1, f.Z, .38f, .11f, V3(.26f, .11f, .06f), false, .8f); }
        }
        void Post(float x, float z, float y0, float y1, float r, Vector3 c, string k = "plank") => Joinery.Post(g, k, x, y0, z, y1 - y0, r, c, far);
        // 门窗把正面分成几间：每间的当中
        float[] Bays(int s)
        {
            var u = new List<float>(); foreach (var q in h.Ops) if (q.Side == s) u.Add(q.U); if (h.Rooms != null) foreach (var w in h.Rooms.Wins) if (w.S == s) u.Add(w.U); u.Sort(); var o = new List<float>(); foreach (float v in u) if (o.Count == 0 || v - o[^1] > 1.2f) o.Add(v); if (o.Count > 0) return [.. o]; int n = Math.Max(1, (int)MathF.Round(2 * L(s) / 3.1f)); var d = new float[n]; for (int i = 0; i < n; i++) d[i] = -L(s) + 2 * L(s) * (i + .5f) / n; return d;
        }
        // 间和间的分界，连同两头
        float[] Cols(int s, float inset) { var b = Bays(s); var o = new float[b.Length + 1]; o[0] = -L(s) + inset; o[^1] = L(s) - inset; for (int i = 1; i < b.Length; i++) o[i] = (b[i - 1] + b[i]) / 2; return o; }
        Opening? OpAt(int s, float u, float y = 1.2f) { foreach (var q in h.Ops) if (q.Side == s && MathF.Abs(q.U - u) < .5f && q.Y < y && q.Y + q.H > y - .3f) return q; return null; }
    }
}
