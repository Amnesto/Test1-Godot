using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Era.Sim.Sea;

// 海战两个配置页存下来的东西，和它们怎么变成一场仗。读回来的存档什么样都可能有：先 Fix，修好的一定能直接开战
public sealed class SeaSide { public string Nat, Era, Pre = "bal"; public int Team = -1, Funds = 6000, Color, Form; public bool Human; public float Skill = 1; public Dictionary<string, int> Army; }
public static class SeaOpt // 选项表
{
    public const string Trafalgar = "trafalgar"; public static readonly (int v, string t)[] Funds = [(4000, "4,000"), (6000, "6,000"), (9000, "9,000"), (13000, "13,000")], FundsAll = [(3000, "3,000"), .. Funds], Times = [(80, "80 分钟"), (120, "2 小时"), (180, "3 小时")];
    public static readonly (float v, string t)[] Dist = [(.62f, "近"), (1, "标准"), (1.5f, "远")], Wind = [(-1, "按海图"), (5, "微风 5 节"), (10, "和风 10 节"), (17, "劲风 17 节")], Hours = [(-1, "按海图"), (6, "清晨"), (12, "中午"), (18.6f, "黄昏"), (22.5f, "夜晚")], Skills = [(.55f, "从容"), (1, "标准"), (1.35f, "严酷")];
    public static readonly (string v, string t)[] Skies = [("", "按海图"), ("Sun", "晴天"), ("Clear", "晴间多云"), ("Dull", "阴天"), ("Mist", "薄雾"), ("Rain", "下雨"), ("Snow", "下雪")]; public static readonly (int v, string t)[] Forms = [((int)SeaForm.Auto, "自动"), ((int)SeaForm.Line, "一字纵列"), ((int)SeaForm.Two, "两路纵队"), ((int)SeaForm.Abreast, "横队"), ((int)SeaForm.Wedge, "楔形")];
    // 难度的档位和陆战共用（.55 1 1.35），海战里乘在船员本事上的是这个：只动人，不动射程、装填
    public static float SkillOf(float v) => v < .9f ? .86f : v > 1.1f ? 1.12f : 1; public static int DefFunds(int sides) => SeaSkirmish.Funds(sides);
    static float Near(float v, (float v, string t)[] a, float def) => float.IsFinite(v) && a.Any(q => MathF.Abs(q.v - v) < .01f) ? a.First(q => MathF.Abs(q.v - v) < .01f).v : def;
    public static void Fix(ref string sky, ref float hour, ref float wind, ref float dist, ref int min) { string s = sky; if (s == null || !Skies.Any(q => q.v == s)) sky = ""; hour = Near(hour, Hours, -1); wind = Near(wind, Wind, -1); dist = Near(dist, Dist, 1); int m = min; if (!Times.Any(q => q.v == m)) min = 120; }
    public static float Skill(float v) => Near(v, Skills, 1); public static bool Form(int f) => Forms.Any(q => q.v == f);

    public const string Modern = "m0", Recent = "m2";
    public static bool ModernEra(string era) => era is Modern or Recent;
    public static string ShortEra(string era) => era == Modern ? "2000 年代" : GameDb.Get.Era[era].Name;
    public static string EraTip(string era) => era == Recent ? "2020 至 2026 年，美、英、俄、中、乌、伊六国舰队。福特级搭载 F-35C，山东舰搭载歼-15。年份用于自动配舰，手动可选全部舰型。" : era == Modern ? "2001 至 2010 年，美、英、俄、中四国舰队。六场假想推演可按年份自动配舰，也可手选这个年代的全部舰型。" : GameDb.Get.Era[era].Tip;
    public static bool Drill(SeaMapDef m) => m.Eras is [Modern or Recent] || m.Raw.ValueKind == System.Text.Json.JsonValueKind.Object && J.B(m.Raw, "drill");
    public static string When(SeaMapDef m) => m.Year == 0 ? "" : Year(m.Year) + (Drill(m) ? " · 假想推演" : "");
    public static SeaMapDef[] Maps(string era) => [.. SeaDb.Get.Maps.Where(m => Array.IndexOf(m.Eras, era) >= 0)];
    public static SeaMapDef Home(string era) { var L = Maps(era); string n = SeaTxt.W("HOME." + era); return L.FirstOrDefault(m => m.Name == n) ?? L.FirstOrDefault() ?? SeaDb.Get.Maps[0]; }
    public static SeaMapDef MapOf(string key) => key != null && SeaDb.Get.Map.TryGetValue(key, out var m) ? m : null;
    // 海图的一段话：资料里带了就用，没带去文字表里找
    public static string Tip(SeaMapDef m) => !string.IsNullOrEmpty(m.Tip) ? m.Tip : SeaDb.Get.Word("map." + m.Key.Replace('_', '.'));
    // 搜海图：海名、说明里有这几个字就算
    public static bool Has(SeaMapDef m, string q) => m.Name.Contains(q, System.StringComparison.OrdinalIgnoreCase) || (Tip(m)?.Contains(q, System.StringComparison.OrdinalIgnoreCase) ?? false);
    // 海图说明、天色时辰风的摘要
    public static string Sum(SeaMapDef m, string sky, float hour, float wind, int min) => $"{m.Name}{(m.Year != 0 ? $"（{When(m)}）" : "")}，{SeaTxt.Wind(m.WindFrom, wind >= 0 ? wind : m.WindKt)}，{HourName(hour < 0 ? m.Hour : hour)}，{(sky == "" ? SeaTxt.SeaSkyName(m.Sky) : Skies.First(q => q.v == sky).t)}，{SeaTxt.Mins(min * 60)}";
    public static string Year(int y) => y < 0 ? $"公元前 {-y} 年" : $"{y} 年"; public static string HourName(float h) { var q = Hours.Skip(1).MinBy(x => MathF.Min(MathF.Abs(x.v - h), 24 - MathF.Abs(x.v - h))); return q.t; } public static bool Night(float h) => h < 4.8f || h > 19.6f;
    public static float HourOf(SeaMapDef m, float hour) => hour < 0 ? m.Hour : hour; public static Sky SkyOf(SeaMapDef m, string sky) => sky == "" || !Enum.TryParse<Sky>(sky, out var s) ? m.Sky : s;
}

