using System;

namespace Era.Sim;

// 士气账、溃散、逃跑、重新集结；被机枪炮弹压住时的反应
public sealed partial class FormBrain
{
    bool Firm => U.Form is Form.Square or Form.Garrison || House >= 0;                                                                                        // 没有侧面、后背
    static bool Modern(Battle b, int un) => un >= 0 && un < b.Units.Count && b.Units[un].K.Modern;

    public override void OnLoss(in Loss l)
    {
        var u = U; var M = B.M; _needForm = true; float rel = MathF.Abs(M0.Wrap(MathF.Atan2(l.FromX - M.X[l.Man], l.FromZ - M.Z[l.Man]) - u.Dir)), n0 = u.N0; bool gun = l.By is Cause.Blast or Cause.Frag or Cause.Collapse || l.By == Cause.Ball && (l.ByUnit < 0 || l.ByUnit >= B.Units.Count || B.Units[l.ByUnit].Cls is not (Cls.Inf or Cls.Cav)), side = !Firm && rel > 1.15f && l.By != Cause.Collapse;
        if (u.State == UState.Ok) { float s = 100 / n0 * Cas * (gun ? 1.24f : 1) * (1 + u.Recent * .012f); if (side) s *= rel > 2 ? 1.75f : 1.45f; if (u.GenNear) s *= .72f; if (l.By == Cause.Trample) s *= 1.1f; u.Dm(side ? rel > 2 ? Why.Rear : Why.Flank : gun ? Why.Gun : l.By == Cause.Melee ? Why.Melee : l.By == Cause.Trample ? Why.Tram : l.By == Cause.Fire ? Why.Fire : Why.Cas, s); }
        u.Recent += 100 / n0; if (l.By is Cause.Bullet or Cause.Frag or Cause.Blast && Modern(B, l.ByUnit)) u.Sup = MathF.Min(110, u.Sup + 480 / n0);         // 连发火器扫倒的人，旁边的人都看得见
        if (u.Cls == Cls.Gen && l.Man == u.O && !u.GenDead) { u.GenDead = true; foreach (var f in B.Units) if (!B.Foe(u, f) && f.Fac == u.Fac && f != u && f.State == UState.Ok) f.Brain.OnGeneralDead(u); B.Say(new Ev { T = EvT.General, P = new(M.X[l.Man], M.Y[l.Man], M.Z[l.Man]), A = u.Id, B = l.Man, Fac = u.Fac }); Msg($"{u.Name} 阵亡", true); }
        if (u.N < 1) { Free(); Msg($"{u.Name} 全军覆没", true); }
    }
    public override void OnHurt(int man, Outcome o, Cause c) { if (U.State == UState.Ok && o == Outcome.Wounded) U.Dm(Why.Cas, 14f / U.N0); }                  // 轻伤也让人心里发毛，算死伤的一成
    public override void OnGeneralDead(Unit g) => U.Dm(Why.Gen, 14);
    public override void OnBreakFriend(Unit f) => U.Dm(Why.Rout, 5.5f);

    // ---------- 压制：排队站着的人不怕零星铅弹（网页版没有这一层），怕的是连发火器和炮弹 ----------
    bool _down, _auto; float _upT, _prT, _heT = -9;
    public override void OnPress(float v, bool heavy, float fromX, float fromZ, int byUnit)
    {
        var u = U; bool md = Modern(B, byUnit); if (byUnit >= 0 && byUnit < B.Units.Count && B.Units[byUnit].K.Proj != null && !md) _arrT = B.T; if (heavy) { u.Shock = MathF.Min(120, u.Shock + v * .6f); if (B.T - _heT > .5f && u.State == UState.Ok) { _heT = B.T; u.Dm(Why.He, MathF.Min(1.8f, v * .06f)); } }
        u.Sup = MathF.Min(110, u.Sup + v * P.SupK * (md ? heavy ? .8f : Math.Clamp(80f / MathF.Max(20, u.N), .4f, 1.4f) : heavy ? .35f : .012f));
    }
    void Press()
    {
        var u = U; float dt = C.DT, t = B.T; u.Sup = MathF.Max(0, u.Sup * .99424f - .01f); bool melee = u.Engaged > 0; if (u.State != UState.Ok) { u.Low = u.Pinned = false; return; } if (u.Sup > 45) u.Dm(Why.Sup, (u.Sup - 45) * (u.Horse ? .07f : .035f) * dt);
        // 压得抬不起头：能打散兵的散开，别的趴下；不挨打了再起来
        if (!u.Horse && !Firm && !melee && u.Cls == Cls.Inf) { if (u.Sup > 62 + .2f * u.Morale) { _prT += dt; _upT = 0; if (_prT > 2.5f && !u.Low) { if (Legal(Form.Skirm) && u.Form != Form.Skirm && _sqz == null) { Reform(Form.Skirm); _auto = true; _prT = 0; } else _down = true; } } else { _prT = MathF.Max(0, _prT - dt); if (u.Sup < 25 && (_upT += dt) > 4) { _down = false; if (_auto && _upT > 14) { _auto = false; if (u.Form == Form.Skirm) Reform(Form.Line); } } } }
        if (melee || u.Horse) _down = false; u.Low = _down && u.Speed < .5f || u.Low && _down; u.Pinned = u.Low && (u.Sup > 40 || u.Pinned && u.Sup > 15);
    }

