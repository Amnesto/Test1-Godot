using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 海战的声音。这里管声音怎么传过来、一直响着的声音；每种事件放什么在 SeaSound.On.cs，波形在 SynthSea.cs。
// 声音按战场时间走，每秒 340 米：发声的一刻记下来，声波到了镜头那里才响，所以十公里外的齐射先见火光，半分钟后才听见；镜头朝它飞过去就早一点听见。
// 看不见的敌船不出声（事件先问 S.Show，循环声看 S.Seen）
public sealed partial class SeaSound : ISeaPart
{
    public static bool Offline;                                                                        // 检查用：不开声卡，由调用的人自己叫 E.Mix.Block
    public Ear E; public float Ms; public int Said; public Action<string, Vector3, float> Tap; public float[] Oar = [];     // Tap 检查用：每放一声告诉它名字、地点、到耳朵时多响；Said 一共要过几声。Oar 每条桨船划到哪了（弧度，0 是桨叶刚入水），画桨的照着画，声音和动作就对得上
    SeaStage S; bool _on; Rnd _r = new(77); float _bt, _bt0, _now; Vector3 _eye; bool _under; int _n;     // _bt 战场时间；_now 真实时间，用来限制频率；_under 镜头在水下
    float R() => _r.F(); float C() => _r.C(); static Vector3 G(System.Numerics.Vector3 v) => SeaStage.G(v); static float Cl(float x, float a, float b) => x < a ? a : x > b ? b : x; float D(Vector3 p) => p.DistanceTo(_eye); static long Key(char c, int i) => (long)c << 32 | (uint)i;
    AmmoDef Am(int id) => id >= 0 && (id < SeaC.AmmoBase ? id < PhysDb.Get.Ammo.Length : id - SeaC.AmmoBase < S.Db.Ammo.Length) ? S.Db.AmmoOf(id) : null; static float Mm(AmmoDef a) => a == null ? 0 : (a.Dc > 0 ? a.Dc : a.DRef) * 1000; float Tnt(AmmoDef a) => a is { Burst: >= 0 } ? S.Db.BurstOf(a.Burst).W : 0;
    static bool Wood(SeaShip q) => q.T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite; int Ship(int i) => (uint)i < (uint)_n ? i : -1;

    public void Prepare(SeaStage s) { S = s; _on = !s.Shot || Offline; _n = s.Ships.Length; Oar = new float[_n]; _aa = new float[_n]; _moan = new float[_n]; _hiss = new float[_n]; _gone = new float[_n]; _cry = new float[_n]; for (int i = 0; i < _n; i++) Oar[i] = i * 2.4f % MathF.Tau; if (_on) Bank.Start(); }
    public void Load(SeaStage s)
    {
        S = s; _bt = _bt0 = s.T; if (s.Old?.Part<SeaSound>() is { } o && o._n == _n && o._on == _on) { o._heir = this; return; }                                             // 换画质：旧的收场时把混音器和还在路上的声音交过来，中间不断声
        if (!_on) return; E = new Ear(); E.Open(Offline ? null : s.Root); if (OS.GetCmdlineUserArgs().Any(a => a.StartsWith("bench"))) AudioServer.SetBusMute(0, true);                                                                                          // 量帧数时照样算，只是不响
    }
    public void Unload(SeaStage s) { if (_heir is { } h) { Oar.CopyTo(h.Oar, 0); _hiss.CopyTo(h._hiss, 0); _gone.CopyTo(h._gone, 0); h._q.AddRange(_q); h._now = _now; h._loud = _loud; h.E = E; _heir = null; } else E?.Close(); E = null; _q.Clear(); _on = false; }
    SeaSound _heir;

