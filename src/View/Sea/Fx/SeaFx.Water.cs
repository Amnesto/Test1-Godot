using System;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 水面上的：水柱、跳弹、鱼雷入水和航迹、水雷、深水炸弹、下潜冒的气
public sealed partial class SeaFx
{
    // ---- 水柱多高多快 ---- 上升按真的重力：29 米要 2.43 秒到顶。web 真：网页版的钟，水跟着船和炮快一倍（×.52），只给回归用
    public static float Rise(float H, bool web = false) => MathF.Sqrt(2 * H / 9.8f) * (web ? .52f : 1); public static float Total(float H, bool web = false) => Rise(H, web) * 2.6f;
    // 落水的弹激起多高：重弹 305 毫米约 50 米，380 毫米约 68 米，460 毫米约 83 米（日德兰、萨马岛的照片和报告是 40 到 90 米）；圆弹慢、入水浅，32 磅约 5 米
    public static float Tall(AmmoDef a) => a.Shape == DragShape.Sphere || a.Sticks || a.V0 < 200 ? 1.9f * MathF.Pow(MathF.Max(.01f, a.M), .36f) : 5.2f * MathF.Pow(MathF.Max(.01f, a.M), .38f);

    // 二战几国的主力舰往弹帽里装染料，几条船一起打一个目标时各认各的水柱：同一方里按大舰的次序排开颜色
    int Dye(SeaShip s)
    {
        if (s.K.EraI is not (15 or 16) || s.K.N.Nat is not ("xu" or "xj" or "xb" or "xf" or "va" or "vb") || s.T.Disp < 6000) return 0; bool big = false; foreach (ref readonly var m in s.H.Mounts.AsSpan()) if (m.Gun >= 0 && S.Db.Guns[m.Gun].Cal >= 150) big = true; if (!big) return 0; int n = 0; foreach (var q in S.Ships) { if (q == s) break; if (q.Fac == s.Fac && q.T.Disp >= 6000) n++; }
        return n == 0 ? 0 : (int[])[0xf0a868, 0x7fb0f0, 0xf08a80, 0x8fd88a, 0xe8dc78, 0xc79be8] is var c ? c[(n - 1) % c.Length] : 0;                       // 头一条照例不染，留白的
    }

