using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 飞行甲板的损伤按船坐标保存。破口、冲击区和所需工时分开：挡住了也要清理，补好后不再拦路。
public sealed class FlightDamage
{
    struct Scar { public Vector3 P; public float R, Burn, Work; public bool Block; }
    struct Flash { public Vector3 P; public float Reach, Power; }
    readonly Scar[] _holes = new Scar[32];
    readonly Flash[] _burst = new Flash[16];
    readonly (Vector3 P, Vector3 Dir, float R)[] _entry = new (Vector3, Vector3, float)[16];
    int _entries;
    internal float HangarRisk { get; private set; }
    internal bool Pending => Flashed || HangarRisk > 0 || _entries > 0;
    readonly DeckDef _deck;
    int _n;
    public float Open { get; private set; }
    public bool Closed { get; private set; }
    public readonly float[] Drop;
    public FlightDamage(DeckDef deck) { _deck = deck; Drop = new float[deck.Lifts.Length]; }
    public bool Flashed => _n != 0;
    internal void Clear() { _n = _entries = 0; HangarRisk = 0; }
    internal void Entry(Vector3 p, Vector3 dir, float r)
    {
        if (_entries < _entry.Length && dir.Y < -.1f) _entry[_entries++] = (p, dir, r);
    }
    // 穿入飞行甲板之前是否直接撞在停机的机身或机翼上。即使是哑弹也会撞坏飞机。
    internal bool Struck(Vector3 p, float dir, float len, float half)
    {
        if (_entries == 0) return false;
        var (sn, cs) = MathF.SinCos(dir);
        for (int i = 0; i < _entries; i++)
        {
            var hit = _entry[i];
            if (MathF.Abs(hit.P.Y - p.Y) > .75f) continue;
            var rel = hit.P - p - hit.Dir * (1.4f / -hit.Dir.Y);
            float x = MathF.Abs(rel.X * cs - rel.Z * sn) - hit.R;
            float z = MathF.Abs(rel.X * sn + rel.Z * cs) - hit.R;
            if (x <= MathF.Min(1.3f, half * .33f) && z <= len * .5f || x <= half && z <= len * .18f) return true;
        }
        return false;
    }
    // 机库库存没有逐架坐标。按受冲击面积所占的份额取样；从下层传来的冲击还要乘上舱口泄出的份额。
    internal void Hangar(in CompDef hangar, float reach, float factor)
    {
        float area = MathF.Max(1, (hangar.X1 - hangar.X0) * (hangar.Z1 - hangar.Z0));
        float fraction = Math.Clamp(C.PI * reach * reach / area * factor, 0, 1);
        HangarRisk += (1 - HangarRisk) * fraction;
    }
    internal void Shock(Vector3 p, float reach, float power)
    {
        int i = _n;
        if (_n < _burst.Length) _n++;
        else { i = 0; for (int j = 1; j < _n; j++) if (_burst[j].Reach < _burst[i].Reach) i = j; if (reach <= _burst[i].Reach) return; }
        _burst[i] = new Flash { P = p, Reach = reach, Power = power };
    }
    // 一步内多次冲击合算。只在同一架飞机的位置取样，不能把整艘船上的飞机一起掷骰子。
    public float Exposure(Vector3 p)
    {
        float safe = 1;
        for (int i = 0; i < _n; i++)
        {
            ref var q = ref _burst[i];
            float d = Vector3.DistanceSquared(q.P, p) / (q.Reach * q.Reach);
            if (d < 1) safe *= 1 - q.Power * (1 - d) * (1 - d);
        }
        return 1 - safe;
    }
    public bool Gap(float x, float z, float margin = 0)
    {
        if (Open <= 0) return false;
        foreach (ref readonly var q in _holes.AsSpan())
        {
            if (q.R <= 0 || margin > 0 && q.R < .22f) continue;
            float dx = q.P.X - x, dz = q.P.Z - z;
            if (dx * dx + dz * dz < (q.R + margin) * (q.R + margin)) return true;
        }
        return false;
    }
    internal bool LiftBlocked(int i)
    {
        if (Open < .22f) return false;
        ref readonly var lift = ref _deck.Lifts[i];
        foreach (ref readonly var q in _holes.AsSpan())
        {
            if (q.R < .22f) continue;
            float dx = MathF.Max(0, MathF.Abs(q.P.X - lift.X) - lift.HalfX);
            float dz = MathF.Max(0, MathF.Abs(q.P.Z - lift.Z) - lift.HalfZ);
            if (dx * dx + dz * dz <= q.R * q.R) return true;
        }
        return false;
    }
    bool Across(Vector3 p, float radius)
    {
        if (radius < .48f) return false;
        if (_deck.Helo) return true;
        float x = p.X - _deck.Touch.X, z = p.Z - _deck.Touch.Z;
        var (sn, cs) = MathF.SinCos(_deck.LandDir);
        float across = MathF.Abs(x * cs - z * sn), along = x * sn + z * cs;
        // 直通甲板的起飞滑跑也用中线。斜角甲板另检查弹射轨道。
        if (_deck.Strip.Length == 0) return MathF.Abs(p.X) <= 3.5f + radius;
        if (across < 4 + radius && along > -45 - radius && along < _deck.Stop + 45 + radius) return true;
        foreach (var cat in _deck.Cats)
        {
            var dir = new Vector3(MathF.Sin(cat.Dir), 0, MathF.Cos(cat.Dir));
            var v = p - cat.P;
            if ((v - dir * Math.Clamp(Vector3.Dot(v, dir), 0, cat.Len)).LengthSquared() < (radius + 2) * (radius + 2)) return true;
        }
        return false;
    }
    void Mark(SeaShip s, int i, SeaOut o, bool patch)
    {
        ref var q = ref _holes[i];
        o.Say(EvT.DeckHit, q.P, s.Id, -1, i, q.R, patch ? -q.Burn : q.Burn).Fac = s.Own;
    }
    void Sum(SeaShip s)
    {
        float work = 0; Open = 0; Closed = false;
        foreach (ref readonly var q in _holes.AsSpan())
        {
            if (q.Work <= 0) continue;
            Open = MathF.Max(Open, q.R); Closed |= q.Block; work += q.Work;
        }
        s.Air.Hurt = MathF.Min(1, work);
    }
    internal void Hit(SeaShip s, Vector3 p, float radius, float burn, float work, SeaOut o)
    {
        if (work <= .0001f) return;
        int at = -1, least = 0;
        for (int i = 0; i < _holes.Length; i++)
        {
            ref var q = ref _holes[i];
            if (q.Work < _holes[least].Work) least = i;
            if (q.Work == 0) continue;
            float near = MathF.Max(.35f, MathF.Max(radius, q.R) * .65f);
            if (Vector3.DistanceSquared(p, q.P) <= near * near) { at = i; break; }
        }
        if (at < 0)
        {
            at = least;
            if (_holes[at].Work > 0)
            {
                if (work <= _holes[at].Work) return;
                Mark(s, at, o, true);
            }
            _holes[at] = new Scar { P = p };
        }
        ref var h = ref _holes[at];
        if (radius > h.R) h.P = p;
        h.R = MathF.Max(radius, h.R); h.Burn = MathF.Max(burn, h.Burn);
        h.Work = MathF.Max(work, h.Work) + MathF.Min(work, h.Work) * .18f;
        h.Block = Across(h.P, h.R); Mark(s, at, o, false); Sum(s);
    }
    internal void Mend(SeaShip s, float work, SeaOut o)
    {
        // 抢修队先把跑道补到能通行。每份工时只用一次，补板仍然留有烟熏痕迹。
        for (int pass = 0; pass < 2 && work > 0; pass++) for (int i = 0; i < _holes.Length && work > 0; i++)
        {
            ref var q = ref _holes[i];
            if (q.Work <= 0 || q.Block != (pass == 0)) continue;
            float use = MathF.Min(q.Work, work);
            q.Work -= use; work -= use;
            if (q.Work <= 0) { Mark(s, i, o, true); q = default; }
        }
        Sum(s);
    }
}
