using System;
using System.Collections.Generic;

namespace Era.Sim;

// 成列打仗的军队：推进、列阵、对射、冲锋、预备队、散兵、骑兵、象和战车、火炮。次序和数字照网页版 ai2.js（docs/spec/ai_ui.md 第 3 节）
public sealed partial class Chief
{
    static bool Shy(Kind k) => k.Skirm == 1 && (k.Range > 150 || k.Proj != null); static bool Far(Kind k) => k.Range > 150 && k.Proj == null;      // 散开打的；线膛枪
    static bool Staked(Unit u) => u.K.Stake && u.Form == Form.Line && u.Still > 16 && Ok(u); static bool Walled(Unit u) => u.K.Wall && u.Form == Form.Line && u.Still > 2.5f && Ok(u);
    // 马没见过象，靠近了会慌：自己这边有象的就见惯了
    bool Fearful(Unit e) { if (!e.Horse || e.Big != BigK.No) return false; foreach (var u in B.Fac[e.Fac].Units) if (u.Big == BigK.Elephant) return false; return true; }
    bool _deep, _har, _lost; float _cmT; readonly List<Unit> _ln = [];                              // 纵深厚、带刀矛的军队；先放骑射手出去；据点丢了；守方反击到什么时候；没进院子的步兵

    bool _mountedOnly;
    void BeginOld()
    {
        // 阵营原编成没有步炮、骑射、战象或战车才由骑兵自成正面。混编部队伤亡后仍按原战术打。
        _mountedOnly = _role == Role.Meet && F.Units.TrueForAll(u => u.Cls == Cls.Gen ||
            u.Cls == Cls.Cav && !u.HorseArcher && u.Big == BigK.No && !u.K.Scy);
        _mode = _role == Role.Att ? Mode.Adv : Mode.Hold; float fz = -1e9f, n = 0; _cx = 0; _ln.Clear(); foreach (var u in M) { _cx += La(u); n++; if (Foot(u) && u.Form != Form.Garrison) { _ln.Add(u); fz = MathF.Max(fz, Al(u)); } } _cx /= MathF.Max(1, n); bool line = false;
        foreach (var u in M) { var a = _a[u.Id]; a.Lane = La(u); a.Hx = u.X; a.Hz = u.Z; a.Hd = u.Dir; a.J = Job.None; if (Foot(u)) { a.J = u.Form == Form.Garrison ? Job.Fort : Shy(u.K) ? Job.Skirm : fz - Al(u) > 38 ? Job.Reserve : Job.Line; line |= a.J == Job.Line; } } if (!line) foreach (var u in M) if (_a[u.Id].J == Job.Reserve) _a[u.Id].J = Job.Line;
        // 院子就在战场中间：派一个营去占
        if (_role == Role.Meet && _ln.Count >= 3) foreach (var g in B.Goals) if (g.K == GoalK.Fort && g.Owner < 0 && MathF.Abs(Al(g.X, g.Z) - (fz + _eA) / 2) < 130 && MathF.Abs(La(g.X, g.Z) - _cx) < 230) { Unit b = null; float bs = 1e9f; foreach (var u in _ln) { float s = MathF.Abs(La(u) - La(g.X, g.Z)) - (u.K.Skirm > 0 ? 1000 : 0); if (s < bs) { bs = s; b = u; } } if (b != null) { _a[b.Id].J = Job.Farm; _a[b.Id].House = g.Fort; } break; }
        // 祖鲁人的牛角阵：两翼的青年团远远绕过去
        if (F.Nation == "zu") { _tmp.Clear(); foreach (var u in _ln) if (u.K.Spd > 1.1f) _tmp.Add(u); _tmp.Sort((p, q) => La(p) != La(q) ? La(p).CompareTo(La(q)) : p.Id - q.Id); if (_tmp.Count > 3) for (int i = 0; i < Math.Max(1, _tmp.Count >> 2); i++) { _a[_tmp[i].Id].Horn = -1; _a[_tmp[_tmp.Count - 1 - i].Id].Horn = 1; } }
        _deep = false; foreach (var u in _ln) _deep |= !(u.K.Range > 0); Appraise();
    }
    // 掂量双方：炮多先轰一阵，弓弩强就站住等，对面只有刀矛就让他们冲过来。只算看见的，没看见的按自己这边的样子补上
    void Appraise()
    {
        float mine = 0, gun = 0, egun = 0, sh = 0, esh = 0, fp = 0, efp = 0, all = 0, ha = 0; bool art = false; foreach (var u in M) { float w = Lore.Worth(u); if (u.Cls == Cls.Gen) continue; mine += w; if (u.Cls == Cls.Art) { gun += w; art = true; } if (Foot(u) && u.K.Proj != null) sh += w * Sq(u.K.Range / 125); if (u.K.Range > 0) fp += w; if (u.HorseArcher) ha += w; }
        foreach (var e in E) { float w = Lore.Worth(e); if (e.Cls == Cls.Gen || _foe >= 0 && e.Fac != _foe) continue; all += w; if (e.Cls == Cls.Art) egun += w; if (Foot(e) && e.K.Proj != null) esh += w * Sq(e.K.Range / 125); if (e.K.Range > 0) efp += w; } float un = mine > 0 ? M0.Clamp01(1 - all / mine) : 0; egun += un * gun; esh += un * sh; efp += un * fp; float tot = all + un * mine;
        float d = gun - egun; _wait = art && d > 350 ? 130 : art && d >= 0 ? 55 : 18; if (Hard && X('p') && d >= -150) _wait += 45; if (Easy) _wait = 12; if (sh > 1500 && sh > esh * 1.5f) _wait = MathF.Max(_wait, 150); if (fp > .35f * mine && efp < .08f * tot) _wait = MathF.Max(_wait, 420); _har = ha > .22f * mine && esh < ha * .62f; if (_har) _wait = MathF.Max(_wait, 190); Weigh();
    }
    static float Sq(float v) => v * v;

