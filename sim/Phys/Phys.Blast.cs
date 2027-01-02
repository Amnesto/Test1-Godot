using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 爆炸（冲击波、破片、弹坑、压制）和火（喷火、燃油、着火的人）。见 docs/spec/physics.md 第 8、11 节
// 撒钢珠的（榴霰弹、定向雷）已经报过 Airburst，装药不到 0.3 千克就不再报 Boom，免得画两遍、响两声。Boom 事件：P 地点，A=弹种（−1 不是弹丸，比如殉爆、手榴弹）B=BurstDef 号 C=0 地面 1 空中 2 屋里 3 水里 4 埋在土里，F=当量千克，G=弹坑半径（0 没有坑）
public sealed partial class Phys
{
    struct Bx { public Vector3 P, V; public short Burst, Ammo; public int Man, Un, In; public byte Fac, Mode; public float Due, Depth, T0; }
    // 按实际起爆顺序报告发射编队、出膛时刻和爆点。延期引信等到爆炸才报告。
    internal event Action<int, float, Vector3> ShellBurst;
    readonly List<Bx> _bx = [], _timed = []; float[] _bd = new float[256], _ud = []; int[] _bi = new int[256]; readonly List<int> _ul = []; const int SEC = 72; readonly float[] _sec = new float[SEC];
    void InitBlast() { _ud = new float[B.Units.Count]; Array.Fill(_ud, 1e9f); _burnT = new float[B.M.N]; _burnU = new int[B.M.N]; _burnF = new byte[B.M.N]; }

    void Queue(in Boom b) { int h = b.In >= 0 && b.In < B.L.D.Houses.Length && InHouse(b.In, b.P) ? b.In : -1; float g = b.P.Y - B.L.Y(b.P.X, b.P.Z); Queue(new Bx { P = b.P, V = b.V, Burst = b.Burst, Ammo = -1, Man = b.Man, Un = b.Un, In = h, Fac = b.Fac, Mode = h >= 0 ? (byte)2 : g > 1.5f ? (byte)1 : (byte)0, Due = b.Delay > 0 ? B.T + b.Delay : 0 }); } // In 默认是 0，所以要核对真在那栋房子里
    void Queue(in Bx b) { if (b.Burst < 0 || b.Burst >= Db.Bursts.Length) throw new ArgumentException($"没有这种爆炸：{b.Burst}"); if (b.Due > B.T) _timed.Add(b); else _bx.Add(b); }
    void Timed() { int k = 0; for (int i = 0; i < _timed.Count; i++) if (_timed[i].Due <= B.T + 1e-4f) _bx.Add(_timed[i]); else _timed[k++] = _timed[i]; _timed.RemoveRange(k, _timed.Count - k); }
    bool InHouse(int i, Vector3 p) { var h = B.L.D.Houses[i]; h.Local(p.X, p.Z, out float x, out float z); return MathF.Abs(x) < h.W / 2 + .6f && MathF.Abs(z) < h.D / 2 + .6f; }

