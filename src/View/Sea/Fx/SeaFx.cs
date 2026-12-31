using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 海战的火光、烟、水柱、大火、飞着的东西。每条船的常数（烟囱、烧什么、水柱染什么色）在这里备好；
// 开炮在 SeaFx.Guns，水面上的在 SeaFx.Water，船上挨打和着火在 SeaFx.Hits，烟囱烟和烟团在 SeaFx.Smoke，飞着的在 SeaFx.Fly
public sealed partial class SeaFx : ISeaPart
{
    public Smog Smoke; public Foam Foam; public Trails Trails; public readonly Lamps Lamps = new(); public readonly FxEnv Env = new(); public bool Bodies; public bool Ready { get; private set; } public float Ms;
    SeaStage S; float _t, _bt, _bt0, _qk = 1, _full; Rnd _r = new(11); Vector3 _wind; Craft0[] _k = []; int _tick = -1; static readonly Aabb Box = new(-90000, -600, -90000, 180000, 24000, 180000);
    float R() => _r.F(); float C() => _r.C(); Vector3 Rv(float k) => new(C() * k, C() * k, C() * k); static Vector3 G(System.Numerics.Vector3 v) => SeaStage.G(v); float Eye(Vector3 p) => p.DistanceTo(S.Eye) / S.Fovk; static float Cl(float x, float a, float b) => x < a ? a : x > b ? b : x;       // Eye：按镜头放大的倍数折算过的距离
    // 这一刻还能放多少粒：低画质少放，池子快满了也少放，只减数目，每件事都还看得见
    int Few(float n) { float x = MathF.Min(n, 400) * _qk * (_full > .75f ? Cl(4 * (1.05f - _full), .25f, 1) : 1); int i = (int)x; return Math.Max(1, i + (R() < x - i ? 1 : 0)); }

    public enum Fuel : byte { None, Coal, Oil, Diesel, Gas }
    sealed class Craft0
    {
        public Fuel F; public (Vector3 P, float R, int Part)[] Stack = []; public Vector3[] Was = []; public float[] Next = []; public int[] N = []; public bool Live; public float Power;                               // 烟囱：口在哪、多粗、是第几个上层零件
        public int Dye; public readonly List<(Vector3 P, int Comp, float K)> Hot = []; public bool Found; public float FireAt, FlameAt, SmokeAt, BoilAt, PeriAt; public int FireN; public SState St; public float Sunk = -1; public float Sc = 1, Steam; public Vector3 At, Dir; public int Oil; public bool Dived; public bool Seen, Lit;
    }

    public void Prepare(SeaStage s)
    {
        Warm.Go(); S = s; _qk = s.Q.Level switch { 0 => .45f, 1 => .7f, 2 => 1, _ => 1.4f }; Smoke = new Smog(s.Q.Smoke); Foam = new Foam(s.Q.Level > 1 ? 4000 : 1600); Trails = new Trails(s.Q.Level > 1 ? 6000 : 3000); PrepBodies(); _k = new Craft0[s.Ships.Length];
        for (int i = 0; i < _k.Length; i++)
        {
            var q = s.Ships[i]; var T = q.T; var H = q.H; var k = _k[i] = new Craft0 { F = Burns(T, q.K), Sc = Cl(H.L / 110, .45f, 1.6f), Dye = Dye(q) }; if (k.F != Fuel.None)
            {
                // 一座烟囱往往由底座、筒身和若干独立排气口叠成。只在最上层开口排烟。
                var L = new List<(Vector3, float, int)>();
                for (int j = 0; j < H.Parts.Length; j++)
                {
                    ref readonly var part = ref H.Parts[j];
                    if (part.K != 3) continue;
                    bool covered = false;
                    foreach (ref readonly var other in H.Parts.AsSpan())
                        if (other.On == j && other.K == 3 && other.C.Y > part.C.Y) { covered = true; break; }
                    if (!covered) L.Add((G(part.C) + new Vector3(0, part.Half.Y, 0),
                        Cl(MathF.Min(part.Half.X, part.Half.Z) * .95f, .3f, 4), j));
                }
                if (L.Count == 0 && !T.Sub) L.Add((G(H.Funnel), Cl(H.L * .012f, .25f, 1.8f), -1)); k.Stack = [.. L]; k.Was = new Vector3[L.Count]; k.Next = new float[L.Count]; k.N = new int[L.Count];
            }
        }
    }
    // 锅炉烧什么。一战前后还是煤，一战里新的战列舰和驱逐舰已经改油；冷战的小快艇和燃气轮机舰几乎没有烟；核动力没有烟囱烟
    static Fuel Burns(ShipType t, ShipKit k)
    {
        if (t.Nuke || t.Prop is Prop.Oar or Prop.OarSail or Prop.Sail or Prop.Nuclear) return Fuel.None; if (t.Prop == Prop.Diesel) return Fuel.Diesel; if (t.Prop == Prop.Steam) return k.EraI >= 15 ? Fuel.Oil : Fuel.Coal; if (k.EraI <= 13) return Fuel.Coal; if (k.EraI == 14) return t.Disp < 2500 ? Fuel.Oil : Fuel.Coal; return k.EraI >= 17 && t.Kt >= 29 && t.Disp < 10500 && t.Disp > 900 ? Fuel.Gas : Fuel.Oil;
    }

