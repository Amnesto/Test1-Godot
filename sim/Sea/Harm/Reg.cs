namespace Era.Sim.Sea;

// 损伤那一组接到海战里的唯一地方
public sealed partial class SeaParts { static partial void HarmReg(SeaParts p) { p.Shots = new SeaRounds(); p.Harm = new SeaDamage(); } }

public partial struct SeaShot { public int Past; }                                               // 已经从哪条船身边或里面过去了（船号 + 1，0 没有）：不再和它相碰
public sealed partial class SeaShip { public SeaDmg Dmg; partial void MoreHarm() => Dmg = new SeaDmg(this); }
public sealed partial class Navy { public float Flash = 1; }                                      // 炮塔里着了火、炸了，火往下窜进弹药库的几率的倍数：扬弹机的防火门关不关、药包堆不堆在外面，是各国各年代人的规矩
