using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

public sealed partial class DeckDef
{
    // 原点不在飞机前后正中。收起外翼、放下起落架后，量好两侧、机头和机尾需要的净空。
    readonly record struct Footprint(float HalfX, float Nose, float Tail)
    {
        public float HalfZ => (Nose + Tail) * .5f;
        public bool Fits(in LiftDef q) => q.HalfX >= HalfX && q.HalfZ >= HalfZ;
    }
    static readonly ConcurrentDictionary<string, Footprint> Measured = new();
    Dictionary<string, Footprint> _onLift;
    static Footprint Measure(string look)
    {
        var pack = ShipPack.Open(ShipPack.AirPath(look));
        if (pack == null) return default;
        var m = AirModel.Read(pack.J.GetProperty("air"));
        var sit = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -m.Sit);
        float x = 0, front = 0, back = 0;
        foreach (var mesh in pack.Mesh("M"))
            for (int i = 0; i < mesh.Verts; i++)
            {
                int kind = mesh.B[i * mesh.NB + ShipPack.Kind];
                if (kind == AirModel.Rotor) continue; // 停机时主旋翼折起，只露出 Folded
                mesh.Pos(i, out float px, out float py, out float pz); var v = new Vector3(px, py, pz);
                if (kind == AirModel.Wing && m.Folds)
                {
                    var (p, axis, angle) = m.Hinge(mesh.B[i * mesh.NB + ShipPack.Which] == 0 ? 1 : -1, 1);
                    v = p + Vector3.Transform(v - p, Quaternion.CreateFromAxisAngle(axis, angle));
                }
                v = Vector3.Transform(v, sit);
                x = MathF.Max(x, MathF.Abs(v.X)); front = MathF.Max(front, v.Z); back = MathF.Max(back, -v.Z);
            }
        return new(x + .05f, front + .10f, back + .10f);
    }

    // 只在读船包时做。优先用能容下它的井，旧包所有井都短于折翼后的机身时才补足长度。
    internal void FitLifts(AirGroup[] groups)
    {
        if (Lifts.Length == 0) return;
        _onLift = new();
        foreach (var g in groups)
        {
            if (_onLift.ContainsKey(g.Plane)) continue;
            var a = _onLift[g.Plane] = Measured.GetOrAdd(g.Plane, Measure);
            if (Array.Exists(Lifts, q => a.Fits(q))) continue;
            foreach (ref var q in Lifts.AsSpan())
                if (q.HalfX >= a.HalfX) q.HalfZ = MathF.Max(q.HalfZ, a.HalfZ);
        }
    }

    internal bool FitsLift(int i, string look) => _onLift == null || !_onLift.TryGetValue(look, out var a) || a.Fits(Lifts[i]);

    // 调度和牵引路线用的是停位中心。模型原点偏向机头时，将真正的前后边界居中。
    // 进出最后几米时平滑对齐，升降过程中始终固定，避免在途经升降机时突跳。
    public float LiftOffset(string look, float x, float z)
    {
        if (_onLift == null || !_onLift.TryGetValue(look, out var a)) return 0;
        foreach (ref readonly var q in Lifts.AsSpan())
        {
            if (a.Tail <= q.HalfZ && a.Nose <= q.HalfZ || !a.Fits(q)) continue;
            float dx = x - q.X, dz = z - q.Z, r = MathF.Min(6, q.HalfZ);
            float t = 1 - (dx * dx + dz * dz) / (r * r);
            if (t > 0) return (a.Tail - a.Nose) * .5f * t * t;
        }
        return 0;
    }
}
