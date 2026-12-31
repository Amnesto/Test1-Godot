using System;
using System.Collections.Generic;

namespace Era.Sim.Sea;

public enum SeaForm : byte { Auto, Line, Two, Abreast, Wedge, Ring }                              // 队形：自动、单纵、双纵、横队、楔形、环形

// 界面选中好几条船时，把一条命令拆成每条船一条：谁领头、谁打谁、各站哪。只看快照和不变的东西，在主线程调，不碰正在跑的模拟。
// 正式的拆法由指挥那一组写（sim/Sea/Mind/ 里实现 SplitX）；没有时每条船领同样的命令，走路保持相互的位置
public static partial class SeaOrders
{
    // sel 选中的船（只许是自己的）；o 里 Go 的 Arg 是队形 SeaForm；to 不清空，往后加
    public static void Split(SeaSnap s, SeaShip[] ships, SeaMap map, byte fac, IReadOnlyList<int> sel, SeaOrder o, List<SeaOrder> to)
    {
        if (sel.Count == 0) return; o.Fac = fac; bool done = false; SplitX(s, ships, map, sel, o, to, ref done); if (done) return; float cx = 0, cz = 0; foreach (int i in sel) { cx += s.S[i].P.X; cz += s.S[i].P.Z; } cx /= sel.Count; cz /= sel.Count;
        foreach (int i in sel) { var q = o; q.Ship = i; if (o.C == SeaCmd.Go) { q.X += Math.Clamp(s.S[i].P.X - cx, -1500, 1500); q.Z += Math.Clamp(s.S[i].P.Z - cz, -1500, 1500); } to.Add(q); }
    }
    static partial void SplitX(SeaSnap s, SeaShip[] ships, SeaMap map, IReadOnlyList<int> sel, SeaOrder o, List<SeaOrder> to, ref bool done);
}
