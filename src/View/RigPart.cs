using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 坐在、骑在、站在机器上的人和拉炮的马。由士兵部件照着画：M 是脚底（马是四蹄中间）的位姿，Kind 是兵种包的名字，带 @drv 的用骑马的动作组；
// Set 动作组，Clip 动作名，T 从动作开头算起的秒数（循环动作自己取余），Cut 0 全画 1 坐着只画上半身 2 站着只画上半身
public struct Seat { public M34 M; public string Kind, Set, Clip; public float T, Look, Scale; public byte Cut; public bool Horse, Dead; public int Un; }

// 炮、车辆、飞机、飞行中的弹。每台机器一个实例，零件的位姿写进骨头贴图。士兵部件在它后面画，读同一帧的 Seats
public sealed partial class RigPart : IPart
{
    public readonly List<Seat> Seats = [];
    Stage _s; Rid _sc; bool _open; BonePool _bp; readonly Dictionary<string, RigView> _rv = []; readonly Dictionary<string, Task<RigModel>> _wait = []; static readonly Dictionary<string, string> _nw = []; float _l0, _l1, _l2, _l3; float _now, _dt;
    VehState[] _veh = []; AirState[] _air = []; readonly List<GunState> _gun = []; Marks _mk; Ropes _ro; Discs _dc;

    // 兵种属于哪国哪个时期：决定用哪套漆和标志。缴获的车涂德军的
    public static string Nat(Kind k)
    {
        if (J.B(k.Raw, "cap")) return "de"; lock (_nw) if (_nw.Count == 0) foreach (var p in GameDb.Get.Raw.GetProperty("NW").EnumerateObject()) _nw[p.Name] = p.Value.GetString();
        return _nw.TryGetValue(k.Id[..Math.Min(2, k.Id.Length)], out var n) ? n : "gb";
    }
    // 不管哪国用都是同一套漆的一战车
    static string PaintOf(string veh, string nat) { var r = RigLib.Info("veh_" + veh).GetProperty("rig"); return r.TryGetProperty(nat, out _) ? nat : r.EnumerateObject().First().Name; }
    static bool Modern(string gun) => RigLib.Has("gun_" + gun);
    static string GunKey(string gun) => Modern(gun) ? "g/" + gun : System.IO.File.Exists(Assets.D($"units/{gun}.u")) ? "o/" + gun : null;

    // 一个兵种要用到的全部模型
    public static IEnumerable<string> Needs(Kind k)
    {
        if (k.Vh != null) { yield return $"v/{k.Vh}/{PaintOf(k.Vh, Nat(k))}"; yield return "p/rng/"; yield return "p/hch/" + Nat(k); yield return "p/hcq/" + Nat(k); }
        if (k.Raw.TryGetProperty("pair", out var pr) && pr.ValueKind == JsonValueKind.String && RigLib.Has("veh_" + pr.GetString())) yield return $"v/{pr.GetString()}/{PaintOf(pr.GetString(), Nat(k))}";
        if (k.Ac != null && RigLib.Has("air_" + k.Ac)) { yield return "a/" + k.Ac; if (RigLib.Info("air_" + k.Ac).GetProperty("parts").EnumerateArray().Any(e => e.GetProperty("k").GetString() == "core")) yield return "x/" + k.Ac; foreach (var s in Stores(k.Ac)) yield return "s/" + s; }
        if (k.GunKey != null && GunKey(k.GunKey) is { } g) { yield return g; if (g[0] == 'g') yield return "g/crate"; if (TowOf(k) is { } t) yield return "o/" + t.Limber; }
    }

    // 这个兵种会在 Seats 里出现的人和马，士兵部件可以先读好（坐在直升机里的步兵是那支步兵自己的包，不在这里）
    public static IEnumerable<string> Men(Kind k)
    {
        if (k.Vh != null && k.Crew != null) yield return k.Crew; if (k.Ac != null && (k.Pilot ?? k.Crew) is { } p) yield return p;
        if (k.GunKey != null && TowOf(k) is { } t) { foreach (var h in Enumerable.Range(0, t.Horses).Select(t.Horse).Distinct()) yield return h; yield return t.Nag == 'n' ? k.Model + "@drv" : k.Model; }
    }

    public void Prepare(Stage s)
    {
        RigLib.Open(); _open = true; var need = new HashSet<string>(); foreach (var u in s.Units) foreach (var k in Needs(u.K)) need.Add(k);
        foreach (var a in s.Host.Battle.Ph.Ammo) if (a != null && RigLib.IsShell(a.Look)) need.Add("s/" + a.Look); foreach (var g in s.B.Guns) if (g.Model != null && GunKey(g.Model) is { } q) need.Add(q);
        Parallel.ForEach(need, new ParallelOptions { MaxDegreeOfParallelism = 8 }, k => RigLib.Get(k)); foreach (var k in need) _wait[k] = Task.FromResult(RigLib.Get(k));
    }

    public void Load(Stage s)
    {
        _s = s; _sc = s.Scenario; _bp = new BonePool(); _mk = new Marks(_sc); _ro = new Ropes(_sc); _dc = new Discs(_sc); _veh = new VehState[s.Units.Length]; _air = new AirState[s.Units.Length]; foreach (var k in _wait.Keys.ToArray()) View(k);
    }

    // 要一种模型；还没读好就先返回空，读好了自然会出来
    RigView View(string key)
    {
        if (_rv.TryGetValue(key, out var v)) return v; if (!_wait.TryGetValue(key, out var t)) { _wait[key] = Task.Run(() => RigLib.Get(key)); return null; }
        if (!t.IsCompleted) return null; if (t.IsFaulted) { GD.PrintErr($"模型 {key}: {t.Exception.InnerException}"); _rv[key] = null; return null; } return _rv[key] = new RigView(t.Result, _sc);
    }

