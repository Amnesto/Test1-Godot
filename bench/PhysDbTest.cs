using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 物理数据库的测试。用法：physdbtest           全部检查，有一项不对就返回 1
//   physdbtest fit         按网页版命中率重新拟合人的因素，写 phys/fit.json
//   physdbtest kinds [国家] 每个兵种用什么   physdbtest parr 护甲和网页版 parr 对比全表   physdbtest guns 每门炮每个弹种
public static class PhysDbTest
{
    static int _n, _bad; static PhysDb Db; static GameDb G;
    static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } }
    static void Near(float v, float want, float tol, string what) => Ok(MathF.Abs(v / want - 1) <= tol, $"{what}：算出 {v:g4}，应当 {want:g4}（±{tol * 100:0.#}%）");
    static void H(string s) => Console.WriteLine("\n== " + s);

    public static int Run(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); string mode = a.Length > 0 ? a[0] : ""; G = GameDb.Get; var sw = Stopwatch.StartNew(); if (mode == "fit") { PhysDb.NoFit = true; Db = new PhysDb(G); return Refit(); }
        try { Db = PhysDb.Get; } catch (InvalidDataException e) { Console.WriteLine(e.Message); return 1; }
        Console.WriteLine($"加载 {sw.ElapsedMilliseconds} 毫秒：弹药 {Db.Ammo.Length}，爆炸 {Db.Bursts.Length}，近战兵器 {Db.Melees.Length}，护甲 {Db.Armours.Length}，盾 {Db.Shields.Length}，身体 {Db.Bodies.Length}，武器 {Db.Weapons.Length}（其中拟合过的 {Db.Jobs.Count} 件、{Db.Jobs.Select(j => j.Key).Distinct().Count()} 组），炮 {Db.GunBy.Count}，兵种 {Db.Kinds.Length}");
        if (mode == "kinds") { foreach (var k in Db.Kinds) if (a.Length < 2 || a[1].Split(',').Contains(PhysDb.NatOf(k.K))) Console.WriteLine(Show(k)); return 0; } if (mode == "parr") { Parr(true); return 0; } if (mode == "guns") { Guns(true); return 0; }
        Tables(); Law(); Flight(); Examples(); Armour(); Guns(false); Rates(); Hands(); Parr(false); Equip(); Solid(); Fire(); Mixed(); Console.WriteLine($"\n{_n} 项检查，{_bad} 项不对，{sw.Elapsed.TotalSeconds:0.0} 秒"); return _bad > 0 ? 1 : 0;
    }

    // ---- 网页版的公式（每次扣扳机平均放倒几个人，对手没有护甲、站在空地上），见 sim_classic.md、sim_modern.md
    static float Web(FitJob j, float d) => j.Web switch
    {
        "arrow" => j.Nb * (.30f * MathF.Exp(-d / 52) + .012f), "pilum" => j.Nb * .40f * MathF.Exp(-d / 34), "musket" => j.Nb * (.36f * MathF.Exp(-d / 38) + .012f), "rifle" => j.Nb * (.17f * MathF.Exp(-d / 95) + .02f), "mg_old" => j.Nb * (.17f * MathF.Exp(-d / 120) + .018f), "mg" => j.Nb * (.007f + .050f * MathF.Exp(-d / 250)), "vmg" => j.Nb * (.007f + j.Q * .6f * MathF.Exp(-d / 190)),
        "arm" => j.Nb * (j.Arm.Q + j.Arm.P * MathF.Exp(-d / j.Arm.L)) * (.045f + .44f * MathF.Exp(-d / 38)), _ => throw new ArgumentException($"{j.Key}：没有 {j.Web} 这条公式")
    };
    static Est.Mark Target(FitJob j) => j.Web is "arrow" or "pilum" or "musket" or "rifle" or "mg_old" ? Est.Line3 : j.Web == "arm" ? Est.One : Est.Squad;
    // 狙击枪、架着的机枪不拟合 50 米以内：网页版那里故意压低，真的到了眼前不会那么不准
    static bool Sharp(FitJob j) => j.Web is "mg" or "vmg" || j.Web == "arm" && j.W.Sm < .0004f; static float[] Dist(FitJob j) { float r = j.W.Range, r0 = Sharp(j) ? 50 : 0; float[] all = [10, 15, 20, 30, 40, 50, 65, 80, 100, 125, 150, 185, 220, 265, 320, 400, 500, 620]; var l = all.Where(d => d >= r0 && d <= r * 1.02f).ToList(); if (l.Count == 0 || l[^1] < r * .93f) l.Add(r); return [.. l]; }
    static ArmourSet _cloth; static ArmourSet Cloth => _cloth ??= Db.ArmourBy["cloth"];
    // 每个距离的飞行情况，和打中一下、跳弹打中一下平均放倒几个人（枪弹会穿到后面几排）
    static (float d, float slope, float p, float p2, float web)[] Table(FitJob j) => [.. Dist(j).Select(d => { if (!Est.Flat(j.W.Ammo, d, out float v, out float s, out _, out _)) throw new InvalidDataException($"{j.Key} 的弹 {j.W.Ammo.Key} 打不到 {d} 米"); var t = Est.Of(j.W.Ammo, v); float more = Target(j).More; return (d, s, Est.Line(t, Cloth, more), Est.Line(Est.Slow(t, .5f), Cloth, more), Web(j, d)); })];
    // 1914 年以后架着的机枪，瞄准的比例还随距离涨（Squad.GunFire 的 Mg0、Mg1）
    static float Rate(WeaponDef w, float d, float slope, float p, float p2, in Est.Mark m, out float hit) { float pa = w.Pa; if (w.Rpm > 0 && w.Key.StartsWith("mg_")) w.Pa = MathF.Min(1, pa * (SquadBrain.Mg0 + d * SquadBrain.Mg1)); hit = Est.Hit(w, d, slope, m, out float skip); w.Pa = pa; return w.Per * (hit * p + skip * p2); }

    // 拟合：误差一格一格地试，瞄准的比例用三分法找，让各距离的对数误差平方和最小。瞄准的人太多就没有余地给精兵了，所以超过 .65 稍微扣分；滑膛枪瞄准的人太少，兵种的 acc（乘在 pa 上）就不起作用，所以低于 .4 也扣分
    static int Refit()
    {
        var o = new SortedDictionary<string, (float pa, float sa, float su, float rms, string who)>(StringComparer.Ordinal); int bad = 0; foreach (var j in Db.Jobs) if (Est.Reach(j.W.Ammo) < j.W.Range) { bad++; Console.WriteLine($"  打不到：{j.Key} 射程 {j.W.Range:0}，弹 {j.W.Ammo.Key} 最远 {Est.Reach(j.W.Ammo):0} 米"); } if (bad > 0) return 1; foreach (var j in Db.Jobs)
        {
            if (o.ContainsKey(j.Key)) continue; var w = j.W; var m = Target(j); var t = Table(j); (float cost, float pa, float sa, float su, float rms) best = (1e9f, .5f, .03f, w.Su, 9); float[] sus = j.Web is "musket" or "rifle" or "mg_old" ? [.13f, .17f, .21f, .25f, .30f, .35f, .40f] : j.W.Rpm > 0 && j.Web is "mg" or "vmg" ? [.05f, .07f, .09f, .11f] : [w.Su];
            float Err(float pa, float sa, float su) { w.Pa = pa; w.Sa = sa; w.Su = su; float e = 0; foreach (var q in t) { float r = MathF.Log(MathF.Max(1e-6f, Rate(w, q.d, q.slope, q.p, q.p2, m, out _)) / q.web); e += r * r; } return e / t.Length; }
            float s0 = !Sharp(j) ? .003f : .0012f; foreach (float su in sus) for (float sa = s0; sa < .13f; sa *= 1.06f) { float lo = .01f, hi = .97f; for (int i = 0; i < 26; i++) { float a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3; if (Err(a, sa, su) < Err(b, sa, su)) hi = b; else lo = a; } float pa = .5f * (lo + hi), e = Err(pa, sa, su), c = e + .15f * MathF.Max(0, pa - .65f) * MathF.Max(0, pa - .65f) + (su > .13f ? .02f * (su - .13f) : 0) + (j.Web == "musket" ? .5f * MathF.Max(0, .4f - pa) * MathF.Max(0, .4f - pa) : 0); if (c < best.cost) best = (c, pa, sa, su, MathF.Sqrt(e)); }
            o[j.Key] = (best.pa, best.sa, sus.Length > 1 ? best.su : 0, best.rms, j.Web); w.Pa = best.pa; w.Sa = best.sa; w.Su = best.su; if (best.rms > .35f) { bad++; Console.WriteLine($"  拟合得不好：{j.Key}（{j.Web}）误差 {best.rms:0.00}，比例 {best.pa:0.00}，误差角 {best.sa * 1000:0.0}，乱放 {best.su:0.00}：" + string.Join(" ", t.Select(q => $"{q.d:0}米 {Rate(w, q.d, q.slope, q.p, q.p2, m, out _):0.000}/{q.web:0.000}"))); }
        }
        var s = new StringBuilder("{\n\"note\": \"bench physdbtest fit 生成，不要手改。人的因素。rows：[真正瞄准的比例, 瞄准误差 1σ 毫弧度]。su：没瞄准的散布 1σ 弧度，没写的用 weapons.json 的 su。排枪的 su 比 physics.md 12.1 的 .12–.15 大：那里没算枪弹穿到后排和贴地弹起来，算上以后只有让没瞄准的人偏得更多，放倒的人数才对得上网页版。照 physics.md 12.1 的混合模型，让每次扣扳机平均放倒的人数在各距离上接近网页版；靶子：1914 年以前是三排横队（肩并肩 .78 米、前后 1.05 米，枪弹打穿第一个还会打到后排），以后单兵武器是空地上站着的一个人，架着的机枪是一班人（9 个散在 30 米宽里，瞄其中一个，网页版也是在班里随便挑人）；都没有护甲。rms 是各距离对数误差的均方根。v: 开头的是车载机枪，按弹药、判定次数、每次点射几发、q 分组\",\n\"rows\": {\n");
        s.Append(string.Join(",\n", o.Select(p => FormattableString.Invariant($"\"{p.Key}\":[{p.Value.pa:0.000},{p.Value.sa * 1000:0.0#}]")))); s.Append("\n},\n\"su\": {\n"); s.Append(string.Join(",\n", o.Where(p => p.Value.su > 0).Select(p => FormattableString.Invariant($"\"{p.Key}\":{p.Value.su:0.00}")))); s.Append("\n},\n\"rms\": {\n"); s.Append(string.Join(",\n", o.Select(p => FormattableString.Invariant($"\"{p.Key}\":{p.Value.rms:0.00}")))); s.Append("\n}\n}\n"); string f = Path.Combine(Paths.Phys, "fit.json"); File.WriteAllText(f, s.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"写好 {f}：{o.Count} 组，误差超过 .35 的 {bad} 组"); foreach (var g in o.GroupBy(p => p.Value.who)) Console.WriteLine($"  {g.Key,-7} {g.Count(),3} 组  比例 {g.Min(p => p.Value.pa):0.00}–{g.Max(p => p.Value.pa):0.00}  误差角 {g.Min(p => p.Value.sa) * 1000:0.0}–{g.Max(p => p.Value.sa) * 1000:0.0} 毫弧度  乱放 {g.Min(p => p.Value.su):0.00}–{g.Max(p => p.Value.su):0.00}  对数误差 平均 {g.Average(p => p.Value.rms):0.00} 最大 {g.Max(p => p.Value.rms):0.00}"); return 0;
    }

    static string W(int i) => i < 0 ? "-" : Db.Weapons[i].Key; static string Ml(int i) => i < 0 ? "-" : Db.Melees[i].Key;
    static string Show(KindPhys p) { var b = Db.Bodies[p.Body]; return $"{p.K.Id}|{p.K.Label}|{b.Man?.Key}|盾 {b.Shield?.Key ?? "-"}|{b.Mount}{(b.Beast != null && b.Beast.Key != "beast_none" ? " " + b.Beast.Key : "")}|{W(p.Weapon)}|{Ml(p.Melee)}/{Ml(p.Melee2)}|副 {W(p.Side)}{(p.Squad != null ? "|" + string.Join(" ", p.Squad.GroupBy(x => x).Select(g => W(g.Key) + "x" + g.Count())) : "")}|攻 {p.SkA:0.00} 守 {p.SkD:0.00} 瞄 {p.PaK:0.00} 误差 {p.SaK:0.00} 装填 {p.ReloadK:0.00}"; }

    // ---- 1 表对不对得上（键写错在加载时就报了，这里查加载查不出来的）
    static void Tables()
    {
        H("对照表"); foreach (var a in Db.Ammo) { Ok(a.M > 0 && a.DRef > 0 && a.F > 0 && a.Q > 0 && a.AFlesh > 0 && float.IsFinite(a.Q), $"弹药 {a.Key} 有数不对"); Ok(Db.Ammo[a.Id] == a, $"弹药 {a.Key} 的编号不对"); var b = a.Burst >= 0 ? Db.Bursts[a.Burst] : null; Ok(b == null || b.BallN > 0 || a.Fuze > 0, $"弹药 {a.Key} 会炸但没有引信"); Ok(b != null || a.Fuze is 0 or 2, $"弹药 {a.Key} 有引信但不会炸"); Ok(b == null || b.W > 0 || b.NFrag > 0 || b.BallN > 0, $"弹药 {a.Key} 的爆炸是空的，引擎不会引爆"); }
        foreach (var w in Db.Weapons) { Ok(Db.Weapons[w.Id] == w, $"武器 {w.Key} 的编号不对"); Ok(w.Pa is > 0 and <= 1 && w.Sa >= 0 && w.Cycle > 0 && w.Range > 0, $"武器 {w.Key} 的数不对：比例 {w.Pa} 误差 {w.Sa} 间隔 {w.Cycle} 射程 {w.Range}"); }
        int mil = 0; foreach (var k in Db.Kinds)
        {
            bool ride = k.K.Cls is Cls.Veh or Cls.Air; Ok(k.Melee >= 0 || ride, $"{k.K.Id} 没有近战兵器"); if (k.Melee >= 0) Ok(!Db.Melees[k.Melee].Charge, $"{k.K.Id} 平时用的是冲锋那一下 {Ml(k.Melee)}"); if (k.Melee2 >= 0) { Ok(Db.Melees[k.Melee2].Charge, $"{k.K.Id} 冲锋用的 {Ml(k.Melee2)} 不是冲锋的"); Ok(Db.Melees[k.Melee2].E >= Db.Melees[k.Melee].E * .95f, $"{k.K.Id} 冲锋 {Ml(k.Melee2)} 还不如平时 {Ml(k.Melee)}"); }
            Ok(k.K.Range <= 0 || k.Weapon >= 0 || k.K.Cls == Cls.Air, $"{k.K.Id} 射程 {k.K.Range} 但没有武器"); Ok(k.SkA > 0 && k.SkD > 0 && k.PaK > 0 && k.ReloadK > 0, $"{k.K.Id} 有系数不是正数"); if (k.Weapon >= 0 && k.K.Cls != Cls.Air) mil++; if (k.K.Cls == Cls.Art) { var f = Db.GunOf(k.K); Ok(f?.Main != null, $"{k.K.Id} 的炮查不到"); if (f?.Gun != null) { Ok(f.Gun.Lob == (k.K.Lob || k.K.Mo) || f.Gun.Key == "rk107", $"{k.K.Id} 曲射不一致：炮 {f.Gun.Key} {f.Gun.Lob}，兵种 {k.K.Lob}/{k.K.Mo}"); var x = k.K.Mix; if (!k.K.Modern) { Ok(x.ball <= 0 || f[Rd.Ball] != null, $"{k.K.Id} 要打实心弹，炮 {f.Gun.Key} 没有"); Ok(x.shell <= 0 || f[Rd.Shell] != null || f[Rd.He] != null, $"{k.K.Id} 要打爆炸弹，炮 {f.Gun.Key} 没有"); } Ok(x.shr <= 0 || f[Rd.Shr] != null, $"{k.K.Id} 要打榴霰弹，炮 {f.Gun.Key} 没有"); Ok(x.he <= 0 || f[Rd.He] != null || f[Rd.Shell] != null || k.K.At, $"{k.K.Id} 要打榴弹，炮 {f.Gun.Key} 没有"); Ok(k.K.Can <= 0 || f[Rd.Can] != null || k.K.Modern, $"{k.K.Id} 要打霰弹，炮 {f.Gun.Key} 没有"); } }
        }
        // 够不够得着
        foreach (var w in Db.Weapons) if (w.Ammo.Guide == Guide.None && w.Ammo.V0 > 0 && w.Range > 0) Ok(Est.Reach(w.Ammo) >= w.Range * .98f, $"武器 {w.Key} 射程 {w.Range}，弹 {w.Ammo.Key} 最远只有 {Est.Reach(w.Ammo):0} 米");
        var used = new HashSet<string>(Db.Weapons.Select(w => w.Ammo.Key)); foreach (var g in Db.GunBy.Values) foreach (var r in g.R) if (r != null) used.Add(r.Key); foreach (var a in G.Air.Keys) if (Db.AirOf(a) is { } f) { foreach (var x in new[] { f.Bomb, f.Bomb2, f.Rocket, f.Napalm }) if (x != null) used.Add(x.Key); foreach (var m in f.Miss) used.Add(m.A.Key); }
        Console.WriteLine($"  {mil} 个兵种有主武器；近战守备技巧抬到下限的 {Db.Floored} 个；没有兵种用到的弹药：{string.Join(" ", Db.Ammo.Where(a => !used.Contains(a.Key)).Select(a => a.Key))}"); Ok(Db.IdleRules.Length == 0, "kinds.json 里没有兵种套得上的规则：" + string.Join("；", Db.IdleRules));
        Console.WriteLine($"  查询：wb 手榴弹 {Db.Grenade("wb")?.Key}，xj 枪榴弹 {Db.RifleGrenade("xj")?.Key}（最近 {Db.MinRange(Db.RifleGrenade("xj"))} 米），xd 一次性火箭筒 {Db.Tube("xd")?.Key}，za {Db.Tube("za")?.Key}，wf 狙击枪弹 {Db.ArmWeapon("snp", "wf")?.Ammo.Key}，tig 主炮 {Db.VehGuns("tig")[0].Main.Ammo.Key}，z4 对空 {Db.VehAa("z4")?.Main.Ammo.Key}，il2 火箭 {Db.AirOf("il2")?.Rocket?.Key}");
    }

    // ---- 2 穿甲公式和积分器，physics.md 5.3、2.3
    static void Law()
    {
        H("穿甲公式、积分器（physics.md 5.3、2.3）"); float[] ar = [54, 147, 265, 403], ba = [361, 985, 1774, 2692]; for (int i = 0; i < 4; i++) { Near(Est.EReq(1.25f, .009f, i + 1, Est.Mild), ar[i], .03f, $"箭打 {i + 1} 毫米软钢"); Near(Est.EReq(2.6f, .0191f, i + 1, Est.Mild), ba[i], .03f, $"铅弹打 {i + 1} 毫米软钢"); }
        AmmoDef Mk(float m, float d, DragShape s, float f, float v) => new() { M = m, DRef = d, Shape = s, F = f, V0 = v }; (AmmoDef a, float deg, float r, string n)[] t = [(Mk(.060f, .0105f, DragShape.Const, 2.2f, 60), 40, 240.4f, "60 克箭"), (Mk(6, .118f, DragShape.Sphere, 1, 430), 3, 1006.7f, "12 磅炮"), (Mk(.0095f, .0078f, DragShape.G7, 1.15f, 838), .5f, 713.5f, "7.62 毫米弹")]; foreach (var q in t) Near(Est.Reach(q.a, q.deg * C.PI / 180), q.r, .03f, $"{q.n} {q.deg} 度射程");
    }

    // ---- 3 外弹道：公开的射程、存速。大角度射程用随高度变稀的空气单独算，因为引擎里空气密度不变
    static float Far(AmmoDef a, float deg)
    {
        float el = deg * C.PI / 180, vx = MathF.Cos(el) * a.V0, vy = MathF.Sin(el) * a.V0, x = 0, y = 0, t = 0, kb = Est.Kb(a); const float h = .02f; for (int i = 0; i < 20000; i++) { float u = MathF.Sqrt(vx * vx + vy * vy), snd = MathF.Sqrt(MathF.Max(.75f, 1 - 2.2558e-5f * y)), rho = MathF.Pow(MathF.Max(.2f, 1 - 2.2558e-5f * y), 4.256f), k = 1 / (1 + kb * rho * Est.Cd(a.Shape, u / snd) * u * h), nx = vx * k, ny = vy * k - C.Grav * h; if (t < a.BurnT) { nx += vx / u * a.Thrust / a.M * h; ny += vy / u * a.Thrust / a.M * h; } float py = y; x += .5f * h * (vx + nx); y += .5f * h * (vy + ny); vx = nx; vy = ny; t += h; if (y < 0) return x + vx * h * (y / MathF.Max(1e-3f, py - y)); } return x;
    }
    static void Flight()
    {
        H("外弹道：和公开的射程、存速比"); (string k, float d, float v)[] vs = [("r98", 500, 495), ("m80", 500, 522), ("r06", 500, 510), ("c303", 500, 470), ("c762r", 500, 455), ("m193", 300, 640), ("m855", 300, 655), ("m43", 300, 475), ("c545", 300, 635), ("p9", 100, 315), ("p45", 100, 257), ("m2ap", 1000, 480), ("minie", 300, 225), ("mart", 500, 257), ("mus18", 100, 290), ("bow_long", 200, 42), ("k36_ap", 1000, 695), ("k40_ap", 1000, 655), ("p17_ap", 1000, 800), ("m68_ap", 1000, 1360), ("a46_ap", 1000, 1660)];
        foreach (var q in vs) { float v = Est.Speed(Db.AmmoBy[q.k], q.d); Console.Write($"  {q.k} {q.d:0}米 {v:0}/{q.v:0}"); Near(v, q.v, .09f, $"{q.k} 飞 {q.d} 米以后的速度"); } Console.WriteLine();
        (string k, float deg, float r)[] rs = [("bow_long", 42, 230), ("bow_comp", 42, 240), ("xbow_w", 42, 240), ("sling_pb", 40, 170), ("jav_l", 40, 50), ("jav", 40, 38), ("mstk_he", 45, 690), ("mrt81_he", 45, 2400), ("mrt82_he", 45, 3040), ("mrt120_he", 45, 5700), ("m252_he", 45, 5650), ("hm2a1_he", 45, 11270), ("hfh18_he", 42, 10675), ("hm30_he", 44, 11800), ("hd30_he", 45, 15400), ("hm198_he", 45, 18100), ("h25p_he", 40, 10800), ("fzis_he", 37, 13290), ("w75_he", 40, 11000), ("w18_he", 16, 5970), ("k36_he", 45, 14800), ("rk107", 45, 8500)];
        foreach (var q in rs) { float r = Far(Db.AmmoBy[q.k], q.deg); Console.Write($"  {q.k} {r:0}/{q.r:0}"); Near(r, q.r, q.r < 1000 ? .20f : .13f, $"{q.k} 射程（{q.deg} 度）"); } Console.WriteLine();
    }

    // ---- 4 physics.md 第 16 节的例子（用库里的弹药和护甲；17–20 是引擎里的过程，不归数据管）
    static float E(string k, float d) { var a = Db.AmmoBy[k]; float v = d <= 0 ? a.V0 : Est.Speed(a, d); return .5f * a.M * v * v; }
    static float Need(string k, float mm, float deg = 0) { var a = Db.AmmoBy[k]; return Est.EReq(a.Q, a.Dc, mm, Est.Mild, MathF.Cos(deg * C.PI / 180), Est.Nx(a.Kind)); }
    static void Case(int n, string s, float have, float need, bool pass, float h0 = 0, float n0 = 0) { Console.WriteLine($"  {n,2} {s}：有 {have:0} 焦，要 {need:0} 焦，{(have > need ? "打穿" : "挡住")}{(h0 > 0 ? $"（文档 {h0:0} 对 {n0:0}）" : "")}"); Ok(have > need == pass, $"例 {n} 结果应当是{(pass ? "打穿" : "挡住")}"); if (h0 > 0) { Near(have, h0, .15f, $"例 {n} 能量"); Near(need, n0, .15f, $"例 {n} 门槛"); } }
    static void Examples()
    {
        H("physics.md 第 16 节的例子"); var S = Db.ArmourBy; Case(1, "铅弹丸 60 米打 1 毫米铜盔", E("sling_pb", 60), Need("sling_pb", .87f), false, 41, 242); Case(2, "长弓 200 米打 1.5 毫米胸甲，斜 30 度", E("bow_long", 200), Need("bow_long", 1.63f, 30), false, 53, 125); float mj = S["mailH"].P[2]; Case(3, "长弓 60 米打锁甲加衬甲", E("bow_long", 60), Need("bow_long", mj), false, 79, 120);
        var lc = Db.MeleeBy["lanceC"]; var bl = Est.Blow(lc, 9); Case(4, "夹枪冲锋打锁甲加衬甲", bl.E, Est.EReq(lc.Q, lc.Dc, mj, Est.Mild), true, 350, 293); float cu = S["cuir"].B[2], pr = S["tq17"].B[2]; Case(5, "燧发枪 50 米打 2.8 毫米胸甲", E("mus18", 50), Need("mus18", cu), true, 1703, 882); Case(6, "燧发枪 50 米打 5 毫米试过枪的胸甲", E("mus18", 50), Need("mus18", pr), false, 1703, 2070);
        float pl = S["plate"].B[2]; Case(7, "燧发枪 50 米打板甲骑士", E("mus18", 50), Need("mus18", pl), true, 1703, 581); var th = Est.Of(Db.AmmoBy["mus18"], Est.Speed(Db.AmmoBy["mus18"], 50)); float p7 = Est.At(th, S["plate"], 2); Console.WriteLine($"     打在胸上放倒的机会 {p7:0.00}（文档 .76）"); Near(p7, .76f, .1f, "例 7 胸部");
        var b12 = Db.AmmoBy["g12_ball"]; float v12 = Est.Speed(b12, 300), e12 = E("g12_ball", 300), per = e12 - After(b12, v12, 1); Console.WriteLine($"   8 12 磅炮 300 米：{e12 / 1000:0} 千焦（文档 311），每穿一个人少 {per / 1000:0.0} 千焦（文档 25）"); Near(e12, 311e3f, .05f, "例 8 能量"); Near(per, 25e3f, .2f, "例 8 每人"); float mm12 = Est.Pierce(b12, v12); Console.WriteLine($"   9 12 磅炮 300 米穿 {mm12:0.0} 毫米（文档 14.5）：一战坦克 8–12 毫米打得穿，“虎”式 82 毫米打不穿"); Near(mm12, 14.5f, .1f, "例 9 穿深");
        var ptr = Db.AmmoBy["ap145"]; float ep = E("ap145", 100), sh = Est.EReq(ptr.Q, ptr.Dc, Db.ShieldBy["aspis"].P, Est.Mild) + Est.EReq(ptr.Q, ptr.Dc, S["hoplB"].P[2], Est.Mild); Console.WriteLine($"  10 14.5 毫米反坦克枪 100 米 {ep / 1000:0} 千焦（文档 28），穿重步兵的盾和铜甲只花 {sh:0} 焦（文档约 310）"); Near(ep, 28e3f, .12f, "例 10 能量"); Ok(sh < 600, "例 10 门槛太高");
        var m80 = Db.AmmoBy["m80"]; float m11 = Est.Thick(E("m80", 100), m80.Q, m80.Dc, Est.Mild), p11 = Est.Mean(Est.Of(m80, Est.Speed(m80, 100)), S["plate"]); Console.WriteLine($"  11 7.62 毫米 100 米穿软钢 {m11:0.0} 毫米（文档 10.5），打全身板甲放倒的机会 {p11:0.00}（文档约 .8）"); Near(m11, 10.5f, .1f, "例 11 穿深"); Near(p11, .8f, .1f, "例 11 板甲"); Case(12, "9 毫米手枪弹 50 米打 2.8 毫米胸甲", E("p9", 50), Need("p9", cu), true, 439, 361); Case(12, "9 毫米手枪弹 50 米打 5 毫米胸甲", E("p9", 50), Need("p9", pr), false, 439, 846);
        var f1 = Est.Frag(5, 1000, 0); float f13 = Est.Thick(f1.E, 3, f1.Dc, Est.Mild), fn = Est.EReq(3, f1.Dc, S["hStl"].F[0], Est.Mild); Console.WriteLine($"  13 5 克破片每秒 1000 米穿软钢 {f13:0.0} 毫米（文档 8.0）；每秒 200 米时 100 焦，钢盔要 {fn:0} 焦（文档 221）"); Near(f13, 8, .05f, "例 13"); Ok(fn > 100, "例 13 钢盔应当挡得住"); var rp = Db.AmmoBy["rpg7"]; Console.WriteLine($"  14 РПГ-7 射流 {rp.P0:0} 毫米（文档 290），战斗部 {Db.Bursts[rp.Burst].W:0.0} 公斤"); Near(rp.P0, 290, .01f, "例 14");
        var rod = Db.AmmoBy["m256_ap"]; float e15 = E("m256_ap", 200), k15 = After(rod, Est.Speed(rod, 200), 8) / e15; Console.WriteLine($"  15 120 毫米长杆 200 米 {e15 / 1e6f:0.0} 兆焦（文档 5.1），穿过 8 个人还剩 {k15 * 100:0} %（文档 95）"); Near(e15, 5.1e6f, .06f, "例 15 能量"); Near(k15, .95f, .02f, "例 15 剩余"); var h155 = Db.Bursts[Db.AmmoBy["hm198_he"].Burst]; float dp = Est.Kpa(h155.W * 1.6f, 10), mu = h155.NFrag * h155.FragEff * .55f / (4 * C.PI * 100); Console.WriteLine($"  16 155 毫米榴弹 10 米外：超压 {dp:0} 千帕（文档 40），站着的人平均挨 {mu:0.00} 块破片（文档 .39）"); Near(dp, 40, .15f, "例 16 超压"); Near(mu, .39f, .1f, "例 16 破片");
    }
    // 穿过 n 个人（每人 24 厘米）以后剩多少焦
    static float After(AmmoDef a, float v, int n) { float e = .5f * a.M * v * v, k = a.Dc < .06f ? MathF.Pow(.06f / a.Dc, .6f) : 1, b = 2.2e-4f / k, c = 2 * a.AFlesh * 4e5f * 2.2e-4f / a.M; for (int i = 0; i < n; i++) { float q = 2 * MathF.Max(0, e - 8) / a.M; e = .5f * a.M * MathF.Max(0, ((1 + b * q) * MathF.Exp(-c * .24f) - 1) / b); } return e; }

    // ---- 5 打中没有护甲的人和各种护甲，physics.md 13.2、13.3
    static void Armour()
    {
        H("平均放倒的机会：没有护甲（physics.md 13.3）"); var S = Db.ArmourBy; Threat Sh(string k, float d) { var a = Db.AmmoBy[k]; return Est.Of(a, d <= 0 ? a.V0 : Est.Speed(a, d)); } Threat Ml(string k) => Est.Blow(Db.MeleeBy[k]);
        (string n, Threat t, float w, bool melee)[] u = [("箭", Sh("bow_long", 60), .345f, false), ("矛", Ml("sp2"), .40f, true), ("剑", Ml("sw1"), .40f, true), ("9 毫米", Sh("p9", 20), .40f, false), ("燧发枪 50 米", Sh("mus18", 50), .69f, false), ("5.56", Sh("m193", 100), .78f, false), ("7.62", Sh("m80", 100), .83f, false)]; foreach (var q in u) { float p = Est.Mean(q.t, null, Est.Front); Console.Write($"  {q.n} {p:0.00}/{q.w:0.00}"); Near(p, q.w, .15f, $"{q.n}打没有护甲的人"); } Console.WriteLine();
        H("护甲把机会降到几成（physics.md 13.2：箭 剑 矛 燧发枪）"); (string k, string n, float[] w)[] t = [("hopl", "麻胸甲、铜盔、胫甲", [.62f, .53f, .60f, .96f]), ("serg", "锁甲、衬甲、盔", [.34f, .35f, .36f, .90f]), ("plate", "全身板甲", [.30f, .17f, .15f, .89f]), ("song", "步人甲", [.28f, .29f, .29f, .88f]), ("buff", "牛皮外套、胸甲", [.50f, .47f, .51f, .91f])]; Threat[] th = [Sh("bow_long", 60), Ml("sw1"), Ml("sp2"), Sh("mus18", 50)];
        foreach (var q in t) { var r = th.Select(x => Est.Mean(x, S[q.k], Est.Front) / Est.Mean(x, null, Est.Front)).ToArray(); Console.WriteLine($"  {q.n,-12}{string.Join(" ", r.Select((v, i) => $"{v:0.00}/{q.w[i]:0.00}"))}"); for (int i = 0; i < 4; i++) Ok(MathF.Abs(r[i] - q.w[i]) <= .13f, $"{q.n} 第 {i + 1} 种：{r[i]:0.00}，应当 {q.w[i]:0.00} ± .13"); }
    }

    // ---- 6 每门炮：出膛穿深等于表里的，1000 米和网页版的指数曲线比
    static void Guns(bool all)
    {
        H("反坦克炮穿深：出膛 和 1000 米（网页版曲线）"); int n = 0; var l = new List<string>(); foreach (var g in Db.GunBy.Values)
        {
            if (all) Console.WriteLine($"  {g.Key} {g.Name} {string.Join("  ", g.R.Select((r, i) => r == null ? null : $"{(Rd)i}:{r.M:0.###}kg {r.V0:0}m/s{(r.P0 > 0 ? $" {r.P0:0}mm" : "")}{(r.Burst >= 0 ? " " + Db.Bursts[r.Burst].Key : "")}").Where(x => x != null))}"); if (g.Gun == null || g[Rd.Ap] is not { } a || a == g[Rd.Ht]) continue; float p0 = Est.Pierce(a, a.V0), p1 = PhysDb.Pierce(a, 1000), w0 = g.Gun.P0, w1 = float.IsInfinity(g.Gun.Decay) ? w0 : w0 * MathF.Exp(-1000 / g.Gun.Decay); n++; Near(p0, w0, .01f, $"{g.Key} 出膛穿深"); if (g.Gun.Cal > 24) Near(p1, w1, .15f, $"{g.Key} 1000 米穿深"); l.Add($"{g.Key} {p0:0} {p1:0}/{w1:0}");
        }
        float[] kd = [100, 500, 1000, 2000], kw = [162, 150, 136, 109]; Console.WriteLine("  88 毫米 KwK 36（physics.md 5.3 的模型值，那张表把 162 毫米放在 100 米）：" + string.Join("  ", kd.Select((d, i) => { float x = PhysDb.Pierce(Db.AmmoBy["k36_ap"], d); Near(x, kw[i], .08f, $"k36 {d} 米穿深"); return $"{d:0}米 {x:0}/{kw[i]:0}"; })));
        for (int i = 0; i < l.Count; i += 9) Console.WriteLine("  " + string.Join("  ", l.Skip(i).Take(9))); Console.WriteLine($"  {n} 门");
    }

    // ---- 7 拟合出来的命中率。每个年代挑一个有代表性的兵种
    static readonly (string era, string kind)[] Rep = [("bz", "eg_arc"), ("ia", "nv_arc"), ("gp", "pe_arc"), ("rr", "ro_has"), ("re", "ha_xb"), ("em", "um_bow"), ("hm", "cr_xbow"), ("lm", "en_long"), ("dis", "es_arq"), ("tyw", "sw_musk"), ("syw", "px_line"), ("nap", "fr_line"), ("in", "us_line"), ("bx", "bw_line"), ("ww", "wb_rif"), ("w2", "xu_rif"), ("c6", "va_rif"), ("c8", "zr_rif"), ("m0", "uc_rif"), ("m2", "ya_rif")];
    static void Rates()
    {
        H("命中率：每次扣扳机平均放倒几个人，我们/网页版（各年代一个代表兵种，都乘了兵种自己的 acc）"); var seen = new HashSet<string>(); foreach (var (era, id) in Rep)
        {
            var k = G.Kind.GetValueOrDefault(id) ?? G.Kinds.FirstOrDefault(q => q.Cls == Cls.Inf && q.Range > 0 && !q.Snp && (q.Eras.Length > 0 ? q.Eras : G.Nat[PhysDb.NatOf(q)].Eras).Contains(era)); Ok(k != null, $"年代 {era} 没有会射击的兵种"); if (k == null) continue; seen.Add(era); var p = Db.Of(k); var w = Db.Weapons[p.Weapon]; var j = Db.Jobs.FirstOrDefault(q => q.W == w); Ok(j != null, $"{k.Id} 的武器 {w.Key} 没有拟合"); if (j == null) continue;
            var m = Target(j); var t = Table(j); float pa = w.Pa, le = 0, sum = 0; var s = new StringBuilder(); w.Pa = MathF.Min(1, pa * p.PaK); foreach (var q in t) { float r = Rate(w, q.d, q.slope, q.p, q.p2, m, out float hit), web = q.web * k.Acc; le += MathF.Log(r / web) * MathF.Log(r / web); sum += r / web; if (q.d is 15 or 30 or 50 or 100 or 150 or 220 or 320 || q == t[^1]) s.Append($" {q.d:0}米 {r:0.000}/{web:0.000}(中 {hit:0.000})"); } w.Pa = pa; le = MathF.Sqrt(le / t.Length); Console.WriteLine($"  {era,-3} {k.Label}（{k.Id}）{w.Name}：瞄准 {pa:0.00}×{p.PaK:0.00} 误差 {w.Sa * 1000:0.0}{s}  平均 {sum / t.Length:0.00} 倍"); Ok(le < .40f && sum / t.Length is > .8f and < 1.25f, $"{k.Id} 和网页版差太多：对数误差 {le:0.00}，平均 {sum / t.Length:0.00} 倍");
        }
        Ok(seen.Count == G.Eras.Length, $"只覆盖了 {seen.Count} 个年代，一共 {G.Eras.Length} 个"); int bad = 0; float worst = 0; string wk = ""; foreach (var j in Db.Jobs.DistinctBy(j => j.Key)) { var m = Target(j); float e = 0; var t = Table(j); foreach (var q in t) { float r = MathF.Log(Rate(j.W, q.d, q.slope, q.p, q.p2, m, out _) / q.web); e += r * r; } e = MathF.Sqrt(e / t.Length); if (e > worst) { worst = e; wk = j.Key; } if (e > .40f) { bad++; Console.WriteLine($"  差得多的：{j.Key} {e:0.00}"); } } Console.WriteLine($"  全部 {Db.Jobs.DistinctBy(j => j.Key).Count()} 组里对数误差超过 .40 的 {bad} 组，最大 {worst:0.00}（{wk}）"); Ok(bad == 0, "有武器的命中率和网页版差得多，要重新拟合");
        var mu = Db.Jobs.First(q => q.W.Key == "mus18"); float[] ds = [15, 30, 50, 100], ws = [.30f, .21f, .13f, .045f]; Console.Write("  燧发枪每发放倒几个，跳弹、穿到后排的都算（physics.md 13.3 的命中率乘它假设的 .85）："); foreach (var (q, i) in Table(mu).Where(q => q.d is 15 or 30 or 50 or 100).Select((q, i) => (q, i))) { float r = Rate(mu.W, q.d, q.slope, q.p, q.p2, Est.Line3, out _); Console.Write($" {ds[i]:0}米 {r:0.000}/{ws[i] * .85f:0.000}"); Near(r, ws[i] * .85f, .25f, $"燧发枪 {ds[i]} 米每发放倒"); } Console.WriteLine();
    }

    // ---- 8 近战：打实的基准机会、攻守换算以后同水平互打还是 .15
    static void Hands()
    {
        H("近战：没有护甲的人挨一下倒下的机会 × 打实的基准机会 = 每次出手 .15"); Console.WriteLine("  " + string.Join("  ", Db.Melees.Where(m => m.E < 500).Select(m => { float p = Est.Mean(Est.Blow(m), null, Est.OnFoot), l = Db.Land(m); return $"{m.Key} {p:0.00}×{l:0.00}={p * l:0.00}"; })));
        float lo = 9, hi = 0; string wl = "", wh = ""; int n = 0; var r = new List<float>(); foreach (var k in Db.Kinds) { if (k.Melee < 0 || k.K.Cls is Cls.Veh or Cls.Air || k.K.Big != BigK.No) continue; float e = 0, w = 0; foreach (var (m, q) in new[] { ("sp2", .4f), ("sw1", .4f), ("bayo", .2f) }) { var md = Db.MeleeBy[m]; e += q * Math.Clamp(Db.Land(md) / k.SkD, .02f, .95f) * Est.Struck(Db.Bodies[k.Body], md); w += q; } float x = e / w / (.15f / k.K.Def); r.Add(x); n++; if (x < lo) { lo = x; wl = k.K.Id; } if (x > hi) { hi = x; wh = k.K.Id; } }
        r.Sort(); Console.WriteLine($"  攻 1.0 的人用矛、剑、刺刀打 {n} 个兵种，每下杀伤 ÷ 网页版 .15/def：中间值 {r[n / 2]:0.00}，最小 {lo:0.00}（{wl}），最大 {hi:0.00}（{wh}），超出 .8–1.25 的 {r.Count(x => x is < .8f or > 1.25f)} 个"); Near(r[n / 2], 1, .1f, "近战换算的中间值");
        foreach (var k in Db.Kinds.Where(k => k.K.Big != BigK.No).Take(6)) Console.WriteLine($"  {k.K.Label}（{k.K.Id}）：网页版血 {k.K.Hp:0.#} 守 {k.K.Def:0.0} → 守备技巧 {k.SkD:0.00}，双手矛每下平均扣血 {Est.Struck(Db.Bodies[k.Body], Db.MeleeBy["sp2"]):0.000}");
    }

    // ---- 9 每个 1914 年以前的兵种：护甲和盾把一支典型的箭（复合弓 60 米）挡掉多少，和网页版 parr 比
    static void Parr(bool all)
    {
        H("护甲和网页版 parr 对比（60 米外的箭：复合弓 52 焦和长弓 79 焦的平均）"); var th = new[] { "bow_comp", "bow_long" }.Select(k => { var a = Db.AmmoBy[k]; Est.Flat(a, 60, out float v, out float sl, out _, out _); return (t: Est.Of(a, v), sl); }).ToArray(); float Shot(BodyDef x) => th.Average(q => Est.Shot(x, q.t, q.sl)); float bare = Shot(new BodyDef { Man = Cloth }); int n = 0, o = 0; var l = new List<(float r, string s)>(); var rs = new List<float>();
        foreach (var k in Db.Kinds) { if (k.K.Modern || k.K.Cls == Cls.Art || k.K.Big != BigK.No || J.E(k.K.Raw, "parr").ValueKind != System.Text.Json.JsonValueKind.Number) continue; var b = Db.Bodies[k.Body]; float b0 = b.Mount == Mount.Horse ? Shot(new BodyDef { Mount = Mount.Horse, Man = Cloth }) : bare, p = Shot(b) / b0, r = p / k.K.Parr; n++; rs.Add(r); if (r is < .8f or > 1.25f) o++; if (all || r is < .8f or > 1.25f) l.Add((r, $"{k.K.Id} {k.K.Label} {b.Man.Key}{(b.Shield != null ? "+" + b.Shield.Key : "")}{(b.Beast != null && b.Beast.Key != "beast_none" ? "+" + b.Beast.Key : "")} {p:0.00}/{k.K.Parr:0.00}")); }
        rs.Sort(); Console.WriteLine($"  {n} 个兵种，比值中间值 {rs[n / 2]:0.00}，在 .8–1.25 以外的 {o} 个：");
        foreach (var g in l.OrderBy(x => x.r).Chunk(all ? 1 : 4)) Console.WriteLine("  " + string.Join("；", g.Select(x => $"{x.r:0.00} {x.s}")));
    }

    // ---- 10 真开几仗，查每个兵手里的东西
    static void Equip()
    {
        // 公民精锐和圣队穿青铜胸甲，普通肩襻甲重步兵仍穿麻甲。五种都持大圆盾。
        foreach (string id in new[] { "gs_spa", "gt_sac", "gk_hop", "gs_hop", "gt_hop" })
        {
            var panoply = Db.Bodies[Db.Of(G.Kind[id]).Body];
            string armour = id is "gs_spa" or "gt_sac" ? "hoplB" : "hopl";
            Ok(panoply.Man.Key == armour && panoply.Shield?.Key == "aspis", id + " 重步兵甲盾");
        }

        // 两个班沿用原武器键，选兵表、士兵手中导弹和实际飞行弹必须一同换型。
        foreach (string id in new[] { "za_rif", "za_drg" })
        {
            var team = Db.Of(G.Kind[id]);
            var launchers = team.Squad.Where(i => i >= 0).Select(i => Db.Weapons[i]).Where(w => w.Key == "drg").ToArray();
            Ok(launchers.Length == 1 && launchers[0].Name.Contains('Ⅱ') && launchers[0].Range == 1000
                && launchers[0].Ammo is { Key: "msl_drg", Guide: Guide.Saclos, P0: 610 } a && a.Name.Contains("Dragon II"),
                $"{id} 应配一具龙Ⅱ，武器和实际飞行弹都要换型");
        }
        H("发装备：几张图、几个年代各开一仗"); (string map, string era, string x, string y)[] t = [("m001", "gp", "mk", "pe"), ("m030", "hm", "cr", "mo"), ("m060", "nap", "fr", "gb"), ("m080", "ww", "wb", "wd"), ("m100", "c8", "za", "zr"), ("m095", "m0", "uc", "ua"), ("m100", "m2", "yr", "ya")];
        foreach (var (map, era, x, y) in t)
        {
            string f = Path.Combine(Paths.Data, "land", map + ".land"); if (!File.Exists(f)) { Ok(false, $"没有地图 {map}"); continue; } var s = new BattleSetup { MapFile = f, Seed = 7 }; foreach (string nt in new[] { x, y }) { var q = new FactionSetup { Nation = nt, Era = era }; int i = 0; foreach (var k in G.KindsOf(nt, era)) q.Units.Add(new UnitSetup { Kind = k.Id, Men = Skirmish.MenOf(k, .3f), X = (i % 8 - 4) * 60, Z = (nt == x ? -1 : 1) * (80 + i++ / 8 * 40) }); s.Factions.Add(q); }
            var b = new Battle(s); var M = b.M; int men = 0, arm = 0, mel = 0, sh = 0, bad = 0; foreach (var u in b.Units) { var p = b.Ph.Of(u.K); for (int i = u.O; i < u.O + u.N0; i++) { men++; if (M.Arm[i] >= 0) arm++; if (M.Mel[i] >= 0) mel++; if (M.Shield[i] > 0) sh++; bool foot = u.K.Cls is Cls.Inf or Cls.Cav or Cls.Gen; if (M.Body[i] != p.Body || M.Mnt[i] != b.Ph.Bodies[M.Body[i]].Mount || foot && M.Mel[i] < 0 || foot && u.K.Range > 0 && p.Squad == null && M.Arm[i] < 0 || M.Arm[i] >= 0 && M.Mag[i] < 1) { if (bad++ < 3) Console.WriteLine($"  不对：{u.K.Id} 第 {i - u.O} 人 武器 {W(M.Arm[i])} 近战 {Ml(M.Mel[i])} 弹匣 {M.Mag[i]}"); } if (p.Squad != null && u.K.Cls != Cls.Art) if (M.Arm[i] != p.Squad[(i - u.O) % p.Squad.Length]) bad++; } } Ok(bad == 0, $"{map} {era} 有 {bad} 个兵的装备不对"); Console.WriteLine($"  {map} {era} {x} 对 {y}：{b.Units.Count} 队 {men} 人，{arm} 人有枪弓，{mel} 人有近战兵器，{sh} 人有盾");
        }
    }

    // ---- 11 所有表里没有 NaN、无穷大、负数；读两遍一模一样；很多线程同时拿、同时查也一样；查不到的一律是 null，不出错
    static string Dump(object o, string who)
    {
        var s = new StringBuilder(who); foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) { object v = f.GetValue(o); if (v is float x) { Ok(float.IsFinite(x) && x >= 0, $"{who} 的 {f.Name} 是 {x}"); s.Append(BitConverter.SingleToInt32Bits(x)).Append(','); } else if (v is float[] a) { Ok(a.All(y => float.IsFinite(y) && y >= 0), $"{who} 的 {f.Name} 有坏数"); foreach (float y in a) s.Append(BitConverter.SingleToInt32Bits(y)).Append(','); } else if (v is short[] q) s.AppendJoin(',', q); else if (v is string or bool or int or short or byte or Enum) s.Append(v).Append(','); else if (f.Name is "Ammo" or "Man" or "Beast" or "Shield" && v != null) s.Append(v.GetType().GetField("Key").GetValue(v)).Append(','); }
        return s.ToString();
    }
    static string All(PhysDb d) => string.Join("\n", d.Ammo.Select(x => Dump(x, "弹药 " + x.Key)).Concat(d.Bursts.Select(x => Dump(x, "爆炸 " + x.Key))).Concat(d.Melees.Select(x => Dump(x, "近战 " + x.Key))).Concat(d.Weapons.Select(x => Dump(x, "武器 " + x.Key))).Concat(d.Armours.Select(x => Dump(x, "护甲 " + x.Key))).Concat(d.Shields.Select(x => Dump(x, "盾 " + x.Key))).Concat(d.Bodies.Select(x => Dump(x, "身体 " + x.Key))).Concat(d.Kinds.Select(x => Dump(x, "兵种 " + x.K.Id))));
    static void Solid()
    {
        H("坏数、重复加载、多线程、查不到"); string a = All(Db), b = All(new PhysDb(G)); Ok(a == b, "同一份数据读两遍结果不一样"); var gs = G.Nat.Keys.ToArray(); int off = 0; Parallel.For(0, 64, i => { var d = PhysDb.Get; if (d != Db) System.Threading.Interlocked.Increment(ref off); foreach (string n in gs) if (d.Grenade(n) != Db.Grenade(n) || d.Tube(n) != Db.Tube(n) || d.ArmWeapon("snp", n) != Db.ArmWeapon("snp", n)) System.Threading.Interlocked.Increment(ref off); }); Ok(off == 0, $"多线程拿到的不一样 {off} 次");
        foreach (string n in new[] { null, "", "没有这国", "fr" }) Ok(Db.ThrowKey(n) == null && Db.Grenade(n) == null && Db.AtGrenade(n) == null && Db.RifleGrenade(n) == null && Db.Tube(n) == null, $"国家“{n}”不该有近现代的投掷物"); Ok(Db.ArmWeapon(null) == null && Db.ArmWeapon("没有") == null && Db.ArmWeapon("snp", "没有") == Db.WeaponBy["snp"], "查单兵武器"); Ok(Db.Gun(null) == null && Db.Gun("没有") == null && Db.Missile(null) == null && Db.VehGuns(null).Length == 0 && Db.VehGuns("没有").Length == 0 && Db.VehAa(null) == null && Db.AirOf(null) == null && Db.GunOf(null) == null && Db.AaOf(null) == null && Db.MinRange(null) == 0 && Db.Tnt(null) == 0, "查不到的应当是空的");
        foreach (string n in gs) { bool m = G.Nat[n].Eras.Any(e => G.Era[e].Modern); Ok(!m || Db.Grenade(n) != null, $"近现代的 {n} 没有手榴弹"); } Console.WriteLine($"  {a.Length / 1024} KB 的表读两遍逐字相同，{gs.Length} 国查了 64 遍");
    }

    // ---- 12 打停的节奏、散布：网页版的规则折成 MagN、Reload、Cycle；曲射标记和引擎的规矩一致
    static void Fire()
    {
        H("打停的节奏、曲射、长杆"); foreach (var w in Db.Weapons) { Ok(!w.High || w.Ammo.BurnT <= 0, $"{w.Key} 是火箭弹又标成高抛，两公里以内打不了"); Ok(w.MagN >= 1 && w.Per >= 1 && w.Reload >= 0, $"{w.Key} 的弹匣、点射数不对"); }
        int n = 0; float lo = 9, hi = 0; foreach (var k in G.Kinds) if (Db.GunOf(k) is { Mg: true, Main: { } w } && Db.Jobs.FirstOrDefault(j => j.W == w) is { Web: "mg_old" } job) { float mine = 0, web = 0; foreach (var q in Table(job)) { mine += Rate(w, q.d, q.slope, q.p, q.p2, Est.Line3, out _) / (w.Cycle + w.Reload / w.MagN); web += 55 * (.17f * MathF.Exp(-q.d / 120) + .018f) / (1.85f + k.Reload); } float r = mine / web, rpm = w.Per * 60 / w.Cycle; n++; lo = MathF.Min(lo, r); hi = MathF.Max(hi, r); Ok(r is > .8f and < 1.25f, $"{k.Id} 长时间平均的火力是网页版的 {r:0.00} 倍"); Ok(rpm is > 300 and < 900, $"{k.Id} 点射时一分钟 {rpm:0} 发，不像真的"); }
        Console.WriteLine($"  1914 年以前的机枪 {n} 种：长时间平均火力是网页版的 {lo:0.00}–{hi:0.00} 倍"); Ok(n > 0, "没有 1914 年以前的机枪");
        int mg = 0, ac = 0, ms = 0, aa = 0; foreach (var v in G.Veh.Values) { var f = Db.VehGuns(v.Key); Ok(f.Length == v.W.Length, $"车辆 {v.Key} 的武器数不对"); for (int i = 0; i < f.Length; i++) { var g = v.W[i]; if (f[i].Main is not { } w) { Ok(g.R <= 0, $"车辆 {v.Key} 第 {i} 件武器是空的"); continue; } if (g.K == 'r') { ms++; Ok(w.Cycle >= g.C * .99f && w.MagN == Math.Max(1, g.N), $"{w.Key} 的导弹间隔 {w.Cycle}，应当 {g.C}"); } else if (g.K != 'g') { if (g.Cn >= 20) ac++; else mg++; Ok(w.MagN == 14 && w.Reload is 3.6f or 5, $"{w.Key} 打停不对"); Ok(Db.Jobs.Any(j => j.W == w), $"{w.Key} 没有拟合"); if (g.Cn >= 20) Ok(f[i][Rd.Ap].Sa == w.Sa && f[i][Rd.Ap].Pa == w.Pa, $"{w.Key} 穿甲弹和榴弹的瞄准不一样"); } else foreach (var x in f[i].By) if (x != null) Ok(!x.High && x.Reload == g.C, $"{x.Key} 车上的炮不该高抛，间隔 {x.Reload}"); } if (Db.VehAa(v.Key)?.Main is { } z) { aa++; Ok(z.MagN > 1 && z.Reload > 1, $"{z.Key} 防空炮没有停顿"); } }
        Console.WriteLine($"  车上机枪 {mg}、机关炮 {ac}、导弹 {ms}、防空 {aa} 件"); foreach (var k in G.Kinds) if (Db.GunOf(k) is { Gun: not null } f && k.Cls == Cls.Art) { foreach (var x in f.By) if (x != null) { Ok(x.MagN == Math.Max(1, k.Rk), $"{x.Key} 一次装 {x.MagN} 发"); Ok(k.Rk > 0 || MathF.Abs(x.Reload - k.Reload) < 1e-3f, $"{x.Key} 间隔 {x.Reload}，兵种 {k.Reload}"); } if (!f.Gun.Lob && f[Rd.He] is { } he && f[Rd.Ap] is { } ap && ap != he) Ok(he.Sa < ap.Sa, $"{k.Id} 平射榴弹的误差应当另给"); }
        foreach (var p in Db.Kinds) if (p.Melee >= 0 && (Db.Melees[p.Melee].ReachMin > 0 || p.Melee2 >= 0 && Db.Melees[p.Melee2].ReachMin > 0)) Ok(Db.Bodies[p.Body].Mount == default && !Db.Melees[p.Melee].Charge && (p.Melee2 < 0 || Db.Melees[p.Melee2].ReachMin <= 0), $"{p.K.Id} 不是步兵的长杆，却会被引擎当成架着的长枪阵");
    }

    // ---- 13 八方混战：古代、近现代混在一起，同一国出现两次，人数从 1 到几十；标枪兵带几枝
    static void Mixed()
    {
        H("八方混战发装备"); string f = Path.Combine(Paths.Data, "land", "m010.land"); if (!File.Exists(f)) { Ok(false, "没有地图 m010"); return; } var s = new BattleSetup { MapFile = f, Seed = 3 }; (string n, string e)[] t = [("eg", "bz"), ("ro", "rr"), ("mo", "hm"), ("fr", "nap"), ("wd", "ww"), ("xu", "w2"), ("zr", "c8"), ("ub", "m0")]; int fi = 0;
        foreach (var (n, e) in t) { var q = new FactionSetup { Nation = n, Era = e }; int i = 0; foreach (var k in G.KindsOf(n, e)) q.Units.Add(new UnitSetup { Kind = k.Id, Men = i % 3 == 0 ? 1 : i % 3 == 1 ? 2 : Skirmish.MenOf(k, .3f), X = (i % 8 - 4) * 40 + (fi % 4 - 1.5f) * 350, Z = (fi / 4 * 2 - 1) * (120 + i++ / 8 * 30) }); Ok(q.Units.Count > 0, $"{n} {e} 没有兵种"); s.Factions.Add(q); fi++; }
        var b = new Battle(s); var M = b.M; int men = 0, bad = 0, jav = 0; foreach (var u in b.Units) { var p = b.Ph.Of(u.K); for (int i = u.O; i < u.O + u.N0; i++) { men++; if (M.Body[i] != p.Body || M.Hp[i] != 1 || M.Arm[i] >= b.Ph.Weapons.Length || M.Mel[i] >= b.Ph.Melees.Length || M.Arm[i] >= 0 && M.Mag[i] < 1) bad++; if (M.Arm[i] >= 0 && !u.K.Modern && (u.K.Pil > 0 || u.K.Jn > 0)) { jav++; if (M.Mag[i] != (u.K.Pil > 0 ? u.K.Pil : u.K.Jn)) bad++; } } } Ok(bad == 0, $"{bad} 个兵的装备不对"); Ok(jav > 0, "没有带标枪的兵"); Console.WriteLine($"  {b.Units.Count} 队 {men} 人，其中 {jav} 个带标枪的按兵种的枝数发");
    }
}
