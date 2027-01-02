using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Era.Sim;

public enum Rule : byte { Meet, Hold, Brawl }                       // 遭遇、攻守（第 0 个阵营进攻）；三队以上的大乱斗。两队的大乱斗用前两种
public enum Sky : byte { Sun, Clear, Dull, Mist, Rain, Snow }

// 开一仗需要的全部信息。由 Setup 模块填好
public sealed class BattleSetup
{
    public bool Wide => Factions.Exists(f => f.Era is "m0" or "m2");
    public Story Story; public bool Wet; public string MapFile, Title; public uint Seed = 1; public Rule Rule; public float TimeLimit = 1200, Sight = 900; public Sky Sky; public float Hour = 12; public bool Night;
    public readonly List<FactionSetup> Factions = []; public (float x, float z, float r, string name)? Point; public Vector3 Wind;
}
public sealed class FactionSetup { public string Nation, Era, Name; public int Team = -1; public bool Human; public float HomeX, HomeZ, HomeDir, Skill = 1; public float R = 1, G = 1, B = 1; public bool Attacker; public Vector2[] Zone; public readonly List<UnitSetup> Units = []; } // Zone：布阵区，凸多边形（x、z），由 Skirmish 填
public sealed class UnitSetup { public string Kind, Name; public int Men; public float X, Z, Dir; public Form Form = Form.Line; public int House = -1, Fort = -1, Tag, Files; public bool Wait, Extra; public string Group; } // Files：一排几个人，0 按队形自己定；Wait 还在路上，剧本到点放进来；Extra 外来的援军，不算进家底；Group 界面上编在哪一组

// 一场仗。画面、界面、测试程序都只经过这个类
public sealed partial class Battle
{
    public float Half => L.D.Radius;
    public float Edge => Half - 12;
    public readonly BattleSetup Setup; public readonly GameDb Db = GameDb.Get; public readonly PhysDb Ph = PhysDb.Get; public readonly LandState L; public readonly Men M; public readonly List<Unit> Units = []; public readonly List<Faction> Fac = []; public readonly Grid Grid;
    public readonly Phys Phys; public readonly Bodies Bodies; public readonly Sight Sight; public readonly Nav Nav; public readonly Cover Cover; public readonly List<IHulls> Hulls = []; public readonly List<ISystem> Systems = [];
    public readonly uint Seed; public float T, OverT; public int Tick; public bool Over; public int Winner = -1; public bool Serial;                // Serial：测试用，全部单线程
    public readonly List<Ev> Events = [];                             // 这一刻发生的事；取走后清空
    public float SightMax; public Vector3 Wind;

    // 各模块登记自己：按兵种给编队装脑子、给阵营装指挥官。返回 null 表示不归我管
    public static readonly List<Func<Battle, Unit, Brain>> Brains = []; public static Func<Battle, Faction, Commander> Commanders; public static readonly List<Func<Battle, ISystem>> Mods = [];

    public Battle(BattleSetup s)
    {
        Setup = s; Seed = s.Seed; SightMax = s.Sight; Wind = s.Wind; L = new LandState(LandData.Load(s.MapFile, s.Wide)); Grid = new Grid(L.D.Radius); int n = 0; Registry.Init();
        for (int f = 0; f < s.Factions.Count; f++)
        {
            var q = s.Factions[f]; var F = new Faction { I = (byte)f, Team = q.Team < 0 ? f : q.Team, Name = q.Name ?? Db.Nat[q.Nation].Name, Nation = q.Nation, Era = Db.Era[q.Era], Human = q.Human, HomeX = q.HomeX, HomeZ = q.HomeZ, HomeDir = q.HomeDir, R = q.R, G = q.G, B = q.B }; Fac.Add(F);
            foreach (var u in q.Units) { var k = Db.Kind[u.Kind]; int men = Math.Max(1, u.Men > 0 ? u.Men : k.Men); var U = new Unit { Id = Units.Count, Fac = (byte)f, Kind = u.Kind, K = k, Cls = k.Cls, Big = k.Big, Horse = k.Horse, Pike = k.Pike, Spear = k.Spear, HorseArcher = k.Cls == Cls.Cav && k.Range > 0 && k.Big != BigK.Elephant, Era = F.Era, Name = u.Name ?? k.Label, O = n, N0 = men, N = men, X = u.X, Z = u.Z, Px = u.X, Pz = u.Z, Dir = u.Dir, Form = u.Form, Files = u.Files, Morale = k.Mor, MoraleMax = k.Mor, State = u.Wait ? UState.Wait : UState.Ok, Cost = Math.Max(1, k.Cost), Tag = u.Tag, Extra = u.Extra, Ammo = k.Cls == Cls.Art ? 48 : 60 }; Units.Add(U); F.Units.Add(U); n += men; }
        }
        M = new Men(n); foreach (var u in Units) for (int i = u.O; i < u.O + u.N0; i++) { var r = new Rand(Seed, 0, i, Use.Spawn); M.Un[i] = (short)u.Id; M.Alive[i] = 1; M.Rnd[i] = r.F(); M.Pc[i] = .93f + .15f * r.F(); M.Dir[i] = u.Dir; M.X[i] = u.X; M.Z[i] = u.Z; }
        Nav = new Nav(L); Cover = new Cover(L); L.Nav = Nav; L.Cover = Cover; Phys = new Phys(this); Bodies = new Bodies(this); Sight = new Sight(this); foreach (var m in Mods) Systems.Add(m(this));
        foreach (var u in Units) { foreach (var f in Brains) if ((u.Brain = f(this, u)) != null) break; u.Brain ??= new IdleBrain(this, u); }
        foreach (var u in Units) { Ph.Equip(this, u); u.Brain.Deploy(); if (u.State == UState.Wait) for (int i = u.O; i < u.O + u.N0; i++) M.Set(i, Do.Off, 0); } foreach (var s2 in Systems) s2.Start(); for (int i = 0; i < n; i++) { M.Y[i] = L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Px[i] = M.X[i]; M.Py[i] = M.Y[i]; M.Pz[i] = M.Z[i]; M.Pdir[i] = M.Dir[i]; }
        s.Story?.Start(this); foreach (var f in Fac) if (Commanders != null) f.Cmd = Commanders(this, f);
        // 先让电脑完成部署，双方第一次计算视野时就使用最终位置。
        foreach (var f in Fac) f.Cmd?.Deploy();
        Grid.Build(M); Sight.Step(); foreach (var f in Fac) f.Str0 = Strength(f);
    }

