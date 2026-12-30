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
    public string Key; public readonly Rid[] Mesh = new Rid[3]; public readonly int[] Tris = new int[3]; public float Tip = .8f; public Rid Mat; // 0 Near 1 Mid 2 Low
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
                var a = A[b]; var r = Mesh(m); lock (a) { a.Mesh[t] = r; a.Tris[t] = m.Tris; if (t == 1) a.Tip = m.Min[1] + m.Ext[1]; } lock (hit) hit.Add(b);
            }
        });
        foreach (var k in want) if (!hit.Contains(k)) { A.Remove(k); GD.PrintErr("没有这种枪的模型：" + k); }
    }

    static Rid Mesh(RMesh m)
    {
        int n = m.Verts; var P = new Vector3[n]; var N = new Vector3[n]; for (int i = 0; i < n; i++) { m.Pos(i, out P[i].X, out P[i].Y, out P[i].Z); var (x, y, z) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); N[i] = new Vector3(x, y, z); }
        using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Custom0] = m.B; a[(int)Godot.Mesh.ArrayType.Index] = Assets.Flip(m.I);
        var r = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(r, RenderingServer.PrimitiveType.Triangles, a); return r;
    }
    public void Free() { foreach (var a in A.Values) a.Free(); A.Clear(); for (int i = 0; i < 2; i++) { if (_mat[i].IsValid) RenderingServer.FreeRid(_mat[i]); _mat[i] = default; } }
    public void Param(string n, Variant v) { foreach (var m in _mat) if (m.IsValid) RenderingServer.MaterialSetParam(m, n, v); }
}
