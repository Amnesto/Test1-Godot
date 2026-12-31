using System;
using System.Runtime.CompilerServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 烟囱烟，和模拟里挡视线的那些烟团（炮烟、烟幕、船火的黑烟、箔条）：画出来的位置、大小、浓淡就是规则用的那一份
public sealed partial class SeaFx
{
    // 开过方的颜色，老一点的烟淡一点：[活得久的 … 短命的]
    static readonly int[] CoalC = [0x5a5650, 0x4c4843, 0x3e3b37, 0x33302d], OilC = [0x807d78, 0x73706b, 0x66635f, 0x595753], DieselC = [0x8a8b8e, 0x808184, 0x76777a, 0x6d6e71];

    // 排烟口、烟幕和锅炉放汽都按烟囱的实际位置发射。断口中的位置已经没有管道了。
    bool Exhaust(int id, Vector3 local, int part, out Vector3 pos)
    {
        pos = default;
        var at = S.At[id];
        var fleet = S.Part<SeaFleetView>();
        if (fleet?.V?[id] is { Draw: true } v)
        {
            if (v.CutN > 0)
            {
                Span<SeaFleetView.Bit> bits = stackalloc SeaFleetView.Bit[4];
                int count = fleet.PiecesOf(S, v, id, ref S.B.S[id], bits);
                int i = 0;
                while (i < count && local.Z > bits[i].Hi) i++;
                if (i == count || local.Z < bits[i].Lo) return false;
                at = bits[i].T;
            }
            if (part >= 0) local = SeaFleetView.Outlet(v, part, local);
        }
        pos = at * local;
        return pos.Y > S.WaterY(pos.X, pos.Z) + .4f;
    }

