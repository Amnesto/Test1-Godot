using System;
using System.IO;
using System.Text.Json;
using Era.View;
using Godot;

namespace Era.Dev;

// dev=GaitTest 直接读回士兵用的骨骼贴图，逐帧核对原包，包含循环的末帧到首帧。
public sealed class GaitTest : IDev
{
    public void Frame(double dt) { }
    public void Start(Main m)
    {
        int count = 0, bad = 0, swings = 0;
        void Check(string set, params string[] clips)
        {
            var a = Assets.Anims[set];
            var raw = File.ReadAllBytes(Assets.D(set == "inf" ? "anim/anim.anim" : $"anim/anim-{set}.anim"));
            int n = BitConverter.ToInt32(raw, 4);
            using var header = JsonDocument.Parse(raw.AsMemory(8, n));
            int offset = 12 + n + header.RootElement.GetProperty(set).GetProperty("off").GetInt32();
            using var im = RenderingServer.Texture2DGet(a.Tex);
            if (im == null || im.GetWidth() != 3 * a.Bones || im.GetHeight() != a.Frames) throw new Exception($"读不到 {set} 骨骼贴图");
            if (im.GetFormat() != Image.Format.Rgbah) im.Convert(Image.Format.Rgbah);
            var gpu = im.GetData();
            foreach (var name in clips)
            {
                var c = a.Clips[name];
                bool free = name is "fwk" or "fjg" or "frn" or "fcr", pistol = name is "swalk" or "swaim" or "srun" or "sraim" or "scrun";
                if (free || pistol)
                {
                    for (int side = 0; side < (free ? 2 : 1); side++)
                    {
                        var swing = Measure(gpu, 0, a.Bones, c, side == 0);
                        bool good = swing.angle is > 2 and < 24 && swing.step < .11f && swing.gap < .005f && swing.drop > .04f;
                        if (!good) bad++;
                        swings++;
                        GD.Print($"{(good ? "通过" : "失败")} {name} 空闲{(side == 0 ? "左" : "右")}臂 最大帧间转角 {swing.angle:F1}°，肘始终低于肩 {swing.drop * 100:F1} 厘米以上");
                    }
                }
                if (free) continue;
                bool left = name is "walk" or "turn" or "whip";
                var before = Measure(raw, offset, a.Bones, c, left);
                var after = Measure(gpu, 0, a.Bones, c, left);
                bool held = true;
                int[] locked = pistol ? [12, 19] : [8, 12, 19];
                for (int i = c.S; i < c.S + c.N; i++)
                foreach (int j in locked)
                {
                    int p = (i * a.Bones + j) * 24;
                    held &= raw.AsSpan(offset + p, 24).SequenceEqual(gpu.AsSpan(p, 24));
                }
                // 毫米级误差来自原包的半精度矩阵和静止关节坐标取整。
                bool ok = c.Loop && held && after.angle < 16 && after.step < .065f && after.gap < MathF.Max(.005f, before.gap + .003f);
                count++;
                if (!ok) bad++;
                GD.Print($"{(ok ? "通过" : "失败")} {set}.{name} {(left ? "左" : "右")}臂 最大帧间转角 {before.angle:F1}→{after.angle:F1}°，肘位移 {100 * before.step:F1}→{100 * after.step:F1} 厘米，肩肘腕接缝 {1000 * after.gap:F1} 毫米，持械手和武器{(held ? "不变" : "改变")}");
            }
        }
        Check("wwi", "walk", "turn", "whip", "run", "sraim", "swaim", "swalk", "srun", "scrun", "fwk", "fjg", "frn", "fcr");
        Check("inf", "jog", "run");
        Check("rif", "jog", "run");
        Check("pik", "run", "charge");
        GD.Print($"持械步兵步态 {count} 段，空闲臂 {swings} 组，失败 {bad} 项");
        m.GetTree().Quit(bad == 0 ? 0 : 1);
    }

    static (float angle, float step, float gap, float drop) Measure(byte[] data, int start, int bones, Clip c, bool left)
    {
        // 肩、肘、腕在静止网格中的位置，单位米，取自 crewanim info。
        int arm = left ? 6 : 10, sign = left ? 1 : -1;
        Vector3 shoulder = new(sign * .200f, 1.318f, .021f), elbow = new(sign * .356f, 1.137f, .018f), wrist = new(sign * .482f, 1.018f, .194f);
        Transform3D Bone(int frame, int j)
        {
            int p = start + (frame * bones + j) * 24;
            float H(int k) => (float)BitConverter.ToHalf(data, p + k * 2);
            return new Transform3D(new Basis(new(H(0), H(4), H(8)), new(H(1), H(5), H(9)), new(H(2), H(6), H(10))), new(H(3), H(7), H(11)));
        }
        static float Angle(Transform3D x, Transform3D y) => Mathf.RadToDeg(x.Basis.Orthonormalized().GetRotationQuaternion().AngleTo(y.Basis.Orthonormalized().GetRotationQuaternion()));
        float angle = 0, step = 0, gap = 0, drop = float.MaxValue;
        var prev = Bone(c.S + c.N - 1, arm);
        var prevFore = Bone(c.S + c.N - 1, arm + 1);
        for (int i = c.S; i < c.S + c.N; i++)
        {
            var upper = Bone(i, arm);
            var fore = Bone(i, arm + 1);
            angle = MathF.Max(angle, MathF.Max(Angle(prev, upper), Angle(prevFore, fore)));
            step = MathF.Max(step, (prev * elbow).DistanceTo(upper * elbow));
            gap = MathF.Max(gap, (Bone(i, arm - 1) * shoulder).DistanceTo(upper * shoulder));
            gap = MathF.Max(gap, (upper * elbow).DistanceTo(fore * elbow));
            gap = MathF.Max(gap, (fore * wrist).DistanceTo(Bone(i, arm + 2) * wrist));
            drop = MathF.Min(drop, (upper * shoulder).Y - (upper * elbow).Y);
            prev = upper;
            prevFore = fore;
        }
        return (angle, step, gap, drop);
    }
}
