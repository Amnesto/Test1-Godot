using System;
using System.Collections.Generic;

namespace Era.Sim;

// 滑铁卢的指挥官：每支部队按剧本给的差事行事，照网页版 ai.js。坐标是战场坐标，法军朝北（z 变小），联军朝南。
// 网页版半秒想一次，这里一秒一次，所以次数都减半，单位就是秒
public sealed partial class Chief
{
    sealed class Duty { public Waterloo.Errand J; public float Hx, Hz, Hd, Lane; public int Dep, Cd, Ct, Back, Hold, Sq, P, Help, Idle, Wild, Rank; public Unit Lead; public bool Sw, Cov, Set, Gap, Late2; }
    readonly Waterloo _day; readonly Duty[] _w; bool _adv, _up; readonly List<Unit> _q = [];
    static readonly (float x, float z)[] PruFoot = [(470, -190), (380, -70), (300, 130), (220, 300)], PruHorse = [(500, -200), (400, -90), (320, 90), (240, 280)];
    bool Blue => F.I == 0;                                                  // 法军
    bool Chance(float half) { float p = 1 - M0.Clamp01(half * _k); return R01() < 1 - p * p; }      // 网页版每半秒掷一次，这里一秒合成一次
    Duty Brief(Unit u)
    {
        if (_w[u.Id] is { } w) return w; var p = _day.Of(u); w = _w[u.Id] = new Duty { J = p.Job, Hx = u.X, Hz = u.Z, Hd = u.Dir, Lane = p.Lane, Dep = p.Dep };
        switch (w.J) { case Waterloo.Errand.Ney: w.Hx = u.X + 20; w.Hz = 130; break; case Waterloo.Errand.Reserve: w.Hx = p.Lane; w.Hz = -302; w.Hd = 0; break; case Waterloo.Errand.Flank: w.Hx = p.Dep > 0 ? -560 : -505; w.Hz = -268; w.Hd = 0; break; }
        if (_t > 30 && p.At <= 0 && !Blue && w.J == Waterloo.Errand.Line) { w.Hz = MathF.Min(w.Hz, Waterloo.Ridge(w.Hx) - 10); w.Hd = 0; } return w;     // 半路接手的，就守现在站的地方
    }
    bool CrossLost => _day.Cross.Owner == 0; bool CrossHot(float cap) => CrossLost || _day.Cross.Taker == 0 && _day.Cross.Cap > cap;
    void Tell(string s, Unit u = null) => B.Say(new Ev { T = EvT.Msg, S = s, Fac = F.I, A = u?.Id ?? -1 });

    void Day()
    {
        foreach (var u in M) { var w = Brief(u); if (w.Cd > 0) w.Cd--; }
        if (Blue) PlanBlue(); else if (_day.Broken && !_adv) { _adv = true; B.Say(new Ev { T = EvT.Msg, S = "威灵顿举帽向前一挥：全线反攻！", Fac = F.I, A = -1, F = 1 }); }
        foreach (var u in M) { var w = _w[u.Id]; if (Foot(u)) DayFoot(u, w); else if (u.Cls == Cls.Cav) DayCav(u, w); else if (u.Cls == Cls.Art) DayArt(u, w); else if (u.Cls == Cls.Gen) DayGen(u, w); }
    }
    void PlanBlue()
    {
        // 一个师叠成的纵列：还站着的最前面那个营带队
        foreach (var u in M)
        {
            var w = _w[u.Id]; if (w.J != Waterloo.Errand.Column) continue; var p = _day.Of(u); w.Rank = 0; w.Lead = u; int top = w.Dep;
            foreach (var m in M) { var v = _w[m.Id]; if (m == u || v.J != Waterloo.Errand.Column) continue; var q = _day.Of(m); if (q.Brig != p.Brig || q.Lane != p.Lane) continue; if (v.Dep < w.Dep) w.Rank++; if (v.Dep < top) { top = v.Dep; w.Lead = m; } }
        }
        // 傍晚还没拿下拉海圣：把集结过来的营再派上去
        if (_t <= 400 || _day.Farm == null || _day.Farm.Owner == 0) return; int n = 0; Unit b = null; float bd = 420;
        foreach (var u in M) { var w = _w[u.Id]; if (w.J == Waterloo.Errand.Farm) n++; else if (Foot(u) && w.J is Waterloo.Errand.Column or Waterloo.Errand.Ridge && u.Engaged <= 0 && u.Morale > 40 && D(u, -22, 60) is var d && d < bd) { bd = d; b = u; } }
        if (n < 2 && b != null) _w[b.Id].J = Waterloo.Errand.Farm;
    }

