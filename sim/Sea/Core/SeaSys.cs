using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 并行段里往外说的话全放这里：事件、伤害、要新放出去的东西。每条船一份，段末按船号从小到大收拢，所以结果和线程无关
public sealed class SeaOut
{
    public readonly Lot<Ev> Ev = new(8); public readonly Lot<Harm> Harm = new(8); public readonly Lot<SeaShot> Shot = new(16); public readonly Lot<Torp> Torp = new(4); public readonly Lot<Msl> Msl = new(4); public readonly Lot<Craft> Plane = new(4); public readonly Lot<Mine> Mine = new(2); public readonly Lot<Charge> Charge = new(4); public readonly Lot<Cloud> Cloud = new(4); public readonly Lot<Raft> Raft = new(2);
    public readonly Lot<(int ev, PoolK k, int i)> New = new(4);                                   // 第几条事件说的是哪个池子里这回新放的第几件，收拢时换成真编号
    public bool Any => Ev.N + Harm.N + Shot.N + Torp.N + Msl.N + Plane.N + Mine.N + Charge.N + Cloud.N + Raft.N > 0;
    // 没填的编号一律 −1。Time 由收拢的人填
    public ref Ev Say(EvT t, Vector3 p, int a = -1, int b = -1, int c = -1, float f = 0, float g = 0) { ref var e = ref Ev.Add(); e = new Ev { T = t, P = p, A = a, B = b, C = c, F = f, G = g, Fac = 255 }; return ref e; }
    // “放出去了”：说的是刚刚放进这个 Out 的那一件（先 o.Msl.Add(…)，紧接着 o.Go(…)）。它这时还没有编号，事件的 B 由收拢的人填成真编号。TorpGo MslGo ChargeGo MineLay CatShot ManOver 都用它
    public ref Ev Go(EvT t, PoolK k, Vector3 p, int a, int c = -1, float f = 0, float g = 0)
    {
        int n = k switch { PoolK.Shot => Shot.N, PoolK.Torp => Torp.N, PoolK.Msl => Msl.N, PoolK.Plane => Plane.N, PoolK.Mine => Mine.N, PoolK.Charge => Charge.N, PoolK.Cloud => Cloud.N, _ => Raft.N }; if (n == 0) throw new InvalidOperationException($"{t}：先把东西放进 Out，再说放出去了"); New.Add((Ev.N, k, n - 1)); return ref Say(t, p, a, -1, c, f, g);
    }
    public ref Harm Hurt(int ship, HarmK k, Weap arm, int by, byte fac, float a, float b = 0, float c = 0) { ref var h = ref Harm.Add(); h = new Harm { Ship = ship, K = k, Arm = arm, By = by, ByPlane = -1, Fac = fac, A = a, B = b, C = c, Comp = -1, Idx = -1, Ammo = -1 }; return ref h; }
}

// 子系统的公共样子。SeaBattle 每步按固定次序叫这些钩子，各组只填自己用得着的。
// 【逐个】主线程按编号顺序做，可以改自己管的任何东西、往池子里加减；【并行】每条船一个任务，只许写这条船里归自己管的块、自己的数组里这条船那一格、和 o；
// 看别的船只许看它的 Q、A0（上一步的位姿）和这一段里没有人写的块。段的次序和每段谁写什么见 docs/spec/naval/teams.md 第 3、4 节
public abstract class SeaSys
{
    public SeaBattle B;
    public virtual void Start() { }                              // 【逐个】船都建好以后一次
    public virtual void Begin() { }                              // 【逐个】每步开头
    public virtual void Look(SeaShip s, SeaOut o) { }               // 【并行】观察：只写本船看见了什么
    public virtual void Looked() { }                             // 【逐个】合进各队的接触表
    public virtual void Chief(SeaFac f) { }                      // 【逐个】司令，每方 ChiefEvery 步一次、各方错开
    public virtual void Think(SeaShip s, SeaOut o) { }              // 【并行】舰长、引水。隔几步想一次由自己看 B.Due
    public virtual void Arm(SeaShip s, SeaOut o) { }                // 【并行】瞄准、装填、开火、放雷、发导弹
    public virtual void Move(SeaShip s, SeaOut o) { }               // 【并行】动力、航行、浪
    public virtual void Touch() { }                              // 【逐个】船碰船、搁浅、钩住、接舷
    public virtual void Fly() { }                                // 【逐个】飞着跑着的东西推进一步。里面自己用 B.Par 并行飞，再按 (时间, 编号) 逐个结算
    public virtual void Settle(SeaShip s, ReadOnlySpan<Harm> h, SeaOut o) { }   // 【并行】这条船这一步挨的全部伤害，一次结算。只有损伤那一组填
    public virtual void After(SeaShip s, SeaOut o) { }              // 【并行】进水、火势、抽水、装弹的人、士气。这里再造成的伤害下一步才结算
    public virtual void Judge() { }                              // 【逐个】每 JudgeEvery 步一次
}

