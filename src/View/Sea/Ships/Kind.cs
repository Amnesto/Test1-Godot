using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 一种船画起来要的东西：四档船壳、舱里、两档帆、两档索具的网格，漆和炮门排，桅、旗杆这些位置。换画质、重开一仗时没变的船型接着用
public sealed partial class ShipKind
{
    public readonly ShipType T; public readonly HullDef H; public readonly JsonElement View; readonly ShipPack _pk;
    public readonly Rid[] Hull = new Rid[4], Sail = new Rid[2], Rig = new Rid[2]; public Rid Inner; public readonly int[] Tris = new int[4]; int _refs; Raw[] _raw; public bool Loaded;
    public readonly Mast[] Masts; public readonly int Groups, NPart, Fixed; public readonly float[] SailAt = new float[8]; public readonly Vector4[] Rows = new Vector4[6]; public readonly Vector4 Row; public readonly bool Wood; public readonly float Thick;
    public readonly Vector4 Ens; public readonly (int mast, Vector3 p) Peak; public readonly bool HasEns, HasPeak; public readonly string SternKey; public readonly (string k, Vector3 p, float dir)[] Spots; public readonly int OG, OM, OP, OO, OS, OR, OA, OF;
    // 规则不管的小零件（雷达盘、罩子、栏杆、艇、灯）各站在哪一件上层建筑上：那件塌了它跟着塌，不留在半空。直接坐在船身上的、跟着炮和桅走的不算
    static short[] Stand(HullDef h, short[] mastOn)
    {
        var P = h.Pieces; var o = new short[P.Length]; Array.Fill(o, (short)-1); var from = new int[P.Length]; var que = new Queue<int>(); bool Low(in PieceDef q) => q.Base && q.C.Y - q.Half.Y < h.DeckY(q.C.Z) + 1.4f; /* 谁也不挨着的也记成坐在船身上，高处的不能信 */ int Mast(in PieceDef q) => q.Mast >= 0 && q.Mast < mastOn.Length ? mastOn[q.Mast] : -1; for (int k = 1; k < P.Length; k++)
        {
            ref readonly var q = ref P[k]; if (q.Def >= 0 || q.Mount >= 0) continue; if (q.Mast >= 0) { o[k] = (short)Mast(q); if (o[k] >= 0) continue; }
            float y = q.C.Y - q.Half.Y, by = -1e9f;
            bool low = Low(q);
            for (int i = 0; i < h.Parts.Length; i++)
            {
                ref readonly var p = ref h.Parts[i];
                float dx = MathF.Abs(p.C.X - q.C.X) - p.Half.X, dz = MathF.Abs(p.C.Z - q.C.Z) - p.Half.Z;
                if (dx > .5f || dz > .5f) continue;
                float top = p.C.Y + p.Half.Y, bot = p.C.Y - p.Half.Y;
                // 低矮支脚只认直接接触的台座。烟帽上方不能隔着几米空气把雷达、灯等挂到烟囱上。
                if (low && (MathF.Abs(top - y) > .34f || dx > .1f || dz > .1f)) continue;
                if (p.K == 3 && (top < y - .35f || dx > q.Half.X + .08f || dz > q.Half.Z + .08f)) continue;
                if (top > y + 1 && !(y >= bot - .2f && y < top) || top < y - 5.2f) continue;
                float s = MathF.Min(top, y) - (top > y + 1 ? .5f : 0);
                if (s > by) { by = s; o[k] = (short)i; }
            }
        }
        for (int k = 1; k < P.Length; k++)
        {
            ref readonly var q = ref P[k];
            if (q.Def >= 0 || q.Mount >= 0 || o[k] >= 0 || Low(q)) continue;
            float y = q.C.Y - q.Half.Y;
            // 桅桁两头的天线、灯，网格里没写挂在哪根桅上：离得近的那根算（记成 −2 减桅的编号），桅倒了它也没了
            for (int m = 0; m < mastOn.Length && m < h.Masts.Length; m++) if (MathF.Abs(h.Masts[m].P.Z - q.C.Z) < 2 && MathF.Abs(q.C.X) < 7 && y > h.DeckY(q.C.Z) + 4) { o[k] = (short)(-2 - m); break; } if (o[k] != -1 || P[k].Adj == null) continue;
            // 没有正好垫在底下的：顺着挨着的零件找过去，先碰到上层建筑就算它的，先碰到船身就是站在甲板上
            que.Clear(); que.Enqueue(k); from[k] = k; int hop = 0; while (que.Count > 0 && hop++ < 60 && o[k] < 0) { int c = que.Dequeue(); if (c != k && P[c].Def < 0 && Low(P[c])) break; if (P[c].Adj == null) continue; foreach (int a in P[c].Adj) { if (a <= 0 || a >= P.Length || from[a] == k) continue; from[a] = k; ref readonly var n = ref P[a]; if (n.Mount >= 0) continue; int d = n.Def >= 0 ? n.Def : n.Mast >= 0 ? Mast(n) : Low(n) ? o[a] : -1; if (d >= 0 && (h.Parts[d].K != 3 || c == k) && h.Parts[d].C.Y - h.Parts[d].Half.Y < q.C.Y + q.Half.Y) { o[k] = (short)d; break; } que.Enqueue(a); } }
        }
        return o;
    }
    // 绳子、栏杆的一头系在哪一件上层建筑上：踩在它顶上的，或者贴着它的壁的。返回代表它的那个零件，0 是系在船身上
    static int Fix(HullDef h, int[] first, float x, float y, float z) { float by = -1e9f; int o = 0; for (int i = 0; i < h.Parts.Length; i++) { ref readonly var p = ref h.Parts[i]; if (MathF.Abs(p.C.X - x) > p.Half.X + .35f || MathF.Abs(p.C.Z - z) > p.Half.Z + .35f) continue; float top = p.C.Y + p.Half.Y, bot = p.C.Y - p.Half.Y; if (y < bot + .3f || top < y - 1.7f) continue; float s = MathF.Min(top, y); if (s > by) { by = s; o = first[i]; } } return o; }
    // 上层建筑全塌以后还会悬在半空的小零件有几件：正下方有会塌的东西、自己却没算在它上面的（自检用）
    public int Floating(HullDef h, List<string> say = null) { int n = 0; for (int k = 1; k < h.Pieces.Length; k++) { ref readonly var q = ref h.Pieces[k]; if (q.Def >= 0 || q.Mount >= 0 || q.Mast >= 0 || Under[k] != -1 || q.C.Y - q.Half.Y < h.DeckY(q.C.Z) + 1.5f) continue; bool on = false; foreach (ref readonly var p in h.Parts.AsSpan()) if (MathF.Abs(p.C.X - q.C.X) < p.Half.X + .5f && MathF.Abs(p.C.Z - q.C.Z) < p.Half.Z + .5f && p.C.Y - p.Half.Y < q.C.Y - q.Half.Y) on = true; if (!on) continue; n++; say?.Add($"{k}@({q.C.X:F1},{q.C.Y:F1},{q.C.Z:F1})±({q.Half.X:F1},{q.Half.Y:F1},{q.Half.Z:F1})"); } return n; }
    public readonly TagK[] Tags; public Vector3 Corv; public readonly short[] MastOn, Under; public volatile Post[] Posts; public Vector3[] Rail; public readonly int Main = -1; public struct TagK { public Vector3 P; public float Yaw, El, Fwd; } // Tags 会转的东西在模型里的支点和朝向，按 Which
    public struct Mast { public float X, Z, H, Cap, Stump, Dk, R, Rake, Y0; public readonly float Zt(float y) => Z - Rake * (y - Y0); public bool Yards; public float[] Yd, Wd; }
    sealed class Raw { public Vector3[] V, N; public Color[] C; public Vector2[] U; public byte[] C0, C1; public float[] F0, F1, F2; public int[] I; public byte What, At; }

