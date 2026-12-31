using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 走一步。并行：只写这条船自己的 P Vel Way 和自己记的几样
public sealed partial class Motion
{
    public override void Move(SeaShip s, SeaOut o)
    {
        var k = s.Keel; ref var w = ref s.Way; ref var p = ref s.P; if (s.T.Fixed) { Bob(s, 0, 0); s.Vel = default; return; }
        bool dead = s.S == SState.Sinking, sub = s.Under; float v = w.V, m = MathF.Max(1, s.F.Mass) * 1000, circle = k.Circle(v, s.TurnK); var (sh, ch) = MathF.SinCos(p.Dir); float ahead = -(B.Wind.X * sh + B.Wind.Z * ch) + v, side = -(B.Wind.X * ch - B.Wind.Z * sh) + w.Side; // 船上觉得到的风：迎面来的、从左舷来的
        float e = M0.Wrap(s.Helm.Dir - p.Dir), want = dead ? 0 : s.Helm.Speed, load = Load(s, v), drag = (sub ? k.RSub(v) : k.R(v)) * load, slap = Slap(s, p.Dir) * M0.Clamp01(v / MathF.Max(1, .3f * MathF.Sqrt(G * k.L))), need = drag + slap + m * 1.05f * (want - v) / (3 + .05f * k.L), fx = 0, fy = 0, spin = 0;

        // 帆：先挂出来，再转桁，吃多少风由 Fill 调（松帆脚索、压帆）
        if (k.Sails > 0) { Rig(s); Sails(s, dead, need, ahead, side, e, ref fx, ref fy, ref spin); need -= fx; }
        // 机器和桨
        if (k.Oar) Oars(s, dead, need, e, ref fx, ref spin); else if (k.Vm > 0) Engines(s, dead, need, e, ref fx, ref spin);
        // 船身自己兜的风。横着的一份把船往下风推；帆收了、桅断了也还有
        if (!sub) { float q = .5f * Keel.Air; fx -= q * .75f * k.Af * ahead * MathF.Abs(ahead) * .8f; fy -= q * .9f * MathF.Max(k.L * s.H.Fb, s.H.Wind * .8f) * side * MathF.Abs(side); }

        // 往前：推力 − 阻力 − 转弯时斜着走多出来的阻力（船身往外漂、同时在转，离心力有一份拖在船头方向上）
        v += (fx + 1.3f * m * w.Side * w.Turn) / (m * 1.05f) * H; float dv = (drag + slap) / (m * 1.05f) * H; v = MathF.Abs(v) <= MathF.Abs(dv) && v * dv > 0 ? 0 : v - dv;
        // 往左：帆的侧推力、转弯的离心力，水下的船身顶着。顶得住多少看往前走得多快，停下来就只会漂
        float my = m * 1.8f, hold = .5f * WaterRho * k.Lat * (s.F.Draft / MathF.Max(.1f, k.Dr)); float sd = w.Side + (fy - m * 1.05f * v * w.Turn) / my * H; sd /= 1 + H * hold * (k.C1 * MathF.Abs(v) + k.C2 * MathF.Abs(sd)) / my; w.Side = sd; w.Drift = MathF.Abs(v) > .05f || MathF.Abs(sd) > .05f ? MathF.Atan2(sd, MathF.Abs(v)) : 0;

        // 转：舵打过去要时间，船转起来也要时间
        float lag = Math.Clamp(k.Lag * k.L / MathF.Max(MathF.Abs(v), .3f * MathF.Sqrt(k.L)), 1.5f, 60), good = s.W.Rudder, now = v < 0 ? -1 : 1, cmd = dead ? 0 : RudderCommand(k, e, w.Turn, lag, w.Rudder) * now; if (s.W.RudderJam) cmd = s.W.RudderAt; w.Rudder += Math.Clamp(cmd - w.Rudder, -k.RudRate * H, k.RudRate * H);
        float r = v / circle * (w.Rudder / k.RudMax) * (s.W.RudderJam ? 1 : good) * (v < 0 ? .5f : 1) + k.Spin(spin, v, circle); w.Turn += (r - w.Turn) * MathF.Min(1, H / lag); w.V = v;

        s.Wish = dead || want == 0 && MathF.Abs(v) < .2f ? p.Dir : s.Helm.Dir; s.WishV = MathF.Max(0, s.Helm.Speed); Ground(s, m, ref v, ref sd, o); w.V = v; w.Side = sd;                    // Wish 给别的船的引水员下一步看
        p.X += (sh * v + ch * sd) * H; p.Z += (ch * v - sh * sd) * H; p.Dir = M0.Wrap(p.Dir + w.Turn * H); Speed(s); s.Mark();
        // 歪：帆和风压着往下风歪，转弯往外歪，进水的歪由损伤那一组给
        float gm = MathF.Max(.15f, s.F.Gm), up = m * G * gm, high = SailY(s), heel = Math.Clamp((-fy * (high + .5f * s.F.Draft)) / up, -.35f, .35f) + Math.Clamp(v * w.Turn * (s.H.Kg - .5f * s.F.Draft) / (G * gm) * Plane(v, k.L), -.25f, .25f); Bob(s, heel, MathF.Abs(v));
    }
    // 快艇滑起来以后靠船底的斜面撑着，转弯不往外倒，反而往里压一点；水翼艇也一样。看弗劳德数：排水航行 1，一般驱逐舰到不了 .7
    static float Plane(float v, float l) => 1 - 1.25f * M0.Ss(.7f, 1.3f, MathF.Abs(v) / MathF.Sqrt(G * l));
    static void Speed(SeaShip s) { var (sh, ch) = MathF.SinCos(s.P.Dir); s.Vel = new Vector3(sh * s.Way.V + ch * s.Way.Side, 0, ch * s.Way.V - sh * s.Way.Side); }

