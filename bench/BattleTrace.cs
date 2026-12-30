using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Sim;

namespace Era.Bench;

// 用校准程序的开局追踪每一队的命令和火力。不写校准表。
// battletrace 廊坊 1 [采样间隔秒] [最多秒数] [events] [compare]。间隔为 0 时不打印逐队快照。
public static class BattleTrace
{
    sealed class Detail
    {
        public int Shots, Aimed, Ready, Moving, Guns, Can, Duds, Air, Skipped;
        public bool Spent;
        public float First = -1, Break = -1, Distance;
        public readonly Dictionary<int,int> Ammo = [];
    }

    public static int Run(string[] a)
    {
        bool events = false, compare = false;
        while (a.Length > 1 && a[^1] is "events" or "compare")
        {
            if (a[^1] == "events") events = true; else compare = true;
            a = a[..^1];
        }
        int Arg(int i, int d) => a.Length <= i ? d : int.TryParse(a[i], out int v) ? v : -1;
        int seed = Arg(1, 1), every = Arg(2, 0), limit = Arg(3, 1205);
        if (a.Length is < 1 or > 4 || seed < 0 || every < 0 || limit < 1 || limit > int.MaxValue / C.HZ || every > int.MaxValue / C.HZ)
        { Console.WriteLine("battletrace 地图编号 [种子] [采样间隔秒] [最多秒数] [events] [compare]"); return 1; }
        foreach (var file in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "setup_*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var e in doc.RootElement.EnumerateArray())
                if (J.S(e, "id") == a[0] && J.I(e, "seed") == seed)
                {
                    var b = new Battle(Calib.SetupOf(e, Calib.BattleSeed(seed))) { Serial = true };
                    JsonElement web = default;
                    if (compare)
                    {
                        web = Baseline(e);
                        if (web.ValueKind == JsonValueKind.Undefined)
                        { Console.WriteLine($"没有对应的网页记录 {a[0]} {seed}"); return 1; }
                        var units = web.GetProperty("units");
                        if (units.GetArrayLength() != b.Units.Count ||
                            b.Units.Any(u => units[u.Id][0].GetInt32() != u.Fac || units[u.Id][1].GetString() != u.Kind || units[u.Id][2].GetInt32() != u.N0))
                        { Console.WriteLine($"网页和本地编队不符 {a[0]} {seed}"); return 1; }
                    }
                    RunOne(b, every, limit, events, web);
                    return 0;
                }
        }
        Console.WriteLine($"没有记录 {a[0]} {seed}");
        return 1;
    }

