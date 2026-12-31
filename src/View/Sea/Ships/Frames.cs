using System;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

public sealed partial class SeaFleetView
{
    // 船身坐标缓存，破口变动后第一次拉近镜头才重算。完整肋段和断头各一批，所有木船共用。
    internal readonly record struct Rib(Transform3D T, Vector4 Tint, int End);
    Row16<ShipInst>[] _frames = [];
    Rid[] _ribMesh = [];
    void LoadFrames(SeaStage s)
    {
        var mat = Mat("sea_ship_wreck");
        _ribMesh = [RibMesh(false), RibMesh(true)];
        _frames = [new(_ribMesh[0], mat, s.Scenario, 32, Big), new(_ribMesh[1], mat, s.Scenario, 32, Big)];
    }
    void FreeFrames()
    {
        foreach (var r in _frames) r.Free();
        foreach (var m in _ribMesh) RenderingServer.FreeRid(m);
        _frames = []; _ribMesh = [];
    }
    void DrawFrames(Vis v, ReadOnlySpan<Bit> bits)
    {
        if (!v.RibsReady) { v.RibsReady = true; FitFrames(v); }
        if (v.Ribs == null) return;
        foreach (var r in v.Ribs)
        {
            var t = v.At;
            if (!bits.IsEmpty)
            {
                float z = r.T.Origin.Z, half = .5f * r.T.Basis.X.Z;
                int i = 0;
                while (i < bits.Length && (z - half < bits[i].Lo || z + half > bits[i].Hi)) i++;
                if (i == bits.Length) continue;
                t = bits[i].T;
            }
            _frames[r.End].Add() = new ShipInst(t * r.T, r.Tint);
        }
    }

    static void FitFrames(Vis v)
    {
        v.Ribs?.Clear();
        var h = v.K.H;
        if (h.Twin || !v.Holes.Exists(q => q.Asp > 0)) return;
        var k = Timber.Of(h);
        float w = k.Wf, step = k.Sf, depth = Math.Clamp(w * 1.12f, .07f, .28f);
        if (w <= 0) return;
        var ribs = v.Ribs ??= [];
        // 事件只记折断几根，按离命中点最近的肋位分配。先摆断肋，避免重叠的洞又补上整根。
        for (int pass = 0; pass < 2; pass++)
        foreach (var q in v.Holes)
        {
            if (q.Asp <= 0 || q.R < .08f || MathF.Abs(q.P.X) < .05f) continue;
            float rz = q.R * q.Asp, side = MathF.Sign(q.P.X);
            int lo = (int)MathF.Ceiling((q.P.Z - rz - w * .5f) / step), hi = (int)MathF.Floor((q.P.Z + rz + w * .5f) / step);
            if (lo > hi) continue;
            int n = Math.Clamp(q.Ribs, 0, hi - lo + 1);
            int first = Math.Clamp((int)MathF.Round(q.P.Z / step - .5f * (n - 1)), lo, hi + 1 - n);
            for (int j = lo; j <= hi; j++)
            {
                if (ribs.Count >= 48) return;
                bool cut = j >= first && j < first + n;
                if (cut != (pass == 0)) continue;
                // 大片塌落只露两侧的幸存肋骨，断茬留几根，避免在破口后面排一整道栅栏。
                if (cut ? j != first && j != first + n - 1 && j != first + n / 2 : j != lo && j != hi) continue;
                float z = j * step, u = MathF.Min(1, MathF.Abs(z - q.P.Z) / rz);
                if (MathF.Abs(z) + w > h.L * .5f || !cut && u < .28f && q.Kind == PlankKind.Shot) continue;
                float seed = j * 5.7f + side * 2.2f + v.Seed, r = q.R * MathF.Sqrt(1 - .70f * u * u);
                float bottom = -h.Dr + depth + .06f, top = MathF.Min(h.Fb, h.DeckY(z)) - depth * .6f;
                float a = q.P.Y - r, b = q.P.Y + r;
                if (b <= bottom || a >= top) continue;
                bool used = false;
                foreach (var old in ribs)
                {
                    var p = old.T.Origin;
                    if (p.X * side > 0 && p.Z == z && p.Y >= a - .28f && p.Y <= b + .28f) { used = true; break; }
                }
                if (used) continue;
                if (!cut) Section(MathF.Max(bottom, a - .20f), MathF.Min(top, b + .20f));
                else
                {
                    float reach = MathF.Min(.48f, r * .62f);
                    if (a > bottom) Section(MathF.Max(bottom, a - .24f), MathF.Min(top, a + reach * (.65f + .35f * SeaWreckRand(seed))));
                    if (b < top) Section(MathF.Min(top, b + .24f), MathF.Max(bottom, b - reach * (.58f + .42f * SeaWreckRand(seed + 3))));
                }

                // 两侧取较窄的截面，再往里让出板厚。短段顺着船底的弧度转折。
                Vector3 Point(float y)
                {
                    float x = MathF.Min(h.ShapeAt(z - .5f * w, y), h.ShapeAt(z + .5f * w, y));
                    return new(side * (x - k.Thickness(z, y) - depth * .5f - .015f), y, z);
                }
                void Section(float from, float to)
                {
                    if (MathF.Abs(to - from) < .08f) return;
                    var p = Point(from);
                    int count = (int)MathF.Ceiling(MathF.Abs(to - from) / .50f);
                    if (ribs.Count + count > 48) return;
                    for (int i = 1; i <= count; i++)
                    {
                        var end = Point(Mathf.Lerp(from, to, (float)i / count));
                        var d = end - p;
                        if (MathF.Min(p.X * side, end.X * side) <= depth || MathF.Abs(d.X) >= 1.4f * MathF.Abs(d.Y)) return;
                        var t = new Transform3D(new Basis(Vector3.Back * w, d.Cross(Vector3.Back).Normalized() * depth, d), p);
                        ribs.Add(new(t, new(.4f + .31f * SeaWreckRand(seed + 4), q.Soot * .60f, .34f, 0), cut && i == count ? 1 : 0));
                        p = end;
                    }
                }
            }
        }
    }

