using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;
using Contact = Era.Sim.Sea.Contact;

namespace Era.Bench;

// 真资料的一组：每个年代挑几对真船，量各种手段多远能发现，和书上写的比；再把五百多种船都放下去扫一遍，查坏数
public static partial class SeaUnderTest
{
    // 看的船在正中，三十六条一样的目标围成一圈，一条比一条远 step 米。返回眼睛、雷达各看到多远的那一条
    static void Ring(string me, string n0, string e0, string foe, string n1, string e1, float step, float hour, Sky sky, out float eye, out float rad, out float esm, out SeaBattle b)
    {
        var s = new SeaSetup { Map = SeaDb.Get.Maps.First(q => q.Base >= 150 && q.Land.Length == 0).Key, Title = "看多远", R = 90000, Wind = default, SwellH = 0, Sky = sky, Hour = hour, Seed = 11 }; string Era(string n, string e) => SeaDb.Get.Navies.Any(q => q.Nat == n && q.Era == e) ? e : SeaDb.Get.Navies.First(q => q.Nat == n).Era; s.Fleets.Add(new SeaFleet { Nation = n0, Era = Era(n0, e0), Name = "看" }); s.Fleets.Add(new SeaFleet { Nation = n1, Era = Era(n1, e1), Name = "被看" }); s.Fleets[0].Ships.Add(new ShipSetup { Type = me, X = 0, Z = 0 });
        for (int i = 0; i < 36; i++) { float a = i * .1745f, d = step * (i + 1); s.Fleets[1].Ships.Add(new ShipSetup { Type = foe, X = MathF.Sin(a) * d, Z = MathF.Cos(a) * d, Dir = a + 1.57f }); }
        SeaParts.Stubs = Others.Replace("motion", "none"); b = Own(new SeaBattle(s)); foreach (var q in b.Ships) { q.Plan.Act = Act.Hold; q.Plan.Fly = false; q.Plan.Radar = true; } Step(b, 80); eye = rad = esm = 0; var w = W(b); for (int i = 1; i < b.Ships.Length; i++) { if (!w.Knows(b.Ships[0], i, out var c) || !b.Fresh(c)) continue; float d = step * i; if ((c.By & By.Eye) != 0) eye = MathF.Max(eye, d); if ((c.By & By.Radar) != 0) rad = MathF.Max(rad, d); if ((c.By & By.Esm) != 0) esm = MathF.Max(esm, d); }
    }

