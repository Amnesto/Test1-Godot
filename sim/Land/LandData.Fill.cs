using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Era.Sim;

// 有城墙的地图：原来的墙常常在野地里断头，城里只有零零落落十几座房。这里把墙接到地图边上（或者合成一圈），
// 城里顺着街巷排满民房；库斯科城上的三道石墙改成真正的尖锯齿，墙后的地也跟着成台阶。
// 加出来的房子排在原来的后面，原来的号不变；形状、门窗、屋里照同一张图上的老房子抄，画面由 Homes、Ramparts 现搭
public sealed partial class LandData
{
    public int Num = -1; string _file;                                                       // 第几张图（文件名里的号）
    List<House> _add; List<(float z0, float[] x, float[] z)> _teeth;

    static float Hs(int a, int b, int c) { uint h = (uint)(a * 374761393 + b * 668265263) ^ (uint)(c * 1274126177); h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xffffff) / 16777216f; }
    House Add(House t, float x, float z, float a) { var h = t.Twin(); h.I = Houses.Length + _add.Count; h.Rec = h.Rw = -1; h.New = true; h.X = x; h.Z = z; h.A = a; h.C = Cos(a); h.S = Sin(a); h.By = Bare(x, z); h.Gd = 0; h.Cut = false; h.V = Hs(h.I, 3, Num); _add.Add(h); return h; }
    IEnumerable<House> AllHouses() { foreach (var h in Houses) yield return h; foreach (var h in _add) yield return h; }

    void Fill()
    {
        _add = []; var gate = Houses.FirstOrDefault(h => h.K == "gate");
        switch (Num)
        {
            case 0: Kadesh(); break;
            case 1: Longer(1, .13f, 1040); Streets(gate, 52, 250, 330, 230, .95f); break;       // 特洛伊
            case 127: Longer(1, .13f, 1040); Streets(gate, 62, 240, 330, 230, .95f); break;     // 尼尼微
            case 46: Longer(0, 0, 1040); Streets(gate, 66, 300, 330, 230, .8f); break;          // 平壤
            case 123: Longer(0, 0, 1040); Streets(gate, 30, 170, 330, 200, .9f); break;
            case 125: Longer(0, 0, 1040); Streets(gate, 24, 290, 420, 330, .9f); break;         // 天津
            case 115: Longer(1, 2, 1040); Streets(gate, 26, 290, 190, 190, .9f); break;         // 张家湾
            case 88: case 95: Longer(0, 0, 1040); break;
            case 38: Teeth(); break;
        }
        if (_add.Count == 0) return; int n = Houses.Length; Houses = [.. Houses, .. _add]; var box = new List<Box>(Boxes); foreach (var h in _add) box.Add(new Box { Id = box.Count, X = h.X, Z = h.Z, C = h.C, S = h.S, W = h.W / 2, D = h.D / 2, H = h.H, R = h.R, Y = h.By, Bar = true, Hs = [h.I] }); Boxes = [.. box]; _add = null; Array.Resize(ref Moved, Houses.Length); for (int q = n; q < Houses.Length; q++) if (!Walled(Houses[q])) Moved[q] = new(.001f, 0, 0); /* 不是零：脚下和门前的草木要清得宽一点 */
        // 房子周围是踩实的院子和巷子，不长庄稼
        var yd = new short[NN * NN]; Array.Fill(yd, short.MaxValue); Tread(yd); for (int k = 0; k < NN * NN; k++) if (yd[k] < 1600 && Code[k] is (0 or 2 or 14)) { Code[k] = 11; Crop[k] = 0; }
    }
    // 画面用：每格离院子多远（米 ×800，文件里的 YARD 层），把后加的、挪过的房子补进去；城里的巷子、墙根的马道都是踩实的土
    public void Tread(short[] yd)
    {
        int G = (int)MathF.Sqrt(yd.Length); float B = G * 2; void Near(House h, float pad) { float r = h.R + pad + 7; int x0 = Math.Max(0, (int)((h.X - r + B) / 4)), x1 = Math.Min(G - 1, (int)((h.X + r + B) / 4)), z0 = Math.Max(0, (int)((h.Z - r + B) / 4)), z1 = Math.Min(G - 1, (int)((h.Z + r + B) / 4)); for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++) { h.Local(i * 4 + 2 - B, j * 4 + 2 - B, out float a, out float b); float d = M0.Hyp(MathF.Max(0, Abs(a) - h.W / 2), MathF.Max(0, Abs(b) - h.D / 2)) - pad; int k = j * G + i; yd[k] = (short)MathF.Min(yd[k], MathF.Max(-8000, d * 800)); } }
        bool town = false; foreach (var h in Houses) if (h.New && !Walled(h)) { town = true; break; } foreach (var h in Houses) { if (Walled(h)) { if (town) Near(h, 5); } else if (h.New || town && MathF.Max(Abs(h.X), Abs(h.Z)) < 590 && string.IsNullOrEmpty(h.K)) Near(h, h.New ? 7 : 4); else if (Moved.Length > h.I && M0.Hyp(Moved[h.I].X, Moved[h.I].Z) > 1) Near(h, 2.5f); }
    }

    // 墙头往外接。turn：每段最多拐多少（弧度），往城里那一侧拐，拐到正对着地图边为止；0 一直往前。碰到水、房子就停
    void Longer(int inward, float turn, float lim)
    {
        var W = Houses.Where(Roofy).ToArray(); foreach (var h in W) for (int e = 0; e < 2; e++)
            {
                if (h.K == "gate") continue; var (x, z) = End(h, e); if (MathF.Max(Abs(x), Abs(z)) > lim - 20) continue; bool free = true; var d = new Vector2(x - h.X, z - h.Z); d /= d.Length();
                foreach (var q in W) if (q != h) for (int f = 0; f < 2 && free; f++) { var (X, Z) = End(q, f); var v = new Vector2(X - x, Z - z); float l = v.Length(); if (l < 7 || l < 70 && Vector2.Dot(v / l, d) > .75f) free = false; } if (!free) continue; // 接着别的墙，或者对面就是墙：那是留给路的口子
                var p = new Vector2(x, z); var gt = Houses.FirstOrDefault(g => g.K == "gate") ?? h; var to = new Vector2(-gt.S, -gt.C); if (Abs(to.X) > Abs(to.Y)) to = new(Sign(to.X), 0); else to = new(0, Sign(to.Y)); // to：朝城里的正方向
                var outw = new Vector2(h.S, h.C); int sg = d.X * outw.Y - d.Y * outw.X > 0 ? 1 : -1, no = h.Seg;
                for (int i = 0; i < 90; i++)
                {
                    if (inward != 0 && turn > 0) { float c = Vector2.Dot(d, to), s = d.X * to.Y - d.Y * to.X, a = Atan2(s, c); a = Math.Clamp(a, -turn, turn); d = new(d.X * Cos(a) - d.Y * Sin(a), d.X * Sin(a) + d.Y * Cos(a)); }
                    float step = h.W * .96f; var m = p + d * (step / 2); var q = p + d * step; if (MathF.Max(Abs(m.X), Abs(m.Y)) > lim) break; if (Shore(m.X, m.Y) < 2 || Shore(q.X, q.Y) < 2) break; if (Houses.Any(o => !Walled(o) && !Trifle(o) && M0.Hyp(o.X - m.X, o.Z - m.Y) < o.R + step * .5f)) break;
                    // 外侧（房屋坐标 +z）保持在原来那一边
                    var w = sg > 0 ? d : -d; Add(h, m.X, m.Y, Atan2(-w.Y, w.X)).Seg = ++no; p = q;
                }
            }
    }

    // 卡迭石：土丘上的城，四面都有墙；西北开一座门
    void Kadesh()
    {
        var W = Houses.Where(Roofy).ToArray(); var t = W[4]; var c = new Vector2(402, -345); var P = new List<Vector2> { new(488, -372), new(482, -398), new(464, -421), new(438, -434), new(408, -438), new(377, -434), new(350, -421), new(329, -400), new(317, -373), new(312, -343), new(311, -312), new(313, -286), new(318, -268) };
        var gt = Raw(Path.Combine(Path.GetDirectoryName(_file), "m127.land")).Houses.First(h => h.K == "gate"); float all = 0; for (int i = 1; i < P.Count; i++) all += (P[i] - P[i - 1]).Length(); int n = (int)Round(all / 13.9f), g = n * 2 / 3; float st = all / n; int no = 0;
        for (int i = 0; i < n; i++)
        {
            var a = Spot(P, i * st); var b = Spot(P, (i + 1) * st); var m = (a + b) / 2; var d = Vector2.Normalize(b - a); if (Vector2.Dot(new(-d.Y, d.X), m - c) < 0) d = -d; // 房屋坐标 +z 是 (S,C)=(−dz,dx)，朝城外
            float A = Atan2(-d.Y, d.X); if (i == g) { var h = Add(gt, m.X, m.Y, A); h.H = t.H; Passages = [.. Passages, new Passage { X = m.X, Z = m.Y, Nx = h.S, Nz = h.C, L = h.D / 2 + 6, W = 5.7f, K = "门" }]; } else { var h = Add(t, m.X, m.Y, A); h.W = (b - a).Length() + .6f; h.R = M0.Hyp(h.W, h.D) / 2; h.Seg = ++no; }
        }
        { var h = _add.First(q => q.K == "gate"); Vector2 c0 = new(h.X, h.Z), o = new(h.S, h.C); var way = new List<Vector2> { c0 - o * 42, c0 - o * 16, c0, c0 + o * 16 }; Curve(way, c0 + o * 16, o, new(262, -246), Vector2.Normalize(new(-.35f, .94f))); way.Add(new(262, -246)); Roads = [.. Roads, new Road { L = new Polyline([.. way.Select(q => q.X)], [.. way.Select(q => q.Y)]), W = 3, K = Roads[0].K, T = Roads[0].T }]; } // 出西北门下坡到河边的渡口
        var ring = P.Concat(W.Reverse().Select(h => new Vector2(h.X, h.Z))).ToList(); bool In(float x, float z) { bool o = false; for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++) { var a = ring[i]; var b = ring[j]; if (a.Y > z != b.Y > z && x < (b.X - a.X) * (z - a.Y) / (b.Y - a.Y) + a.X) o = !o; } return o; }
        Lanes(new(402, -345), .32f, -95, 95, -110, 110, 6, 60, (x, z) => In(x, z) ? .95f : 0);
    }

    // 城门里的街巷。band 墙根到头一排房子留多宽（兵在那儿列队），deep 往里排多深，half 左右各多宽，most 最多几座
    void Streets(House gate, float band, float deep, float half, int most, float p)
    {
        float gx = gate.X, gz = gate.Z; float Dens(float x, float z) { float u = gate.C * (x - gx) - gate.S * (z - gz), v = -(gate.S * (x - gx) + gate.C * (z - gz)) - band; return Abs(u) < 8.5f ? 0 : p * Math.Clamp(1.25f - .75f * M0.Hyp(u / half, v / (deep + 1)), .12f, 1); }
        Lanes(new(gx, gz), gate.A + PI, -half, half, band, band + deep, band, most, Dens);
    }

    // 一排排背靠背的房子，门朝巷子。原点 o、转角 a；u 横着，v 往里（房屋坐标 −z 的反方向已经算在 a 里）
    void Lanes(Vector2 o, float a, float u0, float u1, float v0, float v1, float wall, int most, Func<float, float, float> dens)
    {
        var T = Houses.Where(h => string.IsNullOrEmpty(h.K) && !h.Ruined && h.Rooms != null && h.Top == null && h.W is > 5 and < 14.5f && h.D < 10 && h.St is not ("yurt" or "celt")).ToArray(); if (T.Length == 0) return; var wl = AllHouses().Where(Walled).ToArray(); float C = Cos(a), S = Sin(a); int n0 = _add.Count; var made = new List<(float pr, House t, float x, float z, float a)>();
        for (int k = 0; v0 + k * 27f < v1; k++) for (int f = 0; f < 2; f++)
            {
                float u = u0 + 6 * Hs(k, f, 1); int i = 0; while (u < u1)
                {
                    var t = T[(int)(Hs(k * 2 + f, i, 7) * T.Length) % T.Length]; { float v = v0 + k * 27f, n = Round((u + t.W / 2 - 22) / 44), s = 22 + 44 * n + 4.5f * Sin(v * .03f + n * 1.7f); if (u < s + 3.4f && u + t.W > s - 3.4f) { u = s + 3.4f; i++; continue; } } /* 每四十来米一条直通城墙的街，各排对齐，兵好调上城 */ float cu = u + t.W / 2, cv = v0 + k * 27f + (f == 0 ? 1 : -1) * (2.5f + t.D / 2 + .8f * Hs(i, k, 9)) + 3, x = o.X + C * cu + S * cv, z = o.Y - S * cu + C * cv; float pr = dens(x, z); if (Hs(i * 3 + f, k, 11) < pr) made.Add((Hs(i, k * 2 + f, 13) - pr * 2, t, x, z, a + (f == 0 ? PI : 0) + (Hs(i, k, 15) - .5f) * .05f)); u += t.W + 1.5f + 2.2f * Hs(i, k + 50, 5); i++;
                }
            }
        made.Sort((p, q) => p.pr.CompareTo(q.pr)); foreach (var (_, t, x, z, an) in made) { if (_add.Count - n0 >= most) break; if (Room(t, x, z, an)) Add(t, x, z, an); }
        bool Room(House t, float X, float Z, float an)
        {
            float c = Cos(an), s = Sin(an), lo = 1e9f, hi = -1e9f; if (MathF.Max(Abs(X), Abs(Z)) > 585) return false; float near = 1e9f; bool inn = true; foreach (var w in wl) { w.Local(X, Z, out float pa, out float pb); float pd = M0.Hyp(MathF.Max(0, Abs(pa) - w.W / 2), pb); if (pd < near) { near = pd; inn = pb < 0; } } if (!inn) return false; foreach (var w in wl) { if (M0.Hyp(w.X - X, w.Z - Z) > w.R + wall + t.R) continue; w.Local(X, Z, out float la, out float lb); float da = MathF.Max(0, Abs(la) - w.W / 2), db = MathF.Max(0, Abs(lb) - w.D / 2); if (M0.Hyp(da, db) < MathF.Min(wall, 9) + t.D / 2) return false; }
            foreach (var q in AllHouses()) { float d = M0.Hyp(q.X - X, q.Z - Z); if (d > q.R + t.R + 3) continue; if (Walled(q)) continue; float best = -1e9f; for (int e = 0; e < 4; e++) { float ux = e == 0 ? c : e == 1 ? s : e == 2 ? q.C : q.S, uz = e == 0 ? -s : e == 1 ? c : e == 2 ? -q.S : q.C; best = MathF.Max(best, Abs((q.X - X) * ux + (q.Z - Z) * uz) - (Abs(c * ux - s * uz) * t.W + Abs(s * ux + c * uz) * t.D + Abs(q.C * ux - q.S * uz) * q.W + Abs(q.S * ux + q.C * uz) * q.D) / 2); } if (best < (q.New ? .7f : 2.5f)) return false; }
            for (float i = -.5f; i <= .5f; i += .25f) for (float j = -.5f; j <= .5f; j += .25f) { float lx = i * (t.W + 1.6f), lz = j * (t.D + 1.6f), x = X + c * lx + s * lz, z = Z - s * lx + c * lz, y = Bare(x, z); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); if (Shore(x, z) < 3) return false; int k = Index(x, z); if (k >= 0 && Code[k] is 1 or 3 or 4 or 5 or 9 or 10) return false; foreach (var r in Roads) if (r.L.At(x, z).D < r.W + 1.2f) return false; foreach (var f in Forts) if (x > f.X0 - 4 && x < f.X1 + 4 && z > f.Z0 - 4 && z < f.Z1 + 4) return false; }
            return hi - lo < 2.2f;
        }
    }

    // ---------- 萨克塞瓦曼：三道尖锯齿的巨石墙 ----------
    void Teeth()
    {
        var W = Houses.Where(h => h.K == "cwall" && h.Wk == "inca").OrderBy(h => h.X).ToArray(); _teeth = []; foreach (float z0 in new[] { -201f, -237f, -273.5f })
        {
            var L = W.Where(h => Abs(h.Z - z0) < 14).ToList(); var t = L[L.Count / 2]; var X = new List<float>(); var Z = new List<float>(); int at = 0; float amp = 4.9f, hh = L.Average(h => h.H); var spans = new List<(float a, float b)>(); for (int i = 0; i < L.Count;) { int j = i; while (j + 1 < L.Count && L[j + 1].X - L[j].X < 20) j++; spans.Add((L[i].X - L[i].C * L[i].W / 2, L[j].X + L[j].C * L[j].W / 2)); i = j + 1; } // 中间留给路的口子照旧
            foreach (var (xa, xb) in spans)
            {
                int n = Math.Max(2, (int)Round((xb - xa) / 20.5f) * 2); float s = (xb - xa) / n;
                for (int k = 0; k < n; k++)
                {   // 一齿长一齿短：长的那面斜着往外，短的折回来
                    float a = xa + s * k + (k % 2 == 1 ? s * .36f : 0), b = xa + s * (k + 1) + (k % 2 == 0 ? s * .36f : 0), za = z0 + (k % 2 == 0 ? -amp : amp), zb = -za + 2 * z0; if (k == 0) { X.Add(a); Z.Add(za); } X.Add(b); Z.Add(zb); var d = Vector2.Normalize(new(b - a, zb - za)); float w = M0.Hyp(b - a, zb - za) + 1.1f, A = Atan2(-d.Y, d.X); House h; if (at < L.Count) { h = L[at++]; Moved[h.I] = new(.001f, 0, 0); } else h = Add(t, 0, 0, A); h.X = (a + b) / 2; h.Z = (za + zb) / 2; h.A = A; h.C = Cos(A); h.S = Sin(A); h.W = w; h.H = MathF.Max(hh, 4.4f); h.R = M0.Hyp(w, h.D) / 2; h.By = Bare(h.X, h.Z); h.Seg = k; h.Cut = false;
                }
            }
            _teeth.Add((z0, [.. X], [.. Z])); foreach (var h in L) foreach (var b in Boxes) if (b.Hs is { Length: 1 } hs && hs[0] == h.I) { b.X = h.X; b.Z = h.Z; b.C = h.C; b.S = h.S; b.W = h.W / 2; b.R = h.R; }
        }
    }
    // 墙外低、墙里高，坎正好在墙的位置上
    void Terrace()
    {
        if (_teeth == null) return; var old = (float[])Hgt.Clone(); float Was(float x, float z) { float u = At0(x), v = At0(z); int i = (int)u, j = (int)v; float f = u - i, g = v - j; int k = j * HN + i; return (old[k] * (1 - f) + old[k + 1] * f) * (1 - g) + (old[k + HN] * (1 - f) + old[k + HN + 1] * f) * g; }
        foreach (var (z0, X, Z) in _teeth)
        {
            float Zig(float x) { for (int i = 1; i < X.Length; i++) if (x < X[i]) return x < X[0] ? z0 : Z[i - 1] + (Z[i] - Z[i - 1]) * Math.Clamp((x - X[i - 1]) / MathF.Max(.1f, X[i] - X[i - 1]), 0, 1); return z0; }
            for (int j = 57; j < 458; j++) for (int i = 57; i < 458; i++)
                {
                    float x = Axis[i], z = Axis[j], dz = z - z0; if (Abs(dz) > 17.5f || x < X[0] - 18 || x > X[^1] + 18) continue; float k = Smooth((17.5f - Abs(dz)) / 5) * Smooth((x - X[0] + 18) / 18) * Smooth((X[^1] + 18 - x) / 18), rd = 99; foreach (var r in Roads) rd = MathF.Min(rd, r.L.At(x, z).D - r.W); k *= Smooth((rd - 1) / 7); if (k <= 0) continue;
                    float lo = Was(x, z0 + 17), hi = MathF.Max(lo + 1.5f, Was(x, z0 - 17)), t = Math.Clamp((Zig(x) - z) / 2.6f + .5f, 0, 1); Hgt[j * HN + i] += (lo + (hi - lo) * t - Hgt[j * HN + i]) * k;
                }
        }
        foreach (var h in Houses) if (h.K == "cwall") h.By = Bare(h.X, h.Z); _teeth = null;
    }
}
