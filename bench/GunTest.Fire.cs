using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Who = Era.Bench.VehTest.Who;

namespace Era.Bench;

public static partial class GunTest
{
    // 靶队按实际队形展开，保持原地，避免溃退和还击把炮的散布测歪。
    sealed class Stand(Battle b, Unit u) : Brain(b, u)
    {
        public override void Deploy() { }
        public override bool Cmd(in Order o) => false;
        public override void Think() { }
    }

    static Battle Range(string id, float d, Form f = Form.Line, int men = 24, float mid = 150)
    {
        float x = d > 1100 ? -d * .3535534f : 450, z = d > 1100 ? x : mid - d / 2;
        float dir = d > 1100 ? C.PI * .25f : 0;
        var b = VehTest.Mk("阿拉曼", 23, new Who(id, 0, x, z, dir, men),
            new Who("fr_line", 1, x + d * MathF.Sin(dir), z + d * MathF.Cos(dir), dir + C.PI, 216, f));
        var e = b.Units[1]; e.Brain = new Stand(b, e);
        return b;
    }

    static void RunFor(Battle b, float seconds, Action step = null)
    {
        for (int i = 0; i < (int)(seconds * C.HZ); i++)
        {
            b.Events.Clear();
            b.Step();
            step?.Invoke();
        }
    }

    // 初始库存不足一次点射。机枪应能打完整带、换带、再开火，炮和自动榴弹发射器只够第一轮。
    static void MgCases()
    {
        const float stock = .1f;
        foreach (var id in new[] { "qg_gat", "xb_vic", "vn_zpu" })
        {
            // 近距离 ZPU 会在换带前扫光射界内的靶子。格林炮射程只有 340 米，单独设近靶。
            var b = Range(id, id == "qg_gat" ? 250 : 400, Form.Column, men: 6);
            var u = b.Units[0]; var a = (u.Brain as SquadBrain)?.Piece;
            var f = b.Ph.GunOf(u.K); var w = f.Main;
            u.Ammo = stock; if (a != null) a.Rounds = stock;
            var times = new List<float>(); int shots = 0; bool ok = f.InfiniteBelts;
            RunFor(b, 90, () =>
            {
                ok &= !u.Spent && u.Ammo == stock && (a == null || a.Rounds == stock);
                shots += u.Out.Shots.Count(q => q.Ammo == w.Ammo.Id);
                foreach (var e in u.Out.Evs)
                {
                    if (e.T != EvT.Shot || e.C != w.Ammo.Id) continue;
                    times.Add(b.T);
                    if (a != null) ok &= a.Hot == times.Count;
                    if (times.Count % w.MagN == 0) ok &= u.Guns[0].Tm >= w.Reload;
                }
            });
            float gap = times.Count > w.MagN ? times[w.MagN] - times[w.MagN - 1] : 0;
            Check(ok && gap >= w.Reload && shots > w.MagN * w.Per,
                $"{id} 库存 {stock} → {u.Ammo}，{times.Count} 梭 {shots} 发，打完 {w.MagN} 梭后间隔 {gap:0.00} 秒");
        }
        foreach (var id in new[] { "fr_art", "vb_bof", "za_mk19", "zr_ags" })
        {
            var b = Range(id, 250, Form.Column, men: 6);
            var u = b.Units[0]; var a = (u.Brain as SquadBrain)?.Piece;
            var f = b.Ph.GunOf(u.K);
            u.Ammo = stock; if (a != null) a.Rounds = stock;
            int fired = 0, shots = 0;
            RunFor(b, 60, () =>
            {
                fired += u.Out.Evs.Count(e => e.T == EvT.Gun || e.T == EvT.Shot && e.C == f.Main.Ammo.Id);
                shots += u.Out.Shots.Count(q => a == null || q.Ammo == f.Main.Ammo.Id);
            });
            Check(!f.InfiniteBelts && fired == 1 && shots > 0 && u.Spent && u.Ammo == 0 && (a == null || a.Rounds == 0),
                $"{id} 库存 {stock} → {u.Ammo}，开火 {fired} 轮 {shots} 发后停火");
        }
    }