    [MethodImpl(Warm.FAST)]
    public void Frame(SeaStage s)
    {
        S = s; _bt0 = _bt; _bt = s.T; _now += s.Dt; float dt = MathF.Max(0, _bt - _bt0); for (int i = 0; i < _n; i++) Oar[i] = (Oar[i] + dt * Pace(s.B.S[i])) % MathF.Tau; if (E == null) return; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        _eye = s.Eye; _under = _eye.Y < s.WaterY(_eye.X, _eye.Z) - .2f; E.Begin(s.Cam, s.Dt); foreach (var e in s.Events) if (s.Show(e)) On(e, s.Where(e)); Waves0(dt); Air0(); if (!s.Paused) { Hulls0(); Fly0(); Shells0(); } E.End(); Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    // 桨手每秒划过多少弧度：慢划一分钟十八下，拼命时四十下
    static float Pace(in ShipSnap b) { float a = Cl(MathF.Max(MathF.Abs(b.OarL), MathF.Abs(b.OarR)), 0, 1); return a < .03f ? 0 : 1.9f + 2.3f * a; }

    // ---- 在路上的声音 ----
    struct Cry0 { public string K; public Vector3 P; public float At, Go, Ref, Rate, Var, Wet, F, Min, C; public Bus Bus; public bool Pri; } readonly List<Cry0> _q = [];
    // 在 p 处放一声。g 音量，refd 多近以内不再变响（米），t 再晚几秒，f 音色上限，min 轻到多少就不必放
    void Say(string k, Vector3 p, float g, float refd, float rate = 1, float t = 0, float var = .1f, float wet = 1, float f = 16000, bool pri = false, float min = .0034f, Bus bus = Bus.Sfx)
    {
        Said++; if (_q.Count >= 6000 || g * refd / (refd + MathF.Max(0, D(p) - 400)) < min) return; _q.Add(new Cry0 { K = k, P = p, At = _bt + t, Go = g, Ref = refd, Rate = rate, Var = var, Wet = wet, F = f, Min = min, Pri = pri, Bus = bus, C = _under ? 1480 : 340 });
    }
    // 声波走到镜头那里就放。镜头突然跳走、波早就过去了的，不补放
    void Waves0(float dt)
    {
        int w = 0; for (int i = 0; i < _q.Count; i++)
        {
            var q = _q[i]; float gone = (_bt - q.At) * q.C, d = q.P.DistanceTo(_eye); if (gone < d) { _q[w++] = q; continue; } if (gone - d > 80 + 1.6f * q.C * dt || (_bt - q.At) < 0) continue; float a = q.Go * q.Ref / (q.Ref + d); if (a < q.Min || Full(Bank.Id(q.K), a)) continue;
            Tap?.Invoke(q.K, q.P, a); E.Play(q.K, q.P, q.Go, q.Ref, q.Rate, q.Var, 0, q.Wet, _under ? 700 : q.F, q.Bus, q.Pri, true);
        }
        _q.RemoveRange(w, _q.Count - w);
    }
    // 同一种声音十分之一秒里放够六声就不再叠，除非更响：几十门高炮叠在一起只会糊成一片
    readonly Dictionary<int, (float T, int N, float A)> _gate = []; bool Full(int id, float a) { ref var g = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_gate, id, out _); if (_now - g.T > .1f) g = (_now, 0, 0); if (g.N >= 6 && a < g.A * .8f) return true; g.N++; g.A = MathF.Max(g.A, a); return false; }
    static bool Wait(ref float t, float now, float sec) { if (now < t) return true; t = now + sec; return false; }

    void Hum(long key, string k, Vector3 p, float g, float rate = 1, float refd = 16, Bus bus = Bus.Sfx, float f = 13000) { Tap?.Invoke(k, p, g * refd / (refd + D(p) * 1.15f)); E.Loop(key, k, p, g, rate, refd, bus, _under ? MathF.Min(f, 900) : f); }

    // ---- 天和水 ----
    float _nGull = 6; void Air0()
    {
        float x = _eye.X, z = _eye.Z, y = S.WaterY(x, z), h = MathF.Abs(_eye.Y - y); var p = new Vector3(x, y, z); if (_under) { Hum(1, "n_bub", _eye, .22f, .6f, 60, Bus.Amb, 900); Hum(2, "n_sea", _eye, .5f, .55f, 60, Bus.Amb, 420); return; }
        float w = S.Wind.Length(), rain = MathF.Max(S.Rain, S.Env.Rain); Hum(2, "n_sea", p, Cl(.55f + .03f * w, .6f, 1.05f) / (1 + h / 160), Cl(.86f + .012f * w, .86f, 1.1f), 300, Bus.Amb); if (w > 3) Hum(3, "wind", _eye, Cl((w - 3) * .022f, 0, .5f), .85f + .015f * w, 40, Bus.Amb); if (rain > .05f) Hum(4, "rain", p, .5f * rain, 1, 60, Bus.Amb);
        // 离岸近、天亮着、没下雨、好一会儿没人开炮，才有海鸥
        if (_now < _nGull) return; _nGull = _now + 4 + 9 * R(); if (S.Night > .3f || rain > .1f || h > 400 || _now - _loud < 25 || S.Map.Depth(x, z) > 45) return; var q = _eye + new Vector3(C() * 130, 12 + 25 * R(), C() * 130); for (int i = 0, n = 1 + (int)(R() * 3); i < n; i++) Say("n_gull", q, .20f, 26, .9f + .25f * R(), i * (.5f + .4f * R()), bus: Bus.Amb);
    }

