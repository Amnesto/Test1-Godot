using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 上下车：人一个一个从尾门、车厢两边钻进去，到地方再一个一个跳下来找掩体。车被打穿，里头的人跟着遭殃；车毁了，活着的爬出来接着打。
// 走到车跟前靠步兵自己；最后 26 米、排队、进门、出门由这里管。坐好以后 U.RideIn 是车的编队号，兵的 Mnt 是 Riding，步兵的脑子歇着。直升机也归这里：落稳了、尾门放下来才能上下
public sealed partial class Vehicles : ICarrier
{
    // 能坐人的家伙：一辆车，或者一队直升机里带头的那架。每次用之前 Sync 一下
    sealed class Ferry
    {
        public Unit U; public VehRec V; public AirRec A; public AirRec.Plane P; public float X, Y, Z, Dir, Hw, Hl, Reach = 26, Gap = .42f; public int Cap; public (float x, float z, float dir)[] Doors; readonly float[] _door = [0, 0];
        public float[] DoorT => V != null ? V.DoorT : _door; public bool Dead => V != null ? V.Dead : A.Left == 0; public Vector3 Pos => V != null ? V.Pos : P.Pos; public Vector3 World(Vector3 l) => V != null ? V.World(l) : P.World(l);
        public bool Open => V != null ? !V.Dead && U.State == UState.Ok && V.OutT < 0 : A.Left > 0 && U.State == UState.Ok; public bool Ready => V != null ? MathF.Abs(V.Sp) < .25f : P.On && P.Gear && (!A.Ty.Ramp || P.RampA > .8f);
        public void Hold(float t) { if (V != null) V.HoldT = t; else A.HoldT = t; }
        public void Wait() { if (V != null) ((VehBrain)U.Brain).Wait(); }
        public Ferry(Unit u) { U = u; V = u.Veh; A = u.Air; if (V != null) { Cap = V.Ty.V.Cap; Doors = V.Ty.Doors; Hw = V.Hw; Hl = V.Hl; } else { var T = A.Ty; Cap = T.D.Cap * u.N0; Hw = T.Body.X1; Hl = -T.Body.Z0; Reach = 15; Gap = T.D.Big ? .24f : .42f; Doors = new (float, float, float)[Math.Min(2, T.Exit.Length)]; for (int i = 0; i < Doors.Length; i++) { var e = T.Exit[i]; Doors[i] = (e.x, e.z, MathF.Abs(e.x) > .6f ? e.x > 0 ? C.PI / 2 : -C.PI / 2 : C.PI); } } Sync(); }
        public void Sync() { if (V != null) { X = V.X; Y = V.Y; Z = V.Z; Dir = V.Dir; return; } if (P == null || !P.On) { P = A.Planes[0]; foreach (var q in A.Planes) if (q.On) { P = q; break; } } X = P.X; Y = P.Y; Z = P.Z; Dir = P.H; }
    }
    readonly Dictionary<int, Ferry> _fer = [];
    Ferry Car(Unit u)
    {
        // 界面演示只有车辆外观和位姿。没有车型数据就不能派人登车，也不能缓存成运输车。
        if (u == null || (u.Veh != null ? u.Veh.Ty == null : u.Air?.Ty is not { D.Hel: true })) return null;
        if (!_fer.TryGetValue(u.Id, out var f)) _fer[u.Id] = f = new Ferry(u);
        f.Sync();
        return f;
    }
    sealed class Lift { public Unit U; public Ferry V; public int St; public float T0, GoT = -99; public bool Has; public Order Next; }     // St 0 正在上 1 坐着 2 正在下；Next 下来以后去哪
    readonly List<Lift> _lifts = [];
    Lift Of(Unit u) { foreach (var l in _lifts) if (l.U == u) return l; return null; }

