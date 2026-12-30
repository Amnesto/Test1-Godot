using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Era.Bench;

// 摆姿势：给骨盆、胸、头的转角和手脚的落点，解出每根骨头。关键姿势之间按时间过渡、抹平，再把手腕调到最自然的方向
public static partial class CrewAnim
{
    // 一个姿势。角度都是度：左转、前俯、向左倾为正。手脚：左 0 右 1
    public sealed class Pz
    {
        public Vector3 Hip = new(0, .897f, 0), HipR, SpR, Head; public readonly Foot[] F = [new(.085f, 0, 0, 10, 0), new(-.085f, 0, 0, -10, 0)]; public readonly Grip[] H = new Grip[2]; public Vector3 ClL, ClR; public bool HeadChest;
        public Pz Copy() { var o = new Pz { Hip = Hip, HipR = HipR, SpR = SpR, Head = Head, ClL = ClL, ClR = ClR, HeadChest = HeadChest }; for (int s = 0; s < 2; s++) { o.F[s] = F[s]; o.H[s] = H[s]; } return o; }
        public Pz With(Action<Pz> f) { var o = Copy(); f(o); return o; }
        public static Pz Mix(Pz a, Pz b, float t) { var o = new Pz { Hip = Vector3.Lerp(a.Hip, b.Hip, t), HipR = Vector3.Lerp(a.HipR, b.HipR, t), SpR = Vector3.Lerp(a.SpR, b.SpR, t), Head = Vector3.Lerp(a.Head, b.Head, t), ClL = Vector3.Lerp(a.ClL, b.ClL, t), ClR = Vector3.Lerp(a.ClR, b.ClR, t), HeadChest = a.HeadChest }; for (int s = 0; s < 2; s++) { o.F[s] = Foot.Mix(a.F[s], b.F[s], t); o.H[s] = a.H[s].On && b.H[s].On ? new Grip { On = true, C = Mixc(a.H[s], b.H[s], t), A = a.H[s], B = b.H[s], K = t, Fx = a.H[s].Fx + (b.H[s].Fx - a.H[s].Fx) * t, Two = true, P = Vector3.Lerp(a.H[s].P, b.H[s].P, t), Ax = Vector3.Lerp(a.H[s].Ax, b.H[s].Ax, t), Fd = Vector3.Lerp(a.H[s].Fd, b.H[s].Fd, t), Po = Vector3.Lerp(a.H[s].Po, b.H[s].Po, t) }.Flat(a.H[s], b.H[s]) : a.H[s].On ? a.H[s] : b.H[s]; } return o; }
        static bool Mixc(in Grip a, in Grip b, float t) => t < .5f ? a.C : b.C;
        // 左右互换
        public Pz Mirror() { static Vector3 M(Vector3 v) => new(-v.X, v.Y, v.Z); static Vector3 E(Vector3 v) => new(-v.X, v.Y, -v.Z); var o = new Pz { Hip = M(Hip), HipR = E(HipR), SpR = E(SpR), Head = E(Head), ClL = E(ClR), ClR = E(ClL), HeadChest = HeadChest }; for (int s = 0; s < 2; s++) { var f = F[1 - s]; o.F[s] = new Foot(-f.X, f.Y, f.Z, -f.Yaw, f.Pit) { Kn = -f.Kn, Ku = f.Ku }; var h = H[1 - s]; h.P = M(h.P); h.Ax = M(h.Ax); h.Fd = M(h.Fd); h.Po = M(h.Po); o.H[s] = h; } return o; }
    }
    public struct Foot(float x, float y, float z, float yaw, float pit) { public float X = x, Y = y, Z = z, Yaw = yaw, Pit = pit, Kn, Ku; public static Foot Mix(Foot a, Foot b, float t) { float L(float p, float q) => p + (q - p) * t; return new Foot(L(a.X, b.X), L(a.Y, b.Y), L(a.Z, b.Z), L(a.Yaw, b.Yaw), L(a.Pit, b.Pit)) { Kn = L(a.Kn, b.Kn), Ku = L(a.Ku, b.Ku) }; } }     // Kn 膝盖往外几度，Ku 膝盖往上翘
    // Fx 手指的方向不许转开（搭着、按着、撑着的手），0 是随手腕舒服。手握住的点：P 掌心在哪，Ax 拇指那侧朝哪，Fd 手指朝哪，Po 胳膊肘往哪边去；C 为真时按胸口的坐标给
    public class GripRef { public Grip A, B; }
    public struct Grip { public bool On, C, Two; public Vector3 P, Ax, Fd, Po; public float K, Fx; GripRef _r; public Grip A { set => (_r ??= new()).A = value; } public Grip B { set => (_r ??= new()).B = value; } public readonly Grip Flat(in Grip a, in Grip b) { var o = this; if (a.C == b.C) { o.Two = false; o._r = null; o.C = a.C; } return o; } public readonly GripRef Ref => _r; }
    static Grip Hd(float x, float y, float z, Vector3 ax, Vector3 fd, Vector3 po, bool chest = false) => new() { On = true, C = chest, P = new(x, y, z), Ax = ax, Fd = fd, Po = po };
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    static M3 Frame(Vector3 y, Vector3 z) { y = Nz(y); var x = Nz(Vector3.Cross(y, z)); return new M3 { X = x, Y = y, Z = Vector3.Cross(x, y) }; }
    static M3 Fr(Vector3 y, Vector3 zz) => Frame(y, Nz(zz - y * Vector3.Dot(zz, y)));
    // 两节的胳膊、腿：a 肩（髋）b 肘（膝）c 腕（踝），pole 是肘（膝）往哪边弯
    static void Limb(Frm f, int a, Vector3 tgt, Vector3 pole, bool leg)
    {
        int b = a + 1, c = a + 2, p = Par[a]; var A = f.P[p] + f.R[p] * (RJ[a] - RJ[p]); float l1 = (RJ[b] - RJ[a]).Length(), l2 = (RJ[c] - RJ[b]).Length(); var d = tgt - A; float D = MathF.Max(MathF.Min(d.Length(), (l1 + l2) * .9985f), MathF.Abs(l1 - l2) + .02f); var u = Nz(d); float x = (l1 * l1 - l2 * l2 + D * D) / (2 * D), h = MathF.Sqrt(MathF.Max(l1 * l1 - x * x, 0)); var q = Nz(pole - u * Vector3.Dot(pole, u)); var E = A + u * x + q * h; var W = A + u * D; var rf = leg ? V(0, 0, 1) : V(0, 0, -1);
        f.R[a] = Fr(Nz(E - A), q) * Fr(Nz(RJ[b] - RJ[a]), rf).T; f.R[b] = Fr(Nz(W - E), q) * Fr(Nz(RJ[c] - RJ[b]), rf).T; f.P[a] = A; f.P[b] = E; f.P[c] = W;
    }
    static void Chain(Frm f) { for (int i = 1; i < NB; i++) if (i is not (Wpn or 6 or 7 or 8 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17 or 18)) f.P[i] = f.P[Par[i]] + f.R[Par[i]] * (RJ[i] - RJ[Par[i]]); }
    static Vector3 SO(int s) => new(s == 0 ? 1 : -1, 1, 1);

