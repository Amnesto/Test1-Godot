using System;
using System.Collections.Generic;

namespace Era.Sim;

// 散开打仗的军队：一个班一个班地从掩体到掩体往前推，机枪压住、突击班投弹冲壕、坦克带着步兵走、炮和飞机打露头的机枪和扎堆的人。
// 次序和数字照网页版 w1_ai.js（docs/spec/ai_ui.md 第 4 节）；对面是成列的军队时多出来的几条在 Mow、Escort
public sealed partial class Chief
{
    float _zm, _gx, _gz, _prep, _hx, _glT, _airT; bool _cw; Unit _fu; readonly Func<int, bool> _free; readonly List<int> _cov = [], _dorm = []; readonly Dictionary<int, float> _raid = []; // 前沿中位；要去的地方；准备射击到第几秒；一开始的横向中心；有没有能运人的车和直升机；能住人的房子
    readonly Dictionary<Kind, int> _atK = [];
    static bool Mg(Unit u) => u.K.Mg; static bool Crew(Unit u) => u.Cls == Cls.Art; static float Wt(Unit u) => u.K.Modern ? u.N * MathF.Max(.3f, u.K.Atk) * (u.K.Mg ? 1.6f : 1) * (1 - .007f * MathF.Min(100, u.Sup)) : Lore.Might(u);
    VehDef Vd(Unit u) => u.K.Vh != null && B.Db.Veh.TryGetValue(u.K.Vh, out var v) ? v : null; AirDef Ad(Unit u) => u.K.Ac != null && B.Db.Air.TryGetValue(u.K.Ac, out var a) ? a : null; int Seats(Unit u) => u.Cls == Cls.Veh ? Vd(u)?.Cap ?? 0 : u.Cls == Cls.Air ? Ad(u)?.Cap ?? 0 : 0; static bool Full(Unit u) => u.Riders is { Count: > 0 };

    void Houses()
    {
        _dorm.Clear();
        for (int h = 0; h < L.D.Houses.Length; h++) if (Rooms.Livable(L, h)) _dorm.Add(h);
    }
    int Waves(List<Unit> infantry)
    {
        _tmp.Clear(); _tmp.AddRange(infantry);
        _tmp.Sort((p, q) => Al(p) != Al(q) ? Al(q).CompareTo(Al(p)) : p.Id - q.Id);
        return (int)MathF.Ceiling(_tmp.Count * .6f);
    }

    // 网页版 WGen.dig。只在第一次看见敌人之前布置电脑部队，玩家中途打开代管也不重新摆兵。
    public override void Deploy()
    {
        var spec = B.Setup.Factions[F.I];
        if (!Auto || _old || spec.Zone is not { Length: >= 3 } zone) return;
        Houses();
        if (_dorm.Count == 0) return;
        bool defend = B.Defends(F);
        foreach (var u in F.Units) if (u.Fights && Foot(u) && !HasFpv(u)) I.Add(u);
        int front = Waves(I);
        I.Clear();
        for (int i = 0; i < F.Units.Count; i++)
        {
            var u = F.Units[i];
            if (u.Brain is not SquadBrain squad || !u.Fights || u.RideIn >= 0 || HasFpv(u) || !(Foot(u) || u.K.Mg) ||
                spec.Units[i].Fort >= 0 || spec.Units[i].House >= 0) continue;
            bool rear = _tmp.IndexOf(u) >= front;
            if (!defend && !rear && !u.K.Mg && !u.K.Snp) continue;
            int h = Den(u, defend ? 70 : 34, u.X, u.Z, zone);
            if (h < 0 && defend && (rear || u.K.Mg) && B.Setup.Point is { } p)
                h = Den(u, p.r + 45, p.x + Cl(u.X - p.x, -.7f * p.r, .7f * p.r), p.z, zone);
            if (h < 0) continue;
            var house = L.D.Houses[h];
            squad.Put(house.X, house.Z, F.HomeDir);
            u.Px = u.X; u.Pz = u.Z;
        }
        _tmp.Clear();
    }

    void BeginNew()
    {
        int n1 = Waves(I); _hx = 0; foreach (var u in M) { var a = _a[u.Id]; a.Lane = La(u); a.Hx = u.X; a.Hz = u.Z; a.Cd = (int)(R01() * 5); a.Wave = 0; _hx += a.Lane / Math.Max(1, M.Count); } for (int i = n1; i < _tmp.Count; i++) _a[_tmp[i].Id].Wave = 1; _cx = _hx;
        _prep = _role == Role.Att ? 14 : _role == Role.Meet ? 20 + R01() * 15 : 0; if (_pt != null && _role != Role.Meet) { _gx = _pt.X; _gz = _pt.Z; } else { Camp(_foe, out _gx, out _gz); if (B.Teams == 2) { float l = La(_gx, _gz) * .4f, a = Al(_gx, _gz); _gx = Px(a, l); _gz = Pz(a, l); } }
        Houses(); _cw = false; foreach (var u in F.Units) if (u.Here && Seats(u) > 0) _cw = true; if (_cw) Embark(); Weigh();
    }