    static void GunCases()
    {
        foreach (var f in new[] { Form.Line, Form.Column })
            foreach (int d in new[] { 150, 300, 600, 900, 1200, 1500 })
            {
                var b = Range("fr_art", d, f, mid: 200);
                var u = b.Units[0];
                int n = 0, can = 0, hits = 0;
                float first = -1, last = -100, gap = 100;
                RunFor(b, 60, () =>
                {
                    foreach (var e in b.Events)
                    {
                        if (e.T == EvT.HitMan) hits++;
                        if (e.T != EvT.Gun || e.A != u.Id) continue;
                        if (first < 0) first = b.T;
                        if (e.B == 0) { gap = MathF.Min(gap, b.T - last); last = b.T; }
                        n++;
                        if (e.S == "can" && e.F > 1) can++;
                    }
                });
                bool ok = d > u.K.Range ? n == 0 : n >= 10 && first is >= 4 and <= 12.1f && gap >= .84f * u.K.Reload &&
                    can == (d == 150 ? n : 0) && u.Ammo == 48 - n / 4f && (d > 300 || u.Kills > 0);
                if (d == 150)
                {
                    var side = b.Report().Sides[1];
                    Check(side.Lost > 0 && side.Causes[1] == side.Lost, $"霰弹对 {f} 的伤亡归炮火 {side.Causes[1]}/{side.Lost}");
                }
                Check(ok, $"12磅炮 {f} {d}m 每门每分钟发射 {n / 4f:0.##} 命中 {hits / 4f:0.##} 放倒 {u.Kills / 4f:0.##}，霰弹共 {can}，首发 {first:0.##}s");
            }

        {
            var b = Range("fr_art", 250, men: 20);
            var u = b.Units[0];
            u.Will = false;
            RunFor(b, 13);
            Check(u.Guns.Length == 4 && u.Guns[3].Crew == 2 && u.ShotT < 0, "20 名炮手分四组，停火时只装填");
            for (int i = 0; i < 6; i++) b.Hurt(u.O + i, Outcome.Disabled, Cause.Bullet, -1, 1, 1, 450, 300);
            u.Will = true;
            RunFor(b, 4);
            Check(u.Guns[0].Crew == 0 && u.Guns[0].T0 < 0 && u.Guns[1].T0 > 0, "整组炮手倒下，该炮停火，邻炮照常发射");
            u.Morale = 0;
            float ammo = u.Ammo, oldZ = u.Z;
            RunFor(b, 10);
            Check(u.State == UState.Rout && u.Z < oldZ && u.Ammo == ammo && u.Guns.All(g => g.Crew == 0), "溃散弃炮，炮手撤向本方后方");
        }
        {
            var masked = Range("fr_art", 600);
            RunFor(masked, 14);
            Check(masked.Units[0].ShotT < 0, "同为 600 米，沙丘遮挡时保持停火");
            var b = Range("bw_how", 45);
            RunFor(b, 15);
            Check(b.Units[0].ShotT < 0, "榴弹炮不打最小射程以内的目标");
        }
        {
            var b = Range("fi_mit", 200);
            var u = b.Units[0]; int shots = 0, bursts = 0;
            RunFor(b, 18, () => { shots += u.Out.Shots.Count; bursts += u.Out.Evs.Count(ev => ev.T == EvT.Shot); });
            Check(bursts >= 4 && shots > bursts * 10 && !u.Spent && u.Ammo == 48, $"蜂窝机枪分时连射 {bursts} 轮 {shots} 发，余弹 {u.Ammo:0.###}");
        }
        {
            // 窄纵队让炮口无需大幅左右转动，单测点射和换弹的间隔。
            var b = Range("qg_gat", 250, Form.Column, men: 6);
            var u = b.Units[0];
            var w = b.Ph.GunOf(u.K).Main;
            var times = new List<float>();
            int shots = 0;
            RunFor(b, 60, () =>
            {
                shots += u.Out.Shots.Count;
                if (u.Out.Evs.Any(e => e.T == EvT.Shot)) times.Add(b.T);
            });
            bool ok = times.Count > w.MagN;
            for (int i = 1; i < times.Count; i++)
            {
                float expected = w.Cycle + (i % w.MagN == 0 ? w.Reload : 0);
                float elapsed = times[i] - times[i - 1];
                if (MathF.Abs(elapsed - expected) >= .11f) { Console.WriteLine($"格林炮第 {i+1} 轮间隔 {elapsed:0.00}，期望 {expected:0.00}"); ok = false; }
            }
            Check(ok && shots > (times.Count - 1) * w.Per && shots <= times.Count * w.Per &&
                !u.Spent && u.Ammo == 48, $"格林炮 60 秒 {times.Count} 轮 {shots} 发，每 {w.MagN} 轮换弹");
            var side = b.Report().Sides[1];
            Check(side.Lost > 0 && side.Causes[0] == side.Lost, $"格林炮的子弹仍归枪弹 {side.Causes[0]}/{side.Lost}");
        }
        {
            var b = VehTest.Mk("阿拉曼", 1, new Who("fr_art", 0, 450, 150, 0),
                new Who("fr_line", 0, 450, 182, 0, 200, Form.Line), new Who("fr_line", 1, 450, 400, C.PI, 100, Form.Line));
            foreach (var u in b.Units.Skip(1)) u.Brain = new Stand(b, u);
            var gun = b.Units[0]; RunFor(b, 15);
            Check(gun.Near.Any(c => c.L && c.E == b.Units[2]) && gun.Tgt == null && gun.ShotT < 0 && b.Fac[0].Lost == 0,
                "看得见敌人，炮前有己方横队阻挡时放弃目标且不射击");
        }
        {
            var b = VehTest.Mk("阿拉曼", 1, new Who("fr_art", 0, 450, 30, 0, 6),
                new Who("fr_line", 0, 450, 115, 0, 108, Form.Line), new Who("fr_line", 1, 450, 235, C.PI, 100, Form.Line),
                new Who("fr_line", 1, 325, 265, C.PI, 100, Form.Line), new Who("fr_line", 1, 305, 112, C.PI, 40, Form.Line));
            foreach (var u in b.Units.Skip(1)) u.Brain = new Stand(b, u);
            var gun = b.Units[0];
            int clear = 0, wrong = 0;
            RunFor(b, 24, () => { foreach (var s in gun.Out.Shots) if (s.Tgt == 3) clear++; else wrong++; });
            Check(clear > 0 && wrong == 0 && b.Fac[0].Lost == 0, $"放弃正前方被挡的目标，绕开射界外的近敌，向射界内开火 {clear} 次");
        }
        DudCases();
        Drill();
        Arsenal();
    }

