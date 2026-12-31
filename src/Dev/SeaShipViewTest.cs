using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 船、残骸、船员、飞机的自检：dev=SeaShipViewTest [only=看不见,站位,钉住,画质,炮塔,旗号,全程,古怪,开关,帧时] ；帧时要加 -Solo -Res 2560x1440，scene=验收 只量那一场，慢的帧会写明慢在哪；全对最后打印“船的画面自检通过”
//   看不见 我方看不见的敌船、敌机、上面的人、旗、灯、绳、残骸一样都没送给显卡（直接翻实例缓冲）
//   站位   人和人不站在一处，弃船时舷边有空处，上层建筑塌了没有东西留在半空
//   钉住   大浪里甲板上的飞机和船员跟着船走，不滑
//   画质   打坏的船四档来回换，洞、打没的零件、断开的船一处不少
//   炮塔   画出来的炮塔转得不比炮座自己转得快
//   全程   八方八个年代各来一队，从头打到尾：不报错，没有坏数，旗、烟、开炮、沉没都走到
//   古怪   没炮的、没舱的、没几个人的、最小最大的、潜艇、火船挤在一起，没风和大风各一场
//   开关   反复开关二十次，显存、节点、资源回到原样
//   帧时   八方 192 条船，2560×1440 精细档：中位 16.7 毫秒以内，最慢一帧 25 毫秒以内（要用 g.ps1 -Solo 单独跑，不在默认里）
public sealed class SeaShipViewTest : IDev
{
    Main _m; IEnumerator<int> _it; int _bad, _good, _wait; double _dt;
    void Ok(bool b, string t) { if (b) _good++; else _bad++; GD.Print((b ? "对  " : "不对  ") + t); }
    public void Start(Main m) { _m = m; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); m.GetWindow().Size = new Vector2I(1600, 900); _it = Run(m.Arg("only", "看不见,站位,钉住,画质,炮塔,旗号,全程,古怪,开关").Split(',')); }
    public void Frame(double dt)
    {
        _dt = dt; if (_wait-- > 0) return; try { if (_it.MoveNext()) { _wait = _it.Current; return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; }
        if (_good + _bad == 0) { _bad = 1; GD.Print("不对  一项也没查：only= 里没有认得的名字（带逗号的要加引号）"); }
        GD.Print(_bad == 0 ? $"船的画面自检通过：{_good} 项" : $"船的画面自检有 {_bad} 处不对（{_good} 项对）"); _wait = 1 << 30; _m.GetTree().Quit(_bad > 0 ? 1 : 0);
    }
    SeaStage Begin(string sea, string side, string wind, string t, params string[] more)
    {
        _m.Sea?.Close(); _m.Sea = null; foreach (var k in (string[])["sea", "side", "wind", "t", "sky", "hour", "fog", "parts", "q", "ship", "pause", "sep", "beside"]) _m.Args.Remove(k); _m.Args["sea"] = sea; _m.Args["side"] = side; if (wind != "") _m.Args["wind"] = wind; _m.Args["t"] = t; foreach (var a in more) { int i = a.IndexOf('='); _m.Args[i < 0 ? a : a[..i]] = i < 0 ? "1" : a[(i + 1)..]; }
        _m.BeginSea(_m.SeaArgs()); return _m.Sea;
    }
    IEnumerator<int> Run(string[] w)
    {
        foreach (var (k, f) in new (string, Func<IEnumerable<int>>)[] { ("看不见", Unseen), ("站位", Places), ("钉住", Pinned), ("画质", Levels), ("炮塔", Turrets), ("旗号", Hoisted), ("全程", Whole), ("古怪", Odd), ("开关", Again), ("帧时", Times) }) if (w.Contains(k)) foreach (int n in f()) yield return n;
        _m.Sea?.Close(); _m.Sea = null;
    }
    // 一定要跳过去：Rig.Go 是按真实时间慢慢滑的，等几帧根本到不了，量到的是半路上的东西
    void Go(SeaStage s, float x, float z, float d, float yaw = 2.3f, float pitch = .25f) => s.Rig.Jump(x, z, d, yaw, pitch);

    // 真送给显卡的东西里，有几件是在暴露看不见的敌船、敌机：落在它们身上，而附近又没有看得见的东西能解释
    static Dictionary<string, int> Shown(SeaStage s)
    {
        var o = new Dictionary<string, int>(); int me = 1 << s.TeamOf(s.Me); var hid = new List<(Vector3 p, float r)>(); var ok = new List<(Vector3 p, float r)>(); for (int i = 0; i < s.Ships.Length; i++) if (s.B.S[i].S != SState.Sunk) (s.Seen[i] ? ok : hid).Add((s.At[i].Origin, s.Ships[i].H.L * .6f + 8)); for (int k = 0; k < s.B.Planes.N; k++) { ref var p = ref s.B.Planes[k]; bool deck = p.S is PlaneS.Deck or PlaneS.Taxi; bool see = s.Mate(p.Fac) || (deck && p.Home >= 0 ? s.Seen[p.Home] : (p.Seen & me) != 0); (see ? ok : hid).Add((SeaStage.G(p.P), 14)); }
        void One(string what, Vector3 p) { foreach (var (q, r) in ok) if (q.DistanceSquaredTo(p) < (r + 30) * (r + 30)) return; foreach (var (q, r) in hid) if (q.DistanceSquaredTo(p) < r * r) { o[what] = o.GetValueOrDefault(what) + 1; return; } }
        s.Part<SeaFleetView>().Sent(One); s.Part<SeaCrew>().Sent(One); s.Part<SeaPlanes>().Sent(One); s.Part<SeaWreck>().Sent(One); return o;
    }
    IEnumerable<int> Unseen()
    {
        foreach (var (side, era) in new[] { ("xu:w2=xu_ess*2+xu_fle*2,xj:w2=xj_kag*3+xj_zui", "二战"), ("gb:nap=b74*4,fr:nap=b74*4", "风帆") })
        {
            var s = Begin("open_0", side, "8", "120", "fog", "sky=Mist", "sep=16000"); s.SeeAll = false; yield return 8; int hid = 0, near = 0; float far = 0; var sum = new Dictionary<string, int>(); for (int k = 0; k < 60; k++) { int foe = -1; for (int i = 0; i < s.Ships.Length; i++) if (!s.Seen[i]) { hid++; if (k % 7 == i % 7 || foe < 0) foe = i; } if (foe >= 0) s.Rig.Jump(s.At[foe].Origin.X, s.At[foe].Origin.Z, 120, 2.3f, .25f); yield return 6; if (foe >= 0) { float d = s.Eye.DistanceTo(s.At[foe].Origin); far = MathF.Max(far, d); if (d < 400) near++; } foreach (var (w, n) in Shown(s)) sum[w] = sum.GetValueOrDefault(w) + n; }
            // 同一把尺子，把“全看见”打开应该量得出一大堆，量不出来说明尺子是坏的。看不看得见按关着的时候记
            var see = (bool[])s.Seen.Clone(); int foe1 = Array.FindIndex(see, q => !q); s.SeeAll = true; if (foe1 >= 0) s.Rig.Jump(s.At[foe1].Origin.X, s.At[foe1].Origin.Z, 120, 2.3f, .25f); yield return 60; int lit = 0; void Lit(string w, Vector3 p) { if (foe1 >= 0 && p.DistanceTo(s.At[foe1].Origin) < s.Ships[foe1].H.L * .6f + 8) lit++; } s.Part<SeaFleetView>().Sent(Lit); s.Part<SeaCrew>().Sent(Lit);
            Ok(near >= 50 && sum.Count == 0, $"{era}：镜头跳到看不见的敌船跟前 {near} 次（最远 {far:F0} 米，场上看不见的 {hid} 条次），送给显卡的东西里露馅的 {(sum.Count == 0 ? "没有" : string.Join(' ', sum.Select(q => q.Key + q.Value)))}"); Ok(lit > 5, $"{era}：同一条船改成看得见以后，同一把尺子量出 {lit} 件（不然上一项等于没查）");
        }
    }

    // 五百多种船逐个量：人和人不站在一处，弃船时舷边有地方站
    IEnumerable<int> Places()
    {
        var hs = new SeaHulls(); int near = 0, posts = 0, n = 0, thin = 0; var hang = new List<string>(); var worst = new List<string>(); foreach (var t in SeaDb.Get.Ships)
        {
            if (n % 3 != 0) { n++; continue; } n++; var h = hs.Of(t); var k = ShipKind.Hold(t, h); if (k == null) { worst.Add(t.Key + " 没有包"); continue; } while (k.Posts == null) yield return 0; int c = CrewPlan.Crowded(h, k.Posts, !t.Raw.TryGetProperty("fam", out _)); near += c; posts += k.Posts.Length; if (c > 0) worst.Add(t.Key + " " + c); if (!t.Sub && k.Posts.Length > 20 && k.Rail.Length < 4) thin++; int fl = k.Floating(h); if (fl > 0) hang.Add(t.Key + " " + fl); k.Release();
        }
        Ok(posts > 5000 && near == 0 && worst.Count == 0, $"三种里抽一种，{n / 3} 种船 {posts} 个站位，站得太近的 {near} 对 {string.Join(' ', worst.Take(8))}"); Ok(thin < 12, $"弃船时舷边没地方站的 {thin} 种"); Ok(hang.Count <= 3, $"上层建筑塌光以后还有小零件悬在半空的 {hang.Count} 种 {string.Join(' ', hang.Take(8))}");
    }

    IEnumerable<int> Pinned()
    {
        var s = Begin("open_0", "za:c8=za_nim*1+za_kid,xu:w2=xu_ess*2,xj:w2=xj_zui*2", "24", "10"); s.SeeAll = true; s.Host.Speed = 4; yield return 6; int n = 0, off = 0, men = 0; float worst = 0; for (int k = 0; k < 90; k++) { int i = k / 15 % s.Ships.Length; Go(s, s.At[i].Origin.X, s.At[i].Origin.Z, 90, k * .1f); yield return 1; var (a, w) = s.Part<SeaPlanes>().Slip(s); n += a; worst = MathF.Max(worst, w); var c = s.Part<SeaCrew>().Test(s); off += c.off; men += c.men; }
        Ok(n > 200 && worst < .02f, $"大浪里甲板上的飞机 {n} 架次，离自己的停机位最远 {worst * 1000:F1} 毫米"); Ok(men > 500 && off == 0, $"甲板上的人 {men} 人次，跑到船外面的 {off}");
    }

    IEnumerable<int> Levels()
    {
        foreach (var side in new[] { "xu:w2=xu_cle*3+xu_fle*4,xj:w2=xj_tak*3+xj_kag*4", "gb:nap=b100*2+b74*4,fr:nap=fr_118*2+b74*4" })
        {
            var s = Begin("open_0", side, "8", "1100"); s.SeeAll = true; yield return 4; s.Host.Paused = true; yield return 6; string W(SeaStage q) => string.Join('|', Enumerable.Range(0, q.Ships.Length).Select(i => q.Part<SeaFleetView>().Wounds(q, i))); string a = W(s); int holes = s.Part<SeaFleetView>().HoleCount, same = 0;
            foreach (int q in (int[])[1, 0, 3, 2])
            {
                var n = _m.MakeSea(); n.Q.Level = q; n.SeeAll = true; n.Open(s.Host, s); n.Prepare(); n.LoadAll(); n.Follow(s); _m.Sea = null; var rig = s.Rig; s.Close(); s = _m.Sea = n; rig.S = n; n.Rig = rig; n.Lens(); yield return 6; if (W(n) == a) same++; else GD.Print($"  第 {q} 档：{W(n)}\n  原来：{a}");
            }
            Ok(same == 4 && holes > 0, $"四档来回换：{holes} 个洞、打没的零件、断开的船，{same} 次一样"); s.Host.Paused = false; yield return 20;
        }
    }

    // 旗号：等舰长们自己发出号令，发号令的船要升起旗来，过了时候要收下来；对面的号令一面旗也不许升
    IEnumerable<int> Hoisted()
    {
        foreach (var (what, side) in new[] { ("风帆", "gb:nap=b74*4,fr:nap=b74*4"), ("一战", "wd:ww=wd_dre*3,wb:ww=wb_dr*3"), ("罗马", "ro:rr=ro_5c*4,ca:rr=ca_5*4") })
        {
            Begin("open_0", side, "8", "0", "sep=1400"); yield return 1; var b = new SeaBattle(SeaSkirmish.Build(_m.SeaArgs())); while (b.T < 2400 && !b.Over && !b.Events.Exists(e => e.T == EvT.Signal && e.Fac == 0)) { b.Events.Clear(); b.Step(); }
            var s = Begin("open_0", side, "8", MathF.Max(0, b.T - 3).ToString("F0"), "sep=1400"); s.SeeAll = false; yield return 5; s.Host.Speed = 16; var F = s.Part<SeaFleetView>(); int up = 0, foe = 0, said = 0; bool down = false; float at = -1; for (int f = 0; f < 4000 && !(at >= 0 && s.T > at + 62); f++)
            {
                foreach (var e in s.Events) if (e.T == EvT.Signal && s.Ships[e.A].Fac == 0) { said++; at = e.Time; } int g = -1; for (int i = 0; i < s.Ships.Length; i++) { if (F[i].HoistAt < 0) continue; if (s.Ships[i].Fac != 0) foe++; else g = i; } if (g >= 0) Go(s, s.At[g].Origin.X, s.At[g].Origin.Z, 120); up = Math.Max(up, F.Hoists); down = at >= 0 && s.T > at + 58 && F.Hoists == 0; yield return 0;
            }
            Ok(said > 0 && up == 1 && down && foe == 0, $"{what}：第 {b.T:F0} 秒发令，听到号令 {said} 次，同时升旗的船最多 {up} 条，到时候收下来了 {(down ? "是" : "没有")}，对面的船升旗 {foe} 次");
        }
    }
    IEnumerable<int> Turrets()
    {
        var s = Begin("open_0", "xu:w2=xu_iow+xu_cle*2+xu_fle*2,xj:w2=xj_yam+xj_tak*2+xj_kag*2", "8", "60"); s.SeeAll = true; yield return 5; int M = s.B.M.Length; var y0 = new float[M]; float t0 = s.T; for (int k = 0; k < M; k++) s.Mount(k, out y0[k], out _); float over = 0, top = 0; int turned = 0; var sim = new float[M]; for (int f = 0; f < 240; f++)
        {
            yield return 0; float dt = s.T - t0; t0 = s.T; if (dt <= 1e-5f) continue; for (int k = 0; k < M; k++) { s.Mount(k, out float y, out _); float w = MathF.Abs(M0.Wrap(y - y0[k])) / dt, q = MathF.Abs(M0.Wrap(s.B.M[k].Yaw - s.A.M[k].Yaw)) / MathF.Max(1e-4f, s.B.T - s.A.T); sim[k] = MathF.Max(sim[k] * (dt > .2f ? 0 : 1), q); if (w > .002f) turned++; top = MathF.Max(top, w); over = MathF.Max(over, w - sim[k] * 1.05f); y0[k] = y; }
        }
        Ok(turned > 50 && over < .02f, $"炮塔转了 {turned} 座次，画面最快 {top * 57.3f:F1} 度每秒，比模拟里快出来最多 {over * 57.3f:F2} 度每秒");
    }

    IEnumerable<int> Whole()
    {
        // 八方八个年代：旧的打不过新的，正好看各种古怪的组合
        var s = Begin("open_0", "gk:gp,ro:rr,ot:lm,jn:dis,gb:nap,us:in,wd:ww,xj:w2", "9", "0", "sep=1500"); s.SeeAll = true; yield return 5; int n0 = s.Ships.Length, bad = 0, off = 0, men = 0, most = 0; var seen = new Dictionary<EvT, int>(); s.Host.Speed = 20; double sum = 0; int fr = 0; for (int k = 0; k < 7000; k++)
        {
            int i = k / 24 % s.Ships.Length; if (k % 24 == 0) Go(s, s.At[i].Origin.X, s.At[i].Origin.Z, 40 + 60 * (k / 24 % 5), k * .37f, .1f + .1f * (k / 24 % 5)); foreach (var e in s.Events) seen[e.T] = seen.GetValueOrDefault(e.T) + 1; yield return 0; sum += _dt; fr++; bad += s.Part<SeaFleetView>().Bad(); var c = s.Part<SeaCrew>().Test(s); off += c.off; men += c.men; most = Math.Max(most, s.Part<SeaFleetView>().Drawn); if (s.B.T > 2400) break;
        }
        int sunk = 0; for (int i = 0; i < n0; i++) if (s.B.S[i].S == SState.Sunk) sunk++; Ok(bad == 0 && off == 0 && men > 1000, $"八方八个年代 {n0} 条船打到第 {s.T:F0} 秒：沉了 {sunk} 条，一眼最多 {most} 条，船员 {men} 人次，坏数 {bad}，站到船外面的 {off}，平均一帧 {sum / fr * 1000:F1} 毫秒"); GD.Print("  事件：" + string.Join(' ', seen.OrderByDescending(q => q.Value).Select(q => $"{q.Key}{q.Value}")));
    }

    // 古怪的船凑一起：没炮的、没桨没帆的、没舱的、人最少的、最小最大的、潜艇、火船，没有风，挤在两百米里
    IEnumerable<int> Odd()
    {
        var db = SeaDb.Get; var hs = new SeaHulls(); var L = db.Ships.ToArray(); IEnumerable<ShipType> Pick(Func<ShipType, HullDef, bool> f, int n) => L.Where(t => f(t, hs.Of(t))).OrderBy(t => t.L).Where((_, i) => i % 3 == 0).Take(n);
        var g = new[] { Pick((t, h) => h.Mounts.Length == 0, 4), Pick((t, h) => h.Comps.Length == 0, 3), L.OrderBy(t => t.Crew).Take(3), L.OrderBy(t => t.L).Take(3), L.OrderByDescending(t => t.L).Take(2), Pick((t, h) => t.Sub, 3), Pick((t, h) => t.FireShip, 2), Pick((t, h) => h.Masts.Length == 0 && h.OarP.Length == 0, 2) }.Select(q => q.Select(t => t.Key).Distinct().ToArray()).Where(q => q.Length > 0).ToArray(); string[] who = ["gk:gp", "ro:rr", "ot:lm", "jn:dis", "gb:nap", "us:in", "wd:ww", "xj:w2"];
        foreach (var (wind, sep, sea) in new[] { ("0", "200", "open_0"), ("30", "900", "open_0") })
        {
            string side = string.Join(',', g.Select((q, i) => who[i] + "=" + string.Join('+', q))); GD.Print("  " + side); var s = Begin(sea, side, wind, "0", "sep=" + sep); s.SeeAll = true; yield return 5; s.Host.Speed = 20; int bad = 0, off = 0, men = 0, fr = 0; for (int k = 0; k < 1200; k++) { int i = k / 12 % s.Ships.Length; if (k % 12 == 0) { Go(s, s.At[i].Origin.X, s.At[i].Origin.Z, 25 + 40 * (k / 12 % 4), k * .37f, .1f + .15f * (k / 12 % 5)); if (k % 240 == 0) s.Q.Level = k / 240 % 4; } yield return 0; fr++; bad += s.Part<SeaFleetView>().Bad(); var c = s.Part<SeaCrew>().Test(s); off += c.off; men += c.men; for (int j = 0; j < s.Ships.Length; j++) if (!s.At[j].IsFinite()) bad++; }
            Ok(bad == 0 && off == 0 && men > 5000, $"古怪的船 {s.Ships.Length} 条、风 {wind} 节、隔 {sep} 米，到第 {s.T:F0} 秒：坏数 {bad}，看了 {men} 人次，站到船外面的 {off}");
        }
    }

    IEnumerable<int> Again()
    {
        int R = (int)_m.Num("rounds", 20); var line = new List<string>(); (double v, double n, double r, double m) F = default, now = default; for (int k = 0; k < R; k++)
        {
            var s = Begin("open_0", k % 2 == 0 ? "xu:w2=xu_ess+xu_fle*2,xj:w2=xj_zui+xj_kag*2" : "gb:nap=b74*2,gk:gp", "8", "200"); s.SeeAll = true; yield return 4; _m.Sea.Close(); _m.Sea = null; yield return 3; GC.Collect(); GC.WaitForPendingFinalizers(); yield return 2; now = (RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6, Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount), (RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) + (double)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed)) / 1e6); if (k == R / 2 - 1) F = now; line.Add($"{now.v:F0}/{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) / 1e6:F0}/{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) / 1e6:F0}");
        }
        GD.Print("  每次关掉以后的显存（总/贴图/缓冲，MB）：" + string.Join(' ', line));
        /* 总数里有显卡分配器一整块一整块预留的地方，头十几次会一级一级涨到顶，不算漏；漏了东西一定涨在贴图和缓冲上 */ Ok(now.m - F.m < 1 && now.n <= F.n && now.r - F.r <= 3, $"开关 {R} 次，后一半：贴图加缓冲 {F.m:F1} → {now.m:F1} MB（连预留 {F.v:F0} → {now.v:F0}），节点 {F.n} → {now.n}，资源 {F.r} → {now.r}");
    }

    // 夹在两个部件中间的秒表：慢的那一帧慢在谁身上
    sealed class Tick : ISeaPart { public long At, By, Sum; public string Of; public void Prepare(SeaStage s) { } public void Load(SeaStage s) { } public void Frame(SeaStage s) { At = System.Diagnostics.Stopwatch.GetTimestamp(); By = GC.GetAllocatedBytesForCurrentThread(); } public void Unload(SeaStage s) { } }
    static List<Tick> Watch(SeaStage s) { var L = new List<Tick>(); var P = s.Parts.ToArray(); s.Parts.Clear(); void Add(string n) { var t = new Tick { Of = n }; L.Add(t); s.Parts.Add(t); } Add(""); foreach (var p in P) { s.Parts.Add(p); Add(p.GetType().Name); } return L; }
    static string Slow(List<Tick> L) { double q = 1000.0 / System.Diagnostics.Stopwatch.Frequency; var o = new List<string> { $"部件一共 {(L[^1].At - L[0].At) * q:F1}" }; for (int i = 1; i < L.Count; i++) { double ms = (L[i].At - L[i - 1].At) * q; if (ms > 1.5) o.Add($"{L[i].Of} {ms:F1}"); } return string.Join(' ', o); }
    IEnumerable<int> Times()
    {
        _m.GetWindow().ContentScaleSize = default; _m.GetWindow().Size = new Vector2I(2560, 1440); string a = "=b100*4+b74*14+ff*6", c = "=fr_118*4+b74*14+ff*6"; string all8 = $"gb:nap{a},fr:nap{c},pr:nap{a},ep:nap{a},ao:nap{a},ru:nap{a},am:nap{a},gb:nap{a}"; foreach (var (t, side, d) in new[] { ("八方 192 条风帆船", all8, 160f), ("同上，镜头拉远到 1500 米", all8, 1500f), ("四条战列舰近看", "xu:w2=xu_iow*2,xj:w2=xj_yam*2", 150f), ("验收第 14 条：八方 60 条混战，两艘航母、十艘冷战舰、三十条帆船", "gb:nap=b100*2+b74*8+ff*5,fr:nap=fr_118*2+b74*8+ff*5,xu:w2=xu_ess+xu_cle*2+xu_fle*3,xj:w2=xj_tak*2+xj_kag*4,za:c8=za_nim+za_tic*2+za_vir*2,zr:c8=zr_kir*2+zr_sov*4,wb:ww=wb_dr+wb_li+wb_e*1,wd:ww=wd_dre*2+wd_v*2", 220f) })
        {
            if (!t.StartsWith(_m.Arg("scene", ""))) continue;
            var s = t[0] == '验' ? Begin("open_0", side, "8", "120", "q=2", "sep=3500") : t[0] == '四' ? Begin("open_0", side, "8", "20", "q=2", "sep=450") : Begin("open_0", side, "8", "200", "q=2"); if (t[0] == '四') s.SeeAll = true; if (t[0] == '验') { s.SeeAll = true; s.Host.Speed = 4; } yield return 4; if (t[0] == '四') { var mid = (s.At[0].Origin + s.At[1].Origin + s.At[2].Origin + s.At[3].Origin) / 4; var ax = s.At[1].Origin - s.At[0].Origin; Go(s, mid.X, mid.Z, 560, MathF.Atan2(ax.X, ax.Z) + .25f, .2f); } else Go(s, s.At[0].Origin.X, s.At[0].Origin.Z, d); yield return 200; var vp = _m.GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(vp, true); long f0 = 0; var w = Watch(s); double stop = 0; int gcs = 0; string kind = ""; double gc = GC.GetTotalPauseDuration().TotalMilliseconds; int g2 = GC.CollectionCount(2); long heap = 0; var L = new List<double>(); var top = new List<(double ms, string e)>(); var all = new Dictionary<EvT, int>(); string last = ""; int dn = 0, n = t[0] == '验' ? 9000 : 1500; for (int k = 0; k < n; k++) { dn = Math.Max(dn, s.Part<SeaFleetView>().Drawn); if (t[0] == '验' && k % 150 == 0) { int i = k / 150 * 7 % s.Ships.Length; for (int j = 0; j < s.Ships.Length; j++) if (s.B.S[j].S == SState.Sinking && s.B.S[j].Sink < .5f) i = j; Go(s, s.At[i].Origin.X, s.At[i].Origin.Z, d, k * .01f); } foreach (var e in s.Events) all[e.T] = all.GetValueOrDefault(e.T) + 1; string now = string.Join(' ', s.Events.GroupBy(e => e.T).Select(q => $"{q.Key}{q.Count()}")); string cam = $"第 {k} 帧，战场 {s.T:F0} 秒，换镜头后第 {k % 150} 帧 {s.Ships[k / 150 * 7 % s.Ships.Length].T.Key}"; string part = Slow(w); f0 = System.Diagnostics.Stopwatch.GetTimestamp(); long a0 = GC.GetTotalAllocatedBytes(); yield return 0; heap += GC.GetTotalAllocatedBytes() - a0; for (int j = 1; j < w.Count; j++) w[j].Sum += w[j].By - w[j - 1].By; double ms = _dt * 1000, g1 = GC.GetTotalPauseDuration().TotalMilliseconds; int c2 = GC.CollectionCount(2); if (g1 > gc) { gcs++; if (g1 - gc > stop) { stop = g1 - gc; var gi = GC.GetGCMemoryInfo(GCKind.Any); kind = $"，那次是第 {gi.Generation} 代，搬了 {gi.PromotedBytes / 1048576.0:F1} MB，堆 {gi.HeapSizeBytes / 1048576.0:F0} MB"; } } L.Add(ms); top.Add((ms, ms < 8 ? "" : $"{cam}；{part}；到现在这一帧：{Slow(w)}，部件跑完到下一帧开头 {(System.Diagnostics.Stopwatch.GetTimestamp() - w[^1].At) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F1}，两次自检隔 {(System.Diagnostics.Stopwatch.GetTimestamp() - f0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F1}，显卡 {RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp):F1}，画面线程 {RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp) + RenderingServer.GetFrameSetupTimeCpu():F1}；垃圾回收停 {g1 - gc:F1}（大回收 {c2 - g2}）；{now}，上一帧 {last}")); gc = g1; g2 = c2; last = now; } foreach (var (ms, e) in top.OrderByDescending(q => q.ms).Take(4)) GD.Print($"  最慢的几帧 {ms:F1} 毫秒：{e}"); GD.Print($"  每帧新开的内存（KB）：整个进程 {heap / 1024.0 / n:F1}；" + string.Join(' ', w.Where(q => q.Sum / n > 100).OrderByDescending(q => q.Sum).Select(q => $"{q.Of} {q.Sum / 1024.0 / n:F1}"))); GD.Print($"  垃圾回收 {gcs} 次，最长停 {stop:F1} 毫秒{kind}"); GD.Print($"  镜头里最多 {dn} 条船，到第 {s.T:F0} 秒，这段时间的事：" + string.Join(' ', all.OrderByDescending(q => q.Value).Take(22).Select(q => $"{q.Key}{q.Value}"))); L.Sort(); Ok(L[L.Count / 2] < 16.7 && L[^1] < 25, $"{t}：{_m.GetViewport().GetVisibleRect().Size} 中位 {L[L.Count / 2]:F2} 毫秒，百分之九十九 {L[L.Count * 99 / 100]:F2}，最慢 {L[^1]:F1}");
        }
    }
    public void Close() { }
}
