using System;
using System.Collections.Generic;

namespace Era.Sim;

// 天上飞的、车里坐的、带导弹的：照网页版 w1_ai.js 的 air 和 w3_ai.js（docs/spec/ai_ui.md 第 4.8、5 节）。
// 飞机和车辆归别的模块开，这里只下命令；那边说现在做不了（返回 false）就过一会儿再试
public sealed partial class Chief
{
    // ---------- 上下车 ----------
    int RoomIn(Unit v) { int n = Seats(v); if (v.Riders != null) foreach (int r in v.Riders) n -= B.Units[r].N; foreach (var e in F.Units) if (e.Order.T == Ord.Load && e.RideIn < 0 && e.Order.Target == v.Id && e.N > 0) n -= e.N; return n; }
    bool Boarding(Unit v) { foreach (var e in M) if (e.Order.T == Ord.Load && e.Order.Target == v.Id) return true; return false; }
    static bool Rides(Unit u) => Foot(u) && !u.K.Snp && !u.K.FoeV && !u.K.Aam && u.RideIn < 0 && u.Order.T != Ord.Load;
    bool Board(Unit u, Unit v) { var o = Order.Of(Ord.Load); o.Target = o.V = v.Id; o.X = v.X; o.Z = v.Z; o.Run = true; return Send(u, o); }
    // 开战时哪些班先坐上车：离车近、装得下的。直升机优先接后队和突击队；守的一方只让后队坐，前头的人守着阵地
    void Embark()
    {
        bool def = _role == Role.Def; for (int pass = 0; pass < 2; pass++) foreach (var v in F.Units)
            {
                bool h = v.Cls == Cls.Air; if (h != (pass == 0) || !v.Here || v.State != UState.Ok || Hands[v.Id] || Seats(v) <= 0 || Full(v)) continue; if (h && (Ad(v).Atk || def && R01() < .6f)) continue; int room = RoomIn(v);
                for (int k = 0; k < (Seats(v) >= 22 ? 2 : 1); k++) { Unit b = null; float bs = 1e9f; foreach (var u in I) { if (!Rides(u) || u.N > room || def && _a[u.Id].Wave != 1) continue; float s = D(u, v) - (h && (_a[u.Id].Wave == 1 || u.K.Sto) ? 160 : 0); if (s < bs) { bs = s; b = u; } } if (b == null || k == 0 && D(b, v) > 130 || !Board(b, v)) break; room -= b.N; }
            }
    }
    // 一个地方有多烫：近处的敌人越多越烫，天上的只怕防空家伙和机枪
    float Hot(float x, float z, bool air)
    {
        float s = 0; foreach (var e in E) { if (!Ok(e)) continue; float d = D(e, x, z); bool gun = e.K.Aag || e.Cls == Cls.Veh && B.Ph.VehAa(e.K.Vh) != null; if (air && (e.K.Aam || gun)) { if (d < 750) s += (1 - d / 750) * (gun ? 5 : 3); continue; } float R = e.K.Mg || e.Cls == Cls.Veh ? 380 : 260; if (!e.K.Modern) { if (air && !(e.K.Range > 0)) continue; R = air ? 120 : 200; } if (d < R) s += (1 - d / R) * (e.K.Mg ? 2.2f : e.Cls == Cls.Veh ? 2 : 1.2f); } return s;
    }
    static bool Close(Unit u, float r, float rVeh = 0) { foreach (var c in u.Near) { if (c.D > MathF.Max(r, rVeh)) break; if (Ok(c.E) && c.D < (rVeh > 0 && (c.E.Cls == Cls.Veh || c.E.Cls == Cls.Art && !c.E.K.Mg) ? rVeh : r)) return true; } return false; }
    static bool Spots(Unit u, float r, float rVeh) { foreach (var c in u.Near) { if (c.D > MathF.Max(r, rVeh)) break; if (c.L && Ok(c.E) && c.D < (c.E.Cls == Cls.Veh || c.E.Cls == Cls.Art && !c.E.K.Mg ? rVeh : r)) return true; } return false; }
    // 敌人里离 u 最近、又正挨着自己步兵（r 米内）的那个：吃紧的地方
    Unit Tight(Unit u, float r) { Unit b = null; float bd = 1e9f; foreach (var e in E) if (Ok(e) && D(e, u) is var d && d < bd && Any(I, e.X, e.Z, r, Q.None)) { bd = d; b = e; } return b; }

