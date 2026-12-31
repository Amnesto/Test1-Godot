using System;
using System.Collections.Generic;

namespace Era.Sim.Sea;

// 命令按钮：有哪些、选中什么船时才出现、小字写哪一档、再按一下换成哪一档。画面只管摆和点
public enum SeaBtn : byte { Free, Line, Board, Ram, Stop, Sail, Fire, Msl, Shot, Aim, Torp, TorpGo, Dive, Smoke, Mine, Radar, Sonar, Fly, Recall, Under, Flee, Count }
public enum WingBtn : byte { Free, Hold, Guard, Home, Count }
public static class SeaBtns
{
    public readonly record struct Def(SeaBtn B, string Key, string Name, string Hot, string Tip, bool Cycle);
    public static readonly Def[] All = [
        new(SeaBtn.Free, "free", "自主作战", "F", "把船交还给舰长，自己找敌人打", false), new(SeaBtn.Line, "line", "排成纵队", "L", "选中的船一条跟一条，第一张卡领头", false),
        new(SeaBtn.Board, "board", "接舷夺船", "B", "靠上去跳帮。点了以后再点敌舰", false), new(SeaBtn.Ram, "ram", "撞过去", "Z", "对准舷侧全速撞；火船是点着了冲过去。点了以后再点敌舰", false), new(SeaBtn.Stop, "stop", "停船", "X", "停下来。修船、救火快些，也最好打", false),
        new(SeaBtn.Sail, "sail", "航速", "G", "挂多少帆、开多快", true), new(SeaBtn.Fire, "fire", "开火", "V", "什么时候开火。停火的船不容易被发现", true), new(SeaBtn.Msl, "mfp", "导弹", "N", "反舰导弹打谁", true), new(SeaBtn.Shot, "shot", "炮弹", "C", "打哪种弹。自动是炮长按距离和目标挑", true), new(SeaBtn.Aim, "aim", "瞄准", "T", "往船上哪里打", true),
        new(SeaBtn.Torp, "torp", "鱼雷", "Shift+O", "什么时候放鱼雷：舰长看着办、攒着等你下令、一条不放", true), new(SeaBtn.TorpGo, "torpgo", "放鱼雷", "O", "点了以后再点敌舰，管够的都朝它放出去", false), new(SeaBtn.Dive, "dive", "下潜", "H", "水面、潜望镜深度、深潜，按一下换一档", true), new(SeaBtn.Smoke, "smoke", "放烟幕", "Y", "挡住炮手和测距仪。烟随风走，发烟的料有数", true), new(SeaBtn.Mine, "mine", "布雷", "M", "一路走一路布水雷，再按停下", true),
        new(SeaBtn.Radar, "radar", "雷达", "I", "开着看得远，可是别人能截到你的电波", true), new(SeaBtn.Sonar, "sonar", "声呐", "P", "主动声呐听得准，也把自己暴露给潜艇", true), new(SeaBtn.Fly, "fly", "舰载机", "K", "自己挑目标出击，还是等你下令", true), new(SeaBtn.Recall, "recall", "召回机群", "J", "天上还没动手的飞机都叫回来", false),
        new(SeaBtn.Under, "under", "水下视角", "U", "到水面以下去看", false), new(SeaBtn.Flee, "flee", "脱离", "R", "朝自己来的那边撤。出了战场就算走脱，不算沉", false)];
    public static readonly (WingBtn B, string Key, string Name, string Hot, string Tip)[] Wing = [(WingBtn.Free, "free", "自主作战", "F", "自己找目标打"), (WingBtn.Hold, "stop", "原地盘旋", "X", "就在现在的地方转圈等着"), (WingBtn.Guard, "sail", "护住母舰", "G", "回母舰上空巡逻"), (WingBtn.Home, "recall", "返航", "J", "回去降落，装弹加油")];
    public static readonly string[] Pace = ["auto", "full", "battle", "stop"], FireK = ["free", "close", "hold"], MslK = ["free", "aim", "hold"];

