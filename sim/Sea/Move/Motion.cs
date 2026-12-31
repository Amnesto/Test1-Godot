using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 航行：风、帆、桨、机器推着走，水拖着，舵把它转过去；浪里起伏摇摆；搁浅。引水、水道、碰撞在同名的几个文件里。
// 一条船按三个自由度走（往前 Way.V、往左 Way.Side、转 Way.Turn），再加起伏、纵摇、横摇三个有固有周期的摆。推力和阻力都是牛，质量是真的，所以加速、滑行、转弯掉速都是算出来的，不是另外写的时间常数
public sealed partial class Motion : SeaMotion
{
    const float H = SeaC.DT, G = 9.81f, WaterRho = Keel.Rho;
    const float Lasting = .30f, Sprint = 60;                                                    // 桨手能一直划下去的力是全力的三成；全力冲刺能撑 Sprint/(1−.3) 秒。奥林匹亚斯号：冲刺近 9 节，长途五六节，正好差 .3 的立方根

    public override void Start()
    {
        { var q = B.Env.Waves; float all = 1e-6f, x = 0, z = 0; for (int i = 0; i < Waves.N; i++) { float e = q.A[i] * q.A[i]; all += e; x += e * q.Dx[i]; z += e * q.Dz[i]; } _runX = x / all; _runZ = z / all; }
        foreach (var s in B.Ships)
        {
            s.Roads = B.Map.Roads(s.H.Dr); s.NoGo = Close(s); ref var w = ref s.Way; ref var p = ref s.P; w.Brace = YardWant(s, p.Dir); s.DepthWas = s.Sub.Depth; Rig(s);
            w.Puff = 1; s.Wish = p.Dir; s.WishV = 99; if (w.V == 0 && s.Plan.Act != Act.Hold && !s.T.Fixed) Underway(s); Swing(s, out float y, out float pt, out float rl); p.Y = MathF.Max(y, s.H.Dr - B.Map.Depth(p.X, p.Z)); p.Pitch = pt; p.Roll = rl; s.A = s.A0 = new Axes(p); s.Q = p; Speed(s); s.Laid();
            if (s.T.Prop == Prop.Sail) s.Tack = (sbyte)(M0.Wrap(p.Dir - Eye()) >= 0 ? 1 : -1);
        }
        for (int k = 0; k < 3; k++) { var r = new Rand(B.Seed, 0, k, Use.SeaWind, 7); _gust[k] = r.F() * C.TAU; _veer[k] = r.F() * C.TAU; }
    }

    // 摆船的没写开场多快：舰队是开着过来的，不是抛着锚。机器和桨按三成多一点的航速，帆船按这个方向跑得出的六成；帆船不可能船头顶着风列队，朝着风口的一律改成贴风走，偏哪边全队一样
    void Underway(SeaShip s)
    {
        ref var w = ref s.Way; ref var p = ref s.P; var k = s.Keel; if (s.T.Prop == Prop.Sail) { float eye = Eye(), off = M0.Wrap(p.Dir - eye), lim = MathF.Max(.7f, s.NoGo); if (MathF.Abs(off) < lim) { p.Dir = M0.Wrap(eye + (off >= -.03f ? lim : -lim)); w.Brace = YardWant(s, p.Dir); s.Plan.Dir = p.Dir; } w.Sail = s.SailTo = .6f; w.Fill = .6f; w.V = .6f * Top(s, p.Dir); }
        else { w.V = .36f * k.Vm; w.Power = .15f; w.OarL = w.OarR = k.Oar ? .15f : 0; } s.Helm.Dir = p.Dir; s.Helm.Speed = w.V;
    }

    // 风自己会摆：方向最多偏六度上下，强弱差一成。只由时刻和种子决定，不抽随机数，倒回去重演也一样
    readonly float[] _gust = new float[3], _veer = new float[3];
    public override void Begin()
    {
        float t = B.T, a = .050f * MathF.Sin(t * (C.TAU / 1640) + _veer[0]) + .034f * MathF.Sin(t * (C.TAU / 610) + _veer[1]) + .020f * MathF.Sin(t * (C.TAU / 173) + _veer[2]), k = 1 + .050f * MathF.Sin(t * (C.TAU / 420) + _gust[0]) + .035f * MathF.Sin(t * (C.TAU / 131) + _gust[1]) + .020f * MathF.Sin(t * (C.TAU / 47) + _gust[2]);
        var w = B.Env.Wind; var (s, c) = MathF.SinCos(a); B.Wind = new Vector3((w.X * c + w.Z * s) * k, 0, (w.Z * c - w.X * s) * k);
    }
    float Eye() => MathF.Atan2(-B.Wind.X, -B.Wind.Z);                                            // 风从哪边来（朝向）
    float Blow() => MathF.Sqrt(B.Wind.X * B.Wind.X + B.Wind.Z * B.Wind.Z);

