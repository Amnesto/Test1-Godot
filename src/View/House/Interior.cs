using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    enum BxK : byte { Ground, Floor, Wall, Stair, Furn }
    // 屋里的一件方块料：中心和半长（房屋坐标，y 是绝对高度），顶、底、侧面的贴图和颜色。G 大于 0 的同号几件算一整块
    struct Bx { public BxK Kind; public sbyte F; public string M; public Vector3 C, H, Ct, Cb, Cs; public float Yaw, Pitch; public int Kt, Kb, Ks, G; }

    // 按房间布局搭屋里：楼板、隔墙、楼梯、家具。完好的房子拼成静态网格，打坏的切成碎块
    static class Interior
    {
        static readonly Vector3 WD = new(.150f, .105f, .066f), DK = new(.075f, .052f, .034f), PLK = new(.205f, .150f, .098f), SAK = new(.30f, .25f, .165f), IRN = new(.05f, .048f, .046f);
        static readonly Vector3[] Walls = [new(.60f, .47f, .31f), new(.48f, .45f, .30f), new(.56f, .41f, .25f), new(.46f, .43f, .36f), new(.62f, .52f, .37f)];
        static bool Rough(string k) => k is "reich" or "barn" or "plant" or "depot" or "silo" or "granary" or "church" or "chapel" or "abbey" or "cntemple";
        static float J(System.Text.Json.JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetSingle() : 0;

        public static List<Bx> Build(House h, string[] keys, out Vector3 wc)
        {
            var P = h.Rooms; var L = new List<Bx>(); var R = new Rand((uint)(MathF.Abs(h.X) * 17 + MathF.Abs(h.Z) * 7) + 1); int nf = P.Fl.Length, grp = 0; bool rough = Rough(h.K); const int Pl = 5, Wo = 8; wc = rough ? new Vector3(.33f, .29f, .23f) : Walls[(int)(R.F() * Walls.Length)]; var w0 = wc; var pl = PLK * (.8f + .45f * R.F()); bool st = rough && keys.Contains("rubble") && h.K is not ("granary" or "barn"); int fm = st ? 0 : Wo; var fc = st ? new Vector3(.24f, .225f, .20f) : pl; float By = h.By; int nx = (int)J(P.Raw, "nx"), nz = (int)J(P.Raw, "nz");
            void Add(BxK k, int f, string m, float x, float y, float z, float w, float hh, float d, int kt, Vector3 ct, int kb = -9, Vector3 cb = default, int g = 0, float pitch = 0, float yaw = 0) { if (w < .005f || d < .005f || hh < .003f) return; L.Add(new Bx { Kind = k, F = (sbyte)f, M = m, C = new Vector3(x, By + y + hh / 2, z), H = new Vector3(w / 2, hh / 2, d / 2), Kt = kt, Ks = kb == -9 ? kt : k == BxK.Floor ? Wo : kb, Kb = kb == -9 ? kt : kb, Ct = ct, Cb = kb == -9 ? ct * .8f : cb, Cs = kb == -9 ? ct : k == BxK.Floor ? DK : cb, G = g, Pitch = pitch, Yaw = yaw }); }
            void Slab(int f, float x0, float x1, float z0, float z1, float y, bool top) { if (x1 - x0 < .02f || z1 - z0 < .02f) return; if (f == 0) L.Add(new Bx { Kind = BxK.Ground, C = new Vector3((x0 + x1) / 2, By + y - .1f, (z0 + z1) / 2), H = new Vector3((x1 - x0) / 2, .1f, (z1 - z0) / 2), Kt = fm, Ct = fc }); else Add(BxK.Floor, f, "slab", (x0 + x1) / 2, y - (top ? .09f : .22f), (z0 + z1) / 2, x1 - x0, top ? .09f : .22f, z1 - z0, top ? Wo : fm, top ? DK : fc, Pl, w0 * .95f); }
            var stairs = P.Stairs.Select(s => s.Raw).ToArray();
            for (int f = 0; f <= nf; f++)
            {
                bool top = f == nf; float y = top ? P.Top - .02f : P.Fl[f]; foreach (var r in P.Rm)
                {
                    if (r.F != Math.Min(f, nf - 1)) continue; var s = default(System.Text.Json.JsonElement); bool well = false; if (f > 0 && !top) foreach (var q in stairs) { var o = P.Rm[(int)J(q, "r")]; if (o.I == r.I && o.J == r.J) { s = q; well = true; break; } }
                    if (!well) { Slab(f, r.X0, r.X1, r.Z0, r.Z1, y, top); continue; } float a = J(s, "z0") + J(s, "dn") * J(s, "L") * .3f, z0 = MathF.Min(a, J(s, "z1")), z1 = MathF.Max(a, J(s, "z1")), x0 = J(s, "x") - .5f, x1 = J(s, "x") + .5f; Slab(f, r.X0, r.X1, r.Z0, z0, y, false); Slab(f, r.X0, r.X1, z1, r.Z1, y, false); Slab(f, r.X0, x0, z0, z1, y, false); Slab(f, x1, r.X1, z0, z1, y, false);
                    float xr = J(s, "x") - J(s, "sd") * .5f, e = J(s, "z1") - J(s, "dn") * .85f; if (MathF.Abs(e - a) > .4f) { grp++; for (int q = 0; q < 4; q++) Add(BxK.Furn, f, "wood", xr, y, a + (e - a) * q / 3, .05f, .92f, .05f, Wo, DK, g: grp); Add(BxK.Furn, f, "wood", xr, y + .9f, (a + e) / 2, .06f, .05f, MathF.Abs(e - a), Wo, DK, g: grp); } // 栏杆
                }
            }
            // 隔墙，门洞上头有过梁
            var XB = Fs(P.Raw, "XB"); var ZB = Fs(P.Raw, "ZB"); for (int f = 0; f < nf; f++)
            {
                float y0 = P.Fl[f], y1 = f < nf - 1 ? P.Fl[f + 1] - .22f : P.Top - .11f, hd = MathF.Min(2.06f, y1 - y0 - .15f); void W(bool ax, float at, float a, float c) { if (c - a < .03f) return; Add(BxK.Wall, f, "clay", ax ? (a + c) / 2 : at, y0, ax ? at : (a + c) / 2, ax ? c - a : .13f, y1 - y0, ax ? .13f : c - a, Pl, w0 * .96f); }
                void Go(bool ax, float at, float lo, float hi, RoomPlan.InDoor d) { float a = lo; if (d != null) { float u = ax ? d.X : d.Z, dw = d.W; W(ax, at, a, u - dw / 2); float x = ax ? u : at, z = ax ? at : u; Add(BxK.Wall, f, "clay", x, y0 + hd, z, ax ? dw : .13f, y1 - y0 - hd, ax ? .13f : dw, Pl, w0 * .96f); grp++; foreach (float q in stackalloc float[] { -1, 1 }) Add(BxK.Furn, f, "wood", ax ? u + q * (dw / 2 - .03f) : at, y0, ax ? at : u + q * (dw / 2 - .03f), ax ? .06f : .17f, hd, ax ? .17f : .06f, Wo, DK, g: grp); a = u + dw / 2; } W(ax, at, a, hi); }
                for (int i = 0; i < XB.Length; i++) for (int j = 0; j < nz; j++) { int id = f * nx * nz + j * nx + i; if (id >= P.Rm.Length) continue; var r = P.Rm[id]; var d = Array.Find(P.Doors, q => q.F == f && q.Ax == 0 && q.A == r.Id); if (d != null && d.W == 0) continue; Go(false, XB[i], r.Z0, r.Z1, d); }
                if (!P.Hall) for (int k = 0; k < ZB.Length; k++) for (int i = 0; i < nx; i++) { int id = f * nx * nz + k * nx + i; if (id >= P.Rm.Length) continue; var r = P.Rm[id]; var d = Array.Find(P.Doors, q => q.F == f && q.Ax == 1 && q.A == r.Id); if (d != null && d.W == 0) continue; Go(true, ZB[k], r.X0, r.X1, d); }
                if (f < nf - 1) foreach (var s in stairs)
                    {
                        if (P.Rm[(int)J(s, "r")].F != f && stairs.Length >= nf) continue; float dy = P.Fl[f + 1] - y0, len = J(s, "L"), sx = J(s, "x"), z0 = J(s, "z0"), z1 = J(s, "z1"), dn = J(s, "dn"), sw = J(s, "w"); int n = Math.Max(3, (int)MathF.Round(dy / .2f)); float q = len / n; for (int k = 0; k < n; k++) { if (k % 5 == 0) grp++; Add(BxK.Stair, f, "wood", sx, y0 + (k + 1) * dy / n - .05f, z0 + dn * (k + .5f) * q, sw, .05f, q * 1.12f, Wo, WD * 1.15f, g: grp); } float ln = MathF.Sqrt(len * len + dy * dy); for (int e = -1; e < 2; e += 2) Add(BxK.Stair, f, "wood", sx + e * sw / 2, y0 + dy / 2 - .15f, (z0 + z1) / 2, .06f, .24f, ln, Wo, DK, g: ++grp, pitch: -MathF.Atan2(dy, (z1 - z0))); // 楼梯梁
                    }
            }
            foreach (var q in P.Furns) Furn(q);
            return L;

            void Furn(RoomPlan.Furn q)
            {
                var rm = P.Rm[q.R]; float y = rm.Y, x = q.X, z = q.Z, sx = q.Sx, sz = q.Sz; int g = ++grp, f = rm.F; var c = WD * (.75f + .7f * q.V); void B(int k, float X, float Y, float Z, float w, float hh, float d, Vector3 col) => Add(BxK.Furn, f, "wood", x + X, y + Y, z + Z, w, hh, d, k, col, g: g); ReadOnlySpan<float> S = [-1, 1];
                switch (q.K)
                {
                    case "table": B(Wo, 0, .70f, 0, sx, .05f, sz, c); foreach (float a in S) foreach (float e in S) B(Wo, a * (sx / 2 - .07f), 0, e * (sz / 2 - .07f), .06f, .70f, .06f, c); foreach (float e in S) { float X = q.A != 0 ? e * (sx / 2 + .28f) : e * sx * .2f, Z = q.A != 0 ? e * sz * .2f : e * (sz / 2 + .28f); g = ++grp; B(Wo, X, .42f, Z, .38f, .04f, .38f, c); foreach (float a in S) foreach (float u in S) B(Wo, X + a * .16f, 0, Z + u * .16f, .04f, .42f, .04f, c); } break;
                    case "bed": B(Wo, 0, .18f, 0, sx, .14f, sz, c); B(Pl, 0, .32f, 0, sx - .06f, .13f, sz - .06f, V3(.46f, .43f, .36f)); B(Pl, sx > sz ? -sx * .36f : 0, .45f, sx > sz ? 0 : -sz * .36f, sx > sz ? .42f : sx * .7f, .09f, sx > sz ? sz * .7f : .42f, V3(.55f, .53f, .47f)); B(Wo, sx > sz ? -sx / 2 : 0, 0, sx > sz ? 0 : -sz / 2, sx > sz ? .06f : sx, .85f, sx > sz ? sz : .06f, c); break;
                    case "cup": B(Wo, 0, 0, 0, sx, 1.75f, sz, c); B(Wo, 0, 1.75f, 0, sx + .08f, .06f, sz + .08f, c * .8f); B(Wo, 0, .1f, sz / 2 + .012f, .02f, 1.55f, .01f, c * .4f); break;
                    case "stove": B(-1, 0, 0, 0, sx, .85f, sz, IRN); B(-1, 0, .85f, -sz * .2f, .16f, 1.4f, .16f, IRN); break;
                    case "mach": B(-1, 0, 0, 0, sx, .7f, sz, V3(.085f, .095f, .085f)); B(-1, sx > sz ? -sx * .28f : 0, .7f, sx > sz ? 0 : -sz * .28f, sx > sz ? .55f : sx * .7f, .75f, sx > sz ? sz * .7f : .55f, V3(.075f, .085f, .078f)); B(-1, sx > sz ? sx * .2f : 0, .7f, sx > sz ? 0 : sz * .2f, .5f, .22f, .5f, IRN); break;
                    case "sack": for (int i = 0; i < 7; i++) { g = ++grp; B(Pl, (i % 3 - 1) * sx * .3f + R.S() * .1f, i < 5 ? 0 : .26f, (i / 3 - .5f) * sz * .42f, sx * .3f, .27f, sz * .42f, SAK * (.8f + .4f * R.F())); } break;
                    default: B(Wo, 0, .42f, 0, sx, .05f, sz, c); foreach (float a in S) B(Wo, sx > sz ? a * (sx / 2 - .15f) : 0, 0, sx > sz ? 0 : a * (sz / 2 - .15f), sx > sz ? .06f : sx * .8f, .42f, sx > sz ? sz * .8f : .06f, c); break;
                }
            }
        }
        static float[] Fs(System.Text.Json.JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Array ? v.EnumerateArray().Select(q => q.GetSingle()).ToArray() : [];
    }

    // 镜头凑近时，把最近的几座房子换成“开了洞”的：门窗是真的洞、墙有厚度、玻璃透明，看得见屋里
    sealed class Rooms(HousePart h)
    {
        readonly HashSet<int> _occupied = [];
        sealed class Open { public Rid M, I, Gm, Gi; public Town.Rec R; public int F = -1; } readonly Dictionary<int, Open> _o = []; (int id, int f, Task<(Geo a, Geo g)> t)? _job; Rid _glass, _lit; float _t; readonly HashSet<int> _cut = []; // F 剖到第几层，−1 没剖开；_cut 剖开的碎房子

        public void Frame(Stage s)
        {
            if (_job is { } j && j.t.IsCompleted)
            {
                _job = null; if (j.t.Exception != null) GD.PrintErr("屋里：" + j.t.Exception.InnerException);
                else if (h._wrecks.Of(j.id) == null && (j.f < 0 || h.Peel.ContainsKey(j.id)))
                {
                    if (j.f >= 0 && !_lit.IsValid) { _lit = h._skin.Mat("TWO"); RenderingServer.MaterialSetParam(_lit, "litw", 0f); RenderingServer.MaterialSetParam(_lit, "dim", .85f); } // 没了屋顶，屋里照得到天光
                    if (_o.Remove(j.id, out var was)) Free(was); var o = new Open { F = j.f, R = Array.Find(h._town.Recs, r => r.House == j.id) }; o.M = j.t.Result.a.Mesh(); o.I = RenderingServer.InstanceCreate2(o.M, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(o.I, j.f >= 0 ? _lit : h._wrecks.Plain); if (!j.t.Result.g.Empty) { if (!_glass.IsValid) _glass = h._skin.Mat("GLASS"); o.Gm = j.t.Result.g.Mesh(); o.Gi = RenderingServer.InstanceCreate2(o.Gm, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(o.Gi, _glass); RenderingServer.InstanceGeometrySetCastShadowsSetting(o.Gi, RenderingServer.ShadowCastingSetting.Off); } _o[j.id] = o; h._town.Set(o.R, true, 0, false); }
            }
            Peeled(s); if ((_t -= (float)Math.Min(s.Dt + .016, .1)) > 0) return; _t = .15f; float rng = 26 * s.Q.Detail * s.Fovk; int cap = s.Q.Level switch { 0 => 0, 1 => 3, 2 => 7, _ => 14 };
            // 只有驻军、毁损和剖面需要真实开口。空屋保留完整门扇和窗框。
            _occupied.Clear();
            if (s.B?.In is { } inside)
                for (int i = 0; i < inside.Length; i++)
                    if (inside[i] >= 0 && s.B.Alive[i] != 0) _occupied.Add(inside[i]);
            foreach (var (id, o) in _o) if (o.F < 0 && (!_occupied.Contains(id) || Dist(s, id) > rng * 1.35f) || h._wrecks.Of(id) != null) { Close(id); break; } if (_job != null || _o.Count >= cap) return;
            int best = -1; float bd = rng; var H = s.Land.Houses; for (int i = 0; i < H.Length; i++) { if (!_occupied.Contains(i) || H[i].Rooms is not { Hull: false } || H[i].Ruined || H[i].Ops.Length == 0 || H[i].Rec < 0 || _o.ContainsKey(i) || h._wrecks.Of(i) != null || s.Ground.Houses[i] is { Razed: true }) continue; float d = Dist(s, i); if (d < bd) { bd = d; best = i; } } if (best < 0) return;
            var hs = H[best]; var rc = h._town.Recs[hs.Rec]; var tw = h._town; var sk = h._skin; _job = (best, -1, Task.Run(() => Make(hs, tw.Polys(rc), tw.Keys, sk, float.PositiveInfinity)));
        }
        // 要剖开的、要换一层看的、要合上的。碎房子不重建网格，让着色器把高处的碎块略过
        void Peeled(Stage s)
        {
            foreach (var id in _cut) if (h._wrecks.Of(id) is not { } w) { _cut.Remove(id); break; } else if (!h.Peel.ContainsKey(id)) { w.Cut(float.PositiveInfinity); _cut.Remove(id); break; } foreach (var (id, o) in _o) if (o.F >= 0 && !h.Peel.ContainsKey(id)) { Close(id); _t = 0; break; }
            foreach (var (id, f0) in h.Peel) { float y = h.CutY(id); if (float.IsInfinity(y)) continue; if (h._wrecks.Of(id) is { } w) { w.Cut(y); _cut.Add(id); continue; } var H = s.Land.Houses[id]; int f = Math.Clamp(f0, 0, H.Rooms.Fl.Length - 1); if (_job != null || H.Ruined || H.Rec < 0 || _o.TryGetValue(id, out var o) && o.F == f || s.Ground.Houses[id] is { Razed: true }) continue; var rc = h._town.Recs[H.Rec]; var tw = h._town; var sk = h._skin; _job = (id, f, Task.Run(() => Make(H, tw.Polys(rc), tw.Keys, sk, y))); }
        }
        static float Dist(Stage s, int i) { var q = s.Land.Houses[i]; q.Local(s.Eye.X, s.Eye.Z, out float x, out float z); return new Vector3(MathF.Max(0, MathF.Abs(x) - q.W / 2), MathF.Max(0, s.Eye.Y - q.By - q.H), MathF.Max(0, MathF.Abs(z) - q.D / 2)).Length(); }
        public bool Idle => _job == null; public int N => _o.Count;
        public void Close(int id) { if (!_o.Remove(id, out var o)) return; if (h._wrecks.Of(id) == null) h._town.Set(o.R, false, 0, false); Free(o); } static void Free(Open o) { foreach (var r in new[] { o.I, o.Gi, o.M, o.Gm }) if (r.IsValid) RenderingServer.FreeRid(r); }
        public void Free() { foreach (var id in new List<int>(_o.Keys)) Close(id); if (_job is { } j && !Assets.Join(j.t)) GD.PrintErr(j.t.Exception?.InnerException); }

        // 削掉高过 y 的部分；全在上面就没了
        static PV[] Clip(PV[] v, float y)
        {
            bool any = false, all = true; foreach (ref readonly var q in v.AsSpan()) { bool up = q.P.Y > y; any |= up; all &= up; } if (all) return null; if (!any) return v; var o = new List<PV>(v.Length + 2); for (int i = 0; i < v.Length; i++) { var a = v[i]; var b = v[(i + 1) % v.Length]; if (a.P.Y <= y) o.Add(a); if (a.P.Y > y != b.P.Y > y) { float t = (y - a.P.Y) / (b.P.Y - a.P.Y); o.Add(new PV { P = a.P.Lerp(b.P, t), U = a.U.Lerp(b.U, t), C = a.C.Lerp(b.C, t) }); } } return o.Count > 2 ? o.ToArray() : null;
        }
        // cut：高过它的都不要（剖开看屋里），平常是正无穷
        static (Geo, Geo) Make(House H, List<Poly> G, string[] keys, Skin sk, float cut)
        {
            bool peel = !float.IsInfinity(cut);
            var a = new Geo(sk); var g = new Geo(sk); var job = new Job { X = H.X, Z = H.Z, C = H.C, S = H.S, H = H, Y = H.By, T = H.Mat.T }; var inner = Interior.Build(H, keys, out var wc); float T = Math.Clamp(H.Rooms.T > 0 ? H.Rooms.T : H.Mat.T, .10f, .55f);
            void Put(Geo o, PV[] v, Vector3 n, byte lay, byte ro) { int b = o.V.Count; foreach (ref readonly var q in v.AsSpan()) o.V.Add(new Vtx { P = q.P, N = n, U = q.U, C = (uint)q.C.X | (uint)q.C.Y << 8 | (uint)q.C.Z << 16 | (uint)q.C.W << 24, L = lay, R = ro, Id = 65535 }); for (int i = 2; i < v.Length; i++) o.Tri(b, b + i - 1, b + i); }
            foreach (var q in G)
            {
                if (!Shards.Prep(q, job.C, job.S)) continue; byte lay = (byte)((q.K < 0 ? Skin.None : sk.Layer[q.K]) | (q.Snow ? 32 : 0)); if (q.K < 0 && q.R is > 51 and < 69) { if (Clip(q.V, cut) is { } gv) Put(g, gv, q.N, lay, q.R); continue; }
                var parts = Shards.Holes(q, job); if (parts == null && peel && Outer(H, q, T)) parts = [q.V]; if (parts == null) { if (Clip(q.V, cut) is { } fv) Put(a, fv, q.Sm.Dot(q.N) > .3f ? q.Sm : q.N, lay, q.R); continue; }
                foreach (var p0 in parts) // 有洞的墙：正面、背面（屋里的粉刷）、四边
                {
                    if (Clip(p0, cut) is not { } p) continue;
                    Put(a, p, q.N, lay, q.R); a.Snow = 0; var P = new Vector3[p.Length]; for (int i = 0; i < p.Length; i++) P[i] = p[p.Length - 1 - i].P - q.N * T; a.Face("plaster", P, wc, [.92f, .92f, .96f, .96f, .95f, .95f], 0, 236); for (int i = 0; i < p.Length; i++) { int e = (i + 1) % p.Length; bool sill = (p[e].P - p[i].P).Normalized().Cross(q.N).Y > .9f; a.Face(sill ? "plank" : "plaster", [p[i].P, p[i].P - q.N * T, p[e].P - q.N * T, p[e].P], sill ? V3(.15f, .105f, .066f) : wc, [1, .8f, .8f, 1]); } a.Snow = 32;
                }
            }
            a.At(V3(H.X, 0, H.Z), H.A); a.Snow = 0; foreach (var b0 in inner)
            {
                var b = b0; if (peel) { float lo = b.C.Y - b.H.Y; if (b.Pitch == 0 ? lo > cut - .1f : b.C.Y > cut) continue; if (b.Pitch == 0 && b.Kind != BxK.Ground && b.C.Y + b.H.Y > cut) { b.H.Y = (cut - lo) / 2; b.C.Y = lo + b.H.Y; } }
                string K(int i) => i < 0 ? "" : Skin.Keys[i]; if (b.Kind == BxK.Ground) { var o = b.C; var e = b.H; a.Face(K(b.Kt), [o + V3(-e.X, e.Y, e.Z), o + e, o + V3(e.X, e.Y, -e.Z), o + V3(-e.X, e.Y, -e.Z)], b.Ct, [.94f, .94f, .94f, .94f], 0, 236); continue; }
                if (b.Pitch != 0) { var d = new Basis(Vector3.Right, b.Pitch) * V3(0, 0, b.H.Z); var e0 = b.C - d; var e1 = b.C + d; if (e0.Y > e1.Y) (e0, e1) = (e1, e0); if (e1.Y > cut) e1 = e0.Lerp(e1, (cut - e0.Y) / (e1.Y - e0.Y)); a.Beam(K(b.Ks), e0, e1, b.H.X * 2, b.H.Y * 2, b.Cs, .8f); continue; }
                int n0 = a.V.Count; a.Box(K(b.Ks), b.C.X, b.C.Y - b.H.Y, b.C.Z, b.H.X * 2, b.H.Y * 2, b.H.Z * 2, b.Cs, .94f, false, 0, 236, false); var c = b.C; var h_ = b.H; float up = h_.Y; Span<float> A = [.94f, .94f, .94f, .94f];
                a.Face(K(b.Kt), [c + V3(-h_.X, up, h_.Z), c + V3(h_.X, up, h_.Z), c + V3(h_.X, up, -h_.Z), c + V3(-h_.X, up, -h_.Z)], b.Ct, A, 0, 236); a.Face(K(b.Kb), [c + V3(-h_.X, -up, -h_.Z), c + V3(h_.X, -up, -h_.Z), c + V3(h_.X, -up, h_.Z), c + V3(-h_.X, -up, h_.Z)], b.Cb, A, 0, 236);
            }
            return (a, g);
        }
        // 没有门窗的外墙本来只是一层皮，剖开时补上厚度：竖着的、够大、贴着房子外沿
        static bool Outer(House H, Poly q, float T)
        {
            if (q.K < 0 || MathF.Abs(q.N.Y) > .2f) return false; float y0 = 1e9f, y1 = -1e9f, w = 0, a = 0, b = 0; var u = new Vector3(q.N.Z, 0, -q.N.X); float u0 = 1e9f, u1 = -1e9f; foreach (var v in q.V) { y0 = MathF.Min(y0, v.P.Y); y1 = MathF.Max(y1, v.P.Y); float k = v.P.Dot(u); u0 = MathF.Min(u0, k); u1 = MathF.Max(u1, k); H.Local(v.P.X, v.P.Z, out float x, out float z); a = MathF.Max(a, MathF.Abs(MathF.Abs(x) - H.W / 2)); b = MathF.Max(b, MathF.Abs(MathF.Abs(z) - H.D / 2)); }
            w = u1 - u0; return w > .8f && y1 - y0 > 1.6f && MathF.Min(a, b) < T + .1f;
        }
    }
}
