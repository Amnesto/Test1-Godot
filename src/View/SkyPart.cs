using System;
using System.IO;
using System.Text.Json;
using Era.Sim;
using Godot;
using Env = Godot.Environment;

namespace Era.View;

// 天空、太阳、雾、昼夜、天气、后期、自动画质。整场仗的天气和时刻不变，所以大部分参数只在开场填一次
public sealed partial class SkyPart : IPart
{
    public Mood Mood; public JsonElement Pal; public DirectionalLight3D Lamp => _sun; // 现在的天光；这张地图的配色；太阳那盏灯（影子分段从它身上读，别按节点名去找：两份画面并存时引擎会改名）
    Image _photo; byte[] _small; int _sw, _sh; Vector3 _soil, _dust; DirectionalLight3D _sun; WorldEnvironment _we; Env _env; Godot.Sky _sky; ShaderMaterial _mat; ImageTexture _pano; SkyPost _ao, _grade; Rid _fall, _fallI, _fallM; Shader _fallS; int _split = int.MinValue; float _worn = -1, _fogk; bool _auto;
    static readonly string[] Names = ["c0", "cx", "cy", "cz", "c2"];

    // 地貌配色：地图说明里写了 gp 就用它，没写用欧洲的底子
    public static JsonElement Palette(LandData l) => Palette(l.Desc);
    public static JsonElement Palette(JsonElement desc) { var c = LandData.Common(Paths.Data + "/land"); return desc.TryGetProperty("gp", out var g) && c.GetProperty("PAL").TryGetProperty(g.GetString(), out var p) ? p : c.GetProperty("P0"); }
    static Vector3 V3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    void IPart.Prepare(Stage s) => Prepare(s); void IPart.Load(Stage s) => Load(s); void IPart.Frame(Stage s) => Frame(s); void IPart.Unload(Stage s) => Unload(s);
    public void Prepare(IScene s)
    {
        Pal = Palette(s.Desc); Mood = s.Light(Pal); var im = new Image(); if (im.LoadWebpFromBuffer(File.ReadAllBytes(Assets.D($"tex/sky/{Mood.Photo}.webp"))) != Error.Ok) throw new Exception("天空照片读不出来 " + Mood.Photo); im.Convert(Image.Format.Rgb8);
        using var q = (Image)im.Duplicate(); q.Resize(_sw = 128, _sh = 32, Image.Interpolation.Trilinear); _small = q.GetData(); im.GenerateMipmaps(); _photo = im;
        var so = s.Desc.TryGetProperty("so", out var e) && e.ValueKind == JsonValueKind.Array ? e : Pal.TryGetProperty("so", out e) && e.ValueKind == JsonValueKind.Array ? e : Pal.GetProperty("s"); _soil = V3(so) * 1.5f; _dust = (V3(Pal.GetProperty("r")) * 2.25f).Clamp(Vector3.Zero, new Vector3(.88f, .88f, .88f));
    }

