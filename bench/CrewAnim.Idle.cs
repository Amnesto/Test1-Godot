using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Era.Bench;

// 带手枪的人（炮组、机枪组、军官、下了车的乘员）手枪收着、两手空着的时候：跪着歇、蹲着歇、翻弹药箱、手搭凉棚看、按着钢盔低头、站着歇、趴着，还有空手走跑
public static partial class CrewAnim
{
    // 从现成的一段借身子和腿，头和手另给（没给的手照旧）
    static ClipData Regrip(string from, Func<float, Pz, Pz> up, float dur = 0, float fps = 0, bool keep = false)
    {
        var src = Get(from); var c = _an.Clips[from]; float T = dur > 0 ? dur : c.T; int n = fps > 0 ? (int)MathF.Round(T * fps) : src.Length; var L = new List<Frm>(); var Q = new List<Pz>(); for (int k = 0; k < n; k++)
        {
            float ph = k / (float)n; var f = src[(int)(ph * src.Length) % src.Length].Copy(); var p = up(ph, new Pz()); f.R[Head] = M3.Euler(p.Head.X, p.Head.Y, p.Head.Z) * f.R[Head]; f.R[Neck] = M3.Slerp(f.R[2], f.R[Head], .5f); if (p.H[0].On) f.R[5] = f.R[2] * M3.Euler(p.ClL.X, p.ClL.Y, p.ClL.Z); if (p.H[1].On) f.R[9] = f.R[2] * M3.Euler(p.ClR.X, p.ClR.Y, p.ClR.Z); Chain(f); L.Add(f); Q.Add(p);
        }
        Wrists(L, Q, c.Loop == 1); if (!keep) foreach (var f in L) f.R[Wpn] = default; return new ClipData { N = n, Loop = c.Loop, V = c.V, T = T, Raw = Encode(L) };
    }
    static Grip Ls(int s, float x, float y, float z) => Hd(s * x, y, z, V(-s * .25f, .1f, 1), V(-s * .05f, -1, .15f), V(s * .25f, 0, -1));                // 垂着的手：拇指朝前，手指朝下
    static Grip Flat(int s, float x, float y, float z, float fwd = 1) => Hd(s * x, y, z, V(-s, 0, -.2f), V(-s * .25f, -.12f, fwd), V(s * .8f, -.1f, -.7f)); // 手心朝下搭着、撑着

    static Grip Lay(int s, float x, float y, float z) => Hd(s * x, y, z, V(-s, 0, -.2f), V(-s * .1f, -.35f, 1), V(s * .3f, -.8f, -.7f)) with { Fx = .5f };   // 搭在膝盖上，胳膊肘垂着
    // 手放在头上、下巴下面：off 从头的转轴量，跟着头一起转
    static Grip Onh(Pz p, int s, Vector3 off, Vector3 ax, Vector3 fd, Vector3 po) { var h = M3.Euler(p.Head.X, p.Head.Y, p.Head.Z); var q = RJ[Neck] + M3.Slerp(M3.Id, h, .5f) * (RJ[Head] - RJ[Neck]) + h * off; return new Grip { On = true, C = true, P = q, Ax = h * ax, Fd = h * fd, Po = po, Fx = 1 }; }

