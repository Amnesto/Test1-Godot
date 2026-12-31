using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 船碰船。平面上两块凸多边形，找压得最浅的那个方向推开；相对速度按两条船（连带着动的水）的质量和转动惯量算冲量，撞掉的动能去撕船板。
// 撞角、普通船头、舷碰舷是同一套：差别只在船头那块多大、船壳多结实。一边桨多的，贴着擦过去会把桨扫断。钩住的两条船互相拉着，一起走
public sealed partial class Motion
{
    static readonly Weap Ram = Weap.Ram;
    public override void Touch()
    {
        Links(); Span<int> id = stackalloc int[96]; foreach (var a in B.Ships)
        {
            if (!a.Here) continue; int n = B.Near(a.Q.X, a.Q.Z, a.H.L * .52f + B.RadMax + 10, id); if (n > 1) id[..n].Sort(); for (int i = 0; i < n; i++) if (id[i] > a.Id) Meet(a, B.Ships[id[i]]);
        }
    }
    void Meet(SeaShip a, SeaShip b)
    {
        if (!b.Here || a.F.Sink > .45f || b.F.Sink > .45f) return; float dx = b.P.X - a.P.X, dz = b.P.Z - a.P.Z, far = (a.H.L + b.H.L) * .52f + 7; if (dx * dx + dz * dz > far * far || MathF.Abs(a.Sub.Depth - b.Sub.Depth) > (a.Sub.Depth > b.Sub.Depth ? b.H.Dr + a.H.Fb + 3 : a.H.Dr + b.H.Fb + 3)) return;
        float gap = Apart(a, b, out var nn, out var at); if (gap > 0) { if (gap < 3 && (a.Keel.Oar || b.Keel.Oar)) Shear(a, b, gap, nn); return; } if (a.Keel.Oar || b.Keel.Oar) Shear(a, b, 0, nn);
        // 冲量：不弹开（木头、钢板都压塌了），侧着擦有一点摩擦
        float ma = Heavy(a, nn), mb = Heavy(b, nn), ra = Turnp(a, at, nn), rb = Turnp(b, at, nn), inv = 1 / ma + 1 / mb + ra * ra / Whirl(a) + rb * rb / Whirl(b); var va = At(a, at); var vb = At(b, at); float vn = Vector2.Dot(va - vb, nn), deep = -gap; bool ha = Bow(a, at, nn), hb = Bow(b, at, -nn);
        if (vn > 0)
        {
            float j = vn / inv, eat = .5f * vn * j;
            if (vn > .45f) Crash(a, b, at, nn, vn, eat, ha, hb);
            Kick(a, at, -nn * j); Kick(b, at, nn * j);
            // 切向摩擦有自己的力臂和附加水质量，不能沿用法向碰撞的有效质量。
            var tt = new Vector2(-nn.Y, nn.X);
            float ta = Turnp(a, at, tt), tb = Turnp(b, at, tt);
            float invT = 1 / Heavy(a, tt) + 1 / Heavy(b, tt) + ta * ta / Whirl(a) + tb * tb / Whirl(b);
            float vt = Vector2.Dot(At(a, at) - At(b, at), tt);
            float jt = Math.Clamp(vt / invT, -.2f * j, .2f * j);
            Kick(a, at, -tt * jt); Kick(b, at, tt * jt);
        }
        float push = MathF.Min(deep, .25f + deep * .25f), k = mb / (ma + mb); a.P.X -= nn.X * push * k; a.P.Z -= nn.Y * push * k; b.P.X += nn.X * push * (1 - k); b.P.Z += nn.Y * push * (1 - k); a.A = new Axes(a.P); b.A = new Axes(b.P); Speed(a); Speed(b);
        B.Hits.Add(new Touch { A = a.Id, B = b.Id, P = new Vector3(at.X, 0, at.Y), N = new Vector3(nn.X, 0, nn.Y), V = MathF.Max(0, vn), Deep = deep, Bow = ha });
    }
    // 往 n 方向推这条船要推动多重（千克）：往前几乎只有船自己，横着推还要带上旁边的水。搁着的推不动
    static float Heavy(SeaShip s, Vector2 n)
    {
        var (sn, cs) = MathF.SinCos(s.P.Dir);
        float along = sn * n.X + cs * n.Y, across = cs * n.X - sn * n.Y;
        // 和 Kick 使用同一对纵、横向质量。沿接触法线投影的是速度变化，因此按逆质量合成。
        return s.F.Mass * 1000 * (s.Way.Aground ? 1 + 40 * s.Support : 1)
             / (along * along / 1.05f + across * across / 1.8f);
    }
    static float Whirl(SeaShip s) => s.Keel.Iz * 1.6f * s.F.Mass / MathF.Max(1, s.H.Mass);
    static float Turnp(SeaShip s, Vector2 at, Vector2 n) { float x = at.X - s.P.X, z = at.Y - s.P.Z; return z * n.X - x * n.Y; }   // 朝向变大是从 z 转向 x
    static Vector2 At(SeaShip s, Vector2 at) { float x = at.X - s.P.X, z = at.Y - s.P.Z; return new Vector2(s.Vel.X + s.Way.Turn * z, s.Vel.Z - s.Way.Turn * x); }
    static void Kick(SeaShip s, Vector2 at, Vector2 j)
    {
        var (sn, cs) = MathF.SinCos(s.P.Dir); float m = s.F.Mass * 1000 * (s.Way.Aground ? 1 + 40 * s.Support : 1); s.Way.V += (j.X * sn + j.Y * cs) / (m * 1.05f); s.Way.Side += (j.X * cs - j.Y * sn) / (m * 1.8f); s.Way.Turn += Turnp(s, at, j) / Whirl(s); Speed(s);
    }
    static bool Bow(SeaShip s, Vector2 at, Vector2 n) { var (sn, cs) = MathF.SinCos(s.P.Dir); return (at.X - s.P.X) * sn + (at.Y - s.P.Z) * cs > .34f * s.H.L && sn * n.X + cs * n.Y > .5f; }

