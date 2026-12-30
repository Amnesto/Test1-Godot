using System;

namespace Era.Sim;

// 数据库自己用的小号弹道和毁伤估计：拟合命中率、把护甲折进守备技巧、跑测试。战斗里用的是 Phys 那一套；公式和常数照 docs/spec/physics.md 第 2、5、6 节，两边必须一样
public static class Est
{
    public const float S0 = 1.79e9f, Mild = .80f, Skin = 8; const float FA = 4e5f, FB = 2.2e-4f, Thick24 = .24f;
    // 部位顺序：头 颈 胸 腹 臂 腿
    public static readonly float[] E50 = [50, 50, 180, 260, 600, 600], Front = [.065f, .025f, .18f, .17f, .17f, .39f], OnFoot = [.13f, .05f, .26f, .14f, .22f, .20f], FromHorse = [.25f, .10f, .25f, .10f, .30f, 0], VsRider = [.04f, .01f, .10f, .10f, .05f, .40f];
    static readonly float[] Trunk = [0, 0, 1, 0, 0, 0], Leg = [0, 0, 0, 0, 0, 1];
    static readonly float[] Ma = [0, .5f, .7f, .8f, .9f, .95f, 1, 1.05f, 1.1f, 1.2f, 1.35f, 1.5f, 1.75f, 2, 2.5f, 3, 4, 5];
    static readonly float[][] Cx = [
        [.47f, .50f, .56f, .62f, .70f, .76f, .80f, .85f, .88f, .94f, .98f, 1.0f, 1.0f, .99f, .96f, .94f, .92f, .92f],
        [.263f, .270f, .282f, .290f, .301f, .39f, .481f, .545f, .593f, .632f, .644f, .637f, .603f, .593f, .560f, .513f, .481f, .499f],
        [.120f, .120f, .121f, .124f, .146f, .21f, .380f, .400f, .402f, .404f, .389f, .366f, .335f, .298f, .273f, .242f, .220f, .162f]];

    public static float Cd(DragShape s, float v) { if (s == DragShape.Const) return 1; var t = Cx[(int)s]; float m = MathF.Min(5, v / 340.3f); int k = 0; while (k < Ma.Length - 2 && Ma[k + 1] < m) k++; return t[k] + (t[k + 1] - t[k]) * (m - Ma[k]) / (Ma[k + 1] - Ma[k]); }
    public static float Area(float d) => C.PI * .25f * d * d;
    public static float Kb(AmmoDef a) => 1.225f * a.F * Area(a.DRef) / (2 * a.M);
    // 从原点以仰角 el 打出去，走到水平 d 米时的高度、速度、落角正切、时间；飞不到返回 false
    public static bool Run(AmmoDef a, float v0, float el, float d, out float y, out float v, out float slope, out float t)
    {
        float kb = Kb(a), acc = a.BurnT > 0 ? a.Thrust / a.M : 0, x = 0, vx = MathF.Cos(el) * v0, vy = MathF.Sin(el) * v0; y = 0; t = 0; v = v0; slope = 0;
        for (int i = 0; i < 6000; i++)
        {
            float u = MathF.Sqrt(vx * vx + vy * vy), h = .05f / (u < 120 ? 1 : u < 500 ? 2 : 4), k = 1 / (1 + kb * Cd(a.Shape, u) * u * h), nx = vx * k, ny = vy * k - C.Grav * h; if (t < a.BurnT && u > 0) { nx += vx / u * acc * h; ny += vy / u * acc * h; }
            float qx = x, qy = y; x += .5f * h * (vx + nx); y += .5f * h * (vy + ny); if (x >= d) { float s = (d - qx) / MathF.Max(1e-6f, x - qx); y = qy + (y - qy) * s; t += h * s; vx += (nx - vx) * s; vy += (ny - vy) * s; v = MathF.Sqrt(vx * vx + vy * vy); slope = -vy / MathF.Max(.01f, vx); return true; }
            vx = nx; vy = ny; t += h; if (y < -400 || vx < .5f) break;
        }
        return false;
    }
    // 平射，落点和枪口一样高
    public static bool Flat(AmmoDef a, float d, out float v, out float slope, out float t, out float el)
    {
        float lo = -.01f, hi = .74f; el = 0; if (!Run(a, a.V0, hi, d, out float y, out v, out slope, out t) || y < 0) return false; for (int i = 0; i < 24; i++) { el = .5f * (lo + hi); if (Run(a, a.V0, el, d, out y, out v, out slope, out t) && y >= 0) hi = el; else lo = el; }
        el = hi; Run(a, a.V0, el, d, out _, out v, out slope, out t); return true;
    }
    public static float Speed(AmmoDef a, float d) => Flat(a, d, out float v, out _, out _, out _) ? v : 0;
    // 45 度上下能打多远
    public static float Reach(AmmoDef a, float el = .70f) { float lo = 1, hi = 30000; for (int i = 0; i < 40; i++) { float m = .5f * (lo + hi); if (Run(a, a.V0, el, m, out float y, out _, out _, out _) && y >= 0) lo = m; else hi = m; } return lo; }

