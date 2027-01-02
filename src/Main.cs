using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era;

// 开发用的小场景：命令行 dev=类名 时由 Main 建出来，类放在 Era.Dev 里
public interface IDev { void Start(Main m); void Frame(double dt); void Close() { } }

// 程序入口。
//   不带参数：主菜单（src/Ui）
//   dev=类名：开发小场景
//   map=m095 side=wb:ww,wd:ww …：直接开一仗。其余参数见 docs/ARCHITECTURE.md 第 6 节
//   sea=海图 side=fr:nap,gb:nap …：直接开一场海战（side 也可以写 fr:nap=船型*3+船型*2 指定船）。hour sky seed min t q pause speed shot wait bench cam look 意思相同，另有 ship=第几条船,距离,方位,俯角 对准它
public partial class Main : Node3D
{
    public readonly Dictionary<string, string> Args = []; public Camera3D Cam; public Stage Stage; public View.Sea.SeaStage Sea; IDev _dev; int _n; readonly double[] _tm = new double[4]; ulong _t0; double _worst; bool _busy; Ui.Shell _shell;

    public string Arg(string k, string d) => Args.GetValueOrDefault(k, d);
    public float Num(string k, float d) => Args.TryGetValue(k, out var s) ? float.Parse(s, CultureInfo.InvariantCulture) : d;
    public static Vector3 Vec(string s) { var p = s.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); return new Vector3(p[0], p[1], p[2]); }

    public override void _Ready()
    {
        if (!OS.HasFeature("editor") && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ERA_DATA")))
            Paths.Data = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()), "data");
        Sim.Sea.SeaDb.NeedReal = !OS.HasFeature("editor");                                        // 发布版没带海战资料就报错，不拿样船充数
        foreach (var s in OS.GetCmdlineUserArgs()) { int i = s.IndexOf('='); if (i > 0) Args[s[..i]] = s[(i + 1)..]; else Args[s] = "1"; }
        if (Args.ContainsKey("bench") && Args.TryGetValue("viewport", out var requested))
        {
            var size = requested.Split('x');
            GetWindow().Borderless = true;
            GetWindow().Size = new Vector2I(int.Parse(size[0]), int.Parse(size[1]));
            GetWindow().Position = DisplayServer.ScreenGetPosition(GetWindow().CurrentScreen);
        }
        DisplayServer.WindowSetVsyncMode(Args.ContainsKey("shot") || Args.ContainsKey("bench") || Args.ContainsKey("tour") ? DisplayServer.VSyncMode.Disabled : DisplayServer.VSyncMode.Enabled); Engine.MaxFps = 0; GetViewport().Msaa3D = Viewport.Msaa.Msaa4X; GetViewport().ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa;
        Cam = new Camera3D { Fov = 40, Far = 14000, Near = .1f }; AddChild(Cam); if (Args.TryGetValue("cam", out var c)) Cam.LookAtFromPosition(Vec(c), Vec(Arg("look", "0,1,0"))); Cam.MakeCurrent(); RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); Assets.Init();
        try { Open(); } catch (Exception e) when (Args.ContainsKey("dev") || Args.ContainsKey("map") || Args.ContainsKey("sea")) { GD.PushError("开场失败：" + e); _dead = true; GetTree().Quit(1); } // 命令行模式打不开就退出，不留一个空窗口
    }
    bool _dead;
    void Open()
    {
        if (Args.TryGetValue("dev", out var d)) { var t = Type.GetType("Era.Dev." + d) ?? throw new Exception("没有这个开发场景 " + d); _dev = (IDev)Activator.CreateInstance(t); if (_dev is Node q) AddChild(q); _dev.Start(this); }
        else if (Args.ContainsKey("map")) Begin(FromArgs());
        else if (Args.ContainsKey("sea")) BeginSea(SeaArgs());
        else { _shell = new Ui.Shell(); AddChild(_shell); _shell.Start(this); }
    }

    // side=国家:年代[:资金],… 第 0 个是玩家
    public Skirmish.Options FromArgs()
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(Arg("map", "m000")), Seed = (uint)Num("seed", 1), Minutes = Num("min", 20), Hour = Num("hour", 12), Sky = Enum.Parse<Sim.Sky>(Arg("sky", "Clear"), true), Story = Args.GetValueOrDefault("story") }; // story=waterloo：历史战役的剧本，side 不用写
        foreach (var s in Arg("side", "fr:nap,gb:nap").Split(',')) { var p = s.Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = p.Length > 2 ? int.Parse(p[2]) : 10000, Human = false }); } return o;
    }

    // 开一仗。参数模式同步加载；界面模式由 Shell 自己分步调用 Stage
    public void Begin(Skirmish.Options o)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); var set = Skirmish.Build(o); Begin(set, sw);
    }
    public void Begin(BattleSetup set, System.Diagnostics.Stopwatch sw = null)
    {
        sw ??= System.Diagnostics.Stopwatch.StartNew(); var b = new Battle(set); long t1 = sw.ElapsedMilliseconds; float warm = Num("t", 0); while (b.T < warm && !b.Over) b.Step(); var h = new SimHost(b); long t2 = sw.ElapsedMilliseconds; Stage = MakeStage(); Stage.Shot = Args.ContainsKey("shot") || Args.ContainsKey("tour"); Stage.SeeAll = !Args.ContainsKey("fog"); Stage.Q.Level = (int)Num("q", 2); if (Args.ContainsKey("qfar")) { Stage.Q.Auto = false; Stage.Q.Far = Math.Clamp(Num("qfar", 1), .25f, 4f); } h.Paused = Args.ContainsKey("pause"); h.Speed = Num("speed", 1);
        Stage.Open(h); Stage.Prepare(); long t3 = sw.ElapsedMilliseconds; Stage.LoadAll(); GD.Print($"战斗 {b.M.N} 人 {b.Units.Count} 队；建立 {t1} ms，预演 {t2 - t1} ms，读取 {t3 - t2} ms，上传 {sw.ElapsedMilliseconds - t3} ms");
    }
    // ---- 海战 ----
    // sea=海图键 side=国家:年代[:资金][/队号][=船型*几条+…],…（写法见 SeaSkirmish.Parse，和 seatest、searun 一样） wind=节
    public Sim.Sea.SeaSkirmish.Options SeaArgs()
    {
        var db = Sim.Sea.SeaDb.Get; string m = Arg("sea", "1"); var o = new Sim.Sea.SeaSkirmish.Options { Map = db.Map.GetValueOrDefault(m) ?? db.Maps[0], Seed = (uint)Num("seed", 1), Minutes = Num("min", 120), Hour = Num("hour", -1), Sep = Num("sep", 0), WindKt = Num("wind", -1), Sky = Args.TryGetValue("sky", out var k) ? Enum.Parse<Sim.Sky>(k, true) : null, Scenario = Args.GetValueOrDefault("story") };
        o.Sides.AddRange(Sim.Sea.SeaSkirmish.Parse(Arg("side", "fr:nap,gb:nap"))); return o;
    }
    public void BeginSea(Sim.Sea.SeaSkirmish.Options o)
    {
        Sim.Sea.SeaParts.Stubs = Arg("stub", ""); View.Sea.SeaViewParts.Stubs = Arg("vstub", ""); var sw = System.Diagnostics.Stopwatch.StartNew(); var b = new Sim.Sea.SeaBattle(Sim.Sea.SeaSkirmish.Build(o)); long t1 = sw.ElapsedMilliseconds; float warm = Num("t", 0); while (b.T < warm && !b.Over) b.Step(); var h = new Sim.Sea.SeaHost(b) { Paused = Args.ContainsKey("pause"), Speed = Num("speed", 1) }; long t2 = sw.ElapsedMilliseconds;
        Sea = MakeSea(); Sea.Shot = Args.ContainsKey("shot") || Args.ContainsKey("tour"); Sea.SeeAll = !Args.ContainsKey("fog"); Sea.Q.Level = (int)Num("q", 2); Sea.Open(h); Sea.Prepare(); long t3 = sw.ElapsedMilliseconds; Sea.LoadAll(); GD.Print($"海战 {b.Ships.Length} 条船 {b.Mounts.Length} 座炮；建立 {t1} ms，预演 {t2 - t1} ms，读取 {t3 - t2} ms，上传 {sw.ElapsedMilliseconds - t3} ms");
        if (Args.ContainsKey("cam")) return; var rig = Sea.Rig = new View.Sea.SeaCam(Cam); rig.Open(Sea); var a = Arg("ship", "0,320,.7,12").Split(','); float D(int i, float d) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : d; int id = Math.Clamp((int)D(0, 0), 0, b.Ships.Length - 1); var at = Sea.At[id].Origin; rig.Jump(at.X, at.Z, D(1, 320), b.Ships[id].P.Dir + D(2, .7f), D(3, 12) * MathF.PI / 180); rig.Follow = id;
    }

    public View.Sea.SeaStage MakeSea() { var s = new View.Sea.SeaStage { Root = this, Scenario = GetWorld3D().Scenario, Cam = Cam }; var only = Args.TryGetValue("parts", out var p) ? p.Split(',') : null; foreach (var q in View.Sea.SeaViewParts.All()) if (only == null || only.Contains(q.GetType().Name)) s.Add(q); return s; }

    // parts=Sky,Terrain 只要这几个部件
    public Stage MakeStage() { var s = new Stage { Root = this, Scenario = GetWorld3D().Scenario, Cam = Cam }; var only = Args.TryGetValue("parts", out var p) ? p.Split(',') : null; foreach (var q in PartList.All()) if (only == null || only.Contains(q.GetType().Name.Replace("Part", ""))) s.Add(q); return s; }

    public override void _Process(double dt)
    {
        if (_dead) return; if (Args.TryGetValue("quit", out var qs) && Time.GetTicksMsec() > double.Parse(qs, CultureInfo.InvariantCulture) * 1000) { Args.Remove("quit"); GD.Print($"退出 {DateTime.Now:HH:mm:ss.fff}"); GetTree().Quit(); } // quit=秒：开机后过这么久退出，反复开关检查用
        _n++; ulong c0 = Time.GetTicksUsec(); _dev?.Frame(dt); if (Stage != null) { if (Args.TryGetValue("at", out var at)) AimAt(at); Stage.Frame(dt); } if (Sea != null) { if (Sea.Rig != null) Sea.Rig.Size = GetViewport().GetVisibleRect().Size; Sea.Frame(dt); } double mine = (Time.GetTicksUsec() - c0) / 1000.0; int first = (int)Num("wait", 45); var vp = GetViewport().GetViewportRid();
        if (_n == first) { _t0 = Time.GetTicksUsec(); _worst = 0; } if (_n > first) { _tm[0] += mine; _tm[1] += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp); _tm[2] += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp); _worst = Math.Max(_worst, dt * 1000); }
        if (!_busy && _n >= first && Args.TryGetValue("shot", out var s)) { _busy = true; GetViewport().GetTexture().GetImage().SavePng(s); if (!Args.ContainsKey("bench")) GetTree().Quit(); }
        // PlantTest 自己读取逐行的场景参数，不要再把同一文件交给 JSON 机位解析器。
        if (_dev is not Dev.PlantTest && _n >= first && Args.TryGetValue("tour", out var tf)) Tour(tf, first);
        if (_n > first && Args.TryGetValue("bench", out var bs) && Measured(bs))
        {
            double el = (Time.GetTicksUsec() - _t0) / 1000.0; int fn = _n - first; double I(RenderingServer.RenderingInfo q) => RenderingServer.GetRenderingInfo(q);
            GD.Print($"每帧 {el / fn:F2} ms ({fn * 1000 / el:F0} fps) 最慢 {_worst:F1} ms  显卡 {_tm[1] / fn:F2}  引擎处理器 {_tm[2] / fn:F2}  C# {_tm[0] / fn:F2}  模拟每刻 {Stage?.Host.StepMs ?? Sea?.Host.StepMs:F2} ms  三角 {I(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:F1} M  绘制 {I(RenderingServer.RenderingInfo.TotalDrawCallsInFrame):F0}  显存 {I(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB"); GetTree().Quit();
        }
    }
    readonly List<ulong> _frames = [];
    ulong _last;
    bool Measured(string bench)
    {
        ulong now = Time.GetTicksUsec();
        _frames.Add(now - (_last == 0 ? _t0 : _last));
        _last = now;
        if (bench == "full" && Sea != null) { if (!Sea.B.Over) return false; GD.Print($"整场结算 {Sea.B.T:0.0} 秒  胜方 {Sea.B.Winner}"); }
        else if (bench == "full")
        {
            if (Stage?.Host == null || Stage.Host.Paused || Stage.Host.Speed <= 0 || Stage.Host.Fault != null)
            {
                GD.PushError("整场测量需要正在运行的战斗。" + Stage?.Host?.Fault);
                _dead = true; GetTree().Quit(1); return false;
            }
            if (!Stage.B.Over) return false;
            GD.Print($"整场结算 {Stage.B.T:0.0} 秒  胜方 {Stage.B.Winner}");
        }
        else if (now - _t0 <= double.Parse(bench, CultureInfo.InvariantCulture) * 1e6) return false;
        _frames.Sort();
        double Ms(double p) => _frames[(int)Math.Ceiling(p * _frames.Count) - 1] / 1000.0;
        GD.Print($"画面 {GetViewport().GetVisibleRect().Size}  画质 {Stage?.Q.Level ?? Sea?.Q.Level}  共 {_frames.Count} 帧  帧时中位 {Ms(.5):F2} ms  P95 {Ms(.95):F2} ms  P99 {Ms(.99):F2} ms");
        return true;
    }

    // tour=清单.json out=目录：开一仗，按清单 [{n,cam:[x,y,z],look:[x,y,z],fov}] 连拍，每个机位等 gap 帧
    (string n, Vector3 cam, Vector3 look, float fov)[] _tour; int _stop, _due;
    void Tour(string file, int first)
    {
        if (_tour == null) { Vector3 V(System.Text.Json.JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()); _tour = [.. System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(file)).RootElement.EnumerateArray().Select(e => (e.GetProperty("n").GetString(), V(e.GetProperty("cam")), V(e.GetProperty("look")), e.GetProperty("fov").GetSingle()))]; _due = first; Aim(0); }
        if (_n < _due) return; GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(Arg("out", "shots"), _tour[_stop].n + ".jpg"), .92f); if (++_stop >= _tour.Length) { GetTree().Quit(); return; } Aim(_stop);
    }
    // at=炮的模型名或兵种编号[,距离,方位,俯角]：镜头对准第一门这样的炮（或这支部队），查模型用
    void AimAt(string s)
    {
        var q = s.Split(','); float D(int i, float d) => q.Length > i ? float.Parse(q[i], CultureInfo.InvariantCulture) : d; var snap = Stage.B; if (snap == null) return; float x = 0, z = 0, dir = 0; bool hit = false;
        foreach (var g in snap.Guns) if (g.Model == q[0] && !g.Dead) { x = g.X; z = g.Z; dir = g.Dir; hit = true; break; }
        if (!hit) for (int i = 0; i < snap.U.Length && i < Stage.Units.Length && !hit; i++) if (Stage.Units[i].Kind == q[0] && snap.U[i].N > 0) { x = snap.U[i].X; z = snap.U[i].Z; dir = snap.U[i].Dir; hit = true; }
        if (!hit) return; float r = D(1, 9), yaw = dir + D(2, .7f), el = D(3, 14) * MathF.PI / 180; var to = new Vector3(x, Stage.Ground.Y(x, z) + .9f, z); Cam.LookAtFromPosition(to + new Vector3(MathF.Sin(yaw) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(yaw) * MathF.Cos(el)) * r, to);
    }
    void Aim(int i) { var q = _tour[i]; Cam.Fov = q.fov; Cam.LookAtFromPosition(q.cam, q.look); _due = _n + (int)Num("gap", 24); }
    public override void _ExitTree() { _dev?.Close(); Stage?.Close(); Sea?.Close(); }
}
