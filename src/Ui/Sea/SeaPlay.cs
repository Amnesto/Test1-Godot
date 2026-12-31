using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 一场海战的界面：暂停、快慢、消息、机群、战报。鼠标键盘在 SeaPlay.Input，命令在 SeaPlay.Order，画在海面上的在 SeaPlay.Marks，面板在 SeaHud
public sealed partial class SeaPlay : IPlay
{
    public readonly Shell Sh; public readonly SeaMatch M; public SeaStage S; public readonly SeaCam Rig; public SeaHud Hud; public readonly int Me; public bool Obs => Me < 0; public bool Paused { get; private set; } = true; public float Speed = SeaC.Speed0; public Quality Q => S.Q; public double Now;   // Now 真实秒数，只管界面动画
    public bool Started, Ended, Look_; SeaLoader _re; bool _want; readonly Pace _pace = new(); double _endT = -1; public readonly SeaGroups Groups; public SeaMarks Mark; readonly Dictionary<int, byte> _grp = []; int _gver = -1; public readonly byte[] Own0; public readonly int[] Men0;   // _grp 告诉过模拟的分队；Own0 开场是谁的
    public HashSet<int> Sel => S.Sel; public readonly HashSet<int> SelW = []; public readonly HashSet<(int ship, byte role)> SelH = [];                      // 选中的船、机群、机库里待命的。船和飞机不能一起选

    public SeaPlay(Shell sh, SeaLoader l)
    {
        Sh = sh; M = l.Q; S = l.Stage; Me = M.Me; Rig = new SeaCam(sh.M.Cam); Prefs.ApplyView(sh.GetViewport(), S.Q); Own0 = [.. S.Ships.Select(s => s.Fac)]; Men0 = [.. S.Ships.Select(s => S.B.S[s.Id].Men)]; var b = S.Host.Battle; int f = Math.Max(0, Me); Groups = M.Groups ??= new SeaGroups(S.Ships.Where(s => s.Fac == Me).Select(s => (s.Id, S.B.S[s.Id].Grp)), b.Fac[f].Groups); foreach (var s in S.Ships) _grp[s.Id] = (byte)Math.Clamp(S.B.S[s.Id].Grp, 0, 255);
        Prize = new byte[S.Ships.Length]; Hook(); Rig.Size = _made = Sh.Rig.Size; Hud = new SeaHud(this);
    }
    void Hook() { Mark = S.Part<SeaMarks>(); if (Mark != null) Mark.Paint = Paint; }
    public bool Mine(int ship) => !Obs && S.B.S[ship].Own == Me && S.B.S[ship].S == SState.Ok; public bool Friend(int ship) => Obs || S.Mate(S.B.S[ship].Own); public bool Friend0(int f) => Obs || S.Mate(f); public bool Enemy(int ship) => !Obs && !S.Mate(S.B.S[ship].Own); public Color Col(int f) => S.FacCol(f); public string FacName(int f) => S.Setup.Fleets[f].Name;
    public bool Gone(int ship) => S.B.S[ship].S is SState.Sunk or SState.Fled or SState.Scuttled && S.B.S[ship].Sink > .9f || S.B.S[ship].S is SState.Sunk or SState.Fled;
    public bool Afloat(int ship) => S.B.S[ship].S is not (SState.Sunk or SState.Fled); public bool Auto => !Obs && S.B.Auto[Me]; public int Teams => S.Host.Battle.Teams;
    // 我方看得见，或者有个还算新的消息：敌船最后知道在哪
    public ref Era.Sim.Sea.Contact Know(int ship) => ref S.B.Know[S.TeamOf(S.Me) * S.Ships.Length + ship]; public float KnowAge(int ship) => (S.B.Tick - Know(ship).At) * SeaC.DT;
    // 只有消息的敌船。它在我方看不见的地方沉了、跑了，标记照旧慢慢淡掉，不许当场消失；亲眼看着完的（_end）才马上去掉
    public const float KeepKnow = 240; public bool Ghost(int ship) => !S.SeeAll && !S.Seen[ship] && Know(ship).Known > 0 && Know(ship).By != 0 && KnowAge(ship) < KeepKnow && !_end[ship]; bool[] _endA; bool[] _end => _endA ??= new bool[S.Ships.Length];

