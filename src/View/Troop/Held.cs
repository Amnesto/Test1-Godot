using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 1914 年以后拿在手里的枪：单独的网格，在着色器里挂到士兵的武器骨头上（火焰喷射器的油罐挂在胸口那根）。
// 网格坐标就是骨头的坐标：y 朝枪口。四档：Near 凑近看 Mid 平常 Low 稍远 Far 远处所有枪共用一根棍子
sealed class HeldAsset
{
    public string Key; public readonly Rid[] Mesh = new Rid[3]; public readonly int[] Tris = new int[3]; public Rid Mat; // 0 Near 1 Mid 2 Low
    public readonly Vector3[] Bore = [new(0, .84f, .036f), new(0, .84f, .036f), new(0, .84f, .036f)]; public float Tail; // 各档网格的膛口在哪里；Tail 最后端的 y，肩扛的筒子从那里往后喷火
    public int Pick(int t) { while (t < 2 && !Mesh[t].IsValid) t++; while (t > 0 && !Mesh[t].IsValid) t--; return t; }
    public void Free() { for (int i = 0; i < 3; i++) if (Mesh[i].IsValid) RenderingServer.FreeRid(Mesh[i]); }
}

sealed class HeldView
{
    public readonly HeldAsset A; public readonly Batch[] View = new Batch[3]; public readonly Batch Shade;
    public HeldView(HeldAsset a, Rid sc) { A = a; for (int i = 0; i < 3; i++) if (a.Mesh[i].IsValid) View[i] = new Batch(a.Mesh[i], a.Mat, sc, false, 2.5f); Shade = new Batch(a.Mesh[a.Pick(2)], a.Mat, sc, true, 2.5f); }
    public void Reserve(int n) { foreach (var v in View) v?.Reserve(n); Shade.Reserve(n); }
    public Batch At(int t) => View[t] ?? View[A.Pick(t)];
    public void Begin() { foreach (var v in View) if (v != null) v.N = 0; Shade.N = 0; }
    public void Free() { foreach (var v in View) v?.Free(); Shade.Free(); }
}

// 某国的某种枪在画面上的样子和脾气。Fam：r 抵肩 p 手枪 h 端在腰间
sealed class ArmView
{
    public string Key; public ArmDef D; public HeldView V, Bay; public char Fam; public bool Lmg, Smg, Rif, Flm, Atl, Rg, Dao, Gar; public int Burst = 1; public float Gap = 1, Kick = 1; public bool Auto => Lmg || Smg;
}

// 枪的网格库：按需要的名字读 data/proc/arm_*.prc
sealed class HeldLib
{
    static JsonElement _t; static readonly object _lk = new(); static JsonElement Table { get { lock (_lk) { if (_t.ValueKind == JsonValueKind.Undefined) _t = JsonDocument.Parse(File.ReadAllBytes(Assets.D("proc/arm.json"))).RootElement; return _t; } } }
    public readonly Dictionary<string, HeldAsset> A = []; readonly Rid[] _mat = new Rid[2];

    // 兵种属于哪国哪个时期（枪托的木色、刺刀随国别不同）
    public static string Nat(string kind) => J.S(J.E(Table, "NW"), kind[..Math.Min(2, kind.Length)]) ?? "gb";
    public static string MeshKey(string arm, string nat) { var al = J.S(J.E(Table, "ALIAS"), arm) ?? arm; return J.S(J.E(Table, "key"), al + "|" + nat) ?? J.S(J.E(Table, "key"), al + "|gb") ?? al; }
    public static string BayKey(string arm) => J.S(J.E(Table, "bay"), J.S(J.E(Table, "ALIAS"), arm) ?? arm);

    // 后台线程调用。need 是网格名字，lo 和 pack 总要
    public void Load(IEnumerable<string> need)
    {
        var want = new HashSet<string>(need) { "lo", "pack" }; var hit = new HashSet<string>(); for (int m = 0; m < 2; m++) { var r = _mat[m] = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(r, Assets.Code("held" + m, $"shader_type spatial;\n#define BONE {(m == 0 ? 19 : 2)}\n#include \"res://shaders/held.gdshaderinc\"\n").GetRid()); RenderingServer.MaterialSetParam(r, "bn", Assets.Anims["wwi"].Tex); }
        foreach (var k in want) A[k] = new HeldAsset { Key = k, Mat = _mat[k == "pack" ? 1 : 0] };
        Parallel.ForEach(Directory.GetFiles(Assets.D("proc"), "arm_*.prc"), new ParallelOptions { MaxDegreeOfParallelism = 8 }, f =>
        {
            var p = Pak.Read(File.ReadAllBytes(f)); RMesh[] M = null;
            foreach (var e in p.Json.GetProperty("parts").EnumerateArray())
            {
                var k = e.GetProperty("k").GetString(); int q = e.GetProperty("q").GetInt32(); bool near = k.StartsWith("h_"); var b = near ? k[2..] : k; if (!want.Contains(b)) continue; if (near && q != 0) continue; M ??= RMesh.Split(p.Get("M")); var m = M[e.GetProperty("m").GetInt32()]; int t = near ? 0 : q == 0 ? 1 : 2;
                var a = A[b]; var r = Mesh(m); lock (a) { a.Mesh[t] = r; a.Tris[t] = m.Tris; a.Bore[t].Y = m.Min[1] + m.Ext[1]; if (t == 1) a.Tail = m.Min[1]; if (t == 2) { var c = Bores.Of(m); for (int i = 0; i < 3; i++) { a.Bore[i].X = c.X; a.Bore[i].Z = c.Z; } } } lock (hit) hit.Add(b);
            }
        });
        foreach (var k in want) if (!hit.Contains(k)) { A.Remove(k); GD.PrintErr("没有这种枪的模型：" + k); }
    }

