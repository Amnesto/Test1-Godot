using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Era.Sim.Sea;

// 船型、国家、海图。db.json 给外形、炮位、造价、名字（网页版），ship.json 给真实的排水量、装甲、推进、鱼雷、传感器
public sealed partial class SeaDb
{
    static readonly Regex Arm = new(@"^(?:x:([^:]+):)?([a-z])?([\d.]+)([a-z][a-z0-9]*)((?::-?[\d.]+)*)(?:\+([\d.]+))?(?:~([\d.]+))?$", RegexOptions.Compiled);
    static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static string Dot(float x) => x.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', 'p');

    // 上甲板在船长方向某处离水多高：干舷加上抬高的甲板段（rd：[起, 止, 加高]，−1 船尾 1 船头）
    static float DeckY(JsonElement e, float fb, float L, float z) { float y = fb, s = z / (L / 2); if (J.E(e, "rd") is { ValueKind: JsonValueKind.Array } rd) foreach (var q in rd.EnumerateArray()) { var f = J.Fs(q); if (f != null && f.Length >= 3 && s >= f[0] && s <= f[1]) y = MathF.Max(y, fb + f[2]); } return y; }
    // 船壳半宽的粗样子，只用来摆“贴着船边”的炮（网页版写 x=1）；船体那一组有真网格以后照网格挪
    static float Side(ShipType t, float z) { float s = MathF.Min(1, MathF.Abs(z) / (t.L / 2)); return t.B / 2 * (1 - MathF.Pow(s, z > 0 ? 2.6f : 3.4f) * .82f); }

