using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim;

// 自动摆阵：1914 年以前照网页版 skirm.js 的 deploy、seat，以后照 w1_sk.js 的 deployW。每方用自己年代那一套；同年代两军对阵摆出来要和网页版一样
public static partial class Skirmish
{
    // 要守、要夺的地方。Fort 是围着它的院子（−1 没有）
    public readonly record struct Strong(float X, float Z, float R, string Name, int Fort);

    sealed class Spot(UnitSetup u, Kind k) { public readonly UnitSetup U = u; public readonly Kind K = k; public int N => U.Men; public double X, Z; public Form F; }
    // 一支部队占的地方：地图坐标，正面朝 Dir，半宽 W、半深 D
    readonly record struct Rect(double X, double Z, double W, double D, double Dir);
    // 一方摆阵要知道的。Role：0 遭遇 1 攻 2 守；Cx 阵心，Home 自家在哪条竖线上（本地坐标）；Ok 走得到对面；Others 已经摆好的别的几方；Foes 敌人的布阵区。坐标都是本地的，查地形时再转成地图上的
    sealed class Plan
    {
        public Field W; public Area Z; public int Role; public double Cx, Home; public bool Col, Oz, Pair; public Func<double, double, bool> Reach; public List<Rect> Others; public List<Area> Foes; public bool South => Z.South;
        public double Gx(double x, double z) => x * Z.Cs + z * Z.Sn; public double Gz(double x, double z) => z * Z.Cs - x * Z.Sn;
        public bool Ok(double x, double z) => Reach(Gx(x, z), Gz(x, z));
        public float Y(double x, double z) => W.L.Y((float)Gx(x, z), (float)Gz(x, z)); public int At(double x, double z) => W.L.At((float)Gx(x, z), (float)Gz(x, z)); public float Deep(double x, double z) => W.L.Deep((float)Gx(x, z), (float)Gz(x, z));
        public bool Los(double x, double z, float e, double X, double V, float f) => W.Los(Gx(x, z), Gz(x, z), e, Gx(X, V), Gz(X, V), f);
        public float Price(double x, double z, int k) => W.Price(Gx(x, z), Gz(x, z), k); public float Cost(NavC c, double x, double z) => W.Nav.Cost(c, (float)Gx(x, z), (float)Gz(x, z)); public bool Open(NavC c, double x, double z) => W.Nav.Open(c, (float)Gx(x, z), (float)Gz(x, z));
        public int Bad(double x, double z, float e) => W.Bad((float)Gx(x, z), (float)Gz(x, z), e); public float Shelter(double x, double z, float r, float max) => W.Shelter(Gx(x, z), Gz(x, z), r, max);
        public Rect Box(double x, double z, double w, double d) => new(Gx(x, z), Gz(x, z), w, d, Z.Dir);
        public bool Hit(double x, double z, double w, double d, double gap) { if (Others.Count == 0) return false; var r = Box(x, z, w, d); foreach (var o in Others) if (Clash(r, o, gap)) return true; return false; }
    }

