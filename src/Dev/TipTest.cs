using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Era.Dev;
using Era.Io;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev
{
    // 枪口检查：dev=TipTest map=阿尼 "side=xu:w2:40000,xd:w2:40000"（或者 "kinds=xu_rif+xu_par|xd_gre+xd_fjg" d=90）t=60 secs=25 [q=2] [shots=mp40,tho,gar pics=9 out=前缀 mark=1]
    // 一、每种枪的膛口：Held.cs 从粗网格里找出来的，和最细那档网格上膛口的黑圆片比。
    // 二、真打一仗，镜头挨个队走，远近轮着换。每一帧把已经交给显卡的实例拿来，按着色器的算法（骨骼矩阵从显卡贴图里读回来）把枪上离枪托最远的顶点搬到世界里，和 TroopPart.Barrel 比。
    // 三、每次开枪量一下火光离膛口多远：现在画在哪里，照模拟给的枪口画会在哪里。
    // 差两厘米以上就算不过，退出码 1。另外数一百米内每串连发闪了几下、隔多久，架着的机枪有没有误挂到射手的手枪上，算一次膛口要多久、分配多少内存。
    // shots= 给写到的枪在开火那一刻拍近景，拼成一张 out.png：* 全部，flm 喷火的四个时刻，rig 车和飞机；mark=1 用红点标出照模拟该画在哪里；house=1 乙方先进房子
    public sealed class TipTest : IDev
    {
        Main _m; Stage _s; TroopPart _tp; FxPart _fx; Dictionary<string, Vector3[]> _top; readonly Dictionary<string, (float[] B, int W)> _px = []; int _n, _un = -1, _hold; float _end; bool _done; Vector3 _look; float _dist; readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew();
        sealed class Sum { public int N; public double Tot; public float Max; public string At = ""; public void Add(float v, string at) { N++; Tot += v; if (v > Max) { Max = v; At = at; } } public override string ToString() => N == 0 ? "没有" : $"{N} 次，平均 {Tot / N * 100:F2} 厘米，最大 {Max * 100:F2} 厘米（{At}）"; }
        readonly Sum _axis = new(), _far = new(), _dir = new(), _now = new(), _sim = new(), _off = new(); struct Burst { public int N, K; public float G, T0, F, L; } readonly Dictionary<int, Burst> _burst = []; int _strings, _due, _lit, _exact, _quiet, _leaks;
        bool Suppressed(int man) => (uint)_s.B.Arm[man] < (uint)PhysDb.Get.Weapons.Length
            && PhysDb.Get.Weapons[_s.B.Arm[man]]?.Sound is "m4sd" or "m250sd";
        readonly Sum _pace = new(); readonly Dictionary<int, float> _crew = []; int _pist, _rounds; readonly SortedDictionary<string, (Sum now, Sum sim)> _by = []; int _bad, _late, _flash;

        public void Start(Main m)
        {
            _m = m; m.Args.Remove("at"); m.Args["wait"] = "9999999"; var set = m.Args.ContainsKey("kinds") ? Face(m) : Skirmish.Build(m.FromArgs()); var b = new Battle(set); Indoors(b); float warm = m.Num("t", 60); while (b.T < warm && !b.Over) b.Step(); m.Stage = _s = m.MakeStage(); _s.SeeAll = true; _s.Q.Level = (int)m.Num("q", 2); _s.Open(new SimHost(b)); _s.Prepare(); _s.LoadAll(); _tp = _s.Part<TroopPart>(); _fx = _s.Part<FxPart>();
            _end = m.Num("secs", 25); var t = Tops.Read(); _top = t.Top; Discs(t.Disc); GD.Print($"{b.M.N} 人 {b.Units.Count} 队，准备 {_sw.ElapsedMilliseconds} ms"); _sw.Restart(); Pics(m); Next();
        }
        // kinds=甲+乙|丙+丁 d=90 x= z= ：两边各一排队，面对面隔 d 米
        static BattleSetup Face(Main m)
        {
            var set = new BattleSetup { MapFile = Skirmish.Map(m.Arg("map", "m000")).Path, Sky = Enum.Parse<Era.Sim.Sky>(m.Arg("sky", "Clear"), true), Hour = m.Num("hour", 12), Seed = (uint)m.Num("seed", 5) }; set.Night = set.Hour < 5.5f || set.Hour > 19.5f; var side = m.Arg("kinds", "").Split('|'); float d = m.Num("d", 90), cx = m.Num("x", 0), cz = m.Num("z", 0);
            for (int f = 0; f < 2; f++)
            {
                var ks = side[f].Split('+'); var nat = GameDb.Get.Kind[ks[0]].Nat; var q = new FactionSetup { Nation = nat, Era = GameDb.Get.Nat[nat].Eras[0], Name = "", HomeZ = f == 0 ? 600 : -600, R = f == 0 ? .2f : .9f, G = .3f, B = f == 0 ? .9f : .2f }; set.Factions.Add(q);
                for (int i = 0; i < ks.Length; i++) { var k = GameDb.Get.Kind[ks[i]]; q.Units.Add(new UnitSetup { Kind = ks[i], Men = k.Modern ? k.Men : (int)m.Num("men", 60), X = cx + (i - (ks.Length - 1) / 2f) * m.Num("gap", 26), Z = cz + (f == 0 ? d / 2 : -d / 2), Dir = f == 0 ? MathF.PI : 0, Form = k.Modern ? Form.Loose : Form.Line }); }
            }
            return set;
        }
        // house=1：乙方每队进离它最近的空房子
        void Indoors(Battle b)
        {
            if (_m.Num("house", 0) <= 0) return; var H = b.L.D.Houses; var used = new HashSet<int>();
            foreach (var u in b.Units) if (u.Fac == 1) { int h = -1; float best = 1e9f; for (int i = 0; i < H.Length; i++) { float d = MathF.Abs(H[i].X - u.X) + MathF.Abs(H[i].Z - u.Z); if (d < best && Rooms.Livable(b.L, i) && !used.Contains(i)) { best = d; h = i; } } if (h < 0) continue; used.Add(h); GD.Print($"{u.Name} 进房子 {h}：{b.Cmd(u, new Order { T = Ord.Garrison, X = H[h].X, Z = H[h].Z, Target = -1, House = h, Run = true })}，离 {best:F0} 米"); }
        }
        // 一
        void Discs(Dictionary<string, Vector3> disc)
        {
            var lib = new HeldLib(); lib.Load(disc.Keys); int n = 0; float worst = 0; string w = ""; var list = new List<string>();
            foreach (var (k, c) in disc) { if (!lib.A.TryGetValue(k, out var a)) continue; var q = a.Bore[2]; float e = new Vector2(q.X - c.X, q.Z - c.Z).Length(); n++; if (e > worst) { worst = e; w = k; } if (e > .004f) list.Add($"{k} {e * 1000:F0}"); }
            GD.Print($"膛口圆心：{n} 种枪，最差 {worst * 1000:F1} 毫米（{w}）" + (list.Count > 0 ? "；超过 4 毫米的：" + string.Join("，", list) : "")); if (worst > .02f) _bad++; lib.Free();
        }

        void Next()
        {
            for (int k = 0; k < _s.Units.Length; k++) { _un = (_un + 1) % _s.Units.Length; ref var u = ref _s.B.U[_un]; if (u.N <= 0 || _s.Units[_un].Cls is Cls.Veh or Cls.Air) continue; float[] D = [7, 16, 34, 70, 125, 180]; _dist = D[_n++ % D.Length]; _hold = 7; float y = _s.Ground.Y(u.X, u.Z); _look = new Vector3(u.X, y + 1, u.Z); float a = _n * 2.4f; var p = _look + new Vector3(MathF.Sin(a), .32f, MathF.Cos(a)) * _dist; p.Y = MathF.Max(p.Y, _s.Ground.Y(p.X, p.Z) + 1.2f); _m.Cam.LookAtFromPosition(p, _look); return; }
        }

        public void Frame(double dt)
        {
            if (_done || _tp == null) return; if (_px.Count == 0) { foreach (var k in new[] { "wwi", "inf", "rif", "hgn" }) { using var im = RenderingServer.Texture2DGet(Assets.Anims[k].Tex); im.Convert(Image.Format.Rgbaf); _px[k] = (System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(im.GetData()).ToArray(), im.GetWidth()); } return; }
            if (_shooting) { Shoot(); return; }
            // 上一帧的实例、姿势、火光都还在，一起量
            _tp.Audit(_top, _px, (k, axis, far, dir) => { string at = $"{k}，{_dist:F0} 米"; _axis.Add(axis, at); _far.Add(far, at); _dir.Add(dir, at); if (axis > .02f || far > .02f) _bad++; });
            foreach (var e in _s.Events)
            {
                if (e.T != EvT.Shot || (uint)e.A >= (uint)_s.Units.Length || _s.Units[e.A] is not { } u || u.Cls is Cls.Veh or Cls.Air || e.B < u.O || e.B >= u.O + u.N0 || !_tp.Barrel(e.B, out var p, out var d, out _)) continue;
                var P = Stage.G(e.P); if (P.DistanceTo(_s.Eye) > 400) continue; var V = Stage.G(e.V).Normalized(); string k = _tp.ArmName(e.B); float old = (P + V * .2f).DistanceTo(p); if (!_by.TryGetValue(k, out var q)) _by[k] = q = (new Sum(), new Sum()); _sim.Add(old, k); q.sim.Add(old, k); _off.Add(MathF.Acos(Math.Clamp(d.Dot(V), -1, 1)) * .5729578f, k);
            }
            foreach (var e in _s.Events) if (e.T is EvT.Shot or EvT.Launch && (e.T == EvT.Launch || e.F > 1) && (uint)e.A < (uint)_s.Units.Length && (_s.Units[e.A].K.Mg || _s.Units[e.A].K.GunKey != null)) { _crew[e.B] = _s.T; _rounds++; } // 手枪一次一发，F 大于 1 的是架着的那挺
            // 连发：一百米内每串该闪几下、真闪了几下、隔多久
            foreach (var e in _s.Events) if (e.T == EvT.Shot && e.F > 1 && e.G > 0 && (uint)e.B < (uint)_s.B.X.Length && _s.Units[e.A] is { } u && u.Cls == Cls.Inf && !u.K.Mg && u.K.GunKey == null && Stage.G(e.P).DistanceTo(_s.Eye) < 95)
            {
                if (Suppressed(e.B)) _quiet++;
                _burst[e.B] = new Burst { N = (int)e.F, G = e.G, T0 = _s.T, L = -1 };
            }
            foreach (var e in _s.Events) if (e.T is EvT.Launch or EvT.Throw) _burst.Remove(e.B);
            foreach (var man in _burst.Keys.ToArray()) { var q = _burst[man]; if (_s.T - q.T0 < q.N * q.G + .12f) { if (_s.B.Alive[man] != 1 || _s.B.Up[man] == 0) _burst.Remove(man); continue; } _burst.Remove(man); if (Suppressed(man)) continue; _strings++; _due += q.N; _lit += q.K; if (q.K == q.N) _exact++; if (q.K > 1) _pace.Add(MathF.Abs((q.L - q.F) / (q.K - 1) - q.G), $"{_tp.ArmName(man)}，{q.K} 发，应隔 {q.G * 1000:F0} 毫秒"); }
            _fx.Lamps.Lights((man, f, born) => { if (_burst.TryGetValue(man, out var br) && born >= br.T0 - .001f && born > br.L) { if (Suppressed(man)) _leaks++; if (br.K++ == 0) br.F = born; br.L = born; _burst[man] = br; } if (_crew.TryGetValue(man, out float t0) && _s.T - t0 < .4f) { _pist++; _bad++; } if (!_tp.Barrel(man, out var p, out var d, out _) || !_s.Sees(f, .5f)) return; float e = f.DistanceTo(p); string k = _tp.ArmName(man); _flash++; _now.Add(e, k); if (_by.TryGetValue(k, out var q)) q.now.Add(e, k); if (e > .02f) _late++; });
            if (--_hold < 0) Next(); if (_sw.Elapsed.TotalSeconds > _end) { Report(); if (_want.Count > 0) { _shooting = true; _sw.Restart(); } else Quit(); }
        }
        void Report()
        {
            _done = false; GD.Print($"膛口（和照着色器从头算的比）：{_axis}"); GD.Print($"顺着枪管看，比最前面的顶点差：{_far}"); GD.Print($"枪管方向差（1 厘米 = 1/50 弧度）：{_dir}"); GD.Print($"火光离画面上的膛口：{_now}，超过 2 厘米 {_late} 次"); GD.Print($"照模拟的枪口画会离：{_sim}"); GD.Print($"枪管和弹道的夹角（1 厘米 = 1 度）：{_off}");
            { int n = 0, hit = 0; long a0 = GC.GetAllocatedBytesForCurrentThread(), w0 = System.Diagnostics.Stopwatch.GetTimestamp(); while (n < 400000) for (int i = 0; i < _s.B.X.Length && n < 400000; i++, n++) if (_tp.Barrel(i, out _, out _, out _)) hit++; double us = System.Diagnostics.Stopwatch.GetElapsedTime(w0).TotalMicroseconds; long al = GC.GetAllocatedBytesForCurrentThread() - a0; GD.Print($"算一次膛口：平均 {us / n:F3} 微秒（{hit * 100 / n}% 的人拿着枪在画面上），40 万次一共分配内存 {al} 字节"); if (al > 0) _bad++; }
            if (_quiet > 0) { GD.Print($"消声枪 {_quiet} 串，误现普通火光 {_leaks} 次"); _bad += _leaks; }
            if (_strings > 0) GD.Print($"连发 {_strings} 串：该闪 {_due} 下，闪了 {_lit} 下，一发不差的 {_exact} 串；每发间隔和射速差（1 厘米 = 10 毫秒）{_pace}"); if (_crew.Count > 0) GD.Print($"架着的机枪、火箭架：{_crew.Count} 个射手打了 {_rounds} 次，火光误挂到随身手枪上 {_pist} 次"); foreach (var (k, q) in _by) GD.Print($"  {k,-8} 开火 {q.sim.N,4} 次  原来平均差 {(q.sim.N > 0 ? q.sim.Tot / q.sim.N * 100 : 0),5:F0} 厘米 最多 {q.sim.Max * 100,4:F0}   现在最多 {q.now.Max * 100:F1}"); if (_late > 0 || _axis.N == 0 && !_want.ContainsKey("rig")) _bad++;
        }
        void Quit() { _done = true; GD.Print(_bad == 0 ? "枪口检查：通过" : $"枪口检查：{_bad} 处不对"); _m.GetTree().Quit(_bad == 0 ? 0 : 1); }

        // ---- 开火那一刻的近景 ----
        readonly Dictionary<string, int> _want = []; readonly HashSet<string> _have = []; Image _sheet; int _pics, _got, _man = -1, _wait; bool _quietShot, _shooting, _mark; string _key; Vector3 _simP, _aim; float _slow, _wide; int _flame, _flames; bool _rig; static readonly float[] Late = [.02f, .08f, .2f, .45f]; // 喷火拍四张：刚喷出来、飞着、快到、烧着
        void Pics(Main m) { foreach (var k in m.Arg("shots", "").Split(',', StringSplitOptions.RemoveEmptyEntries)) _want[k] = 0; _pics = (int)m.Num("pics", 9); _mark = m.Args.ContainsKey("mark"); }
        void Shoot()
        {
            if (_man < 0)
            {
                if (_sw.Elapsed.TotalSeconds > _m.Num("wait2", 45) || _got >= _pics) { Finish(); return; }
                foreach (var e in _s.Events)
                {
                    if (e.T == EvT.Fire && e.V.Length() > 2 && (_want.ContainsKey("*") || _want.ContainsKey("flm")) && _flames < Late.Length && _tp.Flamer(e.A, Stage.G(e.P)) is >= 0 and var fl) { _man = fl; _key = $"喷火后 {Late[_flames]} 秒"; _aim = Stage.G(e.V).Normalized(); _simP = Stage.G(e.P); _wait = -1; _slow = _s.T; _flame = 1; _wide = 2.4f; _s.Host.Speed = .2f; break; }
                    if (_want.ContainsKey("rig") && e.T is EvT.Shot or EvT.Launch or EvT.Gun && (uint)e.A < (uint)_s.Units.Length && _s.Units[e.A] is { Cls: Cls.Veh or Cls.Air } rg && _have.Add(rg.K.Id + e.T + e.C)) { _man = 0; _rig = true; _key = rg.K.Label + " " + PhysDb.Get.Ammo[e.C].Key; _aim = Stage.G(e.V).Normalized(); _simP = Stage.G(e.P); _wait = -1; _slow = _s.T; _flame = 0; _wide = rg.Cls == Cls.Air ? 6 : 3; _s.Host.Speed = .2f; break; }
                    if (e.T is not (EvT.Shot or EvT.Launch) || (uint)e.A >= (uint)_s.Units.Length || _s.Units[e.A] is not { } u || u.Cls is Cls.Veh or Cls.Air || e.B < u.O || e.B >= u.O + u.N0 || !_tp.Barrel(e.B, out _, out _, out _)) continue;
                    string arm = _tp.ArmName(e.B); if (!_want.ContainsKey(arm) && !_want.ContainsKey("*")) continue; string pose = _s.B.WalkT[e.B] >= 0 ? "走" : _s.B.In[e.B] >= 0 ? "屋里" : _s.B.Sta[e.B] switch { Pose.Prone => "趴", Pose.Crouch => "蹲", _ => "站" }, k = arm + " " + pose + (e.T == EvT.Launch ? " 发射" : ""); if (_have.Contains(k)) continue; _man = e.B; _quietShot = e.T == EvT.Shot && Suppressed(e.B); _key = k; _flame = 0; _wide = e.T == EvT.Launch || !_s.Units[e.A].K.Modern ? 1.9f : 1; _aim = Stage.G(e.V).Normalized(); _simP = Stage.G(e.P) + _aim * .2f; _wait = -1; _slow = _s.T; _s.Host.Speed = .2f; break;
                }
                return;
            }
            if (_wait < 0) { bool lit = false; _fx.Lamps.Lights((man, _, _) => lit |= man == _man); if (_rig || _quietShot) lit = _s.T - _slow > .03f; if (_flame > 0) lit = _s.T - _slow > Late[_flames]; if (!lit) { if (_s.T - _slow > (_flame > 0 ? 1 : .2f)) { _man = -1; _s.Host.Speed = 1; } return; } _s.Host.Paused = true; _wait = 0; }
            Vector3 p = _simP, d = _aim; if (!_rig && !_tp.Barrel(_man, out p, out d, out _)) { Resume(); return; }
            var side = new Vector3(d.Z, 0, -d.X).Normalized(); var at = p - d * .22f * _wide; var cam = at + side * 1.55f * _wide + d * .35f + Vector3.Up * .30f; cam.Y = MathF.Max(cam.Y, _s.Ground.Y(cam.X, cam.Z) + .12f); _m.Cam.LookAtFromPosition(cam, at); if (_mark) { _fx.Lamps.Spot(_simP, .03f, 6, new Vector3(3, .1f, .1f), _s.T, .001f); }
            if (++_wait < 14) return; var im = _m.GetViewport().GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); int w = 640, h = 480, col = 3; _sheet ??= Image.CreateEmpty(w * col, h * ((_pics + col - 1) / col), false, Image.Format.Rgb8); _sheet.BlitRect(im, new Rect2I((im.GetWidth() - w) / 2, (im.GetHeight() - h) / 2, w, h), new Vector2I(_got % col * w, _got / col * h)); GD.Print($"第 {_got + 1} 张：{_key}" + (_rig ? "" : $"，{_tp.Doing(_man).Clip}，枪管和弹道差 {MathF.Acos(Math.Clamp(d.Dot(_aim), -1, 1)) * 57.29578f:F0} 度")); _have.Add(_key); _got++; if (_flame > 0) _flames++; Resume();
        }
        void Resume() { _man = -1; _rig = _quietShot = false; _s.Host.Paused = false; _s.Host.Speed = 1; }
        void Finish() { _shooting = false; if (_sheet != null) _sheet.SavePng(_m.Arg("out", "shots/tips") + ".png"); Quit(); }
    }

    // 从模型文件里重新读一遍顶点，不用 Held.cs 算好的数
    static class Tops
    {
        // Top：“枪|档” → 最前面 1 毫米里的顶点；Disc：最细网格上膛口的黑圆片（材料号 10）的圆心
        public static (Dictionary<string, Vector3[]> Top, Dictionary<string, Vector3> Disc) Read()
        {
            var top = new Dictionary<string, Vector3[]>(); var disc = new Dictionary<string, Vector3>();
            Parallel.ForEach(Directory.GetFiles(Assets.D("proc"), "arm_*.prc"), f =>
            {
                var p = Pak.Read(File.ReadAllBytes(f)); var M = RMesh.Split(p.Get("M"));
                foreach (var e in p.Json.GetProperty("parts").EnumerateArray())
                {
                    var k = e.GetProperty("k").GetString(); bool near = k.StartsWith("h_"); int q = e.GetProperty("q").GetInt32(); if (near) k = k[2..]; if (k.StartsWith("b_") || k is "pack" or "dao" || near && q != 0) continue; var m = M[e.GetProperty("m").GetInt32()]; float hi = m.Min[1] + m.Ext[1]; var v = new List<Vector3>(); var c = new List<Vector3>();
                    for (int i = 0; i < m.Verts; i++) { m.Pos(i, out float x, out float y, out float z); var o = new Vector3(x, y, z); if (y > hi - .001f) v.Add(o); if (near && m.B[i * m.NB + 3] == 10 && y > hi - .065f) c.Add(o); }
                    lock (top) { top[k + "|" + (near ? 0 : q == 0 ? 1 : 2)] = [.. v]; if (c.Count > 7) { float y = c.Max(o => o.Y); var r = c.Where(o => o.Y > y - .002f).ToArray(); var lo = r.Aggregate((a, b) => a.Min(b)); var up = r.Aggregate((a, b) => a.Max(b)); if (r.Length > 7 && MathF.Abs(up.X - lo.X - (up.Z - lo.Z)) < .004f) disc[k] = (lo + up) / 2; } }
                }
            });
            return (top, disc);
        }
    }
}

