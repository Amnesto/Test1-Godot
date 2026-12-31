namespace Era.Sim.Sea;

// 水下和侦察这一组给大家的块加的字段。别的组也能读，写只有这一组写
public sealed partial class SeaShip
{
    public float Loud;                                                                             // 自己多吵：线性的倍数，1 是六十年代核潜艇半速那么响；分贝在 Sub.Noise（130 + 10·lg Loud）
    // 冲着自己来的鱼雷，自己的瞭望或听音发现了才有：WarnId 哪一条（−1 没有）、它往哪个朝向跑、几秒后离得最近、那时离船中多远。舰长躲不躲看这里，不用自己扫池子
    public int WarnId = -1; public float WarnDir, WarnT, WarnMiss;
}
public partial struct Torp { public float Far; }                    // Far 放出去的时候离目标多远（米）：太近了瞭望来不及看见
