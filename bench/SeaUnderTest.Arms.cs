using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;
using Contact = Era.Sim.Sea.Contact;

namespace Era.Bench;

// 水下兵器那一半：鱼雷跑得准不准、从不从船底过、一组怎么放；潜艇的深度和电池；深弹、刺猬弹、反潜导弹；水雷；烟幕
public static partial class SeaUnderTest
{
    static int Count(List<Ev> ev, EvT t, int a = -9) => ev.Count(e => e.T == t && (a == -9 || e.A == a));
    static Torp Fish(SeaBattle b, int ship, int tgt, float x, float z, float dir, float depth = 3, int def = 0) { var d = b.Db.Torps[def]; return new Torp { Made = true, Wet = true, P = new Vector3(x, -depth, z), V = new Vector3(MathF.Sin(dir) * d.V, 0, MathF.Cos(dir) * d.V), Def = (short)def, Fac = (byte)(ship >= 0 ? b.Ships[ship].Own : 0), Ship = ship, Tgt = tgt, Dir = dir, Want = dir, Speed = d.V, Top = d.V, Max = d.Run, Depth = depth, N = 1, Wake = d.Wake, Far = 5000 }; }
    static TorpDef Tf(string k, Action<TorpDef> f) { var d = new TorpDef { Key = k, Name = k, W = 300, Dia = .533f, V = 23.7f, Run = 5500, Depth = 3, Wake = true, Fuze = 1, Reli = 1 }; f(d); return d; }

    // ---- 鱼雷怎么跑 ----
    static void RunT()
    {
        SeaDb.Fake(d => { d.Torps = [.. d.Torps, Tf("t_home", q => { q.V = 20; q.Run = 9000; q.Homing = true; q.Seek = 900; q.Turn = .3f; q.Fuze = 3; }), Tf("t_wire", q => { q.V = 25; q.Run = 14000; q.Homing = q.Wire = true; q.Seek = 1400; q.Turn = .25f; q.Fuze = 3; })]; T(d, "s_dd").Sensors = ["s_rf"]; });
        // 直着跑：每一步走的正好是 速度 × 时间；跑完航程沉底
        var b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_dd", 0, 30000))); b.Torps.Add(Fish(b, 0, -1, 40, 0, .7f)); float worst = 0, deep = 0; var p = b.Torps[0].P; var start = p; var ev = new List<Ev>(); int steps = 0; Vector3 last = p; Step(b, 2600, q => { if (q.Torps.N == 0) return; ref var t = ref q.Torps[0]; worst = MathF.Max(worst, MathF.Abs(SeaM.Dist(p.X, p.Z, t.P.X, t.P.Z) - 2.37f)); deep = MathF.Max(deep, MathF.Abs(t.P.Y + 3)); p = last = t.P; steps++; }, ev);
        Say($"直航雷每步位移最多差 {worst * 1000:0.00} 毫米，跑了 {SeaM.Dist(start.X, start.Z, last.X, last.Z):0} 米、{steps * .1f:0.0} 秒"); Ok(worst < .001f, $"每步位移差 {worst * 1000:0.00} 毫米，该小于 1"); Near(SeaM.Dist(start.X, start.Z, last.X, last.Z), 5500, 4, "跑满航程"); Ok(deep < .05f, "定深没保持住"); Ok(ev.Count(e => e.T == EvT.TorpDud && e.A == -1) == 1, "跑完要有一条“沉底”的事件");
        // 从甲板上放：先掉进水里，再下到定深，再加到全速
        b = Own(Lay(null, new At(0, "s_dd", 0, 0, 0, 10), new At(1, "s_bb", 3000, 0, 0, 0))); b.Ships[0].Plan.Speed = 10; b.Ships[0].Plan.Torp = TorpP.Order; b.Ships[0].Plan.TorpTgt = 1; b.Ships[0].Plan.TorpAt = 1; float wet = -1, dip = 0; ev.Clear(); int n0 = b.Ships[0].Mounts.ToArray().Where((m, i) => b.Ships[0].H.Mounts[i].K == MountK.Tube).Sum(m => m.Left);
        Step(b, 1900, q => { if (q.Torps.N == 0) return; ref var t = ref q.Torps[0]; if (t.Wet && wet < 0) wet = t.T; dip = MathF.Min(dip, t.P.Y); }, ev); int go = Count(ev, EvT.TorpGo), hit = Count(ev, EvT.TorpHit, 1), dud = Count(ev, EvT.TorpDud); Say($"驱逐舰下令放雷：{go} 条，{hit} 条中，{dud} 条不响或跑完；{wet:0.0} 秒入水，最深扎到 {-dip:0.0} 米"); Ok(go >= 4 && go <= 5, $"一次放了 {go} 条，该是管数的一半上下"); Ok(hit >= 1, "三公里外停着的战列舰，一组雷该有打中的"); Ok(wet is > .3f and < 1.5f && dip is < -3 and > -12, "入水的时间、扎多深不对"); Ok(go == hit + dud + b.Torps.N, "鱼雷数对不上"); Near(b.Ships[0].Mounts.ToArray().Where((m, i) => b.Ships[0].H.Mounts[i].K == MountK.Tube).Sum(m => m.Left), n0 - go, 0, "余雷 = 开局 − 放出");
        // 高速快艇横穿雷的航线：两边都快，一步里也不许穿过去
        int pass = 0, tries = 300; b = Own(Lay(null, new At(0, "s_dd", -9000, 0), new At(1, "s_dd", 0, 0, 0, 30))); for (int i = 0; i < tries; i++) { var t = b.Ships[1]; Move(b, 1, 0, 0); t.Plan.Speed = t.Way.V = 30; t.Plan.Dir = t.P.Dir = 0; float q = 1 + i * .02f; b.Torps.N = 0; b.Torps.Add(Fish(b, 0, 1, -23.7f * q, 30 * q, C.PI / 2)); b.Torps[0].Run = 900; ev.Clear(); Step(b, 140, null, ev); if (Count(ev, EvT.TorpHit) + Count(ev, EvT.TorpDud, 1) == 1) pass++; } Ok(pass == tries, $"对着船身中间去的 {tries} 条雷，碰上 {pass} 条");
        // 自导：目标半路拐弯也跟得上；直航的就落空。线导：放雷的船一路修正
        foreach (var (def, name) in new[] { (0, "直航"), (1, "自导"), (2, "线导") }) { int h = 0, m = 40; for (int k = 0; k < m; k++) { b = Own(Lay(s => s.Seed = (uint)(k + 1), new At(0, "s_dd", 0, 0), new At(1, "s_bb", 5000, 0, 0, 12))); b.Ships[1].Plan.Speed = 12; b.Ships[1].Plan.Dir = 0; b.Fac[0].Navy.Homing = .9f; b.Fac[1].Navy.Ecm = 0; var d = b.Db.Torps[def]; var c = new Contact { X = 5000, Z = 0, Dir = 0, V = 12 }; float tt = 5000 / d.V, dir = MathF.Atan2(5000, 12 * tt); var f = Fish(b, 0, 1, 60, 0, dir, 3, def); f.Homing = d.Homing; f.Wired = d.Wire; f.SeekAt = 4000 - (def == 1 ? 900 : 0); b.Torps.Add(f); ev.Clear(); Step(b, (int)(d.Run / d.V * 10) + 20, q => { if (q.Tick == 600) q.Ships[1].Plan.Dir = def == 2 ? 1.9f : .32f; }, ev); if (Count(ev, EvT.TorpHit, 1) > 0) h++; } Say($"{name}雷打半路大拐弯的战列舰：{h}/{m}"); Ok(def == 0 ? h <= 2 : def == 1 ? h >= 8 : h >= 32, $"{name}雷 {h}/{m} 中，不合理"); }
    }

