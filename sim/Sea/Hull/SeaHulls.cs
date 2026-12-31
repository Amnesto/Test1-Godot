using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 船体几何的查询：真船的三角加上每型船一份的缓存。没有包的船型用盒子船垫着。任何线程都能调，不分配内存。
// 一条线依次碰到什么：船壳和上层零件用模型第一档的真三角（进包围盒树）；会转的炮座转到它现在的朝向再试；桅是圆柱、帆是梯形、桨是一根根线，按现在的状态算；
// 舱壁、装甲甲板、防雷隔壁模型上没有，照分舱的界线算出来
public sealed partial class SeaHulls : ShipHulls
{
    static readonly ConditionalWeakTable<ShipType, Lazy<HullDef>> Got = []; readonly StubHulls _box = new();
    public override HullDef Of(ShipType t) => Got.GetValue(t, static k => new Lazy<HullDef>(() => { var p = ShipPack.Open(k); return p == null ? StubHulls.Box(k) : Make(k, p); })).Value;

    public override bool Ray(SeaShip s, Vector3 a, Vector3 b, out ShipHit h) { Span<ShipHit> t = stackalloc ShipHit[Max]; h = default; if (!s.H.Real) return _box.Ray(s, a, b, out h); int n = Cast(s.H, s, a, b, t); if (n == 0) return false; int k = 0; for (int i = 1; i < n; i++) if (t[i].T < t[k].T) k = i; h = t[k]; return true; }
    public override int Walk(SeaShip s, Vector3 a, Vector3 b, Span<ShipHit> hits)
    {
        if (!s.H.Real) return _box.Walk(s, a, b, hits); Span<ShipHit> t = stackalloc ShipHit[Max]; int n = Cast(s.H, s, a, b, t); Span<byte> o = stackalloc byte[Max]; for (int i = 0; i < n; i++) { int j = i - 1; float k = t[i].T; while (j >= 0 && t[o[j]].T > k) { o[j + 1] = o[j]; j--; } o[j + 1] = (byte)i; } n = Math.Min(n, hits.Length); for (int i = 0; i < n; i++) hits[i] = t[o[i]]; return n;
    }
    public override int CompAt(HullDef d, Vector3 p) => d.Real ? RoomAt(d, p) : _box.CompAt(d, p);

    // 一条线穿过多少个三角、装不装得下，自检用
    public static int Crossed(HullDef d, Vector3 a, Vector3 b) { Span<Cross> c = stackalloc Cross[1024]; return d.Tree == null ? 0 : d.Tree.All(a, b - a, 0, 1, c); }
    // 只管模型：线段先碰到哪个三角、哪个零件（顶点里的 Part）。画面贴弹孔、自检和网页版对数都用它。s 可以是空，炮座就按平时的朝向
    public static bool Piece(HullDef d, SeaShip s, Vector3 a, Vector3 b, out float t, out int part, out Vector3 n)
    {
        t = 2; part = -1; n = default; if (d.Tree == null) return false; var v = b - a; Span<Cross> c = stackalloc Cross[96]; int k = d.Tree.All(a, v, 0, 1, c); for (int i = 0; i < k; i++) if (c[i].T < t) { t = c[i].T; part = d.Tree.Part[c[i].I]; n = d.Tree.Nn[c[i].I]; } var w = d.Small.Value; k = w.All(a, v, 0, 1, c); for (int i = 0; i < k; i++) if (c[i].T < t) { t = c[i].T; part = w.Part[c[i].I]; n = w.Nn[c[i].I]; }
        for (int i = 0; i < d.Turn.Length; i++) if (d.Turn[i].N > 0 && Swing(d, s, i, a, v, out float u, out int q, out var m) && u < t) { t = u; part = d.Tree.Part[q]; n = m; } if (Vector3.Dot(n, v) > 0) n = -n; return t <= 1;
    }