    static void Drill()
    {
        {
            var b = Range("bw_art", 300);
            int bursts = 0;
            RunFor(b, 60, () => bursts += b.Events.Count(ev => ev.T == EvT.Airburst));
            var side = b.Report().Sides[1];
            Check(side.Lost > 0 && side.Causes[1] == side.Lost, $"榴霰弹的弹子和爆炸均归炮火 {side.Causes[1]}/{side.Lost}");
            Check(bursts > 10 && b.Units[0].Kills > 0, $"15磅炮 300 米榴霰弹空爆 {bursts} 次，放倒 {b.Units[0].Kills}");
        }
        {
            var b = Range("fr_art", 250); var u = b.Units[0];
            foreach (var g in u.Guns) g.Tm = 1;
            u.Ammo = .25f;
            int shots = 0;
            RunFor(b, 5, () => shots += u.Out.Shots.Count);
            Check(shots == 1 && u.Spent && u.Ammo == 0, $"四门同时装好，只有一发时开火 {shots} 次");
        }
        {
            var b = Range("fr_art", 250); var u = b.Units[0];
            var g = u.Guns[0];
            for (int i = 0; i < 6; i++) b.Hurt(u.O + i, Outcome.Disabled, Cause.Ball, -1, 1, 1, g.X, g.Z + 150);
            int scout = b.Units[1].O;
            b.M.X[scout] = g.X + 2; b.M.Z[scout] = g.Z;
            int captures = 0;
            RunFor(b, 2, () => captures += b.Events.Count(ev => ev.T == EvT.Msg && ev.Fac == 1 && ev.S.Contains("缴获")));
            Check(captures == 1 && g.Crew == 0 && !g.Dead, $"敌军占领无人炮位，只记一次缴获，实际 {captures} 次");
        }
        {
            var b = Range("fr_art", 260); var u = b.Units[0];
            var o = Order.Of(Ord.Bomb); o.X = 495; o.Z = 300; o.R = 0; u.Will = false;
            b.Cmd(u, o); RunFor(b, 3);
            o.X = 405; b.Cmd(u, o);
            int left = 0;
            RunFor(b, 11, () => left += u.Out.Shots.Count(s => s.V.X < 0));
            Check(left == 4, $"待发时改换炮击地点，转向新目标 {left} 门");
        }
        {
            var b = Range("fr_art", 300);
            var u = b.Units[0]; var a = u.Guns[0]; var c = u.Guns[1];
            for (int i = 0; i < 5; i++) b.M.Stun[i] = 20;
            a.Tm = c.Tm = 10;
            RunFor(b, 6);
            Check(a.Tm > c.Tm + 2 && a.Crew == 6, $"炮手暂时昏迷，装填剩余 {a.Tm:0.0} 秒，满员组 {c.Tm:0.0} 秒");
        }
        {
            var b = Range("fr_art", 300); var u = b.Units[0];
            b.M.X[b.Units[1].O] = b.M.X[u.O] + .8f;
            b.M.Z[b.Units[1].O] = b.M.Z[u.O];
            int blows = 0;
            RunFor(b, 2, () => blows += u.Out.Blows.Count);
            Check(blows > 0 && u.ShotT < 0, $"步兵冲到炮旁后，炮班用短兵器还击 {blows} 次");
        }
        {
            var b = Range("fr_art6", 300);
            var u = b.Units[0];
            u.Will = false;
            var o = Order.Of(Ord.Bomb);
            o.X = u.X; o.Z = u.Z + u.K.Range + 10;
            bool ok = b.Cmd(u, o); int onMove = 0;
            RunFor(b, 90, () => { if (u.Speed > .15f) onMove += u.Out.Shots.Count; });
            Check(ok && u.Z > 5 && u.ShotT > 0 && onMove == 0 && u.Order.T == Ord.Bomb, $"炮击射程外地点，前移 {u.Z:0.0} 米后开火，行军中开火 {onMove} 次");
        }
        var map = Skirmish.Maps.First(m =>
        {
            var land = LandData.Load(m.Path);
            return land.Forts.Any(f => MathF.Abs(f.Z) < 350) && land.Houses.Any(h => !h.Ruined && MathF.Abs(h.Z) < 350);
        });
        foreach (bool fort in new[] { true, false })
        {
            var land = LandData.Load(map.Path);
            var f = land.Forts.First(f => MathF.Abs(f.Z) < 350);
            var h = land.Houses.First(h => !h.Ruined && MathF.Abs(h.Z) < 350);
            var o = Order.Of(Ord.Bomb);
            if (fort) o.Fort = f.I; else o.House = h.I;
            float x = fort ? f.X : h.X, z = fort ? f.Z : h.Z;
            var b = VehTest.Mk(map.File, 23, new Who("fz_art", 0, x, z - 180, 0), new Who("fr_line", 1, -490, 560, C.PI, 16));
            var u = b.Units[0]; u.Will = false;
            var he = b.Ph.GunOf(u.K)[Rd.He].Ammo;
            bool ok = b.Cmd(u, o); int shots = 0, wrong = 0;
            RunFor(b, 13, () => { shots += u.Out.Shots.Count; wrong += u.Out.Shots.Count(s => s.Ammo != he.Id); });
            if (fort) b.L.HurtF(f.I).Ruin = 1; else b.L.Hurt(h.I).Razed = true;
            RunFor(b, 1);
            Check(ok && shots > 0 && wrong == 0 && u.Order.T == Ord.Hold,
                $"{(fort ? "院墙" : "房屋")}用高爆弹射击 {shots} 发，目标毁坏后停止");
        }
    }

