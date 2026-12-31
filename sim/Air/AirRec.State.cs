using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 固定翼在哪一段：场外待命 飞向目标 进场投弹扫射 拉出去再来 回家 盘旋巡逻
public enum AirPh : byte { Off, App, Run, Ext, Out, Cap }
// 直升机在干什么：停在地上 起飞 悬停 飞过去 找地方落 攻击 回去加油 回来
public enum HelSt : byte { Gnd, Hov, Go, Land, Atk, Ret, Back }

public sealed partial class AirRec
{
    internal readonly List<int> Assigned = []; // 本次出动已投给哪些地面编队，僚机共用
    public AirType Ty; public Unit U; public byte Phase; public float Rt = -1, CallT = -99; public Order Job = Order.Of(Ord.Hold); public int Sorties, Wave; public float DirIn, Mx, Mz, Err, Erz, CapT; public bool CapOn;  // Phase 0 待命 1 这一趟在飞 2 在补弹；Rt 什么时候补好弹；Job 这一趟的任务；Mx Mz 目标点；Err Erz 这一批投弹手瞄偏了多少
    // 直升机
    public HelSt H; public float Gx, Gz, Gdir = float.NaN, LandT = -99, UnlT = -99, BkX, BkZ, HitT = -99, HitX, HitZ, JinkT, Pop = 16, RetT, HoldT = -9; public bool Unl, Auto; public int Tgt = -1; public float TgtT, StandT; public float Sx = float.NaN, Sz;
    public int Up { get { int n = 0; foreach (var p in Planes) if (!p.Gone && !p.Dead) n++; return n; } }
    public int Left { get { int n = 0; foreach (var p in Planes) if (!p.Dead) n++; return n; } }

    public sealed partial class Plane
    {
        public int I; public AirRec A; public Vector3 Pos, Vel, Ax = Vector3.UnitX, Ay = Vector3.UnitY, Az = Vector3.UnitZ; public float Yaw;                           // 每刻算一次的姿态：Ax 左 Ay 上 Az 前；Yaw 转弯的角速度
        // 固定翼
        public AirPh Ph_; public float Ofs, La, Lift, T, RunDir, BrkT = -9, BrkS = 1, BrkN = -9, DogT, Drop, Slide, RkT, BmT, MsT; public int Pass, Bm, Bm2, Rk, Flr, Dog = -1, DogP, Gt = -1, GtMan = -1, GoN, GunN; public float Am, NoseA, Rem; public bool Dropped, Solo; public Vector2 AimE; public Vector3 Aim; public readonly int[] Ms = new int[3]; public readonly float[] Acc = new float[8]; public bool Lead;
        // 挨打：Cr 人 2 好 1 伤 0 死
        public byte[] Cr = []; public float[] En = [], Tk = []; public float Wl, Wr, Tail, Fuse, Rot, TRot, Kt = 1, Kv = 1, FireT = -1, FireEnd, PilT = -1, SmokeT; public byte FireS; public bool Bad, Fired; public int Pilot; public float FkT = -99, HitT = -99, PressT; public int ByMan = -1, ByUnit = -1, DirTick = -9; public byte ByFac = 255;
        // 掉下去
        public byte Why; public float FallT; public Vector3 W; public bool Down, Glide, Boomed, Lost2; public int WreckId = -1, Jump; public float JumpT = -1, Sag;
        // 直升机
        public float Vx, Vy, Vz, Wh, RotA, Rpm = .84f, RampA; public HelSt St; public float Gx, Gz, Ang, BrkX, BrkZ, NoseH, NoseE, NoseT, StepT; public byte Leg; public int NoseN, NoseTg = -1, NosePl = -1; public readonly float[] DrA = new float[2], DrE = new float[2], DrT = new float[2]; public readonly int[] DrN = new int[2], DrG = [-1, -1]; public int RkN; public bool Seat;
        public bool On => !Gone && !Dead; public float Agl(LandState l) => Y - l.Y(X, Z);

