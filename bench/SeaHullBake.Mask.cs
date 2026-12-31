using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim.Sea;

namespace Era.Bench;

// 每一档减完了就从侧面、上面、正面看剪影，和精细档差得多就多给些三角再减一遍：换档的时候船不许一下子变胖变瘦
public static partial class SeaHullBake
{
    sealed class Mask
    {
        readonly Vector3 _lo, _hi; readonly float _cell; readonly int[] _area; readonly HashSet<int> _grp;
        public Mask(Soup s, int cells = 900, float least = .02f) { _lo = new(1e9f); _hi = -_lo; for (int i = 0; i < s.P.Length; i += 3) { var p = new Vector3(s.P[i], s.P[i + 1], s.P[i + 2]); _lo = Vector3.Min(_lo, p); _hi = Vector3.Max(_hi, p); } _cell = MathF.Max((_hi.Z - _lo.Z) / cells, least); (_area, _grp) = Look(s); }
        (int[], HashSet<int>) Look(Soup s)
        {
            int nx = (int)((_hi.X - _lo.X) / _cell) + 3, ny = (int)((_hi.Y - _lo.Y) / _cell) + 3, nz = (int)((_hi.Z - _lo.Z) / _cell) + 3; var G = new[] { new bool[nz * ny], new bool[nz * nx], new bool[nx * ny] }; var g = new HashSet<int>(); Vector3 At(int v) => (new Vector3(s.P[v * 3], s.P[v * 3 + 1], s.P[v * 3 + 2]) - _lo) / _cell;
            for (int t = 0; t < s.I.Length; t += 3)
            {
                int i = s.I[t]; if ((s.B[i * s.NB + ShipPack.Flags] & ShipPack.Hidden) != 0) continue; byte k = s.B[i * s.NB + ShipPack.Kind]; if (k is ShipPack.Gun or ShipPack.Launcher or ShipPack.Rudder or ShipPack.Mast) g.Add(k << 16 | s.Num(i, ShipPack.Which)); var p = At(i); var q = At(s.I[t + 1]); var r = At(s.I[t + 2]);
                SeaHullTest.Fill(G[0], nz, ny, p.Z, p.Y, q.Z, q.Y, r.Z, r.Y); SeaHullTest.Fill(G[1], nz, nx, p.Z, p.X, q.Z, q.X, r.Z, r.X); SeaHullTest.Fill(G[2], nx, ny, p.X, p.Y, q.X, q.Y, r.X, r.Y);
            }
            return ([.. G.Select(q => q.Count(e => e))], g);
        }
        // 三个方向里差得最多的那个，差的份数；少了炮、桅、舵的不算数
        public float Off(Soup s) { var (a, g) = Look(s); if (!_grp.IsSubsetOf(g)) return 9; float d = 0; for (int v = 0; v < 3; v++) d = MathF.Max(d, MathF.Abs(a[v] / (float)_area[v] - 1)); return d; }
    }
    const float Fit = .018f; // 剪影最多差这么多（验收线是 2%，留一点给量化）
    // make(三角数) 减一遍，不够像就多给三角再来，最多五遍；都不够像取最像的
    static Soup Alike(Mask m, int cap, int most, Func<int, Soup> make, Soup have = null, float fit = Fit)
    {
        Soup best = have; float d = have == null ? 99 : m.Off(have); for (int i = 0; i < 5 && d > fit && cap <= most; i++, cap = (int)(cap * 1.45f)) { var s = make(cap); float e = m.Off(s); if (e < d) { d = e; best = s; } } return best ?? make(cap);
    }
}
