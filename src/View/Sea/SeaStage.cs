using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 一个海战画面部件。Prepare 在后台线程读文件、算数据；Load 和 Frame 在主线程；Unload 释放自己建的 Rid 和节点
public interface ISeaPart { void Prepare(SeaStage s); void Load(SeaStage s); void Frame(SeaStage s); void Unload(SeaStage s); }

// 海战的场面：镜头、快照、时间、水面、船现在在哪、看不看得见。部件之间只通过它和事件交流
// 船、炮座、弹丸只读 A、B 两份快照；Ships 里只许读开局以后不变的：Id Fac Team T H K Name MO MN CO CN（分队会变，看快照的 Grp）
public sealed partial class SeaStage : IScene
{
    public Node3D Root { get; set; } public Rid Scenario { get; set; } public Camera3D Cam { get; set; } public Quality Q { get; } = new(); public bool Shot { get; set; }
    public SeaHost Host; public SeaSetup Setup; public SeaDb Db; public SeaShip[] Ships; public SeaMap Map; public SeaEnv Env; public ShipHulls Hulls;     // Map、Env、Hulls 建好以后不变，随便读
    public SeaSnap A, B; public float Al, T; public float Dt { get; private set; } public double Real { get; private set; }                         // 前后两份快照、插值比例、插值后的战场时间、这一帧的真实秒数
    public float Clock { get; private set; } public bool Paused => Host.Paused;                                                                 // Clock 画面时间：烟、水柱、火光、灯按它走。倍速 10 时只快 1.6 倍，不然一闪就没了。弹丸、鱼雷、导弹、飞机、浪一律用 T
    public readonly List<Ev> Events = []; readonly Queue<Ev> _late = new(); public readonly List<Ev> Past = [];                                   // 这一帧画面走到的事件；以前发生过、留下痕迹的事（破洞、断桅、打坏的炮），晚打开的画面照着补
    public byte Me; public bool SeeAll; public readonly HashSet<int> Sel = [];                                                                  // 我是第几方；看全图；选中的船
    public Vector3 Wind { get; private set; } public Vector3 Sun { get; set; } = new Vector3(-.55f, .60f, .50f).Normalized(); public float Night { get; set; } public float Rain { get; set; } public float Snow { get; set; } public float Haze { get; set; } public Color SunCol { get; set; } = new(1, .94f, .84f);
    public Vector3 Eye { get; private set; } public float Fovk { get; private set; } = 1; readonly Plane[] _fr = new Plane[6]; public SeaCam Rig; public float Far = 40000; // Rig 镜头：船的位置算好以后才挪它，跟着船走不会抖；开发时可以没有
    // Far 画多远：看得最远的那条船和战场大小里取大的
    public Sim.Sky Sky => Setup.Sky; public float Hour => Setup.Hour; static readonly JsonElement None = JsonDocument.Parse("{}").RootElement; public JsonElement Desc => None; public Mood Light(JsonElement pal) => new(Sky, Hour, pal, SeaLight.Of(this)); public float Floor(float x, float z) => 0; public float ShadowFar => Q.ShadowFar * 2.5f;

    // 每条船这一帧的样子，部件都用这一份，不要自己再插值
    public Transform3D[] At = []; public Vector3[] Vel = []; public bool[] Seen = [];                                                              // 船坐标到世界（已经含浪、横摇、下沉）；速度；我方现在看得见吗（看不见的不画、不出声，也不留尾迹）
    public readonly float[] Ph = new float[Waves.N], PhEye = new float[Waves.N]; public Vector2 Mid;                                               // 这一刻各道浪的相位；以 Mid（镜头脚下）为原点的相位：着色器里坐标小，三角函数才准

