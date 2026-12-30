using System;
using System.Collections.Generic;

namespace Era.Sim;

// 给别的模块查东西用。查不到一律返回 null（表里没有这回事，比如这个国家没有枪榴弹）；键写错了在加载时就已经报过
public sealed partial class PhysDb
{
    // 国家 → HG、RG、FST 表的键（gb2、us6……）；1914 年以前的国家没有
    public string ThrowKey(string nat) => J.S(J.E(_db.Raw, "NW"), nat);
    // ARM 表的一种枪在这个国家手里是哪件武器：狙击枪、手枪各国弹药不同（键 snp.wf、pst.wb）
    public WeaponDef ArmWeapon(string arm, string nat = null) => nat != null && WeaponBy.TryGetValue(arm + "." + nat, out var w) ? w : WeaponBy.GetValueOrDefault(arm);
    // 手榴弹、反坦克手雷、枪榴弹（和跟着班走的小迫击炮）、一次性火箭筒（德国 1944 是“铁拳”）。Ammo.Fuze 3 是定时的，出手时把 Shot.Fuse 填上
    public WeaponDef Grenade(string nat) => WeaponBy.GetValueOrDefault("hg_" + ThrowKey(nat));
    public WeaponDef AtGrenade(string nat) => WeaponBy.GetValueOrDefault("vt_" + ThrowKey(nat));
    public WeaponDef RifleGrenade(string nat) => WeaponBy.GetValueOrDefault("rg_" + ThrowKey(nat));
    public WeaponDef Tube(string nat) => WeaponBy.GetValueOrDefault("fst_" + ThrowKey(nat)) ?? (nat == "xd" ? WeaponBy.GetValueOrDefault("pzf") : null);
    // 太近打不了：枪榴弹、导弹的最近距离，别的是 0
    public float MinRange(WeaponDef w) => w != null && _minR.TryGetValue(w, out float r) ? r : 0;

    // 炮兵、机枪组、导弹组：炮、每个弹种一件武器（装填时间就是兵种的 reload，写在 WeaponDef.Reload）；导弹看 Msl
    public Fit GunOf(Kind k) => _art.GetValueOrDefault(k.Id);
    // GUN2 表的炮，或者 guns.json 里的任何一门；kit[Rd.Ap]、kit[Rd.He] 就是穿甲弹、榴弹
    public GunKit Gun(string key) => key != null ? GunBy.GetValueOrDefault(key) : null;
    // MSL 表的导弹对应的弹药：推力刚好抵消阻力，按表里的速度匀速飞
    public AmmoDef Missile(string msl) => msl != null ? _msl.GetValueOrDefault(msl) : null;
    // 车上第 i 件武器，和 VehDef.W 一一对应：炮有各弹种，机关炮有 He 和 Ap，机枪只有 Main，导弹看 Msl
    public Fit[] VehGuns(string veh) => veh != null && _veh.TryGetValue(veh, out var f) ? f : [];
    // 防空车、防空机枪组打飞机用的那一套；不能打飞机的是 null
    public Fit VehAa(string veh) => veh != null ? _vaa.GetValueOrDefault(veh) : null;
    public Fit AaOf(Kind k) => _aa.GetValueOrDefault(k.Id);
    // 飞机的枪炮、炸弹、火箭、凝固汽油弹、导弹、舱门机枪
    public AirFit AirOf(string air) => air != null ? _air.GetValueOrDefault(air) : null;

    // 这发弹飞出 d 米以后，正着打能穿多少毫米均质钢（界面和选弹种用；战斗里按实际的速度和角度算）
    public static float Pierce(AmmoDef a, float d) => d <= 0 || a.Kind == Contact2.Jet ? Est.Pierce(a, a.V0) : Est.Pierce(a, Est.Speed(a, d));
    // 一发真正的炸药量，千克 TNT；没有爆炸的是 0
    public float Tnt(AmmoDef a) => a != null && a.Burst >= 0 ? Bursts[a.Burst].W : 0;
}
