using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AiTest
{
    // 开局检查和整场检查共用真实部队与正常时限，保留末段冲刺时机。
    static void Orders(string only, int seconds, uint seed, int funds, bool log, bool full = false)
    {
        (string key, string[] sides)[] cases = [
            ("old", [Duo("nap"), Duo("nap", true)]),
            ("modern", [Duo("w2"), Duo("w2", true)]),
            ("mixed", ["ro:rr", "xd:w2"]),
            ("team", ["fr:nap/0", "gb:nap/1", "xb:w2/0", "xd:w2/1"]),
            ("four", [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[2 * i + 1].Key, i % 2 == 1) + "/" + i % 2)]),
            ("brawl", ["ro:rr", "fr:nap", "xd:w2"]),
            ("eight", [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[2 * i].Key))])
        ];
        if (full) cases = [.. cases,
            ("hold", ["fr:nap/0", "gb:nap/1", "xb:w2/0", "xd:w2/1"]),
            ("trio", ["fr:nap/0", "gb:nap/1", "xb:w2/0", "xd:w2/1", "ro:rr/2", Duo("c8") + "/2"])
        ];
        if (only == "all") only = "";
        if (only != "" && only.Split(',').Any(k => !cases.Any(c => c.key == k)) || (full ? funds < 0 : seconds <= 0 || funds <= 0))
        {
            Ok(false, "case 可选 " + string.Join(",", cases.Select(c => c.key)) + (full ? "，funds 不能为负" : "，s 和 funds 必须为正数")); return;
        }
        foreach (var (key, sides) in cases)
        {
            if (only != "" && !only.Split(',').Contains(key)) continue;
            var o = Opt("", key == "hold" ? Rule.Hold : Rule.Meet, 20, seed, sides);
            if (funds > 0) foreach (var side in o.Sides) side.Funds = funds;
            var b = new Battle(Skirmish.Build(o)) { Serial = true };
            Console.WriteLine($"{key}  {o.Map.File}  seed={seed}  funds={o.Sides[0].Funds}  {string.Join(" ", sides)}  {b.Units.Count} 支部队");
            if (b.Fac.Any(f => f.Cmd is not Chief { Auto: true } || !f.Units.Any(u => u.Cls != Cls.Gen)) ||
                b.Units.Any(u => u.Brain is Bot || u.Brain.GetType().Name == "IdleBrain"))
            {
                Ok(false, $"{key} 缺真实指挥官、作战部队或兵种模块"); continue;
            }
            var chiefs = b.Fac.Select(f => (Chief)f.Cmd).ToArray();
            var first = new float[chiefs.Length];
            var watch = new OrderWatch(b, log);
            b.Carriers.Insert(0, watch);
            var eye = new Eye[b.Units.Count];
            int active = 0;
            var match = full ? new MatchWatch(b) : null;
            float limit = full ? b.Setup.TimeLimit : seconds;
            while (!b.Over && b.Tick < limit * C.HZ)
            {
                b.Step(); match?.Step(); b.Events.Clear();
                foreach (var c in chiefs)
                {
                    if (c.Sent > 0 && first[c.F.I] == 0) first[c.F.I] = b.T;
                    if (c.Foe >= 0 && (c.Foe >= b.Fac.Count || !b.Foe(c.F.I, (byte)c.Foe)))
                        watch.Invalid.Add($"阵营 {c.F.I} 选择对手 {c.Foe}");
                    else if (c.CrossEraTactics && (c.Foe < 0 || c.F.Era == b.Fac[c.Foe].Era))
                        watch.Invalid.Add($"阵营 {c.F.I} 对 {c.Foe} 误用跨代打法");
                }
                if (b.Tick % C.HZ != 0) continue;
                foreach (var u in b.Units.Where(u => u.Fights))
                {
                    active++; eye[u.Id].Look(b, u);
                    if (u.Order.T == Ord.Attack) watch.Target(u, u.Order);
                }
            }
            match?.Check(key, chiefs);
            float flips = eye.Sum(e => e.Flips) / MathF.Max(1, active / 60f);
            Console.WriteLine($"  {b.T:f0} 秒，各方接受命令 {string.Join("/", chiefs.Select(c => c.Sent))}，步骑炮拒绝 {watch.Rejected}，每队每分钟来回变 {flips:f2} 次");
            Console.WriteLine("  各方首令秒数 " + string.Join("/", first.Select(t => t == 0 ? "未发令" : t.ToString("f2"))));
            foreach (var s in watch.Invalid.Take(8)) Console.WriteLine("  " + s);
            Ok(chiefs.All(c => c.Sent > 0), $"{key} 每方均有命令被接受");
            Ok(watch.Invalid.Count == 0, $"{key} 敌我、跨代打法和同刻命令检查，异常 {watch.Invalid.Count} 项");
            Ok(flips < .35f, $"{key} 每队每分钟来回变少于 0.35 次");
        }
    }

    // Battle.Give 只把步骑炮送进 Carriers。按原顺序先问运输模块，再问真实部队，仅记录实际接受的命令。
    // 车、飞机的发令数由 Chief.Sent 统计，目标和反复变向在每秒采样时一同检查。
    sealed class OrderWatch(Battle b, bool log) : ICarrier
    {
        readonly (int tick, Order order)[] _last = new (int, Order)[b.Units.Count];
        public readonly HashSet<string> Invalid = [];
        public int Rejected;

        public void Target(Unit u, Order o)
        {
            if (o.Target < 0 || o.Target >= b.Units.Count || !b.Foe(u, b.Units[o.Target]))
                Invalid.Add($"{u.Id} {u.Kind} 攻击 {o.Target}");
        }

        public bool? Ride(Unit u, in Order o)
        {
            bool? ride = null;
            for (int i = 1; i < b.Carriers.Count && !ride.HasValue; i++) ride = b.Carriers[i].Ride(u, o);
            bool ok = ride ?? u.Brain.Cmd(o);
            if (log) Console.WriteLine($"  {b.T:f2} {u.Fac}/{u.Id} {u.Kind} {o.T} ({o.X:f0},{o.Z:f0}) 目标 {o.Target} {(ok ? "接受" : "拒绝")}");
            if (!ok) { Rejected++; return false; }
            if (o.T == Ord.Attack) Target(u, o);
            if (o.T is not (Ord.Move or Ord.Attack or Ord.Bomb or Ord.Garrison or Ord.Halt)) return true;
            var (tick, last) = _last[u.Id];
            // 先停再走可能是取消旧命令。刚发出的行动立刻被叫停，才算被抵消。
            if (tick == b.Tick && last.T != Ord.Halt && (last.T != o.T || last.Target != o.Target || last.House != o.House ||
                                   last.Charge != o.Charge ||
                                   M0.Hyp(last.X - o.X, last.Z - o.Z) > 1))
                Invalid.Add($"{b.T:f2} 秒 {u.Id} {u.Kind} 同刻收到 {last.T} 和 {o.T}");
            _last[u.Id] = (b.Tick, o);
            return true;
        }
    }
}
