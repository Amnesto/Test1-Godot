using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Era.Sim;

public enum GoalK : byte { Point, Fort, Cross, Village }                                       // 据点（攻守战要夺的、大乱斗正中央的）、院子、桥和渡口、村子

[System.Runtime.CompilerServices.InlineArray(8)] public struct Per8 { float _a; }              // 每个阵营一个数，最多八个
// 地图上值得占的一个地方。Owner 谁占着（那一队里来的人最多的阵营，−1 没人）；Taker 正在占的，Cap 占到几成；Hold 已经守住几秒；Contested 几队都有不少人在，谁也说了不算
public sealed class Goal { public int I, Fort = -1, Owner = -1, Taker = -1, Unit = -1; public GoalK K; public string Name; public float X, Z, R, Cap, Hold; public bool Contested; public Per8 Have; } // Fort 院子号；Unit 进驻院子的编队；Have 各阵营在场的分量
// 给画面和界面的一份，在快照里
public struct GoalSnap { public GoalK K; public string Name; public float X, Z, R, Cap, Hold; public Per8 Have; public int Owner, Taker, Unit; public bool Contested; }

// 占地方的规矩，每秒算一次，按队算。两队同是老式队伍、同是近现代部队时和网页版的数字一样；古今对打时人数没法比（一个步兵营和一个九人班），改按价值算；三队以上按各家占自己家底的几成算
public sealed partial class Battle
{
    public const int TakeTime = 20; public float HoldTime => Setup.Story?.Hold ?? (Brawl ? 90 : 60);                    // 站在那儿多少秒算占下；占住据点以后要守住几秒才赢
    List<Goal> _goals; public IReadOnlyList<Goal> Goals => _goals ??= FindGoals();               // 攻守战、大乱斗里第 0 个就是据点

    // ---- 分队 ----
    int _teams, _def = -2; bool _new, _mix;
    void Count() { if (_teams > 0) return; int n = 0, a = 0; foreach (var f in Fac) { if (First(f)) n++; if (f.Era.Modern) a++; } _new = a == Fac.Count; _mix = a > 0 && !_new; _teams = n; }
    bool First(Faction f) { foreach (var g in Fac) if (g.Team == f.Team) return g == f; return false; }                                       // 这一队的头一家
    public int Teams { get { Count(); return _teams; } } public bool Brawl => Teams > 2; bool Mixed { get { Count(); return _mix; } } bool AllNew { get { Count(); return _new; } }
    public bool Same(int a, int b) => a >= 0 && b >= 0 && Fac[a].Team == Fac[b].Team;             // 两个阵营是一队（自己和自己也算）
    // 攻守战里守方是哪一队（Faction.Team），没有就 −1。没标明谁进攻就算第 0 个阵营那一队攻
    public int DefTeam
    {
        get
        {
            if (_def != -2) return _def; _def = -1; if (Setup.Rule != Rule.Hold || Setup.Point == null || Teams != 2) return -1; bool a = false, b = false; foreach (var f in Fac) if (Setup.Factions[f.I].Attacker) if (Same(f.I, 0)) a = true; else b = true; foreach (var f in Fac) if (Same(f.I, 0) == (b && !a)) { _def = f.Team; break; } return _def;
        }
    }
    public bool Defends(Faction f) => DefTeam >= 0 && f.Team == DefTeam;
    // 一队的叫法
    public string TeamName(int team) { string a = null, b = null; int n = 0; foreach (var f in Fac) if (f.Team == team) { n++; if (n == 1) a = f.Name; else if (n == 2) b = f.Name; } return n <= 1 ? a : n == 2 ? $"{a}和{b}" : $"{a}等{"零一二三四五六七八"[n]}家"; }
    static float Sum(in Per8 h, List<Faction> F, int team) { float s = 0; foreach (var f in F) if (f.Team == team && f.I < 8) s += h[f.I]; return s; }
    int Top(in Per8 h, int team) { int b = -1; foreach (var f in Fac) if (f.Team == team && f.I < 8 && (b < 0 || h[f.I] > h[b])) b = f.I; return b; }

