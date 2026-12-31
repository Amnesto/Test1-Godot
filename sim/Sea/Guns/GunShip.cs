using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 火炮、接舷、船员这一组给大家的块加的字段。写只有这一组写

// 人的因素，都是倍数，初值 1，people.json 按字段名写。Lay 平时瞄得准不准之外、赶着摇摆开火的误差；Fall 看水柱校射的本事；Yield 多容易降旗（大的早降）；Hook 抛钩、搭吊桥的本事；Volley 弓弩火枪放得多快；Serve 炮手少了人还能顶多久；Sickle 有没有长杆镰刀割帆索（0 没有），打的是帆索能被割的船
public sealed partial class Navy { public float Lay = 1, Fall = 1, Yield = 1, Hook = 1, Volley = 1, Serve = 1, Sickle; }
public partial struct Mnt { public bool Twin, Rig; }                                               // Twin 膛里装的是两颗实心弹；Rig 这一发瞄帆和桅
public partial struct Crew { public float Stress; public int Far, Swim; }                            // Stress 压力，越过意志就可能降旗；Far 被俘的人里有几个不在这条船上（落水后被敌人捞走的）；Swim 落水的人里有几个正坐在救生艇上（只给界面看）
public partial struct Link { public int RestA, RestB; }                                              // 跳过去被打回来，到这一步以前不再跳
public partial struct Raft { public int Got; }                                                     // 正在捞他们的那条船已经捞上去几个
public partial struct ShipSnap { public float Stress, Bridge; public byte Hooks; public bool Lit; }  // 压力；乌鸦吊桥放下了几成；钩着几条船；火船点着了没有

public sealed partial class SeaShip { public GunS Gun; partial void MoreGuns() => Gun = new GunS(this); }
public sealed partial class SeaSnap
{
    partial void TakeGuns(SeaBattle b) { for (int i = 0; i < b.Ships.Length; i++) { var s = b.Ships[i]; ref var q = ref S[i]; q.Stress = s.Men.Stress; q.Bridge = s.Gun.Bridge; q.Hooks = s.Gun.Hooks; q.Lit = s.Gun.LitAt >= 0; } }
}

// 一组炮：同一种炮、同一舷、同一层，归一个军官管。一起挑目标、一起测距、一起看水柱校射；各自转、各自装、各自打
[StructLayout(LayoutKind.Auto)] public struct Battery
{
    public short Gun, At, N, Shell; public sbyte Side; public bool Main, Port, Auto, Lob, Aim1; public byte Deck; public Vector3 C; public float Far, Kg;             // 炮表编号；在 GunS.List 里从第几个起、几座；接着装哪种弹；哪一舷（0 不分）；主炮；炮门炮；自动炮；曲射的抛石机；有指挥仪统一瞄准；这一组的中心（船坐标）；最远打多远；一发多重
    public int Tgt, Since, Falls, SeeAt, SolvedAt, LastAt, WaitAt, PickAt; public bool Twin, Held, Blocked, Good;                                         // 打谁（−1 没有）、哪一步开始的；校射过几次；哪一步能看见水柱；哪一步算的射击诸元；上次开火；从哪一步起等着齐射；上次选弹；下一发装两颗；第一轮攒着一起放；自己人挡着；诸元能用
    public float Er, Ed, Kv, Kd, Tof, D, Sup, Side1, Sig, SigE, Cover; public Vector3 To, V, Ax;                                            // 距离估错几米、方向偏几米；估的航速、航向错几成；弹飞几秒；诸元是按多远算的；仰角里除了直瞄线还要抬多少、横里还要偏多少；人瞄得多散（弧度，左右、高低）；烟挡了几成；目标大概在哪、它的速度、它的船身朝向（世界坐标）
    public short Loaded; public float V0, Near;                                                      // 诸元是按哪种弹、多快的初速算的；瞄的不是船中间，是往靠近自己的那一头挪了几米（只有射程很短的家伙这样）
}
[StructLayout(LayoutKind.Auto)] public struct Seen { public int Id; public float D, Br, Worth; }     // 打得着的敌船：编号、大概多远、船坐标里的方位、值多少

// 一条船上炮和人的细账
public sealed class GunS
{
    public readonly Battery[] Bats; public readonly short[] Of, List; public readonly int[] Due; public readonly Seen[] Foes = new Seen[24]; public int FoeN;            // Of 第几座炮归哪一组（−1 不归这里管）；List 按组排好的炮座编号；Due 哪一步放（−1 没定）
    public readonly float Far, Weight, Seats, AimY, Tall; public readonly int GunNeed; public readonly bool Armed;                                        // 最远打多远；全部武器的分量；救生艇坐得下几个；满员要几个炮手；有没有炮；别人瞄这条船的身子瞄多高、这个侧影摊到全长上有多高
    public float PuffL, PuffR, Bridge, Work; public int PuffAtL = -9999, PuffAtR = -9999, HotL = -9999, HotR = -9999; public Vector3 PuffPL, PuffPR; // 两舷攒着的炮烟（千克火药）；吊桥放下几成；这阵子炮手干得多累；上次吐烟、和那一舷交火是哪一步
    public int LitAt = -1, TakeBy = -1, TakeAt = -1, StruckAt = -1, Darts, Shafts, LostMasts, BridgeAt = -9999, WonAt = -9999, Boats, Down0, OnBridge = -1; public byte Hooks; public short WideL = -1, WideR = -1; public bool Closed, Leaving; public float Shook, Iso;        // 火船点着；谁派了小艇来接收、几时到；降旗；剩几支投枪、几支箭；断过几截桅；上次放吊桥；上次易手；已经用掉几个艇位；算过的死伤；吊桥搭在谁身上（−1 没有）；钩着几条；沉了以后结过账没有；正在弃船；挨打受的惊、被围的压力

