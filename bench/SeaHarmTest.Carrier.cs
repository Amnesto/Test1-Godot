using System;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHarmTest
{
    // seaharmtest carrier。固定在四种航母都避开舰岛和升降机的位置。
    // 从空中投放表内的真弹，经过数个物理步和船体求交。测试不直接写损伤、火势或停飞时间。
    static void Carrier()
    {
        foreach (var (key, top, floor, inner) in new[]
        {
            ("xb_ill", 76, 0, 76), ("xu_ess", 0, 64, 38),
            ("xj_sho", 0, 0, 105), ("za_nim", 64, 0, 0)
        })
        {
            var t = new Tub(key);
            var d = t.S.H.Fly;
            var p = new Vector3(2, d.Y, 20);
            bool PlateHere() => t.B.Sys.Hulls.Ray(t.S, p + Vector3.UnitY, p - Vector3.UnitY, out var hit) && hit.K == HitK.Deck;
            var rows = new ShipHit[48];
            int n = t.B.Sys.Hulls.Walk(t.S, p + Vector3.UnitY * 4, p - Vector3.UnitY * 40, rows);
            var deck = rows.Take(n).Where(q => q.K == HitK.Deck).ToArray();
            string layers = string.Join(" → ", deck.Select(q => $"{q.Mm:0.0} 毫米@{q.P.Y:0.00} 米"));
            Console.WriteLine($"    {key} 飞行甲板、机库底板、内层甲板 {layers}");
            Ok(deck.Length == 3, $"{key} 应依次穿过三层甲板，实际 {layers}");
            if (deck.Length == 3)
            {
                Near(deck[0].P.Y, d.Y, .1f, $"{key} 飞行甲板高度");
                Ok(deck[0].Comp == t.Of(CompK.Hangar) && deck[1].Comp >= 0 && deck[1].Comp != deck[0].Comp, $"{key} 穿出机库进入下一舱");
                int[] expected = [top, floor, inner];
                for (int i = 0; i < 3; i++)
                {
                    if (expected[i] > 0) Near(deck[i].Mm, expected[i], .1f, $"{key} 第 {i + 1} 层装甲");
                    else Ok(deck[i].Mm is > 0 and < 30, $"{key} 第 {i + 1} 层误用了别层的装甲");
                }
            }

            // 水池中逐步取样，隔离再爆和机群调度，避免把旁边停机起火误认作炸弹自身的效果。
            DropOnDeck(t, p);
            t.Go(.3f);
            var flight = t.S.Dmg.Flight;
            float hole = flight.Open, hurt = t.S.Air.Hurt;
            var marks = t.Ev.Where(e => e.T == EvT.DeckHit && e.G > 0).ToArray();
            float near = flight.Exposure(p), far = flight.Exposure(p - Vector3.UnitZ * 75);
            Console.WriteLine($"    {key} 通用炸弹，破口半径 {hole:0.00} 米，待修 {hurt:P1}，跑道阻断 {flight.Closed}，近远冲击 {near:0.00}/{far:0.00}");
            Ok(t.Ev.Any(e => (e.T is EvT.ShipHole or EvT.HullHit) && e.G > 0 && Vector3.Distance(e.P, p) < .3f), $"{key} 弹道未在指定位置引爆");
            Ok(hurt > 0 && marks.Any(e => e.A == 0 && Vector3.Distance(e.P, p) < .3f), $"{key} 无局部甲板痕迹或无需清理");
            Ok(near is > 0 and <= 1 && far == 0, $"{key} 甲板冲击未按距离衰减");
            if (top > 0)
            {
                Ok(t.Count(EvT.HullHit) > 0 && hole == 0 && !flight.Closed && PlateHere(), $"{key} 装甲拦住时应留下凹痕，不能凭空打穿");
            }
            else
            {
                Ok(hole > 0 && flight.Gap(p.X, p.Z) && flight.Closed, $"{key} 中线破口没有阻断起降");
                Ok(!PlateHere(), $"{key} 破口位置仍有碰撞板");
                Ok(marks.Any(e => MathF.Abs(e.F - hole) < .001f), $"{key} 画面开孔尺寸与模拟不符");
                Ok(t.S.Comps[t.Of(CompK.Hangar)].Hurt > 0, $"{key} 机库里爆炸但机库毫无损伤");
            }

            // 在整仗中跑过航空系统下一轮处理，区分开局的整备等待和遇袭后停飞。
            var live = new Tub(key);
            float busy = live.S.Air.Busy;
            DropOnDeck(live, p, moving: true);
            for (int i = 0; i < 6; i++) live.B.Step();
            Ok(live.S.Air.Busy > busy, $"{key} 中弹后没有增加清障时间");
            var sky = ((SeaSky)live.B.Sys.Air)._dk[0];
            if (top == 0) Ok(!sky.Ok && live.S.Dmg.Flight.Closed, $"{key} 实战中跑道已断仍可放飞");

            var dud = new Tub(key);
            DropOnDeck(dud, p, dud: true);
            dud.Go(.3f);
            Ok(dud.S.Air.Hurt < hurt && !dud.S.Dmg.Flight.Flashed, $"{key} 哑弹和起爆效果一样");
            if (top == 0) Ok(dud.S.Dmg.Flight.Open > 0 && dud.S.Dmg.Flight.Open < hole, $"{key} 哑弹应只留下弹体穿孔");

            var miss = new Tub(key);
            var edge = new Vector3(d.Left(p.Z) + 15, d.Y, p.Z);
            DropOnDeck(miss, edge, burst: true);
            miss.Go(.3f);
            Ok(miss.Ev.Any(e => e.T == EvT.Airburst && Vector3.Distance(miss.S.A.Local(e.P), edge) < .15f), $"{key} 甲板边界外空爆位置不对");
            Ok(miss.S.Air.Hurt == 0 && miss.Count(EvT.DeckHit) == 0, $"{key} 甲板之外同高度空爆也在甲板开洞");

            // 再来一发应从破口直接打到机库底板。
            if (top == 0)
            {
                t.Ev.Clear();
                DropOnDeck(t, p);
                t.Go(.5f);
                var second = t.Ev.FirstOrDefault(e => e.T is EvT.HullHit or EvT.ShipHole);
                Ok(second.G > 0 && MathF.Abs(second.P.Y - t.S.H.Fb) < .1f, $"{key} 第二发未穿过已有破口");
            }
        }
        foreach (var ship in SeaDb.Get.Ships)
            if (ship.Air.Length > 0 && SeaDb.Get.Ship.ContainsKey(ship.Key)) CheckLiftPlate(ship.Key);
        CheckParked();
        RecoverFlight();
    }

    // 翔鹤的舰尾停机位在机库外。弹体穿过悬挑后在板下起爆，冲击应集中在这一端。
    static void CheckParked()
    {
        var t = new Tub("xj_sho");
        var b = t.B;
        var parked = b.Planes.Span.ToArray().Where(c => c.Home == 0 && !c.Dead && c.S == PlaneS.Deck)
            .OrderBy(c => c.DeckP.Z).ThenBy(c => c.DeckP.X).ToArray();
        if (parked.Length == 0) { Ok(false, "xj_sho 没有待命的甲板飞机"); return; }
        var target = parked[0];
        var far = parked.Where(c => Vector3.Distance(c.DeckP, target.DeckP) > 60).ToArray();
        DropOnDeck(t, target.DeckP, moving: true);
        for (int i = 0; i < 10; i++) b.Step();
        Ok(b.Events.Any(e => e.T == EvT.Airburst && e.P.Y < t.S.World(target.DeckP).Y)
            && t.S.Dmg.Flight.Open > .5f && !t.S.Dmg.Flight.Closed, "xj_sho 悬挑下的近爆应撕开侧缘，避开中线");
        Ok(b.Events.Any(e => e.T == EvT.PlaneLost && e.B == target.Id), "xj_sho 爆心停机未受损");
        Ok(far.Length > 0 && far.All(c => b.Planes.Find(c.Id) >= 0), "xj_sho 远端停机被波及");
    }

    // 小一号的炸弹定时在飞行面起爆。总损伤未到阈值，但破口挡住了跑道。
    // 让损管自行灭火、补板，检查恢复后是否真的能再次放飞。
    static void RecoverFlight()
    {
        var live = new Tub("xj_sho");
        var b = live.B;
        var s = live.S;
        var flight = s.Dmg.Flight;
        var sky = ((SeaSky)b.Sys.Air)._dk[0];
        var p = new Vector3(2, s.H.Fly.Y, 20);
        DropOnDeck(live, p, burst: true, moving: true, ammo: "bm_250j");
        for (int i = 0; i < 10; i++) b.Step();
        Ok(b.Events.Any(e => e.T == EvT.Airburst) && flight.Closed && s.Air.Hurt is > 0 and < .55f && !sky.Ok,
            "xj_sho 飞行面近爆的局部破口未能单独阻断跑道");
        var mark = b.Events.FirstOrDefault(e => e.T == EvT.DeckHit && e.G > 0 && e.F > 0);
        Ok(mark.F > 0 && flight.Gap(p.X, p.Z), "xj_sho 局部破口不在预定位置");
        bool patch = false, outFire = false;
        var launches = s.Air.Launch;
        while (b.T < 7200 && s.Here && (!sky.Ok || s.Air.Hurt > 0))
        {
            b.Step();
            foreach (var e in b.Events)
            {
                if (e.T == EvT.FireOut && e.A == s.Id) outFire = true;
                if (e.T == EvT.DeckHit && e.G < 0 && e.A == s.Id && e.C == mark.C && e.P == mark.P) patch = true;
            }
            b.Events.Clear();
        }
        Console.WriteLine($"    xj_sho 经过 {b.T:0} 秒抢修，待修 {s.Air.Hurt:P1}，跑道阻断 {flight.Closed}");
        Ok(s.Air.Launch == launches, "xj_sho 补板之前仍有飞机起飞");
        Ok(s.Here && sky.Ok && !flight.Closed && !flight.Gap(p.X, p.Z) && flight.Open == 0 && s.Air.Hurt == 0, "xj_sho 补板后跑道没有恢复");
        Ok(outFire, "xj_sho 未收到灭火事件");
        Ok(patch, "xj_sho 已修补但未通知画面");
        Ok(b.Sys.Hulls.Ray(s, p + Vector3.UnitY, p - Vector3.UnitY, out var h) && h.K == HitK.Deck, "xj_sho 补板后仍能穿过甲板");
        b.Sys.Air.Wing(new SeaOrder { C = SeaCmd.Launch, Ship = 0, Wing = 0, Arg = 1, Tgt = -1 });
        float until = b.T + 600;
        while (b.T < until && s.Here && s.Air.Launch == launches) { b.Step(); b.Events.Clear(); }
        Ok(s.Air.Launch > launches, "xj_sho 补板后无法恢复放飞");
        Console.WriteLine($"    xj_sho 第 {b.T:0} 秒，补板后起飞 {s.Air.Launch - launches} 架");
    }

    // 固定从各座升降机的正上方向下投射。空平台下降时，头顶不能残留原网格的碰撞面。
    static void CheckLiftPlate(string key)
    {
        var t = new Tub(key);
        var deck = t.S.H.Fly;
        if (deck == null || deck.Lifts.Length == 0) return;
        var lifts = ((SeaSky)t.B.Sys.Air)._dk[0].L;
        Ok(lifts.Length > 0 && lifts.Length == deck.Lifts.Length, $"{key} 升降台数量与船模不符");
        if (lifts.Length != deck.Lifts.Length) return;
        for (int i = 0; i < lifts.Length; i++) lifts[i].St = 4;
        for (int step = 0; step <= 100; step++)
        {
            if (step > 0) t.B.Step();
            if (step is not (0 or 25 or 100)) continue;
            for (int i = 0; i < lifts.Length; i++)
            {
                var q = deck.Lifts[i];
                float down = lifts[i].Y;
                bool moving = step switch { 0 => down == 0, 25 => down > .1f && down < q.Down, _ => MathF.Abs(down - q.Down) < .05f };
                // 只测中心会漏掉甲板以外的舷侧井和井口四角的旧蒙皮。
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
                {
                    var p = new Vector3(q.X + x * .8f * q.HalfX, deck.Y, q.Z + z * .8f * q.HalfZ);
                    bool hit = t.B.Sys.Hulls.Ray(t.S, p + Vector3.UnitY, p - Vector3.UnitY * (q.Down + 1), out var h);
                    Ok(moving && hit && h.K == HitK.Deck && MathF.Abs(h.P.Y - deck.Y + down) < .05f,
                        $"{key} 升降机 {i + 1} 第 {step} 步 ({x},{z}) 平台高 {deck.Y - down:0.00}，射线撞到 {h.K}@{h.P.Y:0.00}");
                }
            }
        }
    }

    static void DropOnDeck(Tub t, Vector3 at, bool dud = false, bool burst = false, bool moving = false, string ammo = "bm_gb1000")
    {
        const float down = 140, time = .25f;
        if (!moving) t.S.Vel = default; // 水池没有运行航行系统，船位固定，撞击速度也按静止船算。
        var a = t.B.Db.AmmoBy[ammo];
        var p = t.S.World(at + Vector3.UnitY * (down * time + .5f * C.Grav * time * time));
        t.B.Shots.Add(new SeaShot
        {
            P = p, P0 = p, V = t.S.A.Rot(-Vector3.UnitY * down) + t.S.Vel,
            Ammo = (short)a.Id, Ship = -1, Tgt = 0, Plane = -1, Fac = 255, Mount = -1, Arm = Weap.Bomb,
            N = 1, Dud = dud, Fuse = burst ? time : 0
        });
    }
}
