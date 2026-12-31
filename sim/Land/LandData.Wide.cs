using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace Era.Sim;

// 原地图在可玩区之外已经有渐疏的地势。扩图时在这块地势上补齐各层，中心区不拉伸。
// 每一场的尺寸都跟随自己的 LandData。不同尺寸的战斗、预览可以并存。
public sealed partial class LandData
{
    public const int WideRadius = 960;
    public int Radius { get; private set; } = 600;
    public int Border => Radius + 100;
    public int Grid => Border / 2;
    public int Detail => Radius * 4;
    public int Rows => Radius * 2 / 3 + 1;
    public int Heights => Rows + 114;
    public float[] Coordinates { get; private set; } = Axis;
    public int Index(float x, float z)
    {
        if (x < -Border || z < -Border) return -1;
        int i = (int)((x + Border) * .25f), j = (int)((z + Border) * .25f);
        return i >= Grid || j >= Grid ? -1 : j * Grid + i;
    }

    static readonly ConcurrentDictionary<string, WeakReference<LandData>> WideMaps = new();
    public static LandData Load(string file, bool wide)
    {
        if (!wide) return Load(file);
        var slot = WideMaps.GetOrAdd(Path.GetFullPath(file), _ => new(null));
        lock (slot)
        {
            if (!slot.TryGetTarget(out var map))
            {
                map = Load(file).Expand();
                slot.SetTarget(map);
            }
            return map;
        }
    }

    // 地表材质和植被在边缘延续原图的林地与农田。不要镜像房屋、桥、墙和壕沟。
    public T[] ExtendField<T>(T[] src)
    {
        if (src == null || Grid == NN || src.Length != NN * NN) return src;
        var dst = new T[Grid * Grid];
        int pad = (Grid - NN) / 2;
        static int Fold(int i) => i < 0 ? -i - 1 : i >= NN ? 2 * NN - 1 - i : i;
        for (int j = 0; j < Grid; j++)
        {
            int from = Fold(j - pad) * NN;
            for (int i = 0; i < Grid; i++) dst[j * Grid + i] = src[from + Fold(i - pad)];
        }
        return dst;
    }

    static T[] Center<T>(T[] src, int n, int w, T fill = default)
    {
        if (src == null) return null;
        var dst = new T[w * w];
        if (!EqualityComparer<T>.Default.Equals(fill, default)) Array.Fill(dst, fill);
        int d = (w - n) / 2;
        for (int j = 0; j < n; j++) Array.Copy(src, j * n, dst, (j + d) * w + d, n);
        return dst;
    }

