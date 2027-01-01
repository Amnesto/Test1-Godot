using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Era.Sim.Sea;

// 海战两个配置页存下来的东西，和它们怎么变成一场仗。读回来的存档什么样都可能有：先 Fix，修好的一定能直接开战
public sealed class SeaSide { public string Nat, Era, Pre = "bal"; public int Team = -1, Funds = 6000, Color, Form; public bool Human; public float Skill = 1; public Dictionary<string, int> Army; }
public static class SeaOpt // 选项表
{
    public const string Trafalgar = "trafalgar"; // 历史战役的代号；遭遇战的旧存档里也有这个名字
    public const string TrafalgarMap = "nap_2";
    public static bool IsTrafalgar(SeaMapDef m) => m?.Key == TrafalgarMap;
    public static readonly (int v, string t)[] Funds = [(4000, "4,000"), (6000, "6,000"), (9000, "9,000"), (13000, "13,000")], FundsAll = [(3000, "3,000"), .. Funds], Times = [(80, "80 分钟"), (120, "2 小时"), (180, "3 小时")];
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
    public static string EraTip(string era) => era == Recent ? "2020 至 2026 年，美、英、俄、中、乌、伊六国舰队。福特级搭载 F-35C，山东舰搭载歼-15。年份用于自动配舰，手动可选全部舰型。" : era == Modern ? "2001 至 2010 年，美国、英国、俄国、中国、法国和伊拉克。七场假想推演可按年份自动配舰，也可手选这个年代的全部舰型。" : GameDb.Get.Era[era].Tip;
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

// 遭遇战页：一个年代、两队。Nat、Form、Army 保留两队主国以兼容已有存档。
public sealed class SeaMeet
{
    public string Era = "nap", Map = "", Scene = "", Sky = ""; public int Me, Funds = 6000, Minutes = 120; public float Hour = -1, Wind = -1, Dist = 1, Skill = 1; public string[] Nat = [null, null]; public int[] Form = [0, 0]; public Dictionary<string, int>[] Army = [null, null]; // 0 是我军，1 是敌军；Me 我在海图的哪一头；Scene 仅用于迁移旧版存档
    [JsonIgnore] public SeaMapDef MapDef => SeaOpt.MapOf(Map) ?? SeaOpt.Home(Era);