    // ---- 从船底下过，还是碰上 ----
    static void KeelT()
    {
        SeaDb.Fake(d => { d.Torps = [Tf("t_c", _ => { }), Tf("t_m", q => q.Fuze = 3)]; T(d, "s_dd").Torp = T(d, "s_ss").Torp = "t_c"; foreach (var p in d.Planes) p.Torp = null; }); var ev = new List<Ev>(); int Shoot(string type, float depth, int def, out float under, float speed = 0) { var b = Own(Lay(null, new At(0, "s_dd", -4000, 0), new At(1, type, 0, 0, 0, speed))); b.Ships[1].Plan.Speed = speed; var f = Fish(b, 0, 1, -600, speed * 600 / 23.7f, C.PI / 2, depth, def); f.Run = 400; b.Torps.Add(f); ev.Clear(); Step(b, 400, null, ev); under = ev.Where(e => e.T == EvT.TorpHit).Select(e => e.G).DefaultIfEmpty(-1).First(); return Count(ev, EvT.TorpHit); }
        Ok(Shoot("s_tri", 3, 0, out _) == 0, "定深三米的雷该从吃水 1.2 米的桨船底下过去"); Ok(Shoot("s_tri", 1, 0, out _) == 1, "定深一米就该碰上"); Ok(Shoot("s_dd", 5.5f, 0, out _) == 0, "定深五米半，驱逐舰吃水四米多，碰炸雷过去了"); Ok(Shoot("s_dd", 3, 0, out _) == 1, "定深三米打驱逐舰"); Ok(Shoot("s_74", 3, 0, out _) == 1, "风帆战列舰照样会中鱼雷"); Ok(Shoot("s_dd", 5.5f, 1, out float g) == 1 && g is > .3f and < 2.5f, $"磁性引信从龙骨下面过要响，离龙骨 {g:0.0} 米"); Ok(Shoot("s_74", 9, 1, out _) == 0, "木船没有磁场，磁性引信不响"); Ok(Shoot("s_bb", 3, 1, out g) == 1 && g == 0, "吃水深的船先碰上触发引信");
        // 水下的潜艇：反舰雷定深三米碰不到三十米深的艇
        var b2 = Own(Lay(null, new At(0, "s_dd", -4000, 0), new At(1, "s_ss", 0, 0))); b2.Ships[1].Sub.Depth = b2.Ships[1].Plan.Depth = 30; Step(b2, 3); var q = Fish(b2, 0, 1, -500, 0, C.PI / 2); q.Run = 400; b2.Torps.Add(q); ev.Clear(); Step(b2, 400, null, ev); Ok(Count(ev, EvT.TorpHit) == 0, "三十米深的潜艇碰不到定深三米的雷");
        // 没跑出安全距离就碰上的不响
        b2 = Own(Lay(null, new At(0, "s_dd", -4000, 0), new At(1, "s_bb", 0, 0))); b2.Torps.Add(Fish(b2, 0, 1, -100, 0, C.PI / 2)); ev.Clear(); Step(b2, 100, null, ev); Ok(Count(ev, EvT.TorpHit) == 0 && Count(ev, EvT.TorpDud, 1) == 1, "一百米就碰上：引信还没开，不该响");
    }

