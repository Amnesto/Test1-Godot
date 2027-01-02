using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 风车的翼：北方的四片格子翼，地中海的八片三角帆。一座风车一个实例，每帧只改朝向
    sealed class Mills
    {
        struct Mill { public Vector3 P; public float A, V, T; public Rid In; public bool Med, Off; }
        readonly Mill[] _m; readonly Rid[] _mesh = new Rid[2]; readonly Skin _skin; Rid _mat;

        public Mills(JsonElement j, Skin skin, Era.Sim.LandData land)
        {
            _skin = skin; var L = new List<Mill>(); if (j.TryGetProperty("mills", out var e) && e.ValueKind == JsonValueKind.Array) foreach (var q in e.EnumerateArray()) { var p = q.GetProperty("p"); bool med = q.TryGetProperty("eu", out var u) && u.ValueKind is JsonValueKind.True or JsonValueKind.Number && u.ToString() != "0"; float r = H2(p[0].GetSingle(), p[2].GetSingle()); L.Add(new Mill { P = V3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()) + Went(land, p[0].GetSingle(), p[2].GetSingle()), A = q.GetProperty("a").GetSingle(), Med = med, V = (med ? .95f : .62f) * (.85f + .3f * r), T = r * 6 }); }
            _m = L.ToArray(); for (int k = 0; k < 2; k++) if (L.Exists(m => m.Med == (k == 1))) _mesh[k] = Sails(k == 1);
        }

        Rid Sails(bool med)
        {
            var g = new Geo(_skin) { Snow = 0 }; int n = med ? 8 : 4; float len = med ? 4.6f : 8.4f; var wood = V3(.16f, .125f, .09f); var cloth = V3(.50f, .46f, .37f);
            for (int i = 0; i < n; i++)
            {
                var (s, c) = MathF.SinCos(i * MathF.Tau / n); Vector3 R(float x, float y, float z = 0) => V3(x * c - y * s, x * s + y * c, z);
                void Cloth(params Vector3[] p) => g.Face("sack", p, cloth);
                g.Beam("plank", R(0, 0), R(0, len), med ? .09f : .22f, med ? .09f : .18f, wood);
                if (med) { Cloth(R(.95f, 1.1f, .2f), R(1.15f, len * .62f, .30f), R(.05f, len * .96f, .05f), R(.05f, .7f, .05f)); g.Beam("", R(.05f, len * .96f, .05f), R(.95f, 1.1f, .2f), .02f, .02f, wood); }
                else
                {
                    for (int k = 0; k < 13; k++) { float y = 1.5f + k * .55f; g.Beam("plank", R(-.35f, y, .05f), R(1.75f, y, .05f), .05f, .04f, wood, 1, false); } foreach (float x in new[] { .55f, 1.15f, 1.75f }) g.Beam("plank", R(x, 1.5f, .05f), R(x, 8.1f, .05f), .05f, .04f, wood, 1, false);
                    float top = i % 2 == 1 ? 6.2f : 8; Cloth(R(.02f, 1.6f, .10f), R(1.70f, 1.6f, .10f), R(1.70f, (1.6f + top) / 2, .16f), R(.02f, (1.6f + top) / 2, .10f)); Cloth(R(.02f, (1.6f + top) / 2, .10f), R(1.70f, (1.6f + top) / 2, .16f), R(1.70f, top, .10f), R(.02f, top, .10f));
                }
            }
            g.Beam("plank", V3(0, 0, -.9f), V3(0, 0, .35f), .5f, .5f, wood); return g.Mesh();
        }

        public void Show(Rid sc) { if (_m.Length == 0) return; _mat = _skin.Mat("TWO"); for (int i = 0; i < _m.Length; i++) { ref var m = ref _m[i]; m.In = RenderingServer.InstanceCreate2(_mesh[m.Med ? 1 : 0], sc); RenderingServer.InstanceGeometrySetMaterialOverride(m.In, _mat); } }
        public void Frame(Stage s) { for (int i = 0; i < _m.Length; i++) { ref var m = ref _m[i]; if (m.Off) continue; m.T = (m.T + s.Dt * m.V) % MathF.Tau; RenderingServer.InstanceSetTransform(m.In, new Transform3D(new Basis(Vector3.Up, m.A) * new Basis(Vector3.Back, m.T), m.P)); } }
        public void Stop(float x, float z, float r) { for (int i = 0; i < _m.Length; i++) { ref var m = ref _m[i]; if (!m.Off && MathF.Abs(m.P.X - x) < r && MathF.Abs(m.P.Z - z) < r) { m.Off = true; RenderingServer.InstanceSetVisible(m.In, false); } } }
        public void Free() { foreach (var m in _m) if (m.In.IsValid) RenderingServer.FreeRid(m.In); foreach (var r in _mesh) if (r.IsValid) RenderingServer.FreeRid(r); }
    }
}
