using System;
using System.Collections.Concurrent;
using System.Numerics;

namespace Era.Sim.Sea;

// 替身子系统：每个都是能跑起来的最简单做法，数字不作数。各组实现好自己的以后在 Reg 里换掉，替身留着给别人单独测试
static partial class Stub
{
    public static void Fill(SeaParts p) { p.Hulls = new StubHulls(); p.Sense = new StubSense(); p.Mind = new StubMind(); p.Air = new StubAir(); p.Under = new StubUnder(); p.Guns = new StubGuns(); p.Motion = new StubMotion(); p.Shots = new StubShots(); p.Harm = new StubHarm(); }
}

// 看得见：能见度、夜里打折、地平线，陆地挡住就没有。误差按测距仪
public class StubSense : SeaSense
{
    byte[] _see; int _n;
    public override void Start() { _n = B.Ships.Length; _see = new byte[_n * _n]; for (int i = 0; i < _n; i++) Scan(B.Ships[i]); Join(true); }
    public override float See(SeaShip a, SeaShip b) => MathF.Min(B.Env.Vis * M0.Mix(1, a.K.Night * .3f, B.Env.Night) * b.Eye.Vis, SeaM.Horizon(a.Eye.High, b.H.Top * .6f));
    public override float RangeErr(SeaShip s, SeaShip to, float d) => d * s.K.RangeErr;
    public override bool Lit(int team, int plane) => true;
    public override bool Sees(SeaShip s, int ship) => _see[s.Id * _n + ship] != 0;
    // 替身没有报信的延迟：队里知道的马上都知道
    public override bool Knows(SeaShip s, int ship, out Contact c) { c = B.Of(B.TeamOf(s), ship); return c.At >= 0; }
    void Scan(SeaShip s) { for (int j = 0; j < _n; j++) { var o = B.Ships[j]; float d = SeaM.Dist(s.Q.X, s.Q.Z, o.Q.X, o.Q.Z); _see[s.Id * _n + j] = (byte)(o.Here && o.Sub.Depth < 3 && d < See(s, o) && !(B.Map.Any && B.Map.Hit(new Vector3(s.Q.X, s.Eye.High, s.Q.Z), new Vector3(o.Q.X, o.H.Fb, o.Q.Z), out _)) ? 1 : 0); } }
    public override void Look(SeaShip s, SeaOut o) { if (B.Due(s.Id, SeaC.LookEvery)) Scan(s); }
    public override void Looked() => Join(false);
    void Join(bool all)
    {
        for (int i = 0; i < _n; i++)
        {
            var s = B.Ships[i]; if (!s.Fights || !all && !B.Due(i, SeaC.LookEvery)) continue; int t = B.TeamOf(s);
            for (int j = 0; j < _n; j++) { var o = B.Ships[j]; if (B.TeamOf(o) == t || _see[i * _n + j] == 0) continue; ref var k = ref B.Of(t, j); if (k.First < 0) { k.First = B.Tick; B.Say(EvT.Contact, o.A.O, j, i, t, fac: s.Own); } k.X = o.P.X; k.Z = o.P.Z; k.Dir = o.P.Dir; k.V = o.Way.V; k.At = k.EyeAt = B.Tick; k.Known = 3; k.By = By.Eye; k.Err = 20; }
        }
    }
}

