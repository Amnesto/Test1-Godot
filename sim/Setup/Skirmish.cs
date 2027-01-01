using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Era.Sim;

public sealed class MapInfo { public int I; public string File, Id, Text, Style; public bool Ww; public int Houses; public string Path => System.IO.Path.Combine(Paths.Data, "land", File + ".land"); }

// 遭遇战和大乱斗的设置。界面填 Options，Build 变成 BattleSetup。买兵、摆阵的正式算法在 Skirmish.*.cs
public static partial class Skirmish
{
    public sealed class Side { public string Nation, Era, Name; public int Team = -1; public bool Human; public int Funds = 10000; public float Skill = 1, Size = 1; public string Preset = "bal"; public Dictionary<string, int> Army; public bool Attacker; } // Army 为空就自动买
    public sealed class Options { public MapInfo Map; public uint Seed = 1; public Rule Rule; public float Minutes = 20; public Sky Sky = Sky.Clear; public float Hour = 12; public readonly List<Side> Sides = []; public string Story; } // Story 历史战役的代号：照当年的序列和位置摆，不买兵
    public static readonly (float r, float g, float b)[] Palette = [(.20f, .45f, .95f), (.90f, .22f, .18f), (.20f, .70f, .30f), (.95f, .75f, .15f), (.62f, .30f, .85f), (.15f, .75f, .78f), (.95f, .50f, .15f), (.85f, .85f, .88f)];

    static MapInfo[] _maps;
    public static MapInfo[] Maps => _maps ??= JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Paths.Data, "land", "maps.json"))).RootElement.EnumerateArray().Select((e, i) => new MapInfo { I = i, File = J.S(e, "f"), Id = J.S(e, "id"), Text = J.S(e, "t"), Style = J.S(e, "st"), Ww = J.B(e, "ww"), Houses = J.I(e, "hs") }).ToArray();
    public static MapInfo Map(string key) => Maps.First(m => m.File == key || m.Id == key);
    public static int MaxUnits(Era e) => e.Modern ? 26 : 16;
    public static int MenOf(Kind k, float size) => k.Modern ? Math.Max(1, k.Men) : k.Cls == Cls.Gen ? 9 : k.Cls == Cls.Art ? Math.Max(2, (int)MathF.Round(4 * size)) * 6 : Math.Max(k.Big != BigK.No ? 3 : 20, (int)MathF.Round(k.Men * size));

    // 自动买兵：兵种 → 几个编队
    public static Dictionary<string, int> Fill(Side s, IReadOnlyList<Side> all, uint seed) { Dictionary<string, int> r = null; FillX(s, all, seed, ref r); return r ?? Simple(s); }
    static partial void FillX(Side s, IReadOnlyList<Side> all, uint seed, ref Dictionary<string, int> r);
    // 摆阵：给每个编队定位置、朝向、队形、进驻的房屋
    static partial void DeployX(Options o, BattleSetup b, ref bool done);

    // 一共几队：Team 是 -1 的各算一队
    public static int Teams(IReadOnlyList<Side> all) => all.Select((s, i) => s.Team < 0 ? 1000 + i : s.Team).Distinct().Count();

    public static BattleSetup Build(Options o)
    {
        if (o.Story != null) return Story.Of(o.Story).Build(o); var db = GameDb.Get; var b = new BattleSetup { MapFile = o.Map.Path, Title = o.Map.Id, Seed = o.Seed, Rule = Teams(o.Sides) > 2 ? Rule.Brawl : o.Rule, TimeLimit = o.Minutes * 60, Sky = o.Sky, Hour = o.Hour, Night = o.Hour < 5.5f || o.Hour > 19.5f }; int n = o.Sides.Count;
        for (int i = 0; i < n; i++)
        {
            var s = o.Sides[i]; float a = C.TAU * i / n, hx = MathF.Sin(a) * 680, hz = MathF.Cos(a) * 680; var c = Palette[i % 8]; var f = new FactionSetup { Nation = s.Nation, Era = s.Era, Name = s.Name ?? db.Nat[s.Nation].Name, Team = s.Team, Human = s.Human, HomeX = hx, HomeZ = hz, HomeDir = MathF.Atan2(-hx, -hz), Skill = s.Skill, R = c.r, G = c.g, B = c.b, Attacker = s.Attacker }; b.Factions.Add(f);
            var army = s.Army ?? Fill(s, o.Sides, o.Seed * 31 + (uint)i); var gen = db.Nat[s.Nation].Gens; if (gen.Length > 0 && db.Kind.TryGetValue(gen[0], out var gk)) f.Units.Add(new UnitSetup { Kind = gk.Id, Name = gen.Length > 1 ? gen[1] : null, Men = gk.Modern ? 6 : 9 });
            foreach (var (k, m) in army) { var K = db.Kind[k]; var names = db.Nat[s.Nation].Names(k); for (int j = 0; j < m; j++) f.Units.Add(new UnitSetup { Kind = k, Men = MenOf(K, s.Size), Name = names.Length > 0 ? names[j % names.Length] + (j >= names.Length ? " " + (j / names.Length + 1) : "") : null }); }
        }
        bool done = false; DeployX(o, b, ref done); if (!done) Plain(b); return b;
    }

    // 以下是临时做法：正式算法写好以后只当后备
    static Dictionary<string, int> Simple(Side s) { var db = GameDb.Get; var r = new Dictionary<string, int>(); float left = s.Funds; var ks = db.KindsOf(s.Nation, s.Era).Where(k => k.Cost > 0).ToArray(); int n = 0, max = MaxUnits(db.Era[s.Era]); for (int i = 0; n < max && i < 200; i++) { var k = ks[i % ks.Length]; if (k.Cost > left) continue; left -= k.Cost; r[k.Id] = r.GetValueOrDefault(k.Id) + 1; n++; } return r; }
    static void Plain(BattleSetup b)
    {
        foreach (var f in b.Factions) { float c = MathF.Cos(f.HomeDir), s = MathF.Sin(f.HomeDir), cx = f.HomeX * .5f, cz = f.HomeZ * .5f; int i = 0, per = Math.Max(1, (int)MathF.Ceiling(f.Units.Count / 3f)); foreach (var u in f.Units) { float a = (i % per - (per - 1) / 2f) * 62, d = -(i / per) * 40; u.X = Math.Clamp(cx + c * a + s * d, -580, 580); u.Z = Math.Clamp(cz - s * a + c * d, -580, 580); u.Dir = f.HomeDir; i++; } }
    }
}
