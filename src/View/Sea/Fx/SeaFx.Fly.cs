using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 飞着、跑着、浮着的：炮弹、弩箭、炸弹、鱼雷和航迹、导弹的火和烟、深弹、水雷、潜望镜、冒烟的飞机。位置都是模拟里的，这里只插值，不另算弹道
public sealed partial class SeaFx
{
    enum Kind0 : byte { None, Ball, Trace, Grape, Pot, Dart }
    struct Look0 { public Kind0 K; public Bd B; public float S, W; public bool Tr, Spin; public Vector3 C; } readonly Dictionary<int, Look0> _lk = [];
    struct Over0 { public Vector3 P, V; public float T, Sp; public short Ammo; public int Id, N; } readonly List<Over0> _over = [];                                     // 上一步还在、这一步没了的弹：接着飞到它的水柱、弹着出现为止
    struct Fall0 { public Vector3 P, V, Ax; public float T, S; public Bd K; public bool Flare; } readonly List<Fall0> _fall = [];                               // 掉下来的助推器、碎块，飘着的红外干扰弹
    readonly HashSet<int> _lit = [], _wet = []; readonly Dictionary<int, Vector2> _wk = [];                                                        // 助推器脱落过的导弹、入过水的深弹；鱼雷上一段航迹铺到哪

