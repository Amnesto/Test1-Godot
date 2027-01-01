using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 士兵部件的演示：真的开一仗，脑子换成照本子走的，走正式的快照和插值。
//   dev=TroopScene a=fr_line:120 b=br_line:120 play=line            两队列：行进、齐射、冲锋、白刃、溃散
//   dev=TroopScene a=wb_rif b=wd_rif play=squad                     两个班：跃进、卧倒、匍匐、射击、装弹、投弹、边走边打、白刃
//   play=contact 使用实际的队列、寻敌和碰撞。甲方各队攻击乙方第一队，加 counter=1 双方相向冲锋。
//   play=still 站着不动；play=march 一直往前走；play=gun 炮组；play=dead 全倒下；a=兵种*队数:人数,…
//   play=trench 两个班进战壕（地图要有战壕，at 自动挑最长的那条）：壕沿上走、跳下去、沿壕走、站着和蹲着打
//   play=kit 按固定间距排齐，不做随机散开。用实际编制和持枪动作检视军服。
//   play=row ks=兵种,兵种;第二排 spacing=1.2 gap=240 clip=idle yaw=0 不管模拟，任意兵种包各摆一个站一排，看样子用
//   play=seat 别的部件交来的人和马（Extras）：拉炮的马、骑在马上的驭手、坐着和站着只露上半身的乘员；mark=1 在每队头 24 个人的枪口插一根红针，核对 Muzzle
//   at=x,z 地点；t=秒 先走到这一刻；seq=秒@镜头@看哪@第几队;… 依次截图存成 out_序号.png；镜头坐标相对地点的地面，写了第几队就相对那队的队心，它往哪走跟到哪
public sealed class TroopScene : IDev
{
    Main _m; Stage _s; SimHost _h; Vector3 _o; readonly List<(float t, Vector3 c, Vector3 l, int u)> _seq = []; int _si, _hold; string _out; double _load; bool _bench; int _frames;

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public void Start(Main m)
    {
        _m = m; var db = GameDb.Get; var info = Skirmish.Map(m.Arg("map", "m095")); var set = new BattleSetup { MapFile = info.Path, Title = "演示", Seed = (uint)m.Num("seed", 3), TimeLimit = 1e6f }; var at = m.Arg("at", "0,0").Split(',').Select(F).ToArray(); string play = m.Arg("play", "line"); float gap = m.Num("gap", play is "squad" ? 70 : 90);
        for (int f = 0; f < 2; f++)
        {
            var list = m.Arg(f == 0 ? "a" : "b", f == 0 ? "fr_line" : "br_line"); if (list == "-") continue; float dir = f == 0 ? MathF.PI : 0, z0 = f == 0 ? gap / 2 : -gap / 2, x = 0, row = 0; var P = Skirmish.Palette[f]; FactionSetup fs = null; var us = new List<(UnitSetup u, float w)>();
            foreach (var s in list.Split(',')) { var p = s.Split(':'); var q = p[0].Split('*'); if (!db.Kind.TryGetValue(q[0], out var k)) { GD.PrintErr("没有这个兵种 " + q[0]); m.GetTree().Quit(2); return; } int c = q.Length > 1 ? int.Parse(q[1]) : 1, men = p.Length > 1 ? int.Parse(p[1]) : k.Men; fs ??= new FactionSetup { Nation = db.Nat.ContainsKey(k.Nat ?? "") ? k.Nat : "fr", Era = k.Eras.FirstOrDefault() ?? (k.Modern ? "ww" : "nap"), Name = f == 0 ? "甲" : "乙", R = P.r, G = P.g, B = P.b, HomeDir = dir, HomeX = at[0], HomeZ = at[1] + z0 * 6 }; for (int i = 0; i < c; i++) us.Add((new UnitSetup { Kind = k.Id, Men = men, Dir = dir, Form = k.Modern ? Form.Loose : m.Args.ContainsKey("skirm") ? Form.Skirm : k.Cls == Cls.Art ? Form.Battery : Form.Line }, Script.Width(k, men))); }
            float side = f == 0 ? 1 : -1; int per = (int)m.Num("per", 8); for (int i = 0; i < us.Count; i += per) { var g = us.Skip(i).Take(per).ToArray(); float w = g.Sum(q => q.w + 4) - 4; x = -w / 2; foreach (var (u, uw) in g) { u.X = at[0] + x + uw / 2; u.Z = at[1] + z0 + row * side; x += uw + 4; fs.Units.Add(u); } row += m.Num("rows", 14); }
            set.Factions.Add(fs);
        }
        Script.Play = play;
        if (play != "contact") Battle.Brains.Insert(0, (b, u) => new Script(b, u));
        var bt = new Battle(set);
        if (play == "contact")
        {
            foreach (var f in bt.Fac) f.Cmd = null;
            int target = bt.Units.First(u => u.Fac == 1).Id;
            foreach (var u in bt.Units)
                if (u.Fac == 0 || m.Args.ContainsKey("counter"))
                    bt.Cmd(u, Order.Attack(u.Fac == 0 ? target : 0, true, true));
        }
        float warm = m.Num("t", 0); if (play == "trench") { var tr = bt.L.D.Trenches.Where(q => q.Dug > .5f).OrderByDescending(q => q.L.Len).First(); Script.Line0 = tr.L; bool Open(float s) { for (float q = -18; q <= 26; q++) { Script.On(s + q, out var a, out var c, out _, out _); if (bt.L.Deep(a, c) < 1.2f) return false; } return true; } Script.Mid = Enumerable.Range(0, (int)tr.L.Len).Select(q => (float)q).Where(q => q > 20 && q < tr.L.Len - 28 && Open(q)).OrderBy(q => MathF.Abs(q - tr.L.Len / 2)).First(); Script.On(Script.Mid, out at[0], out at[1], out _, out _); GD.Print($"战壕 {tr.K} 长 {tr.L.Len:F0} 米，在 {at[0]:F0},{at[1]:F0}，深 {bt.L.Deep(at[0], at[1]):F2} 米"); } while (bt.T < warm) bt.Step();
        _h = new SimHost(bt) { Speed = m.Num("speed", 1) }; _s = new Stage { Root = m, Scenario = m.GetWorld3D().Scenario, Cam = m.Cam, SeeAll = true, Shot = m.Args.ContainsKey("shot") }; _s.Q.Level = (int)m.Num("q", 2); _s.Rain = m.Num("rain", 0); _s.Snow = m.Num("snow", 0); _s.Add(new TroopPart()); m.TreeExiting += () => { _s?.Close(); _s = null; };
        _s.Open(_h); _o = new Vector3(at[0], _s.Ground.Y(at[0], at[1]), at[1]); Env(m, at[0], at[1]); var sw = System.Diagnostics.Stopwatch.StartNew(); _s.Prepare(); long t1 = sw.ElapsedMilliseconds; _s.LoadAll(); _load = sw.Elapsed.TotalMilliseconds; GD.Print($"{bt.M.N} 人 {bt.Units.Count} 队；读取 {t1} ms，上传 {_load - t1:F0} ms");
        if (m.Args.TryGetValue("seq", out var sq)) foreach (var s in sq.Split(';')) { var p = s.Split('@'); _seq.Add((F(p[0]), Main.Vec(p[1]), Main.Vec(p[2]), p.Length > 3 ? int.Parse(p[3]) : -1)); } _out = m.Arg("out", null); _bench = m.Args.ContainsKey("bench"); if (_seq.Count > 0) { _s.Shot = true; Aim(_seq[0].c, _seq[0].l, _seq[0].u); } else if (m.Args.TryGetValue("cam", out var cc)) Aim(Main.Vec(cc), Main.Vec(m.Arg("look", "0,1,0")));
    }
    void Aim(Vector3 c, Vector3 l, int u = -1) { var o = _o; if (u >= 0) { ref var q = ref _s.B.U[u]; o = new Vector3(q.X, _s.Ground.Y(q.X, q.Z), q.Z); } var p = o + c; p.Y = MathF.Max(p.Y, _s.Ground.Y(p.X, p.Z) + .3f); _m.Cam.LookAtFromPosition(p, o + l); }

