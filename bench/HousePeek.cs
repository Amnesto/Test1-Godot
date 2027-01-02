using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 看一座房子的门窗、房间：housepeek m119 3 7 12
static class HousePeek
{
    public static void Run(string[] a)
    {
        var d = LandData.Load(Skirmish.Map(a[0]).Path); foreach (int i in a.Skip(1).Select(int.Parse))
        {
            var h = d.Houses[i]; Console.WriteLine($"房{i} {h.St} {h.K} {h.Wk} {h.W:f1}×{h.D:f1}×{h.H:f1} 坡{h.Pr:f2} V{h.V:f2} Gd{h.Gd:f2} Cut{h.Cut} 排{h.Rw} 料{h.Mat.K} 厚{h.Mat.T:f2}"); Console.WriteLine("  口 " + string.Join(" ", h.Ops.Select(o => $"{(o.Door ? "门" : "窗")}{o.Side}@{o.U:f1},{o.Y:f1} {o.W:f1}×{o.H:f1}")));
            if (h.Rooms is { } p) { Console.WriteLine($"  房间 T{p.T:f2} {p.W:f1}×{p.D:f1} 层 {string.Join(",", p.Fl.Select(f => f.ToString("f1")))} 顶{p.Top:f1} 壳{p.Hull} 厅{p.Hall} 间 {p.Rm.Length}"); Console.WriteLine("  进出 " + string.Join(" ", p.Exts.Select(o => $"{o.K}{o.S}@{o.U:f1} {o.W:f1}×{o.H:f1}层{o.F}"))); Console.WriteLine("  窗 " + string.Join(" ", p.Wins.Select(o => $"{o.S}@{o.U:f1},{o.Y:f1} {o.W:f1}×{o.H:f1}层{o.F}{(o.Cut ? "凿" : "")}"))); }
            foreach (var b in d.Boxes) if (b.Hs != null && b.Hs.Contains(i)) Console.WriteLine($"  盒 {b.X - h.X:f1},{b.Z - h.Z:f1} {b.W:f1}×{b.D:f1} 顶{b.Y - h.By:f1} 厚{b.Thin} 属{b.Hs.Length}");
        }
    }
}