    public bool Foe(byte a, byte b) => a != b && Fac[a].Team != Fac[b].Team;
    public bool Foe(Unit a, Unit b) => Foe(a.Fac, b.Fac);
    public Rand Rng(int id, Use u, int n = 0) => new(Seed, Tick, id, u, n);
    public void Say(in Ev e) { var q = e; q.Time = T; Events.Add(q); }          // 只能在串行阶段调用；并行阶段放进 U.Out.Evs
    public bool Cmd(Unit u, in Order o) => !Over && u.State == UState.Ok && (u.N > 0 || u.Cls == Cls.Air) && Give(u, o);
    // 坐在车里、机舱里的班，还有上车的命令，先问载具：null 是不归它管
    public readonly List<ICarrier> Carriers = []; bool Give(Unit u, in Order o) { if (u.Veh == null && u.Air == null) foreach (var c in Carriers) if (c.Ride(u, o) is { } r) return r; return u.Brain.Cmd(o); }

    void Each(Action<Unit> f) { if (Serial || Units.Count < 8) { foreach (var u in Units) f(u); return; } Parallel.For(0, Units.Count, i => f(Units[i])); }

    // 一刻 0.05 秒。顺序固定；同一阶段里各队互不影响，所以线程多少结果都一样
    public void Step()
    {
        T += C.DT; Tick++; Array.Copy(M.X, M.Px, M.N); Array.Copy(M.Y, M.Py, M.N); Array.Copy(M.Z, M.Pz, M.N); Array.Copy(M.Dir, M.Pdir, M.N); foreach (var u in Units) { u.Px = u.X; u.Pz = u.Z; if (u.Guns != null) foreach (var g in u.Guns) { g.Px = g.X; g.Py = g.Y; g.Pz = g.Z; g.Pdir = g.Dir; } }
        Grid.Build(M);                                                                                // 1 空间格子
        if (Tick % 10 == 0) Sight.Step();                                                             // 2 谁看得见谁，每秒两次
        if (!Over) foreach (var f in Fac) if (f.Cmd != null && !f.Out && Tick % C.HZ == (f.I * 7 + 3) % C.HZ) f.Cmd.Step(); // 3 指挥官，每秒一次，错开
        foreach (var u in Units) if (u.Here) u.Brain.Think();                                         // 4 各队的命令、士气
        foreach (var s in Systems) s.Think();
        Each(u => { u.Out.Clear(); if (u.Here) u.Brain.Men(); });                                     // 5 走位
        foreach (var s in Systems) s.Move();                                                          //   车、飞机、马队移动
        Bodies.Step();                                                                                // 6 碰撞、撞击、踩踏、站到地面上
        Each(u => { if (u.Here) u.Brain.Act(); });                                                    // 7 开火、出手
        foreach (var s in Systems) s.Act();
        foreach (var u in Units) { foreach (var e in u.Out.Evs) Say(e); }
        Phys.Step();                                                                                  // 8 弹道、近战、爆炸、火焰，结算伤亡（调用 Hurt）
        foreach (var s in Systems) s.After();
        L.Step(this); L.Tumbling(this); if (Tick % C.HZ == 0) { if (!Over) Setup.Story?.Second(); Judge(); }                                                  // 9 房屋、火势、路网；10 胜负
    }

