using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 船体那一组给合同里的类型添的字段。没有真船的包时（StubHulls.Box）这些都空着，用之前先看长度
public partial struct PartDef { public short On; }                                                // 压在哪一件上层建筑上面（H.Parts 的编号，−1 直接坐在船上）：下面那件塌了，上面的也得跟着塌
public partial struct MountDef
{
    // 炮座整个绕过 P 的竖轴转；Fwd 是炮耳在竖轴前面多远：炮管（顶点里带 Lift 的）绕 (0, P.Y, P.Z+Fwd) 这一点抬，全封闭的炮塔炮耳靠近正面，炮管才不会从顶上戳出来。Len 是炮耳到炮口。
    // Rest 平时的仰角（网格里一律朝船头、放平，开局朝向是 Dir）；Piece 是网格里第几个零件（顶点的 Part，0 没有）；On 座在哪一件上层建筑上（H.Parts 的编号，−1 直接座在船上），那一件塌了炮座也就没了
    // Blind 从 Dir 往两边各多少弧度以内打不了（两舷都能打的中线炮：炮塔从船头或船尾转到两舷，正对着上层建筑的那一段挡住了；别的炮是 0）；Home 平时收着的时候朝哪（舷侧炮塔收起来朝前朝后，不是横着伸在舷外）
    public readonly bool Can(float dir, float more = 0) { float off = MathF.Abs(M0.Wrap(dir - Dir)); return off <= Arc + more && off >= Blind - more; }   // 朝船上 dir 这个方向打不打得到（more 放宽多少弧度）
    public float Fwd, Rest, Ring, Blind, Home; public short Piece, On;                                       // Ring 座圈（炮座下面露出甲板的那一圈）的装甲毫米
    // 同塔两种口径：第一管的炮位 +1 指向第二管，第二管的 −1 指回有网格和装甲的那一座。普通炮为 0。
    public sbyte Mate;
}
[StructLayout(LayoutKind.Auto)] public struct RadarDef { public Vector3 P; public byte K; public short Mast, Part, Piece; public float W; }        // 会转的雷达天线和指挥仪。K 0 指挥仪 1 天线；Mast 装在哪根桅上（−1 不在桅上），跟着倒；Part 是 H.Parts 的编号；网格里 Kind = Radar，Which = 在这张表里第几个
[StructLayout(LayoutKind.Auto)] public struct ScrewDef { public Vector3 P; public float R; public sbyte Dir; }                                    // 螺旋桨：中心、半径、朝哪边转
[StructLayout(LayoutKind.Auto)] public struct OarDef { public Vector3 P; public float Len, Dip, Phase; public sbyte Side; }                      // 一支桨：桨架在哪、露在外面多长、平时往下斜多少（弧度）、比别的桨晚多少
[StructLayout(LayoutKind.Auto)] public struct SailDef { public short Mast; public byte Seg, Kind; public bool Fore; public float Y0, Y1, A0, A1, B0, B1, Area; }  // 一张帆的外形：下沿、上沿离水多高；下沿从 A0 到 A1、上沿从 B0 到 B1（横帆是左右，绕桅转帆桁；纵帆 Fore 是前后）。Seg Kind 同帆网格里的
[StructLayout(LayoutKind.Auto)] public struct PieceDef // 网格里的一个零件，编号就是顶点里的 Part（第 0 个是船身，空着）
{
    public Vector3 C, Half; public float Mass; public short Def, Mount, Mast; public byte F; public short[] Adj;                              // 中心、半长（米）；千克；Def 归哪一件上层建筑（H.Parts 的编号，−1 是小东西，规则不管）；Mount 是哪座炮或发射架的（ShipPack 的 Which，−1 不是）；Mast 挂在哪根桅上（−1 没有）；Adj 挨着哪几件
    public readonly bool Ring => (F & 16) != 0;                                                                                             // 炮座下面不会转的座圈，Mount 是哪座炮的
    public readonly bool Base => (F & 1) != 0; public readonly bool Hang => (F & 2) != 0; public readonly bool Iron => (F & 4) != 0;            // 直接坐在船身上；挂在桅上；铁的
}
public sealed partial class HullDef
{
    // 炮座的编号（MountDef.Group）、雷达、螺旋桨、舵、桨，都和网格里的 Which 一样；Corvus 是乌鸦吊桥在桅里的编号（不在 Masts 里，网格里 Kind = Mast、Which = 这个数），没有是 −1
    public PieceDef[] Pieces = []; public RadarDef[] Radars = []; public ScrewDef[] Screws = []; public Vector3[] Rudders = []; public OarDef[] OarP = []; public SailDef[] Sails = []; public short Corvus = -1;
    public short[] ByGroup = [];                                                                 // 网格里第几个会转的炮座 → Mounts 里第几座，−1 是模型上有、资料里没有的（画出来，不会打）
    public float[] TopY = []; public float Front; public Vector3[] Funnels = [];                // 各站（同 Half 的 41 站）露天甲板离水多高；正面受风面积；每个烟囱口
    public Vector3 Lo, Hi; public bool Twin;                                                    // 船壳和上层建筑的盒子（不含帆）；双体船

    internal HullTree Tree; internal Lazy<HullTree> Small; internal float[] Shape = [], Cut = []; internal short[] Room = []; internal float Split = 1e9f; internal short Hang = -1; internal float[] Wing = []; internal SkinSpan[] Turn = []; internal short Mild = -1; internal int[] OarAt = [];
    // 露天甲板在 z 处离水多高
    public float DeckY(float z) { if (TopY.Length != NZ) return Fb; float u = Math.Clamp((z / L + .5f) * (NZ - 1), 0, NZ - 1.001f); int i = (int)u; return TopY[i] + (TopY[i + 1] - TopY[i]) * (u - i); }
    // 模型的半宽。HalfAt 的水下部分按真实排水量收过，只管浮力；找洞、找舱照画出来的船身来
    public float ShapeAt(float z, float y) { if (Shape.Length != NZ * NY) return HalfAt(z, y); float u = Math.Clamp((z / L + .5f) * (NZ - 1), 0, NZ - 1.001f), v = Math.Clamp((y + Dr) / Dep * (NY - 1), 0, NY - 1.001f); int i = (int)u, j = (int)v; u -= i; v -= j; float a = Shape[i * NY + j] * (1 - v) + Shape[i * NY + j + 1] * v, b = Shape[(i + 1) * NY + j] * (1 - v) + Shape[(i + 1) * NY + j + 1] * v; return a + (b - a) * u; }
    // 第 i 座炮在船坐标里的炮口：yaw 朝向（船头 0、左舷为正），el 仰角，k 第几根管
    public Vector3 Muzzle(int i, float yaw, float el, int k = 0) { ref readonly var m = ref Mounts[i]; var (sy, cy) = MathF.SinCos(yaw); var (se, ce) = MathF.SinCos(el); float x = (k - (m.Barrels - 1 + m.Mate) * .5f) * m.Gap, z = m.Fwd + m.Len * ce; return m.P + new Vector3(x * cy + z * sy, m.Len * se, -x * sy + z * cy); }
}
// 一座会转的炮的三角：在 Tree.V 里从第几个起、几个；包围球（绕 P）和朝前时的盒子
internal struct SkinSpan { public int At, N; public float R; public Vector3 Lo, Hi; }