public class StubMind : SeaMind
{
    int _calm;
    public override void Think(SeaShip s, SeaOut o)
    {
        if (!B.Due(s.Id, SeaC.CaptainEvery) || !s.Fights) return; ref var p = ref s.Plan; int best = -1; float bd = 1e9f; Contact c = default; var eye = B.Sys.Sense;
        if (p.ByPlayer && p.Tgt >= 0 && B.Ships[p.Tgt].Fights && eye.Knows(s, p.Tgt, out c)) { best = p.Tgt; bd = SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z); }
        else for (int j = 0; j < B.Ships.Length; j++) { var q = B.Ships[j]; if (!q.Fights || !B.Foe(s, q) || !eye.Knows(s, j, out var k)) continue; float d = SeaM.Dist(s.P.X, s.P.Z, k.X, k.Z) + (j == p.Tgt ? -100 : 0); if (d < bd) { bd = d; best = j; c = k; } }
        p.Tgt = best; if (p.Act is Act.Hold) { p.Speed = 0; p.Dir = s.P.Dir; return; } if (p.HasGo) { if (SeaM.Dist(s.P.X, s.P.Z, p.X, p.Z) < s.T.L * 1.5f) { p.HasGo = false; p.Act = Act.Hold; p.Speed = 0; } else { p.Dir = SeaM.Head(s.P.X, s.P.Z, p.X, p.Z); p.Speed = s.T.Kt * SeaC.Knot; } return; }
        if (best < 0) { p.Act = Act.Loose; p.Dir = B.Fac[s.Own].HomeDir; p.Speed = s.T.Kt * SeaC.Knot * .6f; return; }
        float want = s.K.EffRange * .8f, h = SeaM.Head(s.P.X, s.P.Z, c.X, c.Z), side = M0.Wrap(h - s.P.Dir) >= 0 ? 1 : -1, near = Math.Clamp((bd - want) / MathF.Max(50, want), -1, 1); p.Act = Act.Fight; p.Dir = M0.Wrap(h - side * C.PI / 2 * (1 - near)); p.Speed = s.T.Kt * SeaC.Knot * .8f;                 // 远了就靠上去，到了就横过来
    }
    public override void Command(in SeaOrder o)
    {
        if ((uint)o.Ship >= B.Ships.Length) return; var s = B.Ships[o.Ship]; if (!s.Fights || s.Own != o.Fac) return; ref var p = ref s.Plan;
        switch (o.C) { case SeaCmd.Free: p.ByPlayer = p.HasGo = false; p.Act = Act.Loose; break; case SeaCmd.Go: p.ByPlayer = p.HasGo = true; p.Act = Act.Go; p.X = o.X; p.Z = o.Z; break; case SeaCmd.Attack: p.ByPlayer = true; p.HasGo = false; p.Tgt = o.Tgt; p.Act = Act.Fight; break; case SeaCmd.Stop: p.ByPlayer = true; p.HasGo = false; p.Act = Act.Hold; break; case SeaCmd.Fire: p.Fire = (FireP)o.Arg; break; case SeaCmd.Shell: p.Shell = (ShellP)o.Arg; break; case SeaCmd.Aim: p.Aim = (AimP)o.Arg; break; case SeaCmd.Pace: p.Pace = (SpeedP)o.Arg; break; case SeaCmd.Msl: p.Msl = (MslP)o.Arg; break; case SeaCmd.Torp: if (o.Arg == 0) { p.TorpAt = o.Tick; p.TorpTgt = o.Tgt; } else p.Torp = (TorpP)(o.Arg - 1); break; case SeaCmd.Smoke: p.Smoke = o.Arg != 0; break; case SeaCmd.Fly: p.Fly = o.Arg != 0; break; case SeaCmd.Radar: p.Radar = o.Arg != 0; break; case SeaCmd.Sonar: p.Sonar = o.Arg != 0; break; case SeaCmd.Group: s.Grp = o.Arg; break; case SeaCmd.Auto: B.Fac[o.Fac].Auto = o.Arg != 0; break; }
    }
    public override void Judge()
    {
        int alive = 0, team = -1; Span<bool> up = stackalloc bool[B.Teams]; foreach (var f in B.Fac) { float v = 0; foreach (int i in f.Ships) { var s = B.Ships[i]; if (s.S == SState.Ok) v += s.Cost * B.Sys.Harm.Condition(s).All; } f.Str = f.Str0 > 0 ? v / f.Str0 : 0; if (f.Str <= .02f) { if (!f.Out) { f.Out = true; f.OutAt = B.Tick; } } else up[f.Team] = true; }
        for (int t = 0; t < B.Teams; t++) if (up[t]) { alive++; team = t; } if (alive <= 1) { B.End(alive == 1 ? team : -1, "其余各方已无战力"); return; } if (B.T >= B.Setup.Limit) { B.End(-1, "时间到"); return; } _calm = B.LastHarm; if (B.T > 1800 && (B.Tick - _calm) * SeaC.DT > 900) B.End(-1, "十五分钟谁也没伤到谁，各自脱离");
    }
}

public class StubAir : SeaAir
{
    public override int Ready(SeaShip s, byte role, out int hangar) { hangar = 0; foreach (var g in s.T.Air) if (g.Role == role) hangar += g.N; return 0; }
    public override float MslReach(SeaShip s, out int left) { left = 0; return 0; }
    public override float SamReach(SeaShip s) => 0;
    public override void Wing(in SeaOrder o) { }
}
public class StubUnder : SeaUnder
{
    public override bool TorpAim(SeaShip s, SeaShip t, out float dir, out float run, out bool slow) { dir = SeaM.Head(s.P.X, s.P.Z, t.P.X, t.P.Z); run = s.To(t); slow = false; return s.T.Torp != null; }
    public override float TorpReach(SeaShip s) => s.T.Torp == null ? 0 : B.Db.Torp[s.T.Torp].Run2;
    public override float Cover(Vector3 a, Vector3 b, bool radar) => 0;
}

