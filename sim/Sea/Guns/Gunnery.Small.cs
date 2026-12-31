using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 弓弩、投枪、火枪：用陆军同国同年代的家伙，站在甲板上隔着水打。一轮算一束，准的一束、随手放的一束
public sealed partial class Gunnery
{
    const int VolleyGap = 20;                                                                       // 两秒一轮
    // 两条船的船身隔多远（中线段到中线段，扣掉那两处的半宽）。pa pb 是最近的两点（船坐标的 z）
    static float Clear(SeaShip a, in SeaPose pa, SeaShip b, in SeaPose pb, out float za, out float zb)
    {
        float ha = .47f * a.H.L, hb = .47f * b.H.L; var (sa, ca) = MathF.SinCos(pa.Dir); var (sb, cb) = MathF.SinCos(pb.Dir); float wx = pa.X - pb.X, wz = pa.Z - pb.Z, B1 = sa * sb + ca * cb, D = sa * wx + ca * wz, E = sb * wx + cb * wz, k = 1 - B1 * B1; za = k > 1e-4f ? Math.Clamp((B1 * E - D) / k, -ha, ha) : 0; zb = Math.Clamp(B1 * za + E, -hb, hb); za = Math.Clamp(B1 * zb - D, -ha, ha); zb = Math.Clamp(B1 * za + E, -hb, hb);
        float dx = wx + sa * za - sb * zb, dz = wz + ca * za - cb * zb; return MathF.Sqrt(dx * dx + dz * dz) - a.H.HalfAt(za, a.H.Fb * .5f) - b.H.HalfAt(zb, b.H.Fb * .5f);
    }

    void Small(SeaShip s, SeaOut o)
    {
        if (!B.Due(s.Id * 7, VolleyGap) || s.Plan.Fire == FireP.Hold) return; var g = s.Gun; var q = _kit[s.Id]; if (g.FoeN == 0 || q.Bow == null && q.Gun == null && q.Dart == null) return; Span<int> best = stackalloc int[2]; best.Fill(-1); Span<float> gap = stackalloc float[2]; gap.Fill(1e9f); float reach = MathF.Max(Far(q.Bow), Far(q.Gun)); reach = MathF.Max(reach, 25);
        for (int i = 0; i < g.FoeN; i++) { ref readonly var f = ref g.Foes[i]; if (f.D > reach + 200) continue; var t = B.Ships[f.Id]; if (t.Under || !t.Fights) continue; float c = MathF.Max(1, Clear(s, s.P, t, t.P, out _, out _)); int side = s.Bearing(t.P.X, t.P.Z) >= 0 ? 0 : 1; if (c < gap[side]) { gap[side] = c; best[side] = f.Id; } }
        int n = s.Posts[(int)Post.Marines]; if (s.PostFull[(int)Post.Marines] == 0) return; if (B.Tick - s.Men.FightAt < 150) n = n * 2 / 5; bool both = gap[0] < reach && gap[1] < reach; int room = (int)(s.H.L * 2.4f); for (int k = 0; k < 2; k++) if (best[k] >= 0 && gap[k] < reach) Volley(s, B.Ships[best[k]], k == 0 ? 1 : -1, gap[k], Math.Min(room, both ? n / 2 : n), q, o);      // 靠着船舷两排人
    }
    // 在颠着的船上，弓弩过了射程的六成、滑膛枪过了一半就不值得放了
    static float Far(WeaponDef w) => w == null ? 0 : MathF.Min(w.Range * (w.Ammo.Kind == Contact2.Ball ? .55f : .6f), 420);