    static void RealT()
    {
        SeaDb.Drop(); var R = SeaDb.Get; if (!R.Real) { Say("没有真数据，跳过"); return; }
        // 眼睛：晴天，能见度四十公里。桅顶看帆船十几海里，战列舰互相二三十公里，一条小艇几公里（都是当年航海书和战报里常见的数）
        foreach (var (me, n0, e0, foe, n1, e1, lo, hi, what) in new[] { ("gk_tri", "gk", "gp", "pe_tri", "pe", "gp", 5f, 18f, "三列桨船看三列桨船，桅放倒"), ("s74", "gb", "nap", "s74", "fr", "nap", 15f, 36f, "七十四炮舰看七十四炮舰，十几海里"), ("us_mon", "us", "ic", "cs_vir", "cs", "ic", 4f, 24f, "莫尼特看弗吉尼亚"), ("jp_mat", "jp", "bx", "qg_din", "qg", "bx", 14f, 34f, "松岛看定远（煤烟更早）"), ("wb_li", "wb", "ww", "wd_der", "wd", "ww", 18f, 42f, "狮号看德弗林格"), ("xb_hoo", "xb", "w2", "xd_bis", "xd", "w2", 22f, 45f, "胡德看俾斯麦，二十多到四十公里"), ("xu_fle", "xu", "w2", "xj_kag", "xj", "w2", 14f, 32f, "弗莱彻看阳炎"), ("xu_bal", "xu", "w2", "xu_pt", "xj", "w2", 4f, 22f, "巡洋舰看鱼雷艇"), ("za_tic", "za", "c8", "zr_kir", "zr", "c8", 25f, 48f, "提康德罗加看基洛夫") })
        {
            Ring(me, n0, e0, foe, n1, e1, 1500, 11, Sky.Sun, out float eye, out float rad, out float esm, out var b); float see = W(b).See(b.Ships[0], b.Ships[8]) / 1000; Ring(me, n0, e0, foe, n1, e1, 700, 0, Sky.Clear, out float ne, out float nr, out _, out var nb); float dark = W(nb).See(nb.Ships[0], nb.Ships[8]) / 1000;
            Say($"{what}：正横 {see:0.0} 公里（八秒内扫到 {eye / 1000:0.0}），雷达 {rad / 1000:0.0}，侧向 {esm / 1000:0.0}；无月夜 {dark:0.0} 公里"); Ok(see >= lo && see <= hi, $"{what}：{see:0.0} 公里，该在 {lo:0}–{hi:0}"); Ok(dark < see * .6f, $"{what}：夜里 {dark:0.0} 公里，不该这么远");
        }
        // 雷达：大对大、大对小艇、小艇对大（rules_cold.md 16 第 4 条的真值版：海平线说了算，不再是缩过的 36、18.7、24.5 公里）；二战头几年的雷达还不到海平线
        foreach (var (me, n0, e0, foe, n1, e1, lo, hi, what) in new[] { ("za_tic", "za", "c8", "zr_kir", "zr", "c8", 36f, 62f, "提康德罗加看基洛夫"), ("za_tic", "za", "c8", "zr_osa", "zr", "c8", 18f, 42f, "提康德罗加看黄蜂级"), ("zr_osa", "zr", "c8", "za_tic", "za", "c8", 22f, 46f, "黄蜂级看提康德罗加"), ("xu_iow", "xu", "w2", "xj_yam", "xj", "w2", 30f, 52f, "衣阿华看大和（SG 约四十公里）"), ("xu_fle", "xu", "w2", "xj_kag", "xj", "w2", 16f, 36f, "弗莱彻看阳炎（SG 对驱逐舰约二三十公里）"), ("xd_bis", "xd", "w2", "xb_hoo", "xb", "w2", 18f, 32f, "俾斯麦看胡德（FuMO 23 约二十五公里）") })
        { Ring(me, n0, e0, foe, n1, e1, 2000, 0, Sky.Clear, out _, out float rad, out _, out var b); float hz = SeaM.Horizon(b.Ships[0].Eye.RadarHigh, b.Ships[1].H.Top, true); Say($"雷达 {what}：{rad / 1000:0} 公里，海平线 {hz / 1000:0}"); Ok(rad >= lo * 1000 && rad <= hi * 1000 && rad <= hz + 2000, $"{what}：雷达 {rad / 1000:0} 公里，该在 {lo:0}–{hi:0}"); }
        // 耳朵：真船真声呐。潜艇都在水下五十米（温跃层以上）
        foreach (var (me, n0, e0, foe, n1, e1, vm, vf, ping, lo, hi, what) in new[] { ("xb_jk", "xb", "w2", "xd_u", "xd", "w2", .4f, .4f, true, 1.2f, 2.6f, "阿斯迪克抓 VII 型，一千三到两千五百米"), ("xu_fle", "xu", "w2", "xj_i", "xj", "w2", .4f, .4f, true, 1.5f, 3.2f, "QGA 抓伊号"), ("xj_kag", "xj", "w2", "xu_gat", "xu", "w2", .4f, .4f, true, .8f, 2.2f, "九三式探信仪抓小鲨鱼级"), ("va_knx", "va", "c6", "vr_nov", "vr", "c6", .5f, .9f, true, 9f, 22f, "SQS-26 抓十一月级，直接路径十几公里"), ("za_los", "za", "c8", "zr_vic", "zr", "c8", .2f, .5f, false, 4f, 60f, "洛杉矶级听维克托 III"), ("zr_vic", "zr", "c8", "za_los", "za", "c8", .2f, .3f, false, .3f, 6f, "维克托 III 听洛杉矶级"), ("za_los", "za", "c8", "vr_nov", "zr", "c8", .2f, .9f, false, 8f, 130f, "洛杉矶级听全速的十一月级"), ("xd_u", "xd", "w2", "xb_kgv", "xb", "w2", .3f, .8f, false, 8f, 40f, "VII 型的群听音器听战列舰") })
        {
            Ring(me, n0, e0, foe, n1, e1, 2000, 11, Sky.Sun, out _, out _, out _, out var b); var s = b.Ships[0]; var o = b.Ships[5]; if (s.T.Sub) s.Sub.Depth = s.Plan.Depth = 50; if (o.T.Sub) o.Sub.Depth = o.Plan.Depth = 50; s.Plan.Sonar = ping; float V(SeaShip q) => (q.T.Sub ? q.T.KtSub : q.T.Kt) * SeaC.Knot; for (int i = 0; i < 12; i++) { s.Plan.Speed = s.Way.V = vm * V(s); o.Plan.Speed = o.Way.V = vf * V(o); Step(b, 1); } W(b).EarRange(s, o, out float pas, out float act); float far = MathF.Max(pas, act) / 1000; Say($"{what}：听 {pas / 1000:0.0} 公里，回声 {act / 1000:0.0}；噪声 {o.Loud:0.00}"); Ok(far >= lo && far <= hi, $"{what}：{far:0.0} 公里，该在 {lo:0.0}–{hi:0.0}");
        }
        // 第 15 条：声呐一丢，全队那张表马上不算新鲜
        { Ring("va_knx", "va", "c6", "vr_nov", "vr", "c6", 9000, 11, Sky.Sun, out _, out _, out _, out var b); var s = b.Ships[0]; var u = b.Ships[1]; u.Sub.Depth = u.Plan.Depth = 100; s.Plan.Sonar = true; s.Way.V = s.Plan.Speed = 8; Move(b, 1, 0, 5000); Step(b, 900); bool had = b.Fresh(0, 1); int at = b.Of(0, 1).At; Move(b, 1, 0, 60000); Step(b, 31); Ok(had && !b.Fresh(0, 1) && b.Of(0, 1).At <= at + 10, $"潜艇脱离声呐以后，全队的表还是新鲜的（{had}，{b.Tick - b.Of(0, 1).At} 步前）"); }
        // 每一种船都下水扫一遍，查坏数：高低、侧影、雷达回波、噪声
        int bad = 0, seen = 0; var types = R.Ships.Where(q => !q.Fixed).ToArray(); var nv = R.Navies[0]; for (int k = 0; k < types.Length; k += 60)
        {
            var s = new SeaSetup { Map = R.Maps.First(q => q.Base >= 150 && q.Land.Length == 0).Key, Title = "下水", R = 90000, Wind = new Vector3(5, 0, 3), SwellH = 1, Sky = Sky.Sun, Seed = 4 }; for (int f = 0; f < 2; f++) s.Fleets.Add(new SeaFleet { Nation = nv.Nat, Era = nv.Era, Name = "第" + f }); for (int i = k; i < Math.Min(types.Length, k + 60); i++) s.Fleets[i & 1].Ships.Add(new ShipSetup { Type = types[i].Key, X = (i - k) % 8 * 1500 - 5000, Z = (i - k) / 8 * 1500 - 5000 });
            SeaParts.Stubs = Others.Replace("motion", "none"); var b = Own(new SeaBattle(s)); foreach (var q in b.Ships) { q.Plan.Act = Act.Hold; q.Plan.Fly = false; q.Plan.Radar = q.Plan.Sonar = true; q.Plan.Speed = 5; } Step(b, 40); foreach (var q in b.Ships) { bool ok = float.IsFinite(q.Eye.High + q.Eye.RadarHigh + q.Eye.Size + q.Eye.Rcs + q.Loud) && q.Eye.High > 0 && q.Eye.High < 80 && q.Eye.Size > 0 && q.Eye.Rcs > 0 && q.Loud >= 0; if (!ok) { bad++; if (bad < 6) Say($"{q.T.Key}：眼高 {q.Eye.High} 天线 {q.Eye.RadarHigh} 侧影 {q.Eye.Size} 回波 {q.Eye.Rcs} 噪声 {q.Loud}"); } } foreach (ref var c in b.Know.AsSpan()) { if (c.At < 0) continue; seen++; if (!float.IsFinite(c.X + c.Z + c.V + c.Dir + c.Err)) bad++; }
        }
        Say($"{types.Length} 种船下水，{seen} 条接触"); Ok(bad == 0, $"{bad} 处坏数"); Ok(seen >= types.Length, "挨得这么近，每条都该被看见");
    }
}
