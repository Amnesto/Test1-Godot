using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;
using Unit = Era.Sim.Unit;

namespace Era.Ui;

// 一场仗的界面：部署、暂停、快慢、跟随、消息、战报。输入在 Play.Input，命令在 Play.Order，地面标记在 Play.Marks，查询在 Play.Probe
public sealed partial class Play
{
    public readonly Shell Sh; public Match Q; public Stage S; public readonly CameraRig Rig; public MarkPart Mark; public Hud Hud; public int Me; public bool Obs, Deploy = true, Paused, Look_, Ended, Auto; public float Speed = 1; Loader _re; Task<Battle> _start; double _endT = -1; public string Goal;
    public Unit[] U => S.Units; public HashSet<int> Sel => S.Sel; public Zone[] Zones; Zone _zone; bool _moved; public double Now; // Now：真实秒数，只管界面动画
    // 下过的命令：快照里没有目标编号，暂停时快照也不更新，所以自己记一份
    public struct Given { public Order O; public float T; public bool Any; } public Given[] Gave; public float[] EchoT; public sbyte[] EWill, EVolley, ERun; public bool[] RunPref; public byte[] Stance, FloorV; readonly Dictionary<(int, int), Action<Battle>> _keep = []; readonly (float x, float z, float dir, Form f, int house, int fort)[] _home0;
    public readonly Groups Groups;

    public Play(Shell sh, Loader l)
    {
        Sh = sh; Q = l.Q; S = l.Stage; Rig = sh.Rig; Me = Q.Me; Obs = Me < 0; Goal = Q.Goal; int n = U.Length; Gave = new Given[n]; EchoT = new float[n]; EWill = new sbyte[n]; EVolley = new sbyte[n]; ERun = new sbyte[n]; RunPref = new bool[n]; Stance = new byte[n]; FloorV = new byte[n]; Teams = S.Setup.Factions.Select(f => f.Team).Distinct().Count(); _home0 = new (float, float, float, Form, int, int)[n]; _lost = new Last[n]; Array.Fill(EchoT, -99);
        { int i = 0; foreach (var f in S.Setup.Factions) foreach (var q in f.Units) { RunPref[i] = U[i].K.Modern; _home0[i++] = (q.X, q.Z, q.Dir, q.Form, q.House, q.Fort); } } Mark = S.Part<MarkPart>(); if (Mark != null) Mark.Paint = Paint; Prefs.ApplyView(sh.GetViewport(), S.Q); MakeZones(); Groups = new Groups(this); _probe = new Info[n]; Hud = new Hud(this);
    }
    public Story Tale => S.Setup.Story;                                     // 历史战役：部队照当年的位置站好，没有部署这一步
    public bool Mine(int u) => !Obs && U[u].Fac == Me; public bool Live(int u) { ref var q = ref S.B.U[u]; return q.State is UState.Ok or UState.Rout && (q.N > 0 || U[u].Cls == Cls.Air && q.AirN > 0); } public bool Friend(int u) => Obs || U[u].Fac == Me || SameTeam(U[u].Fac, Me);
    public bool SameTeam(int a, int b) => Team(a) == Team(b); public int Team(int f) => S.Setup.Factions[f].Team; public int Teams { get; private set; }
    public Color Col(int f) => S.FacCol((byte)f); public string FacName(int f) => S.Setup.Factions[f].Name ?? S.Db.Nat[S.Setup.Factions[f].Nation].Name;