    // 能坐车的：步兵班、连部，还有扛得动的机枪、迫击炮、导弹组。骑马的、赶大象的、拖着炮的不行
    public static bool CanRide(Unit u) => u.State == UState.Ok && u.N > 0 && !u.Horse && u.Big == BigK.No && (u.Cls is Cls.Inf or Cls.Gen || u.Cls == Cls.Art && !u.K.Aag && (u.K.Mg || u.K.Mo || u.K.Msl != null || u.K.Ags));
    int Aboard(Unit v, Unit not) { int n = 0; foreach (var l in _lifts) if (l.V.U == v && l.U != not && l.U.N > 0) n += l.U.N; return n; }
    // 还坐得下几个人（正往车上走的也算）；不是能载人的车、毁了的车返回 0
    public int Room(Unit veh) => Car(veh) is { Open: true } v ? Math.Max(0, v.Cap - Aboard(veh, null)) : 0;
    // 这个班坐得进吗。比座位多两三个人也挤得进去，但一趟只能这一个班
    public bool Fits(Unit u, Unit veh) { if (u == null || u.Veh != null || u.Air != null || Car(veh) is not { Open: true } v || u.Fac != veh.Fac || !CanRide(u)) return false; int c = v.Cap, s = Aboard(veh, u); return c > 0 && (s + u.N <= c || s == 0 && u.N <= c + 3); }
    // 上车：车停下来等，人自己跑过来
    public bool Seat(Unit u, Unit veh)
    {
        if (u != null && u.RideIn >= 0) return u.RideIn == veh.Id; if (!Fits(u, veh)) { if (u != null && Car(veh) is { Dead: false } no) B.Say(new Ev { T = EvT.Msg, S = $"{veh.Name} 坐不下 {u.Name}", A = u.Id, Fac = u.Fac, P = no.Pos }); return false; }
        var l = Of(u); if (l != null) { if (l.V.U == veh && l.St == 0) return true; if (l.St == 0) Quit(l); return false; } var f = Car(veh); f.Wait(); _lifts.Add(new Lift { U = u, V = f, T0 = B.T }); u.Charge = false; if (f.A != null) Aircraft.Of(B).Fetch(veh, u); return true;
    }
    // 下车。now：一起跳下来，不排队
    public void Drop(Unit veh, bool now) { if (Car(veh) is not { } v) return; if (now) { Spill(v, 0); return; } for (int i = 0; i < _lifts.Count; i++) { var l = _lifts[i]; if (l.V != v || l.St == 2) continue; if (l.St == 0) Quit(l); else Off(l, null); } }
    void Off(Lift l, Order? next) { l.St = 2; l.T0 = B.T; l.GoT = -99; l.Has = next.HasValue; l.Next = next ?? default; }
    // 这个编队上头坐着、正在上下的班都完事了吗；坐好的有几个班
    public bool Busy(Unit veh) { foreach (var l in _lifts) if (l.V.U == veh && l.St != 1) return true; return false; }
    public bool Loading(Unit veh) { foreach (var l in _lifts) if (l.V.U == veh && l.St == 0) return true; return false; }
    // 不上了：已经进去的下来
    void Quit(Lift l) { bool any = false; for (int i = l.U.O; i < l.U.O + l.U.N0; i++) if (Aboard(i)) any = true; if (any) Off(l, null); else l.St = 3; }
    bool Aboard(int i) => B.M.Alive[i] == 1 && B.M.Mnt[i] == Mount.Riding;

    // 坐在车里的、正在上车的班接到命令：先下来，再去办。Battle.Cmd 会先问这里
    public bool? Ride(Unit u, in Order o)
    {
        if (o.T == Ord.Load) { int k = o.V > 0 || o.Target < 0 ? o.V : o.Target; if (k < 0 || k >= B.Units.Count || B.Units[k].Veh == null && B.Units[k].Air?.Ty is not { D.Hel: true }) return null; return Seat(u, B.Units[k]); } var l = Of(u); if (l == null) return null;
        if (l.St == 0) { if (o.T is Ord.Stance or Ord.Floor) return null; Quit(l); if (l.St == 3) return o.T is Ord.Unload ? true : null; if (o.T is not (Ord.Halt or Ord.Unload or Ord.Hold)) { l.Has = true; l.Next = o; } return true; }
        if (o.T is Ord.Stance or Ord.Floor or Ord.Form) return false; if (l.St == 1) { l.V.Wait(); if (l.V.A != null && !l.V.P.Gear) { Aircraft.Of(B).SetDown(l.V.U); } } Off(l, o.T is Ord.Halt or Ord.Unload or Ord.Hold ? null : o); return true;
    }

