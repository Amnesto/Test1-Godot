using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 鼓点、号角、呐喊按国家和年代；远处的炮声、风、雨、鸟。规则照网页版 audio.js 和 w1_snd.js
public sealed partial class AudioPart
{
    // 八拍一组：(拍内位置, 鼓, 音量)。A 重音 T 轻 b 大鼓 h 立鼓 t 双音木鼓 g 锣
    static readonly Dictionary<string, (float t, char d, float v)[][]> DR = new()
    {
        ["fr"] = [[(0, 'A', 1), (0, 'b', 1)], [(0, 'T', .7f)], [(0, 'A', .9f)], [(0, 'T', .6f), (.5f, 'T', .55f)], [(0, 'A', 1), (0, 'b', .9f)], [(0, 'T', .6f), (.33f, 'T', .5f), (.66f, 'T', .55f)], [(0, 'A', .95f), (.5f, 'T', .6f)], [(0, 'A', .9f), (0, 'b', .7f)]],
        ["br"] = [[(0, 'A', 1), (0, 'b', 1)], [(0, 'T', .6f), (.5f, 'T', .6f)], [(0, 'A', .9f)], [(0, 'T', .5f), (.25f, 'T', .45f), (.5f, 'T', .5f), (.75f, 'T', .55f)], [(0, 'A', 1), (0, 'b', .9f)], [(.5f, 'T', .6f)], [(0, 'A', .9f), (.5f, 'A', .8f)], [(0, 'T', .7f), (0, 'b', .7f)]],
        ["ch"] = [[(0, 'A', 1), (.5f, 'T', .6f), (.75f, 'T', .6f)], [(0, 'A', 1), (0, 'b', .9f)], [(0, 'A', .95f), (.5f, 'T', .6f), (.75f, 'T', .6f)], [(0, 'A', 1), (0, 'b', .9f)], [(0, 'A', .9f), (.5f, 'A', .8f)], [(0, 'A', .9f), (.5f, 'T', .6f), (.75f, 'T', .6f)], [(0, 'A', .95f), (.5f, 'A', .85f)], [(0, 'A', 1), (0, 'b', 1)]],
        ["old"] = [[(0, 'b', 1), (0, 'A', .7f)], [(0, 'b', .8f)], [(0, 'b', 1), (.5f, 'T', .6f), (.75f, 'T', .6f)], [(0, 'A', .9f), (.5f, 'A', .8f)], [(0, 'b', 1)], [(0, 'b', .8f), (.66f, 'T', .5f)], [(0, 'b', 1), (0, 'A', .8f)], [(.5f, 'T', .5f), (.75f, 'T', .5f)]],
        ["az"] = [[(0, 'h', 1), (.5f, 't', .5f)], [(0, 't', .7f), (.25f, 't', .4f)], [(0, 'h', .8f)], [(0, 't', .7f), (.5f, 't', .6f), (.75f, 't', .5f)], [(0, 'h', 1)], [(0, 't', .7f), (.5f, 'h', .6f)], [(0, 'h', .9f), (.5f, 't', .5f)], [(0, 't', .7f), (.25f, 't', .5f), (.5f, 't', .6f)]],
        ["cn"] = [[(0, 'b', 1), (0, 'h', .8f)], [(.5f, 'h', .5f)], [(0, 'b', .9f), (.5f, 'h', .5f), (.75f, 'h', .5f)], [(0, 'h', .7f)], [(0, 'b', 1), (0, 'g', .16f)], [(0, 'h', .6f), (.5f, 'h', .6f)], [(0, 'b', .9f)], [(0, 'h', .6f), (.33f, 'h', .5f), (.66f, 'h', .6f)]],
        ["zu"] = [[(0, 'h', 1), (0, 'b', .9f)], [], [(0, 'h', .8f)], [(.5f, 'h', .6f)], [(0, 'h', 1), (0, 'b', .9f)], [], [(0, 'h', .8f), (.5f, 'h', .6f)], [(0, 'h', .7f)]]
    };
    // 东方诸国敲大鼓；这些国家呼啸着冲；这些国家喊“乌拉”
    static readonly HashSet<string> CN = [.. "mi yi zw ji cu gw qi qb jn bk qn zo gc gv gq ha tg sg mg qg mo".Split(' ')], WHO = [.. "ic ga de xn az zu cs mo".Split(' ')], HUR = [.. "am te gz uz ec nd bw bc rs gb pr ru ao sw px ge us pk ah bx au hr".Split(' ')], Med = [.. "bz ia gp rr re em hm lm".Split(' ')];
    static readonly Dictionary<string, string> YL = []; float _nHorn, _nConch, _nFar, _nLark; bool _gunAge, _front, _over;
    static AudioPart() { foreach (var s in "wb:hurrah wf:vive wd:hurrah wu:yell wi:roar wr:hurrah wa:hurrah xb:hurrah xf:vive xd:hurrah xu:yell xi:roar xr:hurrah xj:roar xc:roar va:yell vb:hurrah vr:hurrah vc:roar vn:roar za:yell zb:hurrah zr:hurrah zc:roar ua:yell ub:hurrah ur:hurrah uc:roar fr:vive fi:vive fz:vive".Split(' ')) { var p = s.Split(':'); YL[p[0]] = p[1]; } foreach (var n in HUR) YL[n] = "hurrah"; foreach (var n in WHO) YL[n] = "whoop"; }
    static string Yell(string nat) => nat != null && YL.TryGetValue(nat, out var y) ? y : "roar";
    string Nat(int fac) => (uint)fac < (uint)_s.Setup.Factions.Count ? _s.Setup.Factions[fac].Nation : null; string EraOf(int u) => _u[u].Era?.Key ?? "nap";
    bool Drummer(int u) => EraOf(u) is "dis" or "tyw" || Med.Contains(EraOf(u));