    // 两块轮廓隔多远：正的是隔开的距离，负的是压进去多深；n 从 a 指向 b，at 是接触点
    static float Apart(SeaShip a, SeaShip b, out Vector2 n, out Vector2 at)
    {
        ReadOnlySpan<Vector2> pa = a.Keel.Poly, pb = b.Keel.Poly; Span<Vector2> wa = stackalloc Vector2[pa.Length], wb = stackalloc Vector2[pb.Length]; Put(a, pa, wa); Put(b, pb, wb); float best = -1e9f; n = new Vector2(0, 1); at = default;
        Side(wa, wb, ref best, ref n, ref at, 1); Side(wb, wa, ref best, ref n, ref at, -1); return best;
        static void Put(SeaShip s, ReadOnlySpan<Vector2> p, Span<Vector2> w) { var (sn, cs) = MathF.SinCos(s.P.Dir); for (int i = 0; i < p.Length; i++) w[i] = new Vector2(s.P.X + p[i].X * cs + p[i].Y * sn, s.P.Z - p[i].X * sn + p[i].Y * cs); }
        static void Side(ReadOnlySpan<Vector2> p, ReadOnlySpan<Vector2> q, ref float best, ref Vector2 n, ref Vector2 at, float sign)
        {
            for (int i = 0; i < p.Length; i++) { var u = p[i]; var e = p[i + 1 < p.Length ? i + 1 : 0] - u; float l = e.Length(); if (l < 1e-3f) continue; var o = new Vector2(-e.Y, e.X) / l; float m = 1e9f; int k = 0; for (int j = 0; j < q.Length; j++) { float d = Vector2.Dot(q[j] - u, o); if (d < m) { m = d; k = j; } } if (m > best) { best = m; n = o * sign; at = q[k]; } }
        }
    }

