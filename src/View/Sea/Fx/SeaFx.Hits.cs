using System;
using System.Runtime.CompilerServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 船上挨打、着火、爆炸、沉没
public sealed partial class SeaFx
{
    static bool Timber(ShipType t) => t.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite; static bool Down(SState s) => s is SState.Sinking or SState.Scuttled;       // 铁骨木壳的船，外头包的也是木板，崩出来的是木片
    void Sparks(Vector3 p, Vector3 n, int k) { float D = Eye(p); if (D > 2500) return; for (int i = 0, m = Few(D < 600 ? k : k * .4f); i < m; i++) Smoke.Add(p, n * (5 + 16 * R()) + Rv(20), .25f + .5f * R(), .035f, .03f, Smog.Spark, .95f, _t); }
    void Chips(Vector3 p, Vector3 n, int k, float v, float s, int tint) { float D = Eye(p); if (D > 1400) return; for (int i = 0, m = Few(D < 350 ? k : k * .4f); i < m; i++) Smoke.Add(p + Rv(.6f), n * v * (.3f + .8f * R()) + new Vector3(C() * v, v * (.25f + .7f * R()), C() * v), 1.4f + 1.8f * R(), s * (.4f + .8f * R()), s * (.5f + .9f * R()), Smog.Chip, 1, _t, tint); }
    void Dust(Vector3 p, float mm) { if (Eye(p) < 2500) for (int i = 0; i < Few(3); i++) Smoke.Add(p, new Vector3(C() * 4, 3 + 5 * R(), C() * 4), 2 + 2 * R(), .3f, 1 + mm * .012f, Smog.Wood, .45f, _t); }
    // 规则里一次爆炸会报两件事：先是命中（炮弹、导弹、鱼雷、炸弹），跟着是炸开的口子（ShipHole，C = -1）。口子要是就在刚画过的爆炸边上，不再炸第二遍
    BangLog _bang = new();
    // 从哪一面打进来的：离中线远的是舷侧，不然是甲板
    Vector3 Out(int id, in Ev e) { var H = S.Ships[id].H; float h = MathF.Max(.5f, H.HalfAt(e.P.Z, MathF.Min(e.P.Y, H.Fb))), x = e.P.X / h; var l = MathF.Abs(x) > .55f || e.P.Y < H.Fb * .8f ? new Vector3(MathF.Sign(e.P.X), .12f, 0) : new Vector3(0, 1, 0); return (S.At[id].Basis * l).Normalized(); }

