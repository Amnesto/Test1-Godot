using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Era.Bench;

// 3×3 转动，按列存：X Y Z 是三根轴转到哪儿
public struct M3
{
    public Vector3 X, Y, Z; public static readonly M3 Id = new() { X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ };
    public static Vector3 operator *(in M3 m, Vector3 v) => m.X * v.X + m.Y * v.Y + m.Z * v.Z;
    public static M3 operator *(in M3 a, in M3 b) => new() { X = a * b.X, Y = a * b.Y, Z = a * b.Z };
    public readonly M3 T => new() { X = new(X.X, Y.X, Z.X), Y = new(X.Y, Y.Y, Z.Y), Z = new(X.Z, Y.Z, Z.Z) };
    public static M3 Rot(Vector3 ax, float a) { ax = CrewAnim.Nz(ax); var (s, c) = MathF.SinCos(a); float t = 1 - c; return new M3 { X = new(t * ax.X * ax.X + c, t * ax.X * ax.Y + s * ax.Z, t * ax.X * ax.Z - s * ax.Y), Y = new(t * ax.X * ax.Y - s * ax.Z, t * ax.Y * ax.Y + c, t * ax.Y * ax.Z + s * ax.X), Z = new(t * ax.X * ax.Z + s * ax.Y, t * ax.Y * ax.Z - s * ax.X, t * ax.Z * ax.Z + c) }; }
    public static M3 Euler(float yaw, float pitch = 0, float roll = 0) { const float r = MathF.PI / 180; return Rot(Vector3.UnitY, yaw * r) * Rot(Vector3.UnitX, pitch * r) * Rot(Vector3.UnitZ, -roll * r); }     // 度：左转、前俯、向左倾为正
    public readonly Vector3 Log() { float c = Math.Clamp((X.X + Y.Y + Z.Z - 1) / 2, -1, 1), a = MathF.Acos(c); var w = new Vector3(Y.Z - Z.Y, Z.X - X.Z, X.Y - Y.X); float n = w.Length(); return a < 1e-5f ? default : n > 1e-6f ? w / n * a : new Vector3(a, 0, 0); }
    public static M3 Slerp(in M3 a, in M3 b, float t) { var w = (a.T * b).Log(); float l = w.Length(); return l < 1e-6f ? a : a * Rot(w / l, l * t); }
    public readonly M3 Ortho() { var z = CrewAnim.Nz(Z); var x = CrewAnim.Nz(Vector3.Cross(Y, z)); return new M3 { X = x, Y = Vector3.Cross(z, x), Z = z }; }
}

// 给炮组、机枪组做动作的工具：crewanim make 把新动作写进 data/anim/anim-wwi.anim；crewanim sheet … 不开 Godot 就把一段动作画成一排小图。
// 姿势的写法照网页版 assets-src 的 anim.py、sets5.py：骨盆、胸、头给转角，手脚给落点，两节的胳膊腿自己解。走路的腿借现成的 walk、jog、crun
public static partial class CrewAnim
{
    public const int NB = 22; public static readonly string[] BN = ["hips", "spine", "chest", "neck", "head", "clavL", "uarmL", "farmL", "handL", "clavR", "uarmR", "farmR", "handR", "thighL", "shinL", "footL", "thighR", "shinR", "footR", "weapon", "tailL", "tailR"];
    static readonly int[] Par = [-1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 0, 16, 17, 2, 0, 0]; const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, Wpn = 19;
    public static Vector3 Nz(Vector3 v) { float l = v.Length(); return l < 1e-9f ? Vector3.UnitY : v / l; }
    public sealed class Frm { public M3[] R = new M3[NB]; public Vector3[] P = new Vector3[NB]; public Frm Copy() => new() { R = (M3[])R.Clone(), P = (Vector3[])P.Clone() }; }     // 每根骨头的朝向和关节位置
    public sealed class ClipData { public int S, N, Loop; public float V, T; public byte[] Raw; }