    // 撞坏什么。eat 是撞掉的动能（焦），两条船的船壳谁碰谁谁挨
    void Crash(SeaShip a, SeaShip b, Vector2 at, Vector2 n, float vn, float eat, bool ha, bool hb)
    {
        bool again = a.HitWith == b.Id && (B.Tick - a.HitAt) * H < 4; a.HitWith = b.Id; b.HitWith = a.Id; a.HitAt = b.HitAt = B.Tick; float hole = 0; if (ha && !hb) hole = Stove(a, b, at, n, vn, eat); else if (hb && !ha) hole = Stove(b, a, at, -n, vn, eat); else if (ha) hole = Stove(a, b, at, n, vn, eat * .5f) + Stove(b, a, at, -n, vn, eat * .5f);
        Shock(a, b, at, -n, eat); Shock(b, a, at, n, eat); if (again && vn < 1) return; var hit = hb && !ha ? b : a; var got = hit == a ? b : a; var dir = hit == a ? n : -n; bool ram = hit.T.RamK > 0 && (ha || hb) && vn > 1; ref var e = ref B.Main.Say(ram ? EvT.Ram : EvT.Bump, new Vector3(at.X, 0, at.Y), hit.Id, got.Id, -1, vn, hole); e.V = new Vector3(dir.X, 0, dir.Y) * vn; e.Fac = hit.Own;
        if (ram && hit.Fights && hit.Keel.Vm > 0) hit.BackTill = B.Tick + (int)((hit.Keel.Oar ? 14 : 30) * SeaC.HZ);                                                                    // 撞进去要马上倒出来，不然自己也缠在上面
    }
    // 船头撞进船壳：能量不够撞穿那么大一块就只是一震；够了，每多一份就多撕开一块。带撞角的开在水下，直船头从龙骨劈到甲板，中心在水线附近
    float Stove(SeaShip a, SeaShip b, Vector2 at, Vector2 n, float vn, float eat)
    {
        var k = a.Keel; if (b.T.Hull == Hull0.Reed) eat *= .3f; float tough = b.Keel.Tough, own = a.T.RamK > 0 ? 0 : MathF.Min(.6f, tough / (tough + k.Tough)); eat *= 1 - own; float area = eat / tough; if (area < k.Face) return 0; bool ramd = a.T.RamK > 0; float high = ramd ? .5f * MathF.Min(.35f * a.H.Dr + .2f, b.H.Dr) : .5f * MathF.Min(a.H.Dr + a.H.Fb, b.H.Dr + b.H.Fb); area = MathF.Min(area, .30f * a.H.B * MathF.Min(a.H.Dr + a.H.Fb * .5f, b.H.Dr + b.H.Fb * .5f)); var l = b.A.Local(new Vector3(at.X, 0, at.Y)); float y = a.T.RamK > 0 ? -MathF.Min(.45f * a.H.Dr, .75f * b.H.Dr) : -.1f * MathF.Min(a.H.Dr, b.H.Dr);
        l.Y = y; l.Z = Math.Clamp(l.Z, -.49f * b.H.L, .49f * b.H.L); float w = b.H.HalfAt(l.Z, y); l.X = l.X >= 0 ? w : -w; ref var h = ref B.Main.Hurt(b.Id, HarmK.Hole, Ram, a.Id, a.Own, area); h.P = l; h.V = b.A.UnRot(new Vector3(n.X, 0, n.Y)); h.C = high; h.Comp = (short)B.Sys.Hulls.CompAt(b.H, new Vector3(l.X * .7f, l.Y, l.Z)); if (b.Dmg.Shell is { } wall && !ramd && a.H.Dr > .6f * b.H.Dr && MathF.Abs(h.V.X) > .5f && MathF.Abs(l.Z) < .44f * b.H.L && eat > wall.K.Sever) { ref var cut = ref B.Main.Hurt(b.Id, HarmK.Break, Ram, a.Id, a.Own, l.Z / (b.H.L * .5f)); cut.P = l; cut.V = b.A.UnRot(new Vector3(n.X, 0, n.Y)); } b.Tally.By = Ram; b.Tally.ByShip = a.Id; return area;
    }
    void Shock(SeaShip s, SeaShip by, Vector2 at, Vector2 push, float eat) { ref var h = ref B.Main.Hurt(s.Id, HarmK.Shock, Ram, by.Id, by.Own, eat * .001f); h.P = s.A.Local(new Vector3(at.X, 0, at.Y)); h.V = s.A.UnRot(new Vector3(push.X, 0, push.Y)); h.Comp = (short)B.Sys.Hulls.CompAt(s.H, h.P with { X = h.P.X * .7f, Y = -.3f * s.H.Dr }); }

