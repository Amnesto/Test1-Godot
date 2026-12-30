using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Era.Sim;

// ======== 替身，合并时整个文件删掉 ========
// 房屋破坏由 LandState.Ruin.cs 实现，约定和它一样：N 朝外；停下来返回 true，p 是停在（炸在）哪儿，inside 是不是在屋里；穿过去返回 false。
// 这里只让弹道模块自己能跑、能测：墙的侵彻、门窗放行是真算的，但墙不会坏，树不会倒，不出弹坑，不着火，矮墙照当量开个口子，沙袋照坑的大小掀掉
public sealed partial class LandState
{
    public int ByMan = -1, ByUnit = -1; public byte ByFac = 255; public readonly List<(float x, float z, float r)> Gaps = []; bool[] _bg; public bool[] BagGone => _bg ??= new bool[D.Bags.Length]; WallMat[] _fw;
    public bool Smack(Battle b, in LandHit h, ref Vector3 p, ref Vector3 v, float mass, float cal, float filler, bool elongated, out bool inside)
    {
        inside = false; p = h.P; float sp = v.Length(); if (sp < 1 || h.What is not (HitWhat.Box or HitWhat.Trunk)) return true; var d = v / sp; bool he = filler > 0, outw = Vector3.Dot(d, h.N) > 0; (float a, float bb, float t) m = (Terminal.Stone.a, Terminal.Stone.b, .5f); float f;
        if (h.What == HitWhat.Trunk) { f = Terminal.Pass(mass, cal, sp, Terminal.Wood.a, Terminal.Wood.b, h.Depth); if (he && cal >= .03f || f * sp < 20) return true; v *= f; p += d * h.Depth; return false; }
        if (h.Id < 0) { int k = -1 - h.Id; var w = (_fw ??= new WallMat[D.Forts.Length])[k] ??= LandData.MatOf(LandData.Common(Path.Combine(Paths.Data, "land")), D.Forts[k].Mat); float T = D.Forts[k].T / MathF.Max(.35f, MathF.Abs(Vector3.Dot(d, h.N))); f = he && T > 4 * cal ? 0 : Terminal.Pass(mass, cal, sp, w.A, w.B, T); if (f <= 0) return true; v *= f; p += d * T; if (!he) return v.Length() < 20; p += d * (1.2f + 1.6f * b.Rng(k, Use.Ruin).F()); return true; } var q = Boxes[h.Id];
        if (q.Pill >= 0) m = (Terminal.Concrete.a, Terminal.Concrete.b, 1.2f); else if (q.Thin) m = (Terminal.Wood.a, Terminal.Wood.b, .2f);
        else if (q.Hs.Length > 0)
        {
            House o = null; float bd = 1e9f; foreach (int i in q.Hs) if (i >= 0) { D.Houses[i].Local(p.X, p.Z, out float x, out float z); float e = MathF.Max(MathF.Abs(x) - D.Houses[i].W / 2, MathF.Abs(z) - D.Houses[i].D / 2); if (e < bd) { bd = e; o = D.Houses[i]; } }
            if (o != null)
            {
                m = (o.Mat.A, o.Mat.B, o.Mat.T); o.Local(p.X, p.Z, out float lx, out float lz); float y = p.Y - q.Y; if (y > o.H) m = (Terminal.Wood.a, Terminal.Wood.b, .12f);
                float s0 = o.D / 2 - lz, s1 = o.W / 2 - lx, s2 = o.D / 2 + lz, s3 = o.W / 2 + lx; int s = s0 <= s1 && s0 <= s2 && s0 <= s3 ? 0 : s1 <= s2 && s1 <= s3 ? 1 : s2 <= s3 ? 2 : 3; float u = (s & 1) == 0 ? lx : lz;
                foreach (var w in o.Ops) if (w.Side == s && MathF.Abs(u - w.U) < w.W / 2 && y > w.Y && y < w.Y + w.H) { m = (Terminal.Wood.a, Terminal.Wood.b, .03f); break; }  // 门窗：三厘米木板
            }
        }
        float th = m.t / MathF.Max(.35f, MathF.Abs(Vector3.Dot(d, h.N))); f = he && th > 4 * cal ? 0 : Terminal.Pass(mass, cal, sp, m.a, m.bb, th); if (f <= 0) { inside = outw; return true; } v *= f;
        if (he) { if (outw) p += d * (th + .1f); else { p += d * (1.2f + 1.6f * b.Rng(h.Id, Use.Ruin).F()); inside = q.Has(p.X, p.Z); } return true; }    // 薄壳子的炮弹钻不深；穿了墙就在屋里炸
        if (v.Length() < 20) return true; p += d * MathF.Min(th, 1); inside = !outw; return false;
    }
    // 院子的围墙，2.2 米高，南北两面正中有门
    public bool RayFort(Vector3 a, Vector3 to, out LandHit h)
    {
        h = default; float best = 2; var v = to - a; for (int f = 0; f < D.Forts.Length; f++) { var F = D.Forts[f]; for (int s = 0; s < 4; s++) { bool zx = (s & 1) == 0; float w = zx ? v.Z : v.X, o = zx ? a.Z : a.X, at = s == 0 ? F.Z1 : s == 1 ? F.X1 : s == 2 ? F.Z0 : F.X0; if (MathF.Abs(w) < 1e-6f) continue; float t = (at - o) / w; if (t < 0 || t > 1 || t >= best) continue; var p = a + v * t; float u = zx ? p.X - (F.X0 + F.X1) / 2 : p.Z - (F.Z0 + F.Z1) / 2; if (MathF.Abs(u) > (zx ? F.X1 - F.X0 : F.Z1 - F.Z0) / 2 || p.Y > D.Bare(p.X, p.Z) + 2.2f || zx && MathF.Abs(u) < 1.9f) continue; best = t; h = new LandHit { What = HitWhat.Box, T = t, P = p, N = s switch { 0 => Vector3.UnitZ, 1 => Vector3.UnitX, 2 => -Vector3.UnitZ, _ => -Vector3.UnitX }, Id = -1 - f, Depth = F.T }; } }
        return best <= 1;
    }
    public void Blast(Battle b, Vector3 p, float w, bool inside, int house) { if (w > .4f && p.Y - D.Bare(p.X, p.Z) < 3) Gaps.Add((p.X, p.Z, .8f * MathF.Cbrt(w))); }
    public void Dig(Battle b, float x, float z, float r, float d) { if (r > .87f) for (int i = 0; i < BagGone.Length; i++) { var g = D.Bags[i]; if (!BagGone[i] && M0.Hyp(g.X - x, g.Z - z) < r + .35f * g.L && b.Rng(i, Use.Ruin, 77).P(MathF.Pow(r / .6f, 1 / .34f) / 14)) BagGone[i] = true; } }
    public void Ignite(Battle b, Vector3 p, float strength) { }
}
