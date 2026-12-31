using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Sim;

namespace Era.Bench;

// 数据之间的引用有没有断：兵种、国家、武器、车辆、飞机、导弹、模型文件、名仗。规格 data.md 13.1
public static class DataTest
{
    public static int Run(string[] a)
    {
        var db = GameDb.Get; int bad = 0; var seen = new HashSet<string>(); void Bad(string s) { bad++; if (seen.Add(s) && seen.Count <= 60) Console.WriteLine("  断：" + s); }
        bool File_(string rel) => File.Exists(Path.Combine(Paths.Data, rel)); void Msl(string k, string who) { if (k != null && !db.Msl.ContainsKey(k)) Bad($"{who} 的导弹 {k}"); } string First(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > 0 && v[0].ValueKind == JsonValueKind.String ? v[0].GetString() : null : null;
        var buy = db.Nat.Values.SelectMany(n => n.Kinds).Distinct().ToArray(); var fame = J.E(db.Raw, "FAME").EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Select(e => (era: p.Name, e))).ToArray();
        Console.WriteLine($"{db.Eras.Length} 个年代，{db.Nat.Count} 个国家，{fame.Length} 场名仗，{buy.Length} 个能买的兵种，共 {db.Kinds.Length} 个兵种");
        foreach (var n in db.Nat.Values)
        {
            if (n.Eras.Length == 0) Bad($"国家 {n.Key} 没有年代"); foreach (var e in n.Eras) if (!db.Era.ContainsKey(e)) Bad($"国家 {n.Key} 的年代 {e}"); if (n.Gens.Length == 0 || !db.Kind.ContainsKey(n.Gens[0])) Bad($"国家 {n.Key} 的将领");
            foreach (var k in n.Kinds) { if (!db.Kind.TryGetValue(k, out var K)) { Bad($"国家 {n.Key} 的兵种 {k}"); continue; } if (K.Men <= 0 && K.Cls != Cls.Art) Bad($"{k} 没有人数"); if (K.Cost <= 0) Bad($"{k} 没有价钱"); if (string.IsNullOrEmpty(K.Tip)) Bad($"{k} 没有说明"); if (n.Names(k).Length == 0) Bad($"{n.Key} 的 {k} 没有番号"); foreach (var e in K.Eras) if (!db.Era.ContainsKey(e)) Bad($"{k} 的年代 {e}"); foreach (var v in K.Vs.Concat(K.Not)) if (!db.Nat.ContainsKey(v)) Bad($"{k} 的对手 {v}"); }
            foreach (var e in n.Eras) if (db.Era.ContainsKey(e)) { var ks = db.KindsOf(n.Key, e).ToArray(); if (!ks.Any(k => k.Cls == Cls.Inf)) Bad($"{n.Key} 在 {e} 没有步兵可买"); if (ks.Length > 0 && ks.Min(k => k.Cost) > 6000) Bad($"{n.Key} 在 {e} 什么都买不起"); }
        }
        int models = 0; var guns = J.Strs(J.E(db.Raw, "GUNS")).ToHashSet();
        foreach (var k in db.Kinds)
        {
            foreach (var s in k.Sq.Append(k.ArmKey).Concat(k.Arms).Where(s => s != null).Distinct()) if (!db.Arm.ContainsKey(s)) Bad($"{k.Id} 的武器 {s}"); if (k.Vh != null && !db.Veh.ContainsKey(k.Vh)) Bad($"{k.Id} 的车 {k.Vh}"); if (k.Ac != null && !db.Air.ContainsKey(k.Ac)) Bad($"{k.Id} 的飞机 {k.Ac}"); if (k.Modern && k.Q != null && !db.Gun.ContainsKey(k.Q)) Bad($"{k.Id} 的炮 {k.Q}"); Msl(k.Msl, k.Id);
            foreach (var m in new[] { k.Cls is Cls.Veh or Cls.Air ? null : k.Model, k.Crew, k.Pilot, k.Tow }.Where(m => m != null)) { models++; if (!File_($"units/{m}.u")) Bad($"{k.Id} 的模型 {m}"); }
            if (k.Vh != null && !File_($"proc/veh_{k.Vh}.prc")) Bad($"{k.Id} 的车模 {k.Vh}"); if (k.Ac != null && !File_($"proc/air_{db.Air[k.Ac].Model}.prc")) Bad($"{k.Id} 的飞机模型 {k.Ac}");
            if (!k.Modern && k.Cls == Cls.Art && k.GunKey != null && !guns.Contains(k.GunKey) && !File_($"units/{k.GunKey}.u")) Bad($"{k.Id} 的炮模 {k.GunKey}"); if (k.Modern && k.Cls == Cls.Art && !File_($"proc/gun_{k.GunKey ?? k.Id}.prc")) Bad($"{k.Id} 的架子武器模型 {k.GunKey}");
        }
        foreach (var w in db.Arm.Values) { Msl(w.Msl, "武器 " + w.Key); Msl(w.Aam, "武器 " + w.Key); }
        foreach (var v in db.Veh.Values) { foreach (var w in v.W) { if (w.G != null && !db.Gun.ContainsKey(w.G)) Bad($"车 {v.Key} 的炮 {w.G}"); if (w.K == 'r') Msl(w.M, "车 " + v.Key); } Msl(First(v.Raw, "aam"), "车 " + v.Key); if (!File_($"proc/veh_{v.Key}.prc")) Bad($"车模 {v.Key}"); }
        foreach (var v in db.Air.Values) { Msl(First(v.Raw, "aam"), "飞机 " + v.Key); Msl(First(v.Raw, "agm"), "飞机 " + v.Key); if (!File_($"proc/air_{v.Model}.prc")) Bad($"飞机模型 {v.Key}"); }
        foreach (var (era, e) in fame) { string w = $"{era} {J.S(e, "n")}"; foreach (var n in J.Ss(e, "nat")) { if (!db.Nat.TryGetValue(n, out var N)) Bad($"名仗 {w} 的国家 {n}"); else if (!N.Eras.Contains(era)) Bad($"名仗 {w}：{n} 不在这个年代"); } foreach (var k in J.Ss(e, "no")) if (!db.Kind.ContainsKey(k)) Bad($"名仗 {w} 不许买的 {k}"); string id = J.S(e, "mapId"); if (id == null || !Skirmish.Maps.Any(m => m.Id == id)) Bad($"名仗 {w} 的地图 {id}"); }
        foreach (var m in Skirmish.Maps) if (!File_($"land/{m.File}.land")) Bad($"地图文件 {m.File}");
        Console.WriteLine($"模型引用 {models} 处，{db.Arm.Count} 种武器，{db.Veh.Count} 种车，{db.Air.Count} 种飞机，{db.Msl.Count} 种导弹，{Skirmish.Maps.Length} 张地图。断的引用：{bad}"); return bad > 0 ? 1 : 0;
    }
}
