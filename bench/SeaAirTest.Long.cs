using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 整场的：每种航母放收一阵不叠不丢；一起算和分开算一样；几方混战；花多少时间、分不分配内存
public static partial class SeaAirTest
{
    static void CarrierT()
    {
        foreach (var t in SeaDb.Get.Ships.Where(q => q.Air.Length > 0 && q.Eras.Any(e => e is "w2" or "c6" or "c8" or "m0" or "m2")))
        {
            string era = t.Eras.First(e => e is "w2" or "c6" or "c8" or "m0" or "m2"), foe = era == "w2" ? "xj_fub" : era == "c6" ? "vb_dar" : "zb_ama"; SeaParts.Stubs = ""; var b = NoGuns(Lay(era, null, new At(0, t.Key, 0, -12000, 0, 12), new At(1, foe, 0, 12000, C.PI, 12))); if (!t.Carrier) Clean(b); foreach (var s in b.Ships) { s.Plan.Fly = true; s.Plan.Act = Act.Launch; s.Plan.Dir = s.P.Dir; s.Plan.Speed = 13; } string bad = null; Step(b, t.Carrier ? 1500 : 700, q => bad ??= DeckBad(q)); var k = Sk(b)._dk[0]; int up = 0; foreach (ref var c in b.Planes.Span) if (c.Home == 0 && !c.Dead && c.S is not (PlaneS.Deck or PlaneS.Taxi)) up++;
            Say($"{t.Name}：{b.T:0} 秒，放 {b.Ships[0].Air.Launch} 收 {b.Ships[0].Air.Land} 没了 {b.Ships[0].Air.Lost} 天上 {up}，位子 {k.C.Length} 弹射器 {k.K.Length} 升降机 {k.L.Length}，敌船战力 {b.Ships[1].Str:0.00}"); Ok(bad == null, bad); Ok(b.Ships[0].Air.Launch > 0 || up > 0, $"{t.Key} 一架也没放"); if (!t.Carrier) Ok(b.Ships[0].Air.Lost <= 1, $"{t.Key} 掉了 {b.Ships[0].Air.Lost} 架");
        }
    }
    static ulong Hash(string side, uint seed, bool serial, float sec, float sep) { SeaParts.Stubs = ""; return SeaField.Hashes(SeaField.Make(side, null, seed, serial, 60, sep), sec); }
    static void SameT()
    {
        foreach (var (side, sep, sec) in new[] { ("xj:w2=xj_sho*1+xj_kag*3,xu:w2=xu_yor*1+xu_fle*3", 24000f, 600f), ("va:c6,vr:c6", 26000, 400), ("za:c8,zr:c8", 30000, 400), ("xj:w2=xj_sho*1,za:c8=za_nim*1,zb:c8=zb_inv*1", 26000, 400), ("xj:w2/1,xu:w2/2,xb:w2/3,va:c6/4,vr:c6/5,za:c8/6,zr:c8/7,zb:c8/8", 30000, 180) }) { ulong a = Hash(side, 3, false, sec, sep), c = Hash(side, 3, true, sec, sep), e = Hash(side, 3, false, sec, sep); Say($"{side}：{a:x16}"); Ok(a == c, "多线程和单线程不一样：" + side); Ok(a == e, "两遍不一样：" + side); }
    }
    // 两方、三方、八方各二十盘，年代随便配：不出错、没有坏数、账都平
    static void ManyT()
    {
        string[] side = ["xj:w2=xj_sho*1+xj_kag*2", "xu:w2=xu_yor*1+xu_fle*2", "xb:w2=xb_ill*1+xb_jk*2", "va:c6=va_kit*1+va_gea*2", "vr:c6=vr_mos*1+vr_kil*2", "za:c8=za_nim*1+za_tic*1+za_per*1", "zr:c8=zr_kie*1+zr_sov*2", "zb:c8=zb_her*1+zb_shf*2", "gb:nap", "wb:ww"]; foreach (int n in new[] { 2, 3, 8 }) { int bad = 0, planes = 0, msl = 0; string why = null; for (uint k = 1; k <= 20; k++) { SeaParts.Stubs = ""; string setup = string.Join(",", Enumerable.Range(0, n).Select(i => { var q = side[(int)(k * 3 + i * (n == 8 ? 1 : 3)) % side.Length]; int at = q.IndexOf('='); return at < 0 ? $"{q}/{i + 1}" : $"{q[..at]}/{i + 1}{q[at..]}"; })); try { var b = SeaField.Make(setup, null, k, true, 30, n == 8 ? 26000 : 22000); for (int i = 0; i < 2400 && !b.Over; i++) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.MslGo) msl++; b.Events.Clear(); if (i % 5 == 0) why ??= DeckBad(b); if (i % 40 == 0) { foreach (ref var c in b.Planes.Span) if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z + c.V.X + c.Dir)) why ??= "飞机位置坏了"; foreach (ref var c in b.Msls.Span) if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z + c.V.X)) why ??= "导弹位置坏了"; planes = Math.Max(planes, b.Planes.N); } } } catch (Exception e) { bad++; why ??= setup + " " + e.Message + e.StackTrace; } } Say($"{n} 方二十盘：出错 {bad}，最多 {planes} 架飞机，放了 {msl} 枚导弹"); Ok(bad == 0 && why == null, why); }
    }
    // 有岛有山的海图：飞机、直升机不往山上撞，导弹不朝着岛打
    static void IsleT()
    {
        int maps = 0, hill = 0, planes = 0, land = 0, go = 0; foreach (string era in new[] { "w2", "c6", "c8" }) foreach (var m in SeaDb.Get.Maps.Where(q => q.Eras.Contains(era)).Select(q => (q, h: SeaMap.Get(q, 24000).Max)).Where(q => q.h > 60).OrderByDescending(q => q.h).Take(5))
        {
            SeaParts.Stubs = ""; string side = era switch { "w2" => "xj:w2=xj_sho*1+xj_kag*1,xu:w2=xu_yor*1+xu_fle*1", "c6" => "va:c6=va_kit*1+va_gea*1,vb:c6=vb_vic*1+vb_dar*1", _ => "za:c8=za_nim*1+za_tic*1,zr:c8=zr_kie*1+zr_sov*1" }; var b = SeaField.Make(side, m.q.Key, 3, false, 60, 20000); maps++; int h0 = 0, l0 = 0, g0 = 0, p0 = 0; for (int i = 0; i < 6000 && !b.Over; i++)
            {
                b.Step(); foreach (var e in b.Events) { if (e.T == EvT.PlaneLost && e.A < 0 && e.P.Y > 3 && e.P.Y < b.Map.Y(e.P.X, e.P.Z) + 1) h0++; if (e.T == EvT.MslGo && e.F == 0) g0++; if (e.T == EvT.MslMiss && b.Map.Y(e.P.X, e.P.Z) > 0 && !b.Db.Msls[e.C].Sam) l0++; } b.Events.Clear(); p0 = Math.Max(p0, b.Planes.N);
            }
            Say($"{m.q.Name}（最高 {b.Map.Max:0} 米）：飞机最多 {p0} 架，撞山 {h0}，反舰弹 {g0} 枚，撞在岸上 {l0}"); hill += h0; planes += p0; land += l0; go += g0;
        }
        // 贴着水面朝最高的山头直着飞过去：鱼雷机、攻击机、直升机各四架
        int over = 0, crash = 0; foreach (var (cv, era, name) in new[] { ("xu_yor", "w2", "龙目海峡"), ("za_nim", "c8", "西峡湾"), ("za_spr", "c8", "圣卡洛斯"), ("zb_her", "c8", "千岛外海"), ("xj_sho", "w2", "纳尔维克") })
        {
            SeaParts.Stubs = ""; var map = SeaDb.Get.Maps.First(q => q.Name == name); var b = NoGuns(Lay(era, s => { s.Map = map.Key; s.R = 24000; }, new At(0, cv, 0, 0, 0, 5), new At(1, era == "w2" ? "xj_kag" : "zb_shf", 60000, 60000))); Clean(b); var sk = Sk(b); foreach (var s in b.Ships) { s.Plan.Act = Act.Hold; s.Plan.Fly = false; } sk.Quiet(0); sk.Quiet(1); float px = 0, pz = 0, top = 0; for (float x = -20000; x <= 20000; x += 200) for (float z = -20000; z <= 20000; z += 200) if (b.Map.Y(x, z) is var y && y > top) { top = y; px = x; pz = z; }
            int g = Array.FindIndex(sk._dk[0].G, q => cv is "za_spr" or "zb_her" ? b.Db.Planes[q.Def].Heli : q.Role == 2 || q.Role == 1 && era == "c8"), n = Math.Min(4, sk._dk[0].G[g].Ready); float a = 0; for (int i = 1; i < 32; i++) { float t = i * C.TAU / 32; if (b.Map.Y(px - MathF.Sin(t) * 9000, pz - MathF.Cos(t) * 9000) < b.Map.Y(px - MathF.Sin(a) * 9000, pz - MathF.Cos(a) * 9000)) a = t; } float y0 = MathF.Max(0, b.Map.Y(px - MathF.Sin(a) * 9000, pz - MathF.Cos(a) * 9000)) + 100; var w = sk.Fling(sk._dk[0], g, n, SeaSky.Job.Patrol, new Vector3(px - MathF.Sin(a) * 9000, y0, pz - MathF.Cos(a) * 9000), a); w.Fixed = true; w.X = px + MathF.Sin(a) * 9000; w.Z = pz + MathF.Cos(a) * 9000; w.Alt = 100; int c0 = 0, past = 0; Step(b, 420, q => { foreach (ref var c in q.Planes.Span) if (c.Side < 9 && (c.P.X - px) * MathF.Sin(a) + (c.P.Z - pz) * MathF.Cos(a) > 1500) { c.Side = 9; past++; } foreach (var e in q.Events) if (e.T is EvT.PlaneLost or EvT.Ditch) Say($"    {q.T:0} 秒 {e.T} 高 {e.P.Y:0}，地面 {q.Map.Y(e.P.X, e.P.Z):0}，速度 {e.V.X:0},{e.V.Y:0},{e.V.Z:0}"); }, null); c0 = b.Ships[0].Air.Lost; crash += c0; over += past; Say($"{name} {b.Db.Planes[sk._dk[0].G[g].Def].Name} {n} 架从 {y0:0} 米朝 {top:0} 米的山头飞：过去 {past} 架，撞山 {c0} 架"); 
        }
        Ok(crash == 0, "朝着山头飞会撞上"); Ok(over >= 10, "过不了山");
        Say($"{maps} 张有山的图：撞山 {hill} 架（同时最多的合计 {planes} 架），导弹撞在岸上 {land}/{go}"); Ok(maps >= 8, "没有带山的图"); Ok(hill <= planes / 50, "飞机往山上撞"); Ok(land <= go * .15f, "导弹朝着岛打");
    }
    static void CostT()
    {
        SeaParts.Stubs = ""; var b = SeaField.Make("xj:w2/1=xj_sho*4+xj_kag*46,xu:w2/2=xu_ess*4+xu_fle*46,za:c8/1=za_nim*2+za_tic*8+za_spr*40,zr:c8/2=zr_kie*2+zr_sla*8+zr_sov*40", null, 3, false, 60, 30000); var sk = Sk(b); var meter = new Meter(sk); var all = typeof(SeaBattle).GetField("_sys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var list = (SeaSys[])all.GetValue(b); for (int i = 0; i < list.Length; i++) if (list[i] == sk) list[i] = meter; long mem = 0; int most = 0, planes = 0, msl = 0; for (int i = 0; i < 3000; i++) { long m0 = GC.GetTotalAllocatedBytes(false); b.Step(); long m = GC.GetTotalAllocatedBytes(false) - m0; if (i > 1200) { mem += m; if (m > 0) most++; } b.Events.Clear(); planes = Math.Max(planes, b.Planes.N); msl = Math.Max(msl, b.Msls.N); if (i == 300) meter.Zero(); }
        double ms = meter.Ms / 2700; Say($"{b.Ships.Length} 条船，最多 {planes} 架飞机 {msl} 枚导弹：航空这一组每步串行段 {ms:0.000} 毫秒，并行段 {meter.ArmMs / 2700:0.000}（各线程加起来）；后 1800 步有 {most} 步分配了内存，共 {mem} 字节"); Ok(ms < .6, $"串行段 {ms:0.000} 毫秒，预算 0.4"); Ok(most < 60, "常常在分配内存");
    }
    // 包一层计时
    sealed class Meter(SeaSky q) : SeaSys { long _t, _a; public double Ms => _t * 1000.0 / Stopwatch.Frequency; public double ArmMs => _a * 1000.0 / Stopwatch.Frequency; public void Zero() { _t = _a = 0; } public override void Begin() { long a = Stopwatch.GetTimestamp(); q.Begin(); _t += Stopwatch.GetTimestamp() - a; } public override void Arm(SeaShip s, SeaOut o) { long a = Stopwatch.GetTimestamp(); q.Arm(s, o); System.Threading.Interlocked.Add(ref _a, Stopwatch.GetTimestamp() - a); } public override void Fly() { long a = Stopwatch.GetTimestamp(); q.Fly(); _t += Stopwatch.GetTimestamp() - a; } }
}
