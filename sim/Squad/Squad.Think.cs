using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 每刻的判断：压制、士气、打谁、挨打了怎么办、溃散和重新集结。串行
public sealed partial class SquadBrain
{
    public override void Think()
    {
        if (U.RideIn >= 0) { U.Px = U.X; return; } Mid(); if (U.N < 1) return; if (Armed) GunThink(); _qx = _nx; _qz = _nz; _qt = _nt; if (U.State == UState.Rout) { Routing(); return; } if (U.State != UState.Ok) return; float t = B.T; int slow = (B.Tick + U.Id) % 20;
        U.Recent *= .99247f; if (slow == 0) Senses(); if (slow % 10 == 5) { Rushed(); Masked(); Target(); } Swaps();
        // 压制慢慢消退；军官在旁边、有掩体时退得快。重火力的震荡攒过这个班扛得住的数才趴下，缓过来就起身
        float f = DT * (3.6f + (U.GenNear ? 2 : 0) + (U.Cover > .6f ? 1.6f : 0)), th = 42 + .5f * U.Morale, pin = 64 + .25f * U.Morale; U.Sup = MathF.Max(0, U.Sup - f); U.Shock = MathF.Max(0, U.Shock - f * .8f); U.Low = U.Low ? U.Shock > th * .3f : U.Shock > th; _pinT = U.Sup > pin ? _pinT + DT : 0; U.Pinned = U.Sup > pin && (U.Low || _pinT > 4); _shell *= .9975f;
        float cap = K.Mor * (1 - .45f * (1 - (float)U.N / U.N0)); if (U.Morale < cap) U.Morale = MathF.Min(cap, U.Morale + DT * ((t - U.LastHit > 7 && U.Sup < 30 ? .8f : .08f) + (U.GenNear ? .6f : 0))); if (U.Sup > 72) U.Dm(Why.Sup, DT * (U.Cover > .6f ? .35f : .95f));
        if (U.Morale < 13 && !_hq || (float)U.N / U.N0 < .25f && U.Morale < 30 && (!_hq || U.Morale < 13)) { Break(); return; }

        _mv = 0; if (_path != null) { for (int i = O; i < O + N0; i++) if (Up(i) && !S[i - O].On) _mv++; if (_mv == 0) { _path = null; U.Still = 0; if (U.Order.T == Ord.Move) U.Order = Order.Of(Ord.Hold); U.Run = false; } } else if (_as != null) _mv = 1; if (_mv == 0) U.Still += DT;
        float v = 0; for (int i = O; i < O + N0; i++) if (Up(i)) v += M.V[i]; U.Speed = v / U.N; if (_mv > 0 && U.Low && t > _bdT) { _bd ^= 1; _bdT = t + 3.2f + B.Rng(U.Id, Use.Think).F() * 1.7f; } // 交替跃进：一半人冲，一半人趴下打
        if (_as != null) Assault(); else if (Mine) GunOrders(t); else Orders(t); if (_as == null && U.Order.T != Ord.Bomb && _area > 0) _area = -99;
        if (_mv == 0 && U.Engaged <= 0 && !U.Charge && _meT > 0 && (_meT -= DT) <= 0) { Post(U.X, U.Z, Face); Start(.3f); } U.Engaged = MathF.Max(0, U.Engaged - DT * 5);
        Doors(); for (int j = 0; j < N0; j++) if (S[j].Ask && Up(O + j)) { var s = S[j]; s.Ask = false; s.Mp = Detour(O + j, s); s.Mi = 0; break; }          // 绕路的一刻只算一个人的
        if (float.IsFinite(Face)) U.Dir = Face;
        if (FpvStock > 0 && !FpvBusy && slow % 5 == 0 && t >= FpvReady) TryFpv();
    }
    List<Vector2> Detour(int i, Sol s) { float x = s.Gx, z = s.Gz; if (Bound(s) is { } g) Rooms.Out(L.D.Houses[_gH], g, 0, out x, out z); return B.Nav.Path(NavC.Foot, M.X[i], M.Z[i], x, z); }

