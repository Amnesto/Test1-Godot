using System;
using System.Collections.Generic;

namespace Era.Sim;

// 一支部队的战果。Kills 打倒的敌人；Wrecks 打掉的车和飞机；Worth 打掉的价值；Own 误伤的自己人
public struct Tally { public int Kills, Wrecks, Own; public float Worth; }
public readonly record struct UnitReport(int Id, string Name, string Label, Cls Cls, int N0, int N, bool Broken, int Kills, int Wrecks, float Worth);
// 一方的账。Place 名次（同队同名次，1 最好）；OutAt 第几秒垮的，撑到最后 −1；Men、Lost 是人（含车组）；Kills 打倒的敌人；Own 误伤的自己人和友军；Broken 溃散、打光的部队；CostLost 损失的价值；Causes 倒在什么上头：枪弹箭矢、炮火、白刃、踩踏冲撞、其他；Course 战斗力的走势，每 Report.Step 秒一个数
public sealed class SideReport { public string Name, Nation, Era; public int I, Team, Place; public float OutAt; public float[] Course; public int Men, Lost, Kills, Units, Broken, Vehs, VehLost, Planes, PlaneLost, Own; public float Str, Cost, CostLost; public readonly int[] Causes = new int[5]; public UnitReport[] Best, All; }
// 一队的账：战斗力是各家的平均，其余是各家的和
public sealed class TeamReport { public int Team, Place; public string Name; public float Str; public int Men, Lost, Kills; public SideReport[] Sides; }
public sealed class Report { public int Winner; public string Why; public float Time; public const int Step = 5; public SideReport[] Sides; public TeamReport[] Teams; public static readonly string[] CauseNames = ["枪弹箭矢", "炮火", "白刃", "冲撞踩踏", "火烧、坍塌和其他"]; }

public sealed partial class Battle
{
    Tally[] _tl; int[] _by, _left; int[,] _cause; List<float>[] _course; public Tally TallyOf(int unit) => _tl == null ? default : _tl[unit];
    void NeedTally() { if (_tl != null) return; int n = Units.Count; _tl = new Tally[n]; _by = new int[n]; Array.Fill(_by, -1); _left = new int[n]; _cause = new int[Fac.Count, 5]; _course = new List<float>[Fac.Count]; for (int i = 0; i < _course.Length; i++) _course[i] = new((int)Math.Min(4000, Setup.TimeLimit / Sim.Report.Step + 4)) { 1 }; foreach (var u in Units) _left[u.Id] = Craft(u); }
    static int CauseI(Cause c) => c switch { Cause.Bullet or Cause.Arrow => 0, Cause.Ball or Cause.Blast or Cause.Frag => 1, Cause.Melee => 2, Cause.Trample or Cause.Crash => 3, _ => 4 };

    // 每倒下一个人记一笔，由 Hurt 调用
    partial void LossX(Unit u, in Loss l)
    {
        NeedTally(); _cause[u.Fac, CauseI(l.By)]++; if (l.ByUnit < 0 || l.ByUnit >= Units.Count) return; var by = Units[l.ByUnit]; ref var t = ref _tl[by.Id]; if (!Foe(by, u)) { t.Own++; return; } t.Kills++; _by[u.Id] = by.Id; if (u.Cls is not (Cls.Veh or Cls.Air)) t.Worth += u.Cost / u.N0;
    }
    static int Craft(Unit u) { if (u.Veh != null) return u.Veh.Dead ? 0 : 1; if (u.Air == null) return 0; int n = 0; foreach (var p in u.Air.Planes) if (!p.Dead) n++; return n; }
    // 车和飞机毁了：算在最后打伤乘员的那支部队头上。打坏了车却没伤着人的，由载具模块调用这个说是谁打的
    public void Credit(Unit victim, int byUnit) { NeedTally(); if (byUnit >= 0 && Foe(Units[byUnit], victim)) _by[victim.Id] = byUnit; }
    void StepStats()
    {
        NeedTally(); if (!Over && Tick / C.HZ % Sim.Report.Step == 0) foreach (var f in Fac) _course[f.I].Add(f.Str); foreach (var u in Units) { if (u.Veh == null && u.Air == null) continue; int n = Craft(u), d = _left[u.Id] - n; _left[u.Id] = n; if (d <= 0 || _by[u.Id] < 0) continue; ref var t = ref _tl[_by[u.Id]]; t.Wrecks += d; t.Worth += u.Cost * d / MathF.Max(1, u.Air?.Planes.Count ?? 1); }
    }

