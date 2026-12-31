using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;

namespace Era.Dev;

public partial class UiTest
{
    // dev=UiTest scene=cover real=1。在同一张地图上依次悬停山林、战壕和楼房。
    IEnumerable<float> HoverCover()
    {
        Sh.Begin(Mk("m059", Rule.Meet, 0, ("xb", "w2", -1), ("xd", "w2", -1)));
        foreach (var x in Loaded()) yield return x;
        var P = Sh.Play; var R = Sh.Rig; var B = P.S.Host.Battle; var C = B.Cover;
        int a = First(k => k.Cls == Cls.Inf && k.Modern);
        Ok(a >= 0 && P.Deploy, "部署时选中现代步兵"); if (a < 0 || !P.Deploy) yield break;
        P.Pick(a, false);
        float Height(Play.Spot3 s) => P.Mark.Hgt(s.X, s.Z) + s.Lift(P.Mark);
        foreach (var (name, x, z) in new[] { ("hill", 328f, -289f), ("trench", -103f, 116f) })
        {
            R.Jump(x, z, 48, R.Yaw, .68f); yield return .25f; To(At(x, z, 0)); yield return .5f;
            var dots = P.CovL;
            bool terrain = name == "hill" ? dots.Any(s => B.L.Y(s.X, s.Z) > 10) : dots.Any(s => B.L.Dt(s.X, s.Z) < -.6f);
            float err = dots.Length == 0 ? -1 : dots.Max(s => MathF.Abs(Height(s) - B.L.Y(s.X, s.Z)));
            Ok(P.HovHouse < 0 && terrain && err < .005f, $"{name} {dots.Length} 个掩体点贴合脚底，最大误差 {err:f3} 米");
            Shot("u_cover_" + name);
        }
        var h = B.L.D.Houses.First(o => o.Rooms?.Fl.Length > 1 && MathF.Abs(o.Z) < 400);
        R.Jump(h.X, h.Z, 43, R.Yaw, .65f); yield return .25f; To(At(h.X, h.Z, h.H * .5f)); yield return .5f;
        var (lo, hi) = C.Berths(h.I);
        bool Matches(Play.Spot3 s, int i) => C.S[i].X == s.X && C.S[i].Z == s.Z && MathF.Abs(Height(s) - h.By - C.Floor(i)) < .005f;
        Ok(P.HovHouse == h.I && P.CovL.Length > 0 && P.CovL.All(s => Enumerable.Range(lo, hi - lo).Any(i => Matches(s, i))),
            $"楼房 {P.HovHouse} 的 {P.CovL.Length} 个提示匹配窗口和岗位的楼层");
        Shot("u_cover_house");
        P.Sel.Clear(); yield return .35f; Ok(P.CovL.Length == 0, "取消选择后掩体点消失");
    }
}
