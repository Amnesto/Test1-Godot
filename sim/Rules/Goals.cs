using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Era.Sim;

public enum GoalK : byte { Point, Fort, Cross, Village }                                       // 据点（攻守战要夺的）、院子、桥和渡口、村子

// 地图上值得占的一个地方。Owner 谁占着（阵营号，−1 没人）；Taker 正在占的一方，Cap 占到几成；Hold 攻方已经守住几秒；Contested 两边都有不少人在，谁也说了不算
public sealed class Goal { public int I, Fort = -1, Owner = -1, Taker = -1, Unit = -1; public GoalK K; public string Name; public float X, Z, R, Cap, Hold; public bool Contested; public readonly float[] Have = new float[2]; } // Fort 院子号；Unit 进驻院子的编队；Have 两边在场的分量
// 给画面和界面的一份，在快照里
public struct GoalSnap { public GoalK K; public string Name; public float X, Z, R, Cap, Hold, Have0, Have1; public int Owner, Taker, Unit; public bool Contested; }

// 占地方的规矩，每秒算一次。同是老式队伍、同是近现代部队时和网页版的数字一样；古今对打时人数没法比（一个步兵营和一个九人班），改按价值算
public sealed partial class Battle
{
    public const int HoldTime = 60, TakeTime = 20;                                              // 攻方占住据点以后要守住几秒；站在那儿多少秒算占下
    List<Goal> _goals; public IReadOnlyList<Goal> Goals => _goals ??= FindGoals();               // 攻守战里第 0 个就是据点
    // 守方是第几个阵营，遭遇战 −1
    public int Defender => Setup.Rule != Rule.Hold || Setup.Point == null || Fac.Count != 2 ? -1 : Setup.Factions[1].Attacker && !Setup.Factions[0].Attacker ? 0 : 1;
    bool Mixed => Fac[0].Era.Modern != Fac[1].Era.Modern; bool AllNew => Fac[0].Era.Modern && Fac[1].Era.Modern;

    List<Goal> FindGoals()
    {
        var G = new List<Goal>(); var D = L.D; if (Fac.Count != 2) return G; int own = -1; void Add(Goal g) { g.I = G.Count; G.Add(g); }
        if (Defender is var d and >= 0) { var p = Setup.Point.Value; var q = Skirmish.PointOf(D, d); if (q.X == p.x && q.Z == p.z) own = q.Fort; else foreach (var f in D.Forts) if (M0.Hyp(f.X - p.x, f.Z - p.z) < 45) own = f.I; Add(new Goal { K = GoalK.Point, Name = p.name ?? "据点", X = p.x, Z = p.z, R = p.r, Fort = own, Owner = d }); }
        foreach (var f in D.Forts) if (f.I != own) Add(new Goal { K = GoalK.Fort, Name = f.Name ?? "院子", X = f.X, Z = f.Z, R = MathF.Max(f.W, f.D) * .5f + 12, Fort = f.I }); if (Defender >= 0) return G;
        // 遭遇战：两军当中的桥、渡口和村子，离中线近的，最多三处。占住了不直接算赢，给指挥官、界面当目标
        var C = new List<Goal>(); float cx = J.F(D.Desc, "cx"); void Near(GoalK k, string n, float x, float z, float r) { if (MathF.Abs(z) > 170 || MathF.Abs(x - cx) > 420) return; foreach (var g in G) if (M0.Hyp(g.X - x, g.Z - z) < g.R + r * .5f) return; foreach (var g in C) if (M0.Hyp(g.X - x, g.Z - z) < 90) return; C.Add(new Goal { K = k, Name = n, X = x, Z = z, R = r }); }
        foreach (var b in D.Bridges) if (MathF.Abs(b.Nz) > .6f) Near(GoalK.Cross, "桥", b.X, b.Z, 45); foreach (var f in D.Fords) if (MathF.Abs(f.Nz) > .6f && f.River >= 0 && D.Rivers[f.River].Deep) Near(GoalK.Cross, "渡口", f.X, f.Z, 45);
        if (J.E(D.Desc, "vl") is { ValueKind: JsonValueKind.Array } V) foreach (var e in V.EnumerateArray()) { var v = J.Fs(e); if (v.Length > 3 && v[3] >= 5) Near(GoalK.Village, "村子", v[0], v[1], Math.Clamp(v[2], 45, 85)); }
        C.Sort((a, b) => (MathF.Abs(a.Z) + MathF.Abs(a.X - cx) * .3f).CompareTo(MathF.Abs(b.Z) + MathF.Abs(b.X - cx) * .3f)); if (C.Count > 3) C.RemoveRange(3, C.Count - 3);
        foreach (var g in C) { bool e = false, w = false; foreach (var q in C) if (q != g && q.K == g.K) { e |= q.X > g.X; w |= q.X < g.X; } if (e || w) g.Name = (e && w ? "当中的" : e ? "西边的" : "东边的") + g.Name; Add(g); }  // 同样的有几处：按东西分
        return G;
    }

