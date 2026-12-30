using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Era.Sim;

// 自动摆阵：1914 年以前照网页版 skirm.js 的 deploy、seat，以后照 w1_sk.js 的 deployW。每方用自己兵种那一套；同年代的摆出来要和网页版一样
public static partial class Skirmish
{
    public readonly record struct Band(float X0, float X1, float Z0, float Z1) { public bool Has(float x, float z, float e = 0) => x >= X0 + e && x <= X1 - e && z >= Z0 + e && z <= Z1 - e; } // 一方的布阵区（米）
    // 要守、要夺的地方。Fort 是围着它的院子（−1 没有）
    public readonly record struct Strong(float X, float Z, float R, string Name, int Fort);

    static bool New(Era e) => e.Modern;
    static bool AnyNew(Options o) { foreach (var s in o.Sides) if (New(GameDb.Get.Era[s.Era])) return true; return false; }
    // 守方是第几个：没有标明攻方就算第 0 个进攻。遭遇战返回 −1
    public static int Defender(Options o) { if (o.Rule != Rule.Hold || o.Sides.Count != 2) return -1; return o.Sides[1].Attacker && !o.Sides[0].Attacker ? 0 : 1; }
    static float Num(JsonElement e, int i, float d = 0) => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > i && e[i].ValueKind == JsonValueKind.Number ? e[i].GetSingle() : d;

    // 守方要守的地方：地图写明的，否则那半边头一个院子，再没有就是阵地当中
    public static Strong PointOf(LandData D, int def)
    {
        int s = def == 0 ? 1 : -1; float cx = J.F(D.Desc, "cx"); var P = J.E(D.Desc, def == 0 ? "ps" : "pn");
        if (P.ValueKind == JsonValueKind.Array) { float x = Num(P, 0), z = Num(P, 1), r = Num(P, 2); int b = -1; if (Num(P, 4) == 0) { float bd = 45; foreach (var f in D.Forts) { float d = M0.Hyp(f.X - x, f.Z - z); if (d < bd) { bd = d; b = f.I; } } } return new Strong(x, z, r > 0 ? r : 85, P.GetArrayLength() > 3 && P[3].ValueKind == JsonValueKind.String ? P[3].GetString() : def == 0 ? "南边阵地" : "北边阵地", b); }
        var F = D.Forts.Where(f => f.Z * s > -70).OrderBy(f => MathF.Abs(f.Z) + MathF.Abs(f.X - cx) * .2f).FirstOrDefault(); return F != null ? new Strong(F.X, F.Z, 82, F.Name ?? "院子", F.I) : new Strong(cx, s * 215, 85, def == 0 ? "南边阵地" : "北边阵地", -1);
    }
    // 第 i 方的布阵区。0 在南边。只要有一方是近现代，两边都用近现代的远近
    public static Band ZoneOf(Options o, int i) => ZoneOf(LandData.Load(o.Map.Path), Defender(o), AnyNew(o), i);
    static Band ZoneOf(LandData D, int def, bool modern, int i)
    {
        float w = J.F(D.Desc, "zw"), cx = J.F(D.Desc, "cx"); if (w == 0) w = 540; float x0 = MathF.Max(-585, cx - w), x1 = MathF.Min(585, cx + w); Band B(float a, float b) => i == 0 ? new(x0, x1, a, b) : new(x0, x1, -b, -a); var oz = J.E(D.Desc, "oz"); float n = 200, f = 565; if (oz.ValueKind == JsonValueKind.Array && oz.GetArrayLength() > i) { n = Num(oz[i], 0, n); f = Num(oz[i], 1, f); }
        if (def < 0 || D.Ww) return B(n, f); var P = PointOf(D, def); int d = def == 1 ? -1 : 1;
        if (modern) { float m = Math.Clamp(P.Z * d - 60, 0, n); return i == def ? B(m, f) : B(MathF.Max(n, MathF.Min(300, 260 - m)), f); }                                       // 老地图上打近现代的攻守：守方的地盘要包住据点，攻方照旧隔开 260 米以上
        float a0 = Math.Clamp(P.Z * d - 165, -40, 230); if (i == def) return B(a0, MathF.Min(565, a0 + 355)); float g = MathF.Max(200, MathF.Min(300, 270 - a0)); var hz = J.E(D.Desc, "hsz"); if (hz.ValueKind == JsonValueKind.Array) g = MathF.Min(g, Num(hz, 1) < 0 ? 250 : g); return B(g, 565);
    }
    // 看得多远：白天薄雾 290 米；夜里靠月光、星光
    public static float SightOf(Sky k, bool night) => night ? k switch { Sky.Sun => 190, Sky.Clear => 165, Sky.Mist => 85, _ => 120 } : k == Sky.Mist ? 290 : 900;

