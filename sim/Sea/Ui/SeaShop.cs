using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Era.Sim.Sea;

// 选船那一栏要写的：分组、小字、价钱、上限、数值条、加不了的理由
public enum ShopG : byte { Cv, Bb, Sail, Steam, Oar, Can, Dd, Tb, Sub }
public static class SeaShop
{
    public const int MaxU = SeaC.Groups, MaxN = SeaC.PerFac; static SeaDb Db => SeaDb.Get;
    static JsonElement Raw(ShipType t, string k) => t.Raw.ValueKind == JsonValueKind.Object && t.Raw.TryGetProperty(k, out var e) ? e : default;
    // 船型的一段话：资料里带了就用，没带去文字表里找
    public static string About(ShipType t) => !string.IsNullOrEmpty(t.Text) ? t.Text : SeaDb.Get.Word("ship." + t.Key);
    public static string Name(ShipType t) { var e = Raw(t, "shop"); return e.ValueKind == JsonValueKind.String ? e.GetString() : t.Name; }
    static bool Powder(ShipType t) { foreach (var m in t.Mounts) if (m.Gun != null && Db.Gun.TryGetValue(m.Gun, out var g) && !g.Old) return true; return t.Bats.Length > 0 || t.Torp != null || t.Ssm.Length > 0 || t.Sam.Length > 0 || t.Air.Length > 0; }
    // 没有火药的船：放箭、撞角、跳帮的那一套说法。看这条船自己，不看年代；船上没炮、可是兵拿火绳枪的（资料里的 gunp，日本关船、明朝战船）不算
    public static bool Old(ShipType t) => !Powered(t) && !t.Sub && !Powder(t) && Raw(t, "gunp").ValueKind != JsonValueKind.Number; public static bool Missile(ShipType t) => t.Ssm.Length > 0 || t.Sam.Length > 0;
    // 说法跟着装备走，不看年代：有导弹、核动力、近防炮、箔条干扰、喷气机直升机的按冷战的说，有高炮的按二战的说
    public static bool Cold(ShipType t) => Missile(t) || t.Nuke || t.Ciw.Length > 0 || t.Chaff > 0 || t.Ecm > 0 || t.Air.Any(a => Db.Plane.TryGetValue(a.Plane, out var p) && (p.Jet || p.Heli)); public static bool Ww2(ShipType t) => t.Aa > 0 || Cold(t);
    // 靠人划船、挂帆才走的；看风的
    public static bool Oars(ShipType t) => t.Prop is Prop.Oar or Prop.OarSail; public static bool Sails(ShipType t) => t.Prop == Prop.Sail; public static bool Powered(ShipType t) => t.Prop >= Prop.Steam;
    static float Belt(ShipType t) { float m = 0; foreach (var p in t.Armour) if (p.Place == ArmourAt.Side && p.Tilt >= 0 && !Db.Steels[p.Steel].Wood) m = MathF.Max(m, p.Mm); return m; }
    static float DeckMm(ShipType t) { float m = 0; foreach (var p in t.Armour) if (p.Place == ArmourAt.Deck && !Db.Steels[p.Steel].Wood) m = MathF.Max(m, p.Mm); return m; }
    public static bool TorpBoat(ShipType t) => !t.Sub && !t.Dd && t.Torp != null && t.L < 75 && t.Air.Length == 0; // 鱼雷艇、快艇
    // 驱逐舰编队标志 Dd 也可用于巡洋舰。选船面板按舰种分组。
    static bool DestroyerGroup(ShipType t)
    {
        if (!t.Eras.Any(SeaOpt.ModernEra)) return t.Dd;
        return t.Name.Contains("濒海战斗舰") || t.Name.Contains("驱逐舰") || t.Name.Contains("护卫舰") || t.Name.Contains("反潜舰");
    }
    public static ShopG Of(ShipType t) => t.Carrier || t.Air.Any(a => a.Role < 3) ? ShopG.Cv : Ww2(t) && t.L > 120 && Belt(t) >= 200 && t.Disp > 25000 ? ShopG.Bb : t.Sub ? ShopG.Sub : DestroyerGroup(t) ? ShopG.Dd : TorpBoat(t) || Cold(t) && t.L < 75 && Powered(t) ? ShopG.Tb : Powered(t) ? ShopG.Steam : Sails(t) ? ShopG.Sail : t.L < 20 ? ShopG.Can : ShopG.Oar;
    public static string Title(ShopG g, ShipType t) => g switch { ShopG.Cv => "航空母舰", ShopG.Bb => "战列舰", ShopG.Sail => "风帆船", ShopG.Steam => Ww2(t) ? "巡洋舰" : "蒸汽舰", ShopG.Oar => Old(t) ? "桨船" : "桨帆船", ShopG.Can => "小船", ShopG.Dd => t.Name.Contains("濒海战斗舰") ? "濒海战斗舰" : t.Name.Contains("巡洋舰") ? "巡洋舰" : t.Name.Contains("护卫舰") ? "护卫舰" : t.Name.Contains("反潜舰") ? "反潜舰" : "驱逐舰", ShopG.Tb => t.Name.Contains("导弹艇") ? "导弹艇" : Cold(t) ? "快艇、猎潜艇" : "鱼雷艇", _ => "潜艇" };
    // 选船那一栏里一组的标题：这一组里有哪几类就写哪几类
    public static string Titles(ShopG g, IEnumerable<ShipType> L) => string.Join("、", L.Select(t => Title(g, t)).Distinct().Take(4));
    public static string Icon(ShipType t) => "n_" + Of(t).ToString().ToLowerInvariant();
    // 当年只有几艘：有名单的等于名单长度，成组卖的不限
    public static int Max(ShipType t) { var m = Raw(t, "max"); if (m.ValueKind == JsonValueKind.Number) return Math.Clamp(m.GetInt32(), 1, 99); return t.Pack > 1 || Raw(t, "pack").ValueKind == JsonValueKind.Number || Raw(t, "nmf").ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.String || t.Names.Length == 0 ? 99 : t.Names.Length; }