    List<Goal> FindGoals()
    {
        var G = new List<Goal>(); var D = L.D; if (Teams < 2) return G; int own = -1; void Add(Goal g) { g.I = G.Count; G.Add(g); }
        if ((DefTeam >= 0 || Brawl) && Setup.Point is { } p)
        {
            if (Brawl) { float bd = 45; foreach (var f in D.Forts) if (M0.Hyp(f.X - p.x, f.Z - p.z) is var d && d < bd) { bd = d; own = f.I; } }
            else { var q = Skirmish.PointOf(D, DefTeam == Fac[0].Team ? 0 : 1); if (q.X == p.x && q.Z == p.z) own = q.Fort; else foreach (var f in D.Forts) if (M0.Hyp(f.X - p.x, f.Z - p.z) < 45) own = f.I; } int o = -1; foreach (var f in Fac) if (Defends(f)) { o = f.I; break; }
            Add(new Goal { K = GoalK.Point, Name = p.name ?? "据点", X = p.x, Z = p.z, R = p.r, Fort = own, Owner = o });
        }
        foreach (var f in D.Forts) if (f.I != own) Add(new Goal { K = GoalK.Fort, Name = f.Name ?? "院子", X = f.X, Z = f.Z, R = MathF.Max(f.W, f.D) * .5f + 12, Fort = f.I }); if (DefTeam >= 0 || Brawl) return G;
        // 遭遇战：两军当中的桥、渡口和村子，离中线近的，最多三处。占住了不直接算赢，给指挥官、界面当目标
        var C = new List<Goal>(); float cx = J.F(D.Desc, "cx"); void Near(GoalK k, string n, float x, float z, float r) { if (MathF.Abs(z) > 170 || MathF.Abs(x - cx) > 420) return; foreach (var g in G) if (M0.Hyp(g.X - x, g.Z - z) < g.R + r * .5f) return; foreach (var g in C) if (M0.Hyp(g.X - x, g.Z - z) < 90) return; C.Add(new Goal { K = k, Name = n, X = x, Z = z, R = r }); }
        foreach (var b in D.Bridges) if (MathF.Abs(b.Nz) > .6f) Near(GoalK.Cross, "桥", b.X, b.Z, 45); foreach (var f in D.Fords) if (MathF.Abs(f.Nz) > .6f && f.River >= 0 && D.Rivers[f.River].Deep) Near(GoalK.Cross, "渡口", f.X, f.Z, 45);
        if (J.E(D.Desc, "vl") is { ValueKind: JsonValueKind.Array } V) foreach (var e in V.EnumerateArray()) { var v = J.Fs(e); if (v.Length > 3 && v[3] >= 5) Near(GoalK.Village, "村子", v[0], v[1], Math.Clamp(v[2], 45, 85)); }
        C.Sort((a, b) => (MathF.Abs(a.Z) + MathF.Abs(a.X - cx) * .3f).CompareTo(MathF.Abs(b.Z) + MathF.Abs(b.X - cx) * .3f)); if (C.Count > 3) C.RemoveRange(3, C.Count - 3);
        foreach (var g in C) { bool e = false, w = false; foreach (var q in C) if (q != g && q.K == g.K) { e |= q.X > g.X; w |= q.X < g.X; } if (e || w) g.Name = (e && w ? "当中的" : e ? "西边的" : "东边的") + g.Name; Add(g); }  // 同样的有几处：按东西分
        return G;
    }

