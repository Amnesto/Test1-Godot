using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim.Sea;

// 飞机、直升机、导弹、挂弹的模型资料：转轴、折翼、挂架、涂装。规则用不着，画面照它摆零件。网格是 ShipPack.Open(ShipPack.AirPath(Look)) 的 "M"（四档）和 "D"（机徽、号码那一层）
// 坐标：+z 机头，+y 上，+x 左；原点在机身当中（导弹在含助推器的全长正中）。螺旋桨、旋翼已经摆在自己的位置上，转的时候绕 Props、Rotors、Tail 给的点
// 顶点字节和船一样，不同的是：Mat 是陆战机器的材质号（rig.gdshaderinc 那一套：0 漆 1 铁 4 蒙布 5 橡胶 6 玻璃 21 透明玻璃…），不是船的；Kind 是下面这些数；
// 精细档的 Part 是铆钉板的编号，查 Pan（宽、高；宽 0 是按格子打铆钉，负的不打）；"D" 的贴图坐标是离标志中心几个半径，Part 是标志种类（rig.gdshaderinc 的 badge）
public sealed class AirModel
{
    public const byte Body = 0, Wing = 16, Prop = 17, Rotor = 18, Folded = 19, Tail = 20, Gear = 21, Boost = 22;   // Wing 的 Which：0 左 1 右；Folded 是折起来停着的旋翼，平时不画（Flags 有 Hidden）
    public readonly record struct Disc(Vector3 P, float R, int N, float Dir, float Tilt);              // 桨盘：中心、半径、几片、转向、绕 z 歪多少
    public string Look, Kind, Model; public bool Jet; public float Span, Len, Sit, SitUp;                // Kind：plane heli missile store；Sit 停着抬头多少弧度、SitUp 原点离甲板多高
    public Disc[] Props = [], Rotors = []; public Disc? TailRotor; public bool Folds, HasGear, GearFixed; public int FoldMode; public Vector3 FoldP; public float[] FoldA = [];   // FoldMode：1 向后转并前缘朝下 2 双翼向后转 3 向上折 4 后掠
    public Vector3 Hang; public Vector3[] Aam = [], Bombs = []; public string[] Hung = [];                // 挂架底面：Aam 空空弹、Bombs 炸弹和反舰弹，x 不是 0 的右边对称还有一个；Hung 和 Aam 一一对应，是平时挂的弹（air/ 里的名字）
    public float Dia, Mid, BodyLen; public bool HasBoost;                                              // 导弹：弹径；助推器甩掉以后弹体的中心在原点前头多少、弹体多长
    public int Camo; public Vector3 CamoA, CamoB, CamoC; public float CamoScale, CamoEdge, CamoOff;       // 迷彩：0 没有 1 色块 3 光铝皮；颜色是线性的，碰到 CamoA 的漆换成色块（见 rig.gdshaderinc 的 uCm）
    public Vector2[] Pan = []; public Vector3 Lo, Hi;

    static readonly ConcurrentDictionary<string, AirModel> _all = new();
    // 没有这个包返回空
    public static AirModel Of(string look) => _all.GetOrAdd(look, k => { var p = ShipPack.Open(ShipPack.AirPath(k)); return p == null ? null : Read(p.J.GetProperty("air")); });
    static float F(JsonElement e, string k, float d = 0) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;
    static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    static bool Has(JsonElement e, string k, out JsonElement v) => e.TryGetProperty(k, out v) && v.ValueKind != JsonValueKind.Null;
    public static AirModel Read(JsonElement j)
    {
        var d = new AirModel { Look = j.GetProperty("key").GetString(), Model = j.GetProperty("model").GetString(), Kind = j.GetProperty("kind").GetString(), Jet = F(j, "jet") > 0, Span = F(j, "span"), Len = F(j, "len"), Dia = F(j, "d"), Mid = F(j, "mid"), BodyLen = F(j, "len2", F(j, "len")), HasBoost = Has(j, "mid", out _), HasGear = Has(j, "gear", out _) };
        d.GearFixed = d.HasGear && F(j, "gear") == 0; if (Has(j, "sit", out var s)) { d.Sit = s[0].GetSingle(); d.SitUp = s[1].GetSingle(); } if (Has(j, "lo", out s)) { d.Lo = V(s); d.Hi = V(j.GetProperty("hi")); }
        if (Has(j, "props", out s)) d.Props = [.. s.EnumerateArray().Select(e => new Disc(V(e), e[3].GetSingle(), e.GetArrayLength() > 4 ? e[4].GetInt32() : 3, 1, 0))]; if (Has(j, "rotor", out s)) d.Rotors = [.. s.EnumerateArray().Select(e => new Disc(V(e), F(j, "R"), 0, e.GetArrayLength() > 3 ? e[3].GetSingle() : 1, 0))]; if (Has(j, "tail", out s)) d.TailRotor = new Disc(V(s), s[4].GetSingle(), 0, 1, s[3].GetSingle());
        if (Has(j, "fold", out s)) { d.Folds = true; d.FoldMode = s.GetProperty("m").GetInt32(); d.FoldP = V(s.GetProperty("p")); if (Has(s, "a", out var a)) d.FoldA = [.. a.EnumerateArray().Select(e => e.GetSingle() * MathF.PI / 180)]; }
        if (Has(j, "hang", out s)) d.Hang = V(s); if (Has(j, "hpt", out s)) { d.Aam = [.. s.GetProperty("a").EnumerateArray().Select(V)]; d.Bombs = [.. s.GetProperty("b").EnumerateArray().Select(V)]; } if (Has(j, "hung", out s)) d.Hung = [.. s.EnumerateArray().Select(e => e.GetString())];
        if (Has(j, "camo", out s)) { d.Camo = (int)F(s, "k"); d.CamoScale = F(s, "s", .23f); d.CamoEdge = F(s, "e"); d.CamoOff = F(s, "o"); if (Has(s, "a", out var c)) d.CamoA = V(c); if (Has(s, "b", out c)) d.CamoB = V(c); if (Has(s, "c", out c)) d.CamoC = V(c); }
        if (Has(j, "pan", out s)) d.Pan = [.. s.EnumerateArray().Select(e => new Vector2(e[0].GetSingle(), e[1].GetSingle()))]; return d;
    }
    // 外翼折到 f（0 展开 1 折好）：绕过 p 点的 axis 轴转 ang 弧度（右手）。side：1 左翼 -1 右翼
    public (Vector3 p, Vector3 axis, float ang) Hinge(int side, float f)
    {
        var p = new Vector3(FoldP.X * side, FoldP.Y, FoldP.Z); var (n, a) = FoldMode switch { 1 => (new Vector3(1, 1, -1) / MathF.Sqrt(3), 2 * MathF.PI / 3), 2 => (Vector3.UnitY, MathF.PI / 2), 4 => (Vector3.UnitY, FoldA.Length > 0 ? FoldA[0] : 0), _ => (Vector3.UnitZ, FoldA.Length > 1 ? FoldA[side > 0 ? 0 : 1] : 0) };
        return (p, side > 0 ? n : new Vector3(n.X, -n.Y, -n.Z), a * f);
    }
}
