using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;
using NV = System.Numerics.Vector3;

namespace Era.Dev;

// 看特效、听声音用的剧本：dev=FxTest scene=muskets|battery|mg|barrage|tanks|village|arrows|air|march|drive|all t0=20 map=m000 cam= look= hour= sky= shot=
// 剧本作为一个 ISystem 挂在真的 Battle 里跑，事件、弹丸、快照走的都是正式的路。
// 地面、房屋、兵只在对应部件还没写好（parts= 里没有它们）时用简单的形体代替
public sealed class FxTest : IDev
{
    Main _m; Stage _s; Troops _t; readonly List<(KindView v, Unit u)> _k = []; Script _sc; MultiMeshInstance3D _box;

    public void Start(Main m)
    {
        _m = m; Script.Fake(); var scene = m.Arg("scene", "muskets"); var set = new BattleSetup { MapFile = Skirmish.Map(m.Arg("map", scene switch { "one" or "mg" or "barrage" or "tanks" or "air" or "drive" => "m095", _ => "m000" })).Path, Sky = Enum.Parse<Era.Sim.Sky>(m.Arg("sky", "Clear"), true), Hour = m.Num("hour", 12), Seed = 5 }; set.Night = set.Hour < 5.5f || set.Hour > 19.5f;
        bool old = scene is "muskets" or "battery" or "village" or "all" or "arrows" or "march"; string e0 = scene == "arrows" ? "ro" : old ? "fr" : "wb", e1 = scene == "arrows" ? "ro" : old ? "gb" : "wd"; for (int f = 0; f < 2; f++) { var q = new FactionSetup { Nation = f == 0 ? e0 : e1, Era = GameDb.Get.Nat[f == 0 ? e0 : e1].Eras[0], Name = "", HomeZ = f == 0 ? 600 : -600, R = f == 0 ? .2f : .9f, G = .3f, B = f == 0 ? .9f : .2f }; set.Factions.Add(q); }
        Script.Cast(scene, set, m); Battle.Mods.Add(b => _sc = new Script(b, scene, m)); var bt = new Battle(set); Battle.Mods.RemoveAt(Battle.Mods.Count - 1); if (m.Args.ContainsKey("where")) foreach (var o in bt.L.D.Houses.OrderBy(q => M0.Hyp(q.X, q.Z)).Take(12)) GD.Print($"房 {o.X:0},{o.Z:0} 地面 {o.By:0.0} {o.W:0.0}x{o.D:0.0}x{o.H:0.0} {o.K} {o.St} {o.Mat?.K}"); float warm = m.Num("t0", 20); var pre = new List<Ev>(); while (bt.T < warm - 12) { bt.Step(); pre.AddRange(bt.Events); bt.Events.Clear(); }
        var h = new SimHost(bt); m.Stage = _s = m.MakeStage(); _s.Shot = m.Args.ContainsKey("shot"); _s.SeeAll = !m.Args.ContainsKey("fog"); _s.Q.Level = (int)m.Num("q", 2); _s.Open(h); foreach (var e in pre) _s.Ground.Apply(e); Mirror(pre); _s.Prepare(); _s.LoadAll(); _until = warm; if (m.Args.ContainsKey("looks")) for (int i = 0; i < PhysDb.Get.Ammo.Length; i += 10) GD.Print(string.Join("  ", Enumerable.Range(i, Math.Min(10, PhysDb.Get.Ammo.Length - i)).Select(_s.Part<FxPart>().LookName))); if (!m.Args.ContainsKey("noland")) Land(set);
        if (!AudioPart.Offline) foreach (var u in bt.Units) if (u.Kind != null && u.N > 0 && u.Veh == null && u.Air == null) { _t ??= new Troops(m.GetWorld3D().Scenario); try { var a = Assets.Kind(u.K.Model ?? u.Kind).GetAwaiter().GetResult(); var v = _t.Add(a); foreach (var b in v.View.Concat(v.Shade)) b?.Reserve(bt.M.N + 1); _k.Add((v, u)); } catch (Exception ex) { GD.Print("没有模型 " + u.Kind + " " + ex.Message); } }
    }
    public void Close() { _t?.Free(); _t = null; }
    float _until; bool _ff;
    // 房屋火势、塌顶照事件抄到画面那一份地形状态上（LandState.Apply 做过了就是再抄一遍同样的数）
    void Mirror(List<Ev> E) { foreach (var e in E) if (e.A >= 0) { if (e.T == EvT.Ignite) _s.Ground.Hurt(e.A).Fire = e.F; else if (e.T == EvT.RoofFall) _s.Ground.Hurt(e.A).RoofGone = true; } }

