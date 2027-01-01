using System;
using System.Numerics;

namespace Era.Sim;

public sealed partial class SquadBrain
{
    // 炮架仰角、耳轴高度、耳轴到炮口的长度。后两项跟随各自模型的 meta.pv 和 meta.mz，
    // 由 HowitzerTest 对照资源包校验。无独立炮架的迫击炮不走这里。
    public readonly record struct MountArc(float Degrees, float Pivot, float Tube)
    {
        public float Limit => Degrees * (C.PI / 180);
        public static MountArc For(Kind k) => !k.Lob || k.Mo || k.Rk > 0 ? default : k.GunKey switch
        {
            "za_m198" => new(1275 * 360f / 6400, 1.25f, 5.00575f), // M198、M777 共用模型
            "zf_trf" => new(66, 1.25f, 5.00575f),
            "vf_105" => new(70, .86f, 1.54775f),
            "vr_d30" or "zr_d30" or "zc_122" => new(70, .96f, 3.5811f),
            "zb_l118" => new(70, .92f, 3.21325f),
            "va_m102" => new(70, .8f, 2.46f),
            "vb_l5" => new(65, .86f, 1.54775f),
            "xr_122" or "vn_122" or "vc_122" => new(60, 1.12f, 1.9f),
            "xu_105" => new(45, 1.08f, 1.52f),
            "xj_105" => new(45, 1.02f, 1.74f),
            "xd_105" => new(42, 1.02f, 2.05725f),
            "xb_25" => new(40, 1.03f, 2.07454f),
            "wf_155" => new(45, 1.04f, 1.53f),
            "wr_122" => new(40, 1, 1.08f),
            "wd_105" => new(40, 1.02f, 1.61f),
            "wb_h45" => new(45, .98f, 1.16f),
            "wa_100" => new(45, 1, 1.27f),
            _ => default
        };
    }

    // 装填时就开始调仰角。目标未移动时不重复算射表。
    bool Elevate(float d)
    {
        var a = A; var g = a.P; var mount = a.Mount;
        if (mount.Tube == 0) return true;
        if (!float.IsFinite(a.SightPoint.X) || Vector3.DistanceSquared(a.Aim, a.SightPoint) > 16)
        {
            var pivot = new Vector3(g.X, g.Y + mount.Pivot, g.Z);
            // 炮手能直视目标时走低弧。地形、密林或房屋遮住视线时才优先走高弧。
            a.HighArc = !L.LosY(g.X, g.Z, g.Y + 1.5f, a.Aim.X, a.Aim.Z, a.Aim.Y + 1);
            if (!B.Phys.AimHowitzer(a.F.Main.Ammo, pivot, a.Aim, default, d, a.HighArc, mount.Limit, out var u, out _))
            { a.J = -1; a.Has = false; g.Tm = MathF.Max(.5f, g.Tm); return false; }
            a.SightPoint = a.Aim;
            a.SightPitch = MathF.Atan2(u.Y, M0.Hyp(u.X, u.Z));
            // 高弧超限时已经选了低弧，散布和炮口偏移不能再把这一炮切回高弧。
            a.HighArc &= a.SightPitch > C.PI * .25f;
        }
        float delta = a.SightPitch - g.Pitch;
        g.Pitch += Math.Clamp(delta, -.42f * DT, .42f * DT);
        return MathF.Abs(delta) < .42f * DT;
    }

    bool AimShell(WeaponDef w, Vector3 at, Vector3 motion, float d, out Vector3 p, out Vector3 v, out float tof)
    {
        var g = A.P; var mount = A.Mount;
        if (!w.High || mount.Tube == 0)
        {
            Out1(w, at, out p, out _);
            return B.Phys.Aim(w.Ammo, p, at, motion, w.High, out v, out tof);
        }
        var pivot = new Vector3(g.X, g.Y + mount.Pivot, g.Z);
        var (sn, cs) = MathF.SinCos(g.Pitch);
        p = pivot + new Vector3(MathF.Sin(g.Dir) * cs, sn, MathF.Cos(g.Dir) * cs) * mount.Tube;
        if (!B.Phys.AimHowitzer(w.Ammo, p, at, motion, d, A.HighArc, mount.Limit, out v, out tof)) return false;
        // 同一弹道从实际炮口再校一次，长身管高仰角时不能从炮架前方水平出膛。
        p = pivot + Vector3.Normalize(v) * mount.Tube;
        if (!B.Phys.AimHowitzer(w.Ammo, p, at, motion, d, A.HighArc, mount.Limit, out v, out tof)) return false;
        // 反过来，提前量把高弧挤出射界时，先把身管压到新的弹道再开火。
        float pitch = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z));
        if (A.HighArc && pitch < C.PI * .25f)
        {
            A.HighArc = false;
            A.SightPitch = pitch;
            return false;
        }
        return true;
    }
}
