using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 一场海战从哪开始：全是数据，没有对象引用，加上种子和带步号的命令就能原样重演
public sealed partial class ShipSetup { public string Type, Name; public float X, Z, Dir, V; public int Group; public bool Flag; }    // Group 第几分队；Flag 旗舰
public sealed partial class SeaFleet { public string Nation, Era, Name; public SeaForm Form; public int Team = -1; public bool Human, Ram; public float HomeX, HomeZ, HomeDir, Skill = 1; public float R = .5f, G = .5f, B = .5f; public readonly List<ShipSetup> Ships = []; public string[] Groups = []; } // Form 什么队形，玩家选了自动的由摆船的（DeployX）把算出来的写回这里，开打以后司令照它排；Team −1 自成一队；Home 从哪边来、撤往哪边；Groups 分队的名字
public sealed partial class SeaSetup
{
    public string Map, Title; public uint Seed = 1; public float R = 3000, Limit = SeaC.Limit, Hour = 12, Vis; public Sky Sky = Sky.Clear; public Vector3 Wind = new(5, 0, 0); public float SwellH = 1, SwellL = 80, SwellDir; public bool Scenario; // R 战场半径；Wind 吹去的方向；Vis 白天的能见度（米），0 按天气；Scenario 剧本（特拉法加）
    public readonly List<SeaFleet> Fleets = []; public List<SeaOrder> Replay;                       // Replay 重放时喂进来的命令
}

public enum SeaCmd : byte { Free, Go, Follow, Attack, Board, Ram, Stop, Flee, Pace, Fire, Shell, Aim, Msl, Torp, Mine, Dive, Smoke, Fly, Radar, Sonar, Auto, Group, Launch, Recall, WingHit, WingAir, WingGuard, WingPatrol, WingHold, WingFree, WingHome }   // 从 Launch 起归航空那一组
// 一条命令给一条船（或一队飞机）。选中多条船时界面拆成多条发；怎么拆（谁领头、谁打谁）见 SeaOrders.Split
[StructLayout(LayoutKind.Auto)] public partial struct SeaOrder { public SeaCmd C; public byte Fac, Arg; public int Ship, Tgt, Wing, Tick; public float X, Z, Dir; public bool HasDir; } // Arg 是 SeaForm FireP ShellP AimP MslP SpeedP 或 0/1 或几架飞机；Tgt 目标船号（WingAir 是飞机编号）；Tick 执行的那一步，收到时填

public sealed partial class SeaFac
{
    public byte I, Team; public string Nation, Era, Name; public SeaForm Form; public bool Human, Auto, Out; public float Skill, HomeX, HomeZ, HomeDir, R, G, B, Str0, Str = 1; public int[] Ships; public int OutAt = -1, Place, Flag = -1; public Navy Navy; public string[] Groups; public readonly List<float> Curve = new(2400);   // Team 是 0 起的队号，不是 −1；Auto 玩家把指挥交给副官；Str 战力还剩几成；Flag 旗舰；Curve 每 CurveEvery 步记一次 Str，战报画折线
}

// 天、风、浪、能见度：开局定下来，整场不变（风向小幅摆动由航行那一组自己加在 B.Wind 上）
public sealed partial class SeaEnv
{
    public readonly Sky Sky; public readonly float Hour, Vis, Night, Rain, Layer; public readonly Vector3 Wind; public readonly Waves Waves;                      // Vis 这种天气白天眼睛能看多远（米，不算地平线，夜里打几折由看的人算）；Night 0 白天 1 全黑；Layer 温跃层多深（声呐）
    public SeaEnv(SeaSetup s) { Sky = s.Sky; Hour = s.Hour; Wind = s.Wind; Vis = s.Vis > 0 ? s.Vis : s.Sky switch { Sky.Sun => 40000, Sky.Clear => 32000, Sky.Dull => 22000, Sky.Rain => 9000, Sky.Snow => 5000, _ => 2600 }; Night = 1 - M0.Ss(4.6f, 6.2f, s.Hour) * (1 - M0.Ss(18.2f, 20f, s.Hour)); Rain = s.Sky == Sky.Rain ? 1 : 0; Layer = 60; float u = s.Wind.Length(); Waves = new Waves(s.Wind, s.SwellH, s.SwellL, s.SwellDir, s.Seed, M0.Mix(1, .55f, M0.Ss(7, 20, u))); } // 风越大，越难有足够的时间和海面把浪吹透
}

