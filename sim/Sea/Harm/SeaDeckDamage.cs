using System;
using System.Numerics;

namespace Era.Sim.Sea;

public sealed partial class SeaDamage
{
    // 同样在空中爆炸，贴着飞行甲板时不能把爆点投到下方几层的船壳。
    static bool FlightTouch(SeaShip s, Vector3 l, ref Vector3 q)
    {
        var f = s.H.Fly;
        if (f == null) return false;
        var p = f.Nearest(l);
        int lift = f.LiftAt(p.X, p.Z);
        if (lift >= 0) p.Y -= s.Dmg.Flight.Drop[lift];
        if (l.Y < MathF.Min(s.H.Fb, p.Y) - .15f) return false;
        if (l.Y < p.Y - .9f && s.H.Hang >= 0)
        {
            ref readonly var room = ref s.H.Comps[s.H.Hang];
            if (l.X >= room.X0 && l.X <= room.X1 && l.Z >= room.Z0 && l.Z <= room.Z1) return false;
        }
        if (Vector3.DistanceSquared(p, l) > Vector3.DistanceSquared(q, l) + .001f) return false;
        q = p;
        return true;
    }

    static bool DeckPierced(SeaShip s, in Harm h, SeaOut o)
    {
        var f = s.H.Fly;
        if (f == null || (h.Flag & HarmF.Inner) != 0 || !f.Covers(h.P.X, h.P.Z)) return false;
        int lift = f.LiftAt(h.P.X, h.P.Z);
        float y = f.Y - (lift >= 0 ? s.Dmg.Flight.Drop[lift] : 0);
        if (MathF.Abs(h.P.Y - y) > .25f || MathF.Abs(h.V.Y) < .1f) return false;
        float r = MathF.Sqrt(h.A / C.PI);
        if (r >= .045f)
        {
            s.Dmg.Flight.Entry(h.P, h.V, r);
            s.Dmg.Flight.Hit(s, new Vector3(h.P.X, f.Y, h.P.Z), r, r * 1.45f, MathF.Min(.3f, .12f * r), o);
            if (r > .16f) s.Air.Busy = MathF.Max(s.Air.Busy, 12 + 40 * r);
        }
        return true;
    }

    // 舱内气体向上泄压，露天爆炸的能量只有一部分传入盖板。沿用壳板撕裂尺度，距离和结构响应为游戏估算。
    // 返回是否在板面外侧起爆且没有穿开通道。此时不能凭空在机库里放第二个炸点。
    bool DeckBlast(SeaShip s, in Harm h, bool outside, SeaOut o, out float escaped)
    {
        escaped = 0;
        var H = s.H; var f = H.Fly;
        if (f == null || h.A <= .02f) return false;
        bool contact = (h.Flag & HarmF.Flight) != 0;
        if (outside && !contact || !outside && h.P.Y < H.Fb - .15f && !f.Helo) return false;
        var at = f.Nearest(h.P);
        float range = MathF.Cbrt(h.A);
        float distance = contact ? h.C : Vector3.Distance(h.P, at);
        if (distance >= 2.2f * range) return contact;
        var plate = SeaHulls.FlightPlate(H, at, true);
        float mm = plate.Mm * (plate.Steel >= 0 ? B.Db.Steels[plate.Steel].S : 1);
        float coupling = Math.Clamp(1 - distance / (2.2f * range), 0, 1);
        float radius = Rupture(h.A, mm, outside, distance, range);
        radius = MathF.Min(radius, .45f * (f.Left(at.Z) + f.Right(at.Z)));
        float burn = MathF.Max(radius * 1.6f, range * coupling * (outside ? 1.5f : 1.14f));
        if (burn <= .18f) return contact;
        var flight = s.Dmg.Flight;
        // 清理只算破口以外的烧灼带，破口本身已计入补板工时。
        float work = MathF.Min(.85f, .046f * MathF.Pow(radius, 1.55f) + .016f * MathF.Max(0, burn - radius));
        if (radius > .15f) ReportOpening(s, h, H.Hang, at, radius, o);
        flight.Hit(s, at, radius, burn, work, o);
        s.Air.Busy = MathF.Max(s.Air.Busy, 12 + 9 * burn + 35 * radius);
        float open = MathF.Min(1, radius / MathF.Max(.25f, range * .35f));
        flight.Shock(at, MathF.Max(burn, (outside ? 3.7f : 3.1f) * range * coupling),
                     MathF.Min(1, h.A / 8) * (outside ? 1 : .12f * coupling + .88f * open));
        if (radius > .15f)
        {
            // 从爆心看圆形开口占的立体角。上泄的热气不再留在机库内加压、点火。
            if (!outside) escaped = .5f * (1 - distance / MathF.Sqrt(distance * distance + radius * radius));
            Weaken(s, at.Z, radius * .6f);
            s.Tally.Holes += C.PI * radius * radius;
        }
        // 舱内由 Blasted 点火，外面由 Spread 传热。烟熏痕迹本身不能再凭空添一场火。
        return contact && radius == 0;
    }