    void Orders(float t)
    {
        ref var o = ref U.Order; switch (o.T)
        {
            case Ord.Attack:
                var q = B.Units[o.Target]; if (q.Cls != Cls.Air && (q.N < 1 || q.State == UState.Gone || q.State == UState.Rout && M0.Hyp(q.X - U.X, q.Z - U.Z) > 70) || q.Cls == Cls.Air && !q.Here) { o = Order.Of(Ord.Hold); U.Charge = false; _path = null; Post(U.X, U.Z, Face); Start(.8f); }
                else if (q.Cls != Cls.Air && (_atT -= DT) <= 0) { _atT = U.Charge ? 1.2f : 3; if (U.Charge || _mv == 0) Close(q, false); } break;
            case Ord.Bomb: if (_mv == 0) _path = null; if (t > _area) { o = Order.Of(Ord.Hold); _area = -99; } break;
            case Ord.Hold:
                if (_mv > 0 || _hq) break; if (U.Danger && U.Cover < .45f && Mode == 0 && t > _fcT && !_rush)                       // 挨打又没遮没挡：自己往近处找掩体
                {
                    _fcT = t + 7; Threat(U.X, U.Z, Face, out float tx, out float tz); Plan(U.X, U.Z, tx, tz, U.N, 15, false, out _); if (_pick.Count > U.N * U.Cover + 1) { Go(U.X, U.Z, MathF.Atan2(tx, tz), true, false, false, 15, false); break; }
                }
                if (_shell > 130 && Mode == 0 && !_halfTr && _hin < 0 && t > _shT) { _shT = t + 20; Shift(); break; }
                if (U.Danger && (B.Tick + U.Id) % 20 == 0 && t > _tnT)                              // 敌人绕到背后了：掉过头来，换到掩体的另一面
                {
                    Threat(U.X, U.Z, float.NaN, out float tx, out float tz); float a = MathF.Atan2(tx, tz); if (MathF.Abs(M0.Wrap(a - Face)) > 1.75f) foreach (var c in U.Near) if (c.L && c.D < 320) { _tnT = t + 12; Go(U.X, U.Z, a, true); break; }
                } break;
        }
    }
    // 炮弹老往这儿落：挪开三十来米，往后、往两边找好地方
    void Shift()
    {
        Threat(U.X, U.Z, Face, out float tx, out float tz); float bx = 0, bz = 0; int most = 0; for (int k = 0; k < 5; k++) { float a = MathF.Atan2(-tx, -tz) + (k == 0 ? 0 : (k % 2 == 1 ? 1 : -1) * (k < 3 ? .9f : 1.6f)), x = U.X + MathF.Sin(a) * 32, z = U.Z + MathF.Cos(a) * 32; if (MathF.Abs(x) > B.Edge || MathF.Abs(z) > B.Edge || B.Nav.Cost(NavC.Foot, x, z) > 9 || M0.Hyp(x - _shX, z - _shZ) < 18) continue; Plan(x, z, tx, tz, U.N, 12, false, out _); if (_pick.Count > most) { most = _pick.Count; bx = x; bz = z; } }
        if (most > U.N * .4f) { _shell = 0; Go(bx, bz, Face, true, false, false, 12); }
    }

