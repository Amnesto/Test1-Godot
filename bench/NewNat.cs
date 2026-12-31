using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Era.Bench;

// 照一份定义文件（tools/ia/spec.json）给某个年代加国家，可以反复跑，每次把这几国的条目整个换掉
//   newnat units <定义> <网页版 game 的复制件>   由母本兵种的网页版模型改名、换布色，供 _bake.js 烘（原件不能动，只对复制件用）
//   newnat data  <定义> [data 目录]              写进 game.json 和 phys/kinds.json；人的因素之后用 physdbtest fit 重算
static class NewNat
{
    static readonly JsonSerializerOptions Raw = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string S(JsonNode n) => n.ToJsonString(Raw);
    public static int Run(string[] a)
    {
        if (a.Length < 2) { Console.WriteLine("用法见 bench/NewNat.cs 开头"); return 1; } var spec = JsonNode.Parse(File.ReadAllText(a[1])).AsObject();
        return a[0] == "units" ? Units(spec, a[2]) : a[0] == "data" ? Data(spec, a.Length > 2 ? a[2] : Era.Sim.Paths.Data) : 1;
    }

    static int Units(JsonObject spec, string web)
    {
        foreach (var (k, v) in spec["kinds"].AsObject())
        {
            string from = v["as"].GetValue<string>(); var u = JsonNode.Parse(File.ReadAllBytes(Path.Combine(web, "units", from + ".json"))).AsArray(); var m = u[0].AsObject(); m["name"] = k; m["as"] = from; bool dye = m.ContainsKey("dye");
            if (v["c"] != null) { if (!dye) { Console.WriteLine($"{k}：母本 {from} 没有分布色，c 和 t 用不上"); return 1; } m["dye"]["c"] = v["c"].DeepClone(); if (v["t"] != null) m["dye"]["t"] = v["t"].DeepClone(); }
            File.WriteAllText(Path.Combine(web, "units", k + ".json"), S(u)); Console.WriteLine($"{k} ← {from}{(dye ? "" : "（不分布色）")}");
        }
        File.WriteAllText(Path.Combine(web, "js", "_ia_spec.json"), S(spec)); return 0;
    }

    static int Data(JsonObject spec, string data)
    {
        string gf = Path.Combine(data, "db", "game.json"), era = spec["era"].GetValue<string>(); var g = JsonNode.Parse(File.ReadAllText(gf)).AsObject(); JsonObject K = g["KIND"].AsObject(), R = g["resolved"].AsObject(), N = g["NAT"].AsObject(), KS = spec["kinds"].AsObject(), NS = spec["nations"].AsObject();
        g["ERA"][era]["yr"] = spec["yr"].DeepClone(); g["ERA"][era]["tip"] = spec["tip"].DeepClone();
        foreach (var (k, v) in KS)
        {
            string from = v["as"].GetValue<string>(); var o = K[from].DeepClone().AsObject(); if (v["k"] is JsonObject d) foreach (var (q, x) in d) if (x is JsonValue z && z.TryGetValue(out double f) && f == 0) o.Remove(q); else o[q] = x.DeepClone(); o["nat"] = k[..2]; Put(K, k, o);
            var r = R[from].DeepClone().AsObject(); r["model"] = k; Put(R, k, r);
        }
        foreach (var (k, v) in NS)
        {
            var o = new JsonObject { ["era"] = era }; foreach (var q in new[] { "name", "short", "css", "css2", "rgb", "melee", "gen", "vs", "mix", "kinds" }) if (v[q] != null) o[q] = v[q].DeepClone(); var names = new JsonObject(); o["names"] = names;
            foreach (var kd in v["kinds"].AsArray().Select(x => x.GetValue<string>())) { var q = KS[kd]["names"].AsArray(); var l = new JsonArray(); for (int j = 1; j <= q[1].GetValue<int>(); j++) foreach (var s in q[0].AsArray()) l.Add($"{s} {q[2]}{j}{(q.Count > 3 ? q[3] : "队")}"); names[kd] = l; }
            Put(N, k, o);
        }
        // 次序：国家排在 after 那国后面；兵种接在表尾，免得原有兵种的编号变动
        JsonArray on = g["order"]["nat"].AsArray(), ok = g["order"]["kind"].AsArray(); foreach (var (k, v) in NS) { Drop(on, k); on.Insert(At(on, v["after"].GetValue<string>()) + 1, k); }
        foreach (var (k, _) in KS) if (At(ok, k) < 0) ok.Add(k);
        var fame = g["FAME"][era].AsArray(); foreach (var f in spec["fame"].AsArray()) { string n = f["n"].GetValue<string>(); for (int i = fame.Count - 1; i >= 0; i--) if (fame[i]["n"].GetValue<string>() == n && fame[i]["y"].GetValue<int>() == f["y"].GetValue<int>()) fame.RemoveAt(i); var o = f.DeepClone(); o["mapId"] ??= n; fame.Add(o); }
        g["FAME"][era] = new JsonArray(fame.OrderBy(f => f["y"].GetValue<int>()).Select(f => f.DeepClone()).ToArray());
        File.WriteAllText(gf, S(g), new UTF8Encoding(false));

        // 物理表：护甲和兵器跟母本，写在末尾单独一段。整份文件是手排的，只改这一段
        string pf = Path.Combine(Era.Sim.Paths.Phys, "kinds.json"), t = File.ReadAllText(pf); var kinds = JsonNode.Parse(t, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })["kinds"].AsObject(); var have = KS.Where(q => kinds.ContainsKey(q.Key)).ToArray();
        var add = KS.Where(q => !kinds.ContainsKey(q.Key)).Select(q => (q.Key, V: q.Value["ph"]?.GetValue<string>() ?? kinds[q.Value["as"].GetValue<string>()]?.GetValue<string>())).ToArray(); foreach (var q in add.Where(q => q.V == null)) Console.WriteLine($"{q.Key}：母本在 phys/kinds.json 里没有条目，按默认算");
        int at = t.IndexOf("\"cu_gdn\":\""); if (add.Length > 0) { if (at < 0) throw new Exception("phys/kinds.json 里找不到插入的位置"); at = t.LastIndexOf('\n', at) + 1; var s = new StringBuilder(); foreach (var n in NS) s.Append(' ').AppendJoin(", ", add.Where(q => q.V != null && q.Key.StartsWith(n.Key + "_")).Select(q => $"\"{q.Key}\":\"{q.V}\"")).Append(",\n"); File.WriteAllText(pf, t.Insert(at, s.ToString()), new UTF8Encoding(false)); }
        Console.WriteLine($"国家 {N.Count}，兵种 {K.Count}，{era} 的名仗 {fame.Count}；物理表新增 {add.Length}，原来就有 {have.Length}"); return 0;
    }
    static int At(JsonArray l, string k) { for (int i = 0; i < l.Count; i++) if (l[i].GetValue<string>() == k) return i; return -1; }
    static void Drop(JsonArray l, string k) { int i = At(l, k); if (i >= 0) l.RemoveAt(i); }
    static void Put(JsonObject o, string k, JsonNode v) { if (o.ContainsKey(k)) o[k] = v; else o.Add(k, v); }
}