    // 装甲运兵车。返回 true：这会儿归这里管
    bool Taxi(Unit u, Mode m)
    {
        var a = _a[u.Id]; if (a.Last.T == Ord.Unload && _t - a.LastT < 8 && Full(u) || Boarding(u)) return true; bool imm = u.Veh?.Immobile == true, hold = m is Mode.Hold or Mode.Keep, go = m is Mode.Adv or Mode.Back; float px = m == Mode.Back ? _pt.X : _gx, pz = m == Mode.Back ? _pt.Z : _gz;
        if (!Full(u))
        {
            if (go && a.Cd <= 0 && !imm && !(_mow && _close < 260) && !Close(u, 420)) foreach (var e in I) if (Rides(e) && D(e, u) < 70 && e.N <= RoomIn(u) && D(e, px, pz) > 330 && !Close(e, 430) && !Storming(e)) { Board(e, u); a.Cd = 8; return true; }    // 自己班离目标还远：再拉一程
            return false;
        }
        void Off() { Halt(u); Send(u, Order.Of(Ord.Unload)); a.Cd = 10; }
        if (Spots(u, 250, 420) || u.Veh != null && u.Veh.Hp < .92f || imm) { Off(); return true; }                                                                                               // 看见敌人、挨了打：停车放人
        if (a.SkT < 0 || M0.Hyp(a.SkX - u.X, a.SkZ - u.Z) > 6 || !go) { a.SkX = u.X; a.SkZ = u.Z; a.SkT = _t; } else if (_t - a.SkT > 45 && !(I.Count > 1 && Al(u) > _zm + 130)) { a.SkT = -1; Off(); return true; }                                                                // 路堵死了，下来走
        if (m == Mode.Prep) return true; if (hold)
        {
            var h = Tight(u, 140); if (h == null) { if (T > 90) Off(); return true; } var v = Nr(I, h.X, h.Z, Q.None, out _); if (v == null || D(v, u) < 70) { Off(); return true; } if (!Moving(u) && a.Cd <= 0) { Send(u, Order.Move(v.X - Fx * 45, v.Z - Fz * 45, true)); a.Cd = 6; } return true;                     // 守：开到吃紧的那一段后头放人
        }
        float l = Cl(a.Lane - _hx, -210, 210) * (_pt != null ? .5f : .85f) + _side, gx = px + Rx * l, gz = pz + Rz * l, d = D(u, gx, gz); if (d < (_pt != null && !B.Brawl ? 210 : 130)) { Off(); return true; } if (I.Count > 1 && Al(u) > _zm + 130) { if (Moving(u)) Halt(u); return true; }                                                       // 离前沿不超过一百三十米
        if (Moving(u) && _st % 3 != 0 || a.Cd > 0) return true; float q = MathF.Min(d, 110); Send(u, Order.Move(u.X + (gx - u.X) / d * q, u.Z + (gz - u.Z) / d * q)); a.Cd = 5; return true;
    }

