using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;
using Contact = Era.Sim.Sea.Contact;

namespace Era.Bench;

// 补的几组：飞机扔的鱼雷、吊放声呐和浮标、浅水里的深弹、只照自己以为的放雷、人的因素改得动、稀奇古怪的开局、有岛的海图上探测花多少
public static partial class SeaUnderTest
{
    static Craft Bird(SeaBattle b, string key, int home, float x, float y, float z, PlaneS s) => new() { Id = 0, Def = (short)b.Db.Plane[key].Id, Home = home, Fac = b.Ships[home].Own, P = new Vector3(x, y, z), S = s, Hp = 1, Fuel = 9000, Heli = b.Db.Plane[key].Heli, Ship = -1, Foe = -1 };

    // ---- 天上来的 ----
    static void AirT()
    {
        // 鱼雷机扔的：只填 P V Def Fac Ship Tgt，别的由水下这一组补齐。六十米高、七十米每秒，八百米外冲着战列舰扔
        SeaDb.Fake(d => { d.Torps = [.. d.Torps, Tf("t_asw", q => { q.V = 20; q.Run = 9000; q.Homing = true; q.Seek = 1400; q.Turn = .4f; q.Roles = Role.Sub; q.W = 45; })]; d.Planes = [.. d.Planes, new PlaneDef { Key = "t_buoy", Name = "带浮标的反潜机", V = 100, VMax = 130, VStall = 40, Climb = 8, Ceil = 8000, Turn = .2f, Fuel = 20000, Mass = 12000, Span = 22, DipSonar = 4000, Crew = 4, Roles = 8 }]; T(d, "s_ss").Deep = 400; T(d, "s_cv").Sensors = []; });
        int hit = 0, wet = 0; float dive = 0; for (int k = 0; k < 20; k++)
        {
            var b = Own(Lay(s => s.Seed = (uint)k + 1, new At(0, "s_cv", -30000, 0), new At(1, "s_bb", 0, 0, 0, 10))); b.Ships[1].Plan.Speed = 10; var t = b.Ships[1]; float lead = 900 / 23.7f * 10; b.Torps.Add(new Torp { P = new Vector3(-1000, 60, lead + (k - 10) * 4), V = new Vector3(70, 0, 0), Def = 0, Fac = 0, Ship = 0, Tgt = 1 }); var ev = new List<Ev>(); Step(b, 900, q => { if (q.Torps.N > 0 && q.Torps[0].Wet) { wet |= 1 << k; dive = MathF.Min(dive, q.Torps[0].P.Y); } }, ev); if (Count(ev, EvT.TorpHit, 1) > 0) hit++;
        }
        Say($"飞机扔的二十条：打中 {hit}，入水最深扎到 {-dive:0.0} 米"); Ok(wet == (1 << 20) - 1, "有的没入水"); Ok(hit >= 15, $"冲着提前点扔的只中了 {hit}/20"); Ok(dive < -3.5f && dive > -25, $"入水扎到 {-dive:0.0} 米");
        // 直升机扔的自导雷打潜在水下的潜艇
        int sub = 0; for (int k = 0; k < 20; k++) { var b = Own(Lay(s => s.Seed = (uint)k + 1, new At(0, "s_cv", -30000, 0), new At(1, "s_ss", 0, 0, 0, 3))); b.Ships[1].Sub.Depth = b.Ships[1].Plan.Depth = 70; b.Ships[1].Plan.Speed = 3; b.Fac[0].Navy.Homing = 1; b.Torps.Add(new Torp { P = new Vector3(-300, 40, 100), V = new Vector3(20, 0, 0), Def = (short)(b.Db.Torps.Length - 1), Fac = 0, Ship = 0, Tgt = 1 }); var ev = new List<Ev>(); Step(b, 3000, null, ev); if (Count(ev, EvT.TorpHit, 1) > 0) sub++; }
        Say($"直升机扔的自导雷打潜艇：{sub}/20"); Ok(sub is >= 8 and <= 20, $"直升机扔的自导雷只中 {sub}/20");
        // 吊放声呐：吊着才听得见，每四秒响一下，C 是飞机编号；拉起来就停
        {
            var b = Own(Lay(null, new At(0, "s_cv", -30000, 0), new At(1, "s_ss", 0, 0, 0, 3))); var g = b.Ships[1]; g.Sub.Depth = g.Plan.Depth = 60; g.Plan.Speed = 3; Step(b, 30); Ok(!W(b).Knows(b.Ships[0], 1, out _), "三十公里外的潜艇母舰本来不知道"); b.Planes.Add(Bird(b, "s_sh3", 0, 1500, 15, 0, PlaneS.Cruise)); int id = b.Planes[0].Id; Step(b, 300); Ok(!W(b).Knows(b.Ships[0], 1, out _), "没放下声呐就听见了"); b.Planes[0].S = PlaneS.Dip; var ev = new List<Ev>(); int t0 = b.Tick, got = -1; Step(b, 900, q => { if (got < 0 && W(q).Knows(q.Ships[0], 1, out _)) got = q.Tick; }, ev);
            bool know = W(b).Knows(b.Ships[0], 1, out var c); float off = SeaM.Dist(c.X, c.Z, g.X, g.Z); int pings = ev.Count(e => e.T == EvT.Ping), right = ev.Count(e => e.T == EvT.Ping && e.A == 0 && e.C == id), on = ev.Count(e => e.T == EvT.Ping && e.B == 1); Say($"吊放声呐 {(got - t0) * .1f:0} 秒后母舰知道，差 {off:0} 米（报 {c.Err:0}），响了 {pings} 下，{on} 下照着潜艇"); Ok(know && c.Sub && got - t0 >= b.Ships[0].K.CommT * SeaC.HZ && b.Fresh(0, 1), "吊下去以后该听见，知道是潜艇；飞机要过了报信的时间母舰才知道"); Ok(off < 1200 && c.Depth > 10, $"位置差 {off:0} 米，深 {c.Depth:0}"); Ok(pings is >= 21 and <= 24 && right == pings && on > 5, $"九十秒响了 {pings} 下（{right} 下写对了船和飞机，{on} 下写着潜艇）");
            b.Planes[0].S = PlaneS.Cruise; Step(b, 5); ev.Clear(); Step(b, 200, null, ev); Ok(Count(ev, EvT.Ping) == 0 && !b.Fresh(0, 1), "拉起声呐以后还在响、还听得见");
        }
        { var b = Own(Lay(null, new At(0, "s_cv", -30000, 0), new At(1, "s_ss", 0, 0, 0, 3))); var g = b.Ships[1]; g.Sub.Depth = g.Plan.Depth = 60; g.Plan.Speed = 3; b.Planes.Add(Bird(b, "t_buoy", 0, 1200, 300, 0, PlaneS.Cruise)); Step(b, 900); Ok(W(b).Knows(b.Ships[0], 1, out var c) && c.Sub && (c.By & By.Sonar) != 0, "带浮标的固定翼反潜机飞着就能听"); }
    }