    static void Arsenal()
    {
        var ids = GameDb.Get.Kinds.Where(k => !k.Modern && k.Cls == Cls.Art).Select(k => k.Id).ToArray();
        var bad = new List<string>();
        foreach (var id in ids)
        {
            var b = Range(id, 220, men: 6);
            var u = b.Units[0];
            var o = Order.Of(Ord.Bomb); o.X = 450; o.Z = 260; o.R = 2;
            u.Will = false;
            bool accepted = b.Cmd(u, o);
            RunFor(b, 13);
            if (!accepted || u.ShotT < 0 || !float.IsFinite(u.Guns[0].Pitch) || u.K.Lob && u.Guns[0].Pitch < .65f) bad.Add(id);
        }
        Check(bad.Count == 0, $"旧炮和机枪指定地点开火 {ids.Length - bad.Count}/{ids.Length} 种" +
            (bad.Count > 0 ? $"，未通过 {string.Join(",", bad)}" : ""));
    }

    static void SameCases()
    {
        static Battle Make(bool serial)
        {
            var b = VehTest.Mk("阿拉曼", 45,
                new Who("fr_art", 0, 280, 110, 0), new Who("fz_art", 0, 400, 110, 0),
                new Who("se_ele", 0, 160, 110, 0), new Who("pe_ch", 0, 45, 110, 0),
                new Who("fi_mit", 1, 280, 315, C.PI), new Who("fr_line", 1, 400, 315, C.PI, 120, Form.Column),
                new Who("pe_arc", 1, 160, 220, C.PI, 90, Form.Line), new Who("pe_arc", 1, 45, 220, C.PI, 90, Form.Line));
            b.Serial = serial;
            b.Cmd(b.Units[2], Order.Attack(6, true, true)); b.Cmd(b.Units[3], Order.Attack(7, true, true));
            return b;
        }
        var a = Make(true); var p = Make(false);
        int mismatch = -1, fired = 0;
        for (int i = 0; i < 35 * C.HZ; i++)
        {
            a.Events.Clear(); p.Events.Clear();
            a.Step(); p.Step();
            fired += a.Events.Count(e => e.T == EvT.Gun);
            if (!a.Events.SequenceEqual(p.Events) || !a.M.X.SequenceEqual(p.M.X) || !a.M.Z.SequenceEqual(p.M.Z) ||
                !a.M.Alive.SequenceEqual(p.M.Alive) || a.Units.Any(u => u.Ammo != p.Units[u.Id].Ammo ||
                u.Morale != p.Units[u.Id].Morale || !u.Out.Shots.SequenceEqual(p.Units[u.Id].Out.Shots)))
            { mismatch = a.Tick; break; }
        }
        Check(mismatch < 0 && fired > 0, $"8 队炮、机枪、战象、战车混战，逐刻比较串行与并行，开炮 {fired} 发，首次不同 {mismatch}");
    }
}
