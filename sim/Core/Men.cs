using System;

namespace Era.Sim;

// 动作状态，编号和网页版 A 表一致
public enum Do : byte { Idle, March, Run, Ready, Aim, Fire, Reload, Guard, Melee, Kneel, Charge, Dead, Cheer, Push, Ram, Throw, Gallop = 20, Off = 99 }
public enum Pose : byte { Stand, Crouch, Prone }
public enum Mount : byte { Foot, Horse, Elephant, Chariot, Riding }          // Riding：坐在车里、飞机里，不参加碰撞也打不着
public enum ShieldAt : byte { Front, Over, Slung, Locked, Away }             // 朝前 举过头顶 背着 盾墙 出手时偏开
public enum Cause : byte { None, Bullet, Arrow, Melee, Ball, Blast, Frag, Trample, Fire, Fall, Collapse, Forced, Crash }

// 所有士兵，按列存放。一个编队占连续的一段 [U.O, U.O+U.N0)，整场仗编号不变。
// 只放两个以上模块要用的列；只有一种队伍用的列放在各自模块里（Form.cs、Squad.cs）
public sealed class Men
{
    public readonly int N;
    // 位置。P 开头是上一刻的；画面在两刻之间插值。Y 是脚底的高度
    public readonly float[] X, Y, Z, Px, Py, Pz, Dir, Pdir, V, Vx, Vz;
    public readonly byte[] Alive;                       // 0 倒下或离场 1 能打 2 发疯的大象
    public readonly short[] Un;                         // 编队号
    public readonly Do[] St; public readonly float[] T0; // 动作和开始时间
    public readonly float[] Rnd, Pc;                    // 一生不变的随机数 [0,1)；步子快慢 .93..1.08
    // 身体
    public readonly Pose[] Sta, StP; public readonly float[] StT; // 姿势、上一个姿势、改变的时间
    public readonly Mount[] Mnt;
    public readonly short[] Body;                       // PhysDb.Bodies：护甲、盾、体格
    public readonly float[] Shield;                     // 盾还剩几成；0 没有盾或丢了
    public readonly ShieldAt[] ShAt;
    public readonly byte[] Wounds; public readonly float[] Stun; // 受伤次数；眩晕倒地到什么时候
    public readonly float[] Hp;                         // 大象、战车：1 → 0
    public readonly float[] Dose;                       // 热剂量
    // 手里的家伙
    public readonly short[] Arm, Mel;                   // PhysDb.Weapons 投射武器；PhysDb.Melees 近战武器；−1 没有
    public readonly float[] Tm, Sw; public readonly byte[] Load; public readonly short[] Mag; // 装填或瞄准计时、出手冷却、装好没有、弹匣里还能打几次
    public readonly int[] Foe, Aim;                     // 近身的敌人；瞄着的敌人；−1 没有
    public readonly float[] ShotT, HitT;                // 上次开火、上次近战出手的时间
    public readonly byte[] Up; public readonly float[] Dk; // 从掩体后探出来了；还要缩多久
    public readonly float[] WalkT, WalkA;               // 边走边打：开始时间（−1 没有）、枪口朝向
    // 在哪里
    public readonly short[] In, Rm; public readonly float[] Fl; // 房屋号、房间号（−1 不在）；脚比房基高多少
    public readonly float[] Deep;                       // 所在战壕、弹坑多深
    // 倒下
    public readonly float[] DeadT; public readonly Cause[] DeadBy; public readonly byte[] Fall; public readonly float[] Kx, Kz; // 时间、原因、倒法 0 前 1 后 2 侧、被推的速度