    public static bool CanRam(ShipType t) => t.RamK > 0 || t.FireShip || t.Prop >= Prop.Steam && !SeaShop.Cold(t) && !SeaShop.TorpBoat(t) && !t.Sub && t.Air.Length == 0;
    // 能不能跳帮：带着能打仗的兵，或者是木船时代的水手。钢铁军舰的船员不会靠帮
    public static bool CanBoard(ShipType t, ShipKit k) => k.Grapples && !t.Sub && (t.Marines > 0 || t.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite);
    public static bool Arrows(ShipType t) => SeaShop.Old(t) && t.Marines * t.BowFrac >= 1;
    static bool HasRadar(ShipKit k) { foreach (var s in k.Sensors) if (s.K is SenseK.Radar or SenseK.FireRadar) return true; return false; } static bool HasSonar(ShipKit k) { foreach (var s in k.Sensors) if (s.K == SenseK.Sonar) return true; return false; }
    static bool Smoker(ShipType t) => t.Prop >= Prop.Steam && !SeaShop.Cold(t) && (t.Dd || t.Small) && !t.Sub; static bool Broadside(ShipType t) => t.Bats.Length > 0;
    static bool Mounted(ShipType t) => SeaShop.Guns(t) > 0 || Arrows(t) || t.Mounts.Length > 0;
    // 打船的炮带着哪几类弹，一类一位。高射炮不算
    static int Kinds(ShipType t) { var db = SeaDb.Get; int k = 0; void G(string gun) { if (gun != null && db.Gun.TryGetValue(gun, out var g)) foreach (short a in g.Shells) k |= 1 << (int)db.ShellOf(a); } foreach (var b in t.Bats) G(b.Gun); foreach (var m in t.Mounts) if ((m.Roles & Role.Ship) != 0) { G(m.Gun); G(m.Gun2); } return k; }
    static bool Any(int k, ShellK a, ShellK b) => (k & (1 << (int)a | 1 << (int)b)) != 0;

