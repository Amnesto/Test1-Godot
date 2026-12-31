using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 替身船体：按长宽吃水造一条两头收尖的盒子船，等分成几个舱。真的船体由船体那一组从网格包里读
public class StubHulls : ShipHulls
{
    static readonly ConcurrentDictionary<ShipType, HullDef> All = new();
    public override HullDef Of(ShipType t) => All.GetOrAdd(t, Box);

    // 船体那一组遇到缺网格的船型也用它垫着
    public static HullDef Box(ShipType t)
    {
        var d = new HullDef { T = t, L = t.L, B = t.B, Dr = t.Dr, Fb = t.Fb, Dep = t.Dr + t.Fb, Mass = t.Disp, Top = MathF.Max(t.MastTop, t.Fb + 2), Skin = t.Hull is Hull0.Wood ? .012f * t.B + .1f : .015f, Bridge = new Vector3(0, t.Fb + MathF.Min(18, t.L * .07f), t.L * .08f), Funnel = new Vector3(0, t.Fb + MathF.Min(16, t.L * .08f), -t.L * .03f), Stern = new Vector3(0, 0, -t.L * .5f) };
        d.Rad = MathF.Sqrt(t.L * t.L * .25f + d.Top * d.Top); float full = MathF.Max(.05f, t.Disp / SeaC.Water / (t.L * t.B * t.Dr)), n = Math.Clamp(full / MathF.Max(.05f, 1 - full), .6f, 12); // 方形系数定船头船尾收得多快
        for (int i = 0; i < HullDef.NZ; i++) for (int j = 0; j < HullDef.NY; j++) { float s = MathF.Abs(i / 20f - 1), y = j / 16f, plan = 1 - MathF.Pow(s, n * 1.6f + 1), sec = MathF.Pow(MathF.Min(1, y * d.Dep / t.Dr + .04f), 1 / (n * 1.6f + 1)); d.Half[i * HullDef.NY + j] = t.B * .5f * plan * sec; }
        d.Hydro(); float dr = d.DraftOf(t.Disp); if (dr > 0) { float k = d.At(d.Vol, t.Dr); if (k > 0) { float q = t.Disp / SeaC.Water / k; for (int i = 0; i < d.Half.Length; i++) d.Half[i] *= q; d.Hydro(); } }   // 排水量对不上就把水线以下整体放缩，静水里吃水正好是船型吃水
        d.Kg = d.At(d.Kb, t.Dr) + d.At(d.Bm, t.Dr) - MathF.Max(.4f, t.B * .06f); d.Lat = t.L * t.Dr * .85f; d.Wind = t.L * t.Fb + t.L * 4; d.Deck = t.L * t.B * .75f;
        int nc = t.Bulk ? Math.Clamp((int)(t.L / 14), 4, 14) : 3; var cs = new List<CompDef>(); for (int i = 0; i < nc; i++) { float z0 = -t.L / 2 + t.L * i / nc, z1 = z0 + t.L / nc, zm = (z0 + z1) / 2, v = 0; for (int k = 0; k < 16; k++) v += 2 * d.HalfAt(zm, -t.Dr + d.Dep * (k + .5f) / 16) * d.Dep / 16 * (z1 - z0); float p = MathF.Abs(zm / t.L); cs.Add(new CompDef { K = i == 0 ? CompK.Steering : t.Prop >= Prop.Steam && p < .14f ? CompK.Engine : p > .18f && p < .32f ? CompK.Magazine : CompK.Hold, Z0 = z0, Z1 = z1, Y0 = -t.Dr, Y1 = t.Fb, X0 = -t.B / 2, X1 = t.B / 2, Vol = v, Perm = .8f, Up = -1, Side = -1, Aft = (short)(i - 1), Fore = (short)(i + 1 < nc ? i + 1 : -1), Tight = t.Bulk }); }
        d.Comps = [.. cs]; d.Rudder = 0; d.Engine = (short)Array.FindIndex(d.Comps, c => c.K == CompK.Engine);
        if (t.Prop is Prop.Sail or Prop.OarSail) { int m = t.Prop == Prop.Sail && t.L > 25 ? 3 : 1; float area = t.L * t.L * (m == 3 ? .85f : .15f); d.Masts = new MastDef[m]; for (int i = 0; i < m; i++) { float s = m == 1 ? .02f : .30f - .30f * i, k = m == 1 ? 1 : i == 1 ? .42f : i == 0 ? .36f : .22f, h = (t.MastTop - t.Fb) * (i == 1 || m == 1 ? 1 : i == 0 ? .92f : .72f); d.Masts[i] = new MastDef { P = new Vector3(0, t.Fb, s * t.L), H = h, Dia = h * .017f, Sail = area * k, SailY = t.Fb + h * .45f, Share = k }; } }
        float isl = t.Carrier ? -t.B * .38f : 0; // 航母的舰岛靠右舷，甲板才空得出来
        d.Mounts = [.. Expand(t, d)]; d.Plates = t.Armour; if (t.L > 60 && t.Hull == Hull0.Steel) d.Parts = [new PartDef { K = 1, C = new Vector3(isl, t.Fb + t.L * .035f, t.L * .06f), Half = new Vector3(t.B * (t.Carrier ? .1f : .22f), t.L * .035f, t.L * (t.Carrier ? .05f : .07f)), Mm = 10, Comp = -1, Eye = true, Radar = true }, new PartDef { K = 3, C = d.Funnel + new Vector3(isl, -4, 0), Half = new Vector3(t.B * .1f, 5, t.B * .14f), Mm = 6, Comp = -1 }];
        // 一块长方形的直通甲板，中线上两部升降机，没有弹射器。几个比例照网页版 deckOf
        if (t.Carrier) { float z0 = -t.L * .47f, n0 = t.L * .94f; d.Fly = new DeckDef { Y = t.Fb, Z0 = z0, Z1 = -z0, Edge = [(z0, t.B * .5f, t.B * .5f), (-z0, t.B * .5f, t.B * .5f)], Blocks = [.. System.Linq.Enumerable.Select(d.Parts, p => new RectDef { X0 = p.C.X - p.Half.X, X1 = p.C.X + p.Half.X, Z0 = p.C.Z - p.Half.Z, Z1 = p.C.Z + p.Half.Z, Top = p.C.Y + p.Half.Y })], Lifts = [new LiftDef { Z = t.L * .22f, HalfX = 7, HalfZ = 7, Down = 5.8f }, new LiftDef { Z = -t.L * .22f, HalfX = 7, HalfZ = 7, Down = 5.8f }], Touch = new Vector3(0, t.Fb, z0 + MathF.Max(14, n0 * .09f)), Stop = MathF.Min(34, n0 * .21f), Barrier = z0 + n0 * .43f, Front = z0 + n0 * .55f }; }
        return d;
    }
    // 船型上的炮位写法 → 一座一座的炮。舷炮每门一座
    public static List<MountDef> Expand(ShipType t, HullDef d)
    {
        var L = new List<MountDef>(); var db = SeaDb.Get; short grp = 0; short CompOf(float z) { for (int i = 0; i < d.Comps.Length; i++) if (z >= d.Comps[i].Z0 && z <= d.Comps[i].Z1) return (short)i; return 0; }
        short MagOf() { for (int i = 0; i < d.Comps.Length; i++) if (d.Comps[i].K == CompK.Magazine) return (short)i; return 0; } short mag = MagOf();
        foreach (var b in t.Bats) { var g = db.Gun[b.Gun]; for (int k = 0; k < b.N; k++) for (int e = 1; e >= -1; e -= 2) { float z = ((k + .5f) / b.N - .5f) * t.L * .82f, y = 1.8f + b.Deck * 2.2f; L.Add(new MountDef { K = MountK.Port, Roles = g.Roles, Side = (sbyte)e, Gun = (short)g.Id, Def = -1, Group = -1, Barrels = 1, Deck = b.Deck, P = new Vector3(e * d.HalfAt(z, y), y, z), Len = g.Len * .5f, Dir = e * C.PI / 2, Arc = .6f, ElMin = g.ElMin, ElMax = g.ElMax, PortY = y - .3f, Comp = CompOf(z), Mag = mag }); } }
        foreach (var m in t.Mounts)
        {
            var g = db.Gun[m.Gun]; var k = m.Style switch { "cas" => MountK.Casemate, "piv" => MountK.Pivot, "tur" or "bar" or "mon" or "cyl" or "hood" or "dome" or "gm" => MountK.Turret, "bal" or "tre" or "bed" or "sip" or "hbw" => MountK.Ballista, "row" or "prt" => MountK.Port, _ => g.Auto ? MountK.AaGun : MountK.Open };
            foreach (var (z, x) in m.At) for (int e = 1; e >= (m.Mirror && x > 0 ? -1 : 1); e -= 2) L.Add(new MountDef { K = k, Roles = g.Roles, Side = (sbyte)(m.Mirror && x > 0 ? e : 0), Gun = (short)g.Id, Def = -1, Group = k is MountK.Turret or MountK.Open && grp < 14 ? grp++ : (short)-1, Barrels = (byte)m.N, P = new Vector3(e * x, m.Y, z), Len = g.Len, Gap = m.N > 1 ? g.Cal * .001f * 7 : 0, Dir = M0.Wrap(e * m.Dir), Arc = m.Arc, ElMin = g.ElMin, ElMax = g.ElMax, PortY = m.PortY > 0 ? m.PortY : m.Y - 1, Comp = CompOf(z), Mag = mag });
        }
        if (t.Torp != null && t.Tubes > 0) { short def = (short)db.Torp[t.Torp].Id; if (t.Sub) { for (int i = 0; i < t.Tubes; i++) { bool bow = i < t.Tubes * .6f; L.Add(new MountDef { K = MountK.Tube, Roles = Role.Ship, Gun = -1, Def = def, Group = -1, Barrels = 1, P = new Vector3((i % 2 * 2 - 1) * .8f, -2.5f, bow ? t.L * .47f : -t.L * .47f), Dir = bow ? 0 : C.PI, Arc = 1.57f, Mag = mag }); } } else { int per = Math.Min(5, t.Tubes); for (int i = 0; i * per < t.Tubes; i++) L.Add(new MountDef { K = MountK.Tube, Roles = Role.Ship, Gun = -1, Def = def, Group = -1, Barrels = (byte)per, P = new Vector3(0, t.Fb + 1.2f, -t.L * (.02f + .13f * i)), Dir = C.PI / 2, Arc = C.PI, Mag = mag }); } }
        // 导弹架、近防炮、深弹架：左右轮着沿船边摆开。管数是每座分到几枚，真的几联装由船体那一组给
        void Rack(Store q, MountK k, Role r, short gun, short def, int barrels) { for (int i = 0; i < q.Mounts; i++) { float z = t.L * (q.Mounts < 2 ? -.3f : .38f - .76f * i / (q.Mounts - 1)); int e = i % 2 == 0 ? 1 : -1; L.Add(new MountDef { K = k, Roles = r, Side = (sbyte)e, Gun = gun, Def = def, Group = -1, Barrels = (byte)Math.Clamp(barrels, 1, 64), P = new Vector3(e * t.B * .46f, t.Fb + 1.5f, z), Len = 2, Dir = e * C.PI / 2, Arc = 2.4f, ElMin = -.2f, ElMax = 1.4f, Comp = CompOf(z), Mag = mag }); } }
        foreach (var q in t.Ssm) Rack(q, MountK.Rail, Role.Ship, -1, (short)db.Msl[q.Key].Id, q.Rounds / Math.Max(1, q.Mounts)); foreach (var q in t.Sam) Rack(q, MountK.Sam, Role.Air | Role.Msl, -1, (short)db.Msl[q.Key].Id, q.Rounds / Math.Max(1, q.Mounts)); foreach (var q in t.Ciw) Rack(q, MountK.Ciws, Role.Air | Role.Msl, (short)db.Gun[q.Key].Id, (short)db.Gun[q.Key].Id, 1);
        foreach (var q in t.Asw) { var c = db.Charge[q.Key]; Rack(q, c.Range > 500 ? MountK.Rocket : MountK.Hedgehog, Role.Sub, -1, (short)c.Id, Math.Max(1, c.Salvo)); }
        if (t.Charge != null && t.Charges > 0) L.Add(new MountDef { K = MountK.Charge, Roles = Role.Sub, Gun = -1, Def = (short)db.Charge[t.Charge].Id, Group = -1, Barrels = (byte)Math.Max(1, db.Charge[t.Charge].Salvo), P = new Vector3(0, t.Fb + .8f, -t.L * .47f), Dir = C.PI, Arc = C.PI, Mag = mag });
        return L;
    }

