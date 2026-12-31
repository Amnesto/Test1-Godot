using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    static float F(JsonElement e, string k, float d = 0) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;
    static JsonNode R3(float v) => MathF.Round(v, 3);

    // 上层零件算哪一类：看它是造型表里哪一种零件画的。0 是小东西，不单列
    static int Kind(string lay) => lay switch
    {
        "b" or "b8" or "cbr" or "gbp" or "cwh" or "sl" or "csail" or "gsd" or "sv" => 1, "c" or "z" => 2, "f" or "jf" or "gf" or "cfun" or "fs" or "ugtu" => 3, "hg" => 4, "p" => 5, "ra" or "rdr" or "dom" or "usp1" or "gsc" => 6, "dir" => 7,
        "s" or "blk" or "grf" or "gcp" or "gex" or "k" or "h" or "crf" or "u" or "w" or "n" => 8, "fd" or "hd" => 12, "tw" or "lm" or "glm" or "gma" or "pm" or "utw" or "g" or "y" or "cmast" => 13, _ => 0
    };

    // 船身的横剖面：在 z 处切一刀，得到一条条线段（左右、高低）
    static List<(float x0, float y0, float x1, float y1)> Slice(List<(float[] p, float ny)> T, float z)
    {
        var o = new List<(float, float, float, float)>(); Span<float> q = stackalloc float[6]; foreach (var (p, _) in T)
        {
            float a = p[2] - z, b = p[5] - z, c = p[8] - z; if (a > 0 && b > 0 && c > 0 || a < 0 && b < 0 && c < 0) continue; int n = 0;
            void Cut(Span<float> q, int i, int j, float u, float v) { if (n > 4 || u > 0 == v > 0) return; float k = u / (u - v); q[n++] = p[i] + (p[j] - p[i]) * k; q[n++] = p[i + 1] + (p[j + 1] - p[i + 1]) * k; } Cut(q, 0, 3, a, b); Cut(q, 3, 6, b, c); Cut(q, 6, 0, c, a); if (n == 4) o.Add((q[0], q[1], q[2], q[3]));
        } return o;
    }

    static JsonObject Facts(RawShip r, Soup m, Soup far, List<string> warn)
    {
        var J = r.J; float L = F(J, "L"), B = F(J, "B"), dr = F(J, "dr"), fb = F(J, "fb"); bool sub = F(J, "sub") > 0; var o = new JsonObject { ["key"] = J.GetProperty("key").GetString(), ["fam"] = J.GetProperty("fam").GetString(), ["L"] = L, ["B"] = B, ["dr"] = dr, ["fb"] = fb, ["qt"] = F(J, "qT"), ["old"] = (int)F(J, "old"), ["corvus"] = (int)F(J, "mm") };
        // 船身三角：零件号 0、不会动的；舱里面、网、玻璃不算
        int nb = m.NB; var T = new List<(float[] p, float ny)>(); for (int t = 0; t < m.I.Length; t += 3) { int v = m.I[t]; if (m.B[v * nb + ShipPack.Kind] != 0 || m.Num(v, ShipPack.Part) != 0 || m.B[v * nb + ShipPack.Mat] is 8 or 9 or 10 or 11) continue; var p = new float[9]; for (int k = 0; k < 3; k++) Array.Copy(m.P, m.I[t + k] * 3, p, k * 3, 3); var (_, y, _) = Face(m.P, m.I[t], m.I[t + 1], m.I[t + 2]); T.Add((p, (float)y)); }
        const int NZ = HullDef.NZ, NY = HullDef.NY; float dep = dr + fb; var half = new float[NZ * NY]; var top = new float[NZ]; int twin = 0;
        for (int i = 0; i < NZ; i++)
        {
            float z = Math.Clamp(i / 40f - .5f, -.4985f, .4985f) * L; var S = Slice(T, z); var ys = new float[NY]; int gap = 0;
            for (int j = 0; j < NY; j++) { float y = -dr + (j == 0 ? .012f * dep : j == NY - 1 ? dep - .012f * dep : j / 16f * dep), w = 0, lo = 1e9f; foreach (var (x0, y0, x1, y1) in S) { if (y0 > y == y1 > y) continue; float x = MathF.Abs(x0 + (x1 - x0) * (y - y0) / (y1 - y0)); w = MathF.Max(w, x); lo = MathF.Min(lo, x); } ys[j] = w; if (w > .2f && lo > w * .35f && y < 0) { bool mid = false; foreach (var (x0, y0, x1, y1) in S) if ((x0 > 0 != x1 > 0 || MathF.Min(MathF.Abs(x0), MathF.Abs(x1)) < .06f * w) && MathF.Min(y0, y1) < y) mid = true; if (!mid) gap++; } }
            for (int j = NY - 2; j >= 0; j--) if (ys[j] > 0 && ys[j + 1] <= 0) ys[j + 1] = ys[j]; for (int j = 0; j < NY; j++) half[i * NY + j] = ys[j]; if (gap > 2) twin++;
            // 露天甲板多高：从上往下，几条线碰到的朝上的面取中间那个
            var hs = new List<float>(); float hw = MathF.Max(ys[NY - 1], ys[NY - 3]); foreach (float u in (ReadOnlySpan<float>)[-.6f, -.35f, -.15f, .02f, .15f, .35f, .6f]) { float best = -99; foreach (var (p, ny) in T) if (ny > 0 && In(p, u * hw, z, out float y) && y > best) best = y; if (best > -99) hs.Add(best); } hs.Sort(); top[i] = hs.Count == 0 ? fb : MathF.Max(hs[hs.Count / 2], sub ? -dr : fb);
        }
        if (twin > NZ / 3) { o["twin"] = 1; warn.Add("像是双体船"); } o["half"] = Convert.ToBase64String(Era.Io.Pak.Bytes([.. half.Select(v => (ushort)Math.Clamp((int)MathF.Round(v * 1000), 0, 65535))])); o["top"] = new JsonArray([.. top.Select(v => (JsonNode)(int)MathF.Round(v * 100))]);
        var lo3 = new float[] { 1e9f, 1e9f, 1e9f }; var hi3 = new float[] { -1e9f, -1e9f, -1e9f }; foreach (int v in m.I) for (int i = 0; i < 3; i++) { lo3[i] = MathF.Min(lo3[i], m.P[v * 3 + i]); hi3[i] = MathF.Max(hi3[i], m.P[v * 3 + i]); } o["box"] = Arr([.. lo3, .. hi3], 2); o["wind"] = Arr([Shadow(far, 2), Shadow(far, 0)], 1); if (J.TryGetProperty("hull", out var hp) && hp.ValueKind == JsonValueKind.Array) o["plan"] = JsonNode.Parse(hp.GetRawText()); if (J.TryGetProperty("fine", out var fp) && fp.ValueKind == JsonValueKind.Array) o["fine"] = JsonNode.Parse(fp.GetRawText()); /* 网页版量的平面外形：[船尾, 船头, 斜桅尖, 桨尖离中线, 从尾到头 13 站的半宽] */

        // 会动的东西：炮口离炮耳多远从网格里量
        var tags = J.GetProperty("tags").EnumerateArray().ToArray(); var muz = new Dictionary<(int, int), float>(); var own = new Dictionary<(int, int), int>(); int np = J.GetProperty("pt").GetArrayLength(); var mine = new (int k, int w)[np]; var any = new bool[np];
        for (int v = 0; v < m.Verts; v++) { int k = m.B[v * nb + ShipPack.Kind], w = m.Num(v, ShipPack.Which), p = m.Num(v, ShipPack.Part); if (p > 0 && p < np) { any[p] = true; if (k is ShipPack.Gun or ShipPack.Launcher or ShipPack.Radar) { mine[p] = (k, w); own.TryAdd((k, w), p); } } if (k is ShipPack.Gun or ShipPack.Launcher && (m.B[v * nb + ShipPack.Flags] & ShipPack.Lift) != 0) muz[(k, w)] = MathF.Max(muz.GetValueOrDefault((k, w), -1e9f), m.P[v * 3 + 2]); }
        var seen = new HashSet<(int, int)>(); foreach (int v in m.I) if (m.B[v * nb + ShipPack.Kind] is ShipPack.Gun or ShipPack.Launcher) seen.Add((m.B[v * nb + ShipPack.Kind], m.Num(v, ShipPack.Which))); var tj = new JsonArray(); foreach (var t in tags)
        {
            string k = t.GetProperty("k").GetString(); if (k == "m") continue; int w = t.GetProperty("w").GetInt32(); if (k == "a" && !seen.Contains((ShipPack.Gun, w))) continue; /* 整座埋在上层建筑里、看不见的高射炮不要 */ var p = t.GetProperty("p"); float px = p[0].GetSingle(), py = p[1].GetSingle(), pz = p[2].GetSingle(); var q = new JsonObject { ["k"] = k, ["w"] = w, ["p"] = Arr([px, py, pz], 3), ["yaw"] = R3(F(t, "yaw")), ["n"] = (int)F(t, "n", 1) }; float fz = F(t, "fz"), fwd = k == "g" && fz > 1.2f ? fz - MathF.Min(1.3f, .3f * fz) : 0; int kd = k is "l" or "t" ? ShipPack.Launcher : k is "d" or "r" ? ShipPack.Radar : ShipPack.Gun;
            if (F(t, "el") != 0) q["el"] = R3(F(t, "el")); float len = k is "g" or "c" or "a" or "b" or "l" or "t" && muz.TryGetValue((kd, w), out float z1) ? z1 - pz : F(t, "ln"); if (len > 0) q["len"] = R3(MathF.Max(.3f, len - fwd)); if (fwd > 0) q["fwd"] = R3(fwd); float gap = F(t, "gap"); if (t.TryGetProperty("xs", out var xs) && xs.GetArrayLength() > 1) gap = xs[1].GetSingle() - xs[0].GetSingle(); if (gap != 0) q["gap"] = R3(MathF.Abs(gap)); if (own.TryGetValue((kd, w), out int pc) && k is "g" or "c" or "a" or "b" or "l" or "t" or "d" or "r") q["pc"] = pc;
            foreach (string f in new[] { "rk", "t", "gi", "pj", "ri", "i", "e", "R", "op", "car", "r", "dir", "dp", "ph", "nc", "oar", "small", "pl", "hh" }) if (t.TryGetProperty(f, out var fv)) q[f] = JsonNode.Parse(fv.GetRawText()); if (k is "r" or "d" && F(t, "on", -1) >= 0) q["on"] = (int)F(t, "on"); if (k is "o" or "w" && F(t, "ln") > 0) q["ln"] = R3(F(t, "ln")); tj.Add(q);
        } o["tag"] = tj; o["mg"] = JsonNode.Parse(J.GetProperty("mg").GetRawText()); o["bat"] = JsonNode.Parse(J.GetProperty("bat").GetRawText());

        Masts(r, o); Pieces(J, o, mine, any, L, B, fb, sub, warn); Fly(J, o);
        o["fn"] = JsonNode.Parse(J.GetProperty("fn").GetRawText()); return o;
    }
    // 从侧面（ax = 2）或正面（ax = 0）看过去，水线以上挡住多少平方米：按半米一格描影子
    static float Shadow(Soup s, int ax)
    {
        const float C = .5f; float lo = 1e9f, hi = -1e9f, top = 0; for (int i = 0; i < s.P.Length; i += 3) { lo = MathF.Min(lo, s.P[i + ax]); hi = MathF.Max(hi, s.P[i + ax]); top = MathF.Max(top, s.P[i + 1]); } int w = (int)((hi - lo) / C) + 2, h = (int)(top / C) + 2; var g = new bool[w * h];
        for (int t = 0; t < s.I.Length; t += 3)
        {
            Span<float> u = [s.P[s.I[t] * 3 + ax], s.P[s.I[t + 1] * 3 + ax], s.P[s.I[t + 2] * 3 + ax]], y = [s.P[s.I[t] * 3 + 1], s.P[s.I[t + 1] * 3 + 1], s.P[s.I[t + 2] * 3 + 1]]; float u0 = MathF.Min(u[0], MathF.Min(u[1], u[2])), u1 = MathF.Max(u[0], MathF.Max(u[1], u[2])), y0 = MathF.Min(y[0], MathF.Min(y[1], y[2])), y1 = MathF.Max(y[0], MathF.Max(y[1], y[2])); float d = (u[1] - u[0]) * (y[2] - y[0]) - (u[2] - u[0]) * (y[1] - y[0]); if (y1 < 0 || MathF.Abs(d) < 1e-6f) continue;
            for (int i = (int)((u0 - lo) / C); i <= (int)((u1 - lo) / C) && i < w; i++) for (int j = Math.Max(0, (int)(y0 / C)); j <= (int)(y1 / C) && j < h; j++) { float x = lo + (i + .5f) * C, q = (j + .5f) * C, a = ((u[1] - x) * (y[2] - q) - (u[2] - x) * (y[1] - q)) / d, b = ((u[2] - x) * (y[0] - q) - (u[0] - x) * (y[2] - q)) / d; if (a >= 0 && b >= 0 && a + b <= 1) g[j * w + i] = true; }
        }
        int n = 0; foreach (bool b in g) if (b) n++; return n * C * C;
    }
    static bool In(float[] p, float x, float z, out float y)
    {
        y = 0; float ax = p[0] - x, az = p[2] - z, bx = p[3] - x, bz = p[5] - z, cx = p[6] - x, cz = p[8] - z, u = bx * cz - bz * cx, v = cx * az - cz * ax, w = ax * bz - az * bx; if (u < 0 || v < 0 || w < 0) if (u > 0 || v > 0 || w > 0) return false; float s = u + v + w; if (MathF.Abs(s) < 1e-9f) return false; y = (u * p[1] + v * p[4] + w * p[7]) / s; return true;
    }

    // 桅和帆：每根桅各张帆的面积、受风中心，按段的外形（下沿、上沿的高和左右到哪）；附加帆（种类 6）不算进平时的帆面积
    static void Masts(RawShip r, JsonObject o)
    {
        var ms = new JsonArray(); var S = r.M.GetValueOrDefault("S0"); int i = 0; foreach (var q in r.J.GetProperty("ms").EnumerateArray())
        {
            var e = (JsonObject)JsonNode.Parse(q.GetRawText()); if (S != null)
            {
                double area = 0, cy = 0, cz = 0; var seg = new SortedDictionary<int, (double a, List<(float u, float y)> p, bool fa)>(); for (int t = 0; t < S.I.Length; t += 3)
                {
                    int v = S.I[t]; if (S.B[v * 4] != i) continue; int kind = S.B[v * 4 + 2]; bool fa = S.B[v * 4 + 3] > 0; var (x, y, z) = Face(S.P, S.I[t], S.I[t + 1], S.I[t + 2]); double a = .5 * Math.Sqrt(x * x + y * y + z * z); if (kind == 6) continue; area += a; double my = (S.P[v * 3 + 1] + S.P[S.I[t + 1] * 3 + 1] + S.P[S.I[t + 2] * 3 + 1]) / 3; cy += a * my; cz += a * S.P[v * 3 + 2];
                    int key = S.B[v * 4 + 1] | kind << 4 | (fa ? 1 << 12 : 0); if (!seg.TryGetValue(key, out var g)) g = (0, [], fa); g.a += a; for (int k = 0; k < 3; k++) { int w = S.I[t + k] * 3; g.p.Add((fa ? S.P[w + 2] : S.P[w], S.P[w + 1])); } seg[key] = g;
                }
                if (area > 0)
                {
                    e["area"] = R3((float)area); e["cy"] = R3((float)(cy / area)); e["cz"] = R3((float)(cz / area)); var sl = new JsonArray(); foreach (var (key, g) in seg)
                    {
                        float y0 = g.p.Min(k => k.y), y1 = g.p.Max(k => k.y), h = y1 - y0; if (h < .2f) continue; (float, float) At(float a, float b) { float u0 = 1e9f, u1 = -1e9f; foreach (var (u, y) in g.p) if (y >= y0 + h * a && y <= y0 + h * b) { u0 = MathF.Min(u0, u); u1 = MathF.Max(u1, u); } return u0 > u1 ? (0, 0) : (u0, u1); } var (a0, a1) = At(0, .25f); var (b0, b1) = At(.75f, 1);
                        sl.Add(new JsonArray((g.fa ? 1 : 0), R3(y0), R3(y1), R3(a0), R3(a1), R3(b0), R3(b1), key & 15, key >> 4 & 255, R3((float)g.a)));
                    } e["sl"] = sl;
                }
            } ms.Add(e); i++;
        } o["ms"] = ms;
    }

    // 零件表和上层建筑表。零件是塌的时候一件件掉的东西，编号就是顶点里的 Part；上层建筑是规则里认的大件（舰桥、烟囱、雷达……），一件管着好几个零件
    static void Pieces(JsonElement J, JsonObject o, (int k, int w)[] mine, bool[] any, float L, float B, float fb, bool sub, List<string> warn)
    {
        var pt = J.GetProperty("pt").EnumerateArray().ToArray(); var lay = J.GetProperty("lay").EnumerateArray().Select(e => e[0].GetString()).ToArray(); int n = pt.Length; var c = new float[n][]; var h = new float[n][]; var it = new int[n]; var V = new float[n]; var def = new int[n]; Array.Fill(def, -1); var adj = new int[n][]; bool wood = J.GetProperty("fam").GetString() != "iron" || F(J, "wd") > 0; float[] A3(JsonElement e) => [e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()];
        for (int i = 1; i < n; i++) { c[i] = A3(pt[i].GetProperty("c")); h[i] = A3(pt[i].GetProperty("h")); it[i] = pt[i].GetProperty("it").GetInt32(); V[i] = 8 * h[i][0] * h[i][1] * h[i][2]; adj[i] = [.. pt[i].GetProperty("adj").EnumerateArray().Select(q => q.GetInt32())]; }
        string Lay(int i) => it[i] > 0 && it[i] <= lay.Length ? lay[it[i] - 1] : ""; float vmin = Math.Clamp(MathF.Pow(L / 100, 2) * 3, .4f, 9); var P = new List<(int k, float[] lo, float[] hi, int it, bool radar, int main)>();
        // 炮座下面的座圈、炮位：算在炮座头上，不算上层建筑
        var guns = J.GetProperty("tags").EnumerateArray().Where(t => t.GetProperty("k").GetString() == "g").Select(t => (p: A3(t.GetProperty("p")), w: t.GetProperty("w").GetInt32())).ToArray(); var ring = new int[n]; Array.Fill(ring, -1); for (int i = 1; i < n; i++) if (it[i] == 0 && mine[i].k == 0) foreach (var (p, w) in guns) if (MathF.Abs(c[i][0] - p[0]) < .7f && MathF.Abs(c[i][2] - p[2]) < .7f && c[i][1] < p[1] && MathF.Abs(h[i][0] - h[i][2]) < .3f * h[i][2]) { ring[i] = w; break; }
        // 没进造型表的东西（老船的船楼、箭楼、木屋）：要够大、够实才算，栏板、小艇、艏斜桅不算
        int Of(int i) { string l = Lay(i); if (l != "") return Kind(l); if (ring[i] >= 0 || mine[i].k != 0 || pt[i].GetProperty("gun").GetInt32() > 0 || c[i][1] - h[i][1] < fb - 1.2f || sub || MathF.Min(h[i][0], MathF.Min(h[i][1], h[i][2])) < .7f || F(pt[i], "m") < 14 * V[i]) return 0; float y = c[i][1] + h[i][1] - fb; return y > 6 && h[i][1] > 1.5f * MathF.Max(h[i][0], h[i][2]) ? 13 : c[i][2] < -.22f * L ? 9 : c[i][2] > .25f * L ? 10 : 8; }
        float In(int i, (int k, float[] lo, float[] hi, int it, bool radar, int main) p) { float v = 1; for (int k = 0; k < 3; k++) { float a = MathF.Max(c[i][k] - h[i][k], p.lo[k] - .3f), b = MathF.Min(c[i][k] + h[i][k], p.hi[k] + .3f); if (b < a) return 0; v *= h[i][k] < .02f ? 1 : MathF.Min(1, (b - a) / (2 * h[i][k])); } return v; }
        for (float scale = 1; ; scale *= 1.5f)
        {
            P.Clear(); Array.Fill(def, -1); foreach (int i in Enumerable.Range(1, n - 1).OrderByDescending(i => V[i]))
            {
                int k = Of(i); if (k == 0 || !any[i]) continue; bool aim = mine[i].k == ShipPack.Radar; if (mine[i].k is ShipPack.Gun or ShipPack.Launcher) continue; int at = -1; for (int j = 0; j < P.Count; j++) if (P[j].it == it[i] && it[i] > 0 && In(i, P[j]) > .8f) { at = j; break; }
                if (at >= 0 && !aim) { def[i] = at; continue; } float least = MathF.Min(h[i][0], MathF.Min(h[i][1], h[i][2])); if (!aim && (V[i] < vmin * scale || (k == 12 ? h[i][1] > 1 || MathF.Min(h[i][0], h[i][2]) < 2 : least < .3f) || k is 9 or 10 or 8 && wood && V[i] < 2 * vmin * scale)) continue; def[i] = P.Count; float[] lo = [.. Enumerable.Range(0, 3).Select(q => c[i][q] - h[i][q])], hi = [.. Enumerable.Range(0, 3).Select(q => c[i][q] + h[i][q])]; P.Add((k, lo, hi, it[i], aim && k != 7, i));
            }
            if (P.Count <= 48) break;
        }
        // 小件归到同一样东西里挨着的大件上
        for (int pass = 0; pass < 2; pass++) for (int i = 1; i < n; i++) { if (def[i] >= 0 || mine[i].k is ShipPack.Gun or ShipPack.Launcher || Of(i) == 0) continue; int best = -1; float bd = 1.2f; for (int j = 0; j < P.Count; j++) { if (P[j].it != it[i] || it[i] == 0 && !adj[i].Contains(P[j].main)) continue; float d = 0; for (int k = 0; k < 3; k++) { float g = MathF.Max(0, MathF.Max(P[j].lo[k] - c[i][k] - h[i][k], c[i][k] - h[i][k] - P[j].hi[k])); d += g * g; } d = MathF.Sqrt(d); if (d < bd) { bd = d; best = j; } } if (best >= 0) def[i] = best; }
        // 没有专门的舰桥就认前半截最高的那一层
        if (!P.Any(p => p.k == 1) && P.Count > 0 && !wood) { int best = -1; float top = -1; for (int j = 0; j < P.Count; j++) if (P[j].k is 8 or 13 or 2 && (P[j].lo[2] + P[j].hi[2]) / 2 > (F(J, "cv") > 0 ? -.35f : -.12f) * L && P[j].hi[1] > top && P[j].hi[0] - P[j].lo[0] > 1.6f && P[j].hi[2] - P[j].lo[2] > 1.4f) { top = P[j].hi[1]; best = j; } if (best >= 0) P[best] = (1, P[best].lo, P[best].hi, P[best].it, P[best].radar, P[best].main); }
        var tags = J.GetProperty("tags").EnumerateArray().Where(t => t.GetProperty("k").GetString() == "r").Select(t => A3(t.GetProperty("p"))).ToArray(); // 谁压在谁上面：在它正下方、顶面离得最近的那一件
        int Under(float x, float y, float z, int skip) { int best = -1; float top = -1e9f; for (int j = 0; j < P.Count; j++) { var p = P[j]; if (j == skip || p.k is 6 || p.lo[1] > y - .05f || x < p.lo[0] - .8f || x > p.hi[0] + .8f || z < p.lo[2] - .8f || z > p.hi[2] + .8f || p.hi[1] > y + .7f || p.hi[1] < y - 2.6f || p.hi[1] <= top) continue; top = p.hi[1]; best = j; } if (best >= 0) return best; float near = 3; for (int j = 0; j < P.Count; j++) { var p = P[j]; if (j == skip || p.k is 6 or 12 || p.lo[1] > y - .05f || z < p.lo[2] - .5f || z > p.hi[2] + .5f || y < p.lo[1] || y > p.hi[1] + 1) continue; float g = MathF.Max(p.lo[0] - x, x - p.hi[0]); if (g < near) { near = g; best = j; } } return best; }
        var pj = new JsonArray(); foreach (var p in P) { bool radar = p.radar || p.k == 13 && tags.Any(t => t[0] > p.lo[0] - 1.5f && t[0] < p.hi[0] + 1.5f && t[2] > p.lo[2] - 1.5f && t[2] < p.hi[2] + 1.5f && t[1] > p.lo[1]); pj.Add(new JsonObject { ["k"] = p.k, ["c"] = Arr(Enumerable.Range(0, 3).Select(k => (p.lo[k] + p.hi[k]) / 2), 2), ["h"] = Arr(Enumerable.Range(0, 3).Select(k => (p.hi[k] - p.lo[k]) / 2), 2), ["fire"] = wood || p.k is 1 or 4 or 8 or 12 ? 1 : 0, ["eye"] = p.k is 1 or 5 or 7 ? 1 : 0, ["radar"] = radar ? 1 : 0, ["pc"] = p.main, ["on"] = Under((p.lo[0] + p.hi[0]) / 2, p.lo[1], (p.lo[2] + p.hi[2]) / 2, pj.Count) }); } o["part"] = pj; foreach (var q in (JsonArray)o["tag"]) { string k = (string)q["k"]; if (k is "g" or "a" or "c" or "l" or "t" or "d" or "r" or "x") { var p = (JsonArray)q["p"]; int u = Under((float)p[0], (float)p[1] - (k is "g" ? 1.6f : .9f), (float)p[2], q["pc"] is { } pc && (int)pc < n ? def[(int)pc] : -1); if (u >= 0) q["up"] = u; } }
        JsonArray Col(Func<int, JsonNode> f) => new([.. Enumerable.Range(1, n - 1).Select(f)]); JsonArray Col3(float[][] a) { var q = new JsonArray(); for (int i = 1; i < n; i++) for (int k = 0; k < 3; k++) q.Add((int)MathF.Round(a[i][k] * 100)); return q; }
        o["pc"] = new JsonObject { ["n"] = n - 1, ["c"] = Col3(c), ["h"] = Col3(h), ["m"] = Col(i => (int)MathF.Round(F(pt[i], "m"))), ["def"] = Col(i => def[i]), ["mt"] = Col(i => mine[i].k is ShipPack.Gun or ShipPack.Launcher ? mine[i].w : ring[i]), ["on"] = Col(i => (int)F(pt[i], "on", -1)), ["fl"] = Col(i => (F(pt[i], "base") > 0 ? 1 : 0) | (F(pt[i], "hang") > 0 ? 2 : 0) | (F(pt[i], "fe") > 0 ? 4 : 0) | (any[i] ? 0 : 8) | (ring[i] >= 0 ? 16 : 0)), ["adj"] = new JsonArray([.. Enumerable.Range(1, n - 1).Select(i => (JsonNode)new JsonArray([.. adj[i].Where(q => q > i).Select(q => (JsonNode)q)]))]) };
        // 每个零件顺着挨着的走，总要走得到坐在船上的
        var ok = new bool[n]; var st = new Stack<int>(); for (int i = 1; i < n; i++) if (F(pt[i], "base") > 0 || F(pt[i], "hang") > 0) { ok[i] = true; st.Push(i); } while (st.Count > 0) foreach (int q in adj[st.Pop()]) if (q > 0 && !ok[q]) { ok[q] = true; st.Push(q); } int fly = Enumerable.Range(1, n - 1).Count(i => !ok[i]); if (fly > 0) { o["loose"] = fly; warn.Add($"悬空的零件 {fly}"); }
    }

    static void Fly(JsonElement J, JsonObject o)
    {
        if (J.TryGetProperty("fly", out var f) && f.ValueKind == JsonValueKind.Object) { var q = (JsonObject)JsonNode.Parse(f.GetRawText()); var seen = new HashSet<string>(); var ob = new JsonArray(); foreach (var e in f.GetProperty("ob").EnumerateArray()) if (seen.Add(e.GetRawText())) ob.Add(JsonNode.Parse(e.GetRawText())); q["ob"] = ob; o["fly"] = q; }
        if (J.TryGetProperty("helo", out var g) && g.GetArrayLength() > 0) o["helo"] = JsonNode.Parse(g.GetRawText());
    }

    // 只有画面用的：旧帆船的漆、炮门带、旗杆和斜桁、站在甲板上的人、调色板
    static JsonObject Look(RawShip r, JsonNode paint)
    {
        var J = r.J; var o = new JsonObject(); foreach (string k in new[] { "st", "d", "rows", "en", "pk", "wl", "crv", "spots", "pl", "fig" }) if (J.TryGetProperty(k, out var v) && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)) o[k] = JsonNode.Parse(v.GetRawText()); if (J.TryGetProperty("pt0", out var p) && p.ValueKind == JsonValueKind.String && paint?[p.GetString()] is { } w) o["paint"] = w.DeepClone(); return o;
    }
}
