using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 自检的后一半：only=白浪,远处,怪局,海图
//   白浪  正往下看，数白的占几成，和实测公式（Monahan）比：五档风都不许差过一倍
//   远处  浪定住，镜头只转三分之一个像素：远处的亮度变化该和“整张图挪了三分之一个像素”一样大。大得多就是在闪
//   怪局  八方混年代、没风、一边一条船、同一国打自己人、隔六十公里、船沉了断了降了翻了：不许出错、不许有坏数、镜头不许飞
//   海图  每张海图都开一次：不出错、水面图没有坏数、镜头不在地里
public sealed partial class SeaWaterViewTest
{
    int _boom; string _first = "";
    void Watch(object o, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) { if (System.Threading.Volatile.Read(ref _boom) > 200) return; var t = e.Exception.StackTrace ?? ""; if (t.Contains("Era.")) { _boom++; if (_first == "") _first = e.Exception.GetType().Name + " " + e.Exception.Message + " " + t.Split('\n')[0].Trim(); } }
    int Booms(out string s) { int n = _boom; s = n > 0 ? "，出错 " + n + " 次：" + _first : ""; _boom = 0; _first = ""; return n; }
    Image Shot() { var im = _m.GetViewport().GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); return im; }

    IEnumerable<int> Caps()
    {
        foreach (var (sea, kt) in ((string, int)[])[("open_0", 8), ("open_0", 17), ("open_0", 26), ("open_2", 34), ("open_2", 45)])
        {
            float w = 0, u = kt * SeaC.Knot; const int M = 3; for (int k = 0; k < M; k++) { var s = Begin(sea, "gb:nap=b100,fr:nap=b100", kt.ToString(), (20 + k * 17).ToString(), "pause", "sky=Dull", "hour=12", "sep=9000", "parts=SeaSky,SeaWater"); s.Rig = null; float x = 900 * k - 700; _m.Cam.Fov = 40; _m.Cam.LookAtFromPosition(new(x, 320, 600), new(x, 0, 601)); yield return 14; using var im = Shot(); w += SeaWaterView.White(im) / M; }
            float want = SeaWater.Caps(u); Ok(w < want * 1.8f + .001f && w > want * .55f - .0005f, $"白浪 风 {kt} 节：白的占 {w * 100:F2}%，实测公式 {want * 100:F2}%");
        }
    }

    IEnumerable<int> Far()
    {
        foreach (var (n, sea, kt, sky, hour, h, pitch, sun) in ((string, string, int, string, string, float, float, bool)[])[("晴天低看", "open_0", 10, "Sun", "10", 30, 3, false), ("迎着太阳", "open_0", 12, "Sun", "17", 40, 4, true), ("平静", "open_3", 2, "Sun", "9", 60, 6, false), ("狂风低看", "open_2", 34, "Dull", "12", 60, 5, false), ("狂风高看", "open_2", 34, "Dull", "12", 2200, 24, false), ("高看迎太阳", "open_0", 12, "Sun", "16", 3000, 28, true)])
        {
            var s = Begin(sea, "gb:nap=b100,fr:nap=b100", kt.ToString(), "30", "pause", "sky=" + sky, "hour=" + hour, "sep=9000", "parts=SeaSky,SeaWater"); s.Rig = null; var c = _m.Cam; c.Fov = 40; yield return 8; float az = sun ? MathF.Atan2(s.Sun.X, s.Sun.Z) : 1.1f, px = 2 * MathF.Tan(Mathf.DegToRad(20)) / 900, pt = Mathf.DegToRad(pitch);
            void Look(float a, float p) { var at = new Vector3(3000, h, -2000); c.LookAtFromPosition(at, at + new Vector3(MathF.Sin(a) * MathF.Cos(p), -MathF.Sin(p), MathF.Cos(a) * MathF.Cos(p)) * 1000); }
            Look(az, pt); yield return 8; using var a0 = Shot(); Look(az + .36f * px, pt + .31f * px); yield return 4; using var b0 = Shot(); int W = a0.GetWidth(), H = a0.GetHeight(); var A = a0.GetData(); var B = b0.GetData(); float L(byte[] d, int x, int y) { int i = (y * W + x) * 3; return d[i] * .3f + d[i + 1] * .6f + d[i + 2] * .1f; }
            float yh = H * .5f - MathF.Tan(pt) / px * H / 900; int y0 = Math.Max(2, (int)yh + 4), y1 = Math.Min(H - 3, y0 + (int)(H * (pitch > 15 ? .5f : .22f))); double df = 0, gr = 0; int wild = 0, cnt = 0; for (int y = y0; y < y1; y++) for (int x = 2; x < W - 2; x++)
                {
                    float v = L(A, x, y), u = L(B, x, y), lo = v, hi = v; for (int j = -1; j < 2; j++) for (int i = -1; i < 2; i++) { float q = L(A, x + i, y + j); lo = MathF.Min(lo, q); hi = MathF.Max(hi, q); } df += MathF.Abs(u - v); gr += .36f * .5f * MathF.Abs(L(A, x + 1, y) - L(A, x - 1, y)) + .31f * .5f * MathF.Abs(L(A, x, y + 1) - L(A, x, y - 1)); if (u > hi + 12 || u < lo - 12) wild++; cnt++;
                }
            double mean = df / cnt, want = gr / cnt; Ok(wild < cnt * .002 && mean < want * 2.2 + .6, $"远处 {n}：挪三分之一个像素，亮度平均变 {mean:F2}（照挪的算该变 {want:F2}），乱闪的点万分之 {wild * 1e4 / cnt:F1}"); if (_m.Args.ContainsKey("out")) a0.SaveJpg(System.IO.Path.Combine(_m.Arg("out", ""), "far_" + n + ".jpg"), .9f);
        }
    }

    IEnumerable<int> Odd()
    {
        AppDomain.CurrentDomain.FirstChanceException += Watch; Booms(out _); string why = ""; bool Fine(SeaStage s) { var p = _m.Cam.GlobalPosition; int w = s.Part<SeaWake>()?.Bad() ?? 0; why = $"，水面图坏数 {w}，镜头 {p}，{(w > 0 ? s.Part<SeaWake>().Where(s) : "")}"; return float.IsFinite(p.X + p.Y + p.Z) && p.Length() < 4e5f && w == 0; }
        foreach (var (n, sea, side, wind, more) in ((string, string, string, string, string[])[])[
            ("八方混年代", "open_0", "fr:nap,gb:nap,xb:w2,xd:w2,jn:dis,mi:dis,gk:gp,za:c8=za_nim", "12", []), ("没有风", "open_3", "gb:nap,fr:nap", "0", []), ("桨船没有风", "gp_0", "gk:gp,pe:gp", "0", []), ("一条对一条", "open_0", "gb:nap=b100,xb:w2=xb_jk", "9", []),
            ("自己打自己", "open_0", "gb:nap,gb:nap", "9", []), ("隔六十公里", "open_1", "xb:w2=xb_kgv,xd:w2=xd_bis", "19", ["sep=60000"]), ("大船进小湖", "dis_1", "xj:w2=xj_yam*2,za:c8=za_nim", "6", []), ("三方在河口", "re_2", "gb:nap,wb:ww,mi:dis", "20", []), ("最大的风", "open_2", "gk:gp,xb:w2=xb_jk*2", "45", [])])
        {
            SeaStage s = null; string err = ""; try { s = Begin(sea, side, wind, "20", more); } catch (Exception e) { err = e.GetType().Name + " " + e.Message; } if (s == null) { Ok(false, $"怪局 {n}：开不了，{err}"); continue; } s.Host.Speed = 10; for (int k = 0; k < 6; k++) { yield return 12; if (k == 2) s.Rig?.Dive(0); if (k == 4) s.Rig?.Rise(); if (k == 5) s.Rig?.Go(0, 0, 4000, 1, .5f); } int b = Booms(out string t); bool f = Fine(s); Ok(b == 0 && f, $"怪局 {n}：{s.Ships.Length} 条船，风 {s.Env.Wind.Length():F1} 米每秒，浪高 {s.Env.Waves.Hs:F1} 米{t}{(f ? "" : why)}");
        }
        { // 船的各种下场：只改画面手里那份快照，仗停着
            var s = Begin("open_0", "xb:w2=xb_jk*3,xd:w2=xd_z*3", "14", "40", "pause"); yield return 4; int n = s.Ships.Length; for (int k = 0; k < 12; k++)
            {
                for (int i = 0; i < n; i++) { ref var b = ref s.B.S[i]; ref var a = ref s.A.S[i]; b.S = (SState)((i + k) % 7); b.Broken = (i + k & 1) != 0; b.Flood = (k % 4) * .33f; b.Sink = (k % 3) * .5f; b.V = (k % 5 - 2) * 9; b.P.Y = k % 6 == 5 ? -30 : b.P.Y; b.P.Roll = k * .55f; b.P.Pitch = MathF.Sin(k) * 1.4f; a.P = b.P; a.S = b.S; a.V = b.V; a.Broken = b.Broken; }
                s.Rig.Focus(k % n, true); yield return 4;
            }
            int e = Booms(out string t); bool f = Fine(s); Ok(e == 0 && f, $"怪局 沉、断、翻、降、倒车轮着来：{n} 条船{t}{(f ? "" : why)}");
        }
        AppDomain.CurrentDomain.FirstChanceException -= Watch;
    }

    IEnumerable<int> Maps()
    {
        AppDomain.CurrentDomain.FirstChanceException += Watch; Booms(out _); int ok = 0, all = 0; var bad = new List<string>(); var sw = System.Diagnostics.Stopwatch.StartNew(); double worst = 0; string slow = "";
        foreach (var m in SeaDb.Get.Maps)
        {
            all++; double t0 = sw.Elapsed.TotalSeconds; SeaStage s = null; string err = ""; try { s = Begin(m.Key, "gb:nap=b100*2,fr:nap=b100*2", "", "5"); } catch (Exception e) { err = e.GetType().Name + " " + e.Message; } if (s == null) { bad.Add(m.Key + "：开不了 " + err); continue; } double t1 = sw.Elapsed.TotalSeconds - t0; if (t1 > worst) { worst = t1; slow = m.Name; } yield return 3; s.Rig.Go(0, 0, 900, 1, .25f); yield return 3;
            var p = _m.Cam.GlobalPosition; var rel = SeaRelief.Of(s.Map); float g = rel?.Y(p.X, p.Z) ?? -99; int b = Booms(out string t), w = s.Part<SeaWake>().Bad(); if (b > 0 || w > 0 || p.Y < g + 1 || p.Y < s.WaterY(p.X, p.Z) + 1) bad.Add($"{m.Key} {m.Name}：坏数 {w}，镜头高 {p.Y:F0}，地高 {g:F0}{t}"); else ok++;
        }
        foreach (var t in bad) GD.Print("    " + t); Ok(ok == all, $"海图 {all} 张，{ok} 张开得好好的；最慢的 {slow} 开场 {worst:F1} 秒"); AppDomain.CurrentDomain.FirstChanceException -= Watch;
    }
}
