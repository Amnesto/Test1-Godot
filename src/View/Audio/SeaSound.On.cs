using System;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 每种事件放什么声音。音量和“多近以内不再变响”照画面规格 15.3 的表；大口径炮、水下爆炸、钢船断裂用新写的波形，比网页版拿一舷齐射放慢了顶替的像
public sealed partial class SeaSound
{
    void Two(string near, string far, Vector3 p, float g, float r0, float r1, float rate, float m0, float t = 0, bool pri = false, float gf = 1.1f) { float n = Cl((m0 - D(p)) / (m0 * .6f), 0, 1); if (n > 0) Say(near, p, g * MathF.Sqrt(n), r0, rate, t, pri: pri); if (n < 1) Say(far, p, g * gf * MathF.Sqrt(1 - n), r1, rate, t, pri: pri); }   // 近的录法换到远的，中间掺着来
    void Man(string k, Vector3 p, float g, float t = 0, float refd = 16) => Say(k, p, g, refd, .96f + .1f * R(), t, .16f, bus: Bus.Vox); Vector3 Deck(int i, float side = 0) { var H = S.Ships[i].H; float z = C() * H.L * .3f; return S.At[i] * new Vector3(side * H.HalfAt(z, H.Fb), H.DeckY(z) + 1.4f, z); }
    void Cries(int i, int n, float t = .15f) { if (D(S.At[i].Origin) > 260 || Wait(ref _cry[i], _now, .8f)) return; for (int k = 0; k < n; k++) Man(R() < .75f ? "cry" : "yell", Deck(i), .32f, t + 1.1f * R()); }
    string Yell(int i) => S.Ships[i].K.N.Cry is { Length: > 0 } c && Bank.Id(c) >= 0 ? c : "roar";

