using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// fpvcovertest。按地图的掩体槽位部署，班组自行选位，友军负责观察远处的目标。
public static class FpvCoverTest
{
    public static int Run(string[] args)
    {
        Registry.Init();
        Launch(CovK.Bag);
        Launch(CovK.Tree);
        return 0;
    }

    static void Launch(CovK kind)
    {
        var b = VehTest.Mk("北德平原", 53, new VehTest.Who("ya_fpv", 0, 0, 0, 0),
            new VehTest.Who("yr_rif", 1, 450, 310, MathF.PI), new VehTest.Who("ya_rif", 0, 450, 260, 0));
        foreach (var u in b.Units) u.Will = false;
        var team = b.Units[0];
        var sq = (SquadBrain)team.Brain;
        var air = Missiles.Of(b);
        var foe = b.Units.Single(e => b.Foe(team, e));
        var cv = b.Cover;
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException($"北德平原 {kind}，{b.T:F2}s，库存 {sq.FpvStock}/{sq.FpvMax}，{why}");
        }
        void Tick() { b.Step(); b.Events.Clear(); }
        bool AtCover(int man)
        {
            int i = cv.Of(man);
            return i >= 0 && cv.S[i].K == kind && !cv.S[i].Dead && cv.S[i].Owner == man &&
                M0.Hyp(b.M.X[man] - cv.S[i].X, b.M.Z[man] - cv.S[i].Z) < 2;
        }

        // 这片林地有两棵相邻的树，能复现无人机避开第一棵、转向时撞上第二棵的问题。
        foreach (var c in cv.S.Take(cv.N).Where(c => c.K == kind && !c.Dead)
            .OrderBy(c => MathF.Abs(c.X - 220) + MathF.Abs(c.Z - 200)))
        {
            float dx = foe.X - c.X, dz = foe.Z - c.Z;
            if (M0.Hyp(dx, dz) is < 140 or > 550 || c.Nx * dx + c.Nz * dz < 0) continue;
            sq.Put(c.X, c.Z, MathF.Atan2(dx, dz));
            if (AtCover(team.O)) break;
        }
        Check(AtCover(team.O), "未能部署到指定掩体");
        while (b.T < 2) Tick();
        Check(!sq.Moving && team.Still >= 1 && sq.FpvStock == sq.FpvMax && !sq.FpvBusy, "停火等候时状态异常");
        Check(b.Cmd(team, Order.Attack(foe.Id)), "未接受指定目标");
        while (b.T < 10 && !sq.FpvBusy) Tick();
        Check(sq.FpvBusy && sq.FpvStock == sq.FpvMax - 1, "停稳后未正常起飞");
        var drone = air.Live.Single(m => m.Un == team.Id && m.M.Key == "fpv");
        int pilot = drone.Man;
        Check(pilot >= team.O && pilot < team.O + team.N0 && AtCover(pilot), "操作手没有在指定掩体旁起飞");
        var slot = cv.S[cv.Of(pilot)];
        float start = b.T;
        for (int i = 0; i < 2 * C.HZ; i++)
        {
            Tick();
            Check(team.N == 3 && b.M.Here(pilot), "升空过程中误伤操作手或同伴");
            Check(sq.FpvBusy && !drone.Wild, $"升空中断，掩体 {slot.Ref}，末帧 ({drone.Wx:F2}, {drone.Wy:F2}, {drone.Wz:F2})");
            Check(sq.FpvStock == sq.FpvMax - 1, "飞行中重复扣减");
        }
        Check(drone.Wy > drone.O.Y + 4, "飞行器没有升过掩体");
        while (b.T < start + 35 && sq.FpvBusy) Tick();
        Check(!sq.FpvBusy && air.Tally.TryGetValue("fpv", out var tally) && tally.Shot == 1 &&
            sq.FpvStock == sq.FpvMax - 1 && team.N == 3 && b.M.Here(pilot), "出动结束后人员或库存异常");
        Console.WriteLine($"北德平原 {kind} {slot.Ref}，{start:F2}s 起飞，操作手 {pilot} 存活，剩余 {sq.FpvStock} 架");
    }
}
