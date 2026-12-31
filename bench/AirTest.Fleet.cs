using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    // 满载巡逻一直保持 30 架。再分两边交战，记录实际在飞数量；计时只包住 Step，逐刻核对另算。
    static void Fleet()
    {
        foreach (bool fight in new[] { false, true })
        {
            Battle Make(bool serial)
            {
                var w = new List<VehTest.Who>();
                for (int i = 0; i < 10; i++)
                {
                    int f = fight && i >= 5 ? 1 : 0;
                    w.Add(W(i < 5 ? "xb_spi" : "xd_109", f, (i % 5 - 2) * 120, f == 0 ? -500 : 500, f * C.PI));
                }
                if (!fight) w.Add(W("xd_rif", 1, -520, 520));
                var b = Mk(17, w.ToArray()); b.Serial = serial;
                foreach (var u in b.Units)
                {
                    if (u.Air == null) { u.Will = false; continue; }
                    var o = Order.Of(Ord.Cap); o.X = (u.Id % 5 - 2) * 110; o.Z = fight ? 0 : u.Id < 5 ? 130 : -130;
                    if (!b.Cmd(u, o)) throw new InvalidOperationException($"第 {u.Id} 队不能起飞");
                }
                return b;
            }
            var a = Make(true); var b = Make(false);
            static AirRec.Plane[] Planes(Battle g) => Aircraft.Of(g).All.SelectMany(x => x.A.Planes).ToArray();
            var p = Planes(a); var q = Planes(b); int warm = (fight ? 5 : 32) * C.HZ, n = 30 * C.HZ;
            var sa = new long[n]; var sb = new long[n]; int diff = -1, inside = 0, min = 30, shots = 0, hits = 0;
            bool ok = p.Length == 30 && q.Length == 30 && p.All(x => x.On);
            static long Step(Battle g) { long start = Stopwatch.GetTimestamp(); g.Step(); return Stopwatch.GetTimestamp() - start; }
            for (int t = -warm; t < n; t++)
            {
                long ta, tb; if ((t & 1) == 0) { ta = Step(a); tb = Step(b); } else { tb = Step(b); ta = Step(a); }
                if (t >= 0) { sa[t] = ta; sb[t] = tb; }
                bool same = a.Events.SequenceEqual(b.Events) && a.Phys.Live.SequenceEqual(b.Phys.Live) && a.M.Alive.SequenceEqual(b.M.Alive);
                int up = 0, near = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    var x = p[i]; var y = q[i];
                    same &= x.Pos == y.Pos && x.Vel == y.Vel && x.H == y.H && x.P == y.P && x.R == y.R && x.Hp == y.Hp && x.Cut == y.Cut &&
                        x.Dead == y.Dead && x.Gone == y.Gone && x.Ph_ == y.Ph_ && x.GunN == y.GunN && x.En.AsSpan().SequenceEqual(y.En) && x.Cr.AsSpan().SequenceEqual(y.Cr);
                    if (!x.On) continue; up++; if (MathF.Abs(x.X) < 600 && MathF.Abs(x.Z) < 600) near++;
                    ok &= float.IsFinite(x.Pos.LengthSquared() + x.Vel.LengthSquared()) && x.V > 0 && x.Agl(a.L) > 0;
                }
                if (!same) { diff = a.Tick; break; }
                if (t >= 0) { min = Math.Min(min, up); inside = Math.Max(inside, near); }
                foreach (var e in a.Events) { if (e.T == EvT.Shot) shots++; if (e.T == EvT.AirHit) hits++; }
                a.Events.Clear(); b.Events.Clear();
            }
            static string Time(long[] s)
            {
                Array.Sort(s); double k = 1000d / Stopwatch.Frequency;
                return $"平均 {s.Average() * k:0.000}，中位 {s[s.Length / 2] * k:0.000}，P95 {s[(int)(s.Length * .95)] * k:0.000} 毫秒";
            }
            Ok(ok && diff < 0 && (fight ? shots > 0 && hits > 0 : min == 30 && inside == 30),
                $"30 架{(fight ? "交战" : "巡逻")}，在飞最少 {min} 架，地图内最多 {inside} 架，开火 {shots} 次，中弹 {hits} 次，{(diff < 0 ? $"串并行 {a.Tick} 刻一致" : $"第 {diff} 刻不同")}");
            if (diff < 0) Say($"热身 {warm} 刻，计时 {n} 刻，每刻串行{Time(sa)}，并行{Time(sb)}");
        }
    }

    // 没有随行对空火力，只统计该型的航空炸弹，不把伴随的航炮、火箭爆炸算进去。
    static void Pattern()
    {
        var groups = GameDb.Get.Kinds.Where(k => k.Cls == Cls.Air && !Ty(k.Id).D.Hel && Ty(k.Id).Fit.NBomb > 0)
            .GroupBy(k => !Ty(k.Id).D.Bm ? "战斗机" : Ty(k.Id).D.Dive ? "俯冲" : Ty(k.Id).D.Hv ? "重型" : Ty(k.Id).D.Low ? "低空" : "水平");
        int modes = 0;
        foreach (var group in groups)
        {
            modes++; var dist = new List<float>(); int kinds = 0, up = 0, drop = 0, back = 0; float high = 0;
            foreach (var k in group)
            {
                var b = Mk(11, W(k.Id, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
                var u = b.Units[0]; var a = u.Air; var f = a.Ty.Fit; int full = a.Planes.Sum(p => p.Bm + p.Bm2);
                var o = Order.Of(Ord.Bomb); o.Z = 150; int count = 0, before = dist.Count; bool go = b.Cmd(u, o);
                Steps(b, 150, () =>
                {
                    foreach (var e in b.Events)
                    {
                        if (e.T == EvT.Bomb && e.A == u.Id) { count++; high += e.P.Y - b.L.Y(e.P.X, e.P.Z); }
                        if (e.T == EvT.Boom && (e.A == f.Bomb.Id || e.A == f.Bomb2?.Id || e.A == f.Napalm?.Id)) dist.Add(M0.Hyp(e.P.X - o.X, e.P.Z - o.Z));
                    }
                }, () => a.Phase == 2);
                bool done = go && a.Sorties == 1 && a.Phase == 2 && a.Left == u.N0;
                if (!done || count != full || dist.Count - before != full) Ok(false, $"{k.Id} 起飞 {go}，投下 {count}/{full}，爆炸 {dist.Count - before}，返航 {done}，耗时 {b.T:0.0} 秒");
                if (group.Key == "战斗机") Console.WriteLine($"    {k.Id} 落点误差（米） {string.Join(',', dist.Skip(before).Select(x => (int)x))}");
                kinds++; up += u.N0; drop += count; if (done) back += a.Left;
            }
            dist.Sort(); float Q(float x) => dist.Count == 0 ? float.NaN : dist[(int)((dist.Count - 1) * x)];
            // 固定地图和种子的散布回归，按投弹方式分别给 P90 留余量，避免重型机的宽容差掩盖俯冲投弹偏差。
            float limit = group.Key switch { "俯冲" => 20, "重型" => 210, "低空" => 80, _ => 100 };
            Ok(drop > 0 && dist.Count == drop && back == up && Q(.9f) < limit, $"{group.Key} {kinds} 个兵种，返航 {back}/{up} 架次，投弹 {drop}，平均高度 {high / drop:0} 米，偏离目标中位 {Q(.5f):0.0} 米，P90 {Q(.9f):0.0} 米");
        }
        Ok(modes == 5, $"覆盖 {modes} 种投弹方式");
    }

    // 同一场仗持续十分钟，一补满就再叫。编队出击次数和单机架次分别统计。
    static void Sorties()
    {
        var b = Mk(37, W("wb_dh4", 0, 0, -500), W("xd_stu", 0, -150, -500), W("xb_lan", 0, 150, -500),
            W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
        var flights = b.Units.Take(3).ToArray(); int[] calls = new int[3], up = new int[3], drops = new int[3];
        bool go = true;
        for (int t = 0; t < 600 * C.HZ; t++)
        {
            foreach (var u in flights)
            {
                var a = u.Air; if (a.Phase != 0 || a.Left == 0) continue;
                var o = Order.Of(Ord.Bomb); o.X = (u.Id - 1) * 170; o.Z = 160;
                if (!b.Cmd(u, o)) { go = false; continue; }
                calls[u.Id]++; up[u.Id] += a.Up;
            }
            b.Step(); foreach (var e in b.Events) if (e.T == EvT.Bomb && (uint)e.A < 3) drops[e.A]++;
            b.Events.Clear();
        }
        foreach (var u in flights)
        {
            int i = u.Id; var a = u.Air; int full = a.Ty.Fit.NBomb + a.Ty.Fit.NBomb2, left = a.Phase == 1 ? a.Planes.Sum(p => p.Bm + p.Bm2) : 0;
            Ok(go && calls[i] >= 2 && calls[i] == a.Sorties && up[i] == calls[i] * u.N0 && drops[i] + left == up[i] * full,
                $"{u.K.Id} 十分钟出击 {calls[i]} 趟，{up[i]} 架次，共投 {drops[i]} 枚，空中还带 {left} 枚");
        }
    }

    // 只用没有炸弹和火箭的机型；枪弹数按每架飞机的累计数，命中按实际弹丸打到人的事件。
    static void Strafe()
    {
        foreach (var id in new[] { "wd_fok", "xf_d52", "xr_yak" })
        {
            int shots = 0, hits = 0, fall = 0; bool ok = true; var f = Ty(id).Fit;
            for (uint seed = 3; seed < 6; seed++)
            {
                var b = Mk(seed, W(id, 0, 0, -500), W("ro_has", 1, OX, OZ, C.PI, 120)); var u = b.Units[0]; var e = b.Units[1];
                int before = hits; e.Will = false; ok &= b.Cmd(u, Order.Attack(e.Id));
                Steps(b, 45, () =>
                {
                    foreach (var x in b.Events)
                    {
                        if (x.T == EvT.HitMan && x.A == e.Id && x.Fac == u.Fac && f.Guns.Any(g => x.C == g.Ap.Ammo.Id || x.C == g.He?.Ammo.Id)) hits++;
                        if (x.A == u.Id && x.T is EvT.Bomb or EvT.Launch) ok = false;
                    }
                });
                int fired = u.Air.Planes.Sum(p => p.GunN); ok &= fired > 0 && hits > before; shots += fired; fall += e.N0 - e.N;
            }
            Ok(ok && shots > 0 && hits > 0 && fall > 0, $"{id} 三趟扫射共 {shots} 发，直接命中 {hits} 次，目标减员 {fall} 人");
        }
    }

    // 由真实碰撞盒判定左右翼，沿命中的射线结算；断掉的一侧不应再挡弹。
    static void Damage()
    {
        Parts();
        foreach (var id in new[] { "wb_cam", "xb_spi" })
        foreach (var side in new[] { 1, -1 })
        {
            var b = Mk(11, W(id, 0, 0, -500), W("xd_109", 1, 0, 500)); var u = b.Units[0]; var p = u.Air.Planes[0]; var type = u.Air.Ty;
            var air = Aircraft.Of(b); var ammo = b.Units[1].Air.Ty.Fit.Guns[0].Ap.Ammo;
            bool ok = b.Cmd(u, Order.Of(Ord.Cap)); Steps(b, 30, stop: () => MathF.Abs(p.Z) < 260);
            bool Wing(int sign, out HullHit hit)
            {
                var at = p.World(new Vector3(sign * type.Half * .75f, type.Y0, (type.Zr + type.Zf) * .5f));
                return air.Ray(at + p.Ay * 5, at - p.Ay * 5, -1, out hit) && hit.Un == u.Id && hit.Plane == 0;
            }
            int wing = side > 0 ? 3 : 4, other = side > 0 ? 4 : 3; uint bit = side > 0 ? 1u : 2u;
            ok &= Wing(-side, out var right) && right.Part == other;
            int n = 0;
            while (p.On && n < 80 && Wing(side, out var hit) && hit.Part == wing)
            {
                var t = Terminal.Of(ammo, ammo.V0); var r = b.Rng(n++, Use.Fire);
                air.Hit(hit, ref t, new Shot { Un = 1, Man = -1, Fac = 1, V = -p.Ay * ammo.V0, P = hit.P + p.Ay * 5, Ammo = (short)ammo.Id }, ref r);
            }
            bool gone = !Wing(side, out _), whole = Wing(-side, out right) && right.Part == other;
            Ok(ok && p.Dead && (side > 0 ? p.Wl >= 1 && p.Wr == 0 : p.Wr >= 1 && p.Wl == 0) && p.Why == 1 && (p.Cut & 3) == bit && gone && whole && u.N == u.N0 - 1 && b.Events.Count(e => e.T == EvT.AirDead) == 1,
                $"{id} {(side > 0 ? "左" : "右")}翼中弹 {n} 次，{Aircraft.WhyS[p.Why]}，断侧{(gone ? "通过" : "仍挡弹")}，另一侧{(whole ? "仍挡弹" : "穿过")}");
            Steps(b, 30, stop: () => p.Down);
            Ok(p.Down && u.N == u.N0 - 1, $"{id} 坠落 {p.FallT:0.0} 秒，余 {u.N}/{u.N0} 架");
        }
    }

    // 用机型自带的内部布置找受击部位。射线从外面进来，不直接给部件扣血。
    static void Parts()
    {
        foreach (var part in new[] { "发动机", "油箱", "驾驶员", "机尾" })
        {
            var b = Mk(11, W("xb_spi", 0, 0, -500), W("xd_109", 1, 0, 500)); var u = b.Units[0]; var p = u.Air.Planes[0]; var type = u.Air.Ty;
            var air = Aircraft.Of(b); var ammo = b.Units[1].Air.Ty.Fit.Guns[0].Ap.Ammo; var seat = type.S[type.Pil]; var tail = type.Tail;
            bool ok = b.Cmd(u, Order.Of(Ord.Cap)); Steps(b, 30, stop: () => MathF.Abs(p.Z) < 260);
            Vector3 local = part switch
            {
                "发动机" => type.Eng[0], "油箱" => type.Tank[0].P, "驾驶员" => new(seat.X, seat.Y, seat.Z),
                _ => new(tail.X1 * .75f, (tail.Y0 + tail.Y1) * .5f, (tail.Z0 + tail.Z1) * .5f)
            };
            bool Changed() => part switch { "发动机" => p.En[0] > 0, "油箱" => p.Tk[0] > 0, "驾驶员" => p.Cr[type.Pil] < 2, _ => p.Tail >= 1 };
            int n = 0; var at = p.World(local); var from = at + p.Ay * 5;
            while (p.On && n < 20 && !Changed() && air.Ray(from, at - p.Ay * 5, -1, out var h) && h.Un == u.Id && h.Plane == 0)
            {
                var t = Terminal.Of(ammo, ammo.V0); var r = b.Rng(n++, Use.Fire);
                air.Hit(h, ref t, new Shot { Un = 1, Man = -1, Fac = 1, V = -p.Ay * ammo.V0, P = from, Ammo = (short)ammo.Id }, ref r);
            }
            Ok(ok && n > 0 && Changed() && p.Hp < 1 && p.ByUnit == 1 && (part != "机尾" || p.Dead && p.Why == 2 && (p.Cut & 4) != 0),
                $"喷火{part}中弹 {n} 次，机体剩 {p.Hp:P0}，{(Changed() ? "部位受损" : "部位完好")}");
        }
    }
}
