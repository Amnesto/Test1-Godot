using System;
using Era.Sim;

namespace Era.Bench;

// 两面冲锋、三队围攻，数的是战场上活人的实际位置，不能只看兵牌。
static class CrowdTest
{
    readonly record struct Scene(string Name, int N, string A = "gs_spa", string D = "gt_sac",
        int NA = 116, int ND = 150, float Gap = 16, Form FA = Form.Line, Form FD = Form.Line, bool Move = false);
    static readonly Scene[] Cases = [
        new("重步对冲", 1), new("重步合击", 3),
        new("枪线对冲", 1, "fr_line", "ru_line", 160, 158),
        new("散兵合击", 3, "gs_jav", "gt_pel", 32, 48, 46, Form.Skirm, Form.Skirm),
        new("追击散兵", 3, "gs_spa", "gt_pel", 116, 48, 16, Form.Line, Form.Skirm),
        new("骑兵合击", 3, "fr_hus", "ru_hus", 24, 48, 23),
        new("同点行军", 3, Move: true)
    ];
    static Battle Start(Scene scene, bool serial, int groups = 1)
    {
        int attackers = scene.N;
        var setup = new BattleSetup { Seed = 7, MapFile = Skirmish.Map("新奥尔良").Path, TimeLimit = 3600 };
        for (int i = 0; i < 2; i++)
        {
            string kind = i == 0 ? scene.A : scene.D;
            var f = new FactionSetup { Nation = kind[..2], Era = kind.StartsWith("g") ? "gp" : "nap", HomeZ = i == 0 ? -680 : 680, HomeDir = i == 0 ? 0 : C.PI };
            int n = i == 0 ? attackers : 1;
            for (int g = 0; g < groups; g++)
            for (int j = 0; j < n; j++)
                f.Units.Add(new UnitSetup { Kind = kind, Men = i == 0 ? scene.NA : scene.ND,
                    X = -100 + g * 200 + (j - .5f * (n - 1)) * scene.Gap, Z = i == 0 ? -27 : scene.Move ? 280 : 27,
                    Dir = f.HomeDir, Form = i == 0 ? scene.FA : scene.FD });
            setup.Factions.Add(f);
        }
        var b = new Battle(setup) { Serial = serial };
        foreach (var f in b.Fac) f.Cmd = null;
        for (int i = 0; i < groups * attackers; i++)
            b.Cmd(b.Units[i], scene.Move ? Order.Move(-100,27,true) : Order.Attack(groups * attackers + i / attackers, true, true));
        if (attackers == 1) b.Cmd(b.Units[groups], Order.Attack(0, true, true));
        return b;
    }

    static (int crowd, int near, int live, int peak) Count(Battle b)
    {
        int crowd = 0, near = 0, live = 0, peak = 0; var m = b.M; b.Grid.Build(m);
        for (int i = 0; i < m.N; i++)
        {
            if (!m.Here(i) || m.Stun[i] > b.T) continue;
            int n = 0; float d = 99; live++;
            float r0 = m.Mnt[i] == Mount.Horse ? 1.6f : 1, gap = m.Mnt[i] == Mount.Horse ? .8f : .45f;
            foreach (int j in b.Grid.Around(m.X[i], m.Z[i], r0))
            {
                if (i == j || !m.Here(j) || m.Stun[j] > b.T) continue;
                float x = m.X[i] - m.X[j], z = m.Z[i] - m.Z[j], r = x * x + z * z;
                if (r < r0 * r0) n++;
                d = MathF.Min(r, d);
            }
            peak = Math.Max(peak, n);
            if (n >= 6) crowd++;
            if (d < gap * gap) near++;
        }
        return (crowd, near, live, peak);
    }

