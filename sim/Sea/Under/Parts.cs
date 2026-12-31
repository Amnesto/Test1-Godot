namespace Era.Sim.Sea;

// 这一组给大家的块、资料和池子里的东西加的其余字段（先给出去的那几个在 Fields.cs，别组已经照着用了）
public sealed partial class SeaShip
{
    public bool Diving;                                                                            // 潜艇下了潜的口令，到重新浮上来为止
    public int MinesLeft, TubeAt = -9999;                                                          // 还剩几颗水雷没布；上次放鱼雷是哪一步
    public bool CanSmoke => SmokeGear && W.Engine > .15f;                                         // 放得出烟幕：驱逐舰和快艇，机器还转着
    bool SmokeGear => (T.Dd || T.Small) && T.Prop >= Prop.Steam && K.Radio;                        // 成片放烟掩护是有了无线电、舰队能统一下口令以后才有的打法，再早的鱼雷艇没有发烟器
    partial void MoreUnder() { MinesLeft = T.Mines; Eye.SmokeLeft = SmokeGear ? 1200 : 0; var ms = Mounts; for (int i = 0; i < ms.Length; i++) if (H.Mounts[i].K == MountK.Tube) ms[i].In = (byte)System.Math.Min(ms[i].Barrels, ms[i].Left); }
}

// 人的因素，都是倍数，初值 1，people.json 按字段名写。TorpErr 放鱼雷时瞄的和估目标航向航速的误差（越大越偏）；TorpBold 有几成把握才肯放的门槛（越小越敢远远地放）；DropErr 反潜时读声呐、把舵、喊放的误差；Watch 瞭望看见雷迹、潜望镜航迹的本事
public sealed partial class Navy { public float TorpErr = 1, TorpBold = 1, DropErr = 1, Watch = 1; }

public sealed partial class ShipType { public bool Snorkel; }                                      // 潜艇有通气管：在潜望镜深度也能开柴油机充电。没写的按潜深猜：能潜 180 米以上的柴电艇都是战后的，都有
public sealed partial class TorpDef { public float Gyro, ArmRun = 200; }                            // Gyro 出管以后最多能自己转多少弧度再走直线（0 没写：自导、线导的 2.6，别的 .35）；ArmRun 跑出去几米引信才开
public sealed partial class MineDef { public float Arm = 90; public bool Bottom; }                     // Arm 布下去几秒以后才起作用；Bottom 沉底雷：躺在海底，不用雷索
public sealed partial class ChargeDef { public float Layer, Ring = 18; }                             // Layer 一组分两层，两层隔几米（0 都定一样深）；Ring 往前抛的落点铺成多大的圈（半径，米）

public partial struct Mnt { public byte In; }                                                      // 鱼雷管：现在有几管装着雷。Left 是连备用的一共几条
public partial struct Torp
{
    public bool Made, Wet, Wired, Tried, Fooled; public float Max, Top, SeekAt, X0, Z0; public int LostAt; // Made 初值都填好了（航空那一组只填 P V Def Fac Ship Tgt，别的这里补）；Wet 入水了；Wired 导线还连着；Tried 自导头已经掷过一次行不行；Fooled 被诱饵骗过；Far 放的时候离目标多远（太近了瞭望来不及看见）；Max 最多跑几米；Top 定速；SeekAt 跑到几米开自导头；LostAt 哪一步丢了目标；X0 Z0 从哪里放出来的：看见雷迹的人顺着往回找
}
public partial struct Charge { public int Tgt; public bool Cruise; public System.Numerics.Vector3 To; }        // Tgt 冲着哪条潜艇去的（−1 不知道）；Cruise 带翼的反潜导弹，平飞到目标上空再扔；To 飞到哪
public partial struct Mine { public bool Bad; }                                                    // Bad 坏的，碰了也不响
