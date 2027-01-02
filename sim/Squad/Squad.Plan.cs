using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 往哪边防、每个人占哪个掩体、走哪条路。全部在串行阶段
public sealed partial class SquadBrain
{
    int _pill = -1;
    // 敌人在哪个方向（单位向量）。没有敌情就朝 dir，再没有就朝战场中间
    void Threat(float x, float z, float dir, out float tx, out float tz)
    {
        float sx = 0, sz = 0; foreach (var e in B.Units)
        {
            if (e.N < 1 || e.State != UState.Ok || e.RideIn >= 0 || e.Cls == Cls.Air || !B.Foe(U, e) || B.Sight.Known(U.Fac, e) > 12) continue; float dx = e.X - x, dz = e.Z - z, d = M0.Hyp(dx, dz); if (d > 420 || d < 4) continue;
            float k = 1 / (d + 25) * (e.Cls == Cls.Gen ? .12f : e.Cls is Cls.Art or Cls.Veh || e.Charge && (e.Horse || e.Big != BigK.No) ? 1.5f : 1); sx += dx / d * k; sz += dz / d * k;
        }
        float w = .02f; if (!float.IsFinite(dir)) { dir = B.Fac[U.Fac].HomeDir; w = .004f; } sx += MathF.Sin(dir) * w; sz += MathF.Cos(dir) * w; float l = MathF.Max(1e-6f, M0.Hyp(sx, sz)); tx = sx / l; tz = sz / l;
    }
    int FoesIn(int h) { var n = L.Now(h); return n?.Foes(B, U.Fac) ?? 0; }
    // 大半人待在哪栋房子里，没有是 −1
    int HomeOf(Unit u)
    {
        int best = -1, bn = 0; for (int i = u.O; i < u.O + u.N0; i++) { int h = M.Alive[i] == 1 ? M.In[i] : -1; if (h < 0 || h == best) continue; int n = 0; for (int j = i; j < u.O + u.N0; j++) if (M.Alive[j] == 1 && M.In[j] == h) n++; if (n > bn) { bn = n; best = h; } if (bn * 2 > u.N) break; } return bn > 0 && bn >= u.N * .4f ? best : -1;
    }
    // 给 n 个人在 (x,z) 附近挑位置，写进 _pick，好的在前。house 是整班进的那栋房子
    void Plan(float x, float z, float tx, float tz, int n, float r, bool houses, out int house, bool gun = false)
    {
        house = -1; if (r < 0) r = Math.Clamp(9 + n * .95f, 10, 19); _pill = -1; Cv.Find(x, z, tx, tz, n, r, _free, _pick); if (!houses) return; int h = Rooms.At(L, x, z, .6f);
        if (h < 0 && _pick.Count < n * .6f && U.Cls == Cls.Inf)                                   // 附近没什么可躲的：九米以内的空房子也算掩体
        {
            float bd = 9; foreach (var q in L.D.Houses) { if (MathF.Abs(q.X - x) > q.R + 9 || MathF.Abs(q.Z - z) > q.R + 9 || q.Top != null || !Rooms.Livable(L, q.I) || L.Houses[q.I]?.Fire > .1f || FoesIn(q.I) > 0) continue; q.Local(x, z, out float a, out float b); float d = M0.Hyp(MathF.Max(0, MathF.Abs(a) - q.W / 2), MathF.Max(0, MathF.Abs(b) - q.D / 2)); if (d < bd) { bd = d; h = q.I; } }
        }
        if (h >= 0 && !(L.Houses[h]?.Fire > .2f)) { var now = L.Now(h); Func<int, bool> bad = now.Foes(B, U.Fac) > 0 ? k => now.Foes(B, U.Fac, k) > 0 : null; var o = new List<int>(n); if (Rooms.Berths(L, h, tx, tz, n, _free, o, gun, FloorPref == 1 ? 2 : FloorPref == 2 ? 1 : 0, bad) > 0 && (!gun || Cv.S[o[0]].K == CovK.Win)) { _pick.Clear(); _pick.AddRange(o); house = h; return; } }
        foreach (int b in L.BoxesAt(x, z)) if (L.Boxes[b].Pill >= 0 && L.Boxes[b].Has(x, z, .6f)) { var q = L.Boxes[b]; _pill = q.Pill; var o = new List<int>(n); Cv.Find(q.X, q.Z, tx, tz, n, 26, _free, o, true, false, -9); _pill = -1; o.RemoveAll(c => Cv.From(c) != Cover.Src.Pill || Cv.S[c].Ref != q.Pill); if (o.Count > 0) { _pick.Clear(); _pick.AddRange(o); } break; }
    }
    static bool Early(Sol s) => s.G != null && (s.G.T is Arms.Lmg or Arms.Tube || s.G.Heavy || s.G.T == Arms.Rifle && s.G.A.Sp >= 4.5f);     // 机枪手、狙击手、反坦克手先挑好位置
    // 给全班定位置。init 直接站过去；look 是下令时指定的朝向
    void Post(float x, float z, float dir, bool init = false, float r = -1, bool houses = true, bool look = false)
    {
        if (Mine) { PostGun(x, z, dir, init, look, !init); if (init) Stood(); return; } float tx, tz; if (look) { tx = MathF.Sin(dir); tz = MathF.Cos(dir); } else Threat(x, z, dir, out tx, out tz); for (int i = O; i < O + N0; i++) { Cv.Release(i); M.Foe[i] = -1; S[i - O].Slot = -1; } Plan(x, z, tx, tz, U.N, r, houses, out _hin); _gate = null; _gT = -9; Face = MathF.Atan2(tx, tz); if (init) U.Dir = Face;
        _ord.Clear(); for (int i = O; i < O + N0; i++) if (Up(i) && Early(S[i - O])) _ord.Add(i); int first = _ord.Count; for (int i = O; i < O + N0; i++) if (Up(i) && !Early(S[i - O])) _ord.Add(i); _spots.Clear(); int q = 0; for (; q < _ord.Count && _pick.Count > 0; q++)
        {
            int i = _ord[q], b = 0; if (q >= first) { float bd = 1e9f; for (int k = 0; k < _pick.Count; k++) { int c = _pick[k]; float d = M0.Hyp(Cv.S[c].X - M.X[i], Cv.S[c].Z - M.Z[i]) + (_hin >= 0 ? MathF.Abs(Cv.Floor(c) - (M.In[i] >= 0 ? M.Fl[i] : 0)) * 3 : 0); if (d < bd) { bd = d; b = k; } } } int slot = _pick[b]; _pick.RemoveAt(b); Claim(i, slot, tx, tz); _spots.Add(new(S[i - O].Gx, S[i - O].Gz));
        }
        float e = q > 0 ? 1.5f : 0; for (int k = 0; q < _ord.Count; q++, k++)                       // 没位置的散在后面，彼此隔开；有浅坑就趴坑里
        {
            int i = _ord[q]; float bs = 1e9f, bx = x, bz = z; for (int m = 0; m < 26; m++)
            {
                float a = m * 2.4f + k, rad = 1.2f + m * .42f + e, X = x + MathF.Cos(a) * rad * 1.35f - tx * e, Z = z + MathF.Sin(a) * rad * 1.35f - tz * e; if (B.Nav.Cost(NavC.Foot, X, Z) >= 20 || !B.Nav.Stand(X, Z)) continue; float s = rad * .3f; foreach (var p in _spots) { float d = M0.Hyp(p.X - X, p.Y - Z); if (d < 2.4f) s += (2.4f - d) * 3; } s += MathF.Max(0, (X - x) * tx + (Z - z) * tz) * .1f; float dp = L.Deep(X, Z); if (dp > .25f && dp < 1.4f) s -= 1.2f; if (s < bs) { bs = s; bx = X; bz = Z; }
            }
            var so = S[i - O]; _spots.Add(new(bx, bz)); so.Gx = bx; so.Gz = bz; so.Fx = tx; so.Fz = tz; so.On = false;
        }
        if (init) Stood();
    }
    // 开战前：大家直接站到自己的位置上
    void Stood()
    {
        for (int i = O; i < O + N0; i++) if (Up(i)) { var s = S[i - O]; M.X[i] = s.Gx; M.Z[i] = s.Gz; M.Dir[i] = MathF.Atan2(s.Fx, s.Fz); if (s.Slot >= 0 && Cv.From(s.Slot) == Cover.Src.House && (Cv.S[s.Slot].K is CovK.Win or CovK.Post)) { M.In[i] = (short)Cv.S[s.Slot].Ref; M.Rm[i] = Cv.S[s.Slot].Room; M.Fl[i] = Cv.Floor(s.Slot); } Arrive(i, s); }
    }
    void Claim(int i, int slot, float tx, float tz) { var s = S[i - O]; Cv.Take(slot, i); s.Slot = slot; Cv.Pos(slot, tx, tz, out s.Gx, out s.Gz, out s.Fx, out s.Fz); if (s.Fx == 0 && s.Fz == 0) { s.Fx = tx; s.Fz = tz; } s.On = false; if (s.Pass == 0) s.W?.Clear(-1); }
    void Arrive(int i, Sol s) { s.On = true; s.Hx = s.Gx; s.Hz = s.Gz; s.Aside = false; s.Stk = 0; s.Try = 0; s.Mp = null; M.Up[i] = 0; }

