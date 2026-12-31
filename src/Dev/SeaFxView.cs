using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 看海战特效：dev=SeaFxView scene=side|big|cal|round|deep|torp|hit|fire|mag|sink|screen|ciws|aa|msl|mhit|chaff|mast|turret|ram|bows|jet|asw|plane|storm|run  out=图 times=.1,.5,2,8（事件以后几秒各拍一格，拼成一张） cols=3 cell=800x450
//   cam=第几条船,距离,方位,俯角[,抬高]（方位从船头量，弧度）  side= sea= sky= hour= wind= t= 同主程序；n= 挑第几种
//   find=Magazine:2 lead=1.5：先悄悄打一遍，找到第二次弹药库爆炸，再从它前头 1.5 秒看起，镜头对着出事的船
//   test=1 自检：水柱公式、每一种事件都发一遍、每种船都挨一遍打外加坏输入（SeaFxOdd.cs）、八方混战、看不见的敌人不漏、换画质接得上、反复开关不漏东西；test=cost 量每帧花多少
// 帧长固定六十分之一秒，所以每次拍出来一样
public sealed partial class SeaFxView : IDev
{
    Main M; SeaStage S; SeaFx Fx; readonly List<Image> _shots = []; float[] _times = []; float _t = -1.2f; int _next; bool _fired; string _scene; Action<SeaStage> _poke; (int ship, float d, float b, float tilt, float up) _cam; Vector3 _at; bool _hold; IEnumerator<bool> _test; int _f; Rnd _r = new(9);
    static float Fl(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // 排在所有部件前头，改快照用（只在这里，正式的画面没有它）
    sealed class Hand(SeaFxView v) : ISeaPart { public void Prepare(SeaStage s) { } public void Load(SeaStage s) { } public void Frame(SeaStage s) => v._poke?.Invoke(s); public void Unload(SeaStage s) { } }

    public void Start(Main m)
    {
        M = m; if (m.Args.ContainsKey("test")) { DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); _test = Tests().GetEnumerator(); return; } _scene = m.Arg("scene", "run"); _times = [.. m.Arg("times", ".1,.5,1.5,4,10,25").Split(',').Select(Fl)]; float warm = m.Num("t", 0); var c = m.Arg("cam", "0,260,.8,12").Split(',').Select(Fl).ToArray(); _cam = ((int)c[0], c.Length > 1 ? c[1] : 260, c.Length > 2 ? c[2] : .8f, c.Length > 3 ? c[3] : 12, c.Length > 4 ? c[4] : 0);
        if (m.Args.TryGetValue("find", out var fd))
        {
            var q = fd.Split(':'); var ty = Enum.Parse<EvT>(q[0]); int n = q.Length > 1 ? int.Parse(q[1]) : 1; var b = new SeaBattle(SeaSkirmish.Build(m.SeaArgs())); Ev hit = default; while (n > 0 && !b.Over && b.T < 5400) { b.Step(); foreach (var e in b.Events) if (e.T == ty && b.T > warm && --n == 0) { hit = e; break; } b.Events.Clear(); } if (n > 0) { GD.Print($"打到 {b.T:F0} 秒也没有这件事：{fd}"); m.GetTree().Quit(1); return; }
            GD.Print($"{hit.T} 在 {hit.Time:F1} 秒 A={hit.A} B={hit.B} C={hit.C} F={hit.F:F1} G={hit.G:F1} P={hit.P}"); warm = hit.Time - m.Num("lead", 1.5f); _t = -m.Num("lead", 1.5f); _scene = "run"; _at = SeaStage.G(hit.P); bool ship = (uint)hit.A < (uint)b.Ships.Length && !m.Args.ContainsKey("place"); _hold = !ship; if (ship && c.Length > 0 && c[0] < 0 || ship && !m.Args.ContainsKey("cam")) _cam.ship = hit.A; if (ship) _cam.ship = hit.A;
        }
        S = Open(m.SeaArgs(), warm); if (_scene != "run") Stage0();
    }
    SeaStage Open(SeaSkirmish.Options o, float warm, int q = -1) { var b = new SeaBattle(SeaSkirmish.Build(o)); while (b.T < warm && !b.Over) b.Step(); var h = new SeaHost(b) { Speed = M.Num("speed", 1) }; var s = M.MakeSea(); s.Parts.Insert(0, new Hand(this)); s.Shot = true; s.SeeAll = !M.Args.ContainsKey("fog"); s.Q.Level = q >= 0 ? q : (int)M.Num("q", 2); s.Open(h); s.Prepare(); s.LoadAll(); Fx = s.Part<SeaFx>(); return s; }

