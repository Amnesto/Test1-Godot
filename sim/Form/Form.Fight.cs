using System;
using System.Numerics;

namespace Era.Sim;

// 逼近、冲锋、白刃
public sealed partial class FormBrain
{
    static FormBrain Of(Unit e) => e.Brain as FormBrain;
    static bool FormedOf(Unit e) => e.Form is Form.Line or Form.Column or Form.Square; static float Deep(Unit e) => e.Veh != null ? e.Veh.Hl : MathF.Min(e.Hw, e.Hd + 3);
    Contact Look(Unit e) { foreach (var c in U.Near) if (c.E == e) return c; return default; }
    // 从 e 看，对着 (x,z) 那一面偏离正面多少弧度
    static float Off(Unit e, float x, float z) => MathF.Abs(M0.Wrap(MathF.Atan2(x - e.X, z - e.Z) - e.Dir));

    // ---------- 奉命去打一支敌队：该往哪走、朝哪 ----------
    float _shT = -99;
    void Hunt(ref float gx, ref float gz, ref float gd)
    {
        var u = U; var e = B.Units[u.Order.Target]; if (!e.Here || e.Veh != null && e.Veh.Dead || e.State == UState.Rout && u.Cls == Cls.Inf && (!u.Charge || !Shoots && u.Engaged <= 0) || e.Cls == Cls.Air) { Stop(); u.Want = u.Dir; return; }
        float dt = C.DT, t = B.T, ex = e.X, ez = e.Z, d = M0.Hyp(ex - u.X, ez - u.Z); var c = Look(e); bool los = c.E != null && c.L; gd = MathF.Atan2(ex - u.X, ez - u.Z); int fort = e.Form == Form.Garrison ? FortOf(e) : -1;
        if (fort >= 0)
        {
            var R = B.L.D.Forts[fort]; float cx = Math.Clamp(u.X, R.X0, R.X1), cz = Math.Clamp(u.Z, R.Z0, R.Z1), dd = M0.Hyp(u.X - cx, u.Z - cz), s = u.Charge ? u.Hd * .6f + 1.2f : MathF.Min(46, K.Range * .5f); if (dd > s && dd > .01f) { gx = cx; gz = cz; } if (dd > .01f) gd = MathF.Atan2(cx - u.X, cz - u.Z); if (u.Charge && dd < s + 14) Rush(); return;
        }
        if (u.Charge)
        {
            gx = ex; gz = ez; float gap = d - u.Hd - Deep(e); if (u.Cls == Cls.Cav && Blocks(e)) { if (gap < 5) Bounce(e, ref gx, ref gz, ref gd); } else if (gap < 30 && _shocked != e.Id) { _shocked = e.Id; _shT = t; Shock(e); }
            if (u.Cls == Cls.Inf && Climb(e, ref gx, ref gz, ref gd)) return; if (gap < 14) Rush(); if (_shocked >= 0 && gap > 60 && t - _shT > 20) _shocked = -1;
            if (u.Charge && e.Brain is FormBrain { House: < 0 } && e.Form != Form.Garrison)
                Front(e, ref gx, ref gz, ref gd);
            return;
        }
        float k = Jav ? .45f : 1; bool ha = u.HorseArcher, sk = u.Form == Form.Skirm;
        if (ha || sk)
        {   // 骑射：贴到射程里绕着射，对方扑上来就拉开，边跑边回身射。散兵：对方步兵冲过来就往后跑一段，转身再打
            bool foot = e.State == UState.Ok && e.Cls != Cls.Art && e.Veh == null, chase = foot && BigBrain.FastMount(e); if (Kite > 0) Kite -= dt;
            else if (ha ? d < (chase ? 115 * (Jav ? .55f : 1) : foot ? (e.Speed > 3 ? 62 : 44) * k : 0) + e.Hd && (chase || t > _kT) : foot && !e.Horse && e.Speed > 1.2f && d < 26 + e.Hd && t > _kT && MathF.Abs(M0.Wrap(gd + C.PI - e.Dir)) < .9f) { Kite = ha ? 5.5f : 4.5f; _kT = t + (ha ? 9 : 14); _kd = MathF.Atan2(u.X - ex, u.Z - ez) + (B.Rng(u.Id, Use.Think, 3).F() - .5f) * .7f; }
            if (Kite > 0) { gx = Math.Clamp(u.X + MathF.Sin(_kd) * 40, 15 - B.Half, B.Half - 15); gz = Math.Clamp(u.Z + MathF.Cos(_kd) * 40, 10 - B.Half, B.Half - 10); gd = _kd; u.Run = true; return; }
            if (ha) { if (!los || d > K.Range * .72f + (u.Still > 1 ? 16 : 0)) { gx = ex; gz = ez; u.Run = true; } else u.Run = false; return; } u.Run = u.Order.Run;
        }
        float rg = K.Range > 150 && K.Proj == null ? K.Range * .62f : MathF.Min(K.Range * .66f, 80); if (!los || d > rg + (u.Still > 1 ? 14 : 0)) { gx = ex; gz = ez; }
    }
    // 队心停在离敌阵边沿半个纵深的位置，让两边的第一排接触。多队合击时按来向分开，外侧绕到翼端。
    void Front(Unit e, ref float gx, ref float gz, ref float gd)
    {
        var u = U; float x = u.Px - e.Px, z = u.Pz - e.Pz, d = M0.Hyp(x, z);
        if (d > 120) return;
        if (d < .1f) { gd = u.Dir; x = -MathF.Sin(u.Dir); z = -MathF.Cos(u.Dir); }
        float a = MathF.Atan2(x, z), left = 0, right = 0;
        var (es, ec) = MathF.SinCos(e.Dir);
        bool mounted = u.Horse || e.Horse;
        foreach (var v in B.Units)
        {
            if (v == u || v.Order.T != Ord.Attack || v.Order.Target != e.Id || !v.Charge || v.Brain is not FormBrain ||
                v.State != UState.Ok || !v.Here || B.Foe(u, v)) continue;
            float vx = v.Px - e.Px, vz = v.Pz - e.Pz;
            if (M0.Hyp(vx, vz) > d + 20) continue;
            if (mounted)
            {
                if (!v.Horse && !e.Horse) continue;
                float lateral = (vx - x) * ec - (vz - z) * es;
                if (lateral > 0 || lateral == 0 && v.Id > u.Id) left += v.Hw;
                else right += v.Hw;
                continue;
            }
            float delta = M0.Wrap(MathF.Atan2(vx, vz) - a);
            float room = MathF.Min(1.55f, 2 * MathF.Atan2(u.Hw + v.Hw + 1, MathF.Min(e.Hw, e.Hd) * 2 + u.Hd + v.Hd));
            if (delta > 0 || delta == 0 && v.Id > u.Id) left = MathF.Max(left, room - delta);
            else right = MathF.Max(right, room + delta);
        }
        if (mounted)
        {
            // 骑兵要冲过接触线，保留冲速，只把合击的几队沿正面错开。
            if (left == right) return;
            float shift = right - left;
            if (MathF.Abs(shift) > 40 || Barred(gx, gz, gx + ec * shift, gz - es * shift)) return;
            gx += ec * shift; gz -= es * shift;
            gd = MathF.Atan2(gx - u.X, gz - u.Z);
            return;
        }
        var (s, c) = MathF.SinCos(a + right - left);
        // 取队列矩形在三条轴上刚接触的最短队心间距，免得斜攻很宽的横队时停在空地上。
        float f = MathF.Abs(c * ec + s * es), h = MathF.Abs(s * ec - c * es);
        float r = u.Hd + MathF.Min(f * e.Hd + h * e.Hw,
            MathF.Min((e.Hd + h * u.Hw) / MathF.Max(f, .001f), (e.Hw + f * u.Hw) / MathF.Max(h, .001f)));
        // 散兵排距五米，第一排到阵形外沿比密集队列多约两米。
        if (u.Form == Form.Skirm) r -= 2;
        if (e.Form == Form.Skirm) r -= 2;
        gx = e.Px + s * r; gz = e.Pz + c * r;
        float dist = M0.Hyp(gx - u.X, gz - u.Z);
        if (dist < .15f || u.Engaged > 0 && MathF.Abs(d - r) < 1) gx = float.NaN;
        else if (d > r + 3) gd = MathF.Atan2(gx - u.X, gz - u.Z); // 接敌后后退整队也要朝敌，不能原地转身
    }
    void Rush() { if (ChT <= 0) for (int i = 0; i < F.Length; i++) F[i].Chg = 1; ChT = 5; }                                                                 // 冲锋的劲头：每人用一次冲锋那一下