    // 进场：镜头落到自己的部署区，慢慢推近
    public void Open()
    {
        Rig.Ground = S.Ground; Rig.Cut = h => Hp?.CutY(h) ?? float.PositiveInfinity; var f = S.Setup.Factions[Obs ? 0 : Me]; if (Obs) { Rig.Jump(0, 120, 620, MathF.PI, .8f); Rig.Go(0, 60, 420, MathF.PI, .62f); Deploy = true; Hud.Rebuild(); return; } float x = 0, z = 0; int n = 0; foreach (var u in U) if (u.Fac == Me && u.Cls != Cls.Air) { x += S.B.U[u.Id].X; z += S.B.U[u.Id].Z; n++; } if (n > 0) { x /= n; z /= n; } var (s, c) = MathF.SinCos(f.HomeDir); Rig.Jump(x, z, 430, f.HomeDir, .62f); Rig.Go(x + s * 30, z + c * 30, n > 0 ? 300 : 420, f.HomeDir, .5f); Hud.Rebuild(); StartCoach();
        if (Q.Me >= 0 && !S.Units.Any(u => u.Fac == Me)) Msg("这一方没有部队", 'b');
        if (Tale != null) { Deploy = false; Paused = true; (float vx, float vz, float vd) = Me == 0 ? (120f, 250f, 215f) : (110f, -225f, 190f); Rig.Jump(vx, vz, vd * 1.5f, f.HomeDir, .56f); Rig.Go(vx, vz, vd, f.HomeDir, .42f); Hud.Rebuild(); }
    }
    void MakeZones() { int bound = S.Land.Radius - 15; Zones = S.Setup.Factions.Select(f => new Zone(f.Zone ?? [new(-bound, -bound), new(bound, -bound), new(bound, bound), new(-bound, bound)])).ToArray(); if (!Obs) _zone = Zones[Me]; }
    // ---- 每帧：先输入和镜头，画面走完再动旗标和面板 ----
    public void Frame(double dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Now += dt; if (S.Host.Fault is { } bad) { S.Host.Fault = null; Paused = true; Sh.Say("这一仗算不下去了，已经停住：" + bad.Message, 10); } float d = MathF.Min((float)dt, .1f); if (_want && S.Host.Quiet) { _want = false; _re = new Loader(Sh.M, Q, S); } if (_re != null) { _re.Step(20); if (_re.Err != null) { Sh.Say("画质没换成：" + _re.Err.Message, 6); _re.Kill(); _re = null; _again = false; Hud.Busy(null); } else if (_re.Ready) Swap(); else Hud.Busy("正在重新布置画面　" + (int)(_re.P * 100) + "%"); }
        if (_start is { IsCompleted: true }) { var t = _start; _start = null; Hud.Busy(null); if (t.IsFaulted) { GD.PushError(t.Exception!.ToString()); Sh.Say("开战时出错：" + t.Exception.GetBaseException().Message, 8); Deploy = true; Hud.Rebuild(); } else { var h = new SimHost(t.Result) { Speed = Speed }; S.Host = h; S.A = h.A; S.B = h.B; S.Units = t.Result.Units.ToArray(); Fire_(); } }
        Keys(d); FollowStep(); Rig.Step(d); Hover(); PeelStep(); S.Host.Paused = Deploy || Paused || Rebuilding; S.Host.Speed = Speed; Probe(d); if (!Ended && S.Setup.TimeLimit > 0) Watch(d); var vp = Sh.GetViewport().GetViewportRid(); if (!Sh.Test && !Rebuilding && !Sh.HasPop) _pace.Step(dt, RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp), Sh.GetViewport(), S.Q); InMs = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    readonly Pace _pace = new(); public void PaceReset() => _pace.Reset(); public double LastMs, InMs;
    public void After(double dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); foreach (var e in S.Events) On(e); Remember(); Hud.Step((float)dt); if (S.B.Over && !Ended) { Ended = true; _endT = 2.6; } if (_endT > 0 && !Paused && (_endT -= dt) <= 0) Finish(); LastMs = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    void FollowStep()
    {
        if (Rig.Follow < 0) return; int i = Rig.Follow; if (i >= U.Length || !Live(i) || !S.Shown(i)) { Rig.Unfollow(); return; } ref var q = ref S.B.U[i]; if (U[i].Cls == Cls.Air) { for (int k = q.AirO; k < q.AirO + q.AirN && k < S.A.Planes.Count; k++) { var b = S.B.Planes[k]; var a = S.A.Planes[k]; if (b.Gone || b.Dead) continue; Rig.FollowAt = new Vector3(Mathf.Lerp(a.X, b.X, S.Al), Mathf.Lerp(a.Y, b.Y, S.Al), Mathf.Lerp(a.Z, b.Z, S.Al)); return; } Rig.Unfollow(); return; }
        ref var p = ref S.A.U[i]; Rig.FollowAt = new Vector3(Mathf.Lerp(p.X, q.X, S.Al), 0, Mathf.Lerp(p.Z, q.Z, S.Al));
    }
    // 镜头凑过去看一支部队；飞机要跟着飞
    public void Focus(int i, bool follow = false)
    {
        if (!Live(i) || !S.Shown(i)) return; ref var q = ref S.B.U[i]; if (U[i].Cls == Cls.Air) { for (int k = q.AirO; k < q.AirO + q.AirN; k++) { var p = S.B.Planes[k]; if (!p.Gone && !p.Dead) { var A = S.Db.Air[U[i].K.Ac]; Rig.Track(i, true, new Vector3(p.X, p.Y, p.Z), MathF.Max(6, A.Span), p.H); return; } } Msg($"{U[i].Name} 不在天上", ' '); return; }
        if (follow) Rig.Track(i, false, new Vector3(q.X, 0, q.Z), 10, q.Dir); else Rig.Focus(q.X, q.Z);
    }