    // 局部 Z 顺木纹，从根部到断头。折面上露出的新木色比肋身浅。
    static Rid RibMesh(bool broken)
    {
        var p = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var ix = new List<int>();
        var oak = new Color(.103f, .059f, .031f, .92f); var end = new Color(.27f, .155f, .077f, .96f);
        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
        {
            int i = p.Count; var normal = (d - a).Cross(b - a).Normalized();
            p.AddRange([a, b, d, e]); ix.AddRange([i, i + 1, i + 2, i, i + 2, i + 3]);
            for (int j = 0; j < 4; j++) { n.Add(normal); c.Add(col); }
        }
        float[] tip = broken ? [.78f, 1, .64f, .91f, .81f] : [1, 1];
        Vector3 P(int i, int y, bool top) => new((float)i / (tip.Length - 1) - .5f, y * .5f, top ? tip[i] : 0);
        int last = tip.Length - 1;
        for (int i = 0; i < last; i++)
        {
            Quad(P(i, -1, false), P(i, -1, true), P(i + 1, -1, true), P(i + 1, -1, false), oak);
            Quad(P(i, 1, false), P(i + 1, 1, false), P(i + 1, 1, true), P(i, 1, true), oak);
            Quad(P(i, -1, true), P(i, 1, true), P(i + 1, 1, true), P(i + 1, -1, true), broken ? end : oak);
        }
        Quad(P(0, -1, false), P(0, 1, false), P(0, 1, true), P(0, -1, true), oak);
        Quad(P(last, -1, false), P(last, -1, true), P(last, 1, true), P(last, 1, false), oak);
        Quad(P(0, -1, false), P(last, -1, false), P(last, 1, false), P(0, 1, false), oak);
        return FxMesh.Make([.. p], [.. ix], null, [.. n], [.. c]);
    }
}
