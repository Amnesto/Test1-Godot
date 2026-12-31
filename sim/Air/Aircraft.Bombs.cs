using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public sealed partial class Aircraft
{
    // 坐标弹只保留投放时刻的位置。此后既不读目标单位，也不读飞机的命令。
    readonly List<Vector3> _marks = [];
    readonly List<(int Id, Vector3 Point)> _guided = [];

    ushort MarkBomb(AirBrain b, AirRec.Plane p, int left)
    {
        var a = b.A;
        float x = a.Mx, z = a.Mz;
        var r = B.Rng(b.U.O + p.I, Use.Aim, 190 + left);
        if (a.Job.T == Ord.Bomb && a.Job.R > 10)
        {
            // 圈选时优先分配已发现的目标。空地或后续弹在圈内分散，不把整批都压到圆心。
            if (left == b.T.Fit.NBomb && p.Gt >= 0 && (B.Units[p.Gt].SeenBy >> b.U.Fac & 1) != 0)
                Spot(b, p, out x, out _, out z);
            else
            {
                float d = MathF.Sqrt(r.F()) * a.Job.R * .82f;
                var (sn, cs) = MathF.SinCos(r.F() * C.TAU);
                x = Lim(x + d * sn, -C.Half, C.Half); z = Lim(z + d * cs, -C.Half, C.Half);
            }
        }
        // CEP 是中位半径。每枚单独抽取二维散布，山坡、树木和房屋仍可能更早截住弹体。
        float radius = b.T.BombCep * MathF.Sqrt(-MathF.Log2(MathF.Max(1e-6f, 1 - r.F())));
        var (s, c) = MathF.SinCos(r.F() * C.TAU);
        x += s * radius; z += c * radius;
        _marks.Add(new(x, G(x, z), z));
        return checked((ushort)_marks.Count);
    }

    void UpdateBombs()
    {
        if (_marks.Count > 0)
        {
            foreach (var (id, shot) in B.Phys.Born)
                if (shot.Track > 0) _guided.Add((id, _marks[shot.Track - 1]));
            _marks.Clear();
        }
        // 游戏中的修正只影响尚未碰撞的自由落弹。保留重力、阻力、风、碰撞和普通引信。
        // 低空越过目标、提前撞上障碍或弹体受损时，都不移到指定点强制引爆。
        for (int j = _guided.Count - 1; j >= 0; j--)
        {
            var (id, point) = _guided[j];
            int i = B.Phys.Find(id);
            if (i < 0) { _guided.RemoveAt(j); continue; }
            var f = B.Phys.Live[i];
            if (f.State != 1 || f.Dud || f.P.Y <= point.Y || f.SkipBox >= 0)
            {
                _guided.RemoveAt(j);
                continue;
            }
            var predicted = Falls(B.Ph.Ammo[f.Ammo], f.P, f.V, point.Y);
            var delta = point - predicted;
            delta.Y = 0;
            float remain = Vector3.Distance(predicted, f.P) / MathF.Max(1, f.V.Length());
            float size = delta.Length();
            if (size < .1f || remain < C.DT) continue;
            // 缩尺地图的游戏近似，修正幅度受限，不能突然转向或取得额外动能。
            float speed = f.V.Length();
            var next = f.V + delta * MathF.Min(30 * C.DT / size, .5f / remain);
            f.V = next.LengthSquared() > speed * speed ? Vector3.Normalize(next) * speed : next;
            B.Phys.Live[i] = f;
        }
    }
}
