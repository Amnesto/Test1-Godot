using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 木船的船板、肋骨和船身受力
public static partial class SeaHarmTest
{
    // 一发接一发随机打在船侧，记下第几发以后船就不行了（救不回来、人剩不到四成、船况不到三成）；打满 most 发还行的记 most + 1
    static (float hits, float sunk, float broke, float men, float hull) Batter(string ship, string ammo, int most, int runs, float gap = 4, float hs = .8f, Action<int, Tub> each = null)
    {
        var t = new Tub(ship, hs) { Log = false }; var q = SeaDb.Get.AmmoBy[ammo]; var L = new List<float>(); float sunk = 0, broke = 0, men = 0, hull = 0; for (int i = 0; i < runs; i++)
        {
            t.New(); var s = t.S; var H = s.H; var r = new Rand(7777, i, 0, Use.SeaHarm, 0); int k = 0; bool Out() => s.S != SState.Ok || s.Men.Fit < .4f * s.Men.All || t.D.Condition(s).All < .3f; for (; k < most && !Out(); k++) { float z = r.R(-.42f, .42f) * H.L, y = r.R(-.2f, H.DeckY(z) - .05f); t.Shoot(q, r.R(80, 300), new Vector3(H.HalfAt(z, y) * .9f, y, z), C.PI / 2 + r.R(-.35f, .35f)); t.Go(gap); each?.Invoke(k + 1, t); }
            L.Add(Out() ? k : most + 1); t.Go(900); if (s.S is SState.Sinking or SState.Sunk) sunk++; if (s.F.Broken) broke++; men += 1 - s.Men.Fit / (float)s.Men.All; hull += t.D.Condition(s).Hull;
        }
        return (Med(L), sunk / runs, broke / runs, men / runs, hull / runs);
    }
    // seaharmtest volley ship=my_pen ammo=sb24_ball most=40 n=12 [see=1]
    static void Volley(string[] a)
    {
        foreach (string k in SeaField.Arg(a, "ship", "my_pen,eg_big,nv_big,gk_tri").Split(',')) { bool see = SeaField.Num(a, "see", 0) > 0; int most = (int)SeaField.Num(a, "most", 40), n = (int)SeaField.Num(a, "n", 12); var q = Batter(k, SeaField.Arg(a, "ammo", "sb24_ball"), most, n, SeaField.Num(a, "gap", 4), SeaField.Num(a, "hs", .8f), see ? (i, t) => { if (i % (int)SeaField.Num(a, "step", 5) == 0) Console.WriteLine($"      {i} 发 剩 {t.S.Dmg.Shell?.Worst:0.00} 断 {t.S.Dmg.Shell?.Breaks} 洞 {t.S.Tally.Holes:0.00} 平方米 {t.Line}"); } : null); Console.WriteLine($"    {k,-8} {SeaDb.Get.Ship[k].Name}：中位 {q.hits} 发不行了，沉 {q.sunk * 100:0}% 断 {q.broke * 100:0}% 倒下 {q.men * 100:0}% 船壳剩 {q.hull * 100:0}%"); }
    }
    // ---- 木船结构：自动跑的一组 ----
    static void Woods()
    {
        PlankMarks();
        SideGuns();
        HeavyShot();
        MixedTurret();
        HullLoads();
        Swamped();
        // 74 炮舰的 24 磅弹打青铜、铁器时代的桨船：几发到十几发就完，不会挨了还完好
        foreach (var (k, m) in new[] { ("my_pen", 15), ("eg_big", 30), ("nv_big", 50) }) { var q = Batter(k, "sb24_ball", 60, 9, 15); Console.WriteLine($"    {SeaDb.Get.Ship[k].Name} 挨 24 磅弹：中位第 {q.hits} 发不行了，打倒 {q.men * 100:0}%，断开 {q.broke * 100:0}%"); Ok(q.hits >= 3 && q.hits <= m, $"{k} 第 {q.hits} 发才不行（要在 3 到 {m} 发之间）"); }
        { var t = new Tub("my_pen", .8f); t.Shoot(SeaDb.Get.AmmoBy["sb24_ball"], 150, new Vector3(0, .3f, 0)); t.Go(2); var L = t.Ev.Where(e => e.T == EvT.Planks).ToArray(); float cond = t.D.Condition(t.S).Hull; Ok(L.Length == 2, $"穿过去应当打裂两舷的板，报了 {L.Length} 处"); Ok(L.All(e => e.F is > .4f and < 3 && e.G is > .1f and < .6f), "裂口的长、高不对：" + string.Join(" ", L.Select(e => $"{e.F:0.00}×{e.G:0.00}"))); Ok(cond < .995f, $"挨了一发 24 磅弹，船壳还算完好 {cond:0.000}"); Ok(t.S.Tally.Holes > .06f, $"洞太小 {t.S.Tally.Holes:0.000}"); }
        // 桨手肩膀高的地方飞过去：碰不到船板，碰得到人；再高就谁也碰不着
        { var t = new Tub("my_pen") { Log = false }; float Down(float up) { int n = 0; for (int i = 0; i < 60; i++) { t.New(); int was = t.S.Men.Fit; t.Shoot(SeaDb.Get.AmmoBy["sb24_ball"], 100, new Vector3(0, t.S.H.DeckY(0) + up, 0)); t.Go(1); n += was - t.S.Men.Fit; } return n / 60f; } float lo = Down(.2f), hi = Down(1.6f); Ok(lo is > .4f and < 4, $"贴着船舷上沿飞过，平均打倒 {lo:0.00} 人"); Ok(hi < .05f, $"高出船舷一米六，打倒 {hi:0.00} 人"); }
        // 橡木战列舰照旧：四十发圆弹打不断它，骨架也没伤到哪去
        { var q = Batter("b74", "sb24_ball", 40, 2, 2); Console.WriteLine($"    三级舰挨四十发 24 磅弹：断开 {q.broke * 100:0}%，船壳剩 {q.hull * 100:0}%"); Ok(q.broke == 0 && q.hull > .85f, $"橡木战列舰不该这样就散：断 {q.broke:0.0} 船壳 {q.hull:0.00}"); }
        // 撞
        { var a = Rammed("gk_tri", "gk_tri", 2); Ok(a.hole <= 0 && a.end == SState.Ok, "两节轻碰不该破"); a = Rammed("gk_tri", "gk_tri", 9); Ok(a.hole is > .4f and < 2.5f && a.ribs > 0 && a.end == SState.Sinking && a.sec < 300, $"九节撞进去：破口 {a.hole:0.00}，断肋骨 {a.ribs}，{a.end}"); Ok(!a.broke, "撞角只捅一个洞，不该把船切断"); a = Rammed("xd_z", "gk_tri", 30); Ok(a.broke, "三十节的驱逐舰应当把三列桨船拦腰切断"); a = Rammed("gk_tri", "b74", 9); Ok(!a.broke && a.end == SState.Ok, "三列桨船撞不垮战列舰"); }
        // 每型木船造好时都撑得住自己
        foreach (var ty in SeaDb.Get.Ship.Values.Where(Wooden))
        {
            var b = new Tub(ty.Key).S.Dmg.Shell?.K;
            Ok(b != null && b.Safe.All(q => q >= 1.6f && float.IsFinite(q)) && b.W.All(float.IsFinite)
                && b.X.All(float.IsFinite) && b.Y.All(float.IsFinite) && float.IsFinite(b.BendKpa) && b.BendKpa > 0, $"{ty.Key} 的船壳账不对");
        }
    }
    static bool Wooden(ShipType t) => t.Hull is Hull0.Wood or Hull0.Reed && !t.Fixed && t.Eras.Length > 0 && t.Nats.Length > 0;

