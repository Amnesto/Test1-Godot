using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim;

// 外弹道，见 docs/spec/physics.md 第 2 节。瞄准和飞行用同一个积分器、同样的步长，剩下的误差正好抵消
public static class Drag
{
    public const float Rho = 1.225f, Snd = 340.3f; const float DM = .025f; const int NM = 201;       // 按 .025 马赫一格重新取样，查表不用找区间
    static readonly float[] Ma = [0, .5f, .7f, .8f, .9f, .95f, 1, 1.05f, 1.1f, 1.2f, 1.35f, 1.5f, 1.75f, 2, 2.5f, 3, 4, 5];
    static readonly float[][] Raw = [
        [.47f, .50f, .56f, .62f, .70f, .76f, .80f, .85f, .88f, .94f, .98f, 1.0f, 1.0f, .99f, .96f, .94f, .92f, .92f],                   // 圆球
        [.263f, .270f, .282f, .290f, .301f, .39f, .481f, .545f, .593f, .632f, .644f, .637f, .603f, .593f, .560f, .513f, .481f, .499f],   // G1
        [.120f, .120f, .121f, .124f, .146f, .21f, .380f, .400f, .402f, .404f, .389f, .366f, .335f, .298f, .273f, .242f, .220f, .162f],   // G7
        [1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1]];                                                                        // 定值：F 就是阻力系数
    static readonly float[][] T = Make();
    static float[][] Make() { var o = new float[4][]; for (int s = 0; s < 4; s++) { o[s] = new float[NM + 1]; for (int i = 0, k = 0; i <= NM; i++) { float m = MathF.Min(5, i * DM); while (k < Ma.Length - 2 && Ma[k + 1] < m) k++; o[s][i] = M0.Mix(Raw[s][k], Raw[s][k + 1], (m - Ma[k]) / (Ma[k + 1] - Ma[k])); } } return o; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Cd(DragShape s, float u) { float x = MathF.Min(u * (1 / (Snd * DM)), NM - 1); int i = (int)x; var t = T[(int)s]; return t[i] + (t[i + 1] - t[i]) * (x - i); }
    // 阻力加速度 = Kb·Cd·u²
    public static float Kb(AmmoDef a) => Rho * a.F * (C.PI * .25f * a.DRef * a.DRef) / (2 * a.M);
    public static int Sub(float u) => u < 120 ? 1 : u < 500 ? 2 : 4;                                 // 每刻分几小步
    // 风随高度变大，10 米高处是 1
    public static float Wind(float up) => MathF.Pow(MathF.Max(.5f, up) * .1f, .14f);
    // 一小步 h 秒：阻力半隐式，重力显式，位置取梯形。acc 是发动机推力除以质量，沿飞行方向
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Step(ref Vector3 p, ref Vector3 v, DragShape s, float kb, Vector3 w, float acc, float h)
    {
        var q = v - w; float u = q.Length(); var n = w + q / (1 + kb * Cd(s, u) * u * h); n.Y -= C.Grav * h; if (acc != 0) n += v * (acc * h / MathF.Max(1, v.Length()));
        p += (v + n) * (.5f * h); v = n;
    }

    // 以下给打得高、打得远的（海战）用：标准大气随高度变稀。rho 是和海面比的密度，snd 是和海面比的音速；11 公里以上气温不再降
    public static void Air(float y, out float rho, out float snd) { if (y <= 0) { rho = snd = 1; return; } float k = 1 - 2.2558e-5f * MathF.Min(y, 11000); rho = MathF.Pow(k, 4.256f); snd = MathF.Sqrt(k); if (y > 11000) rho *= MathF.Exp((11000 - y) / 6341.6f); }
    // 和上面那个 Step 是同一条式子，多两个空气参数；rho = snd = 1 时逐位相同
    public static void Step(ref Vector3 p, ref Vector3 v, DragShape s, float kb, Vector3 w, float acc, float h, float rho, float snd)
    {
        var q = v - w; float u = q.Length(); var n = w + q / (1 + kb * rho * Cd(s, u / snd) * u * h); n.Y -= C.Grav * h; if (acc != 0) n += v * (acc * h / MathF.Max(1, v.Length()));
        p += (v + n) * (.5f * h); v = n;
    }
}
