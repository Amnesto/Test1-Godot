using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 战壕里的料（木板、铁皮、编条、石头护壁，踏台，垫板，梯子，地堡口，胸墙上的沙袋）、沙袋墙、拒马、碉堡。60 米一块网格。
    // 壕沟本身的坑是地形部件挖的；这里按同一条中线、同样的宽深贴上去。弹坑炸到哪块重搭哪块
    sealed class Field(Skin _k, Stage _s)
    {
        const float CK = 60, STEP = 1.02f, TD = 1.95f; const int CN = 20;
        sealed class Seg { public Trench L; public int Id; public float X, Z, Ux, Uz, Ln, Nx, Nz, W, Dep, S; public bool Fa; }
        sealed class Chunk { public readonly List<(Seg s, float t, float d, int i)> Ps = []; public readonly List<int> Bg = [], Pb = []; public Rid Mw, Iw, Mb, Ib; public Vector3 C; public bool Dirty; public int Vis = -1; }
        readonly Dictionary<int, List<Seg>> _h = []; readonly List<Seg> _sg = []; readonly Dictionary<int, Chunk> _c = []; readonly LandState _g = _s.Ground; readonly LandData _d = _s.Land; bool[] _gone; bool[] _pg; int _nc; Rid _m, _sc; (Chunk c, Task<(Geo, Geo)> t)? _job; string _wk; Vector3 _so; bool _rock; Wire _wire;
        bool Any => _c.Count > 0;

        // ---- 后台 ----
        public void Build()
        {
            var d = _d; _gone = (bool[])_g.BagGone.Clone(); _pg = new bool[d.Pills.Length]; _nc = _g.Craters.Count; var J = d.Desc; string S(string k) => J.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null; _wk = S("hs"); _rock = J.TryGetProperty("rock", out var rk) && rk.ValueKind is not (System.Text.Json.JsonValueKind.False or System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined); _so = V3(.17f, .13f, .085f);
            if (J.TryGetProperty("so", out var soil) && soil.ValueKind == System.Text.Json.JsonValueKind.Array && soil.GetArrayLength() >= 3)
                _so = V3(soil[0].GetSingle(), soil[1].GetSingle(), soil[2].GetSingle());
            else if (S("gp") is "des" or "dry") _so = V3(.33f, .235f, .13f);
            foreach (var l in d.Trenches) { var P = l.L; float s = 0; for (int n = 1; n < P.X.Length; n++) { float vx = P.X[n] - P.X[n - 1], vz = P.Z[n] - P.Z[n - 1], ln = MathF.Max(1e-3f, MathF.Sqrt(vx * vx + vz * vz)), nx = -vz / ln, nz = vx / ln; int fa = l.K == "c" ? 0 : nz * l.To > .45f ? 1 : nz * l.To < -.45f ? -1 : 0, f = fa == 0 ? 1 : fa; var e = new Seg { L = l, Id = _sg.Count, X = P.X[n - 1], Z = P.Z[n - 1], Ux = vx / ln, Uz = vz / ln, Ln = ln, Nx = nx * f, Nz = nz * f, Fa = fa != 0, W = l.Hw, Dep = l.K == "c" ? TD - .15f : TD, S = s }; s += ln; _sg.Add(e); const float q = 4; for (int j = Q4(MathF.Min(P.Z[n - 1], P.Z[n]) - q); j <= Q4(MathF.Max(P.Z[n - 1], P.Z[n]) + q); j++) for (int i = Q4(MathF.Min(P.X[n - 1], P.X[n]) - q); i <= Q4(MathF.Max(P.X[n - 1], P.X[n]) + q); i++) { if (!_h.TryGetValue(j * 400 + i, out var o)) _h[j * 400 + i] = o = []; o.Add(e); } } }
            // 每段切成 0.75 米一截，拐角补一小截
            foreach (var s in _sg)
            {
                int n = Math.Max(1, (int)MathF.Round(s.Ln / .75f)); float D = s.Ln / n, xt = s.W * .72f; for (int i = 0; i < n; i++) { float t = (i + .5f) * D, x = s.X + s.Ux * t, z = s.Z + s.Uz * t; if (Caus(x, z) >= .99f) Get(x, z).Ps.Add((s, i * D, D, i)); }
                Seg Tn(int k) => k >= 0 && k < _sg.Count && _sg[k].L == s.L && MathF.Abs(_sg[k].Ux * s.Ux + _sg[k].Uz * s.Uz) < .8f ? _sg[k] : null; if (Tn(s.Id - 1) != null) Ex(-xt); if (Tn(s.Id + 1) != null) Ex(s.Ln); void Ex(float t0) { float x = s.X + s.Ux * (t0 + xt / 2), z = s.Z + s.Uz * (t0 + xt / 2); if (Caus(x, z) > .99f) Get(x, z).Ps.Add((s, t0, xt, -1)); }
            }
            for (int i = 0; i < d.Bags.Length; i++) Get(d.Bags[i].X, d.Bags[i].Z).Bg.Add(i); for (int i = 0; i < d.Pills.Length; i++) { Get(d.Pills[i].X, d.Pills[i].Z).Pb.Add(i); _pg[i] = _g.PillHp[i] <= 0; }
            Parallel.ForEach(_c.Values, c => { var (w, b) = Dress(c); c.Mw = w.Mesh(); c.Mb = b.Mesh(); }); if (d.WireSegs.Length > 0) { _wire = new Wire(_s); _wire.Build(); }
        }
        static int Q4(float v) => (int)MathF.Floor((v + 600) / 4);
        Chunk Get(float x, float z) { int i = Math.Clamp((int)MathF.Floor((x + 600) / CK), 0, CN - 1), j = Math.Clamp((int)MathF.Floor((z + 600) / CK), 0, CN - 1), k = j * CN + i; if (_c.TryGetValue(k, out var c)) return c; float X = -600 + (i + .5f) * CK, Z = -600 + (j + .5f) * CK; return _c[k] = new Chunk { C = V3(X, _g.Bare(X, Z), Z) }; }

        // 最近的壕：e 离壕壁多远（负数在壕里）
        bool Near(float x, float z, Seg skip, out float e) { e = 2.6f; bool r = false; if (!_h.TryGetValue(Q4(z) * 400 + Q4(x), out var o)) return false; foreach (var s in o) { if (s == skip) continue; float a = x - s.X, c = z - s.Z, t = Math.Clamp(a * s.Ux + c * s.Uz, 0, s.Ln), ex = a - s.Ux * t, ez = c - s.Uz * t, q = MathF.Sqrt(ex * ex + ez * ez) - s.W; if (q < e) { e = q; r = true; } } return r; }
        bool Open(float x, float z, Seg skip) => Near(x, z, skip, out float e) && e < -.12f;
        // 横过壕沟的土桥附近没有护壁
        float Caus(float x, float z) { float f = 1; foreach (var c in _d.Causeways) { float a = x - c.x, b = z - c.z; if (MathF.Abs(a) < 14 && MathF.Abs(b) < 14 && MathF.Abs(a * c.dx + b * c.dz) < 9) { float o = MathF.Abs(a * c.dz - b * c.dx); if (o < 3.4f) f = MathF.Min(f, Sm(2.3f, 3.2f, o)); } } return f; }
        static float Sm(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
        // 开仗以后这里被炸低、堆高了多少
        float Dl(float x, float z) { if (_g.Det == null || _d.Det == null) return 0; int i = Math.Clamp((int)MathF.Round((x + _d.Radius) * 2), 0, _d.Detail - 1), j = Math.Clamp((int)MathF.Round((z + _d.Radius) * 2), 0, _d.Detail - 1), k = j * _d.Detail + i; return (_g.Det[k] - _d.Det[k]) / 100f; }

        static readonly Vector3 Plank = new(.150f, .116f, .078f), Post = new(.145f, .110f, .076f), Sack = new(.205f, .172f, .118f), Stone = new(.30f, .28f, .24f), Conc = new(.262f, .250f, .205f), Iron = new(.105f, .055f, .032f);
        Vector3 Limestone => Stone.Lerp(_so, .62f);
        // 一块里全部的料：w 护壁、碉堡；b 沙袋这些碎东西（离远了不画）
        (Geo, Geo) Dress(Chunk c)
        {
            var g = new Geo(_k) { Snow = 0 }; var b = new Geo(_k) { Snow = 32 }; Span<Vector3> q8 = stackalloc Vector3[8]; foreach (var (s, t0, d, i) in c.Ps)
            {
                var l = s.L; int own = l.To < 0 ? 0 : 1; float r0 = H2(l.Id, 7 + MathF.Floor((s.S + t0) / 34)); int wk = _wk == "slav" ? r0 < .55f ? 2 : 0 : _wk == "med" ? r0 < .55f ? 3 : 0 : r0 < .55f ? 0 : own == 0 ? 1 : 7; float mx = s.X + s.Ux * (t0 + d / 2), mz = s.Z + s.Uz * (t0 + d / 2); if (MathF.Abs(Dl(mx, mz)) > .22f) continue;
                Vector3 P(float t, float o, float h) { float x = s.X + s.Ux * t + s.Nx * o, z = s.Z + s.Uz * t + s.Nz * o; return V3(x, _g.Bare(x, z) + h, z); } float A = t0, E = t0 + d, u0 = s.S + A, u1 = s.S + E, w = s.W, wo = w + .03f, T_ = -s.Dep; static float Ao(float h) => .45f + .55f * Sm(-2, .05f, h); bool xt = i < 0; float r1 = .85f + .3f * H2(l.Id * 31 + s.Id, i);
                // k 0 木板 1 铁皮 2 编条 3 石头 7 沙袋垒的 9 土
                Vector3 Col(int k) => k switch { 1 => V3(.135f, .135f, .128f), 2 => V3(.165f, .125f, .078f), 3 => Limestone, 7 => Sack, 9 => _so, _ => Plank * r1 }; byte Ly(int k) => k switch { 1 => g.Lay("iron"), 2 => g.Lay("wattle"), 3 => g.Lay("rubble"), 7 => 26, 9 => g.Lay("stony"), 6 => 27, _ => g.Lay("plank") };
                Vector2 Uv(int k, float u, float v) => k switch { 0 => new(v * .5f, u * .5f), 3 => new(u / 2.4f, v / 2.4f), 9 => new(u / 3, v / 3), _ => new(u, v) };
                void Quad(ReadOnlySpan<Vector3> p, Vector3 n, int k, ReadOnlySpan<Vector2> uv, float a0, float a1, float m0, float m1) { int o = g.V.Count; var c0 = Col(k); byte ly = Ly(k); for (int e = 0; e < 4; e++) { bool lo = e < 2; float m = lo ? m0 : m1; g.Add(p[e], n, Uv(k, uv[e].X, uv[e].Y), Pk(c0 * (1 - m) + _so * (m * .8f), lo ? a0 : a1), ly); } g.Tri(o, o + 1, o + 2); g.Tri(o, o + 2, o + 3); }
                // 拐角和壕端的延长板两头都要有土支撑，避开邻壕和新弹坑。
                bool Unsupported(float o)
                {
                    if (!xt && A > .05f && E < s.Ln - .05f) return false;
                    bool Gap(float t)
                    {
                        var p = P(t, o + MathF.CopySign(.23f, o), 0);
                        return Open(p.X, p.Z, s) || _g.Dt(p.X, p.Z) < -.54f;
                    }
                    return Gap(A + .05f) || Gap(E - .05f);
                }
                bool Wall(float o, float h0, float h1, int k, float mud) { float sg = o > 0 ? 1 : -1, x = mx + s.Nx * (o + sg * .12f), z = mz + s.Nz * (o + sg * .12f); if (Open(x, z, s) || (MathF.Abs(o) > w && Unsupported(o))) return false; var n = V3(-s.Nx * sg, 0, -s.Nz * sg); bool f = V3(s.Ux, 0, s.Uz).Cross(Vector3.Up).Dot(n) > 0; float a = f ? A : E, e = f ? E : A, ua = f ? u0 : u1, ue = f ? u1 : u0; Quad([P(a, o, h0), P(e, o, h0), P(e, o, h1), P(a, o, h1)], n, k, [new(ua, h0), new(ue, h0), new(ue, h1), new(ua, h1)], Ao(h0), Ao(h1), mud + .30f, mud * .3f); return true; }
                void Flat(float o0, float o1, float h, int k, float mud) { bool f = V3(s.Ux, 0, s.Uz).Cross(V3(s.Nx, 0, s.Nz)).Y > 0; float a = f ? A : E, e = f ? E : A, ua = f ? u0 : u1, ue = f ? u1 : u0; Quad([P(a, o0, h), P(e, o0, h), P(e, o1, h), P(a, o1, h)], Vector3.Up, k, [new(ua, o0), new(ue, o0), new(ue, o1), new(ua, o1)], Ao(h), Ao(h), mud, mud); }
                void Pst(float o, float h0, float h1) => g.Beam("plank", P(A, o, h0), P(A, o, h1), .09f, .09f, Post * r1, Ao((h0 + h1) / 2)); bool pi = i >= 0 && i % 2 == 0;
                bool oF = Unsupported(wo) || Open(mx + s.Nx * (w - .25f), mz + s.Nz * (w - .25f), s), oR = Unsupported(-wo) || Open(mx - s.Nx * (w - .25f), mz - s.Nz * (w - .25f), s);
                if (s.Fa)
                {
                    if (Wall(wo, -STEP - .05f, .06f, wk, .35f) && pi) Pst(w - .02f, -STEP, .12f); if (!oF) { Wall(w - .66f, T_ - .05f, -STEP + .02f, 0, .5f); Flat(w - .70f, wo, -STEP + .03f, 0, .45f); if (pi) Pst(w - .70f, T_, -STEP + .02f); }
                    if (Wall(-wo, -STEP - .15f, .04f, wk, .35f) && pi) Pst(-w + .02f, -STEP - .1f, .09f); if (!oR) { Wall(-w + .5f, T_ - .05f, -STEP - .08f, wk == 1 ? 0 : wk, .5f); Flat(-wo, -w + .52f, -STEP - .07f, 9, .3f); }
                }
                else
                {
                    if (Wall(wo, T_ - .05f, .05f, wk, .35f) && pi) Pst(w - .02f, T_, .1f); if (Wall(-wo, T_ - .05f, .05f, wk, .35f) && pi) Pst(-w + .02f, T_, .1f); if (l.K == "c" && i >= 0 && i % 4 == 0 && !Open(mx + s.Nx * w, mz + s.Nz * w, s) && !Open(mx - s.Nx * w, mz - s.Nz * w, s)) g.Beam("plank", P(A, w, 0), P(A, -w, 0), .08f, .08f, Post, .8f); // 交通壕上头的撑木
                }
                if (!xt) { float a = s.Fa ? -.42f : -.30f, e = s.Fa ? .26f : .30f; Flat(a, e, T_ + .055f, 6, .3f); } // 垫板
                if (!xt && s.Fa && !oF && !oR)
                {
                    int q = (int)MathF.Floor(u0 / .75f); float m = (A + E) / 2; if (q % 19 == 7) { for (float k = -.22f; k < .3f; k += .44f) b.Beam("plank", P(m + k, w - .30f, -STEP), P(m + k, w + .10f, .42f), .05f, .07f, Post, .8f); for (int k = 0; k < 5; k++) { float f = (k + .6f) / 5.4f, h = -STEP + (STEP + .42f) * f; b.Beam("plank", P(m - .24f, w - .30f + .40f * f, h), P(m + .24f, w - .30f + .40f * f, h), .04f, .04f, Post, .8f); } } // 梯子
                    if (q % 47 == 21 && s.Ln > 3) // 地堡口
                    {
                        float o = -w + .49f; var n = V3(s.Nx, 0, s.Nz); bool f = V3(s.Ux, 0, s.Uz).Cross(Vector3.Up).Dot(n) > 0; float a = f ? m - .42f : m + .42f, e = f ? m + .42f : m - .42f; g.Face("hole", [P(a, o, T_), P(e, o, T_), P(e, o, -.42f), P(a, o, -.42f)], V3(.01f, .01f, .01f)); for (float k = -.48f; k < .5f; k += .96f) g.Beam("plank", P(m + k, o + .03f, T_), P(m + k, o + .03f, -.36f), .13f, .13f, Post, .6f); g.Beam("plank", P(m - .62f, o + .03f, -.36f), P(m + .62f, o + .03f, -.36f), .15f, .15f, Post, .7f);
                        a = f ? m - .6f : m + .6f; e = f ? m + .6f : m - .6f; bool up = V3(s.Ux, 0, s.Uz).Cross(n).Y > 0; float p0 = up ? m - .6f : m + .6f, p1 = up ? m + .6f : m - .6f; g.Face("stony", [P(p0, -w - .02f, -.30f), P(p1, -w - .02f, -.30f), P(p1, o + .08f, -.30f), P(p0, o + .08f, -.30f)], _so, [.7f, .7f, .7f, .7f]);
                    }
                }
                if (!s.Fa) continue;
                // 胸墙上的沙袋：两层压缝。石山上垒石头
                void Bag_(float o, float h, float t, int k) { float x = s.X + s.Ux * t + s.Nx * o, z = s.Z + s.Uz * t + s.Nz * o; if (Near(x, z, s, out float e) && e < .12f) return; float r = H2(s.Id * 17 + i * 5 + k, h * 37 + 3), a = (r - .5f) * .3f, dx = s.Ux * MathF.Cos(a) - s.Uz * MathF.Sin(a), dz = s.Uz * MathF.Cos(a) + s.Ux * MathF.Sin(a), y = _g.Bare(x, z) + MathF.Max(h, _g.Dt(x, z) - .03f + (k == 2 ? .13f : 0)); if (_rock) Lumpy(b, V3(x, y + .09f, z), .155f + .08f * r, MathF.Atan2(-dz, dx), (r - .5f) * .55f, Limestone * (.78f + .32f * r), b.Lay("stony"), s.Id * 7 + i * 3 + k, new Vector3[8]); else Bag(b, V3(x, y, z), dx, dz, .60f + .08f * r, .32f, .16f, r); }
                if (!Open(mx + s.Nx * (w + .4f), mz + s.Nz * (w + .4f), s)) { float t = t0 + d / 2; Bag_(w + .30f, .02f, t, 0); Bag_(w + .62f, .08f, t + .2f, 1); Bag_(w + .42f, .17f, t + .33f, 2); } if (!Open(mx - s.Nx * (w + .4f), mz - s.Nz * (w + .4f), s) && H2(l.Id, MathF.Floor(u0 / 6)) < .6f) Bag_(-w - .34f, .03f, t0 + d / 2, 3);
            }
            foreach (int i in c.Bg) Barrier(b, _d.Bags[i], _gone[i], q8); foreach (int i in c.Pb) Pill(g, b, _d.Pills[i], _pg[i]); return (g, b);
        }

        // 沙袋：中间鼓两头扁
        static void Bag(Geo g, Vector3 p, float dx, float dz, float l, float w, float h, float r, float tilt = 0)
        {
            const int S = 12; int o = g.V.Count; float nx = -dz, nz = dx; byte ly = g.Lay("sack"); var c = (Sack * (1 - r) + V3(.155f, .137f, .098f) * r) * (.85f + .3f * H2(p.X, p.Z)); uint hi = Pk(c, .95f), lo = Pk(c, .55f); // 同袋只插值遮蔽，底部的暗色按遮蔽还原。
            Vector3 At(float t, float a, float q, float s) { float cx = MathF.Sign(a) * MathF.Pow(MathF.Abs(a), .7f) * w * .5f * s, cy = h * .5f + MathF.Sign(q) * MathF.Pow(MathF.Abs(q), .75f) * h * .5f * s; return p + V3(dx * l * t + nx * cx, cy + t * l * tilt, dz * l * t + nz * cx); }
            g.Add(p + V3(-dx * l * .53f, h * .5f - .53f * l * tilt, -dz * l * .53f), V3(-dx, 0, -dz), default, hi, ly); g.Add(p + V3(dx * l * .53f, h * .5f + .53f * l * tilt, dz * l * .53f), V3(dx, 0, dz), new Vector2(l, 0), hi, ly); ReadOnlySpan<float> T = [-.5f, -.34f, .34f, .5f], Z = [.62f, .96f, .96f, .62f];
            for (int k = 0; k < 4; k++) for (int i = 0; i < S; i++) { var (q, a) = MathF.SinCos(i * MathF.Tau / S); float e = MathF.Abs(T[k]) > .4f ? T[k] < 0 ? -.35f : .35f : 0; g.Add(At(T[k], a, q, Z[k] * (.95f + .09f * H2(i + k * 13, r))), V3(nx * a + dx * e, q * 1.4f, nz * a + dz * e).Normalized(), new Vector2(T[k] * l, i * w * .28f), q < -.2f ? lo : hi, ly); }
            for (int i = 0; i < S; i++) { int j = (i + 1) % S; g.Tri(o, o + 2 + j, o + 2 + i); g.Tri(o + 1, o + 2 + 3 * S + i, o + 2 + 3 * S + j); for (int k = 0; k < 3; k++) { int a = o + 2 + k * S + i, b = o + 2 + k * S + j; g.Tri(a, b, b + S); g.Tri(a, b + S, a + S); } }
        }
        // 沙袋墙、石头墙、拒马
        void Barrier(Geo b, Bag q, bool gone, Span<Vector3> q8)
        {
            float ca = MathF.Cos(q.A), sa = MathF.Sin(q.A); if (q.K == "hog")
            {
                foreach (float u in stackalloc float[] { -1.3f, 1.3f }) { float x = q.X + ca * u, z = q.Z - sa * u, y = _g.Y(x, z) - (gone ? .5f : .05f); var B = new Basis(Vector3.Up, q.A + u * 1.7f) * new Basis(Vector3.Right, gone ? .6f : 0); for (int k = 0; k < 3; k++) { var d = (k == 0 ? V3(.62f, .62f, 0) : V3(-.40f, .62f, k == 1 ? .5f : -.5f)).Normalized() * 1.02f; var a = V3(x, y, z) + B * (V3(0, .66f, 0) - d); var e = V3(x, y, z) + B * (V3(0, .66f, 0) + d); b.Beam("iron", a, e, .13f, .03f, Iron, .95f); b.Beam("iron", a, e, .03f, .13f, Iron, .95f); } } return; // 三根角铁拧在一起
            }
            int n = Math.Max(1, (int)MathF.Round(q.L)); for (int i = 0; i < n; i++)
            {
                float u = -q.L / 2 + (i + .5f) * q.L / n, x = q.X + ca * u, z = q.Z - sa * u, y = _g.Y(x, z) - .03f; if (gone) { for (int k = 0; k < 6; k++) { float a = H2(k, i, q.X) * 6.28f, r = H2(k, i + 9, q.Z) * 1.1f, X = x + MathF.Cos(a) * r, Z = z + MathF.Sin(a) * r, yy = H2(k, i, 5) * 6.28f; if (q.K == "rock") Lumpy(b, V3(X, _g.Y(X, Z) + .08f, Z), .22f, a, .3f, Limestone, b.Lay("stony"), k + i * 9, q8); else Bag(b, V3(X, _g.Y(X, Z) - .02f + (k > 4 ? .13f : 0), Z), MathF.Cos(yy), MathF.Sin(yy), .54f, .33f, .14f, H2(k, i)); } continue; }
                if (q.K == "rock") { for (int r = 0; r < 5; r++) for (int k = 0; k < 3; k++) { float s = H2(r * 3 + k, i, q.X), o = -.5f + (k + .5f) / 3 + (r % 2 == 0 ? -.08f : .08f), oz = (s - .5f) * .08f; Lumpy(b, V3(x + ca * o + sa * oz, y + .10f + r * .19f, z - sa * o + ca * oz), .20f + .03f * s, q.A + (s - .5f) * .2f, (s - .5f) * .2f, Limestone * (.74f + .4f * s), b.Lay("stony"), r * 7 + k + i * 31, q8); } continue; }
                for (int r = 0; r < 6; r++) for (int k = 0; k < 2; k++) for (int e = -1; e <= 1; e += 2) { float w = e * .17f * (1 - r * .05f), o = -.5f + (k + .5f + (r % 2 == 0 ? -.125f : .125f)) * .5f + (H2(r, k, i) - .5f) * .05f, a = q.A + (H2(k, r + e, i) - .5f) * .16f; Bag(b, V3(x + ca * o + sa * w, y + .005f + r * .152f, z - sa * o + ca * w), MathF.Cos(a), -MathF.Sin(a), .56f, .32f, .168f, H2(r + i * 3, k + e)); }
            }
        }
        // 一圈一圈往上放样，角是硬的
        static void Loft(Geo g, string k, Vector3[][] R, Vector3 col, bool cap, float ao0 = .8f) { for (int i = 0; i + 1 < R.Length; i++) for (int j = 0; j < R[i].Length; j++) { int e = (j + 1) % R[i].Length; g.Face(k, [R[i][j], R[i][e], R[i + 1][e], R[i + 1][j]], col, [ao0, ao0, 1, 1]); } if (cap) g.Face(k, R[^1], col); }

        // 钢筋混凝土碉堡：正面一道长射击口，背面门洞，两侧培土。打垮了墙体歪倒、顶板断开、钢筋扭出来
        void Pill(Geo g, Geo b, Pill p, bool gone)
        {
            float W = p.W / 2, D = p.D / 2, H = p.H; string K = "plaster"; var o = V3(p.X, p.Y, p.Z); g.At(o, p.A); b.At(o, p.A); var c = Conc; void Bx(float x, float y0, float z, float w, float h, float d, float ao = 1) => g.Box(K, x, y0, z, w, h, d, c, ao);
            if (gone)
            {
                float k = W / 3.7f; int id = (int)MathF.Abs(p.X * 3 + p.Z) % 89; void Lump(float x, float y, float z, float rx, float ry, float rz, float w, float h, float d) // 断开的墙和顶板：角都不齐
                {
                    var B = Basis.FromEuler(V3(rx, ry, rz)); Span<Vector3> q = stackalloc Vector3[8]; id++; for (int i = 0; i < 8; i++) q[i] = V3(x * k, y, z) + B * V3(((i & 1) != 0 ? .5f : -.5f) * w * k * (.80f + .32f * H2(id, i, 1)), ((i & 2) != 0 ? .5f : -.5f) * h * (.78f + .34f * H2(id, i, 2)), ((i & 4) != 0 ? .5f : -.5f) * d * (.84f + .26f * H2(id, i, 3))); var cc = c * (.8f + .25f * H2(id, 9)); ReadOnlySpan<int> F = [4, 5, 7, 6, 1, 0, 2, 3, 5, 1, 3, 7, 0, 4, 6, 2, 6, 7, 3, 2, 0, 1, 5, 4]; for (int f = 0; f < 6; f++) g.Face(K, [q[F[f * 4]], q[F[f * 4 + 1]], q[F[f * 4 + 2]], q[F[f * 4 + 3]]], f == 5 ? cc * .5f : cc, [.75f, .75f, 1, 1]);
                }
                Lump(-2.1f, .55f, D - .45f, .22f, .06f, .05f, 3.1f, 1.5f, .9f); Lump(1.9f, .42f, D + .15f, .75f, -.12f, -.06f, 3.3f, 1.4f, .85f); Lump(-3.35f, .85f, -.2f, .05f, .04f, .16f, .9f, 2.3f, 3.9f); Lump(3.55f, .55f, .1f, -.04f, -.08f, -.62f, .9f, 2.2f, 3.4f); Lump(2.0f, .8f, -D + .35f, -.14f, .05f, .03f, 2.9f, 2.2f, .85f); Lump(-2.2f, .6f, -D + .2f, -.42f, -.1f, .05f, 2.6f, 2.0f, .85f); Lump(-1.5f, 1.32f, .05f, .10f, .08f, .30f, 4.0f, .66f, 5.2f); Lump(1.75f, 1.05f, -.15f, -.13f, -.12f, -.40f, 3.7f, .66f, 5.0f); Lump(.2f, .35f, .6f, .3f, .9f, .25f, 1.9f, .6f, 1.5f);
                for (int i = 0; i < 22; i++) { float a = H2(i, 1) * 6.28f, r = 3.0f + H2(i, 2) * 2.9f; Lumpy(b, V3(MathF.Cos(a) * r * k, .12f, MathF.Sin(a) * r * .8f), .2f + H2(i, 4) * H2(i, 5) * .7f, a * 3, H2(i, 8) * .8f, c * (.7f + .4f * H2(i, 3)), b.Lay("stony"), i, new Vector3[8]); } for (int i = 0; i < 16; i++) { float x = (H2(i, 11) - .5f) * 5 * k; var a = V3(x, 1.3f, (H2(i, 12) - .5f) * 3); var e = a + V3((H2(i, 13) - .5f) * .8f, .5f + H2(i, 14) * .5f, (H2(i, 15) - .5f) * .9f); b.Beam("iron", a, e, .022f, .022f, Iron); b.Beam("iron", e, e + V3((H2(i, 16) - .5f) * .7f, (H2(i, 17) - .3f) * .5f, (H2(i, 18) - .5f) * .7f), .022f, .022f, Iron); }
            }
            else
            {
                const float y0 = 1.05f, y1 = 1.42f; Bx(0, -.4f, D - .35f, W * 2, y0 + .4f, .9f); Bx(0, y1, D - .38f, W * 2, H - y1, .84f); foreach (float s in stackalloc float[] { -1, 1 }) { Bx(s * (W - .85f), y0, D - .36f, 1.7f, y1 - y0, .86f, .8f); Bx(s * (W - .42f), -.35f, -.1f, .86f, H + .35f, D * 2 - .9f); Bx(s * (W + .55f) / 2, -.35f, -D + .4f, W - .55f, H + .35f, .8f); } Bx(0, y0, D - .40f, .55f, y1 - y0, .7f, .8f); g.Face("hole", [V3(-W + .5f, y0 - .15f, D - .85f), V3(W - .5f, y0 - .15f, D - .85f), V3(W - .5f, y1 + .15f, D - .85f), V3(-W + .5f, y1 + .15f, D - .85f)], V3(.01f, .01f, .01f)); Bx(0, H - .53f, -D + .4f, 1.2f, .53f, .8f); g.Face("hole", [V3(.6f, -.1f, -D + .75f), V3(-.6f, -.1f, -D + .75f), V3(-.6f, 1.85f, -D + .75f), V3(.6f, 1.85f, -D + .75f)], V3(.01f, .01f, .01f));
                Vector3[] Rf(float y, float k) => [V3((-W - .12f) * k, y, (D + .16f) * k), V3((W + .12f) * k, y, (D + .16f) * k), V3((W + .12f) * k, y, (-D - .1f) * k), V3((-W - .12f) * k, y, (-D - .1f) * k)]; g.Face(K, [.. Rf(H - .12f, 1).Reverse()], c * .6f); Loft(g, K, [Rf(H - .12f, 1), Rf(H + .38f, 1), Rf(H + .60f, .93f)], c, true); // 顶板和倒角
            }
            Vector3[] Rg(float y, float k) { var v = new Vector3[20]; for (int i = 0; i < 20; i++) { float a = -i / 20f * MathF.Tau, r = 1 / MathF.Max(MathF.Abs(MathF.Cos(a)) / (W + .1f), MathF.Abs(MathF.Sin(a)) / (D + .1f)), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, q = k; if (z > D * .6f) q = MathF.Min(q, 1 + (q - 1) * .35f); if (z < -D * .6f && MathF.Abs(x) < 1.4f) q = 1; q *= 1 + (H2(i, y, p.X) - .5f) * .07f * (k > 1.02f ? 1 : 0); v[i] = V3(x * q, y * (z > D * .6f ? .75f : gone ? .7f : 1), z * q); } return v; } g.Snow = 32; Loft(g, "stony", [Rg(-.35f, 1.60f), Rg(.45f, 1.30f), Rg(1.0f, 1.06f), Rg(1.04f, .98f)], V3(.135f, .118f, .066f), false, 1); g.Snow = 0; g.At(Vector3.Zero, 0); b.At(Vector3.Zero, 0);
        }

        // ---- 上屏、每帧 ----
        public void Show(Rid sc) { _sc = sc; if (Any) { _m = _k.Mat("TWO"); foreach (var c in _c.Values) Place(c); } _wire?.Show(sc); }
        void Place(Chunk c) { c.Iw = Put(c.Mw); c.Ib = Put(c.Mb); c.Vis = -1; }
        Rid Put(Rid m) { if (!m.IsValid) return default; var i = RenderingServer.InstanceCreate2(m, _sc); RenderingServer.InstanceGeometrySetMaterialOverride(i, _m); RenderingServer.InstanceSetVisible(i, false); return i; }
        static void Drop(ref Rid r) { if (r.IsValid) RenderingServer.FreeRid(r); r = default; }

        public Action<Vector3, float> Smash; // 碉堡垮了：给扬尘、碎渣用
        public void Frame(Stage s)
        {
            _wire?.Frame(s); if (!Any) return; var C = _g.Craters; for (; _nc < C.Count; _nc++) { var q = C[_nc]; float e = q.R * 1.8f + 1.2f; foreach (var c in _c.Values) if (MathF.Abs(c.C.X - q.X) < CK / 2 + e && MathF.Abs(c.C.Z - q.Z) < CK / 2 + e) c.Dirty = true; }
            for (int i = 0; i < _pg.Length; i++) if (!_pg[i] && _g.PillHp[i] <= 0) { _pg[i] = true; var p = _d.Pills[i]; Get(p.X, p.Z).Dirty = true; Smash?.Invoke(V3(p.X, p.Y + 1.2f, p.Z), p.W); }
            for (int i = 0; i < _gone.Length; i++) if (_gone[i] != _g.BagGone[i]) { _gone[i] = _g.BagGone[i]; var q = _d.Bags[i]; Get(q.X, q.Z).Dirty = true; }
            if (_job is { } j && j.t.IsCompleted) { _job = null; if (j.t.Exception != null) GD.PrintErr("战壕：" + j.t.Exception.InnerException); else { var c = j.c; Drop(ref c.Iw); Drop(ref c.Ib); Drop(ref c.Mw); Drop(ref c.Mb); c.Mw = j.t.Result.Item1.Mesh(); c.Mb = j.t.Result.Item2.Mesh(); Place(c); } }
            float fd = s.Q.Detail / 2.3f * s.Fovk; Chunk best = null; float bd = 1e9f; foreach (var c in _c.Values) { float x = MathF.Max(0, MathF.Abs(s.Eye.X - c.C.X) - CK / 2), z = MathF.Max(0, MathF.Abs(s.Eye.Z - c.C.Z) - CK / 2), d = MathF.Sqrt(x * x + z * z + (s.Eye.Y - c.C.Y) * (s.Eye.Y - c.C.Y)); if (c.Dirty && d < bd) { bd = d; best = c; } int v = (d < 620 * fd ? 1 : 0) | (d < 150 * fd ? 2 : 0) | (d < 340 * fd ? 4 : 0) | (d < 90 * fd ? 8 : 0); if (v == c.Vis) continue; c.Vis = v; if (c.Iw.IsValid) { RenderingServer.InstanceSetVisible(c.Iw, (v & 1) != 0); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.Iw, (v & 2) != 0 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); } if (c.Ib.IsValid) { RenderingServer.InstanceSetVisible(c.Ib, (v & 4) != 0); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.Ib, (v & 8) != 0 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); } }
            if (best != null && _job == null) { best.Dirty = false; _job = (best, Task.Run(() => Dress(best))); }
        }
        public void Free() { if (_job is { } j && !Assets.Join(j.t)) GD.PrintErr(j.t.Exception?.InnerException); foreach (var c in _c.Values) { Drop(ref c.Iw); Drop(ref c.Ib); Drop(ref c.Mw); Drop(ref c.Mb); } _c.Clear(); _wire?.Free(); }
    }

    // 铁丝网：每 4 米一截，桩子加横线、斜线、三道蛇腹。线是朝着镜头的细条，不到一个像素宽就补到一个像素、按比例变淡
    sealed class Wire(Stage _s)
    {
        const float CS = 100; sealed class Cell { public readonly List<int> L = []; public Rid Mm, Ii, Mp, Ip; public float[] B; public Vector3 C; public int Mode = -1; public bool Dirty; }
        readonly LandState _g = _s.Ground; readonly LandData _d = _s.Land; readonly Dictionary<int, Cell> _c = []; bool[] _cut; int _nk, _nc; Rid _close, _near, _far, _post, _ml, _mp; Shader _sl, _sp;

        public void Build()
        {
            var W = _d.WireSegs; _cut = new bool[W.Length]; _nk = 0; for (int i = 0; i < W.Length; i++) { int k = (int)MathF.Floor((W[i].Z + 700) / CS) * 20 + (int)MathF.Floor((W[i].X + 700) / CS); if (!_c.TryGetValue(k, out var c)) _c[k] = c = new Cell(); c.L.Add(i); } foreach (var c in _c.Values) { c.B = new float[c.L.Count * 20]; float x = 0, z = 0; foreach (int i in c.L) { x += W[i].X; z += W[i].Z; } c.C = V3(x / c.L.Count, 0, z / c.L.Count); c.C.Y = _g.Bare(c.C.X, c.C.Z); } _nc = _g.Craters.Count; Snip(); foreach (var c in _c.Values) Fill(c);
        }
        // 剪开、炸开的地方：附近几截塌下去
        void Snip() { var W = _d.WireSegs; for (; _nk < _g.Cuts.Count; _nk++) { var (x, z, r) = _g.Cuts[_nk]; foreach (var c in _c.Values) foreach (int i in c.L) if (!_cut[i]) { float dx = W[i].X - x, dz = W[i].Z - z; if (dx * dx + dz * dz <= (r + 1.6f) * (r + 1.6f)) { _cut[i] = true; c.Dirty = true; } } } }
        // 一截一行：长向、竖直、横向三列加起点；颜色四个数是起中末三处的横坡和剪断没有；自定义是中、末两处比起点高多少、随机数
        void Fill(Cell c)
        {
            for (int n = 0; n < c.L.Count; n++) { var w = _d.WireSegs[c.L[n]]; float dx = w.X1 - w.X0, dz = w.Z1 - w.Z0, l = MathF.Max(.01f, MathF.Sqrt(dx * dx + dz * dz)), nx = -dz / l * w.W, nz = dx / l * w.W; float G(float t, float v) => _g.Y(w.X0 + dx * t + nx * v, w.Z0 + dz * t + nz * v); float y0 = G(0, 0), y1 = G(.5f, 0), y2 = G(1, 0); var B = c.B.AsSpan(n * 20, 20); B[0] = dx; B[1] = 0; B[2] = nx; B[3] = w.X0; B[4] = 0; B[5] = 1; B[6] = 0; B[7] = y0; B[8] = dz; B[9] = 0; B[10] = nz; B[11] = w.Z0; B[12] = G(0, .42f) - G(0, -.42f); B[13] = G(.5f, .42f) - G(.5f, -.42f); B[14] = G(1, .42f) - G(1, -.42f); B[15] = _cut[c.L[n]] ? 1 : 0; B[16] = y1 - y0; B[17] = y2 - y0; B[18] = H2(c.L[n], 5); B[19] = 0; }
        }
        // 线的模板：一条线四个点，两端都写在每个点上，着色器里展宽
        static Rid Lines(int lod)
        {
            var L = new List<(Vector3 a, Vector3 b, float k)>(); void Ln(float u0, float v0, float y0, float u1, float v1, float y1, float k) => L.Add((V3(u0, v0, y0), V3(u1, v1, y1), k)); ReadOnlySpan<float> R = [-.42f, -.14f, .14f, .42f]; foreach (float v in R) { Ln(0, v, .35f, 1, v, .37f, 0); Ln(0, v, .75f, 1, v, .77f, 0); Ln(0, v, 1.05f, 1, v, 1.07f, 1); }
            for (int i = 0; i < 3; i++) { float v = R[i], w = R[i + 1]; Ln(0, v, 1.05f, .5f, w, .3f, 0); Ln(.5f, w, .3f, 1, v, 1, 0); Ln(0, w, .25f, .5f, v, 1, 0); Ln(.5f, v, 1, 1, w, .25f, 0); Ln(.25f, v, .7f, .25f, w, .7f, 0); Ln(.75f, v, .8f, .75f, w, .8f, 0); }
            if (lod == 0) for (int s = 0; s < 12; s++) for (int k = 0; k < 15; k++) { float v = R[s / 3], y = s % 3 == 0 ? .35f : s % 3 == 1 ? .75f : 1.05f, u = (k + .3f + .4f * H2(s, k)) / 15; Ln(u, v - .014f, y - .012f, u + .005f, v + .014f, y + .032f, 0); Ln(u + .005f, v - .014f, y + .030f, u, v + .014f, y - .010f, 0); } // 倒刺
            int K = lod == 0 ? 46 : 26; if (lod < 2) foreach (var (v0, r, ph) in new[] { (-.28f, .42f, 0f), (.02f, .46f, 2f), (.30f, .40f, 4f) }) { Vector4 p = default; for (int i = 0; i <= K; i++) { float a = (float)i / K * MathF.Tau * 3.2f + ph; var q = new Vector4((float)i / K, v0, r + MathF.Sin(a) * r, MathF.Cos(a) * r); if (i > 0) L.Add((V3(p.X, p.Y + 10 * MathF.Round(p.W * 100), p.Z), V3(q.X, q.Y + 10 * MathF.Round(q.W * 100), q.Z), 2)); p = q; } } // 横向偏多少（厘米）藏在 v 的整数部分
            int m = L.Count; var P = new Vector3[m * 4]; var N = new Vector3[m * 4]; var U = new Vector2[m * 4]; var A = new float[m * 12]; var I = new int[m * 6]; for (int i = 0; i < m; i++) { var (a, b, k) = L[i]; for (int q = 0; q < 4; q++) { P[i * 4 + q] = a; N[i * 4 + q] = Vector3.Up; U[i * 4 + q] = new Vector2(q >> 1, (q & 1) == 0 ? -1 : 1); A[(i * 4 + q) * 3] = b.X; A[(i * 4 + q) * 3 + 1] = b.Y; A[(i * 4 + q) * 3 + 2] = b.Z + 10 * k; } int o = i * 4; I[i * 6] = o; I[i * 6 + 1] = o + 1; I[i * 6 + 2] = o + 2; I[i * 6 + 3] = o + 1; I[i * 6 + 4] = o + 3; I[i * 6 + 5] = o + 2; }
            var G = new Godot.Collections.Array(); G.Resize((int)Mesh.ArrayType.Max); G[(int)Mesh.ArrayType.Vertex] = P; G[(int)Mesh.ArrayType.Normal] = N; G[(int)Mesh.ArrayType.TexUV] = U; G[(int)Mesh.ArrayType.Custom0] = A; G[(int)Mesh.ArrayType.Index] = I; var r_ = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(r_, G, (RenderingServer.ArrayFormat)((long)RenderingServer.ArrayCustomFormat.RgbFloat << (int)RenderingServer.ArrayFormat.FormatCustom0Shift)); return r_;
        }
        // 桩子：每截八根，五棱
        static Rid Posts()
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var I = new List<int>(); foreach (float u in new[] { 0, .5f }) foreach (float v in new[] { -.42f, -.14f, .14f, .42f }) { int o = P.Count; for (int y = 0; y < 2; y++) for (int i = 0; i < 5; i++) { var (s, c) = MathF.SinCos(i * MathF.Tau / 5); P.Add(V3(c, y * 1.22f, s)); N.Add(V3(c, 0, s)); U.Add(new Vector2(u, v)); } for (int i = 0; i < 5; i++) { int j = (i + 1) % 5; I.AddRange([o + i, o + j, o + 5 + i, o + j, o + 5 + j, o + 5 + i]); } for (int i = 1; i < 4; i++) I.AddRange([o + 5, o + 5 + i, o + 5 + i + 1]); }
            var G = new Godot.Collections.Array(); G.Resize((int)Mesh.ArrayType.Max); G[(int)Mesh.ArrayType.Vertex] = P.ToArray(); G[(int)Mesh.ArrayType.Normal] = N.ToArray(); G[(int)Mesh.ArrayType.TexUV] = U.ToArray(); G[(int)Mesh.ArrayType.Index] = I.ToArray(); var r = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(r, G); return r;
        }
        public void Show(Rid sc)
        {
            _close = Lines(0); _near = Lines(1); _far = Lines(2); _post = Posts(); _sl = Assets.Code("shader_type spatial;\n#define LINE\n#include \"res://shaders/wire.gdshaderinc\"\n"); _sp = Assets.Code("shader_type spatial;\n#include \"res://shaders/wire.gdshaderinc\"\n"); _ml = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_ml, _sl.GetRid()); _mp = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mp, _sp.GetRid());
            foreach (var c in _c.Values)
            {
                (c.Mm, c.Ii) = Mk(_far, _ml); (c.Mp, c.Ip) = Mk(_post, _mp); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.Ii, RenderingServer.ShadowCastingSetting.Off); (Rid, Rid) Mk(Rid mesh, Rid mat) { var m = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(m, mesh); RenderingServer.MultimeshAllocateData(m, c.L.Count, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); RenderingServer.MultimeshSetBuffer(m, c.B); var i = RenderingServer.InstanceCreate2(m, sc); RenderingServer.InstanceGeometrySetMaterialOverride(i, mat); float x = 0, y = 0, z = 0; foreach (int q in c.L) { var w = _d.WireSegs[q]; x = MathF.Max(x, MathF.Abs(w.X - c.C.X)); z = MathF.Max(z, MathF.Abs(w.Z - c.C.Z)); y = MathF.Max(y, MathF.Abs(_g.Bare(w.X, w.Z) - c.C.Y)); } RenderingServer.InstanceSetCustomAabb(i, new Aabb(c.C.X - x - 5, c.C.Y - y - 4, c.C.Z - z - 5, x * 2 + 10, y * 2 + 9, z * 2 + 10)); RenderingServer.InstanceSetVisible(i, false); return (m, i); }
            }
        }
        // 0 连倒刺都有 1 带蛇腹 2 只有直线 3 不画
        public void Frame(Stage s)
        {
            Snip(); var C = _g.Craters; for (; _nc < C.Count; _nc++) { var q = C[_nc]; foreach (var c in _c.Values) foreach (int i in c.L) { var w = _d.WireSegs[i]; if (MathF.Abs(w.X - q.X) < q.R * 1.8f + 3 && MathF.Abs(w.Z - q.Z) < q.R * 1.8f + 3) { c.Dirty = true; break; } } }
            float fd = s.Q.Detail / 2.3f * s.Fovk; RenderingServer.MaterialSetParam(_ml, "wire_fade", fd); foreach (var c in _c.Values)
            {
                if (c.Dirty) { c.Dirty = false; Fill(c); RenderingServer.MultimeshSetBuffer(c.Mm, c.B); RenderingServer.MultimeshSetBuffer(c.Mp, c.B); } float d = MathF.Max(0, c.C.DistanceTo(s.Eye) - CS * .6f); int m = d < 25 ? 0 : d < 300 * fd ? 1 : d < 520 * fd ? 2 : 3; if (m == c.Mode) continue; c.Mode = m; RenderingServer.InstanceSetVisible(c.Ii, m < 3); RenderingServer.InstanceSetVisible(c.Ip, m < 3); RenderingServer.MultimeshSetMesh(c.Mm, m == 0 ? _close : m == 1 ? _near : _far); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.Ip, m < 2 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off);
            }
        }
        public void Free() { foreach (var c in _c.Values) foreach (var r in new[] { c.Ii, c.Ip, c.Mm, c.Mp }) if (r.IsValid) RenderingServer.FreeRid(r); _c.Clear(); foreach (var r in new[] { _close, _near, _far, _post, _ml, _mp }) if (r.IsValid) RenderingServer.FreeRid(r); }
    }
}
