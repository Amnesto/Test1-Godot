using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 看海用的真船壳：把模型包里的船壳、帆、索具照船的位姿摆上，换掉方块船。只为看水和船壳贴不贴，不管弹孔、炮塔转不转（那是画船那一组的事）
public sealed class SeaWaterHulls : ISeaPart
{
    [StructLayout(LayoutKind.Sequential)] struct One { public System.Numerics.Vector4 A, B, C, D; }
    const string Hull = "shader_type spatial; render_mode cull_disabled;\n#include \"res://shaders/shade.gdshaderinc\"\nvoid fragment() { ALBEDO = COLOR.rgb; ROUGHNESS = .75; SPECULAR = .3; SHADE }";
    const string Sail = "shader_type spatial; render_mode cull_disabled;\n#include \"res://shaders/shade.gdshaderinc\"\nvoid fragment() { ALBEDO = vec3(.60, .55, .44); ROUGHNESS = .95; SPECULAR = .1; SHADE }";
    readonly Dictionary<string, (Vector3[] v, int[] ix, Vector3[] n, Color[] c, Vector3[] sv, int[] si, Vector3[] sn)> _raw = []; readonly Dictionary<string, (Rid m, Rid s)> _mesh = []; Rid _mh, _ms; Shader _a, _b; Rid[] _i, _j;
    public static void Put(SeaStage s) { var old = s.Parts.Find(p => p.GetType().Name is "StubShips" or "SeaShips"); if (old != null) { old.Unload(s); s.Parts.Remove(old); } var h = new SeaWaterHulls(); h.Prepare(s); h.Load(s); s.Add(h); }
    public void Prepare(SeaStage s)
    {
        var ts = s.Ships.Select(q => q.T).Distinct().ToArray(); var o = new (Vector3[], int[], Vector3[], Color[], Vector3[], int[], Vector3[])[ts.Length]; Parallel.For(0, ts.Length, i =>
        {
            var k = ShipPack.Open(ts[i]); if (k == null) return; var m = k.Mesh("M")[0]; var v = new Vector3[m.Verts]; var n = new Vector3[m.Verts]; var c = new Color[m.Verts]; for (int q = 0; q < m.Verts; q++) { m.Pos(q, out float x, out float y, out float z); var (a, b, d) = MeshTier.UnOct(m.N[q * 2], m.N[q * 2 + 1], 10); v[q] = new(x, y, z); n[q] = new(a, b, d); c[q] = new(m.B[q * m.NB] / 255f, m.B[q * m.NB + 1] / 255f, m.B[q * m.NB + 2] / 255f); }
            var keep = new List<int>(); for (int t = 0; t < m.I.Length; t += 3) if ((m.B[m.I[t] * m.NB + ShipPack.Flags] & ShipPack.Hidden) == 0) { keep.Add(m.I[t]); keep.Add(m.I[t + 1]); keep.Add(m.I[t + 2]); }
            Vector3[] sv = null, sn = null; int[] si = null; var S = k.Mesh("S"); if (S.Length > 0) { var e = S[0]; sv = new Vector3[e.Verts]; sn = new Vector3[e.Verts]; si = e.I; for (int q = 0; q < e.Verts; q++) { e.Pos(q, out float x, out float y, out float z); var (a, b, d) = MeshTier.UnOct(e.N[q * 2], e.N[q * 2 + 1], 10); sv[q] = new(x, y, z); sn[q] = new(a, b, d); } }
            o[i] = (v, [.. keep], n, c, sv, si, sn);
        }); for (int i = 0; i < ts.Length; i++) if (o[i].Item1 != null) _raw[ts[i].Key] = o[i];
    }
    public void Load(SeaStage s)
    {
        _a = Assets.Code(Hull); _b = Assets.Code(Sail); _mh = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mh, _a.GetRid()); _ms = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_ms, _b.GetRid());
        foreach (var (k, r) in _raw) _mesh[k] = (FxMesh.Make(r.v, r.ix, n: r.n, c: r.c), r.sv != null ? FxMesh.Make(r.sv, r.si, n: r.sn) : default); _raw.Clear(); _i = new Rid[s.Ships.Length]; _j = new Rid[_i.Length];
        for (int i = 0; i < _i.Length; i++) if (_mesh.TryGetValue(s.Ships[i].T.Key, out var m)) { _i[i] = RenderingServer.InstanceCreate2(m.m, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_i[i], _mh); if (m.s.IsValid) { _j[i] = RenderingServer.InstanceCreate2(m.s, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_j[i], _ms); } } else GD.Print("没有船包 " + s.Ships[i].T.Key);
    }
    public void Frame(SeaStage s) { for (int i = 0; i < _i.Length; i++) foreach (var r in (ReadOnlySpan<Rid>)[_i[i], _j[i]]) if (r.IsValid) { RenderingServer.InstanceSetVisible(r, s.Seen[i] && s.B.S[i].S is not (SState.Sunk or SState.Fled)); RenderingServer.InstanceSetTransform(r, s.At[i]); } }
    public void Unload(SeaStage s) { if (_i == null) return; for (int i = 0; i < _i.Length; i++) { Rd.FreeRs(ref _i[i]); Rd.FreeRs(ref _j[i]); } foreach (var (m, q) in _mesh.Values) { RenderingServer.FreeRid(m); if (q.IsValid) RenderingServer.FreeRid(q); } _mesh.Clear(); Rd.FreeRs(ref _mh); Rd.FreeRs(ref _ms); _i = null; }
}
