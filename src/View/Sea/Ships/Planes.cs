using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 飞机、直升机、飞着的导弹、水里的鱼雷、水雷、深弹、落下来的炸弹。
// 停在甲板上的照船坐标摆在画出来的那条船上（SeaFleetView.Vis.At），船怎么摇它都不滑。起飞、降落那一刻两套坐标差的一点在半秒里慢慢抹平
public sealed partial class SeaPlanes : ISeaPart
{
    sealed class One { public Transform3D At, Off = Transform3D.Identity; public float OffK, Fold, Gear = 1, Rpm, Spin, Seed, Burn, Seen, Boost = 1; public bool Deck, Init, Fall, Vis; public short Def; public Vector3 Vel; public int Tick; }
    struct Chunk { public AirSet Of; public int Part; public Vector3 P, V, W, C; public Quaternion Q; public float T0, Burn, Seed, Life, Vt, Sink; public bool Wet, Whole; }
    readonly Dictionary<string, AirKind> _kinds = []; readonly Dictionary<string, AirSet> _sets = []; readonly Dictionary<int, One> _one = [], _msl = []; readonly List<Chunk> _bits = []; AirBones _bones; Discs _disc; float _last = -1, _pp, _t0, _t1, _t2; int _tick; SeaFleetView _ships; Rid _ball, _ballMat, _drum, _drumMat; Row16<ShipInst> _mines, _drums; readonly List<int> _dead = []; public int Drawn;