    // 马冲不动的正面：站稳的方阵，枪尖朝着来路的长枪阵、盾墙，插好的木桩，工事
    internal bool Blocks(Unit e)
    {
        if (e.Dis >= 1.4f || e.Morale <= 32 || e.State != UState.Ok || e.Cls != Cls.Inf || e.K.Modern) return false; var b = Of(e); if (e.Form == Form.Square) return b == null || B.T - b.SqT > 5; if (U.Horse && B.L.At(e.X, e.Z) == 15) return true; if (e.Form is Form.Skirm or Form.Loose) return false; float f = Off(e, U.X, U.Z);
        return e.Pike && f < 1.05f || e.Spear && e.Still > 2.5f && e.Morale > (K.Atk > 2.3f ? 52 : 42) && f < .95f || Staked(e) && f < .95f;
    }
    // 盾墙：站定的横队。木桩：长弓手站够了时间就插好
    internal static bool SWall(Unit u) => u.K.Wall && u.Form == Form.Line && u.Still > 2.5f && u.State == UState.Ok;
    internal static bool Staked(Unit u) => u.K.Stake && u.Form == Form.Line && u.Still > 16 && u.State == UState.Ok;
    void Bounce(Unit e, ref float gx, ref float gz, ref float gd)
    {
        U.Dm(Why.Square, 9); float a = Recoil(e, 130); gx = U.Order.X; gz = U.Order.Z; gd = a;
        Msg($"{U.Name} 冲不动{(e.Form == Form.Square ? "方阵" : e.Pike ? "枪阵" : e.Spear ? "盾墙" : "木桩")}，被迫折返");
    }
    // 掉头跑开一段。返回跑的方向
    float Recoil(Unit e, float far)
    {
        _shocked = -1; float a = MathF.Atan2(U.X - e.X, U.Z - e.Z) + (B.Rng(U.Id, Use.Think, 4).F() - .5f) * .9f; var o = Order.Of(Ord.Move); o.X = Math.Clamp(U.X + MathF.Sin(a) * far, 10 - B.Half, B.Half - 10); o.Z = Math.Clamp(U.Z + MathF.Cos(a) * far, -B.Half, B.Half); o.Dir = M0.Wrap(a + C.PI); o.HasDir = o.Run = true; U.Order = o; U.Charge = false; U.Run = true; Plan(); return a;
    }
    void Msg(string s, bool all = false) => B.Say(new Ev { T = EvT.Msg, P = new(U.X, B.L.Y(U.X, U.Z), U.Z), A = U.Id, S = s, Fac = all ? (byte)255 : U.Fac });