    // ---- 什么时候放、放几条、扇面 ----
    static void SalvoT()
    {
        SeaDb.Fake(_ => { }); var ev = new List<Ev>(); SeaBattle Two(Action<SeaBattle> f, uint seed = 7, float far = 3500, string me = "s_dd", float tv = 10, string foe = "s_bb") { var b = Own(Lay(s => s.Seed = seed, new At(0, me, 0, 0, 0, 5), new At(1, foe, far, -tv * far / 47, 0, tv))); b.Ships[1].Plan.Speed = tv; b.Ships[0].Plan.Speed = me == "s_ss" ? 0 : 5; b.Ships[0].Plan.Torp = TorpP.Hold; Step(b, 15); b.Ships[0].Plan.Torp = TorpP.Free; f?.Invoke(b); ev.Clear(); return b; }
        var a = Two(b => b.Ships[0].Plan.Torp = TorpP.Hold); Step(a, 600, null, ev); Ok(Count(ev, EvT.TorpGo) == 0, "“一条不放”的放了"); a = Two(b => b.Ships[0].Plan.Torp = TorpP.Order); Step(a, 600, null, ev); Ok(Count(ev, EvT.TorpGo) == 0, "“只听命令”的没有命令也放了"); a.Ships[0].Plan.TorpAt = a.Tick; a.Ships[0].Plan.TorpTgt = -1; Step(a, 100, null, ev); int n1 = Count(ev, EvT.TorpGo); Ok(n1 >= 4, $"下令以后放了 {n1} 条"); Step(a, 300, null, ev); Ok(Count(ev, EvT.TorpGo) == n1, "一道命令只放一次");
        a = Two(null); Step(a, 400, null, ev); Ok(Count(ev, EvT.TorpGo) >= 4, "“合适就放”的，三公里半的战列舰该放"); var dir = ev.Where(e => e.T == EvT.TorpGo).Select(e => e.Time).ToArray(); Ok(dir.Length > 1 && dir[1] - dir[0] is > .5f and < 1.2f, "两条之间该隔大半秒");
        // 二十秒放不出去作废：目标在够不着的地方，过后再靠近也不补放
        a = Two(b => { b.Ships[0].Plan.Torp = TorpP.Order; b.Ships[0].Plan.TorpAt = 15; b.Ships[0].Plan.TorpTgt = 1; }, far: 14000); Step(a, 260, null, ev); Move(a, 1, 3000, 0); Step(a, 100, null, ev); Ok(Count(ev, EvT.TorpGo) == 0, "过了二十秒的命令还在放");
        // 中间有自己人就不放
        var bl = Own(Lay(null, new At(0, "s_dd", 0, 0, 0, 0), new At(0, "s_bb", 900, 0, 0, 0), new At(1, "s_bb", 3500, 0, 0, 0))); ev.Clear(); Step(bl, 400, null, ev); Ok(Count(ev, EvT.TorpGo, 0) == 0, "友舰挡在前面还放雷");
        // 命中率：潜艇一公里半伏击、驱逐舰三公里半和六公里。目标直着走，不躲
        foreach (var (me, far, lo, hi, name) in new[] { ("s_ss", 1500f, .35f, .9f, "潜艇 1500 米"), ("s_dd", 3500f, .15f, .65f, "驱逐舰 3500 米"), ("s_dd", 5000f, .05f, .5f, "驱逐舰 5000 米") }) { int go = 0, hit = 0; for (uint k = 1; k <= 40; k++) { var b = Two(q => { q.Ships[0].Plan.Torp = TorpP.Order; q.Ships[0].Plan.TorpAt = 15; if (me == "s_ss") { Move(q, 0, 0, 0); q.Ships[0].P.Dir = C.PI / 2; q.Ships[0].Plan.Dir = C.PI / 2; q.Ships[0].Sub.Depth = q.Ships[0].Plan.Depth = 12; } }, k, far, me); Step(b, 4800, null, ev); go += Count(ev, EvT.TorpGo); hit += Count(ev, EvT.TorpHit, 1); } float p = hit / MathF.Max(1, go); Say($"{name} 打 20 节直走的战列舰：{go} 条中 {hit}，{p:0.00}"); Ok(go > 60 && p >= lo && p <= hi, $"{name}：每条 {p:0.00}，该在 {lo:0.00}–{hi:0.00}"); }
        // 重装：打空以后过了那么久又装满
        a = Two(b => { b.Ships[0].K.TorpReload = 60; b.Ships[0].T.Torps = 10; b.Ships[0].Plan.Torp = TorpP.Order; b.Ships[0].Plan.TorpAt = 15; for (int i = 0; i < b.Ships[0].MN; i++) if (b.Ships[0].H.Mounts[i].K == MountK.Tube) b.Mounts[b.Ships[0].MO + i].Left += 5; }); Step(a, 300, null, ev); int went = Count(ev, EvT.TorpGo); int In() { int s = 0; for (int i = 0; i < a.Ships[0].MN; i++) if (a.Ships[0].H.Mounts[i].K == MountK.Tube) s += a.Mounts[a.Ships[0].MO + i].In; return s; } int now = In(); Step(a, 700, null, ev); Ok(went > 0 && now == 10 - went && In() == 10, $"放了 {went} 条，管里剩 {now}，重装以后 {In()}");
    }