    void Volley(SeaShip s, SeaShip t, int side, float gap, int n, Kit q, SeaOut o)
    {
        if (n <= 0) return; var g = s.Gun; float bows = q.Bow == null ? 0 : q.Gun == null || s.T.BowFrac > 0 ? MathF.Max(s.T.BowFrac, q.Gun == null ? .15f : 0) : 0; int nb = (int)(n * bows + .5f), ng = q.Gun != null ? n - nb : 0, nd = q.Gun == null ? n - nb : 0; if (nb > 0 && gap < Far(q.Bow) && g.Shafts > 0) { int k = Send(s, t, side, gap, nb, q.Bow, Weap.Arrow, EvT.Arrow, 0, g.Shafts, o); g.Shafts -= k; } if (ng > 0 && gap < Far(q.Gun)) Send(s, t, side, gap, ng, q.Gun, Weap.Small, EvT.Volley, 1, 1 << 20, o); if (nd > 0 && gap < 22 && g.Darts > 0 && q.Dart != null) { int k = Send(s, t, side, gap, nd, q.Dart, Weap.Arrow, EvT.Arrow, 2, g.Darts, o); g.Darts -= k; }
    }
    // 放过去的箭和弹，有几成真有机会伤人：对面的人伏在舷墙、吊铺、盾牌后面，露头的十个里头一个；一支箭最多打倒一个，挤得再密也不能算两个；居高临下多打着几个
    static float Bare(SeaShip s, SeaShip t, WeaponDef w)
    {
        float dens = t.Dmg.Open0 * t.Hands / MathF.Max(6, t.H.Deck * .8f), sin = MathF.Abs(MathF.Sin(t.Bearing(s.P.X, s.P.Z))), x = dens * MathF.Min(t.H.B / MathF.Max(.2f, sin), .8f * t.H.L) * .34f * Terminal.PInc(.4f * w.Ammo.M * w.Ammo.V0 * w.Ammo.V0, Zone.Abdomen); return .1f * Math.Clamp(1 + .1f * (s.T.BoardH - t.T.BoardH), .6f, 1.6f) * (x > .01f ? (1 - MathF.Exp(-x)) / x : 1);
    }
    // 放一轮，返回放出去几支
    int Send(SeaShip s, SeaShip t, int side, float gap, int men, WeaponDef w, Weap arm, EvT say, int key, int left, SeaOut o)
    {
        var r = B.Rng(s.Id, Use.SeaMisc, key * 2 + (side > 0 ? 1 : 0)); float each = w.Rpm > 0 ? 60 / w.Rpm * 3 : w.Cycle + w.Reload / Math.Max(1, w.MagN), k = men * VolleyGap * SeaC.DT / MathF.Max(1, each) * s.K.N.Volley * (1 - .3f * M0.Clamp01(s.Men.Tired)) * (arm == Weap.Arrow ? .6f : .75f); int n = Math.Min(left, (int)(k + r.F())); if (n <= 0) return 0;      // 靠着船舷、隔着别人，轮不到人人都放
        float z = Math.Clamp((t.P.X - s.P.X) * s.A.Z.X + (t.P.Z - s.P.Z) * s.A.Z.Z, -.25f, .25f) * s.H.L; var from = s.A.World(new Vector3(side * s.H.HalfAt(z, s.H.Fb), s.H.DeckY(z) + 1.4f, z)); float zt = Math.Clamp(Vector3.Dot(from - t.A.O, t.A.Z), -.4f * t.H.L, .4f * t.H.L); var to = t.A.World(new Vector3(0, t.H.DeckY(zt) + .1f, zt)); float v0 = w.Ammo.V0;
        // 人站在甲板上有一米七高，弹丸那一组只认碰到甲板的：瞄甲板正中，再把上下的散布按“甲板斜着看过去有多高”和人高的比例收窄，落在甲板上的几成就等于从人堆里穿过去的几成。平着射老是从甲板上面掠过去，弓手就少拉一点、射得弯一点
        Vector3 v = default; float fall = -1; for (int i = 0; i < 3 && fall < .1f; i++) { float u = v0 * (1 - .22f * i); if (i > 0 && arm != Weap.Arrow || !B.Sys.Shots.Aim(w.Ammo, u, from, to, t.Vel, s.Vel, false, out var q, out float tof)) break; v = q; fall = (9.81f * tof - q.Y) / MathF.Max(1, MathF.Sqrt(q.X * q.X + q.Z * q.Z)); } if (v == default) return 0; v0 = v.Length(); float low = Math.Clamp(t.H.B * fall / 1.7f, .12f, 1), sway = Rolls(s, .5f) + .004f, pa = Math.Clamp(w.Pa, 0, 1); float hit = n * Bare(s, t, w); int na = (int)(hit * pa + r.F()), nu = (int)(hit * (1 - pa) + r.F()); Bunch(na, Hyp(Hyp(w.Sa, w.Sm), sway) * low, ref r); Bunch(nu, Hyp(w.Su, sway) * low, ref r);
        s.Tally.Shots += n; if (arm == Weap.Small) { if (side > 0) { s.Gun.PuffL += n * .008f; s.Gun.PuffPL += from * n * .008f; } else { s.Gun.PuffR += n * .008f; s.Gun.PuffPR += from * n * .008f; } } s.FiredAt = B.Tick; ref var e = ref o.Say(say, from, s.Id, side, w.Ammo.Id, n); e.V = Vector3.Normalize(v); e.Fac = s.Own; return n;
        void Bunch(int m, float sd, ref Rand q) { if (m <= 0) return; if (m == 1) { if (q.P(.5f)) return; m = 2; } float el = q.Gauss() * sd * .2f, yaw = q.Gauss() * sd * .2f; var u = v / v0; var right = Vector3.Normalize(new Vector3(u.Z, 0, -u.X)); var x = Vector3.Normalize(u + right * yaw + Vector3.UnitY * el) * v0; o.Shot.Add(new SeaShot { P = from, P0 = from, V = x + s.Vel, Ammo = (short)w.Ammo.Id, Mount = -1, Fac = s.Own, Arm = arm, Ship = s.Id, Tgt = t.Id, Plane = -1, N = m, Spread = sd, Wait = q.F() * SeaC.DT }); }
    }
}
