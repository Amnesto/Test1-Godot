using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 炮队怎么拉：几匹马、并排几匹、哪类马（n 军马 o 雇来的老马 m 骡子）、炮轴到挂钩多长、哪种前车
public sealed record Tow(int Horses, int Abreast, char Nag, float Lg, string Limber, bool Seat)
{
    public int Pairs => (Horses + Abreast - 1) / Abreast;
    public string Horse(int i) => Nag == 'm' ? "dm_m" : Nag == 'o' ? i % 3 == 1 ? "dh_d" : "dh_c" : Abreast == 2 && i % 2 == 0 ? "dh_n" : (i >> 1) % 2 != 0 ? "dh_p" : "dh_o";
}

// 架在架子上的炮、机枪、迫击炮：架子、轮子、俯仰、后坐；挂在前车后头走；拉炮的马队和套绳
public sealed partial class RigPart
{
    sealed class GunState { public RigView V; public string Model; public int Un = -1; public bool Init, Mg, Mor, Rk, Lob; public Kind K; public float El = .05f, BaseA, Hook, Seed, TipT = -9; public Vector3 TipP, TipD; public Carry C; public float CrT = -9, BxT = -9, CrX, CrZ, CrA, BxX, BxZ; public int CrN, BxN, BxI = -1; public bool CrOn, BxOn, BxOk; public M34 CrM, BxM; public Tow Tow; public Team T; }
    // 实战旧炮的前车由模拟定位。演示和现代炮保持原来的跟随动画。
    sealed class Team { public bool Init; public float X, Z, D, V, Curve, Odo; public float[] Ph, Bl; public string[] Clip; public float Px, Pz, On; }

    static readonly Dictionary<string, Tow> _tow = [];
    public static Tow TowOf(Kind k)
    {
        lock (_tow)
        {
            if (_tow.TryGetValue(k.Id, out var t)) return t; var R = GameDb.Get.Raw; JsonElement e = default; bool mod = k.Gen != Gen.Classic; bool ok = R.GetProperty("TWW").TryGetProperty(k.Id, out e) || R.GetProperty("TW").TryGetProperty(k.Id, out e) || !mod && k.GunKey != null && R.GetProperty("TW").TryGetProperty(k.GunKey, out e);
            if (ok && k.GunKey != null) { int f = J.I(e, "f", 1); string lm = J.S(e, "lm") ?? "lm_" + (k.GunKey.EndsWith("_gun") ? k.GunKey[..^4] : k.GunKey) + (f == 1 ? "1" : ""); if (System.IO.File.Exists(Assets.D($"units/{lm}.u"))) t = new Tow(J.I(e, "h", 4), f, (J.S(e, "s") ?? "n")[0], J.F(e, "lg", 2.40f), lm, J.B(e, "seat")); }
            return _tow[k.Id] = t;
        }
    }

    static bool B(Kind k, string n) => J.B(k.Raw, n);

    void Guns()
    {
        var A = CollectionsMarshal.AsSpan(_s.A.Guns); var L = CollectionsMarshal.AsSpan(_s.B.Guns); while (_gun.Count < L.Length) _gun.Add(new GunState()); for (int i = 0; i < L.Length; i++)
        {
            ref var b = ref L[i]; ref var a = ref (i < A.Length && A[i].Un == b.Un ? ref A[i] : ref b); if (b.Model == null) continue; var st = _gun[i]; if (st.Un != b.Un || st.Model != b.Model) { var k = _s.Units[b.Un].K; st = _gun[i] = new GunState { Un = b.Un, Model = b.Model, K = k, Mg = B(k, "mg"), Mor = B(k, "mo"), Rk = B(k, "rk"), Lob = B(k, "lob"), Seed = Fr(b.Un * .13f + i * .071f) }; if (k.GunKey == b.Model) st.Tow = TowOf(k); }
            if (st.V == null) { var gk = GunKey(b.Model); if (gk == null) continue; st.V = View(gk); if (st.V == null) continue; } if (b.Off || !_s.Shown(b.Un)) continue; Piece(st, a, b);
        }
    }

