using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace Era.Sim;

// 挨打。没有血条：弹丸顺着弹道找到打在哪块钢板上，物理算穿没穿；穿进去以后弹体和碎片碰到谁、碰到什么，就伤谁、坏什么（网页版 w1_dmg.js 照搬，规格 4 节）。
// 弓箭、火枪、斧子走的是同一条路：打不穿钢板，但打得着敞顶车上的人、轮胎、观察窗
public sealed partial class Vehicles
{
    struct Harm { public int Dead, Hurt, Parts; public byte Fire; public bool Amm, Big; }
    const int PL = 1, PR = 2, PEng = 4, PTrn = 8, PRing = 16, PGun = 32, POpt = 64;
    int _bm = -1, _bu = -1; byte _bf = 255; float _bx, _bz; Cause _bc;                      // 谁打的，从哪儿来

    // ---------- 线段碰到哪辆车（并行，只读） ----------
    public bool Ray(Vector3 a, Vector3 b, int skip, out HullHit h)
    {
        h = default; if (_nv == 0 || a.Y > _top && b.Y > _top) return false; float best = 1; bool any = false; int i0 = Cc(MathF.Min(a.X, b.X)), i1 = Cc(MathF.Max(a.X, b.X)), j1 = Cc(MathF.Max(a.Z, b.Z));
        for (int j = Cc(MathF.Min(a.Z, b.Z)); j <= j1; j++) for (int i = i0; i <= i1; i++) { int c = j * CN + i; for (int p = _cs[c]; p < _cs[c + 1]; p++) { var v = _cv[p]; if (v.U.Id == skip || !Cast(v, a, b, best, ref h)) continue; best = h.T; any = true; } } return any;
    }
    // Part：0 车身 1 左履带 2 右履带 3+ 第几座炮塔；Plane：0 正 1 侧 2 背 3 顶 4 底
    static bool Cast(VehRec v, Vector3 a, Vector3 b, float best, ref HullHit h)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z, ox = v.X - a.X, oz = v.Z - a.Z, l2 = dx * dx + dz * dz, s = l2 < 1e-9f ? 0 : Math.Clamp((ox * dx + oz * dz) / l2, 0, 1), ex = ox - dx * s, ez = oz - dz * s, R = v.Ty.R; if (ex * ex + ez * ez > R * R) return false;
        var o = v.Local(a); var d = v.Localv(b - a); if (MathF.Min(o.Y, o.Y + d.Y) > v.Ty.Top) return false; var T = v.Ty; float bt = best; int part = -1, ax = 0, sg = 1; Vector3 bd = d; float ang = 0;
        void Try(in Bx6 q, in Vector3 qo, in Vector3 qd, int pt, float an, ref int ax_, ref int sg_, ref Vector3 bd_) { if (!q.Slab(qo, qd, out float t0, out _, out int k, out int g)) return; if (t0 < 0) t0 = 0; if (t0 >= bt) return; bt = t0; part = pt; ax_ = k; sg_ = g; bd_ = qd; ang = an; }
        Try(T.Up, o, d, 0, 0, ref ax, ref sg, ref bd); Try(T.Low, o, d, 0, 0, ref ax, ref sg, ref bd); Try(T.Trk, o, d, 1, 0, ref ax, ref sg, ref bd); Try(T.Trk.Flip, o, d, 2, 0, ref ax, ref sg, ref bd);
        for (int i = 0; i < T.U.Length && v.TossT < 0; i++) { var u = T.U[i]; float an = v.TurA(i); var c = new Vector3(u.X, u.Y, u.Z); Try(u.Box, VehRec.Rot(o - c, an), VehRec.Rot(d, an), 3 + i, an, ref ax, ref sg, ref bd); }
        if (part < 0) return false; float dl = MathF.Max(1e-6f, bd.Length()), comp = ax == 0 ? bd.X : ax == 1 ? bd.Y : bd.Z; if (MathF.Abs(comp) < 1e-6f) comp = 1e-6f; var n = ax == 0 ? new Vector3(-MathF.Sign(comp), 0, 0) : ax == 1 ? new Vector3(0, -MathF.Sign(comp), 0) : new Vector3(0, 0, -MathF.Sign(comp)); if (ang != 0) n = VehRec.Rot(n, -ang);
        h = new HullHit { Un = v.U.Id, T = bt, P = a + (b - a) * bt, N = v.Dirw(n), Cos = MathF.Min(1, MathF.Abs(comp) / dl), Part = part, Plane = ax == 1 ? comp < 0 ? 3 : 4 : ax == 2 ? comp < 0 ? 0 : 2 : 1 }; return true;
    }
    // 从 (x,z) 看过去是哪一面：0 正 1 侧 2 背
    public static int Face(VehRec v, float x, float z) { float r = MathF.Abs(M0.Wrap(MathF.Atan2(x - v.X, z - v.Z) - v.Dir)); return r < .8f ? 0 : r < 2.3f ? 1 : 2; }

    // ---------- 穿深 ----------
    float[][] _pen; const float PD = 50;                                                    // 每种弹药一张表，50 米一格，到 2000 米
    // 这发弹飞 d 米以后正着打能穿几毫米轧制装甲。榴弹按装药估（网页版的 9+2.6·千克）
    public float Pen(AmmoDef a, float d)
    {
        if (a == null) return 0; if (_pen == null) Interlocked.CompareExchange(ref _pen, new float[B.Ph.Ammo.Length][], null); ref var q = ref _pen[a.Id]; var t = Volatile.Read(ref q); if (t == null) { t = new float[42]; for (int i = 0; i < t.Length; i++) { float v = a.V0; if (i > 0 && a.Kind != Contact2.Jet && a.V0 > 1 && a.BurnT <= 0) B.Phys.At(a, i * PD, out v, out _, out _); t[i] = Thick(Terminal.Of(a, v), a); } Volatile.Write(ref q, t); }
        float x = Math.Clamp(d / PD, 0, 40.99f); int k = (int)x; return t[k] + (t[k + 1] - t[k]) * (x - k);
    }
    static bool Bang(AmmoDef a) => a != null && a.Burst >= 0 && a.Kind != Contact2.Jet && a.Fuze is 1 or 2 or 4 && a.P0 <= 0;        // 靠炸的弹
    float Thick(in Threat t, AmmoDef a) => Bang(a) && B.Ph.Bursts[a.Burst].W > 0 ? 9 + 2.6f * HeKg(a) : t.Kind is Contact2.Rod or Contact2.Jet ? t.P : MathF.Min(t.TBreak * t.Dc * 1000, Terminal.Thick(t.E, t.Q, t.Dc, 1));
    float HeKg(AmmoDef a) => MathF.Min(a.M, Kg(B.Ph.Bursts[a.Burst].W) * 1.6f);              // 黑火药弹壳重药少，不能按弹重算
    // 装药（TNT 千克）折成网页版说的“几公斤的炮弹”：手榴弹 1.2，75 毫米 5.5，155 毫米 43，500 磅航弹 230
    public static float Kg(float w) => w < 10 ? 7.5f * MathF.Pow(MathF.Max(1e-4f, w), .9f) : 59.6f * MathF.Pow(w / 10, .55f);
    // 口径毫米：长杆弹的弹芯细，按打它的炮算；其余就是弹径
    float[] _cal; float CalOf(AmmoDef a)
    {
        if (_cal == null) { _cal = new float[B.Ph.Ammo.Length]; for (int i = 0; i < _cal.Length; i++) _cal[i] = B.Ph.Ammo[i].DRef * 1000; void Kit(GunKit g) { if (g == null) return; foreach (var x in g.R) if (x != null && x.Kind is Contact2.Rod or Contact2.Shot or Contact2.Jet && x.P0 > 0) _cal[x.Id] = MathF.Max(_cal[x.Id], g.Cal * 1000); } foreach (string k in B.Db.Veh.Keys) foreach (var f in B.Ph.VehGuns(k)) Kit(f?.Gun); foreach (var k in B.Db.Kinds) if (k.Cls == Cls.Art) Kit(B.Ph.GunOf(k)?.Gun); foreach (string k in B.Db.Gun.Keys) Kit(B.Ph.Gun(k)); }
        return a == null ? 0 : _cal[a.Id];
    }

    // 一发打中以后打坏它的机会。别的模块挑目标用（Phys.Expect）：穿透的把握 × 穿进去以后打瘫的机会
    public float Effect(AmmoDef a, Unit e, float d, float bearing)
    {
        if (e.Veh is not { } v || v.Dead || v.Ty == null) return 0; int f = MathF.Abs(bearing) < .8f ? 0 : MathF.Abs(bearing) < 2.3f ? 1 : 2; bool jet = a.Kind == Contact2.Jet, bang = Bang(a); float ca = CalOf(a), p = Math.Clamp((Pen(a, d) / (1.03f * v.Ty.Plate(f, jet)) - .82f) / .42f, 0, 1), k = bang ? .5f : ca >= 100 ? .6f : ca >= 75 ? .5f : ca >= 37 ? .4f : ca >= 18 ? .07f : .02f; if (jet && ca < 100 && v.Ty.V.Cw) k = .3f;
        float r = p * k; if (bang) r = MathF.Max(r, MathF.Min(.25f, .012f * HeKg(a))); else if (!jet && ca < 18) r = MathF.Max(r, .03f * v.Exposed * MathF.Min(1, Terminal.PInc(MathF.Min(400, .5f * a.M * a.V0 * a.V0), Zone.Thorax))); return r;
    }

    // ---------- 打中 ----------
    void By(int man, int un, byte fac, Vector3 from, Cause c) { _bm = man; _bu = un; _bf = fac; _bx = from.X; _bz = from.Z; _bc = c; }
    void Note(VehRec v) { v.HitT = B.T; v.U.LastHit = B.T; if (_bu >= 0 || _bf != 255) { v.ByMan = _bm; v.ByUnit = _bu; v.ByFac = _bf; v.FromX = _bx; v.FromZ = _bz; } }
    // 这一面实际多厚：斜着打更厚。arm 是正对着时沿弹道的厚度，厂里做的倾斜已经算进去了
    static float Wall(VehRec v, int part, int face, float cos, bool jet, ref Rand r) => (part is 1 or 2 && face < 3 ? (jet ? v.Ty.Ah : v.Ty.Arm)[1] * 1.05f : v.Ty.Plate(face, jet)) * (.90f + .24f * r.F()) / MathF.Pow(MathF.Max(face >= 3 ? .05f : .28f, cos), .85f);

    public void Hit(in HullHit h, ref Threat t, in Shot s, ref Rand r)
    {
        var v = B.Units[h.Un].Veh; var a = t.Ammo; Vector3 dir = s.V.LengthSquared() > 1e-6f ? Vector3.Normalize(s.V) : -h.N, E = v.Local(h.P), D = v.Localv(dir); float ca = CalOf(a); Vector3 from = s.Un >= 0 && s.Un < B.Units.Count ? new(B.Units[s.Un].X, 0, B.Units[s.Un].Z) : h.P - dir * 50; By(s.Man, s.Un, s.Fac, from, s.Ammo < 0 ? Cause.Melee : ca < 15 ? Cause.Bullet : Cause.Ball);
        if (v.Dead) { t.E = 0; return; } if (s.Ammo < 0) { Blow(v, h, E, ref t, ref r); t.E = 0; return; } if (a.Fuze == 3 && s.V.Length() < 60) { t.E = 0; return; }                      // 手榴弹滚到车边：等它自己炸
        Note(v); if (Bang(a) && B.Ph.Bursts[a.Burst].W > 0) { v.DirTick = B.Tick; HitHE(v, h, E, D, HeKg(a), ref r); t.E = 0; return; }
        // 实弹、穿甲弹、破甲弹
        bool jet = t.Kind == Contact2.Jet, big = ca >= 37; if (jet) v.DirTick = B.Tick; float pen = Thick(t, a) * (.92f + .16f * r.F()), A = Wall(v, h.Part, h.Plane, h.Cos, jet, ref r); var H = new Harm(); bool ok, thin = v.Ty.Arm[1] < 25;
        if (ca < 15 && pen < A * .8f) { Small(v, h, E, t, ca, ref r); t.E = 0; return; }
        if (!jet && h.Cos <= .14f) { A = MathF.Max(A, pen); }                                 // 擦着顶板过去的实心弹、长杆弹：弹开
        // 先碰上履带、轮子：打断，剩下的劲再碰车身
        if (h.Part is 1 or 2) { bool wheel = v.Ty.V.Whl || v.Ty.V.Ht && E.Z > 0; if (r.P(big ? .30f + ca * .004f : ca >= 20 ? .10f : .02f)) Track(v, h.Part == 1, big && r.P(.8f) || wheel && r.P(.35f) ? 2 : 1, ref H); A += big ? 6 : 4; }
        if (jet && big) A = v.JetWall(h.Part, h.Plane, E, D, t.Dc * .5f, A, pen);
        ok = pen > A && (jet || h.Cos > .14f); v.Holes.Add((E, v.Localv(h.N), ca * .0005f)); if (v.Holes.Count > 14) v.Holes.RemoveAt(0);
        if (big) { v.ImpactT = B.T; v.Pierced = ok; }
        if (big || ok) B.Say(new Ev { T = ok ? EvT.HullPen : EvT.HullHit, P = h.P, V = s.V, A = h.Un, B = s.Un, C = h.Part, HullKind = t.Kind, F = ca, G = h.Plane, Fac = s.Fac }); v.Stun = big ? MathF.Min(3, v.Stun + ca * .012f) : MathF.Min(1.2f, v.Stun + (ca >= 12 ? .15f : .04f));
        if (ok)
        {
            v.Pen += big ? 1 : ca >= 12 ? .2f : .1f; if (big) v.Soot = MathF.Min(.5f, v.Soot + .1f); float ov = jet && ca >= 100 ? Math.Clamp(1.15f - A / 80, 0, 1) : 0, en = Math.Clamp((pen - A) / pen, .03f, 1); int bu = !jet && ca >= 45 && a.Burst >= 0 ? (int)MathF.Round(3 + ca / 14) : 0;
            Punch(v, E, D, h.Part, h.Plane, en, ca, jet, bu, ov, ref H, ref r); Riders(v, ca, jet, ref r); if (big && H.Fire == 0 && r.P((v.Ty.V.Cw && jet && ca < 100 ? .07f : .15f) + ov * .22f)) H.Fire = 1;               // 红热的碎片点着了油污、发射药
            // 薄皮车两面都挡不住：实心弹从另一头出去接着飞
            if (!jet && bu == 0 && pen > 2.3f * A) { float k = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(2.2f * A / pen, 1.45f))) * .8f; t.V *= k; t.E *= k * k; } else t.E = 0;
        }
        else
        {
            // 直接命中由 DirTick 阻止旁爆再结算。射流被挡住时，弹头爆炸仍会波及外部件。
            if (jet && a.Burst >= 0 && !s.Dud && B.Ph.Bursts[a.Burst].W > 0)
            {
                float kg = HeKg(a);
                v.Soot = MathF.Min(.6f, v.Soot + .06f + kg * .006f);
                BlastGear(v, h, E, kg, true, ref H, ref r);
            }
            else
            {
                if (big && h.Part >= 3 && v.Ty.Ring.On && v.Ring == 0 && r.P(.03f + ca * .0005f)) { v.Ring = 2; H.Parts |= PRing; } if (big && h.Plane == 0 && r.P(.035f)) GunOut(v, ref H); if (big && v.Opt == 0 && h.Plane < 2 && r.P(.06f)) { v.Opt = 1; H.Parts |= POpt; }
            }
            // 没穿：撞上来的动能让人发懵；重家伙砸薄皮车，砸到哪儿坏哪儿（十二磅弹对卡车）
            v.Stun = MathF.Min(3, v.Stun + Math.Clamp(t.E / 1e6f / v.Ty.V.Wt * 8, 0, 1.5f)); if (thin && !jet && ca >= 40 && r.P(Math.Clamp(t.E / 250000, 0, .6f))) Knock(v, h, E, ref H, ref r); t.E = 0;
        }
        After(v, ref H, ok, big, ca, jet, ref r);
    }
    // 钝的重物：打在哪个部位就坏哪个
    void Knock(VehRec v, in HullHit h, Vector3 E, ref Harm H, ref Rand r)
    {
        if (h.Part is 1 or 2) Track(v, h.Part == 1, r.P(.5f) ? 2 : 1, ref H); else if (h.Part >= 3) { if (r.P(.5f)) { if (v.Ring == 0) { v.Ring = 2; H.Parts |= PRing; } } else if (r.P(.5f)) GunOut(v, ref H); else { v.Opt = 1; H.Parts |= POpt; } }
        else if (E.Z > v.Ty.Eng.Z0 - .3f && E.Z < v.Ty.Eng.Z1 + .3f && v.Eng == 0) { v.Eng = 1; H.Parts |= PEng; } else if (r.P(.4f)) Man(v, Any(v, ref r), false, ref H, ref r);
    }
    int Any(VehRec v, ref Rand r) { int n = v.Cs.Length, s = r.I(n); for (int k = 0; k < n; k++) { int i = (s + k) % n; if (v.Cs[i] > 0) return i; } return -1; }

    // 打不穿的枪弹、箭：敞顶的打得着人，轮胎会漏气，观察窗、瞄准镜会碎；关着的坦克只听见响
    void Small(VehRec v, in HullHit h, Vector3 E, in Threat t, float ca, ref Rand r)
    {
        float op = v.Exposed; bool high = h.Plane == 3 || E.Y > v.Ty.Top - .5f || h.Part == 0 && E.Y > v.Ty.Up.Y1 - .4f; if (t.E > 300) v.Stun = MathF.Min(.4f, v.Stun + .01f); if (op > 0 && r.P(op * (high ? .35f : .12f))) { Open(v, t.E, ref r); return; }
        if (h.Part is 1 or 2 && v.Ty.V.Whl && r.P(t.E > 1500 ? .02f : .006f)) { var H = new Harm(); Track(v, h.Part == 1, 1, ref H); After(v, ref H, false, false, ca, false, ref r); return; } if (t.E > 800 && v.Opt == 0 && h.Plane == 0 && E.Y > v.Ty.Up.Y0 && r.P(.0015f)) { v.Opt = 1; v.Cond(); }
    }
    // 露在外头的人挨了一下：e 是打在身上的焦耳
    void Open(VehRec v, float e, ref Rand r)
    {
        int n = 0, pick = -1; float op = v.Exposed; for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && (op >= 1 || !v.Ty.S[v.At[i]].Drv)) { n++; if (r.F() * n < 1) pick = i; } if (v.U.Riders is { Count: > 0 } && r.P(.5f)) { Rider(v, .8f, ref r); return; } if (pick < 0 || !r.P(Terminal.PInc(MathF.Min(400, e), Zone.Thorax))) return;
        Note(v); var H = new Harm(); Man(v, pick, r.P(.6f), ref H, ref r); After(v, ref H, false, false, 8, false, ref r);
    }

    // 斧子、刀矛、枪托、刺刀：砍不动钢板。敞顶的从边上捅进去，砍轮胎，撬舱盖，砸观察窗；停着的才够得着
    void Blow(VehRec v, in HullHit h, Vector3 E, ref Threat t, ref Rand r)
    {
        var H = new Harm(); float op = v.Exposed, sp = MathF.Abs(v.Sp), slow = sp < .6f ? 1 : sp < 1.5f ? .3f : .05f; v.NearT = B.T; if (v.Btn == false) v.Btn = true;
        if (op > 0 && r.P(op * .08f * MathF.Max(.4f, slow))) { Note(v); Open(v, t.E * 2, ref r); return; } if (v.Ty.V.Whl || v.Ty.V.Ht && E.Z > 0) { if (t.Kind != Contact2.Blunt && r.P(.03f * slow)) { Note(v); Track(v, E.X > 0, (E.X > 0 ? v.TrackL : v.TrackR) >= 1 ? 2 : 1, ref H); After(v, ref H, false, false, 8, false, ref r); return; } }
        else if (r.P(.0012f * slow)) { Note(v); Track(v, E.X > 0, 2, ref H); After(v, ref H, false, false, 8, false, ref r); return; }                                // 撬棍、木头塞进履带
        if (v.Opt == 0 && r.P(.004f * slow)) { Note(v); v.Opt = 1; v.Cond(); } if (!v.Pried && v.U.Still > 3 && r.P(v.Ty.Arm[1] < 15 ? .0009f : .0005f)) { Note(v); v.Pried = true; B.Say(new Ev { T = EvT.Msg, S = v.U.Name + " 的舱盖被撬开了", A = v.U.Id, Fac = v.U.Fac, P = h.P }); }
        // 穿得过去的钝器、矛尖（薄皮卡车）
        if (Terminal.Thick(t.E, t.Q, t.Dc, 1) > v.Ty.Plate(h.Plane, false) && r.P(.3f)) { Note(v); Man(v, Any(v, ref r), false, ref H, ref r); After(v, ref H, true, false, 8, false, ref r); }
    }

    // ---------- 穿进去以后 ----------
    // 主弹体顺着弹道走，碎片散成一把。en 剩余的劲 0..1；ca 毫米；bu 弹体在里头炸开的碎片数；ov 重型破甲弹掀开薄车壳
    void Punch(VehRec v, Vector3 E, Vector3 D, int part, int face, float en, float ca, bool heat, int bu, float ov, ref Harm H, ref Rand r)
    {
        var T = v.Ty; int n = v.Cs.Length; bool big = ca >= 37; Span<Vector3> feet = stackalloc Vector3[n]; for (int i = 0; i < n; i++) feet[i] = v.Feet(i); bool sm = T.V.Cw && heat && ca < 100; int ns = (int)MathF.Round(Math.Clamp(ca / 12 * (.6f + en) * (heat ? sm ? .42f : .7f : 1), ca >= 12 ? 2 : 1, 12) + ov * 5);
        Beam(v, feet, E, Jit(D, .22f, ref r), heat ? .8f + en * 2.6f : .5f + en * 4.6f, true, big, ca, sm, ref H, ref r); for (int i = 0; i < ns; i++) Beam(v, feet, E, Jit(D, 1.15f, ref r), 2.3f, false, big, ca, sm, ref H, ref r);
        if (bu > 0) { var C0 = E + D * (.5f + r.F() * .6f); for (int i = 0; i < bu; i++) { float a = r.F() * C.TAU, y = Math.Clamp(r.F() * 1.6f - .9f, -1, 1), q = MathF.Sqrt(MathF.Max(0, 1 - y * y)); Beam(v, feet, C0, new(MathF.Sin(a) * q, y, MathF.Cos(a) * q), 2, false, big, ca, sm, ref H, ref r); } }
        if (part >= 3 && big) { if (T.Ring.On && v.Ring == 0 && r.P(.20f)) { v.Ring = 2; H.Parts |= PRing; } if (r.P(.13f)) GunOut(v, ref H); } else if (T.U.Length == 0 && big && face == 0 && r.P(.14f)) GunOut(v, ref H);
    }
    static Vector3 Jit(Vector3 d, float s, ref Rand r) => Vector3.Normalize(new Vector3(d.X + (r.F() - .5f) * s, d.Y + (r.F() - .5f) * s * .7f, d.Z + (r.F() - .5f) * s));
    // 一块碎片（或者主弹体）在车里走：先碰到谁算谁。主弹体能接着穿，碎片碰到一样就停
    void Beam(VehRec v, ReadOnlySpan<Vector3> feet, Vector3 o, Vector3 d, float len, bool main, bool big, float ca, bool sm, ref Harm H, ref Rand r)
    {
        var T = v.Ty; Span<float> ts = stackalloc float[40]; Span<sbyte> id = stackalloc sbyte[40]; int n = 0; float k = d.X * d.X + d.Z * d.Z, rad = main ? .24f + ca * .0008f : .22f;
        for (int i = 0; i < feet.Length && n < 32; i++) { if (v.Cs[i] == 0) continue; var s = feet[i]; float t = k < .02f ? 0 : ((s.X - o.X) * d.X + (s.Z - o.Z) * d.Z) / k; if (t < 0 || t > len) continue; float x = o.X + d.X * t - s.X, z = o.Z + d.Z * t - s.Z, y = o.Y + d.Y * t - s.Y; if (x * x + z * z < rad * rad && y > -.05f && y < .98f) { ts[n] = t; id[n++] = (sbyte)i; } }
        void Part(in Bx6 b, sbyte w, bool side, Span<float> ts_, Span<sbyte> id_) { if (!b.On || !b.Slab(o, d, out float t0, out _, out _, out _) || t0 >= len) return; t0 = MathF.Max(0, t0); if (side && MathF.Abs(o.X + d.X * (t0 + .15f)) < T.Ti * .42f) return; ts_[n] = t0; id_[n++] = w; }     // 油箱、弹药架贴着两壁，当中是空的
        Part(T.Eng, -1, false, ts, id); Part(T.Fuel, -2, true, ts, id); Part(T.Trn, -3, false, ts, id); Part(T.Amm, -4, true, ts, id); if (T.Bus.On) { var u = T.U[0]; float a = v.TurA(0); var o2 = VehRec.Rot(o - new Vector3(u.X, u.Y, u.Z), a); var d2 = VehRec.Rot(d, a); if (T.Bus.Slab(o2, d2, out float t0, out _, out _, out _) && t0 < len) { ts[n] = MathF.Max(0, t0); id[n++] = -4; } }
        float left = len, sf = sm ? .38f : 1; while (n > 0)
        {
            int b = 0; for (int i = 1; i < n; i++) if (ts[i] < ts[b]) b = i; float t = ts[b]; int q = id[b]; ts[b] = ts[--n]; id[b] = id[n]; if (t > left) return;
            if (q >= 0) { if (v.Cs[q] == 0) continue; if (!main && r.P(.45f)) return; Man(v, q, r.P(main ? big ? .80f : .55f : .26f), ref H, ref r); if (!main) return; left -= .3f; continue; }          // 小碎片有时只是划破衣服
            switch (q)
            {
                case -4: v.Amm = Math.Max(v.Amm, (byte)1); if (r.P(main && big ? sm ? .48f : .66f : .12f)) H.Amm = true; break;
                case -2: v.Fuel = Math.Max(v.Fuel, (byte)1); if (r.P(main ? big ? .62f * sf : .14f : .09f) && H.Fire == 0) H.Fire = 1; break;
                case -1: { int s = main ? big ? r.P(sm ? .38f : .62f) ? 2 : 1 : r.P(.28f) ? 2 : 1 : r.P(.10f) ? 1 : 0; if (s > v.Eng) { v.Eng = (byte)s; H.Parts |= PEng; } if (main && r.P(big ? .45f * sf : .07f) && H.Fire == 0) H.Fire = 2; break; }
                case -3: { int s = !main ? 0 : big ? r.P(sm ? .35f : .55f) ? 2 : 1 : r.P(.15f) ? 2 : 0; if (s > v.Trn) { v.Trn = (byte)s; H.Parts |= PTrn; } break; }
            }
            if (!main) return; left -= 1.1f;
        }
    }
    // 车里一个人中了：死或者伤；伤了再伤四成救不回来
    void Man(VehRec v, int i, bool dead, ref Harm H, ref Rand r) { if (i < 0 || v.Cs[i] == 0) return; if (dead || v.Cs[i] == 1 && r.P(.4f)) { v.Cs[i] = 0; v.CsT[i] = B.T; H.Dead++; v.U.Dm(Why.Cas, 60f / v.Cs.Length); } else { v.Cs[i] = 1; H.Hurt++; v.U.Dm(Why.Cas, 18f / v.Cs.Length); } }
    void Track(VehRec v, bool left, int s, ref Harm H) { ref byte k = ref v.TrackL; if (!left) k = ref v.TrackR; if (k >= s) return; k = (byte)s; H.Parts |= left ? PL : PR; if (s > 1) { Halt(v, v.Ty.V.Whl ? "轮子坏了" : "履带断了"); B.Say(new Ev { T = EvT.TrackOff, P = v.World(new(left ? v.Hw : -v.Hw, .5f, 0)), A = v.U.Id, B = left ? 0 : 1, Fac = v.U.Fac }); } }
    void Halt(VehRec v, string why) { v.Immobile = true; v.Halt = why; v.Rep = 0; v.BackT = 0; ((VehBrain)v.U.Brain).Stop(); }
    void GunOut(VehRec v, ref Harm H) { int k = -1; for (int i = 0; i < v.Wp.Length; i++) if (!v.Wp[i].Ko && v.Ty.V.W[i].K == 'g') { k = i; break; } if (k < 0) for (int i = 0; i < v.Wp.Length; i++) if (!v.Wp[i].Ko) { k = i; break; } if (k < 0) return; v.Wp[k].Ko = true; v.Wp[k].Left = 0; H.Parts |= PGun; }

    // 只算外露部件，不再判一次穿甲。直接打中履带的破甲弹已在接触时算过该侧履带。
    void BlastGear(VehRec v, in HullHit h, Vector3 E, float kg, bool jet, ref Harm H, ref Rand r)
    {
        var T = v.Ty;
        bool low = h.Part is 1 or 2 || E.Y < T.Up.Y0 + .2f;
        for (int s = 0; s < 2; s++)
        {
            if (jet && h.Part == s + 1) continue;
            bool near = h.Part is 1 or 2 ? h.Part == s + 1 : h.Plane == 1 ? E.X > 0 == (s == 0) : true;
            if (r.P((near ? low ? .16f + kg * .03f : .03f + kg * .01f : .02f + kg * .006f) * (T.V.Whl ? 1.2f : 1)))
                Track(v, s == 0, kg > 5 || r.P(.5f) ? 2 : 1, ref H);
        }
        if (v.Opt == 0 && r.P(.05f + kg * .012f)) { v.Opt = 1; H.Parts |= POpt; }
        if (h.Part >= 3 && T.Ring.On && v.Ring == 0 && r.P(kg * .011f)) { v.Ring = 2; H.Parts |= PRing; }
        if (h.Plane == 0 && r.P(kg * .009f)) GunOut(v, ref H);
    }

    // 高爆弹直接砸在车上：薄的炸穿，厚的断履带、碎镜子、震伤人
    void HitHE(VehRec v, in HullHit h, Vector3 E, Vector3 D, float kg, ref Rand r)
    {
        var T = v.Ty; var H = new Harm(); float A = Wall(v, h.Part, h.Plane, h.Cos, false, ref r) * (h.Part is 1 or 2 ? 1.2f : 1); bool ok = 9 + 2.6f * kg > A; v.Stun = MathF.Min(5, v.Stun + .4f + kg * .1f); v.Holes.Add((E, v.Localv(h.N), ok ? .06f : .03f)); if (v.Holes.Count > 14) v.Holes.RemoveAt(0); v.Soot = MathF.Min(.6f, v.Soot + .06f + kg * .006f); v.ImpactT = B.T; v.Pierced = ok; B.Say(new Ev { T = ok ? EvT.HullPen : EvT.HullHit, P = h.P, V = v.Dirw(D), A = v.U.Id, B = _bu, C = h.Part, HullKind = Contact2.Fragment, F = 30 + kg * 4, G = h.Plane, Fac = _bf });
        if (ok) { v.Pen++; Punch(v, E, D, h.Part, h.Plane, .5f, 40 + kg * 2, false, (int)MathF.Round(Math.Clamp(7 + kg * 1.1f, 8, 34)), 0, ref H, ref r); Riders(v, 40 + kg * 3, false, ref r); } else if (kg > 12) for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && r.P((kg - 8) * .0045f)) Man(v, i, r.P(.25f), ref H, ref r);
        BlastGear(v, h, E, kg, false, ref H, ref r);
        if (T.En != 'M' && h.Plane == (T.En == 'R' ? 2 : 0) && v.Eng == 0 && r.P(kg * .02f)) { v.Eng = 1; H.Parts |= PEng; if (r.P(.2f)) H.Fire = 2; }
        if (T.Op > 0) for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && (T.Op >= 1 || !T.S[v.At[i]].Drv) && r.P(T.Op * .5f * MathF.Min(1, .25f + kg * .05f))) Man(v, i, r.P(.5f), ref H, ref r); After(v, ref H, ok, true, 40 + kg * 3, false, ref r);
    }

    // ---------- 旁边爆炸 ----------
    public void Blast(Vector3 p, float w, float nFrag, int byUnit, byte byFac, ref Rand r)
    {
        if (All.Count == 0 && Bail.Count == 0) return; float kg = Kg(w), R = 3 * MathF.Pow(kg, .42f), reach = MathF.Max(2.4f, .35f * R); By(-1, byUnit, byFac, p, Cause.Blast); Shake(p, R, w);
        foreach (var b in All) { var v = b.R; if (v.Dead || b.U.State == UState.Wait) continue; float dx = v.X - p.X, dz = v.Z - p.Z, e = v.Ty.R + reach; if (dx * dx + dz * dz > e * e) continue; var l = v.Local(p); float a = MathF.Max(0, MathF.Abs(l.X) - v.Hw), c = MathF.Max(0, MathF.Abs(l.Z) - v.Hl), y = MathF.Max(0, l.Y - v.Ty.Top), d = MathF.Sqrt(a * a + c * c + y * y); if (d >= reach || B.Tick - v.DirTick <= 1 && d < 1) continue; if (y > 3) d += y * .5f; Near(v, l, w, kg, R, d, nFrag > 20, l.Y > v.Ty.Top, ref r); }
    }
    void Near(VehRec v, Vector3 l, float w, float kg, float R, float d, bool frag, bool air, ref Rand r)
    {
        var T = v.Ty; var V = T.V; float k = MathF.Max(0, 1 - d / MathF.Max(2.6f, R * .45f)), q = kg * k; if (q <= 0) return; Note(v); var H = new Harm(); bool bad = false; v.Stun = MathF.Min(4, v.Stun + q * .05f); bool under = MathF.Abs(l.X) < v.Hw + .1f && MathF.Abs(l.Z) < v.Hl + .1f && l.Y < .9f, touch = !under && d < .4f;
        if (under)
        {
            // 压上地雷、手榴弹滚到肚子底下：履带先断，药多的掀穿车底
            bool side = MathF.Abs(l.X) > T.Ti * .6f; if (r.P(w > 2.5f ? side ? 1 : .6f : MathF.Min(.6f, w * (V.Whl ? 2 : .8f)))) Track(v, l.X > 0, w > .4f || r.P(.4f) ? 2 : 1, ref H); if (w > 8 && r.P(.5f)) Track(v, l.X <= 0, 2, ref H); v.Stun = MathF.Min(5, v.Stun + .4f + w * .35f);
            if (22 * MathF.Sqrt(w) * (side ? .5f : 1) > T.Plate(4, false) * (.9f + .24f * r.F())) { bad = true; v.Pen++; Punch(v, new(l.X, T.Low.Y0, l.Z), Vector3.UnitY, 0, 4, .5f, 40 + w * 6, false, (int)Math.Clamp(6 + w * 2, 6, 26), 0, ref H, ref r); Riders(v, 40 + w * 8, false, ref r); if (r.P(.12f + w * .02f)) H.Fire = 1; }
        }
        else if (touch && w > .15f)
        {
            // 贴着放的炸药包、集束手榴弹：接触爆炸，厚度按药量的平方根
            int face = l.Y > T.Top - .4f ? 3 : MathF.Abs(l.Z) > v.Hl - .2f ? l.Z > 0 ? 0 : 2 : 1; if (l.Y < 1.1f && r.P(MathF.Min(.9f, w * .7f))) Track(v, l.X > 0, w > .5f ? 2 : 1, ref H); if (T.Eng.On && l.Z > T.Eng.Z0 - .3f && l.Z < T.Eng.Z1 + .3f && face != 0 && r.P(MathF.Min(.8f, w * .5f))) { v.Eng = (byte)(w > 1.5f || r.P(.3f) ? 2 : Math.Max(v.Eng, (byte)1)); H.Parts |= PEng; if (r.P(.3f)) H.Fire = 2; }
            if (28 * MathF.Sqrt(w) > T.Plate(face, false) * (.9f + .24f * r.F())) { bad = true; v.Pen++; var e = new Vector3(Math.Clamp(l.X, -T.Ti, T.Ti), Math.Clamp(l.Y, T.Low.Y0 + .1f, T.Top), Math.Clamp(l.Z, T.Up.Z0, T.Up.Z1)); var o = face == 3 ? -Vector3.UnitY : face == 1 ? new Vector3(-MathF.Sign(l.X), 0, 0) : new Vector3(0, 0, -MathF.Sign(l.Z)); Punch(v, e, o, face == 3 && T.U.Length > 0 ? 3 : 0, face, .5f, 40 + w * 8, false, (int)Math.Clamp(6 + w * 4, 6, 26), 0, ref H, ref r); Riders(v, 40 + w * 10, false, ref r); }
        }
        else if (r.P(MathF.Min(.75f, q * .013f * (V.Whl ? 1.5f : 1)))) Track(v, l.X > 0, q > 4 && r.P(.7f) ? 2 : 1, ref H);
        // 薄钢板挡不住近处的大弹片
        float op = v.Exposed, ap = (5 + MathF.Pow(kg, .55f) * 2.1f) * k, A = T.Arm[op >= 1 ? 2 : 1] * .85f; if (frag && ap > A)
        {
            int n = (int)MathF.Round(Math.Clamp((ap / A - 1) * 3 + kg * .05f, 1, 9)); var from = v.World(l); for (int i = 0; i < n; i++) { var to = v.World(new((r.F() - .5f) * v.Hw * 1.6f, T.Low.Y0 + .1f + r.F() * (T.Up.Y1 - T.Low.Y0 - .1f), (r.F() - .5f) * v.Hl * 1.8f)); var h = default(HullHit); if (!Cast(v, from, from + (to - from) * 1.3f, 1, ref h) || h.Part >= 3) continue; Punch(v, v.Local(h.P), v.Localv(Vector3.Normalize(to - from)), h.Part, h.Plane, .35f, 12, false, 0, 0, ref H, ref r); bad = true; if (r.P(.3f)) Rider(v, .6f, ref r); }
        }
        // 敞顶的：弹片从上头进来
        if (op > 0 && frag) { float p = op * (air ? .8f : .45f) * k * MathF.Min(1, (w < .25f ? .35f : .25f) + kg * .05f); for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && (op >= 1 || !T.S[v.At[i]].Drv) && r.P(p)) Man(v, i, r.P(.5f), ref H, ref r); if (v.U.Riders is { Count: > 0 }) for (int i = 0; i < 4; i++) if (r.P(p)) Rider(v, .7f, ref r); }
        // 几百公斤的航弹落在跟前：连车带人掀翻
        if (kg > 90 && d < 1.2f + MathF.Pow(kg, .4f) * .42f && r.P(.85f * k)) { for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && r.P(.7f)) Man(v, i, r.P(.75f), ref H, ref r); Track(v, true, 2, ref H); Track(v, false, 2, ref H); GunOut(v, ref H); H.Big = true; }
        if (H.Dead + H.Hurt + H.Parts + H.Fire > 0 || H.Amm || bad || H.Big) After(v, ref H, bad || H.Big, q > 6 || under || touch, 30 + kg, false, ref r); else v.Cond();
    }

    // 汽油、喷火器、火海：火从格栅、缝里进去，点着发动机。网页版喷一口（约 1.5 秒）一成起火
    public void Burn(Vector3 p, float R, float kw, float dt, int byUnit, byte byFac, ref Rand r)
    {
        foreach (var o in Bail) if (o.St is >= 0 and < 2 && M0.Hyp(o.X - p.X, o.Z - p.Z) < R && r.P(dt * .5f)) Drop(o, ref r); foreach (var b in All)
        {
            var v = b.R; if (v.Dead || b.U.State == UState.Wait) continue; var l = v.Local(p); float a = MathF.Max(0, MathF.Abs(l.X) - v.Hw), c = MathF.Max(0, MathF.Abs(l.Z) - v.Hl); if (a * a + c * c > R * R || l.Y > v.Ty.Top + R || l.Y < -2) continue; By(-1, byUnit, byFac, p, Cause.Fire); Note(v); v.Soot = MathF.Min(.6f, v.Soot + .02f * dt); float q = dt / 1.5f * Math.Clamp(kw / 150, .2f, 1.5f), op = v.Exposed; var H = new Harm();
            for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && r.P((.05f * op + .012f) * q * (op > 0 ? 3 : 1))) Man(v, i, r.P(.5f), ref H, ref r); if (r.P(.10f * (1 + op) * q)) H.Fire = 2; v.U.Morale -= 2 * q; if (H.Dead + H.Hurt + H.Fire > 0) After(v, ref H, false, false, 10, false, ref r);
        }
    }
}
