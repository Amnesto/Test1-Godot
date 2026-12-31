using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;
using Unit = Era.Sim.Unit;

namespace Era.Ui;

// 命令按钮。Fam：1 排队列的年代，2 近现代，3 都有
public sealed record Btn(string Id, string Text, string Icon, string KeyT, Key Key, int Fam);

// 下命令：按钮、快捷键、右键最后都走到这里
public sealed partial class Play
{
    public enum Md { No, Charge, Bomb, Air } public Md Mode; public bool CapMode; // CapMode：叫来的战斗机去巡逻，不对地
    public static readonly Btn[] Btns = [
        new("line", "横队", "o_line", "1", Key.Key1, 1), new("column", "纵队", "o_column", "2", Key.Key2, 1), new("square", "方阵", "o_square", "3", Key.Key3, 1), new("sauto", "自行掩护", "o_sauto", "1", Key.Key1, 2), new("scr", "蹲下", "o_scr", "2", Key.Key2, 2), new("spr", "趴下", "o_spr", "3", Key.Key3, 2), new("sst", "站立", "o_sst", "4", Key.Key4, 2),
        new("run", "跑步", "o_run", "R", Key.R, 3), new("halt", "停止", "o_halt", "X", Key.X, 3), new("will", "自由开火", "o_will", "F", Key.F, 3), new("volley", "齐射", "o_volley", "V", Key.V, 1), new("charge", "冲锋", "o_charge", "C", Key.C, 3), new("garrison", "进驻", "o_garrison", "G", Key.G, 1), new("bomb", "炮击地面", "o_bomb", "B", Key.B, 3),
        new("floor", "守哪一层", "o_floor", "G", Key.G, 2), new("peel", "看屋里", "o_peel", "H", Key.H, 2), new("ride", "上车登机", "o_ride", "Z", Key.Z, 2), new("out", "下车", "o_out", "U", Key.U, 2), new("lift", "起飞降落", "o_lift", "L", Key.L, 2), new("home", "返航补弹", "o_home", "J", Key.J, 2), new("call", "叫飞机", "o_call", "T", Key.T, 2), new("cap", "空优巡逻", "o_cap", "V", Key.V, 2)];

    // ---- 界面自己记着的状态：刚下的命令要等下一份快照才看得见 ----
    bool Fresh(int u) => S.B.T <= EchoT[u] + .12f; void Echo(int u) { if (!Fresh(u)) EWill[u] = EVolley[u] = ERun[u] = 0; EchoT[u] = S.B.T; }
    public bool WillOf(int u) => Fresh(u) && EWill[u] != 0 ? EWill[u] > 0 : S.B.U[u].Will; public bool VolleyOf(int u) => Fresh(u) && EVolley[u] != 0 ? EVolley[u] > 0 : S.B.U[u].Volley;
    // 现在执行着的命令：自己下的那份还对得上就用它（带目标编号），否则用快照里的
    public Order OrderOf(int u) { ref var q = ref S.B.U[u]; ref var g = ref Gave[u]; if (g.Any && (S.B.T <= g.T + .12f || q.Ord == g.O.T)) return g.O; var o = Order.Of(q.Ord); o.X = q.OrdX; o.Z = q.OrdZ; if (!float.IsNaN(q.OrdDir)) { o.Dir = q.OrdDir; o.HasDir = true; } o.Target = q.Ord == Ord.Attack ? _probe[u].Target >= 0 ? _probe[u].Target : q.Tgt : -1; o.House = _probe[u].House; o.Fort = _probe[u].Fort; if (_probe[u].R > 0) o.R = _probe[u].R; return o; }

