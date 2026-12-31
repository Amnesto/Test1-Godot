using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 枪炮声。先按武器自己写的 Sound，没写再看单兵武器表、兵种表，最后按弹药的物理量猜
public sealed partial class AudioPart
{
    enum Gt : byte { Mus, Rif, Burst, Pist, Shot, Loop, Bow, Throw, Sling, Flame, Rocket, Tube }
    // N 近、F 远的录音，G 音量，R 快慢，M 近换远的距离；Cnt 一段录音里有几发，Iv 每发间隔
    sealed class Gs(Gt t, string n, string f, float g, float r = 1, float m = 170) { public readonly Gt T = t; public readonly string N = n, F = f; public readonly float G = g, R = r, M = m; public readonly int Cnt = Syn.Burst.TryGetValue(n, out var b) ? b.n : 1; public readonly float Iv = Syn.Burst.TryGetValue(n, out var c) ? c.iv : 0; }
    static readonly Dictionary<string, Gs> GS = new()
    {
        ["musket"] = new(Gt.Mus, "mus", "musF", 1), ["rifmus"] = new(Gt.Mus, "rifle", "musF", 1, 1.2f), ["pistol"] = new(Gt.Pist, "mus", "musF", .5f, 1.45f), ["rif"] = new(Gt.Rif, "rifle", "rifF", .78f, 1, 150), ["snp"] = new(Gt.Rif, "rifle", "rifF", .78f, .94f, 150), ["atr"] = new(Gt.Rif, "rifle", "rifF", 1.15f, .66f, 150), ["gar"] = new(Gt.Burst, "garS", "rifF", .8f, 1, 150), ["sks"] = new(Gt.Burst, "garS", "rifF", .6f, 1.05f, 150), ["pst"] = new(Gt.Pist, "rifle", "rifF", .42f, 1.35f), ["sho"] = new(Gt.Shot, "mus", "musF", .8f, .82f),
        ["mit"] = new(Gt.Loop, "gat", "gat", .95f), ["gat"] = new(Gt.Loop, "gat", "gat", .95f), ["hmg"] = new(Gt.Burst, "hmg", "hmgF", 1), ["m50"] = new(Gt.Burst, "m50", "hmgF", 1.05f, 1, 210), ["ags"] = new(Gt.Burst, "agsS", "agsS", 1), ["mgn"] = new(Gt.Burst, "mini", "gatF", 1.05f, 1.08f, 260),
        ["lew"] = new(Gt.Burst, "lew", "lewF", .85f), ["m08"] = new(Gt.Burst, "lew", "lewF", .85f, .95f), ["bar"] = new(Gt.Burst, "lew", "lewF", .85f, 1.05f), ["cha"] = new(Gt.Burst, "cha", "lewF", .85f), ["mp"] = new(Gt.Burst, "smg", "lewF", .62f), ["vil"] = new(Gt.Burst, "vil", "lewF", .62f), ["m34"] = new(Gt.Burst, "m34", "m42F", .95f, 1, 210), ["m42"] = new(Gt.Burst, "m42", "m42F", 1, 1, 210), ["stg"] = new(Gt.Burst, "stg", "lewF", .8f), ["pps"] = new(Gt.Burst, "pps", "lewF", .62f),
        ["m4sd"] = new(Gt.Burst, "m4sd", "m4sdF", .29f, 1, 100), ["m250sd"] = new(Gt.Burst, "m250sd", "m250sdF", .37f, 1, 110),
        ["m16"] = new(Gt.Burst, "m16", "arF", .72f), ["akm"] = new(Gt.Burst, "akm", "arF", .86f), ["ak7"] = new(Gt.Burst, "ak7", "arF", .74f), ["m60"] = new(Gt.Burst, "m60", "lewF", .95f), ["pkm"] = new(Gt.Burst, "pkm", "lewF", .95f), ["saw"] = new(Gt.Burst, "saw", "lewF", .78f), ["flm"] = new(Gt.Flame, "flam", "flam", 1), ["baz"] = new(Gt.Rocket, "bazS", "bazS", 1.15f),
        ["bow"] = new(Gt.Bow, "twang", "twang", .3f), ["xbow"] = new(Gt.Bow, "twang", "twang", .34f, .8f), ["sling"] = new(Gt.Sling, "whoosh", "whoosh", .22f, 1.3f), ["throw"] = new(Gt.Throw, "whoosh", "whoosh", .22f)
    };
    static readonly Dictionary<string, int> Vulcan = new() { ["f4"] = 1, ["f16"] = 1, ["a10"] = 2 };                                     // 飞机上的六管炮
    PhysDb _db; Gs[] _wg = [], _ag = []; float[] _busy = [], _gbusy = [], _rat = [], _ratT = [], _whT = []; int[] _shN = [], _saN = []; Gs[] _shG = [], _saG = []; Vector3[] _shP = [], _saP = []; readonly List<int> _shU = [], _saU = []; const int Few = 8;
    float[] _hT0 = [], _hEnd = []; Vector3[] _hP = []; readonly List<int> _hold = []; readonly int[] _seen = new int[8192];              // 手摇机枪：每挺响到什么时候；已经响过啸声的弹丸
    float _nZip, _last = -99;                                                                                                   // _last 上次有人开枪的时间