    // 冲锋的气势：接触前就可能打垮对方
    void Shock(Unit e)
    {
        if (e.State != UState.Ok || e.Big != BigK.No || e.Veh != null) return; var u = U; bool cav = u.Horse; float p = (cav ? 17 : 12) * Math.Clamp((float)u.N / MathF.Max(20, e.N) * (cav ? 2.4f : 1), .5f, 1.6f) * (u.Morale / 85) * (1 - .7f * u.Fat) * (1 - .6f * Sn), fl = e.Form == Form.Loose ? 0 : Off(e, u.X, u.Z); var f = Of(e);
        if (e.Form is not (Form.Square or Form.Garrison)) { if (fl > 1.9f) p *= 1.9f; else if (fl > 1) p *= 1.5f; } else p *= cav ? .15f : .7f;
        if (cav && e.Cls == Cls.Inf && e.Form is Form.Skirm or Form.Loose) p *= 1.6f; if (K.Lance) p *= 1.3f; if (u.Pike) p *= 1.15f; if (e.Pike && fl < 1.05f) p *= cav ? .3f : .75f; else if (SWall(e) && fl < 1.05f) p *= cav ? .4f : .7f; if (cav && e.K.Acav && fl < 1.05f) p *= .6f; if (cav && e.K.NoSq && !e.Spear) p *= 1.15f;
        if (K.Spd > 1.1f && !cav) p *= 1.25f; if (K.Fury) p *= 1.25f; if (f != null && f.Kite > 0) p *= .2f; else if (e.Dis > 1.6f && e.Form != Form.Loose) p *= 1.35f; if (B.L.Y(u.X, u.Z) > B.L.Y(e.X, e.Z) + 1.5f) p *= 1.2f; p *= Dash(e);
        e.Dm(Why.Charge, p); e.Shock += p; if (cav && f != null) f.Scare = 3; B.Say(new Ev { T = EvT.Charge, P = new(u.X, B.L.Y(u.X, u.Z), u.Z), A = u.Id, B = e.Id, F = p, Fac = u.Fac });
    }
    // 冲锋的气势过林子、趟水、撞上工事就散了
    float Dash(Unit e)
    {
        var L = B.L; bool cav = U.Horse; int a = _g0, b = L.At(e.X, e.Z); float k = 1; if (b == 1 || a == 1) k *= cav ? .42f : .8f; else if (b is 14 or 2) k *= cav ? .8f : .95f; if (a is 3 or 5 or 13) k *= .5f; int c = L.At(e.X + MathF.Sin(e.Dir) * (e.Hd + 2), e.Z + MathF.Cos(e.Dir) * (e.Hd + 2)), w = b == 15 || c == 15 ? 15 : b == 9 || c == 9 ? 9 : 0; if (w != 0) k *= w == 15 ? cav ? .28f : .62f : cav ? .5f : .8f; return k;
    }
    // 地形对白刃的影响：攻的一方脚下、守的一方身前
    float Ground(int m, int j) { int a = B.L.At(B.M.X[m], B.M.Z[m]), b = B.L.At(B.M.X[j], B.M.Z[j]); float k = 1; if (a is 3 or 5 or 13) k *= b == a ? .9f : .72f; if (a == 1) k *= U.Horse || U.Pike ? .6f : U.Spear ? .85f : 1; if (b == 9 && a != 9) k *= .82f; else if (b == 15 && a != 15) k *= .72f; if (a == 12) k *= .9f; return k; }