    // ---- 真船放真鱼雷，靶船直走不躲：每条中几成。追得上才中得了 ----
    static void FishT()
    {
        SeaDb.Drop(); var S = SeaDb.Get; if (!S.Real) { Say("没有真数据，跳过"); return; }
        foreach (var (me, n0, e0, foe, n1, e1, deep, far, v, lo, hi, what) in new[] { ("za_los", "za", "c8", "zr_kir", "zr", "c8", 60f, 9000f, 15f, .5f, .95f, "Mk 48 线导，九公里"), ("zr_vic", "zr", "c8", "za_spr", "za", "c8", 60f, 7000f, 9f, .45f, .95f, "53-65К 尾流自导，七公里"), ("va_stu", "va", "c6", "vr_kas", "vr", "c6", 60f, 5000f, 14f, 0f, .1f, "二十六节的 Mk 37 追二十七节的驱逐舰"), ("vr_nov", "vr", "c6", "va_knx", "va", "c6", 12f, 3500f, 9f, .15f, .7f, "53-56 直航，三公里半"), ("zb_con", "zb", "c8", "zr_kir", "zr", "c8", 14f, 1300f, 9f, .5f, 1f, "Mk 8 贴近放，照贝尔格拉诺将军号那次"), ("xd_u", "xd", "w2", "xb_kgv", "xb", "w2", 12f, 1500f, 9f, .4f, .9f, "VII 型打战列舰，一千五百米"), ("xj_kag", "xj", "w2", "xu_bal", "xu", "w2", 0f, 7000f, 12f, .05f, .4f, "九三式，七公里") })
        {
            int go = 0, hit = 0; for (uint k = 1; k <= 24; k++)
            {
                var s = new SeaSetup { Map = S.Maps.First(q => q.Base >= 150 && q.Land.Length == 0).Key, Title = "放雷", R = 30000, Wind = default, SwellH = 0, Sky = Sky.Sun, Seed = k }; s.Fleets.Add(new SeaFleet { Nation = n0, Era = e0, Name = "放" }); s.Fleets.Add(new SeaFleet { Nation = n1, Era = e1, Name = "靶" }); s.Fleets[0].Ships.Add(new ShipSetup { Type = me, X = 0, Z = 0, Dir = 1.57f, V = 2 }); s.Fleets[1].Ships.Add(new ShipSetup { Type = foe, X = far, Z = -far * .3f, Dir = 0, V = v }); SeaParts.Stubs = Others.Replace("motion", "none"); var b = Own(new SeaBattle(s)); var u = b.Ships[0];
                foreach (var q in b.Ships) { q.Plan.Act = Act.Hold; q.Way.V = q.Plan.Speed = q.Set.V; q.Plan.Dir = q.P.Dir; q.Plan.Torp = TorpP.Hold; } u.Sub.Depth = u.Plan.Depth = deep; for (int i = 0; i < 1200 && !b.Sys.Sense.Knows(u, 1, out _); i++) Step(b, 1); Step(b, 300); u.Plan.Torp = TorpP.Order; u.Plan.TorpTgt = 1; u.Plan.TorpAt = b.Tick; var ev = new List<Ev>(); Step(b, 7000, null, ev); go += Count(ev, EvT.TorpGo, 0); hit += Count(ev, EvT.TorpHit, 1);
            }
            float p = hit / MathF.Max(1, go); Say($"{what}：放 {go}，中 {hit}（{p:0.00}）"); Ok(go > 10 && p >= lo && p <= hi, $"{what}：每条 {p:0.00}，该在 {lo:0.00}–{hi:0.00}");
        }
    }

