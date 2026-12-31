using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 弃船、落水的人、捞人。人一直记在原来那条船的账上：Fit → Sea → Left（自己人捞走、漂上岸）、Taken（敌人捞走）、Dead（淹死冻死）
public sealed partial class Gunnery
{
    const int SwimMen = 60;
    float _rescueReach;
    // 弃船时分批跳水，落水、获救和伤亡仍记在原船。
    void Abandon(SeaShip s)
    {
        var g = s.Gun; bool sink = s.S is SState.Sinking or SState.Scuttled, blaze = s.Alive && s.W.Fire > .92f && s.T.Hull is Hull0.Wood or Hull0.Reed; if (!sink && !blaze) return; ref var c = ref s.Men; if (!g.Leaving) { g.Leaving = true; if (s.F.Why == Fate.Magazine) { int k = (int)(c.Fit * .95f), h = c.Hurt; c.Fit -= k; c.Hurt = 0; c.Dead += k + h; s.Tally.Lost += k + h; } }
        var r = B.Rng(s.Id, Use.SeaCrew, 5001); int held = c.Taken - c.Far, men = c.Fit + held; float rate = blaze ? .01f : .008f + .05f * s.F.Sink + (MathF.Abs(s.F.List) > .5f ? .05f : 0); int n = Math.Min(men, (int)(men * rate + 1 + r.F())); if (n > 0) { int a = Math.Min(c.Fit, n), b = n - a; c.Fit -= a; c.Taken -= b; int hurt = Math.Min(c.Hurt, (int)(a * .25f * r.F() * 2)); c.Hurt -= hurt; c.Sea += n + hurt; Off(s, s, n + hurt, ref r); }
        for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; if (l.B == s.Id && l.OnA > 0) Off2(B.Ships[l.A], s, ref l.OnA, rate * 3, ref r); if (l.A == s.Id && l.OnB > 0) Off2(B.Ships[l.B], s, ref l.OnB, rate * 3, ref r); }
    }
    // 别船来的人也得走：a 的人离开 s
    void Off2(SeaShip a, SeaShip s, ref int on, float rate, ref Rand r) { int k = Math.Min(Math.Min(on, s.Deck.Men[a.Fac]), (int)(on * rate + 1 + r.F())); if (k <= 0) return; on -= k; s.Deck.Men[a.Fac] -= k; a.Men.Away -= k; a.Men.Sea += k; Off(s, a, k, ref r); }
    // 从 s 下水，按原船归组。水里每组至多 60 人，整船同时落水时在两舷摊开。
    void Off(SeaShip s, SeaShip whose, int n, ref Rand r)
    {
        var groups = B.Rafts;
        float side = r.F() < .5f ? -1 : 1, u = r.F();
        for (int j = 0; n > 0; j++, side = -side)
        {
            var p = s.A.World(new Vector3(side * (s.H.B * .5f + 5), 0, (u - .5f) * .8f * s.H.L));
            if (j == 0)
            {
                for (int i = groups.N - 1; i >= 0 && n > 0; i--)
                {
                    ref var group = ref groups[i];
                    if (group.Ship != whose.Id || group.K != 0 || group.Men <= 0 || group.Men >= SwimMen ||
                        group.T > 200 || SeaM.Dist(group.P.X, group.P.Z, p.X, p.Z) > 70 + s.H.L * .3f) continue;
                    int more = Math.Min(n, SwimMen - group.Men);
                    group.Men += more;
                    n -= more;
                }
                if (n == 0) break;
            }
            p.Y = B.WaterY(p.X, p.Z);
            var v = s.A.X * (side * .32f);
            int count = Math.Min(n, SwimMen);
            ref var q = ref groups.Add(new Raft { P = p, V = new Vector3(v.X, 0, v.Z), Ship = whose.Id, Men = count, By = -1, Fac = whose.Fac });
            B.Say(EvT.ManOver, p, whose.Id, q.Id, -1, count, fac: whose.Fac);
            n -= count;
            u = (u + .381966f) % 1;
        }
    }

    // 沉到水面下了：没走掉的多半跟着下去，剩下的浮上来
    void Gone(SeaShip s)
    {
        var g = s.Gun; g.Closed = true; ref var c = ref s.Men; var r = B.Rng(s.Id, Use.SeaCrew, 5002); bool boom = s.F.Why == Fate.Magazine; float save = boom ? .03f : s.F.Broken ? .4f : .6f; for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; if (l.B == s.Id) Down1(B.Ships[l.A], ref l.OnA, ref r); else if (l.A == s.Id) Down1(B.Ships[l.B], ref l.OnB, ref r); } for (int f = 0; f < SeaC.MaxFac; f++) if (s.Deck.Men[f] == 0) s.Deck.From[f] = -1;
        int held = c.Taken - c.Far, men = c.Fit + held, up = (int)(men * save + r.F()), hurt = (int)(c.Hurt * save * .25f); up = Math.Min(up, men); int dead = men - up + c.Hurt - hurt; c.Dead += dead; c.Sea += up + hurt; c.Fit = 0; c.Taken = c.Far; c.Hurt = 0; s.Tally.Lost += dead; Array.Clear(s.Posts); if (up + hurt > 0) Off(s, s, up + hurt, ref r);
        void Down1(SeaShip a, ref int on, ref Rand q) { Fell(a, s, ref on); int k = Math.Min(on, s.Deck.Men[a.Fac]); if (k <= 0) return; int u = Math.Min(k, (int)(k * save + q.F())); on -= k; s.Deck.Men[a.Fac] -= k; a.Men.Away -= k; a.Men.Sea += u; a.Men.Dead += k - u; a.Tally.Lost += k - u; if (u > 0) Off(s, a, u, ref q); }
    }

    void Rafts()
    {
        if (B.Tick % Beat == 5) foreach (var s in B.Ships) if (s.Here && (s.S is SState.Sinking or SState.Scuttled || s.W.Fire > .92f)) Abandon(s);
        var L = B.Rafts; const float dt = SeaC.DT; for (int i = 0; i < L.N; i++)
        {
            ref var q = ref L.A[i]; if (q.Men <= 0) continue; q.T += dt; q.P.X += (q.V.X + B.Wind.X * .012f) * dt; q.P.Z += (q.V.Z + B.Wind.Z * .012f) * dt; if (((B.Tick + q.Id) & 1) == 0) q.P.Y = B.WaterY(q.P.X, q.P.Z); if (!B.Due(q.Id, 10)) continue; Drift(ref q);
        }
    }
    // 每秒一次：水中失温、靠岸或被附近的船救起
    void Drift(ref Raft q)
    {
        var a = B.Ships[q.Ship]; ref var c = ref a.Men; var r = B.Rng(q.Id, Use.SeaCrew, 1 << 20); float die = (1f / 5400 + q.T / 7.2e6f) * (1 + .15f * B.Env.Waves.Hs); int k = Math.Min(q.Men, Draw(q.Men * die, ref r)); if (k > 0) { q.Men -= k; c.Sea -= k; c.Dead += k; a.Tally.Lost += k; if (q.Men <= 0) return; }
        if (B.Map.Any && B.Map.Depth(q.P.X, q.P.Z) < .8f) { c.Sea -= q.Men; c.Left += q.Men; q.Men = 0; return; }                                                        // 漂上岸了
        if (q.By < 0 && !B.Due(q.Id / 10, 3) && q.T > 30 && B.Tick % 30 > 9) return;                                       // 找船不用每秒都找
        q.V *= .9f;
        Span<int> id = stackalloc int[64]; int n = B.Near(q.P.X, q.P.Z, _rescueReach, id), take = -1; float bt = 1e9f; for (int i = 0; i < n; i++)
        {
            var o = B.Ships[id[i]]; if (!o.Alive || o.Under || o.W.Fire > .6f || o.Hands < 3 || o.Id == q.Ship && a.Gun.Leaving) continue; bool foe = B.Foe(o.Own, q.Fac); float d = MathF.Max(0, SeaM.Dist(o.P.X, o.P.Z, q.P.X, q.P.Z) - o.H.L * .35f); if (d > 90 || o.Vel.Length() > 3.5f || foe && (B.Tick - o.HurtAt < 1200 || B.Tick - o.FiredAt < 1200)) continue; float w = d + (foe ? 500 : 0); if (w < bt) { bt = w; take = o.Id; }
        }
        if (take != q.By) { if (q.By >= 0 && q.Got > 0) Say(ref q); q.By = take; q.Got = 0; } if (take < 0) return; var by = B.Ships[take]; int m = Math.Min(q.Men, 1 + (r.P(.3f) ? 1 : 0)); q.Men -= m; q.Got += m; c.Sea -= m; if (B.Foe(by.Own, q.Fac)) { c.Taken += m; c.Far += m; } else c.Left += m; by.Tally.Rescued += m; if (q.Men <= 0) Say(ref q);
        void Say(ref Raft w) => B.Say(EvT.Rescue, w.P, w.By, w.Id, -1, w.Got, fac: B.Ships[w.By].Own);
    }
}
