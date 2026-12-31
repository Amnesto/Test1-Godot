using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 潜艇：想待多深由舰长写 Plan.Depth，这里照着潜、照着浮，管电池、空气、通气管
public sealed partial class SeaBelow
{
    public const float PeriDepth = 12;                                                             // 潜望镜深度：比浮着时低十二米，艇壳大约在水面下十八到二十米
    // 电池：水下全速一小时放光，四节走十五个钟头，两节走三天（功率跟速度的三次方走；铅酸电池放得越急放得出来的越少，合起来是 4.2 次方。另有照明通风）；水面或者通气管开柴油机，七小时充满。空气够三十小时
    const float Drain = 1 / 3600f, Hotel = 1 / (90 * 3600f), Fill = 1 / (7 * 3600f), Breath = 1 / (30 * 3600f);
    static bool Snorkel(SeaShip s) => s.T.Snorkel || !s.T.Nuke && s.T.Deep >= 180;

    void Dive(SeaShip s, SeaOut o)
    {
        ref var u = ref s.Sub; const float h = SeaC.DT; if (s.S is SState.Sinking or SState.Scuttled) return; float v = MathF.Abs(s.Way.V), vs = MathF.Max(1, s.T.KtSub * SeaC.Knot), flood = s.F.Flood / MathF.Max(1, s.Mass0), want = Math.Clamp(s.Plan.Depth, 0, s.T.Deep > 0 ? s.T.Deep : 90); bool dead = !s.Fights;
        // 自己做不了主的几种：投降了、进水太多、没电、没气，都得浮起来。有通气管的没电了只要上到潜望镜深度
        bool forced = dead || flood > .1f || u.Air <= 0; if (forced) want = 0; else if (!s.T.Nuke && (u.Battery <= .03f || u.Snort && u.Battery < .15f)) want = MathF.Min(want, Snorkel(s) && s.W.Engine > .1f ? PeriDepth : 0);
        if (want > 1) { float room = B.Map.Depth(s.P.X, s.P.Z) - s.H.Dr - 4; want = room < 6 ? 0 : MathF.Min(want, room); }      // 水太浅潜不下去，离海底留四米
        bool was = u.Depth > 1; if (MathF.Abs(want - u.Depth) > .02f)
        {
            bool down = want > u.Depth; if (down && !s.Diving) { s.Diving = true; u.DiveAt = B.Tick; u.Crash = want > 5; ref var e = ref o.Say(EvT.Dive, s.A.O, s.Id, f: want); e.Fac = s.Own; }
            // 灌水柜要十来秒才开始往下沉；沉下去以后靠舵面，跑得越快下得越快。吹水柜上浮不靠速度
            float rate = down ? (.25f + .17f * v) * (u.Depth < 8 ? .6f * M0.Clamp01(((B.Tick - u.DiveAt) * h * (.7f + .5f * s.K.Skill) - 9) / 22) : 1) : .5f + .12f * v; rate = MathF.Min(rate, 3); u.Depth = down ? MathF.Min(want, u.Depth + rate * h) : MathF.Max(want, u.Depth - rate * h);
            if (was && u.Depth <= 1) { u.Crash = false; ref var e = ref o.Say(EvT.Surface, s.A.O, s.Id); e.Fac = s.Own; }
        }
        else { u.Depth = want; if (want > 10) u.Crash = false; else if (want <= 0) s.Diving = false; }
        if (s.T.Nuke) { u.Battery = 1; u.Air = 1; u.Snort = false; } else
        {
            bool wet = u.Depth > 1; u.Snort = wet && Snorkel(s) && u.Depth <= SeaWatch.Peri && v < 5 && s.W.Engine > .1f && u.Battery < (u.Snort ? .98f : .5f); if (!wet || u.Snort) { u.Battery = MathF.Min(1, u.Battery + Fill * s.W.Engine * h); u.Air = MathF.Min(1, u.Air + h / 600); } else { float k = v / vs; u.Battery = MathF.Max(0, u.Battery - (Drain * MathF.Pow(k, 4.2f) + Hotel) * h); u.Air = MathF.Max(0, u.Air - Breath * h); }
        }
        u.Radio = u.Depth <= SeaWatch.Peri + 4 ? 1 : 0;
    }
}
