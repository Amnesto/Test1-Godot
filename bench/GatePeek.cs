using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 每条城墙的两头在哪儿、城门和门洞通道：gatepeek [地图…]，不写就是全部
static class GatePeek
{
    public static void Run(string[] a)
    {
        foreach (var e in Skirmish.Maps.Where(e => a.Length == 0 || a.Contains(e.File)))
        {
            var d = LandData.Load(e.Path); if (d.Runs.Length == 0) continue; Console.WriteLine($"{e.File} {d.Year} {d.Zone}");
            foreach (var r in d.Runs) { var p = d.Houses[r.H[0]]; var q = d.Houses[r.H[^1]]; Console.WriteLine($"  墙 {r.Id} {(r.Ring ? "圈" : "")} {r.H.Length} 段 {p.Wk} 从 {p.X:F0},{p.Z:F0} 到 {q.X:F0},{q.Z:F0} 厚 {p.D:F1} 高 {p.H:F1}"); }
            foreach (var h in d.Houses.Where(h => h.K == "gate")) Console.WriteLine($"  门 {h.I} {h.St} {h.Wk} {h.X:F1},{h.Z:F1} 角 {h.A * 57.3f:F0} {h.W:F1}×{h.D:F1}×{h.H:F1}"); foreach (var p in d.Passages) Console.WriteLine($"  通道 {p.K} {p.X:F1},{p.Z:F1} 向 {p.Nx:F2},{p.Nz:F2} L{p.L:F1} W{p.W:F1}");
        }
    }
}
