using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 木船的船壳是一条条船板钉在一根根肋骨上。这里按船型记下板多厚、肋骨多粗多密、隔多远板才重新吃上力，和整条船身当一根梁能扛多大的弯矩。
// 所有年代的木船都用这一套：五十桨船和战列舰的差别只在板厚、肋骨和接法
public sealed class Timber
{
    public const int Rows = 8;                                                                   // 每舷从龙骨到舷缘分八条
    public readonly int N; public readonly float Dz, T, Sf, Wf, Rec, Rho, Sever; readonly HullDef _h; // 分几站、一站多长；板厚；肋骨隔多远、多宽（0 没有肋骨）；断了的板隔多远才重新吃上力；木头密度；拦腰切断要多少焦
    public readonly float[] W, X, Y, M0, Safe; readonly float[] _top; readonly float _keel, _deck;     // 每站每条板多宽、中心坐标；完好时的抗弯（相对）；完好时能扛几倍设计浪
    public readonly float SpanM, BendKpa;
    public readonly float[] Gauge, SideArea, Beam; // 船板逐排厚度、单舷木料截面积、水线宽度
    static readonly ConditionalWeakTable<HullDef, Timber> _all = []; public static Timber Of(HullDef h) => _all.GetValue(h, q => new Timber(q));

    // 造法。肋骨间距、宽（米），接缝的恢复长度，接头效率，密度（千克每立方米），湿木头的抗弯（兆帕，约是干木头的六成五）
    static (float sf, float wf, float rec, float e, float rho, float mor) Built(ShipType t, float skin) => (t.Pegged ? Fam.Ancient : t.Fam) switch
    {
        Fam.Reed => (9, 0, 2.5f, .5f, 250, 8),                                                     // 苇捆：没有肋骨，靠绳子扎紧；抗弯是估的
        Fam.Canoe => (9, 0, .6f, .9f, 500, 45), Fam.Raft => (1.5f, .15f, 1.5f, .3f, 450, 45),            // 独木舟是整根木头
        Fam.Long => (.9f, .11f, .8f, .5f, 700, 60),                                                // 斯库勒莱乌 2 号、5 号：肋骨隔 0.7 到 0.95 米，橡木板 2.5 厘米上下，铁铆钉隔 17 厘米左右
        Fam.Cog => (.5f, .2f, .8f, .45f, 700, 60),                                                 // 不来梅柯克船：橡木板 5 厘米，粗肋骨
        Fam.Junk or Fam.Tower or Fam.Fang => (1.5f, .10f, 1, .4f, 550, 45),                         // 泉州湾宋船：十二道隔舱板，杉木板两三层
        Fam.Japan => (1.8f, .15f, 1.2f, .4f, 450, 45),                                             // 日本船没有肋骨，靠横梁，杉木、桧木厚板
        Fam.Galley => (.45f, .12f, .9f, .4f, 650, 55),                                             // 威尼斯桨帆船：肋骨密而细
        Fam.Ancient => (t.Key.StartsWith("eg_") ? 9 : .45f, t.Key.StartsWith("eg_") ? 0 : .085f, .9f, .25f, 560, 50), // 凯里尼亚、奥林匹亚斯号：松木板 3.7 到 4 厘米，榫卯加木钉，肋骨宽 8 厘米上下，板和板之间全靠榫头传力，接头效率低；埃及海船（胡夫船、加瓦西斯港的船板）没有肋骨和龙骨，全靠厚板互相卡住
        _ => (Math.Clamp(1.25f * skin, .35f, .85f), Math.Clamp(.55f * skin, .08f, .36f), 1, .4f, 750, 60),    // 近代橡木船：胜利号一根肋骨连空当约 0.75 米，肋骨宽约 0.35 米
    };
    Timber(HullDef h)
    {
        _h = h; var t = h.T; N = Math.Clamp((int)(h.L / .9f), 12, 40); Dz = h.L / N; T = Math.Clamp(h.Skin, .02f, .9f); (Sf, Wf, Rec, float e, Rho, float mor) = Built(t, T); W = new float[N]; Y = new float[N * Rows]; M0 = new float[N]; Safe = new float[N]; _top = new float[N];
        // 横向承压的跨度是相邻肋骨的间距，沿木纹恢复传力的距离不能当作额外的肋骨。
        // 没肋骨的靠相邻接缝传力。简支板在均布压力下最大弯应力 3 p l² / (4 t²)。
        SpanM = Wf > 0 ? Sf : Rec;
        BendKpa = 4000f / 3 * mor * e * (T / SpanM) * (T / SpanM);
        X = new float[Y.Length]; Gauge = new float[Y.Length]; SideArea = new float[N]; Beam = new float[N];
        _keel = Wf <= 0 ? 0 : 2 * T * MathF.Max(.12f, T); _deck = t.Fb < 2.4f ? 0 : .8f * h.B * MathF.Min(.1f, .4f * T + .02f); float girth = 0; Span<float> gx = stackalloc float[25], gy = stackalloc float[25], gs = stackalloc float[25];
        for (int i = 0; i < N; i++)
        {
            float z = Z(i), x0 = 0, s = 0;
            Beam[i] = MathF.Max(.01f, 2 * h.HalfAt(z, 0));
            // 楼台、舷墙和上层建筑不等于通长的厚船板。纵向承力截面止于连续的舷板上沿。
            float upper = h.Fb;
            foreach (ref readonly var p in h.Plates.AsSpan())
                if (p.Place == ArmourAt.Upper && p.Z0 <= z && z <= p.Z1 && p.Steel >= 0 && SeaDb.Get.Steels[p.Steel].Wood)
                    upper = MathF.Max(upper, p.Y1);
            float top = _top[i] = MathF.Max(.2f, MathF.Min(h.DeckY(z), upper));
            for (int k = 0; k <= 24; k++) { float y = -h.Dr + (top + h.Dr) * k / 24, x = h.HalfAt(z, y); s += k == 0 ? x : MathF.Sqrt((x - x0) * (x - x0) + (top + h.Dr) * (top + h.Dr) / 576); x0 = gx[k] = x; gy[k] = y; gs[k] = s; }
            W[i] = MathF.Max(.05f, s / Rows); girth = MathF.Max(girth, 2 * s);
            for (int j = 0; j < Rows; j++)
            {
                float want = (j + .5f) * s / Rows; int k = 0; while (k < 23 && gs[k + 1] < want) k++;
                float f = (want - gs[k]) / MathF.Max(1e-4f, gs[k + 1] - gs[k]);
                X[i * Rows + j] = want <= gs[0] ? want : M0Mix(gx[k], gx[k + 1], f);
                Y[i * Rows + j] = M0Mix(gy[k], gy[k + 1], f);
                float plate = Gauge[i * Rows + j] = Thickness(z, Y[i * Rows + j]);
                SideArea[i] += W[i] * plate;
            }
        }
        float load = t.Fixed ? 1 : h.Mass * 9810 * h.L / 35; for (int i = 0; i < N; i++) { M0[i] = Bend(i, null, out float c); float u = 2 * Z(i) / h.L; Safe[i] = Math.Clamp(M0[i] * mor * 1e6f * e / MathF.Max(1, load * MathF.Max(.15f, 1 - u * u)), 1.6f, 12); }   // 设计浪：船长二十分之一高的浪托着中间，弯矩约是排水量乘船长除以三十五（造船手册的老算法）；开得出海的船至少留六成余地
        Seats(); Sever = 1.5f * .5f * girth * 5e6f * T;                                                      // 沿船身一圈撕开半米宽的一条缝，龙骨、肋骨再添一半；每立方米木头撕碎要五百万焦，和 Keel.Tough 同一个数
    }
    // 与弹道读同一张船板表。没有单列的水下及底部仍用船壳基准厚度。
    public float Thickness(float z, float y)
    {
        foreach (ref readonly var p in _h.Plates.AsSpan())
            if (p.Place is ArmourAt.Side or ArmourAt.Upper && p.Z0 <= z && z <= p.Z1 && p.Y0 <= y && y <= p.Y1
                && p.Mm > 0 && p.Steel >= 0 && SeaDb.Get.Steels[p.Steel].Wood) return p.Mm * .001f;
        return T;
    }
    // 人坐在、站在多高的地方：桨手一支桨一个座位（一支桨几个人划的算几份），胸口和桨柄一样高，脚在下面七十五厘米；别的人站在甲板上，没有甲板的站在船舷里面
    const float Bin = .1f; readonly float[] _wide = new float[64], _num = new float[64]; float _low; public float Tall { get; private set; } // 从最低的脚往上每十厘米一格：那个高度上一共多宽的身子、几个人；最高的头离水多高
    void Seats()
    {
        var t = _h.T; int n = _h.OarP.Length; float each = n > 0 ? t.Rowers / (float)n : 0, rest = MathF.Max(0, t.Crew - each * n), deck = _h.DeckY(0), high = -9; _low = -_h.Dr; foreach (ref readonly var q in _h.OarP.AsSpan()) { Man(q.P.Y - .75f, each, true); high = MathF.Max(high, q.P.Y); }
        Man(deck - high > .4f ? deck : deck - .85f, rest, false); float k = .8f / (.72f * _h.L * _h.B); for (int i = 0; i < _wide.Length; i++) { if (_num[i] > 0) Tall = _low + (i + 1) * Bin; _wide[i] *= k; _num[i] *= k; } // 八成：座位之间有空当，人不是一直挺直的
        void Man(float foot, float men, bool sit) { for (int i = 0; i < _wide.Length; i++) { float h = _low + (i + .5f) * Bin - foot; if (h < 0 || h > (sit ? 1.3f : 1.7f)) continue; _num[i] += men; _wide[i] += men * (sit ? h < .35f ? .3f : h < 1 ? .45f : .3f : h < .8f ? .3f : h < 1.4f ? .45f : .2f); } }
    }
    public float Crowd(float y, float D) { int i = (int)MathF.Floor((y - _low) / Bin); return (uint)i < _wide.Length ? _wide[i] + _num[i] * D : 0; }
    static float M0Mix(float a, float b, float k) => a + (b - a) * Math.Clamp(k, 0, 1);
    public float Z(int i) => ((i + .5f) / N - .5f) * _h.L; public int At(float z) => Math.Clamp((int)((z / _h.L + .5f) * N), 0, N - 1);
    public int Row(int i, float y) { int b = 0; float d = 1e9f; for (int j = 0; j < Rows; j++) { float q = MathF.Abs(Y[i * Rows + j] - y); if (q < d) { d = q; b = j; } } return b; }
    // 第 i 站还剩多大的抗弯（截面模数，立方米）。一条板断了，前后 Rec 以内都使不上全劲；肋骨断了板子会鼓，再打折
    public float Bend(int i, Planking s, out float c)
    {
        // 两侧接头都被扯开后，脱开的龙骨和甲板不能再与船舷合成一根梁。
        float a = 0, q = 0, ii = 0, top = _top[i];
        for (int j = 0; j < Rows; j++)
        {
            float l = s == null ? 1 : s.Left(i, 0, j), r = s == null ? 1 : s.Left(i, 1, j);
            int row = i * Rows + j;
            float y = Y[row], m = W[i] * Gauge[row] * (l + r);
            a += m; q += m * y; ii += m * y * y;
            // 肋骨折断会使舷板失稳，不能再把同一折减扣到通长的龙骨和甲板梁上。
            if (j == 0) { float keel = _keel * (s?.Tied(i, j) ?? 1); a += keel; q -= keel * _h.Dr; ii += keel * _h.Dr * _h.Dr; }
            if (j == Rows - 1 && _deck > 0)
            {
                float deck = _deck * MathF.Min(1, 2 * X[row] / _h.B) * (s?.Tied(i, j) ?? 1);
                a += deck; q += deck * top; ii += deck * top * top;
            }
        }
        if (a < 1e-6f) { c = 1; return 0; } float na = q / a; c = MathF.Max(top - na, na + _h.Dr); return MathF.Max(0, ii - a * na * na) / MathF.Max(.1f, c);
    }
}

