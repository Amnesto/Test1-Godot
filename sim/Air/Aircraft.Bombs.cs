using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public sealed partial class Aircraft
{
    // 坐标弹只保留投放时刻的位置。此后既不读目标单位，也不读飞机的命令。
    readonly List<Vector3> _marks = [];
    readonly List<(int Id, Vector3 Point)> _guided = [];

    // 逐枚分配，整个编队共用一张表。投放时重新看目标是否仍在圈内、可见且存活。
    // 按分配数轮转，同数先取靠近当前预估弹着点的单位，尽量少让后续炸弹折返。
    bool AreaMark(AirBrain b, AirRec.Plane p, out float x, out float z)
    {
        var a = b.A;
        x = a.Mx; z = a.Mz;
        int pick = -1, fewest = int.MaxValue;
        float best = float.PositiveInfinity;
        var predicted = Falls(b.T.Fit.Bomb, p.Pos - p.Ay * 1.2f, p.Vel, G(x, z));
        foreach (var e in B.Units)
        {
            if (!e.Here || e.Cls == Cls.Air || e.RideIn >= 0 || e.Veh is { Dead: true } ||
                !B.Foe(e, b.U) || (e.SeenBy >> b.U.Fac & 1) == 0) continue;
            float tx = e.Veh?.X ?? e.X, tz = e.Veh?.Z ?? e.Z;
            if (MathF.Abs(tx) > B.Half || MathF.Abs(tz) > B.Half ||
                M0.Hyp(tx - a.Mx, tz - a.Mz) > a.Job.R) continue;
            int n = 0;
            foreach (int id in a.Assigned) if (id == e.Id) n++;
            float d = M0.Hyp(tx - predicted.X, tz - predicted.Z);
            if (n > fewest || n == fewest && d >= best) continue;
            pick = e.Id; x = tx; z = tz; fewest = n; best = d;
        }
        if (pick < 0) return false;
        a.Assigned.Add(pick);
        return true;
    }

    ushort MarkBomb(AirBrain b, AirRec.Plane p, int left)
    {
        var a = b.A;
        float x = a.Mx, z = a.Mz;
        var r = B.Rng(b.U.O + p.I, Use.Aim, 190 + left);
        if (a.Job.T == Ord.Bomb && a.Job.R > 9 && !AreaMark(b, p, out x, out z))
        {
            // 没有可见敌军才覆盖空地。各机按同一条螺旋分散，避免随机扎堆。
            int n = a.Assigned.Count;
            int total = Math.Max(n + 1, b.T.Fit.NBomb * a.Left);
            float d = MathF.Sqrt((n + .5f) / total) * a.Job.R * .86f;
            var (sn, cs) = MathF.SinCos(a.DirIn + 2.3999632f * n);
            x = Lim(x + d * sn, -B.Half, B.Half); z = Lim(z + d * cs, -B.Half, B.Half);
            a.Assigned.Add(-1);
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
