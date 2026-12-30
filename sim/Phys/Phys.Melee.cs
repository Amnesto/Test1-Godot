using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 近战：出手的那一刻结算一次，见 docs/spec/physics.md 第 7 节。
// Blow.Skill = 攻方 SkA ÷ 守方 SkD × 队形命令方面的系数（方阵、枪林、冲锋、溃逃、狂热、骑打步……），由各队的脑子算好，不填当 1。
// 这里只管身体上的事：够不够得着、长枪近身没用、侧后挡不住、倒地、居高临下、盾、部位、护甲、冲速、疲劳
public sealed partial class Phys
{
    int[] _rdy = []; void Ready(in Blow b) { if (b.Man >= 0 && B.M.Here(b.Man) && !B.M.Stunned(b.Man, B.T)) _rdy[b.Man] = B.Tick; }            // 这一刻开始结算时还能出手
    float[] _l0 = [];                                                                                 // 每种兵器“打实”的基准机会：让它对没有护甲的人每次出手平均放倒 .15 人，和网页版一样；护甲的差别由物理决定
    void InitMelee() { _rdy = new int[B.M.N]; Array.Fill(_rdy, -1); _l0 = new float[Db.Melees.Length]; for (int i = 0; i < _l0.Length; i++) _l0[i] = Math.Clamp(.15f / MathF.Max(.01f, Terminal.Mean(Terminal.Blow(Db.Melees[i], 0, .08f, 1), null, Terminal.OnFoot)), .15f, .95f); }
    public float LandChance(int mel) => _l0[mel];

