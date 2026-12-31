using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Io;

namespace Era.Sim.Sea;

// 把船的包和船型资料合成一份 HullDef。包里只有形状（模型是什么样就是什么样）；吨位、装甲、武器都从船型资料来，所以改资料不用重烘
public sealed partial class SeaHulls
{
    static float F(JsonElement e, string k, float d = 0) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;
    static Vector3 V3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    static bool Has(JsonElement e, string k, out JsonElement v) => e.TryGetProperty(k, out v) && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);

    public static HullDef Make(ShipType t, ShipPack k)
    {
        var h = k.J.GetProperty("hull"); const int NZ = HullDef.NZ, NY = HullDef.NY; float dr = F(h, "dr"), fb = F(h, "fb"); var d = new HullDef { T = t, Real = true, L = t.L, B = t.B, Dr = t.Dr, Fb = fb, Dep = t.Dr + fb, Plates = t.Armour, Twin = F(h, "twin") > 0 }; bool wood = t.Hull is Hull0.Wood or Hull0.Reed;
        // 半宽表和露天甲板
        var raw = MemoryMarshal.Cast<byte, ushort>(h.GetProperty("half").GetBytesFromBase64()); var S = new float[NZ * NY]; for (int i = 0; i < S.Length; i++) S[i] = raw[i] * .001f; if (MathF.Abs(dr - t.Dr) > .01f) { var q = new float[S.Length]; for (int i = 0; i < NZ; i++) for (int j = 0; j < NY; j++) { float y = -t.Dr + j / 16f * d.Dep, v = Math.Clamp((y < 0 ? y * dr / MathF.Max(.01f, t.Dr) : y) + dr, 0, dr + fb) / (dr + fb) * 16; int a = Math.Min(15, (int)v); q[i * NY + j] = S[i * NY + a] + (S[i * NY + a + 1] - S[i * NY + a]) * (v - a); } S = q; } d.Shape = S; { float w = 0; foreach (float q in S) w = MathF.Max(w, q); d.Twin |= w * 2 > 1.7f * t.B; if (d.Twin) d.B = MathF.Max(d.B, w * 2); } // 舫船的资料只记一条船的宽，两条并起来才是它在水里的宽
        d.TopY = [.. h.GetProperty("top").EnumerateArray().Select(e => e.GetInt32() * .01f)]; var bx = h.GetProperty("box"); d.Lo = V3(bx); d.Hi = new Vector3(bx[3].GetSingle(), bx[4].GetSingle(), bx[5].GetSingle());
        Displace(d, t.Disp > 0 ? t.Disp : t.L * t.B * t.Dr * .5f * SeaC.Water);
        float km = d.At(d.Kb, d.Dr) + d.At(d.Bm, d.Dr), gm = t.Sub ? .06f : t.Prop is Prop.Oar or Prop.OarSail ? .15f : t.Prop == Prop.Sail || wood ? .10f : t.Carrier ? .068f : t.L < 45 ? .12f : .078f; d.Kg = Math.Clamp(km - MathF.Max(.3f, gm * t.B), .35f * d.Dep, MathF.Max(.36f * d.Dep, MathF.Min(km - .25f, .92f * d.Dep))); // 宽而浅的船（快艇、长船、木筏）稳心本来就高，重心不能为了凑比例跑到甲板上面去：那几种就是稳，晃得又快又急。稳心高按同类真船和船宽的比例给：战列舰 .075–.08（大和 2.9 米、衣阿华 2.6 米），驱逐舰 .085，风帆战列舰约 .10，桨船更大。资料里没有逐船的数
        d.Mild = !wood && t.SkinSteel >= 0 ? t.SkinSteel : Steel(t.Hull == Hull0.Iron ? ["wrought", "mild", "homog"] : ["mild", "hts", "homog", "wrought"]);
        // 船壳厚：资料里有就照资料（木船看舷侧木板那一条，钢船看 Skin，潜艇那个数是耐压壳）；没有的只剩木壳快艇，双层木板五六厘米
        float oak = 0; foreach (ref readonly var q in d.Plates.AsSpan()) if (q.Place == ArmourAt.Side && q.Steel >= 0 && SeaDb.Get.Steels[q.Steel].Wood) oak = MathF.Max(oak, q.Mm); d.Skin = wood ? oak > 0 ? oak * .001f : .006f * t.B + .015f : t.Hull == Hull0.Composite ? .06f : t.Skin > 0 ? t.Skin * .001f : Math.Clamp(.006f + t.L * .00005f, .006f, .02f);
        float side = 0; for (int i = 0; i < NZ; i++) { int j = 0; while (j < NY && d.Half[i * NY + j] < .02f * t.B) j++; side += MathF.Max(0, d.Dr - j / 16f * d.Dep) * (i == 0 || i == NZ - 1 ? .5f : 1) * t.L / (NZ - 1); d.Deck += 2 * S[i * NY + NY - 1] * (i == 0 || i == NZ - 1 ? .5f : 1) * t.L / (NZ - 1); } d.Lat = side;
        if (Has(h, "wind", out var wd)) { d.Wind = wd[0].GetSingle(); d.Front = wd[1].GetSingle(); } else { d.Wind = t.L * fb + t.L * 4; d.Front = t.B * (fb + 4); }

        Rooms(d, t, h); var ms = h.GetProperty("ms").EnumerateArray().ToArray(); Masts(d, t, h, ms); Pieces(d, t, h); d.Tree = HullTree.Make(k.Mesh("M")[1], d.Pieces); d.Small = new Lazy<HullTree>(() => HullTree.Make(ShipPack.Open(t).Mesh("M")[1], d.Pieces, true)); var tags = Tags(h); Things(d, t, h, tags); Arm(d, t, tags); Group(d, h);
        d.Top = d.Hi.Y; foreach (var m in d.Masts) d.Top = MathF.Max(d.Top, m.P.Y + m.H); foreach (var s in d.Sails) d.Top = MathF.Max(d.Top, s.Y1); d.Rad = 0; foreach (var p in (ReadOnlySpan<Vector3>)[d.Lo, d.Hi]) d.Rad = MathF.Max(d.Rad, MathF.Sqrt(p.Z * p.Z + p.X * p.X)); d.Rad = MathF.Sqrt(d.Rad * d.Rad + d.Top * d.Top * .25f + d.Dr * d.Dr * .25f); d.RadZ = (d.Lo.Z + d.Hi.Z) * .5f; if (MathF.Abs(d.RadZ) < 1) d.RadZ = 0;
        Eyes(d, t, h); Deck(d, t, h); return d;
    }
    static short Steel(string[] keys) { var q = SeaDb.Get.Steel; foreach (string k in keys) if (q.TryGetValue(k, out var s)) return (short)s.Id; return -1; }

    // 水下部分按真实排水量收放：水线那一圈不动，越靠近龙骨收得越多（或者放得越饱），满载吃水正好等于船型吃水。模型是照外形拼的，肥瘦不准，吨位以资料为准
    static void Displace(HullDef d, float disp)
    {
        const int NZ = HullDef.NZ, NY = HullDef.NY; var S = d.Shape; float want = disp / SeaC.Water; var cap = new float[NZ]; for (int i = 0; i < NZ; i++) for (int j = 0; j < NY; j++) if (-d.Dr + j / 16f * d.Dep <= .5f * d.Dep / 16) cap[i] = MathF.Max(cap[i], S[i * NY + j]);
        float fill = 0; float Try(float p, float k) { for (int j = 0; j < NY; j++) { float y = -d.Dr + j / 16f * d.Dep, u = MathF.Max(.02f, MathF.Min(1, (y + d.Dr) / d.Dr)), q = MathF.Pow(u, p), g = y <= 0 ? k : k + (1 - k) * MathF.Min(1, y / MathF.Max(.1f, d.Fb)); for (int i = 0; i < NZ; i++) { float s = S[i * NY + j]; d.Half[i * NY + j] = (y <= 0 ? p < 0 ? MathF.Max(s, MathF.Max(MathF.Min(s * q, cap[i]), s + (cap[i] - s) * fill)) : s * q : s) * g; } } d.Hydro(); return d.At(d.Vol, d.Dr); }
        float v0 = Try(0, 1); if (v0 <= 0) { Array.Fill(d.Half, d.B * .35f); d.Hydro(); v0 = d.At(d.Vol, d.Dr); } float lo = v0 > want ? 0 : -3, hi = v0 > want ? 3 : 0, p = 0; for (int i = 0; i < 26; i++) { p = (lo + hi) / 2; if (Try(p, 1) > want) lo = p; else hi = p; }
        float v = Try(p, 1); if (v < want * .996f && p < 0) { float a = 0, b = 1; for (int i = 0; i < 20; i++) { fill = (a + b) / 2; if (Try(p, 1) < want) a = fill; else b = fill; } fill = b; v = Try(p, 1); } /* 木筏、草船：圆木之间、船底的弧度先填满，还不够才往宽里放 */ if (MathF.Abs(v / want - 1) > .004f) { float k = 1; for (int i = 0; i < 12; i++) { k *= want / MathF.Max(1e-3f, v); v = Try(p, k); } } d.Mass = disp;
    }

    // ---- 分舱 ----
    // 有水密隔壁的船：按约 13 米一道分段，水线附近的装甲甲板（没有就按干舷三成五）再分上下两层，有装甲带的大船两边各隔出一溜防雷舱。没有水密隔壁的船只分成几段货舱，水可以通着流
    static void Rooms(HullDef d, ShipType t, JsonElement h)
    {
        float L = t.L; var cs = new List<CompDef>(); bool tight = t.Bulk; var cut = new List<float> { -L / 2 };
        if (!tight) { if (L < 14) cut.Add(L / 2); else if (L < 40) cut.AddRange([-.38f * L, .30f * L, L / 2]); else cut.AddRange([-.42f * L, -.20f * L, .06f * L, .30f * L, L / 2]); }
        else { int n = Math.Clamp((int)MathF.Round(L / 13), 4, 24); cut.Add(-.43f * L); float a = -.43f * L, w = (.46f * L - a) / (n - 1); for (int i = 1; i < n; i++) cut.Add(a + w * i); cut.Add(L / 2); }
        d.Cut = [.. cut]; int nc = cut.Count - 1; var kind = new CompK[nc]; bool gun = t.Bats.Length > 0 || t.Mounts.Length > 0 || t.Sam.Length > 0 || t.Ssm.Length > 0 || t.Tubes > 0; var db = SeaDb.Get;
        // 弹药舱在主炮塔下面，锅炉在烟囱下面，主机在锅炉后面
        float big = 0; foreach (var m in t.Mounts) if (db.Gun.TryGetValue(m.Gun ?? "", out var g)) big = MathF.Max(big, g.Cal); int At(float z) { for (int i = 0; i < nc; i++) if (z < cut[i + 1]) return i; return nc - 1; } kind[0] = CompK.Steering;
        if (!tight) { for (int i = 1; i < nc; i++) kind[i] = t.Prop is Prop.Oar or Prop.OarSail ? CompK.Crew : CompK.Hold; if (gun && nc > 2) { kind[nc - 2] = CompK.Magazine; if (t.Bats.Length > 0 && L >= 40) kind[1] = CompK.Magazine; } if (t.Prop >= Prop.Steam && nc > 1) kind[nc > 3 ? 2 : 1] = CompK.Engine; }
        else
        {
            for (int i = 1; i < nc; i++) kind[i] = CompK.Hold; kind[nc - 1] = CompK.Void; if (t.Sub) { kind[nc - 2] = CompK.Magazine; for (int i = 1; i < nc - 2; i++) { float z = (cut[i] + cut[i + 1]) / 2 / L; kind[i] = z < -.16f ? CompK.Engine : z < -.02f ? t.Nuke ? CompK.Boiler : CompK.Engine : CompK.Crew; } }
            else
            {
                foreach (var m in t.Mounts) if (db.Gun.TryGetValue(m.Gun ?? "", out var g) && g.Cal >= MathF.Max(76, big * .7f)) foreach (var (z, _) in m.At) { int i = Math.Clamp(At(z), 1, nc - 2); kind[i] = CompK.Magazine; } if (big == 0 && gun) { kind[Math.Clamp(At(.30f * L), 1, nc - 1)] = CompK.Magazine; }
                float eng = -.20f, mid = -.04f, end = t.Prop == Prop.Diesel ? -.04f : .16f; for (int i = 1; i < nc - 1; i++) { float z = (cut[i] + cut[i + 1]) / 2 / L; if (kind[i] == CompK.Magazine && MathF.Abs(z) > .06f) continue; if (z > eng && z < mid) kind[i] = CompK.Engine; else if (z >= mid && z < end) kind[i] = t.Prop == Prop.Diesel ? CompK.Engine : CompK.Boiler; } if (Array.IndexOf(kind, CompK.Engine) < 0) kind[Math.Clamp(At(-.1f * L), 1, nc - 1)] = CompK.Engine; if (gun && Array.IndexOf(kind, CompK.Magazine) < 0) kind[Math.Clamp(At(.3f * L), 1, nc - 1)] = CompK.Magazine;
            }
        }
        // 上下两层、两边的防雷舱
        float dk = 1e9f, belt = 0; foreach (ref readonly var p in d.Plates.AsSpan()) { if (p.Place == ArmourAt.Deck && p.Y0 > -1.5f && p.Y0 < d.Fb - 1.2f) dk = MathF.Min(dk, MathF.Max(.2f, p.Y0)); if (p.Place == ArmourAt.Side) belt = MathF.Max(belt, p.Mm); } if (dk > 1e8f) dk = .35f * d.Fb; bool two = tight && !t.Sub && L >= 90 && d.Fb > 3; d.Split = two ? dk : 1e9f; bool wing = two && L >= 150 && (belt >= 200 || t.Carrier && L > 190); d.Wing = new float[nc]; d.Room = new short[nc * 4]; Array.Fill(d.Room, (short)-1);
        void Add(int i, int at, CompK k, float y0, float y1, float x0, float x1, float perm) { d.Room[i * 4 + at] = (short)cs.Count; cs.Add(new CompDef { K = k, Z0 = cut[i], Z1 = cut[i + 1], Y0 = y0, Y1 = y1, X0 = x0, X1 = x1, Perm = perm, Up = -1, Fore = -1, Aft = -1, Side = -1, Tight = tight }); }
        float Perm(CompK k) => k switch { CompK.Engine or CompK.Boiler => .85f, CompK.Magazine => .6f, CompK.Crew or CompK.Steering => .92f, CompK.Void or CompK.Tank or CompK.Hangar => .95f, _ => wood(t) ? .65f : .7f }; static bool wood(ShipType t) => t.Hull is Hull0.Wood or Hull0.Reed;
        for (int i = 0; i < nc; i++) { float half = 0; for (float u = .1f; u < 1; u += .2f) for (int y = 0; y < (t.Sub ? 6 : 1); y++) half = MathF.Max(half, d.HalfAt(cut[i] + (cut[i + 1] - cut[i]) * u, MathF.Min(0, d.Fb) - y * .15f * d.Dr)); /* 潜艇最宽的地方在水下 */ float zm = MathF.Abs(cut[i] + cut[i + 1]) / 2 / L; bool w = wing && zm < .34f; d.Wing[i] = w ? half * .74f : 1e9f; float hx = w ? half * .74f : half * 1.05f; Add(i, 0, kind[i], -d.Dr, two ? dk : d.Fb, -hx, hx, Perm(kind[i])); if (two) Add(i, 1, CompK.Crew, dk, d.Fb, -half * 1.05f, half * 1.05f, .92f); if (w) { Add(i, 2, CompK.Tank, -d.Dr, dk, half * .74f, half * 1.05f, .9f); Add(i, 3, CompK.Tank, -d.Dr, dk, -half * 1.05f, -half * .74f, .9f); } }
        d.Comps = [.. cs]; for (int i = 0; i < nc; i++) for (int a = 0; a < 4; a++) { short q = d.Room[i * 4 + a]; if (q < 0) continue; ref var c = ref d.Comps[q]; short To(int j) => j < 0 || j >= nc ? (short)-1 : d.Room[j * 4 + a] >= 0 ? d.Room[j * 4 + a] : a > 1 ? (short)-1 : d.Room[j * 4]; c.Aft = To(i - 1); c.Fore = To(i + 1); if (a != 1 && two) c.Up = d.Room[i * 4 + 1]; if (a > 1) c.Side = d.Room[i * 4]; c.Vol = Volume(d, c); }
        // 航空母舰主甲板以上到飞行甲板是机库。两边敞着，水积不到门槛以上，容积按一米半深算
        if (Has(h, "fly", out var fly)) { float y = F(fly, "y"), a = F(fly, "z0"), z = F(fly, "z1"); if (y > d.Fb + 3) { float z0 = a + (z - a) * .12f, z1 = a + (z - a) * .80f; if (Has(fly, "hg", out var g) && g.ValueKind == JsonValueKind.Array && g.GetArrayLength() > 1) { z0 = MathF.Min(g[0].GetSingle(), g[1].GetSingle()); z1 = MathF.Max(g[0].GetSingle(), g[1].GetSingle()); } float w = d.B * .4f; d.Hang = (short)d.Comps.Length; d.Comps = [.. d.Comps, new CompDef { K = CompK.Hangar, Z0 = MathF.Max(z0, -L / 2), Z1 = MathF.Min(z1, L / 2), Y0 = d.Fb, Y1 = y, X0 = -w, X1 = w, Perm = .95f, Vol = 2 * w * (z1 - z0) * 1.5f, Up = -1, Fore = -1, Aft = -1, Side = -1 }]; for (int i = 0; i < d.Hang; i++) { ref var c = ref d.Comps[i]; if (c.Up < 0 && c.Side < 0 && c.Y1 > d.Fb - .1f && c.Z1 > z0 && c.Z0 < z1) c.Up = d.Hang; } } }
        d.Rudder = d.Room[0]; d.Engine = (short)Array.FindIndex(d.Comps, c => c.K == CompK.Engine);
    }
    static float Volume(HullDef d, in CompDef c) { float v = 0; const int N = 8; for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { float h = d.HalfAt(c.Z0 + (c.Z1 - c.Z0) * (i + .5f) / N, c.Y0 + (c.Y1 - c.Y0) * (j + .5f) / N), a = MathF.Max(c.X0, -h), b = MathF.Min(c.X1, h); v += MathF.Max(0, b - a); } return v * (c.Z1 - c.Z0) * (c.Y1 - c.Y0) / (N * N); }

    // ---- 桅、帆 ----
    static void Masts(HullDef d, ShipType t, JsonElement h, JsonElement[] ms)
    {
        d.Masts = new MastDef[ms.Length]; float all = 0; var sl = new List<SailDef>(); for (int i = 0; i < ms.Length; i++)
        {
            var e = ms[i]; float z = F(e, "z"), y = MathF.Max(F(e, "dk"), F(e, "y0")), top = F(e, "H"), area = F(e, "area"); if (y <= 0) y = MathF.Min(d.DeckY(z), top - 1); all += area; float cy = F(e, "cy", y + (top - y) * .45f); d.Masts[i] = new MastDef { P = new Vector3(F(e, "x"), y, z), H = MathF.Max(1, top - y), Dia = MathF.Max(.06f, 2 * F(e, "r", .1f)), Sail = area, SailY = cy, Lateen = F(e, "la") > 0 };
            if (Has(e, "sl", out var q)) foreach (var s in q.EnumerateArray()) sl.Add(new SailDef { Mast = (short)i, Fore = s[0].GetSingle() > 0, Y0 = s[1].GetSingle(), Y1 = s[2].GetSingle(), A0 = s[3].GetSingle(), A1 = s[4].GetSingle(), B0 = s[5].GetSingle(), B1 = s[6].GetSingle(), Seg = (byte)s[7].GetInt32(), Kind = (byte)s[8].GetInt32(), Area = s[9].GetSingle() });
        }
        if (all > 0) for (int i = 0; i < d.Masts.Length; i++) d.Masts[i].Share = d.Masts[i].Sail / all; d.Sails = [.. sl]; d.Corvus = F(h, "corvus") > 0 ? (short)ms.Length : (short)-1;
    }

    // ---- 上层建筑和零件 ----
    static void Pieces(HullDef d, ShipType t, JsonElement h)
    {
        bool wood = t.Hull is Hull0.Wood or Hull0.Reed; float thin = t.L < 60 ? .6f : 1; Plate con = default; foreach (ref readonly var p in d.Plates.AsSpan()) if (p.Place == ArmourAt.Conning) con = p;
        d.Parts = [.. h.GetProperty("part").EnumerateArray().Select(e =>
        {
            var p = new PartDef { K = (byte)e.GetProperty("k").GetInt32(), C = V3(e.GetProperty("c")), Half = V3(e.GetProperty("h")), Fire = F(e, "fire") > 0, Eye = F(e, "eye") > 0, Radar = F(e, "radar") > 0, On = (short)F(e, "on", -1), Steel = wood ? (short)-1 : d.Mild }; p.Half = Vector3.Max(p.Half, new Vector3(.05f)); p.Comp = RoomAt(d, new Vector3(p.C.X, d.Fb - .3f, p.C.Z));
            // 上层建筑的钢板：一般舱壁 6–10 毫米，指挥仪和测距仪有防破片板；木船按板厚
            p.Mm = wood ? 70 : thin * (p.K switch { 1 => 9, 2 => 30, 3 => 5, 4 => 8, 5 => 12, 6 => 3, 7 => 12, 12 => 15, _ => 8 }); if (p.K == 2 && con.Mm > 0) { p.Mm = con.Mm; p.Steel = con.Steel; } return p;
        })];
        var q = h.GetProperty("pc"); int n = q.GetProperty("n").GetInt32(); d.Pieces = new PieceDef[n + 1]; d.Pieces[0] = new PieceDef { Def = -1, Mount = -1, Mast = -1, Adj = [], F = 1 }; float[] Nums(string k) { var a = q.GetProperty(k); var o = new float[a.GetArrayLength()]; int i = 0; foreach (var e in a.EnumerateArray()) o[i++] = e.GetSingle(); return o; }
        var c = Nums("c"); var hf = Nums("h"); var m = Nums("m"); var df = Nums("def"); var mt = Nums("mt"); var on = Nums("on"); var fl = Nums("fl"); var adj = new List<short>[n + 1]; int at = 1; foreach (var e in q.GetProperty("adj").EnumerateArray()) { foreach (var o in e.EnumerateArray()) { int b = o.GetInt32(); (adj[at] ??= []).Add((short)b); (adj[b] ??= []).Add((short)at); } at++; }
        for (int i = 1; i <= n; i++) { int k = i - 1; d.Pieces[i] = new PieceDef { C = new Vector3(c[k * 3], c[k * 3 + 1], c[k * 3 + 2]) * .01f, Half = new Vector3(hf[k * 3], hf[k * 3 + 1], hf[k * 3 + 2]) * .01f, Mass = m[k], Def = (short)df[k], Mount = (short)mt[k], Mast = (short)on[k], F = (byte)fl[k], Adj = adj[i] == null ? [] : [.. adj[i]] }; }
    }

    // ---- 会动的东西 ----
    sealed class Tag { public string K, Rk; public int W, N, Ri, I, E, Pc, Nc, Up; public Vector3 P; public float Yaw, El, Len, Fwd, Gap, R; public bool Car, Used; }
    static List<Tag> Tags(JsonElement h)
    {
        var o = new List<Tag>(); foreach (var e in h.GetProperty("tag").EnumerateArray()) { var t = new Tag { K = e.GetProperty("k").GetString(), W = e.GetProperty("w").GetInt32(), P = V3(e.GetProperty("p")), Yaw = F(e, "yaw"), El = F(e, "el"), N = (int)F(e, "n", 1), Len = F(e, "len", F(e, "ln")), Fwd = F(e, "fwd"), Gap = F(e, "gap"), Ri = (int)F(e, "ri"), I = (int)F(e, "i"), E = (int)F(e, "e"), Pc = (int)F(e, "pc"), Up = (int)F(e, "up", -1), Nc = (int)F(e, "nc"), R = F(e, "r", F(e, "R")), Car = F(e, "car") > 0, Rk = Has(e, "rk", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : "" }; o.Add(t); } return o;
    }
    static void Things(HullDef d, ShipType t, JsonElement h, List<Tag> tags)
    {
        T[] Fill<T>(string ks, Func<Tag, JsonElement, T> f) { var L = new SortedDictionary<int, T>(); int i = 0; foreach (var e in h.GetProperty("tag").EnumerateArray()) { var q = tags[i++]; if (ks.Contains(q.K) && q.W >= 0) L[q.W] = f(q, e); } return [.. L.Values]; }
        d.Radars = Fill("dr", (q, e) => new RadarDef { P = q.P, K = (byte)(q.K == "d" ? 0 : 1), Mast = (short)F(e, "on", -1), Piece = (short)q.Pc, Part = q.Pc > 0 && q.Pc < d.Pieces.Length ? d.Pieces[q.Pc].Def : (short)-1, W = F(e, "wd", q.R * 2) }); d.Screws = Fill("s", (q, e) => new ScrewDef { P = q.P, R = q.R, Dir = (sbyte)F(e, "dir", 1) }); d.Rudders = Fill("h", (q, _) => q.P);
        d.OarP = Fill("o", (q, e) => new OarDef { P = q.P, Len = F(e, "ln", 4), Dip = F(e, "dp", .4f), Phase = F(e, "ph"), Side = (sbyte)q.E }); d.OarAt = [.. Enumerable.Range(0, d.OarP.Length).OrderBy(i => d.OarP[i].Side < 0 ? 1 : 0).ThenBy(i => d.OarP[i].P.Z)];
    }

    // ---- 武器 ----
    static readonly Dictionary<string, string[]> Look = new() // 导弹、近防、反潜武器的键 → 模型上发射架的样子（ship.mjs 里的 rk）
    {
        ["ram"] = ["ssp"], ["sm6"] = ["vl"], ["nsm"] = ["hpn"], ["camm"] = ["vl"],
        ["yj18"] = ["vl"], ["hq10"] = ["ssp"], ["oniks"] = ["vl"], ["redut"] = ["vl"],
        ["uran"] = ["hpn"], ["kalibr"] = ["vl"], ["noor"] = ["hpn", "yj8"], ["mehrab"] = ["mk13", "ssp"],
        ["sm2b"] = ["vl"], ["essm"] = ["vl", "ssp"], ["ast30"] = ["vl"], ["vlw"] = ["vl"],
        ["yj83"] = ["yj8", "hpn"], ["yj62"] = ["yj8", "hpn"], ["hq9"] = ["vl"], ["hq16"] = ["vl"], ["hq7"] = ["ssp"],
        ["ter"] = ["mk10"], ["tal"] = ["mk7", "mk12"], ["tar"] = ["mk11"], ["sm1"] = ["mk13"], ["sm2"] = ["mk26"], ["m1"] = ["zif"], ["m11"] = ["b187"], ["osa"] = ["osa"], ["ssp"] = ["ssp"], ["cat"] = ["cat4"], ["slug"] = ["slug"], ["dart"] = ["dart"], ["wolf"] = ["wolf"], ["s300"] = ["vl"], ["kin"] = ["vl"], ["ura"] = ["n7"], ["hq61"] = ["hq6"],
        ["kss"] = ["kss"], ["styx"] = ["shd", "styxm", "stx"], ["styxm"] = ["stx", "styxm", "shd"], ["sy1"] = ["shd", "hy2"], ["hy1"] = ["hy3", "hy2"], ["hpn"] = ["hpn"], ["tasm"] = ["tom"], ["exo"] = ["exo2"], ["p500"] = ["p500", "p5t"], ["p35"] = ["p35q", "p35d"], ["p700"] = ["p700"], ["p120"] = ["n9"], ["mos"] = ["msq", "mos2"], ["metel"] = ["met", "met4"], ["phx"] = ["phx"], ["a63"] = ["a63"]
    };
    static readonly HashSet<string> Sams = ["mk10", "mk7", "mk11", "mk12", "mk13", "mk26", "zif", "b187", "osa", "ssp", "cat4", "slug", "dart", "wolf", "vl", "n7", "hq6"], Asws = ["asroc", "asroc_mx", "r60", "r25", "r12", "r10", "fq", "hh", "lim", "gsq", "suw"];

    static void Arm(HullDef d, ShipType t, List<Tag> tags)
    {
        var L = new List<MountDef>(); var db = SeaDb.Get; Plate tur = default, top = default, sh = default, bar = default; foreach (ref readonly var p in d.Plates.AsSpan()) { if (p.Place == ArmourAt.Turret && p.Mm > tur.Mm) tur = p; if (p.Place == ArmourAt.TurretTop && p.Mm > top.Mm) top = p; if (p.Place == ArmourAt.Shield && p.Mm > sh.Mm) sh = p; if (p.Place == ArmourAt.Barbette && p.Mm > bar.Mm) bar = p; } float main = 0; foreach (var m in t.Mounts) if (db.Gun.TryGetValue(m.Gun ?? "", out var g)) main = MathF.Max(main, g.Cal);
        short Mag(float z) { int b = -1; float bd = 1e9f; for (int i = 0; i < d.Comps.Length; i++) if (d.Comps[i].K == CompK.Magazine) { float q = MathF.Abs((d.Comps[i].Z0 + d.Comps[i].Z1) / 2 - z); if (q < bd) { bd = q; b = i; } } return (short)Math.Max(0, b); }
        // 座在哪个舱上：炮座正下方，船壳里面
        short Base(Vector3 p) { float z = Math.Clamp(p.Z, -.499f * d.L, .499f * d.L); short c = RoomAt(d, new Vector3(0, MathF.Min(d.Fb - .2f, MathF.Max(p.Y, -d.Dr + .2f)), z)); return c >= 0 ? c : (short)0; }
        void Put(MountDef m, Tag q, float home = float.NaN) { m.Home = float.IsNaN(home) ? m.Dir : home; if (q != null) { q.Used = true; m.P = q.P; m.Len = MathF.Max(.3f, q.Len); m.Fwd = q.Fwd; m.Gap = m.Barrels > 1 ? q.Gap : 0; m.Rest = q.El; m.Group = (short)q.W; m.Piece = (short)q.Pc; m.On = (short)q.Up; } else { m.Group = -1; m.On = -1; } m.Comp = Base(m.P); m.Mag = Mag(m.P.Z); L.Add(m); }

        // 舷炮：两舷各自从下层往上、从船尾往前，按资料上每层几门依次领走模型上的炮。模型上多出来的不会打；不够的没有网格，位置插在同一层里
        foreach (int e in (ReadOnlySpan<int>)[1, -1])
        {
            var have = tags.Where(q => q.K == "b" && q.E == e).OrderBy(q => q.Ri).ThenBy(q => q.P.Z).ToList(); int at = 0; if (t.Bats.Length == 0) break; foreach (var b in t.Bats.OrderBy(b => b.Deck).ThenBy(b => b.Carr ? 1 : 0))
            {
                if (!db.Gun.TryGetValue(b.Gun ?? "", out var g)) continue; for (int k = 0; k < b.N; k++) { var q = at < have.Count ? have[at++] : null; float z = q?.P.Z ?? ((k + .5f) / b.N - .5f) * t.L * .7f, y = q?.P.Y ?? 1.8f + b.Deck * 2.1f; Put(new MountDef { K = MountK.Port, Roles = g.Roles, Side = (sbyte)e, Gun = (short)g.Id, Def = -1, Barrels = 1, Deck = b.Deck, P = new Vector3(e * d.ShapeAt(z, y) * .94f, y, z), Len = g.Len * .5f, Dir = q?.Yaw ?? e * C.PI / 2, Arc = .6f, ElMin = g.ElMin, ElMax = g.ElMax, PortY = y - .35f, Steel = -1 }, q); }
            }
        }
        // 炮座：资料上写的位置去找模型上最近的那一座
        foreach (var m in t.Mounts)
        {
            if (!db.Gun.TryGetValue(m.Gun ?? "", out var g)) continue; var k = m.Style switch { "cas" => MountK.Casemate, "piv" => MountK.Pivot, "tur" or "bar" or "mon" or "cyl" or "hood" or "dome" or "gm" => MountK.Turret, "bal" or "tre" or "bed" or "sip" or "hbw" => MountK.Ballista, "row" or "prt" => MountK.Port, _ => g.Auto ? MountK.AaGun : MountK.Open };
            foreach (var (z, x) in m.At) for (int e = 1; e >= (m.Mirror && x > 0 ? -1 : 1); e -= 2)
                {
                    float dir = M0.Wrap(e * m.Dir), px = e * x; Tag best = null; float bd = g.Auto ? 9 : 4.5f; foreach (var q in tags) { if (q.Used || q.K is not ("g" or "a" or "b" or "c")) continue; if ((q.K == "a") != g.Auto && q.K is "a" or "b" && k != MountK.Port) continue; float dx = q.P.X - px, dz = q.P.Z - z, c = MathF.Sqrt(dx * dx + dz * dz) + (q.N == m.N ? 0 : 1.5f) + (q.K == "g" ? 0 : .5f); if (c < bd) { bd = c; best = q; } }
                    // 平时朝哪：资料写了就照资料（收在射界里），没写就是射界正中。两舷都能打的中线炮（无畏舰中部的炮塔、炮艇上的旋座炮）左右各有一个射界，中间隔着上层建筑：正中定在平时收着的那一头，朝前或者朝后，两舷各转到 Arc，头 Blind 那么多被挡住
                    float home = M0.Wrap(dir + Math.Clamp(M0.Wrap(e * m.Rest - dir), -m.Arc, m.Arc)), arc = m.Arc, blind = 0; if (m.Both) { float a0 = MathF.Max(0, MathF.Abs(M0.Wrap(m.Dir)) - m.Arc), a1 = MathF.Min(C.PI, MathF.Abs(M0.Wrap(m.Dir)) + m.Arc); bool aft = MathF.Abs(M0.Wrap(m.Rest - m.Dir)) > .01f ? MathF.Abs(M0.Wrap(m.Rest)) > C.PI / 2 : z < -.05f * t.L; dir = home = aft ? C.PI : 0; arc = aft ? C.PI - a0 : a1; blind = aft ? C.PI - a1 : a0; }
                    bool boss = g.Cal >= main * .75f && k is MountK.Turret; var ar = boss ? tur : sh; float own = k == MountK.Turret ? g.Cal >= 100 ? 25 : 10 : k == MountK.Open && g.Cal >= 76 ? 6 : 0; Put(new MountDef { K = k, Roles = g.Roles, Side = (sbyte)(MathF.Abs(px) < .8f ? 0 : MathF.Sign(px)), Gun = (short)g.Id, Def = -1, Barrels = (byte)Math.Max(1, m.N), P = new Vector3(px, m.Y, z), Len = g.Len, Gap = m.N > 1 ? g.Cal * .007f : 0, Dir = dir, Arc = arc, Blind = blind, ElMin = g.ElMin, ElMax = g.ElMax, PortY = m.PortY > 0 ? m.PortY : m.Y - 1, Plate = ar.Mm > 0 ? ar.Mm : own, Steel = ar.Mm > 0 ? ar.Steel : d.Mild, Ring = boss ? bar.Mm : 0, Top = boss && top.Mm > 0 ? top.Mm : (ar.Mm > 0 ? ar.Mm * .4f : own) }, best, home);
                    // 同塔两种火炮各算炮手、备弹和装填。炮塔网格、座圈、受弹碰撞仍只属于第一管。
                    if (m.Gun2 != null && db.Gun.TryGetValue(m.Gun2, out var other))
                    {
                        var first = L[^1];
                        first.Mate = 1;
                        first.Gap = best is { Gap: > 0 } ? best.Gap : .0029f * (g.Cal + other.Cal);
                        L[^1] = first;
                        var second = first;
                        second.Mate = -1;
                        second.Gun = (short)other.Id; second.Barrels = 1; second.Roles = other.Roles;
                        second.ElMin = other.ElMin; second.ElMax = other.ElMax;
                        second.Group = -1; second.Piece = 0; second.Ring = 0;
                        L.Add(second);
                    }
                }
        }
        // 小口径高射炮：资料里没单列、模型上有的，按管数挑一种自动炮
        if (t.Aa > 0) foreach (var q in tags) if (q.K == "a" && !q.Used) { float cal = q.N switch { 1 => 20, 3 => 25, _ => 40 }; SeaGun g = null; foreach (var c in db.Guns) if (c.Auto && (c.Roles & Role.Air) != 0 && (g == null || MathF.Abs(c.Cal - cal) < MathF.Abs(g.Cal - cal))) g = c; if (g == null) break; Put(new MountDef { K = MountK.AaGun, Roles = g.Roles, Side = (sbyte)(MathF.Abs(q.P.X) < .8f ? 0 : MathF.Sign(q.P.X)), Gun = (short)g.Id, Def = -1, Barrels = (byte)q.N, Dir = q.Yaw, Arc = MathF.Abs(q.P.X) < .8f ? 2.4f : 1.75f, ElMin = g.ElMin, ElMax = g.ElMax, PortY = q.P.Y - 1, Steel = d.Mild, Plate = 6 }, q); }

        // 鱼雷管
        if (t.Torp != null && t.Tubes > 0 && db.Torp.TryGetValue(t.Torp, out var tp))
        {
            var have = tags.Where(q => !q.Used && (q.K == "t" || q.K == "x" && q.Rk == "ctt")).ToList(); int left = t.Tubes; MountDef Tube(int n, float dir, float arc) => new() { K = MountK.Tube, Roles = tp.Roles, Gun = -1, Def = (short)tp.Id, Barrels = (byte)n, Dir = dir, Arc = arc, PortY = d.Fb, Steel = d.Mild };
            if (t.Sub) { int aft = t.Nuke || t.Tubes < 5 ? 0 : (int)(t.Tubes * .36f); for (int i = 0; i < t.Tubes; i++) { bool bow = i < t.Tubes - aft; int j = bow ? i : i - (t.Tubes - aft); var m = Tube(1, bow ? 0 : C.PI, 1.57f); m.P = new Vector3((j % 2 * 2 - 1) * .11f * t.B, -.45f * d.Dr - j / 2 * .75f, bow ? .47f * t.L : -.47f * t.L); m.P.Y = MathF.Max(m.P.Y, -d.Dr * .92f); { float w = .8f * d.ShapeAt(m.P.Z, m.P.Y); m.P.X = Math.Clamp(m.P.X, -w, w); } m.Len = 1; m.Side = 0; Put(m, null); } }
            else if (have.Count > 0) foreach (var q in have) { if (left <= 0) break; var m = Tube(Math.Clamp(q.N, 1, 5), q.K == "x" ? q.Yaw : q.Yaw, q.K == "x" ? .12f : MathF.Abs(q.P.X) < 1 ? C.PI : 1.6f); m.Side = (sbyte)(MathF.Abs(q.P.X) < 1 ? 0 : MathF.Sign(q.P.X)); m.P = q.P; m.Len = q.Len; left -= m.Barrels; if (q.K == "x") { q.Used = true; q.W = -1; Put(m, null); L[^1] = L[^1] with { P = q.P, Len = MathF.Max(1, q.Len) }; } else Put(m, q); }
            else { int per = t.L < 60 ? 1 : Math.Min(5, t.Tubes); for (int i = 0; i * per < t.Tubes; i++) { int e = i % 2 == 0 ? 1 : -1; bool under = t.L > 100; var m = Tube(Math.Min(per, t.Tubes - i * per), under || t.L < 60 ? e * (t.L < 60 ? .1f : C.PI / 2) : e * C.PI / 2, under ? .6f : t.L < 60 ? .12f : C.PI); float z = t.L * (.18f - .13f * (i / 2)); m.P = new Vector3(e * d.ShapeAt(z, under ? -2 : d.Fb) * .8f, under ? -2.2f : d.DeckY(z) + .7f, z); m.Len = 2; m.Side = (sbyte)e; Put(m, null); } }  // 早年的大舰是水下发射管，模型上看不见
        }

        // 导弹、近防炮、反潜武器
        void Racks(Store q, MountK k, Role r, short gun, short def, int each, HashSet<string> any)
        {
            var want = Look.GetValueOrDefault(q.Key); bool Fits(Tag g) => !g.Used && g.K is "l" or "x" or "c" && !g.Used && g.Rk != "" && g.Rk != "rack" && g.Rk != "ctt"; var have = want == null ? [] : tags.Where(g => Fits(g) && want.Contains(g.Rk)).ToList(); if (have.Count == 0 && any != null) have = [.. tags.Where(g => Fits(g) && any.Contains(g.Rk))]; if (k == MountK.Ciws && have.Count == 0) have = [.. tags.Where(g => !g.Used && g.K == "c")];
            var gd = gun >= 0 ? db.Guns[gun] : null; int n = Math.Max(1, q.Mounts);
            // 共用垂发区的舰艇先分给反舰弹一组，保留其余发射区给防空弹。斜射筒仍逐个计算。
            if (k == MountK.Rail && have.Count > n && have.All(tag => tag.Rk == "vl")
                && t.Sam.Any(a => Look.GetValueOrDefault(a.Key)?.Contains("vl") == true)) have = [.. have.Take(n)];
            if (have.Count > n && k is MountK.Ciws or MountK.Hedgehog or MountK.Rocket or MountK.Sam) have = [.. have.Take(n)]; // 反舰导弹一筒一座的（花岗岩）全要；别的照资料上的座数
            for (int i = 0; i < Math.Max(have.Count, have.Count > 0 ? 0 : n); i++)
            {
                var g = i < have.Count ? have[i] : null; int e = g != null ? MathF.Abs(g.P.X) < 1 ? 0 : MathF.Sign(g.P.X) : t.Sub ? 0 : i % 2 == 0 ? 1 : -1; float z = g?.P.Z ?? t.L * (t.Sub ? .30f - .06f * i : n < 2 ? -.3f : .30f - .6f * i / (n - 1)); bool vls = g?.Rk is "vl" or "p700"; int bar = g != null ? g.N : Math.Max(1, k is MountK.Hedgehog or MountK.Rocket ? each : q.Rounds / n);
                var m = new MountDef { K = vls ? MountK.Vls : k, Roles = r, Side = (sbyte)e, Gun = gun, Def = def, Barrels = (byte)Math.Clamp(bar, 1, 64), P = g?.P ?? new Vector3(e * d.ShapeAt(z, d.Fb) * .8f, d.DeckY(z) + (t.Sub ? .2f : 1.4f), z), Len = g?.Len ?? 2, Dir = g?.Yaw ?? (t.Sub ? 0 : e * C.PI / 2), Arc = vls || t.Sub ? C.PI : g?.K == "x" ? .5f : e == 0 ? 2.6f : 2.2f, ElMin = gd?.ElMin ?? -.1f, ElMax = gd?.ElMax ?? 1.4f, PortY = d.Fb, Steel = d.Mild, Plate = k == MountK.Ciws ? 6 : 0 };
                // 垂发型阿斯洛克与防空弹共用甲板上的发射区，仍由反潜系统管理弹药和出射。
                // 这里只借位置，不能把反潜弹改成 MountK.Vls，也不能把整组发射井计成一轮的弹数。
                if (g == null && k == MountK.Rocket && q.Key == "asroc46" && tags.Find(tag => tag.K == "x" && tag.Rk == "vl") is { } cell)
                {
                    g = cell;
                    m.P = cell.P;
                    m.Dir = cell.Yaw;
                    m.Side = 0;
                    m.Arc = C.PI;
                }
                if (g is { K: "x" }) { g.Used = true; var p = g; Put(m, null); L[^1] = L[^1] with { On = (short)p.Up, P = p.P, Rest = p.El, Len = MathF.Max(.5f, p.Len) }; } else Put(m, g);
            }
        }
        foreach (var q in t.Ssm) if (db.Msl.TryGetValue(q.Key, out var m)) Racks(q, MountK.Rail, Role.Ship, -1, (short)m.Id, 1, null); foreach (var q in t.Sam) if (db.Msl.TryGetValue(q.Key, out var m)) Racks(q, MountK.Sam, Role.Air | Role.Msl, -1, (short)m.Id, 1, Sams); foreach (var q in t.Ciw) if (db.Gun.TryGetValue(q.Key, out var g)) Racks(q, MountK.Ciws, Role.Air | Role.Msl, (short)g.Id, (short)g.Id, 1, null);
        foreach (var q in t.Asw) if (db.Charge.TryGetValue(q.Key, out var c)) Racks(q, c.Range > 500 ? MountK.Rocket : MountK.Hedgehog, Role.Sub, -1, (short)c.Id, Math.Max(1, c.Salvo), Asws);
        // 深弹架：模型上有滚架就两舷各一座
        if (t.Charge != null && t.Charges > 0 && db.Charge.TryGetValue(t.Charge, out var dc)) { var have = tags.Where(q => q.K == "x" && q.Rk == "rack").ToList(); if (have.Count == 0) have.Add(null); foreach (var q in have) Put(new MountDef { K = MountK.Charge, Roles = Role.Sub, Side = (sbyte)(q == null || MathF.Abs(q.P.X) < .5f ? 0 : MathF.Sign(q.P.X)), Gun = -1, Def = (short)dc.Id, Barrels = (byte)Math.Clamp((int)MathF.Ceiling(Math.Max(1, dc.Salvo) / (float)have.Count), 1, 64), P = q?.P ?? new Vector3(0, d.DeckY(-.47f * t.L) + .6f, -.47f * t.L), Dir = C.PI, Arc = C.PI, Len = 1, PortY = d.Fb, Steel = d.Mild }, null); }
        d.Mounts = [.. L];
    }

    // 会转的炮座各自的三角、包围球
    static void Group(HullDef d, JsonElement h)
    {
        int n = h.GetProperty("cnt").GetProperty("mount").GetInt32(); d.ByGroup = new short[n]; Array.Fill(d.ByGroup, (short)-1); for (int i = 0; i < d.Mounts.Length; i++) if (d.Mounts[i].Group >= 0 && d.Mounts[i].Group < n) d.ByGroup[d.Mounts[i].Group] = (short)i;
        d.Turn = new SkinSpan[d.Mounts.Length]; var T = d.Tree; int a = T.Fixed; while (a < T.V.Length) { int w = T.Which[a], b = a; while (b < T.V.Length && T.Which[b] == w) b++; int i = w < n ? d.ByGroup[w] : -1; if (i >= 0) { float r = 0; var lo = new Vector3(1e9f); var hi = -lo; for (int k = a; k < b; k++) foreach (var p in (ReadOnlySpan<Vector3>)[T.V[k], T.V[k] + T.E1[k], T.V[k] + T.E2[k]]) { r = MathF.Max(r, (p - d.Mounts[i].P).LengthSquared()); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } d.Turn[i] = new SkinSpan { At = a, N = b - a, R = MathF.Sqrt(r), Lo = lo - new Vector3(1e-3f), Hi = hi + new Vector3(1e-3f) }; } a = b; }
    }

    // 眼睛、烟囱口、尾迹起点
    static void Eyes(HullDef d, ShipType t, JsonElement h)
    {
        d.Stern = new Vector3(0, 0, -t.L * .5f); d.Funnels = [.. h.GetProperty("fn").EnumerateArray().Select(V3)];
        // 模型上没有单独的烟囱：小艇的废气从船艉排；大船的烟道做在桅塔或甲板室里，从船中靠后最高的那一座顶上出
        if (d.Funnels.Length == 0 && t.Prop >= Prop.Steam && !t.Nuke && !t.Sub) { var o = new Vector3(0, d.Fb * .5f, -t.L * .5f); if (t.L > 100) foreach (var q in d.Parts) if (q.K is 8 or 13 && q.Half.X > 1.4f && q.C.Z < 0 && q.C.Z > -.15f * t.L && q.C.Y + q.Half.Y > o.Y) o = new Vector3(q.C.X, q.C.Y + q.Half.Y, q.C.Z); d.Funnels = [o]; }
         d.Funnel = d.Funnels.Length > 0 ? d.Funnels[0] : new Vector3(0, d.Fb + 2, -.03f * t.L); int at = -1; for (int i = 0; i < d.Parts.Length; i++) if (d.Parts[i].K == 1 && (at < 0 || d.Parts[i].C.Y + d.Parts[i].Half.Y > d.Parts[at].C.Y + d.Parts[at].Half.Y)) at = i;
        if (at >= 0) { ref readonly var p = ref d.Parts[at]; d.Bridge = new Vector3(p.C.X, MathF.Max(d.Fb + 1.7f, p.C.Y + p.Half.Y - (p.Half.Y > 1.2f ? .8f : -1.7f)), p.C.Z + p.Half.Z * .6f); } else { float z = t.Prop is Prop.Oar or Prop.OarSail ? -.36f * t.L : -.28f * t.L; d.Bridge = new Vector3(0, d.DeckY(z) + 1.7f, z); }
    }

    // 飞行甲板
    static void Deck(HullDef d, ShipType t, JsonElement h)
    {
        if (Has(h, "fly", out var f))
        {
            var k = new DeckDef { Y = F(f, "y"), Z0 = F(f, "z0"), Z1 = F(f, "z1"), LandDir = F(f, "dir"), Stop = F(f, "stop"), Barrier = F(f, "bar"), Front = F(f, "front") }; k.Edge = [.. f.GetProperty("edge").EnumerateArray().Select(e => (e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()))]; var td = f.GetProperty("td"); k.Touch = new Vector3(td[0].GetSingle(), k.Y, td[1].GetSingle());
            k.Blocks = [.. f.GetProperty("ob").EnumerateArray().Select(e => { var r = new RectDef { X0 = e[0].GetSingle(), X1 = e[1].GetSingle(), Z0 = e[2].GetSingle(), Z1 = e[3].GetSingle(), Top = k.Y + 3 }; foreach (ref readonly var p in d.Parts.AsSpan()) if (p.K != 12 && p.C.X > r.X0 - 1 && p.C.X < r.X1 + 1 && p.C.Z > r.Z0 - 1 && p.C.Z < r.Z1 + 1) r.Top = MathF.Max(r.Top, p.C.Y + p.Half.Y); return r; })]; k.Lifts = [.. f.GetProperty("lf").EnumerateArray().Select(e => new LiftDef { X = e[0].GetSingle(), Z = e[1].GetSingle(), HalfX = e[2].GetSingle(), HalfZ = e[3].GetSingle(), Down = F(f, "down", 5.8f) })];
            k.FitLifts(t.Air);
            if (F(f, "ski") > 0) k.ReadRamp(t.Raw);
            k.Cats = [.. f.GetProperty("ct").EnumerateArray().Select(e => { float x0 = e[0].GetSingle(), z0 = e[1].GetSingle(), dx = e[2].GetSingle() - x0, dz = e[3].GetSingle() - z0; return new CatDef { P = new Vector3(x0, k.Y, z0), Dir = MathF.Atan2(dx, dz), Len = MathF.Sqrt(dx * dx + dz * dz) }; })]; k.Ski = F(f, "ski") > 0; k.Spots = [.. f.GetProperty("vs").EnumerateArray().Select(e => new Vector3(e[0].GetSingle(), k.Y, e[1].GetSingle()))]; if (Has(f, "strip", out var s)) k.Strip = [.. s.EnumerateArray().Select(e => e.GetSingle())]; d.Fly = k; return;
        }
        if (Has(h, "helo", out var g)) { var e = g[0]; float z0 = F(e, "z0"), z1 = F(e, "z1"), w = F(e, "w"), x = F(e, "x"), y = F(e, "b") > 0 ? d.Fb + F(e, "b") : d.DeckY((z0 + z1) / 2), m = (z0 + z1) / 2; d.Fly = new DeckDef { Y = y, Z0 = z0, Z1 = z1, Edge = [(z0, w + x, w - x), (z1, w + x, w - x)], Touch = new Vector3(x, y, m), Stop = 0, Barrier = z1 - .02f * (z1 - z0), Front = z1 - .02f * (z1 - z0), Helo = true, Spots = [.. g.EnumerateArray().Select(q => new Vector3(F(q, "x"), F(q, "b") > 0 ? d.Fb + F(q, "b") : d.DeckY((F(q, "z0") + F(q, "z1")) / 2), (F(q, "z0") + F(q, "z1")) / 2))] }; }
    }
}
public sealed partial class DeckDef
{
    public bool Helo, Ski; public Vector3[] Spots = []; public float[] Strip = [];               // Helo 只是后甲板的直升机平台，不能放固定翼；Ski 滑跃甲板；Spots 直升机和垂直起降的停机点；Strip 斜角跑道 [x0,z0,x1,z1,半宽]，直通甲板空着
    float _skiZ, _skiLength, _skiX, _skiHalf, _skiHeight;

