using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 一块凸多边形的部署区
public sealed class Zone
{
    public Vector2[] P; public Vector2 C;
    public Zone(IEnumerable<Vector2> p) { P = p.ToArray(); foreach (var q in P) C += q / P.Length; float a = 0; for (int i = 0; i < P.Length; i++) { var u = P[i]; var v = P[(i + 1) % P.Length]; a += u.X * v.Y - v.X * u.Y; } if (a < 0) Array.Reverse(P); }
    // 离每条边多远（正的在里面），取最小
    public float In(float x, float z) { float m = 1e9f; for (int i = 0; i < P.Length; i++) { var a = P[i]; var b = P[(i + 1) % P.Length]; float dx = b.X - a.X, dz = b.Y - a.Y, l = MathF.Sqrt(dx * dx + dz * dz); if (l < .01f) continue; m = MathF.Min(m, (dx * (z - a.Y) - dz * (x - a.X)) / l); } return m; }
    // 挪到区里，离边至少 e 米
    public Vector2 Clamp(float x, float z, float e) { for (int k = 0; k < 6; k++) { bool ok = true; for (int i = 0; i < P.Length; i++) { var a = P[i]; var b = P[(i + 1) % P.Length]; float dx = b.X - a.X, dz = b.Y - a.Y, l = MathF.Sqrt(dx * dx + dz * dz); if (l < .01f) continue; float d = (dx * (z - a.Y) - dz * (x - a.X)) / l - e; if (d < -.001f) { x += dz / l * d; z -= dx / l * d; ok = false; } } if (ok) break; } return new Vector2(x, z); }
    static List<Vector2> Cut(List<Vector2> p, float nx, float nz, float d) { var o = new List<Vector2>(); for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; float u = a.X * nx + a.Y * nz - d, v = b.X * nx + b.Y * nz - d; if (u <= 0) o.Add(a); if (u < 0 != v < 0) o.Add(a + (b - a) * (u / (u - v))); } return o; }
    // 沿 (dx,dz) 方向 d0..d1 米、横向 ±w（中心偏 off）的带子，裁到地图里
    public static Zone Band(float dx, float dz, float d0, float d1, float w0, float w1) { var L = new List<Vector2>(); foreach (var (d, w) in new[] { (d0, w0), (d1, w0), (d1, w1), (d0, w1) }) L.Add(new Vector2(dx * d + dz * w, dz * d - dx * w)); L = Cut(L, 1, 0, 585); L = Cut(L, -1, 0, 585); L = Cut(L, 0, 1, 585); L = Cut(L, 0, -1, 585); return L.Count < 3 ? null : new Zone(L); }
}