    // 开场：镜头从旗舰后面推近，朝着敌人那边；停着，可以先下令
    public void Open()
    {
        S.Rig = Rig; Rig.Open(S); var b = S.Host.Battle; Paused = true; if (Obs) { Rig.Jump(0, 0, b.R * .9f, b.Fac[0].HomeDir, .8f); Rig.Go(0, 0, b.R * .62f, b.Fac[0].HomeDir, .55f); Hud.Rebuild(); return; }
        var f = b.Fac[Me]; int k = f.Flag >= 0 ? f.Flag : f.Ships.Length > 0 ? f.Ships[0] : 0; var o = S.At[k].Origin; float L = MathF.Max(26, S.Ships[k].T.L), dir = f.HomeDir; int foe = -1; float bd = 1e18f; foreach (var s in S.Ships) if (Enemy(s.Id)) { float d = (S.At[s.Id].Origin - o).LengthSquared(); if (d < bd) { bd = d; foe = s.Id; } } if (foe >= 0) { var v = S.At[foe].Origin - o; dir = MathF.Atan2(v.X, v.Z); }
        Rig.Jump(o.X, o.Z, 7 * L, dir - .35f, .20f); Rig.Go(o.X, o.Z, 3.9f * L, dir - .35f, .16f); Hud.Rebuild(); StartCoach(false); if (f.Ships.Length == 0) Msg("这一方没有船", 'b');
    }

    // ---- 每帧：先输入，画面走完再动名牌和面板 ----
    public void Frame(double dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Now += dt; float d = MathF.Min((float)dt, .1f); if (S.Host.Fault is { } bad) { S.Host.Fault = null; Paused = true; Sh.Say("这一仗算不下去了，已经停住：" + bad.Message, 10); Hud.Banner(); }
        if (_want && S.Host.Quiet) { _want = false; _re = new SeaLoader(Sh.M, M, S); } if (_re != null) { _re.Step(20); if (_re.Err != null) { Sh.Say("画质没换成：" + _re.Err.Message, 6); _re.Kill(); _re = null; _again = false; Hud.Busy(null); } else if (_re.Ready) Swap(); else Hud.Busy("正在重新布置画面　" + (int)(_re.P * 100) + "%"); }
        // 窗口拉大拉小，面板照新的尺寸重排
        Rig.Size = Sh.Rig.Size; if (MathF.Abs(Rig.Size.X - _made.X) + MathF.Abs(Rig.Size.Y - _made.Y) > 24 && !Godot.Input.IsMouseButtonPressed(MouseButton.Left)) Rebuild(); Keys(d); Hover(); S.Host.Paused = Paused || Rebuilding || !Started; S.Host.Speed = Speed; Ask(); if (!Sh.Test && !Rebuilding && !Sh.HasPop) _pace.Step(dt, RenderingServer.ViewportGetMeasuredRenderTimeGpu(Sh.GetViewport().GetViewportRid()), Sh.GetViewport(), S.Q); InMs = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    public double LastMs, InMs;
    public void After(double dt)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); foreach (var e in S.Events) if (S.Show(e)) On(e); Torpedoes(); Fleet(); WingStep(); if (Groups.Ver != _gver) SyncGroups(); Hud.Step((float)dt); if (S.B.Over && !Ended) { Ended = true; _endT = 2.6; Speed = 1; Hud.Banner(); } if (_endT > 0 && !Paused && (_endT -= dt) <= 0) Finish(); LastMs = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    // 瞭望或者听音的看见鱼雷冲着自己的船来了：哪条船、哪一边、还有几秒。人没发现的不说
    void Torpedoes() { var U = S.B.Unders; if (Obs) return; for (int i = 0; i < U.Length; i++) { if (U[i].WarnId < 0 || S.B.S[i].Own != Me || S.B.S[i].S != SState.Ok) continue; ref var q = ref S.B.S[i]; Once("tw" + i, 25, $"{SeaTxt.Nm(S.Ships[i])}：{SeaTxt.Side(U[i].WarnDir + MathF.PI - q.P.Dir)}有鱼雷，约 {Math.Max(1, (int)MathF.Round(U[i].WarnT))} 秒后到", 'b', i, true); } }
    // 船没了、被夺了就从选中里去掉；一方出局、船换了主人时说一声
    readonly List<int> _tmp = []; bool[] _out; void Fleet()
    {
        if (!Obs) { _tmp.Clear(); foreach (int i in Sel) if (!Mine(i)) _tmp.Add(i); foreach (int i in _tmp) Sel.Remove(i); if (_tmp.Count > 0) Hud.Dirty(); } else { _tmp.Clear(); foreach (int i in Sel) if (Gone(i)) _tmp.Add(i); foreach (int i in _tmp) Sel.Remove(i); }
        for (int i = 0; i < _end.Length; i++) if (S.Seen[i] && S.B.S[i].S is not (SState.Ok or SState.Prize)) _end[i] = true; _out ??= [.. S.B.Out]; for (int f = 0; f < _out.Length; f++) if (S.B.Out[f] && !_out[f]) { _out[f] = true; if (Teams > 2 || _out.Length > 2) Msg($"{FacName(f)}{(f == Me ? "（你）" : "")}没有能打的船了", Obs ? ' ' : S.Mate(f) ? 'b' : 'g', -1, true); }
    }
    // 界面上的分队变了告诉模拟：舰长照分队互相照应
    void SyncGroups() { _gver = Groups.Ver; if (Obs) return; foreach (var g in Groups.L) foreach (int i in g.Ids) if (_grp[i] != g.No) { _grp[i] = g.No; S.Host.Order(new SeaOrder { C = SeaCmd.Group, Fac = (byte)Me, Ship = i, Arg = g.No, Tgt = -1, Wing = -1 }); } Hud.Dirty(); }

