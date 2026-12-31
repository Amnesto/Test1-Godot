using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 和真船的记录对。出处写在每一条旁边；找不到确数的给的是合理范围
public static partial class SeaMoveTest
{
    static void In(double v, double lo, double hi, string what) => Ok(v >= lo && v <= hi, $"{what}：得 {v:0.###}，应在 {lo:0.###} 到 {hi:0.###}");
    static ShipType Ty(string k) => SeaDb.Get.Ship[k];

    // 阻力 × 航速（有效功率）应当是主机功率的五到七成，剩下的是螺旋桨和轴的损失。机器功率不是输入，只拿来核对
    static void Power()
    {
        foreach (var (k, mw, lo, hi) in new[] { ("t_iowa", 158.0, .50, .72), ("t_flet", 44.7, .50, .75), ("t_yam", 110, .45, .70), ("t_nim", 194, .45, .70), ("t_yash", 10.5, .45, .75), ("t_war", 3.93, .42, .75), ("t_gato", 4.0, .50, .80) }) { var q = new Tank("t_calm", 0, k).S.Keel; double e = q.R(q.Vm) * q.Vm / 1e6; In(e / mw, lo, hi, $"{Ty(k).Name} 有效功率 {e:0.0} 兆瓦、主机 {mw} 兆瓦，两者之比"); }
        { var q = new Tank("t_calm", 0, "t_olym").S.Keel; double w = q.R(q.Vm) * q.Vm / 170; In(w, 80, 260, "奥林匹亚斯号冲刺时每个桨手的有效功率（瓦；训练有素的人短时能出 300 瓦上下，桨的效率七成）"); w = q.R(3) * 3 / 170; In(w, 15, 75, "五节八长划时每个桨手的有效功率（瓦）"); }
        foreach (var t in Real) { var k = new Tank("t_calm", 0, t.Key); if (t.Prop == Prop.Sail) continue; float top = k.M.Top(k.S, 0); Near(top / SeaC.Knot, k.S.Keel.Vm / SeaC.Knot, .15, t.Name + " 静水最高航速（节）"); k.Helm(C.PI, 99); k.Go(t.L > 200 ? 1200 : 600, q => q.Way.Puff = 1); Near(k.S.Way.V / SeaC.Knot, top / SeaC.Knot, .35, t.Name + " 真开出来的航速（节）"); }
    }

    // 转弯
    static void Turns()
    {
        var y = Circle("t_yash", 17.5f); In(y.td / 113.4, 1.8, 2.5, "八岛号战术直径（船长；大英百科 1911：约 2）"); In(y.t90, 38, 58, "八岛号转 90 度（秒；同上 49.5）"); In(y.t180, 68, 92, "八岛号转 180 度（秒；同上 80）"); In(y.drift, 17, 27, "八岛号斜着走（度；同上 23）");
        var i = Circle("t_iowa", 30); In(i.td, 680, 810, "衣阿华号 30 节战术直径（米；814 码合 744）"); In(i.v / 30, .45, .75, "衣阿华号满舵转圈剩几成航速"); In(i.heel, 2, 9, "衣阿华号转弯往外歪（度）");
        SeaDb.Get.Ship["t_flet"].TurnD = 869; var f = Circle("t_flet", 30); SeaDb.Get.Ship["t_flet"].TurnD = 0; In(f.td, 780, 960, "弗莱彻号 30 节战术直径（米；950 码合 869，资料里填了的）"); f = Circle("t_flet", 30); In(f.td, 600, 1000, "弗莱彻号 30 节战术直径（米；没填，按船型估）");
        var d15 = Circle("t_tbd", 15); var d30 = Circle("t_tbd", 30); In(d15.td, 230, 320, "一战前驱逐舰 15 节战术直径（米；大英百科 1911：300 码）"); In(d30.td, 420, 590, "同一型 30 节（米；同上 550 码）");
        var m = Circle("t_yam", 26); In(m.td, 560, 700, "大和号战术直径（米；640）"); var w = Circle("t_war", 0); In(w.r / 115.8, 2.22, 2.48, "木壳铁甲舰定常半径（船长；规格 2.35）"); In(Circle("t_nim", 0).td / 317, 2.4, 4, "航空母舰战术直径（船长）"); In(Circle("t_gato", 0).td / 95, 2.6, 5, "潜艇水面战术直径（船长）");
        // 帆船：横风起头满舵转，量舵单独能转多小的圈。静水里给定速度量
        foreach (var (k, want) in new[] { ("t_74", 2.55f), ("t_olym", 2.2f) }) { var t = new Tank("t_calm", 0, k); var s = t.S; float v = 2.5f, a = 0; t.Helm(0, 0); s.Way.Sail = s.SailTo = 0; float last = s.P.Dir; t.Go(240, q => { q.Way.V = v; q.W.OarL = q.W.OarR = 0; q.Helm.Dir = M0.Wrap(q.P.Dir + 1); a += MathF.Abs(M0.Wrap(q.P.Dir - last)); last = q.P.Dir; }); a = 0; t.Go(60, q => { q.Way.V = v; q.Helm.Dir = M0.Wrap(q.P.Dir + 1); a += MathF.Abs(M0.Wrap(q.P.Dir - last)); last = q.P.Dir; }); Near(v * 60 / a / s.H.L, want, want * .05, Ty(k).Name + " 光用舵的回转半径（船长）"); }
        var o = Circle("t_olym", 6); In(o.t180, 45, 85, "奥林匹亚斯号 180 度（秒；试航一分钟左右）"); In(o.td / 34.9, 1.6, 3, "奥林匹亚斯号回转直径（船长；试航 2.5 以内）");
        { var t = new Tank("t_calm", 0, "t_olym"); var s = t.S; float a = 0, last = s.P.Dir, T = 0; t.Helm(s.P.Dir, 0); t.Go(120, q => { q.Helm.Dir = M0.Wrap(q.P.Dir + 1.5f); a += M0.Wrap(q.P.Dir - last); last = q.P.Dir; if (T == 0 && a > C.PI) T = t.B.Tick * SeaC.DT; }); In(T, 40, 130, "三列桨船原地掉头（秒）"); In(M0.Hyp(s.P.X, s.P.Z), 0, 25, "原地掉头挪开几米"); }
        // 一边的桨全断了：自己转
        { var t = new Tank("t_calm", 0, "t_olym"); var s = t.S; t.Run(6); s.W.OarL = 0; float d = s.P.Dir; t.Go(60, q => { q.W.Rudder = 0; }); In(M0.Wrap(s.P.Dir - d), .15, 3, "左舷桨全断，舵也没了，往左偏（弧度，一分钟）"); t = new Tank("t_calm", 0, "t_olym"); s = t.S; t.Run(6); s.W.OarR = 0; d = s.P.Dir; t.Go(60, q => { q.W.Rudder = 0; }); In(-M0.Wrap(s.P.Dir - d), .15, 3, "右舷桨全断，往右偏"); }
        // 舵卡住就一直转圈
        { var t = new Tank("t_calm", 0, "t_iowa"); t.Run(25); var s = t.S; s.W.RudderJam = true; s.W.RudderAt = .5f; float d = s.P.Dir, a = 0; t.Go(300, q => { a += M0.Wrap(q.P.Dir - d); d = q.P.Dir; }); In(a, 4, 12, "舵卡在左满舵五分钟，往左转了（弧度）"); }
        Console.WriteLine($"    八岛 {y.td:0} 米 90 度 {y.t90:0} 秒 180 度 {y.t180:0} 秒 漂 {y.drift:0} 度；衣阿华 {i.td:0} 米；弗莱彻 {f.td:0} 米；驱逐舰 15/30 节 {d15.td:0}/{d30.td:0} 米；大和 {m.td:0} 米；勇士半径 {w.r / 115.8:0.00}L；三列桨 180 度 {o.t180:0} 秒 {o.td / 34.9:0.0}L");
    }

