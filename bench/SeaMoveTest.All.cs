using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 资料里的每一种船都下水走一遍：最高航速、加速、停船、转圈、摇摆周期。单条船的数对不对看 power turn speed，这里查的是五百多种里有没有离谱的
public static partial class SeaMoveTest
{
    static readonly bool List = Environment.GetCommandLineArgs().Contains("list=1");
    sealed class Trial { public ShipType T; public string Kind; public float Kt, T90, Stop, R, V, Period, Gm, Heel, Rate, Left; }
    static string KindOf(ShipType t) => t.Sub ? "潜艇" : t.Carrier ? "航空母舰" : t.Prop is Prop.Oar or Prop.OarSail ? "桨船" : t.Prop == Prop.Sail ? "帆船" : t.Hull != Hull0.Steel ? "铁甲、木壳汽船" : t.Small ? "快艇" : t.Dd || t.Disp < 5000 ? "驱逐舰、小舰" : t.Disp < 16000 ? "巡洋舰、老战列舰" : "大舰";

    static Trial Try(ShipType ty)
    {
        var r = new Trial { T = ty, Kind = KindOf(ty) }; var t = new Tank("t_calm", 0, ty.Key); var s = t.S; bool sail = ty.Prop == Prop.Sail; if (sail) { t.Wind = new Vector3(0, 0, -20 * SeaC.Knot); t.B.Wind = t.Wind; } float dir = sail ? 1.83f : C.PI, top = t.M.Top(s, dir), T = 0; s.P.Dir = dir; r.Gm = s.F.Gm; r.Period = .8f * s.H.B / MathF.Sqrt(s.F.Gm);
        s.Way.Sail = s.SailTo = sail ? 1 : 0; s.Way.Brace = Math.Clamp(M0.Wrap(C.PI - dir) * .5f, -.64f, .64f); t.Helm(dir, 99); r.Kt = top / SeaC.Knot; t.Go(900, q => { T += SeaC.DT; q.Way.Puff = 1; if (r.T90 == 0 && q.Way.V > .9f * top) r.T90 = T; }); r.V = s.Way.V / SeaC.Knot;
        float x = s.P.X, z = s.P.Z; T = 0; t.Helm(dir, sail ? 0 : -99); t.Go(900, q => { T += SeaC.DT; if (r.Stop == 0 && q.Way.V < .15f) r.Stop = M0.Hyp(q.P.X - x, q.P.Z - z) / q.H.L; });
        t = new Tank("t_calm", 0, ty.Key); s = t.S; t.Run(top / SeaC.Knot * .85f); float a = 0, last = s.P.Dir; t.Go(240, q => { q.Way.Puff = 1; if (sail) q.Way.V = top * .6f; q.Helm.Dir = M0.Wrap(q.P.Dir + 1.5f); a += M0.Wrap(q.P.Dir - last); last = q.P.Dir; r.Heel = MathF.Max(r.Heel, MathF.Abs(q.P.Roll) * 57.3f); }); r.R = MathF.Abs(s.Way.V / MathF.Max(1e-4f, MathF.Abs(s.Way.Turn))) / s.H.L; r.Rate = MathF.Abs(s.Way.Turn) * 57.3f; r.Left = MathF.Abs(s.Way.V) / top; return r;
    }
    static void Trace(string k) { var t = new Tank("t_calm", 0, k); var s = t.S; float top = t.M.Top(s, C.PI); t.Run(top / SeaC.Knot * .85f); int n = 0; t.Go(120, q => { q.Way.Puff = 1; q.Helm.Dir = M0.Wrap(q.P.Dir + 1.5f); if (n++ % 50 == 0) Console.WriteLine($"  {n / 10} v {q.Way.V:0.00}/{top:0.00} 横 {q.Way.Side:0.00} 转 {q.Way.Turn * 57.3f:0.00} 桨 {q.Way.OarL:0.00} {q.Way.OarR:0.00} 舵 {q.Way.Rudder:0.00}"); }); }
    static void All()
    {
        if (Environment.GetCommandLineArgs().FirstOrDefault(q => q.StartsWith("trace=")) is string tr) { Setup(); Trace(tr[6..]); return; }
        Setup(); var L = SeaDb.Get.Ships.Where(t => !t.Key.StartsWith("t_") && !t.Fixed).ToArray(); var R = new Trial[L.Length]; System.Threading.Tasks.Parallel.For(0, L.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i => R[i] = Try(L[i]));
        foreach (var g in R.GroupBy(r => r.Kind))
        {
            string Span(Func<Trial, float> f) { var v = g.Select(f).OrderBy(x => x).ToArray(); return $"{v[0]:0.0}…{v[v.Length / 2]:0.0}…{v[^1]:0.0}"; }
            Console.WriteLine($"    {g.Key} {g.Count()} 种：最高 {Span(r => r.Kt)} 节，到九成 {Span(r => r.T90)} 秒，停船 {Span(r => r.Stop)} 船长，回转半径 {Span(r => r.R)} 船长，转弯最多歪 {Span(r => r.Heel)} 度，横摇周期 {Span(r => r.Period)} 秒，GM {Span(r => r.Gm)}");
        }
        if (List) foreach (var r in R.OrderBy(r => r.Kind).ThenBy(r => r.T.L)) Console.WriteLine($"    {r.Kind} {r.T.Key} {r.T.Name} 长 {r.T.L:0} 宽 {r.T.B:0.0} 排水 {r.T.Disp:0} 桨手 {r.T.Rowers}：{r.Kt:0.0} 节 九成 {r.T90:0} 秒 停 {r.Stop:0.0}L 转 R{r.R:0.00}L {r.Rate:0.0} 度每秒 剩 {r.Left:0.00} 歪 {r.Heel:0} 周期 {r.Period:0.0} GM {r.Gm:0.00}");
        foreach (var r in R)
        {
            var t = r.T; string n = t.Key + " " + t.Name; float want = t.Prop is Prop.Oar or Prop.OarSail ? t.KtOar > 0 ? t.KtOar : t.Kt : t.Kt; if (t.Prop != Prop.Sail) Near(r.Kt, want, .02 * want + .1, n + " 最高航速"); else In(r.Kt / want, .75, 1.03, n + " 20 节后侧风里的航速（满帆最高的几成）"); Near(r.V, r.Kt, .07 * r.Kt + .1, n + " 真开出来的航速"); In(r.T90, 3, 600, n + " 到九成几秒"); In(r.Stop, .3, t.Small ? 25 : 16, n + " 停船几个船长"); bool row = t.Prop is Prop.Oar or Prop.OarSail; In(r.R, row ? 0 : 1.2, 5.8, n + " 回转半径几个船长"); In(r.Rate, .3, row ? 12 : 13, n + " 每秒转几度"); In(r.Heel, 0, 20, n + " 转弯歪几度"); In(r.Period, 1.5, t.Sub ? 30 : 24, n + " 横摇周期"); var p = Keel.Of(new Tank("t_calm", 0, t.Key).S.H).Poly; float wide = 0, area = 0; bool convex = true; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; var c = p[(i + 2) % p.Length]; wide = MathF.Max(wide, a.X); area += a.X * b.Y - b.X * a.Y; if ((b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X) > 1e-3f) convex = false; } Ok(convex && MathF.Abs(area) * .5f > .5f * t.L * t.B * .8f, $"{n} 平面轮廓不凸或者太小（面积 {MathF.Abs(area) * .5f:0}，长乘宽 {t.L * t.B:0}）"); In(wide * 2 / t.B, .99, t.Key.EndsWith("_fan") ? 2.6 : 1.35, n + " 轮廓宽比船宽"); /* 舫船是两条船并排，资料上的宽是一条的 */
        }
    }
}
