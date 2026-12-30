using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 车上的弹痕：贴在哪根骨头上、骨头坐标里的位姿（z 朝外，已经带大小）、哪一种（0 弹孔 1 擦痕 2 麻点）
// Room：八个方向各能伸到哪（每个方向两位，0 几乎没有 3 整个），伸出板边的不画
public struct Scar { public int Bone; public M34 M; public byte Kind; public float Seed, Room; }

static class BitMesh
{
    public static Rid Make(Vector3[] p, int[] i) { var n = new Vector3[p.Length]; Array.Fill(n, Vector3.Back); var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = p; a[(int)Godot.Mesh.ArrayType.Normal] = n; a[(int)Godot.Mesh.ArrayType.Index] = i; var m = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(m, RenderingServer.PrimitiveType.Triangles, a); return m; }
    public static Rid Quad() => Make([new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)], [0, 2, 1, 0, 3, 2]);
    // 三棱细管，z 从 0 到 1
    public static Rid Tube(int n) { var p = new Vector3[(n + 1) * 3]; var q = new List<int>(); for (int i = 0; i <= n; i++) for (int j = 0; j < 3; j++) { float a = j * MathF.Tau / 3; p[i * 3 + j] = new Vector3(MathF.Cos(a), MathF.Sin(a), (float)i / n); } for (int i = 0; i < n; i++) for (int j = 0; j < 3; j++) { int a = i * 3 + j, b = i * 3 + (j + 1) % 3; q.AddRange([a, a + 3, b, b, a + 3, b + 3]); } return Make(p, q.ToArray()); }
    static readonly Dictionary<string, Shader> _sh = [];
    public static Rid Mat(string f) { if (!_sh.TryGetValue(f, out var s)) _sh[f] = s = ResourceLoader.Load<Shader>($"res://shaders/{f}.gdshader"); var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, s.GetRid()); return m; }
}

public sealed class Marks
{
    readonly Rid _m = BitMesh.Quad(), _mat = BitMesh.Mat("rig_mark"); readonly RBatch _b; public Marks(Rid sc) { _b = new RBatch(_m, _mat, sc, false, 1); } public void Begin() => _b.N = 0; public void Flush() => _b.Flush(); public void Free() { _b.Free(); RenderingServer.FreeRid(_m); RenderingServer.FreeRid(_mat); }
    public void Put(in M34 m, byte kind, float seed, float burn, float room) => _b.Add() = new RInst { M = m, X = kind, Y = seed, Z = burn, W = room };
}

// 套绳、挽具、拖索：两头的位置、垂多少（米）、多粗；s 是 0 皮的 1 麻绳
public sealed class Ropes
{
    readonly Rid _m = BitMesh.Tube(6), _mat = BitMesh.Mat("rig_rope"); readonly RBatch _b, _sh; public Ropes(Rid sc) { _b = new RBatch(_m, _mat, sc, false, 6); _sh = new RBatch(_m, _mat, sc, true, 6); } public void Begin() => _b.N = _sh.N = 0; public void Flush() { _b.Flush(); _sh.Flush(); } public void Free() { _b.Free(); _sh.Free(); RenderingServer.FreeRid(_m); RenderingServer.FreeRid(_mat); }
    public void Put(Vector3 a, Vector3 b, float sag, float r = .011f, float straw = 0, bool shadow = true) { var d = b - a; var q = new RInst { M = new M34 { Ox = a.X, Oy = a.Y, Oz = a.Z, Xx = d.X, Xy = d.Y, Xz = d.Z }, X = sag, Y = r, Z = straw }; _b.Add() = q; if (shadow) _sh.Add() = q; }
}

// 转起来的螺旋桨、旋翼：一张半透明的圆盘。kind 0 螺旋桨 1 旋翼
public sealed class Discs
{
    readonly Rid _m = BitMesh.Quad(), _mat = BitMesh.Mat("rig_disc"); readonly RBatch _b; public Discs(Rid sc) { _b = new RBatch(_m, _mat, sc, false, 11); } public void Begin() => _b.N = 0; public void Flush() => _b.Flush(); public void Free() { _b.Free(); RenderingServer.FreeRid(_m); RenderingServer.FreeRid(_mat); }
    public void Put(in M34 m, float r, float alpha, int blades, float spin, int kind) => _b.Add() = new RInst { M = m.Scaled(r), X = alpha, Y = blades, Z = spin, W = kind };
}

public sealed partial class RigPart
{
    readonly List<int> _nt = [];
    // 贴片的八个方向上，1/3、2/3、边缘处底下还有没有板
    float Room(Vector3[] S, Vector3 at, Vector3 n, Vector3 a, Vector3 b, float size)
    {
        int o = 0; for (int i = 0; i < 8; i++)
        {
            var (sn, cs) = MathF.SinCos(i * MathF.PI / 4); var d = (a * cs + b * sn) * size; int l = 0; for (int k = 1; k <= 3; k++)
            {
                var p = at + d * (k / 3f); bool ok = false; foreach (int t in _nt)
                {
                    var q = S[t]; var e1 = S[t + 1] - q; var e2 = S[t + 2] - q; var m = e1.Cross(e2); float dn = m.Dot(n), s = MathF.Abs(dn); if (s < m.Length() * .5f) continue; float h = m.Dot(q - p) / dn; if (MathF.Abs(h) > .035f) continue; var v = p + n * h - q;
                    float u = m.Dot(v.Cross(e2)) / m.LengthSquared(), w = m.Dot(e1.Cross(v)) / m.LengthSquared(); if (u >= 0 && w >= 0 && u + w <= 1) { ok = true; break; }
                } if (!ok) break; l = k;
            } o |= l << (i * 2);
        } return o;
    }

