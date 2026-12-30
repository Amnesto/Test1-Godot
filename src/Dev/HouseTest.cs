using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 只看房屋和工事，不开仗：dev=HouseTest map=m094 [night=1 snow=1 wet=1] [sun=高度,离第一个机位多少度]
//   views=x,y,z,看x,看y,看z;…   at=0,1.5,4   out=前缀   每到一个时刻把每个机位各拍一张，拍完退出；不给 out 就是普通预览（cam/look/shot/bench 照旧）
//   rel=1 机位的高度从地面算
//   act=时刻:动作:参数;…   动作：
//     hit:房号,面,板号[,板还剩几成,洞半径]   fall:房号,面,板号   roof:房号[,还剩几成]   raze:房号   fire:房号[,每秒烧多少]   core:房号,列号,外剩,内剩
//     fort:院子号,面,板号,剩   pill:碉堡号,还剩血   cut:x,z,半径   stake:盒子号（木栅倒）   gap:x,z,半径（矮墙、栅栏开口）   smash:房号,面（整面打烂）
//   more=map=m031 house=28+map=m058 house=1 …：拍完一套接着换下一套（加号隔开，空格分参数；没写的键沿用默认），不用重开程序，顺便查放没放干净
//   house=房号 dist=米 az=度 el=度：机位绕着这座房子摆；fort= pill= 同理
public sealed class HouseTest : IDev
{
    Main _m; Stage _s; HousePart _p; readonly List<(float t, string k, string[] a)> _act = []; readonly List<(Vector3 e, Vector3 l)> _views = []; float[] _at = []; int _ai, _vi, _hold; string _out; readonly Dictionary<int, float> _burn = []; bool _bench;