    public override bool Ray(SeaShip s, Vector3 a, Vector3 b, out ShipHit h)
    {
        Span<ShipHit> t = stackalloc ShipHit[16]; h = default; if (Walk(s, a, b, t) == 0) return false; h = t[0]; return true;
    }
    // 盒子：外板进、外板出，再加上层零件、桅和帆
    public override int Walk(SeaShip s, Vector3 a, Vector3 b, Span<ShipHit> hits)
    {
        var d = s.H; var v = b - a; int n = 0; float t0 = 0, t1 = 1; int ax = -1, bx = -1; Span<float> lo = stackalloc float[] { -d.B / 2, -d.Dr, -d.L / 2 }, hi = stackalloc float[] { d.B / 2, d.Fb, d.L / 2 }, p = stackalloc float[] { a.X, a.Y, a.Z }, q = stackalloc float[] { v.X, v.Y, v.Z };
        for (int k = 0; k < 3; k++) { if (MathF.Abs(q[k]) < 1e-9f) { if (p[k] < lo[k] || p[k] > hi[k]) { t0 = 2; break; } continue; } float u = (lo[k] - p[k]) / q[k], w = (hi[k] - p[k]) / q[k]; if (u > w) (u, w) = (w, u); if (u > t0) { t0 = u; ax = k; } if (w < t1) { t1 = w; bx = k; } }
        if (t0 < t1) { if (ax >= 0 && n < hits.Length) hits[n++] = Hit(d, a, v, t0, ax, true); if (bx >= 0 && n < hits.Length) hits[n++] = Hit(d, a, v, t1, bx, false); }
        // 上层零件：塌掉的（Down == 2）就当没有
        for (int i = 0; i < d.Parts.Length && n < hits.Length; i++) { if (s.Parts[i].Down == 2) continue; ref readonly var m = ref d.Parts[i]; float u0 = 0, u1 = 1; int k0 = -1; for (int k = 0; k < 3; k++) { float c = m.C[k], w = m.Half[k]; if (MathF.Abs(q[k]) < 1e-9f) { if (MathF.Abs(p[k] - c) > w) { u0 = 2; break; } continue; } float u = (c - w - p[k]) / q[k], z = (c + w - p[k]) / q[k]; if (u > z) (u, z) = (z, u); if (u > u0) { u0 = u; k0 = k; } u1 = MathF.Min(u1, z); } if (u0 >= u1 || k0 < 0) continue; Vector3 nn = default; nn[k0] = -MathF.Sign(q[k0]); hits[n++] = new ShipHit { K = HitK.Part, Idx = (short)i, Comp = -1, Steel = -1, Mm = m.Mm, T = u0, P = a + v * u0, N = nn, Cos = MathF.Abs(Vector3.Dot(Vector3.Normalize(v), nn)) }; }
        for (int i = 0; i < d.Masts.Length && n < hits.Length; i++) { ref readonly var m = ref d.Masts[i]; if (s.Masts[i].Down == 2 || MathF.Abs(v.X) < 1e-6f) continue; float t = -a.X / v.X, y = a.Y + v.Y * t, z = a.Z + v.Z * t; if (t is < 0 or > 1 || y < d.Fb || y > m.P.Y + m.H || MathF.Abs(z - m.P.Z) > d.B * .5f) continue; bool on = MathF.Abs(z - m.P.Z) < m.Dia; hits[n++] = new ShipHit { K = on ? HitK.Mast : HitK.Sail, Idx = (short)i, Comp = -1, Steel = -1, T = t, P = new Vector3(0, y, z), N = new Vector3(-MathF.Sign(v.X), 0, 0), Cos = 1 }; }
        for (int i = 1; i < n; i++) { var k = hits[i]; int j = i - 1; while (j >= 0 && hits[j].T > k.T) { hits[j + 1] = hits[j]; j--; } hits[j + 1] = k; } return n;
    }
    static ShipHit Hit(HullDef d, Vector3 a, Vector3 v, float t, int axis, bool enter)
    {
        var p = a + v * t; var nn = axis == 0 ? new Vector3(MathF.Sign(p.X), 0, 0) : axis == 1 ? new Vector3(0, p.Y > 0 ? 1 : -1, 0) : new Vector3(0, 0, MathF.Sign(p.Z)); byte at = axis == 1 ? p.Y > 0 ? ArmourAt.Deck : ArmourAt.Bottom : axis == 2 ? ArmourAt.Bulk : ArmourAt.Side; var h = new ShipHit { K = at == ArmourAt.Deck ? HitK.Deck : at == ArmourAt.Bottom ? HitK.Bottom : HitK.Skin, Place = at, Idx = -1, T = t, P = p, N = nn, Cos = MathF.Abs(Vector3.Dot(Vector3.Normalize(v), nn)), Mm = d.Skin * 1000, Steel = -1, Comp = -1 };
        foreach (ref readonly var q in d.Plates.AsSpan()) if (q.Place == at && p.Z >= q.Z0 && p.Z <= q.Z1 && (axis == 1 || p.Y >= q.Y0 && p.Y <= q.Y1)) { h.Mm = q.Mm; h.Steel = q.Steel; h.Back = q.Back; break; }
        if (enter) for (int i = 0; i < d.Comps.Length; i++) if (p.Z >= d.Comps[i].Z0 && p.Z <= d.Comps[i].Z1) { h.Comp = (short)i; break; } return h;
    }
    public override int CompAt(HullDef d, Vector3 p) { if (MathF.Abs(p.X) > d.B / 2 || p.Y < -d.Dr || p.Y > d.Fb) return -1; for (int i = 0; i < d.Comps.Length; i++) if (p.Z >= d.Comps[i].Z0 && p.Z <= d.Comps[i].Z1) return i; return -1; }
}