    // 一支队伍在场算多少分量。老式：步兵一人算一个，象和战车算九个，骑兵算 .8；近现代：一辆车算五个；古今对打：按价值，6 元算一个；三队以上：占自己开战时家底的几成。飞机、坐在车里的不算，炮占不住地方（大乱斗按家底算，炮也算数）
    float Weight(Unit u)
    {
        if (u.State != UState.Ok || u.N <= 0 || u.RideIn >= 0 || u.Cls == Cls.Air || Fac[u.Fac].Out) return 0; float left = u.Veh != null ? .4f + .6f * u.Veh.Hp : (float)u.N / u.N0; if (Brawl) return u.Cls == Cls.Gen ? 0 : u.Cost * left / MathF.Max(1, Fac[u.Fac].Str0);
        if (u.Cls == Cls.Art && !(u.K.Mg && (Mixed || AllNew))) return 0; if (Mixed) return u.Cost / 6 * left * (u.Cls == Cls.Cav && u.Big == BigK.No ? .8f : 1); if (AllNew) return u.Cls == Cls.Veh ? 5 : u.N; return u.N * (u.Cls == Cls.Inf ? 1 : u.Big != BigK.No ? 9 : .8f);
    }
    void Presence(float x, float z, float r, ref Per8 o) { o = default; foreach (var u in Units) if (u.Fac < 8 && M0.Hyp(u.X - x, u.Z - z) < r) o[u.Fac] += Weight(u); }
    float Need => Brawl ? .03f : Mixed ? 25 : AllNew ? 5 : 30;                                     // 至少要来这么多才算数
    bool OldIn(int team) { foreach (var f in Fac) if (f.Team == team && !f.Era.Modern) return true; return false; }
    float Lead(int team) => Brawl || OldIn(team) ? 1.7f : 1.6f;                                    // 要比别的队加起来多几倍才压得住
    // 哪一队压住了场面：返回那一队来得最多的阵营，没有就 −1
    int Rules(in Per8 h) { float all = 0; foreach (var f in Fac) if (f.I < 8) all += h[f.I]; foreach (var f in Fac) { if (!First(f)) continue; float t = Sum(h, Fac, f.Team); if (t > Need && t > (all - t) * Lead(f.Team)) return Top(h, f.Team); } return -1; }
    bool Rivals(in Per8 h) { int n = 0; foreach (var f in Fac) if (First(f) && Sum(h, Fac, f.Team) > Need) n++; return n > 1; }

    // 院子归谁：有编队进驻就归它；没有的话，里头只剩一队的人（六个以上）就归那一队。unit 返回进驻的编队，没有是 −1
    int Holder(int fort, out int unit)
    {
        unit = -1; var f = L.D.Forts[fort]; foreach (var u in Units) if (u.Form == Form.Garrison && u.State == UState.Ok && u.N > 0 && !Fac[u.Fac].Out && u.X > f.X0 && u.X < f.X1 && u.Z > f.Z0 && u.Z < f.Z1) { unit = u.Id; return u.Fac; }
        Per8 n = default; foreach (var u in Units) if (u.Fac < 8 && u.State == UState.Ok && u.N > 0 && !Fac[u.Fac].Out && u.RideIn < 0 && u.Cls != Cls.Air && M0.Hyp(u.X - f.X, u.Z - f.Z) < f.W + f.D + u.Hw + u.Hd) for (int i = u.O; i < u.O + u.N0; i++) if (M.Here(i) && M.X[i] > f.X0 && M.X[i] < f.X1 && M.Z[i] > f.Z0 && M.Z[i] < f.Z1) n[u.Fac]++;
        int b = -1; foreach (var g in Fac) if (First(g)) { float s = Sum(n, Fac, g.Team); if (s <= 0) continue; if (b >= 0 || s < 6) return -1; b = Top(n, g.Team); } return b;
    }
    void Mark(Goal g, int what, int fac) => Say(new Ev { T = EvT.Goal, A = g.I, B = what, Fac = (byte)(fac < 0 ? 255 : fac), F = g.Cap, G = g.Hold, S = g.Name, P = new(g.X, L.Y(g.X, g.Z), g.Z) });
    void Fight(Goal g, bool c) { if (c != g.Contested) { g.Contested = c; Mark(g, c ? 2 : 3, g.Owner); } }

