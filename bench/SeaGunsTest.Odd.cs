using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 乌鸦吊桥、长杆镰刀、火船；整仗里人账步步对得上；单线程多线程一样；花多少时间
public static partial class SeaGunsTest
{
    static void Odds()
    {
        // 乌鸦吊桥：罗马船自己放下来，搭住就过人，被搭住的砍不断
        var evs = new List<Ev>(); var bad = new List<string>(); float br = 0; Side("ro:rr=ro_5c*1,ca:rr=ca_5*1", 7, q => { Defend(q.Ships[0]); q.Ships[0].Plan.Fire = FireP.Free; q.Ships[1].Plan.Act = Act.Flee; q.Ships[1].Plan.Fire = FireP.Hold; q.Ships[1].Plan.Speed = 0; }, 400, q => { br = MathF.Max(br, q.Ships[0].Gun.Bridge); return q.Ships[1].Own == 0; }, q => Beside(q.Ships[0], q.Ships[1], 1, 2), evs, bad); var g = evs.Where(e => e.T == EvT.Grapple).ToList(); Ok(g.Count > 0 && g[0].F == 1 && br > .9f, "罗马船应该放下吊桥"); Ok(!evs.Any(e => e.T == EvT.Ungrapple && e.Time < g[0].Time + 60), "吊桥搭住了一时砍不断"); Ok(evs.Any(e => e.T == EvT.BoardGo && e.A == 0), "吊桥一搭上就过人"); Ok(bad.Count == 0, "吊桥人账：" + string.Join("；", bad));
        evs.Clear(); Side("ca:rr=ca_5*1,ro:rr=ro_5c*1", 7, q => { Attack(q.Ships[0], q.Ships[1]); Defend(q.Ships[1]); q.Ships[1].Plan.Fire = FireP.Hold; }, 60, q => false, q => Beside(q.Ships[0], q.Ships[1], 1, 2), evs); Ok(evs.Any(e => e.T == EvT.Grapple) && evs.All(e => e.T != EvT.Grapple || e.F == 0), "迦太基船没有吊桥，只能抛钩");
        // 长杆镰刀：有这家伙的一方割断帆索，没有的不会
        int Cut(float k) { var b0 = SeaField.Make("ri:re=ri_10*1,ga:re=ga_big*1"); var nav = b0.Ships[0].K.N; float was = nav.Sickle; nav.Sickle = k; int n = 0; try { for (uint i = 0; i < 4; i++) { var b = Side("ri:re=ri_10*1,ga:re=ga_big*1", 3 + i, q => { foreach (var s in q.Ships) { Defend(s); s.Plan.Fire = FireP.Hold; } }, 120, q => false, q => Beside(q.Ships[0], q.Ships[1], 1, 6)); foreach (var m in b.Ships[1].Masts) if (m.Down > 0 || m.SailK < .7f) { n++; break; } } } finally { nav.Sickle = was; } return n; }
        Ok(SeaDb.Get.Ships.First(q => q.Key == "ga_big").High, "高卢大船应该是高船"); int with = Cut(1), without = Cut(0); Ok(with >= 3 && without == 0, $"长杆镰刀：有的四次割下 {with} 次，没有的 {without} 次"); Console.WriteLine($"    长杆镰刀两分钟：四次割下 {with} 次");
        // 火罐：抛过去把船引着
        int pots = 0; for (uint i = 0; i < 4; i++) { float hot = 0; Drill("ay:hm=ay_bat*1,cr:hm=cr_nef*1", 420, q => { Put(q.Ships[0], 0, 0, -1.57f, 0); Put(q.Ships[1], 45, 0, 0, 0); }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); }, q => hot = MathF.Max(hot, q.Ships[1].W.Fire), true, 40 + i); if (hot > .02f) pots++; } Ok(pots >= 2, $"火罐抛七分钟，四次引着 {pots} 次"); Console.WriteLine($"    火罐：四次引着 {pots} 次");
        // 火船：近了自己点着，人坐小艇走，漂上去的把敌船引着
        int lit = 0, burnt = 0, sunk = 0; for (uint i = 0; i < 5; i++)
        {
            bad.Clear(); float hot = 0; bool on = false; int fit = 0; var b = Side("gk:gp=gk_fir*1,pe:gp=pe_tri*1", 11 + i, q => { var f = q.Ships[0]; var t = q.Ships[1]; Defend(t); f.Plan.Tgt = 1; f.Plan.Act = Act.Fire; f.Plan.Fire = FireP.Free; if (!on && f.Gun.LitAt >= 0) { on = true; fit = f.Men.Fit; } float z = f.P.Z; if (z < t.P.Z - .5f * (t.H.L + f.H.L) + 6 && t.Here) Put(f, t.P.X + 3, z + .3f, 0, 3); }, 900, q => { hot = MathF.Max(hot, q.Ships[1].W.Fire); return q.Ships[1].S == SState.Sunk; }, q => { Put(q.Ships[1], 0, 0, 0, 0); Put(q.Ships[0], 3, -260, 0, 3); }, null, bad); if (on) lit++; if (hot > .3f) burnt++; if (!b.Ships[1].Fights) sunk++; Ok(!on || fit == 0, "点着以后人都要下小艇"); Ok(bad.Count == 0, "火船人账：" + string.Join("；", bad));
        }
        Ok(lit == 5, $"五次点着 {lit} 次"); Ok(burnt >= 2, $"漂上去五次，引着敌船 {burnt} 次"); Console.WriteLine($"    火船：五次点着 {lit}，把三列桨引着 {burnt}，敌船没了 {sunk}");
    }

    // 只给测试用的舰长：最近的敌船冲过去、靠上去跳帮；单数的那几方停着等。换掉真舰长，指挥那一组以后怎么改都不影响这里
    sealed class Rusher : StubMind
    {
        public override void Think(SeaShip s, SeaOut o)
        {
            if (!s.Fights) return; ref var p = ref s.Plan; p.ByPlayer = true; SeaShip t = null; float bd = 1e9f; foreach (var q in B.Ships) if (q.Fights && B.Foe(s, q) && s.To(q) < bd) { bd = s.To(q); t = q; } if (t == null) { p.Speed = 0; return; } p.Fire = FireP.Free; p.HasGo = false; p.Tgt = t.Id; float gap = bd - (s.H.B + t.H.B) * .5f; if ((s.Fac & 1) == 1 || s.Gun.Hooks > 0) { p.Act = s.Gun.Hooks > 0 ? Act.Board : Act.Fight; p.Speed = 0; p.Dir = s.P.Dir; return; }
            p.Act = Act.Board; float lead = MathF.Min(60, gap / MathF.Max(1.5f, s.Way.V)); p.Dir = SeaM.Head(s.P.X, s.P.Z, t.Q.X + t.Vel.X * lead, t.Q.Z + t.Vel.Z * lead); p.Speed = gap > 80 ? 99 : 1.5f;
        }
    }
    static SeaBattle Rush(SeaBattle b) { var m = new Rusher { B = b }; var all = (SeaSys[])typeof(SeaBattle).GetField("_sys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(b); all[Array.IndexOf(all, b.Sys.Mind)] = m; b.Sys.Mind = m; return b; }

    // 看一场乱冲：seagunstest rush side=… sec=600 sep=900 every=30
    static void Rushes(string[] a) { var b = Rush(SeaField.Make(SeaField.Arg(a, "side", "ro:rr=ro_5c*4,ca:rr=ca_5*4"), null, (uint)SeaField.Num(a, "seed", 5), false, 120, SeaField.Num(a, "sep", 900))); int every = (int)(SeaField.Num(a, "every", 60) * 10); for (int i = 0; i < SeaField.Num(a, "sec", 600) * 10 && !b.Over; i++) { b.Step(); foreach (var e in b.Events) if (e.T is EvT.Grapple or EvT.Ungrapple or EvT.BoardGo or EvT.Taken or EvT.Strike or EvT.Sunk or EvT.Ram or EvT.Fire) Console.WriteLine($"      {b.T:0} 秒 {e.T} {e.A} {e.B} {e.F:0.0}"); b.Events.Clear(); var w = Audit(b); if (w != null) { Console.WriteLine(w); return; } if (b.Tick % every == 1) foreach (var s in b.Ships) { int t = s.Plan.Tgt; Console.WriteLine($"    {b.T,4:0} 秒 {s.Id} {s.Name} {s.S} 归 {s.Own} 速 {s.Way.V:0.0} 令 {s.Plan.Speed:0.0} 目标 {t} 距 {(t >= 0 ? s.To(b.Ships[t]) : -1):0} 人 {s.Men.Fit} 压力 {s.Men.Stress:0.00} 钩 {s.Gun.Hooks}"); } } if (b.Over) Console.WriteLine(b.Why); }

    static void Books()
    {
        foreach (var (sides, sec) in new[] { ("ro:rr=ro_5c*4,ca:rr=ca_5*4,se:rr", 900f), ("vk:em,ag:em,nm:em", 700f), ("gb:nap=b74*2,fr:nap=f74*2,am:nap=am_44*2,ru:nap=ru_74*2", 900f), ("gb:nap/1=b74*2,ru:nap/1=ru_74*2,fr:nap/2=f74*2,am:nap/2=am_44*2", 700f), ("es:dis=es_gal*2,te:dis=te_rev*2,ot:lm=ot_kad*2,en:lm=en_cog*2,us:in=us_mon*1,jp:bx=jp_yos*1,wb:ww=wb_inv*1,xd:w2=xd_z*1", 700f) })
        {
            SeaBattle b; try { b = Rush(SeaField.Make(sides, null, 5, false, 120, 900)); } catch (Exception e) { Ok(false, sides + "：" + e.Message); continue; }
            string bad = null; var back = new Dictionary<int, float>(); int own = 0, late = 0, aimed = 0, steps = 0, taken = 0, board = 0, strike = 0, sunk = 0, steel = 0, gone = 0; for (int i = 0; i < sec * 10 && !b.Over; i++) { b.Step(); steps++; bad ??= Audit(b); for (int j = 0; j < b.Shots.N; j++) { ref var q = ref b.Shots.A[j]; if (q.Ship < 0 || q.Tgt < 0 || q.Tgt >= b.Ships.Length) continue; aimed++; var ea = b.Ships[q.Ship]; var eb = b.Ships[q.Tgt]; if (ea.Own == ea.Fac && eb.Own == eb.Fac && ea.Team == eb.Team) { if (back.TryGetValue(eb.Id, out var at) && b.T - at < 12 || back.TryGetValue(ea.Id, out at) && b.T - at < 12) late++; else if (own++ < 2) Console.WriteLine($"    {b.T:0.0} 秒 {ea.Name}（{ea.S}）打 {eb.Name}（{eb.S}），上回易手 {(back.TryGetValue(eb.Id, out at) ? at : -1):0.0}、{(back.TryGetValue(ea.Id, out at) ? at : -1):0.0}"); } } foreach (var e in b.Events) { if (e.T == EvT.Taken) { taken++; back[e.A] = (float)b.T; if (e.B >= 0) back[e.B] = (float)b.T; } else if (e.T == EvT.BoardGo) board++; else if (e.T == EvT.Strike) { strike++; if (b.Ships[e.A].K.Scuttles) steel++; } else if (e.T == EvT.Sunk) sunk++; else if (e.T == EvT.ManOver) gone++; } b.Events.Clear(); }
            Ok(bad == null, $"{sides} 人账：{bad}"); Ok(steel == 0, "一战以后的船不降旗"); Ok(aimed > 0 && own * 2000 <= aimed, $"有目标的弹 {aimed}，瞄着自己人的 {own}（船刚易手、弹还在半空的不算，{late}）"); if (late > 0) Console.WriteLine($"    刚易手时还在半空的弹 {late}"); foreach (var s in b.Ships) { Ok(s.S != SState.Prize || s.Own != s.Fac, s.Name + " 被夺了却没换主人"); Ok(float.IsFinite(s.Men.Stress) && float.IsFinite(s.Men.Heart) && float.IsFinite(s.Men.Tired), s.Name + " 士气是 NaN"); } Console.WriteLine($"    {sides}：{steps} 步都对得上，跳帮 {board} 次，夺船 {taken} 次，降旗 {strike}，沉 {sunk}，落水 {gone} 批");
        }
        // 单线程和多线程一模一样，同一种子两遍一模一样
        ulong Hash(bool serial, uint seed) { var b = Rush(SeaField.Make("gb:nap=b74*2,fr:nap=f74*2,ro:rr=ro_5c*2,vk:em", null, seed, serial, 120, 500)); ulong h = 17; for (int i = 0; i < 2400; i++) { b.Step(); if (i % 50 == 0) h = h * 1099511628211 ^ b.Hash(); b.Events.Clear(); } return h; }
        ulong h1 = Hash(false, 3), h2 = Hash(true, 3), h3 = Hash(false, 3), h4 = Hash(false, 4); Ok(h1 == h2, "单线程和多线程不一样"); Ok(h1 == h3, "同一个种子两遍不一样"); Ok(h1 != h4, "换了种子应该不一样");
    }

    // 200 条船每步花多少（只算这一组的 Arm Touch Fly After），和有没有分配内存
    static void Costs()
    {
        foreach (var (name, sides) in new[] { ("两方风帆 80 条", "gb:nap=b74*40,fr:nap=f74*40"), ("四方古代 160 条", "ro:rr=ro_5c*40,ca:rr=ca_5*40,gk:gp=gk_tri*40,pe:gp=pe_tri*40"), ("两方二战 60 条", "xb:w2=xb_kgv*4+xb_dio*16+xb_jk*10,xd:w2=xd_bis*4+xd_hip*16+xd_z*10"), ("八方风帆 200 条", "gb:nap=b74*25,fr:nap=f74*25,ru:nap=ru_74*25,am:nap=am_44*25,gb:nap=b74*25,fr:nap=f74*25,ru:nap=ru_74*25,am:nap=am_44*25") })
        {
            SeaBattle b; try { b = SeaField.Make(sides, null, 5, true, 120, name.Contains("古代") ? 300 : name.Contains("风帆") ? 300 : 9000); if (name.Contains("古代") || name.Contains("八方")) Rush(b); } catch (Exception e) { Ok(false, name + "：" + e.Message); continue; }
            for (int i = 0; i < (name.Contains("八方") ? 1500 : name.Contains("风帆") ? 300 : 900); i++) { b.Step(); b.Events.Clear(); } var g = b.Sys.Guns; var o = new SeaOut(); int fire = 0; foreach (var s in b.Ships) if (b.Tick - s.FiredAt < 300) fire++; double arm = 0, ser = 0; long mem = 0; const int N = 60; for (int i = 0; i < N; i++) { var sw = Stopwatch.StartNew(); g.Begin(); foreach (var s in b.Ships) if (s.Alive) g.Arm(s, o); double a0 = sw.Elapsed.TotalMilliseconds; g.Touch(); g.Fly(); double a1 = sw.Elapsed.TotalMilliseconds; foreach (var s in b.Ships) if (s.Here) g.After(s, o); double a2 = sw.Elapsed.TotalMilliseconds; if (i >= 10) { arm += a0 + a2 - a1; ser += a1 - a0; } o = new SeaOut(); long m0 = GC.GetAllocatedBytesForCurrentThread(); b.Step(); if (i >= 10) mem += GC.GetAllocatedBytesForCurrentThread() - m0; b.Events.Clear(); }
            arm /= N - 10; ser /= N - 10; float per = (float)(ser + arm / 8); Console.WriteLine($"    {name}：正在打的 {fire} 条，并行段一个线程 {arm:0.000} 毫秒，逐个段 {ser:0.000} 毫秒，八线程约 {per:0.000} 毫秒一步，每步分配 {mem / (N - 10)} 字节"); Ok(per < .4f, $"{name} 每步 {per:0.00} 毫秒，不该过 .4"); Ok(mem / (N - 10) < 2000, $"{name} 每步不该分配内存：{mem / (N - 10)}");
        }
    }
}