    // 贴着擦过去扫断桨。两船差不多平行、错开得够快、隔得比桨短就算；收了桨的只断几支。同一对二十秒里只算一次
    void Shear(SeaShip a, SeaShip b, float gap, Vector2 n)
    {
        float c = MathF.Cos(a.P.Dir - b.P.Dir); if (MathF.Abs(c) < .8f || Tied(a.Id, b.Id)) return; var t = new Vector2(MathF.Sin(a.P.Dir), MathF.Cos(a.P.Dir)); float slide = MathF.Abs(Vector2.Dot(new Vector2(a.Vel.X - b.Vel.X, a.Vel.Z - b.Vel.Z), t)); if (slide < 2.2f || MathF.Abs(Vector2.Dot(n, t)) > .6f) return; Snap(a, b, gap, n, slide); Snap(b, a, gap, -n, slide);
    }
    void Snap(SeaShip s, SeaShip by, float gap, Vector2 n, float slide)
    {
        if (!s.Keel.Oar || (B.Tick - s.ShearAt) * H < 20 || gap > s.Keel.Reach * .75f) return; bool port = n.X * MathF.Cos(s.P.Dir) - n.Y * MathF.Sin(s.P.Dir) > 0; float have = port ? s.W.OarL : s.W.OarR; if (have < .05f) return; s.ShearAt = B.Tick; var r = B.Rng(s.Id, Use.SeaRam, by.Id); bool foe = B.Foe(s, by);
        bool drawn = s.OarsIn > B.Tick || !foe || r.P(.25f + .6f * s.K.N.RamSkill * s.K.Skill); float cut = r.R(.30f, .65f) * Math.Clamp(slide / 5, .5f, 1.3f) * (1 - gap / MathF.Max(.5f, s.Keel.Reach)) * (drawn ? .12f : 1); if (drawn) s.OarsIn = Math.Max(s.OarsIn, B.Tick + 60); if (cut < .02f) return; ref var h = ref B.Main.Hurt(s.Id, HarmK.Oars, Ram, by.Id, by.Own, port ? cut : -cut); h.P = new Vector3((port ? .5f : -.5f) * s.H.B, .5f, 0); h.V = new Vector3(port ? -1 : 1, 0, 0);
    }

    // 钩住的两条船：绳子把钩住的两点往一起拉，船舷靠上以后就一起漂、一起转。绳子能使多大劲看两边有多少人在拉，船太重、跑得太快就拖着走
    void Links()
    {
        var g = B.Sys.Guns; for (int i = 0; i < g.LinkN; i++)
        {
            ref readonly var l = ref g.Links[i]; if (l.Dead || (uint)l.A >= B.Ships.Length || (uint)l.B >= B.Ships.Length) continue; var a = B.Ships[l.A]; var b = B.Ships[l.B]; if (!a.Here || !b.Here) continue; a.OarsIn = Math.Max(a.OarsIn, B.Tick + 10); b.OarsIn = Math.Max(b.OarsIn, B.Tick + 10); var pa3 = a.World(l.Pa); var pb3 = b.World(l.Pb); var pa = new Vector2(pa3.X, pa3.Z); var pb = new Vector2(pb3.X, pb3.Z); var d = pb - pa; float dist = d.Length(); var n = dist > .05f ? d / dist : new Vector2(1, 0);
            float small = MathF.Min(a.F.Mass, b.F.Mass) * 1000, rope = (l.Corvus ? 2.2f : 1) * MathF.Max(.3f, l.Hold) * small * .30f * H; Pull(n, -MathF.Min(.7f, dist * .3f)); Pull(new Vector2(-n.Y, n.X), 0);
            float wa = a.Way.Turn, wb = b.Way.Turn, ia = Whirl(a), ib = Whirl(b), w = (wa * ia + wb * ib) / (ia + ib), k = MathF.Min(1, H / 3); a.Way.Turn += (w - wa) * k; b.Way.Turn += (w - wb) * k; if (dist > 1) { float par = M0.Wrap(2 * (b.P.Dir - a.P.Dir)) * .5f, tw = Math.Clamp(par, -.4f, .4f) * .002f; a.Way.Turn += tw * ib / (ia + ib); b.Way.Turn -= tw * ia / (ia + ib); }
            // 让两点在 t 方向上的相对速度变成 to（负的是互相靠拢）
            void Pull(Vector2 t, float to) { float ra = Turnp(a, pa, t), rb = Turnp(b, pb, t), inv = 1 / Heavy(a, t) + 1 / Heavy(b, t) + ra * ra / Whirl(a) + rb * rb / Whirl(b), v = Vector2.Dot(At(b, pb) - At(a, pa), t), j = Math.Clamp((v - to) / inv * .5f, -rope, rope); Kick(a, pa, t * j); Kick(b, pb, -t * j); }
        }
    }
}