    // 这几条船里有一条会，按钮就出现
    public static bool Shown(SeaBtn b, IReadOnlyList<SeaShip> L, bool under)
    {
        if (L.Count == 0) return false; if (b is SeaBtn.Free or SeaBtn.Line or SeaBtn.Stop or SeaBtn.Sail or SeaBtn.Flee) return true; if (b == SeaBtn.Under && under) return true;
        foreach (var s in L) if (Can(b, s.T, s.K)) return true; return false;
    }
    public static bool Can(SeaBtn b, ShipType T, ShipKit K) => b switch
    {
        SeaBtn.Board => CanBoard(T, K), SeaBtn.Ram => CanRam(T), SeaBtn.Fire => Mounted(T), SeaBtn.Msl => T.Ssm.Length > 0, SeaBtn.Shot => Broadside(T) || Picks(Kinds(T)), SeaBtn.Aim => Broadside(T), SeaBtn.Torp or SeaBtn.TorpGo => T.Torp != null && T.Torps > 0, SeaBtn.Dive or SeaBtn.Under => T.Sub, SeaBtn.Smoke => Smoker(T), SeaBtn.Mine => T.Mine != null && T.Mines > 0,
        SeaBtn.Radar => HasRadar(K), SeaBtn.Sonar => HasSonar(K) && !T.Sub, SeaBtn.Fly or SeaBtn.Recall => T.Air.Length > 0, _ => true
    };
    public static string Name(SeaBtn b, IReadOnlyList<SeaShip> L, SeaSnap S) { switch (b) { case SeaBtn.Sail: foreach (var s in L) if (SeaShop.Sails(s.T)) return "帆"; return "航速"; case SeaBtn.Fire: foreach (var s in L) if (!SeaShop.Old(s.T)) return "开火"; return "放箭"; case SeaBtn.Dive: foreach (var s in L) if (s.T.Sub) return Deep(S.S[s.Id].Plan.Depth) switch { 0 => "下潜", 1 => "深潜", _ => "上浮" }; return "下潜"; default: return All[(int)b].Name; } }
    static SeaShip Pick(SeaBtn b, IReadOnlyList<SeaShip> L) { foreach (var s in L) if (Can(b, s.T, s.K)) return s; return L.Count > 0 ? L[0] : null; }
    // 潜艇想待的深度算哪一档：0 水面，1 潜望镜深度，2 深潜。按一下往后换一档，按钮上写的就是要换成的那一档
    public static int Deep(float d) => d <= 1 ? 0 : d < 25 ? 1 : 2;
    // 按钮下面那行小字：现在是哪一档，看第一条会这个的船
    public static string Now(SeaBtn b, IReadOnlyList<SeaShip> L, SeaSnap S)
    {
        if (!All[(int)b].Cycle || Pick(b, L) is not { } s) return ""; ref var p = ref S.S[s.Id].Plan; switch (b)
        {
            case SeaBtn.Sail: return SeaTxt.W((SeaShop.Sails(s.T) ? "SL." : "SM.") + Pace[(int)p.Pace], p.Pace == SpeedP.Stop ? "停" : "舰长定"); case SeaBtn.Fire: return SeaTxt.W((SeaShop.Old(s.T) ? "OFL." : "FL.") + FireK[(int)p.Fire]); case SeaBtn.Msl: return SeaTxt.W("ML." + MslK[(int)p.Msl]); case SeaBtn.Shot: return ShellName(p.Shell); case SeaBtn.Aim: return AimName(p.Aim);
            case SeaBtn.Torp: return p.Torp switch { TorpP.Free => "自己放", TorpP.Order => "等你下令", _ => "不放" }; case SeaBtn.Dive: return Deep(p.Depth) switch { 0 => "水面", 1 => "潜望镜深度", _ => "深处" }; case SeaBtn.Smoke: { int left = s.Id < S.Unders.Length ? S.Unders[s.Id].Smoke : 0; return left <= 0 ? "没有了" : p.Smoke ? $"放着 {left / 60}:{left % 60:00}" : $"够放 {Math.Max(1, left / 60)} 分"; } case SeaBtn.Mine: { int left = s.Id < S.Unders.Length ? S.Unders[s.Id].Mines : 0; return left <= 0 ? "布完了" : p.Lay ? $"在布 剩{left}" : $"有 {left} 颗"; } case SeaBtn.Radar: return p.Radar ? "开着" : "关着"; case SeaBtn.Sonar: return p.Sonar ? "开着" : "关着"; case SeaBtn.Fly: return p.Fly ? "自动出击" : "听你的"; default: return "";
        }
    }
    public static string ShellName(ShellP p) => p switch { ShellP.Auto => "自动", ShellP.Solid => SeaTxt.W("HL.round", "实心弹"), ShellP.Double => SeaTxt.W("HL.dbl", "双弹"), ShellP.Chain => SeaTxt.W("HL.chain", "链弹"), ShellP.Grape => SeaTxt.W("HL.grape", "葡萄弹"), ShellP.Shell => "爆破弹", ShellP.Ap => "穿甲弹", _ => "榴弹" };
    public static string AimName(AimP p) => p switch { AimP.Hull => SeaTxt.W("AL.hull", "船壳"), AimP.Rig => SeaTxt.W("AL.rig", "桅帆"), AimP.Deck => "甲板", _ => SeaTxt.W("AL.mix", "兼顾") };
    // 这条船有哪几种弹可挑。舷炮是实心弹、双弹、链弹、葡萄弹；别的炮看弹药库里真有哪几类，只有一类就没得挑
    public static List<ShellP> Shells(ShipType t) { var L = new List<ShellP> { ShellP.Auto }; int k = Kinds(t); bool bat = t.Bats.Length > 0; if (bat) L.AddRange([ShellP.Solid, ShellP.Double, ShellP.Chain, ShellP.Grape]); if (!bat && !Picks(k)) return L; if (!bat && Any(k, ShellK.Ball, ShellK.Bolt)) L.Add(ShellP.Solid); if (Any(k, ShellK.Shell, ShellK.Fire)) L.Add(ShellP.Shell); if (Any(k, ShellK.Ap, ShellK.Sap)) L.Add(ShellP.Ap); if (Any(k, ShellK.He, ShellK.He)) L.Add(ShellP.He); return L; }
    static bool Picks(int k) => (Any(k, ShellK.Ball, ShellK.Bolt) ? 1 : 0) + (Any(k, ShellK.Shell, ShellK.Fire) ? 1 : 0) + (Any(k, ShellK.Ap, ShellK.Sap) ? 1 : 0) + (Any(k, ShellK.He, ShellK.He) ? 1 : 0) >= 2;