    // ---- 船上一直响着的 ----
    struct Near(int n) { public readonly int[] Id = new int[n]; public readonly float[] D = new float[n]; public int N; public void Put(int i, float d) { int k = N; if (k == Id.Length) { if (d >= D[k - 1]) return; k--; } else N++; while (k > 0 && D[k - 1] > d) { Id[k] = Id[k - 1]; D[k] = D[k - 1]; k--; } Id[k] = i; D[k] = d; } }   // 最近的几条，从近到远
    Near _hul = new(3), _oar = new(1), _eng = new(3), _burn = new(4), _brawl = new(2), _down = new(3); float _nCreak = 2, _loud = -99; float[] _aa = [], _moan = [], _hiss = [], _gone = [], _cry = []; float _oarWas; int _oarId = -1, _stroke;
    [MethodImpl(Warm.FAST)]
    void Hulls0()
    {
        _hul.N = _oar.N = _eng.N = _burn.N = _brawl.N = _down.N = 0; for (int i = 0; i < _n; i++)
        {
            ref var b = ref S.B.S[i]; if (b.S == SState.Sunk) { if (_gone[i] > _bt) _down.Put(i, D(S.At[i].Origin)); continue; } if (!S.Seen[i] || b.S == SState.Fled) continue; float d = MathF.Max(0, D(S.At[i].Origin) - S.Ships[i].H.L * .35f), lim = b.Depth > 6 ? 0 : 1; if (lim > 0 && d < 320) _hul.Put(i, d); if (MathF.Max(MathF.Abs(b.OarL), MathF.Abs(b.OarR)) > .05f && d < 260) _oar.Put(i, d); if (b.Power > .03f && S.Ships[i].T.Prop > Prop.Sail && d < 900) _eng.Put(i, d); if (b.Fire > .02f && d < 2600) _burn.Put(i, d); if (b.FoeDeck > 0 && d < 500) _brawl.Put(i, d); if (b.S is SState.Sinking or SState.Scuttled) _down.Put(i, d);
            if (_hiss[i] > _bt) Hum(Key('h', i), "hiss", S.At[i] * G(S.Ships[i].H.Funnel), 1.1f, .8f, 50);
        }
        for (int j = 0; j < _hul.N; j++) { int i = _hul.Id[j]; var H = S.Ships[i].H; float v = S.Vel[i].Length(), k = MathF.Sqrt(H.L / 50); Hum(Key('w', i), "n_wash", Side(i), (.26f + MathF.Min(.75f, .075f * v)) * (j == 0 ? 1 : .8f), Cl(1.12f - .1f * k + .008f * v, .72f, 1.2f), 26 * k); }
        for (int j = 0; j < _eng.N; j++)
        {
            int i = _eng.Id[j]; var q = S.Ships[i]; var T = q.T; ref var b = ref S.B.S[i]; float k = MathF.Sqrt(MathF.Max(20, q.H.L) / 100); var p = S.At[i] * G(q.H.Funnel); if (T.Prop == Prop.Steam) Hum(Key('e', i), "n_eng", p, .22f + .42f * b.Power, Cl((.45f + .75f * b.Power) / MathF.Sqrt(k), .4f, 1.5f), 22 + 14 * k); else if (T.Prop == Prop.Diesel) { if (b.Depth < 3 || S.B.Unders[i].Snort) Hum(Key('e', i), "tank2", p, .24f + .34f * b.Power, Cl((.55f + .5f * b.Power) / k, .45f, 1.25f), 22 + 12 * k); } else if (b.Depth < 3) Hum(Key('e', i), "n_turb", p, .22f + .45f * b.Power, Cl((.72f + .5f * b.Power) / MathF.Sqrt(k), .6f, 1.4f), 24 + 20 * k);
        }
        for (int j = 0; j < _burn.N; j++) { int i = _burn.Id[j]; float f = S.B.S[i].Fire; Hum(Key('f', i), "fire", S.At[i] * new Vector3(0, S.Ships[i].H.Fb, 0), Cl(.2f + 1.1f * f, 0, 1.4f), Cl(1.05f - .35f * f, .7f, 1.1f), 34 + 60 * f); }
        for (int j = 0; j < _down.N; j++) { int i = _down.Id[j]; var o = S.At[i].Origin; float k = S.B.S[i].S == SState.Sunk ? Cl((_gone[i] - _bt) / 70, 0, 1) : .8f; Hum(Key('b', i), "n_bub", new Vector3(o.X, 0, o.Z), .95f * k, .8f, 40); }
        for (int j = 0; j < _brawl.N; j++) { int i = _brawl.Id[j]; Hum(Key('m', i), "brawl", S.At[i] * new Vector3(0, S.Ships[i].H.Fb + 1, 0), Cl(.35f + S.B.S[i].FoeDeck * .008f, .3f, 1), 1, 28, Bus.Vox); }
        Row0(); if (_now < _nCreak) return; _nCreak = _now + 1.8f + 5 * R(); for (int j = 0; j < Math.Min(2, _hul.N); j++) { int i = _hul.Id[j]; if (_hul.D[j] > 140 || S.B.S[i].S is SState.Sunk) continue; bool w = Wood(S.Ships[i]); float roll = MathF.Abs(S.At[i].Basis.X.Y); if (w || roll > .10f && R() < .5f) Say(w ? "n_creak" : "n_groan", Side(i), w ? .22f + MathF.Min(.5f, 2.4f * roll) : .12f, 22, w ? 1 : .8f, .6f * R(), .3f, bus: Bus.Amb); }
    }
    // 离镜头最近的那一段船舷：大船的水声不该都从船中间来
    Vector3 Side(int i) { var t = S.At[i]; var H = S.Ships[i].H; var l = t.AffineInverse() * _eye; float z = Cl(l.Z, -H.L * .45f, H.L * .45f); return t * new Vector3(MathF.Sign(l.X) * H.HalfAt(z, 0), .3f, z); }
    // 只给最近的一条桨船：每一下桨声；领桨的给拍子——东亚用鼓，地中海用双管笛，别处的小船没有
    [MethodImpl(Warm.FAST)]
    void Row0()
    {
        if (_oar.N == 0) { _oarId = -1; return; } int i = _oar.Id[0]; var q = S.Ships[i]; if (i != _oarId) { _oarId = i; _oarWas = Oar[i]; return; } bool hit = Oar[i] < _oarWas; _oarWas = Oar[i]; if (!hit) return; ref var b = ref S.B.S[i]; float a = MathF.Max(MathF.Abs(b.OarL), MathF.Abs(b.OarR)); var p = Side(i); _stroke++;
        Say("n_row", p, .34f + .28f * a, 20, .92f + .14f * a, 0, .08f); if (q.H.L > 28) Say("n_row", p + S.At[i].Basis.Z * q.H.L * (.3f * C()), .22f + .2f * a, 20, .85f + .1f * a, .05f, .1f); var m = S.At[i] * new Vector3(0, q.H.Fb + 1, 0); bool east = q.T.Fam is Fam.Junk or Fam.Tower or Fam.Japan or Fam.Fang; if (east && q.H.L > 20) Say("n_beat", m, .32f, 18, .95f, 0, .03f, bus: Bus.Amb); else if (q.T.Fam is Fam.Ancient or Fam.Galley && q.H.L > 26 && q.K.EraI < 8 && q.K.EraI > 1) { if (q.T.Fam == Fam.Ancient && (_stroke & 1) == 0) Say("n_aulos", m, .12f, 18, 1, 0, .02f, bus: Bus.Amb); else if (q.T.Fam == Fam.Galley) Say("n_beat", m, .24f, 18, 1.15f, 0, .03f, bus: Bus.Amb); }
    }