        // R 是坡度：左翼低为正，和转弯方向（航向变大）一致
        public void Frame() { var (s, c) = MathF.SinCos(H); var (sp, cp) = MathF.SinCos(P); var (sr, cr) = MathF.SinCos(-R); Pos = new(X, Y, Z); Az = new(s * cp, sp, c * cp); var x = new Vector3(c * cr, sr, -s * cr); Ay = Vector3.Normalize(Vector3.Cross(Az, x)); Ax = Vector3.Cross(Ay, Az); }
        public Vector3 World(Vector3 l) => Pos + Ax * l.X + Ay * l.Y + Az * l.Z;
        public Vector3 Dirw(Vector3 l) => Ax * l.X + Ay * l.Y + Az * l.Z;
        public Vector3 Local(Vector3 w) { w -= Pos; return new(Vector3.Dot(w, Ax), Vector3.Dot(w, Ay), Vector3.Dot(w, Az)); }
        public Vector3 Localv(Vector3 w) => new(Vector3.Dot(w, Ax), Vector3.Dot(w, Ay), Vector3.Dot(w, Az));
        public int EnginesOut { get { int n = 0; foreach (float e in En) if (e >= 1) n++; return n; } }
        // 能活着操作机枪的射手比例；没有射手的喷气机是 0，老飞机算 1
        public float Gunners { get { int n = 0, a = 0; var s = A.Ty.S; for (int i = 0; i < s.Length; i++) if (s[i].R == 'G') { n++; if (Cr[i] > 0) a++; } return n > 0 ? (float)a / n : A.Ty.D.Jet ? 0 : 1; } }

        public void Setup(AirRec a, int i) { A = a; I = i; var t = a.Ty; Cr = new byte[t.S.Length]; Array.Fill(Cr, (byte)2); En = new float[t.Eng.Length]; Tk = new float[t.Tank.Length]; Pilot = t.Pil; Arm(); }
        // 装满弹药。Am 是还能扫射几秒
        public void Arm() { var t = A.Ty; var f = t.Fit; Am = J.F(t.D.Raw, "am"); Bm = f.NBomb; Bm2 = f.NBomb2; Rk = f.NRocket; Flr = t.Flr; for (int i = 0; i < 3; i++) Ms[i] = i < f.Miss.Length ? f.Miss[i].N : 0; NoseN = f.Nose != null ? f.Nose.Per > 5 ? 28 : 30 : 0; Dropped = false; Drop = 0; Show(); }
        public void Show() { Bombs = Bm + Bm2; Rockets = Rk; }
        // 地勤修一修：伤减到三分之一，换上新的机组
        public void Fix() { Wl *= .35f; Wr *= .35f; Tail *= .35f; Fuse *= .35f; Rot *= .35f; TRot *= .35f; for (int i = 0; i < En.Length; i++) En[i] *= .3f; for (int i = 0; i < Tk.Length; i++) Tk[i] *= .3f; Array.Fill(Cr, (byte)2); Pilot = A.Ty.Pil; PilT = FireT = -1; Burning = false; Fired = false; Cond(); }
        // 伤成什么样：还剩几成、舵面还灵不灵、还能飞多快、该不该回家
        public void Cond()
        {
            var t = A.Ty; int n = Math.Max(1, En.Length); float eng = 0, leak = 0; bool dead = false; foreach (float e in En) { eng += MathF.Min(1, e); if (e >= 1) dead = true; } eng /= n; foreach (float k in Tk) leak = MathF.Max(leak, k); int cr = 0; foreach (byte c in Cr) if (c == 0) cr++; bool ph = Cr[Pilot] < 2; float w = MathF.Max(Wl, Wr);
            Hp = Math.Clamp(1 - (.62f * w + .40f * Tail + .42f * Fuse + .55f * eng + .30f * MathF.Min(1, leak) + .62f * Rot + .55f * TRot + .35f * cr / Cr.Length), .06f, 1); Kt = Math.Clamp(1 - .35f * w - .45f * Tail - (ph ? .25f : 0), .35f, 1); Kv = Math.Clamp(1 - (n > 1 ? .55f : .4f) * eng, .45f, 1);
            Bad = w > .6f || Tail > .6f || Fuse > .7f || dead || leak > .6f || ph || FireT >= 0 || Rot > .55f || TRot > .6f || Hp < .38f;
        }
    }
}