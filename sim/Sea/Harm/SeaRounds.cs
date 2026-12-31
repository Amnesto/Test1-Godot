using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 弹丸：瞄准、射程、落速，真飞，碰到船、水、陆地、空中到时炸开各是一件事。
// 先并行飞（每发只写自己那一格），再按（时间，次序）逐个结算；弹跳起来、从船里穿出去、钻进水里还要接着走的，同一步里再飞几轮，不丢时间。
// 一步 .1 秒里弹道弯下去不到两厘米，所以求交拿这一段的弦就够；船在这一步里也在动，两头各按那一刻船的位姿换到船坐标里再求交
public sealed partial class SeaRounds : SeaShots
{
    const int None = -1, Water = -2, Ground = -3, Air = -4, Rounds = 8; public const float Crit = .122f;      // Crit 圆弹贴着水面跳起来的最大入水角（弧度），18°/√(铁和水的密度比)
    int[] _at = new int[8192], _hit = new int[8192], _re = new int[8192]; float[] _when = new float[8192], _key = new float[8192]; ShipHit[] _sh = new ShipHit[8192]; Action<int> _fly, _again;
    public override void Start() { _fly = Fly1; _again = k => Fly1(_re[k]); if (B.Db.Steel.TryGetValue("wrought", out var i)) _iron = i.S; if (B.Db.Steel.TryGetValue("mild", out var m)) _mild = m.S; if (B.Db.Steel.TryGetValue("oak", out var w)) _oak = B.Db.WoodOf(w.Id);
        // 这一场用得上的射表先算好：打起来再算，头一发要停顿几毫秒
        var need = new System.Collections.Generic.HashSet<int>(); foreach (var s in B.Ships) foreach (ref readonly var g in s.H.Mounts.AsSpan()) if (g.Gun >= 0) foreach (short k in B.Db.Guns[g.Gun].Shells) need.Add(k); var all = new int[need.Count]; need.CopyTo(all); B.Par(all.Length, i => { var a = B.Db.AmmoOf(all[i]); if (a.V0 > 1) SeaArc.Of(a, a.V0); });
    }

    public override bool Aim(AmmoDef a, float v0, Vector3 from, Vector3 to, Vector3 vt, Vector3 vs, bool high, out Vector3 v, out float tof) => SeaArc.Aim(a, v0, from, to, vt, vs, B.Wind, high, out v, out tof);
    public override float Range(AmmoDef a, float v0, float elMax) { if (elMax <= 0 || !(v0 > 1)) return 0; var t = SeaArc.Of(a, v0); float k = v0 / t.V0; return t.Reach(elMax) * k * MathF.Sqrt(k); }
    public override void At(AmmoDef a, float v0, float d, out float v, out float fall, out float tof) { var t = SeaArc.Of(a, v0); float u = t.Find(MathF.Max(0, d)); v = t.Speed(u); fall = t.Fall(u); tof = t.Time(u); }

    // 水里每走一米速度掉几成（e 的几分之一）。圆弹带着气泡走，尖头弹看它能不能直着走
    static float WetK(AmmoDef a) => .5f * SeaC.Water * 1000 * C.PI * .25f * a.Dc * a.Dc * (a.Shape == DragShape.Sphere ? .35f : M0.Mix(1.1f, .15f, Math.Clamp(a.Dive, 0, 1))) / a.M;

