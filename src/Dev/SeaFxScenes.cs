using System;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 反潜和飞机的场面：替身船长不会用这些，画面又要看，所以直接往快照里摆。scene=asw（深弹、刺猬弹、水雷、潜望镜）、scene=plane（飞过、着火掉下来、直升机悬停）
public sealed partial class SeaFxView
{
    sealed class Thrown { public float T0, Set, Blow = -1; public Vector3 P, V; public int Def; public bool Contact, Done; }
    readonly List<Thrown> _th = [];
    int Dc(Func<ChargeDef, bool> f) { int i = Array.FindIndex(S.Db.Charges, x => f(x)); return Math.Max(0, i); }

    void Asw(int id)
    {
        var H = S.Ships[id].H; int drum = Dc(c => !c.Contact && c.Range < 200), hog = Dc(c => c.Contact); float w = S.Db.Charges[drum].W;
        for (int i = 0; i < 6; i++) { int k = i; At(i * 1.3f, () => { bool side = k % 3 == 1; for (int q = side ? -1 : 1; q <= 1; q += 2) { var p = side ? On(id, q * H.B * .4f, H.Fb + 1, -H.L * .3f) : On(id, 0, H.Fb, -H.L * .5f); var v = S.Vel[id] + (side ? S.At[id].Basis * new Vector3(q * 17, 15, 0) : S.At[id].Basis * new Vector3(0, 0, -2)); _th.Add(new Thrown { T0 = S.T, P = p, V = v, Def = drum, Set = 22 + 12 * (k % 2) }); Put(EvT.ChargeGo, p, v, id, k, drum, side ? 1 : 0); } }); }
        for (int i = 0; i < 24; i++) { int k = i; At(3 + i * .09f, () => { var p = On(id, (k % 6 - 2.5f) * .5f, H.Fb + 1, H.L * .33f); float a = k * MathF.Tau / 24; var to = S.At[id].Basis * new Vector3(MathF.Cos(a) * 20, 0, 190 + MathF.Sin(a) * 20); float T = 6.4f; _th.Add(new Thrown { T0 = S.T, P = p, V = to / T + new Vector3(0, 4.9f * T, 0), Def = hog, Set = 40, Contact = true }); Put(EvT.ChargeGo, p, to, id, 40 + k, hog, 1); }); }
        _keep = s =>
        {
            foreach (var x in new[] { s.A, s.B })
            {
                x.Charges.N = 0; x.Mines.N = 0; for (int i = 0; i < 5; i++) { var m = On(id, 34 + 16 * i, 0, 30 - 25 * i); m.Y = s.WaterY(m.X, m.Z) - .15f; x.Mines[x.Mines.N++] = new Mine { Id = 900 + i, P = SeaStage.N(m), Fac = S.Ships[id].Fac, Seen = 255 }; }
                for (int i = 0; i < _th.Count; i++)
                {
                    var h = _th[i]; float t = s.T - h.T0; var p = h.P + h.V * t + new Vector3(0, -4.9f * t * t, 0); if (h.Blow < 0 && p.Y < 0) { h.Blow = s.T + h.Set / 4.2f; Put(EvT.Splash, new Vector3(p.X, s.WaterY(p.X, p.Z), p.Z), h.V, -1, 0, -1, 130); h.P = p; }
                    if (h.Blow >= 0) { if (!h.Done && !h.Contact && s.T > h.Blow) { h.Done = true; Put(EvT.UnderBoom, h.P + new Vector3(0, -h.Set, 0), default, -1, 0, 0, w, h.Set); } continue; }
                    if (x.Charges.N < 60) x.Charges[x.Charges.N++] = new Charge { Id = 500 + i, P = SeaStage.N(p), V = SeaStage.N(h.V + new Vector3(0, -9.8f * t, 0)), Def = (short)h.Def, Contact = h.Contact, Ship = id, T = t, Fac = S.Ships[id].Fac };
                }
            }
        };
        // 有潜艇的话把头一条放到潜望镜深度
        int u = Array.FindIndex(S.Ships, q => q.T.Sub); if (u < 0) return; var keep = _keep; _cam.ship = M.Args.ContainsKey("scope") ? u : _cam.ship; _keep = s => { keep(s); foreach (var x in new[] { s.A, s.B }) { x.S[u].Depth = 9; x.S[u].S = SState.Ok; } s.Seen[u] = true; var o = s.At[u].Origin; o.Y = -9; s.At[u] = new Transform3D(s.At[u].Basis, o); };
    }

