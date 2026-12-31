using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 导弹这一半：拦得住几成、骗得走几成、通道够不够用、每枚有没有结局
public static partial class SeaAirTest
{
    // 从 dist 米外、同一边、隔 gap 秒一枚，放 n 枚去打 tgt。bare 见 SeaSky.Quiet。数每盘的结局
    static (float hit, float dead, float miss, float fool) Shower(string tgt, string msl, int n, float dist, int games, int bare, float gap = .6f, string shooter = null, string era = "c8", float v = 10)
    {
        int hit = 0, dead = 0, miss = 0, fool = 0, go = 0; for (uint k = 1; k <= games; k++)
        {
            SeaParts.Stubs = ""; shooter ??= "zr_sla"; var b = Clean(Lay(era, s => { s.Seed = k * 53; s.SwellH = .5f; }, new At(0, shooter, 0, -90000, 0, 8), new At(1, tgt, 0, 0, k * 1.3f, v))); foreach (var s in b.Ships) { s.Plan.Act = Act.Launch; s.Plan.Dir = s.P.Dir; s.Plan.Speed = v; s.Plan.Radar = true; } Only(b, b.Sys.Sense, b.Sys.Air, b.Sys.Motion); var sk = Sk(b); sk.Quiet(0, 11); sk.Quiet(1, bare | 8); sk.Count = true; Step(b, 3); var d = b.Db.Msl[msl]; int sent = 0; float next = 0; for (int i = 0; i < 2600; i++)
            {
                if (sent < n && b.T >= next) { var w = b.Ships[1].P; float a = k * 2.1f + .02f * (sent % 5 - 2); sk.Toss(msl, 0, 0, 1, new Vector3(w.X + MathF.Sin(a) * dist, MathF.Max(8, d.Cruise), w.Z + MathF.Cos(a) * dist)); sent++; next = b.T + gap; }
                b.Step(); foreach (var e in b.Events) { if (e.T == EvT.MslGo && e.F == 0 && e.A == 0) go++; if (e.T == EvT.MslHit && e.A == 1) hit++; if (e.T == EvT.MslDead) dead++; if (e.T == EvT.MslMiss) miss++; if (e.T == EvT.Jam) fool++; } b.Events.Clear(); bool any = false; foreach (ref var q in b.Msls.Span) any |= !q.Sam && !q.Dead; if (sent >= n && !any) break;
            }
            if (k == 1) _shot = ""; if (_loud && k <= 3) for (int i = 0; i < sk.Guns.Length; i++) if (sk.GunShots[i] > 0) _shot += $" {b.Db.Guns[i].Key}打{sk.GunShots[i]}中{sk.GunHits[i]}";
        }
        float all = games * n; if (_loud) Say($"{msl} 打 {tgt}：" + _shot); Ok(hit + dead + miss == go && go == (int)all, $"{msl} 打 {tgt}：放 {go}，中 {hit} 拦 {dead} 空 {miss}，对不上"); return (hit / all, dead / all, miss / all, fool / all);
    }
    static string _shot = "";
    static void Near(string what, float got, float want, float lo, float hi) { Say($"{what}：{got:0.00}（参照 {want:0.00}）"); Ok(got >= lo && got <= hi, $"{what} {got:0.00}，该在 {lo:0.00} 到 {hi:0.00}"); }
    // 近防炮：没有箔条、没有防空弹，一枚一枚来
    static void CiwsT()
    {
        Near("一座密集阵拦飞鱼", Shower("za_knx", "exo", 1, 14000, 60, 22).dead, .55f, .35f, .8f); Near("两座密集阵拦玄武岩", Shower("za_spr", "p500", 1, 20000, 50, 22).dead, .32f, .12f, .55f); Near("一座密集阵拦白蛉", Shower("za_knx", "mos", 1, 20000, 60, 22).dead, .19f, .05f, .38f); Near("四座 AK-630 拦鱼叉", Shower("zr_kar", "hpn", 1, 20000, 50, 22).dead, .54f, .35f, .75f);
    }
    static void DecT()
    {
        // 半路自己出毛病的那几成轮不到骗，所以规格里的概率要先乘可靠率（玄武岩 .66、飞鱼 .84、捕鲸叉 .90）
        Near("鱼叉被现代级骗走", Shower("zr_sov", "hpn", 1, 20000, 150, 3).fool, .34f * .9f, .19f, .43f); Near("玄武岩被提康德罗加骗走", Shower("za_tic", "p500", 1, 30000, 150, 3).fool, .75f * .66f, .37f, .62f); Near("飞鱼被 42 型骗走", Shower("zb_shf", "exo", 1, 16000, 150, 3).fool, .45f * .84f, .25f, .5f); Near("没有干扰没有箔条，飞鱼打中 42 型", Shower("zb_shf", "exo", 1, 16000, 50, 7).hit, .85f, .7f, 1); Near("鱼叉打不还手的四千吨船", Shower("za_per", "hpn", 1, 30000, 60, 7).hit, .85f, .75f, .97f);
    }
    static void SamT()
    {
        Near("标准 2 拦玄武岩（一条提康德罗加）", Shower("za_tic", "p500", 1, 40000, 40, 5).dead, .8f, .45f, 1); Near("海标枪拦飞鱼", Shower("zb_shf", "exo", 1, 18000, 60, 5).dead, .05f, 0, .22f); Near("海狼拦飞鱼", Shower("zb_brd", "exo", 1, 18000, 60, 5).dead, .6f, .3f, .9f); Near("S-300F 拦鱼叉", Shower("zr_sla", "hpn", 1, 30000, 40, 5, shooter: "za_tic").dead, .8f, .4f, 1);
    }
    // 来得越多漏得越多；通道多的船挡得住四枚
    static void SatT()
    {
        float last = -1; var L = new List<string>(); bool up = true; foreach (int n in new[] { 1, 2, 4, 8, 16 }) { var q = Shower("zb_shf", "exo", n, 18000, n > 4 ? 12 : 24, 4, .3f); L.Add($"{n}枚漏 {q.hit:0.00}"); if (q.hit < last - .12f) up = false; last = q.hit; } Say("42 型挨飞鱼：" + string.Join("，", L)); Ok(up, "来得多反倒漏得少"); L.Clear(); float a = Shower("za_spr", "exo", 1, 18000, 24, 4).hit, b = Shower("za_spr", "exo", 8, 18000, 12, 4, .3f).hit; Say($"两通道加密集阵：一枚漏 {a:0.00}，八枚漏 {b:0.00}"); Ok(b > a + .1f, "饱和不了"); float c = Shower("za_tic", "exo", 4, 22000, 16, 0, .5f).hit; Say($"提康德罗加挨四枚飞鱼漏 {c:0.00}"); Ok(c < .15f, "十六通道该挡得住四枚");
    }
    // 通道：同时在飞的永远不超过通道数，打完都还回来
    static void ChanT()
    {
        SeaParts.Stubs = ""; int most = 0, bad = 0, left = 0; for (uint k = 1; k <= 100; k++) { var b = Clean(Lay("c8", s => s.Seed = k, new At(0, "zr_sla", 0, -90000, 0, 8), new At(1, "zb_shf", 0, 0, 0, 10))); Only(b, b.Sys.Sense, b.Sys.Air, b.Sys.Motion); var sk = Sk(b); sk.Quiet(0, 11); sk.Quiet(1, 12); Step(b, 3); for (int i = 0; i < 8; i++) sk.Toss("p500", 0, 0, 1, new Vector3(60000 + i * 300, 5000, i * 200)); Step(b, 220, q => { int up = 0; foreach (ref var m in q.Msls.Span) if (m.Sam && !m.Dead && m.Ship == 1) up++; most = Math.Max(most, up); if (up > 2) bad++; }); foreach (ref var m in b.Msls.Span) if (m.Sam && !m.Dead) left++; }
        Say($"42 型两个通道，一百盘里同时最多 {most} 枚在飞，打完占着的 {left}"); Ok(bad == 0 && most == 2, "超了通道"); Ok(left == 0, $"打完还有 {left} 枚占着通道");
    }
    // 没有导弹的坏引信：放很多枚没人拦，看空了几成
    static void DudT()
    {
        foreach (var (key, want) in new[] { ("exo", 0f), ("hpn", 0), ("p500", 0), ("styx", 0) }) { var db = SeaDb.Get; if (!db.Msl.TryGetValue(key, out var d)) { Say("没有 " + key); continue; } var q = Shower("zr_kir", key, 1, MathF.Min(.5f * d.Range, 25000), 80, 7, shooter: "za_tic"); Say($"{d.Name} 资料里可靠 {d.Reli:0.00}，没人拦打中 {q.hit:0.00}"); Ok(MathF.Abs(q.hit - d.Reli) < .16f, $"{key} 该中 {d.Reli:0.00}，中了 {q.hit:0.00}"); _ = want; }
    }
    // 整支舰队互相打：每枚反舰弹恰好一个结局；每条船在飞的防空弹不超过通道；弹药一枚不多一枚不少
    static void EndT()
    {
        foreach (var (side, sep, min) in new[] { ("za:c8=za_tic*1+za_spr*2+za_per*2,zr:c8=zr_sla*1+zr_sov*2+zr_kar*2", 32000f, 14f), ("va:c6,vr:c6", 26000, 14), ("zb:c8=zb_shf*3+zb_brd*2,xj:w2=xj_yam*1+xj_kag*4", 26000, 12) })
        {
            SeaParts.Stubs = ""; var b = SeaField.Make(side, null, 5, false, 60, sep); int go = 0, dead = 0, hit = 0, miss = 0, over = 0, sam = 0; var had = b.Ships.Select(s => { int n = 0; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].K is MountK.Rail or MountK.Vls or MountK.Sam) n += s.Mounts[i].Left; return n; }).ToArray(); var shot = new int[b.Ships.Length]; var fate = new Dictionary<int, int>(); var up = new int[b.Ships.Length]; var ch = b.Ships.Select(s => s.T.Sam.Sum(q => Math.Max(1, q.Channels))).ToArray();
            var blown = new HashSet<(int, int)>(); for (int i = 0; i < min * 600 && !b.Over; i++) { b.Step(); foreach (var e in b.Events) { if (e.T == EvT.Magazine) blown.Add((e.A, e.B)); if (e.T == EvT.MslGo) { if (e.A >= 0) shot[e.A]++; if (e.F == 0) { go++; fate[e.B] = 0; } else sam++; } int id = e.T is EvT.MslHit or EvT.MslDead or EvT.MslMiss && !(e.T == EvT.MslHit && e.G > 0) ? e.B : -1; if (id >= 0 && fate.TryGetValue(id, out int q)) { fate[id] = q + 1; if (e.T == EvT.MslHit) hit++; else if (e.T == EvT.MslDead) dead++; else miss++; } } b.Events.Clear(); Array.Clear(up); foreach (ref var m in b.Msls.Span) if (m.Sam && !m.Dead && m.Mount >= 0 && m.Ship >= 0) up[m.Ship]++; for (int j = 0; j < up.Length; j++) if (up[j] > ch[j]) over++; }
            // 没沉的船一枚不差；沉了的船、弹药库炸了的船连弹一起没了，只能要求放掉的不比少掉的多
            int fly = 0; foreach (ref var m in b.Msls.Span) if (!m.Sam && !m.Dead) fly++; int wrong = 0; for (int j = 0; j < shot.Length; j++) { var s = b.Ships[j]; int n = 0; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].K is MountK.Rail or MountK.Vls or MountK.Sam) n += s.Mounts[i].Left; bool gone = s.S is SState.Sinking or SState.Sunk; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].K is MountK.Rail or MountK.Vls or MountK.Sam && blown.Contains((j, s.H.Mounts[i].Mag))) gone = true; if (gone ? had[j] - n < shot[j] : had[j] - n != shot[j]) { wrong++; Say($"    {s.T.Key} {s.Name} 状态 {s.S} 原有 {had[j]} 剩 {n} 放了 {shot[j]}：" + string.Join(" ", Enumerable.Range(0, s.MN).Where(i => s.H.Mounts[i].K is MountK.Rail or MountK.Vls or MountK.Sam).Select(i => $"{s.H.Mounts[i].K}#{i}炮{s.H.Mounts[i].Gun}余{s.Mounts[i].Left}"))); } }
            Say($"{b.Setup.Title}：反舰弹放 {go} 中 {hit} 拦 {dead} 空 {miss} 在飞 {fly}；防空弹 {sam}；{SeaField.Line(b)}"); Ok(go > 0, side + " 没放导弹"); Ok(go == hit + dead + miss + fly, "结局数对不上"); Ok(fate.Values.All(q => q <= 1), "有的弹有两个结局"); Ok(over == 0, $"{over} 次超了通道"); Ok(wrong == 0, $"{wrong} 条船的弹药账不平");
        }
    }
    // 潜艇：要浮起来才能打的，潜着不许打；雷达看贴海的弹看多远，看见以后几秒才开火
    static void RuleT()
    {
        var db = SeaDb.Get; ShipType up = db.Ships.First(q => q.Sub && q.Ssm.Any(k => db.Msl[k.Key].Surf)), under = db.Ships.First(q => q.Sub && q.Ssm.Any(k => !db.Msl[k.Key].Surf)); int Go(ShipType t, float depth) { SeaParts.Stubs = ""; int n = 0; var b = Clean(Lay("c8", null, new At(0, t.Key, 0, 0, 0, 2), new At(1, "zb_lea", 0, 26000, 1.5f, 10))); Only(b, b.Sys.Sense, b.Sys.Air); ref var q = ref b.Of(b.Ships[0].Fac, 1); for (int i = 0; i < 1500; i++) { b.Ships[0].Sub.Depth = depth; b.Ships[0].Plan.Depth = depth; b.Ships[0].Plan.Tgt = 1; b.Step(); foreach (var e in b.Events) if (e.T == EvT.MslGo && e.A == 0) n++; b.Events.Clear(); } return n; }
        int a = Go(up, 0), c = Go(up, 40), d = Go(under, 40); Say($"{up.Name} 浮着放 {a} 枚，潜到 40 米放 {c} 枚；{under.Name} 40 米放 {d} 枚"); Ok(a > 0, "浮着也不放"); Ok(c == 0, "要浮起来才能打的弹在水下放出去了"); Ok(d == 0, "四十米深不该放得出去");
        SeaParts.Stubs = ""; float see = 0, first = 0, t0 = 0; { var b = Clean(Lay("c8", s => s.SwellH = 0, new At(0, "zr_sla", 0, -90000, 0, 8), new At(1, "za_tic", 0, 0, 0, 10))); Only(b, b.Sys.Sense, b.Sys.Air); var sk = Sk(b); sk.Quiet(0, 11); sk.Quiet(1, 8); foreach (var q in b.Ships) q.Plan.Radar = true; Step(b, 3); sk.Toss("hpn", 0, 0, 1, new Vector3(50000, 20, 0)); for (int i = 0; i < 2400 && first == 0; i++) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.MslGo && e.F == 1 && first == 0) first = b.T; b.Events.Clear(); if (see == 0) foreach (ref var m in b.Msls.Span) if (!m.Sam && (m.Seen >> 1 & 1) != 0) { see = MathF.Sqrt(m.P.X * m.P.X + m.P.Z * m.P.Z); t0 = b.T; } } }
        Say($"提康德罗加在 {see / 1000:0.0} 公里外看见二十米高的捕鲸叉，{first - t0:0.0} 秒以后开火"); Ok(see is > 24000 and < 45000, $"看见得 {see:0} 米"); Ok(first - t0 is > 3 and < 16, $"反应 {first - t0:0.0} 秒");
    }
    static void MslList() { foreach (var d in SeaDb.Get.Msls) Say($"{d.Key} {d.Name} 防空{d.Sam} 射程{d.Range:0} 速{d.V:0} 巡{d.Cruise:0} 末{d.End:0} 准{d.Reli:0.00} pk{d.Pk:0.00}/{d.PkLow:0.00} 引导{d.Guide} 头{d.Seek:0} 骗{d.Decoy:0.00} 血{d.Hp:0.0} 弹{d.Ammo}"); }
}