    void New()
    {
        if (_guessFoe != _foe || _st % 5 == 0) Weigh(); if (_st % 20 == 0) _dorm.RemoveAll(h => !Rooms.Livable(L, h)); _look = 0; bool own = _pt != null && B.Same(_pt.Owner, F.I); Mode m; if (_role == Role.Att) m = T < _prep ? Mode.Prep : own ? Mode.Keep : Mode.Adv; else if (_role == Role.Def) m = _pt != null && (!own || _pt.Cap > .15f) ? Mode.Back : Mode.Hold;
        else if (T < _prep) m = Mode.Prep; else { int p = 0; foreach (var e in E) if (Foot(e) && Loose(e) && e.Speed > .4f && Any(I, e.X, e.Z, 130, Q.None)) p++; m = (_lead < -.14f && T < 900 && Late < .3f || p > I.Count * (Hard ? .25f : Easy ? .8f : .45f)) && !_bored || Patient() ? Mode.Hold : Mode.Adv; }  // 遭遇战：弱的一方或正被人压上来的先守一会儿
        _mode = m; Aim(); if (_st % 3 == 0 || _st < 3) Guns(m); if (HasAir) { Fly(m); Hover(m); } if (_mow && _st % 4 == 0) Escort();
        foreach (var u in M)
        {
            if (Dull(u)) continue; if (HasFpv(u)) { Fpv(u, m); continue; }
            var a = _a[u.Id]; if (u.K.Aam) Sam(u); else if (Foot(u)) Inf(u, m); else if (u.K.Msl != null && Crew(u) || u.K.Ags) Atm(u, m); else if (u.K.Mg) Nest(u, m); else if (u.Cls == Cls.Veh) { if (!(Seats(u) > 0 && Taxi(u, m))) Tank(u, m); } else if (u.Cls == Cls.Gen) Hq(u);
        }
    }
    // 往哪儿打
    void Aim()
    {
        if (_role != Role.Meet) return; ref var r = ref _rv[_foe]; if (B.Brawl) { if (Need()) { _gx = _pt.X; _gz = _pt.Z; } else { _gx = _eX; _gz = _eZ; } return; } if (!_seen && _sweep >= 0) { _gx = _eX; _gz = _eZ; return; }
        if (r.N > 0 && _t - _glT > 20 && M0.Hyp(r.X - _gx, r.Z - _gz) > 230) { _glT = _t; _gx = r.X; _gz = r.Z; }                                                                       // 敌人不在原来估计的那一带了
    }
    // 第一个看得见的、不是车的敌人
    static Unit Eye1(Unit u, out float d) { foreach (var c in u.Near) if (c.L && c.E.N > 0 && c.E.State != UState.Gone && c.E.Cls is not (Cls.Veh or Cls.Air)) { d = c.D; return c.E; } d = 1e9f; return null; }
    static bool Sees(Unit u, float r, int veh = 0) { foreach (var c in u.Near) { if (c.D > r) return false; if (c.L && Ok(c.E) && (veh == 0 || veh == 1 == (c.E.Cls == Cls.Veh))) return true; } return false; }       // veh：0 都算 1 只算车 2 不算车
    static bool About(Unit u, float r) => u.Near.Count > 0 && u.Near[0].D < r;