    // 能选的船，按组、价钱排好
    public static ShipType[] Pool(string nat, string era, bool lake) => [.. Db.ShipsOf(nat, era).Where(t => !t.Scenario && !t.Fixed && t.Cost > 0 && (lake || !t.LocalOnly)).OrderBy(Of).ThenByDescending(t => t.Cost * t.Pack).ThenBy(t => t.Id)];
    public static bool Has(string nat, string era) => Db.NavyOf(nat, era) != null && Db.ShipsOf(nat, era).Any(t => !t.Scenario && !t.Fixed && t.Cost > 0);
    // 这个年代的国家，没有船的也列出来（变灰，点了说原因）
    public static string[] Nations(string era) { var L = GameDb.Get.Nations(era).Select(n => n.Key).ToList(); if (Db.Real) foreach (var v in Db.Navies) if (v.Era == era && !L.Contains(v.Nat)) L.Add(v.Nat); return [.. L]; }
    public static string NatName(string nat, string era)
    {
        var navy = Db.NavyOf(nat, era)?.Name;
        if (SeaOpt.ModernEra(era) && navy is { Length: > 0 }) return navy + "海军";
        return Fleet(GameDb.Get.Nat.TryGetValue(nat, out var n) ? n.Name : navy is { Length: > 0 } ? navy : nat);
    }
    // 中文的“英军”海陆都能用，英文的 Army 只能是陆军，海战里换成 fleet
    public static string Fleet(string name) { if (!Lang.On) return name; var s = Lang.T(name); return s.Contains("Liberation Army") ? "Chinese fleet" : s == "People’s Army of Vietnam" ? "Vietnamese fleet" : s == "Armed Forces of Ukraine" ? "Ukrainian fleet" : ArmyWord.Replace(s, "fleet"); }
    static readonly System.Text.RegularExpressions.Regex ArmyWord = new(@"\b(Army and Air Force|Armed Forces|Army|army)\b", System.Text.RegularExpressions.RegexOptions.Compiled);
    public static string Short(string nat, string era) => GameDb.Get.Nat.TryGetValue(nat, out var n) ? n.Short ?? n.Name : NatName(nat, era);
    // 各方叫什么：同一国来了两家，年代不同的带上年代，连年代都一样的排甲乙丙
    public static string[] Names(IReadOnlyList<(string nat, string era)> L) => [.. L.Select((q, i) => { string s = Short(q.nat, q.era); if (L.Count(o => Short(o.nat, o.era) == s) < 2) return s; string e = SeaOpt.ShortEra(q.era); int same = L.Count(o => o == q), k = L.Take(i).Count(o => o == q); return L.Any(o => Short(o.nat, o.era) == s && o.era != q.era) ? s + "·" + e + (same > 1 ? "甲乙丙丁戊己庚辛"[k] : "") : s + "甲乙丙丁戊己庚辛"[k]; })];
    public static string NoFleet(string nat, string era) => SeaTxt.W("NOFLEET." + nat, NatName(nat, era) + "没有海军") + "，海战里选不了";