    // 预热：开场先按大步子把特效推过去，这样截图时烟已经攒起来了
    public void Frame(double dt)
    {
        if (!_ff) { _ff = true; while (_s.T < _until) { if (_s.Host.B.T < _until + .2f) { _s.Frame(.05); Mirror(_s.Events); } else break; System.Threading.Thread.Sleep(0); } }
        Mirror(_s.Events); if (_t == null) return; _t.Begin(); var cp = _m.Cam.Position; var M = _s.B; foreach (var (v, u) in _k)
        {
            var C = v.A.Anim.Clips; for (int i = u.O; i < u.O + u.N0; i++)
            {
                if (M.St[i] == Do.Off) continue; var p = _s.Man(i); if (!_s.Sees(p, 2)) continue; bool dead = M.Alive[i] == 0; string cl = dead ? "die" : M.V[i] > 4 ? "run" : M.V[i] > .5f ? "march" : M.St[i] is Do.Aim or Do.Fire ? "aim" : M.St[i] == Do.Reload ? "reload" : "idle"; if (!C.TryGetValue(cl, out var c)) c = C.FirstOrDefault(q => q.Key.StartsWith(cl)).Value; if (c.N == 0) c = C.Values.First();
                float d = p.DistanceTo(cp), ph = i * .618f % 1; int l = d < 9 ? 0 : d < 24 ? 1 : d < 60 ? 2 : d < 140 ? 3 : d < 340 ? 4 : 5; float f = dead ? Math.Min((_s.T - M.DeadT[i]) * 24, c.N - 1.01f) : c.Loop ? (_s.T * 21 + ph * c.N) % c.N : c.N * .5f; int f0 = Math.Clamp((int)f, 0, c.N - 1), f1 = Math.Min(f0 + 1, c.N - 1);
                void Put(Batch b) { if (b == null) return; ref var q = ref b.Add(); q.Place(p.X, p.Y, p.Z, _s.ManDir(i), 1); q.Prev = q.PrevW = q.Cut = q.Spare = 0; q.F0 = c.S + f0; q.F1 = c.S + f1; q.Mix = f - f0; q.Tag = ph; } Put(v.View[v.A.Pick(l)]); if (d < 300) Put(v.Shade[Math.Max(3, v.A.Pick(Math.Min(5, l + 1)))]);
            }
        }
        _t.Flush(); Boxes();
    }
    // 车、飞机：代用的盒子
    void Boxes() { var B = _s.B; int n = B.Vehs.Count + B.Planes.Count + B.Guns.Count; if (n == 0) return; if (_box == null) { _box = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new BoxMesh(), InstanceCount = n }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.33f, .35f, .26f) } }; _m.AddChild(_box); } int k = 0; void P(float x, float y, float z, float a, Vector3 s, float pitch = 0) => _box.Multimesh.SetInstanceTransform(k++, new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Right, -pitch) * Basis.FromScale(s), new Vector3(x, y, z))); foreach (var v in B.Vehs) P(v.X, v.Y + 1.1f, v.Z, v.Dir, new Vector3(2.9f, 2, 6)); foreach (var p in B.Planes) P(p.X, p.Y, p.Z, p.H, new Vector3(3, 1.4f, 9), p.P); foreach (var g in B.Guns) P(g.X, g.Y + .7f, g.Z, g.Dir, new Vector3(.3f, .3f, 1.8f)); }

    void Land(BattleSetup set)
    {
        var L = _s.Land; var e = _s.Part<FxPart>()?.Env; if (_s.Part<SkyPart>() == null || _s.SunCol == new Color(1, .94f, .84f)) { var c = e?.SunC ?? new Vector3(3, 2.8f, 2.35f); float hi = Math.Max(c.X, Math.Max(c.Y, c.Z)); _m.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-_s.Sun), LightEnergy = .923f * hi, LightColor = new Color(c.X / hi, c.Y / hi, c.Z / hi).LinearToSrgb(), ShadowEnabled = true, DirectionalShadowMaxDistance = 400 }); Color S(Vector3 v) => new Color(v.X, v.Y, v.Z).LinearToSrgb(); var z = e?.Zen ?? new Vector3(.34f, .45f, .68f); var hz = e?.FgC ?? new Vector3(.54f, .61f, .69f); _m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = S(z * .8f), SkyHorizonColor = S(hz), GroundHorizonColor = S(hz), GroundBottomColor = S(e?.Gnd ?? new Vector3(.17f, .155f, .115f)), SunAngleMax = 1 } }, TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.26f, TonemapAgxContrast = 1.36f, AdjustmentEnabled = true, AdjustmentSaturation = 1.16f, SsaoEnabled = true, AmbientLightSource = Godot.Environment.AmbientSource.Sky, FogEnabled = true, FogLightColor = S(hz), FogDensity = .000145f * (e?.Fg.X ?? 1), FogSkyAffect = 0, GlowEnabled = true, GlowIntensity = .35f, GlowHdrThreshold = 1.6f } }); }
        const int N = 400; var v = new Vector3[(N + 1) * (N + 1)]; var nn = new Vector3[v.Length]; var cc = new Color[v.Length]; var I = new int[N * N * 6]; Parallel.For(0, N + 1, j => { for (int i = 0; i <= N; i++) { float x = -600 + i * 3, zz = -600 + j * 3; v[j * (N + 1) + i] = new(x, L.Bare(x, zz), zz); nn[j * (N + 1) + i] = Stage.G(_s.Ground.Normal(x, zz)); int cd = _s.Ground.At(x, zz); float q = MathF.Sin(x * .05f) * MathF.Cos(zz * .043f) * .03f; cc[j * (N + 1) + i] = (cd switch { 6 => new Color(.17f, .13f, .09f), 3 or 4 => new Color(.1f, .15f, .17f), 1 => new Color(.05f, .08f, .03f), _ => new Color(.055f + q * .5f, .07f + q * .5f, .024f) }).LinearToSrgb(); } }); int t = 0; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int a = j * (N + 1) + i; I[t++] = a; I[t++] = a + 1; I[t++] = a + N + 1; I[t++] = a + 1; I[t++] = a + N + 2; I[t++] = a + N + 1; }
        var ar = new Godot.Collections.Array(); ar.Resize((int)Mesh.ArrayType.Max); ar[(int)Mesh.ArrayType.Vertex] = v; ar[(int)Mesh.ArrayType.Normal] = nn; ar[(int)Mesh.ArrayType.Color] = cc; ar[(int)Mesh.ArrayType.Index] = I; var am = new ArrayMesh(); am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, ar); _m.AddChild(new MeshInstance3D { Mesh = am, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1 } });
        var wall = new StandardMaterial3D { AlbedoColor = new Color(.72f, .66f, .56f), Roughness = 1 }; var roof = new StandardMaterial3D { AlbedoColor = new Color(.42f, .26f, .19f), Roughness = 1 }; foreach (var h in L.Houses) { var n = new Node3D { Position = new Vector3(h.X, h.By, h.Z), Rotation = new Vector3(0, h.A, 0) }; n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(h.W, h.H, h.D) }, Position = new Vector3(0, h.H / 2, 0), MaterialOverride = wall }); if (h.Pr > .1f) n.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(h.D + .6f, h.D * .5f * h.Pr, h.W + .4f) }, Position = new Vector3(0, h.H + h.D * .25f * h.Pr, 0), Rotation = new Vector3(0, MathF.PI / 2, 0), MaterialOverride = roof }); _m.AddChild(n); }
    }
}

