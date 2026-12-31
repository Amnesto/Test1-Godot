using System;
using System.Collections.Generic;
using Era.Io;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 减面：和陆战 Rigid.cs 的 Decim 一个办法（二次误差、边界和换色的缝加一块垂直的平面），用双精度，又多认三样东西：不同的零件、炮座、桅各减各的，绝不并在一起；
    // 细杆、小件整件拿掉也算一种减法，和折叠边排在同一个队里比谁走样小；会动的长家伙（桅、桨、炮管）不轻易拿掉
    static class Thin
    {
        struct Quad
        {
            double A, B, C, D, E, F, G, H, I, J; public double W;
            public void Plane(double nx, double ny, double nz, double d, double w) { A += w * nx * nx; B += w * nx * ny; C += w * nx * nz; D += w * nx * d; E += w * ny * ny; F += w * ny * nz; G += w * ny * d; H += w * nz * nz; I += w * nz * d; J += w * d * d; W += w; }
            public void Add(in Quad q) { A += q.A; B += q.B; C += q.C; D += q.D; E += q.E; F += q.F; G += q.G; H += q.H; I += q.I; J += q.J; W += q.W; }
            public readonly double At(double x, double y, double z) => A * x * x + 2 * B * x * y + 2 * C * x * z + 2 * D * x + E * y * y + 2 * F * y * z + 2 * G * y + H * z * z + 2 * I * z + J;
        }
        // 只减到 cap 个三角
        public static Soup Run(Soup s, int cap, double keep = 1)
        {
            int nv = s.Verts, nt = s.Tris, nb = s.NB; if (nt <= cap || nt < 12) return s; var B = new List<byte>(s.B); var N = new List<float>(s.N); var U = new List<float>(s.U); var pid = new int[nv]; var key = new Dictionary<(int, int, int, long), int>(nv); var X = new List<double>(nv * 3);
            for (int i = 0; i < nv; i++) { long own = s.B[i * nb + ShipPack.Kind] | (long)s.Num(i, ShipPack.Which) << 8 | (long)s.Num(i, ShipPack.Part) << 24; var k = ((int)MathF.Round(s.P[i * 3] * 2000), (int)MathF.Round(s.P[i * 3 + 1] * 2000), (int)MathF.Round(s.P[i * 3 + 2] * 2000), own); if (!key.TryGetValue(k, out int q)) { q = X.Count / 3; key[k] = q; X.Add(s.P[i * 3]); X.Add(s.P[i * 3 + 1]); X.Add(s.P[i * 3 + 2]); } pid[i] = q; }
            int np = X.Count / 3; var P = X.ToArray(); var tv = (int[])s.I.Clone(); var tp = new int[nt * 3]; var live = new bool[nt]; int alive = 0; for (int t = 0; t < nt; t++) { for (int k = 0; k < 3; k++) tp[t * 3 + k] = pid[tv[t * 3 + k]]; live[t] = tp[t * 3] != tp[t * 3 + 1] && tp[t * 3 + 1] != tp[t * 3 + 2] && tp[t * 3] != tp[t * 3 + 2]; if (live[t]) alive++; }
            bool Differ(int a, int b) { if (a == b) return false; for (int k = ShipPack.Mat; k < nb; k++) if (B[a * nb + k] != B[b * nb + k]) return true; double d = 0; for (int k = 0; k < 3; k++) d += Math.Abs(Math.Sqrt(B[a * nb + k]) - Math.Sqrt(B[b * nb + k])); return d > 2; }
            // 连在一起的一块块
            var up = new int[np]; for (int i = 0; i < np; i++) up[i] = i; int Root(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
            for (int t = 0; t < nt; t++) if (live[t]) { int a = Root(tp[t * 3]); up[Root(tp[t * 3 + 1])] = a; a = Root(a); up[Root(tp[t * 3 + 2])] = a; }
            // 一样的东西要减成一样的：每块用自己第一个点当原点算，走样一样大时按块里的次序定先后
            var home = new int[np]; var rank = new int[np]; var count = new int[np]; Array.Fill(home, -1); for (int i = 0; i < np; i++) { int r = Root(i); if (home[r] < 0) home[r] = i; rank[i] = count[r]++; } var O = new double[np * 3]; for (int i = 0; i < np; i++) { int h = home[Root(i)]; for (int k = 0; k < 3; k++) O[i * 3 + k] = P[h * 3 + k]; } for (int i = 0; i < P.Length; i++) P[i] = Math.Floor((P[i] - O[i]) * 1e5 + .4371) * 1e-5;
            var head = new int[np]; Array.Fill(head, -1); var next = new int[nt * 3]; var tail = new int[np]; Array.Fill(tail, -1); var Q = new Quad[np]; var edge = new Dictionary<long, (int t, int n, bool seam, int fold)>(nt * 2);
            (double x, double y, double z) Cross(int a, int b, int c) { double ux = P[b * 3] - P[a * 3], uy = P[b * 3 + 1] - P[a * 3 + 1], uz = P[b * 3 + 2] - P[a * 3 + 2], vx = P[c * 3] - P[a * 3], vy = P[c * 3 + 1] - P[a * 3 + 1], vz = P[c * 3 + 2] - P[a * 3 + 2]; return (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx); }
            double Dist2(int a, int b) { double x = P[a * 3] - P[b * 3], y = P[a * 3 + 1] - P[b * 3 + 1], z = P[a * 3 + 2] - P[b * 3 + 2]; return x * x + y * y + z * z; }
            // 三角在自己的平面里、垂直于边 ab 朝外的方向
            (double x, double y, double z) Out(int t, int a, int b) { int c = tp[t * 3] + tp[t * 3 + 1] + tp[t * 3 + 2] - a - b; double ex = P[b * 3] - P[a * 3], ey = P[b * 3 + 1] - P[a * 3 + 1], ez = P[b * 3 + 2] - P[a * 3 + 2], cx = P[a * 3] - P[c * 3], cy = P[a * 3 + 1] - P[c * 3 + 1], cz = P[a * 3 + 2] - P[c * 3 + 2], e2 = ex * ex + ey * ey + ez * ez, k = e2 < 1e-18 ? 0 : (cx * ex + cy * ey + cz * ez) / e2; cx -= k * ex; cy -= k * ey; cz -= k * ez; double l = Math.Sqrt(cx * cx + cy * cy + cz * cz); return l < 1e-9 ? (0, 0, 0) : (cx / l, cy / l, cz / l); }
            bool Sharp(int t, int t2, int a, int b) { var m = Out(t, a, b); var n = Out(t2, a, b); return m.x * n.x + m.y * n.y + m.z * n.z > .5; }
            for (int t = 0; t < nt; t++) if (live[t])
                {
                    int a = tp[t * 3], b = tp[t * 3 + 1], c = tp[t * 3 + 2]; var (nx, ny, nz) = Cross(a, b, c); double l = Math.Sqrt(nx * nx + ny * ny + nz * nz), ar = l * .5; if (ar > 1e-10) { nx /= l; ny /= l; nz /= l; double d = -(nx * P[a * 3] + ny * P[a * 3 + 1] + nz * P[a * 3 + 2]), w = Math.Max(ar, .15 * Math.Max(Dist2(a, b), Math.Max(Dist2(b, c), Dist2(c, a)))); Q[a].Plane(nx, ny, nz, d, w); Q[b].Plane(nx, ny, nz, d, w); Q[c].Plane(nx, ny, nz, d, w); }
                    for (int k = 0; k < 3; k++) { int q = tp[t * 3 + k]; next[t * 3 + k] = -1; if (tail[q] < 0) head[q] = t * 3 + k; else next[tail[q]] = t * 3 + k; tail[q] = t * 3 + k; int r = tp[t * 3 + (k + 1) % 3]; long ek = (long)Math.Min(q, r) << 32 | (uint)Math.Max(q, r); edge[ek] = edge.TryGetValue(ek, out var o) ? (o.t, o.n + 1, o.seam || Differ(tv[o.t * 3], tv[t * 3]), o.fold >= 0 ? o.fold : Sharp(o.t, t, q, r) ? t : -1) : (t, 1, false, -1); }
                }
            // 薄刃（机翼后缘、舵叶边、两面都画的薄板的边）：两个面几乎叠在一起，顺着面往里缩几乎不算走样，可是轮廓会缺一块。补一块竖在刃口上的平面管住它
            foreach (var (ek, o) in edge) if (o.fold >= 0)
                {
                    int a = (int)(ek >> 32), b = (int)(ek & 0xffffffff); var m = Out(o.t, a, b); var m2 = Out(o.fold, a, b); double x = m.x + m2.x, y = m.y + m2.y, z = m.z + m2.z, l = Math.Sqrt(x * x + y * y + z * z); if (l < 1e-9) continue; x /= l; y /= l; z /= l; double d = -(x * P[a * 3] + y * P[a * 3 + 1] + z * P[a * 3 + 2]), w = Dist2(a, b); Q[a].Plane(x, y, z, d, w); Q[b].Plane(x, y, z, d, w);
                }
            foreach (var (ek, o) in edge) if (o.n == 1 || o.seam)
                {
                    int a = (int)(ek >> 32), b = (int)(ek & 0xffffffff), t = o.t; var (nx, ny, nz) = Cross(tp[t * 3], tp[t * 3 + 1], tp[t * 3 + 2]); double ex = P[b * 3] - P[a * 3], ey = P[b * 3 + 1] - P[a * 3 + 1], ez = P[b * 3 + 2] - P[a * 3 + 2], mx = ey * nz - ez * ny, my = ez * nx - ex * nz, mz = ex * ny - ey * nx, l = Math.Sqrt(mx * mx + my * my + mz * mz); if (l < 1e-12) continue;
                    mx /= l; my /= l; mz /= l; double d = -(mx * P[a * 3] + my * P[a * 3 + 1] + mz * P[a * 3 + 2]), w = (ex * ex + ey * ey + ez * ez) * (o.n == 1 ? 1.0 : .5); Q[a].Plane(mx, my, mz, d, w); Q[b].Plane(mx, my, mz, d, w);
                }
            var ver = new int[np]; var gone = new bool[np]; var pq = new PriorityQueue<(int u, int v, int a, int b), (double, int, int, int)>(edge.Count * 2);
            // 整件拿掉：v 是 −1，u 是这一块的根。走样按这一块中等的那个尺寸算（细杆看粗细，薄板看宽窄）
            var part = new Dictionary<int, List<int>>(); for (int t = 0; t < nt; t++) if (live[t]) { int r = Root(tp[t * 3]); if (!part.TryGetValue(r, out var L)) part[r] = L = []; L.Add(t); }
            foreach (var (r, L) in part) { if (part.Count < 2) break; double mid = Middle(L, tp, P); int kd = s.B[tv[L[0] * 3] * nb + ShipPack.Kind]; double k = kd is ShipPack.Mast or ShipPack.Oar or (>= 17 and <= 21) ? 5 : kd is ShipPack.Gun or ShipPack.Screw or ShipPack.Rudder ? 3 : keep, e = .5 * mid * k; pq.Enqueue((r, -1, 0, 0), (e * e, -1, 0, 0)); }
            double Cost(int u, int v) { var q = Q[u]; q.Add(Q[v]); return q.W <= 0 ? 0 : Math.Max(0, q.At(P[v * 3], P[v * 3 + 1], P[v * 3 + 2])) / q.W; }
            void Push(int a, int b) { double x = Cost(a, b), y = Cost(b, a), l = Dist2(a, b) * 1e-6; if (x < y || x == y && rank[a] > rank[b]) pq.Enqueue((a, b, ver[a], ver[b]), (x + l, rank[a], rank[b], ver[b])); else pq.Enqueue((b, a, ver[b], ver[a]), (y + l, rank[b], rank[a], ver[a])); }
            foreach (var ek in edge.Keys) Push((int)(ek >> 32), (int)(ek & 0xffffffff)); var near = new HashSet<int>();
            double last = -1; int floor = cap - cap / 12; // 减够了以后，走样一样大的接着减完：不然同一排舷窗会有的在有的不在
            while (pq.TryDequeue(out var c, out var why))
            {
                if (alive <= cap && (alive <= floor || why.Item1 > last * 1.000001)) break; last = why.Item1;
                int u = c.u, v = c.v; if (v < 0) { foreach (int t in part[u]) if (live[t]) { live[t] = false; alive--; } continue; }
                if (gone[u] || gone[v] || ver[u] != c.a || ver[v] != c.b) continue; bool ok = true, any = false;
                for (int h = head[u]; h >= 0 && ok; h = next[h]) { int t = h / 3; if (!live[t]) continue; any = true; int a = tp[t * 3], b = tp[t * 3 + 1], d = tp[t * 3 + 2]; if (a == v || b == v || d == v) continue; var n0 = Cross(a, b, d); var n1 = Cross(a == u ? v : a, b == u ? v : b, d == u ? v : d); double l0 = Math.Sqrt(n0.x * n0.x + n0.y * n0.y + n0.z * n0.z), l1 = Math.Sqrt(n1.x * n1.x + n1.y * n1.y + n1.z * n1.z); if (l1 < 1e-8 || n0.x * n1.x + n0.y * n1.y + n0.z * n1.z < .25 * l0 * l1) ok = false; }
                if (!ok || !any) continue;
                for (int h = head[u]; h >= 0; h = next[h])
                {
                    int t = h / 3; if (!live[t]) continue; if (tp[t * 3] == v || tp[t * 3 + 1] == v || tp[t * 3 + 2] == v) { live[t] = false; alive--; continue; }
                    int me = tv[h], best = -1; float bd = .55f; for (int g = head[v]; g >= 0; g = next[g]) { if (!live[g / 3]) continue; int w = tv[g]; if (Differ(me, w)) continue; float d = N[w * 3] * N[me * 3] + N[w * 3 + 1] * N[me * 3 + 1] + N[w * 3 + 2] * N[me * 3 + 2]; if (d > bd) { bd = d; best = w; } }
                    if (best < 0) { best = N.Count / 3; for (int k = 0; k < 3; k++) N.Add(N[me * 3 + k]); for (int k = 0; k < s.NU; k++) U.Add(U[me * s.NU + k]); for (int k = 0; k < nb; k++) B.Add(B[me * nb + k]); } tp[h] = v; tv[h] = best;
                }
                if (head[u] >= 0) { if (tail[v] < 0) head[v] = head[u]; else next[tail[v]] = head[u]; tail[v] = tail[u]; } Q[v].Add(Q[u]); gone[u] = true; ver[v]++;
                // 顺手把死掉的三角从链上摘下来，不然链越拖越长
                int prev = -1; near.Clear(); for (int h = head[v]; h >= 0; h = next[h]) { int t = h / 3; if (!live[t]) { if (prev < 0) head[v] = next[h]; else next[prev] = next[h]; if (tail[v] == h) tail[v] = prev; continue; } prev = h; for (int k = 0; k < 3; k++) { int q = tp[t * 3 + k]; if (q != v) near.Add(q); } } foreach (int q in near) Push(v, q);
            }
            // 每个角用自己的属性、自己位置点的坐标，重新合并
            var o2 = new Soup { NU = s.NU, NB = nb }; var OP = new List<float>(); var ON = new List<float>(); var OU = new List<float>(); var OB = new List<byte>(); var OI = new List<int>(); var map = new Dictionary<(int, int), int>();
            for (int t = 0; t < nt; t++) if (live[t]) for (int k = 0; k < 3; k++) { int v = tv[t * 3 + k], p = tp[t * 3 + k]; if (!map.TryGetValue((v, p), out int q)) { q = OP.Count / 3; map[(v, p)] = q; for (int i = 0; i < 3; i++) { OP.Add((float)(P[p * 3 + i] + O[p * 3 + i])); ON.Add(N[v * 3 + i]); } for (int i = 0; i < s.NU; i++) OU.Add(U[v * s.NU + i]); for (int i = 0; i < nb; i++) OB.Add(B[v * nb + i]); } OI.Add(q); }
            o2.P = [.. OP]; o2.N = [.. ON]; o2.U = [.. OU]; o2.B = [.. OB]; o2.I = [.. OI]; return o2;
        }
        // 一块东西三个主方向里中间的那个尺寸（米）
        static double Middle(List<int> L, int[] tp, double[] P)
        {
            double n = 0, mx = 0, my = 0, mz = 0; var seen = new HashSet<int>(); foreach (int t in L) for (int k = 0; k < 3; k++) if (seen.Add(tp[t * 3 + k])) { int p = tp[t * 3 + k] * 3; n++; mx += P[p]; my += P[p + 1]; mz += P[p + 2]; }
            mx /= n; my /= n; mz /= n; double a = 0, b = 0, c = 0, d = 0, e = 0, f = 0; foreach (int q in seen) { double x = P[q * 3] - mx, y = P[q * 3 + 1] - my, z = P[q * 3 + 2] - mz; a += x * x; b += y * y; c += z * z; d += x * y; e += x * z; f += y * z; } a /= n; b /= n; c /= n; d /= n; e /= n; f /= n;
            double q0 = (a + b + c) / 3, p1 = d * d + e * e + f * f, p2 = (a - q0) * (a - q0) + (b - q0) * (b - q0) + (c - q0) * (c - q0) + 2 * p1; if (p2 < 1e-18) return 2 * Math.Sqrt(Math.Max(0, q0)); double p3 = Math.Sqrt(p2 / 6), A = (a - q0) / p3, B = (b - q0) / p3, C = (c - q0) / p3, D = d / p3, E = e / p3, F = f / p3, r = Math.Clamp((A * (B * C - F * F) - D * (D * C - F * E) + E * (D * F - B * E)) / 2, -1, 1), h = Math.Acos(r) / 3, l1 = q0 + 2 * p3 * Math.Cos(h), l3 = q0 + 2 * p3 * Math.Cos(h + 2 * Math.PI / 3), l2 = 3 * q0 - l1 - l3; return 2 * Math.Sqrt(Math.Max(0, l2));
        }
    }
}
