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
    public struct Given { public Order O; public float T; public bool Any; } public Given[] Gave; public float[] EchoT; public sbyte[] EWill, EVolley, ERun; public bool[] RunPref; public byte[] Stance, FloorV; readonly Dictionary<(int, int), Action<Battle>> _keep = []; readonly (float x, float z, float dir, Form f)[] _home0; public readonly int[] Files;
    public readonly Groups Groups;

    public Play(Shell sh, Loader l)
    {
        Sh = sh; Q = l.Q; S = l.Stage; Rig = sh.Rig; Me = Q.Me; Obs = Me < 0; Goal = Q.Goal; int n = U.Length; Gave = new Given[n]; EchoT = new float[n]; EWill = new sbyte[n]; EVolley = new sbyte[n]; ERun = new sbyte[n]; RunPref = new bool[n]; Stance = new byte[n]; FloorV = new byte[n]; Files = new int[n]; _home0 = new (float, float, float, Form)[n]; _lost = new Last[n]; Array.Fill(EchoT, -99);
        for (int i = 0; i < n; i++) { RunPref[i] = U[i].K.Modern; ref var q = ref S.B.U[i]; _home0[i] = (q.X, q.Z, q.Dir, q.Form); } Mark = S.Part<MarkPart>(); if (Mark != null) Mark.Paint = Paint; Prefs.ApplyView(sh.GetViewport(), S.Q); MakeZones(); Groups = new Groups(this); _probe = new Info[n]; Hud = new Hud(this);
    }
    public bool Mine(int u) => !Obs && U[u].Fac == Me; public bool Live(int u) { ref var q = ref S.B.U[u]; return q.State is UState.Ok or UState.Rout && (q.N > 0 || U[u].Cls == Cls.Air && q.AirN > 0); } public bool Friend(int u) => Obs || U[u].Fac == Me || SameTeam(U[u].Fac, Me);
    public bool SameTeam(int a, int b) => a == b || S.Setup.Factions[a].Team >= 0 && S.Setup.Factions[a].Team == S.Setup.Factions[b].Team;
    public Color Col(int f) => S.FacCol((byte)f); public string FacName(int f) => S.Setup.Factions[f].Name ?? S.Db.Nat[S.Setup.Factions[f].Nation].Name;

    // 进场：镜头落到自己的部署区，慢慢推近
    public void Open()
    {
        Rig.Ground = S.Ground; var f = S.Setup.Factions[Obs ? 0 : Me]; if (Obs) { Rig.Jump(0, 120, 620, MathF.PI, .8f); Rig.Go(0, 60, 420, MathF.PI, .62f); Deploy = true; Hud.Rebuild(); return; } float x = 0, z = 0; int n = 0; foreach (var u in U) if (u.Fac == Me && u.Cls != Cls.Air) { x += S.B.U[u.Id].X; z += S.B.U[u.Id].Z; n++; } if (n > 0) { x /= n; z /= n; } var (s, c) = MathF.SinCos(f.HomeDir); Rig.Jump(x, z, 430, f.HomeDir, .62f); Rig.Go(x + s * 30, z + c * 30, n > 0 ? 300 : 420, f.HomeDir, .5f); Hud.Rebuild(); StartCoach();
        if (Q.Me >= 0 && !S.Units.Any(u => u.Fac == Me)) Msg("这一方没有部队", 'b');
    }
    void MakeZones()
    {
        int n = S.Setup.Factions.Count; Zones = new Zone[n]; var h = MapHead.Get(S.Setup.MapFile).GetAwaiter().GetResult(); int def = S.Setup.Rule == Rule.Hold ? S.Setup.Factions.FindIndex(f => !f.Attacker) : -1; bool mod = S.Setup.Factions.Any(f => S.Db.Era[f.Era].Modern);
        for (int i = 0; i < n; i++)
        {
            var f = S.Setup.Factions[i]; float a = MathF.Atan2(f.HomeX, f.HomeZ), l = 1e9f, r = -1e9f, near = 1e9f, far = -1e9f; var (sx, sz) = MathF.SinCos(a); foreach (var u in U) if (u.Fac == i && u.Cls != Cls.Air) { ref var q = ref S.B.U[u.Id]; float e = MathF.Max(q.Hw, q.Hd) + 6, d = q.X * sx + q.Z * sz, w = q.X * sz - q.Z * sx; l = MathF.Min(l, w - e); r = MathF.Max(r, w + e); near = MathF.Min(near, d - e); far = MathF.Max(far, d + e); }
            // 默认的带子加上已经摆好的部队，免得一开始就有人站在区外
            var z = h.Of(i, n, def, mod); if (l > r) { Zones[i] = z; continue; } if (z != null) foreach (var p in z.P) { float d = p.X * sx + p.Y * sz, w = p.X * sz - p.Y * sx; if (d > 588 * 1.45f) continue; l = MathF.Min(l, w); r = MathF.Max(r, w); near = MathF.Min(near, d); far = MathF.Max(far, d); } Zones[i] = Zone.Band(sx, sz, near, far, l, r) ?? z;
        }
        if (!Obs) _zone = Zones[Me];
    }

    // ---- 每帧：先输入和镜头，画面走完再动旗标和面板 ----
    public void Frame(double dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Now += dt; if (S.Host.Fault is { } bad) { S.Host.Fault = null; Sh.Say("这一仗算不下去了，已经停住：" + bad.Message, 10); } float d = MathF.Min((float)dt, .1f); if (_want && S.Host.Quiet) { _want = false; _re = new Loader(Sh.M, Q, S); } if (_re != null) { _re.Step(20); if (_re.Err != null) { Sh.Say("画质没换成：" + _re.Err.Message, 6); _re = null; Hud.Busy(null); } else if (_re.Ready) Swap(); else Hud.Busy("正在重新布置画面　" + (int)(_re.P * 100) + "%"); }
        if (_start is { IsCompleted: true }) { var t = _start; _start = null; Hud.Busy(null); if (t.IsFaulted) { GD.PushError(t.Exception!.ToString()); Sh.Say("开战时出错：" + t.Exception.GetBaseException().Message, 8); Deploy = true; Hud.Rebuild(); } else { var h = new SimHost(t.Result) { Speed = Speed }; S.Host = h; S.A = h.A; S.B = h.B; S.Units = t.Result.Units.ToArray(); Fire_(); } }
        Keys(d); FollowStep(); Rig.Step(d); Hover(); S.Host.Paused = Deploy || Paused || _re != null || _want; S.Host.Speed = Speed; Probe(d); if (!Ended && S.Setup.TimeLimit > 0) Watch(d); var vp = Sh.GetViewport().GetViewportRid(); _pace.Step(dt, Math.Max(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp), RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp)), Sh.GetViewport(), S.Q); InMs = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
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
        if (!Deploy || _start != null || _re != null || _want) return; if (_moved) { var set = S.Setup; Hud.Busy("各就各位"); var files = (int[])Files.Clone(); _start = Task.Run(() => { var b = new Battle(set); Q.Tune(b); foreach (var u in b.Units) if (files[u.Id] > 0) { u.Files = files[u.Id]; u.Brain.Deploy(); Settle(b, u); } return b; }); } else Fire_();
    }
    void Fire_() { Deploy = false; Paused = false; foreach (var f in _keep.Values) S.Host.Post(f); _keep.Clear(); Hud.Rebuild(); if (Prefs.Quality >= 0) Did("start"); }
    static void Settle(Battle b, Unit u) { var M = b.M; for (int i = u.O; i < u.O + u.N0; i++) { if (M.In[i] < 0) M.Y[i] = b.L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Px[i] = M.X[i]; M.Py[i] = M.Y[i]; M.Pz[i] = M.Z[i]; M.Pdir[i] = M.Dir[i]; } u.Px = u.X; u.Pz = u.Z; }
    UnitSetup SetupOf(int id) { int k = id; foreach (var f in S.Setup.Factions) { if (k < f.Units.Count) return f.Units[k]; k -= f.Units.Count; } return null; }
    // 部署时没有模拟在跑，直接改战斗里的编队，再重拍两份快照
    public void Put(List<Goal> L)
    {
        var b = S.Host.Battle; bool outside = false; foreach (var g in L)
        {
            if (!Mine(g.U)) continue; var u = b.Units[g.U]; if (u.Cls == Cls.Air && !u.K.Hel) continue; var st = SetupOf(g.U); float dir = g.HasDir ? g.Dir : u.Dir; bool mod = u.K.Modern; if (g.Form is { } nf) { u.Form = nf; st.Form = nf; } if (g.Files > 0) { u.Files = g.Files; Files[g.U] = g.Files; }
            st.House = g.House; st.Fort = g.Fort; var p = g.House >= 0 || g.Fort >= 0 ? new Vector2(g.X, g.Z) : _zone.Clamp(g.X, g.Z, mod ? u.Cls == Cls.Veh ? 5 : 4 : 4 + MathF.Min(16, MathF.Max(u.Hw, u.Hd) * .5f)); if (p.DistanceTo(new Vector2(g.X, g.Z)) > 6 || _zone.In(g.X, g.Z) < -1 && g.House < 0) outside = true; if (g.House < 0 && g.Fort < 0) { b.Nav.Snap(NavOf(u.K), ref p.X, ref p.Y); if (_zone.In(p.X, p.Y) < -4) { outside = true; continue; } }
            u.X = st.X = p.X; u.Z = st.Z = p.Y; u.Dir = st.Dir = dir; for (int i = u.O; i < u.O + u.N0; i++) b.M.Dir[i] = dir; if (g.House >= 0 || g.Fort >= 0) { var o = Order.Of(Ord.Garrison); o.House = g.House; o.Fort = g.Fort; o.X = p.X; o.Z = p.Y; u.Order = o; if (!mod) { u.Form = st.Form = Form.Garrison; } } else u.Order = Order.Of(Ord.Hold); u.Brain.Deploy(); Settle(b, u); _moved = true;
        }
        Retake(); if (outside) Once("zone", 6, "只能放在部署区里", ' ');
    }
    public void Retake() { var h = S.Host; h.A.Take(h.Battle); foreach (var e in h.A.Events) S.Ground.Apply(e); h.A.Events.Clear(); h.B.Take(h.Battle); }
    public void Restore() { if (!Deploy) return; var L = new List<Goal>(); foreach (var u in U) if (Mine(u.Id)) { var h = _home0[u.Id]; Files[u.Id] = 0; S.Host.Battle.Units[u.Id].Files = 0; L.Add(new Goal { U = u.Id, X = h.x, Z = h.z, Dir = h.dir, HasDir = true, Form = h.f, House = -1, Fort = -1 }); } Put(L); Msg("恢复成原来的布阵", ' '); }

    // ---- 画质换档：重建画面，仗接着打 ----
    public Loader Re => _re; public bool Rebuilding => _re != null || _want;
    public void Requality() { if (_start != null) return; S.Host.Paused = true; if (_re == null) _want = true; else _again = true; } bool _want, _again; // 等模拟停稳了才开始读：读的时候两份快照不能换
    void Swap() { var old = S; var n = _re.Stage; _re = null; Sh.M.Stage = null; if (Mark != null) Mark.Paint = null; n.Follow(old); old.Close(); S = n; Sh.M.Stage = n; Mark = S.Part<MarkPart>(); if (Mark != null) Mark.Paint = Paint; Rig.Ground = S.Ground; Prefs.ApplyView(Sh.GetViewport(), S.Q); PaceReset(); Hud.Busy(null); if (_again) { _again = false; Requality(); } }
    public void Rebuild() { var old = Hud; Hud = new Hud(this); Sh.Screen = Hud; Sh.Root.AddChild(Hud.Full()); Sh.Root.MoveChild(Hud, old.GetIndex()); old.QueueFree(); Hud.Theme = Look.Theme; Hud.Rebuild(); if (CoachAt >= 0) Hud.Teach(CoachAt); }
    public void Close() { if (Mark != null) Mark.Paint = null; _re?.Kill(); _re = null; if (_start != null) { try { _start.Wait(); } catch (AggregateException e) { GD.PushError(e.ToString()); } _start = null; } if (Sh.M.Stage == S) Sh.M.Stage = null; S.Host.Paused = true; S.Close(); Hud?.QueueFree(); Hud = null; }

    // ---- 消息 ---- k：b 坏 g 好 ' ' 平常；big 粗体；u 点一下镜头过去看哪支部队
    readonly Dictionary<string, double> _once = []; public void Msg(string t, char k, int u = -1, bool big = false) => Hud.Log(t, k, u, big);
    void Once(string key, double cd, string t, char k, int u = -1, bool big = false) { if (_once.TryGetValue(key, out var v) && Now - v < cd) return; _once[key] = Now; Msg(t, k, u, big); }
    void On(in Ev e)
    {
        bool U_(int a) => a >= 0 && a < U.Length; switch (e.T)
        {
            case EvT.Msg: if (e.Fac == 255 || !Obs && e.Fac == Me || Obs) Msg(e.S, ' ', U_(e.A) ? e.A : -1, e.F > 0); break;
            case EvT.Chip: if (U_(e.A) && S.Shown(e.A)) { var t = e.S ?? Txt.Reason(e.C, U[e.A].K.Modern); if (t != "") Hud.Chip(e.A, t); } break;
            case EvT.Break: if (U_(e.A) && S.Shown(e.A)) { if (Mine(e.A)) Msg($"{U[e.A].Name} 溃退了", 'b', e.A); else if (Friend(e.A)) Msg($"盟军 {U[e.A].Name} 溃退了", 'b', e.A); else Msg($"{Who(e.A)} 溃退了", 'g', e.A); } break;
            case EvT.Rally: if (U_(e.A) && Mine(e.A)) Msg($"{U[e.A].Name} 重新整好了队", 'g', e.A); break;
            case EvT.General: if (U_(e.A) && S.Shown(e.A)) { string r = U[e.A].K.Modern ? "连长" : "将军"; Msg(Mine(e.A) ? $"{r} {U[e.A].Name} 倒下了，旁边的部队士气大跌" : $"{Who(e.A)} 的{r}倒下了", Friend(e.A) ? 'b' : 'g', e.A, true); } break;
            case EvT.HullDead: if (U_(e.A) && S.Shown(e.A)) Msg(Mine(e.A) ? $"{U[e.A].Name} 被击毁" : $"打掉了{Who(e.A)}", Friend(e.A) ? 'b' : 'g', e.A); break;
            case EvT.AirDead: if (U_(e.A) && S.Shown(e.A)) Msg(Mine(e.A) ? $"{U[e.A].Name} 被打下来一架" : $"打下{Who(e.A)}一架", Friend(e.A) ? 'b' : 'g', e.A); break;
            case EvT.Capture: { string p = PointName; int f = e.Fac; if (f < S.Setup.Factions.Count) Msg($"{(f == Me && !Obs ? "我军" : FacName(f))}占住了{p}", !Obs && SameTeam(f, Me) ? 'g' : 'b', -1, true); else Msg($"{p}没人占着了", ' '); _capFac = f; _capT = e.F > 0 ? e.Time + e.F : -1; } break;
            case EvT.Over: _why = e.S; break;
        }
    }
    string Who(int a) => S.Setup.Factions.Count > 2 ? $"{FacName(U[a].Fac)} {U[a].Name}" : "敌军 " + U[a].Name; string _why; int _capFac = 255; float _capT = -1; public float HoldLeft => _capT > 0 ? _capT - S.T : -1; public int HoldFac => _capFac;
    public string PointName => S.Setup.Point is { } p ? p.name ?? "据点" : "中间的要点";

    // ---- 战报 ----
    public readonly List<float[]> Hist = []; public const float HistStep = 5; public float[] OutT;
    void Finish() => S.Host.Ask(b => { var r = b.Fac.Select(f => (f.Out, f.Kills, f.Lost, f.Str, men: f.Units.Sum(u => u.K.Cls is Cls.Veh or Cls.Air ? 0 : u.N0), n: f.Units.Count, rout: f.Units.Count(u => u.State is UState.Rout or UState.Gone && u.N > 0), veh: f.Units.Count(u => u.Veh is { Dead: true }), air: f.Units.Sum(u => u.Air?.Planes.Count(p => p.Dead) ?? 0), val: f.Units.Sum(u => u.Cost * (u.N0 > 0 ? (float)(u.N0 - u.N) / u.N0 : 0)), f.Team)).ToArray(); var top = b.Units.Where(u => (Obs || u.Fac == Me) && u.Kills > 0).OrderByDescending(u => u.Kills).Take(4).Select(u => (Obs ? b.Fac[u.Fac].Name + " " + u.Name : u.Name, u.K.Label, u.Kills, u.N0 - u.N)).ToArray(); return (r, top, b.Winner, b.T); }, q => Sh.Finish(Make(q.r, q.top, q.Winner, q.T)));
    Report Make((bool Out, int Kills, int Lost, float Str, int men, int n, int rout, int veh, int air, float val, int Team)[] r, (string, string, int, int)[] top, int win, float t)
    {
        var R = new Report { Map = S.Setup.Title, T = t, Step = HistStep, Watch = Obs }; R.Top.AddRange(top); int wt = win >= 0 && win < r.Length ? r[win].Team : -1; for (int i = 0; i < r.Length; i++) { var q = r[i]; var row = new Report.Row { I = i, Team = q.Team, Men0 = q.men, Lost = q.Lost, Kills = q.Kills, Units = q.n, Routed = q.rout, Veh = q.veh, Air = q.air, Value = (int)(MathF.Round(q.val / 10) * 10), Name = FacName(i), Nation = S.Db.Nat[S.Setup.Factions[i].Nation].Short ?? FacName(i), Era = S.Db.Era[S.Setup.Factions[i].Era].Name, C = Col(i), Str = q.Str, OutT = OutT?[i] ?? -1, Me = i == Me && !Obs, Ally = !Obs && i != Me && SameTeam(i, Me) }; foreach (var h in Hist) row.Hist.Add(h[i]); R.Rows.Add(row); }
        // 名次：赢的那一队在前，其余看谁撑得久，都撑到最后就看剩多少
        var ord = R.Rows.OrderByDescending(q => q.Team == wt).ThenByDescending(q => q.OutT < 0 ? 1e9f : q.OutT).ThenByDescending(q => q.Str).ToList(); for (int i = 0; i < ord.Count; i++) ord[i].Rank = i + 1; R.Rows.Clear(); R.Rows.AddRange(ord); int me = ord.FindIndex(q => q.Me); R.State = wt < 0 ? 0 : Obs ? 0 : ord[me].Team == wt ? 1 : -1; bool many = r.Length > 2; R.Head = Obs ? wt < 0 ? "打成平手" : $"{ord[0].Name}获胜" : wt < 0 ? "平局" : R.State > 0 ? "胜利" : many ? $"第 {me + 1} 名" : "败北"; R.Why = !string.IsNullOrEmpty(_why) ? _why : wt < 0 ? "谁也没压倒谁" : $"{string.Join("、", ord.Where(q => q.Team == wt).Select(q => q.Name))}留在了战场上"; return R;
    }
    public void Gaze(bool on) { Look_ = on; Hud.Rebuild(); }
    public struct Said_ { public string T; public char K; public int U; public bool Big; public double At; } public readonly List<Said_> Said = []; public int CoachAt = -1; public bool Modern => !Obs && S.Db.Era[S.Setup.Factions[Me].Era].Modern;
    public void StartCoach() { if (!Obs && !Sh.Test && (Modern ? Prefs.CoachW : Prefs.Coach)) Hud.Teach(0); }
}
