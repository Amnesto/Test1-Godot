using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 试验水池：一条真船停在静水里，只跑弹丸和损伤两个系统，想打哪里打哪里。规则全是正式的那一份，这里只负责开炮和看结果
public static partial class SeaHarmTest
{
    sealed class Tub
    {
        public readonly SeaBattle B; public SeaShip S; public readonly SeaDamage D; public readonly List<Ev> Ev = []; readonly List<Harm> _h = []; readonly ShipSetup _set; int _run; public int Blasts; public bool Log = true, Show;
        public Tub(string key, float hs = 0, float wind = 0, uint seed = 1, string era = null)
        {
            var db = SeaDb.Get; var t = db.Ship[key]; // 剧本专用船没有可选年代，沿用所属海军的设置，船体仍由 Exact 指定。
            var navy = db.Navies.FirstOrDefault(q => t.Nats.Contains(q.Nat) && (era == null || q.Era == era)) ?? db.Navies[0];
            era ??= t.Eras.FirstOrDefault() ?? navy.Era;
            string nation = t.Nats.FirstOrDefault(n => db.Navies.Any(q => q.Nat == n && q.Era == era)) ?? db.Navies.First(q => q.Era == era).Nat;
            var o = SeaField.Opt($"{nation}:{era}={key}*1", null, seed); o.Sides[0].Fleet = null; o.Sides[0].Exact = [(key, null, 0)]; var su = SeaSkirmish.Build(o); su.Wind = new Vector3(wind, 0, 0); su.SwellH = hs; B = new SeaBattle(su, true); S = B.Ships[0]; _set = su.Fleets[0].Ships[0]; D = (SeaDamage)B.Sys.Harm;
        }
        // 换一条崭新的船，随机数也换一批
        public Tub New() { B.Tick = ++_run * 1000003; B.Ships[0] = S = new SeaShip(B, 0, 0, _set, 0, 0); Ev.Clear(); Blasts = 0; _h.Clear(); B.Shots.N = 0; Clear(); return this; }
        void Clear() { var m = B.Main; m.Ev.Clear(); m.Harm.Clear(); m.Shot.Clear(); m.Cloud.Clear(); m.New.Clear(); }
        void Drain() { var m = B.Main; foreach (ref readonly var h in m.Harm.Span) if (h.Ship == 0) { _h.Add(h); if (h.K is HarmK.Blast or HarmK.Water) Blasts++; } if (Log) foreach (ref var e in m.Ev.Span) { e.Time = B.T; Ev.Add(e); } foreach (ref readonly var q in m.Shot.Span) B.Shots.Add(q); Clear(); if (Log) Ev.AddRange(B.Events); B.Events.Clear(); }
        public void Step()
        {
            B.Tick++; S.Q = S.P; S.A0 = S.A; B.Env.Waves.Phase(B.Tick * (double)SeaC.DT, B.Ph); D.Begin(); if (B.Shots.N > 0) { B.Sys.Shots.Fly(); B.Shots.Sweep(); } Drain(); if (_h.Count > 0) { var a = _h.ToArray(); if (Show) foreach (var h in a) Console.WriteLine($"      伤 {h.K} 舱 {h.Comp} 号 {h.Idx} A {h.A:0.###} B {h.B:0.###} C {h.C:0.##} D {h.D:0.###} 旗 {h.Flag} 在 {h.P.X:0.0},{h.P.Y:0.0},{h.P.Z:0.0}"); _h.Clear(); D.Settle(S, a, B.Main); Drain(); } if (S.Here) D.After(S, B.Main); Drain();
            S.P.Y = S.H.Dr - S.F.Draft - S.F.Sink * S.H.Dep; S.P.Pitch = S.F.Trim; S.P.Roll = S.F.List; S.A = new Axes(S.P);
        }
        // 走 sec 秒，或者 stop 说停为止；返回走了几秒
        public float Go(float sec, Func<SeaShip, bool> stop = null) { int n = (int)MathF.Round(sec * SeaC.HZ), i = 0; while (i < n && S.Here) { Step(); i++; if (stop != null && stop(S)) break; } return i * SeaC.DT; }
        public ref Harm Hurt(HarmK k, float a, float b = 0, float c = 0, Weap w = Weap.Gun) => ref B.Main.Hurt(0, k, w, -1, 255, a, b, c);
        // 在第 i 个舱的外壳上开 m2 平方米的洞，离水 y 米，side 1 左舷 −1 右舷
        public void Open(int i, float m2, float y, int side = 1, float z = float.NaN, Weap w = Weap.Gun) { ref readonly var q = ref S.H.Comps[i]; ref var h = ref Hurt(HarmK.Hole, m2, 0, 0, w); if (float.IsNaN(z)) z = (q.Z0 + q.Z1) * .5f; h.Comp = (short)i; h.P = new Vector3(side * S.H.HalfAt(z, y), y, z); h.V = new Vector3(-side, 0, 0); h.ByPlane = 1; }
        // 从 range 米外打来的一发，瞄着船坐标的 at。from 是炮在船的哪个方位（船头 0，左舷为正）
        public void Shoot(AmmoDef a, float range, Vector3 at, float from = C.PI / 2, float v0 = 0, Weap w = Weap.Gun)
        {
            B.Sys.Shots.At(a, v0 > 0 ? v0 : a.V0, range, out float v, out float fall, out _); Fire(a, at, new Vector3(-MathF.Sin(from) * MathF.Cos(fall), -MathF.Sin(fall), -MathF.Cos(from) * MathF.Cos(fall)), v, w);
        }
        // 弹道上依次碰到哪些板
        public void Lay(AmmoDef a, float range, Vector3 at, float from)
        {
            B.Sys.Shots.At(a, a.V0, range, out float v, out float fall, out _); var u = new Vector3(-MathF.Sin(from) * MathF.Cos(fall), -MathF.Sin(fall), -MathF.Cos(from) * MathF.Cos(fall)); Span<ShipHit> hs = stackalloc ShipHit[48]; int n = B.Sys.Hulls.Walk(S, at - u * 30, at + u * 60, hs); Console.WriteLine($"      落速 {v:0} 米每秒，落角 {fall * 57.29578f:0.0}°"); for (int i = 0; i < n; i++) Console.WriteLine($"      板 {hs[i].K} {ArmName(hs[i].Place)} {hs[i].Mm:0} 毫米 垫 {hs[i].Back:0} 余弦 {hs[i].Cos:0.00} 在 {hs[i].P.X:0.0},{hs[i].P.Y:0.0},{hs[i].P.Z:0.0} 进 {hs[i].Comp}{(hs[i].Comp >= 0 ? " " + S.H.Comps[hs[i].Comp].K : "")}");
        }
        static string ArmName(int p) => p switch { 0 => "主装甲带", 1 => "上装甲带", 2 => "甲板", 3 => "横隔壁", 4 => "炮塔", 5 => "炮塔顶", 6 => "炮座", 7 => "司令塔", 8 => "船底", 9 => "舵机", 10 => "炮盾", _ => "" };
        public void Fire(AmmoDef a, Vector3 at, Vector3 dir, float v, Weap w = Weap.Gun) { var p = S.World(at - dir * MathF.Min(60, v * .05f)); B.Shots.Add(new SeaShot { P = p, V = S.A.Rot(dir) * v, P0 = p, Ammo = (short)a.Id, Mount = -1, Fac = 255, Arm = w, Ship = -1, Tgt = 0, Plane = 1, N = 1, T = 5 }); }
        // 水下 kg 千克 TNT 在船坐标 at 炸
        public void Under(Vector3 at, float kg, Weap w = Weap.Torp) => D.Under(S.World(at), kg, -1, 255, w, B.Main);
        public int Count(EvT t) => Ev.Count(e => e.T == t); public float Water => S.Comps.ToArray().Sum(c => c.Water);
        public int Of(CompK k, float z = 0) { int b = -1; float bd = 1e9f; for (int i = 0; i < S.CN; i++) { ref readonly var q = ref S.H.Comps[i]; if (q.K != k) continue; float g = MathF.Abs((q.Z0 + q.Z1) * .5f - z); if (g < bd) { bd = g; b = i; } } return b; }
        // 水线那一层里 z 所在的主舱
        public int At(float z) { for (int i = 0; i < S.CN; i++) { ref readonly var q = ref S.H.Comps[i]; if (z >= q.Z0 && z < q.Z1 && q.Y0 < -.3f * S.H.Dr && q.X0 < 0 && q.X1 > 0) return i; } return 0; }
        public string Line { get { var f = S.F; return $"{S.S} 水 {f.Flood:0} 吨 吃水 {f.Draft:0.00} 横倾 {f.List * 57.3f:0.0}° 纵倾 {f.Trim * 57.3f:0.00}° 稳心高 {f.Gm:0.00} 干舷 {f.Free:0.0} 火 {S.W.Fire:0.00} 主机 {S.W.Engine:0.00} 舵 {S.W.Rudder:0.00} 炮 {S.Mounts.ToArray().Count(m => m.S == MState.Ok)}/{S.MN} 人 {S.Men.Fit}/{S.Men.All}（死 {S.Men.Dead}） 船况 {D.Condition(S).All:0.00}"; } }
    }
    static float Med(List<float> l) { l.Sort(); return l.Count == 0 ? float.NaN : l[l.Count / 2]; }