// 地图说明里和打法有关的几样：据点、部署区。规则见 docs/spec/ai_ui.md 8.3
public sealed class MapHead
{
    public JsonElement Desc; public bool Ww; public (float x, float z, float x0, float z0, float x1, float z1, string name)[] Forts = []; public float Cx, Zw = 540;
    static readonly ConcurrentDictionary<string, Task<MapHead>> _all = new(); public static Task<MapHead> Get(string land) => _all.GetOrAdd(land, p => Task.Run(() => new MapHead(p)));
    // 只解文件头里的 JSON，不碰后面的大块
    MapHead(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERC1") throw new InvalidDataException("不是数据包 " + path); int raw = r.ReadInt32(), z = r.ReadInt32(); var b = r.ReadBytes(z); var o = new byte[raw]; if (!BrotliDecoder.TryDecompress(b, o, out int w) || w != raw) throw new InvalidDataException("地图解不开 " + path);
        using var d = JsonDocument.Parse(o); var j = d.RootElement; Desc = J.E(j, "desc").Clone(); Ww = J.B(j, "ww"); Cx = J.F(Desc, "cx"); Zw = J.F(Desc, "zw", 540); var f = J.E(j, "forts"); if (f.ValueKind == JsonValueKind.Array) Forts = f.EnumerateArray().Select(e => (J.F(e, "x"), J.F(e, "z"), J.F(e, "x0"), J.F(e, "z0"), J.F(e, "x1"), J.F(e, "z1"), J.S(e, "name"))).ToArray();
    }
    // 守在南边（s=1）或北边（s=−1）时要守的地方
    public (float x, float z, float r, string name) Point(int s)
    {
        var p = J.E(Desc, s > 0 ? "ps" : "pn"); if (p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 2) { var L = p.EnumerateArray().ToArray(); return (L[0].GetSingle(), L[1].GetSingle(), L.Length > 2 && L[2].ValueKind == JsonValueKind.Number ? L[2].GetSingle() : 85, L.Length > 3 && L[3].ValueKind == JsonValueKind.String ? L[3].GetString() : s > 0 ? "南边阵地" : "北边阵地"); }
        foreach (var f in Forts) if (f.z * s > -70) return (f.x, f.z, 82, f.name ?? (s > 0 ? "南边阵地" : "北边阵地")); return (Cx, 215 * s, 85, s > 0 ? "南边阵地" : "北边阵地");
    }
    // n 方中第 i 方的部署区。def：谁守（−1 没有攻守）
    public Zone Of(int i, int n, int def, bool modern)
    {
        if (n > 2) { float a = C.TAU * i / n, w = Math.Clamp(430 * MathF.Tan(MathF.PI / n) * .9f, 110, 300); return Zone.Band(MathF.Sin(a), MathF.Cos(a), 285, 575, -w, w); } int s = i == 0 ? 1 : -1; float a0 = 200, a1 = 565; float l = Math.Clamp(Cx - Zw, -585, 585), r = Math.Clamp(Cx + Zw, -585, 585);
        if (def >= 0 && !Ww && !modern) { int ds = def == 0 ? 1 : -1; float a = Math.Clamp(Point(ds).z * ds - 165, -40, 230); if (i == def) { a0 = a; a1 = MathF.Min(565, a + 355); } else a0 = MathF.Max(200, MathF.Min(300, 270 - a)); }
        else { var oz = J.E(Desc, "oz"); if (oz.ValueKind == JsonValueKind.Array && oz.GetArrayLength() > i && oz[i].ValueKind == JsonValueKind.Array && oz[i].GetArrayLength() > 1) { a0 = oz[i][0].GetSingle(); a1 = oz[i][1].GetSingle(); } }
        return Zone.Band(0, s, a0, a1, s > 0 ? l : -r, s > 0 ? r : -l);
    }
}