    static Rid Mesh(RMesh m)
    {
        int n = m.Verts; var P = new Vector3[n]; var N = new Vector3[n]; for (int i = 0; i < n; i++) { m.Pos(i, out P[i].X, out P[i].Y, out P[i].Z); var (x, y, z) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); N[i] = new Vector3(x, y, z); }
        using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Custom0] = m.B; a[(int)Godot.Mesh.ArrayType.Index] = Assets.Flip(m.I);
        var r = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(r, a); return r;
    }
    public void Free() { foreach (var a in A.Values) a.Free(); A.Clear(); for (int i = 0; i < 2; i++) { if (_mat[i].IsValid) RenderingServer.FreeRid(_mat[i]); _mat[i] = default; } }
    public void Param(string n, Variant v) { foreach (var m in _mat) if (m.IsValid) RenderingServer.MaterialSetParam(m, n, v); }
}

// 从网格顶点里找膛口。y 朝枪口
static class Bores
{
    // 前后 2.5 毫米以内的一圈顶点，两个方向差不多粗，就是一截圆管；圆心在枪管的轴线上。从 top 往后最多找 reach 米。
    // 准星、通条、护木箍、刺刀都不圆，自然跳过去
    static bool Ring(List<Vector3> v, float top, float reach, out Vector3 c)
    {
        v.Sort((a, b) => b.Y.CompareTo(a.Y)); c = default;
        for (int i = 0; i < v.Count && v[i].Y > top - reach; i++)
        {
            var lo = v[i]; var hi = lo; int n = 0; for (int j = i; j < v.Count && v[j].Y > v[i].Y - .0025f; j++, n++) { lo = lo.Min(v[j]); hi = hi.Max(v[j]); }
            float w = hi.X - lo.X, h = hi.Z - lo.Z; if (n < 8 || w < .007f || h < .007f || w > h * 1.25f || h > w * 1.25f) continue; c = new Vector3((lo.X + hi.X) / 2, v[i].Y, (lo.Z + hi.Z) / 2); return true;
        }
        return false;
    }
    // 手持的枪。最前面 4.5 厘米里没有圆管（两根管子并排、准星和枪管连成一片）就看最前面一层：窄的是一根，圆心离底边半个宽；宽的取正中
    public static Vector3 Of(RMesh m)
    {
        var v = new List<Vector3>(m.Verts); for (int i = 0; i < m.Verts; i++) { m.Pos(i, out float x, out float y, out float z); v.Add(new Vector3(x, y, z)); }
        float top = m.Min[1] + m.Ext[1]; if (Ring(v, top, .045f, out var c)) return c;
        var lo = Vector3.One * 9; var hi = -lo; foreach (var p in v) if (p.Y > top - .003f) { lo = lo.Min(p); hi = hi.Max(p); } float w = hi.X - lo.X; return new Vector3((lo.X + hi.X) / 2, top, w is > .005f and < .03f ? lo.Z + w / 2 : (lo.Z + hi.Z) / 2);
    }
    // 1914 年以前的枪和士兵是一张网格：挑出跟着武器骨头（第 19 根）走的顶点。刺刀比枪口还靠前，从刀尖一路往后找。整包里只解这一档网格
    public static Vector3 Of(string unit)
    {
        using var r = new BinaryReader(File.OpenRead(Assets.D($"units/{unit}.u"))); r.ReadInt32(); r.BaseStream.Seek(r.ReadInt32(), SeekOrigin.Current);
        for (int k = r.ReadInt32(); k > 0; k--)
        {
            var name = r.ReadString(); int size = r.ReadInt32(); if (name != "l0") { r.BaseStream.Seek(size, SeekOrigin.Current); continue; }
            var t = MeshCodec.Decode(r.ReadBytes(size), name); var v = new List<Vector3>(); float top = 0;
            for (int i = 0; i < t.Verts; i++) for (int q = 0; q < 4; q++) if (t.W[i * 4 + q] > 127 && t.J[i * 4 + q] == 19) { var p = new Vector3(t.Min[0] + t.P[i * 3] * t.Ext[0] / 65535, t.Min[1] + t.P[i * 3 + 1] * t.Ext[1] / 65535, t.Min[2] + t.P[i * 3 + 2] * t.Ext[2] / 65535); v.Add(p); top = MathF.Max(top, p.Y); break; }
            return Ring(v, top, .6f, out var c) ? c : default;
        }
        return default;
    }
}
