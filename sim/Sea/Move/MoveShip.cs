using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

public partial struct Way { public float Rate, Stroke, Puff, Fill; }                               // Rate 每分钟划几桨，Stroke 这一桨划到哪了 0..1（两舷同步，画面照它摆桨）；Puff 桨手还剩几成冲刺的力气；Fill 帆吃着几成风，负的是压帆刹船
public partial struct ShipSnap { public float Side, Rate, Stroke, Puff, Fill; }

// 船上归航行那一组管的东西：引水员记着的事、撞船和搁浅的记录
public sealed partial class SeaShip
{
    public Keel Keel; public SeaRoads Roads;                                                      // 这型船的水动力；这种吃水走得通的水道
    public float TurnK, SailTo, NoGo, Canvas = 1, CanvasZ;                                         // 回转半径几个船长；要挂几成帆；离风多近就走不动；帆还剩几成、受风中心比完好时偏前多少
    public int LeeTill = -9999; public float LeeDir;                                               // 离浅滩太近，改走哪个方向，守到哪一步
    public sbyte Tack, Wear; public float WearTo;                                                  // 抢风走的是哪一边；正在往哪边转过去（转完清零）、转到哪
    public int BackTill = -9999, OarsIn = -9999, HitAt = -9999, HitWith = -1, ShearAt = -9999, SailAt = -9999, OffAt = -9999; public float Wish, WishV, Support, Grind, DepthWas, ListWas, TrimWas; // 倒车到哪一步；收桨到哪一步；上次撞上谁；Support 船底压在海底的几成重量
    // 走过的航迹：每四分之一个船长记一点，留最近十六个船长。自己在 Move 里写，跟在后面的船下一步的引水里读
    public const int TrailLen = 64; public readonly Vector2[] Trail = new Vector2[TrailLen]; public int TrailN;
    public void Laid() { float sn = MathF.Sin(P.Dir), cs = MathF.Cos(P.Dir); TrailN = TrailLen; for (int i = 0; i < TrailLen; i++) { float d = (TrailLen - 1 - i) * .25f * H.L; Trail[i] = new Vector2(P.X - sn * d, P.Z - cs * d); } }                            // 开场当作是直着开过来的
    public void Mark() { var q = Trail[(TrailN - 1) & TrailLen - 1]; float dx = P.X - q.X, dz = P.Z - q.Y, d = dx * dx + dz * dz, st = .25f * H.L; if (d < st * st) return; if (d > 9 * st * st) { Laid(); return; } Trail[TrailN++ & TrailLen - 1] = new Vector2(P.X, P.Z); if (TrailN > 1 << 28) TrailN -= 1 << 27; }
    partial void MoreMove()
    {
        Keel = Keel.Of(H); TurnK = Keel.Turn0; if (T.TurnD > 0) TurnK = .455f * T.TurnD / L0 / (1 + Math.Clamp(Keel.TurnFn * (.72f * Keel.Vm / MathF.Sqrt(9.81f * L0) - .28f), 0, 1.5f));
        Way.V = Set.V; Way.Fuel = 1; Way.Puff = 1; Way.Fill = 1; Way.Sail = SailTo = T.Prop == Prop.Sail ? .6f : 0;
    }
    float L0 => H.L;
    // 某个岗位的人还剩几成。岗位表由船员那一组填，没填时按全船的人算
    public float Manned(Post p) { int full = PostFull[(int)p]; return full > 0 ? M0.Clamp01((float)Posts[(int)p] / full) : M0.Clamp01((float)Hands / Math.Max(1, Men.All)); }
}
public sealed partial class SeaSnap
{
    partial void TakeMove(SeaBattle b) { for (int i = 0; i < b.Ships.Length; i++) { ref readonly var w = ref b.Ships[i].Way; ref var q = ref S[i]; q.Side = w.Side; q.Rate = w.Rate; q.Stroke = w.Stroke; q.Puff = w.Puff; q.Fill = w.Fill; } }
}