    // ---- 暂停、快慢 ----
    public void Pause(bool on) { if (!on) Go(); Paused = on; Hud.Banner(); } public void Space() => Pause(!Paused); void Go() { if (Started) return; Started = true; Did("start"); } public void SetSpeed(float v) { Go(); Speed = v; Paused = false; Hud.Banner(); }
    public void Gear(int d) { int i = Math.Clamp(Array.IndexOf(SeaC.Speeds, Speed) + d, 0, SeaC.Speeds.Length - 1); SetSpeed(SeaC.Speeds[i]); } public void PaceReset() => _pace.Reset();
    public void SetAuto(bool on) { if (Obs) return; S.Host.Order(new SeaOrder { C = SeaCmd.Auto, Fac = (byte)Me, Arg = (byte)(on ? 1 : 0), Ship = -1, Tgt = -1, Wing = -1 }); Msg(on ? "整支舰队交给副官指挥，随时能收回来" : "指挥权收回来了", ' '); Hud.Dirty(); }
    public void Focus(int i, bool follow = false) { if (Gone(i) || !S.Seen[i]) { if (Ghost(i)) { ref var c = ref Know(i); Rig.Unfollow(); Rig.Tx = c.X; Rig.Tz = c.Z; } return; } float want = MathF.Max(60, 4 * S.Ships[i].T.L); Rig.Focus(i, follow, follow && Rig.Td > want * 1.45f ? want : MathF.Max(Rig.Td, Near(i))); }
    float Near(int i) => MathF.Max(120, S.Ships[i].T.L * 4);

    // ---- 画质换档、界面重搭、收场 ----
    bool _again; public bool Rebuilding => _want || _re != null; public void Requality() { S.Host.Paused = true; if (_re == null) _want = true; else _again = true; }      // 等模拟停稳了才开始读：读的时候两份快照不能换
    void Swap() { var old = S; var n = _re.Stage; _re = null; Sh.M.Sea = null; if (Mark != null) Mark.Paint = null; n.Follow(old); n.Sel.Clear(); foreach (int i in old.Sel) n.Sel.Add(i); old.Close(); S = n; n.Lens(); n.Rig = Rig; Rig.S = n; Sh.M.Sea = n; Hook(); Prefs.ApplyView(Sh.GetViewport(), S.Q); _pace.Reset(); Hud.Busy(null); if (_again) { _again = false; Requality(); } }
    Vector2 _made; public void Rebuild() { Rig.Size = _made = Sh.Rig.Size; var old = Hud; Hud = new SeaHud(this); Sh.Screen = Hud; Sh.Root.AddChild(Hud.Full()); Sh.Root.MoveChild(Hud, old.GetIndex()); old.QueueFree(); Hud.Theme = Look.Theme; Hud.Rebuild(); if (CoachAt >= 0) Hud.Teach(CoachAt); }
    public void Close() { if (Mark != null) Mark.Paint = null; Godot.Input.SetDefaultCursorShape(); _re?.Kill(); _re = null; if (Sh.M.Sea == S) Sh.M.Sea = null; S.Close(); Hud?.QueueFree(); Hud = null; }
    public void Gaze(bool on) { Look_ = on; Hud.Rebuild(); } void Finish() { int me = Me; S.Host.Ask(b => SeaReport.Of(b, me), r => { if (Hud != null) Sh.SeaFinish(r); }); }