    sealed class Spot(UnitSetup u, Kind k) { public readonly UnitSetup U = u; public readonly Kind K = k; public int N => U.Men; public double X, Z; public Form F; }
    sealed class Plan { public Field W; public Band Z, Foe; public bool South; public int Role; public double Cx; public bool Col; public Func<double, double, bool> Ok; public bool Oz; } // Role：0 遭遇 1 攻 2 守

    static partial void DeployX(Options o, BattleSetup b, ref bool done)
    {
        if (b.Factions.Count != 2) return; var db = GameDb.Get; var W = Field.Of(b.MapFile); var D = W.D; int def = Defender(o); bool any = AnyNew(o), mix = New(db.Era[o.Sides[0].Era]) != New(db.Era[o.Sides[1].Era]); float cx = J.F(D.Desc, "cx"); b.Sight = SightOf(b.Sky, b.Night);
        Strong P = default; if (def >= 0) { P = PointOf(D, def); b.Point = (P.X, P.Z, P.R, P.Name); for (int i = 0; i < 2; i++) b.Factions[i].Attacker = i != def; } if (o.Sides[0].Era != o.Sides[1].Era) Shrink(b); Christen(o, b);
        for (int i = 0; i < 2; i++)
        {
            var f = b.Factions[i]; var z = ZoneOf(D, def, any, i); var e = ZoneOf(D, def, any, 1 - i); var ord = db.Nat[f.Nation].Kinds; bool nw = New(db.Era[f.Era]); var L = f.Units.Select(u => new Spot(u, db.Kind[u.Kind])).OrderBy(s => s.K.Cls == Cls.Gen ? 999 : Array.IndexOf(ord, s.K.Id)).ToList();
            float ez = (e.Z0 + e.Z1) / 2; var ok = W.Reach(cx, ez); if (D.Ww) { var ok0 = ok; ok = (x, z) => ok0(x, z) && W.Nav.Reach(NavC.Foot, (float)x, (float)z, cx, ez); } var p = new Plan { W = W, Z = z, Foe = e, South = i == 0, Role = def < 0 ? 0 : i == def ? 2 : 1, Cx = def == i ? Math.Clamp(P.X * .6 + cx * .4, -260, 260) : cx, Col = def != i && J.B(db.Nat[f.Nation].Raw, "col"), Ok = ok, Oz = !mix && J.E(D.Desc, "oz").ValueKind == JsonValueKind.Array };
            if (nw) Scatter(p, L); else { Arrange(p, L); Seat(p, L); }
            if (def == i && P.Fort >= 0 && L.Where(s => s.K.Cls == Cls.Inf).OrderByDescending(s => s.K.Skirm != 0 ? 1 : 0).ThenByDescending(s => s.K.Mor).FirstOrDefault() is { } g) { g.F = Form.Garrison; g.U.Fort = P.Fort; }  // 守院子：先派一支进去
            Settle(p, L); foreach (var s in L) { s.U.X = (float)s.X; s.U.Z = (float)s.Z; s.U.Dir = i == 0 ? C.PI : 0; s.U.Form = s.F; if (s.U.Fort >= 0) { s.U.X = D.Forts[s.U.Fort].X; s.U.Z = D.Forts[s.U.Fort].Z; } }
        }
        done = true;
    }

