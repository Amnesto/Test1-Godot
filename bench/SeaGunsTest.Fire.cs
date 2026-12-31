using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 命中率和射速对史料；齐射、停火、选弹、误伤、人手
public static partial class SeaGunsTest
{
    static Got At(string a, string b, float d, float v, float vt, float zig, float sec, int n) => Fire(new Shoot { A = a, B = b, D = d, V = v, Vt = vt, Zig = zig, Sec = sec, N = n });
    static void Say(string what, Got g) { Console.Write("    " + what); foreach (var (k, v) in g.By.OrderByDescending(q => q.Value.guns)) if (v.shots > 0 && k != "") Console.Write($"  {k} 船身 {100 * v.hull / v.shots:0.0}% 桅帆 {100 * v.rig / v.shots:0.0}% 每分钟 {v.shots / Math.Max(1, v.guns) / g.Time * 60:0.00} 发"); Console.WriteLine(); }
    static float Pct(Got g, string gun) => g.By.TryGetValue(gun, out var v) && v.shots > 0 ? (float)(v.hull / v.shots) : -1; static float Rpm(Got g, string gun) => g.By.TryGetValue(gun, out var v) ? (float)(v.shots / Math.Max(1, v.guns) / g.Time * 60) : -1;

    // 对的数。查到出处的写出处，没查到的写明，不当成史实：
    // 风帆时代：rules_sail.md 16 的 HITP（75 米 .775，150 .600，300 .375，600 .170，1000 .0625）。32 磅炮一组 14 人，1812 年地中海舰队操炮有三分半钟打完规定轮数的记录（military-history.org，The Broadside）；一门炮一分半钟一发、打久了三到五分钟一发，是常见说法，没查到原始出处
    // 铁甲舰和前无畏：rules_sail.md 16 的 chance（6 寸速射炮 1000 米 .30，2000 米 .148，3000 米 .085，打的是停着不动的靶子）。圣地亚哥美方不到 4%（老报刊的说法）；黄海海战的命中率没查到可靠的数，吉野打定远那一项的上下限按 chance 放宽，不是史料
    // 一战：rules_ww.md 13 的 C，12 到 16 公里主炮 2–5%。日德兰英方重炮 4534 发中 123 发，2.71%，各分队 1.43% 到约 4.3%；德方约 3600 发中 122 发，约 3.4%（英文维基百科 Damage to major ships at the Battle of Jutland，jutland1916.com）
    // 二战：丹麦海峡威尔士亲王中俾斯麦 3 发、挨 4 发 15 寸（英文维基百科，usni.org）；两边各打了多少发没查实，所以 14 寸炮那一项只给宽的上下限
    static void Hits()
    {
        float[] ds = [75, 150, 300, 600, 1000], hit = [.775f, .6f, .375f, .17f, .0625f]; for (int i = 0; i < ds.Length; i++) { var g = At("gb:nap=b74*1", "fr:nap=b74*1", ds[i], 3, 3, 0, 500, i < 2 ? 2 : 8); if (i is 0 or 2) Say($"风帆 {ds[i]:0} 米", g); double sh = 0, hu = 0; foreach (var (k, v) in g.By) if (k is "sb32" or "sb18" or "cr32") { sh += v.shots; hu += v.hull; } float p = (float)(hu / Math.Max(1, sh)); In(p, hit[i] * .6f, MathF.Min(.95f, hit[i] * 1.45f), $"风帆战列舰 {ds[i]} 米打中船身的比例"); In(Rpm(g, "sb32"), .35f, 1, $"32 磅炮 {ds[i]} 米每分钟几发"); }
        var q = At("ri:re=ri_10*1", "ga:re=ga_big*1", 100, 1, 1, 0, 300, 3); Say("弩炮 100 米", q); In(Pct(q, "bal"), .1f, .45f, "弩炮 100 米打中船身的比例");
        var y = At("jp:bx=jp_yos*1", "qg:bx=qg_din*1", 2500, 7, 6, .3f, 600, 2); Say("吉野打定远 2500 米", y); In(Pct(y, "q6"), .03f, .14f, "6 寸速射炮 2500 米命中率"); In(Rpm(y, "q6"), 4, 7.5f, "6 寸速射炮每分钟几发");
        float sum = 0; foreach (float d in new[] { 12000f, 14000, 16000 }) { var w = At("wb:ww=wb_qe*1", "wd:ww=wd_kon*1", d, 11, 11, .35f, 1200, 6); Say($"伊丽莎白女王打国王 {d / 1000:0} 公里", w); sum += Pct(w, "B15") / 3; In(Pct(w, "B15"), .009f, .065f, $"一战 15 寸炮 {d / 1000:0} 公里命中率"); In(Rpm(w, "B15"), 1, 2.1f, "15 寸炮每分钟几发"); } In(sum, .02f, .05f, "一战主炮 12 到 16 公里平均命中率");
        var k5 = At("xb:w2=xb_kgv*1", "xd:w2=xd_bis*1", 16000, 13, 13, .35f, 900, 2); Say("英王乔治五世打俾斯麦 16 公里", k5); In(Pct(k5, "Wb14"), .015f, .08f, "二战 14 寸炮 16 公里命中率"); In(Rpm(k5, "Wb14"), 1.1f, 2.2f, "14 寸炮每分钟几发");
        // 实战（两边都还手）12 到 16 公里主炮，按原话 2–5% 查。衣阿华的火控雷达是这个年代最准的，靶子又最大，上限单独放到 7%
        foreach (var (name, side) in new[] { ("二战 衣阿华两条对大和两条", "xu:w2=xu_iow*2,xj:w2=xj_yam*2"), ("一战 伊丽莎白女王三条对国王三条", "wb:ww=wb_qe*3,wd:ww=wd_kon*3"), ("二战 英王乔治五世两条对俾斯麦两条", "xb:w2=xb_kgv*2,xd:w2=xd_bis*2") }) { var g = Combat(side, 17000, 1500, 4, 12000, 16000, 1); float p = g[0].hits / (float)Math.Max(1, g[0].shots); Ok(g[0].shots > 800, $"{name}：只放了 {g[0].shots} 发，不够算"); In(p, .02f, name.Contains("衣阿华") ? .07f : .05f, name + "，实战 12 到 16 公里主炮命中率"); Console.WriteLine($"    {name}，实战 12–16 公里：{g[0].shots} 发中 {g[0].hits}，{p * 100:0.0}%"); }
        // chance：6 寸速射炮打停着的百米靶船。真弹道比网页的公式低，一千米差得最多（只有六成上下），近处高低误差已经和船舷一样高；史料也在低的一头，所以不往上凑
        float[] cd = [1000, 2000, 3000], ch = [.3045f, .148f, .085f]; for (int i = 0; i < 3; i++) { var st = At("jp:bx=jp_yos*1", "qg:bx=qg_din*1", cd[i], 0, 0, 0, 500, 8); float p = Pct(st, "q6"); In(p / ch[i], .45f, 1.25f, $"6 寸速射炮 {cd[i]:0} 米打停着的靶船，和 chance 的比"); Console.Write($"{(i == 0 ? "    6 寸速射炮打停着的靶船" : "")}  {cd[i]:0} 米 {p * 100:0.0}%（公式 {ch[i] * 100:0.0}%）"); } Console.WriteLine();
    }

