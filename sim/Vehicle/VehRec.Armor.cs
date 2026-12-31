using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public sealed partial class VehRec
{
    // 破甲射流打出的局部通道。与表面擦痕分开，机枪扫射既不会削掉装甲，也不会把旧通道挤出去。
    readonly record struct Channel(int Part, int Face, Vector3 P, Vector3 End, float Radius, float Loss);
    List<Channel> _channels;
    internal float ImpactT = -99;
    internal bool Pierced;

    // wall、pen 沿弹道计，单位毫米。Loss 记这一条路径已损失的抗力比例，换到本发抽到的板厚上再判定。
    internal float JetWall(int part, int face, Vector3 p, Vector3 d, float radius, float wall, float pen)
    {
        if (wall <= 0 || radius <= 0 || pen <= 0 || part is 1 or 2) return wall;
        if (part >= 3)
        {
            // 炮塔会独立旋转，必须用它自己的坐标。
            var u = Ty.U[part - 3];
            float a = TurA(part - 3);
            p = Rot(p - new Vector3(u.X, u.Y, u.Z), a);
            d = Rot(d, a);
        }
        if (face == 1 && d.X > 0) face = 5;  // 左右侧板分开
        var paths = _channels ??= new List<Channel>(2);
        float loss = 0;
        int same = -1;
        for (int i = 0; i < paths.Count; i++)
        {
            var old = paths[i];
            if (old.Part != part || old.Face != face) continue;
            float entry = Vector3.DistanceSquared(p, old.P);
            if (entry >= old.Radius * old.Radius) continue;
            // 入口和旧通道末端都要重合。只计沿途完全容纳在旧孔里的圆截面，不叠加相交的多个旧孔。
            float end = Vector3.DistanceSquared(p + d * Vector3.Distance(old.P, old.End), old.End);
            float gap = MathF.Sqrt(MathF.Max(entry, end));
            if (gap >= old.Radius) continue;
            float covered = MathF.Min(1, (old.Radius - gap) / radius);
            loss = MathF.Max(loss, old.Loss * covered * covered);
            if (gap < 1e-5f && old.Radius == radius) same = i;
        }
        float depth = MathF.Min(1, loss + pen / wall);
        var channel = new Channel(part, face, p, p + d * (depth * wall * .001f), radius, depth);
        if (same >= 0) paths[same] = channel;
        else
        {
            if (paths.Count >= 14) paths.RemoveAt(0);
            paths.Add(channel);
        }
        return wall * (1 - loss);
    }
}