    // 开战前直接改，开战后排进模拟的队列
    void Do(int u, int tag, Action<Battle> f) { if (Deploy) { f(S.Host.Battle); _keep[(u, tag)] = f; Retake(); } else S.Host.Post(f); }
    readonly List<(int u, Order o)> _out = [];
    public void Send(int u, in Order o) { if (Mine(u) && Live(u)) _out.Add((u, o)); }
    // 把攒着的命令一起发出去。一支都执行不了时说一声
    public void Flush(string fail = null)
    {
        if (_out.Count == 0) return; var L = _out.ToArray(); _out.Clear(); foreach (var (u, o) in L) { Gave[u] = new Given { O = o, T = S.B.T, Any = true }; _probe[u].PathT = -9; }
        S.Host.Ask(b => { int ok = 0; ulong bad = 0; for (int i = 0; i < L.Length; i++) if (b.Cmd(b.Units[L[i].u], L[i].o)) ok++; else if (i < 64) bad |= 1ul << i; return (ok, bad); }, r => { for (int i = 0; i < L.Length && i < 64; i++) if ((r.bad >> i & 1) != 0) Gave[L[i].u].Any = false; if (r.ok == 0) Once("no", 2, fail ?? "这道命令现在执行不了", ' '); });
    }
    readonly HashSet<string> _did = []; public void Did(string k) => _did.Add(k); public bool Has(string k) => _did.Contains(k);
    public (float x, float z, double t, bool foe) Mark_ = (0, 0, -9, false); void Ping(float x, float z, bool foe) => Mark_ = (x, z, Now, foe);