    // ---------- 冷战的坦克、步兵战车 ----------
    // 能打坦克的：2 导弹和直射炮，1 背着火箭筒的步兵，0 不能
    int At3(Unit e)
    {
        var k = e.K; if (_atK.TryGetValue(k, out int v)) return v; v = 0; if (k.Msl != null || k.Modern && k.Cls == Cls.Art && !k.Mg && !k.Ags && !k.Aag && !k.Lob) v = 2; else if (k.Cls == Cls.Inf && k.Modern) { if (k.Fst > 0) v = 1; foreach (var s in k.Arms) if (B.Db.Arm.TryGetValue(s, out var w) && w.T == "atl" && w.Aam == null) v = 1; } return _atK[k] = v;
    }
    // 停在火箭筒够不着的地方用炮和导弹打，步兵在前头搜；被人摸近了就倒车
    void Tank3(Unit u, Mode m, VehDef V)
    {
        var a = _a[u.Id]; if (u.Veh?.Immobile == true || m == Mode.Prep) return; bool tk = V.Arm is { Length: > 0 } && V.Arm[0] >= 180; float K = tk ? 210 : 320; Unit t = null; float td = 1e9f; foreach (var e in E) if (Ok(e) && e.Sup <= 75 && At3(e) == 1 && D(e, u) is var q && q < td) { td = q; t = e; }
        int pal = Count(I, u.X, u.Z, 90, Q.None); if (t != null && td < K * (pal > 1 ? .55f : .8f) && a.Cd <= 0 && SeesIt(u, t))
        {
            float l = MathF.Min(90, K - td + 25), x = Cl(u.X + (u.X - t.X) / MathF.Max(1, td) * l, 30 - B.Half, B.Half - 30), z = Cl(u.Z + (u.Z - t.Z) / MathF.Max(1, td) * l, 25 - B.Half, B.Half - 25); if (B.Nav.Cost(Nc(u), x, z) < 14) { var o = Order.Move(x, z); o.Rev = true; Send(u, o); a.Cd = 5; return; }
        }
        Unit see = null; float sd = 0; foreach (var c in u.Near) { if (c.D > 900) break; if (c.L && Ok(c.E) && Lo.Hurts(u, c.E) && c.D < (c.E.Cls == Cls.Veh ? 900 : tk ? 420 : 480)) { see = c.E; sd = c.D; break; } }
        if (m is Mode.Hold or Mode.Keep) { if (see == null && a.Cd <= 0) { var h = Tight(u, 170); if (h != null && Lo.Hurts(u, h) && D(h, u) > K) { Shoot(u, h); a.Cd = 12; } } return; }
        if (see != null && sd < (see.Cls == Cls.Veh ? 900 : K + 60)) { if (Moving(u) && !u.Order.Rev) Halt(u); a.Sit++; if (a.Sit < (Late > .4f || _bored ? 15 : 40)) return; } else if (a.Cd <= 0) a.Sit = 0;                                        // 看得见要紧的目标就停下来打，打一阵再跟上步兵
        if (Moving(u) && u.Order.T == Ord.Move && _st % 3 != 0 || a.Cd > 0) return; float px = m == Mode.Back ? _pt.X : _gx, pz = m == Mode.Back ? _pt.Z : _gz, lim = I.Count > 1 ? _zm - (tk ? 5 : 35) : 1e9f, w = Cl(a.Lane - _hx, -260, 260) * .5f + _side, gx = px + Rx * w, gz = pz + Rz * w, d = D(u, gx, gz); if (d < 30) return;
        float s = MathF.Min(d, 75), nx = u.X + (gx - u.X) / d * s, nz = u.Z + (gz - u.Z) / d * s, na = Al(nx, nz); if (na > lim) { if (Al(u) > lim - 14) return; float la = La(nx, nz); nx = Px(lim, la); nz = Pz(lim, la); } if (t != null && D(t, nx, nz) < K * .8f && !Any(I, t.X, t.Z, 90, Q.None)) return;                                       // 别一头开进火箭筒跟前
        Send(u, Order.Move(nx, nz)); a.Cd = 6; a.Sit = 0;
    }
    static bool SeesIt(Unit u, Unit e) { foreach (var c in u.Near) if (c.E == e) return c.L; return false; }