// 俯视图：底图、部署区、据点、各方的旗子。配兵页、载入页、结果页用
public partial class MapView : Control
{
    public string File; public MapHead Head; public int N = 2, Def = -1; public bool Modern; public Color[] Cols = []; public string[] Names = []; public int Me = -1; public Action<int> Pick; public Action Loaded; public List<(Vector2 p, float dir, float w, float d, Color c)> Units; System.Threading.Tasks.Task<MapHead> _t; string _land; ImageTexture _tex; float _wait;
    public MapView() { ClipContents = true; MouseFilter = MouseFilterEnum.Pass; }
    public void Set(MapInfo m) { File = m.File; _tex = null; Head = null; _land = m.Path; _t = MapHead.Get(_land); if (_t.IsCompletedSuccessfully) Head = _t.Result; QueueRedraw(); }
    public override void _Process(double dt) { if (File == null) return; if (_tex == null && !Plans.Failed(File)) { _tex = Plans.Big(File); if (_tex != null) QueueRedraw(); } if (Head == null && _t is { IsCompleted: true }) { if (_t.IsCompletedSuccessfully) { Head = _t.Result; Loaded?.Invoke(); QueueRedraw(); } else { GD.PushError(_t.Exception!.GetBaseException().Message); _t = null; } } _wait += (float)dt; }
    Rect2 Box { get { float s = MathF.Min(Size.X, Size.Y); return new Rect2((Size - new Vector2(s, s)) / 2, new Vector2(s, s)); } }
    public Vector2 Px(float x, float z) { var b = Box; return b.Position + new Vector2(x + 620, z + 620) * (b.Size.X / Plans.M); }
    public override void _Draw()
    {
        var b = Box; float k = b.Size.X / Plans.M; DrawRect(b, new Color(0, 0, 0, .35f)); if (_tex != null) DrawTextureRect(_tex, b, false); else DrawString(Look.Sans, b.GetCenter() + new Vector2(-40, 5), Plans.Failed(File ?? "") ? "没有这张图" : "正在读地图", HorizontalAlignment.Left, -1, 14, Look.Dim); if (Head == null) return;
        for (int i = 0; i < N; i++) { var z = Head.Of(i, N, Def, Modern); if (z == null) continue; var c = i < Cols.Length ? Cols[i] : Colors.White; var p = new Vector2[z.P.Length + 1]; for (int q = 0; q < z.P.Length; q++) p[q] = Px(z.P[q].X, z.P[q].Y); p[^1] = p[0]; DrawColoredPolygon(p[..^1], new Color(c, .34f)); DrawPolyline(p, new Color(c.Lerp(Colors.White, .35f), .95f), 1.5f, true); }
        if (Units != null) foreach (var u in Units) { DrawSetTransform(Px(u.p.X, u.p.Y), MathF.PI - u.dir, Vector2.One); var s = new Vector2(MathF.Max(5, u.w * 2 * k), MathF.Max(4, u.d * 2 * k)); DrawRect(new Rect2(-s / 2 - Vector2.One, s + Vector2.One * 2), new Color(0, 0, 0, .6f)); DrawRect(new Rect2(-s / 2, s), u.c); } DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        if (Def >= 0) { var q = Head.Point(Def == 0 ? 1 : -1); var c = Px(q.x, q.z); DrawArc(c, q.r * k * .7f, 0, MathF.Tau, 40, new Color(0, 0, 0, .6f), 4, true); DrawArc(c, q.r * k * .7f, 0, MathF.Tau, 40, new Color("ffe9a8"), 2, true); Tag(c + new Vector2(0, -q.r * k * .7f - 8), q.name, new Color("ffe9a8"), 13); }
        else if (N > 2) { var c = Px(0, 0); DrawArc(c, 60 * k, 0, MathF.Tau, 32, new Color("ffe9a8"), 2, true); }
        for (int i = 0; i < N && i < Names.Length; i++) { float a = N == 2 ? i * MathF.PI : C.TAU * i / N, r = N > 2 ? 455 : 480; if (Names[i] == null) continue; Tag(Px(MathF.Sin(a) * r, MathF.Cos(a) * r), Names[i], i < Cols.Length ? Cols[i].Lerp(Colors.White, .55f) : Look.Ink, i == Me ? 16 : 14, i == Me); }
        var o = b.Position + new Vector2(b.Size.X - 18, 30); DrawColoredPolygon([o + new Vector2(0, -20), o + new Vector2(6, -4), o + new Vector2(0, -8), o + new Vector2(-6, -4)], Look.Ink); DrawString(Look.Bold, o + new Vector2(-6, 10), "北", HorizontalAlignment.Left, -1, 12, Look.Ink);
    }
    void Tag(Vector2 c, string s, Color col, int size, bool me = false) { var f = Look.Bold; float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X; var r = new Rect2(c.X - w / 2 - 6, c.Y - size * .8f, w + 12, size * 1.5f); r.Position = new Vector2(Math.Clamp(r.Position.X, Box.Position.X + 2, Box.End.X - r.Size.X - 2), r.Position.Y); DrawRect(r, new Color(.08f, .075f, .06f, .78f)); if (me) DrawRect(new Rect2(r.Position, new Vector2(3, r.Size.Y)), Colors.White); DrawString(f, new Vector2(r.Position.X + 6, r.Position.Y + size * 1.08f), s, HorizontalAlignment.Left, -1, size, col); }
}