    // ---------- 掩体和房子 ----------
    // 敌人在哪个方向（单位向量）：近的、带重家伙的分量大
    void Facing(float x, float z, out float tx, out float tz)
    {
        float sx = Fx * .004f, sz = Fz * .004f; foreach (var e in E) { if (!Ok(e)) continue; float dx = e.X - x, dz = e.Z - z, d = M0.Hyp(dx, dz); if (d > 420 || d < 4) continue; float k = 1 / (d + 25) * (e.Cls == Cls.Gen ? .12f : e.Cls is Cls.Art or Cls.Veh ? 1.5f : 1); sx += dx / d * k; sz += dz / d * k; }
        float l = MathF.Max(1e-6f, M0.Hyp(sx, sz)); tx = sx / l; tz = sz / l;
    }
    static bool Roofed(Unit u) => Foot(u) && !HasFpv(u) || u.Cls == Cls.Gen || u.K.Mg;
    bool Held(int h) { foreach (var e in E) if (House(e) == h) return true; return false; } bool Burning(int h) => L.Houses[h]?.Fire is > .12f and < 1.9f;
    // 这栋房子值多少：装得下几个、有没有朝着那边的窗、墙结不结实。住不了返回 −1
    float Dwell(Unit u, int h, float tx, float tz)
    {
        if (!Rooms.Livable(L, h) || Burning(h) || Held(h)) return -1; var cv = B.Cover; var (a, b) = cv.Berths(h); int n = 0, f = 0; for (int i = a; i < b; i++) { ref var s = ref cv.S[i]; if (s.Dead || !cv.Free(i, u.O, u.N0)) continue; if (s.Side >= -1) n++; if (s.Side >= 0 && s.Nx * tx + s.Nz * tz > .35f) f++; }
        if (n < Math.Min(u.N, 4)) return -1; var H = L.D.Houses[h]; float w = MathF.Min(1, (float)n / u.N), q = MathF.Min(1, f / MathF.Max(2, MathF.Min(5, u.N * .45f))); return w * (.45f + .5f * q) + (u.K.Snp || u.K.Mg ? H.Rooms.Fl.Length > 1 ? .22f : .05f : 0) - (H.K is "barn" or "hall" ? .12f : 0);
    }
    // 就近找一栋能守的：守着的时候用。lim：不能比这更靠前
    int Den(Unit u, float R, float lim = 1e9f) => Den(u, R, u.X, u.Z, null, lim);
    int Den(Unit u, float R, float x, float z, System.Numerics.Vector2[] zone, float lim = 1e9f)
    {
        if (_dorm.Count == 0) return -1;
        Facing(x, z, out float tx, out float tz);
        int b = -1; float bs = .42f;
        foreach (int h in _dorm)
        {
            var H = L.D.Houses[h]; float d = M0.Hyp(x - H.X, z - H.Z);
            if (d > R + H.R || Al(H.X, H.Z) > lim || zone != null && !Skirmish.Inside(zone, H.X, H.Z)) continue;
            bool dup = false;
            foreach (var m in M) if (m != u && _a[m.Id].House == h && m.Order.T == Ord.Move) dup = true;
            float w = Dwell(u, h, tx, tz);
            if (w < 0) continue;
            float s = w - d / R * .45f - (dup ? .25f : 0);
            if (s > bs) { bs = s; b = h; }
        }
        return b;
    }
    // 附近能上的下一处掩体：朝目标左右几个方向各看两处，掩体好、离得近、不挤的最好；顺路的房子也算
    bool Next(Unit u, float gx, float gz, float len, out float bx, out float bz, out int house)
    {
        float dx = gx - u.X, dz = gz - u.Z, d = MathF.Max(1, M0.Hyp(dx, dz)), a0 = MathF.Atan2(dx, dz), tx = dx / d, tz = dz / d, bs = -1e9f; bx = bz = 0; house = -1; bool ok = false; _fu = u; var nc = Nc(u); var a = _a[u.Id]; if (_look >= 7 && _st > 3) return false; _look++; if (Hard) Danger(u, 6);            // 每秒最多替七支队伍挑路，剩下的下一秒再说
        for (int i = -2; i <= 2; i++) for (int j = 0; j < 2; j++)
            {
                float q = MathF.Min(j == 0 ? len * .62f : len, d + 6), w = a0 + i * .38f, x = u.X + MathF.Sin(w) * q, z = u.Z + MathF.Cos(w) * q; if (MathF.Abs(x) > B.Half - 20 || MathF.Abs(z) > B.Half - 20 || B.Nav.Cost(nc, x, z) > 14) continue; float bad = 0; foreach (var v in M) { if (v == u || v.Cls == Cls.Veh) continue; bool mv = v.Order.T == Ord.Move; if (M0.Hyp((mv ? v.Order.X : v.X) - x, (mv ? v.Order.Z : v.Z) - z) < 15) bad += .35f; }
                float c = 0; if (u.Cls != Cls.Veh) { B.Cover.Find(x, z, tx, tz, u.N, 15, _free, _cov); foreach (int s0 in _cov) c += Cover.Kinds[(int)B.Cover.S[s0].K].Q; c /= Math.Max(1, u.N); } float s = c * (Easy ? .5f : 1.15f) + (Easy ? (R01() - .5f) * .5f : Hard && X('h') ? -MathF.Min(.7f, Heat(u, x, z) * 22) : 0) + (d - M0.Hyp(gx - x, gz - z)) / len * .62f - bad - MathF.Abs(La(x, z) - a.Lane) * .0016f + (Wired(x, z) ? -.5f : 0); if (s > bs) { bs = s; bx = x; bz = z; ok = true; }
            }
        if (Roofed(u)) { float hot = About(u, 330) ? 1 : .62f; int cur = House(u); foreach (int h in _dorm) { var H = L.D.Houses[h]; float l = D(u, H.X, H.Z); if (l > len * 1.15f + H.R || h == cur) continue; float pr = (d - M0.Hyp(gx - H.X, gz - H.Z)) / len; if (pr < -.25f) continue; float w = Dwell(u, h, tx, tz); if (w < 0) continue; float s = w * 1.25f * hot + MathF.Min(1.05f, pr) * .62f - MathF.Abs(La(H.X, H.Z) - a.Lane) * .0016f; if (s > bs) { bs = s; bx = H.X; bz = H.Z; house = h; ok = true; } } }
        return ok;
    }
    bool Wired(float x, float z) { if (L.Wire == null) return false; int i = (int)MathF.Floor((x + B.Half) / 2), j = (int)MathF.Floor((z + B.Half) / 2); return i >= 0 && j >= 0 && i < B.L.D.Radius && j < B.L.D.Radius && L.Wire[j * B.L.D.Radius + i] != 0; }
    void Mv(Unit u, float x, float z, int house, bool run) { var o = Order.Move(Cl(x, 15 - B.Half, B.Half - 15), Cl(z, 15 - B.Half, B.Half - 15), run); o.House = house; var a = _a[u.Id]; a.House = house; if (u.Order.T == Ord.Move && Near(u.Order, o, 9)) return; Send(u, o); }
    bool Quick(Unit u) => u.Danger || _role == Role.Att && T < 75;
    bool Lodge(Unit u, float R, float lim, int cd) { int h = Den(u, R, lim); if (h < 0) return false; Mv(u, L.D.Houses[h].X, L.D.Houses[h].Z, h, false); _a[u.Id].Cd = cd; return true; }

