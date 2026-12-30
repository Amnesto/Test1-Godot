using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

// 视野测试。sighttest [-v]：距离表、对称、多阵营和盟友、房屋、夜战、用时
public static class SightTest
{
    static readonly List<string> Bad = []; static void Check(bool ok, string s) { if (!ok) Bad.Add(s); }
    static GameDb Db => GameDb.Get; static string Rifle, Musket, Bow, Horse, Tank, Mg, Snip, Ele;
    public static int Run(string[] a)
    {
        string K(Func<Kind, bool> f) => Db.Kinds.First(f).Id; Rifle = K(k => k.Gen == Gen.Ww2 && k.Cls == Cls.Inf && !k.Mg && !k.At && !k.Snp && !k.Mo && k.Men >= 8 && k.Msl == null); Mg = K(k => k.Gen == Gen.Ww2 && k.Mg && k.Cls != Cls.Veh); Snip = K(k => k.Snp); Tank = K(k => k.Gen == Gen.Ww2 && k.Cls == Cls.Veh); Musket = K(k => k.Gen == Gen.Classic && k.Cls == Cls.Inf && k.Proj == null && k.Range > 0 && k.Skirm == 0); Bow = K(k => k.Gen == Gen.Classic && k.Cls == Cls.Inf && k.Proj != null && k.Range > 80); Horse = K(k => k.Gen == Gen.Classic && k.Horse && k.Cls == Cls.Cav); Ele = K(k => k.Big == BigK.Elephant);
        Console.WriteLine($"用的兵种：{string.Join(" ", new[] { Rifle, Mg, Snip, Tank, Musket, Bow, Horse, Ele }.Select(k => Db.Kind[k].ToString()))}"); Table(); Open(); Teams(); House(); Night(); Trench(); Planes(); Hold(); Eyes(); Glasses(); Riders(); Steps(); Load("m084", 100, 100, false); Load("m059", 60, 260, false); Load("m088", 100, 100, true); Load("m014", 100, 100, false);
        foreach (var s in Bad.Take(25)) Console.WriteLine("  ✗ " + s); Console.WriteLine(Bad.Count == 0 ? "视野：全部通过" : $"视野：{Bad.Count} 处不对"); return Bad.Count == 0 ? 0 : 1;
    }
    static Battle Make(string map, Action<BattleSetup> set, params (int fac, string kind, int men, float x, float z, float dir)[] us)
    {
        var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = 7 }; int nf = us.Max(u => u.fac) + 1; for (int f = 0; f < nf; f++) { float an = C.TAU * f / nf; var nat = Db.NatOrder[f % Db.NatOrder.Length]; s.Factions.Add(new FactionSetup { Nation = nat, Era = Db.Nat[nat].Eras[0], HomeX = MathF.Sin(an) * 680, HomeZ = MathF.Cos(an) * 680 }); } foreach (var u in us) s.Factions[u.fac].Units.Add(new UnitSetup { Kind = u.kind, Men = u.men, X = u.x, Z = u.z, Dir = u.dir }); set?.Invoke(s); return new Battle(s) { Serial = true };
    }
    static void Tick(Battle b, int n = 1) { for (int i = 0; i < n; i++) { b.Tick += 10; b.T += .5f; b.Sight.Step(); } }
    // 开阔地上一条没有遮挡的直线：起点、方向
    static (float x, float z, float dx, float dz) Lane(string map, float len, Func<LandState, float, float, bool> ok = null)
    {
        var L = new LandState(LandData.Load(Skirmish.Map(map).Path)); var r = new Random(4); for (int q = 0; q < 200000; q++) { float x = (float)r.NextDouble() * 1100 - 550, z = (float)r.NextDouble() * 1100 - 550, a = (float)r.NextDouble() * 6.28f, dx = MathF.Sin(a), dz = MathF.Cos(a), X = x + dx * len, Z = z + dz * len; if (MathF.Max(MathF.Abs(X), MathF.Abs(Z)) > 560) continue; bool good = true; for (float t = -20; t <= len + 20 && good; t += 8) for (int s = -16; s <= 16 && good; s += 8) { float px = x + dx * t + dz * s, pz = z + dz * t - dx * s; good = L.At(px, pz) is 0 or 6 && L.CropAt(px, pz) < .3f && L.InBox(px, pz, 1) < 0 && L.Deep(px, pz) < .2f; } if (!good) continue; for (float t = 40; t <= len; t += 40) if (!L.Los(x, z, .5f, x + dx * t, z + dz * t, .4f)) good = false; if (good) return (x, z, dx, dz); }
        throw new Exception(map + " 找不到开阔地");
    }
    // 多远能被发现：把靶子一点点挪近，到 3 次里看见为止
    static float Dist(Battle b, Unit u, Unit e, (float x, float z, float dx, float dz) l, float max, Action set)
    {
        var M = b.M; for (float d = max; d > 20; d -= 10) { Place(b, u, l.x, l.z); Place(b, e, l.x + l.dx * d, l.z + l.dz * d); b.T += 60; set(); Tick(b, 2); if (u.Near.Any(c => c.E == e && c.L)) return d; } return 0;
    }
    static void Place(Battle b, Unit u, float x, float z) { var M = b.M; float dx = x - u.X, dz = z - u.Z; u.X = x; u.Z = z; for (int i = u.O; i < u.O + u.N0; i++) { M.X[i] += dx; M.Z[i] += dz; } if (u.Veh != null) { u.Veh.X = x; u.Veh.Z = z; } }
    static void Pose1(Battle b, Unit u, Pose p, float v = 0) { for (int i = u.O; i < u.O + u.N0; i++) { b.M.Sta[i] = p; b.M.V[i] = v; } u.Speed = v; }

    static void Table()
    {
        var l = Lane("m014", 900); Console.WriteLine("多远能发现（米，坎尼的开阔地）：          直立不动   跑动   蹲着   趴着   刚开过火"); var skies = new (string n, Action<BattleSetup> s)[] { ("晴天", s => s.Sky = Sky.Sun), ("雾天", s => s.Sky = Sky.Mist), ("阴夜", s => { s.Night = true; s.Hour = 23; s.Sky = Sky.Dull; }), ("月夜", s => { s.Night = true; s.Hour = 23; s.Sky = Sky.Clear; }) };
        var rows = new Dictionary<string, float[]>(); foreach (var (n, set) in skies) foreach (var (o, e, men, label) in new[] { (Rifle, Rifle, 10, "步枪班看步枪班"), (Snip, Rifle, 10, "狙击手看步枪班"), (Musket, Musket, 120, "火枪连看火枪连"), (Musket, Bow, 40, "火枪连看弓手"), (Rifle, Musket, 120, "步枪班看火枪连"), (Rifle, Tank, 1, "步枪班看坦克") })
            {
                var b = Make("m014", set, (0, o, o == Musket ? 120 : 8, l.x, l.z, 0), (1, e, men, l.x + 100, l.z, 0)); b.Sight.AutoFlares = false; b.Setup.Night = false; var u = b.Units[0]; var E = b.Units[1]; bool night = n.Contains('夜'); float D(Pose p, float v, bool fire) => Dist(b, u, E, l, 890, () => { Pose1(b, E, p, v); E.ShotT = fire ? b.T : -99; E.Still = 9; b.Setup.Night = night; b.Sight.Flares.Clear(); }); var R = new[] { D(Pose.Stand, 0, false), D(Pose.Stand, 2, false), D(Pose.Crouch, 0, false), D(Pose.Prone, 0, false), D(Pose.Prone, 0, true) }; rows[n + label] = R; Console.WriteLine($"  {n} {label,-10} {string.Join(" ", R.Select(v => v.ToString("f0").PadLeft(8)))}");
            }
        var day = rows["晴天步枪班看步枪班"]; Check(day[1] > day[0] && day[0] > day[2] && day[2] > day[3] && day[4] > day[3], "姿势没起作用"); Check(day[3] is > 120 and < 300, $"趴着的班 {day[3]} 米发现"); Check(rows["晴天火枪连看火枪连"][0] > 800, "开阔地上的连队看不见"); Check(rows["晴天狙击手看步枪班"][3] > day[3] * 1.2f, "狙击镜没用"); var nt = rows["阴夜步枪班看步枪班"]; Check(nt[1] <= 130 && nt[4] > 350, $"夜里 {nt[1]}，枪口火光 {nt[4]}"); Check(rows["月夜步枪班看步枪班"][1] > nt[1], "月光没用"); Check(rows["阴夜火枪连看弓手"][4] < 200, "弓手夜里放箭不该有火光"); Check(rows["雾天火枪连看火枪连"][1] is > 200 and <= 290, "雾天距离");
    }
    // 一样的两队互相看：同时看见；林子里、庄稼里的要走近
    static void Open()
    {
        var l = Lane("m014", 600); var b = Make("m014", null, (0, Rifle, 10, l.x, l.z, 0), (1, Rifle, 10, l.x + l.dx * 300, l.z + l.dz * 300, 0)); int same = 0, all = 0; for (float d = 60; d < 600; d += 15) { Place(b, b.Units[1], l.x + l.dx * d, l.z + l.dz * d); b.T += 60; Tick(b, 2); bool p = b.Units[0].Near.Any(c => c.L), q = b.Units[1].Near.Any(c => c.L); all++; if (p == q) same++; } Console.WriteLine($"开阔地互相看：{all} 个距离，两边一致的 {same}"); Check(same == all, "一样的两队，一边看见一边看不见");
        foreach (var (code, name) in new[] { (1, "林子"), (0, "庄稼") })
        {
            foreach (var f in new[] { "m014", "m051", "m053", "m068", "m101", "m043" })
            {
                var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var r = new Random(8); int done = 0; var D = new List<float>(); for (int q = 0; q < 60000 && done < 8; q++)
                {
                    float x = (float)r.NextDouble() * 1000 - 500, z = (float)r.NextDouble() * 1000 - 500; bool In(float px, float pz) => code == 1 ? L.At(px, pz) == 1 : L.CropAt(px, pz) > 1.38f && L.At(px, pz) != 1; bool ok = true; for (int i = -1; i <= 1 && ok; i++) for (int j = -1; j <= 1 && ok; j++) ok = In(x + i * 5, z + j * 5); if (!ok) continue; var bb = Make(f, null, (0, Rifle, 8, x + 300, z, 0), (1, Rifle, 8, x, z, 0)); var u = bb.Units[0]; float seen = 0; for (float d = 200; d >= 10; d -= 10) { float X = x + d; if (X > 590) continue; Place(bb, u, X, z); bb.T += 60; Tick(bb, 2); if (u.Near.Any(c => c.L)) { seen = d; break; } } done++; D.Add(seen); Check(seen <= HideMax, $"{f} 藏在{name}里的班 {seen} 米就被看见"); Check(bb.Units[1].Hid > 0, name + "里不算藏着"); } if (done > 2) { Console.WriteLine($"  {f} 藏在{name}里不动的班：{string.Join(" ", D.Select(d => d.ToString("f0")))} 米发现"); break; }
            }
        }
    }
    const float HideMax = 90;
    // 四个阵营两两结盟；没结盟的六个阵营
    static void Teams()
    {
        var l = Lane("m014", 500); var us = new (int, string, int, float, float, float)[] { (0, Rifle, 10, l.x, l.z, 0), (1, Rifle, 10, l.x - l.dx * 15, l.z - l.dz * 15, 0), (2, Rifle, 10, l.x + l.dx * 200, l.z + l.dz * 200, 0), (3, Rifle, 10, l.x + l.dx * 230, l.z + l.dz * 230, 0) }; var b = Make("m014", s => { s.Factions[0].Team = s.Factions[1].Team = 0; s.Factions[2].Team = s.Factions[3].Team = 1; }, us); Tick(b, 3); var U = b.Units; Check(U[0].SeenBy == 0b1111 && U[2].SeenBy == 0b1111, $"结盟时谁看得见谁 {U[0].SeenBy:b} {U[2].SeenBy:b}"); Check(U[0].Near.Count == 2 && U[0].Near.All(c => c.E.Fac >= 2), "把盟友当敌人了"); Check(b.Sight.Known(1, U[2]) < 1 && !b.Sight.Hidden(U[2], 0), "盟友没有共享视野");
        for (int f = 0; f < 2; f++) Place(b, U[2 + f], l.x + l.dx * (450 + f * 20), l.z + l.dz * (450 + f * 20)); foreach (var u in new[] { U[2], U[3] }) { Pose1(b, u, Pose.Prone); } Tick(b, 20); Check((U[2].SeenBy & 1) == 0 && U[2].Seen > 4 && b.Sight.Hidden(U[2], 0), $"趴在 450 米外还看得见 {U[2].SeenBy:b} {U[2].Seen}"); Check(U[0].Near.Count == 0, "过了很久还记得");
        var r = new Random(6); var six = Enumerable.Range(0, 24).Select(i => (i % 6, Rifle, 10, l.x + l.dx * i * 20f, l.z + l.dz * i * 20f + (i % 2) * 6, 0f)).ToArray(); b = Make("m014", null, six); Tick(b, 4); foreach (var u in b.Units) { Check((u.SeenBy >> u.Fac & 1) == 1, "自己人看不见自己"); for (int i = 1; i < u.Near.Count; i++) Check(u.Near[i].D >= u.Near[i - 1].D, "名单没按远近排"); Check(u.Near.All(c => c.E.Fac != u.Fac), "名单里有自己人"); } Console.WriteLine($"六个阵营 24 队挤在一条线上：每队平均看见 {b.Units.Average(u => u.Near.Count(c => c.L)):f1} 队，知道 {b.Units.Average(u => u.Near.Count):f1} 队"); Check(b.Units.All(u => u.SeenBy == 63), "六个阵营没有互相看见");
    }
    // 屋里的人只能从窗口看，外头的人也只能从窗口看见他
    static void House()
    {
        int win = 0, room = 0, all = 0, back = 0; foreach (var f in new[] { "m059", "m068", "m051", "m014" })
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); var cv = new Cover(L); foreach (var h in L.D.Houses.Where(h => Rooms.Livable(L, h.I) && MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 450).Take(14))
            {
                var (s0, s1) = cv.Berths(h.I); int w = -1, p = -1; for (int i = s0; i < s1; i++) { ref var s = ref cv.S[i]; if (s.K == CovK.Win && w < 0 && s.Up == 0 && L.LosY(s.X, s.Z, h.By + 1.6f, s.X + s.Nx * 45, s.Z + s.Nz * 45, L.Y(s.X + s.Nx * 45, s.Z + s.Nz * 45) + 1.5f) && L.InBox(s.X + s.Nx * 45, s.Z + s.Nz * 45, 4) < 0) w = i; if (s.Side == -2) p = i; } if (w < 0) continue; var S = cv.S[w]; float X = S.X + S.Nx * 45, Z = S.Z + S.Nz * 45; var b = Make(f, null, (0, Rifle, 2, X, Z, 0), (1, Rifle, 1, S.X, S.Z, 0)); var M = b.M; int m = b.Units[1].O;
                // 部署时步枪班会自己找掩体。让两人站回窗前 45 米，左右各半米，免得躲进旁边的屋子。
                var outside = b.Units[0]; outside.X = X; outside.Z = Z; Pose1(b, outside, Pose.Stand);
                for (int i = outside.O; i < outside.O + outside.N0; i++)
                {
                    b.Cover.Release(i); M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; float a = i - outside.O - .5f;
                    M.X[i] = X + S.Nz * a; M.Z[i] = Z - S.Nx * a; M.Y[i] = b.L.Y(M.X[i], M.Z[i]);
                }
                void At(int slot) { ref var q = ref b.Cover.S[slot]; M.X[m] = q.X; M.Z[m] = q.Z; M.In[m] = (short)h.I; M.Rm[m] = q.Room; M.Fl[m] = b.Cover.Floor(slot); b.Cover.Take(slot, m); b.Units[1].X = q.X; b.Units[1].Z = q.Z; b.T += 60; Tick(b, 3); }
                all++; At(w); if (b.Units[0].Near.Any(c => c.L)) win++; if (b.Units[1].Near.Any(c => c.L)) back++; if (p >= 0) { var n = L.Now(h.I); At(p); if (b.Units[0].Near.Any(c => c.L)) room++; }
            }
        }
        Console.WriteLine($"房屋 {all} 座：窗口前 45 米互相看见 {win}/{back}，躲在屋里（不在窗口）被看见 {room}"); Check(win == all && back == all, "窗口里外看不见"); Check(room <= all / 4, "躲在里屋还被看见");
    }
    // 照明弹
    static void Night()
    {
        var l = Lane("m014", 500); var b = Make("m014", s => { s.Night = true; s.Sky = Sky.Dull; s.Hour = 23; }, (0, Rifle, 10, l.x, l.z, 0), (1, Rifle, 10, l.x + l.dx * 220, l.z + l.dz * 220, 0)); Check(b.SightMax == 120, "夜里最远 " + b.SightMax); b.Sight.Flares.Clear(); Tick(b, 2); bool dark = b.Units[0].Near.Any(c => c.L); b.Sight.Light(b.Units[0], b.Units[1].X + 30, b.Units[1].Z); Tick(b, 1); bool lit = b.Units[0].Near.Any(c => c.L); Check(!dark && lit, $"照明弹：打之前 {dark} 打之后 {lit}"); Check(b.Events.Any(e => e.T == EvT.Flare), "没有照明弹事件"); int n = 0; b = Make("m014", s => { s.Night = true; s.Sky = Sky.Dull; }, (0, Rifle, 10, l.x, l.z, 0), (1, Rifle, 10, l.x + l.dx * 200, l.z + l.dz * 200, 0)); for (int i = 0; i < 240; i++) { Tick(b); n += b.Events.Count(e => e.T == EvT.Flare); b.Events.Clear(); } Console.WriteLine($"夜里两个班隔 200 米，两分钟打了 {n} 发照明弹"); Check(n is >= 4 and <= 14, $"照明弹 {n} 发");
    }
    // 战壕里：站在踏台上看得见，蹲在壕底看不见
    static void Trench()
    {
        var L = new LandState(LandData.Load(Skirmish.Map("m059").Path)); _ = new Nav(L); var cv = new Cover(L); int step = 0, down = 0, all = 0; for (int i = 0; i < cv.N && all < 25; i += 61) { ref var s = ref cv.S[i]; if (s.K != CovK.Step || MathF.Abs(s.X) > 450 || MathF.Abs(s.Z) > 450) continue; float X = s.X + s.Nx * 100, Z = s.Z + s.Nz * 100; if (L.Deep(X, Z) > .3f || L.At(X, Z) == 1 || L.InBox(X, Z, 2) >= 0 || !L.Los(s.X, s.Z, .5f, X, Z, 1.2f)) continue; var b = Make("m059", null, (0, Rifle, 1, X, Z, 0), (1, Rifle, 1, s.X, s.Z, 0)); var M = b.M; int m = b.Units[1].O; all++; b.Cover.Take(i, m); M.X[m] = s.X; M.Z[m] = s.Z; M.Up[m] = 1; b.T += 60; Tick(b, 3); if (b.Units[0].Near.Any(c => c.L)) step++; b.Cover.Release(m); M.X[m] = s.X - s.Nx * .5f; M.Z[m] = s.Z - s.Nz * .5f; M.Sta[m] = Pose.Crouch; M.Up[m] = 0; b.T += 60; Tick(b, 3); if (b.Units[0].Near.Any(c => c.L)) down++; }
        Console.WriteLine($"战壕 {all} 处，100 米外：站上踏台被看见 {step}，蹲在壕底被看见 {down}"); Check(all > 5 && step >= all * .8f, "踏台上的人看不见"); Check(down < step, "蹲在壕底和站着一样显眼");
    }
    // 直升机往下看、地上的人往上看
    static void Planes()
    {
        var l = Lane("m014", 500); string hel = Db.Kinds.First(k => k.Cls == Cls.Air && k.Ac != null && Db.Air[k.Ac].Hel).Id, jet = Db.Kinds.First(k => k.Cls == Cls.Air && k.Ac != null && !Db.Air[k.Ac].Hel).Id; foreach (var (k, night, wood) in new[] { (hel, false, false), (hel, true, false), (jet, false, false), (hel, false, true) })
        {
            var b = Make("m014", s => { s.Night = night; s.Sky = Sky.Dull; }, (0, k, 1, l.x, l.z, 0), (1, Rifle, 10, l.x + l.dx * 500, l.z + l.dz * 500, 0)); b.Sight.AutoFlares = false; var u = b.Units[0]; if (u.Air == null) { u.Air = new AirRec { Key = u.K.Ac }; u.Air.Planes.Add(new AirRec.Plane()); }
            // 固定翼开战时在场外待命，直升机停在地上。这里只走视野，直接把飞机放到空中。
            u.X = l.x; u.Z = l.z; foreach (var p in u.Air.Planes) { p.Gone = p.Gear = false; p.X = u.X; p.Z = u.Z; p.Y = b.L.Y(u.X, u.Z) + 80; }
            Place(b, b.Units[1], l.x + l.dx * 500, l.z + l.dz * 500);
            if (wood) Pose1(b, b.Units[1], Pose.Prone); else Pose1(b, b.Units[1], Pose.Stand, 2); b.T += 60; Tick(b, 4); bool dn = u.Near.Any(c => c.L), up = (u.SeenBy & 2) != 0; Console.WriteLine($"  {Db.Kind[k].Label} {(night ? "夜" : "日")} 80 米高、500 米外{(wood ? "趴着" : "跑着")}的班：飞机看见 {dn}，班看见飞机 {up}"); if (!night) Check(up && dn != wood, $"{k} 看不见"); else Check(!up, "夜里 500 米外看见了没亮灯的飞机"); Check(b.Units[1].Near.Count == 0, "飞机进了步兵的名单");
        }
    }
    // 占房子：盟友一起住不换主人，敌人进来就是争夺，人走光 3 秒以后才算没人；倒一块墙板（盒子没动）也要多一个口子
    static void Hold()
    {
        int done = 0; foreach (var f in new[] { "m068", "m000", "m084" })
        {
            var L0 = new LandState(LandData.Load(Skirmish.Map(f).Path)); var h = L0.D.Houses.First(h => Rooms.Livable(L0, h.I) && h.W > 8 && MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 400 && L0.Now(h.I).Gates.Any(g => g.K == 'd' && !g.Blocked)); var b = Make(f, s => { s.Factions[0].Team = s.Factions[1].Team = 0; s.Factions[2].Team = 1; }, (0, Rifle, 4, 300, 300, 0), (1, Rifle, 9, 300, 310, 0), (2, Rifle, 3, -300, 300, 0)); var M = b.M; var n = b.L.Now(h.I); int k0 = n.P.Rm.Length - 1;
            void Put(int u, bool inn) { var U = b.Units[u]; var r = n.P.Rm[Math.Min(u, k0)]; for (int i = U.O; i < U.O + U.N0; i++) { if (inn) { h.World((r.X0 + r.X1) / 2, (r.Z0 + r.Z1) / 2, out M.X[i], out M.Z[i]); M.In[i] = (short)h.I; M.Rm[i] = (short)r.Id; M.Fl[i] = r.Y; } else { M.X[i] = 300; M.Z[i] = 300; M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; } } } var ds = n.Gates.Where(g => g.K == 'd' && !g.Blocked).ToArray();
            Put(0, true); Tick(b, 40); Check(n.Side == 0 && !n.Both && n.Tot[0] == 4 && n.In(0, 0) == 4, $"{f} 占住了 {n.Side}"); Check(ds.All(g => g.Bar), f + " 住稳了没把门顶上"); float since = n.Since; Put(1, true); Tick(b, 4); Check(n.Side == 0 && n.Since == since && !n.Both, $"{f} 盟友多就换了主人 {n.Side}"); Put(2, true); Tick(b); Check(n.Both && n.Foes(b, 2) == 13 && n.Foes(b, 0) == 3, $"{f} 敌人进来不算争夺 {n.Foes(b, 2)}/{n.Foes(b, 0)}"); Put(2, false); Tick(b, 40); Check(!n.Both && n.Side == 0, f + " 打退了敌人");
            Put(0, false); Tick(b, 1); Check(n.Side == 1, $"{f} 主人走了盟友接着守 {n.Side}"); Put(1, false); Tick(b, 5); Check(n.Side == 1, f + " 人刚走 2.5 秒就算没人了"); Tick(b, 3); Check(n.Side == -1 && ds.All(g => !g.Bar), $"{f} 空了 4 秒还算有人 {n.Side}");
            var o = b.L.D.Houses.First(q => q.I != h.I && Rooms.Livable(b.L, q.I) && q.W > 8 && !q.Cored); var m = b.L.Now(o.I); int g0 = m.Gates.Count, ver = b.L.Version; var kk = b.L.Hurt(o.I).K[0]; kk[kk.Length / 2] = 0; Tick(b); Check(b.L.Version == ver && m.Gates.Count == g0 + 1 && m.Gates[^1].K == 'h', $"{f} 没人住的房子倒了墙板，口子 {g0} → {m.Gates.Count}"); Tick(b, 3); Check(m.Gates.Count == g0 + 1, f + " 一个洞记了几遍"); done++;
        }
        Console.WriteLine($"占房子 {done} 座：换主人、盟友同住、争夺、走空、墙洞都对");
    }
    // 眼睛多高：骑马、骑象、楼上、趴着、桥上、图边上
    static void Eyes()
    {
        var l = Lane("m014", 500); var b = Make("m014", null, (0, Rifle, 2, l.x, l.z, 0), (1, Rifle, 2, l.x + l.dx * 100, l.z + l.dz * 100, 0)); var M = b.M; float g = b.L.D.Bare(M.X[0], M.Z[0]); foreach (var (m, p, want) in new[] { (Mount.Foot, Pose.Stand, 1.6f), (Mount.Foot, Pose.Crouch, 1f), (Mount.Foot, Pose.Prone, .42f), (Mount.Horse, Pose.Stand, 2.4f), (Mount.Elephant, Pose.Stand, 3.4f), (Mount.Chariot, Pose.Stand, 2.2f) }) { M.Mnt[0] = m; M.Sta[0] = p; Check(MathF.Abs(b.Sight.EyeY(0) - g - want) < .01f, $"{m} {p} 眼睛高 {b.Sight.EyeY(0) - g:f2}，该是 {want}"); }
        foreach (var (x, z) in new[] { (599f, 0f), (-640f, 640f), (647f, -647f) }) { Place(b, b.Units[0], x, z); Place(b, b.Units[1], x * .9f, z * .9f); Tick(b, 2); Check(!float.IsNaN(b.Sight.EyeY(b.Units[0].O)) && b.Units[0].Near.Count == 1, $"图边上 {x},{z} 看不见 {M0.Hyp(x, z) * .1f:f0} 米外的班"); }
        // 楼上看得比楼下远：同一面墙上下两扇窗，看窗外 60 到 200 米的趴着的人
        int up = 0, dn = 0, all = 0; foreach (var f in new[] { "m068", "m084", "m088", "m051" }) { var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); var cv = new Cover(L); foreach (var h in L.D.Houses.Where(h => Rooms.Livable(L, h.I) && h.Rooms.Fl.Length > 1 && MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 420).Take(30)) { var (s0, s1) = cv.Berths(h.I); int a = -1, c = -1; for (int i = s0; i < s1; i++) if (cv.S[i].K == CovK.Win) { if (cv.S[i].Up == 1 && a < 0) a = i; } if (a < 0) continue; for (int i = s0; i < s1; i++) if (cv.S[i].K == CovK.Win && cv.S[i].Up == 0 && cv.S[i].Side == cv.S[a].Side) { c = i; break; } if (c < 0) continue; Check(MathF.Abs(cv.Floor(a) - cv.Floor(c) - h.Rooms.Fl[1]) < 1.3f && cv.Floor(a) > cv.Floor(c) + 1.4f, $"{f} 房 {h.I} 二楼只高 {cv.Floor(a) - cv.Floor(c):f1}"); for (int d = 60; d <= 200; d += 20) { float x = h.X + cv.S[a].Nx * d, z = h.Z + cv.S[a].Nz * d; if (L.InBox(x, z, 1) >= 0) continue; float y = L.D.Bare(x, z) + .42f; all++; if (Rooms.Shot(L, a, x, z, y)) up++; if (Rooms.Shot(L, c, x, z, y)) dn++; } } }
        Console.WriteLine($"窗外 60–200 米趴着的人 {all} 处：二楼看得见 {up}，一楼看得见 {dn}"); Check(all > 60 && up >= dn, "楼上看得还没楼下远");
        // 马队、象队比步兵扎眼
        float See(string k, int men, Mount m) { var q = Make("m014", null, (0, Rifle, 8, l.x, l.z, 0), (1, k, men, l.x + l.dx * 100, l.z + l.dz * 100, 0)); var u = q.Units[1]; for (int i = u.O; i < u.O + u.N0; i++) q.M.Mnt[i] = m; Tick(q, 2); return u.SeeR; } float ft = See(Musket, 60, Mount.Foot), hs = See(Horse, 60, Mount.Horse), el = See(Ele, 6, Mount.Elephant); Console.WriteLine($"多远认得出来：60 个步兵 {ft:f0}，60 骑 {hs:f0}，6 头象 {el:f0} 米"); Check(hs > ft && el > 700, "骑马的不比走路的扎眼");
    }
    // 车上的镜子、夜视、雨雪
    static void Glasses()
    {
        var l = Lane("m014", 900); Kind V(Func<VehDef, bool> f) => Db.Kinds.FirstOrDefault(k => k.Cls == Cls.Veh && k.Vh != null && Db.Veh.TryGetValue(k.Vh, out var v) && f(v)); var o = new List<string>(); float D(string k, int men, Action<BattleSetup> set, float max = 890) { var b = Make("m014", set + (s => s.Sight = 900), (0, k, men, l.x, l.z, 0), (1, Rifle, 10, l.x + 100, l.z, 0)); b.Sight.AutoFlares = false; if (b.Units[0].Cls == Cls.Veh && b.Units[0].Veh == null) b.Units[0].Veh = new VehRec { Key = b.Units[0].K.Vh, X = l.x, Z = l.z, Y = b.L.Y(l.x, l.z), Hh = 1.2f }; return Dist(b, b.Units[0], b.Units[1], l, max, () => { Pose1(b, b.Units[1], Pose.Stand); b.Units[1].ShotT = -99; }); }
        var ww = V(v => !v.W2 && !v.Cw && v.Nv == 0); var w2 = V(v => v.W2); var cw = V(v => v.Cw); float a = D(Rifle, 8, s => s.Sky = Sky.Sun), t1 = D(ww.Id, 1, s => s.Sky = Sky.Sun), t2 = D(w2.Id, 1, s => s.Sky = Sky.Sun), t3 = D(cw.Id, 1, s => s.Sky = Sky.Sun); Console.WriteLine($"白天看站着的班：步兵 {a:f0}，{ww.Label} {t1:f0}，{w2.Label} {t2:f0}，{cw.Label} {t3:f0} 米"); Check(t1 >= a - 20 && t2 > t1 && t3 > t2, "车长的镜子没用");
        float last = 0; for (int nv = 0; nv <= 3; nv++) { int q = nv; var k = V(v => v.Nv == q); if (k == null) { o.Add($"夜视 {nv} 级没有车"); continue; } float d = D(k.Id, 1, s => { s.Night = true; s.Sky = Sky.Dull; }); o.Add($"夜视 {nv} 级 {k.Label} {d:f0}"); Check(d > last, $"夜视 {nv} 级不比低一级的远"); last = d; } Console.WriteLine("阴夜看站着的班：" + string.Join("，", o));
        float Sk(Sky s, bool n) => D(Rifle, 8, q => { q.Night = n; q.Sky = s; }); float rn = Sk(Sky.Rain, false), sn = Sk(Sky.Snow, false), ms = Sk(Sky.Mist, false), nr = Sk(Sky.Rain, true), ns = Sk(Sky.Snow, true), nm = Sk(Sky.Mist, true), nd = Sk(Sky.Dull, true); Console.WriteLine($"雨 {rn:f0} 雪 {sn:f0} 雾 {ms:f0}；夜里：雨 {nr:f0} 雪 {ns:f0} 雾 {nm:f0} 阴 {nd:f0} 米"); Check(rn <= a && sn <= rn && ms < sn && nm <= nr && nr <= nd && nd <= ns, "雨雪雾的先后不对");
    }
    // 坐在车里、飞机里的：知道的和车长一样，但飞机的空中目标不进步兵的名单；下车以后自己看
    static void Riders()
    {
        var l = Lane("m014", 500); string hel = Db.Kinds.First(k => k.Cls == Cls.Air && k.Ac != null && Db.Air[k.Ac].Hel).Id; var b = Make("m014", null, (0, hel, 1, l.x, l.z, 0), (0, Rifle, 8, l.x, l.z, 0), (1, hel, 1, l.x + l.dx * 400, l.z + l.dz * 400, 0), (1, Rifle, 10, l.x + l.dx * 300, l.z + l.dz * 300, 0)); var U = b.Units; foreach (var u in new[] { U[0], U[2], U[3] }) { if (u.Cls != Cls.Air) { Pose1(b, u, Pose.Stand, 2); continue; } u.Air ??= new AirRec { Key = u.K.Ac }; if (u.Air.Planes.Count == 0) u.Air.Planes.Add(new AirRec.Plane()); foreach (var p in u.Air.Planes) { p.X = u.X; p.Z = u.Z; p.Y = b.L.Y(u.X, u.Z) + 60; } }
        U[1].RideIn = 0; for (int i = U[1].O; i < U[1].O + U[1].N0; i++) b.M.Mnt[i] = Mount.Riding; Tick(b, 3); Check(U[0].Near.Any(c => c.E == U[2] && c.L) && U[0].Near.Any(c => c.E == U[3]), "直升机没看见对面的"); Check(U[1].Near.All(c => c.E.Cls != Cls.Air) && U[1].Near.Any(c => c.E == U[3]), "坐在机舱里的班名单不对"); Check(U[3].Near.All(c => c.E != U[1]), "看见了机舱里的人"); Check(U[1].SeenBy == U[0].SeenBy, "机舱里的班和飞机一起被看见");
        U[1].RideIn = -1; for (int i = U[1].O; i < U[1].O + U[1].N0; i++) b.M.Mnt[i] = Mount.Foot; Tick(b, 3); Check(U[3].Near.Any(c => c.E == U[1] && c.L) && U[1].Near.Any(c => c.E == U[3] && c.L), "下了飞机还看不见");
        for (int i = U[3].O; i < U[3].O + U[3].N0; i++) b.M.Alive[i] = 0; U[3].N = 0; U[3].State = UState.Gone; Tick(b, 1); Check(U[1].Near.All(c => c.E != U[3]) && U[3].Near.Count == 0, "死光的班还在名单里");
    }
    // 整场仗一刻一刻走：单线程和多线程一样；每次视野分配多少
    static void Steps()
    {
        var us = new List<(int, string, int, float, float, float)>(); var r = new Random(21); for (int i = 0; i < 60; i++) us.Add((i % 5, new[] { Rifle, Musket, Horse, Mg }[i / 5 % 4], i / 5 % 4 is 1 or 2 ? 60 : 8, (float)r.NextDouble() * 700 - 350, (float)r.NextDouble() * 700 - 350, 0)); Action<BattleSetup> set = s => { s.Night = true; s.Sky = Sky.Clear; s.Factions[3].Team = 0; s.Factions[0].Team = 0; s.Factions[1].Team = 1; s.Factions[2].Team = 2; s.Factions[4].Team = 4; }; var a = Make("m068", set, us.ToArray()); var b = Make("m068", set, us.ToArray()); b.Serial = false; int diff = 0; for (int t = 0; t < 200; t++) { a.Step(); b.Step(); if (t % 40 == 0) foreach (var q in new[] { a, b }) for (int i = t / 40; i < 60; i += 7) q.Units[i].ShotT = q.T; if (t % 10 != 0) continue; for (int i = 0; i < 60; i++) { var u = a.Units[i]; var v = b.Units[i]; if (u.SeenBy != v.SeenBy || u.Seen != v.Seen || u.SeeR != v.SeeR || !u.Near.Select(c => (c.E.Id, c.D, c.L)).SequenceEqual(v.Near.Select(c => (c.E.Id, c.D, c.L)))) diff++; } }
        Check(diff == 0, $"整场仗单线程和多线程差 {diff} 处"); Check(a.Sight.Flares.Count == b.Sight.Flares.Count, "照明弹数不一样"); long g = 0; for (int i = 0; i < 20; i++) { a.Tick += 10; a.T += .5f; a.Events.Clear(); long g0 = GC.GetAllocatedBytesForCurrentThread(); a.Sight.Step(); if (i >= 10) g += GC.GetAllocatedBytesForCurrentThread() - g0; } Console.WriteLine($"夜里 5 个阵营 60 队走 200 刻：单线程和多线程不同 {diff} 处；单线程每次视野分配 {g / 10} 字节"); Check(g / 10 < 4000, "视野分配太多");
    }
    // 200 支部队 1 万人：用时、分配、单线程和多线程一样
    static void Load(string map, int per, int men, bool night)
    {
        var r = new Random(12); var us = new List<(int, string, int, float, float, float)>(); var L = new LandState(LandData.Load(Skirmish.Map(map).Path)); var nv = new Nav(L); int n = 10000 / (men <= 100 ? 50 : men), tot = 0; if (men <= 100) n = 200; else n = 2 * per; for (int i = 0; i < n; i++) { int f = i % 4; string k = men > 100 ? new[] { Musket, Bow, Horse, Musket }[i / 4 % 4] : new[] { Rifle, Musket, Mg, Tank, Rifle, Bow }[i / 4 % 6]; int m = k == Tank ? 1 : k == Mg ? 6 : k == Rifle ? 10 : men > 100 ? 85 : 140; float x, z; do { x = (float)r.NextDouble() * 900 - 450; z = (float)r.NextDouble() * 900 - 450; } while (!nv.Open(NavC.Foot, x, z)); tot += m; us.Add((f, k, m, x, z, 0)); }
        Action<BattleSetup> set = s => { s.Night = night; s.Sky = Sky.Clear; s.Factions[0].Team = 0; s.Factions[1].Team = 1; s.Factions[2].Team = 0; s.Factions[3].Team = 2; }; var a = Make(map, set, us.ToArray()); var b = Make(map, set, us.ToArray()); b.Serial = false; var q = new Random(3); double se = 0; var ps = new List<double>(); long al = 0; for (int i = 0; i < 60; i++) { for (int k = 0; k < a.M.N; k += 7) { a.M.X[k] += (float)q.NextDouble() - .5f; b.M.X[k] = a.M.X[k]; } if (i % 5 == 0) { a.Units[i].ShotT = a.T; b.Units[i].ShotT = b.T; } var sw = Stopwatch.StartNew(); Tick(a); se += sw.Elapsed.TotalMilliseconds; long g = GC.GetTotalAllocatedBytes(); sw.Restart(); Tick(b); double ms = sw.Elapsed.TotalMilliseconds; if (i >= 10) { ps.Add(ms); al += GC.GetTotalAllocatedBytes() - g; } }
        ps.Sort(); double pa = ps[ps.Count / 2]; int diff = 0; for (int i = 0; i < a.Units.Count; i++) { var u = a.Units[i]; var v = b.Units[i]; if (u.SeenBy != v.SeenBy || u.Seen != v.Seen || u.Near.Count != v.Near.Count) { diff++; continue; } for (int k = 0; k < u.Near.Count; k++) if (u.Near[k].E.Id != v.Near[k].E.Id || u.Near[k].L != v.Near[k].L) { diff++; break; } }
        Console.WriteLine($"{map} {(night ? "夜" : "日")} {n} 队 {tot} 人四个阵营：多线程中位 {pa:f2} 毫秒（九成 {ps[ps.Count * 9 / 10]:f1}，最长 {ps[^1]:f1}），单线程 {se / 60:f1} 毫秒，每次分配 {al / 50 / 1024} KB；每队看见 {a.Units.Average(u => u.Near.Count(c => c.L)):f1} 队、知道 {a.Units.Average(u => u.Near.Count):f1} 队；两种跑法不同的 {diff} 队"); Check(diff == 0, map + " 多线程结果不一样"); Check(pa < 6, $"{map} 视野 {pa:f1} 毫秒，太慢");
    }
}
