using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 持续的东西：着火的房屋、车、飞机、地面，照明弹，炊烟营火，行军、马蹄、车辆、旋翼扬起的尘
public sealed partial class FxPart
{
    struct Hot { public Vector3 P; public bool Fire; public int House, Src; public float Next, Q; }
    struct Gf { public Vector3 P; public float R, End, T0; }                       // 地上的火
    struct Fla { public Vector3 P, V; public float T0, Life; public int Id; }      // 照明弹
    Gf[] _gf = new Gf[160]; int _ng; readonly Fla[] _fla = new Fla[16]; int _nf, _fid; readonly int[] _near = new int[40]; int _nn; float _hearT; float[] _pt = []; Vector3[] _pp = []; float _budget;

    void LoadFires(Stage s)
    {
        // 烟囱口、营火的准确位置由房屋部件给。没有房屋部件时估计：欧洲式房子六成有烟囱，其他三分之一从屋脊冒炊烟
        _src = s.Part<HousePart>()?.Smokes; if (_src != null) for (int i = 0; i < _src.Length; i++) _hearth.Add(new Hot { P = _src[i].P, Fire = _src[i].Camp, House = -1, Src = i + 1 }); else if (_hearth.Count == 0) for (int i = 0; i < s.Land.Houses.Length; i++) { var h = s.Land.Houses[i]; if (h.Ruined || h.Hard || h.Cored || h.K is not null and not ("h" or "house" or "farm") || h.W * h.D > 260) continue; bool eu = h.St is "eur" or "eng" or "ger" or "slav" or "usa" or "med" or "gre" or "falk"; if (eu ? (i * 37 % 100) > 55 : (i * 53 % 100) > 33) continue; float rh = h.D * .5f * h.Pr; h.World(eu ? h.W * (i % 2 == 0 ? .22f : -.22f) : 0, 0, out float x, out float z); _hearth.Add(new Hot { P = new Vector3(x, h.By + h.H + rh + (eu ? 1.1f : .1f), z), House = i }); }
        if (s.Setup.Night) Camps(s);
        for (int i = 0; i < _hearth.Count; i++) { var q = _hearth[i]; q.Q = q.Src > 0 ? _src[q.Src - 1].Q : .7f + R() * .6f; q.Next = R() * 2; _hearth[i] = q; } _hearT = 0; _nn = 0; _ng = 0; _nf = 0; _ext.Clear();
    }

    // 没有预置营火的帐篷群，在帐外的空地生一堆小火。只发光、冒烟，不点燃地物。
    void Camps(Stage s)
    {
        for (int i = 0; i < s.Land.Houses.Length; i++)
        {
            var h = s.Land.Houses[i]; if (h.K is not ("tent" or "tentb") || h.Ruined) continue;
            bool lit = false; foreach (var q in _hearth) if (q.Fire && M0.Hyp(h.X - q.P.X, h.Z - q.P.Z) < 42) { lit = true; break; }
            if (lit) continue;
            for (int j = 0; j < 4; j++)
            {
                int side = (j & 1) == 0 ? 1 : -1; h.World(j < 2 ? 0 : side * (h.W / 2 + 3), j < 2 ? side * (h.D / 2 + 3) : 0, out float x, out float z);
                if (s.Ground.InBox(x, z, 1) >= 0 || s.Ground.At(x, z) is 3 or 4 or 7 || s.Ground.Deep(x, z) > .4f) continue;
                Hearth(new Vector3(x, s.Ground.Y(x, z) + .04f, z), true, i); break;
            }
        }
    }

