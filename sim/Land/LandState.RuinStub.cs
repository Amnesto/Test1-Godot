using System;
using System.Numerics;

namespace Era.Sim;

// ======== 替身，合并时整个文件删掉 ========
// 房屋破坏由 LandState.Ruin.cs 实现。这里只让弹道模块自己能跑、能测：墙的侵彻、门窗放行是真算的，但墙不会坏，不出弹坑，不着火
public sealed partial class LandState
{
    public bool Smack(Battle b, in LandHit h, ref Vector3 p, ref Vector3 v, float mass, float cal, float filler, bool elongated, out bool inside)
    {
        inside = false; var q = Boxes[h.Id]; float sp = v.Length(); if (sp < 1) return true; var d = v / sp; (float a, float bb, float t) m = (Terminal.Stone.a, Terminal.Stone.b, .5f);
        if (q.Pill >= 0) m = (Terminal.Concrete.a, Terminal.Concrete.b, 1.2f); else if (q.Thin) m = (Terminal.Wood.a, Terminal.Wood.b, .2f);
        else if (q.Hs.Length > 0)
        {
            House o = null; float bd = 1e9f; foreach (int i in q.Hs) if (i >= 0) { D.Houses[i].Local(p.X, p.Z, out float x, out float z); float e = MathF.Max(MathF.Abs(x) - D.Houses[i].W / 2, MathF.Abs(z) - D.Houses[i].D / 2); if (e < bd) { bd = e; o = D.Houses[i]; } }
            if (o != null)
            {
                m = (o.Mat.A, o.Mat.B, o.Mat.T); o.Local(p.X, p.Z, out float lx, out float lz); float y = p.Y - q.Y; if (y > o.H) m = (Terminal.Wood.a, Terminal.Wood.b, .12f);
                float s0 = o.D / 2 - lz, s1 = o.W / 2 - lx, s2 = o.D / 2 + lz, s3 = o.W / 2 + lx; int s = s0 <= s1 && s0 <= s2 && s0 <= s3 ? 0 : s1 <= s2 && s1 <= s3 ? 1 : s2 <= s3 ? 2 : 3; float u = (s & 1) == 0 ? lx : lz;
                foreach (var w in o.Ops) if (w.Side == s && MathF.Abs(u - w.U) < w.W / 2 && y > w.Y && y < w.Y + w.H) { p += d * .05f; inside = q.Has(p.X + d.X * .5f, p.Z + d.Z * .5f); return false; }
            }
        }
        float f = Terminal.Pass(mass, cal, sp, m.a, m.bb, m.t); if (f <= 0) return true; v *= f; p += d * .05f; inside = q.Has(p.X + d.X * .5f, p.Z + d.Z * .5f); return false;
    }
    public void Blast(Battle b, Vector3 p, float w, bool inside, int house) { }
    public void Dig(Battle b, float x, float z, float r, float d) { }
    public void Ignite(Battle b, Vector3 p, float strength) { }
}