    static void PlankMarks()
    {
        var db = SeaDb.Get;
        Ev[] Hit(string ship, string ammo, float range, float y)
        {
            var t = new Tub(ship).New();
            t.Shoot(db.AmmoBy[ammo], range, new Vector3(0, y, 0));
            t.Step();
            var marks = t.Ev.Where(e => e.T == EvT.Planks).ToArray();
            Ok(marks.All(e => e.PlankKind != PlankKind.None && e.PlankArea > 0 && float.IsFinite(e.PlankArea)
                && float.IsFinite(e.P.LengthSquared()) && e.C >= 0 && e.F > 0 && e.G > 0), $"{ship} {ammo} 断板记录的尺寸、位置或类型不对");
            Near(marks.Sum(e => e.PlankArea), t.S.Tally.Holes, .0001f, $"{ship} {ammo} 各个独立孔口的面积之和");
            Console.WriteLine($"    {ship} {ammo} " + string.Join("，", marks.Select(e =>
                $"{e.PlankKind} 裂损 {e.F:0.00}×{e.G:0.00} 米，敞口 {e.PlankArea:0.000} 平方米")));
            return marks;
        }
        var shot = Hit("qb_hon", "B12_ap", 400, 1);
        Ok(shot.Length == 2 && shot.All(e => e.PlankKind == PlankKind.Shot && e.PlankArea < .7f * e.F * e.G),
            "红单船顺纹裂损两端仍有木料，不应整条挖空");
        var ball = Hit("qb_hon", "s68_ball", 500, 1);
        var common = Hit("qb_hon", "s68_hol", 500, 1);
        Ok(ball.Length == 2 && ball.All(e => e.PlankKind == PlankKind.Shot)
            && common.Any(e => e.PlankKind == PlankKind.Blast)
            && common.Sum(e => e.PlankArea) > ball.Sum(e => e.PlankArea),
            "同距同一段木板，实心弹贯穿两舷，碰炸弹应在飞出船体前起爆");
        var blast = Hit("qb_hon", "a110_rsh", 400, 1.9f);
        Ok(blast.Length == 2 && blast[0].PlankKind == PlankKind.Shot && blast[1].PlankKind == PlankKind.Blast
            && blast[1].PlankArea < blast[1].F * blast[1].G, "榴弹穿孔和爆炸脱板应分开记录，掀开的板只占包围框的一部分");
        var cave = Hit("my_pen", "B15_ap", 150, .3f);
        int i = Array.FindIndex(cave, e => e.PlankKind == PlankKind.Cave);
        Ok(i > 0 && cave[i - 1].PlankKind == PlankKind.Shot && cave[i - 1].P.X * cave[i].P.X > 0
            && Vector3.DistanceSquared(cave[i - 1].P, cave[i].P) > .001f
            && cave[i - 1].F > cave[i].F && cave[i - 1].G < cave[i].G,
            "弹孔和连带脱板各有自己的中心，不能拼成又长又高的单个大口");

        // 同一条轨迹抽样多颗弹时，统计仍算整束，入舷及出舷各自只画一个单发孔。
        var t = new Tub("qb_hon");
        var ammo = db.AmmoBy["a110_bolt"];
        float Mark(int n, bool exit)
        {
            var s = t.New().S;
            float d = ammo.Dc, area = C.PI * .25f * d * d * (exit ? .5f : .25f);
            ref var h = ref t.Hurt(HarmK.Hole, area * n, 51700, 309);
            h.Ammo = (short)ammo.Id; h.D = d; h.Comp = (short)t.At(0);
            h.P = new Vector3((exit ? -1 : 1) * s.H.HalfAt(0, 1), 1, 0);
            h.V = -Vector3.UnitX;
            if (exit) h.Flag = HarmF.Exit;
            t.Step();
            return t.Ev.FirstOrDefault(e => e.PlankKind == PlankKind.Shot).PlankArea;
        }
        foreach (bool exit in new[] { false, true })
        {
            float one = Mark(1, exit), bundle = Mark(6, exit);
            Ok(one > 0 && t.S.Tally.Holes > one, "弹束的总进水面积应大于单发");
            Near(bundle, one, 1e-5f, "弹束的单处可见敞口");
        }
        t.New();
        t.Open(t.At(0), 1.25f, .5f);
        t.Step();
        var smash = t.Ev.FirstOrDefault(e => e.PlankKind == PlankKind.Smash);
        Near(smash.PlankArea, 1.25f, 1e-5f, "撞击的开口面积应扣除两端只裂未断的木料");
    }