    // 出发去 (x,z)：先定好到了以后的位置，再找路。能走战壕就走战壕
    void Go(float x, float z, float dir, bool run, bool charge = false, bool look = false, float r = -1, bool houses = true)
    {
        U.Form = Form.Loose;
        if (Mine) { charge = false; U.Run = run; U.Still = 0; if (GoGun(x, z, dir, look)) return; x = A.Gx; z = A.Gz; } else if (Armed) Abandon(); var nav = B.Nav; U.Run = run; U.Still = 0; if (!charge && Rooms.At(L, x, z, .6f) < 0) nav.Snap(NavC.Foot, ref x, ref z); if (Mine) { } else if (!charge) Post(x, z, dir, false, r, houses, look); else { _hin = -1; for (int i = O; i < O + N0; i++) { Cv.Release(i); S[i - O].Slot = -1; } } _path = null; _trp = false; _pw = null;
        if (!charge && _hin >= 0) { if (HomeOf(U) == _hin) _path = [new(U.X, U.Z)]; else if (Gate(_hin)) { Rooms.Out(L.D.Houses[_hin], _gate, 1.4f, out x, out z); } }
        float d = M0.Hyp(x - U.X, z - U.Z); if (_path == null && !charge && nav.Trench(U.X, U.Z, x, z, 5, out float len) is { } t && len < d * 2.4f + 12 && (U.Near.Count > 0 || len < d * 1.35f)) { _path = t; _trp = true; }
        if (_path == null) { var w = nav.Route(NavC.Foot, U.X, U.Z, x, z, 0, charge || run ? null : Hot()); _path = new(w.Count); _pw = new(w.Count); foreach (var q in w) { _path.Add(new(q.X, q.Z)); _pw.Add(q.W); } if (_path.Count == 0) { _path.Add(new(x, z)); _pw.Add(9); } }
        Lanes(_trp ? 0 : 16, 1.75f, run); if (_trp) for (int i = O; i < O + N0; i++) if (Up(i) && M.In[i] < 0) { var s = S[i - O]; s.Mp = nav.Trench(M.X[i], M.Z[i], s.Gx, s.Gz, 5, out _); s.Mi = 0; }        // 各走各的，从自己站的地方一直走到自己的位置，都在壕里
        if (charge)
        {
            // 挤到敌班中央时，两队中心的连线接近零，仍须保留各人的横向间距。
            float ex = d > 1 ? (x - U.X) / d : MathF.Sin(U.Dir);
            float ez = d > 1 ? (z - U.Z) / d : MathF.Cos(U.Dir);
            for (int k=0; k<_ord.Count; k++)
            {
                var s = S[_ord[k] - O];
                // 宽班在最后一段不再把整排压缩到八米内。避开地形时仍沿原来的进路走。
                float side = s.Lo * .68f + (k + .5f - _ord.Count * .5f) * .25f;
                float gx = x + ez * side, gz = z - ex * side;
                if (!nav.Stand(gx, gz)) { gx = x + ez * s.Lo * .5f; gz = z - ex * s.Lo * .5f; }
                s.Gx = gx; s.Gz = gz; s.On = false;
            }
        }
        if (Mine) foreach (var s in S) if (s.Job is 0 or 1) s.Ab = MathF.Max(s.Ab, _packT);
        _bdT = B.T + 2.5f;
    }
    // 每个人走自己的那一溜：按现在的左右顺序排开
    void Lanes(float most, float each, bool run)
    {
        float nx = _path[0].X - U.X, nz = _path[0].Y - U.Z, l = MathF.Max(.01f, M0.Hyp(nx, nz)); _ord.Clear(); for (int i = O; i < O + N0; i++) if (Up(i)) _ord.Add(i); int n = _ord.Count; float Lat(int i) => ((M.X[i] - U.X) * nz - (M.Z[i] - U.Z) * nx) / l;
        for (int a = 1; a < n; a++) { int v = _ord[a]; float q = Lat(v); int k = a - 1; while (k >= 0 && Lat(_ord[k]) > q) { _ord[k + 1] = _ord[k]; k--; } _ord[k + 1] = v; }
        for (int k = 0; k < n; k++) { var s = S[_ord[k] - O]; var r = B.Rng(_ord[k], Use.Move); s.Lo = most <= 0 ? 0 : ((k + .5f) / n - .5f) * MathF.Min(most, n * each) + (r.F() - .5f) * .8f; s.Wi = 0; s.On = false; s.Mp = null; s.Try = 0; s.Stk = 0; s.Best = 1e9f; s.Ab = B.T + r.F() * (run ? .35f : .8f); if (s.Pass == 0) s.W?.Clear(-1); s.Pb = -1; if (L.D.Pills.Length > 0) foreach (int b in L.BoxesAt(M.X[_ord[k]], M.Z[_ord[k]])) if (L.Boxes[b] is { Pill: >= 0, Gone: false } q && q.Has(M.X[_ord[k]], M.Z[_ord[k]], 4)) s.Pb = b; }   // 挨着碉堡的记下来，好绕过去
    }
    // 已知的敌机枪、战车正对着的地方绕着走
    Func<int, float> Hot() { List<Vector2> g = null; foreach (var e in B.Units) if (e.N > 0 && B.Foe(U, e) && (e.K.Mg || e.Cls == Cls.Veh) && B.Sight.Known(U.Fac, e) < 20) (g ??= []).Add(new(e.X, e.Z)); return g == null ? null : B.Nav.Avoid(g); }
    bool Gate(int h) { var n = L.Now(h); _gate = null; if (n == null) return false; float tx = 0, tz = 0; if (U.Danger) { var q = L.D.Houses[h]; Threat(q.X, q.Z, float.NaN, out tx, out tz); } _gate = Rooms.Entry(n, U.X, U.Z, tx, tz, false, out _); _gH = h; _gT = B.T; return _gate != null; }

