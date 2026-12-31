using System;
using System.Runtime.CompilerServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 开炮：炮口火光、火药烟、风压吹水面，火枪弓弩，近防炮和高射机关炮的弹流
public sealed partial class SeaFx
{
    // 一炮有多大：黑火药按弹重，32 磅炮约 1.2，几百千克的前装炮约 3；后来的炮按口径，150 毫米是 1
    static float Big(AmmoDef a, SeaGun g) => a is { Smoke: true } ? Cl(.52f * MathF.Pow(MathF.Max(.2f, a.M), .31f), .3f, 3.2f) : Cl((g?.Cal > 0 ? g.Cal : Mm(a)) / 150, .10f, 3.1f);

    // 一舷齐放：这一刻响了哪几门，快照里每门炮都记着自己是哪一步放的，火光和烟就从那几门的炮口出
    void Side(in Ev e)
    {
        int id = Ship(e.A); if (id < 0) return; var q = S.Ships[id]; var H = q.H; int tk = (int)MathF.Round(e.Time * SeaC.HZ), n = 0, want = Math.Max(1, (int)e.F); float D = Eye(S.At[id].Origin); int keep = D < 700 ? 1 : D < 2500 ? 2 : 3;
        for (int pass = 0; pass < 2 && n == 0; pass++) for (int i = 0, all = 0; i < H.Mounts.Length && n < want; i++)
            {
                ref readonly var m = ref H.Mounts[i]; ref var b = ref S.B.M[q.MO + i]; if (m.K != MountK.Port || m.Side != 0 && m.Side != e.B || b.S == MState.Gone) continue; if (pass == 0 ? b.FiredAt != tk : all++ % 3 != 0) continue; n++; var a = Am(b.Ammo); var g = m.Gun >= 0 ? S.Db.Guns[m.Gun] : null; for (int k = 0; k < Math.Max(1, (int)m.Barrels); k++) { Mouth(id, i, k, out var p, out var d); Fire(p, d, a, g, R() * .10f + k * .1f, id, n % keep == 0, D); }
            }
        // 整舷的烟贴着水面往下风滚：不等烟团出来，船边先有一道
        if (D < 5000 && _r.F() < n / 6f) { var t = S.At[id]; float z = (R() - .5f) * H.L * .7f; Smoke.Add(t * new Vector3(e.B * (H.B * .5f + 6 + 5 * R()), 1.2f, z), t.Basis * new Vector3(e.B * (5 + 5 * R()), 0, C() * 3) + S.Vel[id] * .4f, 14 + 10 * R(), 2.5f, 8 + 5 * R(), Smog.White, .34f, _t + .3f); }
    }
    void Mouth(int ship, int i, int k, out Vector3 p, out Vector3 d) { var q = S.Ships[ship]; ref var m = ref S.B.M[q.MO + i]; var t = S.At[ship]; p = t * G(q.H.Muzzle(i, m.Yaw, m.El, k)); var (sy, cy) = MathF.SinCos(m.Yaw); var (se, ce) = MathF.SinCos(m.El); d = t.Basis * new Vector3(sy * ce, se, cy * ce); }

