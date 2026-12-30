using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 车上一件武器现在的样子
public sealed class VehArm
{
    public float Tm, Gap, BlkT; public int Tgt = -1, Man = -1, N, Left, Ammo, Ze = -1, Zn; public bool Ko, Up;     // Tm 装填还要几秒；Tgt Man 打谁；N 打过几个点射；Left 这个点射还剩几发；Ammo 导弹还剩几枚；Ze Zn 连着打同一个目标几发了；Ko 打坏了；Up 射界或视线被挡住；V 瞄准那一刻的初速，Gap 弹道下坠的角度，Kp Ks 这个点射的命中、散布系数
    public WeaponDef W; public Vector3 V; public float Kp, Ks;                                                      // W 这一发、这个点射用哪种弹
}

public sealed partial class VehRec
{
    public VehType Ty; public Unit U; public VehArm[] Wp = [];
    // 车组：第 i 个人 Cs 2 好 1 伤 0 死，坐在 At[i]；座位 k 上是 Hd[k]（−1 空着），Rdy[k] 之后才坐稳
    public byte[] Cs = []; public sbyte[] At = [], Hd = []; public float[] Rdy = [], CsT = [];
    // 部件：0 好 1 伤 2 坏。Soot 熏黑多少，Btn 舱盖关着，Pried 舱盖被人撬开了
    public byte Eng, Trn, Fuel, Amm, Ring, Opt; public float Soot; public bool Btn, Pried;
    // 开车
    public List<Vector2> Way; public int Wi; public float FDir = float.NaN, StuckT, BackT, BlkT, BrkD, Yaw, HoldT; public int BlkN; public bool InT, Rev, Odd; public string Halt;  // FDir 原地要转到的方向；StuckT 陷住、抛锚还要几秒；BackT 正在往后倒；Halt 为什么动不了，界面用
    // 挨打
    public float Stun, Pen, FirT = -1, OutT = -1, Abn, Rep, HitT = -99, CookT = -1, FireEnd, TossT = -1, NearT; public byte FirS, Why; public bool FirQ, Fixing; public int DirTick = -9, ByMan = -1, ByUnit = -1, WreckId = -1; public byte ByFac = 255; public float FromX, FromZ;
    // FirT 什么时候起的火，FirS 1 油箱 2 发动机 3 弹药；OutT 什么时候弃车；Why 怎么完的：1 车组全没 2 烧毁 3 殉爆 4 弃车；CookT 残骸里的炮弹什么时候响；TossT 炮塔掀飞的时间
    // 载人
    public readonly List<(int Un, bool Now)> Unl = []; public readonly float[] DoorT = [0, 0]; public float LoadT = -99;
    // 姿态：每刻算一次的三个轴，弹道和装甲都用它。Ax 左 Ay 上 Az 前
    public Vector3 Pos, Ax = Vector3.UnitX, Ay = Vector3.UnitY, Az = Vector3.UnitZ;
    public void Frame() { var (s, c) = MathF.SinCos(Dir); var (sp, cp) = MathF.SinCos(Pitch); var (sr, cr) = MathF.SinCos(Roll); Pos = new(X, Y, Z); Az = new(s * cp, sp, c * cp); var x = new Vector3(c * cr, sr, -s * cr); Ay = Vector3.Normalize(Vector3.Cross(Az, x)); Ax = Vector3.Cross(Ay, Az); }
    public Vector3 World(Vector3 l) => Pos + Ax * l.X + Ay * l.Y + Az * l.Z;
    public Vector3 Dirw(Vector3 l) => Ax * l.X + Ay * l.Y + Az * l.Z;
    public Vector3 Local(Vector3 w) { w -= Pos; return new(Vector3.Dot(w, Ax), Vector3.Dot(w, Ay), Vector3.Dot(w, Az)); }
    public Vector3 Localv(Vector3 w) => new(Vector3.Dot(w, Ax), Vector3.Dot(w, Ay), Vector3.Dot(w, Az));
    public static Vector3 Rot(Vector3 p, float a) { var (s, c) = MathF.SinCos(a); return new(c * p.X - s * p.Z, p.Y, s * p.X + c * p.Z); }     // 车身坐标 → 转了 a 的炮塔坐标；−a 是反过来
    public float TurA(int i) => Ty.U[i].W >= 0 ? Tur[Ty.U[i].W] : 0;

    public int Alive_ { get { int n = 0; foreach (byte c in Cs) if (c > 0) n++; return n; } }
    // 座位 k 上的人本事如何：1 本行，.72 顶替的，受伤再 ×.75；0 没人或者还没坐稳
    public float Man(int k, float t) { if (k < 0 || k >= Hd.Length) return 0; int c = Hd[k]; if (c < 0 || Cs[c] == 0 || Rdy[k] > t) return 0; return (c == k ? 1 : .72f) * (Cs[c] == 1 ? .75f : 1); }
    // 某个人在车身坐标里的脚下位置
    public Vector3 Feet(int man) { var q = Ty.S[At[man]]; var p = new Vector3(q.X, q.Y, q.Z); if (q.Tu < 0) return p; var u = Ty.U[q.Tu]; return Rot(p, -TurA(q.Tu)) + new Vector3(u.X, u.Y, u.Z); }
    public float Exposed => Pried ? MathF.Max(Ty.Op, .3f) : Ty.Op;                         // 敞着顶的程度
    public bool Dead_(int w) => Wp[w].Ko;

    public void Setup(Unit u, VehType t)
    {
        U = u; Ty = t; Key = t.Key; Hw = t.V.Wid / 2; Hl = t.V.Len / 2; Hh = t.V.Hgt / 2; Mass = t.Mass; Open = t.Op >= .35f; int n = t.S.Length; Cs = new byte[n]; Array.Fill(Cs, (byte)2); At = new sbyte[n]; Hd = new sbyte[n]; for (int i = 0; i < n; i++) At[i] = Hd[i] = (sbyte)i; Rdy = new float[n]; CsT = new float[n];
        Wp = new VehArm[t.V.W.Length]; for (int i = 0; i < Wp.Length; i++) { Wp[i] = new VehArm { Tm = 1 + i * .7f, Ammo = t.V.W[i].N, W = i < t.Fits.Length ? t.Fits[i].Main : null }; Tur[i] = TurP[i] = t.V.W[i].A; }
    }
    // 还能跑多快、整车还剩几成：给界面、胜负、电脑用
    public void Cond()
    {
        Mob = (Eng > 0 ? .5f : 1) * (Trn > 0 ? .6f : 1) * (TrackL == 1 || TrackR == 1 ? .6f : 1); int g = 0, ok = 0; for (int i = 0; i < Wp.Length; i++) if (Ty.Cal <= 0 || Ty.V.W[i].K == 'g') { g++; if (!Wp[i].Ko) ok++; }
        Hp = Math.Clamp(.10f + .42f * Alive_ / MathF.Max(1, Cs.Length) + .22f * (Immobile ? 0 : Mob) + .26f * (g == 0 ? 1 : (float)ok / g), .05f, 1);
    }
}
