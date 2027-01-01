using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Era.Sim.Sea;

// 海战界面上的字，不碰 Godot 的那一半，命令行里能自检。长句子在 data/sea/text_ui.json，这里管怎么拼、什么时候写哪一句
public enum Tone : byte { Plain, Good, Warn, Bad, Out }                                           // 平常、好、留神、坏、已经出局
public static class SeaTxt
{
    public static string W(string key, string alt = "") => SeaDb.Get.Word(key, alt);
    static readonly string[] Rose = ["北", "东北偏北", "东北", "东北偏东", "东", "东南偏东", "东南", "东南偏南", "南", "西南偏南", "西南", "西南偏西", "西", "西北偏西", "西北", "西北偏北"];
    public static string Rose16(float deg) => Rose[(int)MathF.Round((deg % 360 + 360) % 360 / 22.5f) % 16];
    public static string Rose8(float deg) => Rose[(int)MathF.Round((deg % 360 + 360) % 360 / 45) % 8 * 2];
    // 蒲福风级
    public static int Force(float kt) => kt < 1 ? 0 : kt < 4 ? 1 : kt < 7 ? 2 : kt < 11 ? 3 : kt < 17 ? 4 : kt < 22 ? 5 : kt < 28 ? 6 : kt < 34 ? 7 : kt < 41 ? 8 : kt < 48 ? 9 : 10;
    public static string Wind(float from, float kt) => kt < 1 ? "没有风" : $"{Rose16(from)}风 {Force(kt)} 级";
    // 战场里的风是吹去的方向（米每秒），说话说的是从哪来
    public static float From(Vector3 w) => SeaM.ToCompass(MathF.Atan2(-w.X, -w.Z)); public static float Kt(Vector3 w) => MathF.Sqrt(w.X * w.X + w.Z * w.Z) / SeaC.Knot;
    public static string Wind(Vector3 w) => Wind(From(w), Kt(w));