// ---- 损伤那一组 ----
public abstract class SeaShots : SeaSys // 弹丸
{
    // 从 from 打到 to 该朝哪打。vt 目标的速度，vs 自己船的速度，都是对海面的；high 走高弹道；打不到返回 false。
    // 给出的 v 是对自己船的炮口初速，长度正好是 v0：炮手在它上面加散布，放出去的弹是 V = v + s.Vel。里面按 v + vs 飞（空气阻力是对海面算的，只把 vs 从 vt 里减掉远了会偏几十米），风按 B.Wind，和真飞同一个积分
    public abstract bool Aim(AmmoDef a, float v0, Vector3 from, Vector3 to, Vector3 vt, Vector3 vs, bool high, out Vector3 v, out float tof);
    public abstract float Range(AmmoDef a, float v0, float elMax);                                 // 仰角不超过 elMax 时最远打多远
    public abstract void At(AmmoDef a, float v0, float d, out float v, out float fall, out float tof);   // 打到 d 米远时的速度、落角、时间
    public abstract float Effect(AmmoDef a, SeaShip tgt, float d, float bearing);                  // 选弹和挑目标用：这种弹在这个距离、从这个方向打中它一发，估计废掉它几成 0..1。打不动就是 0
}
public abstract class SeaHarm : SeaSys // 船的损伤、进水、火、沉没
{
    public abstract void Burst(Vector3 p, BurstDef w, int by, byte fac, Weap arm, SeaOut o);           // 【逐个】半空、水面、甲板上炸开：把破片、火、近失弹的水下冲击分给附近的船
    public abstract void Under(Vector3 p, float kg, int by, byte fac, Weap arm, SeaOut o);             // 【逐个】水下爆炸：鱼雷、水雷、深弹、近失弹
    public abstract Cond Condition(SeaShip s);                                                    // 船况：界面、选目标、判战力用。纯函数
}
public struct Cond { public float Hull, Flood, Fire, Guns, Move, Crew, Command, All; }              // 都是 0..1，1 是完好（Flood、Fire 是 0 完好）；All 合成一个数，战力条用它
// ---- 航行那一组 ----
public abstract class SeaMotion : SeaSys
{
    public abstract float Top(SeaShip s, float dir);                                              // 现在朝 dir 走最快多少（米每秒）：风、桨手、机器、进水、断桅都算上。纯函数
    public abstract bool Path(SeaShip s, float x, float z, out float dir, out float left);        // 绕开陆地和浅滩去那里，现在该朝哪走、还有多远；去不了返回 false。【并行段可调，只读】
    public abstract float TurnR(SeaShip s, float v);                                              // 这个速度的回转半径
}
// ---- 炮和人那一组 ----
public abstract class SeaGuns : SeaSys
{
    public Link[] Links = new Link[64]; public int LinkN;                                         // 钩在一起的船。这一组在 Touch 里增删；航行那一组照着把两条船拉住
    public abstract float Reach(SeaShip s, float bearing, bool good);                             // 这个方向上最远打多远；good 只算打得准的距离
    public abstract int Bears(SeaShip s, SeaShip t, out int ready, out float p);                   // 几座炮现在够得着它、装好的有几座、每发大概几成把握（界面的悬停提示和选目标用）
    public abstract float BoardOdds(SeaShip a, SeaShip b);                                        // a 跳上 b 去，双方白刃力量之比
    public abstract float Power(SeaShip s);                                                       // 这条船炮火还剩几成
}
// ---- 水下和侦察那一组 ----
public abstract class SeaSense : SeaSys
{
    // 舰长、火控、鱼雷、导弹问敌船只许用下面两个：自己看见的马上能用，队友看见的要等旗号或电报传过来。B.Of、B.Know 是全队的汇总，只给司令、快照和小地图。都只读，第 4 段以后哪个线程都能调
    public abstract bool Sees(SeaShip s, int ship);                                               // 这条船自己最近一次扫的时候看见它了（用什么看见的都算）
    public abstract bool Knows(SeaShip s, int ship, out Contact c);                               // 这条船知道它在哪吗：自己看见的给即时的；不然给队友报来的，要过了报信的时间（ShipKit.CommT）又联络得上（CommR），位置和误差是报的那一刻的。新不新鲜用 B.Fresh(c)
    public abstract float See(SeaShip from, SeaShip to);                                          // 现在最远多远能看见它（只算眼睛和测距仪）；界面画圈、舰长估计自己会不会被发现
    public abstract float RangeErr(SeaShip s, SeaShip to, float d);                                // 这条船量这个目标的距离，一个标准差差几米
    public abstract bool Lit(int team, int plane);                                                // 这队发现了这架飞机吗（飞机池里的下标）
}
public abstract class SeaUnder : SeaSys
{
    public abstract bool TorpAim(SeaShip s, SeaShip t, out float dir, out float run, out bool slow);   // 放鱼雷该朝哪个世界方向、跑多远、用不用慢档
    public abstract float TorpReach(SeaShip s);                                                   // 还有鱼雷时最远能打多远，没有就是 0
    public abstract float Cover(Vector3 a, Vector3 b, bool radar);                                // 视线穿过的烟有多浓 0..1
}
// ---- 天上那一组 ----
public abstract class SeaAir : SeaSys
{
    public abstract int Ready(SeaShip s, byte role, out int hangar);                              // 甲板上备好几架、机库里还有几架。role 同 Plane.Role
    public abstract float MslReach(SeaShip s, out int left);                                      // 反舰导弹最远打多远、还剩几枚
    public abstract float SamReach(SeaShip s);                                                    // 防空导弹、高炮罩得住多远
    public abstract void Wing(in SeaOrder o);                                                     // 【逐个】给机群的命令，SeaCmd 从 Launch 起的都到这里
}
// ---- 指挥那一组 ----
public abstract class SeaMind : SeaSys
{
    public abstract void Command(in SeaOrder o);                                                  // 【逐个】执行一条命令（玩家和司令都走这里）
}

