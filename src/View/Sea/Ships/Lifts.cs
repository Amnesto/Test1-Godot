using System;
using System.Collections.Generic;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

public sealed partial class SeaFleetView
{
    internal static float LiftDepth(SeaStage s, int ship, int j)
    {
        static float At(SeaSnap snap, int ship, int j, float fallback)
        {
            if ((uint)ship >= snap.Airs.Length || (uint)j >= snap.Airs[ship].LiftN) return fallback;
            return snap.Lifts[snap.Airs[ship].Lift + j];
        }
        float y = At(s.B, ship, j, 0);
        return Mathf.Lerp(At(s.A, ship, j, y), y, s.Al);
    }
}

public sealed partial class ShipKind
{
    // 老船包把台面、甲板和跑道线烘在一起。每种船读包时切一次，四档船壳、影子都用同一套活动件。
    // 井外保留原三角形，跨井的沿六个平面切开。井内只有表层和标线留给平台，其余静止夹层都要移走。
    void CutLifts(Raw r, DeckDef d)
    {
        var v = new List<Vector3>(r.V); var n = new List<Vector3>(r.N); var c = new List<Color>(r.C); var uv = new List<Vector2>(r.U);
        var tag = new List<byte>(r.C0); var mat = new List<byte>(r.C1);
        var tris = new List<int>(r.I.Length); float y = d.Y;
        // 个别老船包把救生筏、舷边短杆摆在平台上方。整件移走，别切断支脚后悬在空中。
        var blocks = new HashSet<int>();
        if (r.What == 0) for (int i = 1; i < H.Pieces.Length; i++)
        {
            ref readonly var p = ref H.Pieces[i];
            if (p.Def >= 0 || p.Mast >= 0 || p.Mount >= 0 || p.C.Y + p.Half.Y < y + .18f || p.C.Y - p.Half.Y > y + 1.5f) continue;
            foreach (var l in d.Lifts)
                if (MathF.Abs(p.C.X - l.X) + p.Half.X < l.HalfX && MathF.Abs(p.C.Z - l.Z) + p.Half.Z < l.HalfZ) blocks.Add(i);
        }
        int Add(Vector3 p, Vector3 norm, Color col, Vector2 st, int src, int lift = -1)
        {
            int i = v.Count; v.Add(p); n.Add(norm); c.Add(col); uv.Add(st);
            if (src >= 0 && lift < 0) for (int j = 0; j < 4; j++) { tag.Add(tag[src * 4 + j]); mat.Add(mat[src * 4 + j]); }
            else
            {
                tag.Add((byte)(lift < 0 ? 0 : 8)); tag.Add((byte)Math.Max(0, lift)); tag.Add(0); tag.Add(0);
                mat.Add(0); mat.Add(0); mat.Add(src >= 0 ? mat[src * 4 + 2] : (byte)13); mat.Add(255);
            }
            return i;
        }
        void Fan(ReadOnlySpan<int> a)
        {
            for (int i = 2; i < a.Length; i++) { tris.Add(a[0]); tris.Add(a[i - 1]); tris.Add(a[i]); }
        }

        // 三角形逐面裁切，最多 3 + 6 个顶点。先切水平范围，减少长甲板产生的碎三角。
        Span<int> inside = stackalloc int[10], outside = stackalloc int[10], prev = stackalloc int[10];
        for (int j = 0; j < d.Lifts.Length; j++)
        {
            var q = d.Lifts[j]; float w = q.HalfX, l = q.HalfZ;
            // 留出网格量化误差，尤其是舷外升降机原先烘死的四条竖边。
            const float gap = .035f;
            Vector3 lo = new(q.X - w - gap, y - q.Down - .65f, q.Z - l - gap), hi = new(q.X + w + gap, y + .18f, q.Z + l + gap);
            tris.Clear();
            for (int i = 0; i < r.I.Length; i += 3)
            {
                int a = r.I[i], b = r.I[i + 1], t = r.I[i + 2];
                if (j == 0 && blocks.Count > 0 && blocks.Contains(mat[4 * a] | mat[4 * a + 1] << 8)) continue;
                var mn = v[a].Min(v[b]).Min(v[t]); var mx = v[a].Max(v[b]).Max(v[t]);
                if (tag[a * 4] != 0 || mn.X >= hi.X || mx.X <= lo.X || mn.Z >= hi.Z || mx.Z <= lo.Z || mn.Y >= hi.Y || mx.Y <= lo.Y)
                {
                    tris.Add(a); tris.Add(b); tris.Add(t); continue;
                }
                inside[0] = a; inside[1] = b; inside[2] = t; int count = 3;
                for (int side = 0; side < 6 && count >= 3; side++)
                {
                    int axis = side < 2 ? 0 : side < 4 ? 2 : 1; bool lower = (side & 1) == 0;
                    float plane = lower ? lo[axis] : hi[axis];
                    if (lower ? mn[axis] >= plane : mx[axis] <= plane) continue;
                    inside[..count].CopyTo(prev); int last = prev[count - 1], on = 0, off = 0;
                    float h = (v[last][axis] - plane) * (lower ? 1 : -1);
                    for (int k = 0; k < count; k++)
                    {
                        int cur = prev[k]; float g = (v[cur][axis] - plane) * (lower ? 1 : -1);
                        if (g * h < 0)
                        {
                            float f = h / (h - g);
                            int cut = Add(v[last].Lerp(v[cur], f), n[last].Lerp(n[cur], f).Normalized(), c[last].Lerp(c[cur], f), uv[last].Lerp(uv[cur], f), last);
                            inside[on++] = cut; outside[off++] = cut;
                        }
                        if (g >= 0) inside[on++] = cur;
                        if (g <= 0) outside[off++] = cur;
                        last = cur; h = g;
                    }
                    Fan(outside[..off]); count = on;
                }
                if (count < 3 || r.What != 0 || mn.Y < y - .06f || mx.Y > hi.Y) continue;
                for (int k = 0; k < count; k++)
                {
                    int src = inside[k]; var p = v[src];
                    p.X = Math.Clamp(p.X, q.X - w + gap, q.X + w - gap);
                    p.Z = Math.Clamp(p.Z, q.Z - l + gap, q.Z + l - gap);
                    inside[k] = Add(p, n[src], c[src], uv[src], src, j);
                }
                Fan(inside[..count]);
            }
            if (r.What == 0) Well(q, j);
            r.I = tris.ToArray();
        }
        r.V = v.ToArray(); r.N = n.ToArray(); r.C = c.ToArray(); r.U = uv.ToArray(); r.C0 = tag.ToArray(); r.C1 = mat.ToArray();

        // 实体钢框和导轨。舷侧升降机外边敞开，只有靠舰体的一侧有井壁，托梁随台面升降。
        void Well(LiftDef q, int j)
        {
            float w = q.HalfX, l = q.HalfZ, down = q.Down, sign = MathF.Sign(q.X);
            float Edge(float z) => q.X < 0 ? d.Right(z) : d.Left(z);
            bool side = MathF.Abs(q.X) + w > Edge(q.Z) + 1;
            Color wall = new(.046f, .058f, .068f), frame = new(.088f, .104f, .119f), dark = new(.018f, .022f, .026f), rail = new(.157f, .18f, .196f);
            Box(0, -.28f, 0, w - .05f, .25f, l - .05f, frame, j);
            if (!side) Box(0, -down - .63f, 0, w, .02f, l, dark);
            for (int e = -1; e <= 1; e += 2)
            {
                bool back = !side || e == -sign;
                if (back) Box(e * (w + .075f), -down * .5f - .33f, 0, .04f, down * .5f + .30f, l + .04f, wall);
                float reach = side ? Math.Clamp(Edge(q.Z + e * l) - MathF.Abs(q.X), -w, w) : w;
                if (reach > -w) Box(sign * (reach - w) * .5f, -.38f, e * (l + .075f), (reach + w) * .5f, .35f, .04f, frame);
                if (!side) Box(0, -down * .5f - .66f, e * (l + .075f), w, down * .5f, .04f, wall);
                if (r.At > 1) continue;
                Box(e * (w - .11f), -.015f, 0, .075f, .047f, l - .035f, dark, j);
                Box(0, -.015f, e * (l - .11f), w - .185f, .047f, .075f, dark, j);
                if (side) Box(0, -.72f, e * (l - 1), w - .28f, .20f, .23f, frame, j);
                if (!back) continue;
                for (int k = -1; k <= 1; k += 2)
                {
                    Box(e * (w + .005f), -down * .5f - .34f, k * (l - 1), .03f, down * .5f + .28f, .24f, rail);
                    Box(e * (w + .005f), -down * .5f - .36f, k * (l - 1), .045f, down * .5f + .24f, .065f, dark);
                }
            }
            void Box(float x, float dy, float z, float rx, float ry, float rz, Color color, int lift = -1)
            {
                Vector3 ctr = new(q.X + x, y + dy, q.Z + z), size = new(rx, ry, rz);
                for (int axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, b = (axis + 2) % 3;
                    for (int e = -1; e <= 1; e += 2)
                    {
                        int start = v.Count; Vector3 norm = default; norm[axis] = e;
                        for (int k = 0; k < 4; k++)
                        {
                            var p = ctr + norm * size[axis]; p[u] += (k is 1 or 2 ? 1 : -1) * size[u]; p[b] += (k < 2 ? e : -e) * size[b];
                            Add(p, norm, color, default, -1, lift);
                        }
                        tris.Add(start); tris.Add(start + 1); tris.Add(start + 2); tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                    }
                }
            }
        }
    }
}
