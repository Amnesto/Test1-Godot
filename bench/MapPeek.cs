using System;
using System.IO;
using System.Linq;
using System.Text;
using Era.Sim;

namespace Era.Bench;

// 看一张图里有什么：dotnet Bench.dll mappeek m071 [x z r]  列出附近的路、河、桥、墙、房子
static class MapPeek
{
    public static int Run(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); if (a[0] == "bridges") { foreach (var m in Skirmish.Maps) { var q = LandData.Load(m.Path); if (q.Bridges.Length > 0) Console.WriteLine($"{Path.GetFileNameWithoutExtension(m.Path)} {m.Id} {Locale.Of(m.Path)} " + string.Join("  ", q.Bridges.Select(b => $"{b.K} {2 * b.L:f0}×{b.W:f0}"))); } return 0; }
        if (a[0] == "walls") { foreach (var m in Skirmish.Maps) { var q = LandData.Load(m.Path); var W = q.Houses.Where(h => h.K is "cwall" or "gate").ToArray(); if (W.Length > 0) Console.WriteLine($"{Path.GetFileNameWithoutExtension(m.Path)} {m.Id} {Locale.Of(m.Path)} " + string.Join("  ", W.GroupBy(h => $"{h.K} {h.Wk} {h.Mat.K} {h.D:f1}厚{h.H:f1}高{(h.Ruined ? "废" : "")}").Select(g => $"{g.Key}×{g.Count()}")) + "  线 " + string.Join(" ", q.Lines.Where(l => l.K == "c").Select(l => $"{l.S}:{l.L.N}点{(M0.Hyp(l.L.X[0] - l.L.X[^1], l.L.Z[0] - l.L.Z[^1]) < 20 ? "圈" : "条")}"))); } return 0; }
        bool raw = a.Contains("raw"); a = a.Where(s => s != "raw").ToArray(); string file = Path.Combine(Paths.Data, "land", a[0] + ".land"); var d = raw ? LandData.Raw(file) : LandData.Load(file); float F(int i, float v) => a.Length > i ? float.Parse(a[i]) : v; float x = F(1, 0), z = F(2, 0), r = F(3, 2000); bool In(float X, float Z) => MathF.Abs(X - x) < r && MathF.Abs(Z - z) < r; string P(float v) => v.ToString("f0");
        string Ln(Polyline l) => string.Join(" ", Enumerable.Range(0, l.N).Where(i => In(l.X[i], l.Z[i])).Select(i => $"{P(l.X[i])},{P(l.Z[i])}").Where((_, i) => r < 200 || i % 4 == 0));
        Console.WriteLine($"{d.Id} 半径 {d.Radius} 战壕图 {d.Ww} {(d.Desc.TryGetProperty("st", out var st) ? st.ToString() : "")} 海 {d.Sea}"); if (a.Length > 4) Console.WriteLine(d.Desc.ToString());
        for (int i = 0; i < d.Roads.Length; i++) if (Ln(d.Roads[i].L) is { Length: > 0 } s) Console.WriteLine($"路{i} {d.Roads[i].K} 半宽{d.Roads[i].W:f1}: {s}"); for (int i = 0; i < d.Rivers.Length; i++) if (Ln(d.Rivers[i].L) is { Length: > 0 } s) Console.WriteLine($"河{i} 半宽{d.Rivers[i].Hw:f1} 深{d.Rivers[i].Deep}: {s}");
        foreach (var l in d.Lakes) if (In(l.X, l.Z)) Console.WriteLine($"湖 {P(l.X)},{P(l.Z)} {P(l.Rx)}×{P(l.Rz)} 冰{l.Ice}"); foreach (var b in d.Bridges) if (In(b.X, b.Z)) Console.WriteLine($"桥 {b.K} {b.X:f1},{b.Z:f1} 向 {b.Nx:f2},{b.Nz:f2} 宽{b.W:f1} 长{2 * b.L:f1} 面 {b.Y0:f1}-{b.Y1:f1} 拱{b.Arch:f1} 水 {d.Level(b.X, b.Z):f1} 河{b.River}"); foreach (var f in d.Fords) if (In(f.X, f.Z)) Console.WriteLine($"渡口 {P(f.X)},{P(f.Z)} 宽{P(f.W)}");
        foreach (var b in d.Bridges) if (In(b.X, b.Z)) for (int e = -1; e <= 1; e += 2) Console.WriteLine($"  桥头{e} 往外每 2 米的地面: " + string.Join(" ", Enumerable.Range(-3, 22).Select(i => d.Bare(b.X + b.Nx * e * (b.L + i * 2), b.Z + b.Nz * e * (b.L + i * 2)).ToString("f1"))));
        foreach (var l in d.Lines) if (Ln(l.L) is { Length: > 0 } s) Console.WriteLine($"线 {l.K} {l.S} 高{l.H:f1} 宽{l.W:f1}: {s}"); foreach (var f in d.Forts) if (In(f.X, f.Z)) Console.WriteLine($"院 {f.I} {f.K} {f.Name} {P(f.X)},{P(f.Z)} {P(f.W)}×{P(f.D)} 底{f.Y:f1} {f.Mat} 厚{f.T}");
        foreach (var h in d.Houses) if (In(h.X, h.Z)) Console.WriteLine($"房{h.I} {h.St} {h.K} {h.Wk} {h.X:f1},{h.Z:f1} 向{h.A * 57.3f:f0} {h.W:f1}×{h.D:f1}×{h.H:f1} 底{h.By:f1} 顶坡{h.Pr:f2} 排{h.Rw} 段{h.Seg}/{h.SegN} {h.Mat.K} 门窗{h.Ops.Length} 间{h.Rooms?.Rm.Length}{(h.Ruined ? " 废" : "")}"); return 0;
    }
}
