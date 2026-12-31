using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 挑目标、测距、估航向航速、看水柱校射、算射击诸元
public sealed partial class Gunnery
{
    static float Hyp(float a, float b) => MathF.Sqrt(a * a + b * b);
    static float Erf(float x) { float t = 1 / (1 + .3275911f * MathF.Abs(x)), y = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - .284496736f) * t + .254829592f) * t * MathF.Exp(-x * x); return x < 0 ? -y : y; }
    // 炮手和瞄具的误差（弧度，一个标准差）：老手小，挨了打、船歪着、隔着烟都大
    // 滑膛炮和弩炮没有瞄具，顺着炮身用眼睛比，误差是有瞄具的两倍。有瞄具的炮左右瞄得准，高低差一些
    static float Shake(SeaShip s, SeaGun G, float cover) => s.K.AimErr * (Crude(G) ? 2.1f : 1.2f) * s.K.N.Lay * MathF.Max(.4f, 1.45f - .55f * s.K.Skill) * (1 + .5f * M0.Clamp01(s.Men.Stress) + .3f * M0.Clamp01(s.Men.Shock)) * (1 + 1.6f * MathF.Min(.5f, MathF.Abs(s.F.List))) * (1 + 1.2f * cover);
    static bool Crude(SeaGun G) => G.Old || G.Black && !G.Rifled; static float Nod(SeaGun G) => Crude(G) ? 1 : 1.4f;                  // Nod 高低误差是左右的几倍

    // 一发打中的把握：弹着散成一团，看这团有多大比例盖在船上。falls 已经看着水柱修过几次
    float Odds(SeaShip s, SeaGun G, AmmoDef a, SeaShip t, float d, float br, int falls, float cover = 0)
    {
        if (d < 5) return .95f; B.Sys.Shots.At(a, a.V0, d, out float v, out float fall, out float tof); if (v < 1) return 0; float sin = MathF.Abs(MathF.Sin(t.Bearing(s.P.X, s.P.Z))), cos = MathF.Sqrt(MathF.Max(0, 1 - sin * sin)), wide = t.H.L * sin + t.H.B * cos, deep = t.H.B * sin + t.H.L * cos, tan = MathF.Tan(MathF.Min(1.3f, fall)), high = MathF.Max(t.H.Fb * 1.25f, t.Gun.Tall) + 1 + deep * tan;
        float sh = Shake(s, G, cover), A = Hyp(sh, G.Disp), E = Hyp(Hyp(sh * Nod(G), G.Disp), Rolls(s, 1)), k = MathF.Pow(1 - s.K.Spot * .8f, Math.Min(falls, 6)), er = Hyp(s.K.RangeErr * d * k, Blur(s, s.K.RangeErr * d, d)), sv = Hyp(Hyp(E * d, 2 * G.V0Err * d * tan), er * tan), sl = Hyp(A * d, (1 - s.K.Lead) * .35f * MathF.Abs(t.Way.V) * tof); return Erf(.5f * high / (1.414f * sv + .01f)) * Erf(.5f * wide / (1.414f * sl + .01f));
    }
    // 船在摇，击发早一点晚一点差多少弧度。瞄具越好（稳定瞄准线、指挥仪、火控计算机）差得越少
    float Rolls(SeaShip s, float k) { float w = Hyp(s.Way.RollV, s.Way.PitchV * .5f); return k * MathF.Min(.25f, 12 * s.K.AimErr) * w * s.K.N.Lay; }

    void Idle(SeaShip s) { foreach (ref var b in s.Gun.Bats.AsSpan()) { b.Tgt = -1; b.Good = false; } s.Gun.FoeN = 0; }

    // 看看四周有哪些够得着的敌船，每组炮各挑一个
    void Scan(SeaShip s)
    {
        var g = s.Gun; ref readonly var p = ref s.Plan; var sense = B.Sys.Sense; float far = MathF.Max(400, g.Far); int n = 0; var F = g.Foes; int team = B.TeamOf(s);
        for (int j = 0; j < B.Ships.Length; j++)
        {
            var o = B.Ships[j]; if (!o.Fights || B.TeamOf(o) == team || !sense.Knows(s, j, out var c) || !B.Fresh(c) || c.Sub) continue; float dx = c.X - s.P.X, dz = c.Z - s.P.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > far * 1.02f) continue; bool named = j == p.Tgt || j == p.Tgt2; if (!named && d > MathF.Max(400, s.K.OpenFire)) continue;
            float w = (named ? 9 : 1) * (o.S == SState.Prize ? .8f : 1) * MathF.Sqrt(MathF.Max(1, o.Cost)) / MathF.Max(30, d); var q = new Seen { Id = j, D = d, Br = M0.Wrap(MathF.Atan2(dx, dz) - s.P.Dir), Worth = w };
            if (n < F.Length) F[n++] = q; else { int low = 0; for (int i = 1; i < n; i++) if (F[i].Worth < F[low].Worth) low = i; if (F[low].Worth < w) F[low] = q; }
        }
        g.FoeN = n; for (int k = 0; k < g.Bats.Length; k++) Pick(s, k);
    }

    void Pick(SeaShip s, int k)
    {
        var g = s.Gun; ref var b = ref g.Bats[k]; ref readonly var p = ref s.Plan; if (b.Shell < 0 || p.Fire == FireP.Hold) { b.Tgt = -1; b.Good = false; return; } var G = B.Db.Guns[b.Gun]; var ms = s.Mounts; var a = B.Db.AmmoOf(b.Shell); int want = b.Main || p.Tgt2 < 0 ? p.Tgt : p.Tgt2, best = -1; float bv = 0, reach = b.Auto ? MathF.Min(b.Far, 3500) : b.Far * .97f, lim = p.Fire == FireP.Close ? s.K.CloseIn : s.K.OpenFire;
        int lead = g.List[b.At];
        int coupled = s.H.Mounts[lead].Mate < 0 ? g.Bats[g.Of[lead - 1]].Tgt : -1;
        for (int i = 0; i < g.FoeN; i++)
        {
            ref readonly var f = ref g.Foes[i]; if (coupled >= 0 && f.Id != coupled) continue; var t = B.Ships[f.Id]; bool named = f.Id == want; if (f.D > reach + (b.Far < Stubby ? .38f * t.H.L * MathF.Abs(MathF.Cos(t.P.Dir - s.P.Dir - f.Br)) + MathF.Max(0, b.C.X * MathF.Sin(f.Br) + b.C.Z * MathF.Cos(f.Br)) : 0) || f.D > lim && !(named && p.ByPlayer && p.Fire == FireP.Free)) continue; float half = MathF.Atan2(.35f * t.H.L * MathF.Abs(MathF.Sin(t.P.Dir - s.P.Dir - f.Br)), MathF.Max(1, f.D)); int c = 0; for (int q = b.At; q < b.At + b.N; q++) { int j = g.List[q]; ref readonly var m = ref s.H.Mounts[j]; if (ms[j].S == MState.Ok && ms[j].Left > 0 && ms[j].Duty == 0 && m.Can(f.Br, half * .7f)) c++; } if (c == 0) continue;
            float hit = Odds(s, G, a, t, f.D, f.Br, f.Id == b.Tgt ? b.Falls : 0), v = (hit + .002f) * c / b.N * MathF.Sqrt(MathF.Max(1, t.Cost)) * (named ? p.ByPlayer ? 60 : 3 : 1) * (f.Id == b.Tgt ? 1.4f : 1); if (v * 1.02f <= bv) continue;   // 功效最多 1，连这都比不过就不用细算
            float eff = b.Main && !named ? B.Sys.Shots.Effect(a, t, f.D, t.Bearing(s.P.X, s.P.Z)) : 1; v *= .02f + eff / (eff + .003f); if (v > bv) { bv = v; best = f.Id; }
        }
        if (best == b.Tgt) return; b.Tgt = best; b.Good = false; if (best >= 0) Lock(s, k, B.Ships[best]);
    }
    // 换了目标：重新测距、估航速，从头校射
    void Lock(SeaShip s, int k, SeaShip t)
    {
        ref var b = ref s.Gun.Bats[k]; var r = B.Rng(s.Id, Use.SeaAim, k); float d = s.To(t), lead = 1 - s.K.Lead; b.Since = B.Tick; b.Falls = 0; b.SeeAt = -1; b.SolvedAt = -9999; b.Er = r.Gauss() * B.Sys.Sense.RangeErr(s, t, d); b.Ed = 0; b.Kv = r.Gauss() * lead * .45f; b.Kd = r.Gauss() * lead * .5f; b.V = default; b.WaitAt = -1; b.Blocked = false;
        if (B.Sys.Sense.Knows(s, t.Id, out var c)) { b.V = Guess(b, c); if ((B.Tick - c.EyeAt) * SeaC.DT > 3 && (c.By & By.Radar) == 0) b.Er *= .4f; }           // 只听见、没看见的，误差已经在报来的位置里了
    }
    static Vector3 Guess(in Battery b, in Contact c) { var (sn, cs) = MathF.SinCos(c.Dir + b.Kd); float v = c.V * (1 + b.Kv); return new Vector3(sn * v, 0, cs * v); }

    const float Stubby = 200;                                                                       // 射程不到这么多米的（喷火管、火罐、抛石机）瞄敌船靠自己近的那一头；量的是船中间到船中间，不这样就够不着
    // 每隔一会儿重算一次诸元：目标现在在哪（自己以为的）、要抬多高、提前多少
    void Solve(SeaShip s, int k)
    {
        ref var b = ref s.Gun.Bats[k]; if (b.Tgt < 0) { b.Good = false; return; } var t = B.Ships[b.Tgt]; if (!t.Fights || !B.Foe(s, t) || !B.Sys.Sense.Knows(s, b.Tgt, out var c) || !B.Fresh(c, 4) || c.Sub) { b.Tgt = -1; b.Good = false; return; }
        var G = B.Db.Guns[b.Gun]; var from = s.A.World(b.C); float dt = MathF.Min(3, (B.Tick - Math.Max(b.SolvedAt, b.Since)) * SeaC.DT + .1f), dx = c.X - from.X, dz = c.Z - from.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); b.V += (Guess(b, c) - b.V) * MathF.Min(1, dt / (2 + 14 * (1 - s.K.Lead)));                       // 目标转弯、变速，要过一阵才看得出来
        var eye = new Vector3(from.X, MathF.Max(from.Y + 2, s.Eye.High * .8f), from.Z); b.Cover = s.K.Computer && s.Eye.RadarOn ? 0 : B.Sys.Under.Cover(eye, new Vector3(c.X, 4, c.Z), false); var r = B.Rng(s.Id, Use.SeaAim, k + 64); float err = B.Sys.Sense.RangeErr(s, t, d); b.Er = b.Er * (1 - .004f * dt) + r.Gauss() * err * .05f * MathF.Sqrt(dt);                   // 目标在动，量过的距离慢慢又不准了
        float cap = 3 * Hyp(err, Blur(s, err, d)); b.Er = Math.Clamp(b.Er, -MathF.Min(cap, .6f * d), cap); float ux = dx / d, uz = dz / d, D = d + b.Er; ref readonly var p = ref s.Plan; float y = p.Aim == AimP.Rig && t.H.Masts.Length > 0 ? .45f * t.H.Top : p.Aim == AimP.Deck ? t.H.Fb + 1 : t.Gun.AimY; b.To = new Vector3(c.X + ux * b.Er + uz * b.Ed, y, c.Z + uz * b.Er - ux * b.Ed); b.Ax = new Vector3(MathF.Sin(c.Dir), 0, MathF.Cos(c.Dir)); b.SolvedAt = B.Tick; b.Near = b.Far < Stubby ? Math.Clamp(-(dx * b.Ax.X + dz * b.Ax.Z), -.38f * t.H.L, .38f * t.H.L) : 0; if (b.Near != 0) { b.To += b.Ax * b.Near; D = MathF.Max(1, SeaM.Dist(from.X, from.Z, b.To.X, b.To.Z)); }
        if ((uint)b.Tgt < B.Ships.Length && (b.PickAt < b.Since || B.Tick - b.PickAt >= 50)) { b.PickAt = B.Tick; Shells(s, k, t, d); } b.Loaded = b.Shell; var a = B.Db.AmmoOf(b.Shell); float v0 = a.V0, top = B.Sys.Shots.Range(a, v0, s.H.Mounts[s.Gun.List[b.At]].ElMax); if (D > top * .995f) { b.Good = false; return; } if (b.Lob) { float need = B.Sys.Shots.Range(a, v0, .785f); v0 *= MathF.Min(1, MathF.Sqrt(D / need) * 1.02f); }        // 抛石机仰角差不多不动（四十度上下），改的是拉绳的人数和配重
        b.Good = B.Sys.Shots.Aim(a, v0, from, b.To, b.V, s.Vel, false, out var w, out b.Tof); if (!b.Good) return; b.V0 = v0; b.D = Hyp(b.To.X - from.X, b.To.Z - from.Z); b.Sup = MathF.Asin(Math.Clamp(w.Y / v0, -1, 1)) - MathF.Atan2(b.To.Y - from.Y, b.D); b.Side1 = M0.Wrap(MathF.Atan2(w.X, w.Z) - MathF.Atan2(b.To.X - from.X, b.To.Z - from.Z)); b.Sig = Shake(s, G, b.Cover); b.SigE = b.Sig * Nod(G); b.Blocked = Blocked(s, b, from, t);
    }

    // 看水柱：远了近了修多少。看得越清楚、手段越好，一次修掉的越多
    void Spot(SeaShip s, int k)
    {
        ref var b = ref s.Gun.Bats[k]; b.SeeAt = -1; if (b.Tgt < 0) return; var t = B.Ships[b.Tgt]; if (!B.Sys.Sense.Knows(s, b.Tgt, out var c) || !B.Fresh(c)) return; float d = MathF.Max(1, SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z)), dark = 1 - B.Env.Night * (1 - s.K.Night), q = M0.Clamp01(s.K.Spot * s.K.N.Fall * (1 - b.Cover) * dark * (.6f + .4f * s.K.Skill)); if (q < .01f) return; var r = B.Rng(s.Id, Use.SeaAim, k + 128); float err = B.Sys.Sense.RangeErr(s, t, d);
        b.Er = b.Er * (1 - q) + r.Gauss() * Blur(s, err, d) * MathF.Sqrt(q * (2 - q)); b.Ed = b.Ed * (1 - q) + r.Gauss() * d * s.K.AimErr * .3f * q; b.Kv *= 1 - .35f * q; b.Kd *= 1 - .35f * q; b.Falls++;
    }

    // 校射校到头还差多少米：水柱只看得出远了还是近了，敌我都在动，距离变化率估不准。日德兰的英德主力舰一万四千米上平均弹着点差出去四五百米（百分之三四），有了测速仪、计算机、雷达以后小下来。rest 是看得再清楚也修不掉的：高空的风、药温、两边都在躲、几座炮塔的水柱混在一起；这个数按“实战 12–16 公里主炮命中 2–5%”（rules_ww.md 13 的 C）定，算人和火控的误差，不动弹道。有弹道计算机随时重算的减半
    static float Blur(SeaShip s, float err, float d) { float miss = 1 - s.K.Spot, rest = (.06f + .09f * MathF.Min(miss, .25f)) * (s.K.Computer ? .5f : 1); return Hyp(.5f * err, MathF.Max(.17f * miss, rest) * d * MathF.Max(.4f, 1.45f - .55f * s.K.Skill)); }

    // 弹道上有没有自己人，或者已经降了旗的船
    bool Blocked(SeaShip s, in Battery b, Vector3 from, SeaShip t)
    {
        float D = b.D, dx = (b.To.X - from.X) / D, dz = (b.To.Z - from.Z) / D, tan = MathF.Tan(MathF.Max(0, b.Sup)), los = (b.To.Y - from.Y) / D; Span<int> id = stackalloc int[48]; int team = B.TeamOf(s);
        for (int part = 0; part < 2; part++)                                                         // 弹在高处飞过头顶没关系，只查头一段和末一段
        {
            float a0 = 0, a1 = D; if (D > 3000) { if (part == 0) a1 = 1500; else a0 = D - 1500; } else if (part == 1) break; float mid = (a0 + a1) * .5f; int n = B.Near(from.X + dx * mid, from.Z + dz * mid, (a1 - a0) * .5f + B.RadMax, id);
            for (int i = 0; i < n; i++)
            {
                var o = B.Ships[id[i]]; if (o == s || o == t || !o.Here || o.Under || B.TeamOf(o) != team && o.S != SState.Struck) continue; float ox = o.Q.X - from.X, oz = o.Q.Z - from.Z, x = ox * dx + oz * dz; if (x < 5 || x > D + 40) continue; float side = MathF.Abs(ox * dz - oz * dx), sin = MathF.Abs(MathF.Sin(o.Q.Dir - MathF.Atan2(dx, dz))), w = o.H.B * .5f + sin * .42f * o.H.L + 2 * b.Sig * x; if (side > w) continue; float y = from.Y + x * los + x * MathF.Max(0, 1 - x / D) * tan; if (y < MathF.Max(o.H.Fb + 2, o.H.Top * .55f) + 2 * b.Sig * x) return true;
            }
        }
        return false;
    }

    // ---- 选弹 ----
    static bool Fits(ShellP p, ShellK k) => p switch { ShellP.Solid or ShellP.Double => k is ShellK.Ball or ShellK.Bolt, ShellP.Chain => k == ShellK.Chain, ShellP.Grape => k == ShellK.Grape, ShellP.Shell => k is ShellK.Shell or ShellK.Fire, ShellP.Ap => k is ShellK.Ap or ShellK.Sap, ShellP.He => k is ShellK.He or ShellK.Shell or ShellK.Aa, _ => false };
    // 这一组下一发装什么：有命令照命令，没有就挑这个距离上打它最管用的。链弹、葡萄弹另外按门决定（Ram）
    void Shells(SeaShip s, int k, SeaShip t, float d)
    {
        ref var b = ref s.Gun.Bats[k]; var G = B.Db.Guns[b.Gun]; if (G.Shells.Length < 2) return; var p = s.Plan.Shell; float el = s.H.Mounts[s.Gun.List[b.At]].ElMax, br = t.Bearing(s.P.X, s.P.Z); short best = b.Shell;
        var rank = (false, false, 0f, -1f);
        foreach (short q in G.Shells)
        {
            var kind = Sort(q); if (kind is ShellK.Chain or ShellK.Grape) continue;
            var a = B.Db.AmmoOf(q); if (B.Sys.Shots.Range(a, a.V0, el) < d) continue;
            // Effect 至多是一整条船。都封顶时，厚板才起爆的穿甲弹可能穿过去，优先能碰炸的装药。
            // 有命令就先按命令选，沿用上一弹种的偏好只在同一档里起作用。膛内那一发仍由 Ram 在打完后才换。
            float effect = B.Sys.Shots.Effect(a, t, d, br);
            float burst = effect >= 1 && a.Fuze == 1 && a.Burst >= 0 ? B.Db.BurstOf(a.Burst).W : 0;
            var score = (Fits(p, kind), effect >= 1, burst, effect * (q == b.Shell ? 1.12f : 1));
            if (score.CompareTo(rank) > 0) { rank = score; best = q; }
        }
        b.Shell = best; b.Kg = B.Db.AmmoOf(best).M;
    }
    // 一门炮往膛里塞什么
    void Ram(SeaShip s, int i, ref Mnt m, in Battery b)
    {
        m.Twin = false; m.Rig = false; m.Ammo = b.Shell; if (!b.Port && B.Db.Guns[b.Gun].Shells.Length < 2 || b.Tgt < 0) return; var G = B.Db.Guns[b.Gun]; var t = B.Ships[b.Tgt]; ref readonly var p = ref s.Plan; float d = b.D; short chain = -1, grape = -1; foreach (short q in G.Shells) { var kind = Sort(q); if (kind == ShellK.Chain) chain = q; else if (kind == ShellK.Grape) grape = q; } var r = B.Rng(s.Id * 256 + i, Use.SeaShot, 5001); bool sails = t.W.SailK > .15f && t.H.Masts.Length > 0;
        if (p.Shell == ShellP.Double) { m.Twin = d < 350 && Sort(b.Shell) == ShellK.Ball && G.Shells.Length > 0 && !G.Old; return; } if (p.Shell == ShellP.Chain) { if (chain >= 0 && d < 700 && sails) { m.Ammo = chain; m.Rig = true; } return; } if (p.Shell == ShellP.Grape) { if (grape >= 0 && d < 500) m.Ammo = grape; return; } if (p.Shell != ShellP.Auto) return;
        float rig = !sails ? 0 : p.Aim == AimP.Rig ? .72f : p.Aim is AimP.Hull or AimP.Deck ? .08f : s.K.N.Rig * (d > 450 ? 1.15f : 1) * (d < 150 ? .5f : 1); if (r.F() < rig) { m.Rig = true; if (chain >= 0 && d < 420) m.Ammo = chain; return; }
        if (grape >= 0 && d < 260 && r.F() < (p.Aim == AimP.Deck ? .7f : d < 90 ? .3f : .06f) * MathF.Min(1, 6 / t.H.Fb)) { m.Ammo = grape; return; } if (d < 120 && G.Black && !G.Quick && Sort(b.Shell) == ShellK.Ball && G.Rifled == false) m.Twin = r.F() < .6f;
    }
}
