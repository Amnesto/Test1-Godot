using System;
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

public sealed partial class HousePart
{
    // 没打坏的房子：按 64 米一格拼成大网格，近处一档、远处一档。打坏的那一座在状态贴图里标成“藏起来”，由顶点着色器收成一个点
    sealed class Town
    {
        const float CS = 64; const int CN = 24;
        public sealed class Rec { public char K; public float X, Z; public int I; public List<int> P0 = [], P1 = []; public byte Hide, Soot, Dark; public bool Heap; public int House = -1, Fort = -1; }
        sealed class Chunk { public Rid Near, Far, IN, IF, Deb, ID; public Vector3 Lo = new(1e9f, 1e9f, 1e9f), Hi = new(-1e9f, -1e9f, -1e9f); public int Mode = -1; public readonly List<(bool far, bool wide, int part, int off, int[] tri)> Fr = []; public readonly List<(int part, int[] tri)> A = [], B = []; } // tri 为 null 表示整件
        readonly struct Row(JsonElement e) { public readonly int Rec = e[0].GetInt32(); public readonly float U = F(e[2]), V = F(e[3]), Du = F(e[4]), Dv = F(e[5]); static float F(JsonElement q) => q.ValueKind == JsonValueKind.Number ? q.GetSingle() : 0; }

        public RMesh[] M0, M1; Row[] _r0, _r1; public Rec[] Recs = []; public string[] Keys = []; readonly Dictionary<int, Chunk> _c = []; byte[] _st; Rid _sx, _sxr, _mat; int _sw, _sh; bool _dirty; Rid _sc; public long Tris0, Tris1, Verts; public JsonElement Js;
        public Aabb Box(Rec r) { var lo = V3(1e9f, 1e9f, 1e9f); var hi = -lo; foreach (int p in r.P0) { var m = M0[p]; lo = lo.Min(V3(m.Min[0], m.Min[1], m.Min[2])); hi = hi.Max(V3(m.Min[0] + m.Ext[0], m.Min[1] + m.Ext[1], m.Min[2] + m.Ext[2])); } return new Aabb(lo, hi - lo); }

        public static Pak Open(string land) => Pak.Read(File.ReadAllBytes(Path.ChangeExtension(land, ".view")));

        public void Read(Pak p, LandData land)
        {
            Js = p.Json; Keys = Js.GetProperty("keys").EnumerateArray().Select(e => e.GetString()).ToArray(); _r0 = Js.GetProperty("parts0").EnumerateArray().Select(e => new Row(e)).ToArray(); _r1 = Js.GetProperty("parts1").EnumerateArray().Select(e => new Row(e)).ToArray();
            Parallel.Invoke(() => M0 = RMesh.Split(p.Get("H0")), () => M1 = RMesh.Split(p.Get("H1")));
            Recs = Js.GetProperty("recs").EnumerateArray().Select((e, i) => new Rec { I = i, K = e[0].GetString()[0], X = e[1].GetSingle(), Z = e[2].GetSingle() }).ToArray();
            for (int i = 0; i < _r0.Length; i++) if (_r0[i].Rec >= 0) Recs[_r0[i].Rec].P0.Add(i); for (int i = 0; i < _r1.Length; i++) if (_r1[i].Rec >= 0) Recs[_r1[i].Rec].P1.Add(i);
            foreach (var h in land.Houses) if (h.Rec >= 0 && h.Rec < Recs.Length) { Recs[h.Rec].House = h.I; Recs[h.Rec].Heap = h.K is "pile" or "shell" || h.Ruined; } foreach (var f in land.Forts) { var r = Array.Find(Recs, q => q.K == 'f' && MathF.Abs(q.X - f.X) < .6f && MathF.Abs(q.Z - f.Z) < .6f); if (r != null) r.Fort = f.I; }
            foreach (var h in land.Houses) if (h.K == "windmill" && h.Rec >= 0 && h.Rec < Recs.Length) { foreach (int i in Recs[h.Rec].P0) Bald(M0[i], h); foreach (int i in Recs[h.Rec].P1) Bald(M1[i], h); }
        }
        // 风车的网格里自带一副不会转的翼和轴，和 Mills 转着的那副叠成八片：去掉。翼都在正面墙外（欧式 2.95 米、地中海式 3.4 米以外），轴在八米多高
        static void Bald(RMesh m, House h)
        {
            bool med = h.St is { } st && (st.Contains("med") || st.Contains("gre") || st.Contains("mx")); float zf = med ? 3.4f : 2.95f, yh = med ? 8.2f : 8.4f; var I = m.I; var o = new List<int>(I.Length);
            for (int t = 0; t + 2 < I.Length; t += 3) { bool sail = true, axle = true; for (int e = 0; e < 3; e++) { m.Pos(I[t + e], out float x, out float y, out float z); float a = x - h.X, b = z - h.Z, lx = h.C * a - h.S * b, lz = h.S * a + h.C * b; y -= h.By; sail &= lz > zf && y > .5f; axle &= MathF.Abs(lx) < .3f && MathF.Abs(y - yh) < .3f && lz > 1.6f; } if (sail || axle) continue; o.Add(I[t]); o.Add(I[t + 1]); o.Add(I[t + 2]); }
            m.I = [.. o];
        }

