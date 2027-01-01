using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Era.Sim;

// 走路：全队的中心怎么走，每个人怎么跟上自己的位置、绕开房子和水
public sealed partial class FormBrain
{
    // ---------- 路线（寻路放在并行阶段算，下一刻用上）----------
    List<NavWay> _path, _ap; int _pi, _ai, _rq, _pathV; float _apx, _apz, _apT = -99, _rx, _rz, _planT;
    bool _spread;
    void Plan() { _path = null; _rq = 1; _rx = U.Order.X; _rz = U.Order.Z; _planT = B.T; _spread = U.Order.T == Ord.Move; }
    // 右键多选本来就各有落点。只有单独下令、指挥官等把几队送到同一点时，才在寻路前按来向排开。
    void SpreadGoals()
    {
        if (!_spread) return;
        _spread = false;
        if (U.Order.T != Ord.Move || U.Order.Face || U.State != UState.Ok) return;
        Span<int> ids = stackalloc int[B.Units.Count];
        float x = _rx, z = _rz, dx = x - U.Px, dz = z - U.Pz, reserved = 0;
        int n = 1; ids[0] = U.Id;
        foreach (var v in B.Units)
        {
            if (v == U || !v.Here || v.State != UState.Ok || v.Brain is not FormBrain b || B.Foe(U, v)) continue;
            if (v.Order.T == Ord.Move && !v.Order.Face && M0.Hyp(v.Order.X - x, v.Order.Z - z) < .5f)
            {
                if (!b._spread) { reserved = MathF.Max(reserved, v.Hw); continue; }
                b._spread = false; ids[n++] = v.Id; dx += x - v.Px; dz += z - v.Pz;
            }
            else if (v.Order.T == Ord.Hold && M0.Hyp(v.Px - x, v.Pz - z) < .5f)
                reserved = MathF.Max(reserved, v.Hw);
        }
        if (n == 1 && reserved == 0) return;
        var (s, c) = MathF.SinCos(M0.Hyp(dx, dz) < .1f ? U.Order.Dir : MathF.Atan2(dx, dz));
        float w = reserved, h = 0;
        if (B.Nav.Width(Cl, x, z) < 2 * U.Hw) return;
        for (int i = 0; i < n; i++)
        {
            var v = B.Units[ids[i]]; float a = c * v.Px - s * v.Pz;
            var (sn, cs) = MathF.SinCos(v.Order.Dir); float f = MathF.Abs(cs * c + sn * s), g = MathF.Abs(sn * c - cs * s);
            w = MathF.Max(w, f * v.Hw + g * v.Hd); h = MathF.Max(h, g * v.Hw + f * v.Hd);
            int j = i;
            while (j > 0)
            {
                var old = B.Units[ids[j - 1]];
                if (c * old.Px - s * old.Pz <= a) break;
                ids[j] = old.Id; j--;
            }
            ids[j] = v.Id;
        }
        for (int i = 0; i < n; i++)
        {
            var v = B.Units[ids[i]]; var b = (FormBrain)v.Brain;
            int cols = Math.Min(5, reserved > 0 ? n + 1 : n), k = i + (reserved > 0 && i >= cols / 2 ? 1 : 0);
            float a = (k % cols - cols / 2) * (2 * w + 1), r = k / cols * (2 * h + 1);
            if (a == 0 && r == 0) continue;
            float gx = x + c * a - s * r, gz = z - s * a - c * r;
            // 桥头、窄路、工事旁优先保证原来的目的地可达。
            if (MathF.Abs(gx) > B.Edge || MathF.Abs(gz) > B.Edge || !B.Nav.Stand(gx, gz, .7f) || Barred(x, z, gx, gz)) continue;
            v.Order.X = b._rx = gx; v.Order.Z = b._rz = gz;
        }
    }
    void Seek()
    {
        if (_rq == 0) return; int k = _rq; _rq = 0; var P = B.Nav.Route(Cl, U.X, U.Z, _rx, _rz, MathF.Min(U.Hw, 16)); _pathV = B.Nav.Version; if (k == 1) { _path = P; _pi = 0; } else { _ap = P; _ai = 0; _apx = _rx; _apz = _rz; _apT = B.T + .5f * B.M.Rnd[U.O]; }
    }
    void March(ref float gx, ref float gz, ref float gd)
    {
        var u = U; var o = u.Order; if (_pathV != B.Nav.Version && B.T - _planT > 3) { _rq = 1; _rx = o.X; _rz = o.Z; _planT = B.T; } if (_pi >= _path.Count) _pi = _path.Count - 1; var p = _path[_pi]; bool last = _pi == _path.Count - 1; gx = p.X; gz = p.Z; float d = M0.Hyp(gx - u.X, gz - u.Z);
        if (d < (last ? .6f : p.G != null || _path[_pi + 1].G != null ? 2 : 9))               // 桥头、门口要走到正中间再拐
       
        {
            if (last) { u.X = gx; u.Z = gz; _path = null; _rq = 0; bool g = o.T == Ord.Garrison; Stop(); u.Want = o.Dir; gx = float.NaN; if (g) Arrive(o); return; }
            p = _path[++_pi]; last = _pi == _path.Count - 1; gx = p.X; gz = p.Z; d = M0.Hyp(gx - u.X, gz - u.Z);
        }
        if (last && d < (u.Form == Form.Column ? 2 : MathF.Max(18, u.Hw * 1.5f))) gd = o.Dir;
    }
    // 去打人：目标老在动，路线每 7 秒重算。返回 true 表示先去 (ax,az)
    bool Way(float gx, float gz, out float ax, out float az)
    {
        ax = gx; az = gz; float d = M0.Hyp(gx - U.X, gz - U.Z); if (_rq == 0 && (_ap == null || M0.Hyp(_apx - gx, _apz - gz) > MathF.Max(10, d * .18f) || B.T - _apT > 7)) { _rq = 2; _rx = gx; _rz = gz; } if (_ap == null) return false;
        while (_ai < _ap.Count - 1 && M0.Hyp(_ap[_ai].X - U.X, _ap[_ai].Z - U.Z) < (_ap[_ai].G != null || _ap[_ai + 1].G != null ? 2 : 8)) _ai++; Narrow(_ap, _ai); if (_ai >= _ap.Count - 1) return false; ax = _ap[_ai].X; az = _ap[_ai].Z; return true;
    }
    float MaxV()
    {
        var u = U; float v = u.Horse ? (u.Charge || Kite > 0) && u.Run ? 8.6f : u.Run ? 5.6f : 2.6f : u.Charge && u.Run ? 3.9f : u.Run ? 3.4f : u.Form == Form.Column ? 2.0f : u.Form == Form.Skirm ? 2.2f : 1.75f; v *= K.Spd > 0 ? K.Spd : 1; if (u.Form == Form.Square) v = .5f; v *= (1 - .35f * u.Fat) * (1 - .55f * Sn);
        var L = B.L; var (s, c) = MathF.SinCos(u.Dir); float sl = (L.Y(u.X + s * 4, u.Z + c * 4) - L.Y(u.X, u.Z)) / 4; return v * Math.Clamp(1 - 1.6f * sl, .55f, 1.12f) * _gv * (1 - .12f * MathF.Min(1, L.CropAt(u.X, u.Z)));
    }

