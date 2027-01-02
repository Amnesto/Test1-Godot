using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

namespace Era.Sim;

// 能上人的城墙。地图文件里一圈墙是一段段分开的方块，各有各的高低；读进来以后在这里连成一条：
// 顶面抹成缓坡，外沿是垛墙，里沿是矮护墙，隔几段修一道贴着墙的台阶。模拟和画面都照这份尺寸来
public sealed class WallRun { public int Id; public int[] H; public bool Ring; }              // 一条墙：从头到尾各段的房屋号；Ring 首尾相接
public struct WallStair { public float U0, U1, W; }                                         // 台阶：下口、上口在墙上的位置（房屋坐标 x），宽；贴在墙的里侧
public sealed class WallTop
{
    public WallRun Run; public int At; public float Y0, Y1;                                  // 第几段；走道在 −W/2、+W/2 两头比房基高多少
    public bool Hall;                                                                        // 城门上有没有木楼
    public float Nd;                                                                         // 城门楼：两边接的墙半厚多少，0 两边没墙
    public float W, D, Zi, Zo, Par, ParIn, Bz; public WallStair[] St = [];                   // Zi、Zo 走道里外边；Par、ParIn 外垛墙、里护墙高（米，挡人的平均高度）；Bz 墩台往外伸多少，0 没有墩台
    public float[] Mx = [-1e9f, 1e9f], Mk = [0, 0]; public float Lim(int e, float z) => Mx[e] + Mk[e] * z;                                                   // 两头在 z 这条线上该到哪儿：拐角处按两段的角平分线切，垛墙才不会伸进隔壁的走道
    public bool Free(float a, float z) => a > Lim(0, z) + .3f && a < Lim(1, z) - .3f;
    public float Y(float u) => Y0 + (Y1 - Y0) * Math.Clamp(u / W + .5f, 0, 1);
    public const float BW = 2.7f;                                                            // 墩台半宽
    // 房屋坐标 (a,b) 在不在走道或墩台上，离边至少 e 米；两头放宽，拐角处接得上
    public bool On(float a, float b, float e = .22f) => Abs(a) <= W / 2 + 1.4f && b >= Zi + e && b <= Zo - e || Bz > 0 && Abs(a) <= BW - .5f - e && b > 0 && b <= D / 2 + Bz - .5f - e;
}

public sealed partial class LandData
{
    public WallRun[] Runs = [];
    static bool Roofy(House h) => h.K is "cwall" or "gate" && h.Wk != "plaster" && h.Wk?.StartsWith("bw") != true && h.H >= 2 && !h.Ruined;
    static (float x, float z) End(House h, int e) { h.World((e == 0 ? -.5f : .5f) * h.W, 0, out float x, out float z); return (x, z); }

