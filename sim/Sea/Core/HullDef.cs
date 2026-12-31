using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 一种船的几何：规则和画面共用同一份编号。船坐标：原点在船中、设计水线、中线上；+x 左舷，+y 上，+z 船头。每种船型一份，建好不再变。
// 由船体那一组从 data/sea/ship/<键>.prc 读出来；没有文件时按船型的长宽吃水造一个盒子（sim/Sea/Stub/StubHull.cs）
public enum CompK : byte { Hold, Engine, Boiler, Magazine, Crew, Steering, Tank, Void, Hangar }
[StructLayout(LayoutKind.Auto)] public partial struct CompDef { public CompK K; public float Z0, Z1, Y0, Y1, X0, X1, Vol, Perm; public short Up, Fore, Aft, Side; public bool Tight; } // 分舱：范围（米）、容积（立方米）、能进多少水（.6 装满货 .95 空舱）、相邻的舱号（−1 没有）；Tight 有水密隔壁
[StructLayout(LayoutKind.Auto)] public partial struct MountDef // 一座炮。多联装是一座；网页版一组六门的炮廓炮在这里是六座
{
    public MountK K; public Role Roles; public sbyte Side; public short Gun, Def, Group, Comp, Mag; public byte Barrels, Deck; // Gun 炮表编号（−1 不是炮）；Def 按 K 查鱼雷、导弹、深弹、近防（炮表）的编号；Group 网格里第几个会转的炮座或发射架（对 ShipPack 的 Which，−1 不会动）；Comp 座在哪个舱上；Mag 哪个舱供弹
    public Vector3 P; public float Len, Gap, Dir, Arc, ElMin, ElMax, PortY, Plate, Top; public short Steel;                    // P 炮耳轴点；Len 炮耳到炮口；Gap 两管相隔；Dir 正中朝哪（船头 0，左舷为正）、Arc 两边各能转多少；PortY 炮门离水；Plate、Top 正面和顶的装甲毫米
}
[StructLayout(LayoutKind.Auto)] public partial struct MastDef { public Vector3 P; public float H, Dia, Sail, SailY, Share; public bool Lateen; }                        // 桅：脚在哪、多高、多粗（米）；帆面积平方米、受风中心高；占全船帆力几成
[StructLayout(LayoutKind.Auto)] public partial struct PartDef { public byte K; public Vector3 C, Half; public float Mm; public short Steel, Comp; public bool Fire, Eye, Radar; }   // 上层建筑零件的盒子。K：1 舰桥 2 司令塔 3 烟囱 4 机库 5 测距仪 6 雷达 7 指挥仪 8 甲板室 9 船艉楼 10 船艏楼 11 吊桥 12 飞行甲板 13 塔楼；Fire 烧得起来。坏没坏在 SeaShip.Parts 里，编号相同

// 飞行甲板，只有航空母舰和带直升机的船有。起降的规则和甲板的画面照同一份摆，全是船坐标（+x 左舷）
[StructLayout(LayoutKind.Auto)] public partial struct LiftDef { public float X, Z, HalfX, HalfZ, Down; }                                // 升降机：中心、半宽、半长、往下走几米
[StructLayout(LayoutKind.Auto)] public partial struct CatDef { public Vector3 P; public float Dir, Len; }                               // 弹射器：起点、朝向（船头 0，左舷为正）、滑多长
[StructLayout(LayoutKind.Auto)] public partial struct RectDef { public float X0, X1, Z0, Z1, Top; }                                     // 舰岛、炮塔这些挡路的矩形，Top 顶上离水多高
public sealed partial class DeckDef
{
    public float Y, Z0, Z1; public (float z, float left, float right)[] Edge = [];                 // 甲板离水多高、后端、前端；各处左右两边离中线多远（两个数都是正的，斜角甲板左边宽），z 从小到大
    public RectDef[] Blocks = []; public LiftDef[] Lifts = []; public CatDef[] Cats = [];          // 没有弹射器就空着，飞机自己滑跑
    public Vector3 Touch; public float LandDir, Stop, Barrier, Front;                              // 着舰点；着舰跑道朝哪（直通甲板 0，斜角甲板朝左偏，为正）；尾钩挂住以后几米停下；拦阻网在 z 几；起飞排位最前到 z 几
    public float Left(float z) => At(z, true); public float Right(float z) => At(z, false);
    float At(float z, bool left) { int n = Edge.Length; if (n == 0) return 0; int i = 1; while (i < n - 1 && Edge[i].z < z) i++; if (n == 1) i = 0; var b = Edge[i]; var a = Edge[Math.Max(0, i - 1)]; float k = Math.Clamp((z - a.z) / MathF.Max(1e-3f, b.z - a.z), 0, 1), u = left ? a.left : a.right, v = left ? b.left : b.right; return u + (v - u) * k; }
}
public sealed partial class HullDef
{
    public DeckDef Fly;                                                                          // 没有飞行甲板就是空
    public ShipType T; public bool Real; public float L, B, Dr, Dep, Fb, Rad, Top, RadZ;            // 水线长宽、吃水、型深（龙骨到上甲板）、干舷；包围球半径；最高处离水
    public CompDef[] Comps = []; public MountDef[] Mounts = []; public MastDef[] Masts = []; public PartDef[] Parts = []; public Plate[] Plates = [];
    public const int NZ = 41, NY = 17; public float[] Half = new float[NZ * NY];                   // 半宽表：第 i 站 z = (i/40 − ½)·L，第 j 层 y = −Dr + j/16·Dep
    public const int ND = 33; public readonly float[] Vol = new float[ND], Area = new float[ND], Kb = new float[ND], Bm = new float[ND], Bml = new float[ND]; // 静水表：吃水 = j/32·Dep 时的排水体积、水线面积、浮心离龙骨高、横稳心半径、纵稳心半径
    public float Kg, Mass, Skin, Lat, Wind, Deck;                                                // 重心离龙骨高（米）；满载质量（吨）；船壳厚（米）；水下侧面积、水上受风面积、露天甲板面积（平方米）
    public short Rudder = -1, Engine = -1; public Vector3 Bridge, Funnel, Stern;                  // 舵机舱、主机舱的编号；舰桥（观察的眼睛在这）、烟囱口、尾迹起点