    void Mid()
    {
        float sx = 0, sz = 0; int n = 0; for (int i = O; i < O + N0; i++) if (Up(i)) { sx += M.X[i]; sz += M.Z[i]; n++; } if (n == 0) return; U.X = sx / n; U.Z = sz / n; float w = 0, h = 0, c = MathF.Cos(U.Dir), s = MathF.Sin(U.Dir); for (int i = O; i < O + N0; i++) if (Up(i)) { float a = M.X[i] - U.X, b = M.Z[i] - U.Z; w = MathF.Max(w, MathF.Abs(c * a - s * b)); h = MathF.Max(h, MathF.Abs(s * a + c * b)); } U.Hw = Math.Clamp(w, 1.2f, 12); U.Hd = Math.Clamp(h, 1.2f, 9);
    }
    // 每秒一次：军官、掩体、有没有危险
    void Senses()
    {
        bool hq = false; foreach (var g in B.Units) if (g.Cls == Cls.Gen && g.Fights && !g.GenDead && !B.Foe(U, g) && g != U && M0.Hyp(g.X - U.X, g.Z - U.Z) < 70) { hq = true; break; } U.GenNear = hq; int c = 0, tr = 0; for (int i = O; i < O + N0; i++) if (Up(i)) { bool deep = M.Deep[i] > .8f; if (S[i - O].On && S[i - O].Slot >= 0 || deep) c++; if (M.Deep[i] > 1.15f) tr++; } U.Cover = (float)c / U.N; _halfTr = tr * 2 >= U.N;
        Salvage(); bool d = U.Sup > 5 || B.T - _hot < 3 || B.T - U.LastHit < 9; if (!d) foreach (var q in U.Near) if (q.L && q.D < 430 && q.E.Cls != Cls.Gen) { d = true; break; } U.Danger = d; for (int k = 0; k < U.Ledger.Length; k++) U.Ledger[k] *= .93f; U.MoraleTrend = U.MoraleTrend * .6f + (U.Morale - _mp) * .4f; _mp = U.Morale;
        if (_hin >= 0 && !Rooms.Livable(L, _hin)) { bool wall = L.Top(_hin); _hin = -1; _gate = null; int w = wall && U.State == UState.Ok && _as == null ? HomeOf(U) : -1; if (w >= 0) { Post(L.D.Houses[w].X, L.D.Houses[w].Z, Face); Start(.6f); } } int home = HomeOf(U); if (home >= 0) Lodging(home);
    }
    // 骑兵、大象、密密麻麻的方阵朝自己冲过来：近了就都站起来打，不再趴着；人数差得多，心里发慌
    void Rushed()
    {
        _rush = false; _rushBy = null; foreach (var q in U.Near)
        {
            var e = q.E; if (q.D > 140) break; if (e.State != UState.Ok || e.Cls is Cls.Veh or Cls.Air || e.K.Modern && !e.Charge) continue; float d = Gap(e); if (d > 65 || e.Speed < 1.2f && d > 12) continue; float vx = e.X - e.Px, vz = e.Z - e.Pz; if ((U.X - e.X) * vx + (U.Z - e.Z) * vz <= 0 && d > 12) continue; _rush = true; _rushBy ??= e; if (e.K.Modern || d > 45) continue;
            float mass = e.N * (e.Big == BigK.Elephant ? 14 : e.Big == BigK.Chariot ? 6 : e.Horse ? 2.6f : 1), k = MathF.Min(6, .55f * MathF.Sqrt(mass / U.N)) * (_hin >= 0 && HomeOf(U) >= 0 ? .25f : _halfTr ? .6f : 1) * (e.Charge ? 1 : .6f); U.Dm(e.Big == BigK.Elephant ? Why.Ele : e.Horse ? Why.Cav : Why.Charge, k * .5f);
        }
    }
    // 打谁：下令打的优先，其次近的、直着身子跑的、打起来划算的、对自己威胁大的
    void Target()
    {
        if (Armed) { GunTarget(); if (Mine) return; } Unit b = null; float bs = -1e9f, bd = 0; int want = U.Order.T == Ord.Attack ? U.Order.Target : -1; var w = Main(); float R = MathF.Max(K.Range, 45) * 1.05f; foreach (var q in U.Near)
        {
            var e = q.E; if (!q.L || e.N < 1 || q.D > R + 60) continue; float d = Gap(e); if (d > R) continue; bool veh = e.Cls == Cls.Veh; if (veh && !K.FoeV && d >= 34) continue; float s = 120 - d * .45f + e.Cn * 60 - (e.State == UState.Rout ? 90 : 0) + (e.K.Mg ? 26 : 0);
            if (veh) s += K.FoeV ? 40 + 230 * MathF.Max(.12f, AtBest(e, d)) : -20; else if (!e.K.Modern) s += 70 * MathF.Min(1, B.Phys.ExpectN(w, e, d) * 2.5f) + (e.Big == BigK.Elephant ? 20 : 0) + (e.Charge && d < 160 ? 45 : 0);   // 密集的队形一枪一个，划算
            if (K.Snp) s += (e.Cls is Cls.Art or Cls.Gen ? 90 : 0) + d * .25f; if (e.Id == want) s += 300; if (e == U.Tgt) s += 22; if (e == _shun && B.T < _shunT) s -= 70; if (s > bs) { bs = s; b = e; bd = d; }
        }
        if (b == null && U.Tgt != null && B.Sight.Since(U, U.Tgt) is > 1 and < 9 && U.Tgt.Fights && U.Tgt.Cls != Cls.Veh && !_hq) { _lost = U.Tgt; _lostT = B.T; _lx = U.Tgt.X; _lz = U.Tgt.Z; }
        U.Tgt = b; U.TgtD = bd; U.CanFire = b != null; if (b != null) _lost = null; else if (_lost != null && B.T - _lostT > 7) _lost = null;
        if (K.FoeV || _at > 0 && _at < 99) { foreach (var s in S) s.Veh = -1; for (int j = 0; j < N0; j++) if (Up(O + j) && S[j].G is { T: Arms.Tube, Sky: false } or { Heavy: true }) S[j].Veh = Armour(O + j, S[j], want); }
    }
    Unit _lost; float _lostT, _lx, _lz;                                                         // 刚才还看得见、现在躲起来的目标：机枪往那儿压几梭子
    WeaponDef _main; WeaponDef Main() { if (_main != null) return _main; foreach (var s in S) if (s.G != null && s.G.T is Arms.Rifle or Arms.Smg && !s.G.Heavy) return _main = s.G.W; foreach (var s in S) if (s.G != null) return _main = s.G.W; return _main = Db.Weapons[0]; }
    float AtBest(Unit e, float d) { float b = 0; for (int j = 0; j < N0; j++) if (Up(O + j) && S[j].G is { T: Arms.Tube, Sky: false } or { Heavy: true } && d < S[j].G.W.Range) b = MathF.Max(b, B.Phys.Expect(S[j].G.W, e, d)); return b; }
    // 扛火箭筒、反坦克枪的自己找战车：近的、打得穿的
    int Armour(int i, Sol s, int want) { int b = -1; float bs = .12f, R = s.G.W.Range * .95f, r0 = Db.MinRange(s.G.W); foreach (var q in U.Near) { var e = q.E; if (!q.L || e.Cls != Cls.Veh || e.N < 1 || e.Veh?.Dead == true) continue; float d = M0.Hyp(e.X - M.X[i], e.Z - M.Z[i]); if (d > R || d < r0) continue; float p = B.Phys.Expect(s.G.W, e, d) * 2 + .4f * (1 - d / R) + (e.Id == want ? 1 : 0); if (p > bs) { bs = p; b = e.Id; } } return b; }