    // ---------- 走过的路：掉队的人顺着脚印追 ----------
    readonly float[] _bx = new float[64], _bz = new float[64]; int _bn;
    void Crumb() { int k = _bn - 1 & 63; if (_bn == 0 || M0.Hyp(_bx[k] - U.X, _bz[k] - U.Z) > 5) { _bx[_bn & 63] = U.X; _bz[_bn & 63] = U.Z; _bn++; } }

    // 纵队行军时每排各有一个坐标系，在自己走到的那一点上，队伍沿路线弯过去
    struct Fr { public float X, Z, D, C, S, Wx, Wz, Om, Oz; public int T; }
    Fr[] _fr = []; float[] _tx, _tz; int _tn;
    void At(bool fw, float s, out float x, out float z)
    {
        x = U.X; z = U.Z; float dx = 0, dz = 0; if (fw)
        {
            int n = _path != null ? _path.Count - _pi : float.IsNaN(_gx) ? 0 : 1; for (int i = 0; i < n; i++) { float bx = _path != null ? _path[_pi + i].X : _gx, bz = _path != null ? _path[_pi + i].Z : _gz, l = M0.Hyp(bx - x, bz - z); if (l < 1e-3f) continue; dx = (bx - x) / l; dz = (bz - z) / l; if (s <= l) { x += dx * s; z += dz * s; return; } s -= l; x = bx; z = bz; }
            if (dx == 0 && dz == 0) { dx = MathF.Sin(U.Dir); dz = MathF.Cos(U.Dir); } x += dx * s; z += dz * s; return;
        }
        for (int i = _tn - 1; i >= 0 && i > _tn - 128; i--) { float bx = _tx[i & 127], bz = _tz[i & 127], l = M0.Hyp(bx - x, bz - z); if (l < 1e-3f) continue; dx = (bx - x) / l; dz = (bz - z) / l; if (s <= l) { x += dx * s; z += dz * s; return; } s -= l; x = bx; z = bz; }
        if (dx == 0 && dz == 0) { dx = -MathF.Sin(U.Dir); dz = -MathF.Cos(U.Dir); } x += dx * s; z += dz * s;
    }
    bool Rows(float wx, float wz)
    {
        if (U.Form != Form.Column || U.State != UState.Ok) { _tn = 0; return false; } _tx ??= new float[128]; _tz ??= new float[128]; var (s, c) = MathF.SinCos(U.Dir); int k = _tn - 1 & 127;
        if (_tn == 0) for (int q = 30; q >= 0; q--) { _tx[_tn & 127] = U.X - s * q; _tz[_tn++ & 127] = U.Z - c * q; } else if (M0.Hyp(U.X - _tx[k], U.Z - _tz[k]) > .8f) { _tx[_tn & 127] = U.X; _tz[_tn++ & 127] = U.Z; if (_tn > 1 << 20) _tn -= 1 << 19; }
        if (!_snake || SN == 0) return false; int F = Math.Max(1, U.Files), n = (SN + F - 1) / F; if (_fr.Length < n) _fr = new Fr[n + 4]; float w = MathF.Min(3.2f, U.Hw * .6f), sp = M0.Hyp(wx, wz);
        for (int r = 0; r < n; r++)
        {
            float oz = S[r * F].B; void On(float q, out float x, out float z) => At(q >= 0, MathF.Abs(q), out x, out z); On(oz, out float px, out float pz); On(oz + w, out float ax, out float az); On(oz - w, out float bx, out float bz); ref var f = ref _fr[r];
            float d = M0.Hyp(ax - bx, az - bz) > .4f ? MathF.Atan2(ax - bx, az - bz) : U.Dir; f.Om = f.T == B.Tick - 1 ? Math.Clamp(M0.Wrap(d - f.D) / C.DT, -.5f, .5f) : 0; f.T = B.Tick; f.X = (px + (ax + bx) / 2) / 2; f.Z = (pz + (az + bz) / 2) / 2; f.D = d; (f.S, f.C) = MathF.SinCos(d); f.Wx = f.S * sp; f.Wz = f.C * sp; f.Oz = oz;
        }
        return true;
    }