// 一场仗用的九个子系统。先装替身，再让各组自己换掉：每组在自己的目录里写一个文件实现对应的那个 partial，例如
//   sim/Sea/Move/Reg.cs：public sealed partial class SeaParts { static partial void MoveReg(SeaParts p) => p.Motion = new Motion(); }
// 合同文件谁都不用改，合并也不会撞
public sealed partial class SeaParts
{
    public ShipHulls Hulls; public SeaSense Sense; public SeaMind Mind; public SeaAir Air; public SeaUnder Under; public SeaGuns Guns; public SeaMotion Motion; public SeaShots Shots; public SeaHarm Harm;
    public static string Stubs = "";                                                             // 逗号隔开的名字（hulls,guns…或 all）：这几样强制用替身。查问题时把自己以外的都换回替身，看是谁的错
    public static SeaParts Make()
    {
        var p = new SeaParts(); Stub.Fill(p); var a = (p.Hulls, p.Sense, p.Mind, p.Air, p.Under, p.Guns, p.Motion, p.Shots, p.Harm);
        HullReg(p); HarmReg(p); MoveReg(p); GunsReg(p); UnderReg(p); AirReg(p); MindReg(p);
        if (Stubs != "") { bool Has(string k) => Stubs == "all" || Array.IndexOf(Stubs.Split(','), k) >= 0; if (Has("hulls")) p.Hulls = a.Hulls; if (Has("sense")) p.Sense = a.Sense; if (Has("mind")) p.Mind = a.Mind; if (Has("air")) p.Air = a.Air; if (Has("under")) p.Under = a.Under; if (Has("guns")) p.Guns = a.Guns; if (Has("motion")) p.Motion = a.Motion; if (Has("shots")) p.Shots = a.Shots; if (Has("harm")) p.Harm = a.Harm; }
        return p;
    }
    static partial void HullReg(SeaParts p); static partial void HarmReg(SeaParts p); static partial void MoveReg(SeaParts p); static partial void GunsReg(SeaParts p); static partial void UnderReg(SeaParts p); static partial void AirReg(SeaParts p); static partial void MindReg(SeaParts p);
    // 每一段里谁先谁后。Air 在 Guns 前面：两用炮先问要不要打天上（写 Mount.Duty），剩下的才打船
    public SeaSys[] All => [Sense, Mind, Air, Under, Guns, Motion, Shots, Harm];
    public IEnumerable<(string, object, bool)> List() { bool S(object o) => o.GetType().Name.StartsWith("Stub"); yield return ("hulls", Hulls, S(Hulls)); yield return ("sense", Sense, S(Sense)); yield return ("mind", Mind, S(Mind)); yield return ("air", Air, S(Air)); yield return ("under", Under, S(Under)); yield return ("guns", Guns, S(Guns)); yield return ("motion", Motion, S(Motion)); yield return ("shots", Shots, S(Shots)); yield return ("harm", Harm, S(Harm)); }
}