    void Fly1(int i)
    {
        ref var s = ref B.Shots.A[i]; _at[i] = None; if (s.Dead) return; if (s.Wait >= SeaC.DT) { s.Wait -= SeaC.DT; return; }
        float t0 = s.Wait, h = SeaC.DT - t0; s.Wait = 0; var a = B.Db.AmmoOf(s.Ammo); int who = None; float best = 2; ShipHit hit = default; if (s.Fuse > 0 && s.Fuse <= h) { h = s.Fuse; who = Air; best = 1; }
        var p = s.P; var v = s.V; var q = p; var w = v; if (s.Wet) { float u = v.Length(); if (u < 45) { s.Dead = true; return; } float k = WetK(a), x = k * u * h; q = p + v * (MathF.Log(1 + x) / (k * u)); w = v / (1 + x); }
        else { var b = new SeaArc.Body(a); int n = b.Kb * .3f * v.Length() * h > .05f ? 3 : 1; for (int k = 0; k < n; k++) SeaArc.Step(ref q, ref w, b, B.Wind, h / n, s.T + h * k / n); }
        float lo = MathF.Min(p.Y, q.Y), wide = s.N > 1 ? 3 * Wide(s, p) : 0, step = Vector3.Distance(p, q); if (lo < B.TopMax + 2 + wide)
        {
            Span<int> id = stackalloc int[128]; var mid = (p + q) * .5f; int m = B.Near(mid.X, mid.Z, B.RadMax + step * .5f + 6 + wide, id); for (int k = 0; k < m; k++)
            {
                var o = B.Ships[id[k]]; if (o.Id == s.Ship || o.Id == s.Past - 1 || !o.Here) continue; var c = o.A.O - p; var d = q - p; float g = Math.Clamp(Vector3.Dot(c, d) / MathF.Max(1e-6f, step * step), 0, 1), far = o.H.Rad + 4 + wide; if ((c - d * g).LengthSquared() > far * far) continue;
                float k0 = t0 / SeaC.DT, k1 = (t0 + h) / SeaC.DT; Vector3 la = Vector3.Lerp(o.A0.Local(p), o.A.Local(p), k0), lb = Vector3.Lerp(o.A0.Local(q), o.A.Local(q), k1); bool on = B.Sys.Hulls.Ray(o, la, lb, out var x) || s.N <= 1 && !s.Wet && (Gapped(o.H, la, lb, out x) || o.Dmg.Open && o.T.Rowers > 0 && o.Hands > 0 && o.Dmg.Shell != null && Heads(o.H, o.Dmg.Shell.K, la, lb, out x)); float t = on ? x.T : 2;
                if (s.N > 1) { var f = lb - la; float l = f.X * f.X + f.Z * f.Z, z = l > 0 ? -(la.X * f.X + la.Z * f.Z) / l : 2; if (z is >= 0 and <= 1 && z < t) { t = z; x = default; } }                              // 弹束：中心没碰到船，从船中间过的那一刻也算到了
                if (t < best || t == best && o.Id < who) { best = t; who = o.Id; hit = x; }
            }
        }
        if (!s.Wet && lo < B.Env.Waves.Top) { int n = MathF.Abs(q.Y - p.Y) < step * .2f ? Math.Clamp((int)(step / 15), 1, 4) : 1; float k0 = 0; for (int k = 1; k <= n; k++) { float k1 = k / (float)n; var z = p + (q - p) * k1; if (z.Y >= B.WaterY(z.X, z.Z)) { k0 = k1; continue; } for (int j = 0; j < 7; j++) { float c = (k0 + k1) * .5f; z = p + (q - p) * c; if (z.Y < B.WaterY(z.X, z.Z)) k1 = c; else k0 = c; } if (k1 < best) { best = k1; who = Water; } break; } }
        if (B.Map.Any && lo < B.Map.Max && B.Map.Hit(p, q, out float e) && e < best) { var z = p + (q - p) * e; if (s.Wet || B.Map.Y(z.X, z.Z) > -.5f) { best = e; who = Ground; } } else if (s.Wet && q.Y < -B.Map.Depth(q.X, q.Z)) { s.Dead = true; return; }
        float done = who == None ? h : h * best; if (s.Fuse > 0) s.Fuse = MathF.Max(who is None or Air ? 0 : 1e-4f, s.Fuse - done); s.T += done; if (who == None) { s.P = q; s.V = w; if (s.T > 300) s.Dead = true; return; } s.P = p + (q - p) * best; s.V = v + (w - v) * best; _at[i] = who; _when[i] = t0 + done; _sh[i] = hit;
    }
    // 弹束散开多宽：一个标准差几米
    static float Wide(in SeaShot s, Vector3 p) => MathF.Max(.05f, s.Spread * Vector3.Distance(p, s.P0));

    public override void Fly()
    {
        int n = B.Shots.N; if (n == 0) return; if (_at.Length < n) { int c = B.Shots.A.Length; _at = new int[c]; _hit = new int[c]; _re = new int[c]; _when = new float[c]; _key = new float[c]; _sh = new ShipHit[c]; }
        B.Par(n, _fly, 16); int m = 0; for (int i = 0; i < n; i++) if (_at[i] != None) { _key[m] = _when[i]; _hit[m++] = i; }
        for (int g = 0; m > 0; g++) { Array.Sort(_key, _hit, 0, m); int c = 0; for (int k = 0; k < m; k++) if (Land(_hit[k]) && g < Rounds) _re[c++] = _hit[k]; if (c == 0) break; B.Par(c, _again, 16); m = 0; for (int k = 0; k < c; k++) if (_at[_re[k]] != None) { _key[m] = _when[_re[k]]; _hit[m++] = _re[k]; } }
    }