    // 握法里的点、方向换到人自己的坐标
    static Grip World(Frm f, in Grip g)
    {
        if (g.Two) { var a = World(f, g.Ref.A); var b = World(f, g.Ref.B); return new Grip { On = true, P = Vector3.Lerp(a.P, b.P, g.K), Ax = Vector3.Lerp(a.Ax, b.Ax, g.K), Fd = Vector3.Lerp(a.Fd, b.Fd, g.K), Po = Vector3.Lerp(a.Po, b.Po, g.K), Fx = g.Fx }; }
        if (!g.C) return g; var R = f.R[Chest]; return new Grip { On = true, P = R * (g.P - RJ[Chest]) + f.P[Chest], Ax = R * g.Ax, Fd = R * g.Fd, Po = R * g.Po, Fx = g.Fx };
    }
    // 手腕：掌心位置不动，绕着握把转 th、手肘外摆 ps，算出整条胳膊
    static void Hold(Frm f, int s, in Grip g, float th, float ps)
    {
        var H = _hand[s]; int a = s == 0 ? 6 : 10; var ax = Nz(g.Ax); var fd = Nz(g.Fd - ax * Vector3.Dot(g.Fd, ax)); var B = new M3 { X = ax, Y = fd, Z = Vector3.Cross(ax, fd) }; var A = new M3 { X = H.Kn, Y = H.Fd, Z = Vector3.Cross(H.Kn, H.Fd) }; var Rh = M3.Rot(ax, th) * B * A.T; var w = g.P - Rh * H.Off; var sh = f.P[Par[a]] + f.R[Par[a]] * (RJ[a] - RJ[Par[a]]); var u = Nz(w - sh); Limb(f, a, w, M3.Rot(u, ps) * Nz(g.Po - u * Vector3.Dot(g.Po, u)), false); f.R[a + 2] = Rh;
    }
    // 这样握手腕别不别扭：屈伸、左右偏、拧
    static float Awk(Frm f, int s, float th, float ps, Vector3 want)
    {
        int a = s == 0 ? 6 : 10; var H = _hand[s]; var u = Nz(RJ[a + 2] - RJ[a + 1]); var k = Nz(H.Kn - u * Vector3.Dot(H.Kn, u)); var p = Vector3.Cross(k, u); if (Vector3.Dot(p, H.Pn) < 0) p = -p; var Q = f.R[a + 1].T * f.R[a + 2]; var v = Q * u; const float r = MathF.PI / 180; float fl = MathF.Atan2(Vector3.Dot(v, p), Vector3.Dot(v, u)), dv = MathF.Asin(Math.Clamp(Vector3.Dot(v, k), -1, 1)); var c = Vector3.Cross(u, v); float l = c.Length(); var S = l < 1e-5f ? M3.Id : M3.Rot(c / l, MathF.Atan2(l, Vector3.Dot(u, v))); var e = S.T * Q * k; float tw = MathF.Atan2(Vector3.Dot(Vector3.Cross(k, e), u), Vector3.Dot(e, k));
        static float Sq(float x) => x * x; float z = Sq(fl > 0 ? fl / (48 * r) : fl / (42 * r)) + Sq(dv > 0 ? dv / (16 * r) : dv / (26 * r)) + .55f * Sq(tw / (62 * r)) + 9 * (Sq(MathF.Max(fl - 66 * r, 0) / (15 * r)) + Sq(MathF.Max(-fl - 58 * r, 0) / (15 * r)) + Sq(MathF.Max(dv - 20 * r, 0) / (10 * r)) + Sq(MathF.Max(-dv - 34 * r, 0) / (10 * r)) + Sq(MathF.Max(MathF.Abs(tw) - 85 * r, 0) / (18 * r))) + .12f * Sq(th / (70 * r)) + .35f * Sq(ps / (45 * r));
        var E = f.R[Chest].T * (f.P[a + 1] - f.P[Chest]); float ex = MathF.Abs(E.X) / .215f, ez = E.Z / .15f, ins = MathF.Max(1.15f - MathF.Sqrt(ex * ex + ez * ez), 0); if (E.Y > -.42f && E.Y < .18f) z += 14 * ins; return z + 5 * MathF.Max(f.P[a + 1].Y - f.P[a].Y - .02f, 0) / .15f + 400 * MathF.Max(0, (want - f.P[a + 2] - f.R[a + 2] * H.Off).Length() - .004f);
    }
    // 整段动作的手一起调：每帧挑一个 (转, 外摆)，相邻两帧不许跳。循环动作绕三圈取中间
    static readonly float[] Ths = Enumerable.Range(-8, 17).Select(i => i * 11f * MathF.PI / 180).ToArray(), Pss = Enumerable.Range(-4, 9).Select(i => i * 14f * MathF.PI / 180).ToArray();
    static void Wrists(List<Frm> L, List<Pz> Q, bool loop)
    {
        for (int s = 0; s < 2; s++)
        {
            if (!Q[0].H[s].On) continue; int n = L.Count, m = Ths.Length * Pss.Length; var G = new Grip[n]; for (int i = 0; i < n; i++) G[i] = World(L[i], Q[i].H[s]); var C = new float[n, m]; System.Threading.Tasks.Parallel.For(0, n, i => { var f = L[i].Copy(); for (int k = 0; k < m; k++) { float th = Ths[k / Pss.Length], ps = Pss[k % Pss.Length]; Hold(f, s, G[i], th, ps); C[i, k] = Awk(f, s, th, ps, G[i].P) + G[i].Fx * th * th * 7; } });
            int N = loop ? n * 3 : n; var bk = new int[N, m]; var F = new float[m]; for (int k = 0; k < m; k++) F[k] = C[0, k]; const float r30 = MathF.PI / 6; for (int t = 1; t < N; t++) { var Z = new float[m]; for (int k = 0; k < m; k++) { float b = 1e30f; int bi = 0; for (int j = 0; j < m; j++) { float dt = (Ths[k / Pss.Length] - Ths[j / Pss.Length]) / r30, dp = (Pss[k % Pss.Length] - Pss[j % Pss.Length]) / r30, z = F[j] + 5 * (dt * dt + dp * dp); if (z < b) { b = z; bi = j; } } Z[k] = b + C[t % n, k]; bk[t, k] = bi; } F = Z; }
            var seq = new int[N]; int q = Array.IndexOf(F, F.Min()); for (int t = N - 1; t >= 0; t--) { seq[t] = q; q = bk[t, q]; } var th0 = new float[n]; var ps0 = new float[n]; for (int i = 0; i < n; i++) { int k = seq[loop ? n + i : i]; th0[i] = Ths[k / Pss.Length]; ps0[i] = Pss[k % Pss.Length]; } th0 = Soft(th0, loop); ps0 = Soft(ps0, loop);
            for (int i = 0; i < n; i++) { Hold(L[i], s, G[i], th0[i], ps0[i]); int a = s == 0 ? 6 : 10; var d = Nz(L[i].P[a + 2] - L[i].P[a + 1]); float tw = Math.Clamp(Vector3.Dot((L[i].R[a + 2] * L[i].R[a + 1].T).Log(), d), -1.6f, 1.6f); L[i].R[a + 1] = M3.Rot(d, tw * .5f) * L[i].R[a + 1]; } // 前臂分担一半扭转
        }
    }
    static float[] Soft(float[] a, bool loop) { int n = a.Length; for (int it = 0; it < 4; it++) { var o = new float[n]; for (int i = 0; i < n; i++) o[i] = (a[loop ? (i + n - 1) % n : Math.Max(0, i - 1)] + 2 * a[i] + a[loop ? (i + 1) % n : Math.Min(n - 1, i + 1)]) / 4; a = o; } return a; }