// 一条木船的壳坏成什么样
public sealed class Planking(Timber t)
{
    public readonly Timber K = t; public readonly float[] Cut = new float[t.N * Timber.Rows * 2], Rib = new float[t.N * 2]; public bool Any, Dirty; public int Breaks; public float Worst = 1; public readonly float[] At = [9, 9, 9]; // 每站每条板断了几成；每站左右肋骨断了几成；断了几处、断在哪（船长几成）；最弱的一站还剩几成
    public readonly float[] Joint = new float[t.N * 2]; // 横向冲击扯开的接头，左右舷分开记
    public static int Of(int i, int side, int j) => (i * 2 + side) * Timber.Rows + j;
    public float Tied(int i, int row) => MathF.Max((1 - Cut[Of(i, 0, row)]) * (1 - Joint[2 * i]),
                                                  (1 - Cut[Of(i, 1, row)]) * (1 - Joint[2 * i + 1]));
    public float Left(int i, int side, int j)
    {
        // 相邻站的边缘就在本站旁边，恢复长度不足一整站时仍有一部分接头在分担拉力。
        int n = (int)MathF.Ceiling(K.Rec / K.Dz);
        float cut = 0, rib = 0, joint = 0;
        for (int k = Math.Max(0, i - n); k <= Math.Min(K.N - 1, i + n); k++)
        {
            float f = 1 - MathF.Abs(k - i) * K.Dz / (K.Rec + K.Dz);
            cut = MathF.Max(cut, Cut[Of(k, side, j)] * f);
            rib = MathF.Max(rib, Rib[k * 2 + side] * f);
            joint = MathF.Max(joint, Joint[k * 2 + side] * f);
        }
        return MathF.Max(0, 1 - cut) * (1 - .4f * rib) * (1 - joint);
    }
    // 撞碎一跨船板后，过载会沿着肋骨拉开纵向接头。只用这一舷实际留下的动量和能量，
    // 不把穿出去的弹丸还带着的动能算进来。这里的质量是局部受冲击板和相交肋骨的估计。
    public void Impact(int i, int side, float push, float energy, float wide, float gauge, float ribs)
    {
        // 先被冲出的木塞向周围扩散约一板厚，短促的冲击不能让整跨板瞬间同速。
        // 肋骨稀疏时原来反而要加速更多木头，变相让无肋船比有肋船更抗打。
        float mass = K.Rho * wide * (gauge * MathF.Min(wide, K.SpanM) + ribs * K.Wf * K.Wf);
        float work = MathF.Min(energy, push * push / (2 * mass));
        // 先扯开受击板这一排，剩下的功才能沿肋骨向上下扩展。断口两头各有一段接头传力。
        // 一次不够扯开整舷，也要扣掉这次已经破坏的接头，供下一发和波浪使用。
        float local = 11e3f * K.W[i] * gauge * K.Rec;
        float limit = 2 * 11e3f * K.SideArea[i] * K.Rec;
        float f = Math.Clamp((work - local) / MathF.Max(1, limit - local), 0, 1);
        if (f <= 0) return;
        ref float joint = ref Joint[2 * i + side];
        joint = MathF.Min(1, joint + f);
        Any = Dirty = true;
    }
    // 从 (z, y) 这一点起，前后各 hz 米、上下各 hy 米的板子断了 f 成
    public void Tear(float z, float y, int side, float hz, float hy, float f = 1)
    {
        Any = Dirty = true; int a = K.At(z - hz), b = K.At(z + hz); for (int i = a; i <= b; i++) for (int j = 0; j < Timber.Rows; j++) { float d = MathF.Abs(K.Y[i * Timber.Rows + j] - y), w = K.W[i], over = MathF.Min(1, (hy + w * .5f - d) / MathF.Min(w, 2 * hy + 1e-3f)); if (over <= 0) continue; ref float c = ref Cut[Of(i, side, j)]; c = 1 - (1 - c) * (1 - f * MathF.Min(over, 1) * MathF.Min(1, 2 * hy / w)); }
    }
    public bool Free(float z) { for (int q = 0; q < Breaks; q++) if (MathF.Abs(At[q] - z) < .3f) return false; return true; } // 离断过的地方够远，还能再断
    // 整圈都伤了 f 成（爆炸震开的）
    public void Loose(float z, float f) { if (f <= 0) return; Any = Dirty = true; int i = K.At(z); for (int j = 0; j < Timber.Rows * 2; j++) { ref float c = ref Cut[i * Timber.Rows * 2 + j]; c = 1 - (1 - c) * (1 - f); } }
    // z 前后 half 米以内的肋骨被切掉。打没打着看肋骨的真实位置；返回断了几根
    public float Ribs(float z, int side, float half)
    {
        if (K.Wf <= 0) return 0; float n = 0; for (int k = (int)MathF.Floor((z - half) / K.Sf); k <= (int)MathF.Ceiling((z + half) / K.Sf); k++) { float over = MathF.Min(z + half, k * K.Sf + K.Wf * .5f) - MathF.Max(z - half, k * K.Sf - K.Wf * .5f); if (over <= 0) continue; float f = MathF.Min(1, over / K.Wf); if (f > .5f) f = 1; ref float r = ref Rib[K.At(k * K.Sf) * 2 + side]; float share = MathF.Min(1, K.Sf / K.Dz); r = 1 - (1 - r) * (1 - f * share); n += f; Any = Dirty = true; }
        return n;
    }
}