    void LoadShips(JsonElement db, JsonElement real)
    {
        var rows = real.GetProperty("rows"); var aaT = real.GetProperty("aa"); var aaOf = new Dictionary<(string, int), (string gun, int n)>(); foreach (var p in aaT.EnumerateObject()) foreach (var q in p.Value.EnumerateObject()) aaOf[(p.Name, int.Parse(q.Name))] = (q.Value[0].GetString(), q.Value[1].GetInt32());
        var gun = Guns.ToDictionary(g => g.Key); int gi(string k, string who) { int i = Array.FindIndex(Guns, g => g.Key == k); return i >= 0 ? i : throw new Exception($"{who}：没有炮 {k}"); } var pools = db.GetProperty("POOL"); var list = new List<ShipType>(); short mild = SteelId("mild", "船壳");
        foreach (var p in db.GetProperty("SHIP").EnumerateObject())
        {
            var e = p.Value; if (!rows.TryGetProperty(p.Name, out var r)) throw new Exception($"ship.json 里没有 {p.Name}"); string fam = J.S(e, "fam"), prop = J.S(e, "prop"), pr = J.S(r, "pr"), pre = p.Name.Length > 2 && p.Name[2] == '_' ? p.Name[..2] : ""; int d = J.I(e, "d"); bool iron = fam == "iron", wood = J.B(e, "wd"), sub = J.B(e, "sub");
            float fb = e.TryGetProperty("fb", out _) ? J.F(e, "fb") : 1.9f + 2.1f * Math.Max(1, d); var eras = J.Ss(e, "eras"); int crew = J.I(e, "crew");
            var t = new ShipType
            {
                Key = p.Name, Name = J.S(e, "name"), Raw = e, Eras = eras, Nats = J.Ss(e, "nats"), Names = [.. J.Ss(e, "nm")], L = J.F(e, "L"), B = J.F(e, "B"), Dr = J.F(r, "dr", J.F(e, "dr")), Fb = fb, Cost = J.F(e, "cost"), Pack = Math.Max(1, J.I(e, "pack", 1)), Crew = crew,
                Src = (eras.Contains("m2") ? "2020 年代海战编成，见 naval-m2；" : eras.Contains("m0") ? "2000 年代海战编成，见 naval-m0；" : "船型、炮位、造价：网页版；") + Src(r), RealSrc = Src(r), Disp = J.F(r, "t"), DispSub = J.F(r, "ts"), Marines = J.I(r, "mar"), Rowers = J.I(r, "row"), Kt = J.F(r, "kt"), KtOar = J.F(r, "ko"), KtSub = J.F(r, "ks"), Deep = J.F(r, "deep"), MastTop = J.F(e, "H", fb + 3), BoardH = J.F(e, "hb", fb), Decks = d,
                Fam = fam switch { null or "" => Fam.Line, "wood" => Fam.Wood, "iron" => Fam.Iron, "jk" => Fam.Junk, "jp" => Fam.Japan, "oar" => Fam.Galley, "pol" => Fam.Ancient, "clk" => Fam.Long, "cog" => Fam.Cog, "lou" => Fam.Tower, "fan" => Fam.Fang, "reed" => Fam.Reed, "can" => Fam.Canoe, "raft" => Fam.Raft, _ => throw new Exception($"{p.Name}：没有船型大类 {fam}") },
                Prop = pr != null ? pr[0] switch { 'S' => Prop.Steam, 'T' => Prop.Turbine, 'D' or 'G' => Prop.Diesel, 'N' => Prop.Nuclear, _ => throw new Exception($"{p.Name}：推进 {pr}") } : prop switch { "oar" => Prop.Oar, "mix" => Prop.OarSail, "sail" => Prop.Sail, _ => throw new Exception($"{p.Name}：没写主机") },
                Sub = sub, Nuke = J.B(e, "nuc") || pr != null && pr[0] == 'N', Carrier = J.E(e, "cv").ValueKind == JsonValueKind.Object, Dd = J.B(e, "dd"), Small = J.B(e, "mas") || J.B(e, "tb") && !J.B(e, "dd") && !sub || J.F(e, "L") < 26, FireShip = J.B(e, "fsh"), Corvus = J.B(e, "crv"), High = J.B(e, "ho"), WoodSkin = !iron || wood, Bulk = iron && !wood, OwnOnly = J.B(e, "own"), LocalOnly = J.B(e, "loc"),
                RamK = J.F(e, "ram"), RowerK = J.F(e, "rw", .4f), Noise = J.F(e, "qt", 1), Chaff = J.I(e, "chf") * 2, Aa = J.Fs(e, "aaf") is { Length: 3 } af ? af[0] + af[1] + af[2] : 0
            };
            t.Web = (J.I(J.E(e, "chk"), "groups"), J.I(J.E(e, "chk"), "barrels"), J.Fs(e, "aaf")?[0] ?? 0, J.Fs(e, "aaf")?[1] ?? 0, J.Fs(e, "aaf")?[2] ?? 0, J.F(e, "hp"), J.I(e, "max"), J.F(e, "unit")); t.Scenario = t.Nats.Length == 0;
            if (pr != null && (pr.Length != 2 || !char.IsAsciiDigit(pr[1]))) throw new Exception($"{p.Name}：主机 {pr} 后面没写几根轴（明轮船写 0）"); t.Screws = pr != null ? pr[1] - '0' : 0; int era0 = eras.Length > 0 && GameDb.Get.Era.TryGetValue(eras[0], out var er0) ? er0.I : 11;
            // 船壳：木船是 ship.json 里的船板（b u 两块），铁船钢船没装甲的地方按排水量估一层薄板，潜艇是耐压壳
            string sk = J.S(r, "sk"); if (sk is not (null or "wrought" or "comp")) throw new Exception($"{p.Name}：船壳 {sk}"); t.SkinSteel = SteelId(sk == "wrought" ? sk : "mild", p.Name);
            t.Hull = t.Fam == Fam.Reed ? Hull0.Reed : sk == "comp" ? Hull0.Composite : !iron || wood ? Hull0.Wood : sk == "wrought" ? Hull0.Iron : Hull0.Steel; t.Skin = t.Hull is Hull0.Iron or Hull0.Steel ? MathF.Round(MathF.Pow(t.Disp, .25f) * (t.Hull == Hull0.Iron ? 1.6f : 1.15f), 1) : 0; if (J.E(r, "ph") is { ValueKind: JsonValueKind.Array } ph) { t.Skin = ph[0].GetSingle(); t.SkinSteel = SteelId(ph[1].GetString(), p.Name); }
            t.Cover = J.F(e, "cov", iron ? era0 >= 13 ? .15f : .3f : t.Fam == Fam.Line ? .4f : t.Fam is Fam.Wood or Fam.Junk or Fam.Japan ? .55f : 1); t.BowFrac = J.F(e, "bq", era0 < 8 ? .3f : pre is "jn" or "mi" or "ic" ? .3f : pre == "az" ? .5f : 0);
            float[] lv = J.E(e, "lv") is { ValueKind: JsonValueKind.Array } lva ? [.. lva.EnumerateArray().Select(q => q[0].GetSingle())] : J.F(e, "oa") > 0 && prop is "oar" or "mix" ? [J.F(e, "oa")] : J.F(e, "oa2") > 0 && prop is "oar" or "mix" ? [J.F(e, "oa2")] : []; t.Oars = lv; t.Wheels = fam == "lou" ? J.I(e, "wh") : 0; t.Pegged = t.Fam == Fam.Long && eras.Length > 0 && eras[0] is "bz" or "ia";
            t.SonarK = 0; t.Ecm = era0 >= 16 ? J.F(e, "ecm", t.Small || sub ? .2f : 0) : 0; if (e.TryGetProperty("nmfL", out var nf)) t.Names = [.. t.Names, .. J.Strs(nf)]; t.Names = [.. t.Names.DistinctBy(s => { int c = s.IndexOf((char)124); return c < 0 ? s : s[..c]; })]; t.Origs = [.. t.Names.Select(s => { int c = s.IndexOf((char)124); return c < 0 ? s : s[(c + 1)..]; })]; t.Names = [.. t.Names.Select(s => { int c = s.IndexOf((char)124); return c < 0 ? s : s[..c]; })];

            // ---------- 炮位 ----------
            var M = new List<MountSpec>(); if (J.E(e, "mt") is { ValueKind: JsonValueKind.Array } mt) foreach (var q in mt.EnumerateArray())
                {
                    string st = J.S(q, "t"), g = J.S(q, "g"); int n = J.I(q, "n", 1); if (!gun.TryGetValue(g, out var G)) throw new Exception($"{p.Name}：没有炮 {g}"); var at = q.GetProperty("p").EnumerateArray().Select(a => (z: a[0].GetSingle(), x: a[1].GetSingle())).ToArray(); bool mir = q.TryGetProperty("m", out var mv) ? J.B(q, "m") : at[0].x > 0, edge = st is "row" or "cas"; if (edge) for (int i = 0; i < at.Length; i++) at[i].x = MathF.Max(.5f, Side(t, at[i].z) - .4f);
                    float dy = DeckY(e, fb, t.L, at[0].z) + J.F(q, "dy") + J.F(q, "b"), port = J.F(q, "q"), h = Math.Clamp(G.Cal * .0062f, .9f, 2.6f), y = q.TryGetProperty("y", out var yv) ? yv.GetSingle() : port > 0 ? port + .15f : st is "tur" or "hood" or "dome" or "cyl" or "gm" or "bar" or "mon" ? dy + h : st is "bow" ? dy + .35f : dy + 1.1f;
                    M.Add(new MountSpec { Style = st, Gun = g, Gun2 = J.S(q, "g2"), N = n, At = at, Dir = Rad(J.F(q, "d")), Arc = Rad(J.F(q, "a", 60)), Rest = Rad(J.F(q, "rs", J.F(q, "d"))), Y = y, R = J.F(q, "r", st is "tur" or "hood" or "bar" or "mon" or "cyl" or "dome" ? MathF.Max(1.6f, G.Cal * .0135f) : st is "gm" or "go" ? MathF.Max(1.2f, G.Cal * .018f) : 1), PortY = st is "row" or "cas" or "prt" ? MathF.Max(.3f, (port > 0 ? port : y) - .45f) : 0, Base = J.F(q, "b"), Mirror = mir, Both = J.B(q, "both"), Roles = G.Roles });
                }
            if (J.E(e, "lay") is { ValueKind: JsonValueKind.Array } lay) foreach (var q in lay.EnumerateArray()) if (q.ValueKind == JsonValueKind.Array && q.GetArrayLength() > 3 && q[0].ValueKind == JsonValueKind.String && q[0].GetString() == "aa")
                    { // 高射机关炮在网页版只是画面零件：['aa', 几联, 离甲板多高, [[z,x,各自的高]…], {one}]
                        int k = q[1].GetInt32(); if (!aaOf.TryGetValue((pre, k), out var ag)) throw new Exception($"{p.Name}：ship.json 的 aa 表没有 {pre} {k} 联"); bool one = q.GetArrayLength() > 4 && J.B(q[4], "one"); var G = gun[ag.gun]; float hb = q[2].ValueKind == JsonValueKind.Number ? q[2].GetSingle() : 0;
                        foreach (var a in q[3].EnumerateArray()) { float z = a[0].GetSingle(), x = a[1].GetSingle(), y = (a.GetArrayLength() > 2 && a[2].ValueKind == JsonValueKind.Number ? a[2].GetSingle() : hb) + (hb > 0 || a.GetArrayLength() > 2 ? fb : DeckY(e, fb, t.L, z)) + 1.2f; bool side = MathF.Abs(x) > .01f; M.Add(new MountSpec { Style = "aa", Gun = ag.gun, N = ag.n, At = [(z, x)], Dir = side ? C.PI / 2 * MathF.Sign(x) : z > 0 ? 0 : C.PI, Rest = side ? C.PI / 2 * MathF.Sign(x) : z > 0 ? 0 : C.PI, Arc = Rad(side ? 95 : 150), Y = y, R = ag.n >= 4 ? 2 : ag.n >= 2 ? 1.4f : .8f, Base = hb, Mirror = side && !one, Roles = G.Roles }); }
                    }
            t.Mounts = [.. M];
            if (J.E(e, "bat") is { ValueKind: JsonValueKind.Array } bat) t.Bats = [.. bat.EnumerateArray().Select(q => { float lb = q[1].GetSingle(); bool carr = q.GetArrayLength() > 3 && q[3].ValueKind == JsonValueKind.Number && q[3].GetInt32() == 1; string g = (carr ? "cr" : "sb") + Dot(lb); gi(g, p.Name); return new BatSpec { N = q[0].GetInt32(), Lb = lb, Deck = (byte)q[2].GetInt32(), Carr = carr, Gun = g }; })];

            // ---------- 装甲 ----------
            float zc = 0, zf = -1e9f, za = 1e9f; foreach (var m in M) if (m.Style is "tur" or "hood" or "bar" or "mon" or "cyl" or "dome") foreach (var (z, _) in m.At) { zf = MathF.Max(zf, z); za = MathF.Min(za, z); } if (zf > za) zc = (zf + za) / 2; zc = Math.Clamp(zc, -t.L * .12f, t.L * .12f); var A = new List<Plate>(); float bc = .5f, by0 = -1.5f, by1 = 1.5f; bool belt = false;
            foreach (string s in J.Ss(r, "ar"))
            {
                var m = Arm.Match(s); if (!m.Success) throw new Exception($"{p.Name}：装甲写法不对 {s}"); string who = m.Groups[1].Value, at = m.Groups[2].Value; var q = new Plate { Mm = Num(m.Groups[3].Value), Steel = SteelId(m.Groups[4].Value, p.Name), Back = m.Groups[6].Success ? Num(m.Groups[6].Value) : 0, Tilt = m.Groups[7].Success ? Rad(Num(m.Groups[7].Value)) : 0 }; float[] v = [.. m.Groups[5].Value.Split(':', StringSplitOptions.RemoveEmptyEntries).Select(Num)];
                if (who != "") { q.For = (short)(gi(who, p.Name) + 1); q.Place = M.Any(x => x.Gun == who && x.Style is "cas" or "row") ? ArmourAt.Shield : ArmourAt.Turret; A.Add(q); continue; }
                q.Place = at switch { "b" or "s" => ArmourAt.Side, "u" => ArmourAt.Upper, "d" => ArmourAt.Deck, "k" => ArmourAt.Bulk, "t" => ArmourAt.Turret, "r" => ArmourAt.TurretTop, "a" => ArmourAt.Barbette, "c" => ArmourAt.Conning, "h" => ArmourAt.Shield, _ => throw new Exception($"{p.Name}：装甲位置 {at}") };
                if (at == "s")
                { // 防护巡洋舰的穹甲：平的那块是 d，两边斜着插到水线下面碰船壳。船体没有斜的内层甲板，就当成贴着船壳往船里倒的一条侧甲（Tilt 是负的）。船有主装甲带的，斜坡在带子后面，这里表示不了
                    if (belt || A.Any(x => x.Place == ArmourAt.Side)) throw new Exception($"{p.Name}：有主装甲带就不能再写穹甲斜坡 {s}"); float c = v.Length > 0 ? v[0] : .95f; q.Z0 = -c / 2 * t.L; q.Z1 = c / 2 * t.L; q.Y0 = v.Length > 1 ? v[1] : -1.3f; q.Y1 = v.Length > 2 ? v[2] : .5f; if (q.Tilt == 0) q.Tilt = Rad(55); q.Tilt = -q.Tilt; A.Add(q); continue;
                }
                if (at is "b" or "u" or "d" or "k") { float c = v.Length > 0 ? v[0] : bc, half = MathF.Min(.5f, c / 2) * t.L; float z0 = MathF.Max(-t.L / 2, zc - half), z1 = MathF.Min(t.L / 2, zc + half); if (at is "b" or "u") { q.Y0 = v.Length > 1 ? v[1] : at == "b" ? -1.5f : by1; q.Y1 = v.Length > 2 ? v[2] : at == "b" ? 1.5f : by1 + 2.2f; q.Z0 = z0; q.Z1 = z1; if (at == "b" && !belt) { belt = true; bc = c; by0 = q.Y0; by1 = q.Y1; } A.Add(q); }
                    else if (at == "d") { q.Y0 = q.Y1 = v.Length > 1 ? v[1] : belt ? by1 : t.Dr > 3 ? .5f : fb * .5f; q.Z0 = z0; q.Z1 = z1; A.Add(q); }
                    else if (q.Mm < 90 && t.Disp > 14000 && era0 >= 13) { q.Y0 = -t.Dr + 1; q.Y1 = MathF.Min(by1, 1.5f); q.Z0 = z0; q.Z1 = z1; A.Add(q); }                       // 顺着船边的防雷隔壁
                    else { q.Y0 = by0; q.Y1 = by1; var b2 = q; q.Z0 = q.Z1 = z1; b2.Z0 = b2.Z1 = z0; A.Add(q); A.Add(b2); } }                                                       // 装甲带两头的横隔壁
                else A.Add(q);
            }
            if (J.E(r, "wood") is { ValueKind: JsonValueKind.Array } wd) A.Add(new Plate { Place = ArmourAt.Side, Steel = SteelId(wd[1].GetString(), p.Name), Mm = wd[0].GetSingle(), Z0 = -t.L / 2, Z1 = t.L / 2, Y0 = -MathF.Min(2, t.Dr * .5f), Y1 = fb });
            t.Armour = [.. A];

            // ---------- 导弹、反潜、飞机、鱼雷 ----------
            t.Ssm = [.. Tri(e, "ssm").Select(q => new Store { Key = q.k, Mounts = 1, Rounds = q.a, Salvo = q.b })]; t.Sam = [.. Tri(e, "sam").Select(q => new Store { Key = q.k, Mounts = q.a, Rounds = q.b, Salvo = 1, Channels = Math.Max(1, q.c) })];
            t.Ciw = [.. Tri(e, "ciw").Select(q => { string k = q.k switch { "phx" => "aa_20m", "a63" => "aa_30r", "a23" => "Xr30", _ => q.k }; return new Store { Key = k, Mounts = q.a, Rounds = gun[k].Rounds * q.a, Salvo = 1, Channels = 1 }; })];
            if (J.E(r, "as") is { ValueKind: JsonValueKind.Array } asw) t.Asw = [.. asw.EnumerateArray().Select(q => new Store { Key = q[0].GetString(), Mounts = q[1].GetInt32(), Rounds = q[2].GetInt32(), Salvo = q[3].GetInt32(), Channels = 1 })];
            var air = new List<AirGroup>(); if (J.E(e, "cv") is { ValueKind: JsonValueKind.Object } cv) foreach (var (k, ro) in new[] { ("f", 0), ("d", 1), ("t", 2) }) if (J.E(cv, k) is { ValueKind: JsonValueKind.Array } g) air.Add(new AirGroup { Plane = g[0].GetString(), N = g[1].GetInt32(), Role = (byte)ro }); if (J.E(e, "hel") is { ValueKind: JsonValueKind.Array } hel) air.Add(new AirGroup { Plane = hel[0].GetString(), N = hel[1].GetInt32(), Role = 3 }); t.Air = [.. air];
            if (J.E(r, "tp") is { ValueKind: JsonValueKind.Array } tp) { t.Torp = tp[0].GetString(); t.Tubes = tp[1].GetInt32(); t.Torps = tp[2].GetInt32(); t.TorpReload = tp[3].GetSingle(); } if (J.E(r, "dc") is { ValueKind: JsonValueKind.Array } dc) { t.Charge = dc[0].GetString(); t.Charges = dc[1].GetInt32(); } if (J.E(r, "mn") is { ValueKind: JsonValueKind.Array } mn) { t.Mine = mn[0].GetString(); t.Mines = mn[1].GetInt32(); }
            t.Sensors = J.Ss(r, "se"); foreach (string s in t.Sensors) { var q = Array.Find(Sensors, x => x.Key == s) ?? throw new Exception($"{p.Name}：没有传感器 {s}"); if (q.K is SenseK.Sonar or SenseK.Listen) t.SonarK = 1; if (q.K == SenseK.Esm && era0 >= 16 && t.Ecm == 0) t.Ecm = t.Small || sub ? .2f : 1; }
            list.Add(t);
        }
        Ships = [.. list];
        static IEnumerable<(string k, int a, int b, int c)> Tri(JsonElement e, string key) { if (J.E(e, key) is not { ValueKind: JsonValueKind.Array } a) yield break; foreach (var q in a.EnumerateArray()) { int n = q.GetArrayLength(); yield return (q[0].GetString(), n > 1 ? q[1].GetInt32() : 0, n > 2 ? q[2].GetInt32() : 0, n > 3 ? q[3].GetInt32() : 0); } }
    }

