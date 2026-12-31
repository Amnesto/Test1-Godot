using System;
using System.Linq;

namespace Era.Sim.Sea;

// 船型的设备 + 国家的人 + 年代的手段 → 每条船一份 ShipKit。以后规则只看这一份，不看年代
public sealed partial class Navy { public float NightK = 1; }                                        // 夜战练得好不好（乘在 ShipKit.Night 上），people.json 写
public sealed partial class SeaDb
{
    // 下面各行按年代排列，2000 年代的设备差异见船表。都是人和手段的数，不是物理量；给值的理由写在行尾。people.json 按国家再乘
    static readonly float[] RangeErr0 = [.25f, .25f, .22f, .2f, .2f, .22f, .2f, .2f, .18f, .15f, .13f, .12f, .11f, .10f, .06f, .05f, .05f, .05f, .05f, .05f],   // 目测距离的误差：网页版 EV.rg（.12、.10、.05）往古代放宽；一战以后只在船上没有测距仪时用，有测距仪按 sensor.json
        Aim0 = [.03f, .03f, .03f, .03f, .03f, .03f, .03f, .03f, .028f, .022f, .018f, .016f, .009f, .0045f, .0014f, .001f, .0007f, .0005f, .0005f, .0005f],             // 人和瞄具：网页版炮的散布减去炮自己的
        Open0 = [420, 420, 420, 420, 420, 420, 420, 420, 700, 950, 1200, 1250, 1800, 5500, 17500, 20000, 20000, 20000, 20000, 20000],                              // 最远多远开炮：EV.mx；前无畏舰那一栏按黄海海战和圣地亚哥的开火距离放到 5500
        Crowd0 = [220, 220, 220, 220, 220, 220, 220, 220, 300, 380, 420, 420, 800, 2200, 9000, 10000, 11000, 12000, 12000, 12000],                                  // EV.nr
        Eff0 = [90, 90, 90, 90, 90, 90, 90, 90, 200, 300, 400, 400, 600, 2300, 11000, 15000, 16000, 16000, 16000, 16000], Near0 = [60, 60, 60, 60, 60, 60, 60, 60, 150, 200, 260, 260, 350, 1200, 5000, 5500, 5500, 5500, 5500, 5500], // EV.eff、EV.near；一战以后按真射程放大
        Spot0 = [.1f, .1f, .1f, .1f, .1f, .1f, .1f, .1f, .25f, .3f, .35f, .4f, .4f, .45f, .75f, .85f, .92f, .95f, .95f, .95f], Lead0 = [.3f, .3f, .35f, .35f, .35f, .35f, .35f, .35f, .4f, .45f, .5f, .5f, .5f, .55f, .82f, .9f, .97f, .985f, .985f, .985f]; // 看弹着修正、估目标航向航速的本事

    partial void MakeKit(ShipType t, string nat, string era, float skill, ref ShipKit k)
    {
        if (!Real) return; if (!GameDb.Get.Era.TryGetValue(era, out var er)) throw new Exception("没有这个年代：" + era); int e = er.I; var n = NavyOf(nat, era) ?? new Navy { Nat = nat, Era = era, Name = nat };
        bool radio = e >= 14, line = t.Fam != Fam.Iron; float cal = 0; foreach (var m in t.Mounts) if (Gun[m.Gun] is { Auto: false } g) cal = MathF.Max(cal, g.Cal); // 主炮口径：小炮打不了那么远，舰长也不会那么早开火
        float big = e >= 14 ? Math.Clamp(MathF.Sqrt(cal / 305), .4f, 1.1f) : 1; var sens = new SensorDef[t.Sensors.Length + 1]; sens[0] = Sensor["eye"]; for (int i = 0; i < t.Sensors.Length; i++) sens[i + 1] = Sensor[t.Sensors[i]];
        float optic = 1, radar = 1; bool fire = false, fireAir = false, surf = false, sonar = false, computer = false; foreach (var q in sens) switch (q.K) { case SenseK.Optic: optic = MathF.Min(optic, q.Err); break; case SenseK.FireRadar: if (q.Sea) { radar = MathF.Min(radar, q.Err); fire = true; } if (q.Air) fireAir = true; computer = true; break; case SenseK.Radar: surf |= q.Sea; break; case SenseK.Sonar: case SenseK.Listen: sonar = true; break; }
        float rf = MathF.Min(1.15f, MathF.Max(.85f, n.Range)), rng = optic < 1 ? optic * (e >= 14 ? rf : 1) : RangeErr0[e] * (e >= 15 ? rf : n.Range); if (fire) rng = MathF.Min(rng, radar + .001f); // 网页版二战以后的 rf 已经含了雷达，这里雷达按真的设备算，国家的数只留人的那点差别
        float night = e < 13 ? .2f : e < 15 ? .3f : fire ? .75f : surf ? .5f : .3f, pump = e < 12 ? t.Crew * .14f : (e == 12 ? 1.5f : e == 13 ? 2.5f : e == 14 ? 4 : 6) * MathF.Pow(MathF.Max(10, t.Disp), .62f); // 夜里：瞎打、探照灯、雷达；抽水：手摇链泵一个人每小时约 .14 吨（胜利号四台链泵的量级），蒸汽和电动泵按船大小
        k = new ShipKit
        {
            Era = era, EraI = e, N = n, Skill = n.Skill * skill, RangeErr = rng, Spot = Spot0[e], Lead = Lead0[e], Night = MathF.Min(1, night * n.NightK), Radio = radio, Link = e >= 16 && !t.Small, Director = e >= 14 && !t.Small && !t.Sub && (optic < 1 || fire), Computer = e >= 16 && computer,
            CommR = radio ? 400000 : e >= 8 ? 9000 : 3000, CommT = e >= 16 ? t.Small ? 15 : 2 : radio ? 30 : e >= 8 ? 90 : 60, AimErr = Aim0[e] * n.AimErr, OpenFire = Open0[e] * big * n.OpenFire, Crowd = Crowd0[e] * n.Crowd, EffRange = Eff0[e] * big, CloseIn = Near0[e] * (e >= 14 ? MathF.Max(.5f, big) : 1),
            TorpReload = t.TorpReload * n.Reload, Pump = pump, FireMen = e >= 15 ? 1.6f : e >= 14 ? 1.3f : 1, Grapples = e < 13, Scuttles = e >= 14, Sensors = sens, Ecm = t.Ecm * n.Ecm, SonarK = sonar ? n.Sonar : 0, AaK = e < 14 ? 0 : n.Flak * (fireAir ? 1 : .7f)
        };
        if (t.Sub) k.EffRange = MathF.Min(k.EffRange, 6000); if (line && e >= 14) k.Director = false;
    }
}