    // ---- 浅水 ----
    static void ShalT()
    {
        // 海底三十来米，潜艇贴着底，声呐报的深度又差几米：定深要照海图收浅，不然沉到海底也不响
        foreach (float floor in new[] { 200f, 34f })
        {
            int go = 0, boom = 0; float bed = 0; for (uint k = 1; k <= 12; k++)
            {
                SeaDb.Fake(d => { d.Maps[0].Base = floor; d.Charges[0].Salvo = 8; d.Charges[0].Gap = 2; }); var b = Own(Lay(s => s.Seed = k, new At(0, "s_dd", 0, 0, 0, 8), new At(1, "s_ss", 0, 700, 1.57f, 1))); var u = b.Ships[1]; bed = b.Map.Depth(0, 700); u.Sub.Depth = u.Plan.Depth = MathF.Min(60, bed - 7); u.Plan.Speed = .5f; b.Ships[0].Plan.Speed = 8; b.Ships[0].Plan.Sonar = true; b.Ships[0].K.Skill = 1; var ev = new List<Ev>(); Step(b, 1500, q => { if (W(q).Knows(q.Ships[0], 1, out var c) && SeaM.Dist(c.X, c.Z, q.Ships[0].X, q.Ships[0].Z) > 60) q.Ships[0].Plan.Dir = SeaM.Head(q.Ships[0].X, q.Ships[0].Z, c.X, c.Z); }, ev); go += ev.Where(e => e.T == EvT.ChargeGo).Sum(e => (int)e.F); boom += Count(ev, EvT.ChargeBlow);
            }
            Say($"水深 {bed:0} 米：扔了 {go} 枚，响了 {boom} 枚"); Ok(go > 40 && boom >= go * .97f, $"水深 {bed:0} 米，扔 {go} 枚只响了 {boom} 枚");
        }
    }

