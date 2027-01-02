using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Era.Sim;
using static System.MathF;

namespace Era.Bench;

// 逐张查地图：桥和路对没对齐、桥头接没接地、路有没有断在水里、房子有没有悬空或者叠在一起、城墙有没有缝、城门通不通。
// dotnet Bench.dll mapcheck [m000,m014] [v=1 逐条列出] [only=桥头,悬空]
static class MapCheck
{
    public sealed record Bad(string Map, string What, string Note, float X, float Z);
    static float Hyp(float a, float b) => Sqrt(a * a + b * b);

    // 两个斜放的长方形叠进去多深；不叠返回负数
    public static float Lap(House a, House b, float k = 1)
    {
        float best = 1e9f; foreach (var h in new[] { a, b }) for (int e = 0; e < 2; e++)
        {
            float ux = e == 0 ? h.C : h.S, uz = e == 0 ? -h.S : h.C, d = Abs((b.X - a.X) * ux + (b.Z - a.Z) * uz);
            float R(House q) => (Abs(q.C * ux - q.S * uz) * q.W + Abs(q.S * ux + q.C * uz) * q.D) * .5f * k; best = Min(best, R(a) + R(b) - d);
        }
        return best;
    }
    public static bool Wall(House h) => h.K is "cwall" or "gate";
    static readonly HashSet<string> Loose = ["hog", "pile", "termite", "wagon", "tomb", "tentb", "rock"]; // 不打地基的小东西

