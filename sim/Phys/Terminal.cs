using System;

namespace Era.Sim;

public enum Layer : byte { Stopped, Ricochet, Through }
public struct Wound { public Outcome O; public float P, Dep; public bool Stopped; }                 // P 失去战斗力的机会；Dep 留在身体里的焦耳；Stopped 被护甲挡住了

// 打到东西以后的物理，全是纯函数：一条穿甲公式、软厚介质、伤口、钝伤、冲击波。见 docs/spec/physics.md 第 5、6、8、10 节
public static class Terminal
{
    public const float S0 = 1.79e9f, Mild = .80f, FleshA = 4e5f, FleshB = 2.2e-4f, Skin = 8;          // Mild：护甲表用的是低碳钢毫米；Skin：衣服和皮肤先吃掉 8 焦
    // 部位顺序：头 颈 胸 腹 臂 腿
    public static readonly float[] E50 = [50, 50, 180, 260, 600, 600], DeadShare = [.85f, .85f, .65f, .45f, .15f, .15f], Path = [.24f, .24f, .24f, .24f, .24f, .24f];      // 四肢细但有骨头，规格 6.2 的表就是一律按 24 厘米算的
    public static readonly float[] Front = [.065f, .025f, .18f, .17f, .17f, .39f];                    // 站着的人正面各部位占的面积
    public static readonly float[] OnFoot = [.13f, .05f, .26f, .14f, .22f, .20f], FromHorse = [.25f, .10f, .25f, .10f, .30f, 0], VsRider = [.04f, .01f, .10f, .10f, .05f, .40f]; // 近战打中哪里；打骑兵剩下的 .30 是打在马身上

    public static float Nx(Contact2 k) => k switch { Contact2.Ball => 1.6f, Contact2.Shot => 2.1f, _ => 1.3f }; // 斜着打的指数
    // 打穿 mm 毫米需要多少焦。s 是材料系数（轧制装甲 1），cos 是和法线夹角
    public static float EReq(float q, float dc, float mm, float s, float cos = 1, float n = 1.3f, float lo = .17f) => mm <= 0 ? 0 : S0 * s * q * MathF.Pow(dc, 1.55f) * MathF.Pow(mm * .001f, 1.45f) * (cos > .999f ? 1 : MathF.Pow(1 / MathF.Max(lo, cos), n));
    public static float Thick(float e, float q, float dc, float s) => e <= 0 ? 0 : 1000 * MathF.Pow(e / (S0 * s * q * MathF.Pow(dc, 1.55f)), 1 / 1.45f); // 反过来：能打穿几毫米
    // 有穿深表的炮弹从出膛穿深倒推形状系数，保证贴脸时正好等于表里的数
    public static float QOf(AmmoDef a) => a.Kind == Contact2.Shot && a.P0 > 0 ? .5f * a.M * a.V0 * a.V0 / (S0 * MathF.Pow(a.Dc, 1.55f) * MathF.Pow(a.P0 * .001f, 1.45f)) : a.Q > 0 ? a.Q : a.Kind switch { Contact2.Point => 1.35f, Contact2.Edge => 2.2f, Contact2.Ball => 2.6f, Contact2.Shot => 2.2f, Contact2.Fragment => 3, _ => 5 };
    public static float AfOf(AmmoDef a) => a.AFlesh > 0 ? a.AFlesh : a.Kind switch { Contact2.Point => a.Dc * .025f, Contact2.Edge => a.Dc * .05f, Contact2.Ball => 1.4f, Contact2.Fragment => 1.5f, _ => 1 } * (a.Kind <= Contact2.Edge ? 1 : C.PI * .25f * a.Dc * a.Dc);
    public static float RodP(AmmoDef a, float v) { float c = a.Vc > 0 ? a.Vc : 1150, x = c / MathF.Max(1, v), y = c / a.V0; return a.P0 * MathF.Exp(y * y - x * x); } // 长杆：速度掉了穿深掉得很快
    public static Threat Of(AmmoDef a, float v) => new() { Kind = a.Kind, V = v, M = a.M, E = .5f * a.M * v * v, Dc = a.Dc, Q = QOf(a), P = a.Kind switch { Contact2.Rod => RodP(a, v), Contact2.Jet => a.P0, _ => 0 }, CosT = 1, TBreak = a.TBreak, AFlesh = AfOf(a), Cut = a.Cut, Ammo = a };