// 海战的搭场：界面填 Options，Build 变成 SeaSetup。买船、开场距离、摆队形的正式算法由指挥那一组写在 sim/Sea/Mind/（实现下面几个 partial）；没有时用替身的简单做法
public static partial class SeaSkirmish
{
    public sealed partial class Side { public string Nation, Era, Name, Preset = "bal"; public SeaForm Form; public int Team = -1; public bool Human; public int Funds; public float Skill = 1; public Dictionary<string, int> Fleet; public List<(string type, string name, int group)> Exact; } // Preset 自动配兵的口味：bal 均衡、big 重舰、lite 轻舰（ai_scen.md 4 的份额表）；Form 自动就由摆船的定；Fleet 船型 → 几份，空就自动买；Exact 手排的先后和分队；Funds 0 用默认
    public sealed partial class Options { public SeaMapDef Map; public uint Seed = 1; public float Minutes = 120, Sep; public Sky? Sky; public float Hour = -1; public float WindKt = -1; public string Scenario; public readonly List<Side> Sides = []; }  // Sep 开场距离，0 自动；Hour −1 用海图写的；WindKt 风速（节），−1 用海图写的，风向总照海图；Sky 空用海图写的
    public static int Funds(int sides) => sides <= 3 ? 6000 : sides <= 5 ? 4000 : 3000;

    public static Dictionary<string, int> Fill(Side s, IReadOnlyList<Side> all, SeaMapDef map, uint seed) { Dictionary<string, int> r = null; FillX(s, all, map, seed, ref r); return r ?? Stub.Buy(s, all.Count); }
    static partial void FillX(Side s, IReadOnlyList<Side> all, SeaMapDef map, uint seed, ref Dictionary<string, int> r);
    // 开场距离和战场半径
    public static void Span(Options o, out float sep, out float r) { sep = 0; r = 0; SpanX(o, ref sep, ref r); if (sep <= 0) Stub.Span(o, out sep, out r); }
    static partial void SpanX(Options o, ref float sep, ref float r);
    // 这张图装不装得下这些船：装不下返回理由（“太浅：某某吃水 11 米，图中水深 9 米”），能用返回空
    public static string Unfit(SeaMapDef m, Options o) { string why = null; UnfitX(m, o, ref why); return why; }
    static partial void UnfitX(SeaMapDef m, Options o, ref string why);
    static partial void DeployX(Options o, SeaSetup s, float sep, ref bool done);
    static partial void ScenarioX(Options o, ref SeaSetup s);                                        // 特拉法加这样的剧本：Options.Scenario 有名字时由它整场给出