    // 还有无人机时不编入一线步兵 I，免得被调去乘车、攻楼或护炮。最后一架落地后恢复步兵任务。
    static bool HasFpv(Unit u) => u.Brain is SquadBrain s && (s.FpvBusy || s.FpvStock > 0);
    void Fpv(Unit u, Mode m)
    {
        if (u.Brain is SquadBrain { FpvBusy: true }) return;
        foreach (var e in E)
        {
            float d = D(u, e);
            if (d < u.K.Near || d > u.K.Range || B.Sight.Known(F.I, e) > 1) continue;
            // 停下后交给小组按自由开火规则选目标。屋内也能从窗口放飞。
            if (House(u) >= 0) Shoot(u, e);
            else if (u.Order.T != Ord.Attack || u.Order.Target != e.Id || u.Charge) Halt(u);
            return;
        }
        if (u.Order.T == Ord.Attack) Halt(u);
        if (m is not (Mode.Adv or Mode.Back)) return;
        if (I.Count > 0) { Sam(u); return; } // 和防空组一样跟在步兵后面
        var a = _a[u.Id]; if (Moving(u) || a.Cd > 0 || u.Sup > 45) return;
        float x = m == Mode.Back ? _pt.X : _gx, z = m == Mode.Back ? _pt.Z : _gz;
        if (D(u, x, z) > 25 && Next(u, x, z, 70, out float nx, out float nz, out _)) { Mv(u, nx, nz, -1, false); a.Cd = 8; }
    }

