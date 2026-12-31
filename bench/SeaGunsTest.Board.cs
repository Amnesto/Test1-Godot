using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 接舷、夺船、夺回来、降旗、弃船救人，和每一步都要对得上的人账
public static partial class SeaGunsTest
{
    // 人账：每条船自己的八样加起来是全船的人；在外面的总数等于各条甲板上别船来的人；每条联结两头的数和甲板上的一致
    static string Audit(SeaBattle b)
    {
        int away = 0, deck = 0, sea = 0, raft = 0; foreach (var s in b.Ships) { ref var c = ref s.Men; if (c.All != c.Fit + c.Hurt + c.Dead + c.Sea + c.Taken + c.Left + c.Away) return $"{b.T:0.0} 秒 {s.Name}：{c.All} 人对不上 {c.Fit}+{c.Hurt}+{c.Dead}+{c.Sea}+{c.Taken}+{c.Left}+{c.Away}"; if (c.Fit < 0 || c.Hurt < 0 || c.Dead < 0 || c.Sea < 0 || c.Taken < 0 || c.Left < 0 || c.Away < 0 || c.Far < 0 || c.Far > c.Taken) return $"{b.T:0.0} 秒 {s.Name}：有负数 能{c.Fit} 伤{c.Hurt} 死{c.Dead} 水{c.Sea} 俘{c.Taken} 救{c.Left} 外{c.Away} 远{c.Far}"; away += c.Away; sea += c.Sea; for (int f = 0; f < SeaC.MaxFac; f++) { if (s.Deck.Men[f] < 0 || s.Deck.Lost[f] < 0) return $"{b.T:0.0} 秒 {s.Name} 甲板上第 {f} 方有负数"; deck += s.Deck.Men[f] + s.Deck.Lost[f]; } int posts = 0; foreach (int p in s.Posts) { if (p < 0) return s.Name + " 岗位有负数"; posts += p; } }
        if (away != deck) return $"{b.T:0.0} 秒：在外面 {away} 人，甲板上 {deck} 人"; foreach (ref var q in b.Rafts.Span) { if (q.K != 0 || q.Men is <= 0 or > 60) return $"{b.T:0.0} 秒：落水组 {q.Id} 类型 {q.K}，人数 {q.Men}"; raft += q.Men; } if (raft != sea) return $"{b.T:0.0} 秒：落水 {sea} 人，水面上 {raft} 人";
        var g = b.Sys.Guns; Span<int> on = stackalloc int[b.Ships.Length * SeaC.MaxFac]; for (int i = 0; i < g.LinkN; i++) { ref var l = ref g.Links[i]; if (l.OnA < 0 || l.OnB < 0) return "联结上有负数"; on[l.B * SeaC.MaxFac + b.Ships[l.A].Fac] += l.OnA; on[l.A * SeaC.MaxFac + b.Ships[l.B].Fac] += l.OnB; } foreach (var s in b.Ships) for (int f = 0; f < SeaC.MaxFac; f++) if (on[s.Id * SeaC.MaxFac + f] != s.Deck.Men[f] + s.Deck.Lost[f]) return $"{b.T:0.0} 秒 {s.Name} 甲板上第 {f} 方 {s.Deck.Men[f]}+{s.Deck.Lost[f]}，联结上记着 {on[s.Id * SeaC.MaxFac + f]}"; return null;
    }