    public static int Teams(IReadOnlyList<Side> all) => all.Select((s, i) => s.Team < 0 ? 1000 + i : s.Team).Distinct().Count();
    // 舰名：同一支舰队里不重名（同一海军的几级船常有同名的），名单用完了就写“船型＋数字”
    static string Fresh(ShipType T, List<ShipSetup> had) { foreach (var n in T.Names) if (!had.Exists(s => s.Name == n)) return n; for (int k = 1; ; k++) { var n = T.Name + k; if (!had.Exists(s => s.Name == n)) return n; } }
    public static SeaSetup Build(Options o)
    {
        SeaSetup b = null; if (o.Scenario != null) ScenarioX(o, ref b); if (b != null) return b;
        var db = SeaDb.Get; var m = o.Map ?? db.Maps[0]; Span(o, out float sep, out float r); if (o.Sep > 0) sep = o.Sep; float w = SeaM.Compass(m.WindFrom) + C.PI, wv = (o.WindKt >= 0 ? o.WindKt : m.WindKt) * SeaC.Knot;
        b = new SeaSetup { Map = m.Key, Title = m.Name, Seed = o.Seed, R = r, Limit = o.Minutes * 60, Sky = o.Sky ?? m.Sky, Hour = o.Hour >= 0 ? o.Hour : m.Hour, Vis = o.Sky == null || o.Sky == m.Sky ? m.Vis : 0, Wind = new Vector3(MathF.Sin(w) * wv, 0, MathF.Cos(w) * wv), SwellH = m.SwellH, SwellL = m.SwellL, SwellDir = SeaM.Compass(m.SwellFrom) + C.PI }; int n = o.Sides.Count, i = 0;
        foreach (var s in o.Sides)
        {
            var c = Skirmish.Palette[i % 8]; var f = new SeaFleet { Nation = s.Nation, Era = s.Era, Form = s.Form, Name = s.Name ?? db.NavyOf(s.Nation, s.Era)?.Name ?? s.Nation, Team = s.Team, Human = s.Human, Skill = s.Skill, R = c.r, G = c.g, B = c.b }; b.Fleets.Add(f);
            if (s.Exact != null) foreach (var (t, nm, g) in s.Exact) f.Ships.Add(new ShipSetup { Type = t, Name = nm, Group = g });
            else foreach (var (t, k) in s.Fleet ?? Fill(s, o.Sides, m, o.Seed * 31 + (uint)i)) { var T = db.Ship[t]; for (int j = 0; j < k * T.Pack; j++) f.Ships.Add(new ShipSetup { Type = t, Name = Fresh(T, f.Ships) }); }
            i++;
        }
        Cap(b); bool done = false; DeployX(o, b, sep, ref done); if (!done) Stub.Deploy(b, m, sep); return b;
    }
    // 一行字写一场仗，命令行、自检、界面的开发参数都用它：国家:年代[:资金][/队号][=船型*几份+船型*几份…]，逗号隔开。
    // 不写船型就自动配兵；船型写 * 表示这国这年代能选的第一种。例：fr:nap,gb:nap   us:w2=s_bb*2+s_dd*6,jn:w2   ro:rr/1,ct:rr/1,us:c8/2
    // 写错了当场报错，不许悄悄开出一片空海
    public static List<Side> Parse(string sides)
    {
        var db = SeaDb.Get; var L = new List<Side>(); static int Int(string v, string all) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : throw new FormatException($"“{all}”里的“{v}”应当是整数");
        foreach (var one in sides.Split(','))
        {
            var p = one.Split('=', 2); int sl = p[0].IndexOf('/'); var k = (sl < 0 ? p[0] : p[0][..sl]).Split(':'); if (k.Length < 2) throw new FormatException($"“{one}”应当写成 国家:年代"); var s = new Side { Nation = k[0], Era = k[1], Funds = k.Length > 2 ? Int(k[2], one) : 0, Team = sl < 0 ? -1 : Int(p[0][(sl + 1)..], one) };
            if (!GameDb.Get.Era.ContainsKey(s.Era)) throw new Exception($"“{one}”：没有年代 {s.Era}"); if (!GameDb.Get.Nat.ContainsKey(s.Nation) && !db.Navies.Any(q => q.Nat == s.Nation)) throw new Exception($"“{one}”：没有国家 {s.Nation}"); if (p.Length < 2 && (db.NavyOf(s.Nation, s.Era) == null || !db.ShipsOf(s.Nation, s.Era).Any())) throw new Exception($"“{one}”：{s.Nation} 在 {s.Era} 没有海军，或者没有船");
            if (p.Length > 1) { s.Fleet = []; foreach (var u in p[1].Split('+')) { int st = u.LastIndexOf('*'); bool any = u == "*" || u.StartsWith("**"); string t = any ? db.ShipsOf(k[0], k[1]).FirstOrDefault()?.Key : st < 0 ? u : u[..st]; if (t == null || !db.Ship.ContainsKey(t)) throw new Exception($"“{one}”：没有船型 {t ?? u}"); s.Fleet[t] = s.Fleet.GetValueOrDefault(t) + (!any && st > 0 || u.Length > 1 && any ? Int(u[(st + 1)..], one) : 1); } }
            L.Add(s);
        }
        return L;
    }
    // 每方和全场的上限：超了按方平分，留前面的
    static void Cap(SeaSetup b) { int max = Math.Min(SeaC.PerFac, SeaC.MaxShips / Math.Max(1, b.Fleets.Count)); if (b.Fleets.Sum(f => f.Ships.Count) > SeaC.MaxShips) foreach (var f in b.Fleets) { if (f.Ships.Count > max) f.Ships.RemoveRange(max, f.Ships.Count - max); } else foreach (var f in b.Fleets) if (f.Ships.Count > SeaC.PerFac) f.Ships.RemoveRange(SeaC.PerFac, f.Ships.Count - SeaC.PerFac); }
}
