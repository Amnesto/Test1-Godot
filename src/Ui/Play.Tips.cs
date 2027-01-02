using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 提示里的话：打不打得着、好不好走、房子里有谁、为什么不开火、士气为什么掉
public sealed partial class Play
{
    // 行军快慢：步兵、散兵、骑兵、火炮、战象、战车；0 过不去。COV 是挡枪弹箭矢：打中的机会乘这个数（网页版 tac.js）
    static readonly float[][] TV = [[1, 1, 1, 1, 1, 1], [.74f, .92f, .5f, .42f, .72f, .3f], [.9f, 1, .84f, .7f, 1, .6f], [.5f, .55f, .55f, .35f, .75f, .35f], [0, 0, 0, 0, 0, 0], [.5f, .6f, .34f, .2f, .4f, .18f], [1.06f, 1.06f, 1.05f, 1.3f, 1, 1.15f], [1, 1, 1, 1, 1, 1], [0, 0, 0, 0, 0, 0], [.5f, .7f, .45f, .25f, .85f, .15f], [.66f, .85f, .42f, .25f, .5f, .2f], [1, 1, 1, 1, 1, 1], [.8f, .85f, .65f, .6f, .5f, .5f], [.68f, .75f, .5f, .3f, .7f, .25f], [.95f, 1, .8f, .5f, .95f, .5f], [.3f, .4f, .15f, .12f, .5f, .1f]];
    static readonly float[] COV = [1, .58f, .86f, 1, 1, 1, 1, 1, 1, .68f, .72f, .9f, 1, .95f, .8f, .5f]; static readonly string[] KN = ["步兵", "散兵", "骑兵", "火炮", "战象", "战车"];
    static string LT(int g) => g switch { 1 => "整队站进去、不开火，敌人走近了才看得见；炮要靠人推马拽，很慢", 14 => "树稀，藏不住人", 3 => "能蹚过去，队形会散", 4 => "过不去，走桥或渡口", 5 => "陷脚，炮和车尤其慢", 7 => "队伍自己收成窄纵队过桥，过去再展开", 8 => "要绕过去，挡视线和弹道", 9 => "翻得过去，蹲在后面挡枪弹", 11 => "步兵可以进去驻守", 13 => "泥水没过脚踝", 15 => "能翻，但很慢", _ => "" }; static string GT(int g) => g switch { 1 => "树林里走得慢，挡视线", 2 => "灌木挡视线", 3 => "蹚水，走得很慢", 4 => "水深，过不去", 5 => "烂泥，走得很慢，坦克会陷", 10 => "乱石坡，走得慢", _ => "" };
    static int Kc(Kind K) => K.Big switch { BigK.Elephant => 4, BigK.Chariot => 5, _ => K.Cls switch { Cls.Cav => 2, Cls.Art => 3, Cls.Gen => K.Horse ? 2 : 0, _ => K.Skirm > 0 ? 1 : 0 } };
    readonly StringBuilder _b = new(); void Ln(string t, char k = ' ') { if (_b.Length > 0) _b.Append('\n'); if (k == ' ') { _b.Append(t); return; } _b.Append("[color=").Append(Look.Hex(k switch { 'g' => Look.Good, 'b' => Look.BadT, 'd' => Look.Dim, _ => Look.Note })).Append(']').Append(t).Append("[/color]"); }