// 遭遇战页：一个年代、两边
public sealed class SeaMeet
{
    public string Era = "nap", Map = "", Scene = "", Sky = ""; public int Me, Funds = 6000, Minutes = 120; public float Hour = -1, Wind = -1, Dist = 1, Skill = 1; public string[] Nat = [null, null]; public int[] Form = [0, 0]; public Dictionary<string, int>[] Army = [null, null]; // 0 是我军，1 是敌军；Me 我在海图的哪一头；Scene 名仗（特拉法加）
    [JsonIgnore] public SeaMapDef MapDef => SeaOpt.MapOf(Map) ?? SeaOpt.Home(Era);

    public void Fix(uint seed)
    {
        var G = GameDb.Get; if (Era == null || !G.Era.ContainsKey(Era)) Era = "nap"; if (!SeaShop.Nations(Era).Any(n => SeaShop.Has(n, Era))) Era = G.SeaEras.Select(e => e.Key).FirstOrDefault(e => SeaShop.Nations(e).Any(n => SeaShop.Has(n, e))) ?? "nap"; Me = Me == 1 ? 1 : 0; Skill = SeaOpt.Skill(Skill); SeaOpt.Fix(ref Sky, ref Hour, ref Wind, ref Dist, ref Minutes); int f = Funds; if (!SeaOpt.Funds.Any(q => q.v == f)) Funds = 6000;
        if (Scene != SeaOpt.Trafalgar || !SeaShop.Has("gb", "nap") || !SeaShop.Has("fr", "nap")) Scene = ""; if (Scene != "") { Era = "nap"; Nat = Me == 1 ? ["fr", "gb"] : ["gb", "fr"]; } if (SeaOpt.MapOf(Map) is not { } m || Array.IndexOf(m.Eras, Era) < 0) Map = SeaOpt.Home(Era).Key;
        if (Nat is not { Length: 2 } || !Nat.All(n => n != null && SeaShop.Has(n, Era))) { Nat = Duo(); Army = [null, null]; Form = [0, 0]; } if (Form is not { Length: 2 }) Form = [0, 0]; for (int i = 0; i < 2; i++) if (!SeaOpt.Form(Form[i])) Form[i] = 0;
        if (Army is not { Length: 2 }) Army = [null, null];
        for (int i = 0; i < 2; i++)
        {
            if (Army[i] is { Count: 0 }) continue; // 清空和未选过不同，空舰队保留到玩家手选或点预设。
            Army[i] = SeaShop.Clean(Army[i], Nat[i], Era, MapDef.Lake);
            if (Army[i].Count == 0 || SeaShop.Cost(Army[i]) > Funds + .01f) Army[i] = Fill(i, "bal", seed + (uint)i);
        }
    }
    // 当年交战的两家，0 是我：按我在哪一头排
    public string[] Duo()
    {
        var L = SeaShop.Nations(Era).Where(n => SeaShop.Has(n, Era)).ToArray(); if (L.Length == 0) return [null, null]; var m = MapDef; string At(int i) => m.Nats.Length > i && m.Nats[i] is { } k && L.Contains(k) ? k : null; string a = At(0), b = At(1); a ??= b == null ? L[0] : L.FirstOrDefault(n => n != b) ?? L[0]; b ??= L.FirstOrDefault(n => n != a) ?? a; return Me == 1 ? [b, a] : [a, b];
    }
    // 现在选的不是当年的双方，而且当年的双方都有船
    [JsonIgnore] public bool CanDuo { get { var m = MapDef; if (m.Nats.Length < 2 || !m.Nats.Take(2).All(n => n != null && SeaShop.Has(n, Era))) return false; var d = Duo(); return d[0] != Nat[0] || d[1] != Nat[1]; } }
    List<SeaSkirmish.Side> Pair() => [.. Enumerable.Range(0, 2).Select(i => new SeaSkirmish.Side { Nation = Nat[i], Era = Era, Funds = Funds, Form = (SeaForm)Form[i], Human = i == 0, Name = (Nat[0] == Nat[1] && i == 1 ? "敌方" : "") + SeaShop.Short(Nat[i], Era), Skill = i == 0 ? 1 : SeaOpt.SkillOf(Skill), Fleet = Scene == "" ? Army[i] : null })]; // 名仗的船由剧本给，不看配兵
    public Dictionary<string, int> Fill(int i, string pre, uint seed) { var P = Pair(); P[i].Preset = pre; P[i].Fleet = null; if (Me == 1) P.Reverse(); return SeaShop.Clean(SeaSkirmish.Fill(P[Me == 1 ? 1 - i : i], P, MapDef, seed), Nat[i], Era, MapDef.Lake); }

