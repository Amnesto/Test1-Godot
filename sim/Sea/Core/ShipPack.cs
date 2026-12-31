using System.IO;
using System.Text.Json;
using Era.Io;

namespace Era.Sim.Sea;

// 一种船的包 data/sea/ship/<键>.prc（飞机、导弹是 data/sea/air/<Look>.prc，格式一样）。烘的人写、画面和规则读，格式只在这里定一次。容器是陆战的 Pak + RMesh。
// JSON 里必有 "v":1、"uv":[u 起点, u 宽, v 起点, v 宽]；规则要的几何（HullDef 的各张表）放在 "hull" 里，由船体那一组自己定、自己读。
// 段名和每段的网格表（RMesh.Split）：
//   "M" 船壳四档：0 精细，1 约 35%，2 约 12%，3 网页版远档。档之间零件号、炮座号相同
//   "I" 舱里（破了洞才看见），一档；"S" 帆两档；"R" 索具两档；"C" 给求交用的粗壳，一档。没有的段就是没有，不放假三角
// 三角已经按 Godot 的绕向（顺时针为正面）排好，颜色已经是线性色
public sealed class ShipPack
{
    // 船壳、舱里每个顶点：X 两个 = 贴图坐标（定点，范围在 "uv" 里）；B 十个字节，下标如下
    public const int NX = 2, NB = 10, Red = 0, Mat = 3, Kind = 4, Which = 5, Flags = 7, Part = 8;    // Which、Part 是两个字节的数，低位在前
    public const byte Fixed = 0, Mast = 1, Oar = 2, Screw = 3, Gun = 4, Radar = 5, Launcher = 6, Rudder = 7;  // Kind：不动、桅、桨、螺旋桨、炮座、雷达天线、发射架、舵。Which 是第几个：炮座和发射架对 MountDef.Group，桅对 HullDef.Masts
    public const byte Lift = 1, Yard = 2, Topmast = 4, Hidden = 8;                                // Flags：跟着仰角抬、跟着帆桁转、上半截桅、平时不画。支点不放在顶点里：炮座的转轴和耳轴就是 MountDef.P
    // 帆：X 八个 = 收起来的位置 3、鼓出多少、两个斜率、布面坐标 2（范围在 "sail" 里）；B 四个 = 桅、段、种类、纵帆。索具：X 四个 = 另一端位置 3、粗细（范围在 "rig" 里）；B 八个 = 两端各自的 桅、段、转不转桁，再加哪一边、种类

    public readonly Pak P; public JsonElement J => P.Json; ShipPack(Pak p) => P = p;
    // 没有文件返回空：画面和规则都要能退回盒子船
    public static ShipPack Open(string path) { if (!File.Exists(path)) return null; var k = new ShipPack(Pak.Read(File.ReadAllBytes(path))); return k.J.GetProperty("v").GetInt32() == 1 ? k : throw new InvalidDataException("船的包版本不对：" + path); }
    public static ShipPack Open(ShipType t) => Open(t.Path);
    public static string AirPath(string look) => Path.Combine(Paths.Data, "sea", "air", look + ".prc");
    public RMesh[] Mesh(string seg) => P.Has(seg) ? RMesh.Split(P.Get(seg)) : [];                 // 每次都解压一遍：要缓存由用的人自己做
    public static int Num(RMesh m, int v, int at) => m.B[v * m.NB + at] | m.B[v * m.NB + at + 1] << 8;
}