    static JsonElement Baseline(JsonElement setup)
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "bat*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var w in doc.RootElement.EnumerateArray())
                if (J.S(w, "era") == J.S(setup, "era") && J.S(w, "id") == J.S(setup, "id") && J.I(w, "seed") == J.I(setup, "seed"))
                    return w.Clone();
        }
        return default;
    }

    // 只在网页确有记录的时刻对照。各编队击倒数按编制归类，包含该队的所有武器。
    static void Compare(Battle b, JsonElement line)
    {
        foreach (var f in b.Fac)
        {
            int Count(Cls c) => f.Units.Where(u => u.Cls == c).Sum(u => u.Kills);
            int mortar = f.Units.Where(u => u.Cls == Cls.Art && u.K.Mo).Sum(u => u.Kills);
            Console.WriteLine($"对照 {line[0]}秒 方{f.I} 战力 {line[1 + f.I].GetSingle():0.00}/{f.Str:0.00} " +
                $"在队 {line[3 + f.I]}/{f.Units.Sum(u => u.N)} 本地累计击倒 车{Count(Cls.Veh)} 空{Count(Cls.Air)} " +
                $"炮组{Count(Cls.Art)}（含迫击炮组{mortar}） 步{Count(Cls.Inf)} 骑{Count(Cls.Cav)}");
        }
    }

    static void FinalKills(Battle b, JsonElement web)
    {
        var units = web.GetProperty("units");
        static string Group(Unit u) => u.Cls switch
        {
            Cls.Veh => "车辆", Cls.Inf => "步兵", Cls.Cav => "骑兵", Cls.Air => "航空",
            Cls.Art when u.K.Mo => "迫击炮组", Cls.Art when u.K.Mg => "机枪组",
            Cls.Art => "其他炮组", _ => "指挥部"
        };
        foreach (var f in b.Fac)
        {
            var kills = f.Units.GroupBy(Group).Select(g => $"{g.Key} {g.Sum(u => units[u.Id][5].GetInt32())}/{g.Sum(u => u.Kills)}");
            Console.WriteLine($"各自终局击倒 方{f.I} {string.Join("  ", kills)}");
        }
    }

    static void RunOne(Battle b, int every, int limit, bool events, JsonElement web)
    {
        bool compare = web.ValueKind != JsonValueKind.Undefined;
        var lines = compare ? web.GetProperty("line").EnumerateArray().ToArray() : [];
        int next = 0;
        if (compare) Console.WriteLine($"对照按网页/本地显示。网页终局 {J.F(web, "t"):0.0}秒 胜方 {J.I(web, "win", -1)}（2 表示双方都垮）");
        bool firstLoss = true;
        if (events)
            foreach (var f in b.Fac)
            {
                int inside = 0, spotted = 0;
                foreach (var u in f.Units)
                {
                    if (!u.Fights) continue;
                    if (b.Fac.Any(g => g.Team != f.Team && b.Sight.Known(g.I, u) <= 0)) spotted++;
                    int count = 0;
                    for (int i = u.O; i < u.O + u.N0; i++) if (b.M.In[i] >= 0) count++;
                    if (count == 0) continue;
                    inside += count;
                    Console.WriteLine($"0.0 驻屋 {u.Id} {u.Kind} 位置 {u.X:0},{u.Z:0} 进屋 {count}/{u.N}");
                }
                Console.WriteLine($"0.0 {f.Name} 进屋 {inside} 人，敌方开局发现 {spotted} 支");
            }
        var row = b.Units.Select(u => new Detail()).ToArray();
        var mood = new string[b.Fac.Count];
        var orders = b.Units.Select(u => u.Order).ToArray();
        if (every > 0) Console.WriteLine("秒 队 兵种 状态 命令 阵形 x z 余人 士气 压制 目标 距离 累计发射 击倒");
        while (!b.Over && b.Tick < limit * C.HZ)
        {
            b.Step();
            if (next < lines.Length && b.Tick == lines[next][0].GetInt32() * C.HZ) Compare(b, lines[next++]);
            if (events)
            {
                if (firstLoss && b.Fac.Any(f => f.Lost > 0))
                {
                    Console.WriteLine($"{b.T:0.0} 首次伤亡");
                    firstLoss = false;
                }
                foreach (var f in b.Fac)
                {
                    if (f.Cmd is not Chief c || b.Tick % C.HZ != 0 || mood[f.I] == c.Mood) continue;
                    mood[f.I] = c.Mood;
                    Console.WriteLine($"{b.T:0.0} 指挥 {f.Name} {mood[f.I]} 预计损失 {c.Odds.grim:0.00} 对方 {c.Odds.bite:0.00}");
                }
                foreach (var u in b.Units)
                {
                    ref var prev = ref orders[u.Id];
                    var o = u.Order;
                    if (u.Fights && (o.T != prev.T || o.Target != prev.Target || o.Charge != prev.Charge || o.Run != prev.Run ||
                        o.T == Ord.Move && (o.X != prev.X || o.Z != prev.Z)))
                        Console.WriteLine($"{b.T:0.0} 命令 {u.Id} {u.Kind} {o.T} 目标 {o.Target} 冲锋 {u.Charge} 跑 {u.Run} 位置 {o.X:0},{o.Z:0} 自选目标 {u.Tgt?.Id ?? -1}");
                    prev = o;
                }
            }
            foreach (var ev in b.Events)
            {
                if (ev.T == EvT.Airburst && ev.A >= 0) row[ev.A].Air++;
                if (ev.T == EvT.Gun && ev.S == "can") row[ev.A].Can++;
                if (!events) continue;
                if (ev.T == EvT.Charge) Console.WriteLine($"{b.T:0.0} 冲击 {ev.A} 对 {ev.B} 士气损失 {ev.F:0.0}");
                if (ev.T is EvT.General or EvT.Rally) Console.WriteLine($"{b.T:0.0} {ev.T} {ev.A}");
                if (ev.T == EvT.Break)
                {
                    var u = b.Units[ev.A];
                    var why = u.Ledger.Select((v, i) => (v, i)).Where(p => p.v >= 1).OrderByDescending(p => p.v);
                    Console.WriteLine($"{b.T:0.0} 溃退 {u.Id} {u.Kind} {u.N}/{u.N0} 近期士气损失 " +
                        string.Join(' ', why.Select(p => $"{(Why)p.i}={p.v:0.0}")));
                }
            }
            b.Events.Clear();
            foreach (var u in b.Units)
            {
                var r = row[u.Id];
                if (u.State is UState.Rout or UState.Gone && r.Break < 0) r.Break = b.T;
                if (u.Fights)
                {
                    if (u.Speed > .15f) r.Moving++;
                    if (u.Tgt != null) r.Aimed++;
                    // 弹尽的炮组仍能跟踪目标，不能把等待补给的时间算作有弹未射。
                    bool spent = u.Brain is SquadBrain { Piece: { } a } ? a.Rounds <= 0 : u.Spent;
                    if (events && spent && !r.Spent && u.Cls == Cls.Art)
                        Console.WriteLine($"{b.T:0.0} 弹尽 {u.Id} {u.Kind}");
                    r.Spent = spent;
                    if (u.CanFire && !spent) r.Ready++;
                    if (u.Guns != null) foreach (var g in u.Guns)
                    {
                        if (g.Set && !g.Moving && !g.Dead && g.Crew > 0) r.Guns++;
                        if (u.CanFire && !spent && g.Set && g.Tm <= 0 && g.Crew > 0 && !g.Dead && !g.Moving) r.Skipped++;
                    }
                }
                foreach (var s in u.Out.Shots)
                {
                    r.Shots++;
                    if (r.First < 0) r.First = b.T;
                    if (s.Dud) r.Duds++;
                    r.Distance += u.TgtD;
                    r.Ammo[s.Ammo] = r.Ammo.GetValueOrDefault(s.Ammo) + 1;
                }
                if (every > 0 && b.Tick % (every * C.HZ) == 0 && u.Here)
                    Console.WriteLine($"{b.T:0} {u.Id} {u.Kind} {u.State} {u.Order.T} {u.Form} {u.X:0} {u.Z:0} {u.N} {u.Morale:0} {u.Sup:0} {u.Tgt?.Id ?? -1} {u.TgtD:0} {r.Shots} {u.Kills}");
            }
        }
        Console.WriteLine($"{b.Setup.Title} {b.Seed} {b.T:0.0}秒 胜方 {b.Winner} {b.Why}");
        if (compare && b.Over) FinalKills(b, web);
        foreach (var f in b.Report().Sides)
            Console.WriteLine($"{f.Nation} 倒下{f.Lost}/{f.Men} 伤因 {string.Join('/', f.Causes)} 误伤友方{f.Own}");
        Console.WriteLine("队 兵种 余人 击倒 误伤 初射秒 溃退秒 移动秒 有目标秒 可射秒 放列门秒 待发门秒 发射 均距 霰弹 哑弹 空炸 弹种");
        foreach (var u in b.Units)
        {
            var r = row[u.Id];
            var ammo = string.Join(' ', r.Ammo.Select(k => $"{b.Ph.Ammo[k.Key].Key}={k.Value}"));
            Console.WriteLine($"{u.Id} {u.Kind} {u.N} {u.Kills} {b.TallyOf(u.Id).Own} {r.First:0.0} {r.Break:0.0} {r.Moving*C.DT:0} {r.Aimed*C.DT:0} {r.Ready*C.DT:0} {r.Guns*C.DT:0} {r.Skipped*C.DT:0} {r.Shots} {r.Distance/Math.Max(1,r.Shots):0} {r.Can} {r.Duds} {r.Air} {ammo}");
        }
    }
}