    public void Frame(Stage s)
    {
        _now = s.T; _dt = s.Dt; float f = (s.Q.Level switch { 0 => .55f, 1 => .8f, 2 => 1f, _ => 1.6f }) * s.Q.Far * s.Fovk; _l0 = 17 * f; _l1 = 42 * f; _l2 = 125 * f; _l3 = 420 * f; /* 走样误差控制在一个像素上下 */ Seats.Clear(); foreach (var v in _rv.Values) v?.Begin(); _bp.Begin(s.Rain, s.Snow); _mk.Begin(); _ro.Begin(); _dc.Begin();
        foreach (var e in s.Events) OnEvent(e); Vehicles(); Guns(); Planes(); Shells(); foreach (var v in _rv.Values) v?.Flush(); _bp.Flush(); _mk.Flush(); _ro.Flush(); _dc.Flush();
    }

    void OnEvent(in Ev e)
    {
        switch (e.T)
        {
            case EvT.HullHit or EvT.HullPen: if (e.A >= 0 && e.A < _veh.Length && _veh[e.A] is { } v) Hit(v, e); break;
            case EvT.Cookoff: if (e.A >= 0 && e.A < _veh.Length && _veh[e.A] is { } w && w.TossT < 0) w.TossT = e.Time; break;
            case EvT.Bail: if (e.A >= 0 && e.A < _veh.Length && _veh[e.A] is { } b) b.Left = true; break;
        }
    }

    // 放一台机器：挑档位、影子，领骨头。看不见也没影子就返回 false
    bool Put(RigView v, in M34 m, float burn, float mud, float seed, float rl, float rr, float shake, out Span<M34> bones, bool shadow = true)
    {
        bones = default; var c = m.O; float r = v.M.R, d = c.DistanceTo(_s.Eye), k = Math.Clamp(r / 4.2f, .45f, 4); bool see = _s.Sees(c + new Vector3(0, r * .25f, 0), r); int l = -1, sh = -1;
        if (see) l = d < _l0 * k ? 0 : d < _l1 * k ? 1 : d < _l2 * k ? 2 : d < _l3 * k ? 3 : 4; if (shadow && d < _s.Q.ShadowFar + r && (see || d < 40 + r * 3 || _s.Sees(c, r + 30))) sh = d < 45 * k ? 2 : d < 170 * k ? 3 : 4; if (l < 0 && sh < 0) return false;
        int n = v.M.Bones.Length, o = _bp.Take(n); v.Add(l, sh, new RInst { M = m, C0 = rl, C1 = rr, C2 = shake, C3 = _now * 31, X = o, Y = burn, Z = mud, W = seed }); bones = _bp.At(o, n); return true;
    }
    // 只有一根骨头的小东西：弹、箱子、舱盖。用公共的单位矩阵
    void One(string key, in M34 m, float seed, float burn = 0, float mud = .3f, float far = 700)
    {
        var v = View(key); if (v == null) return; float r = v.M.R * MathF.Max(.2f, MathF.Sqrt(m.Xx * m.Xx + m.Xy * m.Xy + m.Xz * m.Xz)), d = m.O.DistanceTo(_s.Eye) / _s.Fovk; if (d > far || !_s.Sees(m.O, r)) return; float k = Math.Clamp(r / 1.2f, .12f, 1.5f); int l = d < 14 * k ? 0 : d < 40 * k ? 1 : d < 130 * k ? 2 : d < 400 * k ? 3 : 4;
        v.Add(l, d < 90 ? Math.Max(2, l) : -1, new RInst { M = m, X = 0, Y = burn, Z = mud, W = seed });
    }

    static float Wrap(float a) => M0.Wrap(a); static float Sm(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); } static float Fr(float x) => x - MathF.Floor(x); static float H1(float n) => Fr(MathF.Sin(n * 127.1f + 3.7f) * 43758.5453f);
    float LerpA(float a, float b) => a + Wrap(b - a) * _s.Al; float Lerp(float a, float b) => a + (b - a) * _s.Al; float Y(float x, float z) => _s.Ground.Y(x, z); static Vector3 Up(in M34 m) => new(m.Yx, m.Yy, m.Yz);
    // 贴着坡面放：前后左右各取 h 米远的高度
    // most：最多跟着坡歪多少弧度。战壕沿、弹坑边、窗台前后高低差很大，枪架炮架的人会把它垫平
    M34 Lie(float x, float z, float a, float h, float most = 1.6f) { float s = MathF.Sin(a) * h, c = MathF.Cos(a) * h, f = Y(x + s, z + c), b = Y(x - s, z - c), l = Y(x + c, z - s), r = Y(x - c, z + s); return M34.Pose(x, (f + b + l + r) * .25f, z, a, Math.Clamp(MathF.Atan2(f - b, 2 * h), -most, most), Math.Clamp(MathF.Atan2(l - r, 2 * h), -most, most)); }

    public string Stat() => string.Join("  ", _rv.Where(v => v.Value is { Used: > 0 }).Select(v => $"{v.Key} {v.Value.Lods()}")) + $"  骨头 {_bp.N}  三角 {_rv.Values.Sum(v => v?.Tris() ?? 0) / 1000} k  座位 {Seats.Count}";

    public void Unload(Stage s)
    {
        if (!_open) return; _open = false; foreach (var v in _rv.Values) v?.Free(); _rv.Clear(); _mk?.Free(); _ro?.Free(); _dc?.Free(); _bp?.Free(); foreach (var (k, t) in _wait) if (!Assets.Join(t)) GD.PrintErr($"模型 {k}: {t.Exception?.InnerException}"); _wait.Clear(); RigLib.Close(); _gun.Clear(); Seats.Clear(); _s = null;
    }
}