    // ---- 帆 ----
    // 帆还剩几成、中心偏到哪：按每根桅占的份、断没断、帆破了几成
    static void Rig(SeaShip s)
    {
        var ms = s.Masts; float a = 0, z = 0, all = 0; for (int i = 0; i < ms.Length; i++) { ref readonly var d = ref s.H.Masts[i]; ref readonly var q = ref ms[i]; float f = d.Share * M0.Clamp01(q.SailK) * (q.Down switch { 0 => 1, 1 => .45f, _ => 0 }); a += f; z += f * d.P.Z; all += d.Share; }
        if (all <= 0) { s.Canvas = M0.Clamp01(s.W.SailK); s.CanvasZ = 0; return; } s.Canvas = a / all; s.CanvasZ = a > 1e-3f ? z / a - s.Keel.Fore : 0;
    }
    static float SailY(SeaShip s) { float y = 0, a = 0; for (int i = 0; i < s.Masts.Length; i++) { ref readonly var d = ref s.H.Masts[i]; if (s.Masts[i].Down > 1) continue; y += d.Share * d.SailY * (s.Masts[i].Down == 1 ? .6f : 1); a += d.Share; } return a > 0 ? y / a : s.H.Fb; }
    float YardWant(SeaShip s, float dir) => Math.Clamp(M0.Wrap(MathF.Atan2(B.Wind.X, B.Wind.Z) - dir) * .5f, -.64f, .64f);   // 帆桁转到船头和下风的正中间，桁索拦着，最多三十七度
    void Sails(SeaShip s, bool dead, float need, float ahead, float side, float e, ref float fx, ref float fy, ref float spin)
    {
        var k = s.Keel; ref var w = ref s.Way; float crew = MathF.Max(.05f, .35f + .65f * s.Manned(Post.Sail)) * (.8f + .3f * s.K.Skill), go = Sailing(s) && !dead ? s.SailTo : 0; w.Sail += Math.Clamp(go - w.Sail, -H * crew / 70, H * crew / (k.Oar ? 45 : 95));                  // 挂帆一分半，收帆快些
        float yard = YardWant(s, s.P.Dir); w.Brace += Math.Clamp(yard - w.Brace, -.022f * crew * H, .022f * crew * H); if (w.Sail * s.Canvas < .005f) { w.Fill = 0; return; }
        float set = Math.Clamp(1.12f - 1.2f * MathF.Abs(yard - w.Brace), .15f, 1), area = k.Sails * s.Canvas * w.Sail * set * Reef(s, Blow()); area *= MathF.Cos(MathF.Min(1, MathF.Abs(s.P.Roll))); Keel.Cloth2(ahead, side, k.Late, out float cx, out float cy);
        // 要多少力挂多少风：多了就松帆，要停就把帆压到桅上（反桁），力气是正着吃风的六成多。顶着风时横帆躲不开，一半的帆还是会贴到桅上往后推；三角帆能放开
        float luff = M0.Mix(.5f, .15f, k.Late), full = cx * area, t = need >= 0 ? cx > 0 ? MathF.Min(1, need / MathF.Max(1, full)) : luff : cx > 0 ? MathF.Max(-.65f, need / MathF.Max(1, full)) : MathF.Min(1, need / MathF.Min(-1, full)); w.Fill += Math.Clamp(t - w.Fill, -.05f * H * crew, .05f * H * crew);
        fx += full * w.Fill; fy -= cy * area * MathF.Max(.12f, MathF.Abs(w.Fill)); if (k.Vm <= 0) w.Power = MathF.Max(0, w.Fill) * w.Sail;
        // 前桅没了船头就往上风转，后桅没了就往下风掉；要走直就得一直压着舵，舵在船尾往下风推，横漂也就大了。帆工还能借船头船尾的帆帮舵一把。船快停了就不图往前走，把前桅的帆压到桅上、后桅的吃满，力臂大得多，卡在风口里一两分钟掉得出来
        float q = .5f * Keel.Air * (ahead * ahead + side * side); float lever = M0.Mix(.075f, .02f, M0.Clamp01((MathF.Abs(w.V) - .3f) / 1.5f)), lop = -cy * area * MathF.Max(.12f, MathF.Abs(w.Fill)) * s.CanvasZ; fy += lop * 2 / k.L; spin += lop + Math.Clamp(e * 3, -1, 1) * q * area * lever * k.L * MathF.Min(1, crew);
    }