public sealed partial class SeaDamage
{
    // 敞口桨船里，弹在离水 y 米高的地方走一米碰到几个人
    // 弹从 p−v/2 飞到 p+v/2，一路上每米碰到几个人：高低差着几层人的，沿路取八处平均
    static float Benches(SeaShip s, Vector3 p, Vector3 v, float D) { float k = 0; for (int i = 0; i < 8; i++) k += s.Dmg.Shell.K.Crowd(p.Y + v.Y * ((i + .5f) / 8 - .5f), D); return k / 8 * (s.Men.Fit + s.Deck.Sum()) / MathF.Max(1, s.Men.All); }
    // 实心弹、石弹穿过木船壳。厚橡木会合拢，洞比弹还小；薄板的背面崩开一圈，板子顺着木纹劈开一截，两道裂口中间那条从当中折断、掀掉（两头还连着，算一半）。返回真正的洞多大（平方米）
    float Board(SeaShip s, in Harm h, int c, SeaOut o)
    {
        var w = s.Dmg.Shell; if (w == null || h.D <= .02f || h.B <= 0 || h.Ammo < 0 && h.A > .3f) return h.A;
        var k = w.K; bool exit = (h.Flag & HarmF.Exit) != 0;
        float D = h.D, n = MathF.Max(1, MathF.Round(h.A / (.5f * Pi4s * D * D)));
        float gauge = k.Thickness(h.P.Z, h.P.Y), thin = 1 - Terminal.Ramp(gauge / D, .5f, 2);
        float tall = D + (exit ? 1.6f : .3f) * gauge * thin;
        // 薄板单发贯通，只有口子里能放下的圆才允许后弹穿过。裂纹、合拢的厚板和弹束都不算敞口。
        float single = Pi4s * D * D * (exit ? .5f : .25f);
        bool clear = h.Ammo >= 0 && thin == 1 && MathF.Abs(h.A - single) < .01f * single;
        if (clear && s.Dmg.ClearPath(h.P, D * .5f)) return 0;
        int side = h.P.X >= 0 ? 0 : 1, i = k.At(h.P.Z);
        // 弹丢掉的动量给了船板：板子被带着往外甩，劈开、弯断要吃掉这些动能。每平方米新裂口 300 焦（木材顺纹断裂能），弯断前每立方米存 1.1 万焦
        float push = h.B / MathF.Max(20, h.C), wide = MathF.Max(MathF.Min(.25f, k.W[i]), D + 2 * gauge);
        float splitCost = 4 * gauge * 300 + 11e3f * wide * gauge;
        float len = MathF.Max(D, MathF.Min(6, push / MathF.Sqrt(2 * k.Rho * wide * gauge * splitCost)));
        float remaining = 1 - w.Cut[Planking.Of(i, side, k.Row(i, h.P.Y))];
        w.Tear(h.P.Z, h.P.Y, side, D * .5f, tall * .5f);
        // 裂口沿木纹往两头收窄。原来只在弹心前后各一厘米记损伤，画面上的长裂口在模拟里并不存在。
        if (thin > 0 && len > D)
        {
            for (int q = k.At(h.P.Z - len * .5f); q <= k.At(h.P.Z + len * .5f); q++)
            {
                float gap = MathF.Abs(k.Z(q) - h.P.Z) - k.Dz * .5f;
                if (gap <= D * .5f || gap >= len * .5f) continue;
                w.Tear(k.Z(q), h.P.Y, side, 0, tall * .5f, thin * .5f * (len - 2 * gap) / (len - D));
            }
        }
        float ribs = w.Ribs(h.P.Z, side, D * .5f);
        float transverse = MathF.Abs(h.V.X);
        w.Impact(i, side, push * transverse * remaining * thin, MathF.Max(0, h.B - len * splitCost), wide, gauge, ribs);
        float axis = tall + .5f * MathF.Max(0, len - D);
        float area = M0.Mix(h.A, n * Pi4s * tall * axis, thin);
        if (clear)
        {
            float circle = MathF.Min(area, Pi4s * tall * tall);
            area -= circle - s.Dmg.OpenSkin(h.P, circle, c);
        }
        int reportedRibs = 0;
        if (thin > .05f)
        {
            // 同一条抽样弹道可代表多颗弹。面积账仍按整束，画面只在实际命中点画一颗的口子。
            // 入、出舷的原始漏口系数不同，不能直接用上面的等效孔数 n 去除。
            float opening = h.A > single ? M0.Mix(single, Pi4s * tall * axis, thin) : area;
            reportedRibs = (int)ribs;
            ref var e = ref o.Say(EvT.Planks, h.P, s.Id, c, reportedRibs, len, tall);
            e.V = h.V; e.Fac = h.Fac;
            e.PlankKind = PlankKind.Shot; e.PlankArea = MathF.Min(area, opening);
        }
        return area + Cave(s, w, i, side, h, o, reportedRibs);
    }
    const float Pi4s = MathF.PI * .25f;
    // 爆心在船内时两舷分别承压，在船外时对舷有遮挡。以各块板的实际位置取压，
    // 由失去承载的板估算漏口。每舷只报一个破口，避免再叠加原来的等效圆洞。
    bool BlastBoards(SeaShip s, in Harm h, SeaOut o, float cb, bool outside, bool deck)
    {
        var w = s.Dmg.Shell;
        if (w == null || !(cb > 0)) return false;
        var k = w.K;
        float reach = 3 * cb, gap = outside ? MathF.Max(0, h.C) : 0;
        // 外观仍是一片破口，进水却要分摊给口子跨过的各舱。水下、水上分开，避免把水下的洞平均到水面之上。
        Span<Vector4> openings = stackalloc Vector4[2 * s.CN];
        bool any = false;
        for (int side = 0; side < 2; side++)
        {
            int sign = side == 0 ? 1 : -1;
            if (outside && !deck && h.P.X * sign < 0) continue;
            openings.Clear();
            float area = 0, y0 = 1e6f, y1 = -1e6f, z0 = 1e6f, z1 = -1e6f, count = 0;
            Vector3 center = default;
            for (int i = k.At(h.P.Z - reach); i <= k.At(h.P.Z + reach); i++)
            {
                float z = k.Z(i), worst = 0;
                for (int j = 0; j < Timber.Rows; j++)
                {
                    int b = i * Timber.Rows + j;
                    var p = new Vector3(sign * k.X[b], k.Y[b], z);
                    float distance = outside && h.V.LengthSquared() > 0 ? Vector3.Distance(p, h.P + h.V) : Vector3.Distance(p, h.P) + gap;
                    if (distance >= reach) continue;
                    // 脉冲很短，超压越过静载极限才开始劈开，升到两倍时整条板都不再传力（估）。
                    float load = Terminal.Kpa(h.A, distance) * (outside ? .5f : 1);
                    // 断了一道横撑后，相邻两跨变为一跨。每排用本身的厚度算弯曲极限。
                    float ratio = k.Gauge[b] / (k.T * (1 + w.Rib[2 * i + side]));
                    float f = Math.Clamp(load / (k.BendKpa * ratio * ratio) - 1, 0, 1);
                    if (f <= 0) continue;
                    any = true; // 已经炸空的地方也不能退回等效圆洞再漏一次
                    ref float cut = ref w.Cut[Planking.Of(i, side, j)];
                    float loss = f * (1 - cut);
                    if (loss <= 0) continue;
                    cut += loss;
                    float hole = loss * k.Dz * k.W[i] * .6f; // 同等效圆洞，碎木还挂住约四成
                    center += p * hole; area += hole;
                    int comp = Near(s.H, p);
                    openings[2 * comp + (p.Y > 0 ? 1 : 0)] += new Vector4(p, 1) * hole;
                    if (loss == 1)
                    {
                        // 整板脱开时仍要给残留的碎木留出余地。局部破损不登记为可通行。
                        float shortSide = MathF.Min(k.W[i], k.Dz);
                        s.Dmg.OpenSkin(p, .6f * Pi4s * shortSide * shortSide, comp);
                    }
                    y0 = MathF.Min(y0, p.Y - k.W[i] * .5f); y1 = MathF.Max(y1, p.Y + k.W[i] * .5f);
                    z0 = MathF.Min(z0, z - k.Dz * .5f); z1 = MathF.Max(z1, z + k.Dz * .5f);
                    worst = MathF.Max(worst, f);
                }
                if (worst < .5f) continue;
                count += w.Ribs(z, side, k.Dz * .5f * worst);
                float clear = 1;
                for (int j = 0; j < Timber.Rows; j++) clear = MathF.Min(clear, w.Cut[Planking.Of(i, side, j)]);
                w.Joint[i * 2 + side] = MathF.Max(w.Joint[i * 2 + side], clear);
            }
            if (area < 1e-5f) continue;
            w.Any = w.Dirty = true;
            center /= area;
            int c = Near(s.H, center);
            for (int n = 0; n < openings.Length; n++)
            {
                Vector4 v = openings[n];
                if (v.W > 1e-5f) Leak(s, n / 2, new Vector3(v.X, v.Y, v.Z) / v.W, v.W, 1, area > .3f);
            }
            s.Tally.Holes += area;
            ref var ev = ref o.Say(EvT.Planks, center, s.Id, c, (int)count, z1 - z0, y1 - y0);
            ev.V = new Vector3(outside ? -sign : sign, 0, 0); ev.Fac = h.Fac;
            ev.PlankKind = PlankKind.Blast; ev.PlankArea = area;
        }
        return any;
    }
    // 挨在一起的几条板都断了，肋骨也没了，中间那一片就整块掉下来
    float Cave(SeaShip s, Planking w, int i, int side, in Harm h, SeaOut o, int shotRibs)
    {
        var k = w.K;
        int lo = Math.Max(0, i - 1), hi = Math.Min(k.N - 1, i + 1);
        int row = k.Row(i, h.P.Y), a = row, b = row;
        float C1(int j)
        {
            float m = 0;
            for (int q = lo; q <= hi; q++) m += w.Cut[Planking.Of(q, side, j)];
            return m;
        }
        while (a > 0 && C1(a - 1) > .55f) a--;
        while (b < Timber.Rows - 1 && C1(b + 1) > .55f) b++;
        float rib = 0;
        for (int q = lo; q <= hi; q++) rib = MathF.Max(rib, w.Rib[q * 2 + side]);
        if (b - a + 1 < (k.Wf <= 0 || rib > .4f ? 2 : 3) || C1(row) < .8f) return 0;

        // 脱板的重心由这次失去的板材决定。最后击中的小孔可能靠近边缘，甚至只在其中一排。
        float was = 0, all = 0, weight = 0;
        Vector3 center = default;
        for (int q = lo; q <= hi; q++)
            for (int j = a; j <= b; j++)
            {
                ref float c = ref w.Cut[Planking.Of(q, side, j)];
                was += c; all++;
                int cell = q * Timber.Rows + j;
                float lost = MathF.Max(0, .97f - c) * k.W[q];
                center += new Vector3(side == 0 ? k.X[cell] : -k.X[cell], k.Y[cell], k.Z(q)) * lost;
                weight += lost;
                c = MathF.Max(c, .97f);
            }
        if (was / all > .9f) return 0;
        float len = 2 * k.Dz, tall = (b - a + 1) * k.W[i];
        float area = len * tall * (1 - was / all) * .7f;
        int ribs = (int)w.Ribs(h.P.Z, side, k.Dz);
        center /= weight;
        ref var e = ref o.Say(EvT.Planks, center, s.Id, Near(s.H, center), Math.Max(0, ribs - shotRibs), len, tall);
        e.V = h.V; e.Fac = h.Fac;
        e.PlankKind = PlankKind.Cave; e.PlankArea = area;
        return area;
    }
    // 大口子（撞击、爆炸、礁石）：half 前后各几米、tall 上下各几米
    void Smash(SeaShip s, Vector3 p, float half, float tall, SeaOut o, byte fac, Vector3 v)
    {
        var w = s.Dmg.Shell; if (w == null) return;
        int side = p.X >= 0 ? 0 : 1;
        w.Tear(p.Z, p.Y, side, half, tall);
        float n = w.Ribs(p.Z, side, half);
        ref var e = ref o.Say(EvT.Planks, p, s.Id, -1, (int)n, 2.6f * half + .4f, 2 * tall);
        e.V = v; e.Fac = fac;
        e.PlankKind = PlankKind.Smash; e.PlankArea = 4 * half * tall;
    }

