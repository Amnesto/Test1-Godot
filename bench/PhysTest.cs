using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

// 物理引擎的回归测试：phystest [只跑名字里带这个字的]。数值来自 docs/spec/physics.md 第 2、5、6、8、13、15、16 节。有一项不对就返回 1
public static class PhysTest
{
    static int _bad, _n; static string _only; static PhysDb Db; static readonly Dictionary<string, AmmoDef> A = []; static readonly Dictionary<string, short> Bd = [], Ml = [], Bu = []; static readonly Dictionary<string, ArmourSet> Ar = []; static bool _loud;
    static void Say(string s) => Console.WriteLine(s);
    static bool Is(bool ok, string s) { _n++; if (!ok) _bad++; if (!ok || _loud) Say((ok ? "  对  " : "  错  ") + s); return ok; }
    static bool Near(string s, double got, double want, double rel, double abs = 0) => Is(Math.Abs(got - want) <= Math.Abs(want) * rel + abs, $"{s}：{got:g4}，应为 {want:g4}（±{rel * 100:g3}%{(abs > 0 ? " ±" + abs : "")}）");
    static bool In(string s, double got, double lo, double hi) => Is(got >= lo && got <= hi, $"{s}：{got:g4}，应在 {lo:g4}..{hi:g4}");

    public static int Run(string[] a)
    {
        _only = a.Length > 0 && a[0] != "-v" ? a[0] : null; _loud = a.Contains("-v"); Defs(); Registry.Init(); Battle.Commanders = null; Battle.Mods.Clear(); Battle.Brains.Insert(0, (b, u) => new Tb(b, u)); var sw = Stopwatch.StartNew();
        foreach (var (n, f) in new (string, Action)[] { ("law", Law), ("range", Ranges), ("table", Table), ("wound", Wounds), ("armour", Armour), ("guns", Guns), ("cross", Cross), ("aim", AimT), ("phit", Phit), ("friend", Friend), ("shot", RoundShot), ("canister", Canister), ("blast", BlastT), ("melee", MeleeT), ("fire", FireT), ("expect", ExpectT), ("missile", Missile), ("house", HouseT), ("maps", MapsT), ("same", Same), ("speed", Speed) })
        { if (_only != null && !n.Contains(_only)) continue; int b0 = _bad, n0 = _n; var t = Stopwatch.StartNew(); Say($"[{n}]"); try { f(); } catch (Exception e) { _bad++; Say("  错  抛出异常：" + e); } Say($"  {n}：{_n - n0} 项，{_bad - b0} 项不对，{t.ElapsedMilliseconds} 毫秒"); }
        Say($"共 {_n} 项，{_bad} 项不对，{sw.Elapsed.TotalSeconds:f1} 秒"); return _bad > 0 ? 1 : 0;
    }

    // ---- 测试自带的弹药、护甲、兵器，接在正式数据后面，不影响正式数据 ----
    static AmmoDef Am(string k, double kg, double mm, DragShape s, double f, double v0, Contact2 c, double dc, double q, double af = 0, Action<AmmoDef> set = null) { var a = new AmmoDef { Key = "t_" + k, Name = k, M = (float)kg, DRef = (float)mm * .001f, Shape = s, F = (float)f, V0 = (float)v0, Kind = c, Dc = (float)dc * .001f, Q = (float)q, Sup = 1 }; if (af > 0) a.AFlesh = (float)(af * Math.PI / 4 * a.Dc * a.Dc); set?.Invoke(a); A[k] = a; return a; }
    static ArmourSet Set(string k, float[] p, float[] e, float[] b, float[] f, float[] cov, float[] de, float pad) { var s = new ArmourSet { Key = k, Pad = pad }; for (int i = 0; i < 6; i++) { s.P[i] = p[i]; s.E[i] = e[i]; s.B[i] = b[i]; s.F[i] = f[i]; s.Cover[i] = s.CoverRear[i] = cov[i]; s.DE[i] = de[i]; } Ar[k] = s; return s; }
    static void Defs()
    {
        Db = PhysDb.Get; DragShape S = DragShape.Sphere, G1 = DragShape.G1, G7 = DragShape.G7, K = DragShape.Const; Contact2 pt = Contact2.Point, ba = Contact2.Ball, sh = Contact2.Shot;
        Am("sling_st", .10, 42, S, 1, 38, Contact2.Blunt, 30, 5); Am("sling_pb", .045, 20, S, .8, 48, ba, 18, 2.6, 1.4); void St(AmmoDef a) { a.Sticks = true; a.Cut = 2; a.Sup = .3f; } Am("bow_self", .035, 9, K, 2.3, 48, pt, 10, 1.6, 0, St); Am("bow_comp", .040, 8.5, K, 2.2, 58, pt, 9, 1.35, 0, St); Am("bow_long", .060, 10.5, K, 2.3, 58, pt, 9, 1.25, 0, St); Am("xbow_w", .080, 12, K, 1.8, 58, pt, 10, 1.25, 0, St);
        Am("jav", .90, 20, K, 1.3, 20, pt, 14, 1.6, 0, St); Am("pil", 1.9, 28, K, 1.3, 17, pt, 11, 1.25, 0, St); Am("bal", 1.0, 30, K, 1.4, 65, pt, 18, 1.25, 0, St); Am("bal_st", 26, 270, S, 1, 50, Contact2.Blunt, 180, 5); Am("hgon", .050, 20, S, 1, 200, ba, 20, 2.6, 1.4); Am("arq", .017, 15, S, 1, 400, ba, 15.5, 2.6, 1.4); Am("mus16", .045, 19, S, 1, 450, ba, 19.5, 2.6, 1.4); Am("mus18", .0275, 17.5, S, 1, 450, ba, 17.8, 2.6, 1.4); Am("pist", .015, 15, S, 1, 250, ba, 15.2, 2.6, 1.4);
        Am("minie", .0324, 14.6, G1, .85, 290, ba, 15.5, 2.6, 1.4); Am("bl11", .025, 11, G1, .75, 430, ba, 12, 2.6, 1.4); Am("r88", .0147, 8.2, G1, .75, 620, ba, 8.5, 2.6, 3); Am("r98", .0128, 8.2, G7, 1.35, 785, ba, 8.4, 2.6, 3); Am("r06", .0098, 7.8, G7, 1.15, 853, ba, 7.8, 2.6, 3); Am("m80", .0095, 7.8, G7, 1.15, 838, ba, 7.8, 2.6, 3); Am("m43", .0079, 7.9, G7, 1.35, 715, ba, 7.9, 2.3, 3); Am("m855", .0040, 5.7, G7, 1.15, 930, ba, 5.7, 2.3, 4); Am("p9", .0075, 9, G1, .9, 390, ba, 10, 2.6, 1.3); Am("p45", .0149, 11.5, G1, .9, 280, ba, 13, 2.6, 1.3);
        Am("ap762", .0107, 7.8, G7, 1.2, 830, sh, 6.2, 2.17, 3); Am("hm127", .0483, 12.7, G7, 1.2, 818, sh, 10.9, 1.94, 3); Am("hm145", .0635, 14.5, G7, 1.2, 988, sh, 12.4, 1.94, 3); Am("c30", .40, 30, G7, 1.2, 970, sh, 20, 1.6, 1); Am("falc", .60, 48, S, 1, 380, sh, 48, 2.2, 1); Am("g6", 2.75, 90, S, 1, 430, sh, 90, 2.2, 1); Am("g12", 6, 118, S, 1, 430, sh, 118, 2.2, 1); Am("g24", 10.9, 142, S, 1, 450, sh, 142, 2.2, 1); Am("p2", 1.08, 40, G7, 1.35, 790, sh, 40, 1.25, 1); Am("m3", 6.63, 75, G7, 1.35, 619, sh, 75, 1.14, 1); Am("f34", 6.3, 76.2, G7, 1.35, 655, sh, 76.2, 1.38, 1); Am("k42", 6.8, 75, G7, 1.35, 925, sh, 75, 1.04, 1); Am("p17", 7.7, 76.2, G7, 1.35, 880, sh, 76.2, 1.03, 1); Am("k36", 10.2, 88, G7, 1.35, 773, sh, 88, 1.03, 1); Am("d10", 15.9, 100, G7, 1.35, 895, sh, 100, 1.30, 1); Am("d25", 25, 122, G7, 1.35, 781, sh, 122, 1.38, 1);
        Am("rod", 3.8, 25, K, .9, 1650, Contact2.Rod, 25, 1, 1, a => { a.P0 = 600; a.Vc = 1150; }); short Bs(string k, double w, double nf, double eff, int set, double bn = 0, double bm = 0, double cone = 0, double fire = 0) { var b = new BurstDef { Key = "t_" + k, Id = Db.Bursts.Length, W = (float)w, NFrag = (float)nf, FragEff = (float)eff, Set = (byte)set, BallN = (float)bn, BallM = (float)bm, Cone = (float)cone, Fire = (float)fire }; Db.Bursts = [.. Db.Bursts, b]; return Bu[k] = (short)b.Id; }
        short rpg = Bs("rpg", .4, 210, .3, 0), he75 = Bs("he75", .7, 700, .2, 0), he155 = Bs("he155", 6.9, 3000, .3, 0), gren = Bs("gren", .1, 250, .55, 0), mor81 = Bs("mor81", .6, 700, .2, 0), can12 = Bs("can12", 0, 0, 0, 1, 40, .07, .035), shr = Bs("shr", .05, 0, 0, 1, 260, .011, .14), bomb = Bs("bomb", .10, 30, .55, 1); Bs("fire", .02, 0, 0, 0, 0, 0, 0, 9);
        Am("rpg7", 2.3, 85, K, .35, 200, Contact2.Jet, 85, 1, 0, a => { a.P0 = 290; a.Burst = rpg; a.Fuze = 1; }); Am("atgm", 11, 125, K, .35, 115, Contact2.Jet, 125, 1, 0, a => { a.P0 = 380; a.Burst = rpg; a.Fuze = 1; a.Guide = Guide.Saclos; }); Am("he75", 5.4, 75, G1, .9, 550, sh, 75, 1.8, 1, a => { a.Burst = he75; a.Fuze = 1; a.TBreak = .4f; }); Am("he155", 43, 155, G7, 1.2, 560, sh, 155, 1.8, 1, a => { a.Burst = he155; a.Fuze = 1; a.TBreak = .4f; }); Am("he155d", 43, 155, G7, 1.2, 560, sh, 155, 1.8, 1, a => { a.Burst = he155; a.Fuze = 2; a.TBreak = .4f; }); Am("he155p", 43, 155, G7, 1.2, 560, sh, 155, 1.8, 1, a => { a.Burst = he155; a.Fuze = 4; a.TBreak = .4f; }); Am("mor81", 3.3, 81, K, .18, 150, sh, 81, 2.2, 1, a => { a.Burst = mor81; a.Fuze = 1; }); Am("gren", .5, 62, S, 1, 18, Contact2.Blunt, 62, 5, 0, a => { a.Burst = gren; a.Fuze = 3; });
        Am("can12", 4.5, 118, S, 1, 430, sh, 118, 2.2, 1, a => { a.Burst = can12; }); Am("shr", 6.5, 76, G1, 1, 500, sh, 76, 2.2, 1, a => { a.Burst = shr; a.Fuze = 3; }); Am("shell12", 4.5, 118, S, 1, 400, sh, 118, 2.2, 1, a => { a.Burst = bomb; a.Fuze = 3; });
        foreach (var a in A.Values) a.Id = 0; Db.Ammo = [.. Db.Ammo, .. A.Values]; for (int i = 0; i < Db.Ammo.Length; i++) Db.Ammo[i].Id = i;
        void Me(string k, Contact2 c, double r, double rm, double e, double emax, double fmax, double dc, double q, double cut) { var m = new MeleeDef { Key = "t_" + k, Id = Db.Melees.Length, Kind = c, Reach = (float)r, ReachMin = (float)rm, E = (float)e, EMax = (float)emax, FMax = (float)fmax, Dc = (float)dc * .001f, Q = (float)q, Cut = (float)cut, Cycle = 1 }; Db.Melees = [.. Db.Melees, m]; Ml[k] = (short)m.Id; }
        Me("sword", Contact2.Edge, 1.2, 0, 90, 130, 0, 30, 2.2, 2.5); Me("spear", pt, 2.4, 0, 110, 400, 4000, 16, 1.35, 2.5); Me("pike", pt, 5, 2.1, 110, 750, 5000, 14, 1.35, 2.5); Me("mace", Contact2.Blunt, 1.0, 0, 130, 160, 0, 40, 5, 1); Me("lance", pt, 3.4, 0, 120, 350, 5000, 16, 1.25, 2.5);
        float[] z6 = new float[6], one = [1, 1, 1, 1, 1, 1]; Set("none", z6, z6, z6, z6, z6, one, 0); Set("cloth", [.05f, .05f, .05f, .05f, .05f, .05f], [.05f, .05f, .05f, .05f, .05f, .05f], z6, [.05f, .05f, .05f, .05f, .05f, .05f], [0, 0, 1, 1, 1, 1], [.9f, .9f, .9f, .9f, .9f, .9f], 0);
        Set("lino", [.87f, 0, 1.45f, 1.45f, 0, .72f], [1.1f, 0, 1, 1, 0, .85f], [.87f, 0, .25f, .25f, 0, .72f], [.87f, 0, .5f, .5f, 0, .72f], [.8f, 0, 1, 1, 0, .4f], [.5f, 0, .35f, .35f, 0, .15f], 10);
        Set("mailJ", [1.1f, 1.31f, 1.74f, 1.74f, 1.74f, 1.31f], [1.4f, 1.6f, 2.2f, 2.2f, 2.2f, 1.6f], [1, .35f, .5f, .5f, .5f, .35f], [1.1f, .6f, .9f, .9f, .9f, .6f], [.75f, .8f, 1, 1, .8f, .7f], [.45f, .5f, .35f, .35f, .35f, .5f], 30);
        Set("plate", [1.9f, 1.31f, 1.63f, 1.63f, 1.2f, 1.2f], [2.2f, 1.6f, 1.9f, 1.9f, 1.4f, 1.4f], [1.7f, .35f, 1.5f, 1.5f, 1.1f, 1.1f], [1.9f, .6f, 1.6f, 1.6f, 1.2f, 1.2f], [.93f, .8f, .97f, .93f, .9f, .9f], [.4f, .5f, .1f, .1f, .1f, .1f], 30);
        Set("cuir", [0, 0, 2f, 2f, .65f, .65f], [0, 0, 2.4f, 2.4f, .56f, .56f], [0, 0, 2f, 2f, .15f, .15f], [0, 0, 2f, 2f, .35f, .35f], [0, 0, 1, .9f, .6f, .5f], [1, 1, .08f, .08f, .55f, .55f], 20); foreach (var s in Ar.Values) Db.Armours = [.. Db.Armours, s];
        var asp = new ShieldDef { Key = "t_round", W = .85f, H = .85f, P = .9f, E = 1.1f, B = .3f, Kg = 6 }; void Bo(string k, Mount m, string man, string beast = null, ShieldDef s = null) { var b = new BodyDef { Key = "t_" + k, Id = Db.Bodies.Length, Mount = m, Man = Ar[man], Beast = beast == null ? null : Ar[beast], Shield = s }; Db.Bodies = [.. Db.Bodies, b]; Bd[k] = (short)b.Id; }
        Bo("man", Mount.Foot, "none"); Bo("shield", Mount.Foot, "none", null, asp); Bo("mailJ", Mount.Foot, "mailJ"); Bo("plate", Mount.Foot, "plate"); Bo("horse", Mount.Horse, "none", "none"); Bo("ele", Mount.Elephant, "none", "none"); Bo("car", Mount.Chariot, "none", "none");
    }
    static WeaponDef Wp(string ammo, double pa, double sa, double su, double sm, double er = 0, double range = 800, bool high = false) { var w = new WeaponDef { Key = "t_" + ammo, Id = Db.Weapons.Length, Ammo = A[ammo], Pa = (float)pa, Sa = (float)sa, Su = (float)su, Sm = (float)sm, Er = (float)er, Range = (float)range, High = high }; Db.Weapons = [.. Db.Weapons, w]; return w; }