    void Gun(in Ev e, Vector3 P)
    {
        var a = Am(e.C); int id = Ship(e.A); var g = id >= 0 && (uint)e.B < (uint)S.Ships[id].MN && S.Ships[id].H.Mounts[e.B].Gun >= 0 ? S.Db.Guns[S.Ships[id].H.Mounts[e.B].Gun] : null; var d = G(e.V); d = d.LengthSquared() > .01f ? d.Normalized() : Vector3.Up; float D = Eye(P); if (a?.Look == "jet") { Siphon(P, d, id); return; }
        if (g is { Old: true }) { if (D < 500) Smoke.Add(P, d * 3, 1.2f, .2f, 1.2f, Smog.Wood, .2f, _t); return; }
        if (g is { Auto: true } || g == null && Mm(a) < 45) { int n = Math.Min(8, (int)MathF.Max(1, e.F / 3)); float s = .55f + Mm(a) * .022f; for (int i = 0; i < n; i++) Glow(P + d * .2f, d, s, D > 1200 ? 14 : 10, _t + i * .055f); if (D < 1200 && R() < .5f) Smoke.Add(P, d * 5 + Lead(id), 1.8f + R(), .3f, 1.6f + Mm(a) * .02f, Smog.Grey, .16f, _t); return; }
        int bar = Math.Max(1, (int)e.F); for (int k = 0; k < Math.Min(bar, 4); k++) { var p = P; var q = d; if (id >= 0 && g != null && k < S.Ships[id].H.Mounts[e.B].Barrels) Mouth(id, e.B, k, out p, out q); Fire(p, q, a, g, k * (a is { Smoke: true } ? .2f : .10f) + R() * .03f, id, true, D); }
    }
    Vector3 Lead(int id) => id >= 0 ? S.Vel[id] * .6f : default;

