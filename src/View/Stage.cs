using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 画质。Level 0 流畅 1 均衡 2 精细 3 极致；Far 是“细节距离”的倍数，自动档会改它和 Scale
public sealed class Quality
{
    public int Level = 2; public float Far = 1, Scale = 1; public bool Auto = true; T4 P<T4>(T4 a, T4 b, T4 c, T4 d) => Level switch { 0 => a, 1 => b, 2 => c, _ => d };
    public float Hero => P(4f, 9f, 17f, 30f) * Far; public float Lod0 => P(14f, 32f, 55f, 95f) * Far; public float Lod1 => P(55f, 140f, 230f, 420f) * Far; public float Lod2 => P(230f, 480f, 800f, 1400f) * Far;          // 士兵各档网格用到多远
    public float Detail => P(1.5f, 1.8f, 2.3f, 3f) * Far; public int ShadowSize => P(2048, 4096, 4096, 8192); public float ShadowFar => P(300f, 420f, 520f, 700f); public int Msaa => P(0, 4, 4, 8); public bool Ssao => Level > 0; public float Grass => P(0f, 230f, 330f, 460f); public float Blade => P(0f, 92f, 150f, 220f); public int Blades => P(0, 9, 13, 15); public float Crop => P(230f, 380f, 560f, 720f); public float TreeFull => P(18f, 36f, 62f, 110f) * Far; public float Tree => P(160f, 310f, 480f, 720f) * Far; public int Smoke => P(3000, 5500, 9000, 14000); public int Corpses => P(600, 1800, 100000, 100000); public int Debris => P(180, 420, 800, 1300);
}

// 一个画面部件。Prepare 在后台线程读文件、算数据；Load 和 Frame 在主线程；Unload 释放自己建的 Rid 和节点
public interface IPart { void Prepare(Stage s); void Load(Stage s); void Frame(Stage s); void Unload(Stage s); }

// 所有部件共用的场面：镜头、快照、时间、地形、可见性。部件之间只通过它和事件交流
public sealed class Stage : IScene
{
    // 给两边共用的部件看的那一面（IScene）。陆战自己的部件照旧直接用字段
    Node3D IScene.Root => Root; Rid IScene.Scenario => Scenario; Camera3D IScene.Cam => Cam; Quality IScene.Q => Q; bool IScene.Shot => Shot; bool IScene.Paused => Host.Paused; Vector3 IScene.Eye => Eye; float IScene.Fovk => Fovk; float IScene.Dt => Dt; double IScene.Real => Real; float IScene.Clock => T; Vector3 IScene.Wind => Wind;
    Sim.Sky IScene.Sky => Setup.Sky; float IScene.Hour => Setup.Hour; System.Text.Json.JsonElement IScene.Desc => Land.Desc; Mood IScene.Light(System.Text.Json.JsonElement pal) => new(Setup.Sky, Setup.Hour, pal); float IScene.Floor(float x, float z) => Land.Bare(Math.Clamp(x, -5000, 5000), Math.Clamp(z, -5000, 5000)); float IScene.ShadowFar => Q.ShadowFar;
    Vector3 IScene.Sun { get => Sun; set => Sun = value; } float IScene.Night { get => Night; set => Night = value; } float IScene.Rain { get => Rain; set => Rain = value; } float IScene.Snow { get => Snow; set => Snow = value; } float IScene.Haze { get => Haze; set => Haze = value; } Color IScene.SunCol { get => SunCol; set => SunCol = value; }

    public Node3D Root; public Rid Scenario; public Camera3D Cam; public readonly Quality Q = new(); public SimHost Host; public BattleSetup Setup; public GameDb Db = GameDb.Get;
    public LandData Land; public LandState Ground;                                  // Ground 是画面自己的一份，靠事件和模拟保持一致（LandState.Apply），主线程随便读写
    public Snap A, B; public float Al, T, Dt; public double Real; public bool Shot;  // 前后两份快照、插值比例、插值后的战场时间（和 Snap 里各种时间同一个钟）、这一帧的真实秒数
    public readonly List<Ev> Events = []; readonly Queue<Ev> _late = new();          // 这一帧画面走到的事件
    public byte Me; public bool SeeAll; public readonly HashSet<int> Sel = []; public Unit[] Units; // Units 里只许读不会变的：Id Fac Kind K Cls Big Name O N0 Era
    public Vector3 Sun = new Vector3(-.55f, .60f, .50f).Normalized(), Wind; public float Night, Rain, Snow, Haze; public Color SunCol = new(1, .94f, .84f); // Sun 指向太阳；由天空部件填
    public Vector3 Eye; readonly Plane[] _fr = new Plane[6]; public float Fovk = 1; // Fovk：和 40 度视角相比远处要放大几倍来选网格档
    public readonly List<IPart> Parts = []; public readonly Dictionary<Type, IPart> By = [];
    // 画面打开以前发生过的、留下痕迹的事：弹坑和炸点的焦痕、地上的火、插着的箭。各部件在 Load 里照着补，晚打开的画面和一直开着的一样
    public readonly List<Ev> Past = []; public readonly Queue<Ev> Fresh = new(); int _cap = 60000; public Stage Old; // Old：换画质时被替换的那一份，Load 期间还活着，可以从它那里拷贴图