    // 这一仗里用得到的：各船带的飞机、它们的挂弹，船上的导弹、鱼雷
    static IEnumerable<string> Looks(SeaStage s)
    {
        var db = s.Db; IEnumerable<string> Msl(string k) => k != null && db.Msl.TryGetValue(k, out var m) && m.Look != null ? [m.Look] : [];
        yield return "torp"; yield return "tp46"; foreach (var t in s.Ships.Select(q => q.T).Distinct()) foreach (var a in t.Air) { if (!db.Plane.TryGetValue(a.Plane, out var d)) continue; if (d.Look != null) { yield return d.Look; if (AirModel.Of(d.Look) is { } m) foreach (var h in m.Hung) if (h != null) yield return h; } yield return "nbomb"; yield return "ntorp"; foreach (var k in Msl(d.Asm)) yield return k; foreach (var k in Msl(d.Aam)) yield return k; }
        foreach (var q in s.Ships) foreach (var m in q.H.Mounts) if (m.K is MountK.Rail or MountK.Vls or MountK.Sam && m.Def >= 0 && db.Msls[m.Def].Look is { } l) yield return l;
    }
    public void Prepare(SeaStage s) { var L = Looks(s).Distinct().ToArray(); var got = new AirKind[L.Length]; Parallel.For(0, L.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => got[i] = AirKind.Hold(L[i])); for (int i = 0; i < L.Length; i++) if (got[i] != null) _kinds[L[i]] = got[i]; }
    public void Load(SeaStage s)
    {
        _bones = new AirBones(); _disc = new Discs(s.Scenario); foreach (var (k, a) in _kinds) _sets[k] = new AirSet(a, _bones, s.Scenario); _ships = s.Part<SeaFleetView>();
        Rid Mat(bool drum) { var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Assets.Gd("sea_plane_mine").GetRid()); return m; } _ball = Ball(); _ballMat = Mat(false); _mines = new(_ball, _ballMat, s.Scenario, 16); _drum = Drum(); _drumMat = Mat(true); _drums = new(_drum, _drumMat, s.Scenario, 16);
    }
    // 触发水雷：一个球带八根触角；深弹：一只桶
    static Rid Ball() { var v = new List<Vector3>(); var n = new List<Vector3>(); var ix = new List<int>(); const int U = 20, W = 12; for (int j = 0; j <= W; j++) for (int i = 0; i <= U; i++) { var (st, ct) = MathF.SinCos(j * MathF.PI / W); var (sp, cp) = MathF.SinCos(i * MathF.Tau / U); var d = new Vector3(st * cp, ct, st * sp); v.Add(d * .5f); n.Add(d); } for (int j = 0; j < W; j++) for (int i = 0; i < U; i++) { int a = j * (U + 1) + i; ix.AddRange([a, a + 1, a + U + 1, a + 1, a + U + 2, a + U + 1]); } for (int h = 0; h < 9; h++) { float a = h * MathF.Tau / 5, e = h < 5 ? .55f : 1.15f; if (h >= 5) a = (h - 5) * MathF.PI / 2 + .3f; if (h == 8) e = MathF.PI / 2; var d = new Vector3(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e)); Stick(v, n, ix, d * .48f, d * .62f, .028f); } return FxMesh.Make([.. v], [.. ix], null, [.. n]); }
    static void Stick(List<Vector3> v, List<Vector3> n, List<int> ix, Vector3 a, Vector3 b, float r) { var f = (b - a).Normalized(); var x = (MathF.Abs(f.Y) < .9f ? Vector3.Up : Vector3.Right).Cross(f).Normalized(); var y = f.Cross(x); int k = v.Count; for (int i = 0; i <= 6; i++) { var (s, c) = MathF.SinCos(i * MathF.Tau / 6); var d = x * c + y * s; v.Add(a + d * r); v.Add(b + d * r); n.Add(d); n.Add(d); } for (int i = 0; i < 6; i++) { int q = k + i * 2; ix.AddRange([q, q + 1, q + 2, q + 2, q + 1, q + 3]); } int m = v.Count; v.Add(b + f * r * .6f); n.Add(f); for (int i = 0; i < 6; i++) ix.AddRange([k + i * 2 + 1, m, k + i * 2 + 3]); }
    static Rid Drum() { var v = new List<Vector3>(); var n = new List<Vector3>(); var ix = new List<int>(); Stick(v, n, ix, new(0, 0, -.35f), new(0, 0, .35f), .225f); return FxMesh.Make([.. v], [.. ix], null, [.. n]); }

    static float H1(float n) { float x = MathF.Sin(n * 91.7f) * 43758.5f; return x - MathF.Floor(x); }
    static float Flat(System.Numerics.Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
    static Basis Bas(float dir, float up, float left, float k = 1) => (new Basis(Vector3.Up, dir) * new Basis(Vector3.Right, -up) * new Basis(Vector3.Back, left)).Scaled(Vector3.One * k);
    static M34 M(in Transform3D t) { var b = t.Basis; return new M34 { Xx = b.X.X, Xy = b.X.Y, Xz = b.X.Z, Yx = b.Y.X, Yy = b.Y.Y, Yz = b.Y.Z, Zx = b.Z.X, Zy = b.Z.Y, Zz = b.Z.Z, Ox = t.Origin.X, Oy = t.Origin.Y, Oz = t.Origin.Z }; }
    int Tier(float ppm) => ppm > _t0 ? 0 : ppm > _t1 ? 1 : ppm > _t2 ? 2 : 3;
    AirSet Set(string look) => look != null && _sets.TryGetValue(look, out var a) ? a : null;

    public void Frame(SeaStage s)
    {
        float dt = _last < 0 ? 0 : Math.Clamp(s.T - _last, 0, 1); _last = s.T; _tick++; int q = s.Q.Level; _pp = s.Cam.GetViewport().GetVisibleRect().Size.Y / (2 * MathF.Tan(Mathf.DegToRad(s.Cam.Fov) / 2)); float k = q switch { 0 => 2.2f, 1 => 1.5f, 2 => 1, _ => .65f }; _t0 = 22 * k; _t1 = 7 * k; _t2 = 2.4f * k; _bones.Begin(s.Rain, s.Snow); _disc.Begin(); foreach (var a in _sets.Values) a.Begin(); _mines.N = _drums.N = 0; Drawn = 0; int me = 1 << s.TeamOf(s.Me);
        foreach (var e in s.Events) if (s.Show(e)) Happen(s, e);
        for (int i = 0; i < s.B.Planes.N; i++) { ref var b = ref s.B.Planes[i]; if (b.Dead) continue; int j = s.A.Planes.Find(b.Id); Fly(s, ref j >= 0 ? ref s.A.Planes[j] : ref b, ref b, dt, me); }
        for (int i = 0; i < s.B.Msls.N; i++) { ref var b = ref s.B.Msls[i]; if (b.Dead) continue; int j = s.A.Msls.Find(b.Id); Missile(s, ref j >= 0 ? ref s.A.Msls[j] : ref b, ref b, me); }
        for (int i = 0; i < s.B.Torps.N; i++) { ref var b = ref s.B.Torps[i]; if (b.Dead) continue; int j = s.A.Torps.Find(b.Id); Torpedo(s, ref j >= 0 ? ref s.A.Torps[j] : ref b, ref b, me); }
        for (int i = 0; i < s.B.Shots.N; i++) { ref var b = ref s.B.Shots[i]; if (b.Dead || b.Arm != Weap.Bomb || b.Wait > 0) continue; int j = s.A.Shots.Find(b.Id); var p = SeaStage.G(j >= 0 ? System.Numerics.Vector3.Lerp(s.A.Shots[j].P, b.P, s.Al) : b.P); if (p.DistanceTo(s.Eye) > 2600 * s.Fovk || !s.Mate(b.Fac) && !s.SeeAll && p.DistanceTo(s.Eye) > 6000) continue; Shell("nbomb", s, p, SeaStage.G(b.V), 1, b.Id); }
        for (int i = 0; i < s.B.Mines.N; i++) { ref var b = ref s.B.Mines[i]; if (b.Dead || !s.SeeAll && !s.Mate(b.Fac) && (b.Seen & me) == 0) continue; var p = SeaStage.G(b.P); if (p.DistanceTo(s.Eye) > 700 * s.Fovk || !s.Sees(p, 2)) continue; float w = s.T * .8f + b.Id; _mines.Add() = new ShipInst(new Transform3D(Bas(b.Id * 2.4f, MathF.Sin(w) * .06f, MathF.Cos(w * .8f) * .06f, .95f), p), new(0, H1(b.Id), 0, 0)); }
        for (int i = 0; i < s.B.Charges.N; i++) { ref var b = ref s.B.Charges[i]; if (b.Dead) continue; int j = s.A.Charges.Find(b.Id); var p = SeaStage.G(j >= 0 ? System.Numerics.Vector3.Lerp(s.A.Charges[j].P, b.P, s.Al) : b.P); if (p.DistanceTo(s.Eye) > 900 * s.Fovk || !s.Sees(p, 2)) continue; float w = b.Wet ? s.T * .6f : s.T * 3; _drums.Add() = new ShipInst(new Transform3D(Bas(b.Id * 1.7f, w + b.Id, 0, b.Contact ? .5f : 1), p), new(1, H1(b.Id), 0, 0)); }
        Bits(s, dt); _dead.Clear(); foreach (var (id, o) in _one) if (o.Tick != _tick) _dead.Add(id); foreach (int id in _dead) { var o = _one[id]; _one.Remove(id); if (o.Fall && o.Vis) Smash(s, o); } _dead.Clear(); foreach (var (id, o) in _msl) if (o.Tick != _tick) _dead.Add(id); foreach (int id in _dead) _msl.Remove(id);
        _bones.Flush(); foreach (var a in _sets.Values) a.Flush(); _disc.Flush(); _mines.Flush(); _drums.Flush();
    }

    // 一架飞机这一刻在哪、零件什么样
    void Fly(SeaStage s, ref Craft a, ref Craft b, float dt, int me)
    {
        var d = s.Db.Planes[b.Def]; var set = Set(d.Look); if (set == null) return; var m = set.K.M; if (!_one.TryGetValue(b.Id, out var o)) _one[b.Id] = o = new One { Seed = H1(b.Id * .37f + .21f), Seen = s.T }; o.Tick = _tick;
        bool deck = b.S is PlaneS.Deck or PlaneS.Taxi && b.Home >= 0, same = a.S is PlaneS.Deck or PlaneS.Taxi == deck && a.Home == b.Home; Transform3D t; if (deck)
        {
            var p = same ? System.Numerics.Vector3.Lerp(a.DeckP, b.DeckP, s.Al) : b.DeckP; float dir = same ? a.DeckDir + M0.Wrap(b.DeckDir - a.DeckDir) * s.Al : b.DeckDir; float tail = b.S == PlaneS.Taxi && b.Leg == 2 ? Math.Clamp((b.Aim.Y - 18) / 14, 0, 1) : 0; float sit = m.Sit * (1 - tail); // 滑跑快了尾巴抬起来
            // 新上平台的飞机可能只在后一帧里有，仍须紧贴前后帧之间的台面。
            if (b.Cell is <= -1 and > -20 && s.Ships[b.Home].H.Fly is { } fly)
            {
                if (b.Cell <= -2) p.Y = fly.Y - SeaFleetView.LiftDepth(s, b.Home, -2 - b.Cell);
                if (b.S == PlaneS.Deck || b.Leg is 0 or 6 or 7) p.Z += fly.LiftOffset(d.Look, p.X, p.Z);
            }
            var attitude = Bas(dir, sit, 0); var stand = Vector3.Up * m.SitUp;
            if (s.Ships[b.Home].H.Fly is { Ski: true } ramp && b.Cell is not (<= -2 and > -20))
            {
                // 用插值后的位置重新求坡度，将机身和起落架的离地偏移一起绕舰体横轴转。
                float rise = ramp.RampRise(p.X, p.Z, out float slope);
                if (slope > 0)
                {
                    p.Y = ramp.Y + rise;
                    var tilt = new Basis(Vector3.Right, -MathF.Atan(slope));
                    attitude = tilt * attitude; stand = tilt * stand;
                }
            }
            t = Home(s, b.Home) * new Transform3D(attitude, SeaStage.G(p) + stand);
        }
        else { var p = same ? System.Numerics.Vector3.Lerp(a.P, b.P, s.Al) : b.P; float k = same ? s.Al : 1, dir = a.Dir + M0.Wrap(b.Dir - a.Dir) * k, up = a.Pitch + M0.Wrap(b.Pitch - a.Pitch) * k, bank = a.Bank + M0.Wrap(b.Bank - a.Bank) * k; if (b.S == PlaneS.Fall) { up = b.Pitch; } float w = d.Heli ? .02f : .012f; t = new Transform3D(Bas(dir + w * MathF.Sin(s.T * .7f + o.Seed * 30), up + w * MathF.Sin(s.T * .9f + o.Seed * 17) + (d.Heli ? 0 : Math.Clamp((d.VStall * 1.6f - Flat(b.V)) * .004f, 0, .16f)), -bank + w * MathF.Sin(s.T * 1.1f + o.Seed * 9)), SeaStage.G(p)); }
        if (o.Init && o.Deck != deck) { var was = o.At; was.Origin += o.Vel * dt; if (was.Origin.DistanceTo(t.Origin) < 25) { o.Off = new Transform3D(was.Basis * t.Basis.Inverse(), was.Origin - t.Origin); o.OffK = 1; } } if (o.OffK > 0) { o.OffK = MathF.Max(0, o.OffK - dt * (deck ? 2.2f : .9f)); float e = o.OffK * o.OffK * (3 - 2 * o.OffK); t = new Transform3D(new Basis(Quaternion.Identity.Slerp(o.Off.Basis.Orthonormalized().GetRotationQuaternion(), e)) * t.Basis, t.Origin + o.Off.Origin * e); }
        if (dt > 0 && o.Init) o.Vel += ((t.Origin - o.At.Origin) / dt - o.Vel) * MathF.Min(1, dt * 8); o.At = t; o.Deck = deck; o.Fall = b.S == PlaneS.Fall; o.Def = b.Def; o.Vis = true;
        // 折翼、起落架、转速
        bool spread = !deck || b.S == PlaneS.Taxi && b.Leg is 1 or 2 or 3 or 9; float fold = m.FoldMode == 4 ? deck && !spread ? 1 : Math.Clamp((Flat(b.V) - 190) / 130, 0, 1) : spread ? 0 : 1; float gear = deck || b.S == PlaneS.Land || b.S == PlaneS.Climb && b.T < 6 ? 1 : 0; bool run = b.S == PlaneS.Taxi && b.Leg != 7 || !deck; float rpm = b.S == PlaneS.Fall ? .15f : run ? 1 : 0;
        if (!o.Init) { o.Init = true; o.Fold = fold; o.Gear = gear; o.Rpm = rpm; } float st = MathF.Max(dt, 0); o.Fold += Math.Clamp(fold - o.Fold, -st / 5, st / 5); o.Gear += Math.Clamp(gear - o.Gear, -st / 3, st / 2.2f); o.Rpm += Math.Clamp(rpm - o.Rpm, -st / 9, st / 5); o.Spin += st * o.Rpm; o.Burn += ((b.S == PlaneS.Fall ? .55f : b.Smoke ? .22f : 0) - o.Burn) * MathF.Min(1, st * .8f);
        if (deck ? !s.Seen[b.Home] || !(_ships?[b.Home].Draw ?? true) && t.Origin.DistanceTo(s.Eye) > 600 : !s.SeeAll && !s.Mate(b.Fac) && (b.Seen & me) == 0) { o.Vis = false; return; }
        float dist = MathF.Max(1, t.Origin.DistanceTo(s.Eye)), ppm = _pp / dist; if (ppm * MathF.Max(d.Span, m.Len) < 1.2f) return; bool see = s.Sees(t.Origin, set.K.R), shade = dist < s.ShadowFar && (deck || t.Origin.Y < 200); if (!see && !shade) return; Drawn++;
        int bo = _bones.Take(set.K.Bones); var B = _bones.At(bo, set.K.Bones); bool wings = o.Fold > .5f; if (o.Fold > .001f && m.Folds) for (int w = 0; w < 2; w++) B[AirKind.WingL + w] = M(Wing(m, w == 0 ? 1 : -1, o.Fold));
        if (!m.GearFixed && m.HasGear) { float g = o.Gear; B[AirKind.Gear] = g < .02f ? default : new M34 { Xx = 1, Yy = g, Zz = 1, Oy = (1 - g) * -.35f }; } bool folded = d.Heli && wings; if (!folded) B[AirKind.Folded] = default; float sp = o.Spin * MathF.Tau;
        for (int i = 0; i < m.Props.Length; i++) { var c = SeaStage.G(m.Props[i].P); float an = sp * (o.Rpm > .5f ? 19 : 8) + o.Seed * 9 + i; bool fast = o.Rpm > .55f; if (fast && ppm > .5f) { B[AirKind.Prop + i] = default; _disc.Put(M(t) * M34.At(c.X, c.Y, c.Z + .06f), m.Props[i].R, .30f, m.Props[i].N, an * .13f, 0); } else if (fast) B[AirKind.Prop + i] = default; else B[AirKind.Prop + i] = M(new Transform3D(new Basis(Vector3.Back, an), Vector3.Zero).Translated(c).TranslatedLocal(-c)); }
        for (int i = 0; i < m.Rotors.Length; i++) { ref var r = ref m.Rotors[i]; var c = SeaStage.G(r.P); if (folded) { B[set.K.Rotor + i] = default; continue; } float an = sp * 4.6f * r.Dir + o.Seed * 9 + i; B[set.K.Rotor + i] = M(new Transform3D(new Basis(Vector3.Up, an), Vector3.Zero).Translated(c).TranslatedLocal(-c)); if (o.Rpm > .2f && ppm > .4f) _disc.Put(M(t) * M34.At(c.X, c.Y, c.Z) * new M34 { Xx = 1, Zy = 1, Yz = 1 }, r.R, .16f * o.Rpm, 4, an, 1); }
        if (m.TailRotor is { } tr) { var c = SeaStage.G(tr.P); B[set.K.Tail] = M(new Transform3D(new Basis(Vector3.Right, sp * 21), Vector3.Zero).Translated(c).TranslatedLocal(-c)); if (o.Rpm > .3f && ppm > 2) _disc.Put(M(t) * M34.At(c.X, c.Y, c.Z) * new M34 { Zx = 1, Xz = 1, Yy = 1 }, tr.R, .4f * o.Rpm, 4, sp * 21, 1); }
        set.Add(t, new(bo, o.Burn, 0, o.Seed), Tier(ppm), s.Eye, shade); if (see && dist < 900 * s.Fovk && b.S != PlaneS.Fall) Stores(s, ref b, d, m, t, o, shade);
    }
    Transform3D Home(SeaStage s, int i) => _ships != null && _ships[i].K != null && _ships[i].Draw ? _ships[i].At : s.At[i];

    static Transform3D Wing(AirModel m, int side, float f)
    {
        if (m.FoldMode is 1 or 3) f = f * f * (3 - 2 * f);
        var (hp, ax, an) = m.Hinge(side, f); var p = SeaStage.G(hp); var r = new Basis(SeaStage.G(ax).Normalized(), an);
        return new Transform3D(r, p - r * p);
    }
    // 翼尖挂弹也要随折翼转动，否则飞机在升降机上时弹会浮在台面上方。
    void Stores(SeaStage s, ref Craft b, PlaneDef d, AirModel m, in Transform3D t, One o, bool shade)
    {
        if (b.Leg == 7 && b.S is PlaneS.Deck or PlaneS.Taxi) return;
        void Hang(string look, Vector3 at, float up, in Transform3D t0)
        {
            var k = Set(look); if (k == null) return; int bo = _bones.Take(k.K.Bones); float dist = t0.Origin.DistanceTo(s.Eye);
            var tp = m.Folds && o.Fold > .001f && MathF.Abs(at.X) > MathF.Abs(m.FoldP.X) ? t0 * Wing(m, MathF.Sign(at.X), o.Fold) : t0;
            k.Add(tp * new Transform3D(Basis.Identity, at - Vector3.Up * k.K.M.Hi.Y * .55f), new(bo, 0, 0, o.Seed + up), Math.Max(1, Tier(_pp / MathF.Max(1, dist))), s.Eye, shade && dist < 200);
        }
        int aam = b.A1 + b.A2, n = 0; for (int i = 0; i < m.Aam.Length && n < aam; i++) { var p = SeaStage.G(m.Aam[i]); string l = i < m.Hung.Length ? m.Hung[i] : null; Hang(l, p, .1f, t); n++; if (p.X != 0 && n < aam) { Hang(l, new(-p.X, p.Y, p.Z), .2f, t); n++; } }
        if (b.Load <= 0) return; if (d.Asm != null && s.Db.Msl.TryGetValue(d.Asm, out var am)) { n = 0; for (int i = 0; i < m.Bombs.Length && n < b.Load; i++) { var p = SeaStage.G(m.Bombs[i]); Hang(am.Look, p, .3f, t); n++; if (p.X != 0 && n < b.Load) { Hang(am.Look, new(-p.X, p.Y, p.Z), .4f, t); n++; } } if (m.Bombs.Length == 0) Hang(am.Look, SeaStage.G(m.Hang), .3f, t); return; }
        if (b.Role == 2 || d.Heli && d.Torp != null) Hang(d.Heli ? "tp46" : "ntorp", d.Heli && m.Bombs.Length > 0 ? SeaStage.G(m.Bombs[0]) : SeaStage.G(m.Hang), .3f, t); else if (m.Bombs.Length > 0) { n = 0; for (int i = 0; i < m.Bombs.Length && n < b.Load; i++) { var p = SeaStage.G(m.Bombs[i]); Hang("nbomb", p, .3f, t); n++; if (p.X != 0 && n < b.Load) { Hang("nbomb", new(-p.X, p.Y, p.Z), .4f, t); n++; } } } else Hang("nbomb", SeaStage.G(m.Hang), .3f, t);
    }

    void Missile(SeaStage s, ref Msl a, ref Msl b, int me)
    {
        var d = s.Db.Msls[b.Def]; var set = Set(d.Look); if (set == null) return; var m = set.K.M; if (!_msl.TryGetValue(b.Id, out var o)) _msl[b.Id] = o = new One { Seed = H1(b.Id * .53f), Boost = b.Stage == 0 ? 1 : 0 }; o.Tick = _tick; var v = SeaStage.G(b.V); var p = SeaStage.G(System.Numerics.Vector3.Lerp(a.P, b.P, s.Al)); if (v.LengthSquared() < .01f) v = Vector3.Up;
        var va = SeaStage.G(System.Numerics.Vector3.Lerp(a.V, b.V, s.Al)); if (va.LengthSquared() > 1) v = va; float dir = MathF.Atan2(v.X, v.Z), up = MathF.Atan2(v.Y, new Vector2(v.X, v.Z).Length()); var t = new Transform3D(Bas(dir, up, d.Sam ? s.T * 1.5f : 0), p); bool vis = s.SeeAll || s.Mate(b.Fac) || (b.Seen & me) != 0; bool boost = m.HasBoost && b.Stage == 0 && b.T < MathF.Max(2, d.Burn); if (o.Boost > 0 && !boost && m.HasBoost) { o.Boost = 0; if (vis) Break(s, set, AirKind.Boost, t, v * .85f, 0, o.Seed, 40, new(0, 0, -m.BodyLen * .5f)); } if (!vis) return;
        float dist = MathF.Max(1, p.DistanceTo(s.Eye)), ppm = _pp / dist; if (ppm * m.Len < .9f || !s.Sees(p, m.Len)) return; if (!boost && m.HasBoost) t.Origin -= t.Basis.Z * m.Mid; int bo = _bones.Take(set.K.Bones); if (!boost) _bones.At(bo, set.K.Bones)[AirKind.Boost] = default; set.Add(t, new(bo, 0, 0, o.Seed), Tier(ppm * .4f), s.Eye, dist < 300); Drawn++;
    }
    void Torpedo(SeaStage s, ref Torp a, ref Torp b, int me)
    {
        if (!s.SeeAll && !s.Mate(b.Fac) && (b.Seen & me) == 0) return; var d = s.Db.Torps[b.Def]; bool lite = d.Dia is > 0 and < .4f; var set = Set(lite ? "tp46" : "torp"); if (set == null) return; var p = SeaStage.G(System.Numerics.Vector3.Lerp(a.P, b.P, s.Al)); if (p.DistanceTo(s.Eye) > 1500 * s.Fovk || !s.Sees(p, 6)) return; float dir = a.Dir + M0.Wrap(b.Dir - a.Dir) * s.Al, up = b.P.Y > .5f ? MathF.Atan2(b.V.Y, MathF.Max(1, Flat(b.V))) : 0, k = d.Dia > 0 ? d.Dia / (lite ? .324f : .533f) : 1; Put(set, s, new Transform3D(Bas(dir, up, 0, k), p), b.Id);
    }
    void Shell(string look, SeaStage s, Vector3 p, Vector3 v, float k, int id) { var set = Set(look); if (set != null && s.Sees(p, 3)) Put(set, s, new Transform3D(Bas(MathF.Atan2(v.X, v.Z), MathF.Atan2(v.Y, new Vector2(v.X, v.Z).Length()), 0, k), p), id); }
    void Put(AirSet set, SeaStage s, in Transform3D t, int id) { int bo = _bones.Take(set.K.Bones); set.Add(t, new(bo, 0, 0, H1(id * .71f)), Tier(_pp / MathF.Max(1, t.Origin.DistanceTo(s.Eye)) * .4f), s.Eye, false); Drawn++; }

    // ---------- 打散的、栽进海里的 ----------
    // 迫降的整架浮一阵再沉；在甲板上炸了的、栽进海里的碎成几块
    void Happen(SeaStage s, in Ev e)
    {
        if (e.T is not (EvT.PlaneLost or EvT.Ditch) || !_one.TryGetValue(e.B, out var o) || !o.Init) return; if (o.Deck) { o.Def = (short)e.C; Smash(s, o); }
    }
    void Smash(SeaStage s, One o)
    {
        var d = s.Db.Planes[o.Def]; var set = Set(d.Look); if (set == null) return; var m = set.K.M; var t = o.At; float sd = o.Seed; var v = o.Vel; if (!o.Deck && v.Length() < 62 && v.Y > -22) { Break(s, set, -1, t, v * .3f, .2f, sd, 75, Vector3.Zero, true); return; }
        v *= o.Deck ? .3f : .12f; for (int i = 0; i < 3; i++) if (i == 0 || m.Folds) Break(s, set, i, t, v + new Vector3((H1(sd + i) - .5f) * 14, 5 + 9 * H1(sd * 3 + i), (H1(sd * 7 + i) - .5f) * 14), .6f, sd + i, 55, new Vector3(i == 0 ? 0 : i == 1 ? d.Span * .32f : -d.Span * .32f, 0, 0));
    }
    // part −1 整架，0 机身，别的是那一件
    void Break(SeaStage s, AirSet of, int part, in Transform3D t, Vector3 v, float burn, float seed, float life, Vector3 c, bool whole = false) { if (_bits.Count > 160) _bits.RemoveAt(0); _bits.Add(new Chunk { Of = of, Part = part, P = t * c, C = c, V = v, Q = t.Basis.Orthonormalized().GetRotationQuaternion(), W = whole ? Vector3.Zero : new Vector3(H1(seed) - .5f, H1(seed + 1) - .5f, H1(seed + 2) - .5f) * 7, T0 = s.T, Burn = burn, Seed = seed, Life = life, Vt = part == 0 ? 60 : 26, Whole = whole }); }
    void Bits(SeaStage s, float dt)
    {
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var q = _bits[i]; float ago = s.T - q.T0; if (ago > q.Life || ago < -1) { _bits.RemoveAt(i); continue; }
            float wy = s.WaterY(q.P.X, q.P.Z); if (!q.Wet) { float r = dt; while (r > 0) { float e = MathF.Min(r, .05f); r -= e; float sp = q.V.Length(); q.V += (Vector3.Down * 9.81f - q.V * (9.81f * sp / (q.Vt * q.Vt))) * e; q.P += q.V * e; float w = q.W.Length(); if (w > .01f) q.Q = (new Quaternion(q.W / w, w * e) * q.Q).Normalized(); if (q.P.Y < wy) { q.Wet = true; q.V *= .15f; q.V.Y = 0; break; } } }
            else { q.V *= MathF.Exp(-dt * .8f); q.P += q.V * dt; q.W *= MathF.Exp(-dt * 2); float k = Math.Clamp((ago - q.Life * .35f) / (q.Life * .65f), 0, 1); q.Sink = k * k * 14 + (q.Whole ? .5f : .15f); q.P.Y = wy - q.Sink; var e = new Basis(q.Q).GetEuler(); var to = q.Whole ? new Quaternion(Vector3.Up, e.Y) * new Quaternion(Vector3.Right, .12f + k * 1.1f) : new Quaternion(Vector3.Up, e.Y) * new Quaternion(Vector3.Back, (q.Seed - .5f) * .7f + k * .8f); q.Q = q.Q.Slerp(to, MathF.Min(1, dt * .9f)).Normalized(); }
            _bits[i] = q; float dist = q.P.DistanceTo(s.Eye); if (dist > 4000 * s.Fovk || !s.Sees(q.P, q.Of.K.R)) continue; int n = q.Of.K.Bones, bo = _bones.Take(n); var B = _bones.At(bo, n); if (q.Part >= 0) { B.Clear(); if (q.Part == 0 && q.Of.K.M.Kind != "missile") { B[0] = M34.Id; if (!q.Of.K.M.Folds) B[1] = B[2] = M34.Id; } else B[q.Part] = M34.Id; } else { B[AirKind.Folded] = default; B[AirKind.Gear] = default; for (int p = 0; p < q.Of.K.M.Rotors.Length; p++) if (H1(q.Seed + p) > .5f) B[q.Of.K.Rotor + p] = default; }
            q.Of.Add(new Transform3D(new Basis(q.Q), q.P - new Basis(q.Q) * q.C), new(bo, q.Burn, 0, q.Seed), Math.Max(1, Tier(_pp / MathF.Max(1, dist))), s.Eye, false); Drawn++;
        }
    }
    // 自检用：画着的敌机里我方看不见的有几架；停在甲板上的离它该在的位置最远差几米
    public int Leaks(SeaStage s) { int n = 0, me = 1 << s.TeamOf(s.Me); foreach (var (id, o) in _one) { int k = s.B.Planes.Find(id); if (k < 0 || !o.Vis || s.SeeAll) continue; ref var p = ref s.B.Planes[k]; if (!s.Mate(p.Fac) && (o.Deck ? !s.Seen[p.Home] : (p.Seen & me) == 0)) n++; } return n; }
    public (int n, float worst) Slip(SeaStage s) { int n = 0; float w = 0; foreach (var (id, o) in _one) { int k = s.B.Planes.Find(id), a = s.A.Planes.Find(id); if (k < 0 || a < 0 || !o.Deck || !o.Vis || o.OffK > 0) continue; ref var p = ref s.B.Planes[k]; ref var q = ref s.A.Planes[a]; if (p.S != PlaneS.Deck || q.S != PlaneS.Deck || p.Home != q.Home || (p.DeckP - q.DeckP).LengthSquared() > 1e-6f) continue; var x = Home(s, p.Home).AffineInverse() * o.At.Origin; float shift = p.Cell is <= -1 and > -20 && s.Ships[p.Home].H.Fly is { } f ? f.LiftOffset(s.Db.Planes[p.Def].Look, p.DeckP.X, p.DeckP.Z) : 0; n++; w = MathF.Max(w, new Vector2(x.X - p.DeckP.X, x.Z - p.DeckP.Z - shift).Length()); } return (n, w); }
    public void Unload(SeaStage s) { foreach (var a in _sets.Values) a.Free(); _sets.Clear(); _kinds.Clear(); _bones?.Free(); _disc?.Free(); _mines?.Free(); _drums?.Free(); foreach (var r in new[] { _ball, _ballMat, _drum, _drumMat }) if (r.IsValid) RenderingServer.FreeRid(r); }
}