// 一次开机连拍很多张：dev=FxMany out=目录/名字 "many=scene=mg t0=16 cam=.. look=..|scene=air …"。每一段是 FxTest 的参数；n= 预热后再走几帧才拍，b= 再量几帧的显卡时间，tr=k 等到画面里有 k 道曳光
public sealed class FxMany : IDev
{
    Main _m; string[] _q; int _i = -1, _f, _n, _b; int _wait; bool _seen, _drew; double _gpu, _cpu; FxTest _t; readonly HashSet<Node> _keep = []; Dictionary<string, string> _base;
    public void Start(Main m) { _m = m; _q = m.Arg("many", "").Split('|'); _base = new(m.Args) { ["wait"] = "1000000", ["shot"] = "x" }; foreach (var c in m.GetChildren()) _keep.Add(c); }
    public void Frame(double dt)
    {
        var vp = _m.GetViewport().GetViewportRid(); if (_t != null)
        {
            ulong c0 = Time.GetTicksUsec(); _t.Frame(1 / 60.0); if (++_f <= _n) return; _cpu += _m.Stage.Part<FxPart>()?.Ms ?? 0; _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp); if (_f < _n + _b || _wait-- > 0 && _m.Args.ContainsKey("tr") && !(_seen = _seen || _m.Stage.Part<FxPart>().Lamps.Streaks >= (int)_m.Num("tr", 1))) return; if (_m.Args.ContainsKey("tr") && !_drew) { _drew = true; return; }
            _m.GetViewport().GetTexture().GetImage().SavePng($"{_m.Arg("out", "")}{_i + 1}.png"); GD.Print($"{_i + 1} {_q[_i]}: 显卡 {_gpu / (_f - _n):F2} ms  特效主线程 {_cpu / (_f - _n):F3} ms  曳光 {_m.Stage.Part<FxPart>()?.Lamps.Streaks ?? 0}  粒子 {_m.Stage.Part<FxPart>()?.Smoke.Alive ?? 0} 画 {_m.Stage.Part<FxPart>()?.Smoke.Drawn ?? 0}"); _m.Stage.Close(); _m.Stage = null; _t.Close(); _t = null; foreach (var c in _m.GetChildren()) if (!_keep.Contains(c)) c.QueueFree(); return;
        }
        if (++_i >= _q.Length) { _m.GetTree().Quit(); return; } _m.Args.Clear(); foreach (var (k, v) in _base) _m.Args[k] = v; foreach (var s in _q[_i].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { int e = s.IndexOf('='); _m.Args[e < 0 ? s : s[..e]] = e < 0 ? "1" : s[(e + 1)..]; }
        _m.Cam.LookAtFromPosition(Main.Vec(_m.Arg("cam", "0,10,60")), Main.Vec(_m.Arg("look", "0,1,0"))); _m.Cam.Fov = _m.Num("fov", 40); _n = (int)_m.Num("n", 5); _b = (int)_m.Num("b", 1); _f = 0; _wait = 300; _seen = _drew = false; _gpu = _cpu = 0; _t = new FxTest(); _t.Start(_m);
    }
}

// 剧本本身
public sealed class Script : ISystem
{
    readonly Battle B; readonly string _sc; readonly Random _r = new(11); readonly List<Flying> _f = []; int _id = 1; float _cx, _cz; readonly string _k1; readonly PhysDb P = PhysDb.Get; readonly List<(float t, Action a)> _late = []; readonly float[] _next; int _fire = -1;
    static float Fl(Random r) => r.NextSingle(); float C() => _r.NextSingle() - .5f;
    public Script(Battle b, string scene, Main m) { B = b; _sc = scene; _next = new float[b.Units.Count]; var o = m.Arg("at", "0,0").Split(','); _cx = float.Parse(o[0]); _cz = float.Parse(o[1]); _k1 = m.Arg("k", "h155"); }

