using System.Linq;
using System.Text.RegularExpressions;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 界面语言的开关。游戏里的字全写中文；Godot 的控件在显示的那一刻来这里问译文，控件的 Text 读出来仍是中文。
// 手画的字（DrawString）、按字宽算大小的地方，要自己先过一遍 Lang.T
public sealed partial class Tongue : Translation
{
    static Tongue _on;
    public override StringName _GetMessage(StringName src, StringName context) => Lang.T(src.ToString());

    public static void Set(string lang, Window w)
    {
        Lang.Use(lang); Txt.Forget(); Look.Fonts(Lang.On); if (_on != null) { TranslationServer.RemoveTranslation(_on); _on = null; }
        if (Lang.On) { _on = new Tongue { Locale = Lang.Now }; TranslationServer.AddTranslation(_on); } TranslationServer.SetLocale(Lang.On ? Lang.Now : "zh_CN"); w.Title = "千年战阵";
    }

    // 测试时报出没有译文的字；给了 words=文件 就把显示过的每一句和译文倒出来，供人通读
    public static void Report(Main m)
    {
        if (!Lang.On || m == null) return; if (Lang.Miss.Count > 0) GD.Print($"缺译文 {Lang.Miss.Count} 条：{string.Join(" ｜ ", Lang.Miss)}"); if (!m.Args.TryGetValue("words", out var f)) return;
        System.IO.File.WriteAllLines(f, Lang.Seen.OrderBy(p => p.zh, System.StringComparer.Ordinal).Select(p => p.zh.Replace("\n", "\\n") + "\t" + p.en.Replace("\n", "\\n")));
    }

    // 英文的部队名缩到卡片上写得下：54th Line, 1st Bn → 1/54th Line
    static readonly (Regex, string)[] Cut = [(new(@"^(?:the |captured )", RegexOptions.IgnoreCase), ""), (new(@"^(.+?),? (\d+)(?:st|nd|rd|th) (?:Bn|Battalion)$"), "$2/$1"), (new("[“”]"), ""), (new(@"\bRegiment\b"), "Regt"), (new(@"\bBattalion\b"), "Bn"), (new(@"\bBattery\b"), "Bty"), (new(@"\bBrigade\b"), "Bde"), (new(@"\bDivision(al)?\b"), "Div"), (new(@"\bCompany\b"), "Coy"), (new(@"\bPlatoon\b"), "Plt"), (new(@"\bSquadron\b"), "Sqn"), (new(@"\bInfantry\b"), "Inf"), (new(@"\bCavalry\b"), "Cav"), (new(@"\bArtillery\b"), "Arty"), (new(@"\bGrenadiers?\b"), "Gren"), (new(@"\bGuards\b"), "Gds")];
    public static string Short(string zh) { var s = Lang.T(zh); foreach (var (r, t) in Cut) s = r.Replace(s, t); return s.Length > 0 && char.IsLower(s[0]) ? char.ToUpperInvariant(s[0]) + s[1..] : s; }
    // 搜索框：中文和眼前的译文都能搜
    public static bool Has(string zh, string q) => zh != null && (zh.Contains(q, System.StringComparison.OrdinalIgnoreCase) || Lang.On && Lang.T(zh).Contains(q, System.StringComparison.OrdinalIgnoreCase));
    // 提示框不会自己折行，按宽度折好：中文按字数，英文按词
    public static string Wrap(string s, int w)
    {
        if (string.IsNullOrEmpty(s)) return ""; var o = new System.Text.StringBuilder(); if (!Lang.On) { for (int i = 0; i < s.Length; i++) { if (i > 0 && i % w == 0) o.Append('\n'); o.Append(s[i]); } return o.ToString(); }
        int n = 0; foreach (var p in Lang.T(s).Split(' ')) { if (n > 0 && n + 1 + p.Length > w * 2) { o.Append('\n'); n = 0; } else if (n > 0) { o.Append(' '); n++; } o.Append(p); n += p.Length; } return o.ToString();
    }
    // 一小段字不许拆成两行
    public static string Stick(string s) => Lang.On ? Lang.T(s).Replace(' ', '\u00a0') : string.Join('\u2060', s.ToCharArray());
}
