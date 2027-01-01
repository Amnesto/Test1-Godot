using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Era.Sim;

// 给界面用的查询：年代、国家、地图和它的名仗、当年的军队、军队的价钱和人数
public static partial class Skirmish
{
    // 历史上的一仗。Nat、Gens、SideNames、Must、Units 的下标都是“当年的第几方”；South 说哪一方在南边（第 0 个阵营）
    public sealed class Fame
    {
        public string Era, Name, MapId, Brief; public bool Hyp; public int Year, South, Attacker; public string[] Nat, Gens, SideNames, No; public Rule Rule; public Sky Sky = Sky.Clear; public float Ax = 1; public Dictionary<string, int>[] Must = [null, null]; public JsonElement[] Units = new JsonElement[2];
        public string[][] Allies = [[], []];
        // 只在套用战例时补足单独参战的一队。重复的是国家，每个席位独立配兵。
        public IEnumerable<string> Members(int team) => Allies[team].Length == 0
            ? Enumerable.Repeat(Nat[team], 1 + Allies[1 - team].Length)
            : Allies[team].Prepend(Nat[team]);
        public bool Matches(int team, IEnumerable<string> lineup) =>
            Members(team).Order(StringComparer.Ordinal).SequenceEqual(lineup.Order(StringComparer.Ordinal));
        public MapInfo Map => Skirmish.Map(MapId); public string When => (Year < 0 ? $"前 {-Year} 年" : $"{Year} 年") + (Hyp ? " · 推演" : "");
        public string SideName(int q) => SideNames[q] ?? GameDb.Get.Nat[Nat[q]].Name;
    }
    static Dictionary<string, Fame[]> _fame; static readonly object _fl = new();
    static Dictionary<string, Fame[]> Fames { get { lock (_fl) return _fame ??= J.E(GameDb.Get.Raw, "FAME").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(e => ReadFame(p.Name, e)).ToArray()); } }
    static Fame ReadFame(string era, JsonElement e)
    {
        JsonElement At(string k, int i) { var v = J.E(e, k); return v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > i ? v[i] : default; } string[] Two(string k) => [At(k, 0) is { ValueKind: JsonValueKind.String } a ? a.GetString() : null, At(k, 1) is { ValueKind: JsonValueKind.String } b ? b.GetString() : null];
        var f = new Fame { Era = era, Name = J.S(e, "n"), Hyp = J.I(e, "hyp") == 1, Brief = J.S(e, "brief"), MapId = J.S(e, "mapId"), Year = J.I(e, "y"), South = J.I(e, "me"), Attacker = J.S(e, "att") == "foe" ? 1 : 0, Nat = Two("nat"), Gens = Two("g"), SideNames = Two("sn"), No = J.Ss(e, "no"), Rule = J.S(e, "rule") == "hold" ? Rule.Hold : Rule.Meet, Sky = J.S(e, "wx") switch { "sun" => Sky.Sun, "dull" => Sky.Dull, "mist" => Sky.Mist, "rain" => Sky.Rain, "snow" => Sky.Snow, _ => Sky.Clear }, Ax = J.F(e, "ax", 1) };
        for (int i = 0; i < 2; i++)
        {
            if (At("allies", i) is { ValueKind: JsonValueKind.Array } allies) f.Allies[i] = allies.EnumerateArray().Select(q => q.GetString()).ToArray();
            f.Units[i] = At("hs", i); if (At("add", i) is { ValueKind: JsonValueKind.Object } a) f.Must[i] = a.EnumerateObject().ToDictionary(q => q.Name, q => q.Value.GetInt32());
        }
        return f;
    }
    // 名仗保留数据里的编号，界面按年份排序
    public static IReadOnlyList<Fame> Battles(string era) => Fames.GetValueOrDefault(era) ?? [];
    // 在这张地图上打过的名仗（每张图至少一仗）
    public static IEnumerable<Fame> Battles(MapInfo m) => Fames.Values.SelectMany(l => l).Where(f => f.MapId == m.Id);
    // 地图正好是当年的地方、两边正好是当年的双方：返回那一仗，q0 是第 0 个阵营当年是第几方。不是就返回 null
    public static Fame Famous(MapInfo m, IReadOnlyList<Side> s, out int q0)
    {
        q0 = 0;
        if (s.Count < 2 || s.Any(x => x.Era != s[0].Era)) return null;
        foreach (var f in Battles(s[0].Era))
        {
            if (f.MapId != m.Id) continue;
            if (s.Count == 2)
            {
                bool a = f.Nat[0] == s[0].Nation && f.Nat[1] == s[1].Nation;
                bool b = f.Nat[1] == s[0].Nation && f.Nat[0] == s[1].Nation;
                if (!a && !b) continue;
                q0 = a && b ? f.South : a ? 0 : 1;
                return f;
            }
            if (s.Count != f.Members(0).Count() + f.Members(1).Count() || Teams(s) != 2) continue;
            var teams = TeamOf(s);
            bool Same(int team, int q) => f.Matches(q, s.Where((_, i) => teams[i] == team).Select(x => x.Nation));
            if (Same(0, 0) && Same(1, 1)) return f;
            if (Same(0, 1) && Same(1, 0)) { q0 = 1; return f; }
        }
        return null;
    }
    // 和遭遇战页相同的初始购买。没有按战例、年份和对手增减的兵种。
    public static Dictionary<string, int> OpenArmy(string nation, string era, int funds, string preset, uint seed) =>
        Fill(new Buy { Nation = nation, Era = era, Funds = funds, Preset = preset }, seed);

    // 菜单背景也用独立盟国，以免演示画面把别国兵种混进主国部队。
    public static Options OpenBattle(Fame f, uint seed, int funds)
    {
        var o = new Options { Map = f.Map, Seed = seed, Rule = f.Rule, Sky = f.Sky };
        foreach (int q in new[] { f.South, 1 - f.South })
        {
            bool attack = f.Rule == Rule.Hold && f.Attacker == q;
            int budget = attack ? (int)MathF.Round(funds * f.Ax) : funds;
            foreach (var n in f.Members(q))
                o.Sides.Add(new Side { Nation = n, Era = f.Era, Team = q, Funds = budget, Attacker = attack,
                    Army = OpenArmy(n, f.Era, budget, "bal", seed * 31 + (uint)o.Sides.Count) });
        }
        return o;
    }

    // 以下两国限定编制只用于对照旧版历史样本。
    public static Options Historic(Fame f, uint seed = 1, int funds = 10000, string preset = "bal")
    {
        var o = new Options { Map = f.Map, Seed = seed, Rule = f.Rule, Sky = f.Sky }; for (int i = 0; i < 2; i++) { int q = i == 0 ? f.South : 1 - f.South; bool att = f.Rule == Rule.Hold && f.Attacker == q; o.Sides.Add(new Side { Nation = f.Nat[q], Era = f.Era, Preset = preset, Funds = att ? (int)(funds * f.Ax) : funds, Attacker = att }); }
        for (int i = 0; i < 2; i++) o.Sides[i].Army = HistoricArmy(f, i == 0 ? f.South : 1 - f.South, seed * 31 + (uint)i, o.Sides[i].Funds, preset); return o;
    }
    public static Dictionary<string, int> HistoricArmy(Fame f, int q, uint seed, int funds = 10000, string preset = "bal") => Fill(new Buy { Nation = f.Nat[q], Era = f.Era, Foes = [f.Nat[1 - q]], Funds = funds, Preset = preset, No = f.No, Must = f.Must[q] }, seed);
    // 攻方在这张图上多带几成（网页版 ax）：只对当年那个年代的仗算
    public static float AttackerExtra(MapInfo m, string era) => Battles(era).FirstOrDefault(f => f.MapId == m.Id)?.Ax ?? 1;

    // 界面列表
    public static Era[] Eras => GameDb.Get.Eras; public static IEnumerable<Nation> Nations(string era) => GameDb.Get.Nations(era);
    static readonly Dictionary<string, (string a, string b)> Duo = new() { ["bz"] = ("eg", "ht"), ["ia"] = ("ji", "cu"), ["gp"] = ("gk", "pe"), ["rr"] = ("ro", "ca"), ["re"] = ("ri", "de"), ["dis"] = ("es", "az"), ["tyw"] = ("sw", "hr"), ["syw"] = ("px", "au"), ["nap"] = ("fr", "gb"), ["em"] = ("nm", "ag"), ["hm"] = ("cr", "ay"), ["lm"] = ("en", "fq"), ["in"] = ("us", "cs"), ["bx"] = ("bx", "zu"), ["ww"] = ("wb", "wd"), ["w2"] = ("xb", "xd"), ["c6"] = ("va", "vn"), ["c8"] = ("za", "zr"), ["m0"] = ("ua", "ur"), ["m2"] = ("ya", "yr") };
    public static (string a, string b) DefaultPair(string era) => Duo.TryGetValue(era, out var d) ? d : (GameDb.Get.Nations(era).First().Key, GameDb.Get.Nations(era).Last().Key);

    // 军队的账
    public static int CostOf(IReadOnlyDictionary<string, int> army) { int s = 0; foreach (var (k, n) in army) s += GameDb.Get.Kind[k].Cost * n; return s; }
    public static int CountOf(IReadOnlyDictionary<string, int> army) { int s = 0; foreach (var n in army.Values) s += n; return s; }
    public static int MenOf(IReadOnlyDictionary<string, int> army, float size = 1) { int s = 0; foreach (var (k, n) in army) { var K = GameDb.Get.Kind[k]; if (K.Cls is not (Cls.Veh or Cls.Air)) s += MenOf(K, size) * n; } return s; } // 车和飞机里的人不算
    // 这支军队哪儿不合规矩，没有就返回 null
    public static string WrongArmy(Side s, IReadOnlyList<Side> all = null)
    {
        if (s.Army is not { } a || CountOf(a) == 0) return "还没有选部队"; int cap = MaxUnits(GameDb.Get.Era[s.Era]); if (CountOf(a) > cap) return $"最多 {cap} 支部队"; if (CostOf(a) > s.Funds) return $"超支 {CostOf(a) - s.Funds}"; var K = Kinds(s, all).Select(k => k.Id).ToHashSet(); foreach (var (k, n) in a) if (n > 0 && !K.Contains(k)) return $"这一仗用不了{GameDb.Get.Kind[k].Label}"; return null;
    }

    // ---- 番号 ----
    static readonly string[] Own = ["ec_whit", "ec_drag", "jn_noda", "jn_sohe"];                    // 有自己固定番号的，不换成当年的
    // 当年到场的是哪几家：H 是名仗里这一方的番号表
    static string Muster(JsonElement H, Kind k, int j)
    {
        if (H.ValueKind != JsonValueKind.Object) return null; string cls = k.Cls switch { Cls.Inf => "inf", Cls.Cav => "cav", Cls.Art => "art", Cls.Veh => "veh", Cls.Air => "air", _ => "gen" }; var h = J.Ss(H, k.Id); if (h.Length == 0 && Array.IndexOf(Own, k.Id) < 0) { h = J.Ss(H, cls); if (h.Length == 0 && cls != "inf") h = J.Ss(H, "inf"); } if (h.Length == 0) return null;
        var N = GameDb.Get.Nat[k.Nat].Names(k.Id); string a = N.Length > 0 ? string.Join(' ', N[0].Split(' ').Skip(1)) : "", b = h[j % h.Length]; int n = j / h.Length + 1; var m = Regex.Match(a, @"^(第?)(.*?)(\d+)(.*)$"); return m.Success ? $"{b} {(m.Groups[1].Value != "" ? (k.Cls == Cls.Cav ? "骑兵" : k.Label) + "第" : m.Groups[2].Value)}{n}{m.Groups[4].Value}" : b + " " + a + (n > 1 ? " " + n : "");
    }
    // 第 j 支同类部队叫什么。同一个国家出现 m 次，第 c 次从名单的第 c 段取起
    static string NameOf(string nat, Kind k, int j, int c, int m)
    {
        var P = GameDb.Get.Nat[nat].Names(k.Id); if (P.Length == 0) return k.Label + (j > 0 ? $" {j + 1}" : ""); string b = P[(j + (c * P.Length + m - 1) / m) % P.Length]; int r = j / P.Length; return r == 0 ? b : Regex.Replace(b, @" ?(\d)(营|连队)$", "") + $" {r + 1}{(k.Cls == Cls.Art ? "排" : k.Cls == Cls.Cav ? "中队" : "营")}";
    }
}