    // 一队的机枪枪口现在在哪、朝哪：一梭子打着时枪在转，火光跟着枪走。这一帧没画它时返回 false
    public bool MgTip(int un, out Vector3 p, out Vector3 d) { foreach (var g in _gun) if (g.Un == un && g.Mg && g.TipT == _now) { p = g.TipP; d = g.TipD; return true; } p = d = default; return false; }

    void Piece(GunState st, in GSnap a, in GSnap b)
    {
        float X = Lerp(a.X, b.X), Z = Lerp(a.Z, b.Z), d = LerpA(a.Dir, b.Dir), dt = _dt, odo = Lerp(a.Odo, b.Odo), sh = _now >= b.T0 ? b.T0 : a.T0, t = _now - sh; var M = st.V.M; bool old = M.Key[0] == 'o', lim = b.Limbered && st.Tow != null; if (!st.Init) { st.Init = true; st.El = float.NaN; st.BaseA = d; st.Hook = lim ? 1 : 0; }
        st.Hook = Math.Clamp(st.Hook + (lim ? dt : -dt) / .8f, 0, 1); if (st.Tow != null) Horses(st, a, b, X, Z, d, lim); float c = new Vector3(X, _s.Eye.Y, Z).DistanceTo(_s.Eye); if (c > 1600 * _s.Fovk) return;
        float recoil = lerpRoll(a, b); static float lerpRoll(in GSnap a, in GSnap b) => MathF.Max(a.Roll, b.Roll); if (old && !st.Mg && recoil <= 0 && t is >= 0 and < 1.95f) recoil = .9f * J.F(st.K.Raw, "rc", 1) * (t < .49f ? Sm(t / .49f) : t < .95f ? 1 : 1 - Sm((t - .95f) / 1.0f)); // 老炮整门往后窜，炮手再推回去
        else if (old) recoil = Lerp(a.Roll, b.Roll); float gx = X - MathF.Sin(d) * recoil, gz = Z - MathF.Cos(d) * recoil; var m = Lie(gx, gz, d, st.Mg ? .5f : old ? .74f : 1.0f, st.Mg ? .1f : .42f); if (!old || st.Mg) m.Oy = MathF.Max(m.Oy, Y(gx, gz)); if (st.Mg && !old && b.Set && MathF.Abs(Lerp(a.Y, b.Y) - Y(gx, gz)) > .08f) m.Oy = Lerp(a.Y, b.Y);
        float wr = 0; foreach (var B in M.Bones) if (B.K == Bone.Wheel) wr = B.R; if (st.Hook > 0 && st.Tow is { } tw) { float y0 = Y(X, Z), yh = y0 + .55f; if (st.T is { Init: true } T) yh = Y(T.X, T.Z) + .62f; float p = MathF.Asin(Math.Clamp((yh - y0 - .12f) / tw.Lg, -.35f, .5f)) * Sm(st.Hook); var q = M34.Pose(X, y0, Z, d) * M34.At(0, wr, 0) * M34.Pose(0, 0, 0, 0, -p) * M34.At(0, -wr, 0); m = q; } // 挂在前车后头：绕着轮轴把炮尾抬到挂钩那么高
        float el = b.Pitch != 0 || a.Pitch != 0 ? Lerp(a.Pitch, b.Pitch) : st.Mor ? 1.05f : st.Rk ? .45f : st.Lob ? .34f : .03f; if (lim || !b.Set && !st.Mor) el = MathF.Min(el, .03f); else if (b.Pitch != 0 || a.Pitch != 0) el -= MathF.Asin(Math.Clamp(m.Fwd.Y, -1, 1)); st.El = float.IsNaN(st.El) ? el : st.El + Math.Clamp(el - st.El, -dt * .6f, dt * .6f); if (!st.Mg) t = t < 0 ? 99 : t; bool tube = M.Find(Bone.Tube) >= 0, mod = !old;
        bool howitzer = a.Set && b.Set && tube && SquadBrain.MountArc.For(st.K).Tube > 0;
        if (mod && !st.Mg && !st.Mor && tube && t < .4f && M.Find(Bone.Bog) < 0) m *= M34.At(0, 0, -.03f * MathF.Sin(t / .4f * MathF.PI)); // 整门炮跟着一顿
        bool hand = mod && (st.Mg && !st.K.Aag || st.Mor || st.K.Hand); float up2 = 0; M34 fold = M34.Id; if (hand) up2 = Tote(st, b, X, Z, d, ref m, out fold); if (hand && st.C is { Act: false } && !b.Set && b.Moving && M.R < 1.6f) m = M34.Pose(X, m.Oy + .42f, Z, d); // 抬着走：见 Haul.cs。照本子演的场景没记谁抬，就只把枪抬高
        if (hand && st.Mg && b.Set && !b.Dead && up2 <= 0 && st.C is { Style: 0 } pc) fold = Prop(pc, b, gx, gz, ref m, M.Find(Bone.Base) is >= 0 and var bi ? M.Hi2[bi].Y : .5f, dt);
        if (!Put(st.V, m, b.Dead ? .55f : 0, .5f, st.Seed, 0, 0, 0, out var bo)) return; bool shut = !b.Set && M.Find(Bone.Closed) >= 0, piv = M.Find(Bone.Bog) >= 0; if (piv && b.Set && MathF.Abs(Wrap(d - st.BaseA)) > 3.2f || !b.Set) st.BaseA = d; float th = 0; if (piv) th = Wrap(d - st.BaseA); else if (hand && st.C is { } hc) { if (hc.Act) st.BaseA = hc.Body = d; else th = Follow(st, hc, d, dt); }
        for (int q = 0; q < bo.Length; q++)
        {
            ref var B = ref M.Bones[q]; switch (B.K)
            {
                case Bone.Base: bo[q] = shut ? default : hand ? M34.Pose(0, 0, 0, -th) * fold : th != 0 ? M34.Pose(0, 0, 0, -th) : M34.Id; break;
                case Bone.Closed: bo[q] = shut ? M34.Id : default; break;
                case Bone.Bog: bo[q] = b.Set ? default : M34.Id; break;
                case Bone.Wheel: bo[q] = B.Rest * M34.Pose(0, 0, 0, 0, -(odo - recoil) / B.R); break;
                case Bone.Top or Bone.Tube:
                    {
                        float kick = 0, up = 0, sx = 0; if (st.Mg) { if (t is >= 0 and < .3f) sx = .006f * MathF.Sin(_now * 97); } else if (st.Mor) up = t < .35f ? -.05f * (1 - t / .35f) : 0; else if (!tube && !st.Rk) kick = t < .3f ? -.05f * (1 - t / .3f) : 0;
                        M34 top;
                        if (howitzer)
                        {
                            // 调炮速度已在模拟中限制。绕耳轴按世界方向瞄准，抵消炮架在斜坡上的纵横倾。
                            var p = m.Pt(B.Rest.O);
                            top = m.Inv() * M34.Pose(p.X, p.Y, p.Z, d, Lerp(a.Pitch, b.Pitch));
                        }
                        else top = B.Rest * M34.At(0, up, sx) * M34.Pose(0, 0, 0, 0, up2 > 0 ? st.El + (.05f - st.El) * up2 : st.Mg ? st.El : b.Set || !piv ? st.El : .02f) * M34.At(0, 0, kick);
                        if (st.Mg) { var w = m * top; st.TipP = w.Pt(M.Tip[q]); st.TipD = w.Fwd; st.TipT = _now; }
                        if (B.K == Bone.Tube) { float rc = t > 1.6f ? 0 : t < .16f ? Sm(t / .16f) : 1 - Sm((t - .3f) / 1.2f), rm = M.Json.GetProperty("meta").TryGetProperty("rec", out var r) ? r.GetSingle() : .6f; top *= M34.At(0, 0, -rm * rc); } bo[q] = top; break;
                    }
            }
        }
        if (!b.Set || b.Dead) st.CrOn = st.BxOn = st.BxOk = false; else if (mod && c < 160 * _s.Fovk) Ammo(st, b, X, Z, d);
    }

