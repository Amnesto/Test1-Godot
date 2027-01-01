using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Era.Sim;

public struct USnap // 一个编队给画面和界面看的样子
{
    public int FpvMax, FpvStock, FpvSec; public bool FpvBusy, FpvBlocked; // 余机不含正在操控的这一架
    public bool AirReady, AirReturning; public int RearmSec; // 按模拟时间向上取整，地勤完成前至少还剩一秒
    public int O, N0, N, Tgt, RideIn, Files; public byte Fac; public UState State; public Form Form; public Ord Ord; public bool Run, Charge, Will, Volley, Danger, Low, Pinned, Spent, CanFire, Engaged; public uint SeenBy; public float X, Z, Dir, Hw, Hd, Morale, MoraleMax, MoraleTrend, Fat, Sup, Shock, Cover, Ammo, Dis, Speed, Still, ShotT, LastHit, OrdX, OrdZ, OrdDir; public int GunO, GunN, Veh, AirO, AirN;
}
public struct GSnap { public int Un; public string Model; public float X, Y, Z, Dir, Pitch, T0, Roll, Odo, LimX, LimZ, LimDir; public int Crew; public uint Nags; public bool Set, Limbered, Moving, Dead, Off; public Hand6 Hand; } // Off：这支炮队还没到场，不画
public struct VSnap { public int Un; public string Key; public float X, Y, Z, Dir, Pitch, Roll, Sp, OdoL, OdoR, FireT, DeadT, Hp, Soot, TossT; public bool Dead, Burning, Immobile; public byte TrackL, TrackR; public bool Impact, Pierced, Stunned, Opt, Ring, Gun; public Tur8 Tur, El, ShotT; public int Holes; }
public struct PSnap { public int Un, I; public string Key; public float X, Y, Z, H, P, R, V, Rotor, ShotT, DeadT; public bool Dead, Burning, Gone, Gear; public uint Cut; public int Bombs, Rockets; }
[System.Runtime.CompilerServices.InlineArray(8)] public struct Tur8 { float _a; }