    // ---- 暂停、快慢 ----
    public void Pause(bool on) { if (Deploy) return; Paused = on; Hud.Banner(); } public void SetSpeed(float v) { if (Deploy) { Start(); return; } Speed = v; Paused = false; Hud.Banner(); }
    public void Space() { if (Deploy) Start(); else Pause(!Paused); }

    // ---- 部署 ----
    // 挪了地方就按新位置重建一次战斗：视野、掩体、车辆这些都是开战时按位置算的
    public void Start()
    {
        if (!Deploy || _start != null || Rebuilding) return; if (_moved) { var set = S.Setup; Hud.Busy("各就各位"); _start = Task.Run(() => { var b = new Battle(set); Q.Tune(b); return b; }); } else Fire_();
    }
    void Fire_() { Deploy = false; Paused = false; foreach (var f in _keep.Values) S.Host.Post(f); _keep.Clear(); Hud.Rebuild(); if (Prefs.Quality >= 0) Did("start"); }
    static void Settle(Battle b, Unit u) { var M = b.M; for (int i = u.O; i < u.O + u.N0; i++) { if (M.In[i] < 0) M.Y[i] = b.L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Px[i] = M.X[i]; M.Py[i] = M.Y[i]; M.Pz[i] = M.Z[i]; M.Pdir[i] = M.Dir[i]; } u.Px = u.X; u.Pz = u.Z; }
    int First_ { get { foreach (var u in U) if (u.Fac == Me) return u.Id; return 0; } }                 // 自己第一支部队的编号；减掉它就是 Setup 里的第几个
    // 放不放得下：出了区拉回边上，压着别人、站不住的就近挪开，实在没地方的留在原处（Bad）。why 是头一个没能照办的原因。落点预告和真放下去用的是同一套
    public List<Goal> Fit(List<Goal> L, out string why)
    {
        why = null; var F = S.Setup.Factions[Me]; int o0 = First_; var O = new List<Goal>(); var W = new List<(Goal g, UnitSetup s)>(); var old = new List<(UnitSetup s, float x, float z, float dir, Form f, int n)>();
        foreach (var g0 in L)
        {
            var g = g0; if (!Mine(g.U) || Plane(U[g.U].K)) continue; var s = F.Units[g.U - o0]; old.Add((s, s.X, s.Z, s.Dir, s.Form, s.Files)); if (!g.HasDir) { g.Dir = S.B.U[g.U].Dir; g.HasDir = true; } if (g.House >= 0 || g.Fort >= 0) { O.Add(g); continue; } if (g.Form is { } nf) s.Form = nf; else if (s.Form == Form.Garrison) g.Form = s.Form = U[g.U].K.Skirm > 0 ? Form.Skirm : Form.Line;
            if (g.Files >= 0 && (g.Files > 0 || g.Form != null)) s.Files = g.Files; if (!g.Exact) { var p = _zone.Clamp(g.X, g.Z, 2); if (p.DistanceTo(new Vector2(g.X, g.Z)) > 5) why ??= "只能放在布阵区里"; g.X = p.X; g.Z = p.Y; } s.X = g.X; s.Z = g.Z; s.Dir = g.Dir; if (g.Exact) O.Add(g); else W.Add((g, s));
        }
        foreach (var (g0, s) in W)
        {
            var g = g0; int k = g.U - o0; var no = Skirmish.WhyNot(S.Setup, Me, k, g.X, g.Z, g.Dir); if (no != null)
            {
                bool ok = false; for (float r = 4; r <= 120 && !ok; r += 4) { int m = Math.Max(8, (int)(r / 2)); for (int q = 0; q < m; q++) { var (sn, cs) = MathF.SinCos(MathF.Tau * q / m + r); float x = g.X + sn * r, z = g.Z + cs * r; if (_zone.In(x, z) < 1 || Skirmish.WhyNot(S.Setup, Me, k, x, z, g.Dir) != null) continue; if (r > 14) why ??= no; g.X = s.X = x; g.Z = s.Z = z; ok = true; break; } }
                if (!ok) { why ??= no; foreach (var o in old) if (o.s == s) (s.X, s.Z, s.Dir, s.Form, s.Files) = (o.x, o.z, o.dir, o.f, o.n); g.Bad = true; }
            }
            O.Add(g);
        }
        foreach (var o in old) (o.s.X, o.s.Z, o.s.Dir, o.s.Form, o.s.Files) = (o.x, o.z, o.dir, o.f, o.n); return O;
    }
    // 部署时没有模拟在跑，直接改设置和战斗里的编队，再重拍两份快照
    public void Put(List<Goal> L)
    {
        var b = S.Host.Battle; int o0 = First_; var N = Fit(L, out var why); foreach (var g in N) if (!g.Bad)
        {
            var u = b.Units[g.U]; var st = S.Setup.Factions[Me].Units[g.U - o0]; if (g.Form is { } nf) u.Form = st.Form = nf; if (g.Files > 0 || g.Files == 0 && g.Form != null) u.Files = st.Files = g.Files; st.House = g.House; st.Fort = g.Fort; u.X = st.X = g.X; u.Z = st.Z = g.Z; u.Dir = st.Dir = g.Dir; for (int i = u.O; i < u.O + u.N0; i++) b.M.Dir[i] = g.Dir;
            if (g.House >= 0 || g.Fort >= 0) { var o = Order.Of(Ord.Garrison); o.House = g.House; o.Fort = g.Fort; o.X = g.X; o.Z = g.Z; u.Order = o; if (!u.K.Modern) u.Form = st.Form = Form.Garrison; } else u.Order = Order.Of(Ord.Hold); u.Brain.Deploy(); Settle(b, u); _moved = true;
        }
        Retake(); if (why != null) Once("zone", 4, why, ' ');
    }
    public void Retake() { var h = S.Host; h.A.Take(h.Battle); foreach (var e in h.A.Events) S.Ground.Apply(e); h.A.Events.Clear(); h.B.Take(h.Battle); }
    public void Restore() { if (!Deploy) return; var L = new List<Goal>(); foreach (var u in U) if (Mine(u.Id)) { var h = _home0[u.Id]; L.Add(new Goal { U = u.Id, X = h.x, Z = h.z, Dir = h.dir, HasDir = true, Form = h.f, Exact = true, House = h.house, Fort = h.fort }); } Put(L); Msg("恢复成原来的布阵", ' '); }

