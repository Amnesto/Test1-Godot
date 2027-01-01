using System;
using System.Collections.Generic;

namespace Era.Sim;

// 滑铁卢，1815 年 6 月 18 日 13:50 到天黑，十六分钟打完。番号、位置、到场的钟点、胜负照网页版 wat.js。
// 第 0 个阵营是法军，朝北打；第 1 个是英荷联军，普鲁士军到了也归它指挥
public sealed class Waterloo : Story
{
    public enum Errand : byte { None, Column, Farm, Ridge, Guard, Ney, Cuir, Lancer, Battery, Line, Skirm, Reserve, Flank, Heavy, Prussia, Gen } // 差事：电脑指挥官按它行事（sim/Ai/Chief.Waterloo.cs）
    public sealed class Post { public UnitSetup S; public Unit U; public string Brig; public Errand Job; public float Lane, At; public int Dep, Fac; } // Brig 哪个旅；Lane 自己那一路的横坐标；At 几秒到场；Dep 在纵列里排第几
    public override string Key => "waterloo"; public override float Hold => 80;
    public const float FarmX = -22, FarmZ = -6, CrossX = 17, CrossZ = -250, End = 960, Rifle = 7;            // Rifle：拉海圣守军每人还剩几发来复枪弹，送不上来；照这里打枪的快慢，到傍晚六点前后打光
    readonly List<Post> _p = []; Post[] _by; Goal _farm; public Goal Farm => _farm; public Goal Cross => B.Goals[0]; public Post Of(Unit u) => _by[u.Id];
    public bool Broken { get; private set; } bool _low, _dry, _pru, _ney; public int Free = -1;   // Broken：近卫军退了；Free：哪一方不按剧本打，改用平常的指挥官（测试用）

    // ---- 钟点 ----
    static readonly (float t, float m)[] Key0 = [(0, 830), (240, 880), (300, 958), (460, 1090), (520, 1135), (960, 1215)];
    public static float ClockAt(float t) { for (int i = 1; i < Key0.Length; i++) if (t <= Key0[i].t || i == Key0.Length - 1) { var (a, b) = (Key0[i - 1], Key0[i]); return b.m + (t - b.t) / (b.t - a.t) * (b.m - a.m); } return 0; }
    static float At(int h, int m) { float v = h * 60 + m; for (int i = 1; i < Key0.Length; i++) if (v <= Key0[i].m) { var (a, b) = (Key0[i - 1], Key0[i]); return a.t + (v - a.m) / (b.m - a.m) * (b.t - a.t); } return End; }
    static readonly float Lam = At(15, 20), Ney = At(15, 58), Adm = At(17, 20), Grd = At(18, 45), Pru = At(19, 28);
    static readonly (string n, float t)[] Events = [("兰伯特旅", Lam), ("内伊的骑兵", Ney), ("亚当旅", Adm), ("近卫军", Grd), ("普军", Pru), ("天黑", End)];
    public override float Clock(float t) => ClockAt(t);
    public override (string name, float left) Next(float t) { foreach (var (n, d) in Events) if (t < d) return (n, d - t); return (null, 0); }
    public override float Due(int unit) => _by[unit].At;
    public override string Past(bool won, int me, float t) => won == (me == 1) ? "当年拉海圣在 18:00 过后失守，近卫军 19:30 出击被打退，天黑前法军全线崩溃。你这一仗打到 " + Hm(ClockAt(t)) + "。" : "当年法军拿下了拉海圣，却没能撕开山脊，天黑前全线崩溃。这一回法军在 " + Hm(ClockAt(t)) + " 改写了结局。";

    // ---- 山脊：奥安路在每个横坐标上的纵坐标 ----
    static readonly float[] Road = [-172, -181, -192.6f, -208.5f, -225.2f, -238, -248.5f, -256.8f, -263.1f, -268.6f, -269.5f, -265.4f, -259];
    public static float Ridge(float x) { float q = Math.Clamp((x + 600) / 100, 0, 11.999f); int i = (int)q; return Road[i] + (Road[i + 1] - Road[i]) * (q - i); }

