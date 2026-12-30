using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 旗面的图样：网页版每次现画，这里事先画好打成一包（shaders/flags.prc；data/tex/flags.prc 有的话优先）
static class FlagLib
{
    static Pak _p; static readonly object _lk = new(); static readonly Dictionary<string, string[]> Civil = new() { ["jn"] = ["jn", "jn_tk", "jn_ue", "jn_im", "jn_to", "jn_is"], ["ic"] = ["ic", "ic_hu"], ["bk"] = ["bk", "bk_ai", "bk_ch"], ["ec"] = ["ec", "ec_r"] }; // 同国内战时另一边打的旗
    public static void Read() { lock (_lk) { if (_p != null) return; var d = Assets.D("tex/flags.prc"); _p = Pak.Read(System.IO.File.Exists(d) ? System.IO.File.ReadAllBytes(d) : FileAccess.GetFileAsBytes("res://shaders/flags.prc")); } }
    public static bool Has(string k) => _p.Has(k);
    public static string Side(string nat, int nth) => Civil.TryGetValue(nat, out var v) ? v[nth % v.Length] : nat;
    public static Image Img(string k) { var im = new Image(); if (im.LoadPngFromBuffer(_p.Get(k)) != Error.Ok) throw new Exception("旗的图坏了 " + k); im.GenerateMipmaps(); return im; }
    public static Vector2 Zib(string k) => _p.Json.GetProperty("zib").TryGetProperty(k, out var e) ? new Vector2(e[0].GetSingle(), e[1].GetSingle()) : k == "fr" ? new Vector2(.5f, .155f) : Vector2.Zero;
}

public sealed partial class TroopPart
{
    const int MaxFlags = 256, MaxStakes = 1400; readonly List<string> _fk = []; Batch _cloth, _pole, _stake; Rid _clothMesh, _poleMesh, _stakeMesh; readonly Rid[] _fm = new Rid[3]; readonly Shader[] _fs = new Shader[3]; Texture2DArray _ftex; int _stakeN;

    // 只有成队列的步兵打旗
    string FlagOf(Stage s, Unit u) { if (u.Cls != Cls.Inf || u.K.NoFlag || u.K.Modern) return null; if (u.Kind == "nl_line") return "nl"; var nat = u.K.Nat ?? s.Setup.Factions[u.Fac].Nation; int nth = 0; for (int f = 0; f < u.Fac; f++) if (s.Units.Any(q => q.Fac == f && q.K.Nat == nat) && Foes((byte)f, u.Fac)) nth++; nat = FlagLib.Side(nat, nth); return FlagLib.Has(nat) ? nat : null; }

