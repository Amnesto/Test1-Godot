using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 身体碰撞的测试：两大块人对推、骑兵冲步兵、大象、战车、坦克、城里乱走、串行并行一致、速度。用法：presstest [只跑名字含这个字的一项]
public static class PressTest
{
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; }

    // 一支测试队伍：照直往前走、站着守位置，或者满城乱走
    internal sealed class Spec { public string Kind; public int Team, Men, Files; public float X, Z, Dir, Sx = .75f, Sz = .9f, Speed, Stop = 1e9f; public Mount Mnt; public bool Wander, Loose; public Action<Battle, Unit> Init; }
    static List<Spec> _specs; static readonly object _lk = new();
    sealed class Go(Battle b, Unit u, Spec s) : Brain(b, u)
    {
        readonly float _ax = s.X, _az = s.Z; public float Speed = s.Speed;
        void Slot(int k, out float x, out float z) { int f = k % s.Files, r = k / s.Files; float a = (f - (s.Files - 1) / 2f) * s.Sx, b = -r * s.Sz, c = MathF.Cos(s.Dir), n = MathF.Sin(s.Dir); x = _ax + c * a + n * b; z = _az - n * a + c * b; }
        public override void Deploy()
        {
            var M = B.M; U.X = s.X; U.Z = s.Z; U.Dir = s.Dir; U.Form = s.Loose ? Form.Skirm : Form.Line; U.Files = s.Files; U.Ranks = (U.N0 + s.Files - 1) / s.Files; U.Hw = s.Files * s.Sx / 2; U.Hd = U.Ranks * s.Sz / 2; U.Morale = U.MoraleMax = 100; s.Init?.Invoke(B, U);
            for (int k = 0; k < U.N0; k++) { int i = U.O + k; M.Mnt[i] = s.Mnt; M.Dir[i] = s.Dir; if (s.Wander) { var r = new Rand(B.Seed, 1, i, Use.Setup); for (int q = 0; q < 400; q++) { M.X[i] = s.X + r.R(-s.Sx, s.Sx); M.Z[i] = s.Z + r.R(-s.Sz, s.Sz); if (B.L.InBox(M.X[i], M.Z[i], 1, true) < 0 && !B.L.Wet(M.X[i], M.Z[i])) break; } M.Dir[i] = r.R(-3, 3); } else Slot(k, out M.X[i], out M.Z[i]); if (s.Speed > 0 && !s.Wander) M.V[i] = s.Speed; }
        }
        public override bool Cmd(in Order o) => false;
        public override void Think() { var M = B.M; float x = 0, z = 0, v = 0; int n = 0; for (int i = U.O; i < U.O + U.N0; i++) if (M.Here(i)) { x += M.X[i]; z += M.Z[i]; v += M.V[i]; n++; } if (n > 0) { U.X = x / n; U.Z = z / n; U.Speed = v / n; } U.Still = Speed > 0 && B.T < s.Stop ? 0 : 9; }
        public override void Men()
        {
            var M = B.M; float t = B.T, sp = t < s.Stop ? Speed : 0, acc = (s.Mnt == Mount.Foot ? 6f : s.Mnt == Mount.Elephant ? 1.2f : 3.5f) * C.DT; float cs = MathF.Cos(s.Dir), sn = MathF.Sin(s.Dir); for (int k = 0; k < U.N0; k++)
            {
                int i = U.O + k; if (!M.Here(i)) continue; if (M.Stun[i] > t) { M.V[i] = 0; M.St[i] = Do.Fire; continue; } if (M.In[i] >= 0) { var q = B.Rng(i, Use.Move); if (q.P(.02f)) M.Dir[i] = q.R(-3, 3); M.X[i] += MathF.Sin(M.Dir[i]) * 1.2f * C.DT; M.Z[i] += MathF.Cos(M.Dir[i]) * 1.2f * C.DT; continue; }
                if (s.Wander) { var q = B.Rng(i, Use.Move); if (q.P(.012f)) M.Dir[i] = q.R(-3, 3); if (MathF.Abs(M.X[i] - s.X) > s.Sx || MathF.Abs(M.Z[i] - s.Z) > s.Sz) M.Dir[i] = MathF.Atan2(s.X - M.X[i], s.Z - M.Z[i]); M.V[i] += Math.Clamp(sp - M.V[i], -2 * acc, acc); M.X[i] += MathF.Sin(M.Dir[i]) * M.V[i] * C.DT; M.Z[i] += MathF.Cos(M.Dir[i]) * M.V[i] * C.DT; continue; }
                Slot(k, out float x, out float z); float dx = x - M.X[i], dz = z - M.Z[i], a = dx * cs - dz * sn, b = dx * sn + dz * cs; if (sp > 0) { M.V[i] += Math.Clamp(sp - M.V[i], -2 * acc, acc); float la = Math.Clamp(a * .8f, -.5f, .5f) * C.DT; M.X[i] += sn * M.V[i] * C.DT + cs * la; M.Z[i] += cs * M.V[i] * C.DT - sn * la; }
                else { float d = M0.Hyp(dx, dz), v = d > .12f ? MathF.Min(1.1f, d * 1.5f) : 0; M.V[i] = v; if (v > 0) { M.X[i] += dx / d * v * C.DT; M.Z[i] += dz / d * v * C.DT; } }
            }
        }
    }
    internal static Battle Mk(int map, uint seed, bool serial, params Spec[] specs)
    {
        lock (_lk)
        {
            _specs = [.. specs]; Func<Battle, Unit, Brain> f = (b, u) => u.Id < _specs.Count ? new Go(b, u, _specs[u.Id]) : null; Battle.Brains.Insert(0, f); try
            {
                var s = new BattleSetup { MapFile = Paths.Map(map), Seed = seed }; int teams = specs.Max(q => q.Team) + 1; var ord = new List<Spec>(); for (int t = 0; t < teams; t++) { var F = new FactionSetup { Nation = "fr", Era = "nap", HomeZ = t == 0 ? -680 : 680 }; foreach (var q in specs) if (q.Team == t) { F.Units.Add(new UnitSetup { Kind = q.Kind, Men = q.Men, X = q.X, Z = q.Z, Dir = q.Dir }); ord.Add(q); } s.Factions.Add(F); } _specs = ord; return new Battle(s) { Serial = serial };
            }
            finally { Battle.Brains.Remove(f); }
        }
    }
    static string Find(Func<Kind, bool> f) => GameDb.Get.Kinds.First(f).Id;
    static string Foot => Find(k => k.Cls == Cls.Inf && !k.Modern && !k.Pike && !k.Spear); static string Pike => Find(k => k.Cls == Cls.Inf && k.Pike); static string Horse => Find(k => k.Cls == Cls.Cav && k.Horse && !k.Modern); static string Ele => Find(k => k.Big == BigK.Elephant); static string Char => Find(k => k.Big == BigK.Chariot && !k.Scy);
    internal static ulong Hash(Battle b) { ulong h = 14695981039346656037; void U(uint v) { h = (h ^ v) * 1099511628211; } var M = b.M; for (int i = 0; i < M.N; i++) { U(BitConverter.SingleToUInt32Bits(M.X[i])); U(BitConverter.SingleToUInt32Bits(M.Z[i])); U(BitConverter.SingleToUInt32Bits(M.V[i])); U(BitConverter.SingleToUInt32Bits(M.Stun[i])); U(M.Alive[i]); } return h; }
    // 一马平川的地方：m010 高加米拉，没有房子、树、坡的一块
    static readonly int Flat = 10; static (float x, float z) _fl; internal static (float x, float z) Field() { if (_fl != default) return _fl; var L = new LandState(LandData.Load(Paths.Map(Flat))); for (float r = 0; r < 420; r += 20) for (int a = 0; a < 24; a++) { float x = MathF.Sin(a * C.TAU / 24) * r, z = MathF.Cos(a * C.TAU / 24) * r; bool ok = true; for (float dz = -60; ok && dz <= 60; dz += 8) for (float dx = -60; dx <= 60; dx += 8) if (L.InBox(x + dx, z + dz, 6) >= 0 || L.At(x + dx, z + dz) != 0) { ok = false; break; } if (!ok) continue; foreach (var q in L.D.Rocks) if (q.R > .7f && M0.Hyp(q.X - x, q.Z - z) < 70) { ok = false; break; } if (ok) return _fl = (x, z); } return _fl = (0, 0); }

    // 敌人之间最深压进去多少、有几对；同队之间最近多少
    static (float deep, int pairs, float mate) Gap(Battle b) { var M = b.M; var g = new Grid(); g.Build(M); float deep = 0, mate = 9; int n = 0; for (int i = 0; i < M.N; i++) { if (!M.Here(i) || M.Stun[i] > b.T || M.Mnt[i] != Mount.Foot || M.In[i] >= 0) continue; foreach (int j in g.Around(M.X[i], M.Z[i], 1)) { if (j <= i || M.Stun[j] > b.T || M.Mnt[j] != Mount.Foot || M.In[j] >= 0) continue; float d = M0.Hyp(M.X[i] - M.X[j], M.Z[i] - M.Z[j]); if (b.Fac[b.Units[M.Un[i]].Fac].Team == b.Fac[b.Units[M.Un[j]].Fac].Team) mate = MathF.Min(mate, d); else if (d < .53f) { n++; deep = MathF.Max(deep, .53f - d); } } } return (deep, n, mate); }
    // 0 队里站到对面人背后去的：旁边半米内有个敌人比他还靠后半米多
    static int Cross(Battle b, float fx, float half) { var M = b.M; int n = 0, o = 0; foreach (var u in b.Units) if (u.Fac == 0) o = Math.Max(o, u.O + u.N0); for (int i = 0; i < o; i++) { if (!M.Here(i) || M.Stun[i] > b.T || MathF.Abs(M.X[i] - fx) > half) continue; for (int j = o; j < M.N; j++) if (M.Here(j) && M.Stun[j] <= b.T && MathF.Abs(M.X[j] - M.X[i]) < .4f && M.Z[i] > M.Z[j] + .5f) { n++; break; } } return n; }
    static void Run(Battle b, float sec, Action<Battle> each = null) { int n = (int)(sec * 20); for (int k = 0; k < n; k++) { b.Step(); b.Events.Clear(); each?.Invoke(b); } }
    // 只计真正那一刻里的碰撞：从所有系统走完位，到开始出手
    sealed class Watch : ISystem { public readonly Stopwatch Sw = new(); public readonly List<double> L = []; public void Start() { } public void Think() { } public void Move() => Sw.Restart(); public void Act() => L.Add(Sw.Elapsed.TotalMilliseconds); public void After() { } }
    static List<double> Clock(Battle b, float sec) { var w = new Watch(); b.Systems.Add(w); Run(b, sec); w.L.Sort(); return w.L; }

    internal static Spec[] Blocks(int menA, int rankA, int menB, int rankB, float v, int parts = 4)
    {
        var (x, z) = Field(); var l = new List<Spec>(); foreach (int t in new[] { 0, 1 }) { int men = t == 0 ? menA : menB, rk = t == 0 ? rankA : rankB, files = men / rk / parts; for (int p = 0; p < parts; p++) l.Add(new Spec { Kind = Foot, Team = t, Men = men / parts, Files = files, X = x + (p - (parts - 1) / 2f) * files * .75f, Z = z + (t == 0 ? -1.5f : 1.5f), Dir = t == 0 ? 0 : C.PI, Speed = v }); } return [.. l];
    }
    static void Push()
    {
        Console.WriteLine("== 两块人对推 =="); foreach (var (na, ra, nb, rb, name) in new[] { (2000, 20, 2000, 20, "2000 对 2000，都是 20 排"), (2000, 20, 1000, 10, "20 排推 10 排"), (2000, 16, 500, 4, "16 排推 4 排") })
        {
            var sp = Blocks(na, ra, nb, rb, 1.4f); var (fx, fz) = Field(); var b = Mk(Flat, 3, false, sp); float worst = 0; var M = b.M; Run(b, 30, q => { if (q.Tick % 20 == 0) worst = MathF.Max(worst, Gap(q).deep); }); var (deep, pairs, mate) = Gap(b); float fa = 0, fb = 0; int cross = 0; var za = new List<float>(); var zb = new List<float>(); for (int i = 0; i < M.N; i++) { if (!M.Here(i) || MathF.Abs(M.X[i] - fx) > 8) continue; if (b.Units[M.Un[i]].Fac == 0) za.Add(M.Z[i] - fz); else zb.Add(M.Z[i] - fz); } za.Sort(); zb.Sort(); fa = za[(int)(za.Count * .95f)]; fb = zb[(int)(zb.Count * .05f)]; float line = (fa + fb) / 2; cross = Cross(b, fx, 8);
            bool even = na / ra == nb / rb && ra == rb; Ok(deep < .16f && mate > .3f && cross == 0 && (even ? MathF.Abs(line) < 1.5f : line > (ra / rb >= 4 ? 4 : 2)), $"{name}：30 秒后交线移动 {line:f1} 米（{line / 30:f2} 米/秒），敌人最深压进 {deep:f2} 米（全程 {worst:f2}，{pairs} 对），穿到对面的 {cross} 人，同队最近 {mate:f2} 米，撞倒 {b.Bodies.Downs}");
        }
        // 盾墙：站着的四排人，十排人往上挤，谁也不该从中间钻过去
        { var (x, z) = Field(); var b = Mk(Flat, 5, false, new Spec { Kind = Foot, Team = 0, Men = 240, Files = 60, X = x, Z = z, Dir = 0, Sx = .7f, Sz = .9f, Init = (q, u) => { for (int i = u.O; i < u.O + u.N0; i++) q.M.ShAt[i] = ShieldAt.Locked; } }, new Spec { Kind = Foot, Team = 1, Men = 160, Files = 40, X = x, Z = z + 3, Dir = C.PI, Speed = 1.6f }); Run(b, 20); var M = b.M; int through = Cross(b, x, 19); Ok(through == 0, $"40×4 人顶 60×4 的盾墙 20 秒，穿过去 {through} 人，墙中段前排位移 {Enumerable.Range(20, 20).Average(k => M.Z[k] - z):f2} 米"); }
        // 站着不动的方阵不该自己抖
        { var (x, z) = Field(); var b = Mk(Flat, 5, false, new Spec { Kind = Pike, Team = 0, Men = 1000, Files = 50, X = x, Z = z, Sx = .48f, Sz = .6f }, new Spec { Kind = Foot, Team = 1, Men = 20, Files = 10, X = x, Z = z + 50, Dir = C.PI }); Run(b, 2); var X = (float[])b.M.X.Clone(); var Z = (float[])b.M.Z.Clone(); Run(b, 5); float m = 0; for (int i = 0; i < 1000; i++) m = MathF.Max(m, M0.Hyp(b.M.X[i] - X[i], b.M.Z[i] - Z[i])); Ok(m < .02f, $"间距 .48 米的密集方阵站 5 秒，最多挪了 {m * 100:f1} 厘米"); }
    }

    static void Cav()
    {
        Console.WriteLine("== 200 骑 9 米/秒冲过去 =="); var (x, z) = Field(); foreach (var (name, kind, ranks, sx, form) in new[] { ("散兵 2 排", Foot, 2, 2f, 2), ("普通步兵 4 排", Foot, 4, .75f, 0), ("普通步兵 10 排", Foot, 10, .75f, 0), ("长枪 8 排", Pike, 8, .75f, 0), ("长枪 8 排，从背后", Pike, 8, .75f, 3) })
        {
            int men = 480, files = men / ranks; var b = Mk(Flat, 7, false, new Spec { Kind = Horse, Team = 0, Men = 200, Files = 50, X = x, Z = z - 45, Dir = 0, Sx = 1.3f, Sz = 3.2f, Speed = 9, Mnt = Mount.Horse }, new Spec { Kind = kind, Team = 1, Men = men, Files = files, X = x, Z = z + (form == 3 ? 6 : 0), Dir = form == 3 ? 0 : C.PI, Sx = sx, Sz = .95f, Loose = form == 2 });
            var M = b.M; float vEnd = 0; bool first = true; Run(b, 7, q => { if (first && q.Units[0].Z > z + 6) { first = false; vEnd = q.Units[0].Speed; } }); int dead = 0, hd = 0, through = 0, front = 0, side = 0; for (int i = 200; i < M.N; i++) if (M.Alive[i] == 0) dead++; float back = z + ranks * .95f + 1; for (int i = 0; i < 200; i++) { if (M.Alive[i] == 0) hd++; else if (MathF.Abs(M.X[i] - x) > files * sx / 2) side++; else if (M.Z[i] > back) through++; else if (M.Z[i] < z) front++; } var B = b.Bodies; bool pike = kind == Pike && form == 0; float rf = B.Refused / MathF.Max(1, B.Refused + B.Went); float down = (float)B.Downs / men;
            Ok(pike ? rf is > .7f and < .95f && front > 2 * through : form == 2 ? through > 120 : form == 3 ? B.Refused == 0 : (ranks == 4 ? B.Downs is > 90 and < 330 : B.Downs > 40 && through < 25) && dead < men / 5, $"{name}：撞倒 {B.Downs}（{down:p0}），踩死撞死 {dead}（{(float)dead / men:p1}），冲过去 {through} 骑，停在前面 {front} 骑，旁边绕过 {side} 骑，不肯冲 {B.Refused}、照冲 {B.Went}{(first ? "" : $"，穿过时平均 {vEnd:f1} 米/秒")}");
        }
        { var b = Mk(Flat, 7, false, new Spec { Kind = Foot, Team = 0, Men = 20, Files = 20, X = x, Z = z, Sx = 3, Speed = 0 }, new Spec { Kind = Horse, Team = 1, Men = 20, Files = 20, X = x, Z = z + 30, Dir = C.PI, Sx = 3, Speed = 8.6f, Mnt = Mount.Horse }); float v0 = 9; Run(b, 4.5f, q => { v0 = MathF.Min(v0, q.Units[1].Speed); }); Ok(b.Bodies.Downs + b.Bodies.Crushed >= 17 && v0 > 6.5f, $"单骑 8.6 米/秒撞单个人 20 次：倒 {b.Bodies.Downs}，重伤和死 {b.Bodies.Crushed}，马最慢时 {v0:f1} 米/秒（physics.md：几乎必倒，撞死的约 2 %，踩中 12 %）"); }
    }

    static void Beasts()
    {
        Console.WriteLine("== 大象、战车、坦克 =="); var (x, z) = Field(); foreach (var (name, kind, mnt, n, v, sx, ranks, loose) in new[] { ("大象 16 头冲密集步兵", Ele, Mount.Elephant, 16, 4.8f, 6f, 8, false), ("大象 16 头冲长枪阵", Ele, Mount.Elephant, 16, 4.8f, 6f, 8, false), ("大象 16 头冲散兵", Ele, Mount.Elephant, 16, 4.8f, 6f, 3, true), ("战车 20 辆冲密集步兵", Char, Mount.Chariot, 20, 8.6f, 5f, 6, false) })
        {
            int men = 640, files = men / ranks; var b = Mk(Flat, 9, false, new Spec { Kind = kind, Team = 0, Men = n, Files = n, X = x, Z = z - 20, Sx = sx, Speed = v, Mnt = mnt }, new Spec { Kind = name.Contains("长枪") ? Pike : Foot, Team = 1, Men = men, Files = files, X = x, Z = z, Dir = C.PI, Sx = loose ? 1.6f : .75f, Sz = loose ? 2 : .95f, Loose = loose }); float vm = 99; Run(b, 9, q => vm = MathF.Min(vm, q.Units[0].Speed)); int dead = 0, ins = 0; var M = b.M; for (int i = n; i < M.N; i++) { if (M.Alive[i] == 0) { dead++; continue; } if (M.Stun[i] > b.T) continue; for (int k = 0; k < b.Bodies.BigN; k++) { ref var q = ref b.Bodies.Bigs_[k]; float dx = M.X[i] - q.X, dz = M.Z[i] - q.Z; if (MathF.Abs(dx * q.S + dz * q.C) < q.Hl - .3f && MathF.Abs(dx * q.C - dz * q.S) < q.Hw - .3f) ins++; } }
            Ok(ins <= 1 && (name.Contains("长枪") ? b.Bodies.Downs < 20 : b.Bodies.Downs + b.Bodies.Crushed > (loose ? 3 : 20)), $"{name}：撞倒 {b.Bodies.Downs}，踩死撞死 {dead}（每头每辆 {(float)dead / n:f1}），平均速度 {v:f1}，最慢时 {vm:f1}，站在它们身子里的 {ins}");
        }
        {
            var tank = GameDb.Get.Veh.Values.First(d => d.Trk && d.Wt > 25); var b = Mk(59, 4, false, new Spec { Kind = Foot, Team = 0, Men = 1, Files = 1, X = 0, Z = 0, Init = (q, u) => { u.Veh = new VehRec { Key = tank.Key, Hw = tank.Wid / 2, Hl = tank.Len / 2, Hh = tank.Hgt, Mass = tank.Wt * 1000 }; } }, new Spec { Kind = Foot, Team = 1, Men = 60, Files = 12, X = 0, Z = 12, Dir = C.PI, Loose = true, Sx = 1.5f, Sz = 3 }); var V = b.Units[0].Veh; var L = b.L; b.M.St[0] = Do.Off; var w = L.D.WireSegs.OrderBy(q => M0.Hyp(q.X, q.Z)).First(); // 坦克从铁丝网这头开到那头，撞倒一棵树
            void Drive(float x0, float z0, float dir, float v, float sec) { V.X = x0; V.Z = z0; V.Dir = dir; for (int k = 0; k < sec * 20; k++) { V.Px = V.X; V.Pz = V.Z; V.X += MathF.Sin(dir) * v * C.DT; V.Z += MathF.Cos(dir) * v * C.DT; b.Step(); b.Events.Clear(); } } float nx = -(w.Z1 - w.Z0), nz = w.X1 - w.X0, l = M0.Hyp(nx, nz); nx /= l; nz /= l; int g0 = L.WireGone.Count(q => q); Drive(w.X - nx * 10, w.Z - nz * 10, MathF.Atan2(nx, nz), 5, 4); int g1 = L.WireGone.Count(q => q); int t = Enumerable.Range(0, L.D.TrunkNext.Length).First(k => L.D.Trunk[k * 3 + 2] is < .16f && !L.Down(k) && L.InBox(L.D.Trunk[k * 3], L.D.Trunk[k * 3 + 1], 3) < 0); Drive(L.D.Trunk[t * 3], L.D.Trunk[t * 3 + 1] - 8, 0, 5, 3); bool down = L.Down(t);
            for (int i = 1; i < 61; i++) { b.M.X[i] = 300 + (i % 12 - 5.5f) * 1.2f; b.M.Z[i] = 300 + i / 12 * 1.4f; } Drive(300, 285, 0, 9, .05f); int c0 = b.Bodies.Crushed, d0 = b.Bodies.Downs; Drive(300, 285, 0, 9, 3); int ins = 0; for (int i = 1; i < 61; i++) if (b.M.Alive[i] != 0 && b.M.Stun[i] <= b.T && MathF.Abs(b.M.X[i] - V.X) < V.Hw - .2f && MathF.Abs(b.M.Z[i] - V.Z) < V.Hl - .2f) ins++;
            Ok(g1 > g0 && down && ins == 0, $"{tank.Key}（{tank.Wt:f0} 吨）：压断铁丝网 {g1 - g0} 段，推倒直径 {L.D.Trunk[t * 3 + 2] * 2:f2} 米的树 {(down ? "成功" : "没有")}；9 米/秒开过 60 个散开的人：撞倒 {b.Bodies.Downs - d0}，碾死撞死 {b.Bodies.Crushed - c0}，卡在车身里 {ins}");
        }
    }

    // 车压木栅、撞房子；人群从停着的坦克、大炮、飞机旁边挤过去
    static void Wrecks()
    {
        Console.WriteLine("== 车撞墙，人绕过停着的东西 =="); foreach (var (key, m, thin) in new[] { ("t34", 20, true), ("tig", 119, false), ("lan", 20, true) })
        {
            var d = GameDb.Get.Veh[key]; var b = Mk(m, 4, false, new Spec { Kind = Foot, Team = 0, Men = 1, Files = 1, X = 0, Z = 0, Init = (q, u) => { u.Veh = new VehRec { Key = key, Hw = d.Wid / 2, Hl = d.Len / 2, Hh = d.Hgt, Mass = d.Wt * 1000 }; q.M.Mnt[u.O] = Mount.Riding; } }, new Spec { Kind = Foot, Team = 1, Men = 1, Files = 1, X = 500, Z = 500 }); var V = b.Units[0].Veh; var L = b.L; int id = Enumerable.Range(0, L.Boxes.Count).First(k => { var q = L.Boxes[k]; return !q.Gone && q.Lo <= 0 && q.Pill < 0 && q.Thin == thin && (thin || q.Hs.Length > 0 && q.W > 3 && !L.D.Houses[q.Hs[0]].Hard && !L.D.Houses[q.Hs[0]].Cored); }); var o = L.Boxes[id]; float nx = o.S, nz = o.C, dir = MathF.Atan2(nx, nz); float v = MathF.Min(d.V, 5); int ev = 0; V.X = o.X - nx * (o.D + V.Hl + 4); V.Z = o.Z - nz * (o.D + V.Hl + 4); V.Dir = dir; bool gone = false; for (int k = 0; k < 60 && !gone; k++) { V.Px = V.X; V.Pz = V.Z; V.X += nx * v * C.DT; V.Z += nz * v * C.DT; b.Step(); foreach (var e in b.Events) if (e.T is EvT.WallHit or EvT.PanelFall or EvT.WallCut or EvT.Raze) ev++; b.Events.Clear(); gone = thin && L.Boxes[id].Gone; }
            bool heavy = d.Wt > 15; Ok(thin ? gone == heavy || !heavy : ev > 0, $"{key}（{d.Wt:f1} 吨，{v:f1} 米/秒）撞{(thin ? $"木栅：{(gone ? "撞倒" : "没倒")}" : $"房子（{L.D.Houses[o.Hs[0]].Mat.K}，{o.W * 2:f0}×{o.D * 2:f0} 米）：墙板、屋顶坏了 {ev} 处")}");
        }
        { var (x, z) = Field(); string gun = Find(k => k.Cls == Cls.Art && !k.Modern); var d = GameDb.Get.Veh["t34"]; var ak = GameDb.Get.Air.Keys.First(); var b = Mk(Flat, 6, false, new Spec { Kind = Foot, Team = 0, Men = 600, Files = 40, X = x, Z = z - 14, Sx = .8f, Speed = 1.4f }, new Spec { Kind = Foot, Team = 0, Men = 2, Files = 2, X = x - 60, Z = z, Init = (q, u) => { q.M.Mnt[u.O] = q.M.Mnt[u.O + 1] = Mount.Riding; u.Veh = new VehRec { Key = "t34", Hw = d.Wid / 2, Hl = d.Len / 2, Hh = d.Hgt, Mass = d.Wt * 1000, X = x - 6, Z = z, Px = x - 6, Pz = z, Dir = .5f }; u.Air = new AirRec { Key = ak }; u.Air.Planes.Add(new AirRec.Plane { X = x + 7, Z = z, Px = x + 7, Pz = z, Y = q.L.Y(x + 7, z), H = 1 }); } }, new Spec { Kind = gun, Team = 0, Men = 20, Files = 10, X = x, Z = z + 25, Init = (q, u) => { if (u.Guns == null || u.Guns.Length == 0) u.Guns = [new GunPiece()]; for (int g = 0; g < u.Guns.Length; g++) { var p = u.Guns[g]; p.X = p.Px = x + g * 3; p.Z = p.Pz = z + 2; p.Y = q.L.Y(p.X, p.Z); } } }); int bad = 0, big = 0; var M = b.M; Run(b, 36, q => { big = Math.Max(big, q.Bodies.BigN); for (int i = 0; i < 600; i++) for (int k = 0; k < q.Bodies.BigN; k++) { ref var g = ref q.Bodies.Bigs_[k]; float dx = M.X[i] - g.X, dz = M.Z[i] - g.Z; if (MathF.Abs(dx * g.S + dz * g.C) < g.Hl - .15f && MathF.Abs(dx * g.C - dz * g.S) < g.Hw - .15f) bad++; } }); int past = 0; for (int i = 0; i < 600; i++) if (M.Z[i] > z + 5) past++; Ok(bad == 0 && past > 560 && big >= 3, $"600 人绕过停着的坦克、飞机和 {b.Units[2].Guns.Length} 门炮（登记了 {big} 个大家伙）：身子重叠 {bad} 人次，过去了 {past} 人"); }
        { var D = LandData.Load(Paths.Map(103)); var q = D.Forts[0]; float cx = (q.X0 + q.X1) / 2, cz = (q.Z0 + q.Z1) / 2, r = MathF.Max(q.X1 - q.X0, q.Z1 - q.Z0) / 2 + 25; var b = Mk(103, 6, false, Enumerable.Range(0, 4).Select(k => new Spec { Kind = k < 3 ? Foot : Horse, Team = k & 1, Men = k < 3 ? 300 : 60, Files = 20, X = cx, Z = cz, Sx = r, Sz = r, Speed = 3, Wander = true, Loose = true, Mnt = k < 3 ? Mount.Foot : Mount.Horse }).ToArray()); var M = b.M; int gate = 0, thru = 0; bool In(float x, float z) => x > q.X0 && x < q.X1 && z > q.Z0 && z < q.Z1; Run(b, 60, w => { if (w.Tick < 3) return; for (int i = 0; i < M.N; i++) { if (!M.Here(i) || In(M.Px[i], M.Pz[i]) == In(M.X[i], M.Z[i])) continue; if (MathF.Abs(M.X[i] - cx) < 2) gate++; else thru++; } }); Ok(thru == 0 && gate > 0, $"方形堡 960 人乱走 60 秒：走门进出 {gate} 次，穿墙 {thru} 次"); }
    }

    static void Town()
    {
        Console.WriteLine("== 几千人在各种地图上乱走 60 秒 =="); foreach (var (m, men, horse) in new[] { (119, 3000, 300), (85, 3000, 0), (20, 2500, 300), (43, 2500, 300), (71, 3000, 0), (97, 2000, 200), (99, 2500, 300), (88, 3000, 0) })
        {
            var L0 = LandData.Load(Paths.Map(m)); var fo = L0.Forts.FirstOrDefault(); float cx = fo != null ? fo.X * .5f : 0, cz = fo != null ? fo.Z * .5f : 0; if (L0.Houses.Length > 60) { cx = L0.Houses.Average(h => h.X); cz = L0.Houses.Average(h => h.Z); } var sp = new List<Spec>(); for (int t = 0; t < 2; t++) for (int k = 0; k < 4; k++) sp.Add(new Spec { Kind = Foot, Team = t, Men = men / 8, Files = 20, X = cx, Z = cz, Sx = 170, Sz = 170, Speed = 3.2f, Wander = true, Loose = true }); if (horse > 0) for (int t = 0; t < 2; t++) sp.Add(new Spec { Kind = Horse, Team = t, Men = horse / 2, Files = 20, X = cx, Z = cz, Sx = 170, Sz = 170, Speed = 6, Wander = true, Mnt = Mount.Horse });
            var b = Mk(m, 21, false, [.. sp]); var M = b.M; var L = b.L; var hs = Enumerable.Range(0, L.D.Houses.Length).Where(h => L.D.Houses[h].Rooms != null).ToArray(); int put = 0; if (hs.Length > 0) for (int i = 0; i < 200; i++) { int h = hs[i % hs.Length]; var P = L.D.Houses[h].Rooms; var r = P.Rm[i % P.Rm.Length]; M.In[i] = (short)h; M.Rm[i] = (short)r.Id; M.Fl[i] = r.Y; L.D.Houses[h].World((r.X0 + r.X1) / 2, (r.Z0 + r.Z1) / 2, out M.X[i], out M.Z[i]); put++; }
            int box = 0, trunk = 0, wet = 0, jump = 0, fence = 0; var X = (float[])M.X.Clone(); var Z = (float[])M.Z.Clone(); var bad = ""; Run(b, 60, q => { for (int i = 0; i < M.N; i++) { if (!M.Here(i)) continue; float d = M0.Hyp(M.X[i] - X[i], M.Z[i] - Z[i]); if (d > 1.2f && q.Tick > 2) { jump++; if (bad == "") bad = $" 跳 {i} t{q.T:f1} ({X[i]:f1},{Z[i]:f1})→({M.X[i]:f1},{M.Z[i]:f1})"; } if (M.In[i] < 0 && q.Tick > 1) { foreach (int id in L.BoxesAt(M.X[i], M.Z[i])) { var o = L.Boxes[id]; if (!o.Gone && o.Pill < 0 && o.Lo <= 0 && o.Has(M.X[i], M.Z[i], 0)) { box++; if (bad == "") bad = $" 盒 {id} 人 {i} t{q.T:f1}"; } if (!o.Gone && o.Thin && o.Slab(X[i], Z[i], M.X[i], M.Z[i])) fence++; } if (L.Wet(M.X[i], M.Z[i])) wet++; } X[i] = M.X[i]; Z[i] = M.Z[i]; } });
            for (int i = 0; i < M.N; i++) if (M.Here(i) && M.In[i] < 0) for (int k = 0; k < L.D.TrunkNext.Length; k += 1) if (MathF.Abs(L.D.Trunk[k * 3] - M.X[i]) < 1 && M0.Hyp(L.D.Trunk[k * 3] - M.X[i], L.D.Trunk[k * 3 + 1] - M.Z[i]) < L.D.Trunk[k * 3 + 2]) trunk++; int outs = 0, at = 0; for (int i = 0; i < put; i++) { if (M.In[i] < 0) continue; var H = L.D.Houses[M.In[i]]; var P = H.Rooms; H.Local(M.X[i], M.Z[i], out float a, out float c); var r = P.Rm[M.Rm[i]]; bool door = r.Nb.Length > 0 || P.Exts.Any(o => o.R == r.Id); bool sill = P.Exts.Any(o => o.R == r.Id && M0.Hyp(a - o.Ox, c - o.Oz) < MathF.Max(.45f, o.W / 2) + .1f); if (sill) at++; if (!sill && (MathF.Abs(a) > P.Ix + 1.2f || MathF.Abs(c) > P.Iz + 1.2f) || !door && (a < r.X0 || a > r.X1 || c < r.Z0 || c > r.Z1)) outs++; }
            Ok(box == 0 && trunk == 0 && wet == 0 && fence == 0 && jump <= 3 && outs == 0, $"{Skirmish.Maps[m].Id}：{M.N} 人，在盒子里 {box} 次、穿过木栅 {fence}、在树干里 {trunk}、在深水里 {wet}、一刻跳出 1.2 米以上 {jump}，屋里 {put} 人：站在大门外沿 {at}，穿墙出去 {outs}{bad}");
        }
    }

    internal static Spec[] Big() { var (x, z) = Field(); var l = Blocks(4000, 10, 4000, 10, 1.4f, 8).ToList(); for (int t = 0; t < 2; t++) { l.Add(new Spec { Kind = Horse, Team = t, Men = 1000, Files = 100, X = x + (t == 0 ? -1 : 1) * 60, Z = z + (t == 0 ? -40 : 40), Dir = t == 0 ? 0 : C.PI, Sx = 1.2f, Sz = 3, Speed = 7, Mnt = Mount.Horse }); l.Add(new Spec { Kind = Ele, Team = t, Men = 16, Files = 16, X = x, Z = z + (t == 0 ? -30 : 30), Dir = t == 0 ? 0 : C.PI, Sx = 7, Speed = 3, Mnt = Mount.Elephant }); } return [.. l]; }
    // 每刻在车辆移动那一步做点什么
    sealed class Each(Battle b, Action<Battle> f) : ISystem { public void Start() { } public void Think() { } public void Move() => f(b); public void Act() { } public void After() { } }
    static void Tank(Unit u, string key, float x, float z, float dir) { var d = GameDb.Get.Veh[key]; u.Veh = new VehRec { Key = key, Hw = d.Wid / 2, Hl = d.Len / 2, Hh = d.Hgt, Mass = d.Wt * 1000, X = x, Z = z, Px = x, Pz = z, Dir = dir }; }
    // 少见的情形：倒车、还没上场的车、树林里的大象、地图边上、坐标坏了的人、只有两个人、八方混战
    static void Odd()
    {
        Console.WriteLine("== 少见的情形 =="); var (x, z) = Field(); int[] hit = new int[2]; float slide = 0; int inside = 0, mid = 0; for (int back = 0; back < 2; back++)
        {
            var b = Mk(Flat, 4, false, new Spec { Kind = Foot, Team = 0, Men = 1, Files = 1, X = x + 200, Z = z, Init = (q, u) => { Tank(u, "t34", x, z - 14, back == 0 ? 0 : C.PI); q.M.Mnt[u.O] = Mount.Riding; } }, new Spec { Kind = Foot, Team = 1, Men = 120, Files = 12, X = x, Z = z + 8, Dir = C.PI, Sx = .7f, Sz = .8f }); var V = b.Units[0].Veh; b.Systems.Add(new Each(b, q => { V.Px = V.X; V.Pz = V.Z; V.Z += 7 * C.DT; })); var M = b.M; var was = new float[M.N]; Run(b, 5, q => { for (int i = 1; i < M.N; i++) { float w0 = was[i]; was[i] = M.Stun[i]; if (!M.Here(i)) continue; if (w0 > q.T && MathF.Abs(M.X[i] - M.Px[i]) + MathF.Abs(M.Z[i] - M.Pz[i]) is > .02f and var s) slide = MathF.Max(slide, s); if (M.Stun[i] <= q.T && MathF.Abs(M.X[i] - V.X) < V.Hw - .25f && MathF.Abs(M.Z[i] - V.Z) < V.Hl - .25f) inside++; } }); hit[back] = b.Bodies.Downs + b.Bodies.Crushed;
        }
        { var b = Mk(Flat, 4, false, new Spec { Kind = Foot, Team = 0, Men = 1, Files = 1, X = x + 200, Z = z, Init = (q, u) => { Tank(u, "t34", x, z - 14, 0); q.M.Mnt[u.O] = Mount.Riding; } }, new Spec { Kind = Foot, Team = 1, Men = 60, Files = 10, X = x, Z = z + 4, Dir = C.PI, Sx = .8f, Sz = 1, Loose = true }); var V = b.Units[0].Veh; b.Systems.Add(new Each(b, q => { V.Px = V.X; V.Pz = V.Z; V.Z += 7 * C.DT; })); var M = b.M; var was = new float[M.N]; Run(b, 4, q => { for (int i = 1; i < M.N; i++) { if (!M.Here(i)) continue; float s = MathF.Abs(M.X[i] - M.Px[i]) + MathF.Abs(M.Z[i] - M.Pz[i]); if (was[i] > q.T && s > .02f) slide = MathF.Max(slide, s); if (M.Stun[i] <= q.T && s > .08f && MathF.Abs(M.Z[i] - V.Z) > V.Hl + 1) { M.Stun[i] = q.T + 3; mid++; } was[i] = M.Stun[i]; } }); } // 正往旁边闪的时候被枪弹打倒
        Ok(hit[0] > 5 && hit[1] > hit[0] / 2 && slide == 0 && mid > 5 && inside == 0, $"T-34 以 7 米/秒开过 120 人：往前开撞倒碾到 {hit[0]}，倒着开 {hit[1]}；闪到一半被打倒的 {mid} 人，倒下以后一刻最多挪 {slide:f2} 米，卡在车里 {inside} 人次");
        { var b = Mk(Flat, 4, false, new Spec { Kind = Foot, Team = 0, Men = 100, Files = 20, X = x, Z = z - 6, Speed = 1.4f }, new Spec { Kind = Foot, Team = 1, Men = 2, Files = 2, X = x + 60, Z = z, Init = (q, u) => { Tank(u, "t34", x, z, 0); u.State = UState.Wait; } }); int big = 0; Run(b, 8, q => big = Math.Max(big, q.Bodies.BigN)); Ok(big == 0, $"还没上场的坦克不挡路：登记了 {big} 个大家伙"); }
        { // 大象在最密的树林里走
            int map = 121; var D = LandData.Load(Paths.Map(map)); int nt = D.TrunkNext.Length, best = 0; float bx = 0, bz = 0; for (int k = 0; k < nt; k += 7) { float tx = D.Trunk[k * 3], tz = D.Trunk[k * 3 + 1]; if (MathF.Abs(tx) > 500 || MathF.Abs(tz) > 500) continue; int c = 0; for (int j = 0; j < nt; j++) if (D.Trunk[j * 3 + 2] > .18f && MathF.Abs(D.Trunk[j * 3] - tx) < 30 && MathF.Abs(D.Trunk[j * 3 + 1] - tz) < 30) c++; if (c > best) { best = c; bx = tx; bz = tz; } }
            var b = Mk(map, 8, false, new Spec { Kind = Ele, Team = 0, Men = 12, Files = 4, X = bx, Z = bz, Sx = 25, Sz = 25, Speed = 2, Wander = true, Mnt = Mount.Elephant }, new Spec { Kind = Foot, Team = 1, Men = 1, Files = 1, X = bx + 200, Z = bz }); var M = b.M; int bad = 0, n = 0; Run(b, 40, q => { if (q.Tick < 20) return; for (int i = 0; i < 12; i++) { if (!M.Here(i)) continue; n++; for (int k = 0; k < nt; k++) if (MathF.Abs(D.Trunk[k * 3] - M.X[i]) < 2 && !q.L.Down(k) && M0.Hyp(D.Trunk[k * 3] - M.X[i], D.Trunk[k * 3 + 1] - M.Z[i]) < D.Trunk[k * 3 + 2] + 1.275f - .03f) { bad++; break; } } }); Ok(bad < n / 50, $"m{map:d3} 12 头大象在树林里（60×60 米 {best} 棵粗树）走 40 秒：{n} 头次里身子进到树干 {bad}");
        }
        { string err = ""; int far = 0, nan = 0; try { var b = Mk(59, 2, false, Enumerable.Range(0, 4).Select(k => new Spec { Kind = k == 3 ? Horse : Foot, Team = k & 1, Men = 100, Files = 20, X = k < 2 ? k == 0 ? -690 : 690 : 0, Z = k < 2 ? 0 : k == 2 ? -690 : 690, Dir = k == 0 ? -C.PI / 2 : k == 1 ? C.PI / 2 : k == 2 ? C.PI : 0, Speed = 6, Mnt = k == 3 ? Mount.Horse : Mount.Foot }).ToArray()); int o = b.Units[0].O; Run(b, 20, q => { if (q.Tick == 5) q.M.X[o + 7] = float.NaN; }); for (int i = 0; i < b.M.N; i++) { if (float.IsNaN(b.M.X[i]) || float.IsNaN(b.M.Z[i]) || float.IsNaN(b.M.V[i])) nan++; if (MathF.Abs(b.M.X[i]) > 781 || MathF.Abs(b.M.Z[i]) > 781) far++; } var t = Mk(59, 2, false, new Spec { Kind = Foot, Team = 0, Men = 1, Files = 1, X = 0, Z = -5, Speed = 1 }, new Spec { Kind = Foot, Team = 1, Men = 1, Files = 1, X = 0, Z = 5, Dir = C.PI, Speed = 1 }); if (b.Bodies.Bad != 1) err = $"坏坐标记了 {b.Bodies.Bad} 次"; Run(t, 10); if (Gap(t).deep > .05f) err = "两个人叠在一起"; } catch (Exception e) { err = e.GetType().Name + " " + e.StackTrace?.Split('\n')[0].Trim(); } Ok(err == "" && nan == 0 && far == 0, $"往地图外跑 20 秒、一个人的坐标坏成 NaN、一对一：别人被带坏 {nan}，跑出 781 米 {far}（先收进 780 米以内再互相推，所以会多出几十厘米；格子表到 800 米） {err}"); }
        foreach (int m in new[] { 59, 119, 79 }) // 八方混战：步兵、骑兵、大象、坦克、炮，一直挨炸
        {
            Battle War(bool ser, List<Ev> all)
            {
                var L0 = LandData.Load(Paths.Map(m)); float cx = L0.Houses.Average(h => h.X), cz = L0.Houses.Average(h => h.Z); string gun = Find(k => k.Cls == Cls.Art && !k.Modern); var sp = new List<Spec>(); for (int t = 0; t < 8; t++) { int k = t; sp.Add(new Spec { Kind = Foot, Team = t, Men = 180, Files = 20, X = cx, Z = cz, Sx = 70, Sz = 70, Speed = 2.5f, Wander = true, Loose = true }); sp.Add(new Spec { Kind = Horse, Team = t, Men = 30, Files = 10, X = cx, Z = cz, Sx = 70, Sz = 70, Speed = 6, Wander = true, Mnt = Mount.Horse }); if (t % 2 == 0) sp.Add(new Spec { Kind = Ele, Team = t, Men = 3, Files = 3, X = cx, Z = cz, Sx = 70, Sz = 70, Speed = 3, Wander = true, Mnt = Mount.Elephant }); sp.Add(new Spec { Kind = Foot, Team = t, Men = 1, Files = 1, X = cx + 300, Z = cz, Init = (q, u) => { Tank(u, "t34", cx + (k % 4 - 1.5f) * 35, cz + (k / 4 - .5f) * 60, k * .8f); q.M.Mnt[u.O] = Mount.Riding; } }); sp.Add(new Spec { Kind = gun, Team = t, Men = 8, Files = 8, X = cx + k * 9 - 30, Z = cz + 40 }); }
                var b = Mk(m, 17, ser, [.. sp]); var M = b.M; var hs = Enumerable.Range(0, L0.Houses.Length).Where(h => L0.Houses[h].Rooms != null && MathF.Abs(L0.Houses[h].X - cx) < 80 && MathF.Abs(L0.Houses[h].Z - cz) < 80).ToArray(); if (hs.Length > 0) for (int i = 0; i < 120; i++) { int h = hs[i % hs.Length]; var P = L0.Houses[h].Rooms; var r = P.Rm[i % P.Rm.Length]; M.In[i] = (short)h; M.Rm[i] = (short)r.Id; M.Fl[i] = r.Y; L0.Houses[h].World((r.X0 + r.X1) / 2, (r.Z0 + r.Z1) / 2, out M.X[i], out M.Z[i]); }
                b.Systems.Add(new Each(b, q => { foreach (var u in q.Units) if (u.Veh is { } v) { v.Px = v.X; v.Pz = v.Z; float s = (q.Tick / 60 + u.Id) % 3 == 0 ? -3 : 6; v.Dir += .02f; v.X += MathF.Sin(v.Dir) * s * C.DT; v.Z += MathF.Cos(v.Dir) * s * C.DT; } if (q.Tick % 4 != 0) return; var r = q.Rng(5, Use.Setup); float x = cx + r.R(-70, 70), z = cz + r.R(-70, 70); q.L.ByFac = (byte)r.I(8); q.L.Blast(q, new(x, q.L.Y(x, z) + .3f, z), 6.9f, false, -1); q.L.Dig(q, x, z, 2, .8f); if (r.P(.2f)) q.L.Ignite(q, new(x, q.L.Y(x, z) + 1, z), 3); }));
                for (int k = 0; k < 500; k++) { b.Step(); all.AddRange(b.Events); b.Events.Clear(); } return b;
            }
            var ev = new List<Ev>(); var a = War(true, ev); var c = War(false, []); var view = new LandState(a.L.D); foreach (var e in ev) view.Apply(e); int lost = 0, buried = 0; for (int i = 0; i < a.M.N; i++) { if (a.M.Alive[i] == 0) lost++; else if (a.M.In[i] >= 0 && a.L.Razed(a.M.In[i])) buried++; } int fell = ev.Count(e => e.T == EvT.Raze); Ok(Hash(a) == Hash(c) && a.L.Hash() == c.L.Hash() && view.Hash() == a.L.Hash() && buried == 0 && !Enumerable.Range(0, a.M.N).Any(i => float.IsNaN(a.M.X[i])), $"m{m:d3} 八方 {a.M.N} 人、8 辆坦克、12 头大象，挨炸 25 秒：串行并行{(Hash(a) == Hash(c) && a.L.Hash() == c.L.Hash() ? "相同" : "不同")}，画面{(view.Hash() == a.L.Hash() ? "相同" : "不同")}；塌 {fell} 栋，死伤 {lost}，塌了的房子里还算有人 {buried}，撞倒 {a.Bodies.Downs}");
        }
        { var b = Mk(Flat, 13, true, Big()); Run(b, 5); var al = new List<long>(); long s = 0; b.Systems.Add(new Alloc(() => s = GC.GetAllocatedBytesForCurrentThread(), () => al.Add(GC.GetAllocatedBytesForCurrentThread() - s))); al.Capacity = 500; b.Events.Capacity = 20000; Run(b, 5); al.Sort(); Ok(al[al.Count / 2] < 256, $"{b.M.N} 人的碰撞（单线程）每刻分配 中位 {al[al.Count / 2]} 字节，最多 {al[^1]}"); }
    }
    sealed class Alloc(Action a, Action z) : ISystem { public void Start() { } public void Think() { } public void Move() => a(); public void Act() => z(); public void After() { } }

    static void Same()
    {
        Console.WriteLine("== 串行和并行 =="); var a = Mk(Flat, 13, true, Big()); var b = Mk(Flat, 13, false, Big()); int first = -1; for (int k = 0; k < 300; k++) { a.Step(); b.Step(); if (first < 0 && k % 10 == 9 && Hash(a) != Hash(b)) first = k; a.Events.Clear(); b.Events.Clear(); } var c = Mk(Flat, 13, false, Big()); for (int k = 0; k < 300; k++) { c.Step(); c.Events.Clear(); } Ok(Hash(a) == Hash(b) && Hash(b) == Hash(c), $"{a.M.N} 人（步兵、骑兵、大象）300 刻：串行 {Hash(a):x16} 并行 {Hash(b):x16} 再来一次 {Hash(c):x16}{(first >= 0 ? $"，第 {first} 刻开始不同" : "")}");
    }
    static void Speed()
    {
        Console.WriteLine("== 速度 =="); foreach (bool ser in new[] { false, true }) { var b = Mk(Flat, 13, ser, Big()); Run(b, 4); var l = Clock(b, 12); var g = Gap(b); double med = l[l.Count / 2], p95 = l[(int)(l.Count * .95)]; Ok(ser || med < 2.5, $"{b.M.N} 人挤在一起（{(ser ? "单线程" : "多线程")}）：每刻 中位 {med:f2} 毫秒，95% {p95:f2}，最慢 {l[^1]:f2}；敌人最深压进 {g.deep:f2} 米"); }
        { var b = Mk(119, 13, false, Enumerable.Range(0, 20).Select(k => new Spec { Kind = Foot, Team = k % 2, Men = 500, Files = 20, X = 0, Z = 0, Sx = 300, Sz = 300, Speed = 3, Wander = true, Loose = true }).ToArray()); Run(b, 3); var l = Clock(b, 5); Ok(l[l.Count / 2] < 2.5, $"{b.M.N} 人在京都街巷里跑：每刻 中位 {l[l.Count / 2]:f2} 毫秒，95% {l[(int)(l.Count * .95)]:f2}"); }
    }

    public static int Run(string[] a) { _bad = 0; var sw = Stopwatch.StartNew(); string f = a.Length > 0 ? a[0] : ""; foreach (var (n, t) in new (string, Action)[] { ("push", Push), ("cav", Cav), ("beast", Beasts), ("wreck", Wrecks), ("town", Town), ("odd", Odd), ("same", Same), ("speed", Speed) }) if (n.Contains(f)) t(); Console.WriteLine($"用时 {sw.Elapsed.TotalSeconds:f1} 秒，{(_bad == 0 ? "全部通过" : $"{_bad} 项失败")}"); return _bad == 0 ? 0 : 1; }
}