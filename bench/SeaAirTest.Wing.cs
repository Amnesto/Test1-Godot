using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaAirTest
{
    // seaairtest wing [all]。空甲板一架架调上来，按玩家的放飞命令去攻击已知目标。
    static void WingT()
    {
        Rally("w2", "xj_sho", "xu_yor", 9, 32000);
        Rally("c8", "za_nim", "zr_kie", 6, 48000);
        Rally("m0", "ua_nim", "ur_sla", 6, 48000);
        Rally("m0", "ur_kuz", "ua_bur", 4, 48000);
        Rally("m0", "ub_ark", "uc_052c", 4, 48000);
        Rally("m2", "ya_frd", "yc_055", 6, 60000);
        Rally("m2", "yc_002", "ya_b3", 6, 60000);
        Rally("m2", "yb_qe", "yr_22350", 4, 60000);
        Patrol(false);
        Patrol(true);
    }

    // 用同一时刻的机体坐标量距离。w.P 是上一步出发点，w.Up 又包含返航的飞机。
    sealed class WingTrack
    {
        public readonly HashSet<int> Airborne = [];
        public float First = -1, Last = -1, Go = -1, Gap, AtGo, Waiting, Worst;
        public int Up, Cruise, Ready;
        public bool Strike;
        float _low = float.PositiveInfinity, _lowAt;
        int _lowId;
        PlaneS _lowMode;
        public void Sample(SeaBattle b, SeaSky.SkyWing w, bool formation = true)
        {
            int lead = -1;
            Up = Cruise = 0; Strike = false; Gap = 0;
            for (int i = 0; i < b.Planes.N; i++)
            {
                ref readonly var c = ref b.Planes.A[i];
                if (c.Dead || c.Wing != w.Id || c.S is PlaneS.Deck or PlaneS.Taxi or PlaneS.Fall) continue;
                if (c.S == PlaneS.Climb && Airborne.Add(c.Id))
                {
                    if (First < 0) First = b.T;
                    Last = b.T;
                }
                if (c.S == PlaneS.Attack) Strike = true;
                float clearance = c.P.Y - b.WaterY(c.P.X, c.P.Z);
                if (_loud && _low > 0 && clearance <= 0)
                    Say($"{b.T:0.0} 秒 {c.Id} 号机 {c.S} 第 {c.T:0.0} 秒穿过海面，速度 {c.V.Length():0.0} 米/秒，垂速 {c.V.Y:0.0} 米/秒");
                if (clearance < _low) { _low = clearance; _lowAt = b.T; _lowMode = c.S; _lowId = c.Id; }
                if (c.S is not (PlaneS.Climb or PlaneS.Cruise or PlaneS.Attack)) continue;
                Up++;
                if (c.S == PlaneS.Cruise) Cruise++;
                if (c.Lead) lead = i;
            }
            if (!formation || lead < 0) return;
            var p = b.Planes.A[lead].P;
            foreach (ref readonly var c in b.Planes.Span)
                if (!c.Dead && c.Wing == w.Id && c.S is PlaneS.Climb or PlaneS.Cruise or PlaneS.Attack)
                    Gap = MathF.Max(Gap, (c.P - p).Length());
            var home = b.Ships[w.Home];
            float homeDist = SeaM.Dist(home.P.X, home.P.Z, p.X, p.Z);
            if (!w.Go) Waiting = MathF.Max(Waiting, homeDist);
            if (w.Go && Go < 0) { Go = b.T; Ready = Cruise; AtGo = Gap; }
            if (Go >= 0) Worst = MathF.Max(Worst, Gap);
            if (_loud && (b.Tick % (30 * SeaC.HZ) == 0 || b.T == Go || Strike))
                Say($"{home.T.Key} {b.T:0.0} 秒，升空 {Up}，巡航 {Cruise}，出发 {w.Go}，领机距舰 {homeDist:0} 米，最远僚机 {Gap:0} 米，高 {p.Y:0} 米");
        }

        public void Report(string name)
        {
            Say($"{name} 首末离舰 {First:0.0}～{Last:0.0} 秒，等待最远 {Waiting:0} 米，{Go:0.0} 秒出发时巡航 {Ready} 架，离领机最远 {AtGo:0} 米，航路最大 {Worst:0} 米，最低离海 {_low:0.0} 米");
            Ok(float.IsFinite(_low) && _low > 0, $"{name} {_lowAt:0.0} 秒 {_lowId} 号机 {_lowMode} 离海高度 {_low:0.0} 米");
        }
    }

    static void Rally(string era, string cv, string target, byte count, float range)
    {
        SeaParts.Stubs = "";
        var b = Clean(Lay(era, null, new At(0, cv, 0, -range / 2, 0, 12), new At(1, target, 0, range / 2)));
        // 航母在顶风航行。保留飞机、甲板和侦察的实际运动，靶舰不还击、不中途沉没。
        Only(b, b.Sys.Sense, b.Sys.Air, b.Sys.Motion);
        var sk = Sk(b);
        sk.Quiet(0, 11); sk.Quiet(1, 11);
        var home = b.Ships[0]; var goal = b.Ships[1];
        home.Plan.Act = Act.Launch; home.Plan.Dir = 0; home.Plan.Speed = 12;
        goal.Plan.Act = Act.Hold;
        ref var contact = ref b.Of(b.TeamOf(home), goal.Id);
        contact.At = b.Tick; contact.Known = 3; contact.X = goal.P.X; contact.Z = goal.P.Z;
        sk.Wing(new SeaOrder { C = SeaCmd.Launch, Ship = home.Id, Wing = 1, Arg = count, Tgt = goal.Id, Fac = home.Fac });
        var w = sk.WingList.Single(q => q.Live && q.Home == home.Id && q.Role == 1);
        bool jet = b.Db.Planes[w.Def].Jet;
        var track = new WingTrack();
        var dropped = new HashSet<int>();
        float attack = -1, drop = -1, atAttack = 0;
        // 末机投弹后再看半分钟，检查俯冲能否正常拉起。
        for (int i = 0; i < 1800 * SeaC.HZ && !b.Over && (dropped.Count < count || b.T < drop + 30); i++)
        {
            b.Step();
            // 第一架进入攻击航线后允许各自俯冲，继续检查离海高度，分散距离不再算掉队。
            track.Sample(b, w, attack < 0);
            if (attack < 0 && track.Strike)
            {
                attack = b.T; atAttack = track.Gap;
                int committed = 0;
                foreach (ref readonly var c in b.Planes.Span)
                    if (!c.Dead && c.Wing == w.Id && c.S == PlaneS.Attack) committed++;
                Ok(committed == count, $"{cv} 应同步进入攻击航线，已有 {committed}/{count} 架进入");
            }
            foreach (var e in b.Events)
                if (e.T == EvT.Bomb && e.A == goal.Id && track.Airborne.Contains(e.B) && dropped.Add(e.B))
                {
                    drop = b.T;
                    if (_loud) Say($"{drop:0.0} 秒 {e.B} 号机从 {e.P.Y:0.0} 米投弹");
                }
            b.Events.Clear();
        }
        track.Report($"{cv} 攻击 {count} 架");
        Say($"{attack:0.0} 秒进入攻击时最远僚机 {atAttack:0} 米，{drop:0.0} 秒已投弹 {dropped.Count} 架");
        Ok(track.Airborne.Count == count && track.Last > track.First, $"{cv} 应全部由甲板逐架起飞");
        Ok(track.Ready == count && track.Go > track.Last, $"{cv} 末机还在甲板或爬升中，领机就离队了");
        Ok(track.Waiting <= (jet ? 7000 : 4000), $"{cv} 集合时领机应留在母舰附近");
        Ok(track.AtGo <= (jet ? 1000 : 750) && track.Worst <= (jet ? 1500 : 1000), $"{cv} 应等末机靠拢，航渡时仍须照顾落后的僚机");
        Ok(track.Go > 0 && track.Go - track.Last < 300 && attack > track.Go && dropped.Count == count && home.Air.Lost == 0,
            $"{cv} 集合后应及时出击，每架都要能完成投弹并拉起");
    }

    static void Patrol(bool blocked)
    {
        SeaParts.Stubs = "";
        var b = Clean(NoGuns(Lay("c8", null, new At(0, "za_nim", 0, -22000, 0, 12), new At(1, "xj_sho", 0, 29000, C.PI, 12))));
        foreach (var s in b.Ships) { s.Plan.Act = Act.Launch; s.Plan.Dir = s.P.Dir; s.Plan.Speed = 14; }
        var sk = Sk(b); var home = b.Ships[0];
        const int count = 12;
        const float x = 18000, z = 19000;
        sk.Wing(new SeaOrder { C = SeaCmd.Launch, Ship = 0, Fac = home.Fac, Wing = 0, Arg = count, Tgt = -1, X = x, Z = z });
        var w = sk.WingList.Single(q => q.Live && q.Home == 0 && q.Role == 0);
        var track = new WingTrack();
        float shut = -1, arrive = -1, allUp = -1;
        int lost = -1;
        for (int i = 0; i < 1200 * SeaC.HZ && !b.Over; i++)
        {
            if (shut >= 0) home.Air.Hurt = .9f;
            b.Step(); b.Events.Clear();
            track.Sample(b, w);
            if (track.Up == count && allUp < 0) allUp = track.Gap;
            if (blocked && shut < 0 && track.Cruise >= 3 && w.Lead >= 0)
            {
                // 下一架已经排在弹射器上，此时甲板被炸停，原领机因断油退出。
                foreach (ref readonly var c in b.Planes.Span)
                    if (c.Wing == w.Id && c.S == PlaneS.Taxi && c.Leg == 1)
                    {
                        shut = b.T;
                        lost = b.Planes.A[w.Lead].Id;
                        b.Planes.A[w.Lead].Fuel = 0;
                        break;
                    }
            }
            if (w.Go && w.Lead >= 0 && SeaM.Dist(w.P.X, w.P.Z, x, z) < 7500 && arrive < 0) arrive = b.T;
        }
        track.Report(blocked ? "尼米兹 甲板受损" : "尼米兹 12 架巡逻");
        Say((blocked ? $"{shut:0.0} 秒甲板停用" : $"全员升空时最远僚机 {allUp:0} 米") + $"，{arrive:0.0} 秒到达巡逻区");
        if (blocked)
        {
            Ok(shut >= 0 && home.Air.Lost == 1 && track.Airborne.Count < count, "应在放飞中途封闭甲板并失去领机");
            Ok(track.Go > shut && track.Go - shut < 420 && w.Ask == 0 && w.N == w.Up,
                "甲板停用后要撤回未起飞的名额，不能无限等待弹射器上的飞机");
            Ok(w.Lead >= 0 && b.Planes.A[w.Lead].Id != lost && track.Ready == track.Airborne.Count - 1,
                "原领机损失后应带齐其余可用飞机");
        }
        else
        {
            Ok(track.Airborne.Count == count && track.Ready == count && track.Go > track.Last && track.Go - track.Last < 300,
                "持续有飞机离舰时应等待最后一架爬升并加入编队");
            Ok(allUp >= 0 && allUp < 8000 && track.Waiting < 7000, "末机离舰时整队应仍在航母附近");
        }
        Ok(track.Worst < 1800 && arrive > track.Go && track.Go > 0 && track.Cruise == track.Ready,
            "编队应一起前往指定巡逻区，途中不能把正常的僚机送回母舰");
        string bad = DeckBad(b);
        Ok(bad == null, $"巡逻放飞后的甲板或机数有误，{bad}");
    }
}