    // 双方各取最近的一队：步伐走到半拍打一下，冲锋时急促
    void Drums()
    {
        for (int j = 0; j < 2; j++)
        {
            ref var r = ref j == 0 ? ref _drA : ref _drB; if (r.N == 0) continue; int u = r.Id[0]; ref var b = ref _s.B.U[u]; if (b.N <= 2 || b.State != UState.Ok) continue; float speed = MathF.Max(1, _s.Host.Speed), beat; bool ch = b.Charge || b.Run; if (ch) { beat = .36f; if (_drT[u] > _now + .05f) continue; _drT[u] = MathF.Max(_now, _drT[u]) + beat; } else { int h = (int)(_vph[u] * 2); if (_drH[u] == h) continue; _drH[u] = h; beat = .46f / Cl(b.Speed / 1.75f, .5f, 1.5f) / speed; }
            int k = _drK[u] = (_drK[u] + 1) % 8; string n = _u[u].K.Nat; var P = At(u, 1.3f); float g = .34f * (ch ? 1.15f : 1); foreach (var (t, d, v) in DR[n == "ic" ? "az" : n is "az" or "zu" ? n : CN.Contains(n ?? "") && n != "qg" ? "cn" : Drummer(u) ? "old" : n is "fr" or "fk" or "fi" ? ch ? "ch" : "fr" : "br"][k]) Play(d switch { 'A' => "drA", 'T' => "drT", 'b' => "bass", 'h' => "hue", 't' => "tepo", _ => "gong" }, P, g * v * (d is 'A' or 'T' ? 1 : 1.3f), 30, 1, .03f, t * beat, nd: true, bus: Bus.Mus, un: u);
        }
        // 起冲
        var U = _s.B.U; for (int u = 0; u < _n; u++) if (U[u].Charge && U[u].N > 3 && U[u].State == UState.Ok && U[u].Speed > (_u[u].Cls == Cls.Cav ? 3 : 2.2f)) { if (_s.T - _callT[u] > 14) Call(u); _callT[u] = _s.T; }
    }
    // 只吹号
    void Horn(int u)
    {
        var P = At(u, 1.6f); string n = _u[u].K.Nat ?? ""; if (_u[u].K.Modern) { Play("whst", P, .42f, 38, 1, .04f, pri: true, bus: Bus.Mus, un: u); return; }
        if (n is "az" or "ic") { if (!Wait(ref _nConch, 7)) Play("conch", P, .4f, 46, 1, .05f, pri: true, bus: Bus.Mus, un: u); } else if (Med.Contains(EraOf(u)) || CN.Contains(n)) { if (Wait(ref _nHorn, 6)) return; if (CN.Contains(n) && n != "mo") foreach (float t in Gongs) Play("gong", P, .30f, 40, 1, .02f, t, pri: true, bus: Bus.Mus, un: u); else Play("horn", P, .42f, 46, 1, .05f, pri: true, bus: Bus.Mus, un: u); }
        else Play(_u[u].Cls == Cls.Cav ? "trump" : "bugle", P, .42f, 46, 1, .01f, pri: true, bus: Bus.Mus, un: u);
    }
    static readonly float[] Gongs = [0, .55f, 1];
    // 冲锋：骑兵吹号，步兵呐喊；古代先起号角；阿兹特克吹海螺；祖鲁跺脚拍盾；近现代哨子一响全班喊起来
    void Call(int u)
    {
        if (_s.T - _callT[u] < 14 && _callT[u] > -90) return; _callT[u] = _s.T; var U = _u[u]; var P = At(u, 1.5f); string n = U.K.Nat ?? "", y = Yell(n); void V(string k, float g, float r, float t, float var = .1f, float rate = 1) => Play(k, P, g, r, rate, var, t, bus: Bus.Vox, pri: true, un: u);
        if (U.Cls is Cls.Veh or Cls.Air) return; if (U.K.Modern) { Horn(u); V(y, .42f, 26, .7f, .09f, 1.04f); V(y, .42f, 26, 2.2f, .09f, 1.04f); return; }
        if (U.Big == BigK.Elephant) for (int i = 0; i < 3; i++) Play("bara", P + new Vector3(C() * 30, 1, 0), .6f, 36, 1, .14f, i * .7f + R() * .3f, pri: true, un: u); else if (U.Cls == Cls.Cav) for (int i = 0; i < 3; i++) Play("sabre", P + new Vector3(C() * 14, 0, C() * 6), .3f, 18, 1, .14f, i * .14f, un: u);
        if (n is "az" or "ic") { Horn(u); V("whoop", .6f, 30, .3f); V("whoop", .6f, 30, 2.4f); }
        else if (n == "zu") { V("whoop", .62f, 32, 0); V("whoop", .62f, 32, 1.6f); for (int i = 0; i < 6; i++) Play("hue", P + new Vector3(C() * 20, 0, 0), .4f, 26, 1, .05f, i * .42f, bus: Bus.Mus, un: u); }
        else if (Med.Contains(EraOf(u)) || CN.Contains(n)) { Horn(u); string k = WHO.Contains(n) ? "whoop" : "roar"; V(k, .55f, 30, .5f); V(k, .55f, 30, 2.3f); }
        else if (U.Cls == Cls.Cav) { Horn(u); V("roar", .38f, 28, 2.6f); }
        else { if (_s.B.U[u].Form == Form.Skirm) Play("bugle", P, .3f, 40, 1, .01f, bus: Bus.Mus, un: u); bool v = y == "vive"; V(y, .62f, 30, 0, .06f); V(y, v ? .5f : .6f, 30, v ? 2.7f : 1.75f, .06f); }
    }
    void Victory() { if (_over) return; _over = true; int w = _s.B.Winner; string k = Yell(w >= 0 ? Nat(w) : null); if (w >= 0) for (int j = 0; j < 3; j++) Play(k, _eye + new Vector3(C() * 160, 0, C() * 160), .6f, 40, 1, .05f, .6f + j * 2, bus: Bus.Vox, pri: true); }