    static partial void DeployX(Options o, BattleSetup b, ref bool done)
    {
        var Z = Zones(o); int n = Z.Length; var T = TeamOf(o.Sides); bool pair = T.Max() == 1; var db = GameDb.Get; var W = Field.Of(b.MapFile, b.Wide); var D = W.D; int def = Defender(o); bool mix = o.Sides.Any(s => New(db.Era[s.Era])) && !o.Sides.All(s => New(db.Era[s.Era])); float cx = J.F(D.Desc, "cx"); b.Sight = SightOf(b.Sky, b.Night, b.Wide); if (pair && b.Rule == Rule.Brawl) b.Rule = Rule.Meet;
        Strong P = default; if (def >= 0 || !pair) { P = pair ? PointOf(D, def) : Middle(W); b.Point = (P.X, P.Z, P.R, P.Name); } int keep = -1; float kd = 1e9f; Shrink(b); Christen(o, b);
        for (int i = 0; i < n; i++)
        {
            var f = b.Factions[i]; f.Team = T[i]; f.Zone = Z[i].P; f.HomeDir = Z[i].Dir; f.Attacker = def >= 0 && T[i] != def; bool solo = pair && T.Count(t => t == T[i]) == 1; (f.HomeX, f.HomeZ) = pair ? (solo ? 0 : (Z[i].X0 + Z[i].X1) / 2, T[i] == 0 ? D.Radius + 80 : -D.Radius - 80) : Z[i].Map(0, D.Radius + 80);
            if (T[i] == def && P.Fort >= 0) { float d = MathF.Max(0, MathF.Max(Z[i].X0 - P.X, P.X - Z[i].X1)); if (d < kd) { kd = d; keep = i; } }                                    // 守方有几家时，院子归离它最近的那家守
        }
        var others = new List<Rect>(); var reach = new Func<double, double, bool>[2]; for (int i = 0; i < n; i++)
        {
            var f = b.Factions[i]; var z = Z[i]; var ord = db.Nat[f.Nation].Kinds; bool nw = New(db.Era[f.Era]), solo = pair && T.Count(t => t == T[i]) == 1; var L = f.Units.Select(u => new Spot(u, db.Kind[u.Kind])).OrderBy(s => s.K.Cls == Cls.Gen ? 999 : Array.IndexOf(ord, s.K.Id)).ToList(); var foes = Enumerable.Range(0, n).Where(j => T[j] != T[i]).Select(j => Z[j]).ToList();
            var ok = pair ? reach[T[i]] ??= Ahead(W, cx, (foes[0].Z0 + foes[0].Z1) / 2) : (x, y) => W.Price(x, y, 0) < 1e8f && W.Nav.Open(NavC.Foot, (float)x, (float)y); double mid = (z.X0 + z.X1) / 2, at = solo ? cx : pair ? mid : 0;
            if (T[i] == def) at = solo ? Math.Clamp(P.X * .6 + cx * .4, -260, 260) : P.X > z.X0 && P.X < z.X1 ? Math.Clamp(P.X * .6 + mid * .4, z.X0 + (z.X1 - z.X0) * .3, z.X1 - (z.X1 - z.X0) * .3) : mid;
            var p = new Plan { W = W, Z = z, Foes = foes, Role = def < 0 ? 0 : T[i] == def ? 2 : 1, Cx = at, Home = pair && !solo ? mid : 0, Col = T[i] != def && J.B(db.Nat[f.Nation].Raw, "col"), Reach = ok, Oz = pair && !mix && J.E(D.Desc, "oz").ValueKind == JsonValueKind.Array, Pair = pair, Others = others };
            if (nw) Scatter(p, L); else { Arrange(p, L); Seat(p, L); }
            if (keep == i && L.Where(s => s.K.Cls == Cls.Inf).OrderByDescending(s => s.K.Skirm != 0 ? 1 : 0).ThenByDescending(s => s.K.Mor).FirstOrDefault() is { } g) { g.F = Form.Garrison; g.U.Fort = P.Fort; }  // 守院子：先派一支进去
            Settle(p, L); foreach (var s in L)
            {
                (s.U.X, s.U.Z) = z.Map(s.X, s.Z); s.U.Dir = z.Dir; s.U.Form = s.F; if (s.U.Fort >= 0) { s.U.X = D.Forts[s.U.Fort].X; s.U.Z = D.Forts[s.U.Fort].Z; continue; } if (Aloft(s.K)) continue; var (w, d, _) = Foot(s.K, s.N, s.F); others.Add(new Rect(s.U.X, s.U.Z, w, d, z.Dir));
            }
        }
        done = true;
    }
    // 从对面走得过来的地方
    static Func<double, double, bool> Ahead(Field W, float x, float z) { if (W.D.Radius > C.Half)
        {
            // 延伸区的河流和海岸可能把对面阵地的几何中心隔开，部署必须连到主陆地。
            return (a, b) => W.Nav.Open(NavC.Foot, (float)a, (float)b) && W.Price(a, b, 0) < 1e8f;
        }
        var r = W.Reach(x, z); if (!W.D.Ww) return r; return (a, b) => r(a, b) && W.Nav.Reach(NavC.Foot, (float)a, (float)b, x, z); }

