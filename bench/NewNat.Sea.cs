using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Era.Io;

namespace Era.Bench;

// newnat sea <定义> [data 目录]：海军。船由母本改色另存一份，船表、海军表、船的说明、海图、实测吨位和水手的脾气都写进去。几张表都是一行一条，按行插，别的行不动
static partial class NewNat
{
    static JsonObject Line(string l) => JsonNode.Parse("{" + l.TrimEnd().TrimEnd(',') + "}").AsObject();
    static string Un(JsonObject o, bool comma) { var s = S(o); return s[1..^1] + (comma ? "," : ""); }
    // 原来那一行有没有逗号照旧
    static void Edit(List<string> L, string key, Action<JsonObject> f) { int i = L.FindIndex(l => l.StartsWith($"\"{key}\":")); if (i < 0) throw new Exception("找不到 " + key); var o = Line(L[i]); f(o[key].AsObject()); L[i] = Un(o, L[i].TrimEnd().EndsWith(',')); }
    static List<string> Read(string f) => [.. File.ReadAllText(f).Split('\n')];
    static void Save(string f, List<string> L) => File.WriteAllText(f, string.Join('\n', L), new UTF8Encoding(false));
    // 在 after 那行后面插一条；同名的先去掉
    static void Insert(List<string> L, string after, string key, string val, int from = 0) { int old = L.FindIndex(from, l => l.StartsWith($"\"{key}\":")); if (old >= 0) L.RemoveAt(old); int i = L.FindIndex(from, l => l.StartsWith($"\"{after}\":")); if (i < 0) throw new Exception("找不到 " + after); bool c = L[i].TrimEnd().EndsWith(','); if (!c) L[i] = L[i].TrimEnd() + ","; L.Insert(i + 1, $"\"{key}\":{val}{(c ? "," : "")}"); }