    void Aim() { var (n, d, b, tl, up) = _cam; n = Math.Clamp(n, 0, S.Ships.Length - 1); var t = S.At[n]; float yaw = t.Basis.GetEuler().Y + b, p = tl * MathF.PI / 180; var at = (_hold ? _at : t.Origin) + new Vector3(0, up + MathF.Min(14, 4 + .02f * d), 0); at.Y = MathF.Max(at.Y, 1); var e = at + new Vector3(MathF.Sin(yaw) * MathF.Cos(p), MathF.Sin(p), MathF.Cos(yaw) * MathF.Cos(p)) * d; e.Y = MathF.Max(e.Y, 2.4f); M.Cam.Fov = M.Num("fov", 40); M.Cam.LookAtFromPosition(e, at); M.Cam.Near = .3f; }

    public void Frame(double dt)
    {
        if (_test != null) { if (!_test.MoveNext()) { _test = null; M.GetTree().Quit(_bad); } return; } if (S == null) return; const float D = 1 / 60f; _f++; Aim(); S.Frame(D); if (_f < 20) return; _t += D; if (!_fired && _t >= 0) { _fired = true; if (_scene != "run") Go(); }
        if (_next < _times.Length && _t >= _times[_next] + D * 1.5f) { _next++; _shots.Add(M.GetViewport().GetTexture().GetImage()); if (_next == _times.Length) Sheet(); }
    }
    void Sheet()
    {
        var c = M.Arg("cell", "800x450").Split('x'); int w = int.Parse(c[0]), h = int.Parse(c[1]), n = Math.Min(_shots.Count, (int)M.Num("cols", 3)), rows = (_shots.Count + n - 1) / n; Image o; if (_shots.Count == 1) o = _shots[0]; else { o = Image.CreateEmpty(n * w, rows * h, false, _shots[0].GetFormat()); for (int k = 0; k < _shots.Count; k++) { var im = _shots[k]; im.Resize(w, h, Image.Interpolation.Lanczos); o.BlitRect(im, new Rect2I(0, 0, w - 3, h - 3), new Vector2I(k % n * w, k / n * h)); } } string f = M.Arg("out", ProjectSettings.GlobalizePath("res://shots/fx.png")); o.SavePng(f);
        GD.Print($"{f}：T={S.T:F1} 画了 {Fx.Smoke.Drawn} 粒（活着 {Fx.Smoke.Alive}） 白沫 {Fx.Foam.Drawn} 尾烟 {Fx.Trails.Drawn} 灯 {Fx.Lamps.Lit}"); S.Close(); S = null; M.GetTree().Quit();
    }

