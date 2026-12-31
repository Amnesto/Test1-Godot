using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 一发能废掉一条船几成：选弹、挑目标用的估计。不抽签、不看船现在坏成什么样，只由（弹、船型、距离、方位）决定
public sealed partial class SeaRounds
{
    // 船身没有写装甲的地方按什么算：木船是多厚的橡木，铁船钢船是多厚的板
    public static bool WoodHull(ShipType t) => t.Hull is Hull0.Reed or Hull0.Wood or Hull0.Composite;
    (float a, float b) _oak = Terminal.Oak; (float a, float b) Oak(int steel) => steel >= 0 ? B.Db.WoodOf(steel) : _oak;           // 船型没写是什么木头的，按表里那一行橡木
    float _iron = .48f, _mild = .66f; float PlateS(HullDef h) => h.Mild >= 0 ? B.Db.Steels[h.Mild].S : h.T.Hull == Hull0.Iron ? _iron : _mild;
    // 一发弹打到跟前时的本事。圆铁弹的资料里有出膛穿深的，形状系数由它倒推，和别的炮弹一样（Terminal 只对尖头弹这么做）
    public static Threat Hit(AmmoDef a, float v) { var t = Terminal.Of(a, v); if (a.Kind == Contact2.Ball && a.P0 > 0) t.Q = .5f * a.M * a.V0 * a.V0 / Terminal.EReq(1, a.Dc, a.P0, 1); return t; }
    // 平均说来打不打得穿：板的抵抗是能量的几成。小于 1 打得穿
    float Resist(in Threat t, AmmoDef a, int steel, bool wood, float mm, float back, float s, float cos)
    {
        float r = 0; if (mm > 0) { if (wood) { var w = Oak(steel); float d = Terminal.Depth(a.M, a.Dc, t.V, w.a, w.b), l = mm * .001f / MathF.Max(.2f, cos); r += 1 - MathF.Max(0, 1 - l / d); if (l >= d) r = l / d; } else if (t.Kind is Contact2.Rod or Contact2.Jet) r += mm * s / MathF.Max(.1f, cos) / MathF.Max(1, t.P); else r += mm * .001f > a.TBreak * a.Dc ? 9 : Terminal.EReq(t.Q, t.Dc, mm, s, cos, a.Nx > 0 ? a.Nx : Terminal.Nx(t.Kind), a.CosMin > 0 ? a.CosMin : .17f) / MathF.Max(1, t.E); }
        if (back > 0) r += back * .001f / MathF.Max(.01f, Terminal.Depth(a.M, a.Dc, t.V, _oak.a, _oak.b)); return r;
    }
    public override float Effect(AmmoDef a, SeaShip tgt, float d, float bearing)
    {
        var H = tgt.H; var T = tgt.T; At(a, a.V0, d, out float v, out float fall, out _); if (v < 1) return 0; var th = Hit(a, v); bool wood = WoodHull(T); float ps = PlateS(H), skin = H.Skin * 1000, sb = MathF.Abs(MathF.Sin(bearing)), cb = MathF.Abs(MathF.Cos(bearing)), cf = MathF.Cos(fall), sf = MathF.Sin(fall);
        // 几块迎着弹的面积：舷侧（或船头船尾）和甲板
        float side = H.L * H.Fb * sb * cf, end = H.B * H.Fb * cb * cf, deck = H.Deck * sf, all = MathF.Max(1, side + end + deck), kg = a.Burst >= 0 ? B.Db.BurstOf(a.Burst).W : 0, fire = a.Burst >= 0 ? B.Db.BurstOf(a.Burst).Fire : 0;
        float Open(float r) => Math.Clamp((1.12f - r) * 4, 0, 1); float pen = 0, sum = 0; void Side(float area, byte place, float cos) { float left = area; foreach (ref readonly var p in H.Plates.AsSpan()) { bool deckP = p.Place == ArmourAt.Deck; if (p.Place != place && !(place == ArmourAt.Side && p.Place == ArmourAt.Upper)) continue; float k = place == ArmourAt.Bulk ? 1 : MathF.Min(1, (p.Z1 - p.Z0) / H.L) * (deckP ? 1 : Math.Clamp((MathF.Min(p.Y1, H.Fb) - MathF.Max(p.Y0, 0)) / H.Fb, 0, 1)), q = MathF.Min(left, area * k); left -= q; pen += q * Open(Resist(th, a, p.Steel, B.Db.Steels[p.Steel].Wood, p.Mm, p.Back, B.Db.Steels[p.Steel].S, cos) + (deckP ? 0 : Resist(th, a, -1, wood, skin, 0, ps, cos) * .5f)); sum += q; } if (left > 0) { pen += left * Open(Resist(th, a, -1, wood, place == ArmourAt.Deck ? MathF.Min(skin, wood ? 100 : 12) : skin, 0, ps, cos)); sum += left; } }
        Side(side, ArmourAt.Side, MathF.Max(.05f, sb * cf)); Side(end, ArmourAt.Bulk, MathF.Max(.05f, cb * cf)); Side(deck, ArmourAt.Deck, MathF.Max(.02f, sf)); float p = sum > 0 ? pen / sum : 0, big = MathF.Pow(MathF.Max(1, T.Disp), .6667f);
        // 穿透木舷的实心弹会带着余速飞出去。只给留在两舷的功算木刺，不能连出舷后的动能也算进去。
        // 与 Through 的木板阻力共用一条曲线。只估算普通木壳，带装甲的部分仍按原先各层的覆盖率来算。
        float work = th.E * 1e-6f;
        if (wood && th.Kind is Contact2.Ball or Contact2.Shot)
        {
            float depth = Terminal.Depth(a.M, a.Dc, v, _oak.a, _oak.b);
            float Used(float thickness, float cos) => MathF.Min(1, thickness / (MathF.Max(.25f, cos) * MathF.Max(.001f, depth)));
            float sideLoss = Used(2 * H.Skin, sb * cf), endLoss = Used(2 * H.Skin, cb * cf);
            float deckLoss = Used(MathF.Min(.11f, H.Skin) + H.Skin, sf);
            work *= 2.2f * (side * sideLoss + end * endLoss + deck * deckLoss) / all;
        }
        float inside = .55f * (kg * 4.2f + work) / big, outside = .55f * kg * 4.2f * .12f / big;
        float hot = fire * .02f * (wood ? 1 : .25f) / MathF.Sqrt(big);
        return Math.Clamp(p * inside + (1 - p) * outside + hot, 0, 1);
    }
}