    // 一处火：flame 每秒几朵、烟、火星、光。box 非零时在这个范围里取点
    void FireAt(int key, Vector3 p, float r, float k, Vector3 box, int house = -1)
    {
        if (_g <= 0 || k <= 0) return; float D = Eye(p); if (D > 2200) return; float lod = D > 900 ? .35f : D > 450 ? .6f : 1, S = Math.Clamp(r / 4.2f, .45f, 2.6f), big = lod < 1 ? 1.35f : 1; bool see = _s.Sees(p, r + 12);
        float nf = _g * k * (12 + r * 5.5f) * (house >= 0 && k > .6f ? 1.7f : 1) * lod * (see ? 1 : .15f); for (; nf > R(); nf--) { var c = Pick(p, r, box, house, k, out var o); float s = (.55f + R() * .85f) * (.65f + .5f * k) * big * MathF.Max(.8f, MathF.Sqrt(S)); Smoke.Add(c + Rv(.4f), o * (.4f + R()) + new Vector3(C() * .4f, (1.5f + R() * 1.8f) * MathF.Sqrt(S), C() * .4f), .5f + R() * .55f, .45f * s, 1.35f * s, Puffs.Flame, .88f, _t); }
        float ns = _g * (1.3f + 3.4f * k) * S * lod; for (; ns > R(); ns--) { var c = Pick(p, r, box, house, k, out _); float q = Thin(); if (q > 0) Smoke.Add(c + new Vector3(0, .9f, 0), new Vector3(C() * .7f, 2.4f + R() * 2.2f + k, C() * .7f), 12 + R() * 12, .8f * S * big, (3.6f + R() * 1.8f) * S * big * q, R() < .35f + .45f * k ? Puffs.Black : Puffs.Grey, .34f + .26f * k, _t); }
        if (D < 420) { float ne = _g * k * (3 + r) * 1.1f; for (; ne > R(); ne--) { var c = Pick(p, r, box, house, k, out _); Smoke.Add(c, new Vector3(C() * 2, 2.2f + R() * 3.4f, C() * 2), 2 + R() * 3.4f, .018f, .016f, Puffs.Ember, .9f, _t); } }
        Lamps.Hold(key, p + new Vector3(0, r * .45f + 1.2f, 0), (1.3f + 2.6f * k) * MathF.Sqrt(S), 11 + r * 5.5f, new Vector3(1, .47f, .16f), _t);
    }
    // 房屋：窗门里先冒火，再烧上屋顶；屋顶没了从墙圈里往上冒
    Vector3 Pick(Vector3 p, float r, Vector3 box, int house, float k, out Vector3 dir)
    {
        dir = default; if (house < 0) { if (box != Vector3.Zero) return p + new Vector3(C() * box.X, R() * box.Y, C() * box.Z); float a = R() * 6.28f, q = MathF.Sqrt(R()) * r; float x = p.X + MathF.Cos(a) * q, z = p.Z + MathF.Sin(a) * q; return new Vector3(x, p.Y + .1f, z); }
        var h = _s.Land.Houses[house]; var b = _s.Ground.Houses[house]; float f = b?.Fire ?? k; bool open = b == null || !b.RoofGone && !b.Razed; float px, pz;
        if (b is { Razed: true }) { h.World(C() * h.W * .9f, C() * h.D * .9f, out px, out pz); return new Vector3(px, _s.Ground.Bare(px, pz) + .5f, pz); }
        if (open && h.Ops.Length > 0 && R() < (f < .5f ? .75f : .35f)) { var o = h.Ops[_r.I(h.Ops.Length)]; float L = HouseHurt.Len(h, o.Side), u = o.U + C() * o.W, nx = o.Side == 1 ? 1 : o.Side == 3 ? -1 : 0, nz = o.Side == 0 ? 1 : o.Side == 2 ? -1 : 0; float lx = o.Side switch { 0 => u, 2 => -u, _ => nx * h.W / 2 }, lz = o.Side switch { 1 => -u, 3 => u, _ => nz * h.D / 2 }; h.World(lx + nx * .15f, lz + nz * .15f, out px, out pz); dir = new Vector3(h.C * nx + h.S * nz, 0, -h.S * nx + h.C * nz); return new Vector3(px, h.By + o.Y + o.H * (.4f + .5f * R()), pz); }
        float ax = C() * h.W * .92f, az = C() * h.D * .92f, y = h.H; if (open) y += (1 - MathF.Abs(az) / (h.D * .5f)) * h.D * .5f * h.Pr; else y = R() * h.H * .8f; h.World(ax, az, out px, out pz); return new Vector3(px, h.By + y, pz);
    }