    // 一支队伍在场算多少分量。老式：步兵一人算一个，象和战车算九个，骑兵算 .8；近现代：一辆车算五个；古今对打：按价值，6 元算一个
    float Weight(Unit u, bool mix, bool nw)
    {
        if (u.State != UState.Ok || u.N <= 0 || u.RideIn >= 0 || u.Cls == Cls.Air || u.Cls == Cls.Art && !(u.K.Mg && (mix || nw))) return 0;
        if (mix) return u.Cost / 6 * (u.Veh != null ? .4f + .6f * u.Veh.Hp : (float)u.N / u.N0) * (u.Cls == Cls.Cav && u.Big == BigK.No ? .8f : 1); if (nw) return u.Cls == Cls.Veh ? 5 : u.N; return u.N * (u.Cls == Cls.Inf ? 1 : u.Big != BigK.No ? 9 : .8f);
    }
    void Presence(float x, float z, float r, float[] o) { bool mix = Mixed, nw = AllNew; o[0] = o[1] = 0; foreach (var u in Units) if (M0.Hyp(u.X - x, u.Z - z) < r) o[u.Fac] += Weight(u, mix, nw); }
    float Need => Mixed ? 25 : AllNew ? 5 : 30;                                                   // 至少要来这么多才算数
    float Lead(int f) => Fac[f].Era.Modern ? 1.6f : 1.7f;                                          // 要比对方多几倍才压得住
    int Rules(float[] h) => h[0] > h[1] * Lead(0) && h[0] > Need ? 0 : h[1] > h[0] * Lead(1) && h[1] > Need ? 1 : -1;

    // 院子归谁：有编队进驻就归它；没有的话，里头只剩一方的人（六个以上）就归那一方。unit 返回进驻的编队，没有是 −1
    int Holder(int fort, out int unit)
    {
        unit = -1; var f = L.D.Forts[fort]; foreach (var u in Units) if (u.Form == Form.Garrison && u.State == UState.Ok && u.N > 0 && u.X > f.X0 && u.X < f.X1 && u.Z > f.Z0 && u.Z < f.Z1) { unit = u.Id; return u.Fac; }
        int a = 0, b = 0; foreach (var u in Units) if (u.State == UState.Ok && u.N > 0 && u.RideIn < 0 && u.Cls != Cls.Air && M0.Hyp(u.X - f.X, u.Z - f.Z) < f.W + f.D + u.Hw + u.Hd) for (int i = u.O; i < u.O + u.N0; i++) if (M.Here(i) && M.X[i] > f.X0 && M.X[i] < f.X1 && M.Z[i] > f.Z0 && M.Z[i] < f.Z1) { if (u.Fac == 0) a++; else b++; }
        return a >= 6 && b == 0 ? 0 : b >= 6 && a == 0 ? 1 : -1;
    }
    void Mark(Goal g, int what, int fac) => Say(new Ev { T = EvT.Goal, A = g.I, B = what, Fac = (byte)(fac < 0 ? 255 : fac), F = g.Cap, G = g.Hold, S = g.Name, P = new(g.X, L.Y(g.X, g.Z), g.Z) });
    readonly float[] _wide = new float[2];