    // 几条船靠在一起，下令接舷，打到分出结果。gap 船舷隔几米
    static SeaBattle Side(string sides, uint seed, Action<SeaBattle> plan, float sec, Func<SeaBattle, bool> stop, Action<SeaBattle> init = null, List<Ev> evs = null, List<string> bad = null)
    {
        var b = SeaField.Make(sides, null, seed); init?.Invoke(b); for (int i = 0; i < sec * 10 && !b.Over; i++) { foreach (var s in b.Ships) s.Plan.ByPlayer = true; plan(b); b.Step(); if (bad != null && bad.Count < 3) { var w = Audit(b); if (w != null) bad.Add(w); } evs?.AddRange(b.Events); b.Events.Clear(); if (stop(b)) break; } return b;
    }
    // 把 t 放在 s 的左舷（side=1）或右舷（−1），船舷之间隔 gap 米，同向
    static void Beside(SeaShip s, SeaShip t, int side, float gap, float ahead = 0) { Put(s, s.P.X, s.P.Z, s.P.Dir, 0); float d = (s.H.HalfAt(0, 1) + t.H.HalfAt(0, 1) + gap) * side; var p = s.A.World(new Vector3(d, 0, ahead)); float y = t.P.Y; Put(t, p.X, p.Z, s.P.Dir, 0); t.P.Y = y; t.A = new Axes(t.P); }
    static void Attack(SeaShip s, SeaShip t) { s.Plan.Act = Act.Board; s.Plan.Tgt = t.Id; s.Plan.HasGo = false; s.Plan.Fire = FireP.Hold; s.Plan.Speed = 0; s.Plan.Dir = s.P.Dir; }
    static void Defend(SeaShip s) { s.Plan.Act = Act.Hold; s.Plan.Fire = FireP.Hold; s.Plan.Speed = 0; s.Plan.Dir = s.P.Dir; }