    // ---------- 一下白刃（并行，Act 里）----------
    // 技巧、队形、命令方面的系数。够不够得着、侧后、居高、盾、甲、长枪近身没用，这些物理引擎自己算
    float Skill(int m, int j, Unit e, float dist)
    {
        var u = U; bool cav = u.Horse; var q = B.Ph.Of(e.K); float at = P.SkA * (1 - .35f * u.Fat), df = MathF.Max(.05f, q.SkD) * (1 - .25f * e.Fat), side = MathF.Abs(M0.Wrap(MathF.Atan2(B.M.X[m] - B.M.X[j], B.M.Z[m] - B.M.Z[j]) - e.Dir)); var f = Of(e); bool firm = e.Dis < 2 && e.State == UState.Ok;
        if (ChT > 0) at *= cav ? K.Lance ? 1.5f : 1.3f : K.Fury ? 1.55f : 1.35f; if (e.K.Sar && !cav && firm && side < .9f) at *= MathF.Min(1, .80f + .012f * (f?.Mt ?? 0)); else if (e.Pike && !e.Horse && !u.Pike && (K.Shd || K.Steel)) at *= K.Steel ? 1.3f : .8f; // 萨里沙方阵正面五排枪尖；打久了阵里会出缺口
        if (cav && e.Cls == Cls.Inf) { if (e.Form == Form.Square && firm) at *= .13f; else if (e.Form == Form.Garrison) at *= .05f; else if (e.Pike && firm && side < 1.05f) at *= .3f; else if ((e.Spear || Staked(e)) && firm && e.Still > 2 && side < 1) at *= .5f; else if (!e.K.Acav) at *= 1.35f; }
        if (!cav && (e.Horse || e.Big == BigK.Chariot)) at *= u.Form == Form.Square ? 1.7f : u.Pike && MathF.Abs(M0.Wrap(B.M.Dir[m] - u.Dir)) < 1.05f ? 1.9f : K.Acav ? 1.55f : u.Spear ? 1.1f : .62f;
        if (e.Big == BigK.Elephant) at *= cav ? .4f : u.Pike ? .85f : K.Jn > 0 || K.Pil > 0 ? 1.25f : 1; else if (e.Big == BigK.Chariot) at *= B.M.V[j] > 2.2f ? K.Acav || u.Pike ? .9f : .5f : 1.7f; if (SWall(e) && side < 1.1f) df *= 1.1f; if (f != null && f.PinT > B.T && e.K.Shd) df *= .88f;                       // 盾上挂着标枪，举不利索
         if (e.Form == Form.Garrison) df *= 1.7f; if (K.Sar && dist > 2.1f) at *= 1.06f; return at / df * Ground(m, j);
    }
    void Strike(int i, int m, ref Fm f)
    {
        var M = B.M; int foe = M.Foe[m];
        if (f.Hit == 1 && foe >= 0 && M.Mnt[foe] == Mount.Chariot && M.V[foe] > 2.2f)
        {
            // 车已从侧面掠过或前排挡住兵器时，先转身或等空当。1.6 米同 Phys.Melee 的战车半径。
            M.Set(m, Do.Melee, B.T);
            float fx = M.X[foe] - M.X[m], fz = M.Z[foe] - M.Z[m]; var (s, c) = MathF.SinCos(M.Dir[m]);
            if (fx * s + fz * c < 0 || MathF.Abs(fx * c - fz * s) > 1.6f ||
                !B.Phys.Clear(m, new(M.X[m], M.Y[m] + (U.Horse ? 1.9f : 1.2f), M.Z[m]),
                    new(M.X[foe], M.Y[foe] + 1.2f, M.Z[foe]), 0, 6, false)) return;
        }
        M.Sw[m] -= C.DT; if (M.Sw[m] > 0) return; var r = B.Rng(m, Use.Melee, 1); M.Sw[m] = (U.Horse && U.Speed > 4 ? .55f : 1.35f) + r.F() * .7f; short mel = f.Chg != 0 && ChT > 0 && P.Melee2 >= 0 ? P.Melee2 : M.Mel[m] >= 0 ? M.Mel[m] : P.Melee; if (mel < 0) return; if (f.Chg != 0 && ChT > 0) f.Chg = 0;
        if (f.Hit == 2) { Unit v = null; float vd = 3; foreach (var c in U.Near) if (c.E.Veh != null && c.E.Here) { float d = Hull(c.E, M.X[m], M.Z[m], out _, out _); if (d < vd) { vd = d; v = c.E; } } if (v == null) return; U.Out.Blows.Add(new Blow { Man = m, Foe = -1, FoeUnit = v.Id, Mel = mel, Skill = P.SkA }); }
        else
        {
            int j = M.Foe[m]; if (j < 0 || !M.Here(j) || !B.L.Same(M.In[m], M.In[j])) return; var e = B.Units[M.Un[j]]; float dx = M.X[j] - M.X[m], dz = M.Z[j] - M.Z[m], d = MathF.Max(.05f, M0.Hyp(dx, dz)); if (_sab >= 0 && mel == P.Melee && d < B.Ph.Melees[mel].ReachMin + (e.Horse ? .45f : 0)) mel = _sab; float vc = ((M.Vx[m] - M.Vx[j]) * dx + (M.Vz[m] - M.Vz[j]) * dz) / d; U.Out.Blows.Add(new Blow { Man = m, Foe = j, FoeUnit = -1, Mel = mel, VClose = MathF.Max(0, vc), Skill = Skill(m, j, e, d) });
        }
        M.St[m] = Do.Melee; M.T0[m] = M.HitT[m] = B.T;
    }