    // ---- 动作文件 ----
    public sealed class AnimFile
    {
        public string Set; public int Bones; public readonly Dictionary<string, ClipData> Clips = []; public readonly List<string> Order = [];
        public static AnimFile Read(string f)
        {
            var b = File.ReadAllBytes(f); int n = BitConverter.ToInt32(b, 4); var p = JsonDocument.Parse(b.AsMemory(8, n)).RootElement.EnumerateObject().First(); var a = new AnimFile { Set = p.Name, Bones = p.Value.GetProperty("bones").GetInt32() }; int o = 12 + n + p.Value.GetProperty("off").GetInt32(), w = a.Bones * 24;
            foreach (var c in p.Value.GetProperty("clips").EnumerateObject()) { var q = c.Value; var d = new ClipData { S = q.GetProperty("s").GetInt32(), N = q.GetProperty("n").GetInt32(), Loop = q.GetProperty("loop").GetInt32(), V = q.GetProperty("v").GetSingle(), T = q.GetProperty("T").GetSingle() }; d.Raw = b.AsSpan(o + d.S * w, d.N * w).ToArray(); a.Clips[c.Name] = d; a.Order.Add(c.Name); }
            return a;
        }
        public void Write(string f)
        {
            int s = 0; var sb = new StringBuilder("{\"" + Set + "\":{\"off\":0,\"frames\":" + Clips.Values.Sum(c => c.N) + ",\"bones\":" + Bones + ",\"clips\":{"); bool first = true; foreach (var k in Order) { var c = Clips[k]; c.S = s; s += c.N; if (!first) sb.Append(','); first = false; sb.Append(FormattableString.Invariant($"\"{k}\":{{\"s\":{c.S},\"n\":{c.N},\"loop\":{c.Loop},\"v\":{c.V:0.###},\"T\":{c.T:0.###}}}")); }
            sb.Append("}}}"); var j = Encoding.UTF8.GetBytes(sb.ToString()); using var w = new BinaryWriter(File.Create(f)); w.Write(Encoding.ASCII.GetBytes("ANM1")); w.Write(j.Length); w.Write(j); w.Write(s * Bones * 24); foreach (var k in Order) w.Write(Clips[k].Raw);
        }
    }
    static AnimFile _an; static Vector3[] RJ; public static string AnimPath => Path.Combine(Era.Sim.Paths.Data, "anim", "anim-wwi.anim");

    // 烘好的一帧 [R | p − R·关节] 还原成朝向和关节位置
    static Frm Decode(ClipData c, int k)
    {
        var f = new Frm(); for (int j = 0; j < NB; j++) { int o = (k * _an.Bones + j) * 24; float H(int i) => (float)BitConverter.ToHalf(c.Raw, o + i * 2); f.R[j] = new M3 { X = new(H(0), H(4), H(8)), Y = new(H(1), H(5), H(9)), Z = new(H(2), H(6), H(10)) }; f.P[j] = new Vector3(H(3), H(7), H(11)); if (RJ != null) f.P[j] += f.R[j] * RJ[j]; } return f;
    }
    static Frm[] Get(string clip) { var c = _an.Clips[clip]; return Enumerable.Range(0, c.N).Select(k => Decode(c, k)).ToArray(); }
    static byte[] Encode(IReadOnlyList<Frm> L)
    {
        var o = new byte[L.Count * NB * 24]; for (int k = 0; k < L.Count; k++) for (int j = 0; j < NB; j++) { var R = L[k].R[j]; var t = L[k].P[j] - R * RJ[j]; Span<float> v = [R.X.X, R.Y.X, R.Z.X, t.X, R.X.Y, R.Y.Y, R.Z.Y, t.Y, R.X.Z, R.Y.Z, R.Z.Z, t.Z]; for (int i = 0; i < 12; i++) BitConverter.TryWriteBytes(o.AsSpan((k * NB + j) * 24 + i * 2), (Half)v[i]); } return o;
    }

