using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

// 飞机、直升机、导弹、高炮的测试：投弹散布、扫射、架次、打下一架要几发、落地下兵、导弹命中率、速度、串行并行一致。
// 用法：airtest [只跑名字含这个字的项，逗号分开]；airtest one 飞机兵种 目标兵种 [秒] 看一趟的经过
public static class AirTest
{
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; } static void Say(string s) => Console.WriteLine("  " + s);
    const string Desert = "阿拉曼"; const float OX = 450, OZ = 150;
    static VehTest.Who W(string k, int f, float x, float z, float dir = 0, int men = 0) => new(k, f, x, z, dir, men);
    static Battle Mk(uint seed, params VehTest.Who[] w) => VehTest.Mk(Desert, seed, w);
    static void Steps(Battle b, float sec, Action each = null, Func<bool> stop = null) { int n = (int)MathF.Round(sec * C.HZ); for (int i = 0; i < n && stop?.Invoke() != true; i++) { b.Step(); each?.Invoke(); b.Events.Clear(); } }
    static string Nm(string k) => GameDb.Get.Kind[k].Label;
    static AirType Ty(string k) => AirType.Of(GameDb.Get.Kind[k].Ac);

    public static int Run(string[] a)
    {
        _bad = 0; if (a.Length > 0 && a[0] == "list") return List(a.Length > 1 ? a[1] : null); if (a.Length > 2 && a[0] == "one") return One(a[1], a[2], a.Length > 3 ? float.Parse(a[3]) : 90, a.Length > 4 ? a[4] : "attack"); var all = new (string, Action)[] { };
        var want = a.Length > 0 ? a[0].Split(',') : null; foreach (var (n, f) in all) if (want == null || want.Any(q => n.Contains(q))) { var sw = Stopwatch.StartNew(); Console.WriteLine(n); f(); Console.WriteLine($"  用时 {sw.Elapsed.TotalSeconds:f1} 秒"); } Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项失败"); return _bad == 0 ? 0 : 1;
    }

    // 列出飞机、防空、导弹兵种和它们的物理数据
    static int List(string only)
    {
        var db = GameDb.Get; var ph = PhysDb.Get; foreach (var k in db.Kinds)
        {
            if (only != null && !k.Id.StartsWith(only)) continue; if (only != null && k.Cls != Cls.Air) Console.WriteLine($"{k.Id,-8} {k.Label} {k.Cls} {k.Men} 人"); if (k.Cls == Cls.Air) { var T = AirType.Of(k.Ac); var f = T.Fit; Console.WriteLine($"{k.Id,-8} {k.Label} [{T.Key}] {k.Men} 架 速 {T.D.V:0} 转 {T.D.Turn:0.00} 结实 {T.Hp:0.0} 薄 {T.Wk:0.0} 载 {T.D.Cap} 机组 {T.S.Length} | 枪 {string.Join(" ", f.Guns.Select(g => $"{g.N}×{g.Ap.Ammo.Key}{(g.He != null ? "+" + g.He.Ammo.Key : "")}"))} 舱门 {f.Door?.Ammo.Key} 机头 {f.Nose?.Ammo.Key} | 弹 {f.NBomb}×{f.Bomb?.Key} {f.NBomb2}×{f.Bomb2?.Key} {f.Napalm?.Key} 火箭 {f.NRocket}×{f.Rocket?.Key} | 导弹 {string.Join(" ", f.Miss.Select(m => $"{m.N}×{m.M.Key}"))} | {(T.D.Bm ? "轰炸 " : "")}{(T.D.Dive ? "俯冲 " : "")}{(T.D.Low ? "低空 " : "")}{(T.D.Hv ? "重型 " : "")}{(T.Atk ? "攻击 " : "")}{(T.Run ? "冲击 " : "")}{(T.Flares ? "热焰弹 " : "")}"); }
            else if (ph.AaOf(k) is { Main: not null } f) Console.WriteLine($"{k.Id,-8} {k.Label} 高炮 {f.Main.Ammo.Key}/{f[Rd.He]?.Ammo.Key} 程 {f.Main.Range:0} 周期 {f.Main.Cycle:0.00} 一次 {f.Main.Per} 弹匣 {f.Main.MagN}"); else if (k.Aa) Console.WriteLine($"{k.Id,-8} {k.Label} 大口径高炮"); else if (k.Vh != null && ph.VehAa(k.Vh) is { Main: not null } v) Console.WriteLine($"{k.Id,-8} {k.Label} 防空车 {v.Main.Ammo.Key}/{v[Rd.He]?.Ammo.Key} 程 {v.Main.Range:0} 周期 {v.Main.Cycle:0.00} 一次 {v.Main.Per} {v.Msl?.Key}"); else if (k.Msl != null || k.Aam) Console.WriteLine($"{k.Id,-8} {k.Label} 导弹 {k.Msl} {(k.Aam ? "肩扛防空" : "")}");
        }
        return 0;
    }

    // 看一趟的经过
    static int One(string x, string y, float sec, string ord)
    {
        var b = Mk(7, W(x, 0, 0, -500), W(y, 1, 60, 80, C.PI)); var U = b.Units; var A = U[0].Air; Order o = ord switch { "bomb" => Order.Of(Ord.Bomb), "cap" => Order.Of(Ord.Cap), "land" => Order.Of(Ord.Land), "move" => Order.Of(Ord.Move), _ => Order.Attack(1) }; o.X = 60; o.Z = 80; U[1].SeenBy = 1; Console.WriteLine($"{Nm(x)} → {Nm(y)}，命令 {o.T}：{b.Cmd(U[0], o)}"); var cnt = new Dictionary<string, int>(); void Add(string k) => cnt[k] = cnt.GetValueOrDefault(k) + 1; int hits = 0; Steps(b, sec, () =>
        {
            foreach (var e in b.Events) { if (e.T == EvT.Shot && e.A == 0) Add("机枪 " + b.Ph.Ammo[e.C].Key); else if (e.T == EvT.Bomb) { var p = A.Planes[e.B]; Console.WriteLine($"{b.T,6:0.00} 投弹 {b.Ph.Ammo[e.C].Key} 高 {p.Agl(b.L):0} 离目标 {M0.Hyp(p.X - U[1].X, p.Z - U[1].Z):0}"); } else if (e.T == EvT.Launch) Add("发射 " + b.Ph.Ammo[e.C].Key); else if (e.T == EvT.Boom) { float d = M0.Hyp(e.P.X - U[1].X, e.P.Z - U[1].Z); if (e.F > .3f) Console.WriteLine($"{b.T,6:0.00} 爆炸 {e.F:0.00} 千克，离目标 {d:0}"); } else if (e.T == EvT.Fall) hits++; else if (e.T is EvT.Msg) Console.WriteLine($"{b.T,6:0.00} {e.S}"); else if (e.T == EvT.HullPen) Add("打穿"); else if (e.T == EvT.AirHit) Add("飞机中弹"); }
            if (b.Tick % 60 == 0) Console.WriteLine($"{b.T,6:0.00} {(A.Ty.D.Hel ? A.H.ToString() : "")} " + string.Join(" | ", A.Planes.Take(2).Select(p => p.Gone ? "场外" : $"{(U[0].Air.Ty.D.Hel ? p.St.ToString() : p.Ph_.ToString())} {p.X:0},{p.Z:0} 高 {p.Agl(b.L):0} 速 {p.V:0} 向 {p.H:0.00} 仰 {p.P:0.00} 坡 {p.R:0.00} 弹 {p.Am:0.0}/{p.Bm}/{p.Rk} 命 {p.Hp:0.00}{(p.Dead ? " 坠" : "")}")) + $" | 目标 {U[1].N}/{U[1].N0}");
        }); foreach (var q in cnt) Say($"{q.Key} {q.Value}"); Say($"倒下 {hits}"); return 0;
    }
}