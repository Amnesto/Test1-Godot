using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 被打坏的程度。模拟在 LandState.Ruin.cs 里算，画面拿自己那份 LandState 照着画。null 表示还没挨过打

// 一座房子。墙面号同 Opening：0 前 +z，1 右 +x，2 后 −z，3 左 −x；每面切成约 2.2 米宽的墙板，第 i 块中心 u = ((i+.5)/n−.5)·墙长
public sealed class HouseHurt
{
    public readonly House H; public readonly float[][] K = new float[4][]; public readonly float[] Hot = new float[4]; // K 每块墙板 1 完好 → 0 倒下
    public float Roof = 1, Fire, T0; public bool RoofGone, Razed;                        // Fire 0 没着火，烧过 1 屋顶没了（木房子塌），1.9 烧完；T0 塌的时间
    public readonly List<Vector4> Holes = []; public readonly List<bool> Thru = [];    // 炮弹洞：房屋坐标 x y z（y 从地基算），半径；Thru 同序：打穿了没有
    public float[] A, B;                                                               // 厚城墙、城门：沿长边每 2.2 米一列，外半边和内半边还剩几成高；普通房子为 null
    public HouseHurt(House h) { H = h; for (int s = 0; s < 4; s++) { float L = Len(h, s); K[s] = new float[Math.Max(1, (int)MathF.Floor(L / 2.2f + .5f))]; Array.Fill(K[s], 1); } if (h.Cored) { int n = Math.Max(2, (int)MathF.Floor(h.W / 2.2f + .5f)); A = new float[n]; B = new float[n]; Array.Fill(A, 1); Array.Fill(B, 1); } if (h.Ruined) { Roof = 0; RoofGone = true; } }
    internal float[] Ta, Tb; internal int Sg;                                          // 城墙真正还剩多高：啃掉不到一成的先记在这儿，攒够了才发事件改 A、B；Sg 剖面签名，变了才重搭盒子
    public static float Len(House h, int s) => (s & 1) == 0 ? h.W : h.D;
}
// 院子的围墙：四边按约 3 米一块，顺序 0 +z 1 +x 2 −z 3 −x，每边从左到右（局部坐标增大的方向）
public sealed class FortHurt
{
    public readonly Fort F; public readonly float[][] K = new float[4][]; public float Core = 1, Ruin, Fire;
    public FortHurt(Fort f) { F = f; for (int s = 0; s < 4; s++) { float L = (s & 1) == 0 ? f.X1 - f.X0 : f.Z1 - f.Z0; K[s] = new float[Math.Max(1, (int)MathF.Floor(L / 3f + .5f))]; Array.Fill(K[s], 1); } }
}

public sealed partial class LandState
{
    public HouseHurt[] Houses; public FortHurt[] Forts; public float[] PillHp;            // 和 D.Houses、D.Forts、D.Pills 同序
    public readonly List<(float x, float z, float r)> Cuts = [];                        // 铁丝网剪开、炸开的地方
    public readonly List<(int trunk, float t, float dx, float dz)> Felled = [];         // 被炮弹、车辆弄倒的树：D.Trunk 的编号、时间、倒的方向
    public float[] Stake; public byte[] Crop; public bool[] WireGone, TrunkGone, BagGone;        // 木栅（盒子号）还剩几成；庄稼高（厘米，头一回炸平时才复制）；D.WireSegs 剪掉的；倒下的树（没有倒过就是 null）；D.Bags 里炸掉的沙袋、拒马
    public readonly List<(float x, float z, float r)> Gaps = []; public readonly List<int> Burning = []; // 矮墙、篱笆被轧开的口子；着火的房屋
    public bool Down(int trunk) => TrunkGone != null && TrunkGone[trunk];
    bool _mud, _wetc;                                                                  // 地图说明里的：满地泥、弹坑积水。先读好，查询是多线程的
    void InitHurt() { _mud = Truthy(D.Desc, "mud"); _wetc = Truthy(D.Desc, "wetc"); _hm = new int[D.Houses.Length]; BagGone = new bool[D.Bags.Length]; Crop = D.Crop; WireGone = new bool[D.WireSegs.Length]; Stake = new float[D.Boxes.Length]; Array.Fill(Stake, 1); Houses = new HouseHurt[D.Houses.Length]; Forts = new FortHurt[D.Forts.Length]; PillHp = new float[D.Pills.Length]; Array.Fill(PillHp, 100); }
    public HouseHurt Hurt(int house) => Houses[house] ??= new HouseHurt(D.Houses[house]);
    public FortHurt HurtF(int fort) => Forts[fort] ??= new FortHurt(D.Forts[fort]);
}