    // 弹药箱。大箱子放在迫击炮、野炮右后方，挑一块平一点、没站着人的地方，贴着坡放稳；小箱子放在一个闲着的弹药手右膝前头，他跪着理弹药（fkB，手的位置见 CrewAnim.Idle.cs）。放好就不动，每 .7 秒看一眼有没有人踩进来
    static readonly (float x, float z)[] CrAt = [(-1.5f, -2.2f), (1.6f, -2.2f), (-2.3f, -1.6f), (2.4f, -1.5f), (-1.2f, -3.2f), (1.3f, -3.2f), (-2.6f, -.4f), (2.7f, -.3f)];
    public int BoxMan(int gi) => gi >= 0 && gi < _gun.Count && _gun[gi] is { BxOn: true, BxOk: true } g ? g.BxI : -1;
    void Ammo(GunState st, in GSnap b, float X, float Z, float d)
    {
        var tp = _s.Part<TroopPart>(); var un = _s.Units[b.Un]; int o = un.O, n = un.N0; var B = _s.B; float sn = MathF.Sin(d), cs = MathF.Cos(d);
        if (!st.Mg)
        {
            if (!st.CrOn || _now >= st.CrT || _now < st.CrT - 2)
            {
                float Crowd(float x, float z) { float r = 9; for (int i = o; i < o + n; i++) if (B.Alive[i] != 0) { var q = tp != null ? tp.Spot(i) : new Vector3(B.X[i], 0, B.Z[i]); r = MathF.Min(r, M0.Hyp(q.X - x, q.Z - z)); } return r; }
                st.CrN = st.CrOn && Crowd(st.CrX, st.CrZ) < .62f ? st.CrN + 1 : 0; if (!st.CrOn || st.CrN > 2)
                {
                    float best = 1e9f; for (int k = 0; k < CrAt.Length; k++) { var (lx, lz) = CrAt[k]; float x = X + cs * lx + sn * lz, z = Z - sn * lx + cs * lz, y = Y(x, z), e = MathF.Max(MathF.Max(MathF.Abs(Y(x + .5f, z) - y), MathF.Abs(Y(x - .5f, z) - y)), MathF.Max(MathF.Abs(Y(x, z + .5f) - y), MathF.Abs(Y(x, z - .5f) - y))), w = MathF.Max(e - .06f, 0) * 5 + MathF.Max(0, .95f - Crowd(x, z)) * 6 + k * .12f + MathF.Abs(y - Y(X, Z)) * .5f; if (w < best) { best = w; st.CrX = x; st.CrZ = z; st.CrA = d + .3f; } }
                    st.CrN = 0;
                }
                st.CrOn = true; st.CrT = _now + .7f; st.CrM = Flat(st.CrX, st.CrZ, st.CrA, .31f, .27f);
            }
            One("g/crate", st.CrM, .4f, 0, .6f);
        }
        if (tp == null || !st.Mg && !st.Mor && !st.K.Hand) return;
        if (_now >= st.BxT || _now < st.BxT - 2)
        {
            st.BxT = _now + .7f; bool At(int i, out float x, out float z, out float a) { bool ok = tp.Idler(i, out x, out z, out a); var (s, c) = MathF.SinCos(a); (x, z) = (x - c * .165f + s * .52f, z + s * .165f + c * .52f); return ok; }
            st.BxOk = st.BxOn && At(st.BxI, out float x0, out float z0, out _) && M0.Hyp(x0 - st.BxX, z0 - st.BxZ) < .16f; st.BxN = st.BxOk ? 0 : st.BxN + 1;
            if (!st.BxOn || st.BxN > 8)
            {
                float best = 7; for (int i = o; i < o + n; i++)
                {
                    if (i == b.Hand[0] - 1 || i == b.Hand[1] - 1 || B.In[i] >= 0 || !At(i, out float x, out float z, out float a)) continue; float r = M0.Hyp(x - X, z - Z), y = Y(x, z); if (r < 1.1f || r >= best || MathF.Abs(tp.Foot(i) - y) > .16f) continue;
                    bool clear = !st.CrOn || M0.Hyp(x - st.CrX, z - st.CrZ) > .7f; for (int j = o; j < o + n && clear; j++) if (j != i && B.Alive[j] != 0 && tp.Spot(j) is var q && M0.Hyp(q.X - x, q.Z - z) < .5f) clear = false; if (!clear) continue;
                    best = r; st.BxOn = st.BxOk = true; st.BxN = 0; st.BxI = i; st.BxX = x; st.BxZ = z; st.BxM = Flat(x, z, a, .16f, .13f).Scaled(.5f);
                }
            }
        }
        if (st.BxOn) One("g/crate", st.BxM, .7f, 0, .4f, 90);
    }
    // 箱子贴地放：hx hz 半长半宽。歪不超过 25 度，四个角悬空了就往下沉一点
    M34 Flat(float x, float z, float a, float hx, float hz)
    {
        var m = Lie(x, z, a, MathF.Max(hx, hz), .44f); float gap = 0; for (int k = 0; k < 4; k++) { var p = m.Pt(k % 2 == 0 ? hx : -hx, 0, k < 2 ? hz : -hz); gap = MathF.Max(gap, p.Y - Y(p.X, p.Z)); } m.Oy -= MathF.Min(gap * .8f + .01f, .16f); return m;
    }