    // 同一条船，两舷受到集中或分散的穿击。用弹丸实际落点，不预先修改船板。
    static void HullLoads()
    {
        var db = SeaDb.Get;
        Tub Hit(string ship, string ammo, float range, params (float y, float z)[] aim)
        {
            var t = new Tub(ship, .8f);
            foreach (var (y, z) in aim) t.Shoot(db.AmmoBy[ammo], range, new Vector3(0, y, z));
            t.Go(2, s => s.F.Broken);
            return t;
        }
        static float Left(Tub t) => t.S.Dmg.Shell.Worst;
        var one = Hit("qb_kua", "s68_ball", 400, (.25f, 0));
        var near = Hit("qb_kua", "s68_ball", 400, (.12f, 0), (.56f, .17f), (.93f, -.13f));
        var far = Hit("qb_kua", "s68_ball", 400, (.12f, -4), (.56f, 0), (.93f, 4));
        var oak = Hit("b74", "s68_ball", 400, (.12f, 0), (.56f, .17f), (.93f, -.13f));
        Console.WriteLine($"    勇士级 68 磅实心弹，快蟹最弱截面单发 {Left(one):P1}、同段三发 {Left(near):P1}、分散三发 {Left(far):P1}，三级舰同段三发 {Left(oak):P1}");
        Ok(!one.S.F.Broken && Left(one) < 1, "单个穿孔应削弱快蟹，仍能承载");
        Ok(Left(near) < Left(far) && Left(near) < Left(one), "近邻两舷连续断板后的承载应低于分散命中");
        Ok(!oak.S.F.Broken && Left(oak) > Left(near), "厚板舰挨同样的三发弹不能跟轻船一样脆");
        var repeat = new Tub("qb_kua");
        void FireAgain(float z)
        {
            repeat.Shoot(db.AmmoBy["s68_ball"], 400, new Vector3(0, .25f, z));
            repeat.Step();
        }
        FireAgain(0);
        float area = repeat.S.Tally.Holes;
        repeat.Ev.Clear();
        FireAgain(0);
        Ok(area > 0 && repeat.Count(EvT.Planks) == 0 && repeat.S.Tally.Holes == area, "第二发穿过原有的两个敞口不应重新撕板");
        FireAgain(.6f);
        Ok(repeat.Count(EvT.Planks) > 0 && repeat.S.Tally.Holes > area, "沿裂纹偏出原洞仍会打到木料");
        var over = Hit("eg_lio", "B15_ap", 5500, (.35f, 0));
        var he = Hit("my_pen", "B15_he", 2000, (.3f, 0));
        Console.WriteLine($"    一战 15 寸穿甲弹，狮头战船剩 {Left(over):P1}；榴弹在五十桨船舱内爆炸，当步断 {he.S.Dmg.Shell.Breaks} 处");
        Ok(over.S.F.Broken && over.Count(EvT.Planks) >= 2 && over.B.Shots.N > 0, "重弹横贯无肋骨薄壳，受冲击的接缝应撕开，炮弹仍带余速飞出");
        Ok(he.Count(EvT.Breakup) == 1 && he.Count(EvT.Split) >= 1 && he.S.Dmg.Shell.Breaks <= 3,
            "舱内重爆将一整段撕开时应在同一损伤步形成多个断口");
        // 在舷外爆炸，跨过水线的长口子不应只从几何中心所在的一舱进水。
        var side = new Tub("my_pen");
        ref var blast = ref side.Hurt(HarmK.Blast, db.BurstOf(db.AmmoBy["B15_he"].Burst).W);
        blast.Flag = HarmF.Outside;
        blast.P = new Vector3(side.S.H.HalfAt(6, 0), 0, 6);
        blast.V = .4f * Vector3.UnitX;
        blast.C = blast.V.Length();
        side.Step();
        var leaks = side.S.Dmg.L;
        int wet = Enumerable.Range(0, side.S.CN).Count(i => leaks.Skip(i * SeaDmg.PerComp).Take(SeaDmg.PerComp).Any(q => q.Y < 0 && q.A > 0));
        Ok(wet >= 2 && leaks.Any(q => q.A > 0 && q.Y > 0) && leaks.All(q => q.A <= 0 || q.X > 0),
            $"单侧跨舱破口应有水上、水下部分且不伤对舷，实际水下破舱 {wet} 个");
        Near(leaks.Sum(q => q.A), side.S.Tally.Holes, .01f, "按舱分摊前后的总破口面积");
    }

