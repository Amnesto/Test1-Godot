using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 一张图的平面草图，一格 20 米：# 城墙 G 城门 h 房子 F 院子 = 路 ~ 水 B 桥 ^ 陡坡 t 树多。mapascii m001 [半幅米数]
static class MapAscii
{
    public static void Run(string[] a)
    {
        foreach (var m in a.Where(q => q[0] == 'm'))
        {
            var d = LandData.Load(Skirmish.Map(m).Path); float R = a.Select(q => float.TryParse(q, out var v) ? v : 0).Max(); if (R == 0) R = 600; const float S = 20; int n = (int)(R * 2 / S); Console.WriteLine($"{m} {d.Year} {d.Zone}，左上角 x={-R} z={-R}，一格 {S} 米");
            for (int j = 0; j < n; j++) { var l = new char[n]; for (int i = 0; i < n; i++) { float x = -R + (i + .5f) * S, z = -R + (j + .5f) * S; char c = '.'; float y = d.Bare(x, z); float g = MathF.Max(MathF.Abs(d.Bare(x + 8, z) - d.Bare(x - 8, z)), MathF.Abs(d.Bare(x, z + 8) - d.Bare(x, z - 8))) / 16; if (g > .18f) c = '^'; int tr = d.Trees.Count(q => MathF.Abs(q.X - x) < S / 2 && MathF.Abs(q.Z - z) < S / 2); if (tr > 2) c = 't'; if (d.Roads.Any(r => r.L.At(x, z).D < 9)) c = '='; if (!float.IsNaN(d.Level(x, z)) && d.Level(x, z) > y) c = '~'; foreach (var h in d.Houses) { h.Local(x, z, out float u, out float v); if (MathF.Abs(u) < h.W / 2 + S * .45f && MathF.Abs(v) < h.D / 2 + S * .45f) { c = h.K == "gate" ? 'G' : h.Top != null ? '#' : h.Ruined ? 'r' : 'h'; break; } } foreach (var f in d.Forts) if (MathF.Abs(f.X - x) < f.W / 2 && MathF.Abs(f.Z - z) < f.D / 2) c = 'F'; if (d.Bridges.Any(b => M0.Hyp(b.X - x, b.Z - z) < MathF.Max(b.L, 10))) c = 'B'; l[i] = c; } Console.WriteLine(new string(l)); }
        }
    }
}
