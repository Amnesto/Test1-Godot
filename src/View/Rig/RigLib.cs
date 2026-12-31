using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 模型库：钥匙是 v/车型/国别、g/炮、a/飞机、x/打断的飞机、s/弹、h/舱门机枪、o/旧炮和前车（兵种包）、p/小零件/国别。可以多线程要
public static class RigLib
{
    static readonly ConcurrentDictionary<string, Lazy<RigModel>> _m = new(); static readonly ConcurrentDictionary<string, Lazy<Pak>> _pk = new(); static JsonElement _tb; static readonly object _lk = new();
    static readonly List<Rid> _mats = []; static Rid _bones;
    public static JsonElement Tables { get { lock (_lk) { if (_tb.ValueKind == JsonValueKind.Undefined) _tb = JsonDocument.Parse(File.ReadAllBytes(Assets.D("proc/tables.json"))).RootElement; return _tb; } } }
    public static bool Has(string file) => File.Exists(Assets.D($"proc/{file}.prc"));
    static Pak Pk(string file) => _pk.GetOrAdd(file, f => new Lazy<Pak>(() => Pak.Read(File.ReadAllBytes(Assets.D($"proc/{f}.prc"))))).Value;
    public static JsonElement Info(string file) => Pk(file).Json;

    public static RigModel Get(string key)
    {
        return _m.GetOrAdd(key, k => new Lazy<RigModel>(() =>
        {
            var p = k.Split('/'); var m = p[0] switch { "v" => Veh(p[1], p[2]), "g" => Gun(p[1]), "a" => Air(p[1], false), "x" => Air(p[1], true), "s" => Shell(p[1], "shell"), "h" => Shell(p[1], "air_dg"), "o" => Old(p[1]), "p" => Bit(p[1], p[2]), _ => throw new ArgumentException("没有这类模型 " + k) }; m.Key = k; Finish(m); return m;
        })).Value;
    }
    public static bool Ready(string key) => _m.TryGetValue(key, out var l) && l.IsValueCreated;
    // 两份画面会同时在（换画质、菜单背后那一仗还没卸完新的已经在读）：数着几家在用，最后一家走了才放
    static int _use; static readonly object _uk = new();
    public static void Open() { lock (_uk) _use++; }
    public static void Close() { lock (_uk) { _use = Math.Max(0, _use - 1); if (_use > 0) return; foreach (var l in _m.Values) if (l.IsValueCreated) l.Value.Free(); _m.Clear(); _pk.Clear(); lock (_lk) { _mats.Clear(); _bones = default; } } }

    // ---------- 每件的五档网格 ----------
    sealed class Parts(Pak pk, float k, bool air = false)
    {
        readonly RMesh[] _all = RMesh.Split(pk.Get("M")); readonly Dictionary<(string, int), RigMesh.Soup> _s = []; readonly Dictionary<(string, int), int> _ix = pk.Json.GetProperty("parts").EnumerateArray().ToDictionary(e => (e.GetProperty("k").GetString(), e.GetProperty("q").GetInt32()), e => e.GetProperty("m").GetInt32());
        public bool Has(string p) => _ix.ContainsKey((p, 0)) || _ix.ContainsKey((p, 1));
        public RigMesh.Soup Get(string p, int l)
        {
            if (_s.TryGetValue((p, l), out var s)) return s;
            if (l < 2) { if (!_ix.TryGetValue((p, l), out int i) && !_ix.TryGetValue((p, 1 - l), out i)) throw new Exception("数据包里没有这件 " + p); s = RigMesh.Read(_all[i]); }
            else
            {
                // 误差（米）：中远 1.2 厘米、远 4 厘米、很远 13 厘米；大飞机按个头放大
                bool trk = p.Contains("/trk"), gun = p.EndsWith("/gun") || p.Contains("/gun/") || p == "tube", whl = p.Contains("/whl") || p.StartsWith("w1") || p.StartsWith("w2"); var b = Get(p, l - 1);
                if (trk && l > 2) { s = Decim.Band(Get(p, 1), l == 3 ? 14 : 8); if (s.Tris == 0) s = b; }
                else { float e = l switch { 2 => .012f, 3 => .040f, _ => air ? .06f : .13f } * k; if (gun || whl) e *= .4f; s = Decim.Run(b, e, trk || p.Contains("/tb") ? 0 : gun || whl ? e * 2 : e * 3.2f, Math.Max(l == 4 ? air ? 260 : 60 : air ? 600 : 200, b.Tris * (l == 2 ? 40 : 30) / 100)); }
            }
            return _s[(p, l)] = s;
        }
    }
    static void Build(RigModel m, Parts P, List<(string part, Func<Vector3, int> pick, Color? camo, byte mud)> L, int first = 0)
    {
        for (int l = 0; l < RigModel.NL; l++) { var o = m.Cpu[l] = new RigMesh.Soup(); foreach (var (p, pick, c, mud) in L) RigMesh.Append(o, P.Get(p, Math.Max(l, first)), pick, c, mud); if (l < 2) RigMesh.Stick(o); }
    }
    static Color Hex(string s) => new Color(s).SrgbToLinear();
    static Color? CamoA(JsonElement c) => c.ValueKind == JsonValueKind.Object && c.TryGetProperty("a", out var a) && c.TryGetProperty("k", out var k) && k.GetSingle() < 1.5f && k.GetSingle() > 0 ? Hex(a.GetString()) : null;
    static Func<Vector3, int> To(int b) => _ => b;
    static byte Mud(float f) => (byte)Math.Clamp(f * 200, 0, 255);