    // ---- 引导 ----
    public int CoachAt = -1; public void StartCoach(bool force) { if (!Obs && (force || !Sh.Test && Prefs.CoachS)) Hud.Teach(0); } readonly HashSet<string> _did = []; public void Did(string k) => _did.Add(k); public bool Has(string k) => _did.Contains(k);

    // ---- 问模拟 ---- 提示、射界、甲板上备好的飞机都在模拟的间隙里算，过一会儿回来
    public SeaInfo Info; public SeaFan[] Arcs = []; public readonly Dictionary<(int, byte), (int ready, int hangar)> Hangar = []; public SeaTally One; public (int ship, float max, float oarL, float oarR) Way0 = (-1, 0, 1, 1); double _tInfo, _tArc, _tAir; int _nInfo; bool _wInfo, _wArc, _wAir; public readonly List<int> SelL = [];
    void Ask()
    {
        Row(); if (Rebuilding) return; var h = S.Host; int me = Me;
        if (Hov != _nInfo) { _nInfo = Hov; Info = null; _tInfo = 0; } if (Hov >= 0 && !_wInfo && Now >= _tInfo) { _tInfo = Now + .25; _wInfo = true; int s = Hov; var sel = SelL.Where(Mine).ToArray(); bool all = S.SeeAll; h.Ask(b => SeaTip.Of(b, me, s, sel, all), r => { _wInfo = false; if (r.Ship == Hov) Info = r; }); }
        if (Obs || SelL.Count == 0) { if (Arcs.Length > 0) Arcs = []; } else if (!_wArc && (Now >= _tArc || !Same())) { _tArc = Now + .25; _wArc = true; var sel = SelL.Where(Mine).Take(12).ToArray(); int one = SelL[0]; h.Ask(b => (SeaFan.Of(b, me, sel), b.Ships[one].Tally, one, b.Sys.Motion.Top(b.Ships[one], b.Ships[one].Dir), b.Ships[one].W.OarL, b.Ships[one].W.OarR), r => { _wArc = false; Arcs = r.Item1; One = r.Item2; Way0 = (r.one, r.Item4, r.Item5, r.Item6); }); }
        if (!Obs && !_wAir && Now >= _tAir && Decks.Count > 0) { _tAir = Now + 1; _wAir = true; var D = Decks.ToArray(); h.Ask(b => { var L = new List<(int, byte, int, int)>(); foreach (int i in D) { var s = b.Ships[i]; foreach (var a in s.T.Air) { int n = b.Sys.Air.Ready(s, a.Role, out int g); L.Add((i, a.Role, n, g)); } } return L; }, L => { _wAir = false; foreach (var (i, r, n, g) in L) Hangar[(i, r)] = (n, g); }); }
        bool Same() { int n = Math.Min(12, SelL.Count); if (Arcs.Length != n) return false; for (int i = 0; i < n; i++) if (Arcs[i].Ship != SelL[i]) return false; return true; }
    }
    List<int> _decks; public List<int> Decks => _decks ??= [.. S.Ships.Where(s => s.Fac == Me && s.T.Air.Length > 0).Select(s => s.Id)];

