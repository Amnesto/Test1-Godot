using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Era.Sim;
using Era.Sim.Sea;
using Contact = Era.Sim.Sea.Contact;

namespace Era.Bench;

// 探测和水下兵器自检：seaundertest [哪几组…]。船摆在写死的位置上，别组的系统换成替身，量出来的数和规格、公开资料对
public static partial class SeaUnderTest
{
    static int _n, _bad; static bool _loud;
    static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("    不对：" + what); } else if (_loud) Console.WriteLine("    对：" + what); }
    static void Near(float a, float b, float tol, string what) => Ok(MathF.Abs(a - b) <= tol, $"{what}：{a.ToString("0.###", CultureInfo.InvariantCulture)}，应当 {b.ToString("0.###", CultureInfo.InvariantCulture)} ± {tol.ToString("0.###", CultureInfo.InvariantCulture)}");
    static void Say(string s) => Console.WriteLine("    " + s);

    public static int Run(string[] a)
    {
        _loud = a.Contains("all"); (string, Action)[] all = [("eye", EyeT), ("radar", RadarT), ("ear", EarT), ("tell", Tell), ("lost", LostT), ("wake", WakeT), ("run", RunT), ("under", KeelT), ("salvo", SalvoT), ("boat", BoatT), ("drop", DropT), ("asw", AswT), ("kill", KillT), ("mine", MineT), ("smoke", SmokeT), ("air", AirT), ("shal", ShalT), ("men", MenT), ("fish", FishT), ("odd", OddT), ("land", LandT), ("real", RealT), ("tally", Tally), ("same", Same), ("cost", Cost)]; var pick = a.Where(q => !q.Contains('=') && q != "all").ToArray();
        foreach (var (k, f) in all) { if (pick.Length > 0 && !pick.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); try { f(); } catch (Exception e) { _bad++; Console.WriteLine("    出错：" + e); } finally { SeaParts.Stubs = ""; SeaDb.Drop(); } Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    // ---- 搭场：样船资料，改几处；别组都用替身 ----
    const string Others = "hulls,mind,air,guns,motion,shots,harm";
    record struct At(int F, string T, float X, float Z, float Dir = 0, float V = 0);
    static SeaBattle Lay(Action<SeaSetup> cfg, params At[] at) => Lay(["w2", "w2", "w2", "w2"], cfg, at);
    static SeaBattle Lay(string[] era, Action<SeaSetup> cfg, params At[] at)
    {
        SeaParts.Stubs = Others; string[] nat = ["fr", "gb", "pr", "ru"]; var s = new SeaSetup { Map = SeaDb.Get.Maps[0].Key, Title = "自检", R = 40000, Wind = default, SwellH = 0, Sky = Sky.Sun, Seed = 7 }; int nf = at.Max(q => q.F) + 1; for (int i = 0; i < nf; i++) s.Fleets.Add(new SeaFleet { Nation = nat[i], Era = era[i], Name = "第" + i }); foreach (var q in at) s.Fleets[q.F].Ships.Add(new ShipSetup { Type = q.T, X = q.X, Z = q.Z, Dir = q.Dir, V = q.V }); cfg?.Invoke(s);
        var b = new SeaBattle(s); foreach (var q in b.Ships) { q.Plan.Act = Act.Hold; q.Plan.Fly = false; q.Way.V = q.Set.V; } return b;
    }
    static ShipType T(SeaDb d, string k) => d.Ships.First(q => q.Key == k);                         // Fake 改资料的时候索引还没建
    static SeaWatch W(SeaBattle b) => (SeaWatch)b.Sys.Sense;
    // 不让舰长插手：只留探测、水下和航行
    static SeaBattle Own(SeaBattle b, bool harm = false) { typeof(SeaBattle).GetField("_sys", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(b, harm ? new SeaSys[] { b.Sys.Sense, b.Sys.Under, b.Sys.Motion, b.Sys.Harm } : [b.Sys.Sense, b.Sys.Under, b.Sys.Motion]); return b; }
    static void Step(SeaBattle b, int n, Action<SeaBattle> see = null, List<Ev> keep = null) { for (int i = 0; i < n; i++) { b.Step(); keep?.AddRange(b.Events); b.Events.Clear(); see?.Invoke(b); } }
    static SensorDef Sen(string k, SenseK t, float r, float err = .02f, float bear = .02f, bool air = false, bool sea = true) => new() { Key = k, Name = k, K = t, Range = r, Err = err, Bear = bear, Air = air, Sea = sea };

    static void EyeT()
    {
        SeaDb.Fake(_ => { }); var b = Lay(null, new At(0, "s_dd", 0, 0, C.PI / 2), new At(1, "s_dd", 12000, 0, 0), new At(1, "s_bb", 12000, 2000, 0), new At(1, "s_ss", 12000, -2000, 0)); var w = W(b); var dd = b.Ships[0]; float r1 = w.See(dd, b.Ships[1]), r2 = w.See(dd, b.Ships[2]), r3 = w.See(dd, b.Ships[3]); Say($"大晴天驱逐舰看：驱逐舰 {r1:0} 米，战列舰 {r2:0} 米，浮着的潜艇 {r3:0} 米");
        Ok(r1 is > 16000 and < 32000, $"驱逐舰看驱逐舰 {r1:0} 米，该在 16 到 32 公里"); Ok(r2 > r1 && r2 < 45000, $"看战列舰 {r2:0} 米，该更远"); Ok(r3 < r1 * .75f && r3 > 6000, $"看浮着的潜艇 {r3:0} 米，该近得多"); Ok(w.Sees(dd, 1) && w.Sees(dd, 2), "十二公里的大船开场就该看见"); Ok(r2 <= SeaM.Horizon(dd.Eye.High, b.Ships[2].H.Top) + 1, "比海平线还远了");
        // 露头的潜望镜：几百米到一两公里
        Own(b); b.Ships[3].Sub.Depth = 12; b.Ships[3].Plan.Depth = 12; Step(b, 12); float rp = w.See(dd, b.Ships[3]); Say($"看潜望镜 {rp:0} 米"); Ok(rp is > 250 and < 2200, $"看潜望镜 {rp:0} 米，该是几百米到两公里"); b.Ships[3].Sub.Depth = 60; b.Ships[3].Plan.Depth = 60; Step(b, 12); Ok(w.See(dd, b.Ships[3]) == 0, "六十米深的潜艇眼睛看不见"); Ok(w.See(b.Ships[3], dd) == 0, "六十米深的潜艇也看不见别人");
        // 天气、夜里
        float mist = W(_b = Lay(s => s.Sky = Sky.Mist, new At(0, "s_dd", 0, 0), new At(1, "s_dd", 9000, 0))).See(B0(0), B0(1)); Ok(mist is > 1200 and < 2600, $"雾里（能见度 2.6 公里）看 {mist:0} 米"); float nt = W(_b = Lay(s => s.Hour = 0, new At(0, "s_dd", 0, 0), new At(1, "s_dd", 9000, 0))).See(B0(0), B0(1)); Say($"雾里 {mist:0} 米，半夜 {nt:0} 米（夜里剩 {B0(0).K.Night:0.00}）"); Ok(nt < r1 * .85f, "夜里看得近"); Ok(_b.Env.Night > .99f, "零点该是全黑");
        Own(_b); B0(0).K.Night = .1f; Step(_b, 12); nt = W(_b).See(B0(0), B0(1)); Step(_b, 12, q => q.Ships[1].FiredAt = q.Tick); float fl = W(_b).See(B0(0), B0(1)); Say($"夜里只剩一成：{nt:0} 米，刚开过炮的 {fl:0} 米"); Near(fl / nt, 1.6f, .1f, "夜里刚开过炮的，看见的距离是几倍");
        // 古代：没有望远镜，几米高的小船
        var g = Lay(["gp", "nap"], null, new At(0, "s_tri", 0, 0), new At(1, "s_74", 9000, 0, 0), new At(1, "s_tri", 9000, 3000, 0)); Step(g, 0); float g1 = W(g).See(g.Ships[0], g.Ships[1]), g2 = W(g).See(g.Ships[1], g.Ships[2]); Say($"三列桨船看战列舰 {g1:0} 米，战列舰桅顶看三列桨船 {g2:0} 米"); Ok(g1 is > 8000 and < 30000 && g2 is > 5000 and < 22000, "古船互相看见的距离离谱");
        // 眼睛越高看得越远；低太阳底下迎着光看不清，日落后西边的船是黑影
        var lo = Lay(s => { s.Hour = 18; }, new At(0, "s_dd", 0, 0), new At(1, "s_dd", 0, 0), new At(2, "s_dd", 0, 0)); SeaWatch.SunAt(18, out float az, out float el); float sd = SeaM.Compass(az); Move(lo, 1, MathF.Sin(sd) * 9000, MathF.Cos(sd) * 9000); Move(lo, 2, -MathF.Sin(sd) * 9000, -MathF.Cos(sd) * 9000); float into = W(lo).See(lo.Ships[0], lo.Ships[1]), away = W(lo).See(lo.Ships[0], lo.Ships[2]); Say($"傍晚六点（太阳高 {el:0.0} 度）迎着光 {into:0} 米，顺着光 {away:0} 米"); Ok(into < away * .95f, "迎着低太阳应当看得近");
        lo = Lay(s => { s.Hour = 19.6f; }, new At(0, "s_dd", 0, 0), new At(1, "s_dd", 0, 0), new At(2, "s_dd", 0, 0)); SeaWatch.SunAt(19.6f, out az, out el); sd = SeaM.Compass(az); Move(lo, 1, MathF.Sin(sd) * 9000, MathF.Cos(sd) * 9000); Move(lo, 2, -MathF.Sin(sd) * 9000, -MathF.Cos(sd) * 9000); into = W(lo).See(lo.Ships[0], lo.Ships[1]); away = W(lo).See(lo.Ships[0], lo.Ships[2]); Say($"日落以后（太阳高 {el:0.0} 度）看西边 {into:0} 米，看东边 {away:0} 米"); Ok(into > away * 1.1f, "日落后西边的船背着亮天，应当看得远");
    }
    static SeaBattle _b; static SeaShip B0(int i) => _b.Ships[i];
    static void Move(SeaBattle b, int i, float x, float z) { var s = b.Ships[i]; s.P.X = s.Q.X = x; s.P.Z = s.Q.Z = z; s.A = s.A0 = new Axes(s.P); W(b).Begin(); }

    static void RadarT()
    {
        Near(SeaM.Horizon(26, 4, true) / 1000, 29.3f, .5f, "天线 26 米、目标 4 米的雷达海平线（公里）");
        // 真跑：天线 26 米，4 米高的东西从 33 公里外飞进来，第一次看见应在 29 公里
        SeaDb.Fake(d => { d.Sensors = [.. d.Sensors, Sen("t_air", SenseK.Radar, 300000, air: true, sea: false), Sen("t_esm", SenseK.Esm, 200000, bear: .03f)]; T(d, "s_bb").Sensors = ["s_sg", "t_air", "t_esm"]; T(d, "s_dd").Sensors = ["s_sg"]; });
        var b = Own(Lay(s => s.Hour = 0, new At(0, "s_bb", 0, 0), new At(1, "s_dd", 60000, 0))); float first = 0; b.Msls.Add(new Msl { P = new Vector3(33000, 4, 0), V = new Vector3(-290, 0, 0), Fac = 1, Ship = 1, Tgt = 0, Def = 0, Stage = 1, TgtMsl = -1, TgtPlane = -1 }); Step(b, 300, q => { ref var m = ref q.Msls[0]; m.P.X -= 29; q.Ships[0].Eye.RadarHigh = 26; if (first == 0 && (m.Seen & 1) != 0) first = m.P.X; }); Say($"四米高的导弹在 {first:0} 米处被雷达看见"); Near(first, 29000, 500, "掠海导弹被发现的距离");
        // 夜里：眼睛看不见，雷达看得见；雷达看见的不算亲眼看见。关了雷达就没有；对方开着雷达，电子侦察知道方向不知道远近
        b = Lay(s => s.Hour = 0, new At(0, "s_bb", 0, 0), new At(1, "s_dd", 20000, 0), new At(1, "s_dd", 60000, 0)); var w = W(b); Own(b); Step(b, 60); Ok(w.Knows(b.Ships[0], 1, out var c) && (c.By & By.Radar) != 0 && b.Fresh(c), "二十公里的驱逐舰，雷达该看得见"); Ok((c.By & By.Eye) == 0 && !b.Eyed(0, 1), "雷达看见的不能算亲眼看见"); Near(SeaM.Dist(c.X, c.Z, b.Ships[1].P.X, b.Ships[1].P.Z), 0, 5, "雷达定的位置"); Ok(!w.Knows(b.Ships[0], 2, out _), "六十公里在海平线下面，不该知道");
        float re = w.RangeErr(b.Ships[0], b.Ships[1], 20000); Ok(re is > 10 and < 200, $"雷达测距误差 {re:0} 米"); b.Ships[0].Plan.Radar = false; Step(b, 60); Ok(!b.Ships[0].Eye.RadarOn, "舰长关了雷达"); Ok(w.Knows(b.Ships[0], 1, out c) && c.By == By.Esm && c.Err > 1500, $"关了自己的雷达，还能听见对方的雷达：{c.By} 误差 {c.Err:0} 米"); b.Ships[1].Plan.Radar = false; Step(b, 60); Ok(!w.Sees(b.Ships[0], 1), "两边都关了雷达，夜里二十公里谁也看不见谁");
        // 天线炸了雷达就没了
        b.Ships[0].Plan.Radar = true; Step(b, 30); Ok(w.Sees(b.Ships[0], 1), "重新开机"); for (int i = 0; i < b.Ships[0].Parts.Length; i++) b.Ships[0].Parts[i].Down = 1; Step(b, 30); Ok(!b.Ships[0].Eye.RadarOn && !w.Sees(b.Ships[0], 1), "天线坏了雷达就不能用");
    }

    // 声呐：规格里写明的几个距离
    static void EarT()
    {
        SensorDef Bow(string k, float want) => Sen(k, SenseK.Sonar, want / .58f);   // 没写只听距离的声呐按主动距离的五成八听，指数就是规格里的 .5
        SeaDb.Fake(d => { d.Sensors = [.. d.Sensors, Sen("t_hull", SenseK.Sonar, 5200 / .58f), Bow("t_bow", 6800), Bow("t_bowla", 6800 * 2 * 1.35f), Bow("t_bowv", 6800 * .72f * .7f)]; ref var S = ref d.Ships; ShipType Copy(string k, string from, Action<ShipType> f) { var t = (ShipType)typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d.Ships.First(q => q.Key == from), null); t.Key = t.Name = k; f(t); return t; }
            S = [.. S, Copy("t_leahy", "s_dd", t => t.Sensors = ["t_hull"]), Copy("t_nov", "s_ss", t => { t.Sensors = ["t_bow"]; t.Nuke = true; t.KtSub = 28; }), Copy("t_la", "s_ss", t => { t.Sensors = ["t_bowla"]; t.Nuke = true; t.KtSub = 32; }), Copy("t_v3", "s_ss", t => { t.Sensors = ["t_bowv"]; t.Nuke = true; t.KtSub = 30; t.Noise = .8f; })]; });
        void Navy(SeaBattle b, int f, float so, float qt, float @as = 1) { var q = b.Fac[f].Navy; q.Sonar = so; q.Quiet = qt; q.Asw = @as; }
        float Ear(string me, string foe, float sMe, float sFoe, float so, float qt, float deep, out float act, float @as = 1, bool ping = false, float mine = 0)
        {
            var b = Lay(["w2", "c6"], null, new At(0, me, 0, 0), new At(1, foe, 9000, 0)); Navy(b, 0, so, 1, @as); Navy(b, 1, 1, qt); var s = b.Ships[0]; var o = b.Ships[1]; o.Sub.Depth = deep; if (s.T.Sub) s.Sub.Depth = mine; s.Way.V = sMe * (s.T.Sub ? s.T.KtSub : s.T.Kt) * SeaC.Knot; o.Way.V = sFoe * o.T.KtSub * SeaC.Knot; s.Plan.Sonar = ping; s.K.SonarK = 1; var w = W(b); b.Tick = 10 - s.Id; w.Move(s, null); w.Move(s, null); b.Tick = 10 - o.Id; w.Move(o, null); w.EarRange(s, o, out float p, out act); return p;
        }
        Ear("s_dd", "s_ss", 0, .5f, 1, 1, 20, out float a0, 1, true); Ear("s_dd", "s_ss", 1, .5f, 1, 1, 20, out float a1, 1, true); Near(a0, 2875, 15, "二战主动声呐，自己停着"); Near(a1, 1751, 15, "二战主动声呐，自己全速");
        // 冷战四个：莱希级半速听十一月级全速（浅、深），洛杉矶级慢速听维克托 III 级半速，反过来
        float l1 = Ear("t_leahy", "t_nov", .5f, 1, 1, 1.9f, 30, out _), l2 = Ear("t_leahy", "t_nov", .5f, 1, 1, 1.9f, 100, out _); Near(l1, 5970, 80, "莱希级听十一月级"); Near(l2, 4890, 70, "莱希级听深潜的十一月级"); float v = 0; { var b = Lay(["w2", "c6"], null, new At(0, "s_dd", 0, 0), new At(1, "t_nov", 9000, 0)); Navy(b, 1, 1, 1.9f); b.Ships[1].Sub.Depth = 30; b.Ships[1].Way.V = 28 * SeaC.Knot; b.Tick = 9; W(b).Move(b.Ships[1], null); v = b.Ships[1].Loud; } Near(v, 2.755f, .02f, "十一月级全速的噪声");
        float m1 = Ear("t_la", "t_v3", .3f, .5f, 1.35f, .7f, 30, out _, mine: 30), m2 = Ear("t_v3", "t_la", .3f, .5f, .72f, .22f, 30, out _, mine: 30); Say($"洛杉矶级听维克托 III 级 {m1:0} 米，反过来 {m2:0} 米"); Near(m1, 11700, 120, "洛杉矶级听维克托 III 级"); Near(m2, 1370, 20, "维克托 III 级听洛杉矶级");
        // 抓住接触：在距离以内慢慢听到，标明在水下，不算亲眼看见，深度有误差；停了声呐就慢慢变旧，位置只按推算，不偷看
        var h = Own(Lay(null, new At(0, "s_dd", 0, 0, 0), new At(1, "s_ss", 1400, 0, 0))); var g = h.Ships[1]; g.Sub.Depth = g.Plan.Depth = 45; h.Ships[0].Plan.Sonar = true; h.Ships[0].Plan.Radar = false; int t0 = -1; float worst = 0, sum = 0; int cnt = 0; Contact c = default; Step(h, 3000, q => { if (W(q).Knows(q.Ships[0], 1, out c) && q.Fresh(c)) { if (t0 < 0) t0 = q.Tick; float e = SeaM.Dist(c.X, c.Z, g.P.X, g.P.Z); worst = MathF.Max(worst, e); sum += e * e / MathF.Max(1, c.Err * c.Err); cnt++; } });
        Say($"主动声呐在 1400 米：{t0 * .1f:0.0} 秒后抓住，位置误差均方是所报误差的 {MathF.Sqrt(sum / Math.Max(1, cnt)):0.00} 倍，最大 {worst:0} 米"); Ok(t0 is > 0 and < 1500, "两分半以内该抓住"); Ok(c.Sub && (c.By & By.Sonar) != 0 && c.DepthErr > 1 && !h.Eyed(0, 1), "声呐抓住的：在水下、深度有误差、不算亲眼看见"); Ok(MathF.Sqrt(sum / Math.Max(1, cnt)) is > .6f and < 2.2f, "报的误差和真的误差对不上");
    }

    // 报信：自己看见的马上知道，队友过了 CommT 才收得到，位置是报的那一刻的；离得远又没有无线电就收不到；潜得深也收不到
    static void Tell()
    {
        SeaDb.Fake(d => { foreach (var q in d.Ships) q.Sensors = []; }); var b = Lay(["nap", "nap"], s => s.Vis = 12000, new At(0, "s_74", 0, 0, 0), new At(0, "s_74", -5500, 0, 0), new At(0, "s_74", -30000, 0, 0), new At(1, "s_74", 60000, 0, 0)); Own(b); var w = W(b); float T = b.Ships[0].K.CommT; Step(b, 20); Ok(!w.Knows(b.Ships[0], 3, out _), "六十公里谁也看不见"); Move(b, 3, 9000, 0); b.Ships[3].Plan.Speed = 3; int t0 = -1, t1 = -1; Contact c1 = default; float x0 = 0, z0 = 0; int bad = 0;
        var past = new List<Vector2>(); Step(b, 2500, q => { while (past.Count <= q.Tick) past.Add(new Vector2(q.Ships[3].P.X, q.Ships[3].P.Z)); if (t0 < 0 && w.Knows(q.Ships[0], 3, out var c)) { t0 = q.Tick; x0 = c.X; z0 = c.Z; } if (w.Knows(q.Ships[1], 3, out var c2) && !w.Sees(q.Ships[1], 3)) { if (t1 < 0) { t1 = q.Tick; c1 = c2; } if ((q.Tick - c2.At) * .1f < T * .98f) bad++; if ((c2.By & By.Mate) == 0) bad++; } }); Say($"旗舰 {t0 * .1f:0.0} 秒看见，队友 {t1 * .1f:0.0} 秒知道（报信要 {T:0} 秒，旗号最远看 {b.Ships[0].K.CommR:0} 米）");
        Ok(t0 > 0 && t1 > 0, "两条船都该知道"); Ok(t1 - t0 >= T * 9.8f && t1 - t0 < T * 25, $"队友晚了 {(t1 - t0) * .1f:0} 秒才知道，该在 {T:0} 秒到两倍多之间"); Ok(bad == 0, $"队友报来的消息太新或者没标明是队友报的：{bad} 步"); Ok(!w.Knows(b.Ships[2], 3, out _), "三十公里外没有无线电的船收不到旗号"); Ok(b.Fresh(0, 3) && b.Eyed(0, 3), "全队的汇总马上就有");
        // 报来的位置是当时的位置
        if (w.Knows(b.Ships[1], 3, out var k)) { var p = past[k.At]; float dt = (b.Tick - k.At) * .1f; Near(SeaM.Dist(k.X - MathF.Sin(k.Dir) * k.V * dt, k.Z - MathF.Cos(k.Dir) * k.V * dt, p.X, p.Y), 0, 3, "报来的位置退回报的那一刻，该等于当时的真位置"); }
        // 数据链一秒就到
        SeaDb.Fake(_ => { }); b = Own(Lay(["c8", "c8"], null, new At(0, "s_dd", 0, 0), new At(0, "s_dd", -60000, 0), new At(1, "s_bb", 14000, 0))); Step(b, 40); Ok(W(b).Knows(b.Ships[1], 2, out var kk) && b.Fresh(kk) && !W(b).Sees(b.Ships[1], 2), "有数据链的队友，几秒之内就有新鲜的位置");
    }

    static void LostT()
    {
        // 看着看着没了（潜下去、暴露结束）：表里立刻不新鲜；位置按航向航速往前推，不跟着真位置走
        SeaDb.Fake(d => T(d, "s_dd").Sensors = ["s_rf"]); var b = Own(Lay(null, new At(0, "s_dd", 0, 0, 0), new At(1, "s_ss", 4000, 0, 0))); var w = W(b); var g = b.Ships[1]; g.Plan.Speed = 5; g.Plan.Dir = 0; var ev = new List<Ev>(); Step(b, 1200, null, ev); Ok(w.Sees(b.Ships[0], 1) && b.Eyed(0, 1), "浮着的潜艇四公里看得见"); g.Sub.Depth = g.Plan.Depth = 60; g.Plan.Dir = 2.5f; int gone = -1; Step(b, 60, q => { if (gone < 0 && !q.Fresh(0, 1)) gone = q.Tick; }, ev); Ok(!w.Sees(b.Ships[0], 1) && gone > 0, "潜下去几秒以后就不新鲜了"); Ok(!b.Eyed(0, 1), "也不再算亲眼看见");
        float e0 = b.Of(0, 1).Err; Step(b, 1500, null, ev); ref var k = ref b.Of(0, 1); float off = SeaM.Dist(k.X, k.Z, g.P.X, g.P.Z), ahead = k.Z; Say($"丢了两分半：推算的位置和真位置差 {off:0} 米，报的误差 {k.Err:0} 米"); Ok(off > 200, "潜艇已经拐弯，推算的位置还贴着真位置：偷看了"); Ok(k.Err > e0 + 100, "丢得越久误差该越大"); Ok(w.Knows(b.Ships[0], 1, out var c) && !b.Fresh(c) && SeaM.Dist(c.X, c.Z, k.X, k.Z) < 60, "船自己记的和全队汇总推得差不多"); Ok(ev.Any(e => e.T == EvT.Contact && e.A == 1 && e.C == 0) && ev.Any(e => e.T == EvT.Lost && e.A == 1 && e.C == 0), "发现、丢失都要有事件");
        // 被夺走的船：新主人的表里没有它，原主人知道它在哪
        b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(0, "s_dd", 300, 0), new At(1, "s_dd", 3000, 0))); Step(b, 20); b.Ships[0].Own = 1; Step(b, 1); Ok(b.Of(1, 0).At < 0 && b.Fresh(0, 0) && !W(b).Knows(b.Ships[2], 0, out _), "被夺走的船换了队，表没跟着换"); Step(b, 20); Ok(W(b).Knows(b.Ships[1], 0, out _) && b.Of(0, 0).At > 15, "原来的队友要把它当敌船看");
    }

    static void WakeT()
    {
        SeaDb.Fake(_ => { }); var b = Lay(null, new At(0, "s_bb", 0, 0), new At(0, "s_dd", 0, 0), new At(1, "s_dd", 9000, 0)); foreach (var s in b.Ships) s.K.Skill = .92f; Near(SeaWatch.WakeP(b.Ships[0], true, 5000), .755f, .001f, "巡洋舰看见雷迹"); Near(SeaWatch.WakeP(b.Ships[0], false, 5000), .377f, .001f, "看见氧气鱼雷"); Near(SeaWatch.WakeP(b.Ships[1], true, 5000), .871f, .001f, "驱逐舰看见雷迹");
        // 潜艇在水下两公里外放雷：对面本来不知道它，看见雷迹才顺着找出大概在哪，知道是潜艇，不算亲眼看见
        int told = 0, eyed = 0, deep = 0; float off = 0; for (uint k = 1; k <= 20; k++) { b = Own(Lay(s => s.Seed = k, new At(0, "s_ss", 0, 0, C.PI / 2), new At(1, "s_bb", 2200, -70000, 0, 10))); var u = b.Ships[0]; u.Sub.Depth = u.Plan.Depth = 12; u.Plan.Speed = 0; Step(b, 10); Move(b, 1, 2800, -1200); b.Ships[1].Plan.Radar = false; b.Ships[1].Plan.Speed = 10; b.Ships[1].Plan.Sonar = false; Step(b, 20); if (b.Of(1, 0).At >= 0) continue; u.Plan.Torp = TorpP.Order; u.Plan.TorpAt = b.Tick; for (int i = 0; i < 900 && b.Of(1, 0).At < 0; i++) Step(b, 1); ref var c = ref b.Of(1, 0); if (c.At < 0) continue; told++; off += SeaM.Dist(c.X, c.Z, u.X, u.Z); if (b.Eyed(1, 0)) eyed++; if (c.Sub) deep++; }
        Say($"二十次水下放雷，{told} 次顺着雷迹找到放雷的，平均差 {off / Math.Max(1, told):0} 米"); Ok(told is > 8 && eyed == 0 && deep == told && off / Math.Max(1, told) < 600, $"顺雷迹找潜艇：{told} 次知道，{eyed} 次算亲眼看见，{deep} 次知道在水下");
    }

    static void Same()
    {
        foreach (var (sides, sec) in new[] { ("xu:w2=xu_fle*4+xu_gat*2,xd:w2=xd_z*4+xd_u*3", 500f), ("va:c6=va_knx*3+va_stu,vr:c6=vr_kas*3+vr_nov*2,wb:ww=wb_m*3,xj:w2=xj_kag*3+xj_i", 400f) }) { ulong a = SeaField.Hashes(SeaField.Make(sides, seed: 5, serial: true, sep: 9000), sec), c = SeaField.Hashes(SeaField.Make(sides, seed: 5, sep: 9000), sec), d = SeaField.Hashes(SeaField.Make(sides, seed: 5, sep: 9000), sec); Ok(a == c && c == d, $"{sides}：单线程 {a:x}，多线程 {c:x}，再来 {d:x}"); }
    }

    // 放出去的每一条雷都有下落：打中、没响或跑完，再加上收场时还在水里的，正好等于放出去的；深弹也一样（带鱼雷的变成鱼雷，浅水里不响的没有事件，所以只查不多出来）
    static void Tally()
    {
        foreach (var sides in new[] { "xu:w2=xu_fle*6+xu_gat*3,xj:w2=xj_kag*5+xj_i*2+xj_myo*2", "va:c6=va_knx*3+va_stu*2,vr:c6=vr_kas*3+vr_nov*3,xb:w2=xb_jk*4" })
        {
            var b = SeaField.Make(sides, seed: 6, sep: 7000); foreach (var s in b.Ships) if (s.T.Sub) s.Sub.Depth = 12; var ev = new List<Ev>(); Step(b, 9000, null, ev); int go = Count(ev, EvT.TorpGo), hit = Count(ev, EvT.TorpHit), dud = Count(ev, EvT.TorpDud), wet = b.Torps.N, cg = ev.Where(e => e.T == EvT.ChargeGo).Sum(e => (int)e.F), cb = Count(ev, EvT.ChargeBlow); Say($"{sides}：放雷 {go}，中 {hit}，没响或跑完 {dud}，还在水里 {wet}；深弹类 {cg} 枚，响了 {cb}"); Ok(go > 0 && go == hit + dud + wet, "鱼雷的账对不上"); Ok(cb <= cg, "响的深弹比扔的还多"); Ok(b.Ships.Sum(s => s.Tally.TorpGo) == go, "各船记的放雷数加起来不对");
        }
    }

    // 同一台机器上还有别的程序在跑，分给各线程的活会被挤慢：取快的那四分之一处的数
    static double Low(List<double> v) { v.Sort(); return v[v.Count / 4]; }
    // 八方二百条船，这一组自己每步花多少
    static void Cost()
    {
        foreach (var (name, sides, sep) in new[] { ("八方八个年代 200 条", SeaField.Big(8, 200, "bz", "rr", "dis", "nap", "in", "ww", "w2", "c8"), 0f), ("八方二战 200 条", SeaField.Big(8, 200, "w2"), 0f), ("八方风帆 200 条贴身", SeaField.Big(8, 200, "nap"), 900f) })
        {
            var b = SeaField.Make(sides, seed: 3, sep: sep); long begin = 0; for (int i = 0; i < 300; i++) { b.Step(); b.Events.Clear(); } var all = new List<double>(); var par = new List<double>(); var solo = new List<double>(); Action<int> one = q => { var s = b.Ships[q]; if (s.Alive && b.Due(q, 10)) ((SeaWatch)b.Sys.Sense).Probe(s); }; long a0 = GC.GetTotalAllocatedBytes(true);
            for (int i = 0; i < 600; i++) { long t = Stopwatch.GetTimestamp(); b.Sys.Sense.Begin(); b.Sys.Under.Begin(); begin += Stopwatch.GetTimestamp() - t; long t1 = Stopwatch.GetTimestamp(); b.Par(b.Ships.Length, one); par.Add((Stopwatch.GetTimestamp() - t1) * 1000.0 / Stopwatch.Frequency); if (i % 4 == 0) { t1 = Stopwatch.GetTimestamp(); for (int q = 0; q < b.Ships.Length; q++) one(q); solo.Add((Stopwatch.GetTimestamp() - t1) * 1000.0 / Stopwatch.Frequency); } long t2 = Stopwatch.GetTimestamp(); b.Step(); all.Add((Stopwatch.GetTimestamp() - t2) * 1000.0 / Stopwatch.Frequency); b.Events.Clear(); }
            double ms = 1000.0 / Stopwatch.Frequency / 600; double lk = Low(par), bg = begin * ms; Say($"{name}：观察 {lk:0.000} 毫秒（平均 {par.Average():0.000}，一个线程做完 {Low(solo):0.000}），抄位置 {bg:0.000}，整步 {all.Average():0.000}，接触 {b.Know.Count(k => k.At >= 0)}"); Ok(lk + bg < .4, $"{name}：探测每步 {lk + bg:0.000} 毫秒，超过 .4");
        }
        // 水下那一份：二百条二战船，水里一百五十条雷、三百颗水雷、一百二十枚深弹、二百团烟，比真打起来还多。Arm、Move 在这里逐个跑，真跑时是分给各线程的
        {
            var b = SeaField.Make(SeaField.Big(8, 200, "w2"), seed: 3); for (int i = 0; i < 100; i++) { b.Step(); b.Events.Clear(); } var r = new Rand(9, 0, 0, Use.SeaTorp); long fly = 0, arm = 0, cov = 0; int rays = 0; int gun = Array.FindIndex(b.Db.Torps, q => q.Run > 5000 && !q.Homing), hom = Array.FindIndex(b.Db.Torps, q => q.Homing), dc = Array.FindIndex(b.Db.Charges, q => q.Range == 0 && q.Torp == null), mn = Array.FindIndex(b.Db.Mines, q => q.Fuze <= 1); float sink = 0;
            for (int i = 0; i < 400; i++)
            {
                Vector3 At(float y) { var s = b.Ships[r.I(b.Ships.Length)]; return new Vector3(s.X + 3000 * (r.F() - .5f), y, s.Z + 3000 * (r.F() - .5f)); }
                while (b.Torps.N < 150) { float a = r.F() * 6.28f; b.Torps.Add(new Torp { P = At(-3), V = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 15, Def = (short)(b.Torps.N % 5 == 0 ? hom : gun), Ship = 0, Tgt = -1, Wet = true }); } while (b.Mines.N < 300) b.Mines.Add(new Mine { P = At(-4), Def = (short)mn, T = 200, Ship = -1 }); while (b.Charges.N < 120) b.Charges.Add(new Charge { P = At(3), Def = (short)dc, Set = 60, Ship = 0, Tgt = -1 }); while (b.Clouds.N < 200) b.Clouds.Add(new Cloud { P = At(10), R = 60 + 100 * r.F(), H = 30, Den = .5f, Life = 260, Ship = 0 });
                long t = Stopwatch.GetTimestamp(); b.Sys.Under.Fly(); fly += Stopwatch.GetTimestamp() - t; t = Stopwatch.GetTimestamp(); foreach (var s in b.Ships) if (s.Alive) { b.Sys.Under.Arm(s, b.Main); b.Sys.Under.Move(s, b.Main); } arm += Stopwatch.GetTimestamp() - t;
                t = Stopwatch.GetTimestamp(); for (int k = 0; k < 140; k++) { var s = b.Ships[(i * 7 + k) % b.Ships.Length]; var o = b.Ships[(i * 3 + k * 5) % b.Ships.Length]; sink += b.Sys.Under.Cover(new Vector3(s.X, 20, s.Z), new Vector3(o.X, 8, o.Z), false); rays++; } cov += Stopwatch.GetTimestamp() - t; b.Events.Clear(); if (i % 5 == 0) { b.Step(); b.Events.Clear(); }
            }
            double m2 = 1000.0 / Stopwatch.Frequency / 400; Say($"水下满负荷：推进 {fly * m2:0.000} 毫秒，放雷投弹下潜放烟逐个跑 {arm * m2:0.000}（分给八个线程约 {arm * m2 / 8:0.000}），一百四十条视线查烟 {cov * m2:0.000}（每条 {cov * 1e6 / Stopwatch.Frequency / rays:0.00} 微秒）"); Ok((fly + arm / 8.0) * m2 < .3, $"水下每步 {(fly + arm / 8.0) * m2:0.000} 毫秒，超过 .3"); if (float.IsNaN(sink)) Ok(false, "烟算出了坏数");
        }
    }
}
