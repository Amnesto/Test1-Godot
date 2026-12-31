using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 水池：只让航行这一组走，别的都停着，舵和车由测试直接给。船是照真船的长宽吃水、排水量、航速另外写的，不依赖资料
public static partial class SeaMoveTest
{
    // 真船。TurnD 只有查得到的才填；没填的看估得准不准
    static readonly ShipType[] Real = [
        new() { Key = "t_olym", Name = "奥林匹亚斯号三列桨船", Prop = Prop.OarSail, Hull = Hull0.Wood, L = 34.9f, B = 5.45f, Dr = 1.1f, Fb = 2.2f, Disp = 47, Crew = 200, Rowers = 170, Kt = 6, KtOar = 9, MastTop = 11, RamK = 1, Oars = [27, 27, 31] },
        new() { Key = "t_74", Name = "贝洛纳级 74 炮舰", Prop = Prop.Sail, Hull = Hull0.Wood, L = 51.2f, B = 14.3f, Dr = 6.4f, Fb = 6, Disp = 2850, Crew = 600, Kt = 11, MastTop = 54 },
        new() { Key = "t_war", Name = "勇士号铁甲舰", Prop = Prop.Steam, Hull = Hull0.Iron, L = 115.8f, B = 17.8f, Dr = 8.2f, Fb = 5, Disp = 9284, Crew = 700, Kt = 14.3f, MastTop = 40 },
        new() { Key = "t_yash", Name = "八岛号战列舰", Prop = Prop.Steam, Hull = Hull0.Steel, L = 113.4f, B = 22.5f, Dr = 8.1f, Fb = 6, Disp = 12320, Crew = 740, Kt = 18.3f, Screws = 2, MastTop = 35, RamK = 1, TurnD = 226 },
        new() { Key = "t_tbd", Name = "三十节级驱逐舰", Prop = Prop.Steam, Hull = Hull0.Steel, L = 66, B = 6.3f, Dr = 2.0f, Fb = 2.4f, Disp = 390, Crew = 60, Kt = 30, Screws = 2, Dd = true, MastTop = 14 },
        new() { Key = "t_iowa", Name = "衣阿华号战列舰", Prop = Prop.Turbine, Hull = Hull0.Steel, L = 262, B = 33, Dr = 11, Fb = 8, Disp = 57500, Crew = 2700, Kt = 32.5f, Screws = 4, MastTop = 50, TurnD = 744 },
        new() { Key = "t_flet", Name = "弗莱彻号驱逐舰", Prop = Prop.Turbine, Hull = Hull0.Steel, L = 112.5f, B = 12, Dr = 4.2f, Fb = 4, Disp = 2500, Crew = 330, Kt = 36.5f, Screws = 2, Dd = true, MastTop = 28 },
        new() { Key = "t_yam", Name = "大和号战列舰", Prop = Prop.Turbine, Hull = Hull0.Steel, L = 256, B = 38.9f, Dr = 10.9f, Fb = 7, Disp = 69000, Crew = 2500, Kt = 27, Screws = 4, MastTop = 52, TurnD = 640 },
        new() { Key = "t_nim", Name = "尼米兹号航空母舰", Prop = Prop.Nuclear, Hull = Hull0.Steel, L = 317, B = 40.8f, Dr = 11.3f, Fb = 16, Disp = 97000, Crew = 5700, Kt = 31.5f, Screws = 4, MastTop = 62, Nuke = true },
        new() { Key = "t_gato", Name = "小鲨鱼级潜艇", Prop = Prop.Diesel, Hull = Hull0.Steel, L = 95, B = 8.3f, Dr = 5.2f, Fb = 1.5f, Disp = 1850, Crew = 66, Kt = 20.5f, KtSub = 8.75f, Screws = 2, MastTop = 9, Sub = true, Deep = 90 },
        new() { Key = "t_pt", Name = "埃尔科 80 尺鱼雷艇", Prop = Prop.Diesel, Hull = Hull0.Wood, L = 23.6f, B = 5.4f, Dr = 1.1f, Fb = 1.6f, Disp = 51, Crew = 14, Kt = 41, Screws = 3, Small = true, MastTop = 6 }];