    // ---- 步兵 ----
    void DayFoot(Unit u, Duty a)
    {
        if (u.Form == Form.Garrison) return; var c = Threat(u, out float cd); bool col = _day.Of(u).Job == Waterloo.Errand.Column && u.Rallied <= 0;
        // 防骑兵。叠成一大块的纵列腾不开，来不及结方阵
        if (c != null && u.Form != Form.Square && u.Engaged <= 0)
        {
            var q = Foe1(u, Q.Foot | Q.Ok, out float qd); bool jam = false; if (col && a.J == Waterloo.Errand.Column && a.Lead != null) foreach (var m in M) if (m != u && _w[m.Id].Lead == a.Lead && D(m, u) < 26) jam = true;
            if (!(q != null && qd < 70 && cd > 110) && Chance(jam ? .08f : col ? _t < 420 ? .12f : .35f : .75f)) { Halt(u); Shape(u, Form.Square); a.Sq = 4; return; }
        }
        if (u.Form == Form.Square) { if (c != null) a.Sq = 4; else if (--a.Sq <= 0) Shape(u, Blue && !Any(E, u.X, u.Z, 130, Q.None) ? Form.Column : Form.Line); return; }
        if (u.Engaged > 0 && u.Charge) return; var n = Foe1(u, Q.Fight, out float nd); var v = Seen1(u, out float vd);
        if (n != null && nd < 75 && Foot(n) && n.Form != Form.Garrison && u.Fat < .6f && a.Cd <= 0 && n.Morale < 44 && u.Morale > n.Morale + 12) { Hit(u, n); a.Cd = 13; return; }
        if (n != null && nd < 60 && n.Cls == Cls.Art) { if (a.Cd <= 0) { Hit(u, n); a.Cd = 10; } return; }
        if (u.Charge && a.Cd < 4) Halt(u);
        if (a.J == Waterloo.Errand.Prussia) { Press(u, a, n, nd, -C.PI / 2); return; } if (!Blue) { Keep(u, a, n, nd, v, vd); return; } if (a.J == Waterloo.Errand.Farm) { Haye(u, a); return; }
        // 戴尔隆的纵列：后面的营跟着前面的走；前面站住对射了，后面的往两边拉开
        if (a.J == Waterloo.Errand.Column)
        {
            if (u.Rallied > 0) { if (_t < 380) { Go(u, a.Lane + (a.Dep - 1) * 52, 215, C.PI, false); return; } a.J = Waterloo.Errand.Ridge; a.Lane += (a.Dep - 1) * 52; }
            else
            {
                if (_t < _day.Of(u).Brig switch { "基奥师" => 6, "东泽洛师" => 10, "马科涅师" => 18, "迪吕特师" => 28, _ => 20 }) return;
                if (a.Rank > 0 && a.Lead is { } l)
                {
                    if (Ok(l) && _w[l.Id].Hold < 8) { Go(u, l.X, l.Z + 15 * a.Rank, C.PI, false); return; }
                    a.J = Waterloo.Errand.Ridge; a.Lane = l.X + (a.Rank == 1 ? 46 : -46); Go(u, a.Lane, l.Z + 8, C.PI, false); a.Cd = 5; return;
                }
            }
        }
        if (_t >= 20) Press(u, a, n, nd, C.PI);
    }
    static Unit Seen1(Unit u, out float d) { foreach (var c in u.Near) if (c.L && Ok(c.E)) { d = c.D; return c.E; } d = 1e9f; return null; }   // 看得见的、最近的，什么兵都算
    // 往前压：看见敌人到了射程就站住放枪，对方软了就上刺刀
    void Press(Unit u, Duty a, Unit n, float nd, float face)
    {
        bool g = a.J == Waterloo.Errand.Guard; float rg = g ? 82 : 118; Unit v = null; float vd = 1e9f; foreach (var c in u.Near) if (c.L && Ok(c.E) && c.E.Cls != Cls.Gen && c.E.Form != Form.Garrison && (c.E.Cls != Cls.Cav || c.D < 80)) { v = c.E; vd = c.D; break; }
        if (v == null && Seen1(u, out float d0) is { Form: Form.Garrison } q && d0 < 90 && !g) { v = q; vd = d0; }
        if (v != null && vd < rg)
        {
            if (u.Form == Form.Column) { if (vd < rg - 6) { Halt(u); Shape(u, Form.Line); u.Want = To(u, v); a.Hold = 0; return; } }
            else
            {
                a.Hold++; if (u.Order.T == Ord.Move) Halt(u); if (vd > rg * .78f && a.Hold > 4 && u.Order.T == Ord.Hold && u.Dis < 1.2f) Shoot(u, v);
                if (a.Hold > (g ? 13 : 35) && u.Morale > 50 && v.Morale < (g ? 72 : 62) && a.Cd <= 0 && v.Cls != Cls.Cav) { Hit(u, v); a.Cd = 15; a.Hold = g ? 4 : 15; } return;
            }
        }
        if (!(v != null && vd < rg + 30)) a.Hold = 0; if (u.Order.T == Ord.Attack) return; if (u.Form == Form.Line && a.J != Waterloo.Errand.Column && !(n != null && nd < 150)) Shape(u, Form.Column);
        if (a.J == Waterloo.Errand.Prussia) { float lz = a.Dep > 0 ? -46 : 30; if (D(u, PruFoot[a.P].x, PruFoot[a.P].z + lz) < 30 && a.P < 3) a.P++; Go(u, PruFoot[a.P].x, PruFoot[a.P].z + lz, a.P < 1 ? -C.PI / 2 : -C.PI / 4, false); return; }
        float tx = a.Lane, tz = Waterloo.Ridge(a.Lane) + (CrossLost && _t > 300 ? -16 : 12); if (_t > 480 && MathF.Abs(a.Lane) < 190 && !g) { tx = 17 + (u.Id % 3 - 1) * 34; tz = CrossLost ? -265 : -238; } Go(u, tx, tz, face, g && u.Z > 200);
    }
    // 打拉海圣：先贴着打，守军稀了、没子弹了再冲门
    void Haye(Unit u, Duty a)
    {
        var f = _day.Farm; var g = f is { Unit: >= 0 } ? B.Units[f.Unit] : null; if (f == null || g == u || g != null && g.Fac == F.I) { if (g != u) { a.J = Waterloo.Errand.Ridge; a.Lane = u.X < -20 ? -120 : -40; } return; }
        if (_t < 10) return; if (g == null) { if (u.Order.T != Ord.Garrison && a.Cd <= 0) { var o = Order.Of(Ord.Garrison); o.Fort = f.Fort; o.X = f.X; o.Z = f.Z; o.Run = true; Send(u, o); a.Cd = 8; } return; } if (!Ok(g) || Storming(u)) return;
        float d = MathF.Max(MathF.Abs(u.X - f.X) - 30, MathF.Abs(u.Z - f.Z) - 34); if ((g.Spent || g.Morale < 34 || g.N < g.N0 * .42f || _t > 410) && a.Cd <= 0) { Hit(u, g); a.Cd = 30; return; }
        Shoot(u, g); if (d < 62 && u.Form == Form.Column) Shape(u, u.K.Skirm > 0 ? Form.Skirm : Form.Line);
    }
    // 守山脊：平时躲在反斜面，敌人上来了才到棱线上打
    void Keep(Unit u, Duty a, Unit n, float nd, Unit v, float vd)
    {
        if (u.Charge) return;
        if (a.J == Waterloo.Errand.Skirm) { if (n != null && nd < 62 && Foot(n)) { a.Hz = -272; a.Hx = 92; Go(u, 92, -272, 0, true); a.J = Waterloo.Errand.Line; a.Late2 = true; } return; }
        bool line = a.J is Waterloo.Errand.Line or Waterloo.Errand.Farm;
        // 反攻
        if (_adv && u.Morale > 45 && (line || a.J is Waterloo.Errand.Flank or Waterloo.Errand.Reserve))
        {
            if (v != null && vd < 85 && v.Cls != Cls.Gen) { if (u.Form != Form.Line) Shape(u, Form.Line); if (u.Order.T == Ord.Move) Halt(u); a.Hold++; if (a.Hold > 7 && a.Cd <= 0 && Foot(v)) { Hit(u, v); a.Cd = 15; } return; }
            a.Hold = 0; if (u.Order.T != Ord.Attack) Go(u, a.Hx, MathF.Min(u.Z + 70, 190), 0, false); return;
        }
        // 亚当旅：等近卫军走近，转到它侧面平射
        if (a.J == Waterloo.Errand.Flank)
        {
            Unit g = null; float gd = 230; foreach (var e in E) if (Is(e, Q.Foot | Q.Ok) && e.Z < -60 && e.Z > -260 && D(e, u) < gd) { gd = D(e, u); g = e; }
            if (g != null)
            {
                if (!a.Sw) { a.Sw = true; Tell($"{u.Name} 离开防线，转到敌军侧面", u); } float sx = MathF.Max(-588, g.X - 78), sz = g.Z + (a.Dep > 0 ? 6 : -30), ds = D(u, sx, sz); if (u.Form == Form.Column && ds < 60) Shape(u, Form.Line);
                if (v != null && vd < 92 && ds < 46) { a.Hold++; if (u.Order.T == Ord.Move) Halt(u); if (a.Hold > 11 && a.Cd <= 0 && g.Morale < 70) { Hit(u, g); a.Cd = 15; } } else if (u.Order.T != Ord.Attack) Go(u, sx, sz, To(sx, sz, g), true); return;
            }
        }
        float X = Waterloo.CrossX, Z = Waterloo.CrossZ; var near = Nr(E, X, Z, Q.Foot | Q.Ok, out float cd);
        // 兰伯特旅：十字路口丢了去夺回来，前线垮了哪个营就去补哪个
        if (a.J == Waterloo.Errand.Reserve)
        {
            if (CrossHot(.15f)) { if (near != null && cd < 75 && D(near, u) < 85 && u.Morale > 45 && a.Cd <= 0) { Hit(u, near); a.Cd = 11; } else Go(u, 17, -268, 0, true); return; }
            if (!a.Gap && u.Z > -420) { Duty g = null; foreach (var m in F.Units) if (Foot(m) && _w[m.Id] is { J: Waterloo.Errand.Line, Cov: false } q && !Ok(m) && MathF.Abs(q.Hx - 17) < 330 && (g == null || MathF.Abs(q.Hx - 17) < MathF.Abs(g.Hx - 17))) g = q; if (g != null) { a.Gap = g.Cov = true; a.Hx = g.Hx; a.Hz = Waterloo.Ridge(g.Hx) - 26; } }
        }
        // 十字路口告急：就近三个营回援；自己正面没有敌人时向邻近战区靠拢
        if (line)
        {
            bool mid = MathF.Abs(a.Hx - X) < 300, lost = mid && (CrossHot(.08f) || InCross()); var q = Foe1(u, Q.Fight | Q.NoArt, out float qd); bool free = q == null || qd > 170;
            if (mid && CrossLost && u.Engaged <= 0 && a.Cd <= 0 && u.Morale > 45 && near != null && cd < 75 && D(near, u) < 85) { Hit(u, near); a.Cd = 11; return; }
            if (lost && free && NearCross(u) < 3) { if (D(u, X, Z) > 55) { a.Help = 10; if (u.Form == Form.Line && D(u, X, Z) > 90) Shape(u, Form.Column); Go(u, X + 34, Z - 14, near != null ? To(u, near) : 0, true); } return; }
            if (a.Help > 0) { a.Help--; if (u.Form != Form.Line && q != null && qd < 120) Shape(u, Form.Line); if (a.Help == 0) { a.Hx = u.X; a.Hz = u.Z; } return; }
            if (free && _t > 220 && _k >= 1 && u.Id % 2 == 1 && Hot(a.Hx, out float hx) && MathF.Abs(hx - a.Hx) is > 120 and < 320) { a.Hx += MathF.Sign(hx - a.Hx) * 70; a.Hz = Waterloo.Ridge(a.Hx) - 34; }
        }
        if (u.Form != Form.Line && D(u, a.Hx, a.Hz) < 30 && u.Order.T == Ord.Hold) Shape(u, Form.Line);
        bool up = n != null && Foot(n) && MathF.Abs(n.X - a.Hx) < 130 && n.Z < Waterloo.Ridge(n.X) + 175; float pz = up && !a.Late2 ? Waterloo.Ridge(a.Hx) - 3 : a.Hz;
        if (u.Order.T != Ord.Attack && !(v != null && vd <= 88) && D(u, a.Hx, pz) > 6) Go(u, a.Hx, pz, 0, up || u.Z < -420); if (v != null && vd < 88 && u.Order.T == Ord.Move && D(u, a.Hx, pz) < 40) Halt(u);
    }
    bool InCross() { foreach (var e in E) if (e.N > 30 && Is(e, Q.Fight) && D(e, Waterloo.CrossX, Waterloo.CrossZ) < 70) return true; return false; }
    int NearCross(Unit u) { int n = 0; float d = D(u, Waterloo.CrossX, Waterloo.CrossZ); foreach (var m in M) if (m != u && Foot(m) && m.Form != Form.Garrison && _w[m.Id].J is Waterloo.Errand.Line && (D(m, Waterloo.CrossX, Waterloo.CrossZ) is var q && (q < d || q == d && m.Id < u.Id))) n++; return n; }
    // 敌人爬坡的地方在哪；自己正面有人就不动
    bool Hot(float x, out float hx) { int n = 0; hx = 0; foreach (var e in E) { if (!Is(e, Q.Fight | Q.NoArt)) continue; if (MathF.Abs(e.X - x) < 150 && e.Z < 120) return false; if (Foot(e) && e.Z < Waterloo.Ridge(e.X) + 90) { hx += e.X; n++; } } hx /= Math.Max(1, n); return n > 1; }