    void Splash(in Ev e, Vector3 P)
    {
        var a = Am(e.C); if (a == null) return; float H = Tall(a), D = Eye(P); if (D > H * 900 + 400) return; if (a.Sticks || a.M < .05f) { if (D < 500) Drop(P, .5f, .12f); return; } int n = (int)e.G;
        if (n > 1) { float far = 4 + 3 * R(); for (int i = 0, m = Math.Min(n, D < 1500 ? 9 : 4); i < m; i++) { var p = P + new Vector3(C() * far * 3, 0, C() * far * 3); p.Y = S.WaterY(p.X, p.Z); Column(p, H * (.8f + .4f * R()), 0, 0, D, _t + R() * .25f); } return; }
        float w = Tnt(a); bool boom = w > 0 && a.Fuze == 1; int id = Ship(e.A), dye = id >= 0 && Mm(a) >= 140 && !boom ? _k[id].Dye : 0; Column(P, H * (.86f + .28f * R()) * (boom ? .78f : 1), boom ? Cl(.35f + w * .03f, .4f, .9f) : 0, dye, D, _t);
    }
    // 一根水柱和它底下的白沫、顶上散开的雾。矮的画成几粒水沫就够
    void Column(Vector3 p, float H, float dark, int dye, float D, float t, float fat = 1, Vector2 lean = default)
    {
        float W = (.092f * H + .35f) * fat, up = Rise(H); if (H < 1.2f) { Drop(p, H, .3f, t); return; } Smoke.Spout(p, H, W, up, t, dark, dye, lean); if (H > 9 && D < 6000) Smoke.Spout(p + new Vector3(C() * W * 1.5f, 0, C() * W * 1.5f), H * (.45f + .3f * R()), W * .85f, up * .8f, t + .10f * up, dark, dye, new Vector2(C(), C()) * H * .25f);     // 大的水柱旁边总有一根矮的
        if (D < 5000) Foam.Add(Foam.Patch, p.X, p.Z, R() * 6.28f, W * 1.6f, W * 5, W * 1.6f, W * 5, 6 + 2.2f * MathF.Sqrt(H), .85f, t + .05f * up, tint: dye); if (D < 1300) for (int i = 0, n = Few(2 + H * .12f); i < n; i++) Drops(p, MathF.Sqrt(19.6f * H) * .72f, W, t);
        if (H > 6 && D < 9000) for (int i = 0, n = D < 2500 ? Few(1 + H * .05f) : 1; i < n; i++) { float h = H * (.35f + .5f * R()); Smoke.Add(new Vector3(p.X + C() * W, p.Y + h, p.Z + C() * W), new Vector3(C() * 1.6f, .6f, C() * 1.6f), up * 2.2f + 3 * R(), W * .8f, W * (2.1f + R()), Smog.Mist, .30f, t + up * (.75f + .3f * R()), dye); }
    }
    void Drops(Vector3 p, float v, float W, float t = -1) { float a = R() * 6.283f, u = .25f + .55f * R(); Smoke.Add(p + new Vector3(MathF.Cos(a), .1f, MathF.Sin(a)) * W * .6f, new Vector3(MathF.Cos(a) * v * .30f * (.5f + R()), v * u, MathF.Sin(a) * v * .30f * (.5f + R())), MathF.Max(.5f, 2 * v * u / 9.8f), .18f * W + .05f, .5f * W + .2f, Smog.Water, .62f, t < 0 ? _t : t); }
    // 小东西掉进水里
    void Drop(Vector3 p, float H, float W, float t = -1) { if (t < 0) t = _t; float v = MathF.Sqrt(19.6f * H); p.Y = S.WaterY(p.X, p.Z); if (H > 1) Smoke.Spout(p, H, W, Rise(H), t); for (int i = 0; i < 2; i++) Smoke.Add(p, new Vector3(C() * v * .5f, v * (.5f + .4f * R()), C() * v * .5f), 2 * v / 9.8f, W * .5f, W * 1.2f + .1f, Smog.Water, .55f, t); if (H > 1 && Eye(p) < 900) Foam.Add(Foam.Patch, p.X, p.Z, R() * 6, W, W * 4, W, W * 4, 5, .6f, t); }

    // 贴着水面跳起来的弹：往前掠出去一道低低的水帘
    void Skip(in Ev e, Vector3 P)
    {
        var a = Am(e.C); if (a == null) return; float D = Eye(P); if (e.B != 2) { Sparks(P, G(e.V).Normalized(), 6); return; } if (D > 3500) return; float H = Tall(a); var v = G(e.V); v.Y = 0; v = v.Normalized(); for (int i = 0, n = Few(D < 900 ? 6 : 2); i < n; i++) { float u = (i + R()) / n; Smoke.Add(P + v * u * H * 1.2f, v * (7 + 16 * u) + new Vector3(C() * 3, 2 + H * .7f * (1 - u * .6f), C() * 3), .7f + .7f * R(), .15f + H * .05f, .5f + H * .16f, Smog.Water, .6f, _t + u * .04f); }
        if (D < 1500) Foam.Add(Foam.Patch, P.X + v.X * H, P.Z + v.Z * H, MathF.Atan2(v.X, v.Z), H * .5f, H * 2.6f, H * .15f, H * .5f, 5, .55f, _t);
    }