    void Burst(in Bx b)
    {
        if (b.Ammo >= 0 && b.Man < 0) ShellBurst?.Invoke(b.Un, b.T0, b.P);
        var d = Db.Bursts[b.Burst]; var L = B.L; var M = B.M; var P = b.P; float gy = L.Y(P.X, P.Z), h = P.Y - gy, w = d.W, frag = d.NFrag * (d.FragEff > 0 ? d.FragEff : .3f); bool inside = b.In >= 0, air = !inside && h > 2;
        if (b.Mode == 4) { frag *= MathF.Exp(-b.Depth / .35f); w *= MathF.Exp(-b.Depth / 1.5f); } else if (b.Mode == 3) { frag *= .15f; w *= .6f; }        // 埋进土里、水里闷住了
        float cb = MathF.Cbrt(MathF.Max(1e-4f, w)), wg = !inside && h < .8f * cb + .3f ? w * 1.6f : w, R = 9.5f * cb, sup = MathF.Min(46, MathF.Min(18.9f * MathF.Pow(MathF.Max(1e-4f, w), .303f), 19 * MathF.Sqrt(w))); if (d.BallN > 60) { sup = 17; R = MathF.Max(R, 10); }    // R 和压制量照网页版折算成当量
        float rf = d.NFrag > 0 ? MathF.Min(60, 6 * MathF.Pow(d.NFrag, .33f)) : 0, rad = MathF.Max(rf, 1.9f * R); int n = 0; var r = new Rand(B.Seed, B.Tick, b.Man * 31 + b.Un, Use.Blast, _bseq++);
        foreach (int i in B.Grid.Around(P.X, P.Z, rad)) { if (!M.Here(i)) continue; float dx = M.X[i] - P.X, dz = M.Z[i] - P.Z, q = dx * dx + dz * dz; if (q > rad * rad) continue; if (n == _bi.Length) { Array.Resize(ref _bi, n * 2); Array.Resize(ref _bd, n * 2); } _bd[n] = q; _bi[n++] = i; }
        Array.Sort(_bd, _bi, 0, n); Array.Fill(_sec, 1); _ul.Clear(); var eye = P; if (h < .4f) eye.Y = gy + .4f; int room = inside ? RoomAt(L.D.Houses[b.In], P) : -1; bool hall = inside && (room < 0 || L.D.Houses[b.In].Rooms.Hall), small = d.Set == 0 && d.W < .06f; float fx = P.X, fz = P.Z;
        for (int k = 0; k < n; k++)
        {
            int i = _bi[k]; if (!M.Here(i)) continue; float rh = MathF.Sqrt(_bd[k]), dx = M.X[i] - P.X, dz = M.Z[i] - P.Z; int un = M.Un[i]; var body = Db.Bodies[M.Body[i]]; var mt = M.Mnt[i]; bool flat = mt == Mount.Foot && (M.Sta[i] == Pose.Prone || M.Stunned(i, B.T)), low = mt == Mount.Foot && M.Sta[i] == Pose.Crouch;
            float top = mt switch { Mount.Horse => 2.4f, Mount.Elephant => 3.2f, Mount.Chariot => 2.2f, _ => flat ? .35f : low ? 1.05f : 1.72f }, y = M.Y[i], dy = Math.Clamp(P.Y, y + .1f, y + top) - P.Y, dist = MathF.Max(.3f, MathF.Sqrt(rh * rh + dy * dy)); if (dist < _ud[un]) { if (_ud[un] > 1e8f) _ul.Add(un); _ud[un] = dist; }
            float area = mt switch { Mount.Horse => 1.3f, Mount.Elephant => 5, Mount.Chariot => 3, _ => flat ? air ? .20f : .12f : low ? .35f : .55f }, fr = 1, fp = 1;
            bool roof = L.Roofed(M.In[i]); if (inside != roof || inside && M.In[i] != b.In) { fr = .08f; fp = .15f; }                                                                // 隔着外墙，只有门窗漏一点
            else if (inside && !hall && M.Rm[i] != room) { bool lvl = MathF.Abs(y - P.Y + .9f) < 1.9f; fr = (lvl ? .25f : .08f) * (w > 1 ? 2 : 1); fp = (lvl ? .35f : .15f) * (w > 1 ? 1.5f : 1); }   // 隔壁、楼上楼下
            float dp = Terminal.Kpa(wg, dist) * fp * (flat ? .7f : 1) * (inside && fp == 1 ? 1.6f : 1) * (mt == Mount.Elephant ? .4f : mt != Mount.Foot ? .8f : 1), mu = rf > 0 && dist < rf ? frag * area * fr / (4 * C.PI * dist * dist) : 0;
            float sh = 1; if (mu > 0 && !inside && h < 2.5f && rh > .5f) sh = Shade(dx, dz, rh, mt == Mount.Foot ? .24f : .6f, flat ? .25f : low ? .5f : .8f); mu *= sh; if (mu < .003f && dp < 24) continue;
            bool part0 = false; if (!inside && !roof && rh > .9f) { var q = new Vector3(M.X[i], y + top * .8f, M.Z[i]); if (Block(eye, q)) { mu = 0; dp *= .35f; } else { q.Y = y + top * .3f; if (Block(eye, q)) { mu *= .45f; part0 = true; } } if (mt == Mount.Foot && M.In[i] < 0) mu *= Cov[L.At(M.X[i], M.Z[i]) & 15]; }
            if (mu < .003f && dp < 24) continue; var o = Outcome.None; var z = Zone.Thorax; var by = Cause.Blast; float x = r.F(), dead = Terminal.Ramp(dp, 250, 600), dis = MathF.Max(dead, Terminal.Ramp(dp, 120, 350)); if (x < dead) o = Outcome.Dead; else if (x < dis) o = Outcome.Disabled; else if (x < dis + Terminal.Ramp(dp, 25, 70)) o = Outcome.Stunned;
            if (mt is Mount.Elephant or Mount.Chariot) { if (dis > 0) { var q = new Wound { O = Outcome.Disabled, P = MathF.Max(dis, .1f) }; Harm(i, PBeast, q, Cause.Blast, b.Man, b.Un, b.Fac, fx, fz, z, 1, ref r); } }
            if (o < Outcome.Disabled && mu > 0)
            {
                int hits = 0; float u = r.F(), pk = MathF.Exp(-mu), cum = pk; while (hits < 4 && u > cum) { hits++; pk *= mu / hits; cum += pk; } float side = MathF.Abs(M0.Wrap(MathF.Atan2(-dx, -dz) - M.Dir[i]));
                for (int q = 0; q < hits && M.Alive[i] != 0; q++)
                {
                    var t = Terminal.Frag(d.Set, small, dist, r.F()); byte part = PMan; if (mt == Mount.Horse && r.P(.7f)) part = PBeast; else if (mt is Mount.Elephant or Mount.Chariot) part = r.P(.2f) ? PCrew : PBeast; float g = r.F(); if (part0) g *= .5f; z = g < .065f ? Zone.Head : g < .09f ? Zone.Neck : g < .27f ? Zone.Thorax : g < .44f ? Zone.Arms : g < .61f ? Zone.Abdomen : Zone.Legs; // 只露出上半身时打不到腿
                    if (part == PMan && body.Shield != null && M.Shield[i] > .05f && side < 1 && r.P(.8f * MathF.Min(1, body.Shield.W * body.Shield.H * M.Shield[i]))) { float need = Terminal.EReq(t.Q, t.Dc, body.Shield.B, Terminal.Mild); if (t.E <= need) continue; float e = t.E - need; t.V *= MathF.Sqrt(e / t.E); t.E = e; }
                    bool beast = part == PBeast; var wd = Terminal.Body(ref t, beast ? body.Beast : body.Man, z, side > 1.9f, 1, beast ? Terminal.Scale(mt == Mount.Elephant ? 4000 : 500, mt == Mount.Elephant) * (mt == Mount.Elephant ? Muscle(part, ref r) : 1) : M.Wounds[i] > 0 && mt == Mount.Foot ? .6f : 1, beast ? 1.8f : 1, ref r);
                    if (mt is Mount.Elephant or Mount.Chariot) Harm(i, part, wd, Cause.Frag, b.Man, b.Un, b.Fac, fx, fz, z, 1, ref r); else { if (mt == Mount.Horse && wd.O >= Outcome.Disabled && !r.P(.85f)) wd.O = Outcome.Wounded; if (wd.O > o) { o = wd.O; by = Cause.Frag; } } if (o >= Outcome.Disabled) break;
                }
            }
            if (o != Outcome.None && mt is not (Mount.Elephant or Mount.Chariot)) B.Hurt(i, o, by, b.Man, b.Un, b.Fac, fx, fz, z, Math.Clamp(dp * .025f, 0, 8));
        }
        foreach (int u in _ul) { float q = _ud[u]; _ud[u] = 1e9f; float v = sup * (1 - q / (1.9f * R)); if (v > .2f) B.Units[u].Brain.OnPress(v, w > .02f || d.BallN > 60, P.X, P.Z, b.Un); }
        if (w > 0) foreach (var k in B.Hulls) k.Blast(P, w, d.NFrag, b.Un, b.Fac, ref r); float crater = 0;
        By(b.Man, b.Un, b.Fac); if (w > .02f) Wreck(P, w, inside, b.In); if (d.BallN > 0 && b.Ammo < 0) Spray(new Shot { P = P, V = b.V, Ammo = -1, Man = b.Man, Un = b.Un, Fac = b.Fac, SkipVeh = -1, SkipBox = -1 }, b.Burst, false);  // 不是弹丸带来的（地雷）也要把钢珠撒出去
        if (!inside && w >= .3f && b.Mode != 3 && h < 1.2f * cb) { int c = L.At(P.X, P.Z); if (c is not (3 or 4 or 7)) { crater = 1.35f * MathF.Pow(w, .25f) * (b.Mode == 4 ? 1.2f : 1) * (1 - .5f * M0.Clamp01(h / (1.2f * cb))); Dig(P.X, P.Z, crater, .36f * crater + .12f); } }
        if (d.Fire > 0) { Ignite(P, MathF.Min(1, d.Fire)); if (d.Fire > 1) AddHeat(new HeatSrc { P = P, R = MathF.Sqrt(d.Fire), Kw = 60, Dur = 10, Un = b.Un, Fac = b.Fac }); }        // Fire：0..1 是点着房子的本事；大于 1 表示带油，地上烧 10 秒，半径是它的平方根
        if (d.BallN <= 0 || d.W >= .3f) B.Say(new Ev { T = EvT.Boom, P = P, V = b.V, A = b.Ammo, B = b.Burst, C = b.Mode, F = d.W, G = crater, Fac = b.Fac });
    }
    int _bseq;
    // 前面的人替后面的人挡破片：四周分 72 个方向，每个方向记还剩几成。返回这个人那边现在剩几成，然后把他自己挡掉的扣掉
    float Shade(float dx, float dz, float r, float half, float dense)
    {
        float a = MathF.Atan2(dx, dz) * (SEC / C.TAU), e = MathF.Min(SEC / 2f - 1, MathF.Atan(half / r) * (SEC / C.TAU)), sum = 0, wt = 0; int i0 = (int)MathF.Floor(a - e), i1 = (int)MathF.Floor(a + e);
        for (int i = i0; i <= i1; i++) { float c = MathF.Min(a + e, i + 1) - MathF.Max(a - e, i); ref float s = ref _sec[((i % SEC) + SEC) % SEC]; sum += s * c; wt += c; s *= 1 - c * dense; } return wt > 0 ? sum / wt : 1;
    }
    bool Block(Vector3 a, Vector3 b) { if (B.L.Ray(a, b, out var h) && h.T < .97f || B.L.RayFort(a, b, out h) && h.T < .97f && h.Depth > .05f) return true; float best = .97f; return ObRay(a, b - a, new Vector3(1e6f, 0, 1e6f), 0, ref best, out _) >= 0; }

