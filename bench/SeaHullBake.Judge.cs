using System;
using System.Collections.Generic;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 补上去的板该不该留：先假装不补，照常把看得见的背面补上，换一批方向拍照片，再看补的板盖住了什么。
    // 盖住的是没补到的背面、天空，或者只有从这道缝里才看得见的舱里头，就是真有一道缝，留着；盖住的是别处也看得见的好板子（敞口船的内舷和舱底、
    // 舷缘条后头的舷板），那里不补也看不穿，补了只是在好板子前面糊一条毛边，拿掉。连在一起的一条缝里前后一段合起来算，不会一格留一格去
    static class Judge
    {
        const float Near = .25f; // 背后这么近有朝外的面就算挡住了，垂直着那块板量，不是顺着视线；两边都朝外的原装板才这么算，补出来的背面看下面 pair 那一条
        public static Soup Run(Soup whole, int bare, int views, int wide, float L, ref int plug)
        {
            if (whole.Tris <= bare) return whole; int no = 0; var s = Peep.Run(Sides.Run(whole.Pick(t => t < bare), ref no, ref no, ref no, Need), views, wide, ref no); int from = s.Tris, nt = from + whole.Tris - bare; { int at0 = s.Verts; var I = new int[nt * 3]; Array.Copy(s.I, I, s.I.Length); for (int i = bare * 3; i < whole.I.Length; i++) I[s.I.Length + i - bare * 3] = whole.I[i] + at0; s = new Soup { P = [.. s.P, .. whole.P], B = [.. s.B, .. whole.B], N = [], U = [], I = I, NU = s.NU, NB = s.NB }; }
            var P = s.P; float[] lo = [1e9f, 1e9f, 1e9f], hi = [-1e9f, -1e9f, -1e9f]; for (int t = 0; t < s.I.Length; t++) if (s.B[s.I[t] * s.NB + ShipPack.Kind] == 0) for (int k = 0; k < 3; k++) { float q = P[s.I[t] * 3 + k]; lo[k] = MathF.Min(lo[k], q); hi[k] = MathF.Max(hi[k], q); }
            var hole = new int[nt - from]; var good = new int[nt - from]; var over = new int[nt - from]; float[] dep = [], lean = [], top = []; int[] who = [], lid = []; var seen = new int[from * 2]; var cov = new int[from * 2]; var pair = new Dictionary<(int f, int b), int>(); var D = new List<(float x, float y, float z)> { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0) }; for (int i = 0; i < views; i++) { float y = 1 - 2 * (i + .5f) / views, r = MathF.Sqrt(1 - y * y), a = i * 2.39996f + 1.1f; D.Add((MathF.Cos(a) * r, y, MathF.Sin(a) * r)); }
            var px = new float[s.Verts]; var py = new float[s.Verts]; var pz = new float[s.Verts]; foreach (var (dx, dy, dz) in D)
            {
                float ux = MathF.Abs(dy) < .95f ? dz : 1, uy = 0, uz = MathF.Abs(dy) < .95f ? -dx : 0, l = MathF.Sqrt(ux * ux + uz * uz); ux /= l; uz /= l; float vx = dy * uz - dz * uy, vy = dz * ux - dx * uz, vz = dx * uy - dy * ux; float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
                for (int c = 0; c < 8; c++) { float x = (c & 1) == 0 ? lo[0] : hi[0], y = (c & 2) == 0 ? lo[1] : hi[1], z = (c & 4) == 0 ? lo[2] : hi[2], u = x * ux + y * uy + z * uz, v = x * vx + y * vy + z * vz; a0 = MathF.Min(a0, u); a1 = MathF.Max(a1, u); b0 = MathF.Min(b0, v); b1 = MathF.Max(b1, v); }
                float k = (wide - 4) / MathF.Max(a1 - a0, b1 - b0); int W = (int)((a1 - a0) * k) + 4, H = (int)((b1 - b0) * k) + 4; if (dep.Length < W * H) { dep = new float[W * H]; who = new int[W * H]; lean = new float[W * H]; top = new float[W * H]; lid = new int[W * H]; } Array.Fill(dep, -1e9f, 0, W * H); Array.Fill(top, -1e9f, 0, W * H); Array.Clear(who, 0, W * H); Array.Clear(lid, 0, W * H);
                for (int i = 0; i < px.Length; i++) { float x = P[i * 3], y = P[i * 3 + 1], z = P[i * 3 + 2]; px[i] = (x * ux + y * uy + z * uz - a0) * k + 1.5f; py[i] = (x * vx + y * vy + z * vz - b0) * k + 1.5f; pz[i] = x * dx + y * dy + z * dz; }
                for (int t = 0; t < nt; t++)
                {
                    int i = s.I[t * 3], j = s.I[t * 3 + 1], m = s.I[t * 3 + 2]; if (s.B[i * s.NB + ShipPack.Kind] != 0) continue; float x0 = px[i], y0 = py[i], x1 = px[j] - x0, y1 = py[j] - y0, x2 = px[m] - x0, y2 = py[m] - y0, A = x1 * y2 - x2 * y1; if (MathF.Abs(A) < 1e-6f) continue; bool rear = A < 0, mine = t >= from; if (mine && rear) continue;
                    int ya = Math.Max(0, (int)MathF.Ceiling(MathF.Min(0, MathF.Min(y1, y2)) + y0)), yb = Math.Min(H - 1, (int)(MathF.Max(0, MathF.Max(y1, y2)) + y0)), xa = Math.Max(0, (int)MathF.Ceiling(MathF.Min(0, MathF.Min(x1, x2)) + x0)), xb = Math.Min(W - 1, (int)(MathF.Max(0, MathF.Max(x1, x2)) + x0)); if (ya > yb || xa > xb) continue;
                    float tilt = 0; if (!mine) { var (nx, ny, nz) = Face(P, i, j, m); tilt = MathF.Min(1, MathF.Abs(A) / (float)Math.Max(1e-9, Math.Sqrt(nx * nx + ny * ny + nz * nz) * k * k)); } float q = 1 / A, zj = pz[j] - pz[i], zm = pz[m] - pz[i], gx = y2 * q, hx = -y1 * q, zx = gx * zj + hx * zm, z0 = pz[i] - (!mine && rear ? .002f : 0); for (int y = ya; y <= yb; y++)
                    {
                        float fy = y - y0, g = ((xa - x0) * y2 - x2 * fy) * q, h = (x1 * fy - (xa - x0) * y1) * q, z = z0 + g * zj + h * zm; int o = y * W + xa; for (int x = xa; x <= xb; x++, o++, g += gx, h += hx, z += zx)
                        {
                            if (g < 0 || h < 0 || g + h > 1 || z <= dep[o]) continue; if (!mine) { dep[o] = z; who[o] = t * 2 + (rear ? 3 : 2); lean[o] = tilt; } else if (z > top[o]) { top[o] = z; lid[o] = t - from + 1; }
                        }
                    }
                }
                for (int o = W * H - 1; o >= 0; o--) { int b = who[o] - 2, l2 = lid[o] - 1; if (b >= 0) seen[b]++; if (l2 < 0) continue; if (b < 0) { good[l2]++; continue; } cov[b]++; if ((b & 1) != 0) hole[l2]++; if ((b & 1) == 0 && b >> 1 < bare && (top[o] - dep[o]) * lean[o] < Near) over[l2]++; else pair[(l2, b)] = pair.GetValueOrDefault((l2, b)) + 1; }
            }
            foreach (var (k, n) in pair) if (cov[k.b] * 5 > seen[k.b] * 3) good[k.f] += n; else over[k.f] += n; // 一多半只有从补的地方才看得见的面：真是缝
            // 三成以上盖着看得见的好板子、又几乎没有漏出来的背面，就拿掉；一个点也没拍到的：太细的留着，不细的是藏在里头，拿掉
            var up = new int[nt - from]; for (int i = 0; i < up.Length; i++) up[i] = i; int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var at = new Dictionary<(int, int, int), int>(); var mid = new float[up.Length]; for (int t = from; t < nt; t++) for (int k = 0; k < 3; k++) { int v = s.I[t * 3 + k] * 3; mid[t - from] += P[v + 2] / 3; var c = ((int)MathF.Round(P[v] * 500), (int)MathF.Round(P[v + 1] * 500), (int)MathF.Round(P[v + 2] * 500)); if (at.TryGetValue(c, out int o)) up[Root(t - from)] = Root(o); else at[c] = t - from; }
            var group = new Dictionary<int, List<int>>(); for (int i = 0; i < up.Length; i++) { if (!group.TryGetValue(Root(i), out var l)) group[Root(i)] = l = []; l.Add(i); } var drop = new bool[up.Length]; int gone = 0; float scale = (wide - 4) / MathF.Max(hi[0] - lo[0], MathF.Max(hi[1] - lo[1], hi[2] - lo[2])); var area = new float[up.Length]; for (int i = 0; i < area.Length; i++) { var (x, y, z) = Face(P, s.I[(i + from) * 3], s.I[(i + from) * 3 + 1], s.I[(i + from) * 3 + 2]); area[i] = MathF.Sqrt((float)(x * x + y * y + z * z)) * .5f * scale * scale; } float reach = MathF.Max(1, .1f * L); foreach (var l in group.Values)
            {
                l.Sort((a, b) => mid[a] != mid[b] ? mid[a].CompareTo(mid[b]) : a.CompareTo(b)); int a0 = 0, a1 = 0; long g = 0, h = 0, r = 0; double sum = 0; foreach (int i in l) { while (a1 < l.Count && mid[l[a1]] <= mid[i] + reach) { g += good[l[a1]]; r += hole[l[a1]]; h += over[l[a1]]; sum += area[l[a1]]; a1++; } while (mid[l[a0]] < mid[i] - reach) { g -= good[l[a0]]; r -= hole[l[a0]]; h -= over[l[a0]]; sum -= area[l[a0]]; a0++; } if (h > 4 && g * 10 < (g + h) * 7 && r * 100 < (g + h) * 6 || g == 0 && sum > 25 || good[i] + over[i] == 0 && area[i] > 3) { drop[i] = true; gone++; } }
            }
            plug -= gone; return gone == 0 ? whole : whole.Pick(t => t < bare || !drop[t - bare]);
        }
    }
}
