using System;
using Godot;
using V4 = System.Numerics.Vector4;
using Tint = (float r, float g, float b, float m);

namespace Era.View;

public sealed partial class FxPart
{
    const float Axle = .156f, Disk = .127f;
    int _fpv = -1;
    Row16<Row> _rotors;
    Rid _rotorMesh, _rotorMat;

    // 碳纤维叉架、四组电机、镜头和电池。+Z 朝前，机体和旋翼共用四个轴心。
    static MB FpvMesh()
    {
        var b = new MB();
        Tint black = (.024f, .026f, .028f, .18f), graphite = (.056f, .062f, .061f, .5f),
            olive = (.10f, .115f, .065f, .08f), alloy = (.22f, .23f, .24f, .84f),
            tape = (.32f, .27f, .14f, .06f), copper = (.40f, .14f, .043f, .68f);
        void Tube(Vector3 a, Vector3 end, float r, float tip, Tint col, int n = 10)
        {
            int o = b.V.Count; var d = end - a;
            var z = d.Normalized(); var x = (MathF.Abs(z.Y) < .95f ? Vector3.Up : Vector3.Right).Cross(z).Normalized();
            var rot = new Basis(x, z.Cross(x), z);
            b.Tube(0, r, d.Length(), tip, n, col);
            for (int i = o; i < b.V.Count; i++) { b.V[i] = a + rot * b.V[i]; b.N[i] = rot * b.N[i]; }
        }
        void Box(Vector3 p, float w, float h, float l, Tint col)
        {
            var c = new Color(MathF.Sqrt(col.r), MathF.Sqrt(col.g), MathF.Sqrt(col.b), col.m);
            var size = new Vector3(w, h, l) * .5f;
            for (int i = 0; i < 6; i++)
            {
                var n = Basis.Identity[i % 3] * (i < 3 ? 1 : -1);
                var x = Basis.Identity[(i + 1) % 3]; var y = n.Cross(x); int o = b.V.Count;
                for (int j = 0; j < 4; j++)
                {
                    b.V.Add(p + size * (n + (j is 0 or 3 ? -x : x) + (j < 2 ? -y : y)));
                    b.N.Add(n); b.C.Add(c);
                }
                b.I.AddRange([o, o + 2, o + 1, o, o + 3, o + 2]);
            }
        }
        Box(new(0, .014f, 0), .080f, .042f, .177f, graphite);
        Box(new(0, .036f, -.008f), .093f, .008f, .154f, black);
        Box(new(0, .062f, -.019f), .064f, .046f, .135f, olive);
        for (int s = -1; s <= 1; s += 2)
        {
            Box(new(0, .061f, -.019f + s * .04f), .069f, .052f, .014f, black);
            Tube(new(s * .023f, .016f, -.077f), new(s * .086f, .101f, -.172f), .003f, .005f, black, 6);
            for (int t = -1; t <= 1; t += 2)
            {
                var hub = new Vector3(s * Axle, 0, t * Axle);
                Tube(hub * .15f, hub, .016f, .010f, black, 6);
                Tube(hub + Vector3.Down * .011f, hub + Vector3.Up * .027f, .022f, .020f, graphite);
                Tube(hub + Vector3.Up * .010f, hub + Vector3.Up * .018f, .022f, .022f, copper);
                Tube(hub + Vector3.Up * .027f, hub + Vector3.Up * .034f, .020f, .007f, black);
                Tube(hub + Vector3.Up * .032f, hub + Vector3.Up * .046f, .007f, 0, alloy, 6);
            }
        }
        Box(new(0, .013f, .090f), .056f, .049f, .032f, black);
        Tube(new(0, .012f, .104f), new(0, .012f, .121f), .020f, .018f, graphite);
        Tube(new(0, .012f, .121f), new(0, .012f, .125f), .018f, 0, (.011f, .052f, .078f, .72f));
        Tube(new(0, -.048f, -.13f), new(0, -.048f, .09f), .024f, .044f, olive);
        Tube(new(0, -.048f, .09f), new(0, -.048f, .16f), .044f, .004f, olive);
        Tube(new(0, -.048f, -.131f), new(0, -.048f, -.129f), 0, .024f, black);
        for (int s = -1; s <= 1; s += 2)
        {
            float z = s * .048f, r = .037f + s * .0044f;
            Tube(new(0, -.048f, z - .008f), new(0, -.048f, z + .008f), r, r + .0015f, tape);
        }
        return b;
    }

    void LoadFpv(Stage s)
    {
        if (_proj[_fpv] == null) return;
        _rotorMesh = FxMesh.Quad(1);
        _rotorMat = RenderingServer.MaterialCreate();
        RenderingServer.MaterialSetShader(_rotorMat, Assets.Gd("fx_fpv").GetRid());
        _rotors = new Row16<Row>(_rotorMesh, _rotorMat, s.Scenario);
    }

    void FreeFpv()
    {
        if (_rotors == null) return;
        _rotors.Free(); _rotors = null;
        RenderingServer.FreeRid(_rotorMesh); RenderingServer.FreeRid(_rotorMat);
    }

    // 前飞时机头下俯。起飞和爬升时机身仍大致水平，俯冲时顺着航迹进一步低头。
    void Quad(Look l, Vector3 p, Vector3 v, int id, float age)
    {
        var d = new Vector3(v.X, 0, v.Z); float speed = d.Length();
        d = speed > .01f ? d / speed : Vector3.Back;
        float pitch = MathF.Min(speed * .012f, .45f) + Math.Clamp(-v.Y * .017f, -.08f, .53f);
        var f = d * MathF.Cos(pitch) + Vector3.Down * MathF.Sin(pitch);
        float roll = .026f * MathF.Sin(8 * age + id);
        Draw(l, p, f, roll);
        if (Eye(p) > 100) return;
        // 与 fx_proj 的局部坐标一致，旋翼不会随着升降偏离电机。
        var side = new Vector3(0, 1, .02f).Cross(f).Normalized().Rotated(f, roll);
        var up = f.Cross(side);
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? 1 : -1, z = (i & 2) == 0 ? 1 : -1;
            var c = p + up * .036f + (side * x + f * z) * Axle;
            ref var q = ref _rotors.Add();
            q.A = new V4(c.X, c.Y, c.Z, Disk);
            q.B = new V4(side.X, side.Y, side.Z, (age * (47 + i) + (id & 31)) * x * z);
            q.C = new V4(f.X, f.Y, f.Z, x * z);
        }
    }
}
