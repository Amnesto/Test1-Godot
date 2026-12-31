using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 耳朵。传播损失按球面扩散算，能听到的距离跟噪声的平方根走；水面舰自己的机器和船壳上的水流声也大，指数低一点。两处换的是网页版的式子，数对得上（rules_cold.md 5.4、rules_ww.md 6.2）：
//   听音   资料距离 × 本舰声呐和操作水平 × 噪声^(.5 起，听得远的设备更陡，见 Law；水面舰主动声呐兼听 .42) × (1 − .5 × 自己航速比)
//   主动   资料距离 × 本舰声呐和操作水平 × (1.15 − .45 × 自己航速比)
//   隔着温跃层，声线往下弯，×.82；浅水混响大；刚炸过深弹的地方水是浑的，十几秒听不清
public sealed partial class SeaWatch
{
    float[] _pas, _pow, _act, _earE, _earB, _dp, _l5, _l42, _ln; int[] _pinged; readonly Lot<(float X, float Z, int At)> _murk = new(64);
    void EarStart() { int n = _n; _pas = new float[n]; _pow = new float[n]; _ln = new float[n]; _act = new float[n]; _earE = new float[n]; _earB = new float[n]; _dp = new float[n]; _l5 = new float[n]; _l42 = new float[n]; _pinged = new int[n]; Array.Fill(_pinged, -2); }

    // 声音传得越远越不像球面（被海面、海底、声道夹着走），所以听得远的设备，目标每吵一点能多听见的距离也长得快：两公里半以内是平方根，六十公里是正比。Loud0 全速驱逐舰有多吵
    const float Loud0 = 6.1f; public static float Law(float far) => .5f + .5f * M0.Clamp01(MathF.Log(MathF.Max(1, far / 2500)) / 3.178f);
    static float Fast(SeaShip s) { float top = MathF.Max(1, (s.Under && s.T.KtSub > 0 ? s.T.KtSub : s.T.Kt) * SeaC.Knot); return MathF.Min(1, MathF.Abs(s.Way.V) / top); }   // 自己跑出了几成速度

    // 自己多吵、耳朵多灵，一秒算一次
    void Ears(SeaShip s)
    {
        int i = s.Id; var T = s.T; float v = Fast(s), l; bool under = s.Under; _dp[i] = s.Sub.Depth;
        if (T.Sub) l = T.Noise * s.K.N.Quiet * (T.Nuke ? 1 : under && !s.Sub.Snort ? .55f : 1.4f) * (.55f + .9f * MathF.Min(1.1f, v)); else if (T.Prop >= Prop.Steam) l = T.Noise * MathF.Pow(MathF.Max(.02f, T.Disp / 3000), .3f) * (.1f + 6 * v * v * v); else l = .02f;                                     // 水面舰螺旋桨一空化，响度按速度的三次方涨；帆和桨几乎没声音
        if ((B.Tick - s.FiredAt) * SeaC.DT < 30) l += T.Sub ? 1 : .5f; if (s.Eye.SonarOn) l += 4;     // 刚放过雷、开过炮；开着主动声呐等于自己喊
        s.Loud = l; s.Sub.Noise = 130 + 10 * MathF.Log10(MathF.Max(1e-3f, l)); _l5[i] = MathF.Sqrt(l); _ln[i] = MathF.Log(l); _l42[i] = MathF.Exp(.42f * _ln[i]);
        float pas = 0, pw = .5f, act = 0, e = .05f, b = .03f; bool wet = !T.Sub || under || v < .3f; foreach (var q in s.K.Sensors)
        {
            if (q.K is not (SenseK.Listen or SenseK.Sonar)) continue; b = MathF.Min(b, q.Bear); float far = q.K == SenseK.Listen ? q.Range : q.Passive, k0 = .58f * q.Range, p = T.Sub ? .5f : .42f; if (q.K == SenseK.Sonar) { act = MathF.Max(act, q.Range); e = MathF.Min(e, q.Err); } if (far > 0) { p = Law(far); k0 = far / MathF.Pow(Loud0, p); } if (k0 > pas) { pas = k0; pw = p; }   // 水面舰的主动声呐关了发射也能听，按主动距离的五成八算
        }
        float k = s.W.Power > .05f && wet ? MathF.Sqrt(MathF.Max(0, T.Sub ? s.K.SonarK : MathF.Min(s.K.SonarK, s.K.N.Asw))) : 0; _pas[i] = pas * k; _pow[i] = pw; _act[i] = act * k;                          // 国家的数里一半是设备、一半是人；设备已经照真的算了，所以开方
        _earE[i] = e; _earB[i] = b; s.Eye.SonarOn = _act[i] > 0 && (s.Plan.Sonar || s.Plan.Act == Act.Hunt && !T.Sub);
    }

