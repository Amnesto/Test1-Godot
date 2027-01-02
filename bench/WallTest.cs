using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 城墙能不能上人、守、攻。walltest [地图…] [-v]；walltest kinds 列兵种
static class WallTest
{
    // 每张图：守方、攻方各用哪个兵种
    static readonly (string map, string def, string att)[] Cases = [("m000", "eg_bow", "hi_inf"), ("m001", "my_bow", "my_inf"), ("m038", "", ""), ("m046", "", ""), ("m072", "", ""), ("m088", "", ""), ("m095", "", ""), ("m115", "", ""), ("m123", "", ""), ("m125", "", ""), ("m127", "", "")];
    static int _bad; static void Ok(bool ok, string s) { lock (Cases) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; } }
    public static int Run(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); if (a.Length > 0 && a[0] == "kinds") { foreach (var k in GameDb.Get.Kind.Values.Where(k => k.Cls == Cls.Inf)) Console.WriteLine($"{k.Id} {k.Label} {k.Nat} {k.Gen} {k.Men} 射{k.Range} {string.Join(",", k.Eras ?? [])}"); return 0; }
        bool v = a.Contains("-v"); var ms = a.Where(s => s.StartsWith('m')).ToArray(); if (ms.Length == 0) ms = [.. Cases.Select(c => c.map)];
        Parallel.ForEach(ms, m => { Shape(m, v); foreach (bool mod in new[] { false, true }) { Man(m, mod, v); Storm(m, mod, v); } Wits(m, v); }); Break("m000", v); Same("m001"); Console.WriteLine(_bad == 0 ? "城墙：全部通过" : $"城墙：{_bad} 项不对"); return _bad == 0 ? 0 : 1;
    }
    static (string def, string att) Kinds(bool mod) => mod ? ("wb_rif", "ya_rif") : ("bow", "inf");
    static Kind Pick(bool mod, bool shoot, int n) { var l = GameDb.Get.Kind.Values.Where(k => k.Cls == Cls.Inf && k.Modern == mod && !k.Mg && (mod || (shoot ? k.Range > 90 && k.Range < 160 : k.Range == 0) && k.Eras?.Length > 0) && (!mod || k.Arms?.Length > 0 && k.Men is >= 8 and <= 14)).OrderBy(k => k.I).ToList(); return l[n * 7 % l.Count]; }

    // ---- 尺寸：接头平、坡不陡、上得去 ----
    static void Shape(string m, bool v)
    {
        var d = LandData.Load(Skirmish.Map(m).Path); var L = new LandState(d); var nv = new Nav(L); int pieces = 0, st = 0, foot = 0; float step = 0, slope = 0, low = 99, high = 0, gap = 0; var no = new List<string>(); foreach (var r in d.Runs)
        {
            int s = 0; for (int i = 0; i < r.H.Length; i++)
            {
                var h = d.Houses[r.H[i]]; var t = h.Top; pieces++; slope = MathF.Max(slope, MathF.Abs(t.Y1 - t.Y0) / h.W); low = MathF.Min(low, MathF.Min(t.Y0, t.Y1)); high = MathF.Max(high, MathF.Max(t.Y0, t.Y1)); s += t.St.Length; foreach (var c in t.St) { h.World(c.U0 - MathF.Sign(c.U1 - c.U0) * .9f, -h.D / 2 - .75f, out float x, out float z); if (!nv.Stand(x, z, .1f)) foot++; }
                if (i + 1 < r.H.Length || r.Ring) { var q = d.Houses[r.H[(i + 1) % r.H.Length]]; float bd = 99, dy = 0; for (int e = -1; e <= 1; e += 2) for (int f = -1; f <= 1; f += 2) { h.World(e * h.W / 2, 0, out float x0, out float z0); q.World(f * q.W / 2, 0, out float x1, out float z1); float g = M0.Hyp(x1 - x0, z1 - z0); if (g < bd) { bd = g; dy = MathF.Abs(h.By + t.Y(e * h.W / 2) - q.By - q.Top.Y(f * q.W / 2)); } } step = MathF.Max(step, dy); gap = MathF.Max(gap, bd); }
            }
            st += s; if (s == 0) { var h = d.Houses[r.H[0]]; no.Add($"{h.X:f0},{h.Z:f0} {r.H.Length} 段"); }
        }
        Ok(pieces > 0 && step < .45f && slope < .22f && low > 1.5f && foot == 0, $"{m} 墙 {d.Runs.Length} 条 {pieces} 段，台阶 {st} 道；接头最多差 {step:f2} 米、隔 {gap:f1} 米，最陡 {slope:f2}，高 {low:f1}–{high:f1}，台阶脚被堵 {foot}"); if (no.Count > 0) Ok(no.Count * 3 < Math.Max(3, d.Runs.Length), $"{m} 没有台阶的墙 {no.Count} 条：{string.Join("；", no.Take(6))}");
    }
    static Battle New(string map, Kind a, Kind b, House T, float da, float db, uint seed = 5, int na = 0, int nb = 0, bool lodge = false)
    {
        var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; for (int i = 0; i < 2; i++)
        {
            var k = i == 0 ? a : b; float d = i == 0 ? da : db; T.World(0, d, out float x, out float z); float dir = MathF.Atan2(T.X - x, T.Z - z); var f = new FactionSetup { Nation = k.Nat ?? PhysDb.NatOf(k), Era = k.Modern ? GameDb.Get.Eras.First(e => e.Gen == k.Gen).Key : k.Eras?.FirstOrDefault() ?? "nap", HomeX = i == 0 ? x * .2f : x, HomeZ = i == 0 ? z * .2f : z, HomeDir = dir, Team = i }; for (int c = 0; c < (i == 1 && k.Modern && lodge ? 4 : 1); c++) f.Units.Add(new UnitSetup { Kind = k.Id, Men = i == 0 ? na : nb, X = i == 0 && lodge ? T.X : x + (c - (k.Modern && i == 1 && lodge ? 1.5f : 0)) * 14 * T.C, Z = i == 0 && lodge ? T.Z : z - (c - (k.Modern && i == 1 && lodge ? 1.5f : 0)) * 14 * T.S, Dir = dir, Tag = c, Form = k.Modern ? Form.Loose : Form.Line, House = i == 0 && lodge ? T.I : -1 }); s.Factions.Add(f);
        }
        var q = new Battle(s) { Serial = true }; foreach (var f in q.Fac) f.Cmd = null; return q;
    }
    // 两面都开阔、里侧有台阶的一段
    static House Best(string map) { var d = LandData.Load(Skirmish.Map(map).Path); var L = new LandState(d); var nv = new Nav(L); House b = null; float bs = -1e9f; foreach (var h in d.Houses) { if (h.Top == null || h.K != "cwall" || h.Top.Run.H.Length < 3 || MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) > 430) continue; float s = h.Top.St.Length * 4 - M0.Hyp(h.X, h.Z) * .01f; for (float k = -45; k <= 75; k += 6) { h.World(0, k, out float x, out float z); if (MathF.Abs(k) > h.D / 2 + 3 && nv.Stand(x, z)) s += 1; } if (s > bs) { bs = s; b = h; } } return b; }
    static (int on, int off, int alive, float err) Count(Battle b, int u) { var M = b.M; var U = b.Units[u]; int on = 0, off = 0, al = 0; float e = 0; for (int i = U.O; i < U.O + U.N0; i++) { if (M.Alive[i] != 1) continue; al++; if (M.In[i] < 0) continue; if (!b.L.Top(M.In[i])) continue; if (M.Rm[i] < 0) continue; int k = Walls.Under(b.L, M.In[i], M.X[i], M.Z[i], -.1f); if (k < 0) { off++; continue; } on++; var h = b.L.D.Houses[k]; h.Local(M.X[i], M.Z[i], out float x, out _); e = MathF.Max(e, MathF.Abs(M.Y[i] - h.By - h.Top.Y(x))); } return (on, off, al, e); }

    // ---- 守：叫一队人上墙，再叫下来 ----
    static void Man(string map, bool mod, bool v)
    {
        var T = Best(map); if (T == null) { Ok(false, map + " 找不到能守的一段墙"); return; } var k = Pick(mod, true, 1); var b = New(map, k, Pick(mod, false, 2), T, -32, 380); var U = b.Units[0]; bool ok = b.Cmd(U, new Order { T = Ord.Garrison, X = T.X, Z = T.Z, House = T.I, Fort = -1, Target = -1, Run = true }); float t80 = -1, err = 0; int off = 0; while (b.T < 170) { b.Step(); b.Events.Clear(); if (b.Tick % 20 != 0) continue; var c = Count(b, 0); err = MathF.Max(err, c.err); off = Math.Max(off, c.off); if (t80 < 0 && c.on >= c.alive * .9f) t80 = b.T; if (v && (b.Tick % 400 == 0 || c.off > 0 && off < 99) && b.T < 110) { if (c.off > 0) off = 99; int sh = 0; for (int i = U.O; i < U.O + U.N0 && sh < 6; i++) if (b.M.Alive[i] == 1 && (b.M.In[i] < 0 || b.M.Rm[i] < 0 || c.off > 0)) { sh++; T.Local(b.M.X[i], b.M.Z[i], out float la, out float lb); Console.WriteLine($"     {map} {i} 名下 {b.M.In[i]}(要{T.I}) 间 {b.M.Rm[i]} 高 {b.M.Fl[i]:f1} 位 {la:f1},{lb:f1} 速 {b.M.V[i]:f1} 台阶 {string.Join(" ", T.Top.St.Select(s => $"{s.U0:f1}→{s.U1:f1}"))} {(U.Brain is FormBrain q ? q.Way(i - U.O) : ((SquadBrain)U.Brain).Man(i))}"); } } if (v && b.Tick % 200 == 0) Console.WriteLine($"   {map} {k.Label} {b.T:f0} 秒 上墙 {c.on}/{c.alive} 中心 {U.X:f0},{U.Z:f0}"); if (t80 > 0 && b.T > t80 + 5) break; }
        Ok(ok && t80 > 0 && err < .3f && off == 0, $"{map} {k.Label} {U.N0} 人上墙：{(t80 < 0 ? $"170 秒没上齐（{Count(b, 0).on}）" : $"{t80:f0} 秒")}，高度最多差 {err:f2} 米，踩空 {off}"); if (t80 < 0) return;
        // 挪到另一段，再下来
        var run = T.Top.Run; int to = run.H[Math.Clamp(T.Top.At + (T.Top.At > run.H.Length / 2 ? -2 : 2), 0, run.H.Length - 1)]; var H = b.L.D.Houses[to]; if (!mod && to != T.I && H.K != "gate") { b.Cmd(U, new Order { T = Ord.Garrison, X = H.X, Z = H.Z, House = to, Fort = -1, Target = -1 }); float t0 = b.T; off = 0; while (b.T < t0 + 40) { b.Step(); b.Events.Clear(); if (b.Tick % 20 == 0) off = Math.Max(off, Count(b, 0).off); } float far = 0; for (int i = U.O; i < U.O + U.N0; i++) if (b.M.Alive[i] == 1) far += M0.Hyp(b.M.X[i] - H.X, b.M.Z[i] - H.Z) / U.N; var c = Count(b, 0); Ok(c.on >= c.alive * .95f && off == 0 && far < 45, $"{map} {k.Label} 沿墙挪 {M0.Hyp(H.X - T.X, H.Z - T.Z):f0} 米：还在墙上 {c.on}/{c.alive}，离新位置平均 {far:f0} 米"); }
        T.World(0, -45, out float x, out float z); b.Cmd(U, Order.Move(x, z, true)); float t1 = b.T, down = -1; while (b.T < t1 + 150) { b.Step(); b.Events.Clear(); if (b.Tick % 20 != 0) continue; int inn = 0; for (int i = U.O; i < U.O + U.N0; i++) if (b.M.Alive[i] == 1 && b.L.Top(b.M.In[i])) inn++; if (inn == 0) { down = b.T - t1; break; } if (v && !mod && b.Tick % 400 == 0) { Console.WriteLine($"   下 还在墙上 {inn} {U.State} {U.Order.T}"); int sh = 0; for (int i = U.O; i < U.O + U.N0 && sh < 5; i++) if (b.M.Alive[i] == 1 && b.M.In[i] >= 0) { sh++; T.Local(b.M.X[i], b.M.Z[i], out float la, out float lb); Console.WriteLine($"     {i} 名下 {b.M.In[i]} 间 {b.M.Rm[i]} 高 {b.M.Fl[i]:f1} 位 {la:f1},{lb:f1} 速 {b.M.V[i]:f1} {((FormBrain)U.Brain).Way(i - U.O)} 脚下{Walls.Under(b.L, b.M.In[i], b.M.X[i], b.M.Z[i])}/{Walls.Under(b.L, b.M.In[i], b.M.X[i], b.M.Z[i], -.1f)} 盒{b.L.InBox(b.M.X[i], b.M.Z[i], .3f)} 世界 {b.M.X[i]:f2},{b.M.Z[i]:f2} {string.Join(" ", b.L.BoxesAt(b.M.X[i], b.M.Z[i]).ToArray().Where(q => b.L.Boxes[q].Has(b.M.X[i], b.M.Z[i], .5f)).Select(q => $"[{b.L.Boxes[q].Hs[0]} 底{b.L.Boxes[q].Lo:f1} 顶{b.L.Boxes[q].H:f1}]"))}"); } } if (v && mod && b.Tick % 400 == 0) for (int i = U.O; i < U.O + 3; i++) Console.WriteLine("   下 " + ((SquadBrain)U.Brain).Man(i) + $" {U.Order.T}"); } Ok(down > 0, $"{map} {k.Label} 下墙：{(down < 0 ? "150 秒没下完" : $"{down:f0} 秒")}");
    }
    // ---- 攻：墙外的人打上去 ----
    static void Storm(string map, bool mod, bool v)
    {
        var T = Best(map); if (T == null) return; var kd = Pick(mod, true, 1); var ka = Pick(mod, false, 3); var b = New(map, kd, ka, T, -6, 70, 9, mod ? 0 : 40, mod ? 0 : 160, true); var D = b.Units[0]; var A = b.Units[1]; var c0 = Count(b, 0); Ok(c0.on >= c0.alive * .7f, $"{map} {kd.Label} 开局就在墙上 {c0.on}/{c0.alive}"); if (mod) { A.Morale = 100; } var As = b.Units.Skip(1).ToArray(); foreach (var q in As) b.Cmd(q, Order.Attack(0, true, true)); int shot = 0, up = 0, lad = 0, off = 0; float tUp = -1; int an = As.Sum(q => q.N), left = an; while (b.T < 150 && D.N > 0 && left > 0) { foreach (var q in b.Units) q.Morale = 90; b.Step(); left = As.Sum(q => q.N); foreach (var e in b.Events) { if (e.T == EvT.Ladder) lad++; if (e.T is EvT.Shot or EvT.Arrow && e.A == 0) shot++; } b.Events.Clear(); if (b.Tick % 20 != 0) continue; (int on, int off) c = (0, 0); for (int q = 1; q < b.Units.Count; q++) { var w = Count(b, q); c.on += w.on; c.off += w.off; } off = Math.Max(off, c.off); up = Math.Max(up, c.on); if (c.on > 0 && tUp < 0) tUp = b.T; if (v && b.Tick % 200 == 0) Console.WriteLine($"   {map} {b.T:f0} 秒 守 {D.N}（墙上 {Count(b, 0).on}） 攻 {A.N}（墙上 {c.on}） 梯 {lad} 攻方中心离墙 {M0.Hyp(A.X - T.X, A.Z - T.Z):f0} {A.State} {A.Order.T}"); }
        for (int q = 0; q < 60; q++) b.Step(); int hang = 0; for (int i = 0; i < b.M.N; i++) { var m = b.M; if (m.Alive[i] != 0 || m.DeadT[i] < 0 || m.St[i] != Do.Dead || b.T - m.DeadT[i] < 2.5f || m.Y[i] < b.L.Y(m.X[i], m.Z[i]) + 1 || m.In[i] < 0 || !b.L.Top(m.In[i])) continue; var h = b.L.D.Houses[m.In[i]]; bool ok = Walls.Under(b.L, h.I, m.X[i], m.Z[i], -.4f) >= 0; foreach (int w in h.Top.Run.H) { var g = b.L.D.Houses[w]; g.Local(m.X[i], m.Z[i], out float x, out float z); foreach (var s in g.Top.St) ok |= x > MathF.Min(s.U0, s.U1) - 1 && x < MathF.Max(s.U0, s.U1) + 1 && z < 0 && z > -g.D / 2 - s.W - .5f; } if (!ok) hang++; } Ok(hang == 0, $"{map} 尸体悬空 {hang}");
        Ok(shot > 0 && (up > 0 || left == 0 && lad > 0) && off == 0, $"{map} {ka.Label} {an} 人攻 {kd.Label} 守的墙：射 {shot} 发，攻方 {an}→{left}，守方 {D.N0}→{D.N}，云梯 {lad} 架，{(tUp < 0 ? "没人上去" : $"{tUp:f0} 秒上墙，最多 {up} 人")}，踩空 {off}");
    }
    // ---- 电脑将领：守方的弓手自己上墙，攻方的刀矛自己架梯子 ----
    static void Wits(string map, bool v)
    {
        var T = Best(map); if (T == null) return; var bow = Pick(false, true, 1); var inf = Pick(false, false, 3); var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = 21, TimeLimit = 3600, Rule = Rule.Hold, Point = (T.X - T.S * 30, T.Z - T.C * 30, 40, "城里") }; for (int i = 0; i < 2; i++)
        {
            float d = i == 0 ? -26 : 190, back = i == 0 ? -14 : 16; T.World(0, d, out float x, out float z); float dir = MathF.Atan2(T.X - x, T.Z - z); if (i == 0) dir = M0.Wrap(dir + MathF.PI); dir = i == 0 ? MathF.Atan2(T.S, T.C) : MathF.Atan2(-T.S, -T.C); var f = new FactionSetup { Nation = bow.Nat ?? PhysDb.NatOf(bow), Era = bow.Eras[0], HomeX = x, HomeZ = z, HomeDir = dir, Team = i, Attacker = i == 1 }; for (int c = 0; c < 4; c++) { bool b0 = i == 0 ? c < 2 : c == 3; T.World((c % 2 - .5f) * 42, d + (c > 1 ? back : 0), out x, out z); f.Units.Add(new UnitSetup { Kind = (b0 ? bow : inf).Id, Men = i == 0 ? 80 : 130, X = x, Z = z, Dir = dir, Tag = c, Form = Form.Line, House = -1 }); } s.Factions.Add(f);
        }
        var b = new Battle(s) { Serial = true }; int lad = 0, up = 0, atk = 0; float tUp = -1, tAt = -1; while (b.T < 280 && !b.Over) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Ladder) lad++; b.Events.Clear(); if (b.Tick % 20 != 0) continue; int p = Count(b, 0).on + Count(b, 1).on; up = Math.Max(up, p); if (p > 50 && tUp < 0) tUp = b.T; p = 0; for (int q = 4; q < 8; q++) p += Count(b, q).on; atk = Math.Max(atk, p); if (p > 0 && tAt < 0) tAt = b.T; if (v && b.Tick % 400 == 0) Console.WriteLine($"   {map} 电脑 {b.T:f0} 秒 {string.Join(" ", b.Units.Select((u, i) => $"{(i < 4 ? "守" : "攻")}{u.N}人{u.Order.T}{(Count(b, i).on is var w && w > 0 ? $"墙上{w}" : "")}@{M0.Hyp(u.X - T.X, u.Z - T.Z):f0}"))}"); }
        Ok(up > 50, $"{map} 电脑守墙：{(tUp < 0 ? $"弓手没上去（最多 {up}）" : $"{tUp:f0} 秒弓手上了墙，最多 {up} 人")}"); Ok(atk > 0 || b.Units.Take(4).Sum(u => u.N) == 0 || lad > 0, $"{map} 电脑攻墙：架梯 {lad} 次，{(tAt < 0 ? "没人上去" : $"{tAt:f0} 秒上墙，最多 {atk} 人")}；攻方剩 {b.Units.Skip(4).Sum(u => u.N)}，守方剩 {b.Units.Take(4).Sum(u => u.N)}，{b.T:f0} 秒");
    }
    // ---- 炸塌一段 ----
    static void Break(string map, bool v)
    {
        var T = Best(map); var b = New(map, Pick(false, true, 1), Pick(false, false, 2), T, -6, 380, 3, 60, 0, true); var D = b.Units[0]; for (int i = 0; i < 40; i++) b.Step(); int n0 = D.N; for (int q = 0; q < 6; q++) { b.Phys.Fire(new Shot { P = new(T.X, T.By + 1.5f, T.Z), V = new(0, -1, 0), Ammo = (short)b.Ph.Ammo.OrderByDescending(a => a.Burst >= 0 && a.DRef < .5f ? b.Ph.Bursts[a.Burst].W : 0).First().Id, Man = -1, Un = 1, Fac = 1, Tgt = -1, SkipBox = -1, SkipVeh = -1, Fuse = .05f }); for (int i = 0; i < 20; i++) b.Step(); }
        for (int i = 0; i < 100; i++) b.Step(); var d = b.L.Houses[T.I]; var c = Count(b, 0); int stuck = 0; for (int i = D.O; i < D.O + D.N0; i++) if (b.M.Alive[i] == 1 && b.M.In[i] >= 0 && !Rooms.Livable(b.L, b.M.In[i])) stuck++; Ok(d != null && !Rooms.Livable(b.L, T.I) && stuck == 0 && c.off == 0, $"{map} 炸开一段：{(d == null ? "没伤着" : $"外 {d.A.Min():f2} 里 {d.B.Min():f2}")}，守军 {n0}→{D.N}，墙上还有 {c.on}，悬空 {stuck + c.off}");
    }
    // ---- 单线程多线程一样；画面那份地形照事件做出来一样 ----
    static void Same(string map)
    {
        var T = Best(map); ulong[] h = new ulong[2]; bool view = true; for (int q = 0; q < 2; q++) { var b = New(map, Pick(false, true, 1), Pick(false, false, 3), T, -6, 60, 11, 40, 160, true); b.Serial = q == 0; var V = new LandState(LandData.Load(Skirmish.Map(map).Path)); b.Cmd(b.Units[1], Order.Attack(0, true, true)); while (b.T < 60) { b.Step(); foreach (var e in b.Events) V.Apply(e); b.Events.Clear(); } ulong x = b.L.Hash(); view &= x == V.Hash() && V.Ladders.Count == b.L.Ladders.Count; for (int i = 0; i < b.M.N; i++) x = (x ^ BitConverter.SingleToUInt32Bits(b.M.X[i]) ^ (ulong)BitConverter.SingleToUInt32Bits(b.M.Y[i]) << 20 ^ (ulong)b.M.Alive[i] << 50) * 1099511628211; h[q] = x; } Ok(h[0] == h[1], "单线程和多线程打出来一样"); Ok(view, "画面照事件做出来的城墙、云梯和模拟一样");
    }
}