    // ---- 潜艇：下潜多快、电池和空气能撑多久 ----
    static void BoatT()
    {
        SeaDb.Fake(d => T(d, "s_ss").Snorkel = false); var b = Own(Lay(null, new At(0, "s_ss", 0, 0, 0, 8), new At(1, "s_bb", 60000, 0))); var s = b.Ships[0]; s.Plan.Speed = 8; s.Way.V = 8; Ok(s.Sub.Depth == 0, "开局在水面"); s.Plan.Depth = 12; int t12 = -1; var ev = new List<Ev>(); Step(b, 1500, q => { if (t12 < 0 && s.Sub.Depth >= 11.9f) t12 = q.Tick; }, ev); Say($"跑着八米每秒下潜到潜望镜深度：{t12 * .1f:0} 秒"); Ok(t12 is > 250 and < 700, $"紧急下潜 {t12 * .1f:0} 秒，真的是半分钟到一分钟"); Ok(Count(ev, EvT.Dive) == 1, "下潜事件"); s.Plan.Depth = 80; int t0 = b.Tick, t80 = -1; Step(b, 2000, q => { if (t80 < 0 && s.Sub.Depth >= 79.9f) t80 = q.Tick; }); Say($"再到八十米：{(t80 - t0) * .1f:0} 秒"); Ok((t80 - t0) * .1f is > 30 and < 180, "从潜望镜深度到八十米该是半分钟到三分钟"); Ok(MathF.Abs(s.P.Y + s.Sub.Depth) < 2.5f, $"船身高 {s.P.Y:0.0} 和深度 {s.Sub.Depth:0.0} 对不上");
        s.Plan.Depth = 500; Step(b, 1500); Ok(s.Sub.Depth <= s.T.Deep + .1f, "超过了能潜的最深处"); s.Plan.Depth = 0; ev.Clear(); Step(b, 3000, null, ev); Ok(s.Sub.Depth == 0 && Count(ev, EvT.Surface) == 1, "浮起来要有事件");
        // 电池：水下全速一小时上下，三节能走一天多；放空了只能浮起来
        float Hours(float v) { var q = Own(Lay(null, new At(0, "s_ss", 0, 0, 0, v), new At(1, "s_bb", 60000, 0))); var u = q.Ships[0]; u.Sub.Depth = u.Plan.Depth = 40; u.Plan.Speed = u.Way.V = v; Step(q, 600); float a = u.Sub.Battery; Step(q, 1200); return 120 / 3600f / MathF.Max(1e-9f, a - u.Sub.Battery); }
        float full = Hours(8.7f * SeaC.Knot), slow = Hours(3 * SeaC.Knot); Say($"电池：水下全速 {full:0.0} 小时，三节 {slow:0} 小时"); Ok(full is > .7f and < 1.6f, $"全速 {full:0.0} 小时，该是一小时上下"); Ok(slow is > 14 and < 45, $"三节 {slow:0} 小时，该是一天上下");
        s.Plan.Depth = 40; Step(b, 1200); s.Sub.Battery = .04f; s.Plan.Speed = 4.4f; Step(b, 3000); Ok(s.Sub.Depth < 1, $"没电了还在 {s.Sub.Depth:0} 米"); float bat = s.Sub.Battery; Step(b, 600); Ok(s.Sub.Battery > bat, "浮在水面开柴油机该充电"); s.Plan.Depth = 40; s.Sub.Battery = 1; s.Sub.Air = .0005f; Step(b, 1500); Ok(s.Sub.Depth < 40 || s.Sub.Air > 0, "没气了也得上来");
        // 有通气管的：没电了上到潜望镜深度就行；核潜艇不用换气
        SeaDb.Fake(d => { T(d, "s_ss").Snorkel = true; }); b = Own(Lay(null, new At(0, "s_ss", 0, 0, 0, 2), new At(1, "s_bb", 60000, 0))); s = b.Ships[0]; s.Sub.Depth = s.Plan.Depth = 60; s.Plan.Speed = 2; s.Sub.Battery = .031f; Step(b, 3000); Ok(s.Sub.Depth is > 5 and < 17 && s.Sub.Snort && s.Sub.Battery > .03f, $"通气管：深 {s.Sub.Depth:0}，开着 {s.Sub.Snort}，电 {s.Sub.Battery:0.00}"); SeaDb.Fake(d => { T(d, "s_ss").Nuke = true; T(d, "s_ss").Deep = 300; d.Maps[0].Base = 420; }); b = Own(Lay(null, new At(0, "s_ss", 0, 0, 0, 14), new At(1, "s_bb", 60000, 0))); s = b.Ships[0]; s.Sub.Depth = 100; s.Plan.Depth = 250; s.Plan.Speed = 4; Step(b, 3000); Ok(s.Sub.Battery == 1 && s.Sub.Air == 1 && s.Sub.Depth > 249, $"核潜艇：深 {s.Sub.Depth:0}（图深 {b.Map.Depth(s.X, s.Z):0} 米）");
        // 报信：深水里既收不到也发不出
        SeaDb.Fake(_ => { }); b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(0, "s_ss", 0, 4000), new At(1, "s_bb", 9000, 0))); b.Ships[1].Sub.Depth = b.Ships[1].Plan.Depth = 60; Step(b, 600); var w = W(b); w.Knows(b.Ships[1], 2, out var c0); b.Ships[2].Plan.Speed = 14; b.Ships[2].Plan.Dir = 1; int at0 = c0.At; Step(b, 900); w.Knows(b.Ships[1], 2, out c0); Ok(c0.At <= Math.Max(at0, 40), "六十米深的潜艇还收到了新电报"); b.Ships[1].Plan.Depth = 12; Step(b, 1500); w.Knows(b.Ships[1], 2, out c0); Ok(b.Tick - c0.At < 700, "上到潜望镜深度就该收得到电报");
    }
}
public static partial class SeaUnderTest
{
    // 猎潜的一次进攻：驱逐舰从一千五百米外开过去，照着自己知道的位置走，投完为止。潜艇照给定的航速走，听见头顶上的动静就拐弯。返回每一枚炸的地方离艇壳最近几米
    static string Log = ""; static float Off, OffN;                                              // 一组弹落到潜艇那么深的时候，正中离艇身中点几米：合计和次数
    static SState _end; static float _wet;                                                           // 真损伤跑完以后潜艇怎么样了；进了多少水（占船重）
    static List<float> Chase(string dd, string ss, string nat0, string era0, string nat1, string era1, float deep, uint seed, float vs, bool dodge, out int thrown, out int blew, float far = 1500, bool harm = false)
    {
        var s = new SeaSetup { Map = SeaDb.Get.Maps.First(q => q.Base >= 150 && q.Land.Length == 0).Key, Title = "猎潜", R = 20000, Wind = default, SwellH = 0, Sky = Sky.Sun, Seed = seed }; s.Fleets.Add(new SeaFleet { Nation = nat0, Era = era0, Name = "猎" }); s.Fleets.Add(new SeaFleet { Nation = nat1, Era = era1, Name = "潜" }); s.Fleets[0].Ships.Add(new ShipSetup { Type = dd, X = 0, Z = 0, Dir = 0, V = 9 }); s.Fleets[1].Ships.Add(new ShipSetup { Type = ss, X = ((int)(seed % 7) - 3) * 120, Z = far, Dir = seed * 1.7f, V = vs });
        SeaParts.Stubs = Others.Replace("motion", "none"); if (harm) SeaParts.Stubs = SeaParts.Stubs.Replace("harm", "none").Replace("hulls", "none"); var b = Own(new SeaBattle(s), harm); var d = b.Ships[0]; var u = b.Ships[1]; foreach (var q in b.Ships) { q.Plan.Act = Act.Hold; q.Way.V = q.Set.V; } u.Sub.Depth = u.Plan.Depth = deep; u.Plan.Speed = vs; u.Plan.Dir = u.P.Dir; u.Plan.Torp = TorpP.Hold; d.Plan.Torp = TorpP.Hold; d.Plan.Sonar = true; d.Plan.Dir = 0; d.Plan.Speed = 9; var L = new List<float>(); var ev = new List<Ev>(); int go = 0, bl = 0, quiet = 0, cn = 0; float cx = 0, cz = 0;
        for (int i = 0; i < 12000 && quiet < 400; i++)
        {
            if (b.Sys.Sense.Knows(d, 1, out var c) && i % 5 == 0) { float dist = SeaM.Dist(d.X, d.Z, c.X, c.Z), t = dist / MathF.Max(4, d.Way.V) + c.Depth / 4, x = c.X + MathF.Sin(c.Dir) * c.V * t, z = c.Z + MathF.Cos(c.Dir) * c.V * t; if (dist > 60) d.Plan.Dir = SeaM.Head(d.X, d.Z, x, z); }
            if (deep < 16 && SeaM.Dist(d.X, d.Z, u.X, u.Z) < 600) u.Plan.Depth = 45; if (dodge && i % 100 == 0 && SeaM.Dist(d.X, d.Z, u.X, u.Z) < 500) { u.Plan.Dir += (seed & 1) == 0 ? .6f : -.6f; if (harm) u.Plan.Speed = 3.6f; }
            b.Step(); foreach (ref var q in b.Charges.Span) { float y = -q.P.Y - u.Sub.Depth, st = -q.V.Y * .1f; if (q.Wet && q.Shot0(y, st)) { cx += q.P.X - u.X; cz += q.P.Z - u.Z; cn++; } } if (cn > 0 && b.Charges.N == 0) { Off += MathF.Sqrt(cx * cx + cz * cz) / cn; OffN++; cn = 0; cx = cz = 0; } foreach (var e in b.Events) { if (e.T == EvT.ChargeGo) go += (int)e.F; if (e.T == EvT.ChargeBlow) { bl++; L.Add(Gap(b, u, e.P)); } if (e.T == EvT.TorpHit) L.Add(e.A == 1 ? 0 : 99); } b.Events.Clear(); quiet = go > 0 && b.Charges.N == 0 && b.Torps.N == 0 ? quiet + 1 : 0;
        }
        if (harm) { d.Plan.Fire = FireP.Hold; for (int i = 0; i < 9000 && u.S == SState.Ok; i++) { b.Step(); b.Events.Clear(); } _end = u.S; _wet = u.F.Flood / u.Mass0; } thrown = go; blew = bl; b.Sys.Sense.Knows(d, 1, out var cc); ((SeaWatch)b.Sys.Sense).EarRange(d, u, out float pa, out float ac); Log = $"步 {b.Tick} 猎 {d.X:0},{d.Z:0} v{d.Way.V:0.0} 潜 {u.X:0},{u.Z:0} 深 {u.Sub.Depth:0} 知 {cc.At} {cc.By} 误 {cc.Err:0} 听 {pa:0} 响 {ac:0} 开 {d.Eye.SonarOn} {d.S} {u.S}"; return L;
    }
    static bool Shot0(this in Charge q, float y, float st) => y >= -.5f * st && y < .5f * st;
    // 一个点离艇壳（当作一根两头收尖的圆筒）还有几米
    static float Gap(SeaBattle b, SeaShip u, Vector3 p) { var l = u.A.Local(p); float z = Math.Clamp(l.Z, -u.T.L * .5f, u.T.L * .5f), h = MathF.Max(.3f, u.H.HalfAt(z, 0)), y = Math.Clamp(l.Y, -u.H.Dr, 0); float dx = MathF.Max(0, MathF.Abs(l.X) - h), dy = l.Y - y, dz = l.Z - z; return MathF.Sqrt(dx * dx + dy * dy + dz * dz); }