    public static List<Bad> Look(LandData d, string file)
    {
        var o = new List<Bad>(); var s = new LandState(d); void Add(string w, string n, float x, float z) => o.Add(new(file, w, n, x, z)); float lim = d.Radius - 4; bool In(float x, float z) => Abs(x) < lim && Abs(z) < lim;
        bool Water(float x, float z) { int k = d.Index(x, z); return k >= 0 && d.Water[k] < 0 && !float.IsNaN(d.Level(x, z)) && d.Bare(x, z) < d.Level(x, z) - .05f; }
        // ---- 桥 ----
        for (int i = 0; i < d.Bridges.Length; i++)
        {
            var b = d.Bridges[i]; string id = $"桥{i} {b.K} 长{b.L * 2:f0} 宽{b.W:f1}"; float lx = b.Nz, lz = -b.Nx;
            for (int e = -1; e <= 1; e += 2)
            {
                float yE = e < 0 ? b.Y0 : b.Y1, x = b.X + b.Nx * b.L * e, z = b.Z + b.Nz * b.L * e, worst = 0; for (float v = -.5f; v <= .5f; v += .25f) { float g = d.Bare(x + lx * v * b.W + b.Nx * e * .8f, z + lz * v * b.W + b.Nz * e * .8f) - yE; if (Abs(g) > Abs(worst)) worst = g; }
                if (Abs(worst) > .3f) Add("桥头不平", $"{id} 端{e} 地面比桥面{(worst > 0 ? "高" : "低")} {Abs(worst):f2} 米", x, z);
                if (Water(x + b.Nx * e * 1.5f, z + b.Nz * e * 1.5f)) Add("桥头在水里", id, x, z);
                float steep = 0; for (float t = .5f; t < 16; t += 1) steep = Max(steep, Abs(d.Bare(x + b.Nx * e * (t + 3), z + b.Nz * e * (t + 3)) - d.Bare(x + b.Nx * e * t, z + b.Nz * e * t)) / 3); if (steep > .22f) Add("引道太陡", $"{id} 端{e} 坡 {steep:f2}", x, z);
            }
            float poke = 0; for (float t = -1; t <= 1; t += .05f) for (float v = -.5f; v <= .5f; v += .25f) { float x = b.X + b.Nx * b.L * t + lx * v * b.W, z = b.Z + b.Nz * b.L * t + lz * v * b.W, y = d.Deck(x, z); if (!float.IsNaN(y)) poke = Max(poke, d.Bare(x, z) - y); }
            if (poke > .05f) Add("地面顶穿桥面", $"{id} {poke:f2} 米", b.X, b.Z);
            float lv = d.Level(b.X, b.Z), mid = d.Deck(b.X, b.Z); if (float.IsNaN(lv)) Add("桥下没水", id, b.X, b.Z); else if (mid < lv + (b.K == "pont" ? .25f : .6f)) Add("桥面太低", $"{id} 离水 {mid - lv:f2} 米", b.X, b.Z);
            if (d.Rivers.Length > 0) { var (r, n) = d.Rivers.Select(r => (r, r.L.At(b.X, b.Z))).MinBy(q => q.Item2.D); var p = r.L.Pt(n.S); float c = Abs(p.dx * b.Nx + p.dz * b.Nz); if (n.D < 60 && c > .35f) Add("桥斜跨河", $"{id} 偏 {Asin(Min(1, c)) * 57.3f:f0} 度", b.X, b.Z); }
            // 路：两端各在路的中线上，方向一致
            Road rd = null; float bd = 1e9f; foreach (var r in d.Roads) { float q = r.L.At(b.X, b.Z).D; if (q < bd) { bd = q; rd = r; } }
            if (rd == null || bd > b.W / 2 + 6) { Add("桥不在路上", $"{id} 离最近的路 {(bd > 1e8f ? 999 : bd):f0} 米", b.X, b.Z); continue; }
            for (int e = -1; e <= 1; e += 2)
            {
                float off = 0; foreach (float a in new[] { 0f, 4f }) { float x = b.X + b.Nx * (b.L + a) * e, z = b.Z + b.Nz * (b.L + a) * e; off = Max(off, d.Roads.Min(r => r.L.At(x, z).D)); }
                if (off > .8f) Add("桥路错开", $"{id} 端{e} 差 {off:f1} 米", b.X + b.Nx * b.L * e, b.Z + b.Nz * b.L * e);
            }
            var at = rd.L.Pt(rd.L.At(b.X, b.Z).S); float cs = Abs(at.dx * b.Nx + at.dz * b.Nz); if (cs < .97f) Add("桥路不同向", $"{id} 差 {Acos(Min(1, cs)) * 57.3f:f0} 度", b.X, b.Z);
            if (b.W < rd.W * 2 - .3f && b.K != "pont") Add("桥比路窄", $"{id} 路宽 {rd.W * 2:f1}", b.X, b.Z);
            foreach (var h in d.Houses) for (float t = -b.L - 10; t <= b.L + 10; t += 1) { float x = b.X + b.Nx * t, z = b.Z + b.Nz * t; h.Local(x, z, out float a, out float c); if (Abs(a) < h.W / 2 + b.W / 2 - .4f && Abs(c) < h.D / 2 + b.W / 2 - .4f) { Add("房子堵桥", $"{id} 房{h.I} {h.St} {h.K}", x, z); break; } }
        }
        // ---- 路 ----
        for (int i = 0; i < d.Roads.Length; i++)
        {
            var r = d.Roads[i]; int wet = 0; float wx = 0, wz = 0, depth = 0; for (float q = 0; q <= r.L.Len; q += 1)
            {
                var (x, z, _, _) = r.L.Pt(q); bool w = In(x, z) && Water(x, z) && float.IsNaN(d.Deck(x, z)) && !d.Fords.Any(f => Hyp(f.X - x, f.Z - z) < f.W * .5f + 12) && !d.Lakes.Any(l => l.Ice);
                if (w) { wet++; float p = d.Level(x, z) - d.Bare(x, z); if (p > depth) { depth = p; wx = x; wz = z; } }
                if ((!w || q + 1 > r.L.Len) && wet > 0) { if (wet >= 3 && depth > .6f) Add("路断在水里", $"路{i} {r.K} 长 {wet} 米 深 {depth:f1}", wx, wz); wet = 0; depth = 0; }
            }
            for (float q = 0; q + 12 <= r.L.Len; q += 3) { var (x0, z0, _, _) = r.L.Pt(q); var (x1, z1, _, _) = r.L.Pt(q + 6); var (x2, z2, _, _) = r.L.Pt(q + 12); if (!In(x1, z1)) continue; float ax_ = x1 - x0, az_ = z1 - z0, bx_ = x2 - x1, bz_ = z2 - z1, l = Hyp(ax_, az_) * Hyp(bx_, bz_), c = l < 1e-4f ? -1 : (ax_ * bx_ + az_ * bz_) / l; if (c < .62f) { Add("路急弯", $"路{i} {r.K} 拐 {Acos(Math.Clamp(c, -1, 1)) * 57.3f:f0} 度", x1, z1); break; } }
            foreach (var h in d.Houses) if (h.K == "cwall" && h.Wk is not ("bw" or "bw61")) for (float q = -.5f; q <= .5f; q += .1f) { h.World(q * h.W, 0, out float x, out float z); if (r.L.At(x, z).D < r.W - .3f) { Add("路穿城墙", $"路{i} 墙{h.I} {h.Wk}", x, z); break; } }
            foreach (var h in d.Houses)
            {
                if (Wall(h) || h.K is "hog" or "pile" or "chkp" or "termite" || h.Ruined && d.Ww) continue; float deep = -1; for (float a = -.5f; a <= .5f; a += .125f) for (float c = -.5f; c <= .5f; c += .125f) { h.World(a * h.W, c * h.D, out float x, out float z); var n = r.L.At(x, z); deep = Max(deep, r.W - n.D); }
                if (deep > .5f) Add("房子压路", $"房{h.I} {h.St} {h.K} 压进路{i} {deep:f1} 米", h.X, h.Z);
            }
        }
        // ---- 房子 ----
        var H = d.Houses; for (int i = 0; i < H.Length; i++)
        {
            var h = H[i]; if (Wall(h)) continue; float lo = 1e9f, hi = -1e9f; bool wet = false; for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { h.World(a * h.W, c * h.D, out float x, out float z); float y = s.Bare(x, z); lo = Min(lo, y); hi = Max(hi, y); wet |= Water(x, z); }
            string id = $"房{i} {h.St} {h.K} {h.W:f0}×{h.D:f0}"; if (wet && h.K is not ("ship" or "hog")) Add("房子在水里", id, h.X, h.Z);
            if (!Loose.Contains(h.K ?? "") && h.By - lo > .9f) Add("房子悬空", $"{id} 墙脚离地 {h.By - lo:f1} 米", h.X, h.Z); if (!Loose.Contains(h.K ?? "") && hi - h.By > 1.1f) Add("房子埋土", $"{id} 埋 {hi - h.By:f1} 米", h.X, h.Z);
            for (int k = i + 1; k < H.Length; k++) { var g = H[k]; if (Hyp(g.X - h.X, g.Z - h.Z) > h.R + g.R || h.Rw >= 0 && h.Rw == g.Rw || Loose.Contains(g.K ?? "") || Loose.Contains(h.K ?? "")) continue; float lap = Lap(h, g); if (lap > .35f) Add(Wall(g) ? "房子压城墙" : "房子重叠", $"{id} 与 房{k} {g.St} {g.K} 叠 {lap:f1} 米", (h.X + g.X) / 2, (h.Z + g.Z) / 2); }
        }
        for (int i = 0; i < H.Length; i++) for (int k = 0; k < i; k++) if (Wall(H[i]) && !Wall(H[k]) && !Loose.Contains(H[k].K ?? "") && Hyp(H[i].X - H[k].X, H[i].Z - H[k].Z) < H[i].R + H[k].R && Lap(H[i], H[k]) is > .35f and var l2) Add("房子压城墙", $"房{k} {H[k].St} {H[k].K} 与墙{i} 叠 {l2:f1} 米", H[k].X, H[k].Z);
        // ---- 城墙：同一道墙前后两段要接上，顶面要接平 ----
        for (int i = 0; i + 1 < H.Length; i++)
        {
            var a = H[i]; var b = H[i + 1]; if (a.K != "cwall" || b.K != "cwall" || b.Seg != a.Seg + 1) continue; float best = 1e9f, bx = 0, bz = 0, dy = 0; float Y(House h, int e) => h.By + (h.Top?.Y(e * h.W / 2) ?? h.H); for (int p = -1; p <= 1; p += 2) for (int q = -1; q <= 1; q += 2) { a.World(p * a.W / 2, 0, out float x0, out float z0); b.World(q * b.W / 2, 0, out float x1, out float z1); float g = Hyp(x1 - x0, z1 - z0); if (g < best) { best = g; bx = x0; bz = z0; dy = Abs(Y(a, p) - Y(b, q)); } }
            if (best > .8f && best < 4.5f) Add("城墙有缝", $"墙{i}-{i + 1} {a.Wk} 缝 {best:f1} 米", bx, bz); if (best < 4.5f && dy > (a.Top != null ? .3f : 1.2f)) Add("城墙顶错台", $"墙{i}-{i + 1} {a.Wk} 差 {dy:f1} 米", bx, bz);
        }
        foreach (var g in H.Where(h => h.K == "gate"))
        {
            g.World(0, 1, out float fx, out float fz); fx -= g.X; fz -= g.Z; float off = 1e9f, cs = 0; foreach (var r in d.Roads) { var n = r.L.At(g.X, g.Z); if (n.D < off) { off = n.D; var p = r.L.Pt(n.S); cs = Abs(p.dx * fx + p.dz * fz); } }
            if (off > 2.2f) Add("城门没对路", $"门{g.I} {g.St} 离路 {off:f0} 米", g.X, g.Z); else if (cs < .9f) Add("城门没对路", $"门{g.I} {g.St} 斜 {Acos(cs) * 57.3f:f0} 度", g.X, g.Z);
            float step = 0; for (float t = -g.D / 2 - 8; t < g.D / 2 + 8; t += 1) { g.World(0, t, out float x0, out float z0); g.World(0, t + 1, out float x1, out float z1); step = Max(step, Abs(d.Bare(x1, z1) - d.Bare(x0, z0))); } if (step > .45f) Add("城门口陡", $"门{g.I} 一米落 {step:f1} 米", g.X, g.Z);
        }
        // ---- 树、石头、目标点 ----
        int tr = 0, tb = 0, th = 0; float ax = 0, az = 0; for (int i = 0; i < d.Trunk.Length; i += 3)
        {
            float x = d.Trunk[i], z = d.Trunk[i + 1]; if (!In(x, z)) continue; if (d.Roads.Any(r => r.K != "path" && r.L.At(x, z).D < r.W * .75f)) { tr++; ax = x; az = z; }
            if (d.Bridges.Any(b => { float X = x - b.X, Z = z - b.Z; return Abs(X * b.Nx + Z * b.Nz) < b.L + 5 && Abs(X * b.Nz - Z * b.Nx) < b.W / 2 + .5f; })) { tb++; ax = x; az = z; }
            foreach (int k in s.BoxesAt(x, z)) if (!s.Boxes[k].Thin && s.Boxes[k].Has(x, z, -.1f)) { th++; ax = x; az = z; break; }
        }
        if (tr > 0) Add("树长在路上", $"{tr} 棵", ax, az); if (tb > 0) Add("树堵桥", $"{tb} 棵", ax, az); if (th > 0) Add("树穿房子", $"{th} 棵", ax, az);
        foreach (var k in new[] { "pn", "ps" }) if (d.Desc.TryGetProperty(k, out var p) && p.ValueKind == System.Text.Json.JsonValueKind.Array && p.GetArrayLength() > 2) { float x = p[0].GetSingle(), z = p[1].GetSingle(); if (Water(x, z) && float.IsNaN(d.Deck(x, z))) Add("目标在水里", k, x, z); }
        foreach (var f in d.Forts) foreach (var h in H) if (f.K is not ("church" or "churchyard" or "villa" or "manor") && Abs(h.X - f.X) < f.W / 2 + h.W / 2 - 1 && Abs(h.Z - f.Z) < f.D / 2 + h.D / 2 - 1 && !(Abs(h.X - f.X) < f.W / 2 - h.W / 2 && Abs(h.Z - f.Z) < f.D / 2 - h.D / 2)) Add("房子压院墙", $"房{h.I} {h.St} {h.K} 与院 {f.K}", h.X, h.Z);
        return o;
    }

