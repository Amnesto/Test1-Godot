using System;
using System.Numerics;
using System.Threading;

namespace Era.Sim;

// 预计效果：一发打过去平均放倒几个人。用平均值代替抽签，按武器、目标的身体、姿势、疏密、掩体、距离分档缓存。
// 缓存的键包含了算它用到的全部东西，所以谁先算都一样；一个 ulong 装下键和值，读写不用锁
public sealed partial class Phys
{
    readonly ulong[] _ec = new ulong[1 << 15]; const float D0 = 5, DR = 1.46f; static readonly float LR = MathF.Log(DR);                          // 距离档：5 米起，每档 ×1.46，到 1500 米
    static readonly float[] LatB = [.05f, .15f, .4f, .8f, 1.5f, 3, 6, 15], RhoB = [.004f, .012f, .04f, .12f, .3f, .7f, 1.4f, 2.5f], NumB = [1, 3, 9, 25, 60, 150, 400, 1200];
    static int Bin(float[] b, float v) { int k = 0; while (k < b.Length - 1 && v > MathF.Sqrt(b[k] * b[k + 1])) k++; return k; }

    partial void ExpectX(WeaponDef w, Unit target, float d, ref float r) => r = MathF.Min(1, ExpectN(w, target, d));
    // 不封顶的版本：炮弹、霰弹一发可以放倒好几个
    public float ExpectN(WeaponDef w, Unit u, float d)
    {
        if (w?.Ammo == null || u == null) return 0; d = Math.Clamp(d, D0, 1500); if (u.Veh != null || u.Cls == Cls.Air) return OnHull(w, u, d); if (u.N <= 0) return 0;
        int body = B.M.Body[u.O], pose = u.Horse || u.Big != BigK.No ? 0 : u.Pinned ? 2 : u.Low ? 1 : 0, big = (int)u.Big, lat = Bin(LatB, u.N * .42f / MathF.Max(.8f, 2 * u.Hw)), rho = Bin(RhoB, u.N / (4 * u.Hw * u.Hd + 20)), num = Bin(NumB, u.N), cov = (int)(M0.Clamp01(u.Cover) * 3 + .5f);
        float x = MathF.Log(d / D0) / LR; int k = Math.Clamp((int)x, 0, 14); x -= k; ulong key = (ulong)(uint)w.Id << 24 | (ulong)(uint)body << 11 | (uint)(pose << 9 | lat << 6 | rho << 3 | num); key = key << 8 | (uint)(cov << 6 | big << 4); float a = Cached(key | (uint)k, w, body, pose, big, lat, rho, num, cov, k), b = x > .01f ? Cached(key | (uint)(k + 1), w, body, pose, big, lat, rho, num, cov, k + 1) : a; return a + (b - a) * x;
    }
    float Cached(ulong key, WeaponDef w, int body, int pose, int big, int lat, int rho, int num, int cov, int k)
    {
        ulong h = key * 0x9E3779B97F4A7C15ul; h ^= h >> 29; h *= 0xBF58476D1CE4E5B9ul; h ^= h >> 32; uint tag = (uint)(h >> 32) | 1; ref var c = ref _ec[(int)(h & 32767)]; ulong v = Volatile.Read(ref c); if ((uint)(v >> 32) == tag) return BitConverter.UInt32BitsToSingle((uint)v);
        float r = Reckon(w, Db.Bodies[body], pose, big, LatB[lat], RhoB[rho], NumB[num], cov / 3f, D0 * MathF.Pow(DR, k)); Volatile.Write(ref c, (ulong)tag << 32 | BitConverter.SingleToUInt32Bits(r)); return r;
    }
    static float Phi(float x) { float s = x < 0 ? -1 : 1, a = MathF.Abs(x) * .70710678f, t = 1 / (1 + .3275911f * a), e = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - .284496736f) * t + .254829592f) * t * MathF.Exp(-a * a); return .5f * (1 + s * e); }
    static float Between(float a, float b, float mean, float sig) => Phi((b - mean) / sig) - Phi((a - mean) / sig);

    // 打中一下倒下的机会：盾、护甲、部位、马都算进去
    float Down(in Threat t, BodyDef b, int pose, int big)
    {
        float man = Terminal.Mean(t, b.Man, null, false, 1, 1); if (b.Shield is { } s && t.Kind is not (Contact2.Rod or Contact2.Jet))
        {
            float c = s.Cover > 0 ? s.Cover : MathF.Min(.75f, s.W * s.H * .9f), mm = t.Kind switch { Contact2.Edge => s.E, Contact2.Ball or Contact2.Blunt or Contact2.Fragment => s.B, _ => s.P }, need = Terminal.EReq(t.Q, t.Dc, mm, Terminal.Mild); float th = 0; if (t.E > need) { var q = t; q.E -= need; q.V *= MathF.Sqrt(q.E / t.E); th = Terminal.Mean(q, b.Man); } man = man * (1 - c) + th * c;
        }
        if (big != 0) { float k = Terminal.Mean(t, b.Beast, [.1f, .05f, .5f, .15f, 0, .2f], false, Terminal.Scale(big == (int)BigK.Elephant ? 4000 : 500, big == (int)BigK.Elephant), big == (int)BigK.Elephant ? 5 : 1.8f); return t.Kind == Contact2.Jet ? MathF.Max(k, .92f) : big == (int)BigK.Elephant ? k : k * .5f; }
        if (b.Mount == Mount.Horse) return .85f * (.45f * man + .55f * Terminal.Mean(t, b.Beast, [.05f, .1f, .55f, .1f, 0, .2f], false, Terminal.Scale(500, false), 1.8f)); return man;
    }
    // 一发直射弹打中人的机会：Pa 的人真瞄着某个人，其余只是把枪放平
    float Hits(WeaponDef w, float d, float slope, float H, float man, float width, float deep, float fill, float extra)
    {
        float reach = H + deep * slope; float One(float s, float up) { float sv = MathF.Sqrt(s * s + w.Sm * w.Sm + extra * extra) * d, sx = sv, sy = MathF.Sqrt(sv * sv + w.Er * w.Er * d * d * slope * slope) + .01f, one = Between(-man / 2, man / 2, 0, sx), all = Between(-width / 2, width / 2, 0, sx); return (one + (1 - one) * fill * all) * Between(-H * .5f, reach - H * .5f, up * d, sy); }
        float pa = Math.Clamp(w.Pa, 0, 1); return pa * One(w.Sa, 0) + (1 - pa) * One(MathF.Max(w.Su, w.Sa), .05f);
    }
    float Reckon(WeaponDef w, BodyDef b, int pose, int big, float lat, float rho, float n, float cov, float d)
    {
        var a = w.Ammo; bool high = w.High && !(a.M < .2f && a.V0 > 150); var tab = Table(a.Id, Chg.Length - 1); if (d > tab.Rmax * 1.03f) return 0; Look(tab, d, false, out _, out _, out float slope, out float ve); if (high) slope = MathF.Max(slope, 1.2f);
        float H = big == 1 ? 3 : big == 2 ? 2.1f : b.Mount == Mount.Horse ? 2.4f : pose == 2 ? .35f : pose == 1 ? 1.05f : 1.72f, man = big != 0 ? 1.6f : b.Mount == Mount.Horse ? .7f : .42f, open = 1 - .65f * cov, width = MathF.Max(.8f, n * .42f / lat), deep = MathF.Max(1, n / (rho * width)), fill = (1 - MathF.Exp(-lat * man / .42f)) * (n - 1) / n; var bu = a.Burst >= 0 && a.Burst < Db.Bursts.Length ? Db.Bursts[a.Burst] : null;
        if (bu != null && bu.BallN > 0)                                                                                          // 霰弹、榴霰弹：每颗弹子各算各的，再扣掉重复打中同一个人的
        {
            var ball = Db.Ammo[_ballOf[a.Burst]]; bool can = a.Fuze == 0; float go = can ? d : 35, v0 = can ? a.V0 : ve + 60, sig = can ? bu.Cone : bu.Cone * .5f; float v = v0 * MathF.Exp(-Drag.Kb(ball) * .9f * go); var t = Terminal.Of(ball, v); float s = MathF.Max(.3f, sig * go), p = Between(-width / 2, width / 2, 0, s) * Between(-H * .5f, H * .5f + deep * MathF.Max(slope, .05f), 0, s) * (fill + (1 - fill) * Between(-man / 2, man / 2, 0, s)), seen = MathF.Max(1, n * Between(-width / 2, width / 2, 0, s)), e = bu.BallN * p * Down(t, b, pose, big) * open; return seen * (1 - MathF.Exp(-e / seen)) * (can ? 1 : .6f);
        }
        var th = Terminal.Of(a, ve); float hit = Hits(w, d, slope, H, man, width, deep, fill, 0) * open; if (a.Kind == Contact2.Shot && bu == null) { float dep = 1 + MathF.Min(6, MathF.Max(0, deep - 1) * rho * .5f); hit *= dep; }    // 实心弹一穿一串
        float r = bu != null && bu.W + bu.NFrag > 0 && a.Kind != Contact2.Jet ? 0 : hit * Down(th, b, pose, big);
        if (bu != null && bu.W + bu.NFrag > 0) { float sx = MathF.Sqrt(w.Sa * w.Sa + w.Sm * w.Sm) * d, sz = MathF.Max(sx * (high ? 1.5f : 1), w.Er * d), area = Lethal(bu, b, pose, a.Fuze is 3 or 4) * open, zone = 4 * (width * .5f + 1) * (deep * .5f + 1); r += MathF.Min(n * .6f, n * area / (zone + area + C.TAU * sx * sz)); } return r;
    }
    // 杀伤面积：每一圈放倒的机会乘上圈的面积
    float Lethal(BurstDef u, BodyDef b, int pose, bool air)
    {
        float sum = 0, area = pose == 2 ? air ? .2f : .12f : pose == 1 ? .35f : .55f, w = u.W * (air ? 1 : 1.6f), R = MathF.Min(60, 6 * MathF.Pow(MathF.Max(1, u.NFrag), .33f)), frag = u.NFrag * (u.FragEff > 0 ? u.FragEff : .3f);
        for (float r = .5f; r < R; r *= 1.25f) { float p = 1 - (w > 0 ? 1 - Terminal.Ramp(Terminal.Kpa(w, r), 120, 350) : 1) * (1 - MathF.Min(1, frag * area / (4 * C.PI * r * r) * .7f) * .8f * (.6f * Down(Terminal.Frag(u.Set, u.Set == 0 && u.W < .06f, r, .3f), b, pose, 0) + .4f * Down(Terminal.Frag(u.Set, u.Set == 0 && u.W < .06f, r, .8f), b, pose, 0))); sum += p * C.TAU * r * r * .223f; } return sum;
    }
    // 打车辆和飞机：打中的机会 × 载具模块给的“打中以后打坏的机会”（正面和侧面平均）
    float OnHull(WeaponDef w, Unit u, float d)
    {
        float e = 0; foreach (var h in B.Hulls) e = MathF.Max(e, .6f * h.Effect(w.Ammo, u, d, 0) + .4f * h.Effect(w.Ammo, u, d, C.PI / 2)); if (e <= 0) return 0; var tab = Table(w.Ammo.Id, Chg.Length - 1); if (d > tab.Rmax * 1.03f) return 0; Look(tab, d, false, out _, out _, out float slope, out _); float H = u.Veh != null ? MathF.Max(1.2f, 2 * u.Veh.Hh) : 2, W = u.Veh != null ? MathF.Max(1.5f, u.Veh.Hw + u.Veh.Hl) : 6; return e * Hits(w, d, slope, H, W, W, 1, 0, 0);
    }
}
