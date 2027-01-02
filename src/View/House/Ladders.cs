using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 云梯：攻城的人扛来，从地上立起来靠到墙上。架在哪、什么时候架好都在 LandState.Ladders 里；那段墙塌了梯子也倒
    sealed class Scales(Skin skin)
    {
        struct One { public Rid Mesh, In; public Vector3 P; public float Yaw, Lean, Fall; public bool Up; }
        readonly List<One> _l = []; Rid _sc, _mat;
        public void Show(Rid sc) => _sc = sc;
        static Rid Make(Skin s, float len, float w, uint id)
        {
            var g = new Geo(s) { Snow = 0 }; var wood = V3(.24f, .175f, .10f) * (.85f + .3f * H2(id, 3)); for (int e = -1; e <= 1; e += 2) { g.Beam("plank", V3(e * w / 2, 0, 0), V3(e * w * .46f, len, 0), .085f, .075f, wood); g.Beam(null, V3(e * w * .46f, len - .2f, -.02f), V3(e * w * .46f, len - .12f, -.34f), .03f, .03f, V3(.06f, .055f, .05f)); } // 两根梯梁，顶上带钩
            int n = (int)(len / .34f); for (int i = 1; i < n; i++) { float y = i * len / n; g.Beam("plank", V3(-w / 2 - .05f, y, 0), V3(w / 2 + .05f, y, 0), .045f, .045f, wood * 1.1f); if (i % 5 == 0) for (int e = -1; e <= 1; e += 2) g.Box("sack", e * w * .48f, y - .06f, 0, .13f, .12f, .12f, V3(.33f, .27f, .17f)); } return g.Mesh();
        }
        public void Frame(Stage s)
        {
            var L = s.Ground.Ladders; for (int i = _l.Count; i < L.Count; i++)
            {
                var q = L[i]; var h = s.Land.Houses[q.H]; float top = h.Top.Y(q.U), o = MathF.Max(1.2f, top * .28f), e = q.Side; h.World(q.U, e * (h.D / 2 + o), out float x, out float z); h.World(q.U, e * (h.D / 2 + .02f), out float tx, out float tz); float gy = s.Ground.Y(x, z) - .12f, ty = h.By + top + (e > 0 ? h.Top.Par : h.Top.ParIn) + .1f, run = MathF.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z)), rise = ty - gy;
                var m = new One { P = V3(x, gy, z), Yaw = MathF.Atan2(x - tx, z - tz), Lean = MathF.Atan2(run, rise), Mesh = Make(skin, MathF.Sqrt(run * run + rise * rise) + .35f, .52f, (uint)i) }; if (!_mat.IsValid) _mat = skin.Mat("TWO"); m.In = RenderingServer.InstanceCreate2(m.Mesh, _sc); RenderingServer.InstanceGeometrySetMaterialOverride(m.In, _mat); RenderingServer.InstanceSetVisible(m.In, false); _l.Add(m);
            }
            for (int i = 0; i < _l.Count; i++)
            {
                // 绕梯脚转的角度：正的往城外倒，负的靠向城墙。立起来是从平躺在城外转到靠上墙，墙塌了再倒回去
                var m = _l[i]; if (m.Fall >= 1) continue; float k = Math.Clamp((s.T - L[i].T + Walls.UP) / (Walls.UP - 1), 0, 1); if (k <= 0) continue; bool down = k >= 1 && !Walls.Whole(s.Ground, L[i].H); if (m.Up && !down) continue; if (down) m.Fall = MathF.Min(1, m.Fall + s.Dt * .9f);
                float q = down ? 1 - m.Fall * m.Fall : k * k * (3 - 2 * k), a = 1.51f - (1.51f + m.Lean) * q; RenderingServer.InstanceSetTransform(m.In, new Transform3D(new Basis(Vector3.Up, m.Yaw) * new Basis(Vector3.Right, a), m.P)); RenderingServer.InstanceSetVisible(m.In, true); m.Up = k >= 1; _l[i] = m;
            }
        }
        public void Free() { foreach (var m in _l) { RenderingServer.FreeRid(m.In); RenderingServer.FreeRid(m.Mesh); } _l.Clear(); }
    }
}