    Look0 Of(int ammo)
    {
        ref var l = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_lk, ammo, out bool had); if (had) return l; var a = Am(ammo); if (a == null) return l; float d = MathF.Max(a.DRef, .006f); string k = a.Look ?? ""; l = new Look0 { K = Kind0.Ball, B = Bd.Shell, S = d, C = d > .034f ? Gold : Red, Tr = a.Tracer || k == "tracer" };
        if (k == "grape") l.K = Kind0.Grape; else if (k == "pot") { l.K = Kind0.Pot; l.B = Bd.Pot; l.S = MathF.Max(.2f, d); l.Spin = true; } else if (k == "jet") l.K = Kind0.None; else if (k == "chain") { l.B = Bd.Chain; l.Spin = true; } else if (k == "bar") { l.B = Bd.Bar; l.Spin = true; } else if (k == "stone") l.B = Bd.Stone; else if (k == "bomb") { l.B = Bd.Bomb; l.S = Cl(MathF.Cbrt(a.M / 225) * 1.65f, .5f, 4.6f); }
        else if (a.Sticks || k is "javelin" or "bolt") { l.K = Kind0.Dart; l.B = a.M > .3f ? Bd.Bolt : Bd.Arrow; l.S = a.M > .3f ? Cl(MathF.Cbrt(a.M / 1.2f), .7f, 1.6f) : 1; } else if (a.Shape == DragShape.Sphere) l.B = a.M / (d * d * d * .5236f) < 4500 ? Bd.Stone : Bd.Ball; else if (d < .034f || l.Tr && d < .06f) l.K = Kind0.Trace; return l;
    }

    [MethodImpl(Warm.FAST)]
    void Fly()
    {
        foreach (var b in _bd) b.N = 0; bool step = S.B.Tick != _tick; if (step) Changed(); Shots(); Loose1(); Torps(); Rockets(); Birds(); Deeps(); Scopes(); Falls(); foreach (var b in _bd) b.Flush();
    }
    // 换到新的一步：对一遍前后两份快照，这一步里没了的、入了水的各有交代
    [MethodImpl(Warm.FAST)]
    void Changed()
    {
        _over.Clear(); var A = S.A.Shots; var B = S.B.Shots; if (S.B.T - S.A.T < 1) for (int i = 0, j = 0; i < A.N; i++) { ref var a = ref A[i]; while (j < B.N && B[j].Id < a.Id) j++; if (j < B.N && B[j].Id == a.Id || a.Wait > 0 || a.Wet || a.Arm is Weap.Arrow or Weap.Small && a.N > 1) continue; if (_over.Count < 600) _over.Add(new Over0 { P = G(a.P), V = G(a.V), T = S.A.T, Ammo = a.Ammo, Id = a.Id, N = a.N, Sp = a.Spread * a.T * G(a.V).Length() }); }
        for (int i = 0, j = 0; i < S.A.Planes.N; i++) { ref var a = ref S.A.Planes[i]; while (j < S.B.Planes.N && S.B.Planes[j].Id < a.Id) j++; if (j < S.B.Planes.N && S.B.Planes[j].Id == a.Id || a.S != PlaneS.Fall || !See(a.Seen, a.Fac)) continue; var p = G(a.P); if (p.Y > 40 || Over(p)) continue; p.Y = 0; Splash1(p, S.Db.Planes[a.Def].Mass, true); }
        for (int i = 0; i < S.B.Charges.N; i++) { ref var c = ref S.B.Charges[i]; if (!c.Wet || !_wet.Add(c.Id) || c.T > 40) continue; var p = G(c.P); if (S.Show(new Ev { T = EvT.Splash, P = c.P, A = -1 })) Column(new Vector3(p.X, S.WaterY(p.X, p.Z), p.Z), S.Db.Charges[c.Def].Contact ? 2.2f : 4.2f, 0, 0, Eye(p), _t, 1.3f); } if (_wet.Count > 4000) _wet.Clear();
        if (_wk.Count > 0) { _cut.Clear(); foreach (int id in _wk.Keys) if (S.B.Torps.Find(id) < 0) _cut.Add(id); foreach (int id in _cut) _wk.Remove(id); } if (_lit.Count > 2000) _lit.Clear();
    }
    readonly List<int> _cut = [];
    bool See(byte seen, byte fac) => S.SeeAll || S.Mate(fac) || (seen >> S.TeamOf(S.Me) & 1) != 0;
    void Splash1(Vector3 p, float kg, bool fire) { float H = Cl(5 * MathF.Pow(kg / 1000, .3f), 4, 22), D = Eye(p); p.Y = S.WaterY(p.X, p.Z); Column(p, H, .15f, 0, D, _t, 1.8f); Foam.Add(Foam.Patch, p.X, p.Z, R(), 5, 16, 5, 13, 30, .8f, _t); if (!fire || D > 12000) return; for (int i = 0; i < Few(6); i++) Smoke.Add(p + new Vector3(C() * 6, 1, C() * 6), new Vector3(C() * 3, 3 + 3 * R(), C() * 3), 12 + 10 * R(), 1.5f, 7 + 4 * R(), Smog.Black, .6f, _t + 5 * R()); for (int i = 0; i < Few(12); i++) Smoke.Add(p + new Vector3(C() * 9, .3f, C() * 9), new Vector3(C(), 2, C()), 1.2f + 1.5f * R(), .8f, 2.4f, Smog.Flame, .9f, _t + 6 * R()); }

    [MethodImpl(Warm.FAST)]
    void Shots()
    {
        var A = S.A.Shots; var B = S.B.Shots; int j = 0; for (int i = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; while (j < A.N && A[j].Id < b.Id) j++; if (b.Wait > 0 || b.Wet || b.Arm is Weap.Arrow or Weap.Small && b.N > 1) continue; Vector3 p; bool had = j < A.N && A[j].Id == b.Id && A[j].Wait <= 0; if (had) p = G(A[j].P).Lerp(G(b.P), S.Al); else { float t0 = S.B.T - b.T, u = b.T > 1e-4f ? (_bt - t0) / b.T : 1; if (u < 0) continue; p = G(b.P0).Lerp(G(b.P), MathF.Min(1, u)); }
            Draw1(p, G(b.V), b.Ammo, b.Id, b.N, b.Spread * p.DistanceTo(G(b.P0)), b.T - (S.B.T - _bt), b.Arm == Weap.Aa || b.Fac != 255);
        }
        for (int i = _over.Count - 1; i >= 0; i--) { var o = _over[i]; float t = _bt - o.T; var p = o.P + o.V * t; if (t > .25f || p.Y < -1) { _over.RemoveAt(i); continue; } Draw1(p, o.V, o.Ammo, o.Id, o.N, o.Sp, 9, true); }
        foreach (var e in S.Events) if (e.T is EvT.Splash or EvT.ShipHole or EvT.HullHit or EvT.Impact or EvT.Airburst or EvT.Boom) { var p = S.Where(e); int best = -1; float bd = 45; for (int i = 0; i < _over.Count; i++) { float d = _over[i].P.DistanceTo(p); if (d < bd + _over[i].V.Length() * .1f && d < bd * 4) { best = i; bd = d; } } if (best >= 0) _over.RemoveAt(best); }
    }
    void Draw1(Vector3 p, Vector3 v, int ammo, int id, int n, float spread, float age, bool show)
    {
        var l = Of(ammo); if (l.K == Kind0.None || !show) return; float D = Eye(p); if (D > (l.S > .2f ? 9000 : 5000) && !l.Tr || !S.Sees(p, 25)) return; float V = v.Length(); var d = V > .1f ? v / V : Vector3.Forward;
        if (n > 1 || l.K == Kind0.Grape) { if (D > 1200) return; var s = d.Cross(Vector3.Up).Normalized(); var u = s.Cross(d); for (int k = 0, m = Math.Min(Math.Max(3, n), D < 400 ? 14 : 6); k < m; k++) { uint h = (uint)(id * 31 + k * 977); float a = H1(h) * 6.283f, r = MathF.Sqrt(H1(h + 5)) * 1.6f * spread; Put(Bd.Ball, p + (s * MathF.Cos(a) + u * MathF.Sin(a)) * r + d * (H1(h + 9) - .5f) * V * .02f, d, MathF.Max(.03f, l.S)); } return; }
        if (l.K == Kind0.Trace) { if (l.Tr || (id & 3) == 0) Lamps.Streak(p, -d * Cl(V * .018f, 2, 14) * Cl(age * 30, .1f, 1), Cl(l.S * 3.2f, .05f, .16f), 7, l.C); if (D > 900) return; } else if (l.Tr && D < 16000) Lamps.Streak(p, -d * Cl(V * .012f, 2, 9), Cl(l.S * 1.5f, .08f, .4f), 5, l.C);
        Put(l.B, p, d, l.S, l.Spin ? age * 14 : id * 2.4f, l.K == Kind0.Dart ? -.0004f : -.00065f, 0); if (l.K == Kind0.Pot) { Trails.To(id, p, _t, .22f, 1.6f, .5f, .6f, 1.5f); Lamps.Dot(p, .35f, 5, new Vector3(1, .6f, .22f)); if (R() < S.Dt * 24) Smoke.Add(p, v * .25f, .5f, .12f, .4f, Smog.Flame, .9f, _t); }
    }
    // 箭和弩矢：照事件里的方向放出去，画的是一阵箭雨
    [MethodImpl(Warm.FAST)]
    void Loose1()
    {
        for (int i = 0; i < _sf.Length; i++)
        {
            ref var f = ref _sf[i]; if (f.Life <= 0) continue; float t = _bt - f.T; if (t < 0) continue; if (t > f.Life) { f.Life = 0; continue; } const float k = .10f; float e = (1 - MathF.Exp(-k * t)) / k; var p = f.P + f.V * e + new Vector3(0, -4.9f * t * t, 0); if (p.Y < .2f) { if (R() < .4f && Eye(p) < 400) Drop(p, .5f, .10f); f.Life = 0; continue; }
            if (t > .35f && (i + _look) % 3 == 0 && Over(p) && p.Y < 6) { f.Life = 0; continue; } if (Eye(p) > 700 || !S.Sees(p, 1)) continue; Put(Bd.Arrow, p, (f.V * MathF.Exp(-k * t) - new Vector3(0, 9.8f * t, 0)).Normalized(), 1.15f, i, .04f);
        }
    }

    // ---- 鱼雷 ---- 热动力的后头一道气泡：气泡从几米深冒上来要几秒，所以白线总落在鱼雷后头一截
    [MethodImpl(Warm.FAST)]
    void Torps()
    {
        var A = S.A.Torps; var B = S.B.Torps; for (int i = 0, j = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; while (j < A.N && A[j].Id < b.Id) j++; if (!See(b.Seen, b.Fac)) continue; var p = j < A.N && A[j].Id == b.Id ? G(A[j].P).Lerp(G(b.P), S.Al) : G(b.P) - G(b.V) * (S.B.T - _bt); var d = Heading(b.Dir); float D = Eye(p); if (D > 14000) continue; var T = S.Db.Torps[b.Def]; float len = MathF.Max(3.5f, T.Dia * .001f * 13); if (T.Dia < 10) len = MathF.Max(3.5f, T.Dia * 13);
            if (D < 900 && p.Y > -14) { if (p.Y < -.5f || b.T > .8f) p.Y = MathF.Max(p.Y, S.WaterY(p.X, p.Z) - MathF.Max(1, b.Depth)); Put(Bd.Torp, p, p.Y > 1 ? (d + new Vector3(0, -.4f, 0)).Normalized() : d, len, _bt * 2, 0); } if (!b.Wake || b.Depth > 9 || b.T < 1.2f) continue; float lag = Cl(b.Depth / 1.1f, 1.5f, 6) * b.Speed, step = D < 2500 ? 14 : 30; var h = new Vector2(p.X - d.X * lag, p.Z - d.Z * lag); if (b.Run < lag + step) continue;
            // 一截接一截往前铺，每一截从这头长到那头正好用气泡走过去的时间：白线是连着长出来的，不是一格一格跳
            bool cut = !_wk.TryGetValue(b.Id, out var w); if (cut || (h - w).LengthSquared() > 400 * 400) w = h; var u = new Vector2(d.X, d.Z); float sec = step / MathF.Max(8, b.Speed);
            for (int q = 0; q < 14 && (h - w).Dot(u) is var over && over >= 0; q++) { var o = (h + u * step - w).Normalized() * step; Foam.Add(Foam.Track, w.X + o.X * .5f, w.Y + o.Y * .5f, MathF.Atan2(o.X, o.Y), step * .505f, step * .505f, .45f, 2.1f, 34, .8f, _bt - over / MathF.Max(8, b.Speed), true, 0, sec, cut); w += o; cut = false; } _wk[b.Id] = w;
        }
    }
    static Vector3 Heading(float a) => new(MathF.Sin(a), 0, MathF.Cos(a));

    // ---- 深弹、水雷 ----
    [MethodImpl(Warm.FAST)]
    void Deeps()
    {
        var A = S.A.Charges; var B = S.B.Charges; for (int i = 0, j = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; while (j < A.N && A[j].Id < b.Id) j++; if (b.Wet || (uint)b.Def >= (uint)S.Db.Charges.Length) continue; var p = j < A.N && A[j].Id == b.Id ? G(A[j].P).Lerp(G(b.P), S.Al) : G(b.P) - G(b.V) * (S.B.T - _bt); float D = Eye(p); if (D > 5000 || !S.Show(new Ev { T = EvT.Splash, P = b.P, A = -1 })) continue; var c = S.Db.Charges[b.Def]; var v = G(b.V); var d = v.LengthSquared() > 1 ? v.Normalized() : Vector3.Down;
            if (c.Range > 700) { Put(Bd.Rocket, p, d, 2.0f, b.T * 5); float burn = c.Torp != null ? 9 : 1.1f; if (b.T < burn) { Trails.To(b.Id | 1 << 28, p, _t, .55f, 4.5f, .62f, .08f, 1.3f); Lamps.Dot(p - d * 1.2f, .8f, 14, new Vector3(1, .72f, .38f)); } } else if (c.Contact) Put(Bd.Hedge, p, d, 1.1f); else Put(Bd.Drum, p, Heading(b.Id * 1.7f), .95f, b.T * 4);
        }
        var M = S.B.Mines; for (int i = 0; i < M.N; i++) { ref var m = ref M[i]; if (!See(m.Seen, m.Fac)) continue; var p = G(m.P); if (Eye(p) > 500 || !S.Sees(p, 2)) continue; Put(Bd.Mine, p, Vector3.Forward, 1.0f, 0, 0); }
    }

    // ---- 潜望镜、通气管 ---- 艇身在水下，只露一根管子，走快了划出一道白羽
    [MethodImpl(Warm.FAST)]
    void Scopes()
    {
        for (int id = 0; id < _k.Length; id++)
        {
            ref var b = ref S.B.S[id]; if (!S.Ships[id].T.Sub || b.Depth < 4 || b.Depth > 14 || !S.Seen[id] || b.S is not (SState.Ok or SState.Struck)) continue; var H = S.Ships[id].H; var t = S.At[id]; float dir = t.Basis.GetEuler().Y, v = S.Vel[id].Length(); var f = Heading(dir); var c = t.Origin + f * (H.Bridge.Z + .6f); float D = Eye(c); if (D > 5000) continue; bool snort = S.B.Unders[id].Snort; for (int k = 0; k < (snort ? 2 : 1); k++)
            {
                var p = c - f * k * 2.2f; float y = S.WaterY(p.X, p.Z), s = k == 0 ? 1.5f : 1.1f; Put(Bd.Scope, new Vector3(p.X, y - .35f, p.Z), new Vector3(0, 1, .0001f), s + .35f, k == 0 ? dir + .6f * MathF.Sin(_bt * .4f) : dir, k == 0 ? -.0008f : -.001f); if (v < 1 || D > 3000 || _bt < _k[id].BoilAt) continue; Foam.Add(Foam.Patch, p.X - f.X, p.Z - f.Z, dir, .5f, 2.4f + .3f * v, .25f, .9f, 5 + v, .75f, _bt, true); if (D < 700) for (int q = 0; q < 2; q++) Smoke.Add(new Vector3(p.X, y + .1f, p.Z) + f * .1f, new Vector3(C() * 1.4f, .8f + .25f * v * R(), C() * 1.4f) + S.Vel[id] * .7f, .4f + .3f * R(), .06f, .22f, Smog.Water, .6f, _t);
            }
            if (_bt >= _k[id].BoilAt) _k[id].BoilAt = _bt + 1.6f / MathF.Max(1, v);
        }
    }

    // ---- 导弹 ----
    void MslGo(in Ev e, Vector3 P)
    {
        if ((uint)e.C >= (uint)S.Db.Msls.Length) return; var m = S.Db.Msls[e.C]; int id = Ship(e.A); float D = Eye(P), k = Cl(MathF.Pow(MathF.Max(40, m.Mass) / 700, .34f), .4f, 1.9f); if (D > 26000) return; var d = G(e.V); d = d.LengthSquared() > .1f ? d.Normalized() : Vector3.Up; if (id < 0) { for (int i = 0; i < 2; i++) Smoke.Add(P - d * 3, -d * 9, 3, .5f, 2.4f, Smog.White, .4f, _t); return; } var v0 = Lead(id);
        // 点火：火从后头喷出来，顺着甲板往两边滚，船的那一截全裹在白烟里
        Glow(P - d * 2 * k, -d, MathF.Max(4.5f * k, D * .0018f), 26, _t, life: .22f); Lamp(720000 + id * 8 + (e.B & 7), P + new Vector3(0, 2, 0), 8, 110 * k, new Vector3(1, .74f, .44f), _t); Quake(P, .10f * k, 160); var back = new Vector3(-d.X, 0, -d.Z); back = back.LengthSquared() > .01f ? back.Normalized() : Vector3.Zero;
        for (int i = 0, n = D < 6000 ? Few(13 * k) : 4; i < n; i++) { float a = R() * 6.283f, u = (i + R()) / n; Smoke.Add(P - d * (1 + 4 * u) * k, (back * (3 + 17 * u) + new Vector3(MathF.Cos(a), .1f + .3f * R(), MathF.Sin(a)) * (2.5f + 5.5f * R())) * k + v0, 7 + 9 * R() * (1.2f - .5f * u), 1.0f * k, (7.5f + 5 * R() + 3 * u) * k * (D > 3000 ? 1.3f : 1), Smog.White, .50f - .14f * u, _t + .3f * R()); } for (int i = 0; i < Few(5); i++) Smoke.Add(P - d * k, -d * (14 + 16 * R()) + Rv(4), .35f + .25f * R(), .7f * k, 1.9f * k, Smog.Ball, 1, _t + .15f * R());
    }
    [MethodImpl(Warm.FAST)]
    void Rockets()
    {
        var A = S.A.Msls; var B = S.B.Msls; for (int i = 0, j = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; while (j < A.N && A[j].Id < b.Id) j++; if (!See(b.Seen, b.Fac)) continue; bool had = j < A.N && A[j].Id == b.Id; var v = G(b.V); var p = had ? G(A[j].P).Lerp(G(b.P), S.Al) : G(b.P) - v * (S.B.T - _bt); float D = Eye(p); if (D > 40000) continue; var m = S.Db.Msls[b.Def]; var d = v.LengthSquared() > 1 ? v.Normalized() : Heading(b.Dir); float len = Cl(m.Dia * (m.Sam ? 14 : 10.5f), 1.8f, 12), k = Cl(m.Dia / .4f, .35f, 1.9f); if (Bodies) Put(m.Sam ? Bd.Sam : Bd.Msl, p, d, len, 0, -.0006f);
            bool boost = m.Sam ? b.T < MathF.Max(1, MathF.Min(m.Burn, 9)) : b.Stage == 0 || b.T < 2.4f, rocket = m.Sam ? boost : boost || m.Burn < 60; var tail = p - d * len * .55f; if (!boost && !m.Sam && b.Ship >= 0 && _lit.Add(b.Id) && b.T < 20 && D < 6000) _fall.Add(new Fall0 { K = Bd.Boost, P = tail - d * 1.5f, V = v * .72f + Rv(6), Ax = Rv(2).Normalized(), T = _bt, S = len * .30f });
            // 助推段的烟又白又厚，巡航段只剩薄薄一条；液体火箭的带点褐
            if (boost) Trails.To(b.Id, tail, _t, (.55f + .5f * k), m.Sam ? 7 : 9, .80f, 0, 1.5f); else if (rocket) Trails.To(b.Id, tail, _t, .42f * k, 6.5f, .42f, .22f, 1.2f); else if (D < 5000) Trails.To(b.Id, tail, _t, .30f * k, 2.6f, .13f, .4f, 1.0f); if (!S.Sees(p, 20)) continue;
            if (boost) { Lamps.Dot(tail, MathF.Max(1.5f * k, D * .0011f), 20, new Vector3(1, .78f, .46f)); Lamps.Streak(tail, -d * (3.2f + 1.6f * R()) * k, .34f * k, 6, new Vector3(1, .62f, .24f)); if (D < 5000) Lamp(600000 + (b.Id & 0xffff), tail, 5, 70 * k, new Vector3(1, .74f, .44f), _t); } else if (rocket) { Lamps.Dot(tail, MathF.Max(.8f * k, D * .0007f), 11, new Vector3(1, .66f, .34f)); if (D < 3000) Lamps.Streak(tail, -d * (1.4f + R()) * k, .18f * k, 4, new Vector3(1, .55f, .2f)); } else if (D < 4000) Lamps.Dot(tail, .4f * k, 3, new Vector3(1, .5f, .25f));
            // 贴着浪飞的，身下的水被吹起一溜白
            if (!m.Sam && p.Y < 12 && D < 3500 && R() < S.Dt * 20) Smoke.Add(new Vector3(p.X, .4f, p.Z) - d * 8, new Vector3(C() * 3, 1, C() * 3) + d * 12, 1.4f + R(), .6f, 2.4f, Smog.Mist, .28f, _t);
        }
    }
    void MslHit(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); float D = Eye(P); if (D > 32000) return; if (id < 0) { Air(P, MathF.Max(4, e.F), null); Blaze1(P, .5f); return; } float kg = MathF.Max(10, e.F), k = Cl(MathF.Cbrt(kg) * .24f, .5f, 2.2f); var o = P - S.At[id].Origin; o.Y = 0; var x = S.At[id].Basis.X * MathF.Sign(o.Dot(S.At[id].Basis.X) + .001f); Burst(P, x, kg, Lead(id), D, false); Blaze(P + x * 2, k, Lead(id) + x * 4); Lamp(730000 + id, P + new Vector3(0, 5, 0), 12, 240 * k, new Vector3(1, .58f, .24f), _t);
        for (int i = 0, n = D < 9000 ? Few(12) : 5; i < n; i++) Smoke.Add(P + Rv(3 * k), new Vector3(C() * 5, 7 + 11 * R(), C() * 5) * k + Lead(id), 18 + 16 * R(), 2.2f * k, (8 + 6 * R()) * k, Smog.Black, .74f, _t + .4f + 3.5f * R());
        for (int i = 0; i < Few(7); i++) { var f = P + new Vector3(C(), 0, C()) * 120 * k; After(1.2f + 3 * R(), () => { if (Eye(f) < 4000 && !Over(f)) Drop(f, 2 + 2 * R(), .6f); }); }
    }
    void Blaze1(Vector3 p, float k) { float D = Eye(p); if (D > 20000) return; for (int i = 0, n = D < 5000 ? Few(6) : 3; i < n; i++) Smoke.Add(p, Rv(16 * k), .5f + .5f * R(), 1.2f * k, 3.6f * k * (D > 5000 ? 1.6f : 1), Smog.Ball, 1, _t); for (int i = 0, n = D < 5000 ? Few(5) : 2; i < n; i++) Smoke.Add(p, Rv(9 * k), 10 + 8 * R(), 1.4f * k, 5 * k * (D > 5000 ? 1.5f : 1), Smog.Black, .6f, _t + .05f); if (D < 3000) for (int i = 0, n = Few(9); i < n; i++) Smoke.Add(p, Rv(60), 3 + 3 * R(), .08f, .28f, Smog.Chip, 1, _t); }
    void MslDead(Vector3 P) { Glow(P, Vector3.Up, MathF.Max(3.4f, Eye(P) * .0014f), 26, _t); Blaze1(P, 1); for (int i = 0; i < 4; i++) { var f = P + new Vector3(C(), 0, C()) * 160; After(2 + 2 * R(), () => { if (Eye(f) < 4000 && !Over(f)) Drop(f, 2 + 2 * R(), .6f); }); } }

    // 干扰：几枚小火箭往两舷上方打，到地方炸开一团箔条；八十年代的船同时放几颗红外诱饵弹，亮着慢慢往下飘
    void Chaff(in Ev e)
    {
        int id = Ship(e.A); if (id < 0) return; var H = S.Ships[id].H; var p = S.At[id] * (G(H.Bridge) + new Vector3(0, 0, -4)); if (Eye(p) > 9000) return; var to = G(e.V); for (int i = 0; i < 4; i++) { var q = to + new Vector3(C() * 40, C() * 22, C() * 40); float T = 1.6f + .4f * R(); var v = (q - p) / T + new Vector3(0, 4.9f * T, 0); _fall.Add(new Fall0 { K = Bd.Rocket, P = p, V = v, Ax = Vector3.Up, T = _bt + .16f * i, S = -T }); Glow(p, v.Normalized(), 1.5f, 14, _t + .16f * i); Smoke.Add(p, v.Normalized() * 6 + Lead(id), 3 + R(), .4f, 2.4f, Smog.White, .45f, _t + .16f * i); }
        if (S.Ships[id].K.EraI >= 17) for (int i = 0; i < 3; i++) { var u = (to - p); u.Y = 0; u = u.Normalized(); _fall.Add(new Fall0 { Flare = true, P = p + u * (60 + 45 * i) + new Vector3(C() * 20, 45 + 12 * R(), C() * 20), V = new Vector3(0, -2.4f, 0) + _wind * .9f, T = _bt + 1.2f + .5f * i, S = 1, Ax = Vector3.Up }); }
    }
    [MethodImpl(Warm.FAST)]
    void Falls()
    {
        for (int i = _fall.Count - 1; i >= 0; i--)
        {
            var f = _fall[i]; float t = _bt - f.T; if (t < 0) continue; if (f.Flare)
            {
                var q = f.P + f.V * t; if (t > 24 || q.Y < 1) { _fall.RemoveAt(i); continue; } float a = Cl(t * 3, 0, 1) * Cl((24 - t) * .5f, 0, 1); Lamps.Dot(q, .75f, 24 * a, new Vector3(1, .86f, .70f)); Lamp(740000 + (i & 63), q, 6 * a, 130, new Vector3(1, .78f, .55f), _t); Trails.To(1 << 29 | (int)(f.T * 100), q, _t, .5f, 8, .55f * a, 0, 1.4f); continue;
            }
            var p = f.P + f.V * t + new Vector3(0, -4.9f * t * t, 0); var d = (f.V + new Vector3(0, -9.8f * t, 0)).Normalized(); if (f.S < 0)
            {
                if (t > -f.S) { Glow(p, Rv(1).Normalized(), 2.2f, 16, _t); for (int k = 0; k < Few(3); k++) Smoke.Add(p, Rv(9), 5 + 3 * R(), .8f, 4.5f, Smog.White, .30f, _t); _fall.RemoveAt(i); continue; } Trails.To(1 << 29 | (int)(f.T * 100), p, _t, .16f, 2.6f, .45f, 0, 1); Lamps.Dot(p, .4f, 8 * Cl(1 - t, 0, 1), new Vector3(1, .7f, .4f)); Put(Bd.Rocket, p, d, 1.2f); continue;
            }
            if (p.Y < 0 || t > 30) { _fall.RemoveAt(i); if (Eye(p) < 6000) Column(new Vector3(p.X, S.WaterY(p.X, p.Z), p.Z), 7, 0, 0, Eye(p), _t, 1.4f); continue; } Put(f.K, p, d.Rotated(f.Ax, t * 3.1f).Normalized(), f.S, t * 2);
        }
    }

    // ---- 飞机 ---- 机身由画船那一组画；这里管打伤了拖的烟、直升机吹起的水沫，正式的飞机没装上以前拿细模型顶着
    [MethodImpl(Warm.FAST)]
    void Birds()
    {
        var A = S.A.Planes; var B = S.B.Planes; for (int i = 0, j = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; while (j < A.N && A[j].Id < b.Id) j++; if (!See(b.Seen, b.Fac)) continue; bool had = j < A.N && A[j].Id == b.Id, deck = b.S is PlaneS.Deck or PlaneS.Taxi && b.Home >= 0; var D0 = S.Db.Planes[b.Def]; Transform3D t; if (deck) { var dp = had && A[j].S is PlaneS.Deck or PlaneS.Taxi ? G(A[j].DeckP).Lerp(G(b.DeckP), S.Al) : G(b.DeckP); if (!S.Seen[b.Home]) continue; t = S.At[b.Home] * new Transform3D(new Basis(Vector3.Up, b.DeckDir), dp + new Vector3(0, D0.Heli ? 1.6f : 1.5f, 0)); } else { var p0 = had ? G(A[j].P).Lerp(G(b.P), S.Al) : G(b.P) - G(b.V) * (S.B.T - _bt); float da = had ? M0.Wrap(b.Dir - A[j].Dir) * S.Al + A[j].Dir : b.Dir; t = new Transform3D(Basis.FromEuler(new Vector3(-b.Pitch, da, -b.Bank)), p0); }
            var p = t.Origin; float D = Eye(p); if (D > 24000) continue; float span = MathF.Max(8, D0.Span); if (Bodies && S.Sees(p, span)) { var f = t.Basis.Z; float roll = MathF.Atan2(t.Basis.X.Y, t.Basis.Y.Y); Put(D0.Heli ? Bd.Heli : D0.Jet ? Bd.Jet : Bd.Prop, p, f, span, roll, -.0002f); if (D0.Heli && b.S != PlaneS.Deck) Put(Bd.Rotor, p + t.Basis.Y * span * .14f, f, span, 0, 0); }
            if (b.S == PlaneS.Fall || b.Smoke && !deck) { bool fall = b.S == PlaneS.Fall; Trails.To(b.Id | 1 << 27, p - t.Basis.Z * span * .3f, _t, fall ? 1.1f : .6f, fall ? 12 : 7, fall ? .85f : .55f, .9f, 1.6f); if (fall && S.Sees(p, 20)) { Lamps.Dot(p - t.Basis.Z * 2, 2.2f, 13, new Vector3(1, .56f, .22f)); if (R() < S.Dt * 26 && D < 3000) Smoke.Add(p - t.Basis.Z * 2, G(b.V) * .4f, .5f + .4f * R(), .9f, 2.2f, Smog.Flame, 1, _t); } }
            if (D0.Heli && !deck && p.Y < 26 && D < 2500) for (float q0 = S.Dt * (10 + 70 * (1 - p.Y / 26)); q0 > 0; q0--) { if (R() > q0) break; float a = R() * 6.283f, r = span * (.30f + .35f * R()), k = 1 - p.Y / 32, x = MathF.Cos(a), z = MathF.Sin(a); var q = new Vector3(p.X + x * r, .25f, p.Z + z * r); Smoke.Add(q, new Vector3(x * (11 + 7 * R()), .5f + .9f * R(), z * (11 + 7 * R())), 1.1f + 1.1f * R(), .8f, 4.2f + 2.2f * R(), Smog.Mist, .15f * k, _t); if (R() < .10f) Foam.Add(Foam.Blast, q.X, q.Z, MathF.Atan2(x, z), 2, 7, 1.6f, 4.5f, 1.2f, .30f * k, _t); }
            if (S.B.Planes[i].S is PlaneS.Attack or PlaneS.Cruise && D0.Jet && b.V.LengthSquared() > 230 * 230 && D < 4000 && S.Sees(p, 10)) Lamps.Dot(p - t.Basis.Z * span * .74f, .55f, 5, new Vector3(1, .56f, .28f));
        }
    }
    void PlaneLost(in Ev e, Vector3 P) { Glow(P, Vector3.Up, MathF.Max(2.6f, Eye(P) * .0013f), 22, _t); Blaze1(P, .7f); }
    // 弹射：喷气机后头一股热气；蒸汽弹射器沿着轨道冒一溜白汽。水上飞机用火药弹射，一闪一团烟
    void CatShot(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (id < 0 || Eye(P) > 4000 || e.F < 1) return; var f = S.At[id].Basis.Z; bool steam = S.Ships[id].K.EraI >= 16; for (int i = 0; i < Few(steam ? 14 : 3); i++) { var p = P - f * (steam ? 75 * R() : 14) + new Vector3(C() * 2, -1.4f, C() * 2); Smoke.Add(p, new Vector3(C() * 2, 1.4f + R(), C() * 2) + Lead(id), 3.5f + 3 * R(), .4f, steam ? 2.6f : 4, Smog.White, .36f, _t + .5f * R()); } if (!steam) Glow(P - f * 14, -f, 2, 14, _t);
    }
}
