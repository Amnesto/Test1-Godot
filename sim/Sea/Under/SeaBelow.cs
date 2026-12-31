using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 水下兵器：鱼雷、水雷、深弹、反潜火箭、潜艇的深浅和电池、烟幕。放出去的每一件都真的在水里、天上走，碰没碰上按船体的几何算；炸了交给损伤那一组（Harm.Under），这里不算伤害。
// 每段做什么：Arm 决定放不放、转管子、装填；Move 潜艇上下、电池、放烟；Fly 推进水里和天上的东西、烟团，再按先后逐个结算。
// 打谁、敌潜艇在哪一律问 Sense.Knows：打的是自己以为的位置
public sealed partial class SeaBelow : SeaUnder
{
    int _n; bool[] _tubes, _chg;                                                                    // 这条船有没有鱼雷管、有没有反潜的家伙：没有的每步直接跳过
    public override void Start()
    {
        int n = _n = B.Ships.Length; _tubes = new bool[n]; _chg = new bool[n]; foreach (var s in B.Ships) foreach (ref readonly var d in s.H.Mounts.AsSpan()) { if (d.Def < 0) continue; if (d.K == MountK.Tube) _tubes[s.Id] = true; else if (d.K is MountK.Charge or MountK.Hedgehog or MountK.Rocket) _chg[s.Id] = true; }
        TorpStart(); ChargeStart(); CloudStart();
    }
    public override void Arm(SeaShip s, SeaOut o) { if (_tubes[s.Id]) Tubes(s, o); if (_chg[s.Id]) Hunt(s, o); if (s.MinesLeft > 0 && s.Plan.Lay) LayMine(s, o); }
    public override void Move(SeaShip s, SeaOut o) { if (s.T.Sub) Dive(s, o); if (s.Eye.SmokeLeft > 0 || s.Eye.Smoke) Smoke(s, o); }
    public override void Fly() { if (B.Torps.N > 0) FlyTorps(); if (B.Mines.N > 0) FlyMines(); if (B.Charges.N > 0) FlyCharges(); FlyClouds(); }

    // 水下炸了：伤害交给损伤那一组，水搅浑了声呐十几秒听不清
    void Blow(Vector3 p, float kg, int ship, byte fac, Weap arm) { B.Sys.Harm.Under(p, kg, ship, fac, arm, B.Main); if (B.Sys.Sense is SeaWatch w) w.Stir(p.X, p.Z); }

    static float Erf(float x) { float t = 1 / (1 + .3275911f * MathF.Abs(x)), y = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - .284496736f) * t + .254829592f) * t * MathF.Exp(-x * x); return x < 0 ? -y : y; }
}