    void StepGoals()
    {
        int def = DefTeam; foreach (var g in (List<Goal>)Goals)
        {
            Presence(g.X, g.Z, g.R, ref g.Have); int hold = -1, unit = -1; if (g.Fort >= 0) hold = Holder(g.Fort, out unit); g.Unit = unit; if (g.Owner >= 0 && Fac[g.Owner].Out && Lost(Fac[g.Owner].Team)) { g.Owner = -1; g.Hold = 0; }
            if (g.K == GoalK.Fort)                                                                 // 院子：谁的人在里头就是谁的，人都走了还算原来那家的
            {
                g.Contested = Rivals(g.Have); if (hold < 0 || Same(hold, g.Owner)) { g.Taker = -1; g.Cap = 0; continue; } if (!Same(g.Taker, hold)) { g.Taker = hold; g.Cap = 0; } g.Cap = unit >= 0 ? 1 : MathF.Min(1, g.Cap + .2f); if (g.Cap < 1) continue; g.Owner = hold; g.Taker = -1; g.Cap = 0; Mark(g, 1, hold); if (T > 1.5f) Say(new Ev { T = EvT.Msg, S = $"{Fac[hold].Name}占领{g.Name}", Fac = 255, A = unit, P = new(g.X, 0, g.Z) }); continue;
            }
            // 据点、桥、村子：在场的比别人多得多，站满 20 秒就占下。攻守战的据点是院子的，进驻了立刻算（同是近现代的没有这一条，和网页版一样）
            bool now = g.K == GoalK.Point && unit >= 0 && !AllNew && !Brawl; int r = Rules(g.Have), s = now ? hold : r; if (s >= 0 && !Same(s, g.Owner)) { if (!Same(g.Taker, s)) { if (g.Taker >= 0) g.Cap = 0; g.Taker = s; if (!now) Mark(g, 4, s); } g.Cap = MathF.Min(1, g.Cap + 1f / TakeTime); if (now || g.Cap > .999f) { g.Owner = s; g.Taker = -1; g.Cap = 0; g.Hold = 0; Taken(g, def); } } else if (g.Cap > 0) { g.Cap = MathF.Max(0, g.Cap - 1f / TakeTime); if (g.Cap <= .001f) { g.Cap = 0; g.Taker = -1; } }
            if (g.K != GoalK.Point) { Fight(g, r < 0 && Rivals(g.Have)); continue; }
            if (Brawl)                                                                              // 正中央的据点：压住场面才读秒，压不住就停着，人都走了往回退
            {
                if (g.Owner < 0) { Fight(g, r < 0 && Rivals(g.Have)); continue; } if (Same(r, g.Owner)) { g.Owner = r; g.Hold++; } else if (Sum(g.Have, Fac, Fac[g.Owner].Team) <= Need) g.Hold = MathF.Max(0, g.Hold - 1); Fight(g, !Same(r, g.Owner) && Rivals(g.Have)); continue;
            }
            if (g.Owner < 0 || Fac[g.Owner].Team == def) { g.Hold = 0; g.Contested = false; continue; } // 攻方占着才读秒；守方在附近还有不少人，读秒就停着
            bool nd = !OldIn(def); Per8 w = default; Presence(g.X, g.Z, g.R + (nd ? 20 : 30), ref w); bool c = Sum(w, Fac, def) > Sum(w, Fac, Fac[g.Owner].Team) * (nd ? .5f : .4f); Fight(g, c); if (Setup.Story is { Holds: false }) g.Hold = 0; else if (!c) g.Hold++;
        }
    }
    void Taken(Goal g, int def)
    {
        Mark(g, 1, g.Owner); var p = new System.Numerics.Vector3(g.X, L.Y(g.X, g.Z), g.Z); if (g.K == GoalK.Point) Say(new Ev { T = EvT.Capture, A = g.I, Fac = (byte)g.Owner, F = Fac[g.Owner].Team == def || Setup.Story is { Holds: false } ? 0 : HoldTime, S = g.Name, P = p }); else Say(new Ev { T = EvT.Msg, S = $"{Fac[g.Owner].Name}占领{g.Name}", Fac = 255, A = -1, P = p });
    }
    // 快照用：抄一份
    public void GoalsTo(ref GoalSnap[] o) { var G = Goals; if (o.Length != G.Count) o = new GoalSnap[G.Count]; for (int i = 0; i < o.Length; i++) { var g = G[i]; o[i] = new GoalSnap { K = g.K, Name = g.Name, X = g.X, Z = g.Z, R = g.R, Cap = g.Cap, Hold = g.Hold, Have = g.Have, Owner = g.Owner, Taker = g.Taker, Unit = g.Unit, Contested = g.Contested }; } }
}