    // 从对方编队的边上算起有多远：散开的班按中心算，密集的方阵按它的边算
    float Gap(Unit e) { float dx = U.X - e.X, dz = U.Z - e.Z, d = MathF.Max(.01f, M0.Hyp(dx, dz)); if (e.K.Modern) return d; float c = MathF.Cos(e.Dir), s = MathF.Sin(e.Dir), a = MathF.Abs(c * dx - s * dz) / d, b = MathF.Abs(s * dx + c * dz) / d; return MathF.Max(0, d - MathF.Min(e.Hw / MathF.Max(.05f, a), e.Hd / MathF.Max(.05f, b))); }
    bool Sees(Unit e) { foreach (var q in U.Near) if (q.E == e) return q.L; return false; }
    // 打这个目标该停在多远。冲锋：对人冲到跟前；对战车冲到手雷够得着；大象、战车（马拉的）、人多好几倍的方阵不去拼刺刀，到手榴弹的距离就停
    float Stand(Unit e, bool charge)
    {
        if (charge) return e.Cls == Cls.Veh ? _vt > 0 ? MathF.Max(3, _vtW.Range * .6f) : 12 : e.Big != BigK.No ? 24 : !e.K.Modern && e.Cls != Cls.Art && e.N > U.N * 5 ? 20 : 0;
        if (K.Snp) return 330; if (e.Cls == Cls.Veh && !K.FoeV && _fst <= 0 && _vt > 0) return MathF.Max(8, _vtW.Range * .8f); if (K.FoeV) { foreach (var s in S) if (s.G?.T == Arms.Tube && !s.G.Sky) return s.G.W.Range * .72f; return K.Gen == Gen.Ww1 ? 110 : 150; } return _flm ? K.Sto ? 55 : 18 : K.Sto ? 55 : 135;
    }
    // 攻击：走到打得准的地方，就近找掩体
    void Close(Unit e, bool first)
    {
        float d = Gap(e), R; if (U.Charge)
        {
            int h = HomeOf(e); if (h >= 0 && !_hq && Storm(h, e)) return; R = h >= 0 && Burning(h) ? 40 : Stand(e, true);         // 着了火的房子不往里冲，守在外头打跑出来的
            if (R <= 0) { Go(e.X, e.Z, float.NaN, true, true); return; } if (d <= R + 4 && Sees(e)) { if (_path != null || first) { _path = null; Post(U.X, U.Z, MathF.Atan2(e.X - U.X, e.Z - U.Z), false, 6, false); Start(.3f); } return; } Toward(e, d, R, out float cx, out float cz); Go(cx, cz, MathF.Atan2(e.X - cx, e.Z - cz), true, false, false, 6, false); return;
        }
        if (FpvBusy || FpvStock > 0)
        {
            if (FpvBusy) return;
            d = M0.Hyp(e.X - U.X, e.Z - U.Z);
            if (d > K.Range)
            {
                Toward(e, d, K.Range * .95f, out float px, out float pz);
                Go(px, pz, MathF.Atan2(e.X - px, e.Z - pz), U.Order.Run, false, false, 6, false);
            }
            else if (_path != null)
            {
                _path = null; Post(U.X, U.Z, MathF.Atan2(e.X - U.X, e.Z - U.Z), false, 6, false); Start(.3f);
            }
            return;
        }
        R = Stand(e, false); bool l = Sees(e); if (d <= R && l) { if (first && _path == null) { Post(U.X, U.Z, MathF.Atan2(e.X - U.X, e.Z - U.Z), false, 10); Start(.4f); } return; }
        Toward(e, d, l ? R * .92f : MathF.Max(MathF.Min(20, R), MathF.Min(R, d - 30)), out float x, out float z); Go(x, z, MathF.Atan2(e.X - x, e.Z - z), U.Order.Run);
    }
    void Toward(Unit e, float d, float r, out float x, out float z) { float k = MathF.Max(0, d - r), D = MathF.Max(.01f, M0.Hyp(e.X - U.X, e.Z - U.Z)); x = U.X + (e.X - U.X) / D * k; z = U.Z + (e.Z - U.Z) / D * k; }
}