    void Old()
    {
        _ln.Clear(); foreach (var u in I) if (u.Form != Form.Garrison) _ln.Add(u);
        if ((_st == 2 || _st == 7 || _st == 14) && _mode == Mode.Hold) Appraise();
        else if (_guessFoe != _foe || _st % 5 == 0) Weigh();
        if (_role == Role.Att) _mode = T > 12 ? Mode.Adv : Mode.Hold;
        else if (_role == Role.Meet)
        {
            if (_mode == Mode.Hold) { if ((T > _wait && (_close > 170 || T > _wait + 70 || _lead < -.05f) || _bored || Late > .3f) && !Patient()) _mode = Mode.Adv; }
            else if (!Easy && _seen && _lead > (Hard ? -.05f : .12f) && _close < (Hard ? 220 : 150) && T < 600 && Late <= 0 && !_bored && Comes()) { _mode = Mode.Hold; _wait = T + 60; }                                              // 占着上风，对方又自己送上来：站住打
            else if (Patient()) { _mode = Mode.Hold; _wait = T + 5; foreach (var u in M) if (!(u.Near.Count > 0 && u.Near[0].D < 250)) { var a = _a[u.Id]; a.Hx = u.X; a.Hz = u.Z; a.Set = true; } }
        }
        else { if (_close < 118) _cmT = T + 22; _mode = T < _cmT ? Mode.Adv : Mode.Hold; }                    // 守方：站住等，敌人贴上来就反击一阵
        _lost = _pt != null && _role == Role.Def && (!B.Same(_pt.Owner, F.I) || _pt.Cap > .2f); if (_dash) { Dash(); return; }
        foreach (var u in M) { if (Dull(u)) continue; if (Foot(u)) Inf(u); else if (u.Cls == Cls.Cav) Cav(u); else if (u.Cls == Cls.Art) Art(u); else Boss(u); }
    }
    bool Comes() { foreach (var e in E) if (Is(e, Q.Body | Q.Foot) && e.Speed > .5f) return true; return false; }

    // ---------- 步兵 ----------
    // 冲着我来的马队、象、战车
    Unit Threat(Unit u, out float bd)
    {
        Unit b = null; bd = 1e9f; foreach (var e in E) { if (e.Cls != Cls.Cav || e.State != UState.Ok) continue; float d = D(e, u); if (d > 165 || d >= bd) continue; float tow = MathF.Cos(M0.Wrap(To(e, u) - e.Dir)), r = e.Charge && tow > .3f || e.Speed > 3 && tow > .92f ? 165 : e.Speed > 2 && tow > .6f ? 125 : 62; if (d < r) { b = e; bd = d; } } return b;
    }
    // 看得见的、最近的
    static Unit See(Unit u, bool gar, out float d) { foreach (var c in u.Near) if (c.L && Ok(c.E) && c.E.Cls is not (Cls.Gen or Cls.Veh or Cls.Air) && (gar || c.E.Form != Form.Garrison)) { d = c.D; return c.E; } d = 1e9f; return null; }
    bool NearShooter(Unit u, float r) { foreach (var m in _ln) if (m != u && !(m.K.Range > 0) && D(m, u) < r) return true; return false; }