    // ---------- 重标枪齐投：隔着十几步站住，前几排一齐掷出，再拔剑冲上去 ----------
    internal float ThT; internal Unit ThE; float _thN, _thW; int _pila = -1;
    void Pilum(Contact foe)
    {
        var u = U; var M = B.M; if (_pila < 0) _pila = (int)K.Pil; if (ThT > 0) { ThT -= C.DT; if (ThT <= 0) { for (int m = u.O; m < u.O + u.N0; m++) if (M.Alive[m] == 1 && M.St[m] == Do.Throw) M.Set(m, Do.Ready, B.T); if (_pila <= 0) u.Spent = true; } return; }
        if (u.Engaged > 0 && (_thW += C.DT) > 4) { _pila = 0; u.Spent = true; return; }                                                                       // 来不及掷就被贴上：丢下标枪拔剑
        if (u.Engaged > 0 || u.Dis > 2.4f || Garr || House >= 0 || u.Form == Form.Square || B.T < _thN || foe.E == null || !foe.L || !(u.Will || u.Order.T == Ord.Attack) || _pila <= 0) return; Unit f = null; var tg = u.Order.T == Ord.Attack ? B.Units[u.Order.Target] : null;
        for (int k = 0; k < 2 && f == null; k++)
        {
            var e = k == 0 ? tg : foe.E; if (e == null || !e.Here || e.State != UState.Ok || e.Form == Form.Garrison || e.Cls is Cls.Gen or Cls.Air || e.Veh != null) continue; float a = MathF.Atan2(e.X - u.X, e.Z - u.Z), fl = Off(e, u.X, u.Z) % C.PI, gap = M0.Hyp(e.X - u.X, e.Z - u.Z) - u.Hd - (fl > .8f ? e.Hw * .6f : e.Hd); var b = Of(e); if (gap > (e.Form is Form.Skirm or Form.Loose ? 11 : e.Speed > 2.4f ? 30 : 20) || gap < 3 || MathF.Abs(M0.Wrap(a - u.Dir)) > .75f) continue; // 散兵不值得浪费，除非已经贴脸
            if (e.Horse && e.Big == BigK.No && !(e.Charge && e.Order.Target == u.Id) && u.Order.Target != e.Id || b != null && b.PinT > B.T + 43.4f && b.PinN > 1 && b.PinU != u.Id) continue; f = e;                                                // 骑兵来绕圈挑逗不上当；一个目标同时最多两支来掷
        }
        if (f == null) return; _pila--; var g = Of(f); if (g != null) { g.PinN = g.PinT > B.T + 43.4f ? g.PinN + 1 : 1; g.PinU = u.Id; g.PinT = B.T + 45; } ThE = f; ThT = 1.9f; _thN = B.T + 2.3f; int n = 0;
        for (int i = 0; i < u.N0; i++) { int m = u.O + i; if (M.Alive[m] != 1 || M.St[m] == Do.Melee || M.Stunned(m, B.T) || F[i].S >= SN || S[F[i].S].R > 3) continue; M.Set(m, Do.Throw, B.T); M.T0[m] = B.T + .35f * M.Rnd[m]; M.Tm[m] = .73f + .35f * M.Rnd[m]; n++; } f.Recent += .1f * n; if (g != null && f.Charge && !f.Horse && n > 20) { g.ChT = 0; f.Dm(Why.Cas, .07f * n); } if (n > 0) B.Say(new Ev { T = EvT.Volley, P = new(u.X, B.L.Y(u.X, u.Z), u.Z), A = u.Id, C = Th.Ammo.Id, Fac = u.Fac });
    }
}