    // ---- 序列 ----
    Post Add(int fac, string brig, Errand job, string kind, string name, int men, float x, float z, float dir, Form form = Form.Line, float lane = float.NaN, int dep = 0, float at = 0)
    {
        var s = new UnitSetup { Kind = kind, Name = name, Men = men, X = x, Z = z, Dir = dir, Form = form, Wait = at > 0, Extra = job == Errand.Prussia, Group = brig switch { "马科涅师" or "迪吕特师" => "右翼两个师", "杜布瓦胸甲旅" or "雅基诺骑兵师" => "骑兵", "肯普特旅" or "拜兰特旅" or "帕克旅" => "皮克顿师", "联合骑兵旅" or "禁卫骑兵旅" => "重骑兵", "翁普特达旅" or "基尔曼塞格旅" or "哈尔基特旅" => "阿尔滕师", "兰伯特旅" or "亚当旅" or "齐腾军" => "援军", _ => brig } };
        var p = new Post { S = s, Brig = brig, Job = job, Lane = float.IsNaN(lane) ? x : lane, Dep = dep, At = at, Fac = fac }; _p.Add(p); return p;
    }
    // 一个师叠成的纵列：每个营排成横队，一个跟一个
    void Column(string brig, float x, float z, params string[] L) { for (int i = 0; i < L.Length; i++) { bool lt = L[i].Contains("轻步兵"); Add(0, brig, Errand.Column, lt ? "fr_light" : "fr_line", L[i], lt ? 122 : 136, x, z + i * 15, C.PI, Form.Line, x, i); } }
    void Orders()
    {
        const float N = C.PI, S = 0, W = -C.PI / 2; const string fr = "fr_line", br = "br_line";
        // 法军
        Add(0, "基奥师", Errand.Farm, fr, "第54团 1营", 140, -96, 210, N, Form.Column); Add(0, "基奥师", Errand.Farm, fr, "第55团 1营", 140, -96, 262, N, Form.Column);
        Column("基奥师", 104, 196, "第28团 1营", "第105团 1营"); Column("东泽洛师", 226, 206, "第13轻步兵团 1营", "第19团 1营", "第51团 1营"); Column("马科涅师", 356, 218, "第45团 1营", "第21团 1营", "第46团 2营"); Column("迪吕特师", 492, 236, "第8团 1营");
        Add(0, "杜布瓦胸甲旅", Errand.Cuir, "fr_cuir", "第1胸甲骑兵团", 52, -236, 330, N); Add(0, "杜布瓦胸甲旅", Errand.Cuir, "fr_cuir", "第4胸甲骑兵团", 52, -186, 380, N);
        Add(0, "雅基诺骑兵师", Errand.Lancer, "fl_lanc", "第3枪骑兵团", 52, 452, 470, N); Add(0, "雅基诺骑兵师", Errand.Lancer, "fl_lanc", "第4枪骑兵团", 52, 392, 520, N);
        Add(0, "大炮群", Errand.Battery, "fr_art6", "第1师炮连", 24, 64, 262, N, Form.Battery); Add(0, "大炮群", Errand.Battery, "fr_art", "第10炮连", 24, 150, 256, N, Form.Battery); Add(0, "大炮群", Errand.Battery, "fr_art", "近卫12磅炮连", 24, 262, 268, N, Form.Battery); Add(0, "大炮群", Errand.Battery, "fr_art", "第11炮连", 24, 404, 276, N, Form.Battery);
        Add(0, "将领", Errand.Gen, "fr_gen", "戴尔隆伯爵", 9, 170, 425, N);
        Add(0, "内伊的骑兵", Errand.Ney, "fr_cuir", "第7胸甲骑兵团", 52, -160, 470, N, at: Ney); Add(0, "内伊的骑兵", Errand.Ney, "fr_cuir", "第12胸甲骑兵团", 52, -230, 470, N, at: Ney); Add(0, "内伊的骑兵", Errand.Ney, "fr_cuir", "第5胸甲骑兵团", 52, -300, 470, N, at: Ney);
        Add(0, "内伊的骑兵", Errand.Ney, "fr_lanc", "近卫红枪骑兵团", 54, -370, 470, N, at: Ney); Add(0, "内伊的骑兵", Errand.Ney, "fr_chas", "近卫猎骑兵团", 56, -440, 470, N, at: Ney); Add(0, "将领", Errand.Gen, "fr_gen", "内伊元帅", 9, -250, 440, N, at: Ney);
        (string n, float x, float lane)[] G = [("近卫第3掷弹兵团 1营", -120, -170), ("近卫第4掷弹兵团", -180, -245), ("近卫第3猎兵团 1营", -240, -335), ("近卫第3猎兵团 2营", -300, -400), ("近卫第4猎兵团", -360, -470)];
        foreach (var (n, x, lane) in G) Add(0, "近卫军", Errand.Guard, "fr_guard", n, 130, x, 320, N, Form.Column, lane, at: Grd);
        // 英荷联军
        Add(1, "拉海圣", Errand.Farm, "kg_lite", "国王德意志军团 第2轻步兵营", 114, FarmX, FarmZ, S, Form.Garrison); Add(1, "拉海圣", Errand.Skirm, "br_rifle", "第95来复枪团 1营", 74, 74, -90, S, Form.Skirm);
        Add(1, "肯普特旅", Errand.Line, "br_high", "第79团 卡梅伦高地", 124, 66, -290, S); Add(1, "肯普特旅", Errand.Line, br, "第28团 北格洛斯特", 122, 132, -293, S); Add(1, "肯普特旅", Errand.Line, br, "第32团 康沃尔", 122, 198, -296, S);
        Add(1, "拜兰特旅", Errand.Line, "nl_line", "荷兰第7民兵营", 116, 166, -244, S); Add(1, "拜兰特旅", Errand.Line, "nl_line", "荷兰第5民兵营", 116, 250, -244, S);
        Add(1, "帕克旅", Errand.Line, br, "第1团 皇家苏格兰", 120, 272, -304, S); Add(1, "帕克旅", Errand.Line, "br_high", "第92团 戈登高地", 112, 344, -304, S); Add(1, "帕克旅", Errand.Line, "br_high", "第42团 黑卫士", 116, 424, -302, S);
        Add(1, "联合骑兵旅", Errand.Heavy, "br_roy", "第1皇家龙骑兵团", 52, 132, -384, S); Add(1, "联合骑兵旅", Errand.Heavy, "br_roy", "第6因尼斯基伦龙骑兵团", 52, 222, -388, S); Add(1, "联合骑兵旅", Errand.Heavy, "br_grey", "苏格兰灰骑兵团", 52, 332, -392, S);
        Add(1, "禁卫骑兵旅", Errand.Heavy, "br_lg", "第1禁卫骑兵团", 48, -150, -352, S); Add(1, "禁卫骑兵旅", Errand.Heavy, "br_roy", "国王龙骑近卫团", 52, -72, -356, S);
        Add(1, "翁普特达旅", Errand.Line, br, "国王德意志军团 第5营", 116, -62, -276, S); Add(1, "翁普特达旅", Errand.Line, br, "国王德意志军团 第8营", 116, -126, -272, S); Add(1, "基尔曼塞格旅", Errand.Line, br, "汉诺威 吕讷堡营", 114, -194, -264, S);
        Add(1, "哈尔基特旅", Errand.Line, br, "第73团 高地", 114, -296, -252, S); Add(1, "哈尔基特旅", Errand.Line, br, "第33团 西约克郡", 114, -384, -242, S);
        Add(1, "梅特兰近卫旅", Errand.Line, "br_guard", "第1近卫步兵团 3营", 126, -468, -232, S); Add(1, "梅特兰近卫旅", Errand.Line, "br_guard", "第1近卫步兵团 2营", 126, -538, -226, S);
        Add(1, "炮兵", Errand.Battery, "br_art6", "罗斯骑炮连", 24, 44, -262, S, Form.Battery); Add(1, "炮兵", Errand.Battery, "br_art", "罗杰斯炮连", 24, 122, -262, S, Form.Battery); Add(1, "炮兵", Errand.Battery, "br_art6", "拜勒费尔德骑炮连", 24, 316, -264, S, Form.Battery); Add(1, "炮兵", Errand.Battery, "br_art", "劳埃德炮连", 24, -228, -222, S, Form.Battery); Add(1, "炮兵", Errand.Battery, "br_art", "默瑟骑炮连", 24, -430, -203, S, Form.Battery);
        Add(1, "将领", Errand.Gen, "br_gen", "皮克顿中将", 9, 220, -336, S); Add(1, "将领", Errand.Gen, "br_gen", "威灵顿公爵", 9, -90, -300, S);
        Add(1, "兰伯特旅", Errand.Reserve, br, "第4团 国王直属", 118, -26, -566, S, Form.Column, -30, at: Lam); Add(1, "兰伯特旅", Errand.Reserve, br, "第27团 因尼斯基伦", 118, 20, -566, S, Form.Column, 46, at: Lam); Add(1, "兰伯特旅", Errand.Reserve, br, "第40团 萨默塞特", 118, 66, -566, S, Form.Column, 110, at: Lam);
        Add(1, "亚当旅", Errand.Flank, "br_lite", "第52团 牛津郡轻步兵", 130, -585, -330, S, Form.Column, at: Adm); Add(1, "亚当旅", Errand.Flank, "br_lite", "第71团 高地轻步兵", 122, -585, -390, S, Form.Column, at: Adm, dep: 1);
        Add(1, "齐腾军", Errand.Prussia, "pr_line", "普鲁士第12步兵团 1营", 130, 566, -250, W, Form.Column, at: Pru); Add(1, "齐腾军", Errand.Prussia, "pr_line", "普鲁士第24步兵团 1营", 130, 566, -310, W, Form.Column, at: Pru, dep: 1);
        Add(1, "齐腾军", Errand.Prussia, "pr_drag", "勃兰登堡龙骑兵团", 54, 566, -190, W, at: Pru); Add(1, "齐腾军", Errand.Prussia, "pr_ula", "勃兰登堡枪骑兵团", 54, 566, -370, W, at: Pru, dep: 1); Add(1, "齐腾军", Errand.Prussia, "pr_art6", "普军第7骑炮连", 24, 520, -280, W, Form.Battery, at: Pru);
    }

