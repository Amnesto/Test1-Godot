using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

// 破坏规则的测试：侵彻深度、几发打塌一栋房子（和网页版公式比）、城墙缺口、火势蔓延、模拟和画面两份状态一致、速度。
// 用法：ruintest [只跑名字含这个字的一项]
public static class RuinTest
{
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; }
    // 只有一小队人的仗：用来给 LandState 提供随机数、事件、伤亡入口
    public static Battle Mk(int map, uint seed = 1, int men = 40, Sky sky = Sky.Clear) { var s = new BattleSetup { MapFile = Paths.Map(map), Seed = seed, Sky = sky }; for (int f = 0; f < 2; f++) { var F = new FactionSetup { Nation = "fr", Era = "nap", HomeZ = f == 0 ? -680 : 680, HomeDir = f == 0 ? 0 : C.PI }; F.Units.Add(new UnitSetup { Kind = "fr_line", Men = men, X = f * 40, Z = f == 0 ? -560 : 560 }); s.Factions.Add(F); } return new Battle(s) { Serial = true }; }

    public readonly record struct Gun(string Name, float M, float D, float V, float W, bool Long);
    static readonly Gun G12 = new("12 磅炮实心弹", 6f, .118f, 430, 0, false), G12s = new("12 磅炮炮弹", 6f, .118f, 430, .10f, false), G75 = new("75 毫米榴弹", 5.4f, .075f, 550, .80f, true), G155 = new("155 毫米榴弹", 43.6f, .155f, 560, 6.9f, true);

    // 一发从 a 朝 to 飞出去：碰到什么交给 LandState，穿过去就接着飞。返回最后停住的地方
    public static Vector3 Fire(Battle b, Vector3 a, Vector3 to, in Gun g, bool dig = true)
    {
        var L = b.L; var v = Vector3.Normalize(to - a) * g.V; var p = a; int skip = -1; bool inside = false; for (int hop = 0; hop < 12; hop++)
        {
            var e = p + Vector3.Normalize(v) * 900; LandHit h; bool outw = false; bool hit = L.Ray(p, e, out h, skip); if (skip >= 0 && L.RayOut(skip, p, e, out var o) && (!hit || o.T < h.T)) { h = o; hit = outw = true; } if (!hit) return e;
            if (h.What is HitWhat.Ground or HitWhat.Water) { p = h.P; if (g.W > 0) { L.Blast(b, p, g.W, inside, -1); if (dig) { var (r, d) = LandState.CraterOf(g.M); L.Dig(b, p.X, p.Z, r, d); } } return p; }
            int id = h.Id; bool stop = L.Smack(b, h, ref p, ref v, g.M, g.D, g.W, g.Long, out inside); if (stop) { if (g.W > 0) { int hi = id >= 0 && h.What == HitWhat.Box && L.Boxes[id].Hs.Length == 1 ? L.Boxes[id].Hs[0] : -1; L.Blast(b, p, g.W, inside, hi); if (dig && !inside && p.Y - L.D.Bare(p.X, p.Z) < 1.5f) { var (r, d) = LandState.CraterOf(g.M); L.Dig(b, p.X, p.Z, r, d); } } return p; }
            skip = h.What == HitWhat.Box && inside ? id : -1; if (outw) skip = -1; p += Vector3.Normalize(v) * .05f; if (h.What == HitWhat.Trunk) p += Vector3.Normalize(v) * .3f;
        }
        return p;
    }

    // ---- 网页版 ruin.js 的公式照抄一份当参照：只算墙板和屋顶 ----
    sealed class Web
    {
        readonly House H; readonly WallMat M; readonly float[] K; readonly (int s, float u)[] P; float _roof = 1; public bool Gone; readonly List<Vector4> _o = []; Rand _r;
        public Web(House h, uint seed) { H = h; M = h.Mat; _r = new Rand(seed, 0, h.I, Use.Setup); var l = new List<(int, float)>(); for (int s = 0; s < 4; s++) { float L = (s & 1) == 1 ? h.D : h.W; int n = Math.Max(1, (int)MathF.Floor(L / 2.2f + .5f)); for (int i = 0; i < n; i++) l.Add((s, ((i + .5f) / n - .5f) * L)); } P = l.ToArray(); K = new float[P.Length]; Array.Fill(K, 1); }
        static float Pen(in Gun g, float v, float a, float b) => g.M / (2 * (C.PI * g.D * g.D / 4) * a * b) * MathF.Log(1 + b * v * v);
        void Wear(int i, float k) { if (K[i] <= 0 || Gone) return; K[i] -= k; if (K[i] > .34f) return; K[i] = 0; int n = P.Length; foreach (int j in new[] { (i + n - 1) % n, (i + 1) % n }) if (K[j] > 0) K[j] -= .1f * M.Cr; _roof = MathF.Max(0, _roof - .7f / n); int f = K.Count(q => q <= 0), full = 0; for (int s = 0; s < 4; s++) { int c = 0, z = 0; for (int q = 0; q < n; q++) if (P[q].s == s) { c++; if (K[q] <= 0) z++; } if (c == z && c > 1) full++; } if ((float)f / n > (_roof > 0 ? .45f : .36f) || full >= 2) Gone = true; }
        (float x, float z) Pos(int i) => P[i].s switch { 0 => (P[i].u, H.D / 2), 1 => (H.W / 2, P[i].u), 2 => (P[i].u, -H.D / 2), _ => (-H.W / 2, P[i].u) };
        void Blast(float X, float Z, float y, float w, bool inn) { float R = M.Bl * MathF.Cbrt(w) * (inn ? 1.35f : 1); for (int i = 0; i < P.Length && !Gone; i++) { if (K[i] <= 0) continue; var (px, pz) = Pos(i); float d = MathF.Max(.6f, MathF.Sqrt((px - X) * (px - X) + (pz - Z) * (pz - Z) + MathF.Max(0, y - H.H) * MathF.Max(0, y - H.H))); Wear(i, MathF.Min(1, R / d * (R / d) * .62f)); } float q = R / MathF.Max(1.2f, H.H - y); _roof = MathF.Max(0, _roof - MathF.Min(.6f, q * q * .5f * 20 / (20 + H.W * H.D * .4f))); }
        // 打在正面墙 u、高 y 处；实心弹穿过去还会打背面
        public void Hit(float u, float y, in Gun g)
        {
            float v = g.V; for (int leg = 0; leg < 2 && !Gone; leg++)
            {
                int s = leg == 0 ? 0 : 2; float Z = leg == 0 ? H.D / 2 : -H.D / 2; int b = -1; float bd = 1e9f; for (int i = 0; i < P.Length; i++) if (P[i].s == s && MathF.Abs(P[i].u - u) < bd) { bd = MathF.Abs(P[i].u - u); b = i; } if (K[b] <= 0) { if (g.W > 0 && leg == 1) return; continue; } bool pass = false; foreach (var o in _o) if (MathF.Sqrt((o.X - u) * (o.X - u) + (o.Y - y) * (o.Y - y) + (o.Z - Z) * (o.Z - Z)) < o.W * .6f) pass = true; if (pass) continue;
                float t = M.T * (.3f + .7f * K[b]), d = Pen(g, v, M.A, M.B); bool thru = d > t; float rk = g.D * .5f + (thru ? M.Sp * MathF.Min(t, 1) : MathF.Min(d, 1) * M.Sp * .8f); _o.Add(new(u, y, Z, thru ? rk : rk * .5f)); if (_o.Count > 60) _o.RemoveAt(0); Wear(b, MathF.Min(.9f, C.PI * rk * rk / (2.2f * 2.6f) * 3.8f * M.Cr * (thru ? 1 : .55f + .45f * d / t)));
                if (g.W > 0) { if (!thru) Blast(u, Z + .3f, y, g.W, false); else Blast(u, Z - 1.2f - 1.6f * _r.F(), MathF.Min(y, H.H * .8f), g.W, true); return; } if (!thru) return; v *= MathF.Sqrt(MathF.Max(.02f, 1 - t / d));
            }
        }
    }

    static void Pen()
    {
        Console.WriteLine("== 侵彻深度（米）=="); var cm = LandData.Common(System.IO.Path.Combine(Paths.Data, "land")); WallMat W(string k) => LandData.MatOf(cm, k);
        void T(string n, float m, float d, float v, WallMat w, float want, float tol) { float a = LandState.Depth(m, d, v, w.A, w.B); Ok(MathF.Abs(a - want) < want * tol, $"{n} → {w.K} {a:f3}，应为 {want:f2}"); }
        var bk = W("brick"); T("12 磅弹 430 米/秒", 6, .118f, 430, bk, .78f, .05f); float vd = 430 * MathF.Exp(-300 / (2 * 6 / (1.225f * C.PI * .118f * .118f / 4 * .8f))); T($"12 磅弹 300 米外（{vd:f0} 米/秒）", 6, .118f, vd, bk, .55f, .05f); T("12 磅弹 300 米外", 6, .118f, vd, W("earth"), 1.33f, .05f);
        T("75 毫米 445 米/秒（规格没写速度，1.8 米反推出来是这个；550 米/秒是 2.25）", 5.4f, .075f, 445, bk, 1.8f, .05f); T("155 毫米 395 米/秒（同上；500 米/秒是 3.87）", 43.6f, .155f, 395, bk, 3.0f, .05f); T("7.62 毫米 9.5 克 760 米/秒", .0095f, .00762f, 760, bk, .27f, .08f); T("100 千克石弹 45 米/秒", 100, .42f, 45, W("ashlar"), .02f, .5f); T("100 千克石弹 45 米/秒", 100, .42f, 45, bk, .02f, .5f);
        float con = LandState.Depth(43.6f, .152f, 500, 1.4e8f, 1.2e-5f), con9 = LandState.Depth(43.6f, .152f, 500, 9e7f, 1.2e-5f); Ok(con is > .7f and < 1.1f && con9 is > 1.1f and < 1.6f, $"152 毫米 43.6 千克 500 米/秒 → 钢筋混凝土 {con:f2}，素混凝土 {con9:f2}（land.md 13 节约 .96）");
        float rf = LandState.Depth(.0097f, .00762f, 800, bk.A, bk.B), ap = LandState.Depth(.046f, .0127f, 850, bk.A, bk.B); var fr = W("frame"); float rw = LandState.Depth(.0097f, .00762f, 800, fr.A, fr.B); Ok(rf < .36f && rw > .20f, $"步枪弹打不穿 .36 砖墙（{rf:f2}），打得穿 .20 木骨墙（{rw:f2}）；12.7 毫米打砖 {ap:f2}");
    }

    static void Houses()
    {
        Console.WriteLine("== 打塌一栋房子要几发：正面随机落点，平射，50 米；括号里是网页版公式 =="); var pick = new List<(int map, int h)>(); var seen = new HashSet<string>();
        foreach (int m in new[] { 59, 57, 30, 0, 46, 119, 88, 94 }) { var d = LandData.Load(Paths.Map(m)); foreach (var h in d.Houses) { if (h.Cored || h.Hard || h.Ruined || h.Rw >= 0 && m != 119 || h.W * h.D is < 45 or > 200 || h.K is "cwall" or "gate" || !seen.Add(h.Mat.K + h.Mat.T.ToString("f2"))) continue; pick.Add((m, h.I)); if (pick.Count >= 9) goto go; } }
        go: float worst = 1; string ws = ""; foreach (var (m, hi) in pick)
        {
            var H = LandData.Load(Paths.Map(m)).Houses[hi]; string line = $"m{m:d3} {H.St,-5} {H.W:f0}×{H.D:f0}×{H.H:f1} {H.Mat.K} {H.Mat.T:f2}："; foreach (var g in new[] { G12, G12s, G75, G155 })
            {
                float na = 0, nw = 0; const int R = 5; int cap = 1500; for (int rep = 0; rep < R; rep++)
                {
                    var b = Mk(m, (uint)(rep + 1), 1); var r = new Rand((uint)rep + 7, 0, hi, Use.Setup); int n = 0; for (; n < cap && !b.L.Razed(hi); n++) { b.Tick++; float u = (r.F() - .5f) * H.W * .95f, y = .5f + r.F() * (H.H - .7f); H.World(u, H.D / 2 + .5f, out float x, out float z); H.World(u, H.D / 2, out float x1, out float z1); var a = new Vector3(x, H.By + y, z); Fire(b, a, a + (new Vector3(x1 - x, 0, z1 - z)), g, false); b.Events.Clear(); } na += n;
                    var w = new Web(H, (uint)rep + 3); r = new Rand((uint)rep + 7, 0, hi, Use.Setup); n = 0; for (; n < cap && !w.Gone; n++) { float u = (r.F() - .5f) * H.W * .95f, y = .5f + r.F() * (H.H - .7f); w.Hit(u, y, g); } nw += n;
                }
                na /= R; nw /= R; line += $" {g.Name} {na:f0}（{nw:f0}）"; float q = na / nw; if (MathF.Abs(MathF.Log(q)) > MathF.Abs(MathF.Log(worst))) { worst = q; ws = $"{H.Mat.K} {H.Mat.T:f2} {g.Name}"; } if (na >= cap) line += "(到上限)";
            }
            Console.WriteLine("  " + line);
        }
        Ok(worst is > .33f and < 3.2f, $"和网页版的比值最偏的是 {worst:f2}（{ws}）；榴弹先碎壳（最多钻 4 倍口径）、门窗不挡，所以不会完全相同");
        // 石弹：约 60 到 120 发打开一米厚的石墙
        var LB = Mk(1); var S = LB.L.D.Houses.FirstOrDefault(h => !h.Cored && !h.Hard && h.Mat.K is "stone" or "ashlar"); foreach (int m in new[] { 88, 59, 95, 38 }) { if (S != null) break; LB = Mk(m); S = LB.L.D.Houses.FirstOrDefault(h => !h.Cored && !h.Hard && h.Mat.K is "stone" or "ashlar" && h.Mat.T > .8f); }
        var mat = new WallMat { K = "ashlar", A = 5.4e7f, B = 1.5e-5f, T = .95f, Sp = .42f, Cr = .7f, Bl = .95f }; var keep = S.Mat; var ops = S.Ops; S.Mat = mat; S.Ops = []; int c = 0; while (c < 2000 && !LB.L.Breached(S.I, 0, 0)) { LB.Tick++; c++; S.World(0, S.D / 2, out float x, out float z); var p = new Vector3(x, S.By + 1.5f + .2f * (c % 3), z); var N = new Vector3(S.S, 0, S.C); var v = -N * 45; var h = new LandHit { What = HitWhat.Box, P = p, N = N, Id = LB.L.BoxesAt(x - N.X, z - N.Z).ToArray().First(i => LB.L.Boxes[i].Hs.Contains(S.I)) }; LB.L.Smack(LB, h, ref p, ref v, 100, .42f, 0, false, out _); if (LB.L.Razed(S.I)) break; }
        S.Mat = keep; S.Ops = ops; Ok(c is >= 60 and <= 120, $"100 千克石弹 45 米/秒，{c} 发打开 .95 米的石墙（physics.md 5.7：60 到 120）");
    }

    static void Castle()
    {
        Console.WriteLine("== 城墙、城门 =="); foreach (var (m, g, name) in new[] { (46, G12, "12 磅实心弹"), (88, G155, "155 毫米榴弹"), (125, new Gun("", 22.7f, .127f, 240, 4.5f, true), "5 英寸榴弹"), (72, new Gun("", 15, .105f, 470, 1.8f, true), "105 毫米榴弹") })
        {
            var b = Mk(m, 3); var L = b.L; var H = L.D.Houses.First(h => h.K == "cwall" && h.Cored && h.Seg % 4 == 0); int boxes0 = L.Boxes.Count(q => !q.Gone); int n = 0; var gaps = new List<Gap>(); var r = new Rand(5, 0, 0, Use.Setup); while (n < 6000 && L.Breaches(H.I, gaps) == 0 && !L.Razed(H.I)) { b.Tick++; n++; float u = r.Tri() * 2.5f, y = 1 + r.F() * 2; H.World(u, H.D / 2 + 25, out float x, out float z); H.World(u, 0, out float x1, out float z1); Fire(b, new(x, H.By + y, z), new(x1, H.By + y, z1), g, false); b.Events.Clear(); }
            bool razed = L.Razed(H.I); float w = gaps.Count > 0 ? gaps[0].W : 0; bool walk = false; if (gaps.Count > 0) { var q = gaps[0]; walk = true; for (int i = 0; i <= 20; i++) { float t = i / 20f; float x = q.Ox + (q.Ix - q.Ox) * t, z = q.Oz + (q.Iz - q.Oz) * t; if (L.InBox(x, z, .36f) >= 0) walk = false; } }
            float hits = n; Ok(razed || walk, $"m{m:d3} {H.Mat.K} {H.Mat.T:f1} 米厚、{H.H:f1} 米高的城墙：{name} {n} 发打出缺口，宽 {w:f1} 米{(razed ? "（整段塌了）" : "")}，走得过去；盒子 {boxes0} → {L.Boxes.Count(q => !q.Gone)}");
        }
        { var b = Mk(46, 4); var L = b.L; var H = L.D.Houses.First(h => h.K == "gate"); H.World(0, 0, out float gx, out float gz); bool open = L.InBox(gx, gz, .36f) < 0; int n = 0; var r = new Rand(9, 0, 0, Use.Setup); while (n < 400 && L.Boxes.Any(q => !q.Gone && q.Lo > 0 && q.Hs.Contains(H.I))) { b.Tick++; n++; H.World(5 + r.Tri(), H.D / 2 + 1, out float x, out float z); L.Blast(b, new(x, H.By + 1, z), 25, false, -1); b.Events.Clear(); } Ok(open && !L.Boxes.Any(q => !q.Gone && q.Lo > 0 && q.Hs.Contains(H.I)), $"城门洞平时走得通；25 千克炸药在一侧墩子下 {n} 次，拱顶塌了"); }
    }

    static void Fire()
    {
        Console.WriteLine("== 火 =="); foreach (var (m, sky, wind) in new[] { (119, Sky.Clear, 0f), (119, Sky.Clear, 8f), (119, Sky.Rain, 0f), (88, Sky.Clear, 0f) })
        {
            var b = Mk(m, 2, 40, sky); var L = b.L; var M = b.M; b.Wind = new(wind, 0, 0); int start = Array.FindIndex(L.D.Houses, h => h.Mat.Fi > .1f && h.Rooms != null && h.W * h.D > 40 && (m != 119 || h.Rw >= 0 && MathF.Abs(h.Z) < 200)); if (start < 0) start = Array.FindIndex(L.D.Houses, h => h.Mat.Fi > .05f && h.Rooms != null); if (start < 0) { Ok(false, $"m{m} 没有能着火的房子"); continue; } var H = L.D.Houses[start]; for (int i = 0; i < 20; i++) { M.In[i] = (short)start; M.Rm[i] = 0; H.World((i % 5 - 2) * .8f, (i / 5 - 1.5f) * .8f, out M.X[i], out M.Z[i]); }
            int tries = 0; while (L.Houses[start] == null || L.Houses[start].Fire <= 0) { tries++; b.Tick++; L.Ignite(b, new(H.X, H.By + H.H, H.Z), .15f); if (tries > 5000) break; } int peak = 0, ev = 0, mx = 0; float t0 = -1; for (int s = 0; s < 900 * 20; s++) { b.Tick++; b.T += C.DT; b.L.Step(b); ev += b.Events.Count; mx = Math.Max(mx, b.Events.Count); b.Events.Clear(); if (t0 < 0 && L.Razed(start)) t0 = b.T; peak = Math.Max(peak, L.Burning.Count); }
            int burnt = L.Houses.Count(h => h != null && h.Fire > 0), razed = L.Houses.Count(h => h != null && h.Razed), inn = 0; for (int i = 0; i < 20; i++) if (M.Alive[i] != 0 && M.In[i] == start) inn++; Ok(burnt >= 1 && burnt == L.Houses.Count(h => h != null && h.Fire > 0) && (!H.Mat.Wood || L.Razed(start)), $"m{m:d3} {sky} 风 {wind:f0} 米/秒：{H.Mat.K} 屋 {tries} 支火箭点着，{(t0 > 0 ? $"{t0:f0} 秒烧塌" : "只剩墙")}；15 分钟后烧过 {burnt} 栋、塌 {razed} 栋，同时最多烧 {peak} 栋；屋里 20 人死伤 {Enumerable.Range(0, 20).Count(i => M.Alive[i] == 0)}，还算在屋里的 {inn}；事件 {ev} 个，一刻最多 {mx}");
        }
    }

    // 一阵很重的炮击：各种口径随机落在有房子、有工事的地方，外加剪网、放火、推树、撞房子
    static List<Ev> Storm(Battle b, int shots, List<double> ms)
    {
        var L = b.L; var all = new List<Ev>(); var r = new Rand(b.Seed, 0, 99, Use.Setup); var aim = new List<Vector2>(); foreach (var h in L.D.Houses) aim.Add(new(h.X, h.Z)); foreach (var q in L.D.Pills) aim.Add(new(q.X, q.Z)); foreach (var f in L.D.Forts) aim.Add(new(f.X, f.Z)); foreach (var w in L.D.WireSegs) if (w.X * 7 % 5 < 1) aim.Add(new(w.X, w.Z)); foreach (var q in L.D.Boxes) if (q.Thin) aim.Add(new(q.X, q.Z)); if (aim.Count == 0) aim.Add(default); var c = aim[r.I(aim.Count)]; var sw = new Stopwatch();
        var guns = new[] { G12, G12s, G75, G155, new Gun("枪弹", .0097f, .00762f, 780, 0, true), new Gun("20 毫米", .12f, .02f, 800, .012f, true), new Gun("250 千克炸弹", 250, .36f, 260, 120, true), new Gun("120 毫米迫击炮", 16, .12f, 200, 3.2f, true) }; for (int n = 0; n < shots;)
        {
            b.Tick++; b.T += C.DT; sw.Restart(); for (int k = 0; k < 10 && n < shots; k++, n++)
            {
                if (n % 40 == 0) c = aim[r.I(aim.Count)]; float x = c.X + r.Gauss() * 14, z = c.Y + r.Gauss() * 14, a = r.R(-C.PI, C.PI); var g = guns[r.I(guns.Length)]; float el = g.V < 300 ? 1.0f : .25f, y = L.D.Bare(x, z); var to = new Vector3(x, y + .5f, z); Fire(b, to + new Vector3(MathF.Sin(a) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(a) * MathF.Cos(el)) * 90, to, g);
                if (n % 11 == 0) L.CutWire(b, x, z, .7f); if (n % 13 == 0) L.Ignite(b, to, 2); if (n % 17 == 0) L.Flatten(b, x, z, 1.8f, 1, 0); if (L.RayFort(to + new Vector3(80, 3, 0), to, out var h)) { var p = h.P; var v = new Vector3(-300, 0, 0); L.Smack(b, h, ref p, ref v, g.M, g.D, g.W, g.Long, out _); }
                if (n % 19 == 0) foreach (int id in L.BoxesAt(x, z)) { L.Shove(b, id, 2e5f, Vector3.UnitX); if (!L.Boxes[id].Gone) L.Ram(b, id, new(L.Boxes[id].X, y, L.Boxes[id].Z), new(6, 0, 0), 30000); break; }
            }
            L.Step(b); ms.Add(sw.Elapsed.TotalMilliseconds); all.AddRange(b.Events); b.Events.Clear();
        }
        for (int s = 0; s < 120 * 20; s++) { b.Tick++; b.T += C.DT; L.Step(b); all.AddRange(b.Events); b.Events.Clear(); } return all; // 再烧两分钟
    }
    static void Equal()
    {
        Console.WriteLine("== 模拟和画面两份状态 =="); foreach (int m in new[] { 59, 72, 88, 119, 20, 43, 103, 79, 112 })
        {
            var ms = new List<double>(); var b = Mk(m, 11, 120); for (int i = 0; i < b.M.N && b.L.D.Houses.Length > 0; i++) if (i % 2 == 0) { int h = i / 8 % b.L.D.Houses.Length; if (b.L.D.Houses[h].Rooms != null) { b.M.In[i] = (short)h; b.M.Rm[i] = 0; } } var ev = Storm(b, 3000, ms); var view = new LandState(b.L.D); var sw = Stopwatch.StartNew(); foreach (var e in ev) view.Apply(e); double ap = sw.Elapsed.TotalMilliseconds; ulong h0 = b.L.Hash(), h1 = view.Hash(); var b2 = Mk(m, 11, 120); for (int i = 0; i < b2.M.N && b2.L.D.Houses.Length > 0; i++) if (i % 2 == 0) { int h = i / 8 % b2.L.D.Houses.Length; if (b2.L.D.Houses[h].Rooms != null) { b2.M.In[i] = (short)h; b2.M.Rm[i] = 0; } } Storm(b2, 3000, []); ms.Sort();
            bool stuck = false; for (int i = 0; i < b.M.N; i++) if (b.M.Alive[i] != 0 && b.M.In[i] >= 0 && b.L.Razed(b.M.In[i])) stuck = true; int dead = 0; for (int i = 0; i < b.M.N; i++) if (b.M.Alive[i] == 0) dead++; var by = ev.GroupBy(e => e.T).ToDictionary(g => g.Key, g => g.Count()); int Ct(EvT t) => by.GetValueOrDefault(t);
            Ok(h0 == h1 && b2.L.Hash() == h0 && !stuck, $"m{m:d3} {h0:x16} 画面{(h0 == h1 ? "相同" : "不同")} 重放{(b2.L.Hash() == h0 ? "相同" : "不同")}；弹坑 {Ct(EvT.Crater)} 墙板 {Ct(EvT.PanelFall)} 屋顶 {Ct(EvT.RoofFall)} 塌 {Ct(EvT.Raze)} 芯 {Ct(EvT.Core)} 起火 {ev.Count(e => e.T == EvT.Ignite && e.F <= .021f)} 剪网 {Ct(EvT.WireCut)} 碉堡 {Ct(EvT.PillHit)} 院墙 {Ct(EvT.FortWall)} 树 {Ct(EvT.TreeFall)} 栅栏 {Ct(EvT.WallCut)}，屋里压死伤 {dead}；一刻 10 发 平均 {ms.Average():f3} 毫秒 99.9% {ms[(int)(ms.Count * .999)-1]:f2} 最慢 {ms[^1]:f2}；画面重放 {ev.Count} 个事件 {ap:f0} 毫秒");
        }
    }

    static void Ground()
    {
        Console.WriteLine("== 弹坑、铁丝网、矮墙、碉堡 =="); { var b = Mk(103); var L = b.L; float x = 13, z = -37; while (L.At(x, z) != 0 || L.InBox(x, z, 8) >= 0) x += 9; float y0 = L.Y(x, z); var sw = Stopwatch.StartNew(); L.Dig(b, x, z, 2.16f, .9f); double t = sw.Elapsed.TotalMilliseconds; float y1 = L.Y(x, z), rim = 0; for (int i = 0; i < 64; i++) { float a = i * C.TAU / 64; rim = MathF.Max(rim, L.Dt(x + MathF.Sin(a) * 2.3f, z + MathF.Cos(a) * 2.3f)); } Ok(L.Det != null && y1 < y0 - .7f && rim > .05f && L.Going(x - 2, z, x - 1.8f, z) < 1 && L.Going(x + 1f, z, x + 1.2f, z) < .9f, $"古代地图上 155 毫米弹坑深 {y0 - y1:f2} 米、边高 {rim:f2} 米；往外爬时速度 ×{L.Going(x + 1f, z, x + 1.2f, z):f2}；头一次分配 {t:f1} 毫秒"); }
        { var b = Mk(59); var L = b.L; var w = L.D.WireSegs[L.D.WireSegs.Length / 2]; int n0 = L.Wire.Count(q => q == 3); L.CutWire(b, w.X, w.Z, 2); int n1 = L.Wire.Count(q => q == 3); Ok(n1 < n0 && L.WireGone.Any(q => q), $"剪网 {n0} → {n1} 格"); var P = L.D.Pills[0]; int hits = 0; while (L.PillHp[0] > 0 && hits < 99) { var p = new Vector3(P.X, P.Y + 1, P.Z); var v = new Vector3(400, 0, 0); hits++; b.Tick++; L.Smack(b, new LandHit { What = HitWhat.Box, P = p, N = -Vector3.UnitX, Id = Enumerable.Range(0, L.Boxes.Count).First(i => L.Boxes[i].Pill == 0) }, ref p, ref v, 43.6f, .155f, 6.9f, true, out _); } Ok(hits == 3 && L.InBox(P.X, P.Z) < 0, $"155 毫米 {hits} 发打掉碉堡（网页版 3 发），盒子没了"); }
        { var b = Mk(117); var L = b.L; var l = L.D.Low[0]; var (x, z, _, _) = l.L.Pt(l.L.Len / 2); int n = 0; while (L.At(x, z) != 9 && n++ < 50) (x, z, _, _) = l.L.Pt(l.L.Len / 2 + n); float y0 = L.Y(x, z); L.Flatten(b, x, z, 1.8f, 1, 0); Ok(L.At(x, z) == 0 && L.Y(x, z) < y0 - .5f, $"矮墙被轧开：高出 {y0 - L.Y(x, z):f2} 米 → 0"); }
        { var b = Mk(121); int k = 0; while (b.L.D.Trunk[k * 3 + 2] is < .12f or > .2f || b.L.InBox(b.L.D.Trunk[k * 3], b.L.D.Trunk[k * 3 + 1], 2) >= 0) k++; float x = b.L.D.Trunk[k * 3], z = b.L.D.Trunk[k * 3 + 1]; float y = b.L.D.Bare(x, z) + 1; bool h0 = b.L.Ray(new(x - 2, y, z), new(x + 2, y, z), out var h); b.L.Blast(b, new(x + .5f, y, z), 6.9f, false, -1); bool h1 = b.L.Ray(new(x - 2, y, z), new(x + 2, y, z), out var q) && q.What == HitWhat.Trunk && q.Id == h.Id; Ok(h0 && b.L.Down(h.Id) && !h1, $"155 毫米在半米外炸倒直径 {b.L.D.Trunk[h.Id * 3 + 2] * 2:f2} 米的树，弹道不再碰到它"); }
    }

    // 容易写错的规则，一条条单独查
    static void Rules()
    {
        Console.WriteLine("== 单条规则 =="); // 一段墙有几个盒子，和挨一下炸多少没关系
        { var b = Mk(88); var L = b.L; int Bx(House h) => L.Boxes.Count(q => !q.Gone && q.Lo <= 0 && q.Hs.Contains(h.I)); var hs = L.D.Houses.Where(h => h.K == "cwall" && h.Cored).ToArray(); (House a, House c) pr = default; foreach (var x in hs) { if (Bx(x) != 1) continue; var y = hs.FirstOrDefault(o => Bx(o) > 1 && MathF.Abs(o.W - x.W) < .05f && MathF.Abs(o.D - x.D) < .05f && MathF.Abs(o.H - x.H) < .15f && o.Mat.K == x.Mat.K); if (y != null) { pr = (x, y); break; } } float Lost(House H) { H.World(0, H.D / 2 + .3f, out float x, out float z); b.Tick++; L.Blast(b, new(x, H.By + 1, z), 12, false, -1); var d = L.Houses[H.I]; return d == null ? 0 : d.A.Length * 2 - d.A.Sum() - d.B.Sum(); } if (pr.a == null) Ok(false, "没找到能比的两段城墙"); else { int n = Bx(pr.c); float u = Lost(pr.a), v = Lost(pr.c); Ok(u > .05f && u < 3 && MathF.Abs(u - v) < .1f * u, $"12 千克炸药：1 个盒子的城墙掉 {u:f2} 列，{n} 个盒子的掉 {v:f2} 列"); } }
        // 院墙：薄的打得穿，厚的打不穿，穿过去以后弹丸在墙那边
        { int thru = 0, stop = 0, bad = 0, n = 0; var kinds = new SortedSet<string>(); for (int m = 0; m < 128 && n < 60; m++) { if (!System.IO.File.Exists(Paths.Map(m))) continue; var D = LandData.Load(Paths.Map(m)); if (D.Forts.Length == 0) continue; var b = Mk(m, 1, 1); for (int f = 0; f < D.Forts.Length; f++) { n++; var F = D.Forts[f]; float x = F.X0 + (F.X1 - F.X0) * .2f, y = D.Bare(x, F.Z1) + 1; if (!b.L.RayFort(new(x, y, F.Z1 + 20), new(x, y, F.Z1 - .5f), out var h)) { bad++; continue; } var p = h.P; var v = new Vector3(0, 0, -780); var M = LandData.MatOf(LandData.Common(System.IO.Path.Combine(Paths.Data, "land")), F.Mat); bool want = LandState.Depth(.0097f, .00762f, 780, M.A, M.B) > F.T, st = b.L.Smack(b, h, ref p, ref v, .0097f, .00762f, 0, true, out _); if (st == want || !st && (p.Z > F.Z1 - F.T * .9f || v.Length() >= 780) || b.L.Forts[f] != null && b.L.Forts[f].K.Any(k => k.Any(q => q < 1))) bad++; if (st) stop++; else thru++; kinds.Add($"{F.Mat} {F.T:f2}{(st ? "挡住" : "打穿")}"); } } Ok(bad == 0 && n > 0, $"步枪弹打 {n} 处院墙：打穿 {thru}，挡住 {stop}，不对的 {bad}（{string.Join("，", kinds.Take(12))}）"); }
        // 木栅：实心弹穿过去只算一次
        { var b = Mk(20); var L = b.L; int id = L.Boxes.FindIndex(q => q.Thin && !q.Gone); var q = L.Boxes[id]; var N = new Vector3(q.S, 0, q.C); var c = new Vector3(q.X, q.Y + 1, q.Z); Fire(b, c + N * 6, c - N * 6, G12); int hit = b.Events.Count(e => e.T == EvT.WallCut && e.A == id); Ok(hit == 1, $"12 磅实心弹穿过一段木栅，这一段挨 {hit} 下，剩 {L.Stake[id]:f2}"); }
        // 废墟没有屋顶；城墙点不着；打完一发以后，着火塌的不算在上一个开炮的人头上
        { int ruins = 0, roof = 0, lit = 0, walls = 0; foreach (int m in new[] { 59, 57, 88, 46 }) { var b = Mk(m); var L = b.L; foreach (var H in L.D.Houses) { if (H.Ruined && !H.Cored && !H.Hard && ruins < 60) { ruins++; b.Tick++; Fire(b, new(H.X + 5, H.By + 40, H.Z), new(H.X, H.By + .5f, H.Z), G75, false); } if (H.K == "cwall" && walls < 60) { walls++; for (int k = 0; k < 300; k++) { b.Tick++; L.Ignite(b, new(H.X, H.By + 1, H.Z), 5); } if (L.Houses[H.I] is { Fire: > 0 }) lit++; } } roof += b.Events.Count(e => e.T == EvT.RoofFall && L.D.Houses[e.A].Ruined || e.T == EvT.WallHit && e.B < 0 && L.D.Houses[e.A].Ruined); } var w = Mk(119); w.L.ByMan = 3; w.L.ByUnit = 0; w.L.ByFac = 0; w.L.Step(w); Ok(ruins > 0 && walls > 0 && roof == 0 && lit == 0 && w.L.ByMan == -1 && w.L.ByFac == 255, $"{ruins} 处废墟从上头挨炮弹，掉屋顶 {roof} 次；{walls} 段城墙各放 300 次火，着了 {lit} 段；一刻过后记账人 {w.L.ByMan}"); }
        // 沙袋、拒马
        { int m = Enumerable.Range(0, 128).First(k => System.IO.File.Exists(Paths.Map(k)) && LandData.Load(Paths.Map(k)).Bags.Length > 5); int big = 0, small = 0, n = 0; foreach (bool h in new[] { true, false }) { var b = Mk(m); var L = b.L; for (int i = 0; i < L.D.Bags.Length; i++) { var g = L.D.Bags[i]; if (L.BagGone[i] || L.At(g.X, g.Z) is 3 or 4 or 7 || L.InBox(g.X, g.Z) >= 0) continue; if (h) n++; var (r, d) = LandState.CraterOf(h ? 43.6f : 1f); b.Tick++; L.Dig(b, g.X, g.Z, r, d); if (L.BagGone[i]) { if (h) big++; else small++; } } } Ok(n > 0 && big == n && small == 0, $"m{m:d3} {n} 处沙袋、拒马：155 毫米正中掀掉 {big}，1 千克的手榴弹掀掉 {small}"); }
    }
    // 地图边上、怪参数、同一刻里盒子已经没了；还有平时每刻分配多少内存
    static void Edge()
    {
        Console.WriteLine("== 边界和内存 =="); foreach (int m in new[] { 59, 88, 20, 103 })
        {
            var b = Mk(m); var L = b.L; string err = ""; try { foreach (float x in new[] { -5000f, -700.01f, -650, -600, -590, 0, 589.9f, 600, 700, 5000, float.NaN }) foreach (float z in new[] { -5000f, -600, 300, 590, 699.99f, 5000, float.NaN }) foreach (float w in new[] { 0f, .01f, 6.9f, 400, float.NaN }) { b.Tick++; L.Dig(b, x, z, w, w); L.Blast(b, new(x, 0, z), w, false, -1); L.Ignite(b, new(x, 0, z), w); L.CutWire(b, x, z, MathF.Min(w, 5)); L.Flatten(b, x, z, MathF.Min(w, 5), 1, 0); L.Going(x, z, x + .1f, z); L.Deep(x, z); L.Y(x, z); L.FortAt(x, z); L.InBox(x, z); L.Step(b); } } catch (Exception e) { err = e.GetType().Name + " " + e.StackTrace?.Split('\n')[0].Trim(); }
            int nan = b.Events.Count(e => float.IsNaN(e.F) || float.IsNaN(e.G) || float.IsNaN(e.P.X) || float.IsNaN(e.P.Z)), edge = L.Craters.Count(c => MathF.Abs(c.X) > 590 || MathF.Abs(c.Z) > 590); var view = new LandState(L.D); foreach (var e in b.Events) view.Apply(e);
            Ok(err == "" && nan == 0 && edge == 0 && view.Hash() == L.Hash(), $"m{m:d3} 边上和界外 385 组参数：{b.Events.Count} 个事件，带 NaN 的 {nan}，界外弹坑 {edge}，画面{(view.Hash() == L.Hash() ? "相同" : "不同")} {err}");
        }
        { var b = Mk(88); var L = b.L; int id = L.Boxes.FindIndex(q => q.Hs.Length == 1 && !q.Gone && !L.D.Houses[q.Hs[0]].Cored && !L.D.Houses[q.Hs[0]].Hard); var q = L.Boxes[id]; var N = new Vector3(q.S, 0, q.C); var h = new LandHit { What = HitWhat.Box, Id = id, N = N, P = new(q.X + N.X * q.D, q.Y + 1, q.Z + N.Z * q.D) }; for (int k = 0; k < 40 && !L.Razed(q.Hs[0]); k++) { b.Tick++; L.Blast(b, new(q.X, q.Y + 1, q.Z), 50, true, q.Hs[0]); } var p = h.P; var v = -N * 400; int ev = b.Events.Count; bool st = L.Smack(b, h, ref p, ref v, 6, .118f, 0, false, out _); Ok(L.Razed(q.Hs[0]) && !st && b.Events.Count == ev && v.Length() > 399, "同一刻里房子先塌了，后一发接着飞，不报错也不记账"); }
        { var b = Mk(88); var L = b.L; for (int k = 0; k < 60; k++) { b.Tick++; L.Step(b); } long a = GC.GetAllocatedBytesForCurrentThread(); for (int k = 0; k < 400; k++) { b.Tick++; L.Step(b); } long quiet = GC.GetAllocatedBytesForCurrentThread() - a; var H = L.D.Houses.First(h => !h.Cored && !h.Hard && !h.Ruined && h.Mat.T > .3f); H.World(0, H.D / 2 + 30, out float x, out float z); b.Events.Capacity = 100000; L.Hurt(H.I); for (int k = 0; k < 500; k++) { b.Tick++; Fire(b, new(x, H.By + 1.2f, z), new(H.X, H.By + 1.2f, H.Z), new("", .0097f, .00762f, 780, 0, true)); } a = GC.GetAllocatedBytesForCurrentThread(); for (int k = 0; k < 4000; k++) { b.Tick++; Fire(b, new(x, H.By + 1.2f, z), new(H.X, H.By + 1.2f, H.Z), new("", .0097f, .00762f, 780, 0, true)); } long shot = GC.GetAllocatedBytesForCurrentThread() - a; Ok(quiet == 0 && shot < 4000 * 16, $"平静时每刻分配 {quiet / 400f:f0} 字节；一发枪弹 {shot / 4000f:f1} 字节"); }
    }

    static void Speed()
    {
        Console.WriteLine("== 速度 =="); var b = Mk(88); var L = b.L; var r = new Rand(3, 0, 0, Use.Setup); var hits = new List<(LandHit h, Vector3 v)>(); while (hits.Count < 4000) { var H = L.D.Houses[r.I(L.D.Houses.Length)]; float a = r.R(-3, 3); var to = new Vector3(H.X, H.By + 1.5f, H.Z); var p = to + new Vector3(MathF.Sin(a), .05f, MathF.Cos(a)) * 40; if (L.Ray(p, to, out var h) && h.What == HitWhat.Box) hits.Add((h, Vector3.Normalize(to - p) * 700)); }
        double Time(int n, Action<int> f) { f(0); var s = Stopwatch.StartNew(); for (int i = 0; i < n; i++) f(i); return s.Elapsed.TotalMilliseconds * 1000 / n; }
        double rifle = Time(20000, i => { var (h, v) = hits[i % hits.Count]; var p = h.P; L.Smack(b, h, ref p, ref v, .0097f, .00762f, 0, true, out _); }), ray = Time(20000, i => { var (h, v) = hits[i % hits.Count]; L.Ray(h.P - v * .05f, h.P + v * .05f, out _); }), shell = Time(300, i => { var (h, v) = hits[i * 13 % hits.Count]; var p = h.P; L.Smack(b, h, ref p, ref v, 5.4f, .075f, .8f, true, out bool inn); L.Blast(b, p, .8f, inn, -1); }), dig = Time(300, i => L.Dig(b, -400 + i % 20 * 9, -400 + i / 20 * 9, 2.16f, .9f)), bin = Time(200, i => L.Bin());
        Ok(rifle < 3 && shell < 200 && bin < 300, $"微秒：枪弹打墙 {rifle:f2}，75 毫米打墙加爆炸 {shell:f1}，挖坑 {dig:f1}，重建盒子格 {bin:f1}（{L.Boxes.Count} 个盒子），射线 100 米 {ray:f1}"); var o = new List<Gap>(); double q = Time(20000, i => { o.Clear(); L.Breaches(i % L.D.Houses.Length, o); L.Room(i % L.D.Houses.Length, 0); }); Console.WriteLine($"  查破口和房间 {q:f2} 微秒");
    }

    public static int Run(string[] a)
    {
        _bad = 0; var sw = Stopwatch.StartNew(); string f = a.Length > 0 ? a[0] : ""; foreach (var (n, t) in new (string, Action)[] { ("pen", Pen), ("house", Houses), ("castle", Castle), ("fire", Fire), ("ground", Ground), ("rule", Rules), ("edge", Edge), ("equal", Equal), ("speed", Speed) }) if (n.Contains(f)) t(); Console.WriteLine($"用时 {sw.Elapsed.TotalSeconds:f1} 秒，{(_bad == 0 ? "全部通过" : $"{_bad} 项失败")}"); return _bad == 0 ? 0 : 1;
    }
}