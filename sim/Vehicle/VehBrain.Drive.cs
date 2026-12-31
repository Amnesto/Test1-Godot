using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 开车：履带原地转，轮子要有速度才转得动；坡、林子、泥、弹坑、壕沟都减速；陷车、抛锚；绕开别的车；撞不动的停下，倒一点再绕。
// 串行，由 Vehicles.Move 按队号调用。压人、压铁丝网、撞墙、推树归 Bodies，这里只管车自己过不过得去
public sealed partial class VehBrain
{
    float _crowd = 1, _free, _still; bool _buddy; float _bend; int _ver = -1; string _by;                                       // _by：被什么挡住了

    public void Drive()
    {
        var r = R; var L = B.L; float x = r.X, z = r.Z, a = r.Dir, t = B.T, dv = r.Man(T.Dr, t), tv = 0, d = 0, e = 0; bool wh = V.Whl; if (r.StuckT > 0 && (r.StuckT -= C.DT) <= 0) { r.Halt = null; if (!r.Immobile) Msg("又能动了"); }
        bool can = !r.Immobile && r.StuckT <= 0 && dv > 0 && r.OutT < 0 && r.Unl.Count == 0 && r.HoldT <= t; int wt = L.At(x, z); if (can && (B.Tick + U.Id) % 4 == 0 && (r.Way != null || r.Sp != 0)) Look(x, z);
        // 倒车的时候也打方向，一把一把挪过来
        if (can && r.BackT > 0) { r.BackT -= C.DT; tv = -.5f * V.Vr * Ground(x, z, a, wt, -1); if (r.Way != null) { var p = r.Way[r.Wi]; float w = V.Turn * (r.Trn > 0 ? .6f : 1); if (wh) w = MathF.Min(w, MathF.Abs(r.Sp) / (V.Len * 1.3f)); e = M0.Wrap(MathF.Atan2(p.X - x, p.Y - z) - a); a = M0.Wrap(a + Math.Clamp(e, -w * C.DT, w * C.DT)); } if (r.BackT <= 0) Detour(); }
        else if (can && r.Way != null)
        {
            bool last = r.Wi >= r.Way.Count - 1; var p = r.Way[r.Wi]; float dx = p.X - x, dz = p.Y - z; d = M0.Hyp(dx, dz);
            if (d < (last ? 1.4f : 4) || last && d < 5 && MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - a)) > 1.5f && !r.Rev) { if (++r.Wi >= r.Way.Count) { r.Way = null; Arrive(); } else { p = r.Way[r.Wi]; dx = p.X - x; dz = p.Y - z; d = M0.Hyp(dx, dz); last = r.Wi == r.Way.Count - 1; } }
            if (r.Way != null)
            {
                float h = MathF.Atan2(dx, dz); foreach (var q in S.All) if (q != this) h = Dodge(h, x, z, q.R.X, q.R.Z, (V.Len + q.V.Len) * (q.R.Dead ? .6f : .62f)); if ((B.Tick + U.Id) % 5 == 0) _bend = Feel(x, z, h, d); h += _bend; e = M0.Wrap(h - a); bool back = false, want = U.Order.Rev || _back;
                if (wh)
                {
                    // 轮式：目标在最小转弯圈里头或者在身后，就倒着打方向，直到开得过去
                    float rm = V.Len * 1.3f, X = MathF.Abs(dx * MathF.Cos(a) - dz * MathF.Sin(a)), Z = dx * MathF.Sin(a) + dz * MathF.Cos(a); bool inside = M0.Hyp(X - rm, Z) < rm - .6f; if (want) { e = M0.Wrap(e + C.PI); back = MathF.Abs(e) < 1.6f; if (!back) e = M0.Wrap(e + C.PI); } else { if (!r.Rev) r.Rev = MathF.Abs(e) > 2.1f || inside && MathF.Abs(e) > .35f; else r.Rev = MathF.Abs(e) > .9f || inside && MathF.Abs(e) > .3f; back = r.Rev; }
                }
                else if (want && MathF.Abs(e) > .9f) { back = true; e = M0.Wrap(e + C.PI); }
                float g = Ground(x, z, a, wt, back ? -1 : 1), road = wt is 6 or 7 ? V.V : V.Vr; tv = road * U.K.Slow * g * r.Mob * (.6f + .4f * dv) * _pace * _crowd; if (r.Fixing) tv = 0;
                float w = V.Turn * (r.Trn > 0 ? .6f : 1); if (wh) { float vv = MathF.Abs(r.Sp); w = MathF.Min(w * Math.Clamp(vv / 1.4f, .15f, 1), vv / (V.Len * 1.3f)); tv *= MathF.Max(.35f, 1 - MathF.Abs(e) * .6f); } else tv *= MathF.Abs(e) > .5f ? 0 : 1 - MathF.Abs(e) * 1.4f;
                a = M0.Wrap(a + Math.Clamp(e, -w * C.DT, w * C.DT)); if (last) tv = MathF.Min(tv, .35f + d * .5f); if (back) tv *= wh ? -.6f : -.5f;
            }
        }
        else if (can && !float.IsNaN(r.FDir) && !wh) { e = M0.Wrap(r.FDir - a); float w = V.Turn * (r.Trn > 0 ? .6f : 1); a = M0.Wrap(a + Math.Clamp(e, -w * C.DT, w * C.DT)); if (MathF.Abs(e) < .03f) r.FDir = float.NaN; }
        // 倒挡的机械限速独立于公路、越野前进速度。
        if (tv < -T.ReverseMax) tv = -T.ReverseMax;
        // 加减速：上坡的时候劲小
        float up = r.Pitch * MathF.Sign(tv == 0 ? 1 : tv), acc = (wh ? 1.3f : .7f) * Math.Clamp(1 - 1.6f * up, .3f, 1.3f), dec = 2.2f; r.Sp += tv >= 0 == r.Sp >= 0 && MathF.Abs(tv) > MathF.Abs(r.Sp) ? Math.Clamp(tv - r.Sp, -acc * C.DT, acc * C.DT) : Math.Clamp(tv - r.Sp, -dec * C.DT, dec * C.DT); if (MathF.Abs(r.Sp) < .01f && tv == 0) r.Sp = 0;
        float yaw = M0.Wrap(a - r.Dir); if (r.Sp != 0) Roll(x, z, a);
        bool moved = r.X != x || r.Z != z; float ds = r.Sp * C.DT * (moved ? 1 : 0); r.OdoL += ds - yaw * r.Hw; r.OdoR += ds + yaw * r.Hw; r.Yaw = yaw / C.DT; r.Dir = a; U.Speed = moved ? MathF.Abs(r.Sp) : 0; U.Still = moved ? 0 : U.Still + C.DT; if (moved || yaw != 0) Carry();
        if (moved || yaw != 0 || _ver != L.Version && (_ver < 0 || (_still += C.DT) > 1)) Stand(false);      // 停着的车一秒看一次脚下的地变没变
    }

    void Arrive() { _back = false; R.Rev = false; var o = U.Order; if (o.T == Ord.Move) { if (o.HasDir && !V.Whl) { Hold(); R.FDir = o.Dir; } else Hold(); } }

    // 地面让车慢多少：林子、泥、浅水、炸烂的地、上坡、壕沟。网页版的数
    float Ground(float x, float z, float a, int wt, float way)
    {
        var L = B.L; float s = MathF.Sin(a) * way, c = MathF.Cos(a) * way, sl = MathF.Max(0, (L.Y(x + s * 3, z + c * 3) - L.Y(x - s * 2, z - c * 2)) / 5); return (wt == 1 ? .45f : wt == 13 ? .6f : wt is 3 or 5 ? .4f : wt == 10 ? .7f : 1) * (1 - L.ChurnAt(x, z) * (V.Whl ? .72f : .32f)) / (1 + sl * 2.2f) * (L.Dt(x, z) < -1 ? .45f : 1);
    }
    // 让开别的车和残骸
    static float Dodge(float h, float x, float z, float vx, float vz, float r) { float dx = vx - x, dz = vz - z, d = dx * dx + dz * dz; if (d > (r + 3) * (r + 3) || d < .01f) return h; d = MathF.Sqrt(d); float b = M0.Wrap(MathF.Atan2(dx, dz) - h); return MathF.Abs(b) > 1.1f ? h : h + (b > 0 ? -1 : 1) * (1.15f - MathF.Abs(b)) * MathF.Min(1, (r + 3 - d) / 4); }

    // 车头前面有没有人：自己人多就慢下来等他们让开；敌人挤成一堆，轻车推得慢
    void Look(float x, float z)
    {
        float dir = R.Sp < 0 || R.Rev || _back ? -1 : 1, s = R.Az.X * dir, c = R.Az.Z * dir, fx = x + s * (R.Hl + 2.2f), fz = z + c * (R.Hl + 2.2f), hw = R.Hw + .4f; int own = 0, foe = 0; foreach (int i in B.Grid.Around(fx, fz, R.Hw + 1.5f)) { float dx = B.M.X[i] - x, dz = B.M.Z[i] - z, w = dx * s + dz * c, u = dx * c - dz * s; if (MathF.Abs(u) > hw || w < R.Hl - .3f || w > R.Hl + 4.5f || B.M.In[i] >= 0) continue; if (B.Foe(U.Fac, B.Units[B.M.Un[i]].Fac)) foe++; else own++; }
        _buddy = own > 0; _crowd = (own == 0 ? 1 : own < 3 ? .45f : .25f) / (1 + foe * 200 / R.Mass);                 // 一个人顶着能使 390 牛（体重一半），发动机每公斤车重富余两牛上下
    }

    // 走一步：先看路网那一格过不过得去，再看车头前头有没有撞不动的东西
    void Roll(float x, float z, float a)
    {
        var r = R; var N = B.Nav; float s = MathF.Sin(a), c = MathF.Cos(a), nx = x + s * r.Sp * C.DT, nz = z + c * r.Sp * C.DT, dir = r.Sp > 0 ? 1 : -1; bool ng = float.IsInfinity(N.Cost(T.Nav, nx, nz)) && !float.IsInfinity(N.Cost(T.Nav, x, z));
        if (ng) { bool sx = !float.IsInfinity(N.Cost(T.Nav, nx, z)) && MathF.Abs(nx - x) > .002f, sz = !float.IsInfinity(N.Cost(T.Nav, x, nz)) && MathF.Abs(nz - z) > .002f; if (sz && (!sx || MathF.Abs(nz - z) >= MathF.Abs(nx - x))) { nx = x; r.Sp *= .95f; } else if (sx) { nz = z; r.Sp *= .95f; } else { float up = (B.L.Y(x + s * dir * 3, z + c * dir * 3) - B.L.Y(x, z)) / 3; if (up > .6f) { _by = "陡坡"; Block(); return; } r.Sp = dir * MathF.Min(MathF.Abs(r.Sp), 1.2f); nx = x + s * r.Sp * C.DT; nz = z + c * r.Sp * C.DT; } }       // 路网说不通，眼前却没有东西挡着：慢慢蹭过去
        int k = Ahead(x, z, nx, nz, s, c, dir); if (k == 2) { Block(); return; } if (k == 1) { float v = dir * MathF.Min(MathF.Abs(r.Sp), 1.2f); r.Sp = v; } if (MathF.Abs(nx) > B.Edge || MathF.Abs(nz) > B.Edge) { Block(); return; }
        r.BlkT = MathF.Max(0, r.BlkT - C.DT * .5f); if ((_free += MathF.Abs(r.Sp) * C.DT) > 18) { _free = 0; r.BlkN = 0; } r.X = nx; r.Z = nz;
        // 栽进壕里
        bool ditch = B.L.Dt(nx, nz) < -1.35f; if (ditch && !r.InT && B.Rng(U.Id, Use.Drive).P(T.Dit)) { r.StuckT = 28 + B.Rng(U.Id, Use.Drive, 1).F() * 45; r.Sp = 0; r.Halt = "陷在壕里"; Msg("陷在壕里了，正在想办法开出来"); } r.InT = ditch;
        r.BrkD += MathF.Abs(r.Sp) * C.DT; if (r.BrkD > 100) { r.BrkD = 0; var q = B.Rng(U.Id, Use.Drive, 2); if (q.P(V.W2 || V.Cw ? .0022f * V.Brk : T.Key is "a7v" or "sch" ? .035f : .018f)) { r.StuckT = 30 + q.F() * 50; r.Sp = 0; r.Halt = "抛锚"; Msg("抛锚，车组在抢修"); } }
    }
    void Block()
    {
        R.Sp = 0; if ((R.BlkT += C.DT) < .7f) return; R.BlkT = 0; _free = 0; if (R.BackT > 0) { R.BackT = 0; Detour(); return; } if (R.Way == null) return; if (_buddy && R.BlkN > 0) return;
        if (++R.BlkN > 7) { R.BlkN = 0; Msg($"被{_by}挡住，过不去，停下了"); if (U.State == UState.Ok) Hold(); else Stop(); return; } R.BackT = 1.2f + .35f * R.BlkN;
    }
    // 倒完了：往旁边偏一点再走，每次偏得更远，左右轮着来
    void Detour()
    {
        R.BackT = 0; if (R.Way == null) return; var goal = R.Way[^1]; float sd = (U.Id + R.BlkN) % 2 == 0 ? 1 : -1, off = 4 + 2.2f * R.BlkN, s = R.Az.X, c = R.Az.Z, x = R.X + c * sd * off + s * 5, z = R.Z - s * sd * off + c * 5; bool ok = B.Nav.Snap(T.Nav, ref x, ref z) && B.Nav.Straight(T.Nav, R.X, R.Z, x, z); var w = ok ? B.Nav.Path(T.Nav, x, z, goal.X, goal.Y) : B.Nav.Path(T.Nav, R.X, R.Z, goal.X, goal.Y); if (ok) w.Insert(0, new(x, z)); R.Way = w; R.Wi = 0;
    }

    // 从 0 挪到 1，车头那条边碰到什么：0 没事，1 顶得动（慢下来推），2 过不去
    int Ahead(float x0, float z0, float x1, float z1, float s, float c, float dir)
    {
        var L = B.L; int k = 0; float f = R.Hl * dir, hw = R.Hw; for (int i = -1; i <= 1; i++)
        {
            float o = i * hw * .9f, px = x1 + s * f + c * o, pz = z1 + c * f - s * o, qx = px - x1 + x0, qz = pz - z1 + z0; if (L.Wet(px, pz) && !L.Wet(qx, qz)) { _by = "水"; return 2; }
            foreach (int id in L.BoxesAt(px, pz)) { var b = L.Boxes[id]; if (b.Gone || b.Lo > T.Top + .2f || !b.Has(px, pz, .05f) || In(b, px, pz) <= In(b, qx, qz) + 1e-4f) continue; if (b.Thin && R.Mass > 6000) k = 1; else { _by = b.Thin ? "墙" : "房子"; return 2; } }
        }
        // 树：推得倒的慢下来推，推不倒的停；大石头一律停
        float push = .7f * R.Mass * C.Grav + R.Mass * R.Sp * R.Sp / 3, cx = x1 + s * f, cz = z1 + c * f; var D = L.D; int i0 = Cl(cx - hw - .6f), i1 = Cl(cx + hw + .6f), j0 = Cl(cz - hw - .6f), j1 = Cl(cz + hw + .6f); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                int cell = j * B.L.D.Grid + i; for (int q = D.TrunkHead[cell]; q >= 0; q = D.TrunkNext[q]) { if (L.Down(q)) continue; float tx = D.Trunk[q * 3], tz = D.Trunk[q * 3 + 1], tr = D.Trunk[q * 3 + 2]; if (!Bump(tx, tz, tr, x0, z0, x1, z1, s, c, dir)) continue; if (push > 5.4e6f * 8 * tr * tr * tr) k = Math.Max(k, tr > .12f ? 1 : 0); else { _by = "大树"; return 2; } }
                for (int q = S.RockHead[cell]; q >= 0; q = S.RockNext[q]) { var o = D.Rocks[S.RockId[q]]; if (!Bump(o.X, o.Z, o.R * .8f, x0, z0, x1, z1, s, c, dir)) continue; if (o.R < .95f && !V.Whl && R.Mass > 9000) k = 1; else { _by = "石头"; return 2; } }
            }
        foreach (var v in S.All)
        {
            if (v == this) continue; var q = v.R; float dx = q.X - x1, dz = q.Z - z1, l = R.Hl + q.Hl + 2.2f, d1 = dx * dx + dz * dz; if (d1 > l * l) continue; float ex = q.X - x0, ez = q.Z - z0; if (d1 >= ex * ex + ez * ez) continue;                // 越开越远：不拦
            for (int i = -1; i <= 1; i++) { float o = i * hw * .95f, px = x1 + s * (f + .25f * dir) + c * o - q.X, pz = z1 + c * (f + .25f * dir) - s * o - q.Z; if (MathF.Abs(px * q.Az.Z - pz * q.Az.X) < q.Hw + .15f && MathF.Abs(px * q.Az.X + pz * q.Az.Z) < q.Hl + .15f) { _by = "别的车"; return 2; } }
            for (int i = 0; i < 4; i++) { float u = (i & 1) == 0 ? q.Hw : -q.Hw, w = i < 2 ? q.Hl : -q.Hl, px = q.X + q.Az.Z * u + q.Az.X * w - x1, pz = q.Z - q.Az.X * u + q.Az.Z * w - z1, lu = px * c - pz * s, lw = (px * s + pz * c) * dir; if (MathF.Abs(lu) < hw + .15f && lw > 0 && lw < R.Hl + .25f) { _by = "别的车"; return 2; } }
        }
        return k;
    }
    // 往 h 开，前面五六米会不会撞上什么：会就偏一点，左右轮着加大，哪边先通走哪边
    static readonly float[] Bend = [.3f, .6f, .95f, 1.35f];
    float Feel(float x, float z, float h, float d)
    {
        float l = MathF.Min(5, d), sg = _bend < 0 || _bend == 0 && U.Id % 2 == 0 ? -1 : 1; bool Free(float a) { float s = MathF.Sin(a), c = MathF.Cos(a); return Ahead(x, z, x + s * l * .5f, z + c * l * .5f, s, c, 1) < 2 && Ahead(x + s * l * .5f, z + c * l * .5f, x + s * l, z + c * l, s, c, 1) < 2; }
        if (l < 1 || Free(h)) return 0; foreach (float b in Bend) { if (Free(h + b * sg)) return b * sg; if (Free(h - b * sg)) return -b * sg; } return 0;
    }
    int Cl(float v) => Math.Clamp((int)((v + B.L.D.Border) / 4), 0, B.L.D.Grid - 1);
    static float In(Box b, float x, float z) { float a = x - b.X, q = z - b.Z; return MathF.Min(b.W - MathF.Abs(b.C * a - b.S * q), b.D - MathF.Abs(b.S * a + b.C * q)); } // 离盒子边多深，外头是负的
    bool Bump(float tx, float tz, float tr, float x0, float z0, float x1, float z1, float s, float c, float dir) { float dx = tx - x1, dz = tz - z1, u = dx * c - dz * s, w = (dx * s + dz * c) * dir; if (MathF.Abs(u) > R.Hw + tr || w < R.Hl * .5f || w > R.Hl + tr) return false; float w0 = ((tx - x0) * s + (tz - z0) * c) * dir; return w < w0; }

    // 车停在地面上：左右两条履带各量五点，搭在最高的几点上，算高度、俯仰、侧倾；慢慢摆过去
    void Stand(bool snap)
    {
        var r = R; var L = B.L; _still = 0; _ver = L.Version; float s = MathF.Sin(r.Dir), c = MathF.Cos(r.Dir), l = r.Hl * .8f, w = r.Hw * .84f; Span<float> f = stackalloc float[2], b = stackalloc float[2]; Span<float> h = stackalloc float[5];
        for (int k = 0; k < 2; k++) { float u = k == 0 ? w : -w; for (int i = 0; i < 5; i++) { float q = l * (1 - i * .5f); h[i] = L.Y(r.X + c * u + s * q, r.Z - s * u + c * q); } float A = MathF.Max(h[0], h[1] - .3f), Z = MathF.Max(h[4], h[3] - .3f), m = h[2] - (A + Z) * .5f; if (m > 0) { A += m * .8f; Z += m * .8f; } f[k] = A; b[k] = Z; }
        float y = (f[0] + f[1] + b[0] + b[1]) * .25f, p = MathF.Atan((f[0] + f[1] - b[0] - b[1]) * .5f / (2 * l)), ro = MathF.Atan((f[0] + b[0] - f[1] - b[1]) * .5f / (2 * w)); if (snap) { r.Y = y; r.Pitch = p; r.Roll = ro; } else { float k = 1 - MathF.Exp(-7 * C.DT); r.Y += (y - r.Y) * k; r.Pitch += (p - r.Pitch) * k * .7f; r.Roll += (ro - r.Roll) * k * .7f; if (MathF.Abs(y - r.Y) + MathF.Abs(p - r.Pitch) + MathF.Abs(ro - r.Roll) > .004f) _ver = -1; }
        r.Frame();
    }
}
