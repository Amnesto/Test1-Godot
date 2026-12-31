using System.Collections.Generic;
using System;
using Era.Sim;
using Godot;

namespace Era.View;

// 枪、炮、爆炸、泥土、水花各冒什么。数字照抄网页版 fx.js、w1_view.js，加了火球、碎块和真实的灯
public sealed partial class FxPart
{
    float _bl;                                                                   // 近几秒爆炸了多少（按威力折算），越多每一颗越省

    // 烟太多时变成“少而大”：返回每团烟放大多少，0 表示这一团不出
    float Thin() { float l = Smoke.Load; if (l < .62f) return 1; float k = MathF.Max(.22f, 1 - (l - .62f) * 2.1f); return R() < k ? MathF.Pow(k, -.42f) : 0; }

    void ShotFx(in Ev e, Vector3 P, Vector3 d, bool unit)
    {
        var a = Ammo(e.C); var U = unit ? _s.Units[e.A] : null; bool rig = U?.Cls is Cls.Veh or Cls.Air; int man = By(e); if (a?.Look == "flame") { Jet(P, d, 0); return; } if (a is { Look: "rocket" or "missile" } && U?.Cls != Cls.Air) { Launch(P, d, a, man); return; }
        if (a is { Look: "grenade" or "mortar", V0: > 40 }) { Pop(P, d, man); return; }
        if (a != null && (a.Sticks || a.V0 is > 0 and < 120)) return;                         // 弓弩、投石、手榴弹：没有火光
        float D = Eye(P), dt = R() * .05f; if (D > 2600) return; bool far = D > 220; bool black = a?.Smoke ?? unit && U.Era.Gen == Gen.Classic; float cal = a?.DRef ?? .008f;
        bool buck = a?.Look == "ball" && !black, pistol = a is { V0: < 480, DRef: < .0125f }, heavy = cal > .0105f && !pistol; var aim = d; // 手枪弹有 11.5 毫米粗的，也只是手枪；霰弹一次出去九颗，只有一下
        // 消声枪在近处留一小股气体。按实际持枪人识别，同班普通机枪仍有完整火光。
        if (man >= 0 && (uint)_s.B.Arm[man] < (uint)PhysDb.Get.Weapons.Length && PhysDb.Get.Weapons[_s.B.Arm[man]]?.Sound is "m4sd" or "m250sd")
        {
            if (!far && Held(man, P, aim, out var tip, out var axis, out _))
                Smoke.Add(tip + axis * .03f, axis * 1.8f + Vector3.Up * .24f, .72f, .036f, .21f, Puffs.White, .064f, _t + dt);
            return;
        }
        // 连发报一次：照发数和射速一下一下闪，火光跟着枪口走（枪在转、人在走），远处隔几发闪一下
        if (unit && e.G > 0 && e.F > 1 && !buck && U.K.Modern)
        {
            for (int i = _rat.Count - 1; i >= 0; i--) if (_rat[i].Un == e.A && _rat[i].Man == e.B) _rat.RemoveAt(i);
            _rat.Add(new Rat { Un = e.A, Man = e.B, Gun = U.K.Mg && man < 0, Hand = man >= 0, N = (int)e.F, St = far ? 4 : e.G < .06f && (man < 0 || D > 100) ? 2 : 1, G = e.G, T0 = _t, S = heavy ? 1.4f : pistol ? .8f : 1, P = man >= 0 ? P - _s.Man(man) : P, D = d }); return;
        }
        bool hand = Held(man, P, aim, out var p, out d, out _); if (!hand) man = -1; else if (!far && !black) dt *= .3f;
        if (black) { if (cal > .03f) Jing(p, d, dt, man, aim); else Musket(hand ? p : P + d * .25f, d, dt, far, man, aim); return; }
        if (rig || heavy) { Mg(P, d, dt, cal > .0145f ? 1.5f : 1, far, man, aim, p); return; }
        Lamps.Flash(hand ? p : P + d * .2f, d, pistol ? .4f : buck ? .8f : .55f, far ? 12 : 8, _t + dt, man, aim); if (!far && R() < (pistol ? .15f : buck ? .6f : .3f)) Smoke.Add(p + d * (hand ? .05f : .3f), d * (3 + R() * 2) + new Vector3(0, .3f, 0), 1.1f + R() * .8f, .08f, .55f + R() * .25f, Puffs.White, .13f, _t + dt);
    }
    // 枪榴弹、掷弹筒、榴弹发射器：嘴上一小团，后面什么也没有
    void Pop(Vector3 P, Vector3 d, int man) { if (!Held(man, P, d, out var p, out var b, out _)) man = -1; Lamps.Flash(p, b, .45f, 10, _t, man, d); if (Eye(P) < 260) for (int i = 0; i < 3; i++) Smoke.Add(p, b * (2 + R() * 3) + Rv(1), 1.4f + R(), .10f, .7f, Puffs.White, .24f, _t); }
    // 黑火药步枪：一闪，一小团急喷，一大团慢慢铺开、连成烟墙，火门上还有一缕。man 有数时 p 就是膛口，机头在它后面一米
    void Musket(Vector3 p, Vector3 d, float dt, bool far, int man = -1, Vector3 aim = default)
    {
        bool hand = man >= 0; float t = _t + dt; Lamps.Flash(p, d, .75f, far ? 16 : 9, t, man, aim); if (!far) Smoke.Add(p + d * (hand ? .08f : .2f), d * (4.2f + R() * 2.5f) + new Vector3(C() * .5f, .15f + R() * .3f, C() * .5f), 2.6f + R() * 1.6f, .14f, .95f + R() * .4f, Puffs.White, .62f, t);
        float k = Thin(); if (k > 0) { float v = 2.4f + R() * 3.2f; Smoke.Add(p + d * (hand ? .15f : .25f) - new Vector3(0, hand ? 0 : .1f, 0), d * v + new Vector3(C() * .9f, .18f + R() * .32f, C() * .9f), 17 + R() * 17, .26f, (2.3f + R() * 1.5f) * k, Puffs.White, .40f + .14f * R(), t); }
        if (!far && R() < .5f) Smoke.Add(p - d * (hand ? 1.02f : .8f) + new Vector3(0, .05f, 0), new Vector3(C() * .4f, .7f, C() * .4f), 3 + R() * 2, .06f, .5f, Puffs.White, .34f, t);
    }
    // 抬枪、小炮
    void Jing(Vector3 p, Vector3 d, float dt, int man = -1, Vector3 aim = default)
    {
        float t = _t + dt; Lamps.Flash(p, d, 1.5f, 18, t, man, aim); for (int i = 0; i < 8; i++) { float v = 2.4f + R() * 8 * (i / 8f + .25f), k = Thin(); if (k > 0) Smoke.Add(p + d * ((man >= 0 ? .1f : .3f) + i * .1f) + new Vector3(0, (R() - .4f) * .2f, 0), d * v + new Vector3(C() * 1.6f, .35f + R() * .8f, C() * 1.6f), 12 + R() * 12, .28f, (1.7f + R() * 1.5f) * k, Puffs.White, .42f + R() * .16f, t); }
    }
    // 正在打的一串。Gun 架着的机枪，枪口问 RigPart；Hand 手里的枪，P 存的是枪口离这个人脚下多远，人走枪也走
    struct Rat { public int Un, Man, I, N, St; public bool Gun, Hand; public float G, T0, S; public Vector3 P, D; } readonly List<Rat> _rat = [];
    void Rattles(Stage s)
    {
        for (int k = _rat.Count - 1; k >= 0; k--)
        {
            var q = _rat[k]; if (_t - q.T0 > q.N * q.G + 1 || _t < q.T0) { _rat.RemoveAt(k); continue; } bool due = false; while (q.I < q.N && q.T0 + q.I * q.G <= _t) { q.I += q.St; due = true; } if (q.I >= q.N) _rat.RemoveAt(k); else _rat[k] = q; if (!due) continue;
            if (q.I > q.St && (s.B.U[q.Un].N <= 0 || q.Man >= 0 && q.Man < s.B.Alive.Length && (s.B.Alive[q.Man] != 1 || q.Hand && s.B.Up[q.Man] == 0 && s.B.V[q.Man] < .1f && s.B.In[q.Man] < 0))) { if (q.I < q.N) _rat.RemoveAt(k); continue; }           // 射手倒了、缩回去了，后面的就不闪了
            var p = q.P; var d = q.D; int man = -1; float fwd = .06f; if (q.Gun && s.Part<RigPart>() is { } rig && rig.MgTip(q.Un, out var tp, out var td)) { p = tp; d = td; }
            else if (q.Hand) { p += s.Man(q.Man); if (Held(q.Man, p, q.D, out p, out d, out _)) { man = q.Man; fwd = 0; } }
            bool far = Eye(p) > 220; Lamps.Flash(p + d * fwd, d, (q.Hand ? .4f + R() * .25f : .5f + R() * .25f) * q.S, (far ? 12 : 9) * (q.Hand ? .7f + .6f * R() : 1), _t, man, q.D, q.Hand ? MathF.Min(.07f, q.G * q.St * .7f) : 0); if (!far && R() < .12f) Smoke.Add(p + d * (man >= 0 ? .05f : .2f), d * (2.5f + R() * 2) + new Vector3(0, .35f, 0), 1.1f + R() * .8f, .08f, .5f + R() * .25f, Puffs.White, .11f, _t);
        }
    }
    // g 是手里那支枪的膛口，man 小于 0 时不用
    void Mg(Vector3 p, Vector3 d, float dt, float k, bool far, int man = -1, Vector3 aim = default, Vector3 g = default) { bool hand = man >= 0; Lamps.Flash(hand ? g : p + d * .1f, d, .7f * k, far ? 14 : 12, _t + dt, man, aim); if (!far && R() < .35f) Smoke.Add(hand ? g + d * .05f : p + d * .4f, d * 3 + new Vector3(0, .4f, 0), 1.2f + R(), .10f, .7f * k, Puffs.White, .12f, _t + dt); }