    // ---------- 坦克、装甲车 ----------
    static readonly Dictionary<string, int[]> OnTur = new() { ["ft"] = [0], ["ftm"] = [0], ["lan"] = [0, 0], ["aus"] = [0, 1] }; // 一战的车哪件武器在哪座炮塔
    static RigModel Veh(string key, string nat)
    {
        var pk = Pk("veh_" + key); var js = pk.Json; var rig = js.GetProperty("rig"); if (!rig.TryGetProperty(nat, out var r)) { var f = rig.EnumerateObject().First(e => !e.Name.Contains('|')); if (f.Name.Length > 2 && nat.Length > 2 || rig.EnumerateObject().Count(e => !e.Name.Contains('|')) > 1) GD.PushWarning($"{key} 没有 {nat} 的涂装，用 {f.Name}"); r = f.Value; nat = f.Name; }
        var m = new RigModel { Json = js, Step = 1 }; var camo = js.GetProperty("camo"); var P = new Parts(pk, 1); var B = new List<RBone>(); var L = new List<(string, Func<Vector3, int>, Color?, byte)>(); var pos = r.GetProperty("parts").EnumerateArray().Select(e => (k: e[0].GetString(), m: M34.From(e[1]), mud: e[3].GetSingle())).ToList();
        if (rig.TryGetProperty(nat + "|b", out var br)) foreach (var e in br.GetProperty("parts").EnumerateArray()) { var k = e[0].GetString(); if (k.Contains("/tbl") || k.Contains("/tbr")) pos.Add((k, M34.From(e[1]), 1)); }
        bool v2 = js.TryGetProperty("V2", out var V); if (v2) m.V2 = V; var lay = new List<(int i, bool tu)>(); if (v2) { int n = 0; foreach (var e in V.GetProperty("lay").EnumerateArray()) { if (e[1][1].GetSingle() >= -5) lay.Add((n, e[2].GetInt32() != 0)); n++; } }
        JsonElement T = default; bool trk = v2 && V.TryGetProperty("T", out T) && T.ValueKind == JsonValueKind.Object; if (trk) m.Step = T.TryGetProperty("st", out var st) && st.ValueKind == JsonValueKind.Number && st.GetSingle() > 0 ? st.GetSingle() : .15f; else if (!v2) m.Step = key switch { "ft" or "ftm" => .21f, "sch" => .20f, "a7v" => .25f, _ => .19f }; m.PlateSign = -1;
        int gi = 0, ti = 0, ax = 0; var turs = new List<M34>(); JsonElement cm = default;
        foreach (var (k, M, mud) in pos)
        {
            var q = k.Split('/'); string p = q[0] is "mg" or "mgh" or "mgm" or "g57" or "g57a" or "g37" or "g75" ? "gun" : q[0] is "w1" or "w2" ? "whl" : q.Length > 1 ? q[1] : k; Color? ca = null; if (camo.TryGetProperty(k, out var cj)) { ca = CamoA(cj); if (cj.TryGetProperty("k", out var ck) && ck.GetSingle() > 0 && cm.ValueKind == JsonValueKind.Undefined) cm = cj; }
            int b0 = B.Count; switch (p)
            {
                case "hull" or "rl": if (p == "hull") B.Add(new RBone { K = Bone.Hull, Rest = M, Loc = M }); else b0 = 0; L.Add((k, To(p == "hull" ? b0 : 0), ca, Mud(mud))); break;
                case "trk": B.Add(new RBone { K = Bone.TrackL, Side = 1, Rest = M, Loc = M }); B.Add(new RBone { K = Bone.TrackR, Side = -1, Rest = M, Loc = M }); L.Add((k, c => c.X > 0 ? b0 : b0 + 1, ca, Mud(mud))); break;
                case "tbl" or "tbr": B.Add(new RBone { K = p == "tbl" ? Bone.BrokenL : Bone.BrokenR, Side = (sbyte)(p == "tbl" ? 1 : -1), Rest = M, Loc = M }); L.Add((k, To(b0), ca, Mud(mud))); break;
                case "rw" or "rx" or "sp" or "id": { float rad = p == "sp" ? T.GetProperty("sp")[2].GetSingle() : p == "id" ? T.GetProperty("id")[2].GetSingle() : T.GetProperty("rr").GetSingle(); for (int s = 1; s >= -1; s -= 2) B.Add(new RBone { K = Bone.Axle, Side = (sbyte)s, I = (byte)ax, Rest = M, Loc = M, R = rad }); ax++; L.Add((k, c => c.X > 0 ? b0 : b0 + 1, ca, Mud(mud))); break; }
                case "tur": B.Add(new RBone { K = Bone.Tur, I = (byte)ti++, Rest = M, Loc = M }); turs.Add(M); L.Add((k, To(b0), ca, Mud(mud))); break;
                case "gun" or "gun2": { int i = gi, on = -1; if (v2) { if (gi < lay.Count) { i = lay[gi].i; on = lay[gi].tu && turs.Count > 0 ? 0 : -1; } } else if (OnTur.TryGetValue(key, out var ot) && gi < ot.Length) on = ot[gi]; gi++; B.Add(new RBone { K = Bone.Gun, I = (byte)i, On = (sbyte)on, Rest = M, Loc = on >= 0 ? turs[on].Inv() * M : M }); L.Add((k, To(b0), ca, Mud(mud))); break; }
                case "whl": { int i = q.Length > 3 ? int.Parse(q[3]) : q[0] == "w2" ? 1 : 0; B.Add(new RBone { K = Bone.Tyre, Side = (sbyte)(M.Ox > 0 ? 1 : -1), I = (byte)i, Rest = M, Loc = M, R = v2 ? V.GetProperty("wh")[i][2].GetSingle() : .44f }); L.Add((k, To(b0), ca, Mud(mud))); break; }
                default: throw new Exception("不认识的车辆部件 " + k);
            }
        }
        m.Bones = B.ToArray(); m.Camo = cm; Build(m, P, L); return m;
    }

