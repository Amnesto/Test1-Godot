using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Io;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 查毛病用：SeaHullBake ray 文件 x|y|z 甲 乙，沿那个轴穿过去，列出每一档碰到的面（位置、朝向、材质、颜色、零件）
    static int Peek(string[] a)
    {
        var p = ShipPack.Open(a[0]); int ax = a[1][0] - 'x', u = (ax + 1) % 3, w = (ax + 2) % 3; float F(string s) => float.Parse(s, CultureInfo.InvariantCulture); float cu = F(a[2]), cw = F(a[3]); Console.WriteLine($"沿 {a[1]}，{"xyz"[u]}={cu} {"xyz"[w]}={cw}"); int lod = 0;
        foreach (var m in p.Mesh("M"))
        {
            var L = new List<(float at, string s)>(); for (int t = 0; t < m.I.Length; t += 3)
            {
                int i = m.I[t], j = m.I[t + 1], k = m.I[t + 2]; float iu = At(m, i, u), iw = At(m, i, w), du = At(m, j, u) - iu, dw = At(m, j, w) - iw, eu = At(m, k, u) - iu, ew = At(m, k, w) - iw, D = du * ew - dw * eu; if (MathF.Abs(D) < 1e-12f) continue; float g = ((cu - iu) * ew - (cw - iw) * eu) / D, h = (du * (cw - iw) - dw * (cu - iu)) / D; if (g < 0 || h < 0 || g + h > 1) continue;
                float at = At(m, i, ax) + g * (At(m, j, ax) - At(m, i, ax)) + h * (At(m, k, ax) - At(m, i, ax)); L.Add((at, $"{at:0.000}{(D < 0 ? "+" : "-")} 材{m.B[i * m.NB + 3]} 色{m.B[i * m.NB]},{m.B[i * m.NB + 1]},{m.B[i * m.NB + 2]} 类{m.B[i * m.NB + 4]}/{ShipPack.Num(m, i, 5)} 件{ShipPack.Num(m, i, 8)}"));
            }
            Console.WriteLine($"  档{lod++}：{string.Join(" | ", L.OrderBy(x => x.at).Select(x => x.s))}");
        }
        return 0;
    }
    static float At(RMesh m, int v, int c) => m.Min[c] + m.P[v * 3 + c] * (1f / 65535) * m.Ext[c];
}