    // ---- 摆出来的场面 ----
    int N0 => (int)M.Num("n", 0); Vector3 On(int ship, float x, float y, float z) => S.At[ship] * new Vector3(x, y, z);
    void Put(EvT t, Vector3 p, Vector3 v = default, int a = -1, int b = 0, int c = 0, float f = 0, float g = 0) => S.Events.Add(new Ev { T = t, Time = S.T, P = SeaStage.N(p), V = SeaStage.N(v), A = a, B = b, C = c, F = f, G = g, Fac = 255 });
    int Ammo(Func<AmmoDef, bool> f, float mm) { int best = -1; float bd = 1e9f; for (int i = 0; i < S.Db.Ammo.Length; i++) { var a = S.Db.Ammo[i]; if (!f(a)) continue; float d = MathF.Abs((a.Dc > 0 ? a.Dc : a.DRef) * 1000 - mm); if (d < bd) { bd = d; best = i + SeaC.AmmoBase; } } return best; }
    readonly List<(float t, Action f)> _plan = []; void At(float t, Action f) => _plan.Add((t, f));
    void Stage0() { _poke = s => { for (int i = _plan.Count - 1; i >= 0; i--) if (_fired && _t >= _plan[i].t) { var f = _plan[i].f; _plan.RemoveAt(i); f(); } if (_fired) _keep?.Invoke(s); }; }
    Action<SeaStage> _keep;
    void Go()
    {
        int id = Math.Clamp(_cam.ship, 0, S.Ships.Length - 1); var q = S.Ships[id]; var H = q.H; switch (_scene)
        {
            case "side": At(0, () => Broad(id, 1)); _keep = s => Puffed(s, id); if (M.Args.ContainsKey("twice")) At(M.Num("twice", 6), () => Broad(id, 1)); break;
            case "big": At(0, () => { for (int i = 0; i < H.Mounts.Length; i++) { ref readonly var m = ref H.Mounts[i]; if (m.Gun < 0 || S.Db.Guns[m.Gun].Cal < M.Num("cal", 120) || m.K == MountK.Port) continue; ref var b = ref S.B.M[q.MO + i]; float yaw = M.Num("yaw", 1.4f); S.A.M[q.MO + i].Yaw = b.Yaw = yaw; S.A.M[q.MO + i].El = b.El = .25f; int am = S.Db.Guns[m.Gun].Shells[0]; Put(EvT.Gun, S.At[id] * SeaStage.G(m.P), S.At[id].Basis * new Vector3(MathF.Sin(yaw), .25f, MathF.Cos(yaw)) * 800, id, i, am, m.Barrels); } }); _keep = s => { for (int i = 0; i < H.Mounts.Length; i++) { ref readonly var m = ref H.Mounts[i]; if (m.Gun < 0 || S.Db.Guns[m.Gun].Cal < M.Num("cal", 120)) continue; s.A.M[q.MO + i].Yaw = s.B.M[q.MO + i].Yaw = M.Num("yaw", 1.4f); s.A.M[q.MO + i].El = s.B.M[q.MO + i].El = .25f; } }; break;
            case "cal": { float[] mm = [20, 40, 76, 127, 152, 203, 305, 381, 460]; for (int i = 0; i < mm.Length; i++) { int a = Ammo(x => x.Shape != DragShape.Sphere && !x.Smoke && x.V0 > 300, mm[i]); var p = On(id, -H.B - 40, 0, -260 + i * 62); p.Y = S.WaterY(p.X, p.Z); GD.Print($"{mm[i]} → {S.Db.AmmoOf(a).Name} {S.Db.AmmoOf(a).M:F0} 千克 水柱 {SeaFx.Tall(S.Db.AmmoOf(a)):F0} 米"); At(0, () => Put(EvT.Splash, p, default, id, 0, a, S.Db.AmmoOf(a).M)); } break; }
            case "round": { float[] mm = [90, 130, 165, 175, 280]; for (int i = 0; i < 12; i++) { int a = Ammo(x => x.Shape == DragShape.Sphere, mm[i % 5]); var p = On(id, H.B * .5f + 12 + 18 * _r.F(), 0, (i - 6) * 7); p.Y = S.WaterY(p.X, p.Z); int k = i; At(i * .06f, () => { Put(EvT.Splash, p, default, -1, 0, a, S.Db.AmmoOf(a).M); if (k % 3 == 0) Put(EvT.Ricochet, p, S.At[id].Basis * new Vector3(-90, 8, 0), -1, 2, a); }); } break; }
            case "deep": { float[] d = [6, 15, 30, 60]; for (int i = 0; i < 4; i++) { var p = On(id, H.B * .5f + 70, -d[i], -90 + i * 62); float k = d[i]; At(0, () => Put(EvT.UnderBoom, p, default, id, 0, 0, M.Num("kg", 136), k)); } break; }
            case "torp": At(0, () => Put(EvT.TorpHit, On(id, H.HalfAt(H.L * .12f, -3), -3, H.L * .12f), default, id, id, 0, M.Num("kg", 280))); break;
            case "hit": { float[] mm = M.Arg("mm", "90,130,165").Split(',').Select(Fl).ToArray(); for (int i = 0; i < 10; i++) { float z = H.L * (-.36f + .08f * i), y = H.Fb * (.35f + .4f * (i % 3) * .5f), c = mm[i % mm.Length]; int a = Ammo(x => (x.Shape == DragShape.Sphere) == M.Args.ContainsKey("ball"), c); float kg = M.Args.ContainsKey("ball") || i % 3 == 2 ? 0 : S.Db.AmmoOf(a).Burst >= 0 ? S.Db.BurstOf(S.Db.AmmoOf(a).Burst).W : 0; int k = i; At(i * .12f, () => Put(k % 4 == 3 ? EvT.HullHit : EvT.ShipHole, new Vector3(H.HalfAt(z, y), y, z), new Vector3(-400, 0, 0), id, 0, a, c, kg)); } break; }
            case "fire": { float f = M.Num("k", .6f); _keep = s => { foreach (var x in new[] { s.A, s.B }) { x.S[id].Fire = f; for (int c = 0; c < Math.Min(3, H.Comps.Length); c++) x.C[q.CO + H.Comps.Length * (c + 1) / 5].Fire = f; } }; break; }
            case "mag": At(0, () => Put(EvT.Magazine, On(id, 0, H.Fb, H.L * .22f), default, id, 0, 0, M.Num("kg", q.T.Disp * 4))); break;
            case "sink": bool own = M.Args.ContainsKey("scuttle"); At(0, () => Put(own ? EvT.Scuttle : EvT.Sinking, S.At[id].Origin, default, id)); _keep = s => { float u = Math.Clamp(_t / M.Num("over", 40), 0, 1.02f); foreach (var x in new[] { s.A, s.B }) { ref var b = ref x.S[id]; b.S = u > 1 ? SState.Sunk : own ? SState.Scuttled : SState.Sinking; b.Sink = u; b.P.Y = -(H.Dep + 3) * u * u; b.P.Roll = .5f * u; b.P.Pitch = .2f * u; } s.At[id] = SeaStage.Tr(s.B.S[id].P); }; break;
            case "screen": _keep = s => { foreach (var x in new[] { s.A, s.B }) { x.S[id].Smoking = true; x.Clouds.N = 0; float now = s.T; for (int i = 0; i < 64; i++) { float age = now - (_t0 + i * 4); if (age < 0) break; if (x.Clouds.A.Length < 80) x.Clouds.A = new Cloud[128]; float r = 42 + age * .66f; var p = _p0 + s.Wind * .8f * age + S.Vel[id] * (i * 4); x.Clouds.A[x.Clouds.N++] = new Cloud { Id = 100000 + i, K = 0, P = SeaStage.N(p + new Vector3(0, 10, 0)), R = r, H = 26, Den = .86f, T = age, Life = 260, Ship = id }; } } }; _t0 = S.T; _p0 = On(id, 0, 0, -H.L * .5f); break;
            case "ciws": { int k = Array.FindIndex(H.Mounts, m => m.K == MountK.Ciws || m.Gun >= 0 && S.Db.Guns[m.Gun].Auto); if (k < 0) { GD.Print("这条船没有自动炮"); break; } var g = S.Db.Guns[H.Mounts[k].Gun]; if (M.Args.ContainsKey("near")) { _hold = true; _at = S.At[id] * SeaStage.G(H.Muzzle(k, 1.4f, .2f)) + new Vector3(0, -5, 0); } for (int i = 0; i < 20; i++) { int j = i; At(i * .5f, () => { var p = S.At[id] * SeaStage.G(H.Muzzle(k, 1.4f, .2f)); Put(EvT.Ciws, p, S.At[id].Basis * new Vector3(MathF.Sin(1.4f + j * .01f), .16f, MathF.Cos(1.4f + j * .01f)), id, k, g.Shells[0], g.Rpm / 120, 1500); }); } break; }
            case "aa": for (int i = 0; i < 60; i++) { int a = Ammo(x => x.Burst >= 0, 100 + i % 3 * 13); At(i * .09f, () => Put(EvT.Airburst, On(id, 220 + 260 * _r.C(), 150 + 120 * _r.C(), 300 * _r.C()), default, a, 0, 0, 2.6f)); } break;
            case "msl": { string key = M.Arg("msl", "exo"); int k = S.Db.Msl[key].Id; At(0, () => Put(EvT.MslGo, On(id, 0, H.Fb + 3, H.L * .2f), S.At[id].Basis * new Vector3(.9f, .35f, .2f), id, 1, k, 1)); break; }
            case "mhit": At(0, () => Put(EvT.MslHit, On(id, H.HalfAt(0, 3), 3.5f, 8), default, id, 1, 0, M.Num("kg", 60), -1)); break;
            case "chaff": At(0, () => { var p = On(id, 260, 40, 60); Put(EvT.Chaff, S.At[id].Origin, p, id); S.B.Clouds.Take(new Pool<Cloud>(4) { N = 0 }); }); break;
            case "mast": At(0, () => Put(EvT.MastFall, S.At[id] * (SeaStage.G(H.Masts[0].P) + new Vector3(0, 6, 0)), default, id, 0, 0, 1.4f)); break;
            case "turret": At(0, () => Put(EvT.MountOut, S.At[id] * SeaStage.G(H.Mounts[0].P), default, id, 0, (int)MState.Gone, H.Mounts[0].Gun >= 0 ? S.Db.Guns[H.Mounts[0].Gun].Mass : 20000)); break;
            case "ram": At(0, () => Put(EvT.Ram, On(id, H.B * .5f, 1, 0), default, id, id, 0, 5, 2)); break;
            case "bows": for (int i = 0; i < 4; i++) At(i * 1.5f, () => { var p = On(id, H.B * .5f, H.Fb + 1.5f, 0); Put(M.Args.ContainsKey("gun") ? EvT.Volley : EvT.Arrow, p, S.At[id].Basis * new Vector3(.94f, .34f, 0), id, 1, M.Args.ContainsKey("gun") ? Array.FindIndex(PhysDb.Get.Ammo, a => a.Smoke && a.DRef < .02f) : Array.FindIndex(PhysDb.Get.Ammo, a => a.Sticks && a.V0 > 30), 60); }); break;
            case "jet": At(0, () => Put(EvT.Gun, On(id, 1, H.Fb + 1.5f, H.L * .45f), S.At[id].Basis * new Vector3(.3f, .1f, .95f) * 18, id, 0, Ammo(a => a.Look == "jet", 10), 1)); break;
            case "asw": Asw(id); break; case "storm": Storm(M.Num("gap", 25)); break; case "plane": Planes(id); break;
            default: GD.Print("没有这个场面：" + _scene); break;
        }
    }
    float _t0; Vector3 _p0;
    // 摆出来的齐放也要有规则里那一团炮烟：开火一秒半以后出一团
    void Puffed(SeaStage s, int id) { float kg = S.Ships[id].T.Disp * .11f, r = Math.Clamp(5.5f * MathF.Cbrt(kg), 5, 45), now = s.T; if (_t < 1.5f) return; if (_t0 == 0) { _t0 = now; var H = S.Ships[id].H; _p0 = On(id, H.B * .5f + r * .7f, r * .28f, 0); } foreach (var x in new[] { s.A, s.B }) { float age = now - _t0; x.Clouds.N = 1; x.Clouds.A[0] = new Cloud { Id = 77, K = 1, P = SeaStage.N(_p0 + s.Wind * .8f * age), R = r * (1 + age * .02f), H = r * .55f * (1 + age * .02f), Den = .8f * Math.Clamp((45 - age) / 16, 0, 1), T = age, Life = 45, Ship = id }; } }
    void Broad(int id, int side) { var q = S.Ships[id]; int tk = (int)MathF.Round(S.T * SeaC.HZ), n = 0; for (int i = 0; i < q.H.Mounts.Length; i++) if (q.H.Mounts[i].K == MountK.Port && q.H.Mounts[i].Side == side) { ref var b = ref S.B.M[q.MO + i]; b.FiredAt = tk; b.Ammo = S.Db.Guns[q.H.Mounts[i].Gun].Shells[0]; n++; } Put(EvT.Broadside, On(id, side * q.H.B * .5f, 3, 0), default, id, side, -1, n); GD.Print($"{q.T.Name} 一舷 {n} 门"); }
}
