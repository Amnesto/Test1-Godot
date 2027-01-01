using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Sim;

namespace Era.Bench;

// 数据里会显示给人看的中文。langtest 和 tools/lang 共用
public static class LangData
{
    public static readonly string[] Files = ["db/game.json", "sea/db.json", "sea/maps.json", "sea/text.json", "sea/text_ui.json", "land/maps.json", "land/common.json", "../phys/kinds.json", "../phys/guns.json", "../phys/weapons.json", "../phys/ammo.json", "../phys/melee.json", "../phys/armour.json", "../phys/bursts.json", "../phys/sea/gun.json", "../phys/sea/ammo.json", "../phys/sea/missile.json", "../phys/sea/torp.json", "../phys/sea/mine.json", "../phys/sea/air.json", "../phys/sea/charge.json", "../phys/sea/sensor.json", "../phys/sea/people.json"];
    static readonly string[] Skip = ["Note", ".notes", ".resolved", "$", ".src", ".note"]; static readonly char[] ListCut = ['。', '，', '、', '：', '；', '「', '」', '（', '）'];

    public static IEnumerable<(string s, string from)> All()
    {
        foreach (var f in Files)
        {
            using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Data, f))); var l = new List<(string, string)>(); Walk(d.RootElement, "", l); var n = Path.GetFileNameWithoutExtension(f);
            foreach (var (s, p) in l)
            {
                if (Skip.Any(p.Contains)) continue; int bar = s.IndexOf('|'); if (bar > 0 && !Lang.HasHan(s[(bar + 1)..])) continue; // “胜利|Victory”自带英文
                if (p.Contains(".names.")) { foreach (var q in Words(s)) yield return (q, n + ":" + p); continue; }                       // 番号按空格拆开
                if (p.EndsWith("armsT") || p.EndsWith("kitT")) { foreach (var q in s.Split(ListCut, StringSplitOptions.RemoveEmptyEntries)) if (Lang.HasHan(q)) yield return (q.Trim(), n + ":" + p); continue; } // 火炮清单按标点拆开
                yield return (s, n + ":" + p);
            }
        }
    }
    static IEnumerable<string> Words(string s) { s = Regex.Replace(s, @"(\d) (?=[一-鿿])", "$1"); foreach (var q in s.Split(' ')) if (Lang.HasHan(q)) yield return q; }
    static void Walk(JsonElement e, string p, List<(string, string)> l)
    {
        if (e.ValueKind == JsonValueKind.Object) { foreach (var q in e.EnumerateObject()) { if (Lang.HasHan(q.Name)) l.Add((q.Name, p + ".key")); Walk(q.Value, p + "." + q.Name, l); } }
        else if (e.ValueKind == JsonValueKind.Array) { foreach (var q in e.EnumerateArray()) Walk(q, p + "[]", l); }
        else if (e.ValueKind == JsonValueKind.String) { var s = e.GetString(); if (Lang.HasHan(s)) l.Add((s, p)); }
    }
}