    readonly struct Ear(float pas, float pow, float act, float err, float bear, bool sub, bool ping, bool steer) { public readonly float Pas = pas, Pow = pow, Act = act, Err = err, Bear = bear; public float Deep(float d) => Steer ? 8 : 10 + .35f * d; public readonly bool Sub = sub, Ping = ping, Steer = steer, Any = pas > 0 || ping; }
    // Steer 波束能往下压（有火控计算机的那一代），没有的话潜艇到了船跟前、又在深处就从波束底下溜过去；Deep 量深度的误差：能压波束的量得出来，老式的只能看它在多远处丢的来猜
    Ear Listen(SeaShip s)
    {
        int i = s.Id; float v = Fast(s), sea = 1 - .08f * Math.Clamp(B.Env.Waves.Hs - 1.5f, 0, 5); bool ping = s.Eye.SonarOn; return new Ear(_pas[i] * (1 - .5f * v) * sea, _pow[i], ping ? _act[i] * (1.15f - .45f * v) * sea : 0, _earE[i], _earB[i], s.T.Sub, ping, s.K.Computer);
    }
    // 现在能听到多远：pas 靠听，act 靠主动声呐。自检和界面也问它
    public void EarRange(SeaShip s, SeaShip o, out float pas, out float act) { var e = Listen(s); Ranges(e, s.Sub.Depth, o.Id, out pas, out act); }
    void Ranges(in Ear e, float mine, int j, out float pas, out float act)
    {
        float dp = _dp[j], k = 1; if (MathF.Max(mine, 6) < B.Env.Layer != dp < B.Env.Layer) k = .82f; if (dp > 1) k *= Murk(_x[j], _z[j]); if (B.Map.Depth(_x[j], _z[j]) < 45) k *= .7f; act = dp > 3 ? e.Act * k : 0; pas = e.Pas * k * (e.Pow < .5f ? _l42[j] : e.Pow <= .5f || _ln[j] <= 0 ? _l5[j] : MathF.Exp(e.Pow * _ln[j])); if (dp <= 3) pas /= 1 + pas / 40000;
    }
    bool Hears(in Ear e, SeaShip s, int j, float d, bool held, bool known, bool open, out bool ping)
    {
        Ranges(e, s.Sub.Depth, j, out float pas, out float act); if (!e.Sub && _dp[j] - 6 > d * (e.Steer ? 1.2f : .27f) + 10) act = pas = 0;                             // 船底的换能器往下看不了多少：老的上下十五度，能压波束的五十度。再近、再深就从底下溜过去了
        float dx = _x[j] - _x[s.Id], dz = _z[j] - _z[s.Id]; if (s.Way.V > 1 && dx * _fx[s.Id] + dz * _fz[s.Id] < -.87f * d) { pas *= .5f; act *= .5f; }   // 正后方是自己的螺旋桨和尾流
        ping = d < act; float r = MathF.Max(pas, act); if (d > r * (held ? 1.08f : 1)) return false; if (B.Map.Any && !Wet(s.Id, j)) return false; if (d >= act) ping = held && d < act * 1.08f; var q = B.Rng(s.Id, Use.SeaSonar, j); return held ? q.P(.98f) : !open && q.P((ping ? .08f : .06f) * (known ? 4 : 1) * (1.25f - d / r));   // 眼看着它潜下去的，声呐往那边一扫就有
    }

    // 水下炸过以后，附近十几秒全是气泡和回声。水下那一组炸一次记一处
    public void Stir(float x, float z) { if (_murk.N > 0 && _murk[_murk.N - 1].At == B.Tick && SeaM.Dist(x, z, _murk[_murk.N - 1].X, _murk[_murk.N - 1].Z) < 60) return; if (_murk.N >= 64) { int m = 0; for (int i = 0; i < _murk.N; i++) if (B.Tick - _murk[i].At < 180) _murk[m++] = _murk[i]; _murk.N = m; } if (_murk.N < 256) _murk.Add((x, z, B.Tick)); }
    float Murk(float x, float z) { for (int i = _murk.N - 1; i >= 0; i--) { ref var q = ref _murk[i]; if (B.Tick - q.At > 180) return 1; float dx = x - q.X, dz = z - q.Z; if (dx * dx + dz * dz < 300 * 300) return .25f; } return 1; }
}
