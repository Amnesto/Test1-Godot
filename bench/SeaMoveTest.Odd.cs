using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 古怪的开场和古怪的船：没风、飓风、战场极小极大、全摞在一处、没有人、没有桅、翻了的、沉着的、灌满水的、稳心高是负的。不许出非数、飞出天外、一头钻进海底
public static partial class SeaMoveTest
{
    static string Sane(SeaShip s)
    {
        ref readonly var w = ref s.Way; ref readonly var p = ref s.P; float top = MathF.Max(2, MathF.Max(MathF.Max(s.Keel.Vm, s.Keel.VSail), s.Keel.VSub)); if (!float.IsFinite(p.X + p.Y + p.Z + p.Dir + p.Pitch + p.Roll + w.V + w.Side + w.Turn + w.Sail + w.Fill + w.Brace + w.Rudder + w.Power + w.OarL + w.OarR + w.RollV + w.PitchV + w.HeaveV + w.Puff + s.Support + s.Grind + s.Helm.Dir + s.Helm.Speed + s.Vel.X + s.Vel.Z + s.A.O.X + s.Wish)) return "出了非数";
        if (MathF.Abs(w.V) > top * 2 + 12) return $"跑到 {w.V:0.0} 米每秒，最高才 {top:0.0}"; if (MathF.Abs(w.Side) > 14) return $"横着漂 {w.Side:0.0} 米每秒"; if (MathF.Abs(w.Turn) > (s.B.Tick - s.HitAt < 150 ? 3 : .8f)) return $"每秒转 {w.Turn * 57.3f:0} 度"; if (MathF.Abs(p.Roll - s.ListWas) > 1.6f || MathF.Abs(p.Pitch - s.TrimWas) > 1.2f) return $"摇到 {p.Roll * 57.3f:0} 度、纵摇 {p.Pitch * 57.3f:0} 度（进水歪 {s.ListWas * 57.3f:0} 度）"; if (MathF.Abs(p.Y) > 60 + s.Sub.Depth + s.F.Draft + s.H.L * .2f + s.H.Dep) return $"高 {p.Y:0} 米"; return null;
    }
    static void Odd()
    {
        Setup(); var bad = new Dictionary<string, int>(); void Look(string what, SeaBattle b) { foreach (var s in b.Ships) if (Sane(s) is string e) { string k = what + "：" + s.T.Key + " #" + s.Id + " " + s.T.Name; if (!bad.ContainsKey(k)) { bad[k] = b.Tick; Console.WriteLine("    " + k + "（" + s.S + "）" + e + $"，GM {s.F.Gm:0.00} 上次撞 {(b.Tick - s.HitAt) * .1f:0} 秒前"); } } }
        // 八方八个年代，每种天气、每种大小的战场，外加把船弄坏
        string[] eras = [.. GameDb.Get.SeaEras.Select(e => e.Key).Where(e => SeaDb.Get.Navies.Any(n => n.Era == e))]; int n = 0; foreach (var (wind, r, swell) in new[] { (0f, 3000f, 0f), (70f, 3000f, 8f), (8f, 300f, 1f), (20f, 90000f, 3f), (14f, 12000f, 1f), (3f, 5000f, 0f) })
        {
            var o = SeaField.Opt(SeaField.Big(8, 120, [.. eras.Skip(n * 3 % eras.Length).Concat(eras).Take(8)]), null, (uint)n + 1); o.WindKt = wind; var set = SeaSkirmish.Build(o); set.R = r; set.SwellH = swell; set.SwellL = 40 + 20 * swell; if (n == 2) foreach (var f in set.Fleets) foreach (var u in f.Ships) { u.X *= .1f; u.Z *= .1f; } string name = $"风 {wind} 节、半径 {r:0}、涌 {swell} 米"; var b = new SeaBattle(set, true); Look(name + " 开场", b); var rnd = new Rand(9, 0, n++, Use.SeaMove, 93);
            for (int i = 0; i < 1200; i++)
            {
                if (i % 10 == 5) { var s = b.Ships[rnd.I(b.Ships.Length)]; switch (rnd.I(16)) { case 0: s.Men.Fit = 0; break; case 1: s.F.List = rnd.R(-3, 3); break; case 2: s.F.Trim = rnd.R(-.5f, .5f); break; case 3: s.F.Gm = rnd.R(-2, .1f); break; case 4: s.F.Flood = s.Mass0 * rnd.R(0, 1.5f); s.F.Mass = s.Mass0 + s.F.Flood; s.F.Draft = s.H.DraftOf(s.F.Mass); break; case 5: s.S = SState.Sinking; s.F.Sink = rnd.F(); break; case 6: s.S = SState.Struck; break; case 7: s.W.Engine = 0; s.W.OarL = 0; break; case 8: s.W.RudderJam = true; s.W.RudderAt = rnd.R(-.6f, .6f); break; case 9: for (int m = 0; m < s.Masts.Length; m++) s.Masts[m].Down = 2; break; case 10: s.S = SState.Sunk; break; case 11: s.F.Broken = true; break; case 12: s.Sub.Depth = s.T.Sub ? rnd.R(0, 80) : 0; break; case 13: s.W.Rudder = 0; s.W.SailK = 0; break; case 14: s.Plan.Speed = -5; s.Plan.Dir = 1e4f; break; case 15: s.Plan.Act = (Act)rnd.I(13); s.Plan.Mate = rnd.I(b.Ships.Length); s.Plan.Range = rnd.R(0, 500); s.Plan.Pace = (SpeedP)rnd.I(4); break; } }
                b.Step(); b.Events.Clear(); Look(name, b);
            }
        }
        // 单线程和多线程跑出来一模一样：八方八个年代，大风大涌
        { var o = SeaField.Opt(SeaField.Big(8, 160, [.. eras.Take(8)]), null, 77); o.WindKt = 35; SeaBattle Make(bool one) { var set = SeaSkirmish.Build(o); set.SwellH = 5; set.SwellL = 140; return new SeaBattle(set, one); } var a = Make(true); var b = Make(false); int differ = -1; for (int i = 0; i < 1500 && differ < 0; i++) { a.Step(); b.Step(); a.Events.Clear(); b.Events.Clear(); if (i % 50 == 49 && a.Hash() != b.Hash()) differ = i; } Ok(differ < 0, $"单线程和多线程第 {differ} 步起不一样"); }
        // 翻船：歪到底朝天、慢慢沉下去。跟着歪过去，不来回甩，不再往前开，沉到看不见
        foreach (var k in Real.Select(q => q.Key)) { var t = new Tank("t_storm", 0, k); var s = t.S; t.Run(s.T.Kt * .7f); t.Go(20); s.S = SState.Sinking; float most = 0; t.Go(240, q => { q.F.List = MathF.Min(C.PI, q.F.List + .004f); q.F.Gm = -.3f; q.F.Sink = MathF.Min(1, q.F.Sink + SeaC.DT / 180); most = MathF.Max(most, MathF.Abs(q.P.Roll - q.ListWas)); if (Sane(q) is string e) bad.TryAdd($"{k} 翻船：{e}", t.B.Tick); }); Ok(MathF.Abs(s.P.Roll - C.PI) < .6f, $"{k} 该底朝天了，横倾才 {s.P.Roll * 57.3f:0} 度"); Ok(MathF.Abs(s.Way.V) < .15f * s.T.Kt * SeaC.Knot + .5f, $"{k} 翻了四分钟还在走 {s.Way.V:0.0} 米每秒"); Ok(s.P.Y < -s.H.Dep, $"{k} 沉完了还露着（{s.P.Y:0.0} 米）"); }
        // 十二条船摞在同一点上：推得开，不炸飞
        foreach (var k in new[] { "t_olym", "t_74", "t_iowa", "t_pt" }) { var t = new Tank("t_open", 0, [.. Enumerable.Repeat(k, 12)]); float far = 0; t.Go(120, s => { if (Sane(s) is string e) bad.TryAdd($"十二条 {k} 摞着：{e}", 1); far = MathF.Max(far, s.Way.V); }, touch: true); int still = 0; for (int i = 0; i < 12; i++) for (int j = i + 1; j < 12; j++) if (t.B.Ships[i].To(t.B.Ships[j]) < .5f * t.S.H.B) still++; Ok(still == 0, $"{k} 摞在一处两分钟还有 {still} 对没分开"); }
        foreach (var (k, at) in bad) Ok(false, k + $"（第 {at} 步）"); Ok(bad.Count == 0, "古怪的开场");
    }