    // ---------- 绕路 ----------
    // 两点之间有没有深水、城墙、院墙隔着（房子另算，见 Skirt）
    bool Barred(float x0, float z0, float x1, float z1)
    {
        float dx = x1 - x0, dz = z1 - z0, d = M0.Hyp(dx, dz); bool hz = false; int h = Math.Max(1, (int)(d / 12)); for (int i = 0; i <= h && !hz; i++) hz = Q.Hz(x0 + dx * i / h, z0 + dz * i / h); if (!hz) return false; var L = B.L;
        int n = Math.Max(1, (int)MathF.Ceiling(d / 2.6f)); for (int i = 1; i <= n; i++) if (L.Wet(x0 + dx * i / n, z0 + dz * i / n)) return true;
        for (int i = 0; i <= h; i++) foreach (int b in L.BoxesAt(x0 + dx * i / h, z0 + dz * i / h)) { var q = L.Boxes[b]; if (q.Bar && q.Lo <= 0 && !q.Gone && q.Slab(x0, z0, x1, z1, .2f)) return true; }
        foreach (var f in L.D.Forts)
        {
            if (MathF.Max(x0, x1) < f.X0 || MathF.Min(x0, x1) > f.X1 || MathF.Max(z0, z1) < f.Z0 || MathF.Min(z0, z1) > f.Z1) continue;
            for (int s = 0; s < 4; s++) { bool zs = (s & 1) == 0; float w = s switch { 0 => f.Z1, 1 => f.X1, 2 => f.Z0, _ => f.X0 }, a = zs ? z0 : x0, v = zs ? dz : dx; if (MathF.Abs(v) < 1e-5f) continue; float t = (w - a) / v; if (t < 0 || t > 1) continue; float p = zs ? x0 + dx * t - f.X : z0 + dz * t - f.Z; if (MathF.Abs(p) > (zs ? f.X1 - f.X0 : f.Z1 - f.Z0) / 2 || L.FortOpen(f.I, s, p)) continue; return true; }
        }
        return false;
    }
    // 被房子挡着：先走到能看见目的地的墙角
    bool Skirt(float x, float z, float tx, float tz, float m, out float wx, out float wz)
    {
        wx = wz = 0; var L = B.L; float d = M0.Hyp(tx - x, tz - z), s = MathF.Min(1, 16 / MathF.Max(.01f, d)), bx = x + (tx - x) * s, bz = z + (tz - z) * s; Box H = null; float hd = 1e9f; for (int k = 0; k < 3 && H == null; k++) foreach (int b in L.BoxesAt(x + (bx - x) * k * .5f, z + (bz - z) * k * .5f)) { var q = L.Boxes[b]; if (q.Lo > 0 || q.Gone || !q.Slab(x, z, bx, bz, m * .7f)) continue; float e = M0.Hyp(x - q.X, z - q.Z); if (e < hd) { hd = e; H = q; } }
        if (H == null) return false; float a = x - H.X, c = z - H.Z, ux = H.C * a - H.S * c, uz = H.S * a + H.C * c, p = tx - H.X, r = tz - H.Z, vx = H.C * p - H.S * r, vz = H.S * p + H.C * r, w = H.W + m + .5f, dd = H.D + m + .5f, bd = 1e9f, X0 = 0, Z0 = 0;
        for (int k = 0; k < 4; k++) { float X = (k & 1) == 0 ? w : -w, Z = (k & 2) == 0 ? dd : -dd, l = M0.Hyp(X - ux, Z - uz); if (l < .9f) continue; float cr = MathF.Abs(X + ux) / 2 < H.W + m * .6f && MathF.Abs(Z + uz) / 2 < H.D + m * .6f ? 200 : 0, c2 = MathF.Abs(X + vx) / 2 < H.W && MathF.Abs(Z + vz) / 2 < H.D ? 12 : 0, D = l + M0.Hyp(X - vx, Z - vz) + cr + c2; if (D < bd) { bd = D; X0 = X; Z0 = Z; } }
        if (bd > 1e8f) return false; wx = H.X + H.C * X0 + H.S * Z0; wz = H.Z - H.S * X0 + H.C * Z0; return true;
    }
    int _own;
    // 一个人怎么走到 (tx,tz)：直走返回 false；要绕返回 true 和下一步的地点。结果留用几刻
    bool Via(ref Fm f, float rn, float x, float z, float tx, float tz, out float wx, out float wz, float oz = float.NaN)
    {
        wx = f.Vx; wz = f.Vz; int T = B.Tick; if (f.Vt > T) { if (f.Vk == 0) return false; if (f.Vk == 2 || M0.Hyp(wx - x, wz - z) > 1.1f) return true; f.Vt = 0; } float d = M0.Hyp(tx - x, tz - z), m = U.Horse ? .9f : .55f; if (f.Own > 0) { if (_own >= 2) { f.Vt = T + 3; f.Vk = 2; return true; } _own++; f.Own--; var P = B.Nav.Route(Cl, x, z, tx, tz, 0, null, false); int k = 0; while (k < P.Count - 1 && M0.Hyp(P[k].X - x, P[k].Z - z) < 1.6f) k++; Keep(ref f, wx = P[k].X, wz = P[k].Z, 50); return true; } if (d < 20 && !Q.Hz(x, z)) { f.Vt = T + 10; f.Vk = 0; return false; }
        if (!Barred(x, z, tx, tz)) { if (Skirt(x, z, tx, tz, m, out wx, out wz)) { Keep(ref f, wx, wz, 8); return true; } f.Vt = T + 6 + (int)(rn * 8); f.Vk = 0; return false; }
        if (!float.IsNaN(oz)) for (int n = 0; n < 16; n++) // 纵队里：沿着队伍的路线，从自己那一排往后找，第一个看得见的点
            {
                float s = oz - n * (n < 5 ? 2.2f : 4); At(s >= 0, MathF.Abs(s), out float bx, out float bz); float e = M0.Hyp(bx - x, bz - z); if (e < 1.6f) { if (n == 0) { f.Vt = T + 6; f.Vk = 0; return false; } s = oz - (n - 1) * (n < 6 ? 2.2f : 4); At(s >= 0, MathF.Abs(s), out wx, out wz); Keep(ref f, wx, wz, 10); return true; } if (Barred(x, z, bx, bz)) continue; if (Skirt(x, z, bx, bz, m, out wx, out wz)) Keep(ref f, wx, wz, 8); else { float a = MathF.Atan2(bx - x, bz - z), g = Math.Clamp((rn - .5f) * 3, -1.2f, 1.2f), X = bx + MathF.Cos(a) * g, Z = bz - MathF.Sin(a) * g; if (B.L.Wet(X, Z)) { X = bx; Z = bz; } Keep(ref f, wx = X, wz = Z, 10); } return true;
            }
        for (int q = _bn - 1, n = 0; q >= 0 && q > _bn - 64 && n < 46; q -= q > _bn - 12 ? 1 : 2, n++) // 顺着队伍走过的路追上去：找最新的、看得见的脚印
        {
            float bx = _bx[q & 63], bz = _bz[q & 63]; if (M0.Hyp(bx - x, bz - z) < 2.4f) { if (q == _bn - 1) { f.Vt = T + 10; f.Vk = 2; } else Keep(ref f, wx = _bx[q + 1 & 63], wz = _bz[q + 1 & 63], 12); return true; } if (Barred(x, z, bx, bz)) continue; // 站在脚印上就去下一个脚印；已经是最新的，位置还是过不去，就等队伍再往前走
            float a = MathF.Atan2(bx - x, bz - z), e = Math.Clamp((rn - .5f) * 5, -2.2f, 2.2f), X = bx + MathF.Cos(a) * e, Z = bz - MathF.Sin(a) * e; if (B.L.Wet(X, Z)) { X = bx; Z = bz; } if (Skirt(x, z, X, Z, m, out wx, out wz)) Keep(ref f, wx, wz, 8); else Keep(ref f, wx = X, wz = Z, 12); return true;
        }
        if (_own < 2) { _own++; var P = B.Nav.Route(Cl, x, z, tx, tz, 0, null, false); float X = P.Count > 0 ? P[0].X : tx, Z = P.Count > 0 ? P[0].Z : tz; Keep(ref f, wx = X, wz = Z, M0.Hyp(X - x, Z - z) > 14 ? 44 : 16); return true; }
        f.Vt = T + 4; f.Vk = 0; return false;
    }
    void Keep(ref Fm f, float x, float z, int w) { f.Vt = B.Tick + w; f.Vk = 1; f.Vx = x; f.Vz = z; }

