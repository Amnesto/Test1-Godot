using System;
using System.Linq;
using Era.Sim;
using static Era.Bench.VehTest;

namespace Era.Bench;

// 近现代班和炮组的命令。看人、炮和载具的实际状态，不能只看命令已收下。
public static class SquadOrderTest
{
    const string Flat = "阿拉曼";
    static int _bad;
    static void Check(bool ok, string text) { if (!ok) _bad++; Console.WriteLine((ok ? "  " : "! ") + text); }
    public static int Run(string[] a)
    {
        _bad = 0;
        var all = new (string name, Action run)[] { ("tow", Tow), ("crew", Crew), ("ride", Ride), ("house", House), ("same", Same) };
        if (a.Any(x => !all.Any(t => t.name == x))) { Console.WriteLine("squadordertest [tow crew ride house same]"); return 1; }
        foreach (var t in all) if (a.Length == 0 || a.Contains(t.name)) t.run();
        Console.WriteLine($"小队命令失败 {_bad} 项"); return _bad == 0 ? 0 : 1;
    }
    static void Steps(Battle b, float sec, Func<bool> until = null)
    {
        for (int n = (int)(sec * C.HZ); n > 0 && !(until?.Invoke() ?? false); n--) { b.Step(); b.Events.Clear(); }
    }
    static void Tow()
    {
        foreach (var (id, nags, halt) in new[] { ("wb_18", 63u, false), ("wf_155", 255u, false), ("va_102", 1u << 31, false), ("xb_17p", 1u << 31, true) })
        {
            var b = Mk(Flat, 7, new Who(id, 0, 450, 50, 0), new Who("xd_rif", 1, -500, -500, 0)); foreach (var v in b.Units) v.Will = false;
            var u = b.Units[0]; var g = u.Guns[0]; var o = Order.Move(450, 250, true); o.Face = o.HasDir = true;
            bool ok = b.Cmd(u, o), stopped = false; float hook = -1, off = -1, goal = 250, speed = 0; int rode = 0;
            while (b.T < 160)
            {
                b.Step(); b.Events.Clear();
                if (g.Set && (g.Moving || g.Limbered)) ok = false;
                if (g.Limbered)
                {
                    if (hook < 0) hook = b.T; off = b.T; ok &= g.Nags == nags;
                    speed = MathF.Max(speed, M0.Hyp(g.X - g.Px, g.Z - g.Pz) / C.DT);
                    rode = Math.Max(rode, Enumerable.Range(u.O, u.N0).Count(i => b.M.Fl[i] > .5f));
                    if (halt && !stopped && g.Z > 110) { goal = g.Z; stopped = b.Cmd(u, Order.Of(Ord.Halt)); }
                }
                if (g.Set && hook > 0) break;
            }
            float miss = M0.Hyp(g.X - 450, g.Z - goal);
            Check(ok && hook > 0 && off > hook && b.T > off && speed > 2 && rode == u.N0 && g.Set && g.Crew == u.N0 &&
                (halt ? stopped && miss < 18 : miss < 8 && MathF.Abs(M0.Wrap(g.Dir)) < .0873f),
                $"{id} 挂上 {hook:0.0} 秒，坐上 {rode}/{u.N0}，最快 {speed:0.0} 米每秒，摘钩 {off:0.0} 秒，架好 {b.T:0.0} 秒，离{(halt ? "叫停处" : "终点")} {miss:0.0} 米，牵引标记 {g.Nags:X}");
        }
    }
    static void Crew()
    {
        var b = Mk(Flat, 8, new Who("xb_rif", 0, 456, 50, 0), new Who("xb_vic", 0, 450, 50, 0), new Who("xd_rif", 1, 450, 320, C.PI));
        var (f, u, e) = (b.Units[0], b.Units[1], b.Units[2]); f.Will = e.Will = false; var a = ((SquadBrain)u.Brain).Piece; var g = a.P;
        void Lose(int i) => b.Hurt(i, Outcome.Disabled, Cause.Bullet, -1, e.Id, e.Fac, e.X, e.Z);
        int Gunner(Unit v)
        {
            for (int t = 0; t < 30 * C.HZ; t++)
            {
                b.Step(); var shot = b.Events.FirstOrDefault(p => p.A == v.Id && p.T == EvT.Shot && g.T0 == b.T); b.Events.Clear();
                if (g.T0 == b.T && shot.T == EvT.Shot && shot.B >= v.O && shot.B < v.O + v.N0 && b.M.Here(shot.B)) return shot.B;
            }
            return -1;
        }
        int first = Gunner(u); Check(first >= 0, $"机枪手 {first} 开火"); if (first < 0) return;
        Lose(first); int next = Gunner(u); Check(next >= 0 && first != next && g.Crew == u.N0 - 1, $"换手 {first} → {next}，余 {g.Crew} 人");
        for (int i = u.O; i < u.O + u.N0; i++) if (b.M.Here(i)) Lose(i);
        Steps(b, 8, () => a.User == f.Brain); f.Will = true; int last = Gunner(f);
        Check(last >= 0 && a.User == f.Brain && u.Guns == null && f.Guns?[0] == g && g.Crew > 0, $"原组全倒，邻班接枪，射手 {last}，组 {g.Crew} 人");
    }
    static void Ride()
    {
        foreach (var (car, kind) in new[] { ("va_113", "va_rif"), ("va_113", "xb_vic"), ("va_113", "za_tow"), ("va_uh1", "va_rif") })
        {
            var b = Mk(Flat, 6, new Who(car, 0, 450, 50, 0), new Who(kind, 0, 459, 38, 0), new Who("xd_rif", 1, -500, -500, 0));
            foreach (var v in b.Units) v.Will = false; var c = b.Units[0]; var u = b.Units[1]; var vs = Vehicles.Of(b); int cap = vs.Room(c);
            bool heli = c.Air != null; var o = Order.Of(heli ? Ord.Pick : Ord.Load); o.V = o.Target = heli ? u.Id : c.Id;
            var men = Enumerable.Range(u.O, u.N0); bool On() => u.RideIn == c.Id && men.All(i => b.M.Mnt[i] == Mount.Riding && !b.M.Here(i));
            bool Foot() => u.RideIn < 0 && men.All(i => b.M.Mnt[i] == Mount.Foot && b.M.Here(i));
            bool ok = b.Cmd(heli ? c : u, o); Steps(b, 80, On); Steps(b, .5f);
            Check(ok && On() && c.Riders?.Contains(u.Id) == true && vs.Room(c) == Math.Max(0, cap - u.N0) && u.Guns?[0].Set != true,
                $"{kind} 上 {car}，{b.T:0.0} 秒，坐上 {men.Count(i => b.M.Mnt[i] == Mount.Riding)}/{u.N0}，余座 {vs.Room(c)}/{cap}");
            if (!On()) continue;
            ok = b.Cmd(c, Order.Move(450, 170)); Steps(b, 70, () => M0.Hyp(c.X - 450, c.Z - 170) < 8);
            Check(ok && On() && M0.Hyp(u.X - 450, u.Z - 170) < 10 && men.All(i => M0.Hyp(b.M.X[i] - c.X, b.M.Z[i] - c.Z) < 3),
                $"{car} 运 120 米，{b.T:0.0} 秒车在 {c.X:0},{c.Z:0}，人在 {u.X:0},{u.Z:0}");
            // 直升机自动落地放人；反坦克导弹组明确叫下车，其他两班在车里直接接前进命令。
            bool unload = kind == "za_tow";
            if (!heli) ok &= b.Cmd(u, unload ? Order.Of(Ord.Unload) : Order.Move(450, 220, true));
            Steps(b, 60, Foot); Steps(b, 1);
            Check(ok && Foot() && c.Riders?.Contains(u.Id) != true && vs.Room(c) == cap, $"{kind} 下 {car}，{b.T:0.0} 秒，空位 {vs.Room(c)}/{cap}");
            if (heli) continue;
            if (unload)
            {
                Steps(b, 30, () => u.Guns[0].Set);
                Check(u.Guns[0].Set && M0.Hyp(u.X - c.X, u.Z - c.Z) < 25, $"{kind} 下车就地重架");
                continue;
            }
            Steps(b, 70, () => u.Order.T == Ord.Hold && u.Guns?[0].Set != false);
            Check(u.Order.T == Ord.Hold && M0.Hyp(u.X - 450, u.Z - 220) < 8 && u.Guns?[0].Set != false, $"{kind} 下车后继续走到 450,220，实到 {u.X:0},{u.Z:0}");
        }
    }
    // 八队才会走并行分支。把高射机枪放在第二队，开火事件里不应把第一人的编号当成炮号。
    static void Same()
    {
        Battle New(bool serial)
        {
            var b = Mk(Flat, 5, new Who("va_113", 0, 340, 50, 0), new Who("vn_zpu", 0, 390, 50, 0), new Who("vb_bof", 0, 450, 50, 0),
                new Who("wb_18", 0, 520, 50, 0), new Who("va_rif", 0, 350, 38, 0), new Who("xd_rif", 1, 390, 360, C.PI),
                new Who("xd_rif", 1, 450, 360, C.PI), new Who("xd_rif", 1, 510, 360, C.PI));
            b.Serial = serial; foreach (var v in b.Units) v.Will = v.Id is 1 or 2;
            var o = Order.Of(Ord.Load); o.Target = o.V = 0; b.Cmd(b.Units[4], o); b.Cmd(b.Units[3], Order.Move(520, 230, true)); return b;
        }
        var a = New(true); var b = New(false); int shot = -1, gun = -1; bool same = true, who = true; var u = a.Units[1];
        while (a.T < 40 && same)
        {
            a.Step(); b.Step();
            foreach (var e in a.Events)
            {
                if (e.A == 1 && e.T == EvT.Shot) { shot = e.B; who &= shot >= u.O && shot < u.O + u.N0 && a.M.ShotT[shot] == a.T; }
                if (e.A == 2 && e.T == EvT.Gun) { gun = e.B; who &= gun == 0; }
            }
            same = a.Events.SequenceEqual(b.Events) && a.M.X.SequenceEqual(b.M.X) && a.M.Z.SequenceEqual(b.M.Z) && a.M.Alive.SequenceEqual(b.M.Alive)
                && a.M.Mnt.SequenceEqual(b.M.Mnt) && a.Units[3].Guns[0].Z == b.Units[3].Guns[0].Z;
            a.Events.Clear(); b.Events.Clear();
        }
        Check(same && a.Units[3].Guns[0].Limbered && a.Units[4].RideIn == 0, $"八队串并行开火、牵引和载员，比较到 {a.T:0.00} 秒");
        Check(who && shot >= 0 && gun == 0, $"高射机枪射手 {shot}（应在 {u.O}…{u.O + u.N0 - 1}），高射炮炮号 {gun}");
    }
    static void House()
    {
        foreach (var (map, h) in new[] { ("m065", 3), ("m077", 44), ("m071", 57) })
        {
            var q = LandData.Load(Skirmish.Map(map).Path).Houses[h]; float x = q.X, z = q.Z + q.R + 25;
            var b = Mk(map, 1, new Who("xb_rif", 0, x, z, 0, 4), new Who("xd_rif", 1, -560, -560, 0));
            foreach (var v in b.Units) v.Will = false; var u = b.Units[0]; var s = (SquadBrain)u.Brain; var m = b.M; var men = Enumerable.Range(u.O, u.N0);
            int In(int pref = 0) => men.Count(i => m.In[i] == h && m.Rm[i] >= 0 && (pref == 0 || (Rooms.Floor(q.Rooms, m.Fl[i]) > 0) == (pref == 1)));
            bool InPlace(int i)
            {
                int c = b.Cover.Of(i);
                return c >= 0 && b.Cover.From(c) == Cover.Src.House && b.Cover.S[c].Ref == h && m.Rm[i] == b.Cover.S[c].Room && m.V[i] == 0
                    && M0.Hyp(m.X[i] - b.Cover.S[c].X, m.Z[i] - b.Cover.S[c].Z) < .5f;
            }
            var o = Order.Of(Ord.Garrison); o.X = q.X; o.Z = q.Z; o.House = h; bool ok = b.Cmd(u, o);
            if (map == "m065") foreach (var t in new[] { Ord.Garrison, Ord.Move, Ord.Bomb })
            {
                var bad = Order.Of(t); bad.House = b.L.D.Houses.Length;
                Check(!b.Cmd(u, bad) && u.Order.T == Ord.Move && u.Order.House == h, $"{map} 拒绝越界房号 {t}，保留进屋命令");
            }
            Steps(b, 70, () => In() == u.N0); float entered = b.T;
            // 大仓库从门口走到指定窗户，还要穿过十几间屋子。
            Steps(b, 70, () => !s.Moving);
            Check(ok && entered < 70 && In() == u.N0 && s.Lodged == h && !s.Moving && men.All(InPlace), $"{map} 房 {h}，{entered:0.0} 秒进屋 {In()}/{u.N0}，{b.T:0.0} 秒到位 {men.Count(InPlace)}/{u.N0}");
            void Floor(int pref, bool change = false)
            {
                var f = Order.Of(Ord.Floor); f.V = pref; bool got = b.Cmd(u, f);
                if (change) { Steps(b, 2); got &= men.Any(i => m.V[i] > 0); f.V = pref = 2; got &= b.Cmd(u, f); }
                Steps(b, 100, () => In(pref) == u.N0 && men.All(InPlace) && !s.Moving);
                Check(got && In(pref) == u.N0 && !s.Moving && men.All(InPlace), $"{map} {(change ? "上楼途中改下楼" : pref == 1 ? "上楼" : "下楼")} 到位 {In(pref)}/{u.N0}");
            }
            Floor(1); Floor(2); Floor(1, true);
            ok = b.Cmd(u, Order.Move(x, z)); Steps(b, 60, () => men.All(i => m.In[i] < 0));
            Check(ok && men.All(i => m.In[i] < 0 && m.Rm[i] < 0 && m.Fl[i] == 0 && (b.Cover.Of(i) < 0 || b.Cover.S[b.Cover.Of(i)].Ref != h)), $"{map} 出门 {u.N0 - In()}/{u.N0}");
        }
    }
}
