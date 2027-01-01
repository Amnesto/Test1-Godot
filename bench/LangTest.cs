using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Era.Sim;

namespace Era.Bench;

// 界面译文的检查：langtest。① 套格子、拆句、数字、俄文字母的规则 ② 每份译文的格子和原文对得上、没有剩中文 ③ 数据里每条中文都翻得出来
// 代码里的中文要用编译器库去找，在 tools/lang 里查
public static class LangTest
{
    static int _bad; static void Ok(bool ok, string s) { if (!ok) _bad++; Console.WriteLine((ok ? "  通过 " : "  不对 ") + s); }

    public static int Run(string[] a)
    {
        Rules(); foreach (var (k, _) in Lang.All) if (k != Lang.Zh) Tables(k); Lang.Use(Lang.Zh); Ok(Lang.T("步兵") == "步兵" && !Lang.On, "切回中文就原样显示"); Console.WriteLine(_bad == 0 ? "译文检查全部通过" : $"译文检查 {_bad} 处不对"); return _bad == 0 ? 0 : 1;
    }

    static void Rules()
    {
        Console.WriteLine("规则"); Lang.Use("xx", new Dictionary<string, string> { ["{0} 枚"] = "× {0}", ["导弹"] = "missiles", ["鱼雷"] = "torpedoes", ["{0} 人"] = "{0} {0|man|men}", ["第{0}团"] = "{0:th} Regt", ["夺下{0}"] = "take {0:the}", ["修道院山"] = "Monastery Hill", ["北村"] = "northern village", ["步兵"] = "infantry", ["{0}：{1}"] = "{0}: {1}", ["法军"] = "French", ["{0}占领{1}"] = "{0} takes {1:the}", ["装甲车"] = "armoured car", ["打垮对面{0}就赢"] = "break the enemy {0} to win" });
        foreach (var (zh, en) in new[] {
            ("步兵", "Infantry"), ("导弹 16 枚，鱼雷 4 枚", "Missiles × 16, torpedoes × 4"), ("1 人", "1 man"), ("12 人", "12 men"), ("第2团", "2nd Regt"), ("第11团", "11th Regt"), ("第23团", "23rd Regt"), ("夺下修道院山", "Take Monastery Hill"), ("夺下北村", "Take the northern village"),
            ("法军占领北村。步兵 3 人", "French takes the northern village. Infantry 3 men"), ("БТР-60ПБ 装甲车", "BTR-60PB armoured car"), ("打垮对面就赢", "Break the enemy to win"), ("abc 12", "abc 12"), ("", "") }) { var t = Lang.T(zh); Ok(t == en, $"{zh} → {t}" + (t == en ? "" : $"，应当是 {en}")); }
        Lang.Miss.Clear(); var x = Lang.T("步兵，没译过的"); Ok(x.Contains("没译过的") && x.StartsWith("Infantry") && Lang.Miss.Count == 1, "没有译文的那一段照原样显示并记下来：" + x);
    }

    static void Tables(string k)
    {
        var dir = Path.Combine(Paths.Data, "lang", k); Console.WriteLine($"译文 {k}"); int n = 0; var bad = new List<string>(); var was = new Dictionary<string, (string en, string f)>();
        foreach (var f in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            foreach (var (zh, en) in Lang.Read(f))
            {
                if (zh == "#") continue; n++; var file = Path.GetFileName(f); if (string.IsNullOrWhiteSpace(en)) { bad.Add($"{file} 空的：{zh}"); continue; } if (Lang.HasHan(en)) bad.Add($"{file} 还有中文：{en}");
                if (!Holes(en).IsSubsetOf(Holes(zh))) bad.Add($"{file} 格子对不上：{zh} → {en}"); was[zh] = (en, file);
            }
        foreach (var s in bad.Take(20)) Console.WriteLine("    " + s); Ok(n > 0 && bad.Count == 0, $"{n} 条，格子都对得上，没有剩下的中文");
        Lang.Use(k); int all = 0; var miss = new SortedSet<string>(StringComparer.Ordinal); foreach (var (s, from) in LangData.All()) { all++; if (Lang.HasHan(Lang.T(s))) miss.Add($"{from}  {s}"); }
        foreach (var s in miss.Take(20)) Console.WriteLine("    " + s); Ok(all > 5000 && miss.Count == 0, $"数据里 {all} 处中文，没有译文的 {miss.Count} 条");
    }
    static HashSet<string> Holes(string s) => Regex.Matches(s, @"\{(\d+)[^}]*\}").Select(m => m.Groups[1].Value).ToHashSet();
}