    // ---- 桨 ----
    // 两舷各出几成力，负的是倒划或者把桨按在水里拖着。转大弯时里面那舷按桨，外面那舷使劲
    void Oars(SeaShip s, bool dead, float need, float e, ref float fx, ref float spin)
    {
        var k = s.Keel; ref var w = ref s.Way; float v = w.V, both = Row(s, v, 1), cap = Puffed(s), l = M0.Clamp01(s.W.OarL), r = M0.Clamp01(s.W.OarR), brake = MathF.Max(120 * s.T.Rowers, .8f * k.Push) * s.Manned(Post.Oars), eff;
        if (dead || s.OarsIn > B.Tick || both < 1) eff = 0; else if (need >= 0) eff = MathF.Min(cap, need / MathF.Max(1, both * MathF.Max(.25f, (l + r) * .5f))); else eff = MathF.Max(-1, need / MathF.Max(1, v > .3f ? brake * MathF.Min(1, v / 1.5f) : both * .5f));
        // 要走着转：里舷按桨，但是船慢下来就只是不划，免得把船拖停；原地掉头：一舷往前一舷往后
        float pace = s.Helm.Speed, a = eff, b = eff; if (!dead && s.OarsIn <= B.Tick && MathF.Abs(e) > (pace > .3f && v > .8f ? .35f : .25f)) { float tw = Math.Clamp(e * 1.6f, -1, 1), t = MathF.Abs(tw), min = pace < .3f ? -cap * t : -M0.Ss(.50f, .85f, v / MathF.Min(pace, .68f * k.Vm)) * t, max = pace < .3f ? cap * .7f * t : M0.Mix(eff, cap, t); if (tw > 0) { a = min; b = max; } else { a = max; b = min; } }
        float st = H * 1.2f; w.OarL += Math.Clamp(a - w.OarL, -st, st); w.OarR += Math.Clamp(b - w.OarR, -st, st); float fl = Bank(w.OarL) * l, fr = Bank(w.OarR) * r; fx += fl + fr; spin += (fr - fl) * k.Arm;
        float Bank(float q) => q >= 0 ? both * .5f * q : v > .3f ? brake * .5f * q * MathF.Min(1, v / 1.5f) : both * .35f * q;
        float work = v > .5f ? MathF.Max(0, MathF.Max(w.OarL, w.OarR)) : MathF.Max(MathF.Abs(w.OarL), MathF.Abs(w.OarR)), burn = (work - Lasting) / Sprint / (.7f + .5f * s.K.Skill); w.Puff = M0.Clamp01(w.Puff - (burn > 0 ? burn : burn * .5f) * H); w.Power = MathF.Max(0, eff);
        w.Rate = work < .02f ? 0 : 17 + 28 * MathF.Pow(work, .7f); w.Stroke = (w.Stroke + w.Rate / 60 * H) % 1;                                                  // 奥林匹亚斯号长划每分钟三十来桨，冲刺四十五六桨
    }

