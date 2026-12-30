using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class GunTest
{
    static void BigCases()
    {
        static Battle Duel(string kind, float distance, int men = 0)
        {
            var b = VehTest.Mk("阿拉曼", 7, new VehTest.Who(kind, 0, 450, 150, 0, men),
                new VehTest.Who("pe_arc", 1, 450, 150 + distance, C.PI, 120, Form.Line));
            b.Units[1].Will = false; return b;
        }
        var kinds = GameDb.Get.Kinds.Where(k => !k.Modern && k.Big != BigK.No).ToArray();
        var failed = new System.Collections.Generic.List<string>();
        foreach (var k in kinds)
        {
            var b = Duel(k.Id, 180); var u = b.Units[0];
            var form = Order.Of(Ord.Form); form.Form = Form.Column;
            bool ok = u.Brain is BigBrain && b.Cmd(u, form) && b.Cmd(u, Order.Move(u.X, u.Z + 42, true));
            RunFor(b, 8);
            if (!ok || u.Z < 160 || !Enumerable.Range(u.O, u.N0).All(i =>
                float.IsFinite(b.M.X[i] + b.M.Z[i]) && b.M.Mnt[i] == (k.Big == BigK.Elephant ? Mount.Elephant : Mount.Chariot)))
                failed.Add(k.Id);
        }
        Check(failed.Count == 0, $"战象和战车变阵、前进 {kinds.Length - failed.Count}/{kinds.Length} 种" +
            (failed.Count > 0 ? $"，未通过 {string.Join(",", failed)}" : ""));
        foreach (bool familiar in new[] { false, true })
        {
            var b = VehTest.Mk("阿拉曼", 7, new VehTest.Who("fr_cuir", 0, 450, 150, 0, 24, Form.Line),
                new VehTest.Who("se_ele", familiar ? 0 : 1, 450, 175, C.PI, 4),
                new VehTest.Who("se_ele", 1, 450, 185, C.PI, 4));
            foreach (var unit in b.Units) unit.Will = false;
            var u = b.Units[0];
            RunFor(b, 2);
            Check((u.Ledger[(int)Why.Ele] > 0) != familiar, familiar ? "本军养象，战马不惊" : "本军没有象，近处敌象让战马受惊");
        }
        foreach (var (kind, d, shots) in new[] { ("se_ele", 60, 2), ("ca_ele", 29, 1), ("qn_ch", 88, 1) })
        {
            var b = Duel(kind, d); var u = b.Units[0]; int n = 0, peak = 0;
            for (int t = 0; t < 8 * C.HZ; t++)
            {
                b.Step(); n += u.Out.Shots.Count;
                peak = Math.Max(peak, u.Out.Shots.Count(q => q.Man == u.O));
                b.Events.Clear();
            }
            Check(u.Brain is BigBrain && n >= u.N0 && peak == shots && (u.K.Jn == 0 || b.M.Mag[u.O] < u.K.Jn),
                $"{kind} 车上或象背射击 {n} 发，单次 {peak} 发");
        }
        foreach (var kind in new[] { "se_ele", "pe_ch", "ht_ch" })
        {
            var b = Duel(kind, 52); var u = b.Units[0]; var e = b.Units[1]; int blows = 0, shots = 0;
            float far = u.Z; bool turned = false; b.Cmd(u, Order.Attack(e.Id, true));
            for (int t = 0; t < C.HZ * 32; t++)
            {
                b.Step(); blows += u.Out.Blows.Count; if (u.Speed > 2.3f) shots += u.Out.Shots.Count;
                far = MathF.Max(far, u.Z); if (far > 220 && u.Z < far - 10) turned = true;
                b.Events.Clear();
            }
            Check(shots == 0 && e.Ledger[(int)Why.Charge] > 0 && (u.Big == BigK.Elephant ? blows > 0 && e.N < e.N0 : far > 220 && turned),
                $"{kind} 冲阵最远 {far - 150:0} 米，折返 {turned}，近战 {blows} 次，对方减员 {e.N0 - e.N}，疾驰射击 {shots} 发");
        }
        {
            // 通过物理层通知脑子的入口注入重伤，最后一头象离队以后也必须继续跑。
            var b = Duel("se_ele", 90, 1); var u = b.Units[0]; int i = u.O;
            b.M.Hp[i] = .01f; u.Morale = 45;
            u.Brain.OnHurt(i, Outcome.Wounded, Cause.Arrow);
            float x = b.M.X[i], z = b.M.Z[i]; for (int t = 0; t < C.HZ * 5; t++) b.Step();
            Check(b.M.Alive[i] == 2 && u.N == 0 && !u.Here && M0.Hyp(x - b.M.X[i], z - b.M.Z[i]) > 2 && u.Ledger[(int)Why.Mad] > 0,
                "最后一头象发狂后仍在场活动，脱离原队计数");
            b.Hurt(i, Outcome.Dead, Cause.Forced, -1, -1, 255, x, z);
            Check(u.N == 0 && b.M.Alive[i] == 0, "疯象被制止后不会重复扣人");
        }
        ChariotCases();
    }

    static void ChariotCases()
    {
        static Battle Pair(string a, string b) => VehTest.Mk("新奥尔良", 1020,
            new VehTest.Who(a, 0, -100, 60, C.PI, Form: Form.Line),
            new VehTest.Who(b, 1, -100, -60, 0, Form: Form.Line));

        // 步兵来追。看每辆车有没有真正驶离，不能只看编队中心是否后撤。
        {
            var b = Pair("ht_mes", "eg_ch"); var e = b.Units[0]; var u = b.Units[1];
            b.Cmd(e, Order.Attack(u.Id, true, true)); int arrows = 0;
            RunFor(b, 35, () =>
            {
                if (u.Speed > 1 && MathF.Cos(u.Dir) < 0) arrows += u.Out.Shots.Count;
            });
            int away = Enumerable.Range(u.O, u.N0).Count(i => b.M.Alive[i] == 1 && b.M.Z[i] < -80);
            Check(away >= u.N0 / 2 && arrows > 0 && u.Engaged <= 0,
                $"战车掉头拉开距离，{away}/{u.N0} 辆退过 20 米，背向追兵射出 {arrows} 箭");
        }
        foreach (var id in new[] { "ht_ch", "pe_ch" })
        {
            var b = Pair(id, "eg_spr"); var u = b.Units[0]; var e = b.Units[1];
            b.Cmd(u, Order.Attack(e.Id, true, true)); RunFor(b, 19);
            bool recoil = u.Ledger[(int)Why.Square] > 0;
            Check(u.K.Scy ? !recoil && e.Ledger[(int)Why.Charge] > 0 :
                recoil && !u.Charge && u.Order.T == Ord.Move && e.Ledger[(int)Why.Charge] == 0,
                $"{id} 遇站稳的矛阵，{(recoil ? "勒马退开" : "刀轮冲阵")}");
        }
        {
            // 一人一车，车从正前方掠过身侧。记录同一个步兵的首击，不把整队里不同人的动作相减。
            static int FirstBlow(float speed)
            {
                var b = VehTest.Mk("阿拉曼", 7, new VehTest.Who("ht_ch", 0, 450, 150, 0, 1, Form.Line),
                    new VehTest.Who("eg_khp", 1, 451.55f, 152.2f, C.PI, 1, Form.Line));
                var u = b.Units[0]; var e = b.Units[1]; var m = b.M;
                m.Foe[e.O] = u.O; m.V[u.O] = m.Vz[u.O] = speed;
                if (speed > 0) b.Cmd(u, Order.Move(450, 210, true));
                for (int i = 1; i <= C.HZ; i++) { b.Step(); if (e.Out.Blows.Count > 0) return i; }
                return -1;
            }
            int parked = FirstBlow(0), moving = FirstBlow(3);
            Check(parked == 1 && moving >= 9, $"步兵对停下和行进中的战车分别在第 {parked} / {moving} 刻出手");
        }
    }
}