    // 按一下变成什么命令。循环的从第一条会的船现在那一档往后推，全体改成同一档
    public static SeaOrder Next(SeaBtn b, IReadOnlyList<SeaShip> L, SeaSnap S)
    {
        var s = Pick(b, L); var p = s != null ? S.S[s.Id].Plan : default; var o = new SeaOrder { Tgt = -1, Wing = -1, Ship = -1 }; SeaOrder Q(SeaCmd c, int arg = 0) { o.C = c; o.Arg = (byte)arg; return o; }
        switch (b)
        {
            case SeaBtn.Free: return Q(SeaCmd.Free); case SeaBtn.Stop: return Q(SeaCmd.Stop); case SeaBtn.Flee: return Q(SeaCmd.Flee); case SeaBtn.Sail: return Q(SeaCmd.Pace, p.Pace == SpeedP.Auto ? 1 : p.Pace == SpeedP.Full ? 2 : 0); case SeaBtn.Fire: return Q(SeaCmd.Fire, ((int)p.Fire + 1) % 3); case SeaBtn.Msl: return Q(SeaCmd.Msl, ((int)p.Msl + 1) % 3);
            case SeaBtn.Shot: { var A = Shells(s.T); int i = A.IndexOf(p.Shell); return Q(SeaCmd.Shell, (int)A[(i + 1) % A.Count]); } case SeaBtn.Aim: return Q(SeaCmd.Aim, ((int)p.Aim + 1) % (s != null && s.T.Marines > 0 ? 4 : 3)); case SeaBtn.Torp: return Q(SeaCmd.Torp, p.Torp switch { TorpP.Free => 2, TorpP.Order => 3, _ => 1 });
            case SeaBtn.Dive: return Q(SeaCmd.Dive, (Deep(p.Depth) + 1) % 3); case SeaBtn.Smoke: return Q(SeaCmd.Smoke, p.Smoke ? 0 : 1); case SeaBtn.Mine: return Q(SeaCmd.Mine, p.Lay ? 0 : 1); case SeaBtn.Radar: return Q(SeaCmd.Radar, p.Radar ? 0 : 1); case SeaBtn.Sonar: return Q(SeaCmd.Sonar, p.Sonar ? 0 : 1); case SeaBtn.Fly: return Q(SeaCmd.Fly, p.Fly ? 0 : 1); case SeaBtn.Recall: return Q(SeaCmd.Recall); default: return Q(SeaCmd.Free);
        }
    }
    // 按下去的样子：选中的船全在这么干
    public static bool Pressed(SeaBtn b, IReadOnlyList<SeaShip> L, SeaSnap S) { if (L.Count == 0) return false; foreach (var s in L) { ref var p = ref S.S[s.Id].Plan; bool on = b switch { SeaBtn.Free => !p.ByPlayer, SeaBtn.Stop => p.ByPlayer && p.Act == Act.Hold, SeaBtn.Flee => p.Act == Act.Flee, SeaBtn.Ram => p.Act is Act.Ram or Act.Fire, SeaBtn.Board => p.Act == Act.Board, SeaBtn.Smoke => p.Smoke, SeaBtn.Mine => p.Lay, _ => false }; if (!on) return false; } return true; }
}
