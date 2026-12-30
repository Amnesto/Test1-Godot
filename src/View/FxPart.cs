using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 烟、火、曳光、爆炸、箭矢、碎块、天气粒子。
// 全部由快照和事件推出来；粒子的运动在显卡上算，CPU 只管产生、排序、上传。
//   FxPart.cs        总装、公共接口、事件分派
//   Fx/Recipes.cs    枪炮、爆炸、泥土、水花的配方（数字来自网页版 fx.js、w1_view.js）
//   Fx/Hands.cs      手里的枪：火光、烟、曳光的起点取画面上那支枪的膛口
//   Fx/Missiles.cs   飞着的东西、插住的箭、火箭尾迹
//   Fx/Fires.cs      房屋、车辆、飞机、地面的火；行军的尘；炊烟
//   Fx/Ambient.cs    雨、雪、落叶、风沙、鸟
public sealed partial class FxPart : IPart
{
    public Puffs Smoke; public readonly FxEnv Env = new(); public readonly Lamps Lamps = new(); public Chunks Chunks; Stage _s; float _t, _g, _far; Rnd _r = new(1234); bool _open;
    public static bool Blood = true;                                             // 血雾开关
    public float Ms;                                                             // 上一帧主线程用了几毫秒
    public float Shake;                                                          // 爆炸让镜头抖多少（米），相机自己拿去用；每秒按 exp(−5t) 减小

    // ---- 给别的部件用的接口。时间都是战场时间 Stage.T；种类见 Puffs 里的常量 ----
    // 一团烟、尘、火。s0→s1 是半径，a 浓度，delay 秒以后才出现；tint 不是 0 时代替种类自己的颜色（0xRRGGBB，线性值的平方根）
    public void Puff(Vector3 p, Vector3 v, float life, float s0, float s1, int kind, float a, float delay = 0, int tint = 0) => Smoke.Add(p.X, p.Y, p.Z, v.X, v.Y, v.Z, life, s0, s1, kind, a, _t + delay, tint);
    // 扬起一团尘土。浓度已按当地干湿处理过，wet 地面几乎不起尘
    public void Dust(Vector3 p, float size = 1, float a = .3f, Vector3 v = default) => Smoke.Add(p.X + C() * .4f * size, p.Y + .15f, p.Z + C() * .4f * size, v.X + C(), .35f + R() * .3f, v.Z + C(), 2.5f + R() * 2, .25f * size, .95f * size, Puffs.Dust, a * (.35f + .65f * Env.Dry), _t);
    // 持续烧着的火：每帧叫一次。key 相同就是同一处（房屋用房屋号，车 100000+编队号，飞机 200000+快照里的序号，其余自己定 300000 以上）；r 火场半径，k 火势 0..1。
    // 别的部件为某个 key 叫过以后，这里自己推算的那一处就不再重复冒
    public void Burn(int key, Vector3 p, float r, float k) { _ext[key] = _t; FireAt(key, p, r, k, default); }
    // 火光一闪，带照明。s 米；I 9 步枪 .. 26 重炮
    public void Flash(Vector3 p, Vector3 dir, float s, float I, float delay = 0) => Lamps.Flash(p, dir, s, I, _t + delay);
    // 持续的灯（车灯、火把、照明弹）：每帧叫一次
    public void Light(int key, Vector3 p, float I, float r, Vector3 c) => Lamps.Hold(key + 1000000, p, I, r, c, _t);
    // 一堆飞出去、会落地滚动的碎块。mat 0 土 1 砖 2 石 3 木 4 铁
    public void Debris(Vector3 p, Vector3 v, float spread, int n, float size, int mat) { for (int i = 0; i < n; i++) Chunk(p + new Vector3(C(), C(), C()) * spread, v * (.4f + .9f * R()) + new Vector3(C(), R() * .8f, C()) * v.Length() * .8f, size * (.4f + R()), mat); }
    // 炊烟、营火的位置。房屋部件在 Load 里给出烟囱口的准确位置；没给的房子这里按屋脊估计
    public void Hearth(Vector3 p, bool fire = false, int house = -1) => _hearth.Add(new Hot { P = p, Fire = fire, House = house });

    readonly Dictionary<int, float> _ext = []; readonly List<Hot> _hearth = [];
    T Lv<T>(T a, T b, T c, T d) => _s.Q.Level switch { 0 => a, 1 => b, 2 => c, _ => d };  // 按画质取值
    float R() => _r.F(); float C() => _r.F() - .5f; Vector3 Rv(float k) => new(C() * k, C() * k, C() * k);