    // 年代不同的仗，全场超过 12000 人就把 1914 年以前的编队按比例缩小
    static void Shrink(BattleSetup b)
    {
        var db = GameDb.Get; int old = 0, nw = 0; foreach (var f in b.Factions) foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Cls is Cls.Veh or Cls.Air) continue; if (k.Modern || k.Cls == Cls.Gen) nw += u.Men; else old += u.Men; } if (old + nw <= 12000) return; float s = MathF.Max(.1f, (12000f - nw) / old);
        foreach (var f in b.Factions) foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Modern || k.Cls == Cls.Gen) continue; u.Men = k.Cls == Cls.Art ? Math.Max(1, (int)MathF.Floor(u.Men / 6f * s)) * 6 : Math.Max(k.Big != BigK.No ? 1 : 20, (int)(u.Men * s)); }
    }
    // 番号、主将、旗号：打当年那一仗就用当年的
    static void Christen(Options o, BattleSetup b)
    {
        var db = GameDb.Get; var w = Famous(o.Map, o.Sides, out int q0); bool same = o.Sides[0].Nation == o.Sides[1].Nation, diff = o.Sides[0].Era != o.Sides[1].Era;
        for (int i = 0; i < 2; i++)
        {
            var f = b.Factions[i]; var N = db.Nat[f.Nation]; int q = i == 0 ? q0 : 1 - q0; bool second = same && q == 1; if (o.Sides[i].Name == null) f.Name = w?.SideNames[q] ?? (same ? (i == 0 ? "南边的" : "北边的") + N.Name : N.Name == db.Nat[b.Factions[1 - i].Nation].Name && diff ? db.Era[f.Era].Name + "的" + N.Name : N.Name);
            var n = new Dictionary<string, int>(); foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Cls == Cls.Gen) { u.Name = w?.Gens[q] ?? J.S(J.E(N.Raw, "vs"), b.Factions[1 - i].Nation) ?? (N.Gens.Length > 2 && second ? N.Gens[2] : N.Gens.Length > 1 ? N.Gens[1] : null); continue; } int j = n.GetValueOrDefault(u.Kind); n[u.Kind] = j + 1; u.Name = (w != null ? Muster(w.Units[q], k, j) : null) ?? NameOf(f.Nation, k, j, second); }
        }
    }

    // ---------- 1914 年以前 ----------
    // 长枪与火枪间隔着排，枪阵在当中护住两边
    static List<Spot> Weave(List<Spot> r)
    {
        var P = r.Where(e => e.K.Range == 0).ToList(); var S = r.Where(e => e.K.Range != 0).ToList(); if (P.Count == 0 || S.Count == 0) return r; var o = new List<Spot>(); int p = 0, s = 0; for (int i = 0; i < r.Count; i++) o.Add(p < P.Count && (s >= S.Count || (p + .5) / P.Count <= (s + .5) / S.Count + (P.Count < S.Count ? -.01 : .01)) ? P[p++] : S[s++]); return o;
    }
    // 火炮挑看得远的高处排在最前，步兵一到三线，骑兵分两翼，散兵在前，将军居中
    static void Arrange(Plan o, List<Spot> L)
    {
        double zx0 = Math.Max(o.Z.X0, o.Cx - 290), zx1 = Math.Min(o.Z.X1, o.Cx + 290), f = o.South ? -1 : 1, fr = o.South ? o.Z.Z0 : o.Z.Z1, cx = (zx0 + zx1) / 2, wid = zx1 - zx0, D = o.Z.Z1 - o.Z.Z0; var W = o.W; var U = new List<Spot>();
        void Put(Spot e, double x, double d, Form form) { e.X = Math.Clamp(x, zx0 + 6, zx1 - 6); e.Z = Math.Clamp(fr - f * d, o.Z.Z0 + 5, o.Z.Z1 - 5); e.F = form; U.Add(e); }
        static bool Heavy(Kind c) => c.Big == BigK.Elephant || c.Scy; static bool IsSk(Kind c) => c.Skirm == 1 && (c.Range > 150 || c.Proj != null);
        var art = L.Where(e => e.K.Cls == Cls.Art).OrderByDescending(e => e.K.Range).ToList(); var van = L.Where(e => Heavy(e.K)).OrderBy(e => e.K.Scy ? 1 : 0).ToList(); var cav = L.Where(e => e.K.Cls == Cls.Cav && !Heavy(e.K)).OrderBy(e => e.K.Spd == 0 ? 1 : e.K.Spd).ToList(); var sk = L.Where(e => e.K.Cls == Cls.Inf && IsSk(e.K)).ToList(); var foot = L.Where(e => e.K.Cls == Cls.Inf && !IsSk(e.K)).ToList(); bool deep = foot.Any(e => e.K.Range == 0);
        double Lw(Spot e) => Math.Ceiling((double)e.N / e.K.Ranks) * .78;
        double Eq(double x, double d) { double z = fr - f * d, s = W.L.Y((float)x, (float)z) * .8; for (int q = -120; q <= 120; q += 120) for (int r = 250; r <= 400; r += 150) if (W.Los(x, z, 1.6f, Math.Clamp(x + q, -600, 600), fr + f * r, 1.6f)) s += 1.2; return s - Math.Abs(x - cx) * .006; }
        double sh = 0; if (o.Role == 2) { double b = -1e9; for (double s = 0; s <= Math.Max(0, D - 135); s += 9) { double v = 0; for (int i = 0; i < 9; i++) v += Eq(zx0 + wid * (i + .5) / 9, 8 + s); v -= s * .045; if (v > b) { b = v; sh = s; } } }                 // 守方可以整体后撤到更好的棱线
        var slots = new List<(double x, double w)>(); foreach (var e in art)
        {
            double w = e.N / 6 * 13, b = -1e9, bx = cx; for (double x = zx0 + w / 2; x <= zx1 - w / 2 + .1; x += 8) { bool hit = false; double near = 1e9; foreach (var q in slots) { double d = Math.Abs(q.x - x); if (d < (q.w + w) / 2 + 9) { hit = true; break; } near = Math.Min(near, d); } if (hit) continue; double s = Eq(x, 8 + sh); if (slots.Count > 0) s -= Math.Max(0, 90 - near) * .02; if (s > b) { b = s; bx = x; } }
            if (b > -1e8) { slots.Add((bx, w)); Put(e, bx, 8 + sh, Form.Battery); } else Put(e, cx, 30 + sh, Form.Battery);
        }
        double Pit(Spot e) => deep ? Math.Max(Lw(e), 14) + 8 : Math.Max(Lw(e), 24) + 13; double wing = cav.Count > 0 ? Math.Min(wid * .2, 70) : 0, W1 = wid - (foot.Count > 5 ? wing * 1.2 : wing * 2);
        // 步兵：老近卫和便宜的后备军放后面，其余一线
        var ord = foot.OrderBy(e => e.K.Cost > 1100 || e.K.Mor < 70 ? 1 : 0).ToList(); double tot = ord.Sum(Pit), a = 0; if (deep) ord = Weave(ord); double rows = Math.Max(ord.Count >= 5 ? 2 : 1, Math.Ceiling(tot / W1)), cap = tot / rows * (rows > 1 ? deep ? 1.3 : 1.22 : 1.01); var R = new List<List<Spot>> { new() };
        foreach (var e in ord) { if (a + Pit(e) > Math.Max(cap, Pit(e) * 1.01) && R[^1].Count > 0 && R.Count < 4) { R.Add([]); a = 0; } R[^1].Add(e); a += Pit(e); }
        double Vw(Spot e) => e.N * (e.K.Big == BigK.Elephant ? 7 : 5.4) + 10; var busy = new List<(double x, double h)>[] { slots.Select(q => (q.x, q.w / 2)).ToList(), [] }; { double VW = van.Sum(Vw), k = Math.Min(1, (wid - 10) / Math.Max(1, VW)), x = cx - VW * k / 2; foreach (var e in van) { double w = Vw(e) * k; Put(e, x + w / 2, 6 + sh, Form.Line); busy[0].Add((x + w / 2, w / 2)); x += w; } }
        double d0 = (art.Count > 0 ? 40 : 16) + (van.Count > 0 ? 13 : 0) + sh, dr = Math.Min(62, (D - d0 - 24) / Math.Max(1, R.Count + .6));
        for (int j = 0; j < R.Count; j++)
        {
            var r = R[j]; double x = cx - r.Sum(Pit) / 2; var L2 = deep ? Weave(r) : r.Count > 2 ? r.Where((_, i) => i % 2 == 1).Reverse().Concat(r.Where((_, i) => i % 2 == 0)).ToList() : r; foreach (var e in L2) { Put(e, x + Pit(e) / 2, d0 + j * dr + (deep && e.K.Range == 0 ? 7 : 0), (o.Col || j > 1) && !e.K.NoSq ? Form.Column : Form.Line); x += Pit(e); }
        }
        for (int i = 0; i < sk.Count; i++)
        {
            var e = sk[i]; double h = Math.Ceiling(e.N / 2.0) * 1.3 + 3, X = cx + (i - (sk.Count - 1) / 2.0) * Math.Min(150, wid * .8 / Math.Max(1, sk.Count)), bs = 1e9, bx = 0; int br = -1; for (int r = 0; r < 2; r++) for (double x = zx0 + h; x <= zx1 - h + .1; x += 6) { bool hit = false; foreach (var q in busy[r]) if (Math.Abs(q.x - x) < q.h + h) { hit = true; break; } if (hit) continue; double s = Math.Abs(x - X) + r * 70; if (s < bs) { bs = s; br = r; bx = x; } }
            if (br >= 0) { busy[br].Add((bx, h)); Put(e, bx, (br == 0 ? 4 : 24) + sh, Form.Skirm); } else Put(e, X, d0 + R.Count * dr, Form.Line);
        }
        bool big = cav.Any(e => e.K.Big != BigK.No); for (int i = 0; i < cav.Count; i++) { int s = i % 2 == 1 ? 1 : -1, k = i >> 1; Put(cav[i], cx + s * (wid / 2 - (big ? 30 : 26) - k / 2 * (big ? 60 : 52)), d0 + 22 + k % 2 * 42, Form.Line); }
        foreach (var e in L) if (e.K.Cls == Cls.Gen) Put(e, cx + 8, d0 + Math.Min(34, dr * .55), Form.Line); L.Clear(); L.AddRange(U);
    }

    // 一支队伍站开有多宽多深（半宽、半深，米），按哪一种过路费看地形
    static (double w, double d, int k) Foot(Kind K, int n, Form form)
    {
        if (K.Modern) return K.Cls switch { Cls.Veh => (GameDb.Get.Veh[K.Vh].Wid * .5 + .6, GameDb.Get.Veh[K.Vh].Len * .5 + .6, 3), Cls.Air => (7, 8, 3), Cls.Art => (3, 3, 0), _ => (6, 4, 0) };
        if (K.Cls == Cls.Art) return (n / 6 * 6.5, 5, 3); if (K.Big != BigK.No) return (n * (K.Big == BigK.Elephant ? 3.5 : 2.7), 5, K.Big == BigK.Elephant ? 4 : 5); if (K.Cls == Cls.Gen) return (4.5, 3, K.Walk ? 0 : 2); if (K.Cls == Cls.Cav) return (Math.Ceiling(n / 2.0) * .78, 4, 2);
        if (form == Form.Skirm) return (Math.Ceiling(n / 2.0) * 1.3, 6, 1); if (form == Form.Column) return (7, Math.Ceiling(n / 16.0) * .6 + 2, 0); return (Math.Ceiling((double)n / K.Ranks) * .39, K.Ranks * .55 + 1, 0);
    }
    static NavC WayOf(Kind K) => K.Cls switch { Cls.Veh => GameDb.Get.Veh[K.Vh].Whl ? NavC.Wheel : NavC.TankBig, Cls.Art => K.Modern ? NavC.Push : NavC.Gun, _ => K.Big == BigK.Elephant ? NavC.Elephant : K.Big == BigK.Chariot ? NavC.Chariot : K.Horse ? NavC.Horse : NavC.Foot };
    // 按地形落位：不站在水里、屋里、院墙上；炮和车不进林子，大队步兵尽量不进；互不重叠
    static void Seat(Plan o, List<Spot> U)
    {
        var W = o.W; var z = o.Z; var taken = new List<(double x, double z, double w, double d)>(); ReadOnlySpan<double> es = [-1, -.6, -.2, .2, .6, 1]; Span<double> st = stackalloc double[2];
        foreach (var u in U.OrderByDescending(u => u.K.Cls == Cls.Art ? 1 : 0).ToList())
        {
            var (w, d, k) = Foot(u.K, u.N, u.F); double bs = 1e9, bx = 0, bz = 0; bool got = false; var way = WayOf(u.K); double sw = Math.Min(w, 60) * .7;
            for (int r = 0; r <= 190 && (!got || r * .05 < bs); r += 10)
            {
                int m = Math.Max(1, (int)Math.Floor(r * 6.28 / 20 + .5)); for (int q = 0; q < m; q++)
                {
                    double a = (double)q / m * 6.283 + .3, x = u.X + Math.Sin(a) * r, Z = u.Z + Math.Cos(a) * r; if (x - sw < z.X0 || x + sw > z.X1 || Z < z.Z0 + 4 || Z > z.Z1 - 4 || !o.Ok(x, Z)) continue; double s = r * .05, bad = 0;
                    foreach (double e in es) for (int g = -1; g <= 1; g += 2)
                        {
                            double X = x + e * w, Y = Z + g * d; int c = W.L.At((float)X, (float)Y); if (W.Price(X, Y, k) > 1e8) bad += k == 3 || u.K.Big != BigK.No ? 1 : .7; else if (c == 1 && k != 1) bad += .22; else if (c is 3 or 5) bad += .5; else if (c is 10 or 15 or 9) bad += .18;
                            if (W.D.Ww) { float n = W.Nav.Cost(way, (float)X, (float)Y); if (n > 1e8) bad += .6; else if (n > 4) bad += .25; }    // 战壕、铁丝网、弹坑：老式队伍站不成队
                        }
                    s += bad * 2.2; foreach (var t in taken) if (Math.Abs(t.x - x) < t.w + w + 2 && Math.Abs(t.z - Z) < t.d + d + 2) s += 9; if (s < bs) { bs = s; bx = x; bz = Z; got = true; }
                }
            }
            if (!got) (bx, bz) = W.Snap(u.X, u.Z, k); taken.Add((bx, bz, w, d)); u.X = bx; u.Z = bz;
        }
    }

    // ---------- 1914 年以后 ----------
    // 能进战壕的先进战壕，重机枪卡在当中，迫击炮在后面的坑里，火炮找看得远的地方，坦克找对面看不见的地方等，飞机在场外
    static void Scatter(Plan o, List<Spot> L)
    {
        var W = o.W; var z = o.Z; var nav = W.Nav; double f = o.South ? -1 : 1, cx = Math.Clamp(o.Cx, z.X0 + 120, z.X1 - 120), fr = o.South ? z.Z0 : z.Z1, wid = Math.Min(z.X1 - z.X0, o.Role == 1 ? 460 : 540), dz = z.Z1 - z.Z0; var taken = new List<(double x, double z)>(); var U = new List<Spot>(); bool Near(double x, double Z, double r) { foreach (var q in taken) if ((q.x - x) * (q.x - x) + (q.z - Z) * (q.z - Z) < r * r) return true; return false; }
        void Put(Spot e, double x, double Z) { e.X = Math.Clamp(x, z.X0 + 6, z.X1 - 6); e.Z = Math.Clamp(Z, z.Z0 + 4, z.Z1 - 4); e.F = e.K.Cls == Cls.Art ? Form.Battery : Form.Loose; U.Add(e); } void Sit(Spot e, (double x, double z) p) { taken.Add(p); Put(e, p.x, p.z); }
        // 自己这块区里朝着敌人的射击壕
        var T = new List<(double x, double z, double d)>(); foreach (var l in W.D.Trenches) if (l.K != "c" && l.Dug > .5f && l.To * f > 0) for (float s = 4; s < l.L.Len; s += 8) { var p = l.L.Pt(s); if (p.x > z.X0 + 8 && p.x < z.X1 - 8 && p.z > z.Z0 + 4 && p.z < z.Z1 - 4 && Math.Abs(p.x - cx) < wid / 2 + 30) T.Add((p.x, p.z, o.South ? p.z - z.Z0 : z.Z1 - p.z)); }
        bool Dry(double x, double Z) { int c = W.L.At((float)x, (float)Z); return c is not (3 or 4 or 7) && nav.Open(NavC.Foot, (float)x, (float)Z) && W.Bad((float)x, (float)Z, 2) == 0; }
        (double x, double z) Pick(double x, double d, double r, Func<double, double, double> sc)                                                                     // 没壕：在 (x,d) 附近挑隐蔽又看得远的地方
        {
            (double x, double z) b = (x, fr - f * d); double bs = -1e9; for (int q = 0; q < 60; q++) { double a = q * 2.4, R = q * .9, X = x + Math.Cos(a) * R * 1.4, Z = fr - f * (d + Math.Sin(a) * R * .8); if (X < z.X0 + 6 || X > z.X1 - 6 || Z < z.Z0 + 4 || Z > z.Z1 - 4 || !Dry(X, Z) || Near(X, Z, r)) continue; double s = -R * .05 + W.Shelter(X, Z, 9, 8) * .22 + (sc?.Invoke(X, Z) ?? 0); if (s > bs) { bs = s; b = (X, Z); } } return b;
        }
        double Eq(double x, double Z) { int v = 0; for (int q = -130; q <= 130; q += 130) foreach (int r in (ReadOnlySpan<int>)[160, 300, 460]) if (W.Los(x, Z, 1.4f, Math.Clamp(x + q, -590, 590), Z + f * r, 1.4f)) v++; return v * .22; }
        (double, double)? Tw(double x, double r, double dp) { double bs = 1e9; (double, double) b = default; foreach (var t in T) { if (Near(t.x, t.z, r)) continue; double s = Math.Abs(t.x - x) + Math.Abs(t.d - dp) * .55; if (s < bs) { bs = s; b = (t.x, t.z); } } return bs < 150 ? b : null; }
        void LineUp(List<Spot> E, double g, double dp, double r, Func<double, double, double> sc) { for (int i = 0; i < E.Count; i++) { double x = cx + ((i + .5) / E.Count - .5) * wid * g; Sit(E[i], Tw(x, r, dp) ?? Pick(x, 14 + dp * .8, r, sc)); } }
        List<Spot> Cl(Func<Kind, bool> q) => L.Where(e => q(e.K)).ToList(); var foot = Cl(c => c.Cls == Cls.Inf); double deep = o.Role == 1 ? 0 : 10; LineUp(Cl(c => c.Mg), .72, deep, 20, Eq);
        var ord = foot.OrderByDescending(e => e.K.Snp ? 1 : 0).ToList(); int n1 = (int)Math.Ceiling(foot.Count * (o.Role == 1 ? .62 : .66)); List<Spot> one = [], two = []; foreach (var e in ord) if (!e.K.Sto && !e.K.Aam) (one.Count < n1 ? one : two).Add(e); foreach (var e in ord) if (e.K.Sto || e.K.Aam) (one.Count < n1 && !e.K.Aam ? one : two).Add(e); // 突击班居中偏后，普通班顶前
        LineUp(one.Select((e, i) => (k: i * 7 % one.Count + i * .01, e)).OrderBy(q => q.k).Select(q => q.e).ToList(), .98, deep, 19, null); LineUp(two, .78, deep + 72, 19, null);
        var mo = Cl(c => c.Mo); for (int i = 0; i < mo.Count; i++) Sit(mo[i], Pick(cx + ((i + .5) / mo.Count - .5) * wid * .55, 58 + deep, 16, (X, Z) => { foreach (var c in W.D.Craters) if (c.R > 1.9f && !c.Wet && M0.Hyp(c.X - (float)X, c.Z - (float)Z) < 4) return .7; return 0; }));
        // 反坦克导弹、无后坐力炮：满阵地找能俯瞰前头一大片的地方
        (double, double)? Over(double x)
        {
            (double, double)? b = null; double bs = -1e9; for (int q = 0; q < 150; q++) { double X = Math.Clamp(x + (q * .618034 % 1 - .5) * wid * .72, z.X0 + 6, z.X1 - 6), Z = Math.Clamp(fr - f * (6 + q * .754877 % 1 * Math.Min(dz - 24, 170)), z.Z0 + 4, z.Z1 - 4); if (!Dry(X, Z) || Near(X, Z, 22)) continue; int v = 0; for (int h = -260; h <= 260; h += 130) foreach (int r in (ReadOnlySpan<int>)[170, 290, 410, 540, 680]) if (W.Los(X, Z, 1.2f, Math.Clamp(X + h * (.5 + r / 900.0), -590, 590), fr + f * r, 1.7f)) v++; double s = v - Math.Abs(X - x) * .008 + W.Shelter(X, Z, 8, 6) * .25; if (s > bs) { bs = s; b = (X, Z); } } return b;
        }
        var gun = L.Where(e => e.K.Cls == Cls.Art && !e.K.Mg && !e.K.Mo).OrderBy(e => e.K.Lob ? 1 : 0).ToList(); for (int i = 0; i < gun.Count; i++) { var c = gun[i].K; double x = cx + ((i + .5) / gun.Count - .5) * wid * .8; Sit(gun[i], (c.Gen >= Gen.Cw60 && !c.Lob && !c.Aag ? Over(x) : null) ?? Pick(x, Math.Min(dz - 20, c.Lob ? 210 : 112), 24, c.Lob ? null : Eq)); }
        // 二战以后的坦克不在开阔地上露头：挑对面布阵区看不见的地方等着
        var veh = Cl(c => c.Cls == Cls.Veh); var EY = new List<(double x, double z)>(); double ef = o.Oz ? o.South ? o.Foe.Z1 : o.Foe.Z0 : o.W.D.Ww ? f * 150 : o.South ? o.Foe.Z1 : o.Foe.Z0; if (J.B(W.D.Desc, "w2") || veh.Any(e => e.K.Gen >= Gen.Ww2)) foreach (int d in (ReadOnlySpan<int>)[10, 60, 130]) for (int x = -270; x <= 270; x += 90) EY.Add((x, ef + f * d));
        int Seen(double X, double Z) { int n = 0; foreach (var q in EY) if (W.Los(X, Z, 2.1f, q.x, q.z, 1.6f)) n++; return n; }
        for (int i = 0; i < veh.Count; i++)
        {
            var v = GameDb.Get.Veh[veh[i].K.Vh]; double x = cx + ((i + .5) / veh.Count - .5) * wid * .62, bs = 1e9; (double x, double z) b = (x, fr - f * 46); var nk = v.Whl ? NavC.Wheel : NavC.TankBig; bool aa = v.Aa.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.False);
            for (int q = 0; q < (EY.Count > 0 ? 220 : 150); q++)
            {
                double a = q * 2.4, R = q * 1.1, X = x + Math.Cos(a) * R * 1.5, Z = fr - f * ((o.Role == 2 ? 92 : EY.Count > 0 ? 66 : 40) + (aa ? 40 : 0)) + Math.Sin(a) * R; if (X < z.X0 + 8 || X > z.X1 - 8 || Z < z.Z0 + 8 || Z > z.Z1 - 8 || Near(X, Z, 13)) continue; float c = nav.Cost(nk, (float)X, (float)Z); if (c > 4 || W.L.Deep((float)X, (float)Z) > .6f || !nav.Open(nk, (float)X, (float)Z) || W.Bad((float)X, (float)Z, 2.5f) != 0) continue;
                double rd = 0; if (v.Whl) { rd = 30; foreach (var r in W.D.Roads) rd = Math.Min(rd, r.L.At((float)X, (float)Z).D); } double s = c * 4 + R * .06 + rd * .6; if (s < bs && EY.Count > 0) s += Seen(X, Z) * .9; if (s < bs) { bs = s; b = (X, Z); }
            }
            Sit(veh[i], b);
        }
        foreach (var e in L) if (e.K.Cls == Cls.Gen) Sit(e, Pick(cx, 64 + deep, 12, null));
        // 直升机停在布阵区最里头，一架一架岔开；飞机从自家那边的场外进来
        var hl = Cl(c => c.Hel); for (int i = 0; i < hl.Count; i++) { hl[i].X = Math.Clamp(cx + ((i + .5) / hl.Count - .5) * Math.Min(wid, 130 * hl.Count + 60), z.X0 + 30, z.X1 - 30); hl[i].Z = Math.Clamp(fr - f * (dz - 26), z.Z0 + 20, z.Z1 - 20); hl[i].F = Form.Loose; U.Add(hl[i]); }
        foreach (var e in L) if (e.K.Cls == Cls.Air && !e.K.Hel) { e.X = 0; e.Z = o.South ? 680 : -680; e.F = Form.Loose; U.Add(e); } L.Clear(); L.AddRange(U);
    }

    // ---------- 合不合规矩 ----------
    static bool Aloft(Kind k) => k.Cls == Cls.Air && !k.Hel;                                              // 飞机在场外，不占地方
    // 这块地能不能站：中心不许在水里、墙里、石头上，人（车）要走得动
    static int BadAt(Field W, Kind K, float x, float z) { int b = W.Bad(x, z, K.Cls is Cls.Veh or Cls.Air ? 1.5f : .4f); if (b != 0) return b; if (!K.Modern && !W.D.Ww) return W.Price(x, z, Foot(K, 24, Form.Line).k) > 1e8 ? 6 : 0; return W.Nav.Cost(WayOf(K), x, z) < 1e8f || K.Cls == Cls.Air ? 0 : 6; }
    static bool Clash(in (double w, double d, int k) a, double ax, double az, in (double w, double d, int k) b, double bx, double bz, double gap) => Math.Abs(ax - bx) < a.w + b.w + gap && Math.Abs(az - bz) < a.d + b.d + gap;
    // 上面挑剩下的个别队伍（地方太挤、四周都是水）：就近挪到站得住又不压着别人的地方
    static void Settle(Plan o, List<Spot> U)
    {
        var W = o.W; var F = U.Select(u => Foot(u.K, u.N, u.F)).ToArray(); bool Free(int i, double x, double z, double gap) { for (int j = 0; j < U.Count; j++) if (j != i && U[j].F != Form.Garrison && !Aloft(U[j].K) && Clash(F[i], x, z, F[j], U[j].X, U[j].Z, gap)) return false; return true; }
        for (int i = 0; i < U.Count; i++)
        {
            var u = U[i]; if (Aloft(u.K) || u.F == Form.Garrison) continue; bool bad = BadAt(W, u.K, (float)u.X, (float)u.Z) != 0 || W.D.Ww && !u.K.Hel && !o.Ok(u.X, u.Z); if (!bad && Free(i, u.X, u.Z, 0)) continue; bool done = false;
            for (int pass = 0; pass < 3 && !done; pass++) for (int r = 6; r <= (pass == 0 ? 190 : 420) && !done; r += 6)                                             // 先在布阵区里找不压人的，再放宽间隔，最后只求站得住
                {
                    int m = Math.Max(6, r / 3); for (int q = 0; q < m; q++) { double a = (double)q / m * C.TAU + .3, x = u.X + Math.Sin(a) * r, z = u.Z + Math.Cos(a) * r; if (x < o.Z.X0 + 4 || x > o.Z.X1 - 4 || z < o.Z.Z0 + 4 || z > o.Z.Z1 - 4 || BadAt(W, u.K, (float)x, (float)z) != 0 || !o.Ok(x, z) && pass < 2 || pass < 2 && !Free(i, x, z, pass == 0 ? 2 : 0)) continue; u.X = x; u.Z = z; done = true; break; }
                    if (!bad && pass == 1 && r > 190) break;
                }
        }
    }

    // 界面里挪一支部队：不能放就说为什么，能放返回 null。u 是 b.Factions[fac].Units 里的第几个
    public static string WhyNot(Options o, BattleSetup b, int fac, int u, float x, float z)
    {
        var db = GameDb.Get; var W = Field.Of(b.MapFile); var U = b.Factions[fac].Units; var K = db.Kind[U[u].Kind]; if (Aloft(K)) return "飞机在场外待命"; if (!ZoneOf(o, fac).Has(x, z)) return "出了布阵区"; if (BadAt(W, K, x, z) is int q and > 0) return q switch { 1 => "出了战场", 2 => "水太深", 3 => "这儿有房子", 4 => "这儿是大石头", 5 => "院子要用“进驻”", _ => "这儿过不去" };
        var a = Foot(K, U[u].Men, U[u].Form); for (int j = 0; j < U.Count; j++) if (j != u && U[j].Form != Form.Garrison && db.Kind[U[j].Kind] is var E && !Aloft(E) && Clash(a, x, z, Foot(E, U[j].Men, U[j].Form), U[j].X, U[j].Z, 0)) return "和" + U[j].Name + "挤在一起"; return null;
    }
    // 占地：半宽、半深（米），正面朝南北时
    public static (float hw, float hd) SizeOf(UnitSetup u) { var (w, d, _) = Foot(GameDb.Get.Kind[u.Kind], u.Men, u.Form); return ((float)w, (float)d); }
}