    // 射手站着打还是坐着打（Tall），枪画多高（Want），都在这里定，炮手照着做。模拟里，站着能打的地方（树后、墙角、窗口）枪比脚高出四五十厘米，底下是空的：
    // 露天平地就把枪画到地上，人坐着打；前头是矮墙、沙袋，还有壕里、坑里、窗口，枪抬到站着的人手边，三脚架的腿伸长踩到地
    M34 Prop(Carry c, in GSnap b, float x, float z, ref M34 m, float piv, float dt)
    {
        int h = b.Hand[0] - 1; var B = _s.B; float foot = float.NaN; if (h >= 0 && h < B.X.Length && M0.Hyp(B.X[h] - x, B.Z[h] - z) < 1.5f && _s.Part<TroopPart>() is { } tp) foot = tp.Foot(h); float on = Y(x, z);
        if (!float.IsNaN(foot))
        {
            float hi = m.Oy - foot, gap = m.Oy - on, sn = MathF.Sin(b.Dir), cs = MathF.Cos(b.Dir); bool open = B.In[h] < 0 && MathF.Abs(on - foot) < .25f; if (open && gap > .05f && _now >= c.LookT)
            {
                c.LookT = _now + .8f; bool Free(float y) { for (float r = 1; r < 7; r += 1.5f) if (Y(x + sn * r, z + cs * r) > on + y - .2f) return false; for (float r = .5f; r < 1.8f; r += .3f) if (_s.Ground.InBox(x + sn * r, z + cs * r) is >= 0 and var k && _s.Ground.Boxes[k] is var w && w.Y + w.H > on + y) return false; return true; } c.Over = !Free(.6f) && Free(1.2f);
            }
            bool rest = open && gap > .05f; c.Tall = rest ? c.Over : !open && hi > (c.Tall ? .22f : .28f); c.Want = c.Tall ? MathF.Max(0, .60f - hi) : rest ? -gap : 0; c.Foot = foot; c.Rise = float.IsNaN(c.Rise) ? c.Want : c.Rise + Math.Clamp(c.Want - c.Rise, -dt * .6f, dt * .6f);
        }
        if (!float.IsNaN(c.Rise)) m.Oy += c.Rise; if (!float.IsNaN(c.Foot) && MathF.Abs(c.Foot - on) < 9) on = MathF.Max(on, c.Foot); float up = m.Oy - on; if (up < .05f || !c.Tall) return M34.Id; var q = Squash(1, MathF.Min(2.6f, (piv + up) / piv), piv); if (h >= 0 && B.In[h] >= 0) q.Zz = .45f; return q; // piv 架子顶上，那儿不动，只有下面伸长；屋里前腿收拢，免得戳到墙外
    }
    // 架着的枪左右扫：架子不动，只有枪身转；转得太偏了，架子和射手的身子才慢慢挪过去。返回枪身比架子多转了多少
    static float Follow(GunState st, Carry c, float d, float dt)
    {
        if (float.IsNaN(c.Body)) c.Body = d; float e = Wrap(d - st.BaseA), g = Wrap(d - c.Body); if (MathF.Abs(e) > 1.2f) { st.BaseA = d; e = 0; } if (MathF.Abs(g) > 1.2f) { c.Body = d; g = 0; }
        if (MathF.Abs(e) > .34f) c.TurnB = true; else if (MathF.Abs(e) < .06f) c.TurnB = false; if (c.TurnB) st.BaseA = Wrap(st.BaseA + Math.Clamp(e, -dt, dt)); if (MathF.Abs(g) > .17f) c.TurnM = true; else if (MathF.Abs(g) < .03f) c.TurnM = false; if (c.TurnM) c.Body = Wrap(c.Body + Math.Clamp(g, -dt * .9f, dt * .9f)); c.Base = st.BaseA; return Wrap(d - st.BaseA);
    }