    // ---- 深弹 ----
    static void DropT()
    {
        SeaDb.Fake(_ => { }); // 往水里扔一枚：沉的速度、到了定深才响
        var b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_ss", 9000, 0))); var ev = new List<Ev>(); b.Charges.Add(new Charge { P = new Vector3(200, 2, 0), V = default, Def = 0, Ship = 0, Tgt = 1, Set = 50 }); int wet = -1, boom = -1; Step(b, 300, q => { if (wet < 0 && q.Charges.N > 0 && q.Charges[0].Wet) wet = q.Tick; if (boom < 0 && ev.Any(e => e.T == EvT.ChargeBlow)) boom = q.Tick; }, ev); float took = (boom - wet) * .1f; Near(took, 50 / 4f, .4f, "每秒沉四米的深弹到五十米要几秒"); var at = ev.First(e => e.T == EvT.ChargeBlow); Near(at.G, 50, .5f, "炸在多深");
        // 只会碰炸的（刺猬弹）：没碰着的不响，沉到海底才响
        SeaDb.Fake(d => { d.Charges = [.. d.Charges, new ChargeDef { Key = "t_hh", Name = "刺猬弹", W = 24, Sink = 7, Range = 230, Min = 180, Gap = .05f, Reload = 60, Salvo = 24, Contact = true, MaxDepth = 400 }]; }); b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_ss", 1000, 0, 0))); b.Ships[1].Sub.Depth = b.Ships[1].Plan.Depth = 40; Step(b, 200); ev.Clear(); b.Charges.Add(new Charge { P = new Vector3(1000, 5, 0), Def = 1, Ship = 0, Tgt = 1, Set = 40, Contact = true }); b.Charges.Add(new Charge { P = new Vector3(1030, 5, 0), Def = 1, Ship = 0, Tgt = 1, Set = 40, Contact = true }); Step(b, 90, null, ev); { int nb = Count(ev, EvT.ChargeBlow); float gb = nb > 0 ? ev.First(e => e.T == EvT.ChargeBlow).G : 0; Ok(nb == 1 && MathF.Abs(gb - 40) < 9, $"正对着艇身的那枚该碰炸，旁边三十米的不响：响了 {nb}，深 {gb:0.0}"); } Step(b, 260, null, ev); Ok(Count(ev, EvT.ChargeBlow) == 2, "没碰着的沉到海底响");
        SeaDb.Drop(); var R = SeaDb.Get; if (!R.Real) { Say("没有真数据，猎潜的几项跳过"); return; }
        // 真船：弗莱彻级对 VII 型、J/K 级对 VII 型、一战 M 级对 U 艇。一次进攻里最近的一枚离艇壳多远
        foreach (var (dd, n0, e0, ss, n1, e1, deep, lo, hi) in new[] { ("xb_jk", "xb", "w2", "xd_u", "xd", "w2", 80f, .02f, .16f), ("xu_fle", "xu", "w2", "xd_u", "xd", "w2", 80f, .02f, .16f), ("xj_kag", "xj", "w2", "xu_gat", "xu", "w2", 80f, .0f, .12f), ("xj_kag", "xj", "w2", "xu_gat", "xu", "w2", 45f, .0f, .16f), ("wb_m", "wb", "ww", "wd_u", "wd", "ww", 12f, .0f, .10f) })
        {
            int runs = 60, went = 0, kill = 0, hurt = 0, all = 0; float sum = 0; Off = OffN = 0; for (uint k = 1; k <= runs; k++) { var L = Chase(dd, ss, n0, e0, n1, e1, deep, k, 2, true, out int go, out _); if (go == 0) continue; went++; all += go; float m = L.Count > 0 ? L.Min() : 99; sum += m; if (m < 6) kill++; if (m < 16) hurt++; }
            Say($"{R.Ship[dd].Name} 对 {R.Ship[ss].Name}（{deep:0} 米深）：{runs} 次里投了 {went} 次、每次 {all / MathF.Max(1, went):0.0} 枚，{(OffN > 0 ? $"一组的正中平均偏 {Off / OffN:0} 米" : "没有一枚沉到潜艇那么深")}，最近的一枚平均离艇壳 {sum / MathF.Max(1, went):0} 米；六米以内 {kill / MathF.Max(1, went):0.00}，十六米以内 {hurt / MathF.Max(1, went):0.00}"); float p = kill / MathF.Max(1, went); Ok(went > runs * (e0 == "ww" ? .3f : .5f), $"{dd} 只投了 {went}/{runs} 次"); Ok(p >= lo && p <= hi, $"{dd} 一次进攻致命的机会 {p:0.00}，该在 {lo:0.00}–{hi:0.00}");
        }
    }