    // 这会儿该显示什么提示。没有返回 null
    public string Tip(int over)
    {
        _b.Clear(); int u = over >= 0 ? over : !OverGui && !Busy_ && Mode != Md.Bomb ? Hov : -1; if (u >= 0 && Live(u) && (S.Shown(u) || Friend(u))) { UnitTip(u); return _b.ToString(); } if (OverGui || Busy_ && !Lining && !Carrying || Obs || Ended) return null;
        if (Mode == Md.Bomb) { BombTip(); return _b.Length > 0 ? _b.ToString() : null; } if (Mode == Md.Air) { AirTip(); return _b.Length > 0 ? _b.ToString() : null; } if (Now - _hovT < .05 && _hovM != Mp || Sel.Count == 0 || !GndOk) return null; var G = Ground_(); if (G.Count == 0) return null; if (HovHouse >= 0 && !Busy_) HouseTip(HovHouse, G); else LandTip(G); return _b.Length > 0 ? _b.ToString() : null;
    }
    void UnitTip(int i)
    {
        var u = U[i]; var K = u.K; ref var q = ref S.B.U[i]; bool foe = !Friend(i); var o = foe ? Order.Of(q.Ord) : OrderOf(i); var (st, _) = Txt.Stat(S, i, o, !foe); string f = K.Modern ? "" : Txt.FormName(q.Form, K); Ln($"[b]{Look.Esc(u.Name)}[/b]"); string cnt = K.Cls == Cls.Veh ? $"乘员 {q.N}" : K.Cls == Cls.Air ? Txt.Count(S, i) : $"{q.N} {Txt.Qty(K)}"; Ln((S.Setup.Factions.Count > 2 ? FacName(u.Fac) + "，" : "") + $"{Look.Esc(K.Label)}，{cnt}，{(q.State == UState.Rout ? "溃退中" : f != "" && f != st ? f + "，" + st : st)}", 'd');
        if (!foe && q.FpvMax > 0)
        {
            var state = Txt.FpvState(q);
            Ln($"FPV 余机 {q.FpvStock}/{q.FpvMax} 架" + (state == "" || state == st ? "" : $"，{state}"), 'n');
            if (q.FpvStock > 0) Ln($"攻击距离 {K.Near:0}–{K.Range:0} 米。停稳后右键指定地面敌军，或开启自由开火。");
        }
        if (q.State == UState.Ok && K.Cls is not (Cls.Veh or Cls.Air)) { var w = foe ? "" : Whys(i, 2); Ln($"士气 [color={Look.Hex(Look.Morale(q.Morale))}]{Txt.Mood(q.Morale)}[/color]{(w != "" ? $"（{w}）" : "")}"); } if (foe && q.State != UState.Rout && !Obs) Judge(i); else if (!foe && q.Low && q.FpvMax == 0) Ln(K.Cls == Cls.Art ? "炮弹快打光了" : "子弹不多了", 'b');
    }
    // 账本里最近掉得最多的几样
    public string Whys(int i, int n) { var L = _p[i].Led; if (L == null) return ""; int a = -1, b = -1; for (int k = 0; k < L.Length; k++) if (L[k] > 1.2f) { if (a < 0 || L[k] > L[a]) { b = a; a = k; } else if (b < 0 || L[k] > L[b]) b = k; } if (a < 0) return ""; var t = Txt.Reason(a, U[i].K.Modern); return n < 2 || b < 0 ? t : t + "、" + Txt.Reason(b, U[i].K.Modern); }

