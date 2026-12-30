using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class PhysTest
{
    // phystest blastman：每场只跟踪一个靶兵，不用 Reset，保留倒地时间、抛飞速度和全部事件。
    static void BlastMan()
    {
        var f = Flat("m010", 160, 44);
        Trial("震晕后恢复", stun: true, recover: true);
        Trial("震晕中再次被炸", stun: true);
        Trial("重伤失能", stun: false);
        Trial("同队误伤", stun: false, ally: true);

        void Trial(string name, bool stun, bool recover = false, bool ally = false)
        {
            // 两个同队阵营也要分开记账。第三方远离爆点，保证场上始终有敌对阵营。
            var teams = _teams;
            Battle b;
            try
            {
                _teams = ally ? [0, 0, 1] : [0, 1, 2];
                b = Make("m010", true, On(f, 0, 1, 1, 0), On(f, 80, 1, 1, 1, true), On(f, 160, 1, 1, 2));
            }
            finally { _teams = teams; }

            var m = b.M;
            var source = b.Units[0];
            var target = Br(b, 1);
            int i = target.U.O;
            void Hit(string shell, float distance)
            {
                b.Phys.Explode(new Boom { P = At(f, 80 - distance, 0, .1f, b.L), Burst = Bu[shell],
                    Man = source.O, Un = source.Id, Fac = source.Fac, In = -1 });
                b.Step();
            }
            int Falls() => b.Events.Count(e => e.T == EvT.Fall && e.B == i);
            bool Unthrown() => m.Alive[i] == 1 && m.Here(i) && m.DeadT[i] < 0 &&
                m.Kx[i] == 0 && m.Kz[i] == 0 && target.U.N == 1 && b.Fac[1].Lost == 0;

            // 固定种子 7，第 11 刻 75 毫米弹只震晕，第 11 刻 155 毫米弹造成失能。
            for (int k = 0; k < C.HZ / 2; k++) b.Step();
            if (stun)
            {
                Hit("he75", 3);
                Is(Unthrown() && m.Stunned(i, b.T) && target.Stun == 1 && m.Wounds[i] == 0,
                    $"{name}，第一击只震晕，未抛飞，持续 {m.Stun[i] - b.T:F2} 秒");
                if (recover)
                {
                    bool alive = true;
                    for (int k = 0; k < 7 * C.HZ; k++) { b.Step(); alive &= Unthrown(); }
                    Is(alive && !m.Stunned(i, b.T) && Falls() == 0 && target.Lost == 0 && b.Fac[0].Kills == 0,
                        $"{name}，七秒内未产生伤亡，计时结束后解除眩晕");
                    return;
                }
                for (int k = 0; k < C.HZ - 1; k++) b.Step();
                Is(Unthrown() && m.Stunned(i, b.T) && Falls() == 0, $"{name}，第二击前仍在眩晕期");
            }

            Hit("he155", stun ? 2 : 4);
            float t = m.DeadT[i], kx = m.Kx[i], kz = m.Kz[i], speed = M0.Hyp(kx, kz);
            // 画面在速度超过 3.5 时才画腾空。这里只验证模拟交给画面的状态。
            Is(t == b.T && m.DeadBy[i] == Cause.Blast && speed > 3.5f && float.IsFinite(speed) &&
                target.Lost == 1 && target.LastLoss.Man == i && target.LastLoss.ByUnit == source.Id &&
                target.LastLoss.Dead == stun,
                $"{name}，{(target.LastLoss.Dead ? "死亡" : "失能")}，抛飞速度 {speed:F2} 米每秒");

            bool down = true;
            for (int k = 0; k < 7 * C.HZ; k++)
            {
                // 再炸一次已经失能的同一位置，不能刷新倒地动画或重复记账。
                if (k == C.HZ) Hit("he155", 2); else b.Step();
                down &= m.Alive[i] == 0 && !m.Here(i) && m.St[i] == Do.Dead && target.U.N == 0 &&
                    m.DeadT[i] == t && m.Kx[i] == kx && m.Kz[i] == kz;
            }
            Is(b.Events.Count(e => e.T == EvT.Boom && e.B == Bu["he155"]) == 2, $"{name}，原地两次重炮爆炸都已结算");
            Is(down && Falls() == 1 && target.Lost == 1 && b.Fac[1].Lost == 1,
                $"{name}，七秒内持续失能，同一人只倒地一次");
            var report = b.Report();
            int kills = ally ? 0 : 1;
            Is(report.Sides[0].Kills == kills && source.Kills == kills && b.TallyOf(source.Id).Kills == kills &&
                report.Sides[0].Own == (ally ? 1 : 0) && report.Sides[1].Causes[1] == 1,
                $"{name}，战报击杀 {report.Sides[0].Kills} 人，误伤 {report.Sides[0].Own} 人");
        }
    }
}