    // ---- 溃散 ----
    void Break()
    {
        Quit(); Abandon(); U.Form = Form.Loose; U.State = UState.Rout; U.RoutT = 0; U.Order = Order.Of(Ord.Hold); U.Charge = false; U.Run = true; U.Tgt = null; _area = -99; _hin = -1; _gate = null; for (int i = O; i < O + N0; i++) { if (!Up(i)) continue; var s = S[i - O]; var r = B.Rng(i, Use.Rout); Cv.Release(i); s.Slot = -1; s.On = false; s.Mp = null; if (s.Pass == 0) s.W?.Clear(-1); M.Foe[i] = -1; s.Bn = 0; s.Wi = 0; s.Lo = (r.F() - .5f) * 9; s.Ab = B.T + r.F() * .6f; s.Stk = 0; s.Best = 1e9f; s.Exp = false; M.Up[i] = 0; }
        Away(170); foreach (var f in B.Units) if (f != U && f.Fac == U.Fac && f.Fights && M0.Hyp(f.X - U.X, f.Z - U.Z) < 90) f.Brain.OnBreakFriend(U); B.Say(new Ev { T = EvT.Break, P = new Vector3(U.X, L.Y(U.X, U.Z), U.Z), A = U.Id, Fac = 255 }); B.Say(new Ev { T = EvT.Msg, S = $"{U.Name} 退下去了", A = U.Id, Fac = 255 });
    }
    // 往自家那边跑 far 米；回家的路上有敌人就换个方向，去最近的安全边
    void Away(float far)
    {
        var F = B.Fac[U.Fac]; float hx = -MathF.Sin(F.HomeDir), hz = -MathF.Cos(F.HomeDir), bs = -1e9f, ex = hx, ez = hz; for (int k = 0; k < 8; k++)
        {
            float a = MathF.Atan2(hx, hz) + k * C.PI / 4, dx = MathF.Sin(a), dz = MathF.Cos(a), s = (dx * hx + dz * hz) * 1.1f, edge = MathF.Min(dx > .01f ? (B.Edge - U.X) / dx : dx < -.01f ? (-B.Edge - U.X) / dx : 1e9f, dz > .01f ? (B.Edge - U.Z) / dz : dz < -.01f ? (-B.Edge - U.Z) / dz : 1e9f); s += .25f * MathF.Max(0, 1 - edge / 300); if (U.RoutT > 1) s += .2f * (dx * (_rx - U.X) + dz * (_rz - U.Z)) / MathF.Max(1, M0.Hyp(_rx - U.X, _rz - U.Z));
            foreach (var q in U.Near) { if (q.D > 280 || q.E.State != UState.Ok) continue; float px = q.E.X - U.X, pz = q.E.Z - U.Z, c = px * dx + pz * dz, D = MathF.Max(1, M0.Hyp(px, pz)); if (c <= 0) continue; c = MathF.Min(c, far); s -= 3.4f * (1 - M0.Hyp(px - dx * c, pz - dz * c) / D) * M0.Clamp01(1.4f - D / 200); } if (s > bs + .01f) { bs = s; ex = dx; ez = dz; }        // 扣分看照这个方向跑下去，最近会凑到离敌人多近
        }
        var r = B.Rng(U.Id, Use.Rout, 1); _rx = Math.Clamp(U.X + ex * far + (r.F() - .5f) * 40 * MathF.Abs(ez), 6 - B.Half, B.Half - 6); _rz = Math.Clamp(U.Z + ez * far + (r.F() - .5f) * 40 * MathF.Abs(ex), 6 - B.Half, B.Half - 6); _path = B.Nav.Path(NavC.Foot, U.X, U.Z, _rx, _rz); _pw = null; _trp = false; var e = _path.Count > 0 ? _path[^1] : new Vector2(_rx, _rz); if (M0.Hyp(e.X - _rx, e.Y - _rz) > 12 && MathF.Max(MathF.Abs(_rx), MathF.Abs(_rz)) < B.Half - 20) { _rx = e.X; _rz = e.Y; }
        for (int j = 0; j < N0; j++) { var q = B.Rng(O + j, Use.Rout, 2); S[j].Wi = 0; S[j].On = false; S[j].Mp = null; S[j].Gx = _rx + (q.F() - .5f) * 12; S[j].Gz = _rz + (q.F() - .5f) * 8; }
    }
    void Routing()
    {
        U.RoutT += DT; U.Sup = MathF.Max(0, U.Sup - DT * 5); U.Shock = MathF.Max(0, U.Shock - DT * 4); U.Low = U.Pinned = false; U.Speed = 3.4f; for (int i = O; i < O + N0; i++) if (Up(i) && M.In[i] < 0 && (MathF.Abs(M.Z[i]) > B.Half - 15 || MathF.Abs(M.X[i]) > B.Half - 15)) { M.Alive[i] = 0; M.St[i] = Do.Off; Cv.Release(i); U.N--; }
        if (U.N < 1) { U.State = UState.Gone; return; } Doors(); float d = U.Near.Count > 0 ? U.Near[0].D : 999; if (U.RoutT > 9) U.Morale = MathF.Min(60, U.Morale + DT * (d > 120 ? 1.9f : .5f));
        if (U.RoutT > 16 && U.Morale > 30 && d > 75 && (float)U.N / U.N0 > .28f && U.Rallied < 2) { U.State = UState.Ok; U.Rallied++; U.Order = Order.Of(Ord.Hold); U.Run = false; _path = null; Post(U.X, U.Z, float.NaN); Start(.8f); _path = [new(U.X, U.Z)]; B.Say(new Ev { T = EvT.Rally, P = new Vector3(U.X, L.Y(U.X, U.Z), U.Z), A = U.Id, Fac = 255 }); B.Say(new Ev { T = EvT.Msg, S = $"{U.Name} 重新集结", A = U.Id, Fac = 255 }); return; }
        if (M0.Hyp(U.X - _rx, U.Z - _rz) < 10 && U.RoutT % 6 < DT || U.RoutT % (d < 140 ? 4 : 20) < DT) Away(120); for (int j = 0; j < N0; j++) if (S[j].Ask && Up(O + j)) { S[j].Ask = false; S[j].Mp = B.Nav.Path(NavC.Foot, M.X[O + j], M.Z[O + j], S[j].Gx, S[j].Gz); S[j].Mi = 0; break; }
    }