    static readonly Dictionary<string, ShipKind> _all = []; static readonly object _lk = new();
    // 后台线程拿；拿一次就要 Release 一次
    public static ShipKind Hold(ShipType t, HullDef h) { ShipKind k; bool mk = false; lock (_lk) { if (!_all.TryGetValue(t.Key, out k)) { var p = ShipPack.Open(t); if (p == null) return null; _all[t.Key] = k = new ShipKind(t, h, p); mk = true; } k._refs++; } if (mk) k.Read(); return k; }
    public void Release() { lock (_lk) { if (--_refs > 0) return; _all.Remove(T.Key); } foreach (var a in new[] { Hull, Sail, Rig }) for (int i = 0; i < a.Length; i++) Rd.FreeRs(ref a[i]); Rd.FreeRs(ref Inner); Loaded = false; }

    ShipKind(ShipType t, HullDef h, ShipPack p)
    {
        T = t; H = h; _pk = p; var J = p.J; View = J.GetProperty("view"); var hj = J.GetProperty("hull"); float F(JsonElement e, string n, float d = 0) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;
        Masts = [.. hj.GetProperty("ms").EnumerateArray().Select(e => new Mast { X = F(e, "x"), Z = F(e, "z"), H = F(e, "H"), Cap = F(e, "cap"), Stump = F(e, "stump"), Dk = F(e, "dk"), R = F(e, "r"), Rake = F(e, "rk"), Y0 = F(e, "y0"), Yd = e.TryGetProperty("yd", out var y) ? [.. y.EnumerateArray().Select(q => q.GetSingle())] : [], Wd = e.TryGetProperty("w", out var w) && w.ValueKind == JsonValueKind.Array ? [.. w.EnumerateArray().Select(q => q.GetSingle())] : [], Yards = e.TryGetProperty("yd", out y) && y.GetArrayLength() > 0 })];
        Wood = t.Fam != Fam.Iron || t.WoodSkin; int d = View.TryGetProperty("d", out var dv) ? dv.GetInt32() : 0; int n = 0; foreach (var q in View.GetProperty("rows").EnumerateArray()) { if (n == 6) break; var a = q.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number ? e.GetSingle() : 0).ToArray(); Rows[n++] = new(a[0], a[1], a[2] + (a.Length > 4 && a[4] > 0 ? .5f : 0), a[3]); }
        var r = t.Raw; float rh = F(r, "h", 1), dh = F(r, "dh", 2); Row = new(rh, MathF.Max(dh, .1f), d, Wood ? -1 : t.Eras.Any(e => e is "c6" or "c8" or "m0" or "m2") || F(r, "cw") > 0 ? 1 : 0); Thick = Math.Clamp(h.Skin, .05f, .6f);
        if (View.TryGetProperty("en", out var en) && en.ValueKind == JsonValueKind.Array) { var a = en.EnumerateArray().Select(e => e.GetSingle()).ToArray(); Ens = new(a[0], a[1], a[2], a.Length > 3 ? a[3] : t.L * .06f); HasEns = true; }
        if (View.TryGetProperty("pk", out var pk) && pk.ValueKind == JsonValueKind.Object) { var a = pk.GetProperty("p").EnumerateArray().Select(e => e.GetSingle()).ToArray(); Peak = (pk.GetProperty("i").GetInt32(), new(a[0], a[1], a[2])); HasPeak = true; }
        Spots = View.TryGetProperty("spots", out var sp) ? [.. sp.EnumerateArray().Select(e => (e[0].GetString(), new Vector3(e[1].GetSingle(), e[2].GetSingle(), e[3].GetSingle()), e[4].GetSingle()))] : [];
        Tags = new TagK[Math.Max(1, h.ByGroup.Length)]; if (hj.TryGetProperty("tag", out var tg)) foreach (var e in tg.EnumerateArray()) { if (!"gcltabxd".Contains(e.GetProperty("k").GetString())) continue; int w = e.GetProperty("w").GetInt32(); if ((uint)w >= (uint)Tags.Length) continue; var q = e.GetProperty("p"); if (e.GetProperty("k").GetString() is "d" or "x") continue; Tags[w] = new TagK { P = new(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle()), Yaw = F(e, "yaw"), El = F(e, "el"), Fwd = F(e, "fwd") }; }
        if (View.TryGetProperty("crv", out var cv) && cv.ValueKind == JsonValueKind.Array) Corv = new(0, cv[0].GetSingle(), cv[1].GetSingle()); float big = 0; for (int i = 0; i < h.Mounts.Length; i++) if (h.Mounts[i].Gun >= 0 && h.Mounts[i].Len > big && h.Mounts[i].K is MountK.Turret or MountK.Open) { big = h.Mounts[i].Len; Main = i; }
        // 桅脚踩在哪一件上层建筑上：那件塌了桅也就没了
        MastOn = new short[Masts.Length]; for (int m = 0; m < Masts.Length; m++) { MastOn[m] = -1; ref var a = ref Masts[m]; if (a.Dk < h.DeckY(a.Z) + 1.5f) continue; float gap = 7; for (int i = 0; i < h.Parts.Length; i++) { ref readonly var hp = ref h.Parts[i]; float g = a.Dk - hp.C.Y - hp.Half.Y; if (g < -1.5f || hp.K == 3 && g > .5f) continue; g = MathF.Abs(g); if (MathF.Abs(hp.C.X - a.X) < hp.Half.X + .6f && MathF.Abs(hp.C.Z - a.Z) < hp.Half.Z + .6f && g < gap) { gap = g; MastOn[m] = (short)i; } } } Under = Stand(h, MastOn);
        // 每条船那一段里各样东西从第几格起
        Groups = Math.Max(1, h.ByGroup.Length); NPart = Math.Max(1, h.Pieces.Length); int nm = Math.Max(Masts.Length, h.Corvus + 1); OG = 4; OM = OG + Groups * 2; OP = OM + Math.Max(1, nm) * 3; OO = OP + (NPart + 3) / 4; OS = OO + Math.Max(1, h.OarP.Length); OR = OS + Math.Max(1, h.Screws.Length); OA = OR + Math.Max(1, h.Rudders.Length); OF = OA + Math.Max(1, h.Radars.Length) * 2; Fixed = OF + 3 + (h.Fly?.Lifts.Length ?? 0);
        // 几成帆时各种帆挂出来多少：先上桅帆、三角帆，再后桅纵帆、上上桅帆，最后大横帆、顶帆；只有一种帆的船就全看它
        var has = new HashSet<int>(h.Sails.Select(q => (int)q.Kind)); int[] ord = [1, 4, 5, 2, 0, 3]; var on = ord.Where(has.Contains).ToArray(); Array.Fill(SailAt, 0); for (int i = 0; i < on.Length; i++) SailAt[on[i]] = i / (float)on.Length;
    }

    static float[] Uv(JsonElement j, string n) => j.TryGetProperty(n, out var e) ? [.. e.EnumerateArray().Select(q => q.GetSingle())] : new float[16];
    void Read()
    {
        var L = new List<Raw>(); var uv = Uv(_pk.J, "uv"); Raw Body(RMesh m, byte what, byte at)
        {
            int n = m.Verts, b = m.NB; var r = new Raw { V = new Vector3[n], N = new Vector3[n], C = new Color[n], U = new Vector2[n], C0 = new byte[n * 4], C1 = new byte[n * 4], I = m.I, What = what, At = at }; for (int i = 0; i < n; i++)
            {
                m.Pos(i, out float x, out float y, out float z); r.V[i] = new(x, y, z); var (nx, ny, nz) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); r.N[i] = new(nx, ny, nz); var q = m.B.AsSpan(i * b, b); r.C[i] = new Color(q[0] / 255f, q[1] / 255f, q[2] / 255f); r.U[i] = new(uv[0] + m.X[i * m.NX] / 65535f * uv[1], uv[2] + m.X[i * m.NX + 1] / 65535f * uv[3]);
                r.C0[i * 4] = q[ShipPack.Kind]; r.C0[i * 4 + 1] = q[ShipPack.Which]; r.C0[i * 4 + 2] = q[ShipPack.Which + 1]; r.C0[i * 4 + 3] = q[ShipPack.Flags]; int pt = q[ShipPack.Part] | q[ShipPack.Part + 1] << 8; if (what == 1) pt = 4095; r.C1[i * 4] = (byte)pt; r.C1[i * 4 + 1] = (byte)(pt >> 8); r.C1[i * 4 + 2] = q[ShipPack.Mat]; r.C1[i * 4 + 3] = 255;
            }
            if (H.Fly is { Lifts.Length: > 0 } fly) { CutLifts(r, fly); if (what == 0) Tris[at] = r.I.Length / 3; }
            return r;
        }
        var M = _pk.Mesh("M"); for (int i = 0; i < 4; i++) { var m = M[Math.Min(i, M.Length - 1)]; Tris[i] = m.Tris; if (i < M.Length) L.Add(Body(m, 0, (byte)i)); } foreach (var m in _pk.Mesh("I").Take(1)) L.Add(Body(m, 1, 0));
        var su = Uv(_pk.J, "sail"); var S = _pk.Mesh("S"); for (int a = 0; a < S.Length && a < 2; a++)
        {
            var m = S[a]; int n = m.Verts; var r = new Raw { V = new Vector3[n], N = new Vector3[n], U = new Vector2[n], F0 = new float[n * 4], F1 = new float[n * 4], C0 = null, I = m.I, What = 2, At = (byte)a }; r.F2 = new float[n * 4]; for (int i = 0; i < n; i++)
            {
                m.Pos(i, out float x, out float y, out float z); r.V[i] = new(x, y, z); var (nx, ny, nz) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); r.N[i] = new(nx, ny, nz); float Q(int k) => su[k * 2] + m.X[i * m.NX + k] / 65535f * su[k * 2 + 1]; r.F0[i * 4] = Q(0); r.F0[i * 4 + 1] = Q(1); r.F0[i * 4 + 2] = Q(2); r.F0[i * 4 + 3] = Q(3); r.F1[i * 4] = Q(4); r.F1[i * 4 + 1] = Q(5); r.F1[i * 4 + 2] = m.B[i * 4 + 1]; r.F1[i * 4 + 3] = m.B[i * 4 + 3]; r.U[i] = new(Q(6), Q(7)); r.F2[i * 4] = m.B[i * 4]; r.F2[i * 4 + 1] = m.B[i * 4 + 2];
            }
            L.Add(r);
        }
        var ru = Uv(_pk.J, "rig"); var G = _pk.Mesh("R"); for (int a = 0; a < G.Length && a < 2; a++)
        {
            var first = new int[H.Parts.Length]; for (int k = H.Pieces.Length - 1; k > 0; k--) if (H.Pieces[k].Def is >= 0 and var fd && fd < first.Length) first[fd] = k; // 每件上层建筑拿头一个零件当代表，画绳子的着色器去查它塌没塌
            var m = G[a]; int n = m.Verts; var r = new Raw { V = new Vector3[n], F0 = new float[n * 4], F1 = new float[n * 4], F2 = new float[n * 4], I = m.I, What = 3, At = (byte)a }; for (int i = 0; i < n; i++)
            {
                m.Pos(i, out float x, out float y, out float z); r.V[i] = new(x, y, z); for (int k = 0; k < 4; k++) r.F0[i * 4 + k] = ru[k * 2] + m.X[i * 4 + k] / 65535f * ru[k * 2 + 1]; int Tie(int mast, float px, float py, float pz, bool on) => on && mast > 7 ? Fix(H, first, px, py, pz) : 0; var q = m.B.AsSpan(i * 8, 8); r.F1[i * 4] = q[0]; r.F1[i * 4 + 1] = q[1] + 8 * q[2]; r.F1[i * 4 + 2] = q[3]; r.F1[i * 4 + 3] = q[4] + 8 * q[5]; r.F2[i * 4] = q[6] - 1f; r.F2[i * 4 + 1] = q[7]; r.F2[i * 4 + 2] = Tie(q[0], x, y, z, true); r.F2[i * 4 + 3] = Tie(q[3], r.F0[i * 4], r.F0[i * 4 + 1], r.F0[i * 4 + 2], q[7] < 8);
            }
            L.Add(r);
        }
        Glow = SternLamps(H, M.Length > 0 ? M[0] : null); Rail = CrewPlan.Rail(H, M.Length > 0 ? M[0] : null, SeaCrew.OldLine(T)); Posts = CrewPlan.Make(T, H, Spots, M.Length > 0 ? M[0] : null); _raw = [.. L];
    }
    // 主线程：把网格交给显卡。别的线程还没读完就等它
    public void Load()
    {
        if (Loaded) return; while (_raw == null) System.Threading.Thread.Sleep(1); Loaded = true; foreach (var r in _raw)
        {
            using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = r.V; a[(int)Mesh.ArrayType.Index] = r.I; if (r.N != null) a[(int)Mesh.ArrayType.Normal] = r.N; if (r.C != null) a[(int)Mesh.ArrayType.Color] = r.C; if (r.U != null) a[(int)Mesh.ArrayType.TexUV] = r.U; long f = 0; const long F4 = (long)Mesh.ArrayCustomFormat.RgbaFloat;
            if (r.C0 != null) { a[(int)Mesh.ArrayType.Custom0] = r.C0; a[(int)Mesh.ArrayType.Custom1] = r.C1; }
            if (r.F0 != null) { a[(int)Mesh.ArrayType.Custom0] = r.F0; a[(int)Mesh.ArrayType.Custom1] = r.F1; f |= F4 << (int)Mesh.ArrayFormat.FormatCustom0Shift | F4 << (int)Mesh.ArrayFormat.FormatCustom1Shift; if (r.F2 != null) { a[(int)Mesh.ArrayType.Custom2] = r.F2; f |= F4 << (int)Mesh.ArrayFormat.FormatCustom2Shift; } }
            var m = RenderingServer.MeshCreate(); Assets.UploadTriangles(m, a, (RenderingServer.ArrayFormat)f); if (r.What == 0) Hull[r.At] = m; else if (r.What == 1) Inner = m; else if (r.What == 2) Sail[r.At] = m; else Rig[r.At] = m;
        }
        _raw = [];
    }
}

