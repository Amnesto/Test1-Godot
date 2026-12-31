using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 让车跑、炮打、飞机飞，走的是真正的 RigPart，快照由这里按时间算出来：
// dev=RigDrive act=tig/de2:go,she/us2:toss,fr_foot:cyc,b52g:fly,s/tow:fly map=m000 px=0 pz=0 gap=14 cols=4 at=5 step=.0333 follow=0 off=6,3,8 aim=0,1,0
// 前半是兵种号、车型/国别、飞机型号或 s/弹名，后半是演什么：
//   车 go 绕圈 run 走走停停 fire 停着开炮 hit 挨打 brk 断左履带 brr 断右履带 dead 未起火的残骸 burn 着火 cool 烧毁后熄火 toss 炮塔飞掉 stop 停着
//   炮 fire 开火 limb 拉着走 cyc 走、卸下、打、再挂上 push 推着走 aa 对空转着打 dead
//   飞机 fly 盘旋 pass 直飞 hover 悬停 land 落地 cut1 cut2 cut4 cut8 cut16 掉零件 crash 躺在地上
// 不写 act：scene=tanks|cold|ww1|guns|teams|air|heli|bench（n=200）|all（数据里的每一种机器各一台，演法轮着来，skip=1 2 3… 换一轮；查有没有哪种的数据不全）；stat=1 每秒打印各档数目；snow=1 rain=1 车上的雪和水
public sealed class RigDrive : IDev, IPart
{
    sealed class Act { public int Un, Pax = -1; public char T; public Kind K; public string Key, Mode; public float X, Z, H, R, V, Ph; public VehDef D; public AirDef P; public AmmoDef Am; public Tow Tow; }
    Main _m; Stage _s; RigPart _r; readonly List<Act> _a = []; readonly List<Unit> _u = []; readonly Snap _q0 = new(), _q1 = new(); float _t, _step, _px, _pz, _last = -1; int _fr; Troops _men; readonly Dictionary<string, (KindView v, AnimSet a)> _kv = []; readonly Dictionary<string, Task<KindAsset>> _kw = []; int _flat; HashSet<string> _know;

    static readonly Dictionary<string, string> Scenes = new()
    {
        ["tanks"] = "tig/de2:go,she/us2:run,t34/ru2:go,s251/de2:go,m16/us2:fire,she/us2:toss,pan/de2:dead,t34/ru2:brk,p4/de2:hit,chu/gb2:fire,m8/us2:go,sdk7/de2:run",
        ["cold"] = "m1/us8:go,t72/ru8:go,m60/us6:run,t55/ru6:toss,m113/us6:go,bmp1/ru6:fire,b80/ru8:go,chf10/gb8:fire,war/gb8:go,m2b/us8:run,z4/ru6:fire,tung/ru8:fire",
        ["ww1"] = "mk5/gb:go,mk5/us:run,ft/fr:go,sch/fr:go,a7v/de:run,lan/it:go,whi/gb:fire,aus/ru:brk",
        ["bench"] = "tig/de2:go,she/us2:run,t34/ru2:go,p4/de2:go,s251/de2:go,m1/us8:go,t72/ru8:run,m60/us6:go,t55/ru6:go,m113/us6:run,bmp1/ru6:go,chf10/gb8:go",
        ["teams"] = "fr_art6:limb,br_art:limb,pr_art:cyc,us_art:cyc,wf_75:limb,wd_105:cyc,fz_art:limb,qg_gat:limb"
    };

