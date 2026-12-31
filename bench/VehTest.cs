using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 车辆模块的测试：开车、穿深、单车对打、机枪打班、压人、上下车、斧子砍坦克、残骸、速度、串行并行一致。
// 用法：vehtest [只跑名字含这个字的项，逗号分开]；vehtest list 列出每种车的炮、穿深、装甲
public static partial class VehTest
{
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; }
    const string Desert = "阿拉曼"; const float OX = 450, OZ = 150;                          // 和 calib duel 同一块平地

    public readonly record struct Who(string Kind, int Fac, float X, float Z, float Dir, int Men = 0, Form Form = Form.Loose);
    public static Battle Mk(string map, uint seed, params Who[] w) => Mk(map, seed, false, w);
    public static Battle Mk(string map, uint seed, bool night, Who[] w)
    {
        var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600, Night = night }; int nf = Math.Max(2, w.Max(q => q.Fac) + 1); for (int f = 0; f < nf; f++) { var k = w.Where(q => q.Fac == f).Select(q => db.Kind[q.Kind]).FirstOrDefault() ?? db.Kind[w[0].Kind]; float a = f * C.TAU / nf; var F = new FactionSetup { Nation = k.Nat, Era = db.Nat[k.Nat].Eras.Last(), HomeX = -MathF.Sin(a) * 680, HomeZ = -MathF.Cos(a) * 680, HomeDir = a }; foreach (var q in w) if (q.Fac == f) F.Units.Add(new UnitSetup { Kind = q.Kind, Men = q.Men > 0 ? q.Men : db.Kind[q.Kind].Men, X = q.X, Z = q.Z, Dir = q.Dir, Form = q.Form }); s.Factions.Add(F); }
        var b = new Battle(s) { Serial = true }; foreach (var f in b.Fac) f.Cmd = null; return b;
    }
    static string Name(string veh) => GameDb.Get.Kind[Of(veh)].Label;
    static string Of(string veh) { foreach (var k in GameDb.Get.Kinds) if (k.Vh == veh && k.Cls == Cls.Veh && k.Men == 1) return k.Id; throw new KeyNotFoundException("没有兵种开这种车：" + veh); }
    static void Steps(Battle b, float sec, Action each = null, Func<bool> stop = null) { int n = (int)MathF.Round(sec * C.HZ); for (int i = 0; i < n && stop?.Invoke() != true; i++) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.FireOut && e.A >= 0 && (e.A >= b.L.D.Houses.Length || M0.Hyp(b.L.D.Houses[e.A].X - e.P.X, b.L.D.Houses[e.A].Z - e.P.Z) > 1)) Ok(false, $"灭火事件把 {e.A} 号当成了房屋"); each?.Invoke(); b.Events.Clear(); } }

    public static int Run(string[] a)
    {
        _bad = 0; if (a.Length > 2 && a[0] == "one") return One(a[1], a[2], a.Length > 3 ? float.Parse(a[3]) : 160, a.Length > 4 ? int.Parse(a[4]) : 1020, a.Length > 5 ? float.Parse(a[5]) : 60); if (a.Length > 0 && a[0] == "list") return List(a.Length > 1 ? a[1] : null); var all = new (string, Action)[] { ("drive", Drive), ("turn", Turns), ("ground", Ground), ("path", Paths_), ("pen", Pens), ("duel", Duels), ("mg", Mgs), ("cadence", Cadence), ("foes", Foes), ("msl", Birds), ("armor", Armor), ("night", Nights), ("hide", Hide), ("crush", Crush), ("crowd", Crowd), ("cargo", Cargo), ("mine", Mines), ("wreck", Wrecks), ("time", Times), ("same", Same) };
        var want = a.Length > 0 ? a[0].Split(',') : null; foreach (var (n, f) in all) if (want == null || want.Any(q => n.Contains(q))) { var sw = Stopwatch.StartNew(); Console.WriteLine($"{n}"); f(); Console.WriteLine($"  用时 {sw.Elapsed.TotalSeconds:f1} 秒"); } Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项失败"); return _bad == 0 ? 0 : 1;
    }

    static int List(string only)
    {
        var b = Mk(Desert, 1, new Who(GameDb.Get.Kinds.First(k => k.Cls == Cls.Veh).Id, 0, OX, OZ, 0)); var S = Vehicles.Of(b); foreach (var v in GameDb.Get.Veh.Values)
        {
            if (only != null && !v.Key.Contains(only)) continue; VehType T; try { T = VehType.Of(v.Key); } catch (Exception x) { Console.WriteLine($"{v.Key,-8} {x.Message}"); continue; } var ks = string.Join(' ', GameDb.Get.Kinds.Where(k => k.Vh == v.Key).Select(k => k.Id)); Console.WriteLine($"{v.Key,-8} {v.Name}  {v.Wt:0.#} 吨 {v.Len:0.0}×{v.Wid:0.0}×{v.Hgt:0.0}  路 {v.V:0.0} 野 {v.Vr:0.0} 米/秒 转 {v.Turn:0.00}  甲 {string.Join('/', v.Arm.Select(q => q.ToString("0")))}{(v.Ah != null ? "（破甲 " + string.Join('/', v.Ah.Select(q => q.ToString("0"))) + "）" : "")} 组 {T.S.Length} 载 {v.Cap} 敞 {T.Op:0.00}  [{ks}]");
            for (int i = 0; i < v.W.Length; i++) { var f = i < T.Fits.Length ? T.Fits[i] : null; if (f == null) { Console.WriteLine($"    {i} 没有物理数据"); continue; } string P(AmmoDef m) => m == null ? "" : $"{m.Key} V{m.V0:0} 穿 {S.Pen(m, 100):0}/{S.Pen(m, 500):0}/{S.Pen(m, 1000):0}/{S.Pen(m, 1500):0}"; Console.WriteLine($"    {i} {v.W[i].K} {v.W[i].G ?? v.W[i].M ?? v.W[i].Sd} 程 {v.W[i].R:0} 装 {v.W[i].C:0.0} 向 {v.W[i].A:0.0}±{v.W[i].H:0.0} 塔 {v.W[i].Tur}{(v.W[i].Tie ? " 同轴" : "")} | " + string.Join(" | ", Enum.GetValues<Rd>().Where(r => f[r] != null).Select(r => r + " " + P(f[r].Ammo))) + (f.Main == null ? "（没有弹药）" : "")); }
        }
        return 0;
    }

    // 看一场单挑的经过：vehtest one 甲 乙 [距离] [种子] [秒]
    static int One(string x, string y, float d, int seed, float sec)
    {
        var b = Mk(Desert, (uint)seed, new Who(x, 0, OX, OZ + d / 2, C.PI), new Who(y, 1, OX, OZ - d / 2, 0)); var U = b.Units; b.Cmd(U[0], Order.Attack(1, true, true)); var cnt = new Dictionary<string, int>(); Steps(b, sec, () =>
        {
            foreach (var e in b.Events) { string s = e.T switch { EvT.Msg => e.S, EvT.Gun => $"{U[e.A].Name} 开炮 {b.Ph.Ammo[e.C].Key}", EvT.Launch => $"{U[e.A].Name} 发射导弹", EvT.HullPen => $"{U[e.A].Name} 被打穿 部位 {e.C} 面 {e.G} 口径 {e.F:0}", EvT.HullHit => $"{U[e.A].Name} 挨了一下 部位 {e.C} 面 {e.G} 口径 {e.F:0}", EvT.HullDead => $"{U[e.A].Name} 完了 原因 {e.C}", EvT.Bail => $"{U[e.A].Name} 弃车 {e.B} 人", EvT.Fire => "起火", _ => null }; if (s != null) Console.WriteLine($"{b.T,6:0.00} {s}"); if (e.T == EvT.Shot) { string k = $"{e.A} {b.Ph.Ammo[e.C].Key}"; cnt[k] = cnt.GetValueOrDefault(k) + 1; } }
            if (b.Tick % 100 == 0) { string S(Unit u) { var r = u.Veh; if (r == null) return $"{u.N} 人 {u.State} 士气 {u.Morale:0}"; return $"{r.X:0},{r.Z:0} 速 {r.Sp:0.0} 人 {string.Join("", r.Cs)} 炮 {string.Join("", r.Wp.Select(w => w.Ko ? "x" : w.Tgt >= 0 ? "o" : "-"))} 转 {r.Tur[0]:0.00} 塔 {r.Ring} 履 {r.TrackL}{r.TrackR} 机 {r.Eng}{r.Trn} 镜 {r.Opt} 懵 {r.Stun:0.0} 士气 {u.Morale:0} 压 {u.Sup:0} {u.Order.T} {(r.Immobile ? "不能动 " + r.Halt : "")}"; } Console.WriteLine($"{b.T,6:0.00} | {S(U[0])} | {S(U[1])}"); }
        }, () => !U[0].Here || !U[1].Here); foreach (var q in cnt) Console.WriteLine($"  {q.Key} {q.Value} 发"); return 0;
    }

    // ---------- 开车 ----------
    static readonly string[] Few = ["mk5", "ft", "a7v", "lan", "p178", "tig", "t34", "she", "m5", "su76", "m113", "t62", "m60", "m1", "sal"];
    static IEnumerable<string> Have(IEnumerable<string> k) => k.Where(q => GameDb.Get.Veh.ContainsKey(q) && GameDb.Get.Kinds.Any(x => x.Vh == q && x.Cls == Cls.Veh && x.Men == 1));
    static void Drive()
    {
        foreach (string k in Have(Few))
        {
            var V = GameDb.Get.Veh[k]; var b = Mk(Desert, 3, new Who(Of(k), 0, OX, OZ - 100, 0), new Who(Of(k), 1, -500, 500, 0)); var u = b.Units[0]; var r = u.Veh; b.Cmd(u, Order.Move(OX, OZ + 60)); float top = 0, t60 = -1, dist = 0, acc = -1, way = 0; int n = 0; float want = 0; Steps(b, 200 / V.Vr + 15, () => { if (r.Way != null) { want += (b.L.At(r.X, r.Z) is 6 or 7 ? V.V : V.Vr) * u.K.Slow; n++; } top = MathF.Max(top, r.Sp); dist += M0.Hyp(r.X - r.Px, r.Z - r.Pz); if (acc < 0 && r.Sp > .8f * V.Vr) acc = b.T; if (t60 < 0 && u.Order.T == Ord.Hold) { t60 = b.T; way = dist; } });
            float cap = want / MathF.Max(1, n); float off = M0.Hyp(r.X - OX, r.Z - (OZ + 60)); Ok(t60 > 0 && off < 3 && (acc < 0 || top <= V.V + .05f) && t60 < 160 / (cap * .62f) + 12, $"{Name(k)} 160 米用 {t60:0.0} 秒，平均 {way / MathF.Max(.1f, t60):0.0}，最快 {top:0.0} 米/秒（表里野外 {V.Vr:0.0}），八成速度用 {acc:0.0} 秒，停在目标 {off:0.0} 米外，朝向差 {MathF.Abs(M0.Wrap(r.Dir)):0.00}");
        }
    }
    // 原地转、转弯圈
    static void Turns()
    {
        foreach (string k in Have(Few))
        {
            var V = GameDb.Get.Veh[k]; var b = Mk(Desert, 3, new Who(Of(k), 0, OX, OZ, 0), new Who(Of(k), 1, -500, 500, 0)); var u = b.Units[0]; var r = u.Veh; if (!V.Whl)
            {
                var o = Order.Of(Ord.Hold); o.HasDir = true; o.Dir = 3; b.Cmd(u, o); float t = -1; Steps(b, 60, () => { if (t < 0 && MathF.Abs(M0.Wrap(r.Dir - 3)) < .05f) t = b.T; }); float w = 3 / V.Turn; Ok(t > 0 && MathF.Abs(t / w - 1) < .1f && M0.Hyp(r.X - OX, r.Z - OZ) < .1f, $"{Name(k)} 原地转 172° 用 {t:0.0} 秒，表里 {w:0.0}");
            }
            else
            {
                // 去正侧面 60 米：量转 90° 走过的弧线
                b.Cmd(u, Order.Move(OX + 80, OZ)); float s = 0, z0 = -1; float fz = 0; Steps(b, 110 / V.Vr + 20, () => { fz = MathF.Max(fz, MathF.Abs(r.Z - OZ)); if (z0 < 0) { s += M0.Hyp(r.X - r.Px, r.Z - r.Pz); if (MathF.Abs(r.Dir) > 1.45f) z0 = s; } }); float rad = z0 / 1.45f; Ok(z0 > 0 && rad >= V.Len * .8f && rad < V.Len * 4 && M0.Hyp(r.X - OX - 80, r.Z - OZ) < 3, $"{Name(k)} 转弯半径约 {rad:0.0} 米（车长 {V.Len:0.0}），往外甩出 {fz:0.0} 米");
            }
        }
    }
    // 地面：林子、浅水、泥、坡、壕沟
    static void Ground()
    {
        string k = Have(["t34"]).First(); var V = GameDb.Get.Veh[k]; foreach (string m in new[] { "普罗霍罗夫卡", "巴斯托涅", "帕斯尚尔", "德浪河谷" })
        {
            Battle b; try { b = Mk(m, 5, new Who(Of(k), 0, 0, 0, 0), new Who(Of(k), 1, -500, 500, 0)); } catch (KeyNotFoundException) { continue; } var sum = new Dictionary<int, (float v, int n)>(); var r = b.Units[0].Veh; int stuck = 0, seen = 0; for (int i = 0; i < 12; i++) { var q = new Rand(9, i, 0, Use.Misc); float x = q.R(-500, 500), z = q.R(-500, 500); if (!b.Nav.Snap(NavC.Tank, ref x, ref z)) continue; b.Cmd(b.Units[0], Order.Move(x, z)); Steps(b, 55, () => { if (r.Way == null || r.Sp < .3f) return; int c = b.L.At(r.X, r.Z); sum.TryGetValue(c, out var o); sum[c] = (o.v + r.Sp, o.n + 1); if (r.StuckT > 0) seen++; }); if (r.StuckT > 0) stuck++; r.StuckT = 0; r.Immobile = false; }
            Console.WriteLine($"  {m}：{string.Join("  ", sum.OrderBy(p => p.Key).Where(p => p.Value.n > 40).Select(p => $"{Code[p.Key]} {p.Value.v / p.Value.n:0.0}"))} 米/秒（{Name(k)} 野外 {V.Vr:0.0}、路上 {V.V:0.0}），陷住、抛锚 {stuck} 回"); if (sum.TryGetValue(0, out var o0) && sum.TryGetValue(1, out var o1) && o1.n > 60) Ok(o1.v / o1.n < o0.v / o0.n * .75f, "林子里明显慢");
        }
    }
    static readonly string[] Code = ["平地", "林子", "灌木", "浅水", "深水", "沼泽", "路", "桥", "房子", "矮墙", "石头", "院子", "冰", "水田", "疏林", "工事"];
    // 在各种地图上随便走：到得了吗，有没有钻进房子、水里
    static void Paths_()
    {
        var db = GameDb.Get; string[] maps = ["普罗霍罗夫卡", "巴斯托涅", "帕斯尚尔", "斯大林格勒", "柏林", "卡西诺", "富尔达缺口", "德浪河谷"]; string[] ks = [.. Have(["tig", "t34", "p178", "lan", "mk5", "m113"])]; var names = maps.Where(m => { try { return Skirmish.Map(m).Path != null; } catch { return false; } }).ToArray(); int go = 0, ok = 0, bad = 0; var log = new string[names.Length]; Parallel.For(0, names.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, mi =>
        {
            var w = new List<Who>(); var q = new Rand(77, mi, 0, Use.Misc); for (int i = 0; i < 18; i++) w.Add(new Who(Of(ks[i % ks.Length]), i % 2, q.R(-520, 520), q.R(-520, 520), q.R(-3, 3))); var b = Mk(names[mi], 11, [.. w]); foreach (var u in b.Units) u.Will = false; var g = new Vector2[w.Count]; for (int i = 0; i < w.Count; i++) { float x = q.R(-520, 520), z = q.R(-520, 520); b.Nav.Snap(b.Units[i].Veh.Ty.Nav, ref x, ref z); g[i] = new(x, z); b.Cmd(b.Units[i], Order.Move(x, z)); } var reach = new bool[w.Count]; for (int i = 0; i < w.Count; i++) { var way = b.Units[i].Veh.Way; reach[i] = way != null && M0.Hyp(way[^1].X - g[i].X, way[^1].Y - g[i].Y) < 6; } int inb = 0, wet = 0; var say = new Dictionary<int, string>(); Steps(b, 900, () => { if (Environment.GetEnvironmentVariable("VEHDBG") != null) foreach (var u in b.Units) if (u.Veh.BlkN == 7 && u.Veh.BackT > 0 && !say.ContainsKey(1000 + u.Id)) { say[1000 + u.Id] = ""; var r = u.Veh; var sb = new System.Text.StringBuilder(); sb.Append($"{names[mi]} {r.Key} {b.T:0.0} 在 {r.X:0.0},{r.Z:0.0} 朝 {r.Dir:0.00} 路 {r.Wi}/{r.Way?.Count} {string.Join(" ", (r.Way ?? []).Skip(r.Wi).Take(5).Select(p => $"({p.X:0.0},{p.Y:0.0})"))}\n"); for (int j = 5; j >= -5; j--) { for (int i = -5; i <= 5; i++) { float c = b.Nav.Cost(r.Ty.Nav, r.X + i * 4, r.Z + j * 4); sb.Append(float.IsInfinity(c) ? "  ## " : $"{c,5:0.0}"); } sb.Append('\n'); } lock (names) Console.Write(sb); } foreach (var e in b.Events) if (e.T == EvT.Msg && e.S.Contains("过不去")) say[e.A] = $"{b.T:0}秒{e.S.Split(' ')[^1]}@{e.P.X:0},{e.P.Z:0}"; if (b.Tick % 20 == 0) foreach (var u in b.Units) { if (!u.Here) continue; int bx = b.L.InBox(u.X, u.Z); if (bx >= 0 && b.L.Boxes[bx].Lo < 1 && !b.L.Boxes[bx].Thin) inb++; if (b.L.Wet(u.X, u.Z)) wet++; } });
            int n = 0, dn = 0; var miss = new List<string>(); for (int i = 0; i < w.Count; i++) { var u = b.Units[i]; if (!u.Here || u.Veh.Immobile || u.Veh.StuckT > 0 || !reach[i]) continue; float d = M0.Hyp(u.X - g[i].X, u.Z - g[i].Y); n++; if (d < 8) dn++; else miss.Add($"{u.Veh.Key} 差 {d:0}{(u.Veh.Way == null ? " 停了" : " 还在走")}@{u.X:0},{u.Z:0} 目标 {g[i].X:0},{g[i].Y:0} {say.GetValueOrDefault(i)}"); } lock (names) { go += n; ok += dn; bad += inb + wet; } log[mi] = $"  {names[mi]}：{dn}/{n} 到了，钻进房子 {inb} 次、下水 {wet} 次 {string.Join("；", miss.Take(5))}";
        });
        foreach (var s in log) Console.WriteLine(s); Ok(ok >= go * .85f && bad == 0, $"一共 {ok}/{go} 辆到了目的地，违规 {bad}");
    }

    // ---------- 穿深 ----------
    // 正着打轧制均质装甲，100、500、1000 米，毫米。凭公开资料里常引的数字写的（二战各炮取 240 布氏硬度钢、五成穿透；冷战取厂家或试验公布值），没有联网核对
    static readonly (string gun, string name, float a, float b, float c)[] Pub = [("k36", "88 毫米 L/56 PzGr.39", 162, 150, 136), ("k42", "75 毫米 L/70 PzGr.39", 185, 168, 149), ("k40", "75 毫米 L/48 PzGr.39", 135, 123, 109), ("p17", "17 磅炮被帽穿甲弹", 174, 163, 150), ("m7", "76 毫米 M7 M62", 125, 116, 106), ("m3", "75 毫米 M3 M61", 88, 81, 73), ("f34", "76 毫米 Ф-34 БР-350", 92, 80, 69), ("s53", "85 毫米 БР-365", 139, 120, 105), ("d25", "122 毫米 БР-471", 190, 172, 152), ("k50", "50 毫米 L/60 PzGr.39", 88, 72, 58), ("m6", "37 毫米 M6 M51", 70, 60, 48), ("k45", "45 毫米 БР-240", 57, 46, 36)];
    // 谁打谁、打哪一面，三个距离上能打穿的比例应当在什么范围
    static readonly (string a, string b, int face, (float lo, float hi) x, (float lo, float hi) y, (float lo, float hi) z)[] Pair = [("tig", "t34", 0, (.9f, 1), (.9f, 1), (.9f, 1)), ("t34", "tig", 0, (0, .1f), (0, .05f), (0, .05f)), ("t34", "tig", 1, (.1f, .9f), (0, .7f), (0, .2f)), ("she", "tig", 0, (0, .15f), (0, .05f), (0, .05f)), ("she", "pan", 1, (.8f, 1), (.8f, 1), (.7f, 1)), ("pan", "she", 0, (.9f, 1), (.9f, 1), (.9f, 1)), ("fir", "tig", 0, (.9f, 1), (.9f, 1), (.8f, 1)), ("p4", "t34", 0, (.9f, 1), (.9f, 1), (.7f, 1)), ("m5", "p4", 0, (0, .15f), (0, .1f), (0, .05f)), ("m60", "t62", 0, (.8f, 1), (.7f, 1), (.4f, 1)), ("t62", "m60", 0, (.6f, 1), (.4f, 1), (.1f, .9f)), ("m1", "t72", 0, (.8f, 1), (.8f, 1), (.7f, 1)), ("t72", "m1", 0, (0, .2f), (0, .1f), (0, .05f))];
    static void Pens()
    {
        var b = Mk(Desert, 1, new Who(Of("tig"), 0, OX, OZ, 0)); var S = Vehicles.Of(b); int good = 0; foreach (var (g, n, x, y, z) in Pub) { var a = b.Ph.Gun(g)[Rd.Ap]; float p = S.Pen(a, 100), q = S.Pen(a, 500), r = S.Pen(a, 1000), e = MathF.Max(MathF.Abs(p / x - 1), MathF.Max(MathF.Abs(q / y - 1), MathF.Abs(r / z - 1))); if (e < .15f) good++; Console.WriteLine($"  {n,-22} 公开 {x:0}/{y:0}/{z:0}  算出 {p:0}/{q:0}/{r:0}  最多差 {e * 100:0}%{(e < .15f ? "" : "  超过 15%")}"); } Ok(good >= Pub.Length - 3, $"{good}/{Pub.Length} 种炮差在 15% 以内");
        var res = new string[Pair.Length]; var ok = new bool[Pair.Length]; Parallel.For(0, Pair.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { var (g, t, f, x, y, z) = Pair[i]; if (!Have([g, t]).Any()) return; var q = new float[3]; float[] D = [100, 500, 1000]; for (int k = 0; k < 3; k++) { var h = Volley(g, 0, Rd.Ap, t, D[k], f == 0 ? 0 : C.PI / 2, 12, 5); q[k] = h.hit > 0 ? (float)h.pen / h.hit : 0; } ok[i] = q[0] >= x.lo && q[0] <= x.hi && q[1] >= y.lo && q[1] <= y.hi && q[2] >= z.lo && q[2] <= z.hi; res[i] = $"{Name(g)} 打 {Name(t)} {(f == 0 ? "正面" : "侧面")}：100 米穿 {q[0] * 100:0}%  500 米 {q[1] * 100:0}%  1000 米 {q[2] * 100:0}%"; });
        for (int i = 0; i < res.Length; i++) if (res[i] != null) Ok(ok[i], res[i]);
    }
    // n 辆靶车排开，每辆挨一发瞄着车身当中的弹（散布 15 厘米）。返回打中几发、穿几发、当场毁了几辆、伤亡几个人
    static (int hit, int pen, int dead, int men, int fire, int imm) Volley(string gun, int wi, Rd rd, string tgt, float d, float bearing, int n, uint seed, int rounds = 1)
    {
        string k = Of(tgt); var w = new List<Who> { new(Of(gun), 0, OX - 130, OZ - 120, 0) }; for (int i = 0; i < n; i++) w.Add(new Who(k, 1, OX - 66 + i * 12, OZ + 380, C.PI + bearing)); var b = Mk(Desert, seed, [.. w]); foreach (var u in b.Units) u.Will = false; var A = b.Units[0].Veh.Ty.Fits[wi][rd].Ammo; int hit = 0, pen = 0; b.Step(); b.Events.Clear(); for (int q = 0; q < rounds; q++)
        {
            for (int i = 1; i <= n; i++) { var v = b.Units[i].Veh; if (v.Dead) continue; var r = b.Rng(i, Use.Aim, q); var p = new Vector3(v.X, 0, v.Z - d); p.Y = b.L.Y(p.X, p.Z) + 2.2f; var to = v.Pos + new Vector3(r.Gauss() * .15f, v.Hh + r.Gauss() * .15f, 0); for (int g = 0; g < 8 && !b.L.LosY(p.X, p.Z, p.Y, to.X, to.Z, to.Y); g++) p.Y += 3; if (!b.Phys.Aim(A, p, to, default, false, out var o, out _)) continue; b.Phys.Fire(new Shot { P = p, V = o, Ammo = (short)A.Id, Man = -1, Un = 0, Tgt = i, Fac = 0, SkipVeh = -1, SkipBox = -1 }); }
            Steps(b, d / 300 + 1.5f, () => { foreach (var e in b.Events) if (e.T is EvT.HullHit or EvT.HullPen && e.A > 0) { hit++; if (e.T == EvT.HullPen) pen++; } });
        }
        Steps(b, 12); int dead = 0, men = 0, fire = 0, imm = 0; for (int i = 1; i <= n; i++) { var v = b.Units[i].Veh; if (v.Dead) dead++; men += v.Cs.Count(c => c == 0); if (v.FirT >= 0 || v.Burning) fire++; if (v.Immobile && !v.Dead) imm++; } return (hit, pen, dead, men, fire, imm);
    }

    // ---------- 对打 ----------
    static void Duels()
    {
        // 一发打穿以后怎么样
        (string, string, float)[] one = [("tig", "t34", 0), ("t34", "p4", C.PI / 2), ("she", "p4", C.PI / 2), ("m68", "t62", 0)]; foreach (var (g, t, f) in one) { if (Have([g, t]).Count() < 2) continue; var h = Volley(g, 0, Rd.Ap, t, 400, f, 14, 9); Console.WriteLine($"  {Name(g)} 一发打 {Name(t)}：{h.hit} 中 {h.pen} 穿，12 秒后毁 {h.dead}、起火 {h.fire}、动不了 {h.imm}，乘员死 {(float)h.men / 14:0.0} 人每辆"); }
        // 面对面 400 米对射：同样的车两边胜率要接近，几炮打出结果
        (string, string)[] pr = [("p4", "t34"), ("tig", "t34"), ("she", "p4"), ("pan", "t85"), ("fir", "tig"), ("t26", "chi"), ("m60", "t62"), ("m1", "t72"), ("mk5", "a7v"), ("ft", "a7v")]; var o = new string[pr.Length]; Parallel.For(0, pr.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var (x, y) = pr[i]; if (Have([x, y]).Count() < 2) return; int wx = 0, wy = 0, dr = 0; float tm = 0, sh = 0; int N = 10; for (int s = 0; s < N; s++) { var b = Mk(Desert, (uint)(100 + s), new Who(Of(x), 0, OX, OZ - 200, 0), new Who(Of(y), 1, OX, OZ + 200, C.PI)); int n = 0; while (b.T < 150 && b.Units[0].Here && b.Units[1].Here) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Gun) n++; b.Events.Clear(); } if (!b.Units[1].Here && b.Units[0].Here) wx++; else if (!b.Units[0].Here && b.Units[1].Here) wy++; else dr++; tm += b.T; sh += n; } o[i] = $"  {Name(x)} 对 {Name(y)}（400 米）：{wx} 胜 {wy} 负 {dr} 平，平均 {tm / N:0} 秒，两边共 {sh / N:0.0} 炮";
        }); foreach (var s in o) if (s != null) Console.WriteLine(s);
    }

    // 前车挡住炮口时，每隔 0.4 秒才重试一次。让开后还要能开炮。
    static void Cadence()
    {
        var b = Mk(Desert, 17, new Who("xr_t85", 0, OX, OZ - 100, .3f), new Who("xr_t85", 0, OX, OZ - 84, 0), new Who("xd_rif", 1, OX, OZ + 90, C.PI));
        var u = b.Units[0]; var front = b.Units[1]; front.Will = b.Units[2].Will = false;
        var p = u.Veh.Wp[0]; int first = 0, last = 0, gap = int.MaxValue, tries = 0; float blocked = 0;
        Steps(b, 10, () =>
        {
            if (p.BlkT > blocked) { if (first == 0) first = b.Tick; else gap = Math.Min(gap, b.Tick - last); last = b.Tick; tries++; }
            blocked = p.BlkT;
        }, () => p.Up);
        bool held = p.Up && p.N == 0 && tries >= 6 && gap >= .4f * C.HZ && last - first >= 2 * C.HZ;
        b.Cmd(front, Order.Move(OX + 35, OZ - 84)); Steps(b, 20, stop: () => p.N > 0);
        Ok(held && p.N > 0, $"前车挡炮口，重试最短间隔 {gap * C.DT:0.00} 秒，{(last - first) * C.DT:0.00} 秒判为受阻，让开后开炮 {p.N} 次");

        // 只有一挺机枪的车，每一刻根据真正出膛的子弹核对武器和整车的开火时间。
        b = Mk(Desert, 17, new Who("xj_94", 0, OX, OZ - 100, 0), new Who("xu_rif", 1, OX, OZ + 90, C.PI));
        u = b.Units[0]; b.Units[1].Will = false; int shots = 0, idle = 0, bad = 0;
        Steps(b, 12, () =>
        {
            int n = u.Out.Shots.Count; shots += n; if (n == 0 && u.Veh.Wp[0].Left > 0) idle++;
            if ((u.ShotT == b.T) != (n > 0) || (u.Veh.ShotT[0] == b.T) != (n > 0)) bad++;
        });
        Ok(shots > 0 && idle > 0 && bad == 0, $"九四式机枪打出 {shots} 发，点射中有 {idle} 刻没出弹，开火时间记错 {bad} 刻");
        Burst("xj_94", 0); Burst("xd_222", 0); Burst("zr_72", 1);
    }

    // 每梭打完才重新挑人，同轴机枪换人不能替主炮换目标。让别的武器全程装填，按实际出膛数核对余弹。
    static void Burst(string kind, int index)
    {
        var b = Mk(Desert, 17, new Who(kind, 0, OX, OZ - 100, 0), new Who("ro_has", 1, OX, OZ + 100, C.PI, 120));
        var u = b.Units[0]; var e = b.Units[1]; e.Will = false; var wp = u.Veh.Wp; var p = wp[index];
        foreach (var w in wp) if (w != p) w.Tm = 60;
        int n = 0, shots = 0, last = -1, main = -1, change = 0, bad = 0, flags = 0; Vector3 aim = default;
        Steps(b, 30, () =>
        {
            shots += u.Out.Shots.Count;
            foreach (var shot in u.Out.Shots)
            {
                var a = b.Ph.Ammo[shot.Ammo];
                if (kind == "xd_222" ? shot.Sup != 0 : shot.Sup >= 0 || MathF.Abs(shot.Sup + a.Sup * (p.W.Rpm > 0 ? SquadBrain.MgPress * p.W.Per0 / p.W.Per : 1)) > 1e-4f) flags++;
            }
            if (p.N != n)
            {
                if (last >= 0 && b.M.Here(last) && p.Man != last) change++;
                last = p.Man; aim = p.V; n = p.N;
                if (last < e.O || last >= e.O + e.N0 || p.Tgt != e.Id) bad++;
            }
            if (p.Left > 0 && p.V != aim || shots + p.Left != n * p.W.Per) bad++;
            if (index == 0 || n == 0) return;
            if (wp[0].Tgt != e.Id || main >= 0 && b.M.Here(main) && wp[0].Man != main) bad++;
            main = wp[0].Man;
        });
        Ok(n >= 8 && change >= 4 && bad == 0 && flags == 0, $"{kind} 第 {index + 1} 件武器点射 {n} 梭，前一人仍在时换瞄 {change} 次，瞄准或余弹异常 {bad} 刻，重火力标记错误 {flags} 发");
    }

    // ---------- 机枪、榴弹打步兵 ----------
    static void Mgs()
    {
        string sq = GameDb.Get.Kinds.First(k => k.Modern && k.Cls == Cls.Inf && k.Gen == Gen.Ww2 && k.Men is > 7 and < 13).Id, line = GameDb.Get.Kinds.First(k => k.Nat == "fr" && k.Id == "fr_line").Id; (string v, string e, int men, float d)[] c = [("t34", sq, 0, 200), ("she", sq, 0, 300), ("m5", sq, 0, 100), ("m113", sq, 0, 250), ("mk5", sq, 0, 150), ("lan", sq, 0, 150), ("m1", sq, 0, 300), ("s222", sq, 0, 250), ("t34", line, 400, 200), ("mk5", line, 400, 150), ("m113", line, 400, 250)]; var o = new string[c.Length]; var bad = new bool[c.Length]; Parallel.For(0, c.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var (v, e, men, d) = c[i]; if (!Have([v]).Any()) return; float kill = 0, shell = 0, ball = 0, n0 = 0; for (int s = 0; s < 4; s++) { var b = Mk(Desert, (uint)(s + 40), new Who(Of(v), 0, OX, OZ, 0), new Who(e, 1, OX, OZ + d, C.PI, men, Form.Line)); n0 = b.Units[1].N0; Steps(b, 20, () => { foreach (var q in b.Events) if (q.A == 0) { if (q.T == EvT.Gun) shell++; else if (q.T == EvT.Shot) ball++; } }); kill += b.Units[1].N0 - b.Units[1].N; } bad[i] = kill < 1; o[i] = $"{Name(v)} 打 {GameDb.Get.Kind[e].Label} {n0:0} 人（站着不动，{d:0} 米，20 秒）：放倒 {kill / 4:0.0}，用 {shell / 4:0.0} 发炮弹、{ball / 4:0} 发枪弹";
        }); for (int i = 0; i < o.Length; i++) if (o[i] != null) Ok(!bad[i], o[i]);
    }

    // ---------- 各种年代的对手：下进攻命令，看它停在多远、放倒多少 ----------
    static void Foes()
    {
        var db = GameDb.Get; Kind K(Func<Kind, bool> f, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(f))] string s = null) => db.Kinds.FirstOrDefault(f) ?? throw new KeyNotFoundException("没有这样的兵种：" + s); (string n, string k, int men)[] foe = [("步兵方阵", K(k => !k.Modern && k.Cls == Cls.Inf).Id, 400), ("骑兵", K(k => !k.Modern && k.Cls == Cls.Cav && k.Big == BigK.No).Id, 120), ("象", K(k => k.Big == BigK.Elephant).Id, 0), ("战车", K(k => k.Big == BigK.Chariot).Id, 0), ("滑膛炮", K(k => !k.Modern && k.Cls == Cls.Art).Id, 0), ("机枪组", K(k => k.Modern && k.Mg).Id, 0), ("野炮", K(k => k.Modern && k.Cls == Cls.Art && !k.Mg && !k.Mo).Id, 0), ("步兵班", K(k => k.Modern && k.Cls == Cls.Inf && k.Gen == Gen.Ww2 && k.Men is > 7 and < 13).Id, 0), ("坦克", Of("t26"), 0)];
        string[] vs = [.. Have(["tig", "m1", "p178", "mk5", "m113", "su76"])]; var o = new string[vs.Length * foe.Length]; var ok = new bool[o.Length]; Parallel.For(0, o.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            string v = vs[i / foe.Length]; var (n, e, men) = foe[i % foe.Length];
            Battle Pair() => Mk(Desert, 17, new Who(Of(v), 0, OX, OZ - 300, 0), new Who(e, 1, OX, OZ + 200, C.PI, men, Form.Line));
            var b = Pair(); var u = b.Units[0]; var q = b.Units[1]; float d0 = -1, first = -1, ko = -1; int n0 = q.N0, sh = 0;
            bool accepted = b.Cmd(u, Order.Attack(1, false, false));
            Steps(b, 150, () => { sh += u.Out.Shots.Count; if (first < 0 && u.ShotT > 0) { first = b.T; d0 = M0.Hyp(u.X - q.X, u.Z - q.Z); } if (ko < 0 && u.Veh.Wp[0].Ko) ko = b.T; }, () => !q.Here || !u.Here);
            int lost = q.Veh != null ? q.Veh.Dead ? 1 : 0 : n0 - q.N;
            ok[i] = accepted && (first > 0 && (lost > 0 || q.Veh != null || ko is >= 0 and < 20) || q.Veh != null && !u.Here);
            o[i] = $"{Name(v)} 打{n}（{db.Kind[e].Label} {n0}）：{(first < 0 ? "没来得及开火，" : $"{first:0} 秒开火，相距 {d0:0} 米，")}{b.T:0} 秒放倒 {lost}，最后相距 {M0.Hyp(u.X - q.X, u.Z - q.Z):0} 米{(u.Here ? "" : "，自己先被打掉了")}{(ko >= 0 ? $"，{ko:0} 秒时主武器被打坏" : "")}，打出 {sh} 发";
            if (q.K.Modern && q.Cls == Cls.Art && !q.K.Mg)
            {
                // 野炮可以在炮手受伤前击毁车辆。对射时仍要开火，另用同一种子、同一距离的停火炮组核对杀伤。
                var test = Pair(); var car = test.Units[0]; var gun = test.Units[1];
                gun.Will = false;
                bool ordered = test.Cmd(car, Order.Attack(1, false, false));
                Steps(test, 150, stop: () => gun.N < n0 || !car.Here);
                ok[i] = accepted && first > 0 && (lost > 0 || u.Veh.Dead && q.ShotT > 0) &&
                    ordered && car.ShotT > 0 && gun.ShotT <= 0 && gun.N < n0;
                o[i] += $"。对照组野炮停火，第 {test.T:f1} 秒炮手损失 {n0 - gun.N} 人";
            }
        }); for (int i = 0; i < o.Length; i++) Ok(ok[i], o[i]);
    }
    // 找两块互相看得见、相距 d 米的平地
    static (float x0, float z0, float x1, float z1) Open(string map, float d, int seed, float h = 1.5f) { var b = Mk(map, 1, new Who(Of("t34"), 0, 0, 0, 0)); for (int i = 0; ; i++) { var q = new Rand(91, i, seed, Use.Misc); float x = q.R(-520, 520), z = q.R(-520, 520), a = q.R(-3.1f, 3.1f), x1 = x + MathF.Sin(a) * d, z1 = z + MathF.Cos(a) * d; if (MathF.Abs(x1) > 540 || MathF.Abs(z1) > 540 || b.L.At(x, z) is not (0 or 6) || b.L.At(x1, z1) is not (0 or 6) || !b.L.LosY(x, z, b.L.Y(x, z) + h, x1, z1, b.L.Y(x1, z1) + h * .7f)) continue; return (x, z, x1, z1); } }
    // 车载导弹：打 900 米外的坦克，几发命中
    static void Birds()
    {
        foreach (var (v, t) in new[] { ("bmp1", "m60"), ("bmp2", "m60"), ("m2b", "t72") }) { if (Have([v, t]).Count() < 2) continue; if (!VehType.Of(v).Fits.Any(f => f.Msl != null)) { Console.WriteLine($"  {Name(v)} 没有导弹"); continue; } int go = 0, hit = 0, pen = 0, dead = 0; for (int s = 0; s < 8; s++) { var g = Open(Desert, 880, s); float a = MathF.Atan2(g.x1 - g.x0, g.z1 - g.z0); var b = Mk(Desert, (uint)(70 + s), new Who(Of(v), 0, g.x0, g.z0, a), new Who(Of(t), 1, g.x1, g.z1, a + C.PI)); b.Units[1].Will = false; Steps(b, 60, () => { foreach (var e in b.Events) { if (e.T == EvT.Launch) go++; else if (e.T is EvT.HullHit or EvT.HullPen && e.A == 1 && e.F > 50) { hit++; if (e.T == EvT.HullPen) pen++; } } }, () => b.Units[1].Veh.Dead); if (b.Units[1].Veh.Dead) dead++; } Ok(go > 0 && hit > 0, $"{Name(v)} 的导弹打 880 米外停着的 {Name(t)}（8 场各一分钟）：发射 {go}，打中 {hit}，穿 {pen}，毁 {dead}"); }
    }
    // 夜里：有夜视仪的冷战坦克和没有的二战坦克
    static void Nights()
    {
        foreach (var (v, t, d) in new[] { ("m1", "t72", 500f), ("tig", "t34", 400f), ("tig", "t34", 150f) }) for (int n = 0; n < 2; n++) { int w = 0, fire = 0; float t0 = 0; for (int s = 0; s < 8; s++) { var b = Mk(Desert, (uint)(90 + s), n == 1, [new Who(Of(v), 0, OX, OZ - d / 2, 0), new Who(Of(t), 1, OX, OZ + d / 2, C.PI)]); float f = -1; Steps(b, 90, () => { if (f < 0) foreach (var e in b.Events) if (e.T == EvT.Gun) f = b.T; }, () => !b.Units[0].Here || !b.Units[1].Here); if (f > 0) { fire++; t0 += f; } if (!b.Units[1].Here && b.Units[0].Here) w++; } Console.WriteLine($"  {(n == 1 ? "夜里" : "白天")} {d:0} 米 {Name(v)} 对 {Name(t)}：8 场里 {fire} 场开了炮{(fire > 0 ? $"，平均 {t0 / fire:0.0} 秒打第一炮" : "")}，赢 {w}"); }
    }
    // 起伏的地上进攻：停下来开炮的时候，车身有没有藏在坡后头
    static void Hide()
    {
        int all = 0, down = 0, shot = 0; foreach (string m in new[] { "普罗霍罗夫卡", "德浪河谷", "富尔达缺口" }) for (int s = 0; s < 8; s++) { var q = new Rand(55, s, 0, Use.Misc); float x = q.R(-300, 300), z = q.R(-300, 300), a = q.R(-3, 3); float x1 = x + MathF.Sin(a) * 500, z1 = z + MathF.Cos(a) * 500; if (MathF.Abs(x1) > 560 || MathF.Abs(z1) > 560) continue; var b = Mk(m, (uint)s, new Who(Of("t34"), 0, x1, z1, a + C.PI), new Who(Of("tig"), 1, x, z, a)); var u = b.Units[0]; var e = b.Units[1]; e.Will = false; b.Cmd(u, Order.Attack(1, false, false)); int g = 0; Steps(b, 150, () => { foreach (var v in b.Events) if (v.T == EvT.Gun && v.A == 0) g++; }, () => e.Veh.Dead); all++; if (g > 0) shot++; float ey = b.L.Y(e.X, e.Z) + 1.3f, y = b.L.Y(u.X, u.Z); if (g > 0 && !b.L.LosY(u.X, u.Z, y + .75f, e.X, e.Z, ey) && b.L.LosY(u.X, u.Z, y + u.Veh.Ty.Top - .25f, e.X, e.Z, ey)) down++; }
        Ok(shot > all * .7f, $"起伏地上进攻 {all} 回：{shot} 回开了炮，其中 {down} 回是露着炮塔、藏着车身打的");
    }

    // ---------- 压人 ----------
    // 固定 25 列、12 排。只让碰撞模块推人，不让阵列指挥把靶阵展开或围车。
    sealed class Block(Battle b, Unit u) : Brain(b, u)
    {
        public override bool Cmd(in Order o) => false;
        public override void Think() { }
        public override void Deploy()
        {
            for (int j = 0; j < U.N0; j++)
            {
                int i = U.O + j; U.Spot(j % 25 - 12, -(j / 25) * 1.2f, out float x, out float z);
                B.M.X[i] = B.M.Px[i] = x; B.M.Z[i] = B.M.Pz[i] = z; B.M.Y[i] = B.M.Py[i] = B.L.Y(x, z);
            }
        }
    }
    static void Crush()
    {
        foreach (string v in Have(["mk5", "t34", "tig", "m1", "p178", "lan"])) { var b = Mk(Desert, 8, new Who(Of(v), 0, OX, OZ - 60, 0), new Who("fr_line", 1, OX, OZ, C.PI, 300, Form.Line)); var e0 = b.Units[1]; e0.Brain = new Block(b, e0); e0.Brain.Deploy(); var u = b.Units[0]; u.Will = false; b.Cmd(u, Order.Move(OX, OZ + 60)); int tr = 0; float min = 99, t = -1; Steps(b, 180, () => { foreach (var e in b.Events) if (e.T == EvT.Fall && (Cause)e.C == Cause.Trample) tr++; if (u.Order.T == Ord.Move && MathF.Abs(u.Z - OZ) < 8) min = MathF.Min(min, u.Veh.Sp); if (t < 0 && u.Order.T == Ord.Hold) t = b.T; if (Environment.GetEnvironmentVariable("VEHDBG") == v && b.Tick % 100 == 0) Console.WriteLine($"{b.T:0} {u.X:0.0},{u.Z:0.0} 朝 {u.Dir:0.00} 速 {u.Veh.Sp:0.00} 路 {u.Veh.Wi}/{u.Veh.Way?.Count} 挡 {u.Veh.BlkN} {u.Veh.BackT:0.0} 倒 {u.Veh.Rev} 敌 {b.Units[1].N} 陷 {u.Veh.StuckT:0} {string.Join(",", b.Events.Where(e => e.T == EvT.Msg).Select(e => e.S))}"); }); Ok((tr > 0 || u.Veh.Ty.V.Vr < 2.2f) && M0.Hyp(u.X - OX, u.Z - OZ - 60) < 4, $"{Name(v)} 从 300 人的方阵（25 列、12 排）里穿过去：压倒 {tr}，人堆里最慢 {min:0.0} 米/秒，{t:0} 秒走完 120 米"); }
        // 铁丝网、栏杆、墙、树
        foreach (string m in new[] { "帕斯尚尔", "维莱博卡日", "巴斯托涅" }) { var b = Mk(m, 8, new Who(Of("tig"), 0, 0, 0, 0)); var u = b.Units[0]; u.Will = false; int wire = 0, wall = 0, tree = 0; float dist = 0; for (int i = 0; i < 6; i++) { var q = new Rand(4, i, 0, Use.Misc); float x = q.R(-400, 400), z = q.R(-400, 400); b.Nav.Snap(NavC.TankBig, ref x, ref z); b.Cmd(u, Order.Move(x, z)); u.Veh.StuckT = 0; Steps(b, 120, () => { dist += M0.Hyp(u.Veh.X - u.Veh.Px, u.Veh.Z - u.Veh.Pz); foreach (var e in b.Events) { if (e.T == EvT.WireCut) wire++; else if (e.T is EvT.WallHit or EvT.FortWall or EvT.WallCut or EvT.PanelFall) wall++; else if (e.T == EvT.TreeFall) tree++; } }); } Console.WriteLine($"  “虎”在{m}走了 {dist:0} 米：压断铁丝网 {wire} 处、撞墙 {wall} 块、推倒树 {tree} 棵"); }
    }

    // ---------- 一群人拿刀斧围着车 ----------
    static void Crowd()
    {
        var db = GameDb.Get; string foe = db.Kinds.First(k => !k.Modern && k.Cls == Cls.Inf && k.Id == (db.Kind.ContainsKey("ro_leg") ? "ro_leg" : k.Id)).Id; foreach (string v in Have(["tig", "mk5", "p178", "lan", "su76", "s251", "m113", "gaz"])) foreach (bool fight in new[] { false, true })
            {
                var o = new List<string>(); int dead = 0; float tm = 0, lost = 0; for (int s = 0; s < 4; s++)
                {
                    var b = Mk(Desert, (uint)(20 + s), new Who(Of(v), 0, OX, OZ, 0), new Who(foe, 1, OX, OZ + 30, C.PI, 60)); var u = b.Units[0]; var r = u.Veh; u.Will = fight; r.Immobile = true; var e = b.Units[1]; int per = r.Ty.V.Len > 5.5f ? 16 : 12; var alive = new List<int>(); for (int k = 0; k < 180 * 20 && !r.Dead; k++)
                    {
                        // 摆十几个人贴着车，每人一秒多砍一下；倒了就换后头的上
                        alive.Clear(); for (int i = e.O; i < e.O + e.N0; i++) if (b.M.Alive[i] == 1) alive.Add(i); for (int q = 0; q < alive.Count; q++) { int i = alive[q]; bool at = q < per; float a = q * C.TAU / per, x = MathF.Sin(a) * (at ? 1 : 2.4f + q / per), z = MathF.Cos(a) * (at ? 1 : 2.4f + q / per), l = 1 / MathF.Max(MathF.Abs(x) / (r.Hw + .55f), MathF.Abs(z) / (r.Hl + .55f)); if (!at) l = r.Hl * .6f + .8f; b.M.X[i] = r.X + x * l; b.M.Z[i] = r.Z + z * l; b.M.Dir[i] = a + C.PI; if (at && (b.Tick + i * 7) % 26 == 0 && b.M.Mel[i] >= 0) b.Phys.Strike(new Blow { Man = i, Foe = -1, FoeUnit = 0, Mel = b.M.Mel[i], Skill = 1, VClose = 1 }); } b.Step(); b.Events.Clear();
                    }
                    if (r.Dead) { dead++; tm += b.T; } lost += e.N0 - e.N;
                }
                Console.WriteLine($"  {Name(v)}（敞 {VehType.Of(v).Op:0.00}）停着被 60 个{db.Kind[foe].Label}围着砍 3 分钟{(fight ? "，车上开枪" : "，车上不开枪")}：{dead}/4 辆被拿下{(dead > 0 ? $"，平均 {tm / dead:0} 秒" : "")}，步兵倒下 {lost / 4:0}");
            }
    }

    // ---------- 上下车 ----------
    static void Cargo()
    {
        var db = GameDb.Get; foreach (string v in Have(["m113", "b60", "bmp1", "war", "m1126", "strdv", "zbl08", "b82a"]))
            {
                string car = Of(v); string sq = db.Kinds.First(k => k.Cls == Cls.Inf && k.Modern && k.Nat == db.Kind[car].Nat && k.Men <= db.Veh[v].Cap + 2 && k.Men > 4 && k.Gen == db.Kind[car].Gen).Id; var b = Mk(Desert, 6, new Who(car, 0, OX, OZ, 0), new Who(sq, 0, OX + 9, OZ - 12, 0), new Who(Of("t34"), 1, -500, 500, 0)); var S = Vehicles.Of(b); var c = b.Units[0]; var u = b.Units[1];
                var real = c.Veh;
                if (v is "m1126" or "strdv") Ok(real.Ty.V.Whl && real.Ty.S.Length == 2 && real.Ty.V.Cap == 9 && u.N == 9, $"{v} 八轮输送车编制 2 + 9");
                if (v is "m1126" or "strdv" or "zbl08") Ok(real.Ty.Doors.Length == 1 && real.Ty.Doors[0].z < -real.Ty.V.Len / 2, $"{v} 后门上下车");
                if (v == "b82a") Ok(real.Ty.Doors.Length == 2, $"{v} 两侧上下车");
                c.Veh = new VehRec { Key = v };
                Ok(S.Room(c) == 0 && !S.Fits(u, c), $"{v} 只有外观的车辆不能接人");
                c.Veh = real;
                int room = S.Room(c); var o = Order.Of(Ord.Load); o.V = o.Target = 0; bool ok = b.Cmd(u, o); float t1 = -1; Steps(b, 60, () => { if (t1 < 0 && u.RideIn == 0) t1 = b.T; }); int left = S.Room(c); b.Cmd(c, Order.Move(OX, OZ + 150)); Steps(b, 60); float dd = M0.Hyp(u.X - c.X, u.Z - c.Z); bool riding = u.RideIn == 0 && M0.Hyp(c.X - OX, c.Z - OZ - 150) < 5; float t0 = b.T, t2 = -1; b.Cmd(c, Order.Of(Ord.Unload));
                // 各人刚下车时量一次；再过几秒小队已经散开寻找掩体。
                var off = new bool[u.N0]; int here = 0; float far = 0;
                Steps(b, 30, () =>
                {
                    if (t2 < 0 && (c.Riders == null || c.Riders.Count == 0)) t2 = b.T - t0;
                    for (int i = u.O; i < u.O + u.N0; i++) if (!off[i - u.O] && b.M.Here(i)) { off[i - u.O] = true; far = MathF.Max(far, M0.Hyp(b.M.X[i] - c.X, b.M.Z[i] - c.Z)); }
                });
                for (int i = u.O; i < u.O + u.N0; i++) if (b.M.Here(i) && off[i - u.O]) here++;
                Ok(ok && t1 > 0 && room == db.Veh[v].Cap && left == Math.Max(0, room - u.N) && riding && dd < .1f && t2 > 0 && u.RideIn < 0 && c.Riders is not { Count: > 0 } && here == u.N0 && far < 12, $"{Name(v)} 载 {db.Kind[sq].Label} {u.N} 人：上车 {t1:0.0} 秒，还剩 {left} 座，跟着车走 150 米，下车 {t2:0.0} 秒，{here} 人下车时距车不超过 {far:0.0} 米");
            }
        // 车里坐满人的时候被打穿
        foreach (var (g, rd, wi) in new[] { ("t62", Rd.Ht, 0), ("m60", Rd.Ap, 0), ("m113", Rd.Ap, 0) })
        {
            int kill = 0, pen = 0, dead = 0, n = 0; for (int s = 0; s < 16; s++) { string sq = db.Kinds.First(k => k.Cls == Cls.Inf && k.Modern && k.Nat == db.Kind[Of("m113")].Nat && k.Men <= 11 && k.Men > 6 && k.Gen == db.Kind[Of("m113")].Gen).Id; var b = Mk(Desert, (uint)(60 + s), new Who(Of("m113"), 1, OX, OZ, C.PI / 2), new Who(sq, 1, OX - 9, OZ, 0), new Who(Of(g), 0, OX - 130, OZ - 260, 0)); foreach (var q in b.Units) q.Will = false; b.Fac[1].Human = true; var car = b.Units[1]; var rid = b.Units[2]; Vehicles.Of(b).Seat(rid, car); Steps(b, 25); if (rid.RideIn < 0) continue; n++; var v = car.Veh; var A = b.Units[0].Veh.Ty.Fits[wi][rd].Ammo; var p = new Vector3(OX, 0, OZ - 250); p.Y = b.L.Y(p.X, p.Z) + 2.2f; b.Phys.Aim(A, p, v.Pos + new Vector3(0, v.Hh, 0), default, false, out var o, out _); b.Phys.Fire(new Shot { P = p, V = o, Ammo = (short)A.Id, Man = -1, Un = 0, Tgt = 1, Fac = 0, SkipVeh = -1, SkipBox = -1 }); int n0 = rid.N; Steps(b, 2, () => { foreach (var e in b.Events) if (e.T == EvT.HullPen) pen++; }); kill += n0 - rid.N; if (v.Dead) dead++; }
            Console.WriteLine($"  {Name(g)}的{rd}打满载的 M113 侧面：{n} 发 {pen} 穿，车里的班平均死 {(float)kill / Math.Max(1, n):0.0} 人，2 秒内车毁 {dead}");
        }
    }

    // ---------- 地雷、手榴弹、炸药包 ----------
    static void Mines()
    {
        foreach (string v in Have(["t34", "tig", "mk5", "p178", "m113", "m60"])) foreach (var (nm, w, f, at) in new[] { ("手榴弹滚到履带边", .07f, 250f, 1), ("集束手榴弹贴着侧面", 1.2f, 60f, 1), ("4 公斤炸药包塞在车底", 4f, 20f, 0), ("6 公斤反坦克雷压在履带下", 6f, 20f, 2), ("4 公斤炸药包放在车尾", 4f, 20f, 3) })
            {
                const int N = 14; int tr = 0, imm = 0, dead = 0, men = 0; var l = new List<Who>(); for (int i = 0; i < N; i++) l.Add(new Who(Of(v), 1, OX - 90 + i * 13, OZ, 0)); l.Add(new Who(Of(v), 0, -400, -400, 0)); var b = Mk(Desert, 31, [.. l]); foreach (var u in b.Units) u.Will = false; Steps(b, 1); var S = Vehicles.Of(b); for (int i = 0; i < N; i++) { var r = b.Units[i + 1].Veh; var p = at switch { 0 => new Vector3(0, .1f, 0), 1 => new(r.Hw + .15f, .3f, .4f), 2 => new(r.Hw * .8f, .02f, r.Hl * .5f), _ => new Vector3(0, .9f, -r.Hl - .1f) }; var q = b.Rng(i, Use.Blast); S.Blast(r.World(p), w, f, 0, 0, ref q); } Steps(b, 12); for (int i = 0; i < N; i++) { var r = b.Units[i + 1].Veh; if (r.TrackL > 1 || r.TrackR > 1) tr++; if (r.Immobile) imm++; if (r.Dead) dead++; men += r.Cs.Count(c => c == 0); } Console.WriteLine($"  {Name(v)} {nm}：断履带 {tr * 100 / N}%，动不了 {imm * 100 / N}%，毁 {dead * 100 / N}%，乘员死 {(float)men / N:0.0}");
            }
    }

    // ---------- 残骸、弃车的人 ----------
    static void Wrecks()
    {
        WreckFromAir();
        WreckLifetime();
        WreckCount();
        var l = new List<Who>(); for (int i = 0; i < 16; i++) l.Add(new Who(Of("t34"), 1, OX - 100 + i * 14, OZ, 0)); l.Add(new Who(Of("tig"), 0, OX, OZ - 400, 0)); l.Add(new Who("fr_line", 0, OX, OZ - 60, 0, 40)); var b = Mk(Desert, 12, [.. l]); var S = Vehicles.Of(b); int hull = 0, bail = 0, cook = 0, boom = 0; var T = b.Units.Where(u => u.Veh != null && u.Fac == 1).ToArray(); var U = b.Units[0]; var A = U.Veh.Ty.Fits[0][Rd.Ap].Ammo; int wr0 = b.Cover.N; for (int q = 0; q < 12; q++) { for (int i = 0; i < 16; i++) { var v = T[i].Veh; if (v.Dead) continue; var p = new Vector3(v.X, 0, v.Z - 200); p.Y = b.L.Y(p.X, p.Z) + 2.5f; if (b.Phys.Aim(A, p, v.Pos + new Vector3(0, v.Hh, 0), default, false, out var o, out _)) b.Phys.Fire(new Shot { P = p, V = o, Ammo = (short)A.Id, Man = -1, Un = 0, Tgt = T[i].Id, Fac = 0, SkipVeh = -1, SkipBox = -1 }); } Steps(b, 5, () => { foreach (var e in b.Events) { if (e.T == EvT.HullDead) hull++; else if (e.T == EvT.Bail) bail += e.B; else if (e.T == EvT.Cookoff) cook++; else if (e.T == EvT.Boom && e.A < 0) boom++; } }); }
        int burn = b.Units.Count(u => u.Veh?.Burning == true), toss = b.Units.Count(u => u.Veh?.TossT >= 0); Steps(b, 60, () => { foreach (var e in b.Events) if (e.T == EvT.Cookoff) cook++; }); int run = S.Bail.Count(o => o.St == 1), down = S.Bail.Count(o => o.St > 1); float back = S.Bail.Where(o => o.St is 0 or 1).Select(o => M0.Hyp(o.X - OX, o.Z - OZ)).DefaultIfEmpty().Average(); var why = T.GroupBy(u => u.Veh.Why).OrderBy(g => g.Key).Select(g => $"{(g.Key switch { 0 => "活着", 1 => "车组全没", 2 => "烧毁", 3 => "殉爆", _ => "弃车" })} {g.Count()}");
        Ok(hull == T.Count(u => u.Veh.Dead) && hull >= 14 && T.All(u => !u.Veh.Dead || u.State == UState.Gone && u.N == 0 && u.Veh.WreckId >= 0) && b.Cover.N > wr0, $"16 辆 Т-34 挨到毁：{hull} 辆毁（{string.Join("，", why)}），烧着 {burn}，炮塔掀飞 {toss}，殉爆 {cook} 次"); Ok(bail > 0 && S.Bail.Count == bail, $"弃车 {bail} 人：跑到地方蹲下 {run}，被打死 {down}，平均跑出去 {back:0} 米"); Steps(b, 200); Ok(!b.Units.Any(u => u.Veh?.Burning == true), "火都烧完了");
    }

    // ---------- 速度、一致 ----------
    static Battle Mass(string map, uint seed, int per, bool serial) { string[] x = [.. Have(["tig", "p4", "pan", "s222"])], y = [.. Have(["t34", "t85", "kv1", "ba10"])]; var w = new List<Who>(); for (int i = 0; i < per; i++) { w.Add(new Who(Of(x[i % x.Length]), 0, -210 + i % 15 * 30, -230 - i / 15 * 30, 0)); w.Add(new Who(Of(y[i % y.Length]), 1, -210 + i % 15 * 30, 230 + i / 15 * 30, C.PI)); } var b = Mk(map, seed, [.. w]); b.Serial = serial; for (int i = 0; i < b.Units.Count; i++) if (i % 2 == 1) b.Cmd(b.Units[i], Order.Move(b.Units[i].X, -60)); else if (i % 4 == 0) b.Cmd(b.Units[i], Order.Move(b.Units[i].X, -120)); return b; }
    static void Times()
    {
        foreach (string m in new[] { "普罗霍罗夫卡", "巴斯托涅" }) { var b = Mass(m, 3, 30, true); Steps(b, 5); var sw = Stopwatch.StartNew(); int n = 0; double max = 0; long g0 = GC.GetAllocatedBytesForCurrentThread(); double prev = 0; while (n < 1200) { b.Step(); b.Events.Clear(); n++; double t = sw.Elapsed.TotalMilliseconds; if (t - prev > max) max = t - prev; prev = t; } double ms = sw.Elapsed.TotalMilliseconds / n; Ok(ms < 1.5, $"{m} 60 辆车对打，单线程整个模拟每刻 {ms:0.00} 毫秒（最慢一刻 {max:0.0}），每刻分配 {(GC.GetAllocatedBytesForCurrentThread() - g0) / n / 1024.0:0.0} KB，剩 {b.Units.Count(u => u.Here)} 辆"); }
    }
    static ulong Sum(Battle b) { ulong h = 14695981039346656037; void A(float f) { h = (h ^ BitConverter.SingleToUInt32Bits(f)) * 1099511628211; } foreach (var u in b.Units) { A(u.X); A(u.Z); A(u.N); A(u.Morale); if (u.Veh is { } v) { A(v.Dir); A(v.Y); A(v.Pitch); foreach (var q in v.Tur) A(q); A(v.Alive_); A(v.Stun); A(v.Eng); A(v.TrackL); A(v.TrackR); A(v.Pen); } } foreach (var o in Vehicles.Of(b).Bail) { A(o.X); A(o.Z); A(o.St); } A(b.Phys.Live.Count); return h; }
    static void Same()
    {
        foreach (string m in new[] { "普罗霍罗夫卡", "斯大林格勒" }) { var a = Mass(m, 5, 24, true); var b = Mass(m, 5, 24, false); int bad = -1; for (int i = 0; i < 1500 && bad < 0; i++) { a.Step(); b.Step(); a.Events.Clear(); b.Events.Clear(); if (i % 20 == 0 && Sum(a) != Sum(b)) bad = i; } Ok(bad < 0, $"{m} 48 辆车打 75 秒：单线程和多线程{(bad < 0 ? "逐位相同" : $"在第 {bad} 刻开始不一样")}（剩 {a.Units.Count(u => u.Here)} 辆）"); }
    }
}