    void PrepGuns()
    {
        _db = PhysDb.Get; _wg = new Gs[_db.Weapons.Length]; for (int i = 0; i < _wg.Length; i++) { var w = _db.Weapons[i]; if (w == null) continue; string s = w.Sound; if (string.IsNullOrEmpty(s)) s = _s.Db.Arm.TryGetValue(w.Key ?? "", out var a) || _s.Db.Arm.TryGetValue((w.Key ?? "").Split('.')[0], out a) ? a.Snd : _s.Db.Kind.TryGetValue(w.Key ?? "", out var k) ? k.Snd : null; _wg[i] = s != null && GS.TryGetValue(s, out var g) ? g : Guess(w.Ammo); }
        _ag = new Gs[_db.Ammo.Length]; for (int i = 0; i < _ag.Length; i++) _ag[i] = Guess(_db.Ammo[i]); int men = _s.Host.Battle.M.N; _busy = new float[men]; _gbusy = new float[_n * 8]; _hT0 = new float[_n * 8]; _hEnd = new float[_n * 8]; _hP = new Vector3[_n * 8]; _rat = new float[_n]; _ratT = new float[_n]; _whT = new float[_n]; _shN = new int[_n]; _saN = new int[_n]; _shG = new Gs[_n]; _saG = new Gs[_n]; _shP = new Vector3[_n * Few]; _saP = new Vector3[_n * Few]; Array.Fill(_seen, -1);
    }
    static float Mm(AmmoDef a) => a == null ? 8 : a.DRef < 1 ? a.DRef * 1000 : a.DRef;                                                   // 口径毫米
    static Gs Guess(AmmoDef a)
    {
        if (a == null) return GS["rif"]; float d = Mm(a); switch (a.Look) { case "arrow": case "bolt": return GS["bow"]; case "javelin": case "pilum": return GS["throw"]; case "stone": case "bola": return GS["sling"]; case "flame": return GS["flm"]; case "rocket": case "missile": return GS["baz"]; }
        if (a.Sticks) return a.M > .2f ? GS["throw"] : GS["bow"]; if (a.V0 < 60 && !a.Smoke) return GS["sling"]; if (a.Smoke) return a.Shape == DragShape.Sphere ? GS["musket"] : GS["rifmus"]; return d > 11.5f ? GS["m50"] : d < 10 && a.V0 < 520 ? GS["pst"] : GS["rif"];
    }
    AmmoDef Ammo(int i) => (uint)i < (uint)_db.Ammo.Length ? _db.Ammo[i] : null;
    // 这个人用这种弹打的是哪件武器
    Gs OfMan(int man, int ammo, out int per, out bool auto) { per = 1; auto = false; var A = _s.B.Arm; if ((uint)man < (uint)A.Length && (uint)A[man] < (uint)_wg.Length && _db.Weapons[A[man]] is { } w && (w.Ammo == null || w.Ammo.Id == ammo || w.Auto && w.Ammo.Shape == Ammo(ammo)?.Shape)) { per = w.Per; auto = w.Auto; return _wg[A[man]]; } return (uint)ammo < (uint)_ag.Length ? _ag[ammo] : GS["rif"]; }