    // ---------- 1914 年以后的炮、机枪、迫击炮 ----------
    static RigModel Gun(string key)
    {
        var pk = Pk("gun_" + key); var m = new RigModel { Json = pk.Json }; var P = new Parts(pk, .6f); if (key == "crate") { m.Bones = [new RBone { K = Bone.Base, Rest = M34.Id, Loc = M34.Id }]; Build(m, P, [("crate", To(0), null, 120)]); return m; }
        var me = pk.Json.GetProperty("meta"); var pv = me.GetProperty("pv"); var pm = M34.At(pv[0].GetSingle(), pv[1].GetSingle(), pv[2].GetSingle()); var B = new List<RBone>(); var L = new List<(string, Func<Vector3, int>, Color?, byte)>(); var ps = me.GetProperty("parts").EnumerateArray().Select(e => e.GetString()).ToArray();
        void Add(string p, Bone k, M34 r, float mud) { int b = B.Count; B.Add(new RBone { K = k, Rest = r, Loc = r, Side = (sbyte)(r.Ox > 0 ? 1 : -1), R = me.TryGetProperty("wr", out var wr) ? wr.GetSingle() : .5f }); L.Add((p, To(b), null, Mud(mud))); }
        Add("base", Bone.Base, M34.Id, .8f); if (ps.Contains("bcl")) Add("bcl", Bone.Closed, M34.Id, .8f); if (ps.Contains("bog")) Add("bog", Bone.Bog, M34.Id, .8f); Add("top", Bone.Top, pm, .25f); if (ps.Contains("tube")) Add("tube", Bone.Tube, pm, .25f);
        if (me.TryGetProperty("wheels", out var wh) && ps.Contains("wh")) foreach (var w in wh.EnumerateArray()) Add("wh", Bone.Wheel, M34.At(w[0].GetSingle(), w[1].GetSingle(), w[2].GetSingle()), .8f);
        m.Bones = B.ToArray(); Build(m, P, L); return m;
    }

