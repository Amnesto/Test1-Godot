using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 正在飞的东西。画面直接读
public struct Flying { public Vector3 P, Pp, V; public short Ammo; public int Id, Man, Un; public byte Fac, State; public bool Dud; public float T0, Fuse, Sup; public int SkipVeh, SkipBox, Tgt; public ulong Pressed; } // State：0 空 1 飞 2 弹跳 3 滚动 4 停住（扎住）

// 全年代共用的物理：弹道、穿甲、伤口、近战、爆炸、火焰。这里是接口；实现写在 Phys.*.cs（partial）
public sealed partial class Phys
{
    public readonly Battle B; public readonly PhysDb Db; public readonly List<Flying> Live = [];
    public Phys(Battle b) { B = b; Db = b.Ph; Init(); }
    partial void Init();

    // 以下四个只在串行阶段调用（ISystem 的各步、指挥官）；步兵在 Act 里放进 U.Out
    public void Fire(in Shot s) => _shots.Add(s);
    public void Explode(in Boom b) => _booms.Add(b);
    public void Strike(in Blow b) => _blows.Add(b);
    public void Heat(in HeatSrc h) => _heats.Add(h);
    readonly List<Shot> _shots = []; readonly List<Boom> _booms = []; readonly List<Blow> _blows = []; readonly List<HeatSrc> _heats = [];

    // 瞄准解：从 from 打中 to 需要的初速度向量（已含重力、阻力、目标移动）；够不着返回 false。可以多线程调用
    public bool Aim(AmmoDef a, Vector3 from, Vector3 to, Vector3 vTgt, bool high, out Vector3 v, out float tof) { bool ok = false; v = default; tof = 0; AimX(a, from, to, vTgt, high, ref ok, ref v, ref tof); return ok; }
    partial void AimX(AmmoDef a, Vector3 from, Vector3 to, Vector3 vTgt, bool high, ref bool ok, ref Vector3 v, ref float tof);
    // 这件武器在距离 d 打目标编队，一发大约能放倒几成人（0..1）。指挥官和选目标用，有缓存
    public float Expect(WeaponDef w, Unit target, float d) { float r = 0; ExpectX(w, target, d, ref r); return r; }
    partial void ExpectX(WeaponDef w, Unit target, float d, ref float r);

    // 一刻：合并各队 Out → 新弹丸出膛 → 分小步飞行、找碰撞（并行）→ 按时间和编号排序后串行结算 → 近战 → 爆炸 → 火焰
    public void Step() { StepX(); _shots.Clear(); _booms.Clear(); _blows.Clear(); _heats.Clear(); }
    partial void StepX();
}