    // 一对一：a 靠上 b 去跳帮。打几次，看谁赢、多久、各死伤几成
    static void Duel(string a, string c, int n, out float win, out float time, out float la, out float lb, bool say = true)
    {
        win = time = la = lb = 0; int w = 0, hooked = 0; float hook = 0; var bad = new List<string>(); for (int k = 0; k < n; k++)
        {
            bool tied = false; var b = Side(a + "," + c, (uint)(5 + k * 3), q => { Attack(q.Ships[0], q.Ships[1]); Defend(q.Ships[1]); q.Ships[1].Plan.Tgt = 0; }, 3600, q => { if (!tied && q.Sys.Guns.LinkN > 0) { tied = true; hook += q.T; hooked++; } return q.Ships[1].Own == 0 || !q.Ships[0].Fights || q.Ships[0].Own != 0; }, q => Beside(q.Ships[0], q.Ships[1], 1, 3), null, bad); var s = b.Ships[0]; var t = b.Ships[1]; if (t.Own == 0) { w++; time += b.T; } la += (s.Men.Dead + s.Men.Hurt) / (float)s.Men.All; lb += (t.Men.Dead + t.Men.Hurt) / (float)t.Men.All;
        }
        win = w / (float)n; time /= Math.Max(1, w); la /= n; lb /= n; Ok(bad.Count == 0, $"{a} 跳 {c}：{(bad.Count > 0 ? bad[0] : "")}"); if (say) Console.WriteLine($"    {a} 跳 {c}：{n} 次夺下 {w} 次，{hook / Math.Max(1, hooked):0} 秒钩上，夺船用 {time / 60:0.0} 分钟，攻方死伤 {la * 100:0}%，守方 {lb * 100:0}%");
    }
    static void Duels(string[] a) { if (SeaField.Num(a, "see", 0) > 0) { var b = Side(SeaField.Arg(a, "a", "gb:nap=b74*1") + "," + SeaField.Arg(a, "b", "fr:nap=f74*1"), 5, q => { Attack(q.Ships[0], q.Ships[1]); Defend(q.Ships[1]); if (q.Tick % 200 == 0) { var g = q.Sys.Guns; var s = q.Ships[0]; var t = q.Ships[1]; Console.WriteLine($"{q.T,5:0} 距 {SeaM.Dist(s.P.X, s.P.Z, t.P.X, t.P.Z) - (s.H.B + t.H.B) / 2:0.0} 钩 {g.LinkN} {(g.LinkN > 0 ? $"死{g.Links[0].Dead} 劲{g.Links[0].Hold:0.0} 过{g.Links[0].OnA}/{g.Links[0].OnB} 绳头相距 {(q.Ships[g.Links[0].A].World(g.Links[0].Pa) - q.Ships[g.Links[0].B].World(g.Links[0].Pb)):0.0} 歇到 {g.Links[0].RestA}/{g.Links[0].RestB} 甲板装 {t.H.Deck:0} 能打 {s.Fights}" : "")} 力量比 {g.BoardOdds(s, t):0.00} 反过来 {g.BoardOdds(t, s):0.00}  人 {s.Men.Fit}/{t.Men.Fit} 甲板 {t.Deck.On:0.00} 压力 {s.Men.Stress:0.00}/{t.Men.Stress:0.00}"); } }, SeaField.Num(a, "sec", 1200), q => q.Ships[1].Own == 0, q => Beside(q.Ships[0], q.Ships[1], 1, 3)); return; } Duel(SeaField.Arg(a, "a", "gb:nap=b74*1"), SeaField.Arg(a, "b", "fr:nap=f74*1"), (int)SeaField.Num(a, "n", 6), out _, out _, out _, out _); }
    static void Boards()
    {
        Duel("gb:nap=b74*1", "fr:nap=f74*1", 6, out float w1, out float t1, out float la, out float lb); Ok(w1 >= .5f, "英国七十四炮舰跳法国的，多半该赢"); In(t1, 120, 1500, "两条战列舰接舷要几分钟到二十几分钟"); Ok(la < .4f && lb < .4f, "接舷死伤不该过四成"); Duel("ro:rr=ro_5c*1", "ca:rr=ca_5*1", 6, out float w2, out _, out _, out _); Duel("ca:rr=ca_5*1", "ro:rr=ro_5c*1", 6, out float w3, out _, out _, out _); Ok(w2 >= .8f && w3 <= .2f, $"罗马重步兵加吊桥对迦太基五列桨：罗马跳赢 {w2:0%}，迦太基跳赢 {w3:0%}"); Duel("gb:nap=b74*1", "am:nap=am_brg*1", 6, out float w4, out _, out _, out _); Duel("am:nap=am_brg*1", "gb:nap=b74*1", 6, out float w5, out _, out _, out _); Ok(w4 >= .4f && w5 == 0, "大船跳小船赢，双桅船跳不下战列舰");
        // 公式：人多、干舷高、手艺好都占便宜；反过来问正好倒数那个方向
        var b = SeaField.Make("gb:nap=b74*2,fr:nap=f74*1,am:nap=am_brg*1"); var g = b.Sys.Guns; var s = b.Ships[0]; var t = b.Ships[2]; var c = b.Ships[3]; float x0 = g.BoardOdds(s, t); Ok(x0 > g.BoardOdds(t, s), "人强的一方力量比要大"); int fit = s.Men.Fit; s.Men.Fit = fit / 2; Ok(MathF.Abs(g.BoardOdds(s, t) / x0 - .5f) < .03f, "人少一半，力量少一半"); s.Men.Fit = fit; s.Men.Stress = 1.5f; Ok(g.BoardOdds(s, t) < x0, "士气低，力量小"); s.Men.Stress = 0; Ok(g.BoardOdds(c, s) < .4f, "双桅船对战列舰没有胜算");
    }
    // 三方四方挤在一条甲板上：各记各的，同队不互打，占上风的写在 Top，最后只有一家
    static void Three()
    {
        var bad = new List<string>(); int most = 0, tops = 0, own = -1; var taken = new List<string>(); var b = Side("gb:nap=b74*1,fr:nap=f74*1,ru:nap=ru_74*1", 9, q => { Attack(q.Ships[0], q.Ships[1]); Attack(q.Ships[2], q.Ships[1]); Defend(q.Ships[1]); }, 3000, q => { var t = q.Ships[1]; int n = 0; for (int f = 0; f < 3; f++) if (t.Deck.Men[f] > 0) n++; most = Math.Max(most, n + (t.Men.Fit > 0 && t.S != SState.Prize ? 1 : 0)); if (t.Deck.Top != 1) tops++; if (own != t.Own) { own = t.Own; taken.Add($"{q.T:0} 秒归第 {own} 方"); } return t.Own != 1 && q.T > 1500 || q.T > 2900; }, q => { Beside(q.Ships[1], q.Ships[0], 1, 3); Beside(q.Ships[1], q.Ships[2], -1, 3); }, null, bad);
        Ok(bad.Count == 0, "三方接舷人账：" + string.Join("；", bad)); Ok(most == 3, $"一条甲板上应该有过三方，最多 {most} 方"); Ok(tops > 0 && b.Ships[1].Own != 1, "被两家夹着打，应该丢船，Top 要变"); var d = b.Ships[1]; Console.WriteLine($"    英、俄两家一起跳一条法国船：{string.Join("，", taken)}；最后甲板上 英 {d.Deck.Men[0]} 俄 {d.Deck.Men[2]}");
        // 四方：两队，同队的不互打。甲队两家跳乙队一条，乙队另一条来救
        bad.Clear(); int left = 0; b = Side("gb:nap/1=b74*1,ru:nap/1=ru_74*1,fr:nap/2=f74*1,am:nap/2=am_44*1", 4, q => { Attack(q.Ships[0], q.Ships[2]); Attack(q.Ships[1], q.Ships[2]); Defend(q.Ships[2]); Defend(q.Ships[3]); }, 2400, q => { left = q.Ships[2].Own; return left < 2; }, q => { Beside(q.Ships[2], q.Ships[0], 1, 3); Beside(q.Ships[2], q.Ships[1], -1, 3); Put(q.Ships[3], q.Ships[2].P.X, q.Ships[2].P.Z + 120, 0, 0); }, null, bad); var e = b.Ships[2]; Ok(bad.Count == 0, "两队四方人账：" + string.Join("；", bad)); Ok(left < 2, "两家盟友一起跳，应该拿下"); int m0 = e.Deck.Men[0], m1 = e.Deck.Men[1]; Side1(b, 300, bad); Ok(e.Own == left && bad.Count == 0, "同队的两家不许互相夺船：" + string.Join("；", bad)); Console.WriteLine($"    英俄同队跳法国船：归第 {left} 方，夺下时甲板上 英 {m0} 俄 {m1}，五分钟后 英 {e.Deck.Men[0]} 俄 {e.Deck.Men[1]}（各自留押船的，别的回去）"); Ok(e.Deck.Men[0] + e.Deck.Men[1] < (m0 + m1) * .8f, "夺下以后多出来的人应该回自己船");
    }
    static void Side1(SeaBattle b, float sec, List<string> bad) { for (int i = 0; i < sec * 10 && !b.Over; i++) { foreach (var s in b.Ships) Defend(s); b.Step(); b.Events.Clear(); if (bad.Count < 3) { var w = Audit(b); if (w != null) bad.Add(w); } } }