    void Hole(in Ev e, Vector3 P, bool pen)
    {
        int id = Ship(e.A); if (id < 0) return; float D = Eye(P); if (D > 20000) return; var q = S.Ships[id]; var n = Out(id, e); bool wood = Timber(q.T), iron = q.T.Hull == Hull0.Iron; float mm = e.F, r = Cl(mm / 160, .12f, 2.6f), kg = e.G; var v0 = Lead(id); var a = Am(e.C); if (e.C < 0 && (kg <= 0 || _bang.Told(e, P))) { if (D < 1500) { if (wood) Chips(P, n, 12, 8, .22f, 0x8a6a48); else Sparks(P, n, 10); } return; }
        if (P.Y < S.WaterY(P.X, P.Z) + 1.2f && D < 5000) Column(new Vector3(P.X, 0, P.Z) + n * 1.5f, 1.5f + 5 * r, 0, 0, D, _t);
        if (kg > .02f) { _bang.Note(e, P); Burst(P + n * .6f, n, kg, v0, D, wood); if (pen && wood) Chips(P, n, 14, 14, .3f, 0x8a6a48); return; }
        if (wood)
        {
            // 实心弹打橡木：木屑一蓬，长短木片往外崩，不冒火星
            if (pen) Chips(P, n, 10 + (int)(26 * r), 12, .26f + .30f * r, R() < .6f ? 0x8f7350 : 0x6e563a); if (D < 2600) for (int i = 0, m = Few(pen ? 4 : 1); i < m; i++) Smoke.Add(P + n * .3f, n * (3 + 9 * R()) + Rv(4) + v0, 1.8f + 2.6f * R(), .3f + .35f * r, 1.4f + 2.6f * r, Smog.Wood, pen ? .46f : .28f, _t, 0x9c8c74);
        }
        else if (pen) { Glow(P + n * .3f, n, MathF.Max(1.5f + 1.3f * r, D * .0010f), 15, _t); Sparks(P, n, (int)((10 + 14 * r) * (iron ? .45f : 1))); if (iron) Scale0(P, n, r, v0); if (D < 4000) for (int i = 0, m = Few(2 + r); i < m; i++) Smoke.Add(P + n * .5f, n * (4 + 7 * R()) + Rv(3) + v0, 2.4f + 2.5f * R(), .3f * (1 + r), 1.2f + 1.9f * r, Smog.Grey, .5f, _t); }
        else { Glow(P + n * .3f, n, MathF.Max(.9f + .9f * r, D * .0008f), 13, _t); Sparks(P, n, (int)((6 + 9 * r) * (iron ? .45f : 1))); if (iron) Scale0(P, n, r * .7f, v0); if (D < 2500 && r > .2f) Smoke.Add(P + n * .4f, n * 4 + Rv(3) + v0, 1.8f + R(), .3f, .9f + r, Smog.Grey, .34f, _t); if (e.F > 100 && !pen && a != null) { var f = P + n * (20 + 60 * R()) + Rv(40); After(1 + R(), () => { if (Eye(f) < 4000) Column(new Vector3(f.X, S.WaterY(f.X, f.Z), f.Z), 4 + 6 * r, 0, 0, Eye(f), _t); }); } }
    }
    // 打在熟铁上：熟铁软，火星比打在钢上少，震下来的是一片片锈皮和铁鳞，带起一股红褐的粉
    void Scale0(Vector3 p, Vector3 n, float r, Vector3 v0) { float D = Eye(p); Chips(p, n, 5 + (int)(12 * r), 7, .10f + .10f * r, R() < .5f ? 0x6e4433 : 0x4a3a32); if (D < 2600) for (int i = 0, m = Few(1 + 2 * r); i < m; i++) Smoke.Add(p + n * .4f, n * (2 + 5 * R()) + Rv(2.5f) + v0, 2 + 2 * R(), .3f + .3f * r, 1.1f + 1.8f * r, Smog.Wood, .40f, _t, 0x7d5644); }
    // 一发炮弹、炸弹在船上炸开。n 朝外，kg 折合 TNT
    void Burst(Vector3 p, Vector3 n, float kg, Vector3 v0, float D, bool wood)
    {
        float k = Cl(MathF.Cbrt(kg) * .92f, .3f, 6), q = MathF.Sqrt(k), far = D > 3000 ? 1.5f : 1; Quake(p, .20f * k, 70 + 90 * k); Glow(p, n, MathF.Max(3.0f * k, D * .0016f), 28, _t); Glow(p + new Vector3(0, k, 0), (n + Vector3.Up + Rv(1)).Normalized(), 2.4f * k, 20, _t + .03f);
        if (k > .5f && D < 12000) for (int i = 0, m = D < 2500 ? Few(2 + 2 * k) : 1; i < m; i++) Smoke.Add(p + Rv(k), n * (3 + 8 * R()) * q + new Vector3(C() * 7, 3 + 6 * R(), C() * 7) * q + v0, .5f + .24f * k * (.6f + R()), 1.0f * k, (2.1f + 1.0f * R()) * k * far, Smog.Ball, 1, _t + .04f * i);
        if (D < 14000) for (int i = 0, m = D < 2500 ? Few(4 + 2.4f * k) : 2; i < m; i++) Smoke.Add(p + Rv(1.5f * k), n * (1 + 6 * R()) * q + new Vector3(C() * 4 * q, 1.5f + 4 * R() * q, C() * 4 * q) + v0, 8 + 7 * R() + 2.5f * k, 1.4f * k, (3.4f + 2.2f * R()) * k * far, i % 3 == 0 ? Smog.Grey : Smog.Black, .62f, _t + .05f + .12f * R());
        Chips(p, n, (int)(6 + 7 * k), 9 + 7 * k, .10f + .10f * k, wood ? 0x8a6a48 : 0x3a3632); Sparks(p, n, (int)(8 + 9 * k)); if (k > .8f && D < 5000) for (int i = 0, m = (int)(2 + 2 * k); i < m; i++) { var f = p + n * (10 + 26 * R()) * k + new Vector3(C(), 0, C()) * 36 * k; After(.9f + 1.4f * R(), () => { if (Eye(f) < 5000 && !Over(f)) Drop(f, 1.6f + 2.4f * R(), .5f); }); }
    }
    bool Over(Vector3 p) { for (int i = 0; i < _k.Length; i++) { var o = S.At[i].Origin; float r = S.Ships[i].H.L * .5f; if (MathF.Abs(o.X - p.X) > r || MathF.Abs(o.Z - p.Z) > r) continue; var l = S.At[i].AffineInverse() * p; if (MathF.Abs(l.Z) < r && MathF.Abs(l.X) < S.Ships[i].H.B * .5f) return true; } return false; }   // 这一点底下是船，不是水