    // 起步、刹车、滑行
    static (float half, float t90, float stop, float run, float coast) Dash(string k, float back = 1)
    {
        var t = new Tank("t_calm", 0, k); var s = t.S; float top = t.M.Top(s, C.PI), T = 0, a = 0, b = 0, c = 0, e = 0; t.Helm(C.PI, 99); t.Go(1000, q => { T += SeaC.DT; if (a == 0 && q.Way.V > .5f * top) a = T; if (b == 0 && q.Way.V > .9f * top) b = T; });
        t = new Tank("t_calm", 0, k); s = t.S; t.Run(top / SeaC.Knot); t.Go(5); t.Helm(C.PI, -top / SeaC.Knot * back); float z = s.P.Z, run = 0; T = 0; t.Go(1000, q => { T += SeaC.DT; if (c == 0 && q.Way.V <= .1f) { c = T; run = MathF.Abs(q.P.Z - z); } });
        t = new Tank("t_calm", 0, k); s = t.S; t.Run(top / SeaC.Knot); s.Way.Power = 0; T = 0; t.Go(1500, q => { q.W.Engine = 0; q.W.OarL = q.W.OarR = 0; T += SeaC.DT; if (e == 0 && q.Way.V < .5f * top) e = T; }); return (a, b, c, run, e);
    }
    static void Speeds()
    {
        { var t = new Tank("t_calm", 0, "t_olym"); var s = t.S; float at30 = 0; t.Helm(C.PI, 99); t.Go(30); at30 = s.Way.V / SeaC.Knot; In(at30, 5.6, 8.4, "奥林匹亚斯号从静止三十秒后（节；试航 30 秒 6 节、32 秒 7 节）"); t.Go(330); In(s.Way.V / SeaC.Knot, 5, 6.8, "全力划六分钟以后还剩（节；长划五六节）"); In(s.Way.Puff, 0, .1, "桨手的力气"); In(s.Way.Rate, 24, 36, "累了以后每分钟几桨"); t.Helm(C.PI, 0); t.Go(400); In(s.Way.Puff, .6, 1, "歇七分钟以后的力气"); t = new Tank("t_calm", 0, "t_olym"); t.Run(9); t.Go(20); In(t.S.Way.Rate, 40, 47, "冲刺每分钟几桨"); }
        // 停船：战列舰倒车几公里以内停下，驱逐舰一千码上下（老水兵的经验数，不准）；汽轮机倒车只有三分之一的力
        var w = Dash("t_iowa"); In(w.t90, 120, 400, "衣阿华号加到九成航速（秒）"); In(w.run / 262, 6, 14, "衣阿华号全速倒车停下（船长）"); In(w.coast, 120, 420, "衣阿华号停车滑到一半（秒）"); var d = Dash("t_flet"); In(d.t90, 35, 100, "弗莱彻号加到九成（秒）"); In(d.run, 550, 1300, "弗莱彻号全速倒车停下（米；一千码上下）"); var y = Dash("t_yash"); In(y.t90, 90, 300, "八岛号加到九成（秒）"); In(y.run / 113.4, 5, 12, "八岛号倒车停下（船长）"); var o = Dash("t_olym"); In(o.run / 34.9, .5, 2, "三列桨船按桨停下（船长）"); In(o.stop, 6, 25, "三列桨船按桨停下（秒）"); var pt = Dash("t_pt"); In(pt.t90, 8, 40, "鱼雷艇加到九成（秒）");
        // 坏了一半机器还有七成多的航速（功率的立方根）；全坏就停
        { var t = new Tank("t_calm", 0, "t_iowa"); t.S.W.Engine = .5f; In(t.M.Top(t.S, 0) / t.S.Keel.Vm, .72, .9, "机器剩一半，航速剩几成"); t.S.W.Engine = 0; Near(t.M.Top(t.S, 0), 0, .01, "机器全坏"); t.S.W.Engine = 1; t.S.F.Flood = 9000; t.S.F.Mass += 9000; In(t.M.Top(t.S, 0) / t.S.Keel.Vm, .85, .985, "进了九千吨水"); }
        // 顶着大浪要收油，小船更厉害
        { float A(string map, string k) { var t = new Tank(map, 0, k); return t.M.Top(t.S, SeaM.Compass(300)) / t.S.Keel.Vm; } float b = A("t_storm", "t_iowa"), e = A("t_storm", "t_flet"), c = A("t_open", "t_flet"); In(b, .75, 1, "风暴里顶浪，衣阿华号剩几成"); In(e, .3, .65, "风暴里顶浪，弗莱彻号"); In(c, .8, 1, "一般海况，弗莱彻号"); Console.WriteLine($"    风暴顶浪：衣阿华 {b:0.00} 弗莱彻 {e:0.00}"); }
        // 潜艇水下：按水下航速，电瓶空了就爬
        { var t = new Tank("t_calm", 0, "t_gato"); var s = t.S; s.Sub.Depth = 40; s.F.Free = 0; s.Sub.Battery = 1; Ok(s.Under, "下潜了"); In(t.M.Top(s, 0) / SeaC.Knot, 8.3, 9.2, "小鲨鱼级水下最高（节；8.75）"); t.Helm(C.PI, 99); t.Go(200); In(s.Way.V / SeaC.Knot, 7.5, 9.2, "水下真开出来的（节）"); s.Sub.Battery = 0; In(t.M.Top(s, 0) / SeaC.Knot, 1.5, 4.5, "电瓶空了（节）"); }
        Console.WriteLine($"    到九成/倒车停下：衣阿华 {w.t90:0} 秒/{w.run:0} 米，八岛 {y.t90:0}/{y.run:0}，弗莱彻 {d.t90:0}/{d.run:0}，三列桨 {o.t90:0}/{o.run:0}，鱼雷艇 {pt.t90:0}/{pt.run:0}");
    }