    // ---- 一次进攻打沉几成：要真的损伤模型，还是替身时跳过 ----
    static void KillT()
    {
        SeaDb.Drop(); if (!SeaDb.Get.Real || SeaParts.Make().Harm.GetType().Name.StartsWith("Stub")) { Say("还没有真的损伤模型，跳过"); return; }
        foreach (var (dd, n0, e0, ss, n1, e1, deep, far, lo, hi, what) in new[] { ("xb_jk", "xb", "w2", "xd_u", "xd", "w2", 80f, 1500f, .01f, .10f, "J/K 级的深弹"), ("xu_fle", "xu", "w2", "xd_u", "xd", "w2", 80f, 1500f, .01f, .10f, "弗莱彻级的深弹"), ("xu_fle", "xu", "w2", "xj_i", "xj", "w2", 80f, 1500f, .01f, .10f, "弗莱彻级的深弹对伊号"), ("xu_but", "xu", "w2", "xd_u", "xd", "w2", 80f, 1500f, .12f, .45f, "巴特勒级的刺猬弹") })
        {
            int runs = 160, went = 0, sunk = 0, up = 0; float wet = 0; for (uint k = 1; k <= runs; k++) { Chase(dd, ss, n0, e0, n1, e1, deep, k, 2, true, out int go, out _, far, true); if (go == 0) continue; went++; if (_end is SState.Sinking or SState.Sunk) sunk++; else if (_wet > .1f) up++; wet += _wet; } float p = sunk / MathF.Max(1, went); Say($"{what}：进攻 {went} 次，打沉 {sunk}（{p:0.000}），灌水逼得浮起来 {up}，平均进水 {wet / MathF.Max(1, went):0.000}"); Ok(p >= lo && p <= hi, $"{what} 一次进攻打沉 {p:0.000}，该在 {lo:0.00}–{hi:0.00}");
        }
    }