    static int Test(Scene scene, bool trace)
    {
        var b = Start(scene, true); int close = 0, packed = 0, samples = 0, peak = 0;
        var hits = new int[b.Units.Count];
        while (b.T < 35 && !b.Over)
        {
            // 免得三队的冲锋气势就把对手吓跑，根本测不到接触。
            if (scene.FD == Form.Skirm && b.T < 15 || b.Units[0].Horse && b.T < 8) b.Units[^1].Morale = b.Units[^1].MoraleMax;
            b.Step(); b.Events.Clear();
            foreach (var u in b.Units) hits[u.Id] += u.Out.Blows.Count;
            if (b.Tick % 20 != 0 || b.T < 5) continue;
            var (crowd, near, live, high) = Count(b);
            if (b.T >= (scene.N == 1 || b.Units[0].Horse ? 8 : 15)) { close += near; packed += crowd; samples += live; peak = Math.Max(peak, high); }
            if (!trace) continue;
            Console.Write($"  {scene.Name} {b.T,4:0}秒 过近 {near,4} 密集 {crowd,4}/{live} 最多 {high,2} ");
            foreach (var u in b.Units) Console.Write($"  ({u.X + 100,4:0},{u.Z,4:0}) {u.N,3}人 乱{u.Dis:0.0} 打{hits[u.Id],3}");
            Console.WriteLine();
        }
        bool ok = samples > 0 && close < .25f * samples && packed < .12f * samples &&
                  peak <= 15 && (scene.Move || Array.TrueForAll(hits, n => n > 5)) && b.Bodies.Bad == 0;
        if (scene.Move)
        {
            float min = 999, near = 999, far = 0;
            foreach (var u in b.Fac[0].Units)
            {
                float d = M0.Hyp(u.X + 100, u.Z - 27); near = MathF.Min(near, d); far = MathF.Max(far, d);
                foreach (var v in b.Fac[0].Units) if (u != v) min = MathF.Min(min, M0.Hyp(u.X - v.X, u.Z - v.Z));
            }
            ok &= min > 9 && near < 1 && far < 24;
            Console.WriteLine($"行军最近两队相距 {min:0.0} 米，离指定点 {near:0.0} 至 {far:0.0} 米");
        }
        Console.WriteLine($"{(ok ? "通过" : "失败")} {scene.Name} 过近 {close * 100f / samples:0.0}% 身边另有六人以上 {packed * 100f / samples:0.0}% 最高 {peak} 人 挥击 {string.Join("/", hits)}");
        return ok ? 0 : 1;
    }

    static int Same()
    {
        // 至少八支队，碰撞和单兵行动都会走并行分支。
        var a = Start(Cases[1], true, 2); var b = Start(Cases[1], false, 2);
        for (int t = 0; t < C.HZ * 24; t++)
        {
            a.Step(); b.Step(); a.Events.Clear(); b.Events.Clear();
            for (int i = 0; i < a.M.N; i++)
                if (a.M.Alive[i] != b.M.Alive[i] || a.M.X[i] != b.M.X[i] || a.M.Z[i] != b.M.Z[i] || a.M.Dir[i] != b.M.Dir[i])
                { Console.WriteLine($"失败 第 {t} 刻第 {i} 人单线程和多线程不一致"); return 1; }
        }
        Console.WriteLine($"通过 {a.M.N} 人合击，单线程和多线程每刻坐标、朝向、伤亡相同");
        return 0;
    }

    static int Wide()
    {
        var s = new BattleSetup { MapFile = Skirmish.Map("阿拉曼").Path };
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var f = new FactionSetup { Nation = "ya", Era = "m2", HomeZ = sign * 900 };
            f.Units.Add(new UnitSetup { Kind = "ya_rif", X = sign * 920, Z = sign * 920, Form = Form.Loose });
            s.Factions.Add(f);
        }
        var b = new Battle(s); var m = b.M;
        b.Bodies.Step();
        for (int i = 0; i < m.N; i++)
            if (MathF.Abs(m.X[i]) < 850 || MathF.Abs(m.Z[i]) < 850 ||
                M0.Hyp(m.X[i] - m.Px[i], m.Z[i] - m.Pz[i]) > 2)
            { Console.WriteLine($"失败 第 {i} 人被挤到 ({m.X[i]:0},{m.Z[i]:0})"); return 1; }
        Console.WriteLine($"通过 边长 {b.Half * 2} 米地图两角的士兵位置正常");
        return 0;
    }

    public static int Run(string[] args)
    {
        Console.WriteLine("过近按步兵 45 厘米、骑兵 80 厘米计。密度半径分别为 1 米和 1.6 米。");
        int bad = 0;
        foreach (var c in Cases) bad += Test(c, args.Length > 0);
        return bad + Same() + Wide();
    }
}
