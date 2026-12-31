using System;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

public sealed partial class SeaFleetView
{
    static bool OpenDeck(Hole q) => q.Deck is > 0 and < int.MaxValue && !q.Patch;
    static float CutGap(HullDef h) => Math.Clamp(MathF.Min(h.L * .018f, h.B * .115f), .12f, 1.7f);

    // 一格总表、32 格索引（该段首个洞偏移、个数），然后每个洞两格。索引和 holes() 一致。
    // 只在命中、修补或断裂时重排，随后每帧只上传实用的部分。
    static void PackHoles(Vis v, HullDef h, float now)
    {
        v.Dirty = false; v.MaxR = 0;
        v.Holes.Sort(CompareHoles);
        float half = h.L * .55f;
        Span<int> counts = stackalloc int[Seg]; counts.Clear();
        (int lo, int hi) Bins(Hole q)
        {
            float w = Extent(q) * (q.Deck > 0 ? 1.2f : q.Asp > 0 ? 1.55f : 3) + .3f;
            int At(float z) => Math.Clamp((int)((z / half * .5f + .5f) * Seg), 0, Seg - 1);
            return (At(q.P.Z - w), At(q.P.Z + w));
        }
        foreach (var q in v.Holes)
        {
            v.MaxR = MathF.Max(v.MaxR, Extent(q));
            var (lo, hi) = Bins(q);
            for (int i = lo; i <= hi; i++) if (counts[i] < Per || OpenDeck(q)) counts[i]++;
        }
        int size = Seg + 1;
        for (int i = 0; i < Seg; i++) size += 2 * counts[i];
        if (v.Bins == null || v.Bins.Length < size) Array.Resize(ref v.Bins, Math.Max(size, v.Bins?.Length * 2 ?? 0));
        if (v.InBin == null || v.InBin.Length < size / 2) Array.Resize(ref v.InBin, v.Bins.Length / 2);
        var b = v.Bins; v.BinN = size;
        b[0] = new(v.Holes.Count, half, 0, 0);
        for (int i = 0, o = 1 + Seg; i < Seg; i++)
        {
            b[1 + i] = new(o, 0, 0, 0);
            o += 2 * counts[i];
        }
        for (int k = 0; k < v.Holes.Count; k++)
        {
            var q = v.Holes[k]; var (lo, hi) = Bins(q);
            for (int i = lo; i <= hi; i++)
            {
                ref var head = ref b[1 + i]; if (head.Y >= counts[i]) continue;
                int o = (int)head.X + 2 * (int)head.Y++;
                v.InBin[o / 2] = (ushort)k;
                b[o] = new(q.P.X, q.P.Y, q.P.Z, q.R);
                b[o + 1] = q.Deck > 0 ? new(0, q.Patch ? 1 : 0, 0, -q.Burn)
                    : q.Asp > 0 ? new(q.Asp, q.Gauge, q.Split, q.Soot + 2)
                    : new(q.V.X, q.V.Y, q.V.Z, q.Soot);
            }
        }
        // 只有支脚被整块削掉才卸下小件。炮座、上层建筑由规则判定，不能凭一处弹痕把整座炮塔抹掉。
        for (int i = 1; i < h.Pieces.Length; i++)
        {
            ref readonly var p = ref h.Pieces[i];
            if (p.Def >= 0 || p.Mast >= 0 || p.Mount >= 0 || p.Half.X > 1.5f || p.Half.Z > 1.5f) continue;
            if (!WoodAt(v, p.C.X, p.C.Y - p.Half.Y, p.C.Z, -MathF.Max(.04f, MathF.Min(p.Half.X, p.Half.Z)))) v.Lost.Add(i);
        }
        if (h.OarP.Length > 0)
        {
            v.NoOar ??= new bool[h.OarP.Length];
            for (int i = 0; i < h.OarP.Length; i++)
            {
                var p = h.OarP[i].P;
                v.NoOar[i] |= !WoodAt(v, p.X, p.Y, p.Z, .16f);
            }
        }
        for (int i = 0; i < v.K.Masts.Length; i++)
        {
            ref var m = ref v.K.Masts[i];
            if (WoodAt(v, m.X, m.Dk, m.Z, -.12f)) continue;
            v.Unseated ??= new float[v.K.Masts.Length];
            if (v.Unseated[i] == 0) v.Unseated[i] = MathF.Max(.001f, v.BrokeAt >= 0 ? v.BrokeAt : now);
        }
    }

    // 人、桨架、零件和火点共用的承托检查。沿纹开裂按板长，钢板按弹道投影，补片、熏痕仍能承重。
    internal static bool WoodAt(Vis v, float x, float y, float z, float margin)
    {
        for (int i = 0; i < v.CutN; i++)
            if (MathF.Abs(z - v.Cuts[i]) < CutGap(v.K.H) + margin) return false;
        if (v.MaxR < .24f || v.BinN == 0 || v.Dirty) return true;
        int b = Math.Clamp((int)((z / v.Bins[0].Y * .5f + .5f) * Seg), 0, Seg - 1);
        var head = v.Bins[1 + b];
        for (int k = 0; k < (int)head.Y; k++)
        {
            var q = v.Holes[v.InBin[(int)head.X / 2 + k]];
            if (q.Patch || q.Deck == int.MaxValue || q.R < .15f) continue;
            float dz = z - q.P.Z, r = q.R + margin;
            if (r <= 0 || MathF.Abs(dz) > Extent(q) + MathF.Max(0, margin)) continue;
            float dy = y - q.P.Y, dx = x - q.P.X;
            if (q.Asp > 0)
            {
                // 舷侧脱板不等于甲板和舱壁一并消失。只影响同舷、实际缺口内的支点。
                float l = q.R * q.Asp + margin;
                if (l <= 0 || x * q.P.X < 0 || dy * dy / (r * r) + dz * dz / (l * l) >= 1) continue;
                float edge = v.K.H.ShapeAt(z, y);
                if (MathF.Abs(MathF.Abs(x) - edge) < MathF.Max(.18f, q.Gauge * 1.5f) + margin) return false;
            }
            else if (q.Deck > 0)
            {
                if (MathF.Abs(dy) < .85f && dx * dx + dz * dz < r * r) return false;
            }
            else
            {
                float depth = q.V.X * dx + q.V.Y * dy + q.V.Z * dz;
                if (MathF.Abs(depth) < MathF.Max(q.R * 1.2f, .7f) && dx * dx + dy * dy + dz * dz - depth * depth < r * r) return false;
            }
        }
        return true;
    }
}
