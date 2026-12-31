using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 航空、防空、导弹在这里换掉替身；这一组往公用的结构上加的字段也都在这里
public sealed partial class SeaParts { static partial void AirReg(SeaParts p) => p.Air = new SeaSky(); }

public partial struct Msl
{
    public PerFac<int> Since;                                                                       // 哪一队从哪一步起看见它（0 没看见）
    public float Gone0, Far, Worn, Fail;                                                            // Gone0 飞了多远（米）；Far 最多飞多远；Worn 挨了多少打，够 Hp 就掉；Fail 飞到多远出毛病掉下来（0 不会）
    public Vector3 Off; public bool Tried, Water; public byte Miss;                                 // Off 瞄船上哪一点（船坐标）；Tried 干扰已经判过；Miss 丢了目标以后又飞了几个半秒
}
public partial struct Craft
{
    public PerFac<int> Since; public byte Leg, Slot, Grp, A1, A2, Drops, Eyed; public sbyte Side; public int Tail, TailAt; public float Wait, Worn, Gun, Look, Run; public Vector3 Aim; public int Cell; // Leg 这个阶段走到第几小步；Slot 编队里第几号；Grp 母舰的第几种飞机；A1 A2 两种空空导弹还剩几枚；Drops 已经扔了几件；Eyed 哪几队的飞机看见了它（船看见的在 Seen）；Side 从哪边绕；Tail TailAt 谁咬住了我的尾巴、哪一步看见的；Wait Look 计时；Gun 机炮还能打几秒；Run 甲板上滑了多远；Aim 正瞄着哪；Cell 甲板格子
}
public sealed partial class SeaShip { public int ChaffLeft; partial void MoreAir() => ChaffLeft = T.Chaff; }
// 人的因素：AaErr 高炮瞄准误差的倍数；BombErr 投弹误差的倍数（投雷用水下组的 TorpErr）；Dog 空战本事的倍数；Deck 甲板上手脚快慢（大的快）
public sealed partial class Navy { public float AaErr = 1, BombErr = 1, Dog = 1, Deck = 1; }

// 画面和界面要多看的：箔条还剩几发、甲板上每种飞机备好几架整备几架、升降机现在多高、弹射器在不在用
[StructLayout(LayoutKind.Auto)] public struct AirSnap { public int Chaff, Up, Lift, LiftN, Kind, KindN; }  // Up 在天上几架；Lift Kind 在 Lifts、Hangar 里从第几个起
[StructLayout(LayoutKind.Auto)] public struct HangarSnap { public short Def; public byte Role; public int Ready, Rest, Up, Lost, All; }   // 一种飞机：备好的、在整备的、在天上的、没了的、开局多少
public sealed partial class SeaSnap
{
    public AirSnap[] Airs = []; public float[] Lifts = []; public HangarSnap[] Hangar = [];        // Lifts 每部升降机低下去几米（0 和甲板平）
    partial void TakeAir(SeaBattle b) { if (b.Sys.Air is SeaSky k) k.Show(this); }
}
// 这一步挨的机枪弹（打掉多少，还没算进 Worn）、谁打的
public partial struct Craft { public float Take; public int By; }