    // 旧船包只记了有无滑跃甲板。直接读造型所用的 fd.sk，让物理和画面共用同一条曲线。
    internal void ReadRamp(JsonElement ship)
    {
        var layout = J.E(ship, "lay");
        if (layout.ValueKind != JsonValueKind.Array) return;
        foreach (var part in layout.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Array || part.GetArrayLength() < 2 ||
                part[0].ValueKind != JsonValueKind.String || part[0].GetString() != "fd") continue;
            var sk = J.E(part[1], "sk");
            _skiZ = J.F(sk, "z0"); _skiLength = J.F(sk, "z1") - _skiZ;
            _skiX = J.F(sk, "x"); _skiHalf = J.F(sk, "w"); _skiHeight = J.F(sk, "h");
            break;
        }
    }

    // 返回相对平甲板的高度和沿舰艏方向的斜率。最后一步可能越过舰艏，沿出口切线延伸。
    public float RampRise(float x, float z, out float slope)
    {
        slope = 0;
        if (_skiLength <= 0 || z <= _skiZ || MathF.Abs(x - _skiX) > _skiHalf) return 0;
        float dz = z - _skiZ, u = MathF.Min(1, dz / _skiLength);
        slope = 2 * _skiHeight * u / _skiLength;
        return _skiHeight * u * u + slope * MathF.Max(0, dz - _skiLength);
    }
}