    // ---------- 国家 ----------
    // 网页版一国一条，这里一国一年代一条（马其顿在两个年代）。只装人的本事；设备在船上，年代的手段在 MakeKit
    void LoadNavies(JsonElement db)
    {
        var nat = db.GetProperty("NAT"); var ens = db.GetProperty("ENS"); var L = new List<Navy>();
        foreach (var era in db.GetProperty("POOL").EnumerateObject()) { int e = GameDb.Get.Era[era.Name].I; foreach (var q in era.Value.EnumerateObject())
            {
                var n = nat.GetProperty(q.Name); bool cw = e >= 16, sail = e is >= 8 and <= 11; string cry = J.S(n, "cry") ?? "roar"; var flag = ens.TryGetProperty(q.Name, out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : "-";
                L.Add(new Navy { Nat = q.Name, Era = era.Name, Name = J.S(n, "name"), Flag = flag, Cry = cry, Skill = J.F(n, "sk", .65f), Will = J.F(n, "will", 1.6f), Heart = J.F(n, "wl", 1), Reload = sail ? J.F(n, "re", 260) / 128 : J.F(n, "mre", 1), Tire = J.F(n, "ft", 1.6f), Rig = J.F(n, "rig", .2f), Burn = J.F(n, "fs", 1), Fist = J.F(n, "bd"), Board = J.F(n, "brd", .2f), Ram = J.F(n, "rm", .1f), RamSkill = J.F(n, "rs", .5f), Gap = J.F(n, "gap", 70), Shy = J.F(n, "shy"), Range = J.F(n, "rf", 1), Small = cw ? 1 : J.F(n, "ms", 1), MslOk = e >= 16 ? J.F(n, "ms", 1) : 1, Asw = e >= 14 ? J.F(n, "as", .5f) : 0, Sonar = e >= 14 ? J.F(n, "so", 1) : 0, Pilot = e >= 14 ? J.F(n, "pi", 1) : 0, Flak = e >= 14 ? J.F(n, "fx", 1) : 0, Repair = J.F(n, "rp", 1), Ecm = cw ? J.F(n, "el") : 0, TorpGo = e >= 13 ? 1 : 0, TorpOk = e >= 13 ? J.F(n, "tq", .9f) : 0, Homing = J.F(n, "hm"), Shell = J.F(n, "hx", 1), Stun = J.B(n, "stun"), Reloads = J.B(n, "rlt"), Quiet = J.F(n, "qt", 1) });
            } }
        Navies = [.. L];
    }

    // ---------- 海图 ----------
    void LoadMaps(JsonElement d)
    {
        // 海图早于公共索引构建，此时船型数组已经加载。
        var shipKeys = Ships.Select(t => t.Key).ToHashSet();
        var L = new List<SeaMapDef>(); string[] all = [.. GameDb.Get.SeaEras.Select(e => e.Key)];
        foreach (var p in d.EnumerateObject()) foreach (var e in p.Value.EnumerateArray())
            {
                var nat = e.TryGetProperty("nat", out var na) ? na.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : "").ToArray() : []; string[] Two(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : "")] : []; string No(int i) => e.TryGetProperty("no", out var v) && v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > i ? string.Join(",", J.Strs(v[i]).Where(shipKeys.Contains)) : ""; var w = J.Fs(e, "w") ?? [0, 8]; var s = J.Fs(e, "s") ?? [.5f, 50, 0]; string wx = J.S(e, "wx"); int i = J.I(e, "i");
                var m = new SeaMapDef { Key = $"{p.Name}_{i}", Name = J.S(e, "n"), Tip = J.S(e, "tip"), Bio = J.S(e, "bio") ?? "eu", Year = J.I(e, "y"), Eras = p.Name == "open" ? all : [p.Name], Nats = nat, Who = Two("who"), Names = Two("nm"), Pos = Two("pos"), Flags = Two("fg"), No0 = No(0), No1 = No(1), Axis = J.F(e, "ax", 90), WindFrom = w[0], WindKt = w[1], SwellH = s[0], SwellL = s[1], SwellFrom = s[2], Hour = J.F(e, "T", 12), Vis = J.F(e, "vis"), Base = J.F(e, "base", 60), Sep = J.F(e, "sp", 1), Ocean = J.B(e, "oc"), Lake = J.B(e, "lake"), Raw = e, Sky = wx switch { "sun" => Sky.Sun, "dull" => Sky.Dull, "mist" => Sky.Mist, "rain" => Sky.Rain, "snow" => Sky.Snow, _ => Sky.Clear } };
                if (e.TryGetProperty("land", out var land) && land.ValueKind == JsonValueKind.Array) m.Land = [.. land.EnumerateArray().Select(q => { bool isle = q.TryGetProperty("r", out _), shoal = q.TryGetProperty("top", out _); var P = new LandPatch { K = (byte)(shoal ? 2 : isle ? 1 : 0), B = J.F(q, "b"), D = J.F(q, "d"), X = J.F(q, "x"), Z = J.F(q, "z"), R = J.F(q, "r"), Q = J.F(q, "q", 1), A = J.F(q, "a"), N = J.F(q, "n", 260), L = J.F(q, "l", 900), BigL = J.F(q, "L"), BigA = J.F(q, "A"), H = J.F(q, "h", 60), W = J.F(q, "w", 900), Cliff = J.F(q, "cl"), Ridge = J.F(q, "rl", 1500), Slope = J.F(q, "s", 26), Top = J.F(q, "top") }; if (J.E(q, "g") is { ValueKind: JsonValueKind.Array } g) P.Bumps = [.. g.EnumerateArray().Select(b => (b[0].GetSingle(), b[1].GetSingle(), b[2].GetSingle()))]; return P; })];
                L.Add(m);
            }
        Maps = [.. L];
    }
}
