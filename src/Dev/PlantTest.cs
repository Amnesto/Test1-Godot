using System;
using System.Collections.Generic;
using System.Reflection;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 只看草木：dev=PlantTest map=m021 cam=.. look=.. q=2 [walk=1 人马踩草] [fell=1 炮轰倒树] [fire=1 起火] [spin=米每秒 镜头平移] [stat]
public sealed class PlantTest : IDev
{
    Main _m; Stage _s; double _t; PlantPart _p; Rid _gm, _gi; ShaderMaterial _gs; Queue<Ev> _late; int _n; bool _fell, _fire; Vector3 _c0, _look;

    public void Start(Main m)
    {
        _m = m; m.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-new Vector3(-.55f, .60f, .50f)), LightEnergy = .923f * 3.05f, LightColor = new Color(1, 2.78f / 3.05f, 2.35f / 3.05f).LinearToSrgb(), LightSpecular = .345f, ShadowEnabled = true, DirectionalShadowMaxDistance = 520, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowSplit1 = .05f, DirectionalShadowSplit2 = .15f, DirectionalShadowSplit3 = .42f, LightAngularDistance = 0 });
        RenderingServer.DirectionalShadowAtlasSetSize(4096, false); m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.545f, .61f, .69f).LinearToSrgb(), TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.26f, TonemapAgxWhite = 16.29f, TonemapAgxContrast = 1.36f, SsaoEnabled = !m.Args.ContainsKey("nossao"), SsaoRadius = 1.5f, SsaoIntensity = 2.7f, SsaoLightAffect = .4f, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.5f, .55f, .62f), AdjustmentEnabled = true, AdjustmentSaturation = 1.16f } });
        var o = new Skirmish.Options { Map = Skirmish.Map(m.Arg("map", "m021")) }; foreach (var x in m.Arg("side", "fr:nap,gb:nap").Split(',')) { var p = x.Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1] }); }
        var sw = System.Diagnostics.Stopwatch.StartNew(); var h = new SimHost(new Battle(Skirmish.Build(o))) { Paused = true }; _s = new Stage { Root = m, Scenario = m.GetWorld3D().Scenario, Cam = m.Cam, Shot = m.Args.ContainsKey("shot"), SeeAll = true }; _s.Q.Level = (int)m.Num("q", 2); _s.Add(_p = new PlantPart()); _s.Open(h); long t0 = sw.ElapsedMilliseconds; _s.Prepare(); long t1 = sw.ElapsedMilliseconds; _s.LoadAll(); GD.Print($"植物：读取 {t1 - t0} ms，上传 {sw.ElapsedMilliseconds - t1} ms");
        _late = (Queue<Ev>)typeof(Stage).GetField("_late", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_s); Ground(); m.Stage = _s; if (m.Args.ContainsKey("lod")) _p.ForceLod = (int)m.Num("lod", 0); _c0 = m.Cam.Position; _look = -m.Cam.Basis.Z;
        for (int i = 0; i < _s.A.X.Length; i++) { _s.A.X[i] = _s.B.X[i] = 5000; _s.A.Alive[i] = _s.B.Alive[i] = 0; } if (_s.A.X.Length < 1000 && m.Args.ContainsKey("walk")) GD.Print("人太少");
        if (m.Args.ContainsKey("crop")) // 找一块种着这种庄稼的地（种类号见 CropMesh.Get），镜头放到地边上往里看；cam 是相对位置
        {
            int k = (int)m.Num("crop", 11), S = Soil.S; var a = Gpu.D.TextureGetData(_p.Ground.T, 0); const int st = 12; int bx = -1, bz = 0; float best = 1e9f; for (int z = 160; z < S - 160; z += st) for (int x = 160; x < S - 160; x += st) { if (a[z * S + x] != k) continue; int n = 0; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) if (a[(z + j * 9) * S + x + i * 9] == k) n++; float d = MathF.Abs(x - S / 2) + MathF.Abs(z - S / 2) - n * 60; if (d < best) { best = d; bx = x; bz = z; } }
            if (bx < 0) GD.Print("这张图没有这种庄稼"); else { float x = bx * 1400f / S - 700, z = bz * 1400f / S - 700; var c = Main.Vec(m.Arg("cam", "0,1.8,16")); m.Cam.LookAtFromPosition(new Vector3(x + c.X, _s.Land.Bare(x + c.X, z + c.Z) + c.Y, z + c.Z), new Vector3(x, _s.Land.Bare(x, z) + m.Num("ly", .9f), z)); GD.Print($"庄稼在 {x:F0},{z:F0}"); _c0 = m.Cam.Position; _look = -m.Cam.Basis.Z; }
        }
        if (m.Args.ContainsKey("torn")) { var q = Array.FindAll(_s.Land.Trees, x => x.Stump && MathF.Abs(x.X) < 560 && MathF.Abs(x.Z) < 560); if (q.Length == 0) GD.Print("这张图没有残桩"); else { var r = q[(int)(m.Num("torn", 0) * q.Length) % q.Length]; var c = Main.Vec(m.Arg("cam", "0,4,20")); m.Cam.LookAtFromPosition(new Vector3(r.X + c.X, _s.Land.Bare(r.X + c.X, r.Z + c.Z) + c.Y, r.Z + c.Z), new Vector3(r.X, _s.Land.Bare(r.X, r.Z) + 2, r.Z)); GD.Print($"残桩 {q.Length} 根"); } }
        if (m.Args.ContainsKey("rock")) { var R = (Era.Sim.Rock[])_s.Land.Rocks.Clone(); Array.Sort(R, (a, b) => b.R.CompareTo(a.R)); if (R.Length == 0) GD.Print("这张图没有石头"); else { var r = R[(int)m.Num("rock", 0) % R.Length]; float d = r.R * m.Num("rd", 6); m.Cam.LookAtFromPosition(new Vector3(r.X - d * .6f, _s.Land.Bare(r.X - d * .6f, r.Z + d) + 1.2f + r.R, r.Z + d), new Vector3(r.X, _s.Land.Bare(r.X, r.Z) + r.R * .4f, r.Z)); GD.Print($"石头 {R.Length} 块，这块半径 {r.R:F2}"); int q = (int)((r.Z + 700) / 1400 * Soil.S) * Soil.S + (int)((r.X + 700) / 1400 * Soil.S); var M = Gpu.D.TextureGetData(_p.Ground.M, 0); var T = Gpu.D.TextureGetData(_p.Ground.T, 0); GD.Print($"草地：高 {M[q * 4] / 255f * 1.8f:F2} 土 {M[q * 4 + 1] / 255f:F2} 石板 {M[q * 4 + 2] / 255f:F2} 垄 {M[q * 4 + 3]} 种类 {T[q]}"); } }
        if (m.Args.ContainsKey("above")) { var c = m.Cam.Position; float y = _s.Land.Bare(c.X, c.Z); var l = Main.Vec(m.Arg("look", "0,0,0")); m.Cam.LookAtFromPosition(new Vector3(c.X, y + c.Y, c.Z), new Vector3(l.X, _s.Land.Bare(l.X, l.Z) + l.Y, l.Z)); _c0 = m.Cam.Position; _look = -m.Cam.Basis.Z; }
    }

    void Ground()
    {
        const int N = LandData.HN; var D = _s.Land; var P = new Vector3[N * N]; var Q = new Vector3[N * N]; var A = LandData.Axis; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int k = j * N + i; P[k] = new(A[i], D.Hgt[k], A[j]); int i0 = Math.Max(0, i - 1), i1 = Math.Min(N - 1, i + 1), j0 = Math.Max(0, j - 1), j1 = Math.Min(N - 1, j + 1); Q[k] = new Vector3(-(D.Hgt[j * N + i1] - D.Hgt[j * N + i0]) / (A[i1] - A[i0]), 1, -(D.Hgt[j1 * N + i] - D.Hgt[j0 * N + i]) / (A[j1] - A[j0])).Normalized(); }
        var I = new int[(N - 1) * (N - 1) * 6]; int o = 0; for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++) { int a = j * N + i; I[o++] = a; I[o++] = a + 1; I[o++] = a + N; I[o++] = a + 1; I[o++] = a + N + 1; I[o++] = a + N; }
        var q = new Godot.Collections.Array(); q.Resize((int)Mesh.ArrayType.Max); q[(int)Mesh.ArrayType.Vertex] = P; q[(int)Mesh.ArrayType.Normal] = Q; q[(int)Mesh.ArrayType.Index] = I; _gm = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(_gm, RenderingServer.PrimitiveType.Triangles, q); _gi = RenderingServer.InstanceCreate2(_gm, _s.Scenario);
        var g = Trees.Pal(_s).GetProperty("g"); var c = (g[0], g[1]); _gs = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial;\n" + Species.Env + @"