    // 选中的部队打这支敌人会怎样
    void Judge(int e)
    {
        var E = U[e].K; ref var q = ref S.B.U[e]; var G = Ground_();
        if (G.Count == 1 && S.B.U[G[0]].FpvMax > 0)
        {
            int id = G[0];
            ref var team = ref S.B.U[id];
            if (team.FpvBusy && team.FpvStock == 0) { Ln("正在操控最后一架无人机", 'n'); return; }
            if (E.Cls == Cls.Air && team.FpvStock > 0) { Ln("FPV 无人机只能攻击地面部队", 'n'); return; }
            if (team.FpvStock > 0)
            {
                int reach = Reach(id, e, out float dist);
                var k = U[id].K;
                Ln($"目标距小组 {dist:0} 米，FPV 攻击距离 {k.Near:0}–{k.Range:0} 米", 'd');
                if (reach != 0) Ln(reach == 1 ? "目标在射程外，右键指定后小组会先接近" : "目标太近，不能出动无人机", 'n');
                else Ln("右键指定目标。无人机可越过低矮障碍，途中仍可能撞毁", 'g');
                if (Txt.FpvState(team) is { Length: > 0 } state) Ln($"无人机{state}", 'n');
                return;
            }
            Ln("无人机已用完，只剩小组自卫武器", 'n');
        }
        if (E.Cls == Cls.Air) { Ln(G.Exists(i => U[i].K.Aa) ? "打得着，会自己朝它开火" : "步枪和机枪会自己朝它打，用不着下令；要把它赶走，叫战斗机来空优巡逻（V）", 'n'); return; } if (G.Count == 0) { if (Sel.Any(i => Plane(U[i].K))) Ln("点一下，飞机就冲着它去", 'g'); return; }
        int n = 0, ok = 0, best = -1, bk = 9; float bd = 1e9f; foreach (var i in G) { if (RangeOf(i, out _) <= 0 || S.B.U[i].Spent) continue; n++; int k = Reach(i, e, out float d); if (k == 0) ok++; if ((k == 0) == (bk == 0) ? d < bd : k == 0) { bd = d; best = i; bk = k; } } int fc = best >= 0 ? Face(best, e) : 0;
        if (n > 1) Ln(ok > 0 ? $"{n} 支里有 {ok} 支打得着" : "现在都打不着", ok > 0 ? 'g' : 'n'); if (n == 1 || n > 0 && ok == 0) { var K = U[best].K; float r = RangeOf(best, out _); Ln(bk switch { 0 => $"打得着，距离 {bd:0} 米" + (!K.Modern && K.Cls == Cls.Art && bd < 175 ? "，用霰弹" : !K.Modern && K.Cls != Cls.Art && bd < 62 ? "，近距离命中高" : ""), 1 => $"还差 {MathF.Ceiling(MathF.Max(1, bd - r)):0} 米进射程", 2 => UsesFpv(best) ? "目标太近，不能出动无人机" : "太近，曲射炮打不了", 3 => K.Modern ? "中间有东西挡着，看不见" : "地形挡住，看不见", 4 => "友军挡住了射界", 5 => "不在正面，需要转向", _ => "拿它没办法" }, bk == 0 ? 'g' : 'n'); }
        if (E.Cls == Cls.Veh) { var V = S.Db.Veh[E.Vh]; var v = q.Veh >= 0 ? S.B.Vehs[q.Veh] : default; if (v.Burning) Ln("它着火了，车组正在弃车", 'g'); else if (v.Immobile) Ln("它动不了了，绕到侧后收拾它", 'g'); float arm = V.Arm?[0] ?? 0; bool pen = G.Exists(i => Pierce(U[i].K, arm)); Ln(pen ? "你选的这支能打穿它，打侧面、背后更狠" : arm > 9 ? "步枪机枪打不穿：用火炮直瞄、反坦克武器、坦克炮，或者贴上去扔手榴弹" : "装甲薄，重机枪近处也能打穿", pen ? 'g' : arm > 9 ? 'b' : 'n'); return; }
        if (E.Modern) { int h = _p[e].InH >= 0 ? _p[e].InH : Txt.InHouse(S, e); if (h >= 0 && OnTop(h)) { Ln("守在城墙上，有垛墙挡着：右键点墙，架梯子上去夺；炮能把墙轰塌", 'n'); return; } if (h >= 0) { Ln("守在屋里，外头的枪弹多半打不中", 'n'); int A = 0; foreach (var i in G) if (U[i].Cls == Cls.Inf && U[i].K.Modern) A += S.B.U[i].N; if (A > 0) Ln(A >= q.N * 2.5f ? $"{A} 人对 {q.N} 人：右键点房子，冲进去夺" : $"右键点房子就冲进去夺；{A} 人对 {q.N} 人，人手偏少，最好凑到三倍", A >= q.N * 2.5f ? 'g' : 'b'); } else if (q.Cover > .6f) Ln("躲在掩体后，枪弹多半打不中：绕到侧面，或用迫击炮、手榴弹", 'n'); else if (q.Cover < .25f && E.Cls != Cls.Art) Ln("没遮没挡，正好打", 'g'); if (q.Sup > 60) Ln("被压得抬不起头，趁现在冲上去", 'g'); else if (E.Mg && G.Exists(i => U[i].Cls == Cls.Inf)) Ln("机枪，正面别硬冲：先压住它，再从侧面上", 'b'); return; }
        bool cv = G.Exists(i => U[i].Cls == Cls.Cav && U[i].K.Range <= 0 && U[i].Big == BigK.No), ml = G.Exists(i => U[i].Cls == Cls.Inf && (U[i].K.Range <= 0 || S.B.U[i].Spent)), beast = G.Exists(i => U[i].Big != BigK.No); int near = G.OrderBy(i => Dist(i, e)).First(); if (best < 0) fc = Face(near, e); if (E.Big == BigK.Elephant) { Ln("最怕投枪：打疼了会发狂，掉头踩自己人", 'g'); if (cv) Ln("战马怕象，靠近了会慌", 'b'); if (ml) Ln("列成横队站稳别动，队伍会让开通道；等它慢下来再围上去", 'n'); return; } if (E.Big == BigK.Chariot) { Ln(q.Speed < 2.2f ? "战车停住了，正是围上去的时候" : "站稳别动，让它从队缝里穿过去；散兵最好躲", 'n'); return; }
        if (q.Form == Form.Garrison && OnTop(_p[e].InH)) Ln(ml ? "守在城墙上：右键点他们，刀矛步兵会架梯子爬上去" : "守在城墙上，有垛墙挡着，得让刀矛步兵架梯子上去", 'n'); else if (q.Form == Form.Garrison) Ln("躲在墙后，枪弹多半打不中，得冲进去", 'n'); else if (fc > 0 && ok > 0) Ln($"打在{Txt.Side3[fc]}，士气掉得更快", 'g'); if (ml && E.Cls != Cls.Cav) { if (fc > 0) Ln($"冲{Txt.Side3[fc]}，威力大增", 'g'); else if (E.Pike) Ln("正面是枪林，硬顶伤亡大", 'n'); }
        if (beast) { if (q.Form == Form.Skirm) Ln("散得开，踩不到几个", 'n'); else if (E.Pike && fc == 0) Ln("枪阵正面，牲口不肯往枪尖上撞", 'b'); else if (E.Cls == Cls.Inf) Ln("挤在一起，正好踩", 'g'); }
        if (cv) { if (q.Form == Form.Square) Ln("方阵，骑兵冲不动", 'b'); else if (E.Pike && fc == 0) Ln("枪阵正面，骑兵冲不动", 'b'); else if (fc == 0 && E.Wall) Ln(E.Spear ? "矛阵站稳了，正面冲不动" : "盾墙合拢了，正面冲不动", 'b'); else if (E.Acav) Ln("长刀大斧专砍战马，冲上去要吃亏", 'b'); else if (q.Form == Form.Garrison) Ln("守在里头，骑兵冲不进去", 'b'); else if (fc > 0) Ln($"能冲{Txt.Side3[fc]}，威力大增", 'g'); else if (q.Form == Form.Skirm && E.Cls == Cls.Inf) Ln("散兵，骑兵一冲就散", 'g'); else Ln("迎着正面冲", 'n'); if (G.Exists(i => U[i].Cls == Cls.Cav && S.B.U[i].Fat > .6f)) Ln("战马太累，冲击力大减", 'b'); }
    }
    // 手里的家伙穿不穿得透这么厚的钢（近处、正面）
    bool Pierce(Kind K, float mm) { if (K.Cls == Cls.Veh) return Array.Exists(S.Db.Veh[K.Vh].W, w => w.Gun?.P0 > mm || w.Ap > mm || w.K == 'r'); if (K.Msl != null || K.At || K.PenMm is { Length: > 0 } p && p[0] > mm) return true; if (K.Cls == Cls.Art && S.Db.Gun.TryGetValue(K.GunKey ?? "", out var g) && g.P0 > mm) return true; if (!K.Modern) return false; foreach (var a in K.Sq) if (S.Db.Arm.TryGetValue(a, out var A) && A.Ap > mm) return true; return K.Rl || K.Fst > 0; }
    void LandTip(List<int> G)
    {
        int g = S.Ground.At(Gnd.X, Gnd.Z); if (g is 0 or 6) foreach (var (a, b) in new[] { (1.8f, 0f), (-1.8f, 0f), (0f, 1.8f), (0f, -1.8f) }) { int k = S.Ground.At(Gnd.X + a, Gnd.Z + b); if (k is 9 or 15) { g = k; break; } } float cr = S.Ground.CropAt(Gnd.X, Gnd.Z); var cl = G.FindAll(i => !U[i].K.Modern); var mo = G.FindAll(i => U[i].K.Modern); if (HovFort >= 0 && cl.Count > 0) { var F = S.Land.Forts[HovFort]; Ln($"[b]{F.Name}[/b]"); Ln("步兵可以进去驻守"); int who = -1; for (int i = 0; i < U.Length; i++) if (Live(i) && S.Shown(i) && S.B.U[i].Form == Form.Garrison && M0.Hyp(S.B.U[i].X - F.X, S.B.U[i].Z - F.Z) < MathF.Max(F.W, F.D)) who = i; if (who >= 0) Ln($"现在由{(Friend(who) ? "" : "敌军 ")}{U[who].Name}守着", Friend(who) ? 'g' : 'b'); return; }
        if (cl.Count > 0 && (g != 0 || cr > .3f)) { Ln($"[b]{(g == 0 ? "庄稼地" : Txt.Ground[g])}[/b]"); var ks = cl.Select(i => Kc(U[i].K)).Distinct().OrderBy(k => k); var t = string.Join("，", ks.Select(k => { float v = TV[g][k]; return v <= 0 ? KN[k] + "过不去" : MathF.Abs(v - 1) < .02f ? KN[k] + "照常走" : v > 1 ? KN[k] + "走得快些" : $"{KN[k]}只有平地的 {v * 100:0}%"; })); Ln(t); if (LT(g) is { Length: > 0 } l) Ln(l, 'n'); if (COV[g] < .97f) Ln($"枪弹箭矢少中 {(1 - COV[g]) * 100:0}%", 'g'); if (cr > .8f) Ln("庄稼高，趴下就看不见", 'n'); }
        if (mo.Count == 0 || cl.Count > 0) return; if (CovMen > 0 && CovText != null) { Ln($"[b]{(g == 0 ? "空地" : Txt.Ground[g])}[/b]"); if (CovN > 0) Ln($"{CovMen} 人里 {CovN} 人有掩体：{CovText}", CovN >= CovMen * .8f ? 'g' : 'n'); else Ln("附近没有掩体，顶不住时只能就地卧倒", 'b'); } else if (GT(g) != "") Ln($"[b]{Txt.Ground[g]}[/b]"); if (GT(g) is { Length: > 0 } w) Ln(w, 'n'); if (g == 1 && mo.Exists(i => U[i].Cls == Cls.Veh)) Ln("坦克在林子里走不快", 'n');
    }
    void HouseTip(int h, List<int> G)
    {
        if (S.Land.Houses[h].Top != null && !(S.Ground.Houses[h]?.Razed ?? false)) { WallTip(h, G); return; } var H = S.Land.Houses[h]; var P = H.Rooms; var hurt = S.Ground.Houses[h]; Ln($"[b]{(H.Ruined ? "断墙" : P != null ? "房子" : "房屋")}[/b]"); if (P == null) { Ln(H.Ruined ? "只剩断墙，可以躲在墙后" : G.Exists(i => U[i].K.Modern) ? "这栋进不去，只能守在外头" : "要绕过去，挡视线和弹道", 'n'); return; } int nf = 1; foreach (var r in P.Rm) nf = Math.Max(nf, r.F + 1); int nw = P.Wins?.Length ?? 0; Ln($"{nf} 层 {P.Rm.Length} 间，{nw} 个窗口", 'n'); int me = 0, he = 0; for (int i = 0; i < S.B.In.Length; i++) if (S.B.In[i] == h && S.B.Alive[i] != 0) { int u = OwnerOf(i); if (Friend(u)) me++; else if (S.Shown(u)) he++; } if (me > 0) Ln($"里头有我方 {me} 人", 'g'); if (he > 0) Ln($"看得见的敌人 {he} 个", 'b'); if (me > 0 && he > 0) Ln("正在逐屋争夺，两边都有人，谁也不算占住", 'b'); if (hurt != null && hurt.Fire > .12f) Ln(hurt.Fire > .26f ? "烧起来了，里头待不住人" : "着火了，火再大人就得撤出来", 'b');
        if (G.Exists(UsesFpv)) Ln(he > 0 ? "FPV 小组会攻击已发现的守军，墙体可能挡住无人机" : "FPV 小组可从房屋窗口放飞", 'n');
        int n = 0, storm = 0; bool all = true; foreach (var i in G) if (U[i].K.Modern && OnFoot(U[i].K)) { n += S.B.U[i].N; if (U[i].Cls == Cls.Inf && !U[i].K.Snp && !U[i].K.FoeV && !UsesFpv(i)) storm += S.B.U[i].N; if (_p[i].InH != h) all = false; } if (n == 0) { if (he > 0) Ln("右键：朝它开火；炮能把墙轰开、把楼打塌", 'n'); return; } if (he > 0) { if (storm > 0) Ln($"右键：贴墙、破门、扔手榴弹，冲进去逐屋夺。{storm} 人对看得见的 {he} 人{(storm >= he * 2.5f ? "，够了" : "，人手偏少，最好三倍")}", storm >= he * 2.5f ? 'g' : 'b'); else Ln("右键：朝它开火", 'n'); } else if (all) Ln(nf > 1 ? "已经守在里头。G 选守楼上还是底层" : "已经守在里头", 'g'); else { int c = Room(h); if (c <= 0) Ln("里头已经站满了", 'b'); else Ln($"右键进驻：{n} 人里能站下 {Math.Min(n, c)} 人。G 选守楼上还是底层", c >= n ? 'g' : 'n'); }
    }
    void WallTip(int h, List<int> G)
    {
        var H = S.Land.Houses[h]; var T = H.Top; bool gate = H.K == "gate", ok = OnTop(h) && Walls.Whole(S.Ground, h); Ln($"[b]{(gate ? "城门楼" : "城墙")}[/b]"); Ln($"高 {H.H:0} 米，顶上宽 {T.Zo - T.Zi:0.0} 米", 'n'); if (!ok) { Ln("这一段塌了，能从缺口冲过去，上头站不了人", 'n'); return; } int me = 0, he = 0; for (int i = 0; i < S.B.In.Length; i++) if (S.B.Alive[i] != 0 && Upon(i, h)) { int u = OwnerOf(i); if (Friend(u)) me++; else if (S.Shown(u)) he++; } if (me > 0) Ln($"上头有我方 {me} 人", 'g'); if (he > 0) Ln($"上头看得见的敌人 {he} 个", 'b');
        int n = 0, st = 0, all = 0; foreach (var i in G) if (CanIn(i, h)) { n += S.B.U[i].N; if (U[i].K.Modern || U[i].K.Range <= 0 || S.B.U[i].Spent) st += S.B.U[i].N; if (_p[i].InH >= 0 && S.Ground.Same(_p[i].InH, h)) all++; } if (n == 0) { Ln(he > 0 ? "右键：朝它开火；炮能把墙轰塌" : "步兵能上去守", 'n'); return; }
        if (he > 0) { Ln(st > 0 ? $"右键：架云梯爬上去夺，或者从台阶往上冲。{st} 人对看得见的 {he} 人" : "右键：朝墙上开火；要夺下来，得让刀矛步兵上", st >= he * 2.5f ? 'g' : 'b'); return; } int c = Room(h); if (c <= 0) Ln("上头已经站满了", 'b'); else Ln(all > 0 ? "右键：沿墙挪到这一段" : $"右键上墙：{n} 人里能站下 {Math.Min(n, c)} 人，从里侧的台阶上去，躲在垛墙后头打", c >= n ? 'g' : 'n');
    }
    void BombTip()
    {
        if (!GndOk) return; int n = 0, ok = 0; float bd = 1e9f; foreach (var i in Ground_()) if (Gunner(i)) { n++; ref var q = ref S.B.U[i]; float d = M0.Hyp(Gnd.X - q.X, Gnd.Z - q.Z), r = RangeOf(i, out float near); bd = MathF.Min(bd, d); if (d <= r && d >= near && (Lobs(U[i].K) || S.Ground.Los(q.X, q.Z, Eye(i), Gnd.X, Gnd.Z, 1))) ok++; } if (HovHouse >= 0 && _dg != Dg.Bomb) { var H = S.Land.Houses[HovHouse]; Ln("[b]专打这栋房子[/b]"); if (H.Mat.T > 0) Ln($"墙厚 {H.Mat.T * 100:0} 厘米", 'd'); } else Ln($"[b]轰击半径 {BombR:0} 米[/b]"); if (Sel.Any(SelectedPlane))
        {
            bool guided = Sel.Any(i => SelectedPlane(i) && S.Db.Air[U[i].K.Ac].Raw.TryGetProperty("cep", out _));
            Ln(guided ? "点地集中投弹，拖圈让制导炸弹分配给圈内已发现的敌军" : "空袭瞄准圈内，弹着可能偏出。请让友军远离目标区", 'n');
        } if (n > 0) Ln(ok == n ? $"{n} 支都够得着，最近的 {bd:0} 米" : ok > 0 ? $"{n} 支里 {ok} 支够得着" : "现在都够不着：太远、太近，或者被挡住", ok > 0 ? 'g' : 'b'); foreach (var u in U) if (Friend(u.Id) && Live(u.Id) && u.Cls != Cls.Air && M0.Hyp(S.B.U[u.Id].X - (_dg == Dg.Bomb && _on ? _g0.X : Gnd.X), S.B.U[u.Id].Z - (_dg == Dg.Bomb && _on ? _g0.Z : Gnd.Z)) < BombR + 14 + S.B.U[u.Id].Hw) { Ln($"{u.Name} 离得太近，会伤到自己人", 'b'); break; }
    }
    void AirTip()
    {
        int f = -1; foreach (var i in Sel) if (Plane(U[i].K)) { f = i; break; } if (f < 0) return; var A = S.Db.Air[U[f].K.Ac]; Ln($"[b]{U[f].Name}[/b]"); if (CapMode && !A.Bm) { Ln("空优巡逻：在这上空绕圈，敌机靠近就去拦"); Ln("点一下就去；按 V 改回对地攻击", 'n'); return; } var b = J.Fs(A.Raw, "bomb"); var r = J.Fs(A.Raw, "rk"); Ln(A.Bm && b is { Length: > 1 } ? $"投弹 {b[0]:0} 公斤 × {b[1]:0}，每架一趟投完" : "俯冲扫射" + (b is { Length: > 1 } ? $"，带 {b[0]:0} 公斤炸弹 {b[1]:0} 枚" : "") + (r is { Length: > 1 } ? $"，火箭弹 {r[1]:0} 枚" : "")); if (A.Hv || A.Bm && A.Big) Ln("弹带很长，会偏出几十米，两百米内别留自己人", 'b'); Ln("点目标或地面出击，拖动定进场方向，按 B 圈选空袭区域", 'n');
    }