    public static float Nx(Contact2 k) => k switch { Contact2.Ball => 1.6f, Contact2.Shot => 2.1f, _ => 1.3f };
    public static float EReq(float q, float dc, float mm, float s, float cos = 1, float n = 1.3f) => mm <= 0 ? 0 : S0 * s * q * MathF.Pow(dc, 1.55f) * MathF.Pow(mm * .001f, 1.45f) * (cos > .999f ? 1 : MathF.Pow(1 / MathF.Max(.17f, cos), n));
    public static float Thick(float e, float q, float dc, float s) => e <= 0 ? 0 : 1000 * MathF.Pow(e / (S0 * s * q * MathF.Pow(dc, 1.55f)), 1 / 1.45f);
    public static float RodP(AmmoDef a, float v) { float c = a.Vc > 0 ? a.Vc : 1150, x = c / MathF.Max(1, v), y = c / a.V0; return a.P0 * MathF.Exp(y * y - x * x); }
    // 这发弹以速度 v 正着打，能穿多少毫米均质钢
    public static float Pierce(AmmoDef a, float v) => a.Kind switch { Contact2.Rod => RodP(a, v), Contact2.Jet => a.P0, Contact2.Blunt => 0, _ => MathF.Min(a.TBreak * a.Dc * 1000, Thick(.5f * a.M * v * v, a.Q, a.Dc, 1)) };
    public static Threat Of(AmmoDef a, float v) => new() { Kind = a.Kind, V = v, M = a.M, E = .5f * a.M * v * v, Dc = a.Dc, Q = a.Q, P = a.Kind switch { Contact2.Rod => RodP(a, v), Contact2.Jet => a.P0, _ => 0 }, CosT = 1, TBreak = a.TBreak, AFlesh = a.AFlesh, Cut = a.Cut, Ammo = a };
    // 人站着不动出手（close = 0）或者以 close 米每秒冲上来
    public static Threat Blow(MeleeDef m, float close = 0)
    {
        float e = m.E; if (m.Kind == Contact2.Point && close > 0) { float c = close / 6, cap = m.FMax > 0 ? m.FMax * .08f : 1e9f; if (m.EMax > 0) cap = MathF.Min(cap, m.EMax); e = MathF.Max(e, MathF.Min(e * (1 + c * c), cap)); }
        return new Threat { Kind = m.Kind, E = e, V = 8, M = e / 32, Dc = m.Dc, Q = m.Q, CosT = 1, TBreak = 99, AFlesh = m.Dc * .025f, Cut = MathF.Max(1, m.Cut) };
    }

