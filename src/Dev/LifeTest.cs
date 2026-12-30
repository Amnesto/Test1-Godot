using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Era.View;
using Godot;

namespace Era.Dev;

// 开关检查：走界面的那条路（Shell、Loader、Play），同一个进程里反复开仗、换画质、退回菜单，看内存显存回不回得来、哪一帧卡住了。
//   dev=LifeTest rounds=5 sec=6 [sides=8] [back=0 不要菜单背后那一仗] [re=0 不换画质] [out=目录 存图] [set=map:国家:年代:国家:年代]
// 每轮：菜单（单数轮等背后的仗读完，双数轮读到一半就走）→ 载入 → 开战挨炮 → 换画质 → 菜单
public partial class LifeTest : Node, IDev
{
    Main M; Shell Sh; IEnumerator<float> _it; double _w; long _last; string _phase = "启动"; readonly Dictionary<string, (double max, int n, int slow)> _fr = []; readonly List<string> _log = []; int _bad; WireTest.Shelling _x;
    static readonly (string map, (string n, string e)[] s)[] Sets = [("m106", [("fr", "nap"), ("gb", "nap")]), ("m077", [("xd", "w2"), ("xr", "w2")]), ("m062", [("wd", "ww"), ("wb", "ww")]), ("m000", [("ro", "rr"), ("ca", "rr")]), ("m091", [("za", "c8"), ("zr", "c8")])];
    static readonly (string n, string e)[] Eight = [("fr", "nap"), ("ro", "rr"), ("xd", "w2"), ("az", "dis"), ("us", "in"), ("za", "c8"), ("eg", "bz"), ("sw", "tyw")];

