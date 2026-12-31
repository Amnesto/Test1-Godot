using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public static partial class Registry
{
    static partial void Air() { Battle.Brains.Add((b, u) => u.Cls == Cls.Air ? new AirBrain(b, u) : null); Battle.Mods.Add(b => new Aircraft(b)); Battle.Mods.Add(b => new Missiles(b)); Battle.Mods.Add(b => new Flak(b)); }
}

// 一个飞机编队的脑子：命令转给 Aircraft。飞行、开火、挨打全在 Aircraft 里串行地做
public sealed class AirBrain : Brain
{
    public readonly AirType T; public readonly AirRec A; public readonly Aircraft S;
    public AirBrain(Battle b, Unit u) : base(b, u)
    {
        T = AirType.Of(u.K.Ac); S = Aircraft.Of(b); A = u.Air = new AirRec { Key = u.K.Ac, Ty = T, U = u }; for (int i = 0; i < u.N0; i++) { var p = new AirRec.Plane(); p.Setup(A, i); A.Planes.Add(p); } S.All.Add(this);
    }
    public override void Deploy() { var M = B.M; for (int i = U.O; i < U.O + U.N0; i++) { M.Mnt[i] = Mount.Riding; M.St[i] = Do.Off; } U.Hw = T.R; U.Hd = T.R; U.Files = 1; S.Place(this); }
    public override bool Cmd(in Order o) => S.Cmd(this, o);
    public override void Think()
    {
        // 编队的位置：还在天上的那几架的中间
        float x = 0, z = 0, v = 0; int n = 0; foreach (var p in A.Planes) if (p.On) { x += p.X; z += p.Z; v += p.V; n++; } if (n > 0) { U.X = x / n; U.Z = z / n; U.Speed = v / n; foreach (var p in A.Planes) if (p.On) { U.Dir = p.H; break; } } else U.Speed = 0; U.Will = true; U.Still = U.Speed < .3f ? U.Still + C.DT : 0;
        if (A.Left == 0 && U.State != UState.Gone) { bool any = false; foreach (var p in A.Planes) if (p.Dead && !p.Down) any = true; if (!any) U.State = UState.Gone; }
    }
}

// 全部飞机。固定翼从自家那边的地图外进来，打完回去补弹再来；直升机一直在场上。
// 位置、开火都在 Move 里做，挨打（IHulls）在 Aircraft.Hull.cs，坠落和跳伞在 Aircraft.Fall.cs，直升机在 Heli*.cs
public sealed partial class Aircraft : ISystem, IHulls
{
    public readonly Battle B; public readonly List<AirBrain> All = [];
    public Aircraft(Battle b) { B = b; b.Hulls.Add(this); }
    public static Aircraft Of(Battle b) { foreach (var s in b.Systems) if (s is Aircraft v) return v; return null; }
    Missiles _ms; Vehicles _vs; Missiles Ms => _ms ??= Missiles.Of(B); Vehicles Vs => _vs ??= Vehicles.Of(B);

    // 刚开战：固定翼在自家那边场外待命，直升机停在部署的地方
    public void Place(AirBrain b)
    {
        var a = b.A; var u = b.U; if (b.T.D.Hel) { Park(b); return; } var f = B.Fac[u.Fac]; foreach (var p in a.Planes) { p.Gone = true; p.X = p.Px = f.HomeX * 1.4f; p.Z = p.Pz = f.HomeZ * 1.4f; p.H = f.HomeDir; p.Y = p.Py = 200; p.V = 0; p.Frame(); } u.X = f.HomeX; u.Z = f.HomeZ;
    }
    public void Start() { foreach (var b in All) foreach (var p in b.A.Planes) { p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; p.Pp = p.P; p.Pr = p.R; p.Frame(); } Boxes(); }

    public void Think() { if (All.Count == 0) return; foreach (var b in All) foreach (var p in b.A.Planes) { p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; p.Pp = p.P; p.Pr = p.R; } }
    public void Move()
    {
        if (All.Count == 0) return; foreach (var b in All)
        {
            if (b.U.State is UState.Wait or UState.Gone) { if (b.U.State == UState.Gone) foreach (var p in b.A.Planes) if (p.Dead && !p.Gone) Fall(b, p); continue; }
            if (b.T.D.Hel) Hover(b); else Sortie(b); foreach (var p in b.A.Planes) { if (p.Gone) continue; if (p.Dead) Fall(b, p); else Wounds(b, p); }
        }
        Jumpers(); Boxes();
    }
    public void Act() { if (All.Count > 0 && B.Tick % 10 == 3) Scare(); }
    public void After() => UpdateBombs();

    // ---------- 头顶上的飞机吓人 ----------
    // 没见过飞机的军队最怕：俯冲、低飞、旋翼的响声都算；近现代的步兵只有挨着俯冲才缩一缩。通过 OnPress 告诉各队的脑子，怎么掉士气由它们定
    void Scare()
    {
        foreach (var b in All) foreach (var p in b.A.Planes)
            {
                if (!p.On || p.Rotor > 0 && p.Gear) continue; float h = p.Agl(B.L); if (h > 240 || MathF.Abs(p.X) > B.Half + 20 || MathF.Abs(p.Z) > B.Half + 20) continue; float r = b.T.D.Hel ? 90 : 110 + h * .4f, dive = p.P < -.25f ? 1.6f : 1; foreach (var u in B.Units)
                {
                    if (!u.Here || u.RideIn >= 0 || u.Cls == Cls.Air || u.Veh != null || !B.Foe(u, b.U)) continue; float d = M0.Hyp(u.X - p.X, u.Z - p.Z) - MathF.Min(u.Hw, 40) * .6f; if (d > r) continue; float v = (1 - MathF.Max(0, d) / r) * (1 - h / 300) * dive * (b.T.D.Jet || b.T.D.Big ? 1.4f : 1); v *= u.K.Modern ? dive > 1 ? 3 : 0 : (u.Horse || u.Big != BigK.No ? 11 : 8); if (v > .3f) u.Brain.OnPress(v, !u.K.Modern, p.X, p.Z, b.U.Id);
                }
            }
    }

    // ---------- 谁打的 ----------
    int _bm = -1, _bu = -1; byte _bf = 255; float _bx, _bz; Cause _bc = Cause.Bullet;
    void By(int man, int un, byte fac, Vector3 from, Cause c) { _bm = man; _bu = un; _bf = fac; _bx = from.X; _bz = from.Z; _bc = c; }
    void Msg(Unit u, string s, Vector3 p) => B.Say(new Ev { T = EvT.Msg, S = s, A = u.Id, Fac = u.Fac, P = p });
    float G(float x, float z) => B.L.Y(x, z);
    static float Lim(float v, float a, float b) => v < a ? a : v > b ? b : v;
}