    // 海况：引水员照舰长要的全速开，真走出来的和 Top 说的要一样（浪大了自己收油，说和做不能两样）；浪从哪来看浪自己，不看风
    static void Weather()
    {
        Setup(); int n = 0; float worst = 0; string who = ""; foreach (var map in new[] { "t_flat", "t_open", "t_storm" }) foreach (var k in Real.Select(q => q.Key)) foreach (var head in new[] { 0, 60, 90, 180 })
        {
            var t = new Tank(map, 0, k); var s = t.S; bool sail = s.T.Prop == Prop.Sail; if (sail && head < 80) continue; float eye = MathF.Atan2(-t.B.Wind.X, -t.B.Wind.Z), dir = M0.Wrap(eye + head * C.PI / 180); s.P.Dir = dir; s.Plan.Dir = dir; s.Plan.Pace = SpeedP.Full; s.Plan.Speed = 50; float top = t.M.Top(s, dir); if (top < 2) continue; s.Way.V = top * .5f; s.Way.Sail = s.SailTo = 1; s.Way.Brace = Math.Clamp(M0.Wrap(eye + C.PI - dir) * .5f, -.64f, .64f); t.Open(); float sum = 0; int m = 0; t.Go(900, q => { q.Way.Puff = MathF.Max(q.Way.Puff, .9f); if (t.B.T > 700) { sum += q.Way.V; m++; } }, think: true); if (sail) top = t.M.Top(s, s.P.Dir); float e = sum / m / top; n++; if (MathF.Abs(e - 1) > worst) { worst = MathF.Abs(e - 1); who = $"{map} {Ty(k).Name} 离风 {head}"; } In(e, .85, 1.12, $"{map} {Ty(k).Name} 离风 {head} 度，真走的是说的 {top / SeaC.Knot:0.0} 节的几成");
        }
        Console.WriteLine($"    {n} 种情形，真走的和说的最多差 {worst * 100:0} %（{who}）");
        // 风从北来、涌从东来：朝东顶浪最慢，朝西不慢
        { var d = Sea("t_cross", 4, 3, 120, 0); d.SwellFrom = 90; var s = new SeaSetup { Map = "t_cross", Seed = 1, R = 9000, Wind = new Vector3(0, 0, 2), SwellH = 3, SwellL = 120, SwellDir = SeaM.Compass(90) + C.PI }; string era = GameDb.Get.SeaEras[11].Key; s.Fleets.Add(new SeaFleet { Nation = SeaDb.Get.Navies.First(q => q.Era == era).Nat, Era = era }); s.Fleets[0].Ships.Add(new ShipSetup { Type = "t_tbd" }); var b = new SeaBattle(s, true); float east = b.Sys.Motion.Top(b.Ships[0], SeaM.Compass(90)), west = b.Sys.Motion.Top(b.Ships[0], SeaM.Compass(270)), north = b.Sys.Motion.Top(b.Ships[0], SeaM.Compass(0)); Ok(east < .93f * west && east < .95f * north, $"涌从东来，朝东 {east:0.0}、朝北 {north:0.0}、朝西 {west:0.0} 米每秒：顶着涌的应当最慢"); }
    }
    // 倒着搁上滩、船头朝着深水的：往前开出来就接着往前走，不许一浮起来又倒回滩上
    static void Refloat()
    {
        foreach (var k in new[] { "t_yash", "t_flet", "t_olym" }) { var t = new Tank(3000, "t_beach", 0, [k]); var s = t.S; s.P.Dir = -C.PI / 2; s.P.X = 600 - 60 * s.H.Dr - .9f * s.H.L; s.A = new Axes(s.P); s.Plan.Dir = -C.PI / 2; s.Plan.Pace = SpeedP.Full; s.Plan.Speed = 30; float off = 0, back = 0; t.Go(600, q => { bool on = t.Ev.Any(e => e.T == EvT.Aground); if (!on) q.Way.V = -1.5f; else if (t.B.Tick % 20 == 0) t.M.Think(q, new SeaOut()); if (off == 0 && on && !q.Way.Aground) off = t.B.T; if (off > 0) back = MathF.Min(back, q.Way.V); }); Ok(off > 0, $"{Ty(k).Name} 倒着搁上滩以后没出来"); Ok(back > -.3f && t.Ev.Count(e => e.T == EvT.Aground) == 1, $"{Ty(k).Name} 浮起来又倒回滩上（{back:0.0} 米每秒）"); }
    }
    // 下风岸：风往滩上吹，舰长一会儿要往滩上开、一会儿要顺着岸走，每分钟改一次主意，四十分钟。引水员得自己留余地，不许搁上去
    static void LeeShore()
    {
        foreach (var k in new[] { "en_cog", "t_74", "t_yash", "t_flet", "t_iowa" }) foreach (float off in new[] { 1f, 2f })
        {
            if (!SeaDb.Get.Ship.ContainsKey(k)) continue; var t = new Tank(20000, "t_beach", 0, [k]); t.Wind = new Vector3(5, 0, 1.5f); t.B.Wind = t.Wind; var s = t.S; float room = off * (3 * t.M.TurnR(s, 3) + 6 * s.H.L); s.P.Dir = 0; s.P.X = 600 - 60 * (1.45f * s.H.Dr + .8f) - room; s.A = new Axes(s.P); s.Way.V = 2; s.Way.Sail = s.SailTo = 1; s.Plan.Pace = SpeedP.Full; s.Plan.Speed = 30; float shallow = 1e9f; var rnd = new Rand(5, 0, (int)off, Use.SeaMove, 94);
            t.Go(2400, q => { if (t.B.Tick % 600 == 1) q.Plan.Dir = rnd.R(-.2f, C.PI + .2f); shallow = MathF.Min(shallow, t.B.Map.Depth(q.P.X, q.P.Z) / q.F.Draft); }, think: true); Ok(!t.Ev.Any(e => e.T == EvT.Aground), $"{Ty(k).Name} 离下风岸 {room:0} 米，自己开上了滩"); if (off > 1) Ok(shallow > 1.05f, $"{Ty(k).Name} 离下风岸 {room:0} 米，最浅开到吃水的 {shallow:0.00} 倍"); else if (shallow < 1.1f) Console.WriteLine($"    下风岸：{Ty(k).Name} 一开始只有 {room:0} 米余地，最浅开到吃水的 {shallow:0.00} 倍，没有搁住");
        }
    }
}
