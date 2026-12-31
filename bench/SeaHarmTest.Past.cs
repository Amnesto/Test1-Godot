using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 有名的史实：同样的弹药打同样的船，结果像不像。史实各处说法不一的写一个范围，出处记在旁边
public static partial class SeaHarmTest
{
    // 一轮炮战：n 发，每分钟 perMin 发，命中点按船的侧影均匀撒
    static void Pound(Tub t, AmmoDef a, int n, float range, float perMin, ref Rand r, float from, float low, float high, float half = .46f) { for (int i = 0; i < n && t.S.Here; i++) { t.Shoot(a, range, new Vector3(0, r.R(low, high), r.R(-half, half) * t.S.H.L), from + r.R(-.35f, .35f)); t.Go(60 / perMin); } }
    static bool _loud;                                                                            // loud=1：头一条船边挨打边报
    static void Say(Tub t, string head, bool on = true) { if (!_loud || !on) return; var s = t.S; Console.WriteLine($"      {head} {t.Line}\n          灌水 {string.Join(" ", Enumerable.Range(0, s.CN).Where(i => s.Comps[i].Water > .03f * SeaDamage.Cap(s.H.Comps[i])).Select(i => $"{i}{s.H.Comps[i].K.ToString()[..2]}{s.Comps[i].Water / SeaDamage.Cap(s.H.Comps[i]) * 100:0}%"))} 口子 {s.Dmg.L.Sum(l => l.A):0.0} 其中水下 {s.Dmg.L.Where(l => l.Y < 0).Sum(l => l.A):0.0} 坏舱 {string.Join(" ", Enumerable.Range(0, s.CN).Where(i => s.Comps[i].Hurt > .1f).Select(i => $"{i}:{s.Comps[i].Hurt:0.0}"))} 着火 {string.Join(" ", Enumerable.Range(0, s.CN).Where(i => s.Comps[i].Fire > .02f).Select(i => $"{i}:{s.Comps[i].Fire:0.0}"))} 露天 {s.Dmg.Top:0.0} 骨架断 {s.Dmg.Cut.Max():0.00}"); }
    static AmmoDef Am(string k) => SeaDb.Get.AmmoBy[k];
    static bool Gone(SeaShip s) => s.S is SState.Sinking or SState.Sunk;
    // 这型船上最大（rank 0）、第二大（rank 1）口径的炮，用哪一种弹
    static (SeaGun g, AmmoDef a) Gun(string ship, int rank, ShellK k) { var db = SeaDb.Get; var g = db.Ship[ship].Mounts.Select(m => db.Gun[m.Gun]).Where(q => !q.Auto).DistinctBy(q => q.Key).OrderByDescending(q => q.Cal).ToArray(); var x = g[Math.Min(rank, g.Length - 1)]; return (x, db.AmmoOf(x.Shells.OrderBy(s => db.ShellOf(s) == k ? 0 : 1).First())); }

