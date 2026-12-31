using System;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 指挥这一组接到合同上的地方：注册、每条船要多记的东西、国家表里多出来的“人的因素”
public sealed partial class SeaParts { static partial void MindReg(SeaParts p) => p.Mind = new Minds(); }

// 司令和舰长的习惯。都是倍数、比例和人的耐心，不是物理量，people.json 按年代、国家改
public sealed partial class Navy
{
    public float Quit = .42f, QuitOdds = 1.5f, Last = .68f, LastOdds = .9f, Brink = .34f;          // 折了几成、对面又强几倍就全军撤；折到 Last 这么多、对面强 LastOdds 倍也撤；三家以上混战时，自己剩不到 Brink 就退出
    public float Line, Stand = 620, Break, Near = 1, Grab = 1;                                       // 纵列想在多远上打（米，0 按贴近距离）；接战多少秒以后各自为战；敌人逼到多近就散开（米，0 按贴近距离）；想打的距离的倍数；靠帮的胆子的倍数
    public Navy Copy() => (Navy)MemberwiseClone();
}

public enum Trade : byte { Row, Sail, Steam, Dd, Boat, Sub, Cv, Fire, Msl }                        // 舰长的行当：桨船和没有炮的船（撞、靠帮、放箭）；舷侧炮的帆船；蒸汽舰和战列舰；驱逐舰；鱼雷艇快艇；潜艇；航母；火船；导弹舰
public enum Way2 : byte { None, Ram, Board, Shoot }                                              // 没有炮的船拿敌船怎么办：撞、靠帮、隔着水放箭
// 一条船的舰长心里记着的事。第一行开局定；第二行司令写（逐个的段里）；其余舰长自己写（并行段，只写自己这条）
[StructLayout(LayoutKind.Auto)] public struct MindS
{
    public Job Job; public Trade Trade; public Act Told; public byte Div; public short Seat; public bool Powder, Asw, Beam; public float Heft, Near, Best, Quick, Gap, AswR; // Told 玩家下的是哪条命令；分量（排水量）；有没有火炮、反潜武器；想打的距离；哪个舷角火力最足；自己全速（米每秒）；和前船隔多远（船头船尾之间）
    public byte Mode; public int Lead, StrikeAt, OffAt; public float U, V, Pace, Want; public bool Quit, Strike, Loose, Screen; // OffAt 哪一步开始撤的；0 自主 1 领头 2 跟着走纵列 3 守着相对领头船的位置（U 左 V 前）；领头的走多快、想在多远上打；Quit 奉命或者伤重退出；Strike 奉命去放雷；Loose 玩家叫它自主，司令不管；Screen 该放烟
    public sbyte Side; public Way2 How; public bool Run, Smoke, Deep, Tired, Out; public int SideTill, HowAt, HowOf, RunAt, Rest, DeepTill, WaitTill, Fail; // 拿哪一舷对着敌人，守到哪一步；怎么打、对谁的、几时重想；冲锋；Rest 到哪一步以前不再冲；Deep 深浅是玩家定的；躲在深处到哪一步；Tired 桨手没力气了，先歇着；Out 正往外划，拉开距离；Fail 想撞、一直没找到机会，有几回了
}
public sealed partial class SeaShip
{
    public MindS M;
    partial void MoreMind()
    {
        M.Lead = M.HowOf = -1; if (Set.As == null && Set.Skill <= 0 && Set.Will <= 0 && Set.Fight <= 0) return; float k0 = K.Skill / MathF.Max(.05f, K.N.Skill); K.N = (Set.As != null ? B.Db.NavyOf(Set.As, K.Era) ?? K.N : K.N).Copy(); // 剧本：每条船自己的舰长和船员
        if (Set.Skill > 0) K.N.Skill = Set.Skill; if (Set.Will > 0) K.N.Will *= Set.Will; if (Set.Fight > 0) K.N.Board = Set.Fight; K.Skill = Men.Skill = K.N.Skill * k0;
    }
}
public partial struct ShipSnap { public Job Job; public byte Mode; }                              // 舰队里干什么、这会儿是不是跟着队形走：界面想写就写
public sealed partial class SeaSnap { partial void TakeMind(SeaBattle b) { for (int i = 0; i < S.Length; i++) { S[i].Job = b.Ships[i].M.Job; S[i].Mode = b.Ships[i].M.Mode; } } }