    public void Load(IScene s)
    {
        Globals.Init(); var m = Mood; var S = s.Sky; s.Sun = m.Sun; s.Night = m.Night; s.Rain = S == Sim.Sky.Rain ? 1 : 0; s.Snow = S == Sim.Sky.Snow ? 1 : 0; s.Haze = S switch { Sim.Sky.Mist => 1, Sim.Sky.Snow => .5f, Sim.Sky.Rain => .4f, Sim.Sky.Dull => .15f, _ => 0 }; s.SunCol = new Color(m.SunC.X / 3.05f, m.SunC.Y / 3.05f, m.SunC.Z / 3.05f);
        Globals.Light(m, s.Wind); Globals.Ground(s.Rain, s.Snow * .62f); var vp = s.Root.GetViewport(); var Q = s.Q; vp.Msaa3D = Q.Msaa switch { 0 => Viewport.Msaa.Disabled, 2 => Viewport.Msaa.Msaa2X, 8 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Msaa4X }; vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa; vp.AnisotropicFilteringLevel = Q.Level switch { 0 => Viewport.AnisotropicFiltering.Anisotropy4X, 1 => Viewport.AnisotropicFiltering.Anisotropy8X, _ => Viewport.AnisotropicFiltering.Anisotropy16X }; vp.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear; vp.Scaling3DScale = Q.Scale; /* 上一仗的自动画质可能把它调低过 */
        // 太阳。引擎里 漫反射 = 反照率·能量·颜色·NdotL，网页版是 反照率/π·2.9·太阳
        float hi = Math.Max(m.SunC.X, Math.Max(m.SunC.Y, m.SunC.Z)); RenderingServer.DirectionalShadowAtlasSetSize(Q.ShadowSize, false); RenderingServer.DirectionalSoftShadowFilterSetQuality(Q.Level switch { 0 => RenderingServer.ShadowQuality.SoftVeryLow, 1 => RenderingServer.ShadowQuality.SoftLow, 2 => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh });
        _sun = new DirectionalLight3D { Name = "Sun", Basis = Basis.LookingAt(-m.Sun, Vector3.Up), LightEnergy = .923f * hi, LightColor = new Color(m.SunC.X / hi, m.SunC.Y / hi, m.SunC.Z / hi).LinearToSrgb(), LightSpecular = .345f, LightAngularDistance = 0, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowBlendSplits = Q.Level > 0, DirectionalShadowFadeStart = .85f, ShadowBias = .06f, ShadowNormalBias = Q.Level >= 2 ? .8f : 1.2f, ShadowBlur = Q.Level >= 2 ? .62f : 1.1f, DirectionalShadowPancakeSize = 40 }; s.Root.AddChild(_sun);
        // 天空
        using var full = _photo; var tex = ImageTexture.CreateFromImage(full); _photo = null; _mat = new ShaderMaterial { Shader = Assets.Gd("sky") }; _pano = tex; void P(string n, Variant v) => _mat.SetShaderParameter(n, v); foreach (var (n, v) in Vals()) P(n, v); P("gnd", m.Gnd);
        m.Fit(_small, _sw, _sh, out var c0, out var cx, out var cy, out var cz, out var c2); Vector3[] cs = [c0, cx, cy, cz, c2]; for (int i = 0; i < 5; i++) P(Names[i], cs[i]); _sky = new Godot.Sky { SkyMaterial = _mat, ProcessMode = Godot.Sky.ProcessModeEnum.Quality, RadianceSize = Godot.Sky.RadianceSizeEnum.Size256 };
        // 引擎的雾是给别的部件用的近似：浓度随镜头高度变，算法见 shaders/globals.gdshaderinc
        _env = new Env { BackgroundMode = Env.BGMode.Sky, Sky = _sky, AmbientLightSource = Env.AmbientSource.Sky, AmbientLightSkyContribution = 1, AmbientLightEnergy = 1, ReflectedLightSource = Env.ReflectionSource.Sky, TonemapMode = Env.ToneMapper.Linear, TonemapExposure = 1, TonemapWhite = 1, FogEnabled = true, FogMode = Env.FogModeEnum.Exponential, FogLightColor = new Color(m.FgC.X, m.FgC.Y, m.FgC.Z).LinearToSrgb(), FogLightEnergy = 1, FogSunScatter = 0, FogSkyAffect = 0, FogDensity = .000145f * m.Fg.X };
        _grade = new SkyPost { Night = m.Night, StableDither = s is Stage }; _grade.Init(0); var fx = new Godot.Collections.Array<CompositorEffect>(); if (Q.Ssao) { _ao = new SkyPost(); _ao.Init(Q.Level switch { 1 => 8, 2 => 12, _ => 18 }); fx.Add(_ao); } fx.Add(_grade); _we = new WorldEnvironment { Environment = _env, Compositor = new Compositor { CompositorEffects = fx } }; s.Root.AddChild(_we);
        if (s.Rain > 0 || s.Snow > 0) Fall(s); _auto = Q.Auto && !s.Shot && !(s.Root is Main mn && mn.Args.ContainsKey("bench"));
    }

    // 要映出天空的材质（水面）用这个填参数，见 shaders/sky.gdshaderinc
    public void FeedSky(Rid mat) { foreach (var (n, v) in Vals()) RenderingServer.MaterialSetParam(mat, n, n == "pano" ? _pano.GetRid() : v); }
    (string, Variant)[] Vals() { var m = Mood; return [("pano", _pano), ("sun", m.Sun), ("fgc", m.FgC), ("glo", m.Glo), ("disc", m.Disc), ("twa", m.TwA), ("twb", m.TwB), ("fg", m.Fg), ("tod", new Vector4(m.Twi, m.Night, m.Turn, m.El))]; }