    const int Max = 72;
    // 这一点在哪个舱
    internal static short RoomAt(HullDef d, Vector3 p)
    {
        if (p.Y < -d.Dr - .05f || p.Z < d.Cut[0] || p.Z > d.Cut[^1] || p.Y > d.DeckY(p.Z) + .02f || MathF.Abs(p.X) > d.ShapeAt(p.Z, p.Y) + .03f) return -1; if (d.Hang >= 0 && p.Y > d.Fb && p.Z > d.Comps[d.Hang].Z0 && p.Z < d.Comps[d.Hang].Z1) return d.Hang; int i = 0, n = d.Cut.Length - 1; while (i < n - 1 && p.Z >= d.Cut[i + 1]) i++;
        int k = p.Y >= d.Split ? 1 : MathF.Abs(p.X) > d.Wing[i] ? p.X > 0 ? 2 : 3 : 0; short r = d.Room[i * 4 + k]; return r >= 0 ? r : d.Room[i * 4];
    }

    static int Cast(HullDef d, SeaShip s, Vector3 a, Vector3 b, Span<ShipHit> o)
    {
        var v = b - a; float len = v.Length(); if (len < 1e-6f) return 0; var u = v / len; int n = 0; var inv = new Vector3(Inv(v.X), Inv(v.Y), Inv(v.Z)); bool any = d.Masts.Length > 0 || d.OarP.Length > 0; if (!any && !HullTree.Box(d.Lo, d.Hi, a, inv, 0, 1)) return 0;
        if (any) { float r = MathF.Max(d.Rad, 1) + 6; var m = new Vector3(0, d.Top * .5f, d.RadZ); float t = Math.Clamp(Vector3.Dot(m - a, v) / (len * len), 0, 1); if ((a + v * t - m).LengthSquared() > (r + d.Top * .5f) * (r + d.Top * .5f)) return 0; }
        if (HullTree.Box(d.Lo, d.Hi, a, inv, 0, 1)) { Shell(d, s, a, v, u, len, o, ref n); if (d.Fly != null) FlightLayers(d, s, a, v, u, o, ref n);
            else if (s?.Dmg is { RoofN: > 0 } dmg)
            {
                int kept = 0;
                for (int i = 0; i < n; i++)
                {
                    if ((o[i].K is HitK.Deck or HitK.Skin) && MathF.Abs(o[i].N.Y) > .65f && dmg.Missing(o[i].P)) continue;
                    o[kept++] = o[i];
                }
                n = kept;
            }
            Guns(d, s, a, v, u, o, ref n); } if (any) Rigging(d, s, a, v, u, o, ref n); return n;
    }
    static float Inv(float v) => 1 / (MathF.Abs(v) < 1e-9f ? v < 0 ? -1e-9f : 1e-9f : v);

