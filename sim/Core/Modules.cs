using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 身体之间的碰撞：人挤人、马撞人、大象和车辆碾过去、挤出房屋和树干、站到地面上。实现在 Bodies.cs
public sealed partial class Bodies
{
    public readonly Battle B; public Bodies(Battle b) { B = b; Init(); }
    partial void Init(); partial void StepX();
    public void Step() { StepX(); var M = B.M; for (int i = 0; i < M.N; i++) if (M.Here(i)) { M.Deep[i] = B.L.Deep(M.X[i], M.Z[i]); if (M.In[i] < 0) M.Y[i] = B.L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Vx[i] = (M.X[i] - M.Px[i]) / C.DT; M.Vz[i] = (M.Z[i] - M.Pz[i]) / C.DT; } }
}

// 视野，全年代一套：距离、夜雾、遮挡、显眼程度。结果写进 U.Near、U.Seen、U.SeenBy
public sealed partial class Sight
{
    public readonly Battle B; public Sight(Battle b) { B = b; }
    partial void StepX(); public void Step() => StepX();
    public float Eye(int i) { var M = B.M; return M.Sta[i] switch { Pose.Prone => .42f, Pose.Crouch => 1f, _ => M.Mnt[i] switch { Mount.Horse => 2.4f, Mount.Elephant => 3.4f, Mount.Chariot => 2.2f, _ => 1.6f } }; }
    public bool Hidden(Unit u, byte fac) => u.Fac != fac && B.Foe(u.Fac, fac) && (u.SeenBy >> fac & 1) == 0; // 对这个阵营来说看不见
}

// 走法。寻路代价按这个分
public enum NavC : byte { Foot, Skirm, Horse, Gun, Elephant, Chariot, TankBig, Tank, Wheel, Push, N }

// 寻路。4 米一格盖住 ±648。实现在 Nav.cs
public sealed partial class Nav
{
    public readonly LandState L; public Nav(LandState l) { L = l; Init(); }
    partial void Init();
    // 从 a 到 b 的折点（不含起点、含终点）。danger 是每格的附加倍数，可以为 null。走不到就去最近能到的地方
    public List<Vector2> Path(NavC c, float x0, float z0, float x1, float z1, Func<int, float> danger = null) { List<Vector2> r = null; PathX(c, x0, z0, x1, z1, danger, ref r); return r ?? [new(x1, z1)]; }
    partial void PathX(NavC c, float x0, float z0, float x1, float z1, Func<int, float> danger, ref List<Vector2> r);
    public float Cost(NavC c, float x, float z) { float r = 1; CostX(c, x, z, ref r); return r; }          // 走一米相当于走平地几米；无穷大是过不去
    partial void CostX(NavC c, float x, float z, ref float r);
    public bool Snap(NavC c, ref float x, ref float z) { bool ok = true; SnapX(c, ref x, ref z, ref ok); return ok; } // 挪到最近的能站的地方
    partial void SnapX(NavC c, ref float x, ref float z, ref bool ok);
    public void Touch(float x, float z, float r) => TouchX(x, z, r); partial void TouchX(float x, float z, float r); // 地形、房屋变了，重算这一圈
}

public enum CovK : byte { Step, Comm, Hole, Bag, Wall, Hedge, Hog, Bank, Corner, Back, Win, Post, Ruin, Rub, Wreck, Tree, Rock, Pill }
public struct CovSlot { public float X, Z, Nx, Nz, Yy; public CovK K; public int Owner, Ref; public sbyte Up, Side; public short Room; public bool Dead; } // Owner 占着的兵 −1 空；Ref 房屋、碉堡、残骸号；Up 楼层；Side 墙面，−1 门后或楼梯 −2 预备；Yy 站得高多少
public readonly record struct CovKind(string Name, Pose Hide, Pose Shoot, float Q, float Qd, float Arc, float W, bool Fire, bool Omni);