    // ---- 木船 ----
    static void Oak()
    {
        var r = new Rand(11, 1, 0, Use.Misc);
        // 敞怀号在特拉法加挨了两个小时贴身的齐射：643 人里死 300 伤 222，断了两根桅，抽水机几乎全毁，第二天傍晚才沉（卢卡斯舰长的报告，napoleon.org）；胜利号死伤约 160 人
        {
            int N = 24, sunk = 0, fire = 0; var men = new List<float>(); var water = new List<float>(); float mast = 0, guns = 0; string one = ""; for (int i = 0; i < N; i++) { var t = new Tub("b100", .6f, 6, (uint)i + 1) { Log = false }; Pound(t, Am("sb24_ball"), 400, 120, 4, ref r, C.PI / 2, -.4f, 12); men.Add((t.S.Men.Dead + t.S.Men.Hurt) / (float)t.S.Men.All); water.Add(t.S.F.Flood); if (Gone(t.S)) { sunk++; one += t.S.F.Why + " "; } if (t.S.W.Fire > .1f) fire++; mast += t.S.Masts.Count(m => m.Down > 0) / (float)N; guns += t.S.Mounts.ToArray().Count(m => m.S != MState.Ok) / (float)t.S.MN / N; if (i == 0) one += t.Line; }
            Console.WriteLine($"    一级舰挨 400 发 24 磅弹（120 米，一百分钟，{N} 次）：死伤中位 {Med(men) * 100:0}%，断桅 {mast:0.0} 根，炮坏 {guns * 100:0}%，积水中位 {Med(water):0} 吨，{sunk} 次沉，{fire} 次起大火\n      {one}"); Ok(Med(men) is > .2f and < .65f, $"400 发 24 磅弹打倒 {Med(men) * 100:0}% 的人"); Ok(sunk <= N * .2f, $"木战列舰很少被圆弹直接打沉：{sunk}/{N}"); Ok(mast is > .2f and < 3, $"断桅 {mast:0.0} 根");
        }
        // 每发圆弹倒几个人；从船尾纵射，弹从头穿到尾，倒的人多。特拉法加：胜利号伤亡 159 人，挨了一两百发；她从布桑托尔号船尾打进去的一轮上百发弹，放倒约两百人
        {
            var a = Am("sb24_ball"); foreach (string k in new[] { "b74", "b100" }) { var t = new Tub(k) { Log = false }; float One(bool stern) { int n = 300, down = 0; for (int i = 0; i < n; i++) { if (i % 10 == 0) t.New(); int was = t.S.Men.Fit; if (stern) t.Shoot(a, 60, new Vector3(r.R(-.34f, .34f) * t.S.H.B, r.R(1.5f, 5.5f), -.45f * t.S.H.L), C.PI); else t.Shoot(a, 60, new Vector3(0, r.R(1.5f, 5.5f), r.R(-.4f, .4f) * t.S.H.L), C.PI / 2); t.Go(.5f); down += was - t.S.Men.Fit; } return down / (float)n; }
            float side = One(false), rake = One(true); Console.WriteLine($"    24 磅圆弹打进{t.S.T.Name}的炮甲板，从舷侧每发倒 {side:0.00} 人，从船尾纵射每发倒 {rake:0.00} 人"); Ok(side is > .3f and < 4, $"每发圆弹倒 {side:0.00} 人"); Ok(rake > side * 1.25f, "纵射应当比舷侧打倒更多的人"); }
        }
        // 三列桨舰挨撞：伊兹哈克等人算出 1.3 到 3 节就能撞坏船壳（海法大学，2024）；奥林匹亚号冲刺不到 9 节。洞多大由航行那一组按动能算，这里看进水
        foreach (float m2 in new[] { .05f, .3f, 1f }) { var t = new Tub("gk_tri", .3f); t.Open(t.At(0), m2, -.4f, 1, 1, Weap.Ram); float sec = t.Go(3600, s => s.S == SState.Sinking), all = sec + t.Go(3600); Console.WriteLine($"    三列桨舰水线下撞开 {m2} 平方米：{(t.S.S == SState.Ok ? "没沉，" + t.Line : $"{sec / 60:0.0} 分钟灌满，{all / 60:0.0} 分钟没入水里，{t.S.F.Why}")}"); if (m2 >= .3f) Ok(t.S.S != SState.Ok, "撞开这么大的洞应当灌满"); }
    }

