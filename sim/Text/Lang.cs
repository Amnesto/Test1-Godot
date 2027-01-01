using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Era.Sim;

// 界面语言。源代码和数据都写中文，显示到屏幕的那一刻才换：T(中文) 给出当前语言的说法，中文档原样返回，所以套几层都没关系。
// 译文在 data/lang/<语言>/*.json，一行一条 "中文": "译文"。写法：
//   {0} {1}…        中文里会变的部分（数字、名字、另一句话），译文里可以换次序。这些部分自己也会再译一遍
//   {0|man|men}     前一格是 1 用前一个词，否则用后一个
//   {0:th}          序数：1st 2nd 3rd；中文数字也认
//   {0:the}         前面要不要 the 看里面是什么：地名人名不加，普通词加
//   小写开头        普通词一律小写，放在句首时自动大写；专有名词自己写成大写
//   "#": "…"        文件里有这一条：整个文件的格子只认数字（兵种表、舰船表这类资料里的“第 {0} 团”），不会把别的字套进去
// 查不到整句就按换行、句号、逗号、顿号、空格拆开分别查，相邻几段能合起来查到的优先。还是没有就原样留着，记在 Miss 里。
// 没有汉字的俄文型号直接转成拉丁字母。工具和检查见 tools/lang
public static class Lang
{
    public const string Zh = "zh"; public static readonly (string k, string n)[] All = [(Zh, "中文"), ("en", "English")];
    public static string Now { get; private set; } = Zh; public static bool On { get; private set; }
    public static readonly HashSet<string> Miss = []; // 没有译文的片段

    sealed class Tpl { public string[] Lit; public int[] Hole; public string En; public int Weight; }   // 中文切成 Lit[0] 格 Lit[1] 格 … Lit[n]；Hole[i] 是第 i 格的编号
    static readonly Dictionary<string, string> _ex = [], _top = []; static readonly Dictionary<string, Tpl> _num = []; static readonly Dictionary<int, List<(Tpl t, string key)>> _idx = []; static readonly Dictionary<string, (string t, bool ok)> _tr = [];
    const char N = '\u0001', Dot = '\u0002'; // N：一个数字；Dot：这里起新的一句