    static float Prob(float e, int z, float scale) => e <= 0 ? 0 : 1 - MathF.Exp(-.6931472f * MathF.Pow(e / (E50[z] * scale), .7f));
    static float Blunt(float e, int z, float scale) => e <= 0 ? 0 : 1 - MathF.Exp(-.6931472f * MathF.Pow(e / (3 * E50[z] * scale), 1.2f));
    // 留在身体里的焦耳
    static float Flesh(in Threat t, float path, out float depth)
    {
        float e = t.E - Skin; depth = 0; if (e <= 0) return 0; if (t.Kind == Contact2.Jet) { depth = 9; return t.P * 25 + e * .5f; }
        if (t.Kind <= Contact2.Edge || t.Kind == Contact2.Blunt && t.Ammo == null) { float d = MathF.Min(e, 400); depth = d / 150; return d; }                 // 带刃的尖在肉里大约 150 牛的阻力：30 焦扎进 20 厘米，不到 6 焦只是皮外伤
        float v2 = 2 * e / t.M, k = t.Dc < .06f ? MathF.Pow(.06f / t.Dc, .6f) : 1, b = FB / k, c = 2 * t.AFlesh * FA * FB / t.M, q = 1 + b * v2, L = Thick24 * path; depth = MathF.Log(q) / c; return depth <= L ? e : e - .5f * t.M * MathF.Max(0, (q * MathF.Exp(-c * L) - 1) / b);
    }
    static float Hole(in Threat t, int z, float scale, float path) { float e = Flesh(t, path, out float d); return d < .04f ? 0 : Prob(e * MathF.Max(1, t.Cut), z, scale); }
    public static float Mm(ArmourSet a, Contact2 k, int z) => k switch { Contact2.Edge => a.E[z], Contact2.Ball or Contact2.Blunt => a.B[z], Contact2.Fragment => a.F[z], _ => a.P[z] };
    // 打中一下（部位按 share 摊）把人放倒的平均机会
    public static float Mean(in Threat t, ArmourSet a, float[] share = null, bool rear = false, float scale = 1, float path = 1) { share ??= Front; float s = 0, n = 0; for (int z = 0; z < 6; z++) if (share[z] > 0) { n += share[z]; s += share[z] * At(t, a, z, rear, scale, path); } return n > 0 ? s / n : 0; }
    public static float At(in Threat t, ArmourSet a, int z, bool rear = false, float scale = 1, float path = 1)
    {
        float bare = Hole(t, z, scale, path), c = a == null ? 0 : rear ? a.CoverRear[z] : a.Cover[z], mm = c > 0 ? Mm(a, t.Kind, z) : 0; if (mm <= 0) return bare; bool mace = t.Kind == Contact2.Blunt && t.Ammo == null;
        float need = mace || mm * .001f > t.TBreak * t.Dc ? float.MaxValue : t.Kind is Contact2.Rod or Contact2.Jet ? 0 : EReq(t.Q, t.Dc, mm, Mild), p; if (t.E <= need) { float d = a.DE[z] > 0 ? a.DE[z] : .3f; p = Blunt(MathF.Max(0, t.E * (mace ? MathF.Max(.45f, d) : d) - a.Pad), z, scale); } else p = Hole(Less(t, need), z, scale, path);
        return c * p + (1 - c) * bare;
    }
    static Threat Less(Threat t, float e) { float n = MathF.Max(0, t.E - e); t.V *= MathF.Sqrt(n / t.E); t.E = n; return t; }
    public static float Scale(float kg, bool elephant) => MathF.Pow(kg / 75, .66f) * (elephant ? 2 : 1);