    // ---------- 每个人自己走路：身体朝哪就往哪走，从不横着滑 ----------
    // 远了转身走，只差一步半步就挪，差得不多就懒得动
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public override void Men()
    {
        var u = U; if (u.N < 1) return; var M = B.M; float t = B.T, dt = C.DT; int tick = B.Tick; _own = 0; bool rout = u.State == UState.Rout; if (!rout) { if (_needForm && tick % 16 == u.Id % 16) { _needForm = false; CloseUp(); } if (u.Speed < .15f && u.Still > .4f && !Garr) Fit(); if ((_asg & 1) != 0 || (_asg & 2) != 0) Assign((_asg & 2) != 0 || u.Horse); if ((_asg & 4) != 0) Call(); } _asg = 0; Seek();
        float wx = (u.X - (float.IsNaN(_lx) ? u.X : _lx)) / dt, wz = (u.Z - (float.IsNaN(_lx) ? u.Z : _lz)) / dt, om = M0.Wrap(u.Dir - _ld) / dt; _lx = u.X; _lz = u.Z; _ld = u.Dir; if (wx * wx + wz * wz > 200 || MathF.Abs(om) > 1.3f || rout) wx = wz = om = 0; wx = _wx += (wx - _wx) * .29289f; wz = _wz += (wz - _wz) * .29289f; float us = M0.Hyp(wx, wz); if (us > .3f) { if (!_going) { _going = true; _goT = t; } } else if (us < .12f) _going = false;
        bool cav = u.Horse, pk = u.Pike && !rout, gar = u.Form == Form.Garrison, sq = u.Form == Form.Square, sk = u.Form == Form.Skirm; bool close = false; Unit veh = null; float vd = 1e9f; foreach (var c in u.Near) { var e = c.E; if (!e.Here || e.Cls == Cls.Air) continue; float d = M0.Hyp(e.Px - u.X, e.Pz - u.Z) - u.Hw - (e.Veh != null ? e.Veh.Hl : e.Hw); if (d < 16) { if (e.Veh != null) { if (d < vd) { vd = d; veh = e; } } else close = true; } } _close = close || veh != null;
        bool seek = (u.Charge || u.Engaged > 0) && !rout, fast = u.Run && (u.Charge || Kite > 0), ride = u.HorseArcher; float vm = (rout ? cav ? 7.5f : 3.5f : cav ? fast ? 9.6f : u.Run ? 6.6f : 3.4f : u.Run ? 4.5f : 2.7f) * (1 - .3f * u.Fat); int eng = 0, cnt = 0, mov = 0, jam = 0; float dis = 0;
        // 站定了、附近没人：六刻里歇五刻
        if (!_close && u.Still > 4 && !rout && !_needForm && !_mov && !(_ndT > t) && House < 0 && (tick + u.Id) % 6 != 0) { _dis *= .98f; _eng = 0; return; }
        if (House >= 0) { MenHouse(ref eng, ref dis, ref cnt); goto done; }
        // 旧式骑枪在冲锋时按阵形约定的 3.4 米出手。指定用武器全长的骑枪只在首击前架起，随后回到普通骑兵距离。
        bool lance = cav && K.Lance && ChT > 0;
        var pole = lance && P.Melee2 >= 0 ? B.Ph.Melees[P.Melee2] : null;
        float rideReach = lance && pole is not { FullReach: true } ? 3.4f : 2.7f;
        bool RF = Rows(wx, wz); var (s0, c0) = MathF.SinCos(u.Dir); int RN = Math.Max(1, u.Files); var tv = Tv; var flow = rout ? _flow : null; var fac = B.Fac[u.Fac]; float home = MathF.Atan2(fac.HomeX - u.X, fac.HomeZ - u.Z); if (MathF.Abs(fac.HomeX) + MathF.Abs(fac.HomeZ) < 1) home = fac.HomeDir + C.PI;
        float fa = 0; if (u.Tgt != null && u.Tgt.N > 0 && !sq && !gar && !cav && us < .2f && u.Engaged <= 0) { float a = Math.Clamp(M0.Wrap(MathF.Atan2(u.Tgt.X - u.X, u.Tgt.Z - u.Z) - u.Dir), -.6f, .6f); if (MathF.Abs(a - _fa) > .1f) _fa = a; fa = _fa; } else _fa = 0;
        var tg = u.Order.T == Ord.Attack && u.Order.Target >= 0 ? B.Units[u.Order.Target] : null; bool storm = u.Charge && tg != null && tg.Form == Form.Garrison, loose = u.Charge && tg != null && tg.Form == Form.Loose; float R = seek && !sq && !gar ? cav || storm ? 11 : loose ? 16 : 7 : cav ? 2.9f : gar ? 4.4f : pk ? 3.7f : 2.2f;
        float JX = cav ? .5f : sk ? .7f : gar ? .2f : sq ? .12f : .2f, JZ = cav ? .9f : sk ? .9f : gar ? 0 : sq ? .12f : .3f, T0 = cav ? .6f : sk ? .8f : sq ? .2f : .26f, T1 = cav ? .5f : sk ? .9f : sq ? .14f : .24f, W0 = (sq || gar ? .3f : 1) * (u.Run || u.Charge || close ? .45f : 1) * (cav ? .6f : 1), turnV = cav ? .10557f : .17538f;
        bool wall = SWall(U), low = u.Low && !cav, over = !wall && t - _arrT < 4 && u.Engaged <= 0 && !rout && us < 1.2f; var near = u.Near.Count > 0 ? u.Near[0] : default; bool horseNear = pk && u.Speed < .3f && near.E != null && near.E.Horse && near.D < 95, guard = u.Charge || u.Engaged > 0 || pk && near.E != null && near.D < 60 || K.Wall && near.E != null && near.D < 150 && wall, ready = u.Tgt != null || near.E != null && near.D < 190 && near.L, kneelR = Gun && !cav && u.Form == Form.Line && u.Ranks >= 3 && u.Still > 2.5f && u.Tgt != null && u.Engaged <= 0;
        for (int i = 0; i < u.N0; i++)
        {
            int m = u.O + i; if (M.Alive[m] != 1) continue; cnt++; ref var f = ref F[i]; float x = M.X[m], z = M.Z[m], rn = M.Rnd[m], dir = M.Dir[m]; int prev = f.Hit == 1 ? M.Foe[m] : -1; f.Hit = 0; if (M.Stun[m] > t) { M.V[m] = 0; f.Mo = 0; M.Foe[m] = -1; M.Set(m, Do.Idle, t); mov++; continue; } if (M.In[m] >= 0) { Indoors(i, m, ref f, rout, ref eng); _doors = true; mov++; continue; }
            var cs = M.St[m]; int mo = f.Mo, W1 = mo; float hd = 0, q = 0, td = u.Dir, d = 0, dx = 0, dz = 0; bool hit = false, own = false; int foe = M.Foe[m];
            if (!close) foe = -1; else if ((tick + m) % (foe >= 0 ? 4 : 6) == 0) foe = FoeNear(m, x, z, R); if (foe >= 0 && M.Alive[foe] == 0) foe = -1; M.Foe[m] = foe;
            ref var p = ref S[f.S < SN ? f.S : 0];
            if (rout)
            {
                hd = flow != null && flow.Ahead(x, z, out float ax, out float az) ? MathF.Atan2(ax - x, az - z) : home; hd += ((rn - .5f) * .8f + MathF.Sin(t * .45f + rn * 50) * .22f) * (Q.Hz(x, z) ? .4f : 1); q = vm * f.Spd; W1 = 1; if (foe >= 0 && M.Sw[m] > 0) M.Sw[m] -= dt;
            }
            else
            {
                float c = c0, s = s0, bx = u.X, bz = u.Z, bd = u.Dir, vx = wx, vz = wz, vo = om, oz = 0; if (RF) { ref var k = ref _fr[Math.Min(_fr.Length - 1, (f.S < SN ? f.S : 0) / RN)]; c = k.C; s = k.S; bx = k.X; bz = k.Z; bd = k.D; vx = k.Wx; vz = k.Wz; vo = k.Om; oz = k.Oz; }
                float a = p.A + f.Jx * JX, b = p.B - oz + f.Jz * JZ; if (us > .5f && !sq) b += (MathF.Sin(t * .33f + p.A * (cav ? .16f : .24f) + u.Id * 2.1f) * .5f + MathF.Sin(t * .55f + rn * 40) * .24f) * (cav ? 1.7f : sk ? 1.6f : 1); dx = bx + c * a + s * b - x; dz = bz - s * a + c * b - z; d = M0.Hyp(dx, dz); td = bd + p.Ang + fa; bool hold = t < f.Dl; if (hold) td = dir;
                if (low) { own = true; W1 = 0; } else if (cs == Do.Throw) { own = true; W1 = 0; if (ThE != null) td = MathF.Atan2(ThE.X - x + (rn - .5f) * ThE.Hw, ThE.Z - z); f.Tw = 1; }
                else if (foe >= 0)
                {
                    float ex = M.Px[foe] - x, ez = M.Pz[foe] - z; var ef = B.Units[M.Un[foe]]; float rad = M.Mnt[foe] == Mount.Elephant ? 1.7f : M.Mnt[foe] == Mount.Chariot ? 1.6f : 0, e = MathF.Max(.1f, M0.Hyp(ex, ez) - rad), reach = cav ? f.Chg != 0 && pole is { FullReach: true } ? pole.Reach : rideReach : gar || ef.Form == Form.Garrison ? 3.4f : pk ? 3.5f : u.Spear ? 2.25f : 1.95f;
                    if (e < reach && MathF.Abs(M.Py[foe] - M.Py[m]) < 2.6f && Q.In[foe] < 0)
                    {
                        eng++; hit = own = true; f.Hit = 1; td = MathF.Atan2(ex, ez);
                        // 对疾驰的战车，换目标后要重新抬手。按 Act.Fight 对准挥击时刻，已经架好的枪矛不必等。
                        // Vx、Vz 是上次碰撞结算后的速度，别队在这一阶段正改 V。
                        if (ef.Big == BigK.Chariot && foe != prev && !pk && !(u.Spear && u.Still > 2.5f)
                            && M0.Hyp(M.Vx[foe], M.Vz[foe]) > 2.2f) M.Sw[m] = MathF.Max(M.Sw[m], .42f);
                        if (cav && u.Charge && u.Speed > 4 && !B.Bodies.Refusing(m)) { W1 = 1; hd = u.Dir; q = vm; }
                        else { if (W1 == 1) W1 = 0; f.Tw = 1; if (!cav && !gar && f.Ng <= 0 && M.Sw[m] > .75f) { if (e < (pk ? 1.6f : .8f) && rn * 31 % 1 < .7f) { W1 = 5; f.Ng = .35f; } else if (e > (pk ? 3.1f : 1.45f) && ef.Form != Form.Garrison) { W1 = 2; f.Ng = .3f; } } }
                    }
                    else if (seek && !sq && !gar &&
                        (ef.Brain is not FormBrain || ef.Form == Form.Garrison || Q.In[foe] >= 0 ||
                         CanStepOut(p, u, dx, dz, ex, ez, c, s, reach)))
                    {
                        own = true; if (e < 4) eng++; W1 = 1; hd = MathF.Atan2(ex, ez); q = MathF.Min(vm, e * 1.6f + u.Speed * .55f); float gx = M.Px[foe], gz = M.Pz[foe]; if (Q.In[foe] >= 0) { var n = B.L.Now(Q.In[foe]); var g = n == null ? null : Rooms.Entry(n, x, z, 0, 0, true, out _); if (g != null && !cav) { Rooms.Out(n.H, g, 0, out gx, out gz); hd = MathF.Atan2(gx - x, gz - z); float gd = M0.Hyp(gx - x, gz - z); q = MathF.Min(vm, gd * 1.6f + .5f); if (gd < 1.5f) { f.Hit = 3; _doors = true; if (gd < .5f) { W1 = 0; td = hd; } } } else { W1 = 0; q = 0; td = hd; } } else if (ef.Form == Form.Garrison) { if (!Storm(ef, x, z, ref gx, ref gz)) { W1 = 0; q = 0; td = hd; } else { hd = MathF.Atan2(gx - x, gz - z); q = MathF.Min(vm, M0.Hyp(gx - x, gz - z) * 1.6f + .5f); } }
                        if (W1 == 1 && e > 2.4f && Via(ref f, rn, x, z, gx, gz, out float w1, out float w2)) { if (f.Vk == 2) q = MathF.Min(q, 1); else { hd = MathF.Atan2(w1 - x, w2 - z); q = vm; } }
                    }
                }
                else if (veh != null && seek && !sq && !gar && Hull(veh, x, z, out float hx, out float hz) is var hdv && hdv < 14)
                {
                    own = true; float ex = hx - x, ez = hz - z; td = MathF.Atan2(ex, ez); if (hdv < 1.3f) { hit = true; f.Hit = 2; eng++; if (W1 == 1) W1 = 0; f.Tw = 1; } else { W1 = 1; hd = td; q = vm; } // 车：围上去撬、捅
                }
                if (!hit) dis += MathF.Min(8, own ? 1 : d); if (d > 2) jam++;
                if (!own)
                {
                    bool via = false; float w1 = 0, w2 = 0; if (d > 1.1f && !(d < 6 && us > .3f && !Q.Hz(x, z))) via = Via(ref f, rn, x, z, x + dx, z + dz, out w1, out w2, RF ? p.B : float.NaN); float sx = vx + vo * (c * b - s * a), sz = vz - vo * (c * a + s * b), sv = M0.Hyp(sx, sz); bool busy = !ride && (cs == Do.Fire || cs == Do.Aim && us < .3f);
                    if (via && f.Vk == 2) { if (W1 == 1) W1 = 0; }
                    else if (via) { W1 = 1; hd = MathF.Atan2(w1 - x, w2 - z); q = vm; }
                    else if (busy) W1 = 0;
                    else if (hold) { if (W1 == 1 && M.V[m] > .05f) { hd = dir; q = M.V[m] * .97f; } else if (W1 == 1) W1 = 0; } // 口令还没传到：站着的接着站，走着的再走两步
                    else if (!sq && sv > .3f && (W1 == 1 || (us > .3f ? t - _goT > rn * .6f || d > .9f : d > .55f))) // 跟着队伍走：盯着自己前面的位置，走偏了就斜过去一点，走快了就慢下来等
                    {
                        W1 = 1; float g = cav ? .55f : .8f, ux = sx + dx * g, uz = sz + dz * g, al = (ux * sx + uz * sz) / sv; if (al < sv * .35f && d < 4) { hd = MathF.Atan2(sx, sz); q = MathF.Max(0, al); } else { hd = MathF.Atan2(ux, uz); q = MathF.Min(MathF.Max(vm, sv * 1.15f), M0.Hyp(ux, uz)) * (cav ? 1 : .97f + .06f * rn); }
                    }
                    else if (W1 == 1) { float h = MathF.Atan2(dx, dz); if (d < (cav ? .5f : .17f) || d < (cav ? 1.4f : .45f) && MathF.Abs(M0.Wrap(h - dir)) > 1.1f) W1 = 0; else { hd = h; float e = u.Run || sq && d > 2 ? vm : d > 11 && !cav ? MathF.Max(vm, 3.25f) : d > 9 ? MathF.Max(vm, cav ? 4.6f : 0) : d > 4 || gar ? MathF.Min(vm, cav ? 3 : 2.3f) : cav ? 2.2f : 1.45f; q = MathF.Min(sq && d > 2 ? MathF.Max(vm, 4) : e, MathF.Max(cav ? 1.1f : .7f, d * (cav ? .9f : 1.25f))) * M.Pc[m]; } }
                    else if (f.Ng <= 0)
                    {
                        if (W1 >= 2) { var (sn, cn) = MathF.SinCos(dir); float ef = dx * sn + dz * cn, el = dx * cn - dz * sn, e = W1 == 2 ? ef : W1 == 3 ? el : W1 == 4 ? -el : -ef; if (d > 1.7f) W1 = 1; else if (e < .05f) { W1 = 0; f.Wt = -.12f - .4f * (rn * 7.7f % 1); } }
                        else if (d > T0 + T1 * (rn * 5.3f % 1)) { f.Wt += dt; if (f.Wt > (.08f + 1.25f * (rn * 11.9f % 1)) * W0) { f.Wt = 0; if (cav || d > 1.25f) W1 = 1; else { var (sn, cn) = MathF.SinCos(dir); float ef = dx * sn + dz * cn, el = dx * cn - dz * sn; W1 = MathF.Abs(el) > MathF.Abs(ef) * 1.1f ? el > 0 ? 3 : 4 : ef > 0 ? 2 : 5; } } }
                        else f.Wt = 0;
                    }
                }
            }
            // 迈步
            if (f.Ng > 0) { f.Ng -= dt; if (f.Ng <= 0 && W1 >= 2) W1 = 0; }
            float V = M.V[m], nx = x, nz = z; if (W1 == 1)
            {
                float da = M0.Wrap(hd - dir), tr = cav ? V > 5 ? .085f : V > 2 ? .11f : .13f : V > 2.6f ? .15f : .18f; dir = M0.Wrap(dir + Math.Clamp(da * .40839f, -tr, tr)); da = MathF.Abs(M0.Wrap(hd - dir)); float k = da < .4f ? 1 : da > 1.25f ? 0 : (1.25f - da) / .85f; if (cav && V > 3) k = MathF.Max(k, .45f); V += (q * k - V) * (!cav && q * k < V ? .25838f : turnV); if (q == 0 && V < .12f) V = 0; nx += MathF.Sin(dir) * V * dt; nz += MathF.Cos(dir) * V * dt;
            }
            else
            {
                float da = M0.Wrap(td - dir); if (W1 != 0) { dir = M0.Wrap(dir + Math.Clamp(da * .2929f, -.065f, .065f)); float sp = (W1 == 2 ? .85f : W1 == 5 ? .66f : .55f) * M.Pc[m] * (sq && us > .2f ? 1.35f : 1); if (mo == 1) V = MathF.Min(V, .3f); V += (sp - V) * .2254f; float h = dir + (W1 == 2 ? 0 : W1 == 3 ? C.PI / 2 : W1 == 4 ? -C.PI / 2 : C.PI); nx += MathF.Sin(h) * V * dt; nz += MathF.Cos(h) * V * dt; }
                else
                {
                    if (MathF.Abs(da) > (f.Tw > 0 ? .03f : .13f)) { f.Tw += dt; float tr = cav ? .1f : .135f; if (hit || f.Tw > .5f * (rn * 23.1f % 1)) dir = M0.Wrap(dir + Math.Clamp(da * .36754f, -tr, tr)); mov++; } else f.Tw = 0;
                    if (V > 0) { V *= cav ? V < 3.6f ? .7746f : .8832f : .70711f; if (V < .1f) V = 0; if (mo < 2) { nx += MathF.Sin(dir) * V * dt; nz += MathF.Cos(dir) * V * dt; } else V = 0; }
                }
            }
            if (W1 != 0 || V > 0) { mov++; float mx = (cav ? 8.8f : 4.3f) * MathF.Max(.3f, tv[B.L.At(nx, nz)]); if (V > mx) V += (mx - V) * .2254f; }
            // 迈了两三步还在原地：前头挤满了，先站住，过几秒再试。卡在两座房子的夹缝里：自己单独寻一条路
            if (W1 == 1 && !rout && !hit) { if ((f.Bk += dt) > 2.2f + rn) { if (M0.Hyp(nx - f.Bx, nz - f.Bz) < .8f) { if (f.Vk != 0) { f.Own = 3; f.Vt = 0; } else if (us < .2f && !seek) { W1 = 0; V = 0; f.Ng = 3 + 6 * rn; } } f.Bk = 0; f.Bx = nx; f.Bz = nz; } } else { f.Bk = 0; f.Bx = nx; f.Bz = nz; }
            f.Mo = (byte)W1; M.V[m] = V; M.X[m] = nx; M.Z[m] = nz; M.Dir[m] = dir;
            // 给画面看的动作、姿势、盾
            bool go = W1 == 1 && V > .3f, kn = !go && W1 == 0 && p.R == 0 && (sq || horseNear || kneelR); M.SetPose(m, low && !go ? u.Pinned ? Pose.Prone : Pose.Crouch : kn ? Pose.Crouch : Pose.Stand, t); if (M.Shield[m] > 0) M.ShAt[m] = rout ? ShieldAt.Slung : wall && !go ? ShieldAt.Locked : over && p.R > 0 && !go ? ShieldAt.Over : cs is Do.Throw or Do.Melee && t - M.HitT[m] < .35f ? ShieldAt.Away : ShieldAt.Front;
            if (cs == Do.Throw) continue; if (cs is Do.Aim or Do.Fire) { if (go && !ride) M.Set(m, Do.March, t); continue; } if (cs == Do.Melee && foe >= 0 && V < 1.2f && t - M.HitT[m] < 1.2f) continue;
            M.Set(m, go ? cav ? V > 7 ? u.Charge && !rout ? Do.Charge : Do.Gallop : V > 3.6f ? Do.Run : Do.March : V > 2.9f ? u.Charge && !rout ? Do.Charge : Do.Run : Do.March : W != null && M.Load[m] == 0 && !u.Spent && !rout && u.Engaged <= 0 && u.Speed < .3f && W1 == 0 ? Do.Reload : cav ? Do.Idle : kn ? Do.Kneel : guard ? Do.Guard : ready ? Do.Ready : Do.Idle, t);
        }
        done: _mov = mov > 0; _dis = cnt > 0 ? dis / cnt : 0; _eng = eng > MathF.Max(2, cnt * .03f) || eng > 0 && eng >= cnt ? 1 : MathF.Max(0, _eng - dt * .7f); if (K.Sar) Mt = Math.Clamp(Mt + (_eng > 0 ? dt : -dt * .5f), 0, 30); if (rout) _eng = 0; else if (u.Still > 6 && _eng <= 0 && (_dis > (cav ? .8f : .5f) || jam > 0) && !gar && (tick + u.Id * 7) % 160 == 0) _asg |= 2;                               // 有人被同伴挡在外头进不来：整排挪一位，谁也不用横穿
    }