    void Planes(int id)
    {
        var K = S.Ships[id].K; int prop = Array.FindIndex(S.Db.Planes, p => !p.Heli && p.Jet == K.EraI >= 16), heli = Array.FindIndex(S.Db.Planes, p => p.Heli); if (prop < 0) prop = 0; var H = S.Ships[id].H; Vector3 v0 = S.At[id].Basis * new Vector3(-MathF.Min(S.Db.Planes[prop].V, 140), 0, 25); float t1 = -1;
        At(5, () => Put(EvT.PlaneLost, On(id, 60, 60, 0), v0, -1, 903)); bool splash = false;
        _keep = s =>
        {
            if (t1 < 0) t1 = s.T; float t = s.T - t1; foreach (var x in new[] { s.A, s.B })
            {
                x.Planes.N = 0; for (int i = 0; i < 4; i++)
                {
                    float tf = MathF.Max(0, t - 5); bool fall = i == 3 && tf > 0; var p = On(id, 60, 60, 0) - v0 * (5 - t) + S.At[id].Basis * new Vector3(i * 26, i * 7, i * 34 - 40) + (fall ? new Vector3(0, -4.2f * tf * tf, 0) : default); if (p.Y < 0) { if (!splash) { splash = true; Put(EvT.Splash, new Vector3(p.X, 0, p.Z), v0, -1, 0, -1, 4000); } continue; }
                    var v = v0 + new Vector3(0, fall ? -8.4f * tf : 0, 0); x.Planes[x.Planes.N++] = new Craft { Id = 900 + i, P = SeaStage.N(p), V = SeaStage.N(v), Dir = MathF.Atan2(v.X, v.Z), Pitch = MathF.Asin(v.Normalized().Y), Bank = fall ? tf * 1.4f : 0, S = fall ? PlaneS.Fall : PlaneS.Attack, Smoke = i == 2, Def = (short)prop, Fac = S.Ships[id].Fac, Seen = 255, Home = -1 };
                }
                if (heli >= 0 && K.EraI >= 16) x.Planes[x.Planes.N++] = new Craft { Id = 950, Heli = true, P = SeaStage.N(On(id, -70, 9, 20)), Dir = S.At[id].Basis.GetEuler().Y, S = PlaneS.Dip, Def = (short)heli, Fac = S.Ships[id].Fac, Seen = 255, Home = -1 };
            }
        };
    }

    // 量极限用：每条船隔 gap 秒打一轮（老船一舷、新船主炮），炮烟按规则的大小和寿命留在海上。替身船长开炮太少，量出来不作数
    void Storm(float gap)
    {
        var next = new float[S.Ships.Length]; for (int i = 0; i < next.Length; i++) next[i] = S.T + gap * _r.F(); var smoke = new List<(float t, Vector3 p, float r, int id)>(); int cid = 200000; _poke = s =>
        {
            for (int id = 0; id < next.Length; id++)
            {
                if (s.T < next[id] || s.B.S[id].S > SState.Struck) continue; next[id] = s.T + gap * (.8f + .4f * _r.F()); var q = s.Ships[id]; bool port = false; int side = _r.F() < .5f ? 1 : -1, tk = (int)MathF.Round(s.T * SeaC.HZ), n = 0; for (int k = 0; k < q.H.Mounts.Length; k++)
                {
                    ref readonly var m = ref q.H.Mounts[k]; if (m.Gun < 0) continue; var g = s.Db.Guns[m.Gun]; if (m.K == MountK.Port) { if (m.Side != side) continue; port = true; ref var b = ref s.B.M[q.MO + k]; b.FiredAt = tk; b.Ammo = g.Shells[0]; n++; } else if (g.Cal >= 100 && g.Shells.Length > 0) Put(EvT.Gun, s.At[id] * SeaStage.G(q.H.Muzzle(k, side * 1.4f, .2f)), s.At[id].Basis * new Vector3(side * .98f, .2f, 0), id, k, g.Shells[0], Math.Max(1, (int)m.Barrels));
                }
                if (port) Put(EvT.Broadside, On(id, side * q.H.B * .5f, 3, 0), default, id, side, -1, n); float kg = port ? q.T.Disp * .11f : q.T.Disp * .012f, r = Math.Clamp(5.5f * MathF.Cbrt(kg), 5, 45); if (port) smoke.Add((s.T, On(id, side * (q.H.B * .5f + r * .7f), r * .28f, 0), r, cid++)); for (int k = 0; k < 6; k++) { var w = s.At[id].Origin + new Vector3(300 * _r.C(), 0, 300 * _r.C()); w.Y = s.WaterY(w.X, w.Z); Put(EvT.Splash, w, default, -1, 0, q.H.Mounts.Length > 0 && q.H.Mounts[0].Gun >= 0 ? s.Db.Guns[q.H.Mounts[0].Gun].Shells[0] : -1, 30); }
            }
            smoke.RemoveAll(c => s.T - c.t > 90); foreach (var x in new[] { s.A, s.B }) { x.Clouds.N = 0; if (x.Clouds.A.Length < smoke.Count) x.Clouds.A = new Cloud[smoke.Count * 2]; for (int i = 0; i < smoke.Count; i++) { var (t0, p, r, no) = smoke[i]; float a = s.T - t0; if (a < 1.5f) continue; r *= 1 + a * .02f; x.Clouds.A[x.Clouds.N++] = new Cloud { Id = no, K = 1, P = SeaStage.N(p + s.Wind * .8f * a), R = r, H = r * .55f, Den = .8f * Math.Clamp((90 - a) / 60, 0, 1), T = a, Life = 90 }; } }
        };
    }
}