    public string Why(bool fit = true) { if (Scene != "") return ""; for (int i = 0; i < 2; i++) { string who = i == 0 ? "我军" : "敌军"; if (SeaShop.Packs(Army[i]) == 0) return who + "还没有船"; if (SeaShop.Cost(Army[i]) > Funds + .01f) return who + "超支了，减几艘再打"; } return fit && SeaSkirmish.Unfit(MapDef, Opt(1)) is { Length: > 0 } w ? "这片海打不了：" + w : ""; } // fit：连装不装得下一起查（要算水深，慢一点）
    // 变成搭场的参数。me 我是第几方
    public SeaSkirmish.Options Opt(uint seed) { var m = MapDef; var o = new SeaSkirmish.Options { Map = m, Seed = seed, Minutes = Minutes, Sky = Sky == "" ? null : SeaOpt.SkyOf(m, Sky), Hour = Hour, WindKt = Wind, Scenario = Scene == "" ? null : Scene }; var P = Pair(); if (Me == 1) P.Reverse(); o.Sides.AddRange(P); if (Dist != 1) { SeaSkirmish.Span(o, out float sep, out _); o.Sep = sep * Dist; } return o; }
    public string Goal(string foe) => $"打垮{foe}。{SeaTxt.Mins(Minutes * 60)}内分不出胜负，折损小的一方赢";
}

// 大乱斗页的海战那一格：二到八方，各选各的年代
public sealed class SeaMelee
{
    public string Map = "", Sky = ""; public int Minutes = 120; public float Hour = 12, Wind = -1, Dist = 1; public List<SeaSide> Sides = []; [JsonIgnore] public SeaMapDef MapDef => SeaOpt.MapOf(Map) ?? SeaOpt.Home("nap"); // 开战距离是倍数，基数按各方的年代取几何平均