    // Fresh：近 36 秒里冒过烟、扬过尘的事。特效照着把还没散的烟补上

    public T Part<T>() where T : class, IPart => By.GetValueOrDefault(typeof(T)) as T;
    public void Add(IPart p) { Parts.Add(p); By[p.GetType()] = p; }

    // old：同一场仗换一份画面，地形状态和旧事接着用
    public void Open(SimHost h, Stage old = null)
    {
        Host = h; Setup = h.Battle.Setup; Old = old; if (old != null) { Land = old.Land; Ground = old.Ground; Past.AddRange(old.Past); foreach (var e in old.Fresh) Fresh.Enqueue(e); } else { Land = LandData.Load(Setup.MapFile); Ground = new LandState(Land); foreach (var e in h.Past) { Ground.Apply(e); if (Marks(e)) Past.Add(e); if (Smokes(e) && e.Time > h.B.T - 36) Fresh.Enqueue(e); } }
        A = h.A; B = h.B; Units = h.Battle.Units.ToArray(); T = old != null ? old.T : B.T; Wind = new Vector3(Setup.Wind.X, Setup.Wind.Y, Setup.Wind.Z); if (Wind.LengthSquared() < .01f) Wind = new Vector3(2.2f, 0, .8f);
    }
    public void Prepare() => Parallel.ForEach(Parts, new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => p.Prepare(this));
    public void LoadAll() { foreach (var p in Parts) p.Load(this); Old = null; }
    public void Close() { Host?.Stop(); for (int i = Parts.Count - 1; i >= 0; i--) Parts[i].Unload(this); }
    // 接过旧画面还没播的事件，换上去的那一帧叫
    public void Follow(Stage old) { while (old._late.Count > 0) _late.Enqueue(old._late.Dequeue()); Real = old.Real; Old = null; }
    static bool Marks(in Ev e) => e.T switch { EvT.Crater or EvT.Fire or EvT.Flare => true, EvT.Boom => e.F > .05f, EvT.Impact or EvT.HitMan => (e.T == EvT.HitMan || e.G <= 0) && (uint)e.C < PhysDb.Get.Ammo.Length && PhysDb.Get.Ammo[e.C].Sticks, _ => false };
    static bool Smokes(in Ev e) => e.T is EvT.Shot or EvT.Gun or EvT.Launch or EvT.Boom or EvT.Airburst or EvT.RoofFall or EvT.Raze or EvT.PanelFall or EvT.HullPen or EvT.HullDead or EvT.Cookoff or EvT.AirDead;
    // 记下这一件。太多了就忘掉三分钟以前的箭（早就收走了）
    void Keep(in Ev e) { if (Smokes(e)) { while (Fresh.Count > 0 && (Fresh.Peek().Time < T - 36 || Fresh.Count > 20000)) Fresh.Dequeue(); Fresh.Enqueue(e); } if (!Marks(e)) return; Past.Add(e); if (Past.Count < _cap) return; float t = T - 180; Past.RemoveAll(q => q.T is EvT.Impact or EvT.HitMan && q.Time < t); _cap = Math.Max(60000, Past.Count * 2); }

    public void Frame(double dt)
    {
        Real += dt; Dt = (float)Math.Min(dt, .1); Host.Frame((float)dt); A = Host.A; B = Host.B; Al = Host.Alpha; T = A.T + (B.T - A.T) * Al; foreach (var e in Host.NewEvents) _late.Enqueue(e); Events.Clear(); while (_late.Count > 0 && _late.Peek().Time <= T + .001f) Events.Add(_late.Dequeue()); foreach (var e in Events) { Ground.Apply(e); Keep(e); }
        Eye = Cam.GlobalPosition; Fovk = MathF.Tan(Mathf.DegToRad(20)) / MathF.Tan(Mathf.DegToRad(Cam.Fov) / 2); var f = Cam.GetFrustum(); for (int i = 0; i < 6; i++) _fr[i] = f[i]; foreach (var p in Parts) p.Frame(this);
    }

    // 球在不在镜头里。可以多线程调用
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public bool Sees(Vector3 c, float r) { for (int i = 0; i < 6; i++) if (_fr[i].DistanceTo(c) > r) return false; return true; }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public Vector3 Man(int i) => new(Mathf.Lerp(A.X[i], B.X[i], Al), Mathf.Lerp(A.Y[i], B.Y[i], Al), Mathf.Lerp(A.Z[i], B.Z[i], Al));
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public float ManDir(int i) => A.Dir[i] + M0.Wrap(B.Dir[i] - A.Dir[i]) * Al;
    public static Vector3 G(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z); public static System.Numerics.Vector3 N(Vector3 v) => new(v.X, v.Y, v.Z);
    // 玩家看得见这个编队吗。看不见的不画、不出声
    public bool Shown(int u) => SeeAll || Units[u].Fac == Me || Setup.Factions[Units[u].Fac].Team >= 0 && Setup.Factions[Units[u].Fac].Team == Setup.Factions[Me].Team || (B.U[u].SeenBy >> Me & 1) != 0;
    public Color FacCol(byte f) { var q = Setup.Factions[f]; return new Color(q.R, q.G, q.B); }
}
