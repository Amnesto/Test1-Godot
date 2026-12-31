using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 飞机怎么飞。推力和阻力三个数由资料里的最大速度、爬升率、持续转弯率反推：发动机够不够劲爬、拉着弯掉不掉速度、俯冲快到多少，都从这里来。
// 转多急看升力（速度比失速速度的平方）和机体能扛几个 g，不能凭空掉头。直升机另算
public sealed partial class SeaSky
{
    [StructLayout(LayoutKind.Auto)] public struct Pf                                                // 一种飞机：开局算好
    {
        public float Area, Pw, Cd, Ci, Vs, Vc, Vx, G, Len, Fold, Dive, Rate, Rate2, Sec, Sec2, TailRate; public bool Jet, Heli; public short M1, M2, Asm, Torp; public GunP Gun, Gun2, Tail;   // Pw 每千克的功率（螺旋桨）或推力（喷气）；Cd Ci 零升阻力、诱导阻力除以质量；Vs Vc Vx 失速、巡航、海面最大速度；G 能扛几个 g；Len Fold 机长、折起机翼多宽；Dive 俯冲最快多少；Gun Gun2 前射的两种枪炮，Rate 合起来每秒几发，Sec 能打几秒；Tail 后座的枪
        public readonly float Push(float v, float ro) => Jet ? Pw * (.35f + .65f * ro) : MathF.Min(Pw / MathF.Max(v, Vs * .8f), Pw / (Vs * .8f)) * (.3f + .7f * ro);
        public readonly float Hold(float v, float ro, float n) => Cd * v * v * ro + Ci * n * n / MathF.Max(1, v * v * ro);
    }
    public Pf[] _pf;
    void FlyStart()
    {
        var db = B.Db; _pf = new Pf[db.Planes.Length]; for (int i = 0; i < _pf.Length; i++)
        {
            var d = db.Planes[i]; ref var g = ref _pf[i]; g.Heli = d.Heli; g.Jet = d.Jet; g.Area = d.Mass / (d.Heli ? 110 : d.Jet ? 400 : 150); g.Vs = MathF.Max(12, d.VStall); g.Vc = d.V; g.Vx = d.Jet ? MathF.Min(d.VMax, 385) : d.VMax; g.G = d.Heli ? 2 : (d.Roles & 1) != 0 ? 7 : (d.Roles & 4) != 0 ? 4.5f : d.Jet ? 6 : 5.5f;
            g.Len = d.Heli ? d.Span * .95f : d.Vtol ? 14.5f : d.Jet ? Math.Clamp(d.Span * 1.42f, 12, 19) : d.Span * .78f; g.Fold = d.Heli ? MathF.Max(3.5f, d.Span * .28f) : MathF.Min(d.Span, MathF.Max(6.5f, d.Span * .56f));
            // 有机体实测外廓时，甲板停放和滑行共用它。无折翼的飞机按完整翼展留空。
            if (d.DeckLength > 0) g.Len = d.DeckLength;
            if (d.ParkedSpan > 0) g.Fold = d.ParkedSpan;
            g.Dive = d.Jet ? 270 : (d.Roles & 2) != 0 ? 128 : MathF.Min(215, 145 + 38 * d.Hp);     // 结实的机体敢扎得快：零战过了 170 米每秒蒙皮就起皱，野猫、地狱猫能到两百
            if (d.Vtol && !d.Heli) g.Vs = 42;
            if (!d.Heli)
            {
                float vm = g.Vx, vy = d.Jet ? .75f * vm : .55f * vm, cg = d.Climb * C.Grav, vt = MathF.Min(g.Vc, .8f * vm), n = MathF.Sqrt(1 + MathF.Pow(d.Turn * vt / C.Grav, 2)), ci = 0; for (int k = 0; k < 40; k++)
                { if (d.Jet) { g.Cd = (cg / vy + ci * (1 / (vy * vy) - 1 / (vm * vm))) / (vm * vm - vy * vy); g.Pw = g.Cd * vm * vm + ci / (vm * vm); ci += .5f * (MathF.Max(200, (g.Pw - g.Cd * vt * vt) * vt * vt / (n * n)) - ci); } else { g.Cd = (cg + ci * (1 / vy - 1 / vm)) / (vm * vm * vm - vy * vy * vy); g.Pw = g.Cd * vm * vm * vm + ci / vm; ci += .5f * (MathF.Max(200, (g.Pw / vt - g.Cd * vt * vt) * vt * vt / (n * n)) - ci); } } g.Ci = ci;
            }
            short M(string k) => (short)(k != null && db.Msl.TryGetValue(k, out var q) ? q.Id : -1); g.M1 = M(d.Aam); g.M2 = M(d.Aam2); g.Asm = M(d.Asm); g.Torp = (short)(d.Torp != null && db.Torp.TryGetValue(d.Torp, out var tq) ? tq.Id : -1);
            ArmPlane(d, ref g);
        }
    }

