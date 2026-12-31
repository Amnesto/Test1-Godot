using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 整仗：每个年代一场、随便两个年代碰上、八方混战。查人账、NaN、炮座的数在不在范围里、烟团多不多、有没有人整场不开火
public static partial class SeaGunsTest
{
    public sealed class War { public string Sides, Bad, End; public int Ships, Shots, Killed, Strike, Taken, Board, Sunk, Boom, Clouds, Links, Silent, Hits, Capable, Wide, Named; public float First = -1, Blood = -1, T, Lost, Dead; public double Ms, MeanCloud; public int[] By = new int[7]; }
    static string Sane(SeaBattle b)
    {
        foreach (var s in b.Ships)
        {
            if (!float.IsFinite(s.Men.Stress + s.Men.Heart + s.Men.Tired + s.Men.Shock + s.Gun.Work + s.Gun.Shook + s.Gun.Iso + s.Deck.On)) return $"{b.T:0} 秒 {s.Name} 士气那几样有 NaN"; foreach (ref readonly var m in s.Mounts) { if (!float.IsFinite(m.Yaw + m.El + m.YawWant + m.ElWant + m.Load)) return $"{b.T:0} 秒 {s.Name} 炮座有 NaN"; if (m.Left < 0 || m.Crew < 0 || m.Crew > m.Full || m.Load > 1.0001f || m.Load < 0) return $"{b.T:0} 秒 {s.Name} 炮座的数出界：剩 {m.Left} 人 {m.Crew}/{m.Full} 装 {m.Load}"; }
            foreach (ref readonly var q in s.Gun.Bats.AsSpan()) if (!float.IsFinite(q.Er + q.Ed + q.Kv + q.Kd + q.Tof + q.D + q.Sup + q.Side1 + q.Sig + q.SigE + q.V.X + q.V.Z + q.To.X)) return $"{b.T:0} 秒 {s.Name} 射击诸元有 NaN"; if (s.Alive && s.Fights && s.Posts.Sum() > s.Hands + 6 + s.Men.All / 8) return $"{b.T:0} 秒 {s.Name} 岗位上 {s.Posts.Sum()} 人，能干活的只有 {s.Hands}";
        }
        foreach (ref var q in b.Shots.Span) if (!float.IsFinite(q.P.X + q.P.Y + q.P.Z + q.V.X + q.V.Y + q.V.Z)) return $"{b.T:0} 秒 弹丸有 NaN"; return null;
    }
    static War Fight1(string sides, uint seed, float min, bool rush, float sep = 0, string map = null, bool calm = false)
    {
        var w = new War { Sides = sides }; try
        {
            var o = SeaField.Opt(sides, map, seed, 120, sep); var st = SeaSkirmish.Build(o); if (calm) st.Wind = default; var b = new SeaBattle(st, true); var took = new int[b.Ships.Length]; Array.Fill(took, -9999); if (rush) Rush(b); w.Ships = b.Ships.Length; var sw = Stopwatch.StartNew(); double sum = 0; for (int i = 0; i < min * 600 && !b.Over; i++)
            {
                b.Step(); if (i % 20 == 0) w.Bad ??= Audit(b) ?? Sane(b); int puff = 0; foreach (ref var c in b.Clouds.Span) if (c.K == 1) puff++; w.Clouds = Math.Max(w.Clouds, puff); sum += puff; w.Links = Math.Max(w.Links, b.Sys.Guns.LinkN); foreach (var e in b.Events) { if (e.T == EvT.Broadside) { w.Wide++; if (e.C >= 0) w.Named++; } } foreach (var e in b.Events) switch (e.T) { case EvT.Broadside or EvT.Gun or EvT.Volley or EvT.Arrow: if (w.First < 0) w.First = b.T; break; case EvT.Strike: w.Strike++; break; case EvT.Taken: w.Taken++; if (b.Ships[e.A].S == SState.Prize && b.Tick - took[e.A] < 295) w.Bad ??= $"{b.T:0} 秒 {b.Ships[e.A].Name} 半分钟里易手两次"; took[e.A] = b.Tick; break; case EvT.BoardGo: w.Board++; break; case EvT.Sunk: w.Sunk++; break; case EvT.Magazine: w.Boom++; break; } b.Events.Clear(); if (w.Blood < 0 && b.LastHarm > 0) w.Blood = b.T;
            }
            w.Ms = sw.Elapsed.TotalMilliseconds / Math.Max(1, b.Tick); w.MeanCloud = sum / Math.Max(1, b.Tick); w.T = b.T; w.End = b.Over ? b.Why : "没打完"; float all = 0, lost = 0, dead = 0, men = 0; foreach (var s in b.Ships) { w.Shots += s.Tally.Shots; w.Killed += s.Tally.Killed; w.Hits += s.Tally.Hits; w.By[(int)s.S]++; all += s.Cost; if (s.S is not (SState.Ok or SState.Fled) || s.Own != s.Fac) lost += s.Cost; men += s.Men.All; dead += s.Men.Dead + s.Men.Hurt; if (s.Gun.Armed) { w.Capable++; if (s.Tally.Shots == 0) w.Silent++; } } w.Lost = lost / all; w.Dead = dead / men;
        }
        catch (Exception e) { w.Bad = e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(q => q.Contains("Sea"))?.Trim(); } return w;
    }
    static string Say(War w) => $"    {w.Sides}：{w.Ships} 条 {w.T / 60:0} 分，第一炮 {w.First:0} 秒，见血 {w.Blood:0}，放 {w.Shots} 中 {w.Hits}（{100f * w.Hits / Math.Max(1, w.Shots):0.0}%），损 {w.Lost * 100:0}% 死伤 {w.Dead * 100:0}%，降 {w.Strike} 夺 {w.Taken} 跳 {w.Board} 沉 {w.Sunk} 爆 {w.Boom} 走 {w.By[(int)SState.Fled]}，没开火 {w.Silent}/{w.Capable}，炮烟最多 {w.Clouds} 平均 {w.MeanCloud:0}，{w.Ms:0.00} 毫秒/步，{w.End}{(w.Bad != null ? " 【" + w.Bad + "】" : "")}";
    // seagunstest war era=nap,ww min=40 seed=1 rush=0；era=all 每个年代一场；pair=1 每两个年代碰一场；gang=8 八方
    static void Wars(string[] a)
    {
        var eras = SeaDb.Get.Navies.Select(q => q.Era).Distinct().ToArray(); string want = SeaField.Arg(a, "era", "all"); var L = new List<string>(); string one = SeaField.Arg(a, "side", ""); if (one != "") L.Add(one); else if (SeaField.Num(a, "pair", 0) > 0) { for (int i = 0; i < eras.Length; i++) for (int j = i + 1; j < eras.Length; j++) L.Add($"{SeaField.Nat(eras[i], 0)}:{eras[i]}:2000,{SeaField.Nat(eras[j], 1)}:{eras[j]}:2000"); } else foreach (string e in want == "all" ? eras : want.Split(',')) L.Add($"{SeaField.Nat(e, 0)}:{e},{SeaField.Nat(e, 1)}:{e}");
        float min = SeaField.Num(a, "min", 30); bool rush = SeaField.Num(a, "rush", 0) > 0; uint seed = (uint)SeaField.Num(a, "seed", 1); var R = new War[L.Count]; Parallel.For(0, L.Count, new ParallelOptions { MaxDegreeOfParallelism = (int)SeaField.Num(a, "par", 4) }, i => R[i] = Fight1(L[i], seed, min, rush, SeaField.Num(a, "sep", 0))); foreach (var w in R) Console.WriteLine(Say(w));
    }