    // ---- 画质换档：重建画面，仗接着打 ----
    public Loader Re => _re; public bool Rebuilding => _re != null || _want;
    public void Requality() { if (_start != null) return; S.Host.Paused = true; if (_re == null) _want = true; else _again = true; } bool _want, _again; // 等模拟停稳了才开始读：读的时候两份快照不能换
    void Swap() { var old = S; var n = _re.Stage; _re = null; Sh.M.Stage = null; if (Mark != null) Mark.Paint = null; n.Follow(old); old.Close(); S = n; Sh.M.Stage = n; Mark = S.Part<MarkPart>(); if (Mark != null) Mark.Paint = Paint; Rig.Ground = S.Ground; Prefs.ApplyView(Sh.GetViewport(), S.Q); PaceReset(); Hud.Busy(null); if (_again) { _again = false; Requality(); } }
    public void Rebuild() { var old = Hud; Hud = new Hud(this); Sh.Screen = Hud; Sh.Root.AddChild(Hud.Full()); Sh.Root.MoveChild(Hud, old.GetIndex()); old.QueueFree(); Hud.Theme = Look.Theme; Hud.Rebuild(); if (CoachAt >= 0) Hud.Teach(CoachAt); }
    public void Close() { Rig.Cut = null; Rig.Ground = null; Rig.Unfollow(); if (Mark != null) Mark.Paint = null; _re?.Kill(); _re = null; if (_start != null) { try { _start.Wait(); } catch (AggregateException e) { GD.PushError(e.ToString()); } _start = null; } if (Sh.M.Stage == S) Sh.M.Stage = null; S.Host.Paused = true; S.Close(); Hud?.QueueFree(); Hud = null; }

