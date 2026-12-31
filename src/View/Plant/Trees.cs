using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 一张地图上的树和灌木。每棵有自己的档；换档时新旧两档各画一部分像素，短暂过渡。跳镜头直接到新档
sealed class Trees
{
    struct T { public float X, Y, Z, S, Yaw, Rnd, Fade, Cut; public int Seen; public byte Sp, Lod, Old, State; } // Cut 掉了几成叶子（负数是炸掉的）；State 0 站着 1 倒了 2 只剩残桩
    struct Chunk { public Vector3 C; public float R; public int A, B; }
    sealed class Fall { public int I; public float T0, Ax, Az, End; }
    public int Force = -1;                                                       // 开发用：全部强制用某一档

    readonly List<Species> _sp = []; readonly Dictionary<string, int> _ix = []; T[] _t = []; Chunk[] _c = []; PBatch[][] _v, _sd; readonly List<Fall> _fall = []; int[] _trunk = []; Snags _snag; int _frame; Vector3 _lastEye; float _lastFov, _thin = 1; Vector3 _tint = Vector3.One; float _snow; float[] _kh;
    public int Count => _t.Length; public Snags Snag => _snag;

    static string Name(string k, float yaw, Func<string, bool> has) => k == "haw" ? "bush" : k == "cact" && yaw * 17 % 1 < .38f ? "agave" : has(k) ? k : "oak";
    static readonly HashSet<string> Ever = ["fir", "pine", "sugi", "cypress", "olive", "palm", "bamboo", "cact", "agave", "ichu", "dry", "bare", "sage"];

