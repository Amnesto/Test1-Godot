using System;
using System.Collections.Generic;

namespace Era.Sim;

// 一支部队的战果。Kills 打倒的敌人；Wrecks 打掉的车和飞机；Worth 打掉的价值；Own 误伤的自己人
public struct Tally { public int Kills, Wrecks, Own; public float Worth; }
public readonly record struct UnitReport(int Id, string Name, string Label, Cls Cls, int N0, int N, bool Broken, int Kills, int Wrecks, float Worth);
// 一方的账。Men、Lost 是人（含车组）；Broken 溃散、打光的部队；CostLost 损失的价值；Causes 倒在什么上头：枪弹箭矢、炮火、白刃、踩踏冲撞、其他
public sealed class SideReport { public string Name, Nation, Era; public int Men, Lost, Kills, Units, Broken, Vehs, VehLost, Planes, PlaneLost, Own; public float Str, Cost, CostLost; public readonly int[] Causes = new int[5]; public UnitReport[] Best, All; }
public sealed class Report { public int Winner; public string Why; public float Time; public SideReport[] Sides; public static readonly string[] CauseNames = ["枪弹箭矢", "炮火", "白刃", "冲撞踩踏", "火烧、坍塌和其他"]; }

public sealed partial class Battle
{
    Tally[] _tl; int[] _by, _left; int[,] _cause; public Tally TallyOf(int unit) => _tl == null ? default : _tl[unit];
    void NeedTally() { if (_tl != null) return; int n = Units.Count; _tl = new Tally[n]; _by = new int[n]; Array.Fill(_by, -1); _left = new int[n]; _cause = new int[Fac.Count, 5]; foreach (var u in Units) _left[u.Id] = Craft(u); }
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
        NeedTally(); foreach (var u in Units) { if (u.Veh == null && u.Air == null) continue; int n = Craft(u), d = _left[u.Id] - n; _left[u.Id] = n; if (d <= 0 || _by[u.Id] < 0) continue; ref var t = ref _tl[_by[u.Id]]; t.Wrecks += d; t.Worth += u.Cost * d / MathF.Max(1, u.Air?.Planes.Count ?? 1); }
    }

    UnitReport Of(Unit u) { var t = TallyOf(u.Id); return new(u.Id, u.Name, u.K.Label, u.Cls, u.N0, u.N, u.State is UState.Rout or UState.Gone, t.Kills, t.Wrecks, t.Worth); }
    // 结算画面要的全部数字。界面用 Host.Ask 来要
    public Report Report()
    {
        NeedTally(); var R = new Report { Winner = Winner, Why = Why, Time = T, Sides = new SideReport[Fac.Count] }; for (int f = 0; f < Fac.Count; f++)
        {
            var F = Fac[f]; var s = R.Sides[f] = new SideReport { Name = F.Name, Nation = F.Nation, Era = F.Era.Key, Lost = F.Lost, Kills = F.Kills, Str = F.Str, All = new UnitReport[F.Units.Count] }; for (int i = 0; i < 5; i++) s.Causes[i] = _cause[f, i]; int k = 0;
            foreach (var u in F.Units)
            {
                if (u.State == UState.Wait) { s.All[k++] = Of(u); continue; } bool ok = u.State == UState.Ok; s.Units++; if (!ok) s.Broken++; s.Cost += u.Cost; s.CostLost += u.Cost * (1 - (ok ? (float)u.N / u.N0 : 0)); s.Own += _tl[u.Id].Own;
                if (u.Cls == Cls.Veh) { s.Vehs++; if (u.Veh?.Dead ?? u.N < 1) s.VehLost++; } else if (u.Cls == Cls.Air) { int n = u.Air?.Planes.Count ?? 1; s.Planes += n; s.PlaneLost += n - (u.Air != null ? Craft(u) : u.N > 0 ? 1 : 0); } else s.Men += u.N0; s.All[k++] = Of(u);
            }
            var b = (UnitReport[])s.All.Clone(); Array.Sort(b, (x, y) => x.Kills + x.Wrecks * 4 != y.Kills + y.Wrecks * 4 ? (y.Kills + y.Wrecks * 4).CompareTo(x.Kills + x.Wrecks * 4) : x.Worth != y.Worth ? y.Worth.CompareTo(x.Worth) : x.Id.CompareTo(y.Id)); int m = 0; while (m < 3 && m < b.Length && b[m].Kills + b[m].Wrecks > 0) m++; s.Best = b[..m];  // 战果最多的三支；打掉一辆车当四个人
        }
        return R;
    }
}