    // ---- 机群 ---- 天上的飞机按 Wing 归成队，每帧从快照里归一遍
    public struct WingI { public int Id; public byte Role, Fac; public short Def; public int Home, N, Hurt, Load, Ammo, Ship, Foe, Lead; public float Fuel, V, Alt, Wide; public Vector3 C, To; public PlaneS S; public bool Heli, Air; }
    public WingI[] Wings = new WingI[64]; public int WingN; readonly Dictionary<int, int> _wi = []; public int FindWing(int fac, int id) { for (int i = 0; i < WingN; i++) if (Wings[i].Fac == fac && Wings[i].Id == id) return i; return -1; }
    internal bool MarkerSeen(byte fac, byte seen) => S.SeeAll || S.Mate(fac) || (seen >> S.TeamOf(S.Me) & 1) != 0;
    public bool PlaneSeen(in Craft c) => MarkerSeen(c.Fac, c.Seen);
    // 空空导弹也走 Sam 制导。按弹上的发射机编号区分，飞机被击落后仍能标出已发现的导弹。
    internal bool MarkMissile(in Msl q) => !q.Dead && (!q.Sam || q.Plane > 0) && MarkerSeen(q.Fac, q.Seen);
    public Vector3 PlaneAt(int i) { ref var c = ref S.B.Planes[i]; if (c.S is PlaneS.Deck or PlaneS.Taxi && c.Home >= 0) return S.At[c.Home] * SeaStage.G(c.DeckP); var p = SeaStage.G(c.P); int j = S.A.Planes.Find(c.Id); return j >= 0 ? SeaStage.G(S.A.Planes[j].P).Lerp(p, S.Al) : p; }
    void WingStep()
    {
        WingN = 0; _wi.Clear(); var P = S.B.Planes; for (int i = 0; i < P.N; i++)
        {
            ref var c = ref P[i]; if (c.Dead || c.Wing < 0 || c.S == PlaneS.Fall || !PlaneSeen(c)) continue; int key = c.Fac << 16 | (ushort)c.Wing; if (!_wi.TryGetValue(key, out int k)) { if (WingN == Wings.Length) Array.Resize(ref Wings, WingN * 2); k = _wi[key] = WingN++; Wings[k] = new WingI { Id = c.Wing, Fac = c.Fac, Role = c.Role, Def = c.Def, Home = c.Home, Lead = c.Id, Ship = c.Ship, Foe = c.Foe, S = c.S, Heli = c.Heli, To = SeaStage.G(c.To), Fuel = 1e9f }; }
            ref var w = ref Wings[k]; var p = PlaneAt(i); w.N++; w.C += p; w.Load += c.Load; w.Ammo += c.Ammo; if (c.Hurt > 0) w.Hurt++; w.Fuel = MathF.Min(w.Fuel, c.Fuel); w.V += SeaStage.G(c.V).Length(); w.Alt += p.Y; if (c.Lead || w.N == 1) { w.Lead = c.Id; w.Ship = c.Ship; w.Foe = c.Foe; w.To = SeaStage.G(c.To); } if (c.S is not (PlaneS.Deck or PlaneS.Taxi)) { w.Air = true; w.S = c.S; }
        }
        for (int k = 0; k < WingN; k++) { ref var w = ref Wings[k]; w.C /= w.N; w.V /= w.N; w.Alt /= w.N; } for (int i = 0; i < P.N; i++) { ref var c = ref P[i]; if (c.Dead || c.Wing < 0 || !_wi.TryGetValue(c.Fac << 16 | (ushort)c.Wing, out int k)) continue; float d = (SeaStage.G(c.P) - Wings[k].C).Length(); if (d > Wings[k].Wide) Wings[k].Wide = d; }
        if (SelW.Count > 0) { _tmp.Clear(); foreach (int w in SelW) if (FindWing(Me, w) < 0) _tmp.Add(w); foreach (int w in _tmp) SelW.Remove(w); if (_tmp.Count > 0) Hud.Dirty(); }
    }
    public static string RoleName(byte r) => SeaTxt.Job(r, null); public string Job(byte r, int def) => SeaTxt.Job(r, PlaneName(def)); public string Job(int ship, byte r) { foreach (var a in S.Ships[ship].T.Air) if (a.Role == r) return SeaTxt.Job(r, S.Db.Plane[a.Plane].Name); return RoleName(r); } public static string RoleIcon(byte r, bool heli) => heli ? "n_c_plane_h" : r switch { 0 => "n_c_plane_f", 2 => "n_c_plane_t", 3 => "n_c_plane_h", _ => "n_c_plane_d" };
    public string PlaneName(int def) => S.Db.Planes[def].Name; public string WingDoing(in WingI w) => w.S switch { PlaneS.Deck or PlaneS.Taxi => "在甲板上", PlaneS.Climb => "爬升", PlaneS.Attack => w.Ship >= 0 ? "攻击" + ShipName(w.Ship) : "攻击", PlaneS.Home => "返航", PlaneS.Circle => "排队降落", PlaneS.Land => "降落", PlaneS.Away => "脱离", PlaneS.Dip => "吊放声呐", _ => w.Foe >= 0 ? "拦截敌机" : w.Ship >= 0 && !Friend(w.Ship) ? "去打" + ShipName(w.Ship) : "巡逻" };
    // 只说我方知道的：没认出来的不报名字
    public string ShipName(int i) => S.SeeAll || Friend(i) || Know(i).Known >= 3 ? SeaTxt.Nm(S.Ships[i]) : Know(i).Known == 2 ? SeaShop.Title(SeaShop.Of(S.Ships[i].T), S.Ships[i].T) : "不明目标";