    void FlagInit()
    {
        _stakeN = 0; foreach (var u in _u) if (u.Flag != null && !_fk.Contains(u.Flag)) _fk.Add(u.Flag);
        for (int i = 0; i < 3; i++) { _fs[i] = GD.Load<Shader>("res://shaders/" + new[] { "flag", "flag_pole", "flag_stake" }[i] + ".gdshader"); _fm[i] = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_fm[i], _fs[i].GetRid()); }
        if (_fk.Count > 0)
        {
            var im = new Godot.Collections.Array<Image>(); foreach (var k in _fk) im.Add(FlagLib.Img(k)); _ftex = new Texture2DArray(); _ftex.CreateFromImages(im); foreach (var i in im) i.Dispose(); RenderingServer.MaterialSetParam(_fm[0], "tex", _ftex.GetRid()); var z = new Vector2[24]; for (int i = 0; i < _fk.Count && i < 24; i++) z[i] = FlagLib.Zib(_fk[i]); RenderingServer.MaterialSetParam(_fm[0], "zib", z);
            const int nx = 18, ny = 10; var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var I = new List<int>(); for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) { P.Add(new Vector3((float)i / nx, (float)j / ny, 0)); N.Add(Vector3.Back); U.Add(new Vector2((float)i / nx, (float)j / ny)); } for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i; I.AddRange([a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2]); } _clothMesh = Surf(P, N, U, I);
            P.Clear(); N.Clear(); U.Clear(); I.Clear(); Tube(P, N, U, I, [(-1, .021f), (1.955f, .017f), (1.955f, .026f), (1.985f, .026f), (1.99f, .012f), (2.03f, .030f), (2.17f, .002f)]); _poleMesh = Surf(P, N, U, I); _cloth = new Batch(_clothMesh, _fm[0], _s.Scenario, false, 3, true); _pole = new Batch(_poleMesh, _fm[1], _s.Scenario, false, 3, true);
        }
        if (_u.Any(u => u.K.Stake)) { var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var I = new List<int>(); Tube(P, N, U, I, [(-.255f, .050f), (1.40f, .036f), (1.695f, .004f)]); var r = new Basis(Vector3.Right, .82f); for (int i = 0; i < P.Count; i++) { P[i] = r * P[i]; N[i] = r * N[i]; } _stakeMesh = Surf(P, N, U, I); _stake = new Batch(_stakeMesh, _fm[2], _s.Scenario, false, 2.5f, true); _stake.Reserve(MaxStakes); }
    }
    // 一根竖着的六棱杆子，(高, 半径) 一圈圈接起来
    static void Tube(List<Vector3> P, List<Vector3> N, List<Vector2> U, List<int> I, (float y, float r)[] s) { float y0 = s[0].y, y1 = s[^1].y; for (int k = 0; k + 1 < s.Length; k++) { var (a, ra) = s[k]; var (b, rb) = s[k + 1]; int o = P.Count; float ny = b - a > .0001f ? (ra - rb) / (b - a) : MathF.Sign(ra - rb) * 9; for (int i = 0; i <= 6; i++) { var (sn, cs) = MathF.SinCos(i * MathF.Tau / 6); var n = new Vector3(cs, ny, sn).Normalized(); P.Add(new Vector3(cs * ra, a, sn * ra)); P.Add(new Vector3(cs * rb, b, sn * rb)); N.Add(n); N.Add(n); U.Add(new Vector2(i / 6f, (a - y0) / (y1 - y0))); U.Add(new Vector2(i / 6f, (b - y0) / (y1 - y0))); } for (int i = 0; i < 6; i++) { int q = o + i * 2; I.AddRange([q, q + 2, q + 1, q + 1, q + 2, q + 3]); } } }
    static Rid Surf(List<Vector3> P, List<Vector3> N, List<Vector2> U, List<int> I) { using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = P.ToArray(); a[(int)Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Mesh.ArrayType.TexUV] = U.ToArray(); a[(int)Mesh.ArrayType.Index] = I.ToArray(); var m = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(m, RenderingServer.PrimitiveType.Triangles, a); return m; }

    void Flags()
    {
        if (_cloth != null)
        {
            _cloth.N = _pole.N = 0; RenderingServer.MaterialSetParam(_fm[0], "now", _now); RenderingServer.MaterialSetParam(_fm[0], "wind", new Vector2(_s.Wind.X, _s.Wind.Z)); float far = 900 * _s.Fovk;
            foreach (var u in _u)
            {
                if (u.Flag == null || u.Bear < 0 || !u.Shown || _cloth.N >= MaxFlags) continue; ref var m = ref _m[u.Bear]; if (!m.On || m.State != 0) continue; if ((new Vector3(m.X, m.Y, m.Z) - _eye).LengthSquared() > far * far) continue;
                Inst q = default; q.Place(m.X + MathF.Sin(m.D) * .21f * m.S, m.Y + 1.02f * m.S, m.Z + MathF.Cos(m.D) * .21f * m.S, 0, 1); q.F0 = m.D; q.F1 = .1f; q.Mix = m.Rnd; q.Tag = _fk.IndexOf(u.Flag); _cloth.Grow() = q; _pole.Grow() = q;
            }
            _cloth.Flush(); _pole.Flush();
        }
        if (_stake != null) { bool add = false; foreach (var u in _u) if (u.K.Stake && !u.Skip && u.Shown) { ref var b = ref _B.U[u.I]; if (b.Form == Form.Line && b.Still > 16 && b.State == UState.Ok && b.N > 0) add |= Stakes(u, ref b); } if (add) _stake.Flush(); RenderingServer.MaterialSetParam(_fm[2], "now", _now); }
    }
    // 长弓手站定以后在阵前插两排削尖的木桩，插下就留在原地
    bool Stakes(Uv u, ref USnap b)
    {
        if (Hyp(u.StakeX - b.X, u.StakeZ - b.Z) < 9 && MathF.Abs(MathF.Sin((u.StakeD - b.Dir) / 2)) < .2f) return false; u.StakeX = b.X; u.StakeZ = b.Z; u.StakeD = b.Dir; var (s, c) = MathF.SinCos(b.Dir); int k = 0;
        for (int r = 0; r < 2; r++) for (float a = -b.Hw - 1; a <= b.Hw + 1; a += 1.5f)
            {
                if (_stakeN >= MaxStakes) return true; k++; float R1(int n) => Fr(MathF.Sin(k * 12.9898f + n * 78.233f + u.I * 3.1f) * 43758.547f); float l = a + r * .75f + (R1(1) - .5f) * .35f, f = b.Hd + 1.5f + r * 1.1f + (R1(2) - .5f) * .4f, x = b.X + c * l + s * f, z = b.Z - s * l + c * f; if (_s.Ground.InBox(x, z, .3f) >= 0 || _s.Ground.Wet(x, z)) continue;
                Inst q = default; q.Place(x, _s.Ground.Y(x, z), z, b.Dir + (R1(3) - .5f) * .5f, 1); q.F0 = _now + .2f + R1(4) * 3.2f; q.F1 = .88f + R1(5) * .24f; _stake.Grow() = q; _stakeN++;
            }
        return true;
    }
    void FlagFree() { _cloth?.Free(); _pole?.Free(); _stake?.Free(); _cloth = _pole = _stake = null; foreach (ref var r in _fm.AsSpan()) { if (r.IsValid) RenderingServer.FreeRid(r); r = default; } foreach (ref var r in new[] { _clothMesh, _poleMesh, _stakeMesh }.AsSpan()) if (r.IsValid) RenderingServer.FreeRid(r); _clothMesh = _poleMesh = _stakeMesh = default; _ftex?.Dispose(); _ftex = null; for (int i = 0; i < 3; i++) { _fs[i]?.Dispose(); _fs[i] = null; } _fk.Clear(); }
}
