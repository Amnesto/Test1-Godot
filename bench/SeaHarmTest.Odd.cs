using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 古怪的开场和牵涉两条船以上的规则：两两年代、八方、没炮没人的船、已经沉了的船、没风、最小最大的海图；火跳船、毙伤算在谁头上、岸上的落点
public static partial class SeaHarmTest
{
    // 只跑弹丸和损伤，船钉在原地
    static SeaBattle Pair(string sides, bool serial = true, float wind = 0, uint seed = 1) { var o = SeaField.Opt(sides, null, seed); var su = SeaSkirmish.Build(o); su.Wind = new Vector3(wind, 0, 0); var b = new SeaBattle(su, serial); Only(b); return b; }
    static void Pin(SeaShip s, float x, float z, float hdg = 0) { s.P.X = x; s.P.Z = z; s.P.Dir = hdg; s.A = new Axes(s.P); s.Q = s.P; s.A0 = s.A; }
    static void Lit(SeaShip s, float f) { s.Dmg.Live = true; s.Dmg.Top = f; for (int i = 0; i < s.CN; i++) { s.Comps[i].Fire = f; s.Dmg.Lit[i] = true; } }

    static void Odd()
    {
        var db = SeaDb.Get; var r = new Rand(31, 1, 0, Use.Misc);
        // 火跳到旁边的船：贴着、在下风的常常着，一百米外的不会；钢船难得多。看的是头十分钟里着没着
        {
            float Catch(string side, float gap, float wind) { int n = 40, lit = 0; for (int i = 0; i < n; i++) { var b = Pair(side, true, wind, (uint)i + 1); var p = b.Ships[0]; var q = b.Ships[1]; float off = (p.H.B + q.H.B) * .5f + gap; for (int k = 0; k < 6000; k++) { Pin(p, 0, 0); Pin(q, off, 0); if (k % 200 == 0 && p.Here) Lit(p, .9f); for (int j = 0; j < p.CN; j++) p.Dmg.Hot[j] = p.Dmg.Hot[j] < 0 ? p.Dmg.Hot[j] : 0; b.Step(); b.Events.Clear(); if (q.W.Fire > 0 || q.Dmg.Top > 0) { lit++; break; } } } return lit / (float)n; }
            float lee = Catch("gb:nap=b74*1,fr:nap=b74*1", 5, 8), luff = Catch("gb:nap=b74*1,fr:nap=b74*1", 5, -8), far = Catch("gb:nap=b74*1,fr:nap=b74*1", 100, 8); Console.WriteLine($"    旁边五米的船烧成一团，十分钟里着火：在下风 {lee * 100:0}%，在上风 {luff * 100:0}%；隔一百米 {far * 100:0}%"); Ok(lee > .35f && lee >= luff, $"五米外下风的木船着火 {lee * 100:0}%，上风 {luff * 100:0}%"); Ok(far == 0, $"一百米外着了 {far * 100:0}%");
        }
        // 谁打死的记在谁头上；自己人误伤不算
        {
            var b = Pair("gb:nap=b74*2,fr:nap=b74*1"); var a = Am("sb24_ball"); SeaShip foe = b.Ships.First(s => s.Own == 1), me = b.Ships.First(s => s.Own == 0), pal = b.Ships.Last(s => s.Own == 0); Pin(me, 0, 0); Pin(foe, 120, 0); Pin(pal, -120, 0); void Shoot(SeaShip by, SeaShip to) { float dx = to.P.X - by.P.X; var p = new Vector3(by.P.X + MathF.Sign(dx) * 12, 3, r.R(-15, 15)); b.Shots.Add(new SeaShot { P = p, V = new Vector3(MathF.Sign(dx) * 430, 0, 0), P0 = p, Ammo = (short)a.Id, Mount = -1, Fac = by.Own, Arm = Weap.Gun, Ship = by.Id, Tgt = to.Id, Plane = -1, N = 1, T = 5 }); }
            for (int i = 0; i < 60; i++) { Shoot(me, foe); Shoot(me, pal); for (int k = 0; k < 10; k++) { Pin(me, 0, 0); Pin(foe, 120, 0); Pin(pal, -120, 0); b.Step(); b.Events.Clear(); } } for (int k = 0; k < 20; k++) b.Step(); Console.WriteLine($"    六十发打敌船、六十发误中自己人：敌船死 {foe.Men.Dead}，自己人死 {pal.Men.Dead}，记在开炮的船头上 {me.Tally.Killed}"); Ok(foe.Men.Dead > 5 && pal.Men.Dead > 5, "应当都有死人"); Ok(me.Tally.Killed == foe.Men.Dead, $"开炮的船记了 {me.Tally.Killed} 个，敌船死了 {foe.Men.Dead} 个");
        }
        // 两两年代：最多四条船、弹雨一分钟；八方各一个年代；都查账，单线程和多线程一样
        {
            var eras = db.Navies.Select(q => q.Era).Distinct().Where(e => db.Navies.Any(q => q.Era == e && db.ShipsOf(q.Nat, e).Any(s => !s.Fixed && !s.OwnOnly && !s.LocalOnly))).ToArray(); int n = 0, bad = 0, diff = 0; for (int i = 0; i < eras.Length; i++) for (int j = i; j < eras.Length; j++)
            {
                n++; string c = SeaField.Big(2, 4, eras[i], eras[j]); string err = null; ulong Go(bool serial) { var b = SeaField.Make(c, serial: serial, seed: (uint)n); Only(b); var rain = new Hail(b, 1.2f, 1); for (int k = 0; k < 600 && !b.Over; k++) { rain.Drop(); b.Step(); b.Events.Clear(); } err ??= Wrong(b); return b.Hash(); }
                try { ulong a = Go(true), q = Go(false); if (a != q) { diff++; Console.WriteLine($"      {c}：单线程多线程不一样"); } } catch (Exception e) { err = e.GetType().Name + " " + e.Message; } if (err != null) { bad++; if (bad < 6) Console.WriteLine($"      {c}：{err}"); }
            }
            Console.WriteLine($"    {eras.Length} 个年代两两对打 {n} 场：{bad} 场出错，{diff} 场单线程多线程不一样"); Ok(bad == 0, $"{bad} 场出错"); Ok(diff == 0, $"{diff} 场不一样");
        }
        // 每一型船都挨一遍：重炮弹、鱼雷、炸弹、大火，查坏数
        {
            int bad = 0, n = 0; var idle = new List<string>(); var heavy = new[] { Am("Wu16_ap"), Am("sb24_ball"), Am("bm_gb1000"), Am("sb24_grape") }.Where(q => q != null).ToArray(); foreach (var ty in db.Ships) { if (!db.Navies.Any(q => ty.Nats.Contains(q.Nat) && q.Era == ty.Eras[0])) { idle.Add(ty.Name); continue; } n++; string err = null; try { var t = new Tub(ty.Key, .5f, 5, (uint)n) { Log = false }; for (int i = 0; i < 24 && t.S.Here; i++) { var at = new Vector3(r.R(-.5f, .5f) * t.S.H.B, r.R(-t.S.H.Dr, MathF.Max(1, t.S.H.Top * .6f)), r.R(-.5f, .5f) * t.S.H.L); t.Fire(heavy[i % heavy.Length], at, Vector3.Normalize(new Vector3(r.Gauss(), -.2f, r.Gauss())), 420); if (i % 8 == 3) t.Under(new Vector3(t.S.H.B * .5f, -MathF.Min(3, t.S.H.Dr), 0), 200); if (i == 10) Lit(t.S, .5f); t.Go(3); } t.Go(60); err = Wrong(t.B); } catch (Exception e) { err = e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim(); } if (err != null) { bad++; if (bad < 8) Console.WriteLine($"      {ty.Key} {ty.Name}：{err}"); } }
            Console.WriteLine($"    {n} 型船各挨 24 发大小弹、三条鱼雷、一场火：{bad} 型出错{(idle.Count > 0 ? $"；{idle.Count} 型在头一个年代没有自己的海军，没查" : "")}"); Ok(bad == 0, $"{bad} 型船出错");
        }
        // 没炮的、没人的、已经沉了的、没风的、海图最小最大的
        {
            string err = null; void Try(string what, Action<SeaBattle> spoil, float wind = 0, string map = null) { try { var b = SeaField.Make(SeaField.Big(8, 24, "nap", "w2", "bz", "in"), map: map); Only(b); if (wind >= 0) b.Setup.Wind = new Vector3(wind, 0, 0); var rain = new Hail(b, 2, 1); for (int k = 0; k < 1200 && !b.Over; k++) { if (k == 20) spoil(b); rain.Drop(); b.Step(); b.Events.Clear(); } if (Wrong(b) is { } w) err = $"{what}：{w}"; } catch (Exception e) { err = $"{what}：{e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"; } Ok(err == null, err ?? ""); err = null; }
            Try("没炮", b => { foreach (var s in b.Ships) for (int i = 0; i < s.MN; i++) s.Mounts[i].S = MState.Gone; }); Try("一个能干活的都没有", b => { foreach (var s in b.Ships) { ref var m = ref s.Men; m.Dead += m.Fit; m.Fit = 0; } }); Try("各船都着火", b => { foreach (var s in b.Ships) Lit(s, .9f); }); Try("各船都在沉", b => { foreach (var s in b.Ships) for (int i = 0; i < s.CN; i++) s.Comps[i].Water = SeaDamage.Cap(s.H.Comps[i]); });
            foreach (var m in db.Maps) Try("海图 " + m.Name, _ => { }, 0, m.Key);
        }
        // 岸上的落点按地方报，不挂在 0 号船名下
        {
            var land = db.Maps.FirstOrDefault(m => { var b = SeaField.Make("gb:nap=b74*1,fr:nap=b74*1", m.Key); return FindLand(b) is not null; }); if (land == null) Console.WriteLine("    没有带陆地的海图，跳过岸上的落点"); else { var b = SeaField.Make("gb:nap=b74*1,fr:nap=b74*1", land.Key); Only(b); var at = FindLand(b).Value; var a = Am("sb24_ball"); int seen = 0, wrong = 0; for (int i = 0; i < 20; i++) { var p = new Vector3(at.X, 300, at.Z); b.Shots.Add(new SeaShot { P = p, V = new Vector3(3, -300, 0), P0 = p, Ammo = (short)a.Id, Mount = -1, Fac = 0, Arm = Weap.Gun, Ship = 0, Tgt = -1, Plane = -1, N = 1, T = 5 }); for (int k = 0; k < 30; k++) { b.Step(); foreach (var e in b.Events) if (e.T is EvT.Impact or EvT.Airburst && e.P.Y > .5f) { seen++; if (e.T == EvT.Impact && e.A >= 0) wrong++; } b.Events.Clear(); } } Console.WriteLine($"    {land.Name}：二十发打在岸上，报了 {seen} 次，挂错船 {wrong} 次"); Ok(seen >= 15 && wrong == 0, $"岸上的落点报了 {seen}/20，挂错船 {wrong}"); }
            static Vector3? FindLand(SeaBattle b) { for (float a = 0; a < 6.28f; a += .1f) for (float q = .2f; q < .95f; q += .05f) { float x = MathF.Sin(a) * q * b.R, z = MathF.Cos(a) * q * b.R; if (b.Map.Y(x, z) > 3) return new Vector3(x, 0, z); } return null; }
        }
    }
}