    // ---- 铁甲舰 ----
    // 出膛穿深是装弹药表时定的数，拿它自己查自己没有意义；这里拿当年真打过的靶子和真打过的仗来对：装甲、木衬、距离、落速都是另外来的
    static void Iron()
    {
        var L = new (string ship, string ammo, float range, float y, float z, float from, float lo, float hi, string what)[]
        {
            ("bc_war", "s68_ball", 180, 1.2f, .05f, 90, 0, .05f, "勇士号的装甲（4.5 寸铁、18 寸柚木），1861 年舒伯里内斯打靶，68 磅滑膛炮 200 码打不穿"),
            ("bc_war", "a110_bolt", 180, 1.2f, .05f, 90, 0, .05f, "同一块靶子，110 磅阿姆斯特朗后装炮也打不穿"),
            ("bc_war", "r7_pal", 180, 1.2f, .05f, 90, .9f, 1, "七寸前装线膛炮的帕利瑟弹 200 码打得穿勇士号的靶子（1860 年代中期的打靶）"),
            ("bc_war", "r9_pal", 900, 1.2f, .05f, 90, .9f, 1, "九寸前装线膛炮 1000 码打得穿 4.5 寸的船"),
            ("cs_vir", "d11_ball", 60, 1.4f, .02f, 90, 0, .15f, "汉普顿锚地：监视者号的 11 寸炮贴着打，弗吉尼亚号的炮房裂了、没打穿"),
            ("cs_vir", "s32_ball", 200, 1.4f, .02f, 90, 0, .05f, "国会号、坎伯兰号的舷炮打弗吉尼亚号，全弹开"),
            ("cs_vir", "d15_ball", 250, 1.4f, .02f, 90, .1f, 1, "1863 年威霍肯号的 15 寸炮在 300 码上打破亚特兰大号同样的炮房（4 寸铁、18 寸木头）"),
            ("us_mon", "s32_ball", 200, .4f, 0, 90, 0, .1f, "查尔斯顿港的大口径滑膛炮打沉不了低舷监视舰：6 寸到 8 寸的圆弹打不穿"),
        };
        foreach (var q in L) { if (!SeaDb.Get.AmmoBy.TryGetValue(q.ammo, out var a)) { Ok(false, "没有弹 " + q.ammo); continue; } var t = new Tub(q.ship); if (!t.S.H.Real) { Console.WriteLine($"    {t.S.T.Name}：还是垫底的盒子船，{(q.ship == "bc_war" ? "照样查" : "没有炮房，跳过")}"); if (q.ship != "bc_war") continue; } int n = 60, hit = 0, through = 0; var r = new Rand(21, 1, 0, Use.Misc); for (int i = 0; i < n; i++) { t.New(); t.Shoot(a, q.range, new Vector3(0, q.y + r.R(-.3f, .3f), (q.z + r.R(-.12f, .12f)) * t.S.H.L), (q.from + r.R(-12, 12)) / 57.29578f); t.Go(1); if (t.Count(EvT.ShipHole) > 0) through++; if (t.Count(EvT.ShipHole) + t.Count(EvT.HullHit) > 0) hit++; } float k = through / (float)Math.Max(1, hit); Console.WriteLine($"    {a.Name} {q.range:0} 米打{t.S.T.Name}：打中 {hit}/{n}，打穿 {k * 100:0}%（{q.what}）"); Ok(hit > n * .7f, $"{q.ammo} 打 {q.ship}：只打中 {hit}/{n}"); Ok(k >= q.lo && k <= q.hi, $"{q.ammo} 打 {q.ship} 打穿 {k * 100:0}%，应当在 {q.lo * 100:0}% 到 {q.hi * 100:0}%：{q.what}"); }
    }