// 掩体位置，见 docs/spec/sim_modern.md 第 12 节。实现在 Cover.cs
public sealed partial class Cover
{
    public readonly LandState L; public CovSlot[] S = []; public int N; public Cover(LandState l) { L = l; Init(); }
    partial void Init();
    public static readonly CovKind[] Kinds = [
        new("战壕", Pose.Crouch, Pose.Stand, .86f, .985f, -1, 1f, true, false), new("交通壕", Pose.Crouch, Pose.Stand, .97f, .985f, -1, .42f, false, false), new("弹坑", Pose.Prone, Pose.Prone, .60f, .93f, -.1f, .66f, true, false), new("沙袋墙", Pose.Crouch, Pose.Crouch, .66f, .95f, .25f, .86f, true, false), new("石墙", Pose.Crouch, Pose.Crouch, .62f, .95f, .3f, .82f, true, false), new("树篱", Pose.Crouch, Pose.Crouch, .16f, .24f, .2f, .36f, true, false), new("钢拒马", Pose.Prone, Pose.Prone, .34f, .55f, .1f, .52f, true, false), new("路堤", Pose.Prone, Pose.Prone, .62f, .95f, .2f, .74f, true, false), new("屋角", Pose.Crouch, Pose.Stand, .60f, .97f, .42f, .72f, true, false),
        new("屋后", Pose.Crouch, Pose.Stand, .97f, .97f, .5f, .34f, false, false), new("房子", Pose.Crouch, Pose.Stand, .74f, .97f, -1, .94f, true, false), new("房子", Pose.Crouch, Pose.Stand, .9f, .97f, -1, .4f, false, false), new("废墟", Pose.Crouch, Pose.Crouch, .60f, .93f, -1, .84f, true, false), new("瓦砾", Pose.Prone, Pose.Prone, .52f, .86f, -1, .68f, true, false), new("残骸", Pose.Crouch, Pose.Stand, .60f, .96f, .3f, .76f, true, false), new("树干", Pose.Crouch, Pose.Stand, .44f, .80f, .5f, .46f, true, true), new("石头", Pose.Crouch, Pose.Crouch, .58f, .92f, .4f, .62f, true, true), new("碉堡", Pose.Stand, Pose.Stand, .95f, .995f, -1, 1.1f, true, false)];
    // 在 (x,z) 附近挑 n 个朝 (tx,tz) 方向的好位置，按好坏排序返回位置号。free 判断能不能占
    public List<int> Pick(float x, float z, float tx, float tz, int n, float r, Func<int, bool> free, bool fire = true, bool win = false, float min = .12f) { List<int> o = []; PickX(x, z, tx, tz, n, r, free, fire, win, min, o); return o; }
    partial void PickX(float x, float z, float tx, float tz, int n, float r, Func<int, bool> free, bool fire, bool win, float min, List<int> o);
}

// 房屋、地形的改动。实现在 LandState.Ruin.cs
public sealed partial class LandState
{
    public Nav Nav; public Cover Cover;                                     // Battle 建好以后填上，破坏之后要通知它们
    public void Step(Battle b) => StepX(b);                                 // 每刻末尾：把积攒的改动落实、火势蔓延、更新路网
    partial void StepX(Battle b);
    // 画面自己那一份 LandState 用：照着事件（Crater WireCut WallHit PanelFall RoofFall Raze Core Ignite…）做同样的改动，不再产生新事件
    public void Apply(in Ev e) => ApplyX(e); partial void ApplyX(in Ev e);
}

// 胜负
public sealed partial class Battle { void Judge() => JudgeX(); partial void JudgeX(); }

// 各模块在自己的静态 Register() 里往 Battle.Brains / Mods / Commanders 登记；这里统一调用一次
public static partial class Registry { static bool _d; static readonly object _l = new(); public static void Init() { lock (_l) { if (_d) return; _d = true; Form(); Squad(); Vehicle(); Air(); Ai(); } } static partial void Form(); static partial void Squad(); static partial void Vehicle(); static partial void Air(); static partial void Ai(); }