    // ---- 天上飞的 ---- 声音从它几秒前在的地方来，迎着耳朵飞的调子高；比声音还快的，飞过去了才听得见
    bool See(byte seen, byte fac) => S.SeeAll || S.Mate(fac) || (seen >> S.TeamOf(S.Me) & 1) != 0; Near _pln = new(8), _msl = new(6);
    bool Late(ref Vector3 p, Vector3 v, out float rate) { float d = D(p); p -= v * MathF.Min(6, d / 340); d = D(p); float vr = d > 1 ? v.Dot((_eye - p) / d) : 0; rate = Cl(1 / (1 - Cl(vr / 340, -1.5f, .9f)), .55f, 1.6f); return vr < 325; }
    [MethodImpl(Warm.FAST)]
    void Fly0()
    {
        var P = S.B.Planes; _pln.N = 0; for (int i = 0; i < P.N; i++) { ref var a = ref P[i]; if (!See(a.Seen, a.Fac) || a.S == PlaneS.Deck) continue; float d = D(G(a.P)); if (d < 9000) _pln.Put(i, d); }
        for (int j = 0; j < _pln.N; j++)
        {
            ref var a = ref P[_pln.Id[j]]; var T = S.Db.Planes[a.Def]; var p = G(a.P) - G(a.V) * (S.B.T - _bt); if (!Late(ref p, G(a.V), out float r)) continue; bool hit = a.S == PlaneS.Fall; float up = Cl(a.V.Y / 40, -.6f, .4f);
            if (T.Heli) Hum(Key('p', a.Id), T.Mass > 8500 ? "rotB" : T.Mass > 4200 ? "rot4" : "rot2", p, 1.15f, MathF.Min(1.15f, MathF.Sqrt(r)), 60); else Hum(Key('p', a.Id), T.Jet ? "jet" : "aero", p, (T.Jet ? 1.5f : T.Mass > 5000 ? 1.15f : .95f) * (hit ? .7f : 1), (T.Jet ? 1 : T.Mass > 5000 ? .74f : .96f) * r * (hit ? 1.25f : 1 - .22f * up), T.Jet ? 95 : 58);
        }
        var M = S.B.Msls; _msl.N = 0; for (int i = 0; i < M.N; i++) { ref var m = ref M[i]; if (!See(m.Seen, m.Fac)) continue; float d = D(G(m.P)); if (d < 2600) _msl.Put(i, d); }
        for (int j = 0; j < _msl.N; j++) { ref var m = ref M[_msl.Id[j]]; var p = G(m.P) - G(m.V) * (S.B.T - _bt); if (!Late(ref p, G(m.V), out float r)) continue; bool cruise = !m.Sam && m.Stage > 0; Hum(Key('g', m.Id), cruise ? "jet" : "hiss", p, cruise ? .9f : 1.1f, (cruise ? 1.45f : .9f) * r, 46); }
    }
    // 从镜头旁边飞过去的炮弹：实心圆弹嗡嗡地转，大口径长弹像一列火车开过头顶
    readonly HashSet<int> _shot = []; void Shells0()
    {
        if (S.B.Tick == _tick) return; _tick = S.B.Tick; if (_shot.Count > 3000) _shot.Clear(); var B = S.B.Shots; for (int i = 0; i < B.N; i++)
        {
            ref var b = ref B[i]; if (b.Wait > 0 || b.Wet || b.Arm is Weap.Arrow or Weap.Small) continue; var r = G(b.P) - _eye; var v = G(b.V); float vv = v.LengthSquared(); if (vv < 400) continue; float t = -r.Dot(v) / vv; if (t < -.3f || t > 1.3f) continue; float miss = (r + v * t).Length(); if (miss > 160) continue; var a = Am(b.Ammo); float mm = Mm(a); if (mm < 36 || miss > 20 + mm * .55f || !_shot.Add(b.Id)) continue; var p = G(b.P) + v * MathF.Max(0, t);
            if (a.Shape == DragShape.Sphere || a.Smoke) Say("ball", p, .5f, 26, Cl(1.25f - mm * .002f, .6f, 1.3f), MathF.Max(0, t - .6f)); else Say(mm > 180 ? "flut" : "whis", p, Cl(.3f + mm * .002f, .3f, 1.2f), 30 + mm * .16f, Cl(1.1f - mm * .0014f, .5f, 1.1f), MathF.Max(0, t - 1.0f));
        }
    }
    int _tick = -1;
}