    [MethodImpl(Warm.FAST)]
    void Stacks()
    {
        int near = 0; for (int i = 0; i < _k.Length; i++) if (_k[i].Stack.Length > 0 && S.Seen[i] && Eye(S.At[i].Origin) < 12000) near += _k[i].Stack.Length; float crowd = MathF.Max(1, near / (52f * _qk)), dt = MathF.Max(0, _bt - _bt0);
        for (int id = 0; id < _k.Length; id++)
        {
            var k = _k[id]; ref var b = ref S.B.S[id]; if (b.Smoking && S.Seen[id]) Screen(id, k, b); if (S.B.Unders[id].Snort && S.Seen[id]) Snort(id, k); if (k.F == Fuel.None || k.Stack.Length == 0) continue; bool on = S.Seen[id] && b.S is SState.Ok or SState.Struck or SState.Prize or SState.Sinking && b.Sink < .35f && b.Depth < 1; float D = on ? Eye(S.At[id].Origin) : 0; if (!on || D > 24000) { k.Live = false; continue; }
            float v = S.Vel[id].Length(), top = MathF.Max(4, S.Ships[id].T.Kt * .5144f), pw = Cl(MathF.Max(v / top, b.Power * .8f), 0, 1) * Cl(b.Engine * 1.4f, .1f, 1); k.Power = k.Live ? k.Power + (pw - k.Power) * (1 - MathF.Exp(-dt * .12f)) : pw;
            float den = k.F switch { Fuel.Coal => .30f + .48f * k.Power, Fuel.Oil => .06f + .22f * k.Power * k.Power, Fuel.Diesel => .05f + .08f * k.Power, _ => .02f + .03f * k.Power }; if (b.S == SState.Struck) den *= .4f; if (den < .03f && D > 1500) { k.Live = false; continue; } var pal = k.F == Fuel.Coal ? CoalC : k.F == Fuel.Oil ? OilC : DieselC; var kind = (k.F == Fuel.Coal ? Smog.Black : Smog.Grey) + Smog.Sea;
            float gap = (D < 800 ? .30f : D < 2500 ? .48f : D < 7000 ? .95f : 1.9f) * crowd, wide = D < 2500 ? 1 : D < 7000 ? 1.25f : 1.7f; for (int j = 0; j < k.Stack.Length; j++)
            {
                var (l, r, part) = k.Stack[j]; bool cut = part >= 0 && S.B.Parts[S.B.PartAt[id] + part].Down > 0;
                if (!Exhaust(id, l, part, out var p)) { k.Next[j] = _bt; continue; }
                if (cut) r *= 1.15f;
                bool warm = !k.Live; if (warm) { k.Was[j] = p; k.Next[j] = _bt - 62; }              // 刚看见、镜头刚跳过来：照它现在的航向航速把前面几十秒的烟补上
                var up = S.At[id].Basis.Y; if (_bt - k.Next[j] > 80) k.Next[j] = _bt - gap; while (k.Next[j] <= _bt)
                {
                    float te = k.Next[j]; k.Next[j] += gap * (.8f + .4f * R()); var q = te >= _bt0 && !warm ? k.Was[j].Lerp(p, dt > 1e-4f ? Cl((te - _bt0) / dt, 0, 1) : 1) : p - S.Vel[id] * (_bt - te); int c = k.N[j]++ & 7; c = c == 0 ? 0 : c == 4 ? 1 : (c & 1) == 0 ? 2 : 3; float life = c == 0 ? 80 : c == 1 ? 40 : c == 2 ? 22 : 9; if (_bt - te > life) continue;
                    float s1 = (c == 0 ? 14 + 3.6f * r : c == 1 ? 8.5f + 2.9f * r : c == 2 ? 4.6f + 2.3f * r : 2.1f + 1.8f * r) * wide, a = den * (c == 0 ? .62f : c == 1 ? .8f : 1) * (cut ? 1.15f : 1) * (.85f + .3f * R()); Smoke.Add(q + Rv(r * .5f), S.Vel[id] * .55f + up * (2.6f + 1.6f * k.Power + 1.2f * R() + .5f * r) + new Vector3(C(), 0, C()) * 1.2f, life * (.9f + .2f * R()), r * (.75f + .2f * R()) * wide, s1, kind, MathF.Min(.85f, a), te, pal[c]);
                }
                k.Was[j] = p; if (_bt < k.Steam && R() < dt * 5) Smoke.Add(p, S.Vel[id] * .5f + new Vector3(C() * 2, 7 + 5 * R(), C() * 2), 7 + 5 * R(), r, 5 + 2 * r, Smog.White + Smog.Sea, .55f, _bt);                             // 主机坏了，锅炉在放汽
            }
            k.Live = true;
        }
    }
    int Fog(int ship) { int e = ship >= 0 && ship < S.Ships.Length ? S.Ships[ship].K.EraI : 15; return e <= 14 ? 0x4b4743 : e == 15 && ship % 3 == 0 ? 0x57534f : 0xdedcd8; }              // 一战的烟幕是憋着火烧油的黑烟，后来多半是船艉发烟器的白烟
    // 船艉吐出来的烟幕头：模拟四秒才吐一团，中间这一截由这里接上
    void Screen(int id, Craft0 k, in ShipSnap b)
    {
        float D = Eye(S.At[id].Origin), gap = (D < 2500 ? .22f : .5f) / _qk; if (_bt - k.PeriAt > 3) k.PeriAt = _bt - gap; var H = S.Ships[id].H; int tint = Fog(id); bool stack = tint < 0x700000 && k.Stack.Length > 0; while (k.PeriAt < _bt)
        {
            k.PeriAt += gap;
            var (l, _, part) = stack ? k.Stack[(int)(R() * k.Stack.Length)] : (new Vector3(C() * H.B * .4f, 2.2f, -H.L * .48f), 0f, -1);
            if (!Exhaust(id, l, part, out var p)) continue;
            p -= S.Vel[id] * (_bt - k.PeriAt);
            Smoke.Add(p, S.Vel[id] * .3f + new Vector3(C() * 3, .4f + R(), C() * 3), 11 + 5 * R(), 1.4f, 15 + 8 * R(), Smog.White + Smog.Sea, .80f, k.PeriAt, tint);
        }
    }
    void Snort(int id, Craft0 k) { if (_bt - k.PeriAt < .5f) return; k.PeriAt = _bt; var H = S.Ships[id].H; var p = S.At[id] * new Vector3(0, 0, H.L * .06f); p.Y = S.WaterY(p.X, p.Z) + .5f; if (Eye(p) > 3000) return; Smoke.Add(p, S.Vel[id] * .4f + new Vector3(C(), 1, C()), 5 + 3 * R(), .3f, 2.6f, Smog.Grey + Smog.Sea, .22f, _bt, DieselC[1]); Foam.Add(Foam.Patch, p.X, p.Z, 0, .8f, 3, .5f, 1.6f, 7, .6f, _t); }

