using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 桥。尺寸全从 LandData.Bridges 来，和士兵踩的桥面是同一个高度；路也从同一份数据穿过来，所以不会错开。
    // 石拱桥（欧洲的实心栏墙、中国的望柱栏板）、木排架桥、舟桥（木船、钢浮箱）、近现代的梁桥
    sealed class Spans
    {
        readonly Skin _skin; readonly LandData _d; readonly int _year; readonly string _zone; readonly List<Rid> _m = [], _i = []; readonly List<(Vector3 p, float r)> _at = []; Geo g; Bridge b; float lv;
        static readonly string[] Chinese = ["zh", "lo", "ct", "cs", "sh", "yn", "ko", "vn", "vh"];
        bool Cn => Array.IndexOf(Chinese, _zone) >= 0;
        public Spans(Skin skin, LandData d, string file) { _skin = skin; _d = d; (_year, _zone) = Locale.Of(file); }

        public void Build()
        {
            foreach (var q in _d.Bridges)
            {
                b = q; lv = _d.Level(q.X, q.Z); if (float.IsNaN(lv)) lv = MathF.Min(q.Y0, q.Y1) - 2; g = new Geo(_skin) { Snow = 32 }; g.At(V3(q.X, 0, q.Z), MathF.Atan2(q.Nx, q.Nz));
                if (q.K == "pont") Boats(); else if (q.K == "wood") Timber(); else if (_year >= 1950 || _year >= 1905 && q.W >= 9 && _zone != "de") Girder(); else Arches();
                if (!g.Empty) { _m.Add(g.Mesh()); _at.Add((V3(q.X, 0, q.Z), q.L + 8)); }
            }
            g = null;
        }
        public void Show(Rid sc, Rid mat) { foreach (var m in _m) { var i = RenderingServer.InstanceCreate2(m, sc); RenderingServer.InstanceGeometrySetMaterialOverride(i, mat); _i.Add(i); } }
        public void Free() { foreach (var r in _i) RenderingServer.FreeRid(r); foreach (var r in _m) RenderingServer.FreeRid(r); _i.Clear(); _m.Clear(); }

        // 桥面高度；两端外面顺着往下斜，埋进引道里
        float Y(float u) { float t = Math.Clamp((u / b.L + 1) / 2, 0, 1), q = 2 * t - 1, o = MathF.Max(0, MathF.Abs(u) - b.L); return b.Y0 + (b.Y1 - b.Y0) * t + b.Arch * (1 - q * q) - o * .12f; }
        float Bed(float x, float u) { float wx = b.X + b.Nz * x + b.Nx * u, wz = b.Z - b.Nx * x + b.Nz * u; return _d.Bare(wx, wz); }
        float Jit(float a, float c = 0) => H2(a * 1.7f + b.X, c * 2.3f + b.Z, 5);
        // 四边形：按 CCW 给
        void Q(string k, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 col, float ao = 1, bool turn = false) { Span<float> A = [ao, ao, ao, ao]; g.Face(k, [p0, p1, p2, p3], col, A, 0, 235, turn); }
        // 立柱：八棱，带一点上细下粗
        void Pile(string k, Vector3 a, Vector3 c, float r0, float r1, Vector3 col, int n = 7)
        {
            var d = (c - a).Normalized(); var r = (MathF.Abs(d.Y) > .9f ? Vector3.Right : d.Cross(Vector3.Up)).Normalized(); var s = r.Cross(d); byte ly = g.Lay(k); int ki = Skin.K(k ?? ""); float sc = 1 / (ki >= 0 ? Skin.Sc[ki] : 1), len = (c - a).Length() * sc; int o = g.V.Count; for (int i = 0; i <= n; i++) { float an = i * MathF.Tau / n; var m = r * MathF.Cos(an) + s * MathF.Sin(an); float w = i * MathF.Tau / n * r0 * sc; g.Add(a + m * r0, m, new Vector2(w, 0), Pk(col, .75f), ly); g.Add(c + m * r1, m, new Vector2(w, len), Pk(col, 1), ly); } for (int i = 0; i < n; i++) { g.Tri(o + i * 2, o + i * 2 + 1, o + i * 2 + 3); g.Tri(o + i * 2, o + i * 2 + 3, o + i * 2 + 2); }
            Span<Vector3> cap = stackalloc Vector3[n]; for (int i = 0; i < n; i++) { float an = -i * MathF.Tau / n; cap[i] = c + (r * MathF.Cos(an) + s * MathF.Sin(an)) * r1; } g.Face(k, cap, col * 1.15f);
        }
        // 沿桥的一条长料，截面 w×h，底面中心在 (x, Y(u)+dy)，跟着桥面起伏
        void Rail(string k, float x, float dy, float w, float h, Vector3 col, float from, float to, float step = 2, bool bot = true)
        {
            int n = Math.Max(1, (int)MathF.Round((to - from) / step)); for (int i = 0; i < n; i++)
            {
                float u0 = from + (to - from) * i / n, u1 = from + (to - from) * (i + 1) / n, y0 = Y(u0) + dy, y1 = Y(u1) + dy, a = x - w / 2, c = x + w / 2; Q(k, V3(a, y0 + h, u0), V3(a, y1 + h, u1), V3(c, y1 + h, u1), V3(c, y0 + h, u0), col, 1, true);
                Q(k, V3(c, y0, u0), V3(c, y0 + h, u0), V3(c, y1 + h, u1), V3(c, y1, u1), col, .9f, true); Q(k, V3(a, y1, u1), V3(a, y1 + h, u1), V3(a, y0 + h, u0), V3(a, y0, u0), col, .9f, true); if (bot) Q(k, V3(c, y0, u0), V3(c, y1, u1), V3(a, y1, u1), V3(a, y0, u0), col * .6f, .8f, true);
                if (i == 0) Q(k, V3(a, y0, u0), V3(a, y0 + h, u0), V3(c, y0 + h, u0), V3(c, y0, u0), col); if (i == n - 1) Q(k, V3(c, y1, u1), V3(c, y1 + h, u1), V3(a, y1 + h, u1), V3(a, y1, u1), col);
            }
        }
        // 桥台：从水边一直砌到桥头外面，两侧翼墙挡着引道的土
        void Abut(string k, Vector3 col, float inner, float half, float wing)
        {
            for (int e = -1; e <= 1; e += 2)
            {
                float u0 = e * inner, u1 = e * (b.L + .4f), lo = 1e9f; for (float x = -half; x <= half; x += half / 2) lo = MathF.Min(lo, MathF.Min(Bed(x, u0), Bed(x, u0 - e * 1.5f))); lo = MathF.Min(lo, lv) - 1.2f; float y0 = Y(u0) - .05f, y1 = Y(u1) - .05f;
                Vector3 P(float x, float y, float u) => V3(x, y, u); void Side(Vector3 a, Vector3 c, Vector3 d, Vector3 f) { if (e > 0) Q(k, a, c, d, f, col); else Q(k, f, d, c, a, col); }
                Side(P(half, lo, u0), P(-half, lo, u0), P(-half, y0, u0), P(half, y0, u0));                                      // 朝水的一面
                for (int s = -1; s <= 1; s += 2) { float x = s * half; Vector3 a = P(x, lo, u0), c = P(x, lo, u1), d = P(x, y1, u1), f = P(x, y0, u0); if (s * e > 0) Q(k, a, f, d, c, col, .95f); else Q(k, c, d, f, a, col, .95f); }
                for (int s = -1; s <= 1; s += 2) // 翼墙：往外斜着矮下去
                {
                    float x0 = s * half, x1 = s * (half + wing * .45f), v0 = e * (b.L - 1.2f), v1 = e * (b.L + wing), t = .5f * s, h0 = Y(v0) + .05f, h1 = MathF.Min(Bed(x1, v1) + .02f, h0), l0 = MathF.Min(lo, Bed(x0, v0) - 1), l1 = Bed(x1, v1) - 1; var a = P(x0, l0, v0); var c = P(x1, l1, v1); var d = P(x1, h1, v1); var f = P(x0, h0, v0); var o = V3(t, 0, 0);
                    if (s * e > 0) { Q(k, a + o, f + o, d + o, c + o, col); Q(k, f, d, d + o, f + o, col * .9f); } else { Q(k, c + o, d + o, f + o, a + o, col); Q(k, f + o, d + o, d, f, col * .9f); }
                }
            }
        }

        // ---------- 石拱桥 ----------
        void Arches()
        {
            bool cn = Cn; string k = cn ? "pale" : _zone is "gr" or "it" or "ib" or "le" ? "ashlar" : "rubble", road = "stony"; var col = cn ? V3(.35f, .325f, .28f) : _zone is "it" or "ib" ? V3(.44f, .37f, .27f) : V3(.33f, .30f, .255f); float hw = b.W / 2 + .62f, La = b.L - 2.6f, T = cn ? .55f : .75f;
            float clear = 0; for (float u = -b.L; u <= b.L; u += .5f) if (Bed(0, u) < lv + .1f) clear = MathF.Max(clear, MathF.Abs(u)); La = MathF.Min(La, MathF.Max(clear + 1.2f, b.L * .45f)); int n = Math.Clamp((int)MathF.Round(2 * La / (cn ? 11f : 8.5f)), 1, 9); if (cn && (n & 1) == 0) n++; float tp = n == 1 ? 0 : Math.Clamp(2 * La / n * .2f, 1.1f, 2.4f), sp = (2 * La - (n - 1) * tp) / n;
            Abut(k, col, La, hw, 3.2f); var ring = col * 1.18f; const int M = 14; float spring = lv + .25f;
            for (int i = 0; i < n; i++)
            {
                float c = -La + sp / 2 + i * (sp + tp), rise = MathF.Max(.7f, MathF.Min(Y(c - sp * .3f), MathF.Min(Y(c), Y(c + sp * .3f))) - T - spring); float A(float u) { float q = Math.Clamp((u - c) / (sp / 2), -1, 1); return spring + rise * MathF.Sqrt(MathF.Max(0, 1 - q * q)); }
                for (int j = 0; j < M; j++)
                {
                    float a0 = MathF.PI * j / M, a1 = MathF.PI * (j + 1) / M, u0 = c - MathF.Cos(a0) * sp / 2, u1 = c - MathF.Cos(a1) * sp / 2, y0 = A(u0), y1 = A(u1); // 拱腹
                    Q(k, V3(hw, y0, u0), V3(hw, y1, u1), V3(-hw, y1, u1), V3(-hw, y0, u0), col * .75f, .62f);
                    Q(k, V3(hw, y0, u0), V3(hw, Y(u0), u0), V3(hw, Y(u1), u1), V3(hw, y1, u1), col, .92f); Q(k, V3(-hw, y1, u1), V3(-hw, Y(u1), u1), V3(-hw, Y(u0), u0), V3(-hw, y0, u0), col, .92f);
                }
                int V = Math.Max(9, (int)(sp * 1.7f) | 1); float rt = cn ? .42f : .55f; for (int s = -1; s <= 1; s += 2) for (int j = 0; j < V; j++) // 拱圈石：一块块凸出墙面一点
                {
                    float a0 = MathF.PI * (j + .04f) / V, a1 = MathF.PI * (j + .96f) / V; var col2 = ring * (.86f + .28f * Jit(i * 31 + j, s)); Vector3 R(float a, float r, float x) { float cs = -MathF.Cos(a), sn = MathF.Sin(a); return V3(x, spring + sn * (rise + r), c + cs * (sp / 2 + r)); } float x0 = s * hw, x1 = s * (hw + .07f + (j == V / 2 ? .07f : 0)), r1 = j == V / 2 ? rt + .16f : rt; var p0 = R(a0, 0, x1); var p1 = R(a1, 0, x1); var p2 = R(a1, r1, x1); var p3 = R(a0, r1, x1); var q0 = R(a0, 0, x0); var q1 = R(a1, 0, x0); var q2 = R(a1, r1, x0); var q3 = R(a0, r1, x0);
                    if (s > 0) { Q(k, p0, p3, p2, p1, col2); Q(k, q3, q2, p2, p3, col2); Q(k, q0, p0, p1, q1, col2, .7f); Q(k, p3, p0, q0, q3, col2, .8f); Q(k, q2, q1, p1, p2, col2, .8f); } else { Q(k, p1, p2, p3, p0, col2); Q(k, p3, p2, q2, q3, col2); Q(k, q1, p1, p0, q0, col2, .7f); Q(k, q3, q0, p0, p3, col2, .8f); Q(k, p2, p1, q1, q2, col2, .8f); }
                }
                if (i == n - 1) break; float pu = c + sp / 2 + tp / 2, lo = Bed(0, pu) - 1.4f, top = spring + MathF.Min(rise * .55f, 1.3f); // 桥墩和分水尖
                g.Box(k, 0, lo, pu, hw * 2, spring - lo + .02f, tp, col, .8f, false, 0, 235, false); for (int s = -1; s <= 1; s += 2) { Q(k, V3(s * hw, spring, pu - tp / 2), V3(s * hw, Y(pu - tp / 2), pu - tp / 2), V3(s * hw, Y(pu + tp / 2), pu + tp / 2), V3(s * hw, spring, pu + tp / 2), col); if (s < 0) Q(k, V3(-hw, spring, pu + tp / 2), V3(-hw, Y(pu + tp / 2), pu + tp / 2), V3(-hw, Y(pu - tp / 2), pu - tp / 2), V3(-hw, spring, pu - tp / 2), col); }
                for (int s = -1; s <= 1; s += 2) { float w = tp / 2 + .18f, tip = s * (hw + tp * .95f), bx = s * (hw - .02f); Vector3 a = V3(bx, lo, pu - w), e = V3(tip, lo, pu), f = V3(bx, lo, pu + w); var u = V3(0, top - lo, 0); if (s > 0) { Q(k, a, a + u, e + u, e, col, .85f); Q(k, e, e + u, f + u, f, col, .85f); g.Face(k, [a + u, V3(bx, top + .7f, pu), e + u], col * 1.1f); g.Face(k, [e + u, V3(bx, top + .7f, pu), f + u], col * 1.1f); } else { Q(k, e, e + u, a + u, a, col, .85f); Q(k, f, f + u, e + u, e, col, .85f); g.Face(k, [e + u, V3(bx, top + .7f, pu), a + u], col * 1.1f); g.Face(k, [f + u, V3(bx, top + .7f, pu), e + u], col * 1.1f); } }
            }
            // 桥面
            float end = b.L + 1.1f; int nd = Math.Max(4, (int)(end / 1.2f)) * 2; for (int i = 0; i < nd; i++) { float u0 = -end + 2 * end * i / nd, u1 = -end + 2 * end * (i + 1) / nd; Q(road, V3(-hw, Y(u0), u0), V3(-hw, Y(u1), u1), V3(hw, Y(u1), u1), V3(hw, Y(u0), u0), cn ? V3(.27f, .245f, .20f) : V3(.215f, .19f, .15f)); }
            if (cn) Balusters(col * 1.12f, hw); else
            {
                float x = b.W / 2 + .42f, e = b.L + .9f; for (int s = -1; s <= 1; s += 2)
                {
                    Rail(k, s * x, -.25f, .42f, 1.12f, col, -e, e, 2, false); Rail(k, s * x, .86f, .56f, .13f, ring, -e - .06f, e + .06f, 1.1f); Rail(k, s * (hw + .03f), -.34f, .16f, .2f, ring, -b.L, b.L, 2);                       // 栏墙、压顶、腰线
                    for (int q = -1; q <= 1; q += 2) { float y = Y(q * e); g.Box(k, s * x, y - .4f, q * (e + .32f), .72f, 1.66f, .72f, ring); g.Box(k, s * x, y + 1.26f, q * (e + .32f), .86f, .14f, .86f, ring * 1.05f); g.Face(k, [V3(s * x - .36f, y + 1.4f, q * (e + .32f) + .36f), V3(s * x + .36f, y + 1.4f, q * (e + .32f) + .36f), V3(s * x, y + 1.72f, q * (e + .32f))], ring); g.Face(k, [V3(s * x + .36f, y + 1.4f, q * (e + .32f) + .36f), V3(s * x + .36f, y + 1.4f, q * (e + .32f) - .36f), V3(s * x, y + 1.72f, q * (e + .32f))], ring); g.Face(k, [V3(s * x + .36f, y + 1.4f, q * (e + .32f) - .36f), V3(s * x - .36f, y + 1.4f, q * (e + .32f) - .36f), V3(s * x, y + 1.72f, q * (e + .32f))], ring); g.Face(k, [V3(s * x - .36f, y + 1.4f, q * (e + .32f) - .36f), V3(s * x - .36f, y + 1.4f, q * (e + .32f) + .36f), V3(s * x, y + 1.72f, q * (e + .32f))], ring); }
                }
            }
        }
        // 中国石桥的栏杆：望柱顶上蹲着石狮子（大桥）或莲花头，中间是栏板，两头有抱鼓石
        void Balusters(Vector3 col, float hw)
        {
            float x = b.W / 2 + .36f, e = b.L + .6f; int n = Math.Max(4, (int)MathF.Round(2 * e / 1.75f)); bool lion = b.W > 9; for (int s = -1; s <= 1; s += 2) for (int i = 0; i <= n; i++)
            {
                float u = -e + 2 * e * i / n, y = Y(u); var c = col * (.9f + .2f * Jit(i, s)); g.Box("pale", s * x, y - .2f, u, .27f, 1.3f, .27f, c); if (lion) { g.Box("pale", s * x, y + 1.1f, u, .24f, .1f, .24f, c); g.Box("pale", s * x, y + 1.2f, u - .03f, .17f, .2f, .22f, c * .95f); g.Box("pale", s * (x - .03f), y + 1.36f, u + .05f, .17f, .17f, .16f, c); g.Box("pale", s * x, y + 1.2f, u + .1f, .05f, .18f, .05f, c); } else { g.Box("pale", s * x, y + 1.1f, u, .2f, .07f, .2f, c * .9f); g.Box("pale", s * x, y + 1.17f, u, .25f, .2f, .25f, c); }
                if (i == n) break; float u1 = -e + 2 * e * (i + 1) / n, y1 = Y(u1), a = u + .13f, d = u1 - .13f, t = .065f; Vector3 P(float xx, float h, float uu) => V3(s * x + xx, y + (y1 - y) * (uu - u) / (u1 - u) + h, uu);
                void Slab(float h0, float h1, float w) { Q("pale", P(w, h0, a), P(w, h1, a), P(w, h1, d), P(w, h0, d), c, .95f); Q("pale", P(-w, h0, d), P(-w, h1, d), P(-w, h1, a), P(-w, h0, a), c, .95f); Q("pale", P(-w, h1, a), P(-w, h1, d), P(w, h1, d), P(w, h1, a), c); Q("pale", P(w, h0, a), P(w, h0, d), P(-w, h0, d), P(-w, h0, a), c * .6f, .7f); }
                Slab(-.15f, .56f, t); Slab(.72f, .86f, .09f); g.Box("pale", s * x, (y + y1) / 2 + .55f, (u + u1) / 2, .11f, .19f, .2f, c, 1, false, 0, 235, false);
            }
            for (int s = -1; s <= 1; s += 2) for (int q = -1; q <= 1; q += 2) { float y = Y(q * e), u = q * (e + .18f); Vector3 P(float xx, float h, float l) => V3(s * x + xx, y + h, u + q * l); Vector3[] L = [P(.09f, -.2f, 0), P(.09f, .85f, 0), P(.09f, .72f, .35f), P(.09f, .34f, .6f), P(.09f, .12f, 1.05f), P(.09f, -.25f, 1.15f)]; var R = new Vector3[6]; for (int i = 0; i < 6; i++) R[i] = L[i] - V3(.18f, 0, 0); var rev = new Vector3[6]; for (int i = 0; i < 6; i++) rev[i] = R[5 - i]; if (q > 0) { g.Face("pale", L, col); g.Face("pale", rev, col); } else { Array.Reverse(L); g.Face("pale", L, col); g.Face("pale", R, col); Array.Reverse(L); } for (int i = 1; i < 5; i++) if (q > 0) Q("pale", R[i], R[i + 1], L[i + 1], L[i], col); else Q("pale", L[i], L[i + 1], R[i + 1], R[i], col); }
        }

        // ---------- 木排架桥 ----------
        void Timber()
        {
            bool jp = _zone == "jp"; var wd = jp ? V3(.215f, .155f, .10f) : V3(.20f, .165f, .12f); var dk = wd * .8f; float hw = b.W / 2 + .4f, end = b.L + .8f, La = b.L - 1.4f; bool crib = _zone is not ("it" or "gr" or "le" or "ib" or "al"); string ak = crib && !jp ? "dark" : "rubble"; var ac = ak == "dark" ? V3(.16f, .125f, .09f) : V3(.33f, .30f, .255f);
            Abut(ak, ac, La, hw + .1f, 2.6f);
            int nb = Math.Max(2, (int)MathF.Round(2 * La / 4.2f)); int np = b.W > 6.5f ? 5 : 4; for (int i = 1; i < nb; i++) // 一排排立柱
            {
                float u = -La + 2 * La * i / nb, y = Y(u) - .62f; for (int j = 0; j < np; j++) { float x = -hw + .35f + (2 * hw - .7f) * j / (np - 1), lean = j == 0 ? -.55f : j == np - 1 ? .55f : 0, lo = Bed(x + lean, u) - .7f; Pile("dark", V3(x + lean, lo, u), V3(x, y, u), .17f, .145f, dk * (.85f + .3f * Jit(i, j))); }
                g.Beam("dark", V3(-hw - .25f, y + .13f, u), V3(hw + .25f, y + .13f, u), .3f, .27f, wd); float mid = MathF.Max(lv + .25f, Bed(0, u) + .3f); if (y - mid > .9f) { g.Beam("dark", V3(-hw + .1f, mid, u + .17f), V3(hw - .1f, y - .15f, u + .17f), .09f, .2f, dk); g.Beam("dark", V3(hw - .1f, mid, u - .17f), V3(-hw + .1f, y - .15f, u - .17f), .09f, .2f, dk); }
            }
            for (int j = 0; j < 5; j++) Rail("dark", -hw + .35f + (2 * hw - .7f) * j / 4, -.36f, .24f, .28f, dk, -b.L - .4f, b.L + .4f, 2.1f);                                                     // 纵梁
            float pw = .29f; int N = (int)(2 * end / pw); for (int i = 0; i < N; i++) // 一块块横铺的桥板，长短、颜色略有不同
            {
                float u = -end + (i + .5f) * 2 * end / N, r = Jit(i), y = Y(u) - .08f, w = hw + .12f + .1f * (Jit(i, 3) - .5f), a = u - pw * .46f, c = u + pw * .46f, sl = (Y(c) - Y(a)) / 2, h = .085f + .012f * Jit(i, 7); var col = wd * (.78f + .5f * r); Vector3 P(float x, float yy, float uu) => V3(x, y + yy + (uu > u ? sl : -sl), uu);
                Q("plank", P(-w, h, a), P(-w, h, c), P(w, h, c), P(w, h, a), col, 1); Q("plank", P(w, 0, a), P(w, h, a), P(w, h, c), P(w, 0, c), col, .8f); Q("plank", P(-w, 0, c), P(-w, h, c), P(-w, h, a), P(-w, 0, a), col, .8f); Q("plank", P(-w, 0, a), P(-w, h, a), P(w, h, a), P(w, 0, a), col, .6f); Q("plank", P(w, 0, c), P(w, h, c), P(-w, h, c), P(-w, 0, c), col, .6f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (b.W / 2 + .27f); Rail("dark", x, .02f, .19f, .17f, wd, -end, end, 2.2f, false); int n = Math.Max(3, (int)MathF.Round(2 * b.L / (jp ? 1.9f : 2.3f))); for (int i = 0; i <= n; i++) { float u = -b.L + 2 * b.L * i / n, y = Y(u), h = jp ? 1.02f : 1.06f + .05f * Jit(i, s); g.Box("dark", x + s * .04f, y - .5f, u, .15f, .5f + h, .15f, wd * (.85f + .3f * Jit(i, 9))); if (jp && (i % 4 == 0 || i == n)) { g.Box("dark", x + s * .04f, y + h, u, .2f, .1f, .2f, V3(.13f, .15f, .12f)); g.Box("dark", x + s * .04f, y + h + .1f, u, .14f, .16f, .14f, V3(.13f, .15f, .12f)); } }
                Rail("dark", x + s * .04f, .93f, .12f, .1f, wd * 1.1f, -b.L - .1f, b.L + .1f, 2.3f); Rail("dark", x + s * .04f, .5f, .06f, .12f, wd, -b.L - .1f, b.L + .1f, 2.3f);
            }
        }

        // ---------- 舟桥 ----------
        void Boats()
        {
            bool steel = _year >= 1939; var wd = V3(.20f, .165f, .12f); float hw = b.W / 2 + .35f, end = b.L + 1.1f; bool wet(float u) => Bed(0, u) < lv - .1f; float gap = steel ? 4.6f : 4.1f; int n = Math.Max(2, (int)(2 * b.L / gap)); var hull = steel ? _year >= 1980 ? V3(.10f, .12f, .065f) : V3(.12f, .125f, .075f) : V3(.17f, .125f, .085f);
            for (int i = 0; i < n; i++) { float u = -b.L + (i + .5f) * 2 * b.L / n; if (!wet(u) || !wet(u + 1) || !wet(u - 1)) { float lo = Bed(0, u) - .5f, y = Y(u) - .42f; if (y > Bed(0, u) + .15f) { for (int j = -1; j <= 1; j++) Pile("dark", V3(j * (hw - .5f), lo, u), V3(j * (hw - .5f), y, u), .13f, .12f, wd * .8f, 6); g.Beam("dark", V3(-hw, y + .08f, u), V3(hw, y + .08f, u), .22f, .2f, wd); } continue; } if (steel) Ponton(u, hull * (.9f + .2f * Jit(i)), hw); else Boat(u, hull * (.85f + .35f * Jit(i)), hw, i); }
            for (int j = 0; j < 5; j++) Rail("dark", -hw + .4f + (2 * hw - .8f) * j / 4, -.3f, .15f, .22f, wd * .8f, -b.L - .3f, b.L + .3f, 2.05f);
            float pw = steel ? .34f : .28f; int N = (int)(2 * end / pw); for (int i = 0; i < N; i++) { float u = -end + (i + .5f) * 2 * end / N, y = Y(u) - .08f, w = hw + .05f + (steel ? 0 : .12f * (Jit(i, 3) - .5f)), a = u - pw * .47f, c = u + pw * .47f, sl = (Y(c) - Y(a)) / 2; var col = wd * (.8f + .5f * Jit(i)); Vector3 P(float x, float h, float uu) => V3(x, y + h + (uu > u ? sl : -sl), uu); Q("plank", P(-w, .08f, a), P(-w, .08f, c), P(w, .08f, c), P(w, .08f, a), col); Q("plank", P(w, 0, a), P(w, .08f, a), P(w, .08f, c), P(w, 0, c), col, .8f); Q("plank", P(-w, 0, c), P(-w, .08f, c), P(-w, .08f, a), P(-w, 0, a), col, .8f); Q("plank", P(-w, 0, a), P(-w, .08f, a), P(w, .08f, a), P(w, 0, a), col, .6f); Q("plank", P(w, 0, c), P(w, .08f, c), P(-w, .08f, c), P(-w, 0, c), col, .6f); }
            for (int s = -1; s <= 1; s += 2) { Rail("dark", s * (b.W / 2 + .12f), .0f, .17f, .16f, steel ? hull * 1.2f : wd, -end, end, 2.05f, false); if (!steel) { int m = Math.Max(2, (int)(2 * b.L / 6)); Vector3 last = default; for (int i = 0; i <= m; i++) { float u = -b.L + 2 * b.L * i / m; var t = V3(s * (b.W / 2 + .22f), Y(u) + .95f, u); g.Beam("dark", t - V3(0, 1.2f, 0), t, .08f, .08f, wd); if (i > 0) for (int q = 0; q < 4; q++) { float f0 = q / 4f, f1 = (q + 1) / 4f; var A = last.Lerp(t, f0) - V3(0, .8f * f0 * (1 - f0), 0); var B = last.Lerp(t, f1) - V3(0, .8f * f1 * (1 - f1), 0); g.Beam("", A, B, .035f, .035f, V3(.30f, .25f, .16f), 1, false); } last = t; } } }
        }
        // 一条木船，横在桥下。沿 x 取几个断面，连成壳
        void Boat(float u, Vector3 col, float hw, int id)
        {
            float half = hw + 2.1f, y = lv - .38f; const int S = 9; var L = new Vector3[S][]; for (int i = 0; i < S; i++) { float t = i / (float)(S - 1) * 2 - 1, at = MathF.Abs(t), w = .95f * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(at, 3.2f)), .55f) + .06f, h = 1.0f + .38f * MathF.Pow(at, 3), k = .5f * MathF.Pow(at, 4); L[i] = [V3(t * half, y + h, u - w), V3(t * half * .985f, y + .42f + k * .6f, u - w * .9f), V3(t * half * .95f, y + k, u - w * .5f), V3(t * half * .95f, y + k, u + w * .5f), V3(t * half * .985f, y + .42f + k * .6f, u + w * .9f), V3(t * half, y + h, u + w)]; }
            for (int i = 0; i + 1 < S; i++) for (int j = 0; j < 5; j++) { var a = L[i][j]; var c = L[i + 1][j]; var d = L[i + 1][j + 1]; var e = L[i][j + 1]; var v = col * (j is 0 or 4 ? 1.1f : .9f); Q("plank", a, c, d, e, v, .9f, true); var m = V3(0, .05f, 0); Q("plank", e + m, d + m, c + m, a + m, v * .7f, .6f, true); }
            for (int s = 0; s < 2; s++) for (int i = 0; i + 1 < S; i++) g.Beam("dark", L[i][s * 5], L[i + 1][s * 5], .09f, .1f, col * 1.25f, 1, false); for (int s = -1; s <= 1; s += 2) { g.Beam("plank", V3(s * (half - 1.1f), y + .78f, u - .8f), V3(s * (half - 1.1f), y + .78f, u + .8f), .25f, .05f, col * 1.2f); }
            g.Beam("dark", V3(-hw, y + 1.0f, u), V3(hw, y + 1.0f, u), .2f, MathF.Max(.1f, 2 * (Y(u) - .3f - y - 1.0f)), col); if (id % 2 == 0) { float s = id % 4 == 0 ? 1 : -1; var a = V3(s * (half - .1f), y + 1.3f, u); g.Beam("", a, V3(s * (half + 5.5f), lv - .25f, u + .6f), .045f, .045f, V3(.28f, .23f, .15f), 1, false); }
        }
        // 钢浮箱：两头上翘
        void Ponton(float u, Vector3 col, float hw)
        {
            float half = hw + 1.7f, y = lv - .45f, top = Y(u) - .31f, w = 1.05f; Vector3[] F = [V3(-half + .9f, y, 0), V3(half - .9f, y, 0), V3(half, y + .55f, 0), V3(half, top, 0), V3(-half, top, 0), V3(-half, y + .55f, 0)]; for (int s = -1; s <= 1; s += 2) { var p = new Vector3[6]; for (int i = 0; i < 6; i++) p[i] = F[s > 0 ? i : 5 - i] + V3(0, 0, u + s * w); g.Face("", p, col, default, 0, 150); } for (int i = 0; i < 6; i++) { var a = F[i]; var c = F[(i + 1) % 6]; g.Face("", [a + V3(0, 0, u - w), c + V3(0, 0, u - w), c + V3(0, 0, u + w), a + V3(0, 0, u + w)], col * (i == 3 ? 1.15f : 1), default, 0, 150); }
            for (int s = -1; s <= 1; s += 2) for (float x = -half + 1; x < half; x += 1.3f) g.Box("", x, y + .3f, u + s * (w + .02f), .07f, top - y - .35f, .05f, col * .85f, 1, false, 0, 150); for (int s = -1; s <= 1; s += 2) { g.Box("", s * (half - .5f), top, u - .5f, .12f, .14f, .12f, col * .7f, 1, false, 0, 150); g.Box("", s * (half - .5f), top, u + .5f, .12f, .14f, .12f, col * .7f, 1, false, 0, 150); }
        }

        // ---------- 近现代梁桥：混凝土墩、钢梁、沥青面 ----------
        void Girder()
        {
            var con = V3(.34f, .335f, .31f); var st = _year >= 1950 ? V3(.15f, .19f, .175f) : V3(.12f, .12f, .11f); float hw = b.W / 2 + .75f, La = b.L - 2.2f, end = b.L + 1; Abut("plaster", con, La, hw, 3.4f); int n = Math.Max(1, (int)MathF.Round(2 * La / 15f));
            for (int i = 1; i < n; i++) { float u = -La + 2 * La * i / n, y = Y(u) - 1.15f, lo = Bed(0, u) - 1.5f; float w = .55f, hx = hw - .7f; Span<Vector3> P = stackalloc Vector3[12]; for (int k = 0; k < 12; k++) { float a = k * MathF.Tau / 12; P[k] = V3(MathF.Cos(a) * w + (MathF.Cos(a) >= -.01f ? hx - w : -hx + w), 0, u - MathF.Sin(a) * w); } for (int k = 0; k < 12; k++) { var a = P[k]; var c = P[(k + 1) % 12]; Q("plaster", a + V3(0, lo, 0), c + V3(0, lo, 0), c + V3(0, y, 0), a + V3(0, y, 0), con * .92f, .85f); } g.Box("plaster", 0, y, u, 2 * hw - .5f, .42f, 1.5f, con, 1, true); }
            for (int j = 0; j < 5; j++) { float x = -hw + .8f + (2 * hw - 1.6f) * j / 4; Rail("", x, -.98f, .34f, .05f, st, -La - .8f, La + .8f, 3); Rail("", x, -.95f, .05f, .62f, st, -La - .8f, La + .8f, 3, false); Rail("", x, -.36f, .34f, .05f, st, -La - .8f, La + .8f, 3); }
            Rail("plaster", 0, -.32f, 2 * hw, .31f, con, -b.L - .3f, b.L + .3f, 2.5f); float rw = b.W / 2 - (b.W > 7.5f ? .9f : .2f); int nd = (int)(end / 1.5f) * 2; for (int i = 0; i < nd; i++) { float u0 = -end + 2 * end * i / nd, u1 = -end + 2 * end * (i + 1) / nd; Q("stony", V3(-rw, Y(u0) + .005f, u0), V3(-rw, Y(u1) + .005f, u1), V3(rw, Y(u1) + .005f, u1), V3(rw, Y(u0) + .005f, u0), V3(.085f, .085f, .088f)); if (_year >= 1950 && i % 3 == 0) Q("", V3(-.07f, Y(u0) + .015f, u0), V3(-.07f, Y(u1) + .015f, u1), V3(.07f, Y(u1) + .015f, u1), V3(.07f, Y(u0) + .015f, u0), V3(.55f, .55f, .52f)); }
            for (int s = -1; s <= 1; s += 2)
            {
                if (b.W > 7.5f) Rail("plaster", s * (rw + (hw - rw) / 2), 0, hw - rw, .15f, con * 1.05f, -end, end, 2.5f, false); else Rail("plaster", s * (hw - .2f), 0, .4f, .2f, con, -end, end, 2.5f, false); int m = Math.Max(4, (int)MathF.Round(2 * b.L / 2)); float x = s * (hw - .16f); for (int i = 0; i <= m; i++) { float u = -b.L + 2 * b.L * i / m; g.Box("", x, Y(u) + .1f, u, .09f, 1.0f, .09f, st, 1, false, 0, 160); }
                foreach (float h in new[] { .42f, .72f, 1.04f }) Rail("", x, h, h > 1 ? .1f : .05f, .06f, st, -b.L, b.L, 2);
            }
        }
    }
}