    static void Idle()
    {
        // ---- 单膝跪着 ----
        // 两只前臂搭在支起来的左膝上，右手握着左手腕，左右看看
        var a = Kneel(); a.Hip = V(-.02f, .47f, -.12f); a.HipR = V(-10, 8, 0); a.SpR = V(6, 24, 0); a.Head = V(0, 2, 0); a.H[0] = Hd(.13f, .50f, .47f, V(-1, .1f, -.1f), V(-.2f, -1, .5f), V(.8f, -.3f, -.5f)); a.H[1] = Hd(.07f, .585f, .38f, V(.3f, .5f, .8f), V(1, -.35f, .2f), V(-1, -.5f, -.1f));
        _new["fkA"] = Key([(0, a), (1.1f, Do(a, p => { p.Head = V(26, 0, 0); p.SpR += V(5, -2, 0); })), (2.3f, Do(a, p => { p.Head = V(31, 3, 0); p.SpR += V(6, 0, 1); })), (3.2f, Do(a, p => { p.Head = V(-4, 9, 0); p.SpR.Y += 3; })), (4.1f, Do(a, p => { p.Head = V(-32, 0, 0); p.SpR += V(-6, -2, 0); p.Hip.X -= .012f; })), (5.3f, Do(a, p => { p.Head = V(-22, -3, 0); p.SpR += V(-5, -4, 0); })), (6.4f, a)], 6.4f, true, 7, .16f, .8f, 1); _new["fkM"] = Mirrored(_new["fkA"]);
        // 坐在脚跟上歇着：两手搁在大腿上，身子往后靠一点，动动肩膀
        var h = Kneel(); h.Hip = V(-.05f, .33f, -.24f); h.HipR = V(-8, -4, 0); h.SpR = V(4, 14, 0); h.Head = V(4, 4, 0); h.F[1] = new(-.13f, .028f, -.36f, -20, 62) { Ku = -.4f }; h.H[0] = Lay(1, .13f, .53f, .30f); h.H[1] = Lay(-1, .17f, .32f, .10f);
        _new["fkH"] = Key([(0, h), (1.4f, Do(h, p => { p.Head = V(-20, -2, 0); p.SpR += V(-5, -3, 0); })), (2.6f, Do(h, p => { p.Head = V(-14, 2, 0); p.SpR += V(-3, -5, 2); p.Hip.X += .02f; })), (3.6f, Do(h, p => { p.Head = V(6, 20, 0); p.SpR.Y += 5; })), (4.6f, Do(h, p => { p.Head = V(24, 2, 0); p.SpR += V(5, -2, -1); })), (5.8f, h)], 5.8f, true, 7, .16f, .8f, 1); _new["fhM"] = Mirrored(_new["fkH"]);
        // 翻面前的弹药箱（箱子在右膝前头，由机器部件画，位置见 Guns.cs 的 Ammo）：扶着箱沿，伸手进去理一理，提出一截看看，抬头望一眼
        var b = Kneel(); b.Hip = V(-.03f, .44f, -.10f); b.HipR = V(-4, 16, 0); b.SpR = V(-2, 27, 0); b.Head = V(-6, 38, 0); Grip Bl(float x, float y, float z) => Hd(x, y, z, V(-.2f, .5f, .8f), V(-.7f, -.6f, .4f), V(1, -.1f, -.4f)); Grip Br(float x, float y, float z) => Hd(x, y, z, V(.2f, .5f, .8f), V(.5f, -.7f, .4f), V(-1, -.1f, -.4f)); b.H[0] = Bl(.0f, .27f, .50f); b.H[1] = Br(-.33f, .27f, .50f);
        var b1 = Do(b, p => p.H[1] = Br(-.20f, .27f, .52f)); var b2 = Do(b, p => { p.H[1] = Br(-.17f, .43f, .44f); p.H[0] = Bl(-.03f, .42f, .44f); p.SpR.Y -= 6; p.Head = V(-4, 32, 0); });
        _new["fkB"] = Key([(0, b), (.7f, b1), (1.2f, Do(b1, p => { p.H[1].P += V(.05f, -.01f, .01f); p.SpR.Y += 2; })), (1.7f, b1), (2.4f, b2), (3.1f, Do(b2, p => { p.H[1].P += V(-.03f, .02f, 0); p.Head.X -= 3; })), (3.7f, b2), (4.4f, b), (5.2f, Do(b, p => { p.Head = V(-22, 0, 0); p.SpR += V(-4, -9, 0); })), (6.1f, Do(b, p => { p.Head = V(8, 0, 0); p.SpR += V(2, -9, 0); })), (7, b)], 7, true, 8, .10f, .7f, .8f);
        // 手搭凉棚往前看，慢慢扫过去；另一只手扶着膝盖
        var s = Kneel(); s.Hip = V(-.02f, .50f, -.10f); s.HipR = V(-8, 5, 0); s.SpR = V(8, 6, 0); s.HeadChest = true; s.Head = V(0, -2, 0); void Sh(Pz p) => p.H[1] = Onh(p, 1, V(-.03f, .135f, .185f), V(-.1f, .25f, -1), V(1, .12f, .1f), V(-1, -.15f, .1f)); Sh(s); s.H[0] = Lay(1, .13f, .585f, .29f);
        _new["fkS"] = Key([(0, s), (1.5f, Do(s, p => { p.SpR.X += 13; p.Head.X += 5; Sh(p); })), (2.8f, Do(s, p => { p.SpR += V(15, 3, 0); p.Head.X += 6; Sh(p); })), (4.6f, Do(s, p => { p.SpR.X -= 14; p.Head.X -= 5; Sh(p); })), (6, Do(s, p => { p.SpR += V(-15, 3, 0); p.Head.X -= 7; Sh(p); })), (7.4f, s)], 7.4f, true, 6, .2f, .8f, .8f);
        // 挨打的时候：身子压到膝盖上，右手按着钢盔，左手撑着地，隔一会儿缩一下、抬眼瞄一下
        var d = Kneel(); d.Hip = V(-.02f, .38f, -.14f); d.HipR = V(-6, 26, 0); d.SpR = V(2, 34, 0); d.HeadChest = true; d.Head = V(0, 10, 0); d.F[1] = new(-.14f, .028f, -.42f, -26, 62) { Ku = -1.2f }; Pz Hm(Pz p) { p.H[1] = Onh(p, 1, V(-.025f, .205f, -.03f), V(0, .1f, -1), V(1, .30f, .15f), V(-1, -.3f, .5f)); return p; } Hm(d); d.H[0] = Flat(1, .27f, .045f, .36f);
        _new["fdk"] = Key([(0, d), (1.0f, Hm(Do(d, p => { p.SpR.Y += 3; p.Head.Y += 4; }))), (1.5f, Hm(Do(d, p => { p.Hip.Y -= .03f; p.SpR.Y += 7; p.Head.Y += 7; }))), (2.1f, Hm(Do(d, p => p.SpR.Y += 2))), (3.1f, Hm(Do(d, p => { p.SpR += V(8, -9, 0); p.Head = V(8, -12, 0); }))), (3.8f, Hm(Do(d, p => { p.SpR += V(10, -8, 0); p.Head = V(12, -10, 0); }))), (4.5f, Hm(Do(d, p => { p.SpR.Y += 5; p.Head.Y += 5; }))), (5.4f, d)], 5.4f, true, 8, .09f, .7f, .7f); _new["fdM"] = Mirrored(_new["fdk"]);
        // 蹲在脚跟上，前臂搁在大腿上，两手垂在膝盖中间
        var q = new Pz { Hip = V(0, .27f, -.20f), HipR = V(0, 14, 0), SpR = V(0, 26, 0), Head = V(2, 4, 0) }; q.F[0] = new(.15f, .012f, .06f, 18, 8) { Kn = 8 }; q.F[1] = new(-.15f, .022f, .01f, -18, 14) { Kn = 8 }; q.H[0] = Hd(.05f, .40f, .37f, V(-1, .4f, .2f), V(-.4f, -.8f, .6f), V(1, -.1f, -.3f)); q.H[1] = Hd(-.06f, .43f, .36f, V(1, .4f, .2f), V(.5f, -.7f, .6f), V(-1, -.1f, -.3f));
        _new["fsq"] = Key([(0, q), (1.3f, Do(q, p => { p.Head = V(22, 0, 0); p.SpR += V(5, -2, 0); })), (2.5f, Do(q, p => { p.Head = V(28, 5, 0); p.SpR += V(6, 0, 1); p.Hip.X += .015f; })), (3.4f, Do(q, p => { p.Head = V(4, 22, 0); p.SpR.Y += 4; })), (4.2f, Do(q, p => { p.Head = V(-2, 24, 0); p.SpR.Y += 4; p.H[1].P += V(.02f, .02f, 0); })), (5.2f, Do(q, p => { p.Head = V(-24, 0, 0); p.SpR += V(-5, -3, 0); p.Hip.X -= .015f; })), (6.6f, q)], 6.6f, true, 7, .16f, .8f, 1); _new["fqM"] = Mirrored(_new["fsq"]);

        // ---- 站着 ----
        // 垂着手，重心从一条腿换到另一条腿
        Pz St(float w, Action<Pz> f = null) { var p = new Pz { Hip = V(.035f * w, .893f - .004f * MathF.Abs(w), 0), HipR = V(-3 * w, 1, -3.2f * w), SpR = V(3 * w, 3, 4.2f * w), Head = V(0, 3, 0) }; p.F[0] = new(.125f, 0, .03f, 16, 0); p.F[1] = new(-.125f, 0, -.05f, -16, 0); p.H[0] = Ls(1, .225f + .03f * w, .745f - .010f * w, .04f); p.H[1] = Ls(-1, .225f - .03f * w, .745f + .010f * w, .03f); f?.Invoke(p); return p; }
        _new["fst"] = Key([(0, St(1)), (1.3f, St(1, p => { p.Head = V(24, 2, 0); p.SpR.X += 5; })), (2.6f, St(.9f, p => { p.Head = V(18, 4, 0); p.SpR.X += 4; })), (3.5f, St(-.9f, p => p.Head = V(-4, 10, 0))), (4.8f, St(-1, p => { p.Head = V(-26, 1, 0); p.SpR.X -= 5; })), (6.0f, St(-1, p => { p.Head = V(-12, 4, 0); p.SpR.X -= 3; })), (7.0f, St(.9f, p => p.Head = V(2, 8, 0))), (7.6f, St(1))], 7.6f, true, 6, .2f, .8f, 1); _new["fsM"] = Mirrored(_new["fst"]);
        // 两手在身前交握，搁在皮带扣下面
        Pz Bk(float w, Action<Pz> f = null) => St(w, p => { p.H[1] = Hd(-.02f + .03f * w, .905f, .185f, V(.45f, .8f, .25f), V(.85f, -.5f, .1f), V(-1, -.6f, -.5f)); p.H[0] = Hd(.045f + .03f * w, .895f, .20f, V(-.45f, .8f, .25f), V(-.85f, -.5f, .1f), V(1, -.6f, -.5f)); f?.Invoke(p); });
        _new["fbl"] = Key([(0, Bk(-1)), (1.4f, Bk(-1, p => { p.Head = V(-22, 0, 0); p.SpR.X -= 5; })), (2.7f, Bk(-.8f, p => { p.Head = V(-6, 14, 0); p.SpR.Y += 2; })), (3.8f, Bk(.9f, p => { p.Head = V(12, 3, 0); p.SpR.X += 3; })), (5.2f, Bk(1, p => { p.Head = V(28, 0, 0); p.SpR.X += 6; })), (6.4f, Bk(-.8f, p => p.Head = V(4, 5, 0))), (7, Bk(-1))], 7, true, 6, .2f, .8f, 1);
        // 站着，抬起两手把钢盔带子紧一紧，再放下
        Pz Hs(float dx, float dy) => St(.4f, p => { p.HeadChest = true; p.Head = V(0, -4, 0); p.H[1] = Onh(p, 1, V(-.05f + dx, -.075f + dy, .105f), V(.3f, .5f, -.6f), V(.6f, .7f, .15f), V(-.7f, -1, .1f)); p.H[0] = Onh(p, 0, V(.05f + dx, -.075f + dy, .105f), V(-.3f, .5f, -.6f), V(-.6f, .7f, .15f), V(.7f, -1, .1f)); }); Pz Hc(float w, Vector3 hd) => St(w, p => { p.HeadChest = true; p.Head = hd; });
        _new["fhs"] = Key([(0, Hc(.8f, V(0, 0, 0))), (1.2f, Hc(.9f, V(16, 0, 0))), (2.0f, Hc(.5f, V(4, 2, 0))), (2.75f, Hs(0, 0)), (3.15f, Hs(.012f, -.012f)), (3.5f, Hs(-.010f, .004f)), (3.9f, Hs(.004f, -.010f)), (4.2f, Hs(0, 0)), (5.1f, Hc(-.6f, V(-4, 6, 0))), (6.2f, Hc(-1, V(-20, 0, 0))), (7.2f, Hc(.4f, V(-4, 2, 0))), (7.8f, Hc(.8f, V(0, 0, 0)))], 7.8f, true, 8, .11f, .75f, .9f);

        // ---- 趴着：前臂贴地，两手按在下巴前头的地上 ----
        _new["fpr"] = Regrip("pidle", (ph, p) => { p.Head = V(17 * Sn(ph), 2 * Cs(2 * ph), 0); p.H[0] = Flat(1, .10f, .035f, PrZ, .5f); p.H[1] = Flat(-1, .13f, .035f, PrZ - .05f, .5f); return p; }, 5.6f, 7);

        // ---- 空手走、跑：胳膊自然摆，跟迈出去的腿反着来 ----
        Grip Sw(int k, float ph, float y0, float dy, float z0, float az, float x, float fz) { float c = k == 0 ? -Cs(ph) : Cs(ph); return Hd((k == 0 ? 1 : -1) * (x - .03f * c), y0 + dy * MathF.Max(-.3f, c), z0 + az * c, V((k == 0 ? -1 : 1) * .2f, .45f, 1), V((k == 0 ? -1 : 1) * .15f, -1 + fz, .25f + fz), V((k == 0 ? 1 : -1) * .35f, -.1f, -1), true); }
        Func<float, Pz, Pz> Arms(float y0, float dy, float z0, float az, float x, float fz) => (ph, p) => { p.H[0] = Sw(0, ph, y0, dy, z0, az, x, fz); p.H[1] = Sw(1, ph, y0, dy, z0, az, x, fz); return p; };
        _new["fwk"] = Gait("walk", Arms(.82f, .04f, .06f, .14f, .245f, .06f), 0, 1); _new["fjg"] = Gait("jog", Arms(1.09f, .09f, .10f, .19f, .25f, .75f), 0, 5); _new["frn"] = Gait("run", Arms(1.12f, .12f, .10f, .22f, .25f, .8f), 0, 7); _new["fcr"] = Gait("crun", Arms(1.04f, .06f, .14f, .17f, .27f, .6f), 0, 3);
        foreach (var (n, o) in new[] { ("fsL", "sideL"), ("fsR", "sideR"), ("fbk", "back") }) _new[n] = Gait(o, (ph, p) => { p.H[0] = Ls(1, .245f, .765f, .05f + .04f * Sn(ph)); p.H[1] = Ls(-1, .245f, .765f, .05f - .04f * Sn(ph)); return p; });
        // 刚打完、换弹匣，手枪还握在右手里：左手不叉腰，站着垂下来，跪着搭在膝盖上
        _new["fiS"] = Regrip("sidle", (ph, p) => { p.H[0] = Ls(1, .245f, .76f, .05f); return p; }, keep: true); _new["fiK"] = Regrip("kidle", (ph, p) => { p.H[0] = Lay(1, .13f, .57f, .26f); return p; }, keep: true);
        // 挥手叫人：原来那段左手叉着腰，换成垂着
        _new["fwv"] = Regrip("wave", (ph, p) => { p.H[0] = Ls(1, .245f, .765f, .04f); return p; });
    }
    const float PrZ = .48f;
}