    void GunFx(in Ev e, Vector3 P, Vector3 d, bool unit)
    {
        var a = Ammo(e.C); bool black = a?.Smoke ?? unit && _s.Units[e.A].Era.Gen == Gen.Classic, veh = unit && _s.Units[e.A].Cls == Cls.Veh, air = unit && _s.Units[e.A].Cls == Cls.Air; float cal = a?.DRef ?? .1f, m = a?.M ?? 6; if (a is { V0: < 90, Sticks: true } || a is { V0: < 80, Thrust: 0, Smoke: false, DRef: > .12f }) return;   // 弩炮、投石机
        if (a?.Look == "flame") { Jet(P, d, 0); return; } if (a is { Thrust: > 0 } or { Look: "rocket" or "missile" }) { Launch(P, d, a); return; } bool mortar = !black && (unit && _s.Units[e.A].Cls == Cls.Art ? _s.Units[e.A].K.Mo : d.Y > .70f);
        if (mortar) { float q = Math.Clamp(cal / .081f, .7f, 2.2f); Lamps.Flash(P, d, 1.2f * q, 16, _t); for (int i = 0; i < 7; i++) Smoke.Add(P, d * (3 + R() * 4) + new Vector3(C() * 2, 0, C() * 2), 1.6f + R() * 1.6f, .18f, 1.0f * q, Puffs.White, .26f, _t); Skirt(P, d, 4, .6f * q); Quake(P, .04f * q, 25); return; }
        if (cal < .026f && !black) { Mg(P, d, 0, 1.6f, Eye(P) > 220); return; }
        if (veh || air) { bool big = cal > .05f; Lamps.Flash(P, d, big ? 2.3f : 1.4f, 15, _t); int n = big ? 11 : 5; for (int i = 0; i < n; i++) Smoke.Add(P + d * (.3f + i * .1f), d * (3 + R() * 8) + new Vector3(C() * 1.4f, .4f + R(), C() * 1.4f), 2 + R() * 2, .25f, 1.3f + R() * .8f, Puffs.White, .26f, _t); if (big && !air) Skirt(P, d, 14, 1.2f); Quake(P, big ? .12f : .05f, 45); return; }
        if (!black) { float q = Math.Clamp(MathF.Sqrt(cal / .08f), .7f, 1.7f); Lamps.Flash(P, d, 2.5f * q, 15, _t); Lamps.Flash(P + d * .6f * q, d, 1.8f * q, 12, _t + .02f); for (int i = 0; i < 6; i++) Smoke.Add(P + d * (.5f + i * .2f), d * (5 + R() * 9) + new Vector3(C() * 2, .6f + R(), C() * 2), 2.2f + R() * 2.2f, .35f, (1.6f + R() * 1.1f) * q, Puffs.White, .18f, _t); Skirt(P, d, 12, q); Quake(P, .13f * MathF.Pow(m / 7, .3f), 60); return; }
        Cannon(P, d, Math.Clamp(MathF.Pow(m / 5.4f, .22f), .6f, 1.7f), e.F > 0 && e.S == "can");
    }
    // 黑火药炮：长火舌，十几团急喷出去的浓烟，轮子底下震起的土
    void Cannon(Vector3 p, Vector3 d, float q, bool can)
    {
        Lamps.Flash(p, d, 2.7f * q, 15, _t); Lamps.Flash(p + d * .8f * q, d, 1.9f * q, 12, _t + .03f); var s = new Vector3(d.Z, 0, -d.X); for (int i = 0; i < 3; i++) Smoke.Add(p + d * (.4f + i * .5f), d * (9 + R() * 8), .28f + R() * .14f, .3f * q, .9f * q, Puffs.Ball, .8f, _t);
        for (int i = 0; i < 17; i++) { float k = Thin(); if (k == 0) continue; float v = 3 + R() * 15 * (i / 17f + .25f), a = C() * (can ? 7 : 4.2f); Smoke.Add(p + d * (.4f + i * .1f) + new Vector3(0, (R() - .4f) * .4f, 0), d * v + s * a * .5f + new Vector3(0, .5f + R() * 1.5f, 0), 15 + R() * 15, .45f * q, (2.5f + R() * 2.3f) * q * k, Puffs.White, .42f + R() * .18f, _t); }
        for (int i = 0; i < 4; i++) Smoke.Add(p - d * (1.6f + R() * .6f) + new Vector3(0, .1f, 0), new Vector3(C() * .8f, 1.6f + R() * 1.4f, C() * .8f), 4 + R() * 3, .10f, .8f, Puffs.White, .30f, _t);   // 火门往上窜的一股
        for (int i = 0; i < 5; i++) Smoke.Add(p - d * 1.5f + new Vector3(C() * 3, -.8f, C() * 3), new Vector3(C() * 2.5f, .3f, C() * 2.5f), 4 + R() * 3, .4f, 1.6f, Puffs.Dust, .22f, _t); Quake(p, .10f * q, 50);
    }
    // 炮口气浪贴地掀起的尘土
    void Skirt(Vector3 p, Vector3 d, int n, float q) { float y = _s.Ground.Y(p.X, p.Z), b = MathF.Atan2(d.X, d.Z); if (p.Y - y > 4) return; for (int i = 0; i < n; i++) { float a = b + C() * 2.6f, v = 2 + R() * 4; var o = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)); Smoke.Add(new Vector3(p.X, y + .2f, p.Z) + o * (.6f + R()), o * v + new Vector3(0, .35f + R() * .5f, 0), 2.4f + R() * 2.4f, .3f, (1.5f + R() * .9f) * q, Puffs.Dust, .10f + .22f * Env.Dry, _t); } }

    // 火箭筒、无后坐力炮、导弹离架：前面一闪，尾焰往后喷，扬起一片尘。肩扛的（man 是扛的人）从画出来的筒子两头喷；一次性的筒子没画出来，按扛在肩上估；PIAT 是弹簧顶出去的，后面不冒火
    void Launch(Vector3 p, Vector3 d, AmmoDef a, int man = -1)
    {
        if (a?.Key == "msl_fpv") return; // 旋翼起飞，没有喷焰和尾烟
        if (a is { Look: "grenade" or "mortar" } || a?.Key == "piat") { Pop(p, d, man); return; } float q = a is { DRef: > .1f } ? 1.5f : 1; var aim = d; var b = p - d * 2 * q; var f = d; int m = -1;
        if (man >= 0) { if (Held(man, p, aim, out var g, out var gd, out var tail) && tail != g) { p = g; f = gd; b = tail; m = man; } else { p -= d * .3f; b = p - d * .9f; } }
        Lamps.Flash(p, f, .9f * q, 12, _t, m, aim); for (int i = 0; i < 3; i++) Lamps.Flash(b, -f, 1.3f * q, 16, _t + i * .02f);
        for (int i = 0; i < 16; i++) { float v = 4 + R() * 11; Smoke.Add(b - new Vector3(0, m >= 0 ? 0 : .1f, 0), (-f + Rv(.55f)) * v, 1.6f + R() * 1.8f, .2f, (1.2f + R() * .9f) * q, i % 3 != 0 ? Puffs.White : Puffs.Dust, .34f, _t); } for (int i = 0; i < 5; i++) Smoke.Add(p + f * (m >= 0 ? .1f : .5f), f * 3 + Rv(2), 1.4f + R(), .15f, .9f, Puffs.White, .26f, _t); Quake(p, .04f, 22);
    }
    // 火焰喷射器的一口火：L 射程。手里的从画出来的喷嘴 p 起，喷出去的方向还是朝着目标。大火团要飞出一米多才显出来，所以喷嘴上另有一股跟着人走的火根，再补几团短命的把头几米连上
    void Jet(Vector3 p, Vector3 d, float L, int man = -1)
    {
        bool hand = man >= 0; if (hand && Eye(p) < 260) for (int i = 0; i < 7; i++) { float t = _t + i * .05f; Lamps.Flash(p, d, .5f + R() * .2f, 8, t, man, d); Smoke.Add(p + d * .15f, (d + Rv(.05f)) * (13 + R() * 6), .22f + R() * .16f, .07f, .42f + R() * .2f, Puffs.Flame, .95f, t); }
        L = L > 0 ? L : 25; for (int i = 0; i < 7; i++) { float v = 17 + R() * 6; Smoke.Add(p + d * (hand ? .05f + R() * .5f : .4f + R() * 1.4f), (d + Rv(.08f)) * v + new Vector3(0, .9f + R() * 1.2f, 0), .55f + L * .030f + R() * .3f, .14f, 1.25f + R() * .7f, Puffs.Flame, .95f, _t + i * .015f); } if (R() < .5f) Smoke.Add(p + d * L * .6f, d * 4 + new Vector3(0, 2.4f, 0), 4 + R() * 3, .5f, 2.4f, Puffs.Black, .5f, _t + .3f); Lamps.Hold(900001, p + d * L * .4f, 3.5f, 24, new Vector3(1, .48f, .16f), _t);
    }

    // 土块和尘。s 1 相当于一颗六磅弹砸地
    void Dirt(Vector3 p, float s)
    {
        byte at = _s.Ground.At(p.X, p.Z); if (at is 3 or 4) { Splash(p, null, s * 2000); return; } float D = Eye(p); if (D > 1600) return; float q = MathF.Sqrt(s); int n = (int)(5 * s + 2);
        for (int i = 0; i < n; i++) Smoke.Add(p.X + C() * .3f, p.Y + .1f, p.Z + C() * .3f, C() * 3.2f * s, (2.5f + R() * 5) * q, C() * 3.2f * s, .7f + R() * .6f, .10f, .34f * q, Puffs.Clod, .9f, _t);
        for (int i = 0; i < 3 * s; i++) Smoke.Add(p.X + C() * .6f, p.Y + .35f, p.Z + C() * .6f, C() * 1.6f, 1.3f * R() + .4f, C() * 1.6f, 3 + R() * 3, .3f * q, 1.5f * q, Puffs.Dust, .20f + .28f * Env.Dry, _t); if (D < 160 && s > .8f) for (int i = 0; i < 4 * s; i++) Chunk(p + new Vector3(0, .1f, 0), new Vector3(C() * 5, 2.5f + R() * 5, C() * 5) * q, .05f + .07f * R(), at == 10 ? 2 : 0);
    }
    // 小弹打进地里
    void Spit(Vector3 p, float k)
    {
        float D = Eye(p); if (D > 460) return; byte at = _s.Ground.At(p.X, p.Z); if (at is 3 or 4) { Splash(p, null, 900 * k); return; } int n = (int)((D < 300 ? 4 : 2) * k); for (int i = 0; i < n; i++) Smoke.Add(p.X + C() * .15f, p.Y + .05f, p.Z + C() * .15f, C() * 1.4f, 1.6f + R() * 2.6f, C() * 1.4f, .35f + R() * .3f, .04f, .13f, Puffs.Clod, .8f, _t);
        Smoke.Add(p.X, p.Y + .15f, p.Z, C() * .5f, .7f + R() * .6f, C() * .5f, .9f + R() * .8f, .10f, (.55f + R() * .3f) * k, at == 10 || at == 6 ? Puffs.Grey : Puffs.Dust, .18f + .2f * Env.Dry, _t); if (at == 10 && R() < .4f) Sparks(p, Vector3.Up, 2, .7f);
    }
    // 水柱、水花
    void Splash(Vector3 p, AmmoDef a, float E)
    {
        float m = a?.M ?? 0, v = a?.V0 ?? 0; if (E <= 0) E = m > 0 ? .5f * m * v * v * .5f : 1500; float D = Eye(p); if (D > 1500) return; float q = Math.Clamp(MathF.Pow(E / 60000, .30f), .22f, 2.2f); int n = (int)(10 + 26 * MathF.Min(q, 1.5f)); if (D > 350) n /= 2; float y = _s.Land.Level(p.X, p.Z); if (!float.IsNaN(y)) p.Y = MathF.Max(p.Y, y);
        for (int i = 0; i < n; i++) { float b = R() * 6.28f, w = R() * 1.5f * q; Smoke.Add(p.X + MathF.Cos(b) * .15f * q, p.Y + .05f, p.Z + MathF.Sin(b) * .15f * q, MathF.Cos(b) * w, (2 + R() * 7) * MathF.Sqrt(q), MathF.Sin(b) * w, .5f + R() * .9f * MathF.Sqrt(q), .05f, .10f + .26f * q, Puffs.Water, .7f, _t); }
        for (int i = 0; i < 3; i++) Smoke.Add(p.X, p.Y + .1f, p.Z, C() * 1.5f, .8f + R(), C() * 1.5f, .8f + R() * .7f, .2f * q, .9f * q, Puffs.Water, .22f, _t);
    }
    void Sparks(Vector3 p, Vector3 d, int n, float k) { if (Eye(p) > 700) return; for (int i = 0; i < n; i++) Smoke.Add(p, (d * .7f + new Vector3(C(), C() + .25f, C()) * 1.6f) * (3 + R() * 9) * k, .18f + R() * .5f * k, .018f * MathF.Sqrt(k) + .008f, .01f, Puffs.Spark, 1, _t); }
    void Chips(Vector3 p, Vector3 v, int n) { if (Eye(p) > 160) return; for (int i = 0; i < n; i++) Smoke.Add(p, new Vector3(C() * 3, .5f + R() * 2.5f, C() * 3) + v * .01f, .5f + R() * .5f, .02f, .035f, Puffs.Chip, 1, _t); }

    // 弹丸碰到了什么：on 1 地 2 水 3 墙 4 树干 5 石头 6 矮墙沙袋 8 车壳；through 穿过去了
    void Impact(Vector3 p, Vector3 V, AmmoDef a, int on, bool through)
    {
        if (V.LengthSquared() < 1 && a is not { Sticks: true }) return;                      // 滚着停下来的
        if (on >= 3)
        {
            var d = V.LengthSquared() > .01f ? V.Normalized() : Vector3.Down; if (a is { Sticks: true }) { if (!through) Stick(p, V, a, -1); Chips(p, V, 3); return; } float E0 = a == null ? 2000 : .5f * a.M * V.LengthSquared(), k = Math.Clamp(MathF.Pow(E0 / 3000, .3f), .5f, 3), D = Eye(p); if (D > 700) return;
            if (on == 8) { Sparks(p, -d, E0 > 40000 ? 16 : E0 > 9000 ? 7 : 3, .6f + .3f * k); return; }
            int c = on switch { 4 => 0x8a7458, 5 => 0xa8a59c, 6 => 0x9c8a6a, _ => MatOf(HouseNear(p)).c }; for (int i = 0; i < (D < 200 ? 1 + k * 1.5f : 1); i++) Smoke.Add(p - d * .1f, -d * (1 + R() * 2 * k) + Rv(1.2f) + new Vector3(0, .3f, 0), 1 + R() * .9f * k, .06f * k, (.32f + .2f * R()) * k, Puffs.Dust, .5f, _t, c);
            if (on == 4 || c == 0x9a805f) Chips(p, -d * 50, (int)(3 * k)); else if (on == 5 || c == 0xb0aca2 && R() < .3f) Sparks(p, -d, 2, .6f); return;
        }
        if (on == 2) return;                                                                  // 水花由 Splash 画
        if (a == null) { Spit(p, 1); return; }
        if (a.Sticks) { Stick(p, V, a, -1); if (Eye(p) < 70) Smoke.Add(p.X, p.Y + .05f, p.Z, C() * .4f, .5f, C() * .4f, .8f, .04f, .22f, Puffs.Dust, .22f, _t); return; }
        float v = V.Length(), E = .5f * a.M * v * v; if (a.Burst >= 0 && a.DRef > .03f) { Dirt(p, .8f); return; } if (E < 12000) Spit(p, E < 900 ? .6f : 1); else if (E < 45000) Spit(p, 1.7f); else Dirt(p, Math.Clamp(MathF.Pow(E / 110000, .33f), .8f, 2.6f));
    }
    string HouseNear(Vector3 p) { var H = _s.Land.Houses; for (int i = 0; i < H.Length; i++) { float dx = H[i].X - p.X, dz = H[i].Z - p.Z; if (dx * dx + dz * dz > 900) continue; H[i].Local(p.X, p.Z, out float x, out float z); if (MathF.Abs(x) < H[i].W / 2 + .5f && MathF.Abs(z) < H[i].D / 2 + .5f) return H[i].Mat?.K; } return "stone"; }
    // 实心弹弹起、滚动时拖着的土
    void Trail(Vector3 p, AmmoDef a) { if (Eye(p) < 500) for (int i = 0; i < 3; i++) Dust(p, 1.4f, .5f); }

    void HitMan(in Ev e, Vector3 P, Vector3 V)
    {
        var a = Ammo(e.C); if (a is { Sticks: true }) Stick(P, V, a, e.B); float D = Eye(P); if (D >= 70) return; var d = V.LengthSquared() > .01f ? V.Normalized() : new Vector3(C(), 0, C());
        Smoke.Add(P, d * .8f + new Vector3(C() * .5f, .2f, C() * .5f), .9f, .06f, .34f, Puffs.Dust, .10f, _t);
    }
    void HitShield(in Ev e, Vector3 P, Vector3 V) { var a = Ammo(e.C); if (a is { Sticks: true }) Stick(P, V, a, e.B); Chips(P, V, 4); if (a is { Sticks: false } && Eye(P) < 120) Smoke.Add(P, new Vector3(C(), .4f, C()), .8f, .05f, .4f, Puffs.Dust, .2f, _t, 0x9a7a55); }

    // 爆炸。kg TNT 当量；半米以下按手榴弹
    void Blast(Vector3 p, float kg, Vector3 dir, BurstDef b, int mode)
    {
        float D = Eye(p); if (D > 5000) return; float gy = _s.Ground.Y(p.X, p.Z), h = p.Y - gy, q = MathF.Pow(MathF.Max(kg, .02f) / 6.5f, 1 / 3f), Q = MathF.Sqrt(q), t = _t; byte at = _s.Ground.At(p.X, p.Z); bool wet = at is 3 or 4, room = mode == 2, deep = mode == 4, air = !room && !deep && (mode == 1 || h > 2.5f + 3 * q); wet |= mode == 3; Quake(p, .24f * q, 46 * q);
        float cut = D > 900 ? .45f : D > 450 ? .7f : 1; if (wet && !air) { WaterBlast(p, gy, q); return; } if (room) { RoomBlast(p, q, cut); return; }
        if (b is { Fire: > 1 } && kg < .45f)                                    // 带油的：装药只管点火，看油泼开多大。一团喷火器的油落地只是一小片火
        {
            float r = MathF.Sqrt(b.Fire); if (r > 3) { FireBlast(p, gy, r, dir, cut); return; } if (D > 900) return; for (int i = 0; i < 3; i++) Smoke.Add(p.X + C() * r, gy + .3f, p.Z + C() * r, C() * 2, 1.6f + R() * 2.4f, C() * 2, .7f + R() * .6f, .35f, 1.1f + R() * .7f, Puffs.Flame, .9f, t); if (R() < .35f) Smoke.Add(p.X, gy + 1, p.Z, C(), 2.4f, C(), 4 + R() * 3, .5f, 2.2f, Puffs.Black, .45f, t + .2f); return;
        }
        if (kg < .45f)
        {
            if (kg < .06f && !air) { Pop(p, gy, MathF.Cbrt(kg / .08f), D, t); return; }
            for (int i = 0; i < 3; i++) Lamps.Flash(p + new Vector3(0, .25f, 0), new Vector3(C(), .5f + R(), C()), 1.5f, 20, t); if (air) { for (int i = 0; i < 7; i++) Smoke.Add(p, Rv(5), 2.4f + R() * 2, .25f, 1.2f, Puffs.Grey, .42f, t); return; }
            for (int i = 0; i < 16 * cut; i++) { float a = R() * 6.28f, v = 1 + R() * 4; Smoke.Add(p.X, gy + .15f, p.Z, MathF.Cos(a) * v, 2.5f + R() * 5, MathF.Sin(a) * v, .6f + R() * .5f, .05f, .16f, Puffs.Clod, .9f, t); }
            for (int i = 0; i < 9 * cut; i++) { float a = R() * 6.28f, v = 1 + R() * 3.4f; Smoke.Add(p.X + MathF.Cos(a) * .3f, gy + .4f + R() * .5f, p.Z + MathF.Sin(a) * .3f, MathF.Cos(a) * v, .8f + R() * 1.6f, MathF.Sin(a) * v, 2.6f + R() * 2.4f, .28f, 1.25f + R() * .7f, i % 3 != 0 ? Puffs.White : Puffs.Grey, .42f, t); }
            for (int i = 0; i < 5; i++) { float a = R() * 6.28f; Smoke.Add(p.X, gy + .2f, p.Z, MathF.Cos(a) * 3, .7f, MathF.Sin(a) * 3, 1.8f + R(), .25f, 1, Puffs.Dust, .32f, t); } if (D < 90) for (int i = 0; i < 8; i++) Chunk(new Vector3(p.X, gy + .1f, p.Z), new Vector3(C() * 9, 3 + R() * 6, C() * 9), .04f + R() * .06f, 0); return;
        }
        for (int i = 0, m = air ? 5 : 7; i < m; i++) Lamps.Flash(p + new Vector3(0, .4f * q, 0), new Vector3(C() * 2, .15f + R() * 2, C() * 2).Normalized(), (1.9f + R()) * q, 24, t); Lamps.Spot(p + new Vector3(0, .5f * q, 0), 4.5f * q, 9, new Vector3(1, .62f, .30f), t, .09f);
        if (b is { Fire: > 1 }) { FireBlast(p, gy, MathF.Sqrt(b.Fire), dir, cut); if (kg < 1.5f) return; } int fb = (int)((deep ? 2 : 7) * cut);                                                 // 火球：高爆弹只有几分之一秒
        for (int i = 0; i < fb; i++) { float a = R() * 6.28f, v = R() * 4.5f * Q; Smoke.Add(p.X + MathF.Cos(a) * .4f * q, MathF.Max(p.Y, gy) + (.5f + R() * .8f) * q, p.Z + MathF.Sin(a) * .4f * q, MathF.Cos(a) * v, (2 + R() * 6) * Q, MathF.Sin(a) * v, (.32f + R() * .3f) * Q, .7f * q, (1.6f + R() * 1.1f) * q, Puffs.Ball, .95f, t + R() * .04f); }
        _bl += q; float cq = q * (_bl > 12 ? MathF.Max(.34f, 12 / _bl) : 1) * cut, ar = air ? .15f : 1;
        for (int i = 0; i < 38 * cq * ar; i++) { float a = R() * 6.28f, v = (1 + R() * 6.5f) * Q, r = R(); Smoke.Add(p.X + MathF.Cos(a) * .3f * q, gy + .2f, p.Z + MathF.Sin(a) * .3f * q, MathF.Cos(a) * v, (6 + R() * 13) * Q, MathF.Sin(a) * v, 1.5f + R() * 1.6f, .05f + r * r * .09f, .11f + r * r * .28f * q, Puffs.Clod, .95f, t); }
        // 土柱：一束束黑褐色的土往上喷，到顶再塌下来
        int J = 7 + _r.I(5); Span<Vector3> H = stackalloc Vector3[12]; for (int i = 0; i < J; i++) { float w = R(); H[i] = new Vector3(R() * 6.28f, (1.5f + w * 10) * Q, (27 - w * 16 + R() * 4) * Q); }
        if (!air) for (int i = 0; i < 64 * cq; i++) { var o = H[i % J]; float k = .15f + .85f * MathF.Pow(R(), 1.35f), r = R(), cx = MathF.Cos(o.X), sz = MathF.Sin(o.X); Smoke.Add(p.X + cx * .35f * q * r, gy + .2f, p.Z + sz * .35f * q * r, cx * o.Y * k + C() * 1.1f, o.Z * k, sz * o.Y * k + C() * 1.1f, 1.9f + R() * 1.4f, .5f * q, (1.9f + R() * 1.7f) * q * (1.4f - .75f * k), Puffs.Earth, .95f, t + R() * .05f); }
        for (int i = 0; i < 22 * cq; i++) { float a = R() * 6.28f, v = (.8f + R() * 6) * Q; Smoke.Add(p.X + MathF.Cos(a) * .5f * q, p.Y + .5f + R() * q, p.Z + MathF.Sin(a) * .5f * q, MathF.Cos(a) * v, (3 + R() * 11) * Q * (air ? .4f : 1), MathF.Sin(a) * v, 5 + R() * 6, .8f * q, (2.7f + R() * 2.2f) * q, Puffs.Black, .62f, t + R() * .06f); }
        for (int i = 0; i < 18 * cq; i++) { float a = R() * 6.28f, v = (1.5f + R() * 6) * Q, k = Thin(); if (k > 0) Smoke.Add(p.X + MathF.Cos(a) * .6f, p.Y + .4f + R() * q * 1.5f, p.Z + MathF.Sin(a) * .6f, MathF.Cos(a) * v, (2 + R() * 6 * Q) * (air ? .4f : 1), MathF.Sin(a) * v, 9 + R() * 12, .7f * q, (2.9f + R() * 2.4f) * q * k, i % 2 != 0 ? Puffs.Grey : Puffs.Dust, .40f, t + .08f + R() * .1f); }
        if (!air) for (int i = 0; i < 22 * q * cut; i++) { float a = R() * 6.28f, v = 3 + R() * 10 * q; Smoke.Add(p.X + MathF.Cos(a), gy + .2f + R() * .3f, p.Z + MathF.Sin(a), MathF.Cos(a) * v, .3f + R() * 1.1f, MathF.Sin(a) * v, 3 + R() * 3.4f, .4f * q, (1.3f + R() * 1.2f) * q, Puffs.Dust, .16f + .2f * Env.Dry, t); }
        if (D < 260 && !air) { int n = (int)(16 * MathF.Min(q, 2) * (cq / q)); for (int i = 0; i < n; i++) { float a = R() * 6.28f, v = (2 + R() * 9) * Q; Chunk(new Vector3(p.X, gy + .2f, p.Z), new Vector3(MathF.Cos(a) * v, (5 + R() * 13) * Q, MathF.Sin(a) * v), (.05f + R() * R() * .22f) * Q, at == 10 ? 2 : 0); } Sparks(p, Vector3.Up, 10, 2 * Q); }
    }
    // 机关炮弹、四十毫米榴弹：一闪，一把土，一小团灰烟。g 相当于手榴弹的几分之几
    void Pop(Vector3 p, float gy, float g, float D, float t)
    {
        g = Math.Clamp(g, .4f, 1); Lamps.Flash(p + new Vector3(0, .15f, 0), new Vector3(C(), .6f + R(), C()).Normalized(), 1.3f * g, 18, t); if (D > 1400) return; int n = D < 500 ? 6 : 3; for (int i = 0; i < n; i++) { float a = R() * 6.28f, v = (.6f + R() * 3) * g; Smoke.Add(p.X, gy + .1f, p.Z, MathF.Cos(a) * v, (2 + R() * 4) * g, MathF.Sin(a) * v, .45f + R() * .4f, .04f, .14f * g, Puffs.Clod, .9f, t); } for (int i = 0; i < n / 2 + 1; i++) Smoke.Add(p.X + C() * .4f, gy + .25f, p.Z + C() * .4f, C() * 3 * g, .7f + R() * 1.3f, C() * 3 * g, 1.6f + R() * 1.6f, .18f, (1 + R() * .6f) * g, i % 2 == 0 ? Puffs.Grey : Puffs.Dust, .38f, t); if (D < 200) Sparks(p, Vector3.Up, 3, 1);
    }
    // 凝固汽油、燃烧瓶、油箱：一片翻滚的火顺着飞来的方向泼出去，烧成滚滚黑烟。r 泼开的半径（米）
    void FireBlast(Vector3 p, float gy, float r, Vector3 dir, float cut)
    {
        float t = _t, u = Math.Clamp(r / 9, .15f, 2.2f), Q = MathF.Sqrt(u); var f = new Vector3(dir.X, 0, dir.Z); f = f.LengthSquared() > .01f ? f.Normalized() : new Vector3(0, 0, 1); var s = new Vector3(f.Z, 0, -f.X); int n = (int)((10 + 46 * u) * cut); p.Y = MathF.Max(p.Y, gy);
        for (int i = 0; i < 4; i++) Lamps.Flash(p + new Vector3(0, u, 0), (f + Rv(1.4f)).Normalized(), 4 * u, 18, t); Lamps.Spot(p + new Vector3(0, 2 * u, 0), 10 * u, 7, new Vector3(1, .55f, .22f), t, .5f); Lamps.Hold(700000 + (int)(p.X * 7 + p.Z), p + f * r * .6f + new Vector3(0, 3, 0), 8 * u, 40 + 5 * r, new Vector3(1, .5f, .18f), t + 1.6f);
        for (int i = 0; i < n; i++) { float a = R(), w = C() * (1.2f - .5f * a) * r * 1.3f, e = t + a * .35f * Q; var o = p + f * (a * a * 2.6f - .3f) * r + s * w; o.Y = _s.Ground.Y(o.X, o.Z) + .4f * u; Smoke.Add(o, f * (6 + 9 * R()) * Q * (1 - a * .5f) + new Vector3(C() * 3, (2.5f + R() * 6.5f) * Q, C() * 3), (1.1f + R() * 1.5f) * Q, .9f * u, (2.6f + R() * 2.4f) * u, Puffs.Ball, .95f, e); }
        for (int i = 0; i < n / 2; i++) { float a = R(), k = Thin(); if (k == 0) continue; var o = p + f * (a * 2.4f - .3f) * r + s * C() * r; o.Y = _s.Ground.Y(o.X, o.Z) + (1.5f + 2 * R()) * u; Smoke.Add(o, f * 4 * Q + new Vector3(C() * 3, (4 + R() * 7) * Q, C() * 3), 9 + R() * 10, 1.4f * u, (4.2f + R() * 3) * u * k, Puffs.Black, .62f, t + .5f + a * .5f + R() * .9f); }
        Quake(p, .08f * u, 50);
    }
    // 在屋里炸：看得见的是从门窗、屋顶缝里挤出来的火光、灰和烟
    void RoomBlast(Vector3 p, float q, float cut)
    {
        var (c, m) = MatOf(HouseNear(p)); for (int i = 0; i < 3; i++) Lamps.Flash(p, Rv(2).Normalized(), 1.8f * q, 20, _t); Lamps.Spot(p, 4 * q, 8, new Vector3(1, .62f, .3f), _t, .09f);
        for (int i = 0; i < 22 * cut; i++) { float a = R() * 6.28f, v = 3 + R() * 7; Smoke.Add(p.X + MathF.Cos(a) * q, p.Y + C() * 1.2f, p.Z + MathF.Sin(a) * q, MathF.Cos(a) * v, .8f + R() * 2.5f, MathF.Sin(a) * v, 3.5f + R() * 4, .5f * q, (1.6f + R() * 1.3f) * q, i % 4 == 0 ? Puffs.Grey : Puffs.Dust, .5f, _t + R() * .06f, i % 4 == 0 ? 0 : c); }
        for (int i = 0; i < 4 * cut; i++) Smoke.Add(p + Rv(q), new Vector3(C() * 4, 3 + R() * 3, C() * 4), .3f + R() * .25f, .5f * q, 1.6f * q, Puffs.Ball, .9f, _t); if (Eye(p) < 300) for (int i = 0; i < 14; i++) Chunk(p + Rv(q), new Vector3(C() * 14, 2 + R() * 6, C() * 14), .06f + .14f * R(), m);
    }
    void WaterBlast(Vector3 p, float gy, float q)
    {
        float y = _s.Land.Level(p.X, p.Z), Q = MathF.Sqrt(q); if (!float.IsNaN(y)) gy = MathF.Max(gy, y); for (int i = 0; i < 3; i++) Lamps.Flash(p, new Vector3(C(), 1, C()), 1.8f * q, 18, _t);
        for (int i = 0; i < 60 * MathF.Min(q, 2); i++) { float a = R() * 6.28f, v = R() * 2.6f * q; Smoke.Add(p.X + MathF.Cos(a) * .5f * q, gy + .1f, p.Z + MathF.Sin(a) * .5f * q, MathF.Cos(a) * v, (5 + R() * 10) * Q, MathF.Sin(a) * v, 1.5f + R(), .15f, (.5f + .5f * R()) * q, Puffs.Water, .8f, _t); }
        for (int i = 0; i < 10 * q; i++) { float a = R() * 6.28f; Smoke.Add(p.X, gy + .8f, p.Z, MathF.Cos(a) * 2.4f, 2 + R() * 4, MathF.Sin(a) * 2.4f, 4 + R() * 3, .5f * q, 2.2f * q, Puffs.White, .36f, _t); }
    }
    // 空爆。有弹丸的是榴霰弹：一小团雪白的烟，前下方洒出一片土点；否则是高射炮弹那种黑朵
    void Airburst(Vector3 p, Vector3 V, float kg, BurstDef b, AmmoDef a)
    {
        float t = _t, D = Eye(p); if (D > 4000) return; var d = V.LengthSquared() > 1 ? V.Normalized() : new Vector3(0, -1, 0); Quake(p, .05f, 45);
        if (b is not { BallN: > 0 }) { float q = Math.Clamp(MathF.Pow(kg / 1.2f, 1 / 3f), .5f, 2.4f); Lamps.Flash(p, Rv(2).Normalized(), 2.2f * q, 18, t); Lamps.Spot(p, 2.4f * q, 8, new Vector3(1, .6f, .3f), t, .06f); for (int i = 0; i < 3; i++) Smoke.Add(p, Rv(3), .25f + R() * .2f, .4f * q, 1.3f * q, Puffs.Ball, .9f, t); for (int i = 0; i < 14; i++) { var o = new Vector3(C(), C(), C()).Normalized(); Smoke.Add(p + o * .3f, o * (1.5f + R() * 4), 7 + R() * 6, .8f * q, (2.8f + R() * 1.6f) * q, Puffs.Black, .72f, t); } Sparks(p, Vector3.Down, 12, 2.4f); return; }
        for (int i = 0; i < 3; i++) Lamps.Flash(p, i > 0 ? Rv(2).Normalized() : d, i > 0 ? 1.5f : 2.6f, 24, t); for (int i = 0; i < 18; i++) { var o = new Vector3(C(), C(), C()).Normalized(); Smoke.Add(p + o * .35f, o * (.4f + R() * 1.5f) + new Vector3(d.X, 0, d.Z) * 2.2f, 7 + R() * 7, .55f, 1.5f + R() * .9f, Puffs.White, .66f, t); }
        for (int i = 0; i < 4; i++) Smoke.Add(p + d, d * (9 + R() * 9) + Rv(3), 1.2f + R() * .8f, .2f, .9f + R() * .5f, Puffs.White, .26f, t);
        if (D > 900) return; float h = p.Y - _s.Ground.Y(p.X, p.Z), sl = MathF.Tan(b.Cone > 0 ? b.Cone : .22f); var s = d.Cross(MathF.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized(); var u = s.Cross(d); int m = Math.Min(46, 14 + (int)b.BallN / 6);
        for (int i = 0; i < m; i++) // 弹丸沿锥形飞到地面的落点
        {
            float w = (R() + R() - 1) * sl, z = (R() + R() - 1) * sl; var o = (d + s * w + u * z - new Vector3(0, .12f, 0)).Normalized(); if (o.Y > -.02f) continue; float L = MathF.Min(-h / o.Y, 160); var g = p + o * L; g.Y = _s.Ground.Y(g.X, g.Z); float e = t + .03f + L * .005f;
            Smoke.Add(g.X, g.Y + .1f, g.Z, d.X * 1.4f + C() * 1.4f, 2.4f + R() * 3, d.Z * 1.4f + C() * 1.4f, .6f + R() * .45f, .06f, .24f, Puffs.Clod, .9f, e); if (i % 4 != 0) Smoke.Add(g.X, g.Y + .25f, g.Z, d.X + C(), .8f + R() * .9f, d.Z + C(), 2 + R() * 1.8f, .2f, .95f + R() * .5f, Puffs.Dust, .22f + .24f * Env.Dry, e);
        }
    }

    // ---- 房屋挨打、倒塌的尘 ----
    // 墙的材料 → 灰的颜色（线性值开方）、碎块种类
    internal static (int c, int mat) MatOf(string k) => k switch { "brick" => (0xa87a66, 1), "stone" or "rubble" or "conc" or "ashlar" => (0xb0aca2, 2), "wood" or "plank" or "log" => (0x9a805f, 3), "cloth" => (0xa09070, 3), _ => (0xb09674, 0) };
    float Own1 => _src == null ? 1 : .6f;                                       // 房屋部件在时真碎块由它飞、落地的灰由它扬，这里只补头一下炸开的灰
    void WallHit(in Ev e, Vector3 p, Vector3 d, float v)
    {
        float D = Eye(p), r = MathF.Max(e.F, .05f); if (D > 1600) return; var (c, m) = MatOf((uint)e.A < _s.Land.Houses.Length ? _s.Land.Houses[e.A].Mat?.K : null); if (r < .12f) { if (D < 320) { Smoke.Add(p - d * .1f, -d * (1 + R() * 2) + Rv(1), .9f + R() * .8f, .06f, .42f, Puffs.Dust, .5f, _t, c); if (m != 3 && D < 90 && R() < .3f) Sparks(p, -d, 2, .6f); } return; }
        int n = (int)(8 + 14 * MathF.Min(r, 2)); if (D > 500) n /= 2; for (int i = 0; i < n; i++) Smoke.Add(p + Rv(r), (R() < .7f ? -d : d) * (1.5f + R() * 6) + new Vector3(C() * 2.5f, .4f + R() * 2, C() * 2.5f), 2.5f + R() * 4.5f, .35f + .2f * r, 1.4f + R() * 1.2f + r, Puffs.Dust, .55f * Own1, _t, c);
        if (D < 300 && _src == null) for (int i = 0; i < 8 + 14 * r; i++) Chunk(p + Rv(r), (R() < .65f ? -d : d) * (2 + R() * 7) + new Vector3(C() * 4, 1 + R() * 4, C() * 4), .08f + .16f * R(), m); if (m == 3) Chips(p, -d * 40, 10);
    }
    void Rubble(Vector3 p, float r, float a, int mat, Vector3 up) { if (Eye(p) > 1600) return; int c = mat == 1 ? 0xa87a66 : 0xb0aca2; for (int i = 0; i < 12; i++) Smoke.Add(p + new Vector3(C() * r, R() * r, C() * r), new Vector3(C() * 4, .6f + R() * 2.4f, C() * 4), 3 + R() * 4, .5f, 2 + R(), Puffs.Dust, a * Own1, _t, c); if (Eye(p) < 300 && _src == null) for (int i = 0; i < 10; i++) Chunk(p + Rv(r), new Vector3(C() * 6, 1 + R() * 5, C() * 6), .1f + .2f * R(), mat); }
    void PanelFall(in Ev e)
    {
        if ((uint)e.A >= _s.Land.Houses.Length) return; var h = _s.Land.Houses[e.A]; if ((uint)e.B > 3) return; float L = HouseHurt.Len(h, e.B); int n = Math.Max(1, (int)MathF.Floor(L / 2.2f + .5f)); float u = ((e.C + .5f) / n - .5f) * L, lx = e.B == 0 ? u : e.B == 2 ? -u : e.B == 1 ? h.W / 2 : -h.W / 2, lz = e.B == 0 ? h.D / 2 : e.B == 2 ? -h.D / 2 : u; h.World(lx, lz, out float x, out float z); var p = new Vector3(x, _s.Ground.Bare(x, z) + 1, z); var (c, m) = MatOf(h.Mat?.K); if (Eye(p) > 1600) return;
        for (int i = 0; i < 9; i++) Smoke.Add(p + new Vector3(C() * 2, C() * 1.6f, C() * 2), new Vector3(C() * 4, .4f + R() * 1.8f, C() * 4), 4 + R() * 5, .6f, 2.2f + R() * 1.2f, Puffs.Dust, .5f * Own1, _t + R() * .3f, c); if (Eye(p) < 300 && _src == null) for (int i = 0; i < 12; i++) Chunk(p + new Vector3(C() * 2, C() * 2, C() * 2), new Vector3(C() * 4, R() * 2, C() * 4), .10f + .18f * R(), m);
    }
    void RoofFall(int id) { if ((uint)id >= _s.Land.Houses.Length) return; var h = _s.Land.Houses[id]; Billow(h, .6f, .45f, h.H * .8f); }
    // 整座塌下来：灰先往外涌，再慢慢升起来
    void Raze(int id, Vector3 V) { if ((uint)id >= _s.Land.Houses.Length) return; var h = _s.Land.Houses[id]; Billow(h, 1.25f, .62f, h.H * .5f); var (_, m) = MatOf(h.Mat?.K); if (_src == null && Eye(new Vector3(h.X, h.By, h.Z)) < 400) for (int i = 0; i < 70; i++) { h.World(C() * h.W, C() * h.D, out float x, out float z); Chunk(new Vector3(x, _s.Ground.Bare(x, z) + R() * h.H, z), new Vector3(C() * 7, R() * 3, C() * 7), .12f + .25f * R(), m); } Quake(new Vector3(h.X, h.By, h.Z), .12f, 60); }
    void Billow(House h, float k, float a, float y)
    {
        var (c, _) = MatOf(h.Mat?.K); float D = Eye(new Vector3(h.X, h.By, h.Z)); if (D > 2500) return; float A = MathF.Sqrt(h.W * h.D); int n = (int)(Math.Clamp(A * 3.6f, 16, 70) * k * (D > 700 ? .5f : 1)); for (int i = 0; i < n; i++) { float ex = C() * 2, ez = C() * 2; h.World(ex * h.W * .5f, ez * h.D * .5f, out float x, out float z); var o = new Vector3(x - h.X, 0, z - h.Z).Normalized(); Smoke.Add(x, _s.Ground.Bare(x, z) + .3f + R() * y, z, o.X * (2 + R() * 6) + C() * 2, .5f + R() * 2.6f, o.Z * (2 + R() * 6) + C() * 2, 7 + R() * 11, 1.0f, A * (.26f + .20f * R()), Puffs.Dust, a, _t + R() * R() * 1.2f, c); }
    }
    void TreeFall(in Ev e, Vector3 V)
    {
        Vector3 p; float r = .25f; if ((uint)(e.A * 3 + 2) < _s.Land.Trunk.Length) { p = new Vector3(_s.Land.Trunk[e.A * 3], 0, _s.Land.Trunk[e.A * 3 + 1]); r = _s.Land.Trunk[e.A * 3 + 2]; } else p = Stage.G(e.P); p.Y = _s.Ground.Bare(p.X, p.Z); if (Eye(p) > 700) return; var d = V.LengthSquared() > .001f ? V.Normalized() : Vector3.Right; Chips(p + new Vector3(0, 1, 0), d * 60, 12); for (int i = 0; i < 6; i++) Chunk(p + new Vector3(0, 1, 0), d * 4 + Rv(5) + new Vector3(0, 2, 0), .1f + r * .4f * R(), 3); for (int i = 0; i < 14; i++) { var q = p + d * (3 + R() * 26 * r / .25f * .5f) + new Vector3(C() * 4, .4f, C() * 4); Smoke.Add(q, new Vector3(C() * 3, .5f + R(), C() * 3), 3 + R() * 3, .5f, 2, Puffs.Dust, .35f, _t + 1.8f + R() * .3f); }
    }

    // ---- 车、飞机 ----
    void HullDead(Vector3 p, float f) { for (int i = 0; i < 3; i++) Lamps.Flash(p + new Vector3(0, 1.4f, 0), new Vector3(C(), 1, C()), 2.2f, 22, _t); for (int i = 0; i < 18; i++) Smoke.Add(p + new Vector3(C() * 2, 1.2f + R(), C() * 3), new Vector3(C() * 3, 2 + R() * 4, C() * 3), i % 2 != 0 ? 5 + R() * 4 : .7f + R() * .5f, .6f, 2.6f, i % 2 != 0 ? Puffs.Black : i % 4 == 0 ? Puffs.Ball : Puffs.Flame, .7f, _t); Sparks(p + new Vector3(0, 1.4f, 0), Vector3.Up, 24, 2); Quake(p, .10f, 50); }
    // 弹药殉爆：火从炮塔座圈里冲天喷出来
    void Cookoff(Vector3 p)
    {
        p.Y += 1.5f; for (int i = 0; i < 5; i++) Lamps.Flash(p + new Vector3(0, i * .7f, 0), new Vector3(C() * .5f, 1, C() * .5f), 2.6f, 26, _t); for (int j = 0; j < 16; j++) { float k = 1 - j / 20f, t = _t + j * .05f; for (int q = 0; q < 3; q++) Smoke.Add(p + new Vector3(C() * .7f, 0, C() * .7f), new Vector3(C() * 2, (11 + R() * 8) * k, C() * 2), .7f + R() * .6f, .4f, 1.7f + R(), q == 0 ? Puffs.Ball : Puffs.Flame, .95f, t); Smoke.Add(p + new Vector3(0, 3 * k, 0), new Vector3(C() * 3, 7 * k, C() * 3), 7 + R() * 6, .8f, 3.6f + R() * 2, Puffs.Black, .6f, t + .2f); }
        Lamps.Hold(700001 + (int)(p.X * 7 + p.Z), p + new Vector3(0, 3, 0), 9, 80, new Vector3(1, .5f, .2f), _t + .8f); for (int i = 0; i < 22; i++) { float a = R() * 6.28f, v = 2 + R() * 9; Chunk(p, new Vector3(MathF.Cos(a) * v, 6 + R() * 11, MathF.Sin(a) * v), .06f + .14f * R(), 4); } Sparks(p, Vector3.Up, 40, 3.2f); Quake(p, .3f, 80);
    }
    void AirHit(Vector3 p, Vector3 V, float f) { Sparks(p, -V.Normalized(), 6, 1); for (int i = 0; i < 4; i++) Smoke.Add(p + Rv(1), V * .7f + Rv(3), 1.6f + R(), .3f, 1.5f, Puffs.Grey, .4f, _t); }
    void AirDead(Vector3 p, Vector3 V) { for (int i = 0; i < 4; i++) Lamps.Flash(p, Rv(2).Normalized(), 3.4f, 30, _t); for (int i = 0; i < 24; i++) Smoke.Add(p + Rv(2), V * .55f + Rv(13), i % 2 != 0 ? .8f + R() * 1.2f : 3 + R() * 4, .7f, 3.2f, i % 2 != 0 ? (i % 4 == 1 ? Puffs.Ball : Puffs.Flame) : Puffs.Black, .8f, _t); for (int i = 0; i < 26; i++) Chunk(p, V * .5f + Rv(20), .1f + .25f * R(), 4); Quake(p, .10f, 80); }
}
