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
    public readonly float[] W, Y, M0, Safe; readonly float[] _top; readonly float _keel, _deck;     // 每站每条板多宽、中间离水多高；完好时的抗弯（相对）；完好时能扛几倍设计浪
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
        _keel = Wf <= 0 ? 0 : 2 * T * MathF.Max(.12f, T); _deck = t.Fb < 2.4f ? 0 : .8f * h.B * MathF.Min(.1f, .4f * T + .02f); float girth = 0; Span<float> gy = stackalloc float[25], gs = stackalloc float[25];
        for (int i = 0; i < N; i++)
        {
            float z = Z(i), top = MathF.Max(.2f, h.DeckY(z)), x0 = 0, s = 0; _top[i] = top; for (int k = 0; k <= 24; k++) { float y = -h.Dr + (top + h.Dr) * k / 24, x = h.HalfAt(z, y); s += k == 0 ? x : MathF.Sqrt((x - x0) * (x - x0) + (top + h.Dr) * (top + h.Dr) / 576); x0 = x; gy[k] = y; gs[k] = s; }
            W[i] = MathF.Max(.05f, s / Rows); girth = MathF.Max(girth, 2 * s); for (int j = 0; j < Rows; j++) { float want = (j + .5f) * s / Rows; int k = 0; while (k < 23 && gs[k + 1] < want) k++; Y[i * Rows + j] = want <= gs[0] ? gy[0] : M0Mix(gy[k], gy[k + 1], (want - gs[k]) / MathF.Max(1e-4f, gs[k + 1] - gs[k])); }
        }
        float load = t.Fixed ? 1 : h.Mass * 9810 * h.L / 35; for (int i = 0; i < N; i++) { M0[i] = Bend(i, null, out float c); float u = 2 * Z(i) / h.L; Safe[i] = Math.Clamp(M0[i] * mor * 1e6f * e / MathF.Max(1, load * MathF.Max(.15f, 1 - u * u)), 1.6f, 12); }   // 设计浪：船长二十分之一高的浪托着中间，弯矩约是排水量乘船长除以三十五（造船手册的老算法）；开得出海的船至少留六成余地
        Seats(); Sever = 1.5f * .5f * girth * 5e6f * T;                                                      // 沿船身一圈撕开半米宽的一条缝，龙骨、肋骨再添一半；每立方米木头撕碎要五百万焦，和 Keel.Tough 同一个数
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
        float a = _keel, q = -_keel * _h.Dr, ii = _keel * _h.Dr * _h.Dr, one = W[i] * T, top = _top[i]; if (_deck > 0) { a += _deck; q += _deck * top; ii += _deck * top * top; }
        for (int side = 0; side < 2; side++) for (int j = 0; j < Rows; j++) { float left = s == null ? 1 : s.Left(i, side, j), y = Y[i * Rows + j], m = one * left; a += m; q += m * y; ii += m * y * y; }
        if (a < 1e-6f) { c = 1; return 0; } float na = q / a; c = MathF.Max(top - na, na + _h.Dr); return MathF.Max(0, ii - a * na * na) / MathF.Max(.1f, c);
    }
}