    // 近处用近的录法，远了换远的，中间掺着来
    void Two(string k, string kf, Vector3 p, float g, float rate, float var, float m, bool pri, int un, float refd = 24, float t = 0) { float d = D(p, un), n = Cl((m - d) / 90, 0, 1); if (n > 0) Play(k, p, g * MathF.Sqrt(n), refd, rate, var, t, pri: pri, un: un, loud: 120); if (n < 1) Play(kf, p, g * 1.15f * MathF.Sqrt(1 - n), refd * 1.33f, rate, var, t, pri: pri, un: un, loud: 120); }

    // 一发手持武器。弓、火枪先攒起来，一帧末尾一起放（Guns）
    void ShotSnd(in Ev e)
    {
        int u = e.A; if ((uint)u >= (uint)_n) return; var U = _u[u]; if (e.B < 0 || U.Cls is Cls.Veh or Cls.Air || U.Cls == Cls.Art && (U.K.Mg || U.K.Ags)) { GunSnd(e); return; }
        _last = _now; var P = Stage.G(e.P); var g = OfMan(e.B, e.C, out int per, out bool auto); switch (g.T)
        {
            case Gt.Mus: Gather(u, P, g, _shN, _shG, _shP, _shU); return;
            case Gt.Bow: case Gt.Throw: case Gt.Sling: Gather(u, P, g, _saN, _saG, _saP, _saU); return;
            case Gt.Rif: Two(g.N, g.F, P, g.G, g.R, .12f, g.M, false, u); if (g.R > .8f && D(P, u) < 32) { Play("steel", P, .10f, 6, 1.25f, t: .62f + R() * .3f, un: u); Play("wood", P, .05f, 6, 1.6f, t: .95f + R() * .3f, un: u); } return;   // 拉枪栓
            case Gt.Pist: Play(g.N, P, g.G, 14, g.R, .16f, un: u, loud: 90); if (D(P, u) > 90) Play(g.F, P, g.G * .7f, 18, g.R, .16f, un: u, loud: 90); return;
            case Gt.Shot: if (Busy(_busy, e.B, .12f)) return; Play("mus", P, .8f, 20, .82f, un: u, loud: 100); Play("steel", P, .14f, 7, .8f, t: .42f, un: u); return;
            case Gt.Burst: if (Long(g, P, _busy, e.B, e, D(P, u) < 60)) return; Burst(g, P, _busy, e.B, u, per, auto); if (g.N == "garS" && U.K.Nat is "xu" or "za" or "va" && D(P, u) < 34 && R() < .11f) Play("clip", P, .13f, 6, t: .32f, un: u); return;
            case Gt.Flame: if (!Busy(_busy, e.B, 1.1f)) Play("flam", P, 1, 22, pri: true, un: u); return;
            case Gt.Rocket: LaunchSnd(e); return;
            default: Gat(u, 0, P, per); return;
        }
    }
    bool Busy(float[] b, int i, float sec) { if ((uint)i >= (uint)b.Length) return false; if (_now < b[i]) return true; b[i] = _now + sec; return false; }
    // 点射：一段录音含好几发。不管模拟是一发报一次还是一串报一次，录音都接得上
    void Burst(Gs g, Vector3 P, float[] busy, int i, int u, int per, bool auto)
    {
        if (per <= 1 && !auto) { Two("rifle", "rifF", P, g.G, g.R * (g.N == "garS" ? 1.03f : .98f), .1f, 150, false, u); return; }
        if (Busy(busy, i, g.Cnt * g.Iv * .92f)) return; float d = D(P, u); if (g.N == "agsS") { Play("agsS", P, 1, 34, 1, .04f, pri: true, un: u, loud: 80); return; } Two(g.N, g.F, P, g.G, g.R, .05f, g.M, d < 60, u);
    }
    // 机枪的长点射：一段录音只有四五发，照这一梭子的发数和射速一段接一段放完
    bool Long(Gs g, Vector3 P, float[] busy, int i, in Ev e, bool pri)
    {
        int n = (int)e.F; if (e.G <= 0 || g.Iv <= 0 || g.N == "agsS" || n <= g.Cnt) return false; float k = Cl(g.Iv / e.G, .85f, 1.25f), len = g.Cnt * g.Iv / k; int m = Math.Max(1, (int)MathF.Round(n * e.G / len)); if (Busy(busy, i, m * len * .97f)) return true;
        for (int q = 0; q < m; q++) Two(g.N, g.F, P, g.G, g.R * k, .015f, g.M, pri, e.A, t: q * len); return true;
    }
    void Gather(int u, Vector3 P, Gs g, int[] cnt, Gs[] gs, Vector3[] ps, List<int> l) { int n = cnt[u]++; if (n == 0) { l.Add(u); gs[u] = g; } if (n < Few) ps[u * Few + n] = P; else { int k = (int)(R() * cnt[u]); if (k < Few) ps[u * Few + k] = P; } }
    // 手摇、蜂窝机枪：哒哒声一直响到这一梭子打完
    void Gat(int u, int gun, Vector3 P, int per) { int i = u * 8 + (gun & 7); bool on = _now < _hEnd[i]; if (!on) { _hT0[i] = _now; if (!_hold.Contains(i)) _hold.Add(i); } _hP[i] = P; _hEnd[i] = MathF.Max(_hEnd[i], _now + (on || per <= 1 ? .3f : MathF.Min(3, per * .092f))); _last = _now; }