    // ---- 走 ----
    public void Go(List<Goal> L)
    {
        if (L.Count == 0) return; Did("move"); if (Deploy) { Put(L); float px = 0, pz = 0; foreach (var g in L) { px += S.B.U[g.U].X / L.Count; pz += S.B.U[g.U].Z / L.Count; } Ping(px, pz, false); return; }
        float mx = 0, mz = 0; foreach (var g in L)
        {
            mx += g.X / L.Count; mz += g.Z / L.Count; Order o; if (g.House >= 0 || g.Fort >= 0) { o = Order.Of(Ord.Garrison); o.X = g.X; o.Z = g.Z; o.House = g.House; o.Fort = g.Fort; o.V = FloorV[g.U]; Did("house"); } else { o = Order.Move(g.X, g.Z); o.Dir = g.Dir; o.HasDir = g.HasDir; o.Face = g.Face; o.Files = g.Files; if (g.Face) Did("line"); if (g.Form is { } nf && nf != S.B.U[g.U].Form) { var fo = Order.Of(Ord.Form); fo.Form = nf; int k = g.U; S.Host.Post(b => b.Cmd(b.Units[k], fo)); } } o.Run = RunPref[g.U]; Send(g.U, o);
        }
        Ping(mx, mz, false); Flush("过不去，换个地方");
    }
    public void Attack(int foe, bool charge)
    {
        var G = Ground_(); if (G.Count == 0) return; if (Deploy) { Msg("先摆好部队，开战后再下这道命令", ' '); return; }
        int sent = 0;
        foreach (var i in G)
        {
            if (charge && U[i].Cls == Cls.Art || U[foe].Cls == Cls.Air && UsesFpv(i)) continue;
            Send(i, Order.Attack(foe, charge, charge || RunPref[i])); sent++;
        }
        if (sent == 0 && G.Exists(UsesFpv)) { Msg("FPV 无人机只能攻击地面部队", ' '); return; }
        Did(charge ? "charge" : "attack"); Ping(S.B.U[foe].X, S.B.U[foe].Z, true); Flush("够不着，也过不去");
    }
    public bool Gunner(int i) { var K = U[i].K; if (K.Cls == Cls.Art) return !K.Mg; if (K.Cls == Cls.Veh) return Array.Exists(S.Db.Veh[K.Vh].W, w => w.K == 'g'); return K.Hel && S.Db.Air[K.Ac].Atk; }
    bool SelectedPlane(int i) => Mine(i) && Live(i) && Plane(U[i].K);
    public void Bomb(float x, float z, float r, int house, int fort)
    {
        var o = Order.Of(Ord.Bomb); o.X = x; o.Z = z; o.R = r; o.House = house; o.Fort = fort;
        int n = 0; foreach (var i in Ground_()) if (Gunner(i)) { Send(i, o); n++; }
        var air = Aircraft.FlightOrder(x, z, house >= 0 || fort >= 0 ? 9 : r); bool planes = false;
        foreach (var i in Sel) if (SelectedPlane(i)) { Send(i, air); planes = true; }
        if (planes) { Did("air"); Ping(Math.Clamp(air.X, -S.Land.Radius, S.Land.Radius), Math.Clamp(air.Z, -S.Land.Radius, S.Land.Radius), true); }
        else if (n > 0) Ping(x, z, true);
        Flush(planes && n == 0 ? "飞机还在补弹，或者正在执行任务" : "打不到那儿：太远、太近，或者自己人挡在炮口前面");
    }
    // 叫飞机。dir 是进场方向，没拖就从自己后方来
    public void Fly(Vector3 a, Vector3 b, bool drag, int foe)
    {
        if (Deploy) { Msg("开战后才能叫飞机", ' '); return; } var L = Sel.Where(SelectedPlane).ToList(); if (L.Count == 0) return; float x = drag ? (a.X + b.X) / 2 : a.X, z = drag ? (a.Z + b.Z) / 2 : a.Z, d = drag ? MathF.Atan2(b.X - a.X, b.Z - a.Z) : S.Setup.Factions[Me].HomeDir; int k = 0;
        foreach (var i in L)
        {
            bool cap = CapMode && !S.Db.Air[U[i].K.Ac].Bm;
            float s = cap ? (k - (L.Count - 1) / 2f) * 34 : 0;
            var o = Aircraft.FlightOrder(x + MathF.Cos(d) * s, z - MathF.Sin(d) * s, 9, d, drag, foe, cap);
            Send(i, o); k++;
        }
        Did("air"); Ping(Math.Clamp(x, -S.Land.Radius, S.Land.Radius), Math.Clamp(z, -S.Land.Radius, S.Land.Radius), true);
        Flush("飞机还在补弹，或者已经在天上了"); Mode = Md.No;
    }
    // 上车：点自己的车，选中的班上去，坐满了换旁边的；点自己的班，选中的车去接
    int Seats(int v) { var K = U[v].K; int c = K.Cls == Cls.Veh ? S.Db.Veh[K.Vh].Cap : K.Hel ? S.Db.Air[K.Ac].Cap : 0; if (c == 0) return 0; for (int i = 0; i < U.Length; i++) if (S.B.U[i].RideIn == v) c -= S.B.U[i].N; return c; }
    public bool Carrier(int v) { var K = U[v].K; return K.Cls == Cls.Veh ? S.Db.Veh[K.Vh].Cap > 0 : K.Hel && S.Db.Air[K.Ac].Cap > 0; } public bool Rider(int i) => OnFoot(U[i].K) && U[i].K.Modern;
    public bool Ride(List<int> G, int v)
    {
        if (!Mine(v) || !Live(v)) return false; var F = G.FindAll(i => i != v && Rider(i) && S.B.U[i].RideIn != v); if (Carrier(v) && F.Count > 0)
        {
            var C = new List<int> { v }; for (int i = 0; i < U.Length; i++) if (i != v && Mine(i) && Live(i) && Carrier(i) && U[i].Cls == U[v].Cls && Dist(i, v) < 110) C.Add(i); var left = C.ConvertAll(Seats); int n = 0; foreach (var i in F) for (int k = 0; k < C.Count; k++) if (left[k] >= S.B.U[i].N) { left[k] -= S.B.U[i].N; LoadIn(i, C[k]); n++; break; } if (n < F.Count) Msg(n > 0 ? $"坐满了，还有 {F.Count - n} 个班上不去" : $"{U[v].Name} 坐不下了", ' '); Did("ride"); Ping(S.B.U[v].X, S.B.U[v].Z, false); Flush("现在上不去"); return true;
        }
        if (Rider(v)) { var c = G.FindAll(i => i != v && Carrier(i) && Seats(i) >= S.B.U[v].N); if (c.Count == 0) return false; c.Sort((a, b) => Dist(a, v).CompareTo(Dist(b, v))); var o = Order.Of(Ord.Pick); o.Target = v; o.X = S.B.U[v].X; o.Z = S.B.U[v].Z; Send(c[0], o); Did("ride"); Flush("过不去接人"); return true; } return false;
    }
    void LoadIn(int i, int v) { var o = Order.Of(Ord.Load); o.V = v; o.Target = v; o.X = S.B.U[v].X; o.Z = S.B.U[v].Z; if (Deploy) { var q = o; _keep[(i, 9)] = b => b.Cmd(b.Units[i], q); Msg($"{U[i].Name} 开战后上 {U[v].Name}", ' '); } else Send(i, o); }
    float Dist(int a, int b) => M0.Hyp(S.B.U[a].X - S.B.U[b].X, S.B.U[a].Z - S.B.U[b].Z);
    int Near(int u, float max, Func<int, bool> ok) { int best = -1; float bd = max; for (int i = 0; i < U.Length; i++) if (ok(i)) { float d = Dist(u, i); if (d < bd) { bd = d; best = i; } } return best; }
    bool Enemy(int i) => !Friend(i) && Live(i) && S.Shown(i);