    // ---- 消息 ---- k：b 坏 g 好 ' ' 平常；big 粗体；u 点一下镜头过去看哪支部队
    readonly Dictionary<string, double> _once = []; public void Msg(string t, char k, int u = -1, bool big = false) => Hud.Log(t, k, u, big);
    void Once(string key, double cd, string t, char k, int u = -1, bool big = false) { if (_once.TryGetValue(key, out var v) && Now - v < cd) return; _once[key] = Now; Msg(t, k, u, big); }
    void On(in Ev e)
    {
        bool U_(int a) => a >= 0 && a < U.Length; switch (e.T)
        {
            case EvT.Msg: if (e.S == _out1) { _out1 = null; break; } if (e.S.EndsWith(" 溃退") || e.S.EndsWith(" 阵亡") || e.S.EndsWith(" 重新集结")) break; // 这三样另有事件，下面会说，不报两遍
                if (e.Fac == 255 || !Obs && e.Fac == Me || Obs) Msg(e.S, ' ', U_(e.A) ? e.A : -1, e.F > 0); break;
            case EvT.Chip: if (U_(e.A) && S.Shown(e.A)) { var t = e.S ?? Txt.Reason(e.C, U[e.A].K.Modern); if (t != "") Hud.Chip(e.A, t); } break;
            case EvT.Break: if (U_(e.A) && S.Shown(e.A)) { if (Mine(e.A)) Msg($"{U[e.A].Name} 溃退了", 'b', e.A); else if (Friend(e.A)) Msg($"盟军 {U[e.A].Name} 溃退了", 'b', e.A); else Msg($"{Who(e.A)} 溃退了", 'g', e.A); } break;
            case EvT.Rally: if (U_(e.A) && Mine(e.A)) Msg($"{U[e.A].Name} 重新整好了队", 'g', e.A); break;
            case EvT.General: if (U_(e.A) && S.Shown(e.A)) { string r = U[e.A].K.Modern ? "连长" : "将军"; Msg(Mine(e.A) ? $"{r} {U[e.A].Name} 倒下了，旁边的部队士气大跌" : U[e.A].K.Modern ? $"{Who(e.A)} 的{r}倒下了" : $"{Who(e.A)} 倒下了", Friend(e.A) ? 'b' : 'g', e.A, true); } break;
            case EvT.HullDead: if (U_(e.A) && S.Shown(e.A)) Msg(Mine(e.A) ? $"{U[e.A].Name} 被击毁" : $"打掉了{Who(e.A)}", Friend(e.A) ? 'b' : 'g', e.A); break;
            case EvT.AirDead: if (U_(e.A) && S.Shown(e.A)) Msg(Mine(e.A) ? $"{U[e.A].Name} 被打下来一架" : $"打下{Who(e.A)}一架", Friend(e.A) ? 'b' : 'g', e.A); break;
            case EvT.Capture: { bool own = !Obs && SameTeam(e.Fac, Me); Msg($"{(own && e.Fac == Me ? "我军" : FacName(e.Fac))}占住了{e.S}" + (e.F > 0 ? $"，守满 {e.F:0} 秒就赢" : ""), own ? 'g' : 'b', -1, true); break; }
            case EvT.Goal: if (Main is { } g && e.A == 0 && e.Fac < S.Setup.Factions.Count) { bool own = !Obs && SameTeam(e.Fac, Me); if (e.B == 4) Once("cap" + e.Fac, 12, $"{TeamName(Team(e.Fac))}正在夺{g.Name}", Obs ? ' ' : own ? 'g' : 'b'); else if (e.B == 2 && Counts(g)) Once("fight", 15, own ? $"{g.Name}有敌人来夺，读秒停住了" : $"{g.Name}争夺中，对面的读秒停住了", own ? 'b' : 'g'); } break;
            case EvT.Over: _over = e.S; break;
            case EvT.SideOut: _out1 = e.S; Msg(e.S, Obs ? ' ' : SameTeam(e.A, Me) ? 'b' : 'g', -1, true); break;
        }
    }
    string Who(int a) => S.Setup.Factions.Count > 2 ? $"{FacName(U[a].Fac)} {U[a].Name}" : "敌军 " + U[a].Name; string _over, _out1; // 刚报过的“谁垮了”：模拟会再发一条一样的平常消息，不重复说