    // ---- 骑兵 ----
    void DayCav(Unit u, Duty a)
    {
        bool ney = a.J == Waterloo.Errand.Ney, heavy = a.J == Waterloo.Errand.Heavy, pru = a.J == Waterloo.Errand.Prussia, lanc = a.J == Waterloo.Errand.Lancer; if (pru) { a.Hx = 360; a.Hz = -60; }
        if (u.Order.T == Ord.Attack)
        {
            var e = B.Units[u.Order.Target]; a.Ct++;
            // 联合旅冲过了头：打散步兵以后，一半的团收不住缰，直奔大炮群
            if (heavy && e.State != UState.Ok && a.Wild == 0 && a.Ct > 3 && u.Fat < .62f && a.Hx > 100) { a.Wild = R01() < .6f ? 1 : 2; if (a.Wild == 1 && Foe1(u, Q.Art | Q.Ok, out float gd) is { } g && gd < 430) { Hit(u, g); a.Ct = -9; Tell($"{u.Name} 冲过了头，直奔法军大炮群", u); return; } }
            if (a.Ct > 19 || u.Fat > .8f || D(e, a.Hx, a.Hz) > (Blue ? 620 : a.Wild == 1 ? 640 : 330) || e.State == UState.Rout && a.Ct > 7 && !Blue) { a.Ct = 0; a.Back = 13; Go(u, a.Hx, a.Hz, a.Hd, true); } return;
        }
        if (a.Back > 0) { a.Back--; if (u.Order.T == Ord.Hold) a.Back -= 2; if (!Any(E, u.X, u.Z, 70, Q.Cav | Q.Ok)) return; } a.Ct = 0; if (u.Fat > .55f) return;
        if (ney && u.Z > a.Hz + 60) { if (u.Order.T == Ord.Hold) Go(u, a.Hx, a.Hz, C.PI, true); return; }
        float far = ney ? 430 : lanc ? 430  : Blue ? 260 : 300, bs = ney ? 12 : 30; Unit best = null;
        foreach (var e in E)
        {
            if (e.Cls == Cls.Gen || e.Form == Form.Garrison) continue; float d = D(e, u); if (d > far || e.Form == Form.Square && e.Dis < 2) continue; bool cav = e.Cls == Cls.Cav, foot = Foot(e); if (lanc && _t < 330 && !(cav && e.Z > -150)) continue; float fl = MathF.Abs(M0.Wrap(To(e, u) - e.Dir));
            float s = (cav ? 72 : e.Cls == Cls.Art ? 80 : 30) + (100 - e.Morale) * .75f + fl * 16 - d * .22f + (e.Form == Form.Column ? 14 : e.Form == Form.Skirm ? 26 : 0) + (e.State == UState.Rout ? -12 : 0) + (e.Engaged > 0 ? 16 : 0) + e.Fat * 20;
            if (ney) { s += (foot ? 24 : 30) + d * .1f; if (foot && e.State == UState.Rout) s -= 20; }
            if (heavy) { if (e.Z > Waterloo.Ridge(e.X) + (cav ? 230 : 125)) continue; s += 18; if (CrossHot(.15f) && D(e, Waterloo.CrossX, Waterloo.CrossZ) < 120) s += 48; if (foot && _day.Of(e).Job == Waterloo.Errand.Column && e.Rallied <= 0) s += 26; }
            else if (Blue && !ney) { if (foot && e.Morale > 62 && e.State == UState.Ok && fl < 1.2f) s -= _t > 330 ? 12 : 34; if (e.Z < -200 && _t < 240 && !cav) continue; }
            s -= ClaimsCav(e, u) * 22; if (s > bs) { bs = s; best = e; }
        }
        if (best != null) { Hit(u, best); return; }
        // 杜布瓦：下午护着打农庄的步兵，傍晚跟着近卫军
        if (a.J == Waterloo.Errand.Cuir)
        {
            bool early = _t < 560; float sx = 0, sz = 0; int k = 0; foreach (var m in M) if (Foot(m) && _w[m.Id].J == (early ? Waterloo.Errand.Farm : Waterloo.Errand.Guard)) { sx += m.X; sz += m.Z; k++; }
            if (k > 0 && _t > 20) { float z = MathF.Max(sz / k + (early ? 20 : 80), -190), x = early ? a.Lane + 40 : sx / k + (u.Id % 2 == 1 ? 90 : -90); a.Hx = x; a.Hz = z; if (MathF.Abs(u.Z - z) > 25) Go(u, x, z, C.PI, false); } return;
        }
        if (pru) { float o = a.Dep > 0 ? 60 : -70; if (D(u, PruHorse[a.P].x, PruHorse[a.P].z + o) < 30 && a.P < 3) a.P++; if (u.Order.T == Ord.Hold) Go(u, PruHorse[a.P].x, PruHorse[a.P].z + o, -C.PI / 2, false); return; }
        if (_adv && u.Order.T == Ord.Hold) { a.Hz = MathF.Min(a.Hz + 60, 120); a.Wild = 2; } if (D(u, a.Hx, a.Hz) > 15 && u.Order.T == Ord.Hold) Go(u, a.Hx, a.Hz, a.Hd, ney);
    }
    int ClaimsCav(Unit e, Unit not) { int n = 0; foreach (var m in M) if (m != not && m.Cls == Cls.Cav && m.Order.T == Ord.Attack && m.Order.Target == e.Id) n++; return n; }

