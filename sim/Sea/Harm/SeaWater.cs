using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 进水、抽水、稳性、翻、沉。水从破口、炮门、舱口灌进来，在舱和舱之间漫，抽水机往外抽；船照重量和浮力自己找平衡，找不到就沉
public sealed partial class SeaDamage
{
    const int WaterEvery = 5; const float Pour = 2.66f;                                           // 每平方米口子、一米水头每秒进几吨：.6·√(2g)

    // 水面离洞口高 d 米（负的是洞在水面上），水面又在上下起伏，标准差 sig 米：平均下来 √水头 是多少
    public static float Gulp(float d, float sig) { sig = MathF.Max(.02f, sig); float u = d / sig; return MathF.Sqrt(sig) * (u >= 0 ? MathF.Sqrt((u + MathF.Sqrt(u * u + .114f)) * .5f) : .411f * MathF.Exp(.8f * u - .33f * u * u)); }
    // 水面相对舷缘的起伏标准差。
    float SurfaceSigma(HullDef h) => B.Env.Waves.Hs * .25f * Math.Clamp(.3f + h.L / 150, .3f, 1);
    struct Lean { public float O, S, C, T; public readonly float Deep(float x, float y, float z) => z * T - O - x * S - y * C; public readonly float Y(float x, float z) => (z * T - O - x * S) / C; } // 船现在怎么歪着；Deep 船上一点在水面下几米；Y 船里 (x,z) 那一处水面在船坐标的多高
    static Lean Of(SeaShip s, float list) { var (sn, cs) = MathF.SinCos(Math.Clamp(list, -1.5f, 1.5f)); return new Lean { O = s.H.Dr - s.F.Draft - s.Sub.Depth, S = sn, C = MathF.Max(.05f, cs), T = MathF.Sin(s.F.Trim) }; }

    public override void After(SeaShip s, SeaOut o)
    {
        if (o.Ev.A.Length < 32) Array.Resize(ref o.Ev.A, 32); if (o.Harm.A.Length < 32) Array.Resize(ref o.Harm.A, 32);    // 头一步就留够地方，打起来不再分配内存
        if (B.Due(s.Id, SeaC.JudgeEvery)) s.Str = Condition(s).All; var d = s.Dmg; if (!s.Here) return; if (!d.Live) { if (s.F.List != 0 || s.F.Trim != 0) d.Live = true; else return; }
        const float h = SeaC.DT; ref var f = ref s.F; d.Heel += (s.P.Roll - d.Heel) * h / 4; f.Draft += d.DraftV * h; f.List += d.ListV * h; f.Trim += d.TrimV * h;
        if (s.T.Fixed) { if (B.Due(s.Id, 10)) { Blaze(s, 1, o); Mend(s, 1, o); } return; }
        if (B.Due(s.Id, WaterEvery)) { Water(s, WaterEvery * h, o); Float(s, WaterEvery * h, o); if (!s.Here) return; } if (B.Due(s.Id, 10)) { Blaze(s, 1, o); Mend(s, 1, o); }
    }