    // 雨丝、雪片：一张网格里几万个小方片，位置全在着色器里按时间算，绕着镜头循环
    void Fall(IScene s)
    {
        int n = s.Q.Level switch { 0 => 5000, 1 => 12000, 2 => 22000, _ => 36000 }; var p = new Vector3[n * 4]; var ix = new int[n * 6]; for (int i = 0; i < n; i++) { for (int k = 0; k < 4; k++) p[i * 4 + k] = new Vector3(k & 1, k >> 1, i); int o = i * 4, q = i * 6; ix[q] = o; ix[q + 1] = o + 1; ix[q + 2] = o + 2; ix[q + 3] = o + 2; ix[q + 4] = o + 1; ix[q + 5] = o + 3; }
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Index] = ix; _fall = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(_fall, a); _fallS = Assets.Gd("weather_fall"); _fallM = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_fallM, _fallS.GetRid()); RenderingServer.MaterialSetParam(_fallM, "snow", s.Snow); RenderingServer.MeshSurfaceSetMaterial(_fall, 0, _fallM);
        _fallI = RenderingServer.InstanceCreate2(_fall, s.Scenario); RenderingServer.InstanceSetIgnoreCulling(_fallI, true); RenderingServer.InstanceSetCustomAabb(_fallI, new Aabb(new Vector3(-2000, -200, -2000), new Vector3(4000, 1500, 4000))); RenderingServer.InstanceGeometrySetCastShadowsSetting(_fallI, RenderingServer.ShadowCastingSetting.Off);
    }

    public void Frame(IScene s)
    {
        Globals.Tick(s.Clock); float w = Math.Clamp(s.Clock / 900, 0, 1); if (Math.Abs(w - _worn) > .01f) { _worn = w; Globals.Earth(_soil, _dust, w); }
        float d = .000145f * Mood.Fg.X * MathF.Exp(-Math.Max(s.Eye.Y * .5f - 20, 0) * .004f); if (Math.Abs(d - _fogk) > _fogk * .02f) _env.FogDensity = _fogk = d; Cascades(s); if (_auto) Ladder(s);
    }

    // 影子分四段。镜头高的时候近处没有东西，把分段往远处挪；按台阶变，免得慢慢移动时影子边一直在爬
    void Cascades(IScene s)
    {
        float h = Math.Max(s.Eye.Y - s.Floor(s.Eye.X, s.Eye.Z), 1), p = MathF.Asin(Math.Clamp(s.Cam.GlobalBasis.Z.Y, -1, 1)) + Mathf.DegToRad(s.Cam.Fov * .5f), near = h / MathF.Sin(Math.Clamp(p, .09f, MathF.PI / 2));
        // 拉远后在高低不平的地面上平移，地表高度会在分界两侧摆动。给回切留出约 8% 的距离。
        float band = MathF.Log(near / 20) / MathF.Log(1.6f);
        int k = Math.Clamp((int)MathF.Round(band), -2, 9);
        if (k == _split || s is Stage && _split != int.MinValue && MathF.Abs(band - _split) < .66f) return;
        _split = k;
        float q = 20 * MathF.Pow(1.6f, k), a = q * 1.35f, far = Math.Max(s.ShadowFar, q * 5), r = MathF.Pow(far / a, 1 / 3f); _sun.DirectionalShadowMaxDistance = far; _sun.DirectionalShadowSplit1 = a / far; _sun.DirectionalShadowSplit2 = a * r / far; _sun.DirectionalShadowSplit3 = a * r * r / far;
    }

    public void Unload(IScene s)
    {
        _ao?.Drop(); _grade?.Drop(); if (_we != null) { _we.Compositor = null; _we.Environment = null; _we.QueueFree(); _we = null; } _ao?.Dispose(); _grade?.Dispose(); _ao = _grade = null; _sun?.QueueFree(); _sun = null; _env?.Dispose(); _sky?.Dispose(); _mat?.Dispose(); _pano?.Dispose(); _photo?.Dispose(); _photo = null; _pano = null; _env = null; _sky = null; _mat = null; Rd.FreeRs(ref _fallI); Rd.FreeRs(ref _fall); Rd.FreeRs(ref _fallM); _fallS = null; _split = int.MinValue; _worn = -1; _fogk = 0; _step = 6;
    }

    // ---- 自动画质：太慢就先降分辨率和远处的精细程度，有富余再加回来 ----
    static readonly (float S, float F)[] Steps = [(.5f, .5f), (.58f, .55f), (.68f, .6f), (.78f, .7f), (.88f, .8f), (1, .85f), (1, 1), (1, 1.25f), (1, 1.6f), (1, 2.1f)];
    int _step = 6, _n = -60, _downs; double _sum, _gpu, _hold, _wait = 12, _upAt = -1e9, _before, _stuck; // _n 从负数起：头一秒还在编译着色器，不算
    void Ladder(IScene s)
    {
        double ms = Math.Min(200, (s.Real - _lastReal) * 1000); _lastReal = s.Real; if (s.Paused || s.Real < _stuck) return; if (_n++ < 0) return; _sum += ms; _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(s.Root.GetViewport().GetViewportRid()); if (_n < 60) return; double f = _sum / _n, g = _gpu / _n; _sum = _gpu = 0; _n = 0; int to = _step;
        if (f > 25)
        {
            // 连着降了五档还快不了多少，说明卡在别处，画质放回去，过两分钟再看
            if (_downs == 0) _before = f; if (_downs >= 5 && f > _before * .94) { to = 6; _downs = 0; _stuck = s.Real + 120; } else if (_step > 0) { to = _step - 1; _downs++; if (s.Real - _upAt < 20) _wait = Math.Min(240, _wait * 2); _hold = s.Real + _wait; }
        }
        else { _downs = 0; if (f < 18.6 && g < 11.5 && s.Real > _hold && _step < Steps.Length - 1) { to = _step + 1; _upAt = s.Real; _hold = s.Real + 3; } }
        if (to == _step) return; _step = to; s.Q.Scale = Steps[to].S; s.Q.Far = Steps[to].F; s.Root.GetViewport().Scaling3DScale = s.Q.Scale;
    }
    double _lastReal;
}
