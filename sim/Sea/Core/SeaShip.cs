using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 位姿。原点是船中、设计水线、中线那一点；Y 是它离平均水面多高（下沉、下潜就变负）。旋转次序：先横倾，再纵倾，再朝向，和 Godot 的 YXZ 欧拉角一样
public struct SeaPose { public float X, Y, Z, Dir, Pitch, Roll; }                                    // Pitch 埋首为正；Roll 右舷下沉为正（和海上说的“右倾”一致）
public struct Axes // 位姿展开成三根轴，船坐标和世界坐标互换用
{
    public Vector3 O, X, Y, Z;
    public Axes(in SeaPose p) { var (sy, cy) = MathF.SinCos(p.Dir); var (sx, cx) = MathF.SinCos(p.Pitch); var (sz, cz) = MathF.SinCos(p.Roll); O = new Vector3(p.X, p.Y, p.Z); X = new Vector3(cy * cz + sy * sx * sz, cx * sz, -sy * cz + cy * sx * sz); Y = new Vector3(-cy * sz + sy * sx * cz, cx * cz, sy * sz + cy * sx * cz); Z = new Vector3(sy * cx, -sx, cy * cx); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public Vector3 Rot(Vector3 v) => X * v.X + Y * v.Y + Z * v.Z;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public Vector3 World(Vector3 v) => O + X * v.X + Y * v.Y + Z * v.Z;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public Vector3 UnRot(Vector3 v) => new(Vector3.Dot(v, X), Vector3.Dot(v, Y), Vector3.Dot(v, Z));
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public Vector3 Local(Vector3 p) => UnRot(p - O);
}

// ---- 舰长的主意。只有司令舰长（和玩家命令）那一组写，别的组照着做 ----
public enum Act : byte { Hold, Go, Follow, Fight, Board, Ram, Fire, Flee, Loose, Launch, Hunt, Dodge, Torp }   // 停着、去某处、跟队、交战、靠帮、撞、放火船、撤、自主、起落飞机、反潜、躲避、雷击
public enum FireP : byte { Free, Close, Hold }                                                  // 够得着就打；近了再打；停火
public enum ShellP : byte { Auto, Solid, Double, Chain, Grape, Shell, Ap, He }
public enum AimP : byte { Mixed, Hull, Rig, Deck }
public enum MslP : byte { Free, Named, Hold }
public enum TorpP : byte { Free, Order, Hold }                                                  // 鱼雷：管雷的觉得合适就放；攒着，只在下令时放（看 Plan.TorpAt）；一条不放
public enum SpeedP : byte { Auto, Full, Battle, Stop }                                          // 舰长定；满帆、全速；战斗帆、半速；停
[StructLayout(LayoutKind.Auto)] public partial struct Plan
{
    public TorpP Torp; public int TorpTgt, TorpAt;                                                 // 放鱼雷的命令：TorpAt 是下令的那一步（o.Tick，没下过是 0），TorpTgt 打谁（−1 自己挑）。管雷的那一组记住自己办过的 TorpAt，看到更大的才放；二十秒还放不出去就作废。这样谁都不用改别组的块
    public Act Act; public bool ByPlayer, Radar, Sonar, Smoke, Fly, Lay; public FireP Fire; public ShellP Shell; public AimP Aim; public MslP Msl; public SpeedP Pace;  // ByPlayer 玩家下的，舰长不许改；Radar Sonar 开没开机（开了自己也暴露）；Smoke 要放烟；Fly 自动出击；Lay 要布雷
    public int Tgt, Mate, Tgt2; public float Dir, Speed, X, Z, FinalDir, Depth, Range; public bool HasGo, HasFinal; // Tgt 主目标；Mate 跟谁、护谁；Tgt2 副炮的目标；Dir 想要的航向、Speed 想要的速度（米每秒）；X Z 要去的地方；Depth 潜艇想待多深；Range 想保持多远
}
[StructLayout(LayoutKind.Auto)] public partial struct Helm { public float Dir, Speed; public bool Block; }                              // 引水改过以后真正照着走的航向和速度：航行那一组写。Block 前面没路

// ---- 船的动态：航行那一组写 ----
[StructLayout(LayoutKind.Auto)] public partial struct Way { public float V, Side, Turn, Rudder, Power, Sail, Brace, Drift, OarL, OarR, Fuel; public float RollV, PitchV, HeaveV; public bool Aground; public int StuckAt; } // V 往前的速度，Side 往左漂的速度，Turn 朝向每秒变多少；Rudder 舵角；Power 主机、桨出了几成力；Sail 挂出几成帆；Brace 帆桁转角；OarL OarR 桨在划的几成
// ---- 浮力和船体：损伤那一组写 ----
[StructLayout(LayoutKind.Auto)] public partial struct Float { public float Mass, Flood, Draft, List, Trim, Gm, Free, Sink, Break; public Fate Why; public bool Broken; public int SinkAt; } // 现在多重（吨，含进水）、进了多少吨水；吃水；静水里歪几度（弧度，右倾为正）；纵倾；稳心高；最低的舷边离水；Sink 沉了几成 0..1；Break 断在船长哪里
[StructLayout(LayoutKind.Auto)] public partial struct Works { public float Engine, Rudder, RudderAt, SailK, OarL, OarR, Command, Pump, Power, Fire, Smoke, Hot; public bool RudderJam, MagLost; } // 还剩几成：主机、舵（Jam 卡在 RudderAt）、帆、左右桨、指挥、抽水机、电力；Fire 全船火势 0..1；Smoke 冒多浓的烟；Hot 离弹药库殉爆还有多近 0..1
[StructLayout(LayoutKind.Auto)] public partial struct Comp { public float Water, Hole, HoleY, Fire, Hurt; }                              // 一个舱：进了几吨水；水线附近和以下的破口面积（平方米）、破口中心的高；火势 0..1；毁坏 0..1
[StructLayout(LayoutKind.Auto)] public partial struct MastS { public float K, SailK; public byte Down; public float Fall; public int At; }     // 一根桅：强度、帆各剩几成；Down 0 好 1 上半截断 2 整根没了；Fall 倒向哪边（船坐标里的角度）；At 哪一步断的
[StructLayout(LayoutKind.Auto)] public partial struct PartS { public float K; public byte Down; public int At; }   // 上层零件（编号同 H.Parts）：剩几成；Down 0 能用 1 坏了（还立着，雷达、测距仪不管用） 2 塌了（弹从那里直接过去，画面拆掉）；At 哪一步坏的

// ---- 炮座：开火的那一组写，谁写看 MountDef.K（见 Duty） ----
public enum MState : byte { Ok, Jam, Out, Flooded, Gone }                                       // 好的；卡住能修；打坏了；进水打不了；炸飞了
[StructLayout(LayoutKind.Auto)] public partial struct Mnt
{
    public float Yaw, El, YawWant, ElWant, Load, Hurt; public int Tgt, TgtPlane, FiredAt, Left; public short Ammo, Crew, Full; public MState S; public byte Barrels, Duty; // Yaw 船坐标里的指向（船头 0、左舷为正），El 仰角；Load 装填 0..1；Tgt 船号、TgtPlane 飞机或导弹编号；FiredAt 上次开火是哪一步；Left 这一座名下还剩几发（管里架上的加备用的，装没装好看 Load）；Ammo 装着哪种弹；Crew Full 现有和满员的炮手；Duty 这一步归谁管：0 打船 1 打天上
}

// ---- 人：船员那一组写 ----
// 开局多少人 = 能干活 + 伤 + 死 + 落水 + 被俘 + 离船（被救走的）+ 在别人船上（跳帮的、押船的）。人永远记在原来那条船的账上：
// 跳过去是 Fit → Away；在对面死伤了是 Away → Dead Hurt；押船的一直是 Away。船被夺时原来的人 Fit → Taken，夺回来再 Taken → Fit。别船来的人不进这本账，看 Boarders。Heart 士气 0..1；Tired 疲劳 0..1；FightAt 上次白刃战
[StructLayout(LayoutKind.Auto)] public partial struct Crew { public int All, Fit, Hurt, Dead, Sea, Taken, Left, Away; public float Heart, Tired, Skill, Shock; public int FightAt; }
// 甲板上别船来的人，按方记，几方都放得下：Men[方] 几个人、From[方] 主要从哪条船来（没人是 −1）。On 甲板还有几成在船主手里；Top 现在哪一方占上风，同队的合起来比。
// Lost[方] 这一步在这条船上被打倒了几个：损伤那一组在 Settle 里只减 Men、加 Lost，因为并行段不许写别的船；船员那一组在下一步的 Touch 里照 Link 记回来源那条船，再清零
[StructLayout(LayoutKind.Auto)] public partial struct Boarders { public float On; public byte Top; public PerFac<int> Men, Lost, From; public readonly int Sum() { int n = 0; foreach (int k in Men) n += k; return n; } }

// ---- 水下和电子：水下那一组写，只在 Move 里（或者 Looked）。Look、Think、Arm 里别的线程正在读它们，在那几段决定的事先记在自己的数组里 ----
[StructLayout(LayoutKind.Auto)] public partial struct SubS { public float Depth, Battery, Air, Noise, Radio; public bool Snort, Crash; public int DiveAt; }   // 深度米（0 水面）；电池、空气几成；自己多响（分贝，1 米处）
[StructLayout(LayoutKind.Auto)] public partial struct Eyes { public float High, RadarHigh, Vis, Size, Rcs, Heat, Flash; public bool RadarOn, SonarOn, Smoke; public int FlashAt, SmokeAt, SmokeLeft; } // 眼睛、雷达天线多高；自己有多显眼（能见度的倍数）、侧影多大、雷达回波（平方米）；Flash 刚开过火的闪光
// ---- 甲板和飞机：航空那一组写 ----
[StructLayout(LayoutKind.Auto)] public partial struct DeckS { public float Hurt, Busy; public int Launch, Land, Lost; public byte Mode; public bool Fire; } // 飞行甲板毁坏；离下一次能起降几秒；Mode 0 空着 1 放飞 2 收飞机

// 一条船。对象开局建好，一直不变；数组都在 SeaBattle 里连着放，船只记“从第几个起、共几个”。
// 每一块数据只有一组能写（见上面各块的标题和 docs/spec/naval/teams.md 第 4 节），别的组只读。
// 各组自己要多记的东西：在自己的目录里写 partial class SeaShip 加字段，或者在自己的系统里按船号开数组
public sealed partial class SeaShip
{
    public readonly int Id; public readonly SeaBattle B; public readonly byte Fac, Team; public readonly ShipType T; public readonly HullDef H; public readonly ShipKit K; public readonly ShipSetup Set; public string Name; public int Grp;
    public readonly int MO, MN, CO, CN; public readonly MastS[] Masts; public readonly PartS[] Parts; public readonly int[] Posts = new int[(int)Post.Count], PostFull = new int[(int)Post.Count];                      // 炮座、分舱的区间；各岗位现有几人、满员几人
    public SState S; public SeaPose P, Q; public Axes A, A0; public Vector3 Vel;                      // P 这一步、Q 上一步的位姿；A、A0 是它们展开的轴；Vel 世界坐标里的速度。都由航行那一组写（S 除外：沉没由损伤、投降和被夺由船员、脱离由胜负那一组写）
    public Plan Plan; public Helm Helm; public Way Way; public Float F; public Works W; public Crew Men; public Boarders Deck; public SubS Sub; public Eyes Eye; public DeckS Air;
    public float Mass0, Cost, Str = 1; public byte Own; public int OutAt = -1, HurtAt = -9999, FiredAt = -9999; public SeaTally Tally;                                                      // Cost 剧本专用的船没有造价，按排水量估一个，不然战力算不出来；Own 现在归哪一方（被夺以后变）；Str 战力还剩几成 0..1；HurtAt FiredAt 上次挨打、开火是哪一步
    public float X => P.X; public float Z => P.Z; public float Dir => P.Dir;
    public int Hands => Men.Fit + Deck.Men[Own];                                                  // 现在能替船主干活的人：自己船员，加上船主派来的（被夺以后就是押船的）。开炮、挂帆、抽水、救火都按它，不按 Men.Fit
    public bool Here => S is not (SState.Sunk or SState.Fled); public bool Alive => S is SState.Ok or SState.Struck or SState.Prize; public bool Fights => S is SState.Ok or SState.Prize; public bool Under => Sub.Depth > 1;                          // 还浮着；还在打；在水下
    public Span<Mnt> Mounts => B.Mounts.AsSpan(MO, MN); public Span<Comp> Comps => B.Comps.AsSpan(CO, CN);