    // 全场超过 12000 人就把 1914 年以前的编队按比例缩小
    static void Shrink(BattleSetup b)
    {
        var db = GameDb.Get; int old = 0, nw = 0; foreach (var f in b.Factions) foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Cls is Cls.Veh or Cls.Air) continue; if (k.Modern || k.Cls == Cls.Gen) nw += u.Men; else old += u.Men; } if (old + nw <= 12000) return; float s = MathF.Max(.1f, (12000f - nw) / old);
        foreach (var f in b.Factions) foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Modern || k.Cls == Cls.Gen) continue; u.Men = k.Cls == Cls.Art ? Math.Max(1, (int)MathF.Floor(u.Men / 6f * s)) * 6 : Math.Max(k.Big != BigK.No ? 1 : 20, (int)(u.Men * s)); }
    }
    // 番号、主将、旗号：打当年那一仗就用当年的
    static void Christen(Options o, BattleSetup b)
    {
        var db = GameDb.Get; int n = b.Factions.Count; var w = Famous(o.Map, o.Sides, out int q0); var S = o.Sides; bool same = n == 2 && S[0].Nation == S[1].Nation, diff = S.Any(s => s.Era != S[0].Era); string Nm(int i) => db.Nat[S[i].Nation].Name; var E = S.Select(s => db.Era[s.Era].Name).ToArray();
        for (int i = 0; i < n; i++)
        {
            var f = b.Factions[i]; var N = db.Nat[f.Nation]; int q = n == 2 ? (i == 0 ? q0 : 1 - q0) : w == null ? -1 : Array.IndexOf(w.Nat, f.Nation);
            int c = 0, m = 0; for (int j = 0; j < n; j++) if (S[j].Nation == f.Nation) { if (j < i) c++; m++; } if (n == 2) (c, m) = same && q == 1 ? (1, 2) : (0, same ? 2 : 1);     // 同一个国家出现几次、这是第几次：番号从名单不同的段落取
            // 增设的同国部队有自己的番号，不要把同一位历史将领派进两支军队。
            var record = q >= 0 && (n == 2 || c == 0) ? w : null;
            if (S[i].Name == null)
            {
                if (n == 2) f.Name = (w != null && w.Allies[q].Length == 0 ? w.SideNames[q] : null) ?? (same ? (i == 0 ? "南边的" : "北边的") + N.Name : Nm(1 - i) == N.Name && diff ? E[i] + "的" + N.Name : N.Name);
                else { int k = 0, all = 0; bool era = false; for (int j = 0; j < n; j++) if (Nm(j) == N.Name) { if (E[j] != E[i]) { era = true; continue; } if (j < i) k++; all++; } f.Name = (era ? E[i] + "的" : "") + N.Name + (all > 1 ? "甲乙丙丁戊己庚辛"[k] : ""); }
            }
            string vs = null; for (int j = 0; j < n && vs == null; j++) if (Enemy(S[i], S[j])) vs = J.S(J.E(N.Raw, "vs"), S[j].Nation); string gen = N.Gens.Length > c + 1 ? N.Gens[c + 1] : n == 2 && N.Gens.Length > 1 ? N.Gens[1] : null;
            var cnt = new Dictionary<string, int>(); foreach (var u in f.Units) { var k = db.Kind[u.Kind]; if (k.Cls == Cls.Gen) { u.Name = w != null && n > 2 && c > 0 ? $"{f.Name}指挥官" : record?.Gens[q] ?? (n == 2 || c == 0 ? vs : null) ?? gen; continue; } int j = cnt.GetValueOrDefault(u.Kind); cnt[u.Kind] = j + 1; u.Name = (record != null ? Muster(record.Units[q], k, j) : null) ?? NameOf(f.Nation, k, j, c, m); }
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
        double zx0 = Math.Max(o.Z.X0, o.Cx - Math.Min(290, o.Z.Half)), zx1 = Math.Min(o.Z.X1, o.Cx + Math.Min(290, o.Z.Half)), f = o.South ? -1 : 1, fr = o.South ? o.Z.Z0 : o.Z.Z1, cx = (zx0 + zx1) / 2, wid = zx1 - zx0, D = o.Z.Z1 - o.Z.Z0; var U = new List<Spot>();
        void Put(Spot e, double x, double d, Form form) { e.X = Math.Clamp(x, zx0 + 6, zx1 - 6); e.Z = Math.Clamp(fr - f * d, o.Z.Z0 + 5, o.Z.Z1 - 5); e.F = form; U.Add(e); }
        static bool Heavy(Kind c) => c.Big == BigK.Elephant || c.Scy; static bool IsSk(Kind c) => c.Skirm == 1 && (c.Range > 150 || c.Proj != null);
        var art = L.Where(e => e.K.Cls == Cls.Art).OrderByDescending(e => e.K.Range).ToList(); var van = L.Where(e => Heavy(e.K)).OrderBy(e => e.K.Scy ? 1 : 0).ToList(); var cav = L.Where(e => e.K.Cls == Cls.Cav && !Heavy(e.K)).OrderBy(e => e.K.Spd == 0 ? 1 : e.K.Spd).ToList(); var sk = L.Where(e => e.K.Cls == Cls.Inf && IsSk(e.K)).ToList(); var foot = L.Where(e => e.K.Cls == Cls.Inf && !IsSk(e.K)).ToList(); bool deep = foot.Any(e => e.K.Range == 0);
        double Lw(Spot e) => Math.Ceiling((double)e.N / e.K.Ranks) * .78;
        double Eq(double x, double d) { double z = fr - f * d, s = o.Y(x, z) * .8; for (int q = -120; q <= 120; q += 120) for (int r = 250; r <= 400; r += 150) if (o.Los(x, z, 1.6f, Math.Clamp(x + q, -o.W.D.Radius, o.W.D.Radius), fr + f * r, 1.6f)) s += 1.2; return s - Math.Abs(x - cx) * .006; }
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
    // 玩家画线定过一排几个人的，按画的宽度算
    static (double w, double d, int k) Foot(UnitSetup u) { var K = GameDb.Get.Kind[u.Kind]; var f = Foot(K, u.Men, u.Form); if (u.Files <= 0 || K.Modern || K.Cls is not (Cls.Inf or Cls.Cav) || K.Big != BigK.No || u.Form == Form.Square) return f; bool c = K.Cls == Cls.Cav, s = u.Form == Form.Skirm; return (u.Files * (c ? .78 : s ? 1.3 : .39), Math.Ceiling((double)u.Men / u.Files) * (c || s ? 1.55 : .53) + .5, f.k); }
    static NavC WayOf(Kind K) => K.Cls switch { Cls.Veh => GameDb.Get.Veh[K.Vh].Whl ? NavC.Wheel : NavC.TankBig, Cls.Art => K.Modern ? NavC.Push : NavC.Gun, _ => K.Big == BigK.Elephant ? NavC.Elephant : K.Big == BigK.Chariot ? NavC.Chariot : K.Horse ? NavC.Horse : NavC.Foot };
    // 按地形落位：不站在水里、屋里、院墙上；炮和车不进林子，大队步兵尽量不进；互不重叠
    static void Seat(Plan o, List<Spot> U)
    {
        var z = o.Z; var taken = new List<(double x, double z, double w, double d)>(); ReadOnlySpan<double> es = [-1, -.6, -.2, .2, .6, 1]; Span<double> st = stackalloc double[2];
        foreach (var u in U.OrderByDescending(u => u.K.Cls == Cls.Art ? 1 : 0).ToList())
        {
            var (w, d, k) = Foot(u.K, u.N, u.F); double bs = 1e9, bx = 0, bz = 0; bool got = false; var way = WayOf(u.K); double sw = Math.Min(w, 60) * .7;
            for (int r = 0; r <= 190 && (!got || r * .05 < bs); r += 10)
            {
                int m = Math.Max(1, (int)Math.Floor(r * 6.28 / 20 + .5)); for (int q = 0; q < m; q++)
                {
                    double a = (double)q / m * 6.283 + .3, x = u.X + Math.Sin(a) * r, Z = u.Z + Math.Cos(a) * r; if (!z.In(x, Z, sw, 4) || !o.Ok(x, Z)) continue; double s = r * .05, bad = 0;
                    foreach (double e in es) for (int g = -1; g <= 1; g += 2)
                        {
                            double X = x + e * w, Y = Z + g * d; int c = o.At(X, Y); if (o.Price(X, Y, k) > 1e8) bad += k == 3 || u.K.Big != BigK.No ? 1 : .7; else if (c == 1 && k != 1) bad += .22; else if (c is 3 or 5) bad += .5; else if (c is 10 or 15 or 9) bad += .18;
                            if (o.W.D.Ww) { float n = o.Cost(way, X, Y); if (n > 1e8) bad += .6; else if (n > 4) bad += .25; }    // 战壕、铁丝网、弹坑：老式队伍站不成队
                        }
                    s += bad * 2.2; foreach (var t in taken) if (Math.Abs(t.x - x) < t.w + w + 2 && Math.Abs(t.z - Z) < t.d + d + 2) s += 9; if (s < bs && o.Hit(x, Z, w, d, 2)) s += 9; if (s < bs) { bs = s; bx = x; bz = Z; got = true; }
                }
            }
            if (!got) { var (gx, gz) = o.W.Snap(o.Gx(u.X, u.Z), o.Gz(u.X, u.Z), k); (bx, bz) = z.Own(gx, gz); } taken.Add((bx, bz, w, d)); u.X = bx; u.Z = bz;
        }
    }

    // ---------- 1914 年以后 ----------
    // 能进战壕的先进战壕，重机枪卡在当中，迫击炮在后面的坑里，火炮找看得远的地方，坦克找对面看不见的地方等，飞机在场外
    static void Scatter(Plan o, List<Spot> L)
    {
        var W = o.W; var z = o.Z; double f = o.South ? -1 : 1, cx = z.X1 - z.X0 > 240 ? Math.Clamp(o.Cx, z.X0 + 120, z.X1 - 120) : (z.X0 + z.X1) / 2, fr = o.South ? z.Z0 : z.Z1, wid = Math.Min(z.X1 - z.X0, o.Role == 1 ? 460 : 540), dz = z.Z1 - z.Z0; var taken = new List<(double x, double z)>(); var U = new List<Spot>(); bool Near(double x, double Z, double r) { foreach (var q in taken) if ((q.x - x) * (q.x - x) + (q.z - Z) * (q.z - Z) < r * r) return true; return false; }
        void Put(Spot e, double x, double Z) { e.X = Math.Clamp(x, z.X0 + 6, z.X1 - 6); e.Z = Math.Clamp(Z, z.Z0 + 4, z.Z1 - 4); e.F = e.K.Cls == Cls.Art ? Form.Battery : Form.Loose; U.Add(e); } void Sit(Spot e, (double x, double z) p) { taken.Add(p); Put(e, p.x, p.z); }
        // 自己这块区里朝着敌人的射击壕
        var T = new List<(double x, double z, double d)>(); foreach (var l in W.D.Trenches) if (l.K != "c" && l.Dug > .5f && l.To * f * z.Cs > .4) for (float s = 4; s < l.L.Len; s += 8) { var g = l.L.Pt(s); var p = z.Own(g.x, g.z); if (p.x > z.X0 + 8 && p.x < z.X1 - 8 && p.z > z.Z0 + 4 && p.z < z.Z1 - 4 && Math.Abs(p.x - cx) < wid / 2 + 30) T.Add((p.x, p.z, o.South ? p.z - z.Z0 : z.Z1 - p.z)); }
        bool Dry(double x, double Z) { int c = o.At(x, Z); return c is not (3 or 4 or 7) && o.Open(NavC.Foot, x, Z) && o.Bad(x, Z, 2) == 0; }
        (double x, double z) Pick(double x, double d, double r, Func<double, double, double> sc)                                                                     // 没壕：在 (x,d) 附近挑隐蔽又看得远的地方
        {
            (double x, double z) b = (x, fr - f * d); double bs = -1e9; for (int q = 0; q < 60; q++) { double a = q * 2.4, R = q * .9, X = x + Math.Cos(a) * R * 1.4, Z = fr - f * (d + Math.Sin(a) * R * .8); if (!z.In(X, Z, 6, 4) || !Dry(X, Z) || Near(X, Z, r)) continue; double s = -R * .05 + o.Shelter(X, Z, 9, 8) * .22 + (sc?.Invoke(X, Z) ?? 0); if (s > bs) { bs = s; b = (X, Z); } } return b;
        }
        double Eq(double x, double Z) { int v = 0; for (int q = -130; q <= 130; q += 130) foreach (int r in (ReadOnlySpan<int>)[160, 300, 460]) if (o.Los(x, Z, 1.4f, Math.Clamp(x + q, 10 - o.W.D.Radius, o.W.D.Radius - 10), Z + f * r, 1.4f)) v++; return v * .22; }
        (double, double)? Tw(double x, double r, double dp) { double bs = 1e9; (double, double) b = default; foreach (var t in T) { if (Near(t.x, t.z, r)) continue; double s = Math.Abs(t.x - x) + Math.Abs(t.d - dp) * .55; if (s < bs) { bs = s; b = (t.x, t.z); } } return bs < 150 ? b : null; }
        void LineUp(List<Spot> E, double g, double dp, double r, Func<double, double, double> sc) { for (int i = 0; i < E.Count; i++) { double x = cx + ((i + .5) / E.Count - .5) * wid * g; Sit(E[i], Tw(x, r, dp) ?? Pick(x, 14 + dp * .8, r, sc)); } }
        List<Spot> Cl(Func<Kind, bool> q) => L.Where(e => q(e.K)).ToList(); var foot = Cl(c => c.Cls == Cls.Inf); double deep = o.Role == 1 ? 0 : 10; LineUp(Cl(c => c.Mg), .72, deep, 20, Eq);
        var ord = foot.OrderByDescending(e => e.K.Snp ? 1 : 0).ToList(); int n1 = (int)Math.Ceiling(foot.Count * (o.Role == 1 ? .62 : .66)); List<Spot> one = [], two = []; foreach (var e in ord) if (!e.K.Sto && !e.K.Aam) (one.Count < n1 ? one : two).Add(e); foreach (var e in ord) if (e.K.Sto || e.K.Aam) (one.Count < n1 && !e.K.Aam ? one : two).Add(e); // 突击班居中偏后，普通班顶前
        LineUp(one.Select((e, i) => (k: i * 7 % one.Count + i * .01, e)).OrderBy(q => q.k).Select(q => q.e).ToList(), .98, deep, 19, null); LineUp(two, .78, deep + 72, 19, null);
        var mo = Cl(c => c.Mo); for (int i = 0; i < mo.Count; i++) Sit(mo[i], Pick(cx + ((i + .5) / mo.Count - .5) * wid * .55, 58 + deep, 16, (X, Z) => { foreach (var c in W.D.Craters) if (c.R > 1.9f && !c.Wet && M0.Hyp(c.X - (float)o.Gx(X, Z), c.Z - (float)o.Gz(X, Z)) < 4) return .7; return 0; }));
        // 反坦克导弹、无后坐力炮：满阵地找能俯瞰前头一大片的地方
        (double, double)? Over(double x)
        {
            (double, double)? b = null; double bs = -1e9; for (int q = 0; q < 150; q++) { double X = Math.Clamp(x + (q * .618034 % 1 - .5) * wid * .72, z.X0 + 6, z.X1 - 6), Z = Math.Clamp(fr - f * (6 + q * .754877 % 1 * Math.Min(dz - 24, 170)), z.Z0 + 4, z.Z1 - 4); if (!z.In(X, Z, 5, 3) || !Dry(X, Z) || Near(X, Z, 22)) continue; int v = 0; for (int h = -260; h <= 260; h += 130) foreach (int r in (ReadOnlySpan<int>)[170, 290, 410, 540, 680]) if (o.Los(X, Z, 1.2f, Math.Clamp(X + h * (.5 + r / 900.0), 10 - o.W.D.Radius, o.W.D.Radius - 10), fr + f * r, 1.7f)) v++; double s = v - Math.Abs(X - x) * .008 + o.Shelter(X, Z, 8, 6) * .25; if (s > bs) { bs = s; b = (X, Z); } } return b;
        }
        var gun = L.Where(e => e.K.Cls == Cls.Art && !e.K.Mg && !e.K.Mo).OrderBy(e => e.K.Lob ? 1 : 0).ToList(); for (int i = 0; i < gun.Count; i++) { var c = gun[i].K; double x = cx + ((i + .5) / gun.Count - .5) * wid * .8; Sit(gun[i], (c.Gen >= Gen.Cw60 && !c.Lob && !c.Aag ? Over(x) : null) ?? Pick(x, Math.Min(dz - 20, c.Lob ? 210 : 112), 24, c.Lob ? null : Eq)); }
        // 二战以后的坦克不在开阔地上露头：挑对面布阵区看不见的地方等着
        var veh = Cl(c => c.Cls == Cls.Veh); var EY = new List<(double x, double z)>(); if (veh.Count > 0 && (J.B(W.D.Desc, "w2") || veh.Any(e => e.K.Gen >= Gen.Ww2)))
        {
            var e = o.Foes[0]; double ef = !o.Oz && W.D.Ww ? f * 150 : o.South ? e.Z1 : e.Z0; if (o.Pair) foreach (int d in (ReadOnlySpan<int>)[10, 60, 130]) for (int x = -270; x <= 270; x += 90) EY.Add((x, ef + f * d));                                       // EY：对面会往这边看的地方，地图坐标
            else foreach (var a in o.Foes) foreach (int d in (ReadOnlySpan<int>)[10, 90]) for (int q = -1; q <= 1; q++) EY.Add(a.Map(q * a.Half * .7, a.Z0 + d));
        }
        int Seen(double X, double Z) { int n = 0; double gx = o.Gx(X, Z), gz = o.Gz(X, Z); foreach (var q in EY) if (W.Los(gx, gz, 2.1f, q.x, q.z, 1.6f)) n++; return n; }
        for (int i = 0; i < veh.Count; i++)
        {
            var v = GameDb.Get.Veh[veh[i].K.Vh]; double x = cx + ((i + .5) / veh.Count - .5) * wid * .62, bs = 1e9; (double x, double z) b = (x, fr - f * 46); var nk = v.Whl ? NavC.Wheel : NavC.TankBig; bool aa = v.Aa.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.False);
            for (int q = 0; q < (EY.Count > 0 ? 220 : 150); q++)
            {
                double a = q * 2.4, R = q * 1.1, X = x + Math.Cos(a) * R * 1.5, Z = fr - f * ((o.Role == 2 ? 92 : EY.Count > 0 ? 66 : 40) + (aa ? 40 : 0)) + Math.Sin(a) * R; if (!z.In(X, Z, 8, 8) || Near(X, Z, 13)) continue; float c = o.Cost(nk, X, Z); if (c > 4 || o.Deep(X, Z) > .6f || !o.Open(nk, X, Z) || o.Bad(X, Z, 2.5f) != 0) continue;
                double rd = 0; if (v.Whl) { rd = 30; foreach (var r in W.D.Roads) rd = Math.Min(rd, r.L.At((float)o.Gx(X, Z), (float)o.Gz(X, Z)).D); } double s = c * 4 + R * .06 + rd * .6; if (s < bs && EY.Count > 0) s += Seen(X, Z) * .9; if (s < bs) { bs = s; b = (X, Z); }
            }
            Sit(veh[i], b);
        }
        foreach (var e in L) if (e.K.Cls == Cls.Gen) Sit(e, Pick(cx, 64 + deep, 12, null));
        // 直升机停在布阵区最里头，一架一架岔开；飞机从自家那边的场外进来
        var hl = Cl(c => c.Hel); for (int i = 0; i < hl.Count; i++) { hl[i].X = Math.Clamp(cx + ((i + .5) / hl.Count - .5) * Math.Min(wid, 130 * hl.Count + 60), z.X0 + 30, z.X1 - 30); hl[i].Z = Math.Clamp(fr - f * (dz - 26), z.Z0 + 20, z.Z1 - 20); hl[i].F = Form.Loose; U.Add(hl[i]); }
        foreach (var e in L) if (e.K.Cls == Cls.Air && !e.K.Hel) { e.X = o.Home; e.Z = o.South ? o.W.D.Radius + 80 : -o.W.D.Radius - 80; e.F = Form.Loose; U.Add(e); } L.Clear(); L.AddRange(U);
    }

    // ---------- 合不合规矩 ----------
    static bool Aloft(Kind k) => k.Cls == Cls.Air && !k.Hel;                                              // 飞机在场外，不占地方
    // 这块地能不能站：中心不许在水里、墙里、石头上，人（车）要走得动
    public static int BadAt(Field W, Kind K, float x, float z) { int b = W.Bad(x, z, K.Cls is Cls.Veh or Cls.Air ? 1.5f : .4f); if (b != 0) return b; if (!K.Modern && !W.D.Ww) return W.Price(x, z, Foot(K, 24, Form.Line).k) > 1e8 ? 6 : 0; return W.Nav.Cost(WayOf(K), x, z) < 1e8f || K.Cls == Cls.Air ? 0 : 6; }
    // 两块斜着的长方形离得不到 gap：在四条边的方向上都分不开
    static bool Clash(in Rect a, in Rect b, double gap)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, r = a.W + a.D + b.W + b.D + gap; if (dx * dx + dz * dz > r * r) return false; var (sa, ca) = Math.SinCos(a.Dir); var (sb, cb) = Math.SinCos(b.Dir); double c = Math.Abs(ca * cb + sa * sb), s = Math.Abs(sb * ca - cb * sa);
        return Math.Abs(dx * ca - dz * sa) < a.W + b.W * c + b.D * s + gap && Math.Abs(dx * sa + dz * ca) < a.D + b.W * s + b.D * c + gap && Math.Abs(dx * cb - dz * sb) < b.W + a.W * c + a.D * s + gap && Math.Abs(dx * sb + dz * cb) < b.D + a.W * s + a.D * c + gap;
    }
    // 上面挑剩下的个别队伍（地方太挤、四周都是水）：就近挪到站得住又不压着别人的地方
    static void Settle(Plan o, List<Spot> U)
    {
        var W = o.W; var F = U.Select(u => Foot(u.K, u.N, u.F)).ToArray(); int Is(Spot u, double x, double z) => BadAt(W, u.K, (float)o.Gx(x, z), (float)o.Gz(x, z));
        bool Free(int i, double x, double z, double gap) { for (int j = 0; j < U.Count; j++) if (j != i && U[j].F != Form.Garrison && !Aloft(U[j].K) && Math.Abs(x - U[j].X) < F[i].w + F[j].w + gap && Math.Abs(z - U[j].Z) < F[i].d + F[j].d + gap) return false; return !o.Hit(x, z, F[i].w, F[i].d, gap); }
        for (int i = 0; i < U.Count; i++)
        {
            var u = U[i]; if (Aloft(u.K) || u.F == Form.Garrison) continue; bool bad = Is(u, u.X, u.Z) != 0 || !u.K.Hel && ((W.D.Ww || !o.Pair || W.D.Radius > C.Half) && !o.Ok(u.X, u.Z) || !o.Open(NavC.Foot, u.X, u.Z)) || !o.Z.In(u.X, u.Z, 0, 0); if (!bad && Free(i, u.X, u.Z, 0)) continue; bool done = false;
            for (int pass = 0; pass < 3 && !done; pass++) for (int r = 6; r <= (pass == 0 ? 190 : W.D.Radius + 40) && !done; r += 6)                                             // 先找不压人的，再放宽间隔，最后只求站得住
                {
                    int m = Math.Max(6, r / 3); for (int q = 0; q < m; q++) { double a = (double)q / m * C.TAU + .3, x = u.X + Math.Sin(a) * r, z = u.Z + Math.Cos(a) * r; if (!o.Z.In(x, z, 4, 4) || Is(u, x, z) != 0 || !o.Ok(x, z) || !o.Open(NavC.Foot, x, z) || pass < 2 && !Free(i, x, z, pass == 0 ? 2 : 0)) continue; u.X = x; u.Z = z; done = true; break; }
                    if (!bad && pass == 1 && r > 420) break;
                }
        }
    }

    // 界面里挪一支部队：不能放就说为什么，能放返回 null。u 是 b.Factions[fac].Units 里的第几个；dir 不给就是朝着战场中心
    public static string WhyNot(BattleSetup b, int fac, int u, float x, float z, float? dir = null)
    {
        var db = GameDb.Get; var W = Field.Of(b.MapFile, b.Wide); var F = b.Factions[fac]; var S = F.Units[u]; var K = db.Kind[S.Kind]; if (Aloft(K)) return "飞机在场外待命"; if (!Inside(F.Zone, x, z)) return "出了布阵区"; if (BadAt(W, K, x, z) is int q and > 0) return q switch { 1 => "出了战场", 2 => "水太深", 3 => "这儿有房子", 4 => "这儿是大石头", 5 => "院子要用“进驻”", _ => "这儿过不去" };
        var a = RectOf(S) with { X = x, Z = z, Dir = dir ?? F.HomeDir }; for (int f = 0; f < b.Factions.Count; f++) if (f == fac || b.Factions[f].Team == F.Team) { var U = b.Factions[f].Units; for (int j = 0; j < U.Count; j++) if ((f != fac || j != u) && U[j].Form != Form.Garrison && !Aloft(db.Kind[U[j].Kind]) && Clash(a, RectOf(U[j]), 0)) return "和" + (U[j].Name ?? db.Kind[U[j].Kind].Label) + "挤在一起"; } return null;
    }
    // 点在不在凸多边形里（布阵区）
    public static bool Inside(Vector2[] P, float x, float z) { if (P == null || P.Length < 3) return false; bool a = false, b = false; for (int i = 0; i < P.Length; i++) { var p = P[i]; var q = P[(i + 1) % P.Length]; float c = (q.X - p.X) * (z - p.Y) - (q.Y - p.Y) * (x - p.X); a |= c > .01f; b |= c < -.01f; } return !(a && b); }
    // 占地：半宽、半深（米），正面朝着它自己的 Dir
    public static (float hw, float hd) SizeOf(UnitSetup u) { var (w, d, _) = Foot(u); return ((float)w, (float)d); }
    static Rect RectOf(UnitSetup u) { var (w, d, _) = Foot(u); return new(u.X, u.Z, w, d, u.Dir); }
    // 两支部队压着没有；进驻的、在场外的飞机不算
    public static bool Overlap(UnitSetup a, UnitSetup b, float gap = 0) => a.Form != Form.Garrison && b.Form != Form.Garrison && !Aloft(GameDb.Get.Kind[a.Kind]) && !Aloft(GameDb.Get.Kind[b.Kind]) && Clash(RectOf(a), RectOf(b), gap);
}