    // 一件事的结算。返回 true：还要接着走
    bool Land(int i)
    {
        ref var s = ref B.Shots.A[i]; var a = B.Db.AmmoOf(s.Ammo); int w = _at[i]; s.Wait = _when[i]; bool more = w switch { Water => Splash(ref s, a), Ground => Earth(ref s, a), Air => Pop(ref s, a), _ => s.N > 1 ? Bundle(ref s, a, B.Ships[w]) : Strike(ref s, a, B.Ships[w], _sh[i]) }; if (!more) s.Dead = true; return more;
    }
    BurstDef Load(in SeaShot s, AmmoDef a) => a.Burst >= 0 && !s.Dud ? B.Db.BurstOf(a.Burst) : null;
    bool Pop(ref SeaShot s, AmmoDef a)
    {
        var w = Load(s, a); if (w == null) return false; if (s.Wet) { B.Say(EvT.UnderBoom, s.P, -1, f: w.W, g: -s.P.Y, fac: s.Fac); B.Sys.Harm.Under(s.P, w.W, s.Ship, s.Fac, s.Arm, B.Main); return false; }
        B.Say(EvT.Airburst, s.P, s.Ammo, f: w.W, fac: s.Fac); B.Sys.Harm.Burst(s.P, w, s.Ship, s.Fac, s.Arm, B.Main); return false;
    }
    bool Earth(ref SeaShot s, AmmoDef a) { if (s.Wet) return false; var w = Load(s, a); if (w != null) { B.Say(EvT.Boom, s.P, s.Ammo, f: w.W, fac: s.Fac); B.Sys.Harm.Burst(s.P + new Vector3(0, .3f, 0), w, s.Ship, s.Fac, s.Arm, B.Main); } else if (a.M > .2f) { B.Say(EvT.Impact, s.P, -1, 1, s.Ammo, .5f * a.M * s.V.LengthSquared(), fac: s.Fac); } return false; }

    // 碰到水面：跳起来、炸开，或者钻进去接着走
    bool Splash(ref SeaShot s, AmmoDef a)
    {
        if (s.N > 1) { Span<int> id = stackalloc int[64]; float r = 4 * Wide(s, s.P); int n = B.Near(s.P.X, s.P.Z, B.RadMax + r, id); for (int k = 0; k < n; k++) { var o = B.Ships[id[k]]; if (o.Id == s.Ship || o.Id == s.Past - 1 || !o.Here || SeaM.Dist(o.P.X, o.P.Z, s.P.X, s.P.Z) > o.H.Rad + r) continue; Bundle(ref s, a, o); } if (s.N > 0 && a.M > .02f) B.Say(EvT.Splash, s.P, s.Ship, s.Tgt, s.Ammo, a.M, s.N, fac: s.Fac); return false; }
        const float e = .4f; float y = B.WaterY(s.P.X, s.P.Z); var nn = Vector3.Normalize(new Vector3(y - B.WaterY(s.P.X + e, s.P.Z), e, y - B.WaterY(s.P.X, s.P.Z + e))); float u = s.V.Length(), vn = Vector3.Dot(s.V, nn), ang = MathF.Asin(Math.Clamp(-vn / MathF.Max(1, u), 0, 1)); var r0 = B.Rng(s.Id, Use.SeaHit, (int)(s.T * 1000)); var w = Load(s, a);
        if (w != null && a.Fuze == 1) { B.Say(EvT.Splash, s.P, s.Ship, s.Tgt, s.Ammo, a.M, fac: s.Fac); B.Say(EvT.Boom, s.P, s.Ammo, f: w.W, fac: s.Fac); B.Sys.Harm.Burst(s.P + new Vector3(0, .2f, 0), w, s.Ship, s.Fac, s.Arm, B.Main); return false; }
        B.Say(EvT.Splash, s.P, s.Ship, s.Tgt, s.Ammo, a.M, fac: s.Fac); if (Skips(a, ang, u, r0.F()))                       // 跳起来的那一下也溅水
        {
            float k = ang / Crit; s.V = (s.V - nn * vn) * (.96f - .3f * k) - nn * (vn * .8f); s.P += nn * .06f; B.Say(EvT.Ricochet, s.P, -1, 2, s.Ammo, a.M, fac: s.Fac); B.Events.AsLast().V = s.V; return true;
        }
        if (a.Kind <= Contact2.Blunt || a.M < .5f) return false; s.Wet = true; s.P -= nn * .02f; if (w != null && a.Fuze == 2 && s.Fuse <= 0) s.Fuse = a.FuzeT > 0 ? a.FuzeT : .02f; return true;
    }
    // 跳不跳。尖头的旋转弹能在稍陡一点的角度跳起来；慢了水托不住
    public static bool Skips(AmmoDef a, float ang, float u, float x) => a.Kind is Contact2.Ball or Contact2.Shot && u > 60 && x < 1.4f * (1 - ang / (a.Shape == DragShape.Sphere ? Crit : Crit * 1.08f));
}
static class SeaLast { public static ref Ev AsLast(this System.Collections.Generic.List<Ev> l) => ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(l)[l.Count - 1]; } // 刚说的那条事件，补填它的 V