    // ---- 往前抛的、助飞的 ----
    static void AswT()
    {
        SeaDb.Drop(); var R = SeaDb.Get; if (!R.Real) { Say("没有真数据，跳过"); return; }
        foreach (var (dd, n0, e0, ss, n1, e1, deep, v, far, lo, hi, what) in new[] { ("xu_but", "xu", "w2", "xd_u", "xd", "w2", 80f, 2f, 1500f, .1f, .5f, "刺猬弹"), ("vb_rot", "vb", "c6", "vr_whi", "vr", "c6", 80f, 3f, 1800f, .1f, .7f, "地狱边境"), ("vr_kas", "vr", "c6", "va_stu", "va", "c6", 100f, 5f, 4000f, .02f, .6f, "RBU-6000"), ("va_knx", "va", "c6", "vr_nov", "vr", "c6", 100f, 8f, 7000f, .2f, .75f, "阿斯洛克"), ("va_knx", "va", "c6", "vr_nov", "vr", "c6", 100f, 15f, 7000f, .05f, .7f, "阿斯洛克打全速的"), ("za_spr", "za", "c8", "zr_vic", "zr", "c8", 250f, 8f, 7000f, .2f, .8f, "阿斯洛克（Mk 46）"), ("zr_uda", "zr", "c8", "za_los", "za", "c8", 200f, 6f, 9000f, .1f, .8f, "暴风雪") })
        {
            int runs = 40, went = 0, hit = 0, all = 0; Off = OffN = 0; for (uint k = 1; k <= runs; k++) { var L = Chase(dd, ss, n0, e0, n1, e1, deep, k, v, true, out int go, out _, far); if (go == 0) continue; went++; all += go; if (L.Count > 0 && L.Min() < (what == "地狱边境" ? 4.6f : 2.5f)) hit++; } float vol = MathF.Max(1, all / MathF.Max(1, went) / (what switch { "刺猬弹" => 24, "地狱边境" => 6, "RBU-6000" => 24, "暴风雪" => 28, _ => 1 })), pa = hit / MathF.Max(1, went), p = 1 - MathF.Pow(1 - MathF.Min(.99f, pa), 1 / vol); Say($"{what}：{R.Ship[dd].Name} 对 {R.Ship[ss].Name}，{runs} 次里打了 {went} 次、每次 {all / MathF.Max(1, went):0.0} 枚，一组的正中平均偏 {Off / MathF.Max(1, OffN):0} 米，命中 {pa:0.00}，合每组 {p:0.00}"); Ok(went > runs * .5f && p >= lo && p <= hi, $"{what}：打了 {went}/{runs} 次，命中 {p:0.00}，该在 {lo:0.00}–{hi:0.00}");
        }
    }

    // ---- 水雷 ----
    static void MineT()
    {
        SeaDb.Fake(d => { d.Mines = [new MineDef { Key = "s_mine", Name = "触角水雷", W = 150, Fuze = 1, Reach = .6f, Reli = 1 }, new MineDef { Key = "t_mag", Name = "磁性水雷", W = 300, Fuze = 2, Reach = 18, Reli = 1, Bottom = true }]; var dd = T(d, "s_dd"); dd.Mine = "s_mine"; dd.Mines = 20; }); var ev = new List<Ev>(); int Pass(string type, float off, int def, out SeaBattle b, float arm = 200, float y = -3) { b = Own(Lay(null, new At(0, "s_dd", -9000, 0), new At(1, type, 0, -200, 0, 8))); b.Ships[1].Plan.Speed = 8; b.Mines.Add(new Mine { P = new Vector3(off, y, 0), Def = (short)def, Fac = 0, Ship = 0, T = arm }); ev.Clear(); Step(b, 600, null, ev); return Count(ev, EvT.MineBlow, 1); }
        Ok(Pass("s_dd", 3, 0, out _) == 1, "船身压过去的触角雷该响"); Ok(Pass("s_dd", 12, 0, out _) == 0, "差出去好几米的不该响"); Ok(Pass("s_dd", 3, 0, out _, 0) == 0, "刚布下的还没起作用"); Ok(Pass("s_tri", 0, 0, out _) == 0, "定深三米的雷，桨船吃水一米多，该从上面过去"); Ok(Pass("s_dd", 5, 1, out _, 200, -16) == 1 && Pass("s_74", 5, 1, out _, 200, -16) == 0, "磁性沉底雷只认钢船铁船"); { var q = Own(Lay(null, new At(0, "s_dd", 0, -200, 0, 8), new At(1, "s_dd", 9000, 0))); q.Ships[0].Plan.Speed = 8; q.Mines.Add(new Mine { P = new Vector3(0, -3, 0), Def = 0, Fac = 0, Ship = 0, T = 200 }); ev.Clear(); Step(q, 600, null, ev); Ok(Count(ev, EvT.MineBlow, 0) == 1, "自己布的雷自己碰上也一样炸"); }
        // 布雷：走一段布一颗，两颗之间隔几十米，布完为止
        SeaDb.Fake(d => { var dd = T(d, "s_dd"); dd.Mine = "s_mine"; dd.Mines = 20; d.Maps[0].Base = 120; }); var b2 = Own(Lay(null, new At(0, "s_dd", 0, 0, 0, 9), new At(1, "s_dd", 9000, 9000))); b2.Ships[0].Plan.Speed = 9; b2.Ships[0].Plan.Lay = true; ev.Clear(); Step(b2, 2600, null, ev); int laid = Count(ev, EvT.MineLay); float near = 1e9f; for (int i = 1; i < b2.Mines.N; i++) near = MathF.Min(near, SeaM.Dist(b2.Mines[i].P.X, b2.Mines[i].P.Z, b2.Mines[i - 1].P.X, b2.Mines[i - 1].P.Z)); Ok(laid == 20 && b2.Mines.N == 20 && b2.Ships[0].MinesLeft == 0 && near is > 50 and < 80, $"布了 {laid} 颗，相隔至少 {near:0} 米"); Ok(b2.Mines.Span.ToArray().All(m => MathF.Abs(m.P.Y + b2.Db.Mines[0].Depth) < .01f), "锚雷该停在定深上"); float bad = b2.Mines.Span.ToArray().Count(m => m.Bad) / 20f; Ok(bad < .45f, $"坏雷 {bad:0.00}");
    }

