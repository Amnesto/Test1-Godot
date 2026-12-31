using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim.Sea;

// 替身：买船、开场距离、摆队形。指挥那一组写好 SeaSkirmish 的几个 partial 以后就不走这里
static partial class Stub
{
    static readonly float[] Sep = [1000, 1000, 1100, 1100, 1100, 1100, 1150, 1200, 1500, 1900, 2200, 2300, 2700, 6200, 11000, 14000, 22000, 27000, 48000, 60000], Rad0 = [2900, 2900, 3000, 3000, 3000, 3000, 3100, 3200, 3300, 3900, 4500, 4700, 5000, 9000, 17000, 20000, 30000, 36000, 56000, 70000]; // 网页版的，单位米
    static int EraI(string k) => GameDb.Get.Era.TryGetValue(k, out var e) ? e.I : 11;
    public static void Span(SeaSkirmish.Options o, out float sep, out float r) { float l = 0; r = 0; foreach (var s in o.Sides) { int e = EraI(s.Era); l += MathF.Log(Sep[e]); r = MathF.Max(r, Rad0[e]); } sep = MathF.Exp(l / Math.Max(1, o.Sides.Count)); }  // 几何平均；半径取最大

    // 轮流买，买到钱不够或者 14 条
    public static Dictionary<string, int> Buy(SeaSkirmish.Side s, int sides)
    {
        var r = new Dictionary<string, int>(); float left = s.Funds > 0 ? s.Funds : SeaSkirmish.Funds(sides); var L = SeaDb.Get.ShipsOf(s.Nation, s.Era).Where(q => !q.OwnOnly && !q.LocalOnly).ToArray(); if (L.Length == 0) return r;
        for (int i = 0, n = 0; i < 200 && n < 14; i++) { var t = L[i % L.Length]; if (t.Cost * t.Pack > left) { if (L.All(q => q.Cost * q.Pack > left)) break; continue; } left -= t.Cost * t.Pack; r[t.Key] = r.GetValueOrDefault(t.Key) + 1; n += t.Pack; } return r;
    }
    // 各方围成一圈，每方一条横线，头朝圈心
    public static void Deploy(SeaSetup b, SeaMapDef m, float sep)
    {
        int n = b.Fleets.Count; float ring = n <= 2 ? sep * .5f : sep * .5f / MathF.Sin(C.PI / n), ax = SeaM.Compass(m.Axis) + C.PI;
        for (int i = 0; i < n; i++)
        {
            var f = b.Fleets[i]; float a = ax + C.TAU * i / n; f.HomeX = MathF.Sin(a) * b.R; f.HomeZ = MathF.Cos(a) * b.R; f.HomeDir = M0.Wrap(a + C.PI); float cx = MathF.Sin(a) * ring, cz = MathF.Cos(a) * ring, lx = MathF.Cos(f.HomeDir), lz = -MathF.Sin(f.HomeDir), fx = MathF.Sin(f.HomeDir), fz = MathF.Cos(f.HomeDir), w = 0; int per = 12, row = 0;
            for (int j = 0; j < f.Ships.Count; j++)
            {
                if (j % per == 0) { w = 0; for (int k = j; k < Math.Min(f.Ships.Count, j + per); k++) w += Gap(f.Ships[k]); row = j / per; w = -w / 2; }
                var u = f.Ships[j]; float g = Gap(u), back = -row * 420; u.X = cx + lx * (w + g / 2) + fx * back; u.Z = cz + lz * (w + g / 2) + fz * back; u.Dir = f.HomeDir; u.Flag = j == 0; w += g;
            }
        }
    }
    static float Gap(ShipSetup u) { var t = SeaDb.Get.Ship[u.Type]; return MathF.Max(t.B * 2.4f + 18, t.L * 1.6f); }
}