    // 帆
    static void SailT()
    {
        (float kt, float lee, float heel, SeaShip s) B(float kt, float off, Action<SeaShip> h = null) => Beat("t_74", kt, off, h); var b90 = B(25, 90); var b105 = B(25, 105); var b68 = B(25, 67.5f); var b180 = B(25, 180); In(b105.kt, 10, 11.6, "74 炮舰 25 节风、后侧风（节；最好的航向，十一节上下）"); Ok(b105.kt > b90.kt && b105.kt > b180.kt && b90.kt > b68.kt, "后侧风比横风快，横风比抢风快，正顺风也比后侧风慢"); In(b68.kt, 5, 8, "抢风（六个罗经点）航速"); In(b68.lee, 5, 14, "抢风时往下风漂几度（老式帆船一个罗经点上下）"); In(Math.Abs(b68.heel), 5, 15, "25 节风满帆抢风歪几度");
        foreach (float a in new[] { 0f, 20, 40, 46 }) { var r = B(14, a); Ok(r.kt <= .05f, $"离风 {a} 度还能走 {r.kt:0.00} 节"); } Ok(B(14, 55).kt > .5f, "离风 55 度走不动"); In(B(14, 90).kt, 5, 7.5, "14 节风横风（节）"); In(B(40, 105).kt, 9.5, 12, "40 节大风，缩了帆（节）");
        // 断了两根桅：慢、漂得多
        { void Cut(SeaShip s) { for (int i = 1; i < s.Masts.Length; i++) s.Masts[i].Down = 2; } var c = B(14, 80, Cut); var a = B(14, 80); Ok(c.s.Masts.Length >= 3 && c.kt < .8f * a.kt, $"断两根桅还走 {c.kt:0.0} 节（原来 {a.kt:0.0}）"); In(c.lee / a.lee, 1.05, 6, $"断两根桅后横漂（{c.lee:0.0} 度）比原来（{a.lee:0.0} 度）大几倍"); }
        // 从静止到 63%：网页版 65 秒，去掉两倍速是 130 秒；真的三千吨按受力算
        float t63 = 0; { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -25 * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P.Dir = C.PI / 2; s.Way.Sail = s.SailTo = 1; s.Way.Brace = C.PI / 4; t.Helm(C.PI / 2, 30); float top = t.M.Top(s, C.PI / 2), T = 0; t.Go(900, k => { T += SeaC.DT; if (t63 == 0 && k.Way.V > .632f * top) t63 = T; }); In(t63, 60, 200, "25 节横风从静止到六成三（秒；网页版折算 130）"); T = 0; float x = s.P.X, e = 0; t.Helm(C.PI / 2, 0); t.Go(700, k => { T += SeaC.DT; if (e == 0 && k.Way.V < .5f) e = T; }); In(e, 60, 420, "压帆停船（秒）"); }
        // 掉头
        foreach (var (kt, tack) in new[] { (25f, true), (14f, true), (14f, false) }) { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -kt * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P.Dir = 1.2f; s.Way.Sail = s.SailTo = 1; s.Way.Brace = .64f; t.Helm(1.2f, 30); t.Go(500); if (tack && kt > 20) Ok(t.M.CanTack(s, 1.2f), "25 节风、七节船速，引水员说转不过风口"); float T = 0, d = 0, z = s.P.Z; t.Go(900, k => { if (d == 0) k.Helm.Dir = tack ? -1.2f : M0.Wrap(k.P.Dir < -1.25f || k.P.Dir > 1.15f ? k.P.Dir + 1.2f : -1.2f); T += SeaC.DT; if (d == 0 && MathF.Abs(M0.Wrap(k.P.Dir + 1.2f)) < .1f) d = T; }); In(d, 80, 480, $"{kt} 节风{(tack ? "顶风" : "顺风")}掉头（秒；一般五到十分钟以内）"); }
        { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -6 * SeaC.Knot); t.B.Wind = t.Wind; t.S.Way.V = .5f; t.S.Way.Sail = 1; Ok(!t.M.CanTack(t.S, 1.2f), "六节微风、一节船速，引水员还想顶风掉头"); t.S.Way.V = 4; t.S.Masts[1].Down = 2; t.M.Start(); Ok(!t.M.CanTack(t.S, 1.2f), "主桅断了还想顶风掉头"); }
        // 降了帆就只会漂
        { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -25 * SeaC.Knot); var s = t.S; s.P.Dir = C.PI / 2; s.SailTo = 0; s.Way.Sail = 0; t.Helm(C.PI / 2, 0); t.Go(600); float v = M0.Hyp(s.Vel.X, s.Vel.Z); In(v, .15, 1.2, "收了帆，25 节风里往下风漂（米/秒）"); Ok(s.Vel.Z < 0, "漂的方向反了"); }
        Console.WriteLine($"    25 节风：抢风 {b68.kt:0.0} 节漂 {b68.lee:0} 度歪 {Math.Abs(b68.heel):0} 度，横风 {b90.kt:0.0}，后侧风 {b105.kt:0.0}，顺风 {b180.kt:0.0}；横风起步到六成三 {t63:0} 秒");
    }

    // 摇摆
    static void Roll()
    {
        foreach (var ty in Real)
        {
            var t = new Tank("t_calm", 0, ty.Key); var s = t.S; t.Helm(C.PI, 0); t.Go(30); s.P.Roll = 10 * C.PI / 180; s.Way.RollV = 0; float want = .8f * s.H.B / MathF.Sqrt(s.F.Gm), T = 0, last = s.P.Roll, up = 0, first = 0, e0 = 1e9f, w = C.TAU / want; int n = 0; bool grow = false; t.Go(600, q => { T += SeaC.DT; float r = q.P.Roll, e = .5f * q.Way.RollV * q.Way.RollV + .5f * w * w * r * r; if (e > e0 * 1.0002f + 1e-9f) grow = true; e0 = e; if (last < 0 && r >= 0) { if (n == 0) first = T; up = T; n++; if (n == 4) want = -want; } last = r; if (n >= 4) return; });
            t = new Tank("t_calm", 0, ty.Key); s = t.S; t.Helm(C.PI, 0); t.Go(30); s.P.Roll = 10 * C.PI / 180; T = 0; last = s.P.Roll; n = 0; float a1 = 0, a2 = 0; t.Go(60 + MathF.Abs(want) * 4, q => { T += SeaC.DT; float r = q.P.Roll; if (last < 0 && r >= 0) { if (n == 0) a1 = T; if (n == 2) a2 = T; n++; } last = r; }); want = MathF.Abs(want);
            if (a2 > 0) Near((a2 - a1) / 2, want, want * .06, $"{ty.Name} 横摇周期（秒；.8·B/√GM，GM {s.F.Gm:0.00}）"); else Ok(false, $"{ty.Name} 摇不满三下就停了"); Ok(!grow, $"{ty.Name} 静水里越摇越大"); In(MathF.Abs(s.P.Roll) * 57.3, 0, 10, ty.Name); t.Go(600); In(MathF.Abs(s.P.Roll) * 57.3, 0, .15, $"{ty.Name} 十分钟以后还歪着（度）"); In(MathF.Abs(s.Way.RollV), 0, 5e-4, $"{ty.Name} 十分钟以后还在摇"); In(MathF.Abs(s.P.Pitch) * 57.3, 0, .1, $"{ty.Name} 纵倾"); Near(s.P.Y, s.H.Dr - s.F.Draft, .02, $"{ty.Name} 浮在水线上");
        }
        // 浪里：起伏不超过浪高，摇得有样子，不发散
        foreach (var (map, k, lo, hi) in new[] { ("t_open", "t_iowa", 0.0, 6.0), ("t_open", "t_flet", .3, 14), ("t_storm", "t_flet", 10, 45), ("t_storm", "t_74", 8, 45), ("t_storm", "t_iowa", 1, 20), ("t_open", "t_olym", 5, 32), ("t_storm", "t_pt", 8, 50) }) { var t = new Tank(map, 0, k); var s = t.S; float beam = SeaM.Compass(SeaDb.Get.Map[map].SwellFrom + 90); t.Helm(beam, 8); s.P.Dir = beam; double r2 = 0, p2 = 0; float max = 0, y = 0; int n = 0; t.Go(400, q => { if (t.B.Tick < 1000) return; r2 += q.P.Roll * q.P.Roll; p2 += q.P.Pitch * q.P.Pitch; max = MathF.Max(max, MathF.Abs(q.P.Roll)); y = MathF.Max(y, MathF.Abs(q.P.Y)); n++; }); Console.WriteLine($"    {map} 横浪 {Ty(k).Name}：横摇均方根 {Math.Sqrt(r2 / n) * 57.3:0.0} 度，最大 {max * 57.3:0.0}，纵摇 {Math.Sqrt(p2 / n) * 57.3:0.0}，起伏最大 {y:0.0} 米"); In(max * 57.3, lo, hi, $"{map} {Ty(k).Name} 横浪里最多摇几度"); In(y, 0, t.B.Env.Waves.Hs * 1.3, $"{map} {Ty(k).Name} 起伏"); }
    }

    static void RamT()
    {
        var b = Rammed("t_olym", "t_olym", 9.72f); In(b.v, 4.6, 5.05, "三列桨 5 米/秒正撞同类腰部，碰上那一刻"); In(b.mj, .2, .5, "撞掉的动能（兆焦）"); In(b.hole, .2, .7, "破口（平方米）"); Console.WriteLine($"    基准：三列桨 {b.v:0.0} 米/秒撞同类腰部，动能 {b.mj:0.00} 兆焦，破口 {b.hole:0.00} 平方米"); Ok(Rammed("t_olym", "t_olym", 3).hole == 0, "三节就撞穿了"); Ok(Rammed("t_olym", "t_olym", 9.72f, .3f, 25).hole < b.hole, "斜着擦比正撞还厉害");
        var c = Rammed("t_yash", "t_yash", 6); In(c.mj, 20, 50, "一万两千吨铁甲舰 6 节撞同类（兆焦；坎伯当号撞维多利亚号按船速重量算约三千万焦）"); In(c.hole, 6, 15, "破口（平方米；维多利亚号约 9.3，即 100 平方英尺）"); Ok(Rammed("t_74", "t_olym", 8).mj > .3f, "74 撞桨船"); In(Rammed("t_flet", "t_gato", 20).hole, 4, 30, "驱逐舰撞潜艇的破口");
        // 动量守恒：撞的前后（不算水的阻力）
        { var t = new Tank("t_calm", 0, "t_yash", "t_yash"); var x = t.B.Ships[0]; var y = t.B.Ships[1]; y.P.X = 0; y.P.Z = 0; y.P.Dir = 0; x.P.Dir = C.PI / 2; x.P.X = -(x.H.L * .5f + y.H.B * .5f + .2f); x.P.Z = 20; x.Way.V = 5; foreach (var q in t.B.Ships) q.A = new Axes(q.P); x.Vel = new Vector3(5, 0, 0); y.Vel = default; t.Open(); t.Go(.1f, touch: true); float px = (x.F.Mass * 1.05f * x.Way.V + y.F.Mass * 1.8f * y.Way.Side) / (x.F.Mass * 1.05f * 5); float n0 = t.Hits; Ok(t.Hits > 0, "没碰上"); In(Math.Abs(px), .96, 1.02, "撞完两船的动量（连带着动的水）对撞之前"); }
        // 擦过去扫断桨
        { var t = new Tank("t_calm", 0, "t_olym", "t_olym"); var x = t.B.Ships[0]; var y = t.B.Ships[1]; float off = x.H.B + 1; x.P.X = 0; x.P.Z = -40; y.P.X = off; y.P.Z = 40; t.Run(7, 0); t.Run(7, C.PI, 1); foreach (var q in t.B.Ships) q.A = new Axes(q.P); t.Open(); t.Go(30, touch: true); Console.WriteLine($"    擦舷：断桨 {string.Join("、", t.Harm.Where(h => h.K == HarmK.Oars).Select(h => MathF.Abs(h.A).ToString("0.00")))}"); var o = t.Harm.Where(h => h.K == HarmK.Oars).ToArray(); Ok(o.Length == 2, $"对着擦过去断了 {o.Length} 条船的桨，应当两条都断"); Ok(o.All(h => h.A > 0), "断的不是朝着对方的那一舷（左舷）"); In(o.Max(h => MathF.Abs(h.A)), .02, .75, "断了几成"); }
    }

    static void GroundT()
    {
        Sea("t_beach", 0, 0, 60, 0, 30, new LandPatch { K = 0, B = 90, D = 600, N = 0, L = 900, H = 5, W = 800, Slope = 60 }); Sea("t_rock", 0, 0, 60, 0, 60, new LandPatch { K = 1, X = 600, Z = 0, R = 150, N = 0, L = 900, H = 60, W = 200, Slope = 8 });
        (Tank t, SeaShip s, float at, float off) Beach(string map, string k, float kt, float sec) { var t = new Tank(3000, map, 0, [k]); var s = t.S; s.P.X = 0; s.P.Z = 0; t.Run(kt, C.PI / 2); s.A = new Axes(s.P); t.Go(sec, q => { if (!t.Ev.Any(e => e.T == EvT.Aground)) { q.Helm.Dir = C.PI / 2; q.Helm.Speed = kt * SeaC.Knot; q.Way.V = kt * SeaC.Knot; } else if (t.B.Tick % 20 == 0) { q.Plan.Dir = -C.PI / 2; q.Plan.Pace = SpeedP.Stop; t.M.Think(q, new SeaOut()); } }); float a = 0, f = 0; foreach (var e in t.Ev) { if (e.T == EvT.Aground && a == 0) a = e.Time; if (e.T == EvT.Afloat && f == 0) f = e.Time; } return (t, s, a, f); }
        var o = Beach("t_beach", "t_olym", 5, 900); Ok(o.at > 0, "桨船没冲上沙滩"); In(o.off - o.at, 10, 240, "桨船冲滩以后人下水推，几秒脱得了身"); var g = Beach("t_beach", "t_74", 2, 1800); Ok(g.at > 0, "74 没搁浅"); In(g.off - g.at, 60, 1500, "74 两节搁上沙底，倒帆、绞锚几秒脱身"); var c = Beach("t_beach", "t_74", 7, 1800); Ok(c.at > 0 && c.off == 0, "74 七节冲上沙底自己下来了（卡洛登号在阿布基尔搁了一整夜）"); var w = Beach("t_beach", "t_iowa", 20, 900); Ok(w.at > 0 && w.off == 0, $"衣阿华二十节冲滩还能自己下来（{w.off - w.at:0} 秒）"); Ok(w.s.Way.V == 0, "衣阿华没停住"); In(w.s.P.Y, .05, 6, "衣阿华船底抬起来几米"); var r = Beach("t_rock", "t_yash", 14, 200); Ok(r.at > 0, "八岛没触礁"); float hole = r.t.Harm.Where(h => h.K == HarmK.Hole).Sum(h => h.A); In(hole, .3, 60, "八岛十四节触礁撕开几平方米"); Ok(r.t.Harm.Where(h => h.K == HarmK.Hole).All(h => h.Arm == Weap.Sea && h.By < 0), "触礁的伤记到了别人头上"); Ok(!o.t.Harm.Any(h => h.K == HarmK.Hole), "沙滩把桨船划破了");
        Console.WriteLine($"    沙滩：桨船 {o.off - o.at:0} 秒下来，74 {(g.off > 0 ? (g.off - g.at).ToString("0") + " 秒" : "没下来")}，衣阿华一直搁着、抬高 {w.s.P.Y:0.0} 米；八岛十四节触礁破口 {hole:0.0} 平方米");
    }

    // 钩住的两条船
    static void Linked()
    {
        var t = new Tank("t_calm", 0, "t_74", "t_74"); var a = t.B.Ships[0]; var b = t.B.Ships[1]; a.P.X = 0; a.P.Z = 0; b.P.X = a.H.B + 4; b.P.Z = 6; t.Run(3, 0); t.Run(1, .15f, 1); foreach (var s in t.B.Ships) { s.A = new Axes(s.P); s.Way.Sail = s.SailTo = 0; s.Helm.Speed = 0; } var g = t.B.Sys.Guns; g.Links[0] = new Link { A = 0, B = 1, Pa = new Vector3(a.H.B * .5f, 1, 0), Pb = new Vector3(-b.H.B * .5f, 1, 0), Hold = 1 }; g.LinkN = 1; t.Open(); t.Go(120, touch: true);
        var pa = a.World(g.Links[0].Pa); var pb = b.World(g.Links[0].Pb); In(M0.Hyp(pa.X - pb.X, pa.Z - pb.Z), 0, 2.5, "钩住两分钟以后两边的钩点隔几米"); In((a.Vel - b.Vel).Length(), 0, .3, "两船相对速度"); In(MathF.Abs(M0.Wrap(a.P.Dir - b.P.Dir)), 0, .5, "两船差多少弧度"); In(MathF.Abs(a.Way.Turn - b.Way.Turn), 0, .01, "转得不一样快"); Ok(!t.Harm.Any(h => h.K == HarmK.Hole), "靠帮把船撞漏了");
        // 一条想跑也跑不掉
        b.SailTo = b.Way.Sail = 1; t.Wind = new Vector3(0, 0, 8); t.Helm(0, 9, 1); t.Go(120, touch: true); pa = a.World(g.Links[0].Pa); pb = b.World(g.Links[0].Pb); In(M0.Hyp(pa.X - pb.X, pa.Z - pb.Z), 0, 6, "一条挂满帆想跑，钩点隔几米"); In((a.Vel - b.Vel).Length(), 0, .8, "拖着一起走"); g.LinkN = 0; t.Go(120, touch: true); Ok(a.To(b) > a.H.L * .5f, "松了钩还跑不开"); g.LinkN = 0;
    }

    // 引水员
    static void Pilot()
    {
        // 想去上风：贴着风走，离风 66 到 72 度，不是正对着风
        { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -14 * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P.Dir = 1.4f; s.Way.V = 2; t.M.Start(); s.Plan.Dir = .2f; while (!t.B.Due(0, SeaC.CaptainEvery)) t.B.Tick++; t.M.Think(s, new SeaOut()); In(M0.Wrap(s.Helm.Dir) * 57.3, 62, 74, "想去上风时的舵令离风几度"); s.Plan.Dir = -.3f; t.M.Think(s, new SeaOut()); Ok(s.Helm.Dir > 0, "目标刚偏到另一边就换舷"); s.Plan.Dir = -.8f; t.M.Think(s, new SeaOut()); Ok(s.Tack == -1, "目标偏过去很多还不换舷"); }
        // 船速不够时从 +1.3 到 −1.3：先往下风转（网页版的兜法）
        { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -7 * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P.Dir = 1.3f; s.Way.V = .4f; t.M.Start(); s.Plan.Dir = -1.3f; while (!t.B.Due(0, SeaC.CaptainEvery)) t.B.Tick++; t.M.Think(s, new SeaOut()); Near(M0.Wrap(s.Helm.Dir - s.P.Dir), 1.2, .02, "掉头先往下风转，舵令比船头多几弧度"); }
        // 引水员说能顶风掉头的，就真转得过去
        { int can = 0, not = 0; foreach (float kt in new[] { 7f, 9, 12, 16, 22, 30 }) foreach (float sec in new[] { 60f, 200, 600 }) { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -kt * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P.Dir = 1.2f; s.Way.Sail = s.SailTo = 1; s.Way.Brace = .64f; t.M.Start(); t.Helm(1.2f, 30); t.Go(sec); if (!t.M.CanTack(s, 1.2f)) { not++; continue; } can++; float T = 0, d = 0; t.Helm(-1.2f, 30); t.Go(900, k => { T += SeaC.DT; if (d == 0 && k.P.Dir < -.9f) d = T; }); In(d, 40, 600, $"{kt} 节风、起步 {sec} 秒以后顶风掉头（秒）"); } Console.WriteLine($"    顶风掉头：说能的 {can} 种，说不能的 {not} 种"); }
        // 真的赶到上风去：四公里外正上风的一点
        { var t = new Tank("t_calm", 0, "t_74"); t.Wind = new Vector3(0, 0, -16 * SeaC.Knot); t.B.Wind = t.Wind; var s = t.S; s.P = s.P with { X = 0, Z = 0, Dir = 1.2f }; s.Way.V = 2; t.M.Start(); s.Way.Sail = s.SailTo = 1; s.Plan.Speed = 9; int tacks = 0, was = s.Tack; float T = 0; t.Go(5400, q => { q.Plan.Dir = SeaM.Head(q.P.X, q.P.Z, 0, 2500); if (T == 0 && q.P.Z > 2400) T = t.B.T; if (q.Tack != was) { was = q.Tack; if (T == 0) tacks++; } }, think: true); In(T, 1500, 5400, "抢风赶到正上风两公里半（秒）"); Console.WriteLine($"    16 节风抢风往上风走 2.4 公里用 {T / 60:0} 分钟，换舷 {tacks} 次"); }
        // 对头开过来：两秒内往同一侧（右）让，六十秒内碰不上
        foreach (var (k, kt, far) in new[] { ("t_olym", 5.5f, 200f), ("t_74", 5f, 200f), ("t_yash", 15f, 800f), ("t_iowa", 28f, 1800f), ("t_flet", 30f, 800f), ("t_pt", 35f, 400f) })
        {
            var t = new Tank("t_flat", 0, k, k); t.Wind = new Vector3(-6, 0, 0); t.B.Wind = t.Wind; var x = t.B.Ships[0]; var y = t.B.Ships[1]; float gap = far + x.H.L; x.P.Z = -gap / 2; y.P.Z = gap / 2; t.Run(kt, 0); t.Run(kt, C.PI, 1); x.Plan.Dir = 0; y.Plan.Dir = C.PI; foreach (var q in t.B.Ships) { q.Plan.Pace = SpeedP.Auto; q.Plan.Speed = kt * SeaC.Knot; q.Way.Brace = q.P.Dir > 1 ? .64f : -.64f; } t.Open(); float d2 = 0, e2 = 0, min = 1e9f; t.Go(60, q => { if (q.Id == 1 && t.B.Tick <= 20) { d2 = M0.Wrap(x.Helm.Dir); e2 = M0.Wrap(y.Helm.Dir - C.PI); } min = MathF.Min(min, x.To(y)); }, think: true, touch: true); Ok(d2 != 0 && d2 * e2 > 0, $"{Ty(k).Name} 对开，两秒后舵令 {d2 * 57:0} 和 {e2 * 57:0} 度，应当往同一侧让"); Ok(!t.Ev.Any(e => e.T is EvT.Bump or EvT.Ram), $"{Ty(k).Name} 对开还是碰上了，最近 {min:0} 米");
        }
        // 两支友军保持各自队形，按当前速度会在 60 秒后垂直交叉。小舰要提早动舵或减速，随后两舰都应通过。
        foreach (int sign in new[] { -1, 1 })
        {
            var t = new Tank("t_calm", 0, "t_nim", "t_flet"); t.B.Fac[1].Team = t.B.Fac[0].Team;
            var carrier = t.S; var escort = t.B.Ships[1]; float due = 60, first = 1e9f;
            t.Run(24, 0).Run(28, sign * C.PI / 2, 1); carrier.P.Z = -due * carrier.Way.V; escort.P.X = -sign * due * escort.Way.V;
            foreach (var q in t.B.Ships)
            {
                q.Plan.Act = Act.Follow; q.Plan.Pace = SpeedP.Auto; q.Plan.Range = 0;
                q.Plan.Dir = q.Wish = q.P.Dir; q.Plan.Speed = q.WishV = q.Way.V;
            }
            t.Open();
            t.Go(150, q =>
            {
                if (q == escort && (MathF.Abs(M0.Wrap(q.Helm.Dir - q.Plan.Dir)) > .05f || q.Helm.Speed < q.Plan.Speed * .9f)) first = MathF.Min(first, t.B.T);
            }, think: true, touch: true);
            Ok(first < due / 2, $"跟队交叉 {sign}，护航舰第 {first:0.#} 秒才让路");
            Ok(!t.Ev.Any(e => e.T is EvT.Bump or EvT.Ram), $"跟队交叉 {sign}，相撞");
            Ok(carrier.P.Z > 0 && escort.P.X * sign > 0, $"跟队交叉 {sign}，未通过");
        }
        // 停车优先于补位
        {
            var t = new Tank("t_calm", 0, "t_iowa", "t_iowa", "t_pt"); var q = t.B.Ships[1];
            t.Run(18, 0).Run(18, 0, 1); q.P.Z = -1200; t.B.Ships[2].P.X = 8000;
            q.Plan.Act = Act.Follow; q.Plan.Mate = 0; q.Plan.Range = 200; q.Plan.Pace = SpeedP.Stop;
            t.Open(); t.Go(2, think: true); Near(q.Helm.Speed, 0, .01, "跟队时明确停车应覆盖追赶航速");
        }
        // 挤在一起乱走：很少碰
        foreach (var (k, kt, most) in new[] { ("t_olym", 5.5f, 1), ("t_74", 6f, 2), ("t_yash", 13f, 2), ("t_flet", 25f, 2), ("t_iowa", 25f, 2) }) { int n = 0; for (uint i = 1; i <= 4; i++) n += Crowd(k, kt, 6, 600, i).n; Ok(n <= most, $"六条{Ty(k).Name}在十四个船长见方里走四十分钟碰了 {n} 次"); }
        // 跟队：六条船一列，先直走再转八个罗经点
        foreach (var (k, kt, gap) in new[] { ("t_74", 5f, 120f), ("t_yash", 12f, 250f), ("t_flet", 22f, 250f), ("t_olym", 4.5f, 40f) })
        {
            var t = new Tank("t_flat", 0, [.. Enumerable.Repeat(k, 6)]); t.Wind = new Vector3(-9, 0, -4); t.B.Wind = t.Wind; for (int i = 0; i < 6; i++) { var s = t.B.Ships[i]; s.P.X = 0; s.P.Z = -i * (gap + s.H.L); t.Run(kt, 0, i); s.Way.Brace = -.6f; s.Plan.Pace = SpeedP.Auto; s.Plan.Dir = 0; s.Plan.Speed = kt * SeaC.Knot; if (i > 0) { s.Plan.Act = Act.Follow; s.Plan.Mate = i - 1; s.Plan.Range = gap; } } t.Open(); t.Go(400, think: true, touch: true); (float e, float x) Err() { float e = 0, x = 0; for (int i = 1; i < 6; i++) { var s = t.B.Ships[i]; var l = t.B.Ships[i - 1]; float g = s.To(l) - s.H.L; e = MathF.Max(e, MathF.Abs(g - gap)); var q = l.A.Local(new Vector3(s.P.X, 0, s.P.Z)); x = MathF.Max(x, MathF.Abs(q.X)); } return (e, x); }
            var a = Err(); In(a.e / (gap + t.S.H.L), 0, .4, $"{Ty(k).Name} 纵列直走，间距差几成"); In(a.x / t.S.H.L, 0, 1.2, $"{Ty(k).Name} 纵列直走，偏离几个船长"); t.S.Plan.Dir = -C.PI / 2; var turn = new Vector2[6]; t.Go(k == "t_74" ? 2000 : 700, q => { if (turn[q.Id] == default && M0.Wrap(q.P.Dir + C.PI / 4) < 0) turn[q.Id] = new Vector2(q.P.X, q.P.Z); }, think: true, touch: true); a = Err(); In(turn.Max(q => (q - turn[0]).Length()) / t.S.H.L / 5, 0, k == "t_74" ? 1.1 : k == "t_olym" ? .5 : .35, $"{Ty(k).Name} 依次转向，后一条比前一条转弯的地方差几个船长"); Console.WriteLine($"    {Ty(k).Name} 依次转向，各船转到一半的地方（船长）：{string.Join(' ', turn.Select(q => $"({(q.X - turn[0].X) / t.S.H.L:0.0},{(q.Y - turn[0].Y) / t.S.H.L:0.0})"))}"); In(a.e / (gap + t.S.H.L), 0, .6, $"{Ty(k).Name} 转弯以后间距差几成"); Ok(t.B.Ships.All(s => MathF.Abs(M0.Wrap(s.P.Dir + C.PI / 2)) < .5f), $"{Ty(k).Name} 转弯以后有船没跟上：{string.Join(' ', t.B.Ships.Select(s => (s.P.Dir * 57).ToString("0")))}"); Ok(!t.Ev.Any(e => e.T is EvT.Bump or EvT.Ram), $"{Ty(k).Name} 纵列里自己人碰了");
        }
        // 快出战场了自己往回拨；玩家开的不管
        { var t = new Tank(3000, "t_calm", 0, ["t_yash"]); var s = t.S; s.P.X = 0; s.P.Z = 2400; t.Run(12, 0); s.Plan.ByPlayer = false; s.Plan.Pace = SpeedP.Auto; s.Plan.Speed = 6; s.Plan.Dir = 0; t.Open(); t.Go(600, think: true); Ok(M0.Hyp(s.P.X, s.P.Z) < 3000, $"跑到 {M0.Hyp(s.P.X, s.P.Z):0} 米外去了，战场半径 3000"); }
    }

    // 101 张真海图：放得下、走得通、不搁浅
    static void Charts()
    {
        Setup(); var shallow = new List<string>(); foreach (var line in Lines) { var (d, r, era, at) = Ref(line); var m = new SeaMap(d, r); var t = Ty(ShipFor(era, 0)); for (int i = 1; i <= 2; i++) if (m.Depth(at[i].x, at[i].z) < 1.5f * t.Dr + 1) shallow.Add($"{d.Key} {(i == 1 ? "一方" : "二方")}中心水深 {m.Depth(at[i].x, at[i].z):0.0} 米（{t.Name} 要 {1.5f * t.Dr + 1:0.0}）"); } foreach (var s in shallow) Console.WriteLine("    偏浅：" + s); Voyage();
    }
}