    // 舱里的水往下压，增加的浮力沿水线面分布。求沉降和纵倾两项，使新增载荷的合力、合力矩为零。
    // 对净载荷沿船长积分两次，得到各站相对设计浪的弯矩。分子分母都用吨·米，重力加速度抵消。
    static void FloodMoment(SeaShip s, Timber k, Span<float> load)
    {
        load.Clear();
        if (s.F.Flood <= .001f || s.F.Broken) return;
        float L = s.H.L;
        for (int c = 0; c < s.CN; c++)
        {
            float mass = s.Comps[c].Water;
            if (mass <= 0) continue;
            ref readonly var comp = ref s.H.Comps[c];
            float lo = MathF.Max(-.5f * L, comp.Z0), hi = MathF.Min(.5f * L, comp.Z1);
            if (hi <= lo) continue;
            for (int i = k.At(lo); i <= k.At(hi); i++)
            {
                float z = k.Z(i);
                float span = MathF.Min(hi, z + .5f * k.Dz) - MathF.Max(lo, z - .5f * k.Dz);
                load[i] += mass * MathF.Max(0, span) / (hi - lo);
            }
        }
        float w = 0, wz = 0, wzz = 0, mass0 = 0, mz = 0;
        for (int i = 0; i < k.N; i++)
        {
            float z = k.Z(i), beam = k.Beam[i];
            w += beam; wz += beam * z; wzz += beam * z * z;
            mass0 += load[i]; mz += load[i] * z;
        }
        float trim = (w * mz - wz * mass0) / MathF.Max(.001f, w * wzz - wz * wz);
        float heave = (mass0 - trim * wz) / w, shear = 0, moment = 0, design = s.Mass0 * L / 35;
        for (int i = 0; i < k.N; i++)
        {
            float z = k.Z(i), u = 2 * z / L, force = load[i] - k.Beam[i] * (heave + z * trim);
            moment += k.Dz * shear;
            load[i] = MathF.Abs(moment + force * k.Dz * .125f) / MathF.Max(.001f, design * MathF.Max(.15f, 1 - u * u));
            shear += force;
        }
    }

