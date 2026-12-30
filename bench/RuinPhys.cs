using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Numerics; using Era.Sim;
namespace Era.Bench;
// 弹道模块接上真的房屋破坏模块：单线程多线程、画面重放、压死的人算谁的、树、坑、矮墙
public static class RuinPhys
{
    sealed class Nb(Battle b, Unit u) : Brain(b, u) { public readonly Dictionary<(Cause, int), int> By = []; public override void Deploy() { var M = B.M; U.Files = 10; U.Ranks = Math.Max(1, U.N0 / 10); U.Hw = 5; U.Hd = 5; for (int k = 0; k < U.N0; k++) { int i = U.O + k; U.Spot((k % 10 - 4.5f) * 1.2f, (k / 10 - 2) * 1.2f, out M.X[i], out M.Z[i]); M.Px[i] = M.X[i]; M.Pz[i] = M.Z[i]; M.Dir[i] = U.Dir; M.In[i] = -1; M.Mnt[i] = Mount.Foot; } } public override bool Cmd(in Order o) => false; public override void Think() { } public override void OnLoss(in Loss l) { var k = (l.By, l.ByUnit); By[k] = By.GetValueOrDefault(k) + 1; } }
    static Battle Mk(string map, bool ser) { var db = GameDb.Get; var S = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = 11, TimeLimit = 1e9f }; for (int f = 0; f < 4; f++) { var F = new FactionSetup { Nation = db.NatOrder[f], Era = db.Eras[0].Key, Team = f }; for (int k = 0; k < 10; k++) F.Units.Add(new UnitSetup { Kind = db.Kinds.First(q => q.Cls == Cls.Inf && !q.Modern && q.Big == BigK.No).Id, Men = 50, X = (f % 2 * 2 - 1) * (40 + k * 18), Z = (f / 2 * 2 - 1) * (30 + k % 5 * 25), Dir = f }); S.Factions.Add(F); }
        var b = new Battle(S) { Serial = ser }; var M = b.M; var hs = b.L.D.Houses; if (hs.Length > 0) for (int i = 0; i < M.N; i += 3) { int h = i / 3 % hs.Length; if (hs[h].Rooms == null) continue; M.In[i] = (short)h; M.Rm[i] = 0; M.X[i] = M.Px[i] = hs[h].X; M.Z[i] = M.Pz[i] = hs[h].Z; M.Y[i] = M.Py[i] = hs[h].By; } return b; }
    static ulong H(Battle b) { ulong h = 14695981039346656037; void Q(uint v) { h = (h ^ v) * 1099511628211; } var M = b.M; for (int i = 0; i < M.N; i++) { Q(M.Alive[i]); Q(M.Wounds[i]); Q((uint)M.In[i]); Q(BitConverter.SingleToUInt32Bits(M.Stun[i])); Q(BitConverter.SingleToUInt32Bits(M.X[i])); } foreach (var p in b.Phys.Live) { Q((uint)p.Id); Q(BitConverter.SingleToUInt32Bits(p.P.X)); Q(BitConverter.SingleToUInt32Bits(p.P.Y)); } return h; }
    public static int Run(string[] a)
    {
        Registry.Init(); Battle.Commanders = null; Battle.Mods.Clear(); Battle.Brains.Insert(0, (b, u) => new Nb(b, u)); int bad = 0; var P = PhysDb.Get; var am = P.Ammo.Where(q => q.Kind != Contact2.Blunt || q.Burst >= 0).ToArray(); Console.WriteLine($"弹药 {P.Ammo.Length} 种，爆炸 {P.Bursts.Length} 种");
        foreach (string m in a.Length > 0 ? a : ["m059", "m085", "m119", "m099", "m121", "m117", "m038"])
        {
            ulong[] h = new ulong[2], l = new ulong[2]; string info = ""; for (int v = 0; v < 2; v++)
            {
                var b = Mk(m, v == 0); var view = new LandState(b.L.D); var aim = new List<Vector2>(); foreach (var q in b.L.D.Houses) aim.Add(new(q.X, q.Z)); foreach (var q in b.L.D.Forts) aim.Add(new(q.X0, q.Z)); foreach (var q in b.L.D.Pills) aim.Add(new(q.X, q.Z)); foreach (var q in b.L.D.Low) { var p = q.L.Pt(q.L.Len / 2); aim.Add(new(p.x, p.z)); } for (int k = 0; k < b.L.D.Trunk.Length / 3; k += 97) aim.Add(new(b.L.D.Trunk[k * 3], b.L.D.Trunk[k * 3 + 1])); if (aim.Count == 0) aim.Add(default); var ev = new Dictionary<EvT, int>(); var ms = new List<double>(); int shots = 0; var use = new Dictionary<string, int>();
                for (int t = 0; t < 1600; t++)
                {
                    if (t < 1200) for (int q = 0; q < 6; q++) { var r = new Rand(3, t, q, Use.Aim); var c = aim[r.I(aim.Count)]; var A = am[r.I(am.Length)]; if (q == 0) A = am.Where(z => z.Burst >= 0 && P.Bursts[z.Burst].W > 1 && z.V0 > 0).ElementAt(r.I(am.Count(z => z.Burst >= 0 && P.Bursts[z.Burst].W > 1 && z.V0 > 0))); float x = c.X + r.Gauss() * 6, z0 = c.Y + r.Gauss() * 6, an = r.F() * C.TAU, el = r.R(.02f, .9f), y = b.L.Bare(x, z0) + r.R(.3f, 4); var d = new Vector3(MathF.Sin(an) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(an) * MathF.Cos(el)); int un = r.I(40); b.Phys.Fire(new Shot { P = new Vector3(x, y, z0) + d * 60, V = -d * MathF.Max(60, A.V0), Ammo = (short)A.Id, Man = -1, Un = un, Fac = b.Units[un].Fac, Tgt = -1, Fuse = A.Fuze == 3 ? r.R(.05f, 2) : 0 }); shots++; }
                    b.Events.Clear(); foreach (var u in b.Units) u.Out.Clear(); b.Grid.Build(b.M); var sw = Stopwatch.StartNew(); b.Step(); ms.Add(sw.Elapsed.TotalMilliseconds); foreach (var e in b.Events) { ev[e.T] = ev.GetValueOrDefault(e.T) + 1; view.Apply(e); if (e.T == EvT.Boom) { string k = "Boom" + e.C; use[k] = use.GetValueOrDefault(k) + 1; if (e.C == 2 && b.L.D.Houses.All(q => { q.Local(e.P.X, e.P.Z, out float lx, out float lz); return MathF.Abs(lx) > q.W / 2 + .5f || MathF.Abs(lz) > q.D / 2 + .5f; })) { bad++; Console.WriteLine($"  错 说在屋里炸，其实不在 {e.P}"); } } }
                }
                h[v] = H(b); l[v] = b.L.Hash(); if (view.Hash() != l[v]) { bad++; Console.WriteLine("  错 画面重放不一样"); } ms.Sort(); if (v == 0) { var by = b.Units.SelectMany(u => ((Nb)u.Brain).By).GroupBy(q => (q.Key.Item1, q.Key.Item2 >= 0)).Select(g => $"{g.Key.Item1}{(g.Key.Item2 ? "" : "（没主）")} {g.Sum(q => q.Value)}"); info = $"{shots} 发；{string.Join(" ", ev.OrderBy(e => e.Key).Select(e => e.Key + " " + e.Value))}；{string.Join(" ", use.OrderBy(q => q.Key).Select(q => q.Key + "=" + q.Value))}；倒下：{string.Join(" ", by)}；剩 {b.Phys.Live.Count}；一刻中位 {ms[800]:f2} 最慢 {ms[^1]:f1} 毫秒"; }
            }
            bool ok = h[0] == h[1] && l[0] == l[1]; if (!ok) bad++; Console.WriteLine($"{m} {(ok ? "一样" : "不一样！")} {h[0]:x16} {l[0]:x16} {info}");
        }
        Console.WriteLine($"{bad} 处不对"); return bad;
    }
}