// 漆：一行 11 格，见 sea_ship.gdshaderinc 的 paints。老帆船照 PAINT 表，别的照船型自己的调色板
public static class ShipPaint
{
    public const int W = 12;
    // 1805 年前后各国怎么刷；七年战争那会儿船腰是刷松油的木头本色
    public static string Of(ShipType t, string nat, string era, string name, int seed)
    {
        if (t.Raw.TryGetProperty("livery", out var livery)) return livery.GetString();
        if (t.Raw.TryGetProperty("fam", out _)) return ""; bool nap = era is "nap"; if (t.Key == "s136") return "trin"; string P(params string[] a) => a[(seed * 7 + 3) % a.Length];
        if (name != null && name.Contains("Victory")) return "vic"; if (!nap) return nat switch { "gb" => "geo", "fr" => "lou", _ => P("geo", "lou") }; return nat switch { "gb" => "gb", "fr" => P("fy", "fy1", "fr1", "fr2"), "ru" or "rn" => "rus", _ when t.Key.StartsWith('s') => P("sy", "sr", "sy", "blk"), _ when t.Key.StartsWith('b') => "gb", _ => P("fy", "fr2", "fy1") };
    }
    static Vector4 Lin(string h, float w = 0) { if (string.IsNullOrEmpty(h) || h[0] != '#') h = "#808080"; int n = Convert.ToInt32(h[1..7], 16); float F(int v) => MathF.Pow(v / 255f, 2.2f); return new(F(n >> 16 & 255), F(n >> 8 & 255), F(n & 255), w); }
    static JsonElement? _tab; static JsonElement Tab { get { if (_tab is { } t) return t; using var d = JsonDocument.Parse(System.IO.File.ReadAllBytes(System.IO.Path.Combine(Paths.Data, "sea", "db.json"))); var q = d.RootElement.GetProperty("PAINT").Clone(); _tab = q; return q; } }
    public static void Fill(ShipKind k, string paint, Span<Vector4> o)
    {
        string S(JsonElement e, string n, string d) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : d;
        if (paint != "" && Tab.TryGetProperty(paint, out var p)) { var b = p.GetProperty("band").EnumerateArray().Select(e => e.GetString()).ToArray(); o[0] = Lin(S(p, "base", null)); for (int i = 0; i < 5; i++) o[1 + i] = Lin(b[Math.Min(i, 3)]); string ln = S(p, "line", null); o[6] = Lin(ln ?? "#d8d0be", ln != null ? 1 : 0); o[7] = Lin(S(p, "hoop", null), p.GetProperty("w").GetSingle()); o[8] = Lin(S(p, "mast", null)); o[9] = Lin(S(p, "inn", null)); o[10] = Lin(S(p, "lid", null)); return; }
        var c = k.View.TryGetProperty("pl", out var pl) ? pl : default; string hu = S(c, "hu", "#5a4028"), ma = S(c, "mast", "#8a6a3c"); for (int i = 0; i < 6; i++) o[i] = Lin(hu); o[6] = Lin("#d8d0be"); o[7] = Lin(ma, .5f); o[8] = Lin(ma); o[9] = Lin(S(c, "in", "#cfc8b4")); o[10] = Lin(S(c, "lid", hu));
    }
    public static Color Cloth(ShipKind k, string nat, out Vector4 stripe) { var c = k.View.TryGetProperty("pl", out var pl) ? pl : default; string s = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("sail", out var v) ? v.GetString() : nat == "gb" ? "#d6cdb8" : "#d2c8b2", s2 = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("sail2", out v) ? v.GetString() : null; float w = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("sw", out v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : 1.1f; stripe = s2 != null ? Lin(s2, w) : default; var q = Lin(s); return new Color(q.X, q.Y, q.Z); }
}
