using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 坦克、装甲车、自行火炮、卡车的脑子：听命令、挑停车的地方、车组的士气。开车在 VehBrain.Drive.cs，打炮在 VehBrain.Guns.cs。
// 规则、秒数、门槛照网页版 w1_vsim.js，见 docs/spec/vehicles_air.md 第 2、3 节；伤害全部由物理算
public sealed partial class VehBrain : Brain
{
    public readonly VehRec R; public readonly VehType T; public readonly VehDef V; readonly Vehicles S; float _atT, _ordT, _pace = 1, _shakeT, _shakeN; bool _fell;

    public VehBrain(Battle b, Unit u) : base(b, u)
    {
        S = Vehicles.Of(b); string key = u.K.Vh, two = J.S(u.K.Raw, "pair"); if (two != null) { int n = 0; foreach (var q in b.Units) if (q.Fac == u.Fac && q.Kind == u.Kind && q.Id < u.Id) n++; if (n % 2 == 1) key = two; }     // 一个番号两种型号的，隔一辆换一种
        T = VehType.Of(key); V = T.V; u.Veh = R = new VehRec(); R.Setup(u, T); S.Add(this);
    }

    public override void Deploy()
    {
        float x = U.X, z = U.Z; if (float.IsInfinity(B.Nav.Cost(T.Nav, x, z))) { B.Nav.Snap(T.Nav, ref x, ref z); } U.Form = Form.Loose; U.Hw = V.Wid / 2 + 1; U.Hd = V.Len / 2 + 1; R.X = R.Px = x; R.Z = R.Pz = z; R.Dir = R.Pdir = U.Dir; Stand(true); R.Py = R.Y; R.Ppitch = R.Pitch; R.Proll = R.Roll; Carry(); U.Px = x; U.Pz = z; R.Cond();
    }
    // 编队、车里那个占位的兵跟着车走
    void Carry() { U.X = R.X; U.Z = R.Z; U.Dir = R.Dir; var M = B.M; for (int i = U.O; i < U.O + U.N0; i++) { M.X[i] = R.X; M.Z[i] = R.Z; M.Dir[i] = R.Dir; } }
    public void Msg(string s, bool all = false) => B.Say(new Ev { T = EvT.Msg, S = U.Name + " " + s, A = U.Id, Fac = all ? (byte)255 : U.Fac, P = R.Pos });
    void Go(float x, float z) { R.Way = B.Nav.Path(T.Nav, R.X, R.Z, x, z); R.Wi = 0; R.FDir = float.NaN; R.BlkT = 0; }
    public void Stop() { R.Way = null; R.FDir = float.NaN; }
    public void Wait() => Hold();                                                          // 停下来等人上下车
    void Hold() { var o = Order.Of(Ord.Hold); o.X = R.X; o.Z = R.Z; U.Order = o; U.Charge = false; Stop(); }

    // ---------- 命令 ----------
    public override bool Cmd(in Order q)
    {
        var o = q; switch (o.T)
        {
            case Ord.Hold: case Ord.Halt: { Hold(); if (o.HasDir && !V.Whl) R.FDir = o.Dir; return true; }
            case Ord.Unload: if (U.Riders == null || U.Riders.Count == 0) return false; Hold(); S.Drop(U, false); return true;
            case Ord.Pick: case Ord.Load:
                { var e = o.Target >= 0 && o.Target < B.Units.Count ? B.Units[o.Target] : null; if (e == null || S.Room(U) < e.N && !S.Fits(e, U)) return false; U.Charge = false; if (M0.Hyp(e.X - R.X, e.Z - R.Z) > 24) { o.T = Ord.Pick; o.V = 0; U.Order = o; Go(e.X, e.Z); } else { Hold(); return S.Seat(e, U); } return true; }
            case Ord.Attack: { var e = o.Target >= 0 && o.Target < B.Units.Count ? B.Units[o.Target] : null; if (e == null || !e.Here || !B.Foe(U, e) || e.Cls == Cls.Air || T.Fits.Length == 0) return false; U.Order = o; U.Charge = o.Charge; _atT = 0; _ordT = B.T; return true; }
            case Ord.Bomb: { if (T.Gun < 0) return false; U.Order = o; U.Charge = false; Shell(); return true; }
            case Ord.Move: case Ord.Garrison: case Ord.Home: { if (o.T == Ord.Home) { o.X = B.Fac[U.Fac].HomeX; o.Z = B.Fac[U.Fac].HomeZ; } o.T = Ord.Move; o.X = Math.Clamp(o.X, 15 - B.Half, B.Half - 15); o.Z = Math.Clamp(o.Z, 15 - B.Half, B.Half - 15); U.Order = o; U.Charge = false; _ordT = B.T; Go(o.X, o.Z); return true; }
            default: return false;
        }
    }
    // 打一个地方：够不着、看不见就先开过去
    void Shell()
    {
        var o = U.Order; float d = M0.Hyp(o.X - R.X, o.Z - R.Z), far = V.W2 || V.Cw ? V.W[T.Gun].R * .85f : 380; if (d <= far && B.L.LosY(R.X, R.Z, R.Y + V.W[T.Gun].Y, o.X, o.Z, B.L.Y(o.X, o.Z) + 1.2f)) { Stop(); return; } float k = (d > far ? far * .87f : d * .6f) / MathF.Max(1, d); Go(o.X + (R.X - o.X) * k, o.Z + (R.Z - o.Z) * k);
    }