    void Water(SeaShip s, float dt, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; var cs = s.Comps; int n = cs.Length; bool under = s.Sub.Depth > 1, lost = s.S == SState.Sinking; float sig = under ? .02f : SurfaceSigma(H), low, give = lost ? MathF.Min(64, MathF.Pow(2, (B.Tick - s.F.SinkAt) * SeaC.DT / 90)) : 1; double got = 0, gone = 0; var a = Of(s, under ? s.F.List : d.Heel); low = a.S >= 0 ? -1 : 1; Span<float> lev = stackalloc float[n]; bool wet = false;
        for (int i = 0; i < n; i++)
        {
            ref var c = ref cs[i]; ref readonly var q = ref H.Comps[i]; float cap = Cap(q), hi = q.Y1 - q.Y0, per = cap / MathF.Max(.1f, hi), f = c.Water / cap, xc = (q.X0 + q.X1) * .5f, zc = (q.Z0 + q.Z1) * .5f, lv = q.Y0 + f * hi, low0 = q.Y0, quarter = q.X1 * .5f, sum = 0, tilt = 0, hole = 0, hy = 0, wall = 0; bool leaky = false; lev[i] = lv; bool two = d.Mid[i] >= 0;
            void Take(float area, float x, float y, float z, ref Comp c2, ref Lean a2) // 一个口子在这一轮里进出几吨。正在沉的船只进不出
            {
                if (area <= 0) return; int e = two && MathF.Abs(x) > .2f ? MathF.Sign(x) : 0; float w0 = c2.Water, c0 = cap, p0 = per, x0 = xc, l0 = lv; if (e != 0) { w0 = MathF.Max(0, .5f * (w0 + e * d.Lop[i])); c0 *= .5f; p0 *= .5f; x0 = e * quarter; l0 = low0 + w0 / c0 * hi; }
                float dp = a2.Deep(x, y, z), li = w0 < .01f * c0 ? 0 : MathF.Max(0, (l0 - y) * a2.C - (x - x0) * a2.S + (z - zc) * a2.T), g = dp - li, m; if (dp < -3 * sig && li <= 0) return; m = g >= 0 || li <= 0 ? MathF.Min(Pour * area * Gulp(g, sig) * dt, .7f * MathF.Max(g, sig) * p0) : -MathF.Min(Pour * area * MathF.Sqrt(-g) * dt, MathF.Min(w0, -.7f * g * p0)); if (lost && m < 0) return; if (e != 0) { m = MathF.Min(m, c0 - w0); tilt += e * m; } sum += m;
            }
            for (int k = i * SeaDmg.PerComp; k < (i + 1) * SeaDmg.PerComp; k++) { ref var l = ref d.L[k]; if (l.A <= 0) continue; leaky = true; Take(l.A, l.X, l.Y, l.Z, ref c, ref a); if (a.Deep(l.X, l.Y, l.Z) > -1.5f) { hole += l.A; hy += l.A * l.Y; } }
            // 敞开的甲板随舰体横倾、纵倾和波浪没水，按实际开口位置进水。
            for (int k = 0; k < d.RoofN; k++)
            {
                ref readonly var b = ref d.Roof[k];
                if (b.Comp != i) continue;
                float area = C.PI * b.Radius * b.Radius;
                leaky = true;
                Take(area, b.P.X, b.P.Y, b.P.Z, ref c, ref a);
                if (a.Deep(b.P.X, b.P.Y, b.P.Z) > -1.5f) { hole += area; hy += area * b.P.Y; }
            }
            c.Hole = hole; c.HoleY = hole > 0 ? hy / hole : 0; if (d.Valve[i] > 0 && (q.K != CompK.Magazine || q.Y1 <= 0 || s.F.Why == Fate.Scuttle || f < Damp0)) { Take(d.Valve[i], two && d.Counter && s.F.Why != Fate.Scuttle && q.K == CompK.Hold ? MathF.Sign(s.F.List) * quarter : xc, q.Y0 + .2f, zc, ref c, ref a); hole += d.Valve[i]; } if (d.Port[i] > 0 && d.Shut < 1 && !under) Take(d.Port[i] * (1 - d.Shut), low * H.B * .48f, d.PortY, zc, ref c, ref a); if (d.Hatch[i] > 0 && !under) Take(d.Hatch[i] * give, low * H.B * (d.Open ? .46f : .1f), H.Fb, zc, ref c, ref a);
            sum = Math.Clamp(sum, -c.Water, cap - c.Water); d.In1[i] = sum / dt; if (sum > 0) got += sum; else gone -= sum; c.Water += sum; if (two) d.Lop[i] += tilt; if (c.Water > 0) wet = true; wall = c.Water / cap; if (wall > .97f && hole > 0) lev[i] = q.Y1 + MathF.Max(0, a.Y(xc, zc) - q.Y1) * MathF.Min(1, (wall - .97f) / .02f); else lev[i] = q.Y0 + wall * hi; // 灌满了还连着海：顶上的压力和外面一样高，会往上层漫
            if (!d.Said[i] && leaky && hole > .001f && c.Water > MathF.Min(2, cap * .02f)) { d.Said[i] = true; o.Say(EvT.Flood, s.World(Mid(q)), s.Id, i, f: hole); } else if (d.Said[i] && !leaky && hole <= 0 && c.Water < cap * .01f) d.Said[i] = false;
        }
        if (wet) for (int i = 0; i < n; i++) if (d.Mid[i] >= 0) // 左右两半之间，隔壁破了才漫得过去
        {
            ref readonly var q = ref H.Comps[i]; float cap = Cap(q), hi = q.Y1 - q.Y0, lim = MathF.Min(cs[i].Water, cap - cs[i].Water), l = Math.Clamp(d.Lop[i], -lim, lim), g = l / cap * 2 * hi * a.C + q.X1 * a.S, m = MathF.Min(Pour * d.Mid[i] * give * MathF.Sqrt(MathF.Abs(g)) * dt, .1f * MathF.Abs(g) * cap / MathF.Max(.1f, hi)); d.Lop[i] = Math.Clamp(l - MathF.Sign(g) * 2 * m, -lim, lim);
        }
        if (wet) for (int i = 0; i < n; i++)
        {
            ref readonly var q = ref H.Comps[i]; float ci = Cap(q), pi = ci / MathF.Max(.1f, q.Y1 - q.Y0), xi = (q.X0 + q.X1) * .5f, zi = (q.Z0 + q.Z1) * .5f; for (int k = 0; k < 3; k++)
            {
                int j = k == 0 ? q.Fore : k == 1 ? q.Side : q.Up; float area = (k == 0 ? d.Fore[i] : k == 1 ? d.Side[i] : d.Up[i]) * give; if ((uint)j >= n || area <= 0 || cs[i].Water <= 0 && cs[j].Water <= 0) continue; ref readonly var p = ref H.Comps[j]; float cj = Cap(p), pj = cj / MathF.Max(.1f, p.Y1 - p.Y0), xj = (p.X0 + p.X1) * .5f, zj = (p.Z0 + p.Z1) * .5f, m;
                float wi = lev[i] * a.C + xi * a.S - zi * a.T, wj = lev[j] * a.C + xj * a.S - zj * a.T; if (k < 2) { float sill = MathF.Max(MathF.Max(q.Y0, p.Y0) + .05f, MathF.Max(Held(s, i), Held(s, j))), si = sill * a.C + xi * a.S - zi * a.T, sj = sill * a.C + xj * a.S - zj * a.T; if (lev[i] <= sill && lev[j] <= sill) continue; wi = lev[i] <= sill ? MathF.Min(si, sj) : wi; wj = lev[j] <= sill ? MathF.Min(si, sj) : wj; }
                else if (lev[i] < q.Y1 - .02f) { if (cs[j].Water <= 0) continue; wi = MathF.Min(wi, wj); wj = wi + MathF.Max(.02f, lev[j] - p.Y0); }                                              // 上层有水、下层没满：往下漏
                if (k == 1 && d.Mid[j] >= 0) { int e = xi >= 0 ? 1 : -1; float lj = p.Y0 + Math.Clamp((cs[j].Water + e * d.Lop[j]) / cj, 0, 1) * (p.Y1 - p.Y0); xj = e * p.X1 * .5f; if (lev[i] <= q.Y0 + .05f && lj <= q.Y0 + .05f) continue; wj = MathF.Max(lj, p.Y0 + .05f) * a.C + xj * a.S - zj * a.T; } // 旁边那个舱分两半的，只看靠这边的一半
                float g = wi - wj; if (MathF.Abs(g) < .005f) continue; float la = cs[i].Water > .01f ? d.Lop[i] / cs[i].Water : 0, lb = cs[j].Water > .01f ? d.Lop[j] / cs[j].Water : 0; m = MathF.Min(Pour * area * MathF.Sqrt(MathF.Abs(g)) * dt, .4f * MathF.Abs(g) * pi * pj / (pi + pj)); if (g > 0) { m = MathF.Min(m, MathF.Min(cs[i].Water, cj - cs[j].Water)); cs[i].Water -= m; cs[j].Water += m; d.Lop[i] -= la * m; if (d.Mid[j] >= 0) d.Lop[j] += k == 1 ? MathF.Sign(xi) * m : la * m; } else { m = MathF.Min(m, MathF.Min(cs[j].Water, ci - cs[i].Water)); cs[j].Water -= m; cs[i].Water += m; d.Lop[j] -= k == 1 && d.Mid[j] >= 0 ? MathF.Sign(xi) * m : lb * m; if (d.Mid[i] >= 0) d.Lop[i] += lb * m; }
            }
        }
        // 抽水：先救抽得赢的舱；口子太大、抽也白抽的舱最后
        float pump = s.K.Pump * s.W.Pump * (under ? .3f : 1) * dt / 3600; if (wet && pump > 0 && !lost) for (int pass = 0; pass < 2 && pump > 1e-6f; pass++) { float need = 0; for (int i = 0; i < n; i++) if (d.Valve[i] <= 0 && d.In1[i] * dt < pump == (pass == 0)) need += MathF.Min(cs[i].Water, 60 * pump); if (need <= 0) continue; float got1 = MathF.Min(1, pump / need); for (int i = 0; i < n; i++) if (d.Valve[i] <= 0 && d.In1[i] * dt < pump == (pass == 0)) { float m = MathF.Min(cs[i].Water, 60 * pump) * got1; if (cs[i].Water > .01f) d.Lop[i] *= 1 - m / cs[i].Water; cs[i].Water -= m; gone += m; pump -= m * .999f; } pump = MathF.Max(0, pump); }
        d.In += got; d.Out += gone; d.Net += ((float)((got - gone) / dt) - d.Net) * MathF.Min(1, dt / 5); s.Tally.Water = (float)d.In;
    }