    // 炸在水面上的弹（水柱已经有了）：一团黑褐的烟，碎片打得四周一片白点
    void Boom(Vector3 P, float kg, AmmoDef a) { float D = Eye(P), k = MathF.Cbrt(MathF.Max(.02f, kg)); if (D > 14000) return; bool pot = a?.Look is "pot" or "jet"; Glow(P + new Vector3(0, .5f, 0), new Vector3(C(), 1, C()).Normalized(), MathF.Max(1.5f + 1.7f * k, D * .0013f), 22, _t); if (pot) { for (int i = 0; i < Few(9); i++) Smoke.Add(P + Rv(2.5f), new Vector3(C(), 1.6f, C()), 1.2f + 2 * R(), .4f, 1.3f, Smog.Flame, .9f, _t + R()); return; }
        if (D < 6000) for (int i = 0, n = Few(D < 1500 ? 3 + k : 1); i < n; i++) Smoke.Add(P + new Vector3(C() * k, .5f + k * R(), C() * k), new Vector3(C() * 5 * k, 2 + 3 * k * R(), C() * 5 * k), 5 + 5 * R(), .5f * k, (1.7f + 1.3f * R()) * k, a is { Smoke: true } ? Smog.Grey : Smog.Black, .5f, _t + .03f); }
    // 高射炮弹在天上炸开：一闪，一朵黑烟，慢慢散开飘走
    // 高炮弹炸开是一小团紧实的黑烟，挂在天上慢慢散
    void Air(Vector3 P, float kg, AmmoDef a)
    {
        float D = Eye(P), k = MathF.Cbrt(MathF.Max(.05f, kg)); if (D > 16000) return; Glow(P, Rv(2).Normalized(), MathF.Max(1.4f + 1.6f * k, D * .0012f), 20, _t); float s = 1.1f + 1.2f * k, L = 12 + 9 * R(); bool white = a is { Smoke: true }; for (int i = 0, n = D < 1500 ? 5 : D < 4000 ? 2 : 1; i < n; i++) Smoke.Add(P + Rv(s * .55f), Rv(2.2f * k), L * (.8f + .4f * R()), s * (i == 0 ? 1.1f : .7f), s * (i == 0 ? 2.8f : 1.7f + R()), white ? Smog.White : i % 2 == 0 ? Smog.Black : Smog.Grey, i == 0 ? .85f : .55f, _t); if (D < 900) for (int i = 0; i < Few(6); i++) Smoke.Add(P, Rv(120), .25f + .3f * R(), .05f, .03f, Smog.Spark, .9f, _t);
    }