    // ---- 机器 ----
    // 引水推演与每步行驶共用换车时间和舵令。
    static float EngineSeconds(SeaShip s) => s.Under && !s.T.Nuke ? 6 : s.T.Prop switch { Prop.Diesel => 12, Prop.Steam => 25, _ => 35 };
    static float RudderCommand(Keel k, float error, float turn, float lag, float rudder) => Math.Clamp((error - turn * (lag * .55f + MathF.Abs(rudder) / k.RudRate * .5f)) / .10f, -1, 1) * k.RudMax;
    void Engines(SeaShip s, bool dead, float need, float e, ref float fx, ref float spin)
    {
        var k = s.Keel; ref var w = ref s.Way; float v = w.V, top = Ahead(s, v), astern = (s.Under ? k.PushSub : k.Push) * Back(s) * Alive(s) * (s.S == SState.Sinking ? 0 : 1), rate = H / EngineSeconds(s), want = dead || top <= 0 ? 0 : need >= 0 ? MathF.Min(1, need / top) : MathF.Max(-1, need / MathF.Max(1, astern));
        w.Power += Math.Clamp(want - w.Power, -rate, rate); float f = w.Power >= 0 ? w.Power * top : w.Power * astern - .12f * k.Push * MathF.Min(1, v * MathF.Abs(v) / (k.Vm * k.Vm)); if (w.Power < 0 && v < 0 && MathF.Abs(v) > .4f * k.Vm) f = 0; fx += f;
        // 慢的时候两舷一进一退把船拧过去
        if (k.Arm > 0 && MathF.Abs(e) > .2f && MathF.Abs(v) < .22f * k.Vm && !dead) spin += Math.Clamp(e * 2, -1, 1) * (top + astern) * .25f * k.Arm;
    }