    // 一层硬板。mm 是轧制装甲毫米；los：已经是沿弹道的厚度，不再算倾斜。穿过去就在 t 里留下剩余能量
    public static Layer Plate(ref Threat t, float mm, float s, float cos, bool los, ref Rand r)
    {
        if (t.Kind is Contact2.Rod or Contact2.Jet)
        {
            if (t.Kind == Contact2.Rod && cos < .208f) { t.E *= .5f; return Layer.Ricochet; }                    // 78 度以上才跳
            float d = los ? mm : mm / MathF.Max(.1f, cos); if (t.P < d) { t.E = 0; return Layer.Stopped; } float k = (t.P - d) / t.P; t.P -= d; if (t.Kind == Contact2.Rod) { t.E *= k; t.V *= MathF.Sqrt(k); } return Layer.Through;
        }
        if (t.Kind == Contact2.Shot && mm * .001f > .5f * t.Dc) { float a = MathF.Acos(Math.Clamp(cos, 0, 1)) * 57.29578f; if (r.F() < (a - 65) * .1f) { t.E *= .4f; return Layer.Ricochet; } }
        else if (t.Kind == Contact2.Shot && t.Ammo is { Graze: > 0 } g) { float el = MathF.Asin(Math.Clamp(cos, 0, 1)) * 57.29578f; if (el < g.Graze && r.F() < 1 - el / g.Graze) { t.E *= .6f; return Layer.Ricochet; } } // 擦着薄甲板划开一道口子又弹走
        if (mm * .001f > t.TBreak * t.Dc) { t.E = 0; return Layer.Stopped; }                                      // 弹体自己碎了
        float q = EReq(t.Q, t.Dc, mm, s, los ? 1 : cos, t.Ammo is { Nx: > 0 } x ? x.Nx : Nx(t.Kind), t.Ammo is { CosMin: > 0 } y ? y.CosMin : .17f) * (1 + .08f * r.Gauss()); if (t.E <= q) { t.E = 0; return Layer.Stopped; }
        Cut(ref t, t.E - q); return Layer.Through;
    }
    static void Cut(ref Threat t, float e) { if (t.E > 0) t.V *= MathF.Sqrt(e / t.E); t.E = e; }

    // 厚而软的东西（土、木头、砖石）：庞赛莱公式。小口径按尺寸效应变硬。返回能钻多深（米）
    public static float Depth(float m, float dc, float v, float a, float b) { float k = dc < .06f ? MathF.Pow(.06f / dc, .6f) : 1; return m / (2 * (C.PI * .25f * dc * dc) * a * b) * MathF.Log(1 + b / k * v * v); }
    // 穿过 t 米厚的墙。返回剩几成速度，0 是没穿过去
    public static float Pass(float m, float dc, float v, float a, float b, float t) { float d = Depth(m, dc, v, a, b); return d <= t ? 0 : MathF.Sqrt(MathF.Max(.02f, 1 - t / d)); }
    public static readonly (float a, float b) Earth = (3e6f, 1.2e-4f), Wood = (1.15e7f, 2e-5f), Stone = (4.4e7f, 1.5e-5f), Concrete = (9e7f, 1.2e-5f), Oak = (1.8e7f, 2e-5f); // Oak 是船壳：肋骨密排的橡木，比陆上的木墙硬。数是起步值，由海战损伤那一组按试验数据定

    // 穿过 L 米的肉。返回留下的焦耳，v 变成出来的速度，depth 是最深能到哪
    public static float Deposit(float m, float af, float dc, float L, ref float v, out float depth)
    {
        float k = dc < .06f ? MathF.Pow(.06f / dc, .6f) : 1, b = FleshB / k, c = 2 * af * FleshA * FleshB / m, e = .5f * m * v * v, q = 1 + b * v * v; depth = MathF.Log(q) / c; if (depth <= L) { v = 0; return e; }
        float o = MathF.Max(0, (q * MathF.Exp(-c * L) - 1) / b); v = MathF.Sqrt(o); return e - .5f * m * o;
    }
    public static float PInc(float e, Zone z, float scale = 1) => e <= 0 ? 0 : 1 - MathF.Exp(-.6931472f * MathF.Pow(e / (E50[(int)z] * scale), .7f));
    static float Blunt(float e, Zone z, float scale, float k) => e <= 0 ? 0 : 1 - MathF.Exp(-.6931472f * MathF.Pow(e / (k * E50[(int)z] * scale), 1.2f));
    static float Mm(ArmourSet a, Contact2 k, int z) => k switch { Contact2.Edge => a.E[z], Contact2.Ball or Contact2.Blunt => a.B[z], Contact2.Fragment => a.F[z], _ => a.P[z] };

