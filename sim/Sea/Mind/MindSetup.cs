using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Era.Sim.Sea;

// 这条船在舰队里干什么。摆船时定下来，开打以后舰长照它想：跟着纵列走、当舰幕、放雷、躲在后面
public enum Job : byte { None, Line, Light, Dd, Boat, Sub, Cv, Guard, Arc, Fire }                 // 主力；巡洋舰、轻快船；驱逐舰的舰幕；鱼雷艇、快艇；潜艇；航母；航母的贴身护卫；散开成弧的护航舰；火船
public sealed partial class ShipSetup { public Job Job; public short Seat; public float Skill, Will, Fight; public string As; }                                          // Seat 分队里第几个；后面几样只有剧本用（0 不改）：这条船的手艺；斗志是本国的几倍；多爱靠帮；算哪一国的船员

// 搭场：配兵、开场距离、“太浅”、摆队形。年代表只许出现在这种文件里（名字带 Setup），开打以后的规则只看船
public static partial class SeaSkirmish
{
    // 开场距离和战场半径（米），20 个年代。一战以前照网页版；一战以后火炮、雷达、导弹都按真射程了，距离跟着放大：日德兰主力在 15 公里上下开火，二战 20 公里上下，导弹舰三四十公里
    static readonly float[] Sep0 = [1000, 1000, 1100, 1100, 1100, 1100, 1150, 1200, 1500, 1900, 2200, 2300, 2700, 6200, 15000, 20000, 28000, 36000, 48000, 60000], Rad0 = [2900, 2900, 3000, 3000, 3000, 3000, 3100, 3200, 3300, 3900, 4500, 4700, 5000, 9000, 17000, 20000, 30000, 36000, 56000, 70000];
    static int EraI(string k) => GameDb.Get.Era.TryGetValue(k ?? "", out var e) ? e.I : 11;
    static partial void SpanX(Options o, ref float sep, ref float r)
    {
        float l = 0; foreach (var s in o.Sides) { int e = EraI(s.Era); l += MathF.Log(Sep0[e]); r = MathF.Max(r, Rad0[e]); } sep = MathF.Exp(l / Math.Max(1, o.Sides.Count)) * (o.Map is { Sep: > 0 } m ? m.Sep : 1);
        float go = o.Sep > 0 ? o.Sep : sep; int t = Math.Max(2, Teams(o.Sides)); r = MathF.Max(r, t == 2 ? 1.3f * go : Ring(go, t) * 1.45f + 400); if (o.Sides.Count > t) r *= 1.1f; r = MathF.Round(r / 100) * 100;
    }
    // 几队围成一圈，相邻两队正好隔 sep
    static float Ring(float sep, int teams) => teams <= 2 ? sep * .5f : sep * .5f / MathF.Sin(C.PI / teams);

