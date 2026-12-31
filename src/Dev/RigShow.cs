using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 按名字看模型：dev=RigShow keys=v/tig/de,a/b52g sides=1 lod=0 yaw=.6 el=20 burn=0 snow=0 tur=.4 gun=.1 broken=1 run=1
// all=v|g|a|o|s 全部，page=0 per=12 一页几台；sides=1 每台前后左右上下各摆一次；不给 cam 就自己取景；stat=1 打印各档三角形
public sealed class RigShow : IDev
{
    Main _m; BonePool _bp; readonly List<(RigView v, float x, float z, float y, float yaw, float roll, float sc)> _it = []; float _t;

    public static List<string> Keys(string kind)
    {
        var d = Assets.D("proc"); IEnumerable<string> F(string p) => System.IO.Directory.GetFiles(d, p + "_*.prc").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)[(p.Length + 1)..]).OrderBy(s => s, StringComparer.Ordinal);
        return kind switch { "v" => F("veh").SelectMany(k => RigLib.Info("veh_" + k).GetProperty("rig").EnumerateObject().Where(e => !e.Name.Contains('|')).Select(e => $"v/{k}/{e.Name}")).ToList(), "g" => F("gun").Select(k => "g/" + k).ToList(), "a" => F("air").Where(k => k != "dg").Select(k => "a/" + k).ToList(), "s" => RigLib.Info("shell").GetProperty("parts").EnumerateArray().Select(e => "s/" + e.GetProperty("k").GetString()).Distinct().ToList(), _ => System.IO.Directory.GetFiles(Assets.D("units"), "*.u").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)).Where(f => f.EndsWith("_gun") || f.StartsWith("lm_")).Select(f => "o/" + f).ToList() };
    }

    // 灯光、天空、地面：没有天空部件时用
    public static void Light(Main m, bool ground)
    {
        m.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-new Vector3(-.55f, .60f, .50f)), LightEnergy = 1.6f, LightColor = new Color(1, .94f, .84f), ShadowEnabled = true, DirectionalShadowMaxDistance = m.Num("sf", 400), DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, LightAngularDistance = .5f });
        m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = new ProceduralSkyMaterial { GroundBottomColor = new Color(.20f, .19f, .14f), GroundHorizonColor = new Color(.45f, .46f, .42f) } }, TonemapMode = Godot.Environment.ToneMapper.Agx, SsaoEnabled = true, AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightSkyContribution = .5f, AmbientLightColor = new Color(.72f, .76f, .80f), AmbientLightEnergy = 1.1f } });
        if (ground) m.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(8000, 8000) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.40f, .40f, .30f), Roughness = 1 } });
    }

    // dev=RigShow checkair=1。按选兵型号实际装配各档网格，覆盖复用机体的改型和受损模型。
    static void CheckAir()
    {
        var db = GameDb.Get;
        var cards = db.Kinds.Where(k => k.Ac != null).ToArray();
        var keys = cards.SelectMany(RigPart.Needs).Concat(db.Air.Keys.Select(k => "a/" + k)).Distinct().ToArray();
        RigLib.Open();
        try
        {
            Parallel.ForEach(keys, new ParallelOptions { MaxDegreeOfParallelism = 6 }, key =>
            {
                var rig = RigLib.Get(key);
                if (rig.Tris.Any(t => t <= 0)) throw new Exception(key + " 存在空网格");
                if (!key.StartsWith("a/") && !key.StartsWith("x/")) return;
                var type = db.Air[key[2..]];
                if (!type.Hel) return;
                int rotors = rig.Json.GetProperty("rot").GetArrayLength();
                if (rotors == 0 || rig.Bones.Count(b => b.K == Bone.Rotor) != rotors)
                    throw new Exception(key + " 旋翼不全");
                if (rig.Json.TryGetProperty("rmp", out var ramp) &&
                    (ramp.TryGetProperty("cl", out _) ? rig.Find(Bone.ClamL) < 0 || rig.Find(Bone.ClamR) < 0 : rig.Find(Bone.Ramp) < 0))
                    throw new Exception(key + " 舱门不全");
            });
            GD.Print($"航空模型检查通过，{cards.Length} 张兵卡，{db.Air.Count} 个型号，含 {keys.Count(k => k.StartsWith("x/"))} 个受损模型，共 {keys.Length} 项");
        }
        finally { RigLib.Close(); }
    }

    public void Start(Main m)
    {
        if (m.Args.ContainsKey("checkair")) { CheckAir(); m.GetTree().Quit(); return; }
        _m = m; Light(m, true); _bp = new BonePool(); m.TreeExiting += () => { foreach (var v in _it.Select(q => q.v).Distinct()) v.Free(); _bp.Free(); RigLib.Close(); }; var ks = m.Args.TryGetValue("all", out var all) ? Keys(all) : m.Arg("keys", "v/tig/de").Split(',').ToList(); int per = (int)m.Num("per", 12); if (all != null) ks = ks.Skip((int)m.Num("page", 0) * per).Take(per).ToList();
        if (m.Args.ContainsKey("kinds")) { foreach (var k in GameDb.Get.Kinds.Where(q => q.Vh != null || q.Ac != null || q.GunKey != null)) GD.Print($"{k.Id} {k.Vh}{k.Ac}{k.GunKey} {RigPart.Nat(k)} {string.Join(',', RigPart.Needs(k))}"); m.GetTree().Quit(); return; }
        var sw = System.Diagnostics.Stopwatch.StartNew(); var M = new RigModel[ks.Count]; Parallel.For(0, ks.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => M[i] = RigLib.Get(ks[i])); GD.Print($"读取 {ks.Count} 个模型 {sw.ElapsedMilliseconds} ms"); if (m.Args.ContainsKey("stat")) foreach (var q in M) GD.Print($"{q.Key}  {string.Join("/", q.Tris)}  R {q.R:F1}  {q.Lo} {q.Hi}  桨叶 {q.Blades}");
        bool sides = m.Args.ContainsKey("sides"); int n = sides ? ks.Count * 4 : ks.Count, cols = Math.Min(n, (int)m.Num("cols", sides ? 4 : MathF.Ceiling(MathF.Sqrt(n * 1.6f)))); float el = Mathf.DegToRad(m.Num("el", 20)), yaw = m.Num("yaw", .7f), z = 0, wid = 0, top = 0, z0 = 0; var V = M.Distinct().ToDictionary(q => q.Key, q => new RigView(q, m.GetWorld3D().Scenario));
        // 一行一行往后摆，行距按这行最大的一台算，免得挡住
        for (int i = 0; i < n; i += cols)
        {
            int c = Math.Min(cols, n - i); float r = 0; for (int j = 0; j < c; j++) r = MathF.Max(r, M[sides ? (i + j) / 4 : i + j].R); float dx = r * m.Num("dx", 1.75f), dz = r * m.Num("dz", 1.2f) / MathF.Sin(MathF.Max(el, .12f)); if (i == 0) z0 = dz * .5f; else z -= dz * .5f;
            for (int j = 0; j < c; j++) { int k = sides ? (i + j) / 4 : i + j, s = sides ? (i + j) % 4 : 0; var q = M[k]; bool air = q.Bones[0].K == Bone.Body, sh = q.Key[0] == 's'; _it.Add((V[q.Key], (j - (cols - 1) / 2f) * dx, z, s == 3 ? q.R + .3f : air || sh || m.Args.ContainsKey("float") ? -q.Lo.Y + (air ? .02f : .3f * q.R) : 0, yaw + s * 1.9f, s == 3 ? MathF.PI : 0, 1)); if (m.Args.ContainsKey("label")) m.AddChild(new Label3D { Text = q.Key, Position = new Vector3((j - (cols - 1) / 2f) * dx, .05f, z + r * .9f), PixelSize = r * .006f, FontSize = 32, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true }); }
            z -= dz * .5f; wid = MathF.Max(wid, dx * cols); top = MathF.Max(top, r);
        }
        if (!m.Args.ContainsKey("cam")) { float fov = m.Num("fov", 14), hh = MathF.Tan(Mathf.DegToRad(fov / 2)); m.Cam.Fov = fov; float need = MathF.Max(wid / (2 * hh * 1.78f), (z0 - z) * MathF.Sin(el) / (2 * hh)) * m.Num("fit", 1); var at = new Vector3(0, top * .2f, (z + z0) / 2); m.Cam.LookAtFromPosition(at + new Vector3(0, MathF.Sin(el), MathF.Cos(el)) * need, at); }
    }

    // 静止时的骨头。拿来看模型，不走 RigPart
    public static void Pose(RigModel M, Span<M34> bo, float t, float tur, float gun, bool broken)
    {
        for (int q = 0; q < bo.Length; q++)
        {
            ref var B = ref M.Bones[q]; var T = M34.Pose(0, 0, 0, tur); bo[q] = B.K switch
            {
                Bone.TrackL => broken ? default : M34.Id, Bone.BrokenR or Bone.Closed or Bone.Bog => default, Bone.BrokenL => broken ? M34.Id : default, Bone.Axle => B.Rest * M34.Pose(0, 0, 0, 0, -t / B.R), Bone.Tur => B.Rest * T, Bone.Gun => (B.On >= 0 ? M.Bones[M.Find(Bone.Tur, 0, B.On)].Rest * T * B.Loc : B.Loc) * M34.Pose(0, 0, 0, 0, gun), Bone.Tyre => B.Rest * M34.Pose(0, 0, 0, B.Side < 0 ? MathF.PI : 0, -B.Side * t / B.R),
                Bone.Top or Bone.Tube => B.Rest * M34.Pose(0, 0, 0, 0, gun), Bone.Wheel => B.Rest * M34.Pose(0, 0, 0, 0, -t / B.R), Bone.Prop => B.Rest * M34.Pose(0, 0, 0, 0, 0, .4f), Bone.Rotor or Bone.ClamL or Bone.ClamR or Bone.Ramp => B.Rest, _ => M34.Id
            };
        }
    }

    public void Frame(double dt)
    {
        if (_bp == null) return;
        if (_m.Args.ContainsKey("run")) _t += (float)dt * _m.Num("run", 1); else _t = _m.Num("odo", 0); _bp.Begin(_m.Num("wet", 0), _m.Num("snow", 0)); foreach (var v in _it.Select(q => q.v).Distinct()) v.Begin(); int l = (int)_m.Num("lod", 0), sh = Math.Max(2, l), i = 0;
        foreach (var (v, x, z, y, yaw, roll, sc) in _it)
        {
            int o = _bp.Take(v.M.Bones.Length); Pose(v.M, _bp.At(o, v.M.Bones.Length), _t, _m.Num("tur", 0), _m.Num("gun", 0), _m.Args.ContainsKey("broken")); float r = v.M.PlateSign * _t / v.M.Step; v.Add(l, _m.Args.ContainsKey("noshadow") ? -1 : sh, new RInst { M = M34.Pose(x, y, z, yaw, 0, roll), C0 = r, C1 = r, C2 = 0, C3 = _t * 30, X = o, Y = _m.Num("burn", 0), Z = _m.Num("mud", .4f), W = Fract(.13f + i++ * .377f) });
        }
        foreach (var v in _it.Select(q => q.v).Distinct()) v.Flush(); _bp.Flush();
    }
    static float Fract(float f) => f - MathF.Floor(f);
}