    // 实战命中率：两边都还手、都在走、都会挨打，主炮（口径最大的那种）每一发按放出去时的距离分档，看碰没碰到敌船。lo 到 hi 米分成 cut 档
    static (int shots, int hits)[] Combat(string sides, float sep, float sec, int n, float lo, float hi, int cut)
    {
        var g = new (int shots, int hits)[cut]; for (int k = 0; k < n; k++)
        {
            var b = SeaField.Make(sides, null, (uint)(21 + k * 5), false, 60, sep); var at = new Dictionary<int, int>(); var done = new HashSet<int>(); var big = b.Ships.Select(s => { float m = 0; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].Gun >= 0) m = MathF.Max(m, b.Db.Guns[s.H.Mounts[i].Gun].Cal); return m; }).ToArray();
            for (int i = 0; i < sec * 10 && !b.Over; i++)
            {
                for (int j = 0; j < b.Shots.N; j++)
                {
                    ref var q = ref b.Shots.A[j]; if (q.Mount < 0 || q.N > 1 || q.Ship < 0) continue; var s = b.Ships[q.Ship]; int gi = s.H.Mounts[q.Mount].Gun; if (gi < 0 || b.Db.Guns[gi].Cal < big[q.Ship] - .001f) continue;
                    if (!at.ContainsKey(q.Id)) { int tg = -1; foreach (var x in s.Gun.Bats) if (x.Gun == gi && x.Tgt >= 0) tg = x.Tgt; int z = -1; if (tg >= 0) { var t = b.Ships[tg]; float d = SeaM.Dist(s.P.X, s.P.Z, t.P.X, t.P.Z); z = d < lo || d >= hi ? -1 : (int)((d - lo) / (hi - lo) * cut); } at[q.Id] = z; if (z >= 0) g[z].shots++; }
                    if (q.Dead || q.Wait > .1f || at[q.Id] < 0 || done.Contains(q.Id)) continue;
                    foreach (var t in b.Ships) { if (t.Team == s.Team || Vector3.Distance(q.P, t.A.O) > t.H.Rad + q.V.Length() * .1f + 5 || !b.Sys.Hulls.Ray(t, t.A.Local(q.P), t.A.Local(q.P + (q.V - t.Vel) * .1f), out var h)) continue; var w = t.World(h.P); if (w.Y < b.WaterY(w.X, w.Z) - .2f) continue; done.Add(q.Id); g[at[q.Id]].hits++; break; }
                }
                b.Step(); b.Events.Clear();
            }
        }
        return g;
    }
    static void Fight(string[] a) { float lo = SeaField.Num(a, "lo", 12000), hi = SeaField.Num(a, "hi", 16000); int cut = (int)SeaField.Num(a, "cut", 4); var g = Combat(SeaField.Arg(a, "side", "xb:w2=xb_kgv*1,xd:w2=xd_bis*1"), SeaField.Num(a, "sep", 17000), SeaField.Num(a, "sec", 1500), (int)SeaField.Num(a, "n", 3), lo, hi, cut); for (int i = 0; i < cut; i++) Console.WriteLine($"  {lo + (hi - lo) * i / cut:0}–{lo + (hi - lo) * (i + 1) / cut:0} 米：{g[i].shots} 发中 {g[i].hits}，{100f * g[i].hits / Math.Max(1, g[i].shots):0.0}%"); int S = g.Sum(x => x.shots), H = g.Sum(x => x.hits); Console.WriteLine($"  合计 {S} 发中 {H}，{100f * H / Math.Max(1, S):0.0}%"); }

    // 几条船按写好的位置和航向停着或走着，每一步先叫 pre 再走一步再叫 post
    static SeaBattle Drill(string sides, float sec, Action<SeaBattle> init, Action<SeaBattle> pre, Action<SeaBattle> post, bool still = true, uint seed = 21)
    {
        var b = SeaField.Make(sides, null, seed); init(b); var at = b.Ships.Select(s => s.P).ToArray(); for (int i = 0; i < sec * 10; i++) { foreach (var s in b.Ships) { s.Plan.ByPlayer = true; s.Plan.HasGo = false; } pre?.Invoke(b); b.Step(); post(b); b.Events.Clear(); if (still) for (int k = 0; k < at.Length; k++) if (b.Ships[k].Here) Put(b.Ships[k], at[k].X, at[k].Z, at[k].Dir, 0); } return b;
    }
    static void Face(SeaShip s, int tgt, FireP f = FireP.Free) { s.Plan.Tgt = tgt; s.Plan.Fire = f; }

    static void Drills()
    {
        // 第一轮舷炮：从对上敌人的那一头起一门接一门，三到九秒放完
        var at = new List<(float t, float z)>(); int gunEv = 0, wide = 0, twice = 0; var b = Drill("gb:nap=b74*1,fr:nap=b74*1", 60, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 200, 60, 0, 0); }, q => { Face(q.Ships[0], 1, q.T < 15 ? FireP.Hold : FireP.Free); Face(q.Ships[1], 0, FireP.Hold); }, q =>
        {
            var s = q.Ships[0]; int here = 0; foreach (var e in q.Events) { if (e.T == EvT.Gun && e.A == 0 && s.H.Mounts[e.B].K == MountK.Port) gunEv++; if (e.T == EvT.Broadside && e.A == 0) { wide++; here++; } } if (here > 2) twice++; for (int i = 0; i < s.MN; i++) if (s.Mounts[i].FiredAt == q.Tick - 1 && s.H.Mounts[i].K == MountK.Port && s.H.Mounts[i].Deck == 0) at.Add((q.T, s.H.Mounts[i].P.Z));
        });
        var one = at.Where(q => q.t < at[0].t + 12).ToList(); float span = one[(int)(one.Count * .9f)].t - one[0].t; In(span, 2.5f, 9, "第一轮舷炮从头到尾放了几秒"); int dis = 0; for (int i = 1; i < one.Count; i++) if (one[i].z > one[i - 1].z + 4) dis++; Ok(dis <= one.Count / 5, $"第一轮应该从船头往船尾滚，{one.Count} 门里有 {dis} 门乱了次序"); Ok(gunEv == 0, "炮门炮不该单独发开炮事件"); Ok(wide > 3 && twice == 0, "每舷每步最多一条齐放事件"); Console.WriteLine($"    第一轮 {one.Count} 门，{span:0.0} 秒滚完，齐放事件 {wide} 条");

        // 指挥仪：同一组炮塔同时放；头几次只放一半
        var sal = new List<(float t, int n)>(); Drill("wb:ww=wb_qe*1,wd:ww=wd_kon*1", 400, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 12000, 0, 0, 0); }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); }, q => { var s = q.Ships[0]; int n = 0; for (int i = 0; i < s.MN; i++) if (s.Mounts[i].FiredAt == q.Tick - 1 && q.Db.Guns[s.H.Mounts[i].Gun].Key == "B15") n += s.Mounts[i].Barrels; if (n > 0) sal.Add((q.T, n)); }); Ok(sal.Count > 6 && sal[0].n <= 4 && sal[1].n <= 4, "试射应该一次放一半炮"); Ok(sal.Skip(sal.Count / 2).Average(q => q.n) >= 6.5f, $"校准以后应该一齐放，平均一次 {sal.Skip(sal.Count / 2).Average(q => q.n):0.0} 门"); Console.WriteLine("    15 寸炮齐射：" + string.Join(" ", sal.Take(10).Select(q => $"{q.t:0}秒×{q.n}")));

        // 停火、放近了打、够不着
        int Shots(FireP f, float d, string a = "gb:nap=b74*1", string c = "fr:nap=b74*1", bool byP = true) { int n0 = 0; var r = Drill(a + "," + c, 140, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], d, 0, 0, 0); }, q => { Face(q.Ships[0], byP ? 1 : -1, f); q.Ships[0].Plan.ByPlayer = byP; Face(q.Ships[1], 0, FireP.Hold); }, q => { if (q.T < 15) n0 = q.Ships[0].Tally.Shots; }); return r.Ships[0].Tally.Shots - n0; }
        var k0 = b.Ships[0].K; Ok(Shots(FireP.Hold, 150) == 0, "停火时不许放一炮一枪"); Ok(Shots(FireP.Free, 150) > 30, "随便打，一百五十米应该开炮"); Ok(Shots(FireP.Close, k0.CloseIn * 1.4f) == 0, $"放近了打：{k0.CloseIn * 1.4f:0} 米不该开炮"); Ok(Shots(FireP.Close, k0.CloseIn * .7f) > 20, "放近了打：进了距离要开炮"); Ok(Shots(FireP.Free, k0.OpenFire * 1.15f, byP: false) == 0, "没点名的敌船，出了开火距离不打"); Ok(Shots(FireP.Free, 6000) == 0, "够不着就不该打");

        // 卡住的炮要修：越重修得越久。十座一样的船各卡一座，看十分钟里修好几座
        int Fixed(string ship, float sec) { int n = 0; for (uint k = 0; k < 10; k++) { int at = -1; Drill(ship + ",gb:nap=b74*1", sec, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 30000, 0, 0, 0); var s = q.Ships[0]; float big = 0; for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].Gun >= 0 && q.Db.Guns[s.H.Mounts[i].Gun].Mass > big) { big = q.Db.Guns[s.H.Mounts[i].Gun].Mass; at = i; } s.Mounts[at].S = MState.Jam; }, null, q => { q.LastHarm = q.Tick; if (at >= 0 && q.Ships[0].Mounts[at].S == MState.Ok) { n++; at = -1; } }, true, 70 + k); } return n; } int small = Fixed("gb:nap=b74*1", 1200), huge = Fixed("xb:w2=xb_kgv*1", 1200); Ok(small >= 7 && huge <= 5 && huge < small, $"卡住的炮二十分钟里修好：三吨的舷炮 {small}/10，八十吨一管的炮塔 {huge}/10"); Console.WriteLine($"    卡住的炮二十分钟里修好：三吨的舷炮 {small}/10，八十吨一管的炮塔 {huge}/10");

        // 看不见了就不打：敌船忽然远到看不见，三十秒以后一炮也不许放；水下的潜艇不许用炮打，浮上来就打
        int late = 0; Drill("gb:nap=b74*1,fr:nap=b74*1", 260, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 200, 0, 0, 0); }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); if (q.T > 60) Put(q.Ships[1], 60000, 0, 0, 0); }, q => { foreach (var e in q.Events) if (q.T > 90 && e.T is EvT.Broadside or EvT.Gun or EvT.Volley && e.A == 0) late++; }, false); Ok(late == 0, $"敌船不见了三十秒以后还放了 {late} 轮");
        int Sub(float depth) { int n = 0; Drill("xb:w2=xb_jk*1,xd:w2=xd_u*1", 120, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 1200, 0, 0, 0); q.Ships[1].Sub.Depth = depth; }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); q.Ships[1].Plan.Depth = depth; q.Ships[1].Sub.Depth = depth; }, q => { foreach (var e in q.Events) if (q.T > 10 && e.T == EvT.Gun && e.A == 0) n++; }); return n; } int under = Sub(40), up = Sub(0); Ok(under == 0 && up > 5, $"驱逐舰对潜艇：水下放了 {under} 炮，浮着放了 {up} 炮");

        // 自己人挡在中间：不打穿自己人；挪开就打
        int block = 0, clear = 0; Drill("gb:nap=b74*2,fr:nap=b74*1", 120, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 150, 0, 0, 0); Put(q.Ships[2], 300, 0, 0, 0); }, q => { Face(q.Ships[0], 2); Face(q.Ships[1], 2, FireP.Hold); Face(q.Ships[2], 0, FireP.Hold); }, q => block = q.Ships[0].Tally.Shots); Drill("gb:nap=b74*2,fr:nap=b74*1", 120, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], -150, 0, 0, 0); Put(q.Ships[2], 300, 0, 0, 0); }, q => { Face(q.Ships[0], 2); Face(q.Ships[1], 2, FireP.Hold); Face(q.Ships[2], 0, FireP.Hold); }, q => clear = q.Ships[0].Tally.Shots); Ok(block <= clear / 10, $"自己人挡着还放了 {block} 炮（不挡时 {clear}）");

        // 人手：炮手少一半，装得慢；一个人没有就哑了。弹打光就停
        int Few(float k) { int[] have = null; var r = Drill("gb:nap=b74*1,fr:nap=b74*1", 500, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 300, 0, 0, 0); var s = q.Ships[0]; int gone = (int)(s.Men.Fit * (1 - k)); s.Men.Fit -= gone; s.Men.Hurt += gone; }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); }, q => { if (q.Tick == 100) have = q.Ships[0].Mounts.ToArray().Select(m => m.Left).ToArray(); }); int n = 0; var z = r.Ships[0]; for (int i = 0; i < z.MN; i++) if (z.H.Mounts[i].Side > 0 || z.H.Mounts[i].K != MountK.Port) n += have[i] - z.Mounts[i].Left; return n; }
        int full = Few(1), half = Few(.45f), none = Few(0); Ok(half < full * .85f && half > full * .3f, $"人剩四成半：放了 {half} 发，满员 {full} 发"); Ok(none == 0, "没人的炮不会响"); Console.WriteLine($"    500 秒左舷：满员 {full} 发，剩四成半人 {half} 发"); var dry = Drill("gb:nap=b74*1,fr:nap=b74*1", 420, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], 300, 0, 0, 0); for (int i = 0; i < q.Ships[0].MN; i++) q.Ships[0].Mounts[i].Left = 1; }, q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); }, q => { }); Ok(dry.Ships[0].Mounts.ToArray().All(m => m.Left >= 0) && dry.Ships[0].H.Mounts.Select((m, i) => (m, i)).Where(q => q.m.Side > 0 && q.m.K == MountK.Port).All(q => dry.Ships[0].Mounts[q.i].Left == 0), "每门一发，左舷应该打光，也不会打成负数");
    }

    // 不改大乱斗的船位、航向或瞄准。看每座炮塔真正发射的弹种，避免把首轮预装弹也悄悄换掉。
    static void Reloads()
    {
        foreach (var order in new[] { ShellP.Auto, ShellP.Ap, ShellP.He })
        {
            int initial = 0, next = 0, bad = 0;
            for (uint seed = 1; seed <= 4; seed++)
            {
                var b = SeaField.Make("wb:ww=wb_dr*1,ht:bz=ht_war*1", null, seed, serial: true);
                var s = b.Ships[0]; s.Plan.Shell = order;
                var fired = new bool[s.MN];
                while (b.T < 180 && !b.Over)
                {
                    b.Step();
                    foreach (var e in b.Events)
                    {
                        if (e.T != EvT.Gun || e.A != s.Id || !s.Gun.Bats[s.Gun.Of[e.B]].Main) continue;
                        var want = !fired[e.B] || order == ShellP.Ap ? ShellK.Ap : ShellK.He;
                        if (Gunnery.Sort(b.Db, e.C) != want) bad++;
                        if (fired[e.B]) next++; else initial++;
                        fired[e.B] = true;
                    }
                    b.Events.Clear();
                }
            }
            Ok(initial > 0 && next > 0 && bad == 0, $"无畏号对木船 {order}：首发 {initial}，再装填 {next}，弹种不符 {bad}");
        }
    }

    // 选弹：照命令；没命令时按距离挑
    static void Picks()
    {
        Reloads();
        Dictionary<ShellK, int> Mix(string a, string c, float d, float sec, Action<SeaShip> p, out int twin, out int rig) { var m = new Dictionary<ShellK, int>(); int tw = 0, rg = 0; Drill(a + "," + c, sec, q => { Put(q.Ships[0], 0, 0, 0, 0); Put(q.Ships[1], d, 0, 0, 0); }, q => { Face(q.Ships[0], 1); p(q.Ships[0]); Face(q.Ships[1], 0, FireP.Hold); q.Ships[1].Men.Stress = 0; }, q => { var s = q.Ships[0]; foreach (var e in q.Events) if (e.T == EvT.Gun && e.A == 0 && s.Gun.Bats[s.Gun.Of[e.B]].Main) { var k = Gunnery.Sort(q.Db, e.C); m[k] = m.GetValueOrDefault(k) + 1; } if (q.Tick % 50 == 0 && q.T > 100) for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].Side > 0 && s.H.Mounts[i].K == MountK.Port) { var k = Gunnery.Sort(q.Db, s.Mounts[i].Ammo); m[k] = m.GetValueOrDefault(k) + 1; if (s.Mounts[i].Twin) tw++; if (s.Mounts[i].Rig) rg++; } }); twin = tw; rig = rg; return m; }
        string T(Dictionary<ShellK, int> m) { float n = Math.Max(1, m.Values.Sum()); return string.Join(" ", m.OrderByDescending(q => q.Value).Select(q => $"{q.Key}{q.Value / n * 100:0}%")); } float Of(Dictionary<ShellK, int> m, ShellK k) => m.GetValueOrDefault(k) / (float)Math.Max(1, m.Values.Sum()); const string A = "gb:nap=b74*1", C1 = "fr:nap=b74*1";
        var chain = Mix(A, C1, 250, 260, s => s.Plan.Shell = ShellP.Chain, out _, out int r1); Ok(Of(chain, ShellK.Chain) > .8f && r1 > 0, "下令打链弹：" + T(chain)); var gr = Mix(A, C1, 150, 260, s => s.Plan.Shell = ShellP.Grape, out _, out _); Ok(Of(gr, ShellK.Grape) > .8f, "下令打葡萄弹：" + T(gr)); var dbl = Mix(A, C1, 100, 260, s => s.Plan.Shell = ShellP.Double, out int tw2, out _); Ok(tw2 > 0 && Of(dbl, ShellK.Ball) > .9f, "下令装双弹：" + T(dbl)); var far = Mix(A, C1, 700, 260, s => { }, out int tw3, out _); Ok(Of(far, ShellK.Ball) > .95f && tw3 == 0, "七百米只该打实心弹：" + T(far)); var near = Mix(A, C1, 60, 260, s => { }, out int tw4, out _); Ok(Of(near, ShellK.Grape) is > .05f and < .6f && tw4 > 0, "六十米上实心弹、双弹、葡萄弹混着打：" + T(near)); Console.WriteLine($"    六十米自己挑：{T(near)}，双弹 {tw4}");
        var ap = Mix("xb:w2=xb_kgv*1", "xd:w2=xd_bis*1", 15000, 240, s => { }, out _, out _); var he = Mix("xb:w2=xb_kgv*1", "xd:w2=xd_z*1", 12000, 240, s => { }, out _, out _); Console.WriteLine($"    英王乔治五世打俾斯麦 {T(ap)}；打驱逐舰 {T(he)}"); Ok(Of(ap, ShellK.Ap) > .2f, "战列舰打战列舰，主炮要用穿甲弹：" + T(ap)); var told = Mix("xb:w2=xb_kgv*1", "xd:w2=xd_bis*1", 15000, 240, s => s.Plan.Shell = ShellP.He, out _, out _); Ok(Of(told, ShellK.Ap) < .25f, "下令打高爆弹：" + T(told));
    }

    // 弓箭和枪：对 rules_sail.md 10 的 K（75 个弓手 40 米，两秒伤 .196 个），和枪战每分钟伤几个
    static void Arrows()
    {
        (float per, int shots, int down) Fight(string a, string c, float gap, float sec) { const int N = 24; int d = 0, n = 0; string note = ""; for (uint seed = 3; seed < 3 + N; seed++) { var b = Drill(a + "," + c, sec, q => Beside(q.Ships[0], q.Ships[1], 1, gap), q => { Face(q.Ships[0], 1); Face(q.Ships[1], 0, FireP.Hold); foreach (var s in q.Ships) if (s.MN > 0) for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].Gun >= 0) s.Mounts[i].Left = 0; }, q => { }, true, seed); d += b.Ships[1].Men.Hurt + b.Ships[1].Men.Dead; n += b.Ships[0].Tally.Shots; if (seed == 2 + N) { var u = b.Ships[1]; note = $"（最后一次碰到船 {b.Ships[0].Tally.Hits}，对面 {u.Hands} 人 甲板 {u.H.Deck:0} 平方米 露天 {u.Dmg.Open0:0.00} 干舷 {b.Ships[0].H.Fb:0.0}→{u.H.Fb:0.0} 甲板高 {b.Ships[0].H.DeckY(0):0.0}→{u.H.DeckY(0):0.0} 舷高 {b.Ships[0].T.BoardH:0.0}→{u.T.BoardH:0.0}）"; } } Console.WriteLine("    " + note); return (d / sec * 60 / N, n / N, d); }
        foreach (var (a, c, gap, lo, hi) in new[] { ("ca:rr=ca_3*1", "ro:rr=ro_5c*1", 25f, .05f, 15f), ("gk:gp=gk_tri*1", "pe:gp=pe_tri*1", 25f, .05f, 8f), ("ca:rr=ca_5*1", "ro:rr=ro_5c*1", 25f, .3f, 15f), ("ca:rr=ca_3*1", "ro:rr=ro_5c*1", 15f, .05f, 15f), ("ca:rr=ca_5*1", "ro:rr=ro_5c*1", 60f, .1f, 15f), ("en:lm=en_cog*1", "fq:lm=fq_cog*1", 60f, .1f, 12f), ("gk:gp=gk_tri*1", "pe:gp=pe_tri*1", 15f, .05f, 8f), ("ca:rr=ca_5*1", "ro:rr=ro_5c*1", 15f, 1f, 15f), ("gb:nap=b74*1", "fr:nap=b74*1", 30f, 2f, 16f), ("en:lm=en_cog*1", "fq:lm=fq_cog*1", 25f, .3f, 12f) })
        {
            (float per, int shots, int down) r; try { r = Fight(a, c, gap, 120); } catch (Exception e) { Ok(false, a + " " + c + " " + e.Message); continue; } Console.WriteLine($"    {a} 对 {c}，隔 {gap:0} 米：两分钟放 {r.shots} 支，二十四次一共伤 {r.down} 人，每分钟 {r.per:0.00}"); In(r.per, lo, hi, $"{a} 隔 {gap} 米每分钟打倒几个人");
        }
    }
}