    // ---------- 步兵班 ----------
    // 敌人占着房子：人手够就分两路去夺，留一个班在外头压着窗口；不够就先打，叫炮和坦克轰
    bool Raid(Unit u, Unit e, int h, Mode m)
    {
        float G = 0; foreach (var v in E) if (House(v) == h) G += v.N * MathF.Max(.3f, v.K.Atk) * (v.K.Mg ? 1.25f : 1) * (1 - MathF.Min(70, v.Sup) * .006f); if (G <= 0) G = Wt(e); var H = L.D.Houses[h]; _tmp.Clear(); float A = 0; foreach (var v in I) if (!v.K.Snp && !v.K.FoeV && !Storming(v) && v.Sup < 52 && v.Morale > 40 && D(v, H.X, H.Z) < H.R + 75) { _tmp.Add(v); A += Wa(v); }
        _tmp.Sort((p, q) => (q.K.Sto ? 1 : 0) - (p.K.Sto ? 1 : 0) is var c && c != 0 ? c : D(p, H.X, H.Z).CompareTo(D(q, H.X, H.Z)) is var k && k != 0 ? k : p.Id - q.Id); if (!_raid.TryGetValue(h, out float since)) _raid[h] = since = _t; float age = _t - since, need = m is Mode.Hold or Mode.Prep ? 3.2f : age > 70 ? 1.45f : age > 35 ? 1.9f : 2.4f; if (A < G * need) return false;
        int n = Math.Min(3, _tmp.Count > 2 ? _tmp.Count - 1 : _tmp.Count), done = 0; float g = 0; foreach (var v in _tmp) { if (done >= n || done > 0 && g > G * 3.4f) break; if (Hit(v, e)) { _a[v.Id].Cd = 8; g += Wa(v); done++; } } _raid[h] = _t; return done > 0; static float Wa(Unit v) => v.N * MathF.Max(.3f, v.K.Atk) * (v.K.Sto ? 1.5f : 1);
    }
    void Inf(Unit u, Mode m)
    {
        var a = _a[u.Id]; var e = Eye1(u, out float d); if (Storming(u)) { if (u.Order.House >= 0) return; if (e == null || u.Sup > 70 || u.N < u.N0 * .35f || !e.K.Modern && e.State == UState.Ok && d < 60 && Wt(e) > 2 * Wt(u)) { Halt(u); a.Cd = 4; } return; }   // 正在夺房子：由班长去打，不插手
        if (Save(u) || _mow && (BreakHold(u) || Mow(u, a, m))) return; bool tank = false; foreach (var c in u.Near) { if (c.D > 55) break; if (c.L && c.E.Cls == Cls.Veh) tank = true; } bool sto = u.K.Sto, can = u.Sup < 52 && u.Morale > 34 && !u.K.Snp && !u.K.FoeV && a.Cd <= 0;
        // 近了：压住了就投弹冲上去
        if (e != null && d < (sto ? 62 : 42) && can) { int eh = House(e); if (eh >= 0) { if (Raid(u, e, eh, m)) return; } else { float f = 0, g = 0; foreach (var v in I) if (D(v, e) < 70) f += v.N * MathF.Max(.3f, v.K.Atk); foreach (var v in E) if (D(v, e) < 30) g += Wt(v); if (f > g * (m == Mode.Hold ? 1.5f : 1.12f) / (sto ? 1.35f : 1) && (e.Sup > 26 || sto || f > g * 2 || e.State == UState.Rout)) { Hit(u, e); a.Cd = 6; return; } } }
        if (Moving(u) || a.Cd > 0 || u.Sup > 46 || u.Morale < 36) return; if (Easy && _role != Role.Def && T < _prep + a.Late) return;                  // 新手：各班陆陆续续才动身
        if (m is Mode.Hold or Mode.Prep or Mode.Keep)
        {
            if (tank && !u.K.FoeV && e != null && d < 30) return; if (House(u) < 0 && u.Cover < .8f && _t >= a.Dt) { a.Dt = _t + 16 + R01() * 10; bool at = _pt != null && _role != Role.Att && D(u, _pt.X, _pt.Z) < _pt.R + 90; if (Lodge(u, at ? 75 : 42, m == Mode.Prep ? Al(u) + 22 : 1e9f, 6)) return; }                                           // 旁边有空房子就住进去
            // 敌人逼近的地方去补
            if (a.Wave == 1 && _st % 5 == 0 && m != Mode.Prep) { Unit h = null; float hd = 1e9f; foreach (var q in E) if (Is(q, Q.Fight) && D(q, u) is var w && w < hd && Any(M, q.X, q.Z, 90, Q.None)) { hd = w; h = q; } if (h != null && hd > 120) { var v = Nr(I, h.X, h.Z, Q.None, out _); if (v != null && v != u && Next(u, v.X - Fx * 14, v.Z - Fz * 14, MathF.Min(70, MathF.Max(20, D(u, v))), out float x, out float z, out int hs)) { Mv(u, x, z, hs, Quick(u)); a.Cd = 8; } } }
            if (m == Mode.Keep && _pt != null && D(u, _pt.X, _pt.Z) > _pt.R + 30 && a.Wave == 0) { float l = La(_pt.X, _pt.Z) + (a.Lane - La(_pt.X, _pt.Z)) * .25f, p = Al(_pt.X, _pt.Z); if (Next(u, Px(p, l), Pz(p, l), 55, out float x, out float z, out int hs)) Mv(u, x, z, hs, Quick(u)); a.Cd = 5; } return;
        }
        bool push = Late > .4f || _bored; if (_role != Role.Def) { if (a.Wave == 1 && _zf - Al(u) < 46 && T < _prep + (Hard && X('w') ? 25 : 75)) return; if (Al(u) > _zm + (Easy ? 170 : 72) && !(e != null && d < 60)) { a.Cd = 3; return; } }                                                                              // 别一个班孤零零往前跑
        if (u.K.Snp) { if (e != null && d < 420) return; if (Al(u) < _zm - 40 && Next(u, Px(_zm, a.Lane), Pz(_zm, a.Lane), 60, out float x, out float z, out int hs)) { Mv(u, x, z, hs, false); a.Cd = 10; } return; }
        if (u.K.FoeV) { var v = Nr(E, u.X, u.Z, Q.Ok, out _); v = null; float vd = 1e9f; foreach (var q in E) if (q.Cls == Cls.Veh && D(q, u) is var w && w < vd) { vd = w; v = q; } if (v != null) { if (vd > 200 && Next(u, v.X, v.Z, 60, out float x, out float z, out int hs)) Mv(u, x, z, hs, false); return; } if (Al(u) > _zm - 20) return; }  // 反坦克班：等坦克送上来
        float px = m == Mode.Back ? _pt.X : _gx, pz = m == Mode.Back ? _pt.Z : _gz, sp = Cl(a.Lane - _hx, -210, 210) * (_pt != null && _role != Role.Meet ? .42f : Hard ? .68f : .85f) + Side(), gx = px + Rx * sp, gz = pz + Rz * sp; Unit b = null; float bd = 230; foreach (var q in E) if (Is(q, Q.Fight) && Lo.Hurts(u, q) && D(q, u) is var w && w < bd) { bd = w; b = q; }
        if (b != null && Al(b) - Al(u) > -40)                                                                                                                                             // 一路上有敌人就先冲着它去
        {
            gx = b.X; gz = b.Z; if (bd < 48 && !sto) { a.Cd = 2; if (push && b.K.Modern && Wt(u) > Wt(b) * .8f) { Hit(u, b); a.Cd = 6; } return; } if (House(u) >= 0 && bd < 190 && !sto) { a.Hw++; if (a.Hw < (16 + 10 * R01()) / _k * (push ? .4f : 1)) return; a.Hw = 0; }                                        // 占着窗口就多打一会儿再往前
        }
        else if (D(u, gx, gz) < 22) { if (_role == Role.Meet && !B.Brawl) { float p = Cl(Al(_gx, _gz) + 70, 40 - B.Half, B.Half - 40), l = La(_gx, _gz) * .6f; _gx = Cl(Px(p, l), 60 - B.Half, B.Half - 60); _gz = Cl(Pz(p, l), 60 - B.Half, B.Half - 60); } a.Cd = 6; return; }
        if (!Next(u, gx, gz, e != null ? 44 : 62, out float nx, out float nz, out int nh)) { a.Cd = _look >= 7 ? 0 : 4; return; } Mv(u, nx, nz, nh, Quick(u) || push); a.Cd = (int)((e != null ? 5 : 3) + R01() * (5 / _k));
    }
    // 对面是一排一排的人：远远地打，别凑上去；他们扑到跟前又挡不住，就轮流往后撤一段接着打。马跑得比人快，躲进屋里、林子里，或者就地打
    bool Mow(Unit u, Note a, Mode m)
    {
        Unit g = null; float gd = 1e9f; foreach (var c in u.Near) if (c.L && Ok(c.E) && !c.E.K.Modern && c.E.Cls != Cls.Gen) { g = c.E; gd = c.D; break; } if (g == null) return false; float r = MathF.Max(120, MathF.Min(u.K.Range > 0 ? u.K.Range * .8f : 300, 330));
        if (gd < (g.Horse ? 130 : 95) && a.Cd <= 0 && House(u) < 0 && !u.Pinned)
        {
            float s = 0, w = 0; foreach (var e in E) if (!e.K.Modern && Ok(e) && D(e, g) < 45) s += Lore.Might(e); foreach (var v in M) if (v.Cls != Cls.Veh && D(v, u) < 60) w += Lore.Might(v); if (s > w * 1.3f)
            {
                if (g.Horse) { if (gd > 60 && Lodge(u, 40, 1e9f, 8)) return true; } else if (((u.Id + (int)(T / 13)) & 1) == 0 || gd < 55)
                {
                    float q = To(g, u), hx = u.X + MathF.Sin(q) * 95, hz = u.Z + MathF.Cos(q) * 95; if (MathF.Abs(hx) > B.Half - 45 || MathF.Abs(hz) > B.Half - 45) { q = MathF.Atan2(-u.X, -u.Z) + (((u.Id & 1) == 0) ? 1.2f : -1.2f); hx = u.X + MathF.Sin(q) * 95; hz = u.Z + MathF.Cos(q) * 95; } if (Next(u, hx, hz, 90, out float x, out float z, out int h)) { Mv(u, x, z, h, true); a.Cd = 7; a.Hw = 0; return true; }
                }
            }
        }
        if (gd > r) return false; if (_role == Role.Att && m == Mode.Adv && gd > 150 && ++a.Hw > 40) { a.Hw = 20; return false; } if (u.Order.T == Ord.Move && gd < r * .8f && gd > 60 && a.Cd <= 0 && !u.Run) { Halt(u); a.Cd = 8; } return true;
    }
    // 马队冲着炮和机枪来了：最近的班靠到旁边去护着
    void Escort()
    {
        foreach (var g in M)
        {
            if (!Crew(g) || g.RideIn >= 0) continue; Unit c = null; float cd = 260; foreach (var e in E) if (Ok(e) && !e.K.Modern && e.Cls != Cls.Gen && D(e, g) is var d && d < (e.Horse ? 260 : 140) && d < cd) { cd = d; c = e; } if (c == null || Any(I, g.X, g.Z, 32, Q.None)) continue; Unit b = null; float bd = 170; foreach (var u in I) if (_a[u.Id].Cd <= 0 && !Storming(u) && u.Sup < 60 && D(u, g) is var d && d < bd) { bd = d; b = u; }
            if (b == null) continue; float q = To(g, c); Mv(b, g.X + MathF.Sin(q) * 13, g.Z + MathF.Cos(q) * 13, -1, true); _a[b.Id].Cd = 12;
        }
    }