    // ---------- 马队 ----------
    static bool HasTeam(in GSnap g) => g.Nags != 0 || g.LimX != 0 || g.LimZ != 0 || g.LimDir != 0;
    void Horses(GunState st, in GSnap prev, in GSnap b, float gx, float gz, float gd, bool lim)
    {
        var tw = st.Tow; var T = st.T ??= new Team { Ph = new float[tw.Horses + 4], Bl = new float[tw.Horses + 4], Clip = new string[tw.Horses + 4] }; float dt = _dt, sn = MathF.Sin(gd), cs = MathF.Cos(gd);
        // 演示快照没有马队字段。实战挽马全部倒下后 Nags 也为零，但前车仍留在原地。
        bool tracked = !st.K.Modern && (HasTeam(b) || HasTeam(prev)), firstFrame = !T.Init;
        uint alive = tracked ? b.Nags : uint.MaxValue;
        bool drivers = !tracked || b.Crew > 0 && !b.Dead;
        float ex = gx - sn * (tw.Lg + .28f), ez = gz - cs * (tw.Lg + .28f), tx, tz, td;
        if (!T.Init) { T.Init = true; T.On = lim ? 1 : 0; T.D = lim ? gd + MathF.PI : gd; if (lim) { T.X = ex; T.Z = ez; } else { T.X = gx - sn * 24; T.Z = gz - cs * 24; } T.Px = T.X; T.Pz = T.Z; for (int i = 0; i < T.Ph.Length; i++) T.Ph[i] = H1(b.Un * 3.1f + i); }
        T.On = Math.Clamp(T.On + (lim ? dt : -dt) / 1.6f, 0, 1); float ox = T.X, oz = T.Z;
        if (tracked)
        {
            float od = T.D;
            bool blend = HasTeam(prev) && M0.Hyp(b.LimX - prev.LimX, b.LimZ - prev.LimZ) < 5;
            T.X = blend ? Lerp(prev.LimX, b.LimX) : b.LimX;
            T.Z = blend ? Lerp(prev.LimZ, b.LimZ) : b.LimZ;
            T.D = blend ? LerpA(prev.LimDir, b.LimDir) : b.LimDir;
            float moved = M0.Hyp(T.X - ox, T.Z - oz);
            if (firstFrame || !blend || moved > 5) { ox = T.X; oz = T.Z; T.Curve = T.V = 0; }
            else if (moved > .001f) T.Curve += (Math.Clamp(Wrap(T.D - od) / moved, -.16f, .16f) - T.Curve) * MathF.Min(1, dt * 3);
            T.Px = T.X; T.Pz = T.Z;
        }
        else if (lim)
        {
            float vx = ex - T.Px, vz = ez - T.Pz, v = MathF.Sqrt(vx * vx + vz * vz); T.Px = ex; T.Pz = ez; float want = gd + MathF.PI; if (T.On >= 1 && v > dt * .15f && v < 3) want = MathF.Atan2(vx, vz); float off = Math.Clamp(Wrap(want - (gd + MathF.PI)), -1.1f, 1.1f); want = gd + MathF.PI + off; float od = T.D; T.D += Math.Clamp(Wrap(want - T.D) * MathF.Min(1, dt * 3), -dt * 1.2f, dt * 1.2f); float cu = v > dt * .2f && dt > 0 ? Math.Clamp(Wrap(T.D - od) / v, -.16f, .16f) : T.Curve; T.Curve += (cu - T.Curve) * MathF.Min(1, dt * 1.5f);
            float g = Sm(T.On); T.X += (ex - T.X) * (T.On >= 1 ? 1 : MathF.Min(1, g * .25f + dt * 4)); T.Z += (ez - T.Z) * (T.On >= 1 ? 1 : MathF.Min(1, g * .25f + dt * 4));
        }
        else
        {
            tx = gx - sn * 24; tz = gz - cs * 24; td = gd; float dx = tx - T.X, dz = tz - T.Z, r = MathF.Sqrt(dx * dx + dz * dz); T.Curve *= MathF.Exp(-dt * 2); if (r > 60) { T.X = tx; T.Z = tz; T.D = td; }
            else if (r > .3f) { float dir = r > 3.5f ? MathF.Atan2(dx, dz) : td, step = MathF.Min(r, dt * Math.Clamp(r * .8f, .6f, 3.2f)), od = T.D; T.D += Math.Clamp(Wrap(dir - T.D), -dt * .75f, dt * .75f); float go = MathF.Max(r > 3.5f ? .35f : 0, MathF.Cos(Wrap(dir - T.D))); if (r > 3.5f) { T.X += MathF.Sin(T.D) * step * go; T.Z += MathF.Cos(T.D) * step * go; T.Curve += (Math.Clamp(Wrap(T.D - od) / MathF.Max(step, .01f), -.16f, .16f) - T.Curve) * MathF.Min(1, dt * 2); } else { T.X += dx / r * step; T.Z += dz / r * step; } }
            else T.D += Math.Clamp(Wrap(td - T.D), -dt * .4f, dt * .4f);
            T.Px = T.X; T.Pz = T.Z;
        }
        float mv = (T.X - ox) * MathF.Sin(T.D) + (T.Z - oz) * MathF.Cos(T.D); T.Odo += mv; if (dt > 0) T.V += (MathF.Min(8, MathF.Abs(mv) / dt) - T.V) * MathF.Min(1, dt * 5); float far = new Vector3(T.X, _s.Eye.Y, T.Z).DistanceTo(_s.Eye); if (far > 1500 * _s.Fovk) return; bool see = _s.Sees(new Vector3(T.X + MathF.Sin(T.D) * 6, Y(T.X, T.Z) + 1, T.Z + MathF.Cos(T.D) * 6), 13); if (!see && far > 90) return;
        // 沿着弧线往前数：每一排在哪、朝哪
        int n = tw.Pairs, f = tw.Abreast; float first = tracked ? (f == 2 ? 2.42f : 2.02f) : tw.Nag == 'n' ? 3.3f : 3.1f; Span<Vector3> P = stackalloc Vector3[n]; { float x = T.X, z = T.Z, h = T.D, k = T.Curve, s = 0; for (int i = 0; i < n; i++) { float to = first + i * 2.75f; while (s < to) { float q = MathF.Min(.5f, to - s); h += k * q * MathF.Exp(-s * .08f); x += MathF.Sin(h) * q; z += MathF.Cos(h) * q; s += q; } P[n - 1 - i] = new Vector3(x, z, h); } } // 第 0 排是领头的
        string clip = T.V < .15f ? "idle" : T.V > 4.6f ? "canter" : T.V > 2.45f ? "trot" : "walk"; var C = Assets.Anims.TryGetValue("drv", out var an) ? an.Clips : null; float wr = st.Tow.Limber is { } lk && View("o/" + lk) is { } lv ? lv.M.Bones[1].R : .56f; bool near = far < 150 * _s.Fovk, mil = tw.Nag == 'n'; string man = _s.Units[b.Un].K.Model;
        var wh = P[n - 1]; float yl = Y(T.X, T.Z), sl = (Y(wh.X, wh.Y) - yl) / MathF.Max(1, MathF.Sqrt((wh.X - T.X) * (wh.X - T.X) + (wh.Y - T.Z) * (wh.Y - T.Z))); var lm = M34.Pose(T.X, yl, T.Z, T.D, MathF.Atan(sl), 0); if (View("o/" + tw.Limber) is { } L && Put(L, lm, 0, .5f, st.Seed, 0, 0, 0, out var bo)) { bo[0] = M34.Id; bo[1] = L.M.Bones[1].Rest * M34.Pose(0, 0, 0, 0, -T.Odo / wr); }
        if (far > 900 * _s.Fovk) return; Span<M34> hm = stackalloc M34[tw.Horses]; float seed = b.Un * 13.7f + st.Seed * 31;
        for (int i = 0; i < tw.Horses; i++)
        {
            if ((alive & (1u << i)) == 0) continue;
            int k = i / f; var r = P[k]; float q = seed + i * 1.37f, lx = f == 2 ? i % 2 != 0 ? -.56f : .56f : 0, h = r.Z + (H1(q) - .5f) * .05f, x0 = lx + (H1(q + 2) - .5f) * .05f, z0 = (H1(q + 4) - .5f) * .10f, x = r.X + MathF.Cos(r.Z) * x0 + MathF.Sin(r.Z) * z0, z = r.Y - MathF.Sin(r.Z) * x0 + MathF.Cos(r.Z) * z0, sc = .97f + .06f * H1(b.Un * 7 + i); float sa = MathF.Sin(h), ca = MathF.Cos(h), y0 = Y(x - sa, z - ca), y1 = Y(x + sa, z + ca); var m = M34.Pose(x, (y0 + y1) / 2, z, h, MathF.Atan((y1 - y0) / 2)); hm[i] = m.Scaled(sc);
            string cl = clip == "idle" && H1(q + MathF.Floor((_now + H1(q) * 20) / 14)) > .6f ? "idle2" : clip; float cv = 0, ct = 1; if (C != null && C.TryGetValue(cl, out var cc)) { cv = cc.V; ct = cc.T; } if (T.Clip[i] != cl) { T.Clip[i] = cl; } T.Ph[i] = Fr(T.Ph[i] + dt * (cv > 0 ? Math.Clamp(T.V / cv, .45f, 1.6f) : .85f + .3f * H1(q)) / ct);
            Seats.Add(new Seat { M = m, Kind = tw.Horse(i), Set = "drv", Clip = cl, T = T.Ph[i] * ct, Look = H1(q + 6), Scale = sc, Horse = true, Un = b.Un }); if (drivers && mil && (f == 1 || i % 2 == 0)) Seats.Add(new Seat { M = m, Kind = man + "@drv", Set = "drv", Clip = cl, T = T.Ph[i] * ct, Look = H1(q + 8), Scale = sc, Un = b.Un });
        }
        if (drivers && !mil) for (int k = 0; k < n; k += f == 1 ? 2 : 1) { if (((alive >> (k * f)) & 3u) == 0) continue; var r = P[k]; float q = seed + k * 2.3f + 50, x0 = (f == 2 ? .56f : 0) + .80f + .1f * H1(q), x = r.X + MathF.Cos(r.Z) * x0 + MathF.Sin(r.Z) * .55f, z = r.Y - MathF.Sin(r.Z) * x0 + MathF.Cos(r.Z) * .55f; bool go = T.V > .15f; Seats.Add(new Seat { M = M34.Pose(x, Y(x, z), z, r.Z - (go ? 0 : .5f * (H1(q + 1) - .3f))), Kind = man, Set = _s.Units[b.Un].K.Set, Clip = go ? "gwalk" : "gidle", T = go ? T.Odo / 1.3f + H1(q) * 9 : _now + H1(q) * 9, Look = H1(q + 8), Scale = .96f + .08f * H1(q + 3), Un = b.Un }); } // 赶车的走在左边
        if (!near) return;
        // 套绳：从前一匹的胸套到后一匹的胸套，最后一排接到前车的横木
        float sg = T.V > .1f ? .03f : .09f, yb = wr + .065f, th = mil ? .012f : .016f, st_ = mil ? 0 : 1; for (int i = 0; i < tw.Horses; i++)
        {
            if ((alive & (1u << i)) == 0) continue;
            int k = i / f, j = i % f; float c = f == 2 ? j != 0 ? -.56f : .56f : 0; for (int e = 1; e >= -1; e -= 2)
            {
                var a = hm[i].Pt(e * .345f, 1.125f, -.60f); int nx = i + f; while (nx < tw.Horses && (alive & (1u << nx)) == 0) nx += f; if (nx < tw.Horses) _ro.Put(a, hm[nx].Pt(e * .375f, 1.16f, .36f), sg, th, st_); else if (f == 2) _ro.Put(a, lm.Pt(c * .72f + e * .27f, yb, 1.09f), sg, th, st_); else if (k < n - 1) _ro.Put(a, lm.Pt(e * .35f, 1.12f, 2.62f), sg, .016f, st_);
            }
            if (drivers && mil && f == 2 && j == 0 && i + 1 < tw.Horses && (alive & (1u << (i + 1))) != 0) _ro.Put(hm[i].Pt(-.10f, 1.95f, .30f), hm[i + 1].Pt(.07f, 1.55f, 1.18f), .10f, .007f, 0, false); // 驭手牵着外侧那匹
        }
    }
}