    void Tops()
    {
        var W = Houses.Where(Roofy).ToArray(); if (W.Length == 0) return; int n = Houses.Length; var nb = new int[n * 2]; Array.Fill(nb, -1);
        // 两头挨着的接起来，近的先接
        var L = new List<(float d, int a, int b)>(); foreach (var h in W) for (int e = 0; e < 2; e++) foreach (var q in W) if (q.I > h.I && M0.Hyp(q.X - h.X, q.Z - h.Z) < q.R + h.R + 8) for (int f = 0; f < 2; f++) { var (x, z) = End(h, e); var (X, Z) = End(q, f); float d = M0.Hyp(x - X, z - Z); if (d < MathF.Max(3.4f, (h.K == "gate" || q.K == "gate" ? 4 : 0) + MathF.Min(h.D, q.D) * .9f)) L.Add((d, h.I * 2 + e, q.I * 2 + f)); }
        L.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.a != b.a ? a.a.CompareTo(b.a) : a.b.CompareTo(b.b)); foreach (var (_, a, b) in L) if (nb[a] < 0 && nb[b] < 0) { nb[a] = b; nb[b] = a; }
        var runs = new List<WallRun>(); var done = new bool[n]; for (int pass = 0; pass < 2; pass++) foreach (var h in W)
            {   // 先走有头的，剩下的是圈
                if (done[h.I] || pass == 0 && nb[h.I * 2] >= 0 && nb[h.I * 2 + 1] >= 0) continue; var l = new List<int>(); int at = h.I, e = nb[h.I * 2] < 0 ? 1 : pass == 0 ? 0 : 1; while (at >= 0 && !done[at]) { done[at] = true; l.Add(at); int q = nb[at * 2 + e]; if (q < 0) break; at = q / 2; e = 1 - q % 2; }
                var r = new WallRun { Id = runs.Count, H = [.. l], Ring = pass == 1 && l.Count > 3 }; runs.Add(r); for (int i = 0; i < l.Count; i++) Houses[l[i]].Top = new WallTop { Run = r, At = i };
            }
        Runs = [.. runs]; foreach (var r in Runs) Level(r, nb); foreach (var h in W) Dress(h); foreach (var r in Runs) for (int i = 0; i < r.H.Length; i++) { var g = Houses[r.H[i]]; if (g.K == "gate") for (int e = -1; e <= 1; e += 2) { int j = i + e; if (r.Ring) j = (j + r.H.Length) % r.H.Length; if (j >= 0 && j < r.H.Length) g.Top.Nd = MathF.Max(g.Top.Nd, Houses[r.H[j]].D / 2); } } foreach (var h in W) for (int e = 0; e < 2; e++) if (nb[h.I * 2 + e] is var j && j >= 0) Miter(h, e, Houses[j / 2], j % 2); foreach (var r in Runs) Steps(r); var add = new List<Box>(); var box = new List<Box>();
        foreach (var h in W)
        {
            Shape(h, null, null, box); int k = 0; for (int i = 0; i < Boxes.Length && k < box.Count; i++) if (Boxes[i].Hs is { Length: 1 } hs && hs[0] == h.I) { box[k].Id = i; Boxes[i] = box[k++]; } for (; k < box.Count; k++) { box[k].Id = Boxes.Length + add.Count; add.Add(box[k]); } box.Clear();
        }
        Boxes = [.. Boxes, .. add];
    }
    static void Miter(House h, int e, House b, int f)
    {
        if (h.K == "gate" || b.K == "gate") return; float nx = h.S + b.S, nz = h.C + b.C, l = M0.Hyp(nx, nz); if (l < .5f) return; nx /= l; nz /= l; float al = nx * h.C - nz * h.S, ou = nx * h.S + nz * h.C, k = Math.Clamp(al / MathF.Max(ou, .2f), -1.6f, 1.6f); if (Abs(k) < .1f) return; var (px, pz) = End(h, e); var (qx, qz) = End(b, f); h.Local((px + qx) / 2, (pz + qz) / 2, out float mx, out _); h.Top.Mx[e] = mx; h.Top.Mk[e] = k;
    }
    // 顶面：坡上的墙一段最多高出一米四，低的垫高；相邻两段在接头处一样高
    void Level(WallRun r, int[] nb)
    {
        int n = r.H.Length; var t = new float[n]; for (int i = 0; i < n; i++) { var h = Houses[r.H[i]]; float g = -1e9f; for (float a = -.5f; a <= .5f; a += .25f) { h.World(a * h.W, 0, out float x, out float z); g = MathF.Max(g, Bare(x, z)); } float by = h.By; t[i] = MathF.Max(by + h.H, g + h.H * .8f); }
        int P(int i) => i > 0 ? i - 1 : r.Ring ? n - 1 : -1; int N(int i) => i + 1 < n ? i + 1 : r.Ring ? 0 : -1;
        for (int i = 0; i < n; i++) if (Houses[r.H[i]].K == "gate") { float m = -1e9f; if (P(i) >= 0) m = MathF.Max(m, t[P(i)]); if (N(i) >= 0) m = MathF.Max(m, t[N(i)]); if (m > -1e8f) t[i] = MathF.Max(m, Houses[r.H[i]].By + 4.9f); }
        for (int k = 0; k < 2 * n; k++) { bool any = false; for (int i = 0; i < n; i++) foreach (int j in new[] { P(i), N(i) }) if (j >= 0 && t[i] < t[j] - 1.4f) { t[i] = t[j] - 1.4f; any = true; } if (!any) break; }
        for (int k = 0; k < 3; k++) { var o = (float[])t.Clone(); for (int i = 0; i < n; i++) if (P(i) >= 0 && N(i) >= 0 && Houses[r.H[i]].K != "gate") t[i] = MathF.Max(o[i] - .25f, (o[P(i)] + 2 * o[i] + o[N(i)]) / 4); }
        for (int i = 0; i < n; i++)
        {
            var h = Houses[r.H[i]]; bool g = h.K == "gate"; float J(int j) => j < 0 ? t[i] : g ? t[i] : Houses[r.H[j]].K == "gate" ? t[j] : (t[i] + t[j]) / 2; float a = J(P(i)), b = J(N(i)); if (P(i) < 0 && N(i) >= 0) a = 2 * t[i] - b; if (N(i) < 0 && P(i) >= 0) b = 2 * t[i] - a;
            bool flip = nb[h.I * 2] >= 0 ? P(i) < 0 || nb[h.I * 2] / 2 != r.H[P(i)] : N(i) < 0 || nb[h.I * 2 + 1] / 2 != r.H[N(i)]; if (n == 2 && nb[h.I * 2] >= 0) flip = i == 0; if (flip) (a, b) = (b, a); h.Top.Y0 = a - h.By; h.Top.Y1 = b - h.By; h.H = (h.Top.Y0 + h.Top.Y1) / 2; h.Top.W = h.W; h.Top.D = h.D;
        }
    }
    void Dress(House h)
    {
        var t = h.Top; bool gate = h.K == "gate", inca = h.Wk is "inca" or "poly", earth = h.Wk == "earth"; float po = h.D >= 3.2f ? .55f : .42f, pi = inca || earth ? 0 : .35f; t.Zo = h.D / 2 - po; t.Zi = -h.D / 2 + MathF.Max(pi, .1f); t.Par = earth ? .8f : inca ? 1 : h.Wk == "mud" ? 1.2f : 1.25f; t.ParIn = gate ? t.Par : pi > 0 ? .75f : 0; if (gate) { t.Zi = -h.D / 2 + po; t.Hall = Zone is "ct" or "ko" or "vh" or "zh" or "cs" or "lo" or "sh"; }
        if (!gate && !inca && h.Seg % 4 == 2 && h.W > 8 && !h.Cut) { bool ok = true; for (float a = -3; a <= 3 && ok; a += 1.5f) for (float b = h.D / 2 + 1; b <= h.D / 2 + 4.1f && ok; b += 1) { h.World(a, b, out float x, out float z); if (Shore(x, z) < 1 || Roads.Any(r => r.L.At(x, z).D < r.W + .5f) || Taken(h, x, z, .3f)) ok = false; } if (ok) t.Bz = 3.1f; }
        h.Rooms = new RoomPlan { W = h.W, D = h.D, Top = h.H, Ix = h.W / 2, Iz = h.D / 2, Fl = [h.H], Hull = true, Wins = [], Exts = [], Posts = [], Stairs = [], Doors = [], Furns = [], Rm = [new RoomPlan.Room { X0 = -h.W / 2, X1 = h.W / 2, Z0 = t.Zi, Z1 = t.Zo, Y = h.H, Nb = [] }] };
    }
    bool Taken(House me, float x, float z, float e) { foreach (var o in Houses) { if (o == me || M0.Hyp(o.X - x, o.Z - z) > o.R + e + .1f) continue; o.Local(x, z, out float a, out float b); if (Abs(a) < o.W / 2 + e && Abs(b) < o.D / 2 + e) return true; } return false; }
    // 台阶：城门两边各一道，再每隔四五段一道。坡度约四十度
    void Steps(WallRun r)
    {
        int n = r.H.Length, last = -9; bool gate(int i) => (r.Ring || i >= 0 && i < n) && Houses[r.H[(i + n) % n]].K == "gate";
        bool Try(int i, int dir)
        {
            var h = Houses[r.H[i]]; if (h.K != "cwall" || h.Top.St.Length > 0) return false; float run = h.H * 1.15f, w = 1.5f; if (run > h.W - .6f) run = h.W - .6f; if (run < h.H * .8f) return false; for (int k = 0; k < 2; k++, dir = -dir)
                foreach (float c in new[] { 0f, .5f, -.5f })
                {
                    float m = c * (h.W - run) * .9f, u0 = m - dir * run / 2, u1 = m + dir * run / 2; bool ok = true; for (float a = -2.6f; a <= run && ok; a += 1) for (float b = .4f; b < 3.2f && ok; b += .9f) { h.World(u0 + dir * a, -h.D / 2 - b, out float x, out float z); if (Shore(x, z) < 1 || InDig(x, z) || Roads.Any(q => q.L.At(x, z).D < q.W + .2f) || Taken(h, x, z, b < 1.8f ? .3f : 0) || Bare(x, z) > h.By + 1.6f || Bridges.Any(q => M0.Hyp(q.X - x, q.Z - z) < q.W)) ok = false; }
                    if (ok) { h.Top.St = [new WallStair { U0 = u0, U1 = u1, W = w }]; return true; }
                }
            return false;
        }
        for (int i = 0; i < n; i++) if (gate(i - 1) || gate(i + 1)) { int j = gate(i - 1) ? 1 : -1; for (int k = 0; k < 3; k++) { int q = i + j * k; if (r.Ring) q = (q + n) % n; if (q < 0 || q >= n) break; if (Try(q, 1)) { last = q; break; } } }
        int every = Houses[r.H[0]].Wk == "inca" ? 3 : 5, since = n > 8 ? 2 : 0; for (int i = 0; i < n; i++) { if (Houses[r.H[i]].Top.St.Length > 0) { since = 0; continue; } if (++since >= every && Try(i, i % 2 == 0 ? 1 : -1)) since = 0; }
        if (r.H.All(q => Houses[q].Top.St.Length == 0)) for (int i = 0; i < n; i++) if (Try((i + n / 2) % n, 1)) break; _ = last;
    }

    // 照每列剩下几成高搭挡人挡弹的盒子：A 外半边 B 里半边，null 是完好的。墙身、墩台、垛墙、护墙、台阶
    internal static void Shape(House h, float[] A, float[] B, List<Box> o)
    {
        var t = h.Top; int n = A?.Length ?? Math.Max(2, (int)Floor(h.W / 2.2f + .5f)); float cw = h.W / n, d2 = h.D / 2, g = LandState.GapW(h) / 2, gh = LandState.GapH(h);
        void Put(float x0, float x1, float z0, float z1, float top, float lo) { h.World((x0 + x1) / 2, (z0 + z1) / 2, out float x, out float z); float w = (x1 - x0) / 2, d = (z1 - z0) / 2; if (w < .05f || d < .05f) return; o.Add(new Box { X = x, Z = z, C = h.C, S = h.S, W = w, D = d, H = top, R = M0.Hyp(w, d), Y = h.By, Lo = lo, Bar = lo <= 0, Hs = [h.I] }); }
        float Fa(int i) => A == null ? 1 : A[i]; float Fb(int i) => B == null ? 1 : B[i]; float U(int i) => -h.W / 2 + i * cw; bool Span(int i) => g > 0 && Abs(U(i) + cw / 2) < g; float T(int i) => MathF.Max(Fa(i), Fb(i)) * t.Y(U(i) + cw / 2); bool Up(int i) => Span(i) ? T(i) > gh + .4f : T(i) > LandState.LOW;
        for (int i = 0; i < n;)
        {
            if (!Up(i)) { i++; continue; } int j = i; float s = 0, f = T(i); bool sp = Span(i); while (j < n && Up(j) && Span(j) == sp && Abs(T(j) - f) < .6f) s += T(j++); float x0 = U(i), x1 = U(j); if (sp) { if (i == 0 || !Span(i - 1)) x0 = -g; if (j == n || !Span(j)) x1 = g; } else if (g > 0) { if (x1 <= 0) x1 = MathF.Min(x1, -g); else if (x0 >= 0) x0 = MathF.Max(x0, g); else if (x0 < -g) x1 = -g; else x0 = g; }
            Put(x0, x1, -d2, d2, s / (j - i), sp ? gh : 0); i = j;
        }
        bool bast = false; if (t.Bz > 0) { float m = 1; for (int i = 0; i < n; i++) if (U(i + 1) > -WallTop.BW && U(i) < WallTop.BW) m = MathF.Min(m, Fa(i)); float y = m * t.Y(0); if (y > LandState.LOW) Put(-WallTop.BW, WallTop.BW, d2 - .3f, d2 + t.Bz, y, 0); bast = m > .94f; }
        // 垛墙：坡上的墙分两截，省得一头悬空
        void Rail(Func<int, bool> ok, float z0, float z1, float ht, float cut0, float cut1)
        {
            for (int i = 0; i < n;) { if (!ok(i)) { i++; continue; } int j = i; while (j < n && ok(j)) j++; float a = U(i), b = U(j), zm = (z0 + z1) / 2; if (i == 0 && t.Mk[0] != 0) a = t.Lim(0, zm); if (j == n && t.Mk[1] != 0) b = t.Lim(1, zm); i = j; if (cut1 > a && cut0 < b) { if (cut0 - a > .3f) Seg(a, cut0); if (b - cut1 > .3f) Seg(cut1, b); } else Seg(a, b); }
            void Seg(float a, float b) { int k = Abs(t.Y(a) - t.Y(b)) > .4f ? 2 : 1; for (int q = 0; q < k; q++) { float u = a + (b - a) * q / k, v = a + (b - a) * (q + 1) / k, y = t.Y((u + v) / 2); Put(u, v, z0, z1, y + ht, y); } }
        }
        bool W(int i) => Fa(i) > .94f && (!Span(i) || Up(i)); bool V(int i) => Fb(i) > .94f && (!Span(i) || Up(i)); Rail(W, t.Zo, d2, t.Par, bast ? -WallTop.BW : 1e9f, bast ? WallTop.BW : 1e9f);
        if (bast) { float y = t.Y(0), e = d2 + t.Bz; Put(-WallTop.BW, WallTop.BW, e - .5f, e, y + t.Par, y); Put(-WallTop.BW, -WallTop.BW + .5f, t.Zo, e - .5f, y + t.Par, y); Put(WallTop.BW - .5f, WallTop.BW, t.Zo, e - .5f, y + t.Par, y); }
        if (h.K == "gate") for (int e = -1; e <= 1; e += 2) { float x = e * h.W / 2, y = t.Y(x), a = MathF.Min(x, x - e * .5f), b = a + .5f; if (!W(e < 0 ? 0 : n - 1)) continue; Put(a, b, t.Nd > 0 ? t.Nd : 0, t.Zo, y + t.Par, y); Put(a, b, t.Zi, t.Nd > 0 ? -t.Nd : 0, y + t.Par, y); } // 城门楼宽出墙去的两侧
        if (t.Hall) { float m = 1; for (int i = 0; i < n; i++) m = MathF.Min(m, MathF.Min(Fa(i), Fb(i))); if (m > .9f) Put(-4.6f, 4.6f, -1.6f, 1.6f, t.Y(0) + 3.3f, t.Y(0)); }
        if (t.ParIn > 0) { float c0 = 1e9f, c1 = 1e9f; if (t.St.Length > 0) { float u = t.St[0].U1, q = Sign(t.St[0].U1 - t.St[0].U0); c0 = MathF.Min(u - q * 1.3f, u + q * .3f); c1 = MathF.Max(u - q * 1.3f, u + q * .3f); } Rail(V, -d2, t.Zi, t.ParIn, c0, c1); }
        foreach (var s in t.St) if (Stands(h, B, s)) { const int k = 5; float top = t.Y(s.U1); for (int i = 0; i < k; i++) { float a = s.U0 + (s.U1 - s.U0) * i / k, b = s.U0 + (s.U1 - s.U0) * (i + 1) / k; Put(MathF.Min(a, b), MathF.Max(a, b), -d2 - s.W, -d2, top * (i + .5f) / k, 0); } }
    }
    // 台阶靠着的那几列墙还在不在
    internal static bool Stands(House h, float[] B, in WallStair s) { if (B == null) return true; float a = MathF.Min(s.U0, s.U1), b = MathF.Max(s.U0, s.U1), cw = h.W / B.Length; for (int i = 0; i < B.Length; i++) if (-h.W / 2 + (i + 1) * cw > a + .3f && -h.W / 2 + i * cw < b - .3f && B[i] < .8f) return false; return true; }
}
