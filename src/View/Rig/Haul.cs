using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 抬着走的机枪、迫击炮、无后坐力炮：两个人一左一右提着，只剩一个人就扛在肩上，带轮子的掉过头拖着走。
// 枪在哪儿、人该站哪儿都在这里算，士兵部件照着摆，手和枪才对得上。几个尺寸要和 bench/CrewAnim.Clips.cs 里做动作时用的一样
public sealed partial class RigPart
{
    public sealed class Carry
    {
        public bool Act, One, Solo, Hold, Up; public int L = -1, R = -1; public float X, Z, D, V, Lift; public float Body = float.NaN, Base = float.NaN, Rise = float.NaN, Foot = float.NaN, Want; public bool Tall; // Act 正抬着、正往下放；One 一个人扛；Hold 枪还在地上等人；Up 架在胸墙、窗台上；X Z D 抬枪的人的中点和朝向；Lift 0 在地上 1 抬起来了；Body 射手身子的朝向（跟着枪慢慢转）；Rise 架着时画高（低）了多少，Want 该到多少，Tall 射手站着打，Foot 他的脚多高
        public byte Style; internal float Stamp = -9, Y, Rx, Rz, Tx, Tz, UnT = -9, MovT = -9, ModeT, HoldT, Bl, Ph; internal M34 From; internal float LookT; internal bool Over, Was, Low, TurnB, TurnM; internal int H0 = -2, H1 = -2;   // Style 0 有架子 1 一根管子 2 有轮子
        // 这个兵抬枪时站哪儿。返回假：他不管抬枪，或者枪已经放下了
        public bool Place(int i, out float x, out float z)
        {
            x = X; z = Z; if (!Act || Low || i != L && i != R) return false; if (Solo) return true; float s = i == L ? Side : -Side; x += MathF.Cos(D) * s; z -= MathF.Sin(D) * s; return true;
        }
    }
    const float Side = .46f, Raise = .26f;
    static readonly HashSet<string> Rolls = ["wr_max", "wd_mw", "vb_wom", "vr_b10", "vc_75r", "vn_75r", "zc_75r", "vc_107", "vn_107"], Heavy = ["va_106", "za_tow", "xr_120"], Boxes = ["vr_sag", "vn_sag", "zc_hj"];
    // 第 gi 门炮此刻怎么抬的。这一帧没画它就是 null
    public Carry Porter(int gi) => gi < _gun.Count && _gun[gi].C is { } c && c.Stamp == _now ? c : null;

    static M34 Mix(in M34 a, in M34 b, float t)
    {
        if (t <= 0) return a; if (t >= 1) return b; var z = new Vector3(Lerp1(a.Zx, b.Zx, t), Lerp1(a.Zy, b.Zy, t), Lerp1(a.Zz, b.Zz, t)); var y = new Vector3(Lerp1(a.Yx, b.Yx, t), Lerp1(a.Yy, b.Yy, t), Lerp1(a.Yz, b.Yz, t)); if (z.LengthSquared() < 1e-4f) z = new Vector3(b.Zx, b.Zy, b.Zz); z = z.Normalized(); var x = y.Cross(z).Normalized(); y = z.Cross(x);
        return new M34 { Xx = x.X, Xy = x.Y, Xz = x.Z, Yx = y.X, Yy = y.Y, Yz = y.Z, Zx = z.X, Zy = z.Y, Zz = z.Z, Ox = Lerp1(a.Ox, b.Ox, t), Oy = Lerp1(a.Oy, b.Oy, t), Oz = Lerp1(a.Oz, b.Oz, t) };
    }
    static float Lerp1(float a, float b, float t) => a + (b - a) * t;
    static M34 Squash(float x, float y, float piv) => new() { Xx = x, Yy = y, Zz = 1, Oy = piv * (1 - y) };

