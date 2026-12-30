using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 阵列脑的测试项目
public static partial class FormTest
{
    static (float x, float z, float dir) Mean(Battle b, Unit u) { double x = 0, z = 0; int n = 0; for (int m = u.O; m < u.O + u.N0; m++) if (b.M.Alive[m] == 1) { x += b.M.X[m]; z += b.M.Z[m]; n++; } return ((float)(x / Math.Max(1, n)), (float)(z / Math.Max(1, n)), u.Dir); }
    static void Run(Battle b, float sec, Action each = null) { float t = b.T + sec; while (b.T < t) { b.Step(); each?.Invoke(); b.Events.Clear(); } }
    static float Near(Battle b, Unit u) { float s = 0; int n = 0; for (int i = u.O; i < u.O + u.N0; i++) { if (b.M.Alive[i] != 1) continue; float d = 99; for (int j = u.O; j < u.O + u.N0; j++) if (j != i && b.M.Alive[j] == 1) d = MathF.Min(d, M0.Hyp(b.M.X[i] - b.M.X[j], b.M.Z[i] - b.M.Z[j])); s += d; n++; } return s / Math.Max(1, n); }

    // 从上往下看：formtest pic 甲 乙 方式 距离 秒,秒,… [甲队形 乙队形]，每个时刻一格，写到 data/local/form/pic.png。线头是朝向，亮的是刚出过手的，灰的是倒下的
    static int Pic(string[] a)
    {
        var ts = a[5].Split((char)44).Select(N).ToArray(); var b = Two(a[1], a[2], N(a[4]), fa: a.Length > 6 ? Enum.Parse<Form>(a[6]) : Form.Line, fb: a.Length > 7 ? Enum.Parse<Form>(a[7]) : Form.Line); var U = b.Units; var go = Order.Attack(1, a[3] == "rush", a[3] == "rush"); if (a[3] != "hold") b.Cmd(U[0], go); int w = 560, h = 640, cols = Math.Min(3, ts.Length), rows = (ts.Length + cols - 1) / cols; var px = new byte[w * cols * h * rows * 3]; Array.Fill(px, (byte)26); const float S = 7;
        for (int k = 0; k < ts.Length; k++)
        {
            Run(b, ts[k] - b.T, () => { if (a[3] != "hold" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); }); float cx = (U[0].X + U[1].X) / 2, cz = (U[0].Z + U[1].Z) / 2; int ox = k % cols * w, oy = k / cols * h; void Dot(float x, float z, int r, byte R, byte G, byte B) { int X = (int)(w / 2 + (x - cx) * S), Y = (int)(h / 2 - (z - cz) * S); for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) if (X + i >= 0 && X + i < w - 2 && Y + j >= 0 && Y + j < h - 2) { int q = ((oy + Y + j) * w * cols + ox + X + i) * 3; px[q] = R; px[q + 1] = G; px[q + 2] = B; } }
            for (int m = 0; m < b.M.N; m++) { var u = U[b.M.Un[m]]; if (b.M.St[m] == Do.Off) continue; if (b.M.Alive[m] != 1) { Dot(b.M.X[m], b.M.Z[m], 1, 95, 85, 85); continue; } bool hot = b.T - b.M.HitT[m] < .8f || b.T - b.M.ShotT[m] < .8f; var (s, c) = MathF.SinCos(b.M.Dir[m]); int r = u.Horse ? 3 : 2; byte R = (byte)(u.Fac == 0 ? 80 : 235), G = (byte)(hot ? 230 : 110), B = (byte)(u.Fac == 0 ? 245 : 70); for (float q = 0; q < (u.Horse ? 1.4f : .8f); q += .12f) Dot(b.M.X[m] + s * q, b.M.Z[m] + c * q, 0, 230, 230, 230); if (u.Horse) Dot(b.M.X[m] - s * .6f, b.M.Z[m] - c * .6f, 2, R, G, B); Dot(b.M.X[m], b.M.Z[m], r - 1, R, G, B); }
        }
        Directory.CreateDirectory(Path.Combine(Paths.Data, "local", "form")); string f = Path.Combine(Paths.Data, "local", "form", "pic.png"); Png(f, px, w * cols, h * rows); Console.WriteLine(f); return 0;
    }
    static void Png(string file, byte[] rgb, int w, int h)
    {
        var raw = new byte[(w * 3 + 1) * h]; for (int y = 0; y < h; y++) Array.Copy(rgb, y * w * 3, raw, y * (w * 3 + 1) + 1, w * 3); using var z = new MemoryStream(); using (var d = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Fastest, true)) d.Write(raw); using var o = File.Create(file); o.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        void C(string t, byte[] v) { var q = new byte[v.Length + 4]; System.Text.Encoding.ASCII.GetBytes(t, 0, 4, q, 0); v.CopyTo(q, 4); uint c = 0xffffffff; foreach (byte x in q) { c ^= x; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? c >> 1 ^ 0xedb88320 : c >> 1; } c ^= 0xffffffff; o.Write(I(v.Length)); o.Write(q); o.Write(I((int)c)); } static byte[] I(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]; C("IHDR", [.. I(w), .. I(h), 8, 2, 0, 0, 0]); C("IDAT", z.ToArray()); C("IEND", []);
    }
    // formtest slots 兵种 队形 秒数：谁没站到位
    static int Slots(string[] a) { var b = Two(a[1], "fr_line", 900, z: 0); var u = b.Units[0]; Run(b, 3); b.Cmd(u, Turn(Enum.Parse<Form>(a[2]))); float t = b.T; foreach (float s in new[] { 5f, 15, 30, 45, 60 }) { Run(b, s - (b.T - t)); var br = (FormBrain)u.Brain; var e = br.SlotErr(); Console.WriteLine($"{s} 秒：{N(e.mean)}/{N(e.max)}"); foreach (var q in Enumerable.Range(0, u.N0).Select(br.Peek).Where(q => q.Contains("差")).OrderByDescending(q => { var p = q.Split("差右")[1].Split(" 动")[0].Split(" 前"); return MathF.Abs(N(p[0])) + MathF.Abs(N(p[1])); }).Take(8)) Console.WriteLine("   " + q); } return 0; }
    static Order Turn(Form f, float dir = float.NaN) { var o = Order.Of(Ord.Form); o.Form = f; if (!float.IsNaN(dir)) { o.Dir = dir; o.HasDir = true; } return o; }

    // 队形：变阵多久站好、走了多少冤枉路、站好以后离阵位多远、倒下一批人以后补不补得上
    static void Shape()
    {
        Console.WriteLine("  兵种 队形→队形：站好用时，人均走的路 / 直线距离，站好后离阵位 平均/最大（米），最近邻间距，正面×纵深");
        foreach (var (k, fs) in new (string, Form[])[] { ("fr_line", [Form.Column, Form.Square, Form.Line]), ("ru_jag", [Form.Skirm, Form.Line, Form.Column]), ("mk_pha", [Form.Column, Form.Line]), ("sw_pike", [Form.Square, Form.Line]), ("gk_spa", [Form.Column, Form.Line]), ("fr_cuir", [Form.Column, Form.Line]) })
        {
            var b = Two(k, "fr_line", 900, z: 0); var u = b.Units[0]; var M = b.M; Run(b, 3); foreach (var f in fs)
            {
                var from = u.Form; var x0 = M.X.AsSpan(u.O, u.N0).ToArray(); var z0 = M.Z.AsSpan(u.O, u.N0).ToArray(); var len = new float[u.N0]; var lx = (float[])x0.Clone(); var lz = (float[])z0.Clone(); bool ok = b.Cmd(u, Turn(f)); float t0 = b.T, done = -1; var br = (FormBrain)u.Brain; Run(b, 45, () => { for (int i = 0; i < u.N0; i++) { len[i] += M0.Hyp(M.X[u.O + i] - lx[i], M.Z[u.O + i] - lz[i]); lx[i] = M.X[u.O + i]; lz[i] = M.Z[u.O + i]; } if (done < 0 && b.T > t0 + 1 && br.SlotErr().mean < (u.Horse ? .8f : .6f)) done = b.T - t0; });
                float walk = len.Average(), str = Enumerable.Range(0, u.N0).Average(i => M0.Hyp(lx[i] - x0[i], lz[i] - z0[i])); var e = br.SlotErr(); Ok(ok && u.Form == f && done > 0 && done < 40 && e.mean < (u.Horse ? .8f : .6f), $"{u.K.Label,-7} {from}→{f}：{N(done, "0")} 秒，走 {N(walk, "0.0")}/{N(str, "0.0")}，差 {N(e.mean)}/{N(e.max)}，间距 {N(Near(b, u))}，{N(u.Hw * 2, "0")}×{N(u.Hd * 2, "0")}");
            }
            // 正面打倒两成，看补不补得上
            var r = new Rand(5, 0, 1, Use.Setup); int k0 = u.N0 / 5; for (int c = 0, i = 0; c < k0; i = (i + 7) % u.N0) { if (M.Alive[u.O + i] == 1) { b.Hurt(u.O + i, Outcome.Dead, Cause.Bullet, -1, 1, 1, u.X, u.Z + 100); c++; } else i++; } u.Morale = 100; Run(b, 25); int gap = 0; var q = ((FormBrain)u.Brain).SlotErr(); Ok(q.mean < .8f && u.State == UState.Ok, $"{u.K.Label,-7} 倒下 {k0} 人，25 秒后离阵位 {N(q.mean)}/{N(q.max)}，间距 {N(Near(b, u))}，{u.Files} 列 {u.Ranks} 排，{N(u.Hw * 2, "0")}×{N(u.Hd * 2, "0")}{(gap > 0 ? " 空 " + gap : "")}");
        }
        // 将领、转身、拉正面
        { var b = Two("fr_line", "ru_line", 900); var u = b.Units[0]; Run(b, 2); u.Will = false; var o = Turn(Form.Line, C.PI / 2); b.Cmd(u, o); float t0 = b.T, done = -1; Run(b, 40, () => { if (done < 0 && b.T > t0 + 1 && MathF.Abs(M0.Wrap(u.Dir - C.PI / 2)) < .05f && ((FormBrain)u.Brain).SlotErr().mean < .6f) done = b.T - t0; }); Ok(done > 0 && done < 35, $"横队原地转 90 度：{N(done, "0")} 秒"); var m = Order.Move(u.X, u.Z + 30, false); m.Files = 60; b.Cmd(u, m); Run(b, 60); Ok(MathF.Abs(u.Files - 60) < 2, $"拉宽正面到 60 列：现在 {u.Files} 列，宽 {N(u.Hw * 2, "0")} 米"); }
    }

    // 走路：平地上各种速度，几张复杂地图上来回走
    static string[] _track; static void Marches()
    {
        foreach (var (k, f, run) in new[] { ("fr_line", Form.Line, false), ("fr_line", Form.Column, false), ("fr_line", Form.Column, true), ("ru_jag", Form.Skirm, false), ("mk_pha", Form.Line, false), ("fr_cuir", Form.Line, false), ("fr_cuir", Form.Line, true) })
        {
            var b = Two(k, "fr_line", 1000, x: -100, fa: f); var u = b.Units[0]; u.Will = false; float x = u.X, z = u.Z; Run(b, 1); b.Cmd(u, Order.Move(x, z + 200, run)); float t0 = b.T, sum = 0, mx = 0; int n = 0; while (u.Order.T == Ord.Move && b.T < 400) { Run(b, .5f); if (b.T > t0 + 15) { float e = u.Dis; sum += e; n++; mx = MathF.Max(mx, e); } } float t = b.T - t0; var c = Mean(b, u); Ok(t < 260 && M0.Hyp(c.x - u.X, c.z - u.Z) < 6 && M0.Hyp(u.X - x, u.Z - z - 200) < 1, $"{u.K.Label} {f} {(run ? "跑" : "走")} 200 米：{t:0} 秒（{N(200 / t)} 米/秒），路上离阵位平均 {N(sum / Math.Max(1, n))}，最多 {N(mx)}，累 {N(u.Fat)}");
        }
        int trips = 0, arrive = 0, lost = 0, men = 0, wet = 0, bad = 0, stuck = 0; float worst = 0; var sw = Stopwatch.StartNew(); var names = new[] { "m000", "m010", "m024", "m041", "m059", "m068", "m084", "m088", "m099", "m116", "m119", "m130" }.Where(f => Skirmish.Maps.Any(m => m.File == f)).ToArray(); object lk = new(); var log = new List<string>();
        System.Threading.Tasks.Parallel.ForEach(names, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, f =>
        {
            var s = new BattleSetup { MapFile = Skirmish.Map(f).Path, Seed = 3, TimeLimit = 3600 }; var F = new FactionSetup { Nation = "fr", Era = "nap", HomeZ = -680, HomeDir = 0 }; string[] ks = ["fr_line", "fr_cuir", "ru_jag", "mk_pha", "gk_spa", "ru_cos"]; for (int i = 0; i < ks.Length; i++) F.Units.Add(new UnitSetup { Kind = ks[i], X = -350 + 140 * i, Z = -420 + 30 * (i % 3), Dir = 0, Form = ks[i] == "ru_jag" ? Form.Skirm : Form.Line }); s.Factions.Add(F); var b = new Battle(s) { Serial = true }; foreach (var q in b.Fac) q.Cmd = null; var L = b.L;
            foreach (var u in b.Units) u.Will = false; foreach (var u in b.Units) { float gx = -u.X * .8f, gz = 380; b.Nav.Snap(u.Horse ? NavC.Horse : NavC.Foot, ref gx, ref gz); if (!b.Nav.Reach(u.Horse ? NavC.Horse : NavC.Foot, u.X, u.Z, gx, gz)) continue; u.Tag = 1; b.Cmd(u, Order.Move(gx, gz, false)); } int w = 0; if (_track != null && _track[1] == f) { var u = b.Units[int.Parse(_track[2])]; for (int i = 0; i < 40; i++) { Run(b, 20); int far = 0; for (int m = u.O; m < u.O + u.N0; m++) if (M0.Hyp(b.M.X[m] - u.X, b.M.Z[m] - u.Z) > u.Hw + u.Hd + 25) far++; Console.WriteLine($"{b.T:0} ({u.X:0},{u.Z:0}) 朝 {u.Dir:0.0} {u.Form} {u.Files} 速 {u.Speed:0.0} 乱 {u.Dis:0.0} 掉队 {far} {u.Order.T} {((FormBrain)u.Brain).Road()}"); if (_track.Length > 3 && MathF.Abs(b.T - N(_track[3])) < 5) { foreach (var q in Enumerable.Range(0, u.N0).Select(((FormBrain)u.Brain).Peek)) Console.WriteLine("7   " + q); int g = Enumerable.Range(u.O, u.N0).OrderByDescending(m => M0.Hyp(b.M.X[m] - u.X, b.M.Z[m] - u.Z)).First(); float X = b.M.X[g], Z = b.M.Z[g]; Console.WriteLine($"8 最远的在 ({X:0.0},{Z:0.0})，水 {L.Wet(X, Z)}，站得住 {b.Nav.Stand(X, Z, .5f)}"); foreach (var x in L.Boxes.Where(q => M0.Hyp(q.X - X, q.Z - Z) < q.R + 6)) Console.WriteLine($"8 盒 ({x.X:0.0},{x.Z:0.0}) 半宽 {x.W:0.0}×{x.D:0.0} 底 {x.Lo:0.0} 挡 {x.Bar} 没了 {x.Gone}"); foreach (var x in L.D.Forts) if (X > x.X0 - 8 && X < x.X1 + 8 && Z > x.Z0 - 8 && Z < x.Z1 + 8) Console.WriteLine($"8 院子 {x.X0:0},{x.Z0:0} – {x.X1:0},{x.Z1:0}"); } } return; } Run(b, 800, () => { if (b.Tick % 40 == 0) for (int m = 0; m < b.M.N; m++) if (b.M.Alive[m] == 1 && L.Wet(b.M.X[m], b.M.Z[m])) w++; });
            lock (lk) { bad += b.Bodies.Bad; wet += w; foreach (var u in b.Units) { if (u.Tag != 1) continue; trips++; bool ok = u.Order.T == Ord.Hold; if (ok) arrive++; int far = 0; for (int m = u.O; m < u.O + u.N0; m++) if (b.M.Alive[m] == 1) { men++; if (M0.Hyp(b.M.X[m] - u.X, b.M.Z[m] - u.Z) > u.Hw + u.Hd + 25) far++; } lost += far; var e = ((FormBrain)u.Brain).SlotErr(); worst = MathF.Max(worst, e.mean); if (!ok || far > 3) { stuck++; log.Add($"    {f} {u.K.Label}：{(ok ? "到了" : $"还差 {M0.Hyp(u.Order.X - u.X, u.Order.Z - u.Z):0} 米")}，掉队 {far}，中心在 ({u.X:0},{u.Z:0})，{u.Form}"); } } }
        });
        foreach (var s in log.OrderBy(s => s).Take(14)) Console.WriteLine(s); Ok(arrive >= trips * .97f, $"{names.Length} 张图，{trips} 趟 800 米上下的行军，800 秒内到了 {arrive}"); Ok(lost < men * .01f, $"到了以后掉队 {lost}/{men} 人"); Ok(wet <= men * .02f, $"走进深水 {wet} 人次（每 2 秒数一次）"); Ok(bad == 0, $"坐标出错 {bad} 次，用时 {sw.Elapsed.TotalSeconds:0} 秒");
    }

    // 两队中心连线没有被挡住，但大刀队五列中最左一列正好在枪手的瞄准线上。偏 2 米时肩膀离线只有两拳，打中自己人的机会（8%）比打中靶子（4.5%）还大，也不放；偏 2.6 米让开一个身位就放。
    static void FirePastFriends()
    {
        foreach (var (offset, z, blocked) in new[] { (1.56f, 0f, true), (2f, 0f, true), (2.6f, 0f, false), (1.56f, 50f, false) })
        {
            var b = VehTest.Mk("新奥尔良", 7,
                new VehTest.Who("qg_inf", 0, -100, -40, 0, 1, Form.Line),
                new VehTest.Who("qg_dao", 0, -100 + offset, z, 0, 20, Form.Line),
                new VehTest.Who("jp_inf", 1, -100, 20, C.PI, 1, Form.Line));
            var u = b.Units[0]; var f = b.Units[1]; var M = b.M; int m = u.O;
            f.Will = b.Units[2].Will = u.Volley = false;
            while (b.T < 5 && M.St[m] != Do.Aim) b.Step();
            bool aimed = u.CanFire && u.Tgt == b.Units[2] && M.St[m] == Do.Aim;
            float ammo = u.Ammo; M.Tm[m] = 0; u.Brain.Act();
            if (!blocked)
            {
                Ok(aimed && u.Out.Shots.Count == 1, z > 20 ? "友军在目标后方，正常开火" : "射线从友军侧边经过，正常开火");
                continue;
            }
            Ok(aimed && u.Out.Shots.Count == 0 && M.St[m] == Do.Aim && M.Tm[m] > 0 && M.Load[m] == 1 && u.Ammo == ammo,
                "40 米外被友军侧翼挡住，保持瞄准，不消耗弹药");
            for (int i = f.O; i < f.O + f.N0; i++) M.SetPose(i, Pose.Prone, b.T);
            M.Tm[m] = 0; u.Brain.Act();
            Ok(u.Out.Shots.Count == 1 && M.Load[m] == 0 && u.Ammo < ammo, "友军卧倒后能从头顶射过");
        }
    }

    // 射击：每发放倒几个和网页版公式比；一次齐射；身后的人不打自己人
    static void Fire()
    {
        FirePastFriends();
        Shots("fr_line", ["ru_line"], [30, 60, 90, 120]); Shots("br_rifle", ["fr_line"], [60, 120, 170]); Shots("pe_arc", ["fr_line", "gk_hop", "ro_has"], [30, 60, 100]); Shots("en_long", ["fr_line", "gk_hop"], [40, 80, 130]); Shots("cr_xbow", ["ay_spear", "ay_bow"], [40, 80]); Shots("ro_vel", ["ay_bow", "ro_has"], [20, 35]);
        foreach (var (a, v) in new[] { ("fr_line", true), ("en_long", false), ("ro_vel", false), ("cr_turc", false) }) { var b = Two(a, "ay_bow", Math.Min(60, GameDb.Get.Kind[a].Range * .6f)); var U = b.Units; U[0].Volley = v; U[1].Will = false; int own = 0, foe = 0, sh = 0, vol = 0; float first = -1, last = -1; Run(b, 60, () => { U[1].Morale = 90; foreach (var e in b.Events) { if (e.T == EvT.Fall) { if (e.Fac == 0) own++; else foe++; } if (e.T == EvT.Volley) vol++; if (e.T is EvT.Shot or EvT.Arrow or EvT.Throw && e.A == 0) { sh++; if (first < 0) first = b.T; last = b.T; } } }); Ok(own == 0 && foe > 0, $"{U[0].K.Label}{(v ? " 齐射" : "")}：60 秒 {sh} 发{(v ? $"、{vol} 次齐射" : "")}，放倒对面 {foe}，误伤自己人 {own}"); }
        { var b = Two("fr_line", "ru_line", 60); var U = b.Units; U[0].Will = false; U[1].Will = false; int sh = 0; Run(b, 20, () => sh += b.Events.Count(e => e.T == EvT.Shot)); Ok(sh == 0, $"都下令不许开火：20 秒 {sh} 枪"); }
        { var b = Two("ri_mar", "ga_sw", 60); var U = b.Units; b.Cmd(U[0], Order.Attack(1, true, true)); int th = 0; float at = 0; Run(b, 40, () => { foreach (var e in b.Events) if (e.T == EvT.Throw && e.A == 0) { th++; if (at == 0) at = M0.Hyp(U[0].X - U[1].X, U[0].Z - U[1].Z); } }); Ok(th > 30, $"军团兵冲锋前掷重标枪：{th} 支，掷的时候相距 {at:0} 米"); }
    }

    sealed class Tally { public float LA, LB, BA, BB, T; public int N; }
    static Tally Rush(string a, string b, Form fb = Form.Line, int seeds = 8, Action<Battle> init = null, float d = 120)
    {
        var r = new Tally(); System.Threading.Tasks.Parallel.For(0, seeds, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, s =>
        {
            var q = Two(a, b, d, seed: (uint)(s * 977 + 3), fb: fb); var U = q.Units; init?.Invoke(q); var go = Order.Attack(1, true, true); Run(q, .1f); q.Cmd(U[0], go); float brk = -1; while (q.T < 90) { q.Step(); q.Events.Clear(); if (q.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) q.Cmd(U[0], go); if (brk < 0 && (U[0].State != UState.Ok || U[1].State != UState.Ok)) brk = q.T; if (brk > 0 && q.T > brk + 8 || U[0].N < 1 || U[1].N < 1) break; }
            lock (r) { r.N++; r.LA += U[0].Loss; r.LB += U[1].Loss; if (U[0].State != UState.Ok) r.BA++; if (U[1].State != UState.Ok) r.BB++; r.T += brk > 0 ? brk : 90; }
        }); r.LA /= r.N; r.LB /= r.N; r.BA /= r.N; r.BB /= r.N; r.T /= r.N; return r;
    }
    static string S(Tally r) => $"损失 {P(r.LA)}/{P(r.LB)}%，溃 {P(r.BA)}/{P(r.BB)}%，{r.T:0} 秒见分晓";
    static void Charge()
    {
        foreach (var (a, b) in new[] { ("fr_line", "ru_line"), ("ru_line", "fr_line"), ("gk_hop", "pe_spa"), ("ri_mar", "ga_sw"), ("mk_pha", "ri_mar"), ("ri_mar", "mk_pha"), ("sw_pike", "sw_musk"), ("sw_musk", "sw_pike"), ("jn_sam", "jn_yari") }) if (GameDb.Get.Kind.ContainsKey(a) && GameDb.Get.Kind.ContainsKey(b)) { var r = Rush(a, b); Ok(r.LA + r.LB > .2f, $"{GameDb.Get.Kind[a].Label} → {GameDb.Get.Kind[b].Label}：{S(r)}"); }
        // 从侧面、背后冲更厉害
        var f0 = Rush("fr_line", "ru_line", init: q => { q.Units[1].Will = false; q.Units[1].Volley = false; }); var f2 = Rush("fr_line", "ru_line", init: q => { var u = q.Units[1]; u.Will = false; u.Dir = u.Want = 0; u.Brain.Deploy(); u.Dir = u.Want = 0; }); Ok(f2.LA < f0.LA && f2.BB >= f0.BB, $"不还枪的横队，正面冲：{S(f0)}；从背后冲：{S(f2)}");
    }
    static void Horse()
    {
        var L = Rush("fr_cuir", "ru_line"); var Co = Rush("fr_cuir", "ru_line", Form.Column); var Sq = Rush("fr_cuir", "ru_line", Form.Square, init: q => { for (int i = 0; i < 160; i++) { q.Step(); q.Events.Clear(); } }); var Sk = Rush("fr_cuir", "ru_jag", Form.Skirm); var Fl = Rush("fr_cuir", "ru_line", init: q => { var u = q.Units[1]; u.Will = false; u.Dir = u.Want = 0; u.Brain.Deploy(); u.Dir = u.Want = 0; }); var Pk = Rush("fr_cuir", "sw_pike"); var Sp = Rush("gk_cav", "gk_hop");
        Console.WriteLine($"  胸甲骑兵 → 横队：{S(L)}\n  → 纵队：{S(Co)}\n  → 方阵：{S(Sq)}\n  → 散兵：{S(Sk)}\n  → 横队背后：{S(Fl)}\n  → 长枪阵：{S(Pk)}\n  希腊骑兵 → 盾墙：{S(Sp)}"); Ok(Sq.LB < .25f && Sq.BB < .2f && Sq.LB < L.LB * .5f, "方阵挡得住骑兵"); Ok(L.BB > .6f, "正面冲横队多半冲得垮"); Ok(Sk.BB > .9f && Sk.LA < L.LA + .05f, "散兵挡不住骑兵"); Ok(Fl.LA < L.LA && Fl.BB > .9f, "从背后冲横队代价更小"); Ok(Pk.LB < .15f && Pk.BB < .1f, "长枪阵正面冲不动"); Ok(Sp.BB < .3f, "盾墙正面难冲动");
        var c = Rush("fr_cuir", "ru_cuir", init: q => q.Cmd(q.Units[1], Order.Attack(0, true, true))); Console.WriteLine($"  骑兵对冲：{S(c)}"); Ok(c.LA > .1f && c.LB > .1f, "对冲两边都有伤亡");
    }

    // 溃退：打垮以后往自家跑，没人追就重新集结；两家在左右两边时往左右跑
    static void Rout()
    {
        foreach (var (k, hx, hz) in new[] { ("fr_line", 0f, -680f), ("fr_line", 680f, 0f), ("fr_cuir", -680f, 0f) })
        {
            var s = new BattleSetup { MapFile = Skirmish.Map("新奥尔良").Path, Seed = 9, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var F = new FactionSetup { Nation = "fr", Era = "nap", HomeX = i == 0 ? hx : -hx, HomeZ = i == 0 ? hz : -hz, HomeDir = i == 0 ? MathF.Atan2(-hx, -hz) : MathF.Atan2(hx, hz) }; F.Units.Add(new UnitSetup { Kind = i == 0 ? k : "ru_line", X = -100, Z = i == 0 ? -40 : 40, Dir = i == 0 ? 0 : C.PI }); s.Factions.Add(F); }
            var b = new Battle(s) { Serial = true }; foreach (var q in b.Fac) q.Cmd = null; var u = b.Units[0]; Run(b, 2); u.Morale = 5; Run(b, .1f); Ok(u.State == UState.Rout, $"{u.K.Label} 士气 5：溃退"); float x0 = u.X, z0 = u.Z, d0 = M0.Hyp(hx - x0, hz - z0); Run(b, 30); float d1 = M0.Hyp(hx - u.X, hz - u.Z); Ok(d1 < d0 - 45, $"30 秒往自家边跑近了 {d0 - d1:0} 米（家在 {hx:0},{hz:0}）"); float t0 = b.T, t1 = -1; while (b.T < t0 + 170 && u.State == UState.Rout) Run(b, 1); if (u.State == UState.Ok) t1 = b.T; Ok(t1 > 0, $"重新集结：{(t1 > 0 ? $"{t1 - 2:0} 秒后，{u.Form}，士气 {u.Morale:0}，朝向差 {MathF.Abs(M0.Wrap(u.Dir - b.Fac[0].HomeDir)):0.0}" : "没有，" + u.State + " " + u.N)}"); Run(b, 25); if (t1 > 0) { var e = ((FormBrain)u.Brain).SlotErr(); Ok(e.mean < 1.2f, $"集结 25 秒后离阵位 {N(e.mean)}/{N(e.max)}"); }
        }
        { var b = Two("fr_line", "ru_line", 200); var u = b.Units[0]; Run(b, 1); u.Rallied = 2; u.Morale = 3; Run(b, 260); Ok(u.State == UState.Gone, $"集结过两次的不再收拢：{u.State}，离场 {((FormBrain)u.Brain).Fled} 人"); }
        { var b = Two("fr_line", "ru_line", 300); var u = b.Units[0]; Run(b, 1); float m0 = u.Morale; for (int i = 0; i < 12; i++) b.Hurt(u.O + i, Outcome.Dead, Cause.Bullet, -1, 1, 1, u.X, u.Z + 100); float f = m0 - u.Morale; var c = Two("fr_line", "ru_line", 300); var v = c.Units[0]; Run(c, 1); for (int i = 0; i < 12; i++) c.Hurt(v.O + i, Outcome.Dead, Cause.Bullet, -1, 1, 1, v.X, v.Z - 100); float r = m0 - v.Morale; Ok(r > f * 1.6f, $"倒下 12 人：正面挨打掉 {f:0.0}，背后挨打掉 {r:0.0}"); }
        { var db = GameDb.Get; var g = db.Kind.Values.First(k => k.Cls == Cls.Gen && !k.Modern && k.Id.StartsWith("fr_")); var s = new BattleSetup { MapFile = Skirmish.Map("新奥尔良").Path, Seed = 9, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var F = new FactionSetup { Nation = "fr", Era = "nap", HomeZ = i == 0 ? -680 : 680, HomeDir = i == 0 ? 0 : C.PI }; F.Units.Add(new UnitSetup { Kind = "fr_line", X = -100, Z = i == 0 ? -150 : 150, Dir = i == 0 ? 0 : C.PI }); F.Units.Add(new UnitSetup { Kind = g.Id, X = -100, Z = i == 0 ? -190 : 190, Dir = i == 0 ? 0 : C.PI }); s.Factions.Add(F); } var b = new Battle(s) { Serial = true }; foreach (var q in b.Fac) q.Cmd = null; Run(b, 3); bool near = b.Units[0].GenNear; float m = b.Units[0].Morale; var G = b.Units[1]; b.Hurt(G.O, Outcome.Dead, Cause.Bullet, -1, 2, 1, 0, 0); Ok(near && G.GenDead && m - b.Units[0].Morale is > 12 and < 16, $"将领在旁边 {near}；阵亡后步兵士气 {m:0} → {b.Units[0].Morale:0}"); }
    }

    // 被机枪、炮弹压住：直接按近代武器的力度喂压制，看队伍怎么反应
    static void Press()
    {
        foreach (var (k, rate, heavy) in new[] { ("fr_line", 12, 0), ("ru_jag", 12, 0), ("ri_mar", 12, 0), ("mk_pha", 12, 0), ("fr_cuir", 12, 0), ("fr_line", 0, 1) })
        {
            var db = GameDb.Get; var mg = db.Kind.Values.First(q => q.Modern && q.Cls == Cls.Inf); var b = Two(k, mg.Id, 400); var u = b.Units[0]; Run(b, 1); float m0 = u.Morale; var s = ""; float low = -1, loose = -1, brk = -1; for (int i = 0; i < 60 * 20 && brk < 0; i++) { b.Step(); b.Events.Clear(); if (rate > 0 && i % 20 < rate) u.Brain.OnPress(1.3f * 3, false, u.X, u.Z + 300, 1); if (heavy > 0 && i % 60 == 0) u.Brain.OnPress(35, true, u.X + 12, u.Z, 1); if (rate > 0 && i % 20 == 0 && u.N > 1) { for (int m = u.O; m < u.O + u.N0; m++) if (b.M.Alive[m] == 1) { b.Hurt(m, Outcome.Disabled, Cause.Bullet, -1, 1, 1, u.X, u.Z + 300); break; } } if (low < 0 && u.Low) low = b.T; if (loose < 0 && u.Form == Form.Skirm) loose = b.T; if (u.State != UState.Ok) brk = b.T; if (i % 200 == 0) s += $" {u.Sup:0}/{u.Morale:0}"; }
            Ok(u.Morale < m0 - 15 && (heavy > 0 || low > 0 || loose > 0 || brk > 0), $"{u.K.Label} 挨{(rate > 0 ? "机枪扫，每秒倒一个" : "炮，三秒一发近弹")}：趴下 {N(low, "0")} 秒，散开 {N(loose, "0")} 秒，溃 {N(brk, "0")} 秒，{u.Form}；压制/士气每 10 秒：{s}");
        }
        { var b = Two("fr_line", "ru_line", 60); int low = 0; Run(b, 60, () => { if (b.Units.Any(u => u.Low)) low++; }); Ok(low == 0, $"普通排枪对射 60 秒：趴下 {low} 刻，压制 {b.Units[0].Sup:0}/{b.Units[1].Sup:0}"); }
    }

    // 守院子、守房子、往里冲
    static void House()
    {
        var mp = Skirmish.Maps.Select(m => (m, d: LandData.Load(m.Path))).First(q => q.d.Forts.Length > 0 && q.d.Houses.Any(h => h.Rooms != null && !h.Ruined && h.W * h.D > 90 && MathF.Abs(h.X) < 400 && MathF.Abs(h.Z) < 400)); var fo = mp.d.Forts[0];
        {
            var b = Field(mp.m, ("fr_line", 90, fo.X, fo.Z0 - 120, 0), ("ru_line", 150, fo.X, fo.Z1 + 420, C.PI)); var u = b.Units[0]; var o = Order.Of(Ord.Garrison); o.Fort = 0; bool ok = b.Cmd(u, o); float t = 0; while (b.T < 260 && u.Form != Form.Garrison) { Run(b, 1); t = b.T; } Run(b, 50); int inn = 0; for (int m = u.O; m < u.O + u.N0; m++) if (Rooms.InYard(fo, b.M.X[m], b.M.Z[m])) inn++; Ok(ok && u.Form == Form.Garrison && inn > u.N * .9f, $"{mp.m.Text} 进驻{fo.Name}：{t:0} 秒，院里 {inn}/{u.N} 人");
            var e = b.Units[1]; b.Cmd(e, Order.Attack(0, true, true)); int hold = 0; float t0 = b.T; while (b.T < t0 + 240 && u.State == UState.Ok && e.State == UState.Ok) { Run(b, 1); if (e.State == UState.Ok && e.Order.T == Ord.Hold) { b.Cmd(e, Order.Attack(0, true, true)); hold++; } } int ei = 0; for (int m = e.O; m < e.O + e.N0; m++) if (b.M.Alive[m] == 1 && Rooms.InYard(fo, b.M.X[m], b.M.Z[m])) ei++; Ok(e.Loss + u.Loss > .1f, $"150 人强攻：{b.T - t0:0} 秒，守方损失 {P(u.Loss)}% {u.State}，攻方损失 {P(e.Loss)}% {e.State}，攻进院子 {ei} 人");
            if (u.State == UState.Ok) { b.Cmd(u, Order.Move(fo.X, fo.Z0 - 150, false)); e.Morale = 0; Run(b, 150); Ok(u.Form != Form.Garrison && M0.Hyp(Mean(b, u).x - fo.X, Mean(b, u).z - fo.Z0 + 150) < 25, $"撤出来：{u.Form}，离目的地 {M0.Hyp(Mean(b, u).x - fo.X, Mean(b, u).z - fo.Z0 + 150):0} 米"); }
        }
        {
            var h = mp.d.Houses.Where(q => q.Rooms != null && !q.Ruined && MathF.Abs(q.X) < 400 && MathF.Abs(q.Z) < 400).OrderByDescending(q => q.W * q.D).First(); var b = Field(mp.m, ("fr_line", 40, h.X, h.Z - 70, 0), ("ru_line", 70, h.X, h.Z + 330, C.PI)); var u = b.Units[0]; var o = Order.Of(Ord.Garrison); o.House = h.I; bool ok = b.Cmd(u, o); int In() { int c = 0; for (int m = u.O; m < u.O + u.N0; m++) if (b.M.Alive[m] == 1 && b.M.In[m] == h.I) c++; return c; } float t = 0; while (b.T < 200 && In() < u.N * .9f) { Run(b, 1); t = b.T; } Run(b, 10); Ok(ok && In() >= u.N * .9f, $"进驻房子（{h.W:0}×{h.D:0} 米）：{t:0} 秒，屋里 {In()}/{u.N} 人，坐标出错 {b.Bodies.Bad}");
            var e = b.Units[1]; b.Cmd(e, Order.Attack(0, true, true)); int sh = 0, most = 0; float t0 = b.T; while (b.T < t0 + 240 && u.State == UState.Ok && e.State == UState.Ok) { Run(b, 1, () => sh += b.Events.Count(q => q.T == EvT.Shot && q.A == 0)); if (e.State == UState.Ok && e.Order.T == Ord.Hold) b.Cmd(e, Order.Attack(0, true, true)); int c = 0; for (int m = e.O; m < e.O + e.N0; m++) if (b.M.Alive[m] == 1 && b.M.In[m] == h.I) c++; most = Math.Max(most, c); } Ok(sh > 0 && u.Loss + e.Loss > .1f, $"70 人强攻：{b.T - t0:0} 秒，屋里往外打 {sh} 枪，守方损失 {P(u.Loss)}% {u.State}，攻方损失 {P(e.Loss)}% {e.State}，最多同时 {most} 人冲进屋");
            if (u.State == UState.Ok && u.N > 0) { e.Morale = 0; b.Cmd(u, Order.Move(h.X, h.Z - 90, false)); Run(b, 90); Ok(In() == 0, $"撤出来：屋里还剩 {In()} 人，{u.Form}"); }
        }
    }
    // 碰上别的年代的东西：近代步兵、机枪、坦克、大炮、大象、战车、飞机。这里它们不还手，只看我方找不找得着、打不打得动、会不会出错
    static void Mix()
    {
        var db = GameDb.Get; Kind F(Func<Kind, bool> f) => db.Kind.Values.OrderBy(k => k.Id, StringComparer.Ordinal).First(f); var tg = new[] { F(k => k.Modern && k.Cls == Cls.Inf && k.Men > 6), F(k => k.Modern && k.Cls == Cls.Art), F(k => k.Cls == Cls.Veh), F(k => !k.Modern && k.Cls == Cls.Art), F(k => k.Big == BigK.Elephant), F(k => k.Big == BigK.Chariot), F(k => k.Cls == Cls.Air) };
        foreach (var me in new[] { "fr_line", "fr_cuir", "mk_pha", "ri_mar", "en_long", "cr_turc" }) { var s = ""; int bad = 0; foreach (var e in tg) foreach (bool ch in new[] { true, false }) { var b = Two(me, e.Id, 100); var U = b.Units; int bl = 0; if (e.Cls == Cls.Veh) { var v = U[1]; v.Veh ??= new VehRec { Key = e.Id, X = v.X, Z = v.Z, Px = v.X, Pz = v.Z, Dir = v.Dir, Pdir = v.Dir, Hw = 1.4f, Hl = 2.6f, Hh = 2.2f }; } bool ok = b.Cmd(U[0], Order.Attack(1, ch, ch)); float near = 999, m0 = U[0].Morale; int sh = 0; Run(b, 60, () => { near = MathF.Min(near, M0.Hyp(U[0].X - U[1].X, U[0].Z - U[1].Z)); foreach (var q in U[0].Out.Blows) if (q.FoeUnit == 1) bl++; foreach (var v in b.Events) if (v.A == 0 && v.T is EvT.Shot or EvT.Arrow or EvT.Throw) sh++; if (ok && b.Tick % 20 == 0 && U[0].Order.T == Ord.Hold) b.Cmd(U[0], Order.Attack(1, ch, ch)); }); bad += b.Bodies.Bad; if (ch) s += $"\n     {e.Label}({e.Cls}{(e.Big != BigK.No ? " " + e.Big : "")})："; s += $" {(ok ? ch ? "冲" : "打" : "不接")} 近到 {near:0} 米 {sh} 发 损失 {P(U[1].Loss)}%{(U[1].Veh != null ? $" 砍车 {bl} 下，士气 {m0:0}→{U[0].Morale:0} {U[0].State}" : "")}"; } Ok(bad == 0, $"{db.Kind[me].Label}{s}"); }
    }
    static Battle Field(MapInfo map, params (string k, int n, float x, float z, float dir)[] us) { var s = new BattleSetup { MapFile = map.Path, Seed = 5, TimeLimit = 3600 }; for (int i = 0; i < us.Length; i++) { var F = new FactionSetup { Nation = "fr", Era = "nap", HomeZ = i == 0 ? -680 : 680, HomeDir = i == 0 ? 0 : C.PI }; F.Units.Add(new UnitSetup { Kind = us[i].k, Men = us[i].n, X = us[i].x, Z = us[i].z, Dir = us[i].dir }); s.Factions.Add(F); } var b = new Battle(s) { Serial = true }; foreach (var q in b.Fac) q.Cmd = null; return b; }

    // ---------- 大场面：一致、速度 ----------
    static Battle Big(string map, int each, bool serial, uint seed = 11)
    {
        var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; string[][] K = [["fr_line", "fr_line", "fr_light", "fr_cuir", "fr_hus", "en_long", "mk_pha"], ["ru_line", "ru_line", "ru_jag", "ru_cuir", "ru_cos", "pe_arc", "ri_mar"]]; for (int i = 0; i < 2; i++) { var F = new FactionSetup { Nation = i == 0 ? "fr" : "ru", Era = "nap", HomeZ = i == 0 ? -680 : 680, HomeDir = i == 0 ? 0 : C.PI }; int men = 0; for (int q = 0; men < each; q++) { var k = GameDb.Get.Kind[K[i][q % 7]]; int n = Math.Min(k.Men, each - men); if (n < 20) break; men += n; F.Units.Add(new UnitSetup { Kind = k.Id, Men = n, X = -480 + q % 14 * 74, Z = (i == 0 ? -1 : 1) * (130 + q / 14 * 45), Dir = i == 0 ? 0 : C.PI, Form = q % 5 == 2 ? Form.Column : k.Skirm > 1 ? Form.Skirm : Form.Line }); } s.Factions.Add(F); }
        var b = new Battle(s) { Serial = serial }; foreach (var q in b.Fac) q.Cmd = null; return b;
    }
    static void Push(Battle b) { if (b.Tick % 200 != 20) return; foreach (var u in b.Units) { if (u.State != UState.Ok || u.Order.T != Ord.Hold || (u.Id + b.Tick / 200) % 3 == 0) continue; Unit t = null; float d = 1e9f; foreach (var e in b.Units) if (b.Foe(u, e) && e.State == UState.Ok) { float q = M0.Hyp(e.X - u.X, e.Z - u.Z); if (q < d) { d = q; t = e; } } if (t != null) b.Cmd(u, Order.Attack(t.Id, u.Id % 3 != 0, u.Id % 2 == 0)); } }
    static ulong Hash(Battle b) { ulong h = 14695981039346656037; void A(int v) { h = (h ^ (uint)v) * 1099511628211; } var M = b.M; for (int i = 0; i < M.N; i++) { A(BitConverter.SingleToInt32Bits(M.X[i])); A(BitConverter.SingleToInt32Bits(M.Z[i])); A(BitConverter.SingleToInt32Bits(M.Dir[i])); A(M.Alive[i] | (int)M.St[i] << 8 | M.Load[i] << 16); } foreach (var u in b.Units) { A(BitConverter.SingleToInt32Bits(u.Morale)); A(BitConverter.SingleToInt32Bits(u.X)); A(u.N); } return h; }
    static void Same()
    {
        foreach (var map in new[] { "新奥尔良", "m059" }) { var a = Big(map, 2200, true); var b = Big(map, 2200, false); int at = -1; for (int i = 0; i < 1600 && at < 0; i++) { Push(a); Push(b); a.Step(); b.Step(); a.Events.Clear(); b.Events.Clear(); if (i % 50 == 49 && Hash(a) != Hash(b)) at = i; } Ok(at < 0, $"{map}：{a.M.N} 人 80 秒，单线程和多线程{(at < 0 ? $"完全一样，倒下 {a.Fac.Sum(f => f.Lost)}" : $"在第 {at} 刻开始不一样")}，坐标出错 {a.Bodies.Bad}"); }
    }
    // 把别人的脑子包一层，量自己这个模块占多少时间
    sealed class Clock(Battle b, Unit u, Brain i, long[] t) : Brain(b, u)
    {
        public override void Deploy() => i.Deploy(); public override bool Cmd(in Order o) => i.Cmd(o); public override void OnLoss(in Loss l) => i.OnLoss(l); public override void OnHurt(int m, Outcome o, Cause c) => i.OnHurt(m, o, c); public override void OnPress(float v, bool h, float x, float z, int w) => i.OnPress(v, h, x, z, w); public override void OnBreakFriend(Unit f) => i.OnBreakFriend(f); public override void OnGeneralDead(Unit g) => i.OnGeneralDead(g);
        public override void Think() { long s = Stopwatch.GetTimestamp(), g = GC.GetAllocatedBytesForCurrentThread(); i.Think(); t[0] += Stopwatch.GetTimestamp() - s; t[5] += GC.GetAllocatedBytesForCurrentThread() - g; } public override void Men() { long s = Stopwatch.GetTimestamp(); Low(ref t[1], s); long g = GC.GetAllocatedBytesForCurrentThread(); i.Men(); System.Threading.Interlocked.Add(ref t[6], GC.GetAllocatedBytesForCurrentThread() - g); s = Stopwatch.GetTimestamp(); High(ref t[2], s); } public override void Act() { long s = Stopwatch.GetTimestamp(); Low(ref t[3], s); long g = GC.GetAllocatedBytesForCurrentThread(); i.Act(); System.Threading.Interlocked.Add(ref t[7], GC.GetAllocatedBytesForCurrentThread() - g); High(ref t[4], Stopwatch.GetTimestamp()); }
        static void Low(ref long a, long v) { long c = System.Threading.Volatile.Read(ref a); while (v < c) { long o = System.Threading.Interlocked.CompareExchange(ref a, v, c); if (o == c) return; c = o; } }
        static void High(ref long a, long v) { long c = System.Threading.Volatile.Read(ref a); while (v > c) { long o = System.Threading.Interlocked.CompareExchange(ref a, v, c); if (o == c) return; c = o; } }
    }
    static void Speed()
    {
        var b = Big("新奥尔良", 5000, false); var t = new long[8]; long alloc = 0; double k = 1000.0 / Stopwatch.Frequency; var tot = new List<(double think, double men, double act, double all)>(); foreach (var u in b.Units) if (u.Brain is FormBrain) u.Brain = new Clock(b, u, u.Brain, t); for (int i = 0; i < 200; i++) { Push(b); b.Step(); b.Events.Clear(); } t[5] = t[6] = t[7] = 0;
        for (int i = 0; i < 1000; i++) { t[0] = 0; t[1] = t[3] = long.MaxValue; t[2] = t[4] = 0; Push(b); long a0 = GC.GetTotalAllocatedBytes(); long s = Stopwatch.GetTimestamp(); b.Step(); tot.Add((t[0] * k, (t[2] - t[1]) * k, (t[4] - t[3]) * k, (Stopwatch.GetTimestamp() - s) * k)); alloc += GC.GetTotalAllocatedBytes() - a0; b.Events.Clear(); }
        double A(Func<(double think, double men, double act, double all), double> f) => tot.Average(f); double P95 = tot.Select(q => q.think + q.men + q.act).OrderBy(v => v).ElementAt(tot.Count * 95 / 100); double me = A(q => q.think + q.men + q.act); Ok(me < 6, $"{b.M.N} 人 {b.Units.Count} 队，{Environment.ProcessorCount} 个线程，10–60 秒：本模块每刻 {me:0.00} 毫秒（想 {A(q => q.think):0.00} 走 {A(q => q.men):0.00} 打 {A(q => q.act):0.00}，95% 的刻低于 {P95:0.0}），整刻 {A(q => q.all):0.0}；分配：本模块每刻 {(t[5] + t[6] + t[7]) / 1000} 字节（想 {t[5] / 1000} 走 {t[6] / 1000} 打 {t[7] / 1000}），全模拟 {alloc / 1000 / 1024} KB；倒下 {b.Fac.Sum(f => f.Lost)}");
    }
}
