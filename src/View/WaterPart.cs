using System;
using System.Collections.Generic;
using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 河、湖、海的水面。结了冰的湖是地面的一部分，不在这里
public sealed partial class WaterPart : IPart
{
    const int Rings = 24; Rid _mesh, _ins, _mat; Shader _sh; Vector3[] _p; Vector2[] _a, _b; Color[] _c; int[] _i; readonly Vector4[] _ring = new Vector4[Rings]; int _nr; bool _dirty;
    static Vector3 V3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    public void Prepare(Stage s)
    {
        var W = s.Land; var X = new List<Vector3>(); var A = new List<Vector2>(); var B = new List<Vector2>(); var K = new List<Color>(); var I = new List<int>(); void V(float x, float y, float z, float fx, float fz, float deep, float d, int kind) { X.Add(new Vector3(x, y, z)); A.Add(new Vector2(fx, fz)); B.Add(new Vector2(deep, d)); K.Add(new Color(kind * .5f, 0, 0)); }
        foreach (var r in W.Rivers)
        {
            const int C = 6; var L = r.L; int n = L.N, o = X.Count, c = 0; float f = r.Lv[0] < r.Lv[n - 1] ? -1 : 1, w = r.Hw * 1.3f + 3.5f; bool last = false;
            for (int i = 0; i < n; i++)
            {
                bool on = MathF.Max(MathF.Abs(L.X[i]), MathF.Abs(L.Z[i])) <= 900; if (!on) { last = false; continue; } int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1); float fx = L.X[b] - L.X[a], fz = L.Z[b] - L.Z[a], l = MathF.Max(MathF.Sqrt(fx * fx + fz * fz), 1e-6f); fx /= l; fz /= l; for (int k = 0; k <= C; k++) { float q = k / (float)C * 2 - 1; V(L.X[i] - fz * q * w, r.Lv[i], L.Z[i] + fx * q * w, fx * f, fz * f, r.Deep ? 1 : 0, MathF.Abs(q) * w - r.Hw, 0); }
                if (last) { int e = o + c * (C + 1); for (int k = 0; k < C; k++) { int u = e - (C + 1) + k; I.AddRange([u, u + 1, e + k, u + 1, e + k + 1, e + k]); } } last = true; c++;
            }
        }
        foreach (var l in W.Lakes) if (!l.Ice)
            {
                const int N = 48, R = 5; int o = X.Count; float c = MathF.Cos(l.Rot), q = MathF.Sin(l.Rot); V(l.X, l.Y, l.Z, 0, 0, 1, -20, 1); for (int j = 1; j <= R; j++) for (int i = 0; i < N; i++) { float a = i / (float)N * MathF.Tau, k = j / (float)R * 1.55f, u = MathF.Cos(a) * l.Rx * k, v = MathF.Sin(a) * l.Rz * k; V(l.X + u * c - v * q, l.Y, l.Z + u * q + v * c, 0, 0, 1, -20 + j * 4, 1); }
                for (int i = 0; i < N; i++) { int n = (i + 1) % N; I.AddRange([o, o + 1 + n, o + 1 + i]); for (int j = 0; j < R - 1; j++) { int a = o + 1 + j * N + i, b = o + 1 + j * N + n; I.AddRange([a, b, a + N, b, b + N, a + N]); } }
            }
        if (W.Sea is { } e0)
        {
            ReadOnlySpan<float> D = [-46, -20, 0, 20, 45, 90, 200, 500, 1500, 6000, 11000]; const int M = 60; int o = X.Count; for (int j = 0; j < D.Length; j++) for (int i = 0; i <= M; i++) { float t = i / (float)M * 2 - 1, a = MathF.Sign(t) * t * t * 9000, d = e0.d + D[j]; V(e0.nx * d - e0.nz * a, e0.y, e0.nz * d + e0.nx * a, -e0.nx, -e0.nz, 1, -D[j], 2); }
            for (int j = 0; j < D.Length - 1; j++) for (int i = 0; i < M; i++) { int k = o + j * (M + 1) + i; I.AddRange([k, k + 1, k + M + 1, k + 1, k + M + 2, k + M + 1]); }
        }
        if (I.Count == 0) return; _p = X.ToArray(); _a = A.ToArray(); _b = B.ToArray(); _c = K.ToArray(); _i = I.ToArray();
    }

    public void Load(Stage s)
    {
        if (_p == null) return; Globals.Init(); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = _p; a[(int)Mesh.ArrayType.TexUV] = _a; a[(int)Mesh.ArrayType.TexUV2] = _b; a[(int)Mesh.ArrayType.Color] = _c; a[(int)Mesh.ArrayType.Index] = _i; _mesh = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(_mesh, RenderingServer.PrimitiveType.Triangles, a); _p = null; _a = _b = null; _c = null; _i = null;
        var P = SkyPart.Palette(s.Land); _sh = GD.Load<Shader>("res://shaders/water.gdshader"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, -60); void U(string n, Variant v) => RenderingServer.MaterialSetParam(_mat, n, v); U("wd", V3(P.GetProperty("w"))); U("wt", V3(P.GetProperty("wt"))); U("turb", P.GetProperty("q").GetSingle()); U("ssr", s.Q.Level >= 2 ? 1f : 0f); if (s.Part<TerrainPart>() is { } t) U("ht", t.Height); s.Part<SkyPart>()?.FeedSky(_mat);
        _ins = RenderingServer.InstanceCreate2(_mesh, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins, _mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off); _dirty = true;
    }

    // 有东西落水：size 圈有多明显，1 大约是一发小炮弹
    public void Ripple(Vector3 pos, float size) { _ring[_nr] = new Vector4(pos.X, pos.Z, _t, Math.Clamp(size, .05f, 1.6f)); _nr = (_nr + 1) % Rings; _dirty = true; }
    float _t;

    public void Frame(Stage s)
    {
        if (!_ins.IsValid) return; _t = s.T; foreach (var e in s.Events) if (e.T == EvT.Splash) Ripple(Stage.G(e.P), .25f + .35f * MathF.Cbrt(MathF.Max(e.F, 0))); if (!_dirty) return; _dirty = false; RenderingServer.MaterialSetParam(_mat, "ring", _ring);
    }

    public void Unload(Stage s) { Rd.FreeRs(ref _ins); Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); _sh = null; Array.Clear(_ring); _nr = 0; }
}