    public void Load(SeaStage s)
    {
        S = s; Env.Open(s.Any<SeaSky>()?.Mood ?? new Mood(s.Sky, s.Hour, s.Desc, SeaLight.Of(s)), new Vector3(.2f, .17f, .13f), new Vector3(.8f, .85f, .88f)); Smoke.Load(s.Scenario, Box); Foam.Load(s, Box); Trails.Load(s, Box); Lamps.Load(s.Scenario, Env, Smoke.Mat, s.Q.Level, Box); LoadBodies(s); Ready = true; _bt0 = _bt = s.T; _t = s.Clock;
        if (s.Old?.Part<SeaFx>() is { Ready: true } o && o._k.Length == _k.Length) { Smoke.Take(o.Smoke); Foam.Take(o.Foam); for (int i = 0; i < _k.Length; i++) { var a = o._k[i]; var b = _k[i]; b.St = a.St; b.Sunk = a.Sunk; b.Live = a.Live; b.Seen = a.Seen; b.Lit = a.Lit; a.Was.CopyTo(b.Was, 0); a.Next.CopyTo(b.Next, 0); a.N.CopyTo(b.N, 0); b.Power = a.Power; b.Dived = a.Dived; } }
        else for (int i = 0; i < _k.Length; i++) { ref var b = ref s.B.S[i]; _k[i].St = b.S; _k[i].Seen = s.Seen[i]; _k[i].Dived = b.Depth > 1; if (b.S == SState.Sunk) _k[i].Sunk = -1e6f; }
        _tick = s.B.Tick;
    }

    [MethodImpl(Warm.FAST)]
    public void Frame(SeaStage s)
    {
        long c0 = System.Diagnostics.Stopwatch.GetTimestamp(); S = s; _t = s.Clock; _bt0 = _bt; _bt = s.T; _wind = s.Wind * .8f; Env.Frame(s, _t); Smoke.Wind = _wind; _full = Smoke.Alive / (float)(s.Q.Smoke * 1.7f); Lamps.Begin(Env, _t); _dusk = Mathf.Lerp(.42f, 1, Cl(s.Night * 2.5f, 0, 1)); if (_jump.DistanceTo(s.Eye) > 1500 && _seen0) foreach (var k in _k) k.Live = false; _jump = s.Eye; _seen0 = true;
        int m0 = Sum1(); foreach (var e in s.Events) On(e); ByEv = Sum1() - m0;
        Stacks(); Fires(); Wrecks(); Puffs1(); Fly(); Zips(); Queue1(); Smoke.Frame(s, _t, _bt); Foam.Frame(s, _t, _bt); Trails.Frame(s, _t, _wind); Lamps.End(s); _tick = s.B.Tick; Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(c0).TotalMilliseconds;
    }
    public int ByEv; int _glow; int Sum1() => Smoke.Born + Foam.Born + _late.Count + _glow + _sfh + _zh;      // 这一帧的事件引出了多少东西（自检用；箭、曳光两个圈转回头时可能是负的）
    Vector3 _jump; bool _seen0;
    public void Unload(SeaStage s) { if (!Ready) return; Ready = false; FreeBodies(); Trails.Free(); Foam.Free(); Lamps.Free(); Smoke.Free(); }

    // 过一会儿才发生的：落回来的碎块溅起的水、断桅砸进海里。按画面时间
    // 白天太阳压着，火光照不亮多远；夜里一闪全船都白
    float _dusk = 1; void Glow(Vector3 p, Vector3 d, float s, float I, float t, float life = 0) { _glow++; Lamps.Flash(p, d, s, MathF.Min(I, 30) * _dusk, t, life: life); } void Lamp(int key, Vector3 p, float I, float r, Vector3 c, float t) => Lamps.Hold(key, p, I * _dusk * _dusk, r, c, t);
    readonly List<(float T, Action Do)> _late = []; void After(float dt, Action f) { if (_late.Count < 400) _late.Add((_t + dt, f)); }
    void Queue1() { for (int i = _late.Count - 1; i >= 0; i--) if (_late[i].T <= _t) { var f = _late[i].Do; _late[i] = _late[^1]; _late.RemoveAt(_late.Count - 1); f(); } }

    AmmoDef Am(int id) => id >= 0 && (id < SeaC.AmmoBase ? id < PhysDb.Get.Ammo.Length : id - SeaC.AmmoBase < S.Db.Ammo.Length) ? S.Db.AmmoOf(id) : null; float Tnt(AmmoDef a) => a is { Burst: >= 0 } ? S.Db.BurstOf(a.Burst).W : 0; static float Mm(AmmoDef a) => a == null ? 0 : (a.Dc > 0 ? a.Dc : a.DRef) * 1000;
    void Quake(Vector3 p, float k, float far) { if (S.Rig == null) return; float d = p.DistanceTo(S.Eye); if (d < far) S.Rig.Shake = MathF.Min(1.4f, S.Rig.Shake + k * (1 - d / far)); }

