using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Era.Sim;

// 谁打得动谁：一支满员的 a 打站在开阔地上的 b，各种距离上每秒放倒 b 的几成。全场共用一份，头一次问到时用 Phys.Expect 现算。
// 指挥官和界面只看这个，不看年代。只在串行阶段用
public sealed class Lore
{
    // 一种家伙：Alt 能换着打的弹种，N 满员时几件，Cyc 平均几秒打一发，Msl 导弹
    public sealed class Arm { public WeaponDef[] Alt; public float N, Cyc, Min, Max; public MslDef Msl; public AmmoDef Ammo; }
    public static readonly float[] Bin = [25, 60, 110, 200, 350, 600, 1000]; const int NB = 7;
    static readonly ConditionalWeakTable<Battle, Lore> _all = []; public static Lore Of(Battle b) => _all.GetValue(b, x => new Lore(x));

    readonly Battle B; readonly int[] _ix; readonly List<Unit> _rep = []; readonly List<Arm[]> _arms = []; readonly int _n; readonly float[] _r; readonly float[] _reach;
    Lore(Battle b)
    {
        B = b; _ix = new int[b.Db.Kinds.Length]; Array.Fill(_ix, -1); foreach (var u in b.Units) if (_ix[u.K.I] < 0) { _ix[u.K.I] = _rep.Count; _rep.Add(u); _arms.Add(ArmsOf(b, u.K, u.N0)); }
        _n = _rep.Count; _r = new float[_n * _n * NB]; Array.Fill(_r, -1); _reach = new float[_n * _n]; Array.Fill(_reach, -1);
    }
    public Arm[] Arms(Kind k) => _arms[_ix[k.I]];

    // 一个兵种满员时有哪些能打远的家伙
    static Arm[] ArmsOf(Battle b, Kind k, int men)
    {
        var ph = b.Ph; var kp = ph.Of(k); var o = new List<Arm>(); void Add(WeaponDef w, float n, float max, float rl = -1) { if (w?.Ammo == null || n <= 0) return; float cyc = w.Cycle + (rl >= 0 ? rl : w.Reload) / Math.Max(1, w.MagN); o.Add(new Arm { Alt = [w], N = n * Math.Max(1, w.Per), Cyc = MathF.Max(.05f, cyc), Min = ph.MinRange(w), Max = max }); }
        void Gun(Fit f, float n, float max, float rl) { if (f == null) return; if (f.Msl != null) { var a = ph.Missile(f.Msl.Key); if (a != null) o.Add(new Arm { Alt = [], N = n, Cyc = MathF.Max(6, rl), Min = f.Msl.R0, Max = f.Msl.R1, Msl = f.Msl, Ammo = a }); return; } var l = new List<WeaponDef>(); foreach (var w in f.By) if (w?.Ammo != null && !l.Contains(w)) l.Add(w); if (l.Count == 0 && f.Main?.Ammo != null) l.Add(f.Main); if (l.Count == 0) return; var m = f.Main ?? l[0]; float cyc = m.Cycle + (m.Reload > 0 ? m.Reload : rl) / Math.Max(1, m.MagN); o.Add(new Arm { Alt = [.. l], N = n * Math.Max(1, m.Per), Cyc = MathF.Max(.05f, cyc), Min = ph.MinRange(m), Max = max }); }
        switch (k.Cls)
        {
            case Cls.Art: Gun(ph.GunOf(k), k.Modern ? 1 : MathF.Max(1, men / 6f), MathF.Max(k.Range, 60), k.Reload); break;
            case Cls.Veh: { if (k.Vh != null && b.Db.Veh.TryGetValue(k.Vh, out var v)) { var F = ph.VehGuns(k.Vh); for (int i = 0; i < F.Length && i < v.W.Length; i++) Gun(F[i], 1, v.W[i].R, MathF.Max(1, v.W[i].C)); } break; }
            case Cls.Air: break;
            default:
                if (k.Modern && kp.Squad is { Length: > 0 } sq) { var c = new SortedDictionary<int, int>(); for (int j = 0; j < men; j++) { int w = sq[j % sq.Length]; if (w >= 0) c[w] = c.GetValueOrDefault(w) + 1; } foreach (var (w, n) in c) Add(ph.Weapons[w], n, ph.Weapons[w].Range * 1.1f); }
                else if (kp.Weapon >= 0 && (k.Range > 0 || k.Jn > 0)) { var w = ph.Weapons[kp.Weapon]; float rank = w.High || k.Proj != null ? .85f : MathF.Min(1, 2.4f / Math.Max(1, k.Ranks)); Add(w, men * rank * MathF.Max(.3f, kp.PaK), MathF.Max(k.Range, w.Range), (w.Reload > 0 ? w.Reload : k.Reload) * kp.ReloadK); }
                break;
        }
        return [.. o];
    }
    // 导弹打一个目标：打中的机会 × 载具模块说的打坏的机会
    float Missile(Arm a, Unit e) { if (e.Cls != Cls.Veh) return 0; float m = 0; foreach (var h in B.Hulls) m = MathF.Max(m, .6f * h.Effect(a.Ammo, e, 300, 0) + .4f * h.Effect(a.Ammo, e, 300, C.PI / 2)); return m * .6f; }
    float Calc(int a, int b, float d)
    {
        var e = _rep[b]; float cv = e.Cover, s = 0; bool low = e.Low, pin = e.Pinned; e.Cover = 0; e.Low = e.Pinned = false;                                              // 按站在开阔地上算，掩体另外打折
        foreach (var w in _arms[a]) { if (d > w.Max || d < w.Min) continue; float m = 0; if (w.Msl != null) m = Missile(w, e); else foreach (var q in w.Alt) m = MathF.Max(m, B.Phys.ExpectN(q, e, d)); s += w.N * m / w.Cyc; }
        e.Cover = cv; e.Low = low; e.Pinned = pin; return e.Cls == Cls.Veh ? s : s / Math.Max(1, e.N0);
    }
    float At(int a, int b, int k) { ref float r = ref _r[(a * _n + b) * NB + k]; if (r < 0) r = _rep[b].N > 0 || _rep[b].Cls == Cls.Veh ? Calc(a, b, Bin[k]) : 0; return r; }
    // 兵种 a 在 d 米外打兵种 b，每秒放倒几成（车辆：每秒打坏的机会）
    public float Rate(Kind a, Kind b, float d)
    {
        int i = _ix[a.I], j = _ix[b.I]; if (d <= Bin[0]) return At(i, j, 0); if (d > Bin[^1] * 1.4f) return 0; int k = 0; while (k < NB - 2 && d > Bin[k + 1]) k++; float t = MathF.Min(1, (d - Bin[k]) / (Bin[k + 1] - Bin[k])); return At(i, j, k) * (1 - t) + At(i, j, k + 1) * t;
    }
    // 现在这支 u 打这支 e：按还剩的人、对方藏得好不好打折
    public float Rate(Unit u, Unit e, float d) => Rate(u.K, e.K, d) * (u.Cls == Cls.Veh ? 1 : (float)u.N / Math.Max(1, u.N0)) * (1 - .7f * M0.Clamp01(e.Cover)) * (e.Pinned ? .5f : e.Low ? .7f : 1);
    // 多远以内打它才划算：一分钟能放倒两成（车辆：两成机会打坏）
    public float Reach(Kind a, Kind b) { ref float r = ref _reach[_ix[a.I] * _n + _ix[b.I]]; if (r < 0) { r = 0; for (int k = NB - 1; k >= 0; k--) if (Rate(a, b, Bin[k]) * 60 > .2f) { r = Bin[k]; break; } } return r; }