    static int Sea(JsonObject spec, string data)
    {
        var sea = spec["sea"].AsObject(); string era = spec["era"].GetValue<string>(), sd = Path.Combine(data, "sea"), ph = Path.Combine(Era.Sim.Paths.Phys, "sea"); var db = Read(Path.Combine(sd, "db.json")); var tx = Read(Path.Combine(sd, "text.json")); var pr = Read(Path.Combine(ph, "ship.json")); var by = new Dictionary<string, JsonArray>(); string last = null;
        foreach (var (k, v) in sea["ships"].AsObject())
        {
            string from = v["as"].GetValue<string>(), n = k[..2]; if (!by.TryGetValue(n, out var l)) by[n] = l = []; l.Add(k); last ??= db.Where(q => q.StartsWith($"\"{from[..3]}")).Select(q => q[1..q.IndexOf('"', 1)]).Last(); var o = Line(db.First(q => q.StartsWith($"\"{from}\":")))[from].AsObject();
            o["nats"] = new JsonArray(n); foreach (var q in new[] { "name", "cost", "nm" }) if (v[q] != null) o[q] = v[q].DeepClone(); else if (q == "nm") o.Remove(q); var pl = v["pl"].AsObject(); string t = S(o["pl"]); foreach (var (a, b) in pl) t = t.Replace(a, b.GetValue<string>()); o["pl"] = JsonNode.Parse(t); if (o["fl"] != null) { t = S(o["fl"]); foreach (var (a, b) in v["fl"].AsObject()) t = t.Replace(a, b.GetValue<string>()); o["fl"] = JsonNode.Parse(t); }
            if (v["re"] is JsonArray re && o["nmfL"] != null) o["nmfL"] = JsonNode.Parse(S(o["nmfL"]).Replace(re[0].GetValue<string>(), re[1].GetValue<string>()));
            Insert(db, last, k, S(o)); last = k; Insert(tx, "ship." + (from), "ship." + k, S(v["tip"])); var r = Line(pr.First(q => q.StartsWith($"\"{from}\":")))[from]; Insert(pr, from, k, S(r));
            Console.WriteLine($"{k} {o["name"]}：{Paint(Path.Combine(sd, "ship", from + ".prc"), Path.Combine(sd, "ship", k + ".prc"), new JsonArray(Line(db.First(q => q.StartsWith($"\"{from}\":")))[from]["pl"].DeepClone(), (Line(db.First(q => q.StartsWith($"\"{from}\":")))[from]["fl"] ?? new JsonArray()).DeepClone()), Both(pl, v["fl"].AsObject()))}");
        }
        foreach (var (k, v) in sea["text"].AsObject()) { int i = tx.FindIndex(q => q.StartsWith($"\"{k}\":")); if (i >= 0) tx[i] = $"\"{k}\":{S(v)}{(tx[i].TrimEnd().EndsWith(',') ? "," : "")}"; else Insert(tx, k.StartsWith("map.") ? k[..^1] + (char)(k[^1] - 1) : "nat.cu." + era, k, S(v)); }   // 海图的说明和改了的船说明
        Edit(db, "LIST", o => { foreach (var (n, l) in by) o[n] = l.DeepClone(); }); Edit(db, "POOL", o => { foreach (var (n, l) in by) o[era][n] = l.DeepClone(); }); Edit(db, "ENS", o => { foreach (var (n, v) in sea["navy"].AsObject()) o[n] = v["ens"].DeepClone(); }); Edit(db, "NOFLEET", o => { foreach (var (n, v) in sea["nofleet"].AsObject()) o[n] = v.DeepClone(); });
        int nat = db.FindIndex(l => l.StartsWith("\"NAT\":")); foreach (var (n, v) in sea["navy"].AsObject()) { string from = v["as"].GetValue<string>(); var o = Line(db.Skip(nat).First(l => l.StartsWith($"\"{from}\":")))[from].AsObject(); foreach (var (q, x) in v["set"].AsObject()) o[q] = x.DeepClone(); Insert(db, from, n, S(o), nat); }
        Save(Path.Combine(sd, "db.json"), db); Save(Path.Combine(sd, "text.json"), tx); Save(Path.Combine(ph, "ship.json"), pr);
        var pe = Read(Path.Combine(ph, "people.json")); int pi = pe.FindIndex(l => l.StartsWith($"\"{era}\":")); if (pi >= 0) { Edit(pe, era, o => { foreach (var (n, v) in sea["navy"].AsObject()) o[n] = v["people"].DeepClone(); }); Save(Path.Combine(ph, "people.json"), pe); }
        // 海图：已有的改几个字段，没有的接在这个年代最后
        string mf = Path.Combine(sd, "maps.json"); var M = Read(mf); foreach (var (n, v) in sea["maps"].AsObject())
        {
            string h = $"{{\"n\":\"{n}\","; int i = M.FindIndex(l => l.StartsWith(h)); if (i >= 0) { bool c = M[i].TrimEnd().EndsWith(','); var o = JsonNode.Parse(M[i].TrimEnd().TrimEnd(',')).AsObject(); foreach (var (q, x) in v.AsObject()) if (x == null) o.Remove(q); else o[q] = x.DeepClone(); M[i] = S(o) + (c ? "," : ""); continue; }
            int s = M.FindIndex(l => l.StartsWith($"\"{era}\":")), e = s + 1; while (M[e].StartsWith('{')) e++; e--; var a = v.DeepClone().AsObject(); a["i"] = e - s - 1 + 1; M[e] = M[e].TrimEnd(); if (!M[e].EndsWith(',')) M[e] += ","; M.Insert(e + 1, S(a)); Console.WriteLine($"海图 {n}：第 {a["i"]} 张");
        }
        Save(mf, M); return 0;
    }

    static JsonObject Both(JsonObject a, JsonObject b) { var o = a.DeepClone().AsObject(); foreach (var (k, v) in b) o[k] = v.DeepClone(); return o; }

    // newnat shipcolors <包>：一条船上各种颜色各占多少，按材质分
    static int Colors(string f)
    {
        var pk = Pak.Read(File.ReadAllBytes(f)); foreach (var name in new[] { "M", "I", "S", "R", "C" }) if (pk.Has(name)) { var m = RMesh.Split(pk.Get(name))[0]; Console.WriteLine($"{name}：{m.Verts} 点，每点 {m.NB} 字节"); if (m.NB != 10) continue; foreach (var g in Enumerable.Range(0, m.Verts).GroupBy(v => (m.B[v * 10 + 3], m.B[v * 10 + 4], $"{m.B[v * 10] / 16 * 16},{m.B[v * 10 + 1] / 16 * 16},{m.B[v * 10 + 2] / 16 * 16}")).OrderByDescending(g => g.Count()).Take(26)) Console.WriteLine($"  材质 {g.Key.Item1} 类 {g.Key.Item2} 色 {g.Key.Item3}：{g.Count()}"); }
        return 0;
    }

    // 船壳和舱里的顶点色：离哪种漆最近就算哪种，要换的换成新漆的色相，只留原来的深浅
    static string Paint(string from, string to, JsonNode pal, JsonObject map)
    {
        static float[] Hex(string h) { var c = new float[3]; for (int i = 0; i < 3; i++) { float v = int.Parse(h.AsSpan(1 + i * 2, 2), NumberStyles.HexNumber) / 255f; c[i] = v <= .04045f ? v / 12.92f : MathF.Pow((v + .055f) / 1.055f, 2.4f); } return c; }
        var all = new HashSet<string>(); void Walk(JsonNode n) { if (n is JsonValue v && v.TryGetValue(out string s) && s.StartsWith('#')) all.Add(s); else if (n is JsonArray a) foreach (var x in a) Walk(x); else if (n is JsonObject o) foreach (var (_, x) in o) Walk(x); } Walk(pal); var P = all.Select(h => (h, c: Hex(h), t: map[h] is { } m ? Hex(m.GetValue<string>()) : null)).ToArray();
        var lum = P.Select(p => 1 / (MathF.Sqrt(p.c[0] * p.c[0] + p.c[1] * p.c[1] + p.c[2] * p.c[2]) + 1e-4f)).ToArray(); var pk = Pak.Read(File.ReadAllBytes(from)); var seg = new List<Pak.Seg>(); int done = 0, tot = 0; foreach (var name in new[] { "M", "I", "S", "R", "C" }) if (pk.Has(name))
            {
                var L = RMesh.Split(pk.Get(name)); if (name is "M" or "I") foreach (var m in L) for (int v = 0; v < m.Verts; v++)
                        {
                            int o = v * m.NB; if (m.B[o + Era.Sim.Sea.ShipPack.Kind] is Era.Sim.Sea.ShipPack.Mast or Era.Sim.Sea.ShipPack.Oar) continue; float r = Sq(m.B[o]), g = Sq(m.B[o + 1]), b = Sq(m.B[o + 2]), len = MathF.Sqrt(r * r + g * g + b * b) + 1e-4f; int at = -1; float best = 1e9f; for (int i = 0; i < P.Length; i++) { var c = P[i].c; float cl = MathF.Sqrt(c[0] * c[0] + c[1] * c[1] + c[2] * c[2]) + 1e-4f, dr = r / len - c[0] / cl, dg = g / len - c[1] / cl, db = b / len - c[2] / cl, d = MathF.Sqrt(dr * dr + dg * dg + db * db) + MathF.Abs(MathF.Log(len / cl)) * .12f; if (d < best) { best = d; at = i; } }
                            tot++; if (P[at].t is not { } t || best > .30f) continue; done++; for (int i = 0; i < 3; i++) m.B[o + i] = Bq(t[i] * Math.Clamp(lum[at] * len, .35f, 1.6f));
                        }
                seg.Add(new(name, RMesh.Join(L)));
            }
        Pak.Write(to, Encoding.UTF8.GetBytes(pk.Json.GetRawText()), seg, 9); return $"改色 {100f * done / tot:0}%"; static float Sq(byte v) => v / 255f; static byte Bq(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
    }
}