    // ---- 不管打不打都有的：风、雨、远处的炮、云雀 ----
    void Ambient()
    {
        void A(int i, string k, float g, float rate = 1, float f = 16000) { if (Bank.Get(Bank.Id(k), 0) is { } c) Mix.Push(new Cue { C = c, Key = Key('a', i), Gain = g, Lp = f, Rate = rate, Bus = Bus.Amb }); }
        float h = MathF.Max(0, _eye.Y - _s.Ground.Y(_eye.X, _eye.Z)), w = _s.Wind.Length(); A(1, "wind", (.045f + MathF.Min(.10f, h * .0007f)) * Cl(.6f + w * .18f, .7f, 2), Cl(.9f + w * .02f, .9f, 1.15f)); if (_s.Rain > .02f) A(2, "rain", .22f * MathF.Sqrt(Cl(_s.Rain, 0, 1)) / (1 + h / 120), 1, MathF.Max(1500, 14000 / (1 + h / 90)));
        if (_nFar == 0) { foreach (var f in _s.Setup.Factions) { _s.Db.Era.TryGetValue(f.Era ?? "", out var e); if (e == null) continue; _front |= e.Modern; _gunAge |= !e.Modern && !Med.Contains(e.Key); } _nFar = _now + 3 + R() * 8; _nLark = _now + 5 + R() * 9; }
        if (_front) A(3, "front", .52f); if (_gunAge && _now >= _nFar) { _nFar = _now + 3 + R() * 8; var p = _eye + new Vector3((R() < .5f ? -1 : 1) * (1100 + R() * 900), 0, C() * 900); Play("canF", p, 1.1f, 62, nd: true, f: 6000, wet: .4f, bus: Bus.Amb); }                                // 前线在十几公里外滚着；老年代是邻近战场零星的炮
        if (_now >= _nLark) { _nLark = _now + 5 + R() * 9; if (_now - _last > 9 && _s.Night < .3f && _s.Rain <= .02f && _s.Snow <= .02f) Play("lark", _eye + new Vector3(C() * 90, 20, C() * 90), .05f, 30, 1, .1f, nd: true, bus: Bus.Amb); }
    }
}