    // ---------- 每刻 ----------
    void Cargo()
    {
        for (int k = 0; k < _lifts.Count; k++)
        {
            var l = _lifts[k]; var u = l.U; var v = l.V; v.Sync(); if (l.St == 3 || u.N < 1 || u.State == UState.Gone) { Clear(l); _lifts.RemoveAt(k--); continue; } if (v.Dead) { if (l.St != 0) { Spill(v, .1f); k = -1; continue; } Clear(l); _lifts.RemoveAt(k--); continue; }
            if (l.St == 0) Board(l); else if (l.St == 1) Sit(l); else if (Out(l)) { Clear(l); _lifts.RemoveAt(k--); }
        }
    }
    void Clear(Lift l) { l.U.RideIn = -1; l.V.U.Riders?.Remove(l.U.Id); }
    // 门口在哪：离得近的那个
    Vector3 Door(Ferry v, int k, out float dir) { var d = v.Doors[k]; var p = v.World(new(d.x, 0, d.z)); dir = v.Dir + d.dir; return p; }

    void Board(Lift l)
    {
        var u = l.U; var v = l.V; var M = B.M; float t = B.T, s = MathF.Sin(v.Dir), c = MathF.Cos(v.Dir); int nd = v.Doors.Length, left = 0, inn = 0; bool near = false; if (u.State != UState.Ok) { Quit(l); return; } Span<int> q = stackalloc int[2];
        // 离得远的让步兵自己跑过来，六秒没到再催一次
        float dd = M0.Hyp(u.X - v.X, u.Z - v.Z); bool up = v.A != null && !v.P.Gear; if (dd > 14 && t - l.GoT > 6 && !up) { l.GoT = t; var g = Door(v, 0, out _); u.Brain.Cmd(Order.Move(g.X, g.Z, true)); u.Order.T = Ord.Load; u.Order.V = u.Order.Target = v.U.Id; }
        for (int i = u.O; i < u.O + u.N0; i++)
        {
            if (M.Alive[i] != 1) continue; if (M.Mnt[i] == Mount.Riding) { inn++; Carry(i, v); M.Stun[i] = MathF.Max(M.Stun[i], t + .06f); continue; } left++; float x = M.Px[i], z = M.Pz[i], dx = x - v.X, dz = z - v.Z, lx = c * dx - s * dz, lz = s * dx + c * dz; int k = nd < 2 ? 0 : lx > 0 ? 0 : 1; var e = Door(v, k, out float ed); float ex = e.X - x, ez = e.Z - z, d = M0.Hyp(ex, ez); if (up && d < 20) { M.SetPose(i, Pose.Crouch, t); Still(i, MathF.Atan2(ex, ez), x, z); continue; } if (d > v.Reach || M.In[i] >= 0 || !v.Ready || M.Stun[i] > t) continue; near = true;
            int rank = 0; for (int j = u.O; j < u.O + u.N0; j++) if (j != i && M.Alive[j] == 1 && M.Mnt[j] != Mount.Riding) { float qx = M.Px[j] - e.X, qz = M.Pz[j] - e.Z, w = qx * qx + qz * qz; if (w < d * d - .01f || w < d * d + .01f && j < i) rank++; }
            M.SetPose(i, Pose.Stand, t); if (d < .85f) { if (rank == 0 && t >= v.DoorT[k]) { v.DoorT[k] = t + v.Gap * (.8f + .4f * B.Rng(i, Use.Crew).F()); Enter(i, u, v); left--; inn++; continue; } Still(i, ed + C.PI, x, z); continue; } if (rank > 0 && d < .8f + rank * .72f) { Still(i, MathF.Atan2(ex, ez), x, z); continue; }
            // 尾门在后头，人在车头、车边的：先绕出去再过来
            float tx = e.X, tz = e.Z; if (nd < 2 && lz > -v.Hl - .3f && MathF.Abs(lx) < v.Hw + 1.4f) { float sd = lx > 0 ? 1 : -1, ox = sd * (v.Hw + 1.1f), oz = MathF.Abs(lx) > v.Hw + .5f ? -v.Hl - .8f : lz; tx = v.X + c * ox + s * oz; tz = v.Z - s * ox + c * oz; }
            float hx = tx - x, hz = tz - z, h = MathF.Max(.01f, M0.Hyp(hx, hz)), st = MathF.Min(2.9f * C.DT, h); M.X[i] = x + hx / h * st; M.Z[i] = z + hz / h * st; M.V[i] = st / C.DT; M.Dir[i] = M0.To(M.Pdir[i], MathF.Atan2(hx, hz), 8 * C.DT); M.Set(i, Do.Run, t);
        }
        if (near || inn > 0) v.Hold(t + .4f); if (left == 0 && inn > 0) { l.St = 1; u.RideIn = v.U.Id; u.Charge = false; u.Tgt = null; u.Order = Order.Of(Ord.Load); u.Order.V = v.U.Id; B.Say(new Ev { T = EvT.Door, P = v.Pos, A = v.U.Id, B = 0, Fac = u.Fac }); B.Say(new Ev { T = EvT.Msg, S = $"{u.Name} 坐进了 {v.U.Name}", A = u.Id, Fac = u.Fac, P = v.Pos }); return; }
        // 拖得太久：门口的硬塞进去，远处的不等了，整个班下来
        if (t - l.T0 > 75) { bool far = false; for (int i = u.O; i < u.O + u.N0; i++) if (M.Alive[i] == 1 && M.Mnt[i] != Mount.Riding && M0.Hyp(M.X[i] - v.X, M.Z[i] - v.Z) > 12) far = true; if (far) Quit(l); else for (int i = u.O; i < u.O + u.N0; i++) if (M.Alive[i] == 1 && M.Mnt[i] != Mount.Riding) Enter(i, u, v); }
    }
    void Still(int i, float dir, float x, float z) { var M = B.M; M.X[i] = x; M.Z[i] = z; M.V[i] = 0; M.Dir[i] = M0.To(M.Pdir[i], dir, 5 * C.DT); M.Set(i, Do.Ready, B.T); }
    void Enter(int i, Unit u, Ferry v) { var M = B.M; M.Mnt[i] = Mount.Riding; M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; M.Foe[i] = M.Aim[i] = -1; M.WalkT[i] = -1; M.Up[i] = 0; M.Set(i, Do.Off, B.T); Carry(i, v); v.U.Riders ??= []; if (!v.U.Riders.Contains(u.Id)) v.U.Riders.Add(u.Id); }
    void Carry(int i, Ferry v) { var M = B.M; M.X[i] = v.X; M.Y[i] = v.Y + .8f; M.Z[i] = v.Z; M.Dir[i] = v.Dir; M.V[i] = 0; M.Vx[i] = M.Vz[i] = 0; }