    // 一管炮。at 晚几秒响；main 这一门画不画大团的烟（远处一排炮挑几门画就够密了）；D 离镜头多远
    void Fire(Vector3 p, Vector3 d, AmmoDef a, SeaGun g, float at, int id, bool main, float D)
    {
        float w = Big(a, g), t = _t + at; bool black = a is { Smoke: true }; var v0 = Lead(id); var side = d.Cross(Vector3.Up).Normalized(); int era = id >= 0 ? S.Ships[id].K.EraI : 15; if (D > 30000) return; Quake(p, .16f * w, 90 + 90 * w); float fl = MathF.Max(3.6f * w, D * .0016f); if (!black) w = MathF.Max(w, .25f);
        if (black)
        {
            Tongue(p, d, 3.3f * w, D > 800 ? 26 : 19, t, D); if (D < 420) for (int i = 0; i < Few(4); i++) Smoke.Add(p + d, d * (20 + 30 * R()) + Rv(9), .5f + .7f * R(), .03f, .02f, Smog.Spark, .9f, t);
            if (D < 750)
            {
                // 先是一股直冲出去的急烟，前头撞着空气翻成一团；根上的慢，留在炮口附近
                for (int i = 0, n = Few(6); i < n; i++) { float u = (i + R()) / n; Smoke.Add(p + d * (.3f + 1.4f * u * w), d * (9 + 40 * u) * MathF.Sqrt(w) + side * C() * (2 + 7 * u) * w + new Vector3(0, C() * 4 * u, 0) + v0, 3.5f + 3 * R(), (.75f + .85f * u) * w, (3.4f + 2.2f * u) * w, Smog.White, .70f, t); }
                for (int i = 0, n = Few(3); i < n; i++) Smoke.Add(p + d * (2 + 6 * R()) * w, d * (5 + 13 * R()) * w + side * C() * 6 * w + new Vector3(0, .6f + 2 * R(), 0) + v0, 22 + 24 * R(), (1.7f + .9f * R()) * w, (7.0f + 5.0f * R()) * w, Smog.White, .56f, t + .04f);
                if (p.Y < 9 * w && R() < .5f) Smoke.Add(new Vector3(p.X, .8f, p.Z) + d * (4 + 5 * R()) * w, d * (9 + 6 * R()) * w * .6f + v0, 9 + 7 * R(), 1.2f * w, 6.0f * w, Smog.White, .40f, t + .1f);
            }
            else if (main) for (int i = 0, n = D < 2500 ? 2 : 1; i < n; i++) Smoke.Add(p + d * (3 + 4 * R()) * w, d * (8 + 9 * R()) * w + side * C() * 5 * w + new Vector3(0, 1.4f * R(), 0) + v0, 15 + 10 * R(), 2.2f * w, (6.5f + 3 * R()) * w * (D > 2500 ? 1.4f : 1), Smog.White, .62f, t);
            if (p.Y < 5 + 3 * w && D < 1500 && R() < .35f) Sweep(p, d, w * .75f, t, .4f);
            return;
        }
        // 无烟火药：火大烟少。大口径的火是一整团橙黄的火球，裹着黄褐色的烟，两三秒就散薄了
        float haze = era <= 12 ? .9f : era == 13 ? .62f : era == 14 ? .46f : era == 15 ? .40f : .26f; Glow(p + d * .35f * w, d, fl, D > 1500 ? 34 : 26, t, life: w > 1 ? .15f : .09f); Glow(p + d * 1.6f * w, d, fl * .75f, 22, t + .02f, life: w > 1 ? .17f : .09f);
        if (w > .6f && D < 14000) { int n = D < 3000 ? 2 + (int)(1.4f * w) : 1; for (int i = 0; i < n; i++) { float u = (i + .5f) / n; Smoke.Add(p + d * (1 + 3.4f * u) * w, d * (26 - 9 * u) * w + Rv(9 * w) + v0, .28f + .10f * w + .16f * R(), (1.2f + .8f * u) * w, (3.0f + 2.2f * u) * w * (D > 3000 ? 1.5f : 1), Smog.Ball, 1, t); } }
        if (D < 9000) for (int i = 0, n = D < 1500 ? Few(4 + 2.6f * w) : 2; i < n; i++) { float u = (i + R()) / n; Smoke.Add(p + d * (1 + 3 * u) * w, d * (8 + 26 * u) * MathF.Sqrt(w) + side * C() * 11 * w + new Vector3(0, 1 + 3 * R(), 0) + v0, (4 + 5 * R()) * (.7f + .3f * w), (1.0f + .8f * u) * w, (4.4f + 3.8f * u) * w * (D > 1500 ? 1.3f : 1), R() < (era < 14 ? .7f : .4f) ? Smog.Brown : Smog.Grey, haze * (.8f + .4f * R()), t + .05f + .08f * R()); }
        if (D < 700 && w > .5f) for (int i = 0, n = Few(5 * w); i < n; i++) Smoke.Add(p + d * w, d * (30 + 50 * R()) + Rv(16), .35f + .5f * R(), .05f, .04f, Smog.Spark, .8f, t);
        if (w > .75f && p.Y < 7 + 7 * w) Sweep(p, d, w, t, .75f);
    }
    // 火舌：白天灯光压得住，一舷几十门只让几门真的照亮船舷，其余只画火；夜里每一门都照
    void Tongue(Vector3 p, Vector3 d, float s, float I, float t, float D)
    {
        if (S.Night > .4f || R() < .16f) { Glow(p + d * MathF.Max(.15f * s, 2.2f), d, MathF.Max(s, D * .0016f), I * .7f, t); if (D < 2600) Glow(p + d * .55f * s, d, .66f * s, I * .8f, t + .03f); return; } float q = MathF.Min(1.79f, MathF.Max(s * .6f, D * .0016f)); for (int i = 0, n = D < 1500 ? 3 : 1; i < n; i++) Glow(p + d * (.10f + .30f * i) * s, d, q, I * (1 - .15f * i), t + .012f * i, life: .10f); if (D >= 1500) Lamps.Spot(p + d, D * .0009f, 7, Gold, t, .10f);
    }
    // 炮口的风压把水面吹白一片，掀起一层贴着水的水雾
    void Sweep(Vector3 p, Vector3 d, float w, float t, float a)
    {
        var f = new Vector3(d.X, 0, d.Z).Normalized(); float dir = MathF.Atan2(f.X, f.Z), y = p.Y / MathF.Max(1, w), D = Eye(p); if (D > 5000 || y > 14) return; a *= Cl(1.35f - y * .08f, .2f, 1); var c = p + f * (4.5f + y * .4f) * w; Foam.Add(Foam.Blast, c.X, c.Z, dir, 2.5f * w, 12 * w, 2 * w, 7.5f * w, 1.7f + .4f * w, a, t + .03f);
        if (D < 1600) for (int i = 0, n = Few(1.5f * w + 1); i < n; i++) Smoke.Add(new Vector3(c.X, .5f + .5f * w, c.Z) + f * (C() * 6 * w) + f.Cross(Vector3.Up) * C() * 6 * w, f * (9 + 12 * R()) * MathF.Sqrt(w) + f.Cross(Vector3.Up) * C() * 9, 2.4f + 2.2f * R(), .8f * w, (2.6f + 1.4f * R()) * w, Smog.Mist, .34f * a, t + .08f);
    }