    public static float Unit(ShipType t) => t.Cost * t.Pack; static IEnumerable<(ShipType t, int n)> All(Dictionary<string, int> a) { if (a != null) foreach (var (k, n) in a) if (n > 0 && Db.Ship.TryGetValue(k, out var t)) yield return (t, n); }
    public static float Cost(Dictionary<string, int> a) => All(a).Sum(q => Unit(q.t) * q.n); public static int Packs(Dictionary<string, int> a) => All(a).Sum(q => q.n); public static int Ships(Dictionary<string, int> a) => All(a).Sum(q => q.n * q.t.Pack);
    public static int Crew(Dictionary<string, int> a) => All(a).Sum(q => q.n * q.t.Pack * q.t.Crew); public static int GunsOf(Dictionary<string, int> a) => All(a).Sum(q => q.n * q.t.Pack * Guns(q.t));
    public static string Head(Dictionary<string, int> a) { int g = GunsOf(a), p = All(a).Sum(q => q.n * q.t.Pack * Planes(q.t)); return $"{Ships(a)} 艘，{SeaTxt.Num(Crew(a))} 人{(g > 0 ? $"，{SeaTxt.Num(g)} 门炮" : "")}{(p > 0 ? $"，{p} 架飞机" : "")}"; }

    // 几门炮：打船用的火炮，不算小口径自动炮，也不算弩炮
    public static int Guns(ShipType t) { int n = 0; foreach (var b in t.Bats) n += b.N * 2; foreach (var m in t.Mounts) if (Main(m) != null) n += Tubes(m); return n; }
    // 船上的炮位归哪一类：0 不是炮，1 对着船打的炮（弩炮也算），2 高射炮和机关炮。船况里和选船时数的是同一批
    public static int GunOf(in MountDef m) { if (m.Gun < 0 || m.K is MountK.Rail or MountK.Tube or MountK.Vls or MountK.Sam or MountK.Charge or MountK.Hedgehog) return 0; var g = Db.Guns[m.Gun]; return g.Old || !g.Auto && (g.Roles & Role.Ship) != 0 ? 1 : 2; }
    static SeaGun Main(MountSpec m) => m.Gun != null && Db.Gun.TryGetValue(m.Gun, out var g) && !g.Old && !g.Auto && (g.Roles & Role.Ship) != 0 ? g : null; static int Tubes(MountSpec m) { int n = 0; foreach (var (_, x) in m.At) n += m.N * (m.Mirror && MathF.Abs(x) > .01f ? 2 : 1); return n; }
    static int Bolts(ShipType t) { int n = 0; foreach (var m in t.Mounts) if (m.Gun != null && Db.Gun.TryGetValue(m.Gun, out var g) && g.Old) n += Tubes(m); return n; }
    public static int Planes(ShipType t) { int n = 0; foreach (var a in t.Air) n += a.N; return n; } static int Rounds(Store[] a) { int n = 0; foreach (var q in a) n += q.Rounds; return n; }