    void Inf(Unit u)
    {
        var a = _a[u.Id]; if (u.Form == Form.Garrison) { if (OnWall(u)) Wall(u); return; } bool pk = u.Pike, mel = !(u.K.Range > 0) || u.Spent; if (u.Spent && a.J == Job.Skirm) a.J = Job.Line; var c = Threat(u, out float cd); bool big = c != null && c.Big != BigK.No;
        if (c != null && Staked(u) && u.Engaged <= 0) return;                                                       // 站在木桩后面照样放箭
        if (c != null && (pk || u.Spear) && u.Form != Form.Square && u.Engaged <= 0)
        {
            var q = Foe1(u, Q.Foot | Q.Ok, out float qd); if (!(q != null && qd < 45) && cd < 135)
            {
                float w = To(u, c); Halt(u); bool other = false; if (!u.K.NoSq) foreach (var e in E) if (e != c && Is(e, Q.Cav | Q.Ok) && D(e, u) < 130 && MathF.Abs(M0.Wrap(To(u, e) - w)) > 1.3f) other = true;
                if (other && R01() < .6f * _k) { Shape(u, Form.Square); a.Sq = 6; } else u.Want = w; return;
            }
        }
        // 没有刺刀的躲到枪阵后面；身边没有枪阵的刀手就迎上去围着砍
        else if (c != null && !big && u.K.NoSq && u.Engaged <= 0)
        {
            Unit p = null; float pd = 150; foreach (var m in _ln) if (m != u && (m.Pike || m.Spear) && D(m, u) < pd) { p = m; pd = D(m, u); }
            if (p != null) { if (a.Hide <= 0 && cd > 34) { float w = MathF.Atan2(p.X - c.X, p.Z - c.Z); a.Hide = 9; Go(u, p.X + MathF.Sin(w) * 23, p.Z + MathF.Cos(w) * 23, w + C.PI, true); } } else if (mel && cd < 66 && a.Cd <= 0) { Hit(u, c); a.Cd = 26; return; } if (a.Hide > 0) { a.Hide--; return; }
        }
        else if (c != null && !big && u.Form != Form.Square && u.Engaged <= 0) { var q = Foe1(u, Q.Foot | Q.Ok, out float qd); if (!(q != null && qd < 70 && cd > 110) && R01() < .75f * _k) { Halt(u); Shape(u, Form.Square); a.Sq = 6; return; } }
        if (u.Form == Form.Square) { if (c != null) a.Sq = 7; else if (--a.Sq <= 0) Shape(u, a.J == Job.Skirm ? Form.Skirm : _mode == Mode.Adv && !_deep && !Any(E, u.X, u.Z, 130, Q.None) ? Form.Column : Form.Line); return; }
        // 象和战车冲过来：老兵站定，队伍自己会让出通道；等它们慢下来再围上去捅
        if (big && !pk && u.Engaged <= 0 && a.J != Job.Skirm && u.Form != Form.Skirm)
        {
            bool slow = c.Big == BigK.Elephant ? cd < 16 + c.Hd : c.Speed < 2.6f && cd < 34; if (slow && a.Cd <= 0 && u.Morale > 30) { Hit(u, c); a.Cd = 24; return; }
            if (cd < 95) { if (u.Form == Form.Column) Shape(u, Form.Line); if (u.Order.T != Ord.Hold && !(u.Charge && u.Order.Target >= 0 && D(B.Units[u.Order.Target], u) < 40)) Halt(u); u.Want = To(u, c); return; }
        }
        if (u.Engaged > 0 && u.Charge || Save(u)) return; var n = Foe1(u, Q.Fight, out float nd); var v = See(u, false, out float vd); float hard = u.K.NoSq ? -14 : u.K.Atk > 1.3f ? 14 : 0;
        // 白刃：对方动摇就上；高地兵、老近卫更敢上
        if (!mel && n != null && nd < 78 && Foot(n) && n.Form != Form.Garrison && u.Fat < .6f && a.Cd <= 0 && n.Morale < 44 + hard && u.Morale > n.Morale + 12 - hard * .7f) { Hit(u, n); a.Cd = 25; return; }
        if (n != null && nd < 62 && n.Cls == Cls.Art && a.Cd <= 0) { Hit(u, n); a.Cd = 20; return; } if (u.Charge && a.Cd < 8) Halt(u); if (u.Charge) return;
        if (L.D.Runs.Length > 0 && Man(u)) return; if (a.J == Job.Skirm) { Skirm(u, n, nd, v, vd); return; }
        // 火枪手让开扑上来的刀枪
        if (u.K.NoSq && !mel) { if (a.Back > 0) { a.Back--; return; } if (n != null && Foot(n) && !(n.K.Range > 0) && nd < 46 && a.Cd <= 0 && NearShooter(u, 130)) { Go(u, u.X - Fx * 48, u.Z - Fz * 48, _fd, true); a.Back = 7; a.Cd = 20; return; } }
        if (a.J == Job.Farm) { Farm(u); return; }
        // 据点告急：最近的三个营加预备队去夺回来
        if (_lost && (a.J == Job.Reserve || Rank(u, _pt.X, _pt.Z, false) < 3))
        {
            var e = Nr(E, _pt.X, _pt.Z, Q.Fight | Q.NoArt, out float ed); if (e != null && ed < _pt.R + 40 && D(e, u) < 95 && u.Morale > 42 && a.Cd <= 0 && e.Form != Form.Garrison) { Hit(u, e); a.Cd = 24; return; }
            if (_pt.Fort >= 0 && _pt.Unit >= 0 && B.Foe(F.I, B.Units[_pt.Unit].Fac)) { Storm(u, B.Units[_pt.Unit], _pt.Fort); return; } if (!(v != null && vd < 85)) { float s = (u.Id % 3 - 1) * 34; Go(u, _pt.X + Rx * s - Fx * 14, _pt.Z + Rz * s - Fz * 14, _fd, D(u, _pt.X, _pt.Z) > 40); return; }
        }
        if (Scale(u, mel, v, vd)) return; if (_deep && u.K.NoSq && !mel && Slot(u)) return; if (mel && Fray(u)) return; if (_mode == Mode.Hold) { Stand(u, n, nd, mel ? null : v, vd); return; } Push(u, n, nd, mel ? null : v, vd);
    }
    // 在离 (x,z) 近的步兵里排第几。only：只算前线的
    int Rank(Unit u, float x, float z, bool only) { int n = 0; float d = D(u, x, z); foreach (var m in _ln) if (m != u && (!only || _a[m.Id].J == Job.Line) && (D(m, x, z) is var q && (q < d || q == d && m.Id < u.Id))) n++; return n; }

