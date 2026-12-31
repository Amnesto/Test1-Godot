using System;
using System.Runtime.InteropServices;
using Godot;

namespace Era.View;

// 只在上传动作贴图前处理一次。所有使用同一动作组的兵种、各档网格和阴影都用同一副骨架。
static class ArmMotion
{
    public static void Prepare(string set, string clip, int bones, Span<byte> data)
    {
        var rows = MemoryMarshal.Cast<byte, Half>(data);
        switch (set, clip)
        {
            case ("wwi", "walk" or "turn" or "whip"): Hold(rows, bones, 6); break;
            case ("wwi", "run" or "sraim"):
            case ("inf" or "rif", "jog" or "run"):
            case ("pik", "run" or "charge"): Hold(rows, bones, 10); break;
        }
        if (set != "wwi") return;
        bool free = clip is "fwk" or "fjg" or "frn" or "fcr";
        if (free || clip is "swalk" or "swaim" or "srun" or "sraim" or "scrun")
        {
            Swing(rows, bones, 6, clip);
            if (free) Swing(rows, bones, 10, clip);
        }
    }

    // 绑定姿势中的肩、肘、腕（米），同 CrewAnim.Rig。
    static void Joints(int arm, out Vector3 a, out Vector3 b, out Vector3 c)
    {
        float s = arm == 6 ? 1 : -1;
        a = new(.200f * s, 1.318f, .021f); b = new(.356f * s, 1.137f, .018f); c = new(.482f * s, 1.018f, .194f);
    }

    static Transform3D Bone(ReadOnlySpan<Half> r) => new(
        new((float)r[0], (float)r[4], (float)r[8]), new((float)r[1], (float)r[5], (float)r[9]),
        new((float)r[2], (float)r[6], (float)r[10]), new((float)r[3], (float)r[7], (float)r[11]));

    static void Put(Span<Half> r, Basis rot, Vector3 bind, Vector3 pos)
    {
        var t = pos - rot * bind;
        for (int i = 0; i < 3; i++)
        {
            r[i * 4] = (Half)rot.X[i]; r[i * 4 + 1] = (Half)rot.Y[i]; r[i * 4 + 2] = (Half)rot.Z[i]; r[i * 4 + 3] = (Half)t[i];
        }
    }

    static Quaternion Add(Quaternion sum, Basis rot)
    {
        var q = rot.GetRotationQuaternion();
        return sum.Dot(q) < 0 ? sum - q : sum + q;
    }

    // 保留肩和手腕的原轨迹。以整步的弯肘方向为参考，在肩腕连线的法平面上解两节臂长。
    // 臂骨分别从平均朝向转到新方向，避免手臂接近伸直时连袖筒也翻面。
    static void Hold(Span<Half> data, int bones, int arm)
    {
        Joints(arm, out var a, out var b, out var c);
        Vector3 pole = default; Quaternion upper = default, lower = default;
        for (int i = arm * 12; i < data.Length; i += bones * 12)
        {
            var r = data[i..]; var u = Bone(r); var l = Bone(r[12..]); var shoulder = u * a;
            var axis = (Bone(r[24..]) * c - shoulder).Normalized();
            pole += (l * b - shoulder).Slide(axis).Normalized();
            upper = Add(upper, u.Basis); lower = Add(lower, l.Basis);
        }
        var up = new Basis(upper.Normalized()); var fore = new Basis(lower.Normalized());
        float l1 = (b - a).LengthSquared(), l2 = (c - b).LengthSquared();
        for (int i = arm * 12; i < data.Length; i += bones * 12)
        {
            var r = data[i..]; var shoulder = Bone(r) * a; var wrist = Bone(r[24..]) * c;
            var axis = wrist - shoulder; float d = axis.Length(); axis /= d;
            float along = (d * d + l1 - l2) / (2 * d), height = MathF.Sqrt(MathF.Max(0, l1 - along * along));
            var elbow = shoulder + axis * along + pole.Slide(axis).Normalized() * height;
            Put(r, Align(up, b - a, elbow - shoulder), a, shoulder);
            Put(r[12..], Align(fore, c - b, wrist - elbow), b, elbow);
        }
    }

    static Basis Align(Basis rot, Vector3 bind, Vector3 dir) =>
        new Basis(new Quaternion((rot * bind).Normalized(), dir.Normalized())) * rot;

    // 空手、手枪的空闲侧从肩向下摆。上臂与同侧脚反相，前臂随后跟上，跑得越快屈肘越多。
    static void Swing(Span<Half> data, int bones, int arm, string clip)
    {
        Joints(arm, out var a, out var b, out var c);
        var (rest, swing, bend, follow) = clip switch
        {
            "fwk" or "swalk" or "swaim" => (-8f, 16f, 24f, 21f),
            "fjg" => (-26f, 29f, 77f, 35f),
            "fcr" or "scrun" => (-34f, 23f, 80f, 27f),
            _ => (-32f, 37f, 87f, 44f)
        };
        int step = bones * 12, n = data.Length / step; float s = arm == 6 ? 1 : -1;
        for (int k = 0; k < n; k++)
        {
            var r = data[(k * step + arm * 12)..]; var shoulder = Bone(r) * a;
            float ph = MathF.Tau * k / n, x = -s * MathF.Cos(ph), y = -s * MathF.Cos(ph - .30f);
            float u = Mathf.DegToRad(rest + swing * x), v = Mathf.DegToRad(rest + bend + follow * y);
            var top = new Vector3(s * (.16f - .04f * x), -MathF.Cos(u), MathF.Sin(u));
            var end = new Vector3(-s * (.07f + .15f * y), -MathF.Cos(v), MathF.Sin(v));
            var upper = Align(Basis.Identity, b - a, top); var lower = Align(Basis.Identity, c - b, end);
            var elbow = shoulder + upper * (b - a); var wrist = elbow + lower * (c - b);
            Put(r, upper, a, shoulder); Put(r[12..], lower, b, elbow); Put(r[24..], lower, c, wrist);
        }
    }
}