    // 坐着：跟着车走，喘口气，压制消得快，士气慢慢回来
    void Sit(Lift l)
    {
        var u = l.U; var v = l.V; for (int i = u.O; i < u.O + u.N0; i++) if (M_(i)) Carry(i, v); u.X = v.X; u.Z = v.Z; u.Dir = v.Dir; u.Speed = v.U.Speed; u.Still = 0; u.Sup = MathF.Max(0, u.Sup - 5 * C.DT); u.Shock = MathF.Max(0, u.Shock - 5 * C.DT); u.Low = u.Pinned = u.CanFire = false; u.Engaged = 0; u.Tgt = null; u.Recent *= .992f; float cap = u.K.Mor * (1 - .45f * (1 - (float)u.N / u.N0)); if (u.Morale < cap) u.Morale = MathF.Min(cap, u.Morale + .6f * C.DT); if (u.Guns != null) foreach (var g in u.Guns) { g.X = v.X; g.Z = v.Z; g.Y = v.Y; g.Dir = v.Dir; g.Set = false; }
    }
    bool M_(int i) => B.M.Alive[i] == 1;

    // 车停稳了，一个一个往下跳。返回 true 表示下完了
    bool Out(Lift l)
    {
        var u = l.U; var v = l.V; var M = B.M; float t = B.T; v.Hold(t + .4f); int n = 0; if (v.Ready)
        {
            if (l.GoT < 0)
            {
                l.GoT = t; u.RideIn = -1; var g = Door(v, 0, out float a); u.X = g.X; u.Z = g.Z; u.Dir = v.Dir; if (u.Guns != null) foreach (var p in u.Guns) { p.X = p.Px = g.X; p.Z = p.Pz = g.Z; p.Y = p.Py = B.L.Y(g.X, g.Z); }
                B.Say(new Ev { T = EvT.Door, P = v.Pos, A = v.U.Id, B = 1, Fac = u.Fac }); if (u.State == UState.Ok && !(l.Has && u.Brain.Cmd(l.Next))) Spread(u, g.X + MathF.Sin(a) * 8.4f, g.Z + MathF.Cos(a) * 8.4f, v, v.A != null ? 14 : 5.4f);
            }
            for (int k = 0; k < v.Doors.Length; k++) { if (t < v.DoorT[k]) continue; int i = -1; for (int j = u.O; j < u.O + u.N0; j++) if (Aboard(j)) { i = j; break; } if (i < 0) break; v.DoorT[k] = t + v.Gap * (.8f + .4f * B.Rng(i, Use.Crew).F()); var e = Door(v, k, out float d); float o = (B.Rng(i, Use.Crew, 1).F() - .5f) * .5f; Exit(i, e.X + MathF.Cos(d) * o, e.Z - MathF.Sin(d) * o, d); }
        }
        for (int i = u.O; i < u.O + u.N0; i++) if (Aboard(i)) { n++; Carry(i, v); if (u.RideIn < 0) M.Stun[i] = MathF.Max(M.Stun[i], t + .06f); } if (n == 0) B.Say(new Ev { T = EvT.Msg, S = u.Name + " 全部下来了", A = u.Id, Fac = u.Fac, P = v.Pos }); return n == 0;
    }
    void Exit(int i, float x, float z, float dir) { var M = B.M; M.Mnt[i] = Mount.Foot; M.X[i] = M.Px[i] = x; M.Z[i] = M.Pz[i] = z; M.Y[i] = M.Py[i] = B.L.Y(x, z); M.Dir[i] = M.Pdir[i] = dir; M.V[i] = 0; M.Stun[i] = -1; M.Fl[i] = 0; M.Set(i, Do.Run, B.T); M.SetPose(i, Pose.Stand, B.T); }
    // 没说去哪：往敌人那边就近散开，离车尾远一点
    void Spread(Unit u, float x, float z, Ferry v, float k) { float a = v.Dir; foreach (var c in v.U.Near) if (c.E.Cls != Cls.Air) { a = MathF.Atan2(c.E.X - v.X, c.E.Z - v.Z); break; } x += MathF.Sin(a) * k; z += MathF.Cos(a) * k; B.Nav.Snap(NavC.Foot, ref x, ref z); var o = Order.Move(x, z, true); o.HasDir = true; o.Dir = a; u.Brain.Cmd(o); }