    void Fires(Stage s)
    {
        float t = _t; bool Mine(int key) => !_ext.TryGetValue(key, out float q) || t - q > .5f; var H = s.Ground.Houses;
        for (int i = 0; i < H.Length; i++) { var b = H[i]; if (b == null || b.Fire <= 0 || b.Fire >= 1.9f || !Mine(i)) continue; var h = s.Land.Houses[i]; float f = b.Fire, k = f < .1f ? .25f : f < .35f ? .7f : f < 1.05f ? 1 : MathF.Max(.08f, (1.9f - f) / .9f); FireAt(i, new Vector3(h.X, h.By + h.H * .6f, h.Z), MathF.Sqrt(h.W * h.D) * .55f, k, default, i); }
        for (int i = 0; i < s.Ground.Forts.Length; i++) { var f = s.Ground.Forts[i]; if (f is { Fire: > 0 and < 1.9f } && Mine(290000 + i)) FireAt(290000 + i, new Vector3(f.F.X, f.F.Y + .5f, f.F.Z), 4, MathF.Min(1, f.Fire), default); }
        var V = s.B.Vehs; for (int i = 0; i < V.Count; i++)
        {
            var v = V[i]; if (!v.Burning && !(v.Dead && t - v.DeadT < 90) || !s.Shown(v.Un) && !v.Dead) continue; int key = 100000 + v.Un; if (!Mine(key)) continue; float hg = s.Db.Veh.TryGetValue(v.Key ?? "", out var d) ? d.Hgt : 2.3f, L = d?.Len ?? 6; var p = new Vector3(v.X, v.Y + hg * .72f, v.Z); float age = v.Dead ? t - v.DeadT : t - v.FireT; if (age < 0) continue;
            if (v.Burning) FireAt(key, p, MathF.Min(2.6f, L * .33f), Math.Clamp(age / 2.2f + .2f, 0, 1) * (v.Dead ? Math.Clamp(1.4f - age / 90, .25f, 1) : .8f), new Vector3(1.6f, .5f, L * .5f)); else if (R() < _g * 2.2f * (1 - age / 90)) Smoke.Add(p + Rv(.8f), new Vector3(C() * .6f, 1.6f + R(), C() * .6f), 6 + R() * 5, .4f, 2.4f, Puffs.Grey, .34f, t);
        }
        for (int i = 0; i < _ng; i++) { ref var g = ref _gf[i]; if (t > g.End) { _gf[i--] = _gf[--_ng]; continue; } FireAt(310000 + i, g.P, g.R, Math.Clamp((g.End - t) / 2, 0, 1) * Math.Clamp((t - g.T0) * 2 + .3f, 0, 1), default); }
        for (int i = 0; i < _nf; i++) { ref var f = ref _fla[i]; float a = t - f.T0; if (a < 0) continue; if (a > f.Life) { _fla[i--] = _fla[--_nf]; continue; } FlareStep(ref f, a); }
        Hearths(s);
    }
    HousePart.Smoke[] _src; bool _warm;
    // 房屋部件这一帧扬起来的灰、烟
    void FromHouse(Stage s) { if (s.Part<HousePart>() is not { } h) return; foreach (ref readonly var q in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(h.Puffs)) if (Eye(q.P) < 1600) Smoke.Add(q.P, q.V, q.Life, q.S0, q.S1, q.K switch { 3 => Puffs.Dust, 4 => Puffs.Black, 7 => Puffs.Flame, _ => Puffs.White }, q.A, _t, q.C); }
    // 画面打开以前的事里还没完的：地上的火、照明弹、插着的箭
    void Recall(Stage s)
    {
        float T = _t; foreach (var e in s.Past)
        {
            float a = T - e.Time; if (a > 180) continue; var P = Stage.G(e.P); var V = Stage.G(e.V); _t = e.Time; switch (e.T)
            {
                case EvT.Fire: { float dur = e.G > 0 ? e.G : 12; if (V.LengthSquared() > 4) { P += V; P.Y = s.Ground.Y(P.X, P.Z); dur = MathF.Max(dur, 1.5f); } if (a < dur) Alight(P, e.F > 0 ? e.F : 1.5f, dur); break; }
                case EvT.Flare: Flare(P, V, e.F); break;
                case EvT.Impact: Stick(P, V, Ammo(e.C), -1); break;
                case EvT.HitMan: if (a < 120 && Ammo(e.C) is { Sticks: true } am && (uint)e.B < (uint)s.B.X.Length) Stick(s.Man(e.B) + new Vector3(C() * .3f, .7f + .7f * R(), C() * .3f), V, am, e.B); break;
            }
        }
        _t = T;
    }
    // 头一帧：把前半分钟该冒的烟、扬的尘补出来，硝烟、烟柱、炊烟一打开就在天上。粒子的位置只由出生时间算，所以按当时的时间放进去就行
    void Warm(Stage s)
    {
        float T = _t, last = T - 40; _past = true; foreach (var e in s.Fresh) { _t = e.Time; _bl *= MathF.Exp(-(_t - last) / 6); last = _t; On(e); } _past = false;
        const float st = .2f; for (float t = T - 22; t < T - .5f * st; t += st) { _t = t; _g = st; Fires(s); } _t = T; _g = st; Fires(s); _g = Shake = 0; // 最后一遍正好在 T：灯和火苗停着也亮
    }
    // V 是喷射器喷出去的那一股，un 哪个队喷的
    void GroundFire(Vector3 p, float r, float dur, Vector3 V, int un = -1)
    {
        if (V.LengthSquared() > 4) { var to = p + V; int man = _past || _tp == null ? -1 : _tp.Flamer(un, p); if (!Held(man, p, V.Normalized(), out var g, out _, out _)) man = -1; var w = to - g; Jet(g, w.Normalized(), w.Length() > 8 ? MathF.Min(w.Length(), 60) : r, man); p = to; p.Y = _s.Ground.Y(p.X, p.Z); dur = MathF.Max(dur, 1.5f); } Alight(p, r, dur);
    }
    void Alight(Vector3 p, float r, float dur)
    {
        for (int i = 0; i < _ng; i++) { ref var g = ref _gf[i]; if (g.P.DistanceTo(p) < MathF.Max(1, (g.R + r) * .55f)) { g.End = MathF.Max(g.End, _t + dur); g.R = MathF.Max(g.R, r); return; } }
        if (_ng == _gf.Length) _gf[0] = _gf[--_ng]; _gf[_ng++] = new Gf { P = p, R = Math.Clamp(r, .3f, 14), T0 = _t, End = _t + dur };
    }
    void OutFire(Vector3 p, float r) { for (int i = 0; i < _ng; i++) if (_gf[i].P.DistanceTo(p) < r + _gf[i].R) _gf[i].End = MathF.Min(_gf[i].End, _t + .6f); }