    // 物理数据还没有的时候，用查得到的真实数值顶上，只为看画面
    public static void Fake()
    {
        var d = PhysDb.Get; if (d.Ammo.Length > 0) { foreach (var q in "g6=g6_ball g12=g12_ball hmg=c792s hm127=m2ap ap88=k36_ap g75=w75_he mor81=mrt81_he h155=w155_he shr75=w75_shr pil=pilum tow=msl_tow bomb250=bomb_250 nap=napalm gren=hg_mills".Split(' ')) { var w = q.Split('='); if (d.AmmoBy.TryGetValue(w[1], out var x)) d.AmmoBy.TryAdd(w[0], x); } if (d.AmmoBy.TryGetValue("k36_he", out var fl)) d.AmmoBy.TryAdd("flak", fl); return; }   // 真的弹药表读到了：剧本里的简称对过去
        var bs = new List<BurstDef>(); var am = new List<AmmoDef>(); short Bu(string k, float w, float balls = 0, float cone = 0, float fire = 0) { bs.Add(new BurstDef { Key = k, Id = bs.Count, W = w, BallN = balls, Cone = cone, Fire = fire }); return (short)(bs.Count - 1); }
        void A(string k, float m, float dref, float v, DragShape s, short b = -1, bool sticks = false, bool smoke = false, bool tracer = false, float thrust = 0, float burn = 0, Guide g = Guide.None) { var q = new AmmoDef { Key = k, Name = k, Id = am.Count, M = m, DRef = dref, V0 = v, Shape = s, Burst = b, Sticks = sticks, Smoke = smoke, Tracer = tracer, Thrust = thrust, BurnT = burn, Guide = g, Look = "" }; am.Add(q); d.AmmoBy[k] = q; }
        var S = DragShape.Sphere; var G = DragShape.G7; A("mus18", .0319f, .0175f, 460, S, smoke: true); A("g6", 2.72f, .093f, 440, S, smoke: true); A("g12", 5.44f, .118f, 440, S, smoke: true); A("r98", .0128f, .0082f, 755, G); A("hmg", .0128f, .0082f, 755, G, tracer: true); A("hm127", .046f, .013f, 880, G, tracer: true); A("ap88", 10.2f, .088f, 800, G, tracer: true); A("g75", 6.2f, .075f, 500, G, Bu("he75", .78f)); A("mor81", 3.3f, .081f, 200, G, Bu("he81", .55f)); A("h155", 43, .155f, 560, G, Bu("he155", 6.9f)); A("shr75", 7.2f, .075f, 530, G, Bu("shr75", .1f, 290, .16f)); A("flak", 9.2f, .088f, 820, G, Bu("flak", 1.0f));
        A("arrow", .055f, .009f, 55, G, sticks: true); A("xbow_h", .07f, .011f, 70, G, sticks: true); A("jav", .6f, .02f, 21, G, sticks: true); A("pil", 1.3f, .02f, 19, G, sticks: true); A("sling_st", .06f, .036f, 38, S); A("rpg7", 2.25f, .085f, 115, G, Bu("heat85", .7f), thrust: 1800, burn: .55f); A("tow", 18.9f, .15f, 200, G, Bu("heat150", 3.6f), thrust: 600, burn: 9, g: Guide.Saclos); A("bomb250", 113, .27f, 0, G, Bu("b250", 60)); A("nap", 120, .4f, 0, G, Bu("nap", .6f, fire: 150)); A("gren", .6f, .06f, 17, S, Bu("gren", .1f)); d.Ammo = am.ToArray(); d.Bursts = bs.ToArray();
    }
    // 上场的队伍
    public static void Cast(string sc, BattleSetup b, Main m)
    {
        var o = m.Arg("at", "0,0").Split(','); float cx = float.Parse(o[0]), cz = float.Parse(o[1]); void U(int f, string k, int men, float x, float z, float d, Form fm = Form.Line) { var K = GameDb.Get.Kind; if (!K.ContainsKey(k)) { GD.Print("没有兵种 " + k); return; } b.Factions[f].Units.Add(new UnitSetup { Kind = k, Men = men, X = cx + x, Z = cz + z, Dir = d, Form = fm }); }
        if (sc is "muskets" or "all") for (int i = 0; i < (sc == "all" ? 6 : 3); i++) { float x = (i - (sc == "all" ? 2.5f : 1)) * 82; U(0, "fr_line", 240, x, 55, MathF.PI); U(1, "br_line", 240, x, -55, 0); } if (sc is "battery" or "all") { U(0, "fr_art", 36, sc == "all" ? -40 : 0, sc == "all" ? 95 : 0, MathF.PI); U(0, "fr_hus", 90, 90, 70, MathF.PI); }
        if (sc == "arrows") { U(0, "ro_vel", 160, 0, 40, MathF.PI); U(1, "ro_tri", 200, 0, -40, 0); } if (sc is "mg" or "barrage" or "tanks" or "air" or "quiet") { for (int i = 0; i < 3; i++) { U(0, "wb_rif", 10, (i - 1) * 30, 45, MathF.PI, Form.Loose); U(1, "wd_rif", 10, (i - 1) * 30, -75, 0, Form.Loose); } if (sc is "mg" or "air") for (int i = 0; i < 2; i++) { U(0, "wb_vic", 6, i * 30 - 15, 47, MathF.PI, Form.Loose); U(1, "wd_mg8", 6, i * 30 - 15, -77, 0, Form.Loose); } } if (sc == "village") U(0, "fr_line", 60, 60, 60, MathF.PI);
        if (sc == "march") { U(0, "fr_line", 180, -30, 60, MathF.PI); U(0, "fr_hus", 90, 60, 90, MathF.PI); U(0, "fr_art", 36, -70, 70, MathF.PI); U(1, "br_line", 180, -30, -60, 0); U(1, "fr_hus", 60, 70, -90, 0); }   // 行军、冲锋、白刃：听脚步、鼓、马蹄、号角
        if (sc == "drive") { int i = 0; foreach (var k in "xb_cro xd_tig vr_62 xd_222".Split(' ')) { U(i < 1 ? 0 : 1, k, GameDb.Get.Kind[k].Raw.TryGetProperty("n", out var n) ? n.GetInt32() : 4, -45 + 30 * i, i < 1 ? 60 : -60, i < 1 ? MathF.PI : 0); i++; } foreach (var k in "xb_spi xd_stu va_f4 va_uh1 va_ah1 va_b52".Split(' ')) U(0, k, 2, 0, 0, 0); }   // 车开过去、飞机飞过去
    }
    public void Start()
    {
        foreach (var u in B.Units) if (u.K.Vh != null) u.Veh = new VehRec { Key = u.K.Vh, X = u.X, Z = u.Z, Dir = u.Dir, Y = Y(u.X, u.Z) }; else if (u.K.Ac != null) { u.Air = new AirRec { Key = u.K.Ac }; u.Air.Planes.Add(new AirRec.Plane { Rotor = 1 }); }
        foreach (var u in B.Units) { int fl = u.K.Modern ? 5 : u.Horse ? 24 : Math.Max(1, u.N0 / 3); float gx = u.K.Modern ? 4 : u.Horse ? 1.3f : .75f, gz = u.K.Modern ? 5 : u.Horse ? 3 : .9f; if (_sc == "arrows" && u.Fac == 1) { fl = 25; gx = .9f; gz = 1.2f; } for (int i = 0; i < u.N0; i++) { int r = i / fl, c = i % fl; u.Spot((c - (fl - 1) / 2f) * gx + C() * (u.K.Modern ? 2 : .1f), -r * gz + C() * .1f, out float x, out float z); int k = u.O + i; B.M.X[k] = B.M.Px[k] = x; B.M.Z[k] = B.M.Pz[k] = z; B.M.Dir[k] = B.M.Pdir[k] = u.Dir; B.M.St[k] = Do.Aim; } u.Hw = fl * gx / 2; u.Hd = u.N0 / fl * gz / 2; _next[u.Id] = 1 + u.Id * 2.6f + (u.Fac * 1.3f); }
        if (_sc is "tanks") { for (int i = 0; i < 6; i++) _tk.Add((i < 3 ? -55 + i * 50 : -70 + (i - 3) * 55, i < 3 ? 90 : -110, i < 3 ? MathF.PI : 0)); }
    }
    readonly List<(float x, float z, float d)> _tk = [];
    AmmoDef A(string k) => P.AmmoBy.TryGetValue(k, out var a) ? a : P.Ammo[0]; void Say(EvT t, NV p, NV v = default, int a = -1, int b = -1, int c = -1, float f = 0, float g = 0, string s = null, byte fac = 0) => B.Say(new Ev { T = t, P = p, V = v, A = a, B = b, C = c, F = f, G = g, S = s, Fac = fac });
    void After(float dt, Action a) => _late.Add((B.T + dt, a));
    void Launch(NV p, NV v, string k, int un = -1, int man = -1, float fuse = 0) => _f.Add(new Flying { P = p, Pp = p, V = v, Ammo = (short)A(k).Id, Id = _id++, Man = man, Un = un, State = 1, T0 = B.T, Fuse = fuse > 0 ? B.T + fuse : 0 });
    float Y(float x, float z) => B.L.Y(x, z);

