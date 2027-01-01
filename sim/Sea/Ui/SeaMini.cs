using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim.Sea;

// 海图底图（小地图、配置页预览、选图卡片都用它）和图上的尺寸
public static class SeaMini
{
    public static float Span(float r) => r * 1.66f;                                                // 小地图从上到下盖住多少米
    public static float Grid(float r) => r > 14000 ? 5000 : r > 6000 ? 2000 : 1000;               // 一格多少米
    public static float Mark(float len) => len < 20 ? 3.4f : len < 40 ? 5 : len < 90 ? 7 : 9;      // 船在小地图上画多长（像素）
    // 把盖住 (cx,cz) 周围 w×h 米的一块画成 pw×ph 的 RGBA。陆地按坡度明暗，水按深浅
    public static byte[] Chart(SeaMap m, int pw, int ph, float cx, float cz, float w, float h) => Chart(m.Y, m.Cell, pw, ph, cx, cz, w, h);
    // 选图页一百多张小图：一点一点问深浅，不建整张海图
    public static byte[] Thumb(SeaMapDef d, float r, int pw, int ph) { float h = Span(r), w = h * pw / ph; return Chart((x, z) => -SeaMap.DepthAt(d, r, x, z), 0, pw, ph, 0, 0, w, h); }
    static byte[] Chart(Func<float, float, float> Y, float cell, int pw, int ph, float cx, float cz, float w, float h)
    {
        var o = new byte[pw * ph * 4]; float e = MathF.Max(cell, w / pw * 1.5f), k = .9f / MathF.Max(60, e); for (int j = 0; j < ph; j++) for (int i = 0; i < pw; i++)
            {
                float x = cx + ((i + .5f) / pw - .5f) * w, z = cz + ((j + .5f) / ph - .5f) * h, y = Y(x, z), r, g, b; if (y > 0) { float s = Math.Clamp((y - Y(x + e, z + e)) * k + .5f, 0, 1), t = MathF.Min(1, y / 260); r = 92 + t * 34 + s * 34; g = 90 + t * 18 + s * 32; b = 64 + t * 22 + s * 24; if (y < 2.5f) { r += 14; g += 12; b += 6; } }
                else { float d = -y; float a = d < 9 ? d / 9 * .5f : d < 40 ? .5f + (d - 9) / 31 * .3f : .8f + MathF.Min(1, (d - 40) / 400) * .2f; r = 70 - 47 * a; g = 110 - 68 * a; b = 116 - 56 * a; if (d < 1.2f) { r += 26; g += 24; b += 14; } }
                int q = (j * pw + i) * 4; o[q] = (byte)Math.Clamp(r, 0, 255); o[q + 1] = (byte)Math.Clamp(g, 0, 255); o[q + 2] = (byte)Math.Clamp(b, 0, 255); o[q + 3] = 255;
            }
        return o;
    }
    // 配置页的预览：按现在的设置真的搭一遍（买船、摆位、算开场距离），所以看到的就是开打时的样子。在后台线程调
    public sealed class Plan { public SeaSetup Set; public SeaMap Map; public float Sep, Span, Cx, Cz; public byte[] Px; public string Bad; public readonly List<(float x, float z, float dir, float len, int fac)> Dots = []; public readonly List<(float x, float z, int fac)> Tags = []; }
    public static Plan Build(SeaSkirmish.Options o, int pw, int ph)
    {
        var db = SeaDb.Get; string bad = o.Scenario == null ? SeaSkirmish.Unfit(o.Map ?? db.Maps[0], o) : null; var p = new Plan { Set = SeaSkirmish.Build(o), Bad = bad ?? "" }; var def = db.Map.GetValueOrDefault(p.Set.Map) ?? o.Map ?? db.Maps[0]; p.Map = SeaMap.Get(def, p.Set.R); float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; var c = new List<(float x, float z)>();
        for (int f = 0; f < p.Set.Fleets.Count; f++) { var F = p.Set.Fleets[f]; float sx = 0, sz = 0; foreach (var s in F.Ships) { p.Dots.Add((s.X, s.Z, s.Dir, db.Ship[s.Type].L, f)); x0 = MathF.Min(x0, s.X); x1 = MathF.Max(x1, s.X); z0 = MathF.Min(z0, s.Z); z1 = MathF.Max(z1, s.Z); sx += s.X; sz += s.Z; } int n = Math.Max(1, F.Ships.Count); c.Add((sx / n, sz / n)); p.Tags.Add((sx / n, sz / n, f)); }
        if (x1 < x0) { x0 = z0 = -1000; x1 = z1 = 1000; } for (int i = 0; i < c.Count; i++) for (int j = i + 1; j < c.Count; j++)
        {
            var a = p.Set.Fleets[i]; var b = p.Set.Fleets[j];
            if (a.Team >= 0 && a.Team == b.Team || a.Ships.Count == 0 || b.Ships.Count == 0) continue;
            float d = SeaM.Dist(c[i].x, c[i].z, c[j].x, c[j].z);
            if (p.Sep == 0 || d < p.Sep) p.Sep = d;
        }
        p.Cx = (x0 + x1) / 2; p.Cz = (z0 + z1) / 2; p.Span = MathF.Max(1500, MathF.Max((z1 - z0) * 1.35f, (x1 - x0) * 1.35f * ph / pw)) + 500; p.Px = Chart(p.Map, pw, ph, p.Cx, p.Cz, p.Span * pw / ph, p.Span); return p;
    }
}