    // ---- 烟 ----
    static void SmokeT()
    {
        SeaDb.Fake(_ => { }); var ev = new List<Ev>(); var b = Own(Lay(s => s.Wind = new Vector3(6, 0, 0), new At(0, "s_dd", 0, 0, 0, 15), new At(1, "s_bb", 6000, 900, 0))); var s = b.Ships[0]; s.Plan.Speed = 15; s.Plan.Radar = false; b.Ships[1].Plan.Radar = false; var w = W(b); Step(b, 20); Ok(w.Sees(b.Ships[1], 0), "放烟以前看得见"); s.Plan.Smoke = true; Step(b, 1200, null, ev); Ok(ev.Count(e => e.T == EvT.Smoke && e.B == 1) == 1, "放烟事件"); int n = b.Clouds.N; Ok(n is > 25 and < 35, $"两分钟放了 {n} 团，该是四秒一团"); s.Plan.Smoke = false; Step(b, 10, null, ev); Ok(ev.Count(e => e.T == EvT.Smoke && e.B == 0) == 1, "停烟事件");
        // 隔着烟墙：眼睛看不见，雷达照看；烟随风走；过几分钟散掉
        float mid = b.Clouds.Span.ToArray().Average(c => c.P.Z), cx = b.Clouds.Span.ToArray().Average(c => c.P.X); var from = new Vector3(cx + 3000, 15, mid); var to = new Vector3(cx - 3000, 8, mid); float eye = b.Sys.Under.Cover(from, to, false), rad = b.Sys.Under.Cover(from, to, true), side = b.Sys.Under.Cover(new Vector3(cx + 800, 15, -3000), new Vector3(cx + 800, 8, 6000), false), over = b.Sys.Under.Cover(new Vector3(cx + 3000, 400, mid), new Vector3(cx - 300, 380, mid), false); Say($"两分钟的烟墙：横穿 {eye:0.00}，雷达 {rad:0.00}，旁边八百米 {side:0.00}，从四百米高越过 {over:0.00}"); Ok(eye > .9f && rad == 0 && side < .05f && over < .05f, "烟墙挡得不对"); float x0 = b.Clouds.Span.ToArray().Average(c => c.P.X); Step(b, 300); Near(b.Clouds.Span.ToArray().Average(c => c.P.X) - x0, 30 * 6 * .8f, 12, "三十秒随风飘多远"); Step(b, 3200); Ok(b.Clouds.N == 0, $"过了五分多钟还剩 {b.Clouds.N} 团");
        // 船躲在烟后面：对面看不见；开了雷达就看得见
        b = Own(Lay(s0 => s0.Wind = default, new At(0, "s_dd", 0, 0, 0, 0), new At(1, "s_bb", 6000, 0, 0))); b.Ships[0].Plan.Radar = b.Ships[1].Plan.Radar = false; for (int i = -10; i <= 10; i++) b.Clouds.Add(new Cloud { P = new Vector3(1500, 10, i * 40), R = 80, H = 40, Den = .86f, Life = 900, K = 0, Ship = 0 }); Step(b, 60); w = W(b); Ok(!w.Sees(b.Ships[1], 0) && !w.Sees(b.Ships[0], 1), "隔着一墙烟还看得见"); Ok(!b.Fresh(1, 0), "表里还是新鲜的"); b.Ships[1].Plan.Radar = true; Step(b, 60); Ok(w.Knows(b.Ships[1], 0, out var c0) && b.Fresh(c0) && (c0.By & By.Radar) != 0 && !b.Eyed(1, 0), "雷达该穿过烟看见"); 
        // 箔条只挡雷达
        b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_bb", 6000, 0))); b.Clouds.Add(new Cloud { P = new Vector3(100, 25, 0), R = 60, H = 60, Den = .95f, Life = 60, K = 3 }); Step(b, 1); Ok(b.Sys.Under.Cover(new Vector3(6000, 30, 0), new Vector3(-100, 10, 0), true) > .5f && b.Sys.Under.Cover(new Vector3(6000, 30, 0), new Vector3(-100, 10, 0), false) == 0, "箔条只挡雷达");
        // 分格子走的快路和老老实实一团一团算，结果一样
        b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_bb", 6000, 0))); var r = new Rand(5, 0, 0, Use.SeaSmoke); for (int i = 0; i < 400; i++) b.Clouds.Add(new Cloud { P = new Vector3((r.F() - .5f) * 9000, 10 + 20 * r.F(), (r.F() - .5f) * 9000), R = 30 + 150 * r.F(), H = 25 + 30 * r.F(), Den = .02f + .1f * r.F(), Life = 900, K = (byte)(i % 9 == 0 ? 3 : 0) }); Step(b, 1); float worst = 0; int nz = 0; for (int i = 0; i < 3000; i++) { var p = new Vector3((r.F() - .5f) * 14000, 5 + 30 * r.F(), (r.F() - .5f) * 14000); var q = new Vector3((r.F() - .5f) * 14000, 5 + 30 * r.F(), (r.F() - .5f) * 14000); float f = b.Sys.Under.Cover(p, q, false), g = ((SeaBelow)b.Sys.Under).Slow(p, q, false); worst = MathF.Max(worst, MathF.Abs(f - g)); if (g > .01f) nz++; } Ok(worst < .004f && nz > 1000, $"分格子算的烟和逐团算的最多差 {worst:0.0000}（{nz} 条线穿过烟）");
    }
}
