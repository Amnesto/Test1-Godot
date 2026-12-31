using System;
using System.Numerics;

namespace Era.Sim.Sea;

public sealed partial class DeckDef
{
    public bool Covers(float x, float z) => z >= Z0 && z <= Z1 && x >= -Right(z) && x <= Left(z) || LiftAt(x, z) >= 0;
    public Vector3 Nearest(Vector3 p)
    {
        float z = Math.Clamp(p.Z, Z0, Z1);
        var near = new Vector3(Math.Clamp(p.X, -Right(z), Left(z)), Y, z);
        // 舷侧升降平台可以伸出甲板轮廓。
        foreach (ref readonly var q in Lifts.AsSpan())
        {
            var candidate = new Vector3(Math.Clamp(p.X, q.X - q.HalfX, q.X + q.HalfX), Y,
                                        Math.Clamp(p.Z, q.Z - q.HalfZ, q.Z + q.HalfZ));
            if (Vector3.DistanceSquared(candidate, p) < Vector3.DistanceSquared(near, p)) near = candidate;
        }
        return near;
    }
    public int LiftAt(float x, float z)
    {
        for (int i = 0; i < Lifts.Length; i++)
        {
            ref readonly var q = ref Lifts[i];
            if (MathF.Abs(x - q.X) <= q.HalfX && MathF.Abs(z - q.Z) <= q.HalfZ) return i;
        }
        return -1;
    }
}

public sealed partial class SeaHulls
{
    // 记录的装甲高度和网格有偏差。按最近的一层归属，不能把机库底板或水线附近的水平装甲搬到屋顶再算一遍。
    internal static int Level(HullDef d, float y) => d.Fly is not { Helo: false } f || d.Hang < 0 ? 0 :
        y >= (d.Fb + f.Y) * .5f ? 2 : y >= d.Fb - 1.2f ? 1 : 0;

    internal static Plate FlightPlate(HullDef d, Vector3 p, bool top)
    {
        var plate = new Plate { Place = ArmourAt.Deck, Mm = d.Skin * (top ? 800 : 700), Steel = d.Mild };
        foreach (ref readonly var q in d.Plates.AsSpan())
            if (q.Place == ArmourAt.Deck && Level(d, q.Y1) == (top ? 2 : 1) && p.Z >= q.Z0 && p.Z <= q.Z1 && q.Mm > plate.Mm) plate = q;
        return plate;
    }

    // 飞行甲板及机库底面各算一次。去掉蒙皮厚度、标线和底面造成的同层重复接触，保留舰岛和炮位。
    static void FlightLayers(HullDef d, SeaShip s, Vector3 a, Vector3 v, Vector3 u, Span<ShipHit> hits, ref int n)
    {
        if (d.Hang < 0 || d.Fly is not { Helo: false } f || MathF.Abs(v.Y) < 1e-5f) return;
        var damage = s?.Dmg?.Flight;
        float t = (f.Y - a.Y) / v.Y;
        var p = a + v * t;
        if (f.Covers(p.X, p.Z))
        {
            int lift = f.LiftAt(p.X, p.Z);
            float drop = lift >= 0 && damage != null ? damage.Drop[lift] : 0;
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                ref readonly var h = ref hits[i];
                if ((h.K is HitK.Deck or HitK.Skin || h.K == HitK.Part && d.Parts[h.Idx].K == 12) &&
                    (MathF.Abs(h.P.Y - f.Y) < .84f || lift >= 0 && h.P.Y <= f.Y && h.P.Y >= f.Y - f.Lifts[lift].Down &&
                     f.LiftAt(h.P.X, h.P.Z) == lift) && MathF.Abs(h.N.Y) > .65f) continue;
                hits[count++] = h;
            }
            n = count;
            if (drop > .01f) { t -= drop / v.Y; p = a + v * t; }
            if (t is >= 0 and <= 1 && (drop <= .01f || f.LiftAt(p.X, p.Z) == lift) && damage?.Gap(p.X, p.Z) != true)
            {
                var q = FlightPlate(d, p, true);
                var room = v.Y < 0 ? RoomAt(d, p - Vector3.UnitY * .05f) : (short)-1;
                Put(hits, ref n, new ShipHit { K = HitK.Deck, Place = ArmourAt.Deck, Idx = -1, Comp = room,
                    Steel = q.Steel, Mm = q.Mm, Back = q.Back, P = p, N = Vector3.UnitY, Cos = MathF.Abs(u.Y), T = t });
            }
        }
        float floor = (d.Fb - a.Y) / v.Y;
        if (floor < 0 || floor > 1) return;
        var at = a + v * floor;
        ref readonly var hang = ref d.Comps[d.Hang];
        if (at.X < hang.X0 || at.X > hang.X1 || at.Z < hang.Z0 || at.Z > hang.Z1) return;
        // 部分舷侧井穿过船壳的顶面。与画面裁切范围相同，井内不横铺一层静止底板。
        int well = f.LiftAt(at.X, at.Z);
        if (well >= 0 && f.Y - f.Lifts[well].Down <= d.Fb + .05f)
        {
            int keep = 0;
            for (int i = 0; i < n; i++)
            {
                ref readonly var hit = ref hits[i];
                bool moving = damage != null && MathF.Abs(hit.P.Y - (f.Y - damage.Drop[well])) < .005f;
                if (!moving && hit.K is HitK.Deck or HitK.Skin && MathF.Abs(hit.P.Y - d.Fb) < .5f &&
                    MathF.Abs(hit.N.Y) > .65f && f.LiftAt(hit.P.X, hit.P.Z) == well) continue;
                hits[keep++] = hit;
            }
            n = keep;
            return;
        }
        short below = RoomAt(d, at - .05f * Vector3.UnitY);
        if (below < 0) return;
        var plate = FlightPlate(d, at, false);
        for (int i = 0; i < n; i++) if (hits[i].K == HitK.Deck && MathF.Abs(hits[i].P.Y - d.Fb) < .5f)
        {
            hits[i].Mm = plate.Mm; hits[i].Steel = plate.Steel; hits[i].Comp = v.Y < 0 ? below : d.Hang;
            return;
        }
        Put(hits, ref n, new ShipHit { K = HitK.Deck, Place = ArmourAt.Deck, Idx = -1, Comp = v.Y < 0 ? below : d.Hang,
            Steel = plate.Steel, Mm = plate.Mm, Back = plate.Back, P = at, N = Vector3.UnitY, Cos = MathF.Abs(u.Y), T = floor });
    }
}