    // ---- 能出多少力 ----
    // 机器：扭矩差不多不变，船慢的时候推力大一点。Works.Engine 是还剩几成功率，推力按 2/3 次方
    static float Kick(float u) => 1.35f - .35f * Math.Clamp(u, -.4f, 1.3f);
    static float Alive(SeaShip s) { float e = M0.Clamp01(s.W.Engine); return e < .02f ? 0 : MathF.Pow(e, 2 / 3f); }
    // 倒车有几成力：汽轮机只有一组小的倒车轮机（衣阿华 4.4 万马力对 21.2 万，合推力三成半），蒸汽机和柴油机能反转
    static float Back(SeaShip s) => s.Under ? .6f : s.T.Prop switch { Prop.Steam => .6f, Prop.Diesel => .65f, _ => .36f };
    // 机器、桨在这个航速下最大的推力
    float Ahead(SeaShip s, float v)
    {
        var k = s.Keel; if (s.S == SState.Sinking) return 0; if (k.Oar) return Row(s, v, 1) * (s.W.OarL + s.W.OarR) * .5f; if (k.Vm <= 0) return 0;
        if (s.Under && k.PushSub > 0) return k.PushSub * Kick(v / k.VSub) * Alive(s) * (s.T.Nuke || s.Sub.Battery > .01f ? 1 : .12f); return k.Push * Kick(v / k.Vm) * Alive(s) * MathF.Min(1, .6f + .4f * s.Manned(Post.Engine) * 1.5f);
    }
    // 两舷的桨都好、出 e 成力时的推力：桨手的功率有限，船快了力就小；船慢时一桨最多也只有那么大的劲
    float Row(SeaShip s, float v, float e)
    {
        var k = s.Keel; float u = v / k.Vm, man = s.Manned(Post.Oars) * (1 - .35f * M0.Clamp01(s.Men.Tired)), sea = Math.Clamp(1.12f - 3.2f * B.Env.Waves.Hs / MathF.Max(12, s.T.L), .35f, 1); return k.Push * e * man * sea * MathF.Min(1.7f, 1 / MathF.Max(.1f, u));
    }
    static float Puffed(SeaShip s) => M0.Mix(Lasting, 1, M0.Ss(0, .15f, s.Way.Puff));                   // 力气用完以后只划得出长划的力
    // 船重了、歪了、水浅了、浪大了，阻力要加几成。歪过四十五度，上层建筑、烟囱、桅横在水里拖着：衣阿华迎面约四百平方米，½ρ·Cd·A 是船身那份的八倍
    float Load(SeaShip s, float v)
    {
        float m = 1 + 1.6f * MathF.Max(0, s.F.Flood) / MathF.Max(1, s.Mass0) + 2 * MathF.Min(.3f, MathF.Abs(s.F.List)) * MathF.Min(.3f, MathF.Abs(s.F.List)) * 5 + 3 * MathF.Abs(s.F.Trim); if (s.F.Broken) m += 2; m += 8 * M0.Ss(.8f, 1.7f, MathF.Abs(s.F.List)); if (s.Under) return m; float d = B.Map.Depth(s.P.X, s.P.Z); if (d < s.H.L) { d = MathF.Max(d, 1); float f = MathF.Abs(v) / MathF.Sqrt(G * d); m += M0.Ss(.55f, .95f, f) * MathF.Min(1.6f, .3f * s.H.L / d) + .8f * M0.Ss(.45f, .95f, s.F.Draft / d); } return m;
    }
    // 迎着浪几成：1 正顶着，−1 顺着，0 横着。风浪和涌来的方向常常不一样，按各道浪的能量合起来算
    float _runX, _runZ; float Into(float dir) => -(MathF.Sin(dir) * _runX + MathF.Cos(dir) * _runZ);
    // 顶着浪：浪推着船头，每秒撞掉的动量。规则波里的增阻约是 ρg·ζ²·B²/L 的几倍，和浪长对船长之比有关
    float Slap(SeaShip s, float dir) { if (s.Under) return 0; float c = Into(dir), hs = B.Env.Waves.Hs; return WaterRho * G * hs * hs * .2f * s.H.B * s.H.B / s.H.L * Math.Clamp(.25f + .75f * c, 0, 1); }
    // 浪大时船长自己会收油：船头砸水、上浪。看有义波高对船长之比，顶浪最厉害
    float Sea(SeaShip s, float dir) { if (s.Under) return 1; float c = Into(dir); return Math.Clamp(1.18f - 9 * B.Env.Waves.Hs / s.H.L * (.5f + .5f * MathF.Max(0, c)), .35f, 1); }
    static float Reef(SeaShip s, float u) { float t = s.Keel.Gale; return u > t ? t * t / (u * u) : 1; }      // 风再大就缩帆，吃到的风力不再增加