    // 火枪手被自己人挡住枪口：就近找个空当站过去。返回 true 表示这一拍安排好了
    bool Slot(Unit u)
    {
        var a = _a[u.Id]; float R = u.K.Range; if (a.Fs > 0) { a.Fs--; if (u.Order.T == Ord.Move) return true; a.Fs = 0; } if (u.Tgt != null || u.Engaged > 0) { a.Blk = 0; return false; } var e = Foe1(u, Q.Fight | Q.NoGar, out float bd); if (e == null || bd >= R + 55) { a.Blk = 0; return false; }
        if (bd < R * .95f && !Blocked(u, u.X, u.Z, e, bd)) { a.Blk = 0; return false; } if (++a.Blk < 4) return false; a.Blk = 0; float bs = 70, bx = 0, bz = 0; for (int i = -8; i <= 8; i++) for (int j = -1; j <= 4; j++)
            {
                float x = u.X + Rx * i * 11 + Fx * j * 11, z = u.Z + Rz * i * 11 + Fz * j * 11, d = D(e, x, z); if (d > R * .9f || d < 48 && !(e.K.Range > 0)) continue; float s = M0.Hyp(x - u.X, z - u.Z) + MathF.Abs(d - 72) * .25f; if (s >= bs) continue; bool hit = false;
                foreach (var m in Pals) if (m != u && MathF.Abs((m.X - x) * Rx + (m.Z - z) * Rz) < (m.Hw + u.Hw) * .92f && MathF.Abs((m.X - x) * Fx + (m.Z - z) * Fz) < m.Hd + u.Hd + 3) { hit = true; break; } if (hit || Blocked(u, x, z, e, d) || B.Nav.Cost(NavC.Foot, x, z) > 6) continue; bs = s; bx = x; bz = z;
            }
        if (bs >= 70) return false; a.J = Job.Line; a.Hx = bx; a.Hz = bz; a.Fs = 12; Go(u, bx, bz, To(bx, bz, e), bs > 30); return true;
    }
    // 没有枪的步兵：长枪慢慢推过去，刀盾手跑着扑过去
    bool Fray(Unit u)
    {
        var a = _a[u.Id]; bool pk = u.Pike || u.Spear, hot = u.Recent > 6, hold = _mode == Mode.Hold; Unit e = null; float bs = 1e9f, d = 0; foreach (var q in E) { if (!Is(q, Q.Body)) continue; float w = D(q, u); if (w > 400) continue; float s = w + Claims(q, u) * 30 - (Hard ? 45 * Cl(Edge(u, q) - 1, -1, 1) : 0); if (s < bs) { bs = s; e = q; d = w; } } if (e == null) { a.Hold = 0; return false; }
        float R = a.Horn != 0 || !pk && Far(e.K) ? MathF.Max(112, e.K.Range * .8f) : hold ? pk ? 50 : 78 : pk ? 92 : 112; if (e.K.Modern) R = MathF.Max(R, 130); if (hold && u.Spear && Walled(u) && !(e.K.Range > 0)) { a.Hold = 0; return false; } if (d > R && !(hot && d < 135)) { a.Hold = 0; return false; } a.Hold++;
        bool alone = true; foreach (var m in _ln) if (m.K.Range > 0 && _a[m.Id].J == Job.Line) alone = false; bool go = !pk || hold || d < 58 || hot || a.Hold > 14 || e.Morale < 66 || e.Cls == Cls.Art || alone;
        if (go && a.Cd <= 0 && u.Morale > 26 && (!pk || e.Pike || u.Fat < .85f)) { if (u.Form == Form.Column) Shape(u, Form.Line); Hit(u, e, !pk || d < 42); a.Cd = pk ? 46 : 40; a.Hold = 0; return true; } if (!hold && u.Order.T == Ord.Move) Halt(u); return !hold;
    }
    bool Gap(out Note g, bool set) { g = null; foreach (var m in F.Units) if (Foot(m) && _a[m.Id] is { J: Job.Line, Rel: false } a && !Ok(m)) { g = a; if (set) a.Rel = true; return true; } return false; } // 前线有没有垮掉、还没人补的
    // 守：站在自己的位置上，敌人近了就打，前线有缺口预备队补上
    void Stand(Unit u, Unit n, float nd, Unit v, float vd)
    {
        var a = _a[u.Id]; if (a.J == Job.Reserve && Gap(out var g, true)) { a.J = Job.Line; a.Hx = g.Hx; a.Hz = g.Hz; } if (_role == Role.Meet && !a.Set) { a.Set = true; a.Hx = u.X; a.Hz = u.Z; a.Hd = _fd; }
        if (v != null && vd < (Far(u.K) ? u.K.Range * .92f : MathF.Max(92, u.K.Proj != null ? u.K.Range * .85f : 0)))
        {
            if (u.Form != Form.Line) Shape(u, Form.Line); if (u.Order.T == Ord.Move) Halt(u); Focus(u);
            if (_role == Role.Def && vd < 80 && Foot(v) && v.Form != Form.Garrison && a.Cd <= 0 && u.Morale > 58 && u.Fat < .5f && ++a.Hold > 30 && v.Morale < 58 && u.Morale > v.Morale + 8) { Hit(u, v); a.Cd = 30; a.Hold = 0; } return;    // 守方对射占了上风，也敢反冲
        }
        // 自己面前没人，友邻在挨打：靠过去打侧射
        if (_role == Role.Def && !(n != null && nd < 165) && u.Morale > 45) { Unit b = null; float bd = 330; foreach (var e in E) { if (!Is(e, Q.Foot | Q.Ok | Q.NoGar)) continue; float q = D(e, u); if (q < bd && Any(_ln, e.X, e.Z, 105, Q.None, u)) { bd = q; b = e; } } if (b != null) { float q = To(b, u); Go(u, b.X + MathF.Sin(q) * 84, b.Z + MathF.Cos(q) * 84, q + C.PI, bd > 150); return; } }
        float d = D(u, a.Hx, a.Hz); if (d > 9 && u.Order.T != Ord.Attack) Go(u, a.Hx, a.Hz, a.Hd, d > 90); else if (u.Form == Form.Column && u.Order.T == Ord.Hold) Shape(u, Form.Line);
    }
    // 攻：纵队推进，进入射程展开成横队，对射一阵再冲
    void Push(Unit u, Unit n, float nd, Unit v, float vd)
    {
        var a = _a[u.Id]; a.Set = false; bool late = Late > .5f || _bored; if (Easy && T < _wait + a.Late && _role != Role.Def) return; if (a.J == Job.Reserve) { bool line = false; foreach (var m in _ln) line |= _a[m.Id].J == Job.Line; if (Gap(out _, false) || _close < 110 && T > _wait + (_k > 1 ? 70 : 120) || !line || late) a.J = Job.Line; else { float z = _zf - 85; if (z - Al(u) > 12) Go(u, Px(z, a.Lane), Pz(z, a.Lane), _fd, false); return; } }
        if (_role == Role.Att && _pt?.Fort >= 0 && _pt.Unit >= 0 && B.Units[_pt.Unit] is var g && B.Foe(F.I, g.Fac) && a.J == Job.Line && Rank(u, _pt.X, _pt.Z, true) < 3)
        {
            // 枪队隔着敌军前线够不到院子时，先停下打眼前的守军，别跟着刀矛队一路冲到墙根。
            bool screen = !late && !u.Spent && v != null && vd < u.K.Range * .86f && vd < D(u, g) &&
                !Blocked(u, u.X, u.Z, v, vd);
            if (!screen && !(v != null && vd < 80)) { Storm(u, g, _pt.Fort); return; }
            if (screen && u.Order.T == Ord.Attack && !u.Charge && u.Order.Target == g.Id) Halt(u);
        }
        bool far = Far(u.K); float fr = far ? u.K.Range * .86f : 118; if (v != null && vd < fr)
        {
            if (u.Form != Form.Line && vd < fr - 6) { Halt(u); Shape(u, Form.Line); u.Want = To(u, v); a.Hold = 0; return; }
            if (u.Form == Form.Line)
            {
                a.Hold++; if (u.Order.T == Ord.Move) Halt(u); Focus(u); if (!u.K.NoSq && Foot(v) && vd < 95 && a.Cd <= 0 && u.Fat < .6f && u.Morale > 45 && (Hard && X('e') ? a.Hold > 4 && Edge(u, v) > 1.5f : Easy && R01() < .02f)) { Hit(u, v); a.Cd = 30; return; } if (vd > (far ? u.K.Range * .64f : 90) && a.Hold > 8 && u.Order.T == Ord.Hold && u.Dis < 1.2f) Shoot(u, v); int q = u.K.Atk > 1.3f ? 26 : late ? 40 : 75;
                if (!u.K.NoSq && Foot(v) && a.Hold > q && u.Morale > 50 && v.Morale < (q < 50 ? 84 : 62) && vd < 150 && a.Cd <= 0) { Hit(u, v); a.Cd = 30; a.Hold = q >> 1; }
            }
            return;
        }
        a.Hold = 0; if (u.Order.T == Ord.Attack) return; if (u.Form == Form.Line && !_deep && !(n != null && nd < 150)) Shape(u, Form.Column); if (!Easy && Al(u) > _zf + (Hard ? 28 : 45) && _gap > 60 && u.Order.T == Ord.Move && (n == null || nd > 150)) { Halt(u); return; }  // 别一个营单独冲在前面
        if (a.Horn != 0 && E.Count > 0) { float x = _eL + a.Horn * (_eW + 95), up = _eA - Al(u); if (MathF.Abs(La(u) - x) > 40 && up > -20) { float z = _eA - 20; Go(u, Px(z, x), Pz(z, x), MathF.Atan2(Px(z, x) - u.X, Pz(z, x) - u.Z), up < 330); return; } }
        Goal P = _role == Role.Att || B.Brawl && Need() ? _pt : null; float lane = _eL + Cl(a.Lane - _cx, -_eW - 50, _eW + 50) * (Hard ? .82f : 1) + Side(), lu = La(u), tl = lu + Cl(lane - lu, -70, 70), ta = _eA; var c = Foe1(u, Q.Body, out float cd); bool mine = P != null && B.Same(P.Owner, F.I);
        if (c != null && cd < 260) { tl = _deep ? lu + Cl(La(c) - lu, -30, 30) : La(c); ta = Al(c); } else if (P != null && !mine && (_gap > 120 || E.Count == 0)) { tl = La(P.X, P.Z) + Cl(a.Lane - _cx, -90, 90); ta = Al(P.X, P.Z); } else if (c == null && !_seen && _sweep < 0) ta = Al(u) + 180;
        if (mine && c == null) { float z = Al(P.X, P.Z) + 22, l = La(P.X, P.Z) + Cl(a.Lane - _cx, -80, 80); Go(u, Px(z, l), Pz(z, l), _fd, false); return; } if (_deep) tl += Room(u); float tx = Px(ta, tl), tz = Pz(ta, tl); Go(u, tx, tz, MathF.Atan2(tx - u.X, tz - u.Z), late && u.Fat < .5f && cd < 300);
    }
    // 纵深厚的部队各走各的道，别叠在一起；盟友的也让开
    float Room(Unit u) { float s = 0, lu = La(u), au = Al(u); foreach (var m in Pals) { if (m == u || !Foot(m) || m.Form == Form.Garrison || MathF.Abs(Al(m) - au) > 26) continue; float d = lu - La(m), w = (m.Hw + u.Hw) * .95f + 3; if (MathF.Abs(d) < w) s += (d > 0 || d == 0 && u.Id > m.Id ? 1 : -1) * (w - MathF.Abs(d)) * .8f; } return Cl(s, -45, 45); }

