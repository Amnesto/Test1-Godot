using System;
using System.Collections.Generic;

namespace Era.Sim;

public static partial class Registry { static partial void Ai() => Battle.Commanders = (b, f) => new Chief(b, f); }

// 电脑指挥官，每秒想一次。1914 年以前的队伍照网页版 ai2.js 的 General（Chief.Old.cs），以后的照 w1_ai.js、w3_ai.js 的 WGen（Chief.New.cs、Chief.Air.cs）；
// 两种用同一张敌情图（Chief.Look.cs），对手是谁只看“谁打得动谁”（Lore.cs），不看年代。隔着年代打的办法在 Chief.Dash.cs。
// 只用自己这一队看见过的敌人。难度是反应快慢、想得周不周到、看走眼的程度，不改伤害
public sealed partial class Chief : Commander
{
    public enum Job : byte { None, Line, Skirm, Reserve, Fort, Farm }
    enum Role : byte { Meet, Att, Def } enum Mode : byte { Hold, Adv, Prep, Keep, Back }                                  // 后三种近现代才有：准备射击、守住刚夺下的据点、夺回据点
    // 每支队伍记着的事。数字都是“想了几次”，也就是秒
    sealed class Note
    {
        public float Hx, Hz, Hd, Lane; public Job J; public int Cd, Ct, Back, Hold, Fs, Blk, Sq, Hide, Idle, St, Horn, Hw, Sit, Wave, NOrd, Rest, Deaf; public float Late; public bool Set, Rel, Gone, Bare; // Hx Hz Hd 自己的位置；Lane 自己那一路的横坐标；Cd 几秒内不再下新命令
        public int House = -1; public float Dt, Till, Lift = -1, SkX, SkZ, SkT = -1, Bomb, LastT = -99; public Order Last = Order.Of(Ord.Hold); public int N0; public float Hurt = -99;
    }
    public bool Auto;                                                       // 归不归电脑管。人控制的阵营默认不管，玩家打开“副官代管”就管
    public readonly bool[] Hands;                                           // 按编队号：玩家自己带着的队伍，副官不碰
    public int Sent;                                                        // 一共下过多少道命令（测试用）
    public bool CrossEraTactics => _dash || _mow;
    public string Mood => $"{_role} {_mode}{(_dash ? _go ? " 齐冲" : " 摸近" : "")}{(_mow ? " 远远打" : "")} 对手 {(_foe >= 0 ? B.Fac[_foe].Name : "—")}"; // 测试和调试时看它在想什么
    public int Foe => _foe;

    readonly Lore Lo; readonly LandState L; readonly Note[] _a; readonly float _k, _lag, _err; readonly bool _old; int _rn, _st; float _t0 = -1, _t; Role _role; Mode _mode = Mode.Hold; float _wait = 18; Goal _pt;
    readonly List<Unit> M = [], I = [], E = [], Steel = [], Pals = [], Planes = [], _tmp = []; readonly float[] _first;   // M 自己能指挥的；I 其中的步兵；E 知道的敌人；Steel 自己打不动的铁皮车；Pals 全队在地上的；Planes 看得见的敌机

    public Chief(Battle b, Faction f) : base(b, f)
    {
        Skill = b.Setup.Factions[f.I].Skill; Auto = !f.Human; Lo = Lore.Of(b); L = b.L; _k = Skill; _old = !f.Era.Modern; _a = new Note[b.Units.Count]; Hands = new bool[b.Units.Count]; _first = new float[b.Units.Count]; Array.Fill(_first, -1); _hs = new int[b.Units.Count]; _hsT = new int[b.Units.Count]; Array.Fill(_hsT, -1);
        _lag = _k < .8f ? 4 : _k < 1.2f ? 1.2f : .4f; _err = _k < .8f ? .4f : _k < 1.2f ? .1f : 0; _free = i => B.Cover.Free(i, _fu.O, _fu.N0); float d = f.HomeDir; Turn(MathF.Sin(d), MathF.Cos(d));
        if (b.Setup.Story is Waterloo day && day.Free != f.I) { _day = day; _w = new Duty[b.Units.Count]; }
    }
    // 玩家打开、关掉副官代管。中途接手从现在的位置重新算起
    public void Take(bool on) { if (on == Auto) return; Auto = on; if (on) { _t0 = -1; Array.Clear(_a); if (_day != null) Array.Clear(_w); } }
    float R01() => B.Rng(1 << 20 | F.I, Use.Ai, _rn++).F();
    float Off(float v) => _err > 0 ? v * (1 + _err * (R01() - .5f) * 2) : v;                          // 看走眼：分数上下飘