// 每座炮自己转、自己装、自己打；误差只有测距和炮的散布
public class StubGuns : SeaGuns
{
    public override void Arm(SeaShip s, SeaOut o)
    {
        if (!s.Fights || s.Under) return; int tg = s.Plan.Tgt; var ms = s.Mounts; Contact k = default; bool see = tg >= 0 && B.Sys.Sense.Knows(s, tg, out k) && B.Fresh(k) && !k.Sub; int side = 0, n = 0; Vector3 at = default, vt = default; float d = 0;
        if (see) { d = SeaM.Dist(s.P.X, s.P.Z, k.X, k.Z); var r = new Rand(B.Seed, B.Tick / 100, s.Id, Use.SeaAim); float e = 1 + r.Gauss() * B.Sys.Sense.RangeErr(s, B.Ships[tg], d) / MathF.Max(1, d) * (1 - s.K.Spot * .5f); vt = new Vector3(MathF.Sin(k.Dir), 0, MathF.Cos(k.Dir)) * k.V; at = new Vector3(s.P.X + (k.X - s.P.X) * e, 2, s.P.Z + (k.Z - s.P.Z) * e); }
        for (int i = 0; i < ms.Length; i++)
        {
            ref var m = ref ms[i]; ref readonly var g = ref s.H.Mounts[i]; if (m.S != MState.Ok || g.Gun < 0) continue; var G = B.Db.Guns[g.Gun]; m.Load = MathF.Min(1, m.Load + SeaC.DT / (G.Reload * s.K.N.Reload)); m.Tgt = -1; if (!see || (g.Roles & Role.Ship) == 0 || m.Left <= 0 || s.Plan.Fire == FireP.Hold) continue;
            float br = s.Bearing(at.X, at.Z); if (MathF.Abs(M0.Wrap(br - g.Dir)) > g.Arc) { m.Yaw = M0.To(m.Yaw, g.Dir, G.Turn * SeaC.DT); continue; } var a = B.Db.AmmoOf(m.Ammo); if (d > MathF.Min(s.K.OpenFire, B.Sys.Shots.Range(a, a.V0, g.ElMax) * .97f)) continue; m.Tgt = tg; m.Yaw = M0.To(m.Yaw, br, G.Turn * SeaC.DT); if (m.Load < 1 || MathF.Abs(M0.Wrap(m.Yaw - br)) > .05f) continue;
            var p = s.World(g.P); if (!B.Sys.Shots.Aim(a, a.V0, p, at, vt, s.Vel, false, out var v, out _)) continue; float off = MathF.Sqrt(G.Disp * G.Disp + s.K.AimErr * s.K.AimErr); var q = B.Rng(s.Id * 256 + i, Use.SeaShot); float h = MathF.Sqrt(v.X * v.X + v.Z * v.Z); m.El = m.ElWant = MathF.Atan2(v.Y, h); m.Load = 0; m.FiredAt = B.Tick; s.FiredAt = B.Tick;
            for (int b = 0; b < m.Barrels && m.Left > 0; b++) { m.Left--; float yaw = MathF.Atan2(v.X, v.Z) + q.Gauss() * off, el = m.El + q.Gauss() * off, u = a.V0 * (1 + q.Gauss() * G.V0Err); var w = new Vector3(MathF.Sin(yaw) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(yaw) * MathF.Cos(el)) * u; o.Shot.Add(new SeaShot { P = p, P0 = p, V = w + s.Vel, Ammo = m.Ammo, Mount = (short)i, Fac = s.Own, Arm = G.Old ? Weap.Ballista : Weap.Gun, Ship = s.Id, Tgt = tg, Plane = -1, N = 1, Wait = q.F() * SeaC.DT }); s.Tally.Shots++; n++; }
            side = g.Side; if (g.K != MountK.Port) { ref var ev = ref o.Say(EvT.Gun, p, s.Id, i, m.Ammo, m.Barrels); ev.V = v; ev.Fac = s.Own; }
        }
        if (n > 0) { ref var ev = ref o.Say(EvT.Broadside, s.World(new Vector3(side * s.T.B * .5f, 3, 0)), s.Id, side, -1, n); ev.Fac = s.Own; }
    }
    public override float Reach(SeaShip s, float bearing, bool good) { float r = 0; var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) { ref readonly var g = ref s.H.Mounts[i]; if (g.Gun < 0 || ms[i].S != MState.Ok || MathF.Abs(M0.Wrap(bearing - g.Dir)) > g.Arc) continue; var a = B.Db.AmmoOf(ms[i].Ammo); r = MathF.Max(r, B.Sys.Shots.Range(a, a.V0, g.ElMax)); } return good ? MathF.Min(r, s.K.EffRange) : r; }
    public override int Bears(SeaShip s, SeaShip t, out int ready, out float p) { int n = 0; ready = 0; float d = s.To(t), br = s.Bearing(t.P.X, t.P.Z); var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) { ref readonly var g = ref s.H.Mounts[i]; if (g.Gun < 0 || ms[i].S != MState.Ok || MathF.Abs(M0.Wrap(br - g.Dir)) > g.Arc) continue; n++; if (ms[i].Load >= 1) ready++; } p = Math.Clamp(s.K.EffRange / MathF.Max(1, d) * .3f, 0, .9f); return n; }
    public override float BoardOdds(SeaShip a, SeaShip b) => (a.Men.Fit * a.Men.Skill + 1) / (b.Men.Fit * b.Men.Skill + 1);
    public override float Power(SeaShip s) { int n = 0, ok = 0; var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) if (s.H.Mounts[i].Gun >= 0) { n += s.H.Mounts[i].Barrels; if (ms[i].S == MState.Ok && ms[i].Left > 0) ok += ms[i].Barrels; } return n == 0 ? 1 : (float)ok / n; }
}

