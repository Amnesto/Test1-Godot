using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim.Sea;

// 选中好几条船时一条命令怎么拆：谁领头、谁打谁、各站哪。只看快照
public static partial class SeaOrders
{
    static partial void SplitX(SeaSnap s, SeaShip[] ships, SeaMap map, IReadOnlyList<int> sel, SeaOrder o, List<SeaOrder> to, ref bool done)
    {
        if (sel.Count < 2) return; int n = sel.Count; float cx = 0, cz = 0, len = 0, wide = 0; int oars = 0; foreach (int i in sel) { cx += s.S[i].P.X; cz += s.S[i].P.Z; len = MathF.Max(len, ships[i].H.L); wide = MathF.Max(wide, ships[i].H.B); if (ships[i].T.Prop is Prop.Oar or Prop.OarSail) oars++; } cx /= n; cz /= n; var form = (SeaForm)o.Arg;
        void Put(int i, SeaCmd c, int tgt = -1) { var q = o; q.Ship = i; q.C = c; q.Tgt = tgt; to.Add(q); }
        switch (o.C)
        {
            case SeaCmd.Go:
                {
                    done = true; bool rows = form is SeaForm.Abreast or SeaForm.Wedge or SeaForm.Ring || form is SeaForm.Auto && oars > .6f * n; if (!rows)
                    {
                        // 纵队：头一条去那个点，后面的一条跟一条；每条命令里的点是它最后停的地方，一条挨一条排在头船后面
                        float to0 = o.HasDir ? o.Dir : SeaM.Head(s.S[sel[0]].P.X, s.S[sel[0]].P.Z, o.X, o.Z), back = 0; Put(sel[0], SeaCmd.Go); for (int k = 1; k < n; k++) { back += .95f * (ships[sel[k - 1]].H.L + ships[sel[k]].H.L) + 32; var q = o; q.Ship = sel[k]; q.C = SeaCmd.Follow; q.Tgt = sel[k - 1]; q.X -= MathF.Sin(to0) * back; q.Z -= MathF.Cos(to0) * back; to.Add(q); } return;
                    }
                    // 横着排开：朝着要去的方向，从左到右按现在的左右次序站，免得穿来穿去
                    float h = o.HasDir ? o.Dir : SeaM.Head(cx, cz, o.X, o.Z), sn = MathF.Sin(h), cs = MathF.Cos(h), gap = form == SeaForm.Ring ? 0 : wide * 2.4f + 18, deep = MathF.Max(46, 2 * len); int per = n > 20 ? 16 : 12; if (oars <= n / 2) gap = MathF.Max(gap, 1.6f * len); var L = sel.OrderByDescending(i => (s.S[i].P.X - cx) * sn + (s.S[i].P.Z - cz) * cs).ToList();
                    for (int r = 0; r * per < n; r++) { var row = L.Skip(r * per).Take(per).OrderByDescending(i => (s.S[i].P.X - cx) * cs - (s.S[i].P.Z - cz) * sn).ToList(); for (int k = 0; k < row.Count; k++) { float u = ((row.Count - 1) * .5f - k) * gap, v = -r * deep - (form == SeaForm.Wedge ? MathF.Abs(u) * .55f : 0); if (form == SeaForm.Ring) { float a = C.TAU * (r * per + k) / n, q = MathF.Max(80, n * (1.6f * len + 20) / C.TAU); u = MathF.Sin(a) * q; v = MathF.Cos(a) * q; } var g = o; g.Ship = row[k]; g.X += cs * u + sn * v; g.Z += -sn * u + cs * v; g.Dir = h; g.HasDir = true; to.Add(g); } } return;
                }
            case SeaCmd.Attack: case SeaCmd.Board: case SeaCmd.Ram:
                {
                    if ((uint)o.Tgt >= (uint)ships.Length) return; done = true; var t = s.S[o.Tgt]; var L = sel.OrderBy(i => SeaM.Dist(s.S[i].P.X, s.S[i].P.Z, t.P.X, t.P.Z)).ThenBy(i => i).ToList(); bool small = ships[o.Tgt].H.L < 20 || ships[sel[0]].H.L < 20; int lead = small ? 6 : 3; if (o.C == SeaCmd.Ram) { foreach (int i in L) Put(i, Rams(ships[i]) ? SeaCmd.Ram : SeaCmd.Attack, o.Tgt); return; }
                    if (o.C == SeaCmd.Board) { int k = 0, max = small ? 5 : 2; foreach (int i in L) { if (k < max && ships[i].K.Grapples) { Put(i, SeaCmd.Board, o.Tgt); k++; } else Put(i, SeaCmd.Attack, o.Tgt); } return; }
                    // 近的几条打点中的那条，剩下的两条两条分给它旁边的敌船；旁边没有别的敌船就全打它
                    int team = ships[sel[0]].B.Fac[o.Fac].Team, all = ships.Length; float near = MathF.Max(900, ships[sel[0]].K.CloseIn); var foes = Enumerable.Range(0, all).Where(j => j != o.Tgt && s.S[j].S is SState.Ok or SState.Prize && ships[j].B.Fac[s.S[j].Own].Team != team && s.Know[team * all + j].At > -99999 && SeaM.Dist(s.S[j].P.X, s.S[j].P.Z, t.P.X, t.P.Z) < near).OrderBy(j => SeaM.Dist(s.S[j].P.X, s.S[j].P.Z, t.P.X, t.P.Z)).ToList();
                    for (int k = 0; k < L.Count; k++) { int g = k < lead ? -1 : (k - lead) / 2; Put(L[k], SeaCmd.Attack, g < 0 || foes.Count == 0 ? o.Tgt : foes[g % foes.Count]); } return;
                }
        }
    }
    public static bool Rams(SeaShip s) => s.T.FireShip || s.T.RamK > 0 || s.T.Prop >= Prop.Steam;
}