    // ---------- 防空组、导弹组、自动榴弹 ----------
    void Sam(Unit u)
    {
        var a = _a[u.Id]; if (Moving(u) || a.Cd > 0 || u.Sup > 45) return; float gap = _zm - 70 - Al(u); if (MathF.Abs(gap) < 50) { a.Cd = 6; return; } if (gap < 0) { a.Cd = 8; return; }
        float s = MathF.Min(80, gap), l = Cl(a.Lane * .8f + La(_gx, _gz) * .2f, 40 - B.Half, B.Half - 40); if (Next(u, Px(Al(u) + s, l), Pz(Al(u) + s, l), s + 10, out float x, out float z, out int h)) Mv(u, x, z, h, false); a.Cd = 8;
    }
    // 看得见目标就待着打，太久没目标先换个能俯瞰的地方，再不行才往前挪
    void Atm(Unit u, Mode m)
    {
        var a = _a[u.Id]; if (Moving(u) || a.Cd > 0 || u.Sup > 45) return; float R = (u.K.Range > 0 ? u.K.Range : 700) * .9f; bool msl = u.K.Msl != null; foreach (var c in u.Near) { if (c.D > R) break; if (c.L && Ok(c.E) && (!msl || c.E.Cls == Cls.Veh)) { a.Idle = 0; return; } } a.Idle++;
        if (_mow && msl && m == Mode.Adv) { if (_close < 220 && gapBack(out float bx, out float bz) && Next(u, bx, bz, 60, out float x0, out float z0, out int h0)) { Mv(u, x0, z0, h0, false); a.Cd = 12; } return; }                                                           // 对面没有铁皮车：导弹留着，人躲在后头
        if (!u.K.Ags && a.Idle % 14 == 6 && T > 5 && Over(u, m is Mode.Adv or Mode.Back ? 130 : 90, msl, out float ox, out float oz)) { Mv(u, ox, oz, -1, false); a.Cd = 10; return; }
        if (m is not (Mode.Adv or Mode.Back)) return; float gap = _zm - 30 - Al(u); if (a.Idle > 10 && gap > 70 || gap > 220) { float p = Al(u) + MathF.Min(120, gap), l = Cl(a.Lane * .75f + La(_gx, _gz) * .25f, 40 - B.Half, B.Half - 40); if (Next(u, Px(p, l), Pz(p, l), MathF.Min(110, gap), out float x, out float z, out int h) && B.Nav.Cost(NavC.Push, x, z) < 8) { Mv(u, x, z, h, false); a.Cd = 14; a.Idle = 0; } }
        bool gapBack(out float bx, out float bz) { bx = bz = 0; float g = Al(u) - (_zm - 70); if (g < 20) return false; bx = u.X - Fx * g; bz = u.Z - Fz * g; return true; }
    }
    readonly List<(float x, float z, float w)> _eyes = [];
    // 附近哪儿看得见敌人的车，或者敌人会来的那一带
    bool Over(Unit u, float R, bool msl, out float bx, out float bz)
    {
        bx = bz = 0; if (_look >= 5) return false; _look += 2; _eyes.Clear(); foreach (var e in E) if (_eyes.Count < 5 && Ok(e) && (!msl || e.Cls == Cls.Veh) && D(e, u) < (u.K.Range > 0 ? u.K.Range : 700) * 1.1f) _eyes.Add((e.X, e.Z, 3)); foreach (float h in (ReadOnlySpan<float>)[-190, -60, 60, 190]) foreach (float r in (ReadOnlySpan<float>)[200, 340, 480]) _eyes.Add((Cl(u.X + Rx * h * r / 300 + Fx * r, 15 - B.Half, B.Half - 15), Cl(u.Z + Rz * h * r / 300 + Fz * r, 15 - B.Half, B.Half - 15), .45f)); if (_pt != null) _eyes.Add((_pt.X, _pt.Z, 1));
        float bs = View(u.X, u.Z) + 1.3f; bool ok = false; for (int q = 0; q < 46; q++) { float w = q * 2.4f, r = R * MathF.Sqrt((q + 1) / 46f), x = u.X + MathF.Cos(w) * r, z = u.Z + MathF.Sin(w) * r; if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) > B.Half - 30 || Al(x, z) > _zm + 15 || B.Nav.Cost(NavC.Foot, x, z) > 5 || Friends(u, x, z, 16) || Hot(x, z, false) > 1.6f) continue; float s = View(x, z) - r / R * .9f; if (s > bs) { bs = s; bx = x; bz = z; ok = true; } } return ok;
    }
    float View(float x, float z) { float s = 0, y = L.D.Bare(x, z) + 1.2f; foreach (var t in _eyes) if (L.LosY(x, z, y, t.x, t.z, L.D.Bare(t.x, t.z) + 1.7f)) s += t.w; return s; }

    // ---------- 飞机 ----------
    bool Took(Unit u, Unit e) { foreach (var v in F.Units) if (v != u && v.Cls == Cls.Air && v.Here && v.Order.T == Ord.Attack && v.Order.Target == e.Id) return true; return false; }
    // 固定翼：对面有飞机就升空拦截，否则隔一阵叫一架来打露头的炮、车和扎堆的人
    void Fly(Mode m)
    {
        if (T < 16 || _airT > _t) return; foreach (var u in F.Units)
        {
            if (u.Cls != Cls.Air || !u.Here || Hands[u.Id] || Ad(u) is not { Hel: false } A) continue; Unit t = null; float bs = 40; if (!A.Bm && Planes.Count > 0) { if (R01() < .35f * _k) { var o = Order.Of(Ord.Cap); var p = Planes[0]; o.X = Cl(p.X, -500, 500); o.Z = Cl(p.Z, -500, 500); o.Dir = _fd; o.HasDir = true; if (Send(u, o)) { _airT = _t + 9 / _k; return; } } if (_t - _a[u.Id].LastT < 20) continue; }
            if (R01() >= .16f * _k) continue; bool stk = A.Atk || A.Big; foreach (var e in E)
            {
                if (!Is(e, Q.Fight) || Friends(u, e.X, e.Z, A.Hv ? 205 : stk ? 82 : A.Bm ? 46 : 26)) continue; float s = (e.Cls == Cls.Art ? 70 : e.Cls == Cls.Veh ? A.Bm || stk ? 55 : -20 : MathF.Min(140, e.N * 4)) + (e.Cover > .6f ? -14 : 24) + R01() * 30; foreach (var q in E) if (q != e && D(q, e) < (A.Hv ? 120 : 42)) s += 14; if (A.Hv && s < 78 || Took(u, e)) continue; if (s > bs) { bs = s; t = e; }   // 重轰炸机铺得长、有偏差：周围两百米没有自己人才叫
            }
            if (t == null) continue; var c = Order.Attack(t.Id); c.X = t.X; c.Z = t.Z; c.Dir = _fd + (A.Bm ? 0 : (R01() < .5f ? 1 : -1) * (.9f + .4f * R01())); c.HasDir = true; if (Send(u, c)) { _airT = _t + 9 / _k; return; }
        }
    }
    void Hover(Mode m)
    {
        foreach (var u in F.Units) { if (u.Cls != Cls.Air || !u.Here || Hands[u.Id] || Ad(u) is not { Hel: true } A) continue; var a = _a[u.Id]; if (a.Cd > 0) { a.Cd--; continue; } if (A.Cap > 0 && !A.Atk) Lift(u, a, m); else Gunship(u, a, m); }
    }
    // 武装直升机：带导弹的先打坦克，别的打炮和机枪、扎堆的人；防空太密就不进去
    void Gunship(Unit u, Note a, Mode m)
    {
        a.Cd = 5; if (T < 18 || u.Order.T == Ord.Attack && a.Till > _t) return; var fit = B.Ph.AirOf(u.K.Ac); bool msl = false; if (fit != null) foreach (var q in fit.Miss) msl |= q.N > 0 && q.M.Pen > 0; Unit b = null; float bs = 16; foreach (var e in E)
        {
            if (!Is(e, Q.Fight) || Friends(u, e.X, e.Z, 30)) continue; bool hv = e.Cls == Cls.Veh && Vd(e)?.Arm is { Length: > 1 } ar && ar[1] >= 30; float s = hv ? msl ? 85 : 0 : e.Cls == Cls.Veh ? 70 : e.Cls == Cls.Art ? 62 : e.K.Aam ? 50 : 26 + MathF.Min(60, e.N); if (House(e) >= 0) s -= 18; s += -Hot(e.X, e.Z, true) * 9 - D(e, u) * .02f + R01() * 14 - (Took(u, e) ? 22 : 0); if (s > bs) { bs = s; b = e; }
        }
        if (b != null) { var o = Order.Attack(b.Id); o.X = b.X; o.Z = b.Z; if (Send(u, o)) a.Till = _t + 35; return; } if (u.Order.T == Ord.Attack || m is not (Mode.Adv or Mode.Back)) return;
        float l = Cl(a.Lane * .7f, -420, 420), z = _zm - 90, x = Px(z, l), w = Pz(z, l); if (D(u, x, w) > 150) { var o = Order.Move(Cl(x, 40 - B.Half, B.Half - 40), Cl(w, 40 - B.Half, B.Half - 40)); o.Dir = _fd; o.HasDir = true; Send(u, o); a.Cd = 8; }                                 // 没目标：跟在前沿后头悬着看
    }
    // 运输直升机：带着人就找一块不烫的空地放下去，空着就回去接后头的班
    void Lift(Unit u, Note a, Mode m)
    {
        a.Cd = 6; if (u.Order.T is Ord.Land or Ord.Pick && _t - a.LastT < 60 || Boarding(u)) return; if (Full(u))
        {
            if (a.Lift < 0) a.Lift = _prep + R01() * 20 + 4; if (T < a.Lift) return; bool hold = m is Mode.Hold or Mode.Keep or Mode.Prep; var h = hold ? Tight(u, 150) : null; if (hold && h == null && T < a.Lift + 150) return; float px = _pt != null && m != Mode.Keep ? _pt.X : _gx, pz = _pt != null && m != Mode.Keep ? _pt.Z : _gz, pa = Al(px, pz), pl = La(px, pz), bs = -1e9f, bx = 0, bz = 0, bt = 0;
            for (int k = 0; k < 26; k++)
            {
                float x, z; if (hold) { float cl = h != null ? La(h) : pl, p = _zm - 40 - R01() * 70, l = cl + (R01() - .5f) * 220; x = Px(p, l); z = Pz(p, l); } else { float l = pl + (R01() < .5f ? -1 : 1) * (90 + R01() * 230), p = pa - 170 + R01() * 190; x = Px(p, l); z = Pz(p, l); }
                x = Cl(x, 60 - B.Half, B.Half - 60); z = Cl(z, 60 - B.Half, B.Half - 60); float t = Hot(x, z, true) + Hot(x, z, false) * .5f, s = -t * 1.5f + (Any(I, x, z, 260, Q.None) ? .5f : 0) - M0.Hyp(x - px, z - pz) * .0022f + R01() * .3f; if (s > bs) { bs = s; bx = x; bz = z; bt = t; }
            }
            if (bt > 3.4f && !hold) { float l = La(_gx, _gz) * .4f + a.Lane * .4f, p = _zm - 55; bx = Cl(Px(p, l), 60 - B.Half, B.Half - 60); bz = Cl(Pz(p, l), 60 - B.Half, B.Half - 60); } var o = Order.Of(Ord.Land); o.X = bx; o.Z = bz; o.V = 1; a.Cd = Send(u, o) ? 20 : 8; return;                       // 哪儿都太烫：放到自己人后头
        }
        if (m == Mode.Prep) return; Unit b = null; float ba = 1e9f; int room = RoomIn(u); foreach (var e in I) if (Rides(e) && e.N <= room && _zm - Al(e) > 140 && !Close(e, 450) && Al(e) < ba) { ba = Al(e); b = e; } if (b != null) { var o = Order.Of(Ord.Pick); o.Target = b.Id; o.X = b.X; o.Z = b.Z; if (Send(u, o)) { a.Cd = 20; a.Lift = 0; } }
    }
}