    // 关节在静止姿势里的位置：父骨头和子骨头都带着这个点走，两边算出来的地方要一样，几千帧一起做最小二乘
    static void Joints()
    {
        RJ = null; var J = new Vector3[NB]; J[0] = new(0, .90f, 0); var all = _an.Clips.Where(c => c.Key is not ("dieX")).SelectMany(c => Enumerable.Range(0, c.Value.N).Where(k => k % 2 == 0).Select(k => Decode(c.Value, k))).ToArray(); float worst = 0;
        for (int j = 1; j < NB; j++)
        {
            if (j == Wpn) continue; int p = Par[j]; var A = new double[3, 4]; int n = 0; foreach (var f in all)
            {
                var D = f.R[p]; var E = f.R[j]; Span<Vector3> row = [new(D.X.X - E.X.X, D.Y.X - E.Y.X, D.Z.X - E.Z.X), new(D.X.Y - E.X.Y, D.Y.Y - E.Y.Y, D.Z.Y - E.Z.Y), new(D.X.Z - E.X.Z, D.Y.Z - E.Y.Z, D.Z.Z - E.Z.Z)]; var r = f.P[j] - f.P[p]; Span<float> rr = [r.X, r.Y, r.Z]; n++;
                for (int q = 0; q < 3; q++) { Span<double> a = [row[q].X, row[q].Y, row[q].Z, rr[q]]; for (int x = 0; x < 3; x++) for (int y = 0; y < 4; y++) A[x, y] += a[x] * a[y]; }
            }
            for (int i = 0; i < 3; i++) { double d = A[i, i]; for (int y = i; y < 4; y++) A[i, y] /= d; for (int x = 0; x < 3; x++) if (x != i) { double m = A[x, i]; for (int y = i; y < 4; y++) A[x, y] -= m * A[i, y]; } } J[j] = new((float)A[0, 3], (float)A[1, 3], (float)A[2, 3]);
            double e = 0; foreach (var f in all) e += ((f.R[p] * J[j] + f.P[p]) - (f.R[j] * J[j] + f.P[j])).LengthSquared(); e = Math.Sqrt(e / n); worst = MathF.Max(worst, (float)e);
        }
        RJ = J; if (worst > .02f) Console.WriteLine($"关节位置还原得不准：差 {worst * 100:0.0} 厘米");
    }

    // ---- 手：握拳的轴（拇指那侧）、手指方向、掌心离手腕多远。从现成的动作里反推：机枪、火炮那几段握在哪儿写在 sets5.py 里 ----
    struct Palm { public Vector3 Kn, Fd, Pn, Off; } static readonly Palm[] _hand = new Palm[2];
    static void Hands()
    {
        for (int s = 0; s < 2; s++)
        {
            int h = s == 0 ? 8 : 12, fa = h - 1; float sx = s == 0 ? 1 : -1; var off = new List<Vector3>(); void Add(string c, Vector3 g) { foreach (var f in Get(c)) off.Add(f.R[h].T * (g - f.P[h])); }
            Add("mgS", new(sx * .085f, 1.12f, .46f)); Add("mgG", new(sx * .085f, .60f, -.16f)); var o = Med(off); var kn = Vector3.Zero; foreach (var c in new[] { "walk", "jog", "cwalk", "crun", "idle", "cidle" }) foreach (var f in Get(c)) kn += f.R[h].T * f.R[Wpn].Y; kn = Nz(kn);
            var u = Nz(RJ[h] - RJ[fa]); var per = o - kn * Vector3.Dot(o, kn); float l = per.Length(), a = MathF.Asin(Math.Clamp(.037f / l, 0, .9f)); M3 r1 = M3.Rot(kn, a), r2 = M3.Rot(kn, -a); var f1 = Nz(r1 * per); var f2 = Nz(r2 * per); var fd = Vector3.Dot(f1, u) > Vector3.Dot(f2, u) ? f1 : f2; var pn = Nz(per - fd * Vector3.Dot(per, fd));
            _hand[s] = new Palm { Kn = kn, Fd = fd, Pn = pn, Off = o }; if (_talk) Console.WriteLine($"手{(s == 0 ? "左" : "右")} 拳轴 {kn:0.00} 指 {fd:0.00} 掌 {pn:0.00} 掌心 {o:0.000} 前臂 {u:0.00}");
        }
    }
    static Vector3 Med(List<Vector3> L) { float M(Func<Vector3, float> f) { var a = L.Select(f).Order().ToArray(); return a[a.Length / 2]; } return new(M(v => v.X), M(v => v.Y), M(v => v.Z)); }
    static bool _talk; static void Open() { if (_an != null) return; _an = AnimFile.Read(AnimPath); Joints(); Hands(); }
}