    static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public void Start(Main m) { _more = new(m.Arg("more", "").Split('+', StringSplitOptions.RemoveEmptyEntries)); foreach (var k in new[] { "dev", "q", "far", "list" }) if (m.Args.TryGetValue(k, out var v)) _keep[k] = v; Try(m); }
    Queue<string> _more; readonly Dictionary<string, string> _keep = []; void Try(Main m) { try { Open(m); } catch (Exception e) { GD.PrintErr(e); m.GetTree().Quit(1); } }
    // 收掉这一套，开下一套
    void Next()
    {
        _p.Unload(_s); _p = null; if (_more.Count == 0) { _m.GetTree().Quit(); return; } foreach (var c in _m.GetChildren()) if (c != _m.Cam) c.QueueFree(); _m.Args.Clear(); foreach (var (k, v) in _keep) _m.Args[k] = v; foreach (var q in _more.Dequeue().Split(' ', StringSplitOptions.RemoveEmptyEntries)) { int i = q.IndexOf('='); _m.Args[q[..i]] = q[(i + 1)..]; }
        _act.Clear(); _views.Clear(); _burn.Clear(); _ai = _vi = _hold = 0; Try(_m); GC.Collect(); GD.Print($"显存 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB");
    }
    void Open(Main m)
    {
        _m = m; var s = _s = new Stage { Root = m, Scenario = m.GetWorld3D().Scenario, Cam = m.Cam }; m.Cam.Fov = m.Num("fov", 40); s.Q.Level = (int)m.Num("q", 2); s.Q.Far = m.Num("far", 1); var file = System.IO.Path.Combine(Paths.Data, "land", m.Arg("map", "m094") + ".land"); s.Setup = new BattleSetup { MapFile = file }; s.Land = LandData.Load(file); s.Ground = new LandState(s.Land); s.Wind = new Vector3(2.2f, 0, .8f); s.Night = m.Num("night", 0); s.Snow = m.Num("snow", 0); s.Rain = m.Num("wet", 0);
        Views(); var sd = m.Arg("sun", "37,45").Split(',').Select(N).ToArray(); float el = Mathf.DegToRad(sd[0]), az = Mathf.DegToRad(sd[1]) + (_views.Count > 0 ? MathF.Atan2(_views[0].e.X - _views[0].l.X, _views[0].e.Z - _views[0].l.Z) : 0); s.Sun = new Vector3(MathF.Cos(el) * MathF.Sin(az), MathF.Sin(el), MathF.Cos(el) * MathF.Cos(az)); float day = 1 - s.Night * .97f;
        m.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-s.Sun), LightEnergy = 2.3f * day, LightColor = new Color(1, .94f, .84f), ShadowEnabled = true, DirectionalShadowMaxDistance = s.Q.ShadowFar, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, LightAngularDistance = .5f }); RenderingServer.DirectionalShadowAtlasSetSize(s.Q.ShadowSize, true);
        m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, BackgroundEnergyMultiplier = day, Sky = new Godot.Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color(.25f, .42f, .68f), SkyHorizonColor = new Color(.66f, .72f, .78f), GroundBottomColor = new Color(.22f, .20f, .16f), GroundHorizonColor = new Color(.60f, .62f, .60f) } }, TonemapMode = Godot.Environment.ToneMapper.Agx, SsaoEnabled = s.Q.Ssao, AmbientLightSource = Godot.Environment.AmbientSource.Sky } });
        if (m.Args.ContainsKey("off")) { var P = _views.Count > 0 ? _views[0] : default; Soil(P.l); m.Cam.LookAtFromPosition(P.e, P.l); return; } // off=1 不装房屋，只量空场景的底数
        var sw = System.Diagnostics.Stopwatch.StartNew(); var hp = new HousePart(); s.Add(hp); hp.Prepare(s); long a = sw.ElapsedMilliseconds; hp.Load(s); _p = hp; GD.Print($"读取 {a} ms，上屏 {sw.ElapsedMilliseconds - a} ms，{_p.Info}");
        foreach (var q in m.Arg("act", "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var b = q.Split(':'); _act.Add((N(b[0]), b[1], b.Length > 2 ? b[2].Split(',') : [])); } _act.Sort((x, y) => x.t.CompareTo(y.t)); _at = m.Arg("at", "0").Split(',').Select(N).ToArray(); _out = m.Arg("out", null); _bench = m.Args.ContainsKey("bench");
        var L = _views.Count > 0 ? _views[0].l : m.Args.TryGetValue("look", out var lk) ? Main.Vec(lk) : Vector3.Zero; Soil(L); if (_views.Count > 0) m.Cam.LookAtFromPosition(_views[0].e, _views[0].l);
        if (m.Args.ContainsKey("list")) { foreach (var h in s.Land.Houses) GD.Print($"{h.I} {h.St} {h.K} {h.Wk} {h.X:F0},{h.Z:F0} {h.W:F1}x{h.D:F1}x{h.H:F1} 墙{h.Mat.K}{h.Mat.T:F2} {(h.Cored ? "厚墙 " : "")}{(h.Rooms != null ? "有屋内" : "")}{(h.Ruined ? " 废墟" : "")}"); foreach (var f in s.Land.Forts) GD.Print($"院子 {f.I} {f.K} {f.Name} {f.X:F0},{f.Z:F0} {f.W:F0}x{f.D:F0} {f.Mat}{f.T:F2}"); foreach (var p in s.Land.Pills) GD.Print($"碉堡 {p.X:F0},{p.Z:F0} {p.W:F1}x{p.D:F1}x{p.H:F1}"); GD.Print("件 " + _p.Kinds); foreach (var q in s.Land.Low.Take(4)) GD.Print($"矮墙 {q.K} {q.L.X[0]:F0},{q.L.Z[0]:F0} → {q.L.X[^1]:F0},{q.L.Z[^1]:F0} 高{q.H}"); foreach (var q in s.Land.Boxes.Where(b => b.Thin).Take(4)) GD.Print($"薄盒子 {q.Id} {q.X:F1},{q.Z:F1} {q.W}x{q.D}x{q.H}"); foreach (var w in s.Land.WireSegs.Take(3)) GD.Print($"网 {w.X:F0},{w.Z:F0}"); GD.Print($"战壕 {s.Land.Trenches.Length} 铁丝网 {s.Land.WireSegs.Length} 沙袋 {s.Land.Bags.Length}"); }
    }

    void Views()
    {
        if (_m.Args.TryGetValue("views", out var v)) foreach (var q in v.Split(';')) { var f = q.Split(',').Select(N).ToArray(); float a = 0, b = 0; if (_m.Args.ContainsKey("rel")) { a = _s.Ground.Bare(f[0], f[2]); b = _s.Ground.Bare(f[3], f[5]); } _views.Add((new Vector3(f[0], f[1] + a, f[2]), new Vector3(f[3], f[4] + b, f[5]))); }
        void Around(Vector3 c, float a0, float r) { float d = _m.Num("dist", r * 2.6f + 8), el = Mathf.DegToRad(_m.Num("el", 14)); foreach (var az in _m.Arg("az", "28").Split(',').Select(N)) { float a = a0 + Mathf.DegToRad(az); var e = c + new Vector3(MathF.Sin(a) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(a) * MathF.Cos(el)) * d; e.Y = MathF.Max(e.Y, _s.Ground.Y(e.X, e.Z) + 1.6f); _views.Add((e, c)); } }
        if (_m.Args.TryGetValue("house", out v) && int.Parse(v) is var hi && hi >= _s.Land.Houses.Count()) { GD.Print($"{_m.Arg("map", "")} 只有 {_s.Land.Houses.Count()} 座房，改拍全图"); _views.Add((new Vector3(0, _s.Ground.Y(0, 120) + 45, 120), new Vector3(0, _s.Ground.Y(0, 0), 0))); } else if (v != null) { var h = _s.Land.Houses[int.Parse(v)]; Around(new Vector3(h.X, _s.Ground.Y(h.X, h.Z) + h.H * _m.Num("ly", .6f), h.Z), h.A, MathF.Max(h.W, h.D) / 2); }
        if (_m.Args.TryGetValue("fort", out v)) { var f = _s.Land.Forts[int.Parse(v)]; Around(new Vector3(f.X, _s.Ground.Y(f.X, f.Z) + 2, f.Z), 0, MathF.Max(f.W, f.D) / 2); }
        if (_m.Args.TryGetValue("pill", out v)) { var f = _s.Land.Pills[int.Parse(v)]; Around(new Vector3(f.X, _s.Ground.Y(f.X, f.Z) + 1, f.Z), f.A, 5); }
    }

    // 地面：四米一格铺满，镜头看的那一片换成半米一格（壕沟、弹坑看得出来）
    void Soil(Vector3 c)
    {
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1, MetallicSpecular = .2f }; var g = _s.Ground; float R = _m.Num("fine", _s.Land.Ww ? 90 : 45), x0 = MathF.Round(c.X / 4) * 4 - R, z0 = MathF.Round(c.Z / 4) * 4 - R;
        void Grid(float ax, float az, float st, int n, bool hole) => Mesh(ax, az, st, n, hole);
        void Mesh(float ax, float az, float st, int n, bool hole)
        {
            var P = new Vector3[n * n]; var Nn = new Vector3[n * n]; var C = new Color[n * n]; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { float x = ax + i * st, z = az + j * st; int k = j * n + i; P[k] = new Vector3(x, g.Bare(x, z) + g.Dt(x, z), z); float e = st; Nn[k] = new Vector3(g.Bare(x - e, z) + g.Dt(x - e, z) - g.Bare(x + e, z) - g.Dt(x + e, z), 2 * e, g.Bare(x, z - e) + g.Dt(x, z - e) - g.Bare(x, z + e) - g.Dt(x, z + e)).Normalized(); float q = .5f + .5f * MathF.Sin(x * .31f + MathF.Sin(z * .23f) * 2) * MathF.Sin(z * .27f + x * .05f); bool dug = _s.Land.Ww || g.At(x, z) is 3 or 5; C[k] = dug ? new Color(.155f, .118f, .078f) * (.8f + .4f * q) : new Color(.125f, .15f, .062f) * (.8f + .4f * q); C[k].A = 1; } });
            var I = new List<int>(); for (int j = 0; j + 1 < n; j++) for (int i = 0; i + 1 < n; i++) { float x = ax + (i + .5f) * st, z = az + (j + .5f) * st; if (hole && x > x0 && x < x0 + 2 * R && z > z0 && z < z0 + 2 * R) continue; int k = j * n + i; I.AddRange([k, k + 1, k + n, k + 1, k + n + 1, k + n]); }
            var A = new Godot.Collections.Array(); A.Resize((int)Godot.Mesh.ArrayType.Max); A[(int)Godot.Mesh.ArrayType.Vertex] = P; A[(int)Godot.Mesh.ArrayType.Normal] = Nn; A[(int)Godot.Mesh.ArrayType.Color] = C; A[(int)Godot.Mesh.ArrayType.Index] = I.ToArray(); var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, A); _m.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mat });
        }
        Grid(-720, -720, 4, 361, true); Grid(x0, z0, .5f, (int)(R * 4) + 1, false);
    }

    public void Frame(double dt)
    {
        var s = _s; if (_p == null) return; s.Events.Clear(); bool shoot = _out != null; float step = shoot ? 1 / 60f : (float)Math.Min(dt, .1); if (_hold > 0) step = 0; s.Dt = step; s.T += step; s.Real += dt; s.Eye = s.Cam.GlobalPosition; s.Fovk = MathF.Tan(Mathf.DegToRad(20)) / MathF.Tan(Mathf.DegToRad(s.Cam.Fov) / 2);
        while (_act.Count > 0 && _act[0].t <= s.T) { var a = _act[0]; _act.RemoveAt(0); Act(a.k, a.a); } foreach (var (h, v) in _burn) { var u = s.Ground.Hurt(h); if (u.Fire < 1.9f) { u.Fire = MathF.Min(1.9f, u.Fire + v * step); if (u.Fire >= 1) u.RoofGone = true; } }
        _p.Frame(s); if (!shoot) return;
        // 拍照：停住时间，换机位，等几帧让切割、阴影到位
        if (_hold == 0) { if (_ai < _at.Length && s.T >= _at[_ai] && _p.Idle) { _hold = 1; _vi = 0; Look(); } return; }
        if (++_hold < 7) return; _m.GetViewport().GetTexture().GetImage().SavePng($"{_out}{_ai}{(char)('a' + _vi)}.png"); _hold = 1; if (++_vi < Math.Max(1, _views.Count)) { Look(); return; } _hold = 0; if (++_ai >= _at.Length) { GD.Print($"{_m.Arg("map", "")} {_p.Info}"); Next(); }
    }
    void Look() { if (_views.Count > 0) _m.Cam.LookAtFromPosition(_views[_vi].e, _views[_vi].l); }

    void Act(string k, string[] a)
    {
        var g = _s.Ground; int I(int i) => int.Parse(a[i]); float Q(int i, float d) => i < a.Length ? N(a[i]) : d; void E(Ev e) { e.Time = _s.T; _s.Events.Add(e); }
        static System.Numerics.Vector3 Out(House h, int s) { float lx = s == 1 ? 1 : s == 3 ? -1 : 0, lz = s == 0 ? 1 : s == 2 ? -1 : 0; return new(h.C * lx + h.S * lz, 0, -h.S * lx + h.C * lz); }
        System.Numerics.Vector3 At(House h, int s, float u, float y) { float lx = s == 0 || s == 2 ? u : s == 1 ? h.W / 2 : -h.W / 2, lz = s == 1 || s == 3 ? u : s == 0 ? h.D / 2 : -h.D / 2; h.World(lx, lz, out float x, out float z); return new(x, _s.Land.Bare(h.X, h.Z) + y, z); }
        if (k is "hit" or "fall" or "smash" or "breach")
        {
            var u = g.Hurt(I(0)); var h = u.H; int s = I(1); var K = u.K[s]; if (k == "smash") { for (int i = 0; i < K.Length; i++) { K[i] = 0; E(new Ev { T = EvT.PanelFall, A = h.I, B = s, C = i, V = Out(h, s) }); } return; }
            int c = Math.Min(I(2), K.Length - 1); float L = HouseHurt.Len(h, s), uc = ((c + .5f) / K.Length - .5f) * L; if (k == "fall") { K[c] = 0; E(new Ev { T = EvT.PanelFall, A = h.I, B = s, C = c, P = At(h, s, uc, 1.4f), V = Out(h, s) }); return; }
            float left = Q(3, .4f), r = Q(4, .45f), y = Q(5, 1.6f); K[c] = left; var p = At(h, s, uc, y); float lx = s == 0 || s == 2 ? uc : s == 1 ? h.W / 2 : -h.W / 2, lz = s == 1 || s == 3 ? uc : s == 0 ? h.D / 2 : -h.D / 2; if (r > 0) u.Holes.Add(new(lx, y, lz, r)); E(new Ev { T = EvT.WallHit, A = h.I, B = s, C = c, P = p, V = -Out(h, s) * 400, F = r, G = left }); if (left <= 0) E(new Ev { T = EvT.PanelFall, A = h.I, B = s, C = c, P = p, V = Out(h, s) });
        }
        else if (k == "roof") { var u = g.Hurt(I(0)); u.Roof = Q(1, 0); u.RoofGone = u.Roof <= 0; if (u.RoofGone) E(new Ev { T = EvT.RoofFall, A = I(0) }); }
        else if (k == "raze") { var u = g.Hurt(I(0)); u.Razed = u.RoofGone = true; u.Roof = 0; u.T0 = _s.T; foreach (var q in u.K) Array.Fill(q, 0); E(new Ev { T = EvT.Raze, A = I(0), V = new(1, 0, 0) }); }
        else if (k == "fire") { g.Hurt(I(0)).Fire = MathF.Max(.02f, g.Hurt(I(0)).Fire); _burn[I(0)] = Q(1, .02f); E(new Ev { T = EvT.Ignite, A = I(0), F = .02f }); }
        else if (k == "core") { var u = g.Hurt(I(0)); int c = I(1); u.A[c] = Q(2, .5f); u.B[c] = Q(3, 1); E(new Ev { T = EvT.Core, A = I(0), B = 0, C = c, G = u.A[c] }); E(new Ev { T = EvT.Core, A = I(0), B = 1, C = c, G = u.B[c] }); }
        else if (k == "fort") { var u = g.HurtF(I(0)); int s = I(1); var K = u.K[s]; int c = Math.Min(I(2), K.Length - 1); K[c] = Q(3, 0); E(new Ev { T = EvT.FortWall, A = I(0), B = s, C = c, G = K[c] }); }
        else if (k == "fortruin") { g.HurtF(I(0)).Ruin = Q(1, 1); g.HurtF(I(0)).Core = 0; }
        else if (k == "pill") { g.PillHp[I(0)] = Q(1, 0); E(new Ev { T = EvT.PillHit, A = I(0), G = Q(1, 0) }); }
        else if (k == "cut") { g.Cuts.Add((Q(0, 0), Q(1, 0), Q(2, 1))); E(new Ev { T = EvT.WireCut, P = new(Q(0, 0), 0, Q(1, 0)), F = Q(2, 1) }); }
        else if (k == "stake") { var b = _s.Land.Boxes[I(0)]; E(new Ev { T = EvT.WallCut, A = I(0), P = new(b.X, b.Y + 1, b.Z), V = new(b.S, 0, b.C), G = 0 }); }
        else if (k == "gap") E(new Ev { T = EvT.WallCut, A = -1, P = new(Q(0, 0), g.Bare(Q(0, 0), Q(1, 0)), Q(1, 0)), V = new(0, 0, 1), F = Q(2, 1.5f) });
        else throw new Exception("没有这个动作 " + k);
    }
}