    // 后排照常补空位；只有接敌那一面的兵能离阵追上几步，走太远就先归队。够得着的随时都能打。
    static bool CanStepOut(in Slot p, Unit u, float dx, float dz, float ex, float ez, float c, float s, float reach)
    {
        float front = ex * s + ez * c, side = ex * c - ez * s;
        bool free = u.Horse || u.Form == Form.Skirm;
        if (!free && !(p.R == 0 && front > 0 || p.R == u.Ranks - 1 && front < 0 ||
              MathF.Abs(p.A) > u.Hw - .6f && side * p.A > 0)) return false;
        float x = ex - dx, z = ez - dz, r = reach + (u.Horse ? 5 : free ? 4 : 2.2f);
        return x * x + z * z < r * r && MathF.Abs(x * c - z * s) < r - 1;
    }

    // 离得最近的敌人。大象、战车从身边算起
    int FoeNear(int m, float x, float z, float R)
    {
        var M = B.M; float bd = R * R; int bj = -1; byte fac = U.Fac; bool inn = M.In[m] >= 0; foreach (int j in B.Grid.Around(x, z, R + 1.7f)) { float dx = M.Px[j] - x, dz = M.Pz[j] - z, d = dx * dx + dz * dz; if (d > (R + 1.7f) * (R + 1.7f)) continue; int un = M.Un[j]; if (un == U.Id || !B.Foe(fac, B.Units[un].Fac)) continue; if (M.Mnt[j] is Mount.Elephant or Mount.Chariot) { float q = MathF.Max(.1f, MathF.Sqrt(d) - 1.65f); d = q * q; } if (inn != Q.In[j] >= 0) d += 9; if (d < bd) { bd = d; bj = j; } } return bj;
    }
    // 离车壳多远，最近的那一点
    static float Hull(Unit e, float x, float z, out float hx, out float hz) { var v = e.Veh; var (s, c) = MathF.SinCos(v.Pdir); float dx = x - v.Px, dz = z - v.Pz, a = c * dx - s * dz, b = s * dx + c * dz, p = Math.Clamp(a, -v.Hw, v.Hw), q = Math.Clamp(b, -v.Hl, v.Hl); hx = v.Px + c * p + s * q; hz = v.Pz - s * p + c * q; return M0.Hyp(a - p, b - q); }
}
