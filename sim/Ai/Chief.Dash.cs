using System;
using System.Collections.Generic;

namespace Era.Sim;

// 火力差得太远时的打法，和盟友、几家混战时的分寸。
// 列队的军队碰上机枪、速射炮：照老办法排着队走过去，走不到一半就没了。改成借着林子、房子、洼地分头摸近，凑齐了一起扑上去；扑上去就不停，够得着的先砍机枪和炮；铁皮车打不动就躲着它
public sealed partial class Chief
{
    // 从 400 米走到 40 米：各段的距离和要走多少秒（快走加小跑，每秒 2.4 米）
    static readonly float[] LegD = [350, 250, 160, 90, 50], LegS = [42, 42, 34, 25, 12]; const float Eff = .3f;                          // Eff：战场上打出来的只有靶场上的三成（找目标、躲子弹、互相挡着；估的）
    bool _dash, _mow, _go; float _grim, _bite, _prior, _gT, _goT, _side, _pat; int _look; public bool Naive;
    int _guessFoe = -1;
    Unit _guessUnit;
    // Naive：测试用，不用隔代的打法，好比较这些打法有没有用
    public (float grim, float bite) Odds => (_grim, _bite);

    // 自己这边最多的那种步兵（没有步兵就随便一种）、对面最多的那种
    static Unit Common(List<Unit> l, int fac)
    {
        Unit b = null; float bs = 0; for (int p = 0; p < 2 && b == null; p++) foreach (var u in l) { if (fac >= 0 && u.Fac != fac || u.Cls == Cls.Gen || p == 0 && !Foot(u) || u.Form == Form.Garrison && p == 0) continue; float s = 0; foreach (var q in l) if (q.K == u.K && q.Fac == u.Fac) s += Lore.Worth(q); if (s > bs) { bs = s; b = u; } } return b;
    }
    // _grim：全军这样走过去要丢掉几成；_bite：对面这样走过来，我们能打掉它几成。都是粗估，只用来挑打法
    void Weigh()
    {
        var me = Common(M, -1); if (me == null || _foe < 0) return; float mine = 0, seen = 0, g = 0, b = 0; foreach (var u in M) if (u.Cls != Cls.Gen) mine += Lore.Worth(u); if (mine <= 0) return; float full = me.Cost; for (int s = 0; s < 2; s++) foreach (var e in s == 0 ? E : Steel)
            {
                if (!Is(e, Q.Fight) || e.Fac != _foe && _close > 250) continue; float w = Lore.Worth(e); if (e.Fac == _foe) seen += w; float v = e.Cls == Cls.Veh ? 1 : (float)e.N / Math.Max(1, e.N0), q = 0; for (int k = 0; k < 5; k++) q += Lo.Rate(e.K, me.K, LegD[k]) * LegS[k]; g += q * v * full;
            }
        g = g / mine * Eff; var it = Common(E, _foe) ?? Common(Steel, _foe); float theirs = MathF.Max(1, B.Fac[_foe].Str * B.Fac[_foe].Str0), share = M0.Clamp01(seen / theirs);
        // 对手或主力变了，上一轮推算的敌方火力不再适用。
        if (_guessFoe != _foe || _guessUnit != me)
        {
            _prior = Lo.Guess(B.Fac[_foe], me, LegD, LegS);
            _guessFoe = _foe;
            _guessUnit = me;
        }
        g += (1 - share) * _prior * theirs * full / mine * Eff;
        if (it != null) { foreach (var u in M) { if (u.Cls == Cls.Gen) continue; float v = u.Cls == Cls.Veh ? 1 : (float)u.N / Math.Max(1, u.N0), q = 0; for (int k = 0; k < 5; k++) q += Lo.Rate(u.K, it.K, LegD[k]) * LegS[k]; b += q * v * it.Cost; } b = b / theirs * Eff; }
        // worn：打残了不算，比的是家伙好坏，不是谁剩得多
        float worn = Cl(F.Str / MathF.Max(.05f, B.Fac[_foe].Str), .3f, 3); g *= worn; b /= worn; _grim = g; _bite = b;
        // 同代用本时代的阵线和预备队。只有跨代对手才按火力差换打法。
        bool mixed = !Naive && F.Era != B.Fac[_foe].Era;
        bool dash = _old && mixed && g > (_dash ? .3f : .42f) && g > b * (_dash ? 1.8f : 2.6f);
        if (dash && !_dash) { _go = false; _gT = T; foreach (var u in M) _a[u.Id].Bare = false; }
        _dash = dash;
        _mow = !_old && mixed && it != null && b > (_mow ? .3f : .42f) && b > g * (_mow ? 1.6f : 2.2f) && (!it.K.Modern || it.K.Cls != Cls.Inf);
    }

