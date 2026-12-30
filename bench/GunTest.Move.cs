using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class GunTest
{
    static void MoveCases()
    {
        const float X = 450, Z = 50;
        static Battle Make(string id)
        {
            var b = VehTest.Mk("阿拉曼", 7, new VehTest.Who(id, 0, X, Z, 0), new VehTest.Who("br_line", 1, -500, -450, C.PI, 12));
            foreach (var u in b.Units) u.Will = false; return b;
        }
        static void Tick(Battle b) { b.Step(); b.Events.Clear(); }
        static bool Ready(GunPiece g) => g.Set && !g.Moving && !g.Limbered;
        foreach (var (id, dist, run, horses, tow, limit) in new[] {
            ("fr_art6", 200, true, 6, true, 120), ("fr_art", 150, false, 6, true, 160),
            ("es_art", 150, false, 4, true, 180), ("br_art", 20, true, 8, false, 45), ("mg_art", 100, false, 0, false, 100) })
        {
            var b = Make(id); var u = b.Units[0]; var guns = u.Guns;
            bool start = guns is { Length: 4 } && guns.All(g => Ready(g) && g.Crew == 6 && g.Nags == (1u << horses) - 1);
            Check(start, $"{id} 放列，四门炮各六人、{horses} 匹挽马"); if (!start) continue;
            bool ok = b.Cmd(u, Order.Move(X, Z + dist, run)), seated = false, dry = true, safe = true; int most = 0; float hook = -1;
            for (int k = 0; k < limit * C.HZ && u.Order.T == Ord.Move; k++)
            {
                Tick(b); int n = 0;
                foreach (var g in guns)
                {
                    if (g.Limbered) { n++; if (hook < 0) hook = b.T; }
                    dry &= !b.L.Wet(g.X, g.Z); safe &= !g.Set || !g.Limbered && !g.Moving;
                }
                most = Math.Max(most, n); for (int i = u.O; i < u.O + u.N0; i++) seated |= b.M.Fl[i] > .7f;
            }
            float err = guns.Max(g => MathF.Abs(g.Z - Z - dist));
            Check(ok && dry && safe && (tow ? hook is > 0 and <= 40 && most == 4 : most == 0) && seated == (tow && run),
                $"{id} {(run ? "快步" : "常速")} {dist} 米，首门挂炮 {N(hook)} 秒，最多挂 {most} 门，炮手{(seated ? "上车" : "步行")}");
            Check(u.Order.T == Ord.Hold && guns.All(Ready) && err < 2 && M0.Hyp(u.X - X, u.Z - Z - dist) < 2,
                $"{id} {N(b.T)} 秒重新放列，炮位纵向最大误差 {N(err)} 米");
        }

        // 八里桥中间的石桥宽十一米，两门炮收成一路，过河后重新展开。
        {
            var b = VehTest.Mk("m116", 7, new VehTest.Who("fr_art6", 0, 0, -32, C.PI, 12), new VehTest.Who("br_line", 1, -500, 450, 0, 12));
            foreach (var q in b.Units) q.Will = false;
            var u = b.Units[0]; var a = u.Guns[0]; var c = u.Guns[1]; bool dry = true; int crossed = 0; float gap = 999;
            b.Cmd(u, Order.Move(0, -247, true));
            while (b.T < 150 && u.Order.T == Ord.Move)
            {
                Tick(b);
                for (int j = 0; j < u.Guns.Length; j++)
                {
                    var g = u.Guns[j]; dry &= !b.L.Wet(g.X, g.Z) && !b.L.Wet(g.LimX, g.LimZ);
                    if (g.Limbered && MathF.Abs(g.Z + 147) < 1 && MathF.Abs(g.X) < 6) crossed |= 1 << j;
                }
                if (MathF.Abs(a.Z + 147) < 20 || MathF.Abs(c.Z + 147) < 20) gap = MathF.Min(gap, M0.Hyp(a.X - c.X, a.Z - c.Z));
            }
            Check(crossed == 3 && gap > 6 && dry && u.Guns.All(Ready) && M0.Hyp(u.X, u.Z + 247) < 2 && MathF.Abs(a.X - c.X) > 11,
                $"八里桥 {N(b.T)} 秒，{System.Numerics.BitOperations.PopCount((uint)crossed)} 门炮过桥，最小间距 {N(gap)} 米，未下水 {dry}，终点 ({N(u.X)},{N(u.Z)})");
        }
        {
            var b = Make("fr_art6"); var u = b.Units[0]; var f = b.Fac[0]; f.HomeX = f.HomeZ = 481; f.HomeDir = -.75f * C.PI;
            u.X = u.Z = 535; u.Brain.Deploy(); u.Morale = 0; float z = u.Guns[0].Z;
            while (b.T < 60 && u.Here) Tick(b);
            Check(u.State == UState.Gone && MathF.Max(MathF.Abs(u.X), MathF.Abs(u.Z)) >= 638 &&
                  u.Guns.All(g => g.Crew == 0 && !g.Limbered && !g.Set) && u.Guns[0].Z == z,
                $"从地图一角溃退，弃炮后 {N(b.T)} 秒出界，到达 ({N(u.X)},{N(u.Z)})");
        }
        // 开战前拖动炮连，途中损失整组炮手，余炮接令就地摘钩。
        {
            var b = Make("fr_art6"); var u = b.Units[0]; var g = u.Guns[0]; u.X -= 35; u.Z += 20; u.Brain.Deploy();
            Check(MathF.Abs(g.X - (X - 35 - 19.5f)) < .1f && MathF.Abs(g.Z - (Z + 20)) < .1f && g.X == g.Px && g.Z == g.Pz &&
                M0.Hyp(g.X - b.M.X[u.O], g.Z - b.M.Z[u.O]) < 3 && MathF.Abs(g.LimZ - g.Z + 11 + 7.92f) < .2f, "重新部署后炮手和前车跟着炮位移动");
            b.Cmd(u, Order.Move(u.X, u.Z + 220, true));
            while (b.T < 65 && !(g.Limbered && g.Z > Z + 65)) Tick(b);
            float x = g.X, z = g.Z; bool moving = g.Limbered && g.Moving;
            for (int i = u.O; i < u.O + 6; i++) b.Hurt(i, Outcome.Disabled, Cause.Blast, -1, 1, 1, x, z);
            for (int k = 0; k < 3 * C.HZ; k++) Tick(b);
            Check(moving && g.Crew == 0 && !g.Limbered && !g.Set && M0.Hyp(g.X - x, g.Z - z) < .1f && u.Guns[1].Z > z + 2,
                $"行军中首门炮无人操作，原地弃炮，余炮继续前进，挽马剩 {System.Numerics.BitOperations.PopCount(g.Nags)} 匹");
            float at = u.Guns[1].Z; bool halt = b.Cmd(u, Order.Of(Ord.Halt)); for (int k = 0; k < 16 * C.HZ; k++) Tick(b);
            Check(halt && u.Guns.Skip(1).All(Ready) && MathF.Abs(u.Guns[1].Z - at) < 12 && !g.Set, "接令刹车、摘钩，余下三门炮就地放列");
        }
    }
}
