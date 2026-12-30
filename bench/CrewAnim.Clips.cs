using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Era.Bench;

// 动作本身。坐标是人自己的：左 +x、前 +z、脚底 y = 0，米；角度是度。
public static partial class CrewAnim
{
    static readonly SortedDictionary<string, ClipData> _new = new(StringComparer.Ordinal); static float Sn(float x) => MathF.Sin(MathF.Tau * x); static float Cs(float x) => MathF.Cos(MathF.Tau * x);

    // ---- 抬枪、扛枪。这几个数要和 src/View/Rig/Guns.cs 里摆枪的一样 ----
    // 两个人一左一右抬着：人在枪的左右 .44 米，靠里那只手提着枪架，手离地 .68 米；枪架着放在地上时手在 .42 米高。一个人扛在右肩
    const float Hx = .34f, Hy = .68f, Hz = .05f, Low = .42f;
    static Grip Lug(float y, float z = Hz) => Hd(-Hx, y, z, V(.15f, .1f, 1), V(.25f, -1, 0), V(-.55f, .1f, -1));                                   // 提着：拳头朝前，手指朝下
    static Grip Free(float x, float y, float z) => Hd(x, y, z, V(-.1f, .35f, 1), V(.05f, -1, .25f), V(.55f, -.1f, -1), true);                       // 空着的左手
    static void Carry()
    {
        float Bob(float ph) => .012f * Cs(2 * ph - .12f);
        // 走：身子往外歪，外边那只手张开找平衡
        var w = Gait("walk", (ph, p) => { p.H[1] = Lug(Hy + Bob(ph)); p.H[0] = Free(.345f, .90f, .06f - .13f * Cs(ph)); p.ClR = V(0, 0, -7); p.ClL = V(0, 0, -3); p.Head = V(-4, 0, 3); return p; }, .035f, 7, 9, 3, 1.35f); _new["cyRw"] = w; _new["cyLw"] = Mirrored(w);
        // 快走小跑：弯着腰，步子短
        w = Gait("jog", (ph, p) => { p.H[1] = Lug(Hy + 1.3f * Bob(ph)); p.H[0] = Free(.335f, 1.0f, .12f - .15f * Cs(ph)); p.ClR = V(0, 0, -8); p.Head = V(-4, 0, 3); return p; }, .06f, 13, 9, 3, 2.2f); _new["cyRj"] = w; _new["cyLj"] = Mirrored(w);
        // 猫着腰
        w = Gait("crun", (ph, p) => { p.H[1] = Lug(Hy - .06f + 1.3f * Bob(ph)); p.H[0] = Free(.335f, 1.0f, .12f - .15f * Cs(ph)); p.ClR = V(0, 0, -6); p.Head = V(-4, 0, 3); return p; }, .0f, 0, 7, 3, 2.2f); _new["cyRc"] = w; _new["cyLc"] = Mirrored(w);
    }
    // 扛在右肩：枪的转轴搁在 ShP 这儿，架子折起来朝后
    static readonly Vector3 ShP = new(-.21f, 1.40f, -.02f);
    static Grip Up1(float dy, float dz = 0) => Hd(-.215f, 1.345f + dy, .27f + dz, V(.15f, .1f, 1), V(.75f, .65f, 0), V(-1, -.9f, .15f));
    static void Shoulder()
    {
        float Bob(float ph) => .014f * Cs(2 * ph - .12f);
        _new["shw"] = Gait("walk", (ph, p) => { p.H[1] = Up1(Bob(ph)); p.H[0] = Free(.255f, .86f, .06f - .17f * Cs(ph)); p.ClR = V(0, 0, 9); p.Head = V(8, 2, 5); return p; }, .035f, 5, 4, -3, 1.35f);
        _new["shj"] = Gait("jog", (ph, p) => { p.H[1] = Up1(-.11f + 1.4f * Bob(ph), .05f); p.H[0] = Free(.285f, 1.0f, .13f - .17f * Cs(ph)); p.ClR = V(0, 0, 9); p.Head = V(8, 0, 5); return p; }, .06f, 8, 4, -3, 2.2f);
        // 从地上抱起来放到肩上；倒着放就是卸下来。枪在地上时在身前 .6 米
        Vector3 At(float q, Vector3 g) { float k = q * q * (3 - 2 * q); var o = Vector3.Lerp(V(0, 0, .60f), ShP - V(0, .60f, 0) + V(0, -.04f, 0), k) + V(0, 0, .16f * 4 * k * (1 - k)); return o + g; }
        Grip R(float q) { var a = At(q, V(-.03f, .53f, .27f)); return Hd(a.X, a.Y, a.Z, V(.15f, .1f, 1), Vector3.Lerp(V(.9f, .1f, .1f), V(.75f, .65f, 0), q), V(-1, -.9f, .1f)); }
        Grip L(float q) { var a = At(q, V(.06f, .50f, .06f)); return Hd(a.X, a.Y, a.Z, V(0, .3f, 1), V(-.9f, .3f, .1f), V(1, -.8f, -.1f)); }
        var k0 = new Pz { Hip = V(0, .47f, -.02f), HipR = V(0, 38, 0), SpR = V(0, 24, 0), Head = V(0, 26, 0) }; k0.F[0] = new(.17f, 0, .16f, 14, 0); k0.F[1] = new(-.17f, 0, -.14f, -22, 14); var k1 = new Pz { Hip = V(0, .74f, -.03f), HipR = V(0, 14, 0), SpR = V(4, 10, 0), Head = V(0, 14, 0) }; k1.F[0] = new(.15f, 0, .12f, 12, 0); k1.F[1] = new(-.15f, 0, -.12f, -22, 0); var k2 = new Pz { Hip = V(.01f, .862f, 0), HipR = V(0, 4, -3), SpR = V(-3, 4, 4), Head = V(6, 4, 5) }; k2.F[0] = new(.11f, 0, .10f, 10, 0); k2.F[1] = new(-.12f, 0, -.10f, -22, 0); k2.ClR = V(0, 0, 9);
        _new["shU"] = Key([(0, k0), (.45f, k1), (1f, k2)], 1f, false, 16, .05f, .5f, 0, 0, (p, t) => { p.H[1] = R(MathF.Min(1, t)); p.H[0] = L(MathF.Min(1, t)); });
    }
    // 单膝跪下、站着的底子
    static Pz Kneel() { var p = new Pz { Hip = V(-.02f, .50f, -.10f), HipR = V(-20, 8, 0), SpR = V(4, 14, 0), Head = V(0, 4, 0) }; p.F[0] = new(.10f, 0, .27f, 4, 0); p.F[1] = new(-.13f, .028f, -.40f, -30, 62) { Ku = -1.5f }; return p; }
    static Pz Std() { var p = new Pz { Hip = V(0, .835f, -.05f), HipR = V(-12, 7, 0), SpR = V(-2, 14, 0) }; p.F[0] = new(.11f, 0, .14f, 6, 0); p.F[1] = new(-.14f, 0, -.22f, -34, 0); return p; }
    static Pz Sit() { var p = new Pz { Hip = V(0, .155f, -.62f), HipR = V(0, -4, 0), SpR = V(0, 20, 0), Head = V(0, 4, 0) }; p.F[0] = new(.34f, .03f, -.02f, 16, -12) { Ku = .6f }; p.F[1] = new(-.34f, .03f, -.02f, -16, -12) { Ku = .6f }; return p; }
    static Pz Do(Pz p, Action<Pz> f) => p.With(f);
    static void PutDown()
    {
        // 提着枪从跪到站：手从 .42 米提到 .68 米。q 0 枪在地上 1 提起来了
        var a = Kneel(); a.SpR = V(-6, 20, -9); a.HipR = V(-10, 10, -4); a.Head = V(-16, 14, 0); a.H[0] = Hd(.17f, .55f, .24f, V(0, .4f, 1), V(-.2f, -1, .3f), V(1, -.2f, -.4f)); a.H[1] = Lug(Low); var b = new Pz { Hip = V(.02f, .70f, -.05f), HipR = V(-6, 18, 0), SpR = V(-2, 16, -2), Head = V(-8, 8, 0) }; b.F[0] = new(.15f, 0, .16f, 10, 0); b.F[1] = new(-.13f, 0, -.16f, -20, 10); b.H[0] = Hd(.36f, .74f, .16f, V(0, .4f, 1), V(0, -1, .3f), V(.6f, -.1f, -1)); b.H[1] = Lug(Low); var c = new Pz { Hip = V(.02f, .862f, 0), HipR = V(0, 5, 3), SpR = V(2, 6, 7), Head = V(-3, 3, 2) }; c.F[0] = new(.13f, 0, .08f, 12, 0); c.F[1] = new(-.11f, 0, -.06f, -14, 0); c.H[0] = Hd(.42f, .84f, .10f, V(0, .4f, 1), V(0, -1, .25f), V(.55f, -.1f, -1)); c.H[1] = Lug(Hy); c.ClR = V(0, 0, -7);
        var u = Key([(0, a), (.32f, b), (.7f, c)], .7f, false, 20, .035f, .5f, 0, 0, (p, t) => { float q = MathF.Min(1, t / .7f); p.H[1] = Lug(Low + (Hy - Low) * q * q * (3 - 2 * q)); }); _new["cyRu"] = u; _new["cyLu"] = Mirrored(u);
    }