    // 夺回来、押船、降船有人收、俘虏动手
    static void Prizes()
    {
        // 夺下以后自己人来救：船回到原主手里，被俘的又拿起武器
        var bad = new List<string>(); bool lost = false, back = false; int crew = 0, held = 0; var b = Side("gb:nap=b74*1,fr:nap=f74*1+f80*2", 6, q =>
        {
            if (!lost) { Attack(q.Ships[0], q.Ships[1]); Defend(q.Ships[1]); Defend(q.Ships[2]); Defend(q.Ships[3]); }
            else { Defend(q.Ships[0]); Attack(q.Ships[2], q.Ships[1]); Attack(q.Ships[3], q.Ships[1]); }
        }, 5000, q => { var t = q.Ships[1]; if (!lost && t.Own == 0) { lost = true; crew = t.Hands; held = t.Men.Taken; Beside(t, q.Ships[2], -1, 3); Put(q.Ships[3], t.P.X, t.P.Z + 100, 0, 0); } if (lost && t.Own == 1) back = true; return back; }, q => { Beside(q.Ships[1], q.Ships[0], 1, 3); Put(q.Ships[2], q.Ships[1].P.X - 300, q.Ships[1].P.Z, 0, 0); Put(q.Ships[3], q.Ships[1].P.X - 300, q.Ships[1].P.Z + 200, 0, 0); }, null, bad);
        var s = b.Ships[1]; Ok(lost, "先要被夺走"); Ok(crew > 0 && held > 100, $"被夺时船上有 {crew} 个押船的，{held} 个俘虏"); Ok(back && s.S == SState.Ok && s.Men.Fit > 0 && s.Men.Taken == s.Men.Far && s.OutAt < 0, $"夺回来：{(back ? "回来了" : "没回来")}，{s.S}，能干活 {s.Men.Fit}，还被俘 {s.Men.Taken}"); Ok(bad.Count == 0, "夺回来的人账：" + string.Join("；", bad)); Console.WriteLine($"    夺走时押船 {crew} 人、俘虏 {held} 人；{b.T / 60:0} 分钟夺了回来，原来的人还剩 {s.Men.Fit}");
        // 降了旗：近处的敌人派小艇来收；远了没人收
        int by = -1; float at = 0; bad.Clear(); b = Side("gb:nap=b74*1,fr:nap=f74*2", 3, q => { q.LastHarm = q.Tick; Defend(q.Ships[2]); Defend(q.Ships[0]); Defend(q.Ships[1]); if (q.Tick == 20) typeof(Gunnery).GetMethod("Strike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(q.Sys.Guns, [q.Ships[1], 0]); }, 1500, q => { if (q.Ships[1].S == SState.Prize) { by = q.Ships[1].Own; at = q.T; return true; } return false; }, q => { Beside(q.Ships[0], q.Ships[1], 1, 200); Put(q.Ships[2], 5000, 5000, 0, 0); }, null, bad); Ok(by == 0 && at > 60, $"降了的船应该有人来收，{at:0} 秒"); Ok(bad.Count == 0, "接收降船人账：" + string.Join("；", bad)); var pz = b.Ships[1]; In(pz.Deck.Men[0], 5, 45, "派去押船的人数"); Ok(pz.Hands == pz.Deck.Men[0], "被夺的船，干活的只有押船的"); Console.WriteLine($"    降船 {at:0} 秒后有人上船接收，{pz.Deck.Men[0]} 人押 {pz.Men.Taken} 个俘虏");
        // 押船的人太少，俘虏会动手
        int rise = 0; for (uint k = 0; k < 4; k++) { bad.Clear(); b = Side("gb:nap=b74*1,fr:nap=f74*2", 3 + k, q => { q.LastHarm = q.Tick; Defend(q.Ships[2]); Defend(q.Ships[0]); Defend(q.Ships[1]); if (q.Tick == 20) typeof(Gunnery).GetMethod("Strike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(q.Sys.Guns, [q.Ships[1], 0]); if (q.Ships[1].S == SState.Prize && q.T > 0 && q.Ships[0].P.X > -5000) Put(q.Ships[0], -8000, 0, 0, 0); }, 3600, q => q.Ships[1].Own == 1 && q.Ships[1].S == SState.Ok && q.T > 60, q => { Beside(q.Ships[0], q.Ships[1], 1, 200); Put(q.Ships[2], 5000, 5000, 0, 0); }, null, bad); if (b.Ships[1].S == SState.Ok) rise++; Ok(bad.Count == 0, "俘虏动手的人账：" + string.Join("；", bad)); } Console.WriteLine($"    四十五个人押六百多俘虏，一小时里四次有 {rise} 次被夺回去");
    }

    // 士气：挨打越狠越怕；没炮没桅又被围才降；一战以后自己沉，不降
    static void Hearts()
    {
        int struck = 0; float when = 0; for (uint k = 0; k < 6; k++) { float at = -1; Drill("gb:nap=b74*3,fr:nap=f74*1", 900, q => { Put(q.Ships[3], 0, 0, 0, 0); Put(q.Ships[0], 120, 0, 0, 0); Put(q.Ships[1], -120, 10, 0, 0); Put(q.Ships[2], 0, 130, 1.57f, 0); }, q => { for (int i = 0; i < 3; i++) Face(q.Ships[i], 3); Face(q.Ships[3], 0); }, q => { foreach (var e in q.Events) if (e.T == EvT.Strike && e.A == 3) at = q.T; }, true, 30 + k); if (at > 0) { struck++; when += at; } } Ok(struck >= 4, $"一条七十四炮舰被三条围在中间打一刻钟，六次里只降了 {struck} 次"); Console.WriteLine($"    一打三：六次降 {struck} 次，平均 {when / Math.Max(1, struck) / 60:0} 分钟");
        int fresh = 0; for (uint k = 0; k < 2; k++) { var b = Drill("gb:nap=b74*1,fr:nap=f74*1", 900, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 500, 0, 0, 0); }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0); }, q => { }, true, 50 + k); foreach (var s in b.Ships) if (!s.Fights) fresh++; } Ok(fresh == 0, "五百米外对射一刻钟，谁也不该降");
        foreach (var (side, era) in new[] { ("xb:w2=xb_kgv*3,xd:w2=xd_hip*1", "二战"), ("wb:ww=wb_qe*3,wd:ww=wd_dre*1", "一战") }) { var evs = 0; var b = Drill(side, 900, q => { Put(q.Ships[3], 0, 0, 0, 0); Put(q.Ships[0], 6000, 0, 0, 0); Put(q.Ships[1], -6000, 0, 0, 0); Put(q.Ships[2], 0, 6000, 1.57f, 0); }, q => { for (int i = 0; i < 3; i++) Face(q.Ships[i], 3); Face(q.Ships[3], 0); }, q => { foreach (var e in q.Events) if (e.T == EvT.Strike) evs++; }); Ok(evs == 0, era + "的船不降旗"); Console.WriteLine($"    {era} 一打三，一刻钟后：{b.Ships[3].S}，压力 {b.Ships[3].Men.Stress:0.0}"); }
        // 压力的式子（rules_sail.md 7）：没受伤的船接近 0；死伤四成的船明显高；司令看得见 Heart 往下掉
        var c = SeaField.Make("gb:nap=b74*1,fr:nap=f74*1"); Put(c.Ships[1], 5000, 0, 0, 0); SeaField.Run(c, 5); float a0 = c.Ships[0].Men.Stress, h0 = c.Ships[0].Men.Heart; int n = c.Ships[0].Men.Fit * 2 / 5; c.Ships[0].Men.Fit -= n; c.Ships[0].Men.Hurt += n; SeaField.Run(c, 5); In(a0, 0, .1f, "没受伤时的压力"); In(c.Ships[0].Men.Stress, .8f, 1.5f, "死伤四成时的压力（.4×2.15 加受惊）"); Ok(c.Ships[0].Men.Heart < h0 - .3f, "死伤四成，士气要掉");
    }

    // 几条围一条，隔一会儿说一次它成什么样了：seagunstest gang a=gb:nap=b74*3 b=fr:nap=f74*1 d=120 sec=400
    static void Gang(string[] a)
    {
        float d = SeaField.Num(a, "d", 120), sec = SeaField.Num(a, "sec", 400); int every = (int)(SeaField.Num(a, "every", 20) * 10), hits = 0, holes = 0; Drill(SeaField.Arg(a, "a", "gb:nap=b74*3") + "," + SeaField.Arg(a, "b", "fr:nap=f74*1"), sec, q => { int n = q.Ships.Length - 1; Put(q.Ships[n], 0, 0, 0, 0); for (int i = 0; i < n; i++) { float w = i == 0 ? 0 : i == 1 ? MathF.PI : MathF.PI / 2 * (i == 2 ? 1 : -1); Put(q.Ships[i], MathF.Cos(w) * d, MathF.Sin(w) * d, i < 2 ? 0 : 1.57f, 0); } }, q => { int n = q.Ships.Length - 1; for (int i = 0; i < n; i++) Face(q.Ships[i], n); Face(q.Ships[n], 0); }, q => { var t = q.Ships[^1]; foreach (var e in q.Events) { if (e.T == EvT.HullHit && e.A == t.Id) hits++; if (e.T == EvT.ShipHole && e.A == t.Id) holes++; if (e.A == t.Id && e.T is EvT.Magazine or EvT.Breakup or EvT.Sinking or EvT.Strike or EvT.List or EvT.MastFall) Console.WriteLine($"      {q.T:0} 秒 {e.T} {e.F:0.00}"); } if (q.Tick % every == 0) Console.WriteLine($"    {q.T,4:0} 秒 {t.S} 人 {t.Men.Fit}/{t.Men.All} 火力 {q.Sys.Guns.Power(t):0.00} 断桅 {t.Masts.ToArray().Count(m => m.Down == 2)} 没穿 {hits} 穿 {holes} 进水 {t.F.Flood / t.Mass0:0.000} 横倾 {t.F.List:0.00} 干舷 {t.F.Free:0.0} 火 {t.W.Fire:0.00} 船身 {q.Sys.Harm.Condition(t).Hull:0.00} 压力 {t.Men.Stress:0.00}/{t.K.N.Will * t.K.N.Heart:0.00} 惊 {t.Gun.Shook:0.00} 围 {t.Gun.Iso:0.00} 关门 {t.Dmg.Shut:0.00}"); }, true, (uint)SeaField.Num(a, "seed", 21));
    }
    // 弃船、落水、捞人、冻死淹死
    static void Waters()
    {
        // 多艘满员航母同一步沉没。超过初始池容量时，快照和人账仍应逐船对齐，不产生救生艇或重复落水。
        var fleet = SeaField.Make("za:c8=za_nim*8,zr:c8=zr_sla*1", seed: 15);
        var lost = fleet.Ships.Where(q => q.T.Key == "za_nim").ToArray();
        foreach (var s in lost) s.S = SState.Sunk;
        fleet.Sys.Guns.Begin();
        int groups = fleet.Rafts.N;
        fleet.Sys.Guns.Begin();
        var view = new SeaSnap.Pack<Raft>();
        view.Take(fleet.Rafts);
        var byShip = new int[fleet.Ships.Length];
        bool valid = true;
        for (int i = 0; i < view.N; i++)
        {
            ref var group = ref view[i];
            var ship = fleet.Ships[group.Ship];
            valid &= group.K == 0 && group.Men is > 0 and <= 60 && view.Find(group.Id) == i;
            valid &= SeaM.Dist(ship.P.X, ship.P.Z, group.P.X, group.P.Z) < ship.H.L;
            byShip[group.Ship] += group.Men;
        }
        Ok(valid && groups > 256 && groups == view.N && Audit(fleet) == null &&
            lost.All(s => byShip[s.Id] == s.Men.Sea && s.Men.Sea + s.Men.Dead == s.Men.All),
            $"{lost.Length} 艘航母共 {lost.Sum(s => s.Men.All)} 人，落水 {byShip.Sum()} 人、{groups} 组，快照 {view.N} 组");
        var bad = new List<string>(); var evs = new List<Ev>(); int peak = 0; var b = Side("gb:nap=b74*2,fr:nap=f74*1", 8, q => { foreach (var s in q.Ships) Defend(s); if (q.Tick < 5) { ref var h = ref q.Main.Hurt(0, HarmK.Hole, Weap.Self, -1, 255, .5f); h.P = new Vector3(6, -3, 0); h.Comp = 0; } }, 2700, q => { int n = 0; foreach (ref var r in q.Rafts.Span) n += r.Men; peak = Math.Max(peak, n); return q.Ships[0].S == SState.Sunk && n == 0; }, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 70, 60, 0, 0); Put(q.Ships[2], 2600, 0, 0, 0); }, evs, bad);
        var s0 = b.Ships[0]; ref var c = ref s0.Men; Ok(s0.S == SState.Sunk, "底下开了大洞应该沉，现在 " + s0.S); Ok(bad.Count == 0, "弃船人账：" + string.Join("；", bad)); Ok(c.Left > c.All * .4f, $"友船就在边上，多半人应该得救：救起 {c.Left}，死 {c.Dead}，水里 {c.Sea}"); Ok(evs.Any(e => e.T == EvT.ManOver && e.A == 0 && e.B > 0) && evs.Any(e => e.T == EvT.Rescue && e.F > 0), "要有落水和救起的事件"); Console.WriteLine($"    自己人在边上：{c.All} 人里救起 {c.Left}，死 {c.Dead}，水里最多 {peak}，落水 {evs.Count(e => e.T == EvT.ManOver)} 批，{b.T / 60:0} 分钟收完");
        // 只有敌人在边上：停火以后也捞，算俘虏；谁也不在：慢慢少下去
        bad.Clear(); b = Side("gb:nap=b74*2,fr:nap=f74*1", 8, q => { q.LastHarm = q.Tick; foreach (var s in q.Ships) Defend(s); if (q.Tick < 5) { ref var h = ref q.Main.Hurt(0, HarmK.Hole, Weap.Self, -1, 255, .5f); h.P = new Vector3(6, -3, 0); h.Comp = 0; } }, 3000, q => false, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[2], 70, 60, 0, 0); Put(q.Ships[1], 6000, 0, 0, 0); }, null, bad); c = ref b.Ships[0].Men; Ok(c.Taken > 60 && c.Taken == c.Far && c.Left == 0, $"敌船捞起来的算俘虏：{c.Taken}（{c.Far}），得救 {c.Left}"); Ok(bad.Count == 0, "敌船捞人的人账：" + string.Join("；", bad)); Console.WriteLine($"    只有敌船在边上：俘 {c.Taken}，死 {c.Dead}，水里还有 {c.Sea}");
    }
}
