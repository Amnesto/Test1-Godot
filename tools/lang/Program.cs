using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Bench;
using Era.Sim;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// 界面译文的工具。在工程根目录运行：
//   dotnet run --project tools/lang -- check [en]             还有哪些中文没有译文。全都有返回 0，否则返回 1
//   dotnet run --project tools/lang -- missing 文件 [en]       把缺的写成表：编号 <Tab> 出处 <Tab> 中文
//   dotnet run --project tools/lang -- merge 表 译文 目标json  译文每行“编号 <Tab> 英文”，核对过格子再并进 data/lang/en/目标json
//   dotnet run --project tools/lang -- try en 中文…            看一句话会翻成什么
//   dotnet run --project tools/lang -- dump en 文件            数据里每条中文和它现在的英文，给人通读用
static class Program
{
    static readonly Regex Num = new(@"\d+(?:[.,]\d+)*|(?<=第?)[一二三四五六七八九十]+(?=[号船舰舟条艘]$)");
    sealed class Item { public string Key, From; public int N; public HashSet<string> Raw = []; }

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; var cmd = a.Length > 0 ? a[0] : "check"; string A(int i, string d) => a.Length > i ? a[i] : d;
        switch (cmd)
        {
            case "check": { var m = Missing(A(1, "en")); foreach (var g in m.GroupBy(x => x.From.Split(':')[0]).OrderByDescending(g => g.Count())) Console.WriteLine($"{g.Count(),6}  {g.Key}   {string.Join(" ｜ ", g.Take(3).Select(x => x.Key.Replace("\n", "\\n")))}"); Console.WriteLine($"缺 {m.Count} 条，{m.Sum(x => x.Key.Length)} 字"); return m.Count == 0 ? 0 : 1; }
            case "missing": { var m = Missing(A(2, "en")); File.WriteAllLines(a[1], m.Select((x, i) => $"{i}\t{x.From}\t{x.Key.Replace("\n", "\\n")}")); Console.WriteLine($"{m.Count} 条，{m.Sum(x => x.Key.Length)} 字"); return 0; }
            case "merge": return Merge(a[1], a[2], a[3], A(4, "en"));
            case "try": Lang.Use(a[1]); foreach (var s in a.Skip(2)) Console.WriteLine(s + "  →  " + Lang.T(s)); return 0;
            case "dump": Lang.Use(a[1]); File.WriteAllLines(a[2], LangData.All().Concat(Code()).Select(x => $"{x.from}\t{x.s.Replace("\n", "\\n")}\t{Lang.T(Sample(x.s)).Replace("\n", "\\n")}").Distinct()); return 0;
        }
        Console.WriteLine("check | missing | merge | try | dump"); return 2;
    }
    // 格子里先填上 7，看整句能不能翻出来
    static string Sample(string s) => Regex.Replace(s, @"\{\d+\}", "7");

    static List<Item> Missing(string lang)
    {
        Lang.Use(lang); var R = new Dictionary<string, Item>(); var skel = new Dictionary<string, HashSet<string>>(); var all = new List<(string s, string from, bool code)>();
        foreach (var (s, from) in LangData.All()) all.Add((s, from, false)); foreach (var (s, from) in Code()) all.Add((s, from, true));
        foreach (var (s, _, code) in all) if (!code) { var k = Num.Replace(s, "#"); (skel.TryGetValue(k, out var h) ? h : skel[k] = []).Add(s); }
        foreach (var (s0, from, code) in all)
        {
            var s = Trim(s0); if (!Lang.HasHan(s) || !Lang.HasHan(Lang.T(Sample(s)))) continue; if (!code && skel[Num.Replace(s0, "#")].Count > 1) { int i = 0; s = Num.Replace(s, _ => "{" + i++ + "}"); }
            if (!R.TryGetValue(s, out var it)) R[s] = it = new Item { Key = s, From = from }; it.N++; it.Raw.Add(s0);
        }
        return [.. R.Values];
    }
    static string Trim(string s) => s.Trim(' ', '　', '\n', '。', '，', '；', '、', '：', '！', '？', '·');

    // ---- 源代码 ----
    static IEnumerable<(string s, string from)> Code()
    {
        var top = Path.GetDirectoryName(Path.GetFullPath(Paths.Data)); // 代码就在 data 旁边
        foreach (var f in new[] { "src", "sim" }.SelectMany(d => Directory.GetFiles(Path.Combine(top, d), "*.cs", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.Ordinal))
        {
            var n = Path.GetRelativePath(top, f).Replace('\\', '/'); if (n.Contains("/Dev/") || n.Contains("/obj/") || n.Contains("/Stub/") || n.EndsWith("Text/Lang.cs")) continue;
            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(f)).GetRoot(); var got = new List<(string, string)>();
            foreach (var x in root.DescendantNodes(q => !Inner(q)).OfType<ExpressionSyntax>().Where(Top))
            {
                if (Internal(x)) continue; foreach (var s in Texts(x)) if (Lang.HasHan(s) && !Rx.IsMatch(s)) got.Add((s, n + ":" + (x.GetLocation().GetLineSpan().StartLinePosition.Line + 1)));
            }
            foreach (var g in got) yield return g;
        }
    }
    static bool Inner(SyntaxNode q) => false; static readonly Regex Rx = new(@"\\d|\(\?|\$\d|\)\$|^\^|[\u4e00-\u9fff]\$$|^\[|/ Language"); // 正则表达式和它的替换串只用来认中文
    static bool IsText(SyntaxNode x) => x is InterpolatedStringExpressionSyntax || x is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression);
    static bool IsAdd(SyntaxNode x) => x is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression) && Flat(b).Any(IsText);
    // 一串加号只取最外面那一层；插值里嵌的字符串自己另算一条
    static bool Top(ExpressionSyntax x) { if (!IsText(x) && !IsAdd(x)) return false; var p = x.Parent; while (p is ParenthesizedExpressionSyntax) p = p.Parent; return !(p is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression) && IsAdd(b)); }
    static IEnumerable<ExpressionSyntax> Flat(ExpressionSyntax x) { if (x is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression)) return Flat(b.Left).Concat(Flat(b.Right)); return [x]; }
    static IEnumerable<string> Texts(ExpressionSyntax x)
    {
        var b = new StringBuilder(); int n = 0; var sub = new List<string>();
        foreach (var q in Flat(x))
            if (q is LiteralExpressionSyntax l && l.Token.Value is string s) b.Append(s);
            else if (q is InterpolatedStringExpressionSyntax i) foreach (var c in i.Contents) { if (c is InterpolatedStringTextSyntax t) b.Append(t.TextToken.ValueText); else b.Append("{" + n++ + "}"); }
            else b.Append("{" + n++ + "}");
        var all = b.ToString(); foreach (var line in all.Split('\n')) { int k = 0; var t = Regex.Replace(Trim(line), @"\{\d+\}", _ => "{" + k++ + "}"); if (Lang.HasHan(t)) yield return t; } // 换行两边分开翻
    }
    // 报错、日志、比较、分支标签、字典键用的字符串不上屏幕
    static bool Internal(ExpressionSyntax x)
    {
        for (SyntaxNode p = x.Parent, c = x; p != null; c = p, p = p.Parent)
            switch (p)
            {
                case ThrowStatementSyntax or ThrowExpressionSyntax or AttributeSyntax or CaseSwitchLabelSyntax or ConstantPatternSyntax: return true;
                case BinaryExpressionSyntax b when b.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression: return true;
                case ObjectCreationExpressionSyntax o when o.Type.ToString().EndsWith("Exception") || o.Type.ToString() is "Regex": return true;
                case InvocationExpressionSyntax v: { var s = v.Expression.ToString(); if (s.StartsWith("GD.P") || s.StartsWith("Console.") || s.StartsWith("Debug.") || s.EndsWith(".StartsWith") || s.EndsWith(".EndsWith") || s.EndsWith(".Contains") || s.EndsWith(".IndexOf") || s.EndsWith(".Replace") || s.EndsWith("Bad") || s.EndsWith("Fail") || s.EndsWith("Log")) return true; break; }
                case StatementSyntax or MemberDeclarationSyntax: return false;
            }
        return false;
    }

    // ---- 合并 ----
    static int Merge(string table, string done, string json, string lang)
    {
        var T = File.ReadAllLines(table).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => p[2].Replace("\\n", "\n")); var dir = Path.Combine(Paths.Data, "lang", lang); Directory.CreateDirectory(dir); var file = Path.Combine(dir, json);
        var D = File.Exists(file) ? Lang.Read(file) : []; int ok = 0, bad = 0; void Bad(string s) { if (bad++ < 30) Console.WriteLine("不收 " + s); }
        foreach (var l in File.ReadAllLines(done))
        {
            if (l.Trim() == "") continue; int i = l.IndexOf('\t'); if (i < 0) { Bad("没有 Tab：" + l); continue; } var id = l[..i].Trim(); var en = l[(i + 1)..].Trim().Replace("\\n", "\n"); if (!T.TryGetValue(id, out var zh)) { Bad("没有这个编号：" + l); continue; }
            if (en == "") { Bad($"空的：{zh}"); continue; } if (Lang.HasHan(en)) { Bad($"还有中文：{zh} → {en}"); continue; }
            var h0 = Regex.Matches(zh, @"\{(\d+)\}").Select(m => m.Groups[1].Value).ToHashSet(); var h1 = Regex.Matches(en, @"\{(\d+)[^}]*\}").Select(m => m.Groups[1].Value).ToHashSet(); if (!h1.IsSubsetOf(h0)) { Bad($"格子对不上：{zh} → {en}"); continue; }
            if (!h0.SetEquals(h1)) Console.WriteLine($"少了格子：{zh} → {en}"); D[zh] = en; ok++;
        }
        Save(file, D); Console.WriteLine($"收下 {ok} 条，不收 {bad} 条，{json} 现有 {D.Count} 条"); return bad;
    }
    static void Save(string file, Dictionary<string, string> d)
    {
        var o = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }; File.WriteAllText(file, "{\n" + string.Join(",\n", d.Select(p => JsonSerializer.Serialize(p.Key, o) + ": " + JsonSerializer.Serialize(p.Value, o))) + "\n}\n", new UTF8Encoding(false));
    }
}