    // 返回抬起来多少（0 在地上或者架好了），m 换成抬着时的位姿，fold 是架子的折法
    float Tote(GunState st, in GSnap b, float X, float Z, float d, ref M34 m, out M34 fold)
    {
        fold = M34.Id; var c = st.C ??= new Carry { Style = (byte)(Rolls.Contains(b.Model) ? 2 : st.Mor || Boxes.Contains(b.Model) ? 1 : 0) }; var B = _s.B; float dt = MathF.Min(_dt, .1f); bool set = b.Set, fresh = _now - c.Stamp > .5f || c.Stamp > _now; c.Stamp = _now; int h0 = b.Hand[0] - 1, h1 = b.Hand[1] - 1;
        if (c.Was && !set) c.UnT = _now; if (!set) { c.Rise = c.Foot = float.NaN; c.Want = c.LookT = 0; c.Tall = c.Over = false; } c.Was = set; if (!set && b.Moving) c.MovT = _now; if (b.Dead || b.Limbered || (set || h0 < 0) && (!c.Act || fresh)) { c.Act = false; c.Lift = 0; return 0; }
        // 模拟里人被墙卡住、枪自己往前滑的时候：还没架起来，枪就留在人手里
        if (!set && h0 >= 0 && h0 < B.X.Length) { float hx = Man(h0, out float hz); if (M0.Hyp(hx - X, hz - Z) > 1.2f) { X = hx; Z = hz; if (h1 >= 0) { float jx = Man(h1, out float jz); if (M0.Hyp(jx - hx, jz - hz) < 2.6f) { X = (hx + jx) / 2; Z = (hz + jz) / 2; } } } } float Man(int i, out float z) { var A = _s.A; if (i < A.X.Length && M0.Hyp(A.X[i] - B.X[i], A.Z[i] - B.Z[i]) < 2) { z = Lerp(A.Z[i], B.Z[i]); return Lerp(A.X[i], B.X[i]); } z = B.Z[i]; return B.X[i]; }
        bool Able(int i) => i >= 0 && i < B.Alive.Length && B.Alive[i] != 0 && B.Sta[i] != Pose.Prone && B.Stun[i] <= _now; bool ok0 = Able(h0), ok1 = Able(h1); var tp = _s.Part<TroopPart>();
        float gap = h0 >= 0 && h1 >= 0 ? M0.Hyp(B.X[h0] - B.X[h1], B.Z[h0] - B.Z[h1]) : 99; bool one = !ok1 || gap > (c.One ? 1.9f : 2.9f) || B.In[h0 < 0 ? 0 : h0] >= 0 && h0 >= 0 || h0 >= 0 && B.Deep[h0] > .7f; if (h0 < 0 || !ok0 && c.Act) one = c.One;
        bool wheel = false, solo = false, turn = false, big = Heavy.Contains(b.Model); float back = 0, k = Sm(c.Lift), sn = MathF.Sin(c.Act ? c.D : d), cs = MathF.Cos(c.Act ? c.D : d), tx = X, tz = Z;
        // 该在的地方：两个人的中点就是模拟里枪的位置；一个人扛时他在枪后面 .6 米，放下来正好在身前
        void Aim(bool o) { wheel = c.Style == 2 || o && big; solo = c.Solo = o && !wheel; back = wheel ? -st.V.M.Lo.Z + .35f : 0; float bk = solo ? .60f : 0; tx = X - sn * bk; tz = Z - cs * bk; }
        if (!c.Act || fresh) c.One = one; Aim(c.One);
        if (!c.Act || fresh) { bool mid = fresh && !set && b.Moving; c.Act = true; c.D = d; c.Rx = c.Rz = c.V = c.ModeT = c.Bl = 0; c.Lift = mid ? 1 : 0; c.H0 = h0; c.H1 = h1; c.Hold = !mid; c.HoldT = _now; c.X = tx; c.Z = tz; Sides(); turn = true; }
        else if (one != c.One && c.Bl <= 0 && (!c.Hold || c.Lift < .02f)) { if ((c.ModeT += dt) > (one ? .3f : 1.2f) || c.Lift < .02f) { (float hx, float hz) = c.Place(h0, out float px, out float pz) ? (px, pz) : (c.X, c.Z); c.One = one; Aim(one); Sides(); c.ModeT = 0; c.Bl = c.Lift > .02f ? 1 : 0; float s = solo ? 0 : h0 == c.L ? Side : -Side; float nx = hx - cs * s, nz = hz + sn * s; c.Rx = nx - tx; c.Rz = nz - tz; c.Tx = tx; c.Tz = tz; c.X = nx; c.Z = nz; c.From = M34.Pose(nx, c.Y, nz, c.D).Inv() * c.From; } } else c.ModeT = 0;
        void Sides() { if (h0 < 0) return; if (c.One || h1 < 0) { c.L = h0; c.R = -1; return; } float q = (B.X[h0] - B.X[h1]) * cs - (B.Z[h0] - B.Z[h1]) * sn; (c.L, c.R) = q >= 0 ? (h0, h1) : (h1, h0); }
        // 换了人：枪留在原地，等新来的走到跟前
        if (h0 != c.H0 || !c.One && h1 != c.H1) { if (h0 >= 0) { c.H0 = h0; c.H1 = h1; Sides(); } c.Hold = true; c.HoldT = _now; } else c.H1 = h1;
        if (c.Hold && (set || h0 >= 0 && (!ok0 || _now - c.HoldT > 3.5f || tp == null || tp.Held(h0) && (c.One || tp.Held(h1))))) c.Hold = false;
        float ox = c.X, oz = c.Z; if (!turn && M0.Hyp(tx - c.Tx, tz - c.Tz) > 7 * dt + .35f) { c.Rx += c.Tx - tx; c.Rz += c.Tz - tz; } c.Tx = tx; c.Tz = tz; if (c.Hold) { c.Rx = c.X - tx; c.Rz = c.Z - tz; } float r = M0.Hyp(c.Rx, c.Rz); if (r > 9) c.Rx = c.Rz = 0; else if (!c.Hold && r > 0) { float q = MathF.Max(0, r - 1.3f * dt) / r; c.Rx *= q; c.Rz *= q; } c.X = tx + c.Rx; c.Z = tz + c.Rz;
        if (!c.Hold) c.D = Wrap(c.D + Math.Clamp(Wrap(d - c.D) * MathF.Min(1, dt * 9), -dt * 3.4f, dt * 3.4f)); if (dt > 0) c.V += (MathF.Min(6, M0.Hyp(c.X - ox, c.Z - oz) / dt) - c.V) * MathF.Min(1, dt * 9); c.Ph += c.V * dt / 1.4f; c.Bl = MathF.Max(0, c.Bl - dt / .5f);
        bool up = !set && ok0 && !c.Hold && (b.Moving || _now - c.MovT < 1 || _now - c.UnT < 2.4f); c.Lift = Math.Clamp(c.Lift + (up ? dt / (wheel ? 1.1f : .75f) : -dt / (ok0 ? .5f : .3f)), 0, 1); k = Sm(c.Lift); c.Up = set && b.Y - Y(X, Z) > .3f; bool rest = set ? c.Lift < .02f || c.Up : c.Lift <= 0 && !b.Moving && _now - c.MovT > 2.2f && _now - c.UnT > 3.5f; if (c.Low && !rest && !set) { c.Hold = true; c.HoldT = _now; } c.Low = rest; c.Body = c.Base = c.D; if (set && c.Lift <= 0 && r < .02f && MathF.Abs(Wrap(d - c.D)) < .02f) { c.Act = false; return 0; }
        // 枪的位姿
        sn = MathF.Sin(c.D); cs = MathF.Cos(c.D); float y = Y(c.X, c.Z), piv = st.V.M.Find(Bone.Top) is >= 0 and var ti ? st.V.M.Bones[ti].Rest.Oy : .6f; if (tp != null) { float y0 = tp.Foot(c.L), y1 = c.One ? y0 : tp.Foot(c.R); if (!float.IsNaN(y0 + y1) && MathF.Abs((y0 + y1) / 2 - y) < 9) y = (y0 + y1) / 2; } c.Y = y;
        var F = M34.Pose(c.X, y, c.Z, c.D); float bob = .012f * MathF.Cos(c.Ph * 4 * MathF.PI) * Math.Clamp(c.V, 0, 1) * k, g0 = solo ? .60f : 0; var g = set ? m : Lie(c.X + sn * g0, c.Z + cs * g0, c.D, st.Mg ? .5f : 1, .4f); if (!set) g.Oy = MathF.Max(g.Oy, y - .1f); M34 w;
        if (wheel) w = F * M34.At(0, 0, -back * k) * M34.Pose(0, 0, 0, MathF.PI * k) * M34.At(0, .26f, 0) * M34.Pose(0, 0, 0, 0, -.30f * k) * M34.At(0, -.26f, 0);
        else if (solo) { float arc = .16f * 4 * k * (1 - k), fast = Math.Clamp((c.V - 1.6f) * 2, 0, 1), high = (c.Style == 1 ? 1.39f : 1.345f) - .11f * fast - piv; w = F * M34.At(-.21f * k, high * k + bob, .60f * (1 - k) + (c.Style == 1 ? -.50f : -.02f + .05f * fast) * k + arc); }
        else w = F * (c.Style == 1 ? M34.At(0, .58f * k + bob, -.45f * k) : M34.At(0, Raise * k + bob, 0));
        m = Mix(g, w, set ? k : MathF.Min(1, c.Lift * 3)); if (c.Bl > 0) m = Mix(m, F * c.From, Sm(c.Bl)); if (c.Bl <= 0) c.From = m; fold = c.Style == 1 ? (k > .4f ? default : M34.Id.Scaled(1 - k * 2)) : wheel ? M34.Id : c.One ? Squash(Lerp1(1, .30f, k), Lerp1(1, .28f, k), piv) : Squash(Lerp1(1, .5f, k), 1, piv);
        if (wheel && k > .5f) for (int e = 1; e >= -1; e -= 2) { if ((e == 1 ? c.L : c.R) < 0) continue; _ro.Put(m.Pt(e * .10f, .10f, st.V.M.Lo.Z + .06f), F.Pt(e * .12f, .68f + bob, .06f), .03f, .011f, 1); } // 拖着走的绳子
        return k;
    }
}