    void On(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (BangLog.Big(e.T)) _bang.Note(e, P); switch (e.T)
        {
            case EvT.Broadside: Broad(e, P); break;
            case EvT.Gun: Gun(e, P, id); break;
            case EvT.Ciws: Auto(e, P, id); break;
            case EvT.Volley: Volley(e, P); break;
            case EvT.Arrow: { int n = Math.Min(8, (int)e.F); if (D(P) < 260) for (int i = 0; i < n; i++) { Say("twang", P + Rv(id, 9), .30f, 14, 1, 1.2f * R(), .2f); if (i % 3 == 0) Say("whoosh", P + Rv(id, 9), .25f, 14, 1.1f, .1f + 1.2f * R(), .2f); } break; }
            case EvT.Splash: { float m = e.F > 0 ? e.F : Am(e.C)?.M ?? 1, L = MathF.Cbrt(m); if (m < .04f) { if (D(P) < 60) Say("splash", P, .12f, 8, 2.2f, 0, .3f); break; } Say("splash", P, Cl(.3f + .17f * L, .3f, 1.8f), 24 + 21 * L, Cl(1.28f - .078f * L, .48f, 1.3f), pri: L > 4); break; }
            case EvT.Ricochet: Say("splash", P, .3f, 30, 1.7f); if (D(P) < 220) Say("ball", P, .3f, 20, 1.1f, .15f); break;
            case EvT.Impact: { float mm = Mm(Am(e.C)); if (mm > 30) Say("dirt", P, Cl(.4f + mm * .003f, .4f, 1.4f), 24 + mm * .15f, Cl(1.1f - mm * .001f, .6f, 1.1f)); break; }
            case EvT.Boom: Blast(P, e.F > 0 ? e.F : Tnt(Am(e.A)), Am(e.A) is { Smoke: true }); break;
            case EvT.Airburst: { float w = e.F > 0 ? e.F : Tnt(Am(e.A)), L = MathF.Cbrt(MathF.Max(.02f, w)); _loud = _now; Say(Am(e.A) is { Smoke: true } ? "shell" : "flkS", P, Cl(.30f + .5f * L, .3f, 1.5f), 40 + 44 * L, Cl(1.35f - .3f * L, .62f, 1.4f), wet: .5f); break; }
            case EvT.UnderBoom: case EvT.ChargeBlow: Deep(P, e.F, e.G); break;
            case EvT.MineBlow: Deep(P, e.F, 3); if (id >= 0) Struck(id, P, e.F); break;
            case EvT.TorpHit: Deep(P, e.F, 4); Say("shell", P, 1.9f, 240, .72f, pri: true, wet: .6f); Say("splash", P, 1.4f, 120, .6f, .7f, pri: true); if (id >= 0) Struck(id, P, e.F); break;
            case EvT.TorpDud: Say(id >= 0 && !Wood(S.Ships[id]) ? "clang" : "thud", P, .5f, 34, .7f); break;
            case EvT.ShipHole: Hole(e, P, true); break;
            case EvT.HullHit: Hole(e, P, false); break;
            case EvT.ShipHurt: if (id < 0) break; if (Wood(S.Ships[id])) { Say("n_smash", P, .7f, 40, .9f); if (e.C == 2) Say("n_crack", P, .8f, 60, 1.1f, .2f, pri: true); } else { Say("debr", P, .7f, 44, 1, .1f); if (e.C == 2) { Say("n_groan", P, .9f, 80, 1.1f, .1f, pri: true); Say("clang", P, 1, 70, .42f, 1.3f, pri: true); Say("debr", P, .9f, 60, .7f, 1.4f); } } break;
            case EvT.MountOut: if (id < 0) break; if (Wood(S.Ships[id])) Say("n_smash", P, .8f, 44, .8f); else { Say("clang", P, Cl(.5f + e.F * 4e-6f, .5f, 1.4f), 70, Cl(.8f - e.F * 6e-7f, .4f, .8f), pri: true); Say("debr", P, .8f, 50, .9f, .3f); } break;
            case EvT.MastFall: if (id < 0) break; if (Wood(S.Ships[id])) Say("n_crack", P, 1.2f, 90, .98f, pri: true, var: .06f); else { Say("n_groan", P, 1, 90, 1.25f, pri: true); Say("debr", P, 1, 70, .55f, 1.2f, pri: true); Say("splash", P, 1, 60, .8f, 2.6f); } if (id >= 0) Cries(id, 3, .6f); break;
            case EvT.SailTear: Say("n_rip", P, Cl(.3f + e.F, .3f, .9f), 34, 1.05f - .3f * Cl(e.F, 0, 1), var: .2f); break;
            case EvT.OarShear: for (int i = 0, n = 4 + (int)(10 * Cl(e.F, 0, 1)); i < n; i++) { Say("wood", P + Rv(id, 10), .75f, 30, .4f + .3f * R(), i * .07f + .05f * R(), .2f); if (i % 3 == 0) Say("smash", P, .6f, 34, 1.5f, i * .07f, .2f); } if (id >= 0) Cries(id, 4); break;
            case EvT.EngineOut: if (id < 0 || e.B != 0) break; _hiss[id] = _bt + 14; Say("n_vent", S.At[id] * G(S.Ships[id].H.Funnel), 1.1f, 80, .85f, pri: true); Say("clang", P, .5f, 40, .6f); break;
            case EvT.RudderOut: if (id >= 0 && e.B < 2) Say(Wood(S.Ships[id]) ? "n_smash" : "clang", P, .5f, 36, .7f); break;
            case EvT.Flood: if (id >= 0 && D(P) < 900) Say("n_wash", P, .6f, 30, .8f, .1f); break;
            case EvT.List: if (id >= 0) Moan(id, .5f + .14f * e.B); break;
            case EvT.Fire: Say("flam", P, Cl(.35f + .5f * e.F, .35f, .9f), 34, .62f); break;
            case EvT.FireOut: Say("n_vent", P, .28f, 26, .8f); break;
            case EvT.Magazine: Magazine(P, e.F, id); break;
            case EvT.Planks: if (id >= 0 && e.F > 1.8f) Say("n_crack", P, 1.1f, 90, .7f, pri: e.F > 3); break;
            case EvT.Breakup or EvT.Split: if (id < 0) break; if (Wood(S.Ships[id])) { Say("n_crack", P, 1.5f, 130, .8f, pri: true); Say("n_crack", P, 1.2f, 110, .66f, 1.1f, pri: true); } else { Say("n_groan", P, 1.7f, 190, .62f, pri: true, wet: .7f); Say("clang", P, 1.4f, 150, .34f, .5f, pri: true); Say("n_groan", P, 1.5f, 170, .5f, 1.8f, pri: true, wet: .7f); Say("debr", P, 1.2f, 90, .5f, 1.2f); } Say("n_vent", P, 1.1f, 90, .6f, 2.4f, pri: true); break;
            case EvT.Sinking: if (id >= 0) { Moan(id, .9f); Say("n_vent", P, .9f, 80, .7f, 1.5f); Cries(id, 4, .5f); } break;
            case EvT.Scuttle: for (int i = 0; i < 3; i++) Say("shell", P, .8f, 110, .55f, i * 1.3f, f: 900, pri: true); break;
            case EvT.Sunk: if (id < 0) break; _gone[id] = _bt + 80; Say("splash", new Vector3(P.X, 0, P.Z), 1.2f, 120, .42f, pri: true); Say("n_vent", new Vector3(P.X, 0, P.Z), 1.1f, 90, .55f, .4f, pri: true); break;
            case EvT.Ram: Ram(P, e.F, id, Ship(e.B)); break;
            case EvT.Bump: { bool w = id >= 0 && Wood(S.Ships[id]); Say(w ? "n_creak" : "n_groan", P, Cl(.4f + .15f * e.F, .4f, 1), 60, .6f); Say(w ? "wood" : "clang", P, .7f, 40, .4f); break; }
            case EvT.Aground: { bool w = id >= 0 && Wood(S.Ships[id]); Say("dirt", P, .9f, 60, .42f, pri: true); Say(w ? "n_creak" : "n_groan", P, 1.1f, 90, .5f, .2f, pri: true); Say(w ? "n_creak" : "n_groan", P, .9f, 80, .62f, 1.1f); break; }
            case EvT.Grapple: for (int i = 0; i < 3; i++) { Say("steel", P, .35f, 16, .8f, .25f * i + .2f * R()); Say("wood", P, .5f, 18, .6f, .08f + .25f * i + .2f * R()); } if (id >= 0 && D(P) < 260) Man("yell", P, .35f); break;
            case EvT.Ungrapple: Say("whoosh", P, .3f, 16, .8f); Say("wood", P, .4f, 18, .7f, .3f); break;
            case EvT.BoardGo: if (id < 0) break; Man(Yell(id), P, .6f, 0, 34); for (int i = 0; i < 5; i++) { Say("steel", P + Rv(id, 6), .35f, 14, 1, .8f + 1.6f * R(), .2f); Say("wood", P + Rv(id, 6), .3f, 14, .8f, .5f + 1.8f * R(), .2f); } break;
            case EvT.Taken: { int by = Ship(e.B); if (by >= 0) for (int i = 0; i < 2; i++) Man(Yell(by), P, .6f, .6f + 2 * i, 40); break; }
            case EvT.TorpGo: if (id < 0) break; if (S.Ships[id].T.Sub) Say("n_vent", P, .6f, 40, 1.6f); else { Say("tube", P, .8f, 46, .72f); Say("n_vent", P, .35f, 34, 1.7f, .05f); Say("splash", P, .7f, 40, 1.1f, .8f); } break;
            case EvT.MineLay: Say("splash", P, .4f, 24, 1.1f, .3f); Say("clang", P, .2f, 16, .9f); break;
            case EvT.ChargeGo: { var c = (uint)e.C < (uint)S.Db.Charges.Length ? S.Db.Charges[e.C] : null; if (c == null) break; int n = Math.Min(6, Math.Max(1, (int)e.F)); if (c.Range > 700) for (int i = 0; i < n; i++) Say("mslS", P, .55f, 70, 1.5f, i * MathF.Min(.4f, c.Gap), pri: i == 0); else if (c.Range > 20) for (int i = 0; i < Math.Min(n, 4); i++) Say("tube", P, .9f, 55, c.Contact ? 1.15f : .8f, i * .12f); else Say("clang", P, .25f, 18, .8f); break; }
            case EvT.Dive: if (id < 0) break; if (S.Ships[id].K.EraI >= 13) for (int i = 0; i < 2; i++) Say("n_klax", Deck(id), .5f, 40, 1, i * 1.9f, .02f); Say("n_vent", P, .95f, 60, .8f, 2.6f); Say("n_vent", P, .7f, 60, .65f, 4.2f); break;
            case EvT.Surface: Say("n_vent", P, .95f, 70, .95f); Say("splash", P, 1, 60, .6f); break;
            case EvT.Smoke: if (e.B == 1) Say("n_vent", P, .4f, 34, .6f); break;
            case EvT.Ping: Ping(e, P, id); break;
            case EvT.Signal: Signal(P, id); break;
            case EvT.MslGo: MslGo(e, P, id); break;
            case EvT.MslHit: if (id < 0) { Say(e.F > 8 ? "heb" : "flkS", P, 1.1f, 170, 1.15f, pri: true, wet: .5f); break; } Blast(P, MathF.Max(8, e.F), false); Say("clang", P, 1, 100, .4f, pri: true); Say("debr", P, 1, 70, .7f, .4f); Cries(id, 3); break;
            case EvT.MslDead: Say("heb", P, 1.1f, 170, 1.2f, pri: true, wet: .5f); break;
            case EvT.MslMiss: if (P.Y < 25) Say("splash", P, 1.2f, 80, .7f, pri: true); break;
            case EvT.Chaff: for (int i = 0; i < 4; i++) Say("tube", P, .7f, 50, 1.5f, i * .16f); break;
            case EvT.CatShot: if (e.F < .5f) { Say("n_vent", P, .9f, 70, 1.5f); Say("tube", P, .9f, 60, .5f); Say("clang", P, .6f, 60, .6f, 2.1f); } break;
            case EvT.Trap: if (e.F < .5f) { Say("steel", P, .5f, 46, .4f); Say("clang", P, .4f, 40, .75f, .05f); Say("thud", P, .6f, 40, .7f); } else { Say("crash", P, 1, 70, 1.2f, pri: true); Say("debr", P, 1, 60, .8f, .3f); Say("flam", P, .9f, 50, .6f, .5f); } break;
            case EvT.Bomb: if (D(P) < 900) Say("whis", P, .7f, 60, .8f, .6f); break;
            case EvT.PlaneLost: Say("flkS", P, .9f, 90, .8f, pri: true, wet: .5f); Say("debr", P, .7f, 50, .9f, .1f); break;
            case EvT.Ditch: Say("splash", P, 1.1f, 70, .7f, pri: true); Say("debr", P, .5f, 40, .8f, .1f); break;
            case EvT.ManOver: if (D(P) < 160) { Man("cry", P, .32f, .1f, 12); Say("splash", P, .25f, 12, 1.9f, .5f); } break;
            case EvT.Over: Cheer(e.A); break;
        }
    }
    Vector3 Rv(int id, float k) => id >= 0 ? S.At[id].Basis.Z * (C() * MathF.Min(S.Ships[id].H.L * .35f, k * 2)) : new Vector3(C() * k, 0, C() * k);
    void Moan(int i, float g) { if (Wait(ref _moan[i], _bt, 5)) return; if (Wood(S.Ships[i])) for (int k = 0; k < 2; k++) Say("n_creak", Side(i), g, 46, .55f + .2f * R(), k * .9f); else Say("n_groan", Side(i), g, 80, Cl(1.25f - S.Ships[i].H.L * .002f, .6f, 1.2f), .2f, pri: true); }