    const string Brig = "es_bri";                                                               // 科尔特斯在特斯科科湖上造的双桅船：湖战固定带十三条，别处不自动买
    // ---------- 自动配兵 ----------
    // 每档分多少钱：重舰、中等、小船、鱼雷艇潜艇。三种口味：均衡、重舰、轻舰
    static readonly float[][] Share0 = [[.46f, .36f, .14f, .04f], [.82f, .14f, .04f, 0], [.10f, .46f, .36f, .08f]], Share14 = [[.56f, .18f, .10f, .16f], [.84f, .06f, .02f, .08f], [.18f, .30f, .22f, .30f]], Share15 = [[.62f, .20f, .06f, .12f], [.86f, .07f, .01f, .06f], [.14f, .42f, .16f, .28f]], Share16 = [[.50f, .26f, .12f, .12f], [.80f, .13f, .03f, .04f], [.12f, .40f, .24f, .24f]];
    static bool TorpOnly(ShipType t) => t.Sub || J.B(t.Raw, "tb");                                 // 网页版的“鱼雷艇”一档：两次大战的驱逐舰、鱼雷艇、快艇
    static partial void FillX(Side s, IReadOnlyList<Side> all, SeaMapDef map, uint seed, ref Dictionary<string, int> r)
    {
        var a = r = []; int e = EraI(s.Era), who = 0; for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], s)) who = i; float left = s.Funds > 0 ? s.Funds : Funds(all.Count), cash = left; var ban = ((who == 0 ? map?.No0 : map?.No1) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries); bool Ban(string k) => Array.IndexOf(ban, k) >= 0;
        bool lake = map is { Lake: true }, far = Ban("-") || map is { Ocean: true }; float Unit(ShipType t) => t.Cost * t.Pack;
        var L = SeaDb.Get.ShipsOf(s.Nation, s.Era).Where(t => !t.Scenario && !t.Fixed && !t.OwnOnly && t.Cost > 0 && (!t.LocalOnly || Ban("+")) && t.Key != Brig && !(e == 15 && t.Small && !Ban("~")) && !(far && !t.Sub && (t.Small || t.L < 45)) && !Ban(t.Key)).OrderByDescending(Unit).ThenBy(t => t.Id).ToList();
        if (lake) { var b = SeaDb.Get.ShipsOf(s.Nation, s.Era).FirstOrDefault(t => (t.LocalOnly || t.Key == Brig) && t.Cost > 0); if (b != null && b.Cost * b.Pack * 13 <= left) { a[b.Key] = Math.Min(13, b.Max > 0 ? b.Max : 13); return; } }
        if (L.Count == 0) L = [.. SeaDb.Get.ShipsOf(s.Nation, s.Era).Where(t => !t.Scenario && !t.Fixed && t.Cost > 0 && !t.LocalOnly && !Ban(t.Key)).OrderByDescending(Unit).ThenBy(t => t.Id)]; if (L.Count == 0) L = [.. SeaDb.Get.ShipsOf(s.Nation, s.Era).Where(t => t.Cost > 0 && !t.Fixed && !Ban(t.Key))]; if (L.Count == 0) return;
        float top = L.Max(Unit); int Tier(ShipType t) => TorpOnly(t) ? 3 : Unit(t) > top * .6f ? 0 : Unit(t) > top * .27f ? 1 : 2; var G = new List<ShipType>[4]; for (int i = 0; i < 4; i++) G[i] = [.. L.Where(t => Tier(t) == i)];
        var W = (float[])(e >= 16 ? Share16 : e == 15 ? Share15 : e == 14 ? Share14 : Share0)[s.Preset == "big" ? 1 : s.Preset == "lite" ? 2 : 0].Clone();
        if (G[0].Count == 0) { W[1] += W[0]; W[0] = 0; } if (G[1].Count == 0) { W[0] += W[1] * .6f; W[2] += W[1] * .4f; W[1] = 0; } if (G[3].Count == 0) { W[2] += W[3]; W[3] = 0; } if (G[2].Count == 0) { W[1] += W[2]; W[2] = 0; } if (G[0].Count + G[1].Count + G[2].Count == 0) W = [0, 0, 0, 1];
        int packs = 0, ships = 0, subs = 0; var R = new Rand(seed, 0, who, Use.SeaSetup, 1); bool Room(ShipType t) => a.GetValueOrDefault(t.Key) < (t.Max > 0 ? t.Max : 99) && packs < SeaC.Groups && ships + t.Pack <= SeaC.PerFac && Unit(t) <= left && !(e >= 15 && t.Sub && subs >= 4);
        void Add(ShipType t) { a[t.Key] = a.GetValueOrDefault(t.Key) + 1; packs++; ships += t.Pack; left -= Unit(t); if (t.Sub) subs++; }
        for (int k = 0; k < 4; k++) { var P = G[k]; float q = cash * W[k] * 1.04f; if (P.Count == 0) continue; for (int i = (int)(R.F() * P.Count), miss = 0; miss < P.Count; i++) { var t = P[i % P.Count]; if (Unit(t) <= q && Room(t)) { q -= Unit(t); Add(t); miss = 0; } else miss++; } if (k < 2) W[k + 1] += q / cash * .8f; }
        for (int j = 0; j < 40; j++) { var P = L.FindAll(t => Room(t) && !TorpOnly(t) && Tier(t) <= (s.Preset == "big" ? 1 : 2)); if (P.Count == 0) break; Add(P[(int)(R.F() * P.Count)]); }
        if (a.Count == 0) a[L.MinBy(Unit).Key] = 1;
    }

    // ---------- 太浅 ----------
    // 战场上够深、又连成一片的水。先粗粗分格，从中间往外漫；摆船和判“太浅”用同一套
    sealed class Deep
    {
        readonly bool[] _ok; readonly float _w, _c; readonly int _n; public readonly int Count; public readonly float Best;
        public Deep(Func<float, float, float> depth, float r, float need, int n)
        {
            _n = n; _w = r * .96f; _c = 2 * _w / n; _ok = new bool[n * n]; var d = new float[n * n]; for (int i = 0; i < d.Length; i++) { float x = At(i % n), z = At(i / n); d[i] = M0.Hyp(x, z) > r ? -1 : depth(x, z); Best = MathF.Max(Best, d[i]); }
            var seen = new bool[n * n]; var q = new Queue<int>(); List<int> best = []; for (int i = 0; i < d.Length; i++) if (d[i] >= need && !seen[i]) { var L = new List<int>(); seen[i] = true; q.Enqueue(i); while (q.Count > 0) { int k = q.Dequeue(), x = k % n, z = k / n; L.Add(k); if (x > 0) Go(k - 1); if (x < n - 1) Go(k + 1); if (z > 0) Go(k - n); if (z < n - 1) Go(k + n); } if (L.Count > best.Count) best = L; } foreach (int k in best) _ok[k] = true; Count = best.Count;
            void Go(int k) { if (!seen[k] && d[k] >= need) { seen[k] = true; q.Enqueue(k); } }
        }
        float At(int i) => -_w + (i + .5f) * _c;
        public bool In(float x, float z) { int i = (int)((x + _w) / _c), j = (int)((z + _w) / _c); return x > -_w && z > -_w && i < _n && j < _n && _ok[j * _n + i]; }
        // 从 (x,z) 往外找最近的一格，找不到返回 false
        public bool Nearest(ref float x, ref float z, float max) { float b = max * max; int at = -1; for (int i = 0; i < _ok.Length; i++) if (_ok[i]) { float dx = At(i % _n) - x, dz = At(i / _n) - z, d = dx * dx + dz * dz; if (d < b) { b = d; at = i; } } if (at < 0) return false; x = At(at % _n); z = At(at / _n); return true; }
    }
    static float Need(ShipType t) => 1.5f * t.Dr + 1;
    static partial void UnfitX(SeaMapDef m, Options o, ref string why)
    {
        if (m.Land.Length == 0 && m.Base > 30) return; float sep = 0, r = 0; SpanX(o, ref sep, ref r); if (o.Sep > 0) sep = o.Sep; ShipType deep = null; int ships = 0; for (int i = 0; i < o.Sides.Count; i++) { var s = o.Sides[i]; foreach (var (k, n) in s.Fleet ?? Fill(s, o.Sides, m, o.Seed * 31 + (uint)i)) if (n > 0 && SeaDb.Get.Ship.TryGetValue(k, out var t)) { ships += n * t.Pack; if (deep == null || t.Dr > deep.Dr) deep = t; } }
        if (deep == null) return; var w = new Deep((x, z) => SeaMap.DepthAt(m, r, x, z), r, Need(deep), 44); int teams = Math.Max(2, Teams(o.Sides)); float ring = Ring(sep, teams), a0 = SeaM.Compass(m.Axis) + C.PI; bool ok = w.Count > 0; string who = $"{deep.Name}吃水 {deep.Dr:0.#} 米";
        if (!ok) { why = $"太浅：{who}，图中最深 {MathF.Max(0, w.Best):0.#} 米"; return; }
        for (int i = 0; i < teams && ok; i++) { float x = MathF.Sin(a0 + C.TAU * i / teams) * ring, z = MathF.Cos(a0 + C.TAU * i / teams) * ring, x0 = x, z0 = z; if (!w.Nearest(ref x, ref z, .45f * ring)) { ok = false; why = $"太浅：{who}，第 {i + 1} 队开场的地方水深只有 {MathF.Max(0, SeaMap.DepthAt(m, r, x0, z0)):0.#} 米"; } }
        if (ok && w.Count < ships * (deep.L * 2 * (deep.L + 60)) / MathF.Pow(2 * .96f * r / 44, 2) * 2 + 6) why = $"摆不下：够深的水面太小，{who}";
    }

    // ---------- 队形 ----------
    struct Spot { public ShipSetup U; public ShipType T; public float X, V; public int Div, Seat; public Job Job; public bool Turn; } // X 往左手边多少米、V 往前多少米；Turn 纵列：整列横在敌人面前，侧着走
    sealed class Array0 { public List<Spot> O = []; public List<string> Div = []; public SeaForm Form; }
    // 自动选队形：靠桨走的占一多半排横队；英国两路，奥地利、清朝楔形，日本、阿兹特克横队，别的一字纵列
    static SeaForm AutoForm(string nat, List<ShipSetup> L) { float oar = 0, all = 0; foreach (var u in L) { var t = SeaDb.Get.Ship[u.Type]; all += t.L; if (t.Prop is Prop.Oar or Prop.OarSail) oar += t.L; } return oar > .55f * all ? SeaForm.Abreast : nat switch { "gb" => SeaForm.Two, "ah" or "qg" => SeaForm.Wedge, "az" or "jn" => SeaForm.Abreast, _ => SeaForm.Line }; }
    static bool Boat(ShipType t) => !t.Dd && !t.Sub && !t.Carrier && t.Prop >= Prop.Steam && (t.Small || t.Torp != null && t.L < 65 && t.Disp < 700);
    static float Swing(int i) => (i + 1 >> 1) * ((i & 1) == 1 ? 1 : -1);                             // 0 1 −1 2 −2：从中间往两边排
    static Array0 Arrange(SeaFleet f, float sep)
    {
        var a = new Array0(); int e = EraI(f.Era); var O = a.O; var db = SeaDb.Get; var all = f.Ships.Select(u => (u, t: db.Ship[u.Type])).OrderByDescending(q => q.t.Cost).ThenBy(q => q.t.Id).ToList(); bool gw = e >= 14, cw = e >= 16; var form = f.Form == SeaForm.Auto ? AutoForm(f.Nation, f.Ships) : f.Form; a.Form = form; if (all.Count == 0) return a;
        var boat = all.Where(q => Boat(q.t) || !gw && q.t.Dd).ToList(); var sub = all.Where(q => q.t.Sub).ToList(); var cv = all.Where(q => q.t.Carrier).ToList(); var dd = all.Where(q => gw && q.t.Dd && !q.t.Sub && !q.t.Carrier).ToList(); var big = all.Except(boat).Except(sub).Except(cv).Except(dd).ToList(); bool mod = cw && (cv.Count > 0 || big.Count > 0); if (cw && !mod) { big = dd; dd = []; } // 冷战没有大船时，驱逐舰自己排成主力
        float most = big.Count > 0 ? big[0].t.Cost : 0; bool Aux(ShipType t) => (e is 10 or 11 && (t.Decks < 2 || t.Prop >= Prop.Steam) && most >= 600 && t.Cost < .5f * most) || gw && !cw && t.Cost < .6f * most; var ln = big.Where(q => !Aux(q.t)).ToList(); var aux = big.Where(q => Aux(q.t)).ToList(); int di = 0; Job J0(ShipType t) => t.FireShip ? Job.Fire : Job.Line;
        void Put((ShipSetup u, ShipType t) q, float x, float v, int div, int seat, Job j, bool turn = false) => O.Add(new Spot { U = q.u, T = q.t, X = x, V = v, Div = div, Seat = seat, Job = j, Turn = turn }); float Front() => O.Count == 0 ? 0 : MathF.Max(0, O.Max(q => q.Turn ? 0 : q.V)); float Back() => O.Count == 0 ? 0 : MathF.Min(0, O.Min(q => q.V));
        if (ln.Count == 0) { }
        else if (form is SeaForm.Line or SeaForm.Auto)
        {
            int G = Math.Max(1, (ln.Count + 8) / 9); float Gp(ShipType t) => t.L * 1.75f + 34; var A = ln.Skip(1).ToList(); A.Insert(Math.Min(A.Count, ln.Count > 4 ? 2 : ln.Count > 2 ? 1 : 0), ln[0]); float u = A.Sum(q => Gp(q.t)) / 2; var seat = new int[G];     // 旗舰放在第一队中间偏前
            for (int i = 0; i < A.Count; i++) { int g = Math.Min(G - 1, i * G / A.Count); float w = Gp(A[i].t); Put(A[i], u - w / 2, 0, g, seat[g]++, J0(A[i].t), true); u -= w; } for (int i = 0; i < G; i++) a.Div.Add(G == 1 ? "主队" : i == 0 ? "前队" : i == G - 1 ? "后队" : G > 3 ? $"中队{i}" : "中队"); di = G;
        }
        else if (form == SeaForm.Two) { for (int g = 0; g < 2; g++) { float v = 0; int k = 0; for (int i = g; i < ln.Count; i += 2) { var t = ln[i].t; Put(ln[i], (g == 0 ? 1 : -1) * (t.L * 3.4f + 110), -v, g, k++, J0(t)); v += t.L * 1.9f + 36; } } a.Div.Add("左路纵队"); if (ln.Count > 1) a.Div.Add("右路纵队"); di = a.Div.Count; }
        else if (form == SeaForm.Ring) { float r = MathF.Max(160, ln.Sum(q => q.t.L * 1.6f + 20) / C.TAU); for (int i = 0; i < ln.Count; i++) { if (i == 0 && ln.Count > 4) { Put(ln[0], 0, 0, 0, 0, J0(ln[0].t)); continue; } float q = C.TAU * i / Math.Max(1, ln.Count - (ln.Count > 4 ? 1 : 0)); Put(ln[i], MathF.Sin(q) * r, MathF.Cos(q) * r, 0, i, J0(ln[i].t)); } a.Div.Add("环形阵"); di = 1; }
        else
        {
            bool w = form == SeaForm.Wedge, small = ln.Count(q => q.t.Prop is Prop.Oar or Prop.OarSail) * 2 > ln.Count; float gap = small ? MathF.Max(ln.Max(q => q.t.B + (q.t.Oars.Length > 0 ? 3 : 0)) * 2.1f + 16, 1.15f * ln.Max(q => q.t.L)) : MathF.Max(30, ln.Max(q => q.t.L)) * (e >= 13 ? 2.6f : 1.9f); int per = small ? 16 : w ? 99 : 12; float deep = MathF.Max(50, ln.Max(q => q.t.L) * 2.2f);
            for (int i = 0; i < ln.Count; i++) { int row = i / per, j = i % per; float k = Swing(j); Put(ln[i], k * gap, -row * deep - (w ? MathF.Abs(k) * gap * .55f : MathF.Abs(k) * 2), Math.Min(2, row), i - Math.Min(2, row) * per, J0(ln[i].t)); } int R = Math.Min(3, (ln.Count - 1) / per + 1); for (int i = 0; i < R; i++) a.Div.Add(w && R == 1 ? "楔形阵" : R == 1 ? "横队" : i == 0 ? "第一排" : i == 1 ? "第二排" : "第三排"); di = R;
        }
        float back = Back(); if (aux.Count > 0) { for (int i = 0; i < aux.Count; i++) Put(aux[i], Swing(i) * (aux.Max(q => q.t.L) * 3 + 60), back - 420, di, i, Job.Light); a.Div.Add(gw ? "巡洋舰" : "轻快船"); di++; }
        if (gw)
        {
            float f0 = Front(), wide = O.Count == 0 ? 500 : MathF.Max(500, O.Max(q => MathF.Abs(q.X))); List<(ShipSetup u, ShipType t)> guard = []; if (mod && cv.Count > 0) { dd = [.. dd.OrderByDescending(q => q.t.Sam.Length == 0 ? 0 : q.t.Sam.Max(s => s.Rounds * MathF.Max(1, s.Channels))).ThenBy(q => q.t.Id)]; guard = [.. dd.Take(Math.Min(cv.Count * 2, (dd.Count + 2) / 3))]; dd = [.. dd.Skip(guard.Count)]; }
            for (int i = 0; i < dd.Count; i++) { if (cw) { float t = dd.Count > 1 ? i / (dd.Count - 1f) * 2 - 1 : 0, q = t * 1.25f, r = 2600 + i % 2 * 700; Put(dd[i], MathF.Sin(q) * r * 1.5f, f0 + MathF.Cos(q) * r - 900, di, i, Job.Arc); continue; } int g = i / 6, G = (dd.Count + 5) / 6, j = i % 6, n = Math.Min(6, dd.Count - g * 6); Put(dd[i], (G > 1 ? (g / (G - 1f) * 2 - 1) * MathF.Min(wide + 500, 2600) : 0) + (j - (n - 1) / 2f) * 150, f0 + 1300 + j % 2 * 170, di, i, Job.Dd); } if (dd.Count > 0) { a.Div.Add(cw ? "护航舰" : "驱逐舰"); di++; }
            for (int i = 0; i < boat.Count; i++) Put(boat[i], Swing(i) * (cw ? 210 : 70), f0 + (cw ? 3600 : 2600), di, i, Job.Boat); if (boat.Count > 0) { a.Div.Add(cw ? "快艇" : "鱼雷快艇"); di++; }
            for (int i = 0; i < sub.Count; i++) Put(sub[i], Swing(i) * (cw ? 3400 : e == 15 ? 1900 : 1500) + (sub.Count % 2 == 1 ? 0 : 750), f0 + MathF.Min(cw ? 7000 : e == 15 ? 4600 : 3000, sep * .3f), di, i, Job.Sub); if (sub.Count > 0) { a.Div.Add("潜艇"); di++; }
            if (cv.Count > 0) { float b0 = Back() - (ln.Count + aux.Count + dd.Count > 0 ? 3400 : 0), odd = cv.Count % 2 == 1 ? 0 : 650; for (int i = 0; i < guard.Count; i++) { int k = i % cv.Count; Put(guard[i], Swing(k) * 1300 + odd + (i < cv.Count ? 1 : -1) * 750, b0 - k % 2 * 500 + 700, di, i, Job.Guard); } if (guard.Count > 0) { a.Div.Add("航母护卫"); di++; } for (int i = 0; i < cv.Count; i++) Put(cv[i], Swing(i) * 1300 + odd, b0 - i % 2 * 500, di, i, Job.Cv); a.Div.Add("航空母舰"); }
        }
        else { for (int i = 0; i < boat.Count; i++) Put(boat[i], Swing(i) * 90, back - 500, di, i, Job.Boat); if (boat.Count > 0) { a.Div.Add("鱼雷艇"); di++; } for (int i = 0; i < sub.Count; i++) Put(sub[i], Swing(i) * 300, f0Old(), di, i, Job.Sub); if (sub.Count > 0) { a.Div.Add("潜艇"); di++; } for (int i = 0; i < cv.Count; i++) Put(cv[i], Swing(i) * 600, back - 900, di, i, Job.Cv); if (cv.Count > 0) a.Div.Add("航空母舰"); float f0Old() => Front() + .2f * sep; }
        return a;
    }

    static partial void DeployX(Options o, SeaSetup s, float sep, ref bool done)
    {
        done = true; var map = o.Map ?? SeaDb.Get.Maps[0]; var sea = SeaMap.Get(SeaDb.Get.Map.GetValueOrDefault(map.Key) ?? map, s.R); float ax = SeaM.Compass(map.Axis) + C.PI, wf = MathF.Atan2(-s.Wind.X, -s.Wind.Z); bool windy = s.Wind.Length() > .3f; var keys = new List<int>(); var team = new int[s.Fleets.Count]; for (int i = 0; i < s.Fleets.Count; i++) { int k = s.Fleets[i].Team < 0 ? 1000 + i : s.Fleets[i].Team; if (!keys.Contains(k)) keys.Add(k); team[i] = keys.IndexOf(k); }
        int T = Math.Max(2, keys.Count); float ring = Ring(sep, T); var had = new List<(ShipSetup u, ShipType t)>(); var bays = new Dictionary<int, Deep>(); var R = new Rand(s.Seed, 0, 0, Use.SeaSetup, 2); Deep Bay(ShipType t) { int k = (int)MathF.Ceiling(Need(t)); if (!bays.TryGetValue(k, out var d)) bays[k] = d = new Deep(sea.Depth, s.R, k, 96); return d; }
        for (int t = 0; t < keys.Count; t++)
        {
            float a = ax + C.TAU * t / T, h0 = M0.Wrap(a + C.PI), fx = MathF.Sin(h0), fz = MathF.Cos(h0), lx = fz, lz = -fx; var mine = Enumerable.Range(0, s.Fleets.Count).Where(i => team[i] == t).ToList(); var arr = mine.ConvertAll(i => Arrange(s.Fleets[i], sep));
            // 同一队的几方并排；太宽了就分前后两行
            float Wide(Array0 q) => q.O.Count == 0 ? 0 : q.O.Max(p => p.X + p.T.L * .7f) - q.O.Min(p => p.X - p.T.L * .7f); float Tall(Array0 q) => q.O.Count == 0 ? 0 : q.O.Max(p => p.V + p.T.L * .7f) - q.O.Min(p => p.V - p.T.L * .7f); float room = T == 2 ? 1.3f * s.R : 1.7f * ring * MathF.Tan(C.PI / T), gap = 260 + .04f * sep; int rows = 1; while (rows < mine.Count && arr.Sum(Wide) / rows + gap * ((mine.Count + rows - 1) / rows - 1) > room) rows++; int per = (mine.Count + rows - 1) / rows; float deep = 0;
            for (int row = 0; row < rows; row++)
            {
                var K = Enumerable.Range(row * per, Math.Max(0, Math.Min(per, mine.Count - row * per))).ToList(); if (K.Count == 0) break; float w = K.Sum(k => Wide(arr[k])) + gap * (K.Count - 1), at = w / 2, tall = 0; foreach (int k in K) { float wk = Wide(arr[k]), mid = arr[k].O.Count == 0 ? 0 : (arr[k].O.Max(p => p.X + p.T.L * .7f) + arr[k].O.Min(p => p.X - p.T.L * .7f)) / 2, off = K.Count == 1 ? 0 : at - wk / 2 - mid; Fleet(s.Fleets[mine[k]], arr[k], off, -deep); at -= wk + gap; tall = MathF.Max(tall, Tall(arr[k])); } deep += tall + gap;
            }
            void Fleet(SeaFleet f, Array0 q, float off, float back)
            {
                float cx = MathF.Sin(a) * ring + lx * off + fx * back, cz = MathF.Cos(a) * ring + lz * off + fz * back; f.HomeX = MathF.Sin(a) * s.R; f.HomeZ = MathF.Cos(a) * s.R; f.HomeDir = h0; f.Form = q.Form; f.Groups = [.. q.Div]; if (q.O.Count == 0) return; int flag = 0; for (int i = 1; i < f.Ships.Count; i++) if (SeaDb.Get.Ship[f.Ships[i].Type].Cost > SeaDb.Get.Ship[f.Ships[flag].Type].Cost) flag = i; if (f.Ships.Count > 0 && !f.Ships.Exists(u => u.Flag)) f.Ships[flag].Flag = true;
                // 纵列开场就侧着走：挑不顶风、朝着开阔水面的那一头。三方以上都往同一个旋向侧开，免得相撞
                float Bad(int g) { float h = M0.Wrap(h0 + g * 1.05f), v = windy && MathF.Abs(M0.Wrap(h - wf)) < 1.2f && q.O[0].T.Prop == Prop.Sail ? 3 : 0, step = MathF.Max(400, .11f * sep); foreach (float d in new[] { step, step * 2.3f }) if (sea.Depth(cx + MathF.Sin(h) * d, cz + MathF.Cos(h) * d) < Need(q.O.MaxBy(p => p.T.Dr).T)) v++; return v; } int turn = T > 2 ? 1 : Bad(1) <= Bad(-1) ? 1 : -1;
                foreach (var p in q.O)
                {
                    float u = p.Turn ? p.X * turn : p.X, x = cx + lx * u + fx * p.V, z = cz + lz * u + fz * p.V, h = p.Turn ? M0.Wrap(h0 + turn * 1.05f) : h0; if (windy && p.T.Prop == Prop.Sail && MathF.Abs(M0.Wrap(h - wf)) < 1.22f) h = M0.Wrap(wf + (M0.Wrap(h - wf) < 0 ? -1.25f : 1.25f)); bool open = sea.Max < -Need(p.T); var bay = open ? null : Bay(p.T); float X = x, Z = z; bool ok = Fits(X, Z);
                    for (int k = 0; !ok && k < 40 && !(open && M0.Hyp(X, Z) < .93f * s.R); k++) { X *= .94f; Z *= .94f; ok = Fits(X, Z); }
                    if (!ok) { float st = MathF.Max(60, p.T.L * 1.2f); X = x; Z = z; if (bay != null && !bay.In(X, Z)) bay.Nearest(ref X, ref Z, 1e6f); float x1 = X, z1 = Z; for (int k = 1; !ok && k < 2600; k++) { float g = k * 2.39996f, r = st * MathF.Sqrt(k) * .8f; X = x1 + MathF.Sin(g) * r; Z = z1 + MathF.Cos(g) * r; ok = Fits(X, Z); } if (!ok) { X = x1; Z = z1; } }
                    var S = p.U; S.X = X; S.Z = Z; S.Dir = h; S.Group = p.Div; S.Job = p.Job; S.Seat = (short)p.Seat; had.Add((S, p.T));
                    bool Fits(float qx, float qz)
                    {
                        if (M0.Hyp(qx, qz) > .95f * s.R || bay != null && !bay.In(qx, qz)) return false; float need = Need(p.T), sn = MathF.Sin(h), cs = MathF.Cos(h); if (!open && (sea.Depth(qx, qz) < need || sea.Depth(qx + sn * p.T.L * .5f, qz + cs * p.T.L * .5f) < need || sea.Depth(qx - sn * p.T.L * .5f, qz - cs * p.T.L * .5f) < need)) return false;
                        foreach (var (b, t2) in had) { float dx = b.X - qx, dz = b.Z - qz, far = (p.T.L + t2.L) * .5f + 30; if (dx * dx + dz * dz > far * far) continue; float c = MathF.Abs(MathF.Cos(b.Dir - h)), v = MathF.Abs(MathF.Sin(b.Dir - h)), ow = (p.T.Oars.Length > 0 ? 6 : 0) + (t2.Oars.Length > 0 ? 6 : 0); if (MathF.Abs(dx * cs - dz * sn) < (p.T.B + t2.B * c + t2.L * v) * .5f + 6 + ow && MathF.Abs(dx * sn + dz * cs) < (p.T.L + t2.L * c + t2.B * v) * .5f + 8) return false; } return true;
                    }
                }
            }
        }
    }
}