    // 先躲开对面的眼睛，借着林子、房子、洼地往前摸，摸不过去就趴下等它自己走过来；够得着的占到三成多，或者实在躲不住，就一起扑上去。
    // 扑上去要跑的路越短越好：走四百米挨枪要丢一半，一百米只丢一成
    void Dash()
    {
        _look = 0; bool def = _role == Role.Def, night = B.Sight.Range < 260; float all = 0, near = 0, open = 0; foreach (var u in M) { if (u.Cls is Cls.Art or Cls.Gen || u.Form == Form.Garrison) continue; var a = _a[u.Id]; float w = Lore.Worth(u); all += w; if (Prey(u, out float d) != null && d < Leap(u)) near += w; if (a.Bare) open += w; }
        if (!_go)
        {
            float lim = _role == Role.Att ? night ? 220 : 170 : 420; bool go = def ? _lost && near > 0 : near > all * (Easy ? .15f : .33f) || open > all * .6f && T - _gT > 12 || T - _gT > lim || Late > 0; if (go) { _go = true; _goT = T; }
        }
        else if (T - _goT > 25) { bool any = false; foreach (var u in M) if (u.Cls is not (Cls.Art or Cls.Gen) && Prey(u, out float d) != null && d < 280) { any = true; break; } if (!any && (_seen || def)) { _go = false; _gT = T; foreach (var u in M) _a[u.Id].Bare = false; } }
        foreach (var u in M)
        {
            if (u.Form == Form.Garrison || Dull(u)) continue; if (u.Cls == Cls.Gen) { Lurk(u); continue; } if (u.Cls == Cls.Art) { if (Al(u) + 60 < _zf - 30) Art(u); continue; } if (u.Engaged > 0 && u.Charge) continue; if (BreakHold(u)) continue; if (_go && (!def || D(u, _pt.X, _pt.Z) < 320)) Rush(u); else if (def) Guard(u); else Sneak(u);
        }
    }
    static float Leap(Unit u) => u.Cls == Cls.Cav ? 260 : 125;                                     // 一口气扑得到的距离
    // 扑谁最合算：近的、没人管的、机枪和炮；马队不往屋里冲。只挑打得动的（铁皮车不在 E 里）
    Unit Prey(Unit u, out float bd)
    {
        Unit b = null; float bs = 1e9f; bd = 1e9f; int cur = u.Order.T == Ord.Attack ? u.Order.Target : -1; float me = MathF.Max(.1f, Lore.Might(u)); foreach (var e in E)
        {
            if (!Is(e, Q.Fight)) continue; float d = D(u, e); if (d > 700) continue; bool inn = House(e) >= 0 || e.Form == Form.Garrison; if (inn && (u.Horse || u.Big != BigK.No)) continue; float s = d * (1 + .3f * Claims(e, u)) * (e.Cls == Cls.Art ? .72f : 1) + (inn ? 60 : 0) + 45 * Cl(Lore.Might(e) / me - 1, 0, 3) - (e.Id == cur ? 35 : 0) + (e.Horse && Foot(u) ? 120 : 0); if (e.State == UState.Rout) s += 60; if (s < bs) { bs = s; b = e; bd = d; }
        }
        return b;
    }
    void Rush(Unit u)
    {
        var a = _a[u.Id]; var e = Prey(u, out float d); if (u.Order.T == Ord.Attack && u.Order.Target >= 0 && B.Units[u.Order.Target] is var c && Ok(c) && D(u, c) < d + 40) { if (++a.Ct < 45) return; a.Ct = 0; }
        if (e == null || d > 420) { if (_seen && Steel.Count > 0 && E.Count == 0) { Sneak(u); return; } float x = _pt != null && _role != Role.Meet ? _pt.X : _eX, z = _pt != null && _role != Role.Meet ? _pt.Z : _eZ, l = Cl(a.Lane - _cx, -150, 150) * .6f; Go(u, x + Rx * l, z + Rz * l, _fd, _hot.Count > 0 && u.Fat < .5f); return; }
        if (Foot(u)) { if (u.Form == Form.Square || u.Form == Form.Column && d < 170) Shape(u, u.K.Skirm > 0 ? Form.Skirm : Form.Line); } bool horse = u.Cls == Cls.Cav; if (horse && _t - (_goT + _t0) < 25 && d > 190 && !_bored) { Danger(u); if (Heat(u, u.X, u.Z, 2.2f) < 2e-3f) return; }                                    // 马快：等步兵先把火力引过去
        if (d < (horse ? 240 : 170)) { Hit(u, e); a.Ct = 0; } else Go(u, e.X, e.Z, To(u, e), u.Fat < .6f);
    }
    // 摸近：挨着枪子就先找地方躲，躲好了再挑看不见的路往前挪
    const float Calm = 4e-4f;                                                                      // 每秒丢万分之四，一分钟两个多点：算是躲住了
    void Sneak(Unit u)
    {
        var a = _a[u.Id]; var e = Prey(u, out float d); bool horse = u.Cls == Cls.Cav; if (e != null && d < Leap(u) * .6f && u.Morale > 25) { Hit(u, e); return; } if (u.Order.T == Ord.Attack && !(u.Engaged > 0)) Halt(u); if (_look >= 6) return; bool mv = u.Order.T == Ord.Move && u.Speed > .2f; if (mv ? _t - a.LastT < (_t - a.Hurt < 4 ? 5 : 45) : a.Cd > 0) return; _look++;                                              // 走在半路挨了打也重新找地方
        Danger(u); float here = Heat(u, u.X, u.Z), tall = horse ? 2.2f : 1.4f; if (mv && here <= Calm) return; if (here > Calm) { if (Cower(u, here, out float hx, out float hz)) { a.Bare = false; Lie(u, false); Go(u, hx, hz, MathF.Atan2(_eX - hx, _eZ - hz), true); a.Cd = 2; } else { a.Bare = here > 1.2e-3f; a.Cd = 4; if (u.Cls == Cls.Inf && here > 2e-3f && u.Order.T == Ord.Hold) Lie(u, true); } return; }
        a.Bare = false; float gx = _eX, gz = _eZ; if (horse) { float s = a.Lane - _cx >= 0 ? 1 : -1, l = _eL + s * (_eW + 150), up = _eA - 30; gx = Cl(Px(up, l), 40 - B.Half, B.Half - 40); gz = Cl(Pz(up, l), 40 - B.Half, B.Half - 40); } else if (_role == Role.Att && _pt != null) { gx = _pt.X; gz = _pt.Z; } else if (e != null && d < 300) { gx = e.X; gz = e.Z; }
        float far = D(u, gx, gz); if (e != null && d < Leap(u) || far < 60) { a.Cd = 4; if (u.Cls == Cls.Inf && u.Order.T == Ord.Hold) Lie(u, true); return; }
        if (!Step1(u, gx, gz, far, here, _hot.Count > 0 ? 3 : .2f, out float x, out float z, out float h) || h > Calm * 2 && !_bored) { a.Cd = 5; if (u.Cls == Cls.Inf && u.Order.T == Ord.Hold && _hot.Count > 0) Lie(u, true); return; }
        Lie(u, false); if (u.Form == Form.Line && _hot.Count == 0 && here + h <= 0) Shape(u, Form.Column); else if (Foot(u) && u.Form == Form.Column && d < 260) Shape(u, u.K.Skirm > 0 ? Form.Skirm : Form.Line); Go(u, x, z, MathF.Atan2(gx - x, gz - z), h > Calm); a.Cd = 2;
    }
    // 就近找个对面看不见的地方。跑过去的路上也要挨打，所以远的要打折；差不多好的挑靠前的
    bool Cower(Unit u, float here, out float bx, out float bz)
    {
        bx = bz = 0; float bs = here * 45 * .7f; bool ok = false; var nc = Nc(u); float tall = u.Horse ? 2.2f : 1.4f, v = u.Horse ? 6 : 3, toE = MathF.Atan2(_eX - u.X, _eZ - u.Z); for (int i = 0; i < 26; i++)
        {
            float r = 28 + i * 6.5f, w = toE + i * 2.4f, x = u.X + MathF.Sin(w) * r, z = u.Z + MathF.Cos(w) * r; if (MathF.Abs(x) > B.Half - 25 || MathF.Abs(z) > B.Half - 25 || B.Nav.Cost(nc, x, z) > 6) continue; float s = here * r / v - .02f * MathF.Cos(w - toE) * r / 100; if (s >= bs) continue; foreach (var m in Pals) if (m != u && D(m, x, z) < 10 + (m.Hw + u.Hw) * .5f) s += .03f; if (s >= bs) continue; s += Heat(u, x, z, tall) * 45; if (s < bs) { bs = s; bx = x; bz = z; ok = true; }
        }
        return ok;
    }
    // 下一段往哪儿挪：往前近一点、少挨打、别和自己人挤。give：有多怕挨打
    bool Step1(Unit u, float gx, float gz, float far, float here, float fear, out float bx, out float bz, out float bh)
    {
        float a0 = MathF.Atan2(gx - u.X, gz - u.Z), K = 70 * fear, bs = -here * K + (here < 3e-4f ? .3f : 0) + .1f; bx = bz = 0; bh = here; bool ok = false; var nc = Nc(u); foreach (float L1 in (ReadOnlySpan<float>)[130, 70]) for (int i = -3; i <= 3; i++)
            {
                float l = MathF.Min(L1, far), w = a0 + i * .42f, x = u.X + MathF.Sin(w) * l, z = u.Z + MathF.Cos(w) * l; if (MathF.Abs(x) > B.Half - 25 || MathF.Abs(z) > B.Half - 25) continue; float c = B.Nav.Cost(nc, x, z); if (c > 7) continue; float s = (far - M0.Hyp(gx - x, gz - z)) / 130 * .75f - (c > 1.5f ? .1f : 0); if (s + .3f <= bs) continue;
                foreach (var m in Pals) if (m != u && D(m, x, z) < 14 + (m.Hw + u.Hw) * .6f) s -= .3f; if (s + .3f <= bs) continue; float h = Heat(u, x, z); s += -h * K + (h < 3e-4f ? .3f : 0) + (L.At(x, z) == 1 ? .12f : 0); if (s > bs) { bs = s; bx = x; bz = z; bh = h; ok = true; }
            }
        return ok;
    }
    // 守：在据点边上藏着，敌人走到跟前再扑
    void Guard(Unit u)
    {
        var a = _a[u.Id]; var e = Prey(u, out float d); bool horse = u.Cls == Cls.Cav; if (e != null && u.Morale > 25 && (d < (horse ? 180 : 85) || D(e, _pt.X, _pt.Z) < _pt.R + 25 && d < 200)) { if (u.Order.T != Ord.Attack || ++a.Ct > 40) { a.Ct = 0; Hit(u, e); } return; }
        if (u.Order.T == Ord.Attack) { Halt(u); return; } if (a.Cd > 0 || u.Order.T == Ord.Move && u.Speed > .2f || _look >= 4) return; _look++; Danger(u); float far = D(u, _pt.X, _pt.Z), here = Heat(u, u.X, u.Z), bs = -here * 90, bx = 0, bz = 0; a.Cd = 6; if (here < 6e-4f && far < _pt.R + 130) return; bool ok = false; for (int i = 0; i < 14; i++)
        {
            float w = i * 2.4f, r = 26 + i * 6, x = u.X + MathF.Sin(w) * r, z = u.Z + MathF.Cos(w) * r, q = M0.Hyp(x - _pt.X, z - _pt.Z); if (q > MathF.Max(far, _pt.R + 130) || B.Nav.Cost(Nc(u), x, z) > 6) continue; float s = -MathF.Max(0, q - _pt.R - 60) * .004f - r * .002f; foreach (var m in Pals) if (m != u && D(m, x, z) < 12 + (m.Hw + u.Hw) * .6f) s -= .3f; s -= Heat(u, x, z) * 90; if (s > bs + .08f) { bs = s; bx = x; bz = z; ok = true; }
        }
        if (ok) Go(u, bx, bz, MathF.Atan2(_eX - bx, _eZ - bz), true); else if (here > 4e-3f && Foot(u)) Lie(u, true);
    }
    void Lurk(Unit u) { if (_ln.Count == 0 || u.Order.T == Ord.Move && u.Speed > .2f || _st % 6 != 0) return; float a = _zf - 110, l = La(u) + (_mx - La(u)) * .3f; if (MathF.Abs(a - Al(u)) > 45) { float x = Px(a, l), z = Pz(a, l); B.Nav.Snap(Nc(u), ref x, ref z); Go(u, x, z, _fd, false); } }