    public readonly List<ISeaPart> Parts = []; readonly Dictionary<Type, ISeaPart> _by = []; public SeaStage Old;                                    // Old 换画质时被替换的那一份，Load 期间还活着
    public T1 Part<T1>() where T1 : class, ISeaPart => _by.GetValueOrDefault(typeof(T1)) as T1; public T1 Any<T1>() where T1 : class => Parts.OfType<T1>().FirstOrDefault();  // Any 按接口找：不管现在装的是替身还是正式的
    public void Add(ISeaPart p) { Parts.Add(p); _by[p.GetType()] = p; }

    public void Open(SeaHost h, SeaStage old = null)
    {
        Host = h; var b = h.Battle; Setup = b.Setup; Db = b.Db; Ships = b.Ships; Map = b.Map; Env = b.Env; Hulls = b.Sys.Hulls; Old = old; A = h.A; B = h.B; T = old?.T ?? B.T; Clock = old?.Clock ?? 0; Past.AddRange(old != null ? old.Past : h.Past.Where(e => Marks(e)));
        At = new Transform3D[Ships.Length]; Vel = new Vector3[Ships.Length]; Seen = new bool[Ships.Length]; float eye = 0; foreach (var s in Ships) eye = MathF.Max(eye, SeaM.Horizon(s.H.Bridge.Y, 20)); Far = Math.Clamp(MathF.Max(MathF.Min(Env.Vis, eye), b.R * 2.4f), 15000, 80000); Place();
    }
    public void Prepare() => Parallel.ForEach(Parts, new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => p.Prepare(this));
    float _far0; public void Lens() { if (_far0 == 0) _far0 = Cam.Far; Cam.Far = Far * 1.6f; Cam.Near = .3f; }                                       // 远裁面放远；关掉时还给陆战
    public void LoadAll() { Lens(); foreach (var p in Parts) p.Load(this); Old = null; }
    public void Close() { Host?.Stop(); for (int i = Parts.Count - 1; i >= 0; i--) Parts[i].Unload(this); if (_far0 > 0) { Cam.Far = _far0; Cam.Near = .1f; _far0 = 0; } }
    public void Follow(SeaStage old) { while (old._late.Count > 0) _late.Enqueue(old._late.Dequeue()); Real = old.Real; Old = null; _far0 = old._far0; old._far0 = 0; }
    static bool Marks(in Ev e) => e.T is EvT.ShipHole or EvT.ShipHurt or EvT.MountOut or EvT.MastFall or EvT.SailTear or EvT.OarShear or EvT.Breakup or EvT.Planks or EvT.DeckHit or EvT.Split or EvT.Magazine or EvT.Sunk or EvT.Strike or EvT.Taken or EvT.Ram;
    // 倍速和画面时间：1 倍照旧，倍速越高压得越多
    public static float Pace(float speed) => speed <= 1 ? speed : 1 + .18f * MathF.Log2(speed);