    // 看不看得见一律先问 Show：看不见的敌人，火光、烟、响声都不漏
    void On(in Ev e)
    {
        if (!S.Show(e)) return; var P = S.Where(e); if (BangLog.Big(e.T)) _bang.Note(e, P);
        switch (e.T)
        {
            case EvT.Broadside: Side(e); break; case EvT.Gun: Gun(e, P); break; case EvT.Volley or EvT.Arrow: Small(e, P); break; case EvT.Ciws: Ciws(e, P); break;
            case EvT.Splash: Splash(e, P); break; case EvT.Ricochet: Skip(e, P); break; case EvT.Impact: if (e.F > 0) Dust(P, Mm(Am(e.C))); break; case EvT.Boom: Boom(P, e.F, Am(e.A)); break; case EvT.Airburst: Air(P, e.F, Am(e.A)); break; case EvT.UnderBoom: Deep(P, e.F, e.G); break; case EvT.ChargeBlow: Deep(P, e.F, e.G); break; case EvT.MineBlow: Under(P, e.F, e.B, Ship(e.A)); break;
            case EvT.ShipHole: Hole(e, P, true); break; case EvT.HullHit: Hole(e, P, false); break; case EvT.ShipHurt: Hurt(e); break; case EvT.MountOut: MountOut(e, P); break; case EvT.MastFall: Mast(e, P); break; case EvT.SailTear: break; case EvT.OarShear: Oars(e, P); break; case EvT.EngineOut: if (e.B == 0 && Ship(e.A) >= 0) _k[e.A].Steam = _bt + 25; break;
            case EvT.DeckHit: if ((uint)e.A < _k.Length) _k[e.A].Found = false; break;
            case EvT.Fire: Lit(e); break; case EvT.FireOut: if (Eye(P) < 3000) for (int i = 0; i < Few(5); i++) Smoke.Add(P + Rv(2.5f) + new Vector3(0, 1, 0), new Vector3(C() * 2, 2 + 2 * R(), C() * 2) + Lead(Ship(e.A)), 7 + 6 * R(), .8f, 4 + 3 * R(), Smog.White, .42f, _t + .5f * R()); break; case EvT.Magazine: Magazine(e, P); break; case EvT.Breakup or EvT.Split: Breakup(e); break; case EvT.Planks: Rip(e, P); break; case EvT.Sinking: Founder(e); break; case EvT.Scuttle: Scuttle(e); break; case EvT.Sunk: break; case EvT.Ram: Ram(P, e.F, e.G, Ship(e.B)); break; case EvT.Bump: Ram(P, e.F * .4f, 0, -1); break; case EvT.Aground: Ground(e, P); break;
            case EvT.TorpGo: TorpGo(e, P); break; case EvT.TorpHit: Under(P, e.F, e.B, Ship(e.A)); break; case EvT.TorpDud: if (e.A >= 0) Smoke.Spout(new Vector3(P.X, 0, P.Z), 3, .8f, .7f, _t); break; case EvT.MineLay: Drop(P, 2.4f, .8f); break; case EvT.ChargeGo: ChargeGo(e, P); break; case EvT.Dive or EvT.Surface: Vent(e, P); break;
            case EvT.MslGo: MslGo(e, P); break; case EvT.MslHit: MslHit(e, P); break; case EvT.MslDead: MslDead(P); break; case EvT.MslMiss: if (P.Y < 25) Smoke.Spout(new Vector3(P.X, S.WaterY(P.X, P.Z), P.Z), 14, 2.4f, 1.7f, _t); break; case EvT.Chaff: Chaff(e); break;
            case EvT.CatShot: CatShot(e, P); break; case EvT.Trap: if (e.F > 0) Blaze(P, 1, default); break; case EvT.PlaneLost: PlaneLost(e, P); break; case EvT.Ditch: Drop(P, 7, 2.6f); for (int i = 0; i < 6; i++) Drops(P, 5, 1); break;
            case EvT.ManOver: if (Eye(P) < 700) Drop(new Vector3(P.X, 0, P.Z), 1.2f, .3f); break;
        }
    }
    int Ship(int i) => (uint)i < (uint)_k.Length ? i : -1;
}

// 刚才在哪儿炸过：画面和声音各记一份
public struct BangLog
{
    (Vector3 P, float T)[] _a; int _h; public BangLog() => _a = new (Vector3, float)[24];
    public void Note(in Ev e, Vector3 p) { _a[_h] = (p, e.Time); _h = (_h + 1) % _a.Length; }
    public static bool Big(EvT t) => t is EvT.Boom or EvT.UnderBoom or EvT.ChargeBlow or EvT.MineBlow or EvT.TorpHit or EvT.MslHit or EvT.Magazine;
    public readonly bool Told(in Ev e, Vector3 p) { foreach (var (q, t) in _a) if (t > 0 && MathF.Abs(e.Time - t) < .5f && p.DistanceSquaredTo(q) < 35 * 35) return true; return false; }
}