    // 部件还是空壳（别人没写好）时，这里自己凑一个
    static bool Stub<T>() => typeof(T).GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).Length == 0;

    int Add(Kind k, int n = 1) { _u.Add(new Unit { Id = _u.Count, Fac = 0, Kind = k.Id, K = k, Cls = k.Cls, N = n, N0 = n, Name = k.Label, Era = GameDb.Get.Era.Values.First() }); return _u.Count - 1; }

    // 弹药表里没有合适的就临时加一种，只为了看模型和弹痕
    static AmmoDef Ammo(Func<AmmoDef, bool> f, AmmoDef d) { var db = PhysDb.Get; var a = db.Ammo.FirstOrDefault(q => q != null && f(q)); if (a != null) return a; d.Id = db.Ammo.Length; d.Key = "dev" + d.Id; db.Ammo = [.. db.Ammo, d]; return d; }

    void Parse(string spec, Vector3 at, float gap, int cols, int n)
    {
        var db = GameDb.Get; var L = spec.Split(','); for (int i = 0; i < n; i++)
        {
            var p = L[i % L.Length].Split(':'); var a = new Act { Mode = p.Length > 1 ? p[1] : "", X = at.X + (i % cols - (cols - 1) / 2f) * gap, Z = at.Z - i / cols * gap, H = _m.Num("h", .6f), Ph = i * .71f, R = _m.Num("r", 22) }; string key = p[0];
            if (key.StartsWith("s/")) { a.T = 's'; a.Key = key[2..]; a.Am = Ammo(q => q.Look == a.Key, new AmmoDef { Look = a.Key, M = 11, Kind = Contact2.Shot, Guide = a.Key is "bomb" or "mor" or "gren" ? Guide.None : Guide.Saclos }); a.K = db.Kinds[0]; }
            else if (db.Kind.TryGetValue(key, out var k)) { a.K = k; a.T = k.Vh != null ? 'v' : k.Ac != null ? 'a' : 'g'; a.Key = k.Vh ?? k.Ac ?? k.GunKey; if (a.Key == null) throw new Exception(key + " 没有车、炮、飞机"); }
            else if (key.Contains('/')) { var q = key.Split('/'); a.T = 'v'; a.Key = q[0]; a.K = db.Kinds.FirstOrDefault(e => e.Vh == q[0] && RigPart.Nat(e) == q[1]) ?? throw new Exception("没有哪个兵种用 " + key + "，有：" + string.Join(' ', db.Kinds.Where(e => e.Vh != null).Select(e => e.Vh + "/" + RigPart.Nat(e)).Distinct())); }
            else if (db.Air.ContainsKey(key)) { a.T = 'a'; a.Key = key; a.K = db.Kinds.First(e => e.Ac == key); }
            else a.K = db.Kinds.FirstOrDefault(e => e.GunKey == key) is { } g ? (a.T = 'g', a.Key = key, g).g : throw new Exception("不认识 " + key);
            a.Un = Add(a.K); if (a.T == 'v') { a.D = db.Veh[a.Key]; a.V = MathF.Min(a.D.V, _m.Num("v", 99)); } else if (a.T == 'a') { a.P = db.Air[a.Key]; a.V = a.P.V; if (a.P.Hel) { var rf = db.Kinds.First(e => e.Modern && e.Vh == null && e.Ac == null && e.GunKey == null && e.Cls == Cls.Inf && RigPart.Nat(e) == RigPart.Nat(a.K)); a.Pax = Add(rf, 9); _u[^1].RideIn = a.Un; } } else if (a.T == 'g') { a.V = _m.Num("v", 1.6f); a.Tow = RigPart.TowOf(a.K); } _a.Add(a);
        }
    }

    static string All(int k)
    {
        string[] V = ["go", "hit", "toss", "brk", "run", "dead", "brr", "fire", "burn"], G = ["fire", "limb", "aa", "cyc", "push", "dead"], A = ["fly", "cut1", "land", "cut2", "cut4", "hover", "cut8", "crash", "cut16", "cut7"];
        return string.Join(',', GameDb.Get.Kinds.Where(e => e.Vh != null || e.Ac != null || e.GunKey != null).GroupBy(e => (e.Vh ?? e.Ac ?? e.GunKey) + "/" + (e.Vh != null ? RigPart.Nat(e) : "")).Select(g => g.First()).Select((e, i) => { var L = e.Vh != null ? V : e.Ac != null ? A : G; return e.Id + ":" + L[(i + k) % L.Length]; }).Concat(RigLib.Info("shell").GetProperty("parts").EnumerateArray().Select(e => "s/" + e.GetProperty("k").GetString() + ":fly").Distinct()));
    }

    public void Start(Main m)
    {
        _m = m; var o = new Skirmish.Options { Map = Skirmish.Map(m.Arg("map", "m000")), Minutes = 9999, Sky = Enum.Parse<Sim.Sky>(m.Arg("sky", "Clear"), true) }; foreach (var n in new[] { "fr", "gb" }) o.Sides.Add(new Skirmish.Side { Nation = n, Era = "nap", Army = [] });
        var b = new Battle(Skirmish.Build(o)); m.Args.TryAdd("parts", "Sky,Terrain,Rig"); var s = _s = m.MakeStage(); s.SeeAll = true; s.Q.Level = (int)m.Num("q", 2); s.Open(new SimHost(b) { Paused = true }); _px = m.Num("px", 0); _pz = m.Num("pz", 0); _t = m.Num("at", 0); _step = m.Num("step", 0);
        var sc = m.Arg("scene", "tanks"); var spec = m.Arg("act", Scenes.TryGetValue(sc, out var q) ? q : sc is "all" ? All((int)m.Num("skip", 0)) : sc is "air" ? string.Join(',', GameDb.Get.Kinds.Where(k => k.Ac != null && !GameDb.Get.Air[k.Ac].Hel).Select(k => k.Ac).Distinct().Take(12).Select(k => k + ":fly")) : sc is "heli" ? string.Join(',', GameDb.Get.Kinds.Where(k => k.Ac != null && GameDb.Get.Air[k.Ac].Hel).Select(k => k.Ac).Distinct().Select(k => k + ":hover")) : string.Join(',', GameDb.Get.Kinds.Where(k => k.GunKey != null).GroupBy(k => k.GunKey).Skip((int)m.Num("skip", 0)).Take(12).Select(g => g.First().Id + ":fire"))); int cnt = (int)m.Num("n", spec.Split(',').Length);
        Parse(spec, new Vector3(_px, 0, _pz), m.Num("gap", sc == "bench" ? 15 : 16), (int)m.Num("cols", MathF.Ceiling(MathF.Sqrt(cnt * 1.8f))), cnt); s.Units = _u.ToArray(); var sw = System.Diagnostics.Stopwatch.StartNew(); s.Prepare(); long t1 = sw.ElapsedMilliseconds; s.LoadAll(); GD.Print($"{_a.Count} 台：读取 {t1} ms，上传 {sw.ElapsedMilliseconds - t1} ms"); s.Parts.Insert(0, this); _r = s.Part<RigPart>(); m.Stage = s;
        if (Stub<SkyPart>()) RigShow.Light(m, false); if (Stub<TerrainPart>()) { Ground(1, 200); Ground(12, 900); } if (Stub<TroopPart>() && !m.Args.ContainsKey("nomen")) { _men = new Troops(m.GetWorld3D().Scenario); s.Parts.Insert(s.Parts.IndexOf(_r) + 1, new After { D = this }); }
        if (!m.Args.ContainsKey("cam") && !m.Args.ContainsKey("follow")) m.Args["cam"] = "26,14,34"; if (m.Args.TryGetValue("cam", out var c)) { var w = new Vector3(_px, s.Ground.Y(_px, _pz), _pz); m.Cam.LookAtFromPosition(w + Main.Vec(c), w + Main.Vec(m.Arg("look", "0,1,0"))); } m.Cam.Fov = m.Num("fov", 40); m.TreeExiting += () => _men?.Free();
    }

    // 从战场高度取样的地面，深浅不一，看得出车在不在动
    void Ground(float st, float half)
    {
        int n = (int)(half * 2 / st) + 1; var P = new Vector3[n * n]; var N = new Vector3[n * n]; var C = new Color[n * n]; var I = new List<int>(); float dy = st > 2 ? -1.5f : 0; var g = _s.Ground;
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { float x = _px - half + i * st, z = _pz - half + j * st, h = g.Y(x, z), e = MathF.Sin(x * 1.3f + 4 * MathF.Sin(z * .21f)) * MathF.Sin(z * 1.1f + 3 * MathF.Sin(x * .17f)); P[j * n + i] = new Vector3(x, h + dy, z); N[j * n + i] = new Vector3(g.Y(x - 1, z) - g.Y(x + 1, z), 2, g.Y(x, z - 1) - g.Y(x, z + 1)).Normalized(); C[j * n + i] = new Color(.135f + .04f * e, .145f + .035f * e, .070f + .018f * e); } });
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int a = j * n + i; I.AddRange([a, a + 1, a + n, a + 1, a + n + 1, a + n]); } var A = new Godot.Collections.Array(); A.Resize((int)Mesh.ArrayType.Max); A[(int)Mesh.ArrayType.Vertex] = P; A[(int)Mesh.ArrayType.Normal] = N; A[(int)Mesh.ArrayType.Color] = C; A[(int)Mesh.ArrayType.Index] = I.ToArray(); var M = new ArrayMesh(); M.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, A);
        _m.AddChild(new MeshInstance3D { Mesh = M, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 } });
    }

    public void Prepare(Stage s) { }
    public void Load(Stage s) { }
    public void Unload(Stage s) { }
    public void Frame(double dt) { _t += _step > 0 ? _step : (float)Math.Min(dt, .1); _fr++; }

    // 排在 RigPart 前面：把两份快照、插值比例、这一帧的事件换成自己的
    public void Frame(Stage s)
    {
        float k = MathF.Floor(_t / C.DT), t0 = k * C.DT; Fill(_q0, t0); Fill(_q1, t0 + C.DT); s.A = _q0; s.B = _q1; s.Al = (_t - t0) / C.DT; s.T = _t; if (_step > 0) s.Dt = _step; if (_m.Args.ContainsKey("snow")) s.Snow = _m.Num("snow", 1); if (_m.Args.ContainsKey("rain")) s.Rain = _m.Num("rain", 1); if (_last >= 0) foreach (var a in _a) Events(s, a, _last, _t); _last = _t;
        if (_m.Args.TryGetValue("follow", out var f)) { var a = _a[int.Parse(f)]; var (p, h) = Where(a, s.Al); if (_m.Args.ContainsKey("fix")) h = 0; var M = M34.Pose(p.X, p.Y, p.Z, h); _m.Cam.LookAtFromPosition(M.Pt(Main.Vec(_m.Arg("off", "6,3,8"))), M.Pt(Main.Vec(_m.Arg("aim", "0,1,0")))); }
        if (_m.Args.ContainsKey("stat") && (_fr % 60 == 30 && !_m.Args.ContainsKey("bench") || _fr == 58)) GD.Print($"{_t:F1} s  {_r.Stat()}");
    }
    (Vector3, float) Where(Act a, float al)
    {
        Vector3 L(float x0, float y0, float z0, float x1, float y1, float z1) => new Vector3(x0, y0, z0).Lerp(new Vector3(x1, y1, z1), al);
        foreach (var (p, i) in _q0.Vehs.Select((p, i) => (p, i))) if (p.Un == a.Un) { var q = _q1.Vehs[i]; return (L(p.X, p.Y, p.Z, q.X, q.Y, q.Z), q.Dir); }
        foreach (var (p, i) in _q0.Guns.Select((p, i) => (p, i))) if (p.Un == a.Un) { var q = _q1.Guns[i]; return (L(p.X, p.Y, p.Z, q.X, q.Y, q.Z), q.Dir); }
        foreach (var (p, i) in _q0.Planes.Select((p, i) => (p, i))) if (p.Un == a.Un) { var q = _q1.Planes[i]; return (L(p.X, p.Y, p.Z, q.X, q.Y, q.Z), q.H); }
        for (int i = 0; i < _q0.NFly; i++) if (_q0.Fly[i].Un == a.Un) { var q = _q1.Fly[i]; return (Stage.G(q.Pp + (q.P - q.Pp) * al), MathF.Atan2(q.V.X, q.V.Z)); } return default;
    }

    // 走走停停：12 秒一轮，2.5 秒起步、匀速到 6 秒、1 秒刹住
    static (float s, float v) Prof(float t, float v) { float n = MathF.Floor(t / 12), u = t - n * 12, one = v * (1.25f + 3.5f + .5f); return u < 2.5f ? (n * one + v * u * u / 5, v * u / 2.5f) : u < 6 ? (n * one + v * (1.25f + u - 2.5f), v) : u < 7 ? (n * one + v * (4.75f + (u - 6) - (u - 6) * (u - 6) / 2), v * (7 - u)) : (n * one, 0); }
    static float Shot(float t, float per, float ph) { float n = MathF.Floor((t - ph) / per); return n < 0 ? -99 : ph + n * per; }

    void Fill(Snap q, float t)
    {
        q.T = t; q.U = q.U.Length == _u.Count ? q.U : new USnap[_u.Count]; q.Guns.Clear(); q.Vehs.Clear(); q.Planes.Clear(); if (q.Fly.Length == 0) q.Fly = new Flying[Math.Max(1, _a.Count(a => a.T == 's'))]; q.NFly = 0; for (int i = 0; i < _u.Count; i++) q.U[i] = new USnap { N = _u[i].N, N0 = _u[i].N, Tgt = -1, RideIn = _u[i].RideIn, LastHit = -99, Veh = -1, GunO = q.Guns.Count, AirO = q.Planes.Count, SeenBy = 255 };
        foreach (var a in _a)
        {
            ref var u = ref q.U[a.Un]; float h = a.H, x = a.X, z = a.Z; switch (a.T)
            {
                case 'v':
                    {
                        float v = a.V, sL = 0, sR = 0; if (a.Mode == "go") { float w = v / a.R; h = a.H + w * t; x += a.R * (MathF.Cos(a.H) - MathF.Cos(h)); z += a.R * (MathF.Sin(h) - MathF.Sin(a.H)); sL = v * t * (1 - a.D.Wid / 2 / a.R); sR = v * t * (1 + a.D.Wid / 2 / a.R); }
                        else if (a.Mode == "run") { (float s, v) = Prof(t + a.Ph, v); x += MathF.Sin(h) * s; z += MathF.Cos(h) * s; sL = sR = s; } else v = 0;
                        bool dead = a.Mode is "dead" or "burn" or "cool" or "toss" && t >= 1, fire = dead && a.Mode != "dead";
                        bool toss = a.Mode == "toss" && t >= 1.2f;
                        float soot = toss || dead && a.Mode == "cool" ? 1 : fire ? MathF.Min(1, .4f + (t - 1) * .02f) : 0;
                        var g = new VSnap { Un = a.Un, Key = a.Key, X = x, Z = z, Y = _s.Ground.Y(x, z), Dir = h, Sp = v, OdoL = sL, OdoR = sR, Hp = dead ? 0 : a.Mode is "hit" ? .5f : 1, Dead = dead, DeadT = dead ? 1 : -1, FireT = fire ? 1 : -1, Burning = fire && a.Mode != "cool" && t < 120, Soot = soot, TossT = toss ? 1.2f : -1, Immobile = a.Mode is "brk" or "brr", TrackL = (byte)(a.Mode == "brk" ? 2 : 0), TrackR = (byte)(a.Mode == "brr" ? 2 : 0) };
                        for (int i = 0; i < 8; i++) { g.Tur[i] = a.Mode is "go" or "fire" or "run" ? .5f * MathF.Sin(t * .35f + a.Ph + i) : _m.Num("tur", 0); g.El[i] = _m.Num("gun", .04f); g.ShotT[i] = a.Mode == "fire" ? Shot(t, i < a.D.W.Length && a.D.W[i].K == 'm' ? .12f : 4, a.Ph % 2 + i * .7f) : -99; }
                        u.Veh = q.Vehs.Count; q.Vehs.Add(g); u.Danger = a.Mode is "hit"; break;
                    }
                case 'g':
                    {
                        float v = a.V, s = 0, w = v / a.R; bool lim = a.Mode == "limb" && a.Tow != null, set = a.Mode is "fire" or "aa" or "dead", mv = a.Mode is "limb" or "push"; float tt = t, back = 0; if (a.Mode == "cyc") { lim = t < 14 || t > 34; tt = MathF.Min(t, 12) + MathF.Max(0, t - 37); set = t > 16 && t < 32; mv = t < 12 || t > 37; } if (a.Mode is "limb" or "push" or "cyc") s = v * tt;
                        // 挂着走时炮口朝后，走的方向是 h + π
                        float tr = a.H + w * tt; if (s != 0 || mv) { x += a.R * (MathF.Cos(a.H) - MathF.Cos(tr)); z += a.R * (MathF.Sin(tr) - MathF.Sin(a.H)); h = tr; } if (a.Mode is "limb" or "cyc") { h = tr + MathF.PI; back = -1; } else back = 1;
                        if (a.Mode == "aa") h = a.H + t * .3f; float per = a.K.Mg ? .1f : _m.Num("per", 5); q.Guns.Add(new GSnap { Un = a.Un, Model = a.Key, X = x, Z = z, Y = _s.Ground.Y(x, z), Dir = h, Pitch = a.Mode == "aa" ? .7f + .3f * MathF.Sin(t * .4f) : _m.Num("gun", 0), T0 = set && a.Mode != "dead" ? Shot(t, per, a.Ph % 2 + (a.Mode == "cyc" ? 17 : 0)) : -99, Odo = s * back, Crew = 6, Set = set, Limbered = lim, Moving = mv, Dead = a.Mode == "dead" }); u.GunN = 1; break;
                    }
                case 'a':
                    {
                        var P = a.P; float v = a.V, R = MathF.Max(P.Hel ? 60 : 120, v * v / (9.8f * .7f)), y = P.Hel ? 14 : 45, p = 0, r = 0, rot = 1, y0, shot = -99, dt = -1; uint cut = 0; bool dead = false, gone = false; if (a.Mode == "fly") { float w = v / R; h = a.H + w * t; x += R * (MathF.Cos(a.H) - MathF.Cos(h)); z += R * (MathF.Sin(h) - MathF.Sin(a.H)); r = MathF.Atan(v * w / 9.81f); if (P.Hel) p = -.08f; shot = Shot(t, .1f, 0); }
                        else if (a.Mode == "pass") { float s = v * (t - _m.Num("mid", 5)); x += MathF.Sin(h) * s; z += MathF.Cos(h) * s; } else if (a.Mode == "land") { y = MathF.Max(0, 14 - t * 1.6f); v = 0; rot = y > 0 ? 1 : MathF.Max(0, 1 - (t - 9) / 12); } else if (a.Mode.StartsWith("cut")) { dt = 2; dead = t >= dt; float e = MathF.Max(0, t - dt); cut = dead ? uint.Parse(a.Mode[3..]) : 0; float s = v * .35f * t; x += MathF.Sin(h) * s; z += MathF.Cos(h) * s; y = MathF.Max(0, y - 4.2f * e * e); p = y > 0 ? -.25f * MathF.Min(e, 3) : .02f; r = y > 0 ? .9f * e : 0; } else if (a.Mode == "crash") { dt = .5f; dead = true; y = 0; p = .05f; r = .12f; v = 0; } else v = 0;
                        y0 = _s.Ground.Y(x, z); q.Planes.Add(new PSnap { Un = a.Un, Key = a.Key, X = x, Y = y0 + y + (y < 1 ? 0 : 0), Z = z, H = h, P = p, R = r, V = v, Rotor = rot, ShotT = shot, DeadT = dt, Dead = dead, Burning = dead, Gone = gone, Gear = y < 5, Cut = cut, Bombs = 4, Rockets = 8 }); u.AirN = 1; break;
                    }
                case 's':
                    {
                        float R = 9, w = .5f; h = a.H + w * t; var p1 = P(t); var p0 = P(t - C.DT); System.Numerics.Vector3 P(float e) { float c = a.H + w * e; float X = a.X + R * (MathF.Cos(a.H) - MathF.Cos(c)), Z = a.Z + R * (MathF.Sin(c) - MathF.Sin(a.H)); return new(X, _s.Ground.Y(a.X, a.Z) + 2.5f + .6f * MathF.Sin(e * .8f), Z); } q.Fly[q.NFly++] = new Flying { P = p1, Pp = p0, V = (p1 - p0) / C.DT * 8, Ammo = (short)a.Am.Id, Id = a.Un, Un = a.Un, State = 1, T0 = 0 }; break;
                    }
            }
        }
    }

    // 挨打和殉爆是事件，不在快照里
    void Events(Stage s, Act a, float t0, float t1)
    {
        if (a.T != 'v') return; bool At(float t) => t0 < t && t1 >= t; if (a.Mode == "toss" && At(1.2f)) s.Events.Add(new Ev { T = EvT.Cookoff, A = a.Un, G = 1, Time = 1.2f }); if (a.Mode is not ("hit" or "dead")) return;
        for (int i = 0; i < 40; i++) if (At(1 + i * .1f))
            {
                var rn = new Random(i * 7 + a.Un); float f = rn.NextSingle(), g = rn.NextSingle(), side = i % 4 == 3 ? 0 : i % 2 == 0 ? 1 : -1; var m = M34.Pose(a.X, s.Ground.Y(a.X, a.Z), a.Z, a.H); var p = side != 0 ? m.Pt(side * a.D.Wid / 2, .5f + f * (a.D.Hgt - .6f), (g - .5f) * a.D.Len * .8f) : m.Pt((g - .5f) * a.D.Wid * .8f, .5f + f * (a.D.Hgt - .6f), a.D.Len / 2); var d = m.Vec(side != 0 ? new Vector3(-side, -.05f, .3f * (f - .5f)) : new Vector3(0, -.05f, -1)); int kind = i % 5; var ck = kind == 1 ? Contact2.Jet : kind == 2 ? Contact2.Fragment : Contact2.Shot; var am = Ammo(q => q.Kind == ck && q.Id > 0, new AmmoDef { Kind = ck });
                s.Events.Add(new Ev { T = kind is 0 or 1 ? EvT.HullPen : EvT.HullHit, A = a.Un, P = Stage.N(p), V = Stage.N(d * 600), C = am.Id, F = kind == 4 ? 7.9f : kind == 3 ? 37 : 75, Time = t1 });
            }
    }

    // 士兵部件没写好之前，照 Seats 把人和马画出来检查位置。排在 RigPart 后面
    sealed class After : IPart { public RigDrive D; public void Prepare(Stage s) { } public void Load(Stage s) { } public void Frame(Stage s) => D.People(); public void Unload(Stage s) { } }
    void People()
    {
        _men.Begin(); _know ??= _u.SelectMany(q => RigPart.Men(q.K)).Concat(_u.Where(q => q.RideIn >= 0).Select(q => q.K.Model)).ToHashSet(); foreach (var q in _r.Seats)
        {
            var key = q.Kind; if (!_kv.TryGetValue(key, out var kv))
            {
                if (_know.Add(key)) GD.PrintErr($"座位上的 {key} 不在 RigPart.Men 里");
                bool drv = key.EndsWith("@drv"); var name = drv ? key[..^4] : key; if (!_kw.TryGetValue(name, out var t)) _kw[name] = t = Assets.Kind(name); if (!t.IsCompletedSuccessfully) { if (t.IsFaulted && _flat++ < 5) GD.PrintErr($"座位上的人 {key}: {t.Exception.InnerException.Message}"); continue; }
                var set = drv ? Assets.Anims["drv"] : Assets.Anims[t.Result.U.Set]; if (drv) foreach (var mt in new[] { t.Result.MatNear, t.Result.MatMid, t.Result.MatFar }) RenderingServer.MaterialSetParam(mt, "bn", set.Tex); _kv[key] = kv = (_men.Add(t.Result), set);
            }
            if (q.Set != kv.a.Name || !kv.a.Clips.TryGetValue(q.Clip, out var c)) { if (_flat++ < 12) GD.PrintErr($"座位 {key}：动作组 {q.Set}（包里是 {kv.a.Name}）没有动作 {q.Clip}"); continue; }
            float fr = q.T / MathF.Max(.01f, c.T) * c.N; fr = c.Loop ? fr - MathF.Floor(fr / c.N) * c.N : Math.Clamp(fr, 0, c.N - 1); int f0 = Math.Min((int)fr, c.N - 1), f1 = c.Loop ? (f0 + 1) % c.N : Math.Min(f0 + 1, c.N - 1); float d = q.M.O.DistanceTo(_s.Eye); int l = d < 14 ? 0 : d < 30 ? 1 : d < 60 ? 2 : d < 140 ? 3 : d < 340 ? 4 : 5; var m = q.M.Scaled(q.Scale == 0 ? 1 : q.Scale);
            void Put(Batch b) { b.Reserve(b.N + 1); ref var i = ref b.Add(); i = default; i.Xx = m.Xx; i.Yx = m.Yx; i.Zx = m.Zx; i.Ox = m.Ox; i.Xy = m.Xy; i.Yy = m.Yy; i.Zy = m.Zy; i.Oy = m.Oy; i.Xz = m.Xz; i.Yz = m.Yz; i.Zz = m.Zz; i.Oz = m.Oz; i.F0 = c.S + f0; i.F1 = c.S + f1; i.Mix = fr - f0; i.Tag = q.Look; i.Cut = q.Cut; }
            Put(kv.v.View[kv.v.A.Pick(l)]); if (d < 200 && kv.v.Shade[d < 28 ? 0 : d < 85 ? 1 : d < 230 ? 2 : 3] is { } sh) Put(sh);
        }
        _men.Flush();
    }
}