    // 照明弹：先蹿上去，再张开小伞慢慢落，亮着，拖一缕被自己照亮的烟
    void Flare(Vector3 p, Vector3 V, float life) { if (_nf == _fla.Length) _fla[0] = _fla[--_nf]; _fla[_nf++] = new Fla { P = p, V = V, T0 = _t, Life = life > 3 ? life : 24, Id = _fid++ & 1023 }; }
    void FlareStep(ref Fla f, float a)
    {
        float up = f.V.Y > 3 ? 2.2f : 0; Vector3 p; if (a < up) { float k = a / up; p = f.P + new Vector3(f.V.X, 0, f.V.Z) * k * up * .3f + new Vector3(0, 75 * (1 - (1 - k) * (1 - k)), 0); Lamps.Dot(p, .5f, 7, new Vector3(1, .7f, .4f)); if (R() < _g * 30) Smoke.Add(p, default, 1.4f + R(), .15f, .8f, Puffs.White, .12f, _t); return; }
        float b = a - up, i = MathF.Min(1, MathF.Min(b * 2, (f.Life - a) * .6f)); p = f.P + new Vector3(f.V.X, 0, f.V.Z) * up * .3f + new Vector3(Env.Wind.X * b * .5f, (up > 0 ? 75 : 0) - b * 2.6f + MathF.Sin(b * 1.7f + f.Id) * .3f, Env.Wind.Z * b * .5f); p.Y = MathF.Max(p.Y, _s.Ground.Y(p.X, p.Z) + 1); Lamps.Hold(600000 + f.Id, p, 2.4f * i * (.9f + .1f * R()), 330, new Vector3(1, .95f, .86f), _t, false); Lamps.Dot(p, 1.5f, 18 * i, new Vector3(1, .95f, .86f)); if (R() < _g * 7) Smoke.Add(p + new Vector3(0, .8f, 0), new Vector3(0, .8f, 0), 4 + R() * 3, .3f, 2.6f, Puffs.White, .10f, _t);
    }