// 某一刻的战场，画面线程只读这个。两份快照之间插值
public sealed class Snap
{
    public float T; public int Tick; public bool Over; public int Winner; public float[] X, Y, Z, Dir, V, T0, StT, Dk, WalkT, WalkA, Tm, Sw, ShotT, HitT, Deep, Stun, DeadT, Kx, Kz, Shield; public Do[] St; public Pose[] Sta, StP; public byte[] Alive, Up, Wounds, Fall; public Mount[] Mnt; public int[] Foe; public short[] In, Arm, Mag; public Cause[] DeadBy; public ShieldAt[] ShAt;
    public USnap[] U = []; public readonly List<GSnap> Guns = []; public readonly List<VSnap> Vehs = []; public readonly List<PSnap> Planes = []; public Flying[] Fly = []; public int NFly; public readonly List<Ev> Events = []; public float[] Str = []; public GoalSnap[] Goals = [];
    static void Cp<T>(T[] a, ref T[] b) { if (b == null || b.Length != a.Length) b = new T[a.Length]; Array.Copy(a, b, a.Length); }
    public void Take(Battle b)
    {
        var m = b.M; T = b.T; Tick = b.Tick; Over = b.Over; Winner = b.Winner; Cp(m.X, ref X); Cp(m.Y, ref Y); Cp(m.Z, ref Z); Cp(m.Dir, ref Dir); Cp(m.V, ref V); Cp(m.T0, ref T0); Cp(m.StT, ref StT); Cp(m.Dk, ref Dk); Cp(m.WalkT, ref WalkT); Cp(m.WalkA, ref WalkA); Cp(m.Tm, ref Tm); Cp(m.Sw, ref Sw); Cp(m.ShotT, ref ShotT); Cp(m.HitT, ref HitT); Cp(m.Deep, ref Deep); Cp(m.Stun, ref Stun); Cp(m.DeadT, ref DeadT); Cp(m.Kx, ref Kx); Cp(m.Kz, ref Kz); Cp(m.Shield, ref Shield);
        Cp(m.St, ref St); Cp(m.Sta, ref Sta); Cp(m.StP, ref StP); Cp(m.Alive, ref Alive); Cp(m.Up, ref Up); Cp(m.Wounds, ref Wounds); Cp(m.Fall, ref Fall); Cp(m.Mnt, ref Mnt); Cp(m.Foe, ref Foe); Cp(m.In, ref In); Cp(m.Arm, ref Arm); Cp(m.Mag, ref Mag); Cp(m.DeadBy, ref DeadBy); Cp(m.ShAt, ref ShAt);
        if (U.Length != b.Units.Count) U = new USnap[b.Units.Count]; Guns.Clear(); Vehs.Clear(); Planes.Clear(); if (Str.Length != b.Fac.Count) Str = new float[b.Fac.Count]; for (int f = 0; f < Str.Length; f++) Str[f] = b.Fac[f].Str; b.GoalsTo(ref Goals);
        for (int i = 0; i < U.Length; i++)
        {
            var u = b.Units[i]; var q = new USnap { O = u.O, N0 = u.N0, N = u.N, Tgt = u.Tgt?.Id ?? -1, RideIn = u.RideIn, Files = u.Files, Fac = u.Fac, State = u.State, Form = u.Form, Ord = u.Order.T, Run = u.Run, Charge = u.Charge, Will = u.Will, Volley = u.Volley, Danger = u.Danger, Low = u.Low, Pinned = u.Pinned, Spent = u.Spent, CanFire = u.CanFire, Engaged = u.Engaged > 0, SeenBy = u.SeenBy, X = u.X, Z = u.Z, Dir = u.Dir, Hw = u.Hw, Hd = u.Hd, Morale = u.Morale, MoraleMax = u.MoraleMax, MoraleTrend = u.MoraleTrend, Fat = u.Fat, Sup = u.Sup, Shock = u.Shock, Cover = u.Cover, Ammo = u.Ammo, Dis = u.Dis, Speed = u.Speed, Still = u.Still, ShotT = u.ShotT, LastHit = u.LastHit, OrdX = u.Order.X, OrdZ = u.Order.Z, OrdDir = u.Order.HasDir ? u.Order.Dir : float.NaN, GunO = Guns.Count, Veh = -1, AirO = Planes.Count };
            if (u.Brain is SquadBrain { FpvMax: > 0 } team)
            {
                q.FpvMax = team.FpvMax; q.FpvStock = team.FpvStock; q.FpvBusy = team.FpvBusy; q.FpvBlocked = team.FpvBlocked;
                if (!q.FpvBusy && q.FpvStock > 0) q.FpvSec = Math.Max(0, (int)MathF.Ceiling(team.FpvReady - T));
            }
            if (u.Guns != null) foreach (var g in u.Guns) Guns.Add(new GSnap { Off = u.State == UState.Wait, Un = i, Model = g.Model, X = g.X, Y = g.Y, Z = g.Z, Dir = g.Dir, Pitch = g.Pitch, T0 = g.T0, Roll = g.Roll, Odo = g.Odo, LimX = g.LimX, LimZ = g.LimZ, LimDir = g.LimDir, Nags = g.Nags, Crew = g.Crew, Hand = g.Hand, Set = g.Set, Limbered = g.Limbered, Moving = g.Moving, Dead = g.Dead }); q.GunN = Guns.Count - q.GunO;
            if (u.Veh is { } v) { q.Veh = Vehs.Count; var s = new VSnap { Un = i, Key = v.Key, X = v.X, Y = v.Y, Z = v.Z, Dir = v.Dir, Pitch = v.Pitch, Roll = v.Roll, Sp = v.Sp, OdoL = v.OdoL, OdoR = v.OdoR, FireT = v.FireT, DeadT = v.DeadT, Hp = v.Hp, Soot = v.Soot, TossT = v.TossT, Dead = v.Dead, Burning = v.Burning, Immobile = v.Immobile, TrackL = v.TrackL, TrackR = v.TrackR,
                Impact = b.T - v.ImpactT < 3, Pierced = v.Pierced, Stunned = v.Stun > 0, Opt = v.Opt > 0, Ring = v.Ring > 1,
                Gun = v.Ty != null && (uint)v.Ty.Gun < v.Wp.Length && v.Wp[v.Ty.Gun].Ko, Holes = v.Holes.Count }; for (int k = 0; k < 8; k++) { s.Tur[k] = v.Tur[k]; s.El[k] = v.El[k]; s.ShotT[k] = v.ShotT[k]; } Vehs.Add(s); }
            if (u.Air is { } a)
            {
                bool hel = u.K.Hel, left = false, up = false, returning = true;
                float next = float.PositiveInfinity;
                for (int k = 0; k < a.Planes.Count; k++)
                {
                    var p = a.Planes[k];
                    Planes.Add(new PSnap { Un = i, I = k, Key = a.Key, X = p.X, Y = p.Y, Z = p.Z, H = p.H, P = p.P, R = p.R, V = p.V, Rotor = p.Rotor, ShotT = p.ShotT, DeadT = p.DeadT, Dead = p.Dead, Burning = p.Burning, Gone = p.Gone, Gear = p.Gear, Cut = p.Cut, Bombs = p.Bombs, Rockets = p.Rockets });
                    if (p.Dead) continue;
                    left = true;
                    if (p.Gone) { if (hel) next = MathF.Min(next, p.StepT); continue; }
                    up = true;
                    returning &= hel ? a.H == HelSt.Ret || p.St == HelSt.Ret : p.Ph_ == AirPh.Out;
                }
                // 固定翼整队退场后才开始补弹，完成后 Rt 仍保留旧值。直升机逐架自动返回，显示第一架回来的时间。
                if (left && q.State == UState.Ok)
                {
                    q.AirReady = !hel && !up && a.Phase == 0;
                    q.AirReturning = returning && (hel ? up : a.Phase == 1);
                    if (!up && (hel || a.Phase == 2)) q.RearmSec = Math.Max(1, (int)MathF.Ceiling((hel ? next : a.Rt) - T));
                }
            }
            q.AirN = Planes.Count - q.AirO; U[i] = q;
        }
        var L = b.Phys.Live; if (Fly.Length < L.Count) Fly = new Flying[Math.Max(L.Count, Fly.Length * 2)]; L.CopyTo(Fly); NFly = L.Count; Events.AddRange(b.Events); b.Events.Clear();
    }
}