    // 每一种船的每一种炮都真的响过：靶船依次摆在船头、左舷、船艉、右舷，按它打得到的距离放近一些。seagunstest sweep [key=船型] [see=1]
    static (string bad, int bats) Try(ShipType t, string nat, string era, bool see)
    {
        var done = new HashSet<string>(); var all = new HashSet<string>(); string foe = SeaField.Nat("nap", 1), why = ""; float near = 0; for (int side = 0; side < 4; side++)
        {
            SeaBattle b; try { b = SeaField.Make($"{nat}:{era}={t.Key}*1,gb:nap=b74*1", null, 3, true); } catch (Exception e) { return ("搭不起来：" + e.Message, 0); }
            var s = b.Ships[0]; var g = b.Ships[^1]; foreach (var o in b.Ships) if (o != s && o != g) { Put(o, 40000 + 300 * o.Id, 40000, 0, 0); } if (s.Gun.Bats.Length == 0) return (null, 0); float lo = 1e9f; foreach (ref readonly var q in s.Gun.Bats.AsSpan()) { string k = b.Db.Guns[q.Gun].Key + (q.Port ? "·" + q.Deck : "") + (q.Side != 0 ? q.Side > 0 ? "左" : "右" : ""); all.Add(k); if (q.Far > 0) lo = MathF.Min(lo, q.Far); else why = k + " 射程是零"; } bool auto = false; foreach (ref readonly var q in s.Gun.Bats.AsSpan()) auto |= q.Auto; float d = near = MathF.Min(MathF.Min(lo * .5f, s.K.OpenFire * .5f), auto ? 2500 : 1e9f); d = MathF.Max(d, 8 + g.H.B * .5f + ((side & 1) == 0 ? s.H.L * .5f : s.H.B * .5f)); near = d;
            float w = side * MathF.PI / 2; Put(s, 0, 0, 0, 0); Put(g, MathF.Sin(w) * d, MathF.Cos(w) * d, w + MathF.PI / 2, 0); var p0 = s.P; var p1 = g.P; int n = 3000; /* 小炮艇横摇十几度，旋座重炮得等船摇到合适的那一下，半天才打得出一炮 */ for (int i = 0; i < n && (i < 900 || done.Count < all.Count); i++) { foreach (var o in b.Ships) { o.Plan.ByPlayer = true; o.Plan.HasGo = false; } Face(s, g.Id); Face(g, s.Id, FireP.Hold); g.Men.Stress = 0; b.Step(); foreach (var e in b.Events) { if (e.T == EvT.Gun && e.A == s.Id) { ref var q = ref s.Gun.Bats[Math.Max(0, (int)s.Gun.Of[e.B])]; done.Add(b.Db.Guns[q.Gun].Key + (q.Port ? "·" + q.Deck : "") + (q.Side != 0 ? q.Side > 0 ? "左" : "右" : "")); } } for (int m = 0; m < s.MN; m++) if (s.Mounts[m].FiredAt == b.Tick && s.Gun.Of[m] >= 0) { ref var q = ref s.Gun.Bats[s.Gun.Of[m]]; done.Add(b.Db.Guns[q.Gun].Key + (q.Port ? "·" + q.Deck : "") + (q.Side != 0 ? q.Side > 0 ? "左" : "右" : "")); } b.Events.Clear(); if (!s.Fights || !g.Fights) break; Put(s, p0.X, p0.Z, p0.Dir, 0); Put(g, p1.X, p1.Z, p1.Dir, 0); g.F.Flood = 0; }
            if (see) Console.WriteLine($"      舷 {side} 隔 {d:0}：{string.Join(" ", s.Gun.Bats.Select(q => $"{b.Db.Guns[q.Gun].Key} 目标 {q.Tgt} 诸元 {q.Good} 挡 {q.Blocked} 离 {q.D:0} 抬 {q.Sup * 57.3f:0.0}"))} 看见 {s.Gun.FoeN} 令 {s.Plan.Fire} {s.S} {g.S} 响过 {string.Join(",", done)}；座 {string.Join(" ", s.Mounts.ToArray().Select(m => $"[{m.S} 目标{m.Tgt} 装{m.Load:0.00} 剩{m.Left} 人{m.Crew}/{m.Full} 向{m.Yaw * 57.3f:0}/{m.YawWant * 57.3f:0} 仰{m.El * 57.3f:0.0}/{m.ElWant * 57.3f:0.0}]"))} 放 {s.Tally.Shots}"); if (done.Count == all.Count) break;
        }
        var left = all.Where(q => !done.Contains(q)).ToArray(); return (left.Length == 0 && why == "" ? null : why + " 没响过：" + string.Join("、", left) + $"（隔 {near:0} 米）", all.Count);
    }
    static void Sweep(string[] a)
    {
        var db = SeaDb.Get; string key = SeaField.Arg(a, "key", ""); if (SeaField.Num(a, "high", 0) > 0) { foreach (var n in db.Navies) foreach (var t in db.ShipsOf(n.Nat, n.Era)) if (key == "" || t.Key == key) { var s = SeaField.Make($"{n.Nat}:{n.Era}={t.Key}*1,gb:nap=b74*1", null, 3, true).Ships[0]; Console.WriteLine($"    {n.Era} {t.Key} {t.Name} 干舷 {s.H.Fb:0.0} 瞄 {s.Gun.AimY:0.0} 倍 {s.Gun.AimY / s.H.Fb:0.00} 板 {string.Join(" ", s.H.Plates.Select(p => $"{p.Place}:{p.Mm:0}mm z{p.Z0:0}..{p.Z1:0} y{p.Y0:0.0}..{p.Y1:0.0}"))} 炮 {string.Join(" ", s.H.Mounts.ToArray().Take(6).Select(m => $"{m.K} y{m.P.Y:0.0}"))} 零件 {string.Join(" ", s.H.Parts.Select(p => $"{p.K}:{p.Half.Z * 2:0}x{p.C.Y + p.Half.Y:0.0}"))}"); } return; } var L = new List<(ShipType t, string nat, string era)>(); foreach (var n in db.Navies) foreach (var t in db.ShipsOf(n.Nat, n.Era)) if (!t.Fixed && (key == "" || t.Key == key) && !L.Any(q => q.t == t)) L.Add((t, n.Nat, n.Era)); var R = new (string bad, int bats)[L.Count]; Parallel.For(0, L.Count, new ParallelOptions { MaxDegreeOfParallelism = (int)SeaField.Num(a, "par", 4) }, i => R[i] = Try(L[i].t, L[i].nat, L[i].era, SeaField.Num(a, "see", 0) > 0)); int bad = 0; for (int i = 0; i < L.Count; i++) if (R[i].bad != null) { bad++; Console.WriteLine($"    {L[i].era} {L[i].t.Key} {L[i].t.Name}：{R[i].bad}"); } Ok(bad == 0, $"{L.Count} 种船里 {bad} 种有炮不响"); Console.WriteLine($"    {L.Count} 种船，{R.Sum(q => q.bats)} 组炮，{bad} 种有炮没响过；一条船最多 {R.Max(q => q.bats)} 组");
    }