// 船朝想要的方向转、往想要的速度加，托在平滑过的浪上
public class StubMotion : SeaMotion
{
    public override float Top(SeaShip s, float dir)
    {
        float v = (s.Under ? s.T.KtSub : s.T.Prop is Prop.Oar or Prop.OarSail ? s.T.KtOar : s.T.Kt) * SeaC.Knot * MathF.Min(1, s.W.Engine + .05f) * (1 - .5f * Math.Clamp(s.F.Flood / s.Mass0, 0, 1)); if (s.T.Prop != Prop.Sail) return v;
        float w = MathF.Sqrt(B.Wind.X * B.Wind.X + B.Wind.Z * B.Wind.Z), off = MathF.Abs(M0.Wrap(MathF.Atan2(-B.Wind.X, -B.Wind.Z) - dir)); return off < 1.15f ? 0 : v * M0.Clamp01(w / 10) * (.55f + .45f * MathF.Sin(MathF.Min(C.PI / 2, off * .75f))) * s.W.SailK;                 // 离风 66 度以内走不动
    }
    public override bool Path(SeaShip s, float x, float z, out float dir, out float left) { dir = SeaM.Head(s.P.X, s.P.Z, x, z); left = SeaM.Dist(s.P.X, s.P.Z, x, z); return true; }
    public override float TurnR(SeaShip s, float v) => s.T.L * 3.5f;
    public override void Think(SeaShip s, SeaOut o)
    {
        float dir = s.Plan.Dir; if (s.T.Prop == Prop.Sail) { float w = MathF.Atan2(-B.Wind.X, -B.Wind.Z), off = M0.Wrap(dir - w); if (MathF.Abs(off) < 1.2f) dir = M0.Wrap(w + (off >= 0 ? 1.2f : -1.2f)); }
        s.Helm.Dir = dir; s.Helm.Speed = s.Plan.Speed;
    }
    public override void Move(SeaShip s, SeaOut o)
    {
        const float h = SeaC.DT; ref var p = ref s.P; ref var w = ref s.Way; bool dead = s.S == SState.Sinking; float want = dead || s.T.Fixed ? 0 : MathF.Min(s.Helm.Speed, Top(s, p.Dir)), tau = 4 + s.T.L * .25f; w.V += (want - w.V) * h / tau; w.Power = want / MathF.Max(.1f, s.T.Kt * SeaC.Knot); w.Sail = dead ? 0 : .8f; w.OarL = w.OarR = want > .1f ? 1 : 0;
        float e = M0.Wrap(s.Helm.Dir - p.Dir), rate = MathF.Max(w.V, .3f) / TurnR(s, w.V) * s.W.Rudder; w.Rudder = Math.Clamp(e * 2, -.6f, .6f); w.Turn += (Math.Clamp(e, -rate, rate) - w.Turn) * h / (1 + s.T.L * .03f); if (!dead) p.Dir = M0.Wrap(p.Dir + w.Turn * h); float sx = MathF.Sin(p.Dir), cz = MathF.Cos(p.Dir), x = p.X + sx * w.V * h, z = p.Z + cz * w.V * h;
        w.Aground = B.Map.Depth(x, z) < s.F.Draft; if (w.Aground) w.V = 0; else { p.X = x; p.Z = z; }
        B.Env.Waves.Ride(p.X, p.Z, p.Dir, s.T.L, s.T.B, s.Sub.Depth, B.Ph, out float wy, out float wp, out float wr); float k = MathF.Min(1, h * 6 / MathF.Sqrt(s.T.L * .3f + 1)), heel = s.F.List - w.Turn * w.V * .15f, y = s.H.Dr - s.F.Draft - s.Sub.Depth + wy - s.F.Sink * (s.H.Dep + s.T.L * .1f);
        p.Y += (y - p.Y) * k; p.Pitch += (wp + s.F.Trim - p.Pitch) * k; p.Roll += (wr + heel - p.Roll) * k * .7f; s.Vel = new Vector3(sx * w.V, 0, cz * w.V);
    }
    // 船当成一串圆：碰上就推开，不撞坏
    public override void Touch()
    {
        Span<int> id = stackalloc int[64]; foreach (var a in B.Ships)
        {
            if (!a.Here) continue; int n = B.Near(a.P.X, a.P.Z, a.H.Rad + B.RadMax, id); for (int q = 0; q < n; q++)
            {
                if (id[q] <= a.Id) continue; var b = B.Ships[id[q]]; float best = 0; Vector3 bn = default, bp = default; if (a.To(b) > a.H.Rad + b.H.Rad) continue;
                for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) { var u = a.World(new Vector3(0, 0, a.T.L * .2f * i)); var v = b.World(new Vector3(0, 0, b.T.L * .2f * j)); float dx = v.X - u.X, dz = v.Z - u.Z, d = MathF.Sqrt(dx * dx + dz * dz), r = (a.T.B + b.T.B) * .5f; if (r - d > best) { best = r - d; bn = d > .01f ? new Vector3(dx / d, 0, dz / d) : new Vector3(1, 0, 0); bp = (u + v) * .5f; } }
                if (best <= 0) continue; float ma = b.Mass0 / (a.Mass0 + b.Mass0); a.P.X -= bn.X * best * ma; a.P.Z -= bn.Z * best * ma; b.P.X += bn.X * best * (1 - ma); b.P.Z += bn.Z * best * (1 - ma); B.Hits.Add(new Touch { A = a.Id, B = b.Id, P = bp, N = bn, V = (a.Vel - b.Vel).Length(), Deep = best }); a.A = new Axes(a.P); b.A = new Axes(b.P);
            }
        }
    }
}