    public override BattleSetup Build(Skirmish.Options o)
    {
        _p.Clear(); Orders(); var db = GameDb.Get; var D = LandData.Load(o.Map.Path); int fort = -1; float bd = 60; foreach (var f in D.Forts) if (M0.Hyp(f.X - FarmX, f.Z - FarmZ) is var d && d < bd) { bd = d; fort = f.I; }
        var b = new BattleSetup { Story = this, MapFile = o.Map.Path, Title = o.Map.Id, Seed = o.Seed, Rule = Rule.Hold, TimeLimit = End, Sky = o.Sky, Hour = o.Hour, Wet = true, Point = (CrossX, CrossZ, 60, "十字路口") };
        string[] nat = ["fr", "gb"], name = ["法军", "英荷联军"];
        for (int i = 0; i < 2; i++)
        {
            var c = Skirmish.Palette[i]; var q = i < o.Sides.Count ? o.Sides[i] : null; float z = i == 0 ? 680 : -680;
            b.Factions.Add(new FactionSetup { Nation = nat[i], Era = "nap", Name = name[i], Team = i, Human = q?.Human == true, HomeX = 0, HomeZ = z, HomeDir = i == 0 ? C.PI : 0, Skill = q?.Skill ?? 1, R = c.r, G = c.g, B = c.b, Attacker = i == 0 });
        }
        foreach (var p in _p) { if (p.S.Form == Form.Garrison) { if (fort < 0) { p.S.Form = Form.Line; p.Job = Errand.Line; } else { p.S.Fort = fort; p.S.X = D.Forts[fort].X; p.S.Z = D.Forts[fort].Z; } } b.Factions[p.Fac].Units.Add(p.S); }
        return b;
    }