    public void Fix(uint seed)
    {
        SeaOpt.Fix(ref Sky, ref Hour, ref Wind, ref Dist, ref Minutes); if (SeaOpt.MapOf(Map) == null) Map = SeaOpt.Home("nap").Key; Sides ??= []; Sides.RemoveAll(s => s == null || s.Nat == null || s.Era == null || !GameDb.Get.Era.ContainsKey(s.Era) || !SeaShop.Has(s.Nat, s.Era)); if (Sides.Count > SeaC.MaxFac) Sides.RemoveRange(SeaC.MaxFac, Sides.Count - SeaC.MaxFac);
        var R = new SeaDice(seed | 1); if (Sides.Count == 0) { Add("gb", "nap", ref R); Sides[0].Human = true; } if (Sides.Count == 1) Add(Sides[0].Era == "nap" ? "wd" : "gb", Sides[0].Era == "nap" ? "ww" : "nap", ref R);
        int hum = 0; var used = new HashSet<int>(); for (int i = 0; i < Sides.Count; i++) { var s = Sides[i]; if (s.Human && hum++ > 0) s.Human = false; if (s.Color is < 0 or > 7 || !used.Add(s.Color)) { s.Color = Enumerable.Range(0, 8).First(c => !used.Contains(c)); used.Add(s.Color); } if (s.Team is < -1 or > 3) s.Team = -1; s.Skill = SeaOpt.Skill(s.Skill); int f = s.Funds; if (!SeaOpt.FundsAll.Any(q => q.v == f)) s.Funds = SeaOpt.DefFunds(Sides.Count); if (!SeaOpt.Form(s.Form)) s.Form = 0; if (s.Pre is not ("bal" or "big" or "lite")) s.Pre = "bal"; s.Army = SeaShop.Clean(s.Army, s.Nat, s.Era, MapDef.Lake); if (SeaShop.Cost(s.Army) > s.Funds + .01f) s.Army = []; }
        if (Teams() < 2) foreach (var s in Sides) s.Team = -1; for (int i = 0; i < Sides.Count; i++) if (Sides[i].Army.Count == 0) Sides[i].Army = Fill(i, Sides[i].Pre, seed + (uint)i * 7919);
    }
    public int Teams() => Sides.Select((s, i) => s.Team < 0 ? 100 + i : s.Team).Distinct().Count(); [JsonIgnore] public int Me => Sides.FindIndex(s => s.Human); [JsonIgnore] public int Ships => Sides.Sum(s => SeaShop.Ships(s.Army));
    void Add(string nat, string era, ref SeaDice R) { if (!SeaShop.Has(nat, era)) (nat, era) = Any(ref R); Sides.Add(new SeaSide { Nat = nat, Era = era, Funds = SeaOpt.DefFunds(2) }); }
    // 随便挑一个有船的国家和年代，尽量不和别人重
    public (string nat, string era) Any(ref SeaDice R) { var E = GameDb.Get.SeaEras; for (int k = 0; k < 200; k++) { string e = E[(int)(R.F() * E.Length) % E.Length].Key; var L = SeaShop.Nations(e).Where(n => SeaShop.Has(n, e)).ToArray(); if (L.Length == 0) continue; string n = L[(int)(R.F() * L.Length) % L.Length]; if (k < 100 && Sides.Any(s => s.Nat == n && s.Era == e)) continue; return (n, e); } return ("gb", "nap"); }
    public void Grow(uint seed) { if (Sides.Count >= SeaC.MaxFac) return; var R = new SeaDice(seed | 1); var (n, e) = Any(ref R); int c = Enumerable.Range(0, 8).First(q => Sides.All(s => s.Color != q)); Sides.Add(new SeaSide { Nat = n, Era = e, Color = c, Funds = SeaOpt.DefFunds(Sides.Count + 1) }); Sides[^1].Army = Fill(Sides.Count - 1, "bal", seed); }

    // 方数变了，默认资金跟着变；自己改过的不动
    void Refund(int was, uint seed) { int a = SeaOpt.DefFunds(was), b = SeaOpt.DefFunds(Sides.Count); if (a == b) return; foreach (var s in Sides) if (s.Funds == a) { s.Funds = b; s.Army = []; } Refill(seed); }
    public void Refill(uint seed) { for (int i = 0; i < Sides.Count; i++) if (Sides[i].Army is not { Count: > 0 }) Sides[i].Army = Fill(i, Sides[i].Pre ?? "bal", seed + (uint)i * 7919); }
    public void Drop(SeaSide s, uint seed) { if (Sides.Count <= 2) return; int was = Sides.Count; Sides.Remove(s); Refund(was, seed); if (Teams() < 2) foreach (var q in Sides) q.Team = -1; }
    public void More(uint seed) { int was = Sides.Count; if (was >= SeaC.MaxFac) return; Grow(seed); Refund(was, seed); }
    // 换成 n 方。two：分成人数一样的两队，不然各打各的。原来的各方尽量留着，原来同队的尽量还在一队。规则同陆战的大乱斗
    public void Split(int n, bool two, uint seed)
    {
        var me = Sides.Find(s => s.Human); int was = Sides.Count; if (n == 2 && was > 2) { me ??= Sides[0]; var foe = Sides.Find(s => s != me && (s.Team < 0 || s.Team != me.Team)) ?? Sides.Find(s => s != me); Sides.RemoveAll(s => s != me && s != foe); } while (Sides.Count > n) Sides.Remove(Sides.FindLast(s => !s.Human)); while (Sides.Count < n) Grow(seed + (uint)Sides.Count * 31); Refund(was, seed);
        if (!two || n == 2) foreach (var s in Sides) s.Team = -1; else { int[] c = [0, 0]; var rest = new List<SeaSide>(); foreach (var s in Sides) if (s.Team is 0 or 1 && c[s.Team] < n / 2) c[s.Team]++; else rest.Add(s); foreach (var s in rest) { s.Team = c[0] <= c[1] ? 0 : 1; c[s.Team]++; } }
    }
    public void Sort() { var L = Sides.Select((s, i) => (s, k: s.Team < 0 ? 100 + i : s.Team)).OrderBy(q => q.k).Select(q => q.s).ToList(); Sides.Clear(); Sides.AddRange(L); }   // 有队的归在一起：甲乙丙丁，然后是单干的
    public int[] TeamOf() { var k = new List<int>(); return [.. Sides.Select((s, i) => { int t = s.Team < 0 ? 100 + i : s.Team, j = k.IndexOf(t); if (j < 0) { k.Add(t); j = k.Count - 1; } return j; })]; }
    public string[] Names() => SeaShop.Names([.. Sides.Select(s => (s.Nat, s.Era))]);