    // ---------- 每刻 ----------
    public override void Think()
    {
        S.Crew(this); if (U.State == UState.Gone) return; int tk = B.Tick + U.Id; float t = B.T; U.Recent *= .99f; bool sec = tk % 20 == 0; if (tk % 10 == 0) { U.Danger = U.Near.Count > 0; Fear(); }
        // 压制：装甲里头缓得快，敞篷的跟步兵一样；士气慢慢回来，人少了回不满
        U.Sup = MathF.Max(0, U.Sup - (T.Op >= .35f ? 7 : 11) * C.DT); U.Shock = MathF.Max(0, U.Shock - 9 * C.DT); if (sec) Spirit();
        var o = U.Order; if (U.State != UState.Ok) return;
        switch (o.T)
        {
            case Ord.Attack: Hunt(o); break;
            case Ord.Move: if (sec) _pace = Pace(); break;
            case Ord.Pick: { var e = B.Units[o.Target]; if (!e.Fights) Hold(); else if (R.Way == null) { Hold(); S.Seat(e, U); } break; }
            case Ord.Bomb: if (tk % 40 == 0 && R.Way == null && !Bearing(o) && U.Still > 3) Shell(); break;
        }
        if (o.T != Ord.Move) _pace = 1; if (tk % 5 == 0) Shake();
    }
    bool Bearing(in Order o) => B.L.LosY(R.X, R.Z, R.Y + V.W[T.Gun].Y, o.X, o.Z, B.L.Y(o.X, o.Z) + 1.2f);

    // 进攻：每四秒看一次，开到合适的距离停下来打
    void Hunt(in Order o)
    {
        var e = B.Units[o.Target]; if (!e.Here || e.RideIn >= 0) { if (!e.Here || !B.Units[e.RideIn].Here) { Hold(); return; } e = B.Units[e.RideIn]; } if ((_atT -= C.DT) > 0) return; _atT = 4; float d = M0.Hyp(e.X - R.X, e.Z - R.Z), r = U.Charge ? e.Veh != null ? 25 : 0 : Range(e); bool see = false, arm = false; foreach (var p in R.Wp) arm |= !p.Ko; if (!arm && !(U.Charge && e.Veh == null)) { Msg("武器都坏了，打不了"); Hold(); return; } foreach (var c in U.Near) if (c.E == e) { see = c.L; break; }
        if (d <= r) { if (see || d < 25) { if (R.Way != null && !Covered(e)) return; Stop(); } else GoNear(e, d, d * .7f); return; }       // 够近了却看不见：再往前挪
        if (d < r * 1.4f && see && U.Order.T == Ord.Attack && !U.Charge) { if (R.Way != null && U.Tgt == e && Covered(e)) Stop(); if (R.Way == null) return; }
        GoNear(e, d, r * .85f);
    }
    void GoNear(Unit e, float d, float r) { float k = r / MathF.Max(1, d); Go(e.X + (R.X - e.X) * k, e.Z + (R.Z - e.Z) * k); if (!U.Charge) Down(e, r); }
    // 露炮塔、藏车身：炮看得见对面，车身看不见
    bool Covered(Unit e) => T.U.Length > 0 && Mask(R.X, R.Z, e);
    bool Mask(float x, float z, Unit e) { float y = B.L.Y(x, z), ey = B.L.Y(e.X, e.Z) + 1.3f; return B.L.LosY(x, z, y + T.Top - .25f, e.X, e.Z, ey) && !B.L.LosY(x, z, y + .75f, e.X, e.Z, ey); }
    void Down(Unit e, float r)
    {
        var w = R.Way; if (T.U.Length == 0 || w == null) return; float x = R.X, z = R.Z; for (int i = 0; i < w.Count; i++) { float dx = w[i].X - x, dz = w[i].Y - z, l = M0.Hyp(dx, dz); int n = Math.Max(1, (int)(l / 5)); for (int k = 1; k <= n; k++) { float px = x + dx * k / n, pz = z + dz * k / n, d = M0.Hyp(e.X - px, e.Z - pz); if (d > r * 1.45f || !Mask(px, pz, e)) continue; w[i] = new(px, pz); w.RemoveRange(i + 1, w.Count - i - 1); return; } x = w[i].X; z = w[i].Y; }
    }