    // ---- 只照自己以为的打；人的因素改得动 ----
    static void MenT()
    {
        // 潜艇其实浮着，可是表里以为它在水下：没有自导雷就不该放；反过来也一样。用自导反潜雷看定深跟着“以为”走
        SeaDb.Fake(d => { d.Torps = [.. d.Torps, Tf("t_asw", q => { q.V = 20; q.Run = 9000; q.Homing = true; q.Seek = 1400; q.Turn = .4f; q.Roles = Role.Sub | Role.Ship; q.W = 45; })]; T(d, "s_dd").Torp = "t_asw"; }); foreach (bool under in new[] { true, false })
        {
            var b = Own(Lay(null, new At(0, "s_dd", 0, 0, 0), new At(1, "s_ss", 1800, 0, 0))); b.Fac[0].Navy.Homing = 1; b.Ships[0].K.N.Homing = 1; var u = b.Ships[1]; u.Sub.Depth = u.Plan.Depth = under ? 50 : 0; b.Ships[0].Plan.Sonar = true; b.Ships[0].Plan.Torp = TorpP.Hold; Step(b, 900); if (!W(b).Knows(b.Ships[0], 1, out var c)) { Ok(false, "九十秒还没找到潜艇"); continue; } Ok(c.Sub == under, "表里记的在不在水下"); u.Sub.Depth = under ? 0 : 50; b.Ships[0].Plan.Torp = TorpP.Order; b.Ships[0].Plan.TorpTgt = 1; b.Ships[0].Plan.TorpAt = b.Tick; float set = -1; for (int i = 0; i < 3 && set < 0; i++) { b.Step(); b.Events.Clear(); u.Sub.Depth = under ? 0 : 50; } int wait = 0; while (b.Torps.N == 0 && wait++ < 60) { b.Step(); b.Events.Clear(); } if (b.Torps.N > 0) set = b.Torps[0].Depth; Say($"以为{(under ? "在水下" : "浮着")}：定深 {set:0.0} 米（{wait * .1f:0.0} 秒后放）"); if (under) Ok(set < 0 || set > 20 || b.Of(0, 1).Sub == false, $"以为在水下，定深却是 {set:0.0}"); else Ok(set < 0 || set < 10 || b.Of(0, 1).Sub, $"以为浮着，定深却是 {set:0.0}");
        }
        // people.json 里能写的四个倍数：写得进去，而且真的管用
        foreach (string k in new[] { "TorpErr", "TorpBold", "DropErr", "Watch" }) { var f = typeof(Navy).GetField(k); Ok(f != null && f.FieldType == typeof(float) && (float)f.GetValue(new Navy()) == 1, $"人的因素 {k} 该是初值 1 的倍数"); }
        SeaDb.Fake(_ => { }); float Rate(float err) { int go = 0, hit = 0; for (uint k = 1; k <= 30; k++) { var b = Own(Lay(s => s.Seed = k, new At(0, "s_ss", 0, 0, C.PI / 2), new At(1, "s_bb", 2500, -700, 0, 10))); b.Ships[0].K.N.TorpErr = err; b.Ships[1].Plan.Speed = 10; b.Ships[0].Plan.Torp = TorpP.Hold; Step(b, 100); b.Ships[0].Plan.Torp = TorpP.Order; b.Ships[0].Plan.TorpAt = b.Tick; var ev = new List<Ev>(); Step(b, 2200, null, ev); go += Count(ev, EvT.TorpGo); hit += Count(ev, EvT.TorpHit, 1); } return hit / MathF.Max(1, go); }
        float r1 = Rate(1), r3 = Rate(4); Say($"鱼雷误差一倍时中 {r1:0.00}，四倍时中 {r3:0.00}"); Ok(r1 > r3 * 1.4f, "TorpErr 不管用"); int Bold(float bold) { int go = 0; for (uint k = 1; k <= 12; k++) { var b = Own(Lay(s => s.Seed = k, new At(0, "s_dd", 0, 0, 0, 10), new At(1, "s_dd", 3800, 400, 0, 10))); b.Ships[0].K.N.TorpBold = bold; foreach (var s in b.Ships) s.Plan.Speed = 10; b.Ships[0].Plan.Torp = TorpP.Free; b.Ships[1].Plan.Torp = TorpP.Hold; var ev = new List<Ev>(); Step(b, 600, null, ev); go += Count(ev, EvT.TorpGo, 0); } return go; }
        int tame = Bold(4), wild = Bold(.2f); Say($"门槛高四倍放了 {tame} 条，低到两成放了 {wild} 条"); Ok(wild > tame, "TorpBold 不管用"); { var b = Lay(null, new At(0, "s_bb", 0, 0), new At(1, "s_bb", 9000, 0)); float a = SeaWatch.WakeP(b.Ships[0], true, 5000); b.Ships[0].K.N.Watch = .5f; Near(SeaWatch.WakeP(b.Ships[0], true, 5000), a * .5f, .001f, "Watch 减半"); b.Ships[0].K.N.Watch = 9; Ok(SeaWatch.WakeP(b.Ships[0], true, 5000) < 1, "再好的瞭望也有看漏的"); }
    }