    public Men(int n)
    {
        N = n; float[] F(float v = 0) { var a = new float[n]; if (v != 0) Array.Fill(a, v); return a; } short[] S(short v = 0) { var a = new short[n]; if (v != 0) Array.Fill(a, v); return a; } int[] I(int v) { var a = new int[n]; Array.Fill(a, v); return a; }
        X = F(); Y = F(); Z = F(); Px = F(); Py = F(); Pz = F(); Dir = F(); Pdir = F(); V = F(); Vx = F(); Vz = F(); Alive = new byte[n]; Un = S(); St = new Do[n]; T0 = F(); Rnd = F(); Pc = F(1); Sta = new Pose[n]; StP = new Pose[n]; StT = F(-9); Mnt = new Mount[n]; Body = S(); Shield = F(); ShAt = new ShieldAt[n]; Wounds = new byte[n]; Stun = F(-1); Hp = F(1); Dose = F();
        Arm = S(-1); Mel = S(-1); Tm = F(); Sw = F(); Load = new byte[n]; Mag = S(); Foe = I(-1); Aim = I(-1); ShotT = F(-99); HitT = F(-99); Up = new byte[n]; Dk = F(); WalkT = F(-1); WalkA = F(); In = S(-1); Rm = S(-1); Fl = F(); Deep = F(); DeadT = F(-1); DeadBy = new Cause[n]; Fall = new byte[n]; Kx = F(); Kz = F();
    }
    public void Set(int i, Do s, float t) { if (St[i] != s) { St[i] = s; T0[i] = t; } }
    public void SetPose(int i, Pose p, float t) { if (Sta[i] != p) { StP[i] = Sta[i]; Sta[i] = p; StT[i] = t; } }
    // 在场、打得着、碰得到
    public bool Here(int i) => Alive[i] != 0 && Mnt[i] != Mount.Riding && St[i] != Do.Off;
    public bool Stunned(int i, float t) => Stun[i] > t;
}

// 士兵的空间格子：4 米一格，比战场每边宽 120 米。每刻重建一次，之后只读
public sealed class Grid
{
    public const float S = 4;
    public readonly int W; public readonly float O;
    public readonly int[] Start; public int[] Items = []; int[] _c = []; readonly int[] _n;
    public Grid(int radius = 600)
    {
        O = -radius - 120; W = (radius + 120) / 2;
        Start = new int[W * W + 1]; _n = new int[W * W];
    }
    public int Cell(float x, float z) { int i = (int)((x - O) * .25f), j = (int)((z - O) * .25f); return Math.Clamp(j, 0, W - 1) * W + Math.Clamp(i, 0, W - 1); }
    public void Build(Men m)
    {
        if (_c.Length < m.N) { _c = new int[m.N]; Items = new int[m.N]; } Array.Clear(_n); int k = 0; for (int i = 0; i < m.N; i++) { if (!m.Here(i)) { _c[i] = -1; continue; } int c = Cell(m.X[i], m.Z[i]); _c[i] = c; _n[c]++; k++; }
        int s = 0; for (int c = 0; c < W * W; c++) { Start[c] = s; s += _n[c]; _n[c] = Start[c]; } Start[W * W] = s; for (int i = 0; i < m.N; i++) if (_c[i] >= 0) Items[_n[_c[i]]++] = i; Count = k;
    }
    public int Count;
    public ReadOnlySpan<int> At(int cell) => Items.AsSpan(Start[cell], Start[cell + 1] - Start[cell]);
    // 圆形范围内的人：foreach (int i in grid.Around(...)) 还要自己判断真实距离
    public Walk Around(float x, float z, float r) => new(this, x, z, r);
    public ref struct Walk
    {
        readonly Grid _g; readonly int _i0, _i1, _j1; int _i, _j, _p, _e;
        public Walk(Grid g, float x, float z, float r) { _g = g; int W = g.W; float O = g.O; _i0 = Math.Clamp((int)((x - r - O) * .25f), 0, W - 1); _i1 = Math.Clamp((int)((x + r - O) * .25f), 0, W - 1); _j = Math.Clamp((int)((z - r - O) * .25f), 0, W - 1); _j1 = Math.Clamp((int)((z + r - O) * .25f), 0, W - 1); _i = _i0 - 1; _p = 0; _e = 0; Current = -1; }
        public int Current { get; private set; }
        public readonly Walk GetEnumerator() => this;
        public bool MoveNext() { while (_p >= _e) { if (++_i > _i1) { _i = _i0; if (++_j > _j1) return false; } int c = _j * _g.W + _i; _p = _g.Start[c]; _e = _g.Start[c + 1]; } Current = _g.Items[_p++]; return true; }
    }
}
