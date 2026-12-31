using System;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 漂在水上的东西：打崩的船板、砍掉的桅杆、木桶、货箱，炸飞的炮塔和铁板，救生艇和木筏。
// 每一件只记怎么飞出来的，这会儿在哪是按时间直接算出来的，所以晚开画面、暂停、倒回都对得上
public sealed partial class SeaWreck : ISeaPart
{
    public enum Bit : byte { Plank, Spar, Barrel, Crate, Plate, Boat, Carley, Turret, Dome, Count }
    struct W { public Vector3 P, V, W0, S; public float T0, Th, Life, Seed, Char; public Bit K; public bool Sinks; } // P V 起点和初速；S 三个方向的大小；Th 从出发到落水几秒；Sinks 落水就沉
    readonly Row16<ShipInst>[] _b = new Row16<ShipInst>[(int)Bit.Count]; readonly Rid[] _mesh = new Rid[(int)Bit.Count]; Rid _mat; readonly List<W> _w = []; readonly List<(float t, int ship, int mast)> _later = []; readonly HashSet<int> _gone = []; int _cap; static readonly Aabb Big = new(-90000, -4000, -90000, 180000, 8000, 180000);
    public int Pieces => _w.Count; public int Shown;

    public void Prepare(SeaStage s) { }
    public void Load(SeaStage s)
    {
        _cap = s.Q.Level switch { 0 => 260, 1 => 660, 2 => 1400, _ => 2400 }; _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, Assets.Gd("sea_ship_wreck").GetRid());
        for (int i = 0; i < _b.Length; i++) { _mesh[i] = Shape((Bit)i); _b[i] = new Row16<ShipInst>(_mesh[i], _mat, s.Scenario, 32, Big); if (s.Q.Level > 0 && i is not (int)Bit.Plate) RenderingServer.InstanceGeometrySetCastShadowsSetting(_b[i].Ins, RenderingServer.ShadowCastingSetting.On); }
        foreach (var e in s.Past) Hear(s, e, true); for (int i = 0; i < s.Ships.Length; i++) if (s.B.S[i].S == SState.Sunk && !_gone.Contains(i)) Field(s, i, new Vector3(s.B.S[i].P.X, 0, s.B.S[i].P.Z), s.T - 60);
    }
    public void Unload(SeaStage s) { foreach (var b in _b) b?.Free(); foreach (var m in _mesh) if (m.IsValid) RenderingServer.FreeRid(m); if (_mat.IsValid) RenderingServer.FreeRid(_mat); _w.Clear(); }
    static float H1(float n) { float x = MathF.Sin(n * 127.1f + 3.7f) * 43758.547f; return x - MathF.Floor(x); }
    static float H2(float n) => H1(n) * 2 - 1;

    void Hear(SeaStage s, in Ev e, bool past)
    {
        if ((uint)e.A >= (uint)s.Ships.Length || !past && !s.Show(e)) return; var q = s.Ships[e.A]; var h = q.H; bool wood = q.T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite; switch (e.T)
        {
            case EvT.ShipHole when !past: { float cal = e.F * .001f; if (cal < .06f) return; var at = s.At[e.A]; var d = at.Basis * -SeaStage.G(e.V); if (d.LengthSquared() < 1e-6f) return; d = d.Normalized(); int n = wood ? Math.Clamp((int)(cal * 18), 1, 4) : e.G > 5 ? 2 : 0; float sd = e.P.X * 3.1f + e.P.Z * 7.7f + e.Time; for (int i = 0; i < n; i++) { var v = d * (3 + 8 * H1(sd + i)) + new Vector3(H2(sd + i * 3), 1 + 2 * H1(sd + i * 5), H2(sd + i * 7)) * 3; Add(s, wood ? Bit.Plank : Bit.Plate, at * SeaStage.G(e.P), v, wood ? new(.10f + .2f * H1(sd + 2 + i), .05f, .4f + 1.3f * H1(sd + 4 + i)) : new(.4f + cal, .02f, .3f + cal * 1.5f), sd + i, e.Time, e.G > .3f ? .6f : .05f, 200, !wood); } break; }
            case EvT.Planks when !past: { var at = s.At[e.A]; var d = at.Basis * -SeaStage.G(e.V); d = d.LengthSquared() < 1e-6f ? at.Basis.X * MathF.Sign(e.P.X) : d.Normalized(); int n = Math.Clamp((int)(e.F * MathF.Sqrt(e.G) * 5), 2, 16); float sd = e.P.X * 5.3f + e.P.Z * 3.9f + e.Time * 1.7f; for (int i = 0; i < n; i++) Add(s, Bit.Plank, at * (SeaStage.G(e.P) + new Vector3(0, H2(sd + i * 11) * e.G * .5f, H2(sd + i * 13) * e.F * .4f)), d * (2 + 7 * H1(sd + i)) + new Vector3(H2(sd + i * 3) * 2, 1 + 3 * H1(sd + i * 5), H2(sd + i * 7) * 2), new(.08f + .18f * H1(sd + 2 + i), .035f + .03f * H1(sd + 6 + i), .3f + MathF.Min(2.6f, e.F) * H1(sd + 4 + i)), sd + i, e.Time, .03f, 420, false); break; }
            case EvT.MastFall: if ((uint)e.B < s.Ships[e.A].H.Masts.Length && !s.B.Masts[s.B.MastAt[e.A] + e.B].Equals(default(MastS)) && e.C > 0) _later.Add((e.Time + 75, e.A, e.B)); break;
            case EvT.MountOut when e.C == (int)MState.Gone && !past && e.B >= 0 && e.B < h.Mounts.Length: { ref readonly var d = ref h.Mounts[e.B]; if (d.K is not (MountK.Turret or MountK.Open or MountK.Casemate)) break; float k = d.Gun >= 0 ? Math.Clamp(s.Db.Guns[d.Gun].Cal * .001f / .38f, .15f, 1.25f) : .4f, sd = e.A * 3.3f + e.B; Add(s, Bit.Turret, s.At[e.A] * SeaStage.G(d.P), new(H2(sd) * 9, 14 + 12 * H1(sd + 1), H2(sd + 2) * 9), Vector3.One * k, sd, e.Time, .8f, 5, true); for (int i = 0; i < 10; i++) Add(s, Bit.Plate, s.At[e.A] * SeaStage.G(d.P), new(H2(sd + i) * 22, 10 + 26 * H1(sd + i * 2 + 1), H2(sd + i * 3 + 2) * 22), new(.4f + 1.5f * H1(sd + i * 5), .04f, .4f + 2 * H1(sd + i * 7)), sd + i, e.Time, .8f, 5, true); break; }
            case EvT.Breakup or EvT.Split:
                // 断裂事件给的是世界坐标。切换画质或中途打开战斗时，仍能按断裂时刻还原水面上的残片。
                if ((!past || s.Show(e)) && s.T - e.Time < (wood ? 600 : 8)) Fracture(s, e, h, wood);
                break;
            case EvT.Magazine when !past:
                {
                    var c = SeaStage.G(e.P); if (c.LengthSquared() < 1) c = s.At[e.A].Origin; int n = Math.Clamp((int)(h.L * .5f), 14, 110); float sd = e.A * 13.7f + e.Time; for (int i = 0; i < n; i++) { float a = H1(sd + i) * MathF.Tau, r = 6 + 34 * H1(sd + i * 3 + 1); bool pl = wood ? i % 7 != 0 : i % 3 == 0; Add(s, wood && i % 9 == 4 ? Bit.Spar : pl ? Bit.Plank : Bit.Plate, c + Vector3.Up * 2, new(MathF.Sin(a) * r, 14 + 42 * H1(sd + i * 7 + 2), MathF.Cos(a) * r), pl ? new(.2f + .25f * H1(sd + i * 9), .07f, .8f + 3 * H1(sd + i * 11)) : new(.6f + 2.6f * H1(sd + i * 13), .05f, .8f + 3.4f * H1(sd + i * 15)), sd + i, e.Time, .75f, pl ? 700 : 6, !pl); }
                    break;
                }
            case EvT.Sunk: if (_gone.Add(e.A)) Field(s, e.A, SeaStage.G(e.P), e.Time); break;
        }
    }
    // 断面上脱落的船板、肋条和钢板。按横截面和板厚取尺寸，初速低于弹药库爆炸，落点贴近断口。
    void Fracture(SeaStage s, in Ev e, HullDef h, bool wood)
    {
        var at = s.At[e.A]; var p = SeaStage.G(e.P);
        float z = e.F * h.L * .5f, width = Math.Clamp(h.ShapeAt(z, 0), h.B * .15f, h.B * .55f);
        float seed = e.A * 31.3f + e.Time * 2.7f, scale = Math.Clamp(MathF.Sqrt(h.Dep * .5f), .5f, 2);
        int count = Math.Clamp((int)((wood ? 9 : 4) * MathF.Sqrt(width * h.Dep)), 8, 48);
        for (int i = 0; i < count; i++)
        {
            float k = seed + i * 19.1f, side = (i & 1) == 0 ? 1 : -1, u = H1(k), len = MathF.Min(h.L * .16f, scale * (.7f + 2.6f * u));
            var start = p + at.Basis * new Vector3(side * width * (.36f + .64f * H1(k + 1)), MathF.Max(.3f, h.Fb * H1(k + 2)), H2(k + 3) * .45f);
            var speed = at.Basis * new Vector3(side * (1 + 4 * H1(k + 4)), 1.2f + 4 * H1(k + 5), H2(k + 6) * 3) * (1.1f - u * .45f);
            if (wood)
            {
                bool rib = i % 5 == 2;
                float t = Math.Clamp(h.Skin, .05f, .18f) * (.75f + .45f * H1(k + 7));
                var size = rib ? new Vector3(t * 1.6f, t * 1.6f, len * 1.2f) : new Vector3(.11f + .29f * H1(k + 8), t, len);
                Add(s, rib ? Bit.Spar : Bit.Plank, start, speed, size, k, e.Time, .06f + .18f * H1(k + 9), 720, false);
            }
            else Add(s, Bit.Plate, start, speed, new(.3f + .7f * scale * H1(k + 7), .04f, len), k, e.Time, .46f, 6, true);
        }
    }
    // 船没顶以后，底下陆续浮上来的东西
    void Field(SeaStage s, int id, Vector3 c, float t0)
    {
        _gone.Add(id); var q = s.Ships[id]; var h = q.H; bool wood = q.T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite; int n = Math.Clamp((int)(h.L * (wood ? 1.7f : .42f)), 8, wood ? 120 : 90); if (s.Q.Level == 0) n /= 3; else if (s.Q.Level == 1) n = n * 2 / 3; float dir = s.Ships[id].Id * 1.3f; if ((uint)id < (uint)s.At.Length) { var z = s.At[id].Basis.Z; dir = MathF.Atan2(z.X, z.Z); }
        var (sn, cs) = MathF.SinCos(dir); for (int i = 0; i < n; i++)
        {
            float sd = id * 31.7f + i * 2.3f, u = H2(sd) * h.L * .5f, w = H2(sd + 1) * (h.B * .6f + 9 * H1(sd + 5)); var p = new Vector3(c.X + sn * u + cs * w, -1, c.Z + cs * u - sn * w); float r = H1(sd + 7); var k = wood ? r < .62f ? Bit.Plank : r < .74f ? Bit.Spar : r < .9f ? Bit.Barrel : Bit.Crate : r < .55f ? Bit.Plank : r < .62f ? Bit.Spar : r < .82f ? Bit.Crate : Bit.Barrel;
            var sz = k switch { Bit.Plank => new Vector3(.22f + .3f * H1(sd + 11), .07f + .05f * H1(sd + 12), 1 + 4 * H1(sd + 13)), Bit.Spar => new Vector3(1, 1, 0) * (.10f + .14f * H1(sd + 11)) + new Vector3(0, 0, 3 + 9 * H1(sd + 13)), Bit.Barrel => Vector3.One * (.75f + .35f * H1(sd + 11)), _ => new Vector3(.6f + .6f * H1(sd + 11), .5f + .3f * H1(sd + 12), .7f + .7f * H1(sd + 13)) };
            _w.Add(new W { K = k, P = p, V = Vector3.Zero, S = sz, W0 = default, T0 = t0 + H1(sd + 17) * 50, Th = 0, Life = 1500 + 900 * H1(sd + 19), Seed = H1(sd + 21), Char = q.F.Why is Fate.Fire or Fate.Magazine ? .7f : .1f * H1(sd + 23) });
        }
    }
    void Add(SeaStage s, Bit k, Vector3 p, Vector3 v, Vector3 size, float seed, float t0, float ch, float life, bool sinks) { if (_w.Count > _cap * 1.3f) return; float g = 9.8f, th = (v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 2 * g * MathF.Max(0, p.Y)))) / g; _w.Add(new W { K = k, P = p, V = v, S = size, T0 = t0, Th = th, Life = sinks ? th + 1.5f : life * (.7f + .6f * H1(seed + 9)), Seed = H1(seed + 21), Char = ch, Sinks = sinks, W0 = new Vector3(H2(seed + 31), H2(seed + 32), H2(seed + 33)) * 6 }); }

    public void Frame(SeaStage s)
    {
        foreach (var e in s.Events) Hear(s, e, false); foreach (var b in _b) b.N = 0; Shown = 0; float now = s.T, px = s.Cam.GetViewport().GetVisibleRect().Size.Y / 2 * s.Fovk * 1.1f;
        for (int i = _later.Count - 1; i >= 0; i--)
        {
            // 拖够了，水手把索具砍断，桅漂到船后面去
            var (t, id, m) = _later[i]; if (now < t) continue; _later.RemoveAt(i); if (now - t > 900 || !s.Seen[id]) continue; var h = s.Ships[id].H; if (m >= h.Masts.Length || s.Ships[id].T.Hull is Hull0.Iron or Hull0.Steel) continue; ref readonly var d = ref h.Masts[m]; float len = MathF.Min(d.H * .7f, 28), side = MathF.Sin(s.B.Masts[s.B.MastAt[id] + m].Fall) >= 0 ? 1 : -1; var p = s.At[id] * new Vector3(side * (h.B * .5f + 4), 0, d.P.Z); p.Y = -.5f; _w.Add(new W { K = Bit.Spar, P = p, S = new(MathF.Max(.12f, d.Dia * .5f), MathF.Max(.12f, d.Dia * .5f), len), T0 = t, Life = 1200, Seed = H1(id * 3.1f + m), Char = .1f }); for (int k = 0; k < 2; k++) _w.Add(new W { K = Bit.Spar, P = p + new Vector3(H2(id + k) * 3, 0, H2(m + k + 9f) * 5), S = new(.13f, .13f, len * .55f), T0 = t, Life = 1100, Seed = H1(id * 5.1f + m + k), Char = .1f });
        }
        if (_w.Count > _cap) _w.RemoveRange(0, _w.Count - _cap); float wind = new Vector2(s.Wind.X, s.Wind.Z).Length(); for (int i = _w.Count - 1; i >= 0; i--)
        {
            ref var w = ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_w)[i]; float t = now - w.T0; if (t < 0) continue; if (t > w.Life) { _w.RemoveAt(i); continue; } float big = MathF.Max(w.S.X, w.S.Z) * (w.K is Bit.Turret ? 9 : 1), f = t - w.Th; Vector3 p; Basis q; if (f < 0)
            {
                p = w.P + w.V * t + new Vector3(0, -4.9f * t * t, 0); q = Basis.FromEuler(w.W0 * t); if (Far(p, big, out _)) continue;
            }
            else
            {
                float l = f < 1 ? f - f * f * .5f : .5f; p = w.P + new Vector3(w.V.X, 0, w.V.Z) * (w.Th + l * .5f) + new Vector3(s.Wind.X, 0, s.Wind.Z) * (.012f * f); if (Far(p, big, out float dist)) continue; float y = s.WaterY(p.X, p.Z); if (w.Sinks) { p.Y = y - f * (2 + 3 * f); q = Basis.FromEuler(w.W0 * (w.Th + f * .4f)); }
                else
                {
                    // 刚落水先往下一扎再浮起来，然后跟着浪面起伏；快到时候了慢慢泡透沉下去
                    float dip = -1.6f * MathF.Exp(-f * 1.1f) * MathF.Cos(f * 2.4f) * (w.Th > 0 ? 1 : .8f), end = MathF.Max(0, t - w.Life + 40) * .03f; p.Y = y + dip - end - w.S.Y * .12f; float yaw = w.Seed * MathF.Tau + f * .02f * (w.Seed - .5f), gx, gz; if (dist < 260) { gx = (s.WaterY(p.X + .8f, p.Z) - y) / .8f; gz = (s.WaterY(p.X, p.Z + .8f) - y) / .8f; } else { gx = .04f * MathF.Sin(now * .7f + w.Seed * 40); gz = .04f * MathF.Cos(now * .8f + w.Seed * 60); }
                    var up = new Vector3(-gx + .05f * MathF.Sin(now * 1.1f + w.Seed * 30), 1, -gz + .05f * MathF.Cos(now * 1.3f + w.Seed * 50)).Normalized(); var z = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)); z = (z - up * z.Dot(up)).Normalized(); q = new Basis(up.Cross(z), up, z); if (w.K == Bit.Barrel) q *= new Basis(Vector3.Forward, w.Seed * 9 + .3f * MathF.Sin(now * .9f + w.Seed * 20));
                }
            }
            q = new Basis(q.X * w.S.X, q.Y * w.S.Y, q.Z * w.S.Z); _b[(int)w.K].Add() = new ShipInst(new Transform3D(q, p), new(w.Seed, w.Char, f > 0 ? 1 : 0, 0)); Shown++;
        }
        bool Far(Vector3 p, float r, out float d) { d = p.DistanceTo(s.Eye); return r * px / MathF.Max(d, 1) < 1.1f || !s.Sees(p, r + 1); }
        int me = 1 << s.TeamOf(s.Me); for (int i = 0; i < s.B.Rafts.N; i++) { ref var q = ref s.B.Rafts[i]; if (q.K != 1 || q.Men <= 0) continue; int n = RaftPlan.Count(q); for (int j = 0; j < n; j++) { var t = RaftPlan.At(s, q, j, out var k, out float row); if (t.Origin.DistanceTo(s.Eye) > 5200 || !s.Sees(t.Origin, 6)) continue; _b[(int)k].Add() = new ShipInst(t, new(H1(q.Id * 1.7f + j), 0, 1, 0)); Shown++; if (k == Bit.Boat && row > 0 && t.Origin.DistanceTo(s.Eye) < 900) for (int o = 0; o < 6; o++) { float side = (o & 1) == 0 ? 1 : -1, ph = now * MathF.Tau * .42f + j, sw = .42f * MathF.Cos(ph), dp = .10f + .16f * MathF.Max(-.4f, -MathF.Sin(ph)); var dir = new Vector3(side * MathF.Cos(sw), -dp, MathF.Sin(sw)).Normalized(); var up = Vector3.Up; var x = up.Cross(dir).Normalized(); up = dir.Cross(x); _b[(int)Bit.Spar].Add() = new ShipInst(t * new Transform3D(new Basis(x * .035f, up * .035f, dir * 3.4f), new Vector3(side * 1.05f, .62f, (o / 2 - 1) * 1.5f + .3f) + dir * 1.1f), new(.3f + o * .05f, 0, .4f, 0)); } } }
        foreach (var b in _b) b.Flush();
    }

    // ---- 造型 ---- 大小都是一米左右的基本形，长短粗细由实例定；顶点色是底色，A 是粗糙度
    static Rid Shape(Bit k)
    {
        var P = new List<Vector3>(); var N = new List<Vector3>(); var C = new List<Color>(); var I = new List<int>(); var oak = new Color(.17f, .115f, .068f, .85f); var pale = new Color(.36f, .27f, .165f, .9f); var grey = new Color(.17f, .185f, .195f, .55f); var rust = new Color(.12f, .07f, .045f, .8f);
        void Tri(Vector3 a, Vector3 b, Vector3 c, Color q) { var n = (c - a).Cross(b - a).Normalized(); int o = P.Count; P.Add(a); P.Add(b); P.Add(c); for (int i = 0; i < 3; i++) { N.Add(n); C.Add(q); } I.Add(o); I.Add(o + 1); I.Add(o + 2); } void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color q) { Tri(a, b, c, q); Tri(a, c, d, q); }
        void Box(Vector3 lo, Vector3 hi, Color q) { Vector3 V(int i) => new((i & 1) != 0 ? hi.X : lo.X, (i & 2) != 0 ? hi.Y : lo.Y, (i & 4) != 0 ? hi.Z : lo.Z); foreach (var f in new[] { (0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5) }) Quad(V(f.Item1), V(f.Item2), V(f.Item3), V(f.Item4), q); }
        // 沿一圈圈截面放样；smooth 用圆的法线
        void Loft(Vector3[][] r, Func<int, int, Color> col, bool close) { int n = r[0].Length, o = P.Count; for (int i = 0; i < r.Length; i++) for (int j = 0; j < n; j++) { var a = r[i][close ? (j + 1) % n : Math.Min(j + 1, n - 1)] - r[i][close ? (j + n - 1) % n : Math.Max(j - 1, 0)]; var b = r[Math.Min(i + 1, r.Length - 1)][j] - r[Math.Max(i - 1, 0)][j]; P.Add(r[i][j]); N.Add(a.Cross(b).Normalized()); C.Add(col(i, j)); } int m = close ? n : n - 1; for (int i = 0; i + 1 < r.Length; i++) for (int j = 0; j < m; j++) { int a = o + i * n + j, b = o + i * n + (j + 1) % n, c = a + n, d = b + n; I.Add(a); I.Add(c); I.Add(b); I.Add(b); I.Add(c); I.Add(d); } }
        Vector3[] Ring(Vector3 c, float rx, float ry, int n) { var q = new Vector3[n]; for (int i = 0; i < n; i++) { var (s, d) = MathF.SinCos(i * MathF.Tau / n); q[i] = c + new Vector3(d * rx, s * ry, 0); } return q; }
        switch (k)
        {
            case Bit.Plank: { float[] zs = [-.5f, -.40f, -.33f, .34f, .42f, .5f], xs = [.12f, .8f, 1, 1, .7f, .1f], of = [-.3f, -.1f, 0, 0, .15f, .4f]; var L = new List<Vector3[]>(); for (int i = 0; i < 6; i++) { float w = xs[i] * .5f, x = of[i]; L.Add([new(x + w, -.5f, zs[i]), new(x + w, .5f, zs[i]), new(x - w, .5f, zs[i]), new(x - w, -.5f, zs[i])]); } for (int i = 0; i < 5; i++) for (int j = 0; j < 4; j++) Quad(L[i][j], L[i][(j + 1) & 3], L[i + 1][(j + 1) & 3], L[i + 1][j], i is 0 or 4 ? pale : j == 1 ? oak : oak * .85f + new Color(0, 0, 0, .13f)); break; }
            case Bit.Spar: { var r = new Vector3[7][]; float[] z = [-.5f, -.47f, -.3f, 0, .3f, .485f, .5f], w = [.55f, .95f, 1, 1, .85f, .62f, .1f]; for (int i = 0; i < 7; i++) r[i] = Ring(new(0, 0, z[i]), w[i], w[i], 9); Loft(r, (i, j) => i is 0 or 6 ? pale : new Color(.23f, .165f, .10f, .8f), true); break; }
            case Bit.Barrel: { float[] z = [-.42f, -.42f, -.36f, -.28f, 0, .28f, .36f, .42f, .42f], w = [.02f, .24f, .262f, .28f, .31f, .28f, .262f, .24f, .02f]; var r = new Vector3[9][]; for (int i = 0; i < 9; i++) r[i] = Ring(new(0, 0, z[i]), w[i], w[i], 14); Loft(r, (i, j) => i is 2 or 6 or 3 or 5 ? new Color(.05f, .05f, .052f, .6f) : (j & 1) == 0 ? oak : oak * 1.2f, true); break; }
            case Bit.Crate: { Box(new(-.5f, -.5f, -.5f), new(.5f, .5f, .5f), pale * .8f + new Color(0, 0, 0, .2f)); foreach (float z in new[] { -.42f, .42f }) { Box(new(-.52f, -.52f, z - .06f), new(.52f, .52f, z + .06f), pale); } Box(new(-.525f, -.06f, -.5f), new(.525f, .06f, .5f), pale); break; }
            case Bit.Plate: { float[] a = [0, .13f, .05f, .3f]; for (int i = 0; i < 3; i++) { float z0 = -.5f + i / 3f, z1 = z0 + 1 / 3f, y0 = a[i] * 6, y1 = a[i + 1] * 6, l0 = -.5f + .13f * i, l1 = l0 + .1f; Quad(new(l0, y0, z0), new(.5f, y0 * .5f, z0 + .05f), new(.5f - .06f * i, y1 * .6f, z1), new(l1, y1, z1), i == 1 ? grey : rust); } break; }
            case Bit.Turret:
                { Vector3 V(float x, float y, float z) => new(x, y, z); Vector3[] a = [V(3.6f, 0, 4.4f), V(-3.6f, 0, 4.4f), V(-4.6f, 0, -2.5f), V(-3, 0, -5.4f), V(3, 0, -5.4f), V(4.6f, 0, -2.5f)], b = [V(3.2f, 2.1f, 3.6f), V(-3.2f, 2.1f, 3.6f), V(-4.1f, 3.1f, -2.6f), V(-2.7f, 3.1f, -5), V(2.7f, 3.1f, -5), V(4.1f, 3.1f, -2.6f)]; for (int i = 0; i < 6; i++) Quad(a[i], b[i], b[(i + 1) % 6], a[(i + 1) % 6], grey); for (int i = 1; i < 5; i++) { Tri(b[0], b[i + 1], b[i], grey); Tri(a[0], a[i], a[i + 1], rust); } foreach (float x in new[] { -1.6f, 1.6f }) Loft([Ring(new(x, 1.3f, 4), .42f, .42f, 8), Ring(new(x, 1.7f, 9), .33f, .33f, 8), Ring(new(x, 2.1f, 15), .27f, .27f, 8)], (i, j) => grey * .8f + new Color(0, 0, 0, .15f), true); Loft([Ring(new(0, 0, 0), 3.2f, 3.2f, 14)], (i, j) => rust, true); break; }
            case Bit.Boat:
                {
                    // 两头尖的划桨艇：八米长，外壳、里壳、护舷、坐板、底板
                    const int NS = 17, NP = 13; var wh = new Color(.42f, .43f, .41f, .6f); Vector3 S(float u, float v, float t) { float a = MathF.Abs(u), b = (1.18f - t) * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(a, 2.5f)), .62f), ph = (v - .5f) * MathF.PI, y0 = -.36f + .62f * MathF.Pow(a, 4), y1 = .52f + .34f * a * a; float x = MathF.CopySign(MathF.Pow(MathF.Abs(MathF.Sin(ph)), .72f), ph) * b; return new(x, MathHelper(y0 + t, y1, 1 - MathF.Pow(MathF.Max(0, MathF.Cos(ph)), 1.15f)), u * (4.05f - t)); } static float MathHelper(float a, float b, float t) => a + (b - a) * t;
                    foreach (float t in new[] { 0f, .05f }) { var r = new Vector3[NS][]; for (int i = 0; i < NS; i++) { r[i] = new Vector3[NP]; float u = MathF.Sin((i / (NS - 1f) - .5f) * MathF.PI); for (int j = 0; j < NP; j++) r[i][t == 0 ? j : NP - 1 - j] = S(u, j / (NP - 1f), t); } Loft(r, (i, j) => t == 0 ? wh : pale * .75f + new Color(0, 0, 0, .2f), false); }
                    foreach (float e in new[] { 1f, -1f }) { var r = new Vector3[NS][]; for (int i = 0; i < NS; i++) { var c = S(MathF.Sin((i / (NS - 1f) - .5f) * MathF.PI), e > 0 ? 1 : 0, .02f); r[i] = [c + new Vector3(.05f, .03f, 0), c + new Vector3(-.05f, .03f, 0), c + new Vector3(-.05f, -.06f, 0), c + new Vector3(.05f, -.06f, 0)]; } Loft(r, (i, j) => oak, true); }
                    for (int i = -2; i <= 2; i++) { float z = i * 1.25f, w = S(z / 4.05f, 1, .06f).X; Box(new(-w, .30f, z - .13f), new(w, .345f, z + .13f), pale); } for (int i = -7; i < 7; i++) { float z = i * .42f, w = MathF.Max(.2f, S(z / 4.05f, .78f, .06f).X); Box(new(-w, .02f, z + .01f), new(w, .05f, z + .41f), pale * .7f + new Color(0, 0, 0, .27f)); } break;
                }
            case Bit.Carley or Bit.Dome:
                {
                    bool dm = k == Bit.Dome; const int NA = 28, NB = 9; var c0 = dm ? new Color(.02f, .02f, .022f, .6f) : new Color(.28f, .30f, .31f, .7f); float rx = dm ? 1.35f : .95f, rz = dm ? 1.35f : 1.65f, rt = dm ? .22f : .27f; var r = new Vector3[NA + 1][]; for (int i = 0; i <= NA; i++) { var (sn, cs) = MathF.SinCos(i * MathF.Tau / NA); float px = MathF.CopySign(MathF.Pow(MathF.Abs(cs), dm ? 1 : .7f), cs), pz = MathF.CopySign(MathF.Pow(MathF.Abs(sn), dm ? 1 : .7f), sn); var c = new Vector3(px * rx, .02f, pz * rz); var n = new Vector3(cs / rx, 0, sn / rz).Normalized(); r[i] = new Vector3[NB]; for (int j = 0; j < NB; j++) { var (a, b) = MathF.SinCos(j * MathF.Tau / NB); r[i][j] = c + n * (b * rt) + Vector3.Up * (a * rt); } } Loft(r, (i, j) => !dm && i % 7 == 3 ? pale : c0, true);
                    for (int i = -6; i <= 6; i++) { float x = i / 6.5f * rx, w = rz * MathF.Sqrt(MathF.Max(0, 1 - i * i / 42.25f)); Box(new(x - .05f, .0f, -w), new(x + .05f, .03f, w), dm ? c0 : pale * .7f + new Color(0, 0, 0, .27f)); } if (!dm) break; var q = new Vector3[6][]; for (int i = 0; i < 6; i++) { float a = i / 5f * MathF.PI / 2; q[i] = Ring(Vector3.Zero, MathF.Cos(a) * 1.35f + .02f, MathF.Cos(a) * 1.35f + .02f, 16); for (int j = 0; j < 16; j++) q[i][j] = new(q[i][j].X, .2f + MathF.Sin(a) * 1.0f, q[i][j].Y); } Loft(q, (i, j) => j is 3 or 4 ? c0 : new Color(.75f, .16f, .02f, .7f), true); break;
                }
        }
        return FxMesh.Make([.. P], [.. I], null, [.. N], [.. C]);
    }
}