    // ---- 钢船 ----
    static void Steel()
    {
        var r = new Rand(12, 1, 0, Use.Misc); var db = SeaDb.Get;
        // 胡德号：1941 年 5 月 24 日，约 15 公里外一发 38 厘米穿甲弹引爆后部弹药库，三分钟内沉没，1418 人里活下来 3 个（英国海军网站、PBS）
        {
            var ap = Gun("xd_bis", 0, ShellK.Ap).a; var t = new Tub("xb_hoo", .8f); int n = 400, pen = 0, mag = 0, deep = 0; var sink = new List<float>(); var dead = new List<float>(); for (int i = 0; i < n; i++)
            {
                t.New(); t.Shoot(ap, 15100, new Vector3(0, r.R(-2, t.S.H.Fb + 6), r.R(-.47f, .47f) * t.S.H.L), C.PI / 2 + r.R(-.6f, .6f)); t.Go(1); var s = t.S; bool inside = false, hot = false; for (int k = 0; k < s.CN; k++) if (s.Comps[k].Hurt > .05f) { inside = true; if (s.H.Comps[k].K == CompK.Magazine) hot = true; } if (inside) pen++; if (hot) deep++; if (t.Count(EvT.Magazine) == 0) continue; mag++; sink.Add(1 + t.Go(1200)); dead.Add(s.Men.Dead / (float)s.Men.All);
            }
            Console.WriteLine($"    胡德号挨一发 {ap.Name}（15.1 公里，{n} 次）：打进船里炸 {pen * 100f / n:0}%，在弹药库里炸 {deep * 100f / n:0}%，引爆弹药库 {mag * 100f / n:0.0}%；引爆以后 {Med(sink):0} 秒沉没，当场死 {Med(dead) * 100:0}%"); Ok(mag > 0 && mag < n * .15f, $"一发引爆胡德号弹药库的机会 {mag * 100f / n:0.0}%，应当有、但不多"); Ok(Med(sink) is > 30 and < 400, $"弹药库爆炸后 {Med(sink):0} 秒沉没，史实约 3 分钟");
        }
        // 垫底的盒子船没有炮塔的面，弹打不中炮塔，只能靠旁边炸：全哑得多晚只对真船体查
        // 俾斯麦号：1941 年 5 月 27 日挨了 200 到 400 发 40.6、35.6、20.3、15.2、13.3 厘米炮弹，约半小时四座主炮全哑，没被炮弹直接打沉，自沉加鱼雷以后翻沉（kbismarck.com；残骸上主装甲带只有两处打穿）
        {
            var mix = new[] { ("xb_nel", 0, 60, 9000f), ("xb_kgv", 0, 52, 10000f), ("xb_cnt", 0, 90, 9000f), ("xb_nel", 1, 90, 7000f), ("xb_kgv", 1, 90, 7000f) }; int N = 16, afloat = 0, mag = 0; var took = new List<float>(); float mute = 0, flood = 0, dead = 0, state = 0; for (int i = 0; i < N; i++)
            {
                var t = new Tub("xd_bis", 2, 14, (uint)i + 1) { Log = false }; var L = new List<(AmmoDef a, float d)>(); foreach (var (ship, rank, n, d) in mix) { var a = Gun(ship, rank, rank == 0 ? ShellK.Ap : ShellK.He).a; for (int k = 0; k < n; k++) L.Add((a, d)); } for (int k = L.Count - 1; k > 0; k--) { int j = r.I(k + 1); (L[k], L[j]) = (L[j], L[k]); }
                float quiet = -1; int at = 0; foreach (var (a, d) in L) { t.Shoot(a, d, new Vector3(0, r.R(-1.5f, t.S.H.Fb + 16), r.R(-.45f, .45f) * t.S.H.L), (at++ % 3 == 0 ? -1 : 1) * C.PI / 2 + r.R(-.8f, .8f)); t.Go(90 * 60f / 255); Say(t, $"{at} 发", i == 0 && at % 15 == 0); if (!t.S.Here) break; if (quiet < 0) { bool all = true; for (int k = 0; k < t.S.MN; k++) if (t.S.H.Mounts[k].Gun >= 0 && db.Guns[t.S.H.Mounts[k].Gun].Cal > 300 && t.S.Mounts[k].S == MState.Ok) all = false; if (all) quiet = at; } }
                took.Add(at); if (!Gone(t.S)) afloat++; if (t.S.F.Why == Fate.Magazine) mag++; mute += (quiet < 0 ? L.Count : quiet) / N; flood += t.S.F.Flood / N; dead += t.S.Men.Dead / (float)t.S.Men.All / N; state += t.D.Condition(t.S).All / N; Console.WriteLine($"      {t.Line} {t.S.F.Why}");
            }
            Console.WriteLine($"    俾斯麦号每分钟挨 2.8 发大小炮弹（{N} 次）：挨到中位 {Med(took):0} 发沉（{afloat} 次挨完 {mix.Sum(q => q.Item3)} 发还浮着，{mag} 次炸了弹药库），主炮平均挨到 {mute:0} 发全哑，积水 {flood:0} 吨，死 {dead * 100:0}%，战力剩 {state * 100:0}%"); Ok(Med(took) >= 180, $"俾斯麦号挨了 {Med(took):0} 发就沉，史实两百发以上还浮着"); Ok(mag <= N * .4f, $"俾斯麦号没有炸弹药库：{mag}/{N}"); Ok(state < .15f, $"挨了这么多还有战力 {state:0.00}"); Ok(!new Tub("xd_bis").S.H.Real || mute is > 40 and < 330, $"主炮挨到 {mute:0} 发才全哑");
        }
        // 大和号：1945 年 4 月 7 日，两小时里挨了约 10 条鱼雷（多半在左舷）、几枚炸弹，向左翻沉，弹药库爆炸（美国海军历史和遗产司令部 H-044-3）；武藏号挨了约 19 条鱼雷、17 枚炸弹，撑了九个小时
        {
            float w = db.Torp["u22_13"].W; var need = new List<float>(); var mins = new List<float>(); int cap = 0, N = 12; for (int i = 0; i < N; i++) { var t = new Tub("xj_yam", 1.2f, 6, (uint)i + 1) { Log = false }; int n = 0; float sec = 0; while (!Gone(t.S) && n < 24) { int side = r.F() < .85f ? 1 : -1; float z = r.R(-.42f, .4f) * t.S.H.L; t.Under(new Vector3(side * (t.S.H.HalfAt(z, -5) + .5f), -5, z), w); n++; sec += t.Go(600, Gone); Say(t, $"{n} 条（z {z:0} 舷 {side}）", i < 2); } sec += t.Go(3600); need.Add(n); mins.Add(sec / 60); if (t.S.F.Why == Fate.Capsize) cap++; if (i < 3) Console.WriteLine($"      {n} 条后 {t.Line} {t.S.F.Why}"); }
            Console.WriteLine($"    大和号每十分钟挨一条 {w:0} 千克 TNT 的鱼雷，八成五打在左舷（{N} 次）：中位 {Med(need):0} 条沉（最少 {need.Min():0}，最多 {need.Max():0}），{Med(mins):0} 分钟，翻沉 {cap}/{N}"); Ok(Med(need) is >= 6 and <= 16, $"大和号中位 {Med(need):0} 条鱼雷沉没，史实约 10 条"); Ok(cap >= N / 3, $"大和号应当常常翻沉：{cap}/{N}");
        }
        // 贝尔法斯特号：1939 年 11 月 21 日一枚磁性沉底雷在船底下炸开：龙骨折弯、机舱震坏，外壳口子不大，没沉，伤 20 多人，修了三年（IWM、USNI）
        {
            var t = new Tub("xb_twn", .8f) { Log = false }; int N = 60, sunk = 0, broke = 0; float eng = 0, cut = 0, men = 0, flood = 0; for (int i = 0; i < N; i++) { t.New(); t.Under(new Vector3(r.R(-6, 6), -t.S.H.Dr - 14, r.R(0, .15f) * t.S.H.L), 560, Weap.Mine); t.Go(3600); var s = t.S; if (Gone(s)) sunk++; if (s.F.Broken) broke++; eng += s.W.Engine / N; cut += s.Dmg.Cut.Max() / N; men += (s.Men.Dead + s.Men.Hurt) / (float)N; flood += s.F.Flood / N; }
            Console.WriteLine($"    贝尔法斯特号船底下 14 米炸一枚磁性雷（{N} 次）：沉 {sunk}，折断 {broke}，主机剩 {eng * 100:0}%，骨架断 {cut * 100:0}%，死伤 {men:0} 人，进水 {flood:0} 吨"); Ok(sunk <= N * .25f, $"贝尔法斯特号没沉：{sunk}/{N}"); Ok(eng < .6f, $"主机应当震坏：剩 {eng:0.00}"); Ok(men is > 3 and < 120, $"死伤 {men:0} 人，史实二十来个");
        }
        // 谢菲尔德号：1982 年 5 月 4 日一枚飞鱼打在右舷水线上 2.4 米，洞约 1.2 乘 3 米，消防水管断了、电没了，火救不下来，约四小时后弃船，六天以后拖航中进水沉没；281 人里死 20、伤 26 以上（维基百科引英国国防部调查）
        {
            var m = db.Msl["exo"]; var a = db.AmmoOf(m.Ammo); var t = new Tub("zb_shf", 1, 5) { Log = false }; int N = 60, sunk = 0, big = 0; float dead = 0, all = 0, hole = 0, str = 0, bad = 0; for (int i = 0; i < N; i++) { t.New(); t.Fire(a, new Vector3(0, 2.4f, .08f * t.S.H.L), Vector3.Normalize(new Vector3(1, -.03f, .35f)), m.V, Weap.Missile); t.Go(5); hole += t.S.Tally.Holes / N; float f = 0; for (int k = 0; k < 24 && t.S.Here; k++) { t.Go(300); f = MathF.Max(f, t.S.W.Fire); } float left = t.D.Condition(t.S).All; if (f > .3f) { big++; bad += left; } if (Gone(t.S)) sunk++; dead += t.S.Men.Dead / (float)N; all += (t.S.Men.Dead + t.S.Men.Hurt) / (float)N; str += left / N; if (i < 2) Console.WriteLine("      两小时后 " + t.Line); }
            Console.WriteLine($"    谢菲尔德号水线上 2.4 米挨一枚{m.Name}（{N} 次）：洞 {hole:0.0} 平方米（史实约 3.6），大火 {big}/{N}，两小时内沉 {sunk}/{N}，死 {dead:0} 伤 {all - dead:0}（史实死 20、伤 26 以上），两小时后战力平均剩 {str * 100:0}%，着大火的剩 {bad / Math.Max(1, big) * 100:0}%"); Ok(hole is > 1 and < 9, $"洞 {hole:0.0} 平方米"); Ok(big > N * .35f, $"大火 {big}/{N}"); Ok(sunk <= N * .3f, $"谢菲尔德号不是当场沉的：{sunk}/{N}"); Ok(dead is > 5 and < 60, $"死 {dead:0} 人"); Ok(bad / Math.Max(1, big) < .4f, $"着了大火（真事就是这样）还剩 {bad / Math.Max(1, big):0.00} 战力"); Ok(str < .8f, $"挨了飞鱼平均还剩 {str:0.00} 战力");
        }
    }
}