// 一条木船的壳坏成什么样
public sealed class Planking(Timber t)
{
    public readonly Timber K = t; public readonly float[] Cut = new float[t.N * Timber.Rows * 2], Rib = new float[t.N * 2]; public bool Any, Dirty; public int Breaks; public float Worst = 1; public readonly float[] At = [9, 9, 9]; // 每站每条板断了几成；每站左右肋骨断了几成；断了几处、断在哪（船长几成）；最弱的一站还剩几成
    public static int Of(int i, int side, int j) => (i * 2 + side) * Timber.Rows + j;
    public float Left(int i, int side, int j)
    {
        int n = Math.Max(0, (int)(K.Rec / K.Dz)); float cut = 0, rib = 0; for (int k = Math.Max(0, i - n); k <= Math.Min(K.N - 1, i + n); k++) { float f = 1 - MathF.Abs(k - i) * K.Dz / (K.Rec + K.Dz); cut = MathF.Max(cut, Cut[Of(k, side, j)] * f); rib = MathF.Max(rib, Rib[k * 2 + side] * f); }
        return MathF.Max(0, 1 - cut) * (1 - .4f * rib);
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
        var w = s.Dmg.Shell; if (w == null || h.D <= .02f || h.B <= 0 || h.A > .3f) return h.A; var k = w.K; bool exit = (h.Flag & HarmF.Exit) != 0; float D = h.D, n = MathF.Max(1, MathF.Round(h.A / (.5f * Pi4s * D * D))), thin = 1 - Terminal.Ramp(k.T / D, .5f, 2), tall = D + (exit ? 1.6f : .3f) * k.T * thin; int side = h.P.X >= 0 ? 0 : 1, i = k.At(h.P.Z);
        // 弹丢掉的动量给了船板：板子被带着往外甩，劈开、弯断要吃掉这些动能。每平方米新裂口 300 焦（木材顺纹断裂能），弯断前每立方米存 1.1 万焦
        float push = h.B / MathF.Max(20, h.C), wide = MathF.Max(MathF.Min(.25f, k.W[i]), D + 2 * k.T), len = MathF.Min(6, push / MathF.Sqrt(2 * k.Rho * wide * k.T * (4 * k.T * 300 + 11e3f * wide * k.T))); len = MathF.Max(len, D);
        w.Tear(h.P.Z, h.P.Y, side, .01f, tall * .5f); float ribs = w.Ribs(h.P.Z, side, D * .5f), area = M0.Mix(h.A, n * Pi4s * tall * (tall + .5f * MathF.Max(0, len - D)), thin); bool cave = Cave(s, w, i, side, h.P, o, h.Fac, out float more, out float cl, out float ch); if (cave) { len = MathF.Max(len, cl); tall = MathF.Max(tall, ch); }
        if (thin > .05f) { ref var e = ref o.Say(EvT.Planks, h.P, s.Id, c, (int)ribs, len, tall); e.V = h.V; e.Fac = h.Fac; } return area + more;
    }
    const float Pi4s = MathF.PI * .25f;
    // 挨在一起的几条板都断了，肋骨也没了，中间那一片就整块掉下来
    bool Cave(SeaShip s, Planking w, int i, int side, Vector3 p, SeaOut o, byte fac, out float area, out float len, out float tall)
    {
        area = len = tall = 0; var k = w.K; int row = k.Row(i, p.Y), a = row, b = row; float C1(int j) { float m = 0; for (int q = Math.Max(0, i - 1); q <= Math.Min(k.N - 1, i + 1); q++) m += w.Cut[Planking.Of(q, side, j)]; return m; }
        while (a > 0 && C1(a - 1) > .55f) a--; while (b < Timber.Rows - 1 && C1(b + 1) > .55f) b++; float rib = 0; for (int q = Math.Max(0, i - 1); q <= Math.Min(k.N - 1, i + 1); q++) rib = MathF.Max(rib, w.Rib[q * 2 + side]); if (b - a + 1 < (k.Wf <= 0 || rib > .4f ? 2 : 3) || C1(row) < .8f) return false;
        float was = 0, all = 0; len = 2 * k.Dz; tall = (b - a + 1) * k.W[i]; for (int q = Math.Max(0, i - 1); q <= Math.Min(k.N - 1, i + 1); q++) for (int j = a; j <= b; j++) { ref float c = ref w.Cut[Planking.Of(q, side, j)]; was += c; all++; c = MathF.Max(c, .97f); } if (was / all > .9f) { len = tall = 0; return false; } area = len * tall * (1 - was / all) * .7f; w.Ribs(p.Z, side, k.Dz); return true;
    }
    // 大口子（撞击、爆炸、礁石）：half 前后各几米、tall 上下各几米
    void Smash(SeaShip s, Vector3 p, float half, float tall, SeaOut o, byte fac, Vector3 v) { var w = s.Dmg.Shell; if (w == null) return; int side = p.X >= 0 ? 0 : 1; w.Tear(p.Z, p.Y, side, half, tall); float n = w.Ribs(p.Z, side, half); ref var e = ref o.Say(EvT.Planks, p, s.Id, -1, (int)n, 2.6f * half + .4f, 2 * tall); e.V = v; e.Fac = fac; }

    // 船身当一根梁：浪托着、水压着，剩下的板子撑不撑得住。断过一回还可以再断，最多断三处
    void Girder(SeaShip s, SeaOut o)
    {
        var w = s.Dmg.Shell; if (w == null || !w.Any || s.S == SState.Sunk || s.T.Fixed || w.Breaks >= 3 || !w.Dirty && (B.Tick + s.Id) % 20 != 0) return; w.Dirty = false; var k = w.K; float L = s.H.L, hs = B.Env.Waves.Hs, wet = MathF.Min(1, s.F.Flood / MathF.Max(1, s.Mass0)); int at = -1; float worst = 1, low = 1;
        for (int i = 1; i < k.N - 1; i++)
        {
            float z = 2 * k.Z(i) / L; if (!w.Free(z)) continue; float left = k.Bend(i, w, out _) / MathF.Max(1e-6f, k.M0[i]); low = MathF.Min(low, left); if (MathF.Abs(z) > .86f) continue;
            float load = .3f + .7f * MathF.Min(1.3f, hs / MathF.Max(.3f, L / 20)) + .3f * wet; if (w.Breaks > 0) load *= .5f; float m = left * k.Safe[i] / load; if (m < worst) { worst = m; at = i; }      // 静水里三成，其余看浪有多高；灌进来的水晃荡再加三成；断过的那几截短了，弯矩小一半
        }
        w.Worst = w.Breaks > 0 ? MathF.Min(.25f, low) : low; if (at < 0 || worst >= 1) return; Snap(s, 2 * k.Z(at) / L, s.F.Why == Fate.Magazine ? Fate.Magazine : Fate.Break, o);
    }
}