    // 近战挨了一下（已经打实）倒下的平均机会。foot 是对手步战时占的比重，其余是对手骑马。返回值对大象、战车是扣掉的血（满血 1）
    public static float Struck(BodyDef b, MeleeDef m, float foot = .6f)
    {
        // 大象身上十下有七下只扎进厚肉（引擎 Phys.Muscle：3.3 倍难倒下）
        var t = Blow(m); if (b.Mount is Mount.Elephant or Mount.Chariot) { bool el = b.Mount == Mount.Elephant; float s = Scale(el ? 4000 : 500, el), body = Mean(t, b.Beast, Trunk, false, s, el ? 1 : 1.8f); if (el) body = .3f * body + .7f * Mean(t, b.Beast, Trunk, false, 3.3f * s); float leg = Mean(t, b.Beast, Leg, false, s, el ? 1 : 1.8f), crew = Shielded(b, t, OnFoot), top = m.Reach > 3 ? .25f : .08f; return el ? top * crew * .12f + (1 - top) * (.3f * leg * .6f + .7f * body) : .45f * crew * .4f + .55f * body * .5f; }
        if (b.Mount != Mount.Horse) return Shielded(b, t, OnFoot) * foot + Shielded(b, t, FromHorse) * (1 - foot); float horse = Mean(t, b.Beast, Trunk, false, Scale(500, false), 1.8f); return .85f * (foot * (.3f * horse + .7f * Shielded(b, t, VsRider)) + (1 - foot) * (.15f * horse + .85f * Shielded(b, t, OnFoot)));
    }
    static float Shielded(BodyDef b, in Threat t, float[] share)
    {
        float p = Mean(t, b.Man, share); if (b.Shield is not { } s) return p; float c = s.Cover > 0 ? s.Cover : MathF.Min(.75f, s.W * s.H * .9f), mm = t.Kind == Contact2.Edge ? s.E : t.Kind == Contact2.Point ? s.P : s.B, need = t.Kind == Contact2.Blunt ? t.E * .95f : EReq(t.Q, t.Dc, mm, Mild);
        c *= .8f; return p * (1 - c) + (t.E > need ? c * Mean(Less(t, need), b.Man, share) : 0);                 // 盾只挡正面和左边，十下里大约八下在这个范围
    }
    // 从正面飞来的箭、枪弹打在这个人（和马）身上，倒下的平均机会。盾按真实大小和位置挡住各个部位；slope 是落角正切
    static readonly (float y0, float y1, float x0, float x1)[] Zb = [(1.50f, 1.74f, 0, .10f), (1.42f, 1.50f, 0, .07f), (1.12f, 1.42f, 0, .17f), (.82f, 1.12f, 0, .17f), (.85f, 1.42f, .17f, .24f), (0, .82f, 0, .16f)];
    public static float Shot(BodyDef b, in Threat t, float slope = .15f)
    {
        float man = 0; for (int z = 0; z < 6; z++) man += Front[z] * Cover(b, t, z, slope); if (b.Mount != Mount.Horse) return man;
        float horse = Mean(t, b.Beast, [.05f, .1f, .55f, .1f, 0, .2f], false, Scale(500, false), 1.8f); return .85f * (.45f * man + .55f * horse);
    }
    static float Cover(BodyDef b, in Threat t, int z, float slope)
    {
        float p = At(t, b.Man, z); if (b.Shield is not { } s || t.Kind is Contact2.Rod or Contact2.Jet) return p; float w = s.W * .5f, H = s.H * .5f, lift = .35f * slope, cy = MathF.Max(H, 1.72f * .825f - H); bool round = MathF.Abs(s.W - s.H) < .02f; int n = 0, hit = 0; var q = Zb[z];
        for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) for (int side = -1; side <= 1; side += 2) { float x = side * (q.x0 + (q.x1 - q.x0) * (i + .5f) / 8) - .06f, y = q.y0 + (q.y1 - q.y0) * (j + .5f) / 8 + lift - cy; n++; if (round ? x * x + y * y < w * w : MathF.Abs(x) < w && MathF.Abs(y) < H) hit++; }
        float c = (float)hit / n, mm = t.Kind switch { Contact2.Edge => s.E, Contact2.Ball or Contact2.Blunt or Contact2.Fragment => s.B, _ => s.P }, need = EReq(t.Q, t.Dc, mm, Mild); return p * (1 - c) + (t.E > need && mm * .001f <= t.TBreak * t.Dc ? c * At(Less(t, need), b.Man, z) : 0);
    }

    // 命中率，physics.md 12.1：pa 的人真瞄着某个人（误差 sa），其余只把枪放平（误差 su，平均高 .05 弧度）
    // 靶子：正面 width 米、纵深 deep 米、左右有 fill 成被别的人填满；man 一个人多宽，H 多高，more 是打中第一个以后同一条线上后面平均还有几个人。skip 是打在前面地上弹起来再打中的
    public readonly record struct Mark(float H, float Man, float Width, float Deep, float Fill, float More);
    public static readonly Mark Line3 = new(1.72f, .42f, 31.2f, 3.15f, .80f, 1.10f), One = new(1.72f, .42f, .8f, 1, 0, 0), Squad = new(1.72f, .42f, 30, 1, .11f, 0);   // 三排横队，肩并肩 .78 米、前后 1.05 米，每个人都站歪一二十厘米，所以后排正好补上前排的空（和引擎真的开火对过）；空地上站着的一个人；一班人，9 个散在 30 米宽里，瞄的是其中一个，打偏了可能碰上别人
    static float Phi(float x) { float s = x < 0 ? -1 : 1, a = MathF.Abs(x) * .70710678f, t = 1 / (1 + .3275911f * a), e = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - .284496736f) * t + .254829592f) * t * MathF.Exp(-a * a); return .5f * (1 + s * e); }
    static float In(float a, float b, float s) => Phi(b / s) - Phi(a / s);
    public static float Part(WeaponDef w, float s, float up, float d, float slope, in Mark m, out float skip)
    {
        float sv = MathF.Sqrt(s * s + w.Sm * w.Sm) * d, sy = MathF.Sqrt(sv * sv + w.Er * w.Er * d * d * slope * slope) + .01f, one = In(-m.Man / 2, m.Man / 2, sv), all = In(-m.Width / 2, m.Width / 2, sv), side = .8f * MathF.Min(1, one + m.Fill * all * (1 - one)), ric = slope < .12f && !w.Ammo.Sticks ? .9f * M0.Clamp01(1.4f * (1 - 2.2f / (d * .244f))) : 0, h = m.H * .5f, c = up * d;
        skip = ric * side * In(-h - 1.7f - c, -h - c, sy); return side * In(-h - c, h + m.Deep * slope - c, sy);
    }
    public static float Hit(WeaponDef w, float d, float slope, in Mark m, out float skip) { float pa = Math.Clamp(w.Pa, 0, 1), a = Part(w, w.Sa, 0, d, slope, m, out float s1), b = Part(w, MathF.Max(w.Su, w.Sa), .05f, d, slope, m, out float s2); skip = pa * s1 + (1 - pa) * s2; return pa * a + (1 - pa) * b; }
    public static Threat Slow(Threat t, float k) { t.V *= k; t.E *= k * k; return t; }

    // 打中第一个人以后接着往后穿，一共平均放倒几个：后面还有 more 个人排在这条线上，每穿一个人少一截速度。箭、矛、射流、会炸的弹到第一个为止。和引擎 Phys.Line 一样
    public static float Line(Threat t, ArmourSet a, float more)
    {
        float r = Mean(t, a); if (t.Kind is Contact2.Point or Contact2.Edge or Contact2.Jet || t.Ammo?.Burst >= 0 || t.M <= 0) return r;
        for (int k = 0; k < 24 && more > .02f; k++) { float f = t.Dc < .06f ? MathF.Pow(.06f / t.Dc, .6f) : 1, b = FB / f, v2 = ((1 + b * t.V * t.V) * MathF.Exp(-2 * t.AFlesh * FA * FB / t.M * Thick24) - 1) / b; if (v2 < 625) break; t.V = MathF.Sqrt(v2); t.E = .5f * t.M * v2; r += MathF.Min(1, more) * Mean(t, a); more -= 1; }
        return r;
    }

    // 破片，physics.md 8.2：g 克、初速 v0，飞 r 米以后
    public static Threat Frag(float g, float v0, float r) { float c = MathF.Cbrt(g), v = v0 * MathF.Exp(-r / (42 * c)), d = .0051f * c; return new Threat { Kind = Contact2.Fragment, M = g * .001f, V = v, E = .0005f * g * v * v, Dc = d, Q = 3, CosT = 1, TBreak = 99, AFlesh = 1.5f * Area(d), Cut = 1 }; }
    public static float Kpa(float w, float r) { float z = MathF.Max(.5f, r / MathF.Cbrt(w)); return 84 / z + 270 / (z * z) + 700 / (z * z * z); }
}