    // 露天钢甲板。只算最上面这一层，不能隔着下层装甲在水线附近的舱室炸穿屋顶。
    bool WeatherDeck(SeaShip s, in Harm h, int c, bool outside, SeaOut o, out float escaped)
    {
        escaped = 0;
        var d = s.Dmg; var H = s.H;
        if (d.Roof == null || h.A < .1f || outside && (h.D <= 0 || h.P.Y < .2f)) return false;
        float y = H.DeckY(h.P.Z);
        var p = new Vector3(h.P.X, y, h.P.Z);
        int below = B.Sys.Hulls.CompAt(H, p - .15f * Vector3.UnitY);
        if (below < 0 || !outside && below != c && H.Comps[c].Up != below) return false;
        float dist = outside ? h.C + MathF.Abs(h.P.Y - y) : MathF.Abs(h.P.Y - y);
        float range = MathF.Cbrt(h.A);
        if (dist >= 1.45f * range) return false;
        // 深一层引爆时，先算中间那一层。只有撕开通道，才把从孔口逸出的那部分冲击送到上甲板。
        float kg = h.A;
        if (!outside && below != c)
        {
            float height = H.Split - h.P.Y;
            if (height < 0 || height >= 1.45f * range) return false;
            float inner = H.Skin * 700;
            foreach (ref readonly var q in H.Plates.AsSpan())
            {
                if (q.Place != ArmourAt.Deck || q.Y1 >= y - 1.3f || p.Z < q.Z0 || p.Z > q.Z1) continue;
                inner = MathF.Max(inner, q.Mm * (q.Steel < 0 ? 1 : B.Db.Steels[q.Steel].S));
            }
            float r0 = MathF.Min(H.B * .45f, Rupture(kg, inner, false, height, range));
            if (r0 < .12f) return false;
            d.Up[c] = MathF.Max(d.Up[c], C.PI * r0 * r0);
            float fraction = .5f * (1 - height / MathF.Sqrt(height * height + r0 * r0));
            kg *= fraction;
            range = MathF.Cbrt(kg);
            if (dist >= 1.45f * range) return false;
        }
        float mm = H.Skin * 800;
        foreach (ref readonly var plate in H.Plates.AsSpan())
        {
            if (plate.Place != ArmourAt.Deck || plate.Y1 < y - 1.3f || p.Z < plate.Z0 || p.Z > plate.Z1) continue;
            mm = plate.Mm * (plate.Steel < 0 ? 1 : B.Db.Steels[plate.Steel].S);
            break;
        }
        float r = Rupture(kg, mm, outside, dist, range);
        r = MathF.Min(r, H.B * .45f);
        float burn = MathF.Max(r * 1.6f, range * 1.35f * (1 - dist / (1.45f * range)));
        if (burn < .3f) return false;
        if (r < .12f)
        {
            // 只熏黑，负编号的痕迹不占用有碰撞的破口。
            if (outside) o.Say(EvT.DeckHit, p, s.Id, -1, -1, 0, burn).Fac = s.Own;
            return outside;
        }
        if (!outside) escaped = kg / h.A * .5f * (1 - dist / MathF.Sqrt(dist * dist + r * r));
        int slot = d.RoofN;
        for (int i = 0; i < d.RoofN; i++)
        {
            ref readonly var prev = ref d.Roof[i];
            if (prev.Comp == below && Vector3.Distance(prev.P, p) < MathF.Max(r, prev.Radius) * .65f)
            { slot = i; break; }
        }
        if (slot == d.Roof.Length) return false;
        if (slot == d.RoofN) d.RoofN++;
        ref var hole = ref d.Roof[slot];
        if (r <= hole.Radius) return false;
        s.Tally.Holes += C.PI * (r * r - hole.Radius * hole.Radius);
        Weaken(s, p.Z, (r - hole.Radius) * .6f);
        hole = new SeaDmg.Breach { P = p, Radius = r, Comp = below };
        ReportOpening(s, h, below, p, r, o);
        o.Say(EvT.DeckHit, p, s.Id, below, 32 + slot, r, burn).Fac = s.Own;
        return false;
    }

    // ShipHole 是命中、碎屑和战报共用的事件。DeckHit 另带局部形状和补板状态。
    static void ReportOpening(SeaShip s, in Harm h, int room, Vector3 p, float r, SeaOut o)
    {
        ref var hit = ref o.Say(EvT.ShipHole, p, s.Id, room, -1, r * 2000, h.A);
        hit.V = -Vector3.UnitY;
        hit.Fac = h.Fac;
    }

    static float Rupture(float kg, float mm, bool outside, float distance, float range)
    {
        float tear = Tear(kg, mm * .001f, false) * (outside ? .46f : .85f)
                  * MathF.Max(0, 1 - distance / (1.45f * range));
        float r = MathF.Max(0, tear - mm * .001f * (outside ? 17 : 6));
        return outside && r < .12f ? 0 : r;
    }

    static int DirectlyBelow(HullDef H, int c, Vector3 p)
    {
        if (c != H.Hang) return Below(H, c);
        // 机库覆盖好几个水密舱，不能一律把冲击和火送到列表里的第一个（通常在舰艉）。
        for (int i = 0; i < H.Comps.Length; i++)
        {
            ref readonly var q = ref H.Comps[i];
            if (q.Up == c && p.X >= q.X0 && p.X <= q.X1 && p.Z >= q.Z0 && p.Z <= q.Z1) return i;
        }
        return -1;
    }
}