    // ---------- 1914 年以前的炮和前车：兵种包里两根骨头的网格，颜色是 sRGB，没有贴图。按颜色认出铜、铁、上漆的木头 ----------
    static RigModel Old(string key)
    {
        var u = UnitFile.Read(File.ReadAllBytes(Assets.D($"units/{key}.u"))); bool lim = key.StartsWith("lm_"); float ax = u.Set == "lim" ? .56f : .74f; var m = new RigModel { Json = u.Meta, Bones = [new RBone { K = Bone.Base, Rest = M34.Id, Loc = M34.Id }, new RBone { K = Bone.Wheel, Rest = M34.At(0, ax, 0), Loc = M34.At(0, ax, 0), R = ax }] };
        RigMesh.Soup Conv(string n)
        {
            var t = u.Tiers[n]; var r = new RMesh { Verts = t.Verts, NX = 8, NB = 4, Min = t.Min, Ext = t.Ext, P = t.P, N = new ushort[t.Verts * 2], X = new ushort[t.Verts * 8], B = new byte[t.Verts * 4], I = t.I }; ushort none = BitConverter.HalfToUInt16Bits((Half)(-1f)); var bo = new byte[t.Verts];
            for (int i = 0; i < t.Verts; i++)
            {
                var (x, y, z) = MeshTier.UnOct(t.N[i * 2], t.N[i * 2 + 1], MeshCodec.NB); (r.N[i * 2], r.N[i * 2 + 1]) = MeshTier.Oct(x, y, z, 10); r.X[i * 8 + 2] = none; var c = new Color(t.C[i * 4] / 255f, t.C[i * 4 + 1] / 255f, t.C[i * 4 + 2] / 255f); float mx = MathF.Max(c.R, MathF.Max(c.G, c.B)), mn = MathF.Min(c.R, MathF.Min(c.G, c.B));
                int mat = c.R > .36f && c.B < c.R * .48f && c.G > c.R * .6f ? 23 : mx < .20f || mx - mn < .035f && mx < .30f ? 1 : c.R > c.G * 1.22f && c.R > c.B * 1.5f ? 3 : 22; c = c.SrgbToLinear(); if (mat == 3) c *= 1.28f; else if (mat == 1) c *= 1.5f; for (int k = 0; k < 3; k++) r.B[i * 4 + k] = (byte)MathF.Min(255, MathF.Round(MathF.Sqrt(c[k]) * 255)); r.B[i * 4 + 3] = (byte)mat; bo[i] = t.J[i * 4];
            }
            // 轮子的顶点换到以轮轴为原点；一个三角形按第一个角的骨头走
            var s = RigMesh.Read(r); var V = CollectionsMarshal.AsSpan(s.V); for (int i = 0; i < V.Length; i++) { V[i].B = (uint)bo[i] | 160u << 16; if (bo[i] == 1) V[i].P.Y -= ax; } return s;
        }
        // 简化要按骨头分开做，否则两套坐标会混
        RigMesh.Soup Less(RigMesh.Soup s, float e, float cull, int cap) { var o = new RigMesh.Soup(); for (uint b = 0; b < 2; b++) { var a = new RigMesh.Soup(); var map = new Dictionary<int, int>(); foreach (int i in s.I) { if ((s.V[i].B & 255) != b) continue; if (!map.TryGetValue(i, out int q)) { q = a.V.Count; map[i] = q; a.V.Add(s.V[i]); } a.I.Add(q); } var d = Decim.Run(a, e, cull, cap); int n0 = o.V.Count; o.V.AddRange(d.V); foreach (int i in d.I) o.I.Add(n0 + i); } return o; }
        // 包里最远两档的颜色是平均过的，铁箍不见了：照近一档最近的顶点重新上色
        RigMesh.Soup Tint(RigMesh.Soup s, RigMesh.Soup by) { var V = CollectionsMarshal.AsSpan(s.V); var W = CollectionsMarshal.AsSpan(by.V); for (int i = 0; i < V.Length; i++) { float bd = 1e9f; int bi = -1; for (int j = 0; j < W.Length; j++) { if (((V[i].B ^ W[j].B) & 255) != 0) continue; float d = V[i].P.DistanceSquaredTo(W[j].P); if (d < bd) { bd = d; bi = j; } } if (bi >= 0) V[i].C = W[bi].C; } return s; }
        var k0 = u.Tiers.ContainsKey("k1") ? Conv("k1") : Conv("k0"); m.Cpu[0] = k0; m.Cpu[1] = Less(k0, .004f, .012f, 4500); m.Cpu[2] = Less(m.Cpu[1], .012f, .04f, 900); m.Cpu[3] = Tint(Conv("l2"), m.Cpu[2]); m.Cpu[4] = Tint(Conv("l3"), m.Cpu[2]); return m;
    }