// 一堆坐救生艇的人分在几条艇上、每条艇在哪：艇和人两处画，要对得上
static class RaftPlan
{
    public static int Count(in Raft q) => Math.Clamp((q.Men + 14) / 15, 1, 3);
    static float H(float n) { float x = MathF.Sin(n * 91.7f + 1.3f) * 43758.547f; return x - MathF.Floor(x); }
    public static Transform3D At(SeaStage s, in Raft q, int j, out SeaWreck.Bit kind, out float row)
    {
        string era = s.Setup.Fleets[Math.Min(q.Fac, s.Setup.Fleets.Count - 1)].Era; bool ww = era is "ww" or "w2", late = era.StartsWith('c'); kind = late ? SeaWreck.Bit.Dome : ww && H(q.Id * 3.1f + j) < .45f ? SeaWreck.Bit.Carley : SeaWreck.Bit.Boat; int at = s.A.Rafts.Find(q.Id); var P = SeaStage.G(at >= 0 ? System.Numerics.Vector3.Lerp(s.A.Rafts[at].P, q.P, s.Al) : q.P); row = kind == SeaWreck.Bit.Boat && q.V.LengthSquared() > .2f ? 1 : 0;
        { /* 同一条船放下来的艇不叠在一处：离开船边以后各占一格，往船舷外面散 */ var m = s.At[q.Ship]; var x = new Vector3(m.Basis.X.X, 0, m.Basis.X.Z); var lz = new Vector3(m.Basis.Z.X, 0, m.Basis.Z.Z); if (x.LengthSquared() < .05f) x = new Vector3(lz.Z, 0, -lz.X); x = x.Normalized(); lz = lz.LengthSquared() < .05f ? new Vector3(-x.Z, 0, x.X) : lz.Normalized(); float go = Math.Clamp((q.T + s.T - s.B.T) / 30, 0, 1); go = go * go * (3 - 2 * go); int c = (q.Id * 5 + 3) % 16; P += (x * ((P - m.Origin).Dot(x) >= 0 ? 1 : -1) * (c / 4 * 13 + 5 * H(q.Id * 1.9f)) + lz * ((c % 4 - 1.5f) * 15 + 6 * (H(q.Id * 4.3f) - .5f))) * go; }
        float a = q.Id * 2.4f + j * 2.1f, d = j == 0 ? 0 : 9 + 3 * H(q.Id + j), dir = q.Dir + (H(q.Id * 7.7f + j) - .5f) * (row > 0 ? .3f : 5); var p = new Vector3(P.X + MathF.Sin(a) * d, 0, P.Z + MathF.Cos(a) * d); float y = s.WaterY(p.X, p.Z); p.Y = y + .04f; const float e = 1.8f; var up = new Vector3(-(s.WaterY(p.X + e, p.Z) - y) / e, 1, -(s.WaterY(p.X, p.Z + e) - y) / e).Normalized(); var z = new Vector3(MathF.Sin(dir), 0, MathF.Cos(dir)); z = (z - up * z.Dot(up)).Normalized(); return new Transform3D(new Basis(up.Cross(z), up, z), p);
    }
}