    // ---- 稀奇古怪的开局：八方混年代、没风、极小极大的场子、没有人没有炮没有管子的船、早就沉了的船 ----
    static void OddT()
    {
        SeaDb.Drop(); if (!SeaDb.Get.Real) { Say("没有真数据，跳过"); return; }
        string mix = SeaField.Big(8, 64, "bz", "rr", "dis", "nap", "in", "ww", "w2", "c8"), subs = "xu:w2=xu_gat*3+xu_fle*3,xd:w2=xd_u*4+xd_z*2,va:c6=va_knx*2+va_stu*2,vr:c6=vr_kas*2+vr_nov*2,wd:ww=wd_u*4+wd_v*3,xj:w2=xj_i*3+xj_kag*3,zr:c8=zr_kil*2+zr_uda,gk:gp=gk_tri*8"; var land = SeaDb.Get.Maps.First(q => q.Land.Length > 2).Key;
        foreach (var (what, sides, r, map, calm) in new[] { ("八方八个年代", mix, 0f, (string)null, true), ("八方带潜艇", subs, 0f, null, true), ("半径八百米", subs, 800f, null, true), ("半径一百五十公里", subs, 150000f, null, false), ("有岛的图", subs, 0f, land, false) })
        {
            var o = SeaField.Opt(sides, map, 5); if (r > 0) o.Sep = MathF.Max(120, r * .6f); var set = SeaSkirmish.Build(o); if (calm) { set.Wind = default; set.SwellH = 0; } if (r > 0) { float k = r / MathF.Max(1, set.R) * .9f; set.R = r; if (k < 1) foreach (var f in set.Fleets) foreach (var q in f.Ships) { q.X *= k; q.Z *= k; } }
            var b = new SeaBattle(set); var rn = new Rand(3, 0, 0, Use.SeaTorp); for (int i = 0; i < b.Ships.Length; i += 5) { var s = b.Ships[i]; switch (i / 5 % 4) { case 0: s.Men.Fit = 0; break; case 1: foreach (ref var m in s.Mounts) { m.S = MState.Out; m.Left = 0; } break; case 2: s.W.Power = s.W.Engine = 0; break; default: s.K.Sensors = []; break; } }
            foreach (var s in b.Ships) { s.Plan.Torp = TorpP.Free; s.Plan.Sonar = s.Plan.Radar = s.Plan.Smoke = s.Plan.Lay = true; if (s.T.Sub) s.Plan.Depth = (s.Id % 3) * 30; } int bad = 0, steps = 0; string first = null; var lay = b.Mines.N; for (int i = 0; i < 1500 && !b.Over; i++) { foreach (var s in b.Ships) { s.Plan.Smoke = s.Plan.Lay = s.Plan.Sonar = true; if (i % 97 == 0) s.Plan.Torp = TorpP.Free; } b.Step(); b.Events.Clear(); steps++; if (i % 50 != 0) continue; foreach (ref var c in b.Know.AsSpan()) if (c.At >= 0 && !float.IsFinite(c.X + c.Z + c.V + c.Dir + c.Err + c.Depth)) { bad++; first ??= "接触"; } foreach (ref var q in b.Torps.Span) if (!float.IsFinite(q.P.X + q.P.Y + q.P.Z + q.Dir)) { bad++; first ??= "鱼雷"; } foreach (ref var q in b.Charges.Span) if (!float.IsFinite(q.P.X + q.P.Y + q.P.Z)) { bad++; first ??= "深弹"; } foreach (ref var q in b.Clouds.Span) if (!float.IsFinite(q.P.X + q.P.Y + q.P.Z + q.R + q.Den)) { bad++; first ??= "烟"; } foreach (var s in b.Ships) if (!float.IsFinite(s.Loud + s.Sub.Depth + s.Sub.Battery + s.Eye.High)) { bad++; first ??= s.T.Key; } }
            Say($"{what}：{b.Ships.Length} 条船，半径 {b.R:0}，跑了 {steps} 步，放雷 {b.Ships.Sum(s => s.Tally.TorpGo)}，水雷 {b.Mines.N}，烟 {b.Clouds.N}"); Ok(steps > 20 && bad == 0, $"{what}：{bad} 处坏数，头一处是{first}");
        }
        // 全场只有一方看得见对方、对方全沉了：表和雷都不出错
        { SeaDb.Fake(_ => { }); var b = Own(Lay(null, new At(0, "s_dd", 0, 0), new At(1, "s_ss", 1500, 0), new At(2, "s_dd", 0, 2500), new At(3, "s_tri", 900, 900))); Step(b, 100); b.Torps.Add(Fish(b, 0, 1, 40, 0, 1.57f)); foreach (int i in new[] { 1, 2, 3 }) b.Ships[i].S = SState.Sunk; int was = b.Ships[0].Tally.TorpGo; Step(b, 1200); Ok(!b.Ships[1].Here && b.Ships[0].Tally.TorpGo == was && b.Torps.Span.ToArray().All(q => float.IsFinite(q.P.X)), $"目标全沉了以后出错：在 {b.Ships[1].Here}，雷 {b.Torps.N}，沉了以后又放了 {b.Ships[0].Tally.TorpGo - was}"); }
        // 帆船桨船、一战以前的鱼雷艇都放不出烟幕
        { SeaDb.Drop(); var b = SeaField.Make("jp:bx=" + SeaDb.Get.ShipsOf("jp", "bx").First(q => q.Small && q.Prop >= Prop.Steam).Key + "*2,xu:w2=xu_fle*2,gb:nap=" + SeaDb.Get.ShipsOf("gb", "nap").First().Key + "*2"); Ok(b.Ships.All(s => s.CanSmoke == (s.T.Key == "xu_fle")), "烟幕：只有弗莱彻级该放得出"); }
    }