    // 护甲以里的伤：箭和刀把劲全留在身体里（粗大的弩枪最多留 400 焦），弹丸按穿过的路程算
    static float Flesh(ref Threat t, Zone z, float path, out float depth)
    {
        float e = t.E - Skin; if (e <= 0) { t.E = 0; t.V = 0; depth = 0; return 0; }
        if (t.Kind == Contact2.Jet) { depth = 9; float j = t.P * 25; Cut(ref t, t.E * .5f); return j + t.E; }                                              // 射流加上弹体
        if (t.Kind <= Contact2.Edge || t.Kind == Contact2.Blunt && t.Ammo == null) { float d = MathF.Min(e, 400); depth = d / 150; Cut(ref t, e - d); return d; }   // 刃尖在肉里大约 150 牛的阻力：30 焦扎进 20 厘米，不到 6 焦只是皮外伤。PhysDb.Calc 的 Est 用同一条
        Cut(ref t, e); float v = t.V, L = Path[(int)z] * path, dep = Deposit(t.M, t.AFlesh, t.Dc, L, ref v, out depth); t.V = v; t.E = .5f * t.M * v * v; return dep;
    }

    // 打在身体的一个部位上。scale 体格（人 1，马 3.5，象 28），path 肉有多厚（人 1）。t 里留下穿出来以后的能量
    public static Wound Body(ref Threat t, ArmourSet a, Zone z, bool rear, float cos, float scale, float path, ref Rand r)
    {
        int k = (int)z; var w = default(Wound); float g = r.F(); bool on = a != null && g < (rear ? a.CoverRear[k] : a.Cover[k]), mace = t.Kind == Contact2.Blunt && t.Ammo == null; float mm = on ? Mm(a, t.Kind, k) : 0;
        if (on && mm > 0)
        {
            float q = mace ? float.MaxValue : t.Kind is Contact2.Rod or Contact2.Jet ? 0 : mm * .001f > t.TBreak * t.Dc ? float.MaxValue : EReq(t.Q, t.Dc, mm, Mild, cos, Nx(t.Kind)) * (1 + .08f * r.Gauss());
            if (t.E <= q)                                                                                       // 没打透：震伤
            {
                float d = a.DE[k] > 0 ? a.DE[k] : .3f, e = MathF.Max(0, t.E * (mace ? MathF.Max(.45f, d) : d) - a.Pad), p = Blunt(e, z, scale, 3), s = Blunt(e, z, scale, 1), x = r.F(); w.Stopped = true; w.P = p; w.Dep = e; w.O = x < p ? Outcome.Disabled : x < p + s * (1 - p) ? Outcome.Stunned : Outcome.None; t.E = 0; t.V = 0; return w;
            }
            Cut(ref t, t.E - q); t.P -= mm * Mild;
        }
        w.Dep = Flesh(ref t, z, path, out float depth); w.P = PInc(w.Dep * MathF.Max(1, t.Cut), z, scale); float y = r.F();
        if (depth < .04f) { w.O = y < w.P ? Outcome.Wounded : Outcome.None; w.P = 0; return w; }                              // 皮外伤
        w.O = y < w.P * DeadShare[k] ? Outcome.Dead : y < w.P ? Outcome.Disabled : y < w.P + .5f * (1 - w.P) && w.Dep > 0 ? Outcome.Wounded : Outcome.None; return w;
    }
    static float Hole(ref Threat t, Zone z, float scale, float path) { float e = Flesh(ref t, z, path, out float d); return d < .04f ? 0 : PInc(e * MathF.Max(1, t.Cut), z, scale); }
    // 不抽签的平均值：打中一下（各部位按 share 摊）把人放倒的机会。给选目标、近战基准和测试用
    public static float Mean(in Threat t, ArmourSet a, float[] share = null, bool rear = false, float scale = 1, float path = 1)
    {
        share ??= Front; float sum = 0, n = 0; bool mace = t.Kind == Contact2.Blunt && t.Ammo == null;
        for (int k = 0; k < 6; k++)
        {
            if (share[k] <= 0) continue; n += share[k]; var z = (Zone)k; var q = t; float bare = Hole(ref q, z, scale, path), c = a == null ? 0 : rear ? a.CoverRear[k] : a.Cover[k], mm = c > 0 ? Mm(a, t.Kind, k) : 0; if (mm <= 0) { sum += share[k] * bare; continue; }
            float need = mace || mm * .001f > t.TBreak * t.Dc ? float.MaxValue : t.Kind is Contact2.Rod or Contact2.Jet ? 0 : EReq(t.Q, t.Dc, mm, Mild), p; if (t.E <= need) { float d = a.DE[k] > 0 ? a.DE[k] : .3f; p = Blunt(MathF.Max(0, t.E * (mace ? MathF.Max(.45f, d) : d) - a.Pad), z, scale, 3); } else { q = t; Cut(ref q, t.E - need); p = Hole(ref q, z, scale, path); }
            sum += share[k] * (c * p + (1 - c) * bare);
        }
        return n > 0 ? sum / n : 0;
    }
    public static float Scale(float kg, bool elephant) => MathF.Pow(kg / 75, .66f) * (elephant ? 2 : 1);   // 牲口比人经打