    void Env(Main m, float x0, float z0)
    {
        float hour = m.Num("dim", 1); m.AddChild(new DirectionalLight3D { Name = "Sun", Basis = Basis.LookingAt(-_s.Sun, Vector3.Up), LightEnergy = .923f * 3.05f * hour, LightColor = new Color(1, .911f, .770f).LinearToSrgb(), LightSpecular = .345f, ShadowEnabled = true, DirectionalShadowMaxDistance = 520, DirectionalShadowSplit1 = .05f, DirectionalShadowSplit2 = .15f, DirectionalShadowSplit3 = .42f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowBlendSplits = true, LightAngularDistance = 0, ShadowBias = .06f, ShadowNormalBias = 1.2f, ShadowBlur = 1.1f }); RenderingServer.DirectionalShadowAtlasSetSize(_s.Q.ShadowSize, false); RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftMedium);
        Color C3(float r, float g, float b) => new Color(r, g, b).LinearToSrgb(); m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = C3(.34f, .45f, .68f), SkyHorizonColor = C3(.52f, .56f, .62f), GroundHorizonColor = C3(.40f, .40f, .38f), GroundBottomColor = C3(.13f, .11f, .08f), SkyEnergyMultiplier = 1, GroundEnergyMultiplier = 1, SunAngleMax = 0 } }, TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.0f, SsaoEnabled = _s.Q.Ssao, AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 1 } });
        const int n = 260; const float st = .8f; var P = new Vector3[(n + 1) * (n + 1)]; var N = new Vector3[P.Length]; var C = new Color[P.Length]; var I = new int[n * n * 6]; var ns = new FastNoiseLite { Frequency = .11f, Seed = 4 }; int o = 0; for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { float x = x0 + (i - n / 2) * st, z = z0 + (j - n / 2) * st; int k = j * (n + 1) + i; P[k] = new Vector3(x, _s.Ground.Y(x, z), z); N[k] = Stage.G(_s.Ground.Normal(x, z)); float q = ns.GetNoise2D(x, z) * .5f + .5f, r = ns.GetNoise2D(x * 9, z * 9) * .5f + .5f; C[k] = new Color(.10f + .07f * q, .115f + .035f * r + .02f * q, .045f + .03f * q).LinearToSrgb() * (.8f + .4f * r); }
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; I[o++] = a; I[o++] = a + 1; I[o++] = a + n + 1; I[o++] = a + 1; I[o++] = a + n + 2; I[o++] = a + n + 1; } using var ar = new Godot.Collections.Array(); ar.Resize((int)Mesh.ArrayType.Max); ar[(int)Mesh.ArrayType.Vertex] = P; ar[(int)Mesh.ArrayType.Normal] = N; ar[(int)Mesh.ArrayType.Color] = C; ar[(int)Mesh.ArrayType.Index] = I; var am = new ArrayMesh(); am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, ar); m.AddChild(new MeshInstance3D { Mesh = am, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, MetallicSpecular = .2f } });
    }

    public void Frame(double dt)
    {
        if (_s == null) return; if (_seq.Count == 0) { Go(dt); _frames++; if (_bench && _frames % 240 == 0) Tell(); return; }
        // 截图：按固定步长往前推，到点了停下来等几帧（着色器编译、抗锯齿）再存
        var (t, c, l, u) = _seq[_si]; Aim(c, l, u); if (_s.T < t) { for (int k = 0; k < 6 && _s.T < t; k++) { while (_h.Alpha >= 1) { _h.Frame(0); System.Threading.Thread.Sleep(0); } Go(1 / 60.0); } _hold = 0; return; }
        Go(0); if (++_hold < (_si == 0 ? 40 : 12)) return; if (_out != null) { var f = $"{_out}_{_si}.png"; _m.GetViewport().GetTexture().GetImage().SavePng(f); GD.Print($"{f}  时刻 {_s.T:F2}"); Tell(); } _hold = 0; if (++_si >= _seq.Count) { _seq.Clear(); _m.GetTree().Quit(); }
    }
    void Go(double dt) { var p = _s.Part<TroopPart>(); if (Script.Play == "seat") Seats(p.Extras); if (Script.Play == "row") Row(p.Extras); _s.Frame(dt); if (_m.Args.ContainsKey("mark")) Marks(p); }
    void Seats(List<TroopPart.Extra> L)
    {
        float t = _s.T; void Put(float x, float z, float y, float d, string k, string c, float look, byte cut = 0, bool secs = true, bool dead = false) { float X = _o.X + x, Z = _o.Z + z; L.Add(new TroopPart.Extra(new Transform3D(new Basis(Vector3.Up, d), new Vector3(X, _s.Ground.Y(X, Z) + y, Z)), k, c, secs ? t : t / 2 + look) { Secs = secs, Look = look, Cut = cut, Dead = dead }); }
        for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -.56f : .56f, z = i < 2 ? 0 : 2.75f; Put(x, z, 0, 0, i % 2 == 0 ? "dh_n" : "dh_o", "walk", .1f + i * .2f, 0, false); if (i % 2 == 0) Put(x, z, 0, 0, "fr_art@drv", "walk", .1f + i * .2f, 0, false); }
        Put(3, 0, .5f, 0, "wb_tnk", "gsit", .3f, 1); Put(4.2f, 0, .5f, 0, "wd_tnk", "mgS", .6f, 2); Put(5.4f, 0, 0, 0, "wb_tnk", "idle", .8f); Put(7, 0, 0, 0, "wd_tnk", "dieF", .4f, 0, true, true);
    }
    // play=row：把任意兵种各摆一个站成一排，ks=兵种,兵种;第二排…，gap 间隔米，clip 动作，yaw 转多少弧度
    void Row(List<TroopPart.Extra> L)
    {
        float g = _m.Num("spacing", _m.Num("gap", 1.2f)), yaw = _m.Num("yaw", 0); string clip = _m.Arg("clip", "idle"); var rows = _m.Arg("ks", "fr_line").Split(';'); for (int j = 0; j < rows.Length; j++) { var ks = rows[j].Split(','); for (int i = 0; i < ks.Length; i++) { float X = _o.X + (i - (ks.Length - 1) / 2f) * g, Z = _o.Z - j * _m.Num("deep", 2.4f); L.Add(new TroopPart.Extra(new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(X, _s.Ground.Y(X, Z), Z)), ks[i], clip, .3f + i * .13f) { Secs = true, Look = .07f + i * .11f % .9f }); } }
    }
    MeshInstance3D[] _pin;
    void Marks(TroopPart p)
    {
        if (_pin == null) { var me = new CylinderMesh { TopRadius = .004f, BottomRadius = .004f, Height = .3f, RadialSegments = 6, Material = new StandardMaterial3D { AlbedoColor = Colors.Red, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } }; _pin = _s.Units.SelectMany(u => Enumerable.Range(0, Math.Min(24, u.N0))).Select(_ => new MeshInstance3D { Mesh = me }).ToArray(); foreach (var q in _pin) _m.AddChild(q); }
        int k = 0; foreach (var u in _s.Units) for (int i = 0; i < Math.Min(24, u.N0); i++) { var (o, d) = p.Muzzle(u.O + i); if (d.LengthSquared() < .5f) d = Vector3.Up; var x = d.Cross(Mathf.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized(); _pin[k++].Transform = new Transform3D(new Basis(x, d, x.Cross(d)), o + d * .15f); }
    }
    void Tell() { var p = _s.Part<TroopPart>(); var s = p.Stat; GD.Print($"画着 {s.Men} 人，躺着不动 {s.Still}，三角 {s.Tris / 1e6:F2} M，距离系数 {s.Scale:F2}"); }

    // 照本子走的编队
    sealed class Script(Battle b, Unit u) : Brain(b, u)
    {
        public static string Play; float _z0, _dir; int _files, _ranks; float[] _a, _b, _tz; int _kill; bool Mod => U.K.Modern; Unit Foe => B.Units.FirstOrDefault(q => q.Fac != U.Fac && MathF.Abs(q.X - U.X) < 60 && q.N > 0) ?? B.Units.FirstOrDefault(q => q.Fac != U.Fac && q.N > 0);
        static (float x, float z) Gap(Kind k) => k.Modern ? (3.4f, 3.2f) : k.Big != BigK.No ? (7.5f, 9) : k.Horse ? (1.15f, 3.0f) : (.62f, k.Ranks > 6 ? 1.0f : .85f);
        static int Files(Kind k, int n) => k.Modern ? n : k.Cls == Cls.Gen ? 5 : k.Big != BigK.No ? n : Math.Max(1, (int)MathF.Ceiling(n / (float)Math.Max(1, k.Horse ? 2 : k.Ranks)));
        public static float Width(Kind k, int n) => k.Cls == Cls.Art ? MathF.Max(1, n / 6) * 11 : Files(k, n) * Gap(k).x;
        public override void Deploy()
        {
            _z0 = U.Z; _dir = U.Dir; int n = U.N0; _a = new float[n]; _b = new float[n]; _tz = new float[n]; var g = Gap(U.K); _files = Files(U.K, n); _ranks = (n + _files - 1) / _files; U.Files = _files; U.Ranks = _ranks; U.Hw = _files * g.x / 2; U.Hd = MathF.Max(.5f, (_ranks - 1) * g.z / 2);
            for (int i = 0; i < n; i++) { int r = i / _files, f = i % _files; float rn = B.M.Rnd[U.O + i]; _a[i] = (f - (Math.Min(_files, n - r * _files) - 1) / 2f) * g.x + (Mod ? (rn - .5f) * 1.6f : 0); _b[i] = U.Hd - r * g.z + (Mod ? (rn * 7 % 1 - .5f) * 3 : 0); if (Play == "kit") { _a[i] = (f - (n - 1) / 2f) * 1.24f; _b[i] = 0; } int m = U.O + i; U.Spot(_a[i], _b[i], out B.M.X[m], out B.M.Z[m]); B.M.Mnt[m] = U.Big == BigK.Elephant ? Mount.Elephant : U.Big == BigK.Chariot ? Mount.Chariot : U.Horse ? Mount.Horse : Mount.Foot; }
            if (U.Cls == Cls.Art && U.K.GunKey != null) { int c = Mod ? 1 : Math.Max(1, n / 6); U.Guns = new GunPiece[c]; for (int k = 0; k < c; k++) { var q = U.Guns[k] = new GunPiece { Model = U.K.GunKey, Dir = U.Dir, Set = true, Crew = 6 }; U.Spot((k - (c - 1) / 2f) * 11, 0, out q.X, out q.Z); q.Y = B.L.Y(q.X, q.Z); q.Px = q.X; q.Py = q.Y; q.Pz = q.Z; q.Pdir = q.Dir; q.Tm = 3 + k; } for (int i = 0; i < n; i++) { int k = Math.Min(c - 1, i / 6); _a[i] = (k - (c - 1) / 2f) * 11 + (i % 6 - 2.5f) * .8f; _b[i] = -3; U.Spot(_a[i], _b[i], out B.M.X[U.O + i], out B.M.Z[U.O + i]); } }
        }
        public override bool Cmd(in Order o) => false;
        float T => B.T; float Go(float v) { float s = MathF.Sin(_dir), c = MathF.Cos(_dir); U.X += s * v * C.DT; U.Z += c * v * C.DT; return v; }
        void Kill(Cause c, float push, int n = 1) { var f = Foe; for (int k = 0; k < n && U.N > 1; k++) { var r = B.Rng(U.Id * 1000 + _kill++, Use.Misc); int i = -1; for (int q = 0; q < 40; q++) { int j = U.O + r.I(U.N0); if (B.M.Alive[j] != 0) { i = j; break; } } if (i >= 0) B.Hurt(i, r.P(.8f) ? Outcome.Dead : r.P(.5f) ? Outcome.Wounded : Outcome.Stunned, c, -1, f?.Id ?? -1, (byte)(1 - U.Fac), B.M.X[i] + (r.F() - .5f) * 6 + MathF.Sin(_dir) * 20, B.M.Z[i] + MathF.Cos(_dir) * 20, Zone.Thorax, push); } }
        static bool Each(float t, float p) => MathF.Floor(t / p) != MathF.Floor((t - C.DT) / p);
        float _v;
        public override void Think()
        {
            float t = T, v = 0; U.Tgt = Foe; U.TgtD = U.Tgt == null ? 999 : M0.Hyp(U.Tgt.X - U.X, U.Tgt.Z - U.Z); U.CanFire = false; U.Engaged = 0; U.Charge = U.Run = false; if (U.State == UState.Rout) { _v = v = Go(-3.5f); U.Speed = 3.5f; U.Still = 0; return; }
            if (U.Guns != null) { U.CanFire = true; foreach (var g in U.Guns) { g.Tm -= C.DT; if (g.Tm <= 0) { g.T0 = T; g.Tm = MathF.Max(4, U.K.Reload); B.Say(new Ev { T = EvT.Gun, A = U.Id, B = Array.IndexOf(U.Guns, g), P = new(g.X, g.Y + 1, g.Z) }); } } }
            else switch (Play)
                {
                    case "march": v = Go(U.Horse || U.Big != BigK.No ? MathF.Min(8.5f, t * .55f) : MathF.Min(3.6f, .6f + t * .22f)); break;
                    case "dead": if (t > .5f && Each(t, .1f)) { Kill(new[] { Cause.Bullet, Cause.Melee, Cause.Ball, Cause.Blast, Cause.Fire, Cause.Arrow }[_kill % 6], _kill % 5 == 0 ? 7 : 1.5f, Math.Max(1, U.N0 / 60)); } break;
                    case "line": Line(t, ref v); break;
                    case "squad" or "trench": { float sx = 0, sz = 0; int c = 0; for (int i = U.O; i < U.O + U.N0; i++) if (B.M.Alive[i] != 0) { sx += B.M.X[i]; sz += B.M.Z[i]; c++; } if (c > 0) { v = M0.Hyp(sx / c - U.X, sz / c - U.Z) / C.DT; U.X = sx / c; U.Z = sz / c; } } if (Play == "trench") break; if (t > 24 && t < 34 && Each(t + U.Id, 2.2f)) Kill(Cause.Bullet, 1); if (t > 40 && Each(t, 3)) Kill(Cause.Melee, 1.5f); if (t > 40) { U.Engaged = 1; if (U.Fac == 0) U.Charge = t < 44; } break;
                }
            U.Speed += (v - U.Speed) * .2f; _v = v; U.Still = U.Speed < .2f ? U.Still + C.DT : 0;
        }
        // 0 站着 3 行进 13 跑步 16 停 18 举枪齐射、装填 40 甲队冲锋 47 白刃 62 乙队溃散、甲队欢呼
        void Line(float t, ref float v)
        {
            bool cav = U.Horse || U.Big != BigK.No, big = U.Big != BigK.No; if (t is > 3 and < 13) v = Go(cav ? 1.7f : 1.45f); else if (t is >= 13 and < 16) { U.Run = true; v = Go(cav ? 4.2f : 2.6f); } else if (t < 40) { U.CanFire = true; if (t > 20.5f && Each(t + U.Id * .3f, 1.1f)) Kill(t > 32 && _kill % 4 == 0 ? Cause.Ball : Cause.Bullet, t > 32 && _kill % 4 == 0 ? 7 : 1.2f, 1 + U.N0 / 90); }
            else if (t < 62) { var f = U.Tgt; float d = f == null ? 99 : MathF.Abs(f.Z - U.Z) - U.Hd - f.Hd; if (d > .9f) { if (U.Fac == 0) { U.Run = U.Charge = true; v = Go(cav ? MathF.Min(8.2f, 2 + (t - 40) * 2) : 3.9f); } } else { U.Engaged = 1; if (Each(t + U.Id * .4f, .8f)) Kill(Cause.Melee, 1.5f, 1 + U.N0 / 150); } }
            else if (U.Fac == 1 && !big) { U.State = UState.Rout; B.Say(new Ev { T = EvT.Break, A = U.Id }); }
        }
        public override void Men()
        {
            var M = B.M; float t = T; for (int k = 0; k < U.N0; k++)
            {
                int i = U.O + k; if (M.Alive[i] == 0) continue; float rn = M.Rnd[i]; if (M.Stun[i] > t) { M.V[i] = 0; continue; }
                if (Mod && U.Guns == null) { if (Play == "trench") Dug(k, i, rn, t); else Squad(k, i, rn, t); continue; }
                U.Spot(_a[k], _b[k], out float x, out float z); if (U.State == UState.Rout) { M.Dir[i] = M0.To(M.Dir[i], _dir + MathF.PI + (rn - .5f) * .8f, 4 * C.DT); x += MathF.Cos(_dir) * (rn - .5f) * 6; z += (rn * 13 % 1 - .5f) * 10; }
                float dx = x - M.X[i], dz = z - M.Z[i], d = M0.Hyp(dx, dz), max = MathF.Max(1.2f, MathF.Abs(_v) * 1.25f + .4f), go = MathF.Min(d, max * C.DT); if (d > .01f) { M.X[i] += dx / d * go; M.Z[i] += dz / d * go; } M.V[i] = go / C.DT; if (U.State == UState.Rout) { M.Set(i, Do.Run, t); continue; }
                if (U.Guns != null) { M.Set(i, Do.Idle, t); continue; } if (Play == "march") { M.Set(i, Do.March, t); continue; } if (Play is "kit" or "still" or "dead") { M.Set(i, Do.Idle, t); continue; }
                Fighter(k, i, rn, t);
            }
        }
        void Fighter(int k, int i, float rn, float t)
        {
            var M = B.M; bool cav = U.Horse; int row = k / _files; if (t < 3) M.Set(i, Do.Idle, t); else if (t < 16) M.Set(i, U.Run ? Do.Run : Do.March, t);
            else if (t < 40 && U.K.Range > 0) { float need = U.K.Reload * (.86f + .28f * rn); switch (M.St[i]) { case Do.Aim: M.Tm[i] -= C.DT; if (M.Tm[i] <= 0) { M.Set(i, Do.Fire, t); M.ShotT[i] = t; } break; case Do.Fire: if (t - M.T0[i] > .95f) { M.Set(i, Do.Reload, t); M.Tm[i] = 0; } break; case Do.Reload: M.Tm[i] += C.DT; if (M.Tm[i] >= need) M.Set(i, Do.Ready, t); break; default: M.Set(i, Do.Ready, t); if (t > 18 + rn * .5f) { M.Set(i, Do.Aim, t); M.Tm[i] = 1.1f + .3f * rn; } break; } }
            else if (t < 40) M.Set(i, t < 28 ? Do.Ready : Do.Guard, t);
            else if (U.Engaged > 0 && (row < 2 || cav || U.Big != BigK.No)) { var f = U.Tgt; M.Set(i, Do.Melee, t); if (M.Foe[i] < 0 || M.Alive[M.Foe[i]] == 0) { M.Foe[i] = -1; float bd = 9; if (f != null) for (int j = f.O; j < f.O + f.N0; j++) if (M.Alive[j] != 0) { float d = M0.Hyp(M.Px[j] - M.X[i], M.Pz[j] - M.Z[i]); if (d < bd) { bd = d; M.Foe[i] = j; } } M.Sw[i] = .5f + rn * 1.6f; } M.Sw[i] -= C.DT; if (M.Sw[i] <= 0) { M.HitT[i] = t; M.Sw[i] = 1.4f + rn * .9f; } }
            else M.Set(i, U.Charge ? Do.Charge : t > 62 ? Do.Idle : Do.Guard, t);
        }
        // 0 走 3 跑 8 卧倒 10 匍匐 14 趴着打 22 蹲起来打 30 边走边打 36 投弹 40 冲过去拼刺刀
        void Squad(int k, int i, float rn, float t)
        {
            var M = B.M; var arm = GameDb.Get.Arm.GetValueOrDefault(U.K.Arms.Length > 0 ? U.K.Arms[k % U.K.Arms.Length] : "") ?? new ArmDef { C = 2, Mag = 5, T = "rif" }; float s = MathF.Sin(_dir), c = MathF.Cos(_dir), v = 0; t += rn * .8f; M.WalkT[i] = -1; if (Play != "squad") { M.Set(i, Do.Idle, T); if (Play == "march") v = _v; else { M.V[i] = 0; return; } }
            else if (t < 3) { M.Set(i, Do.March, T); v = 1.5f; } else if (t < 8) { M.Set(i, Do.Run, T); v = 3.4f; } else if (t < 10) { M.SetPose(i, Pose.Prone, T); M.Set(i, Do.Idle, T); } else if (t < 14) { M.Set(i, Do.March, T); v = .55f; }
            else if (t < 22) { M.SetPose(i, Pose.Prone, T); Shoot(i, arm, rn); } else if (t < 30) { M.SetPose(i, k % 3 == 0 ? Pose.Stand : Pose.Crouch, T); if (t > 23) { Shoot(i, arm, rn); if (k % 5 == 4 && t < 25.5f) { M.Set(i, Do.Idle, T); M.Dk[i] = .5f; } else M.Dk[i] = 0; } else M.Set(i, Do.Idle, T); }
            else if (t < 36) { M.SetPose(i, k % 4 == 3 ? Pose.Crouch : Pose.Stand, T); M.Set(i, Do.March, T); v = k % 4 == 3 ? 1.4f : 1.2f + (k % 3) * .75f; if (M.Sta[i] == Pose.Stand) { M.WalkT[i] = T; M.WalkA[i] = _dir + MathF.Sin(T * .5f + k) * .7f; if (T - M.ShotT[i] > .9f + rn) { M.ShotT[i] = T; } } }
            else if (t < 40) { M.SetPose(i, k % 2 == 0 ? Pose.Stand : Pose.Crouch, T); if (t < 36.8f) M.Set(i, Do.Ready, T); else if (t < 38.2f) M.Set(i, Do.Throw, T); else M.Set(i, Do.Reload, T); M.Tm[i] = MathF.Max(0, 40 - t); }
            else { M.SetPose(i, Pose.Stand, T); int f = -1; float bd = 1e9f; var e = U.Tgt; if (e != null) for (int j = e.O; j < e.O + e.N0; j++) if (M.Alive[j] != 0) { float d = M0.Hyp(M.Px[j] - M.X[i], M.Pz[j] - M.Z[i]) + MathF.Abs(j - e.O - k) * 1.5f; if (d < bd) { bd = d; f = j; } } if (f < 0) { M.Set(i, Do.Cheer, T); M.V[i] = 0; return; } float dx = M.Px[f] - M.X[i], dz = M.Pz[f] - M.Z[i], q = M0.Hyp(dx, dz); M.Dir[i] = M0.To(M.Dir[i], MathF.Atan2(dx, dz), 5 * C.DT); if (q > 1.35f) { M.Set(i, Do.Charge, T); if (U.Fac == 0 || q < 6) { M.V[i] = 3.7f; M.X[i] += dx / q * 3.7f * C.DT; M.Z[i] += dz / q * 3.7f * C.DT; } else { M.V[i] = 0; M.Set(i, Do.Ready, T); } } else { M.V[i] = 0; M.Foe[i] = f; M.Set(i, Do.Melee, T); M.Sw[i] -= C.DT; if (M.Sw[i] <= 0) { M.HitT[i] = T; M.Sw[i] = 1.5f + rn; } } return; }
            M.V[i] = v; M.X[i] += s * v * C.DT; M.Z[i] += c * v * C.DT;
        }
        // 0 在壕沿外面走 3 跳进去 4 沿壕走 8 站着、蹲着打
        public static Polyline Line0; public static float Mid;
        public static void On(float s, out float x, out float z, out float dx, out float dz) { var L = Line0; int k = 0; while (k + 2 < L.N && L.S[k + 1] < s) k++; float w = L.S[k + 1] - L.S[k], q = (s - L.S[k]) / MathF.Max(.01f, w); dx = (L.X[k + 1] - L.X[k]) / MathF.Max(.01f, w); dz = (L.Z[k + 1] - L.Z[k]) / MathF.Max(.01f, w); x = L.X[k] + dx * q * w; z = L.Z[k] + dz * q * w; }
        void Dug(int k, int i, float rn, float t)
        {
            var M = B.M; var arm = GameDb.Get.Arm.GetValueOrDefault(U.K.Arms.Length > 0 ? U.K.Arms[k % U.K.Arms.Length] : "") ?? new ArmDef { C = 2, Mag = 5, T = "rif" }; On(Mid + (U.Fac == 0 ? 2 + k * 2 : -2 - k * 2) + MathF.Min(t, 8) * 1.2f - 5, out float x, out float z, out float dx, out float dz); float side = t < 3 ? 2.6f : MathF.Max(0, 2.6f - (t - 3) * 2.6f), face = MathF.Atan2(dx, dz); x += dz * side; z -= dx * side; M.V[i] = M0.Hyp(x - M.X[i], z - M.Z[i]) / C.DT; if (M.V[i] > 12) M.V[i] = 0; M.X[i] = x; M.Z[i] = z;
            if (t < 8) { M.SetPose(i, Pose.Stand, T); M.Set(i, Do.March, T); M.Dir[i] = face; return; } M.Dir[i] = M0.To(M.Dir[i], face + MathF.PI / 2, 4 * C.DT); M.SetPose(i, k % 4 == 3 ? Pose.Crouch : Pose.Stand, T); if (k % 4 == 3) { M.Set(i, Do.Idle, T); M.Dk[i] = .5f; } else Shoot(i, arm, rn);
        }
        void Shoot(int i, ArmDef a, float rn)
        {
            var M = B.M; switch (M.St[i]) { case Do.Aim: M.Tm[i] -= C.DT; if (M.Tm[i] <= 0) { M.ShotT[i] = T; M.Mag[i]++; if (M.Mag[i] % 4 == 0) { M.Set(i, Do.Reload, T); M.Tm[i] = 3; } else M.Tm[i] = MathF.Max(a.C, a.T is "lmg" or "smg" ? 1.1f : 1.7f) * (.8f + .4f * rn); } break; case Do.Reload: M.Tm[i] -= C.DT; if (M.Tm[i] <= 0) { M.Set(i, Do.Aim, T); M.Tm[i] = .8f; } break; default: M.Set(i, Do.Aim, T); M.Tm[i] = .8f + rn; break; }
        }
    }
}
