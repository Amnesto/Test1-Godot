using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Era.Sim;
using Era.View;
using Godot;
using Unit = Era.Sim.Unit;

namespace Era.Ui;

// 界面上的字：名字、状态、介绍、数值条。只读兵种表和快照，不碰模拟
public static class Txt
{
    static GameDb Db => GameDb.Get;
    public static readonly string[] Ground = ["空地", "树林", "灌木", "浅水", "深水", "沼泽", "道路", "桥", "房屋", "矮墙", "乱石坡", "院落", "冰面", "水田", "疏林", "工事"], Floor = ["一层", "二层", "三层", "四层", "五层", "六层", "七层", "八层"], Side3 = ["正面", "侧翼", "背后"];
    // 士气为什么掉，和 Why 同序。后一份是近现代小队的说法，空的用前一份
    static readonly string[] WhyA = ["正面中弹", "挨炮击", "白刃伤亡", "遭践踏碾压", "侧翼挨打", "背后挨打", "受冲锋冲击", "冲阵受挫", "敌骑逼近", "寡不敌众", "友军溃退", "将军阵亡", "被火烧", "高爆弹轰击", "战马怕象", "战象发狂", "近卫军退了", "敌人援军到了", "子弹打光", "被压得抬不起头", "坦克被打掉"], WhyM = ["伤亡", "", "", "", "", "", "", "", "", "", "旁边的班退了", "连长阵亡"];
    public static string Reason(int w, bool modern) => w < 0 || w >= WhyA.Length ? "" : modern && w < WhyM.Length && WhyM[w] != "" ? WhyM[w] : WhyA[w];
    public static string Mood(float m) => m > 75 ? "高昂" : m > 62 ? "稳固" : m > 34 ? "吃紧" : "动摇";
    public static string Qty(Kind K) => K.Cls == Cls.Air ? "架" : K.Cls == Cls.Veh ? "辆" : K.Big == BigK.Elephant ? "头" : K.Big == BigK.Chariot ? "辆" : "人";
    public static string FormName(Form f, Kind K) => f switch { Form.Line => K.Wall ? "盾墙" : K.Spear ? "矛阵" : "横队", Form.Column => "纵队", Form.Square => "方阵", Form.Skirm => "散兵", Form.Garrison => "据守", Form.Battery => "放列", _ => "" };
    public static string Sec(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

    // 兵种大类。近现代：步兵 机枪和迫击炮 火炮 战车 直升机 空军 连部；以前：步兵 骑兵 炮兵 将军。战车后面跟一个看不见的字符，好和古代的战车分开翻译
    public static string Class(Kind K) => K.Modern ? K.Hel ? "hel" : K.Cls == Cls.Art ? K.Mg || K.Mo || K.Ags || K.Msl != null ? "wpn" : "art" : K.Cls switch { Cls.Veh => "veh", Cls.Air => "air", Cls.Gen => "gen", _ => "inf" } : K.Cls switch { Cls.Cav => "cav", Cls.Art => "art", Cls.Gen => "gen", _ => "inf" };
    public static readonly (string k, string n)[] ClassesOld = [("inf", "步兵"), ("cav", "骑兵"), ("art", "炮兵"), ("gen", "将军")], ClassesNew = [("inf", "步兵"), ("wpn", "机枪和迫击炮"), ("art", "火炮"), ("veh", "战车\u200b"), ("hel", "直升机"), ("air", "空军"), ("gen", "连部")];
    public static string ClassName(Kind K) { var c = Class(K); if (!K.Modern && K.Big != BigK.No) return K.Big == BigK.Elephant ? "战象" : "战车"; foreach (var (k, n) in K.Modern ? ClassesNew : ClassesOld) if (k == c) return n; return ""; }
    public static int ClassRank(Kind K) { var c = Class(K); int i = Array.FindIndex(K.Modern ? ClassesNew : ClassesOld, q => q.k == c); return i * 2 + (K.Big != BigK.No ? 1 : 0); }

    // 番号缩短到卡片上写得下
    static readonly (Regex, string)[] Cut = [(new(@"^国王德意志军团 第(\d+)轻步兵营$"), "德军$1轻"), (new(@"^国王德意志军团 第(\d+)营$"), "德军$1营"), (new(@"^第(\d+)来复枪团 1营$"), "$1来复"), (new(@"^荷兰第(\d+)民兵营$"), "荷$1民兵"), (new(@"^第1皇家龙骑兵团$"), "皇家龙骑"), (new(@"^第6因尼斯基伦龙骑兵团$"), "6龙骑"), (new(@"^苏格兰灰骑兵团$"), "灰骑兵"), (new(@"^第1禁卫骑兵团$"), "1禁卫骑"), (new(@"^国王龙骑近卫团$"), "国王龙骑"), (new(@"^汉诺威 吕讷堡营$"), "吕讷堡"), (new(@"^第(\d+)近卫步兵团 (\d)营$"), "$1近卫$2营"), (new(@"^拜勒费尔德骑炮连$"), "拜勒骑炮"), (new(@"^(罗斯|默瑟)骑炮连$"), "$1骑炮"), (new(@"^(罗杰斯|劳埃德)炮连$"), "$1炮"), (new(@"^(皮克顿|威灵顿|戴尔隆)(中将|公爵|伯爵)$"), "$1"), (new(@"^普鲁士第(\d+)步兵团 1营$"), "普$1团"), (new(@"^勃兰登堡(龙骑|枪骑)兵团$"), "普$1"), (new(@"^普军第(\d+)骑炮连$"), "普$1骑炮"), (new(@"^第(\d+)枪骑兵团$"), "$1枪骑"), (new(@"^第(\d+)师炮连$"), "$1师炮"), (new(@"^近卫12磅炮连$"), "近卫12磅"), (new(@"^近卫红枪骑兵团$"), "红枪骑"), (new(@"^近卫猎骑兵团$"), "近卫猎骑"), (new(@"^近卫第(\d+)掷弹兵团$"), "近卫$1团"), (new(@"^近卫第(\d+)猎兵团$"), "近猎$1团"), (new(@"^近卫第(\d+)猎兵团 (\d)营$"), "近猎$1团$2营"), (new(@"^第(\d+)团 1营$"), "$1团"), (new(@"^第(\d+)团 (\d+)营$"), "$1团$2营"), (new(@"^第(\d+)胸甲骑兵团.*"), "$1胸甲"), (new(@"^第(\d+)近卫骑兵团"), "$1近卫骑"), (new(@"^近卫第(\d+)掷弹兵团 (\d)营$"), "近卫$1团$2营"), (new(@"^第(\d+)轻步兵团 (\d)营$"), "$1轻步$2营"), (new(@"^第(\d+)步兵团 (\d+)营$"), "$1团$2营"), (new(@"^第(\d+)(轻?龙骑|猎骑|骠骑)兵团"), "$1$2"), (new(@"^第(\d+)(重|轻)炮连"), "$1$2炮"), (new(@"(近卫)?团 (\d)营$"), "$1$2营"), (new(@"骑兵团$"), "骑兵"), (new(@"^第(\d+)团 .*"), "$1团"), (new(@"^第(\d+)炮连"), "$1炮连")]; static readonly Dictionary<string, string> _sh = [];
    public static string Map(string id, bool year = true) { int i = id.IndexOf('#'); return i < 0 ? id : year ? $"{id[..i]}（{id[(i + 1)..]}）" : id[..i]; } public static void Forget() { _sh.Clear(); _cd.Clear(); } public static string Short(string n) { if (Lang.On) return Tongue.Short(n); if (_sh.TryGetValue(n, out var s)) return s; s = n; foreach (var (r, t) in Cut) s = r.Replace(s, t); return _sh[n] = s; }
    static readonly Dictionary<string, string> CardN = new() { ["w_fpv"] = "FPV", ["w_mg"] = "重机枪", ["w_mor"] = "迫击炮", ["w_gun"] = "野炮", ["w_how"] = "榴弹炮", ["w_snp"] = "狙击组", ["w_atr"] = "反坦克枪", ["w_flm"] = "喷火器", ["w_hq"] = "连部" }; static readonly Dictionary<Kind, string> _cd = [];
    static readonly Regex CutM = new(@"(中型|重)?(坦克|轰炸机|战斗机|装甲车)$"), CutC = new("^缴获的"), CutQ = new("[“”]");
    static readonly Regex CutE = new(@" ((light|medium|heavy|main battle) )?(tank|bomber|fighter|armoured car)$", RegexOptions.IgnoreCase);
    // 近现代卡片只写兵种，番号在提示里
    public static string Card(Unit u) { if (!u.K.Modern) return Short(u.Name); if (_cd.TryGetValue(u.K, out var s)) return s; s = u.K.Card; if (string.IsNullOrEmpty(s) && !CardN.TryGetValue(Ico.Of(u.K), out s)) { s = Lang.On ? CutE.Replace(Tongue.Short(u.K.Label), "") : CutM.Replace(CutQ.Replace(CutC.Replace(u.K.Label, ""), ""), "").Trim(); if (s == "") s = u.K.Label; } return _cd[u.K] = s; }

    // ---- 现在在干什么 ---- 类别：x 红 w 黄 z 灰（等着） ' ' 平常
    // 小组行动与无人机出动是两个状态。仅在友方兵卡和详情中显示余机、换机时间。
    public static string FpvState(in USnap q, bool compact = false) => q.FpvMax == 0 ? "" : q.FpvBusy ? "操控中" :
        q.FpvStock == 0 ? "已用完" : q.FpvSec <= 0 ? "" : compact ? $"{q.FpvSec}秒" : $"换机 {q.FpvSec}秒";
    public static (string t, char k) Stat(Stage s, int id, in Order o, bool friendly = true)
    {
        var u = s.Units[id]; ref var q = ref s.B.U[id]; var K = u.K; float T = s.B.T; if (q.State == UState.Wait) return (s.Setup.Story is { } tale ? Story.Hm(tale.Clock(tale.Due(id))) + " 到" : "在路上", 'z');
        if (K.Cls == Cls.Air)
        {
            if (q.RearmSec > 0) return ($"补弹中 {Sec(q.RearmSec)}", 'w');
            if (q.AirReturning) return ("返航", 'z');
            if (q.AirReady) return ("可召唤", ' ');
            bool up = false;
            for (int i = q.AirO; i < q.AirO + q.AirN; i++) if (s.B.Planes[i] is { Gone: false, Dead: false }) { up = true; break; }
            if (!up) return q.State == UState.Gone || q.N < 1 ? ("损失殆尽", 'x') : ("坠落", 'x');
            return o.T switch { Ord.Cap => ("巡逻", 'w'), Ord.Home => ("返航", 'z'), Ord.Attack => ("攻击", 'w'), Ord.Call or Ord.Bomb => ("出击中", 'w'), Ord.Land or Ord.Unload => ("去降落", 'w'), Ord.Pick => ("去接人", 'w'), _ => K.Hel ? q.Speed > 5 ? ("飞行", ' ') : ("悬停", ' ') : ("在天上", ' ') };
        }
        if (K.Cls == Cls.Veh) { if (q.Veh < 0) return q.N < 1 ? ("被击毁", 'x') : ("待命", ' '); var v = s.B.Vehs[q.Veh]; if (v.Dead || q.N < 1) return ("被击毁", 'x'); if (v.Burning) return ("起火", 'x'); if (v.Immobile) return ("动不了", 'x'); for (int k = 0; k < 8; k++) if (T - v.ShotT[k] < 3) return ("开火", ' '); return MathF.Abs(v.Sp) > .3f ? ("前进", ' ') : ("待命", ' '); }
        if (q.State == UState.Gone || q.N < 1) return ("覆没", 'x'); if (q.State == UState.Rout) return ("溃退", 'x'); if (q.RideIn >= 0) return (s.Units[q.RideIn].Cls == Cls.Air ? "在机舱里" : "在车里", ' '); if (q.Engaged) return ("白刃战", 'w');
        if (K.Modern)
        {
            if (q.Pinned) return ("被压制", 'x'); if (q.Charge) return ("冲锋", 'w'); if (q.Morale < 30) return ("动摇", 'x'); if (o.T == Ord.Bomb) return ("炮击", ' '); if (o.T == Ord.Load) return ("上车", 'w'); if (q.GunN > 0) { var g = s.B.Guns[q.GunO]; if (g.Limbered) return ("牵引", ' '); if (!g.Set) return (g.Moving ? "推炮" : "架设", ' '); }
            if (friendly && q.FpvBusy) return ("操控中", 'w');
            if (q.Speed > .3f) return (q.Run ? "突进" : "前进", ' '); if (T - q.ShotT < 3.5f) return ("交火", ' '); int h = InHouse(s, id); return h >= 0 ? (s.Ground.Top(h) ? "守在城墙上" : "守在屋里", ' ') : q.Cover > .5f ? ("在掩体后", ' ') : ("待命", ' ');
        }
        if (q.Charge) return ("冲锋", 'w'); if (q.Morale < 34) return ("动摇", 'x'); if (q.GunN > 0) { var g = s.B.Guns[q.GunO]; if (g.Limbered) return (q.Run ? "快步牵引" : "马拉牵引", ' '); } if (T - q.ShotT < 2.5f || q.CanFire) return (o.T == Ord.Bomb ? "炮击" : "射击", ' ');
        if (o.T == Ord.Bomb) return ("就位", ' '); if (q.Speed > .25f) return (q.Run ? "跑步" : "行进", ' '); var f = q.Form == Form.Garrison && InHouse(s, id) is var w && w >= 0 && s.Ground.Top(w) ? "守城墙" : FormName(q.Form, K); return (f == "" ? "待命" : f, ' ');
    }
    // 全队第一个活人所在的房子，−1 不在屋里
    public static int InHouse(Stage s, int id) { ref var q = ref s.B.U[id]; if (q.N < 1) return -1; for (int i = q.O; i < q.O + q.N0; i++) if (s.B.Alive[i] != 0) return s.B.In[i]; return -1; }
    public static string Count(Stage s, int id) { ref var q = ref s.B.U[id]; if (s.Units[id].K.Cls == Cls.Air) { int n = q.AirN > 0 ? 0 : s.Units[id].K.Men; for (int i = q.AirO; i < q.AirO + q.AirN; i++) if (!s.B.Planes[i].Dead) n++; return n + " 架"; } return Digits(q.N); }
    static readonly string[] _dg = Enumerable.Range(0, 400).Select(i => i.ToString()).ToArray(); public static string Digits(int n) => n >= 0 && n < _dg.Length ? _dg[n] : n.ToString();
    public static Color StatCol(char k, Color d) => k switch { 'x' => Look.StX, 'w' => Look.StW, 'z' => Look.Dim, _ => d };

    // ---- 配兵页：介绍和数值条 ----
    public static string Weight(float kg) => kg >= 100 ? $"{kg:0} 公斤" : kg >= 1 ? $"{kg:0.#} 公斤" : kg >= .1f ? $"{kg * 1000:0} 克" : $"{kg * 1000:0.#} 克"; public static string Cal(float m) => m <= 0 ? "" : m < 1 ? $"{m * 1000:0.#} 毫米" : $"{m:0.#} 毫米";
    static string Join(IEnumerable<string> s) => string.Join("、", s.Where(q => !string.IsNullOrEmpty(q)));
    public static string Desc(Kind K)
    {
        var b = new StringBuilder(); string Msl(string k) => Db.Msl.TryGetValue(k ?? "", out var m) ? m.Name : "导弹";
        if (K.Cls == Cls.Veh)
        {
            var V = Db.Veh[K.Vh]; b.Append($"{V.Crew} 名乘员，{V.Wt:0.#} 吨，{(V.Ht ? "半履带，" : V.Whl ? "轮式，" : "")}正面装甲折合 {V.Arm?[0]:0} 毫米"); if (V.Arm is { Length: > 1 }) b.Append($"、侧面 {V.Arm[1]:0}"); if (V.Ah is { Length: > 0 } && V.Ah[0] > V.Arm[0] * 1.15f) b.Append($"（对破甲弹 {V.Ah[0]:0}）"); b.Append($"，路上时速 {V.V * 3.6f:0} 公里。");
            var g = V.W.Where(w => w.K == 'g').Select(w => $"{Mm(w)}炮{(w.Gun != null ? $"（近处穿 {w.Gun.P0:0} 毫米）" : "")}"); int m = V.W.Count(w => w.K == 'm' && w.R > 0 && w.Cn == 0); var cn = V.W.Where(w => w.K == 'm' && w.Cn > 0).Select(w => $"{w.Cn:0} 毫米机关炮"); b.Append(Join(g.Concat(cn).Append(m > 0 ? $"{m} 挺机枪" : "").Concat(V.W.Where(w => w.K == 'r').Select(w => Msl(w.M)))));
            if (V.Aa.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                string missile = J.S(V.Aa, "msl");
                if (missile != null) b.Append($"。配备{Msl(missile)}，待发 {J.I(V.Aa, "m")} 枚");
                b.Append($"。自动防空范围 {PhysDb.Get.VehAa(K.Vh)?.Main?.Range ?? J.F(V.Aa, "r"):0} 米");
            } if (V.Cap > 0) b.Append($"。后舱坐得下 {V.Cap} 个步兵"); return b.ToString();
        }
        if (K.Cls == Cls.Air)
        {
            var A = Db.Air[K.Ac]; string B2(string k, string n) => J.Fs(A.Raw, k) is { Length: > 1 } q ? $"{q[0]:0} 公斤{n} {q[1]:0} 枚" : ""; var w = Join([B2("bomb", J.S(A.Raw, "bombName") is { } name ? $" {name} 制导炸弹" : "炸弹"), B2("b2", "炸弹"), J.Fs(A.Raw, "rk") is { Length: > 1 } r ? $"火箭弹 {r[1]:0} 枚" : "", A.Nap ? "凝固汽油弹" : ""]);
            b.Append($"{K.Men} 架{A.Name}，{(K.Hel ? "一直留在战场上，跟地面部队一样下令" : "场外待命，用的时候叫它来")}"); if (w != "") b.Append("。每架带" + w); else if (!K.Hel) b.Append("。不带炸弹"); if (A.Cap > 0) b.Append($"。能载 {A.Cap} 人"); if (!K.Hel && !A.Bm) b.Append("。能对地攻击，也能空优巡逻、拦截敌机"); return b.ToString();
        }
        if (K.Msl != null && Db.Msl.TryGetValue(K.Msl, out var M)) return $"{K.Men} 人，{M.Name}反坦克导弹 {K.Mn} 枚，{M.R0:0} 到 {M.R1:0} 米，破甲 {M.Pen:0} 毫米。扛得动，能坐车、坐直升机";
        if (K.Modern && K.Cls == Cls.Art) { b.Append($"一{(K.Mo ? "门迫击炮" : K.Mg ? "挺机枪" : "门炮")}，{K.Men} 人，射程 {K.Range:0} 米"); if (K.Near > 0) b.Append($"，{K.Near:0} 米内打不了"); if (K.Kg > 0 && !K.Mg) b.Append($"，弹重 {K.Kg:0.#} 公斤"); return b.ToString(); }
        if (K.Modern && K.Sq.Length > 0)
        {
            int fpv = J.I(K.Raw, "fpv");
            if (fpv > 0) b.Append($"携带 {fpv} 架 FPV 无人机。掩体后或窗口停稳后自动攻击已发现的地面敌军，右键可指定目标。");
            var c = new Dictionary<string, int>(); var walk = new HashSet<string>(); for (int i = 0; i < K.Men; i++) { var a = Db.Arm.GetValueOrDefault(K.Sq[i % K.Sq.Length]); if (a == null) continue; c[a.Name] = c.GetValueOrDefault(a.Name) + 1; if (a.CanWalk) walk.Add(a.Name); }
            b.Append($"{K.Men} 人：{Join(c.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value}"))}。"); if (K.Gr > 0) b.Append($"每人带 {K.Gr} 枚手榴弹，打完就没了。"); b.Append(walk.Count == 0 ? "停下来才开枪" : walk.Count == c.Count ? "全班能边走边打" : $"能边走边打的：{Join(walk)}"); return b.ToString();
        }
        b.Append(K.Tip); if (K.Range > 0) b.Append($"{(b.Length > 0 ? "。" : "")}射程 {K.Range:0} 米"); if (K.Jn > 0) b.Append($"，每人 {K.Jn:0} 支"); return b.ToString();
    }
    static string Mm(VehGun w) => w.Cal > 0 ? $"{(w.Cal < 1 ? w.Cal * 1000 : w.Cal):0} 毫米" : w.Gun?.Cal > 0 ? $"{(w.Gun.Cal < 1 ? w.Gun.Cal * 1000 : w.Gun.Cal):0} 毫米" : "";
    // 数值条 0..1，公式同网页版 setup.js 和 w1_ui.js
    public static List<(string n, float v)> Bars(Kind K)
    {
        var L = new List<(string, float)>(); if (K.Cls == Cls.Veh)
        {
            var V = Db.Veh[K.Vh]; var g = Array.Find(V.W, w => w.K == 'g'); bool w1 = !V.W2 && !V.Cw; float mg = V.W.Count(w => w.K == 'm' && w.R > 0 && w.Cn == 0); if (w1) { L.Add(("装甲", V.Arm[0] / 30)); L.Add(("火炮", g != null ? g.Cal > 70 ? .9f : g.Cal > 50 ? .72f : .4f : .02f)); L.Add(("机枪", mg / 6)); L.Add(("路上", V.V / 8.5f)); L.Add(("野地", V.Whl ? .12f : V.Vr / 2.3f)); L.Add(("车组", V.Crew / 18f)); }
            else { bool modern = K.Gen >= Gen.Modern00; L.Add(("装甲", V.Arm[0] / (modern ? 800 : V.Cw ? 420 : 170))); L.Add(("穿甲", g?.Gun != null ? g.Gun.P0 / (modern ? 800 : V.Cw ? 420 : 185) : .02f)); L.Add(("榴弹", g?.Gun != null ? MathF.Cbrt(MathF.Max(.05f, g.Gun.Kg)) / 2.95f : .02f)); var ac = Array.Find(V.W, w => w.K == 'm' && w.Cn > 0);
                if (ac != null) L.Add(("机关炮", ac.Cn / 40f));
                if (modern && PhysDb.Get.VehAa(K.Vh)?.Main is { } aa) L.Add(("防空", aa.Range / 2000f));
                if (mg > 0 || !modern) L.Add(("机枪", mg / 4));
                L.Add(("速度", V.V / 20)); L.Add(("野地", V.Vr / 9)); if (V.Cap > 0) L.Add(("载人", V.Cap / 12f)); } return Cl(L);
        }
        if (K.Cls == Cls.Air) { var A = Db.Air[K.Ac]; float Q(string k) => J.Fs(A.Raw, k) is { Length: > 1 } q ? q[0] * q[1] : 0; if (K.Hel) { L.Add(("载人", A.Cap / 33f)); L.Add(("火箭弹", (J.Fs(A.Raw, "rk") is { Length: > 1 } r ? r[1] : 0) / 76)); L.Add(("速度", (A.V - 20) / 32)); L.Add(("结实", A.Hp / 85)); return Cl(L); } float t = (Q("bomb") + Q("b2") + Q("rk") * 1.4f) * K.Men; L.Add(("扫射", J.F(A.Raw, "gun") * J.F(A.Raw, "am") * K.Men / 170)); L.Add(("炸弹", MathF.Sqrt(t) / 50)); L.Add(("速度", (A.V - 20) / 200)); L.Add(("结实", A.Hp / 90)); return Cl(L); }
        if (K.Modern && K.Cls == Cls.Art) { if (K.Mg) { L.Add(("火力", MathF.Max(1, K.Nb) * K.Acc / MathF.Max(.2f, K.Reload) / 3.6f)); L.Add(("压制", K.Su / 4.8f)); L.Add(("射程", K.Range / 700)); } else { L.Add(("威力", MathF.Cbrt(K.Kg) / 3.55f)); L.Add(("射速", 4.2f / MathF.Max(.5f, K.Reload))); L.Add(("射程", K.Range / 1150)); } L.Add(("士气", K.Mor / 120)); return Cl(L); }
        int fpv = K.Modern ? J.I(K.Raw, "fpv") : 0;
        if (fpv > 0)
        {
            L.Add(("架数", fpv / 8f)); L.Add(("换机速度", 5f / MathF.Max(1, K.Reload)));
            L.Add(("射程", K.Range / 1200f)); L.Add(("士气", K.Mor / 120)); return Cl(L);
        }
        if (K.Modern) { float f = 0; for (int i = 0; i < K.Men && K.Sq.Length > 0; i++) if (Db.Arm.TryGetValue(K.Sq[i % K.Sq.Length], out var a)) f += a.Nb * a.P / a.C * (a.R > 100 ? 1 : .35f); L.Add(("火力", f * K.Acc / 2.6f)); L.Add(("近战", K.Atk * K.Men / 19)); L.Add(("手榴弹", K.Gr * K.Men / 80f)); L.Add(("士气", K.Mor / 120)); L.Add(("机动", .55f * MathF.Pow(K.RunK, 2.5f))); return Cl(L); }
        if (K.Big != BigK.No) { bool e = K.Big == BigK.Elephant; if (K.Range > 0) L.Add(("火力", K.Acc * K.Nsh * K.Men / K.Reload / 9)); L.Add(("冲击", e ? .8f + .2f * K.CrewAtk : K.Scy ? 1 : .5f)); L.Add(("耐力", K.Hp * K.Men * K.Def / 500)); L.Add(("士气", K.Mor / 120)); L.Add(("机动", e ? .42f : .8f)); return Cl(L); }
        bool art = K.Cls == Cls.Art, cav = K.Cls == Cls.Cav; if (K.Range > 0) L.Add(("火力", art ? K.Acc / K.Reload / (K.Mg ? .09f : .072f) * MathF.Pow(K.Range / 700, .3f) : K.Acc / K.Reload * K.Men / 12.6f)); if (!art) { L.Add(("白刃", K.Atk * K.Men / (cav ? 130 : 205))); L.Add(("防护", K.Def / (cav ? 2 : 1.32f))); } L.Add(("士气", K.Mor / 120)); L.Add(("机动", (cav ? .8f : art ? .12f : .36f) * K.Spd)); return Cl(L);
    }
    static List<(string, float)> Cl(List<(string n, float v)> L) { for (int i = 0; i < L.Count; i++) L[i] = (L[i].n, float.IsFinite(L[i].v) ? Math.Clamp(L[i].v, .04f, 1) : .04f); return L; }

    // ---- 真实数据：口径、初速、能穿多厚，用大白话说。来自 PhysDb；某件兵器还没有数据就用兵种表里的 ----
    static readonly Dictionary<Kind, string[]> _ph = [];
    public static string[] Real(Kind K) { if (_ph.TryGetValue(K, out var r)) return r; return _ph[K] = Real_(K).ToArray(); }
    static string Pen(AmmoDef a) { float e = .5f * a.M * a.V0 * a.V0; if (a.P0 > 0) return a.Kind == Contact2.Jet ? $"破甲 {a.P0:0} 毫米" : $"近处穿 {a.P0:0.#} 毫米钢板"; return a.M > 0 && a.V0 > 0 ? e > 1e6f ? $"出膛 {e / 1e6f:0.#} 兆焦" : e > 10000 ? $"出膛 {e / 1000:0} 千焦" : $"出膛 {e:0} 焦耳" : ""; }
    // 一件射击武器。手扔的和拉弓射的没有口径、出膛这一说；脱壳弹说弹芯多粗，不冒充口径；连发的说多久一个点射
    static string Line(PhysDb P, string nm, AmmoDef a, float rl, bool auto)
    {
        var bu = a.Burst >= 0 && a.Burst < P.Bursts.Length ? P.Bursts[a.Burst] : null; string tnt = bu is { W: > .005f } ? "装药相当于 " + Weight(bu.W) + " TNT" : ""; if (a.V0 > 0 && a.V0 < 110 && a.P0 <= 0 && a.M < 3 && a.Look != "mortar" && !(a.Key?.StartsWith("rg_") ?? false)) return a.M > .2f && bu != null ? $"{nm}：{Join(["重 " + Weight(a.M), tnt])}" : $"{nm}：{Join(["重 " + Weight(a.M), $"出手 {a.V0:0} 米/秒", $"带着 {.5f * a.M * a.V0 * a.V0:0} 焦耳", rl > 0 ? $"{rl:0.#} 秒一发" : ""])}";
        float d = a.DRef > 0 ? a.DRef : MathF.Sqrt(4 * MathF.Max(0, a.F) / MathF.PI); return $"{nm}：{Join([d > 0 ? (a.Kind == Contact2.Rod ? "弹芯粗 " : "口径 ") + (d < .1f ? $"{d * 1000:0.#} 毫米" : $"{d * 1000:0} 毫米") : "", a.M > 0 ? "弹重 " + Weight(a.M) : "", a.V0 > 0 ? $"初速 {a.V0:0} 米/秒" : "", Pen(a), tnt, rl > 0 ? auto ? $"{rl:0.#} 秒打一轮" : $"{rl:0.#} 秒一发" : ""])}";
    }
    static IEnumerable<string> Real_(Kind K)
    {
        var P = PhysDb.Get; var q = P.Of(K); var seen = new HashSet<string>(); int n = 0; string Wd(WeaponDef w, string nm = null) { if (w?.Ammo == null) return null; nm ??= w.Name ?? w.Ammo.Name; if (K.Vh != null && nm.StartsWith(K.Vh + " ")) nm = nm[(K.Vh.Length + 1)..]; if (!seen.Add(nm)) return null; n++; return Line(P, nm, w.Ammo, w.Reload, w.Auto); }
        if (J.I(K.Raw, "fpv") > 0)
            yield return $"FPV 无人机攻击距离 {K.Near:0}–{K.Range:0} 米，每次操控一架，结束后需 {K.Reload:0} 秒准备下一架";
        if (K.Cls == Cls.Air && P.AirOf(K.Ac) is { } af)
        {
            string Air(string nm, int c, string u, AmmoDef a) => Line(P, c > 1 ? $"{nm}（{c} {u}）" : nm, a, 0, true); foreach (var (ap, he, c) in af.Guns) if ((he ?? ap)?.Ammo is { } a) yield return a.DRef is > 0 and < .019f ? Air("机枪", c, "挺", a) : Air("机炮", c, "门", a);
            if ((af.Nose ?? af.Door)?.Ammo is { } nd) yield return Air(af.Nose != null ? "炮塔枪" : "舱门机枪", 1, "挺", nd); foreach (var (b, c) in new[] { (af.Bomb, af.NBomb), (af.Bomb2, af.NBomb2) }) if (b != null && c > 0) yield return $"炸弹（{c} 枚）：{Join(["每枚 " + Weight(b.M), P.Tnt(b) > 0 ? "装药相当于 " + Weight(P.Tnt(b)) + " TNT" : ""])}"; if (af.Rocket is { } rk && af.NRocket > 0) yield return Air("火箭弹", af.NRocket, "枚", rk); foreach (var (m, a, c) in af.Miss) yield return Air(m.Name ?? a.Name, c, "枚", a);
            if (K.Hel && Db.Air[K.Ac] is { Cap: > 0 } h && af.Guns.Length == 0 && af.Door == null && af.Nose == null && af.NBomb + af.NBomb2 + af.NRocket == 0 && af.Miss.Length == 0 && af.Napalm == null)
                yield return $"无武装运输直升机：机身长 {h.Len:0.#} 米，飞行时速 {h.V * 3.6f:0} 公里";
        }
        if (K.Cls == Cls.Veh || K.Hel) foreach (var g in P.VehGuns(K.Vh)) if (n < 4 && Wd(g?.Main) is { } s) yield return s; if (K.Cls == Cls.Veh && P.VehAa(K.Vh)?.Main is { } va && n < 4 && Wd(va) is { } vs) yield return vs;
        // 掷弹筒、小迫击炮、榴弹发射器：兵器表里 kn 一类的弹药是射手防身的手枪，筒子打出去的是这个国家的枪榴弹
        var tube = K.Rg > 0 ? P.RifleGrenade(K.Nat) : null; if (tube != null) foreach (var k in K.Arms.Distinct()) if (Db.Arm.TryGetValue(k, out var kn) && kn.T == "kn" && Wd(tube, kn.Name) is { } s) { yield return s; tube = null; break; }
        var ids = new List<short>(); if (q.Weapon >= 0) ids.Add(q.Weapon); if (q.Squad != null) ids.AddRange(q.Squad); if (n == 0 || K.Cls is not (Cls.Veh or Cls.Air)) foreach (var id in ids) if (id >= 0 && id < P.Weapons.Length && n < 4 && !(K.Cls == Cls.Air && P.AirOf(K.Ac) != null)) { var w = P.Weapons[id]; if (w.Key != null && Db.Arm.TryGetValue(w.Key.Split('.')[0], out var d) && d.T == "kn") continue; if (Wd(w) is { } s) yield return s; }
        if (K.Fst > 0 && Wd(P.Tube(K.Nat)) is { } ft) yield return ft; if (tube != null && Wd(tube, tube.Ammo?.Name) is { } rg) yield return rg; if (q.Side >= 0 && Wd(P.Weapons[q.Side]) is { } sd) yield return sd; if (K.Cls == Cls.Air) n++;
        if (n == 0 && K.Cls == Cls.Veh) foreach (var w in Db.Veh[K.Vh].W) if (w.Gun is { } g && n++ < 3) yield return $"{g.Name}：{Join([Cal(g.Cal), g.V > 0 ? $"初速 {g.V:0} 米/秒" : "", $"近处穿 {g.P0:0} 毫米", float.IsFinite(g.Decay) && g.P0 > 0 ? $"1000 米外穿 {g.P0 * MathF.Exp(-1000 / g.Decay):0} 毫米" : ""])}";
        if (n == 0 && K.Cls == Cls.Art) { var g = Db.Gun.GetValueOrDefault(K.GunKey ?? ""); var ph = K.Ph; string cal = g != null ? Cal(g.Cal) : ph is { Length: > 1 } ? Cal(ph[1]) : K.Cal > 0 ? Cal(K.Cal) : "", kg = g?.Kg > 0 ? Weight(g.Kg) : ph is { Length: > 0 } ? Weight(ph[0]) : K.Kg > 0 ? Weight(K.Kg) : "", v = g?.V > 0 ? $"初速 {g.V:0} 米/秒" : ph is { Length: > 2 } ? $"初速 {ph[2]:0} 米/秒" : ""; var t = Join([cal == "" ? "" : "口径 " + cal, kg == "" ? "" : "弹重 " + kg, v, K.PenMm is { Length: > 0 } ? $"近处穿 {K.PenMm[0]:0} 毫米" : ""]); if (t != "") { n++; yield return (g?.Name ?? "火炮") + "：" + t; } }
        if (n == 0 && K.Modern) foreach (var k in K.Sq.Distinct()) if (Db.Arm.TryGetValue(k, out var a) && a.V > 0 && n++ < 3) yield return $"{a.Name}：{Join([a.V > 0 ? $"初速 {a.V:0} 米/秒" : "", a.Ap > 0 ? $"穿 {a.Ap:0} 毫米" : "", $"射程 {a.R:0} 米", a.Mag > 1 ? $"弹匣 {a.Mag} 发" : ""])}";
        if (K.Cls is Cls.Veh or Cls.Air) yield break; // 车组、机组不拼刺刀
        foreach (var (id, t) in new[] { (q.Melee, "近战"), (q.Melee2, "冲锋") }) if (id >= 0 && id < P.Melees.Length) { var m = P.Melees[id]; yield return $"{t}：{Join([m.Reach > 0 ? $"够得到 {m.Reach:0.#} 米" : "", m.E > 0 ? $"一下 {m.E:0} 焦耳" : ""])}"; }
        if (q.Body > 0 && q.Body < P.Bodies.Length) { var b = P.Bodies[q.Body]; float t = b.Man?.P[2] ?? 0, h = b.Man?.P[0] ?? 0; var l = Join([h > .45f ? $"头盔相当于 {h:0.#} 毫米软钢" : "", t > .45f ? $"胸甲相当于 {t:0.#} 毫米软钢" : "", b.Shield != null ? $"盾 {b.Shield.W:0.##}×{b.Shield.H:0.##} 米、{b.Shield.Kg:0.#} 公斤" : "", b.Man?.Kg > 2.5f ? $"甲重 {b.Man.Kg:0} 公斤" : ""]); if (l != "") yield return "护甲：" + l; }
    }
    // 地图说明：原文加上打法
    // 怎样算赢。按有几队说，不按有几方。me 玩家是第几方，−1 观战；pt 据点的名字，还没算出来是 null
    public static string Goal(Skirmish.Options o, int me, string pt)
    {
        int n = Skirmish.Teams(o.Sides), d = Skirmish.Defender(o); string t = $"{o.Minutes:0} 分钟"; pt ??= "据点"; bool ally = o.Sides.Count > n;
        if (n > 2) return $"{(ally ? "几队混战，打到只剩一队就赢" : "各打各的，打到只剩一家就赢")}。占住{(pt.Contains("中央") ? "" : "中间的")}{pt}一分半钟也算赢；{t}到了比哪{(ally ? "队" : "家")}剩得多。"; if (d < 0) return $"打垮对面{(ally ? "那一队" : "")}就赢；{t}到了比谁剩得多。";
        return me < 0 ? $"攻方要在{t}内夺下{pt}并站住一分钟，守方守到时限就赢。" : Skirmish.TeamOf(o.Sides)[me] != d ? $"夺下{pt}，站住一分钟就赢；{t}内拿不下算输。" : $"守住{pt}，熬满{t}就赢。";
    }
    // 看不远的天气和夜里多说一句
    public static string Dim(Skirmish.Options o) => o.Hour is < 5.5f or > 19.5f ? "夜里两边都看不远，要摸到近处才接得上火，开枪开炮的火光会暴露自己。" : o.Sky == Era.Sim.Sky.Mist ? "有雾，三百米外就看不清了。" : "";
}