    // 近战兵器：冲过去的速度让刺类兵器更狠，但受杆子和握力限制（grip 是能顶多远：手持 .08 米，抵着地 .15 米）
    public static Threat Blow(MeleeDef m, float close, float grip, float strength)
    {
        float e = m.E * strength; if (m.Kind == Contact2.Point && close > 0) { float c = close / 6, x = e * (1 + c * c), cap = m.FMax > 0 ? m.FMax * grip : 1e9f; if (m.EMax > 0) cap = MathF.Min(cap, m.EMax); e = MathF.Max(e, MathF.Min(x, cap)); }
        return new Threat { Kind = m.Kind, E = e, V = 8, M = e / 32, Dc = m.Dc, Q = m.Q > 0 ? m.Q : 2, CosT = 1, TBreak = 99, AFlesh = m.Dc * .025f, Cut = m.Cut > 0 ? m.Cut : 1 };
    }

    // 冲击波峰值千帕。r 米，w 是 TNT 千克（在地面炸先乘 1.6）
    public static float Kpa(float w, float r) { float z = MathF.Max(.5f, r / MathF.Cbrt(w)); return 84 / z + 270 / (z * z) + 700 / (z * z * z); }
    public static float Ramp(float x, float a, float b) => M0.Clamp01((x - a) / (b - a));
    // 破片：0 钢 1 铸铁 2 大口径炮弹（多百克以上的大块，估）。每档的比例、克、初速
    static readonly (float n, float g, float v)[][] Sets = [[(.60f, .5f, 1100), (.32f, 3, 1000), (.08f, 15, 850)], [(.30f, 4, 330), (.45f, 20, 300), (.25f, 90, 260)], [(.60f, 6, 1000), (.32f, 60, 900), (.08f, 500, 750)]];
    public static Threat Frag(byte set, bool small, float r, float x) // 抽一块飞了 r 米的破片，x 是 0..1 的随机数
    {
        var s = Sets[set == 0 ? 0 : set == 2 ? 2 : 1]; int k = small || x < s[0].n ? 0 : x < s[0].n + s[1].n ? 1 : 2; float c = MathF.Cbrt(s[k].g), v = s[k].v * MathF.Exp(-r / (42 * c)), m = s[k].g * .001f, d = .0051f * c;
        return new Threat { Kind = Contact2.Fragment, M = m, V = v, E = .5f * m * v * v, Dc = d, Q = 3, CosT = 1, TBreak = 99, AFlesh = 1.5f * C.PI * .25f * d * d, Cut = 1 };
    }

    // 撞人：M 是撞的一方多重，v 相对速度，braced 后面撑着几排。返回被撞的人得到的速度、被撞倒的机会、直接撞死撞残的机会；left 是撞的一方剩下的速度
    public static float Impact(float M, float v, float braced, out float down, out float dead, out float left)
    {
        float me = 80 * (1 + .8f * MathF.Min(6, braced)), dv = 1.2f * v * M / (M + me); down = 1 / (1 + MathF.Exp(-(dv - 3) / .8f)); dead = 1 / (1 + MathF.Exp(6.9f - .09f * dv * 3.6f)); left = v * M / (M + .8f * me); return dv;
    }
}