    // ---- 浪里 ----
    // 起伏、纵摇、横摇各是一个带阻尼的摆，浪是推它们的手。每步用摆的精确解走，步长多大都不会越摇越大
    void Swing(SeaShip s, out float y, out float pitch, out float roll) { ref readonly var p = ref s.P; B.Env.Waves.Ride(p.X, p.Z, p.Dir, s.H.L, s.H.B, MathF.Max(0, s.Sub.Depth), B.Ph, out y, out pitch, out roll); float k = Waves.Shoal(B.Map.Depth(p.X, p.Z)); y = y * k + s.H.Dr - s.F.Draft - s.Sub.Depth; pitch *= k; roll *= k; }
    void Bob(SeaShip s, float heel, float v)
    {
        ref var p = ref s.P; ref var w = ref s.Way; var d = s.H; var k = s.Keel; Swing(s, out float y, out float pt, out float rl);
        // 进水的歪和纵倾是损伤那一组算好的（它自己有快慢），这里整个跟着挪，只有浪和风压出来的那一份才照摆来晃
        float dl = Math.Clamp(s.F.List - s.ListWas, -.02f, .02f), dt = Math.Clamp(s.F.Trim - s.TrimWas, -.01f, .01f); s.ListWas += dl; s.TrimWas += dt; p.Roll += dl; p.Pitch += dt; heel *= MathF.Max(0, MathF.Cos(s.ListWas)); rl *= .85f;
        float dr = MathF.Max(.2f, s.F.Draft), mass = MathF.Max(1, s.F.Mass), area = MathF.Max(1, d.At(d.Area, dr)), gm = MathF.Max(.05f, s.F.Gm), gl = MathF.Max(d.L * .2f, d.At(d.Kb, dr) + d.At(d.Bml, dr) - d.Kg);
        float wh = MathF.Sqrt(WaterRho * G * area / (mass * 2000)), wp = MathF.Sqrt(G * gl / (d.L * d.L * .0625f * 2)), wr = C.TAU * MathF.Sqrt(gm) / (.8f * d.B);   // 附连水大约和船一样重；横摇周期 .8·B/√GM
        y -= s.F.Sink * (d.Dep + d.L * .1f);
        // 横摇的阻尼取复仇号的实测（大英百科 1911）：装了舭龙骨的船每摆一次少 .065Θ+.017Θ²，光身的 .012Θ+.0025Θ²；船走着、挂着帆再加
        bool keel = s.T.Hull is Hull0.Steel; float big = MathF.Abs(p.Roll - s.ListWas - rl - heel) * (180 / C.PI) + MathF.Abs(w.RollV) / wr * (90 / C.PI), z = ((keel ? .065f : .040f) + (keel ? .017f : .008f) * MathF.Min(25, big)) / C.PI + .06f * MathF.Min(1, v / MathF.Sqrt(G * d.L) * 3) + (s.T.Prop == Prop.Sail ? .06f * w.Sail * s.Canvas : 0) + (k.Oar ? .10f * M0.Clamp01((s.W.OarL + s.W.OarR) * .5f) * MathF.Min(1, k.Reach * 2 / d.B) : 0);   // 两排桨叶在水里撑着，晃得慢下来
        if (s.Under) { float sink = (s.Sub.Depth - s.DepthWas) / H; pt += Math.Clamp(MathF.Atan2(sink, MathF.Max(1.5f, v)), -.35f, .35f); } s.DepthWas = s.Sub.Depth;
        Damp(ref p.Y, ref w.HeaveV, y, wh, .35f); Damp(ref p.Pitch, ref w.PitchV, pt + s.TrimWas, wp, .35f); Damp(ref p.Roll, ref w.RollV, rl + heel + s.ListWas, wr, MathF.Min(.9f, z)); if (MathF.Abs(p.Roll - s.ListWas) > 1.1f) { p.Roll = s.ListWas + MathF.CopySign(1.1f, p.Roll - s.ListWas); w.RollV = 0; } float bed = d.Dr - B.Map.Depth(p.X, p.Z); if (p.Y < bed) { p.Y = bed; w.HeaveV = MathF.Max(0, w.HeaveV); }
    }
    static void Damp(ref float x, ref float v, float to, float w, float z)
    {
        float a = x - to, wd = w * MathF.Sqrt(1 - z * z), k = MathF.Exp(-z * w * H); var (sn, cs) = MathF.SinCos(wd * H); float b = (v + z * w * a) / wd; x = to + k * (a * cs + b * sn); v = k * (v * cs - (z * w * b + wd * a) * sn);
    }
}