    // ---- 机枪组。坐标：射手（坐姿）的原点就是枪的原点；握把在 ±.085, .60, −.16 ----
    static Grip Gp(int s, float x, float y, float z, Vector3? fd = null, Vector3? ax = null, Vector3? po = null) => Hd(s * x, y, z, ax ?? V(0, 1, 0), fd ?? V(0, .1f, 1), po ?? V(s * .8f, -1, -.2f));
    static float Rn(int i, int k) { float x = MathF.Sin(i * 12.9898f + k * 78.233f) * 43758.547f; return (x - MathF.Floor(x)) * 2 - 1; }
    // 打着的时候的抖：每一下大小不一样，循环接得上
    static Action<Pz, float> Shake(float a, int n, int[] hands) => (p, t) => { int i = (int)MathF.Round(t * Fine / 3) % n; float e = .55f + .45f * Rn(i, 9), s = i % 2 == 0 ? 1 : -.7f; p.SpR += a * V(.25f * Rn(i, 1), .8f * s * e, .3f * Rn(i, 2)); p.Head += a * V(.5f * Rn(i, 3), 1.0f * s * e, .5f * Rn(i, 4)); p.Hip.Z -= .0035f * a * s * e; foreach (int h in hands) { p.H[h].P.Z -= .006f * a * s * e; p.H[h].P.Y += .003f * a * Rn(i, 5); } };
    static void Gunner1(string g, string f, string r, Pz o, float gy, float gz, float ln)
    {
        // o 身子的底子；gy gz 握把多高、多远；ln 贴上去瞄准时再俯几度
        o = Do(o, p => { p.H[0] = Gp(1, .085f, gy, gz); p.H[1] = Gp(-1, .085f, gy, gz); }); var aim = Do(o, p => { p.SpR.Y += ln; p.Head = V(-2, 7 + ln * .3f, -3); });
        // 没在打：贴着瞄一会儿，直起身子越过枪看，左右扫一眼，右手离开握把去拨表尺，再贴回去
        var see = Do(o, p => { p.SpR = V(p.SpR.X + 2, p.SpR.Y - 7, 1); p.Head = V(16, -3, 0); p.Hip.X += .012f; }); var se2 = Do(o, p => { p.SpR = V(p.SpR.X - 3, p.SpR.Y - 6, -1); p.Head = V(-20, -2, 0); p.Hip.X -= .012f; }); var rst = Do(o, p => { p.Head = V(-3, 13, -2); p.SpR.Y += ln * .4f; p.H[1] = Hd(-.055f, gy + .125f, gz + .13f, V(-.3f, .5f, .8f), V(.6f, .1f, .7f), V(-1, -.6f, -.2f)); });
        _new[g] = Key([(0, aim), (1.3f, Do(aim, p => p.Head.X += 3)), (1.9f, see), (2.7f, Do(see, p => p.Head = V(23, -4, 0))), (3.5f, se2), (4.2f, Do(se2, p => p.Head.X -= 5)), (4.8f, rst), (5.35f, Do(rst, p => p.H[1].P.Y += .012f)), (5.9f, Do(aim, p => p.SpR.X += 1)), (6.6f, aim)], 6.6f, true, 7, .11f, .75f, .8f);
        _new[f] = Key([(0, aim), (.8f, aim)], .8f, true, 20, .006f, 0, 0, 0, Shake(1, 16, [0, 1]));
        // 换弹带、弹板：左手掀盖，右手把拉柄往后拽两下
        var op = Do(o, p => { p.Head = V(-4, 17, 0); p.SpR.Y += 3; p.H[0] = Hd(.035f, gy + .10f, gz + .20f, V(-1, .2f, .1f), V(-.1f, -.2f, 1), V(1, -.5f, -.1f)); }); var c0 = Do(o, p => { p.Head = V(-10, 14, -2); p.SpR = V(p.SpR.X - 4, p.SpR.Y + 2, -1); p.H[1] = Hd(-.125f, gy + .015f, gz + .16f, V(-.2f, 1, .1f), V(.7f, 0, .7f), V(-1, -.7f, -.3f)); }); var c1 = Do(c0, p => { p.SpR.X -= 5; p.SpR.Y -= 4; p.H[1].P += V(-.015f, .01f, -.15f); });
        _new[r] = Key([(0, aim), (.30f, op), (.62f, Do(op, p => p.H[0].P.Y += .10f)), (.95f, op), (1.2f, c0), (1.38f, c1), (1.56f, c0), (1.78f, c1), (1.94f, c0), (2.3f, aim), (2.5f, aim)], 2.5f, false, 14, .035f, .45f);
    }
    // 副射手。b 弹箱、e 进弹口、s 射手的肩膀在他身前哪里；w 右边那只膝盖或者身侧搭手的地方
    static void Loader(string i, string f, string r, Pz o, Vector3 b, Vector3 e, Vector3 s, Vector3 w)
    {
        var up = V(0, .35f, 1); Grip Rt(Vector3 v) => Hd(v.X, v.Y, v.Z, up, V(.5f, 0, .9f), V(-1, -.6f, 0)); Grip Lt(Vector3 v) => Hd(v.X, v.Y, v.Z, up, V(-.5f, 0, .9f), V(1, -.6f, 0)); var hR = e + V(-.10f, -.045f, -.15f); var hL = e + V(.05f, -.10f, -.17f);
        var hold = Do(o, p => { p.H[1] = Rt(hR); p.H[0] = Lt(hL); }); float back = 46, front = -30;
        // 闲着：扶着弹带，往前头张望，回头看弹药手，低头理一理弹箱里的带子
        var lk = Do(hold, p => { p.SpR += V(-9, -9, 0); p.Head = V(front, -3, 0); p.H[0] = Hd(w.X, w.Y, w.Z, V(-.3f, .3f, 1), V(-.2f, -.7f, .7f), V(1, -.2f, -.5f)); }); var bk = Do(hold, p => { p.SpR += V(10, -8, 1); p.Head = V(back, 0, 0); p.H[0] = Hd(w.X, w.Y, w.Z, V(-.3f, .3f, 1), V(-.2f, -.7f, .7f), V(1, -.2f, -.5f)); }); var dn = Do(hold, p => { p.SpR += V(0, 11, 0); p.Head = V(-4, 34, 0); p.H[0] = Lt(b + V(.05f, .13f, .0f)); });
        _new[i] = Key([(0, hold), (.9f, Do(hold, p => p.Head.X += 6)), (1.5f, lk), (2.5f, Do(lk, p => { p.Head.X -= 9; p.SpR.X -= 2; })), (3.1f, Do(lk, p => p.Head.X += 8)), (3.8f, bk), (4.6f, Do(bk, p => p.Head.X += 7)), (5.2f, hold), (5.8f, dn), (6.3f, Do(dn, p => p.H[0].P += V(.03f, .10f, .02f))), (6.7f, dn), (7.4f, hold)], 7.4f, true, 7, .10f, .75f, .8f);
        // 打着：右手托在进弹口跟前，左手一把一把从弹箱里往上送
        var fd = Do(o, p => { p.SpR.Y += 5; p.Head = V(8, 20, 0); p.H[1] = Rt(hR + V(.02f, .01f, .03f)); }); var sh = Shake(.55f, 24, [1]); _new[f] = Key([(0, Do(fd, p => p.H[0] = Lt(b + V(.05f, .16f, 0)))), (.32f, Do(fd, p => { p.H[0] = Lt(hL + V(.0f, .03f, .03f)); p.SpR.Y -= 3; })), (.46f, Do(fd, p => { p.H[0] = Lt(hL + V(.02f, .02f, .02f)); p.SpR.Y -= 3; })), (.72f, Do(fd, p => { p.H[0] = Lt(b + V(.07f, .20f, .01f)); p.SpR.Y += 1; })), (.98f, Do(fd, p => { p.H[0] = Lt(hL + V(-.01f, .05f, .04f)); p.SpR.Y -= 2; })), (1.2f, Do(fd, p => p.H[0] = Lt(b + V(.05f, .16f, 0))))], 1.2f, true, 16, .03f, .6f, 0, 0, sh);
        // 换：低头从弹箱里提出新的一条，举到枪边塞进去，拍一下射手的肩膀
        var g0 = Do(dn, p => { p.SpR.Y += 6; p.H[1] = Rt(b + V(-.06f, .12f, .01f)); }); var g1 = Do(hold, p => { p.SpR += V(-2, 2, 0); p.Head = V(4, 20, 0); p.H[1] = Rt(e + V(-.12f, .02f, -.10f)); p.H[0] = Lt(e + V(.04f, .01f, -.14f)); }); var g2 = Do(g1, p => { p.SpR.Y += 5; p.H[1].P += V(.05f, .01f, .06f); p.H[0].P += V(.02f, .0f, .05f); }); var tap = Do(hold, p => { p.SpR += V(14, -4, 0); p.Head = V(38, 4, 0); p.H[0] = Hd(s.X, s.Y + .05f, s.Z, V(-.3f, .2f, 1), V(.4f, -.9f, .1f), V(.6f, -1, -.4f)); });
        _new[r] = Key([(0, hold), (.30f, g0), (.55f, Do(g0, p => { p.H[0].P += V(.02f, -.03f, 0); p.H[1].P += V(0, -.03f, 0); })), (.95f, g1), (1.2f, g2), (1.38f, g1), (1.55f, g2), (1.9f, tap), (2.02f, Do(tap, p => p.H[0].P.Y += .06f)), (2.14f, tap), (2.5f, hold)], 2.5f, false, 14, .035f, .5f);
    }
    static void MachineGun()
    {
        Gunner1("mgG", "mgF", "mgR", Sit(), .60f, -.16f, 5); Gunner1("mgS", "mgSF", "mgSR", Std(), UpY, .46f, 4);
        var k = Kneel(); k.Hip = V(0, .44f, -.10f); k.HipR = V(6, 10, 0); k.SpR = V(8, 18, 0); k.Head = V(10, 14, 0); Loader("mgL", "mgLF", "mgLR", k, V(-.04f, .12f, .45f), V(.08f, .62f, .60f), V(.52f, .80f, .30f), V(.14f, .56f, .20f));
        var s = Std(); s.Hip = V(0, .82f, -.03f); s.HipR = V(4, 9, 0); s.SpR = V(6, 14, 0); s.Head = V(8, 10, 0); Loader("mgT", "mgTF", "mgTR", s, V(.0f, UpY - .46f, .46f), V(.15f, UpY + .02f, .60f), V(.50f, 1.40f, .16f), V(.20f, UpY - .22f, .34f));
        // 空着手猫腰挪到位子上
        _new["cwN"] = Gait("cwalk", (ph, p) => { p.H[0] = Free(.27f, .98f, .16f - .10f * Cs(ph)); p.H[1] = Hd(-.27f, .98f, .16f + .10f * Cs(ph), V(.1f, .35f, 1), V(-.05f, -1, .25f), V(-.55f, -.1f, -1), true); return p; }, 0, -4);
    }
    const float UpY = 1.20f;                                                                                                                        // 枪架在胸墙、窗台上时，握把离站着的人脚底多高