    // ---------- 飞机、直升机 ----------
    static RigModel Air(string key, bool cut)
    {
        // 改型可共用机体包。包内旋翼、舱门和起落架均以模型名开头，型号仍决定性能与尺寸。
        var d = GameDb.Get.Air.GetValueOrDefault(key);
        string model = d?.Model ?? key;
        var pk = Pk("air_" + model); var js = pk.Json; var m = new RigModel { Json = js, Cloth = true }; float span = d != null ? MathF.Max(d.Span, d.Len) : 12; var P = new Parts(pk, Math.Clamp(span / 12, .7f, 3), true); var B = new List<RBone>(); var L = new List<(string, Func<Vector3, int>, Color?, byte)>(); var cj = js.GetProperty("camo"); var ca = CamoA(cj); if (cj.TryGetProperty("k", out _)) m.Camo = cj;
        // 原版把 F-4 的发动机舱整个涂成肚皮的白色；真机只有朝下的一面是浅色
        if (key == "f4" && ca is { } top) for (int l = 0; l < 2; l++) { uint q = 0; for (int k = 0; k < 3; k++) q |= (uint)MathF.Round(MathF.Sqrt(top[k]) * 255) << (k * 8); foreach (ref var v in CollectionsMarshal.AsSpan(P.Get(cut ? "core" : "body", l).V)) if (RigMesh.Mat(v.C) == 0 && (v.C & 255) > 180 && MathF.Abs(v.P.X) is > .45f and < 1.4f && v.P.Z is > -4.9f and < 1.5f && v.P.Y > -.75f && v.N.Y > -.45f) v.C = q; }
        void Add(string p, Bone k, M34 r, int i = 0, float R = 0, int side = 0, Color? c = null) { int b = B.Count; B.Add(new RBone { K = k, I = (byte)i, Side = (sbyte)side, Rest = r, Loc = r, R = R }); L.Add((p, To(b), c, 0)); }
        if (cut) { if (!P.Has("core")) throw new Exception(key + " 没有断开的模型"); Add("core", Bone.Body, M34.Id, c: ca); foreach (var (p, k) in new[] { ("cut1", Bone.WingL), ("cut2", Bone.WingR), ("cut4", Bone.Tail) }) if (P.Has(p)) Add(p, k, M34.Id, c: ca); }
        else Add("body", Bone.Body, M34.Id, c: ca);
        int n = 0; if (js.TryGetProperty("props", out var pr)) foreach (var q in pr.EnumerateArray()) { if (P.Has("prop")) Add("prop", Bone.Prop, M34.At(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle()), n, q[3].GetSingle()); n++; }
        if (P.Has("prop")) { uint hit = 0; var V = P.Get("prop", 1).V; float R = V.Max(v => new Vector2(v.P.X, v.P.Y).Length()); foreach (var v in V) if (new Vector2(v.P.X, v.P.Y).Length() > R * .8f) hit |= 1u << (int)((MathF.Atan2(v.P.Y, v.P.X) / MathF.Tau + 1) * 32) % 32; m.Blades = (byte)Math.Clamp(System.Numerics.BitOperations.PopCount(hit & ~(hit << 1 | hit >> 31)), 2, 6); } // 数一数桨尖有几处，转起来的圆盘按这个画
        if (js.TryGetProperty("rot", out var ro))
        {
            n = 0; foreach (var q in ro.EnumerateArray()) { bool tl = q.GetArrayLength() > 9 && q[9].ValueKind == JsonValueKind.Number && q[9].GetSingle() != 0; Add($"{model}@{q[0].GetString()}/body", Bone.Rotor, M34.Pose(q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), 0, 0, q.GetArrayLength() > 10 ? q[10].GetSingle() : 0), n++, q[4].GetSingle(), tl ? 1 : 0); }
            if (js.TryGetProperty("rmp", out var rm)) { if (rm.TryGetProperty("cl", out _)) { float x = rm.GetProperty("x").GetSingle(), z = rm.GetProperty("z").GetSingle(); Add(model + "@l/body", Bone.ClamL, M34.At(x, 0, z), c: ca); Add(model + "@q/body", Bone.ClamR, M34.At(-x, 0, z), c: ca); } else { var p = rm.GetProperty("p"); Add(model + "@r/body", Bone.Ramp, M34.Pose(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle(), 0, rm.GetProperty("up").GetSingle()), c: ca); } }
            if (P.Has(model + "@g/body")) Add(model + "@g/body", Bone.Gear, M34.Id);
        }
        m.Bones = B.ToArray(); Build(m, P, L, cut ? 1 : 0); return m;
    }
    static RigModel Shell(string key, string file) { var m = new RigModel { Bones = [new RBone { K = Bone.Base, Rest = M34.Id, Loc = M34.Id }] }; var pk = Pk(file); var P = new Parts(pk, .25f); if (!P.Has(key)) throw new Exception("没有这种弹 " + key); Build(m, P, [(key, To(0), null, 0)]); return m; }
    static HashSet<string> _shells; public static bool IsShell(string k) { lock (_lk) _shells ??= Pk("shell").Json.GetProperty("parts").EnumerateArray().Select(e => e.GetProperty("k").GetString()).ToHashSet(); return k != null && _shells.Contains(k); }

    // ---------- 现做的小零件：开着的圆舱盖、对开的方舱盖、炮塔座圈 ----------
    static RigModel Bit(string kind, string nat)
    {
        var s = new RigMesh.Soup(); Color paint = nat != "" && Tables.GetProperty("COL2").TryGetProperty(nat, out var c) ? Hex(c.GetString()) : Hex("#5a5338"); ushort H(float f) => BitConverter.HalfToUInt16Bits((Half)f); ulong none = (ulong)H(-1) << 32;
        uint Col(Color q, int mat) => (uint)(MathF.Sqrt(q.R) * 255) | (uint)(MathF.Sqrt(q.G) * 255) << 8 | (uint)(MathF.Sqrt(q.B) * 255) << 16 | (uint)mat << 24; uint dark = Col(new Color(.002f, .002f, .002f), 10), pc = Col(paint, 0), iron = Col(Hex("#4a3a2c"), 11);
        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 n, uint q) { int k = s.V.Count; foreach (var p in new[] { a, b, d }) s.V.Add(new RV { P = p, N = n, C = q, U = none, B = 0xff0000 }); if ((b - a).Cross(d - a).Dot(n) > 0) s.I.AddRange([k, k + 2, k + 1]); else s.I.AddRange([k, k + 1, k + 2]); }
        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 n, uint q) { Tri(a, b, d, n, q); Tri(a, d, e, n, q); }
        void Disc(M34 m, float r, float y, float up, uint q, int n) { var c0 = m.Pt(0, y, 0); var nn = m.Vec(new Vector3(0, up, 0)); for (int i = 0; i < n; i++) { float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n; Tri(c0, m.Pt(MathF.Cos(a) * r, y, MathF.Sin(a) * r), m.Pt(MathF.Cos(b) * r, y, MathF.Sin(b) * r), nn, q); } }
        void Wall(M34 m, float r0, float y0, float r1, float y1, uint q, int n) { for (int i = 0; i < n; i++) { float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n, e = (a + b) / 2; Quad(m.Pt(MathF.Cos(a) * r0, y0, MathF.Sin(a) * r0), m.Pt(MathF.Cos(b) * r0, y0, MathF.Sin(b) * r0), m.Pt(MathF.Cos(b) * r1, y1, MathF.Sin(b) * r1), m.Pt(MathF.Cos(a) * r1, y1, MathF.Sin(a) * r1), m.Vec(new Vector3(MathF.Cos(e) * (y1 - y0), r0 - r1, MathF.Sin(e) * (y1 - y0)).Normalized()), q); } }
        if (kind == "hch") { Disc(M34.Id, 1, .004f, 1, dark, 20); var m = M34.Pose(0, .02f, -1.02f, 0, 1.75f) * M34.At(0, 0, -1); Disc(m, .98f, 0, -1, pc, 18); Wall(m, .98f, 0, .95f, .07f, pc, 18); Wall(m, .95f, .07f, .5f, .10f, pc, 18); Disc(m, .5f, .10f, 1, pc, 18); }
        else if (kind == "hcq") { Quad(new(-1, .004f, -1), new(-1, .004f, 1), new(1, .004f, 1), new(1, .004f, -1), Vector3.Up, dark); for (int k = -1; k <= 1; k += 2) { var m = M34.Pose(k * 1.02f, .02f, 0, 0, 0, k * 1.25f) * M34.At(k * .48f, .03f, 0); foreach (float y in new[] { -.025f, .025f }) Quad(m.Pt(-.47f, y, -.95f), m.Pt(.47f, y, -.95f), m.Pt(.47f, y, .95f), m.Pt(-.47f, y, .95f), m.Vec(new Vector3(0, MathF.Sign(y), 0)), pc); foreach (float z in new[] { -.95f, .95f }) Quad(m.Pt(-.47f, -.025f, z), m.Pt(.47f, -.025f, z), m.Pt(.47f, .025f, z), m.Pt(-.47f, .025f, z), m.Vec(new Vector3(0, 0, MathF.Sign(z))), pc); foreach (float x in new[] { -.47f, .47f }) Quad(m.Pt(x, -.025f, -.95f), m.Pt(x, .025f, -.95f), m.Pt(x, .025f, .95f), m.Pt(x, -.025f, .95f), m.Vec(new Vector3(MathF.Sign(x), 0, 0)), pc); } }
        else { Disc(M34.Id, 1, .012f, 1, dark, 26); Wall(M34.Id, 1.10f, 0, 1.08f, .035f, iron, 26); Wall(M34.Id, 1.08f, .035f, 1, .035f, iron, 26); }
        var o = new RigModel { Bones = [new RBone { K = Bone.Base, Rest = M34.Id, Loc = M34.Id }] }; for (int l = 0; l < RigModel.NL; l++) { var q = o.Cpu[l] = new RigMesh.Soup(); q.V.AddRange(s.V); q.I.AddRange(s.I); } return o;
    }

    // ---------- 上传、材质 ----------
    static void Finish(RigModel m)
    {
        (m.Lo, m.Hi) = RigMesh.Bound(m.Cpu[4].V.Count > 0 ? m.Cpu[1] : m.Cpu[0], m.Bones); m.R = MathF.Max(m.Hi.Length(), m.Lo.Length());
        var s = m.Cpu[1]; if (m.V2.ValueKind != JsonValueKind.Undefined || m.Bones[0].K == Bone.Hull || m.Bones[0].K == Bone.Body) { var a = new List<Vector3>(s.I.Count); var b = new List<byte>(s.Tris); for (int i = 0; i < s.I.Count; i += 3) { var v = s.V[s.I[i]]; if (RigMesh.IsBlend(v) || RigMesh.Mat(v.C) == 2) continue; for (int k = 0; k < 3; k++) a.Add(s.V[s.I[i + k]].P); b.Add((byte)v.B); } m.Solid = a.ToArray(); m.SolidB = b.ToArray(); }
        m.Lo2 = new Vector3[m.Bones.Length]; m.Hi2 = new Vector3[m.Bones.Length]; Array.Fill(m.Lo2, Vector3.One * 1e9f); Array.Fill(m.Hi2, Vector3.One * -1e9f); foreach (var v in s.V) { int b = (int)(v.B & 255); m.Lo2[b] = m.Lo2[b].Min(v.P); m.Hi2[b] = m.Hi2[b].Max(v.P); } m.Tip = new Vector3[m.Bones.Length]; var tn = new int[m.Bones.Length]; foreach (var v in s.V) { int b = (int)(v.B & 255); if (v.P.Z > m.Hi2[b].Z - .02f) { m.Tip[b] += v.P; tn[b]++; } } for (int b = 0; b < tn.Length; b++) if (tn[b] > 0) m.Tip[b] /= tn[b]; // 每根骨头自己的包围盒
        int tu = m.Find(Bone.Tur); if (tu >= 0) { m.TurR = MathF.Max(m.Hi2[tu].X, MathF.Max(-m.Lo2[tu].Z, m.Hi2[tu].Z)) * .95f; m.TurH = m.Hi2[tu].Y; }
        float ft = 9; for (int q = 0; q < m.Bones.Length; q++) if (m.Bones[q].K is Bone.TrackL or Bone.TrackR) ft = MathF.Min(ft, m.Lo2[q].Y + m.Bones[q].Rest.Oy); else if (m.Bones[q].K == Bone.Tyre) ft = MathF.Min(ft, m.Bones[q].Rest.Oy + MathF.Min(m.Lo2[q].Y, m.Lo2[q].Z)); m.Foot = ft < 9 ? ft : 0;
        for (int l = 0; l < RigModel.NL; l++) { (m.Mesh[l], m.Blend[l], m.Tris[l]) = RigMesh.Upload(m.Cpu[l], l >= 3); m.Cpu[l] = null; }
        m.MatNear = Material(m, "near"); m.MatFar = Material(m, "far"); m.MatBlend = Material(m, "blend");
    }
    static Shader Sh(string kind) => Assets.Code($"shader_type spatial;\n#define {kind.ToUpperInvariant()}\n#include \"res://shaders/rig.gdshaderinc\"\n");
    static Rid Material(RigModel m, string kind)
    {
        if (kind == "near" && m.Cloth) kind = "near_air"; var o = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(o, Sh(kind).GetRid()); void P(string n, Variant v) => RenderingServer.MaterialSetParam(o, n, v);
        lock (_lk) { P("nz", Assets.Noise.GetRid()); if (_bones.IsValid) P("bones", _bones); _mats.Add(o); }
        if (m.Camo.ValueKind == JsonValueKind.Object && m.Camo.TryGetProperty("k", out var k)) { float F(string n, float z) => m.Camo.TryGetProperty(n, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetSingle() : z; foreach (var n in new[] { "a", "b", "c" }) if (m.Camo.TryGetProperty(n, out var c) && c.ValueKind == JsonValueKind.String) { var q = Hex(c.GetString()); P("c" + n, new Vector3(q.R, q.G, q.B)); } P("cm", new Vector4(k.GetSingle(), F("s", .23f), F("e", 0), F("o", 0))); }
        return o;
    }
    public static void DropBones(Rid tex) { lock (_lk) if (_bones != tex) return; SetBones(default); } // 别人已经换上自己的了就不动
    public static void SetBones(Rid tex) { lock (_lk) { if (_bones == tex) return; _bones = tex; foreach (var m in _mats) RenderingServer.MaterialSetParam(m, "bones", tex); } }
}
