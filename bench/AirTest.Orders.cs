using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    // 卡片只看快照。覆盖固定翼最后一架退场到开始补弹之间的空档，以及直升机补好后自行返场。
    static void Rearm()
    {
        foreach (var id in new[] { "ya_b52j", "za_ah" })
        {
            var b = Mk(12, W(id, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air; bool hel = u.K.Hel;
            var s = new Snap();
            USnap Read() { s.Events.Clear(); s.Take(b); return s.U[u.Id]; }
            var order = hel ? Order.Of(Ord.Home) : Aircraft.FlightOrder(OX, OZ);
            var q = Read();
            bool start = q.AirReady == !hel && !q.AirReturning && q.RearmSec == 0 && b.Cmd(u, order);
            Steps(b, 180, stop: () => a.Up == 0 || a.Planes.All(p => !p.On || (hel ? a.H == HelSt.Ret : p.Ph_ == AirPh.Out)));
            q = Read();
            Ok(start && a.Up > 0 && q.AirReturning && !q.AirReady && q.RearmSec == 0, $"{id} 出击与返航时不提前显示补弹或可召唤");
            Steps(b, 180, stop: () => a.Up == 0);
            q = Read();
            bool gone = a.Left > 0 && a.Up == 0 && !q.AirReady && (q.AirReturning || q.RearmSec > 0);
            if (!hel) Steps(b, 1, stop: () => a.Phase == 2);
            q = Read();
            float due = hel ? a.Planes.Where(p => !p.Dead).Min(p => p.StepT) : a.Rt;
            int first = q.RearmSec;
            bool cooling = gone && !q.AirReady && !q.AirReturning && first == MathF.Ceiling(due - b.T) && (hel || !b.Cmd(u, order));
            Steps(b, MathF.Max(0, due - b.T - .5f));
            int last = Read().RearmSec;
            Ok(cooling && first > last && last == 1 && !s.U[u.Id].AirReady, $"{id} 按模拟时间补弹 {first} → {last} 秒");
            Steps(b, 2, stop: () => hel ? a.Up > 0 : a.Phase == 0);
            q = Read();
            Ok(q.RearmSec == 0 && !q.AirReturning && (hel ? !q.AirReady && a.Up > 0 : q.AirReady && b.Cmd(u, order)),
                $"{id} 补弹结束，" + (hel ? "直升机自行返场" : "固定翼可以再次召唤"));
        }
    }

    // 用同一块空地量水平、俯冲投弹的弹着，等地勤补满再叫一次。
    static void Sortie()
    {
        foreach (var id in new[] { "wb_dh4", "xd_stu", "xb_lan" })
        {
            var b = Mk(7, W(id, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air; var o = Order.Of(Ord.Bomb); o.X = OX; o.Z = OZ;
            int Load() => a.Planes.Sum(p => p.Bm + p.Bm2);
            int full = Load(), drop = 0, boom = 0, outside = 0; float miss = 0; bool bad = false;
            bool go = !b.Cmd(u, Order.Of(Ord.Cap)) && b.Cmd(u, o);
            Steps(b, 180, () =>
            {
                foreach (var e in b.Events)
                {
                    if (e.A == u.Id && e.T == EvT.Bomb) { drop++; if (Math.Abs(e.P.X)>720 || Math.Abs(e.P.Z)>720) outside++; bad |= (uint)e.B >= (uint)a.Planes.Count || !float.IsFinite(e.P.Y) || e.P.Y <= b.L.Y(e.P.X, e.P.Z); }
                    if (e.T == EvT.Boom && (e.A == a.Ty.Fit.Bomb?.Id || e.A == a.Ty.Fit.Bomb2?.Id)) { boom++; miss += M0.Hyp(e.P.X - OX, e.P.Z - OZ); }
                }
            }, () => a.Phase == 2);
            float avg = miss / Math.Max(1, boom);
            Ok(go && !bad && drop == full && Load() == 0 && boom == full && avg < 200 && (id != "xb_lan" || outside > 0), $"{Nm(id)} 投弹 {drop}/{full}，场外投下 {outside}，爆炸 {boom}，平均偏 {avg:0.0} 米");
            bool back = a.Up == 0 && a.Phase == 2 && !b.Cmd(u, o); float t = b.T;
            Steps(b, a.Ty.Rear * 1.5f, stop: () => a.Phase == 0);
            Ok(back && a.Phase == 0 && Load() == full && b.Cmd(u, o) && a.Sorties == 2 && a.Up > 0,
                $"{id} 第 {t:0.0} 秒返航完毕，{b.T - t:0.0} 秒后再出击，载弹 {Load()}/{full}");
        }
    }

    // 航弹从角落外飞回来，必须能同时进入 X、Z 两个范围。反向、飞偏、超过远界和普通枪弹都照常回收。
    static void Bounds()
    {
        var b = Mk(7, W("xb_lan", 0, 0, -500), W("xd_rif", 1, -500, 500)); var fit = b.Units[0].Air.Ty.Fit;
        void Put(AmmoDef m, float x, float z, float dx, float dz) => b.Phys.Fire(new Shot { P = new(x, 350, z), V = new(dx, 0, dz), Ammo = (short)m.Id, Un = 0, Man = -1, Tgt = -1, SkipVeh = -1, SkipBox = -1 });
        Put(fit.Bomb, 790, -790, -50, 50); Put(fit.Bomb, 790, -790, -50, -50); Put(fit.Bomb, 790, -1600, -90, 20);
        Put(fit.Bomb, 2600, 0, -80, 0); Put(fit.Guns[0].Ap.Ammo, 790, -790, -50, 50);
        Steps(b, .1f); var live = b.Phys.Live; bool kept = live.Count == 1 && live[0].Ammo == fit.Bomb.Id && live[0].V.Z > 0;
        b.T += 91; Steps(b, .1f);
        Ok(kept && live.Count == 0, "界外仅保留能从角落飞回的那一枚航弹，超过 90 秒仍回收");
    }

    static void Lift()
    {
        var b = Mk(6, W("va_uh1", 0, OX, 50), W("va_rif", 0, OX + 9, 38), W("xd_rif", 1, -500, -500));
        var h = b.Units[0]; var u = b.Units[1]; var p = h.Air.Planes[0]; var vs = Vehicles.Of(b); int seats = vs.Room(h);
        var pick = Order.Of(Ord.Pick); pick.Target = u.Id; bool ok = p.Gear && b.Cmd(h, pick); Steps(b, 45, stop: () => u.RideIn == h.Id);
        ok &= u.RideIn == h.Id && vs.Room(h) == seats - u.N && b.Cmd(h, Order.Of(Ord.Lift));
        Steps(b, 20, stop: () => p.Agl(b.L) > 20);
        Ok(ok && !p.Gear && p.Rotor > .97f && p.Agl(b.L) > 20 && !b.Cmd(h, Order.Of(Ord.Lift)), $"UH-1 接 {u.N} 人起飞，高 {p.Agl(b.L):0.0} 米");
        var land = Order.Of(Ord.Land); land.X = OX; land.Z = 210; ok = b.Cmd(h, land);
        Steps(b, 60, stop: () => p.Gear && h.Air.H == HelSt.Gnd);
        float d = M0.Hyp(p.X - land.X, p.Z - land.Z);
        Ok(ok && p.Gear && d < 5 && u.RideIn == h.Id && p.Agl(b.L) < .2f, $"明确降落，离落点 {d:0.0} 米，乘员留在机内");
        ok = b.Cmd(h, Order.Of(Ord.Unload)); Steps(b, 20, stop: () => vs.Room(h) == seats);
        Ok(ok && u.RideIn < 0 && vs.Room(h) == seats && Enumerable.Range(u.O, u.N0).All(i => b.M.Here(i) && b.M.Mnt[i] == Mount.Foot),
            $"明确卸载，{u.N} 人落地，空位 {vs.Room(h)}/{seats}");
    }

    // 真实防空组和导弹车对起飞中的直升机，近界内不能放，红外弹要等目标升起、锁定。
    static void Sam()
    {
        foreach (var id in new[] { "za_stn", "vn_sa7", "zb_blp", "zb_aa" })
        foreach (float d in new[] { 40f, 350f })
        {
            var b = Mk(7, W(id, 0, OX, 0), W("va_uh1", 1, OX, d)); var u = b.Units[0]; var h = b.Units[1]; var p = h.Air.Planes[0]; var ms = Missiles.Of(b);
            bool ok = b.Cmd(h, Order.Of(Ord.Lift)); int n = 0; float first = -1, last = -1;
            Steps(b, id == "vn_sa7" && d > 100 ? 50 : 12, () =>
            {
                foreach (var e in b.Events) if (e.A == u.Id && e.T == EvT.Launch)
                {
                    var m = ms.DefOf(e.C); n++; if (first < 0) first = b.T;
                    ok &= Shooter(b, e) && m != null && ms.Live.Any(r => r.Un == u.Id && r.Tgt == h.Id && r.TPl == 0 && b.Phys.Find(r.Id) >= 0);
                    if (m?.G == "ir") ok &= p.Agl(b.L) > 12 && b.T > 1.4f;
                    if (last > 0 && id == "vn_sa7") ok &= b.T - last > 14;
                    last = b.T;
                }
            });
            Ok(ok && (d < 100 ? n == 0 : n >= (id == "vn_sa7" ? 2 : 1)), $"{id} 对 {d} 米外的 UH-1 发射 {n} 枚{(n > 0 ? $"，首发 {first:0.0} 秒" : "")}");
        }
    }

    // 全组震晕后再恢复；搬动中不能继续打，射手和炮号分别核对。
    static void AntiAir()
    {
        Mobile(); Mixed(); SmallArms(true); SmallArms(false); Belt();
        foreach (var id in new[] { "vn_zpu", "vb_bof", "xd_88", "xb_vic" })
        {
            var b = Mk(7, W("xb_rif", 0, -500, -480), W(id, 0, OX, 0), W("va_uh1", 1, OX, 350)); var u = b.Units[1]; var h = b.Units[2];
            var a = ((SquadBrain)u.Brain).Piece; float full = a.Rounds; int n = 0; bool ok = b.Cmd(h, Order.Of(Ord.Lift));
            for (int i = u.O; i < u.O + u.N0; i++) b.M.Stun[i] = 5;
            void Fire()
            {
                foreach (var e in b.Events) if (e.A == u.Id && e.T is EvT.Gun or EvT.Shot)
                {
                    n++; ok &= e.T == (id is "vb_bof" or "xd_88" ? EvT.Gun : EvT.Shot) && a.P.Set && !a.P.Limbered && a.P.T0 == b.T && (e.T == EvT.Gun ? e.B == 0 : Shooter(b, e) && b.M.ShotT[e.B] == b.T);
                }
            }
            Steps(b, 4.9f, Fire); ok &= n == 0 && a.Rounds == full;
            Steps(b, 15, Fire);
            bool mg = id is "vn_zpu" or "xb_vic";
            Ok(ok && n > 0 && a.F.InfiniteBelts == mg && (mg ? a.Rounds == full && u.Ammo == full && !u.Spent : a.Rounds < full),
                $"{id} 震晕时停火，恢复后对空开火 {n} 发，弹药 {full} → {a.Rounds}");
            if (id != "xb_vic") continue;
            ok = b.Cmd(u, Order.Move(OX + 40, 0)); n = 0; Steps(b, 10, Fire);
            Ok(ok && !a.P.Set && n == 0, $"收架转移时对空开火 {n} 发");
        }
    }

    // 地面有目标时查重叠和装填，撤去地面目标另查每梭扣弹。Flak 直接发出事件，地面射击还会写进本班的 Out。
    static void SmallArms(bool mixed)
    {
        var b = Mk(1, W("xu_rif", 0, OX, 0), W("va_uh1", 1, OX, 200, MathF.PI), W("xd_rif", 1, mixed ? OX + 25 : -500, mixed ? 190 : -500, MathF.PI));
        var u = b.Units[0]; var h = b.Units[1]; h.Will = b.Units[2].Will = false;
        bool ok = b.Cmd(h, Order.Of(Ord.Lift)); var m = b.M; var mag = (short[])m.Mag.Clone(); var tm = (float[])m.Tm.Clone();
        var last = Enumerable.Repeat(-99f, m.N).ToArray(); var fired = new int[m.N];
        int air = 0, ground = 0, starts = 0, dup = 0, loading = 0, reload = 0, refill = 0;
        Steps(b, 30, () =>
        {
            // 先保持原地交火，再横移 25 米，让同一支枪也有空朝天打。
            if (mixed && b.Tick == 15 * C.HZ) ok &= b.Cmd(u, Order.Move(OX - 25, 0, true));
            int n = 0;
            foreach (var e in u.Out.Evs) if (e.T == EvT.Shot) { fired[e.B] |= 1; n++; }
            int count = b.Events.Count(e => e.A == u.Id && e.T == EvT.Shot) - n;
            ground += n;
            for (int i = u.O; i < u.O + u.N0; i++) if (m.St[i] == Do.Reload) reload++;
            foreach (var e in b.Events.Where(e => e.A == u.Id && e.T == EvT.Shot).Take(count))
            {
                int i = e.B; air++; fired[i] |= 2;
                if (u.Out.Shots.Any(x => x.Man == i)) dup++;
                if (m.St[i] == Do.Reload) loading++;
                if (b.T - last[i] > .15f)
                {
                    // 平静超过两秒，Stay 可以在这一刻先补满弹匣，然后才轮到对空开火。
                    int full = b.Ph.Weapons[m.Arm[i]].MagN, before = mag[i];
                    if (!mixed && !u.Danger && before < full && tm[i] - C.DT < -2) { before = full; refill++; }
                    starts++; ok &= before > 0 && m.Mag[i] == before - 1 && m.Tm[i] > 0;
                }
                else ok &= mag[i] == m.Mag[i];
                last[i] = b.T;
            }
            Array.Copy(m.Mag, mag, m.N); Array.Copy(m.Tm, tm, m.N);
        });
        int both = fired.Count(f => f == 3);
        Ok(ok && air > starts && starts > 0 && (mixed ? both > 0 && reload > 0 : ground == 0 && refill > 0) && dup == 0 && loading == 0,
            $"步兵{(mixed ? "混战" : "防空")}对空 {air} 发、{starts} 次点射，对地 {ground} 次，两向开火 {both} 人，同刻双发 {dup} 次，装填时射击 {loading} 次，补满后当刻开火 {refill} 次");
    }

    static void Belt()
    {
        var b = Mk(1, W("xb_vic", 0, OX, 0), W("va_uh1", 1, OX, 360, MathF.PI));
        var u = b.Units[0]; var h = b.Units[1]; h.Will = false;
        var a = ((SquadBrain)u.Brain).Piece; var w = a.F.Main;
        a.Hot = w.MagN - 1; // 弹带只剩最后一梭，打完就要换。
        bool ok = b.Cmd(h, Order.Of(Ord.Lift)); float full = a.Rounds, first = -1, second = -1;
        Steps(b, 30, () =>
        {
            ok &= a.Rounds == full && u.Ammo == full && !u.Spent;
            if (!b.Events.Any(e => e.T == EvT.Shot && e.A == u.Id && e.C == w.Ammo.Id)) return;
            // 一梭会分几刻打完。开火事件说明子弹已出膛，Hot 跨过整带才是新一梭。
            if (first < 0) { first = b.T; ok &= a.P.Tm >= w.Reload && a.Hot == w.MagN; }
            else if (a.Hot == w.MagN + 1) second = b.T;
        }, () => second > 0);
        Ok(ok && first > 0 && second - first >= w.Reload && a.Hot == w.MagN + 1,
            $"固定机枪对空打完弹带，间隔 {second - first:0.00} 秒，换带需 {w.Reload:0.00} 秒");
    }

    static void Mixed()
    {
        // 同一门炮眼前有步兵，空中有直升机。先确认确有两个可打的目标，再查重复开火。
        var b = Mk(7, W("vb_bof", 0, OX, 0), W("va_uh1", 1, OX, 350), W("xd_rif", 1, OX + 25, 220));
        var u = b.Units[0]; var h = b.Units[1]; var e = b.Units[2]; e.Will = false;
        var a = ((SquadBrain)u.Brain).Piece; var flak = Flak.Of(b); int air = 0, dup = 0;
        bool ok = b.Cmd(h, Order.Of(Ord.Lift));
        Steps(b, 20, () =>
        {
            if (!flak.Busy(u) || a.Tgt != e) return;
            air += b.Events.Count(x => x.A == u.Id && x.T == EvT.Gun);
            dup += u.Out.Shots.Count(x => x.Tgt == e.Id && x.Ammo == a.F.Main.Ammo.Id);
        });
        Ok(ok && air > 0 && dup == 0, $"博福斯同时看见步兵和直升机，对空 {air} 发，同炮重复打地面 {dup} 发");
    }

    static void Mobile()
    {
        var b = Mk(7, W("va_aa", 0, OX, 0), W("va_uh1", 1, OX, 350)); var u = b.Units[0]; var h = b.Units[1];
        bool ok = b.Cmd(h, Order.Of(Ord.Lift)); int n = 0;
        Steps(b, 12, () =>
        {
            foreach (var e in b.Events) if (e.A == u.Id && e.T is EvT.Gun or EvT.Shot) { n++; ok &= e.T == EvT.Gun && e.B >= 0 && e.B < u.Veh.Wp.Length; }
        });
        Ok(ok && n > 0, $"M42 车载 40 毫米高炮发射 {n} 发，应全记为炮击");
    }

    static void Wire()
    {
        foreach (var id in new[] { "vn_sag", "za_tow" })
        {
            var b = Mk(7, W(id, 0, OX, -100), W("va_113", 1, OX, 400, C.PI)); var u = b.Units[0]; var e = b.Units[1]; e.Will = false;
            var ms = Missiles.Of(b); Steps(b, .55f);                                  // 等第一轮观察，确认目标在视野里再下令
            bool ok = b.Cmd(u, Order.Attack(e.Id)); Steps(b, 30, stop: () => ms.Live.Count > 0);
            var m = ms.Live.FirstOrDefault(); if (m == null) { Ok(false, $"{id} 没有发射，目标可见标记 {e.SeenBy}，架好 {u.Guns[0].Set}"); continue; }
            ok &= m.Ok && !m.Wild && m.Un == u.Id && m.Tgt == e.Id && m.Man >= u.O && m.Man < u.O + u.N0;
            u.Sup = 95; Steps(b, 2, stop: () => m.Wild);
            Ok(ok && m.Wild && m.Lost > .65f, $"{id} 射手受压 {m.Lost:0.00} 秒后失去制导");
        }
    }
}