    // ---- 火 ----
    struct Fl0 { public HeatSrc H; public float End, Rate; public int In, N; } readonly List<Fl0> _fl = []; float[] _burnT; int[] _burnU; byte[] _burnF; readonly List<int> _burn = [];             // 身上的火烧到几时、是哪支队点的
    static float Rate(float kw) => MathF.Pow(kw, 4 / 3f);                                            // 每秒的热剂量，千瓦每平方米
    void AddHeat(HeatSrc h)
    {
        if (h.Len > 0) { var d = h.Dir == default ? Vector3.UnitZ : Vector3.Normalize(h.Dir); h.Dir = d; if (B.L.Ray(h.P, h.P + d * h.Len, out var q, B.L.InBox(h.P.X, h.P.Z, .05f))) h.Len = MathF.Max(.5f, h.Len * q.T); Ignite(h.P + d * h.Len, .5f); } else Ignite(h.P, .5f);
        var end = h.P + h.Dir * h.Len; _fl.Add(new Fl0 { H = h, End = B.T - C.DT + MathF.Max(C.DT, h.Dur), Rate = Rate(h.Kw), In = HouseAt(end, 0) }); B.Say(new Ev { T = EvT.Fire, P = h.P, V = h.Dir * h.Len, A = h.Un, F = h.R, G = h.Dur, Fac = h.Fac });
        _ul.Clear(); foreach (int i in B.Grid.Around(end.X, end.Z, h.R + 4)) { if (!B.M.Here(i)) continue; int u = B.M.Un[i]; if (_ud[u] > 1e8f && M0.Hyp(B.M.X[i] - end.X, B.M.Z[i] - end.Z) < h.R + 3) { _ud[u] = 1; _ul.Add(u); } } foreach (int u in _ul) { _ud[u] = 1e9f; if (u != h.Un) B.Units[u].Brain.OnPress(30, true, h.P.X, h.P.Z, h.Un); }
    }
    void Flames()
    {
        var M = B.M; int k = 0;
        for (int s = 0; s < _fl.Count; s++)
        {
            var f = _fl[s]; ref readonly var h = ref f.H; var m = h.P + h.Dir * (h.Len * .5f); float rr = h.R * 1.5f + h.Len * .5f;
            foreach (int i in B.Grid.Around(m.X, m.Z, rr))
            {
                if (!M.Here(i)) continue; var p = new Vector3(M.X[i], M.Y[i] + 1, M.Z[i]); float q; if (h.Len > 0) { float t = Math.Clamp(Vector3.Dot(p - h.P, h.Dir), 0, h.Len), w = .4f + (h.R - .4f) * t / h.Len; q = (p - h.P - h.Dir * t).Length() / w; if (t < .5f) continue; } else { if (MathF.Abs(p.Y - 1 - h.P.Y) > 2.5f) continue; q = M0.Hyp(p.X - h.P.X, p.Z - h.P.Z) / h.R; }
                if (q > 1.5f || M.In[i] != f.In && B.L.Roofed(M.In[i]) | f.In >= 0) continue; Bake(i, f.Rate * (q < 1 ? 1 : .16f) * C.DT, h.Un, h.Fac, h.P); if (q < 1) { if (_burnT[i] == 0) _burn.Add(i); _burnT[i] = B.T + 4; _burnU[i] = h.Un; _burnF[i] = h.Fac; }   // 出了火，衣服还要烧 4 秒
            }
            if (f.N % 5 == 0) { var r = new Rand(B.Seed, B.Tick, s, Use.Burn, 9); var e = h.P + h.Dir * h.Len; foreach (var q in B.Hulls) q.Burn(e, h.R, h.Kw, MathF.Min(.25f, MathF.Max(C.DT, h.Dur)), h.Un, h.Fac, ref r); } f.N++; if (f.End > B.T + 1e-4f) _fl[k++] = f;
        }
        _fl.RemoveRange(k, _fl.Count - k); k = 0; float slow = Rate(20) * C.DT; for (int q = 0; q < _burn.Count; q++) { int i = _burn[q]; if (!M.Here(i) || _burnT[i] <= B.T) { _burnT[i] = 0; continue; } if (_burnT[i] < B.T + 4 - C.DT * .5f) Bake(i, slow, _burnU[i], _burnF[i], new(M.X[i], 0, M.Z[i])); _burn[k++] = i; } _burn.RemoveRange(k, _burn.Count - k);
    }
    // 热剂量累积：1000 时一半人倒下，2000 时 95%。每个人能扛多少开战时就定了
    void Bake(int i, float dose, int un, byte fac, Vector3 from)
    {
        var M = B.M; float k = M.Mnt[i] == Mount.Elephant ? .2f : 1, a = M.Dose[i], b = M.Dose[i] = a + dose * k; if (a < 250 && b >= 250) B.Units[M.Un[i]].Brain.OnHurt(i, Outcome.Stunned, Cause.Fire); if (b < 200) return;   // 250 疼得受不了，脑子可以让他跑
        float r = new Rand(B.Seed, 0, i, Use.Burn).F(); if (1 - MathF.Exp(-.6931472f * MathF.Pow(b * .001f, 2.1f)) > r) B.Hurt(i, r < .4f ? Outcome.Dead : Outcome.Disabled, Cause.Fire, -1, un, fac, from.X, from.Z);
    }
}