    // ---- 有岛的图：两两看不看得见要对着地形查，八方二百条每步也得在预算里 ----
    static void LandT()
    {
        SeaDb.Drop(); var L = SeaDb.Get.Maps.Where(q => q.Land.Length > 2).ToArray(); if (L.Length == 0) { Say("没有带岛的真海图，跳过"); return; }
        foreach (var m in L.OrderByDescending(q => q.Land.Length).ThenBy(q => q.I).Take(2)) foreach (var (nm, sides) in new[] { ("二战", SeaField.Big(8, 200, "w2")), ("混年代", SeaField.Big(8, 200, "bz", "rr", "dis", "nap", "in", "ww", "w2", "c8")) })
        {
            SeaParts.Stubs = "motion,guns,harm"; var b = SeaField.Make(sides, m.Key, seed: 3); for (int i = 0; i < 160; i++) { b.Step(); b.Events.Clear(); } Action<int> one = q => { var s = b.Ships[q]; if (s.Alive && b.Due(q, 10)) ((SeaWatch)b.Sys.Sense).Probe(s); }; var ms = new List<double>(); for (int i = 0; i < 300; i++) { b.Step(); b.Events.Clear(); long t = Stopwatch.GetTimestamp(); b.Par(b.Ships.Length, one); ms.Add((Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency); }
            var solo = new List<double>(); for (int i = 0; i < 100; i++) { b.Step(); b.Events.Clear(); long t = Stopwatch.GetTimestamp(); for (int q = 0; q < b.Ships.Length; q++) one(q); solo.Add((Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency); } double mid = Low(ms), top = ms[285]; Say($"{m.Name}（{m.Land.Length} 块地，半径 {b.R:0}）{nm} {b.Ships.Length} 条：观察 {mid:0.000} 毫秒（一个线程做完 {Low(solo):0.000}），二十步里最慢的一步 {top:0.000}"); Ok(mid < .4, $"{m.Name} {nm}：观察每步 {mid:0.000} 毫秒，超过 .4");
        }
    }
}