    public static void Use(string lang)
    {
        if (lang == Now) return; Clear(); Now = lang; On = false; if (lang == Zh) return;
        var dir = Path.Combine(Paths.Data, "lang", lang); if (!Directory.Exists(dir)) { Now = Zh; return; }
        foreach (var f in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal)) { var d = Read(f); bool num = d.Remove("#"); foreach (var p in d) Put(p.Key, p.Value, num); } foreach (var (zh, en, num) in _half.ToArray()) if (!_ex.ContainsKey(zh) && !_num.ContainsKey(Regex.Replace(zh, @"\{\d+\}", N.ToString()))) Put(zh, en, num); On = true;
    }
    public static IEnumerable<(string zh, string en)> Seen => _top.Select(p => (p.Key, p.Value)); // 译过的每一句，测试时倒出来通读
    static readonly List<(string zh, string en, bool num)> _half = []; static void Clear() { _half.Clear(); _told.Clear(); _try = 0; _ex.Clear(); _top.Clear(); _num.Clear(); _idx.Clear(); _tr.Clear(); Miss.Clear(); }
    public static Dictionary<string, string> Read(string file) => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file), new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    // 测试用：直接给一份译文
    public static void Use(string lang, IEnumerable<KeyValuePair<string, string>> d) { Clear(); Now = lang; foreach (var p in d) Put(p.Key, p.Value, false); On = true; }

    static void Put(string zh, string en, bool num)
    {
        // “1234 型小型导弹舰（纳努契卡级）”有的地方只写括号前面
        int cut = zh.LastIndexOf('（'), r = en?.LastIndexOf(" (") ?? -1; if (cut > 1 && r > 1 && zh[^1] == '）' && en[^1] == ')') _half.Add((zh[..cut].Trim(), en[..r], num));
        if (string.IsNullOrEmpty(en)) return; var (a, b) = Bare(zh); var tail = zh[b..]; zh = zh[a..b]; en = Chop(en); if (tail.Contains('！') || tail.Contains('？')) en = en.TrimEnd('!', '?');
        if (!zh.Contains('{')) { _ex[zh] = en;  return; }
        var lit = new List<string>(); var hole = new List<int>(); int from = 0;
        for (int i = 0; i < zh.Length; i++) if (zh[i] == '{') { int e = zh.IndexOf('}', i); if (e < 0) break; lit.Add(zh[from..i]); hole.Add(int.Parse(zh[(i + 1)..e])); from = e + 1; i = e; }
        lit.Add(zh[from..]); var t = new Tpl { Lit = [.. lit], Hole = [.. hole], En = en, Weight = lit.Sum(s => s.Count(c => !char.IsWhiteSpace(c))) };
        _num[string.Join(N, lit)] = t; if (num) return; var key = lit.OrderByDescending(s => s.Count(Han)).ThenByDescending(s => s.Length).First(); if (!key.Any(Han)) return; int h = First(key); (_idx.TryGetValue(key[h], out var l) ? l : _idx[key[h]] = []).Add((t, key));
    }
    static int First(string s) { for (int i = 0; i < s.Length; i++) if (Han(s[i])) return i; return -1; }

    public static bool Han(char c) => c is >= '\u4e00' and <= '\u9fff' or >= '\u3400' and <= '\u4dbf'; public static bool HasHan(string s) { foreach (char c in s) if (Han(c)) return true; return false; }
    static bool Wide(string s) { foreach (char c in s) if (c >= '\u3000' || Rus(c)) return true; return false; }
    // 俄文型号转成拉丁字母：БТР-60ПБ → BTR-60PB
    static bool Rus(char c) => c is >= '\u0400' and <= '\u04ff'; const string Ru = "АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯЁІЇЄҐ"; static readonly string[] La = "A B V G D E Zh Z I Y K L M N O P R S T U F Kh Ts Ch Sh Shch _ Y _ E Yu Ya Yo I Yi Ye G".Split(' ');
    static string Abc(char c) { int i = Ru.IndexOf(char.ToUpperInvariant(c)); if (i < 0) return c.ToString(); var s = La[i]; return s == "_" ? "" : char.IsLower(c) ? s.ToLowerInvariant() : s; }

    public static string T(string s)
    {
        if (!On || string.IsNullOrEmpty(s) || !Wide(s)) return s;
        lock (_top) { if (_top.TryGetValue(s, out var r)) return r; if (_top.Count > 30000) _top.Clear(); if (_tr.Count > 60000) _tr.Clear(); return _top[s] = Cap(Tr(s, 0).t); }
    }

    // ---- 翻一段 ----
    static int _try; static readonly HashSet<string> _told = []; // _try：正在试着套格子，翻不出来不算缺；_told：缺的已经记过
    static (string t, bool ok) Tr(string s, int deep)
    {
        if (!HasHan(s)) return (Marks(s), true); if (_tr.TryGetValue(s, out var r) && (r.ok || _try > 0 || _told.Contains(s))) return r; if (deep > 12) return (s, false); var (a, b) = Bare(s);
        if (a > 0 || b < s.Length) { var (t, ok) = Tr(s[a..b], deep + 1); r = (Marks(s[..a]) + t + Marks(s[b..]), ok); }
        else if ((Whole(s, deep) ?? Label(s, deep) ?? Tail(s, deep)) is { } w) r = (w, true); else r = Split(s, deep);
        if (_try == 0 && !r.ok) _told.Add(s); return _tr[s] = r;
    }
    // “布雷：一路走一路布水雷，再按停下”：冒号后面整段有译文就不从逗号拆
    static string Label(string s, int deep)
    {
        int c = s.IndexOf('：'); if (c < 1 || c > 16 || c > s.Length - 2 || s.IndexOfAny(Stop, 0, c) >= 0) return null; if (Whole(s[(c + 1)..].Trim(), deep + 1) is not { } w) return null; _try++; var (t, ok) = Tr(s[..c], deep + 1); _try--; return ok ? t + ": " + w : null;
    }
    // “6 磅反坦克炮2”：名字后面贴着编号
    static string Tail(string s, int deep)
    {
        int i = s.Length; while (i > 0 && char.IsAsciiDigit(s[i - 1])) i--; if (i == s.Length || i < 2 || !Han(s[i - 1]) || s.IndexOfAny(Stop) >= 0) return null; _try++; var (t, ok) = Tr(s[..i], deep + 1); _try--; return ok ? t + " " + s[i..] : null;
    }
    static string Whole(string s, int deep)
    {
        if (_ex.TryGetValue(s, out var e)) return e; var k = Skel(s, out var ns); if (ns.Count > 0 && _num.TryGetValue(k, out var t) && ns.Count == t.Hole.Length) return Fill(t, ns); if (Count(s) is > 0 and var c) return c.ToString();
        List<Tpl> can = null; for (int i = 0; i < s.Length; i++) if (_idx.TryGetValue(s[i], out var l)) foreach (var (q, key) in l) { int h = First(key); if (i >= h && string.CompareOrdinal(s, i - h, key, 0, key.Length) == 0 && (can == null || !can.Contains(q)) && s.StartsWith(q.Lit[0], StringComparison.Ordinal) && s.EndsWith(q.Lit[^1], StringComparison.Ordinal)) (can ??= []).Add(q); }
        if (can == null) return null; can.Sort((x, y) => y.Weight != x.Weight ? y.Weight - x.Weight : x.Hole.Length - y.Hole.Length); foreach (var q in can) if (Match(q, s, deep) is { } m) return m; return null;
    }
    // 格子里不能跨行跨句；每一格都得翻得出来。一种断法不行就往后挪一处再试。字少的模板（“{0} 枚”）格子里也不能有逗号冒号，免得把前一项吞进来
    static string Match(Tpl q, string s, int deep)
    {
        int end = s.Length - q.Lit[^1].Length; if (q.Lit[0].Length > end) return null; var g = new string[q.Hole.Length]; int left = 40; _try++; bool ok = Put(1, q.Lit[0].Length); _try--; return ok ? Fill(q, [.. g]) : null;
        bool Hole(int i, int a, int b)
        {
            if (b < a || left-- <= 0) return false; var h = s[a..b]; if (h.IndexOfAny(Hard) >= 0 || (q.Weight < 5 && h.IndexOfAny(Soft) >= 0 || q.Weight < 3 && h.Trim().Contains(' ')) && !_ex.ContainsKey(h) && !_num.ContainsKey(Skel(h, out _)) && (h.IndexOfAny(Soft) >= 0 || Whole(h.Trim(), deep + 1) == null)) return false; var (t, k) = Tr(h, deep + 1); if (k) g[i] = t; return k;
        }
        bool Put(int i, int a)
        {
            if (i == q.Lit.Length - 1) return Hole(i - 1, a, end); if (q.Lit[i] == "") { int e = NumEnd(s, a); return e <= end && Hole(i - 1, a, e) && Put(i + 1, e); }
            for (int b = s.IndexOf(q.Lit[i], a, StringComparison.Ordinal); b >= 0 && b + q.Lit[i].Length <= end; b = s.IndexOf(q.Lit[i], b + 1, StringComparison.Ordinal)) if (Hole(i - 1, a, b) && Put(i + 1, b + q.Lit[i].Length)) return true; return false;
        }
    }
    static int NumEnd(string s, int i) { while (i < s.Length && (char.IsAsciiDigit(s[i]) || s[i] is '.' or ',')) i++; return i; }
    static readonly char[] Stop = ['，', '；', '。', '：', '\n', '[', ']'];
    static readonly char[] Hard = ['\n', '。', '　', '[', ']'], Soft = ['，', '；', '：', '（', '）', '、'];

    static string Fill(Tpl q, List<string> g)
    {
        if (!q.En.Contains('{')) return q.En; string V(int n) { for (int i = 0; i < q.Hole.Length; i++) if (q.Hole[i] == n) return g[i].Trim(); return ""; }
        var b = new StringBuilder(); for (int i = 0; i < q.En.Length; i++)
        {
            int e; if (q.En[i] != '{' || (e = q.En.IndexOf('}', i)) < 0) { b.Append(q.En[i]); continue; } var c = q.En[(i + 1)..e]; i = e; int p = c.IndexOfAny(['|', ':']); var v = V(int.Parse(p < 0 ? c : c[..p]));
            if (p < 0) b.Append(v); else if (c[p] == '|') { var w = c[(p + 1)..].Split('|'); b.Append(v.Trim() is "1" or "one" or "One" ? w[0] : w[^1]); } else b.Append(c[(p + 1)..] == "the" ? The(v) : Th(v));
        }
        if (g.Contains("")) { b.Replace("  ", " "); b.Replace(" ,", ","); } return b.ToString();
    }
    static readonly string[] NoThe = ["village", "town", "church", "farm", "chapel", "churchyard", "convent", "manor", "district"];
    static string The(string v)
    {
        if (v == "" || v.StartsWith("the ") || v.StartsWith("The ")) return v; if (!char.IsUpper(v[0])) return "the " + v; var w = v[(v.LastIndexOf(' ') + 1)..];
        return char.IsLower(w[0]) && !NoThe.Contains(w) || w is "Heights" or "Gate" ? "the " + v : v;
    }
    static string Th(string v) => int.TryParse(v, out int n) ? n + (n / 10 % 10 == 1 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" }) : v;

    // ---- 拆开翻 ----
    static readonly string[] Cuts = ["\n", "[", "。", "　", "；", "！？", "，", "：", "（）", "「」“”《》『』", "、", "／/|", "·—－→", "＋+×", " ", "-"];
    static (string t, bool ok) Split(string s, int deep)
    {
        foreach (var cut in Cuts)
        {
            var p = Parts(s, cut); if (p == null) continue; var b = new StringBuilder(); bool all = true;
            for (int i = 0; i < p.Count;) // 全角空格隔开的是两件事，英文里换成圆点
            {
                if (p[i].sep) { b.Append(p[i].s == "　" && i > 0 && i < p.Count - 1 && !p[i + 1].sep && !p[i - 1].sep ? " · " : Sep(p[i].s)); i++; continue; } int j = p.Count - 1; string got = null;
                if (p.Count < 24) for (; j > i; j--) { if (p[j].sep) continue; var (x, y) = (p[i].at, p[j].at + p[j].s.Length); if (Whole(s[x..y].Trim(), deep + 1) is { } w) { got = w; break; } }
                if (got == null) { j = i; var (t, ok) = Tr(p[i].s, deep + 1); got = t; all &= ok; } b.Append(got); i = j + 1;
            }
            return (Tidy(b), all);
        }
        if (_try == 0) Miss.Add(s); return (s, false);
    }
    static List<(string s, bool sep, int at)> Parts(string s, string cut)
    {
        List<(string, bool, int)> p = null; int from = 0; void Add(int a, int b, bool sep) { if (b > a) p.Add((s[a..b], sep, a)); }
        for (int i = 0; i < s.Length; i++)
        {
            int n = 0; if (cut == "[") { if (s[i] == '[') { int e = s.IndexOf(']', i); if (e > 0 && !HasHan(s[i..e])) n = e - i + 1; } } else if (cut.Contains(s[i])) n = 1; if (n == 0) continue;
            p ??= []; Add(from, i, false); p.Add((s.Substring(i, n), true, i)); i += n - 1; from = i + 1;
        }
        if (p == null) return null; Add(from, s.Length, false); return p;
    }
    static string Sep(string s) => s.Length > 1 ? s : s[0] switch { '。' => "." + Dot + " ", '；' => "; ", '！' => "!" + Dot + " ", '？' => "?" + Dot + " ", '，' or '、' => ", ", '：' => ": ", '（' => " (", '）' => ") ", '「' or '“' or '《' or '『' => " “", '」' or '”' or '》' or '』' => "” ", '／' => "/", '－' => "-", '＋' => "+", '　' => " ", '·' => " · ", '\n' => "\n" + Dot, _ => s };
    static string Marks(string s) { if (!Wide(s) && !s.Contains('\n') && !s.Contains('“') && !s.Contains('”')) return s; var b = new StringBuilder(); foreach (char c in s) b.Append(Rus(c) ? Abc(c) : c is '·' ? "·" : Sep(c.ToString())); return Tidy(b); }
    static string Tidy(StringBuilder b)
    {
        var r = new StringBuilder(b.Length); foreach (char c in b.ToString()) { if (c is ' ' && r.Length > 0 && (r[^1] is ' ' or '(' or '“' or '\n' || r[^1] == Dot && r.Length > 1 && r[^2] == '\n')) continue; if (c is ')' or ',' or '.' or ';' or ':' or '”' or '\n' && r.Length > 0 && r[^1] == ' ') while (r.Length > 0 && r[^1] == ' ') r.Length--; r.Append(c); }
        return r.ToString();
    }

    // 句首大写。Dot 是拆句时留下的记号
    static string Cap(string s)
    {
        var b = new StringBuilder(s.Length); bool start = true; for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; if (c == Dot) { start = true; continue; } if (c == '[') { int e = s.IndexOf(']', i); if (e > 0) { b.Append(s, i, e - i + 1); i = e; continue; } }
            if (start && char.IsLetterOrDigit(c)) { if (char.IsLower(c) && !(c == 'c' && i + 1 < s.Length && s[i + 1] == '.')) c = char.ToUpperInvariant(c); start = false; } b.Append(c);
        }
        int z = b.Length; while (z > 0 && b[z - 1] == ' ') z--; int q = 0; while (q < z && b[q] == ' ') q++; return b.ToString(q, z - q);
    }

    // ---- 小件 ----
    // 去掉两头的标点和空格
    static (int a, int b) Bare(string s) { int a = 0, b = s.Length; while (a < b && Edge(s[a])) a++; while (b > a && Edge(s[b - 1])) b--; return (a, b); }
    static bool Edge(char c) => c is '。' or '，' or '；' or '、' or '：' or ' ' or '　' or '\n' or '！' or '？' or '·' or '★' or '▲' or '●';
    static string Chop(string s) { s = s.Trim(); return s.EndsWith('.') && !s.EndsWith("..") && !(s.Length > 2 && s[^3] == '.') ? s[..^1] : s.TrimEnd(',', ';', ':'); }
    static string Skel(string s, out List<string> ns)
    {
        ns = []; StringBuilder b = null; int from = 0; for (int i = 0; i < s.Length; i++) if (char.IsAsciiDigit(s[i])) { int e = NumEnd(s, i); while (e > i + 1 && s[e - 1] is '.' or ',') e--; b ??= new(); b.Append(s, from, i - from).Append(N); ns.Add(s[i..e]); from = e; i = e - 1; }
        return b == null ? s : b.Append(s, from, s.Length - from).ToString();
    }
    const string Cn = "零一二三四五六七八九"; static int Count(string s) { if (s.Length > 4) return 0; int v = 0, d = 0; foreach (char c in s) { int k = Cn.IndexOf(c); if (c == '两') k = 2; if (c == '十') { v += Math.Max(1, d) * 10; d = 0; } else if (c == '百') { v += Math.Max(1, d) * 100; d = 0; } else if (k >= 0) { if (d > 0) return 0; d = k; } else return 0; } return v + d; }
}