    LandData Expand()
    {
        var m = (LandData)MemberwiseClone();
        m.Radius = WideRadius;
        int h = m.Heights, n = m.Grid;
        var axis = m.Coordinates = new float[h];
        for (int i = 0; i < m.Rows; i++) axis[i + 57] = 3 * i - m.Radius;
        for (int k = 0; k < 57; k++) axis[k] = -(axis[h - 1 - k] = -Axis[k] + m.Radius - Radius);
        m.Hgt = new float[h * h];
        for (int j = 0; j < h; j++)
        for (int i = 0; i < h; i++) m.Hgt[j * h + i] = Bare(axis[i], axis[j]);
        m.Code = m.ExtendField(Code);
        m.Crop = m.ExtendField(Crop);
        m.Churn = Center(Churn, NN, n);
        m.Water = Center(Water, NN, n);
        m.Det = Center(Det, DN, m.Detail);
        m.TrenchId = Center(TrenchId, TN, m.Radius / 2, (short)-1);
        m.Wire = Center(Wire, WN, m.Radius);

        // 连接原来截在图外的道路、河道。原路径的点和桥梁所在的河段不动。
        Polyline Continue(Polyline p, float[] levels, out float[] lv)
        {
            lv = levels;
            if (p.N < 2) return p;
            var x = new List<float>(p.X); var z = new List<float>(p.Z);
            var y = levels == null ? null : new List<float>(levels);
            foreach (int t in new[] { 0, p.N - 1 })
            {
                float a = p.X[t], b = p.Z[t], r = Math.Max(Math.Abs(a), Math.Abs(b));
                if (r < 585 || r > m.Border) continue;
                int e = t == 0 ? Math.Min(4, p.N - 1) : Math.Max(t - 4, 0);
                float dx = a - p.X[e], dz = b - p.Z[e];
                float speed = Math.Abs(a) > Math.Abs(b) ? dx * Math.Sign(a) : dz * Math.Sign(b);
                if (speed <= .1f) continue;
                float d = (m.Border + 40 - r) / speed;
                int at = t == 0 ? 0 : x.Count;
                x.Insert(at, a + d * dx); z.Insert(at, b + d * dz);
                if (y?.Count > 0) y.Insert(t == 0 ? 0 : y.Count, t == 0 ? y[0] : y[^1]);
            }
            if (x.Count == p.N) return p;
            lv = y?.ToArray();
            return new Polyline(x.ToArray(), z.ToArray(), p.R);
        }
        m.Roads = Array.ConvertAll(Roads, r => new Road { L = Continue(r.L, null, out _), W = r.W, K = r.K, T = r.T });
        m.Rivers = Array.ConvertAll(Rivers, r => new River { L = Continue(r.L, r.Lv, out var y), Hw = r.Hw, Lv = y, Deep = r.Deep });
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = i * 4 + 2 - m.Border, z = j * 4 + 2 - m.Border;
            if (Math.Max(Math.Abs(x), Math.Abs(z)) < MapHalf) continue;
            int k = j * n + i;
            byte c = m.Code[k];
            if (c is not (1 or 2 or 10 or 14)) c = 0;
            foreach (var r in m.Roads)
                if (r.L.At(x, z).D < Math.Max(2.5f, r.W * .5f)) { c = 6; break; }
            float level = m.Level(x, z);
            float depth = float.IsNaN(level) ? 40 : Math.Clamp(m.Bare(x, z) - level, -40, 40);
            m.Water[k] = depth;
            if (depth < 0) c = (byte)(depth < -.5f ? 4 : 3);
            m.Code[k] = c;
            if (c is 3 or 4 or 6) m.Crop[k] = 0;
        }

        // 只在新地表播种，树干和显示使用同一坐标、相同的顺序。
        var trunk = new List<float>(Trunk);
        var radii = new Dictionary<(int, int), float>();
        static (int, int) Key(float x, float z) => ((int)MathF.Round(x * 4), (int)MathF.Round(z * 4));
        for (int i = 0; i < Trunk.Length; i += 3) radii[Key(Trunk[i], Trunk[i+1])] = Trunk[i+2];
        Plant[] More(Plant[] source, bool tree)
        {
            var result = new List<Plant>(source);
            for (int i = 0; i < source.Length; i++)
            {
                var p = source[i];
                for (int k = 1; k <= 3; k++)
                {
                    float x = (k & 1) != 0 ? MathF.CopySign(2 * MapHalf - Math.Abs(p.X), p.X) : p.X;
                    float z = (k & 2) != 0 ? MathF.CopySign(2 * MapHalf - Math.Abs(p.Z), p.Z) : p.Z;
                    float r = Math.Max(Math.Abs(x), Math.Abs(z));
                    if (r < MapHalf || r >= m.Border - 2 || m.Code[m.Index(x, z)] is 3 or 4 or 6) continue;
                    result.Add(p with { X = x, Z = z, Yaw = p.Yaw + k });
                    if (tree && !p.Stump && radii.TryGetValue(Key(p.X, p.Z), out float radius)) { trunk.Add(x); trunk.Add(z); trunk.Add(radius); }
                }
            }
            return result.ToArray();
        }
        m.Trees = More(Trees, true);
        m.Bushes = More(Bushes, false);
        m.Trunk = trunk.ToArray();
        m.TrunkHead = new int[n * n]; Array.Fill(m.TrunkHead, -1);
        m.TrunkNext = new int[m.Trunk.Length / 3];
        for (int i = 0; i < m.TrunkNext.Length; i++)
        {
            int k = m.Index(m.Trunk[3 * i], m.Trunk[3 * i + 1]);
            m.TrunkNext[i] = k < 0 ? -1 : m.TrunkHead[k];
            if (k >= 0) m.TrunkHead[k] = i;
        }
        return m;
    }
}