    // ---- 静水、进水、稳性 ----
    static void Water()
    {
        // 好船放着不动：不进水、不歪、浮力等于重量
        foreach (string k in new[] { "b74", "gk_tri", "bc_war", "xj_yam", "xd_bis", "xb_hoo", "xb_twn", "zb_shf", "my_tri", "za_nim", "xu_fle" })
        {
            if (!SeaDb.Get.Ship.ContainsKey(k)) { Ok(false, "没有船型 " + k); continue; } var t = new Tub(k, .8f); var s = t.S; s.Dmg.Live = true; t.Go(600); var st = SeaStab.Of(s.H); float gm = s.F.Gm; Console.WriteLine($"    {s.T.Name} {s.Mass0:0} 吨 吃水 {s.F.Draft:0.00}/{s.H.Dr:0.00} 稳心高 {gm:0.00} 米（船宽的 {gm / s.H.B * 100:0.0}%）储备浮力 {(st.Vmax * SeaC.Water / s.Mass0 - 1) * 100:0}% 舱 {s.CN} 进水 {t.Water:0.0} 吨");
            Near(s.F.Draft, s.H.Dr, s.H.Dr * .02f, s.T.Name + " 静水吃水"); Ok(t.Water < s.Mass0 * .003f && MathF.Abs(s.F.List) < .01f && s.S == SState.Ok, s.T.Name + " 好好的船十分钟后 " + t.Line); Ok(gm > .1f, $"{s.T.Name} 稳心高 {gm:0.00}");
        }
        // 守恒：船里的水 = 进来 − 抽出去；浮力 = 重量
        foreach (var (k, a, y, z) in new[] { ("b74", .3f, -1.5f, .1f), ("bc_war", 1f, -2f, .2f), ("xb_twn", 3f, -3f, .1f), ("xj_yam", 12f, -5f, .25f), ("xd_z", .5f, -1f, -.2f) })
        {
            var t = new Tub(k, .8f); var s = t.S; t.Open(t.At(z * s.H.L), a, y, 1, z * s.H.L); float worst = 0, buoy = 0; for (int i = 0; i < 90 && s.Fights; i++) { t.Go(20); worst = MathF.Max(worst, MathF.Abs(t.Water - (float)(s.Dmg.In - s.Dmg.Out)) / MathF.Max(1, (float)s.Dmg.In)); var b = SeaStab.Of(s.H).At(s.Dmg.D, s.Dmg.Slope); if (s.Fights) buoy = MathF.Max(buoy, MathF.Abs(b.V * SeaC.Water / s.F.Mass - 1)); } Console.WriteLine($"    {s.T.Name} {a} 平方米在水下 {-y} 米：{t.B.T:0} 秒后 {t.Line}；水账最多差 {worst * 100:0.000}%，浮力和重量最多差 {buoy * 100:0.000}%"); Ok(worst < .001f, $"{s.T.Name} 水账差 {worst * 100:0.00}%"); Ok(buoy < .001f, $"{s.T.Name} 浮力和重量差 {buoy * 100:0.00}%"); Ok(!float.IsNaN(s.F.List + s.F.Draft + s.F.Trim), s.T.Name + " 出了 NaN");
        }
        // 没有水密隔壁的木船：水下两平方米必沉；一个弹眼不会
        { var t = new Tub("b74", .8f); t.Open(t.At(0), 2, -2); float sec = t.Go(7200, s => s.S == SState.Sinking), all = sec + t.Go(3600); Console.WriteLine($"    74 炮舰水下 2 平方米：{sec / 60:0.0} 分钟后救不回来，{all / 60:0.0} 分钟沉没，{t.S.F.Why}"); Ok(t.S.S == SState.Sunk && sec is > 120 and < 3600, $"74 炮舰水下 2 平方米应当沉：{t.Line}"); t.New(); t.Open(t.At(0), .018f, -1.5f); t.Go(3600); Console.WriteLine($"    水下一个 24 磅弹眼（180 平方厘米），一小时后 {t.Line}"); Ok(t.S.S == SState.Ok && t.S.F.Flood < 60, "一个弹眼不该要命：" + t.Line); }
        // 有水密隔壁的铁甲舰：破一个舱灌满就停，连着破五个必沉
        { var t = new Tub("bc_war", .8f); int c = t.At(20); t.Open(c, 2, -3); t.Go(5400); Console.WriteLine($"    勇士号破一个舱，一个半小时后 {t.Line}，那个舱灌了 {t.S.Comps[c].Water / SeaDamage.Cap(t.S.H.Comps[c]) * 100:0}%"); Ok(t.S.S == SState.Ok && t.S.Comps[c].Water > .5f * SeaDamage.Cap(t.S.H.Comps[c]), "破一个舱不该沉：" + t.Line); t.New(); int n = 0; for (int k = 0; k < 5; k++) { int q = t.At(t.S.H.Comps[c].Z0 - 1 - k * (t.S.H.Comps[c].Z1 - t.S.H.Comps[c].Z0)); t.Open(q, 2, -3); n++; } float sec = t.Go(14400, s => s.S == SState.Sinking); float all = sec + t.Go(3600); Console.WriteLine($"    连破 {n} 个舱：{sec / 60:0} 分钟救不回来，{all / 60:0} 分钟沉，{t.S.F.Why}"); Ok(t.S.S == SState.Sunk, "连破五个舱应当沉：" + t.Line); }
        // 自由液面：同样多的水，分舱里装满一个比摊在几个舱里稳
        { var t = new Tub("xb_twn"); var s = t.S; int a = t.At(10); s.Comps[a].Water = .98f * SeaDamage.Cap(s.H.Comps[a]); float w = s.Comps[a].Water; s.Dmg.Live = true; t.Go(20); float g1 = s.F.Gm; t.New(); s = t.S; var L = new List<int>(); for (int i = 0; i < 4; i++) { int c = t.At(-22 + 15 * i); if (!L.Contains(c)) L.Add(c); } foreach (int c in L) s.Comps[c].Water = w / L.Count; s.Dmg.Live = true; t.Go(20); float g2 = s.F.Gm; Console.WriteLine($"    {s.T.Name} {w:0} 吨水：灌满一个舱稳心高 {g1:0.00}，摊在 {L.Count} 个舱里 {g2:0.00}（好船 {SeaStab.Of(s.H).Gm0:0.00}）"); Ok(g2 < g1 - .02f, "自由液面没有起作用"); }
        // 一侧进水会歪；往另一侧灌水能扶回来
        { var t = new Tub("xj_yam", .8f); var s = t.S; var wing = Enumerable.Range(0, s.CN).Where(i => s.H.Comps[i].K == CompK.Tank && s.H.Comps[i].X0 > 0 && MathF.Abs(s.H.Comps[i].Z0 + s.H.Comps[i].Z1) < 80).Take(4).ToArray(); foreach (int i in wing) t.Open(i, 6, -5); float peak = 0; for (int i = 0; i < 90; i++) { t.Go(20); if (MathF.Abs(s.F.List) > MathF.Abs(peak)) peak = s.F.List; } Console.WriteLine($"    大和左舷 {wing.Length} 个防雷舱开了口：最歪 {peak * 57.3f:0.0}°，半小时后 {t.Line}"); Ok(peak < -.03f && MathF.Abs(s.F.List) < MathF.Abs(peak) * .75f, "左舷进水应当向左歪（负），再被扶正一大半"); Ok(s.S == SState.Ok, "几个防雷舱不该要大和的命"); }
        // 歪过头就翻：稳心高变成负的以后自己找到一个歪着的平衡，再多就翻过去
        { var t = new Tub("ge_74", .8f); var s = t.S; if (s.Dmg.PortY < 90) { var h = s.H; float a0 = MathF.Atan2(s.Dmg.PortY, h.B * .5f); s.F.List = a0 * 1.25f; s.Dmg.Heel = s.F.List; s.Dmg.Live = true; for (int i = 0; i < s.CN; i++) s.Dmg.Port[i] *= 1; for (int i = 0; i < s.CN; i++) { ref readonly var q = ref h.Comps[i]; s.Comps[i].Water = .12f * SeaDamage.Cap(q); } float sec = t.Go(1800); Console.WriteLine($"    {s.T.Name} 歪到炮门进水（{a0 * 1.25f * 57.3f:0}°）又积了水：{sec:0} 秒 {t.Line} {s.F.Why}"); Ok(!float.IsNaN(s.F.List), "NaN"); } }
        // 各舱全满：稳性表两头不出怪数
        foreach (string k in new[] { "b100", "xj_yam", "my_tri", "xu_ess" }) { var h = new Tub(k).S.H; var st = SeaStab.Of(h); float last = -1; bool ok = true; for (int i = 0; i <= 40; i++) { float v = st.Vmax * (.05f + .95f * i / 40), z = st.Rise(0, v); if (z < last - 1e-3f) ok = false; last = z; for (int j = 0; j <= 18; j++) { float q = st.Kn(j * C.PI / 36, v); if (float.IsNaN(q) || MathF.Abs(q) > 400) ok = false; } } Ok(ok, k + " 稳性表有怪数"); float g0 = 0, best = 0, at = 0, v1 = h.Mass / SeaC.Water; for (int j = 0; j <= 18; j++) { float a = j * C.PI / 36, gz = (st.Kn(a, v1) - h.Kg) * MathF.Sin(a); if (gz > best) { best = gz; at = a; } if (gz < 0 && g0 == 0 && a > .1f) g0 = a; } Console.WriteLine($"    {h.T.Name} 扶正力臂最大 {best:0.00} 米在 {at * 57.3f:0}°，{(g0 > 0 ? $"{g0 * 57.3f:0}° 以后翻" : "九十度以内都能回来")}"); Ok(best > .05f && at > .15f, h.T.Name + " 扶正力臂不像样"); }
    }