    // ---------- 每刻的士气 ----------
    void Morale()
    {
        var u = U; if (u.State == UState.Gone) return; float dt = C.DT, t = B.T; if (Sn > 0) Sn = MathF.Max(0, Sn - dt / 16); if (_bola > 0) { var h = Of(_bolaE); if (h != null) h.Sn = MathF.Min(1, h.Sn + _bola * 2.4f / Math.Max(16, _bolaE.N)); _bola = 0; }
        if (B.Tick % 20 == u.Id % 20) { u.MoraleTrend = u.MoraleTrend * .6f + (u.Morale - (float.IsNaN(_mp) ? u.Morale : _mp)) * .4f; _mp = u.Morale; for (int k = 0; k < u.Ledger.Length; k++) u.Ledger[k] *= .93f; bool g = false; foreach (var f in B.Units) if (f.Cls == Cls.Gen && f.State == UState.Ok && !f.GenDead && !B.Foe(u, f) && M0.Hyp(f.X - u.X, f.Z - u.Z) < 115) { g = true; break; } u.GenNear = g; }
        float cap = u.MoraleMax * (1 - .55f * u.Loss); if (u.Morale < cap) u.Morale = MathF.Min(cap, u.Morale + dt * ((t - u.LastHit > 7 ? .55f : .05f) + (u.GenNear ? .45f : 0))); if (Scare > 0) { Scare -= dt; if (u.Cls == Cls.Inf && !u.Pike && !Firm) u.Dm(Why.Cav, 2.2f * dt); }
        if (u.State != UState.Ok) return; if (u.Horse && !Q.Ele[u.Fac] && B.Tick % 20 == u.Id * 3 % 20) Smell(); bool tank = false; if (u.Engaged > 0) { float f = 0, g = u.N * Weight(u); foreach (var c in u.Near) if (c.D < 60 && c.E.Here && c.E.Engaged > 0) f += c.E.N * Weight(c.E); if (f > g * 1.4f) u.Dm(Why.Out, dt * 1.3f * MathF.Min(2.5f, f / g - 1)); }
        foreach (var c in u.Near) { if (c.D > 55) break; if (c.E.Veh != null && !c.E.Veh.Dead && c.L) tank = true; } if (tank) u.Dm(Why.Tank, (u.Horse ? 1.6f : 1.1f) * dt);                                             // 铁家伙开到跟前，手里什么也奈何不了它
        if (u.Morale < (Garr || House >= 0 ? 5 : 14)) Break();
    }
    // 马闻见大象就惊。正冲着象群去的，离得近了就拨转马头
    void Smell()
    {
        var u = U; foreach (var c in u.Near) { var e = c.E; if (c.D > 80) break; if (e.Big != BigK.Elephant || e.N < 2 || !e.Here || !B.Foe(u, e)) continue; float g = c.D - MathF.Min(u.Hw, 20) - .6f * MathF.Min(e.Hw, 14); if (g > 26) continue; u.Dm(Why.Ele, g < 8 ? 2.4f : 1.2f); if (g < 14 && u.State == UState.Ok && u.Charge && u.Order.T == Ord.Attack && u.Order.Target == e.Id) { u.Dm(Why.Ele, 5); Recoil(e, 110); Msg($"{u.Name} 的战马被大象吓惊了"); } }
    }
    static float Weight(Unit u) => u.Big != BigK.No ? 12 : u.Cls is Cls.Inf or Cls.Gen ? 1 : u.Cls == Cls.Veh ? 8 : 2.6f;