    // ---------- 机枪、连部 ----------
    void Nest(Unit u, Mode m)
    {
        var a = _a[u.Id]; if (Moving(u) || a.Cd > 0 || u.Sup > 45) return; if (m != Mode.Adv && House(u) < 0 && u.Cover < .8f && _t >= a.Dt) { a.Dt = _t + 25; if (Lodge(u, 38, 1e9f, 10)) return; }                                   // 机枪架进楼里
        if (Sees(u, 430)) { a.Idle = 0; return; } a.Idle++; if (m is not (Mode.Adv or Mode.Back)) return; if (I.Count == 0 && a.Idle > 7) { float ex = m == Mode.Back ? _pt.X : _gx, ez = m == Mode.Back ? _pt.Z : _gz; if (D(u, ex, ez) > 25 && Next(u, ex, ez, 70, out float x1, out float z1, out int h1)) { Mv(u, x1, z1, h1, false); a.Cd = 8; } return; }                              // 步兵打光了：机枪组自己往前去
        float gap = _zm - Al(u); if (a.Idle > 14 && gap > 55 || gap > 150) { float l = Cl(a.Lane * .7f + La(_gx, _gz) * .3f, 40 - B.Half, B.Half - 40), z = Al(u) + MathF.Min(110, gap); if (Next(u, Px(z, l), Pz(z, l), MathF.Min(100, gap), out float x, out float w, out int h)) { Mv(u, x, w, h, false); a.Cd = 12; a.Idle = 0; } }
    }
    void Hq(Unit u)
    {
        var a = _a[u.Id]; if (Moving(u) || a.Cd > 0 || I.Count == 0) return; float s = 0; foreach (var v in I) s += La(v) / I.Count; float z = _zm - 52, x = Px(z, s), w = Pz(z, s), d = D(u, x, w); if (_mow && Any(E, u.X, u.Z, 120, Q.Fight)) { x = u.X - Fx * 80; w = u.Z - Fz * 80; d = 80; } if (d > 45 && Next(u, x, w, MathF.Min(80, d), out float nx, out float nz, out int h)) Mv(u, nx, nz, h, false); a.Cd = 8;
    }