    // ---- 炮和将军 ----
    void DayArt(Unit u, Duty a)
    {
        if (a.J == Waterloo.Errand.Prussia) { if (!a.Set && D(u, 486, -196) > 12) Go(u, 486, -196, -1.2f, true); else a.Set = true; return; } if (!Blue) return;
        // 拉海圣一丢，法军就把炮推到农庄边上，三百米平射盟军中央
        if (_day.Farm?.Owner == 0 && !_up && _t > 200 && u.X < 110 && !Any(E, 72, 46, 120, Q.Ok | Q.NoArt)) { _up = true; Go(u, 74, 44, C.PI, true); Tell($"{u.Name} 推进到拉海圣旁边", u); return; }
        if (_t > 90 && u.Tgt == null && u.Order.T == Ord.Hold) { if (++a.Idle > 22 && u.Z > 150) { a.Idle = 0; Go(u, u.X, u.Z - 60, C.PI, false); } } else a.Idle = 0;
    }
    // 跟着自己那一翼最吃紧的四个营走
    void DayGen(Unit u, Duty a)
    {
        bool west = a.Hx < 40; _q.Clear(); foreach (var m in I) if (m.Form != Form.Garrison && m.X < 40 == west) _q.Add(m); if (_q.Count == 0) foreach (var m in I) if (m.Form != Form.Garrison) _q.Add(m); if (_q.Count == 0) return;
        var c = Foe1(u, Q.Ok | Q.NoArt, out float cd); float back = Blue ? 1 : -1, dir = Blue ? C.PI : 0; if (c != null && cd < 70) { Go(u, u.X, u.Z + back * (Blue ? 70 : 60), dir, true); return; }
        float x = 0, z = 0; int k = Math.Min(4, _q.Count); for (int i = 0; i < k; i++) { int b = i; for (int j = i + 1; j < _q.Count; j++) if (_q[j].Morale < _q[b].Morale) b = j; (_q[i], _q[b]) = (_q[b], _q[i]); x += _q[i].X / k; z += _q[i].Z / k; }
        z += back * (Blue ? 48 : 34); float d = D(u, x, z); if (d > 30) Go(u, x, z, dir, d > 90);
    }
}