    // 身子和腿（手留给 Wrists）
    static Frm Body(Pz p)
    {
        var f = new Frm(); for (int j = 0; j < NB; j++) f.R[j] = M3.Id; var H = M3.Euler(p.HipR.X, p.HipR.Y, p.HipR.Z); var S = M3.Euler(p.SpR.X, p.SpR.Y, p.SpR.Z); var hd = M3.Euler(p.Head.X, p.Head.Y, p.Head.Z); f.R[0] = H; f.R[1] = H * M3.Slerp(M3.Id, S, .45f); f.R[2] = H * S; f.R[Head] = p.HeadChest ? H * S * hd : hd; f.R[Neck] = M3.Slerp(f.R[2], f.R[Head], .5f); f.R[5] = f.R[2] * M3.Euler(p.ClL.X, p.ClL.Y, p.ClL.Z); f.R[9] = f.R[2] * M3.Euler(p.ClR.X, p.ClR.Y, p.ClR.Z); f.R[20] = f.R[21] = H; f.P[0] = p.Hip; Chain(f);
        for (int s = 0; s < 2; s++) { var q = p.F[s]; var Fr0 = M3.Euler(q.Yaw, q.Pit); var ank = new Vector3(q.X, q.Y, q.Z) + Fr0 * V(0, .07f, 0); int t = s == 0 ? 13 : 16; Limb(f, t, ank, M3.Euler(q.Yaw * .8f + q.Kn) * V(0, 0, 1) + V(0, q.Ku, 0), true); f.R[t + 2] = Fr0 * M3.Euler(s == 0 ? -6 : 6); } return f;
    }
    // 关键姿势 → 每秒 fps 帧。sig 抹平多少秒；ease 0 匀速 1 缓入缓出；live 呼吸和微晃的幅度；more 每一刻再加点什么
    const int Fine = 60;
    static ClipData Key((float t, Pz p)[] K, float dur, bool loop, float fps = 20, float sig = .055f, float ease = .6f, float live = 0, float v = 0, Action<Pz, float> more = null)
    {
        int n = (int)MathF.Round(dur * Fine), m = loop ? n : n + 1; var Q = new List<Pz>(); for (int k = 0; k < m; k++)
        {
            float t = k / (float)Fine; int j = 0; while (j < K.Length - 1 && K[j + 1].t <= t + 1e-5f) j++; Pz q; if (j == K.Length - 1) q = K[^1].p.Copy(); else { float a = (t - K[j].t) / (K[j + 1].t - K[j].t); a = a * (1 - ease) + a * a * (3 - 2 * a) * ease; q = Pz.Mix(K[j].p, K[j + 1].p, a); } more?.Invoke(q, t);
            if (live > 0) { float w = MathF.Tau * k / n; q.SpR += live * V(.5f * MathF.Sin(w), .9f * MathF.Sin(w * MathF.Max(1, MathF.Round(dur / 3.4f))) + .3f * MathF.Sin(w * 2), .5f * MathF.Sin(w + 1.2f)); q.Hip += V(.004f * live * MathF.Sin(w + .4f), -.002f * live * (1 - MathF.Cos(w * 2)), 0); } Q.Add(q);
        }
        return Bake(Q, dur, loop, fps, sig, v);
    }
    static ClipData Bake(List<Pz> Q, float dur, bool loop, float fps, float sig, float v) { int o = Math.Max(2, (int)MathF.Round(dur * fps)), cnt = loop ? o : o + 1; Q = Blur(Q, sig * Fine, loop); var P = Enumerable.Range(0, cnt).Select(i => Q[Math.Min((int)MathF.Round(i * Fine / fps), Q.Count - 1)]).ToList(); var L = P.Select(Body).ToList(); Wrists(L, P, loop); foreach (var f in L) f.R[Wpn] = default; return new ClipData { N = cnt, Loop = loop ? 1 : 0, V = v, T = dur, Raw = Encode(L) }; }
    // 在姿势参数上抹平（手脚的落点一起抹），比抹矩阵干净：骨头长度不变，握着的手不离开握把
    static List<Pz> Blur(List<Pz> Q, float sig, bool loop)
    {
        if (sig < .3f) return Q; int r = (int)MathF.Ceiling(sig * 2.5f), n = Q.Count; var w = Enumerable.Range(-r, 2 * r + 1).Select(i => MathF.Exp(-.5f * i * i / (sig * sig))).ToArray(); float ws = w.Sum(); var O = new List<Pz>(n);
        for (int i = 0; i < n; i++)
        {
            var o = new Pz { HeadChest = Q[i].HeadChest }; o.Hip = default; var f = new float[2, 7]; var g = new Vector3[2, 4]; for (int k = -r; k <= r; k++) { int j = loop ? ((i + k) % n + n) % n : Math.Clamp(i + k, 0, n - 1); float a = w[k + r] / ws; var q = Q[j]; o.Hip += a * q.Hip; o.HipR += a * q.HipR; o.SpR += a * q.SpR; o.Head += a * q.Head; o.ClL += a * q.ClL; o.ClR += a * q.ClR; for (int s = 0; s < 2; s++) { var F = q.F[s]; Span<float> v = [F.X, F.Y, F.Z, F.Yaw, F.Pit, F.Kn, F.Ku]; for (int c = 0; c < 7; c++) f[s, c] += a * v[c]; var G = q.H[s]; if (G.On && !G.Two && G.C == Q[i].H[s].C) { g[s, 0] += a * G.P; g[s, 1] += a * G.Ax; g[s, 2] += a * G.Fd; g[s, 3] += a * G.Po; g2[s] += a; } } }
            for (int s = 0; s < 2; s++) { o.F[s] = new Foot(f[s, 0], f[s, 1], f[s, 2], f[s, 3], f[s, 4]) { Kn = f[s, 5], Ku = f[s, 6] }; var G = Q[i].H[s]; if (G.On && !G.Two && g2[s] > .3f) { float d = 1 / g2[s]; G.P = g[s, 0] * d; G.Ax = g[s, 1] * d; G.Fd = g[s, 2] * d; G.Po = g[s, 3] * d; } o.H[s] = G; g2[s] = 0; } O.Add(o);
        }
        return O;
    }
    static readonly float[] g2 = new float[2];