        static int Cell(float x, float z) => Math.Clamp((int)((x + CS * CN / 2) / CS), 0, CN - 1) * CN + Math.Clamp((int)((z + CS * CN / 2) / CS), 0, CN - 1);
        Chunk Get(int c) => _c.TryGetValue(c, out var v) ? v : _c[c] = new Chunk();

        // 后台：分格、拼网格、交给显卡
        public void Build(Skin skin, LandData land)
        {
            void Sort(Row[] R, RMesh[] M, bool near)
            {
                for (int i = 0; i < R.Length; i++)
                {
                    if (M[i].I.Length == 0) continue; if (R[i].Rec >= 0) { var r = Recs[R[i].Rec]; var c = Get(Cell(r.X, r.Z)); (near ? c.A : c.B).Add((i, null)); continue; }
                    // 栅栏、桥这些零碎一大片连在一件里：按三角形的中心分到各格
                    var m = M[i]; var D = new Dictionary<int, List<int>>(); for (int t = 0; t < m.I.Length; t += 3) { m.Pos(m.I[t], out float x0, out _, out float z0); m.Pos(m.I[t + 1], out float x1, out _, out float z1); m.Pos(m.I[t + 2], out float x2, out _, out float z2); int k = Cell((x0 + x1 + x2) / 3, (z0 + z1 + z2) / 3); if (!D.TryGetValue(k, out var l)) D[k] = l = []; l.Add(t); }
                    foreach (var (k, l) in D) { var c = Get(k); (near ? c.A : c.B).Add((i, l.ToArray())); }
                }
            }
            Sort(_r0, M0, true); Sort(_r1, M1, false); var all = _c.Values.ToArray();
            Parallel.For(0, all.Length * 2, i => { var c = all[i >> 1]; if ((i & 1) == 0) c.Near = Join(c, c.A, M0, _r0, skin, false); else c.Far = Join(c, c.B, M1, _r1, skin, true); }); Tris0 = M0.Sum(m => (long)m.Tris); Tris1 = M1.Sum(m => (long)m.Tris); Verts = M0.Sum(m => (long)m.Verts) + M1.Sum(m => (long)m.Verts);
            _sw = 64; _sh = Math.Max(1, (Recs.Length + 63) / 64); _st = new byte[_sw * _sh * 4]; _sx = RenderingServer.Texture2DCreate(Image.CreateFromData(_sw, _sh, false, Image.Format.Rgba8, _st)); for (int i = 0; i < M1.Length; i++) if (_r1[i].Rec >= 0) M1[i] = null; Dress(skin, land);
        }