    // 顺着弹道打到模型的哪块板上，把痕迹贴在那儿
    void Hit(VehState st, in Ev e)
    {
        if (!st.Init || e.F < 5 || st.V.M.Solid == null) return; var M = st.V.M; var inv = st.M.Inv(); var o = inv.Pt(Stage.G(e.P)); var d = inv.Vec(Stage.G(e.V)); if (d.LengthSquared() < 1e-6f) d = new Vector3(-o.X, 0, -o.Z); d = d.Normalized(); o -= d * 1.6f; ref var u = ref _s.B.U[e.A]; float ang = u.Veh >= 0 ? _s.B.Vehs[u.Veh].Tur[0] : 0;
        float best = 4.5f; int bone = -1; Vector3 at = default, nm = default; var T = M34.Id; var S = M.Solid; int last = -1; Vector3 oo = o, dd = d; var tr = M34.Id;
        for (int t = 0; t < M.SolidB.Length; t++)
        {
            int b = M.SolidB[t]; ref var B = ref M.Bones[b]; if (B.K is not (Bone.Hull or Bone.Tur)) continue; if (b != last) { last = b; tr = B.K == Bone.Tur ? B.Rest * M34.Pose(0, 0, 0, ang) : M34.Id; var ti = tr.Inv(); oo = ti.Pt(o); dd = ti.Vec(d); }
            var p = S[t * 3]; var e1 = S[t * 3 + 1] - p; var e2 = S[t * 3 + 2] - p; var h = dd.Cross(e2); float q = e1.Dot(h); if (MathF.Abs(q) < 1e-9f) continue; float f = 1 / q; var s = oo - p; float x = f * s.Dot(h); if (x < 0 || x > 1) continue; var k = s.Cross(e1); float y = f * dd.Dot(k); if (y < 0 || x + y > 1) continue; float z = f * e2.Dot(k); if (z > .01f && z < best) { best = z; bone = b; at = oo + dd * z; nm = e1.Cross(e2).Normalized(); if (nm.Dot(dd) > 0) nm = -nm; T = tr; }
        }
        if (bone < 0) return; _nt.Clear(); for (int t = 0; t < M.SolidB.Length; t++) if (M.SolidB[t] == bone) { var a = S[t * 3]; var b = S[t * 3 + 1]; var q = S[t * 3 + 2]; const float z = .8f; if (a.X < at.X - z && b.X < at.X - z && q.X < at.X - z || a.X > at.X + z && b.X > at.X + z && q.X > at.X + z || a.Y < at.Y - z && b.Y < at.Y - z && q.Y < at.Y - z || a.Y > at.Y + z && b.Y > at.Y + z && q.Y > at.Y + z || a.Z < at.Z - z && b.Z < at.Z - z && q.Z < at.Z - z || a.Z > at.Z + z && b.Z > at.Z + z && q.Z > at.Z + z) continue; _nt.Add(t * 3); }
        float c = e.F / 1000, sd = Fr(e.P.X * 7.13f + e.P.Y * 3.7f + e.P.Z * 5.9f); void Add(byte kind, float size, int lift) { var a = MathF.Abs(nm.Y) > .9f ? Vector3.Right : new Vector3(nm.Z, 0, -nm.X).Normalized(); var b = nm.Cross(a); var p = at + nm * (.004f + .003f * lift); var m = new M34 { Xx = a.X * size, Yx = b.X * size, Zx = nm.X * size, Ox = p.X, Xy = a.Y * size, Yy = b.Y * size, Zy = nm.Y * size, Oy = p.Y, Xz = a.Z * size, Yz = b.Z * size, Zz = nm.Z * size, Oz = p.Z }; if (st.Marks.Count >= 90) st.Marks.RemoveAt(0); st.Marks.Add(new Scar { Bone = bone, M = m, Kind = kind, Seed = sd, Room = Room(S, at, nm, a, b, size) }); }
        // 口径决定大小：打穿是孔；破甲弹、高爆弹另有一圈麻点；没打穿是擦痕。C 记的是弹种的打击方式
        var am = _s.Host.Battle.Ph.Ammo; var kd = e.C > 0 && e.C < am.Length && am[e.C] != null ? am[e.C].Kind : Contact2.Point; bool pen = e.T == EvT.HullPen; if (kd == Contact2.Jet) { Add(2, .16f + c * 1.2f, 0); if (pen) Add(0, MathF.Max(.018f, c * .34f) * 1.7f, 1); } else if (kd == Contact2.Fragment) Add(2, .22f + c * 2.4f, 0); else if (pen) Add(0, MathF.Max(.022f, c * .66f) * 1.7f, 0); else Add(1, MathF.Max(.018f, c * .62f) * 1.6f, 0);
    }
    void DrawMarks(VehState st, in M34 m, RigModel M, Span<M34> bo) { if (st.Marks.Count == 0 || m.O.DistanceTo(_s.Eye) > 200 * _s.Fovk) return; foreach (var k in st.Marks) _mk.Put(m * bo[k.Bone] * k.M, k.Kind, k.Seed, st.Burn, k.Room); }
}