    // 编队转向要在水平面绕回来。直接朝身后的低目标走三维最短弧，会把一次掉头变成倒扣俯冲。
    // 限制下降速度，给拉平留出高度。俯冲攻击、着舰及坠落各自处理。
    static Vector3 CruiseTurn(Vector3 dir, Vector3 goal, float budget, float speed, float height)
    {
        float down = MathF.Sqrt(MathF.Max(0, height - 24) * C.Grav * .8f);
        float pitch = MathF.Asin(Cl(dir.Y, -1, 1));
        float target = MathF.Asin(Cl(MathF.Max(goal.Y, -down / speed), -1, 1));
        float dp = Cl(target - pitch, -budget, budget);
        float yaw = MathF.Atan2(dir.X, dir.Z);
        float limit = MathF.Sqrt(MathF.Max(0, budget * budget - dp * dp));
        float turn = M0.Wrap(MathF.Atan2(goal.X, goal.Z) - yaw);
        var (sn, cs) = MathF.SinCos(pitch + dp);
        return Heading(yaw + Cl(turn, -limit, limit)) * cs + Vector3.UnitY * sn;
    }

    // 高速俯冲的舵效限制，预估拉起高度时也用同一系数。
    static float Control(in Pf g, float v) => g.Jet || g.Heli ? 1 : Cl(1.35f - .8f * v * v / (g.Dive * g.Dive), .3f, 1);