    // ---------- 盟友和几家混战 ----------
    // 敌军中央守时已满三分之一，附近有余力的步兵要进圈，不能一直隐蔽或停在远射位置。
    bool BreakHold(Unit u)
    {
        if (!B.Brawl || _pt is not { Owner: >= 0 } p || B.Same(p.Owner, F.I) ||
            p.Hold < B.HoldTime / 3 || p.Contested || !Foot(u) || u.Engaged > 0 ||
            u.Pinned || u.Sup > 46 || u.Morale < 36 || u.K.Snp || u.K.FoeV) return false;
        float d = D(u, p.X, p.Z);
        if (d < p.R || d > p.R + 180 || Any(E, u.X, u.Z, 75, Q.Fight) || Any(Steel, u.X, u.Z, 130, Q.Fight)) return false;
        if (u.Order.T == Ord.Move && M0.Hyp(u.Order.X - p.X, u.Order.Z - p.Z) < p.R) return true;
        // 从各自所在一侧进圈，留出侧向间距。
        float k = p.R * .55f / MathF.Max(1, d), x = p.X + (u.X - p.X) * k, z = p.Z + (u.Z - p.Z) * k;
        B.Nav.Snap(Nc(u), ref x, ref z);
        return M0.Hyp(x - p.X, z - p.Z) < p.R && Go(u, x, z, MathF.Atan2(p.X - u.X, p.Z - u.Z), u.Fat < .6f);
    }