    public List<SeaSide>[] Allies = [[], []];
    public void ClearAllies() => Allies = [[], []];
    public int Count(int i) => 1 + Allies[i].Count;
    [JsonIgnore] public int Total => Count(0) + Count(1);
    // Me 表示我方所在的海图端点。预览、开战和指挥都按海图端点、队内顺序展开。
    public int Index(int team, int slot = 0) => (team == Me ? 0 : Count(Me)) + slot;
    public string[] Members(int i) => [Nat[i], .. Allies[i].Select(a => a.Nat)];
    public string MemberName(int i, int j)
    {
        var team = Members(i);
        string n = team[j], label = SeaShop.Short(n, Era);
        return team.Count(key => key == n) > 1 ? $"{label} {team.Take(j + 1).Count(key => key == n)}" : label;
    }
    public SeaSide At(int i, int j)
    {
        var a = j == 0 ? new SeaSide { Nat = Nat[i], Army = Army[i], Form = Form[i] } : Allies[i][j - 1];
        a.Era = Era; a.Team = i; a.Human = i == 0 && j == 0; a.Skill = i == 0 ? 1 : Skill; a.Funds = Funds;
        return a;
    }
    public void Put(int i, int j, SeaSide s)
    {
        if (j == 0) { Nat[i] = s.Nat; Army[i] = s.Army; Form[i] = s.Form; }
        else Allies[i][j - 1] = s;
    }
    public void Lead(int i, int j)
    {
        if (j == 0) return;
        var old = At(i, 0); old.Human = false;
        Put(i, 0, At(i, j)); Put(i, j, old);
    }
    public void Drop(int i, int j)
    {
        if (Count(i) <= 1) return;
        if (j == 0) { Lead(i, 1); j = 1; }
        Allies[i].RemoveAt(j - 1);
    }
    public int Add(int i, string n, uint seed)
    {
        if (Total >= SeaC.MaxFac || string.IsNullOrEmpty(n) || !SeaShop.Has(n, Era)) return -1;
        int j = Count(i);
        Allies[i].Add(new SeaSide { Nat = n });
        At(i, j).Army = Fill(i, "bal", seed, j);
        return j;
    }
    string[][] PresetTeams()
    {
        var pair = Duo();
        string[][] teams = [[pair[0]], [pair[1]]];
        if (SeaOpt.IsTrafalgar(MapDef) && Era == "nap" && SeaShop.Has("ep", Era))
            teams[1 - Me] = ["fr", "ep"];
        // 仅预设补齐队伍。普通选船、换边和存读用户编队都保留手选的舰队数。
        int size = Math.Max(teams[0].Length, teams[1].Length);
        for (int i = 0; i < 2; i++)
            if (teams[i].Length < size)
                teams[i] = [.. teams[i], .. Enumerable.Repeat(teams[i][0], size - teams[i].Length)];
        return teams;
    }
    // 同国多支舰队按各自在队内的先后次序取用，每份编队只能匹配一次。
    public void Preset(uint seed, bool keep)
    {
        var next = PresetTeams();
        List<SeaSide> Before(int i) => keep ? [At(i, 0), .. Allies[i]] : [];
        List<SeaSide>[] old = [Before(0), Before(1)];
        SeaSide Take(int team, string n)
        {
            int pos = old[team].FindIndex(s => s.Nat == n);
            if (pos < 0) return null;
            var s = old[team][pos];
            old[team].RemoveAt(pos);
            return s;
        }
        for (int i = 0; i < 2; i++)
        {
            SeaSide Get(string n) => Take(i, n)
                ?? (SeaOpt.IsTrafalgar(MapDef) ? Take(1 - i, n) : null)
                ?? new SeaSide { Nat = n };
            Put(i, 0, Get(next[i][0]));
            Allies[i] = [.. next[i].Skip(1).Select(Get)];
        }
        Refit(seed);
    }
    public void Fix(uint seed)
    {
        var G = GameDb.Get; if (Era == null || !G.Era.ContainsKey(Era)) Era = "nap"; if (!SeaShop.Nations(Era).Any(n => SeaShop.Has(n, Era))) Era = G.SeaEras.Select(e => e.Key).FirstOrDefault(e => SeaShop.Nations(e).Any(n => SeaShop.Has(n, e))) ?? "nap"; Me = Me == 1 ? 1 : 0; Skill = SeaOpt.Skill(Skill); SeaOpt.Fix(ref Sky, ref Hour, ref Wind, ref Dist, ref Minutes); int f = Funds; if (!SeaOpt.Funds.Any(q => q.v == f)) Funds = 6000;
        bool legacy = Scene == SeaOpt.Trafalgar && SeaOpt.MapOf(SeaOpt.TrafalgarMap) != null;
        Scene = "";
        if (legacy) { Era = "nap"; Map = SeaOpt.TrafalgarMap; }
        if (SeaOpt.MapOf(Map) is not { } m || Array.IndexOf(m.Eras, Era) < 0) Map = SeaOpt.Home(Era).Key;
        bool fresh = Nat is not { Length: 2 } || !Nat.All(n => n != null && SeaShop.Has(n, Era));
        if (fresh) { Nat = Duo(); Army = [null, null]; Form = [0, 0]; }
        if (Form is not { Length: 2 }) Form = [0, 0];
        for (int i = 0; i < 2; i++) if (!SeaOpt.Form(Form[i])) Form[i] = 0;
        if (Army is not { Length: 2 }) Army = [null, null];
        if (Allies is not { Length: 2 }) ClearAllies();
        int left = SeaC.MaxFac - 2;
        for (int i = 0; i < 2; i++)
        {
            Allies[i] = [.. (Allies[i] ?? []).Where(s => s?.Era == Era && !string.IsNullOrEmpty(s.Nat) && SeaShop.Has(s.Nat, Era)).Take(left)];
            left -= Allies[i].Count;
        }
        if (legacy || fresh && SeaOpt.IsTrafalgar(MapDef)) Preset(seed, true);
        else Refit(seed);
    }
    // 空字典表示玩家明确清空。资金或水域改变后只重配确实失效的舰队。
    public void Refit(uint seed)
    {
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < Count(i); j++)
            {
                var a = At(i, j);
                if (!SeaOpt.Form(a.Form)) a.Form = 0;
                if (a.Army is { Count: 0 }) continue;
                a.Army = SeaShop.Clean(a.Army, a.Nat, Era, MapDef.Lake);
                if (a.Army.Count == 0 || SeaShop.Cost(a.Army) > Funds + .01f) a.Army = Fill(i, "bal", seed + (uint)Index(i, j), j);
                Put(i, j, a);
            }
    }
    // 当年交战的两家，0 是我：按我在哪一头排
    public string[] Duo()
    {
        var L = SeaShop.Nations(Era).Where(n => SeaShop.Has(n, Era)).ToArray(); if (L.Length == 0) return [null, null]; var m = MapDef; string At(int i) => m.Nats.Length > i && m.Nats[i] is { } k && L.Contains(k) ? k : null; string a = At(0), b = At(1); a ??= b == null ? L[0] : L.FirstOrDefault(n => n != b) ?? L[0]; b ??= L.FirstOrDefault(n => n != a) ?? a; return Me == 1 ? [b, a] : [a, b];
    }
    [JsonIgnore] public bool CanDuo
    {
        get
        {
            var m = MapDef;
            if (m.Nats.Length < 2 || !m.Nats.Take(2).All(n => n != null && SeaShop.Has(n, Era))) return false;
            var next = PresetTeams();
            return !Members(0).SequenceEqual(next[0]) || !Members(1).SequenceEqual(next[1]);
        }
    }
    SeaSkirmish.Side Side(int i, int j)
    {
        var a = At(i, j);
        return new SeaSkirmish.Side { Nation = a.Nat, Era = Era, Funds = Funds, Form = (SeaForm)a.Form, Human = a.Human,
            Team = Total > 2 ? i : -1, Skill = SeaOpt.SkillOf(a.Skill), Fleet = a.Army != null ? new(a.Army) : null };
    }
    public Dictionary<string, int> Fill(int i, string pre, uint seed, int j = 0)
    {
        // 自动配舰按该队所在海域选初始船队。手工选船始终使用本国本年代清单。
        var pair = new[] { Side(Me, i == Me ? j : 0), Side(1 - Me, i != Me ? j : 0) };
        var s = pair[i == Me ? 0 : 1]; s.Preset = pre; s.Fleet = null;
        return SeaShop.Clean(SeaSkirmish.Fill(s, pair, MapDef, seed), s.Nation, Era, MapDef.Lake);
    }
    public string Why(bool fit = true)
    {
        int ships = 0;
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < Count(i); j++)
            {
                var s = At(i, j);
                string who = (i == 0 ? "我军" : "敌军") + (Total > 2 ? " · " + MemberName(i, j) : "");
                if (SeaShop.Packs(s.Army) == 0) return who + "还没有船";
                if (SeaShop.Cost(s.Army) > Funds + .01f) return who + "超支了，减几艘再打";
                ships += SeaShop.Ships(s.Army);
            }
        if (ships > SeaC.MaxShips) return $"全场最多 {SeaC.MaxShips} 艘，现在 {ships} 艘，减掉一些再打";
        return fit && SeaSkirmish.Unfit(MapDef, Opt(1)) is { Length: > 0 } w ? "这片海打不了：" + w : "";
    }
    public SeaSkirmish.Options Opt(uint seed)
    {
        var m = MapDef;
        var o = new SeaSkirmish.Options { Map = m, Seed = seed, Minutes = Minutes, Sky = Sky == "" ? null : SeaOpt.SkyOf(m, Sky), Hour = Hour, WindKt = Wind };
        foreach (int i in new[] { Me, 1 - Me })
            for (int j = 0; j < Count(i); j++)
            {
                var s = Side(i, j);
                s.Name = (i == 1 && Members(0).Contains(s.Nation) ? "敌方" : "") + MemberName(i, j);
                o.Sides.Add(s);
            }
        if (Dist != 1) { SeaSkirmish.Span(o, out float sep, out _); o.Sep = sep * Dist; }
        return o;
    }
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
