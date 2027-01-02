using System;
using System.Numerics;

namespace Era.Sim;

// 不能站人的地方：深水、房屋城墙、木栅、碉堡、树干、大石头、院墙；屋里的人只能走门、破口和楼梯
public sealed partial class Bodies
{
    int[] _rkHead, _rkNext; short[] _rkId;                                                // 4 米格子里的大石头

    void InitWorld()
    {
        var D = B.L.D; _rkHead = new int[D.Grid * D.Grid]; Array.Fill(_rkHead, -1); int n = 0; for (int w = 0; w < 2; w++) { if (w == 1) { _rkNext = new int[n]; _rkId = new short[n]; n = 0; } for (int k = 0; k < D.Rocks.Length; k++) { var q = D.Rocks[k]; if (q.R < .7f) continue; float e = q.R + 1.5f; int i0 = Cl((q.X - e + B.L.D.Border) / 4), i1 = Cl((q.X + e + B.L.D.Border) / 4), j1 = Cl((q.Z + e + B.L.D.Border) / 4); for (int j = Cl((q.Z - e + B.L.D.Border) / 4); j <= j1; j++) for (int i = i0; i <= i1; i++) { if (w == 1) { int c = j * D.Grid + i; _rkId[n] = (short)k; _rkNext[n] = _rkHead[c]; _rkHead[c] = n; } n++; } } }
    }
    int Cl(float v) => Math.Clamp((int)v, 0, B.L.D.Grid - 1);

    // 从 (px,pz) 走到 (x,z)，半径 r。改成能站的位置
    void Keep(int man, float px, float pz, ref float x, ref float z, float r)
    {
        var L = B.L; if (L.Wet(x, z) && !L.Wet(px, pz)) { if (!L.Wet(x, pz)) z = pz; else if (!L.Wet(px, z)) x = px; else { x = px; z = pz; } } Yards(man, px, pz, ref x, ref z, r);
        bool m = false; for (int k = 0; k < 4; k++) { m = Walls(px, pz, ref x, ref z, r) | Round(man, px, pz, ref x, ref z, r); if (!m) return; }
        if (!Stuck(x, z, r * .9f)) return; if (!Stuck(px, pz, r * .9f)) { x = px; z = pz; return; }                                                                 // 夹在两栋房子中间：退回去
        for (float d = .5f; d < 40; d += .5f) for (int a = 0; a < 16; a++) { float an = a * C.TAU / 16 + man, ex = px + MathF.Sin(an) * d, ez = pz + MathF.Cos(an) * d; if (!Stuck(ex, ez, r)) { x = ex; z = ez; return; } }        // 一开始就摆在墙里：挪到最近的空地
    }
    bool Stuck(float x, float z, float r) { if (B.L.Wet(x, z)) return true; foreach (int id in B.L.BoxesAt(x, z)) { var q = B.L.Boxes[id]; if (!q.Gone && q.Lo <= 0 && q.Pill < 0 && q.Has(x, z, r)) return true; } return false; }