    List<SeaSkirmish.Side> All() { var N = Names(); return [.. Sides.Select((s, i) => new SeaSkirmish.Side { Name = N[i], Nation = s.Nat, Era = s.Era, Team = s.Team, Human = s.Human, Funds = s.Funds, Form = (SeaForm)s.Form, Preset = s.Pre, Skill = s.Human ? 1 : SeaOpt.SkillOf(s.Skill), Fleet = s.Army is { Count: > 0 } a ? a : null })]; }
    public Dictionary<string, int> Fill(int i, string pre, uint seed) { var A = All(); A[i].Preset = pre; A[i].Fleet = null; return SeaShop.Clean(SeaSkirmish.Fill(A[i], A, MapDef, seed), Sides[i].Nat, Sides[i].Era, MapDef.Lake); }
    public string Why(bool fit = true)
    {
        for (int i = 0; i < Sides.Count; i++) { var s = Sides[i]; string who = $"第 {i + 1} 方{SeaShop.NatName(s.Nat, s.Era)}"; if (SeaShop.Packs(s.Army) == 0) return who + "还没有船"; if (SeaShop.Cost(s.Army) > s.Funds + .01f) return who + "超支了，减几艘再打"; }
        if (Teams() < 2) return "全在一队，没有对手"; if (Ships > SeaC.MaxShips) return $"全场最多 {SeaC.MaxShips} 艘，现在 {Ships} 艘，减掉一些再打"; return fit && SeaSkirmish.Unfit(MapDef, Opt(1)) is { Length: > 0 } w ? "这片海打不了：" + w : "";
    }
    public SeaSkirmish.Options Opt(uint seed) { var m = MapDef; var o = new SeaSkirmish.Options { Map = m, Seed = seed, Minutes = Minutes, Sky = Sky == "" ? null : SeaOpt.SkyOf(m, Sky), Hour = Hour, WindKt = Wind }; o.Sides.AddRange(All()); SeaSkirmish.Span(o, out float sep, out _); if (Dist != 1) o.Sep = sep * Dist; return o; }
    public float SepM() { var o = Opt(1); SeaSkirmish.Span(o, out float sep, out _); return sep * Dist; }

    // 从陆战那一格换过来（或者换回去）：几方、怎么分队、谁是人、多难，跟着走；国家、年代、配兵各是各的
    public readonly record struct Seat(int Team, bool Human, float Skill, int Color);
    public void Take(IReadOnlyList<Seat> a, uint seed)
    {
        if (a.Count < 2) return; int was = Sides.Count; while (Sides.Count > a.Count) Sides.RemoveAt(Sides.Count - 1); while (Sides.Count < a.Count) Grow(seed + (uint)Sides.Count * 31); Refund(was, seed); for (int i = 0; i < a.Count; i++) { var s = Sides[i]; s.Team = a[i].Team; s.Human = a[i].Human; s.Skill = a[i].Skill; s.Color = a[i].Color; }
    }
    public List<Seat> Seats() => [.. Sides.Select(s => new Seat(s.Team, s.Human, s.Skill, s.Color))];
    public string Goal(int me) { int t = Teams(); return $"{(me < 0 ? "看着打。" : t == 2 ? "打垮对面。" : $"{t} 家各打各的，留到最后。")}{SeaTxt.Mins(Minutes * 60)}内分不出胜负，剩下家底最多的赢"; }
}
// 配置页自己用的骰子：同一个种子掷出来的一样。和仗里的随机数没关系
public struct SeaDice(uint seed) { uint _s = seed * 2654435769u ^ 0x9E3779B9u; public float F() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; if (_s == 0) _s = 1; return (_s >> 8) / 16777216f; } }