    // 有架子的、车上的、飞机上的
    void GunSnd(in Ev e)
    {
        int u = e.A; if ((uint)u >= (uint)_n) return; var U = _u[u]; var K = U.K; var P = Stage.G(e.P); var a = Ammo(e.C); float mm = Mm(a); _last = _now; int gun = Math.Max(0, e.B); if (e.B >= U.O && e.B < U.O + U.N0) gun = (e.B - U.O) / 6; int key = u * 8 + (gun & 7);
        if (a != null && (a.Guide != Guide.None || a.Thrust > 0 && a.Look is "rocket" or "missile")) { LaunchSnd(e); return; }
        if (U.Cls == Cls.Air) { AirGun(u, key, P, mm); return; }
        if (U.Cls == Cls.Veh)
        {
            _s.Db.Veh.TryGetValue(K.Vh ?? "", out var V); VehGun w = null; if (V != null) { if (e.B >= 0 && e.B < V.W.Length) w = V.W[e.B]; if (w == null || (w.K == 'g') != (mm >= 35 && !(w.Cn >= 20))) foreach (var q in V.W) if (q.K == 'g' == mm >= 35) { w = q; break; } }
            if (w == null ? mm >= 35 : w.K == 'g') { float r = Cl(1.75f - mm * .006f, .95f, 1.6f); Cannon(P, .95f, .6f, r, u); return; } Auto(w?.Sd, w is { Cn: > 0 } ? MathF.Max(w.Cn, mm) : mm, w is { Iv: > 0 } ? w.Iv : .16f, a, key, P, u, .97f); return;
        }
        if (K.Mg || K.Ags || mm < 20) { string s = K.Snd; if (s == null) { var g = OfMan(e.B >= U.O ? e.B : U.O, e.C, out int per, out _); if (g.T == Gt.Loop) { Gat(u, gun, P, per); return; } if (!K.Modern && g.T == Gt.Burst) { Burst(g, P, _gbusy, key, u, 9, true); return; } } else if (K.Modern && GS.TryGetValue(s, out var lg) && lg.T == Gt.Burst && Long(lg, P, _gbusy, key, e, true)) return; Auto(s, mm, .16f, a, key, P, u, 1); return; }
        if (K.Mo || a?.Look == "mortar") { Play("tube", P, 1, 36, Cl(1.15f - (a?.M ?? 5) * .02f, .8f, 1.15f), pri: true, un: u, loud: 60); return; }
        if (K.Rl) { Play("rktS", P, 1.1f, 60, pri: true, wet: .4f, un: u, loud: 60); return; }
        // 大炮：黑火药炮闷，无烟火药的钢炮脆；口径越大越沉
        if (!K.Modern) { float r = (K.Sm ? 1.75f : K.Lob ? .80f : K.Ns != 0 ? 1.22f : K.Bl ? 1.10f : 1) * Cl(MathF.Pow(100 / MathF.Max(40, mm), .3f), .82f, 1.2f); Cannon(P, K.Sm ? .6f : 1.35f, K.Sm ? .4f : .95f, r, u, 230, 130); }
        else { Cannon(P, 1.4f, .95f, K.Lob ? K.Gen >= Gen.Cw60 ? Cl(1.22f - mm * .003f, .72f, .95f) : .86f : 1.28f, u); if (D(P, u) < 50) Play("steel", P, .22f, 10, .6f, t: .9f, un: u); }
    }
    void Cannon(Vector3 P, float near, float far, float rate, int u, float m = 240, float w = 140) { float n = Cl((m - D(P, u)) / w, 0, 1); if (n > 0) Play("can", P, near * MathF.Sqrt(n), 48, rate, pri: true, wet: .52f, un: u, loud: 150); if (n < 1) Play("canF", P, far * MathF.Sqrt(1 - n), 62, rate, pri: true, wet: .4f, un: u, loud: 150); }
    // 机枪、机关炮。打得慢的机关炮一发一发地响，跟曳光弹对上
    void Auto(string s, float mm, float iv, AmmoDef a, int key, Vector3 P, int u, float rate)
    {
        if (s == "mgn" || iv < .04f && mm >= 20) { if (!Busy(_gbusy, key, .5f)) Two(mm >= 23 ? "gat2" : "mini", "gatF", P, 1.05f, mm >= 20 ? .8f : 1.08f, .04f, 260, true, u); return; }
        if (s == "ags" || mm is > 28 and < 45 && a is { V0: < 330 }) { if (!Busy(_gbusy, key, .6f)) Play("agsS", P, 1, 34, 1, .04f, pri: true, un: u, loud: 80); return; }
        if (mm >= 19.5f) { float r = Cl(1.24f - .008f * mm, .78f, 1.1f); if (iv < .2f) { if (!Busy(_gbusy, key, .44f)) Two("ac", "acF", P, 1.1f, r, .04f, 170, true, u); } else if (!Busy(_gbusy, key, iv * .8f)) Two("c1", "c1F", P, 1, r, .04f, 170, true, u); return; }
        var g = s != null && GS.TryGetValue(s, out var q) && q.T == Gt.Burst ? q : mm > 11.5f ? GS["m50"] : GS["hmg"]; if (!Busy(_gbusy, key, g.Cnt * g.Iv * .92f)) Two(g.N, g.F, P, MathF.Max(1, g.G), g.R * rate, .04f, g.M, true, u);
    }
    void AirGun(int u, int key, Vector3 P, float mm)
    {
        var K = _u[u].K; _s.Db.Air.TryGetValue(K.Ac ?? "", out var A); if (Vulcan.TryGetValue(K.Ac ?? "", out int v) && mm >= 19) { if (!Busy(_gbusy, key, .5f)) Two(v > 1 ? "gat2" : "mini", "gatF", P, v > 1 ? 1.1f : .9f, v > 1 ? .95f : .85f, .04f, 260, true, u, 40); }
        else if (A is { Hel: true } && mm < 19) { if (!Busy(_gbusy, key, .48f)) Two("m60", "lewF", P, .95f, 1, .04f, 170, true, u, 30); } else if (mm >= 19) { bool jet = A is { Jet: true }; if (!Busy(_gbusy, key, jet ? .38f : .44f)) Two(jet ? "avc" : "ac", jet ? "m42F" : "acF", P, .9f, .95f + R() * .07f, .04f, 260, true, u, 40); } else if (!Busy(_gbusy, key, .5f)) Two("hmg", "hmgF", P, .7f, 1.08f, .04f, 240, true, u, 36);
    }
    // 火箭、导弹、火箭筒、枪榴弹
    void LaunchSnd(in Ev e)
    {
        int u = e.A; var P = Stage.G(e.P); var a = Ammo(e.C); var K = (uint)u < (uint)_n ? _u[u].K : null; if (a == null || a.Key == "msl_fpv") return; _last = _now; if (Busy(_busy, e.B, .15f)) return;                    // Shot 和 Launch 都报了的只响一次
        if (a.Guide != Guide.None || a.Look == "missile") Play("mslS", P, 1.25f, 55, .95f + R() * .1f, pri: true, wet: .45f, un: u, loud: 60);
        else if (a.Look is "mortar") Play("tube", P, 1, 36, Cl(1.15f - a.M * .02f, .8f, 1.15f), pri: true, un: u, loud: 60);
        else if (K is { Cls: Cls.Air } or { Rl: true }) Play("rktS", P, 1.1f, 60, pri: true, wet: .4f, un: u, loud: 60);
        else if (a.Look is "grenade" or "stick" || a.M < 1 && a.Thrust <= 0) Play("tube", P, .5f, 16, 1.35f, un: u, loud: 60);
        else if (a.Thrust <= 0 && a.V0 < 90) Play("tube", P, .9f, 34, 1.25f, pri: true, wet: .45f, un: u, loud: 60);                                                      // “铁拳”、PIAT：一声闷响抛出去
        else { bool cw = K != null && K.Gen >= Gen.Cw60; Play("bazS", P, cw ? 1.05f : 1.15f, 34, a.Look == "shell" ? .85f : cw ? 1.12f : 1, pri: true, wet: .45f, un: u, loud: 80); }
    }

