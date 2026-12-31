using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 整场仗里的账：人数、水、坏数、单线程和多线程一样、不分配内存、每步多少毫秒
public static partial class SeaHarmTest
{
    // 弹雨：每步往场上的船打 n 发，弹种从场上的炮里挑，时不时来一条鱼雷、一枚导弹炸在船边。别组的开火还没写好也能考损伤
    sealed class Hail
    {
        readonly SeaBattle _b; readonly AmmoDef[] _a; readonly Rand[] _r = [new(91, 1, 0, Use.Misc)]; public float Rate, Torp; float _due; public int Shot;
        public Hail(SeaBattle b, float perStep, float torpPerSec = .2f) { _b = b; Rate = perStep; Torp = torpPerSec; _a = [.. b.Ships.SelectMany(s => s.H.Mounts).Where(m => m.Gun >= 0).SelectMany(m => SeaDb.Get.Guns[m.Gun].Shells).Distinct().Select(i => SeaDb.Get.AmmoOf(i)).Where(a => a.V0 > 40)]; if (_a.Length == 0) _a = [SeaDb.Get.AmmoBy["sb24_ball"]]; }
        public void Drop()
        {
            ref var r = ref _r[0]; int n = _b.Ships.Length; _due += Rate; while (_due >= 1)
            {
                _due--; var s = _b.Ships[r.I(n)]; if (!s.Here) continue; var a = _a[r.I(_a.Length)]; float th = r.R(-C.PI, C.PI), fall = r.R(.01f, .4f), v = MathF.Max(60, a.V0 * r.R(.4f, .95f)); var dir = new Vector3(MathF.Sin(th) * MathF.Cos(fall), -MathF.Sin(fall), MathF.Cos(th) * MathF.Cos(fall)); var at = s.World(new Vector3(r.R(-.7f, .7f) * s.H.B, r.R(-1, s.H.Top * .6f), r.R(-.55f, .55f) * s.H.L)); int by = r.I(n); if (_b.Ships[by].Own == s.Own) by = -1;
                var p = at - dir * v * r.R(.3f, 2); if (p.Y < 1) p.Y = 1; _b.Shots.Add(new SeaShot { P = p, V = dir * v, P0 = p, Ammo = (short)a.Id, Mount = -1, Fac = by < 0 ? (byte)255 : _b.Ships[by].Own, Arm = Weap.Gun, Ship = by, Tgt = s.Id, Plane = -1, N = 1, T = 20 }); Shot++;
            }
            if (r.P(Torp * SeaC.DT)) { var s = _b.Ships[r.I(n)]; if (s.Here && s.H.Dr > 1) _b.Sys.Harm.Under(s.World(new Vector3((r.P(.5f) ? 1 : -1) * s.H.B * .5f, -MathF.Min(4, s.H.Dr * .7f), r.R(-.45f, .45f) * s.H.L)), r.R(80, 400), -1, 255, Weap.Torp, _b.Main); }
        }
    }
    static IEnumerable<(string, string)> Fields() { yield return ("fr:nap,gb:nap", "风帆"); yield return (SeaField.Big(3, 18, "gp", "nap", "ww"), "三方三代"); yield return ("us:in,cs:in", "南北战争"); yield return (SeaField.Big(2, 16, "w2"), "二战"); yield return (SeaField.Big(8, 48, "bz", "rr", "dis", "syw", "nap", "bx", "ww", "c8"), "八方八代"); }
    static string Wrong(SeaBattle b)
    {
        int away = 0, on = 0; foreach (var s in b.Ships)
        {
            ref var m = ref s.Men; if (m.Fit + m.Hurt + m.Dead + m.Sea + m.Taken + m.Left + m.Away != m.All || m.Fit < 0 || m.Hurt < 0 || m.Dead < 0) return $"{s.T.Key} 人数对不上：能干活 {m.Fit} 伤 {m.Hurt} 死 {m.Dead} 落水 {m.Sea} 离船 {m.Left} 全员 {m.All}"; away += m.Away; on += s.Deck.Sum(); foreach (int k in s.Deck.Lost) on += k;
            if (float.IsNaN(s.F.List + s.F.Trim + s.F.Draft + s.F.Flood + s.F.Gm + s.Str + s.W.Fire + s.W.Engine + s.W.Rudder + s.W.SailK + s.P.X + s.P.Y + s.P.Roll)) return s.T.Key + " 出了坏数"; if (s.Str is < 0 or > 1.001f || s.W.Engine is < 0 or > 1 || s.W.Rudder is < 0 or > 1 || s.W.SailK is < 0 or > 1 || s.W.OarL is < 0 or > 1 || s.W.OarR is < 0 or > 1) return $"{s.T.Key} 船况出了界：战力 {s.Str} 主机 {s.W.Engine} 舵 {s.W.Rudder} 帆 {s.W.SailK}";
            float w = 0; for (int i = 0; i < s.CN; i++) { ref readonly var c = ref s.Comps[i]; if (!(c.Water >= 0) || c.Water > SeaDamage.Cap(s.H.Comps[i]) * 1.02f + .5f || !(c.Fire is >= 0 and <= 1.01f) || !(c.Hurt is >= 0 and <= 1)) return $"{s.T.Key} 第 {i} 舱：水 {c.Water} 装得下 {SeaDamage.Cap(s.H.Comps[i])} 火 {c.Fire} 坏 {c.Hurt}"; w += c.Water; } if (s.Here && MathF.Abs(w - s.F.Flood) > 1 + w * .01f) return $"{s.T.Key} 各舱的水加起来 {w}，总账 {s.F.Flood}";
            if (s.S is SState.Sinking or SState.Sunk && (s.F.Why == Fate.None || s.F.SinkAt <= 0 || s.OutAt < 0)) return $"{s.T.Key} 沉了没写原因或时刻"; if (s.S == SState.Ok && s.OutAt >= 0) return $"{s.T.Key} 还好好的就记了退场";
        }
        return away != on ? $"在别人船上的 {away}，各船甲板上的外人 {on}" : null;
    }
    static void Books()
    {
        foreach (var (c, name) in Fields())
        {
            var many = new Dictionary<(EvT, int, int), int>(); SeaBattle Go(bool serial, float sec, out ulong h, out string bad) { var b = SeaField.Make(c, serial: serial); var rain = new Hail(b, MathF.Max(.5f, b.Ships.Length * .03f)); h = 17; bad = null; for (int i = 0; i < sec * SeaC.HZ && !b.Over; i++) { rain.Drop(); b.Step(); if (serial) foreach (var e in b.Events) if (e.T is EvT.RudderOut or EvT.EngineOut or EvT.Flood or EvT.List or EvT.Fire or EvT.MountOut or EvT.ShipHurt or EvT.Sinking or EvT.Sunk) { var k = (e.T, e.A, e.T is EvT.RudderOut or EvT.EngineOut or EvT.List ? 0 : e.B); many[k] = many.GetValueOrDefault(k) + 1; } b.Events.Clear(); if (i % 50 == 0) { h = h * 1099511628211 ^ b.Hash(); bad ??= Wrong(b); } } bad ??= Wrong(b); return b; }
            var a = Go(true, 600, out var ha, out var bad); var q = Go(false, 600, out var hb, out _); Go(false, 600, out var hc, out _); Ok(bad == null, name + "：" + bad); Ok(ha == hb && hb == hc, $"{name} 挨打十分钟，单线程 {ha:x} 多线程 {hb:x} {hc:x}");
            // 同一件事不许翻来覆去地报：沉一次、沉没一次，别的一条船十分钟里二十回到顶
            var spam = many.Where(q => q.Value > (q.Key.Item1 is EvT.Sinking or EvT.Sunk ? 1 : q.Key.Item1 == EvT.Flood ? Math.Max(20, a.Ships[q.Key.Item2].H.Comps.Length * 2) : 20)).OrderByDescending(q => q.Value).ToArray(); Ok(spam.Length == 0, spam.Length == 0 ? "" : $"{name}：{a.Ships[spam[0].Key.Item2].T.Key} 的 {spam[0].Key.Item1} 报了 {spam[0].Value} 次");
            var why = a.Ships.Where(s => s.S == SState.Sunk || s.S == SState.Sinking).GroupBy(s => s.F.Why).Select(g => $"{g.Key} {g.Count()}"); Console.WriteLine($"    {name}：{a.Ships.Length} 条船挨弹雨十分钟，沉 {a.Ships.Count(s => s.S is SState.Sunk or SState.Sinking)}（{string.Join(" ", why)}），还能打的平均战力 {(a.Ships.Any(s => s.Fights) ? a.Ships.Where(s => s.Fights).Average(s => s.Str) : 0):0.00}，死伤 {a.Ships.Sum(s => s.Men.Dead + s.Men.Hurt)}/{a.Ships.Sum(s => s.Men.All)}　{ha:x16}");
        }
        // 不分配内存
        foreach (bool serial in new[] { true, false }) { var b = SeaField.Make(SeaField.Big(4, 60, "nap", "ww", "w2", "in"), serial: serial); Only(b); var rain = new Hail(b, 4, 1); for (int i = 0; i < 3000; i++) { rain.Drop(); b.Step(); b.Events.Clear(); } GC.Collect(); long Now() => serial ? GC.GetAllocatedBytesForCurrentThread() : GC.GetTotalAllocatedBytes(true); long a0 = Now(); int grew = 0; for (int i = 0; i < 600; i++) { long t = Now(); rain.Drop(); b.Step(); b.Events.Clear(); if (Now() > t) grew++; } Console.WriteLine($"    {(serial ? "单线程" : "多线程")}：600 步里 {grew} 步分配了内存，共 {Now() - a0} 字节"); Ok(grew <= 6, $"{(serial ? "单线程" : "多线程")} {grew}/600 步在分配内存"); }
        // 八方二百条船，弹雨最密的时候损伤每步多少毫秒：只留弹丸和损伤两组，减去空转
        foreach (var (c, name, rate) in new[] { (SeaField.Big(8, 200, "w2"), "二战二百条", 12f), (SeaField.Big(8, 200, "nap"), "风帆二百条", 60f), (SeaField.Big(8, 200, "bz", "rr", "dis", "syw", "nap", "bx", "ww", "c8"), "八代二百条", 20f) })
        {
            double T(bool full, bool serial, out double p99, out int sunk, out int fly) { var b = SeaField.Make(c, serial: serial); Only(b, full); var rain = new Hail(b, full ? rate : 0, full ? 1 : 0); for (int i = 0; i < 600; i++) { rain.Drop(); b.Step(); b.Events.Clear(); } var L = new List<double>(); fly = 0; for (int i = 0; i < 1500; i++) { rain.Drop(); long t = Stopwatch.GetTimestamp(); b.Step(); L.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); fly = Math.Max(fly, b.Shots.N); b.Events.Clear(); } sunk = b.Ships.Count(s => s.S is SState.Sunk or SState.Sinking); L.Sort(); p99 = L[L.Count * 99 / 100]; return L.Average(); }
            double idle = T(false, false, out _, out _, out _), all = T(true, false, out double p, out int gone, out int air), one = T(true, true, out _, out _, out _); Console.WriteLine($"    {name}，每秒 {rate * 10:0} 发：损伤和弹丸每步 {all - idle:0.000} 毫秒（空转 {idle:0.000}，百分之九十九 {p:0.00}，单线程 {one:0.000}），天上最多 {air} 发，沉了 {gone} 条"); Ok(all - idle < .7, $"{name} 损伤每步 {all - idle:0.00} 毫秒，预算 .7");
        }
    }
    static void Only(SeaBattle b, bool harm = true) => typeof(SeaBattle).GetField("_sys", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(b, harm ? new SeaSys[] { b.Sys.Shots, b.Sys.Harm } : new SeaSys[] { });
}
