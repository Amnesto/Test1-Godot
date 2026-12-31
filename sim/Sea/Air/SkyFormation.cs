using System;
using System.Numerics;

namespace Era.Sim.Sea;

public sealed partial class SeaSky
{
    // 编队位置跟随领机转动。出发判定与跟飞使用同一个位置，队尾不会因编队本身较长被判为掉队。
    static Vector3 Station(SkyWing w, in Craft c, PlaneDef d)
    {
        var o = Spot(c.Slot, d);
        var f = w.V / MathF.Max(1, Flat(w.V));
        return w.P + new Vector3(f.Z * o.X + f.X * o.Z, o.Y, -f.X * o.X + f.Z * o.Z);
    }

    static float Radius(PlaneDef d) => d.Jet ? 3400 : 1600;

    void Assemble(SkyWing w)
    {
        var d = B.Db.Planes[w.Def];
        bool pending = w.Ask > 0 || w.Up < w.N;
        float last = MathF.Max(w.Born, MathF.Max(w.First, w.LastLaunch));
        // 用最后一次离舰计时。连续放飞的大机群不因总用时较长而抛下后半队。
        float timeout = w.First > 0 || !_dk[w.Home].Ok ? d.Jet ? 240 : 300 : 720;
        if (pending && !w.Go && B.T - last > timeout)
        {
            CancelAsk(w);
            for (int i = 0; i < B.Planes.N; i++)
            {
                ref var c = ref B.Planes.A[i];
                if (c.Dead || c.Wing != w.Id || c.S != PlaneS.Taxi || c.Leg == 2) continue;
                // 滑跑中的飞机必须起飞。卡在弹射器前的飞机释放跑道，留给甲板调度重新泊位。
                if (c.Leg is 1 or 3 or 6) { Off(ref c); c.S = PlaneS.Deck; c.Leg = 0; }
                c.Wing = -1;
            }
        }
        if (w.Do == Job.Home || w.Lead < 0) { w.Formed = w.Slow = 0; w.Regroup = false; return; }
        float lag = MathF.Max(w.Gap / (d.Jet ? 330 : 160), w.HeightGap / (d.Jet ? 110 : 75));
        bool ready = !pending && w.Climbing == 0;
        w.Formed = ready && lag <= 1 ? w.Formed + SeaC.DT : 0;
        if (!w.Go && (w.Flying == 1 && ready || w.Formed >= 3))
        {
            w.Go = true;
            w.Waiting = 0;
        }
        // 队形略散只收油门。明显拉开时才在当前位置绕圈，收拢后沿原任务继续。
        float slow = w.Flying > 1 ? Cl((lag - .55f) * .55f, 0, 1) : 0;
        w.Slow += Cl(slow - w.Slow, -SeaC.DT * .15f, SeaC.DT * .4f);
        if (w.Go && !w.Regroup && lag > 5 && w.Flying > 1 && ready)
        {
            // 在当前位置切入等候圈，避免从圆心突然向任意方向转弯。
            var right = new Vector3(w.V.Z, 0, -w.V.X);
            w.Rally = w.P + Norm(right) * Radius(d);
            w.Regroup = true; w.Waiting = 0;
        }
        if (w.Regroup && (w.Flying <= 1 || w.Formed >= 3)) w.Regroup = false;
        if (w.Go && !w.Regroup || !ready) { w.Waiting = 0; return; }
        w.Waiting += SeaC.DT;
        // 已经离舰却长时间跟不上（例如受损）的飞机单独返航，不能永远拖住同伴。
        if (w.Waiting < (d.Jet ? 180 : 240)) return;
        for (int i = 0; i < B.Planes.N; i++)
        {
            ref var c = ref B.Planes.A[i];
            if (c.Dead || c.Wing != w.Id || c.Lead || c.S != PlaneS.Cruise) continue;
            var e = Station(w, c, d) - c.P;
            if (Flat(e) > (d.Jet ? 330 : 160) || MathF.Abs(e.Y) > (d.Jet ? 110 : 75))
            {
                c.S = PlaneS.Home; c.Leg = 0; c.Wing = -1;
            }
        }
        w.Waiting = 0;
    }

    void Follow(ref Craft c, PlaneDef d, in Pf g, SkyWing w)
    {
        var spot = Station(w, c, d);
        var off = spot - w.P;
        // 外侧僚机转弯时要多走一段，内侧少走一段。以编队位置的速度加上修正速度来占位。
        var v = w.V + new Vector3(off.Z, 0, -off.X) * w.TurnRate;
        var error = spot - c.P;
        float top = MathF.Min(g.Vx, MathF.Max(d.V * 1.35f, v.Length() * 1.18f));
        float low = MathF.Min(top, g.Vs * 1.28f);
        // 就位后逐渐减小修正，减少围绕编队位置来回超调。
        var want = v + error * Cl(.10f + Flat(error) * .00025f, .10f, .16f);
        float speed = Cl(want.Length(), low, top);
        // 落后很远时切向前方追赶，不能用低于领机巡航速度的上限。
        if (Flat(error) > d.V * 6)
        {
            want = error + v * Cl(Flat(error) / d.V, 3, 11);
            speed = top;
        }
        float flat = MathF.Max(1, Flat(want));
        want.Y = Cl(want.Y, -flat * .40f, flat * .30f);
        Steer(ref c, g, want, speed, 3.5f);
    }
}