    // ---- 每帧一次：把攒的齐射放出来；手摇机枪；弹丸从镜头边上飞过 ----
    void Guns()
    {
        foreach (int u in _shU) // 火枪：近处逐枪，远处合成一片
        {
            int n = _shN[u]; _shN[u] = 0; var g = _shG[u]; var Pu = At(u); float d = D(_shP[u * Few], u), near = Cl((130 - d) / 80, 0, 1); int m = Math.Min(n, near > 0 ? 7 : 4); float q = MathF.Sqrt((float)n / m);
            for (int i = 0; i < m; i++) { var P = _shP[u * Few + i]; float t = R() * .05f; if (near > 0) Play(g.N, P, .80f * MathF.Sqrt(near) * q, 20, 1, .18f, t, un: u, loud: 100); if (near < 1) Play(g.F, P, .95f * MathF.Sqrt(1 - near) * q, 26, g.R, .2f, t, un: u, loud: 100); }
            _rat[u] = _rat[u] * MathF.Exp(-(_now - _ratT[u]) / .2f) + n; _ratT[u] = _now; if (_rat[u] > 9 && !Busy(_whT, u, 1.3f)) Play("rattle", Pu, .7f * MathF.Min(1.6f, MathF.Sqrt(_rat[u] / 14)), 26, 1, .12f, .04f, un: u, loud: 100);
        }
        _shU.Clear();
        foreach (int u in _saU) // 弓弩、标枪、投石：弦响，一阵呼啸，过一会儿从对面头上落下来
        {
            int n = _saN[u]; _saN[u] = 0; var g = _saG[u]; bool jv = g.T != Gt.Bow; int m = Math.Min(n, 4); float q = MathF.Sqrt((float)n / m); for (int i = 0; i < m; i++) { var P = _saP[u * Few + i]; if (jv && g.T == Gt.Throw && R() < .6f) Play("grunt", P, .22f * q, 9, 1, .25f, R() * .06f, bus: Bus.Vox, un: u); else if (jv) Play("whoosh", P, .22f * q, 9, g.R, .25f, R() * .06f, un: u); else { Play("twang", P, g.G * q, 10, g.R, .2f, R() * .06f, un: u); if (g.R < .9f) Play("wood", P, .16f * q, 8, 1.1f, .2f, R() * .05f, un: u); } }
            if (Busy(_whT, u, .7f)) continue; Play("whoosh", At(u), .26f * MathF.Min(2, MathF.Sqrt(n)), 18, 1, .25f, .05f, un: u); int e = _s.B.U[u].Tgt; if ((uint)e < (uint)_n && _s.B.U[e].N > 0) { var E = At(e); float dd = E.DistanceTo(At(u)) / (jv ? 21 : 46); Play("whoosh", E, .20f * MathF.Min(2, MathF.Sqrt(n)), 14, 1, .25f, dd * .7f); }
        }
        _saU.Clear();
        for (int k = _hold.Count - 1; k >= 0; k--) { int i = _hold[k]; if (_now >= _hEnd[i]) { _hold.RemoveAt(k); continue; } Loop(Key('q', i), "gat", _hP[i], .95f, 1, 34, un: i / 8, loud: 80); }
        Passing();
    }
    int _tick = -1;
    Near _fpvSound = new(3);
    // 实心弹、炮弹掠过镜头的呼啸，快落下来的炮弹的哨音，子弹从耳边过的一声尖响，导弹的嘶嘶声
    void Passing()
    {
        _fpvSound.N = 0;
        var F = _s.B.Fly; int n = _s.B.NFly, hiss = 0; bool fresh = _s.B.Tick != _tick; _tick = _s.B.Tick; var am = _db.Ammo; for (int i = 0; i < n; i++)
        {
            ref var f = ref F[i]; if (f.State is 0 or 4 || (uint)f.Ammo >= (uint)am.Length) continue; var a = am[f.Ammo];
            if (a.Key == "msl_fpv")
            {
                if (!_s.Host.Paused && f.State == 1 && f.T0 <= _s.T)
                {
                    float dist = D(Stage.G(f.P));
                    if (dist < 140) _fpvSound.Put(i, dist);
                }
                continue;
            }
            if (a.Guide != Guide.None) { if (hiss < 2) { var h = Stage.G(f.P); if (D(h) < 220) { hiss++; Loop(Key('s', f.Id), "hiss", h, .6f, 1, 22); } } continue; }
            if (!fresh || a.Sticks) continue; int q = f.Id & 8191; if (_seen[q] == f.Id) continue; var v = Stage.G(f.V); float sp = v.Length(); if (sp < 25) continue; var p = Stage.G(f.P); float mm = Mm(a), T0 = (_eye - p).Dot(v) / (sp * sp);
            if (mm < 26) { if (sp > 200 && T0 > -.06f && T0 < .06f && _now > _nZip) { float d = (p + v * T0).DistanceTo(_eye); if (d < 7) { _seen[q] = f.Id; _nZip = _now + .05f; Play("zip", p + v * T0, .3f, 9, nd: true); } } continue; }
            bool lob = v.Y < -.35f * sp || a.Look is "bomb" or "mortar"; if (!lob) { if (T0 < 0 || T0 > .7f || sp < 60) continue; var c = p + v * T0; float d = D(c); if (d > 46) continue; _seen[q] = f.Id; Play("ball", c, .55f, 13, sp > 480 ? 1.35f : 1, .2f, MathF.Max(0, T0 - .55f), nd: true); continue; }
            if (v.Y > 0) continue; float gy = p.Y - _s.Ground.Y(p.X, p.Z), T1 = (v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 19.6f * MathF.Max(0, gy)))) / 9.8f; if (T1 > 1.35f || T1 < .2f) continue; var L = p + v * T1; L.Y = _s.Ground.Y(L.X, L.Z); _seen[q] = f.Id; if (D(L) > 230) continue; bool mo = a.Look == "mortar"; Play(mo ? "flut" : "whis", L, mo ? .42f : .55f, 40, (mo ? 1.15f : 1.45f) / MathF.Max(.7f, T1), .1f, nd: true, pri: true);
        }
        // 飞行物的位置和速度决定声像及掠过时的音高，飞行结束或暂停时混音器自动淡出。
        for (int j = 0; j < _fpvSound.N; j++)
        {
            ref var f = ref F[_fpvSound.Id[j]];
            var v = Stage.G(f.V); var p = Stage.G(f.P) - v * (_s.B.T - _s.T);
            float spin = Cl((_s.T - f.T0) / .34f, 0, 1), vr = v.Dot((p - _eye).Normalized());
            float rate = (.58f + .37f * spin + .002f * v.Length() + (f.Id & 3) * .018f) * Cl(340 / (340 + vr), .82f, 1.18f);
            Loop(Key('d', f.Id), "fpv", p, .52f * spin * Cl((140 - D(p)) / 38, 0, 1), rate, 11);
        }
    }
}