    // ---------- 坦克 ----------
    // 打不过又打不动的铁皮车就躲开：0 没事 1 已经安排了
    bool Shun(Unit u, Note a)
    {
        Unit f = null; float fd = 1e9f; foreach (var e in E) if (e.Cls == Cls.Veh && Ok(e) && D(u, e) is var d && d < 650 && d < fd && !Lo.Hurts(u, e) && Lo.Reach(e.K, u.K) > d * .8f) { f = e; fd = d; } if (f == null) return false; if (a.Cd > 0 || Moving(u)) return true; Danger(u); float here = Heat(u, u.X, u.Z, 2.2f); if (here < 1e-3f || _look >= 6) return true; _look++; float q = To(f, u);
        float gx = Cl(u.X + MathF.Sin(q) * 160, 30 - B.Half, B.Half - 30), gz = Cl(u.Z + MathF.Cos(q) * 160, 30 - B.Half, B.Half - 30); if (Step1(u, gx, gz, MathF.Max(40, D(u, gx, gz)), here, 1, out float x, out float z, out _)) { var o = Order.Move(x, z, true); o.Rev = Vd(u)?.Cw == true; Send(u, o); a.Cd = 8; } return true;
    }
    void Tank(Unit u, Mode m)
    {
        var a = _a[u.Id]; var V = Vd(u); bool imm = u.Veh?.Immobile == true; if (V == null) return; if (!imm && !a.Gone && u.Veh != null && u.Veh.Hp < .42f) { a.Gone = true; float z = Cl(_zm - 150, 40 - B.Half, B.Half - 40); if (Next(u, Px(z, La(u)), Pz(z, La(u)), MathF.Min(150, MathF.Abs(z - Al(u)) + 20), out float x, out float w, out _)) Send(u, Order.Move(x, w, true)); a.Cd = 30; return; }  // 打残了还能动就退下去
        if (a.Gone) return; if (B.Ph.VehAa(V.Key) != null && !(V.W.Length > 0 && V.W[0].K == 'g')) { Flak(u, m); return; } if (Shun(u, a)) return; if (V.Cw) { Tank3(u, m, V); return; } if (imm || m == Mode.Prep || u.Order.T == Ord.Move && Moving(u) && _st % 3 != 0) return;
        Unit t = null; bool any = false; foreach (var c in u.Near) { if (c.D > 330) break; if (!c.L || !Ok(c.E)) continue; any = true; if (t == null && (c.E.Cls == Cls.Veh || Crew(c.E)) && Lo.Hurts(u, c.E)) t = c.E; }                                        // 前面有能打穿坦克的炮就先对付它
        if (m is Mode.Hold or Mode.Keep) { Unit h = null; float hd = 330; foreach (var e in E) if (Ok(e) && Lo.Hurts(u, e) && D(e, u) is var d && d < hd && Any(M, e.X, e.Z, 110, Q.NoVeh)) { hd = d; h = e; } if (h != null && hd > 60 && a.Cd <= 0) { Shoot(u, h); a.Cd = 10; } return; }
        if (!V.Whl && I.Count > 0 && Al(u) > _zm + 30 && !Any(I, u.X, u.Z, 100, Q.None)) { if (Moving(u) && any) Halt(u); return; } if (a.Cd > 0) return; Unit b = null; float bs = 1e9f; foreach (var e in E) if (Is(e, Q.Fight) && Lo.Hurts(u, e) && D(e, u) is var d && d < 260) { float s = d - (e.K.Mg ? 70 : 0); if (s < bs) { bs = s; b = e; } }
        if (b != null && (D(b, u) > 40 || t != null)) { Shoot(u, t ?? b); a.Cd = 12; return; } float px = m == Mode.Back ? _pt.X : _gx, pz = m == Mode.Back ? _pt.Z : _gz, l = (a.Lane - _hx) * .35f + _side, gx = px + Rx * l, gz = pz + Rz * l, g = D(u, gx, gz); if (g < 25) return; float q = MathF.Min(g, 70); Send(u, Order.Move(u.X + (gx - u.X) / g * q, u.Z + (gz - u.Z) / g * q)); a.Cd = 6;
    }
    // 防空车：跟在步兵后面五六十米，有步兵冲到跟前就停下来扫
    void Flak(Unit u, Mode m)
    {
        var a = _a[u.Id]; if (a.Cd > 0 || u.Veh?.Immobile == true || m == Mode.Prep) return; if (Moving(u)) { if (Sees(u, 260, 2)) { Halt(u); a.Cd = 6; } return; } if (Planes.Count > 0 && _t - u.ShotT < 5 || I.Count == 0) return; float s = 0; foreach (var v in I) s += La(v) / I.Count; float x = s * .5f + a.Lane * .5f, z = _zm - 58, gx = Px(z, x), gz = Pz(z, x), d = D(u, gx, gz);
        if (d > 55 && Next(u, gx, gz, MathF.Min(d, 90), out float nx, out float nz, out _)) Mv(u, nx, nz, -1, false); a.Cd = 7 + (int)(R01() * 4);
    }