    public void Frame(double dt)
    {
        Real += dt; Dt = (float)Math.Min(dt, .1); Host.Frame((float)dt); A = Host.A; B = Host.B; Al = Host.Alpha; T = A.T + (B.T - A.T) * Al; if (!Host.Paused) Clock += Dt * Pace(Host.Speed);
        foreach (var e in Host.NewEvents) _late.Enqueue(e); Events.Clear(); while (_late.Count > 0 && _late.Peek().Time <= T + .001f) Events.Add(_late.Dequeue()); foreach (var e in Events) if (Marks(e)) { Past.Add(e); if (Past.Count > _trim) Thin(); }
        Wind = G(A.Wind).Lerp(G(B.Wind), Al); Place(); Rig?.Step(Dt); Eye = Cam.GlobalPosition; Fovk = MathF.Tan(Mathf.DegToRad(20)) / MathF.Tan(Mathf.DegToRad(Cam.Fov) / 2); var f = Cam.GetFrustum(); for (int i = 0; i < 6; i++) _fr[i] = f[i];
        Mid = new Vector2(Eye.X, Eye.Z); for (int i = 0; i < Waves.N; i++) { double a = Ph[i] - (double)Env.Waves.Kx[i] * Mid.X - (double)Env.Waves.Kz[i] * Mid.Y; PhEye[i] = (float)(a - Math.Floor(a / Math.Tau) * Math.Tau); }
        foreach (var p in Parts) p.Frame(this);
    }
    // 记得太多了：小的弹孔隔一个丢一个。大洞、断桅、塌掉的上层建筑一件都不丢，不然长仗里先打坏的会自己复原
    int _trim = 40000; void Thin()
    {
        var c = Past.Where(e => e.T == EvT.ShipHole || e.T == EvT.DeckHit && e.C < 0).Select(e => e.F).Order().ToArray(); if (c.Length > 0) { float mid = c[c.Length / 2]; int n = 0; Past.RemoveAll(e => (e.T == EvT.ShipHole || e.T == EvT.DeckHit && e.C < 0) && e.F <= mid && (n++ & 1) == 1); } _trim = Math.Max(40000, Past.Count + 10000);
    }
    // 船的位姿在两份快照之间插值
    void Place()
    {
        Env.Waves.Phase(T, Ph); for (int i = 0; i < Ships.Length; i++) { ref var a = ref A.S[i]; ref var b = ref B.S[i]; var p = Mix(a.P, b.P, Al); At[i] = Tr(p); Vel[i] = G(a.Vel).Lerp(G(b.Vel), Al); Seen[i] = Shown(i); }
    }
    public static SeaPose Mix(in SeaPose a, in SeaPose b, float k) => new() { X = Mathf.Lerp(a.X, b.X, k), Y = Mathf.Lerp(a.Y, b.Y, k), Z = Mathf.Lerp(a.Z, b.Z, k), Dir = a.Dir + M0.Wrap(b.Dir - a.Dir) * k, Pitch = a.Pitch + M0.Wrap(b.Pitch - a.Pitch) * k, Roll = a.Roll + M0.Wrap(b.Roll - a.Roll) * k };
    public static Transform3D Tr(in SeaPose p) { var x = new Axes(p); return new Transform3D(G(x.X), G(x.Y), G(x.Z), G(x.O)); }

