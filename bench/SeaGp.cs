using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 复用 newnat 的逐行写表与船体改漆，保留原有船号、武器、船体几何和物理参数。
static partial class NewNat
{
    public static int AddFleets(string specPath, string era, string shipAfter, string navyAfter, int firstMap)
    {
        string sd = Path.Combine(Paths.Data, "sea"), ph = Path.Combine(Paths.Phys, "sea");
        var root = JsonNode.Parse(File.ReadAllText(specPath));
        var spec = root[era] ?? root; var navy = spec["navy"].AsObject();
        var db = Read(Path.Combine(sd, "db.json")); var tx = Read(Path.Combine(sd, "text.json"));
        var pr = Read(Path.Combine(ph, "ship.json")); var pe = Read(Path.Combine(ph, "people.json"));
        var maps = Read(Path.Combine(sd, "maps.json"));
        static JsonObject Get(List<string> table, string name) =>
            Line(table.First(q => q.StartsWith($"\"{name}\":")))[name].DeepClone().AsObject();
        static void Set(JsonObject o, JsonNode values) { foreach (var (k, v) in values.AsObject()) o[k] = v.DeepClone(); }
        static void Names(JsonObject o, JsonNode names)
        {
            if (names == null) o.Remove("nm"); else o["nm"] = names.DeepClone();
            var ns = new JsonArray(); for (int i = 1; i <= 56; i++) ns.Add($"{o["name"]}第{i}号");
            o["nmfL"] = ns; o["max"] = 99;
        }
        if (era == "gp")
        {
            Edit(db, "gk", o => o["name"] = "雅典");
            Edit(db, "gk_mar", o => { o["name"] = "雅典载兵三列桨舰"; Names(o, new JsonArray("雅典娜|Athena", "比雷埃夫斯|Piraeus", "阿提卡|Attika", "伊里索斯|Ilissos")); });
        }
        var pools = navy.ToDictionary(p => p.Key, p => new JsonArray());
        string after = shipAfter;
        foreach (var (k, v) in spec["ships"].AsObject())
        {
            string src = (string)v["as"], nation = k[..2]; var o = Get(db, src); var phys = Get(pr, src);
            o["nats"] = new JsonArray(nation); o["eras"] = new JsonArray(era); o["name"] = v["name"].DeepClone();
            if (v["pack"] is JsonValue pack)
            {
                o["pack"] = pack.DeepClone();
                o["unit"] = (int)pack * (float)o["cost"];
            }
            Names(o, v["nm"]); pools[nation].Add(k);
            var from = Path.Combine(sd, "ship", src + ".prc");
            var to = Path.Combine(sd, "ship", k + ".prc");
            // 大型战列舰和巡航舰的舷色由着色器逐舰应用，船尾沿用同型的贴图和字位。
            if (v["livery"] is JsonValue livery)
            {
                if (o["pl"] != null || o["fam"] != null) throw new InvalidDataException("非动态船漆 " + k);
                o["sternBase"] = src;
                o["livery"] = livery.DeepClone();
                File.Copy(from, to, true);
                Console.WriteLine($"{k} {o["name"]} ← {src} 舷色 {livery}");
            }
            else
            {
                string info = PaintWood(o, v, navy[nation]["paint"], from, to);
                Console.WriteLine($"{k} {o["name"]} ← {src} {info}");
            }
            phys["src"] = $"估：参照{src}同型木船。{phys["src"]}";
            Insert(db, after, k, S(o)); Insert(pr, after, k, S(phys));
            Insert(tx, "ship." + after, "ship." + k, S(v["tip"])); after = k;
        }
        static string PaintWood(JsonObject o, JsonNode v, JsonNode paint, string from, string to)
        {
            var pal = new JsonArray(o["pl"].DeepClone(), o["fl"]?.DeepClone());
            var colors = new JsonObject();
            void Color(string key, int idx)
            {
                if (o["pl"][key] is JsonValue c && c.TryGetValue<string>(out var hex)) colors[hex] = paint[idx].DeepClone();
            }
            Color("hu", 0); Color("tr", 1); Color("wall", 1); Color("pil", 1); Color("bn", 1);
            Color("scr", 2); Color("eye", 2); Color("aph", 2);
            if (v["colors"] is JsonObject custom) foreach (var (field, index) in custom)
                colors[(string)o["pl"][field]] = paint[(int)index].DeepClone();
            if (o["fl"] is JsonArray fl) foreach (var f in fl) colors[(string)f[3]] = paint[1].DeepClone();
            var before = S(pal); foreach (var (a,b) in colors) before = before.Replace(a, (string)b);
            var afterPaint = JsonNode.Parse(before); o["pl"] = afterPaint[0].DeepClone();
            if (o["fl"] != null) o["fl"] = afterPaint[1].DeepClone();
            return Paint(from, to, pal, colors);
        }
        after = navyAfter;
        foreach (var (n, v) in navy)
        {
            var o = Get(db, (string)v["as"]); Set(o, v["set"]);
            Insert(db, after, n, S(o), db.FindIndex(q => q.StartsWith("\"NAT\":")));
            Edit(db, "LIST", q => q[n] = pools[n].DeepClone());
            Edit(db, "POOL", q => q[era][n] = pools[n].DeepClone());
            Edit(db, "ENS", q => q[n] = v["ens"].DeepClone());
            Edit(pe, era, q => q[n] = v["people"].DeepClone());
            Insert(tx, $"nat.{after}.{era}", $"nat.{n}.{era}", S(v["tip"])); after = n;
        }
        int start = maps.FindIndex(q => q.StartsWith($"\"{era}\":")) + 1;
        if (start == 0) throw new InvalidDataException("没有海图年代 " + era);
        void Change(int i, string name, Action<JsonObject> change)
        {
            int j = start + i; var o = JsonNode.Parse(maps[j].TrimEnd().TrimEnd(',')).AsObject();
            if ((string)o["n"] != name) throw new InvalidDataException(name);
            change(o); maps[j] = S(o) + (maps[j].TrimEnd().EndsWith(',') ? "," : "");
        }
        if (era == "gp")
        {
            // 原先一边空着的江关、双方都用希腊船的阿吉纽西，改为分别使用各自船队。
            Change(0, "萨拉米斯", o => o["who"] = new JsonArray("雅典及盟军", "波斯舰队"));
            Change(1, "阿吉纽西", o => { o["nat"][1] = "gs"; o["no"] = new JsonArray(new JsonArray("gk_fir"), new JsonArray()); });
            Change(3, "江关", o => { o["nat"][1] = "gc"; o["drill"] = 1; });
        }
        if (spec["match"] is JsonArray changes)
            foreach (var m in changes) Change((int)m["i"], (string)m["n"], o => Set(o, m["set"]));
        int idx = firstMap;
        if (idx > 0 && spec["maps"].AsArray().Count > 0) maps[start + idx - 1] = maps[start + idx - 1].TrimEnd().TrimEnd(',') + ",";
        foreach (var m in spec["maps"].AsArray())
        {
            m["i"] = idx; string line = S(m) + (idx == firstMap + spec["maps"].AsArray().Count - 1 ? "" : ",");
            if (maps[start + idx].StartsWith("{")) {
                if (!maps[start + idx].StartsWith("{\"n\":" + S(m["n"]) + ",")) throw new InvalidDataException("海图编号被占用");
                maps[start + idx] = line;
            } else maps.Insert(start + idx, line);
            idx++;
        }
        foreach (var (k, v) in spec["text"].AsObject())
        {
            int i = tx.FindIndex(q => q.StartsWith($"\"{k}\":"));
            if (i >= 0) tx[i] = $"\"{k}\":{S(v)}" + (tx[i].TrimEnd().EndsWith(',') ? "," : "");
            else Insert(tx, k[..^1] + (char)(k[^1] - 1), k, S(v));
        }
        foreach (var (path, table) in new[] { (Path.Combine(sd,"db.json"),db), (Path.Combine(sd,"maps.json"),maps),
            (Path.Combine(sd,"text.json"),tx), (Path.Combine(ph,"ship.json"),pr), (Path.Combine(ph,"people.json"),pe) })
        {
            JsonNode.Parse(string.Join('\n', table)); Save(path, table);
        }
        return 0;
    }
}

