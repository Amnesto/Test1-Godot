using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 一张图的城墙一段段列出来：wallpeek m038
static class WallPeek
{
    public static void Run(string[] a)
    {
        foreach (var m in a) { var d = LandData.Load(Skirmish.Map(m).Path); foreach (var r in d.Runs) { Console.WriteLine($"{m} 墙 {r.Id} {(r.Ring ? "圈" : "")} {r.H.Length} 段"); foreach (int i in r.H) { var h = d.Houses[i]; Console.WriteLine($"  {i} {h.K} {h.Wk} {h.X:F1},{h.Z:F1} 角 {h.A * 57.3f:F0} {h.W:F1}×{h.D:F1}×{h.H:F1} 基 {h.By:F1} 地 {d.Bare(h.X, h.Z):F1} 台阶 {h.Top.St.Length} {(h.Cut ? "断口" : "")}"); } } foreach (var h in d.Houses.Where(h => h.K is "tower" or "palace" or "ziggurat")) Console.WriteLine($"  {h.I} {h.St}/{h.K} {h.X:F0},{h.Z:F0} {h.W:F1}×{h.D:F1}×{h.H:F1} 料 {h.Mat.K} 屋内 {(h.Rooms != null ? h.Rooms.Rm.Length : 0)}"); }
    }
}