    // ---------- 炮 ----------
    // 准备射击轰战壕，之后打看见的；没目标就继续骚扰
    void Guns(Mode m)
    {
        foreach (var u in M)
        {
            if (u.Cls != Cls.Art || u.K.Mg || u.K.Aag || u.K.Ags || u.K.Msl != null || u.Guns is { Length: > 0 } q && !q[0].Set) continue; var a = _a[u.Id]; bool vis = u.Tgt != null && u.Order.T != Ord.Bomb || u.Order.T == Ord.Bomb && Sees(u, u.K.Range * .9f); if (vis && T > 8) { if (u.Order.T == Ord.Bomb) Halt(u); a.Bomb = 0; continue; } if (u.Ammo < 14) continue;
            if (u.K.Lob && (m is Mode.Prep or Mode.Adv && T < _prep + 30 || u.Order.T == Ord.Bomb && T - a.Bomb < 26)) { if (u.Order.T != Ord.Bomb && Known(u, out float x, out float z, out int h)) { var o = Order.Of(Ord.Bomb); o.X = x; o.Z = z; o.House = h; o.R = h >= 0 ? MathF.Max(3, MathF.Max(L.D.Houses[h].W, L.D.Houses[h].D) / 2) : 9; if (Send(u, o)) a.Bomb = T; } } else if (u.Order.T == Ord.Bomb) Halt(u);
            else if (u.K.Lob && a.Cd <= 0 && T > 8 && Known(u, out float x, out float z, out int h, true)) { var o = Order.Of(Ord.Bomb); o.X = x; o.Z = z; o.House = h; o.R = 9; if (Send(u, o)) a.Bomb = T; a.Cd = 12; }                                             // 别人看得见、自己看不见的扎堆的人，曲射炮也够得着
            if (!Moving(u) && m == Mode.Adv && _zm - Al(u) > (u.K.Mo ? 260 : 520) && !vis && a.Cd <= 0) { float s = u.K.Mo ? 120 : 150, l = La(u) * .8f, p = Al(u) + s; if (Next(u, Px(p, l), Pz(p, l), s, out float nx, out float nz, out _) && B.Nav.Cost(Nc(u), nx, nz) < 8) { Send(u, Order.Move(nx, nz)); a.Cd = 30; } }                                    // 跟不上了往前挪
        }
    }
    // 往哪儿轰：图上看得出来的战壕、碉堡，看见过的敌人、他们待的房子，据点。live 只要刚看见的敌人
    bool Known(Unit u, out float bx, out float bz, out int house, bool live = false)
    {
        float bs = -1e9f, x1 = 0, z1 = 0; int h1 = -1; bool ok = false; void Try(float x, float z, int h, float w) { float d = D(u, x, z); if (d > u.K.Range * .95f || d < u.K.Near + 10 || Friends(u, x, z, 34)) return; float s = w + R01() * 60 - MathF.Abs(La(x, z) - La(_gx, _gz)) * .22f - MathF.Abs(Al(x, z) - Al(_gx, _gz)) * .06f; if (s > bs) { bs = s; x1 = x; z1 = z; h1 = h; ok = true; } }
        foreach (var e in E) if (Is(e, Q.Fight) && e.Cls != Cls.Veh && B.Sight.Known(F.I, e) < 4) { float w = e.K.Modern ? 15 : 25 + MathF.Min(60, e.N * .4f); int h = House(e); Try(e.X, e.Z, h, w); if (!live) Try(e.X, e.Z, h, w); }
        if (!live) { foreach (var t in L.D.Trenches) if (t.K != "c" && t.Dug > .5f) for (float s = 10; s < t.L.Len; s += 24) { var (x, z, _, _) = t.L.Pt(s); if (Al(x, z) > _zf + 90) Try(x, z, -1, 0); } foreach (var p in L.D.Pills) if (Al(p.X, p.Z) > _zf + 90) Try(p.X, p.Z, -1, 0); if (_pt != null && _role == Role.Att) Try(_pt.X, _pt.Z, -1, 0); }
        bx = x1; bz = z1; house = h1; return ok;
    }
}
