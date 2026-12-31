using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战合同自检：每次合并都跑。seatest [哪几组…] [stub=all]。组：sys waves axes hull air aim src same order pack book alloc speed host nats
// 各组自己的规则自检写在自己的文件里（SeaHullTest、SeaHarmTest……），不加到这里
public static class SeaTest
{
    static int _n, _bad; static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } } static void Near(float a, float b, float tol, string what) => Ok(MathF.Abs(a - b) <= tol, $"{what}：得 {a:0.#####}，应为 {b:0.#####} ±{tol:0.#####}");
    public static int Run(string[] a)
    {
        SeaParts.Stubs = SeaField.Arg(a, "stub", ""); SeaDb.ForceStub = SeaParts.Stubs == "all" || a.Contains("stubdb"); var want = a.Where(q => !q.Contains('=') && q != "stubdb").ToArray();
        (string, Action)[] all = [("sys", Sys), ("waves", WavesT), ("axes", AxesT), ("hull", Hull), ("air", AirT), ("aim", AimT), ("src", Src), ("same", Same), ("order", Order), ("pack", Pack), ("book", Book), ("alloc", Alloc), ("speed", Speed), ("host", Host), ("nats", Nats)];
        foreach (var (k, f) in all) { if (want.Length > 0 && !want.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    // 九个子系统都装上了；资料能建索引；年代参数每条船一份
    static void Sys()
    {
        var p = SeaParts.Make(); foreach (var (k, o, stub) in p.List()) { Ok(o != null, k + " 没装"); Console.WriteLine($"    {k,-7} {(stub ? "替身" : o.GetType().FullName)}"); } var d = SeaDb.Get; Console.WriteLine($"    资料：{(d.Real ? "真" : "样船")}，船型 {d.Ships.Length} 炮 {d.Guns.Length} 弹 {d.Ammo.Length} 国家×年代 {d.Navies.Length} 海图 {d.Maps.Length}");
        Fleets(); foreach (var t in d.Ships) { Ok(t.L > 0 && t.B > 0 && t.Dr > 0 && t.Disp > 0 && t.Crew > 0, t.Key + " 缺长宽吃水、排水量或船员"); Ok(t.Scenario || t.Cost > 0 && t.Nats.Length > 0, t.Key + " 没有造价或国家，又没标“只给剧本用”"); foreach (var q in t.Sam) Ok(q.Channels > 0, $"{t.Key} 的防空导弹 {q.Key} 没写通道数"); Ok(t.Eras.Length > 0, t.Key + " 没有年代"); foreach (var e in t.Eras) Ok(GameDb.Get.Era.ContainsKey(e), t.Key + " 年代 " + e); }
        foreach (var s in d.Steels.Cast<object>().Concat(d.Guns).Concat(d.Torps).Concat(d.Mines).Concat(d.Charges).Concat(d.Msls).Concat(d.Planes).Concat(d.Sensors)) Ok(!string.IsNullOrEmpty((string)s.GetType().GetField("Src").GetValue(s)) || !d.Real, $"{s.GetType().Name} {s.GetType().GetField("Key").GetValue(s)} 没写出处，也没标“估”");
        var b = SeaField.Make(SeaField.Big(3, 6, "gp", "nap", "w2")); Ok(b.Ships.Select(s => s.K.Era).Distinct().Count() == 3, "三个年代的船应该各带各的参数"); Ok(b.Ships.Where(s => s.K.EraI < 14).All(s => !s.K.Radio && !s.K.Director), "没有无线电和指挥仪的年代不许有");
        Ok(d.Ships.All(t => t.Sub || t.Torp == null || t.TorpReload >= 0) && b.Ships.All(s => s.K.AimErr > 0 && s.K.OpenFire > 0 && s.K.Crowd > 0), "瞄准误差、最远开火、被围的距离要有数");
        foreach (var s in new[] { "fr", "fr:xyz", "qqq:nap", "fr:nap/x", "fr:nap=没有这种船*2", "fr:nap=*两" }) Bad("写错的 side=" + s, () => SeaSkirmish.Parse(s)); var L = SeaSkirmish.Parse($"{SeaField.Nat("nap", 0)}:nap:5000/1,{SeaField.Nat("nap", 1)}:nap/2=**3"); Ok(L[0].Funds == 5000 && L[0].Team == 1 && L[1].Team == 2 && L[1].Fleet.Values.Single() == 3, "side= 的资金、队号、船数没认对");
        // 编号写错要在载入时报出来；盖上去的几张表按字段名填
        try
        {
            Bad("陆战弹药表里没有的弹种", () => SeaDb.Fake(q => q.Guns[0].Shells = [3000])); Bad("海战弹用了陆战的爆炸编号", () => SeaDb.Fake(q => q.Ammo[1].Burst = 1)); Bad("爆炸编号超出", () => SeaDb.Fake(q => q.Ammo[1].Burst = 4500)); SeaDb.Drop(); if (!d.Real) { SeaDb.NeedReal = true; Bad("发布版没有真数据", () => _ = SeaDb.Get); SeaDb.NeedReal = false; }
            JsonElement J(string s) => JsonDocument.Parse(s).RootElement; SeaDb.Fake(_ => { }); var q = SeaDb.Get; string nat = SeaField.Nat("nap", 0), no = SeaField.Nat("nap", 1); q.People(J($"{{\"nap\":{{\"{nat}\":{{\"AimErr\":0.5}},\"*\":{{\"AimErr\":2,\"Skill\":0.7}}}}}}")); q.Fit(J("{\"ammo\":{\"s_24\":{\"F\":1.25,\"src\":\"试\"}},\"steel\":{\"oak\":{\"OakA\":2e7,\"OakB\":1e-5}}}")); q.Words(J("{\"a\":\"甲\"}")); q.Words(J("{\"a\":\"乙\"}"));
            Ok(q.NavyOf(nat, "nap").AimErr == .5f && q.NavyOf(no, "nap").AimErr == 2 && q.NavyOf(nat, "nap").Skill == .7f && q.AmmoBy["s_24"].F == 1.25f && q.WoodOf(q.Steel["oak"].Id) == (2e7f, 1e-5f) && q.WoodOf(-1) == Terminal.Oak && q.Word("a") == "乙", "people、fit、文字没有盖上去"); float e0 = q.KitOf(q.Ship["s_74"], nat, "nap", 1).AimErr, e1 = q.KitOf(q.Ship["s_74"], no, "nap", 1).AimErr; Near(e1 / e0, 4, .01f, "国家的瞄准误差倍数"); Bad("people.json 写了没有的字段", () => q.People(J("{\"nap\":{\"*\":{\"AimEr\":1}}}"))); Bad("fit.json 改了不归它的数", () => q.Fit(J("{\"ammo\":{\"s_24\":{\"M\":1}}}")));
        }
        finally { SeaDb.NeedReal = false; SeaDb.Drop(); }
    }
    static void Bad(string what, Action f) { try { f(); Ok(false, what + "：没有报错"); } catch (Exception) { Ok(true, what); } }
    // 每个用例的每一方都至少有一条船，不然等于没测
    static void Fleets() { foreach (var c in Set()) foreach (var f in SeaSkirmish.Build(SeaField.Opt(c)).Fleets) Ok(f.Ships.Count > 0, $"{Short(c)}：{f.Nation}:{f.Era} 一条船都没有"); }
    // 打海战的国家和年代只有这些（data.md 第 8 节）。样船资料里谁都有，真数据来了才露馅的写法靠它提前查出来；顺便放一条没有国家和造价的剧本船
    const string RealNats = "bz eg ht my;ia nv el cu;gp gk mk pe qn;rr ro ca mk se;re ri ga de ha;em vk ag nm mf um tg;hm cr ay mo sg;lm en fq ot mg;dis es te pt fv az jn mi ic;tyw sw hr sp fb ec nd;syw ge fk px au;nap gb fr pr ep ao ru am;in us cs pk fi ah bc rs qb bk;bx bx bw qg jp fz gz uz;ww wb wd wf wu wi wr wa;w2 xb xf xd xu xi xr xj xc;c6 va vb vr vc vn;c8 za zb zr zc;m0 ua ub ur uc;m2 ya yb yr yc yk yp";
    static void Nats()
    {
        try
        {
            var T = RealNats.Split(';').Select(s => s.Split(' ')).ToDictionary(s => s[0], s => s[1..]); SeaDb.Fake(d => { d.Navies = [.. T.Append(new KeyValuePair<string, string[]>("bx", ["zu"])).SelectMany(p => p.Value.Select(n => new Navy { Nat = n, Era = p.Key, Name = n, Flag = n }))]; /* zu 有海军这一条，却一条船都没有 */ foreach (var s in d.Ships) if (s.Nats.Length > 1) s.Nats = [.. s.Eras.SelectMany(e => T[e]).Distinct()]; var x = d.Ships.First(s => s.Key == "s_74"); d.Ships = [.. d.Ships, new ShipType { Key = "s136x", Name = "剧本船", Eras = ["nap"], Scenario = true, Hull = x.Hull, Fam = x.Fam, Prop = x.Prop, L = 60, B = 16, Dr = 7.5f, Fb = 8, Disp = 4500, Crew = 1000, Kt = 10, MastTop = 60, Src = "估" }]; });
            Ok(SeaDb.Get.Navies.Length == 108, $"国家×年代应为 108，是 {SeaDb.Get.Navies.Length}"); Bad("没有船的国家", () => SeaSkirmish.Parse("zu:bx")); Bad("这年代没有这一国", () => SeaSkirmish.Parse("gb:w2")); Sys0(); Hull(); foreach (var c in Set()) { var b = SeaField.Make(c); SeaField.Run(b, 20); Sane(b, c); Ok(!b.Over, $"{Short(c)}：二十秒就结束了（{b.Why}）"); } var g = SeaField.Make("gb:nap=s136x*2,fr:nap"); SeaField.Run(g, 20); Ok(!g.Over && g.Fac[0].Str > .5f, "没有造价的剧本船也要算得出战力");
        }
        finally { SeaDb.Drop(); }
    }
    static void Sys0() { Fleets(); foreach (var e in GameDb.Get.SeaEras) for (int i = 0; i < 9; i++) Ok(SeaDb.Get.NavyOf(SeaField.Nat(e.Key, i), e.Key) != null, e.Key + " 取国家"); }

    static void WavesT()
    {
        Near(Waves.Omega(34), 1.3464f, .0005f, "34 米浪的角频率"); Near(Waves.Omega(21), 1.7133f, .0005f, "21 米"); Near(Waves.Omega(12.5f), 2.2206f, .0005f, "12.5 米"); Near(Waves.Omega(7.8f), 2.8111f, .0005f, "7.8 米"); Near(Waves.Omega(150), .6410f, .0005f, "150 米");
        var ph = new float[Waves.N]; var r = new Rand(3, 0, 0, Use.Misc);
        foreach (var (u, h, l) in new[] { (3f, .5f, 60f), (9f, 1.6f, 90f), (17f, 5f, 160f), (25f, 9f, 220f) })
        {
            var w = new Waves(new Vector3(u * .8f, 0, u * .6f), h, l, 1.1f, 7); float worst = 0, wn = 0, sum = 0, top = 0; int n = 20000; double sq = 0; w.Phase(0, ph);
            for (int i = 0; i < 400; i++) { float qx = r.R(-9000, 9000), qz = r.R(-9000, 9000); w.Phase(r.R(0, 7200), ph); var p = w.Move(qx, qz, ph); var at = w.At(p.X, p.Z, ph); worst = MathF.Max(worst, MathF.Abs(at.Y - p.Y)); float e = .05f; var g = new Vector3(w.Y(p.X - e, p.Z, ph) - w.Y(p.X + e, p.Z, ph), 2 * e, w.Y(p.X, p.Z - e, ph) - w.Y(p.X, p.Z + e, ph)); wn = MathF.Max(wn, Vector3.Distance(Vector3.Normalize(g), at.N)); }
            for (int i = 0; i < n; i++) { w.Phase(i * 37.7, ph); float y = w.Y(r.R(-9000, 9000), r.R(-9000, 9000), ph); sum += y; sq += y * y; top = MathF.Max(top, MathF.Abs(y)); } float hs = 4 * (float)Math.Sqrt(sq / n);
            Ok(worst < .03f + h * .01f, $"风 {u}：水面高和网格差 {worst:0.000} 米"); Ok(wn < .06f, $"风 {u}：法线差 {wn:0.000}"); Ok(MathF.Abs(hs / w.Hs - 1) < .12f, $"风 {u}：量出来的有义波高 {hs:0.00}，应为 {w.Hs:0.00}"); Ok(top <= w.Top * 1.001f, "超过浪尖上限");
            w.Ride(100, 50, .3f, 40, 10, 0, ph, out float y1, out _, out _); w.Ride(100, 50, .3f, 300, 40, 0, ph, out float y2, out float p2, out _); w.Ride(100, 50, .3f, 300, 40, 100, ph, out float y3, out _, out _); Ok(MathF.Abs(y3) <= MathF.Abs(y2) + 1e-4f || MathF.Abs(y3) < .5f, "越深浪应该越小"); Ok(!float.IsNaN(y1 + y2 + p2), "NaN");
            Console.WriteLine($"    风 {u,4} 米/秒 涌 {h} 米：有义波高 {w.Hs:0.00}，横移 {w.S:0.00}，反推误差 {worst * 1000:0.0} 毫米");
        }
        // 平水面上不许有浪；长时间以后相位不丢精度
        var c = new Waves(default, 0, 80, 0, 1, 0); Near(c.Y(10, 20, 100.0), 0, 1e-4f, "没风没涌"); var q = new Waves(new Vector3(8, 0, 0), 1, 90, 0, 1); float d0 = 0; for (int i = 0; i < 200; i++) { double t = 7200 + i * .1; d0 = MathF.Max(d0, MathF.Abs(q.Y(5, 5, t + .1) - q.Y(5, 5, t))); } Ok(d0 < q.Top * .6f, "两小时以后水面跳动");
    }

    static void AxesT()
    {
        var a = new Axes(new SeaPose { Dir = 0 }); Ok(a.Z == new Vector3(0, 0, 1) && Vector3.Distance(a.X, new Vector3(1, 0, 0)) < 1e-6f, "朝南时左舷应在东"); a = new Axes(new SeaPose { Dir = C.PI / 2 }); Ok(Vector3.Distance(a.Z, new Vector3(1, 0, 0)) < 1e-5f && Vector3.Distance(a.X, new Vector3(0, 0, -1)) < 1e-5f, "朝东时左舷应在北");
        Ok(new Axes(new SeaPose { Roll = .3f }).World(new Vector3(-5, 0, 0)).Y < 0, "右倾为正：右舷下沉"); Ok(new Axes(new SeaPose { Pitch = .2f }).World(new Vector3(0, 0, 50)).Y < 0, "埋首为正：船头下沉"); var r = new Rand(1, 0, 0, Use.Misc);
        for (int i = 0; i < 200; i++) { var p = new SeaPose { X = r.R(-30000, 30000), Y = r.R(-5, 5), Z = r.R(-30000, 30000), Dir = r.R(-3, 3), Pitch = r.R(-.5f, .5f), Roll = r.R(-2, 2) }; var x = new Axes(p); var v = new Vector3(r.R(-20, 20), r.R(-10, 40), r.R(-150, 150)); Ok(Vector3.Distance(x.Local(x.World(v)), v) < .02f, "来回换算"); Ok(Vector3.Distance(Vector3.Cross(x.X, x.Y), x.Z) < 1e-4f, "右手系"); }
        Near(SeaM.Compass(0), C.PI, 1e-5f, "罗盘正北"); Near(SeaM.Compass(90), C.PI / 2, 1e-5f, "罗盘正东"); Near(SeaM.ToCompass(SeaM.Compass(217)), 217, .01f, "罗盘来回"); Near(SeaM.Horizon(30, 20) / 1000, 35.5f, .2f, "三十米看二十米（公里）");
    }

    // 每种船型：静水里排水量和吃水对得上，稳得住，炮座都在船上、编号都有效
    static void Hull()
    {
        var h = SeaParts.Make().Hulls; var d = SeaDb.Get; int real = 0; Span<ShipHit> hs = stackalloc ShipHit[64]; foreach (var t in d.Ships)
        {
            var q = h.Of(t); if (q.Real) real++; Ok(ReferenceEquals(q, h.Of(t)), t.Key + " 每次给的不是同一个对象"); Ok(q.Comps.Length > 0, t.Key + " 没有舱"); float dr = q.DraftOf(t.Disp); Ok(MathF.Abs(dr / t.Dr - 1) < .04f, $"{t.Key} 满载吃水 {dr:0.00}，应为 {t.Dr:0.00}"); if (!t.Sub) { float gm = q.At(q.Kb, t.Dr) + q.At(q.Bm, t.Dr) - q.Kg; Ok(gm > .1f, $"{t.Key} 稳心高 {gm:0.00}，自己就会翻"); }
            float vol = q.Comps.Sum(c => c.Vol); Ok(MathF.Abs(vol / q.Vol[^1] - 1) < .25f, $"{t.Key} 分舱容积合计 {vol:0}，船壳容积 {q.Vol[^1]:0}");
            foreach (var m in q.Mounts) { Ok(MathF.Abs(m.P.X) <= t.B * .75f + 2 && MathF.Abs(m.P.Z) <= t.L * .6f + 2 && m.P.Y > -t.Dr - 1 && m.P.Y < q.Top + 5, $"{t.Key} 炮座不在船上 {m.P}"); Ok(m.Comp >= 0 && m.Comp < q.Comps.Length && m.Barrels > 0 && m.Gun < d.Guns.Length && m.Group < q.Mounts.Length, $"{t.Key} 炮座编号"); }
            if (t.Carrier) { var f = q.Fly; Ok(f != null && f.Z1 > f.Z0 && f.Left(0) > 3 && f.Right(0) > 3 && f.Lifts.Length > 0, t.Key + " 没有飞行甲板或升降机"); if (f != null) { foreach (var l in f.Lifts) Ok(l.Z - l.HalfZ > f.Z0 && l.Z + l.HalfZ < f.Z1, t.Key + " 升降机不在甲板上"); Ok(f.Touch.Z > f.Z0 && f.Touch.Z < f.Barrier && f.Barrier <= f.Front && f.Front < f.Z1, t.Key + " 着舰点、拦阻网、排位前沿的先后不对"); } }
            // 拿有这种船的第一国开一场；只给剧本用的船没有国家，随便一国都行
            string era = t.Eras.FirstOrDefault(e => d.Navies.Any(n => n.Era == e && t.Nats.Contains(n.Nat))) ?? t.Eras[0], nat = d.Navies.FirstOrDefault(n => n.Era == era && t.Nats.Contains(n.Nat))?.Nat ?? SeaField.Nat(era, 0);
            var s = new Vector3(t.B * 3, -.2f, 0); var b = SeaField.Make($"{nat}:{era}={t.Key}*1"); var sh = b.Ships[0]; Ok(h.Ray(sh, s, -s with { Y = -.2f }, out var x) && x.P.X > 0 && x.N.X > .3f && x.K == HitK.Skin, t.Key + " 从左舷打进来应该先碰到左舷外板"); Ok(!h.Ray(sh, s + new Vector3(0, q.Top + 50, 0), -s + new Vector3(0, q.Top + 50, 0), out _), t.Key + " 桅顶上空不该碰到东西");
            int n = h.Walk(sh, s, -s with { Y = -.2f }, hs); Ok(n >= 2, t.Key + " 穿过整条船至少两层"); for (int i = 1; i < n; i++) Ok(hs[i].T >= hs[i - 1].T, t.Key + " 各层要按先后排");
        }
        Console.WriteLine($"    {d.Ships.Length} 种船型，{real} 种用真网格");
    }

    // 随高度变稀的空气：406 毫米炮的射程（reuse.md 7.2），和密度不变时的差
    static void AirT()
    {
        Drag.Air(0, out float ro, out float sn); Ok(ro == 1 && sn == 1, "海面"); Drag.Air(11000, out ro, out sn); Near(ro, .2971f, .002f, "11 公里的密度比"); Near(sn, .8671f, .002f, "11 公里的音速比"); Drag.Air(16000, out ro, out _); Near(ro, .1351f, .004f, "16 公里的密度比");
        float Fly(float deg, bool thin) { float kb = Drag.Rho * 1.10f * (C.PI * .25f * .406f * .406f) / (2 * 1225), e = deg * C.PI / 180, h = .025f; Vector3 p = default, v = new(MathF.Cos(e) * 762, MathF.Sin(e) * 762, 0), q = p; while (true) { q = p; float a = 1, b = 1; if (thin) Drag.Air(p.Y, out a, out b); Drag.Step(ref p, ref v, DragShape.G7, kb, default, 0, h, a, b); if (p.Y < 0) return q.X + (p.X - q.X) * q.Y / (q.Y - p.Y); } }
        Near(Fly(45, true), 38720, 390, "406 毫米 45 度射程"); Near(Fly(15, true), 21657, 220, "15 度"); Near(Fly(45, false), 30260, 310, "密度不变时 45 度"); Vector3 p1 = default, v1 = new(300, 200, 5), p2 = p1, v2 = v1; for (int i = 0; i < 200; i++) { Drag.Step(ref p1, ref v1, DragShape.G7, 1e-4f, new Vector3(3, 0, 1), 0, .01f); Drag.Step(ref p2, ref v2, DragShape.G7, 1e-4f, new Vector3(3, 0, 1), 0, .01f, 1, 1); } Ok(p1 == p2 && v1 == v2, "空气参数取 1 时要和旧的逐位相同");
        var fc = new AmmoDef { Key = "x", M = 1225, Dc = .406f, DRef = .406f, V0 = 762, Kind = Contact2.Shot, P0 = 829 }; var ft = Terminal.Of(fc, 500); int thru = 0; for (int i = 0; i < 400; i++) { var r = new Rand(1, i, 0, Use.Misc); var t = ft; if (Terminal.Plate(ref t, 25, 1, MathF.Sin(3 * C.PI / 180), false, ref r) == Layer.Through) thru++; } int plain = thru; fc.Graze = 12; thru = 0; for (int i = 0; i < 400; i++) { var r = new Rand(1, i, 0, Use.Misc); var t = ft; if (Terminal.Plate(ref t, 25, 1, MathF.Sin(3 * C.PI / 180), false, ref r) == Layer.Through) thru++; } Ok(plain == 400 && thru is > 40 and < 200, $"擦着薄甲板：没设时穿 {plain}/400，设了穿 {thru}/400");
    }

    // 瞄准：两条船都在动，不加散布，真的让弹飞过去，落点误差不到 10 米。水面放平，不然浪高会算进去
    static void AimT()
    {
        var set = SeaSkirmish.Build(SeaField.Opt(SeaDb.Get.Real ? SeaField.Big(2, 2, "w2") : "us:w2=s_bb*1,jp:w2=s_bb*1")); set.Wind = default; set.SwellH = 0; foreach (var f in set.Fleets) foreach (var u in f.Ships) { u.X += 60000; u.Z += 60000; } var b = new SeaBattle(set); var db = SeaDb.Get; float worst = 0;
        foreach (var g in db.Guns.Where(g => !g.Auto).GroupBy(g => (int)(g.Cal / 60)).Select(g => g.First())) foreach (float k in new[] { .2f, .5f, .85f }) foreach (int e in new[] { 0, 1, 2 })
                {
                    var a = db.AmmoOf(g.Shells[0]); float d = b.Sys.Shots.Range(a, a.V0, MathF.Min(g.ElMax, .6f)) * k; if (d < 30) continue; float fast = a.V0 > 300 ? 15 : 4; Vector3 vs = e == 0 ? default : new Vector3(fast, 0, 0), vt = e == 2 ? new Vector3(-fast * .7f, 0, fast * .5f) : default, from = new(0, 8, 0), to = new(d * .3f, 0, d * .954f); string w = $"{g.Name} {d:0} 米 {(e == 0 ? "都不动" : e == 1 ? "自己动" : "都在动")}";
                    if (!b.Sys.Shots.Aim(a, a.V0, from, to, vt, vs, false, out var v, out float tof)) { Ok(false, w + "：说打不到"); continue; } Near(v.Length(), a.V0, a.V0 * 1e-3f, w + "：对船的初速"); b.Shots.Add(new SeaShot { P = from, P0 = from, V = v + vs, Ammo = (short)a.Id, Mount = -1, Fac = 0, Ship = -1, Tgt = -1, Plane = -1, N = 1 }); float t0 = b.T; Ev hit = default; for (int i = 0; i < 2000 && hit.T == EvT.None; i++) { b.Events.Clear(); b.Step(); foreach (var q in b.Events) if (q.T == EvT.Splash && q.A < 0) hit = q; }
                    Ok(hit.T == EvT.Splash, w + "：没见它落水"); var p = to + vt * tof; float miss = SeaM.Dist(hit.P.X, hit.P.Z, p.X, p.Z); worst = MathF.Max(worst, miss); Ok(miss < 10, $"{w}：偏了 {miss:0.0} 米"); Ok(MathF.Abs(b.T - t0 - tof) < .3f + tof * .01f, $"{w}：说飞 {tof:0.0} 秒，飞了 {b.T - t0:0.0}"); b.Shots.Span.Clear(); b.Shots.N = 0;
                }
        Console.WriteLine($"    最大误差 {worst:0.0} 米");
    }

    // 源码里不许出现的东西
    static void Src()
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(Paths.Data)), sea = Path.Combine(root, "sim", "Sea"); var eras = GameDb.Get.SeaEras.Select(e => "\"" + e.Key + "\"").ToArray(); int n = 0;
        foreach (var f in Directory.EnumerateFiles(sea, "*.cs", SearchOption.AllDirectories))
        {
            n++; string rel = Path.GetRelativePath(sea, f).Replace('\\', '/'), s = Regex.Replace(File.ReadAllText(f), @"//.*", ""); void No(string pat, string why) { var m = Regex.Match(s, pat); Ok(!m.Success, $"{rel}：{why}（{m.Value.Trim()}）"); }
            No(@"1\.79e9|4\.4e7f|1\.15e7f|84\s*/\s*z|270\s*/\s*\(z", "穿甲、破片、冲击波的式子只许留在 Terminal"); No(@"System\.Random|new Random\(|DateTime|Environment\.TickCount|Guid\.", "随机只从 Rand 来，不许读时钟"); No(@"1\s*-\s*(side|fac|team|s\.Fac|s\.Own|f\.I)\b|\b(side|fac|team)\s*\^\s*1", "不许写死两方"); No(@"using Godot", "模拟不认识画面");
            if (!Regex.IsMatch(rel, @"^(Stub|Data)/|Setup|Scenario|/Kit")) foreach (var e in eras) Ok(!s.Contains(e), $"{rel}：规则里写了年代 {e}，应当看船自己的设备（ShipKit）"); No(@"System\.Linq.*\n(?s:.*)override void (Look|Arm|Move|After|Settle|Think)\([^)]*\)[^\n]*\.(Select|Where|OrderBy|ToArray|ToList|Any|Sum)\(", "每步都跑的地方不许用 LINQ");
        }
        Ok(n >= 12, "没找到海战源码 " + sea); Console.WriteLine($"    看了 {n} 个文件");
        foreach (var m in typeof(SeaBattle).Assembly.GetTypes().Where(t => t.Namespace == "Era.Sim.Sea").SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))) if (!m.IsLiteral && !m.IsInitOnly && !m.Name.Contains('<') && m.DeclaringType.Name is not ("SeaDb" or "SeaParts") && !m.DeclaringType.Name.Contains('<')) Ok(false, $"{m.DeclaringType.Name}.{m.Name} 是会变的静态变量：两场仗会互相影响");
    }

    // 国家从资料里现取：真数据里不是每一国每个年代都有海军
    static string Three => $"{SeaField.Nat("in", 0)}:in/1,{SeaField.Nat("in", 1)}:in/2,{SeaField.Nat("in", 2)}:in/1";
    static IEnumerable<string> Set() { yield return "fr:nap,gb:nap"; yield return Three; if (SeaDb.Get.Ship.ContainsKey("s_bb")) yield return $"{SeaField.Nat("w2", 0)}:w2=s_bb*2+s_dd*4,{SeaField.Nat("w2", 1)}:w2=s_bb*2+s_dd*4"; yield return SeaField.Big(2, 16, "w2"); yield return SeaField.Big(3, 18, "gp", "nap", "ww"); yield return SeaField.Big(8, 48, "bz", "rr", "dis", "syw", "nap", "bx", "ww", "c8"); }
    // 单线程一次、多线程两次，每 100 步的哈希全部相同
    static void Same()
    {
        foreach (var c in Set()) { float sec = 240; var a = SeaField.Hashes(SeaField.Make(c, serial: true), sec); var bb = SeaField.Make(c); var b = SeaField.Hashes(bb, sec); var e = SeaField.Hashes(SeaField.Make(c), sec); Ok(a == b && b == e, $"{Short(c)}：单线程 {a:x} 多线程 {b:x} {e:x}"); var o = SeaField.Hashes(SeaField.Make(c, seed: 2), sec); Ok(o != a, Short(c) + " 换了种子结果没变"); Console.WriteLine($"    {Short(c)}：{a:x16}  {SeaField.Line(bb)}"); Sane(bb, c); }
    }
    static string Short(string c) => c.Length > 60 ? c[..57] + "…" : c;
    static void Sane(SeaBattle b, string c) { foreach (var s in b.Ships) { Ok(!float.IsNaN(s.P.X + s.P.Y + s.P.Z + s.P.Dir + s.P.Roll + s.P.Pitch + s.Way.V + s.F.Flood + s.Men.Heart), $"{c} 第 {s.Id} 条船出了 NaN"); Ok(MathF.Abs(s.P.X) < b.R * 3 && MathF.Abs(s.P.Z) < b.R * 3, $"{c} 第 {s.Id} 条船跑飞了"); } for (int t = 0; t < b.Teams; t++) foreach (var s in b.Ships) if (b.TeamOf(s) == t) Ok(b.Of(t, s.Id).At < 0 || s.Own != s.Fac, "接触表里不该有自己人"); }

    // 命令记下步号，照着重放要得到同一场仗；暂停时下的命令也一样
    static void Order()
    {
        SeaBattle M(List<SeaOrder> rep) { var s = SeaSkirmish.Build(SeaField.Opt("fr:nap,gb:nap")); s.Replay = rep; return new SeaBattle(s); }
        var b = M(null); for (int i = 0; i < 1500; i++) { if (i == 100) foreach (int k in b.Fac[0].Ships.Take(3)) b.Order(new SeaOrder { C = SeaCmd.Go, Fac = 0, Ship = k, Tgt = -1, X = 300 + k * 90, Z = -200 }); if (i == 400) { b.Order(new SeaOrder { C = SeaCmd.Attack, Fac = 0, Ship = b.Fac[0].Ships[0], Tgt = b.Fac[1].Ships[0] }); b.Obey(); } b.Step(); b.Events.Clear(); }
        var c = M([.. b.Log]); for (int i = 0; i < 1500; i++) { c.Step(); c.Events.Clear(); } Ok(b.Log.Count == 4, $"记下 {b.Log.Count} 条命令"); Ok(b.Hash() == c.Hash(), "重放和原来不一样"); var e = M(null); for (int i = 0; i < 1500; i++) { e.Step(); e.Events.Clear(); } Ok(e.Hash() != b.Hash(), "命令没有起作用");
        // 执行命令的人抽随机数、查附近的船，停着下和重放也要一样：开场就是停着的
        SeaBattle D(List<SeaOrder> rep) { var x = M(rep); x.Sys.Mind = new Dice { B = x }; return x; } var p = D(null); for (int i = 0; i < 900; i++) { if (i % 200 == 0) { p.Order(new SeaOrder { C = SeaCmd.Go, Fac = 0, Ship = p.Fac[0].Ships[i / 200], Tgt = -1, X = 400, Z = 300 }); p.Obey(); p.Obey(); } p.Step(); p.Events.Clear(); } var r = D([.. p.Log]); for (int i = 0; i < 900; i++) { r.Step(); r.Events.Clear(); } Ok(p.Log.Count == 5 && p.Hash() == r.Hash(), "执行命令时抽了随机数，重放就不一样了");
    }
    sealed class Dice : StubMind { public override void Command(in SeaOrder o) { base.Command(o); Span<int> ids = stackalloc int[64]; var s = B.Ships[o.Ship]; s.Plan.X += B.Rng(o.Ship, Use.SeaMind).F() * 500 + B.Near(s.P.X, s.P.Z, 600, ids) * 10 + (B.Due(o.Ship, 3) ? 100 : 0) + B.T; } }

    sealed class Probe : StubAir { public int N; public override void Wing(in SeaOrder o) => N++; }
    // 机群的命令走航空；选中几条船时拆得开、不撞在一点；战力折线按时记；船的包写得出读得回；快照里的数对得上；放出去的东西事件里有真编号
    static void Pack()
    {
        Snaps(); Weather();
        var b = SeaField.Make("fr:nap,gb:nap"); var pr = new Probe { B = b }; b.Sys.Air = pr; b.Order(new SeaOrder { C = SeaCmd.WingHome, Fac = 0, Ship = 0, Tgt = -1, Wing = 1 }); SeaField.Run(b, 60); Ok(pr.N == 1, "机群的命令没有交给航空"); Ok(b.Fac.All(f => f.Curve.Count == 12), $"一分钟该记 12 个战力点，记了 {b.Fac[0].Curve.Count}");
        var s = new SeaSnap(); s.Take(b); var sel = b.Fac[0].Ships.Take(3).ToArray(); var to = new List<SeaOrder>(); SeaOrders.Split(s, b.Ships, b.Map, 0, sel, new SeaOrder { C = SeaCmd.Go, Tgt = -1, X = 1000, Z = 1000 }, to); Ok(to.Count == 3 && to.Select(o => o.Ship).Distinct().Count() == 3 && to.All(o => o.Fac == 0), "三条船该各领一条命令"); Ok(to.Select(o => (o.X, o.Z)).Distinct().Count() == 3, "几条船不该挤到同一个点");
        var m = new Era.Io.RMesh { NX = ShipPack.NX, NB = ShipPack.NB, N = [0, 0, 0, 0, 0, 0], X = [0, 0, 65535, 0, 0, 65535], B = new byte[3 * ShipPack.NB], I = [0, 1, 2] }; m.SetPos([0, 0, 0, 160, 0, 0, 0, 20, 5]); m.B[ShipPack.NB + ShipPack.Kind] = ShipPack.Gun; m.B[ShipPack.NB + ShipPack.Which] = 44; m.B[ShipPack.NB + ShipPack.Which + 1] = 1; string tmp = Path.GetTempFileName(); try { Era.Io.Pak.Write(tmp, "{\"v\":1,\"uv\":[0,1,0,1]}"u8.ToArray(), [new Era.Io.Pak.Seg("M", Era.Io.RMesh.Join([m, m]))], 1); var k = ShipPack.Open(tmp); var q = k.Mesh("M"); q[1].Pos(1, out float x, out _, out _); Ok(q.Length == 2 && k.Mesh("S").Length == 0 && MathF.Abs(x - 160) < .01f && ShipPack.Num(q[0], 1, ShipPack.Which) == 300 && q[0].B[ShipPack.NB + ShipPack.Kind] == ShipPack.Gun, "船的包写出去读回来不一样"); } finally { File.Delete(tmp); } Ok(ShipPack.Open("没有这个文件") == null, "没有包时该给空");
    }

    static void Snaps()
    {
        var db = SeaDb.Get; var b = SeaField.Make(SeaField.Big(3, 24, "nap", "w2", "c8")); var s = new SeaSnap(); s.Take(b); foreach (var q in b.Ships) { ref var n = ref s.S[q.Id]; bool tube = q.H.Mounts.Any(m => m.K == MountK.Tube); Ok(tube ? n.Torps == q.T.Torps : n.Torps == 0, $"{q.T.Key} 有 {q.T.Torps} 条鱼雷，快照里写 {n.Torps}"); Ok(n.Sam == q.T.Sam.Where(_ => q.H.Mounts.Any(m => m.K is MountK.Sam or MountK.Vls)).Sum(k => k.Rounds), $"{q.T.Key} 防空导弹写成 {n.Sam}"); Ok(n.Men == q.Men.Fit && n.Grp == q.Grp, "人数、分队"); }
        // 上层零件塌了、听声呐听到的，画面都要知道该怎么画
        var a = b.Ships.FirstOrDefault(q => q.Parts.Length > 0); Ok(a == null || a.Parts.All(p => p.K == 1 && p.Down == 0), "上层零件开局应当是好的"); if (a != null) { a.Parts[0] = new PartS { K = 0, Down = 2, At = 5 }; s.Take(b); Ok(s.Parts[s.PartAt[a.Id]].Down == 2, "塌掉的零件没有进快照"); }
        var foe = b.Ships.First(q => b.TeamOf(q) != 0); ref var k0 = ref b.Of(0, foe.Id); k0 = new Era.Sim.Sea.Contact { At = b.Tick, First = b.Tick, EyeAt = -99999, By = By.Sonar, Known = 1, Err = 500, Sub = true, Depth = 60 }; s.Take(b); Ok((s.S[foe.Id].SeenBy & 1) == 0 && b.Fresh(0, foe.Id) && s.Know[foe.Id].Sub, "只有声呐听到的，不该当成亲眼看见"); k0.EyeAt = b.Tick; s.Take(b); Ok((s.S[foe.Id].SeenBy & 1) != 0, "亲眼看见的应当画出来");
        // 三方同时跳上一条船
        var y = b.Ships[0]; y.Deck.Men[1] = 80; y.Deck.Men[2] = 30; s.Take(b); Ok(s.S[0].FoeDeck == 110 && s.S[0].Deck.Men[1] == 80 && y.Deck.Sum() == 110, "甲板上几方的人要分开记"); y.Deck.Men[1] = y.Deck.Men[2] = 0;
        // 并行段里放出去的东西，事件里的编号要对得上池子里那一件
        var ev = new List<Ev>(); b = SeaField.Make("fr:nap,gb:nap"); var go = new Launcher { B = b }; typeof(SeaBattle).GetField("_sys", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(b, new SeaSys[] { go }); for (int i = 0; i < 5; i++) { b.Step(); ev.AddRange(b.Events); b.Events.Clear(); } int n0 = 0; foreach (var e in ev) { if (e.T == EvT.TorpGo) { n0++; int j = b.Torps.Find(e.B); Ok(j >= 0 && b.Torps[j].Ship == e.A && b.Torps[j].Def == e.C, $"TorpGo 的编号 {e.B} 对不上"); } if (e.T == EvT.MslGo) { n0++; int j = b.Msls.Find(e.B); Ok(j >= 0 && b.Msls[j].Ship == e.A && b.Msls[j].Def == e.C, $"MslGo 的编号 {e.B} 对不上"); } } Ok(n0 == b.Ships.Length * 5 * 3, $"放了 {b.Ships.Length * 15} 件，事件 {n0} 条");
        // 只有敌人打的才算“有人伤到人”
        b = SeaField.Make("fr:nap,gb:nap"); b.Step(); int l0 = b.LastHarm; byte ef = b.Ships[^1].Fac; b.Main.Hurt(0, HarmK.Heat, Weap.Fire, -1, 0, 100); b.Main.Hurt(0, HarmK.Blast, Weap.Fire, b.Ships[^1].Id, ef, 0); b.Main.Hurt(0, HarmK.Hole, Weap.Sea, -1, 255, .01f); b.Step(); Ok(b.LastHarm == l0, "自己着火、触礁不该算有人伤到人"); b.Main.Hurt(0, HarmK.Sail, Weap.Gun, b.Ships[^1].Id, ef, 0); b.Step(); Ok(b.LastHarm == b.Tick, "敌人打中了应当记下来");
        // 高度场只算一遍；单点的深度和整张图一致
        var d = db.Maps[0]; Ok(ReferenceEquals(SeaMap.Get(d, 5000), SeaMap.Get(d, 5000)) && ReferenceEquals(b.Map, SeaMap.Get(b.Map.Def, b.R)), "同一张海图建了两遍"); Ok(MathF.Abs(SeaMap.DepthAt(d, 5000, 300, -700) - SeaMap.Get(d, 5000).Depth(300, -700)) < 2, "单点深度和整张图差得多");
    }
    sealed class Launcher : StubAir { public override void Arm(SeaShip s, SeaOut o) { for (int i = 0; i < 2; i++) { short d = (short)(s.Id * 2 + i); o.Msl.Add(new Msl { Ship = s.Id, Def = d, Tgt = -1, Mount = -1 }); o.Go(EvT.MslGo, PoolK.Msl, s.A.O, s.Id, d); } o.Torp.Add(new Torp { Ship = s.Id, Def = (short)s.Id }); o.Go(EvT.TorpGo, PoolK.Torp, s.A.O, s.Id, s.Id); } }
    // 风、天气、队形从设置一路带进战场
    static void Weather()
    {
        var m = new SeaMapDef { Key = "x", Name = "x", WindFrom = 0, WindKt = 10, Vis = 11000, Sky = Sky.Clear }; SeaSetup S(Action<SeaSkirmish.Options> f) { var o = SeaField.Opt("fr:nap,gb:nap"); o.Map = m; f(o); return SeaSkirmish.Build(o); } float V(SeaSetup s) => new SeaEnv(s).Vis;
        Near(V(S(_ => { })), 11000, 1, "海图写的能见度"); Near(V(S(o => o.Sky = Sky.Clear)), 11000, 1, "天气没改"); Near(V(S(o => o.Sky = Sky.Mist)), 2600, 1, "改成雾天的能见度"); Near(S(_ => { }).Wind.Length(), 10 * SeaC.Knot, .01f, "海图的风"); Near(S(o => o.WindKt = 28).Wind.Length(), 28 * SeaC.Knot, .01f, "自己选的风"); Near(S(o => o.WindKt = 0).Wind.Length(), 0, 1e-4f, "选了无风");
        var u = SeaField.Opt("fr:nap,gb:nap"); u.Sides[0].Form = SeaForm.Wedge; var b = new SeaBattle(SeaSkirmish.Build(u)); Ok(b.Fac[0].Form == SeaForm.Wedge, "选的队形没有带进战场"); var n = new SeaSnap(); n.Take(b); Ok(n.Form[0] == SeaForm.Wedge, "快照里没有队形");
    }

    // 人账：开局 = 能干活 + 伤 + 死 + 落水 + 被俘 + 离船 + 在别人船上；在外面的人加起来 = 各条船甲板上的外人
    static void Book()
    {
        foreach (var c in Set().Take(4)) { var b = SeaField.Make(c); int bad = 0; SeaField.Run(b, 900, q => { int away = 0, on = 0; foreach (var s in q.Ships) { ref var m = ref s.Men; if (m.Fit + m.Hurt + m.Dead + m.Sea + m.Taken + m.Left + m.Away != m.All || m.Fit < 0 || m.Away < 0) bad++; away += m.Away; on += s.Deck.Sum(); foreach (int k in s.Deck.Lost) on += k; } if (away != on) bad++; }); Ok(bad == 0, Short(c) + " 人数对不上"); foreach (var s in b.Ships) if (s.S == SState.Sunk) Ok(s.OutAt >= 0 && s.F.Why != Fate.None, $"第 {s.Id} 条沉了没写时刻或原因"); }
    }

    // 热身以后每步、每份快照不许分配内存。单线程看本线程，多线程看全进程
    static void Alloc()
    {
        foreach (bool serial in new[] { true, false })
        {
            var b = SeaField.Make(SeaField.Big(4, 60, "nap", "ww", "w2", "in"), serial: serial); var s = new SeaSnap(); SeaField.Run(b, 420); for (int i = 0; i < 5; i++) { b.Step(); s.Events.Clear(); s.Take(b); } GC.Collect(); long Now() => serial ? GC.GetAllocatedBytesForCurrentThread() : GC.GetTotalAllocatedBytes(true); long a0 = Now(), most = 0, grew = 0; int n = 600;
            for (int i = 0; i < n; i++) { long t = Now(); b.Step(); s.Events.Clear(); s.Take(b); long d = Now() - t; if (d > 0) grew++; most = Math.Max(most, d); } long sum = Now() - a0; Console.WriteLine($"    {(serial ? "单线程" : "多线程")}：{n} 步共 {sum} 字节，{grew} 步有分配，最多一步 {most}"); Ok(grew <= 6, $"{(serial ? "单线程" : "多线程")} {grew}/{n} 步在分配内存，共 {sum} 字节"); // 数组偶尔长大不算
        }
    }

    // 八方二百条船：每步平均不过 3 毫秒
    static void Speed()
    {
        foreach (var (c, name) in new[] { (SeaField.Big(8, 200, "bz", "rr", "dis", "syw", "nap", "bx", "ww", "c8"), "八方八个年代 200 条"), (SeaField.Big(2, 112, "nap"), "两方风帆 112 条"), (SeaField.Big(8, 200, "w2"), "八方二战 200 条") })
        {
            var b = SeaField.Make(c); SeaField.Run(b, 60); var L = new List<double>(); int sh = 0; for (int i = 0; i < 3000 && !b.Over; i++) { long t = Stopwatch.GetTimestamp(); b.Step(); L.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); b.Events.Clear(); sh = Math.Max(sh, b.Shots.N); } L.Sort(); double av = L.Average(); Console.WriteLine($"    {name}：{b.Ships.Length} 条 {b.Mounts.Length} 座炮，每步平均 {av:0.000} 毫秒，百分之九十九 {L[L.Count * 99 / 100]:0.00}，最慢 {L[^1]:0.00}，同时在飞的弹最多 {sh}"); Ok(av < 3, $"{name} 每步 {av:0.00} 毫秒，超过 3");
        }
    }

    // 后台宿主：倍速、暂停、命令、降速
    static void Host()
    {
        var b = SeaField.Make("fr:nap,gb:nap"); var h = new SeaHost(b) { Paused = true }; h.Order(new SeaOrder { C = SeaCmd.Stop, Fac = 0, Ship = 0, Tgt = -1 }); for (int i = 0; i < 30; i++) { h.Frame(.016f); System.Threading.Thread.Sleep(2); } Ok(b.Tick == 0 && b.Log.Count == 1 && b.Ships[0].Plan.Act == Act.Hold, "暂停时命令没有马上生效"); Ok(h.B.S[0].ByPlayer && h.B.S[0].Act == Act.Hold && h.B.T == 0 && h.A.T == 0, "暂停时下的命令没有到画面，或者画面时间动了");
        h.Order(new SeaOrder { C = SeaCmd.Auto, Fac = 0, Ship = 0, Arg = 1 }); h.Order(new SeaOrder { C = SeaCmd.Fire, Fac = 0, Ship = 1, Arg = (byte)FireP.Hold }); for (int i = 0; i < 30; i++) { h.Frame(.016f); System.Threading.Thread.Sleep(2); } Ok(h.B.Auto[0] && h.B.S[1].Plan.Fire == FireP.Hold, "交给副官、开火档位没有到画面"); h.Paused = false; h.Speed = 20; float last = -1; bool back = false; for (int i = 0; i < 120; i++) { h.Frame(.016f); float t = h.A.T + (h.B.T - h.A.T) * h.Alpha; if (t < last - 1e-3f) back = true; last = t; System.Threading.Thread.Sleep(4); }
        h.Stop(); Ok(!back, "画面时间倒退了"); Ok(last > 20, $"20 倍速跑 1.9 秒只走了 {last:0.0} 秒"); Ok(h.Actual > 14 && h.Actual < 21, $"实际倍速 {h.Actual:0.0}"); Console.WriteLine($"    20 倍速：走了 {last:0.0} 秒，实际 {h.Actual:0.0} 倍，每步 {h.StepMs:0.00} 毫秒");
    }
}