// 在后台线程推进战斗。画面每帧调用一次 Frame，拿 A、B 两份快照和插值比例
public sealed class SimHost
{
    public readonly Battle Battle; public Snap A = new(), B = new(); Snap _back = new(); Task _job; float _acc; int _batch = 1; public float Speed = 1, Alpha, StepMs; public bool Paused; readonly ConcurrentQueue<Action<Battle>> _q = new(); readonly ConcurrentQueue<Action> _done = new();
    public readonly List<Ev> NewEvents = [];                                    // 这一帧新到的事件；画面、声音、界面读完由下一次 Frame 清掉
    public readonly List<Ev> Past = [];                                         // 接手以前就发生了的事（建战场、预演）。Stage.Open 照着补上地形状态和痕迹，不再当新事件播一遍
    public SimHost(Battle b) { Battle = b; A.Take(b); Past.AddRange(A.Events); A.Events.Clear(); B.Take(b); }
    public bool Quiet => Paused && (_job == null || _job.IsCompleted) && _acc < _batch * C.DT; // 停稳了：在下一次取消暂停以前 A、B 两份快照不会再换
    public bool Idle => _job == null || _job.IsCompleted; public Exception Fault; // 后台没有在算；Fault：模拟出错停下来了
    // 收场：等正在算的那一刻算完，不留线程在后面跑
    public void Stop() { Paused = true; if (_job is { IsCompleted: false } j) try { j.Wait(); } catch (AggregateException e) { Console.Error.WriteLine("模拟线程：" + e.GetBaseException()); } }
    public void Post(Action<Battle> f) => _q.Enqueue(f);                         // 下命令：在下一刻开始之前执行
    public void Ask<T>(Func<Battle, T> f, Action<T> then) => _q.Enqueue(b => { var r = f(b); _done.Enqueue(() => then(r)); }); // 查询：结果在之后某一帧回到主线程
    void Drain() { while (_q.TryDequeue(out var f)) try { f(Battle); } catch (Exception e) { Console.Error.WriteLine(e); } }
    public void Frame(float dt)
    {
        NewEvents.Clear(); while (_done.TryDequeue(out var d)) d(); if (_job is { IsFaulted: true } j) { _job = null; Paused = true; Fault = j.Exception.GetBaseException(); throw new Exception("模拟线程出错", j.Exception); } bool idle = _job == null || _job.IsCompleted;
        if (!Paused) _acc += Math.Min(dt, .1f) * Speed; float span = _batch * C.DT;
        if (_acc >= span && idle)
        {
            if (_job != null) { (A, B, _back) = (B, _back, A); NewEvents.AddRange(B.Events); B.Events.Clear(); _acc = Math.Min(_acc - span, span); }
            _batch = Math.Max(1, (int)MathF.Round(Speed / 3)); int n = _batch; _job = Task.Run(() => { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Drain(); for (int i = 0; i < n; i++) Battle.Step(); _back.Events.Clear(); _back.Take(Battle); StepMs = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds / n; });
        }
        else if (Paused && idle && !_q.IsEmpty) _job = Task.Run(() => { Drain(); _back.Take(Battle); });
        Alpha = Math.Clamp(_acc / span, 0, 1);
    }
}