    // ---- 挨了什么 ----
    public override void OnPress(float v, bool heavy, float fx, float fz, int by)
    {
        if (U.N < 1) return; float k = (U.Cover > .6f ? _halfTr ? .36f : .5f : _mv > 0 && (U.Run || U.Charge) ? 1.05f : 1.5f) * (_hq ? .4f : 1) * 1.15f * (K.Mor > 100 ? .72f : K.Mor < 78 ? 1.2f : 1) * (U.GenNear ? .8f : 1) * Kp.SupK; U.Sup = MathF.Min(100, U.Sup + v * k);
        if (!heavy) return; float q = MathF.Min(34, v * k); U.Shock = MathF.Min(120, U.Shock + q); U.Dm(Why.Gun, q * .007f); if (M0.Hyp(fx - U.X, fz - U.Z) < 25 && v > 6) { _shX = _shell > 5 ? M0.Mix(_shX, fx, .3f) : fx; _shZ = _shell > 5 ? M0.Mix(_shZ, fz, .3f) : fz; _shell += v; }   // 重火力直接伤士气；一下最多算 34
    }
    public override void OnLoss(in Loss l)
    {
        int i = l.Man; var s = S[i - O]; Cv.Release(i); s.Slot = -1; s.Bn = 0; s.Exp = false; var g = s.G; if (g != null && (g.T is Arms.Lmg or Arms.Flame or Arms.Tube || g.Heavy)) for (int k = O; k < O + N0; k++) if (Up(k) && k != i && S[k - O].G is { T: Arms.Rifle or Arms.Pistol, Heavy: false }) { S[k - O].G = g; M.Arm[k] = (short)g.W.Id; M.Mag[k] = (short)g.W.MagN; M.Tm[k] = 3.5f; break; } // 机枪手倒了，旁边的人捡起来接着打
        float rel = MathF.Abs(M0.Wrap(MathF.Atan2(l.FromX - M.X[i], l.FromZ - M.Z[i]) - Face)); bool shot = l.By is Cause.Bullet or Cause.Arrow, blast = l.By is Cause.Ball or Cause.Blast or Cause.Frag, blade = l.By is Cause.Melee or Cause.Trample, fire = l.By == Cause.Fire; float v = 54f / U.N0 * (blast ? 1.25f : blade ? 1.2f : fire ? 1.8f : 1) * (1 + U.Recent * .008f) * (rel > 1.9f && shot ? 1.35f : 1) * (U.GenNear ? .75f : 1) * Kp.CasK / 1.25f; U.Dm(blast ? Why.Gun : blade ? Why.Melee : fire ? Why.Fire : rel > 1.9f ? Why.Rear : Why.Cas, v); U.Recent += 100f / U.N0;
        if (_hq && i == O) { U.GenDead = true; foreach (var f in B.Units) if (f.Fac == U.Fac && f.N > 0 && f.Cls != Cls.Air) f.Brain.OnGeneralDead(U); B.Say(new Ev { T = EvT.General, P = new Vector3(M.X[i], M.Y[i], M.Z[i]), A = U.Id, B = i, Fac = 255 }); B.Say(new Ev { T = EvT.Msg, S = $"{U.Name} 阵亡", A = U.Id, Fac = 255 }); }
        s.Job = -1; if (s.Ride) { s.Ride = false; M.Fl[i] = 0; M.Y[i] = L.Y(M.X[i], M.Z[i]); } if (U.N < 1) Abandon(); else if (Armed) Fill(); if (U.N < 1) B.Say(new Ev { T = EvT.Msg, S = $"{U.Name} 全员伤亡", A = U.Id, Fac = 255 });
    }
    public override void OnHurt(int man, Outcome o, Cause c) { if (o == Outcome.Wounded) { U.Dm(c == Cause.Melee ? Why.Melee : Why.Cas, 8f / U.N0); M.Dk[man] = MathF.Max(M.Dk[man], 2); } if (c == Cause.Fire && M.Dose[man] < 400) U.Dm(Why.Fire, 10f / U.N0); }
    public override void OnBreakFriend(Unit f) { if (M0.Hyp(f.X - U.X, f.Z - U.Z) < 60) U.Dm(Why.Rout, 3.5f); }
    public override void OnGeneralDead(Unit g) => U.Dm(Why.Gen, 9);
}