    public override void Start(Battle b)
    {
        base.Start(b); _by = new Post[b.Units.Count]; var at = new int[2]; foreach (var p in _p) { p.U = b.Fac[p.Fac].Units[at[p.Fac]++]; _by[p.U.Id] = p; if (p.S.Fort >= 0) p.U.Ammo = Rifle; }
        float bd = 60; foreach (var g in b.Goals) if (g.K == GoalK.Fort && M0.Hyp(g.X - FarmX, g.Z - FarmZ) is var d && d < bd) { bd = d; _farm = g; }
    }

    // ---- 每秒 ----
    public override bool Holds => _farm == null || _farm.Owner >= 0 && B.Fac[_farm.Owner].Team == 0;
    public override void Second()
    {
        float t = B.T; B.Setup.Wet = t < Ney;                                       // 上午下过大雨，地还是软的，炮弹弹不起来；到四点才干
        string cried = null; int who = -1; foreach (var p in _p) if (p.At > 0 && t >= p.At && p.U.State == UState.Wait) { B.Arrive(p.U); cried = p.Brig; if (who < 0) who = p.U.Id; if (p.Job == Errand.Prussia) _pru = true; if (p.Job == Errand.Ney) _ney = true; }
        switch (cried)
        {
            case "兰伯特旅": Tell("兰伯特旅从布鲁塞尔方向赶到，在十字路口后面待命", 1, who, true); break;
            case "亚当旅": Tell("亚当旅调到右翼，第52团就在近卫旅旁边", 1, who, true); break;
            case "近卫军": Tell("皇帝把近卫军交给内伊，五个营沿大路西侧出发", 0, who, true); Tell("拿破仑放出了最后的本钱：近卫军正沿大路西侧上来", 1, big: true); break;
            case "齐腾军":
                Tell("齐腾的普鲁士军从帕普洛特那边杀了进来！", big: true); Tell("“有人出卖了我们！”法军右翼动摇了");
                foreach (var u in B.Units) if (u.State == UState.Ok) if (u.Fac == 0) u.Dm(Why.Pru, 9); else u.Morale = MathF.Min(u.MoraleMax, u.Morale + 8); break;
            case not null when _ney: _ney = false; Tell("内伊亲自带着胸甲骑兵和近卫轻骑兵上来了", 0, who, true); Tell("内伊以为英国人在后撤，把胸甲骑兵和近卫轻骑兵压了上来。步兵快结方阵！", 1, big: true); break;
        }
        // 近卫军五个营里退下来两个，全军就散了心
        if (!Broken && t >= Grd) { int bad = 0; foreach (var p in _p) if (p.Job == Errand.Guard && p.U.State is UState.Rout or UState.Gone) bad++; if (bad >= 2) { Broken = true; Tell("“近卫军退了！”喊声传遍法军全线", big: true); foreach (var u in B.Units) if (u.Fac == 0 && u.State == UState.Ok) u.Dm(Why.Guard, 26); } }
        foreach (var p in _p)
        {
            if (p.S.Fort < 0 || p.U.State != UState.Ok || p.U.Form != Form.Garrison) continue; var u = p.U;
            if (!_low && u.Ammo < Rifle * .3f) { _low = true; Tell("拉海圣守军的子弹只剩三成，来复枪弹送不上来", 1, u.Id, true); }
            if (!_dry && (u.Ammo <= 0 || u.Spent)) { _dry = true; u.Dm(Why.Ammo, 22); Tell("拉海圣守军打光了子弹，只剩刺刀", 1, u.Id, true); }
        }
    }

    public bool Prussians => _pru;
    public override string Held => "法军同时控制拉海圣与十字路口，联军中央被切断"; public override string Dark => "天黑了，盟军守住了山脊，普鲁士军也到了";
}
