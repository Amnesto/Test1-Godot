using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 各种料：密度 kg/m³、悬空能撑多远（米）、断口的贴图和颜色、里面的颜色、碎块大小和长宽比、厚、空气阻力
    sealed class Stuff
    {
        public string K; public float Rho, Lim, Sz = 1, Ax = 1, Ay = 1, Th, Dr; public int Ck = -1; public Vector3 Cc, Ic; public bool Own, Fl, Gl; // Own 断口用自己的贴图；Fl 会烧；Gl 一碰就碎
        static readonly Dictionary<string, Stuff> _m = new()
        {
            ["brick"] = new() { Rho = 1800, Lim = 1.35f, Ck = 4, Cc = new(.33f, .145f, .09f), Ic = new(.36f, .31f, .25f) }, ["stone"] = new() { Rho = 2300, Lim = 1.2f, Ck = 0, Cc = new(.31f, .27f, .20f), Ic = new(.34f, .31f, .25f) }, ["clay"] = new() { Rho = 1500, Lim = 1.1f, Ck = 0, Cc = new(.25f, .185f, .12f), Ic = new(.30f, .235f, .16f), Sz = 1.05f },
            ["wood"] = new() { Rho = 600, Lim = 3.2f, Ck = 8, Cc = new(.32f, .235f, .14f), Ic = new(.15f, .115f, .08f), Ax = 2.3f, Ay = .55f, Th = .07f, Fl = true }, ["tile"] = new() { Rho = 1100, Lim = 2.4f, Ck = 8, Cc = new(.12f, .09f, .06f), Ic = new(.10f, .075f, .05f), Sz = 1.15f, Th = .13f }, ["thatch"] = new() { Rho = 160, Lim = 2.6f, Own = true, Sz = 1.15f, Th = .20f, Fl = true, Dr = 1 },
            ["glass"] = new() { Rho = 900, Lim = .7f, Ck = 8, Cc = new(.10f, .12f, .13f), Ic = new(.03f, .035f, .04f), Gl = true }, ["cloth"] = new() { Rho = 60, Lim = 5, Own = true, Sz = 1.6f, Th = .02f, Fl = true, Dr = 2 }, ["earth"] = new() { Rho = 1700, Lim = 1.2f, Ck = 0, Cc = new(.19f, .14f, .09f), Ic = new(.17f, .125f, .08f), Sz = 1.2f }, ["slab"] = new() { Rho = 900, Lim = 4.5f, Ck = 8, Cc = new(.26f, .20f, .13f), Ic = new(.2f, .16f, .11f), Fl = true },
        };
        static Stuff() { foreach (var (k, v) in _m) v.K = k; }
        public static bool Has(string k) => _m.ContainsKey(k); public static Stuff Of(string k) => _m[k]; public Stuff With(Vector3 cc, Vector3 ic) { var o = (Stuff)MemberwiseClone(); o.Cc = cc; o.Ic = ic; return o; }
        // 贴图层属于哪种料，顺序同 Skin.Keys；plaster 看房子自己的墙料
        public static readonly string[] OfKey = ["stone", "stone", "stone", "stone", "brick", null, "clay", "clay", "wood", "wood", "thatch", "thatch", "tile", "tile", "tile", "tile", "tile", "stone", "stone", "clay", "stone"];
    }

    // 一块碎块。F 是自己的三根轴，H 是半轴向量，R 外接半径，C0 完好时离地面的支撑代价
    sealed class Piece
    {
        public int Id; public Stuff M; public Vector3 F0, F1, F2, Lo = new(1e9f, 1e9f, 1e9f), Hi = new(-1e9f, -1e9f, -1e9f), A = new(1e9f, 1e9f, 1e9f), B = new(-1e9f, -1e9f, -1e9f), C, H0, H1, H2, Col, Of; public float R, Vol, Mass, Thin, Char, C0; public byte St; public sbyte Side = -1, Floor = -1; public short Panel = -1; public bool Roof, Beam, Anc, Colored, In; public readonly List<int> Nb = []; // St 0 立着 1 飞着 2 落定 3 没了；A B 房屋坐标的包围盒；In 屋里的东西
    }
    sealed class Job
    {
        public float X, Y, Z, C = 1, S; public string M = "stone"; public float T = .36f, Max = .82f; public bool Solid, Core, Heap, Grey; public int N = 460; public House H; public Fort Fo; public (float w, float d, float h)? Fl; public List<Bx> Inner; public Vector3 Wall; public float[] Gh; public float Gx, Gz, Gd; public int Gn;
        public Vector3 Loc(Vector3 p) { float x = p.X - X, z = p.Z - Z; return new Vector3(C * x - S * z, p.Y, S * x + C * z); }
        public Vector3 Wor(float x, float y, float z) => new(X + C * x + S * z, y, Z - S * x + C * z);
        public float Gy(float x, float z) { float a = Math.Clamp((x - Gx) / Gd, 0, Gn - 1.001f), b = Math.Clamp((z - Gz) / Gd, 0, Gn - 1.001f); int i = (int)a, j = (int)b; float u = a - i, v = b - j; return (Gh[j * Gn + i] * (1 - u) + Gh[j * Gn + i + 1] * u) * (1 - v) + (Gh[(j + 1) * Gn + i] * (1 - u) + Gh[(j + 1) * Gn + i + 1] * u) * v; }
    }

    // 把一座房子的多边形切成一块块带厚度的碎块，再算好谁挨着谁、谁靠谁撑着。只有计算，在后台跑
    sealed class Shards
    {
        public readonly List<Piece> P = [null]; public readonly List<Vtx> V = []; public readonly List<int> I = []; public float S; readonly Job _o; readonly Skin _sk; const int MX = 40;
        public Shards(List<Poly> G, Job o, Skin sk) { _o = o; _sk = sk; Cut(G); Graph(); Mesh = Geo.Mesh(V, I, out Box); V.Clear(); I.Clear(); } public Rid Mesh; public Aabb Box; // 网格也在后台压好，几十万个顶点放主线程会卡一下

        Piece New(Stuff m, Vector3 a, Vector3 b, Vector3 c) { var p = new Piece { Id = P.Count, M = m, F0 = a, F1 = b, F2 = c }; P.Add(p); return p; }
        byte Lay(int k, bool snow = false) => (byte)((k < 0 ? Skin.None : _sk.Layer[k]) | (snow ? 32 : 0));
        void Put(Piece p, ReadOnlySpan<PV> v, Vector3 n, byte lay, byte ro)
        {
            int o = V.Count; ushort id = (ushort)(p?.Id ?? 0); sbyte fl = p != null && (p.M.Fl || p.Roof) ? (sbyte)127 : (sbyte)0; foreach (ref readonly var q in v) { V.Add(new Vtx { P = q.P, N = n, U = q.U, C = (uint)q.C.X | (uint)q.C.Y << 8 | (uint)q.C.Z << 16 | (uint)q.C.W << 24, L = lay, R = ro, Id = id, Tag = fl }); if (p != null) Grow(p, q.P); }
            if (p != null && !p.Colored) { p.Colored = true; var c = v[0].C / 255; p.Col = V3(c.X * c.X, c.Y * c.Y, c.Z * c.Z); } for (int i = 2; i < v.Length; i++) { I.Add(o); I.Add(o + i - 1); I.Add(o + i); }
        }
        void Grow(Piece p, Vector3 v) { var e = V3(p.F0.Dot(v), p.F1.Dot(v), p.F2.Dot(v)); p.Lo = p.Lo.Min(e); p.Hi = p.Hi.Max(e); var l = _o.Loc(v); p.A = p.A.Min(l); p.B = p.B.Max(l); }
        // 新露出来的面：平着贴图
        void Raw(Piece p, ReadOnlySpan<PV> v, Vector3 n, int k, Vector3 col, float ao, (byte lay, Vector4 c)? own = null, byte ro = 235)
        {
            Span<PV> o = stackalloc PV[v.Length]; if (own is { } w) { for (int i = 0; i < v.Length; i++) o[i] = new PV { P = v[i].P, U = v[i].U + new Vector2((v[i].P.Y - v[0].P.Y) * .4f, 0), C = new Vector4(w.c.X, w.c.Y, w.c.Z, ao * 255) }; Put(p, o, n, w.lay, ro); return; }
            var t = MathF.Abs(n.Y) > .9f ? Vector3.Right : V3(n.Z, 0, -n.X).Normalized(); var b = n.Cross(t); float s = 1 / (k < 0 ? 1 : Skin.Sc[k]); static float Q(float x) => MathF.Min(255, MathF.Sqrt(MathF.Max(0, x)) * 255); var c = new Vector4(Q(col.X), Q(col.Y), Q(col.Z), ao * 255);
            for (int i = 0; i < v.Length; i++) o[i] = new PV { P = v[i].P, U = new Vector2(v[i].P.Dot(t) * s, -v[i].P.Dot(b) * s), C = c }; Put(p, o, n, Lay(k), ro);
        }
        const byte In = 236; // 粗糙度写成 236 的面是屋里的，天光照不进来
        // 一片往里加厚：正面、背面、四边的断口。断口往里收一厘米，完好的时候看不出缝
        void Slab(Piece p, ReadOnlySpan<PV> F, Vector3 n, float t, Stuff m, byte lay, byte ro, bool wall)
        {
            int c = F.Length; (byte, Vector4)? own = m.Own ? ((byte)(lay & 31), F[0].C * .8f) : null; Span<PV> B = stackalloc PV[c], K = stackalloc PV[c]; for (int i = 0; i < c; i++) { B[i] = F[i]; B[i].P -= n * t; } Put(p, F, n, lay, ro); K.Clear(); for (int i = 0; i < c; i++) K[i] = B[c - 1 - i];
            byte bk = _o.H != null && !_o.Solid ? In : (byte)235; if (wall && _o.Wall != Vector3.Zero) Raw(p, K, -n, 5, _o.Wall, .9f, null, bk); else Raw(p, K, -n, m.Ck, m.Ic, .75f, own, bk);
            var ce = Vector3.Zero; foreach (ref readonly var q in F) ce += q.P; ce /= c; for (int i = 0; i < c; i++) { K[i] = F[i]; var d = ce - F[i].P; K[i].P += d * MathF.Min(.4f, .014f / MathF.Max(.001f, d.Length())) - n * .004f; }
            Span<PV> e = stackalloc PV[4]; for (int i = 0; i < c; i++) { int j = (i + 1) % c; var a = K[j].P - K[i].P; if (a.LengthSquared() < 1e-6f) continue; e[0] = K[i]; e[1] = B[i]; e[2] = B[j]; e[3] = K[j]; Raw(p, e, a.Normalized().Cross(n), m.Ck, m.Cc, .8f, own); }
        }

        // 留下 n·x<=d 的那半边
        static int Clip(ReadOnlySpan<PV> P, Span<PV> O, Vector3 n, float d)
        {
            int c = 0; if (P.Length < 3) return 0; ref readonly var p = ref P[^1]; float s0 = n.Dot(p.P) - d; for (int i = 0; i < P.Length; i++) { ref readonly var q = ref P[i]; float s = n.Dot(q.P) - d; if ((s <= 0) != (s0 <= 0)) { float t = s0 / (s0 - s); O[c++] = new PV { P = p.P.Lerp(q.P, t), U = p.U.Lerp(q.U, t), C = p.C.Lerp(q.C, t) }; } if (s <= 0) O[c++] = q; p = ref q; s0 = s; }
            return c > 2 ? c : 0;
        }
        static int Clip(ReadOnlySpan<PV> P, Span<PV> O, Vector3 n, float d, List<Vector3> cut)
        {
            int c = 0; if (P.Length < 3) return 0; ref readonly var p = ref P[^1]; float s0 = n.Dot(p.P) - d; for (int i = 0; i < P.Length; i++) { ref readonly var q = ref P[i]; float s = n.Dot(q.P) - d; if ((s <= 0) != (s0 <= 0)) { float t = s0 / (s0 - s); O[c] = new PV { P = p.P.Lerp(q.P, t), U = p.U.Lerp(q.U, t), C = p.C.Lerp(q.C, t) }; cut.Add(O[c++].P); } if (s <= 0) O[c++] = q; p = ref q; s0 = s; }
            return c > 2 ? c : 0;
        }

        // 求法线、面内两根轴、范围、面积。太小的返回假
        public static bool Prep(Poly g, float c, float s)
        {
            var V = g.V; var n = Vector3.Zero; for (int i = 2; i < V.Length; i++) n += (V[i - 1].P - V[0].P).Cross(V[i].P - V[0].P); g.A = n.Length() / 2; if (g.A < 1e-5f) return false; n = n.Normalized(); g.N = n; float k = c * n.X - s * n.Z; var t = MathF.Abs(n.Y) > .97f ? V3(c - n.X * k, -n.Y * k, -s - n.Z * k).Normalized() : V3(n.Z, 0, -n.X).Normalized(); var b = n.Cross(t); g.T = t; g.B = b;
            g.U0 = g.V0 = 1e9f; g.U1 = g.V1 = -1e9f; foreach (var q in V) { float u = q.P.Dot(t), v = q.P.Dot(b); g.U0 = MathF.Min(g.U0, u); g.U1 = MathF.Max(g.U1, u); g.V0 = MathF.Min(g.V0, v); g.V1 = MathF.Max(g.V1, v); } g.D = n.Dot(V[0].P); return true;
        }

        // 墙上的门窗挖成真的洞：凸多边形减矩形，剩下至多四块还是凸的。返回假表示这面墙上没有洞
        public static List<PV[]> Holes(Poly g, Job o)
        {
            if (o.H?.Ops == null || o.H.Ops.Length == 0 || o.Solid || MathF.Abs(g.N.Y) > .2f || g.K < 0) return null; var ln = V3(o.C * g.N.X - o.S * g.N.Z, 0, o.S * g.N.X + o.C * g.N.Z); int s = MathF.Abs(ln.Z) > .97f ? ln.Z > 0 ? 0 : 2 : MathF.Abs(ln.X) > .97f ? ln.X > 0 ? 1 : 3 : -1; if (s < 0) return null;
            var lp = o.Loc(g.V[0].P); float off = (s == 0 ? lp.Z : s == 2 ? -lp.Z : s == 1 ? lp.X : -lp.X) - ((s & 1) == 0 ? o.H.D : o.H.W) / 2; if (off < -.45f || off > .3f) return null; var ax = (s & 1) == 0 ? V3(o.C, 0, -o.S) : V3(o.S, 0, o.C); float a0 = ax.X * o.X + ax.Z * o.Z; List<PV[]> L = null; Span<PV> A = stackalloc PV[MX], B = stackalloc PV[MX], C = stackalloc PV[MX];
            foreach (var h in o.H.Ops)
            {
                if (h.Side != s) continue; float u0 = a0 + h.U - h.W / 2, u1 = u0 + h.W, y0 = o.H.By + h.Y, y1 = y0 + h.H; var R = new List<PV[]>(); bool hit = false;
                foreach (var P in L ?? [g.V])
                {
                    float lu = 1e9f, hu = -1e9f, ly = 1e9f, hy = -1e9f; foreach (var q in P) { float u = ax.Dot(q.P); lu = MathF.Min(lu, u); hu = MathF.Max(hu, u); ly = MathF.Min(ly, q.P.Y); hy = MathF.Max(hy, q.P.Y); } if (hu <= u0 + .01f || lu >= u1 - .01f || hy <= y0 + .01f || ly >= y1 - .01f || P.Length > MX - 8) { R.Add(P); continue; }
                    hit = true; int c = Clip(P, A, ax, u0); if (c > 0) R.Add(A[..c].ToArray()); c = Clip(P, A, -ax, -u1); if (c > 0) R.Add(A[..c].ToArray()); c = Clip(P, A, -ax, -u0); int e = Clip(A[..c], B, ax, u1); if (e == 0) continue; c = Clip(B[..e], C, Vector3.Up, y0); if (c > 0) R.Add(C[..c].ToArray()); c = Clip(B[..e], C, Vector3.Down, -y1); if (c > 0) R.Add(C[..c].ToArray());
                }
                if (hit) L = R;
            }
            return L;
        }

        sealed class Lump { public List<(PV[] v, byte lay, byte ro, Vector3 n)> L = []; public Vector3 C, A, B, F0, F1, F2; public string Cl; public bool Glass; }

        void Cut(List<Poly> G)
        {
            var o = _o; var big = new List<Poly>(); var hp = new List<Poly>(); var sm = new List<Poly>(); float A = 0, A2 = 0; int seed = (int)MathF.Abs(o.X * 7 + o.Z * 13) % 97; string own = o.M == "frame" ? "clay" : Stuff.Has(o.M) ? o.M : "brick";
            foreach (var g in G)
            {
                if (!Prep(g, o.C, o.S)) continue; if (o.Heap && Town.Slope(g)) { Put(null, g.V, g.Sm, Lay(Skin.K("stony"), true), g.R); hp.Add(g); continue; } g.Cl = g.K < 0 ? null : Stuff.OfKey[g.K] ?? own; float eL = 0; for (int i = 0; i < g.V.Length; i++) eL = MathF.Max(eL, g.V[i].P.DistanceTo(g.V[(i + 1) % g.V.Length].P)); if (g.A / eL < .40f || g.A < .35f || g.Cl == null) { sm.Add(g); continue; }
                bool flat = g.N.Y > .9f; if (flat) foreach (var p in g.V) if (p.P.Y >= o.Y + .4f) { flat = false; break; } if (flat) { Put(null, g.V, g.Sm, Lay(g.K, g.Snow), g.R); continue; } big.Add(g); // 贴地的铺地、院子不碎
            }
            if (hp.Count > 0) { var q = new Geo(_sk) { Id = 0 }; Town.Strew(q, hp, seed, true); int b = V.Count; V.AddRange(q.V); foreach (int i in q.I) I.Add(b + i); }
            // 屋顶的底面丢掉：碎块自己有背面
            var top = big.FindAll(g => g.N.Y > .25f); big.RemoveAll(g => { if (g.N.Y > -.3f) return false; float y = -1e9f; foreach (var p in g.V) y = MathF.Max(y, p.P.Y); foreach (var q in top) { if (q.N.Dot(g.N) < -.96f && MathF.Abs(q.D + g.D) < .7f) return true; if (q.N.Y < .98f && q.A > 3) { bool hi = false, ne = false; foreach (var p in q.V) { hi |= p.P.Y > y + .3f; ne |= MathF.Abs(p.P.Y - y) < .6f; } if (hi && ne) return true; } } return false; });
            foreach (var g in big) { float z = Stuff.Of(g.Cl).Sz; A += g.A / (z * z); A2 += g.A; } S = Math.Clamp(MathF.Sqrt(A / o.N), .46f, o.Max); var pl = new List<(Vector3 n, float d, string cl)>(); var cells = new Dictionary<(int, int, int), Piece>(); PV[] a0 = new PV[MX], a1 = new PV[MX];
            foreach (var g in big)
            {
                var m = Stuff.Of(g.Cl); if (g.Cl == "brick" && g.K == 4) { var c = g.V[0].C / 255; var q = V3(c.X * c.X, c.Y * c.Y, c.Z * c.Z); if (q.X <= q.Z * 1.5f) m = m.With(q * 1.05f, q * .9f); } else if (g.Cl == "brick" && o.Grey) m = m.With(V3(.17f, .172f, .17f), V3(.24f, .225f, .195f)); /* 抹了灰的青砖墙，断口露青砖 */ // 灰砖断开还是灰的
                float su = S * m.Sz * m.Ax, sv = S * m.Sz * m.Ay; int qi = pl.FindIndex(p => p.cl == g.Cl && p.n.Dot(g.N) > .995f && MathF.Abs(p.d - g.D) < .05f); if (qi < 0) { qi = pl.Count; pl.Add((g.N, g.D, g.Cl)); } bool rf = g.N.Y > .25f; float th = MathF.Min(rf && !m.Own ? m.Th > 0 ? m.Th : .16f : m.Th > 0 ? m.Th : Math.Clamp(o.T, .10f, .55f), .55f); if (o.H?.Top is { } tp) { bool up = true; foreach (var q in g.V) up &= q.P.Y > o.H.By + tp.Y(o.C * (q.P.X - o.X) - o.S * (q.P.Z - o.Z)) - .06f; if (up && MathF.Abs(g.N.Y) < .5f) th = MathF.Min(th, .24f); } byte lay = Lay(g.K, g.Snow); // 垛墙才半米厚，里外两层皮各占一半
                if (o.Solid && !o.Core && !rf) { var b = new PV[g.V.Length]; for (int i = 0; i < b.Length; i++) { b[i] = g.V[i]; b[i].P -= g.N * th * .94f; } Raw(null, b, g.N, m.Ck < 0 ? 0 : m.Ck, m.Cc * .8f, .7f); } // 实心墙：掉的是面上一层，后头还是土石
                Vector2 Cen(int i, int j) => new(i + ((j & 1) != 0 ? .5f : 0) + .5f + (H2(i, j, qi + seed) - .5f) * .8f, j + .5f + (H2(j, i, qi * 3 + seed + 5) - .5f) * .8f); var parts = Holes(g, o); int side = -1; if (MathF.Abs(g.N.Y) < .3f) { float lx = o.C * g.N.X - o.S * g.N.Z, lz = o.S * g.N.X + o.C * g.N.Z; side = MathF.Abs(lz) > MathF.Abs(lx) ? lz > 0 ? 0 : 2 : lx > 0 ? 1 : 3; }
                int i0 = (int)MathF.Floor(g.U0 / su) - 1, i1 = (int)MathF.Ceiling(g.U1 / su) + 1, j0 = (int)MathF.Floor(g.V0 / sv) - 1, j1 = (int)MathF.Ceiling(g.V1 / sv) + 1;
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                    {
                        var a = Cen(i, j); if (a.X * su < g.U0 - su * 1.3f || a.X * su > g.U1 + su * 1.3f || a.Y * sv < g.V0 - sv * 1.3f || a.Y * sv > g.V1 + sv * 1.3f) continue; Piece p = null;
                        for (int w = 0; w < (parts?.Count ?? 1); w++)
                        {
                            var src = parts == null ? g.V : parts[w]; if (src.Length > MX - 16) continue; src.CopyTo(a0, 0); int c = src.Length;
                            for (int y = -1; y <= 1 && c > 0; y++) for (int x = -2; x <= 2 && c > 0; x++) { if (x == 0 && y == 0) continue; var e = Cen(i + x, j + y); var d = e - a; if (d.LengthSquared() > 5) continue; c = Clip(a0.AsSpan(0, c), a1, g.T * (d.X / su) + g.B * (d.Y / sv), (e.X + a.X) / 2 * d.X + (e.Y + a.Y) / 2 * d.Y); (a0, a1) = (a1, a0); }
                            if (c == 0) continue; if (p == null && !cells.TryGetValue((qi, i, j), out p)) { cells[(qi, i, j)] = p = New(m, g.T, g.B, g.N); p.Roof = rf; p.Side = (sbyte)side; } Slab(p, a0.AsSpan(0, c), g.N, th, m, lay, g.R, !rf && side >= 0);
                        }
                    }
            }
            if ((!o.Solid || o.Core) && !o.Heap)
            {
                int n = 0; foreach (var g in big) // 椽子：瓦掀掉以后剩的骨架
                {
                    if (!(g.N.Y > .25f && g.N.Y < .97f) || g.A < 3 || g.Cl == "cloth") continue; float st = MathF.Max(1.1f, A2 / 260), th = (Stuff.Of(g.Cl).Th > 0 ? Stuff.Of(g.Cl).Th : .16f) + .06f;
                    for (float u = g.U0 + .35f; u < g.U1 - .1f && n < 110; u += st) { float a = 1e9f, b = -1e9f; for (int i = 0; i < g.V.Length; i++) { var p = g.V[i].P; var q = g.V[(i + 1) % g.V.Length].P; float s = p.Dot(g.T) - u, e = q.Dot(g.T) - u; if ((s < 0) == (e < 0)) continue; float pv = p.Dot(g.B), y = pv + (q.Dot(g.B) - pv) * s / (s - e); a = MathF.Min(a, y); b = MathF.Max(b, y); } if (b - a < .8f) continue; Vector3 W(float v) => g.T * u + g.B * v + g.N * (g.D - th); Raft(W(a + .1f), W(b - .05f), .09f, .13f); n++; }
                }
                if (o.Inner != null) foreach (ref readonly var b in CollectionsMarshal.AsSpan(o.Inner)) Inner(b);
                else if (o.Fl is { } f)
                {
                    var (w, d, h) = f; float y = o.Y + .06f; PV Q(float x, float z) => new() { P = o.Wor(x, y, z) }; Raw(null, [Q(-w / 2 + .1f, d / 2 - .1f), Q(w / 2 - .1f, d / 2 - .1f), Q(w / 2 - .1f, -d / 2 + .1f), Q(-w / 2 + .1f, -d / 2 + .1f)], Vector3.Up, 0, V3(.13f, .10f, .07f), .9f, null, In);
                    int m = Math.Max(2, (int)MathF.Round(w / 2.4f)); for (int i = 1; i < m; i++) { float x = -w / 2 + w * i / m, yy = o.Y + h - .12f; if (Span(big, x, yy, d, out float z0, out float z1) && z1 - z0 > 1) Raft(o.Wor(x, yy, z0), o.Wor(x, yy, z1), .15f, .19f); }
                }
            }
            Small(sm);
        }
        // 梁架在两面墙（或屋面）之间：顺着梁的方向打一条线，碰不到两边的面就没有这根梁
        bool Span(List<Poly> big, float x, float y, float d, out float z0, out float z1)
        {
            var o = _o; var P0 = o.Wor(x, y, 0); var dz = V3(o.S, 0, o.C); float a = 1e9f, b = -1e9f; foreach (var g in big) { float k = g.N.Dot(dz); if (MathF.Abs(k) < .08f) continue; float s = (g.D - g.N.Dot(P0)) / k; if (MathF.Abs(s) > d * .75f + 1 || s > a && s < b) continue; var H = P0 + dz * s; float hu = H.Dot(g.T), hv = H.Dot(g.B); bool c = false; for (int i = 0, j = g.V.Length - 1; i < g.V.Length; j = i++) { float ui = g.V[i].P.Dot(g.T) - hu, vi = g.V[i].P.Dot(g.B) - hv, uj = g.V[j].P.Dot(g.T) - hu, vj = g.V[j].P.Dot(g.B) - hv; if ((vi > 0) != (vj > 0) && 0 < (uj - ui) * -vi / (vj - vi) + ui) c = !c; } if (c) { a = MathF.Min(a, s); b = MathF.Max(b, s); } }
            z0 = MathF.Max(a, -d / 2) + .15f; z1 = MathF.Min(b, d / 2) - .15f; return b - a > 1.2f;
        }
        void Raft(Vector3 p, Vector3 q, float w, float h)
        {
            var d = q - p; float l = d.Length(); if (l < .3f) return; var f = d / l; var r = (MathF.Abs(f.Y) > .95f ? f.Cross(Vector3.Back) : V3(f.Z, 0, -f.X)).Normalized(); var u = f.Cross(r); int n = Math.Max(1, (int)MathF.Round(l / 2.3f)); Span<PV> e = stackalloc PV[4]; Span<Vector2> S = [new(1, -1), new(1, 1), new(-1, 1), new(-1, -1)];
            for (int i = 0; i < n; i++)
            {
                var a = p + d * ((float)i / n); var b = p + d * ((i + 1f) / n); var P = New(Stuff.Of("wood"), f, r, u); P.Roof = P.Beam = true; PV C(Vector3 o, Vector2 s) => new() { P = o + r * (s.X * w / 2) + u * (s.Y * h / 2) };
                for (int k = 0; k < 4; k++) { var s = S[k]; var t = S[(k + 1) & 3]; e[0] = C(a, s); e[1] = C(a, t); e[2] = C(b, t); e[3] = C(b, s); Raw(P, e, (r * (s.X + t.X) + u * (s.Y + t.Y)).Normalized(), 8, V3(.13f, .095f, .06f), .7f); }
                for (int k = 0; k < 4; k++) e[k] = C(b, S[k]); Raw(P, e, f, 8, V3(.3f, .22f, .13f), .8f); for (int k = 0; k < 4; k++) e[k] = C(a, S[3 - k]); Raw(P, e, -f, 8, V3(.3f, .22f, .13f), .8f);
            }
        }
        // 屋里的一件方块料（楼板、隔墙、楼梯、家具）
        void Inner(Bx b)
        {
            var o = _o; if (b.Kind == BxK.Ground) { PV Q(float x, float z) => new() { P = o.Wor(b.C.X + x * b.H.X, b.C.Y + b.H.Y, b.C.Z + z * b.H.Z) }; Raw(null, [Q(-1, 1), Q(1, 1), Q(1, -1), Q(-1, -1)], Vector3.Up, b.Kt, b.Ct, .92f, null, In); return; }
            int nx = 1, ny = 1, nz = 1; float cut = b.Kind == BxK.Floor ? 1.9f : b.Kind == BxK.Wall ? 1.25f : 99; if (b.Kind is BxK.Floor or BxK.Wall) { nx = Math.Max(1, (int)MathF.Round(b.H.X * 2 / cut)); ny = b.Kind == BxK.Wall ? Math.Max(1, (int)MathF.Round(b.H.Y * 2 / cut)) : 1; nz = Math.Max(1, (int)MathF.Round(b.H.Z * 2 / cut)); }
            var bs = b.Yaw == 0 && b.Pitch == 0 ? Basis.Identity : new Basis(Vector3.Up, b.Yaw) * new Basis(Vector3.Right, b.Pitch); var W = new Basis(V3(o.C, 0, -o.S), Vector3.Up, V3(o.S, 0, o.C)) * bs; var h = V3(b.H.X / nx, b.H.Y / ny, b.H.Z / nz); Span<PV> e = stackalloc PV[4]; var st = Stuff.Of(b.M);
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                    {
                        var c = b.C + bs * V3(-b.H.X + h.X * (2 * x + 1), -b.H.Y + h.Y * (2 * y + 1), -b.H.Z + h.Z * (2 * z + 1)); var w0 = o.Wor(c.X, c.Y, c.Z); var p = New(st, W.Column0, W.Column1, W.Column2); p.In = true; p.Floor = b.Kind == BxK.Floor ? (sbyte)b.F : (sbyte)-1; p.Beam = b.Kind is BxK.Stair or BxK.Furn;
                        for (int k = 0; k < 6; k++)
                        {
                            int ax = k >> 1; float sg = (k & 1) == 0 ? 1 : -1; var n = ax == 0 ? W.Column0 : ax == 1 ? W.Column1 : W.Column2; var t = ax == 0 ? W.Column2 : W.Column0; var u = ax == 1 ? W.Column2 : W.Column1; float hn = ax == 0 ? h.X : ax == 1 ? h.Y : h.Z, ht = ax == 0 ? h.Z : h.X, hu = ax == 1 ? h.Z : h.Y; var m = w0 + n * (hn * sg);
                            // 让四点从外面看是逆时针
                            var s1 = t * ht; var s2 = u * hu; if (s1.Cross(s2).Dot(n) * sg < 0) s2 = -s2; e[0] = new PV { P = m - s1 - s2 }; e[1] = new PV { P = m + s1 - s2 }; e[2] = new PV { P = m + s1 + s2 }; e[3] = new PV { P = m - s1 + s2 };
                            bool rim = b.Kind is BxK.Floor or BxK.Wall && (ax == 0 && (sg > 0 ? x < nx - 1 : x > 0) || ax == 2 && (sg > 0 ? z < nz - 1 : z > 0) || ax == 1 && (sg > 0 ? y < ny - 1 : y > 0)); // 切开的断面，平时看不见
                            if (rim) Raw(p, e, n * sg, st.Ck, st.Cc, .8f); else Raw(p, e, n * sg, ax == 1 ? sg > 0 ? b.Kt : b.Kb : b.Ks, ax == 1 ? sg > 0 ? b.Ct : b.Cb : b.Cs, .92f, null, In);
                        }
                    }
        }

        // ---- 小件：窗框、门、梁柱、木桩。连着的面归成一件 ----
        static (int, int, int) Q(Vector3 v, float s, float o = .5f) => ((int)MathF.Floor(v.X * s + o), (int)MathF.Floor(v.Y * s + o), (int)MathF.Floor(v.Z * s + o));
        static int Find(int[] a, int i) { while (a[i] != i) i = a[i] = a[a[i]]; return i; }
        struct Sp { public Vector3 Ax, C, F1, F2; public float Lo, Hi, R; public readonly float L => Hi - Lo; }
        // 一组面的长轴、长度、粗细
        static Sp Axis(List<(PV[] v, byte lay, byte ro, Vector3 n, bool cap)> g)
        {
            var s = new Sp { Ax = Vector3.Up, Lo = 1e9f, Hi = -1e9f }; float al = 0; int n = 0; foreach (var e in g) { if (!e.cap) for (int i = 0; i < e.v.Length; i++) { var d = e.v[(i + 1) % e.v.Length].P - e.v[i].P; float l = d.Length(); if (l > al) { al = l; s.Ax = d / l; } } foreach (var q in e.v) { s.C += q.P; n++; } } s.C /= n;
            foreach (var e in g) foreach (var q in e.v) { float t = s.Ax.Dot(q.P); s.Lo = MathF.Min(s.Lo, t); s.Hi = MathF.Max(s.Hi, t); var d = q.P - s.C; s.R = MathF.Max(s.R, (d - s.Ax * d.Dot(s.Ax)).Length()); } s.F1 = (MathF.Abs(s.Ax.Y) > .9f ? s.Ax.Cross(Vector3.Back) : Vector3.Up.Cross(s.Ax)).Normalized(); s.F2 = s.Ax.Cross(s.F1); return s;
        }
        List<List<(PV[] v, byte lay, byte ro, Vector3 n, bool cap)>> Link(List<(PV[] v, byte lay, byte ro, Vector3 n, bool cap)> ps)
        {
            var pa = new int[ps.Count]; for (int i = 0; i < pa.Length; i++) pa[i] = i; var H = new Dictionary<(int, int, int, int), int>(); for (int i = 0; i < ps.Count; i++) foreach (var v in ps[i].v) for (int r = 0; r < 2; r++) { var (x, y, z) = Q(v.P, 100, r == 0 ? .5f : 0); if (H.TryGetValue((r, x, y, z), out int o)) pa[Find(pa, i)] = Find(pa, o); else H[(r, x, y, z)] = i; }
            var R = new Dictionary<int, List<(PV[], byte, byte, Vector3, bool)>>(); for (int i = 0; i < ps.Count; i++) { int r = Find(pa, i); if (!R.TryGetValue(r, out var l)) R[r] = l = []; l.Add(ps[i]); } return [.. R.Values];
        }
        // 长料一刀一刀锯成一米来长的段，断口露出新木头
        void Saw(List<(PV[] v, byte lay, byte ro, Vector3 n, bool cap)> ps, string cl, float T, int dep)
        {
            var s = Axis(ps); if (dep > 7 || s.L <= T && s.R <= T * .8f) { var p = New(Stuff.Of(cl), s.Ax, s.F1, s.F2); p.Beam = true; foreach (var e in ps) if (e.cap) Raw(p, e.v, e.n, 8, V3(.36f, .27f, .16f), .9f); else Put(p, e.v, e.n, e.lay, e.ro); return; }
            var ax = s.Ax; float lo = s.Lo, L = s.L; if (L < s.R * 1.3f) { float l = 0; var a = Vector3.Zero; foreach (var e in ps) foreach (var v in e.v) { var d0 = v.P - s.C; var q = d0 - s.Ax * d0.Dot(s.Ax); float m0 = q.Length(); if (m0 > l) { l = m0; a = q / m0; } } ax = a; float hi = -1e9f; lo = 1e9f; foreach (var e in ps) foreach (var v in e.v) { float q = ax.Dot(v.P); lo = MathF.Min(lo, q); hi = MathF.Max(hi, q); } L = hi - lo; } // 横里更宽：换个方向锯
            int m = Math.Max(2, (int)MathF.Round(L / T * 1.15f)); float d = lo + L * ((m >> 1) + (H2(dep, MathF.Round(s.C.X * 9), 7) - .5f) * .4f) / m; var buf = new PV[MX]; var cut = new List<Vector3>();
            for (int sd = 1; sd >= -1; sd -= 2)
            {
                var n = ax * sd; var A = new List<(PV[], byte, byte, Vector3, bool)>(); cut.Clear(); foreach (var e in ps) { if (e.v.Length > MX - 2) continue; int c = Clip(e.v, buf, n, d * sd, cut); if (c > 0) A.Add((buf.AsSpan(0, c).ToArray(), e.lay, e.ro, e.n, e.cap)); }
                foreach (var g in Link(A))
                {
                    var C = new List<Vector3>(); foreach (var q in g) foreach (var v in q.v) if (MathF.Abs(n.Dot(v.P) - d * sd) < .002f) C.Add(v.P);
                    if (C.Count > 2) { var c = Vector3.Zero; foreach (var v in C) c += v; c /= C.Count; float r = 0; foreach (var v in C) r = MathF.Max(r, v.DistanceTo(c)); if (r < .45f) { var t = (MathF.Abs(ax.Y) > .9f ? ax.Cross(Vector3.Back) : Vector3.Up.Cross(ax)).Normalized(); var b = n.Cross(t); C.Sort((x, y) => MathF.Atan2(b.Dot(x - c), t.Dot(x - c)).CompareTo(MathF.Atan2(b.Dot(y - c), t.Dot(y - c)))); var K = new List<PV>(); foreach (var v in C) if (K.Count == 0 || K[^1].P.DistanceTo(v) > .01f) K.Add(new PV { P = v }); if (K.Count > 2) g.Add((K.ToArray(), g[0].lay, g[0].ro, n, true)); } }
                    Saw(g, cl, T, dep + 1);
                }
            }
        }
        void Small(List<Poly> sm)
        {
            var pa = new int[sm.Count]; for (int i = 0; i < pa.Length; i++) pa[i] = i; var H = new Dictionary<(int, int, int), int>(); for (int i = 0; i < sm.Count; i++) foreach (var v in sm[i].V) { var k = Q(v.P, 200); if (H.TryGetValue(k, out int o)) pa[Find(pa, i)] = Find(pa, o); else H[k] = i; }
            var R = new Dictionary<int, List<int>>(); for (int i = 0; i < sm.Count; i++) { int r = Find(pa, i); if (!R.TryGetValue(r, out var l)) R[r] = l = []; l.Add(i); } int nh = P.Count; for (int i = 1; i < nh; i++) { var p = P[i]; var m = (p.Lo + p.Hi) / 2; p.C = p.F0 * m.X + p.F1 * m.Y + p.F2 * m.Z; } var tiny = new List<Lump>();
            foreach (var g in R.Values)
            {
                var ps = new List<(PV[] v, byte lay, byte ro, Vector3 n, bool cap)>(); foreach (int i in g) { var q = sm[i]; ps.Add((q.V, Lay(q.K, q.Snow), q.R, q.Sm.Dot(q.N) > .3f ? q.Sm : q.N, false)); } var s = Axis(ps); var cl = sm[g[0]].Cl ?? "wood";
                if (s.L > 1.5f || s.R > .9f) { if (g.Count < 3) foreach (int i in g) { var q = sm[i]; var b = new PV[q.V.Length]; for (int k = 0; k < b.Length; k++) { b[k] = q.V[b.Length - 1 - k]; b[k].P -= q.N * .04f; } ps.Add((b, Lay(q.K), q.R, -q.N, false)); } Saw(ps, cl, MathF.Max(1.5f, MathF.Min(s.L, 26) / 12), s.R > 6 ? -3 : P.Count > 2600 ? 4 : 0) /* 围着整个院子一圈的压顶要多锯几刀，不然剩下拐角的大长条 */; continue; }
                var t = new Lump { C = s.C, F0 = s.Ax, F1 = s.F1, F2 = s.F2, Cl = cl, Glass = sm[g[0]].K < 0 && sm[g[0]].V[0].C.X < 70, A = V3(1e9f, 1e9f, 1e9f), B = V3(-1e9f, -1e9f, -1e9f) }; foreach (var e in ps) { t.L.Add((e.v, e.lay, e.ro, e.n)); foreach (var q in e.v) { t.A = t.A.Min(q.P); t.B = t.B.Max(q.P); } } tiny.Add(t);
            }
            // 玻璃单独一块，一碰就碎；窗框、窗扇、窗台挨在一起的合成一扇窗，整个掉
            var gr = new List<(List<Lump> L, Vector3 a, Vector3 b)>(); foreach (var t in tiny)
            {
                if (t.Glass) { var p = New(Stuff.Of("glass"), t.F0, t.F1, t.F2); p.Beam = true; foreach (var e in t.L) Put(p, e.v, e.n, e.lay, e.ro); continue; } int h = -1; var E = V3(.06f, .06f, .06f);
                for (int i = 0; i < gr.Count && h < 0; i++) { var q = gr[i]; var lo = t.A.Min(q.a); var hi = t.B.Max(q.b); if (t.A.X > q.b.X + .06f || t.A.Y > q.b.Y + .06f || t.A.Z > q.b.Z + .06f || t.B.X < q.a.X - .06f || t.B.Y < q.a.Y - .06f || t.B.Z < q.a.Z - .06f) continue; var z = hi - lo; if (MathF.Max(z.X, MathF.Max(z.Y, z.Z)) <= 2.3f) h = i; }
                if (h >= 0) { gr[h].L.Add(t); gr[h] = (gr[h].L, gr[h].a.Min(t.A), gr[h].b.Max(t.B)); } else gr.Add(([t], t.A, t.B));
            }
            foreach (var (L, a, b) in gr)
            {
                var c = (a + b) / 2; Piece h = null; if ((b - a).Length() < .75f) { float bd = 1e9f; for (int i = 1; i < nh; i++) { var p = P[i]; if (p.M.Gl || p.Beam && p.Roof || p.In) continue; float d = p.C.DistanceTo(c); if (d < .6f + .4f * S && d < bd) { bd = d; h = p; } } }
                if (h == null) { h = New(Stuff.Of(L[0].Cl), L[0].F0, L[0].F1, L[0].F2); h.Beam = true; } foreach (var t in L) foreach (var e in t.L) Put(h, e.v, e.n, e.lay, e.ro);
            }
        }

        // ---- 每块的重心、重量、邻居、离地面的支撑距离 ----
        void Graph()
        {
            const float E = .10f; var H = new Dictionary<(int, int, int), List<int>>(P.Count * 4);
            for (int i = 1; i < P.Count; i++)
            {
                var p = P[i]; if (p.Lo.X > 1e8f) { p.St = 3; p.R = p.Vol = p.Mass = 1; continue; } var m = (p.Lo + p.Hi) / 2; var e = ((p.Hi - p.Lo) / 2).Max(V3(.02f, .02f, .02f)); p.C = p.F0 * m.X + p.F1 * m.Y + p.F2 * m.Z; p.H0 = p.F0 * (e.X * .86f); p.H1 = p.F1 * (e.Y * .86f); p.H2 = p.F2 * (e.Z * .86f); p.R = e.Length(); p.Vol = 8 * e.X * e.Y * e.Z * (p.Beam ? .9f : .75f); p.Mass = MathF.Max(.5f, p.Vol * p.M.Rho); p.Thin = MathF.Min(e.X, MathF.Min(e.Y, e.Z)); p.Anc = p.A.Y < MathF.Max(_o.Y, _o.Gy(p.C.X, p.C.Z)) + .32f;
                for (int x = (int)MathF.Floor(p.A.X - E); x <= (int)MathF.Floor(p.B.X + E); x++) for (int y = (int)MathF.Floor(p.A.Y - E); y <= (int)MathF.Floor(p.B.Y + E); y++) for (int z = (int)MathF.Floor(p.A.Z - E); z <= (int)MathF.Floor(p.B.Z + E); z++)
                        {
                            if (!H.TryGetValue((x, y, z), out var l)) H[(x, y, z)] = l = []; foreach (int j in l) { var q = P[j]; if (p.A.X - E < q.B.X && q.A.X - E < p.B.X && p.A.Y - E < q.B.Y && q.A.Y - E < p.B.Y && p.A.Z - E < q.B.Z && q.A.Z - E < p.B.Z && !p.Nb.Contains(j)) { p.Nb.Add(j); q.Nb.Add(i); } } l.Add(i);
                        }
            }
            var D = new float[P.Count]; var hp = new Holder(); for (int k = 0; k < 40; k++)
            {
                hp.Run(P, D); var un = new List<int>(); for (int i = 1; i < P.Count; i++) if (P[i].St == 0 && D[i] > 1e8f) un.Add(i); if (un.Count == 0) break;
                int n = 0; foreach (int i in un) { int b = 0; float bd = 1e9f; var c = P[i].C; for (int j = 1; j < P.Count; j++) if (D[j] < 1e8f && P[j].St == 0) { var q = P[j].C - c; float d = MathF.Abs(q.X) + MathF.Abs(q.Y) + MathF.Abs(q.Z); if (d < bd) { bd = d; b = j; } } if (b > 0 && (n < 8 || bd < 1.2f)) { P[i].Nb.Add(b); P[b].Nb.Add(i); n++; } else if (b == 0) P[i].Anc = true; } // 本来就悬着的（出挑、檐口）：挂到最近的一块上
            }
            hp.Run(P, D); for (int i = 1; i < P.Count; i++) P[i].C0 = MathF.Min(D[i], 1e6f);
        }
    }

    // 从地面一路往上传：往上几乎不花力气，横着悬挑花力气，倒挂更费。D 是每块的代价，1e9 表示断了
    sealed class Holder
    {
        readonly PriorityQueue<int, float> _q = new(); bool[] _f = [];
        public void Run(List<Piece> P, float[] D)
        {
            int n = P.Count; if (_f.Length < n) _f = new bool[n]; else Array.Clear(_f, 0, n); Array.Fill(D, 1e9f, 0, n); _q.Clear(); for (int i = 1; i < n; i++) if (P[i].St == 0 && P[i].Anc) { D[i] = 0; _q.Enqueue(i, 0); }
            while (_q.TryDequeue(out int i, out _)) { if (_f[i]) continue; _f[i] = true; var a = P[i]; foreach (int j in a.Nb) { var b = P[j]; if (b.St != 0 || _f[j]) continue; var v = b.C - a.C; float d = D[i] + (MathF.Sqrt(v.X * v.X + v.Z * v.Z) + MathF.Max(0, -v.Y) * 1.4f) / b.M.Lim + .01f; if (d < D[j]) { D[j] = d; _q.Enqueue(j, d); } } }
        }
    }
}