    void Hurt(in Ev e) { int id = Ship(e.A); if (id < 0 || (uint)e.B >= (uint)S.Ships[id].H.Parts.Length) return; ref readonly var h = ref S.Ships[id].H.Parts[e.B]; var p = S.At[id] * G(h.C); float s = Cl((h.Half.X + h.Half.Z) * .5f, 1, 7), D = Eye(p); if (D > 5000) return; bool fell = e.C >= 2, wood = Timber(S.Ships[id].T); Chips(p, Vector3.Up, fell ? 26 : 12, 9, .28f, wood ? 0x8a6a48 : 0x4a4642); for (int i = 0, m = Few(fell ? 6 : 3); i < m; i++) Smoke.Add(p + new Vector3(C() * s, C() * h.Half.Y, C() * s), new Vector3(C() * 5, 2 + 4 * R(), C() * 5) + Lead(id), 5 + 5 * R(), s * .4f, s * (1 + R()), wood ? Smog.Wood : Smog.Grey, .5f, _t); }
    void MountOut(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); float D = Eye(P); if (D > 15000) return; bool gone = e.C == (int)MState.Gone, wood = id >= 0 && Timber(S.Ships[id].T); float k = Cl(MathF.Pow(MathF.Max(1, e.F) / 4000, .25f), .4f, 3.4f); if (!gone) { Chips(P, Vector3.Up, 10, 8, .2f, wood ? 0x8a6a48 : 0x3a3632); if (!wood) Sparks(P, Vector3.Up, 10); if (D < 2500) for (int i = 0; i < Few(3); i++) Smoke.Add(P, new Vector3(C() * 3, 2 + 2 * R(), C() * 3) + Lead(id), 4 + 3 * R(), .5f * k, 2 * k, wood ? Smog.Wood : Smog.Black, .5f, _t); return; }
        Burst(P, Vector3.Up, 30 * k * k * k, Lead(id), D, wood); for (int i = 0, m = Few(9); i < m; i++) Smoke.Add(P + Rv(2 * k), new Vector3(C() * 9, 16 + 26 * R(), C() * 9) * MathF.Sqrt(k), 1 + 1.1f * R(), k, 3.6f * k, Smog.Ball, 1, _t + .05f * i);
    }
    // 断桅：断口崩木片，几秒后整根砸进水里
    void Mast(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (id < 0 || Eye(P) > 4000) return; var q = S.Ships[id]; bool wood = Timber(q.T); if (wood) Chips(P, Vector3.Up, 20, 6, .26f, 0x9a7850); else Sparks(P, Vector3.Up, 14); if ((uint)e.B >= (uint)q.H.Masts.Length) return; float h = q.H.Masts[e.B].H, dir = e.F;
        float mz = q.H.Masts[e.B].P.Z; After(1.6f + .36f * MathF.Sqrt(h), () => { var t = S.At[id]; var f = t.Basis * new Vector3(MathF.Sin(dir), 0, MathF.Cos(dir)); var c = t * new Vector3(0, 0, mz) + f * h * .62f; float D = Eye(c); Foam.Add(Foam.Patch, c.X, c.Z, MathF.Atan2(f.X, f.Z), h * .30f, h * .42f, 1.2f, 4.5f, 12, .85f, _t); for (int i = 0, n = Few(D < 1500 ? 18 : 8); i < n; i++) { var p = t * new Vector3(0, 0, mz) + f * h * (.25f + .75f * R()) + new Vector3(C(), 0, C()) * 1.3f; if (Over(p)) continue; float u = R(); Drop(p, .5f + 2.3f * u * u, .35f + .7f * R(), _t + .28f * R()); } });
    }
    void Oars(in Ev e, Vector3 P) { int id = Ship(e.A); if (id < 0 || Eye(P) > 1500) return; var H = S.Ships[id].H; for (int i = 0, m = Few(12); i < m; i++) { float z = (R() - .5f) * H.L * .7f; var p = S.At[id] * new Vector3(e.B * (H.B * .5f + 1.5f), 1.2f, z); Chips(p, S.At[id].Basis * new Vector3(e.B, .5f, 0), 3, 7, .3f, 0xa98a5e); if (i % 2 == 0) Drop(p, 1.4f, .4f, _t + .3f * R()); } }

    void Lit(in Ev e) { int id = Ship(e.A); if (id < 0) return; _k[id].Found = false; var p = S.Where(e); if (Eye(p) < 9000) { Glow(p + new Vector3(0, 1, 0), Vector3.Up, 2.2f, 12, _t); for (int i = 0; i < Few(4); i++) Smoke.Add(p + Rv(2), new Vector3(C() * 2, 3 + 3 * R(), C() * 2) + Lead(id), .8f + .5f * R(), .6f, 1.9f, Smog.Flame, 1, _t + .3f * R()); } }

    // ---- 着火 ---- 哪个舱烧就从那个舱上头的甲板、舱口、上层建筑冒出来；火越大火头越多、越高
    void Spots(int id, Craft0 k)
    {
        k.Found = true; k.FireAt = _t; k.Hot.Clear(); var q = S.Ships[id]; var H = q.H; float all = 0; for (int c = 0; c < H.Comps.Length; c++)
        {
            float f = S.B.C[q.CO + c].Fire; if (f < .03f) continue; all += f; ref readonly var d = ref H.Comps[c];
            // 机库的烟先从破口冒出，补板后再回到通风口。只读画面端收到的船体事件。
            if (d.K == CompK.Hangar && S.Part<SeaFleetView>() is { V: not null } fleet)
            {
                int active = 0;
                foreach (var scar in fleet[id].Holes)
                {
                    if (scar.Deck <= 0 || scar.Patch || scar.R < .35f) continue;
                    k.Hot.Add((scar.P, c, f));
                    if (++active >= 1 + (int)(f * 2.2f)) break;
                }
                if (active > 0) continue;
            }
            for (int i = 0, n = 1 + (int)(f * 2.2f); i < n; i++) { float u = (id * .37f + c * .618f + i * .291f) % 1, w = (id * .71f + c * .291f + i * .618f) % 1, x = d.X0 + (d.X1 - d.X0) * (.25f + .5f * w), z = d.Z0 + (d.Z1 - d.Z0) * (.15f + .7f * u); k.Hot.Add((Roof(q, x, z), c, f)); }
        }
        float top = S.B.S[id].Fire - all * .5f; if (k.Hot.Count == 0 || top > .3f) for (int i = 0; i < 1 + (int)(S.B.S[id].Fire * 2); i++) { float u = (id * .53f + i * .618f) % 1, w = (id * .29f + i * .382f) % 1; k.Hot.Add((Roof(q, (w - .5f) * H.B * .5f, (u - .5f) * H.L * .62f), -1, S.B.S[id].Fire)); }
        if (Timber(q.T) && S.B.S[id].Fire > .45f) for (int m = 0; m < H.Masts.Length; m++) if (S.B.Masts[S.B.MastAt[id] + m].Down == 0) k.Hot.Add((G(H.Masts[m].P) + new Vector3(0, H.Masts[m].H * (.25f + .2f * m % .4f), 0), -1, S.B.S[id].Fire * .8f));                 // 木帆船烧大了，火顺着帆索上桅
        if (k.Hot.Count > 9) { k.Hot.Sort((a, b) => b.K.CompareTo(a.K)); k.Hot.RemoveRange(9, k.Hot.Count - 9); }
    }
    Vector3 Roof(SeaShip q, float x, float z) { var H = q.H; return S.Hulls.Ray(q, new System.Numerics.Vector3(x, H.Top + 4, z), new System.Numerics.Vector3(x, -H.Dr, z), out var h) && h.K is not (HitK.Mast or HitK.Sail) && h.P.Y > .3f ? new Vector3(x, h.P.Y, z) : new Vector3(x, H.DeckY(z), z); }

    // 持续燃烧的火焰、烟和光都跟着原来那截船。不要在断口上或已掀走的板上生成新火头。
    bool FireAt(int id, int comp, SeaFleetView.Vis v, ReadOnlySpan<SeaFleetView.Bit> pieces,
        Vector3 source, Vector3 spread, out Vector3 point)
    {
        if (pieces.IsEmpty) { point = S.At[id] * (source + spread); return true; }
        point = default;
        if (comp >= 0 && S.B.C[S.Ships[id].CO + comp].Fire < .03f) return false;
        int part = 0;
        while (part + 1 < pieces.Length && source.Z > pieces[part].Hi) part++;
        ref readonly var bit = ref pieces[part];
        var at = source + spread;
        if (at.Z < bit.Lo + .5f || at.Z > bit.Hi - .5f || !SeaFleetView.WoodAt(v, at.X, source.Y, at.Z, .1f)) return false;
        point = bit.T * at;
        return point.Y - spread.Y > S.WaterY(point.X, point.Z);
    }
    [MethodImpl(Warm.FAST)]
    void Fires()
    {
        var fleet = S.Part<SeaFleetView>();
        Span<SeaFleetView.Bit> bits = stackalloc SeaFleetView.Bit[4];
        for (int id = 0; id < _k.Length; id++)
        {
            ref var b = ref S.B.S[id]; var k = _k[id]; float f = b.Fire; if (f < .02f || !S.Seen[id] || b.S is SState.Sunk or SState.Fled || b.Depth > 2) { k.SmokeAt = _bt; k.FlameAt = _t; k.Lit = S.Seen[id]; continue; } var t = S.At[id]; float D = Eye(t.Origin); if (D > 30000) continue; if (!k.Found || _t - k.FireAt > 4) Spots(id, k); if (k.Hot.Count == 0) continue;
            var v = fleet?.V?[id];
            int count = v is { Draw: true, CutN: > 0 } ? fleet.PiecesOf(S, v, id, ref b, bits) : 0;
            var pieces = bits[..count];
            float drown = Down(b.S) ? Cl(1.3f - b.Sink * 1.6f, 0, 1) : 1, sc = k.Sc; var v0 = S.Vel[id] * .7f;
            // 火苗按画面时间，烟按战场时间：快进时火不至于一片闪，烟带还连着船
            float rate = (D < 400 ? 20 + 74 * f : D < 1100 ? 12 + 34 * f : D < 5000 ? 5 + 12 * f : 2 + 5 * f) * _qk * drown; float dt = MathF.Min(.1f, _t - k.FlameAt); k.FlameAt = _t; for (float n = rate * dt + R(); n >= 1; n--)
            {
                var (l, c, h) = k.Hot[(int)(R() * R() * k.Hot.Count)]; if (!FireAt(id, c, v, pieces, l, new Vector3(C() * 2.6f * sc, .1f, C() * 4.2f * sc), out var p)) continue; if (p.Y < S.WaterY(p.X, p.Z) + .1f) continue; float z = (.9f + 1.2f * R()) * (.65f + 1.3f * h) * (.5f + .5f * sc) * (D > 1100 ? 1.8f : 1) * (D > 5000 ? 2 : 1); Smoke.Add(p, v0 + new Vector3(C() * 1.4f, 2.6f + 3.2f * R() + 2.2f * h, C() * 1.4f), .55f + .65f * R(), z * .75f, z * 1.9f, Smog.Flame, 1, _t); if (D < 700 && R() < .10f) Smoke.Add(p, v0 + new Vector3(C() * 5, 5 + 6 * R(), C() * 5), 2 + 2.6f * R(), .035f, .03f, Smog.Ember, 1, _t);
            }
            for (int i = 0; i < Math.Min(k.Hot.Count, D < 2500 ? 3 : 1); i++) { var (l, c, h) = k.Hot[i]; if (!FireAt(id, c, v, pieces, l, new Vector3(0, 2.5f, 0), out var p)) continue; Lamp(500000 + id * 8 + i, p, (1.6f + 3.4f * h) * drown, 26 + 60 * h * sc, new Vector3(1, .50f, .17f), _t); }
            float gap = (D < 2500 ? .19f : D < 8000 ? .5f : 1.0f) / (_qk * (.7f + .5f * f)); if (!k.Lit) { k.Lit = true; k.SmokeAt = _bt - 34; } else if (_bt - k.SmokeAt > gap * 14) k.SmokeAt = _bt - gap; while (k.SmokeAt < _bt)
            {
                k.SmokeAt += gap; var (l, c, h) = k.Hot[(int)(R() * Math.Min(4, k.Hot.Count))]; int cls = k.FireN++ & 3; float life = cls == 0 ? 46 : cls == 2 ? 34 : 15, s1 = (6.5f + 11 * h) * sc * (life > 40 ? 1.6f : life > 20 ? 1.15f : .75f) * (D > 8000 ? 1.4f : 1); float te = k.SmokeAt - gap * R(); if (_bt - te > life) continue; if (!FireAt(id, c, v, pieces, l, new Vector3(C() * 3 * sc, 1.4f, C() * 4 * sc), out var p)) continue; p -= S.Vel[id] * (_bt - te); if (p.Y < 0) continue;
                Smoke.Add(p, v0 + new Vector3(C() * 1.6f, 2.6f + 1.6f * R() + 2.6f * h, C() * 1.6f), life * (.85f + .3f * R()), (2.7f + 2.7f * h) * sc, s1, (.5f + .32f * MathF.Sin(_bt * .43f + id * 2.1f) + .18f * MathF.Sin(_bt * 1.13f + id) + .12f * C() < .45f + .5f * h ? Smog.Black : Smog.Grey) + Smog.Sea, (.50f + .32f * h) * drown, te);
            }
        }
    }

    // 汽油、弹药一下子烧起来：一团滚着往上的火，后头跟着黑烟柱
    void Blaze(Vector3 p, float k, Vector3 v0) { float D = Eye(p), far = D > 3500 ? 1.5f : 1; Quake(p, .25f * k, 300 * k); Glow(p, Vector3.Up, MathF.Max(4 * k, D * .002f), 30, _t); Lamps.Spot(p + new Vector3(0, 2 * k, 0), 7 * k, 5, new Vector3(1, .55f, .22f), _t, .35f); for (int i = 0, n = D < 3500 ? Few(16) : 6; i < n; i++) Smoke.Add(p + Rv(2 * k), new Vector3(C() * 15, 5 + 15 * R(), C() * 15) * k + v0, .9f + 1.3f * R(), 1.4f * k * far, (3.4f + 3 * R()) * k * far, Smog.Ball, 1, _t + .12f * R()); for (int i = 0, n = D < 3500 ? Few(14) : 5; i < n; i++) Smoke.Add(p + Rv(3 * k) + new Vector3(0, 2, 0), new Vector3(C() * 8, 5 + 13 * R(), C() * 8) * k + v0, 14 + 15 * R(), 2 * k * far, (6 + 5 * R()) * k * far, i % 4 == 0 ? Smog.Grey : Smog.Black, .70f, _t + .1f + .5f * R()); Sparks(p, Vector3.Up, (int)(24 * k)); }

    // ---- 弹药库 ---- 一道火柱先窜出来，接着整段船炸开：火球一层压一层往上翻，烟柱顶到几百米，碎块在天上飞好几秒才落下来
    void Magazine(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); float D = Eye(P), k = Cl(1.35f * MathF.Pow(MathF.Max(50, e.F) / 20000, .30f), .32f, 2.3f), far = D > 5000 ? 1.4f : 1, q = MathF.Sqrt(k); bool wood = id >= 0 && Timber(S.Ships[id].T); var v0 = Lead(id) * .5f; float hz = id >= 0 ? (S.At[id].AffineInverse() * P).Z : 0; if (id >= 0) P = S.At[id] * new Vector3(0, S.Ships[id].H.Fb, hz); Quake(P, 2.2f * k, 2600); Lamps.Spot(P + new Vector3(0, 12 * k, 0), 42 * k, 5, new Vector3(1, .66f, .34f), _t, .9f); Glow(P, Vector3.Up, 26 * k, 40, _t, life: .3f); for (int i = 0; i < 5; i++) Glow(P + Rv(14 * k), (Vector3.Up + Rv(1.2f)).Normalized(), 14 * k, 34, _t + .06f * i, life: .22f); Lamp(700000 + id, P + new Vector3(0, 16 * k, 0), 14, 420 * k, new Vector3(1, .56f, .22f), _t);
        for (int i = 0, n = Few(D < 6000 ? 64 : 30); i < n; i++) { float u = R(), a = R() * 6.283f, r = R(); Smoke.Add(P + new Vector3(C() * 16, 3 * R(), C() * 16) * k, new Vector3(MathF.Cos(a) * 26 * r, 12 + 78 * u * u + 12 * R(), MathF.Sin(a) * 26 * r) * MathF.Sqrt(k) + v0, 1.3f + 2.6f * R(), (5 + 4 * R()) * k * far, (12 + 13 * R()) * k * far, Smog.Ball, 1, _t + .9f * R() * R()); }
        for (int i = 0, n = Few(D < 6000 ? 58 : 30); i < n; i++) { float u = (i + R()) / n, a = R() * 6.283f, r = 6 + 20 * R(); Smoke.Add(P + new Vector3(C() * 14, 4 + 10 * R(), C() * 14) * k, new Vector3(MathF.Cos(a) * r * (.4f + .6f * u), 5 + 48 * u, MathF.Sin(a) * r * (.4f + .6f * u)) * q + v0, 36 + 34 * R(), (9 + 6 * R()) * k * (.6f + .6f * u), (21 + 17 * R()) * k * (.7f + .7f * u) * far, i % 7 == 0 && wood ? Smog.Wood : Smog.Black, .80f, _t + .25f + 1.5f * u, Soot(i % 5 == 0 ? 1 : R() * .6f)); }
        // 底下的烟柱：头十几秒一直从断口往外涌，上头的大团才不会孤零零飘在天上；贴着水再滚开一圈
        for (int j = 0; j < 34; j++) { float thin = Cl((34 - j) / 16f, .12f, 1); After(.5f + .5f * j + .3f * R(), () => { var c = id >= 0 ? S.At[id] * new Vector3(C() * 5, MathF.Min(S.Ships[id].H.Fb, 6), hz + C() * 14 * k) : P; if (c.Y < -3) c.Y = 0; for (int i = 0, n = Few(D < 6000 ? 3 : 2); i < n; i++) Smoke.Add(c + new Vector3(C() * 6, 2 * R(), C() * 6) * k, new Vector3(C() * 5, 6 + 16 * R(), C() * 5) * q, 26 + 26 * R(), (5 + 3 * R()) * k, (15 + 11 * R()) * k * far, Smog.Black, .72f * thin, _t, Soot(R())); }); }
        for (int i = 0, n = Few(20); i < n; i++) { float a = R() * 6.283f, r = 16 + 14 * R(); Smoke.Add(P + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 12 * k, new Vector3(MathF.Cos(a) * r, .6f, MathF.Sin(a) * r) * q, 14 + 12 * R(), 5 * k, (13 + 8 * R()) * k * far, Smog.Grey, .42f, _t + .2f * R(), 0x8e887e); }
        if (D < 9000) { for (int i = 0, n = Few(70); i < n; i++) Smoke.Add(P + Rv(10 * k), new Vector3(C() * 70, 24 + 62 * R(), C() * 70) * MathF.Sqrt(k), 4 + 5 * R(), .2f + .5f * R(), .3f + 1.1f * R(), Smog.Chip, 1, _t + .1f * R(), wood ? 0x7d5c3c : 0x2e2b28); for (int i = 0, n = Few(26); i < n; i++) Smoke.Add(P, new Vector3(C() * 90, 30 + 60 * R(), C() * 90) * MathF.Sqrt(k), 2 + 2.4f * R(), .12f, .1f, Smog.Spark, 1, _t); }
        Foam.Add(Foam.Ring, P.X, P.Z, 0, 14 * k, 120 * k, 14 * k, 120 * k, 1.5f, .7f, _t); Foam.Add(Foam.Patch, P.X, P.Z, R(), 20 * k, 60 * k, 20 * k, 60 * k, 40, .9f, _t + .5f); for (int i = 0; i < 8; i++) { float a = i * .785f + C(), r = (12 + 14 * R()) * k; Smoke.Spout(new Vector3(P.X + MathF.Cos(a) * r, 0, P.Z + MathF.Sin(a) * r), (18 + 22 * R()) * k, 4 * k, 2.1f, _t + .1f * R(), .5f, 0, new Vector2(MathF.Cos(a), MathF.Sin(a)) * 12 * k); }
        for (int i = 0, n = Few(30); i < n; i++) { var f = P + new Vector3(C(), 0, C()) * 230 * k; After(2 + 5.5f * R(), () => { if (Eye(f) < 7000 && !Over(f)) Column(new Vector3(f.X, S.WaterY(f.X, f.Z), f.Z), 3 + 8 * R(), .2f, 0, Eye(f), _t); }); }
        for (int j = 1; j < 9; j++) After(.35f * j + .2f * R(), () => { var c = id >= 0 ? S.At[id] * new Vector3(C() * 6, S.Ships[id].H.Fb, C() * 30) : P; Lamp(700000 + id, c + new Vector3(0, 14, 0), 9, 300 * k, new Vector3(1, .5f, .18f), _t); for (int i = 0; i < 3; i++) Smoke.Add(c + Rv(8 * k), new Vector3(C() * 12, 12 + 16 * R(), C() * 12) * MathF.Sqrt(k), 1.2f + R(), 2.5f * k, 6 * k, Smog.Ball, 1, _t); });
    }
    // 黑烟里深一块浅一块：k 0 最黑，1 发灰褐。差得太多就像贴了一块补丁
    static int Soot(float k) { int g = (int)(56 + 34 * k); return g << 16 | (int)(g * .96f) << 8 | (int)(g * .91f); }
    // 断成两截：断口两边喷水、冒汽，锅炉的白汽一股股往外冲
    void Breakup(in Ev e) { int id = Ship(e.A); if (id < 0) return; var H = S.Ships[id].H; float z = e.F * H.L * .5f; var p = S.At[id] * new Vector3(0, 0, z); float D = Eye(p); if (D > 16000) return; if (Timber(S.Ships[id].T)) { Quake(p, .3f, 400); float d = MathF.Max(1, H.Dep); for (int i = 0, n = Few(9); i < n; i++) Smoke.Add(p + new Vector3(C() * H.B * .4f, d * .4f * R(), C() * 3), new Vector3(C() * 3, 1 + 3 * R(), C() * 3), 3 + 4 * R(), .5f, 1.2f * d, Smog.Wood, .42f, _t + .4f * R()); foreach (int x in (ReadOnlySpan<int>)[-1, 1]) { var q = S.At[id] * new Vector3(x * H.B * .5f, 0, z); Column(new Vector3(q.X, S.WaterY(q.X, q.Z), q.Z), 1.2f * d, 0, 0, D, _t + .2f, 1.5f); } Chips(p + Vector3.Up * H.Fb, Vector3.Up, 44, 11, .5f, 0xb08a5c); return; } // 木船断开：木屑、碎板、断口两边翻起水花，没有黑烟
        bool steam = _k[id].F != Fuel.None; Quake(p, .8f, 900); foreach (int x in (ReadOnlySpan<int>)[-1, 1]) for (int i = 0; i < 3; i++) { var q = S.At[id] * new Vector3(x * H.B * .55f, 0, z + C() * 10); Column(new Vector3(q.X, S.WaterY(q.X, q.Z), q.Z), 9 + 12 * R(), .3f, 0, D, _t + .3f * i, 1.7f); } for (int i = 0, n = Few(16); i < n; i++) Smoke.Add(p + new Vector3(C() * H.B, H.Fb * R(), C() * 12), new Vector3(C() * 9, 7 + 12 * R(), C() * 9), 12 + 12 * R(), 2, 8 + 6 * R(), steam && i % 2 == 0 ? Smog.White : Smog.Black, .6f, _t + 2 * R()); Chips(p, Vector3.Up, 30, 16, .5f, Timber(S.Ships[id].T) ? 0x8a6a48 : 0x3a3632); }
    // 船板顺着木纹撕开：两头崩出浅色的碎木条，一股木屑粉
    void Rip(in Ev e, Vector3 P) { int id = Ship(e.A); if (id < 0) return; float D = Eye(P), L = Cl(e.F, .3f, 6); if (D > 2500) return; var n = S.At[id].Basis * -SeaStage.G(e.V); n = n.LengthSquared() > 1e-6f ? n.Normalized() : Vector3.Up; var u = S.At[id].Basis.Z; for (int k = -1; k < 2; k++) Chips(P + u * (k * L * .4f), n, 5 + (int)(3 * L), 9, .30f, 0xc09c6c); for (int i = 0, m = Few(3); i < m; i++) Smoke.Add(P + u * (C() * L * .5f), n * (2 + 3 * R()) + new Vector3(C(), 1 + R(), C()), 1.6f + 1.4f * R(), .25f, .9f + .3f * L, Smog.Wood, .36f, _t); }
    void Ram(Vector3 P, float v, float hole, int id) { float D = Eye(P); if (D > 4000 || v < .3f) return; bool wood = id < 0 || Timber(S.Ships[id].T); Quake(P, .06f * v, 300); if (wood) { Chips(P, Vector3.Up, 10 + (int)(6 * v), 5 + v, .32f, 0x8a6a48); for (int i = 0; i < Few(3); i++) Smoke.Add(P, new Vector3(C() * 4, 2 + 2 * R(), C() * 4), 2.5f + 2 * R(), .5f, 2.4f, Smog.Wood, .4f, _t); } else { Sparks(P, Vector3.Up, 24); Smoke.Add(P, Vector3.Up * 3, 4, .6f, 3, Smog.Grey, .4f, _t); } if (v > 1.5f) { Column(new Vector3(P.X, S.WaterY(P.X, P.Z), P.Z), Cl(1.2f * v, 2, 9), 0, 0, D, _t, 2); for (int i = 0; i < Few(6); i++) Drops(new Vector3(P.X, 0, P.Z), 6 + v, 1.6f); } }
    void Ground(in Ev e, Vector3 P) { int id = Ship(e.A); if (id < 0 || Eye(P) > 3000) return; var H = S.Ships[id].H; for (int i = 0; i < 5; i++) { var p = S.At[id] * new Vector3((i % 2 * 2 - 1) * H.B * .4f, 0, H.L * (.45f - .08f * i)); Foam.Add(Foam.Patch, p.X, p.Z, 0, 4, 14, 3, 9, 14, .7f, _t + .1f * i); Drop(p, 1 + e.F * .3f, 1.2f, _t + .1f * i); } }
    // 自沉：开了通海阀，再炸开底舱。沿着船身几处先后闷响一下，两舷贴着水鼓起一圈白，舱口冒出一股灰烟
    void Scuttle(in Ev e) { int id = Ship(e.A); if (id < 0) return; _k[id].BoilAt = _bt; var H = S.Ships[id].H; float D = Eye(S.At[id].Origin); if (D > 12000) return; bool iron = !Timber(S.Ships[id].T); int n = Math.Clamp((int)(H.L / 32), 2, 6); for (int j = 0; j < n; j++) { float z = H.L * ((j + .5f) / n - .5f) * .8f, sd = (j & 1) * 2 - 1, w = 3 + H.B * .22f; After(j * (1.0f + .5f * R()), () => { var M = S.At[id]; var p = M * new Vector3(sd * (H.HalfAt(z, 0) + .8f), 0, z); p.Y = S.WaterY(p.X, p.Z); if (iron) Column(p, w, .35f, 0, Eye(p), _t, 2.2f); else Drop(p, w * .4f, 1); Foam.Add(Foam.Boil, p.X, p.Z, M.Basis.GetEuler().Y, w * .6f, w * 1.6f, w * .5f, w * 1.2f, 14, .9f, _t); var q = M * new Vector3(0, H.DeckY(z) + 1, z); for (int i = 0, m = Few(iron ? 4 : 2); i < m; i++) Smoke.Add(q, new Vector3(C() * 3, 5 + 6 * R(), C() * 3), 6 + 6 * R(), .7f, 3.5f + 3 * R(), Smog.Grey, .5f, _t + .2f * R()); }); } }
    void Founder(in Ev e) { int id = Ship(e.A); if (id >= 0) _k[id].BoilAt = _bt; }

    // ---- 沉船 ---- 沉的时候舱里的气把水顶得翻白，水没过烟囱时喷汽；没顶以后还冒几分钟的泡，漂起一片油
    [MethodImpl(Warm.FAST)]
    void Wrecks()
    {
        for (int id = 0; id < _k.Length; id++)
        {
            ref var b = ref S.B.S[id]; var k = _k[id]; if (b.S == SState.Sunk && k.St != SState.Sunk) { k.Sunk = _bt; k.At = S.At[id].Origin; k.Dir = S.At[id].Basis.Z with { Y = 0 }; k.BoilAt = _bt; k.St = b.S; if (S.Seen[id] && Eye(k.At) < 12000) Gone(id, k); } k.St = b.S; if (!Down(b.S) && (k.Sunk < 0 || _bt - k.Sunk > 260)) continue; if (_bt < k.BoilAt || !S.Seen[id] && k.Sunk < 0) continue;
            var H = S.Ships[id].H; float D = Eye(k.Sunk >= 0 ? k.At : S.At[id].Origin), sz = Cl(H.L / 80, .35f, 2.1f); if (D > 9000) { k.BoilAt = _bt + 4; continue; } bool oil = k.F is Fuel.Oil or Fuel.Diesel or Fuel.Gas, hot = k.F != Fuel.None;
            if (k.Sunk < 0)
            {
                // 哪一段甲板刚没进水里，哪一段就翻白得最厉害；没沉下去的地方沿着水线冒
                float u = Cl(b.Sink, .06f, 1), far = D > 3000 ? 2 : 1; k.BoilAt = _bt + (.35f + .5f * R()) * far; var M = S.At[id]; int n = Math.Max(1, (int)(H.L / 70));
                for (int i = 0; i < n; i++)
                {
                    float z = (R() - .5f) * H.L * .94f, sd = R() < .5f ? 1 : -1, y0 = H.DeckY(z); var top = M * new Vector3(0, y0, z); bool gone = top.Y < S.WaterY(top.X, top.Z) + .3f; if (gone && top.Y < -9) continue; var p = M * new Vector3(sd * H.HalfAt(z, 0) * (gone ? R() : 1.02f), gone ? y0 : 0, z); if (!gone && MathF.Abs(p.Y) > 3 + .3f * H.B) continue;
                    float r = (gone ? 4 + 4 * R() : 1.8f + 3.5f * u) * sz; Foam.Add(Foam.Boil, p.X, p.Z, M.Basis.GetEuler().Y, r * .5f, r * 1.7f, r * .4f, r * 1.1f, 11, gone ? .95f : .55f + .3f * u, _t); if (D < 5000 && R() < (gone ? .45f : .10f)) Drop(p, (1.2f + 4.5f * u * R()) * MathF.Sqrt(sz), .8f + u);
                    if (gone && R() < .5f) Smoke.Add(new Vector3(p.X, 1, p.Z), new Vector3(C() * 3, 3 + 6 * R(), C() * 3), 5 + 5 * R(), 1.2f * sz, 5 * sz, hot ? Smog.White : Smog.Mist, hot ? .34f : .28f, _t);
                }
                // 锅炉和舱里的汽从烟囱、天窗往外冲
                if (hot && u > .22f && u < .95f && R() < .6f)
                {
                    float z = H.L * .12f * C();
                    var (l, _, part) = k.Stack.Length > 0 && R() < .65f ? k.Stack[(int)(R() * k.Stack.Length)]
                        : (new Vector3(0, H.DeckY(z) + .6f, z), 0f, -1);
                    if (Exhaust(id, l, part, out var p)) Smoke.Add(p, new Vector3(C() * 3, 11 + 9 * R(), C() * 3), 12 + 9 * R(), 1.6f * sz, (9 + 6 * R()) * sz, Smog.White, .42f, _t);
                }
                if (oil && u > .15f && k.Oil < 3 && R() < .05f) Slick(k, M.Origin, H.L, 0);
            }
            else
            {
                float a = _bt - k.Sunk, w = Cl(1.25f - a / 170, 0, 1); k.BoilAt = _bt + .5f + a * .035f + (1 + a * .02f) * R(); float r = H.L * .32f; var p = k.At + k.Dir * (C() * r) + new Vector3(C(), 0, C()) * (H.B * .5f + a * .06f);
                if (w > 0) { float q = (3 + 6 * R()) * sz * (.4f + .6f * w); Foam.Add(Foam.Boil, p.X, p.Z, R() * 3, q * .4f, q * 1.5f, q * .4f, q * 1.3f, 9, .85f * w, _t); if (a < 60 && R() < .5f * w) Drop(new Vector3(p.X, 0, p.Z), (1.4f + 4 * R() * w) * MathF.Sqrt(sz), .8f + .6f * R()); if (a < 45 && R() < .4f) Smoke.Add(new Vector3(p.X, .5f, p.Z), new Vector3(C() * 2, 3 + 3 * R(), C() * 2), 6 + 6 * R(), 1.5f * sz, 6 * sz, hot ? Smog.White : Smog.Mist, .30f * w, _t); }
                if (oil && k.Oil < 3 + a / 14 && k.Oil < 13) Slick(k, k.At, H.L, a);
            }
        }
    }
    // 油膜：先是黑乎乎一小片，几分钟里摊成一大片，跟着风慢慢漂
    void Slick(Craft0 k, Vector3 at, float L, float a) { k.Oil++; float r = L * (.18f + .0011f * a); Foam.Add(Foam.Oil, at.X + k.Dir.X * C() * r * 1.5f + C() * r * .5f + _wind.X * a * .04f, at.Z + k.Dir.Z * C() * r * 1.5f + C() * r * .5f + _wind.Z * a * .04f, R() * 6, L * .05f, L * (.20f + .16f * R()), L * .04f, L * (.13f + .11f * R()), 330, .95f, _bt, true); }
    void Gone(int id, Craft0 k) { var H = S.Ships[id].H; var p = new Vector3(k.At.X, S.WaterY(k.At.X, k.At.Z), k.At.Z); float L = H.L; float dir = S.At[id].Basis.GetEuler().Y; Foam.Add(Foam.Patch, p.X, p.Z, dir, L * .2f, L * .6f, H.B * .6f, L * .32f, 46, .9f, _t); for (int i = 0; i < 5; i++) { var q = p + S.At[id].Basis * new Vector3(C() * H.B, 0, C() * L * .8f); Column(new Vector3(q.X, p.Y, q.Z), 3 + 5 * R(), .1f, 0, Eye(q), _t + 1.6f * R(), 1.8f); } }
}
