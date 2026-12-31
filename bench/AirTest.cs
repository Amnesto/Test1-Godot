using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

// 固定翼和直升机出击、开火、发射事件，空地混战串行并行一致。
// 用法：airtest [只跑名字含这个字的项，逗号分开]；airtest one 飞机兵种 目标兵种 [秒] 看一趟的经过
public static partial class AirTest
{
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; } static void Say(string s) => Console.WriteLine("  " + s);
    const string Desert = "阿拉曼"; const float OX = 450, OZ = 150;
    static VehTest.Who W(string k, int f, float x, float z, float dir = 0, int men = 0) => new(k, f, x, z, dir, men);
    static Battle Mk(uint seed, params VehTest.Who[] w) => VehTest.Mk(Desert, seed, w);
    static void Steps(Battle b, float sec, Action each = null, Func<bool> stop = null) { int n = (int)MathF.Round(sec * C.HZ); for (int i = 0; i < n && stop?.Invoke() != true; i++) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.FireOut && e.A >= 0 && (e.A >= b.L.D.Houses.Length || M0.Hyp(b.L.D.Houses[e.A].X - e.P.X, b.L.D.Houses[e.A].Z - e.P.Z) > 1)) Ok(false, $"灭火事件把 {e.A} 号当成了房屋"); each?.Invoke(); b.Events.Clear(); } }
    static string Nm(string k) => GameDb.Get.Kind[k].Label;
    static AirType Ty(string k) => AirType.Of(GameDb.Get.Kind[k].Ac);

    public static int Run(string[] a)
    {
        _bad = 0; if (a.Length > 0 && a[0] == "list") return List(a.Length > 1 ? a[1] : null); if (a.Length > 2 && a[0] == "one") return One(a[1], a[2], a.Length > 3 ? float.Parse(a[3]) : 90, a.Length > 4 ? a[4] : "attack"); var all = new (string, Action)[] { ("flight", Flight), ("area", Area), ("sortie", Sortie), ("rearm", Rearm), ("bounds", Bounds), ("lift", Lift), ("sam", Sam), ("flak", AntiAir), ("wire", Wire), ("same", Same), ("fleet", Fleet), ("pattern", Pattern), ("precision", Precision), ("wide", Wide), ("strafe", Strafe), ("damage", Damage), ("cycles", Sorties), ("calibre", Calibre), ("pk", Pk) };
        var want = a.Length > 0 ? a[0].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : null; int ran = 0;
        foreach (var (n, f) in all) if (want == null || want.Any(q => n.Contains(q))) { ran++; var sw = Stopwatch.StartNew(); Console.WriteLine(n); f(); Console.WriteLine($"  用时 {sw.Elapsed.TotalSeconds:f1} 秒"); }
        if (ran == 0) { Console.Error.WriteLine($"没有匹配的空战测试：{a[0]}，可选 {string.Join("、", all.Select(t => t.Item1))}"); return 1; }
        Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项失败"); return _bad == 0 ? 0 : 1;
    }

    // 发射事件的 B 是人号。飞机号、武器号会让无关的士兵做发射动作。
    static bool Shooter(Battle b, Ev e)
    {
        if ((uint)e.A >= (uint)b.Units.Count) return false; var u = b.Units[e.A];
        return u.Air != null || u.Veh != null ? e.B == -1 : e.B >= u.O && e.B < u.O + u.N0;
    }
    static void Flight()
    {
        foreach (var (x, y, wait) in new[] { ("va_a1", "vn_zpu", 0), ("va_a1", "vn_zpu", 12), ("za_ah", "zr_72", 0) })
        {
            var b = Mk(7, W(x, 0, 0, -500), W(y, 1, 60, 80, C.PI)); var u = b.Units[0];
            var target = b.Units[1]; var piece = (target.Brain as SquadBrain)?.Piece;
            float ready = piece?.P.Tm ?? 0, first = -1, rounds = piece?.Rounds ?? 0;
            // 首波突袭可能先压制仍在准备的炮手。再让同一门炮完成准备后迎击，两个场景都用正常计时。
            Steps(b, wait);
            target.SeenBy = 1;
            bool go = b.Cmd(u, Order.Attack(1)), fly = false, guided = false; int shot = 0, bomb = 0, launch = 0, bad = 0; var ms = Missiles.Of(b);
            int aa = 0, dup = 0, tracking = 0; float last = 0;
            Steps(b, 15, () =>
            {
                foreach (var p in u.Air.Planes) if (p.On && p.Agl(b.L) > 5 && Vector3.DistanceSquared(p.Pos, new(p.Px, p.Py, p.Pz)) > .01f) fly = true;
                foreach (var e in b.Events) { if (e.T == EvT.Launch && !Shooter(b, e)) bad++; if (e.A != u.Id) continue; if (e.T == EvT.Shot) shot++; if (e.T == EvT.Bomb) bomb++; if (e.T == EvT.Launch) launch++; }
                if (Flak.Of(b).Busy(target))
                {
                    tracking++; last = b.Tick * C.DT;
                    foreach (var e in b.Events) if (e.A == target.Id && e.T is EvT.Shot or EvT.Gun)
                    { aa++; if (first < 0) first = b.Tick * C.DT; }
                    foreach (var e in target.Out.Evs) if (e.T is EvT.Shot or EvT.Gun) dup++;
                }
                if (ms != null) foreach (var m in ms.Live) if (m.Un == u.Id && b.Phys.Find(m.Id) >= 0) guided = true;
            });
            bool hel = u.Air.Ty.D.Hel; int systems = b.Systems.Count(s => s is Missiles);
            Ok(go && fly && launch > 0 && (hel ? guided : shot > 0 && bomb > 0), $"{Nm(x)} 出击：{(fly ? "已飞行" : "未飞行")}，发射 {launch} 次，{(hel ? guided ? "导弹在飞" : "没有在飞的导弹" : $"扫射 {shot} 刻，投弹 {bomb} 枚")}");
            Ok(launch > 0 && bad == 0 && systems == 1, $"发射人号错误 {bad} 次，导弹系统登记 {systems} 次");
            if (target.K.Aag)
            {
                Ok(tracking > 0 && ready >= 4 && ready <= 12 && (first < 0 || first + .001f >= ready) &&
                    dup == 0 && (aa > 0 || last < ready) && piece.F.InfiniteBelts &&
                    piece.Rounds == rounds && target.Ammo == rounds && !target.Spent,
                    $"第 {wait} 秒起飞，炮组准备 {ready:f2} 秒，跟踪 {tracking} 刻至 {last:f2} 秒，{(first < 0 ? "未及开火" : $"首发 {first:f2} 秒")}，开火 {aa} 发，重复 {dup} 次，弹药 {rounds} → {piece?.Rounds}");
                if (wait > 0) Ok(aa > 0, "已完成准备的高炮实际对空射击");
            }
        }
    }

    // 至少八队才会走并行分支。逐刻比事件、弹丸、飞机位置与伤亡。
    static void Same()
    {
        Battle Make(bool serial)
        {
            var b = Mk(7, W("va_a1", 0, 0, -500), W("va_60", 0, -80, -280), W("va_113", 0, 80, -270), W("va_rif", 0, 0, -250),
                W("vn_zpu", 1, 60, 80, C.PI), W("vn_54", 1, -80, 150, C.PI), W("vn_reg", 1, 0, 110, C.PI), W("vn_sa7", 1, 120, 180, C.PI));
            b.Serial = serial; b.Units[4].SeenBy = 1; b.Cmd(b.Units[0], Order.Attack(4)); return b;
        }
        var a = Make(true); var b = Make(false); int bad = -1, fire = 0;
        for (int i = 0; i < 15 * C.HZ; i++)
        {
            a.Step(); b.Step(); foreach (var e in a.Events) if (e.T == EvT.Launch) { if (!Shooter(a, e)) { Ok(false, $"第 {a.Tick} 刻，编队 {e.A} 的发射人号 {e.B} 无效"); return; } if (e.A == 0) fire++; }
            if (!a.Events.SequenceEqual(b.Events) || !a.Phys.Live.SequenceEqual(b.Phys.Live) || a.Units.Any(u => u.N != b.Units[u.Id].N) ||
                a.Units[0].Air.Planes.Any(p => p.Pos != b.Units[0].Air.Planes[p.I].Pos || p.Hp != b.Units[0].Air.Planes[p.I].Hp)) { bad = a.Tick; break; }
            a.Events.Clear(); b.Events.Clear();
        }
        Ok(bad < 0 && fire > 0, $"八队空地混战，机载发射 {fire} 次，串行和并行{(bad < 0 ? "逐刻一致" : $"第 {bad} 刻不同")}");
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
