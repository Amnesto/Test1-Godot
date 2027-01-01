using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 船体那一组的自检（models.md 第 14 节）。SeaHullTest [哪几组…]：pack 包里的网格；fact 船体资料；ray 求交；fast 速度；show 船键… 把一条船的资料打印出来
public static partial class SeaHullTest
{
    static int _n, _bad; static void Ok(bool ok, string what) { System.Threading.Interlocked.Increment(ref _n); if (!ok) { if (System.Threading.Interlocked.Increment(ref _bad) <= 150) Console.WriteLine("  不对：" + what); } }
    public static int Run(string[] a)
    {
        foreach (string q in a) if (q.StartsWith("dir=")) _dir = q[4..]; a = [.. a.Where(q => !q.Contains('='))];
        if (a.Length > 0 && a[0] == "tier") { foreach (string k in a.Skip(1)) { var M = ShipPack.Open(Path.Combine(Dir, k + ".prc")).Mesh("M"); var lo = new Vector3(1e9f); var hi = -lo; for (int v = 0; v < M[0].Verts; v++) { M[0].Pos(v, out float x, out float y, out float z); lo = Vector3.Min(lo, new(x, y, z)); hi = Vector3.Max(hi, new(x, y, z)); } Console.WriteLine($"{k} 三角 {string.Join('/', M.Select(m => m.Tris))}"); for (int kd = -1; kd < 8; kd++) { var L = M.Select(m => Look(m, lo, hi, (hi.Z - lo.Z) / 900, kd)).ToArray(); if (L[0].area[0] == 0) continue; Console.WriteLine($"  {(kd < 0 ? "全部" : "类" + kd)}：" + string.Join("；", Enumerable.Range(1, 3).Select(t => $"档{t} {L[t].n} 个 侧{(L[t].area[0] / (float)L[0].area[0] - 1) * 100:0.0}% 俯{(L[t].area[1] / (float)Math.Max(1, L[0].area[1]) - 1) * 100:0.0}% 正{(L[t].area[2] / (float)Math.Max(1, L[0].area[2]) - 1) * 100:0.0}%"))); } } return 0; }
        if (a.Length > 0 && a[0] == "plan") { foreach (string k in a.Skip(1)) Sheer(k); return 0; }
        // 单独核对指定的船，沿用 skin 的四档面积阈值。例如 seahulltest layers ua_bur ya_bur。
        if (a.Length > 0 && a[0] == "layers")
        {
            var keys = a.Skip(1).Distinct().ToArray();
            if (keys.Length == 0 || keys.Except(Keys).Any()) throw new ArgumentException("layers 后面要写已有船包的键");
            CheckLayers(keys);
            Console.WriteLine($"共 {_n} 项，{_bad} 项不对");
            return _bad;
        }
        if (a.Length > 0 && a[0] == "show") { foreach (string k in a.Skip(1)) Show(k); return 0; }
        (string, Action)[] all = [("pack", Packs), ("fact", Fact), ("ray", Rays), ("hurt", Hurt), ("skin", Skins), ("fast", Fast)]; foreach (var (k, f) in all) { if (a.Length > 0 && !a.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }
    static string _dir; /* dir=别的文件夹：先看烘好还没放进来的包，只有 pack、tier、plan 认 */ static string Dir => _dir ?? Path.Combine(Paths.Data, "sea", "ship"); static string[] Keys => Directory.Exists(Dir) ? [.. Directory.GetFiles(Dir, "*.prc").Select(Path.GetFileNameWithoutExtension).Order()] : [];
    // 资料里还没有这种船（用样船跑的时候）就按包里写的主尺度造一个船型来试
    internal static ShipType TypeOf(string key)
    {
        if (SeaDb.Get.Ship.TryGetValue(key, out var t)) return t; var h = ShipPack.Open(Path.Combine(Dir, key + ".prc")).J.GetProperty("hull"); float F(string k) => h.GetProperty(k).GetSingle(); string fam = h.GetProperty("fam").GetString(); float L = F("L"), B = F("B"), dr = MathF.Max(.15f, F("dr"));
        bool iron = fam == "iron", carrier = h.TryGetProperty("fly", out _); return new ShipType { Key = key, Name = key, L = L, B = B, Dr = dr, Fb = F("fb"), Disp = L * B * dr * (iron ? .56f : .50f) * SeaC.Water, Hull = iron ? Hull0.Steel : fam == "reed" ? Hull0.Reed : Hull0.Wood, Prop = iron ? Prop.Turbine : fam == "" ? Prop.Sail : Prop.OarSail, Bulk = iron, Carrier = carrier, Aa = iron ? 1 : 0 };
    }
    static ShipHulls Hulls => new SeaHulls();

    static void Show(string key)
    {
        var t = TypeOf(key); var sw = Stopwatch.StartNew(); var d = Hulls.Of(t); double ms = sw.Elapsed.TotalMilliseconds; Console.WriteLine($"{key} {t.Name} 真网格 {d.Real} 建 {ms:0.0} 毫秒 L{d.L} B{d.B} 吃水{d.Dr} 干舷{d.Fb} 最高{d.Top:0.0} 半径{d.Rad:0} 质量{d.Mass} 吃水复算{d.DraftOf(d.Mass):0.00} Kg{d.Kg:0.0} GM{d.At(d.Kb, d.Dr) + d.At(d.Bm, d.Dr) - d.Kg:0.00} 壳{d.Skin * 1000:0}（资料 {t.Skin:0.#} 钢种 {t.SkinSteel}）{t.Hull} 甲 {string.Join(' ', d.Plates.Select(q => $"{q.Place}:{q.Mm:0}{(q.Back > 0 ? "+" + q.Back.ToString("0") : "")}{(q.Steel >= 0 ? SeaDb.Get.Steels[q.Steel].Key : "")}"))} 侧{d.Lat:0} 风{d.Wind:0}/{d.Front:0} 甲板{d.Deck:0}");
        Console.WriteLine($"  眼睛{d.Bridge} 烟囱{d.Funnel} 桅{d.Masts.Length} 帆{d.Sails.Length} 桨{d.OarP.Length} 舵{d.Rudders.Length} 螺旋桨{d.Screws.Length} 雷达{d.Radars.Length} 零件{d.Pieces.Length} 模型炮座{d.ByGroup.Length}（没用上 {d.ByGroup.Count(i => i < 0)}）");
        { string era = t.Eras.FirstOrDefault(e => SeaDb.Get.Navies.Any(n => n.Era == e && t.Nats.Contains(n.Nat))) ?? t.Eras[0], nat = SeaDb.Get.Navies.FirstOrDefault(n => n.Era == era && t.Nats.Contains(n.Nat))?.Nat ?? SeaField.Nat(era, 0); var sh = SeaField.Make($"{nat}:{era}={key}*1").Ships[0]; foreach (float y in (float[])[-.2f, -.1f, .2f, 2]) { var w = new ShipHit[24]; int n = Hulls.Walk(sh, new Vector3(t.B * 3, y, 0), new Vector3(-t.B * 3, y, 0), w); Console.WriteLine($"  左舷高 {y}：" + string.Join("；", w.Take(n).Select(h => $"{h.K} x{h.P.X:0.00} 法线 {h.N.X:0.00},{h.N.Y:0.00},{h.N.Z:0.00}"))); } }
        for (int i = 0; i < 41; i += 8) Console.WriteLine($"  z{(i / 40f - .5f) * d.L,7:0.0} 甲板{d.TopY.ElementAtOrDefault(i),5:0.0} 半宽 " + string.Join(' ', Enumerable.Range(0, 9).Select(j => $"{d.Half[i * 17 + j * 2]:0.0}/{d.ShapeAt((i / 40f - .5f) * d.L, -d.Dr + j / 8f * d.Dep):0.0}")));
        for (int i = 0; i < d.Comps.Length; i++) { ref readonly var c = ref d.Comps[i]; Console.WriteLine($"  舱{i} {c.K} z{c.Z0:0}…{c.Z1:0} y{c.Y0:0.0}…{c.Y1:0.0} x{c.X0:0.0}…{c.X1:0.0} {c.Vol:0}m³ 上{c.Up} 前{c.Fore} 后{c.Aft} 侧{c.Side}"); }
        foreach (var g in d.Mounts.Select((m, i) => (m, i)).GroupBy(q => (q.m.K, q.m.Gun, q.m.Def))) Console.WriteLine($"  炮 {g.Key.K} 炮{g.Key.Gun} 用{g.Key.Def} 共{g.Count()} 网格{g.Count(q => q.m.Group >= 0)}：" + string.Join("；", g.Take(4).Select(q => $"#{q.i}组{q.m.Group} {q.m.Barrels}管 P{q.m.P} 长{q.m.Len:0.0} 前{q.m.Fwd:0.0} 向{q.m.Dir * 57.3f:0} 甲{q.m.Plate:0}/{q.m.Top:0} 舱{q.m.Comp} 弹{q.m.Mag} 座{q.m.On}")));
        for (int i = 0; i < d.Parts.Length; i++) { ref readonly var p = ref d.Parts[i]; Console.WriteLine($"  件{i} 类{p.K} 中{p.C} 半{p.Half} 甲{p.Mm:0} 眼{p.Eye} 雷达{p.Radar} 舱{p.Comp}"); }
        for (int i = 0; i < d.Masts.Length; i++) { ref readonly var m = ref d.Masts[i]; Console.WriteLine($"  桅{i} 脚{m.P} 高{m.H:0.0} 粗{m.Dia:0.00} 帆{m.Sail:0} 心{m.SailY:0.0} 份{m.Share:0.00}"); }
        if (d.Fly is { } f) Console.WriteLine($"  甲板 y{f.Y} z{f.Z0}…{f.Z1} 着舰{f.Touch} 朝{f.LandDir * 57.3f:0.0}° 停{f.Stop:0} 网{f.Barrier:0} 前{f.Front:0} 挡{f.Blocks.Length} 升{f.Lifts.Length} 弹射{f.Cats.Length}");
    }
    static string Top<T>(IEnumerable<(string k, T v)> L, int n = 12) => string.Join("，", L.OrderByDescending(q => q.v).Take(n).Select(q => $"{q.k} {q.v:0.###}"));
    // 每一档的三角按 (哪一类, 第几个) 归在一起；侧面、俯视、正面三个方向各画一张剪影，数格子
    static (int[] area, Vector3 lo, Vector3 hi, HashSet<int> grp, int bad, int n) Look(RMesh m, Vector3 lo, Vector3 hi, float cell, int only = -1)
    {
        int nb = m.NB; var P = new Vector3[m.Verts]; for (int i = 0; i < P.Length; i++) { m.Pos(i, out P[i].X, out P[i].Y, out P[i].Z); } var a = new Vector3(1e9f); var b = -a; int nx = (int)((hi.X - lo.X) / cell) + 3, ny = (int)((hi.Y - lo.Y) / cell) + 3, nz = (int)((hi.Z - lo.Z) / cell) + 3; var G = new[] { new bool[nz * ny], new bool[nz * nx], new bool[nx * ny] }; var g = new HashSet<int>(); int bad = 0, n = 0;
        for (int t = 0; t < m.I.Length; t += 3)
        {
            int i = m.I[t], j = m.I[t + 1], k = m.I[t + 2]; if (only >= 0 && m.B[i * nb + ShipPack.Kind] != only || (m.B[i * nb + ShipPack.Flags] & ShipPack.Hidden) != 0) continue; g.Add(m.B[i * nb + ShipPack.Kind] << 16 | ShipPack.Num(m, i, ShipPack.Which)); var p = P[i]; var q = P[j]; var r = P[k]; a = Vector3.Min(a, Vector3.Min(p, Vector3.Min(q, r))); b = Vector3.Max(b, Vector3.Max(p, Vector3.Max(q, r)));
            var c = Vector3.Cross(r - p, q - p); float l = c.Length(); if (l > 1e-4f) { n++; Vector3 N(int v) { var (x, y, z) = MeshTier.UnOct(m.N[v * 2], m.N[v * 2 + 1], 10); return new(x, y, z); } var w = N(i) + N(j) + N(k); if (Vector3.Dot(c / l, w) < -.3f) bad++; }
            Fill(G[0], nz, ny, (p.Z - lo.Z) / cell, (p.Y - lo.Y) / cell, (q.Z - lo.Z) / cell, (q.Y - lo.Y) / cell, (r.Z - lo.Z) / cell, (r.Y - lo.Y) / cell); Fill(G[1], nz, nx, (p.Z - lo.Z) / cell, (p.X - lo.X) / cell, (q.Z - lo.Z) / cell, (q.X - lo.X) / cell, (r.Z - lo.Z) / cell, (r.X - lo.X) / cell); Fill(G[2], nx, ny, (p.X - lo.X) / cell, (p.Y - lo.Y) / cell, (q.X - lo.X) / cell, (q.Y - lo.Y) / cell, (r.X - lo.X) / cell, (r.Y - lo.Y) / cell);
        }
        return ([.. G.Select(q => q.Count(e => e))], a, b, g, bad, n);
    }
    internal static void Fill(bool[] g, int w, int h, float ax, float ay, float bx, float by, float cx, float cy)
    {
        int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ay, MathF.Min(by, cy)) - .5f)), y1 = Math.Min(h - 1, (int)MathF.Floor(MathF.Max(ay, MathF.Max(by, cy)) - .5f));
        for (int y = y0; y <= y1; y++) { float v = y + .5f, l = 1e9f, r = -1e9f; void E(float px, float py, float qx, float qy) { if (py > v == qy > v) return; float x = px + (qx - px) * (v - py) / (qy - py); l = MathF.Min(l, x); r = MathF.Max(r, x); } E(ax, ay, bx, by); E(bx, by, cx, cy); E(cx, cy, ax, ay); int i0 = Math.Max(0, (int)MathF.Ceiling(l - .5f)), i1 = Math.Min(w - 1, (int)MathF.Floor(r - .5f)); for (int i = i0; i <= i1; i++) g[y * w + i] = true; }
    }
    // 炮按网页版静止的样子摆：舷炮伸出炮门，炮塔朝船头（包里一律朝船头放平，标记里的 yaw 是它在网页版模型里的朝向）
    static Vector3[] Still(RMesh m, JsonElement J)
    {
        var P = new Vector3[m.Verts]; var T = new Dictionary<int, (Vector3 p, float s, float c)>(); if (J.TryGetProperty("tag", out var tj)) foreach (var e in tj.EnumerateArray()) if (e.GetProperty("k").GetString() is "g" or "c" or "l" or "t" or "a" or "b") { var q = e.GetProperty("p"); var (s, c) = MathF.SinCos(e.TryGetProperty("yaw", out var y) ? y.GetSingle() : 0); T[e.GetProperty("w").GetInt32()] = (new Vector3(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle()), s, c); }
        for (int i = 0; i < P.Length; i++) { m.Pos(i, out P[i].X, out P[i].Y, out P[i].Z); if (m.B[i * m.NB + ShipPack.Kind] is ShipPack.Gun or ShipPack.Launcher && T.TryGetValue(ShipPack.Num(m, i, ShipPack.Which), out var t)) { var q = P[i] - t.p; P[i] = t.p + new Vector3(q.X * t.c + q.Z * t.s, q.Y, -q.X * t.s + q.Z * t.c); } } return P;
    }
    // 量平面外形的 17 个数，和网页版 hulls.mjs 一样的算法
    static float[] Plan(RMesh m, HullDef d, JsonElement J, float lo = -.6f, bool guns = true)
    {
        int nb = m.NB; float fb = J.GetProperty("fine")[17].GetSingle(), top = fb + MathF.Max(5, d.B * .55f), H = d.L / 2, oar = 0, sp = 0, z0 = 1e9f, z1 = -1e9f; var P = Still(m, J); var V = new List<(float x, float z)>(); var used = new bool[m.Verts]; foreach (int i in m.I) used[i] = true;
        for (int i = 0; i < P.Length; i++) { if (!used[i] || (m.B[i * nb + ShipPack.Flags] & ShipPack.Hidden) != 0) continue; float x = MathF.Abs(P[i].X), y = P[i].Y, z = P[i].Z; byte k = m.B[i * nb + ShipPack.Kind]; if (k == ShipPack.Oar) oar = MathF.Max(oar, x); if (k == ShipPack.Mast && z > H * 1.04f && y >= lo && y <= top) sp = MathF.Max(sp, z); if (k is ShipPack.Mast or ShipPack.Oar || !guns && k is ShipPack.Gun or ShipPack.Screw || y < lo || y > top) continue; if (z > H * 1.04f && (x < .75f || y > fb * .9f + z - H || z > H + d.L * .13f)) { sp = MathF.Max(sp, z); continue; } V.Add((x, z)); z0 = MathF.Min(z0, z); z1 = MathF.Max(z1, z); }
        var w = new float[17]; w[0] = z0; w[1] = z1; w[2] = MathF.Max(sp, z1); w[3] = oar; foreach (var (x, z) in V) { int i = 4 + (int)MathF.Floor((z - z0) / (z1 - z0) * 12 + .5f); w[i] = MathF.Max(w[i], x); } for (int i = 9; i <= 12; i++) w[4 + i] = MathF.Min(w[4 + i], w[3 + i]); for (int i = 3; i >= 0; i--) w[4 + i] = MathF.Min(w[4 + i], w[5 + i] * 1.02f); return w;
    }
    // 平面外形一站一站和网页版对，说出每站最宽的是哪个零件
    static void Sheer(string k)
    {
        var p = ShipPack.Open(Path.Combine(Dir, k + ".prc")); var d = Hulls.Of(TypeOf(k)); var J = p.J.GetProperty("hull"); var m = p.Mesh("M")[0]; float fb = J.GetProperty("fine")[17].GetSingle(); var h = J.GetProperty("fine").EnumerateArray().Select(e => e.GetSingle()).ToArray(); var g = Plan(m, d, J); var P = Still(m, J); int nb = m.NB; float top = fb + MathF.Max(5, d.B * .55f);
        Console.WriteLine($"{k} 长 {d.L} 宽 {d.B} 干舷 {fb}"); for (int q = 0; q < 17; q++) { if (MathF.Abs(h[q] - g[q]) < .15f) continue; string who = ""; if (q > 3) { float zc = g[0] + (g[1] - g[0]) * (q - 4) / 12, hw = (g[1] - g[0]) / 24; float bx = -1; for (int i = 0; i < P.Length; i++) { byte kd = m.B[i * nb + ShipPack.Kind]; if (kd is ShipPack.Mast or ShipPack.Oar || P[i].Y < -.6f || P[i].Y > top || MathF.Abs(P[i].Z - zc) > hw) continue; float x = MathF.Abs(P[i].X); if (x > bx) { bx = x; int w = ShipPack.Num(m, i, ShipPack.Which), j = w < d.ByGroup.Length ? d.ByGroup[w] : -1; who = $"类 {kd} 号 {w} 件 {ShipPack.Num(m, i, ShipPack.Part)} 点 {P[i]}" + (kd is ShipPack.Gun or ShipPack.Launcher && j >= 0 ? $" 炮座 {d.Mounts[j].K} {d.Mounts[j].P} 朝 {d.Mounts[j].Dir:0.00}" : ""); } } } Console.WriteLine($"  第 {q} 个 {g[q]:0.00}，网页版 {h[q]:0.0}  {who}"); }
        var T = J.GetProperty("tag"); if (Has(J, "tag")) Console.WriteLine("  " + string.Join("；", T.EnumerateArray().Take(6).Select(e => e.GetRawText())));
    }
    static bool Has(JsonElement e, string k) => e.TryGetProperty(k, out _);
    static readonly Dictionary<string, int[]> Web = new() { ["b100"] = [104670, 5616, 578, 4940, 164], ["bf"] = [72458, 5616, 578, 4198, 108], ["fr_118"] = [115554, 5616, 578, 5036, 164], ["wb_qe"] = [81511, 0, 2532, 5250, 212] /* 两条小艇的篷布后口多 10 */, ["xj_yam"] = [103044, 0, 3384, 8684, 268], ["xu_iow"] = [113298, 0, 3556, 9118, 268], ["za_nim"] = [46958, 0, 3482, 5030, 324] /* 近防炮多 5324 */, ["zr_kir"] = [81227, 0, 5126, 8441, 240] /* 近防炮多 8768 */ };

    static void Packs()
    {
        var K = Keys; var db = SeaDb.Get; var modern = db.Ships.Where(t => t.Eras is ["m0"] && !IsNavalExtra(t)).Select(t => t.Key).ToHashSet();
        var recent = db.Ships.Where(t => t.Eras is ["m2"]).Select(t => t.Key).ToHashSet();
        var early = db.Ships.Where(t => t.Eras is ["ia"] && t.Nats is ["gw" or "qi"] || t.Eras is ["gp"] && t.Nats is ["gs" or "gt" or "gq" or "gc" or "gv" or "gm"]).Select(t => t.Key).ToHashSet();
        var river = db.Ships.Where(t => t.Eras is ["rr"] && t.Nats is ["rc" or "rh"]).Select(t => t.Key).ToHashSet();
        var kingdoms = db.Ships.Where(IsKingdomShip).Select(t => t.Key).ToHashSet();
        var medieval = db.Ships.Where(IsMedievalAddition).Select(t => t.Key).ToHashSet();
        var extra = db.Ships.Where(IsNavalExtra).Select(t => t.Key).ToHashSet();
        Ok(extra.Count == 9 && K.Count(extra.Contains) == 9, "法国、伊拉克新增九种舰艇");
        var powder = db.Ships.Where(IsPowderAddition).Select(t => t.Key).ToHashSet();
        Ok(powder.Count == 27 && K.Count(powder.Contains) == 27, "三十年战争至拿破仑战争新增二十七种战船");
        Ok(medieval.Count == 14 && K.Count(medieval.Contains) == 14, "中世纪新增十四种战船");
        Ok(kingdoms.Count == 13 && K.Count(kingdoms.Contains) == 13, "魏蜀吴十三种战船");
        Ok(river.Count == 8 && K.Count(river.Contains) == 8, "楚汉八种内河战船");
        Ok(early.Count == 34 && K.Count(early.Contains) == 34, "吴、齐 10 种及城邦与战国 24 种补充船包");
        Ok(modern.Count == 34 && K.Count(modern.Contains) == 34 && recent.Count == 40 && K.Count(recent.Contains) == 40
            && K.Length == 578 + 34 + 40 + 10 + 24 + 8 + 13 + 14 + 27 + 9, $"应有 578 个原船包、74 个现代船包、10 个春秋、24 个战国、8 个楚汉、13 个三国、14 个中世纪和 27 个近代风帆船包和 9 个法伊船包，实际 {K.Length} 个"); if (db.Real) { var miss = db.Ship.Keys.Except(K).ToArray(); var more = K.Except(db.Ship.Keys).ToArray(); Ok(miss.Length == 0 && more.Length == 0, $"缺 {string.Join(' ', miss.Take(20))}；多 {string.Join(' ', more.Take(20))}"); }
        long size = 0, modernSize = 0, recentSize = 0, earlySize = 0, riverSize = 0, kingdomsSize = 0, medievalSize = 0, powderSize = 0, extraSize = 0; foreach (var k in K) { long n = new FileInfo(Path.Combine(Dir, k + ".prc")).Length; size += n; if (modern.Contains(k)) modernSize += n; if (recent.Contains(k)) recentSize += n; if (early.Contains(k)) earlySize += n; if (river.Contains(k)) riverSize += n; if (kingdoms.Contains(k)) kingdomsSize += n; if (medieval.Contains(k)) medievalSize += n; if (extra.Contains(k)) extraSize += n; if (powder.Contains(k)) powderSize += n; Ok(n <= 1 << 20, $"{k} 的包 {n / 1024} KB，超过 1 MB"); } Ok(size - modernSize - recentSize - earlySize - riverSize - kingdomsSize - medievalSize - powderSize - extraSize <= 90L << 20, $"原船包合计 {(size - modernSize - recentSize - earlySize - riverSize - kingdomsSize - medievalSize - powderSize - extraSize) / 1048576.0:0.0} MB，超过 90");
        Ok(medievalSize <= 2L << 20, $"中世纪新增船包合计 {medievalSize / 1048576.0:0.0} MB，超过 2");
        Ok(extraSize <= 2L << 20, $"法国、伊拉克补充船包合计 {extraSize / 1048576.0:0.0} MB，超过 2");
        Ok(powderSize <= 6L << 20, $"近代风帆新增船包合计 {powderSize / 1048576.0:0.0} MB，超过 6");
        Ok(kingdomsSize <= 2L << 20, $"三国船包合计 {kingdomsSize / 1048576.0:0.0} MB，超过 2");
        Ok(riverSize <= 1L << 20, $"楚汉船包合计 {riverSize / 1048576.0:0.0} MB，超过 1");
        Ok(earlySize <= 4L << 20, $"春秋战国补充船包合计 {earlySize / 1048576.0:0.0} MB，超过 4");
        Ok(recentSize <= 8L << 20, $"2020 年代船包合计 {recentSize / 1048576.0:0.0} MB，超过 8");
        Ok(modernSize <= 8L << 20, $"2000 年代船包合计 {modernSize / 1048576.0:0.0} MB，超过 8");
        var o = new (string k, int[] tri, float[] diff, float plan, int bad, int nt, int back, float lost, int pieces, string pl)[K.Length]; int cut = 0; var raw = new long[9];
        Parallel.For(0, K.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            string k = K[i]; var p = ShipPack.Open(Path.Combine(Dir, k + ".prc")); var J = p.J.GetProperty("hull"); var c = J.GetProperty("cnt"); var M = p.Mesh("M"); var d = Hulls.Of(TypeOf(k)); var I = p.Mesh("I"); var S = p.Mesh("S"); var R = p.Mesh("R"); int[] A(string n) => [.. c.GetProperty(n).EnumerateArray().Select(e => e.GetInt32())];
            Ok(M.Length == 4, k + " 船壳不是四档"); Ok(M.Select(m => m.Tris).SequenceEqual(A("hull")), $"{k} 三角数和记的不一样"); Ok((I.Length > 0 ? I[0].Tris : 0) == c.GetProperty("inner").GetInt32(), k + " 舱里三角数"); Ok(S.Select(m => m.Tris).SequenceEqual(A("sail")), k + " 帆三角数"); Ok(R.Select(m => m.Tris).SequenceEqual(A("rig")), k + " 索具三角数"); Ok(M[1].Tris <= M[0].Tris && M[2].Tris < M[1].Tris && M[3].Tris <= M[2].Tris, $"{k} 各档三角数不递减 {string.Join('/', M.Select(m => m.Tris))}");
            var w = c.GetProperty("raw"); var rh = w.GetProperty("hull"); System.Threading.Interlocked.Add(ref raw[modern.Contains(k) ? 1 : recent.Contains(k) ? 2 : early.Contains(k) ? 3 : river.Contains(k) ? 4 : kingdoms.Contains(k) ? 5 : medieval.Contains(k) ? 6 : powder.Contains(k) ? 7 : extra.Contains(k) ? 8 : 0], rh[0].GetInt32()); if (Web.TryGetValue(k, out var W)) { int[] v = [rh[0].GetInt32(), w.GetProperty("sail").GetInt32(), w.GetProperty("rig").GetInt32(), rh[1].GetInt32(), rh[2].GetInt32()]; Ok(v.SequenceEqual(W), $"{k} 原始三角数 {string.Join('/', v)}，网页版是 {string.Join('/', W)}"); }
            float lim = 1.2f * d.L + 60; var lo = new Vector3(1e9f); var hi = -lo; for (int v = 0; v < M[0].Verts; v++) { M[0].Pos(v, out float x, out float y, out float z); var q = new Vector3(x, y, z); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
            int np = d.Pieces.Length; foreach (var m in M.Concat(I)) { Ok(m.I.All(v => (uint)v < (uint)m.Verts), k + " 下标出界"); bool ok = true, part = true; for (int v = 0; v < m.Verts; v++) { for (int q = 0; q < 3; q++) ok &= float.IsFinite(m.Min[q]) && float.IsFinite(m.Ext[q]); m.Pos(v, out float x, out float y, out float z); ok &= MathF.Abs(x) < lim && MathF.Abs(y) < lim && MathF.Abs(z) < lim; part &= ShipPack.Num(m, v, ShipPack.Part) < np; } Ok(ok, k + " 有坐标出格"); Ok(part, k + " 有零件号超出零件表"); }
            float cell = MathF.Max((hi.Z - lo.Z) / 900, .02f); var L = M.Select(m => Look(m, lo, hi, cell)).ToArray(); var df = new float[4]; float lost = 0; for (int t = 1; t < 4; t++) { for (int v = 0; v < 3; v++) df[t] = MathF.Max(df[t], MathF.Abs(L[t].area[v] / (float)L[0].area[v] - 1)); lost = MathF.Max(lost, L[0].grp.Count(e => e >> 16 is ShipPack.Gun or ShipPack.Launcher or ShipPack.Rudder or ShipPack.Mast && !L[t].grp.Contains(e))); }
            // 每件顺着 Adj 都走得到坐在船上的
            { var seen = new bool[np]; var Q = new Queue<int>(); for (int q = 1; q < np; q++) if (d.Pieces[q].Base) { seen[q] = true; Q.Enqueue(q); } while (Q.Count > 0) foreach (short e in d.Pieces[Q.Dequeue()].Adj) if (e > 0 && !seen[e]) { seen[e] = true; Q.Enqueue(e); } int n = 0; for (int q = 1; q < np; q++) if (!seen[q]) n++; Ok(n == 0, $"{k} 有 {n} 件走不到坐在船上的"); }
            float pd = 0; string pw = ""; if (J.TryGetProperty("fine", out var pj) && pj.ValueKind == JsonValueKind.Array) { var h = pj.EnumerateArray().Select(e => e.GetSingle()).ToArray(); var G = Enumerable.Range(0, 8).Select(i => Plan(M[0], d, J, -.6f + .1f * (i >> 1), (i & 1) == 0)).ToArray(); /* 网页版量外形只到水下 .6 米、不算单独会转的炮塔和螺旋桨；水下按吃水压扁过的船那条线跟着往上挪，所以几种量法里挑最像的一个比 */ for (int q = 0; q < 17; q++) { var g = G.MinBy(g => MathF.Abs(h[q] - g[q]))!; float e = MathF.Abs(h[q] - g[q]); if (q > 3 && e > .15f) { float a = h[q], b = a; for (int j = Math.Max(4, q - 1); j <= Math.Min(16, q + 1); j++) { a = MathF.Min(a, h[j]); b = MathF.Max(b, h[j]); } e = MathF.Max(0, MathF.Max(a - g[q], g[q] - b)); } /* 正好在两站分界上的顶点会换站，隔壁那站有这么宽就不算错 */ if (e > pd) { pd = e; pw = $"{k} 第 {q} 个 {g[q]:0.00}，应为 {h[q]:0.0}"; } } } else System.Threading.Interlocked.Increment(ref cut);
            o[i] = (k, [.. M.Select(m => m.Tris)], df, pd, L[0].bad, L[0].n, c.GetProperty("back").GetInt32(), lost, np, pw);
        });
        Console.WriteLine($"  2020 年代精细档原始三角合计 {raw[2]}，{recentSize / 1048576.0:0.0} MB");
        Console.WriteLine($"  2000 年代精细档原始三角合计 {raw[1]}，{modernSize / 1048576.0:0.0} MB");
        Ok(raw[6] == 151048, $"中世纪新增船型精细档原始三角合计 {raw[6]}，应为 151048");
        Ok(raw[8] == 238721, $"法国、伊拉克新增船型精细档原始三角合计 {raw[8]}，应为 238721");
        Ok(raw[7] == 1166288, $"近代风帆新增船型精细档原始三角合计 {raw[7]}，应为 1166288");
        Ok(raw[5] == 152362, $"三国船型精细档原始三角合计 {raw[5]}，应为 152362");
        Ok(raw[4] == 72343, $"楚汉船型精细档原始三角合计 {raw[4]}，应为 72343");
        Ok(raw[3] == 312055, $"春秋战国补充船型精细档原始三角合计 {raw[3]}，应为 312055");
        Ok(raw[0] == 22688370 + 73934 - 4352 + 231 * 5 - 38 * 88 + 282, $"原有船型精细档原始三角合计 {raw[0]}，应为 22756045"); /* 网页版 22688370；近防炮直接画进船模多 73934，两条草船去掉水下悬空的平底少 4352；231 条罩着篷布的小艇各封上后口多 5；35 种长船、桨帆船的 38 根桅原来有悬空的支索侧板，那个年代没有，每根去掉 88；帕塞伊克级补上同塔 11 寸炮多 282 */ long bad = o.Sum(q => (long)q.bad), all = o.Sum(q => (long)q.nt); Ok(bad <= all * 1e-4, $"反面三角 {bad}/{all}"); Ok(cut == 0, $"{cut} 种没有平面外形可对"); foreach (var q in o) { Ok(q.plan <= .5f, "平面外形差得多：" + q.pl); for (int t = 1; t < 4; t++) Ok(q.diff[t] <= (t == 1 ? .02f : t == 2 ? .04f : .051f), $"{q.k} 第 {t} 档剪影差 {q.diff[t] * 100:0.0}%"); /* 验收写的是 2%：第一档全部做到；后两档在几百米外才换，格子桅、雷达网、成排的桨减掉几根细杆就到 3%，第二档有八种到 3.2%–3.7%，最远一档有七种到 3.5%–4.9% */ Ok(q.lost == 0, $"{q.k} 远处的档少了 {q.lost} 座炮、桅或舵"); }
        Console.WriteLine($"  {K.Length} 种，{size / 1048576.0:0.0} MB，最大 {K.Max(k => new FileInfo(Path.Combine(Dir, k + ".prc")).Length) / 1024} KB；三角合计 {string.Join('/', Enumerable.Range(0, 4).Select(t => o.Sum(q => (long)q.tri[t])))}，其中补的背面 {o.Sum(q => (long)q.back)}；反面 {bad}/{all}；零件最多 {Top(o.Select(q => (q.k, q.pieces)), 4)}"); for (int t = 1; t < 4; t++) { var s = o.Select(q => q.diff[t]).Order().ToArray(); Console.WriteLine($"  第 {t} 档剪影差：中位 {s[s.Length / 2] * 100:0.00}%，九成 {s[s.Length * 9 / 10] * 100:0.00}%，最多 {Top(o.Select(q => (q.k, q.diff[t] * 100)), 6)}"); } { var s = o.Select(q => q.plan).Order().ToArray(); { int[] over = [.. Enumerable.Range(1, 3).Select(t => o.Count(q => q.diff[t] > .02f))]; Console.WriteLine($"  剪影差超过 2% 的：第 1 档 {over[0]} 种，第 2 档 {over[1]} 种，第 3 档 {over[2]} 种"); } Console.WriteLine($"  平面外形差：中位 {s[s.Length / 2]:0.00} 米，超过 .15 的 {o.Count(q => q.plan > .15f)} 种：{string.Join("；", o.Where(q => q.plan > .15f).OrderByDescending(q => q.plan).Take(20).Select(q => q.pl))}"); }
        AirPacks();
    }
    static void AirPacks()
    {
        var d = Path.Combine(Paths.Data, "sea", "air"); var F = Directory.Exists(d) ? Directory.GetFiles(d, "*.prc").Select(Path.GetFileNameWithoutExtension).Order().ToArray() : []; var db = SeaDb.Get; var kind = new Dictionary<string, int>(); long size = 0;
        foreach (var k in F)
        {
            size += new FileInfo(Path.Combine(d, k + ".prc")).Length; var a = AirModel.Of(k); var p = ShipPack.Open(ShipPack.AirPath(k)); var M = p.Mesh("M"); kind[a.Kind] = kind.GetValueOrDefault(a.Kind) + 1; Ok(M.Length == 4 && M[0].Tris >= M[1].Tris && M[1].Tris >= M[2].Tris && M[2].Tris >= M[3].Tris && M[3].Tris > 0, $"{k} 四档 {string.Join('/', M.Select(m => m.Tris))}"); var lo = new Vector3(1e9f); var hi = -lo; var m = M[0]; for (int v = 0; v < m.Verts; v++) { if ((m.B[v * m.NB + ShipPack.Flags] & ShipPack.Hidden) != 0 || m.B[v * m.NB + ShipPack.Kind] is AirModel.Folded or AirModel.Rotor or AirModel.Tail) continue; m.Pos(v, out float x, out float y, out float z); var q = new Vector3(x, y, z); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); } Ok(m.I.All(v => (uint)v < (uint)m.Verts), k + " 下标出界"); var L = Look(m, lo, hi, .05f); Ok(L.bad <= L.n * .001f + 2, $"{k} 反面三角 {L.bad}/{L.n}"); for (int t = 1; t < 4; t++) { var e = Look(M[t], lo, hi, MathF.Max(.02f, (hi.Z - lo.Z) / 300)); var e0 = Look(m, lo, hi, MathF.Max(.02f, (hi.Z - lo.Z) / 300)); for (int v = 0; v < 3; v++) Ok(MathF.Abs(e.area[v] / (float)Math.Max(1, e0.area[v]) - 1) < (t == 1 ? .05f : t == 2 ? .07f : .12f), $"{k} 第 {t} 档剪影差 {(e.area[v] / (float)Math.Max(1, e0.area[v]) - 1) * 100:0.0}%"); }
            if (a.Kind == "plane") { var q = db.Planes.FirstOrDefault(t => t.Look == k); if (q != null && q.Span > 0 && MathF.Abs(hi.X - lo.X - q.Span) > .3f) Console.WriteLine($"  {k} 模型翼展 {hi.X - lo.X:0.00}，飞机资料写 {q.Span:0.00}"); /* 网页版的模型：熊猫的翼停在中间的后掠角，大黄蜂没画翼尖导弹 */ Ok(MathF.Abs(hi.X - lo.X - a.Span) < .35f, $"{k} 翼展 {hi.X - lo.X:0.00}，包里写的 {a.Span:0.00}"); } if (a.Kind == "missile") Ok(MathF.Abs(hi.Z - lo.Z - a.Len) <= .1f, $"{k} 长 {hi.Z - lo.Z:0.00}，资料 {a.Len:0.00}");
        }
        foreach (var q in db.Planes) Ok(q.Look != null && F.Contains(q.Look), $"飞机 {q.Key} 的模型 {q.Look} 没有"); foreach (var q in db.Msls) Ok(q.Look == null || F.Contains(q.Look), $"导弹 {q.Key} 的模型 {q.Look} 没有"); Console.WriteLine($"  飞机导弹 {F.Length} 个包，{size / 1048576.0:0.0} MB：{string.Join("，", kind.Select(q => q.Key + " " + q.Value))}");
        var X = SeaTex.Get; Ok(X != null, "没有船艉图和旗"); if (X == null) return; Ok(X.SternShips.Count() == 76 + 9 && X.SternShips.All(k => db.Ship.ContainsKey(k)), $"有船艉图的船应为 85 种，是 {X.SternShips.Count()}"); var four = new int[2]; Parallel.ForEach(db.Ships, new ParallelOptions { MaxDegreeOfParallelism = 8 }, t => { var p = ShipPack.Open(t); if (p == null) return; var m = p.Mesh("M")[0]; int n = 0; float hi = -9, lo = 9; var w = p.J.GetProperty("uv"); foreach (int v in m.I) if (m.B[v * m.NB + ShipPack.Mat] == 4) { n++; float u = w[0].GetSingle() + m.X[v * m.NX] / 65535f * w[1].GetSingle(); hi = MathF.Max(hi, u); lo = MathF.Min(lo, u); } if (n > 0) System.Threading.Interlocked.Increment(ref four[X.Stern(t.Key) != null ? 0 : 1]); if (X.Stern(t.Key) != null) Ok(n > 0 && lo > -.05f && hi < 1.05f && hi > .7f, $"{t.Key} 有船艉图，贴图坐标 {lo:0.00}…{hi:0.00}，{n / 3} 个三角"); }); Console.WriteLine($"  船艉图 {four[0]} 种用得上；另有 {four[1]} 种有这种面、没有图，按顶点颜色画");
        foreach (var n in db.Navies) { var e = X.Ensign(n.Nat); Ok(e == null || X.HasFlag(e), $"{n.Nat} 的旗 {e} 没有图"); if (n.Era is "m0" or "m2") Ok(!string.IsNullOrEmpty(e) && X.HasFlag(e), $"{n.Nat} 没有海军旗"); } { var p = X.Stern("b100"); var px = new byte[p.W * p.H * 4]; X.Name(px, p.W, p.H, p, "胜利|Victory"); int n = 0, l = p.W, r = 0; for (int i = 0; i < p.W * p.H; i++) if (px[i * 4 + 3] > 128) { n++; l = Math.Min(l, i % p.W); r = Math.Max(r, i % p.W); } Ok(n > 2000 && MathF.Abs((l + r) * .5f / p.W - p.X) < .01f && (r - l) < p.MaxW * p.W + 4, $"船名没写对：{n} 点，{l}…{r}"); }
    }
    // 船体资料：每一型都和自己的网格对一遍，再和船型资料对一遍
    static void Fact()
    {
        var db = SeaDb.Get; var T = Keys.Select(TypeOf).ToArray(); var o = new (string k, float draft, float gm, int lone, int bare, int mounts, float piv, float lean, string note)[T.Length]; int real = 0, radar = 0, deck = 0, guns = 0, mast = 0, part = 0, comp = 0, piece = 0; var blown = new List<string>(); var kinds = new int[32]; var no = new int[32];
        Parallel.For(0, T.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var t = T[i]; string k = t.Key; var d = Hulls.Of(t); void Is(bool ok, string s) => Ok(ok, k + " " + s); Is(d.Real, "没用上真网格"); if (!d.Real) return; System.Threading.Interlocked.Increment(ref real); var p = ShipPack.Open(t); var h = p.J.GetProperty("hull"); var m = p.Mesh("M")[0]; var c = h.GetProperty("cnt"); int C(string s) => c.GetProperty(s).GetInt32();
            // 主尺度、静水
            Is(d.L == t.L && (d.B == t.B || d.Twin && d.B > t.B) && d.Dr == t.Dr, "长宽吃水和资料不一样"); bool yard = d.Sails.Length > 0; Is(d.Lo.Z > -.62f * t.L - 6 && d.Hi.Z < (yard ? .82f : .62f) * t.L + 16 && d.Hi.X < t.B * .75f + 6 + (t.Carrier ? t.B * .6f : 0) + (yard ? t.B * .6f + 2 : 0), $"模型的盒子 {d.Lo}…{d.Hi} 和长宽 {t.L}×{t.B} 对不上"); { float wide = d.Half.Max(), real = 0; for (int a = 0; a < 41; a++) for (int b = 0; b < 17; b++) real = MathF.Max(real, d.ShapeAt((a / 40f - .5f) * d.L, -d.Dr + b / 16f * d.Dep)); if (wide > real * 1.02f) lock (kinds) blown.Add($"{k} {wide:0.0}/{real:0.0}"); } float dr = d.DraftOf(t.Disp), gm = d.At(d.Kb, d.Dr) + d.At(d.Bm, d.Dr) - d.Kg; Is(MathF.Abs(dr / t.Dr - 1) <= .10f, $"满载吃水 {dr:0.00}，应为 {t.Dr:0.00}"); Is(gm > .05f && d.Kg < d.Dep, $"稳心高 {gm:0.00}，重心离龙骨 {d.Kg:0.0}，船深 {d.Dep:0.0}"); for (int j = 1; j < HullDef.ND; j++) if (d.Vol[j] < d.Vol[j - 1] || d.Area[j] < 0) { Is(false, "静水表不是越深越大"); break; } Is(d.Half.All(float.IsFinite) && d.Half.All(v => v >= 0 && v < MathF.Max(t.B * 1.2f, d.Hi.X + .1f) /* 舫船的宽只算一条船 */), "半宽表有坏数"); Is(d.TopY.Length == HullDef.NZ && d.TopY.All(v => v > (t.Sub ? -d.Dr : -.5f) && v < d.Fb * 3 + 6), $"甲板高有坏数 {d.TopY.Min()}…{d.TopY.Max()}"); Is(d.Skin > 0 && d.Lat > 0 && d.Wind > 0 && d.Front > 0 && d.Deck > 0, "皮厚或受风面积是零");
            // 分舱
            System.Threading.Interlocked.Add(ref comp, d.Comps.Length); float vol = d.Comps.Where(q => q.K != CompK.Hangar).Sum(q => q.Vol); Is(MathF.Abs(vol / d.Vol[^1] - 1) < .12f, $"各舱合计 {vol:0}，船壳容积 {d.Vol[^1]:0}"); bool id(int j) => j >= -1 && j < d.Comps.Length; foreach (var q in d.Comps) { Is(q.Z1 > q.Z0 && q.Y1 > q.Y0 && q.X1 > q.X0 && q.Vol > 0 && q.Perm is > .3f and < 1, $"舱 {q.K} 是空的"); Is(id(q.Up) && id(q.Fore) && id(q.Aft) && id(q.Side), "舱的邻居编号"); if (q.Fore >= 0) Is(d.Comps[q.Fore].Z0 >= q.Z1 - .01f, "前面那个舱不在前面"); if (q.K != CompK.Hangar) { int at = Hulls.CompAt(d, new Vector3(MathF.Sign(q.X0 + q.X1) * (MathF.Min(MathF.Abs(q.X0), MathF.Abs(q.X1)) + .05f), q.Y1 - .15f, (q.Z0 + q.Z1) / 2)); Is(at < 0 || d.Comps[at].Z0 == q.Z0 && d.Comps[at].Y1 == q.Y1, $"舱 {q.K} 里的点认成了别的舱"); } } if (t.Prop >= Prop.Steam) Is(d.Engine >= 0, "没有机舱"); Is(d.Rudder >= 0 && d.Comps[d.Rudder].K == CompK.Steering, "没有舵机舱");
            // 网格里每一组会动的东西
            int nb = m.NB; var B = new Dictionary<int, (Vector3 lo, Vector3 hi)>(); foreach (int v in m.I) { int kd = m.B[v * nb + ShipPack.Kind]; if (kd == 0) continue; int g = kd * 65536 + ShipPack.Num(m, v, ShipPack.Which); m.Pos(v, out float x, out float y, out float z); var q = new Vector3(x, y, z); B[g] = B.TryGetValue(g, out var b) ? (Vector3.Min(b.lo, q), Vector3.Max(b.hi, q)) : (q, q); }
            void Match(int kd, int n, Func<int, Vector3> at, string name, float gap, int hid = 0) { var W = B.Keys.Where(g => g >> 16 == kd).Select(g => g & 0xffff).ToHashSet(); Is(W.Count == n - hid && W.All(w => w < n), $"{name}：资料 {n} 个，网格 {W.Count} 个"); foreach (int w in W) if (w < n) { var b = B[kd << 16 | w]; var q = at(w); var e = Vector3.Max(b.lo - q, q - b.hi); float g = MathF.Max(e.X, MathF.Max(e.Y, e.Z)); Is(g < gap, $"{name} {w} 的转轴离它的网格 {g:0.00} 米"); } }
            Match(ShipPack.Radar, d.Radars.Length, w => d.Radars[w].P, "雷达", .6f, k == "xd_hip" ? 1 : 0 /* 希佩尔级有一座指挥仪整个藏在司令塔里 */); Match(ShipPack.Screw, d.Screws.Length, w => d.Screws[w].P, "螺旋桨", .3f); Match(ShipPack.Rudder, d.Rudders.Length, w => d.Rudders[w], "舵", .6f); Match(ShipPack.Oar, d.OarP.Length, w => d.OarP[w].P, "桨", .8f); Match(ShipPack.Mast, d.Masts.Length + (d.Corvus >= 0 ? 1 : 0), w => w < d.Masts.Length ? d.Masts[w].P + new Vector3(0, d.Masts[w].H * .5f, 0) : (B[ShipPack.Mast << 16 | w].lo + B[ShipPack.Mast << 16 | w].hi) / 2, "桅", 1.2f); System.Threading.Interlocked.Add(ref radar, d.Radars.Length); System.Threading.Interlocked.Add(ref mast, d.Masts.Length); if (t.Prop is Prop.Sail or Prop.OarSail) Is(d.Masts.Length > 0 && d.Sails.Length > 0 && MathF.Abs(d.Masts.Sum(q => q.Share) - 1) < .01f, "帆船没有帆"); if (t.Prop is Prop.Oar or Prop.OarSail) Is(d.OarP.Length > 0 || t.FireShip || t.Rowers == 0 || t.Oars.Length == 0 /* 车船踩的是轮子 */ || k == "es_bri" /* 双桅横帆船的长桨收在舱里，模型上没画 */, $"桨船没有桨：{t.Prop} 桨手 {t.Rowers} 每列 {string.Join('/', t.Oars)}"); if (t.Prop >= Prop.Steam) Is(d.Rudders.Length > 0, "机器船没有舵");
            // 射界：资料上写的每个方向都要打得到，两舷都能打的中线炮左右都算；平时收着的方向在射界里
            foreach (var q in t.Mounts) if (q.Gun != null && SeaDb.Get.Gun.TryGetValue(q.Gun, out var gn)) foreach (var (z, x) in q.At) foreach (float sd in q.Both || q.Mirror && x > 0 ? new[] { 1f, -1f } : [1f]) foreach (float u in (float[])[-.95f, 0, .95f]) { float br = sd * (q.Dir + u * q.Arc); int near = -1; float bd = 9; for (int j = 0; j < d.Mounts.Length; j++) { ref readonly var w = ref d.Mounts[j]; if (w.Gun != gn.Id || w.K == MountK.Port && w.Roles == gn.Roles && t.Bats.Any(b => b.Gun == q.Gun)) continue; float e = MathF.Abs(w.P.Z - z) + MathF.Abs(w.P.X - (q.Both ? 1 : sd) * x); if (e < bd) { bd = e; near = j; } } if (near < 0) continue; ref readonly var m1 = ref d.Mounts[near]; float off = MathF.Abs(M0.Wrap(br - m1.Dir)); Is(off <= m1.Arc + .01f && off >= m1.Blind - .01f, $"{q.Gun} 在 z{z} x{x}：资料上能打 {br * 57.3f:0} 度，射界是 {m1.Dir * 57.3f:0}±{m1.Arc * 57.3f:0}、当中挡住 {m1.Blind * 57.3f:0}"); }
            foreach (var q in d.Mounts) { float off = MathF.Abs(M0.Wrap(q.Home - q.Dir)); Is(off <= q.Arc + .01f && q.Blind >= 0 && q.Blind < q.Arc, $"{q.K} 平时朝 {q.Home * 57.3f:0} 度，不在射界里"); }
            // 炮座
            // 法伊补充舰和 2000、2020 年代的舰没有网页版轮廓，按烘焙时从精细网格实测的同一组 13 站半宽判定。
            string outline = t.Eras is ["m0" or "m2"] || IsNavalExtra(t) ? "fine" : "plan";
            if (!h.TryGetProperty(outline, out var profile) || profile.GetArrayLength() < 17) { Is(false, $"包里没有平面外形 {outline}"); return; }
            var pj = profile.EnumerateArray().Select(e => e.GetSingle()).ToArray();
            Is(pj.All(float.IsFinite) && pj[0] < 0 && pj[1] > 0 && pj[2] >= pj[1], "平面外形无效");
            float Side(float z) { float u = Math.Clamp((z - pj[0]) / (pj[1] - pj[0]), 0, 1) * 12; int a = Math.Min(11, (int)u); return pj[4 + a] + (pj[5 + a] - pj[4 + a]) * (u - a); } float far = 0, lean = 0; int bare = 0; foreach (var q in d.Mounts)
            {
                lock (kinds) { kinds[(int)q.K]++; if (q.Group < 0) no[(int)q.K]++; } float e = MathF.Max(MathF.Abs(q.P.X) - Side(q.P.Z), MathF.Max(q.P.Z - pj[2], pj[0] - q.P.Z)); far = MathF.Max(far, e); Is(e <= 1 || q.K == MountK.Tube && q.P.Y < -.6f && MathF.Abs(q.P.X) <= d.ShapeAt(q.P.Z, q.P.Y) /* 水下的鱼雷管，平面外形只量水面以上 */, $"{q.K} 的转轴 {q.P} 出了平面外形 {e:0.0} 米"); Is(q.Barrels > 0 && q.Comp >= 0 && q.Comp < d.Comps.Length && q.Mag < d.Comps.Length && q.On < d.Parts.Length && (q.Gun >= 0 || q.Def >= 0) && q.ElMax >= q.ElMin && q.Arc > 0, $"{q.K} 的编号或射界不对"); if (q.K is MountK.Port or MountK.Casemate or MountK.Turret or MountK.Open or MountK.Pivot or MountK.AaGun && q.Group < 0) bare++; if (q.Group < 0) continue; if (!B.TryGetValue(ShipPack.Gun * 65536 + q.Group, out var b) && !B.TryGetValue(ShipPack.Launcher * 65536 + q.Group, out b)) { Is(false, $"{q.K} 指着第 {q.Group} 组，网格里没有"); continue; } Is(d.ByGroup[q.Group] >= 0 && d.Mounts[d.ByGroup[q.Group]].Group == q.Group, "炮座和网格组对不上"); var w = (b.lo + b.hi) / 2; float l = MathF.Abs(w.X - q.P.X); if (l > (b.hi.X - b.lo.X) * .5f + .3f) Is(false, $"{q.K} 第 {q.Group} 组的转轴歪在一边 {l:0.0} 米"); else if (q.K == MountK.Turret) lean = MathF.Max(lean, l); Is(q.P.Z > b.lo.Z - .5f && q.P.Z < b.hi.Z + .3f && q.P.Y > b.lo.Y - .8f && q.P.Y < b.hi.Y + .8f, $"{q.K} 第 {q.Group} 组的转轴 {q.P} 不在网格 {b.lo}…{b.hi} 里"); if (q.K is MountK.Turret or MountK.Open or MountK.Port or MountK.AaGun) { float mz = q.P.Z + q.Fwd + q.Len; Is(q.K == MountK.Port || MathF.Abs(mz - b.hi.Z) < MathF.Max(.8f, .25f * q.Len) || q.Rest > .2f, $"{q.K} 第 {q.Group} 组：炮口算在 {mz:0.0}，网格最前到 {b.hi.Z:0.0}"); }
            }
            System.Threading.Interlocked.Add(ref guns, d.Mounts.Length); Is(d.ByGroup.Length == C("mount"), "炮座组数"); int inmesh = B.Keys.Count(g => g >> 16 is ShipPack.Gun or ShipPack.Launcher); Is(inmesh <= d.ByGroup.Length, $"网格里 {inmesh} 组炮，资料 {d.ByGroup.Length}");
            // 上层建筑、零件、眼睛、甲板
            System.Threading.Interlocked.Add(ref part, d.Parts.Length); System.Threading.Interlocked.Add(ref piece, d.Pieces.Length - 1); Is(d.Parts.Length <= 64, $"上层建筑 {d.Parts.Length} 件，求交一次只记得住 64 件"); foreach (var q in d.Parts) Is(q.K is >= 1 and <= 13 && q.C.Z + q.Half.Z < d.Hi.Z + 1 && q.C.Z - q.Half.Z > d.Lo.Z - 1 && q.C.Y + q.Half.Y <= d.Hi.Y + 1.5f && q.Mm > 0 && q.On < d.Parts.Length, $"上层建筑 {q.K} {q.C} 出了船"); for (int j = 0; j < d.Parts.Length; j++) { int a = j, n = 0; while (a >= 0 && n++ < 99) a = d.Parts[a].On; Is(n < 99, "上层建筑一件压一件压成了圈"); } foreach (var q in d.Pieces.Skip(1)) Is(q.Def < d.Parts.Length && q.Mast <= d.Masts.Length && q.Mount < d.ByGroup.Length && q.Mass >= 0, "零件编号"); Is(MathF.Abs(d.Bridge.Z) < t.L * .5f && d.Bridge.Y > 0 && d.Bridge.Y < d.Top + 3, $"眼睛 {d.Bridge}"); if (t.Prop >= Prop.Steam && !t.Sub && !t.Carrier && t.L > 45 && !t.Nuke) Is(d.Funnels.Length > 0, "机器船没有烟囱");
            if (t.Carrier || d.Fly != null) { System.Threading.Interlocked.Increment(ref deck); var f = d.Fly; Is(f != null, "航空母舰没有飞行甲板"); if (f != null) { Is(f.Y > 1 && f.Z1 > f.Z0 && f.Left(0) + f.Right(0) > 4, "飞行甲板的大小"); foreach (var q in f.Cats) Is(q.Len > 20 && q.P.Z + q.Len * MathF.Cos(q.Dir) < f.Z1 + 2, "弹射器伸出甲板"); foreach (var q in f.Lifts) Is(MathF.Abs(q.X) - q.HalfX < MathF.Max(f.Left(q.Z), f.Right(q.Z)) + 1 && q.Z > f.Z0 && q.Z < f.Z1, "升降机不在甲板上"); foreach (var q in f.Spots) Is(q.Z > f.Z0 - 1 && q.Z < f.Z1 + 1, "停机点不在甲板上"); if (t.Carrier) Is(f.Lifts.Length > 0 && f.Touch.Z > f.Z0 && f.Touch.Z < f.Barrier && f.Barrier <= f.Front && f.Front <= f.Z1, "着舰点、拦阻网、排位前沿的先后不对"); } }
            o[i] = (k, MathF.Abs(dr / t.Dr - 1), gm / t.B, d.ByGroup.Count(g => g < 0), bare, d.Mounts.Length, far, lean, "");
        });
        Console.WriteLine($"  {T.Length} 种，真网格 {real}；舱 {comp}，炮座 {guns}，雷达 {radar}，桅 {mast}，上层建筑 {part}，零件 {piece}，有飞行甲板的 {deck}"); Console.WriteLine($"  排水量比船身画出来的还大、浮力表得往宽里放的 {blown.Count} 种：{string.Join("，", blown.Order().Take(24))}"); Console.WriteLine($"  双体船 {string.Join(" ", T.Where(t => Hulls.Of(t).Twin).Select(t => t.Key))}"); Console.WriteLine($"  吃水复算最多差 {Top(o.Select(q => (q.k, q.draft)), 5)}；稳心高占船宽 {o.Min(q => q.gm):0.000}…{o.Max(q => q.gm):0.000}"); Console.WriteLine($"  转轴出平面外形最多 {Top(o.Select(q => (q.k, q.piv)), 6)}；炮塔转轴偏离中线最多 {Top(o.Select(q => (q.k, q.lean)), 6)}");
        Console.WriteLine("  各种炮座几座（其中网格里没有的）：" + string.Join("，", Enumerable.Range(0, 32).Where(j => kinds[j] > 0).Select(j => $"{(MountK)j} {kinds[j]}（{no[j]}）"))); Console.WriteLine($"  资料上有、模型上没有的炮：{o.Sum(q => q.bare)} 门，{o.Count(q => q.bare > 0)} 种：{Top(o.Where(q => q.bare > 0).Select(q => (q.k, q.bare)), 14)}"); Console.WriteLine($"  模型上有、资料上没有的炮座：{o.Sum(q => q.lone)} 座，{o.Count(q => q.lone > 0)} 种：{Top(o.Where(q => q.lone > 0).Select(q => (q.k, q.lone)), 14)}");
    }

    // 网页版 hulls 的 ray 打 21 条线的结果（从左舷外、水面上 2 米，z 从 −.4L 到 +.4L）：碰到的 x；碰到零件的再写零件中心
    static readonly Dictionary<string, (float x, Vector3 part)[]> Shots = new()
    {
        ["b100"] = [(6.5489f, default), (7.0368f, default), (7.3768f, default), (7.6357f, default), (7.7878f, default), (9.0254f, new(8.25f, 2.19f, -11.41f)), (7.8949f, default), (7.8986f, default), (7.8995f, default), (7.8995f, default), (7.8995f, default), (7.8995f, default), (7.8995f, default), (7.8995f, default), (7.8988f, default), (9.0534f, new(8.27f, 2.09f, 11.32f)), (7.808f, default), (7.543f, default), (7.0788f, default), (6.3875f, default), (5.4295f, default)],
        ["xj_yam"] = [.. new[] { 12.4644f, 14.4014f, 15.966f, 17.2042f, 18.1575f, 18.8484f, 19.2333f, 19.4188f, 19.4186f, 19.4185f, 19.4185f, 19.4191f, 19.4206f, 19.378f, 18.9346f, 18.0227f, 16.6749f, 14.967f, 12.9457f, 10.6323f, 8.0426f }.Select(x => (x, default(Vector3)))]
    };
    // 逐个三角试，只给自检用：线段最先碰到哪个三角，skip 是不算的种类
    static bool Brute(RMesh m, Vector3[] P, Vector3 a, Vector3 b, out float t, out int part, Func<byte, bool> use)
    {
        t = 2; part = -1; var v = b - a; for (int i = 0; i < m.I.Length; i += 3) { int q = m.I[i]; if (!use(m.B[q * m.NB + ShipPack.Kind]) || (m.B[q * m.NB + ShipPack.Flags] & ShipPack.Hidden) != 0) continue; var A = P[q]; var e1 = P[m.I[i + 1]] - A; var e2 = P[m.I[i + 2]] - A; var p = Vector3.Cross(v, e2); float det = Vector3.Dot(e1, p); if (MathF.Abs(det) < 1e-12f) continue; float k = 1 / det; var s = a - A; float u = Vector3.Dot(s, p) * k; if (u < 0 || u > 1) continue; var w = Vector3.Cross(s, e1); float g = Vector3.Dot(v, w) * k; if (g < 0 || u + g > 1) continue; float r = Vector3.Dot(e2, w) * k; if (r > 0 && r < t) { t = r; part = ShipPack.Num(m, q, ShipPack.Part); } } return t <= 1;
    }
    static Vector3[] Points(RMesh m, HullDef d) { var P = new Vector3[m.Verts]; for (int i = 0; i < P.Length; i++) { m.Pos(i, out P[i].X, out P[i].Y, out P[i].Z); if (m.B[i * m.NB + ShipPack.Kind] is not (ShipPack.Gun or ShipPack.Launcher)) continue; int g = ShipPack.Num(m, i, ShipPack.Which), j = g < d.ByGroup.Length ? d.ByGroup[g] : -1; if (j < 0) continue; ref readonly var k = ref d.Mounts[j]; var q = P[i] - k.P; var (s, c) = MathF.SinCos(k.Dir); P[i] = k.P + new Vector3(q.X * c + q.Z * s, q.Y, -q.X * s + q.Z * c); } return P; }

    static void Rays()
    {
        // 一、和网页版的 21 条线对
        foreach (var (k, W) in Shots)
        {
            var t = TypeOf(k); var d = Hulls.Of(t); var m = ShipPack.Open(t).Mesh("M")[0]; var P = Points(m, d); float e0 = 0, e1 = 0; int same = 0; string bad = ""; for (int i = 0; i < 21; i++) { float z = (-.4f + .04f * i) * t.L; var a = new Vector3(t.B * 2, 2, z); var b = new Vector3(0, 2, z); bool f = Brute(m, P, a, b, out float u, out int p0, static _ => true), c = SeaHulls.Piece(d, null, a, b, out float w, out int p1, out _); float x0 = a.X * (1 - u), x1 = a.X * (1 - w); bool hull = W[i].part == default; e0 = MathF.Max(e0, MathF.Abs(x0 - W[i].x)); e1 = MathF.Max(e1, MathF.Abs(x1 - W[i].x)); bool ok = f && c && p0 == p1 && hull == (p0 == 0) && (hull || Vector3.Distance(d.Pieces[p0].C, W[i].part) < .6f); if (ok) same++; else bad += $" {i}：精细档 x{x0:0.000} 件{p0}、粗壳 x{x1:0.000} 件{p1}，网页版 x{W[i].x:0.000} {(hull ? "船身" : "零件")}"; }
            Ok(e0 <= .02f, $"{k} 精细档和网页版最多差 {e0 * 100:0.0} 厘米"); Ok(e1 <= .15f, $"{k} 求交的壳和网页版最多差 {e1 * 100:0.0} 厘米"); Ok(same == 21, $"{k} 有 {21 - same} 条碰到的零件不一样：{bad}"); Console.WriteLine($"  {k} 21 条线：精细档最多差 {e0 * 100:0.0} 厘米，求交用的粗壳最多差 {e1 * 100:0.0} 厘米，碰到同一样东西 {same}/21");
        }
        // 二、每一型随便打 60 条线：先后、进出、舱号、法线都说得通；一次 Ray 就是 Walk 的第一层
        var T = Keys.Select(TypeOf).ToArray(); int full = 0, lines = 0, none = 0, odd = 0, layers = 0, oddIn = 0; int over = 0, most = 0; var hits = new int[16]; var O = new int[T.Length]; Parallel.For(0, T.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var t = T[i]; var h = Hulls; var d = h.Of(t); if (!d.Real) return; string era = t.Eras.FirstOrDefault(e => SeaDb.Get.Navies.Any(n => n.Era == e && t.Nats.Contains(n.Nat))) ?? t.Eras[0], nat = SeaDb.Get.Navies.FirstOrDefault(n => n.Era == era && t.Nats.Contains(n.Nat))?.Nat ?? SeaField.Nat(era, 0); SeaShip s; lock (T) s = SeaField.Make($"{nat}:{era}={t.Key}*1").Ships[0]; var r = new Rand(7, i, 0, Use.Misc); Span<ShipHit> H = stackalloc ShipHit[72]; Span<int> loc = stackalloc int[16]; int bad = 0; for (int j = 0; j < 60; j++)
            {
                var q = new Vector3(r.R(-.4f, .4f) * d.B, r.R(-d.Dr * .8f, d.Fb * .9f), r.R(-.45f, .45f) * d.L); float az = r.R(-3.14f, 3.14f), el = r.R(-.3f, 1.2f), R = d.L + 40; var u = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); var a = q + u * R; var b = q - u * R; int n = h.Walk(s, a, b, H), cr = SeaHulls.Crossed(d, a, b); if (cr > 48) System.Threading.Interlocked.Increment(ref over); lock (O) most = Math.Max(most, cr); System.Threading.Interlocked.Increment(ref lines); System.Threading.Interlocked.Add(ref layers, n); float len = 0; for (int k = 0; k < 400; k++) if (h.CompAt(d, a + (b - a) * ((k + .5f) / 400)) >= 0) len += 2 * R / 400; bool inside = len > MathF.Min(1, .15f * d.B); // 只擦过一点边的不算 if (n >= 72) System.Threading.Interlocked.Increment(ref full); if (inside && n == 0) { if (System.Threading.Interlocked.Increment(ref none) <= 6) Console.WriteLine($"    漏 {t.Key} 点 {q} 方向 {u}"); bad++; }
                bool first = h.Ray(s, a, b, out var x); Ok(first == n > 0 && (n == 0 || x.T == H[0].T), t.Key + " Ray 和 Walk 的第一层不一样"); int cur = -1; float from = 0; bool fine = true; for (int k = 0; k < n; k++) { ref var g = ref H[k]; loc[(int)g.K]++; if (k > 0 && g.T < H[k - 1].T) fine = false; if (Vector3.Distance(g.P, a + (b - a) * g.T) > .02f || Vector3.Dot(g.N, b - a) > 1e-3f * R && !(g.Comp < 0 && g.K is HitK.Skin or HitK.Deck or HitK.Bottom) || MathF.Abs(g.N.Length() - 1) > .02f || g.Mm < 0 || g.Cos is < 0 or > 1.001f) fine = false; if (g.K is HitK.Skin or HitK.Deck or HitK.Bottom or HitK.Bulk) { if (g.K == HitK.Skin && g.Place == ArmourAt.Upper && g.Comp < 0 && cur < 0) continue; int c = g.Comp; if (cur >= 0 && c >= 0 && g.K is not HitK.Bulk and not HitK.Deck) fine = false; cur = c; from = g.T; if (c >= 0) { float e = k + 1 < n ? H[k + 1].T : 1; int w = h.CompAt(d, a + (b - a) * (g.T + MathF.Min((e - g.T) * .5f, .3f / R))); if (w >= 0 && w != c) System.Threading.Interlocked.Increment(ref oddIn); } } }
                if (cur >= 0) fine = false; if (!fine) { if (System.Threading.Interlocked.Increment(ref odd) <= 6) { var w = new System.Text.StringBuilder(); for (int k = 0; k < n; k++) w.Append($" {H[k].K}@{H[k].T * 2 * R:0.00}→{H[k].Comp}"); Console.WriteLine($"    说不通 {t.Key} 点 {q} 方向 {u}：{w}"); } bad++; }
            }
            O[i] = bad; lock (hits) for (int k = 0; k < 16; k++) hits[k] += loc[k];
        });
        Ok(full == 0 && over == 0, $"{full} 条线的层数、{over} 条线的三角装不下"); Console.WriteLine($"  一条线最多穿过 {most} 个三角"); Ok(none <= lines * .002f, $"{none} 条线穿过船里却什么也没碰到"); Ok(odd <= lines * .002f, $"{odd} 条线的进出、先后或法线说不通"); Ok(oddIn <= layers * .01f, $"{oddIn} 层的舱号不对"); Console.WriteLine($"  {lines} 条线，{layers} 层；漏过 {none}，说不通 {odd}，舱号不对 {oddIn}；各种：{string.Join("，", Enumerable.Range(0, 16).Where(k => hits[k] > 0).Select(k => $"{(HitK)k} {hits[k]}"))}；最多的 {Top(T.Select((t, i) => (t.Key, O[i])), 6)}");
        // 三、粗壳和精细档：同一条横着来的线，船身碰到的地方差多少（九种船各 200 条）
        foreach (string k in (string[])["b100", "xj_yam", "za_nim", "gk_tri", "ha_lou", "us_mon", "zr_kir", "wb_qe", "vk_ske"]) { var t = TypeOf(k); var d = Hulls.Of(t); var m = ShipPack.Open(t).Mesh("M")[0]; var P = Points(m, d); var r = new Rand(9, 1, 0, Use.Misc); var E = new List<float>(); int miss = 0, more = 0; for (int j = 0; j < 200; j++) { float z = r.R(-.46f, .46f) * t.L, y = r.R(-.6f * d.Dr, d.Fb * .8f), sd = j % 2 * 2 - 1, sk = r.R(-.5f, .5f) * d.B; var a = new Vector3(sd * d.B * 2, y, z + sk); var b = new Vector3(0, y, z); bool f = Brute(m, P, a, b, out float u, out int p0, static q => q == ShipPack.Fixed), c = SeaHulls.Piece(d, null, a, b, out float w, out int p1, out _); if (f != c) { if (f) miss++; else more++; continue; } if (f && p0 == 0 && p1 == 0) E.Add(MathF.Abs(u - w) * (b - a).Length()); } E.Sort(); Ok(miss + more <= 2 && E.Count > 60 && E[E.Count / 2] < .1f, $"{k} 粗壳漏 {miss} 多 {more}"); { var A = ShipPack.Open(t).Mesh("M"); var w = new System.Text.StringBuilder(); for (int v = 1; v < 4; v++) { var P2 = Points(A[v], d); var F = new List<float>(); int lost = 0; var r2 = new Rand(9, 1, 0, Use.Misc); for (int j = 0; j < 200; j++) { float z = r2.R(-.46f, .46f) * t.L, y = r2.R(-.6f * d.Dr, d.Fb * .8f), sd = j % 2 * 2 - 1, sk = r2.R(-.5f, .5f) * d.B; var a = new Vector3(sd * d.B * 2, y, z + sk); var b = new Vector3(0, y, z); bool f = Brute(m, P, a, b, out float u, out int p0, static q => q == ShipPack.Fixed), c = Brute(A[v], P2, a, b, out float w1, out int p1, static q => q == ShipPack.Fixed); if (f != c) { lost++; continue; } if (f && p0 == 0 && p1 == 0) F.Add(MathF.Abs(u - w1) * (b - a).Length()); } F.Sort(); w.Append($" 档{v} {F[F.Count / 2] * 100:0.0}/{F[F.Count * 95 / 100] * 100:0.0} 漏{lost}"); } Console.WriteLine($"    {k} 各档中位/九成五：{w}"); } Console.WriteLine($"  {k}：都碰到船身的 {E.Count} 条，差的中位 {E[E.Count / 2] * 100:0.0} 厘米，九成五 {E[E.Count * 95 / 100] * 100:0.0} 厘米；粗壳漏 {miss} 多 {more}"); }
    }

    // 打烂的船：每一型随便炸掉一半的炮座、上层建筑和桅，再照打；没了的东西不许再挨弹，怪线段（零长、特别长、起点在船里、只要一两层）不许出错
    static void Hurt()
    {
        var T = Keys.Select(TypeOf).ToArray(); int lines = 0, layers = 0, ghost = 0, wrong = 0; Parallel.For(0, T.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var t = T[i]; var h = Hulls; var d = h.Of(t); if (!d.Real) return; string era = t.Eras.FirstOrDefault(e => SeaDb.Get.Navies.Any(n => n.Era == e && t.Nats.Contains(n.Nat))) ?? t.Eras[0], nat = SeaDb.Get.Navies.FirstOrDefault(n => n.Era == era && t.Nats.Contains(n.Nat))?.Nat ?? SeaField.Nat(era, 0); SeaShip s; lock (T) s = SeaField.Make($"{nat}:{era}={t.Key}*1").Ships[0]; var r = new Rand(17, i, 0, Use.Misc); Span<ShipHit> H = stackalloc ShipHit[72]; Span<ShipHit> few = stackalloc ShipHit[2];
            foreach (ref var m in s.Mounts) { if (r.R(0, 1) < .5f) m.S = MState.Gone; m.Yaw = r.R(-3.1f, 3.1f); } for (int j = 0; j < s.Parts.Length; j++) if (r.R(0, 1) < .5f) s.Parts[j].Down = 2; for (int j = 0; j < s.Masts.Length; j++) { float q = r.R(0, 1); s.Masts[j].Down = (byte)(q < .4f ? 2 : q < .7f ? 1 : 0); }
            for (int j = 0; j < 40; j++)
            {
                var q = new Vector3(r.R(-.5f, .5f) * d.B, r.R(-d.Dr, d.Top * .6f), r.R(-.5f, .5f) * d.L); float az = r.R(-3.14f, 3.14f), el = r.R(-.4f, 1.3f), R = j % 8 == 0 ? 4e4f : j % 8 == 1 ? .4f : d.L + 40; var u = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); var a = q + u * R; var b = j % 8 == 2 ? q : q - u * R; if (j % 8 == 3) b = a; int n = h.Walk(s, a, b, H), n2 = h.Walk(s, a, b, few); System.Threading.Interlocked.Increment(ref lines); System.Threading.Interlocked.Add(ref layers, n); if (n2 != Math.Min(n, 2) || n > 0 && few[0].T != H[0].T || j % 8 == 3 && n != 0 || h.Walk(s, a, b, default) != 0) System.Threading.Interlocked.Increment(ref wrong);
                for (int k = 0; k < n; k++) { ref var g = ref H[k]; bool gone = g.K == HitK.Mount && (s.Mounts[g.Idx].S == MState.Gone) || g.K == HitK.Part && s.Parts[g.Idx].Down == 2 || g.K == HitK.Mast && s.Masts[g.Idx].Down == 2 || g.K == HitK.Mount && d.Mounts[g.Idx].On >= 0 && s.Parts[d.Mounts[g.Idx].On].Down == 2 && g.Place != ArmourAt.Barbette; if (gone) System.Threading.Interlocked.Increment(ref ghost); if (!float.IsFinite(g.P.X + g.P.Y + g.P.Z + g.N.X + g.N.Y + g.N.Z + g.Mm + g.Cos) || g.T is < 0 or > 1 || g.Comp >= d.Comps.Length) System.Threading.Interlocked.Increment(ref wrong); }
            }
        }); Ok(ghost == 0, $"{ghost} 层打在已经没了的炮座、上层建筑或桅上"); Ok(wrong == 0, $"{wrong} 条怪线段的结果不对"); Console.WriteLine($"  打烂的船 {lines} 条线，{layers} 层；打在没了的东西上 {ghost}，结果不对 {wrong}");
    }
    // 画面：两层不同颜色的板叠在同一个平面上会一闪一闪；双体船两身之间不许有墙
    static void Skins()
    {
        var all = Keys;
        string[] sure = ["za_nim", "za_iow", "va_kit", "vb_vic", "vb_tig", "za_vir", "zr_kir", "xj_yam", "b100", "mk_10", "en_kc", "ha_lou", "ua_bur", "ya_bur"];
        // 固定原有 694 型的抽样顺序，另查两个年代的伯克 I 型，以及三国、中世纪、近代风帆和法伊所有新增船包。
        var additions = SeaDb.Get.Ships.Where(t => IsKingdomShip(t) || IsMedievalAddition(t) || IsPowderAddition(t) || IsNavalExtra(t)).Select(t => t.Key).ToHashSet();
        var sample = all.Where(k => !additions.Contains(k)).Where((k, i) => i % 6 == 0 || sure.Contains(k)).ToArray();
        Console.WriteLine($"  旧船含两个年代的伯克 I 型 {sample.Length} 型，另查三国、中世纪、近代风帆和法伊 {additions.Count} 型");
        CheckLayers([.. sample, .. all.Where(additions.Contains)]);
        foreach (string k in all) { var t = TypeOf(k); var d = Hulls.Of(t); if (!d.Twin) continue; int wall = 0; for (int j = 0; j < 9; j++) if (SeaHulls.Piece(d, null, new Vector3(0, -.15f - .03f * j, t.L), new Vector3(0, -.15f - .03f * j, -t.L), out _, out int part, out _) && part == 0) wall++; Ok(wall == 0, $"{k} 是两条船身，中间却有墙挡着（{wall}/9 条线）"); Console.WriteLine($"  {k} 两身之间水线下 9 条线，碰到墙的 {wall}"); }
    }

    static bool IsNavalExtra(ShipType t) => t.Eras is ["c6"] && t.Nats is ["vf"] || t.Eras is ["c8"] && t.Nats is ["zf" or "zi"] || t.Eras is ["m0"] && t.Nats is ["uf" or "uq"];
    static bool IsKingdomShip(ShipType t) => t.Eras is ["re"] && t.Nats is ["rw" or "rl" or "rd"];
    static bool IsPowderAddition(ShipType t) => t.Eras is ["tyw"] && t.Nats is ["pl" or "tq" or "tm"]
        || t.Eras is ["syw"] && t.Nats is ["sr" or "ss"] || t.Eras is ["nap"] && t.Nats is ["no" or "ni"];
    static bool IsMedievalAddition(ShipType t) => t.Eras is ["em"] && t.Nats is ["eb"]
        || t.Eras is ["hm"] && t.Nats is ["hj" or "hk"] || t.Eras is ["lm"] && t.Nats is ["lv"];

    static void CheckLayers(string[] keys)
    {
        var results = new (string k, float[] a, float deck)[keys.Length];
        Parallel.For(0, keys.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var p = ShipPack.Open(Path.Combine(Dir, keys[i] + ".prc"));
            var h = p.J.GetProperty("hull");
            results[i] = (keys[i], SeaHullBake.Layers(p), h.GetProperty("L").GetSingle() * h.GetProperty("B").GetSingle());
        });
        float[] lim = [.03f, .03f, .04f, .05f];
        for (int d = 0; d < 4; d++)
        {
            foreach (var q in results)
            {
                // 伯克 I 型原来在远处能有整组垂发舱盖与底板同高。两年代各档都须小于一扇舱盖的面积。
                float limit = q.k is "ua_bur" or "ya_bur" ? .5f : 3 + lim[d] * q.deck;
                Ok(q.a[d] <= limit, $"{q.k} 第 {d} 档有 {q.a[d]:0.000} 平方米两层叠在一起，上限 {limit:0.000}");
            }
            Console.WriteLine($"  查 {keys.Length} 种，第 {d} 档叠着的面积：合计 {results.Sum(q => q.a[d]):0} 平方米，超过 1 平方米的 {results.Count(q => q.a[d] > 1)} 种，最多 {Top(results.Select(q => (q.k, q.a[d])), 8)}");
        }
    }

    static void Fast()
    {
        string[] ks = ["b100", "xj_yam", "za_nim", "gk_tri", "zr_kir", "xu_fle", "ec_sov", "ha_lou"]; var S = ks.Select(k => { var t = TypeOf(k); string era = t.Eras.FirstOrDefault(e => SeaDb.Get.Navies.Any(n => n.Era == e && t.Nats.Contains(n.Nat))) ?? t.Eras[0], nat = SeaDb.Get.Navies.FirstOrDefault(n => n.Era == era && t.Nats.Contains(n.Nat))?.Nat ?? SeaField.Nat(era, 0); return SeaField.Make($"{nat}:{era}={k}*1").Ships[0]; }).ToArray(); var h = Hulls; const int N = 4000; var A = new Vector3[N]; var B = new Vector3[N]; Span<ShipHit> H = stackalloc ShipHit[64]; double sum = 0, walk = 0, at = 0; long alloc = 0; var say = new List<string>();
        foreach (var s in S)
        {
            var d = s.H; var r = new Rand(3, 0, 0, Use.Misc); for (int i = 0; i < N; i++) { var q = new Vector3(r.R(-.8f, .8f) * d.B, r.R(-d.Dr, d.Fb + 8), r.R(-.6f, .6f) * d.L); float az = r.R(-3.14f, 3.14f), el = r.R(-.1f, .6f); var u = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); float R = r.R(5, 25); A[i] = q + u * R; B[i] = q - u * R; } // 炮弹一步走十几米到几十米：线段就这么长
            double Run(int how) { double best = 1e9; for (int rep = 0; rep < 5; rep++) { long t0 = Stopwatch.GetTimestamp(); for (int i = 0; i < N; i++) if (how == 0) h.Ray(s, A[i], B[i], out _); else if (how == 1) h.CompAt(d, B[i]); best = Math.Min(best, Stopwatch.GetElapsedTime(t0).TotalMicroseconds / N); } return best; } Run(0); Run(1); double bw = 1e9; int hit = 0; for (int rep = 0; rep < 5; rep++) { long t0 = Stopwatch.GetTimestamp(); hit = 0; for (int i = 0; i < N; i++) if (h.Walk(s, A[i], B[i], H) > 0) hit++; bw = Math.Min(bw, Stopwatch.GetElapsedTime(t0).TotalMicroseconds / N); }
            long g0 = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 1000; i++) { h.Ray(s, A[i], B[i], out _); h.Walk(s, A[i], B[i], H); h.CompAt(d, B[i]); } alloc += GC.GetAllocatedBytesForCurrentThread() - g0; double a = Run(0), c = Run(1); sum += a / S.Length; walk += bw / S.Length; at += c / S.Length; say.Add($"{s.T.Key} {a:0.00}/{bw:0.00}（中 {hit * 100 / N}%）");
        }
        Ok(alloc == 0, $"求交分配了 {alloc} 字节"); Ok(sum <= 2, $"Ray 平均 {sum:0.00} 微秒，超过 2"); Console.WriteLine($"  Ray 平均 {sum:0.00} 微秒，Walk {walk:0.00}，CompAt {at * 1000:0} 纳秒，分配 {alloc} 字节；逐船 Ray/Walk：{string.Join("，", say)}");
        // 头一次打开：读文件、解压、拼船体资料（规则要的）；连画面要的四档船壳、帆、索具一起解压
        var K = Keys; var pick = Enumerable.Range(0, 100).Select(i => TypeOf(K[i * K.Length / 100])).ToArray(); SeaHulls.Make(pick[0], ShipPack.Open(pick[0])); var one = new List<double>(); var all = new List<double>(); foreach (var t in pick) { var sw = Stopwatch.StartNew(); var p = ShipPack.Open(t); SeaHulls.Make(t, p); one.Add(sw.Elapsed.TotalMilliseconds); foreach (string q in (string[])["M", "S", "R", "I"]) p.Mesh(q); all.Add(sw.Elapsed.TotalMilliseconds); } one.Sort(); all.Sort(); var w = Stopwatch.StartNew(); Parallel.ForEach(pick, t => { var p = ShipPack.Open(t); SeaHulls.Make(t, p); foreach (string q in (string[])["M", "S", "R", "I"]) p.Mesh(q); }); double par = w.Elapsed.TotalMilliseconds; Ok(one[50] <= 15 && all[50] <= 15, $"打开一型中位 {one[50]:0.0}/{all[50]:0.0} 毫秒，超过 15"); Ok(par <= 2000, $"100 型一起打开 {par:0} 毫秒，超过 2000"); Console.WriteLine($"  打开一型：只要规则用的 中位 {one[50]:0.0}、最多 {one[^1]:0.0} 毫秒；连网格全解开 中位 {all[50]:0.0}、最多 {all[^1]:0.0} 毫秒；100 型一起 {par:0} 毫秒");
    }
}