    // ---- 按钮 ----
    // 小队用 0 表示自行掩护，指定姿势从 1 开始。命令和高亮共用这个映射。
    static int StanceMode(string id) => id switch
    {
        "sst" => 1 + (int)Pose.Stand, "scr" => 1 + (int)Pose.Crouch, "spr" => 1 + (int)Pose.Prone, _ => 0
    };
    public void Do(string id)
    {
        if (id == "peel") { PeelKey(); Hud.Dirty(); return; } if (Obs || Ended) return; var G = new List<int>(Ground_(true)); var A = G.FindAll(i => !U[i].K.Modern); var N = G.FindAll(i => U[i].K.Modern); if (G.Count > 0) Did(id); switch (id)
        {
            case "line": case "column": case "square": { var f = id == "line" ? Form.Line : id == "column" ? Form.Column : Form.Square; var L = A.FindAll(i => f == Form.Square ? U[i].Cls == Cls.Inf && !U[i].K.NoSq : U[i].Cls is Cls.Inf or Cls.Cav); if (L.Count == 0) return; foreach (var i in L) { var g = f; if (f == Form.Line && U[i].K.Skirm > 0) g = S.B.U[i].Form == Form.Skirm ? Form.Line : Form.Skirm; if (Deploy) { Put([new Goal { U = i, X = S.B.U[i].X, Z = S.B.U[i].Z, Dir = S.B.U[i].Dir, HasDir = true, Form = g }]); } else { var o = Order.Of(Ord.Form); o.Form = g; Send(i, o); } } Flush("现在变不了队形"); break; }
            case "sauto": case "scr": case "spr": case "sst":
            {
                var L = N.FindAll(i => OnFoot(U[i].K) && S.B.U[i].RideIn < 0); if (L.Count == 0) return;
                int v = StanceMode(id); if (v > 0 && L.TrueForAll(i => Stance[i] == v)) v = 0;
                var o = Order.Of(Ord.Stance); o.V = v;
                foreach (int i in L) { Stance[i] = (byte)v; Do(i, 2, b => b.Cmd(b.Units[i], o)); }
                break;
            }
            case "run": { if (G.Count == 0) return; bool v = !G.TrueForAll(i => RunPref[i]); foreach (var i in G) { RunPref[i] = v; int k = i; if (!Deploy) S.Host.Post(b => { var u = b.Units[k]; if (u.Order.T is Ord.Move or Ord.Attack or Ord.Garrison) { u.Run = v; u.Order.Run = v; } }); } break; }
            case "halt": Mode = Md.No; foreach (var i in Sel) if (Mine(i) && Live(i)) Send(i, Order.Of(Ord.Halt)); if (Deploy) { _out.Clear(); Later(); return; } Flush(); break;
            case "will": { if (G.Count == 0) return; bool v = !G.TrueForAll(WillOf); foreach (var i in G) { Echo(i); EWill[i] = (sbyte)(v ? 1 : -1); int k = i; Do(i, 3, b => b.Units[k].Will = v); } break; }
            case "volley": { var L = A.FindAll(i => U[i].Cls == Cls.Inf && U[i].K.Range > 0); if (L.Count == 0) return; bool v = !L.TrueForAll(VolleyOf); foreach (var i in L) { Echo(i); EVolley[i] = (sbyte)(v ? 1 : -1); int k = i; Do(i, 4, b => b.Units[k].Volley = v); } break; }
            case "charge": { if (Deploy) { Later(); return; } var L = G.FindAll(i => U[i].Cls is not (Cls.Art or Cls.Gen) && S.B.U[i].RideIn < 0 && !(U[i].K.Hel && !S.Db.Air[U[i].K.Ac].Atk)); if (L.Count == 0) return; int n = 0; foreach (var i in L) { int e = Near(i, U[i].Cls == Cls.Cav ? 320 : 130, k => Enemy(k) && S.B.U[k].State == UState.Ok && U[k].Cls != Cls.Air && S.B.U[k].RideIn < 0); if (e >= 0) { Send(i, Order.Attack(e, true, true)); n++; } } if (n > 0) { Mode = Md.No; Flush("冲不过去"); } else { Mode = Mode == Md.Charge ? Md.No : Md.Charge; if (Mode == Md.Charge) Msg("附近没有敌人，点一个目标冲上去", ' '); } break; }
            case "bomb":
                if (Deploy) { Later(); return; }
                if (Mode == Md.Bomb) Mode = Md.No;
                else if (Sel.Any(SelectedPlane)) { Mode = Md.Bomb; CapMode = false; Msg("点选空袭中心，按住拖动调整半径。投弹可能散布到圈外", ' '); }
                else if (G.Exists(Gunner)) { Mode = Md.Bomb; Msg("点地面轰那一片，按住拖动改大小；点房子、碉堡就专打它", ' '); }
                break;
            case "garrison": { var L = A.FindAll(i => U[i].Cls == Cls.Inf); if (L.Count == 0) return; if (S.Land.Forts.Length == 0) { Msg("这张图上没有能进驻的农庄、院子", ' '); return; } int bu = -1, bf = -1; float bd = 1e9f; foreach (var i in L) foreach (var f in S.Land.Forts) { float d = M0.Hyp(S.B.U[i].X - f.X, S.B.U[i].Z - f.Z); if (d < bd) { bd = d; bu = i; bf = f.I; } } if (Deploy && _zone.In(S.Land.Forts[bf].X, S.Land.Forts[bf].Z) < 0) { Msg($"{S.Land.Forts[bf].Name} 不在布阵区里", ' '); return; } Go([new Goal { U = bu, X = S.Land.Forts[bf].X, Z = S.Land.Forts[bf].Z, Fort = bf, Dir = S.B.U[bu].Dir }]); break; }
            case "floor": { var L = N.FindAll(i => OnFoot(U[i].K)); if (L.Count == 0) return; int v = (FloorV[L[0]] + 1) % 3; foreach (var i in L) { FloorV[i] = (byte)v; var o = Order.Of(Ord.Floor); o.V = v; int k = i; Do(i, 5, b => b.Cmd(b.Units[k], o)); } Msg(v switch { 0 => "整栋都守：楼上楼下的窗口都站人，门口和楼梯另有人看着", 1 => "只守楼上：看得远，手榴弹不好扔进来，但底层没人看门", _ => "只守底层：看死门口和低处的窗，楼上空着" }, ' '); break; }
            case "ride": { var F = N.FindAll(i => Rider(i) && S.B.U[i].RideIn < 0); if (F.Count > 0) { var C = new List<(int v, int left)>(); for (int i = 0; i < U.Length; i++) if (Mine(i) && Live(i) && Carrier(i)) C.Add((i, Seats(i))); if (C.Count == 0) { Msg("这一仗没有带运兵车或运输直升机", ' '); return; } int n = 0; foreach (var i in F) { int b = -1; float bd = 1e9f; for (int k = 0; k < C.Count; k++) if (C[k].left >= S.B.U[i].N && Dist(i, C[k].v) < bd) { bd = Dist(i, C[k].v); b = k; } if (b < 0) continue; C[b] = (C[b].v, C[b].left - S.B.U[i].N); LoadIn(i, C[b].v); n++; } Flush("现在上不去"); if (n < F.Count) Msg(n == 0 ? "没有空位了" : $"位子不够，{F.Count - n} 个班留下走路", ' '); } else { int n = 0; foreach (var v in N) if (Carrier(v)) { int e = Near(v, 1e9f, k => Mine(k) && Live(k) && Rider(k) && S.B.U[k].RideIn < 0 && S.B.U[k].N <= Seats(v)); if (e >= 0) { var o = Order.Of(Ord.Pick); o.Target = e; o.X = S.B.U[e].X; o.Z = S.B.U[e].Z; Send(v, o); n++; } } if (n > 0) Flush("过不去接人"); else Msg("附近没有坐得下的班", ' '); } break; }
            case "out": { int n = 0; foreach (var i in N) { if (S.B.U[i].RideIn >= 0 || Carrier(i) && Array.Exists(S.B.U, q => q.RideIn == i)) { Send(i, Order.Of(Ord.Unload)); n++; } else if (OrderOf(i).T == Ord.Load) { Send(i, Order.Of(Ord.Halt)); n++; } } if (n > 0) Flush("现在下不来"); else Msg("选中的没有人坐在车上、机上", ' '); break; }
            case "lift": { var H = N.FindAll(i => U[i].K.Hel); if (H.Count == 0) return; if (Deploy) { Msg("开战后才能起飞", ' '); return; } bool up = H.TrueForAll(Flying); foreach (var i in H) Send(i, Order.Of(up ? Ord.Land : Ord.Lift)); Flush(up ? "旋翼要一片没有树和房子的平地" : "现在飞不起来"); break; }
            case "home": { var H = N.FindAll(i => U[i].K.Hel); if (H.Count == 0) return; if (Deploy) { Later(); return; } foreach (var i in H) Send(i, Order.Of(Ord.Home)); Flush("机舱里还坐着人，先放下来"); break; }
            case "call": { if (Deploy) { Msg("开战后才能叫飞机", ' '); return; } int first = -1, next = -1; bool past = !Sel.Any(i => Plane(U[i].K)); for (int i = 0; i < U.Length; i++) if (Mine(i) && S.B.U[i].AirReady) { if (first < 0) first = i; if (past && next < 0) next = i; if (Sel.Contains(i)) past = true; } int c = next >= 0 ? next : first; if (c < 0) { Msg(U.Any(u => Mine(u.Id) && Plane(u.K)) ? "飞机都在天上，或者还在补弹" : "这一仗没有带飞机", ' '); return; } Sel.Clear(); Sel.Add(c); Mode = Md.Air; Msg(CapMode ? "空优巡逻：点一个地方，飞机就守在那片天上。V 改回对地" : "点目标或地面出击，拖动定进场方向，按 B 圈选空袭区域", ' '); break; }
            case "cap": { if (Deploy) { Msg("开战后才能叫飞机", ' '); return; } int f = -1; foreach (var u in U) if (Mine(u.Id) && Live(u.Id) && Plane(u.K) && !S.Db.Air[u.K.Ac].Bm && (f < 0 || Sel.Contains(u.Id))) f = u.Id; if (f < 0) { Msg("这一仗没有带战斗机，轰炸机不能巡逻", ' '); return; } bool had = Sel.Contains(f); CapMode = !had || !CapMode; if (!had) { Sel.Clear(); Sel.Add(f); } Mode = Md.Air; Msg(CapMode ? "空优巡逻：点一个地方，飞机就守在那片天上，敌机靠近就去拦" : "改回对地攻击：点战场上的目标", ' '); break; }
        }
        Hud.Dirty();
    }
    void Later() => Msg("先摆好部队，开战后再下这道命令", ' ');
    public bool Flying(int i) { ref var q = ref S.B.U[i]; for (int k = q.AirO; k < q.AirO + q.AirN; k++) { var p = S.B.Planes[k]; if (!p.Gone && !p.Dead && (!U[i].K.Hel || p.Y > S.Ground.Y(p.X, p.Z) + 2.5f)) return true; } return false; }