    // 有了这么多水，船浮成什么样
    void Float(SeaShip s, float dt, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; var cs = s.Comps; ref var F = ref s.F; var st = SeaStab.Of(H); float w = 0, mz = 0, mx = 0, my = 0; for (int i = 0; i < cs.Length; i++) { float m = cs[i].Water; if (m <= 0) continue; ref readonly var q = ref H.Comps[i]; w += m; mz += m * (q.Z0 + q.Z1) * .5f; mx += m * (q.X0 + q.X1) * .5f + (d.Mid[i] >= 0 ? d.Lop[i] * q.X1 * .5f : 0); my += m * (q.Y0 + .5f * (q.Y1 - q.Y0) * MathF.Min(1, m / Cap(q)) + H.Dr); }
        float M = s.Mass0 + w, V = M / SeaC.Water, kg = (s.Mass0 * H.Kg + my) / M, sec = F.SinkAt > 0 ? (B.Tick - F.SinkAt) * SeaC.DT : 0; F.Flood = w; F.Mass = M; bool sinking = s.S == SState.Sinking, dive = s.Sub.Depth > 1;
        if (dive) { float spare = MathF.Min(st.Vmax * SeaC.Water - s.Mass0, Ballast * s.Mass0 * MathF.Min(1, .2f + s.Sub.Air)); d.DraftV = 0; d.TrimV = (Math.Clamp(mz / (M * H.L * .15f), -.6f, .6f) - F.Trim) / 20; d.ListV = -F.List / 10; F.Gm = MathF.Max(.05f, H.Dr * .1f); F.Free = -s.Sub.Depth; if (!sinking && (w > spare || s.Sub.Depth > (s.T.Deep > 0 ? s.T.Deep : 100) * (1.6f - .6f * Worst(s)))) { Sink(s, Fate.Flood, o); sinking = true; } if (sinking) Under(s, MathF.Max(.02f * s.Mass0, w - spare * .5f), dt, o); return; }

        // 纵向：吃水和纵倾两个数一起解，重量等于浮力、重心浮心在同一条竖线上
        float room = (s.T.Sub ? MathF.Min(st.Vmax, (1 + Ballast) * s.Mass0 / SeaC.Water) : st.Vmax) * (sinking ? 1 - Math.Clamp((sec - 120) / 900, 0, .5f) : 1), v = MathF.Min(V, room * .999f), want = st.Z0 * s.Mass0 / SeaC.Water + mz / SeaC.Water, res = 0; int turns = d.Set ? 3 : 12; d.Set = true; bool stuck = false; for (int k = 0; k < turns; k++) { var b = st.At(d.D, d.Slope); float rv = v - b.V, rm = want - b.Mz; res = MathF.Abs(rv) / v; float det = b.A * b.Iyy - b.Sz * b.Sz; if (b.A < 1e-2f || det < 1e-4f * b.A * H.L * H.L * b.A) { stuck = true; break; } d.D += Math.Clamp((rv * b.Iyy - rm * b.Sz) / det, -.1f * H.Dep, .1f * H.Dep); d.Slope += Math.Clamp((rm * b.A - rv * b.Sz) / det, -.05f, .05f); d.D = Math.Clamp(d.D, 0, 3 * H.Dep); }
        float top = MathF.Min(.7f, 2.2f * H.Dep / H.L + .12f); bool plunge = MathF.Abs(d.Slope) > top * .8f || stuck; d.Slope = Math.Clamp(d.Slope, -top, top);

        // 横向：水挪到低的一侧，浮心也挪；哪边的矩大船就往哪边歪。稳心高按头五度算：薄薄一层水歪几度就全挤到一边，不会没完没了地淌。垫底的盒子船没画纵隔壁，宽舱当中间有一道
        float a = MathF.Abs(F.List), sg = F.List < 0 ? -1 : 1; var (sn, co) = MathF.SinCos(MathF.Min(a, C.PI)); float tan = MathF.Min(50, sn / MathF.Max(.02f, MathF.Abs(co))), fs = 0, slosh = 0; for (int i = 0; i < cs.Length; i++) { float m = cs[i].Water; if (m <= 0) continue; ref readonly var q = ref H.Comps[i]; float f = m / Cap(q); if (f > .985f || q.K == CompK.Magazine && f < Damp0 + .02f && cs[i].Hole <= 0) continue; float hi = q.Y1 - q.Y0, b = MathF.Min(q.X1 - q.X0, q.Vol / MathF.Max(1, (q.Z1 - q.Z0) * hi)) * (d.Mid[i] >= 0 || !H.Real && q.Tight && q.X1 - q.X0 > 20 ? .5f : 1), k0 = b * b / (12 * MathF.Max(.02f, f) * hi); fs += m * MathF.Min(k0, 2.9f * b * (1 - f)); slosh += m * MathF.Min(k0 * tan, .5f * b * (1 - f)); }
        float vk = MathF.Min(v, st.Vmax), kn = st.Kn(a, vk), gm = st.Kn(0, vk) - kg - fs / M, gm0 = MathF.Max(st.Gm0, .03f * H.B), tau = MathF.Max(1, .4f * H.B / MathF.Sqrt(gm0)); F.Gm = gm; if (gm < 0 && a < .004f) { F.List = (mx != 0 ? -MathF.Sign(mx) : B.Rng(s.Id, Use.SeaFlood).P(.5f) ? 1 : -1) * .004f; sg = F.List < 0 ? -1 : 1; sn = a = .004f; }
        float net = -mx * co + sg * (slosh * co - M * (kn - kg) * sn), vmax = .25f / MathF.Sqrt(MathF.Max(1, H.B / 5)), lv = Math.Clamp(net / (M * gm0 * tau), -vmax, vmax); if (MathF.Abs(F.List) > 2.4f && lv * sg > 0) lv = 0; d.ListV = lv; d.TrimV = (MathF.Atan(d.Slope) - F.Trim) / 3; float dr = d.D + st.Rise(a, vk) - st.Rise(0, vk); d.DraftV = (dr - F.Draft) / 2;
        var e = Of(s, F.List); F.Free = -(MathF.Abs(e.T) * .45f * H.L - e.O + MathF.Abs(e.S) * .5f * H.B - H.Fb * e.C); int step = (int)(MathF.Abs(F.List) / (10 * C.PI / 180)); step = Math.Min(4, step); if (step > d.ListSaid) { d.ListSaid = step; o.Say(EvT.List, s.A.O, s.Id, step, f: F.List); } else if (step < d.ListSaid - 1) d.ListSaid = step + 1;

        // 救不回来了：装不下、头尾扎下去、翻了，或者眼看几分钟里就到那一步
        if (!sinking && s.S != SState.Sunk)
        {
            var why = s.F.Why == Fate.Scuttle ? Fate.Scuttle : s.Tally.By == Weap.Ram ? Fate.Ram : s.Tally.By == Weap.Sea ? Fate.Rock : d.Blown ? Fate.Magazine : Fate.Flood; float left = room * SeaC.Water - M, more = 0; for (int i = 0; i < cs.Length; i++) if (d.In1[i] > 0) more += Cap(H.Comps[i]) - cs[i].Water;
            // 木料本身有浮力，有些船舱全满也达不到船体总排水量。舱内几乎灌满、储备浮力所剩无几，
            // 且正常起伏就能漫过舷缘，持续一分钟便只剩残骸。干舷在零上下几厘米波动时不重置。
            float reserve = room * SeaC.Water - s.Mass0;
            bool awash = d.Open && F.Free < 0 && w > .5f * d.Spare
                || d.Shell != null && w >= .9f * d.Spare && w >= .8f * reserve && F.Free <= 2 * MathF.Max(.02f, SurfaceSigma(H));
            if (awash) { if (d.AwashAt < 0) d.AwashAt = B.Tick; } else d.AwashAt = -1;
            if (MathF.Abs(F.List) > 1) Sink(s, Fate.Capsize, o); else if (V > room * .985f || plunge && (F.Free < 0 || stuck) || left < .2f * room && d.Net > 0 && left < MathF.Min(more, d.Net * 240) || d.AwashAt >= 0 && B.Tick - d.AwashAt > 60 * SeaC.HZ) Sink(s, why, o); return;
        }
        // 正在沉：浮力少多少就往下掉多快，水的阻力挡着。沉着沉着翻过去的，算翻沉
        if (F.Why == Fate.Flood && MathF.Abs(F.List) > 1 && F.Sink < .5f) F.Why = Fate.Capsize;
        if (d.Afloat && !d.Blown && sec < 1800) { d.D = MathF.Min(d.D, .98f * H.Dep); d.Slope *= .98f; d.DraftV = (d.D - F.Draft) / 6; return; }                                  // 木船灌满了漂着，人扒在上面；半个钟头以后才散
        float over = M - room * SeaC.Water; if (over > 0 || d.Rise > 0) Under(s, over, dt, o); else if (sec > 1500) Under(s, .02f * M, dt, o);
    }
    const float Damp0 = .28f; // 弹药库只占那一段船的底下一小半：灌到这么满就全淹了
    static float Held(SeaShip s, int c) { ref readonly var q = ref s.H.Comps[c]; return s.Dmg.Valve[c] > 0 && q.K == CompK.Magazine && q.Y1 > 0 && s.F.Why != Fate.Scuttle ? q.Y0 + Damp0 * (q.Y1 - q.Y0) : -1e6f; } // 放水淹弹药库：弹药间自己有壁，水先在里头，不往整个底舱漫；开关一关才慢慢漏进底舱抽走
    static float Damp(SeaShip s, int c) => s.H.Comps[c].Y1 > 0 ? MathF.Min(1, Wet(s, c) / Damp0) : Wet(s, c);
    const float Ballast = .14f; // 潜艇压载水舱吹空了能多浮起排水量的几成：VII C 型水面 769 吨、水下 871 吨
    static float Worst(SeaShip s) { float k = 0; foreach (ref readonly var c in s.Comps) k = MathF.Max(k, c.Hurt); return MathF.Min(1, k); }
    void Under(SeaShip s, float over, float dt, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; float v = MathF.Sqrt(MathF.Max(0, over) * 9.81f * 2 / (SeaC.Water * 1.2f * .75f * H.L * H.B)); d.Rise += (v - d.Rise) * MathF.Min(1, dt / 4); s.F.Sink += d.Rise * dt / (H.Dep + .1f * H.L); if (s.F.Sink < 1) return;
        s.F.Sink = 1; s.S = SState.Sunk; B.Leave(s); ref var e = ref o.Say(EvT.Sunk, s.A.O, s.Id, s.Tally.By == Weap.None ? -1 : s.Tally.ByShip, (int)s.F.Why, Math.Max(0, s.Men.Fit + s.Men.Hurt + s.Men.Taken + s.Deck.Sum())); e.Fac = s.Own;
    }
}
