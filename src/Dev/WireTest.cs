using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;
using NV = System.Numerics.Vector3;

namespace Era.Dev;

// 接线检查：真的 Battle、真的弹道和破坏、真的车炮飞机记录，全套画面部件。
//   dev=WireTest map=m000 side=fr:nap,gb:nap at=x,z r=90 until=40 [late=1] [scene=bomb|rigs|both|none] shot= / tour= out=
// late=0 从头开着画面放到 until 秒；late=1 先在没有画面的情况下算到 until 秒再打开。两种拍出来的要一样。
// 到点以后停住，比较模拟和画面两份 LandState 的指纹，打印每种事件出现了几次
public sealed class WireTest : IDev
{
    Main _m; Stage _s; Shelling _x; float _until; bool _told; int _n; readonly System.Diagnostics.Stopwatch _w = System.Diagnostics.Stopwatch.StartNew(); readonly Dictionary<EvT, int> _seen = [];

    public void Start(Main m)
    {
        _m = m; _until = m.Num("until", 40); bool late = m.Num("late", 0) > 0; var scene = m.Arg("scene", "both"); var o = m.FromArgs(); var set = Skirmish.Build(o); Registry.Init(); ISystem Make(Battle b) => _x = new Shelling(b, scene, m); Battle.Mods.Add(Make); Battle b; try { b = new Battle(set); } finally { Battle.Mods.Remove(Make); }
        _x.Stop = _until; if (late) { while (b.T < _until) b.Step(); _x.Prints[b.Tick] = b.L.Hash(); } var h = new SimHost(b) { Paused = late }; m.Stage = _s = m.MakeStage(); _s.SeeAll = true; _s.Shot = m.Args.ContainsKey("shot") || m.Args.ContainsKey("tour"); _s.Q.Level = (int)m.Num("q", 2); if (m.Args.ContainsKey("views")) m.Args["tour"] = System.IO.Path.Combine(m.Arg("out", "shots"), $"views_{m.Arg("map", "m000")}_{(late ? 1 : 0)}.json"); h.Speed = m.Num("speed", 3); m.Args["wait"] = "9999999"; if (late) foreach (var e in h.Past) Count(e); _s.Open(h); _s.Prepare(); long t = _w.ElapsedMilliseconds; _s.LoadAll(); GD.Print($"{(late ? "晚开" : "一直开着")}：{b.M.N} 人 {b.Units.Count} 队，车 {b.Units.Count(u => u.Veh != null)} 机 {b.Units.Count(u => u.Air != null)} 炮 {b.Units.Sum(u => u.Guns?.Length ?? 0)}；靶心 {_x.Cx:0},{_x.Cz:0}，房 {_x.Hs.Count} 树 {_x.Ts.Count} 沙袋 {_x.Bs.Count} 铁丝 {_x.Ws.Count} 矮墙 {_x.Ls.Count} 木栅 {_x.Ks.Count} 碉堡 {_x.Ps.Count}；准备 {t} 上传 {_w.ElapsedMilliseconds - t} ms；取回旧事 {_s.Past.Count}");
        if (m.Args.TryGetValue("rel", out var c)) { var p = new Vector3(_x.Cx, b.L.D.Bare(_x.Cx, _x.Cz), _x.Cz); m.Cam.LookAtFromPosition(p + Main.Vec(c), p + Main.Vec(m.Arg("look", "0,2,0"))); }
    }
    void Count(in Ev e) => _seen[e.T] = _seen.GetValueOrDefault(e.T) + 1;