    public void Prepare(Stage s) { _s = s; Smoke = new Puffs(s.Q.Smoke); Smoke.Prepare(s.Land); Chunks = new Chunks(s.Q.Debris); PrepProj(); }
    public void Load(Stage s)
    {
        _s = s; Env.Open(s); Smoke.Load3D(s.Scenario, Env); Lamps.Load(s.Scenario, Env, Smoke.Mat, s.Q.Level); Chunks.Load(s.Scenario); LoadProj(s); LoadFires(s); LoadAmbient(s); _t = s.T; _open = _warm = true; Recall(s);
    }

    public void Frame(Stage s)
    {
        if (!_open) return; long c0 = System.Diagnostics.Stopwatch.GetTimestamp(); float t = s.T; if (t < _t - .5f || t > _t + 20) { Smoke.Clear(); Lamps.Clear(); _t = t; } _g = Math.Clamp(t - _t, 0, .15f); _t = t; _far = s.Q.Far * s.Fovk; _tp = s.Part<TroopPart>(); Env.Frame(s, t); Lamps.Begin(Env, t); Shake *= MathF.Exp(-5 * _g); _bl *= MathF.Exp(-_g / 6);
        if (_warm) { _warm = false; Warm(s); } foreach (var e in s.Events) On(e); Rattles(s); FromHouse(s);
        Fires(s); Tread(s); Fly(s); if (Dots) TipDots(s); Ambient(s); Chunks.Frame(t, s); Smoke.Frame(s, Env, t); Lamps.End(s); Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(c0).TotalMilliseconds;
    }
    public void Unload(Stage s) { _hearth.Clear(); _src = null; if (!_open) return; _open = false; FreeAmbient(); FreeProj(); Chunks.Free(); Lamps.Free(); Smoke.Free(); }

    static float Dist(Vector3 a, Vector3 b) => a.DistanceTo(b);
    float Eye(Vector3 p) => Dist(p, _s.Eye) / _far;                              // 折算过的距离：画质低、视角宽时显得更远
    AmmoDef Ammo(int i) { var a = PhysDb.Get.Ammo; return (uint)i < a.Length ? a[i] : null; }