    public float HalfAt(float z, float y) { float u = Math.Clamp((z / L + .5f) * (NZ - 1), 0, NZ - 1.001f), v = Math.Clamp((y + Dr) / Dep * (NY - 1), 0, NY - 1.001f); int i = (int)u, j = (int)v; u -= i; v -= j; float a = Half[i * NY + j] * (1 - v) + Half[i * NY + j + 1] * v, b = Half[(i + 1) * NY + j] * (1 - v) + Half[(i + 1) * NY + j + 1] * v; return a + (b - a) * u; }
    public float At(float[] t, float draft) { float v = Math.Clamp(draft / Dep * (ND - 1), 0, ND - 1.001f); int j = (int)v; return t[j] + (t[j + 1] - t[j]) * (v - j); }
    // 装了 m 吨（船加进来的水）时吃水多深；装不下返回型深
    public float DraftOf(float m) { float v = m / SeaC.Water; if (v >= Vol[ND - 1]) return Dep; int a = 0, b = ND - 1; while (b - a > 1) { int k = (a + b) / 2; if (Vol[k] <= v) a = k; else b = k; } return (a + (v - Vol[a]) / MathF.Max(1e-3f, Vol[b] - Vol[a])) / (ND - 1) * Dep; }
    // 由半宽表积出静水表。两组实现（真船、盒子船）都调它，数就不会各算各的
    public void Hydro()
    {
        Span<float> hv = stackalloc float[NZ]; float dy = Dep / (ND - 1), dz = L / (NZ - 1), mom = 0, x4 = 0, z2 = 0, x4p = 0, z2p = 0, ap = 0; Vol[0] = 0; Kb[0] = 0;
        for (int j = 0; j < ND; j++)
        {
            float a = 0; x4 = z2 = 0; for (int i = 0; i < NZ; i++) { float z = (i / (NZ - 1f) - .5f) * L, h = HalfAt(z, -Dr + j * dy), w = i == 0 || i == NZ - 1 ? .5f : 1; a += 2 * h * w * dz; x4 += 2f / 3 * h * h * h * w * dz; z2 += 2 * h * z * z * w * dz; }
            Area[j] = a; if (j > 0) { float dv = (a + ap) * .5f * dy; Vol[j] = Vol[j - 1] + dv; mom += dv * (j - .5f) * dy; Kb[j] = Vol[j] > 0 ? mom / Vol[j] : 0; }
            float vv = MathF.Max(Vol[j], a * dy * .5f + 1e-3f); Bm[j] = x4 / vv; Bml[j] = z2 / vv; ap = a; x4p = x4; z2p = z2;
        }
    }
}

public enum HitK : byte { None, Skin, Deck, Bulk, Part, Mount, Mast, Sail, Oar, Rudder, Screw, Bottom }     // 外板、甲板、舱壁、上层零件、炮座、桅、帆、桨、舵、螺旋桨、船底
[StructLayout(LayoutKind.Auto)] public partial struct ShipHit { public HitK K; public byte Place; public short Idx, Comp, Steel; public float T, Mm, Back, Cos; public Vector3 P, N; } // Idx 按 K 查各表；Comp 过了这一层进哪个舱（−1 船外）；Mm、Steel、Back 这层板；T 线段比例；P、N 船坐标

// 船体几何的查询。纯函数加上每型船一份的缓存：任何线程都能调。s 只用来看哪些零件已经没了：倒了的桅（Masts.Down）、炸飞的炮塔（Mounts.S 是 Gone）、塌掉的上层零件（Parts.Down 是 2），弹要从那里直接过去
public abstract class ShipHulls
{
    public abstract HullDef Of(ShipType t);                                                      // 同一型船永远给同一个对象
    public abstract bool Ray(SeaShip s, Vector3 a, Vector3 b, out ShipHit h);                     // 线段（船坐标）最先碰到什么
    public abstract int Walk(SeaShip s, Vector3 a, Vector3 b, Span<ShipHit> hits);               // 一路穿过去依次碰到的每一层，按 T 从小到大；返回几层。装不下就截断
    public abstract int CompAt(HullDef d, Vector3 p);                                            // 这一点在哪个舱，不在船里是 −1
}