    // ---- 炮 ----
    // 一舷齐放：近处分得出一声一声，从各自的炮门来；远了滚成一片
    void Broad(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); if (id < 0) return; int n = Math.Max(1, (int)e.F); var a = Am(e.C); float kg = a?.M ?? 8, d = D(P), near = Cl((420 - d) / 260, 0, 1), rate = kg > 12 ? .74f : kg > 5 ? .87f : 1.05f; _loud = _now; var H = S.Ships[id].H; var t = S.At[id];
        if (near > 0) for (int i = 0, m = Math.Min(5, n); i < m; i++) { float z = ((i + R()) / m - .5f) * H.L * .7f; Say("can", t * new Vector3(e.B * H.HalfAt(z, 2), 3, z), MathF.Sqrt(near) * Cl(.55f + .45f * MathF.Sqrt(n / 14f), .5f, 1.15f), 70, rate, .10f * R() + i * .02f, .14f, pri: d < 160); }
        if (near >= 1) return; float g = MathF.Sqrt(1 - near); if (n < 5) { for (int i = 0; i < Math.Min(2, n); i++) Say("canF", P, .85f * g, 130, rate * 1.05f, .1f * R(), .14f); return; } if (!Wait(ref _nBroad, _bt, .16f)) Say("n_broad", P, 1.05f * g * Cl(.6f + .4f * MathF.Sqrt(n / 14f), .6f, 1.2f), 260, rate * 1.1f, pri: true);
    }
    float _nBroad;
    void Gun(in Ev e, Vector3 P, int id)
    {
        var a = Am(e.C); var g = Def(e, id); float mm = Mm(a), d = D(P); int bar = Math.Max(1, (int)e.F); _loud = _now; if (a?.Look == "jet") { Say("flam", P, 1.2f, 40, .7f, pri: true); Say("flam", P, 1, 36, .55f, .8f); return; }
        if (g is { Old: true } || a is { Sticks: true }) { bool big = a?.M > 1; Say("twang", P, .6f, 26, big ? .42f : .6f); Say("wood", P, .6f, 26, big ? .42f : .6f, .05f); if (big) Say("thud", P, .5f, 28, .6f, .08f); Say("whoosh", P, .3f, 18, .8f, .1f); return; }
        if (g is { Auto: true } || g == null && mm < 45) { Auto(e, P, id); return; }
        if (a is { Smoke: true }) { float kg = a.M; if (kg < 1.3f) { Say("can", P, .42f, 40, 1.7f); return; } if (kg > 90) { Two("n_big", "n_bigF", P, Cl(.75f + kg * .0009f, .8f, 1.5f), 130, 260, Cl(1.15f - kg * .0005f, .78f, 1.1f), 1100, pri: true); return; } Two("can", "canF", P, .95f, 70, 130, Cl(1.12f - kg * .012f, .72f, 1.15f), 520); return; }
        for (int i = 0; i < Math.Min(bar, 3); i++)
        {
            float t = i * .09f + .02f * R(); if (mm >= 190) { float k = Cl(.7f + .4f * mm / 150, .7f, 1.7f) * (i == 0 ? 1 : .7f); Two("n_big", "n_bigF", P, k, 140 + mm * .4f, S.Ships[Math.Max(0, id)].K.EraI >= 13 ? 340 : 260, Cl(1.28f - mm * .0011f, .74f, 1.1f), 1500, t, i == 0); }
            else if (mm >= 70) Two("can", "canF", P, (i == 0 ? .95f : .65f), 88, 150, Cl(1.5f - mm * .0043f, .74f, 1.2f), 650, t); else Two("can", "c1F", P, .42f, 40, 56, 1.7f, 420, t); if (d > 6000) break;
        }
    }
    SeaGun Def(in Ev e, int id) => id >= 0 && (uint)e.B < (uint)S.Ships[id].MN && S.Ships[id].H.Mounts[e.B].Gun >= 0 ? S.Db.Guns[S.Ships[id].H.Mounts[e.B].Gun] : null;
    // 机关炮和近防炮：一条事件是一阵，照射速和发数把录音一段接一段放完。一条船上几十座一起打时只挑几座放
    void Auto(in Ev e, Vector3 P, int id)
    {
        if (id >= 0 && D(P) > 60 && Wait(ref _aa[id], _now, D(P) < 400 ? .07f : .2f)) return; var g = Def(e, id); float mm = Mm(Am(e.C)); int bar = id >= 0 && (uint)e.B < (uint)S.Ships[id].MN ? Math.Max(1, (int)S.Ships[id].H.Mounts[e.B].Barrels) : 1; float rpm = MathF.Max(60, (g?.Rpm ?? 400) * bar), dur = Cl(e.F * 60 / rpm, .1f, 3); _loud = _now;
        (string near, string far, float len, float r0, float r1, float k, float rate) q = rpm > 1800 && mm > 18 ? (mm < 25 ? "mini" : "gat2", "gatF", .55f, 60, 130, 1.1f, mm < 25 ? 1.05f : 1.1f) : mm < 18 ? ("hmg", "hmgF", .57f, 26, 40, .9f, 1) : mm < 32 ? ("ac", "acF", .40f, 38, 70, .9f, 1.25f) : ("c1", "c1F", Cl(60 / rpm, .11f, .6f), 46, 90, .95f, Cl(1.2f - mm * .0065f, .7f, 1)); int n = Math.Min(mm >= 32 ? 7 : 4, Math.Max(1, (int)MathF.Round(dur / q.len))); for (int i = 0; i < n; i++) Two(q.near, q.far, P, q.k, q.r0, q.r1, q.rate, 420, i * q.len * .97f, D(P) < 60);
    }
    void Volley(in Ev e, Vector3 P)
    {
        int id = Ship(e.A); int n = Math.Max(1, (int)e.F); var a = Am(e.C); bool black = a is { Smoke: true }; float d = D(P), near = Cl((230 - d) / 130, 0, 1); _loud = _now; if (near > 0) for (int i = 0, m = Math.Min(8, n); i < m; i++) Say(black ? "mus" : "rifle", P + Rv(id, 12), (black ? .9f : .7f) * MathF.Sqrt(near), 24, 1, 1.5f * R() * R() + .02f * i, .14f); if (near >= 1) return; float g = MathF.Sqrt(1 - near);
        if (black && n > 7) Say("rattle", P, Cl(.5f + n * .006f, .5f, 1.1f) * g, 46, 1, .1f); else Say(black ? "musF" : "rifF", P, .9f * g, 34, 1, .3f * R());
    }

    // ---- 爆炸、挨打 ----
    void Blast(Vector3 P, float w, bool black) { if (w <= 0) return; float L = MathF.Cbrt(w), r = Cl(1.32f - .115f * MathF.Log2(MathF.Max(.05f, w)), .55f, 1.5f); _loud = _now; if (black || w < 1.2f) Say("shell", P, Cl(.5f + .45f * L, .4f, 1.6f), 34 + 34 * L, Cl(1.25f - .22f * L, .6f, 1.4f), wet: .5f, pri: w > 1); else { Say("heb", P, MathF.Min(2.1f, .62f + .42f * L), 50 + 24 * L, r, wet: .55f, pri: true); if (D(P) > 300 && L > 1.6f) Say("canF", P, MathF.Min(1.5f, .4f + .28f * L), 60 + 30 * L, r * 1.05f, wet: .5f, pri: true); } }
    void Deep(Vector3 P, float w, float deep) { if (w <= .3f) { Say("splash", P, .5f, 34, 1.1f); return; } float L = MathF.Cbrt(w); _loud = _now; Say("n_deep", P, MathF.Min(2.2f, .5f + .25f * L), 60 + 34 * L, Cl(1.36f - .088f * L, .6f, 1.3f), pri: L > 2, wet: .7f, f: Cl(9000 - 60 * MathF.Max(0, deep), 3500, 9000)); }
    void Struck(int i, Vector3 P, float w) { float k = Cl(MathF.Cbrt(w) / 6, .4f, 1.4f); if (Wood(S.Ships[i])) { Say("n_crack", P, 1.1f * k, 100, .9f, .1f, pri: true); Say("n_smash", P, 1.4f * k, 100, .6f, pri: true); } else { Say("clang", P, 1.2f * k, 130, .36f, pri: true); Say("n_groan", P, 1.1f * k, 120, .7f, 1.1f, pri: true); Say("debr", P, .9f * k, 70, .6f, 1.6f); } Cries(i, 4, .5f); }
    BangLog _bang = new();                                                                        // 炸开的口子跟着命中再报一遍；只有甲板上自己的炸弹殉爆这种没有别的事件的，才由它出声
    // 打在船上：打穿木头是闷响带碎裂，铁和钢是铛的一声；里头炸开的再加一声闷炸
    void Hole(in Ev e, Vector3 P, bool pen)
    {
        int id = Ship(e.A); if (id < 0) return; if (e.C < 0) { if (e.G > .03f && !_bang.Told(e, P)) Blast(P, e.G, false); return; } var a = Am(e.C); float mm = e.F, kg = e.G, d = D(P); if (kg > .03f) _bang.Note(e, P); bool wood = Wood(S.Ships[id]); if (a is { Sticks: true }) { if (d < 90) Say(R() < .5f ? "thud" : "wood", P, .24f, 10, 1.1f, 0, .3f); return; } if (mm < 19 && kg < .05f) { if (d < 260) Say(wood ? "wood" : "ping", P, wood ? .26f : .4f, 14, wood ? .8f : .95f, 0, .3f); return; }
        float k = Cl(mm / 150, .12f, 2.4f); if (wood) { Say(R() < .25f ? "n_smash" : "smash", P, Cl(.5f + .55f * k, .5f, 1.4f), 40 + 50 * k, Cl(1.12f - .18f * k, .62f, 1.15f), pri: d < 200); if (pen && R() < .4f) Cries(id, 1 + (int)(2 * R())); }
        else { Say("clang", P, Cl((pen ? .42f : .6f) + .35f * k, .3f, 1.3f), 38 + 48 * k, Cl(1.35f - .36f * k, .42f, 1.4f), pri: k > 1); if (k > .9f && !pen) Say("n_groan", P, .4f * k, 60, 1.2f, .1f); if (pen && k > .6f) Say("debr", P, .5f * k, 40, 1, .15f); }
        if (kg > .03f) Blast(P, kg, a is { Smoke: true });
    }
    // 弹药库：先是压得人喘不过气的一声，滚很久；几秒以后碎块噼里啪啦落进海里
    void Magazine(Vector3 P, float w, int id)
    {
        float k = Cl(MathF.Cbrt(MathF.Max(50, w)) / 22, .35f, 1.5f); _loud = _now; Say("n_big", P, 2.2f * k, 420, .58f, pri: true, var: .03f, wet: .8f); Say("n_bigF", P, 2.2f * k, 900, .62f, .05f, .03f, pri: true, wet: .8f); Say("shell", P, 2.4f * k, 300, .42f, pri: true, var: .03f); Say("n_bigF", P, 1.4f * k, 700, .5f, 1.6f, pri: true); Say("debr", P, 1.3f * k, 110, .6f, .9f, pri: true);
        for (int i = 0; i < 12; i++) Say("splash", P + new Vector3(C(), 0, C()) * (150 * k), .5f + .5f * R(), 46, .8f + .5f * R(), 3 + 7 * R(), .2f); if (id >= 0) { if (Wood(S.Ships[id])) Say("n_crack", P, 1.3f * k, 140, .7f, .4f, pri: true); else Say("n_groan", P, 1.2f * k, 150, .6f, 2.2f, pri: true); }
    }
    void Ram(Vector3 P, float v, int a, int b)
    {
        float k = Cl(v / 5, .3f, 1.8f); bool w = b >= 0 && Wood(S.Ships[b]); if (w) { Say("n_smash", P, 1.4f * k, 120, .55f, pri: true); Say("smash", P, 1.1f * k, 100, .42f, .12f, pri: true); Say("n_creak", P, 1.2f * k, 80, .42f, .3f, pri: true); if (k > .7f) Say("n_crack", P, .8f * k, 90, 1, .2f, pri: true); } else { Say("clang", P, 1.6f * k, 140, .42f, pri: true); Say("n_groan", P, 1.4f * k, 130, .7f, .15f, pri: true); Say("n_groan", P, 1.1f * k, 110, .9f, 1.3f); Say("debr", P, 1 * k, 70, .7f, .3f); }
        if (b >= 0) Cries(b, 4); if (a >= 0 && k > .5f) Man(Yell(a), Deck(a), .5f, .4f, 30);
    }

    // ---- 声呐、号令、导弹 ----
    float _nPing, _nSig;
    void Ping(in Ev e, Vector3 P, int id) { if (id < 0 || Wait(ref _nPing, _now, 1.1f)) return; Say("n_ping", P, S.Mate(S.B.S[id].Own) ? .34f : .2f, S.Mate(S.B.S[id].Own) ? 90 : 40, e.C >= 0 ? 1.18f : S.Ships[id].K.EraI > 15 ? 1.1f : 1, 0, .02f, f: _under ? 16000 : 5000); }
    // 传令：有水手长的用哨子，古代东亚用鼓，别处吹号角
    void Signal(Vector3 P, int id) { if (id < 0 || Wait(ref _nSig, _now, 2.5f)) return; var q = S.Ships[id]; if (q.T.Fam is Fam.Junk or Fam.Tower or Fam.Japan or Fam.Fang) for (int i = 0; i < 3; i++) Say("n_beat", P, .5f, 60, 1, i * .42f, .02f); else if (q.K.EraI >= 9) Say("n_pipe", P, .22f, 60, 1, 0, .02f); else Say("horn", P, .26f, 60, 1.05f, 0, .04f, bus: Bus.Mus); }
    void MslGo(in Ev e, Vector3 P, int id)
    {
        var m = (uint)e.C < (uint)S.Db.Msls.Length ? S.Db.Msls[e.C] : null; if (m == null) return; _loud = _now; float big = Cl(MathF.Pow(MathF.Max(60, m.Mass) / 700, .3f), .5f, 1.6f); if (id < 0) { Say("mslS", P, .7f, 80, 1.15f / big); return; } Say("mslS", P, (m.Sam ? .95f : 1.5f) * MathF.Sqrt(big), m.Sam ? 90 : 120, Cl(1.05f / big, .6f, 1.4f), pri: true); Say("whoosh", P, .8f, 50, .6f, .15f); if (!m.Sam && D(P) < 700) Say("rktS", P, .8f * big, 70, .8f, .25f);
    }
    // 打赢了：离镜头最近的几条自己人的船上喊起来
    void Cheer(int team) { if (team != S.TeamOf(S.Me)) return; _hul.N = 0; for (int i = 0; i < _n; i++) if (S.Mate(S.B.S[i].Own) && S.B.S[i].S is SState.Ok or SState.Prize) _hul.Put(i, D(S.At[i].Origin)); for (int j = 0; j < _hul.N; j++) for (int k = 0; k < 2; k++) Man(Yell(_hul.Id[j]), Deck(_hul.Id[j]), .6f, .5f + 2.1f * k + .5f * R(), 46); }
}