    void StepGoals()
    {
        int def = Defender; foreach (var g in (List<Goal>)Goals)
        {
            Presence(g.X, g.Z, g.R, g.Have); int hold = -1, unit = -1; if (g.Fort >= 0) hold = Holder(g.Fort, out unit); g.Unit = unit;
            if (g.K == GoalK.Fort)                                                                 // 院子：谁的人在里头就是谁的，人都走了还算原来那家的
            {
                g.Contested = g.Have[0] > Need && g.Have[1] > Need; if (hold < 0 || hold == g.Owner) { g.Taker = -1; g.Cap = 0; continue; } if (g.Taker != hold) { g.Taker = hold; g.Cap = 0; } g.Cap = unit >= 0 ? 1 : MathF.Min(1, g.Cap + .2f); if (g.Cap < 1) continue; g.Owner = hold; g.Taker = -1; g.Cap = 0; Mark(g, 1, hold); if (T > 1.5f) Say(new Ev { T = EvT.Msg, S = $"{Fac[hold].Name}占领{g.Name}", Fac = 255, A = unit, P = new(g.X, 0, g.Z) }); continue;
            }
            // 据点、桥、村子：在场的比对方多得多，站满 20 秒就占下。据点是院子的，进驻了立刻算（近现代同年代的没有这一条，和网页版一样）
            bool now = g.K == GoalK.Point && unit >= 0 && !AllNew; int s = now ? hold : Rules(g.Have); if (s >= 0 && s != g.Owner) { if (g.Taker != s) { if (g.Taker >= 0) g.Cap = 0; g.Taker = s; if (!now) Mark(g, 4, s); } g.Cap = MathF.Min(1, g.Cap + 1f / TakeTime); if (now || g.Cap > .999f) { g.Owner = s; g.Taker = -1; g.Cap = 0; g.Hold = 0; Taken(g, def); } } else if (g.Cap > 0) { g.Cap = MathF.Max(0, g.Cap - 1f / TakeTime); if (g.Cap <= .001f) { g.Cap = 0; g.Taker = -1; } }
            if (g.K != GoalK.Point) { bool q = g.Have[0] > Need && g.Have[1] > Need && Rules(g.Have) < 0; if (q != g.Contested) { g.Contested = q; Mark(g, q ? 2 : 3, g.Owner); } continue; }
            if (g.Owner != 1 - def) { g.Hold = 0; g.Contested = false; continue; }                       // 攻方占着才读秒；守方在附近还有不少人，读秒就停着
            bool nd = Fac[def].Era.Modern; Presence(g.X, g.Z, g.R + (nd ? 20 : 30), _wide); bool c = _wide[def] > _wide[1 - def] * (nd ? .5f : .4f); if (c != g.Contested) { g.Contested = c; Mark(g, c ? 2 : 3, g.Owner); } if (!c) g.Hold++;
        }
    }
    void Taken(Goal g, int def)
    {
        Mark(g, 1, g.Owner); var p = new System.Numerics.Vector3(g.X, L.Y(g.X, g.Z), g.Z); if (g.K == GoalK.Point) Say(new Ev { T = EvT.Capture, A = g.I, Fac = (byte)g.Owner, F = g.Owner == def ? 0 : HoldTime, S = g.Name, P = p }); else Say(new Ev { T = EvT.Msg, S = $"{Fac[g.Owner].Name}占领{g.Name}", Fac = 255, A = -1, P = p });
    }
    // 快照用：抄一份
    public void GoalsTo(ref GoalSnap[] o) { var G = Goals; if (o.Length != G.Count) o = new GoalSnap[G.Count]; for (int i = 0; i < o.Length; i++) { var g = G[i]; o[i] = new GoalSnap { K = g.K, Name = g.Name, X = g.X, Z = g.Z, R = g.R, Cap = g.Cap, Hold = g.Hold, Have0 = g.Have[0], Have1 = g.Have[1], Owner = g.Owner, Taker = g.Taker, Unit = g.Unit, Contested = g.Contested }; } }
}
