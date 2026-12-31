using System;
using System.Collections.Generic;

namespace Era.Sim.Sea;

// 飞机上真装的枪炮：前射几门、后座几门、每门带几发。air.json 的 gun 一栏挂的是舰上的炮（炮架、射速、初速都是舰用型），空战照那个打不对，所以在这里按机型写实数；
// 这是武器资料，不是规则：以后资料组把这些栏搬进 air.json，这张表就可以删（已写进给资料组的单子）。只读，开局以后不改
public sealed partial class SeaSky
{
    readonly record struct Piece(float Cal, float M, float V0, float He, float Rpm, float F);        // 口径毫米、弹重千克、初速、装药折合千克 TNT、每门每分钟几发、对 G7 的形状系数
    static readonly Dictionary<string, Piece> Pieces = new()
    {
        ["br303"] = new(7.7f, .0113f, 744, 0, 1150, 1.1f),                                          // 勃朗宁 .303 Mk II（英文维基 M1919 Browning 的英国型）
        ["vk303"] = new(7.7f, .0113f, 744, 0, 950, 1.1f),                                           // 维克斯 K 型旋回机枪（英文维基 Vickers K）
        ["t97"] = new(7.7f, .0113f, 745, 0, 900, 1.1f),                                             // 九七式七粍七固定机枪（英文维基 Type 97 aircraft machine gun）
        ["t92"] = new(7.7f, .0113f, 745, 0, 600, 1.1f),                                             // 九二式七粍七旋回机枪，路易斯枪仿制
        ["an_m2"] = new(12.7f, .0457f, 866, 0, 800, 1.07f),                                            // AN/M2 12.7 毫米，每分钟 750 到 850 发（英文维基 M2 Browning）
        ["m30"] = new(7.62f, .0097f, 853, 0, 1200, 1.05f),                                          // AN/M2 .30 双联旋回机枪
        ["t99"] = new(20, .128f, 600, .010f, 520, 1.35f),                                           // 九九式一号二〇粍机铳：初速 600、每分钟 520 发（英文维基 Type 99 cannon）
        ["mk12"] = new(20, .110f, 1010, .011f, 1000, 1.25f),                                        // 柯尔特 Mk 12 航炮（英文维基 Colt Mk 12 cannon）
        ["m61"] = new(20, .102f, 1030, .0117f, 6000, 1.25f),                                        // M61A1 配 M56 弹（英文维基 M61 Vulcan）
        ["aden"] = new(30, .236f, 790, .055f, 1300, 1.3f),                                          // 阿登 Mk 4（英文维基 ADEN cannon）
    };
    readonly record struct Fit(string Gun, int N, int Rounds, string Gun2 = null, int N2 = 0, int Rounds2 = 0, string Tail = null, int TailN = 0);
    static readonly Dictionary<string, Fit> Fits = new()                                            // 每门几发按各机的英文维基条目和通行资料
    {
        ["swf"] = new("vk303", 1, 500, Tail: "vk303", TailN: 1), ["ful"] = new("br303", 8, 500), ["f4f"] = new("an_m2", 6, 240), ["f6f"] = new("an_m2", 6, 400), ["cor"] = new("an_m2", 6, 390),
        ["sbd"] = new("an_m2", 2, 360, Tail: "m30", TailN: 2), ["tbf"] = new("an_m2", 2, 335, Tail: "an_m2", TailN: 1), ["bar"] = new(null, 0, 0, Tail: "vk303", TailN: 2),
        ["a6m"] = new("t99", 2, 60, "t97", 2, 500), ["d3a"] = new("t97", 2, 500, Tail: "t92", TailN: 1), ["b5n"] = new(null, 0, 0, Tail: "t92", TailN: 1),
        ["f18f"] = new("m61", 1, 412),
        ["j15"] = new("aden", 1, 150), ["j15b"] = new("aden", 1, 150), ["j15s"] = new("aden", 1, 150),
        ["f18e"] = new("m61", 1, 412), ["a18c"] = new("m61", 1, 578), ["f18s"] = new("m61", 1, 412),
        ["sha2"] = new("aden", 2, 130), ["su33"] = new("aden", 1, 150), ["su33b"] = new("aden", 1, 150),
        ["a4e"] = new("mk12", 2, 100), ["f14"] = new("m61", 1, 675), ["a18"] = new("m61", 1, 578), ["shr"] = new("aden", 2, 130), ["she"] = new("aden", 2, 130), ["shb"] = new("aden", 2, 130),
    };
    // 近防炮里能盯着自己打出去的弹、边打边把差的那一点修掉的（闭环校射）。AK-630、AK-230 靠炮瞄雷达算提前量，看不见自己的弹偏在哪
    static bool SpotsOwn(SeaGun g) => g.Key == "aa_20m";

    // 早期红外弹里，迎头只抓得住超音速目标（蒙皮烫）的：「红头」。打亚音速的还得绕到侧后方看得见喷口。单靠尾追的（响尾蛇 B）资料里另有 Tail 一栏
    static bool NeedsHot(SeaMsl m) => m.Key == "redtop";

    static GunP MakeGun(string key)
    {
        if (key == null) return null; var q = Pieces[key]; var a = new AmmoDef { Key = key, M = q.M, DRef = q.Cal * .001f, F = q.F, V0 = q.V0, Shape = DragShape.G7 }; var p = new GunP { G = new SeaGun { Key = key, Cal = q.Cal, Rpm = q.Rpm, Disp = q.Cal < 15 ? .004f : .0035f }, A = a, Ammo = -1, W = q.He, He = q.He * 4.6e6f, Rate = q.Rpm / 60, Disp = q.Cal < 15 ? .004f : .0035f }; // 装在机翼、机身上的枪散布大约四密位（八成的弹落进）
        Table(p, q.V0, 1.6f, 1200); return p;
    }
    // 一种飞机的枪炮配好
    void ArmPlane(PlaneDef d, ref Pf g)
    {
        if (Fits.TryGetValue(d.Key, out var f)) { g.Gun = MakeGun(f.Gun); g.Gun2 = MakeGun(f.Gun2); g.Tail = MakeGun(f.Tail); if (g.Gun != null) { g.Rate = g.Gun.Rate * f.N; g.Sec = f.Rounds / g.Gun.Rate; } if (g.Gun2 != null) { g.Rate2 = g.Gun2.Rate * f.N2; g.Sec2 = f.Rounds2 / g.Gun2.Rate; } if (g.Tail != null) g.TailRate = g.Tail.Rate * f.TailN; return; }
        if (d.Gun != null && B.Db.Gun.TryGetValue(d.Gun, out var gun) && Profile(B.Db, gun) is { } p) { g.Gun = p; g.Rate = p.Rate * (gun.Rpm >= 2500 ? 1 : 2); g.Sec = MathF.Max(3, 150 / p.Rate); }             // 表里没有的新机型：照资料里挂的炮
    }
}