    // ---- 水下炸的 ---- 先是冲击波把水面抽白一圈，鼓起一个白丘，跟着几股水从中间冲出来；越深冲得越矮，太深只翻一片白
    void Deep(Vector3 P, float kg, float depth)
    {
        float D = Eye(new Vector3(P.X, 0, P.Z)); if (D > 16000) return; float c = MathF.Cbrt(MathF.Max(.3f, kg)), f = Cl(1.12f - depth / (13 * c), 0, 1), H = 5.4f * c * f, y = S.WaterY(P.X, P.Z), d0 = depth * .0025f, lag = d0 + .18f + depth * .016f; var p = new Vector3(P.X, y, P.Z);
        if (f > .02f) Foam.Add(Foam.Ring, P.X, P.Z, R() * 6, 3 * c, 13 * c, 3 * c, 13 * c, .75f, .85f * MathF.Sqrt(f), _t + d0); Foam.Add(Foam.Patch, P.X, P.Z, R() * 6, 2.5f * c, 6.5f * c, 2.5f * c, 6.5f * c, 20 + 8 * R(), .9f, _t + lag * .7f); Foam.Add(Foam.Boil, P.X, P.Z, 0, 2 * c, 5 * c, 2 * c, 5 * c, 14, .8f, _t + lag);
        if (H < 1.5f) return; float dome = (.9f + 1.5f * f) * c; for (int i = 0, m = D < 5000 ? Few(13) : 4; i < m; i++) { float a = i * 2.4f + R(), u = MathF.Sqrt((i + .5f) / m), h = 1 - u * u; Smoke.Add(p + new Vector3(MathF.Cos(a) * u * 2.2f * c, -.25f * c, MathF.Sin(a) * u * 2.2f * c), new Vector3(MathF.Cos(a) * u * .45f, (.8f + 3.0f * h) * f, MathF.Sin(a) * u * .45f) * c, 1.3f + .9f * h + .4f * R(), .85f * c, dome * (.75f + .45f * h), Smog.Mist, .46f + .2f * h, _t + d0 + .06f + .10f * u); } Quake(p, .10f * c, 260); float dk = .25f + .3f * f; Smoke.Spout(p, H, .15f * H + .5f * c, Rise(H), _t + lag, dk); int n = D < 5000 ? 5 : 3; float a0 = R() * 6.28f; for (int i = 0; i < n; i++) { float a = a0 + i * 6.283f / n + C(), h = H * (.45f + .4f * R()); var q = new Vector2(MathF.Cos(a), MathF.Sin(a)); Smoke.Spout(p + new Vector3(q.X, 0, q.Y) * c * .8f, h, .11f * h + .3f * c, Rise(h), _t + lag + .12f * R(), dk * .8f, 0, q * h * .42f); }
        if (D < 6000) for (int i = 0, m = Few(5); i < m; i++) Smoke.Add(p + new Vector3(C() * 2 * c, H * (.2f + .6f * R()), C() * 2 * c), new Vector3(C() * 4, 1, C() * 4), 6 + 4 * R(), c * .7f, c * (1.9f + R()), Smog.Mist, .32f, _t + lag + Rise(H) * (.6f + .5f * R())); if (D < 1500) for (int i = 0, m = Few(10); i < m; i++) Drops(p, MathF.Sqrt(19.6f * H) * .85f, c, _t + lag);
    }
    // 鱼雷、水雷顶在船壳上炸：水贴着船舷往上冲，比桅还高，里头裹着烟和碎铁
    void Under(Vector3 P, float kg, int id, int ship)
    {
        float D = Eye(P); if (D > 26000) return; float c = MathF.Cbrt(MathF.Max(1, kg)), H = 7.4f * c, y = S.WaterY(P.X, P.Z); var p = new Vector3(P.X, y, P.Z); var o = ship >= 0 ? new Vector3(P.X - S.At[ship].Origin.X, 0, P.Z - S.At[ship].Origin.Z) : default; if (ship >= 0) { var x = S.At[ship].Basis.X; x.Y = 0; o = x.Normalized() * MathF.Sign(o.Dot(x)); }
        Quake(p, .22f * c, 420); Lamps.Spot(p + new Vector3(0, 2, 0) + o * 2, 3 * c, 9, new Vector3(1, .72f, .42f), _t, .10f); if (D < 9000) for (int i = 0; i < 3; i++) Smoke.Add(p + o * 2 + new Vector3(C() * c, 1.5f, C() * c), new Vector3(C() * 8, 14 + 10 * R(), C() * 8) + o * 5, .45f + .3f * R(), .5f * c, 1.3f * c, Smog.Ball, .9f, _t + .02f);
        Foam.Add(Foam.Ring, P.X + o.X * 3, P.Z + o.Z * 3, 0, 2 * c, 9 * c, 2 * c, 9 * c, .7f, .9f, _t); Foam.Add(Foam.Patch, P.X + o.X * c, P.Z + o.Z * c, R() * 6, 2.5f * c, 6 * c, 2 * c, 5 * c, 24, .95f, _t + .2f); Foam.Add(Foam.Boil, P.X + o.X * c, P.Z + o.Z * c, 0, 2 * c, 4 * c, 2 * c, 4 * c, 18, .8f, _t + .3f);
        var q = p + o * .5f * c; Smoke.Spout(q, H, .105f * H + 1, Rise(H) * .92f, _t + .04f, .42f, 0, new Vector2(o.X, o.Z) * H * .12f); for (int i = 0; i < 3; i++) { float h = H * (.5f + .35f * R()); Smoke.Spout(q + new Vector3(C(), 0, C()) * 1.6f * c, h, .12f * h, Rise(h), _t + .08f + .2f * R(), .55f, 0, new Vector2(o.X + C(), o.Z + C()) * h * .35f); }
        if (D < 9000) for (int i = 0, n = Few(D < 3000 ? 15 : 5); i < n; i++) Smoke.Add(q + new Vector3(C() * 1.6f * c, H * .55f * R(), C() * 1.6f * c), new Vector3(C() * 6, 5 + 7 * R(), C() * 6), 9 + 9 * R(), 1.1f * c, (2.6f + 1.4f * R()) * c, i % 3 != 0 ? Smog.Mist : Smog.Grey, .34f, _t + .3f + 1.6f * R()); if (D < 2500) { for (int i = 0, n = Few(16); i < n; i++) Smoke.Add(q, new Vector3(C() * 26, 16 + 24 * R(), C() * 26) + o * 7, 2.4f + 2 * R(), .10f, .32f, Smog.Chip, 1, _t + .05f); for (int i = 0, n = Few(14); i < n; i++) Drops(q, MathF.Sqrt(19.6f * H) * .8f, c, _t + .1f); }
        // 冲上去的水整片砸回甲板和海面
        for (int i = 0; i < 6; i++) { var f = q + new Vector3(C() * 5 * c, 0, C() * 5 * c) + o * 2 * c; After(1.5f * Rise(H) + 1.4f * R(), () => { if (Eye(f) < 3000) Drop(f, 2.4f, .9f); }); }
    }

