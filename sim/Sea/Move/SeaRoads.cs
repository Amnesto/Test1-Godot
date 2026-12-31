using System;
using System.Collections.Generic;

namespace Era.Sim.Sea;

public sealed partial class SeaMap
{
    // 按吃水分档的水道图，用到哪档算哪档，跟着这张海图一起留着、一起扔掉
    readonly Dictionary<int, SeaRoads> _roads = [];
    public SeaRoads Roads(float draft) { int k = Math.Max(0, (int)MathF.Ceiling(MathF.Log(MathF.Max(1.6f, 1.45f * draft + .8f) / 1.6f) / MathF.Log(1.25f))); lock (_roads) { if (!_roads.TryGetValue(k, out var r)) _roads[k] = r = new SeaRoads(this, 1.6f * MathF.Pow(1.25f, k)); return r; } }
}

// 一档吃水走得通的水道：格子和海图自己的格子一样细（一百六到四百格见方），每个格子离最近的浅水多远，加上一些路口（岛和岬角周围、海峡中线上水最宽的地方）和路口之间的最短路。
// 建好以后只读，问路是纯函数：直着看得见就直走，看不见就挑一个路口，使“到路口 + 路口之间 + 到目的地”最短。没有陆地的图上什么都不用建
public sealed class SeaRoads
{
    public readonly float Need; public readonly bool Open; readonly float _w, _c; readonly float[] _far; readonly int N; readonly float[] _x = [], _z = [], _d = []; readonly int _n; public int Nodes => _n; // Need 至少多深；Open 整张图都够深；_far 战场这一块（到半径的一又三分之一）每格离浅水多远（米），_c 一格多大；_d 路口之间最短几米
    const int Most = 240;

    public SeaRoads(SeaMap m, float need)
    {
        Need = need; if (-m.Max >= need) { Open = true; return; } _w = MathF.Min(m.W, m.R * 1.33f); N = Math.Clamp((int)MathF.Round(2 * _w / m.Cell), 160, 400); int w = N + 1; _far = new float[w * w]; float c = _c = 2 * _w / N, d = c * 1.41421356f; for (int i = 0; i < _far.Length; i++) _far[i] = m.Depth(-_w + i % w * c, -_w + i / w * c) < need ? 0 : 1e9f;
        for (int j = 0; j < w; j++) for (int i = 0; i < w; i++) { int o = j * w + i; float v = _far[o]; if (v == 0) continue; if (i > 0) v = MathF.Min(v, _far[o - 1] + c); if (j > 0) { v = MathF.Min(v, _far[o - w] + c); if (i > 0) v = MathF.Min(v, _far[o - w - 1] + d); if (i < w - 1) v = MathF.Min(v, _far[o - w + 1] + d); } _far[o] = v; }
        for (int j = w - 1; j >= 0; j--) for (int i = w - 1; i >= 0; i--) { int o = j * w + i; float v = _far[o]; if (v == 0) continue; if (i < w - 1) v = MathF.Min(v, _far[o + 1] + c); if (j < w - 1) { v = MathF.Min(v, _far[o + w] + c); if (i < w - 1) v = MathF.Min(v, _far[o + w + 1] + d); if (i > 0) v = MathF.Min(v, _far[o + w - 1] + d); } _far[o] = v; }
        // 路口：分块，挨着浅水的块里挑离浅水最远（封顶两块宽，免得都跑到外海去）、又最靠近块中心的一格
        List<float> xs = [], zs = []; for (int bs = w / 22; ; bs += bs / 3) { xs.Clear(); zs.Clear(); float cap = bs * c * .8f; for (int bj = 0; bj < w; bj += bs) for (int bi = 0; bi < w; bi += bs) { float best = c * 1.2f, near = 1e9f; int at = -1; for (int j = bj; j < Math.Min(w, bj + bs); j++) for (int i = bi; i < Math.Min(w, bi + bs); i++) { float v = _far[j * w + i]; near = MathF.Min(near, v); float q = MathF.Min(v, cap) - .1f * c * (MathF.Abs(i - bi - bs * .5f) + MathF.Abs(j - bj - bs * .5f)); if (v > c * 1.2f && q > best) { best = q; at = j * w + i; } } if (at >= 0 && near < bs * c) { xs.Add(-_w + at % w * c); zs.Add(-_w + at / w * c); } } if (xs.Count <= Most) break; }
        _n = xs.Count; _x = [.. xs]; _z = [.. zs]; _d = new float[_n * _n]; Array.Fill(_d, 1e9f); float reach = 0; for (int i = 0; i < _n; i++) { float a = 1e9f; for (int j = 0; j < _n; j++) if (j != i) a = MathF.Min(a, SeaM.Dist(_x[i], _z[i], _x[j], _z[j])); if (a < 1e8f) reach = MathF.Max(reach, a); } reach = MathF.Max(reach * 1.5f, w / 22 * c * 5);
        for (int i = 0; i < _n; i++) { _d[i * _n + i] = 0; for (int j = i + 1; j < _n; j++) { float a = SeaM.Dist(_x[i], _z[i], _x[j], _z[j]); if (a < reach && Clear(_x[i], _z[i], _x[j], _z[j], c * .9f)) _d[i * _n + j] = _d[j * _n + i] = a; } }
        for (int k = 0; k < _n; k++) for (int i = 0; i < _n; i++) { float a = _d[i * _n + k]; if (a >= 1e9f) continue; for (int j = 0; j < _n; j++) { float b = a + _d[k * _n + j]; if (b < _d[i * _n + j]) _d[i * _n + j] = b; } }
    }