// 编队：每条船只在一个队里，队里的次序就是卡片的次序，第一张领头。规则同陆战的编队（src/Ui/Flags.cs 的 Groups），这边不挂着界面，能在命令行里查
public sealed class SeaGroups
{
    public sealed class G { public string Name; public readonly List<int> Ids = []; public bool Own; public byte No; } public readonly List<G> L = []; readonly List<G> _base = []; public int Ver; public static readonly string[] Cn = ["一", "二", "三", "四", "五", "六", "七", "八", "九", "十", "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十", "二十一", "二十二", "二十三", "二十四"];
    // 开局照摆船时的分队：names 是各队的名字
    public SeaGroups(IEnumerable<(int id, int grp)> ships, string[] names) { foreach (var g in ships.GroupBy(q => q.grp).OrderBy(g => g.Key)) { var q = new G { Name = names != null && g.Key >= 0 && g.Key < names.Length && !string.IsNullOrEmpty(names[g.Key]) ? names[g.Key] : "第" + Cn[Math.Clamp(_base.Count, 0, 23)] + "队", No = (byte)Math.Clamp(g.Key, 0, SeaC.Groups - 1) }; q.Ids.AddRange(g.Select(k => k.id)); _base.Add(q); } Reset(); }
    static G Copy(G g) { var q = new G { Name = g.Name, Own = g.Own, No = g.No }; q.Ids.AddRange(g.Ids); return q; } public void Reset() { L.Clear(); foreach (var g in _base) L.Add(Copy(g)); Ver++; } public bool Changed0 => L.Count != _base.Count || L.Where((g, i) => g.Name != _base[i].Name || !g.Ids.SequenceEqual(_base[i].Ids)).Any();
    public IEnumerable<int> Order => L.SelectMany(g => g.Ids); void Out(IReadOnlyCollection<int> ids) { foreach (var g in L) g.Ids.RemoveAll(ids.Contains); } void Done() { L.RemoveAll(g => g.Ids.Count == 0); Ver++; } public List<int> Sorted(IReadOnlySet<int> sel) => [.. Order.Where(sel.Contains)];
    byte Free0() { for (byte i = 0; i < SeaC.Groups; i++) if (L.All(g => g.No != i)) return i; return SeaC.Groups - 1; }
    // 新编一队；已经有二十四队了返回空
    public G Create(List<int> ids) { if (ids.Count == 0) return null; Out(ids); L.RemoveAll(g => g.Ids.Count == 0); if (L.Count >= SeaC.Groups) { L[^1].Ids.AddRange(ids); Done(); return null; } int n = 0; while (n < 23 && L.Any(g => g.Name == "编队" + Cn[n])) n++; var q = new G { Name = "编队" + Cn[n], Own = true, No = Free0() }; q.Ids.AddRange(ids); L.Add(q); Done(); return q; }
    // Ctrl 加数字：编进第 d 队（1 起），没有这一队就新编
    public G Put(int d, List<int> ids) { if (ids.Count == 0) return null; if (d > L.Count) return Create(ids); var g = L[d - 1]; var add = ids.Where(i => !g.Ids.Contains(i)).ToList(); if (add.Count == 0) return null; Out(add); g.Ids.AddRange(add); Done(); return g; }
    public void Break(G g) { var ids = new List<int>(g.Ids); g.Ids.Clear(); foreach (var b in _base) { var m = ids.Where(b.Ids.Contains).ToList(); if (m.Count == 0) continue; var t = L.Find(q => q != g && !q.Own && q.Name == b.Name); if (t == null) L.Add(t = new G { Name = b.Name, No = L.All(q => q == g || q.No != b.No) ? b.No : Free0() }); t.Ids.AddRange(m); t.Ids.Sort((x, y) => b.Ids.IndexOf(x) - b.Ids.IndexOf(y)); } Done(); }
    public void Name(G g, string n) { n = n.Trim(); if (n.Length > 10) n = n[..10]; if (n != "") { g.Name = n; g.Own = true; } Ver++; }
    // 拖卡片：放进 g 的第 at 位；g 空就单独成一队
    public G Drop(List<int> ids, G g, int at) { if (g == null) return Create(ids); int before = g.Ids.Take(Math.Clamp(at, 0, g.Ids.Count)).Count(i => !ids.Contains(i)); Out(ids); g.Ids.InsertRange(Math.Min(before, g.Ids.Count), ids); Done(); return g; }
    public G Of(int id) => L.Find(g => g.Ids.Contains(id));
}
