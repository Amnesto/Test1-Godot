using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Era.View;

// 天边的山：离战场五到十公里的一圈山脊，墨西哥是两座雪顶火山。形状照抄网页版 gfx.js 的 hills、volcano
public sealed partial class TerrainPart
{
    readonly record struct Ridge(float H, Vector3 A, Vector3 B, float Fog);
    static readonly Dictionary<string, Ridge> Ridges = new() { ["veld"] = new(260, new(.135f, .105f, .055f), new(.085f, .075f, .042f), .42f), ["dry"] = new(330, new(.24f, .185f, .115f), new(.16f, .12f, .075f), .5f), ["steppe"] = new(520, new(.15f, .135f, .075f), new(.10f, .105f, .085f), .5f), ["ea"] = new(620, new(.045f, .070f, .035f), new(.075f, .085f, .070f), .52f), ["med"] = new(430, new(.115f, .115f, .060f), new(.235f, .215f, .170f), .5f), ["low"] = new(110, new(.070f, .088f, .034f), new(.10f, .105f, .055f), .62f), ["alp"] = new(1500, new(.115f, .100f, .060f), new(.20f, .18f, .155f), .45f) };
    static float Fr(float x) => x - MathF.Floor(x);

    void Hills(Stage s)
    {
        if (!_pal.TryGetProperty("bd", out var e) || e.ValueKind != JsonValueKind.String) return; var bd = e.GetString(); bool mx = bd == "mx"; Ridge q = default; if (!mx && !Ridges.TryGetValue(bd, out q)) return; var P = new List<Vector3>(); var I = new List<int>(); if (mx) Volcano(P, I); else Ring(bd, q.H, P, I);
        var p = P.ToArray(); var n = new Vector3[p.Length]; for (int i = 0; i < I.Count; i += 3) { var c = (p[I[i + 1]] - p[I[i]]).Cross(p[I[i + 2]] - p[I[i]]); if (c.Y < 0) c = -c; n[I[i]] += c; n[I[i + 1]] += c; n[I[i + 2]] += c; } for (int i = 0; i < n.Length; i++) n[i] = n[i].Normalized();
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Index] = I.ToArray(); var sh = GD.Load<Shader>("res://shaders/ground_hills.gdshader"); _sh.Add(sh); var m = Keep(RenderingServer.MaterialCreate()); RenderingServer.MaterialSetShader(m, sh.GetRid()); s.Part<SkyPart>()?.FeedSky(m); RenderingServer.MaterialSetParam(m, "ca", q.A); RenderingServer.MaterialSetParam(m, "cb", q.B); RenderingServer.MaterialSetParam(m, "k", new Vector4(q.Fog, mx ? 1 : 0, Num(_pal, "sn", 0), bd is "alp" ? 2 : bd is "ea" or "low" or "med" ? 1 : 0));
        var g = Keep(RenderingServer.MeshCreate()); RenderingServer.MeshAddSurfaceFromArrays(g, RenderingServer.PrimitiveType.Triangles, a); RenderingServer.MeshSurfaceSetMaterial(g, 0, m); var r = RenderingServer.InstanceCreate2(g, s.Scenario); _rs.Insert(0, r); RenderingServer.InstanceGeometrySetCastShadowsSetting(r, RenderingServer.ShadowCastingSetting.Off);
    }

    static void Ring(string kind, float H, List<Vector3> P, List<int> I)
    {
        const int A = 540; int B = kind == "alp" ? 96 : 34; /* 高山的脊线格子粗了会成锯齿 */ bool ve = kind == "veld"; float seed = kind.Length * 7.3f; float h1(float n) => Fr(MathF.Sin(n * 91.7f + seed) * 43758.5f); float ns(float x, float s) { float i = MathF.Floor(x), f = x - i, u = f * f * (3 - 2 * f); float m(float q) => h1(((q % s) + s) % s + s * 3.1f); return m(i) * (1 - u) + m(i + 1) * u; }
        ReadOnlySpan<float> fr = [7, .55f, 0, 19, .28f, .21f, 53, .12f, .43f, 131, .05f, .6f, 293, .025f, .3f]; for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++)
        {
            float a = (float)i / A, t = (float)j / B, an = a * MathF.Tau, y = 0; for (int k = 0; k < fr.Length; k += 3) y += ns(a * fr[k] + fr[k + 2] * 9 + t * fr[k] * .12f, fr[k]) * fr[k + 1]; y = MathF.Max(0, (y - .30f) / .7f); if (ve) y = MathF.Min(y * 2.3f, .62f + .06f * ns(a * 90, 90)); else y *= .55f + .45f * ns(a * 3, 3);
            float r = 5200 + t * 5200, z = (t - .5f - .22f * (ns(a * 11 + 4, 11) - .5f)) * (ve ? 4.4f : 3.4f), e = MathF.Exp(-z * z); P.Add(new Vector3(MathF.Sin(an) * r, H * 2.6f * y * (ve ? MathF.Min(1, e * 1.7f) : e) - 50, -MathF.Cos(an) * r));
        }
        for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int k = j * (A + 1) + i; I.AddRange([k, k + 1, k + A + 1, k + 1, k + A + 2, k + A + 1]); } if (!ve) return;
        int o = P.Count; const int nx = 60, nz = 16; for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) // 北面那座像卧狮的是伊散德尔瓦纳
            { float u = (float)i / nx, v = (float)j / nz * 2 - 1, pr = u < .05f ? u / .05f * .35f : u < .16f ? .35f + (u - .05f) / .11f * .62f : u < .40f ? .97f - .05f * MathF.Sin(u * 40) : u < .50f ? .92f - (u - .40f) / .10f * .38f : u < .80f ? .54f - .06f * MathF.Sin(u * 23) : .48f * (1 - (u - .80f) / .20f), w = 1 - MathF.Pow(MathF.Abs(v), 2.6f); P.Add(new Vector3(-1500 + u * 1500, -40 + 330 * MathF.Max(0, pr) * (w < .25f ? w * 1.2f : .3f + .7f * MathF.Min(1, (w - .25f) * 3)), -3300 + v * 330 + u * 160)); }
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int k = o + j * (nx + 1) + i; I.AddRange([k, k + nx + 1, k + 1, k + 1, k + nx + 1, k + nx + 2]); }
    }

    static void Volcano(List<Vector3> P, List<int> I)
    {
        foreach (var (cx, cz, R, H, sk) in new[] { (-3600f, -8600f, 3300f, 1750f, false), (-900f, -9300f, 3900f, 1420f, true) })
        {
            int o = P.Count; const int A = 120, B = 40; for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float t = (float)j / B, a = (float)i / A * MathF.Tau, rg = MathF.Sin(a * 7 + cx) * .5f + MathF.Sin(a * 13 + t * 4) * .3f + MathF.Sin(a * 23 + t * 9 + cz) * .2f, r = R * (t * (1 + .10f * rg * t) + (j > 0 ? .03f : 0)), g = (r * MathF.Cos(a) / R - .28f) * 6, y = H * MathF.Pow(1 - t, 1.75f) * (1 + .05f * rg * (t < .1f ? 0 : 1)) + (sk ? H * .16f * MathF.Exp(-g * g) * (1 - t) : 0) - 60; P.Add(new Vector3(cx + MathF.Cos(a) * r, y, cz + MathF.Sin(a) * r)); }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int k = o + j * (A + 1) + i; I.AddRange([k, k + 1, k + A + 1, k + 1, k + A + 2, k + A + 1]); }
        }
    }
}