    // 船身当一根梁：浪托着、水压着，剩下的板子撑不撑得住。断过一回还可以再断，最多断三处
    void Girder(SeaShip s, SeaOut o)
    {
        var w = s.Dmg.Shell;
        if (w == null || !w.Any || s.S == SState.Sunk || s.T.Fixed || w.Breaks >= 3 || !w.Dirty && (B.Tick + s.Id) % 20 != 0) return;
        w.Dirty = false; var k = w.K;
        float L = s.H.L, hs = B.Env.Waves.Hs, low = 1;
        float wave = .3f + .7f * MathF.Min(1.3f, hs / MathF.Max(.3f, L / 20));
        if (w.Breaks > 0) wave *= .5f;
        Span<float> margin = stackalloc float[k.N];
        FloodMoment(s, k, margin);
        for (int i = 1; i < k.N - 1; i++)
        {
            float z = 2 * k.Z(i) / L;
            float left = k.Bend(i, w, out _) / MathF.Max(1e-6f, k.M0[i]);
            if (w.Free(z)) low = MathF.Min(low, left);
            margin[i] = MathF.Abs(z) > .86f ? 1 : left * k.Safe[i] / (wave + margin[i]);
        }
        w.Worst = w.Breaks > 0 ? MathF.Min(.25f, low) : low;
        // 弯断一处后该段卸载，不能沿旧弯矩一口气全折断。但本次爆炸已经截空的其他截面
        // 要在本步一并脱开，否则先沉没、战斗结束，就只会看见损伤带远端的第一个断口。
        for (int n = 0; w.Breaks < 3; n++)
        {
            int at = -1; float worst = n == 0 ? 1 : 1e-5f, far = 0;
            for (int i = 1; i < k.N - 1; i++)
            {
                float z = 2 * k.Z(i) / L;
                if (!w.Free(z) || margin[i] > worst) continue;
                float gap = 1 - MathF.Abs(z);
                for (int a = 0; a < w.Breaks; a++) gap = MathF.Min(gap, MathF.Abs(z - w.At[a]));
                if (margin[i] < worst || at >= 0 && gap > far) { at = i; worst = margin[i]; far = gap; }
            }
            if (at < 0) break;
            int before = w.Breaks;
            Snap(s, 2 * k.Z(at) / L, s.F.Why == Fate.Magazine ? Fate.Magazine : Fate.Break, o);
            if (before == w.Breaks) break;
        }
    }
}
