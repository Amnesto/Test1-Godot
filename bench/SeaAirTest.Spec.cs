using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 规格 rules_cold.md 16 的公式几条，一条一条直接问公式：打导弹的把握（7.3）、反应时间（5.3）、骗得走几成（6.3 用一万次随机核对）
public static partial class SeaAirTest
{
    static void SpecT()
    {
        // 7.3 的七个数，网页版满雷达时的值；这里资料换成了真的命中率、耐打程度，所以给一个范围，差得多的写明为什么
        foreach (var (ship, era, sam, foe, y, want) in new[] { ("za_tic", "c8", "sm2", "p500", 90f, .30f), ("za_tic", "c8", "sm2", "mos", 20, .25f), ("za_tic", "c8", "sm2", "exo", 3, .14f), ("zb_shf", "c8", "dart", "exo", 12, .05f), ("zb_brd", "c8", "wolf", "exo", 3, .36f), ("va_lea", "c6", "ter", "styx", 150, .18f), ("va_ada", "c6", "tar", "styx", 150, .20f), ("zr_kir", "c8", "s300", "hpn", 20, .12f) })
        {
            SeaParts.Stubs = ""; var db = SeaDb.Get; if (!db.Ship.ContainsKey(ship) || !db.Msl.ContainsKey(sam) || !db.Msl.ContainsKey(foe)) { Ok(false, $"没有 {ship} {sam} {foe}"); continue; } var b = Lay(era, null, new At(0, ship, 0, 0), new At(1, ship, 0, 50000)); var sk = Sk(b); var d = db.Msl[sam]; var t = db.Msl[foe]; var q = new Msl { Def = (short)d.Id, Fac = 0, Ship = 0, Mount = 0 }; var f = new SeaSky.Fl { Msl = true, Def = (short)t.Id, Fac = 1, Hp = t.Hp, P = new Vector3(0, y, 5000), V = new Vector3(0, 0, -t.V) }; float p = sk.KillP(q, d, f), all = p * d.Reli; Say($"{d.Name} 打 {y:0} 米高的{t.Name}：近炸时 {p:0.00}，乘上可靠 {all:0.00}（网页 {want:0.00}）  资料 打高 {d.Pk:0.00} 打低 {d.PkLow:0.00} 最低 {d.FloorY:0} 对方耐打 {t.Hp:0.0}"); Ok(all > want * .45f && all < want * 2.2f + .05f, $"{sam} 打 {foe} {all:0.00}，网页 {want:0.00}");
        }
        // 5.3：网页版一秒当两秒，规格里的数要乘二才是真的秒数；网页版一国一个数，这里各种弹按自己的快慢（宙斯盾七秒，海标枪、奥萨十几秒，红旗 61 将近半分钟），所以只要求同一个量级
        foreach (var (ship, era, want) in new[] { ("za_tic", "c8", 7.6f), ("zb_shf", "c8", 8), ("zr_sla", "c8", 9.4f), ("zc_jd", "c8", 12.4f), ("va_ada", "c6", 15), ("vr_kas", "c6", 20) })
        {
            var db = SeaDb.Get; if (!db.Ship.ContainsKey(ship)) { Say("没有 " + ship); continue; } SeaParts.Stubs = ""; var b = Lay(era, null, new At(0, ship, 0, 0), new At(1, ship, 0, 50000)); var s = b.Ships[0]; foreach (var g in s.T.Sam) { var d = db.Msl[g.Key]; float r = SeaSky.React(s, d); Say($"{s.K.N.Name}{(era == "c6" ? "六十年代" : "八十年代")} {s.T.Name} {d.Name}：看见到开火 {r:0.0} 秒（网页折成真时间 {want:0.0}）"); Ok(r > want * .5f && r < want * 2.5f, $"{ship} {g.Key} 反应 {r:0.0} 秒，网页 {want:0.0}"); }
        }
        // 6.3：放箔条的把握也算在里面，一万次
        foreach (var (msl, ship, era, want) in new[] { ("styx", "va_lea", "c6", .81f), ("styx", "vn_p4", "c6", 0), ("hpn", "zr_sov", "c8", .34f), ("p500", "za_tic", "c8", .75f), ("exo", "zb_shf", "c8", .45f) })
        {
            var db = SeaDb.Get; if (!db.Ship.ContainsKey(ship)) { Say("没有 " + ship); continue; } SeaParts.Stubs = ""; var b = Lay(era, null, new At(0, ship, 0, 0), new At(1, ship, 0, 50000)); var s = b.Ships[0]; s.Eye.RadarOn = true; s.W.Power = 1; var sk = Sk(b); var d = db.Msl[msl]; float el = MathF.Min(1, s.K.N.Ecm); int yes = 0; for (int i = 0; i < 10000; i++) { var r = new Rand(9, i, 0, Use.SeaJam); bool chaff = s.ChaffLeft > 0 && r.P(.62f + .33f * el); if (r.P(sk.FoolP(d, s, chaff))) yes++; } float p = yes / 1e4f; Say($"{d.Name} 被{s.T.Name}骗走 {p:0.000}（网页 {want:0.00}）"); Ok(MathF.Abs(p - want) < .08f, $"{msl} 被 {ship} 骗走 {p:0.00}，规格 {want:0.00}");
        }
    }
}