    // 士兵受伤的唯一入口，只在串行阶段调用
    public void Hurt(int i, Outcome o, Cause by, int byMan, int byUnit, byte byFac, float fx, float fz, Zone z = Zone.Thorax, float push = 0)
    {
        if (o == Outcome.None || M.Alive[i] == 0) return; var u = Units[M.Un[i]];
        if (o == Outcome.Stunned || o == Outcome.Wounded) { if (o == Outcome.Wounded) { M.Wounds[i]++; if (M.Wounds[i] >= 3) { Hurt(i, Outcome.Disabled, by, byMan, byUnit, byFac, fx, fz, z, push); return; } } else { var r = Rng(i, Use.Stun); M.Stun[i] = MathF.Max(M.Stun[i], T + r.R(1.5f, 6)); } u.Brain.OnHurt(i, o, by); return; }
        bool counted = M.Alive[i] == 1; M.Alive[i] = 0; M.DeadT[i] = T; M.DeadBy[i] = by; float dx = M.X[i] - fx, dz = M.Z[i] - fz, d = MathF.Max(.01f, M0.Hyp(dx, dz)); M.Kx[i] = dx / d * push + M.V[i] * MathF.Sin(M.Dir[i]) * .5f; M.Kz[i] = dz / d * push + M.V[i] * MathF.Cos(M.Dir[i]) * .5f; var q = Rng(i, Use.Fall); float a = MathF.Abs(M0.Wrap(MathF.Atan2(-dx, -dz) - M.Dir[i])); M.Fall[i] = (byte)(a < 1.6f ? q.P(.62f) ? 1 : 2 : q.P(.7f) ? 0 : 2); M.St[i] = Do.Dead; M.T0[i] = T; M.V[i] = 0; if (M.In[i] >= 0 && L.Top(M.In[i])) Walls.Slain(this, i);
        if (!counted) return; u.N--; Fac[u.Fac].Lost++; if (byFac < Fac.Count && Foe(byFac, u.Fac)) { Fac[byFac].Kills++; if (byUnit >= 0 && byUnit < Units.Count) Units[byUnit].Kills++; } u.LastHit = T; var l = new Loss(i, by, byMan, byUnit, byFac, fx, fz, z, o == Outcome.Dead); u.Brain.OnLoss(l); LossX(u, l); Say(new Ev { T = EvT.Fall, P = new(M.X[i], M.Y[i], M.Z[i]), A = u.Id, B = i, C = (int)by, Fac = u.Fac });
        if (u.N <= 0 && u.State != UState.Gone && u.Cls != Cls.Air) u.State = UState.Gone;
    }

    // 在路上的部队到了：按设置里的位置站好，从这一刻起看得见、打得着、听命令
    public void Arrive(Unit u)
    {
        if (u.State != UState.Wait) return; u.State = UState.Ok; for (int i = u.O; i < u.O + u.N0; i++) { M.St[i] = Do.Idle; M.T0[i] = T; } u.Brain.Deploy();
        for (int i = u.O; i < u.O + u.N0; i++) { if (M.In[i] < 0) M.Y[i] = L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Px[i] = M.X[i]; M.Py[i] = M.Y[i]; M.Pz[i] = M.Z[i]; M.Pdir[i] = M.Dir[i]; M.V[i] = 0; }
        u.Px = u.X; u.Pz = u.Z;
    }
    partial void LossX(Unit u, in Loss l);                                  // 记战果，在 sim/Rules
    public float Strength(Faction f) { float s = 0; foreach (var u in f.Units) if (!u.Extra && u.State is UState.Ok or UState.Wait && u.Cls != Cls.Gen && u.Cls != Cls.Air) s += u.Cost * (u.Veh != null ? u.Veh.Dead ? 0 : .4f + .6f * u.Veh.Hp : (float)u.N / u.N0); return s; }
}

// 载具、飞机、导弹、火场这类不属于某一支步兵编队的东西
public interface ISystem { void Start(); void Think(); void Move(); void Act(); void After(); }
public interface ICarrier { bool? Ride(Unit u, in Order o); }          // 车辆、直升机：管坐在里头的、正在上去的班的命令

sealed class IdleBrain(Battle b, Unit u) : Brain(b, u)
{
    public override void Deploy() { int f = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(U.N0 * 2))); for (int i = 0; i < U.N0; i++) { U.Spot((i % f - (f - 1) / 2f) * 1f, -(i / f) * 1.2f, out B.M.X[U.O + i], out B.M.Z[U.O + i]); } }
    public override bool Cmd(in Order o) => false; public override void Think() { }
}