    public static int Run(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); var want = a.Where(q => q.StartsWith('m') && !q.Contains('=')).SelectMany(q => q.Split(',')).ToHashSet(); bool v = a.Contains("v=1"); var only = a.FirstOrDefault(q => q.StartsWith("only="))?[5..].Split(',');
        var files = Directory.GetFiles(Path.Combine(Paths.Data, "land"), "m*.land").Order().Where(f => want.Count == 0 || want.Contains(Path.GetFileNameWithoutExtension(f))).ToArray(); var all = new List<Bad>[files.Length]; var ids = new string[files.Length];
        Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = 10 }, i => { var d = LandData.Load(files[i]); ids[i] = d.Id; all[i] = Look(d, Path.GetFileNameWithoutExtension(files[i])); });
        var flat = all.SelectMany(q => q).Where(q => only == null || only.Contains(q.What)).ToList(); foreach (var g in flat.GroupBy(q => q.What).OrderByDescending(g => g.Count())) Console.WriteLine($"{g.Key} {g.Count()} 处，{g.Select(q => q.Map).Distinct().Count()} 张图");
        if (v) for (int i = 0; i < files.Length; i++) foreach (var q in all[i]) if (only == null || only.Contains(q.What)) Console.WriteLine($"  {q.Map} {ids[i]} {q.What}：{q.Note} @{q.X:f0},{q.Z:f0}");
        Console.WriteLine(flat.Count == 0 ? $"{files.Length} 张地图全部通过" : $"{files.Length} 张地图共 {flat.Count} 处不对"); return flat.Count == 0 ? 0 : 1;
    }
}