    // ---- 战场 ----
    sealed class Plan { public int Files = 1, Ranks = 1; public float Dx = .6f, Dz = 1, X, Z, Dir, Vx, Vz; public string Body = "man"; public Pose Pose; public ShieldAt ShAt; public byte Fac; public string Kind; }
    static readonly List<Plan> _plans = [];
    sealed class Tb(Battle b, Unit u) : Brain(b, u)
    {
        public readonly Plan P = u.Tag > 0 && u.Tag <= _plans.Count ? _plans[u.Tag - 1] : new Plan(); public int Lost, Stun, Wound, PressN; public float Press; public readonly int[] By = new int[16];
        public override void Deploy()
        {
            var M = B.M; var d = Db.Bodies[Bd[P.Body]]; U.Files = P.Files; U.Ranks = P.Ranks; U.Hw = P.Files * P.Dx / 2; U.Hd = P.Ranks * P.Dz / 2; U.Low = P.Pose == Pose.Crouch; U.Pinned = P.Pose == Pose.Prone; U.Horse = d.Mount == Mount.Horse; U.Big = d.Mount == Mount.Elephant ? BigK.Elephant : d.Mount == Mount.Chariot ? BigK.Chariot : BigK.No;
            for (int k = 0; k < U.N0; k++) { int i = U.O + k; U.Spot((k % P.Files - (P.Files - 1) / 2f) * P.Dx, ((P.Ranks - 1) / 2f - k / P.Files) * P.Dz, out M.X[i], out M.Z[i]); M.Px[i] = M.X[i]; M.Pz[i] = M.Z[i]; M.Dir[i] = U.Dir; M.Mnt[i] = d.Mount; M.Body[i] = (short)Bd[P.Body]; M.ShAt[i] = P.ShAt; M.Sta[i] = P.Pose; M.Shield[i] = d.Shield != null ? 1 : 0; M.In[i] = -1; }
        }
        public void Reset() { var M = B.M; for (int i = U.O; i < U.O + U.N0; i++) { M.Alive[i] = 1; M.Hp[i] = 1; M.Wounds[i] = 0; M.Stun[i] = -1; M.Dose[i] = 0; M.DeadT[i] = -1; M.St[i] = Do.Idle; } U.N = U.N0; U.State = UState.Ok; Lost = Stun = Wound = PressN = 0; Press = 0; Array.Clear(By); Deploy(); }
        public override bool Cmd(in Order o) => false; public override void Think() { } public override void Men() { if (P.Vx == 0 && P.Vz == 0) return; var M = B.M; for (int i = U.O; i < U.O + U.N0; i++) if (M.Alive[i] != 0) { M.X[i] += P.Vx * C.DT; M.Z[i] += P.Vz * C.DT; } }
        public override void OnLoss(in Loss l) { Lost++; By[(int)l.By]++; } public override void OnHurt(int m, Outcome o, Cause c) { if (o == Outcome.Stunned) Stun++; else Wound++; } public override void OnPress(float v, bool h, float x, float z, int u) { Press += v; PressN++; }
    }
    static Battle Make(string map, bool serial, params Plan[] ps)
    {
        _plans.Clear(); _plans.AddRange(ps); var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = 7, TimeLimit = 1e9f }; for (int f = 0; f < 2; f++) { var F = new FactionSetup { Nation = db.NatOrder[f], Era = db.Eras[0].Key, Team = f }; for (int i = 0; i < ps.Length; i++) if (ps[i].Fac == f) F.Units.Add(new UnitSetup { Kind = ps[i].Kind ?? db.Kinds.First(k => k.Cls == Cls.Inf && !k.Modern && k.Big == (ps[i].Body == "ele" ? BigK.Elephant : BigK.No)).Id, Men = ps[i].Files * ps[i].Ranks, X = ps[i].X, Z = ps[i].Z, Dir = ps[i].Dir, Tag = i + 1 }); s.Factions.Add(F); }
        return new Battle(s) { Serial = serial };
    }
    static Tb Br(Battle b, int k) => (Tb)b.Units.First(u => u.Tag == k + 1).Brain;
    static Phys _probe; static Phys Probe => _probe ??= Make("m010", true, new Plan { X = 0, Z = 0 }).Phys;                                 // 只算不打的时候用
    // 找一块平坦开阔的地：长 len 宽 wid，返回一端和方向
    static readonly Dictionary<string, (float x, float z, float dir)> _flat = [];
    static (float x, float z, float dir) Flat(string map, float len, float wid)
    {
        string key = $"{map}/{len}/{wid}"; if (_flat.TryGetValue(key, out var o)) return o; var L = new LandState(LandData.Load(Skirmish.Map(map).Path)); float best = 1e9f;
        for (int k = 0; k < 2400; k++)
        {
            var r = new Rand(5, k, 1, Use.Misc); float x = r.R(-560, 560), z = r.R(-560, 560), dir = r.R(-C.PI, C.PI), s = MathF.Sin(dir), c = MathF.Cos(dir), ex = x + s * len, ez = z + c * len; if (MathF.Abs(ex) > 560 || MathF.Abs(ez) > 560) continue; float y0 = L.Y(x, z), y1 = L.Y(ex, ez), dev = MathF.Abs(y1 - y0) * .6f; bool ok = true;
            for (float v = -wid / 2; v <= wid / 2 && ok; v += 5) { for (float u = 0; u <= len && ok; u += 5) { float px = x + s * u + c * v, pz = z + c * u - s * v; int q = L.At(px, pz); if (q is not (0 or 8)) ok = false; dev = MathF.Max(dev, MathF.Abs(L.Y(px, pz) - M0.Mix(y0, y1, u / len))); if (dev > best) ok = false; } var a = new Vector3(x + c * v, y0 + 2.2f, z - s * v); if (ok && L.Ray(a, new Vector3(ex + c * v, y1 + 2.2f, ez - s * v), out var h) && h.What != HitWhat.Ground) ok = false; } if (ok && dev < best) { best = dev; o = (x, z, dir); }
        }
        if (best > 50) throw new InvalidOperationException($"{map} 上找不到 {len}×{wid} 的平地"); return _flat[key] = o;
    }
    static Vector3 At((float x, float z, float dir) f, float fwd, float left, float up, LandState L) { float s = MathF.Sin(f.dir), c = MathF.Cos(f.dir), x = f.x + s * fwd + c * left, z = f.z + c * fwd - s * left; return new(x, L.Y(x, z) + up, z); }
    static Plan On((float x, float z, float dir) f, float fwd, int files, int ranks, int fac, bool back = false, string body = "man") { float s = MathF.Sin(f.dir), c = MathF.Cos(f.dir); return new Plan { X = f.x + s * fwd, Z = f.z + c * fwd, Dir = back ? M0.Wrap(f.dir + C.PI) : f.dir, Files = files, Ranks = ranks, Fac = (byte)fac, Body = body }; }
    static Vector3 Off(Vector3 v, float a, float b) { float sp = v.Length(), h = M0.Hyp(v.X, v.Z), yaw = MathF.Atan2(v.X, v.Z) + a, el = MathF.Atan2(v.Y, h) + b; return new(MathF.Sin(yaw) * MathF.Cos(el) * sp, MathF.Sin(el) * sp, MathF.Cos(yaw) * MathF.Cos(el) * sp); }
    // 按武器的人为误差打一发
    static bool Shoot(Battle b, WeaponDef w, Vector3 from, Vector3 to, int man, int un, byte fac, ref Rand r, bool high = false, float fuse = 0) { if (!b.Phys.Aim(w.Ammo, from, to, default, high, out var v, out _)) return false; bool aim = r.P(w.Pa); float s = MathF.Sqrt((aim ? w.Sa * w.Sa : w.Su * w.Su) + w.Sm * w.Sm); b.Phys.Fire(new Shot { P = from, V = Off(v, s * r.Gauss(), s * r.Gauss() + (aim ? 0 : .05f)), Ammo = (short)w.Ammo.Id, Man = man, Un = un, Fac = fac, Tgt = -1, Fuse = fuse }); return true; }
    static void Drain(Battle b, int max = 400, Action<Ev> on = null) { for (int k = 0; k < max && (k < 3 || b.Phys.Live.Count > 0); k++) { b.Events.Clear(); b.Step(); if (on != null) foreach (var e in b.Events) on(e); } }

    // ---- 公式 ----
    static float Vat(string k, double d) { Probe.At(A[k], (float)d, out float v, out _, out _); return v; }
    static float Mm(string k, float v, float s = Terminal.Mild, float cos = 1) { var a = A[k]; float q = Terminal.QOf(a), t = Terminal.Thick(.5f * a.M * v * v, q, a.Dc, s); return cos < 1 ? t * MathF.Pow(cos, Terminal.Nx(a.Kind) / 1.45f) : t; }
    static void Law()
    {
        double[] ar = [54, 147, 265, 403], mu = [361, 985, 1774, 2692]; for (int i = 0; i < 4; i++) { Near($"箭打穿 {i + 1} 毫米低碳钢要几焦", Terminal.EReq(1.35f, .009f, i + 1, Terminal.Mild), ar[i], .03); Near($"铅丸打穿 {i + 1} 毫米要几焦", Terminal.EReq(2.6f, .0191f, i + 1, Terminal.Mild), mu[i], .03); }
        Near("7.62×63 在 91 米", Mm("r06", Vat("r06", 91)), 11.2, .03); Near("7.62×63 在 183 米", Mm("r06", Vat("r06", 183)), 9.8, .03); Near("7.62 穿甲弹 91 米打薄硬钢", Mm("ap762", Vat("ap762", 91), 1.2f), 12.7, .03); Near("16 世纪手枪弹的极限", Terminal.Thick(.5f * .0096f * 438 * 438, 2.6f, .0123f, Terminal.Mild), 3.06, .03);
        double[] d = [100, 500, 1000, 2000], p = [162, 150, 136, 109], q = [132, 122, 110, 88]; for (int i = 0; i < 4; i++) { float v = Vat("k36", d[i]); Near($"88 毫米 {d[i]} 米垂直", Mm("k36", v, 1), p[i], .03); Near($"88 毫米 {d[i]} 米 30 度", Mm("k36", v, 1, .8660254f), q[i], .03); }
        var r = new Rand(1, 1, 1, Use.Hit); int thr = 0; for (int i = 0; i < 4000; i++) { var t = Terminal.Of(A["bow_long"], 58); if (Terminal.Plate(ref t, 1.5f, Terminal.Mild, 1, false, ref r) == Layer.Through) thr++; } In("长弓贴脸打 1.5 毫米低碳钢：正好在边上，穿过去的比例", thr / 4000.0, .3, .7);
        var rod = Terminal.Of(A["rod"], 1650); Terminal.Plate(ref rod, 300, 1, .5f, false, ref r); Is(rod.E == 0 || rod.P < 1, $"长杆 600 毫米打 60 度 300 毫米：剩 {rod.P:f0}"); In("长杆 2 公里穿深", Terminal.RodP(A["rod"], 1540), 500, 600);
        double[,] kpa = { { .1, 73, 22, 11, 6, 4, 2 }, { .7, 290, 67, 27, 14, 8, 4 }, { 2.2, 732, 144, 52, 24, 13, 7 }, { 6.9, 1973, 341, 110, 45, 23, 11 } }; double[] rr = [1.5, 3, 5, 8, 12, 20]; for (int i = 0; i < 4; i++) for (int j = 0; j < 6; j++) Near($"冲击波 {kpa[i, 0]} 千克 {rr[j]} 米", Terminal.Kpa((float)kpa[i, 0], (float)rr[j]), kpa[i, j + 1], .03, .6);
    }
    // 外弹道：和 1 毫秒步长的结果比
    static float Fly(AmmoDef a, double v0, double deg, bool fine) { float th = (float)(deg * Math.PI / 180), kb = Drag.Kb(a); var p = Vector3.Zero; var v = new Vector3(0, MathF.Sin(th), MathF.Cos(th)) * (float)v0; for (int i = 0; i < 400000; i++) { int n = fine ? 50 : Drag.Sub(v.Length()); for (int k = 0; k < n; k++) { var q = p; Drag.Step(ref p, ref v, a.Shape, kb, default, 0, C.DT / n); if (p.Y < 0) return q.Z + (p.Z - q.Z) * q.Y / (q.Y - p.Y); } } return p.Z; }
    static void Ranges()
    {
        foreach (var (k, v, deg, want, tol) in new[] { ("bow_long", 60.0, 40.0, 240.4, .02), ("g12", 430, 3, 1006.7, .015), ("m80", 838, .5, 713.5, .015), ("mor81", 150, 60, 1598, .03) }) { float f = Fly(A[k], v, deg, true), c = Fly(A[k], v, deg, false); Near($"{k} {v} 米每秒 {deg} 度的射程", f, want, tol); Near($"{k} 游戏步长的误差", c, f, .007); Say($"    {k,-9} 细算 {f:f1} 米，游戏 {c:f1} 米（规格 {want}）"); }
        Near("前膛枪弹 100 米要飞几秒", Tof("mus18", 100), .286, .05);
    }
    static float Tof(string k, float d) { Probe.At(A[k], d, out _, out _, out float t); return t; }
    static void Table()
    {
        foreach (var (k, at, v, e0, e1, m0, m1, s) in new (string, double, double, double, double, double, double, double)[] { ("sling_pb", 60, 44, 52, 43, .3, .2, .8), ("bow_self", 60, 41, 40, 30, .6, .5, .8), ("bow_comp", 60, 52, 67, 53, 1.1, .9, .8), ("bow_long", 60, 51, 101, 79, 1.5, 1.3, .8), ("xbow_w", 60, 53, 135, 112, 1.7, 1.5, .8), ("bal", 100, 61, 2113, 1871, 6, 5.5, .8), ("hgon", 50, 181, 1000, 819, 1.9, 1.7, .8), ("arq", 50, 308, 1360, 804, 3.1, 2.2, .8), ("mus16", 50, 376, 4556, 3174, 5.6, 4.4, .8), ("mus18", 50, 352, 2784, 1703, 4.4, 3.1, .8), ("pist", 25, 226, 469, 382, 1.5, 1.3, .8), ("minie", 100, 268, 1362, 1164, 3.1, 2.8, .8), ("bl11", 100, 385, 2311, 1857, 5.9, 5.1, .8), ("r88", 100, 561, 2825, 2313, 9.8, 8.6, .8), ("r98", 100, 711, 3944, 3240, 12.5, 10.9, .8), ("r06", 100, 775, 3565, 2944, 12.7, 11.1, .8), ("m80", 100, 759, 3336, 2734, 12.1, 10.5, .8), ("m43", 100, 611, 2019, 1473, 9.2, 7.4, .8), ("m855", 100, 824, 1730, 1359, 11.7, 9.9, .8), ("p9", 50, 342, 570, 439, 2.7, 2.3, .8), ("p45", 50, 265, 584, 522, 2.1, 1.9, .8),
            ("falc", 200, 286, 43000, 25000, 9.8, 6.6, 1), ("g6", 300, 302, 254000, 125000, 16.9, 10.4, 1), ("g12", 300, 322, 555000, 311000, 21.7, 14.5, 1), ("g24", 300, 353, 1.1e6, .68e6, 28.6, 20.4, 1), ("p2", 500, 687, 337000, 255000, 72, 60, 1), ("m3", 500, 564, 1.27e6, 1.06e6, 98, 86, 1), ("f34", 500, 595, 1.35e6, 1.11e6, 88, 77, 1), ("k42", 500, 861, 2.91e6, 2.52e6, 185, 168, 1), ("p17", 500, 823, 2.98e6, 2.61e6, 186, 170, 1), ("k36", 500, 720, 3.05e6, 2.64e6, 162, 147, 1), ("d10", 500, 847, 6.37e6, 5.7e6, 200, 186, 1), ("d25", 500, 739, 7.63e6, 6.83e6, 176, 163, 1) })
        { float u = Vat(k, at); var a = A[k]; Near($"{k} {at} 米的速度", u, v, .02, .5); Near($"{k} 出口能量", .5 * a.M * a.V0 * a.V0, e0, .02, 1); Near($"{k} {at} 米的能量", .5 * a.M * u * u, e1, .04, 1); Near($"{k} 出口穿深", Mm(k, a.V0, (float)s), m0, .03, .06); Near($"{k} {at} 米穿深", Mm(k, u, (float)s), m1, .04, .06); }
        Near("7.62 穿甲弹 500 米", Mm("ap762", Vat("ap762", 500), 1.2f), 6.9, .04); Near("12.7 毫米 500 米", Mm("hm127", Vat("hm127", 500), 1.2f), 15.7, .03); Near("14.5 毫米 100 米", Mm("hm145", Vat("hm145", 100), 1.2f), 29.7, .03);
    }
    static Threat Edge(string k) => Terminal.Blow(Db.Melees[Ml[k]], 0, .08f, 1);
    static void Wounds()
    {
        float De(string k, float v) { var a = A[k]; return Terminal.Deposit(a.M, Terminal.AfOf(a), a.Dc, .24f, ref v, out _); } Near("7.62×51 留在 24 厘米肉里", De("m80", 838), 1580, .06); Near("5.56", De("m855", 930), 1160, .06); Near("9 毫米", De("p9", Vat("p9", 50)), 200, .10); Near("前膛枪 50 米", De("mus18", 352), 745, .05); Near("12 磅炮弹 300 米", De("g12", 322), 25000, .06); Near("88 毫米", De("k36", 773), 66000, .08);
        float P(string k, float v) => Terminal.Mean(Terminal.Of(A[k], v), null); Near("箭", P("bow_long", 51), .345, 0, .04); In("矛", Terminal.Mean(Edge("spear"), null, Terminal.OnFoot), .35, .46); Near("刀", Terminal.Mean(Edge("sword"), null, Terminal.OnFoot), .40, 0, .04); Near("9 毫米", P("p9", Vat("p9", 50)), .40, 0, .04); Near("前膛枪 50 米", P("mus18", 352), .69, 0, .03); Near("5.56", P("m855", 930), .78, 0, .03); Near("7.62×51", P("m80", 838), .83, 0, .03);
        // 抽签和平均值要一致
        foreach (var (k, v, ar) in new[] { ("mus18", 352f, "none"), ("bow_long", 51f, "mailJ"), ("p9", 342f, "cuir"), ("m80", 759f, "plate") }) { int down = 0, dead = 0, n = 40000; for (int i = 0; i < n; i++) { var r = new Rand(3, i, 1, Use.Wound); float q = r.F(); int z = 0; while (z < 5 && (q -= Terminal.Front[z]) > 0) z++; var t = Terminal.Of(A[k], v); var w = Terminal.Body(ref t, Ar[ar], (Zone)z, false, 1, 1, 1, ref r); if (w.O >= Outcome.Disabled) down++; if (w.O == Outcome.Dead) dead++; } Near($"{k} 打 {ar}：抽签和平均值", down / (double)n, Terminal.Mean(Terminal.Of(A[k], v), Ar[ar]), .05, .01); Say($"    {k,-9} 打 {ar,-6} 倒下 {100.0 * down / n:f1}%，其中当场死 {100.0 * dead / Math.Max(1, down):f0}%"); }
        { var t = Terminal.Of(A["g12"], 322); var r = new Rand(1, 1, 1, Use.Hit); int men = 0; while (t.V > 25 && men < 200) { Terminal.Body(ref t, null, Zone.Thorax, false, 1, 1, 1, ref r); men++; } In("12 磅炮弹 300 米能穿过几个人", men, 25, 60); }
    }
    static void Armour()
    {
        var arrow = Terminal.Of(A["bow_long"], 51); arrow.E = 79; var ball = Terminal.Of(A["mus18"], 352); double Q(Threat t, string s, bool melee) => Terminal.Mean(t, Ar[s], melee ? Terminal.OnFoot : null) / Terminal.Mean(t, null, melee ? Terminal.OnFoot : null);
        foreach (var (s, a, sw, sp, mu) in new[] { ("lino", .62, .53, .60, .96), ("mailJ", .34, .35, .36, .90), ("plate", .30, .17, .15, .89), ("cuir", .50, .47, .51, .91) }) { double x = Q(arrow, s, false), y = Q(Edge("sword"), s, true), z = Q(Edge("spear"), s, true), w = Q(ball, s, false); Say($"    {s,-6} 箭 {x:f2}（{a}） 刀 {y:f2}（{sw}） 矛 {z:f2}（{sp}） 枪 {w:f2}（{mu}）"); Near($"{s} 挡箭", x, a, 0, .15); Near($"{s} 挡刀", y, sw, 0, .15); Near($"{s} 挡矛", z, sp, 0, .15); Near($"{s} 挡枪", w, mu, 0, .08); }
    }
    // 二战炮：由出口穿深倒推形状系数，再和网页版的衰减曲线比。弹重是历史上的穿甲弹重量
    static readonly Dictionary<string, double> ShotKg = new() { ["k36"] = 10.2, ["k42"] = 6.8, ["k40"] = 6.8, ["m3"] = 6.63, ["f34"] = 6.3, ["p17"] = 7.7, ["d25"] = 25, ["d10"] = 15.9, ["p2"] = 1.08, ["p6"] = 2.86, ["pak36"] = .685, ["m45"] = 1.43, ["m6"] = .87, ["s53"] = 9.2, ["m1a"] = 7.0, ["m90"] = 10.9 };
    static void Guns()
    {
        int n = 0, ok = 0; foreach (var g in GameDb.Get.Gun.Values)
        {
            if (g.P0 <= 0 || g.V < 300 || g.V > 1100 || float.IsInfinity(g.Decay) || g.Cal <= 0) continue; double cal = g.Cal > 1 ? g.Cal * .001 : g.Cal, m = ShotKg.TryGetValue(g.Key, out var kg) ? kg : 15.2e3 * cal * cal * cal * (cal < .06 ? 1.0 : .97); var a = new AmmoDef { M = (float)m, DRef = (float)cal, Dc = (float)cal, F = 1.35f, Shape = DragShape.G7, Kind = Contact2.Shot, V0 = g.V, P0 = g.P0 }; float q = Terminal.QOf(a), p0 = Terminal.Thick(.5f * a.M * g.V * g.V, q, a.Dc, 1);
            var p = Vector3.Zero; var v = new Vector3(0, 0, g.V); for (int i = 0; i < 4000 && p.Z < 1000; i++) Drag.Step(ref p, ref v, a.Shape, Drag.Kb(a), default, 0, .0125f); double p1 = Terminal.Thick(.5f * a.M * v.LengthSquared(), q, a.Dc, 1), web = g.P0 * Math.Exp(-1000 / g.Decay), e = p1 / web - 1; Near($"{g.Key} 贴脸穿深", p0, g.P0, .01); n++; bool good = Math.Abs(e) < .15; if (good) ok++; Say($"    {g.Key,-7} {cal * 1000:f0} 毫米 {m:f2} 千克 q {q:f2}  1000 米 {p1:f0}，网页版 {web:f0}，差 {e * 100:+0;-0}%{(good ? "" : "  超过 15%")}{(ShotKg.ContainsKey(g.Key) ? "" : "  （弹重按口径估）")}");
        }
        In($"{n} 门炮里 1000 米穿深和网页版差在 15% 以内的比例", ok / (double)Math.Max(1, n), .85, 1);
    }
    // 跨年代的常识
    static void Cross()
    {
        var r = new Rand(9, 1, 1, Use.Hit); int pen = 0; for (int i = 0; i < 5000; i++) { var t = Terminal.Of(A["sling_st"], 38); if (Terminal.Plate(ref t, 13, 1, 1, false, ref r) == Layer.Through) pen++; } Is(pen == 0, $"投石索打坦克：穿透 {pen}");
        var q = Terminal.Of(A["rod"], 1650); float e0 = q.E, e8 = 0; for (int i = 1; i <= 20; i++) { Terminal.Body(ref q, Ar["none"], Zone.Thorax, false, 1, 1, 1, ref r); if (i == 8) e8 = q.E; } Near("长杆穿过 8 个人剩下的能量", e8 / e0, .95, 0, .02); Near("长杆穿过 20 个人", q.E / e0, .88, 0, .02);
        var f = Flat("m010", 160, 24); var ele = On(f, 60, 1, 1, 1, true, "ele"); var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir, Fac = 0 }, ele); var w = Wp("rpg7", 1, 0, 0, .002); int hit = 0, dead = 0; for (int i = 0; i < 60; i++) { Br(b, 1).Reset(); var rr = new Rand(1, i, 7, Use.Aim); int j = b.Units[1].O; Shoot(b, w, At(f, 1, 0, 1.4f, b.L), new(b.M.X[j], b.M.Y[j] + 1.9f, b.M.Z[j]), 0, 0, 0, ref rr); bool h = false; Drain(b, 60, e => { if (e.T == EvT.HitMan && e.B == j) h = true; }); if (h) { hit++; if (b.M.Alive[j] == 0) dead++; } } Say($"    火箭筒打大象：打中 {hit}，倒下 {dead}"); In("火箭筒打中大象倒下的比例", dead / (double)Math.Max(1, hit), .9, 1); Is(hit > 50, $"火箭筒 60 米打大象打中 {hit}/60");
    }

    // ---- 瞄准解和实际飞行是否一致 ----
    static void AimT()
    {
        var P = Probe; var f = Flat("m010", 420, 12); int n = 0, miss = 0; float worst = 0; var from = new Vector3(0, 200, 0);
        foreach (var (k, ds) in new[] { ("bow_long", new[] { 20f, 60, 120, 200 }), ("mus18", [15f, 50, 100, 200]), ("m80", [50f, 200, 500, 800]), ("g12", [100f, 300, 600]), ("he155", [300f, 900]), ("mor81", [80f, 300, 1000]), ("pil", [8f, 20]), ("rpg7", [50f, 200]), ("sling_pb", [30f, 90]) }) foreach (float d in ds) foreach (float dy in new[] { -25f, 0, 12 }) foreach (bool hi in new[] { false, true })
        {
            if (hi && k is "mus18" or "m80" or "rpg7" || dy > d * .5f) continue; var to = from + new Vector3(d * .6f, dy, d * .8f); var vt = new Vector3(2, 0, -1.5f); bool ok = P.Aim(A[k], from, to, vt, hi, out var v, out float t); n++; if (!ok) { if (k is not ("pil" or "sling_pb" or "bow_long") && !hi) { miss++; Say($"    打不着：{k} {d} 米 高差 {dy} {(hi ? "曲" : "平")}"); } continue; }
            var p = from; var u = v; float tt = 0; var g = to + vt * t; float near = 1e9f; for (int i = 0; i < 1500; i++) { int s = Drag.Sub(u.Length()); for (int q = 0; q < s; q++) { var o = p; Drag.Step(ref p, ref u, A[k].Shape, Drag.Kb(A[k]), default, 0, C.DT / s); tt += C.DT / s; var e = p - o; float a = Math.Clamp(Vector3.Dot(g - o, e) / e.LengthSquared(), 0, 1); near = MathF.Min(near, (o + e * a - g).Length()); } if (tt > t + .2f) break; } worst = MathF.Max(worst, near / MathF.Max(1, d) * 1000); if (near > MathF.Max(.06f, d * 1.5e-3f)) { miss++; Say($"    偏了 {near:f2} 米：{k} {d} 米 高差 {dy} {(hi ? "曲" : "平")}"); }
        }
        Is(miss == 0, $"瞄准解：{n} 种情况，{miss} 种不准；最大偏差 {worst:f2} 毫弧度");
        // 在真的战场上：没有误差的一发应该打在瞄的地方
        var tgt = On(f, 380, 1, 1, 1, true); var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, tgt); int j2 = b.Units[1].O, hit = 0; float off = 0; foreach (string k in new[] { "m80", "r98", "g6", "k36", "minie", "bl11" }) { Br(b, 1).Reset(); b.Step(); var aim = new Vector3(b.M.X[j2], b.M.Y[j2] + 1.25f, b.M.Z[j2]); var o = At(f, 1, 0, 1.4f, b.L); if (!b.Phys.Aim(A[k], o, aim, default, false, out var v, out _)) { Is(false, k + " 瞄不到 380 米"); continue; } b.Phys.Fire(new Shot { P = o, V = v, Ammo = (short)A[k].Id, Man = 0, Un = 0, Fac = 0, Tgt = -1 }); bool h = false; Drain(b, 100, e => { if (e.T == EvT.HitMan && e.B == j2 && !h) { h = true; off = MathF.Max(off, MathF.Abs(e.P.Y - aim.Y)); } }); if (h) hit++; else Say($"    {k} 没打中 380 米外的人"); } Is(hit == 6, $"没有误差的 6 种枪炮打 380 米外一个人：打中 {hit}，高低最多差 {off * 100:f0} 厘米"); b.Wind = new(6, 0, 3); { int h2 = 0; foreach (string k in new[] { "minie", "m80", "g6" }) { Br(b, 1).Reset(); var aim = new Vector3(b.M.X[j2], b.M.Y[j2] + 1.25f, b.M.Z[j2]); var o = At(f, 1, 0, 1.4f, b.L); b.Phys.Aim(A[k], o, aim, default, false, out var v, out _); b.Phys.Fire(new Shot { P = o, V = v, Ammo = (short)A[k].Id, Man = 0, Tgt = -1 }); bool h = false; Drain(b, 100, e => { if (e.T == EvT.HitMan && e.B == j2) h = true; }); if (h) h2++; } Is(h2 == 3, $"侧风 6.7 米每秒，瞄准修正以后 3 发打中 {h2}"); }
        // 快慢
        var sw = Stopwatch.StartNew(); int c = 0; for (int i = 0; i < 20000; i++) { if (P.Aim(A["mus18"], from, from + new Vector3(30 + i % 80, 0, 20), new(1, 0, 0), false, out _, out _)) c++; } double us = sw.Elapsed.TotalMilliseconds * 1000 / 20000; sw.Restart(); for (int i = 0; i < 4000; i++) P.Aim(A["bow_long"], from, from + new Vector3(60 + i % 100, 0, 20), default, true, out _, out _); double ub = sw.Elapsed.TotalMilliseconds * 1000 / 4000; sw.Restart(); for (int i = 0; i < 400; i++) P.Aim(A["he155"], from, from + new Vector3(300 + i, 0, 20), default, true, out _, out _); Say($"    一次瞄准：枪 {us:f2} 微秒，弓曲射 {ub:f1} 微秒，155 榴弹炮曲射 {sw.Elapsed.TotalMilliseconds * 1000 / 400:f0} 微秒"); Is(us < 20 && c == 20000, $"枪瞄准 {us:f2} 微秒");
    }
    // 13.3 第 5 条：前膛枪对三排横队的命中率
    static double HitRate(Battle b, (float x, float z, float dir) f, WeaponDef w, float front, float d, int shots, float wide, out double down)
    {
        var tb = Br(b, 1); int hit = 0, lost = 0, sent = 0; var L = b.L; var ids = new HashSet<int>(); for (int s = 0; s < shots;) { tb.Reset(); ids.Clear(); for (int k = 0; k < 60 && s < shots; k++, s++) { var r = new Rand(11, s, (int)d, Use.Aim); float lx = r.R(-.5f, .5f) * wide; int j = tb.U.O + r.I(tb.P.Files); var from = At(f, front - d, lx, 1.4f, L); if (Shoot(b, w, from, new(b.M.X[j], b.M.Y[j] + 1.15f, b.M.Z[j]), -1, 0, 0, ref r)) sent++; } Drain(b, 60, e => { if (e.T is EvT.HitMan or EvT.HitShield && ids.Add(e.C * 0 + (int)(e.B * 0) + _hid++)) { } if (e.T == EvT.HitMan) _hn++; }); hit += _hn; _hn = 0; lost += tb.Lost; } down = lost / (double)sent; return hit / (double)sent;
    }
    static int _hid, _hn;
    static void Phit()
    {
        var f = Flat("m010", 160, 44); var b = Make("m010", false, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 131, 60, 3, 1, true)); var w = Wp("mus18", .65, .080, .15, .0045); foreach (var (d, want) in new[] { (15f, .30), (30, .21), (50, .13), (100, .045) }) { double h = HitRate(b, f, w, 130, d, 6000, 26, out double k); float e = b.Phys.ExpectN(w, b.Units[1], d); Say($"    前膛枪 {d} 米：打中 {h:f3}（{want}），放倒 {k:f3}，预计 {e:f3}"); Near($"前膛枪 {d} 米命中率", h, want, .25); }
    }
    // 评审 R3：160 人三排齐射，数打到自己人的和不敢开火的
    static void Friend()
    {
        var f = Flat("m010", 160, 60); var mu = Wp("mus18", .65, .080, .15, .0045); var bow = Wp("bow_comp", .45, .025, .15, .005, .08, 200, true);
        foreach (var (name, w, files, ranks, gap) in new[] { ("三排前膛枪", mu, 54, 3, 0f), ("六排火绳枪", mu, 27, 6, 0), ("八排弓手曲射", bow, 20, 8, 0), ("隔着 6 米外的一队友军开火", mu, 54, 3, 8) })
        {
            var own = On(f, 20, files, ranks, 0); own.Dx = .78f; own.Dz = 1.05f; var foe = On(f, 90, 60, 3, 1, true); var front = On(f, 20 + ranks * .5f + gap, 54, 3, 0); front.Dx = .78f; front.Dz = 1.05f; if (gap == 0) { front.Files = 1; front.Ranks = 1; front.X -= MathF.Sin(f.dir) * 40; front.Z -= MathF.Cos(f.dir) * 40; } var b = Make("m010", false, own, foe, front); var M = b.M; int shots = 0, refused = 0, mate = 0, enemy = 0, vol = 12; var U = Br(b, 0).U; var E = Br(b, 1).U; for (int v = 0; v < vol; v++)
            {
                Br(b, 0).Reset(); Br(b, 1).Reset(); Br(b, 2).Reset(); b.Step(); for (int i = U.O; i < U.O + U.N0; i++) { var r = new Rand(21, v, i, Use.Aim); int col = (i - U.O) % files, j = E.O + Math.Clamp(59 - (int)((col + .5f) * 60 / files) + r.I(5) - 2, 0, 59); float s = MathF.Sin(M.Dir[i]), c = MathF.Cos(M.Dir[i]); var from = new Vector3(M.X[i] + s * .6f, M.Y[i] + 1.4f, M.Z[i] + c * .6f); var to = new Vector3(M.X[j], M.Y[j] + 1.15f, M.Z[j]); if (!w.High && !b.Phys.Clear(i, from, to, .08f)) { refused++; continue; } if (Shoot(b, w, from, to, i, U.Id, 0, ref r, w.High)) shots++; }
                Drain(b, 200, e => { if (e.T == EvT.HitMan) { if (e.A == E.Id) enemy++; else mate++; } });
            }
            Say($"    {name}：{vol} 次齐射，打出 {shots}，不敢开火 {refused}，打中敌人 {enemy}（{100.0 * enemy / Math.Max(1, shots):f1}%），打中自己人 {mate}（{100.0 * mate / Math.Max(1, shots):f2}%）"); if (gap == 0) { Is(mate <= shots * .01, $"{name} 误伤 {mate}/{shots} 不超过 1%"); Is(refused < (shots + refused) * .15, $"{name} 不敢开火 {refused}"); Is(enemy > 0, $"{name} 打中敌人 {enemy}"); } else Is(refused > shots, $"{name}：大多数人应该不开火（{refused} 比 {shots}）");
        }
    }
    static void RoundShot()
    {
        var f = Flat("m010", 420, 24); var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 308, 10, 16, 1, true)); var w = Wp("g12", 1, .0025, 0, 0); int most = 0, tot = 0, low = 99, bounce = 0, n = 24; double gone = 0; for (int s = 0; s < n; s++) { Br(b, 1).Reset(); b.Step(); var r = new Rand(5, s, 3, Use.Aim); var from = At(f, 0, 0, 1.2f, b.L); int j = b.Units[1].O + 5; Shoot(b, w, from, new(b.M.X[j], b.M.Y[j] + 1, b.M.Z[j]), -1, 0, 0, ref r); Vector3 last = from; for (int k = 0; k < 400 && (k < 2 || b.Phys.Live.Count > 0); k++) { b.Events.Clear(); b.Step(); foreach (var e in b.Events) if (e.T == EvT.Ricochet) bounce++; if (b.Phys.Live.Count > 0) last = b.Phys.Live[0].P; } int k0 = Br(b, 1).Lost; tot += k0; most = Math.Max(most, k0); low = Math.Min(low, k0); gone += (last - from).Length(); }
        Say($"    12 磅炮 300 米打 16 排纵队：平均放倒 {tot / (double)n:f1}，最多 {most}，弹跳 {bounce} 次，平均停在 {gone / n:f0} 米"); In("一发放倒几个", tot / (double)n, 5, 16); Is(gone / n > 330, "实心弹穿过纵队以后还会往前滚"); var c = On(f, 308, 60, 2, 1, true); b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, c); tot = 0; for (int s = 0; s < 40; s++) { Br(b, 1).Reset(); b.Step(); var r = new Rand(6, s, 3, Use.Aim); int j = b.Units[1].O + 30; Shoot(b, w, At(f, 0, 0, 1.2f, b.L), new(b.M.X[j], b.M.Y[j] + 1, b.M.Z[j]), -1, 0, 0, ref r); Drain(b); tot += Br(b, 1).Lost; } Say($"    打两排横队：平均 {tot / 40.0:f2}"); In("实心弹打两排横队放倒几个", tot / 40.0, .5, 3);
    }
    static void Canister()
    {
        var f = Flat("m010", 420, 50); var b = Make("m010", false, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 301, 80, 3, 1, true)); var w = Wp("can12", 1, .006, 0, 0); foreach (float d in new[] { 60f, 120, 200 }) { int tot = 0, n = 30; for (int s = 0; s < n; s++) { Br(b, 1).Reset(); b.Step(); var r = new Rand(6, s, (int)d, Use.Aim); int j = b.Units[1].O + 40; Shoot(b, w, At(f, 300 - d, 0, 1.2f, b.L), new(b.M.X[j], b.M.Y[j] + 1, b.M.Z[j]), -1, 0, 0, ref r); Drain(b); tot += Br(b, 1).Lost; } float e = b.Phys.ExpectN(w, b.Units[1], d); Say($"    霰弹 {d} 米打三排横队：平均放倒 {tot / (double)n:f1}，预计 {e:f1}"); if (d < 100) In("霰弹 60 米放倒几个", tot / (double)n, 6, 34); }
        var a = Wp("shr", 1, .002, 0, 0); { int tot = 0, n = 24, air = 0; for (int s = 0; s < n; s++) { Br(b, 1).Reset(); b.Step(); var r = new Rand(6, s, 3, Use.Aim); int j = b.Units[1].O + 40; var from = At(f, 0, 0, 1.2f, b.L); var to = new Vector3(b.M.X[j], b.M.Y[j] + 1, b.M.Z[j]); var up = to - Vector3.Normalize(to - from) * 38 + new Vector3(0, 4.5f, 0); b.Phys.Aim(w.Ammo, from, up, default, false, out _, out _); if (b.Phys.Aim(a.Ammo, from, up, default, false, out var v, out float t)) { b.Phys.Fire(new Shot { P = from, V = v, Ammo = (short)a.Ammo.Id, Man = -1, Tgt = -1, Fuse = t }); Drain(b, 200, e => { if (e.T == EvT.Airburst) air++; }); tot += Br(b, 1).Lost; } } Say($"    榴霰弹 300 米：空炸 {air}/{n}，平均放倒 {tot / (double)n:f1}"); Is(air == n, $"榴霰弹都在空中炸开（{air}）"); In("榴霰弹放倒几个", tot / (double)n, 3, 45); }
    }
    static void BlastT()
    {
        var f = Flat("m010", 160, 44); foreach (var (k, rs) in new[] { ("gren", new[] { 3f, 5 }), ("he75", [3f, 5, 10]), ("he155", [5f, 10, 15]) }) foreach (var pose in new[] { Pose.Stand, Pose.Prone }) { var p = On(f, 80, 12, 1, 1, true); p.Dx = 3; p.Pose = pose; var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, p); string s = ""; foreach (float r in rs) { int lost = 0, n = 0, stun = 0, wo = 0; for (int q = 0; q < 60; q++) { Br(b, 1).Reset(); b.Step(); int j = b.Units[1].O + q % 12; var at = new Vector3(b.M.X[j] - MathF.Sin(f.dir) * r, 0, b.M.Z[j] - MathF.Cos(f.dir) * r); at.Y = b.L.Y(at.X, at.Z) + .1f; b.Phys.Explode(new Boom { P = at, Burst = Bu[k], Man = -1, Un = 0, In = -1 }); b.Step(); n++; if (b.M.Alive[j] == 0) lost++; else if (b.M.Stunned(j, b.T)) stun++; if (b.M.Wounds[j] > 0) wo++; } s += $"  {r} 米：倒 {lost / (double)n:f2} 伤 {wo / (double)n:f2} 晕 {stun / (double)n:f2}"; if (k == "he155" && r == 10 && pose == Pose.Stand) In("155 榴弹 10 米站着的人倒下的机会（规格约 .15，网页版 .17）", lost / (double)n, .05, .32); } Say($"    {k,-6} {(pose == Pose.Stand ? "站着" : "趴着")}{s}"); }
        // 一发炮弹落在三排横队跟前，屋里屋外，近炸和碰炸
        { var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 120, 60, 3, 1, true)); double Fall(string k, bool hi) { int lost = 0, n = 30; for (int q = 0; q < n; q++) { Br(b, 1).Reset(); b.Step(); int j = b.Units[1].O + 20 + q % 20; var from = At(f, 0, 0, 1.4f, b.L); var to = new Vector3(b.M.X[j] - MathF.Sin(f.dir) * 3, b.M.Y[j], b.M.Z[j] - MathF.Cos(f.dir) * 3); if (!b.Phys.Aim(A[k], from, to, default, hi, out var v, out _)) { from = to - new Vector3(MathF.Sin(f.dir), 0, MathF.Cos(f.dir)) * 100 + new Vector3(0, 100, 0); v = Vector3.Normalize(to - from) * 200; } b.Phys.Fire(new Shot { P = from, V = v, Ammo = (short)A[k].Id, Man = -1, Tgt = -1 }); Drain(b, 900); lost += Br(b, 1).Lost; } return lost / (double)n; } double g = Fall("he155", true), dl = Fall("he155d", true), px = Fall("he155p", true), m = Fall("mor81", true); Say($"    落在三排横队前 3 米，平均放倒：155 碰炸 {g:f1}，延期 {dl:f1}，近炸 {px:f1}，81 迫击炮 {m:f1}"); Is(dl < g && px > g * .8, "钻进土里的伤人少，空炸的不比地面炸差多少"); In("155 碰炸放倒几个", g, 8, 90); Is(Br(b, 1).Press > 0, "炮弹落在旁边有压制"); }
    }
    static void MeleeT()
    {
        var f = Flat("m010", 160, 44); double Duel(string wp, string body, float d, float skill = 1, float close = 0, float turn = 0) { var own = On(f, 60, 40, 1, 0); own.Dx = 1; var foe = On(f, 60 + d, 40, 1, 1, true, body); foe.Dx = 1; foe.Dir = M0.Wrap(foe.Dir + turn); if (turn != 0 && MathF.Abs(turn) > 3) { } var b = Make("m010", true, own, foe); int blows = 0, lost = 0; for (int q = 0; q < 120; q++) { Br(b, 1).Reset(); b.Step(); for (int i = 0; i < 40; i++) { int j = b.Units[1].O; float bd = 1e9f; for (int k = 0; k < 40; k++) { float e = M0.Hyp(b.M.X[b.Units[1].O + k] - b.M.X[i], b.M.Z[b.Units[1].O + k] - b.M.Z[i]); if (e < bd) { bd = e; j = b.Units[1].O + k; } } b.Phys.Strike(new Blow { Man = i, Foe = j, Mel = Ml[wp], Skill = skill, VClose = close, FoeUnit = -1 }); blows++; } b.Step(); lost += Br(b, 1).Lost; } return lost / (double)blows; }
        double sw = Duel("sword", "man", 1), sp = Duel("spear", "man", 1.6f), sh = Duel("sword", "shield", 1), ma = Duel("sword", "mailJ", 1), mc = Duel("mace", "plate", 1), sl = Duel("sword", "plate", 1), re = Duel("sword", "shield", 1, 1, 0, C.PI), pk = Duel("pike", "man", 4), pin = Duel("pike", "man", 1), la = Duel("lance", "man", 2.4f, 1.6f, 10), far = Duel("sword", "man", 3);
        Say($"    每次出手放倒：刀 {sw:f3} 矛 {sp:f3}；刀打盾 {sh:f3}，从背后 {re:f3}；刀打锁子甲 {ma:f3}，刀打板甲 {sl:f3}，锤打板甲 {mc:f3}；长枪 4 米 {pk:f3}，贴身 {pin:f3}；骑枪冲锋 {la:f3}"); Near("刀对没有护甲的人", sw, .15, .15); Near("矛对没有护甲的人", sp, .15, .15); Is(sh < sw * .85 && sh > sw * .25, "盾有用"); Is(re > sh * 1.4, "背后没有盾"); Is(ma < sw * .6, "锁子甲挡刀"); Is(pk > pin * 1.8, "长枪近身没用"); Is(far == 0, "够不着"); Is(la > .15, "骑枪冲锋");
    }
    static void FireT()
    {
        var f = Flat("m010", 160, 44); var p = On(f, 60, 20, 2, 1, true); p.Dx = 1; var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, p); int at1 = 0, at3 = 0; for (int k = 0; k < 200; k++) { if (k < 40) { var a = At(f, 42, 0, 1.3f, b.L); b.Phys.Heat(new HeatSrc { P = a, R = 2.5f, Kw = 130, Dur = .05f, Un = 0, Fac = 0, Dir = Vector3.Normalize(At(f, 60, 0, 1, b.L) - a), Len = 18 }); } b.Step(); if (k == 20) at1 = Br(b, 1).Lost; if (k == 100) at3 = Br(b, 1).Lost; } Say($"    喷火 2 秒扫 40 人的正中间：1 秒倒 {at1}，5 秒倒 {at3}，10 秒倒 {Br(b, 1).Lost}（全因火 {Br(b, 1).By[(int)Cause.Fire]}）"); In("喷火放倒几个", Br(b, 1).Lost, 2, 16); Is(Br(b, 1).By[(int)Cause.Fire] == Br(b, 1).Lost, "死因都是火"); Is(Br(b, 1).Press > 0, "火有压制");
        Br(b, 1).Reset(); b.Phys.Explode(new Boom { P = At(f, 58, 0, .1f, b.L), Burst = Bu["fire"], Man = -1, In = -1 }); for (int k = 0; k < 260; k++) b.Step(); Say($"    汽油瓶落在脚下烧 10 秒：倒 {Br(b, 1).Lost}"); In("汽油瓶", Br(b, 1).Lost, 1, 25);
    }
    static void ExpectT()
    {
        var f = Flat("m010", 420, 44); var ri = Wp("r98", .25, .009, .12, .0004); var b = Make("m010", false, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 401, 10, 1, 1, true)); b.Units[1].Hw = 15; b.Units[1].Hd = 6; foreach (float d in new[] { 60f, 200, 400 }) { var tb = Br(b, 1); tb.P.Dx = 3; HitRate(b, f, ri, 400, d, 4000, 30, out double k); b.Units[1].Hw = 15; b.Units[1].Hd = 1; float e = b.Phys.ExpectN(ri, b.Units[1], d); Say($"    步枪 {d} 米打散开的 10 个人：放倒 {k:f4}，预计 {e:f4}"); Is(e > k * .5 && e < k * 2, $"步枪 {d} 米预计和实际差两倍以内"); }
        var u = b.Units[1]; float[] all = new float[2]; foreach (var (k, i) in new[] { ("mus18", 0), ("he155", 1) }) all[i] = b.Phys.Expect(Wp(k, .5, .02, .1, .002), u, 100); Is(all.All(x => x is > 0 and <= 1), $"预计值在 0..1：{all[0]:f3} {all[1]:f3}"); var w2 = Wp("m80", .3, .01, .12, .001); var sw = Stopwatch.StartNew(); double sum = 0; for (int i = 0; i < 400000; i++) sum += b.Phys.Expect(w2, u, 20 + i % 500); Say($"    查一次预计值 {sw.Elapsed.TotalMilliseconds * 1e6 / 400000:f0} 纳秒"); Is(sum > 0, "有预计值");
    }
    static void Missile()
    {
        var f = Flat("m010", 420, 24); var b = Make("m010", true, new Plan { X = f.x, Z = f.z, Dir = f.dir }, On(f, 390, 1, 1, 1, true, "ele")); int j = b.Units[1].O; b.Step(); var from = At(f, 1, 0, 1.4f, b.L); var to = new Vector3(b.M.X[j], b.M.Y[j] + 2, b.M.Z[j]); b.Phys.Fire(new Shot { P = from, V = Off(Vector3.Normalize(to - from) * 115, .15f, .05f), Ammo = (short)A["atgm"].Id, Man = 0, Tgt = b.Units[1].Id }); b.Step(); Is(b.Phys.Born.Count == 1, $"导弹出膛能被认领（{b.Phys.Born.Count}）"); int id = b.Phys.Born[0].Id, k = 0; bool hit = false; for (; k < 200; k++) { int i = b.Phys.Find(id); if (i < 0) break; var p = b.Phys.Live[i].P; var want = Vector3.Normalize(to - p); var cur = Vector3.Normalize(b.Phys.Live[i].V); float a = MathF.Acos(Math.Clamp(Vector3.Dot(cur, want), -1, 1)), m = MathF.Min(1, 1.25f * C.DT / MathF.Max(a, 1e-4f)); b.Phys.Steer(id, Vector3.Normalize(Vector3.Lerp(cur, want, m)) * 115); b.Events.Clear(); b.Step(); foreach (var e in b.Events) if (e.T == EvT.HitMan && e.B == j) hit = true; } Is(hit, $"偏 9 度出膛的导弹转回来打中 390 米外的大象（飞了 {k * C.DT:f1} 秒）");
        b.Phys.Fire(new Shot { P = from + new Vector3(0, 20, 0), V = new(0, 60, 60), Ammo = (short)A["atgm"].Id, Man = 0, Tgt = -1 }); b.Step(); id = b.Phys.Born[0].Id; b.Phys.Detonate(id); bool boom = false; b.Events.Clear(); b.Step(); foreach (var e in b.Events) boom |= e.T == EvT.Boom && e.C == 1; Is(boom, "命令自爆"); Is(b.Phys.Find(id) < 0, "炸了以后找不到");
    }
    // 房子：枪弹打砖墙、从窗户进去；榴弹钻进屋里炸
    static void HouseT()
    {
        var info = Skirmish.Map("m059"); var L0 = new LandState(LandData.Load(info.Path)); var h = L0.D.Houses.OrderByDescending(q => q.W * q.D).First(q => MathF.Abs(q.X) < 450 && MathF.Abs(q.Z) < 450); float hx = h.X, hz = h.Z; var b = Make("m059", true, new Plan { X = hx + 60, Z = hz + 60 }); int[] n = new int[4]; int inside = 0, outside = 0; var rf = A["r98"]; var sh = A["he75"];
        for (int s = 0; s < 1200; s++) { var r = new Rand(3, s, 1, Use.House); float a = r.F() * C.TAU; var to = new Vector3(hx + r.R(-3, 3), b.L.Y(hx, hz) + r.R(.6f, 6), hz + r.R(-3, 3)); var from = to + new Vector3(MathF.Sin(a), .05f, MathF.Cos(a)) * 24; from.Y = MathF.Max(from.Y, b.L.Y(from.X, from.Z) + .5f); b.Phys.Fire(new Shot { P = from, V = Vector3.Normalize(to - from) * (s % 4 == 0 ? 500 : 700), Ammo = (short)(s % 4 == 0 ? sh.Id : rf.Id), Man = -1, Tgt = -1 }); if (s % 60 == 59) Drain(b, 60, e => { if (e.T == EvT.Impact && e.A == 3) { n[0]++; if (e.G > 0) n[1]++; } if (e.T == EvT.Boom) { if (e.C == 2) inside++; else outside++; } }); }
        Say($"    m059 最大的房子（{h.W:f0}×{h.D:f0} 米）：打在墙上 {n[0]} 次，穿过 {n[1]} 次；75 榴弹 300 发在屋里炸 {inside}，在外面炸 {outside}"); Is(n[0] > 500 && n[1] > 0 && n[1] < n[0], "有的穿有的不穿"); Is(inside + outside >= 290, $"榴弹都炸了（{inside + outside}/300）");
    }
    // 各种地图上乱打一气：不许出错、不许有飞不完的
    static void MapsT()
    {
        foreach (string m in new[] { "m000", "m011", "m038", "m059", "m082", "m085", "m099", "m122" })
        {
            var b = Make(m, false, new Plan { X = -40, Z = -40, Files = 20, Ranks = 10, Fac = 0 }, new Plan { X = 40, Z = 40, Files = 20, Ranks = 10, Fac = 1, Body = "shield" }, new Plan { X = 0, Z = 80, Files = 10, Ranks = 4, Dx = 1.6f, Dz = 3.2f, Fac = 1, Body = "horse" }); var keys = A.Keys.ToArray(); int nan = 0, under = 0, peak = 0; var ev = new Dictionary<EvT, int>(); int left = 0; for (int k = 0; k < 700; k++)
            {
                if (k < 100) for (int q = 0; q < 30; q++) { var r = new Rand(77, k, q, Use.Aim); float x = r.R(-250, 250), z = r.R(-250, 250), a = r.F() * C.TAU, el = r.R(-.08f, .7f); var am = A[keys[r.I(keys.Length)]]; float v = am.V0; b.Phys.Fire(new Shot { P = new(x, b.L.Y(x, z) + 1.5f, z), V = new Vector3(MathF.Sin(a) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(a) * MathF.Cos(el)) * v, Ammo = (short)am.Id, Man = -1, Un = q % 3, Fac = (byte)(q % 3 > 0 ? 1 : 0), Tgt = -1, Fuse = am.Fuze == 3 ? r.R(.3f, 4) : 0 }); }
                b.Events.Clear(); b.Step(); foreach (var e in b.Events) ev[e.T] = ev.GetValueOrDefault(e.T) + 1; left = b.Phys.Live.Count; peak = Math.Max(peak, left); foreach (var p in b.Phys.Live) { if (!float.IsFinite(p.P.X + p.P.Y + p.P.Z + p.V.X + p.V.Y + p.V.Z)) nan++; else if (MathF.Abs(p.P.X) < 690 && MathF.Abs(p.P.Z) < 690 && p.P.Y < b.L.Y(p.P.X, p.P.Z) - 1.2f) under++; }
            }
            Say($"    {m}：最多同时 {peak} 发；{string.Join(" ", ev.OrderBy(e => e.Key).Select(e => e.Key + " " + e.Value))}；最后还剩 {left}"); Is(nan == 0 && under < 5, $"{m}：坏数 {nan}，钻到地下 {under}"); Is(left < 90, $"{m}：35 秒以后还在飞 {left}");
        }
    }
    static ulong Hash(Battle b) { ulong h = 14695981039346656037; void Q(uint v) { h = (h ^ v) * 1099511628211; } var M = b.M; for (int i = 0; i < M.N; i++) { Q(M.Alive[i]); Q(M.Wounds[i]); Q(BitConverter.SingleToUInt32Bits(M.Stun[i])); Q(BitConverter.SingleToUInt32Bits(M.Shield[i])); Q(BitConverter.SingleToUInt32Bits(M.Dose[i])); Q(BitConverter.SingleToUInt32Bits(M.Hp[i])); } foreach (var p in b.Phys.Live) { Q((uint)p.Id); Q(BitConverter.SingleToUInt32Bits(p.P.X)); Q(BitConverter.SingleToUInt32Bits(p.P.Y)); Q(BitConverter.SingleToUInt32Bits(p.V.Z)); Q(p.State); } return h; }
    // 大战场：两边各 25 队，每队 200 人；始终保持 n 发在空中
    static Battle Big(string map, bool serial) { var ps = new List<Plan>(); for (int f = 0; f < 2; f++) for (int k = 0; k < 25; k++) ps.Add(new Plan { X = (k % 9 - 4) * 34, Z = (f == 0 ? -1 : 1) * (45 + k / 9 * 24), Dir = f == 0 ? 0 : C.PI, Files = 40, Ranks = 5, Dx = .78f, Dz = 1.05f, Fac = (byte)f, Body = (k % 3) switch { 0 => "man", 1 => "shield", _ => "mailJ" } }); return Make(map, serial, [.. ps]); }
    static void Feed(Battle b, int n) { int add = Math.Min(400, n - b.Phys.Live.Count); var M = b.M; var bow = A["bow_comp"]; var mu = A["mus18"]; var ri = A["m80"]; for (int q = 0; q < add; q++) { var r = new Rand(31, b.Tick, q, Use.Aim); int i = r.I(M.N); if (M.Alive[i] == 0) continue; int side = M.Un[i] < 25 ? 1 : -1; var am = r.F() is var g && g < .82f ? bow : g < .92f ? mu : ri; float el = am == bow ? r.R(.35f, .8f) : r.R(-.01f, .05f), yaw = (side > 0 ? 0 : C.PI) + r.R(-.4f, .4f); b.Phys.Fire(new Shot { P = new(M.X[i] + MathF.Sin(yaw), M.Y[i] + 1.5f, M.Z[i] + MathF.Cos(yaw)), V = new Vector3(MathF.Sin(yaw) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(yaw) * MathF.Cos(el)) * am.V0, Ammo = (short)am.Id, Man = i, Un = M.Un[i], Fac = b.Units[M.Un[i]].Fac, Tgt = -1 }); } if (b.Tick % 12 == 0) { var r = new Rand(32, b.Tick, 1, Use.Aim); float x = r.R(-120, 120), z = r.R(-90, 90); b.Phys.Explode(new Boom { P = new(x, b.L.Y(x, z) + .1f, z), Burst = Bu["he75"], Man = -1, In = -1 }); } }
    static void Same()
    {
        foreach (string m in new[] { "m010", "m059" }) { ulong[] h = new ulong[3]; int[] lost = new int[3]; for (int v = 0; v < 3; v++) { var b = Big(m, v == 0); for (int k = 0; k < 160; k++) { Feed(b, 2500); b.Events.Clear(); b.Step(); } h[v] = Hash(b); lost[v] = b.M.N - b.Units.Sum(u => u.N); } Say($"    {m}：160 刻，单线程和两次多线程 {h[0]:x16} {h[1]:x16} {h[2]:x16}，倒下 {lost[0]} {lost[1]} {lost[2]}"); Is(h[0] == h[1] && h[1] == h[2] && lost[0] > 0, $"{m}：单线程和多线程结果一样"); }
    }
    static void Speed()
    {
        foreach (bool ser in new[] { true, false }) { var b = Big("m010", ser); for (int k = 0; k < 60; k++) { Feed(b, 3000); b.Events.Clear(); b.Step(); } var ms = new List<double>(); double live = 0; long g0 = GC.GetAllocatedBytesForCurrentThread(); long feed = 0; for (int k = 0; k < 120; k++) { Feed(b, 3000); b.Events.Clear(); foreach (var u in b.Units) u.Out.Clear(); b.Grid.Build(b.M); b.T += C.DT; b.Tick++; long g1 = GC.GetAllocatedBytesForCurrentThread(); var sw = Stopwatch.StartNew(); b.Phys.Step(); ms.Add(sw.Elapsed.TotalMilliseconds); feed += GC.GetAllocatedBytesForCurrentThread() - g1; live += b.Phys.Live.Count; } ms.Sort(); Say($"    {(ser ? "单线程" : "多线程")}：{b.Units.Sum(u => u.N)} 人，平均 {live / 120:f0} 发在飞；Phys.Step 平均 {ms.Average():f2} 毫秒，中位 {ms[60]:f2}，最慢 5% {ms[113]:f2}；每刻分配 {feed / 120.0 / 1024:f1} KB"); if (!ser) In("3000 发打 1 万人，一刻平均几毫秒", ms[60], 0, 8); }
    }
}