    static void Setup() { var d = SeaDb.Get; foreach (var t in Real) { if (d.Ship.ContainsKey(t.Key)) continue; t.Id = d.Ships.Length; t.Eras = [.. GameDb.Get.SeaEras.Select(e => e.Key)]; t.Src = "测试"; t.Scenario = true; d.Ships = [.. d.Ships, t]; d.Ship[t.Key] = t; } Sea("t_calm", 0, 0, 80); Sea("t_flat", 14, 0, 80); Sea("t_open", 14, 1.6f, 90, 285); Sea("t_storm", 34, 5, 160, 255); }
    static SeaMapDef Sea(string key, float kt, float hs, float len, float from = 0, float depth = 400, params LandPatch[] land) { var d = SeaDb.Get; if (d.Map.TryGetValue(key, out var m)) return m; m = new SeaMapDef { Key = key, Name = key, WindKt = kt, WindFrom = from, SwellH = hs, SwellL = len, SwellFrom = from, Base = depth, Ocean = land.Length == 0, Land = land, Year = 1 }; d.Map[key] = m; return m; }

    // 瞭望：谁在哪都看得见。水池里只有航行这一组在跑，侦察那一组的表是空的
    sealed class Lookout : StubSense { public override bool Sees(SeaShip s, int ship) => true; public override bool Knows(SeaShip s, int ship, out Era.Sim.Sea.Contact c) { var q = B.Ships[ship]; c = new Era.Sim.Sea.Contact { X = q.P.X, Z = q.P.Z, Dir = q.P.Dir, V = q.Way.V, At = B.Tick, EyeAt = B.Tick, Known = 3, By = By.Eye }; return q.Here; } }