        Rid Join(Chunk c, List<(int part, int[] tri)> L, RMesh[] M, Row[] R, Skin skin, bool far)
        {
            if (L.Count == 0) return default; int nv = 0, ni = 0; Vector3 lo = V3(1e9f, 1e9f, 1e9f), hi = -lo; var maps = new int[L.Count][]; var from = new int[L.Count];
            for (int q = 0; q < L.Count; q++)
            {
                var (pi, tri) = L[q]; var m = M[pi]; from[q] = nv; if (tri == null) { nv += m.Verts; ni += m.I.Length; var a = V3(m.Min[0], m.Min[1], m.Min[2]); lo = lo.Min(a); hi = hi.Max(a + V3(m.Ext[0], m.Ext[1], m.Ext[2])); continue; }
                var map = maps[q] = new int[m.Verts]; Array.Fill(map, -1); foreach (int t in tri) for (int e = 0; e < 3; e++) { int v = m.I[t + e]; if (map[v] < 0) { map[v] = nv++; m.Pos(v, out float x, out float y, out float z); var P = V3(x, y, z); lo = lo.Min(P); hi = hi.Max(P); } } ni += tri.Length * 3; // 整件和零碎件混在一格里，各件的起点在这儿记好
            }
            var ext = (hi - lo).Max(V3(.01f, .01f, .01f)); lock (c) { c.Lo = c.Lo.Min(lo); c.Hi = c.Hi.Max(hi); }
            var vb = new byte[nv * 8]; var ab = new byte[nv * AttSize]; var I = new int[ni]; var Pp = MemoryMarshal.Cast<byte, ushort>(vb.AsSpan()); var A = MemoryMarshal.Cast<byte, Att>(ab.AsSpan()); int oi = 0; var K = V3(65535 / ext.X, 65535 / ext.Y, 65535 / ext.Z);
            for (int q = 0; q < L.Count; q++)
            {
                var (pi, tri) = L[q]; var m = M[pi]; var r = R[pi]; var map = maps[q]; int ov = from[q]; ushort id = r.Rec >= 0 ? (ushort)r.Rec : (ushort)65535; bool[] heap = r.Rec >= 0 && Recs[r.Rec].Heap ? Slopes(m) : null; float su = r.Du / 65535, sv = r.Dv / 65535; var gl = Panes(m);
                for (int v = 0; v < m.Verts; v++)
                {
                    int o = map == null ? ov + v : map[v]; if (o < 0) continue; m.Pos(v, out float x, out float y, out float z); Pp[o * 4] = (ushort)Math.Clamp((x - lo.X) * K.X + .5f, 0, 65535); Pp[o * 4 + 1] = (ushort)Math.Clamp((y - lo.Y) * K.Y + .5f, 0, 65535); Pp[o * 4 + 2] = (ushort)Math.Clamp((z - lo.Z) * K.Z + .5f, 0, 65535);
                    var (nx, ny, nz) = MeshTier.UnOct(m.N[v * 2], m.N[v * 2 + 1], 10); int b = v * 8; byte lay = m.B[b + 4] < Skin.Keys.Length ? skin.Layer[heap != null && heap[v] ? Stony : m.B[b + 4]] : Skin.None;
                    A[o] = new Att { C = BitConverter.ToUInt32(m.B, b), L = (byte)(lay | (m.B[b + 7] > 0 ? 32 : 0)), R = m.B[b + 5], I0 = (byte)id, I1 = (byte)(id >> 8), U = r.U + m.X[v * 2] * su, V = r.V + m.X[v * 2 + 1] * sv, Nx = Sn(nx), Ny = Sn(ny), Nz = Sn(nz), Tag = gl == null ? (sbyte)0 : gl[v] };
                }
                if (map == null) { for (int i = 0; i < m.I.Length; i++) I[oi++] = ov + m.I[i]; } else { lock (c) c.Fr.Add((far, nv > 65536, pi, oi, tri)); foreach (int t in tri) { I[oi++] = map[m.I[t]]; I[oi++] = map[m.I[t + 1]]; I[oi++] = map[m.I[t + 2]]; } }
            }
            var mesh = RenderingServer.MeshCreate(); Surf(mesh, lo, ext, vb, ab, Idx(I, nv), nv, ni); return mesh;
        }
        static readonly int Stony = Skin.K("stony");
        // 斜着的乱石面是瓦砾堆（平的是地板，竖的是墙）
        static bool[] Slopes(RMesh m)
        {
            var o = new bool[m.Verts]; for (int t = 0; t + 2 < m.I.Length; t += 3) { int a = m.I[t], b = m.I[t + 1], c = m.I[t + 2]; if (m.B[a * 8 + 4] != 0) continue; m.Pos(a, out float x0, out float y0, out float z0); m.Pos(b, out float x1, out float y1, out float z1); m.Pos(c, out float x2, out float y2, out float z2); var n = V3(x1 - x0, y1 - y0, z1 - z0).Cross(V3(x2 - x0, y2 - y0, z2 - z0)).Normalized(); if (n.Y is > .2f and < .985f) o[a] = o[b] = o[c] = true; }
            return o;
        }
        // 瓦砾堆：光一层皮不像样，上头半埋着碎砖、石块、断木
        void Dress(Skin skin, LandData land)
        {
            var by = Recs.Where(r => r.Heap && r.P0.Count > 0).GroupBy(r => Cell(r.X, r.Z)).ToArray(); Parallel.ForEach(by, G =>
            {
                var g = new Geo(skin); foreach (var r in G)
                {
                    g.Id = (ushort)r.I; Strew(g, Heaps(r), r.I, land.Houses[r.House].Mat.K == "brick" || land.Ww);
                }
                if (!g.Empty) _c[G.Key].Deb = g.Mesh();
            });
        }
        List<Poly> Heaps(Rec r)
        {
            var L = new List<Poly>(); foreach (int pi in r.P0) { var m = M0[pi]; for (int t = 0; t + 2 < m.I.Length; t += 3) { if (m.B[m.I[t] * 8 + 4] != 0) continue; var v = new PV[3]; for (int k = 0; k < 3; k++) { int i = m.I[t + k]; m.Pos(i, out float x, out float y, out float z); v[k] = new PV { P = V3(x, y, z), C = new Vector4(m.B[i * 8], m.B[i * 8 + 1], m.B[i * 8 + 2], 255) }; } var n = (v[1].P - v[0].P).Cross(v[2].P - v[0].P); float l = n.Length(); if (l < 1e-4f) continue; var p = new Poly { V = v, N = n / l, A = l / 2 }; if (Slope(p)) L.Add(p); } }
            return L;
        }
        public static bool Slope(Poly p) => p.K == 0 && p.N.Y > .2f && (p.N.Y < .985f || p.A < 1.6f);
        public static void Strew(Geo g, List<Poly> T, int seed, bool brick)
        {
            if (T.Count == 0) return; byte ly = g.Lay("stony"); Span<Vector3> q = stackalloc Vector3[8]; float A = T.Sum(p => p.A); int n = Math.Min(420, (int)(A * 8)); var R = new Rand((uint)(seed * 7919 + 13));
            for (int i = 0; i < n; i++)
            {
                float a = R.F() * A; int k = 0; while (k + 1 < T.Count && a > T[k].A) a -= T[k++].A; var P = T[k].V; int t = 1 + (int)(R.F() * (P.Length - 2)); float u = R.F(), v = R.F(); if (u + v > 1) { u = 1 - u; v = 1 - v; } var p = P[0].P + (P[t].P - P[0].P) * u + (P[t + 1].P - P[0].P) * v; var c = P[0].C / 255; var col = V3(c.X * c.X, c.Y * c.Y, c.Z * c.Z); float e = R.F(), yw = R.F() * 6.28f;
                if (e < .06f) { var d = V3(MathF.Cos(yw), .3f * R.F(), MathF.Sin(yw)) * (.35f + .7f * R.F()); g.Beam("plank", p - d, p + d, .06f + .08f * R.F(), .05f + .06f * R.F(), V3(.17f, .125f, .08f), .85f); continue; }
                bool b = brick && e > .55f; Lumpy(g, p, b ? .07f + .05f * R.F() : .06f + .26f * R.F() * R.F(), yw, R.S() * 1.2f, b ? V3(.30f, .13f, .085f) * (.6f + .7f * R.F()) : col * (.6f + .9f * R.F()), ly, i, q);
            }
        }
        // 每扇窗一个号，夜里整扇一起亮：连着的玻璃面归一扇
        static sbyte[] Panes(RMesh m)
        {
            static bool G(RMesh m, int v) => m.B[v * 8 + 4] >= 250 && m.B[v * 8 + 5] is > 51 and < 69; bool any = false; for (int v = 0; v < m.Verts && !any; v++) any = G(m, v); if (!any) return null; var o = new sbyte[m.Verts];
            for (int v = 0; v < m.Verts; v++) if (G(m, v)) { m.Pos(v, out float x, out float y, out float z); o[v] = 1; } // 先占位，下面按三角形算中心
            for (int t = 0; t + 2 < m.I.Length; t += 3) { int a = m.I[t]; if (o[a] == 0) continue; int e = t; float cx = 0, cy = 0, cz = 0; int n = 0; while (e + 2 < m.I.Length && m.I[e] == a) { for (int k = 0; k < 3; k++) { m.Pos(m.I[e + k], out float x, out float y, out float z); cx += x; cy += y; cz += z; n++; } e += 3; } float h = H2(MathF.Floor(cx / n / .55f), MathF.Floor(cy / n / 1.3f), MathF.Floor(cz / n / .55f)); var s = (sbyte)(2 + (int)(h * 124)); for (int q = t; q < e; q++) o[m.I[q]] = s; t = e - 3; }
            return o;
        }