    // 散兵：保持在射程边上，被逼近就退
    void Skirm(Unit u, Unit n, float nd, Unit v, float vd)
    {
        var a = _a[u.Id]; float R = u.K.Range; bool jn = u.K.Jn > 0; var b = Foe1(u, Q.Ok | Q.Big, out float bd); Unit e; float ed; if (b != null && bd < R * 3.2f) { e = b; ed = bd; } else e = Foe1(u, Q.Body, out ed); if (u.Form != Form.Skirm && !(n != null && nd < 70)) Shape(u, Form.Skirm); if (a.Back > 0) { a.Back--; return; }
        if (b != null && bd < 24 + b.Hd && a.Cd <= 0) { float q = To(b, u); Go(u, u.X + MathF.Sin(q) * 46, u.Z + MathF.Cos(q) * 46, q + C.PI, true); a.Back = 6; a.Cd = 5; return; }
        if (n != null && nd < R * (jn ? .6f : .36f) && Foot(n) && a.Cd <= 0) { float q = To(n, u), m = jn ? 36 : 62; Go(u, u.X + MathF.Sin(q) * m, u.Z + MathF.Cos(q) * m, q + C.PI, true); a.Back = jn ? 5 : 9; a.Cd = 6; return; }
        if (v != null && vd < R * .88f) { if (u.Order.T == Ord.Move) Halt(u); u.Want = To(u, v); return; }
        if (_mode == Mode.Hold && !(jn && _role == Role.Meet && T > 4)) { if (!(e != null && ed < R * 1.5f && ed > R * .85f) && D(u, a.Hx, a.Hz) > 14 && u.Order.T == Ord.Hold && !(v != null && vd < R)) Go(u, a.Hx, a.Hz, _fd, false); return; }
        float ahead = Al(u) - _zf; if (ahead > (jn ? 140 : 95) && (e == null || ed > R * 1.6f)) { if (u.Order.T == Ord.Move) Halt(u); return; } if (e != null) { float t = R * .72f / MathF.Max(ed, 1); Go(u, e.X + (u.X - e.X) * t, e.Z + (u.Z - e.Z) * t, To(u, e), ahead < (jn ? 75 : 20)); } else { float z = MathF.Min(_zf + 55, _seen ? 9e9f : Al(u) + 90); Go(u, Px(z, a.Lane), Pz(z, a.Lane), _fd, ahead < 10); }
    }
    // 攻打院子：先贴着打，守军稀了再冲门
    void Storm(Unit u, Unit g, int fort)
    {
        var a = _a[u.Id]; var R = L.D.Forts[fort]; float d = MathF.Max(MathF.Max(R.X0 - u.X, u.X - R.X1), MathF.Max(R.Z0 - u.Z, u.Z - R.Z1)); if (Storming(u)) return; if (d < 70) a.St++; if (d < 75 && a.Cd <= 0 && (g.Morale < 54 || g.N < g.N0 * .65f || a.St > 70 || !(u.K.Range > 0))) { Hit(u, g); a.Cd = 60; a.St = 20; return; } Shoot(u, g); if (d < 62 && u.Form == Form.Column) Shape(u, Form.Line);
    }
    void Farm(Unit u)
    {
        var a = _a[u.Id]; Goal g = null; foreach (var q in B.Goals) if (q.Fort == a.House) g = q; if (g == null) { a.J = Job.Line; return; } var h = g.Unit >= 0 ? B.Units[g.Unit] : null; if (h != null && h != u && h.N > 0) { if (B.Same(h.Fac, F.I) || T > 240 || Any(E, u.X, u.Z, 110, Q.Ok | Q.NoGar)) { a.J = Job.Line; return; } Storm(u, h, g.Fort); return; }
        if (u.Order.T != Ord.Garrison && !(a.Last.T == Ord.Garrison && _t - a.LastT < 10)) { var o = Order.Of(Ord.Garrison); o.Fort = g.Fort; o.X = g.X; o.Z = g.Z; o.Run = true; if (!Send(u, o)) a.J = Job.Line; }
    }