// 弹丸真飞：随高度变稀的空气，一步里分几小段，先碰到船还是先碰到水。瞄准先查射表，再试飞几次，把差的补上
public class StubShots : SeaShots
{
    const int NE = 40; sealed class Tab { public readonly float[] R = new float[NE], T = new float[NE]; public float Max; } static readonly ConcurrentDictionary<AmmoDef, Tab> _tab = new(); Action<int> _fly; int[] _hs = new int[8192], _hit = new int[8192]; float[] _key = new float[8192]; ShipHit[] _sh = new ShipHit[8192];
    const float Dt = .05f;
    static Tab Of(AmmoDef a) => _tab.TryGetValue(a, out var t) ? t : _tab.GetOrAdd(a, Make);
    static Tab Make(AmmoDef a) { var t = new Tab(); for (int i = 0; i < NE; i++) { float e = i * (.785f / (NE - 1)); Vector3 p = new(0, 0, 0), v = new(MathF.Cos(e) * a.V0, MathF.Sin(e) * a.V0, 0); float kb = Drag.Kb(a), s = 0; while (s < 200) { float q = p.X; Drag.Air(p.Y, out float ro, out float sn); Drag.Step(ref p, ref v, a.Shape, kb, default, 0, Dt, ro, sn); s += Dt; if (p.Y < 0) break; } t.R[i] = i == 0 ? 0 : p.X; t.T[i] = i == 0 ? 0 : s; t.Max = MathF.Max(t.Max, t.R[i]); if (i > 0 && t.R[i] < t.R[i - 1]) t.R[i] = t.R[i - 1] + .01f; } return t; }
    public override bool Aim(AmmoDef a, float v0, Vector3 from, Vector3 to, Vector3 vt, Vector3 vs, bool high, out Vector3 v, out float tof)
    {
        var t = Of(a); v = default; tof = 0; float ox = 0, oz = 0, kb = Drag.Kb(a); bool fine = to.Y - from.Y < 5 + .02f * Vector3.Distance(from, to); // 打高处的目标没有“落下来”那一刻，只查表
        for (int n = 0; n < (fine ? 6 : 3); n++)
        {
            float dx = to.X + (vt.X - vs.X) * tof + ox - from.X, dz = to.Z + (vt.Z - vs.Z) * tof + oz - from.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > t.Max) return false; int i = 1; while (i < NE - 1 && t.R[i] < d) i++; float k = Math.Clamp((d - t.R[i - 1]) / MathF.Max(.01f, t.R[i] - t.R[i - 1]), 0, 1), el = (i - 1 + k) * (.785f / (NE - 1)) + MathF.Atan2(to.Y - from.Y, MathF.Max(1, d)), s = M0.Mix(t.T[i - 1], t.T[i], k);
            v = new Vector3(dx / d * MathF.Cos(el), MathF.Sin(el), dz / d * MathF.Cos(el)) * v0; if (!fine) { tof = s; continue; } var p = Try(a, kb, from, v + vs, to.Y, s, out tof); float ex = p.X - to.X - vt.X * tof, ez = p.Z - to.Z - vt.Z * tof; if (ex * ex + ez * ez < 4) break; ox -= ex; oz -= ez;
        }
        return true;
    }
    // 试飞到落回高度 y：中点法，一次两三百步
    Vector3 Try(AmmoDef a, float kb, Vector3 p, Vector3 v, float y, float about, out float t)
    {
        float h = Math.Clamp(about * .005f, .01f, .2f); t = 0; Vector3 F(Vector3 v, float ro, float sn) { var q = v - B.Wind; float u = q.Length(); var f = q * (-kb * ro * Drag.Cd(a.Shape, u / sn) * u); f.Y -= C.Grav; return f; }
        for (int n = 0; n < 1500; n++) { Drag.Air(p.Y, out float ro, out float sn); var m = v + F(v, ro, sn) * (h * .5f); var w = v + F(m, ro, sn) * h; var q = p + m * h; if (q.Y < y && w.Y < 0) { float k = Math.Clamp((p.Y - y) / MathF.Max(1e-4f, p.Y - q.Y), 0, 1); t += h * k; return p + (q - p) * k; } p = q; v = w; t += h; } return p;
    }
    public override float Range(AmmoDef a, float v0, float elMax) { var t = Of(a); float u = Math.Clamp(elMax / .785f * (NE - 1), 0, NE - 1.001f); int i = (int)u; return M0.Mix(t.R[i], t.R[i + 1], u - i); }
    public override void At(AmmoDef a, float v0, float d, out float v, out float fall, out float tof) { var t = Of(a); int i = 1; while (i < NE - 1 && t.R[i] < d) i++; tof = t.T[i]; v = d / MathF.Max(.1f, tof) * .8f; fall = i * (.785f / (NE - 1)) * 1.3f; }
    public override float Effect(AmmoDef a, SeaShip tgt, float d, float bearing) => Math.Clamp(a.M / MathF.Max(1, tgt.Mass0) * .5f, .0005f, 1);

    public override void Start() => _fly = Fly1;
    void Fly1(int i)
    {
        ref var s = ref B.Shots.A[i]; _hs[i] = -1; float left = SeaC.DT - s.Wait, done = s.Wait; s.Wait = 0; if (left <= 0) return; var a = B.Db.AmmoOf(s.Ammo); float kb = Drag.Kb(a), top = B.TopMax + 2; int n = Drag.Sub(s.V.Length()) * 2; float h = left / n; Drag.Air(s.P.Y, out float ro, out float sn); Span<int> id = stackalloc int[24];
        for (int k = 0; k < n; k++)
        {
            var p = s.P; Drag.Step(ref s.P, ref s.V, a.Shape, kb, B.Wind, 0, h, ro, sn); s.T += h; if (MathF.Min(p.Y, s.P.Y) > top) { done += h; continue; }
            float tb = 2; int who = -1; ShipHit hb = default; var mid = (p + s.P) * .5f; int m = B.Near(mid.X, mid.Z, B.RadMax + (s.P - p).Length(), id); for (int q = 0; q < m; q++) { var o = B.Ships[id[q]]; if (o.Id == s.Ship || !o.Here || Vector3.Distance(mid, o.A.O) > o.H.Rad + (s.P - p).Length()) continue; if (B.Sys.Hulls.Ray(o, o.A.Local(p), o.A.Local(s.P), out var x) && (x.T < tb || x.T == tb && o.Id < who)) { tb = x.T; who = o.Id; hb = x; } }
            float wl = 0; if (s.P.Y < 3 + B.Env.Waves.Top) { wl = B.WaterY(s.P.X, s.P.Z); if (s.P.Y < wl) { float t = Math.Clamp((p.Y - wl) / MathF.Max(.001f, p.Y - s.P.Y), 0, 1); if (t < tb) { s.P = p + (s.P - p) * t; _hs[i] = B.Ships.Length; _key[i] = done + h * t; return; } } }
            if (who >= 0) { s.P = p + (s.P - p) * tb; _hs[i] = who; _sh[i] = hb; _key[i] = done + h * tb; return; } done += h;
        }
        if (s.T > 200) s.Dead = true;
    }
    public override void Fly()
    {
        int n = B.Shots.N; if (_hs.Length < n) { int c = B.Shots.A.Length; _hs = new int[c]; _hit = new int[c]; _key = new float[c]; _sh = new ShipHit[c]; } B.Par(n, _fly, 16); int m = 0; for (int i = 0; i < n; i++) if (_hs[i] >= 0) { _key[m] = _key[i]; _hit[m++] = i; } Array.Sort(_key, _hit, 0, m);
        for (int q = 0; q < m; q++)
        {
            int i = _hit[q], w = _hs[i]; ref var s = ref B.Shots.A[i]; s.Dead = true; var a = B.Db.AmmoOf(s.Ammo); if (w >= B.Ships.Length) { B.Say(EvT.Splash, s.P, s.Ship, s.Tgt, s.Ammo, a.M); continue; } var o = B.Ships[w]; var hit = _sh[i]; var r = B.Rng(s.Id, Use.SeaHit); if ((uint)s.Ship < B.Ships.Length) B.Ships[s.Ship].Tally.Hits++;
            var t = Terminal.Of(a, s.V.Length()); Layer y; if (hit.Steel >= 0 && !B.Db.Steels[hit.Steel].Wood) y = Terminal.Plate(ref t, hit.Mm, B.Db.Steels[hit.Steel].S, hit.Cos, false, ref r); else if (o.T.Hull <= Hull0.Composite) { var w0 = B.Db.WoodOf(hit.Steel); float v = Terminal.Pass(a.M, a.Dc, t.V, w0.a, w0.b, hit.Mm * .001f); y = v > 0 ? Layer.Through : Layer.Stopped; } else y = Terminal.Plate(ref t, hit.Mm, 1, hit.Cos, false, ref r);
            bool hole = y == Layer.Through && hit.K is not (HitK.Mast or HitK.Sail or HitK.Part); float kg = a.Burst >= 0 ? B.Db.BurstOf(a.Burst).W : 0; ref var ev = ref B.Main.Say(hole ? EvT.ShipHole : EvT.HullHit, hit.P, w, hit.Comp, s.Ammo, a.Dc * 1000, kg); ev.V = o.A.UnRot(s.V); ev.Fac = s.Fac; // 这两种事件是船坐标
            if (hit.K == HitK.Part && y != Layer.Ricochet) { ref var g = ref B.Main.Hurt(w, HarmK.Part, s.Arm, s.Ship, s.Fac, t.E, kg); g.Idx = hit.Idx; g.P = hit.P; g.Ammo = s.Ammo; } if (!hole) continue;
            ref var e = ref B.Main.Hurt(w, HarmK.Hole, s.Arm, s.Ship, s.Fac, a.Dc * a.Dc * 3); e.P = hit.P; e.Comp = hit.Comp; e.Ammo = s.Ammo; ref var f = ref B.Main.Hurt(w, HarmK.Blast, s.Arm, s.Ship, s.Fac, a.Burst >= 0 ? B.Db.BurstOf(a.Burst).W : t.E * 2e-7f); f.P = hit.P; f.Comp = hit.Comp; f.Ammo = s.Ammo;
        }
    }
}

