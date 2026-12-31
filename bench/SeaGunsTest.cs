using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战火炮、接舷、船员那一组的自检：命中率和射速对史料，齐射的样子，选弹，跳帮和夺船，人账，士气，落水和救人。seagunstest [哪几组…]
// 单独打一次靶：seagunstest range a=gb:nap=b74*1 b=fr:nap=b74*1 d=200 v=4 vt=4 sec=600 n=4 zig=0
public static partial class SeaGunsTest
{
    static int _n, _bad;
    static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } }
    static void In(float a, float lo, float hi, string what) => Ok(a >= lo && a <= hi, $"{what}：得 {a:0.####}，应在 {lo:0.####} 到 {hi:0.####} 之间");
    public static int Run(string[] a)
    {
        SeaParts.Stubs = SeaField.Arg(a, "stub", ""); if (a.Length > 0 && a[0] == "range") { One(a); return 0; } if (a.Length > 0 && a[0] == "duel") { Duels(a); return 0; } if (a.Length > 0 && a[0] == "gang") { Gang(a); return 0; } if (a.Length > 0 && a[0] == "fight") { Fight(a); return 0; } if (a.Length > 0 && a[0] == "rush") { Rushes(a); return 0; } if (a.Length > 0 && a[0] == "kit") { Kits(); return 0; } if (a.Length > 0 && a[0] == "war") { Wars(a); return 0; } if (a.Length > 0 && a[0] == "sweep") { Sweep(a); return _bad; }
        var want = a.Where(q => !q.Contains('=')).ToArray(); (string, Action)[] all = [("hit", Hits), ("drill", Drills), ("shell", Picks), ("small", Arrows), ("board", Boards), ("three", Three), ("prize", Prizes), ("heart", Hearts), ("water", Waters), ("odd", Odds), ("book", Books), ("battle", Battles), ("age", Ages), ("every", Sweeps), ("cost", Costs)];
        foreach (var (k, f) in all) { if (want.Length > 0 && !want.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    // ---- 靶场：两条船照着写好的航线走（位置、速度每步按着放，摇摆、装填、瞄准、弹道全是真的） ----
    public sealed class Shoot { public float D = 200, V = 4, Vt = 4, Sec = 600, Zig, Head; public int N = 4; public string A, B, Map = "open"; public Action<SeaBattle> Init; public bool Loud, Fast; }
    public struct Got { public float Shots, Hits, Hull, Rate, Guns; public Dictionary<string, (double shots, double hull, double rig, double guns)> By; public double Time; }
    static Got Fire(Shoot q)
    {
        var g = new Got { By = [] }; void Add(string k, double a, double b, double c, double e) { var o = g.By.GetValueOrDefault(k); g.By[k] = (o.shots + a, o.hull + b, o.rig + c, o.guns + e); } double shots = 0, balls = 0, hits = 0, hull = 0, rate = 0, guns = 0; for (int k = 0; k < q.N; k++)
        {
            var b = SeaField.Make(q.A + "," + q.B, null, (uint)(11 + k * 7)); var s = b.Ships[0]; var t = b.Ships[^1]; q.Init?.Invoke(b); Put(s, 0, 0, q.Head, 0); Put(t, q.D, 0, 0, q.Vt); float z = 0, dir = 0, x = q.D, zt = 0; 
            int n = (int)(q.Sec * 10), h = 0, rg = 0; var seen = new HashSet<int>(); var all = new HashSet<int>(); for (int i = 0; i < n && t.Fights && s.Fights; i++)
            {
                foreach (var o in b.Ships) { o.Plan.ByPlayer = true; o.Plan.HasGo = false; } s.Plan.Tgt = t.Id; t.Plan.Tgt = s.Id; t.Plan.Fire = FireP.Hold; s.Plan.Fire = FireP.Free; Watch(b, s, t, seen, all, ref h, ref rg, Add); b.Step(); if (q.Loud && i % 100 == 50) foreach (var bt in s.Gun.Bats) { int m0 = s.Gun.List[bt.At]; ref var m = ref s.Mounts[m0]; ref readonly var hd = ref s.H.Mounts[m0]; Console.WriteLine($"      {b.T:0} 秒 {b.Db.Guns[bt.Gun].Key} 目标 {bt.Tgt} 诸元 {bt.Good} 挡 {bt.Blocked} 烟 {bt.Cover:0.00} 距 {bt.D:0} 抬 {bt.Sup * 57.3f:0.0} 初速 {bt.V0:0} 炮 {m.S} 装 {m.Load:0.00} 人 {m.Crew}/{m.Full} 向 {m.Yaw * 57.3f:0} 要 {m.YawWant * 57.3f:0} 仰 {m.El * 57.3f:0} 要 {m.ElWant * 57.3f:0} 正中 {hd.Dir * 57.3f:0}±{hd.Arc * 57.3f:0}"); } b.Events.Clear(); z += q.V * .1f; dir = q.Zig > 0 ? q.Zig * MathF.Sin(b.T * C.TAU / 420) : 0; x += MathF.Sin(dir) * q.Vt * .1f; zt += MathF.Cos(dir) * q.Vt * .1f; Put(s, 0, z, q.Head, q.Head != 0 ? 0 : q.V); if (q.Head != 0) s.Vel = new Vector3(0, 0, q.V); Put(t, x, zt, dir, q.Vt); t.Men.Stress = 0;
            }
            shots += s.Tally.Shots; balls += all.Count; hits += rg; hull += h; rate += b.T; for (int i = 0; i < s.MN; i++) if (s.Mounts[i].FiredAt > 0 && s.H.Mounts[i].Gun >= 0) { guns += s.Mounts[i].Barrels; Add(b.Db.Guns[s.H.Mounts[i].Gun].Key, 0, 0, 0, s.Mounts[i].Barrels / (double)q.N); }
        }
        g.Shots = (float)shots; g.Hits = (float)(hits / Math.Max(1, balls)); g.Hull = (float)(hull / Math.Max(1, balls)); g.Guns = (float)(guns / q.N); g.Rate = (float)(shots / Math.Max(1, guns / q.N) / Math.Max(1, rate)); g.Time = rate; return g;
    }
    // 每一发弹头一回碰到靶船的什么：船身（舷、甲板、炮座、上层建筑）算一类，桅帆桨算一类。葡萄弹和小弹丸不算
    static void Watch(SeaBattle b, SeaShip s, SeaShip t, HashSet<int> seen, HashSet<int> all, ref int hull, ref int rig, Action<string, double, double, double, double> add)
    {
        for (int i = 0; i < b.Shots.N; i++) { ref var q = ref b.Shots.A[i]; string gk = q.Ship == s.Id && q.Mount >= 0 && s.H.Mounts[q.Mount].Gun >= 0 ? b.Db.Guns[s.H.Mounts[q.Mount].Gun].Key : ""; if (q.N == 1 && q.Mount >= 0 && q.Ship == s.Id && all.Add(q.Id)) add(gk, 1, 0, 0, 0); if (q.Dead || q.N > 1 || q.Mount < 0 || q.Ship != s.Id || q.Wait > .1f || Vector3.Distance(q.P, t.A.O) > t.H.Rad + q.V.Length() * .1f + 5 || seen.Contains(q.Id)) continue; if (!b.Sys.Hulls.Ray(t, t.A.Local(q.P), t.A.Local(q.P + (q.V - t.Vel) * .1f), out var x)) continue; var w = t.World(x.P); if (w.Y < b.WaterY(w.X, w.Z) - .2f) continue; seen.Add(q.Id); if (x.K is HitK.Mast or HitK.Sail or HitK.Oar) { rig++; add(gk, 0, 0, 1, 0); } else { hull++; add(gk, 0, 1, 0, 0); } }
    }
    static void Put(SeaShip s, float x, float z, float dir, float v) { s.P.X = x; s.P.Z = z; s.P.Dir = dir; s.Way.V = v; s.Way.Side = 0; s.Way.Turn = 0; s.Vel = new Vector3(MathF.Sin(dir) * v, 0, MathF.Cos(dir) * v); s.A = new Axes(s.P); }
    static void One(string[] a)
    {
        var ds = SeaField.Arg(a, "d", "200").Split('/'); foreach (string d in ds) { var q = new Shoot { A = SeaField.Arg(a, "a", "gb:nap=b74*1"), B = SeaField.Arg(a, "b", "fr:nap=b74*1"), D = float.Parse(d), V = SeaField.Num(a, "v", 3), Vt = SeaField.Num(a, "vt", 3), Sec = SeaField.Num(a, "sec", 600), N = (int)SeaField.Num(a, "n", 4), Zig = SeaField.Num(a, "zig", 0), Head = SeaField.Num(a, "head", 0) / 57.3f, Loud = SeaField.Num(a, "see", 0) > 0 }; var sw = Stopwatch.StartNew(); var g = Fire(q); if (d == ds[0]) { var b = SeaField.Make(q.A + "," + q.B); var s = b.Ships[0]; Console.WriteLine($"  测距误差 {s.K.RangeErr * 100:0.0}% 瞄准 {s.K.AimErr * 1000:0.0} 毫弧 校射 {s.K.Spot:0.00} 手艺 {s.K.Skill:0.00} 开火距离 {s.K.OpenFire:0}，放近了打 {s.K.CloseIn:0}，有效 {s.K.EffRange:0}：" + string.Join("；", s.Gun.Bats.Select(x => $"{b.Db.Guns[x.Gun].Key} 最大仰角 {s.H.Mounts[s.Gun.List[x.At]].ElMax * 57.3f:0} 度 最远 {x.Far:0} 米"))); } Console.WriteLine($"  {d,6} 米：{g.Shots:0} 发，船身 {g.Hull * 100:0.0}%，桅帆 {g.Hits * 100:0.0}%，{g.Guns:0} 门炮，每门每分钟 {g.Rate * 60:0.00} 发，{sw.ElapsedMilliseconds} 毫秒"); foreach (var (k, v) in g.By) if (v.shots > 0) Console.WriteLine($"          {k,-10} {v.guns,4:0} 门 {v.shots,6:0} 发  船身 {100 * v.hull / v.shots,5:0.0}%  桅帆 {100 * v.rig / v.shots,5:0.0}%  每门每分钟 {v.shots / Math.Max(1, v.guns) / g.Time * 60:0.00}"); }
    }
    static void Kits()
    {
        var b = SeaField.Make("gb:nap=b74*1,fr:nap=b74*1"); var f = typeof(Gunnery).GetMethod("Arms", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); foreach (var n in SeaDb.Get.Navies) { var k = f.Invoke(null, [n.Nat, n.Era]); string W(string w) { var v = (WeaponDef)k.GetType().GetField(w).GetValue(k); return v == null ? "—" : $"{v.Key} {v.Range:0}米 {v.Cycle:0.0}+{v.Reload:0.0}/{v.MagN} Pa{v.Pa:0.00} Sa{v.Sa:0.000} Su{v.Su:0.00} Sm{v.Sm:0.000} M{v.Ammo.M:0.000}"; } Console.WriteLine($"{n.Era,-4} {n.Nat,-3} 弓 {W("Bow")} | 枪 {W("Gun")} | 投 {W("Dart")} | {(float)k.GetType().GetField("Edge").GetValue(k):0.0}"); }
    }

}