    // ---------- 马队 ----------
    // 骑射手：绕着步兵射，被追就拉开（队伍自己会退），对方散了才冲
    void Bow(Unit u)
    {
        var a = _a[u.Id]; if (u.Charge) { if (++a.Ct > 24 || u.Engaged <= 0 && a.Ct > 14) { a.Ct = 0; var w = u.Order.Target >= 0 ? B.Units[u.Order.Target] : u; float q = To(w, u); Go(u, u.X + MathF.Sin(q) * 80, u.Z + MathF.Cos(q) * 80, q + C.PI, true); a.Back = 9; } return; }
        if (a.Back > 0) { a.Back--; return; } if (u.Fat > .72f && !Any(E, u.X, u.Z, 90, Q.Ok)) { if (u.Order.T == Ord.Attack) Halt(u); return; } Unit b = null; float bs = -1e9f; int cur = u.Order.T == Ord.Attack ? u.Order.Target : -1; foreach (var e in E)
        {
            if (!Is(e, Q.Fight | Q.NoGar)) continue; float d = D(e, u); if (_mode == Mode.Hold && d > (_har ? 520 : 230)) continue; float s = -d * .5f - (Foot(e) && e.K.Range > u.K.Range ? 13 : 0) + (Foot(e) ? 24 : e.Cls == Cls.Art ? 10 : 0) + (100 - e.Morale) * .35f - Claims(e, u) * 17 + (e.Id == cur ? 18 : 0) - (Walled(e) ? 14 : 0) + (d < 48 ? 60 : 0) + (e.K.Parr > 0 ? e.K.Parr : 1) * 16; if (s > bs) { bs = s; b = e; }
        }
        if (b == null) { if (_mode == Mode.Adv) { float s = _eL + (MathF.Sign(a.Lane - _cx) is var g && g != 0 ? g : 1) * 110, z = _eA - 90; Go(u, Px(z, s), Pz(z, s), _fd, false); } return; } float bd = D(b, u); if (bd < 95 && u.Morale > 55 && u.Fat < .6f && b.Morale < 34 && !(b.Pike && b.Dis < 2)) { a.Ct = 0; Hit(u, b); return; } if (cur != b.Id) Shoot(u, b);
    }
    void Cav(Unit u)
    {
        if (u.HorseArcher && !u.Spent) { Bow(u); return; } if (u.Big == BigK.Elephant || u.K.Scy) { Beast(u); return; } var a = _a[u.Id]; float sd = MathF.Sign(a.Lane - _cx) is var g0 && g0 != 0 ? g0 : 1; if (u.Order.T == Ord.Attack)
        {
            var e = B.Units[u.Order.Target]; a.Ct++; bool far = Al(e) - _zf > 190 && e.Cls != Cls.Art && Foot(e); if (a.Ct > 38 || u.Fat > .8f || far || e.State == UState.Rout && a.Ct > 14) { a.Ct = 0; a.Back = 26; float l = _mx + sd * 90, z = _zf - 75; Go(u, Px(z, l), Pz(z, l), _fd, true); } return;
        }
        if (a.Back > 0) { a.Back--; if (u.Order.T == Ord.Hold) a.Back -= 2; if (!Any(E, u.X, u.Z, 75, Q.Cav | Q.Ok)) return; } a.Ct = 0; if (u.Fat > .55f) return; bool shy = Fearful(u), hot = (_har ? T > 250 : _close < 150) || T > 320 || _bored, big = u.K.Spd > 1; Unit best = null; float bs = 30;
        foreach (var e in E)
        {
            if (e.Cls == Cls.Gen || e.Form == Form.Garrison || e.N < 1) continue; float d = D(e, u); if (d > (e.Cls == Cls.Art ? 340 : 265)) continue; if (shy) { bool el = false; foreach (var q in E) if (q.Big == BigK.Elephant && Ok(q) && D(q, e) < q.Hw + 34) el = true; if (el) continue; } if (e.Form == Form.Square && e.Dis < 2) continue; bool ok = Ok(e), ft = Foot(e), sk = e.Form is Form.Skirm or Form.Loose; float fl = MathF.Abs(M0.Wrap(To(e, u) - e.Dir));
            float s = (e.Cls == Cls.Cav ? 70 : e.Cls == Cls.Art ? 86 : 30) + (100 - e.Morale) * .75f + fl * (big ? 21 : 16) - d * .22f + (e.Form == Form.Column ? 14 : 0) + (sk && ft ? 34 : 0) + (e.State == UState.Rout ? big ? 4 : -14 : 0) + (e.Engaged > 0 ? 18 : 0) + e.Fat * 20;
            if (ft && ok && (e.Pike || e.Spear && e.Morale > 40 || Staked(e)) && e.Dis < 2) { if (fl < 1.1f) continue; s -= 14; } if (ft && e.K.NoSq && !e.Spear && ok) s += e.K.Acav ? 6 : 22; if (ft && ok && Far(e.K) && fl < 1.2f && e.Morale > 40 && !sk) s -= 42; if (e.HorseArcher) s -= 26;
            if (ft && ok) { if (!hot && _mode == Mode.Adv && !sk) continue; if (e.Morale > 62 && fl < 1.2f) s -= big ? 40 : 26; } if (_mode == Mode.Hold && Al(e) - _zf > 210 && e.Cls != Cls.Cav) continue; if (e.Cls == Cls.Art) { s -= Count(E, e.X, e.Z, 75, Q.Fight | Q.NoArt, e) * 24; if (!hot && T < 60) s -= 40; } if (_lost && D(e, _pt.X, _pt.Z) < 130) s += 40;
            if (e.Cls == Cls.Cav && u.K.Atk * u.K.Def * u.N * (1 - .4f * u.Fat) < e.K.Atk * e.K.Def * e.N * .62f) s -= 45; foreach (var m in M) if (m != u && m.Cls == Cls.Cav && m.Order.T == Ord.Attack && m.Order.Target == e.Id) s -= 22; if (Hard) s += 25 * Cl(Edge(u, e) - 1.2f, -1, 1); s = Off(s); if (s > bs) { bs = s; best = e; }
        }
        if (best != null) { Hit(u, best); return; }
        // 纯骑遭遇战的前沿就是骑兵自己，不能反复退到自己的后方。各走开战时的纵路，进到选敌距离再按上面的规则接战。
        if (_mode == Mode.Adv && _mountedOnly)
        {
            float l = _eL + (a.Lane - _cx), z = MathF.Min(_eA - 70, _zf + 120);
            if (z > Al(u) + 20) Go(u, Px(z, l), Pz(z, l), _fd, false);
            return;
        }
        if (_mode == Mode.Adv) { float w = 0; foreach (var m in _ln) w = MathF.Max(w, (La(m) - _mx) * sd); float l = _mx + sd * (90 + w), z = _zf - 58; if (D(u, Px(z, l), Pz(z, l)) > 28) Go(u, Px(z, l), Pz(z, l), _fd, false); } else if (_role == Role.Def && D(u, a.Hx, a.Hz) > 15 && u.Order.T == Ord.Hold) Go(u, a.Hx, a.Hz, a.Hd, false);
    }
    // 战象走在步兵前头压过去，专找没有长枪的横队；刀轮战车趁早放出去，撞开一个口子就算本
    void Beast(Unit u)
    {
        var a = _a[u.Id]; bool ele = u.Big == BigK.Elephant; if (u.Order.T == Ord.Attack) { var e = B.Units[u.Order.Target]; if (++a.Ct > (ele ? 55 : 48) || !Ok(e) && a.Ct > 4 || u.Fat > .9f) { a.Ct = 0; Halt(u); } return; } a.Ct = 0; if (u.Fat > .8f) return;
        bool go = _mode == Mode.Adv || _close < (ele ? 125 : 210) || !ele && T > 25; Unit b = null; float bs = ele ? 0 : -15; if (go) foreach (var e in E)
            {
                if (!Is(e, Q.Fight | Q.NoGar)) continue; float d = D(e, u); if (d > (ele ? 170 : 300)) continue; float fl = MathF.Abs(M0.Wrap(To(e, u) - e.Dir)), s = 60 - d * (ele ? .4f : .16f) + (100 - e.Morale) * .4f + (e.Engaged > 0 ? 16 : 0) + (e.Form == Form.Column ? 18 : 0) - (e.Form is Form.Skirm or Form.Loose ? ele ? 26 : 55 : 0) - (e.Pike && fl < 1.1f ? ele ? 46 : 80 : 0) - (e.Spear && fl < 1.1f ? 8 : 0);
                if (e.Big == BigK.Elephant) s -= ele ? e.K.Hp > u.K.Hp ? 30 : 6 : 200; else if (e.Horse) s += ele ? Fearful(e) ? 4 : -20 : -60; foreach (var m in M) if (m != u && m.Big != BigK.No && m.Order.T == Ord.Attack && m.Order.Target == e.Id) s -= 30; s = Off(s); if (s > bs) { bs = s; b = e; }
            }
        if (b != null) { Hit(u, b); return; } if (_mode == Mode.Adv) { var n = Foe1(u, Q.Ok | Q.Foot, out float nd); float l = La(u) + (n != null && nd < 330 ? Cl(La(n) - La(u), -30, 30) : 0), z = _zf + (ele ? 34 : 46); if (z - Al(u) > 10) Go(u, Px(z, l), Pz(z, l), _fd, false); } else if (_role == Role.Def && D(u, a.Hx, a.Hz) > 15 && u.Order.T == Ord.Hold) Go(u, a.Hx, a.Hz, a.Hd, false);
    }
    // 火炮：没目标就往前推，打得着就别动
    void Art(Unit u)
    {
        var a = _a[u.Id]; if (_role == Role.Def && T < 400) return;
        // 自行向前找射界时，连续两次看见可打的目标就停下放列。别打断玩家指定的移防。
        if (u.Order.T == Ord.Move && Near(u.Order, a.Last, 1) && u.Tgt != null && u.Tgt.Fights &&
            u.TgtD <= u.K.Range && u.Ammo > 0 && u.Will)
        {
            a.Idle = 0;
            if (++a.Hold >= 2) { Halt(u); a.Hold = 0; }
            return;
        }
        a.Hold = 0;
        if (u.Tgt != null || u.Order.T != Ord.Hold || u.Ammo <= 0) { a.Idle = 0; return; }
        if (++a.Idle <= (_mode == Mode.Adv ? 16 : 45) || !(_zf - Al(u) > -30 || T > 200)) return;
        a.Idle = 0;
        var c = Foe1(u, Q.Fight, out float d); if (c == null || d > 230) { float x = u.X + Fx * 62 + Rx * (_eL - La(u)) * .15f, z = u.Z + Fz * 62 + Rz * (_eL - La(u)) * .15f; Go(u, x, z, _fd, false); }
    }
    void Boss(Unit u)
    {
        if (_ln.Count == 0) return; var c = Foe1(u, Q.Ok | Q.NoArt, out float d); if (c != null && d < 72) { float q = c.Fac == _foe ? _fd + C.PI : To(c, u); Go(u, u.X + MathF.Sin(q) * 72, u.Z + MathF.Cos(q) * 72, _fd, true); return; }
        float x = 0, z = 0, last = -1e9f; int n = Math.Min(4, _ln.Count), li = -1; for (int k = 0; k < n; k++) { Unit b = null; foreach (var m in _ln) if ((m.Morale > last || m.Morale == last && m.Id > li) && (b == null || m.Morale < b.Morale)) b = m; if (b == null) { n = Math.Max(1, k); break; } last = b.Morale; li = b.Id; x += b.X; z += b.Z; } x = x / n - Fx * 42; z = z / n - Fz * 42; float g = D(u, x, z); if (g > 30) Go(u, x, z, _fd, g > 90); // 哪几个营最撑不住，就待在哪儿后头
    }
}
