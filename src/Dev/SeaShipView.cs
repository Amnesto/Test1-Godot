using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;
using Job = Era.View.Sea.Job;

namespace Era.Dev;

// 船的画面这一组的小工具。
//   dev=SeaShipView clips=sm_jack+rw_med   打印这些兵种有哪些动作
//   dev=SeaShipView find=boat side=… max=秒   先把这场仗空跑到出现要看的东西，再从那一刻开场，镜头对准它
//   dev=SeaShipView find=… pics=看谁,方位,俯角,多远[,再走几秒];… out=图 [cols=2] [cell=960x540]   同一场仗连拍几张拼成一张。看谁：it 找到的那条船，hole:3 那条船第 3 大的破口（从外面看，方位从正侧面算），s3 第 3 条船，Gun:4 或 Gun:4@3（第 3 条船上第 4 个炮手）；方位从那条船的船头算
//     find：men 落水的人 boat 救生艇 board 接舷 sink 正在沉 broken 断船 mast 断桅 fire 大火 fly 飞着的飞机 up 刚起飞 land 正在降 lost 坠落 msl 导弹 torp 鱼雷 mine 水雷 flag 降旗 gone 沉没以后 torn 船板打烂的（holes 几平方米） cap 翻过去的 dying 大船刚开始沉 touch 飞机快着舰了；d 离多远 az 从哪边看 el 俯角 more 找到以后再等几秒 nth 第几个；job=Aa:3 对准那条船上第几个干这活的人，方位从船头算
public sealed class SeaShipView : IDev
{
    Main _m; string _f; int _id; float _d, _az, _el;
    public void Start(Main m)
    {
        _m = m; if (m.Args.ContainsKey("clips")) { foreach (var k in m.Arg("clips", "sm_jack").Split('+')) { if (!View.Assets.Has(k)) { GD.Print(k + " 没有"); continue; } var a = View.Assets.Kind(k).GetAwaiter().GetResult(); var L = a.Anim.Clips.Select(q => $"{q.Key}{(q.Value.Loop ? "~" : "")}{q.Value.T:0.0}").ToArray(); for (int i = 0; i < L.Length; i += 40) GD.Print($"{k} [{a.Anim.Name}] " + string.Join(' ', L.Skip(i).Take(40))); } m.GetTree().Quit(); return; }
        if (m.Args.ContainsKey("check")) { Check(m); return; }
        if (m.Args.TryGetValue("strip", out var sp)) { Strip(m, sp); return; }
        _f = m.Arg("find", "men"); _d = m.Num("d", 40); _az = m.Num("az", 2.3f); _el = m.Num("el", 18) * MathF.PI / 180; var sw = System.Diagnostics.Stopwatch.StartNew(); SeaParts.Stubs = m.Arg("stub", ""); var b = new SeaBattle(SeaSkirmish.Build(m.SeaArgs())); float t = m.Num("t", 0), max = m.Num("max", 3600), more = m.Num("more", 0); if (m.Args.ContainsKey("beside")) Beside(b, m.Num("beside", 1)); while (b.T < t) b.Step(); if (m.Args.ContainsKey("heel")) { b.Ships[0].F.List = m.Num("heel", 1.02f); b.Ships[0].Dmg.Live = true; } if (m.Args.ContainsKey("doom")) { var q0 = b.Ships[0]; q0.F.Why = Fate.Flood; q0.F.SinkAt = b.Tick; q0.S = SState.Sinking; q0.Dmg.Live = true; b.Leave(q0); } /* 硬把第一条船推歪，看它翻过去、沉下去 */ if (m.Args.TryGetValue("snap", out var sn)) { var a = sn.Split(','); var q1 = b.Ships[int.Parse(a[0])]; for (int k = 1; k < a.Length; k++) { b.Main.Hurt(q1.Id, HarmK.Break, Weap.Gun, -1, 255, float.Parse(a[k], CultureInfo.InvariantCulture)); for (int j = 0; j < 100; j++) b.Step(); } } /* snap=第几条船,断在哪[,再断在哪]：隔五秒断一处 */ int n = (int)m.Num("nth", 0); bool got = false;
        // find=deckhit pics=deck,1,55,38：用普通弹道打中甲板，查看弹孔、爆破及修复后状态。
        if (_f == "deckhit")
        {
            var carrier = b.Ships[0];
            if (carrier.H.Fly == null) throw new ArgumentException("第一艘船需要有飞行甲板");
            const float down = 140, dt = .25f;
            var p = carrier.World(new System.Numerics.Vector3(m.Num("dx", 2), carrier.H.Fly.Y + down * dt + .5f * C.Grav * dt * dt, m.Num("dz", 20)));
            b.Shots.Add(new SeaShot { P = p, P0 = p, V = carrier.A.Rot(-System.Numerics.Vector3.UnitY * down) + carrier.Vel,
                Ammo = (short)b.Db.AmmoBy[m.Arg("ammo", "bm_gb1000")].Id, Ship = -1, Tgt = 0, Plane = -1, Fac = 255, Mount = -1, Arm = Weap.Bomb, N = 1 });
        }
        while (b.T < max && !(got = Look(b, n, out _id)) && !b.Over) { if (m.Args.ContainsKey("lay")) foreach (var q in b.Ships) if (q.MinesLeft > 0) q.Plan.Lay = true; for (int i = 0; i < 5; i++) b.Step(); } GD.Print("find: " + (got ? $"{_f}：第 {b.T:F0} 秒出现，编号 {_id}，找了 {sw.ElapsedMilliseconds} ms" : $"{_f}：到第 {b.T:F0} 秒也没有出现")); if (!got) { m.GetTree().Quit(); return; }
        if (_f == "signal") { float at = b.T - 6; b = new SeaBattle(SeaSkirmish.Build(m.SeaArgs())); while (b.T < at) b.Step(); more = 0; } /* 旗要从发令那一刻升起，同一仗重打到发令之前再开画面 */
        for (float e = b.T + more; b.T < e;) b.Step(); var h = new SeaHost(b) { Paused = m.Args.ContainsKey("pause"), Speed = m.Num("speed", 1) }; var s = m.MakeSea(); s.Shot = true; s.SeeAll = true; s.Q.Level = (int)m.Num("q", 2); s.Open(h); s.Prepare(); s.LoadAll(); m.Sea = s;
    }
    // strip=sm_jack:gidle:12+…：一排人摆成同一个动作的前后各格，看姿势用。每个动作一行
    View.Troops _tr; readonly List<(View.KindView v, int c, int n, int row)> _st = [];
    void Strip(Main m, string sp)
    {
        _tr = new View.Troops(m.GetWorld3D().Scenario); var we = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new(.5f, .55f, .6f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .6f } }; m.AddChild(we); var L = new DirectionalLight3D { RotationDegrees = new(-45, 35, 0), LightEnergy = 1.4f }; m.AddChild(L);
        int r = 0; foreach (var q in sp.Split('+')) { var a = q.Split(':'); _st.Add((_tr.Add(View.Assets.Kind(a[0]).GetAwaiter().GetResult()), View.An.Id(a[1]), a.Length > 2 ? int.Parse(a[2]) : 12, r++)); } int w = _st.Max(q => q.n); m.Cam.Fov = 20; m.Cam.LookAtFromPosition(new(0, r * 1.15f + .5f, w * 1.12f * 1.62f + 3), new(0, r * 1.15f, 0));
    }
    void Strips() { _tr.Begin(); foreach (var (v, c, n, row) in _st) { ref readonly var K = ref v.A.Anim.By[c]; if (K.N == 0) continue; for (int i = 0; i < n; i++) { View.Inst q = default; int a = (int)(i / (float)n * K.N); q.Place(new Transform3D(new Basis(Vector3.Up, _m.Num("yaw", .5f)), new Vector3((i - (n - 1) * .5f) * 1.12f, (_st.Count - 1 - row) * 2.3f, 0)), 1); q.F0 = q.F1 = q.Prev = K.S + a; v.At(2).Grow() = q; } } _tr.Flush(); }

    // check=1：全部船型的站位过一遍。人要站在船里、脚下有东西，桨手的手够得着桨柄，每条船都有舵手、军官
    static void Check(Main m)
    {
        var db = SeaDb.Get; var hs = new SeaHulls(); var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); var hang = new System.Collections.Concurrent.ConcurrentBag<string>(); var thin = new System.Collections.Concurrent.ConcurrentBag<string>(); string wh2 = m.Arg("who", ""); int men = 0, none = 0, n = 0; double reach = 0; int rows = 0, crowd = 0; var lk = new object(); System.Threading.Tasks.Parallel.ForEach(db.Ships, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, t =>
        {
            try
            {
                var h = hs.Of(t); var k = ShipKind.Hold(t, h); if (k == null) { bad.Add(t.Key + " 没有包"); return; } while (k.Posts == null) System.Threading.Thread.Sleep(1); var P = k.Posts; int outs = 0, helm = 0, far = 0, nan = 0, r0 = 0; double q0 = 0; foreach (var p in P)
                {
                    if (!(MathF.Abs(p.P.X) < 1e5f && MathF.Abs(p.P.Y) < 1e5f && MathF.Abs(p.P.Z) < 1e5f)) { nan++; continue; } if (MathF.Abs(p.P.Z) > h.L * .62f || MathF.Abs(p.P.X) > MathF.Max(h.B * .5f + 3.2f, h.Hi.X + .5f) || p.P.Y < -h.Dr || p.P.Y > MathF.Max(h.Top, h.Hi.Y) + 1) outs++; if (p.K is Job.Helm or Job.Officer) helm++;
                    if (p.K == Job.Row && p.I < h.OarP.Length && MathF.Abs(p.A) > 1.6f) { ref readonly var o = ref h.OarP[p.I]; float d = MathF.Abs(p.P.Z - .5f - o.P.Z); q0 += d; r0++; if (d > .25f) far++; }
                }
                if (m.Args.TryGetValue("who", out var wh) && t.Key == wh) foreach (var p in P) GD.Print($"find: {p.K} {p.P.X:F2} {p.P.Y:F2} {p.P.Z:F2} 来回走 {p.Pace} 靠舷 {p.Rail}"); if (t.Key == wh2) for (float z = -h.L * .45f; z < h.L * .46f; z += h.L * .09f) GD.Print($"find: z {z:F0} 甲板 {h.DeckY(z):F1} 半宽 {h.ShapeAt(z, h.DeckY(z) - .3f):F1} 舷边空位 {k.Rail.Count(q => MathF.Abs(q.Z - z) < h.L * .045f)}"); var fl = new List<string>(); int nf = k.Floating(h, t.Key == wh2 ? fl : null); if (nf > 0) hang.Add($"{t.Key}:{nf}"); foreach (var e in fl) GD.Print("find: 悬空 " + e); if (t.Key == wh2) for (int e = 1; e < h.Pieces.Length; e++) { ref readonly var q = ref h.Pieces[e]; if (q.C.Y > h.Top * .4f) GD.Print($"find: 高处 {e} ({q.C.X:F1},{q.C.Y:F1},{q.C.Z:F1})±({q.Half.X:F1},{q.Half.Y:F1},{q.Half.Z:F1}) 归 {q.Def} 炮 {q.Mount} 桅 {q.Mast} 挂 {q.Hang} 底 {q.Base} 站在 {k.Under[e]}"); } if (t.Key == wh2) foreach (var u in h.Parts) GD.Print($"find: 上层建筑 {u.K} ({u.C.X:F1},{u.C.Y:F1},{u.C.Z:F1})±({u.Half.X:F1},{u.Half.Y:F1},{u.Half.Z:F1}) 坐在 {u.On}"); if (P.Length > 8 && !t.Sub && k.Rail.Length < 6) thin.Add($"{t.Key}:{k.Rail.Length}"); int near = CrewPlan.Crowded(h, P, !t.Raw.TryGetProperty("fam", out _)); if (near > 0) bad.Add($"{t.Key} {near} 对人站得太近"); k.Release(); lock (lk) { n++; crowd += near; men += P.Length; if (P.Length == 0) { none++; if (!t.Sub && t.L > 12) bad.Add(t.Key + " 一个人都没有"); } reach += q0; rows += r0; } if (nan > 0) bad.Add($"{t.Key} {nan} 个站位不是数"); if (outs > 0) bad.Add($"{t.Key} {outs} 个人站到船外面"); if (far > 0) bad.Add($"{t.Key} {far} 个桨手够不着桨"); if (helm == 0 && P.Length > 6 && !t.Sub && t.L > 20) bad.Add(t.Key + " 没有舵手也没有军官");
            }
            catch (Exception e) { bad.Add(t.Key + " " + e.GetBaseException().Message); }
        });
        GD.Print($"find: 上层建筑塌光以后还有东西悬空的 {hang.Count} 种 " + string.Join(" ", hang.OrderByDescending(q => int.Parse(q.Split(':')[1])).Take(50))); GD.Print($"find: 舷边站不下人的 {thin.Count} 种 " + string.Join(" ", thin.OrderBy(q => q).Take(80))); foreach (var b in bad.OrderBy(q => q).Take(60)) GD.Print("find: " + b); GD.Print($"find: 船型 {n}，站位 {men}，没有人的 {none}，桨手离桨柄平均 {reach / Math.Max(1, rows):F2} 米，站得太近的 {crowd} 对，不对的 {bad.Count}"); m.GetTree().Quit(bad.IsEmpty ? 0 : 1);
    }

    // 两边的船一对一对并排摆好，挨着，互相要接舷：看跳帮用；beside=米数 隔这么远，互相放鱼雷
    static void Beside(SeaBattle b, float gap)
    {
        var x = b.Ships.Where(s => s.Fac == 0).ToArray(); var y = b.Ships.Where(s => s.Fac == 1).ToArray(); for (int i = 0; i < Math.Min(x.Length, y.Length); i++) { var p = x[i].P; float d = (x[i].H.B + y[i].H.B) * .5f + (gap > 1 ? gap : 5); var (sn, cs) = MathF.SinCos(p.Dir); p.X += cs * d; p.Z -= sn * d; y[i].P = p; x[i].Plan.Act = y[i].Plan.Act = gap > 1 ? Act.Fight : Act.Board; x[i].Plan.Tgt = y[i].Id; y[i].Plan.Tgt = x[i].Id; if (gap > 1) foreach (var (q, o) in new[] { (x[i], y[i]), (y[i], x[i]) }) { q.Plan.Torp = TorpP.Free; q.Plan.TorpAt = 20; q.Plan.TorpTgt = o.Id; } }
    }
    static bool Look1<T>(Pool<T> p, int n, Func<T, bool> f, out int id) where T : struct, IItem { id = -1; for (int i = 0; i < p.N; i++) if (f(p.A[i]) && n-- <= 0) { id = p.A[i].Id; return true; } return false; }
    bool Look(SeaBattle b, int n, out int id)
    {
        id = -1; bool Ship(Func<SeaShip, bool> f, out int k) { k = -1; foreach (var s in b.Ships) if (f(s) && n-- <= 0) { k = s.Id; return true; } return false; } return _f switch
        {
            "deckhit" => Ship(s => s.Air.Hurt > 0, out id),
            // find=stack [who=船型]：普通交战中排烟管或底座真的失去支撑，按该船跟拍。
            "stack" => Ship(s =>
            {
                if (_m.Args.TryGetValue("who", out var key) && key != s.T.Key) return false;
                for (int k = 0; k < s.H.Parts.Length; k++)
                    if (s.H.Parts[k].K == 3 && s.Parts[k].Down == 2) return true;
                return false;
            }, out id),
            "signal" => (id = b.Events.FindLast(e => e.T == EvT.Signal && e.A >= 0 && b.Ships[e.A].Fac == 0) is { S: not null } sg ? sg.A : -1) >= 0, "men" => Look1(b.Rafts, n, q => q.K == 0 && q.Men > 4, out id), "boat" => Look1(b.Rafts, n, q => q.K == 1 && q.Men > 6, out id), "torp" => Look1(b.Torps, n, q => true, out id), "msl" => Look1(b.Msls, n, q => q.T > 1.5f, out id), "mine" => Look1(b.Mines, n, q => true, out id),
            "fly" => Look1(b.Planes, n, q => q.S is PlaneS.Cruise or PlaneS.Attack or PlaneS.Circle, out id), "up" => Look1(b.Planes, n, q => q.S == PlaneS.Climb, out id), "land" => Look1(b.Planes, n, q => q.S == PlaneS.Land && q.P.Y < 60, out id), "lost" => Look1(b.Planes, n, q => q.S is PlaneS.Fall, out id),
            "board" => Ship(s => s.Deck.Sum() > 8 && s.S == SState.Ok, out id), "sink" => Ship(s => s.S == SState.Sinking && s.F.Sink > .25f, out id), "torn" => Ship(s => s.Dmg.Shell is { Any: true } && s.Tally.Holes > _m.Num("holes", 1), out id), "broken" => Ship(s => s.F.Broken && s.S != SState.Sunk, out id), "gone" => Ship(s => s.S == SState.Sunk, out id), "fire" => Ship(s => s.W.Fire > .4f, out id), "flag" => Ship(s => s.S == SState.Struck, out id), "cap" => Ship(s => s.S == SState.Sinking && MathF.Abs(s.F.List) > .9f, out id), "dying" => Ship(s => s.S == SState.Sinking && s.H.L > 60, out id), "leave" => Ship(s => s.S is SState.Sinking or SState.Scuttled && s.F.Why != Fate.Magazine && s.Men.Fit > s.T.Crew * .3f, out id), "touch" => Look1(b.Planes, n, q => q.S == PlaneS.Land && q.Home >= 0 && Vector2.Zero.DistanceTo(new(q.P.X - b.Ships[q.Home].P.X, q.P.Z - b.Ships[q.Home].P.Z)) < b.Ships[q.Home].H.L * .62f, out id),
            "mast" => Ship(s => { for (int k = 0; k < s.H.Masts.Length; k++) if (s.Masts[k].Down == 2) return true; return false; }, out id), "any" => Ship(s => true, out id), _ => throw new ArgumentException("find 没有这一样：" + _f)
        };
    }
    // 连拍：每张先把镜头摆好走几帧（近处的人和贴图要时间换细的），再存下来
    int _pi = -1, _pw; float _pt; readonly List<Image> _pg = [];
    bool Pics(SeaStage s)
    {
        if (!_m.Args.TryGetValue("pics", out var ps)) return false; var L = ps.Split(';', StringSplitOptions.RemoveEmptyEntries); float N(string[] a, int i, float d) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : d; if (_pi < 0) { _pi = 0; _pw = 0; _pt = s.T; }
        if (_pi < L.Length)
        {
            var a = L[_pi].Split(','); Eye(s, a[0], N(a, 1, 1), N(a, 2, 15) * MathF.PI / 180, N(a, 3, 40)); if (_pw++ < 40 || s.T < _pt + N(a, 4, 0)) return true; var im = _m.GetViewport().GetTexture().GetImage(); var c = _m.Arg("cell", "960x540").Split('x'); im.Resize(int.Parse(c[0]), int.Parse(c[1]), Image.Interpolation.Lanczos); im.Convert(Image.Format.Rgb8); _pg.Add(im); if ((uint)_id < (uint)s.Ships.Length && _m.Arg("tell", "") != "") GD.Print($"find: 第 {_pi} 张 {s.T:F0} 秒 {s.Ships[_id].T.Key} 沉 {s.B.S[_id].Sink:F2} 船上还有 {s.B.S[_id].Men}/{s.Ships[_id].T.Crew} 人，画出来 {s.Part<SeaCrew>().Seen(_id)}"); _pi++; _pw = 0; _pt = s.T; if (_pi < L.Length) return true;
        }
        int cols = Math.Min(_pg.Count, (int)_m.Num("cols", 2)), w = _pg[0].GetWidth(), h = _pg[0].GetHeight(); using var o = Image.CreateEmpty(w * cols, h * ((_pg.Count + cols - 1) / cols), false, Image.Format.Rgb8); for (int i = 0; i < _pg.Count; i++) o.BlitRect(_pg[i], new Rect2I(0, 0, w, h), new Vector2I(i % cols * w, i / cols * h)); o.SavePng(_m.Arg("out", "shots/pics.png")); GD.Print("find: 存好 " + _pg.Count + " 张；" + s.Part<SeaFleetView>().Tale(_id)); _m.Args.Remove("pics"); _m.GetTree().Quit(); return true;
    }
    void Eye(SeaStage s, string who, float az, float el, float d)
    {
        int id = _id; var q = who.Split('@'); if (q.Length > 1) id = int.Parse(q[1]); Vector3 p; int n = _id; if (q[0].StartsWith("rope")) { if (s.Part<SeaCrew>() is not { Ropes: > 0 } cr) return; p = cr.RopeAt(int.Parse(q[0][4..])); goto Free; } if (q[0] == "bed") { p = s.At[_id].Origin; p.Y = 6 - s.Map.Depth(p.X, p.Z); var c2 = p + new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)) * d; _m.Cam.LookAtFromPosition(c2, p); return; } if (q[0] == "obj") { if (Thing(s) is not { } o1) return; p = o1; goto Free; }
        goto Ship; Free: {  var c1 = p + new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)) * d; if (el >= 0) c1.Y = MathF.Max(c1.Y, 1.2f); _m.Cam.LookAtFromPosition(c1, p); return; }
        Ship: if (q[0] == "deck") { p = s.At[id] * new Vector3(_m.Num("dx", 2), s.Ships[id].H.Fly.Y, _m.Num("dz", 20)); if (_pw == 1) GD.Print("find: " + s.Part<SeaFleetView>().Tale(id)); }
        else if (q[0].StartsWith("hole:")) { var hs = s.Part<SeaFleetView>()[id].Holes; if (hs.Count == 0) { GD.Print("find: 没有洞"); return; } var ho = hs[Math.Min(hs.Count - 1, int.Parse(q[0][5..]))]; p = s.At[id] * ho.P; az = ho.P.X > 0 ? 1.57f + az : -1.57f - az; if (_pw == 1) GD.Print($"find: 洞 {ho.P} 半高 {ho.R:F2} 长是高的 {ho.Asp:F1} 倍"); } else if (q[0] == "it" || q[0][0] == 's' && int.TryParse(q[0][1..], out n)) { id = Math.Clamp(n, 0, s.Ships.Length - 1); p = s.At[id].Origin + Vector3.Up * MathF.Min(6, s.Ships[id].H.Top * .2f); }
        else { var a = q[0].Split(':'); int k = a.Length > 1 ? int.Parse(a[1]) : 0; var J = Enum.Parse<Job>(a[0]); p = s.At[id].Origin; if (s.Part<SeaFleetView>()[id].K?.Posts is { } ps) for (int j = 0; j < ps.Length; j++) if (ps[j].K == J && k-- == 0) { p = s.At[id] * ((s.Part<SeaCrew>().Spot(id, j) ?? ps[j].P) + new Vector3(0, 1, 0)); break; } if (k >= 0) GD.Print($"find: 这条船没有 {q[0]} 这个站位，镜头对着船的中心"); }
        az += MathF.Atan2(s.At[id].Basis.Z.X, s.At[id].Basis.Z.Z); var c = p + new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)) * d; c.Y = MathF.Max(c.Y, 1.2f); _m.Cam.LookAtFromPosition(c, p);
    }
    // 找到的那样东西（人、艇、鱼雷、导弹、飞机，或者船）这一帧在哪；已经没了返回 null
    Vector3? Thing(SeaStage s) { var p = Where(s); return p.Y < -9000 ? null : p; }
    Vector3 Where(SeaStage s)
    {
        Vector3 P<T>(SeaSnap.Pack<T> a, SeaSnap.Pack<T> b, Func<T, System.Numerics.Vector3> f) where T : struct, IItem { int j = b.Find(_id), i = a.Find(_id); if (j < 0) return new(0, -9999, 0); return SeaStage.G(i >= 0 ? System.Numerics.Vector3.Lerp(f(a[i]), f(b[j]), s.Al) : f(b[j])); }
        return _f switch { "men" or "boat" => P(s.A.Rafts, s.B.Rafts, q => q.P), "torp" => P(s.A.Torps, s.B.Torps, q => q.P), "msl" => P(s.A.Msls, s.B.Msls, q => q.P), "mine" => P(s.A.Mines, s.B.Mines, q => q.P), "fly" or "up" or "land" or "lost" or "touch" => P(s.A.Planes, s.B.Planes, q => q.P), _ => s.At[_id].Origin + Vector3.Up * 3 };
    }
    public void Frame(double dt)
    {
        if (_m.Sea is { B: not null } st && Pics(st)) return; if (_tr != null) { Strips(); return; } var s = _m.Sea; if (s == null || s.B == null) return; if (Thing(s) is not { } p) return; if (_m.Args.TryGetValue("job", out var jb)) { var a = jb.Split(':'); int k = a.Length > 1 ? int.Parse(a[1]) : 0; var J = Enum.Parse<Job>(a[0]); if (s.Part<SeaFleetView>()[_id].K?.Posts is { } ps) foreach (var q in ps) if (q.K == J && k-- == 0) { p = s.At[_id] * (q.P + new Vector3(0, 1, 0)); break; } } float az = _az + (_m.Args.ContainsKey("job") ? MathF.Atan2(s.At[_id].Basis.Z.X, s.At[_id].Basis.Z.Z) : 0); var c = p + new Vector3(MathF.Sin(az) * MathF.Cos(_el), MathF.Sin(_el), MathF.Cos(az) * MathF.Cos(_el)) * _d; if (_f != "torp") c.Y = MathF.Max(c.Y, 1.2f); _m.Cam.LookAtFromPosition(c, p);
    }
}