    // 火枪、步枪、弓弩：一排人站在舷边
    void Small(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (id < 0) return; float D = Eye(P); if (D > 4000) return; var q = S.Ships[id]; var H = q.H; var t = S.At[id]; var a = Am(e.C); var d = G(e.V).Normalized(); int n = (int)MathF.Max(1, e.F); bool gun = e.T == EvT.Volley, black = a is { Smoke: true }; int m = Math.Min(n, Few(gun ? D < 400 ? 26 : D < 1200 ? 10 : 4 : D < 500 ? 46 : D < 1500 ? 16 : 0)); float yy = P.Y;
        for (int i = 0; i < m; i++)
        {
            float z = ((i + R()) / m - .5f) * H.L * .72f; var l = new Vector3(e.B * (H.HalfAt(z, H.Fb) - .3f), H.DeckY(z) + 1.45f, z); var p = t * l; float at = R() * (gun ? 1.6f : 1.2f); if (!gun) { Loose(p, d, a, at); continue; } Glow(p + d * .7f, d, MathF.Max(.5f, D * .0009f), D > 300 ? 12 : 8, _t + at); if (!black) continue; if (D < 900) Smoke.Add(p + d * .8f, d * (4 + 3 * R()) + S.Vel[id] * .5f, 2.4f + 1.8f * R(), .15f, 1.1f, Smog.White, .42f, _t + at); if (i % 3 == 0) Smoke.Add(p + d * 1.6f, d * (2 + 2 * R()) + S.Vel[id] * .5f, 6 + 5 * R(), .5f, 3.0f, Smog.White, .34f, _t + at + .1f);
        }
    }
    struct Shaft { public Vector3 P, V; public float T, Life; } readonly Shaft[] _sf = new Shaft[1200]; int _sfh;
    void Loose(Vector3 p, Vector3 d, AmmoDef a, float at) { float v = a?.V0 > 1 ? a.V0 : 52; ref var f = ref _sf[_sfh]; _sfh = (_sfh + 1) % _sf.Length; f = new Shaft { P = p, V = (d + Rv(.07f)).Normalized() * v * (.94f + .1f * R()), T = _bt + at, Life = 9 }; }

    // 火油喷筒：一条火龙扫过去，落在水上还烧
    void Siphon(Vector3 p, Vector3 d, int id)
    {
        var v0 = Lead(id); for (int i = 0, n = Few(54); i < n; i++) { float u = i / (float)n; Smoke.Add(p + d * (.5f + 2 * R()), (d + Rv(.07f)) * (18 + 8 * R()) + new Vector3(0, 2.2f, 0) + v0, .8f + .7f * R(), .45f, 2.1f + 1.2f * R(), Smog.Flame, 1, _t + u * 1.6f); if (i % 5 == 0) Smoke.Add(p + d * (6 + 8 * R()), d * 9 + new Vector3(0, 3.5f, 0) + v0, 7 + 6 * R(), .8f, 4.5f, Smog.Black, .5f, _t + u * 1.6f + .5f); }
        var c = p + d * 16; Lamp(910000 + id, p + d * 8, 6, 70, new Vector3(1, .55f, .22f), _t); for (int i = 0; i < Few(9); i++) Smoke.Add(new Vector3(c.X + C() * 14, .3f, c.Z + C() * 14), new Vector3(0, 1.4f, 0), 1.6f + 2.4f * R(), .5f, 1.3f, Smog.Flame, .9f, _t + 1 + 2.5f * R());
    }

