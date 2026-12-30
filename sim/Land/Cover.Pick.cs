using System;
using System.Collections.Generic;

namespace Era.Sim;

// 挑位置、占位置。Pick、Pos、Shield 可以多线程；Take、Release、Sweep 只在串行阶段（Think）调用
public sealed partial class Cover
{
    int[] _of = [];                                                                         // 每个兵占着的位置
    [ThreadStatic] static float[] _ks; [ThreadStatic] static int[] _id; [ThreadStatic] static float[] _px;

    partial void PickX(float x, float z, float tx, float tz, int n, float r, Func<int, bool> free, bool fire, bool win, float min, List<int> o) => Find(x, z, tx, tz, n, r, free, o, fire, win, min);
    // 在 (x,z) 周围 r 米里给 n 个人挑位置，(tx,tz) 是朝敌的单位方向。写进 o（先清空），好的在前，返回几个。only ≥0 只要这座房子的
    public int Find(float x, float z, float tx, float tz, int n, float r, Func<int, bool> free, List<int> o, bool fire = true, bool win = false, float min = .12f, int only = -1)
    {
        o.Clear(); if (n <= 0 || r <= 0) return 0; var ks = _ks ??= new float[4096]; var id = _id ??= new int[4096]; int m = 0; int a0 = Math.Max(0, (int)((x - r - GO) / GS)), a1 = Math.Min(GN - 1, (int)((x + r - GO) / GS)), b0 = Math.Max(0, (int)((z - r - GO) / GS)), b1 = Math.Min(GN - 1, (int)((z + r - GO) / GS)); var A = S;
        for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) for (int i = _head[b * GN + a]; i >= 0; i = _next[i])
                {
                    ref var s = ref A[i]; if (s.Dead || !win && s.K is CovK.Win or CovK.Post || only >= 0 && (s.Ref != only || _src[i] != Src.House)) continue; float dx = s.X - x, dz = s.Z - z, d2 = dx * dx + dz * dz; if (d2 > r * r) continue; ref readonly var k = ref Kinds[(int)s.K];
                    float dt = k.Omni || s.K == CovK.Comm ? 1 : s.Nx * tx + s.Nz * tz; if (dt < (k.Arc > -1 ? MathF.Max(.1f, k.Arc) : s.K == CovK.Step ? .35f : -.35f)) continue; // 背对着敌人的不要；战壕、屋里横着也行
                    float q = MathF.Sqrt(d2) / r, v = k.W + .30f * dt - .95f * MathF.Pow(q, 1.3f) + (s.Up > 0 ? .04f : 0) - (fire && !k.Fire ? .5f : 0);
                    if (v < min || free != null && !free(i)) continue; if (m == ks.Length) { Array.Resize(ref _ks, m * 2); Array.Resize(ref _id, m * 2); ks = _ks; id = _id; } ks[m] = -v; id[m++] = i;
                }
        if (m == 0) return 0; Array.Sort(ks, id, 0, m); var px = _px ??= new float[1024]; if (px.Length < n * 2) px = _px = new float[n * 2];
        for (int e = 0; e < m && o.Count < n; e++) { int i = id[e]; Pos(i, tx, tz, out float X, out float Z, out _, out _); bool bad = false; for (int q = 0; q < o.Count; q++) { float dx = px[q * 2] - X, dz = px[q * 2 + 1] - Z; if (dx * dx + dz * dz < 1.1f && A[o[q]].Up == A[i].Up) { bad = true; break; } } if (bad) continue; px[o.Count * 2] = X; px[o.Count * 2 + 1] = Z; o.Add(i); }
        return o.Count;
    }
    // 真正站哪儿、朝哪儿：树干、石头要站到背敌的一面
    public void Pos(int i, float tx, float tz, out float x, out float z, out float nx, out float nz) { ref var s = ref S[i]; if (Kinds[(int)s.K].Omni) { float r = _rad[i] + .42f; x = s.X - tx * r; z = s.Z - tz * r; nx = tx; nz = tz; } else { x = s.X; z = s.Z; nx = s.Nx; nz = s.Nz; } }
    // 站在这儿，脚底比房子地基高多少（屋外是 0）
    public float Floor(int i) { ref var s = ref S[i]; return _src[i] == Src.House && s.Room >= 0 && L.D.Houses[s.Ref].Rooms is { } p ? p.Fl[s.Up] + s.Yy : 0; }
    // 从 (dx,dz) 方向（位置指向敌人的单位向量）来的子弹能挡掉几成。duck：缩着不露头
    public float Shield(int i, float dx, float dz, bool duck) { ref var s = ref S[i]; ref readonly var k = ref Kinds[(int)s.K]; if (!k.Omni && k.Arc > -1 && s.Nx * dx + s.Nz * dz < k.Arc) return 0; return duck ? k.Qd : k.Q; }
    // 能不能从这儿朝那个方向打：窗口只管自己那一面，屋角要探得出去
    public bool Bears(int i, float dx, float dz) { ref var s = ref S[i]; ref readonly var k = ref Kinds[(int)s.K]; if (!k.Fire) return false; float d = s.Nx * dx + s.Nz * dz; return k.Omni || d > (s.K switch { CovK.Win => .19f, CovK.Pill => .35f, CovK.Step => .1f, _ => k.Arc > -1 ? k.Arc : -1 }); }

    // ---- 谁占着 ----
    public int Of(int man) => man < _of.Length ? _of[man] : -1;
    public bool Free(int i, int o, int n) { int w = S[i].Owner; return w < 0 || w >= o && w < o + n; }                                                            // 空着，或者是 [o, o+n) 这些兵自己占着
    public bool Take(int i, int man)
    {
        if (man >= _of.Length) { int n = Math.Max(256, _of.Length); while (n <= man) n *= 2; int k = _of.Length; Array.Resize(ref _of, n); Array.Fill(_of, -1, k, n - k); }
        ref var s = ref S[i]; if (s.Dead || s.Owner >= 0 && s.Owner != man) return false; Release(man); s.Owner = man; _of[man] = i; return true;
    }
    public void Release(int man) { int i = Of(man); if (i < 0) return; if (S[i].Owner == man) S[i].Owner = -1; _of[man] = -1; }
    // 死了的、撤走的把位置让出来
    public void Sweep(Men M) { int n = Math.Min(_of.Length, M.N); for (int i = 0; i < n; i++) if (_of[i] >= 0 && !M.Here(i)) Release(i); }
}