    // 和我打同一家的盟友在哪边，我就往另一边让一让：正面分着打，不挡枪口、不抢路
    void Share()
    {
        _side = 0; if (B.Fac.Count < 3 || _foe < 0) return; float s = 0; int n = 0; foreach (var o in B.Fac) if (o != F && o.Team == F.Team && !o.Out && o.Cmd is Chief c && c._foe == _foe) { s += La(c._mX, c._mZ); n++; } if (n == 0) return; float my = La(_mX, _mZ), mid = (s + my) / (n + 1); _side = Cl((my - mid) * .8f, -_eW - 80, _eW + 80);
    }
    float Side() => _side + _ob;
    // 正中央的据点要不要去抢：有人快守满了、我最强又没人贴着、仗快打完了
    bool Need() { if (_pt == null) return false; if (_pt.Owner >= 0 && !B.Same(_pt.Owner, F.I)) return _pt.Hold > 10 || Late > 0; if (Late > 0 || _bored || B.Same(_pt.Owner, F.I)) return true; foreach (var g in B.Fac) if (B.Foe(F.I, g.I) && !g.Out && g.Str * g.Str0 > F.Str * F.Str0 * 1.05f) return false; return _close > 200; }
    // 几家混战：没人贴着我、正中央也没人占的时候，让别家先打起来。总共只等两分半，免得大家都站着
    bool Patient()
    {
        if (!B.Brawl || _close < 240 || Late > 0 || _bored || _pat > 150 || _pt != null && _pt.Owner >= 0 && !B.Same(_pt.Owner, F.I) && _pt.Hold > 8) return false; int busy = 0; for (int g = 0; g < B.Fac.Count && g < 8; g++) if (!B.Fac[g].Out && B.Foe(F.I, (byte)g) && _rv[g].Busy > .25f) busy++; if (busy >= 2 || busy == 0 && T < 20 + 25 * ((F.I * 3 + (int)B.Seed) % 4)) { _pat++; return true; } return false;
    }
}