    // ---------- 出事 ----------
    int Pick(Unit v, ref Rand r) { int n = 0, k; if (v.Riders == null) return -1; foreach (int e in v.Riders) for (int i = B.Units[e].O; i < B.Units[e].O + B.Units[e].N0; i++) if (Aboard(i)) n++; if (n == 0) return -1; k = r.I(n); foreach (int e in v.Riders) for (int i = B.Units[e].O; i < B.Units[e].O + B.Units[e].N0; i++) if (Aboard(i) && k-- == 0) return i; return -1; }
    // 子弹、破片打进车厢：p 是要命的机会
    void Rider(VehRec v, float p, ref Rand r) => Rider(v.U, p, _bc, _bm, _bu, _bf, _bx, _bz, ref r);
    public void Rider(Unit v, float p, Cause c, int man, int un, byte fac, float x, float z, ref Rand r) { int i = Pick(v, ref r); if (i >= 0 && r.P(p)) B.Hurt(i, Outcome.Dead, c, man, un, fac, x, z); }
    // 炮弹打穿车厢：破甲弹打穿一次平均伤一两个人（M113 在越南的统计是每次不到一人）
    void Riders(VehRec v, float ca, bool jet, ref Rand r) { if (v.U.Riders is not { Count: > 0 } || r.P(.22f)) return; float m = jet ? ca / 85 : ca >= 37 ? 1.9f : ca >= 20 ? .9f : .45f; for (; m > 0; m--) if (r.P(m)) Rider(v, 1, ref r); }
    // 车毁了，或者喊了一声全体下车：p 是死在里头的比例，活着的围着车爬出来
    void Spill(VehRec v, float p) { if (_lifts.Count > 0) Spill(Car(v.U), p); }
    // 直升机摔下来：dead 是死在里头的比例
    public void Wreckage(Unit v, float dead, Cause c, int man, int un, byte fac) { _bc = c; _bm = man; _bu = un; _bf = fac; if (_lifts.Count == 0 || Car(v) is not { } f) return; _bx = f.X; _bz = f.Z; Spill(f, dead); }
    void Spill(Ferry v, float p)
    {
        for (int q = _lifts.Count - 1; q >= 0; q--)
        {
            var l = _lifts[q]; if (l.V != v) continue; var u = l.U; int k = 0; bool any = false; var r = B.Rng(u.Id, Use.Crew, 3); u.RideIn = -1; for (int i = u.O; i < u.O + u.N0; i++) { if (!Aboard(i)) continue; any = true; if (p > 0 && r.P(p)) { B.Hurt(i, Outcome.Dead, _bc, _bm, _bu, _bf, _bx, _bz); continue; } float s = k % 2 == 1 ? 1 : -1, w = v.Hw + .5f + .5f * (k % 3), f = MathF.Min(v.Hl, -1.6f + k * .55f); k++; var e = v.World(new(s * w, 0, f)); Exit(i, e.X, e.Z, v.Dir + s * C.PI / 2); }
            Clear(l); _lifts.RemoveAt(q); if (!any || u.N < 1 || u.State != UState.Ok) continue; u.X = v.X; u.Z = v.Z; if (p > 0) { u.Sup = MathF.Min(100, u.Sup + 34); u.Dm(Why.Cas, 9); B.Say(new Ev { T = EvT.Msg, S = $"{u.Name} 从残骸里爬了出来，还剩 {u.N} 人", A = u.Id, Fac = u.Fac, P = v.Pos }); } Spread(u, v.X, v.Z, v, -9);
        }
    }

    // 每秒一次：车动不了、着了火、被打穿了，坐着的人自己往下跳；电脑指挥的车看见敌人近了就先放人
    void Auto(VehBrain b)
    {
        var v = b.R; var u = b.U; if (u.Riders is not { Count: > 0 } || v.HoldT > B.T) return; float t = B.T; if (v.FirT >= 0) { Drop(u, true); return; } bool hot = v.Immobile || v.StuckT > 5 || v.Pen >= .3f && t - v.HitT < 3; if (!hot && !B.Fac[u.Fac].Human) { hot = t - v.HitT < 3; foreach (var c in u.Near) { if (c.D > 420) break; if (c.L && c.E.Cls != Cls.Air && c.D < (c.E.Veh != null || c.E.Guns != null ? 420 : 250)) { hot = true; break; } } }
        if (!hot) return; b.Wait(); Drop(u, false);
    }
}