    static void Swamped()
    {
        foreach (string ship in new[] { "qb_kua", "qb_hon", "my_pen" })
        {
            var t = new Tub(ship);
            foreach (float fill in new[] { .4f, 1f })
            {
                var s = t.New().S;
                for (int i = 0; i < s.CN; i++) s.Comps[i].Water = fill * SeaDamage.Cap(s.H.Comps[i]);
                s.Dmg.Live = true;
                t.Go(180);
                if (fill < 1) Ok(s.S == SState.Ok, $"{s.T.Name} 部分进水还有干舷时应能航行，{t.Line}");
                else
                {
                    Console.WriteLine($"    {s.T.Name} 各舱灌满三分钟后 {s.S}，进水 {s.F.Flood:0}/{s.Dmg.Spare:0} 吨，干舷 {s.F.Free:0.00} 米");
                    Ok(!s.Fights && s.S is SState.Sinking or SState.Sunk && t.Count(EvT.Sinking) == 1, $"{s.T.Name} 满水没了干舷不能继续战斗");
                    if (s.Dmg.Afloat) Ok(s.S == SState.Sinking && s.F.Sink == 0, $"{s.T.Name} 人弃船后木壳仍应漂浮");
                }
            }
        }
    }

    // 同一座炮塔，两门口径不同的炮。用真实开火过程验证各自装填和弹药，不要求打中。
    static void MixedTurret()
    {
        var b = new SeaBattle(SeaSkirmish.Build(SeaField.Opt("us:in=us_mon*1,my:bz=my_pen*1", null, 2, 120, 400)), true);
        var ship = b.Ships[0];
        var h = ship.H;
        int i = Array.FindIndex(h.Mounts, m => m.Mate == 1);
        Ok(i >= 0 && i + 1 < h.Mounts.Length, "同塔 11 寸炮没有装上");
        if (i < 0 || i + 1 >= h.Mounts.Length) return;
        var d = h.Mounts[i]; var other = h.Mounts[i + 1];
        Ok(other.Mate == -1 && d.Group >= 0 && other.Group < 0 && d.P == other.P && d.Mag == other.Mag, "共塔应有一层碰撞和同一处供弹");
        Ok(MathF.Abs(Vector3.Distance(h.Muzzle(i, 1, 0), h.Muzzle(i + 1, 1, 0)) - 1.90f) < .03f, "两管的开火位置应和模型炮口一致");
        int rounds = ship.Mounts[i].Left, rounds2 = ship.Mounts[i + 1].Left;
        bool shared = true, fired = false, fired2 = false;
        for (int tick = 0; tick < 300 * SeaC.HZ && !b.Over; tick++)
        {
            b.Step();
            if (ship.Mounts[i].Tgt >= 0 && ship.Mounts[i + 1].Tgt >= 0)
                shared &= ship.Mounts[i].Yaw == ship.Mounts[i + 1].Yaw && ship.Mounts[i].Tgt == ship.Mounts[i + 1].Tgt;
            foreach (var e in b.Events)
            {
                if (e.T != EvT.Gun || e.A != ship.Id) continue;
                if (e.B == i) fired |= b.Db.Guns[d.Gun].Shells.Contains((short)e.C);
                if (e.B == i + 1) fired2 |= b.Db.Guns[other.Gun].Shells.Contains((short)e.C);
            }
            b.Events.Clear();
            if (fired && fired2) break;
        }
        Ok(shared && fired && fired2, "共塔两管应该一起转向，各按自己的口径开火");
        Ok(ship.Mounts[i].Left == rounds - 1 && ship.Mounts[i + 1].Left == rounds2 - 1, "两管各耗一发弹药");
        var t = new Tub("us_mon");
        t.Hurt(HarmK.Mount, 0, 1, 0, Weap.Fire).Idx = (short)i;
        t.Step();
        Ok(t.S.Mounts[i].S == MState.Gone && t.S.Mounts[i + 1].S == MState.Gone && t.Count(EvT.MountOut) == 1, "同塔两管随炮塔一起炸飞，只报一次");
    }
    // 用弹道试验池排除瞄准误差，不能把炮弹飞走时还带着的动能记到船上。
    static void HeavyShot()
    {
        var db = SeaDb.Get;
        (Tub t, float left) Across(string ship, string ammo, float y, float z = 0)
        {
            var t = new Tub(ship, .8f);
            t.Shoot(db.AmmoBy[ammo], 150, new Vector3(0, y, z));
            t.Step();
            if (ship == "my_pen" && ammo == "d15_ball" && y < 1)
            {
                Ok(t.B.Shots.N == 1 && t.B.Shots.A[0].V.Length() is > 300 and < 325, "重弹穿透两舷后应继续飞行并损失一部分能量");
                Ok(t.Ev.Count(e => e.PlankKind == PlankKind.Shot) == 2, "横穿两舷应各有一个撕裂口");
            }
            t.Go(2);
            return (t, t.S.Dmg.Shell.Worst);
        }
        var heavy = Across("my_pen", "d15_ball", .3f);
        var mid = Across("my_pen", "d11_ball", .3f);
        var light = Across("my_pen", "sb24_ball", .3f);
        var oak = Across("b74", "d15_ball", 1);
        var miss = Across("my_pen", "d15_ball", 5, 5);
        Console.WriteLine($"    正横穿舷，五十桨船最弱截面剩 24 磅 {light.left:P1}、11 寸 {mid.left:P1}、15 寸 {heavy.left:P1}，三级舰挨 15 寸剩 {oak.left:P1}");
        Ok(heavy.t.S.F.Broken && heavy.t.Count(EvT.Breakup) == 1 && MathF.Abs(heavy.t.S.F.Break) < .08f, "15 寸实心弹横穿五十桨船中部肋骨，断口应在命中段");
        Ok(mid.left < light.left && !light.t.S.F.Broken, "较轻的实心弹不能都把船切断");
        Ok(oak.left > .8f && !oak.t.S.F.Broken, "一发重弹不该切断厚板战列舰");
        Ok(!miss.t.S.Dmg.Shell.Any, "飞过船舷上方的炮弹不应伤及船板");
        var t = new Tub("my_pen", .8f);
        var shell = db.AmmoBy["d15_hol"];
        ref var blast = ref t.Hurt(HarmK.Blast, db.BurstOf(shell.Burst).W);
        blast.Comp = (short)t.At(0); blast.P = new Vector3(0, .25f, 0); blast.Ammo = (short)shell.Id;
        t.Go(2);
        Ok(t.Count(EvT.Planks) >= 2 && t.S.Dmg.Shell.Rib.Sum() > 0, "在小船正中爆炸要掀开两舷的船板并损伤肋骨");
        Ok(t.S.Dmg.Shell.Cut[Planking.Of(0, 0, 0)] == 0, "船中爆炸不该震碎整条船");
    }
    // 甲以 kt 节撞乙，乙后来怎么样：seaharmtest ram pair=gk_tri/gk_tri,xd_z/gk_tri kt=8 at=0 ang=90
    static (float hole, float left, bool broke, float sec, SState end, int ribs) Rammed(string a, string b, float kt, float at = 0, float ang = 90, bool say = true)
    {
        var L = SeaMoveTest.RamHarm(a, b, kt, at, ang); var t = new Tub(b, .8f); foreach (var h in L) { ref var q = ref t.B.Main.Hurt(0, h.K, h.Arm, -1, 255, h.A, h.B, h.C); q.Comp = h.Comp; q.Idx = h.Idx; q.P = h.P; q.V = h.V; q.Flag = h.Flag; q.D = h.D; q.To = h.To; } t.Go(5); float hole = t.S.Tally.Holes, left = t.S.Dmg.Shell?.Worst ?? 1; bool broke = t.S.F.Broken; int ribs = t.Ev.Where(e => e.T == EvT.Planks).Sum(e => e.C); float sec = 5 + t.Go(1800, s => s.S == SState.Sinking); var end = t.S.S;
        if (say) Console.WriteLine($"    {SeaDb.Get.Ship[a].Name} {kt:0.#} 节 {ang:0}° 撞 {SeaDb.Get.Ship[b].Name}：破口 {hole:0.00} 平方米，断肋骨 {ribs}，骨架剩 {left:0.00}{(broke ? "，断开" : "")}，{(end == SState.Ok ? $"半小时后进水 {t.S.F.Flood:0}/{t.S.Mass0:0} 吨还浮着" : $"{sec:0} 秒灌满")}"); return (hole, left, broke, sec, end, ribs);
    }
    static void Rams(string[] a) { foreach (string p in SeaField.Arg(a, "pair", "gk_tri/gk_tri,xd_z/gk_tri").Split(',')) foreach (string k in SeaField.Arg(a, "kt", "2,5,8,10").Split(',')) Rammed(p.Split('/')[0], p.Split('/')[1], float.Parse(k, System.Globalization.CultureInfo.InvariantCulture), SeaField.Num(a, "at", 0), SeaField.Num(a, "ang", 90)); }
    // 打一仗，看每条船坏成什么样：seaharmtest raid side=gb:nap=b74*1,my:bz=my_pen*3 min=15 sep=700 seed=2
    static void Raid(string[] a)
    {
        var o = SeaField.Opt(SeaField.Arg(a, "side", "gb:nap=b74*1,my:bz=my_pen*3"), null, (uint)SeaField.Num(a, "seed", 2), 120, SeaField.Num(a, "sep", 700)); var b = new SeaBattle(SeaSkirmish.Build(o), true); var n = new Dictionary<(int, EvT), int>(); var y = new Dictionary<int, List<float>>(); int every = (int)(SeaField.Num(a, "every", 120) * SeaC.HZ); for (int i = 1; i <= SeaField.Num(a, "min", 15) * 60 * SeaC.HZ && !b.Over; i++)
        {
            b.Step(); foreach (var e in b.Events) if (e.T is EvT.ShipHole or EvT.Planks or EvT.OarShear or EvT.Breakup or EvT.Split or EvT.Sinking or EvT.Sunk or EvT.Strike or EvT.Taken or EvT.Ram or EvT.HullHit) { int k = e.T == EvT.Ram ? e.B : e.A; n[(k, e.T)] = n.GetValueOrDefault((k, e.T)) + 1; if (e.T == EvT.ShipHole) { if (!y.TryGetValue(k, out var l)) y[k] = l = []; l.Add(e.P.Y); } } b.Events.Clear();
            if (i % every == 0 || b.Over) { Console.WriteLine($"  {b.T:0} 秒 风 {b.Wind.Length():0.0} 浪 {b.Env.Waves.Hs:0.0}"); foreach (var s in b.Ships) { float near = 9e9f; foreach (var q in b.Ships) if (q.Fac != s.Fac && q.Here) near = MathF.Min(near, Vector3.Distance(q.A.O, s.A.O)); Console.WriteLine($"    {s.Id} {s.Name,-8} {s.S} 敌 {near:0} 米 航速 {s.Vel.Length():0.0} 人 {s.Men.Fit}/{s.Men.All} 水 {s.F.Flood:0}/{s.Mass0:0} 吨 干舷 {s.F.Free:0.0} 骨架剩 {s.Dmg.Shell?.Worst ?? 1:0.00} 洞 {s.Tally.Holes:0.00} 况 {b.Sys.Harm.Condition(s).All:0.00} 士气 {s.Men.Heart:0.00} 令 {s.Plan.Act} 射 {s.Tally.Shots} 中 {s.Tally.Hits} | {string.Join(" ", n.Where(q => q.Key.Item1 == s.Id).Select(q => $"{q.Key.Item2} {q.Value}"))}"); } }
        }
        foreach (var (k, l) in y) { l.Sort(); Console.WriteLine($"    {k} 洞的高度：" + string.Join(" ", l.Select(q => q.ToString("0.0")).Take(60))); } if (b.Over) Console.WriteLine("  " + b.Why);
    }
    // seaharmtest timber ship=my_pen：板厚、肋骨、能扛几倍设计浪、切断要多少能量
    static void Timbers(string[] a)
    {
        var keys = SeaField.Arg(a, "ship", "") is { Length: > 0 } one ? one.Split(',') : SeaDb.Get.Ship.Values.Where(Wooden).Select(t => t.Key).ToArray(); foreach (string k in keys) { var h = new Tub(k).S.H; var b = Timber.Of(h); int m = b.N / 2; Console.WriteLine($"    {k,-8} {h.T.Name} {h.T.Fam} 长 {h.L:0} 板 {b.T * 1000:0} 毫米 肋骨 {b.Wf * 1000:0}/{b.Sf * 1000:0} 站 {b.N}×{b.Dz:0.00} 板宽 {b.W[m]:0.00} 抗弯 {b.M0[m]:0.000} 立方米 能扛 {b.Safe.Skip(b.N / 5).Take(b.N * 3 / 5).Min():0.0} 倍 切断 {b.Sever / 1e6f:0.0} 兆焦；干舷 {h.Fb:0.00} 船舷 {h.DeckY(0):0.00} 顶 {SeaStab.Of(h).Roof(0):0.00} 桨手 {h.T.Rowers} 陆战 {h.T.Marines} 共 {h.T.Crew} 桨 {h.OarP.Length} 高 {string.Join(" ", h.OarP.GroupBy(q => MathF.Round(q.P.Y, 1)).OrderBy(q => q.Key).Select(q => $"{q.Key:0.0}×{q.Count()}"))}"); }
    }
}