    // 炊烟和营火：只给近处的若干处，每秒重排一次远近
    void Hearths(Stage s)
    {
        if (_g <= 0 || _hearth.Count == 0) return; _hearT -= _g; int cap = Lv(8, 16, 26, 36);
        if (_hearT < 0) { _hearT = 1; _nn = 0; Span<float> D = stackalloc float[40]; for (int i = 0; i < _hearth.Count; i++) { var h = _hearth[i]; if (h.Src > 0 && !_src[h.Src - 1].On || h.House >= 0 && s.Ground.Houses[h.House] is { } b && (b.Fire > 0 || b.RoofGone || b.Razed || b.Roof < .5f)) continue; float d = Eye(h.P); if (d > 1500) continue; int j = _nn; while (j > 0 && D[j - 1] > d) j--; if (j >= cap) continue; for (int k = Math.Min(_nn, cap - 1); k > j; k--) { D[k] = D[k - 1]; _near[k] = _near[k - 1]; } D[j] = d; _near[j] = i; if (_nn < cap) _nn++; } }
        for (int j = 0; j < _nn; j++)
        {
            int i = _near[j]; var h = _hearth[i]; h.Next -= _g; if (h.Next > 0) { _hearth[i] = h; continue; } float d = Eye(h.P);
            if (h.Fire) { h.Next = .13f + R() * .10f; if (d < 300) Smoke.Add(h.P + new Vector3(C() * .35f, .02f, C() * .35f), new Vector3(C() * .15f, .9f + R() * .6f, C() * .15f), .55f + R() * .35f, .16f, .34f, Puffs.Flame, .85f, _t); if (R() < .28f) Smoke.Add(h.P + new Vector3(C() * .2f, .6f, C() * .2f), new Vector3(C() * .2f, 1 + R() * .5f, C() * .2f), 8 + R() * 5, .22f, 1.5f + R() * .8f, Puffs.Grey, .17f, _t); if (Env.SunC.X < 1.4f && d < 400) Lamps.Hold(500000 + i, h.P + new Vector3(0, .8f, 0), 1.5f, 13, new Vector3(1, .47f, .16f), _t); }
            else { h.Next = (.42f + R() * .35f) / h.Q * (d > 400 ? 1.7f : 1); Smoke.Add(h.P + new Vector3(C() * .15f, 0, C() * .15f), new Vector3(C() * .15f, 1.25f + R() * .7f, C() * .15f), 9 + R() * 6, .20f, 1.7f + R() * .9f, R() < .75f ? Puffs.White : Puffs.Grey, .15f * h.Q * (d > 400 ? 1.5f : 1), _t); }
            _hearth[i] = h;
        }
    }