    // 船壳、甲板、上层零件、舵、螺旋桨。三角按远近排好以后，靠“这一点在不在舱里”认出哪一下是进、哪一下是出；里面的双层板不算
    static void Shell(HullDef d, SeaShip s, Vector3 a, Vector3 v, Vector3 u, float len, Span<ShipHit> o, ref int n)
    {
        Span<Cross> c = stackalloc Cross[96]; var T = d.Tree; int k = T.All(a, v, 0, 1, c); Span<Cross> w = stackalloc Cross[48]; int m = 0; ulong seen = 0; byte once = 0;
        for (int i = 0; i < k; i++)
        {
            int q = c[i].I, part = T.Part[q]; byte kd = T.Kind[q]; if (kd == ShipPack.Rudder || kd == ShipPack.Screw) { byte f = kd == ShipPack.Rudder ? (byte)1 : (byte)2; if ((once & f) != 0) continue; once |= f; Put(o, ref n, new ShipHit { K = kd == ShipPack.Rudder ? HitK.Rudder : HitK.Screw, Idx = T.Which[q], Comp = -1, Steel = d.Mild, Mm = 12, T = c[i].T, P = a + v * c[i].T, N = Face(T.Nn[q], u), Cos = MathF.Abs(Vector3.Dot(u, T.Nn[q])) }); continue; }
            if (part == 0) { if (T.Mat[q] is 9 or 10 || m == w.Length) continue; int j = m++ - 1; while (j >= 0 && w[j].T > c[i].T) { w[j + 1] = w[j]; j--; } w[j + 1] = c[i]; continue; }
            if (part >= d.Pieces.Length) continue; if (d.Pieces[part].Ring) { int g = d.Pieces[part].Mount, i0 = g < d.ByGroup.Length ? d.ByGroup[g] : -1; if (i0 < 0 || s != null && s.Mounts[i0].S == MState.Gone) continue; bool dup = false; for (int j = 0; j < n; j++) if (o[j].K == HitK.Mount && o[j].Idx == i0) { dup = true; if (c[i].T < o[j].T) { o[j].T = c[i].T; o[j].P = a + v * c[i].T; } } if (dup) continue; ref readonly var r = ref d.Mounts[i0]; var h = new ShipHit { K = HitK.Mount, Place = ArmourAt.Barbette, Idx = (short)i0, Comp = r.Comp, Steel = r.Steel, Mm = r.Ring > 0 ? r.Ring : r.K == MountK.Turret ? r.Plate * .8f : 8, T = c[i].T, P = a + v * c[i].T, N = Face(T.Nn[q], u), Cos = MathF.Abs(Vector3.Dot(u, T.Nn[q])) }; Put(o, ref n, h); continue; }
            int def = d.Pieces[part].Def; if (def < 0 || s != null && s.Parts[def].Down == 2) continue; float t = c[i].T; if ((seen >> def & 1) != 0) { for (int j = 0; j < n; j++) if (o[j].K == HitK.Part && o[j].Idx == def) { if (t < o[j].T) { o[j].T = t; o[j].P = a + v * t; o[j].N = Face(T.Nn[q], u); o[j].Cos = MathF.Abs(Vector3.Dot(u, T.Nn[q])); } break; } continue; }
            seen |= 1ul << def; ref readonly var p = ref d.Parts[def]; Put(o, ref n, new ShipHit { K = HitK.Part, Idx = (short)def, Comp = p.Comp, Steel = p.Steel, Mm = p.Mm, T = t, P = a + v * t, N = Face(T.Nn[q], u), Cos = MathF.Abs(Vector3.Dot(u, T.Nn[q])) });
        }
        int cur = RoomAt(d, a); float from = 0, bul = -1; for (int i = 0; i < m; i++)
        {
            float t = w[i].T, end = i + 1 < m ? w[i + 1].T : 1; int q = w[i].I; int next = -1; for (int j = 0; j < 3 && next < 0; j++) { float e = t + MathF.Min((end - t) * (.3f + .2f * j), (j == 0 ? .25f : j == 1 ? 1 : 2.5f) / len); if (e <= 1) next = RoomAt(d, a + v * e); }
            if (cur < 0 && next >= 0) { Plank(d, a, v, u, t, T.Nn[q], next, true, o, ref n, q); cur = next; from = t; }
            else if (cur >= 0 && next < 0) { Inner(d, a, v, u, from, t, o, ref n); Plank(d, a, v, u, t, T.Nn[q], -1, false, o, ref n, q); cur = -1; bul = t; }
            else if (cur < 0) { var p = a + v * t; if ((t - bul) * len > .3f && p.Y > .2f) { bool wood = d.Mild < 0 || d.T.Hull is Hull0.Wood or Hull0.Reed; Put(o, ref n, new ShipHit { K = HitK.Skin, Place = ArmourAt.Upper, Idx = -1, Comp = -1, Steel = wood ? (short)-1 : d.Mild, Mm = d.Skin * (wood ? 500 : 600), T = t, P = p, N = Face(T.Nn[q], u), Cos = MathF.Abs(Vector3.Dot(u, T.Nn[q])) }); } bul = t; }
        }
        if (cur >= 0) { if (RoomAt(d, a + v) >= 0) Inner(d, a, v, u, from, 1, o, ref n); else { float lo = MathF.Max(from, m > 0 ? w[m - 1].T : 0) + 1e-6f, hi = 1; for (int i = 0; i < 12; i++) { float q = (lo + hi) / 2; if (RoomAt(d, a + v * q) >= 0) lo = q; else hi = q; } Inner(d, a, v, u, from, hi, o, ref n); var p = a + v * hi; Plank(d, a, v, u, hi, Guess(d, p), -1, false, o, ref n); } }
        else if (m == 0) { float t = MathF.Abs(v.X) > 1e-6f ? -a.X / v.X : -1; if (t > 0 && t < 1 && RoomAt(d, a + v * t) >= 0) { float lo = 0, hi = t; for (int i = 0; i < 14; i++) { float q = (lo + hi) / 2; if (RoomAt(d, a + v * q) >= 0) hi = q; else lo = q; } float e = t, g = 1; for (int i = 0; i < 14; i++) { float q = (e + g) / 2; if (RoomAt(d, a + v * q) >= 0) e = q; else g = q; } Plank(d, a, v, u, hi, Guess(d, a + v * hi), RoomAt(d, a + v * hi), true, o, ref n); Inner(d, a, v, u, hi, e, o, ref n); Plank(d, a, v, u, e, Guess(d, a + v * e), -1, false, o, ref n); } } // 模型在这里正好有缝：照外形补一进一出
    }
    static Vector3 Face(Vector3 n, Vector3 u) => Vector3.Dot(n, u) > 0 ? -n : n;
    static Vector3 Guess(HullDef d, Vector3 p) => p.Y > d.DeckY(p.Z) - .1f ? Vector3.UnitY : p.Y < -d.Dr * .9f ? -Vector3.UnitY : new Vector3(p.X >= 0 ? 1 : -1, 0, 0);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] static void Put(Span<ShipHit> o, ref int n, in ShipHit h) { if (n < o.Length) o[n++] = h; }

    // 外板、甲板、船底的一层：法线朝外。甲板和船底看法线，艏艉两头的装甲横隔壁不在外板上
    static void Plank(HullDef d, Vector3 a, Vector3 v, Vector3 u, float t, Vector3 nn, int next, bool enter, Span<ShipHit> o, ref int n, int tri = -1)
    {
        if (Vector3.Dot(nn, u) > 0 == enter) nn = -nn; var p = a + v * t; bool deck = nn.Y > .7f && p.Y > .3f, low = !deck && p.Y < -.3f && (nn.Y < -.6f || p.Y < -d.Dr * .85f); byte at = deck ? ArmourAt.Deck : low ? ArmourAt.Bottom : ArmourAt.Side; bool wood = d.T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite;
        if (tri >= 0) { var r = d.Tree.Round(tri, p); if (Vector3.Dot(r, nn) < 0) r = -r; if (Vector3.Dot(r, u) < 0 == enter) nn = r; } // 碰到哪样东西看三角，弹着角看圆的
        var h = new ShipHit { K = deck ? HitK.Deck : low ? HitK.Bottom : HitK.Skin, Place = at, Idx = -1, Comp = (short)next, T = t, P = p, N = nn, Cos = MathF.Abs(Vector3.Dot(u, nn)), Mm = deck ? wood ? Boards(d) : d.Skin * 800 : d.Skin * 1000, Steel = wood ? (short)-1 : d.Mild };
        foreach (ref readonly var q in d.Plates.AsSpan()) { bool side = !deck && !low && q.Place is ArmourAt.Side or ArmourAt.Upper or ArmourAt.Steering && !deck && !low; if (!(side || q.Place == at) || p.Z < q.Z0 || p.Z > q.Z1) continue; if (side ? p.Y < q.Y0 || p.Y > q.Y1 : deck && q.Y1 < d.DeckY(p.Z) - 1.3f) continue; if (!wood && q.Mm + q.Back < h.Mm && side) continue; h.Mm = q.Mm; h.Steel = q.Steel; h.Back = q.Back; if (side) h.Place = q.Place; break; }
        Put(o, ref n, h);
    }

    static bool Wooden(HullDef d) => d.T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite;
    static float Boards(HullDef d) => MathF.Min(110, 12 + d.Skin * 200); // 木甲板：胜利号约一掌厚，长船两厘米不到
    // 船里面的隔壁和装甲甲板：只有有水密隔壁的船才有。t0 到 t1 都在船里
    static void Inner(HullDef d, Vector3 a, Vector3 v, Vector3 u, float t0, float t1, Span<ShipHit> o, ref int n)
    {
        if (!d.T.Bulk || t1 - t0 < 1e-7f) return; float z0 = a.Z + v.Z * t0, z1 = a.Z + v.Z * t1, eps = 2e-3f / MathF.Max(1e-3f, v.Length()); if (MathF.Abs(v.Z) > 1e-6f) { float lo = MathF.Min(z0, z1), hi = MathF.Max(z0, z1); for (int i = 1; i < d.Cut.Length - 1; i++) { float z = d.Cut[i]; if (z <= lo || z >= hi) continue; float t = (z - a.Z) / v.Z; var p = a + v * t; int next = RoomAt(d, a + v * (t + eps)); if (next < 0 || next == d.Hang && RoomAt(d, a + v * (t - eps)) == d.Hang) continue; var h = new ShipHit { K = HitK.Bulk, Place = ArmourAt.Bulk, Idx = -1, Comp = (short)next, T = t, P = p, N = new Vector3(0, 0, v.Z > 0 ? -1 : 1), Cos = MathF.Abs(u.Z), Mm = Wooden(d) ? MathF.Min(100, d.Skin * 600) : d.Skin * 600, Steel = Wooden(d) ? (short)-1 : d.Mild }; foreach (ref readonly var q in d.Plates.AsSpan()) if (q.Place == ArmourAt.Bulk && (MathF.Abs(q.Z0 - z) < 7 || MathF.Abs(q.Z1 - z) < 7) && MathF.Abs(z) > .15f * d.L && p.Y >= q.Y0 && p.Y <= q.Y1 && Near(d, q, z)) { h.Mm = q.Mm; h.Steel = q.Steel; h.Back = q.Back; break; } Put(o, ref n, h); } }
        if (d.Split < 1e8f && MathF.Abs(v.Y) > 1e-6f) { float t = (d.Split - a.Y) / v.Y; if (t > t0 && t < t1) { var p = a + v * t; int next = RoomAt(d, a + v * (t + eps)); if (next >= 0) { var h = new ShipHit { K = HitK.Deck, Place = ArmourAt.Deck, Idx = -1, Comp = (short)next, T = t, P = p, N = new Vector3(0, v.Y > 0 ? -1 : 1, 0), Cos = MathF.Abs(u.Y), Mm = Wooden(d) ? Boards(d) : d.Skin * 700, Steel = Wooden(d) ? (short)-1 : d.Mild }; foreach (ref readonly var q in d.Plates.AsSpan()) if (q.Place == ArmourAt.Deck && p.Z >= q.Z0 && p.Z <= q.Z1 && q.Mm > h.Mm && Level(d, q.Y1) == 0 && q.Y1 < d.DeckY(p.Z) - 1.3f + 1e-3f) { h.Mm = q.Mm; h.Steel = q.Steel; h.Back = q.Back; } Put(o, ref n, h); } } }
        if (MathF.Abs(v.X) > 1e-6f) for (int e = -1; e <= 1; e += 2) for (int i = 0; i < d.Wing.Length; i++) { if (d.Wing[i] > 1e8f) continue; float t = (e * d.Wing[i] - a.X) / v.X; if (t <= t0 || t >= t1) continue; var p = a + v * t; if (p.Z < d.Cut[i] || p.Z >= d.Cut[i + 1] || p.Y >= d.Split) continue; int next = RoomAt(d, a + v * (t + eps)); if (next < 0) continue; Put(o, ref n, new ShipHit { K = HitK.Bulk, Place = ArmourAt.Bulk, Idx = -1, Comp = (short)next, T = t, P = p, N = new Vector3(v.X > 0 ? -1 : 1, 0, 0), Cos = MathF.Abs(u.X), Mm = d.Skin * 2200, Steel = d.Mild }); } // 防雷隔壁 35–45 毫米
    }
    // 装甲横隔壁只有一道：几道舱壁都离得不远时只认最近的那道
    static bool Near(HullDef d, in Plate q, float z) { float w = MathF.Min(MathF.Abs(q.Z0 - z), MathF.Abs(q.Z1 - z)); foreach (float c in d.Cut) if (c != z && MathF.Abs(c - z) < 14 && MathF.Min(MathF.Abs(q.Z0 - c), MathF.Abs(q.Z1 - c)) < w) return false; return true; }

    // 会转的炮座：把线转到炮座朝前的坐标里试它自己的三角。炮门后面的舷炮（Port）不算，弹进了船里由损伤那一组按路过多近算
    static void Guns(HullDef d, SeaShip s, Vector3 a, Vector3 v, Vector3 u, Span<ShipHit> o, ref int n)
    {
        var ms = s != null ? s.Mounts : default; for (int i = 0; i < d.Turn.Length; i++)
        {
            ref readonly var m = ref d.Mounts[i]; if (m.K == MountK.Port || s != null && (ms[i].S == MState.Gone || m.On >= 0 && s.Parts[m.On].Down == 2)) continue;
            if (d.Turn[i].N > 0 && Swing(d, s, i, a, v, out float t, out _, out var nn)) { bool top = MathF.Abs(nn.Y) > .7f; float yaw = s != null ? ms[i].Yaw : m.Dir, f = nn.X * MathF.Sin(yaw) + nn.Z * MathF.Cos(yaw); Put(o, ref n, new ShipHit { K = HitK.Mount, Place = top ? ArmourAt.TurretTop : ArmourAt.Turret, Idx = (short)i, Comp = m.Comp, Steel = m.Steel, Mm = top ? m.Top : f > .5f ? m.Plate : m.Top > 0 ? MathF.Min(m.Plate, m.Top * 1.1f) : m.Plate * .6f, T = t, P = a + v * t, N = Face(nn, u), Cos = MathF.Abs(Vector3.Dot(u, nn)) }); }
        }
    }
    static bool Swing(HullDef d, SeaShip s, int i, Vector3 a, Vector3 v, out float t, out int tri, out Vector3 n)
    {
        ref readonly var m = ref d.Mounts[i]; var k = d.Turn[i]; t = 2; tri = -1; n = default; var q = a - m.P; float vv = v.LengthSquared(), c = Math.Clamp(-Vector3.Dot(q, v) / vv, 0, 1); if ((q + v * c).LengthSquared() > k.R * k.R) return false;
        float yaw = s != null ? s.Mounts[i].Yaw : m.Dir; var (sy, cy) = MathF.SinCos(yaw); var la = new Vector3(q.X * cy - q.Z * sy, q.Y, q.X * sy + q.Z * cy) + m.P; var lv = new Vector3(v.X * cy - v.Z * sy, v.Y, v.X * sy + v.Z * cy); if (!HullTree.Box(k.Lo, k.Hi, la, new Vector3(Inv(lv.X), Inv(lv.Y), Inv(lv.Z)), 0, 1)) return false; var T = d.Tree; for (int j = k.At; j < k.At + k.N; j++) if (T.Tri(j, la, lv, 0, 1, out float e) && e < t) { t = e; tri = j; } if (tri < 0) return false; var w = T.Nn[tri]; n = new Vector3(w.X * cy + w.Z * sy, w.Y, -w.X * sy + w.Z * cy); return true;
    }

    // 桅、帆、桨
    static void Rigging(HullDef d, SeaShip s, Vector3 a, Vector3 v, Vector3 u, Span<ShipHit> o, ref int n)
    {
        float set = s == null ? 1 : s.Way.Sail, brace = s?.Way.Brace ?? 0; for (int i = 0; i < d.Masts.Length; i++)
        {
            ref readonly var m = ref d.Masts[i]; int down = s?.Masts[i].Down ?? 0; if (down == 2) continue; float h = down == 1 ? m.H * .45f : m.H, vx = v.X, vz = v.Z, q = vx * vx + vz * vz; if (q < 1e-9f) continue; float t = -((a.X - m.P.X) * vx + (a.Z - m.P.Z) * vz) / q; if (t is < 0 or > 1) continue; var p = a + v * t; float dx = p.X - m.P.X, dz = p.Z - m.P.Z, y = p.Y - m.P.Y; if (y < 0 || y > h) continue; float r = m.Dia * .5f * (1 - .5f * y / m.H); if (dx * dx + dz * dz < r * r) Put(o, ref n, new ShipHit { K = HitK.Mast, Idx = (short)i, Comp = -1, Steel = d.T.Prop >= Prop.Steam && d.T.Hull >= Hull0.Iron ? d.Mild : (short)-1, Mm = m.Dia * 800, T = t, P = p, N = -u, Cos = 1 });
        }
        if (set > .05f && d.Sails.Length > 0) { int last = -1; var (sb, cb) = MathF.SinCos(brace); for (int i = 0; i < d.Sails.Length; i++) { ref readonly var f = ref d.Sails[i]; if (f.Kind == 6 || f.Mast >= d.Masts.Length) continue; int down = s?.Masts[f.Mast].Down ?? 0; if (down == 2 || s != null && s.Masts[f.Mast].SailK < .05f) continue; ref readonly var m = ref d.Masts[f.Mast]; if (down == 1 && f.Y0 > m.P.Y + m.H * .42f) continue; var nn = f.Fore ? Vector3.UnitX : new Vector3(sb, 0, cb); float den = Vector3.Dot(v, nn); if (MathF.Abs(den) < 1e-6f) continue; var c = new Vector3(f.Fore ? 0 : m.P.X, 0, f.Fore ? 0 : m.P.Z); float t = -Vector3.Dot(a - c, nn) / den; if (t is < 0 or > 1) continue; var p = a + v * t; float y1 = f.Y1, y0 = f.Y1 - (f.Y1 - f.Y0) * MathF.Min(1, set + .1f); if (p.Y < y0 || p.Y > y1) continue; float k = (p.Y - f.Y0) / MathF.Max(.1f, f.Y1 - f.Y0), g = f.Fore ? p.Z : (p.X - m.P.X) * cb - (p.Z - m.P.Z) * sb + m.P.X, g0 = f.A0 + (f.B0 - f.A0) * k, g1 = f.A1 + (f.B1 - f.A1) * k; if (g < g0 || g > g1) continue; Put(o, ref n, new ShipHit { K = HitK.Sail, Idx = f.Mast, Comp = -1, Steel = -1, Mm = 2, T = t, P = p, N = Vector3.Dot(nn, u) > 0 ? -nn : nn, Cos = MathF.Abs(Vector3.Dot(u, nn)) }); if (++last > 24) break; } }
        // 桨：一支桨是从桨架往外往下的一根线，粗约 9 厘米。先看线经不经过桨摆开的那一片
        int all = d.OarAt.Length; if (all > 0) for (int e = 1; e >= -1; e -= 2)
            {
                if (s != null && (e > 0 ? s.Way.OarL : s.Way.OarR) < .02f && s.Way.V < .5f && (e > 0 ? s.W.OarL : s.W.OarR) < .02f) continue; int i0 = 0; while (i0 < all && d.OarP[d.OarAt[i0]].Side != e) i0++; int i1 = i0; while (i1 < all && d.OarP[d.OarAt[i1]].Side == e) i1++; if (i0 == i1) continue; ref readonly var f = ref d.OarP[d.OarAt[i0]]; ref readonly var g = ref d.OarP[d.OarAt[i1 - 1]]; float reach = 6; var lo = new Vector3(e > 0 ? d.B * .3f : -d.B * .5f - reach, -1.2f, f.P.Z - .3f); var hi = new Vector3(e > 0 ? d.B * .5f + reach : -d.B * .3f, MathF.Max(f.P.Y, g.P.Y) + 1.4f, g.P.Z + .3f); if (!HullTree.Box(lo, hi, a, new Vector3(Inv(v.X), Inv(v.Y), Inv(v.Z)), 0, 1)) continue;
                int got = 0; for (int i = i0; i < i1 && got < 3; i++) { ref readonly var q = ref d.OarP[d.OarAt[i]]; var (sd, cd) = MathF.SinCos(q.Dip); var w = new Vector3(e * cd, -sd, 0) * q.Len; if (MathF.Abs(v.X) < 1e-6f && MathF.Abs(a.X - q.P.X - w.X * .5f) > q.Len) continue; float den = v.Z; float t; if (MathF.Abs(den) > .02f * MathF.Abs(v.X)) t = (q.P.Z - a.Z) / den; else t = (q.P.X + w.X * .5f - a.X) / v.X; if (t is < 0 or > 1) continue; var p = a + v * t; float k = (p.X - q.P.X) / w.X; if (k is < 0 or > 1 || MathF.Abs(p.Z - q.P.Z) > .05f || MathF.Abs(p.Y - q.P.Y - w.Y * k) > .09f) continue; got++; Put(o, ref n, new ShipHit { K = HitK.Oar, Idx = (short)d.OarAt[i], Comp = -1, Steel = -1, Mm = 90, T = t, P = p, N = -u, Cos = 1 }); }
            }
    }
}