    // 开到多近停下来打。看自己有什么、对面是什么，不看年代的名字；数是网页版的
    public float Range(Unit e)
    {
        var g = Best('g'); bool veh = e.Veh != null; if (T.AaMsl && g < 0) return 420; int m = Best('r'); if (m >= 0 && !T.AaMsl && veh && R.Wp[m].Ammo > 0) return V.W[m].R * .62f; bool load = U.Riders is { Count: > 0 };
        if (g < 0) return V.Cw ? veh ? 260 : load ? 190 : 250 : V.W2 ? V.Whl ? 170 : V.Ht ? 190 : 120 : V.Whl ? 110 : 90; float r = V.W[g].R; if (!V.Cw && !V.W2) return 170;
        if (!veh) return e.Guns != null && !e.K.Mg && !e.K.Mo ? MathF.Min(300, r * .4f) : V.Cw ? V.Arm[0] < 180 ? MathF.Min(430, r * .45f) : MathF.Min(360, r * .36f) : V.Whl ? 300 : MathF.Min(280, r * .4f);
        int face = Vehicles.Face(e.Veh, R.X, R.Z); foreach (float f in V.Cw ? Fc : F2) if (Best(g, e, r * f, face, out _) > (V.Cw ? .5f : .55f)) return r * f; return V.Cw ? 130 : 110;
    }
    static readonly float[] Fc = [.72f, .55f, .42f, .3f, .2f], F2 = [.72f, .55f, .4f, .28f, .18f];
    int Best(char k) { for (int i = 0; i < V.W.Length; i++) if (V.W[i].K == k && !R.Wp[i].Ko && (T.Fits[i].Main != null || T.Fits[i].Msl != null)) return i; return -1; }

    // 一起出发的几辆车互相等：跑在前头的压着点速度
    float Pace()
    {
        var o = U.Order; float my = M0.Hyp(o.X - R.X, o.Z - R.Z), hx = (o.X - R.X) / MathF.Max(1, my), hz = (o.Z - R.Z) / MathF.Max(1, my), p = 1; if (my < 15) return 1;
        foreach (var q in S.All) { if (q == this || q.U.Fac != U.Fac || q.R.Dead || q.U.Order.T != Ord.Move || MathF.Abs(q._ordT - _ordT) > 1.5f || !q.Able || M0.Hyp(q.R.X - R.X, q.R.Z - R.Z) > 75) continue; float qx = q.U.Order.X - q.R.X, qz = q.U.Order.Z - q.R.Z, l = M0.Hyp(qx, qz); if ((qx * hx + qz * hz) / MathF.Max(1, l) < .85f) continue; float ahead = l - my; if (ahead > 9) p = MathF.Min(p, ahead > 25 ? .35f : .65f); } return p;
    }
    public bool Able => !R.Immobile && R.StuckT <= 0 && !R.Dead && R.OutT < 0;