#ifdef ENVG
#include ""res://shaders/globals.gdshaderinc""
#else
#include ""res://shaders/tree_env.gdshaderinc""
#endif
uniform vec3 g; uniform sampler2D gc : filter_linear; uniform bool has; uniform sampler2D det : source_color, repeat_enable, filter_linear_mipmap_anisotropic; uniform vec3 mean; varying vec3 w; varying vec3 n;
void vertex() { w = VERTEX; n = NORMAL; }
void fragment() { vec3 al = g; if (has && max(abs(w.x), abs(w.z)) < 700.) { al = texture(gc, (w.xz + 700.) / 1400.).rgb; al *= al; } vec3 d = texture(det, w.xz / 2.4).rgb / mean; al = mix(vec3(dot(al, vec3(.333))), al, 1.10) * .84 * clamp(d, .3, 2.) * (.80 + .40 * texture(g_noise, w.xz / 37.).r); FOG = g_haze(w, CAMERA_POSITION_WORLD, al); ALBEDO = al; ROUGHNESS = .95; SPECULAR = .1; IRRADIANCE = vec4(g_amb(normalize(n)), 1.); }
void light() { float s = ATTENUATION; if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(w.xz); DIFFUSE_LIGHT += LIGHT_COLOR / PI * s * max(dot(NORMAL, LIGHT), 0.); }" } }; _gs.SetShaderParameter("g", new Vector3(c.Item1[0].GetSingle() + c.Item2[0].GetSingle(), c.Item1[1].GetSingle() + c.Item2[1].GetSingle(), c.Item1[2].GetSingle() + c.Item2[2].GetSingle()) / 2); _gs.SetShaderParameter("det", Assets.Tex("tex/ground/stony_c.webp")); _gs.SetShaderParameter("mean", new Vector3(.1927f, .1638f, .1321f));
        RenderingServer.MaterialSetParam(_gs.GetRid(), "gc", _p.Ground.TexC); _gs.SetShaderParameter("has", true); RenderingServer.InstanceGeometrySetMaterialOverride(_gi, _gs.GetRid());
    }

    public void Frame(double dt)
    {
        _t += Math.Min(dt, .1); _n++; var s = _s; s.A.T = s.B.T = (float)_t; float t = (float)_t;
        if (_m.Args.ContainsKey("spin")) _m.Cam.Position = _c0 + new Vector3(_look.X, 0, _look.Z).Normalized() * (float)_t * _m.Num("spin", 60);
        if (_m.Args.ContainsKey("walk")) { var c = Main.Vec(_m.Arg("at", _m.Arg("look", "0,0,0"))); int n = Math.Min(400, s.A.X.Length); for (int i = 0; i < n; i++) { float x = c.X + (i % 20 - 10) * 1.1f, z = c.Z + 14 - (i / 20) * 1.4f - t * 1.6f; s.A.X[i] = s.B.X[i] = x; s.A.Z[i] = s.B.Z[i] = z; s.A.Alive[i] = s.B.Alive[i] = 1; } }
        if (_m.Args.ContainsKey("fell") && !_fell && _n == 12) { _fell = true; var c = Main.Vec(_m.Arg("at", _m.Arg("look", "0,0,0"))); var T = s.Land.Trunk; var q = new List<(float d, int i)>(); for (int i = 0; i < T.Length / 3; i++) q.Add(((T[i * 3] - c.X) * (T[i * 3] - c.X) + (T[i * 3 + 1] - c.Z) * (T[i * 3 + 1] - c.Z), i)); q.Sort(); int k = 0; foreach (var (d, i) in q) { if (k == 12) break; k++; _late.Enqueue(new Ev { T = EvT.TreeFall, Time = t + k * .15f, A = i, P = new(T[i * 3], 0, T[i * 3 + 1]), V = new(T[i * 3] - c.X, 0, T[i * 3 + 1] - c.Z) }); } if (k > 0) { c = new(T[q[0].i * 3], 0, T[q[0].i * 3 + 1]); GD.Print($"最近的树在 {c.X:F0},{c.Z:F0}"); if (_m.Args.ContainsKey("near")) { var p = Main.Vec(_m.Arg("near", "0,5,25")); _m.Cam.LookAtFromPosition(new Vector3(c.X + p.X, s.Land.Bare(c.X + p.X, c.Z + p.Z) + p.Y, c.Z + p.Z), new Vector3(c.X, s.Land.Bare(c.X, c.Z) + 2, c.Z)); } } _late.Enqueue(new Ev { T = EvT.Crater, Time = t + 3, P = new(c.X, s.Land.Bare(c.X, c.Z), c.Z), F = 3.5f, G = 1.2f }); GD.Print("倒树 " + k); }
        if (_m.Args.ContainsKey("fire") && !_fire && _n == 12) { _fire = true; var c = Main.Vec(_m.Arg("at", _m.Arg("look", "0,0,0"))); _late.Enqueue(new Ev { T = EvT.Ignite, Time = t, A = -1, P = new(c.X, s.Land.Bare(c.X, c.Z), c.Z), F = 4 }); }
        if (_m.Args.ContainsKey("stat") && _n == 40) GD.Print(_p.Stat());
    }
}
