
namespace Era.Sim.Sea;

// 数据那一组补在公用类型上的字段。都是载入以后不变的资料

// 一发是哪一类弹：选弹种的人（舰长、炮术）按它挑，不用猜弹的名字。和命令里的 ShellP 对应：Solid→Ball Bolt，Chain，Grape，Shell→Shell Fire，Ap→Ap Sap，He→He Shell
public enum ShellK : byte { Ball, Chain, Grape, Bolt, Fire, Shell, Ap, Sap, He, Aa }            // 实心圆弹、链弹、葡萄弹、弩矢和线膛实心弹、火罐火油、黑火药爆炸弹、穿甲弹、半穿甲弹、高爆弹、高射机关炮弹

public partial struct Plate { public short For; public float Tilt; } // For：只护某一种炮（炮的编号加一，0 是主炮塔）；Tilt：板向外倾斜几弧度（上沿靠外，弹从上面来斜得更厉害）；负数是上沿靠里，防护巡洋舰穹甲两边的斜坡就是这样写的，弹从上面来反而更正。隔壁（ArmourAt.Bulk）有两种：Z0 等于 Z1 是横的，挡在装甲带两头；Z0 小于 Z1 是顺着船边的防雷隔壁

public sealed partial class SteelDef { public float K = 1; }                                       // 厚度质量系数：1 毫米这种钢抵几毫米轧制均质装甲。S = K^1.45

public sealed partial class SeaGun { public bool Black; public string Kind; }                      // Black 发射药是黑火药（烟大）；Kind 年代大类，只有数据自检用

public sealed partial class ChargeDef { public float V; }                                          // 助飞的反潜导弹、火箭每秒飞几米（0 是抛出去的，按射程自己落）
public sealed partial class SensorDef { public float AirRange, Passive, Base; }                    // AirRange 对飞机（雷达截面 5 平方米）看多远；Passive 潜艇声呐只听不发时，听到全速的驱逐舰有多远；Base 测距仪基线（米）
public sealed partial class SeaMsl { public float PkLow = .5f, Dia = .4f, Hit; public bool Mid, Tail, Water; } // PkLow 打掠海目标再乘的数；Dia 弹径（米）；Hit 撞船时还剩多重（千克）；Mid 有中段指令（可以打自己看不见的）；Tail 只能追着尾巴打；Water 末段入水打水下船壳
public sealed partial class PlaneDef { public string Aam2; public int NAam2, NTorp = 1; public bool Vtol; } // 第二种空空导弹；一次带几条鱼雷；垂直起降（海鹞、雅克-38）

public sealed partial class ShipType
{
    public float Skin, DispSub;                                                                    // 没有装甲的地方船壳有多厚（毫米，钢种看 SkinSteel；潜艇是耐压壳）；潜艇水下排水量（吨）
    public short SkinSteel = -1;                                                                   // −1 是普通船用钢（mild）
    public bool Pegged;                                                                            // 船壳是榫片拼的或者绳子缝的薄板（铁钉搭接的长船以前），受力时接缝先张开
    public int Wheels;                                                                             // 车船：一边几个踩的桨轮（0 是划桨或挂帆的）；踩轮子的人算在 Rowers 里，Oars 空着
    public int Max => Web.max;                                                                     // 自动配兵时一方最多几份
    public string[] Origs = [];                                                                    // 舰名的原文，和 Names 一一对应（没有原文的重复中文名）
    public string RealSrc;                                                                         // 排水量、装甲、推进这几项的出处
    public (int groups, int barrels, float hi, float mid, float low, float hp, int max, float unit) Web; // 网页版的炮组数、炮管数、防空三档、血量、上限、一份的价钱，只给对账用
}

public sealed partial class Navy { public float Quiet = 1; }                                         // 自家潜艇噪音（越大越吵），从船厂和保养来
public sealed partial class SeaMapDef { public string[] Names = []; }                               // 当年双方的叫法（网页版 nm：游戏里没有的那一国也有名字）

public sealed partial class SeaDb
{
    public ShellK[] Shells = [];                                                                   // 和 Ammo 一一对应
    public ShellK ShellOf(int ammo) => ammo >= SeaC.AmmoBase ? Shells[ammo - SeaC.AmmoBase] : ShellK.Bolt; // 陆战弹药表里的一律当弩矢看
    public string Words0;                                                                          // 资料说明里的总出处
}