    UnitReport Of(Unit u) { var t = TallyOf(u.Id); return new(u.Id, u.Name, u.K.Label, u.Cls, u.N0, u.N, u.State is UState.Rout or UState.Gone, t.Kills, t.Wrecks, t.Worth); }
    // 结算画面要的全部数字。界面用 Host.Ask 来要
    public Report Report()
    {
        NeedTally(); var R = new Report { Winner = Winner, Why = Why, Time = Over ? OverT : T, Sides = new SideReport[Fac.Count] }; var L = new List<TeamReport>(); for (int f = 0; f < Fac.Count; f++)
        {
            var F = Fac[f]; var s = R.Sides[f] = new SideReport { I = f, Team = F.Team, Place = PlaceOf(f), OutAt = OutAt(f), Course = _course[f].ToArray(), Name = F.Name, Nation = F.Nation, Era = F.Era.Key, Lost = F.Lost, Kills = F.Kills, Str = F.Str, All = new UnitReport[F.Units.Count] }; for (int i = 0; i < 5; i++) s.Causes[i] = _cause[f, i]; int k = 0;
            foreach (var u in F.Units)
            {
                if (u.State == UState.Wait) { s.All[k++] = Of(u); continue; } bool ok = u.State == UState.Ok; s.Units++; if (!ok) s.Broken++; s.Cost += u.Cost; s.CostLost += u.Cost * (1 - (ok ? (float)u.N / u.N0 : 0)); s.Own += _tl[u.Id].Own;
                if (u.Cls == Cls.Veh) { s.Vehs++; if (u.Veh?.Dead ?? u.N < 1) s.VehLost++; } else if (u.Cls == Cls.Air) { int n = u.Air?.Planes.Count ?? 1; s.Planes += n; s.PlaneLost += n - (u.Air != null ? Craft(u) : u.N > 0 ? 1 : 0); } else s.Men += u.N0; s.All[k++] = Of(u);
            }
            var b = (UnitReport[])s.All.Clone(); Array.Sort(b, (x, y) => x.Kills + x.Wrecks * 4 != y.Kills + y.Wrecks * 4 ? (y.Kills + y.Wrecks * 4).CompareTo(x.Kills + x.Wrecks * 4) : x.Worth != y.Worth ? y.Worth.CompareTo(x.Worth) : x.Id.CompareTo(y.Id)); int m = 0; while (m < 3 && m < b.Length && b[m].Kills + b[m].Wrecks > 0) m++; s.Best = b[..m];  // 战果最多的三支；打掉一辆车当四个人
        }
        foreach (var F in Fac) if (First(F)) { var S = Array.FindAll(R.Sides, s => s.Team == F.Team); var t = new TeamReport { Team = F.Team, Place = PlaceOf(F.I), Name = TeamName(F.Team), Str = TeamStr(F.Team), Sides = S }; foreach (var s in S) { t.Men += s.Men; t.Lost += s.Lost; t.Kills += s.Kills; } L.Add(t); } L.Sort((a, b) => a.Place != b.Place ? a.Place.CompareTo(b.Place) : b.Str != a.Str ? b.Str.CompareTo(a.Str) : a.Team.CompareTo(b.Team)); R.Teams = L.ToArray(); return R;
    }
}