    public void Think() { } public void Move()
    {
        if (_sc == "march") { March(); return; } if (_sc == "drive") { Drive(); return; }
        foreach (var u in B.Units) { bool ride = u.Horse; if (_sc is "battery" or "all" && ride || _sc == "arrows" && u.Fac == 1 && B.T is > 8 and < 26) { float v = ride ? 8 : 1.3f; float d = u.Dir; if (ride) d = u.Dir = M0.Wrap(u.Dir + .18f * Era.Sim.C.DT); u.Speed = v; for (int i = u.O; i < u.O + u.N0; i++) if (B.M.Alive[i] == 1) { B.M.X[i] += MathF.Sin(d) * v * Era.Sim.C.DT; B.M.Z[i] += MathF.Cos(d) * v * Era.Sim.C.DT; B.M.Dir[i] = d; B.M.V[i] = v; } u.X += MathF.Sin(d) * v * Era.Sim.C.DT; u.Z += MathF.Cos(d) * v * Era.Sim.C.DT; } else { u.Speed = 0; if (_sc == "arrows") for (int i = u.O; i < u.O + u.N0; i++) B.M.V[i] = 0; } }
    }
    // 行军 10 秒，冲锋，接着打在一起，最后一队溃散
    void March()
    {
        float T = B.T, dt = Era.Sim.C.DT; foreach (var u in B.Units)
        {
            bool cav = u.Horse, ch = T > 10 && T < 17; float v = T < 1 ? 0 : cav ? T < 5 ? 1.6f : T < 10 ? 3.6f : T < 18 ? 9.5f : 0 : u.Cls == Cls.Art ? T < 22 ? 2 : 0 : T < 10 ? 1.45f : T < 17 ? 3.4f : 0; if (u.Id == 3 && T > 24) { u.State = UState.Rout; v = -4.2f; if (_brk) { _brk = false; Say(EvT.Break, new(u.X, Y(u.X, u.Z), u.Z), default, u.Id); Say(EvT.Cheer, new(B.Units[0].X, 0, B.Units[0].Z), default, 0); } }
            u.Charge = ch && u.Cls != Cls.Art; u.Run = u.Charge; u.Speed = MathF.Abs(v); u.Engaged = T > 17 && T < 24 && u.Cls == Cls.Inf ? 40 : 0; float dx = MathF.Sin(u.Dir) * v * dt, dz = MathF.Cos(u.Dir) * v * dt; u.X += dx; u.Z += dz; if (u.Guns != null) foreach (var g in u.Guns) { g.X += dx; g.Z += dz; g.Limbered = v > 0; }
            for (int i = u.O; i < u.O + u.N0; i++) if (B.M.Alive[i] == 1) { B.M.X[i] += dx; B.M.Z[i] += dz; B.M.V[i] = MathF.Abs(v); B.M.St[i] = u.Engaged > 0 && (i - u.O) < 60 ? Do.Melee : Do.Idle; if (B.M.St[i] == Do.Melee && _r.Next(60) == 0) { var p = new NV(B.M.X[i], B.M.Y[i] + 1.2f, B.M.Z[i]); Say(_r.Next(3) == 0 ? EvT.HitMan : EvT.Clash, p, default, u.Id, i, -1, 60); } }
        }
    }
    bool _brk = true;
    // 车从镜头左右开过，飞机轮流飞越；俯冲轰炸机带着汽笛栽下来；直升机悬停再走
    void Drive()
    {
        float T = B.T, dt = Era.Sim.C.DT; int k = 0; foreach (var u in B.Units)
        {
            if (u.Veh is { } v) { v.Sp = T % 16 < 11 ? 7.5f : 0; if (T % 32 > 16) v.Sp = -v.Sp; v.X += MathF.Sin(v.Dir) * v.Sp * dt; v.Z += MathF.Cos(v.Dir) * v.Sp * dt; v.Y = Y(v.X, v.Z); u.X = v.X; u.Z = v.Z; u.Speed = MathF.Abs(v.Sp); }
            else if (u.Air is { } a) { var p = a.Planes[0]; int i = k++; bool hel = i is 3 or 4; float V = hel ? 45 : i == 2 ? 230 : i == 5 ? 200 : 110, t = T - 3 - i * 5; float s = (t - 4) * V; p.H = .4f + i; p.P = i == 1 ? -1 : 0; p.V = V; float h = hel ? 40 : i == 5 ? 1500 : i == 1 ? MathF.Max(60, 700 - MathF.Max(0, t) * 100) : 120; if (i == 1) { s *= .5f; if (t > 7) p.P = .3f; } p.X = _cx + MathF.Sin(p.H) * s; p.Z = _cz + MathF.Cos(p.H) * s; p.Y = Y(p.X, p.Z) + h; p.Gone = t < 0 || t > 12; u.X = p.X; u.Z = p.Z; }
        }
    }
    public void Act()
    {
        for (int i = 0; i < _late.Count; i++) if (_late[i].t <= B.T) { var a = _late[i].a; _late.RemoveAt(i--); a(); }
        switch (_sc) { case "muskets": Muskets(); break; case "battery": Battery(); break; case "mg": Mg(); break; case "barrage": Barrage(); break; case "tanks": Tanks(); break; case "village": Village(); break; case "arrows": Arrows(); break; case "air": Mg(); AirFx(); break; case "one": if (B.Tick == 20) One(_k1); break; case "all": Muskets(); Battery(); if (B.Tick % 40 == 0) Shell(155); Village(); break; }
        Fly();
    }
    void Muskets()
    {
        foreach (var u in B.Units) if (!u.Horse && u.Cls == Cls.Inf && B.T >= _next[u.Id]) { _next[u.Id] = B.T + 15 + C() * 3; Say(EvT.Volley, new(u.X, Y(u.X, u.Z) + 1.5f, u.Z), default, u.Id); for (int i = u.O; i < u.O + u.N0; i++) if (B.M.Alive[i] == 1) { int k = i; float d = u.Dir + C() * .06f; B.M.St[i] = Do.Reload; After(.02f + _r.NextSingle() * _r.NextSingle() * .8f, () => { var D = new NV(MathF.Sin(d), .01f + C() * .02f, MathF.Cos(d)); var p = new NV(B.M.X[k], B.M.Y[k] + 1.4f, B.M.Z[k]) + D * .6f; Say(EvT.Shot, p, D, u.Id, k, A("mus18").Id); Launch(p, D * 460, "mus18", u.Id, k); }); After(11, () => B.M.St[k] = Do.Aim); } }
    }
    void Battery()
    {
        foreach (var u in B.Units) if (u.Cls == Cls.Art) for (int g = 0; g < 6; g++) if (B.Tick % 220 == (30 + g * 23) % 220) { u.Spot((g - 2.5f) * 11, 3, out float x, out float z); var D = new NV(MathF.Sin(u.Dir), .03f, MathF.Cos(u.Dir)); var p = new NV(x, Y(x, z) + 1.05f, z) + D * 1.2f; Say(EvT.Gun, p, D, u.Id, g, A("g6").Id); Launch(p, D * 440, "g6", u.Id); }
    }
    void Mg()
    {
        foreach (var u in B.Units)
        {
            if (u.K.Mg) { if ((B.Tick / 20 + u.Id) % 3 == 0 && B.Tick % 2 == 0) { float d = u.Dir + C() * .05f; var D = new NV(MathF.Sin(d), .004f + C() * .02f, MathF.Cos(d)); var p = new NV(u.X, Y(u.X, u.Z) + .9f, u.Z) + D * 1.1f; Say(EvT.Gun, p, D, u.Id, 0, A("hmg").Id); Launch(p, D * 755, "hmg", u.Id); } continue; }   // 机枪组：响一秒停两秒，一秒十发
            if (u.Cls != Cls.Inf) continue; for (int i = u.O; i < u.O + u.N0; i++) if ((i * 7919 + B.Tick) % 90 == 0) { float d = u.Dir + C() * .05f; var D = new NV(MathF.Sin(d), .004f + C() * .02f, MathF.Cos(d)); var p = new NV(B.M.X[i], B.M.Y[i] + 1.4f, B.M.Z[i]) + D * .7f; Say(EvT.Shot, p, D, u.Id, i, A("r98").Id); Launch(p, D * 755, "r98", u.Id, i); }
        }
        if (B.Tick % 90 == 40) { var p = new NV(_cx + C() * 60, 0, _cz + 30 + C() * 20); p.Y = Y(p.X, p.Z) + 1.8f; Say(EvT.Throw, p, new NV(0, 9, -12), 0, 0, A("gren").Id); Launch(p, new NV(C() * 2, 9, -13), "gren", 0, 0, 3.4f); }
    }
    void Shell(int cal) { float x = _cx + C() * 130, z = _cz + C() * 110; string k = cal == 155 ? "h155" : cal == 75 ? "g75" : "mor81"; var p = new NV(x + 40, Y(x, z) + 160, z + 60); Launch(p, NV.Normalize(new NV(x, Y(x, z), z) - p) * 330, k); }
    void Barrage() { if (B.Tick % 7 == 0) Shell(_r.Next(3) == 0 ? 155 : _r.Next(2) == 0 ? 75 : 81); if (B.Tick % 60 == 10) { float x = _cx + C() * 120, z = _cz + C() * 80; Launch(new NV(x, Y(x, z) + 60, z + 200), new NV(0, -60, -420), "shr75", -1, -1, .42f); } }
    void Tanks()
    {
        for (int i = 0; i < _tk.Count; i++) { var (x, z, d) = _tk[i]; if ((B.Tick + i * 37) % 130 != 0) continue; x += _cx; z += _cz; var D = new NV(MathF.Sin(d) + C() * .08f, .006f, MathF.Cos(d)); D = NV.Normalize(D); var p = new NV(x, Y(x, z) + 2, z) + D * 4; Say(EvT.Gun, p, D, i < 3 ? 0 : 3, 0, A("ap88").Id); Launch(p, D * 800, "ap88"); int j = i < 3 ? 3 + i : i - 3; var h = new NV(_tk[j].x + _cx, Y(_tk[j].x + _cx, _tk[j].z + _cz) + 1.6f, _tk[j].z + _cz); After(.25f, () => { Say(_r.Next(3) == 0 ? EvT.HullPen : EvT.HullHit, h, D * 760, i, -1, -1, 88); }); }
        if (B.Tick == 160) { var h = new NV(_tk[4].x + _cx, Y(_tk[4].x + _cx, _tk[4].z + _cz), _tk[4].z + _cz); Say(EvT.HullDead, h, default, 0, -1, -1, 88); After(3, () => Say(EvT.Cookoff, h)); After(3.5f, () => Say(EvT.Fire, h + new NV(0, 1.6f, 0), default, -1, -1, -1, 1.8f, 200)); } if (B.Tick % 100 == 50) { var D = NV.Normalize(new NV(.2f, .03f, -1)); var p = new NV(_cx + 20, Y(_cx + 20, _cz + 50) + 1.5f, _cz + 50); string k = B.Tick % 200 == 50 ? "tow" : "rpg7"; Say(EvT.Launch, p, D, 0, 0, A(k).Id); Launch(p, D * 150, k); } Mg();
    }
    void Village()
    {
        var H = B.L.D.Houses; if (H.Length == 0) return; if (_fire < 0) { float best = 1e9f; for (int i = 0; i < H.Length; i++) { float q = MathF.Abs(H[i].X - _cx) + MathF.Abs(H[i].Z - _cz); if (q < best && !H[i].Cored) { best = q; _fire = i; } } var o = H[_fire]; int n = 0; for (int i = 0; i < H.Length && n < 4; i++) if (M0.Hyp(H[i].X - o.X, H[i].Z - o.Z) < 60 && !H[i].Cored) { n++; int k = i; After(1 + n * 2.5f, () => { B.L.Hurt(k).Fire = .02f; Say(EvT.Ignite, new(H[k].X, H[k].By + 2, H[k].Z), default, k, -1, -1, .02f); }); } }
        for (int i = 0; i < H.Length; i++) if (B.L.Houses[i] is { Fire: > 0 and < 1.85f } b) { float f0 = b.Fire; b.Fire += .0011f; if (B.Tick % 20 == 0) Say(EvT.Ignite, new(H[i].X, H[i].By + 2, H[i].Z), default, i, -1, -1, b.Fire); if (f0 < 1 && b.Fire >= 1) { b.RoofGone = true; Say(EvT.RoofFall, new(H[i].X, H[i].By + 3, H[i].Z), default, i); } }
    }
    void Arrows()
    {
        var u = B.Units[0]; var v = B.Units[1]; if (B.Tick % 90 == 20) Say(EvT.Volley, new(u.X, Y(u.X, u.Z) + 1.5f, u.Z), default, u.Id); for (int i = u.O; i < u.O + u.N0; i++) if ((B.Tick + i * 13 % 50) % 90 == 40) { int t = v.O + _r.Next(v.N0); float dx = B.M.X[t] - B.M.X[i] + C() * 6, dz = B.M.Z[t] - B.M.Z[i] + C() * 6 + (B.T < 26 && B.T > 8 ? 1.5f : 0), d = M0.Hyp(dx, dz), el = .35f + _r.NextSingle() * .3f; string k = (i % 5) switch { 0 => "jav", 1 => "pil", 2 => "xbow_h", _ => "arrow" }; float sp = MathF.Sqrt(d * 9.8f / MathF.Sin(2 * el)); Launch(new NV(B.M.X[i], B.M.Y[i] + 1.6f, B.M.Z[i]), new NV(dx / d * sp * MathF.Cos(el), sp * MathF.Sin(el), dz / d * sp * MathF.Cos(el)), k, u.Id, i); Say(EvT.Arrow, new(B.M.X[i], B.M.Y[i] + 1.6f, B.M.Z[i]), default, u.Id, i, A(k).Id); }
    }
    void AirFx() { if (B.Tick % 30 == 0) { float x = _cx + C() * 160, z = _cz + C() * 100, y = Y(x, z) + 90 + _r.NextSingle() * 60; Say(EvT.Airburst, new(x, y, z), new NV(0, 30, 0), -1, -1, A("flak").Id, 1); } if (B.Tick % 240 == 60) for (int i = 0; i < 4; i++) { int k = i; After(i * .18f, () => Launch(new NV(_cx - 40 + k * 14, Y(_cx, _cz) + 50, _cz - 60 + C() * 10), new NV(70, -6, 0), "nap")); } if (B.Tick % 240 == 170) for (int i = 0; i < 3; i++) { int k = i; After(i * .2f, () => Launch(new NV(_cx - 90 + k * 24, Y(_cx, _cz) + 160, _cz - 20), new NV(80, -10, 0), "bomb250")); } }