public static class SeaGp
{
    static void Check(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }
    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "build") return NewNat.AddFleets(args.Length > 1 ? args[1] : "tools/gp/sea.json", "gp", "qn_zou", "qn", 4);
        Registry.Init(); var db = SeaDb.Get;
        var fleets = new Dictionary<string, int> { ["gk"]=4, ["gs"]=4, ["gt"]=3, ["gc"]=5, ["gv"]=4, ["gq"]=4, ["gm"]=4 };
        Check(db.Navies.Count(t => t.Era == "gp") == 10, "城邦与战国的十支船队");
        foreach (var (nat,n) in fleets)
        {
            var fleet = db.NavyOf(nat, "gp"); var ships = SeaShop.Pool(nat, "gp", false);
            Check(ships.Length == n && fleet != null && fleet.Name != "希腊", "配舰 " + nat);
            var tx = SeaTex.Get; Check(tx.Ensign(nat) == fleet.Flag && tx.HasFlag(fleet.Flag), "船旗 " + nat);
            foreach (var t in ships) Check(t.Eras is ["gp"] && ShipPack.Open(t) != null && SeaShop.About(t).Length > 8, "船型 " + t.Key);
            Console.WriteLine($"{fleet.Name} {n} 型，旗 {fleet.Flag}");
        }
        var maps = db.Maps.Where(m => m.Eras is ["gp"]).ToArray();
        Check(maps.Length == 7 && maps[1].Nats.SequenceEqual(["gk","gs"]) && maps[3].Nats.SequenceEqual(["qn","gc"]), "海图双方");
        foreach (var m in maps)
        {
            Check(m.Nats.Distinct().Count() == 2 && SeaOpt.Drill(m) == (m.Year is -364 or -280 or -354 or -305), m.Name);
            foreach (var me in new[] { 0, 1 })
            {
                var c = new SeaMeet { Era = "gp", Map = m.Key, Me = me };
                c.Nat = c.Duo(); c.Fix(31);
                Check(c.Nat[0] == m.Nats[me] && c.Why() == "", m.Name + " 换边 " + c.Why());
            }
            var b = SeaField.Make(string.Join(',', m.Nats.Select(x => x + ":gp")), m.Key, 31, true);
            Check(b.Fac.All(f => f.Ships.Length > 0), "开战 " + m.Name);
            var log = new List<Ev>();
            SeaField.Run(b, 720, keep:log);
            int hits = log.Count(ev => ev.T is EvT.HullHit or EvT.Ram or EvT.BoardGo);
            Check(hits > 0, m.Name + " 未接战");
            Console.WriteLine(m.Name + " " + SeaField.Line(b) + $" 船身命中、冲撞、登船共 {hits} 次");
        }
        var sides = string.Join(',', fleets.Keys.Select(n => n + ":gp=" + string.Join('+', db.ShipsOf(n,"gp").Select(t => t.Key + "*1"))));
        var all = SeaField.Make(sides, seed:31, serial:true, min:15);
        Check(all.Ships.Select(s => s.T.Key).Distinct().Count() == fleets.Values.Sum(), "所有船型到场");
        SeaField.Run(all, 910); Check(all.Over && all.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), "混战结算");
        Console.WriteLine("七方混战 " + SeaField.Line(all)); return 0;
    }
}