    // ---- 迫击炮、步兵炮 ----
    static void Mortar()
    {
        var o = Kneel(); o.Hip = V(0, .46f, -.12f); o.HipR = V(8, 12, 0); o.SpR = V(6, 16, 0); o.Head = V(6, 10, 0); Grip R(float x, float y, float z) => Hd(x, y, z, V(0, 1, .2f), V(.3f, 0, 1), V(-1, -.6f, 0)); Grip L(float x, float y, float z) => Hd(x, y, z, V(0, 1, .2f), V(-.3f, 0, 1), V(1, -.6f, 0)); o.H[1] = R(-.09f, .72f, .32f); o.H[0] = L(.08f, .74f, .34f);
        // 装填手等着：两手捧着一发，看看炮口，看看观察员，掂一掂
        _new["moW"] = Key([(0, o), (1.0f, Do(o, p => { p.Head = V(-14, -4, 0); p.SpR.X -= 3; })), (2.0f, Do(o, p => { p.Head = V(-24, -8, 0); p.SpR += V(-5, -5, 0); })), (2.8f, Do(o, p => { p.Head = V(4, 20, 0); p.H[0].P.Y += .03f; p.H[1].P.Y += .03f; })), (3.6f, Do(o, p => { p.Head = V(34, 0, 0); p.SpR += V(8, -4, 1); })), (4.5f, Do(o, p => { p.Head = V(26, 4, 0); p.SpR += V(5, -2, 0); })), (5.4f, o)], 5.4f, true, 7, .12f, .75f, .9f);
        // 弹药手：从箱子里拿一发，擦一擦引信，抬头看看，又低头去拿
        var b = Do(o, p => { p.SpR.Y += 13; p.Head = V(4, 32, 0); p.H[1] = R(-.10f, .34f, .44f); p.H[0] = L(.10f, .33f, .43f); }); var w = Do(o, p => { p.Head = V(2, 26, 0); p.H[1] = Hd(-.03f, .80f, .33f, V(.6f, .6f, .2f), V(.5f, -.2f, .8f), V(-1, -.6f, 0)); p.H[0] = L(.05f, .66f, .33f); }); var wipe = Do(w, p => p.H[1].P += V(.05f, .03f, .01f)); var u = Do(o, p => { p.Head = V(-26, -4, 0); p.SpR += V(-6, -6, 0); p.H[1] = R(-.06f, .70f, .33f); p.H[0] = L(.09f, .68f, .33f); });
        _new["moI"] = Key([(0, o), (.7f, b), (1.2f, Do(b, p => { p.H[0].P += V(-.02f, -.04f, .02f); p.H[1].P += V(.02f, -.04f, .02f); })), (1.9f, w), (2.2f, wipe), (2.5f, w), (2.8f, wipe), (3.1f, w), (3.8f, u), (4.7f, Do(u, p => p.Head = V(20, 0, 0))), (5.6f, o)], 5.6f, true, 7, .08f, .7f, .8f);
        // 递过去：转身把一发送到装填手跟前，空着手缩回来捂耳朵
        var g = Do(o, p => { p.HipR.X += 10; p.SpR += V(20, 6, 0); p.Head = V(34, 6, 0); p.H[1] = R(.12f, .86f, .46f); p.H[0] = L(.30f, .84f, .42f); }); var ear = Do(o, p => { p.Hip.Y -= .05f; p.SpR = V(8, 32, 3); p.Head = V(10, 38, 6); p.H[1] = Hd(-.12f, 1.57f, .09f, V(0, .3f, 1), V(.5f, 1, .1f), V(-1, -.5f, .3f), true); p.H[0] = Hd(.12f, 1.57f, .09f, V(0, .3f, 1), V(-.5f, 1, .1f), V(1, -.5f, .3f), true); });
        _new["moG"] = Key([(0, ear), (.55f, ear), (1.0f, b), (1.25f, Do(b, p => { p.H[0].P.Y -= .04f; p.H[1].P.Y -= .04f; })), (1.75f, g), (2.05f, g), (2.6f, o)], 2.6f, false, 13, .045f, .55f);
        // 瞄准手：坐在炮左边，眼睛贴着瞄准镜，一手摇方向，一手摇高低
        var st = new Pz { Hip = V(0, .50f, -.05f), HipR = V(-4, 6, 0), SpR = V(-8, 14, 0), Head = V(-4, 6, 0) }; st.F[0] = new(.17f, 0, .36f, 10, 0); st.F[1] = new(-.15f, 0, .30f, -10, 0); Grip Wh(int s, float x, float y, float z) => Hd(x, y, z, V(0, .2f, 1), V(-s * .2f, -.3f, 1), V(s, -.7f, -.1f)); _new["gsit"] = Key([(0, st), (2.4f, Do(st, p => { p.Head = V(-3, 9, -2); p.SpR.Y += 3; })), (3.2f, Do(st, p => { p.Head = V(14, -3, 0); p.SpR += V(5, -6, 0); })), (4.0f, Do(st, p => { p.Head = V(24, 0, 0); p.SpR += V(8, -5, 0); })), (4.8f, st)], 4.8f, true, 9, .06f, .7f, .7f, 0, (p, t) => { float a = Sn(MathF.Min(1, t / 1.6f) * 2 / 2) * 0, r = t < 1.6f ? t / 1.6f * 2 : 0, e = t is > 1.6f and < 2.9f ? (t - 1.6f) / 1.3f : 0; p.H[1] = Wh(-1, -.16f + .055f * Sn(r) + a, .86f + .055f * (1 - Cs(r)), .42f); p.H[0] = Wh(1, .20f, .79f + .05f * (1 - Cs(e)), .40f + .05f * Sn(e)); });
        // 炮闩手等着：手搭在闩柄上，回头看装填手
        var br = Kneel(); br.Hip = V(0, .52f, -.10f); br.HipR = V(12, 8, 0); br.SpR = V(8, 12, 0); br.Head = V(8, 6, 0); br.H[1] = Hd(.02f, .90f, .42f, V(.6f, .6f, .2f), V(.2f, 0, 1), V(-1, -.7f, 0)); br.H[0] = Hd(.17f, .57f, .24f, V(0, .4f, 1), V(-.2f, -.9f, .4f), V(1, -.3f, -.3f)); _new["gbrW"] = Key([(0, br), (1.2f, Do(br, p => { p.Head = V(-22, 0, 0); p.SpR += V(-6, -4, 0); })), (2.2f, Do(br, p => { p.Head = V(-30, -2, 0); p.SpR += V(-7, -5, 0); })), (3.1f, br), (4.0f, Do(br, p => { p.Head = V(36, 2, 0); p.SpR += V(9, -3, 1); })), (4.7f, Do(br, p => { p.Head = V(30, 4, 0); p.SpR += V(8, -2, 0); })), (5.4f, br)], 5.4f, true, 7, .12f, .75f, .9f);
        // 装填手等着：抱着一发炮弹，两脚换着重心
        var ld = new Pz { Hip = V(0, .82f, -.03f), HipR = V(14, 6, 0), SpR = V(10, 8, 0), Head = V(4, 6, 0) }; ld.F[0] = new(.15f, 0, .12f, 16, 0); ld.F[1] = new(-.15f, 0, -.06f, -20, 0); ld.H[1] = Hd(-.12f, 1.02f, .28f, V(0, .6f, .8f), V(.5f, -.2f, .9f), V(-1, -.6f, 0)); ld.H[0] = Hd(.14f, 1.08f, .30f, V(0, .6f, .8f), V(-.5f, -.2f, .9f), V(1, -.6f, 0)); _new["gshW"] = Key([(0, ld), (1.2f, Do(ld, p => { p.Hip.X += .035f; p.HipR.Z -= 2; p.Head = V(-20, 0, 0); p.SpR += V(-6, -2, 2); })), (2.4f, Do(ld, p => { p.Hip.X += .035f; p.HipR.Z -= 2; p.Head = V(-8, 16, 0); p.H[0].P.Y += .02f; p.H[1].P.Y += .02f; })), (3.4f, Do(ld, p => { p.Hip.X -= .035f; p.HipR.Z += 2; p.Head = V(26, 0, 0); p.SpR += V(6, -2, -2); })), (4.6f, Do(ld, p => { p.Hip.X -= .03f; p.HipR.Z += 2; p.Head = V(12, 4, 0); })), (5.8f, ld)], 5.8f, true, 7, .14f, .75f, .9f);
    }
    static void Make() { Carry(); Shoulder(); PutDown(); MachineGun(); Mortar(); Idle(); }
}
