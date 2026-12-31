using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 穿甲、跳弹、等密度弹道：reuse.md 9.2 的 2、6，9.3 的 8–11。用真数据里的弹
public static partial class SeaHarmTest
{
    static void Pen()
    {
        var db = SeaDb.Get; if (!db.Real) { Console.WriteLine("    没有真数据，跳过"); return; } if (db.AmmoBy["Wu16_ap"].P0 <= 0) { Console.WriteLine("    弹药表里还没有公布的穿深（P0），跳过：等资料组的弹药表并进来再查"); return; }
        // 9.2 之 2：同一发弹，密度不随高度变，45 度只到 30.3 公里
        var a = db.AmmoBy["Wu16_ap"]; { Vector3 p = default, v = new(0, MathF.Sin(C.PI / 4) * a.V0, MathF.Cos(C.PI / 4) * a.V0); float k = Drag.Kb(a); do Drag.Step(ref p, ref v, a.Shape, k, default, 0, .02f, 1, 1); while (p.Y > 0); var t = SeaArc.Of(a, a.V0); Console.WriteLine($"    {a.Name} 45 度：等密度 {p.Z:0} 米，真空气 {t.Reach(C.PI / 4):0} 米，最远 {t.Max:0} 米"); Pct(p.Z, 30300, 4, "等密度 45 度"); Ok(t.Reach(C.PI / 4) > p.Z * 1.2f, "空气随高度变稀没起作用"); }
        // rules_ww.md 13 的 C：15 寸 42 倍径炮（871 千克、749 米每秒）10 公里飞 15.3 秒，落角 7.2 度
        { var q = db.Ammo.FirstOrDefault(x => x.Kind != Contact2.Ball && x.M is > 860 and < 885 && MathF.Abs(x.V0 - 749) < 6 && x.Dc > .37f); if (q == null) Ok(false, "弹药表里没有英国 15 寸 42 倍径炮的弹"); else { var s = SeaArc.Of(q, q.V0); float u = s.Find(10000); Console.WriteLine($"    {q.Name} 10 公里：飞 {s.Time(u):0.0} 秒，落速 {s.Speed(u):0}，落角 {s.Fall(u) * 57.29578f:0.0} 度，最远 {s.Max:0} 米"); Pct(s.Time(u), 15.3f, 4, "15 寸 42 倍径 10 公里飞多久"); Pct(s.Fall(u) * 57.29578f, 7.2f, 8, "15 寸 42 倍径 10 公里落角"); } }
        // 9.3 之 8：406 毫米穿甲弹在八个距离上打参考钢板
        float[] D = [4572, 9144, 13716, 18288, 22860, 27432, 32004, 36576], side = [747, 664, 585, 509, 441, 380, 329, 280], deck = [17, 43, 71, 99, 131, 169, 215, 286]; var tb = SeaArc.Of(a, a.V0); for (int i = 0; i < 8; i++) { float u = tb.Find(D[i]), v = tb.Speed(u), f = tb.Fall(u); var t = SeaRounds.Hit(a, v); float s = Lim(a, t, MathF.Cos(f)), k = Lim(a, t, MathF.Sin(f)); Console.WriteLine($"    {D[i]:0} 米 落速 {v:0} 落角 {f * 57.3f:0.0} 垂直板 {s:0}（公布 {side[i]:0}）水平板 {k:0}（公布 {deck[i]:0}）"); Pct(s, side[i], 10, $"{D[i]:0} 米垂直板"); Pct(k, deck[i], i == 0 ? 30 : 15, $"{D[i]:0} 米甲板"); }
        // 9.3 之 9：3 度、10 度打 25 毫米甲板，一部分擦开
        foreach (float el in new[] { 3f, 10f }) { int skip = 0; for (int i = 0; i < 2000; i++) { var t = SeaRounds.Hit(a, 740); var r = new Rand(3, i, 0, Use.Misc); if (Terminal.Plate(ref t, 25, 1, MathF.Sin(el / 57.29578f), false, ref r) != Layer.Through) skip++; } Console.WriteLine($"    {el} 度打 25 毫米甲板：{skip / 20f:0.0}% 没穿"); Ok(skip is > 60 and < 1960, $"{el} 度打 25 毫米甲板：{skip}/2000 擦开，应当有一部分穿、一部分不穿"); }
        // 9.3 之 10：铁甲舰时代的炮，出膛穿几毫米熟铁
        { using var j = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Paths.Phys, "sea", "ammo.json"))); int n = 0; float worst = 0; float s0 = db.Steel["wrought"].S; foreach (var g in db.Guns.Where(q => q.Kind == "in")) foreach (short id in g.Shells) { var q = db.AmmoOf(id); var e = j.RootElement.GetProperty("rows").GetProperty(q.Key); if (!e.TryGetProperty("p", out var p) || p[1].GetString() != "wrought" || p.GetArrayLength() > 2) continue; float mm = p[0].GetSingle(), got = Terminal.Thick(.5f * q.M * q.V0 * q.V0, SeaRounds.Hit(q, q.V0).Q, q.Dc, s0); worst = MathF.Max(worst, MathF.Abs(got / mm - 1)); n++; Pct(got, mm, 15, q.Name + " 出膛穿熟铁"); } Console.WriteLine($"    铁甲舰时代 {n} 种弹的出膛穿深，读进来和表里最多差 {worst * 100:0.0}%（同一个数的来回，只防读错；真假看 iron 那一组）"); }
        // 9.3 之 11：24 磅圆弹一百米处打橡木
        { var oak = db.WoodOf(db.Steel["oak"].Id); var b = db.AmmoBy["sb24_ball"]; SeaRounds sh = new(); sh.At(b, b.V0, 100, out float v, out _, out _); float d = Terminal.Depth(b.M, b.Dc, v, oak.a, oak.b); Console.WriteLine($"    24 磅圆弹 100 米处 {v:0} 米每秒，钻橡木 {d:0.00} 米"); Ok(d is > 1.2f and < 1.5f, $"24 磅圆弹 100 米处钻橡木 {d:0.00} 米，应为 1.2–1.5"); sh.At(b, b.V0, 366, out v, out _, out _); var b18 = db.AmmoBy["sb18_ball"]; sh.At(b18, b18.V0, 366, out float v2, out _, out _); float d2 = Terminal.Depth(b18.M, b18.Dc, v2, oak.a, oak.b); Console.WriteLine($"    18 磅圆弹 366 米处钻橡木 {d2:0.00} 米（当年的说法约 .75）"); }
        // 9.2 之 6：水面 2 度必跳，8 度以上不跳
        foreach (string k in new[] { "sb24_ball", "Wu16_ap", "Wu16_he" }) { var q = db.AmmoBy[k]; int lo = 0, hi = 0; for (int i = 0; i < 1000; i++) { float x = i / 1000f; if (SeaRounds.Skips(q, 2 / 57.29578f, 400, x)) lo++; if (SeaRounds.Skips(q, 8 / 57.29578f, 400, x)) hi++; } Ok(lo == 1000 && hi == 0, $"{q.Name} 入水：2 度跳 {lo}/1000，8 度跳 {hi}/1000"); }
    }
    // 这一发斜着打能穿多厚的参考钢板（毫米）
    static float Lim(AmmoDef a, Threat t, float cos) { float lo = 0, hi = 2000; for (int i = 0; i < 40; i++) { float m = (lo + hi) / 2; if (Terminal.EReq(t.Q, t.Dc, m, 1, cos, a.Nx > 0 ? a.Nx : Terminal.Nx(t.Kind), a.CosMin > 0 ? a.CosMin : .17f) < t.E) lo = m; else hi = m; } return lo; }
}
