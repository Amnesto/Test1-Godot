using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaAirTest
{
    enum Dispatch { Auto, Launch, Redirect }

    // seaairtest surface [all]。真实侦察、空射、末制导，允许哑弹、擦过小船和被别的飞机先击沉。
    static void SurfaceT()
    {
        SeaParts.Stubs = "";
        int hits = 0;
        foreach (string cv in new[] { "za_nim", "va_kit", "zb_inv", "vb_ark" })
            hits += AirSurface(cv, "my_pen", 5000, Dispatch.Auto);
        Ok(hits > 0, "四型航母的空射反舰弹应有能击中五十桨船的");
        AirSurface("za_nim", "my_pen", 5000, Dispatch.Launch);
        AirSurface("za_nim", "my_pen", 12000, Dispatch.Redirect);
        AirSurface("zb_inv", "my_pen", 48000, Dispatch.Auto);
        AirSurface("za_nim", "gk_tri", 24000, Dispatch.Auto);
        NoSurface(2, false);
        NoSurface(0, true);
        foreach (var loss in Enum.GetValues<TrackLoss>()) RetargetSurface(loss);
    }

    static int AirSurface(string cv, string target, int range, Dispatch mode)
    {
        var b = Lay(cv[0] == 'z' ? "c8" : "c6", null, new At(0, cv, 0, -range / 2, 0, 12), new At(1, target, 0, range / 2, C.PI, 3));
        var home = b.Ships[0]; var goal = b.Ships[1];
        var sk = Sk(b);
        if (mode != Dispatch.Auto)
        {
            NoGuns(b);
            if (mode == Dispatch.Launch) Clean(b);
            else
            {
                // 改派已升空的导弹机。让投弹机原地待命，避免它们抢先击沉靶船。
                home.Plan.Fly = false;
                foreach (var w in sk.WingList)
                    if (w.Live && w.Home == home.Id && w.Role == 1)
                        sk.Wing(new SeaOrder { C = SeaCmd.WingHold, Wing = (short)w.Id, Fac = home.Fac });
            }
            home.Plan.Act = Act.Launch; home.Plan.Dir = 0; home.Plan.Speed = 12; home.Plan.Radar = true;
        }
        int team = b.TeamOf(home);
        string name = $"{cv} {mode} 对 {target} {range} 米";
        float found = -1, go = -1, release = -1, start = -1, launch = -1, low = float.MaxValue;
        bool scout = false, valid = true, visible = true;
        var shots = new HashSet<int>(); var guided = new HashSet<int>(); var pilots = new HashSet<int>();
        int hit = 0, miss = 0, dud = 0, events = 0;
        for (int i = 0; i < 600 * SeaC.HZ && !b.Over; i++)
        {
            b.Step();
            ref var q = ref b.Of(team, goal.Id);
            if (found < 0 && q.At >= 0 && q.Known > 0)
            {
                found = b.T;
                if (mode == Dispatch.Launch)
                    sk.Wing(new SeaOrder { C = SeaCmd.Launch, Ship = home.Id, Wing = 2, Arg = 2, Tgt = goal.Id, Fac = home.Fac });
                else if (mode == Dispatch.Redirect)
                {
                    var w = sk.WingList.Single(w => w.Live && w.Home == home.Id && w.Role == 2 && w.Up > 0);
                    sk.Wing(new SeaOrder { C = SeaCmd.WingHit, Wing = (short)w.Id, Tgt = goal.Id, Fac = home.Fac });
                }
            }
            foreach (ref readonly var c in b.Planes.Span)
            {
                if (c.Home != home.Id || c.Dead || c.Wing < 0 || c.S is PlaneS.Deck or PlaneS.Taxi or PlaneS.Fall) continue;
                var w = sk.WingList[c.Wing];
                if (found < 0 && w.Do == SeaSky.Job.Scout) scout = true;
                if (c.Role != 2) continue;
                if (_loud && low > 0 && c.P.Y <= b.WaterY(c.P.X, c.P.Z))
                    Say($"{b.T:0.0} 秒 {c.Id} 号机 {c.S} 低于海面，垂速 {c.V.Y:0.0}");
                low = MathF.Min(low, c.P.Y - b.WaterY(c.P.X, c.P.Z));
                if (go < 0 && w.Go && w.Tgt == goal.Id)
                {
                    go = b.T;
                    start = SeaM.Dist(c.P.X, c.P.Z, goal.P.X, goal.P.Z);
                }
            }
            foreach (ref readonly var m in b.Msls.Span)
            {
                if (m.Sam || m.Fac != home.Fac || m.Ship >= 0) continue;
                if (shots.Add(m.Id))
                {
                    int j = b.Planes.Find(m.Plane);
                    var d = b.Db.Msls[m.Def];
                    float x = SeaM.Dist(m.P.X, m.P.Z, q.X, q.Z);
                    if (release < 0) { release = b.T; launch = x; }
                    if (m.Dud) dud++;
                    pilots.Add(m.Plane);
                    visible &= m.Seen == 1 << team;
                    valid &= j >= 0 && b.Planes.A[j].Role == 2 && b.Db.Planes[b.Planes.A[j].Def].Asm == d.Key
                        && m.Tgt == goal.Id && q.Known > 0 && !q.Sub && b.Fresh(q, 60) && x >= d.Min && x <= d.Range;
                    if (_loud) Say($"{b.T:0.0} 秒 {m.Plane} 号机发射 {d.Key}，距报告位置 {x:0} 米，高 {m.P.Y:0} 米，失效 {m.Dud}");
                }
                if (!m.Dud && !m.Fooled && m.Stage == 2 && m.Tgt == goal.Id) guided.Add(m.Id);
            }
            foreach (var e in b.Events)
            {
                if (!shots.Contains(e.B)) continue;
                if (e.T == EvT.MslGo && e.A == -1 && e.F == 0 && e.Fac == home.Fac) events++;
                if (e.T == EvT.MslHit && e.A == goal.Id) hit++;
                if (e.T == EvT.MslMiss) miss++;
            }
            b.Events.Clear();
            if (shots.Count > 0 && hit + miss == shots.Count) break;
        }
        Say($"{name}，发现 {found:0.0} 秒，出发 {go:0.0} 秒距 {start:0} 米，首发 {release:0.0} 秒距 {launch:0} 米，{pilots.Count} 架发射 {shots.Count} 枚，失效 {dud}，有效末导 {guided.Count}，命中 {hit}，脱靶 {miss}，最低离海 {low:0.0} 米");
        Ok(found >= 0 && go >= found && release > go && low > 0, $"{name} 应在发现后出击，转弯不得穿海");
        Ok(shots.Count > 0 && valid && guided.Count > 0, $"{name} 应以反舰挂载对新鲜接触在射程内开火，并有弹进入末制导");
        Ok(visible && events == shots.Count, $"{name} 每枚导弹应有唯一空射事件，发射当步仅己方可见");
        if (range >= 48000) Ok(scout && found > 0, $"{name} 待命飞机不足一波也要先派侦察机");
        if (mode != Dispatch.Auto)
            Ok(start < 8000 && launch > 8000 && release - go < 150 && pilots.Count >= 2,
                $"{name} 离船太近时应带僚机一起拉开再打，不能带弹直接返航");
        return hit;
    }

    static void NoSurface(int role, bool known)
    {
        var b = Clean(Lay("c8", null, new At(0, "za_nim", 0, -18000), new At(1, "my_pen", 0, 0)));
        Only(b, b.Sys.Air, b.Sys.Motion);
        var sk = Sk(b); var home = b.Ships[0]; var k = sk._dk[0];
        int group = Array.FindIndex(k.G, g => g.Role == role);
        var w = sk.Fling(k, group, 2, SeaSky.Job.Patrol, new Vector3(0, 500, -12000), 0);
        ref var q = ref b.Of(b.TeamOf(home), 1);
        if (known) { q.At = b.Tick; q.Known = 3; }
        sk.Wing(new SeaOrder { C = SeaCmd.WingHit, Wing = (short)w.Id, Tgt = 1, Fac = home.Fac });
        var ev = new List<Ev>();
        Step(b, 120, keep: ev);
        Ok(!ev.Any(e => e.T == EvT.MslGo || e.T == EvT.Bomb),
            known ? "只挂空空弹的战斗机不能发射反舰弹" : "手动指定从未发现的船不能凭空获得射击条件");
    }

    enum TrackLoss { 过期, 潜航, 降旗, 盟军俘获 }

    // 先正常进入攻击段，再在发弹前一拍改变目标。固定侦察报告，以免下一步自动重新发现。
    static void RetargetSurface(TrackLoss loss)
    {
        var b = Clean(Lay("c8", s => s.Fleets[0].Team = s.Fleets[2].Team = 7,
            new At(0, "za_nim", 0, -24000), new At(1, loss == TrackLoss.潜航 ? "zr_vic" : "my_pen", 0, 0),
            new At(1, "my_pen", 400, 1200), new At(2, "gk_tri", -8000, 0)));
        Only(b, b.Sys.Air);
        var sk = Sk(b); var k = sk._dk[0];
        foreach (var s in b.Ships) sk.Quiet(s.Id, 11);
        b.Tick = 901 * SeaC.HZ;
        int team = b.TeamOf(b.Ships[0]);
        for (int i = 1; i <= 2; i++)
        {
            ref var q = ref b.Of(team, i);
            q.At = b.Tick; q.Known = 3; q.X = b.Ships[i].P.X; q.Z = b.Ships[i].P.Z;
        }
        var w = sk.Fling(k, Array.FindIndex(k.G, g => g.Role == 2), 1, SeaSky.Job.Hit, new Vector3(0, 150, -16500), 0);
        w.First = b.T; w.Tgt = 1;
        b.Step();
        Ok(b.Planes[0].S == PlaneS.Attack && w.Tgt == 1 && b.Msls.N == 0, $"{loss} 前已瞄准原船，尚未发射");
        var target = b.Ships[1];
        switch (loss)
        {
            case TrackLoss.过期: b.Of(team, 1).At = 0; break;
            case TrackLoss.潜航: b.Of(team, 1).Sub = true; target.Sub.Depth = 60; break;
            case TrackLoss.降旗: target.S = SState.Struck; break;
            case TrackLoss.盟军俘获: target.S = SState.Prize; target.Own = 2; break;
        }
        for (int i = 0; i < 5 * SeaC.HZ && b.Msls.N == 0; i++) b.Step();
        Ok(b.Msls.N == 1 && !b.Msls[0].Sam && b.Msls[0].Plane == b.Planes[0].Id && b.Msls[0].Tgt == 2 && w.Tgt == 2,
            $"原目标{loss}后，首枚反舰弹应改打另一艘已发现的敌船");
    }
}