    void Melee(in Blow b)
    {
        var M = B.M; int i = b.Man, j = b.Foe; if (i < 0 || _rdy[i] != B.Tick || b.Mel < 0 || b.Mel >= Db.Melees.Length) return; var m = Db.Melees[b.Mel]; var u = B.Units[M.Un[i]]; var r = B.Rng(i, Use.Melee); float str = 1 - .4f * M0.Clamp01(u.Fat); bool braced = m.ReachMin > 0 && M.V[i] < .8f;
        if (j < 0) { Chop(b, m, u, str, ref r); return; } if (!M.Here(j)) return;
        float dx = M.X[j] - M.X[i], dz = M.Z[j] - M.Z[i], d = MathF.Max(.05f, M0.Hyp(dx, dz)), rad = M.Mnt[j] switch { Mount.Horse => .45f, Mount.Elephant => 1.7f, Mount.Chariot => 1.6f, _ => 0 }, dy = M.Y[i] - M.Y[j]; if (d - rad > m.Reach + .8f || MathF.Abs(dy) > 2.6f) return;
        float side = M0.Wrap(MathF.Atan2(-dx, -dz) - M.Dir[j]), rel = MathF.Abs(side); bool down = M.Stunned(j, B.T), rear = rel > 1.9f; float sit = 1;                                                        // side：从挨打的人看，对手在哪一边（正是左）
        if (m.ReachMin > 0) sit *= d - rad > m.ReachMin ? 1.3f : .5f; if (rel > 1.15f) sit *= 2; if (down) sit *= 4; else if (M.Sta[j] == Pose.Prone) sit *= 2; if (dy > .35f) sit *= 1.12f;
        var at = new Vector3(M.X[j] - dx / d * .3f, M.Y[j] + 1.2f, M.Z[j] - dz / d * .3f); var dir = new Vector3(dx / d, 0, dz / d); var body = Db.Bodies[M.Body[j]]; var sd = M.Shield[j] > .05f ? body.Shield : null; int un = M.Un[j];
        if (!r.P(Math.Clamp(_l0[b.Mel] * (b.Skill > 0 ? b.Skill : 1) * sit, .02f, .95f))) { bool k = sd != null && r.P(.25f); B.Say(new Ev { T = k ? EvT.HitShield : EvT.Clash, P = at, V = dir, A = un, B = j, C = -1, F = m.E, Fac = u.Fac }); if (k) M.Shield[j] *= .995f; return; }
        // 打中哪里
        bool horse = M.Mnt[i] is Mount.Horse or Mount.Elephant or Mount.Chariot, hj = M.Mnt[j] == Mount.Horse, big = M.Mnt[j] is Mount.Elephant or Mount.Chariot; byte part = PMan; float[] sh = Terminal.OnFoot;
        if (big) part = M.Mnt[j] == Mount.Elephant ? r.P(m.Reach > 3 ? .25f : .08f) ? PCrew : r.P(.3f) ? PLeg : PBeast : r.P(.45f) ? PCrew : PBeast; else if (hj && !horse) { if (r.P(.3f)) part = PBeast; else sh = Terminal.VsRider; } else if (hj && r.P(.15f)) part = PBeast; else if (horse && !hj) sh = Terminal.FromHorse;
        var z = Zone.Thorax; if (part == PMan) { float tot = 0, q = r.F(); foreach (float v in sh) tot += v; q *= tot; for (int k = 0; k < 6; k++) { q -= sh[k]; if (q <= 0) { z = (Zone)k; break; } } } else if (part == PLeg) z = Zone.Legs;
        var t = Terminal.Blow(m, MathF.Max(0, b.VClose), braced ? .15f : .08f, str); float e0 = t.E;
        if (sd != null && part == PMan && !down)                                                          // 盾挡住正面和左侧；背着的盾只护后背
        {
            var a = M.ShAt[j]; float c = sd.Cover > 0 ? sd.Cover : MathF.Min(.75f, sd.W * sd.H * .9f); c *= M.Shield[j] * (a == ShieldAt.Locked ? 1 : a == ShieldAt.Away ? .55f : a == ShieldAt.Over ? .5f : 1); if (a == ShieldAt.Locked) c = MathF.Min(.92f, c + .12f); bool arc = a == ShieldAt.Slung ? rear : side > -1 && side < 1.9f;
            if (arc && r.P(c))
            {
                float mm = m.Kind == Contact2.Edge ? sd.E : m.Kind == Contact2.Point ? sd.P : sd.B, need = m.Kind == Contact2.Blunt ? t.E * .95f : Terminal.EReq(t.Q, t.Dc, mm, Terminal.Mild) * (1 + .08f * r.Gauss()); bool pass = t.E > need; B.Say(new Ev { T = EvT.HitShield, P = at, V = dir, A = un, B = j, C = -1, F = e0, G = pass ? 1 : 0, Fac = u.Fac }); if (m.Kind == Contact2.Edge && e0 > 140) M.Shield[j] *= .97f;
                if (!pass) { if (e0 > 400 && r.P(.5f)) B.Hurt(j, Outcome.Stunned, Cause.Melee, i, u.Id, u.Fac, M.X[i], M.Z[i], Zone.Arms); return; } t.E -= need; t.V *= MathF.Sqrt(t.E / e0);
            }
        }
        bool beast = part is PBeast or PLeg; float kg = M.Mnt[j] == Mount.Elephant ? 4000 : 500, scale = beast ? Terminal.Scale(kg, M.Mnt[j] == Mount.Elephant) : M.Wounds[j] > 0 && !big ? .6f : 1;
        if (beast && M.Mnt[j] == Mount.Elephant) scale *= Muscle(part, ref r);
        var w = Terminal.Body(ref t, beast ? body.Beast : body.Man, z, rear, 1, scale, beast ? 1.8f : 1, ref r); B.Say(new Ev { T = EvT.HitMan, P = at, V = dir, A = un, B = j, C = -1, F = w.Dep, G = (int)z, Fac = u.Fac });
        Harm(j, part, w, Cause.Melee, i, u.Id, u.Fac, M.X[i], M.Z[i], z, Math.Clamp(e0 / 150, .3f, 6), ref r);
    }
    // 徒手兵器打车：从手的高度朝车中心捅过去，交给载具模块判断是铁皮、履带还是敞着的人
    void Chop(in Blow b, MeleeDef m, Unit u, float str, ref Rand r)
    {
        if (b.FoeUnit < 0 || b.FoeUnit >= B.Units.Count) return; var e = B.Units[b.FoeUnit]; var M = B.M; var a = new Vector3(M.X[b.Man], M.Y[b.Man] + 1.3f, M.Z[b.Man]); var c = e.Veh != null ? new Vector3(e.Veh.X, e.Veh.Y + 1.1f, e.Veh.Z) : new Vector3(e.X, a.Y, e.Z); var d = c - a; float L = d.Length(); if (L < .1f) return; d /= L; var q = a + d * MathF.Min(L, m.Reach + 1);
        foreach (var k in B.Hulls) if (k.Ray(a, q, -1, out var h) && h.Un == b.FoeUnit) { var t = Terminal.Blow(m, MathF.Max(0, b.VClose), .08f, str); t.CosT = h.Cos; var s = new Shot { P = a, V = d * t.V, Ammo = -1, Man = b.Man, Un = u.Id, Fac = u.Fac, Tgt = b.FoeUnit, SkipVeh = -1, SkipBox = -1 }; k.Hit(h, ref t, s, ref r); B.Say(new Ev { T = EvT.Clash, P = h.P, V = d, A = b.FoeUnit, B = -1, C = -1, F = m.E, Fac = u.Fac }); return; }
    }
}