// 破口进水，炸了死人，水多了就沉
public class StubHarm : SeaHarm
{
    public override void Burst(Vector3 p, BurstDef w, int by, byte fac, Weap arm, SeaOut o) { }
    public override void Under(Vector3 p, float kg, int by, byte fac, Weap arm, SeaOut o) { Span<int> id = stackalloc int[32]; int n = B.Near(p.X, p.Z, B.RadMax + 30, id); for (int i = 0; i < n; i++) { var s = B.Ships[id[i]]; var l = s.A.Local(p); int c = B.Sys.Hulls.CompAt(s.H, new Vector3(0, -1, l.Z)); if (c < 0 || MathF.Abs(l.X) > s.T.B * .5f + 8) continue; ref var h = ref o.Hurt(s.Id, HarmK.Water, arm, by, fac, kg, MathF.Max(0, MathF.Abs(l.X) - s.T.B * .5f)); h.P = l; h.Comp = (short)c; } }
    public override Cond Condition(SeaShip s) { var c = new Cond { Hull = 1 - s.F.Sink, Flood = Math.Clamp(s.F.Flood / MathF.Max(1, s.Mass0 * .5f), 0, 1), Fire = s.W.Fire, Guns = B.Sys.Guns.Power(s), Move = s.W.Engine * s.W.SailK, Crew = Math.Min(1, (float)s.Hands / Math.Max(1, s.Men.All)), Command = s.W.Command }; c.All = s.S == SState.Ok ? Math.Clamp((1 - c.Flood) * (.3f + .4f * c.Guns + .3f * c.Crew), 0, 1) : 0; return c; }
    public override void Settle(SeaShip s, ReadOnlySpan<Harm> hs, SeaOut o)
    {
        s.HurtAt = B.Tick; var cs = s.Comps; int k = 0; foreach (ref readonly var h in hs)
        {
            int c = Math.Clamp((int)h.Comp, 0, cs.Length - 1); ref var q = ref cs[c]; var r = B.Rng(s.Id, Use.SeaHarm, k++); switch (h.K)
            {
                case HarmK.Hole: if (h.P.Y < 1.5f) { q.HoleY = (q.HoleY * q.Hole + h.P.Y * h.A) / (q.Hole + h.A); q.Hole += h.A; } s.Tally.Holes += h.A; break;
                case HarmK.Part: { ref var u = ref s.Parts[h.Idx]; ref readonly var d = ref s.H.Parts[h.Idx]; if (u.Down == 2) break; u.K = MathF.Max(0, u.K - (h.A + h.B * 4e6f) / (8 * d.Half.X * d.Half.Y * d.Half.Z * 1e5f)); byte now = (byte)(u.K <= 0 ? 2 : u.K < .5f ? 1 : 0); if (now > u.Down) { u.Down = now; u.At = B.Tick; o.Say(EvT.ShipHurt, s.World(d.C), s.Id, h.Idx, now, u.K); } break; }
                case HarmK.Water: q.Hole += h.A * .06f / (1 + h.B); q.HoleY = -s.T.Dr * .5f; goto case HarmK.Blast;
                case HarmK.Blast: q.Hurt = MathF.Min(1, q.Hurt + h.A / MathF.Max(5, s.H.Comps[c].Vol * .02f)); int kill = Math.Min(s.Men.Fit, (int)(h.A * 3 * r.F() + r.F() * 3)); s.Men.Fit -= kill; s.Men.Dead += kill; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].Comp == c && s.Mounts[i].S == MState.Ok && r.P(Math.Clamp(h.A * .02f, .002f, .5f))) { s.Mounts[i].S = MState.Out; o.Say(EvT.MountOut, s.World(s.H.Mounts[i].P), s.Id, i, (int)MState.Out); break; } if (s.H.Comps[c].K == CompK.Engine) s.W.Engine = MathF.Max(0, s.W.Engine - h.A * .004f); break;
            }
        }
    }
    public override void After(SeaShip s, SeaOut o)
    {
        if (B.Due(s.Id, SeaC.JudgeEvery)) s.Str = Condition(s).All; const float h = SeaC.DT; if (s.S == SState.Sinking) { s.F.Sink += h / 60; if (s.F.Sink >= 1) { s.S = SState.Sunk; B.Leave(s); o.Say(EvT.Sunk, s.A.O, s.Id, -1, (int)s.F.Why); } return; }
        var cs = s.Comps; float all = 0, mz = 0; for (int i = 0; i < cs.Length; i++) { ref var c = ref cs[i]; if (c.Hole > 0) { float head = s.F.Draft - s.H.Dr - c.HoleY, cap = s.H.Comps[i].Vol * s.H.Comps[i].Perm * SeaC.Water; if (head > 0) c.Water = MathF.Min(cap, c.Water + 2.66f * c.Hole * MathF.Sqrt(head) * h); } all += c.Water; mz += c.Water * (s.H.Comps[i].Z0 + s.H.Comps[i].Z1) * .5f; }
        if (all > 0) { float pump = MathF.Min(all, s.K.Pump * s.W.Pump / 3600 * h), k = 1 - pump / all; for (int i = 0; i < cs.Length; i++) cs[i].Water *= k; all -= pump; }
        s.F.Flood = all; s.F.Mass = s.Mass0 + all; s.F.Draft = s.H.DraftOf(s.F.Mass); s.F.Trim = all > 0 ? Math.Clamp(mz / (s.F.Mass * MathF.Max(5, s.H.At(s.H.Bml, s.F.Draft))), -.2f, .2f) : 0; s.F.Free = s.H.Dep - s.F.Draft; if (s.F.Free < .05f * s.H.Dep) { s.S = SState.Sinking; s.F.Why = Fate.Flood; s.F.SinkAt = B.Tick; o.Say(EvT.Sinking, s.A.O, s.Id, -1, (int)s.F.Why); }
    }
}