namespace Era.View
{
    public sealed partial class TroopPart
    {
        internal string ArmName(int man) => _u[_un[man]].Ww ? _m[man].Arm >= 0 ? _arms[_m[man].Arm].Key : "?" : _u[_un[man]].K.Set;

        // 把这一帧已经交给显卡的手持枪实例，按 held.gdshaderinc 的 vertex() 逐句再算一遍：B 是从显卡读回来的骨骼贴图
        internal void Audit(Dictionary<string, Vector3[]> top, Dictionary<string, (float[] B, int W)> tex, Action<string, float, float, float> say)
        {
            var by = new Dictionary<(float, float, float, float), int>(); for (int i = 0; i < _m.Length; i++) if (_m[i].On) by[(_m[i].X, _m[i].Y, _m[i].Z, _m[i].F0)] = i; // 房子里楼上楼下的人 X、Z 会一样，要连高度和动作一起认
            foreach (var u in _u) if (u.Bore != default && tex.TryGetValue(u.An.Name, out var x)) for (int t = 0; t < 6; t++) // 枪和人一张网格的
            {
                if (u.V.View[t] is not { N: > 0 } v) continue; for (int k = 0; k < v.N; k++) { ref var q = ref v.D[k]; if (!by.TryGetValue((q.Ox, q.Oy, q.Oz, q.F0), out int man) || _un[man] != u.I || !Barrel(man, out var p, out var d, out _)) continue; var c = Vert(q, u.Bore, x.B, x.W); var r = Vert(q, u.Bore - new Vector3(0, .5f, 0), x.B, x.W); say(u.K.Id + " " + An.Name(_m[man].Clip), c.DistanceTo(p), MathF.Abs((c - p).Dot(d)), ((c - r).Normalized() - d).Length() * .5f); }
            }
            var (B, width) = tex["wwi"];
            foreach (var h in _held) if (h != _pack && !h.A.Key.StartsWith("b_") && h.A.Key != "dao") for (int t = 0; t < 3; t++)
            {
                if (h.View[t] is not { N: > 0 } v || !top.TryGetValue(h.A.Key + "|" + t, out var vs)) continue; var bore = h.A.Bore[t];
                for (int k = 0; k < v.N; k++)
                {
                    ref var q = ref v.D[k]; if (!by.TryGetValue((q.Ox, q.Oy, q.Oz, q.F0), out int man) || !Barrel(man, out var p, out var d, out _)) continue; float far = -9; foreach (var x in vs) far = MathF.Max(far, (Vert(q, x, B, width) - p).Dot(d));
                    var c = Vert(q, bore, B, width); var r = Vert(q, bore - new Vector3(0, .5f, 0), B, width); say(_arms[_m[man].Arm].Key + (h == _lo ? "（远处的棍子）" : "") + " " + An.Name(_m[man].Clip), c.DistanceTo(p), MathF.Abs(far), ((c - r).Normalized() - d).Length() * .5f);
                }
            }
        }
        static Vector3 Vert(in Inst q, Vector3 v, float[] B, int width)
        {
            Vector4 a = default, b = default, c = default; float mx = q.Mix, pw = q.PrevW; void Row(int r, float w) { int o = (r * width + 57) * 4; a += new Vector4(B[o], B[o + 1], B[o + 2], B[o + 3]) * w; b += new Vector4(B[o + 4], B[o + 5], B[o + 6], B[o + 7]) * w; c += new Vector4(B[o + 8], B[o + 9], B[o + 10], B[o + 11]) * w; }
            Row((int)q.F0, (1 - mx) * (1 - pw)); if (mx > 0) Row((int)q.F1, mx * (1 - pw)); if (pw > 0)
            {
                float prev = MathF.Max(-q.Cut, 0), blend = prev - (int)prev;
                Row((int)q.Prev, pw * (1 - blend)); if (blend > 0) Row((int)prev, pw * blend);
            }
            var n = new Vector4(v.X, v.Y, v.Z, 1); var p = new Vector3(a.Dot(n), b.Dot(n), c.Dot(n)); float ft = q.F0 - MathF.Floor(q.F0), fk = q.Prev - MathF.Floor(q.Prev);
            p.Y += fk * .055f * MathF.Max(p.Z - .05f, 0); p.Z -= fk * .034f; if (ft > 0) { float t = (ft - .5f) * 3.4f, cs = MathF.Cos(t), sn = MathF.Sin(t); p = new Vector3(cs * p.X + sn * p.Z, p.Y, cs * p.Z - sn * p.X); }
            return new Vector3(q.Xx * p.X + q.Yx * p.Y + q.Zx * p.Z + q.Ox, q.Xy * p.X + q.Yy * p.Y + q.Zy * p.Z + q.Oy, q.Xz * p.X + q.Yz * p.Y + q.Zz * p.Z + q.Oz);
        }
    }
}