    // 一栏里显示的名字：去掉括号不会和别的船混就去掉，全名在展开的介绍里
    public static string Brief(ShipType t, IEnumerable<ShipType> pool) { string n = Name(t), b = Cut(n); return b.Length == n.Length || pool.Any(q => q != t && Cut(Name(q)) == b) ? n : b; }
    public static string Cut(string s) { int i = s.IndexOf('（'); return i > 1 ? s[..i] : s; }
    // 船名下面那一行小字
    public static string Row(ShipType t)
    {
        var L = new List<string>(); bool old = Old(t); int g = Guns(t), p = Planes(t); if (t.Pack > 1) L.Add($"一组 {t.Pack} 艘"); if (p > 0) L.Add(t.Air.All(a => Db.Plane[a.Plane].Heli) ? $"{p} 架直升机" : $"{p} 架飞机"); else if (TorpBoat(t) && !Missile(t)) L.Add($"{t.Torps} 枚鱼雷"); else if (g > 0) L.Add($"{g} 门炮"); if (t.Ssm.Length > 0) L.Add($"反舰导弹 {Rounds(t.Ssm)}"); if (t.Sam.Length > 0) L.Add($"防空导弹 {Rounds(t.Sam)}"); if (Missile(t) && TorpBoat(t) && t.Torps > 0) L.Add($"鱼雷 {t.Torps}"); if (t.Sub && g == 0 && t.Torps > 0) L.Add($"{t.Torps} 枚鱼雷");
        if (t.FireShip) L.Add("撞上去点火"); else if (old) { if (t.Marines > 0) L.Add($"兵 {t.Marines}"); int o = t.Rowers > 0 ? t.Rowers : t.Crew - t.Marines; if (o > 0) L.Add($"{(Oars(t) ? "桨手" : "水手")} {o}"); } else if (L.Count < 2) L.Add($"{SeaTxt.Num(t.Crew)} 人"); // 导弹年代要写的多，人数看介绍
        if (!Sails(t)) L.Add($"{MathF.Max(t.Kt, t.KtOar):0.#}\u00A0节"); return string.Join("，", L);
    }
    // 展开以后的武器清单
    public static string Arms(ShipType t)
    {
        var L = new List<string>(); var by = new List<(string n, int k)>(); void Add(string n, int k) { int i = by.FindIndex(q => q.n == n); if (i < 0) by.Add((n, k)); else by[i] = (n, by[i].k + k); }
        foreach (var b in t.Bats) Add(Db.Gun.TryGetValue(b.Gun ?? "", out var q) ? q.Name : $"{b.Lb:0} 磅{(b.Carr ? "卡隆" : "")}炮", b.N * 2); foreach (var m in t.Mounts) if (m.Gun != null && Db.Gun.TryGetValue(m.Gun, out var g)) Add(g.Name, Tubes(m)); foreach (var (n, k) in by) L.Add($"{n} {k} {(Old(t) ? "架" : "门")}");
        if (t.Torp != null && t.Torps > 0) L.Add($"{Db.Torp[t.Torp].Name} {t.Torps} 条{(t.Tubes > 0 && t.Tubes != t.Torps ? $"（{t.Tubes} 根管）" : "")}"); foreach (var q in t.Ssm) L.Add($"{Db.Msl[q.Key].Name} {q.Rounds} 枚"); foreach (var q in t.Sam) L.Add($"{Db.Msl[q.Key].Name} {q.Rounds} 枚"); foreach (var q in t.Ciw) L.Add($"{Db.Gun[q.Key].Name} {q.Mounts} 座"); foreach (var q in t.Asw) L.Add($"{Db.Charge[q.Key].Name} {q.Rounds} 枚"); if (t.Charge != null && t.Charges > 0) L.Add($"{Db.Charge[t.Charge].Name} {t.Charges} 枚"); if (t.Mine != null && t.Mines > 0) L.Add($"{Db.Mine[t.Mine].Name} {t.Mines} 枚"); return string.Join("、", L);
    }
    public static string AirOf(ShipType t) => string.Join("、", t.Air.Select(a => $"{Db.Plane[a.Plane].Name} {a.N} 架"));

