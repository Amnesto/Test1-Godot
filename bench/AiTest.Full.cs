using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AiTest
{
    // 全程按仿真刻数采样，避免用累加的浮点秒数判断超时。
    sealed class MatchWatch(Battle b)
    {
        int _over, _lost, _first, _last, _quiet, _joined, _reach, _disputed;
        float _hold;
        bool _badEvent, _badPoint;
        readonly Goal _point = b.Goals.FirstOrDefault(g => g.K == GoalK.Point);

        public void Step()
        {
            foreach (var ev in b.Events)
                if (ev.T == EvT.Over)
                {
                    _over++;
                    _badEvent |= ev.A != b.Winner || ev.S != b.Why || !b.Over;
                }
            if (b.Tick % C.HZ != 0) return;
            int now = b.Tick / C.HZ, lost = 0;
            bool together = false;
            foreach (var f in b.Fac)
            {
                lost += f.Lost;
                if (f.Out || f.Cmd is not Chief { Foe: >= 0 } c) continue;
                foreach (var g in b.Fac)
                    if (g.Team == f.Team && g.I < f.I && !g.Out && g.Cmd is Chief d && c.Foe == d.Foe)
                        together = true;
            }
            if (together) _joined++;
            if (_first > 0) _quiet = Math.Max(_quiet, now - _last);
            if (lost != _lost)
            {
                _lost = lost; _last = now;
                if (_first == 0) _first = now;
            }
            if (_point is not { } p) return;
            foreach (var f in b.Fac)
                if (p.Have[f.I] > 0 && f.Team != b.DefTeam && _reach == 0) _reach = now;
            if (p.Contested) _disputed++;
            _hold = MathF.Max(_hold, p.Hold);
            _badPoint |= p.Owner < -1 || p.Owner >= b.Fac.Count || p.Taker < -1 || p.Taker >= b.Fac.Count ||
                         !(p.Cap >= 0 && p.Cap <= 1 && p.Hold >= 0 && p.Hold <= b.HoldTime);
        }

        public void Check(string key, Chief[] chiefs)
        {
            var r = b.Report();
            Console.WriteLine($"  {b.Tick / C.HZ} 秒 {r.Why}，名次 {string.Join("/", r.Sides.Select(s => s.Place))}，首次/末次伤亡 {_first}/{_last} 秒，接战后最长无新增伤亡 {_quiet} 秒");
            Console.WriteLine($"  有盟友主攻同一方 {_joined} 秒，指挥官合计每仿真秒 {chiefs.Sum(c => c.Spent) * C.HZ / b.Tick:f2} 毫秒");
            if (_point != null)
                Console.WriteLine($"  据点首次进入 {_reach} 秒，争夺 {_disputed} 秒，最长守住 {_hold:f0} 秒");
            Ok(b.Over && b.Tick <= b.Setup.TimeLimit * C.HZ && _over == 1 && !_badEvent &&
               r.Time == b.T && r.Winner == b.Winner && r.Why == b.Why && !string.IsNullOrEmpty(r.Why),
               $"{key} 在时限内结算一次，事件与战报一致");
            int top = r.Teams.Count(t => t.Place == 1);
            Ok(r.Teams.Length == b.Teams && r.Sides.Length == b.Fac.Count &&
               r.Teams.All(t => t.Place > 0 && t.Place <= b.Teams && t.Sides.All(s => s.Place == t.Place && s.Team == t.Team) &&
                   t.Kills == t.Sides.Sum(s => s.Kills) && t.Lost == t.Sides.Sum(s => s.Lost)) &&
               (r.Winner == -1 ? top >= 2 : top == 1 && r.Winner >= 0 && r.Winner < r.Sides.Length &&
                    r.Sides[r.Winner].Place == 1 && r.Sides[r.Winner].OutAt < 0),
               $"{key} 队伍名次、胜方和损失核对");
            Ok(_first > 0 || _hold >= b.HoldTime, $"{key} 发生伤亡或达成守点胜利");
            Ok(!_badPoint && (_point != null) == (b.Brawl || key == "hold") &&
               (key != "hold" || b.DefTeam >= 0), $"{key} 据点模式、占领进度和守时合法");
        }
    }
}