    // 单独看一样东西：第 1 秒在 at 处发生一次
    void One(string k)
    {
        var g = new NV(_cx, Y(_cx, _cz), _cz); var D = new NV(0, 0, -1); switch (k)
        {
            case "cookoff": Say(EvT.HullDead, g); After(1, () => Say(EvT.Cookoff, g)); break; case "gun": Say(EvT.Gun, g + new NV(0, 1.3f, 0), D, 0, 0, A("g6").Id); break; case "fgun": Say(EvT.Gun, g + new NV(0, 1.3f, 0), D, 0, 0, A("g75").Id); break; case "launch": Say(EvT.Launch, g + new NV(0, 1.5f, 0), D, 0, 0, A("rpg7").Id); Launch(g + new NV(0, 1.5f, 0), D * 115 + new NV(0, 3, 0), "rpg7"); break;
            case "fire": Say(EvT.Fire, g, default, -1, -1, -1, 2.4f, 60); break; case "jet": for (int i = 0; i < 20; i++) After(i * .1f, () => Say(EvT.Fire, g + new NV(0, 1.4f, 0), D * 30, 0, -1, -1, 1.5f, .1f)); break; case "flame": for (int i = 0; i < 20; i++) After(i * .1f, () => { Say(EvT.Shot, g + new NV(0, 1.4f, 0), D, 0, 0, A("flame").Id); Launch(g + new NV(0, 1.4f, 0), D * 30 + new NV(0, 3, 0), "flame"); }); break; case "airdead": Say(EvT.AirDead, g + new NV(0, 40, 0), new NV(60, -5, 0)); break; case "flak": case "shr75": Say(EvT.Airburst, g + new NV(0, 22, 0), new NV(0, -90, -330), -1, -1, A(k).Id, P.Bursts[A(k).Burst].W); break; case "splash": Say(EvT.Splash, g, new NV(0, -50, -300), 2, -1, A("g6").Id, 90000); break; case "hull": Say(EvT.HullHit, g + new NV(0, 1.6f, 0), D * 700, 0, -1, -1, 88); break; case "raze": Say(EvT.Raze, new(B.L.D.Houses[_near].X, B.L.D.Houses[_near].By, B.L.D.Houses[_near].Z), default, _near); break;
            default: { var a = A(k); Say(EvT.Boom, g, new NV(60, -20, 0), a.Id, a.Burst, 0, P.Bursts[a.Burst].W); if (P.Bursts[a.Burst].Fire > 1) Say(EvT.Fire, g, default, -1, -1, -1, MathF.Sqrt(P.Bursts[a.Burst].Fire), 10); break; }
        }
    }
    int _near => Near(_cx, _cz); int Near(float x, float z) { int n = 0; float b = 1e9f; for (int i = 0; i < B.L.D.Houses.Length; i++) { float q = M0.Hyp(B.L.D.Houses[i].X - x, B.L.D.Houses[i].Z - z); if (q < b) { b = q; n = i; } } return n; }

