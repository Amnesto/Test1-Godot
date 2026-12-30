using System;
using System.Collections.Generic;

namespace Era.Sim;

// 兵种对应到物理和人的因素。人的因素（Pa Sa Acc SkA SkD）只用来让同年代平衡接近原版，物理量不许为平衡改
public sealed class KindPhys
{
    public Kind K; public short Weapon = -1, Side = -1, Melee = -1, Melee2 = -1, Body; public short[] Squad;  // 主武器、副武器、近战、冲锋时用的近战、身体；近现代小队每人一件
    public float SkA = 1, SkD = 1, PaK = 1, SaK = 1, ReloadK = 1, CasK = 1.25f, SupK = 1;                     // 攻守技巧、命中系数、装填系数、每个伤亡掉多少士气、压制系数
}

// 全部物理数据：弹药、爆炸、近战兵器、护甲、盾、身体、武器。来自 data/phys/*.json，见 docs/spec/physics.md
public sealed partial class PhysDb
{
    static PhysDb _g; static readonly object _lk = new(); public static PhysDb Get { get { lock (_lk) return _g ??= new PhysDb(GameDb.Get); } }
    public AmmoDef[] Ammo = []; public BurstDef[] Bursts = []; public MeleeDef[] Melees = []; public WeaponDef[] Weapons = []; public ArmourSet[] Armours = []; public ShieldDef[] Shields = []; public BodyDef[] Bodies = [new BodyDef { Key = "man", Man = new ArmourSet { Key = "none" } }]; public KindPhys[] Kinds = [];
    public readonly Dictionary<string, AmmoDef> AmmoBy = []; public readonly Dictionary<string, BurstDef> BurstBy = []; public readonly Dictionary<string, MeleeDef> MeleeBy = []; public readonly Dictionary<string, WeaponDef> WeaponBy = [];
    public PhysDb(GameDb db) { Load(db); }
    partial void Load(GameDb db);
    public KindPhys Of(Kind k) => k.I < Kinds.Length ? Kinds[k.I] : new KindPhys { K = k };
    // 开战时给编队每个人发家伙：M.Arm、M.Mel、M.Body、M.Shield、M.Mnt、M.Mag
    public void Equip(Battle b, Unit u) { EquipX(b, u); }
    partial void EquipX(Battle b, Unit u);
}