    public SeaShip(SeaBattle b, int id, byte fac, ShipSetup u, int m0, int c0)
    {
        B = b; Id = id; Fac = Own = fac; Team = b.Fac[fac].Team; Set = u; T = b.Db.Ship[u.Type]; H = b.Sys.Hulls.Of(T); K = b.Db.KitOf(T, b.Fac[fac].Nation, b.Fac[fac].Era, b.Fac[fac].Skill); Name = u.Name ?? T.Name; Grp = u.Group; MO = m0; MN = H.Mounts.Length; CO = c0; CN = H.Comps.Length; Masts = new MastS[H.Masts.Length]; Parts = new PartS[H.Parts.Length];
        P = Q = new SeaPose { X = u.X, Z = u.Z, Dir = u.Dir }; A = A0 = new Axes(P); Mass0 = H.Mass; Cost = T.Cost > 0 ? T.Cost : MathF.Max(10, T.Disp * .23f); Plan = new Plan { Act = Act.Loose, Tgt = -1, Tgt2 = -1, Mate = -1, TorpTgt = -1, Dir = u.Dir, Radar = true, Fly = true }; Helm = new Helm { Dir = u.Dir };
        F = new Float { Mass = H.Mass, Draft = H.Dr, Gm = H.At(H.Kb, H.Dr) + H.At(H.Bm, H.Dr) - H.Kg, Free = H.Fb }; W = new Works { Engine = 1, Rudder = 1, SailK = 1, OarL = 1, OarR = 1, Command = 1, Pump = 1, Power = 1 }; Men = new Crew { All = T.Crew, Fit = T.Crew, Heart = 1, Skill = K.Skill }; Deck.On = 1; Deck.Top = fac; for (int i = 0; i < SeaC.MaxFac; i++) Deck.From[i] = -1; Way.StuckAt = -9999; Eye = new Eyes { High = H.Bridge.Y, RadarHigh = H.Top, Vis = 1, FlashAt = -9999, SmokeAt = -9999 }; Sub = new SubS { Battery = 1, Air = 1 };
        for (int i = 0; i < Masts.Length; i++) Masts[i] = new MastS { K = 1, SailK = 1 }; for (int i = 0; i < Parts.Length; i++) Parts[i] = new PartS { K = 1, At = -9999 }; for (int i = 0; i < CN; i++) b.Comps[c0 + i] = default;
        for (int i = 0; i < MN; i++) { ref readonly var d = ref H.Mounts[i]; b.Mounts[m0 + i] = new Mnt { Yaw = d.Dir, YawWant = d.Dir, Load = 1, Tgt = -1, TgtPlane = -1, FiredAt = -9999, Barrels = d.Barrels, Left = d.Gun >= 0 ? b.Db.Guns[d.Gun].Rounds * d.Barrels : Stock(i), Ammo = (short)(d.Gun >= 0 && b.Db.Guns[d.Gun].Shells.Length > 0 ? b.Db.Guns[d.Gun].Shells[0] : -1), Full = (short)(d.Gun >= 0 ? b.Db.Guns[d.Gun].Crew * d.Barrels : 2) }; b.Mounts[m0 + i].Crew = b.Mounts[m0 + i].Full; }
        MoreData(); MoreHull(); MoreHarm(); MoreMove(); MoreGuns(); MoreUnder(); MoreAir(); MoreMind();
    }
    // 开局一座发射管、导弹架、深弹架名下有几发：船型上写的总数按管数分，合计正好等于总数
    int Stock(int at)
    {
        ref readonly var d = ref H.Mounts[at]; if (d.Def < 0) return 0; int all = 0, sum = 0, up = 0; bool dc = d.K is MountK.Hedgehog or MountK.Rocket; if (d.K == MountK.Tube) all = T.Torps; else if (d.K == MountK.Charge) all = T.Charges; else { string key = dc ? B.Db.Charges[d.Def].Key : B.Db.Msls[d.Def].Key; foreach (var q in dc ? T.Asw : T.Ssm) if (q.Key == key) all += q.Rounds; if (!dc) foreach (var q in T.Sam) if (q.Key == key) all += q.Rounds; }
        for (int i = 0; i < H.Mounts.Length; i++) { ref readonly var q = ref H.Mounts[i]; if (q.K != d.K || q.Def != d.Def) continue; if (i < at) up += q.Barrels; sum += q.Barrels; } return all * (up + d.Barrels) / sum - all * up / sum;
    }
    // 各组给自己加的字段填初值
    partial void MoreData(); partial void MoreHull(); partial void MoreHarm(); partial void MoreMove(); partial void MoreGuns(); partial void MoreUnder(); partial void MoreAir(); partial void MoreMind();

    public Vector3 World(Vector3 local) => A.World(local);
    // 船坐标里的一点在这一步走到几成时的世界位置：k 是 0 到 1 的比例，0 是这一步开头，1 是末尾（不是秒，也不能是负数）。弹丸和船在一步里都在动，求交时用
    public Vector3 WorldAt(Vector3 local, float k) => Vector3.Lerp(A0.World(local), A.World(local), k);
    // 目标在船坐标里的方位：船头 0，左舷为正
    public float Bearing(float x, float z) => M0.Wrap(MathF.Atan2(x - P.X, z - P.Z) - P.Dir);
    public float To(SeaShip o) => SeaM.Dist(P.X, P.Z, o.P.X, o.P.Z);
}

// 战报用的账，按船记。谁造成伤害谁记（各系统在逐个做的段里记，或只记自己这条船的）
[StructLayout(LayoutKind.Auto)] public partial struct SeaTally { public int Shots, Hits, TorpGo, TorpHit, MslGo, MslHit, Sorties, Killed, Sunk, Took, Boarded, Rescued, Lost; public float Holes, Water; public Weap By; public int ByShip; } // Sunk 击沉几条；Lost 死了几个；By、ByShip 最后被什么、被谁弄没的