    void TorpGo(in Ev e, Vector3 P)
    {
        float D = Eye(P); if (D > 6000) return; var v = G(e.V); v.Y = 0; v = v.LengthSquared() > .1f ? v.Normalized() : Vector3.Forward; int id = Ship(e.A); if (id < 0) { Drop(new Vector3(P.X, 0, P.Z) + v * 6, 8, 1.8f); for (int i = 0; i < Few(6); i++) Drops(new Vector3(P.X, 0, P.Z) + v * 6, 9, 1.4f); return; }
        if (S.B.S[id].Depth > 1) { Foam.Add(Foam.Boil, P.X, P.Z, 0, 1.5f, 6, 1.5f, 6, 9, .8f, _t); return; }                                                      // 水下发射管冒出来的一团气
        for (int i = 0; i < Few(4); i++) Smoke.Add(P + v * R(), v * (5 + 6 * R()) + new Vector3(0, .5f, 0) + Lead(id), 2.5f + 2 * R(), .3f, 1.9f, Smog.Grey, .34f, _t); var q = P + v * 9; float t = _t + MathF.Sqrt(MathF.Max(.1f, P.Y) / 4.9f); Column(new Vector3(q.X, S.WaterY(q.X, q.Z), q.Z), 4.5f, 0, 0, D, t, 2.2f);
    }
    void ChargeGo(in Ev e, Vector3 P)
    {
        float D = Eye(P); if (D > 7000 || (uint)e.C >= (uint)S.Db.Charges.Length) return; var c = S.Db.Charges[e.C]; var v = G(e.V); var d = v.LengthSquared() > 1 ? v.Normalized() : Vector3.Up; if (c.Range < 20) { return; } bool rocket = c.Range > 700; int n = Math.Max(1, (int)e.F);
        if (rocket) { Glow(P - d, -d, 2.6f, 18, _t); for (int i = 0; i < Few(4); i++) Smoke.Add(P - d * 1.5f, -d * (6 + 10 * R()) + Rv(4) + Lead(Ship(e.A)), 4 + 4 * R(), .6f, 3.6f, Smog.White, .42f, _t); }
        else { Glow(P, d, 1.7f, 15, _t); for (int i = 0; i < Few(3); i++) Smoke.Add(P, d * (4 + 7 * R()) + Lead(Ship(e.A)), 3 + 3 * R(), .35f, 2.3f, Smog.Grey, .36f, _t); }
    }
    // 下潜：压载水柜的通气口往上喷水雾，两舷冒泡；上浮：把水往外吹，艇身四周翻白
    void Vent(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (id < 0 || Eye(P) > 4000) return; var t = S.At[id]; float L = S.Ships[id].H.L, B = S.Ships[id].H.B; bool dive = e.T == EvT.Dive && e.F > .5f; for (int i = 0; i < 8; i++) { float z = (i / 7f - .5f) * L * .8f; var p = t * new Vector3((i & 1) * 2 * B * .3f - B * .3f, 0, z); p.Y = S.WaterY(p.X, p.Z) + .3f; if (dive) Smoke.Spout(p, 3.4f + 2 * R(), .7f, 1.1f, _t + i * .12f); Foam.Add(Foam.Boil, p.X, p.Z, t.Basis.GetEuler().Y, 3, L * .10f, 2, 5, 12 + 5 * R(), .7f, _t + i * .1f); if (i % 2 == 0) Smoke.Add(p, new Vector3(C() * 3, 2 + R(), C() * 3), 3 + 2 * R(), .6f, 2.6f, Smog.Mist, .35f, _t + i * .12f); }
    }
}