    // ---- 舰长问的 ----
    // 全力往 dir 走，最后能稳在多快
    public override float Top(SeaShip s, float dir)
    {
        var k = s.Keel; if (s.S == SState.Sinking || s.T.Fixed) return 0; float u = Blow(), off = M0.Wrap(dir - Eye()), a = MathF.Cos(off) * u, c = MathF.Sin(off) * u, sail = Sailing(s) ? k.Sails * s.Canvas * Reef(s, u) : 0, oar = k.Oar ? Puffed(s) : 1, slap = Slap(s, dir), lo = 0, hi = 1.45f * MathF.Max(k.Vm, MathF.Max(k.VSail, k.VSub)), load = Load(s, .7f * hi); bool sub = s.Under;
        if (sub) hi = MathF.Min(hi, 1.4f * k.VSub); for (int i = 0; i < 13; i++) { float v = (lo + hi) * .5f; if (Net(s, k, v, oar, sail, a, c, slap, load, sub) > 0) lo = v; else hi = v; }
        float top = lo; if (k.Vm > 0) top = MathF.Min(top, MathF.Max(k.Vm, k.VSail) * Sea(s, dir)); return top < .05f ? 0 : top;
    }
    float Net(SeaShip s, Keel k, float v, float oar, float sail, float a, float c, float slap, float load, bool sub)
    {
        float f = Ahead(s, v) * oar - (sub ? k.RSub(v) : k.R(v)) * load - slap * M0.Clamp01(v / MathF.Max(1, .3f * MathF.Sqrt(G * k.L))); if (sub) return f; f -= k.Aero(a + v) * .8f; if (sail > 0) { Keel.Cloth2(a + v, c, k.Late, out float x, out _); f += x * sail; } return f;
    }
    // 帆是不是主要的动力：帆船总是；桨帆船打仗不用帆；蒸汽船机器坏了、桅还在，才把帆挂起来
    static bool Sailing(SeaShip s) => s.T.Prop == Prop.Sail || s.Keel.Sails > 0 && (s.T.Prop == Prop.Steam ? s.W.Engine < .15f : s.SailTo > 0);
    // 贴着风走，最合算的是离风多少：连横漂一起算，往上风赶得最快的那个角度。开局按那时的风算一次
    float Close(SeaShip s)
    {
        if (s.T.Prop != Prop.Sail) return 0; float best = 0, at = 1.17f, eye = Eye(), u = Blow(); if (u < .5f) return at;
        for (float a = .72f; a < 1.5f; a += .03f) { float v = Top(s, eye + a); if (v <= 0) continue; Keel.Cloth(u, a, v, s.Keel.Late, out _, out float fy); float d = Slip(s.Keel, v, fy * s.Keel.Sails * Reef(s, u)), g = v * MathF.Cos(a) - d * MathF.Sin(a); if (g > best) { best = g; at = a; } }
        if (best < .02f) { best = 0; for (float a = 1; a < 1.75f; a += .05f) { float v = Top(s, eye + a), g = v * (1.35f - .55f * a); if (g > best) { best = g; at = a; } } }             // 根本赶不上风的：别顶着干耗，横着风走，至少船是活的
        return at;
    }
    // 被 f 牛的侧推力推着，稳下来每秒往下风漂多少
    static float Slip(Keel k, float v, float f) { float q = .5f * WaterRho * k.Lat, a = q * k.C2, b = q * k.C1 * MathF.Abs(v), m = MathF.Abs(f), r = (-b + MathF.Sqrt(b * b + 4 * a * m)) / (2 * a); return f < 0 ? -r : r; }
    public override bool Path(SeaShip s, float x, float z, out float dir, out float left) => s.Roads.Path(s.P.X, s.P.Z, x, z, .3f * s.H.L + .5f * s.H.B, out dir, out left);   // 纯函数，不记路，哪个线程都能问
    public override float TurnR(SeaShip s, float v) => s.Keel.Circle(v, s.TurnK) / Math.Clamp(s.W.RudderJam ? .3f : s.W.Rudder, .25f, 1);
}
