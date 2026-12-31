using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    // 在阿拉曼同一处空地按坐标投弹。两边各留一支远离目标的步兵，避免战斗提前结束。
    // 按实际爆点到命令中心的水平距离统计，每枚弹一个样本，不按编队平均。
    static void Precision()
    {
        const int seeds = 16;
        const float x = 0, z = 150;
        Ok(Skirmish.Map(Desert).Houses == 0, $"{Desert}无房屋，目标 ({x}, {z})，每种挂载种子 1 至 {seeds}");
        foreach (string plain in new[] { "ua_f16", "ua_a10", "ua_b52" })
        {
            string guided = plain + "j";
            if (!GameDb.Get.Kind.ContainsKey(plain) || !GameDb.Get.Kind.ContainsKey(guided))
            {
                Ok(false, $"缺少成对挂载 {plain} / {guided}");
                continue;
            }
            var a = Measure(plain); var b = Measure(guided);
            Ok(b.median < 10 && b.median < a.median && b.p90 < 20,
                $"{plain} 换 JDAM 后中位误差减少 {a.median - b.median:0.00} 米，P90 减少 {a.p90 - b.p90:0.00} 米");
        }

        // 大圈选空地应覆盖一片范围。投放后改指挥点，已经离机的弹仍保留原位置。
        foreach (var key in new[] { "ua_f16j", "ua_a10j", "ua_b52j" })
        {
            var b = Mk(37, W(key, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air; var f = a.Ty.Fit;
            int expected = f.NBomb * a.Planes.Count, launched = 0;
            var area = new List<float>();
            b.Cmd(u, Aircraft.FlightOrder(x, z, 65));
            Steps(b, 150, () =>
            {
                foreach (var e in b.Events)
                {
                    if (e.T == EvT.Bomb && e.A == u.Id && ++launched == expected) a.Mx += 260;
                    if (e.T == EvT.Boom && e.A == f.Bomb.Id) area.Add(M0.Hyp(e.P.X - x, e.P.Z - z));
                }
            }, () => area.Count == expected);
            Ok(launched == expected && area.Count == expected && area.Any(d => d > 15) && area.All(d => d < 80),
                $"{key} 圈选 65 米，投弹后改指挥点，原区域的落点距离 {string.Join('、', area.Select(d => d.ToString("0.0")))} 米");
        }

        static (float median, float p90) Measure(string kind)
        {
            var dist = new List<float>();
            int complete = 0, dropped = 0, loaded = 0;
            for (uint seed = 1; seed <= seeds; seed++)
            {
                var b = Mk(seed, W(kind, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
                b.Units[1].Will = b.Units[2].Will = false;
                var u = b.Units[0]; var a = u.Air; var f = a.Ty.Fit;
                int per = f.NBomb + f.NBomb2, full = per * a.Planes.Count;
                bool Bomb(int id) => id == f.Bomb?.Id || id == f.Bomb2?.Id || id == f.Napalm?.Id;
                var o = Order.Of(Ord.Bomb); o.X = x; o.Z = z;
                int before = dist.Count, count = 0; var racks = new int[a.Planes.Count];
                bool ok = full > 0 && a.Planes.All(p => p.Bm + p.Bm2 == per) && b.Cmd(u, o);
                if (ok) Steps(b, 150, () =>
                {
                    foreach (var e in b.Events)
                    {
                        if (e.T == EvT.Bomb && e.A == u.Id)
                        {
                            count++;
                            if ((uint)e.B < racks.Length && Bomb(e.C)) racks[e.B]++;
                            else ok = false;
                        }
                        if (e.T != EvT.Boom || !Bomb(e.A)) continue;
                        float r = M0.Hyp(e.P.X - x, e.P.Z - z);
                        ok &= float.IsFinite(r); dist.Add(r);
                    }
                }, () => count >= full && dist.Count - before >= full);
                int hits = dist.Count - before; loaded += full; dropped += count;
                if (ok && a.Sorties == 1 && count == full && hits == full && racks.All(n => n == per)) complete++;
                else Say($"{kind} 种子 {seed}，出击 {a.Sorties} 次，投弹 {count}/{full}，爆炸 {hits}，各机投弹 {string.Join(',', racks)}，耗时 {b.T:0.0} 秒");
            }
            dist.Sort(); int n = dist.Count;
            float median = n == 0 ? float.NaN : (dist[(n - 1) / 2] + dist[n / 2]) * .5f;
            float p90 = n == 0 ? float.NaN : dist[(int)Math.Ceiling(n * .9) - 1];
            Ok(complete == seeds, $"{kind} 完整投放 {complete}/{seeds} 场，投弹 {dropped}/{loaded}，爆炸 {n}，中位误差 {median:0.00} 米，P90 {p90:0.00} 米");
            return (median, p90);
        }
    }
}
