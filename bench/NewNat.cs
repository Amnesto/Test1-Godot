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
//   newnat sea   <定义> [data 目录]              海军，见 NewNat.Sea.cs
//   newnat data  <定义> [data 目录]              写进 game.json 和 phys/kinds.json；人的因素之后用 physdbtest fit 重算
static partial class NewNat
{
    static readonly JsonSerializerOptions Raw = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static string S(JsonNode n) => n.ToJsonString(Raw);
    public static int Run(string[] a)
    {
        if (a.Length == 2 && a[0] == "shipcolors") return Colors(a[1]); if (a.Length < 2) { Console.WriteLine("用法见 bench/NewNat.cs 开头"); return 1; } var spec = JsonNode.Parse(File.ReadAllText(a[1])).AsObject();
        if (a[0] == "data" && spec["mapsFile"] is JsonValue mf)
        {
            var file = Path.Combine(Path.GetDirectoryName(a[1]), mf.GetValue<string>());
            var maps = JsonNode.Parse(File.ReadAllText(file));
            foreach (var f in maps["fame"].AsArray()) spec["fame"].AsArray().Add(f.DeepClone());
            spec["maps"] = maps["maps"].DeepClone();
        }
        return a[0] == "units" ? Units(spec, a[2]) : a[0] == "sea" ? Sea(spec, a.Length > 2 ? a[2] : Era.Sim.Paths.Data) : a[0] == "flag" ? Flag(a[2], a[3]) : a[0] == "data" ? Data(spec, a.Length > 2 ? a[2] : Era.Sim.Paths.Data) : 1;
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
        var batteries = new Dictionary<string,string>();
        foreach (var (k, v) in KS)
        {
            // 炮手服饰用 as。火炮本身、弹种、射表、牵引方式和物理键都跟同一门现役炮。
            string battery = (string)v["battery"], from = battery ?? v["as"].GetValue<string>();
            var o = K[from].DeepClone().AsObject();
            if (battery != null)
            {
                if ((string)o["cls"] != "art" || o["gun"] == null) throw new InvalidDataException($"{k} 没有可复用的炮 {battery}");
                batteries[k] = battery;
                o.Remove("model");
                foreach (string part in new[]{"GUNOVER","TW"})
                    if (g[part][battery] is { } source) g[part][k] = source.DeepClone();
                    else g[part].AsObject().Remove(k);
            }
            if (v["k"] is JsonObject d) foreach (var (q, x) in d) if (x is JsonValue z && z.TryGetValue(out double f) && f == 0) o.Remove(q); else o[q] = x.DeepClone(); o["nat"] = k[..2]; Put(K, k, o);
            var r = R[from].DeepClone().AsObject(); r["model"] = k; Put(R, k, r);
        }
        static JsonArray Names(JsonArray q)
        {
            var l = new JsonArray();
            for (int j = 1; j <= q[1].GetValue<int>(); j++) foreach (var s in q[0].AsArray()) l.Add($"{s} {q[2]}{j}{(q.Count > 3 ? q[3] : "队")}");
            return l;
        }
        // 旧阵营拆分时保留旧编号，替换能买的兵种和整份番号。
        if (spec["patchNat"] is JsonObject patches)
            foreach (var (id, patch) in patches)
                foreach (var (key, x) in patch.AsObject())
                {
                    if (key != "names") { N[id][key] = x.DeepClone(); continue; }
                    var names = new JsonObject();
                    foreach (var (kd, q) in x.AsObject()) names[kd] = Names(q.AsArray());
                    N[id][key] = names;
                }
        foreach (var (k, v) in NS)
        {
            var o = new JsonObject { ["era"] = era }; foreach (var q in new[] { "name", "short", "css", "css2", "rgb", "melee", "gen", "vs", "mix", "kinds" }) if (v[q] != null) o[q] = v[q].DeepClone(); var names = new JsonObject(); o["names"] = names;
            foreach (var kd in v["kinds"].AsArray().Select(x => x.GetValue<string>())) names[kd] = Names(KS[kd]["names"].AsArray());
            Put(N, k, o);
        }
        if (spec["tweak"] is JsonObject TW)
            foreach (var (k,v) in TW) foreach (var (q,x) in v.AsObject())
            {
                if (x == null) K[k].AsObject().Remove(q); else K[k][q] = x.DeepClone();
                // 旧兵种改用独立模型时，原始数据和运行时解析表一起清除别名。
                if (q == "model") R[k][q] = x?.DeepClone() ?? k;
            }
        // 次序：国家排在 after 那国后面；兵种接在表尾，免得原有兵种的编号变动
        JsonArray on = g["order"]["nat"].AsArray(), ok = g["order"]["kind"].AsArray(); foreach (var (k, v) in NS) { Drop(on, k); on.Insert(At(on, v["after"].GetValue<string>()) + 1, k); }
        foreach (var (k, _) in KS) if (At(ok, k) < 0) ok.Add(k);
        var fame = g["FAME"][era].AsArray();
        foreach (var f in spec["fame"].AsArray())
        {
            string n = f["n"].GetValue<string>();
            int j = fame.ToList().FindIndex(q => q["n"].GetValue<string>() == n && q["y"].GetValue<int>() == f["y"].GetValue<int>());
            var o = f.DeepClone(); o["mapId"] ??= n;
            if (j >= 0) fame[j] = o; else fame.Add(o);
        }
        // 部分旧对照用名仗的下标作种子。
        if (spec["keepOrder"]?.GetValue<bool>() != true)
            g["FAME"][era] = new JsonArray(fame.OrderBy(f => f["y"].GetValue<int>()).Select(f => f.DeepClone()).ToArray());
        File.WriteAllText(gf, S(g), new UTF8Encoding(false));

        // 地图：定义里的 maps 接在目录末尾，编号就是出场次序；.land 和 .view 由 bench land 打包
        if (spec["maps"] is JsonObject MS)
        {
            string cf = Path.Combine(data, "land", "common.json"), mf = Path.Combine(data, "land", "maps.json"); var c = JsonNode.Parse(File.ReadAllText(cf)).AsObject(); JsonArray ids = c["ids"].AsArray(), rows = JsonNode.Parse(File.ReadAllText(mf)).AsArray(); var L = c["LMAP"].AsObject();
            foreach (var (id, v) in MS)
            {
                if (At(ids, id) < 0) ids.Add(id); Put(L, id, v.DeepClone()); int n = At(ids, id); string f = $"m{n:000}", lf = Path.Combine(data, "land", f + ".land"); if (!File.Exists(lf)) { Console.WriteLine($"{id}：还没有 {f}.land，先烘地图"); continue; }
                var land = Era.Sim.LandData.Load(lf); var row = new JsonObject { ["f"] = f, ["id"] = id, ["t"] = v["t"].DeepClone(), ["st"] = v["st"].DeepClone(), ["ww"] = 0, ["hs"] = land.Houses.Length, ["tris"] = 0 };
                int q = -1; for (int i = 0; i < rows.Count; i++) if (rows[i]["f"].GetValue<string>() == f) q = i; if (q >= 0) rows[q] = row; else rows.Add(row); Console.WriteLine($"{f} {id}：房屋 {land.Houses.Length}");
            }
            File.WriteAllText(cf, S(c), new UTF8Encoding(false)); File.WriteAllText(mf, S(rows), new UTF8Encoding(false));
        }

        // 物理表：护甲和兵器跟母本，写在末尾单独一段。整份文件是手排的，只改这一段
        string pf = Path.Combine(Era.Sim.Paths.Phys, "kinds.json"), t = File.ReadAllText(pf); var kinds = JsonNode.Parse(t, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })["kinds"].AsObject(); var have = KS.Where(q => kinds.ContainsKey(q.Key)).ToArray();
        var add = KS.Where(q => !kinds.ContainsKey(q.Key)).Select(q => (q.Key, V: q.Value["ph"]?.GetValue<string>() ?? kinds[q.Value["as"].GetValue<string>()]?.GetValue<string>())).ToArray(); foreach (var q in add.Where(q => q.V == null)) Console.WriteLine($"{q.Key}：母本在 phys/kinds.json 里没有条目，按默认算"); add = add.Where(q => q.V != null).ToArray();
        int at = t.IndexOf("\"cu_gdn\":\""); if (add.Length > 0) { if (at < 0) throw new Exception("phys/kinds.json 里找不到插入的位置"); at = t.LastIndexOf('\n', at) + 1; var s = new StringBuilder(); foreach (var group in add.GroupBy(q => q.Key[..2])) s.Append(' ').AppendJoin(", ", group.Select(q => $"\"{q.Key}\":\"{q.V}\"")).Append(",\n"); File.WriteAllText(pf, t.Insert(at, s.ToString()), new UTF8Encoding(false)); }
        if (batteries.Count > 0) WriteBatteries(batteries);
        Console.WriteLine($"国家 {N.Count}，兵种 {K.Count}，{era} 的名仗 {fame.Count}；物理表新增 {add.Length}，原来就有 {have.Length}"); return 0;
    }

    static void WriteBatteries(Dictionary<string,string> batteries)
    {
        string pf = Path.Combine(Era.Sim.Paths.Phys, "guns.json"), text = File.ReadAllText(pf);
        var map = JsonNode.Parse(text)["art"].AsObject();
        var extra = new List<string>();
        foreach (var (key, from) in batteries)
        {
            string gun = map[from]?.GetValue<string>() ?? throw new InvalidDataException($"{key} 找不到炮 {from}");
            if (map[key] == null) extra.Add($"\"{key}\":\"{gun}\"");
            else if ((string)map[key] != gun) throw new InvalidDataException($"{key} 已登记为 {map[key]}，与 {from} 的 {gun} 不符");
        }
        if (extra.Count == 0) return;
        int pos = text.IndexOf("\"pk_art\":", StringComparison.Ordinal);
        if (pos<0) throw new InvalidDataException("guns.json 中找不到旧式火炮表末尾");
        File.WriteAllText(pf,text.Insert(pos,string.Join(",",extra)+",\n"),new UTF8Encoding(false));
    }
    // 把一面旗的图倒出来看
    static int Flag(string data, string to) { var p = Era.Io.Pak.Read(File.ReadAllBytes(Path.Combine(data, "sea", "tex", "flags.prc"))); foreach (var k in new[] { "wuE", "cuE" }) File.WriteAllBytes(Path.Combine(to, k + ".webp"), p.Get(k)); Console.WriteLine(p.Json.GetProperty("flag").GetProperty("wuE") + " " + p.Json.GetProperty("ens").GetRawText()[..300]); return 0; }
    static int At(JsonArray l, string k) { for (int i = 0; i < l.Count; i++) if (l[i].GetValue<string>() == k) return i; return -1; }
    static void Drop(JsonArray l, string k) { int i = At(l, k); if (i >= 0) l.RemoveAt(i); }
    static void Put(JsonObject o, string k, JsonNode v) { if (o.ContainsKey(k)) o[k] = v; else o.Add(k, v); }
}