    // 还没看见敌人时的估计：那个国家那个年代的兵种平均下来，每一块钱在这几段路上（各段的距离、秒数）能放倒 u 的几成。国家和年代开局前谁都知道
    public float Guess(Faction f, Unit u, float[] dist, float[] sec)
    {
        double s = 0, w = 0; float cv = u.Cover; bool low = u.Low, pin = u.Pinned; u.Cover = 0; u.Low = u.Pinned = false; foreach (var k in Skirmish.Kinds(f.Nation, f.Era.Key))
        {
            if (k.Cls == Cls.Air || k.Cost <= 0) continue; float wt = k.Cls == Cls.Inf ? 3 : k.Cls == Cls.Art ? 1.5f : 1, q = 0; foreach (var a in ArmsOf(B, k, Skirmish.MenOf(k, 1))) for (int i = 0; i < dist.Length; i++) { if (dist[i] > a.Max || dist[i] < a.Min || a.Msl != null) continue; float m = 0; foreach (var g in a.Alt) m = MathF.Max(m, B.Phys.ExpectN(g, u, dist[i])); q += a.N * m / a.Cyc * sec[i]; }
            s += wt * q / Math.Max(1, u.N0) / k.Cost; w += wt;
        }
        u.Cover = cv; u.Low = low; u.Pinned = pin; return w > 0 ? (float)(s / w) : 0;
    }

    // 身上带着能对付装甲的家伙：火箭筒、反坦克手雷
    public static bool AtHand(Battle b, Kind k) => k.Modern && k.Cls == Cls.Inf && (k.Fst > 0 || k.At || k.Gr > 0 && b.Ph.AtGrenade(PhysDb.NatOf(k)) != null);
    // 打得动吗：人总归打得动，铁皮车要看家伙
    public bool Hurts(Unit u, Unit e) => e.Cls switch { Cls.Air => u.K.Aam || u.K.Aag || u.K.Aa || u.K.Vh != null && B.Ph.VehAa(u.K.Vh) != null, Cls.Veh => AtHand(B, u.K) || Best(u.K, e.K) * 120 > .06f, _ => u.Cls != Cls.Air };
    public float Best(Kind a, Kind b) { float m = 0; for (int k = 0; k < NB; k++) m = MathF.Max(m, At(_ix[a.I], _ix[b.I], k)); return m; }

    // 贴身打起来有多大本事。攻守用兵种表里的数，近现代的班也有，所以古今能比
    public static float Might(Unit u) { if (u.Cls is Cls.Air or Cls.Veh) return 0; var k = u.K; float per = MathF.Max(.3f, k.Atk) * MathF.Sqrt(MathF.Max(.3f, k.Def)) * (u.Big == BigK.Elephant ? 26 : u.Big == BigK.Chariot ? 7 : u.Horse ? 2.1f : k.Modern && k.Cls == Cls.Inf ? 1.5f : k.Cls == Cls.Art ? .5f : 1); return u.N * per * (1 - .35f * M0.Clamp01(u.Fat)) * (1 - .005f * MathF.Min(90, u.Sup)); } // 近现代的班贴身还有手枪、冲锋枪、手榴弹
    public static float Worth(Unit u) => u.Cost * (u.Veh != null ? u.Veh.Dead ? 0 : .4f + .6f * u.Veh.Hp : (float)u.N / Math.Max(1, u.N0));
}