        public void Show(Skin skin, Rid scenario)
        {
            _sc = scenario; _mat = skin.Mat(); RenderingServer.MaterialSetParam(_mat, "st", _sx); _sxr = RenderingServer.TextureGetRdTexture(_sx);
            foreach (var c in _c.Values) { if (c.Near.IsValid) c.IN = Put(c.Near); if (c.Far.IsValid) c.IF = Put(c.Far); if (c.Deb.IsValid) c.ID = Put(c.Deb); }
        }
        public void LitShare(float v) => RenderingServer.MaterialSetParam(_mat, "litw", v);
        Rid Put(Rid mesh) { var i = RenderingServer.InstanceCreate2(mesh, _sc); RenderingServer.InstanceGeometrySetMaterialOverride(i, _mat); RenderingServer.InstanceSetVisible(i, false); return i; }

        // 0 近网格自己投影 1 近网格上屏、远网格投影 2 只有远网格 3 远网格、不投影
        public void Frame(Stage s)
        {
            float near = 100 * s.Q.Detail * s.Fovk, own = 26 * s.Q.Detail, sh = s.Q.ShadowFar + 40; var e = s.Eye;
            foreach (var c in _c.Values)
            {
                var q = e.Clamp(c.Lo, c.Hi); float d = q.DistanceTo(e), k = c.Mode < 0 ? 1 : 1.05f; int m = d < own * (c.Mode == 0 ? k : 1) ? 0 : d < near * (c.Mode is 0 or 1 ? k : 1) ? 1 : d < sh ? 2 : 3; if (!c.Near.IsValid) m = Math.Max(m, 2); else if (!c.Far.IsValid) m = d < near * 2 ? 0 : 3; if (m == c.Mode) continue; c.Mode = m;
                if (c.IN.IsValid) { RenderingServer.InstanceSetVisible(c.IN, m < 2); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.IN, m == 0 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); }
                if (c.ID.IsValid) { RenderingServer.InstanceSetVisible(c.ID, m < 2); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.ID, m == 0 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); }
                if (c.IF.IsValid) { RenderingServer.InstanceSetVisible(c.IF, m > 0); RenderingServer.InstanceGeometrySetCastShadowsSetting(c.IF, m == 1 ? RenderingServer.ShadowCastingSetting.ShadowsOnly : m == 2 ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); }
            }
            if (_dirty) { _dirty = false; for (int i = 0; i < Recs.Length; i++) { var r = Recs[i]; _st[i * 4] = r.Hide; _st[i * 4 + 1] = r.Soot; _st[i * 4 + 2] = r.Dark; } RenderingServer.GetRenderingDevice().TextureUpdate(_sxr, 0, _st); }
        }
        public void Set(Rec r, bool hide, float soot, bool dark) { byte h = hide ? (byte)255 : (byte)0, s = (byte)Math.Clamp((int)(soot * 255), 0, 255), d = dark ? (byte)255 : (byte)0; if (r.Hide == h && Math.Abs(r.Soot - s) < 3 && r.Dark == d) return; r.Hide = h; r.Soot = s; r.Dark = d; _dirty = true; }

        // 矮墙、栅栏被轧开一段：把那儿的三角形缩成一点；四边形的两半一起去，板子才不会剩个尖
        public void Gap(float x, float z, float r)
        {
            foreach (var c in _c.Values)
            {
                if (x < c.Lo.X - r || x > c.Hi.X + r || z < c.Lo.Z - r || z > c.Hi.Z + r) continue; foreach (var (far, wide, pi, off, tri) in c.Fr)
                {
                    var m = (far ? M1 : M0)[pi]; int w = wide ? 12 : 6, a = -1; bool two = false, hit = false; for (int k = 0; k <= tri.Length; k++) { if (k == tri.Length) hit = false; else if (two) two = false; else { int t = tri[k], sh = 0; if (k + 1 < tri.Length && tri[k + 1] == t + 3) for (int e = 0; e < 3; e++) for (int q = 3; q < 6; q++) if (m.I[t + e] == m.I[t + q]) sh++; two = sh >= 2; int nv = two ? 6 : 3; float X = 0, Z = 0; for (int e = 0; e < nv; e++) { m.Pos(m.I[t + e], out float px, out _, out float pz); X += px / nv; Z += pz / nv; } hit = (X - x) * (X - x) + (Z - z) * (Z - z) < r * r; } if (hit) { if (a < 0) a = k; } else if (a >= 0) { RenderingServer.MeshSurfaceUpdateIndexRegion(far ? c.Far : c.Near, 0, (off / 3 + a) * w, new byte[(k - a) * w]); a = -1; } }
                }
            }
        }

        // 取出一座房子（近网格）的全部面：同一个扇形的三角形并回多边形
        public List<Poly> Polys(Rec r)
        {
            var o = new List<Poly>(); foreach (int pi in r.P0) o.AddRange(Polys(M0[pi], _r0[pi])); return o;
        }
        static IEnumerable<Poly> Polys(RMesh m, Row r)
        {
            float su = r.Du / 65535, sv = r.Dv / 65535; var L = new List<int>(16);
            PV G(int v) { m.Pos(v, out float x, out float y, out float z); return new PV { P = V3(x, y, z), U = new Vector2(r.U + m.X[v * 2] * su, r.V + m.X[v * 2 + 1] * sv), C = new Vector4(m.B[v * 8], m.B[v * 8 + 1], m.B[v * 8 + 2], m.B[v * 8 + 3]) }; }
            Vector3 Nr(int v) { var (x, y, z) = MeshTier.UnOct(m.N[v * 2], m.N[v * 2 + 1], 10); return V3(x, y, z); }
            for (int t = 0; t < m.I.Length;)
            {
                int a = m.I[t]; L.Clear(); L.Add(a); L.Add(m.I[t + 1]); L.Add(m.I[t + 2]); t += 3; int k = m.B[a * 8 + 4]; while (t < m.I.Length && m.I[t] == a && m.I[t + 1] == L[^1] && m.B[m.I[t + 2] * 8 + 4] == k) { L.Add(m.I[t + 2]); t += 3; }
                var p = new Poly { K = k < Skin.Keys.Length ? (sbyte)k : (sbyte)-1, R = m.B[a * 8 + 5], Snow = m.B[a * 8 + 7] > 0, Sm = Nr(a), V = new PV[L.Count] }; for (int i = 0; i < L.Count; i++) p.V[i] = G(L[i]); yield return p;
            }
        }

        public void Free()
        {
            foreach (var c in _c.Values) { foreach (var i in new[] { c.IN, c.IF, c.ID, c.Near, c.Far, c.Deb }) if (i.IsValid) RenderingServer.FreeRid(i); } _c.Clear(); if (_sx.IsValid) RenderingServer.FreeRid(_sx); M0 = M1 = null;
        }
    }

    // 切割用的顶点和多边形。C 是开方存的颜色 0..255 加遮蔽
    struct PV { public Vector3 P; public Vector2 U; public Vector4 C; }
    sealed class Poly { public sbyte K; public byte R; public bool Snow; public Vector3 Sm, N, T, B; public PV[] V; public float A, D, U0, U1, V0, V1; public string Cl; }
}