    // 后台线程
    public void Prepare(Stage s, Pak view)
    {
        var L = s.Land; var far = Far(view); var all = new List<(Plant p, bool out_)>(L.Trees.Length + L.Bushes.Length + far.Length); foreach (var p in L.Trees) all.Add((p, false)); foreach (var p in L.Bushes) all.Add((p, false)); foreach (var p in far) if (L.Radius == C.Half || Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) >= L.Border) all.Add((p, true)); _snag = new Snags(); var has = new Dictionary<string, bool>(); bool Has(string k) { if (!has.TryGetValue(k, out var v)) has[k] = v = System.IO.File.Exists(Assets.D($"proc/tree_{k}.prc")); return v; }
        var t = new List<T>(all.Count); var names = new List<string>(); foreach (var (p, _) in all) { if (p.Stump) { _snag.Add(p.X, L.Bare(p.X, p.Z), p.Z, .78f + p.Scale * .32f, p.Yaw, (int)(Frac(p.X * .37f + p.Z * .71f) * 3)); continue; } var k = Name(L.Species[p.Sp], p.Yaw, Has); if (!_ix.TryGetValue(k, out int i)) { _ix[k] = i = names.Count; names.Add(k); } float ch = s.Ground.ChurnAt(p.X, p.Z), r = Frac(p.Yaw * 7.13f + p.X * .137f); t.Add(new T { X = p.X, Z = p.Z, Y = L.Bare(p.X, p.Z), S = p.Scale, Yaw = p.Yaw, Rnd = r, Sp = (byte)i, Lod = 255, Fade = 1, Cut = ch > .12f ? -MathF.Min(.95f, M0.Ss(.12f, .75f, ch) * (.55f + .7f * r)) : 0 }); }
        var sp = new Species[names.Count]; Parallel.For(0, sp.Length, i => sp[i] = new Species(names[i])); _sp.AddRange(sp); _kh = _sp.Select(q => q.K is "palm" or "poplar" or "cypress" ? 1.24f : Math.Clamp(MathF.Sqrt(q.H / 13), .44f, 1.12f)).ToArray();
        // 按 56 米（战场外 260 米）的方块分组，整块判断看不看得见
        long Key(in T q) { bool o = MathF.Max(MathF.Abs(q.X), MathF.Abs(q.Z)) > L.Border + 20; float c = o ? 260 : 56; return ((o ? 1L : 0) << 40) | (long)((int)MathF.Floor(q.X / c) + 4096) << 16 | (uint)((int)MathF.Floor(q.Z / c) + 4096); }
        _t = t.OrderBy(q => Key(q)).ToArray(); var ch2 = new List<Chunk>(); for (int a = 0; a < _t.Length;) { long k = Key(_t[a]); int b = a; Vector3 lo = Vector3.One * 1e9f, hi = -lo; float m = 0; while (b < _t.Length && Key(_t[b]) == k) { ref var q = ref _t[b]; var e = _sp[q.Sp]; lo = lo.Min(new Vector3(q.X, q.Y, q.Z)); hi = hi.Max(new Vector3(q.X, q.Y + e.H * q.S, q.Z)); m = MathF.Max(m, e.Rad * q.S); b++; } ch2.Add(new Chunk { A = a, B = b, C = (lo + hi) / 2, R = (hi - lo).Length() / 2 + m }); a = b; } _c = ch2.ToArray();
        // 树干号 → 哪棵树
        _trunk = new int[L.Trunk.Length / 3]; var g = new Dictionary<(int, int), int>(); for (int i = 0; i < _t.Length; i++) g[((int)MathF.Round(_t[i].X * 4), (int)MathF.Round(_t[i].Z * 4))] = i; for (int i = 0; i < _trunk.Length; i++) { int x = (int)MathF.Round(L.Trunk[i * 3] * 4), z = (int)MathF.Round(L.Trunk[i * 3 + 1] * 4); _trunk[i] = -1; for (int dz = -1; dz <= 1 && _trunk[i] < 0; dz++) for (int dx = -1; dx <= 1; dx++) if (g.TryGetValue((x + dx, z + dz), out int q)) { _trunk[i] = q; break; } }
        var pal = Pal(s); if (pal.TryGetProperty("t", out var tv)) _tint = new(tv[0].GetSingle(), tv[1].GetSingle(), tv[2].GetSingle()); _snow = pal.GetProperty("sn").GetSingle(); _thin = MathF.Min(1, MathF.Sqrt(5200f / Math.Max(1, L.Trees.Length + L.Bushes.Length)) * 1.15f); _snag.Prepare();
    }
    static float Frac(float v) => v - MathF.Floor(v);
    public static JsonElement Pal(Stage s) { var c = LandData.Common(System.IO.Path.GetDirectoryName(s.Setup.MapFile)); return s.Land.Desc.TryGetProperty("gp", out var g) && c.GetProperty("PAL").TryGetProperty(g.GetString(), out var p) ? p : c.GetProperty("P0"); }
    static Plant[] Far(Pak p) { if (p == null || !p.Has("FART")) return []; var b = p.Get("FART"); var o = new Plant[b.Length / 20]; for (int i = 0; i < o.Length; i++) { var f = MemoryMarshal.Cast<byte, float>(b.AsSpan(i * 20 + 4, 16)); o[i] = new Plant(b[i * 20], b[i * 20 + 1] == 1, f[0], f[1], f[2], f[3]); } return o; }

    static Rid _quad; static Rid Quad() { if (_quad.IsValid) return _quad; _quad = RenderingServer.MeshCreate(); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0) }; a[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 }; Era.View.Assets.UploadTriangles(_quad, a); return _quad; }

    public void Load(Stage s, Texture2D bark)
    {
        _v = new PBatch[_sp.Count][]; _sd = new PBatch[_sp.Count][];
        for (int i = 0; i < _sp.Count; i++)
        {
            var q = _sp[i]; bool ever = Ever.Contains(q.K); q.Upload(bark, q.K == "dry" && _snow > .1f ? new Vector3(.62f, .64f, .72f) : ever ? Vector3.One : _tint, q.K == "bare" ? 0 : _snow > .9f ? .80f : _snow * .38f); float r = q.Rad * 1.7f;
            _v[i] = [new(q.Mesh[0], s.Scenario, false, r), new(q.Mesh[1], s.Scenario, false, r), new(q.Mesh[2], s.Scenario, false, r), new(Quad(), s.Scenario, false, r, q.ImpMat)]; _sd[i] = [new(q.Mesh[1], s.Scenario, true, r), new(q.Mesh[3], s.Scenario, true, r), new(Quad(), s.Scenario, true, r, q.ShMat)];
        }
        _snag.Load(s, bark, _snow);
    }

    // 倒下的树：沿 (dx,dz) 倒，脚下留个断桩
    public void Topple(Stage s, int trunk, float dx, float dz, float t)
    {
        if (trunk < 0 || trunk >= _trunk.Length || _trunk[trunk] < 0) return; int i = _trunk[trunk]; ref var q = ref _t[i]; if (q.State != 0) return; q.State = 1; float l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) { var (sn, cs) = MathF.SinCos(q.Rnd * 6.283f); dx = sn; dz = cs; l = 1; } dx /= l; dz /= l;
        var e = _sp[q.Sp]; float h = e.H * q.S, y1 = s.Land.Bare(q.X + dx * h * .7f, q.Z + dz * h * .7f); _fall.Add(new Fall { I = i, T0 = t, Ax = dx, Az = dz, End = MathF.PI / 2 - MathF.Atan2(y1 - q.Y, h * .7f) - MathF.Atan2(e.Rad * q.S * .42f, h * .75f) }); if (h > 4) { float r = MathF.Max(.08f, e.Foot * q.S); _snag.Stump(q.X - dx * r * 2.1f, q.Y, q.Z - dz * r * 2.1f, r, q.Rnd * 6); }
    }
    // 近处爆炸：震掉叶子；大火：烤焦
    public void Hurt(float x, float z, float r, float k, bool fire)
    {
        foreach (ref readonly var c in _c.AsSpan()) { float d = MathF.Sqrt((c.C.X - x) * (c.C.X - x) + (c.C.Z - z) * (c.C.Z - z)); if (d > c.R + r) continue; for (int i = c.A; i < c.B; i++) { ref var q = ref _t[i]; float e = MathF.Sqrt((q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z)); if (e > r) continue; float v = k * (1 - e / r); q.Cut = fire ? MathF.Min(.97f, MathF.Max(q.Cut, 0) + v) : q.Cut > 0 ? q.Cut : MathF.Max(-.95f, q.Cut - v); } }
    }

    public void Frame(Stage s)
    {
        _frame++; foreach (var a in _v) foreach (var b in a) b.N = 0; foreach (var a in _sd) foreach (var b in a) b.N = 0; var eye = s.Eye; float k = 1 / s.Fovk, full = s.Q.TreeFull * .42f, flat = s.Q.TreeFull * 1.25f;
        // 密林仍按棵数收缩。影子只在近处用全树，之后改用稀疏的投影网格。
        float mid = MathF.Min(s.Q.Tree, 480 * s.Q.Far) * (s.Q.Level < 2 ? .50f : .70f) * _thin, sf = s.Q.ShadowFar;
        float meshShadow = MathF.Min(sf, mid * .75f);
        bool jump = s.Shot || _frame == 1 || eye.DistanceSquaredTo(_lastEye) > 400 || MathF.Abs(s.Fovk - _lastFov) > .25f;
        _lastEye = eye; _lastFov = s.Fovk;
        float df = s.Real < .5 || jump ? 1 : MathF.Min(s.Dt * 8f, 1);
        var sun = s.Sun; float el = MathF.Max(sun.Y, .08f), hx = -sun.X / el, hz = -sun.Z / el;
        foreach (ref readonly var c in _c.AsSpan())
        {
            float cd = (c.C - eye).Length() - c.R; bool see = s.Sees(c.C, c.R), sh = cd < sf; if (sh) { float dy = c.C.Y - 6; var g = new Vector3(c.C.X + hx * 12, dy, c.C.Z + hz * 12); sh = see || s.Sees(g, c.R + 14); } if (!see && !sh) continue;
            for (int i = c.A; i < c.B; i++)
            {
                ref var q = ref _t[i]; if (q.State == 1) continue; var e = _sp[q.Sp]; float h = e.H * q.S; var m = new Vector3(q.X, q.Y + h * .5f, q.Z); float r = e.Rad * q.S * 1.05f, d = (m - eye).Length(), dk = d * k, kh = _kh[q.Sp]; bool on = see && s.Sees(m, r);
                if (on)
                {
                    float detail = e.H < 4 ? MathF.Max(kh, .76f) : kh;
                    float d0 = full * detail, d1 = flat * detail, d2 = MathF.Max(d1, mid * kh); byte lod = dk < d0 ? (byte)0 : dk < d1 ? (byte)1 : dk < d2 ? (byte)2 : (byte)3; if (Force >= 0) lod = (byte)Force; if (jump || q.Seen != _frame - 1 || q.Lod > 3 || Force >= 0 || Math.Abs(q.Lod - lod) > 1) { q.Lod = lod; q.Fade = 1; } else if (lod != q.Lod) { float edge = Math.Min(lod, q.Lod) switch { 0 => d0, 1 => d1, _ => d2 }; if (MathF.Abs(dk - edge) > edge * .02f && q.Fade >= 1) { q.Old = q.Lod; q.Lod = lod; q.Fade = 0; } }
                    q.Seen = _frame; var b = new Basis(Vector3.Up, q.Yaw); var o = new Vector3(q.X, q.Y, q.Z);
                    if (q.Fade < 1) { q.Fade = MathF.Min(1, q.Fade + df); if (q.Fade < 1) { ref var w = ref _v[q.Sp][q.Old].Add(); w.Set(b, o, q.S); w.A = q.Rnd; w.B = -MathF.Max(q.Fade, .004f); w.C = q.Cut; w.D = 0; } }
                    ref var p = ref _v[q.Sp][q.Lod].Add(); p.Set(b, o, q.S); p.A = q.Rnd; p.B = q.Fade; p.C = q.Cut; p.D = 0;
                }
                if (!sh || d > sf + r) continue; if (!on) { float t = h * .5f; if (!s.Sees(new Vector3(q.X + hx * t, q.Y, q.Z + hz * t), r + t * .6f)) continue; }
                { int l = d < 34 * kh ? 0 : d < meshShadow * kh ? 1 : 2; ref var p = ref _sd[q.Sp][l].Add(); p.Set(new Basis(Vector3.Up, q.Yaw), new Vector3(q.X, q.Y, q.Z), q.S); p.A = q.Rnd; p.B = 1; p.C = q.Cut; p.D = 0; }
            }
        }
        foreach (var f in _fall)
        {
            ref var q = ref _t[f.I]; var e = _sp[q.Sp]; float h = e.H * q.S, w = MathF.Sqrt(1.5f * 9.8f / MathF.Max(h, 2)), t = MathF.Max(0, s.T - f.T0), a = MathF.Min(f.End, .05f * MathF.Cosh(MathF.Min(w * t, 9)) - .05f), hit = MathF.Acosh(f.End / .05f + 1) / w; if (t > hit) a = f.End - .035f * MathF.Exp(-(t - hit) * 3.2f) * MathF.Abs(MathF.Sin((t - hit) * 7)); // 倒地后弹两下
            var m = new Vector3(q.X + f.Ax * h * .5f * MathF.Sin(a), q.Y + h * .5f * MathF.Cos(a), q.Z + f.Az * h * .5f * MathF.Sin(a)); float r = MathF.Max(h * .55f, e.Rad * q.S), d = (m - eye).Length(), dk = d * k / _kh[q.Sp]; bool on = s.Sees(m, r); if (!on && (d > sf || !s.Sees(m, r + h))) continue;
            var b = new Basis(new Vector3(f.Az, 0, -f.Ax), a) * new Basis(Vector3.Up, q.Yaw); var o = new Vector3(q.X, q.Y + .25f * MathF.Sin(a), q.Z); int l = dk < full ? 0 : dk < flat ? 1 : 2; if (on) { ref var p = ref _v[q.Sp][l].Add(); p.Set(b, o, q.S); p.A = q.Rnd; p.B = 1; p.C = q.Cut; p.D = MathF.Min(1, a); } if (d < sf) { ref var p = ref _sd[q.Sp][l == 2 ? 1 : l == 0 ? 0 : 1].Add(); p.Set(b, o, q.S); p.A = q.Rnd; p.B = 1; p.C = q.Cut; p.D = MathF.Min(1, a); }
        }
        foreach (var a in _v) foreach (var b in a) b.Flush(); foreach (var a in _sd) foreach (var b in a) b.Flush(); _snag.Frame(s);
    }

    public string Stat() { long tr = 0; var n = new int[4]; for (int i = 0; i < _sp.Count; i++) for (int l = 0; l < 4; l++) { n[l] += _v[i][l].N; tr += _v[i][l].N * (l < 3 ? _sp[i].Tris[l] : 2L); } return $"树 {_t.Length} 棵 各档 {string.Join('/', n)} 影 {string.Join('/', Enumerable.Range(0, 3).Select(l => _sd.Sum(q => q[l].N)))} 三角 {tr / 1e6:F2} M"; }
    public void Free() { if (_v != null) foreach (var a in (_v ?? []).Concat(_sd ?? [])) foreach (var b in a ?? []) b.Free(); foreach (var q in _sp) q.Free(); _sp.Clear(); _snag?.Free(); }
    // 叶子贴图、庄稼网格、公告板方片是几份画面共用的：数着几家在用，最后一家走了才放
    static int _use; static readonly object _uk = new();
    public static void Open() { lock (_uk) _use++; }
    public static void Close() { lock (_uk) { _use = Math.Max(0, _use - 1); if (_use > 0) return; Species.Clear(); CropMesh.Clear(); if (_quad.IsValid) { RenderingServer.FreeRid(_quad); _quad = default; } } }
}