    bool Walls(float px, float pz, ref float x, ref float z, float r)
    {
        bool moved = false; var L = B.L; foreach (int id in L.BoxesAt(x, z))
        {
            var q = L.Boxes[id]; if (q.Gone || q.Lo > 0) continue; float a = x - q.X, b = z - q.Z, u = q.C * a - q.S * b, w = q.S * a + q.C * b, eu = q.W + r - MathF.Abs(u), ew = q.D + r - MathF.Abs(w); if (eu <= 1e-4f || ew <= 1e-4f) continue;
            float pa = px - q.X, pb = pz - q.Z, pu = q.C * pa - q.S * pb, pw = q.S * pa + q.C * pb;
            if (q.Pill >= 0) { bool was = MathF.Abs(pu) < q.W && MathF.Abs(pw) < q.D; if (was || w < 0 && MathF.Abs(u) < 1.1f) { float iu = q.W - .35f, iw = q.D - .35f; u = Math.Clamp(u, -iu, iu); if (w > iw) w = iw; if (w < -q.D && was && MathF.Abs(u) > 1.1f) w = -q.D + .35f; x = q.X + q.C * u + q.S * w; z = q.Z - q.S * u + q.C * w; continue; } } // 碉堡后面有门，里头的人出不了别处
            bool su = MathF.Abs(pu) >= q.W + r - .02f, sw = MathF.Abs(pw) >= q.D + r - .02f, byU = su && !sw || su == sw && eu < ew;                                      // 从哪边来的就挤回哪边，薄栅栏也穿不过去
            if (byU) u = (su ? MathF.Sign(pu) : u >= 0 ? 1 : -1) * (q.W + r); else w = (sw ? MathF.Sign(pw) : w >= 0 ? 1 : -1) * (q.D + r); x = q.X + q.C * u + q.S * w; z = q.Z - q.S * u + q.C * w; moved = true;
        }
        return moved;
    }
    // 阵位落在林外孤树或树心时，首帧就按 Keep 的半径让开。不执行走动、挤压或撞击。
    internal void DeployTrunks(int man)
    {
        var m = B.M;
        float r = m.Mnt[man] switch { Mount.Horse => .75f, Mount.Elephant => 1.7f, Mount.Chariot => 1.9f, _ => .36f };
        float x = m.X[man], z = m.Z[man];
        for (int k = 0; k < 4; k++)
        {
            if (!Trunks(man, x, z, ref x, ref z, .75f * r)) break;
            if (!B.Nav.Stand(x, z, r)) break;
            m.X[man] = x; m.Z[man] = z;
        }
    }
    bool Trunks(int man, float px, float pz, ref float x, ref float z, float e)
    {
        var L = B.L; var D = L.D; bool moved = false; float g = e + .45f; int i0 = Cl((x - g + B.L.D.Border) / 4), i1 = Cl((x + g + B.L.D.Border) / 4), j0 = Cl((z - g + B.L.D.Border) / 4), j1 = Cl((z + g + B.L.D.Border) / 4); // 最粗的树干半径 .42
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) for (int k = D.TrunkHead[j * D.Grid + i]; k >= 0; k = D.TrunkNext[k]) if (!L.Down(k)) moved |= Disc(man, px, pz, ref x, ref z, D.Trunk[k * 3], D.Trunk[k * 3 + 1], D.Trunk[k * 3 + 2] + e);
        return moved;
    }
    // 树干和石头：圆。正对着撞上去的往旁边滑一点，免得顶在那儿不动
    bool Round(int man, float px, float pz, ref float x, ref float z, float r)
    {
        var D = B.L.D; float e = .75f * r; bool moved = Trunks(man, px, pz, ref x, ref z, e);
        int c = D.Index(x, z); if (c >= 0) for (int k = _rkHead[c]; k >= 0; k = _rkNext[k]) { var q = D.Rocks[_rkId[k]]; moved |= Disc(man, px, pz, ref x, ref z, q.X, q.Z, q.R * .8f + e); } return moved;
    }
    static bool Disc(int man, float px, float pz, ref float x, ref float z, float cx, float cz, float R)
    {
        float dx = x - cx, dz = z - cz, d2 = dx * dx + dz * dz; if (d2 >= R * R - 1e-4f) return false; float d = MathF.Sqrt(d2), mx = x - px, mz = z - pz; if (d < .01f) { dx = px - cx; dz = pz - cz; d = MathF.Max(.01f, MathF.Sqrt(dx * dx + dz * dz)); } dx /= d; dz /= d;
        if (dx == 0 && dz == 0) dz = (man & 1) == 0 ? 1 : -1; // 前一帧就在圆心，无可归一化的方向
        float cr = mx * dz - mz * dx, s = MathF.Abs(cr) < 1e-4f ? (man & 1) == 0 ? 1 : -1 : cr > 0 ? 1 : -1, t = MathF.Min(.10f, .5f * MathF.Sqrt(mx * mx + mz * mz)) * s; dx += dz * t / R; dz -= dx * t / R; float l = MathF.Sqrt(dx * dx + dz * dz); x = cx + dx / l * R; z = cz + dz / l * R; return true;
    }

    // 院子的围墙：只有南北两面正中的门和打开的口子过得去。守在墙上的队伍不管
    void Yards(int man, float px, float pz, ref float x, ref float z, float r)
    {
        var L = B.L; var F = L.D.Forts; for (int f = 0; f < F.Length; f++)
        {
            var q = F[f]; float e = r + .24f; if (x < q.X0 - e || x > q.X1 + e || z < q.Z0 - e || z > q.Z1 + e) continue; var u = B.Units[B.M.Un[man]]; if (u.Form == Form.Garrison) continue; float cx = (q.X0 + q.X1) / 2, cz = (q.Z0 + q.Z1) / 2;
            if (px > q.X0 && px < q.X1 && pz > q.Z0 && pz < q.Z1) { float g = r + .19f; if (z > q.Z1 - g && !L.FortOpen(f, 0, x - cx)) z = q.Z1 - g; if (z < q.Z0 + g && !L.FortOpen(f, 2, x - cx)) z = q.Z0 + g; if (x > q.X1 - g && !L.FortOpen(f, 1, z - cz)) x = q.X1 - g; if (x < q.X0 + g && !L.FortOpen(f, 3, z - cz)) x = q.X0 + g; continue; }
            float a = pz - q.Z1, b = q.Z0 - pz, c = px - q.X1, d = q.X0 - px, m = MathF.Max(MathF.Max(a, b), MathF.Max(c, d)); int s = m == a ? 0 : m == b ? 2 : m == c ? 1 : 3; if (L.FortOpen(f, s, (s & 1) == 0 ? x - cx : z - cz)) continue;                          // 从外头来：看原来在哪一面
            if (s == 0) z = MathF.Max(z, q.Z1 + e); else if (s == 2) z = MathF.Min(z, q.Z0 - e); else if (s == 1) x = MathF.Max(x, q.X1 + e); else x = MathF.Min(x, q.X0 - e);
        }
    }

    // 城墙顶上的人：不许踩空。正在爬台阶、梯子的不管
    void OnWall(int i, int hi, House H, float px, float pz, ref float x, ref float z)
    {
        var M = B.M; var L = B.L; if (M.Rm[i] < 0) return; int k = global::Era.Sim.Walls.Under(L, hi, x, z); if (k < 0) { if ((k = global::Era.Sim.Walls.Under(L, hi, x, pz)) >= 0) z = pz; else if ((k = global::Era.Sim.Walls.Under(L, hi, px, z)) >= 0) x = px; else if ((k = global::Era.Sim.Walls.Under(L, hi, px, pz, .1f)) >= 0) { x = px; z = pz; } else return; }
        var h = L.D.Houses[k]; h.Local(x, z, out float a, out _); M.Fl[i] = h.By + h.Top.Y(a) - H.By; M.Y[i] = H.By + M.Fl[i];
    }
    // 屋里的人：待在自己那间，除非站在门口、楼梯、破口那条道上。隔壁房间由管房子的模块改 M.Rm
    void Indoors(int i, float px, float pz, ref float x, ref float z)
    {
        var M = B.M; int hi = M.In[i]; if (hi >= B.L.D.Houses.Length) return; var H = B.L.D.Houses[hi]; M.Y[i] = H.By + M.Fl[i]; if (H.Top != null) { OnWall(i, hi, H, px, pz, ref x, ref z); return; } var P = H.Rooms; if (P == null || B.L.Razed(hi)) return; H.Local(x, z, out float a, out float b); var R = M.Rm[i] >= 0 && M.Rm[i] < P.Rm.Length ? P.Rm[M.Rm[i]] : null; if (May(hi, P, R, a, b)) return;
        H.Local(px, pz, out float pa, out float pb); if (May(hi, P, R, pa, pb)) { if (May(hi, P, R, a, pb)) b = pb; else if (May(hi, P, R, pa, b)) a = pa; else { a = pa; b = pb; } }                                                          // 顺着墙滑，滑不了就停
        else { float x0 = R?.X0 ?? -P.Ix, x1 = R?.X1 ?? P.Ix, z0 = R?.Z0 ?? -P.Iz, z1 = R?.Z1 ?? P.Iz, ca = Math.Clamp(pa, x0 + ROOM, MathF.Max(x0 + ROOM, x1 - ROOM)) - pa, cb = Math.Clamp(pb, z0 + ROOM, MathF.Max(z0 + ROOM, z1 - ROOM)) - pb, l = M0.Hyp(ca, cb), k = l > .2f ? .2f / l : 1; a = pa + ca * k; b = pb + cb * k; } // 刚换了房间：一步步挪进去
        H.World(a, b, out x, out z);
    }
    const float ROOM = .24f;                                                              // 离内墙面最近多少米
    bool May(int hi, RoomPlan P, RoomPlan.Room R, float a, float b)
    {
        float x0 = R?.X0 ?? -P.Ix, x1 = R?.X1 ?? P.Ix, z0 = R?.Z0 ?? -P.Iz, z1 = R?.Z1 ?? P.Iz; const float e = ROOM; if (a >= x0 + e && a <= x1 - e && b >= z0 + e && b <= z1 - e) return true;
        if (R != null) foreach (var l in R.Nb) { for (int k = 0; k + 3 < l.P.Length; k += 2) if (Seg(a, b, l.P[k], l.P[k + 1], l.P[k + 2], l.P[k + 3]) < .5f) return true; if (l.P.Length == 2 && M0.Hyp(a - l.P[0], b - l.P[1]) < .6f) return true; }
        foreach (var o in P.Exts) if ((R == null || o.R == R.Id) && Seg(a, b, o.Ix, o.Iz, o.Ox, o.Oz) < MathF.Max(.45f, o.W / 2)) return true;
        if (R == null) foreach (var w in P.Wins) { if (w.F > 1 || MathF.Abs(((w.S & 1) == 0 ? a : b) - w.U) > .5f) continue; float o = w.S == 1 ? a - P.Ix : w.S == 3 ? -P.Ix - a : w.S == 0 ? b - P.Iz : -P.Iz - b; if (o > -.95f && o < 2.2f) return true; }   // 房间号 −1 是正在过门槛：翻窗也算
        if (R == null || R.F == 0) { int s = a > x1 - e ? 1 : a < x0 + e ? 3 : b > z1 - e ? 0 : 2; float over = s == 1 ? a - P.Ix : s == 3 ? -P.Ix - a : s == 0 ? b - P.Iz : -P.Iz - b; if (over > -.3f && over < 1.5f && B.L.Breached(hi, s, (s & 1) == 0 ? a : b)) return true; } return false;
    }
    static float Seg(float x, float z, float x0, float z0, float x1, float z1) { float dx = x1 - x0, dz = z1 - z0, l = dx * dx + dz * dz, t = l < 1e-6f ? 0 : Math.Clamp(((x - x0) * dx + (z - z0) * dz) / l, 0, 1); return M0.Hyp(x - x0 - t * dx, z - z0 - t * dz); }
}