    // 走路、跑步：腿、骨盆、脊梁借现成的那一段，上身再往 tor 里给的角度靠，手另给。sink 蹲下去多少；frames 不给就跟原来一样多
    static ClipData Gait(string from, Func<float, Pz, Pz> up, float sink = 0, float lean = 0, float roll = 0, float yaw = 0, float v = 0, float headLift = .75f)
    {
        var src = Get(from); var c = _an.Clips[from]; int n = src.Length; var L = new List<Frm>(); var Q = new List<Pz>(); for (int k = 0; k < n; k++)
        {
            float ph = k / (float)n; var f = src[k].Copy(); var foot = new[] { f.P[15], f.P[18] }; var fr = new[] { f.R[15], f.R[18] }; f.P[0].Y -= sink; f.P[0].Z -= sink * .35f; var add = M3.Euler(yaw, lean, roll); f.R[0] = M3.Euler(yaw * .5f, lean * .4f, roll * .5f) * f.R[0]; f.R[1] = M3.Euler(yaw * .8f, lean * .75f, roll * .8f) * f.R[1]; f.R[2] = add * f.R[2]; f.R[Head] = M3.Euler(yaw * .3f, lean * (1 - headLift), roll * .35f) * f.R[Head]; var p = up(ph, new Pz()); f.R[Head] = M3.Euler(p.Head.X, p.Head.Y, p.Head.Z) * f.R[Head]; f.R[Neck] = M3.Slerp(f.R[2], f.R[Head], .5f); f.R[5] = add * M3.Slerp(src[k].R[5], src[k].R[2], .7f); f.R[9] = add * M3.Slerp(src[k].R[9], src[k].R[2], .7f); f.R[20] = f.R[21] = f.R[0]; Chain(f);
            for (int s = 0; s < 2; s++) { int t = s == 0 ? 13 : 16; var kn = src[k].P[t + 1] - (src[k].P[t] + src[k].P[t + 2]) * .5f; Limb(f, t, foot[s], kn + V(0, 0, .12f), true); f.R[t + 2] = fr[s]; f.R[20 + s] = M3.Slerp(f.R[0], f.R[t], .35f); } L.Add(f); Q.Add(p);
        }
        for (int k = 0; k < n; k++) { if (Q[k].ClL != default) L[k].R[5] = L[k].R[5] * M3.Euler(Q[k].ClL.X, Q[k].ClL.Y, Q[k].ClL.Z); if (Q[k].ClR != default) L[k].R[9] = L[k].R[9] * M3.Euler(Q[k].ClR.X, Q[k].ClR.Y, Q[k].ClR.Z); } Wrists(L, Q, true); foreach (var f in L) f.R[Wpn] = default; return new ClipData { N = n, Loop = 1, V = v > 0 ? v : c.V, T = v > 0 ? c.T * c.V / v : c.T, Raw = Encode(L) };
    }
    static ClipData Mirrored(ClipData c)
    {
        var L = new List<Frm>(); for (int k = 0; k < c.N; k++) { var f = Decode(c, k); var o = new Frm(); for (int j = 0; j < NB; j++) { int m = j is >= 5 and <= 8 ? j + 4 : j is >= 9 and <= 12 ? j - 4 : j is >= 13 and <= 15 ? j + 3 : j is >= 16 and <= 18 ? j - 3 : j == 20 ? 21 : j == 21 ? 20 : j; var R = f.R[m]; o.R[j] = new M3 { X = new(R.X.X, -R.X.Y, -R.X.Z), Y = new(-R.Y.X, R.Y.Y, R.Y.Z), Z = new(-R.Z.X, R.Z.Y, R.Z.Z) }; o.P[j] = new(-f.P[m].X, f.P[m].Y, f.P[m].Z); } L.Add(o); } return new ClipData { N = c.N, Loop = c.Loop, V = c.V, T = c.T, Raw = Encode(L) };
    }
}