    public static string Num(double v) => Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture);
    static string F1(float v) => v.ToString(v < 9.95f ? "0.#" : "0", CultureInfo.InvariantCulture);
    public static string Far(float m) => m < 100 ? $"{MathF.Round(m):0} 米" : m < 3000 ? $"{MathF.Round(m / 10) * 10:0} 米" : $"{F1(m / 1000)} 公里";
    public static string Kn(float ms) => (MathF.Abs(ms) / SeaC.Knot).ToString("0.#", CultureInfo.InvariantCulture); public static string Pct(float k) => $"{MathF.Round(Math.Clamp(k, 0, 1) * 100):0}%";
    public static string Tons(float t) => t >= 9500 ? $"{F1(t / 10000)} 万吨" : $"{Num(t < 100 ? t : MathF.Round(t / 10) * 10)} 吨";
    public static string Clock(float hour, float t) { int s = (int)(hour * 3600 + t) % 86400; if (s < 0) s += 86400; return $"{s / 3600}:{s / 60 % 60:00}"; }
    public static string Mins(float sec) { int m = (int)MathF.Ceiling(MathF.Max(0, sec) / 60); return m >= 60 ? m % 60 == 0 ? $"{m / 60} 小时" : $"{m / 60} 小时 {m % 60} 分" : $"{m} 分钟"; }
    static readonly Regex Nth = new("^(.{2,}?)(?:第([一二三四五六七八九十]+|\\d+)(?:舰|号|舟|船|艇|队|组)?|([一二三四五六七八九十]+)号)$", RegexOptions.Compiled);
    // 卡片上放不下长名字：五列桨第十二舰 → 五列桨 12
    // 资料里的船名写成“中文|原文”，给人看的只要中文
    public static string Nm(string name) { if (name == null) return ""; int i = name.IndexOf('|'); if (i >= 0) name = Lang.On ? name[(i + 1)..] : name[..i]; int a = name.IndexOf('（'), z = name.LastIndexOf('）'); if (a > 0 && z > a) name = name[..a] + name[(z + 1)..]; int k = name.Length; while (k > 0 && char.IsAsciiDigit(name[k - 1])) k--; return k > 0 && k < name.Length && name[k - 1] > 0x2E80 ? name[..k] + " " + name[k..] : name; } public static string Nm(SeaShip s) { if (Lang.On) { int k = Array.IndexOf(s.T.Names, s.Name); if (k >= 0 && k < s.T.Origs.Length && s.T.Origs[k] is { Length: > 0 } o && o != s.Name) return o; } return Nm(s.Name); } // 英文界面写原文
    public static string Short(string name) { name = Nm(name); var m = Nth.Match(name ?? ""); if (!m.Success) return name ?? ""; string k = m.Groups[2].Length > 0 ? m.Groups[2].Value : m.Groups[3].Value; return m.Groups[1].Value + " " + (char.IsDigit(k[0]) ? k : Cn(k).ToString()); }
    // 飞机的短名，机群卡上用：F-14A「雄猫」战斗机 → F-14A，「山猫」HAS.2 → 山猫，零式舰上战斗机 → 零式战斗机
    // 这种飞机带着什么去打，叫什么机：挂反舰导弹的不叫鱼雷机
    static readonly string[] JobN = ["战斗机", "轰炸机", "鱼雷机", "反潜机"]; public static string Job(byte role, string name) => role is 1 or 2 && name != null && (name.Contains("导弹") || name.Contains("鲸叉")) ? "导弹机" : JobN[Math.Min(role, (byte)3)];
    public static string Craft(string n) { int p = n.IndexOf('（'); if (p > 0) n = n[..p]; int q = n.IndexOfAny(['「', '“']); if (q > 0) return n[..q]; if (q == 0) { int r = n.IndexOfAny(['」', '”']); return r > 1 ? n[1..r] : n; } return n.Replace("舰上", ""); }
    // 卡片上放不下的外国人名只留姓：奥利弗·哈泽德·佩里 → 佩里
    public static string Last(string n) { int i = n.LastIndexOf('·'); return i > 0 && i < n.Length - 1 ? n[(i + 1)..] : n; }
    public static int Cn(string s) { int n = 0, d = 0; foreach (char c in s) { if (c == '十') { n += Math.Max(1, d) * 10; d = 0; } else d = "零一二三四五六七八九".IndexOf(c); } return n + d; }
    public static string List(IEnumerable<string> a, string sep = "、") => string.Join(sep, a.Where(s => !string.IsNullOrEmpty(s)));

    // ---- 一条船现在怎么样 ----
    // 卡片上那几个字：从上往下第一个成立的。前面几种是出局，中间是要留神的，后面是平常的
    public static (string s, Tone t) Status(ShipType T, in ShipSnap a, byte fac, int tick)
    {
        bool old = SeaShop.Old(T);
        if (a.S is SState.Sunk or SState.Sinking && a.Why == Fate.Magazine) return ("炸沉", Tone.Out); if (a.S == SState.Sunk) return (a.Why switch { Fate.Capsize => "翻沉", Fate.Break => "断成两截", Fate.Fire => "烧毁", _ => "沉没" }, Tone.Out); if (a.S == SState.Scuttled) return ("自沉", Tone.Out); if (a.S == SState.Sinking) return ("正在沉", Tone.Out);
        if (a.S == SState.Fled) return ("已脱离", Tone.Out); if (a.S == SState.Struck) return (old ? "投降" : "降旗", Tone.Out); if (a.Own != fac) return ("被夺", Tone.Out);
        if (T.FireShip && a.Fire > .3f) return ("点着了", Tone.Warn); if (a.Sink > .55f || a.Flood > .45f) return ("在下沉", Tone.Bad); if (a.Fire > .15f) return ("着火", Tone.Warn);
        if (T.Air.Length > 0) { if (a.DeckHurt > .95f) return ("甲板毁了", Tone.Bad); if (a.DeckClosed || a.DeckHurt >= .55f) return ("甲板停飞", Tone.Bad); if (a.DeckHurt > .35f) return ("抢修甲板", Tone.Warn); if (a.Act != Act.Dodge) { if (a.DeckMode == 1) return ("放飞", Tone.Plain); if (a.DeckMode == 2) return ("收飞机", Tone.Plain); } }
        if (a.Act == Act.Dodge) return ("躲避", Tone.Warn); if (a.FoeDeck > 0) return ("白刃战", Tone.Warn); if (a.Smoking) return ("放烟幕", Tone.Plain); if (a.Heart < .22f) return ("快撑不住", Tone.Bad);
        if (T.Prop >= Prop.Steam && a.Engine < .08f) return ("开不动了", Tone.Bad); if (MathF.Abs(a.List) > .13f) return ("倾斜", Tone.Warn); if (a.Flood > .12f) return ("进水", Tone.Warn); if (a.Aground) return ("搁浅", Tone.Warn);
        if (a.Depth > 2) return (T.Deep > 0 && a.Depth > T.Deep * .6f ? "深潜" : "潜航", Tone.Plain); if (tick - a.FiredAt < 300 * SeaC.HZ) return ("交战", Tone.Plain);
        return (Doing1(a), Tone.Plain);
    }
    static string Doing1(in ShipSnap a) => !a.ByPlayer && a.Act is Act.Loose ? "自主" : a.Act switch { Act.Hold => "停船", Act.Go => "航行", Act.Follow => "列队", Act.Fight => "接敌", Act.Board => "靠帮", Act.Ram => "冲撞", Act.Fire => "点火冲", Act.Flee => "脱离", Act.Launch => "起降", Act.Hunt => "搜潜艇", Act.Dodge => "躲避", Act.Torp => "放鱼雷", _ => "自主" };
    // 面板里那一句：在做什么。tgt 现在盯着的船叫什么，没有就空着
    public static string Doing(ShipType T, in ShipSnap a, string tgt)
    {
        string to = string.IsNullOrEmpty(tgt) ? "" : Gap(tgt); switch (a.Act)
        {
            case Act.Hold: return W("ACT.stop", "停船"); case Act.Go: return W("ACT.move", "驶向指定位置"); case Act.Follow: return to != "" ? "跟着" + to : W("ACT.col", "随纵队前进"); case Act.Flee: return W("ACT.flee", "脱离战场"); case Act.Launch: return "占位置，起降飞机"; case Act.Dodge: return "转舵躲避"; case Act.Fire: return to != "" ? "点了火冲向" + to : "点了火冲过去";
            case Act.Board: return to != "" ? "去夺" + to : W("ACT.board", "靠帮夺船"); case Act.Ram: return to != "" ? "对准了去撞" + to : W("ACT.ram", "对准了撞过去"); case Act.Torp: return to != "" ? "冲向" + to + "放鱼雷" : W("ACT.torp", "冲过去放鱼雷"); case Act.Hunt: return W("ACT.hunt", "搜索、攻击潜艇"); case Act.Fight: return to != "" ? (a.ByPlayer ? "去打" : "在打") + to : W("ACT.engage", "靠上去对轰"); default: return to != "" ? "自己打，盯着" + to : W("ACT.free", "自主寻敌");
        }
    }
    // 面板最后一行的警告。每条船只写有的
    public static List<(string s, Tone t)> Warn(SeaShip s, in ShipSnap a, ReadOnlySpan<MastS> masts, bool hooked)
    {
        var L = new List<(string, Tone)>(); var T = s.T; int down = 0; foreach (var m in masts) if (m.Down > 0) down++;
        if (a.S is SState.Sinking) { L.Add(($"正在沉，已经沉下去 {Pct(a.Sink)}", Tone.Bad)); return L; }
        if (a.FoeDeck > 0) L.Add(($"敌人上了船，{a.FoeDeck} 人，甲板还守着 {Pct(a.OnDeck)}", Tone.Bad)); else if (hooked) L.Add(("和别的船搭在一起", Tone.Warn));
        if (a.Fire > .03f) L.Add((a.Fire > .5f ? "着火，控制不住了" : a.Fire > .15f ? "着火" : "小火，正在扑", a.Fire > .15f ? Tone.Bad : Tone.Warn)); if (a.Hot > .4f) L.Add(("火快烧到弹药库", Tone.Bad));
        if (a.Flood > .02f) L.Add(($"进水 {Pct(a.Flood)}", a.Flood > .12f ? Tone.Bad : Tone.Warn)); if (MathF.Abs(a.List) > .035f) L.Add(($"{(a.List > 0 ? "右" : "左")}倾 {MathF.Abs(a.List) * 180 / MathF.PI:0} 度", MathF.Abs(a.List) > .13f ? Tone.Bad : Tone.Warn)); if (a.Broken) L.Add(("龙骨断了", Tone.Bad));
        if (a.Aground) L.Add(("搁浅，正在退出来", Tone.Bad)); if (a.Jam) L.Add(("舵卡住了", Tone.Bad)); else if (a.RudderK < .5f) L.Add((a.RudderK < .05f ? "舵没了" : "舵打坏了", Tone.Bad));
        if (T.Prop >= Prop.Steam && a.Engine < .85f) L.Add((a.Engine < .08f ? "主机停了" : $"主机剩 {Pct(a.Engine)}", a.Engine < .5f ? Tone.Bad : Tone.Warn)); if (T.Air.Length > 0 && (a.DeckHurt > .01f || a.DeckGap > .1f))
        {
            string damage = a.DeckGap > .05f ? $"飞行甲板最大破口约 {a.DeckGap * 2:F1} 米" : "飞行甲板受冲击";
            bool stop = a.DeckClosed || a.DeckHurt >= .55f;
            L.Add((a.DeckHurt > .95f ? "飞行甲板毁了" : damage + (stop ? "，暂停起降，正在抢修" : "，正在清理抢修"), stop ? Tone.Bad : Tone.Warn));
        }
        if (down > 0) L.Add(($"断桅 {down} 根", Tone.Warn)); if (a.SailK < .6f && T.Prop is Prop.Sail or Prop.OarSail && masts.Length > 0) L.Add(($"帆剩 {Pct(a.SailK)}", Tone.Warn));
        if (T.Sub && a.Depth > 2) L.Add(($"水下 {a.Depth:0} 米{(T.Nuke ? "" : $"，电池 {Pct(a.Battery)}")}", !T.Nuke && a.Battery < .2f ? Tone.Bad : Tone.Plain)); return L;
    }
    // 从船上看，一样东西从哪边来：rel 是相对船头的角，右边为正
    public static string Side(float rel) { rel = MathF.IEEERemainder(rel, MathF.Tau); float a = MathF.Abs(rel) * 180 / MathF.PI; string lr = rel > 0 ? "右" : "左"; return a < 15 ? "正前方" : a < 75 ? lr + "前方" : a < 105 ? lr + "侧" : a < 165 ? lr + "后方" : "正后方"; }
    // 冲着自己来的鱼雷、潜艇的空气和通气管
    public static List<(string s, Tone t)> Below(SeaShip s, in ShipSnap a, in UnderSnap u)
    {
        var L = new List<(string, Tone)>(); if (a.S != SState.Ok) return L; if (u.WarnId >= 0) L.Add(($"{Side(u.WarnDir + MathF.PI - a.P.Dir)}有鱼雷，约 {Math.Max(1, (int)MathF.Round(u.WarnT))} 秒后到", Tone.Bad)); if (!s.T.Sub || s.T.Nuke) return L; if (u.Snort) L.Add(("伸着通气管充电", Tone.Plain)); else if (a.Depth > 2 && u.Air < .5f) L.Add(($"空气剩 {Pct(u.Air)}", u.Air < .2f ? Tone.Bad : Tone.Warn)); return L;
    }
    public static (string s, Tone t) Heart(float h) => h > .75f ? ("高昂", Tone.Good) : h > .5f ? ("稳固", Tone.Good) : h > .22f ? ("吃紧", Tone.Warn) : ("快撑不住", Tone.Bad);
    // 怎么没的。old 古代的说法；by 被谁夺的
    public static string Fated(SState s, Fate why, bool old, string by, bool taken) => taken ? (by == "" ? "被接舷夺下" : $"被{by}夺下") : s switch { SState.Struck or SState.Prize => old ? "投降被俘" : "降旗", SState.Fled => "脱离战场", SState.Scuttled => "自沉", SState.Ok => "仍能作战", _ => why switch { Fate.Capsize => "进水太多，翻沉", Fate.Break => "断成两截沉没", Fate.Magazine => "弹药库爆炸", Fate.Fire => "烧毁", Fate.Ram => "被撞沉", Fate.Rock => "触礁沉没", Fate.Scuttle => "自沉", Fate.Flood => "进水沉没", _ => s == SState.Sinking ? "正在沉没" : "沉没" } };
    public static string Arm(Weap w) => w switch { Weap.Gun => "火炮", Weap.Ballista => "弩炮", Weap.Arrow => "弓弩", Weap.Small => "枪弹", Weap.Ram => "撞击", Weap.Board => "接舷", Weap.Torp => "鱼雷", Weap.Mine => "水雷", Weap.Charge => "深水炸弹", Weap.Bomb => "炸弹", Weap.Missile => "导弹", Weap.Aa => "高炮", Weap.Fire => "大火", Weap.Magazine => "弹药库爆炸", Weap.Sea => "风浪和浅滩", Weap.Self => "自己凿沉", _ => "" };
    // 中文后面跟着洋文船名、数字时空一格
    public static string Gap(string s) { if (s.Length == 0) return s; static bool Far(char c) => c < 0x500 && c > ' '; if (Far(s[^1])) s += " "; return Far(s[0]) ? " " + s : s; }
    // 一处接触是靠什么知道的：最确切的那一种。Src 是记号的编号，次序和 Seen 的字一样：0 看见过 1 飞机 2 雷达 3 听音 4 电波 5 友舰 −1 不明
    public static int Src(By by) => (by & By.Eye) != 0 ? 0 : (by & By.Air) != 0 ? 1 : (by & By.Radar) != 0 ? 2 : (by & By.Sonar) != 0 ? 3 : (by & By.Esm) != 0 ? 4 : (by & By.Mate) != 0 ? 5 : -1;
    public static string Found(By by, string what) => ((by & By.Eye) != 0 ? "瞭望看见" : (by & By.Air) != 0 ? "飞机报告发现" : (by & By.Radar) != 0 ? "雷达发现" : (by & By.Sonar) != 0 ? "声呐听到" : (by & By.Esm) != 0 ? "从电波里发现" : "友舰报告发现") + Gap(what).TrimEnd();
    public static string Seen(By by) => (by & By.Eye) != 0 ? "看见" : (by & By.Air) != 0 ? "飞机报告" : (by & By.Radar) != 0 ? "雷达回波" : (by & By.Sonar) != 0 ? "听到动静" : (by & By.Esm) != 0 ? "截到电波" : (by & By.Mate) != 0 ? "友舰报告" : "不明";
    public static string SeaSkyName(Sky s) => s switch { Sky.Sun => "晴天", Sky.Clear => "晴间多云", Sky.Dull => "阴天", Sky.Mist => "薄雾", Sky.Rain => "下雨", _ => "下雪" };
    public static string FormName(SeaForm f) => f switch { SeaForm.Line => W("FORM.line.name", "一字纵列"), SeaForm.Two => W("FORM.two.name", "两路纵队"), SeaForm.Abreast => W("FORM.row.name", "横队") + "\u200b", SeaForm.Wedge => W("FORM.wedge.name", "楔形"), SeaForm.Ring => "环形", _ => "自动" };
    public static string FormTip(SeaForm f, bool old) { string k = f switch { SeaForm.Line => "line", SeaForm.Two => "two", SeaForm.Abreast => "row", SeaForm.Wedge => "wedge", _ => "" }; if (f == SeaForm.Ring) return "大舰和航母在中间，护卫舰围一圈。防飞机、防导弹、防潜艇都靠它。"; return k == "" ? "由舰队司令按船的种类定。" : old ? W($"FORM.{k}.old", W($"FORM.{k}.tip")) : W($"FORM.{k}.tip"); }
}