    // ---- 信息栏 ---- 为什么不开火
    public string FireWhy(int i)
    {
        var K = U[i].K; ref var q = ref S.B.U[i]; if (q.State != UState.Ok || K.Cls is Cls.Gen or Cls.Air) return ""; bool moving = q.Speed > .25f; var o = OrderOf(i); int tg = q.Tgt; string T(int t) => t >= 0 && t < U.Length && S.Shown(t) ? U[t].K.Modern ? U[t].K.Label : Txt.Short(U[t].Name) : "敌人"; if (q.Engaged) return ""; if (q.RideIn >= 0) return "坐在车上，下车才能打"; if (K.Big == BigK.Elephant && !q.CanFire) return "下令冲锋去踩密集步兵；敌方战马不敢靠近"; if (K.Big == BigK.Chariot && K.Scy) return "只有头一冲厉害：挑乱掉的横队，别碰长枪和散兵";
        if (q.FpvMax > 0)
        {
            if (q.FpvBusy) return q.FpvStock == 0 ? "正在操控最后一架无人机" : "正在操控 FPV 无人机";
            if (q.FpvStock == 0) return "无人机已用完，只剩小组自卫武器";
            if (q.FpvSec > 0) return $"正在准备下一架，还需 {Txt.Sec(q.FpvSec)}";
            if (q.Pinned || q.Sup >= 72) return "小组被压制，无法起飞";
            if (q.FpvBlocked) return "附近起飞受阻，正在寻找空位或窗口";
            if (o.T == Ord.Attack && o.Target >= 0 && o.Target < U.Length)
            {
                if (!S.Shown(o.Target)) return "目标脱离视野";
                int reach = Reach(i, o.Target, out float dist);
                return reach switch
                {
                    1 => "小组正向目标接近，进入射程后再起飞", 2 => "目标太近，不能出动无人机",
                    6 => "FPV 无人机只能攻击地面部队",
                    _ when q.Speed >= .6f || q.Still < 1 => "小组停稳后才能起飞", _ => $"指定目标为{T(o.Target)}，距离 {dist:0} 米"
                };
            }
            if (q.Speed >= .6f || q.Still < 1 && !Deploy || o.T == Ord.Move) return "小组停稳后才能起飞";
            return WillOf(i) ? "自动攻击已发现的地面敌军，右键可指定目标" : "已停火，右键指定地面目标";
        }
        float r = RangeOf(i, out _); if (r <= 0) return K.Modern ? "" : K.Pike ? "长枪阵，正面顶得住骑兵" : K.Spear ? moving ? "走动时阵形松，先别让骑兵碰上" : "矛尖朝外，正面顶得住骑兵" : K.Wall ? moving ? "站定才能合拢盾墙" : "盾墙合拢，箭射不透，骑兵撞不开" : K.Acav ? "专砍马腿，骑兵别想占便宜" : K.Cls == Cls.Cav ? "" : "短兵，贴上去才能打"; if (!WillOf(i) && o.T != Ord.Attack) return "已下令停火"; if (q.Spent) return K.Cls == Cls.Art ? "弹药打光" : K.Jn > 0 ? "投枪掷光了，只能贴上去打" : "子弹打光了"; if (K.Modern && q.Pinned) return "被火力压住，抬不起头"; if (K.Cls == Cls.Art && q.GunN > 0) { var g = S.B.Guns[q.GunO]; if (g.Limbered) return "牵引着走，到了地方放下炮才能打"; if (moving && !K.Mg) return "移动中不能开炮"; if (!g.Set && K.Modern) return "正在架设"; }
        if (o.T == Ord.Bomb) return o.House >= 0 ? "正在炮击那栋房子" : "正在炮击那片地方"; if (tg >= 0 && q.CanFire) { float d = Dist(i, tg); return $"正在打 {T(tg)}，{d:0} 米"; } if (S.B.T - q.ShotT < 3 && tg >= 0) return $"正在打 {T(tg)}"; if (!K.Modern && moving && K.Cls != Cls.Cav && K.Skirm == 0) return "行进中不开火"; int e = -1, why = 6; float bd = 1e9f; for (int k = 0; k < U.Length; k++) if (Enemy(k) && S.B.U[k].State == UState.Ok && U[k].Cls != Cls.Air) { int w = Reach(i, k, out float d); if (w == 6) continue; if (w == 0) { e = k; why = 0; bd = d; break; } if (d < bd) { bd = d; e = k; why = w; } } if (e < 0) return "没有看得见的敌人"; return why switch { 0 => K.Modern ? $"{T(e)} 在 {bd:0} 米，正要开火" : "正在整队，站稳就开火", 1 => K.Modern ? "看得见的敌人都在射程外" : $"射程内没有敌人，最近的在 {bd:0} 米", 2 => "敌人太近，曲射炮打不了", 3 => "地形挡着，看不见敌人", 4 => "友军挡住了射界", 5 => "敌人不在正面，需要转向", _ => "" };
    }
    // 士气在掉还是在涨
    public (string t, Color c) MorLine(int i) { ref var q = ref S.B.U[i]; if (q.State != UState.Ok || U[i].Cls is Cls.Veh or Cls.Air) return ("", Look.Dim); var w = Whys(i, 2); if (q.MoraleTrend < -.05f) return (w == "" ? "士气在掉" : "士气在掉：" + w, Look.BadT); if (q.MoraleTrend > .05f && q.Morale < q.MoraleMax - 4) return ("士气回升" + (_p[i].Gen ? U[i].K.Modern ? "，连长在旁边" : "，将军在旁边" : ""), Look.Good); return ("", Look.Dim); }
}