    // 看一发弹打出什么：seaharmtest shot ship=b100 ammo=sb24_ball range=60 at=0,3,-20 from=90 n=3
    static void Shot(string[] a)
    {
        var t = new Tub(SeaField.Arg(a, "ship", "b100")); var q = SeaDb.Get.AmmoBy[SeaField.Arg(a, "ammo", "sb24_ball")]; var at = SeaField.Arg(a, "at", "0,3,0").Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); for (int i = 0; i < SeaField.Num(a, "n", 1); i++) { t.New(); t.Show = true; if (i == 0) t.Lay(q, SeaField.Num(a, "range", 100), new Vector3(at[0], at[1], at[2]), SeaField.Num(a, "from", 90) / 57.29578f); t.Shoot(q, SeaField.Num(a, "range", 100), new Vector3(at[0], at[1], at[2]), SeaField.Num(a, "from", 90) / 57.29578f); t.Go(2); t.Show = false; Console.WriteLine("  " + t.Line); foreach (var e in t.Ev) Console.WriteLine($"      事 {e.T} {e.P} a {e.A} b {e.B} f {e.F:0.00} g {e.G:0.0}"); }
    }
    // 从一个方向打过去，各处的弹平均打倒几个人：seaharmtest grid ship=b74 ammo=sb24_ball range=60 from=180 n=60。从舷侧看横着是船长，从船尾看横着是船宽
    static void Grid(string[] a)
    {
        var t = new Tub(SeaField.Arg(a, "ship", "b74")) { Log = false }; var q = SeaDb.Get.AmmoBy[SeaField.Arg(a, "ammo", "sb24_ball")]; float from = SeaField.Num(a, "from", 90), range = SeaField.Num(a, "range", 60), lo = SeaField.Num(a, "low", .5f), hi = SeaField.Num(a, "high", 8.5f); int n = (int)SeaField.Num(a, "n", 60); bool end = MathF.Abs(MathF.Cos(from / 57.29578f)) > .7f; var H = t.S.H; Console.WriteLine($"  {t.S.T.Name} 干舷 {H.Fb:0.0}；一行一个高度，一格一处，平均打倒几个人");
        for (float y = hi; y >= lo; y -= 1) { var row = $"  {y,5:0.0} 米 "; for (int k = 0; k < 9; k++) { float u = (k - 4) / 4f * .42f, down = 0; for (int i = 0; i < n; i++) { t.New(); int was = t.S.Men.Fit; t.Shoot(q, range, end ? new Vector3(u * H.B, y, MathF.Cos(from / 57.29578f) * .45f * H.L) : new Vector3(0, y, u * H.L), from / 57.29578f); t.Go(.5f); down += (was - t.S.Men.Fit) / (float)n; } row += $"{down,6:0.0}"; } Console.WriteLine(row); }
    }
    // 看一条船怎么进水、怎么烧：seaharmtest one ship=bc_war comp=4 m2=2 y=-3 min=90；… one ship=b100 comp=2 fire=.6 men=60 min=300 every=900
    static void One(string[] a)
    {
        var t = new Tub(SeaField.Arg(a, "ship", "bc_war"), SeaField.Num(a, "hs", .8f)); var s = t.S; int c = (int)SeaField.Num(a, "comp", -1); if (c < 0) c = t.At(SeaField.Num(a, "z", 0)); if (SeaField.Num(a, "kg", 0) is > 0 and var kg) { float z = SeaField.Num(a, "z", 0); if (SeaField.Num(a, "sub", 0) is > 0 and var dp) { s.Sub.Depth = dp; s.P.Y = -dp; s.A = new Axes(s.P); } t.Show = true; float dy = SeaField.Num(a, "y", -5); t.Under(new Vector3(s.H.HalfAt(z, dy) + .5f, dy, z) + new Vector3(SeaField.Num(a, "off", 0), 0, 0), kg); } else if (SeaField.Num(a, "fire", 0) is > 0 and var fire) { s.Comps[c].Fire = fire; s.Dmg.Live = s.Dmg.Lit[c] = true; if (SeaField.Num(a, "men", 0) is > 0 and var fit) s.Men.Fit = (int)fit; } else t.Open(c, SeaField.Num(a, "m2", 2), SeaField.Num(a, "y", -3)); for (int i = 0; i < s.CN; i++) { ref readonly var q = ref s.H.Comps[i]; Console.WriteLine($"  舱 {i} {q.K} z {q.Z0:0}～{q.Z1:0} y {q.Y0:0.0}～{q.Y1:0.0} x {q.X0:0.0}～{q.X1:0.0} 装 {SeaDamage.Cap(q):0} 吨 前 {q.Fore} 后 {q.Aft} 上 {q.Up} 旁 {q.Side} 通前 {s.Dmg.Fore[i]:0.0000} 通上 {s.Dmg.Up[i]:0.0000} 舱口 {s.Dmg.Hatch[i]:0.000} 炮门 {s.Dmg.Port[i]:0.00}"); }
        float every = SeaField.Num(a, "every", 300); for (float m = 0; m < SeaField.Num(a, "min", 90) * 60 && s.Here; m += every) { t.Go(every); Console.WriteLine($"{t.B.T,6:0} {t.Line}\n       " + string.Join(" ", Enumerable.Range(0, s.CN).Where(i => s.Comps[i].Water > 1).Select(i => $"{i}:{s.Comps[i].Water:0}{(s.Dmg.Mid[i] >= 0 ? $"({s.Dmg.Lop[i]:0})" : "")}"))); if (s.W.Fire > 0 || s.W.Hot > 0) Console.WriteLine($"       全船火 {s.W.Fire:0.00} 露天 {s.Dmg.Top:0.00} 烤热 {s.W.Hot:0.00}；各舱火/剩几成烧的 " + string.Join(" ", Enumerable.Range(0, s.CN).Select(i => $"{i}:{s.Comps[i].Fire:0.00}/{s.Dmg.Fuel[i]:0.00}"))); }
    }

    // ---- 火 ----
    static void Fires()
    {
        foreach (string k in new[] { "b74", "xb_twn", "gk_tri" })
        {
            var t = new Tub(k) { Log = false }; var r = new List<string>(); foreach (var (f, crew) in new[] { (.15f, 1f), (.25f, 1f), (.15f, 0f) })
            {
                int n = 400, outN = 0, grew = 0, lost = 0; for (int i = 0; i < n; i++) { t.New(); var s = t.S; int c = t.Of(k == "b74" ? CompK.Hold : CompK.Crew); if (c < 0) c = t.At(0); s.Comps[c].Fire = f; s.Dmg.Live = s.Dmg.Lit[c] = true; if (crew <= 0) { s.S = SState.Struck; s.Men.Fit = s.Men.All / 6; } int over = 0; float t0 = 0; while (t0 < 1800 && s.Here && s.S != SState.Sinking) { t0 += t.Go(30); if (s.W.Fire <= 0) break; if (s.W.Fire > 2.2f * f) { over = 1; break; } } if (s.W.Fire <= 0) outN++; else if (over > 0 || s.W.Fire > f) grew++; if (s.S == SState.Sinking) lost++; } r.Add($"火 {f:0.00}{(crew > 0 ? "满员" : "降了旗、人剩六分之一")}：灭 {outN * 100f / n:0}% 越烧越大 {grew * 100f / n:0}%"); if (k == "b74") { if (f < .2f && crew > 0) Ok(outN > n * .7f, $"74 炮舰满员，火 .15 应当大多能灭：{outN}/{n}"); else if (crew > 0) Ok(grew > n * .6f, $"74 炮舰满员，火 .25 应当大多越烧越大：{grew}/{n}"); else Ok(grew > n * .7f, $"74 炮舰没人救，火 .15 应当大多越烧越大：{grew}/{n}"); }
            }
            Console.WriteLine($"    {t.S.T.Name}　" + string.Join("；", r));
        }
        // 大火里舰长怕炸，先放水淹弹药库：满员的船，火从底舱、炮甲板烧起来，六小时后是灭了、烧光了还是炸了
        foreach (float f in new[] { .3f, .6f }) { var t = new Tub("b100") { Log = false }; int mag = 0, burnt = 0, outN = 0, wet = 0, n = 40; var end = new List<float>(); for (int i = 0; i < n; i++) { t.New(); var s = t.S; int c = t.At(0); s.Comps[c].Fire = f; s.Dmg.Live = true; t.Go(5); float sec = t.Go(6 * 3600, q => q.S == SState.Sinking || q.W.Fire <= 0); if (s.W.Fire <= 0 && s.S != SState.Sinking) outN++; else if (s.F.Why == Fate.Magazine) { mag++; end.Add(sec / 60); } else if (s.S == SState.Sinking) { burnt++; end.Add(sec / 60); } if (s.W.MagLost) wet++; } Console.WriteLine($"    一级舰满员，一个舱火 {f:0.0}，{n} 次：灭 {outN}，烧光 {burnt}，炸弹药库 {mag}，淹了弹药库 {wet}，毁掉的中位 {Med(end):0} 分钟"); Ok(mag < n * .5f, $"满员的船有工夫淹弹药库，不该大半都炸（{mag}/{n}）"); }
        // 没人救的木船从一处火烧到底要多久：先炸弹药库还是烧光
        { var t = new Tub("b100") { Log = false }; var end = new List<float>(); int mag = 0, burnt = 0, n = 60; for (int i = 0; i < n; i++) { t.New(); var s = t.S; int c = t.At(0); s.Comps[c].Fire = .5f; s.Dmg.Live = true; s.Men.Fit = 60; float sec = t.Go(4 * 3600, q => q.S == SState.Sinking); if (s.S is SState.Sinking or SState.Sunk) { end.Add(sec / 60); if (s.F.Why == Fate.Magazine) mag++; else burnt++; } } Console.WriteLine($"    一级舰大火没人救 {n} 次：{mag} 次炸了弹药库，{burnt} 次烧光或沉，中位 {Med(end):0} 分钟（尼罗河的东方号从起火到爆炸约一小时）"); Ok(end.Count > n * .8f, "没人救的大火最后应当要了船的命"); Ok(Med(end) is > 35 and < 200, $"烧掉一条一级舰的时间 {Med(end):0} 分钟"); }
    }
}