    sealed class Tank
    {
        public readonly SeaBattle B; public readonly Motion M; public readonly Action Open; readonly SeaOut _o = new(); public SeaShip S => B.Ships[0]; public Vector3 Wind; public int Hits; public readonly List<Ev> Ev = []; public readonly List<Harm> Harm = [];
        // 两条以内各算一方，再多就前一半一方、后一半一方；排在原点往左各隔 gap 米
        public Tank(string map, float gap, params string[] types) : this(20000, map, gap, types) { }
        public Tank(float R, string map, float gap, string[] types)
        {
            Setup(); var s = new SeaSetup { Map = map, Seed = 1, R = R }; var m = SeaDb.Get.Map[map]; float w = SeaM.Compass(m.WindFrom) + C.PI, u = m.WindKt * SeaC.Knot; s.Wind = Wind = new Vector3(MathF.Sin(w) * u, 0, MathF.Cos(w) * u); s.SwellH = m.SwellH; s.SwellL = m.SwellL; s.SwellDir = w; string era = GameDb.Get.SeaEras[11].Key, nat = SeaDb.Get.Navies.First(q => q.Era == era).Nat;
            for (int i = 0; i < types.Length; i++) { int side = types.Length > 2 ? i * 2 / types.Length : i; if (s.Fleets.Count <= side) s.Fleets.Add(new SeaFleet { Nation = nat, Era = era, Name = "甲" + side }); s.Fleets[side].Ships.Add(new ShipSetup { Type = types[i], X = i * gap, Dir = C.PI }); }
            B = new SeaBattle(s, true); M = (Motion)B.Sys.Motion; B.Sys.Sense = new Lookout { B = B }; Open = (Action)Delegate.CreateDelegate(typeof(Action), B, typeof(SeaBattle).GetMethod("Open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)); Open(); foreach (var q in B.Ships) { q.P.Dir = q.Q.Dir = C.PI; q.Way = new Way { Puff = 1 }; q.SailTo = 0; q.Vel = default; q.A = new Axes(q.P); q.Plan.Act = Act.Go; q.Plan.ByPlayer = true; q.Plan.Pace = SpeedP.Full; q.Plan.Dir = q.P.Dir; q.K.Skill = .8f; }
        }
        // 走 sec 秒。think 引水员也干活；不然舵和车就是 Helm 里那两个数
        public Tank Go(float sec, Action<SeaShip> each = null, bool think = false, bool touch = false)
        {
            int n = (int)MathF.Round(sec * SeaC.HZ); for (int i = 0; i < n; i++)
            {
                B.Tick++; Open(); B.Wind = Wind; if (think) foreach (var q in B.Ships) M.Think(q, _o); foreach (var q in B.Ships) { M.Move(q, _o); q.A = new Axes(q.P); } if (touch) { B.Hits.Clear(); M.Touch(); Hits += B.Hits.N; Take(B.Main); } Take(_o); if (each != null) foreach (var q in B.Ships) each(q);
            }
            return this;
        }
        void Take(SeaOut o) { foreach (var e in o.Ev.Span) Ev.Add(e with { Time = B.T }); Harm.AddRange(o.Harm.Span); o.Ev.Clear(); o.Harm.Clear(); o.New.Clear(); }
        public Tank Helm(float dir, float kt, int i = 0) { var s = B.Ships[i]; s.Helm.Dir = M0.Wrap(dir); s.Helm.Speed = kt * SeaC.Knot; return this; }
        // 已经稳稳走着 kt 节
        public Tank Run(float kt, float dir = C.PI, int i = 0) { var s = B.Ships[i]; s.P.Dir = dir; s.Way.V = kt * SeaC.Knot; s.Way.Power = 1; s.Way.OarL = s.Way.OarR = 1; s.Way.Sail = s.SailTo = 1; return Helm(dir, kt, i); }
    }

    // 满舵转圈：战术直径（转 180 度时横着挪开多远）、进距、转 90 和 180 度几秒、稳定以后的圈和航速、斜着走几度、往外歪几度
    static (float td, float adv, float t90, float t180, float r, float v, float drift, float heel) Circle(string type, float kt, int sign = -1)
    {
        var t = new Tank("t_calm", 0, type); var s = t.S; float top = t.M.Top(s, C.PI) / SeaC.Knot; if (kt <= 0) kt = top; t.Run(kt); t.Go(30); t.Helm(C.PI, kt); float x0 = s.P.X, z0 = s.P.Z, ang = 0, last = s.P.Dir, t90 = 0, t180 = 0, td = 0, adv = 0, T = 0; s.Way.Puff = 1;
        t.Go(600, q => { q.Helm.Dir = M0.Wrap(q.P.Dir + sign * 1.5f); float d = M0.Wrap(q.P.Dir - last); last = q.P.Dir; ang += d * sign; T += SeaC.DT; if (t90 == 0) adv = MathF.Max(adv, z0 - q.P.Z); if (t90 == 0 && ang >= C.PI / 2) t90 = T; if (t180 == 0 && ang >= C.PI) { t180 = T; td = MathF.Abs(q.P.X - x0); } });
        return (td, adv, t90, t180, M0.Hyp(s.Way.V, s.Way.Side) / MathF.Abs(s.Way.Turn), s.Way.V / SeaC.Knot, s.Way.Drift * 57.3f, s.P.Roll * 57.3f * sign);
    }


    // 帆船在 kt 节风里，船头离风 off 度，稳下来多快（节）、往下风漂几度、歪几度
    static (float kt, float lee, float heel, SeaShip s) Beat(string type, float kt, float off, Action<SeaShip> hurt = null, float sec = 1500)
    {
        var t = new Tank("t_calm", 0, type); t.Wind = new Vector3(0, 0, -kt * SeaC.Knot); var s = t.S; s.P.Dir = off * C.PI / 180; hurt?.Invoke(s); t.Helm(s.P.Dir, 30); s.Way.Sail = s.SailTo = 1; t.B.Wind = t.Wind; s.Way.Brace = Math.Clamp(M0.Wrap(C.PI - s.P.Dir) * .5f, -.64f, .64f); s.Way.V = 1; t.Go(sec); return (s.Way.V / SeaC.Knot, s.Way.Drift * 57.3f, s.P.Roll * 57.3f, s);
    }

    // 甲以 kt 节撞乙的船舷，乙停着。返回撞进去的相对速度、撞掉的动能（兆焦）、破口（平方米）、撞完两船的速度
    static (float v, float mj, float hole, float va, float vb, float turn) Rammed(string a, string b, float kt, float at = 0, float ang = 90, float vb = 0) => Rammed(a, b, kt, at, ang, vb, out _);
    // 撞完以后乙身上挨的伤，拿去给损伤那一组接着算
    internal static List<Harm> RamHarm(string a, string b, float kt, float at, float ang) { Rammed(a, b, kt, at, ang, 0, out var t); return t.Harm.Where(h => h.Ship == 1).ToList(); }
    static (float v, float mj, float hole, float va, float vb, float turn) Rammed(string a, string b, float kt, float at, float ang, float vb, out Tank t)
    {
        t = new Tank("t_calm", 0, a, b); var x = t.B.Ships[0]; var y = t.B.Ships[1]; float d = ang * C.PI / 180; y.P.X = 0; y.P.Z = 0; y.P.Dir = 0; y.Way.V = vb * SeaC.Knot; t.Helm(0, vb, 1); y.Way.Power = 0;
        x.P.Dir = d; x.P.X = -MathF.Sin(d) * (x.H.L * .5f + y.H.B * .5f / MathF.Max(.2f, MathF.Sin(d)) + 8); x.P.Z = at * y.H.L - MathF.Cos(d) * (x.H.L * .5f + 8); x.Way.V = kt * SeaC.Knot; x.Way.OarL = x.Way.OarR = 0; x.W.OarL = x.W.OarR = y.W.OarL = y.W.OarR = 0; x.W.Engine = y.W.Engine = 0; t.Helm(d, kt); foreach (var q in t.B.Ships) { q.A = new Axes(q.P); q.Vel = default; }
        t.Open(); t.Go(30, touch: true); float mj = 0, hole = 0, v = 0; foreach (var h in t.Harm) { if (h.K == HarmK.Hole) hole += h.A; if (h.K == HarmK.Shock && h.Ship == 1) mj += h.A * .001f; } foreach (var e in t.Ev) if (e.T is EvT.Ram or EvT.Bump) v = MathF.Max(v, e.F); return (v, mj, hole, x.Way.V, M0.Hyp(y.Way.V, y.Way.Side), y.Way.Turn);
    }

    // 一群船在一块不大的水面上各走各的，到了头就换个方向。只看引水员躲不躲得开
    static (int n, float v, float box) Crowd(string type, float kt, int n, float sec, uint seed = 5)
    {
        var t = new Tank("t_flat", 0, [.. Enumerable.Repeat(type, n)]); t.Wind = new Vector3(7, 0, 0); t.B.Wind = t.Wind; float l = t.S.H.L, box = 14 * l, v = kt * SeaC.Knot; for (int i = 0; i < n; i++) { var s = t.B.Ships[i]; var r = new Rand(seed, 0, i, Use.SeaMove, 90); s.P.X = (i % 4 - 1.5f) * box / 4 + r.R(-1, 1) * l; s.P.Z = (i / 4 - 1) * box / 3 + r.R(-.4f, .4f) * l; t.Run(kt, .5f, i); s.Plan.Dir = s.P.Dir; s.Plan.Pace = SpeedP.Auto; s.Plan.Speed = v; }
        t.Open(); t.Go(sec, s => { if (M0.Hyp(s.P.X, s.P.Z) > box * .55f && (t.B.Tick + s.Id * 7) % 100 == 0) { var r = new Rand(seed, t.B.Tick, s.Id, Use.SeaMove, 91); s.Plan.Dir = M0.Wrap(MathF.Atan2(-s.P.X, -s.P.Z) + r.R(-.8f, .8f)); } }, think: true, touch: true);
        int c = 0; float max = 0; foreach (var e in t.Ev) if (e.T is EvT.Bump or EvT.Ram) { c++; max = MathF.Max(max, e.F); } return (c, max, box);
    }
}