    // ---- 数值条。真实数写在右边；条的长短和同伴比：同年代里比（线性，相差大的开方），或者全年代比（取对数） ----
    public readonly record struct Bar(string Name, string Val, float K);
    static float Metal(ShipType t) // 一舷一分钟打出去几千克
    {
        float w = 0; void G(string gun, int n) { if (gun == null || !Db.Gun.TryGetValue(gun, out var g) || g.Shells.Length == 0) return; w += n * Db.AmmoOf(g.Shells[0]).M * (g.Rpm > 0 ? g.Rpm : 60 / MathF.Max(1, g.Reload)); }
        foreach (var b in t.Bats) G(b.Gun, b.N); foreach (var m in t.Mounts) if (Main(m) != null || m.Gun != null && Db.Gun.TryGetValue(m.Gun, out var o) && o.Old) G(m.Gun, m.N * m.At.Length); return w;
    }
    static float Bow(ShipType t) => t.Marines * t.BowFrac + Bolts(t) * 6; static float Swords(ShipType t) => t.Marines + MathF.Max(0, t.Crew - t.Marines) * (t.Marines > 0 ? t.RowerK : .25f);
    static float Val(string k, ShipType t) => k switch { "fire" => Metal(t), "arm" => MathF.Max(Belt(t), DeckMm(t) * .8f), "ton" => t.Disp, "kt" => MathF.Max(t.Kt, t.KtOar), "men" => t.Crew, "aa" => t.Aa, "air" => Planes(t), "ssm" => t.Ssm.Sum(q => MathF.Min(q.Rounds, 16) * MathF.Sqrt(Db.Msl[q.Key].W)), "sam" => t.Sam.Sum(q => MathF.Sqrt(Db.Msl[q.Key].Range) * (MathF.Min(q.Rounds, 60) + q.Channels * 10)), "bow" => Bow(t), "ram" => t.RamK * MathF.Sqrt(t.Disp) * MathF.Max(t.Kt, t.KtOar), "sword" => Swords(t), "high" => t.BoardH > 0 ? t.BoardH : t.Fb, _ => 0 };
    static string Say(string k, ShipType t) => k switch { "fire" => Metal(t) is var w && w >= 1000 ? $"每分钟 {w / 1000:0.#} 吨" : $"每分钟 {w:0} 公斤", "arm" => $"{MathF.Max(Belt(t), DeckMm(t)):0} 毫米", "ton" => SeaTxt.Tons(t.Disp), "kt" => $"{MathF.Max(t.Kt, t.KtOar):0.#} 节", "men" => $"{SeaTxt.Num(t.Crew)} 人", "aa" => $"{t.Aa:0}", "air" => $"{Planes(t)} 架", "ssm" => $"{Rounds(t.Ssm)} 枚", "sam" => $"{Rounds(t.Sam)} 枚", "bow" => Bolts(t) is > 0 and var b ? $"弓手 {t.Marines * t.BowFrac:0}，弩炮 {b}" : $"弓手 {t.Marines * t.BowFrac:0}", "ram" => t.RamK > 0 ? "有" : "没有", "sword" => $"{Swords(t):0} 人", "high" => $"{(t.BoardH > 0 ? t.BoardH : t.Fb):0.#} 米", _ => "" };
    static readonly Dictionary<string, float> _top = []; static float Top(string k, string era) { lock (_top) { string q = k + era; if (_top.TryGetValue(q, out float v)) return v; v = 1e-6f; foreach (var t in Db.Ships) if (!t.Scenario && (era == "" || Array.IndexOf(t.Eras, era) >= 0)) v = MathF.Max(v, Val(k, t)); return _top[q] = v; } }
    public static void Forget() { lock (_top) _top.Clear(); }                                      // 测试换了资料以后
    // era 空：全年代一把尺，按对数
    public static List<Bar> Bars(ShipType t, string era)
    {
        (string k, string n, bool opt)[] A = Old(t) ? [("bow", "箭石", false), ("ram", "撞角", true), ("ton", "船身", false), ("kt", "船速", false), ("sword", "跳帮", false), ("high", "船舷高", false)] : [("fire", "火力", false), ("arm", "装甲", true), ("ton", "船身", false), ("kt", "船速", false), .. Cold(t) ? [("ssm", "反舰导弹", true), ("sam", "防空", true), ("air", "舰载机", true)] : Ww2(t) ? new (string, string, bool)[] { ("aa", "高炮", true), ("air", "舰载机", true) } : [("men", "人手", false)]];
        var L = new List<Bar>(); foreach (var (k, n, opt) in A) { float v = Val(k, t), m = Top(k, era); if (v <= 0 && opt) continue; float u = v <= 0 ? 0 : era == "" ? MathF.Log(1 + v / m * 999) / MathF.Log(1000) : k is "fire" or "men" or "ton" or "aa" or "ssm" or "sam" or "sword" or "bow" ? MathF.Sqrt(v / m) : v / m; L.Add(new Bar(n, Say(k, t), v <= 0 ? 0 : Math.Clamp(u, .04f, 1))); } return L;
    }

    // 再加一份行不行。行就是空，不行说原因。who 我军、敌军、甲方……
    public static string Limit(ShipType t, int max) => t.Eras.Any(SeaOpt.ModernEra) ? $"每方限选 {max} {(t.Pack > 1 ? "组" : "艘")}" : $"当年只有 {max} 艘上下";
    public static string CantAdd(Dictionary<string, int> a, ShipType t, float funds, string who)
    {
        int max = Max(t); if (a.GetValueOrDefault(t.Key) >= max) return $"{Name(t)}{Limit(t, max)}，不能再加了"; if (Packs(a) >= MaxU || Ships(a) + t.Pack > MaxN) return $"一边最多 {MaxU} 组、{MaxN} 艘船"; float over = Cost(a) + Unit(t) - funds; return over > .01f ? $"{who}资金不够，还差 {SeaTxt.Num(MathF.Ceiling(over))}" : "";
    }
    // 存下来的配兵拿来就能开战：不认识的、超量的去掉
    public static Dictionary<string, int> Clean(Dictionary<string, int> a, string nat, string era, bool lake) { var r = new Dictionary<string, int>(); if (a == null) return r; foreach (var t in Pool(nat, era, lake)) if (a.TryGetValue(t.Key, out int n) && n > 0) r[t.Key] = Math.Min(n, Math.Min(Max(t), MaxU)); return Packs(r) > MaxU || Ships(r) > MaxN ? [] : r; }
}