    // ---------- 溃退 ----------
    void Free() { if (Fort >= 0) { if (Q.FortU[Fort] == U) Q.FortU[Fort] = null; Fort = -1; } House = -1; }
    void Break()
    {
        var u = U; if (House >= 0) HouseOut(true); Free(); _sqz = null; _thin = false; _path = _ap = null; _rq = 0; _down = u.Low = u.Pinned = false; u.State = UState.Rout; u.RoutT = 0; if (u.Cls == Cls.Inf && u.Form != Form.Skirm || u.Form == Form.Garrison) u.Form = K.Skirm > 0 ? Form.Skirm : Form.Column; u.Order = Order.Of(Ord.Hold); u.Charge = false; u.Run = true; u.Tgt = null; u.CanFire = _can = false; ChT = ThT = Kite = 0; u.Morale = MathF.Max(0, u.Morale); u.Engaged = _eng = 0;
        foreach (var f in B.Units) { if (f == u || f.State != UState.Ok || !f.Here) continue; float d = M0.Hyp(f.X - u.X, f.Z - u.Z); if (!B.Foe(u, f)) { if (d < 100) f.Brain.OnBreakFriend(u); } else if (d < 130) f.Morale = MathF.Min(f.MoraleMax, f.Morale + 4); }
        for (int i = 0; i < u.N0; i++) { var r = B.Rng(u.O + i, Use.Rout); F[i].Spd = .82f + .36f * r.F(); F[i].Mo = 1; if (B.M.St[u.O + i] is Do.Aim or Do.Fire or Do.Throw or Do.Melee) B.M.Set(u.O + i, Do.Run, B.T); } B.Say(new Ev { T = EvT.Break, P = new(u.X, B.L.Y(u.X, u.Z), u.Z), A = u.Id, Fac = u.Fac }); Msg($"{u.Name} 溃退", true);
    }
    // 逃：跑出地图边就算离场；跑远了、没人追、人还够多，军官把队伍重新收起来
    void Flee()
    {
        var u = U; var M = B.M; u.RoutT += C.DT; _flow = Q.Flee(u); double sx = 0, sz = 0; int n = 0; for (int m = u.O; m < u.O + u.N0; m++) { if (M.Alive[m] != 1) continue; if (MathF.Abs(M.X[m]) > B.Half + 40 || MathF.Abs(M.Z[m]) > B.Half + 40) { M.Alive[m] = 0; M.St[m] = Do.Off; M.V[m] = 0; u.N--; Fled++; continue; } sx += M.X[m]; sz += M.Z[m]; n++; } if (n < 1) { u.State = UState.Gone; return; }
        float X = (float)(sx / n), Z = (float)(sz / n), dx = X - u.X, dz = Z - u.Z; if (dx * dx + dz * dz > .0004f) u.Dir = M0.To(u.Dir, MathF.Atan2(dx, dz), .06f); u.X = X; u.Z = Z; _lx = float.NaN; u.Speed = u.Horse ? 7 : 3.4f; u.Still = 0; u.Fat = MathF.Min(1, u.Fat + .001f * C.DT); if (B.Tick % 40 == u.Id % 40) Spread();
        float d = 999; foreach (var c in u.Near) if (c.E.Here && c.E.State == UState.Ok) { d = c.D; break; }
        if (u.RoutT > 14 && d > 150 && u.N > u.N0 * .34f && u.Morale > 30 && u.Rallied < 2)
        {
            u.State = UState.Ok; u.Rallied++; u.Form = u.Cls == Cls.Inf ? Form.Column : Form.Line; u.Files = DefFiles(u.Form); Stop(); u.Dir = u.Want = B.Fac[u.Fac].HomeDir; B.Nav.Snap(Cl, ref u.X, ref u.Z); _bn = 0; _tn = 0; Crumb(); _ld = u.Dir; u.Speed = 0; _dis = u.Dis = 4; Layout(); _asg |= 5; B.Say(new Ev { T = EvT.Rally, P = new(u.X, B.L.Y(u.X, u.Z), u.Z), A = u.Id, Fac = u.Fac }); Msg($"{u.Name} 重新集结");
        }
        else if (d > 140) u.Morale = MathF.Min(60, u.Morale + C.DT * .9f);
    }
    public int Fled; NavFlow _flow;
    // 溃兵占多大一片，给碰撞、视野、对方估计用
    void Spread() { var M = B.M; double s = 0; int n = 0; for (int m = U.O; m < U.O + U.N0; m++) if (M.Alive[m] == 1) { float x = M.X[m] - U.X, z = M.Z[m] - U.Z; s += x * x + z * z; n++; } if (n > 0) U.Hw = U.Hd = Math.Clamp((float)Math.Sqrt(s / n), 2, 40); }
}