    // ---- 战报 ---- 数字全由模拟记账（Battle.Report），这里配上颜色和叫法
    void Finish() => S.Host.Ask(b => b.Report(), q => Sh.Finish(Make(q)));
    Report Make(Era.Sim.Report q)
    {
        var R = new Report { Map = Txt.Map(S.Setup.Title), T = q.Time, Step = Era.Sim.Report.Step, Watch = Obs, Why = q.Why ?? _over ?? "谁也没压倒谁", Many = q.Teams.Length > 2 }; foreach (var t in q.Teams)
        {
            var g = new Report.Group { Place = t.Place, Str = t.Str, Name = TeamName(t.Team), Men0 = t.Men, Lost = t.Lost, Kills = t.Kills, Me = !Obs && t.Team == Team(Me) }; foreach (var s in t.Sides.OrderByDescending(s => s.I == Me && !Obs).ThenByDescending(s => s.OutAt < 0 ? 1e9f : s.OutAt).ThenByDescending(s => s.Str)) g.Rows.Add(new Report.Row { I = s.I, Men0 = s.Men, Lost = s.Lost, Kills = s.Kills, Units = s.Units, Routed = s.Broken, Veh = s.VehLost, Air = s.PlaneLost, Own = s.Own, Value = (int)(MathF.Round(s.CostLost / 10) * 10), Name = FacName(s.I), Nation = ShortName(s.I), Era = S.Db.Era[s.Era].Name, C = Col(s.I), Str = s.Str, OutT = s.OutAt, Me = s.I == Me && !Obs, Ally = !Obs && s.I != Me && SameTeam(s.I, Me), Hist = s.Course, Causes = s.Causes }); R.Teams.Add(g);
        }
        foreach (var u in q.Sides.Where(s => Obs || s.I == Me).SelectMany(s => s.All.Select(u => (s, u))).Where(p => p.u.Kills + p.u.Wrecks > 0).OrderByDescending(p => p.u.Kills + p.u.Wrecks * 4).Take(4)) R.Top.Add(((Obs ? ShortName(u.s.I) + " " : "") + u.u.Name, u.u.Kills, u.u.Wrecks, u.u.N0 - u.u.N, u.u.Cls is Cls.Veh or Cls.Air));
        int win = q.Winner >= 0 ? Team(q.Winner) : -1; R.State = win < 0 || Obs ? 0 : win == Team(Me) ? 1 : -1; if (Tale != null && !Obs) { R.Past = Tale.Past(R.State > 0, Me, q.Time); R.Map = HistWar.Of(Tale.Key).Name + "　" + Story.Hm(Tale.Clock(q.Time)) + " 收兵"; } R.Head = win < 0 ? Obs ? "打成平手" : "平局" : Obs ? TeamName(win) + "获胜" : R.State > 0 ? "胜利" : R.Many ? $"第 {R.Teams.Find(g => g.Me)?.Place} 名" : "败北"; return R;
    }
    public void Gaze(bool on) { Look_ = on; Hud.Rebuild(); }
    public struct Said_ { public string T; public char K; public int U; public bool Big; public double At; } public readonly List<Said_> Said = []; public int CoachAt = -1; public bool Modern => !Obs && S.Db.Era[S.Setup.Factions[Me].Era].Modern;
    public void StartCoach() { if (!Obs && !Sh.Test && (Modern ? Prefs.CoachW : Prefs.Coach)) Hud.Teach(0); }
}