    // ---- 消息 ---- k：b 坏 g 好 ' ' 平常；big 粗体；u 点一下镜头过去看哪条船
    public struct Said_ { public string T; public char K; public int U; public bool Big; public double At; } public readonly List<Said_> Said = []; readonly Dictionary<string, double> _once = []; public readonly byte[] Prize;
    public void Msg(string t, char k, int u = -1, bool big = false) => Hud.Log(t, k, u, big); void Once(string key, double cd, string t, char k, int u = -1, bool big = false) { if (_once.TryGetValue(key, out var v) && Now - v < cd) return; _once[key] = Now; Msg(t, k, u, big); }
    bool Care(int a) => (uint)a < (uint)S.Ships.Length && (Sel.Contains(a) || new Vector2(S.At[a].Origin.X - Rig.X, S.At[a].Origin.Z - Rig.Z).Length() < 700 + Rig.D || Friend(a) && !Obs && S.B.S[a].Own == Me && Speed <= 5);
    string Who(int a) { string n = ShipName(a); if (Obs || S.B.S[a].Own == Me && Own0[a] == Me) return Obs ? $"{FacName(Own0[a])} {n}" : n; return S.Mate(Own0[a]) ? $"友军 {n}" : S.Setup.Fleets.Count > 2 ? $"{FacName(Own0[a])} {n}" : $"敌舰 {n}"; }
    void On(in Ev e)
    {
        bool A = (uint)e.A < (uint)S.Ships.Length, B = (uint)e.B < (uint)S.Ships.Length; int a = e.A, b = e.B; bool our = A && !Obs && S.Mate(Own0[a]), mine = A && !Obs && Own0[a] == Me; char bad = Obs ? ' ' : our ? 'b' : 'g', good = Obs ? ' ' : our ? 'g' : 'b'; switch (e.T)
        {
            case EvT.Msg: if (e.S != null) Msg(e.S, ' ', A ? a : -1); break; case EvT.Signal: if (e.S != null && A) { bool me = Obs || mine; if (me) Msg(e.S, ' ', a); } break;
            case EvT.Sinking: if (A) { string t = Who(a) + ((Fate)Math.Max(0, e.C) switch { Fate.Capsize => " 翻了，正在沉", Fate.Magazine => " 炸开了，正在沉", _ => " 在下沉" }); if (our || Care(a) || S.Ships.Length < 60) Msg(t, bad, a, mine); } break;
            case EvT.Sunk: if (A) Msg($"{Who(a)} {(B && b != a && !Obs && !S.Mate(Own0[a]) && S.B.S[b].Own == Me ? $"被{SeaTxt.Nm(S.Ships[b])}打沉了" : "沉没了")}", bad, a, true); break; case EvT.Magazine: if (A) Msg($"{Who(a)} 弹药库炸了", bad, a, true); break; case EvT.Breakup: if (A) Msg($"{Who(a)} 断成两截", bad, a, true); break;
            case EvT.Taken: if (A) { string by = B ? ShipName(b) : e.Fac < S.Setup.Fleets.Count ? FacName(e.Fac) : "对方"; bool ours = !Obs && e.Fac < S.Setup.Fleets.Count && S.Mate(e.Fac); Msg($"{(Obs || ours ? by + " 夺下了 " : by + " 夺走了 ")}{SeaTxt.Nm(S.Ships[a])}", Obs ? ' ' : ours ? 'g' : 'b', a, true); Prize[a] = 1; } break;
            case EvT.Strike: if (A) Msg($"{Who(a)} {(SeaShop.Old(S.Ships[a].T) ? "投降了" : "降旗了")}", bad, a, true); break; case EvT.Scuttle: if (A) Msg($"{Who(a)} 自己凿沉了", bad, a, true); break; case EvT.Withdrew: if (A) Msg($"{Who(a)} 脱离了战场", ' ', -1, mine); break;
            case EvT.Ram: if (A && B) Msg($"{Who(a)} 撞上了 {ShipName(b)}", our ? 'g' : 'b', b, Care(a) || Care(b)); break; case EvT.BoardGo: if (A && B && (Care(a) || Care(b))) Once("bd" + a + "," + b, 45, $"{Who(a)} 的人跳上了 {ShipName(b)}", our ? 'g' : 'b', b); break;
            case EvT.TorpGo: if (mine && Care(a)) Once("tgo" + a, 10, $"{ShipName(a)} 放出了鱼雷", ' ', a); break; case EvT.TorpHit: if (A) Msg($"{Who(a)} 中了鱼雷", bad, a, mine); break; case EvT.MineBlow: if (A) Msg($"{Who(a)} 触了水雷", bad, a, mine); break;
            case EvT.MslGo: if (e.F > .5f) break; if (!Obs && !(A ? our : e.Fac < S.Setup.Fleets.Count && S.Mate(e.Fac))) Once("min", 10, "反舰导弹来了，小三角标着", 'b', -1, true); else if (!A) Once("mgp" + e.Fac, 8, $"{(Obs || e.Fac != Me ? FacName(Math.Min(e.Fac, S.Setup.Fleets.Count - 1)) + "的" : "")}飞机放出了反舰导弹", ' '); else if (Care(a)) Once("mgo" + a, 8, $"{Who(a)} 发射了反舰导弹", ' ', a); break; case EvT.MslHit: if (A) Msg($"{Who(a)} 中了导弹", bad, a, mine); break; case EvT.MslDead: if (A && our) Once("mdead", 6, $"{ShipName(a)} 打掉了来袭的导弹", 'g', a); break;
            case EvT.PlaneLost: if (e.Fac < S.Setup.Fleets.Count) { bool o = !Obs && S.Mate(e.Fac); Once(o ? "plo" : "ple", 15, o ? $"损失了一架{PlaneK(e.C)}" : $"打下一架{PlaneK(e.C)}", Obs ? ' ' : o ? 'b' : 'g'); } break; case EvT.Trap: if (mine && e.F > .5f) Msg($"一架{PlaneK(e.C)}着舰时摔在 {ShipName(a)} 上", 'b', a); break;
            case EvT.Aground: if (mine) Msg($"{ShipName(a)} 搁浅了", 'b', a, true); break; case EvT.Afloat: if (mine) Msg($"{ShipName(a)} 从浅滩上退下来了", 'g', a); break; case EvT.MastFall: if (A && Care(a)) Once("mast" + a, 6, $"{Who(a)} 的桅杆倒了", bad, a); break; case EvT.OarShear: if (A && Care(a)) Once("oar" + a, 20, $"{Who(a)} 的桨被撞断了一片", bad, a); break;
            case EvT.RudderOut: if (mine) Msg($"{ShipName(a)} {(e.B == 2 ? "的舵修好了" : e.B == 1 ? "的舵卡住了" : "的舵打坏了")}", e.B == 2 ? 'g' : 'b', a); break; case EvT.EngineOut: if (mine && (e.B == 2 || Care(a) || e.F < .1f)) Msg($"{ShipName(a)} {(e.B == 2 ? "的主机修好了" : e.F < .1f ? "的主机停了" : "的主机受了伤")}", e.B == 2 ? 'g' : 'b', a); break;
            case EvT.Fire: if (A && Care(a) && e.F > .2f) Once("fire" + a, 60, $"{Who(a)} 着火了", bad, a); break; case EvT.Flood: if (mine && Care(a)) Once("fl" + a, 60, $"{ShipName(a)} 开始进水", 'b', a); break; case EvT.List: if (mine && e.B >= 2) Msg($"{ShipName(a)} 斜到 {MathF.Abs(e.F) * 57.3f:0} 度了", 'b', a); break;
            case EvT.Contact: if (A && !our) Once("see", 8, SeaTxt.Found(Know(a).By, S.Ships[a].T.Sub && Know(a).Sub ? "一条潜艇" : ShipName(a) == "不明目标" ? "一个目标" : ShipName(a)), ' ', a); break; case EvT.Smoke: if (A && e.B == 1 && Care(a)) Once("sm" + a, 60, $"{Who(a)} 在放烟幕", ' ', a); break;
        }
    }
    string PlaneK(int def) => (uint)def < (uint)S.Db.Planes.Length ? S.Db.Planes[def].Name : "飞机";
}