    // ---- 模拟里的烟团 ----
    struct Cv { public int Id; public float Vis, Dim; } Cv[] _cv = new Cv[256], _cw = new Cv[256]; int _cvn, _ctick = -1, _still, _look; float _ck = 1; (Vector3 P, float T, int At)[] _tail = [];
    static float H1(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return (h >> 8) * (1f / 16777216); }
    [MethodImpl(Warm.FAST)]
    void Puffs1()
    {
        var A = S.A.Clouds; var B = S.B.Clouds; if (_ctick != S.B.Tick) { _ctick = S.B.Tick; if (_cw.Length < B.N) _cw = new Cv[B.N * 2]; int j = 0; for (int i = 0; i < B.N; i++) { int id = B[i].Id; while (j < _cvn && _cv[j].Id < id) j++; _cw[i] = j < _cvn && _cv[j].Id == id ? _cv[j] : new Cv { Id = id, Vis = -1 }; } _cvn = B.N; (_cv, _cw) = (_cw, _cv); }
        if (_tail.Length != _k.Length * 2) _tail = new (Vector3, float, int)[_k.Length * 2]; _still = 0; _look++; float dt = S.Paused ? 0 : S.Dt; int ia = 0; for (int i = 0; i < _cvn; i++)
        {
            ref var b = ref B[i]; ref var c = ref _cv[i]; while (ia < A.N && A[ia].Id < b.Id) ia++; float al = S.Al; Vector3 p; float rr, hh, den, age; if (ia < A.N && A[ia].Id == b.Id) { ref var a = ref A[ia]; p = G(a.P).Lerp(G(b.P), al); rr = Mathf.Lerp(a.R, b.R, al); hh = Mathf.Lerp(a.H, b.H, al); den = Mathf.Lerp(a.Den, b.Den, al); age = Mathf.Lerp(a.T, b.T, al); } else { p = G(b.P); rr = b.R; hh = b.H; den = b.Den; age = b.T - (S.B.T - _bt); if (age < 0) continue; }
            // 模拟隔三四秒才吐一团，船快了团和团之间是空的：同一条船前后两团顺着连起来，才是一条烟带，不是一串球
            var seg = Vector3.Zero; if (b.K is 0 or 2 && (uint)b.Ship < (uint)_k.Length) { ref var o = ref _tail[b.Ship * 2 + b.K / 2]; if (o.At == _look && o.T - age is > 0 and < 7) { seg = o.P - p; float g = seg.Length(), most = 3.2f * rr; if (g > most) seg *= most / g; } o = (p, age, _look); }
            // 看不见的敌人的烟也不画；船躲进自己放的烟里，烟还在。慢慢现、慢慢隐，不一下子冒出来
            if (c.Vis < 0 || (_look + i) % 24 == 0) { bool see = S.Show(new Ev { T = EvT.Splash, P = b.P, A = -1 }); if (c.Vis < 0) { c.Vis = see ? 1 : 0; c.Dim = Smoke.Dim(p.X, p.Y, p.Z, S.Sun); } else c.Vis = Cl(c.Vis + (see ? .34f : -.34f), 0, 1); } if (c.Vis < .01f) continue; if ((_look + i) % 8 == 0) c.Dim += (Smoke.Dim(p.X, p.Y, p.Z, S.Sun) - c.Dim) * .4f;
            if (b.K == 3) { Tinsel(b.Id, p, rr, hh, den * c.Vis, age); continue; } if (!S.Sees(p, rr * 1.4f + seg.Length() * .5f)) continue; float D = MathF.Max(1, p.DistanceTo(S.Eye)); Lump(b, p, seg, rr, hh, den * c.Vis, age, D, c.Dim);
        }
        _ck += (Cl(3200 * _qk / MathF.Max(1, _still), .25f, 1.0f) * Cl(_ck * 1.02f, .25f, 1) - _ck) * .05f; _ck = Cl(_ck, .25f, 1);
    }
    // 一团烟由十来块软的拼成，块的位置由编号定，跟着烟团一起胀、慢慢打转。总的浓度照规则那条式子：正对着穿过中心，挡住几成就是几成
    void Lump(in Cloud b, Vector3 p, Vector3 seg, float R0, float H0, float den, float age, float D, float dim)
    {
        float tau = -MathF.Log(1 - .985f * Cl(den, 0, .999f)), big = Cl(R0 / D * 5 * S.Fovk + .30f, .36f, 1), nf = (b.K == 0 ? 13 : 12) * (1 + .30f * MathF.Max(0, R0 / H0 - 1.4f)) * big * _ck * (1 + .30f * Cl(seg.Length() / R0 - .7f, 0, 2)); nf = Cl(nf, 4, 26); int n = (int)MathF.Ceiling(nf); float puff = MathF.Min(R0 * .60f, H0 * 1.05f) / MathF.Sqrt(MathF.Max(.5f, big)), m = MathF.Max(.8f, nf * puff * puff / (R0 * H0) * .62f), a0 = 1 - MathF.Exp(-tau * 1.5f / m); float into = b.K == 1 ? Cl(age / 2.2f, 0, 1) : b.K == 0 ? Cl(age / 7, 0, 1) : Cl((age - 2) / 9, 0, 1); a0 *= into; if (a0 < .006f) return;
        float old = Cl(age / MathF.Max(1, b.Life), 0, 1), edge = .06f + .34f * old, sx = S.Sun.X / R0, sy = S.Sun.Y / H0, sz = S.Sun.Z / R0, A = sx * sx + sy * sy + sz * sz; int tint = b.K == 1 ? 0 : b.K == 2 ? old < .3f ? 0x3a3734 : old < .6f ? 0x47433f : 0x54504b : Fog(b.Ship);
        for (int j = 0; j < n; j++)
        {
            uint h = (uint)(b.Id * 73856093) ^ (uint)(j * 19349663 + 7); float h1 = H1(h), h2 = H1(h + 1013), h3 = H1(h + 2027), h4 = H1(h + 3041), an = h1 * 6.283f + age * .010f * (h4 - .5f), r = MathF.Sqrt((j + h2) / n) * .74f, y = (h3 * 2 - 1) * .52f * MathF.Sqrt(1 - r * r), qx = MathF.Cos(an) * r, qz = MathF.Sin(an) * r, s = puff * (.80f + .45f * h4), w = Cl(nf - j, 0, 1);
            // 自己挡自己：从这一块往太阳方向还要穿过多厚的烟
            float bb = qx * sx * 1 + y * sy + qz * sz, cc = qx * qx + y * y + qz * qz - 1, t = (-bb + MathF.Sqrt(MathF.Max(0, bb * bb - A * cc))) / A, self = .86f * (1 - MathF.Exp(-tau * .55f * t / R0)), sh = 1 - (1 - self) * (1 - dim); _still++; float u = (h2 * .3f + j * .618034f) % 1 - .5f; Smoke.Now(new Vector3(p.X + qx * R0 + seg.X * u, p.Y + y * H0 + seg.Y * u, p.Z + qz * R0 + seg.Z * u), s, a0 * w * (.8f + .4f * h2), edge, h2 * 6.283f, h3, Cl(sh, 0, .95f), tint);
        }
    }
    // 箔条：一团亮闪闪的细片慢慢往下飘，几乎不挡眼睛
    void Tinsel(int id, Vector3 p, float r, float h, float den, float age)
    {
        float D = Eye(p); if (D > 9000 || !S.Sees(p, r * 1.5f)) return; Smoke.Now(p, r * .8f, .10f * den, .35f, id, (id * .37f) % 1, .1f, 0xd8dcdf); Smoke.Now(p + new Vector3(r * .5f, h * .15f, -r * .3f), r * .55f, .10f * den, .3f, id * 1.7f, (id * .61f) % 1, .1f, 0xd8dcdf);
        for (int j = 0, n = (int)((D < 2500 ? 46 : 18) * _qk); j < n; j++) { uint q = (uint)(id * 7919 + j * 104729); float a = H1(q) * 6.283f + age * .02f, u = MathF.Sqrt(H1(q + 11)) * r, f = MathF.Sin(_t * (5 + 9 * H1(q + 31)) + H1(q + 41) * 40); if (f < .55f) continue; Lamps.Dot(p + new Vector3(MathF.Cos(a) * u, (H1(q + 21) - .5f) * h * 1.3f - age * .15f, MathF.Sin(a) * u), .10f, (f - .55f) * 7 * den, new Vector3(.85f, .92f, 1) * (S.Night > .5f ? .25f : 1)); }
    }
}