    // 朝 want 方向飞，想要 vw 的速度，最多拉 cap 个 g
    void Steer(ref Craft c, in Pf g, Vector3 want, float vw, float cap)
    {
        const float dt = SeaC.DT; float v = MathF.Max(15, c.V.Length()), y = MathF.Max(0, c.P.Y); Drag.Air(y, out float ro, out _); var a = c.V / v; var b = Norm(want); float weak = c.Hurt > 0 ? .85f : 1, push = g.Push(v, ro) * weak, ex = push - g.Hold(v, ro, 1);
        if (B.Map.Any && y < B.Map.Max + 120 && c.S != PlaneS.Land) b = Hills(c, a, b, v, MathF.Max(.05f, .85f * ex / C.Grav));
        // 爬得动多陡：剩的劲够托多少，再加上拿速度换高度
        float up = Cl((ex + (v - 1.35f * g.Vs) * .10f) / C.Grav, -.3f, .95f); if (b.Y > up) { float f = MathF.Sqrt(MathF.Max(1e-6f, b.X * b.X + b.Z * b.Z)), k = MathF.Sqrt(MathF.Max(.05f, 1 - up * up)) / f; b = f < 1e-3f ? Norm(new Vector3(a.X, up, a.Z)) : new Vector3(b.X * k, up, b.Z * k); }
        if (y < 90 && b.Y < 0 && v * -a.Y > y * .22f && !(c.S == PlaneS.Land)) b = Norm(new Vector3(b.X, MathF.Max(b.Y, (25 - y) * .01f), b.Z)); if (!g.Jet && !g.Heli) cap = MathF.Max(1.6f, cap * Control(g, v));                                              // 螺旋桨飞机越接近俯冲极速，舵越沉，越拉不动
        float n1 = MathF.Min(cap, v * v / (g.Vs * g.Vs) * ro), w = C.Grav * MathF.Sqrt(MathF.Max(.05f, n1 * n1 - 1)) / v, cs = Cl(Vector3.Dot(a, b), -1, 1), an = MathF.Acos(cs), use = MathF.Min(an * 2.2f, w);
        // 空射后从巡航高度转到低空脱离也要预留拉平距离。
        bool level = c.S == PlaneS.Cruise && (y < 400 || cs < .5f) || c.S == PlaneS.Away && g.Asm >= 0;
        var nd = level ? CruiseTurn(a, b, use * dt, v, y) : an < 1e-3f ? b : Turn(a, b, MathF.Min(an, use * dt));
        float n = MathF.Sqrt(1 + MathF.Pow(use * v / C.Grav, 2));
        float drag = g.Hold(v, ro, n), full = push - drag - C.Grav * nd.Y, idle = -drag * 1.4f - .6f - C.Grav * nd.Y; if (v > g.Dive && nd.Y < 0) idle = MathF.Min(idle, -6); float acc = Cl((vw * weak - v) * .5f, idle, full); if (v > g.Dive && nd.Y < -.2f) acc = MathF.Min(acc, -.5f); v = MathF.Max(.85f * g.Vs, v + acc * dt);
        float h0 = MathF.Atan2(a.X, a.Z), h1 = MathF.Atan2(nd.X, nd.Z), tr = MathF.Abs(nd.Y) > .97f ? 0 : M0.Wrap(h1 - h0) / dt, bank = MathF.Atan(Cl(tr * v * MathF.Sqrt(MathF.Max(0, 1 - nd.Y * nd.Y)) / C.Grav, -4, 4)); c.Bank += Cl(bank - c.Bank, -2.2f * dt, 2.2f * dt); c.V = nd * v; c.P += c.V * dt; if (MathF.Abs(nd.Y) < .985f) c.Dir = h1; c.Pitch = MathF.Asin(Cl(nd.Y, -1, 1));
    }
    // 前头有岛有山：看几秒以后的地方有多高，不够高就早点拉起来，至少高出七十米；这么陡爬不上去（can 是一直爬得动的坡度），就往低的那边拐，边拐边爬。去打船的只看到那条船为止
    Vector3 Hills(in Craft c, Vector3 a, Vector3 b, float v, float can)
    {
        float lim = c.S == PlaneS.Attack && c.Ship >= 0 ? SeaM.Dist(c.P.X, c.P.Z, B.Ships[c.Ship].P.X, B.Ships[c.Ship].P.Z) : 1e9f, dir = MathF.Atan2(a.X, a.Z), h = MathF.Sqrt(b.X * b.X + b.Z * b.Z), turn = h > .1f ? M0.Wrap(MathF.Atan2(b.X, b.Z) - dir) : 0, need = Rise(c.P, dir, v, lim); if (MathF.Abs(turn) > .15f) need = MathF.Max(need, Rise(c.P, dir + Cl(turn, -.6f, .6f), v, MathF.Min(lim, v * 9))); if (need <= can) return need * h <= b.Y ? b : Norm(new Vector3(b.X, need * MathF.Max(h, .3f), b.Z));
        float bs = need, to = 0; for (int i = 1; i <= 5; i++) for (int k = -1; k <= 1; k += 2) { float n = Rise(c.P, dir + k * i * .5f, v, lim) + .02f * i; if (n < bs) { bs = n; to = k * i * .5f; } } dir += to; return Norm(new Vector3(MathF.Sin(dir), MathF.Max(can, .12f), MathF.Cos(dir)));
    }
    static ReadOnlySpan<float> Ahead => [1, 2, 3.5f, 5.5f, 8.5f, 13, 22, 38];
    float Rise(Vector3 p, float dir, float v, float lim) { float need = -9; var (sn, cs) = MathF.SinCos(dir); for (int i = 0; i < 8; i++) { float s = v * Ahead[i]; if (s > lim) break; float gy = B.Map.Y(p.X + sn * s, p.Z + cs * s); if (gy > -2) need = MathF.Max(need, (gy + 70 - p.Y) / s); } return need; }
    // 直升机：悬停、横着走都行。往 to 去，最快 vw
    void Hover(ref Craft c, PlaneDef d, Vector3 to, Vector3 vto, float vw, float face = 99)
    {
        if (B.Map.Any && c.P.Y < B.Map.Max + 60 && c.S != PlaneS.Land) { float g = B.Map.Y(c.P.X, c.P.Z); for (int i = 1; i < 7; i++) g = MathF.Max(g, B.Map.Y(c.P.X + c.V.X * Ahead[i], c.P.Z + c.V.Z * Ahead[i])); if (g > -2) { to.Y = MathF.Max(to.Y, g + 45); if (c.P.Y < g + 15) vw = MathF.Min(vw, 2); } }                    // 前头是岛：先升上去再过去
        const float dt = SeaC.DT; var e = to - c.P; float far = Flat(e), v = MathF.Min(vw, MathF.Min(far * .3f, MathF.Sqrt(2 * 1.3f * MathF.Max(0, far)))); var w = far > .5f ? new Vector3(e.X / far * v, 0, e.Z / far * v) : default; w += new Vector3(vto.X, 0, vto.Z); w.Y = Cl(e.Y * .5f, -6, MathF.Max(3, d.Climb * .7f)) + (far < 60 ? vto.Y : 0); var a = w - c.V; float l = Flat(a), am = 2.6f * dt; var f = l > am ? new Vector3(a.X * am / l, 0, a.Z * am / l) : new Vector3(a.X, 0, a.Z); c.V += f + new Vector3(0, Cl(a.Y, -2.5f * dt, 2.5f * dt), 0); c.P += c.V * dt;
        float sp = Flat(c.V), dir = face < 90 ? face : sp > 4 ? MathF.Atan2(c.V.X, c.V.Z) : c.Dir, dd = M0.Wrap(dir - c.Dir); c.Dir = M0.Wrap(c.Dir + Cl(dd, -.6f * dt, .6f * dt)); var (sn, cs) = MathF.SinCos(c.Dir); float fa = (f.X * sn + f.Z * cs) / dt, sa = (f.X * cs - f.Z * sn) / dt; c.Pitch += Cl(-fa * .08f - sp * .001f - c.Pitch, -.3f * dt, .3f * dt); c.Bank += Cl(sa * .08f + dd * .15f - c.Bank, -.4f * dt, .4f * dt);
    }
    // 挨打。e 是“经打程度 1”的几倍；够了就掉
    void Harmed(ref Craft c, float e, int by, int plane)
    {
        if (c.Dead || c.S == PlaneS.Fall) return; var d = B.Db.Planes[c.Def]; c.Worn += e; if (c.Worn < d.Hp) { if (c.Worn > .45f * d.Hp) { c.Hurt = 1; c.Smoke = true; } c.Hp = d.Hp - c.Worn; return; } if (by >= 0) B.Ships[by].Tally.Killed++; else if (plane > 0 && B.Planes.Find(plane) is >= 0 and var w && B.Planes.A[w].Home >= 0) B.Ships[B.Planes.A[w].Home].Tally.Killed++; Lose(ref c, by, EvT.PlaneLost);
    }
    // 这架没了：开始往下掉，母舰的账上记一笔
    void Lose(ref Craft c, int by, EvT ev)
    {
        if (c.Dead || c.S == PlaneS.Fall) return; var k = c.Home >= 0 ? _dk[c.Home] : null; if (k != null) k.G[c.Grp].Lost++; if (c.Home >= 0) B.Ships[c.Home].Air.Lost++; bool deck = c.S is PlaneS.Deck or PlaneS.Taxi; if (deck) Off(ref c); else if (c.S is PlaneS.Land or PlaneS.Circle) Off(ref c); c.S = PlaneS.Fall; c.Hp = 0; c.Smoke = true; c.T = 0; c.Load = 0; B.Say(ev, c.P, by, c.Id, c.Def, B.Db.Planes[c.Def].Crew, fac: c.Fac); System.Runtime.InteropServices.CollectionsMarshal.AsSpan(B.Events)[^1].V = c.V; if (deck) c.Dead = true;
    }
    void Falling(ref Craft c, in Pf g)
    {
        const float dt = SeaC.DT; c.T += dt; float v = c.V.Length(); c.V += new Vector3(0, -C.Grav * (g.Heli ? .7f : .85f), 0) * dt - c.V * (g.Heli ? .12f : .02f) * dt; c.P += c.V * dt; c.Pitch = M0.Mix(c.Pitch, MathF.Asin(Cl(c.V.Y / MathF.Max(1, v), -1, 1)), .1f); c.Bank += ((c.Id & 1) == 0 ? .8f : -.8f) * dt; c.Dir = M0.Wrap(c.Dir + (g.Heli ? 1.5f : .1f) * dt * ((c.Id & 1) == 0 ? 1 : -1));
        if (c.P.Y > B.WaterY(c.P.X, c.P.Z) && !(B.Map.Any && c.P.Y < B.Map.Y(c.P.X, c.P.Z)) && c.T < 120) return; c.Dead = true; B.Say(EvT.Splash, c.P, -1, -1, -1, B.Db.Planes[c.Def].Mass * .1f, fac: c.Fac);
    }
}