    // 事件 → 画面。字段约定见 Events.cs；没写明的按这里注释的理解，缺的量都有退路
    void On(in Ev e)
    {
        var P = Stage.G(e.P); var V = Stage.G(e.V); float v = V.Length(); var d = v > .01f ? V / v : new Vector3(0, 0, 1); bool unit = (uint)e.A < _s.Units.Length;
        switch (e.T)
        {
            case EvT.Shot: ShotFx(e, P, d, unit); break;
            case EvT.Gun: GunFx(e, P, d, unit); break;
            case EvT.Launch: Launch(P, d, Ammo(e.C), By(e)); break;
            case EvT.Throw: if (e.S == "flame" || v > 4 && e.F > 5) Jet(P, d, e.F); break;
            case EvT.Impact: Impact(P, V, Ammo(e.C), e.A, e.G > 0); break;
            case EvT.Ricochet: if (Ammo(e.C) is { DRef: > .04f } big) { Dirt(P, 1.2f); Trail(P, big); } else { Sparks(P, d, 4, .8f); Smoke.Add(P, new Vector3(C(), .8f, C()), 1.2f, .08f, .4f, Puffs.Dust, .25f, _t); } break;
            case EvT.Splash: Splash(P, Ammo(e.C), e.F); break;
            case EvT.HitMan: HitMan(e, P, V); break;
            case EvT.HitShield: HitShield(e, P, V); break;
            case EvT.Clash: if (Eye(P) < 90 && R() < .35f) Sparks(P, new Vector3(C(), .6f, C()).Normalized(), 3, .45f); break;
            case EvT.Fall: if (Eye(P) < 260) { bool cav = unit && _s.Units[e.A].Cls == Cls.Cav; for (int i = 0; i < (cav ? 4 : 2); i++) Dust(P + new Vector3(C(), 0, C()), cav ? 1.8f : 1, .30f); } break;
            case EvT.Boom: { var a = Ammo(e.A); var b = a is { Burst: >= 0 } ? PhysDb.Get.Bursts[a.Burst] : null; b ??= (uint)e.B < PhysDb.Get.Bursts.Length ? PhysDb.Get.Bursts[e.B] : null; Blast(P, e.F > 0 ? e.F : b?.W ?? 1, d, b, e.C); break; }
            case EvT.Airburst: { var a = Ammo(e.C) ?? Ammo(e.A); var b = a is { Burst: >= 0 } ? PhysDb.Get.Bursts[a.Burst] : null; Airburst(P, V, e.F > 0 ? e.F : b?.W ?? .3f, b, a); break; }
            case EvT.Fire: GroundFire(P, e.F > 0 ? e.F : 1.5f, e.G > 0 ? e.G : 12, V, e.A); break;
            case EvT.FireOut: if (e.A < 0) OutFire(P, e.F > 0 ? e.F : 2); break;
            case EvT.WallHit: WallHit(e, P, d, v); break;
            case EvT.PanelFall: PanelFall(e); break;
            case EvT.RoofFall: RoofFall(e.A); break;
            case EvT.Raze: Raze(e.A, V); break;
            case EvT.Core: case EvT.FortWall: case EvT.PillHit: case EvT.WallCut: if (P != Vector3.Zero) Rubble(P, 1.6f, .5f, 2, new Vector3(0, 1, 0)); break;
            case EvT.Ignite: if (e.A < 0) GroundFire(P, 1.2f, 6, default); break;
            case EvT.WireCut: for (int i = 0; i < 3; i++) Dust(P + new Vector3(C() * 3, .2f, C() * 3), 1, .25f); break;
            case EvT.HullHit: Sparks(P, -d, e.F > 30 ? 26 : e.F > 13 ? 9 : 4, e.F > 30 ? 2.2f : 1); if (e.F > 30) { Lamps.Flash(P, -d, 1.1f, 16, _t); for (int i = 0; i < 5; i++) Smoke.Add(P, -d * (1 + 2 * R()) + Rv(2), 2 + R() * 2, .2f, 1.3f, Puffs.Grey, .35f, _t); } break;
            case EvT.HullPen: Sparks(P, -d, 40, 2.6f); Lamps.Flash(P, -d, 1.6f, 22, _t); for (int i = 0; i < 9; i++) Smoke.Add(P + Rv(.8f), new Vector3(C() * 3, 1 + R() * 2, C() * 3), 2.5f + R() * 3, .3f, 1.7f, i % 3 == 0 ? Puffs.White : Puffs.Grey, .45f, _t); break;
            case EvT.HullDead: HullDead(P, e.F); break;
            case EvT.Cookoff: Cookoff(P); break;
            case EvT.TrackOff: Sparks(P, d, 10, 1.2f); for (int i = 0; i < 4; i++) Dust(P, 1.6f, .5f); break;
            case EvT.Bail: if (R() < .5f) Smoke.Add(P, new Vector3(C(), 1.2f, C()), 3, .3f, 1.4f, Puffs.Grey, .25f, _t); break;
            case EvT.AirHit: AirHit(P, V, e.F); break;
            case EvT.AirDead: AirDead(P, V); break;
            case EvT.Bomb: break;                                                // 落下的炸弹由 Fly 画
            case EvT.Flare: Flare(P, V, e.F); break;
            case EvT.Eject: for (int i = 0; i < 9; i++) Smoke.Add(P + Rv(.6f), new Vector3(C() * 3, 1 + R() * 3, C() * 3), 1.2f + R(), .25f, 1.2f, i % 3 == 0 ? Puffs.Flame : Puffs.White, .5f, _t); break;
            case EvT.Chip: break;                                                // 界面在编队头上冒的字，没有地点
            case EvT.Door: case EvT.Kick: if (Eye(P) < 200) { int n = e.T == EvT.Kick ? 2 : 9; for (int i = 0; i < n; i++) Smoke.Add(P + new Vector3(C() * .8f, .9f + C() * 1.4f, C() * .8f), new Vector3(C() * 1.6f, R() * .8f, C() * 1.6f), .7f + R() * .8f, .10f, n == 2 ? .35f : .8f, Puffs.Dust, .22f, _t); if (n > 2) Chips(P + new Vector3(0, 1, 0), V, 5); } break;
            case EvT.TreeFall: TreeFall(e, V); break;
            case EvT.Neigh: case EvT.Scream: break;                              // 只有声音
        }
    }
    void Quake(Vector3 p, float a, float r) => Shake = MathF.Max(Shake, a * MathF.Exp(-Dist(p, _s.Eye) / r));
}