    public GunS(SeaShip s)
    {
        var H = s.H; var db = s.B.Db; int n = H.Mounts.Length; Of = new short[n]; Due = new int[n]; Array.Fill(Of, (short)-1); Array.Fill(Due, -1); var keys = new List<(int, int, int)>(); var bats = new List<Battery>(); float cal = 0; foreach (ref readonly var m in H.Mounts.AsSpan()) if (Mine(m) && !db.Guns[m.Gun].Auto) cal = MathF.Max(cal, db.Guns[m.Gun].Cal);
        for (int i = 0; i < n; i++)
        {
            ref readonly var m = ref H.Mounts[i]; if (!Mine(m)) continue; var G = db.Guns[m.Gun]; bool port = m.K == MountK.Port, main = !G.Auto && G.Cal >= .75f * cal; int side = port || m.K == MountK.Casemate || m.Side != 0 && !(main && m.K == MountK.Turret) ? m.Side != 0 ? m.Side : MathF.Sign(MathF.Sin(m.Dir)) : 0;
            var key = (m.Gun, side, port ? m.Deck : 0); int k = keys.IndexOf(key); if (k < 0) { k = keys.Count; keys.Add(key); var a = db.AmmoOf(G.Shells.Length > 0 ? G.Shells[0] : 0); bats.Add(new Battery { Gun = m.Gun, Side = (sbyte)side, Main = main, Port = port, Auto = G.Auto, Lob = G.Old && G.ElMin > .2f, Deck = m.Deck, Tgt = -1, SeeAt = -1, SolvedAt = -9999, LastAt = -9999, WaitAt = -1, PickAt = -9999, Shell = G.Shells.Length > 0 ? G.Shells[0] : (short)-1, Kg = a.M, Held = true, Aim1 = s.K.Director && main && !port }); }
            Of[i] = (short)k; var b = bats[k]; b.N++; b.C += m.P; bats[k] = b;
        }
        Bats = [.. bats]; var list = new List<short>(); for (int k = 0; k < Bats.Length; k++) { ref var b = ref Bats[k]; b.At = (short)list.Count; b.C /= b.N; for (int i = 0; i < n; i++) if (Of[i] == k) list.Add((short)i); float el = H.Mounts[list[b.At]].ElMax; if (b.Shell >= 0) foreach (short q in db.Guns[b.Gun].Shells) { if (Gunnery.Sort(db, q) is ShellK.Grape or ShellK.Chain) continue; var a = db.AmmoOf(q); b.Far = MathF.Max(b.Far, s.B.Sys.Shots.Range(a, a.V0, el)); } Far = MathF.Max(Far, b.Far); }
        List = [.. list]; int left = 0, right = 0, mid = 0; for (int i = 0; i < n; i++) { ref readonly var m = ref H.Mounts[i]; Weight += Gunnery.Heft(db, m, m.Barrels); if (!Mine(m)) { if (m.Gun >= 0) mid += db.Guns[m.Gun].Crew * m.Barrels; continue; } int c = db.Guns[m.Gun].Crew * m.Barrels; if (m.K != MountK.Port) mid += c; else if (m.Side > 0) left += c; else right += c; }
        // 看得见的侧影的中间有多高：船舷，加上甲板室、铁甲堡这些盒子和炮塔。烟囱、雷达、桅不算。船舷很低的铁甲舰，照着船舷瞄就全打在水里
        float see = H.L * H.Fb, mom = see * H.Fb * .5f; foreach (ref readonly var p in H.Parts.AsSpan()) { if (p.K is 3 or 5 or 6 or 7 or 12) continue; float low = MathF.Max(H.Fb, p.C.Y - p.Half.Y), top = p.C.Y + p.Half.Y; if (top <= low) continue; float q = 2 * p.Half.Z * (top - low); see += q; mom += q * (top + low) * .5f; } foreach (ref readonly var p in H.Plates.AsSpan()) if (p.Place is ArmourAt.Side or ArmourAt.Upper && p.Y1 > H.Fb + .5f) { float q = (p.Z1 - p.Z0) * (p.Y1 - H.Fb); see += q; mom += q * (p.Y1 + H.Fb) * .5f; } foreach (ref readonly var m in H.Mounts.AsSpan()) if (m.K == MountK.Turret && m.Gun >= 0 && m.Mate >= 0) { float tall = 2 * MathF.Max(0, m.P.Y - H.Fb), q = tall * db.Guns[m.Gun].Len; see += q; mom += q * (H.Fb + tall * .5f); } AimY = see > 0 ? mom / see : H.Fb * .5f; Tall = see / MathF.Max(1, H.L);
        GunNeed = mid + Math.Max(left, right); Armed = Bats.Length > 0; bool iron = s.T.Hull is Hull0.Iron or Hull0.Steel; Seats = s.T.Crew * (iron ? .85f : s.H.L > 28 && s.T.Rowers == 0 ? .3f : .06f); Darts = s.T.Marines * 3; Shafts = (int)(s.T.Marines * MathF.Max(.15f, s.T.BowFrac) * 40);
    }
    // 归这一组管的炮座：近防炮归航空，发射架、发射管不是炮
    static bool Mine(in MountDef m) => m.Gun >= 0 && m.K is MountK.Port or MountK.Casemate or MountK.Pivot or MountK.Turret or MountK.Open or MountK.Ballista or MountK.AaGun;
}