    // 脚下、马蹄下、车后、旋翼下的尘。按人数抽样，总量封顶
    void Tread(Stage s)
    {
        if (_g <= 0) return; var B = s.B; var A = s.A; float t = _t, dry = Env.Dry; _budget = MathF.Min(_budget + _g * 520 * Lv(.4f, .7f, 1, 1.4f), 90);
        for (int u = 0; u < B.U.Length; u++)
        {
            ref var q = ref B.U[u]; if (q.N <= 0 || q.Veh >= 0 || q.AirN > 0 || q.State is UState.Gone || q.Speed < .5f) continue; var U = s.Units[u]; var c = new Vector3(q.X, 0, q.Z); c.Y = s.Ground.Bare(q.X, q.Z); float d = Eye(c); if (d > 1500 || !s.Sees(c, MathF.Max(q.Hw, q.Hd) + 12) || !s.Shown(u)) continue; bool cav = U.Cls == Cls.Cav || U.Horse; float rate = (cav && q.Speed > 3.5f ? .10f + .9f * dry : .02f + .13f * dry) * MathF.Min(1.6f, q.Speed / (cav ? 6 : 1.8f)) * q.N, k = d > 500 ? .30f : d > 220 ? .55f : 1, big = 1 / MathF.Sqrt(k); if (U.Big == BigK.Elephant) { rate *= 3; big *= 1.6f; }
            float n = MathF.Min(rate * k * _g, 40); for (; n > R(); n--)
            {
                if (_budget < 1) break; int i = U.O + _r.I(U.N0); if (B.Alive[i] == 0 || B.St[i] == Do.Off || B.Mnt[i] == Mount.Riding || B.V[i] < .7f) continue; _budget--; var p = s.Man(i); float a = s.ManDir(i), v = B.V[i]; byte at = s.Ground.At(p.X, p.Z); var w = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)); if (at is 3 or 4 or 5) { Wade(p, w * v, cav ? 1.5f : .7f); continue; } if (at == 13 && R() < .8f) { Wade(p, w * v, .5f); continue; }
                float z = cav ? 2.1f * big : .85f * big; Smoke.Add(p.X + C() * .5f, p.Y + .15f, p.Z + C() * .5f, w.X * v * .22f + C(), .30f + R() * .3f, w.Z * v * .22f + C(), 2.2f + R() * 2.6f, .22f * z, z * (.9f + .5f * R()), Puffs.Dust, (.08f + .24f * dry) * (at == 6 ? 1.25f : 1) * (cav ? .62f : 1), t);
                if (cav && d < 130 && R() < .35f) for (int j = 0; j < 2; j++) Smoke.Add(p.X + C() * .4f, p.Y + .1f, p.Z + C() * .4f, C() * 2 - w.X, 1.2f + R() * 2, C() * 2 - w.Z, .5f + R() * .3f, .03f, .07f, Puffs.Clod, .9f, t);
            }
        }
        for (int i = 0; i < B.Vehs.Count; i++)
        {
            var v = B.Vehs[i]; if (v.Dead || !s.Shown(v.Un)) continue; var p = new Vector3(v.X, v.Y, v.Z); float d = Eye(p); if (d > 900 || !s.Sees(p, 10)) continue; s.Db.Veh.TryGetValue(v.Key ?? "", out var D); float L = D?.Len ?? 6, W = D?.Wid ?? 2.8f, H = D?.Hgt ?? 2.2f, sp = MathF.Abs(v.Sp); var f = new Vector3(MathF.Sin(v.Dir), 0, MathF.Cos(v.Dir)); var l = new Vector3(f.Z, 0, -f.X);
            if (d < 420 && R() < _g * (sp > .3f ? 7 : 2.2f)) Smoke.Add(p - f * L * .45f + new Vector3(0, H * .55f, 0), new Vector3(C() * .4f, .8f + R() * .6f, C() * .4f) - f, 2.4f + R() * 1.6f, .10f, .75f + .4f * R(), R() < .6f ? Puffs.Grey : Puffs.White, .13f, t); if (sp < .5f) continue;
            float n = _g * MathF.Min(26, 5 + sp * 2.4f) * (d > 400 ? .5f : 1); for (; n > R(); n--) { var e = p + l * ((R() < .5f ? 1 : -1) * W * .42f) - f * (L * (.2f + .3f * R())) + new Vector3(0, .15f, 0); byte at = s.Ground.At(e.X, e.Z); if (at is 3 or 4 or 5) { Wade(e, f * v.Sp, 1.4f); continue; } Smoke.Add(e, new Vector3(C() * 1.4f, .6f + R() * .9f, C() * 1.4f) + f * v.Sp * .15f, 2 + R() * 2.4f, .3f, (1.2f + R() * .9f) * MathF.Min(1.6f, .7f + sp * .08f), Puffs.Dust, .09f + .26f * dry, t); if (d < 160 && R() < .3f && (D?.Trk ?? true)) Smoke.Add(e, new Vector3(C() * 1.5f, 1.4f + R() * 2, C() * 1.5f) - f * sp * .3f, .6f + R() * .3f, .04f, .10f, Puffs.Clod, .9f, t); }
        }
        if (_pt.Length < B.Planes.Count) { Array.Resize(ref _pt, B.Planes.Count); int o = _pp.Length; Array.Resize(ref _pp, B.Planes.Count); }
        for (int i = 0; i < B.Planes.Count; i++)
        {
            var p = B.Planes[i]; if (p.Gone) continue; var P = new Vector3(p.X, p.Y, p.Z); if (i < A.Planes.Count && A.Planes[i].Un == p.Un && A.Planes[i].I == p.I) { var q = A.Planes[i]; P = new Vector3(q.X, q.Y, q.Z).Lerp(P, s.Al); } s.Db.Air.TryGetValue(p.Key ?? "", out var D); float g = s.Ground.Y(P.X, P.Z), h = P.Y - g; var last = _pp[i]; float dt = t - _pt[i]; if (p.Burning || p.Dead) { if (dt > .5f || last.DistanceTo(P) > 200) { _pp[i] = P; _pt[i] = t; last = P; } } else { _pp[i] = P; _pt[i] = t; } if (!s.Shown(p.Un) && !p.Dead) continue;
            if ((p.Burning || p.Dead) && h > .8f && !_ext.ContainsKey(200000 + i)) { float L = last.DistanceTo(P); int n = Math.Min(20, (int)(L / 1.8f)); if (n > 0) { for (int j = 0; j < n; j++) { var x = last.Lerp(P, (j + R()) / n); Smoke.Add(x, Rv(2) + new Vector3(0, .6f, 0), 5 + R() * 5, .5f, 2.6f + R() * 1.2f, p.Burning ? Puffs.Black : Puffs.Grey, p.Burning ? .55f : .28f, t); if (p.Burning) Smoke.Add(x, Rv(1.5f), .35f + R() * .4f, .4f, 1.3f + R() * .6f, Puffs.Flame, .9f, t); } _pp[i] = P; _pt[i] = t; } if (p.Burning) Lamps.Hold(200000 + i, P, 3.4f, 50, new Vector3(1, .48f, .16f), t); }
            else if (p.Dead && p.Burning && !_ext.ContainsKey(200000 + i) && t - p.DeadT < 120) FireAt(200000 + i, P + new Vector3(0, .8f, 0), 2.6f, Math.Clamp(1.3f - (t - p.DeadT) / 110, .1f, 1), default);
            if (p.Dead || D == null || !D.Hel || h > 16 || Eye(P) > 700) continue; float pw = 1 - h / 16, c = _g * 40 * pw; for (; c > R(); c--) { float a = R() * 6.283f, r = MathF.Max(4, D.Span * .5f) * (.5f + R() * .7f), x = P.X + MathF.Cos(a) * r, z = P.Z + MathF.Sin(a) * r, v = 5 + R() * 6; byte at = s.Ground.At(x, z); if (at is 3 or 4) { Wade(new Vector3(x, s.Ground.Y(x, z), z), new Vector3(MathF.Cos(a) * v, 0, MathF.Sin(a) * v), 1.6f); continue; } Smoke.Add(x, s.Ground.Y(x, z) + .25f, z, MathF.Cos(a) * v, .5f + R() * 1.1f, MathF.Sin(a) * v, 1.5f + R() * 1.6f, .4f, 1.8f + R() * 1.2f, Puffs.Dust, .10f + .5f * dry, t); }
        }
    }
    void Wade(Vector3 p, Vector3 v, float s) { float y = _s.Land.Level(p.X, p.Z); if (!float.IsNaN(y)) p.Y = MathF.Max(p.Y, y); for (int i = 0; i < 3 * s; i++) Smoke.Add(p.X + C() * .4f, p.Y + .05f, p.Z + C() * .4f, v.X * .35f + C() * 1.6f, 1.1f + R() * 1.7f * s, v.Z * .35f + C() * 1.6f, .45f + R() * .25f, .035f, .10f + .10f * s, Puffs.Water, .75f, _t); Smoke.Add(p.X, p.Y + .08f, p.Z, v.X * .2f, .35f, v.Z * .2f, .6f, .12f, .42f * s, Puffs.Water, .22f, _t); }
}