    // 走到点才让 Main 开始拍照
    public void Frame(double dt)
    {
        _n++; foreach (var e in _s.Events) Count(e); if (!_told && _s.T >= _until - .001f) { _told = true; _s.Host.Paused = true; _m.Args["wait"] = (_n + (int)_m.Num("rest", 40)).ToString(); Check(); if (_m.Args.ContainsKey("views")) Views(); }
    }
    // views=前缀：按被打坏的东西自动定几个机位，两次运行状态一样所以机位也一样
    void Views()
    {
        var L = _s.Ground; var q = new List<string>(); string pre = _m.Arg("views", "v"); void V(string n, float x, float z, float dx, float dy, float dz) { float y = L.D.Bare(x, z); string S(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); q.Add($"{{\"n\":\"{pre}_{n}\",\"cam\":[{S(x + dx)},{S(MathF.Max(y + dy, L.Y(x + dx, z + dz) + 1.6f))},{S(z + dz)}],\"look\":[{S(x)},{S(y + 1)},{S(z)}],\"fov\":40}}"); }
        V("all", _x.Cx, _x.Cz, 62, 48, 74); foreach (var (n, i) in L.Houses.Select((d, i) => (d, i)).Where(d => d.d != null).OrderBy(d => d.d.Razed ? 0 : d.d.Holes.Count > 0 ? 1 : 2).Take(2).Select((d, n) => (n, d.i))) V("house" + n, L.D.Houses[i].X, L.D.Houses[i].Z, 20 + L.D.Houses[i].R, 9, 16 + L.D.Houses[i].R);
        if (L.Felled.Count > 0) { int t = L.Felled[^1].trunk; V("tree", L.D.Trunk[t * 3], L.D.Trunk[t * 3 + 1], 24, 11, 20); } int w = Array.IndexOf(L.WireGone, true), g = Array.IndexOf(L.BagGone, true); if (w >= 0) V("wire", L.D.WireSegs[w].X, L.D.WireSegs[w].Z, 14, 7, 14); if (g >= 0) V("bag", L.D.Bags[g].X, L.D.Bags[g].Z, 12, 7, 12); if (L.Gaps.Count > 0) V("gap", L.Gaps[0].x, L.Gaps[0].z, 12, 7, 12); int k = Array.FindIndex(L.Stake, s => s <= 0); if (k >= 0) V("stake", L.D.Boxes[k].X, L.D.Boxes[k].Z, 14, 7, 14); if (L.Craters.Count > L.D.Craters.Length) V("crater", L.Craters[^1].X, L.Craters[^1].Z, 14, 8, 12);
        int many = (int)_m.Num("many", 1); var snap = _s.B;
        var rigs = _s.Units.Select(r => (r.Kind, State: snap.U[r.Id])).Where(r => r.State.Veh >= 0 || r.State.GunN > 0);
        foreach (var group in rigs.GroupBy(r => r.State.Veh < 0 ? "gun" : snap.Vehs[r.State.Veh].Dead ? "wreck" : "veh"))
        {
            int j = 0;
            foreach (var u in group.GroupBy(r => r.Kind).Select(kinds => kinds.First().State).Take(many))
            {
                string suffix = ++j == 1 ? "" : j.ToString();
                if (u.Veh >= 0) { var v = snap.Vehs[u.Veh]; V(group.Key + suffix, v.X, v.Z, 11, 5, 9); continue; }
                // 炮队中心可能正好在两门炮之间，优先对着最近开过火、还有炮手的那一门。
                var piece = snap.Guns.GetRange(u.GunO, u.GunN).OrderBy(p => p.Dead).ThenBy(p => p.Crew <= 0).ThenByDescending(p => p.T0).First();
                V("gun" + suffix, piece.X, piece.Z, 11, 5, 9);
                if (piece.Nags != 0 && !_s.Units[piece.Un].K.Modern)
                {
                    var (sn, cs) = MathF.SinCos(piece.LimDir);
                    V("tow" + suffix, piece.LimX + 4 * sn, piece.LimZ + 4 * cs, 16 * cs + 5 * sn, 6, -16 * sn + 5 * cs);
                }
            }
        }
        { int j = 0; foreach (var a in _s.Units.Where(u => u.Air != null).GroupBy(u => u.Kind).Select(e => e.First()).Take(many)) { var p = a.Air.Planes[0]; float y = L.D.Bare(p.X, p.Z); q.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{\"n\":\"{pre}_air{j++}\",\"cam\":[{p.X + 16:0.##},{p.Y - 3:0.##},{p.Z + 14:0.##}],\"look\":[{p.X:0.##},{p.Y:0.##},{p.Z:0.##}],\"fov\":40}}")); } } System.IO.File.WriteAllText(_m.Args["tour"], "[" + string.Join(",\n", q) + "]");
    }
    void Check()
    {
        ulong v = _s.Ground.Hash(); float T = _s.T; int k = (int)MathF.Floor(T * C.HZ + .02f); bool have = _x.Prints.TryGetValue(k, out ulong q); GD.Print($"T={T:F2} 第 {k} 刻：模拟 {q:x16} 画面 {v:x16} {(!have ? "没有这一刻的指纹" : q == v ? "一致" : "不一致！")}  帧 {_n}"); var L = _s.Ground;
        GD.Print($"弹坑 {L.Craters.Count - L.D.Craters.Length} 倒树 {L.Felled.Count} 塌房 {L.Houses.Count(d => d is { Razed: true })} 伤房 {L.Houses.Count(d => d != null)} 着火 {L.Burning.Count} 剪网 {L.Cuts.Count} 沙袋 {L.BagGone.Count(g => g)} 矮墙口 {L.Gaps.Count} 木栅 {L.Stake.Count(g => g <= 0)} 碉堡 {L.PillHp.Count(p => p < 100)}"); GD.Print("事件 " + string.Join(' ', _seen.OrderBy(e => e.Key).Select(e => e.Key + ":" + e.Value)));
    }

    // 剧本：给兵种该有的车、炮、飞机，照固定的种子炮击靶心周围
    public sealed class Shelling : ISystem
    {
        readonly Battle B; readonly HashSet<int> _script = []; readonly Random _r = new(7); readonly string _sc; public float Cx, Cz, R, Stop, Rest; public readonly Dictionary<int, ulong> Prints = []; public readonly List<int> Hs = [], Ts = [], Bs = [], Ws = [], Ps = []; public readonly List<(float x, float z, float y)> Ls = [], Ks = []; readonly PhysDb P = PhysDb.Get; int _k;
        float F(float a, float b) => a + (b - a) * _r.NextSingle();
        public Shelling(Battle b, string scene, Main m)
        {
            B = b; _sc = scene; R = m.Num("r", 90); Rest = m.Num("quiet", 3); var D = b.L.D; if (m.Args.TryGetValue("at", out var a)) { var p = a.Split(','); Cx = float.Parse(p[0]); Cz = float.Parse(p[1]); }
            else
            {
                // aim=house|bag|wire|low|stake|tree|pill：炸哪种东西最多的地方；不写就什么都要一点
                float best = -1; var aim = m.Arg("aim", ""); var T = new Dictionary<string, (float w, int cap, (float x, float z)[] p)> { ["house"] = (3, 8, [.. D.Houses.Select(h => (h.X, h.Z))]), ["bag"] = (1, 6, [.. D.Bags.Select(h => (h.X, h.Z))]), ["wire"] = (1, 6, [.. D.WireSegs.Select(h => (h.X, h.Z))]), ["pill"] = (2, 4, [.. D.Pills.Select(h => (h.X, h.Z))]), ["stake"] = (1, 6, [.. D.Boxes.Where(b => b.Thin).Select(b => (b.X, b.Z))]), ["low"] = (1, 6, [.. D.Low.SelectMany(l => Enumerable.Range(0, (int)(l.L.Len / 9)).Select(i => l.L.Pt(i * 9))).Select(p => (p.x, p.z))]), ["tree"] = (.05f, 60, [.. Enumerable.Range(0, D.TrunkNext.Length).Select(i => (D.Trunk[i * 3], D.Trunk[i * 3 + 1]))]) };
                for (int j = -9; j <= 9; j++) for (int i = -9; i <= 9; i++) { float x = i * 50, z = j * 50, s = -M0.Hyp(x, z) * .004f; foreach (var (k, q) in T) { if (aim != "" && aim != k) continue; int n = q.p.Count(p => M0.Hyp(p.x - x, p.z - z) < R * .7f); s += (aim == "" ? Math.Min(n, q.cap) : n) * q.w; } if (s > best) { best = s; Cx = x; Cz = z; } }
            }
            bool In(float x, float z, float k = 1) => M0.Hyp(x - Cx, z - Cz) < R * k; for (int i = 0; i < D.Houses.Length; i++) if (In(D.Houses[i].X, D.Houses[i].Z)) Hs.Add(i); for (int i = 0; i < D.TrunkNext.Length; i++) if (In(D.Trunk[i * 3], D.Trunk[i * 3 + 1])) Ts.Add(i); for (int i = 0; i < D.Bags.Length; i++) if (In(D.Bags[i].X, D.Bags[i].Z)) Bs.Add(i); for (int i = 0; i < D.WireSegs.Length; i++) if (In(D.WireSegs[i].X, D.WireSegs[i].Z)) Ws.Add(i); for (int i = 0; i < D.Pills.Length; i++) if (In(D.Pills[i].X, D.Pills[i].Z)) Ps.Add(i);
            foreach (var b2 in D.Boxes) if (b2.Thin && In(b2.X, b2.Z)) Ks.Add((b2.X, b2.Z, b2.Y + b2.H * .5f)); foreach (var l in D.Low) for (float s = 0; s < l.L.Len; s += 9) { var (x, z, _, _) = l.L.Pt(s); if (In(x, z, .8f)) Ls.Add((x, z, D.Bare(x, z))); }
        }
        AmmoDef A(string k) => P.AmmoBy.TryGetValue(k, out var a) ? a : throw new Exception("没有弹种 " + k);

        public void Start()
        {
            if (_sc is "rigs" or "both") foreach (var u in B.Units)
                {
                    if (u.Veh != null || u.Air != null || u.Guns != null) continue; // 实战模块已接管的车炮飞机保持原样
                    var k = u.K; if (k.Vh == null && k.Ac == null && k.GunKey == null) continue;
                    _script.Add(u.Id); int n = Math.Max(1, k.Raw.TryGetProperty("n", out var q) && q.ValueKind == System.Text.Json.JsonValueKind.Number ? q.GetInt32() : 1);
                    if (k.Vh != null) { u.Veh = new VehRec { Key = k.Vh, X = u.X, Z = u.Z, Y = B.L.Y(u.X, u.Z), Dir = u.Dir }; Off(u); }
                    else if (k.Ac != null) { u.Air = new AirRec { Key = k.Ac }; for (int i = 0; i < Math.Min(n, 4); i++) u.Air.Planes.Add(new AirRec.Plane { Rotor = 1, Bombs = 4, Rockets = 8 }); Off(u); }
                    else if (k.GunKey != null) { int c = k.Modern ? 1 : Math.Max(1, u.N0 / 6); u.Guns = new GunPiece[c]; for (int i = 0; i < c; i++) { var g = u.Guns[i] = new GunPiece { Model = k.GunKey, Dir = u.Dir, Set = true, Crew = 6 }; u.Spot((i - (c - 1) / 2f) * 11, 0, out g.X, out g.Z); g.Y = B.L.Y(g.X, g.Z); g.Px = g.X; g.Py = g.Y; g.Pz = g.Z; g.Pdir = g.Dir; g.Tm = 3 + i; } for (int i = 0; i < u.N0; i++) { int w = Math.Min(c - 1, i / 6); u.Spot((w - (c - 1) / 2f) * 11 + (i % 6 - 2.5f) * .8f, -3, out B.M.X[u.O + i], out B.M.Z[u.O + i]); } }
                }
        }
        void Off(Unit u) { for (int i = u.O; i < u.O + u.N0; i++) B.M.St[i] = Do.Off; }
        void Say(EvT t, NV p, NV v = default, int a = -1, int b = -1, int c = -1, float f = 0, float g = 0, string s = null) => B.Say(new Ev { T = t, P = p, V = v, A = a, B = b, C = c, F = f, G = g, S = s });

        public void Think() { if (B.Tick - 1 >= (Stop - 1) * C.HZ) Prints[B.Tick - 1] = B.L.Hash(); if (_sc is "bomb" or "both" && B.T < Stop - Rest && B.Tick % 6 == 0) Shell(); }
        // 走位：车兜圈子，炮车挂着走再停下放列，飞机绕场飞
        public void Move()
        {
            if (_sc is not ("rigs" or "both")) return; float T = B.T, dt = C.DT; foreach (var u in B.Units)
            {
                if (!_script.Contains(u.Id)) continue;
                if (u.Veh is { } v) { v.Px = v.X; v.Py = v.Y; v.Pz = v.Z; v.Pdir = v.Dir; bool go = (T + u.Id * 1.7f) % 18 < 11 && !v.Dead; v.Sp = go ? MathF.Min(7, B.Db.Veh[v.Key].V) : 0; v.Dir = M0.Wrap(v.Dir + (go ? .12f : 0) * dt); float s = v.Sp * dt; v.X += MathF.Sin(v.Dir) * s; v.Z += MathF.Cos(v.Dir) * s; v.OdoL += s; v.OdoR += s; v.Y = B.L.Y(v.X, v.Z); u.X = v.X; u.Z = v.Z; u.Dir = v.Dir; u.Speed = v.Sp; for (int i = 0; i < 8; i++) v.Tur[i] = .5f * MathF.Sin(T * .35f + u.Id + i); if (u.Id % 5 == 2 && T > 8 && !v.Dead) { v.Dead = v.Burning = true; v.DeadT = T; v.FireT = T; v.Hp = 0; Say(EvT.HullPen, new(v.X, v.Y + 1.2f, v.Z), new(MathF.Cos(v.Dir) * 600, 0, -MathF.Sin(v.Dir) * 600), u.Id, -1, 0, 75); Say(EvT.HullDead, new(v.X, v.Y + 1, v.Z), default, u.Id); if (u.Id % 10 == 2) { v.Soot = 1; v.TossT = T; Say(EvT.Cookoff, new(v.X, v.Y + 1, v.Z), default, u.Id); } } }
                else if (u.Air is { } a) { for (int i = 0; i < a.Planes.Count; i++) { var p = a.Planes[i]; p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; p.Pp = p.P; p.Pr = p.R; var D = B.Db.Air[a.Key]; float V = D.Hel ? 30 : MathF.Min(D.V, 90), q = 170 + 40 * i, w = V / q, t = T * w + u.Id * 1.3f + i * .4f; p.V = V; p.X = Cx + MathF.Sin(t) * q; p.Z = Cz + MathF.Cos(t) * q; p.Y = B.L.D.Bare(p.X, p.Z) + (D.Hel ? 35 : 75) + 8 * i; p.H = M0.Wrap(t + C.PI / 2); p.R = -MathF.Atan(V * w / 9.81f); if (B.Tick <= 1) { p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; p.Pr = p.R; } u.X = p.X; u.Z = p.Z; } }
                else if (u.Guns is { } g) foreach (var q in u.Guns) { bool go = T < 9; q.Limbered = q.Moving = go; q.Set = !go; float s = go ? 1.5f * dt : 0; q.Dir = go ? u.Dir + C.PI : u.Dir; q.X += MathF.Sin(u.Dir) * s; q.Z += MathF.Cos(u.Dir) * s; q.Y = B.L.Y(q.X, q.Z); q.Odo -= s; u.Speed = go ? 1.5f : 0; if (!go && T > 13 && T - q.T0 > 6 + (u.Id + Array.IndexOf(g, q)) % 5) { q.T0 = T; q.Tm = 6; Say(EvT.Gun, new(q.X + MathF.Sin(q.Dir) * 1.8f, q.Y + 1.1f, q.Z + MathF.Cos(q.Dir) * 1.8f), new(MathF.Sin(q.Dir) * 400, 20, MathF.Cos(q.Dir) * 400), u.Id, Array.IndexOf(g, q), 0, 0); } }
                if (u.Guns != null && T < 9) { float dx = MathF.Sin(u.Dir) * 1.5f * dt, dz = MathF.Cos(u.Dir) * 1.5f * dt; u.X += dx; u.Z += dz; for (int i = u.O; i < u.O + u.N0; i++) if (B.M.Alive[i] != 0) { B.M.X[i] += dx; B.M.Z[i] += dz; B.M.V[i] = 1.5f; } } else if (u.Guns != null) for (int i = u.O; i < u.O + u.N0; i++) B.M.V[i] = 0;
            }
        }
        public void Act() { }
        public void After() { }

        void Shell()
        {
            int k = _k++; var L = B.L; float an = F(0, C.TAU), q = MathF.Sqrt(F(0, 1)) * R, x = Cx + MathF.Sin(an) * q, z = Cz + MathF.Cos(an) * q; void Boom(string am, float X, float Z, float up = .05f) => B.Phys.Explode(new Boom { P = new(X, L.Y(X, Z) + up, Z), V = new(0, -200, 0), Burst = A(am).Burst, Man = -1, Un = -1, In = -1, Fac = 255 });
            void Solid(string am, float X, float Y, float Z, float v, float from = 130) { float a = F(0, C.TAU); var p = new NV(X + MathF.Sin(a) * from, 0, Z + MathF.Cos(a) * from); p.Y = MathF.Max(L.Y(p.X, p.Z) + 2.5f, Y + 3); var t = new NV(X, Y, Z); if (!B.Phys.Aim(A(am), p, t, default, false, out var V, out _)) V = NV.Normalize(t - p) * v; B.Phys.Fire(new Shot { P = p, V = V, Ammo = (short)A(am).Id, Man = -1, Un = -1, Tgt = -1, Fac = 255, SkipVeh = -1, SkipBox = -1 }); }
            switch (k % 12)
            {
                case 0 when Hs.Count > 0: { var h = L.D.Houses[Hs[_r.Next(Hs.Count)]]; Solid("g12_ball", h.X, h.By + F(1, h.H), h.Z, 400); break; }
                case 1 when Hs.Count > 0: { var h = L.D.Houses[Hs[_r.Next(Hs.Count)]]; Boom("w155_he", h.X + F(-.7f, .7f) * h.W, h.Z + F(-.7f, .7f) * h.D); break; }
                case 2 or 8 when Ts.Count > 0: { int t = Ts[_r.Next(Ts.Count)]; Boom("w155_he", L.D.Trunk[t * 3] + F(-2, 2), L.D.Trunk[t * 3 + 1] + F(-2, 2)); break; }
                case 3 when Bs.Count > 0: { var g = L.D.Bags[Bs[_r.Next(Bs.Count)]]; Boom("w75_he", g.X + F(-1, 1), g.Z + F(-1, 1)); break; }
                case 4 when Ws.Count > 0: { var g = L.D.WireSegs[Ws[_r.Next(Ws.Count)]]; Boom("w75_he", g.X + F(-1, 1), g.Z + F(-1, 1)); break; }
                case 5 when Ls.Count > 0: { var g = Ls[_r.Next(Ls.Count)]; if (k % 24 < 12) L.Flatten(B, g.x, g.z, 1.6f, MathF.Sin(an), MathF.Cos(an)); else Boom("w75_he", g.x, g.z); break; }
                case 7: { var h = Hs.Count > 0 ? L.D.Houses[Hs[_r.Next(Hs.Count)]] : null; if (h != null) L.Ignite(B, new(h.X, h.By + 1, h.Z), 2); else B.Phys.Heat(new HeatSrc { P = new(x, L.Y(x, z), z), R = 4, Kw = 300, Dur = 25, Un = -1, Fac = 255 }); break; }
                case 9: B.Phys.Heat(new HeatSrc { P = new(x, L.Y(x, z) + .3f, z), R = 3.5f, Kw = 260, Dur = 20, Un = -1, Fac = 255 }); break;
                case 6 when Ks.Count > 0: { var g = Ks[_r.Next(Ks.Count)]; if (k % 24 < 12) Boom("w75_he", g.x + F(-1, 1), g.z + F(-1, 1)); else Solid("g12_ball", g.x, g.y, g.z, 400); break; }
                case 10: for (int i = 0; i < 14; i++) Solid(i % 2 == 0 ? "pilum" : "hg_mills", x + F(-6, 6), L.Y(x, z), z + F(-6, 6), 25, 22); break;
                case 11 when Ps.Count > 0: { var g = L.D.Pills[Ps[_r.Next(Ps.Count)]]; Solid("w155_he", g.X, g.Y + g.H * .5f, g.Z, 500, 100); break; }
                default: Boom(k % 3 == 0 ? "bomb_250" : k % 3 == 1 ? "w155_he" : "mrt81_he", x, z); break;
            }
        }
    }
}