    public void Start(Main m)
    {
        M = m; if (m.Num("back", 1) <= 0) m.Args["noback"] = "1"; Battle.Mods.Add(b => _x = new WireTest.Shelling(b, m.Arg("scene", "both"), m) { Stop = 1e9f }); Sh = new Shell(); m.AddChild(Sh); Sh.Start(m); _it = Run().GetEnumerator();
    }
    public void Frame(double dt)
    {
        long t = System.Diagnostics.Stopwatch.GetTimestamp(); double ms = _last == 0 ? 0 : (t - _last) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; _last = t; var q = _fr.GetValueOrDefault(_phase); if (ms > 100) GD.Print($"    慢帧 {ms:F0} ms：{_phase} {Sh.Load?.Last ?? Sh.Play?.Re?.Last ?? Sh.Back?.Last}"); _fr[_phase] = (Math.Max(q.max, ms), q.n + 1, q.slow + (ms > 100 ? 1 : 0));
        if ((_w -= dt) > 0) return; try { if (_it.MoveNext()) { _w = _it.Current; return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; }
        GD.Print("各段最慢的一帧：" + string.Join("  ", _fr.Select(p => $"{p.Key} {p.Value.max:F0} ms（{p.Value.n} 帧，超过 100 的 {p.Value.slow}）"))); foreach (var s in _log) GD.Print(s); GD.Print(_bad == 0 ? "开关检查通过" : $"开关检查有 {_bad} 处不对"); _w = 1e9; GetTree().Quit(_bad > 0 ? 1 : 0);
    }
    static double Mb(RenderingServer.RenderingInfo q) => RenderingServer.GetRenderingInfo(q) / 1e6;
    string Mem()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); RenderingServer.ForceSync(); using var p = System.Diagnostics.Process.GetCurrentProcess();
        return $"显存 {Mb(RenderingServer.RenderingInfo.VideoMemUsed):F0}（贴图 {Mb(RenderingServer.RenderingInfo.TextureMemUsed):F0} 缓冲 {Mb(RenderingServer.RenderingInfo.BufferMemUsed):F0}） 托管 {GC.GetTotalMemory(true) / 1e6:F0} 引擎 {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1e6:F0} 进程 {p.PrivateMemorySize64 / 1e6:F0} MB  对象 {Performance.GetMonitor(Performance.Monitor.ObjectCount)} 资源 {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)} 节点 {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} 游离 {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)} 句柄 {p.HandleCount} 线程 {p.Threads.Count}";
    }
    void Pic(string n) { if (M.Args.TryGetValue("out", out var o)) GetViewport().GetTexture().GetImage().SaveJpg($"{o}/{n}.jpg", .9f); }
    Match Mk(int r)
    {
        var (map, S) = Sets[r % Sets.Length]; int sides = (int)M.Num("sides", 2); if (M.Args.TryGetValue("set", out var w)) { var p = w.Split(':'); map = p[0]; S = [.. Enumerable.Range(0, p.Length / 2).Select(i => (p[1 + i * 2], p[2 + i * 2]))]; } else if (sides > 2) S = Eight[..sides];
        var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = (uint)(5 + r), Rule = S.Length > 2 ? Rule.Brawl : Rule.Meet, Minutes = 20 }; for (int i = 0; i < S.Length; i++) o.Sides.Add(new Skirmish.Side { Nation = S[i].n, Era = S[i].e, Team = -1, Human = i == 0, Funds = (int)M.Num("funds", Match.Def(S.Length)), Attacker = i == 0 });
        return new Match { O = o, Me = 0, Brawl = S.Length > 2, Title = "开关检查 " + r, Goal = Txt.Goal(o.Rule, "据点", true, 20), Names = S.Select(q => GameDb.Get.Nat[q.n].Name).ToArray(), Cols = S.Select((_, i) => BrawlPage.Pal[i]).ToArray() };
    }
    IEnumerable<float> Run()
    {
        int rounds = (int)M.Num("rounds", 5); float sec = M.Num("sec", 6); bool back = !M.Args.ContainsKey("noback"); yield return 1; _log.Add("开机       " + Mem());
        for (int r = 0; r < rounds; r++)
        {
            _phase = "菜单"; if (back && r % 2 == 0) { for (int i = 0; i < 1500 && Sh.Back is not { Ready: true }; i++) yield return .01f; yield return 2.5f; if (r == 0) Pic("life_menu"); } else yield return back ? 1.1f : .2f;
            _phase = "载入"; Sh.Begin(Mk(r)); var l = Sh.Load; for (int i = 0; i < 6000 && Sh.State == Shell.St.Loading; i++) { if (i == 12) Pic($"life_load{r}"); yield return .01f; } if (Sh.State != Shell.St.Battle) { GD.Print("没进战场 " + Sh.State); _bad++; yield break; }
            GD.Print($"第 {r} 轮 {l.Battle.M.N} 人 {l.Battle.Units.Count} 队：建立 {l.Build} 读取 {l.Prep} 上传 {l.Load} ms  {l.Detail()}");
            _phase = "部署"; yield return .8f; _phase = "战斗"; Sh.Play.Start(); yield return sec * .6f; Pic($"life_a{r}");
            if (M.Num("re", 1) > 0) { _phase = "换画质"; Prefs.Quality = Prefs.Quality == 2 ? 1 : 2; Sh.QualityChanged(); for (int i = 0; i < 3000 && Sh.Play.Rebuilding; i++) yield return .01f; var b = Sh.Play.S; for (int i = 0; i < 20 && !b.Host.Idle; i++) yield return .01f; _phase = "战斗"; yield return sec * .2f; Pic($"life_b{r}"); }
            // 停住对一次账：画面这一份地形要和模拟的一样
            Sh.Play.Pause(true); yield return .5f; var S = Sh.Play.S; ulong u = S.Host.Battle.L.Hash(), v = S.Ground.Hash(); bool same = u == v; if (!same && S.B.T - S.T < .001f) _bad++; GD.Print($"第 {r} 轮 T={S.T:F2}/{S.B.T:F2}/{S.Host.Battle.T:F2} 弹坑 {S.Ground.Craters.Count - S.Land.Craters.Length} 地形 {(same ? "一致" : "差半拍")}");
            yield return sec * .1f; var full = Mb(RenderingServer.RenderingInfo.VideoMemUsed); _phase = "离开"; Sh.Leave(true); M.Args["noback"] = "1"; for (int i = 0; i < 600 && Sh.Dropping; i++) yield return .01f; yield return .6f; _phase = "清点"; _log.Add($"第 {r} 轮后   {Mem()}   （仗里显存 {full:F0}）"); if (back) M.Args.Remove("noback");
        }
        _phase = "收场"; yield return .1f;
    }
}