    // 按钮现在该不该显示、按没按下、能不能点
    public void State(string id, out bool show, out bool on, out bool off, out string text)
    {
        int n = 0, a = 0, m = 0, inf = 0, gunInf = 0, sq = 0, foot = 0, sta = 0, shoot = 0, gun = 0, chg = 0, car = 0, hel = 0, form = 0, st = 0, run = 0, will = 0, vol = 0, bomb = 0, gar = 0, fl = 0, wr = 0, inCar = 0, onlyHel = 0, veh = 0; text = null; Form F = id == "column" ? Form.Column : id == "square" ? Form.Square : Form.Line; int sv = StanceMode(id);
        foreach (var i in Sel) { if (!Mine(i) || !Live(i) || S.B.U[i].State != UState.Ok || Plane(U[i].K)) continue; var K = U[i].K; ref var q = ref S.B.U[i]; n++; if (K.Modern) { m++; if (OnFoot(K)) { foot++; if (FloorV[i] > 0) fl++; if (q.RideIn < 0) { wr++; if (Stance[i] == sv) sta++; } } if (K.Cls == Cls.Veh) veh++; if (K.Hel) { hel++; onlyHel++; } if (Carrier(i)) car++; if (q.RideIn >= 0) inCar++; } else { a++; if (K.Cls == Cls.Inf) { inf++; if (K.Range > 0) { gunInf++; if (VolleyOf(i)) vol++; } if (!K.NoSq) sq++; } if (K.Cls is Cls.Inf or Cls.Cav) { form++; if (q.Form == F || F == Form.Line && q.Form == Form.Skirm) st++; } } if (K.Range > 0 || K.Cls is Cls.Veh || K.Hel) shoot++; if (Gunner(i)) { gun++; if (OrderOf(i).T == Ord.Bomb) bomb++; } if (K.Cls is not (Cls.Art or Cls.Gen)) chg++; if (RunPref[i]) run++; if (WillOf(i)) will++; if (q.Form == Form.Garrison || OrderOf(i).T == Ord.Garrison) gar++; }
        bool plane = false, carAll = false, fighter = false; if (id is "call" or "cap" or "ride" or "out") foreach (var u in U) if (Mine(u.Id) && Live(u.Id)) { if (Plane(u.K)) { plane = true; if (!S.Db.Air[u.K.Ac].Bm) fighter = true; } else if (Carrier(u.Id)) carAll = true; } bool pure = m > 0 && onlyHel == n; show = on = false; off = n == 0; switch (id)
        {
            case "line": case "column": show = a > 0; on = form > 0 && st == form; off = form == 0; break; case "square": show = a > 0; on = sq > 0 && st >= sq; off = sq == 0; break; case "volley": show = a > 0 && gunInf > 0; on = gunInf > 0 && vol == gunInf; break; case "garrison": show = a > 0 && inf > 0 && S.Land.Forts.Length > 0; on = gar > 0 && gar >= inf; break;
            case "sauto": case "scr": case "spr": case "sst": show = foot > 0; on = wr > 0 && sta == wr; off = wr == 0; break; case "run": show = n > 0 && !pure; on = n > 0 && run == n; text = a == 0 ? "突进" : "跑步"; break; case "halt": show = true; off = Deploy || n == 0 && !Sel.Any(i => Mine(i) && Plane(U[i].K)); break; case "will": show = n > 0; on = will == n && n > 0; off = shoot == 0; text = a > 0 && m == 0 ? "自由射击" : "自由开火"; break; case "charge": show = n > 0; on = Mode == Md.Charge; off = Deploy || chg == 0; break;
            case "bomb":
                bool air = Sel.Any(SelectedPlane);
                show = gun > 0 || air; on = Mode == Md.Bomb || gun > 0 && bomb == gun; off = Deploy;
                if (air) text = gun > 0 ? "区域攻击" : "区域空袭";
                break;
            case "floor": show = foot > 0; on = fl > 0; break; case "peel": show = foot > 0 && S.Land.Houses.Length > 0; on = Peeling; off = false; break; case "ride": show = carAll && (foot > 0 || car > 0); off = wr == 0 && car == 0; break; case "out": show = carAll && (inCar > 0 || car > 0); break; case "lift": case "home": show = hel > 0; off = Deploy; break; case "call": show = plane; on = Mode == Md.Air && !CapMode; off = Deploy; break; case "cap": show = fighter; on = Mode == Md.Air && CapMode; off = Deploy; break;
        }
    }
    // 副官代管：把自己这一方交给电脑指挥官，再点一下收回来
    public void SetAuto(bool on) { if (Obs || Battle.Commanders == null) { Msg("电脑指挥官还没有装上", ' '); return; } Auto = on; int me = Me; void F(Battle b) { var f = b.Fac[me]; if (on) { f.Human = false; f.Cmd = Battle.Commanders(b, f); } else { f.Cmd = null; f.Human = true; } } if (Deploy) _keep[(-1, 0)] = F; else S.Host.Post(F); Msg(on ? "副官接手了，再点一下收回指挥" : "指挥权收回来了", ' '); Hud.Dirty(); }
}