    // ---- 自动跑的几组 ----
    // 整仗：接舷混战、八方、贴脸开场、隔得老远开场、相差三千年的两方、没有风、内战铁甲舰
    static void Battles()
    {
        string[] eras = SeaDb.Get.Navies.Select(q => q.Era).Distinct().ToArray(); (string name, string side, float min, bool rush, float sep, bool calm)[] L = [("希波接舷", "gk:gp,mk:gp", 20, true, 0, false), ("布匿接舷", "ro:rr,ca:rr", 20, true, 0, false), ("风帆靠上去打", "fr:nap,gb:nap", 20, true, 0, false), ("八方八个年代", SeaField.Big(8, 48, eras.Where((_, i) => i % 2 == 0).Take(8).ToArray()), 12, true, 0, false), ("贴脸开场", "wb:ww=wb_qe*2+wb_inv*2,wd:ww=wd_kon*2+wd_der*1", 6, false, 60, false), ("隔三十公里", "xb:w2=xb_kgv*2,xd:w2=xd_bis*2", 12, false, 30000, false), ("青铜时代对冷战", $"{SeaField.Nat("bz", 0)}:bz,{SeaField.Nat("c8", 0)}:c8", 10, false, 2000, false), ("没有风", "gb:nap=b74*3,fr:nap=f74*3,gk:gp=gk_tri*3", 12, true, 300, true), ("铁甲舰", "us:in,cs:in", 25, false, 0, false)];
        var R = new War[L.Length]; Parallel.For(0, L.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => R[i] = Fight1(L[i].side, 3, L[i].min, L[i].rush, L[i].sep, null, L[i].calm)); for (int i = 0; i < L.Length; i++) { Ok(R[i].Bad == null, $"{L[i].name}：{R[i].Bad}"); Ok(R[i].Shots > 0, $"{L[i].name}：谁也没开火"); Console.WriteLine($"  {L[i].name}" + Say(R[i])[3..]); }
        Ok(R[2].Wide > 50 && R[2].Named > R[2].Wide / 2, $"舷炮齐放的事件 {R[2].Wide} 条，写明弹种的只有 {R[2].Named} 条"); Console.WriteLine($"    舷炮齐放的事件 {R[2].Wide} 条，{R[2].Named} 条写明是哪种弹（其余是混着放）");
        // 一个线程和好多线程跑出来一模一样，接舷夺船也算在里头
        foreach (string side in new[] { "ro:rr=ro_5c*6,ca:rr=ca_5*6,gk:gp=gk_tri*4,ay:hm=ay_har*3", "gb:nap=b74*6,fr:nap=f74*6,am:nap=am_44*3", "xb:w2=xb_kgv*2+xb_dio*2,xj:w2=xj_yam*1+xj_kag*2,za:c8=za_tic*1" }) { ulong H(bool serial) { SeaBattle q; try { q = SeaField.Make(side, null, 9, serial, 120, 400); } catch (Exception e) { Ok(false, side + " " + e.Message); return 0; } Rush(q); return SeaField.Hashes(q, 420); } ulong h1 = H(true), h2 = H(false); Ok(h1 == h2 && h1 != 0, $"{side}：单线程 {h1:x} 多线程 {h2:x}"); }
        // 正在打天上的炮座，装填和转动归航空那一组，这里一下也不许动
        var b = SeaField.Make("xb:w2=xb_kgv*1,xd:w2=xd_bis*1", null, 5, true, 120, 9000); SeaField.Run(b, 5); var s = b.Ships[0]; var o = new SeaOut(); for (int i = 0; i < s.MN; i++) if (s.Gun.Of[i] >= 0) { ref var m = ref s.Mounts[i]; m.Duty = 1; m.Load = .25f; m.Yaw = .1f; m.El = .2f; } b.Sys.Guns.Arm(s, o); int moved = 0, mine = 0; for (int i = 0; i < s.MN; i++) if (s.Gun.Of[i] >= 0) { mine++; ref var m = ref s.Mounts[i]; if (m.Load != .25f || m.Yaw != .1f || m.El != .2f) moved++; } Ok(mine > 5 && moved == 0 && o.Shot.N == 0, $"打天上的 {mine} 座炮里有 {moved} 座被动过，还放了 {o.Shot.N} 发");
    }
    // 内战铁甲舰和冷战的命中率、最大射程、多远开火
    static void Ages()
    {
        // 瑟堡外海 1864：亚拉巴马号放了约 370 发，奇尔沙治号挨了 27 发，7.3%（1864 年的外交文书；history.navy.mil、usni.org 说 370 发）；开头约一千五百码，后来绕圈靠到五六百码
        float hit = 0; foreach (float d in new[] { 450f, 800 }) { var g = At("cs:in=cs_ala*1", "us:in=us_kea*1", d, 4, 4, 0, 1200, 6); double sh = g.By.Sum(q => q.Value.shots), hu = g.By.Sum(q => q.Value.hull); hit += (float)(hu / Math.Max(1, sh)) / 2; } In(hit, .04f, .13f, "亚拉巴马打奇尔沙治，四百五到八百米"); Console.WriteLine($"    亚拉巴马打奇尔沙治：{hit * 100:0.0}%（史料 7.3%）");
        foreach (var (a, t, gun, name) in new[] { ("va:c6=va_she*1", "vr:c6=vr_sko*1", "Xu54", "谢尔曼级 5 寸炮打快速级驱逐舰"), ("zb:c8=zb_ama*1", "zr:c8=zr_kri*1", "Xb8", "女将级 4.5 寸炮打克里瓦克级") }) { float a6 = Pct(At(a, t, 6000, 10, 10, .3f, 400, 16), gun), a10 = Pct(At(a, t, 10000, 10, 10, .3f, 400, 16), gun); /* 一门炮一场只有一百多发，三场的平均能差出三个百分点，所以打 16 场 */ In(a6, .04f, .25f, name + " 六公里"); Ok(a10 < a6, $"{name}：十公里 {a10:0.000} 不该比六公里 {a6:0.000} 准"); Console.WriteLine($"    {name}：六公里 {a6 * 100:0.0}%，十公里 {a10 * 100:0.0}%（没有可靠的实战数，只查在不在情理里）"); }
        // 32 磅长炮仰十度约两千五百米（rules_sail.md 5）；舰长多远开火和网页的 REACH 对得上：nap 1250，syw 1200，tyw 950，dis 700
        var db = SeaDb.Get; var b = SeaField.Make("gb:nap=b74*1,fr:nap=b74*1"); var ball = db.AmmoOf(db.Gun["sb32"].Shells[0]); float far = b.Sys.Shots.Range(ball, ball.V0, 10 / 57.3f); In(far, 2100, 2800, "32 磅长炮仰十度的射程");
        foreach (var (e, reach) in new[] { ("nap", 1250f), ("syw", 1200), ("tyw", 950), ("dis", 700) }) { float best = 0; foreach (var n in db.Navies) if (n.Era == e) { var q = SeaField.Make($"{n.Nat}:{e},{SeaField.Nat(e, 0)}:{e}"); foreach (var s in q.Ships) if (s.Fac == 0 && s.Gun.Armed) best = MathF.Max(best, MathF.Min(s.K.OpenFire, s.Gun.Far)); } In(best / reach, .6f, 1.35f, $"{e} 最远多远开火，和网页 REACH 的比"); }
    }
    static void Sweeps() => Sweep([]);
}