    // 简单弹道：重力、一点阻力、撞地
    void Fly()
    {
        var L = B.Phys.Live; for (int i = 0; i < _f.Count; i++)
        {
            var f = _f[i]; var a = P.Ammo[f.Ammo]; if (f.State == 4) { _f.RemoveAt(i--); continue; } f.Pp = f.P; if (a.Guide == Guide.None) f.V.Y -= 9.8f * Era.Sim.C.DT; if (a.Thrust > 0 && B.T - f.T0 < a.BurnT) f.V += NV.Normalize(f.V) * MathF.Min(a.Thrust / a.M, 330) * Era.Sim.C.DT; f.V *= a.Shape == DragShape.Sphere && a.DRef < .03f ? .985f : .998f; var p = f.P + f.V * Era.Sim.C.DT; bool end = B.T - f.T0 > 30 || MathF.Abs(p.X) > 640 || MathF.Abs(p.Z) > 640;
            if (f.Fuse > 0 && B.T >= f.Fuse) { if (P.Bursts[a.Burst].BallN > 0) Say(EvT.Airburst, p, f.V, -1, -1, f.Ammo, P.Bursts[a.Burst].W); else Say(EvT.Boom, p, f.V, f.Ammo, a.Burst, 0, P.Bursts[a.Burst].W); _f.RemoveAt(i--); continue; }
            if (!end && B.L.Ray(f.P, p, out var h)) { if (a.Burst >= 0 && f.Fuse == 0) { var b = P.Bursts[a.Burst]; Say(EvT.Boom, h.P, f.V, f.Ammo, a.Burst, 0, b.W); if (b.Fire > 1) Say(EvT.Fire, h.P, default, -1, -1, -1, MathF.Sqrt(b.Fire), 10); end = true; if (h.What == HitWhat.Ground && b.W > .3f) Say(EvT.Crater, h.P, default, -1, -1, -1, 1.1f * MathF.Pow(b.W, .33f), .5f); } else if (a.DRef > .05f && !a.Sticks && f.State < 3 && f.V.Length() > 60 && h.What == HitWhat.Ground) { Say(EvT.Ricochet, h.P, f.V, -1, -1, f.Ammo); f.P = h.P + new NV(0, .1f, 0); f.V = new NV(f.V.X * .6f, MathF.Abs(f.V.Y) * .4f + f.V.Length() * .02f, f.V.Z * .6f); f.State = 2; _f[i] = f; continue; } else if (f.Fuse > 0) { f.P = h.P + new NV(0, .06f, 0); f.V = new NV(f.V.X * .3f, MathF.Abs(f.V.Y) * .25f, f.V.Z * .3f); _f[i] = f; continue; } else { Say(EvT.Impact, h.P, f.V, h.What == HitWhat.Box ? 3 : h.What == HitWhat.Trunk ? 4 : 1, f.Id, f.Ammo); end = true; } }
            else if (!end && f.State == 1 && f.Man >= 0) { foreach (int m in B.Grid.Around(p.X, p.Z, 1)) { if (B.M.Alive[m] != 1 || B.M.Un[m] == f.Un) continue; float t = f.V.Z == 0 ? 0 : Math.Clamp((B.M.Z[m] - f.P.Z) / (p.Z - f.P.Z), 0, 1); var q = f.P + (p - f.P) * t; if (M0.Hyp(q.X - B.M.X[m], q.Z - B.M.Z[m]) < .35f && q.Y > B.M.Y[m] + .1f && q.Y < B.M.Y[m] + 1.8f && _r.Next(3) == 0) { Say(a.Sticks && _r.Next(3) > 0 ? EvT.HitShield : EvT.HitMan, q, f.V, B.M.Un[m], m, f.Ammo); if (!a.Sticks || _r.Next(4) == 0) B.Hurt(m, Outcome.Dead, Cause.Bullet, f.Man, f.Un, f.Fac, f.P.X, f.P.Z, Zone.Thorax, 1); end = true; break; } } }
            if (end) { _f.RemoveAt(i--); continue; } f.P = p; _f[i] = f;
        }
        L.Clear(); L.AddRange(_f);
    }
    void ISystem.After() { }
}