    // ---- 大家问的 ----
    public bool Sees(Vector3 c, float r) { for (int i = 0; i < 6; i++) if (_fr[i].DistanceTo(c) > r) return false; return true; }
    public int TeamOf(int fac) => _team[fac]; byte[] _team => _tm ??= [.. Host.Battle.Fac.Select(f => f.Team)]; byte[] _tm;
    public bool Mate(int fac) => TeamOf(fac) == TeamOf(Me); public bool Shown(int ship) => SeeAll || Mate(B.S[ship].Own) || (B.S[ship].SeenBy >> TeamOf(Me) & 1) != 0;
    // 事件在世界里的哪一点。ShipHole、HullHit 的 P 和 V 是船坐标（船开走了、换了画质，洞还在船上），其余的本来就是世界坐标
    public Vector3 Where(in Ev e) => e.T is EvT.ShipHole or EvT.HullHit or EvT.Planks or EvT.DeckHit && (uint)e.A < (uint)At.Length ? At[e.A] * G(e.P) : G(e.P);
    // 这件事我方看不看得见（声音、画面、战报都先问它）。各类事件看谁，见 teams.md 事件表“谁看得见”一列；编号先查范围，A 不一定是船
    public bool Show(in Ev e)
    {
        bool S(int i) => (uint)i < (uint)Seen.Length && Seen[i]; bool Our(int i) => (uint)i < (uint)Ships.Length && Mate(B.S[i].Own); if (SeeAll) return true; int me = 1 << TeamOf(Me);
        switch (e.T)
        {
            case EvT.Over: return true; case EvT.Msg: return e.Fac == 255 || e.Fac == Me; case EvT.Contact or EvT.Lost: return e.C == TeamOf(Me); case EvT.Signal or EvT.Lock or EvT.Jam: return Our(e.A);
            case EvT.Ram or EvT.Bump or EvT.Grapple or EvT.Ungrapple or EvT.BoardGo or EvT.Taken: return S(e.A) || S(e.B);
            case EvT.TorpGo: { int i = B.Torps.Find(e.B); return Our(e.A) || i >= 0 && (B.Torps[i].Seen & me) != 0; } case EvT.MineLay: { int i = B.Mines.Find(e.B); return Our(e.A) || i >= 0 && (B.Mines[i].Seen & me) != 0; }
            case EvT.MslGo: { int i = B.Msls.Find(e.B); return S(e.A) || i >= 0 && (B.Msls[i].Seen & me) != 0; }
            case EvT.Boom or EvT.Airburst or EvT.Splash or EvT.UnderBoom or EvT.MineBlow or EvT.ChargeBlow or EvT.TorpDud or EvT.MslDead or EvT.MslMiss or EvT.Bomb or EvT.PlaneLost or EvT.Ditch: return Near(G(e.P));     // 不看是谁干的：视距外的船打过来的水柱照样看得见
            case EvT.TorpHit or EvT.MslHit: return S(e.A) || Near(G(e.P)); default: return S(e.A) || e.A < 0 && Near(G(e.P));
        }
    }
    // 我方有船在能看见这一点的地方
    bool Near(Vector3 p) { for (int i = 0; i < Ships.Length; i++) if (B.S[i].S is SState.Ok or SState.Struck or SState.Prize or SState.Sinking && Mate(B.S[i].Own)) { var o = At[i].Origin; float dx = o.X - p.X, dz = o.Z - p.Z, r = MathF.Min(Env.Vis, SeaM.Horizon(Ships[i].H.Bridge.Y, MathF.Max(10, p.Y))); if (dx * dx + dz * dz < r * r) return true; } return false; }
    public float WaterY(float x, float z) { float d = Map.Depth(x, z); return d <= 0 ? 0 : Env.Waves.Y(x, z, Ph) * Waves.Shoal(d); }                 // 和模拟里的 B.WaterY 同一个数
    public void Mount(int k, out float yaw, out float el) { ref var a = ref A.M[k]; ref var b = ref B.M[k]; yaw = a.Yaw + M0.Wrap(b.Yaw - a.Yaw) * Al; el = Mathf.Lerp(a.El, b.El, Al); }   // k 是全场的炮座编号：Ships[i].MO + 第几座
    public Color FacCol(int f) { var q = Setup.Fleets[f]; return new Color(q.R, q.G, q.B); }
    public static Vector3 G(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z); public static System.Numerics.Vector3 N(Vector3 v) => new(v.X, v.Y, v.Z);
}

// 海战画面用哪些部件，按这个次序准备和走帧。画面组在自己的文件里实现 ViewReg，界面组实现 UiReg，把对应的那一格换掉；没换的用替身，没有替身的就空着
public sealed partial class SeaViewParts
{
    public ISeaPart Sky, Water, Coast, Deep, Ships, Wake, Wreck, Crew, Planes, Fx, Sound, Marks;     // 天光、海面、海岸、水下、船、尾迹、残骸和落水者、船员、飞机导弹、特效、声音、界面画在海上的线和圈
    static partial void ViewReg(SeaViewParts p); static partial void UiReg(SeaViewParts p); public static string Stubs = "";                                    // Stubs=all：强制用替身
    public static List<ISeaPart> All() { var p = new SeaViewParts { Sky = new SeaSky(), Water = new StubWater(), Ships = new StubShips(), Fx = new StubFx() }; if (Stubs != "all") { ViewReg(p); UiReg(p); } return [.. new[] { p.Sky, p.Water, p.Coast, p.Deep, p.Ships, p.Wake, p.Wreck, p.Crew, p.Planes, p.Fx, p.Sound, p.Marks }.Where(q => q != null)]; }
}
