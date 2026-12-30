using System;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev
{
    // dev=FallTest 直接用兵种动作包检查爆炸后的姿势和落地帧。
    public sealed class FallTest : IDev
    {
        public void Start(Main m) { new TroopPart().CheckFalls(); m.GetTree().Quit(); }
        public void Frame(double dt) { }
    }
}

namespace Era.View
{
    public sealed partial class TroopPart
    {
        internal void CheckFalls()
        {
            int total = 0, groups = 0;
            _B = new Snap { Stun = [4], StT = [0], StP = [Pose.Stand], Sta = [Pose.Stand],
                DeadBy = [Cause.Blast], Kx = [0], Kz = [0], Fall = [0] };
            foreach (var an in Assets.Anims.Values)
            {
                if (!an.Has(Q.dieX) || !an.Has(Q.duck)) continue;
                groups++;
                var u = new Uv { An = an, Ww = an.Has(Q.pduck) };
                void Check(bool ok, string why) { if (!ok) throw new Exception($"{an.Name} {why}"); total++; }
                foreach (var pose in new[] { Pose.Stand, Pose.Crouch, Pose.Prone })
                {
                    _B.Sta[0] = pose;
                    var m = new Mv { StunT = -99, Clip = -1, Pc = -1, Rnd = .25f };
                    float previous = 0;
                    for (int f = 0; f <= 80; f++)
                    {
                        _now = f * .05f;
                        var p = new Pick { N = -1, F = -1 };
                        bool stunned = Stunned(u, 0, ref m, ref p);
                        Check(stunned == (f < 80), "震晕时长");
                        if (!stunned) continue;
                        Check(p.N == Q.down || p.N == Q.duck || p.N == Q.pduck || p.N == Q.cduck, "震晕误用伤亡动作");
                        if (p.N == Q.duck) { Check(p.F >= previous && p.F <= 1, "低姿动作倒放"); previous = p.F; }
                    }
                    foreach (float v in new[] { 3.51f, 6f, 12f })
                    for (byte direction = 0; direction < 3; direction++)
                    {
                        _B.Kx[0] = v; _B.Fall[0] = direction;
                        m = new Mv { Clip = -1, Pc = -1, Rnd = .01f };
                        bool airborne = false;
                        for (int f = 0; f <= 140; f++)
                        {
                            _now = f * .05f;
                            var p = new Pick { N = -1, F = -1 };
                            if (u.Ww) DeadWw(u, 0, ref m, ref p, _now);
                            else DeadPre(u, 0, ref m, ref p, _now);
                            float x = 0, z = 0;
                            Down(0, _now, u.Ww ? .95f : 1, ref x, ref z, out float height, ref p, true);
                            Check(an.Has(p.N) && !an.By[p.N].Loop && p.N != Q.hurt, "抛飞后动作缺失或循环");
                            Play(an, 0, ref m, ref p);
                            if (height > 0) airborne = true;
                            else if (airborne) Check(m.F0 == an.By[p.N].S + an.By[p.N].N - 1, "落地后未保持倒地");
                        }
                        Check(airborne, "未覆盖抛飞");
                    }
                }
            }
            if (groups == 0) throw new Exception("没有步兵动作组");
            GD.Print($"震晕、抛飞、落地复查通过，{groups} 组动作，{total} 次检查。");
        }
    }
}