    // ---- 弹流：近防炮和小高炮一阵一条事件，这里照着射速一发一发排出去；隔几发一颗曳光 ----
    struct Zip { public Vector3 P, V; public float T, Gap, Life, W, I; public int N; public Vector3 C; }
    readonly Zip[] _zip = new Zip[768]; int _zh; static readonly Vector3 Red = new(1, .42f, .16f), Green = new(.45f, 1, .40f), Gold = new(1, .74f, .34f);
    void Ciws(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); var a = Am(e.C); if (a == null) return; float D = Eye(P); if (D > 14000) return; var d = G(e.V).Normalized(); var g = id >= 0 && (uint)e.B < (uint)S.Ships[id].MN && S.Ships[id].H.Mounts[e.B].Gun >= 0 ? S.Db.Guns[S.Ships[id].H.Mounts[e.B].Gun] : null; int bar = id >= 0 && (uint)e.B < (uint)S.Ships[id].MN ? Math.Max(1, (int)S.Ships[id].H.Mounts[e.B].Barrels) : 1; float rate = MathF.Max(2, (g?.Rpm ?? 400) / 60 * bar), dur = Cl(e.F / rate, .25f, 2.6f), cal = Mm(a); int n = (int)Cl(e.F / 2, 2, D < 4000 ? 22 : 6); bool red = id < 0 || S.Ships[id].K.N.Nat is not ("xr" or "xc" or "vr" or "vc" or "zr" or "zc" or "ur" or "uc"); var c = cal > 34 ? Gold : red ? Red : Green;
        // 每一颗曳光有自己的一点偏差，不是一根直线
        for (int i = 0; i < n; i++) { ref var z = ref _zip[_zh]; _zh = (_zh + 1) % _zip.Length; z = new Zip { P = P, V = (d + Rv(.012f + 2.5f / MathF.Max(200, e.G))) * MathF.Max(400, a.V0), T = _bt + dur * i / n + R() * .03f, N = 1, Life = Cl(e.G * 1.25f / MathF.Max(400, a.V0) * 1.35f, .4f, 3.2f), W = Cl(cal * .0035f, .05f, .16f), I = 7 + cal * .08f, C = c }; }
        for (int i = 0, m = Math.Min(14, (int)(dur / .05f) + 1); i < m; i++) { Vector3 p = P, q = d; if (id >= 0 && g != null) { Mouth(id, e.B, i % bar, out p, out _); } Glow(p, q, Cl(.95f + cal * .022f, 1.1f, 2.2f), D > 1500 ? 16 : 11, _t + i * .05f / MathF.Max(1, SeaStage.Pace(1))); } if (D < 1500 && R() < .6f) Smoke.Add(P, d * 4 + new Vector3(0, .6f, 0) + Lead(id), 2.6f + 1.4f * R(), .4f, 2.2f, Smog.Grey, .15f, _t);
    }
    [MethodImpl(Warm.FAST)]
    void Zips()
    {
        for (int i = 0; i < _zip.Length; i++)
        {
            ref var z = ref _zip[i]; if (z.N == 0) continue; float t = _bt - z.T; if (t > z.Life) { z.N = 0; continue; } if (t < 0) continue; const float k = .32f; float e = (1 - MathF.Exp(-k * t)) / k; var p = z.P + z.V * e + new Vector3(0, -4.9f * t * t, 0); if (p.Y < 0) { if (R() < .35f && Eye(p) < 2500) Drop(new Vector3(p.X, 0, p.Z), 1.4f, .25f); z.N = 0; continue; }
            var v = z.V * MathF.Exp(-k * t) - new Vector3(0, 9.8f * t, 0); float l = Cl(v.Length() * .020f, 3, 22) * Cl(t * 40, .1f, 1); if (S.Sees(p, l)) Lamps.Streak(p, -v.Normalized() * l, z.W, z.I * (1 - .5f * t / z.Life), z.C);
        }
    }
}