    // ---- 坐标：朝敌 A（往前为正）、横着 La ----
    float Fx, Fz, Rx, Rz, _fd; void Turn(float x, float z) { float l = MathF.Max(1e-4f, M0.Hyp(x, z)); Fx = x / l; Fz = z / l; Rx = -Fz; Rz = Fx; _fd = MathF.Atan2(Fx, Fz); }
    float Al(float x, float z) => x * Fx + z * Fz; float La(float x, float z) => x * Rx + z * Rz; float Al(Unit u) => u.X * Fx + u.Z * Fz; float La(Unit u) => u.X * Rx + u.Z * Rz;
    float Px(float a, float l) => a * Fx + l * Rx; float Pz(float a, float l) => a * Fz + l * Rz;
    static float D(Unit a, Unit b) => M0.Hyp(a.X - b.X, a.Z - b.Z); static float D(Unit a, float x, float z) => M0.Hyp(a.X - x, a.Z - z);
    static float Cl(float v, float a, float b) => v < a ? a : v > b ? b : v; static float To(float x, float z, Unit e) => MathF.Atan2(e.X - x, e.Z - z); static float To(Unit u, Unit e) => MathF.Atan2(e.X - u.X, e.Z - u.Z);
    static bool Ok(Unit u) => u.State == UState.Ok && u.N > 0 && u.Veh?.Dead != true; static bool Foot(Unit u) => u.Cls == Cls.Inf; static bool Loose(Unit u) => u.Form == Form.Loose;
    static bool Moving(Unit u) => u.Order.T is Ord.Move or Ord.Garrison or Ord.Pick or Ord.Load or Ord.Land or Ord.Home || u.Order.T == Ord.Attack && u.Speed > .3f;
    static bool Storming(Unit u) => u.Order.T == Ord.Attack && u.Charge;

    // ---- 下命令。重复的不发，免得队伍原地打转 ----
    bool Send(Unit u, in Order o)
    {
        var a = _a[u.Id]; if (u.Low && !u.K.Modern && (o.T is Ord.Move or Ord.Attack or Ord.Form)) { var s = Order.Of(Ord.Stance); s.V = (int)Pose.Prone; B.Cmd(u, s); }  // 趴着的队伍先站起来
        bool ok = B.Cmd(u, o); a.Last = o; a.LastT = _t; if (ok) { Sent++; a.NOrd++; } return ok;
    }
    static bool Near(in Order a, in Order b, float r) => a.T == b.T && a.House == b.House && M0.Hyp(a.X - b.X, a.Z - b.Z) < r;
    bool Go(Unit u, float x, float z, float dir, bool run, int files = 0)
    {
        x = Cl(x, 15 - B.Half, B.Half - 15); z = Cl(z, 15 - B.Half, B.Half - 15); var a = _a[u.Id]; var o = Order.Move(x, z, run); o.Dir = M0.Wrap(dir); o.HasDir = true; o.Files = files; float d = D(u, x, z), tol = Cl(d * .13f, 9, 45);  // 目标还远，挪了一点就不重发
        if (u.Order.T == Ord.Move && (Near(u.Order, o, tol) || Near(a.Last, o, tol)) && u.Run == run) return true; if (u.Order.T == Ord.Hold && d < 6 && MathF.Abs(M0.Wrap(u.Dir - dir)) < .35f) return true;
        if (u.Order.T == Ord.Hold && Near(a.Last, o, 9) && _t - a.LastT < 8) return true; return Send(u, o);                                                             // 刚去过、已经停下来的地方，走不到就算了
    }
    bool Hit(Unit u, Unit e, bool run = true) { if (u.Order.T == Ord.Attack && u.Order.Target == e.Id && u.Charge) return true; return Send(u, Order.Attack(e.Id, true, run)); }
    bool Shoot(Unit u, Unit e) { if (u.Order.T == Ord.Attack && u.Order.Target == e.Id && !u.Charge) return true; return Send(u, Order.Attack(e.Id)); }
    void Halt(Unit u) { if (u.Order.T != Ord.Hold) Send(u, Order.Of(Ord.Halt)); }
    bool Shape(Unit u, Form f) { if (u.Form == f) return true; var a = _a[u.Id]; if (a.Last.T == Ord.Form && a.Last.Form == f && _t - a.LastT < 6) return true; var o = Order.Of(Ord.Form); o.Form = f; return Send(u, o); }
    void Lie(Unit u, bool on) { if (u.Low == on) return; var o = Order.Of(Ord.Stance); o.V = (int)Pose.Prone; if (B.Cmd(u, o)) Sent++; }

    public double Spent; public long Garbage;                              // 一共想了多少毫秒、分配了多少字节（界面的性能面板和测试用）
    public override void Step() { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), g0 = GC.GetAllocatedBytesForCurrentThread(); Do1(); Garbage += GC.GetAllocatedBytesForCurrentThread() - g0; Spent += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
    void Do1()
    {
        if (!Auto || B.Over) return; _t = B.T; _rn = 0; _st++; Look(); if (_day != null) { if (_t0 < 0) _t0 = _t; _foe = 1 - F.I; Day(); return; } if (_t0 < 0) { _t0 = _t; Begin(); } if (M.Count == 0 && !HasAir) return; Rivals(); Front(); Lead(); Share(); Oblique();
        foreach (var u in M) { var a = _a[u.Id]; if (a.Cd > 0) a.Cd--; if (u.N < a.N0) { a.N0 = u.N; a.Hurt = _t; } }
        if (_old) Old(); else New();
    }
    float T => _t - _t0; Note Note1(Unit u) => _a[u.Id] ??= new Note { Hx = u.X, Hz = u.Z, Hd = u.Dir, Lane = La(u), N0 = u.N, J = Foot(u) ? Job.Line : Job.None };

    // ---- 开战：看看自己是攻是守，据点在哪 ----
    void Begin()
    {
        _pt = B.Goals.Count > 0 && B.Goals[0].K == GoalK.Point ? B.Goals[0] : null; _role = B.DefTeam < 0 ? Role.Meet : B.Defends(F) ? Role.Def : Role.Att; Rivals(); if (_foe < 0) return;
        Front(); if (_old) BeginOld(); else BeginNew(); Green();
    }
}
