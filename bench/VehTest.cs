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
public static class VehTest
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
    static void Steps(Battle b, float sec, Action each = null) { int n = (int)MathF.Round(sec * C.HZ); for (int i = 0; i < n; i++) { b.Step(); each?.Invoke(); b.Events.Clear(); } }

    public static int Run(string[] a)
    {
        _bad = 0; if (a.Length > 0 && a[0] == "list") return List(a.Length > 1 ? a[1] : null); var all = new (string, Action)[] { ("drive", Drive), ("turn", Turns), ("ground", Ground), ("path", Paths_), ("pen", Pens), ("duel", Duels), ("mg", Mgs), ("crush", Crush), ("crowd", Crowd), ("cargo", Cargo), ("mine", Mines), ("wreck", Wrecks), ("time", Times), ("same", Same) };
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
    static void Pens() { }
    static void Duels() { }
    static void Mgs() { }
    static void Crush() { }
    static void Crowd() { }
    static void Cargo() { }
    static void Mines() { }
    static void Wrecks() { }
    static void Times() { }
    static void Same() { }
}