    // 被一大群人贴上来：不是冲锋、动得了，就往人少的一头开出去，边走边打。车一停下，斧子、炸药包就够得着
    void Shake()
    {
        if (_shakeT > B.T || !Able || R.Unl.Count > 0 || R.HoldT > B.T) return; int f = 0, k = 0; float s = R.Az.X, c = R.Az.Z; foreach (int i in B.Grid.Around(R.X, R.Z, V.Len / 2 + 5)) { var u = B.Units[B.M.Un[i]]; if (!B.Foe(U, u) || B.M.In[i] >= 0) continue; float dx = B.M.X[i] - R.X, dz = B.M.Z[i] - R.Z, w = dx * s + dz * c; if (w > 0) f++; else k++; }
        if (f + k < 5) { _shakeN = 0; return; } if (U.Order.T is Ord.Move && R.Way != null || U.Charge && R.Way != null) return; if ((_shakeN += .25f) < 1.2f) return; _shakeN = 0; _shakeT = B.T + 9; float g = V.Whl || k <= f ? -1 : 1; if (f < k) g = 1; float x = R.X + s * 55 * g, z = R.Z + c * 55 * g; if (MathF.Abs(x) > B.Half - 20 || MathF.Abs(z) > B.Half - 20) { g = -g; x = R.X + s * 55 * g; z = R.Z + c * 55 * g; } Go(x, z); _atT = 6; R.Rev = g < 0; _back = g < 0;
    }
    bool _back;                                                                            // 这一趟是倒着开的

    // 步兵怕坦克：近处看得见的。反坦克的班和炮手不怕。网页版每秒 .8（轮式 .25）
    void Fear() { foreach (var c in U.Near) { if (c.D > 45) break; var e = c.E; if (!c.L || e.Veh != null || e.State != UState.Ok || e.K.FoeV || e.K.At || e.Guns != null && !e.K.Mg) continue; e.Dm(Why.Tank, (V.Whl ? .25f : .8f) * .5f); } }

    // ---------- 车组的士气 ----------
    void Spirit()
    {
        int n = R.Alive_, N = R.Cs.Length; float cap = U.K.Mor * (1 - .45f * (1 - (float)n / N)); U.MoraleTrend = U.MoraleTrend * .6f + .4f * (U.Morale - U.MoraleMax); if (U.Morale < cap && U.Sup < 40) U.Morale = MathF.Min(cap, U.Morale + (B.T - U.LastHit > 12 ? .8f : .2f)); U.MoraleMax = U.Morale;
        if (U.State == UState.Ok && U.Morale < 18 && !R.Immobile && !_fell) { U.State = UState.Rout; U.RoutT = B.T; _fell = true; U.Charge = false; Flee(); B.Say(new Ev { T = EvT.Break, A = U.Id, P = R.Pos, Fac = U.Fac }); foreach (var f in B.Units) if (f != U && !B.Foe(U, f) && f.Here && M0.Hyp(f.X - U.X, f.Z - U.Z) < 60) f.Brain.OnBreakFriend(U); }
        else if (U.State == UState.Rout) { if (R.Way == null && B.T - U.RoutT > 6) { U.Morale += 1.2f; if (U.Morale > 32) { U.State = UState.Ok; U.Rallied = B.T; _fell = false; Hold(); B.Say(new Ev { T = EvT.Rally, A = U.Id, P = R.Pos, Fac = U.Fac }); } } else U.Morale = MathF.Min(32, U.Morale + .25f); }
    }
    // 撑不住了：倒着往自家那边撤，正面朝敌人
    void Flee() { var F = B.Fac[U.Fac]; float dx = F.HomeX - R.X, dz = F.HomeZ - R.Z, l = M0.Hyp(dx, dz), k = MathF.Min(1, 200 / MathF.Max(1, l)); Go(Math.Clamp(R.X + dx * k, 25 - B.Half, B.Half - 25), Math.Clamp(R.Z + dz * k, 25 - B.Half, B.Half - 25)); _back = !V.Whl && MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - R.Dir)) > 1.6f; }

    public override void OnPress(float v, bool heavy, float fx, float fz, int byUnit)
    {
        // 枪弹在钢板上叮叮响，车长缩回去；敞篷车上的人真的抬不起头；大口径炮弹震得人发懵
        float k = heavy ? .5f : .10f + .75f * R.Exposed; U.Sup = MathF.Min(100, U.Sup + v * k); if (heavy) { U.Shock = MathF.Min(120, U.Shock + v * .35f); if (v > 20) U.Morale -= .02f * v; }
    }
    public override void OnBreakFriend(Unit f) { if (U.State == UState.Ok) U.Dm(Why.Rout, 1.5f); }
    public override void OnGeneralDead(Unit g) => U.Dm(Why.Gen, 5);
}