    // 离最近的浅水多远（米，浅水里是 0）
    public float Far(float x, float z) { if (Open) return 1e9f; int w = N + 1; float u = Math.Clamp((x + _w) / _c, 0, N - .001f), v = Math.Clamp((z + _w) / _c, 0, N - .001f); int i = (int)u, j = (int)v, o = j * w + i; u -= i; v -= j; return (_far[o] * (1 - u) + _far[o + 1] * u) * (1 - v) + (_far[o + w] * (1 - u) + _far[o + w + 1] * u) * v; }
    // 直着走过去，一路离浅水都不少于 room 米。两头本来就挨着浅水的，那一头放宽
    public bool Clear(float ax, float az, float bx, float bz, float room)
    {
        if (Open) return true; float dx = bx - ax, dz = bz - az, l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1) return true; dx /= l; dz /= l; float ra = MathF.Min(room, Far(ax, az) * .8f), rb = MathF.Min(room, Far(bx, bz) * .8f), c = _c, t = 0;
        for (int i = 0; i < 400 && t < l; i++) { float f = Far(ax + dx * t, az + dz * t), r = t < room * 3 ? ra + (room - ra) * t / (room * 3) : room; if (l - t < room * 3) r = MathF.Min(r, rb + (room - rb) * (l - t) / (room * 3)); if (f < r || f <= 0) return false; t += MathF.Max(c * .45f, f - room); } return true;
    }
    // 从 a 到 b 现在该朝哪走、一共还有多远。自己已经在浅处的先往最近的深水去。去不了（目的地在岸上、水道不通）返回 false，方向照样给直着的
    public bool Path(float ax, float az, float bx, float bz, float room, out float dir, out float left)
    {
        dir = SeaM.Head(ax, az, bx, bz); left = SeaM.Dist(ax, az, bx, bz); if (Open || left < 1) return true; if (Far(ax, az) <= 0) { float x = ax, z = az; if (Shift(ref x, ref z, room)) { dir = SeaM.Head(ax, az, x, z); return true; } return false; } if (Far(bx, bz) <= 0 && !Shift(ref bx, ref bz, room)) return false; if (Clear(ax, az, bx, bz, room)) { dir = SeaM.Head(ax, az, bx, bz); return true; }
        Span<float> g = stackalloc float[Most]; Span<short> gi = stackalloc short[Most]; int ng = 0; for (int j = 0; j < _n; j++) if (Clear(_x[j], _z[j], bx, bz, _c * .9f)) { gi[ng] = (short)j; g[ng++] = SeaM.Dist(_x[j], _z[j], bx, bz); } if (ng == 0) return false;
        float best = 1e9f; int at = -1; for (int i = 0; i < _n; i++) { float a = SeaM.Dist(ax, az, _x[i], _z[i]); if (a < _c * 1.5f || a + SeaM.Dist(_x[i], _z[i], bx, bz) >= best) continue; float c = 1e9f; for (int k = 0; k < ng; k++) c = MathF.Min(c, _d[i * _n + gi[k]] + g[k]); if (a + c >= best || !Clear(ax, az, _x[i], _z[i], MathF.Min(room, _c * .9f))) continue; best = a + c; at = i; }
        if (at < 0) return false; dir = SeaM.Head(ax, az, _x[at], _z[at]); left = best; return true;
    }
    // 目的地点在岸上：往外海挪到最近够深的地方，挪不远才算数
    bool Shift(ref float x, ref float z, float room) { for (int r = 1; r <= 12; r++) for (int a = 0; a < 16; a++) { float u = x + MathF.Sin(a * C.TAU / 16) * r * _c, v = z + MathF.Cos(a * C.TAU / 16) * r * _c; if (Far(u, v) > MathF.Min(room, _c)) { x = u; z = v; return true; } } return false; }
}
