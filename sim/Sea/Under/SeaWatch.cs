using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 探测：一套模型管所有年代。每条船自己看、自己听，记在自己那一行；隔一段时间把整份敌情报给联络得上的队友。
// 表都是“行 × 船数”的方阵：前 n 行是船，后面几行是各母舰的飞机（飞机看见的先报给母舰，母舰再报给队友）。
//   _own  这一行自己看见、听见的        Look（自己那一行）、Looked（飞机那几行）里写
//   _pend 已经发出、还在路上的敌情报告    只在 Looked 里写
//   _rep  对方已经收得到的那一份         只在 Looked 里写
//   _got  这条船从队友那里听来的         Look 里从 _rep 抄进自己那一行
// 看见和听见的式子在 SeaWatchEye.cs、SeaWatchEar.cs
public sealed partial class SeaWatch : SeaSense
{
    [StructLayout(LayoutKind.Auto)] public struct Fix { public float X, Z, Vx, Vz, Dir, V, Err, Depth, DErr; public int At, Since, EyeAt, First; public By By; public byte Known; public bool Sub; }   // 一条接触：量到的那一刻的位置、速度、误差；Since 这一回连着抓住它是从哪一步起
    const int Never = -99999, None = int.MinValue;

    int _n, _rows, _ca; Fix[] _own, _pend, _rep, _got; int[] _key, _best, _from, _scan, _sentAt, _net, _carrier, _was; byte[] _los; bool[] _lost, _sent;
    // 每步开头从船上抄一份挤在一起，两两比较时不用满内存跑
    float[] _x, _z, _fx, _fz, _top, _side, _front, _rq, _bright; int[] _tm; bool[] _here;
    Action<int> _airDo, _planeDo, _mslDo;

    public override void Start()
    {
        int n = _n = B.Ships.Length; var ca = new List<int>(); foreach (var s in B.Ships) if (s.T.Air.Length > 0) ca.Add(s.Id); _carrier = [.. ca]; _ca = ca.Count; int r = _rows = n + _ca, q = r * n;
        _own = new Fix[q]; _pend = new Fix[q]; _rep = new Fix[q]; _got = new Fix[n * n]; _key = new int[q]; _best = new int[n * n]; _from = new int[n * n]; _scan = new int[r]; _sentAt = new int[r]; _sent = new bool[r]; _net = new int[r]; _was = new int[n]; _los = new byte[n * n]; _lost = new bool[B.Teams * n];
        var no = new Fix { At = Never, Since = Never, EyeAt = Never, First = Never }; Array.Fill(_own, no); Array.Fill(_pend, no); Array.Fill(_rep, no); Array.Fill(_got, no); Array.Fill(_key, None); Array.Fill(_best, None); Array.Fill(_from, -1); Array.Fill(_scan, -1); Array.Fill(_sentAt, Never);
        _x = new float[n]; _z = new float[n]; _fx = new float[n]; _fz = new float[n]; _top = new float[n]; _side = new float[n]; _front = new float[n]; _rq = new float[n]; _bright = new float[n]; _tm = new int[n]; _here = new bool[n];
        EyeStart(); EarStart(); for (int i = 0; i < n; i++) { _was[i] = B.Ships[i].Own; Looks(B.Ships[i]); } _airDo = AirRow; _planeDo = PlaneSeen; _mslDo = MslSeen;
        // 开打时双方早就在互相张望：看得见的已经看见了，也已经报给了队友
        Begin(); Nets(); B.Par(n, i => Scan(B.Ships[i], true)); for (int i = 0; i < n; i++) { Join(i, i); Post(i, true); } for (int i = 0; i < n; i++) Hear(i);
    }

    public override void Begin()
    {
        for (int i = 0; i < _n; i++) { var s = B.Ships[i]; _x[i] = s.Q.X; _z[i] = s.Q.Z; _fx[i] = MathF.Sin(s.Q.Dir); _fz[i] = MathF.Cos(s.Q.Dir); _tm[i] = B.TeamOf(s); _here[i] = s.Here; }
    }

    // ---- 大家问的，只查表 ----
    public override bool Sees(SeaShip s, int ship) { int at = _own[s.Id * _n + ship].At; return at >= 0 && at == _scan[s.Id] && B.TeamOf(s) != B.TeamOf(B.Ships[ship]); }
    static int Key(in Fix k) => k.At == Never ? None : k.At - (int)MathF.Min(k.Err * .2f, 3000);       // 比两份消息哪份好：越新越好，误差每大五米抵得上晚一步
    public override bool Knows(SeaShip s, int ship, out Contact c)
    {
        int i = s.Id * _n + ship; ref var a = ref _own[i]; ref var b = ref _got[i]; bool own = Key(a) >= Key(b); ref var k = ref own ? ref a : ref b; var o = B.Ships[ship];
        if (k.At == Never || !o.Here || B.TeamOf(o) == B.TeamOf(s)) { c = new Contact { At = Never, First = Never, EyeAt = Never }; return false; }
        float dt = MathF.Min((B.Tick - k.At) * SeaC.DT, 600); c = new Contact { X = k.X + k.Vx * dt, Z = k.Z + k.Vz * dt, Dir = k.Dir, V = k.V, Err = k.Err + Grow(k.V, dt), Depth = k.Depth, DepthErr = k.DErr + dt * .1f, At = k.At, First = k.First, EyeAt = k.EyeAt, By = own ? k.By : k.By | By.Mate, Known = k.Known, Sub = k.Sub }; return true;
    }
    // 看不见以后位置越来越没把握：头一秒几乎不变，以后按它可能拐弯、变速算
    static float Grow(float v, float dt) => dt <= 1.5f ? 0 : (dt - 1.5f) * (1 + .3f * v);
    public override bool Lit(int team, int plane) => (uint)plane < B.Planes.N && (B.Planes.A[plane].Seen >> team & 1) != 0;

    // ---- 观察：每船每秒一遍 ----
    public void Probe(SeaShip s) { Scan(s, false); Hear(s.Id); }                                   // 自检计时用：再扫一遍，不发事件
    public override void Look(SeaShip s, SeaOut o) { if (!B.Due(s.Id, SeaC.LookEvery)) return; Scan(s, false); Hear(s.Id); Warn(s); if (_pinged[s.Id] >= -1) { ref var e = ref o.Say(EvT.Ping, s.World(new Vector3(0, -s.T.Dr, s.T.L * .2f)), s.Id, _pinged[s.Id], -1, 1); e.Fac = s.Own; } }

    // 从队友收得到的报告里给每个目标挑最好的一份抄下来。行很多、目标很多，一次比八个
    void Hear(int me)
    {
        if (!B.Ships[me].Fights) return; int n = _n, row = me * n, net = _net[me]; var best = _best.AsSpan(row, n); var from = _from.AsSpan(row, n); int w = Vector<int>.Count; best.Fill(None); if (net < 0) return;
        for (int r = 0; r < _rows; r++)
        {
            if (_net[r] != net || r == me) continue; var key = _key.AsSpan(r * n, n); int j = 0; var id = new Vector<int>(r);
            for (; j <= n - w; j += w) { var k = new Vector<int>(key[j..]); var b = new Vector<int>(best[j..]); var up = Vector.GreaterThan(k, b); if (!Vector.EqualsAny(up, Vector<int>.AllBitsSet)) continue; Vector.ConditionalSelect(up, k, b).CopyTo(best[j..]); Vector.ConditionalSelect(up, id, new Vector<int>(from[j..])).CopyTo(from[j..]); }
            for (; j < n; j++) if (key[j] > best[j]) { best[j] = key[j]; from[j] = r; }
        }
        for (int j = 0; j < n; j++) if (best[j] != None) { ref var g = ref _got[row + j]; ref var k = ref _rep[from[j] * n + j]; if (g.At == k.At && g.Err == k.Err || Key(g) > best[j]) continue; int first = g.First; g = k; if (first >= 0 && first < g.First) g.First = first; }
    }

    // ---- 逐个段：合进全队的汇总，收发报告 ----
    public override void Looked()
    {
        for (int i = 0; i < _n; i++) if (_was[i] != B.Ships[i].Own) Turned(i);
        if (B.Tick % 10 == 0) Nets(); if (_ca > 0 && B.Planes.N > 0) B.Par(_ca, _airDo);
        for (int i = 0; i < _n; i++) if (B.Due(i, SeaC.LookEvery)) { Join(i, i); Post(i, false); Fade(i); }
        for (int c = 0; c < _ca; c++) { int r = _n + c, h = _carrier[c]; if (B.Planes.N > 0) Join(r, h); if (B.Due(r, SeaC.LookEvery)) Post(r, false); }
        Items();
    }

    // 这一行这一步量到的，合进本队的汇总
    void Join(int r, int by)
    {
        var s = B.Ships[by]; if (r < _n && !s.Fights) return; int t = B.TeamOf(s); for (int j = 0; j < _n; j++) if (_own[r * _n + j].At == B.Tick) Join(r, by, t, j);
    }
    void Join(int r, int by, int t, int j)
    {
        int n = _n, now = B.Tick; {
            ref var k = ref _own[r * n + j]; ref var c = ref B.Of(t, j); int age = now - c.At; bool better = age > 11 || k.Err <= c.Err * 1.05f;
            if (better) { c.X = k.X; c.Z = k.Z; c.Dir = k.Dir; c.V = k.V; c.Err = k.Err; c.Depth = k.Depth; c.DepthErr = k.DErr; c.Sub = k.Sub; }
            c.By = age <= 20 ? c.By | k.By : k.By; c.Known = age <= 20 ? Math.Max(c.Known, k.Known) : k.Known; c.At = now; if (k.EyeAt == now) c.EyeAt = now; bool first = c.First < 0; if (first) c.First = now;
            if (first || _lost[t * n + j]) { _lost[t * n + j] = false; B.Say(EvT.Contact, new Vector3(k.X, 0, k.Z), j, by, t, fac: B.Ships[by].Own); }
        }
    }
    // 没人看着的接触，照最后看到的航向航速往前推，越推越没把握；三十秒没消息算丢了
    void Fade(int j)
    {
        for (int t = 0; t < B.Teams; t++)
        {
            ref var c = ref B.Of(t, j); int age = B.Tick - c.At; if (c.At < 0 || age <= 12) continue; if (age < 6000) { var (sn, cs) = MathF.SinCos(c.Dir); c.X += sn * c.V; c.Z += cs * c.V; c.Err += Grow(c.V, 2.5f); c.DepthErr += .1f; }
            if (age > 300 && !_lost[t * _n + j]) { _lost[t * _n + j] = true; if (_here[j] && _tm[j] != t) B.Say(EvT.Lost, new Vector3(c.X, 0, c.Z), j, -1, t); }
        }
    }

    // 一份敌情报告：把这会儿看得见的全写上，过了报信的时间队友才收得到，中间不再改。收到以后马上发下一份
    void Post(int r, bool open)
    {
        int n = _n, a = r * n, now = B.Tick; var s = B.Ships[r < n ? r : _carrier[r - n]]; if (r < n && !s.Fights) return; int wait = Math.Max(1, (int)(s.K.CommT * SeaC.HZ));
        if (_sent[r] && now - _sentAt[r] >= wait) { _sent[r] = false; for (int j = 0; j < n; j++) { ref var k = ref _pend[a + j]; if (k.At == Never) continue; _rep[a + j] = k; _key[a + j] = Key(k); k.At = Never; } }
        if (!_sent[r]) { int c = 0; for (int j = 0; j < n; j++) { ref var k = ref _own[a + j]; if (k.At == Never || now - k.At > 30) continue; _pend[a + j] = k; c++; if (open) { _rep[a + j] = k; _key[a + j] = Key(k); _pend[a + j].At = Never; } } if (c > 0 && !open) { _sent[r] = true; _sentAt[r] = now; } }
    }

    // 谁和谁联络得上：无线电按 CommR；没有无线电（或者停电了）只能看旗号，雾天、夜里看不远。中间有船转发就能接力，所以连成一片的算一张网
    float Reach(SeaShip s) => s.K.Radio && s.W.Power > .05f ? s.K.CommR : MathF.Min(s.K.Radio ? 9000 : s.K.CommR, MathF.Max(1500, B.Env.Vis * .5f)) * (1 - .5f * B.Env.Night);
    void Nets()
    {
        int n = _n; for (int i = 0; i < n; i++) { var s = B.Ships[i]; _net[i] = s.Fights && s.Sub.Depth <= Peri + 4 ? i : -1; }
        for (int i = 0; i < n; i++) if (_net[i] >= 0) { float ri = Reach(B.Ships[i]); for (int k = i + 1; k < n; k++) { if (_net[k] < 0 || _tm[k] != _tm[i] || Root(k) == Root(i)) continue; float r = MathF.Min(ri, Reach(B.Ships[k])), dx = _x[k] - _x[i], dz = _z[k] - _z[i]; if (dx * dx + dz * dz < r * r) { int a = Root(i), b = Root(k); if (a < b) _net[b] = a; else _net[a] = b; } } }
        for (int i = 0; i < n; i++) if (_net[i] >= 0) _net[i] = Root(i); for (int c = 0; c < _ca; c++) { int h = _carrier[c]; if (_net[h] < 0) foreach (int i in B.Fac[B.Ships[h].Own].Ships) if (_net[i] >= 0) { h = i; break; } _net[n + c] = _net[h]; }   // 母舰没了，它的飞机报给队里别的船
    }
    int Root(int i) { while (_net[i] != i) i = _net[i]; return i; }

    // 船被夺走（或夺回）：原来那一队清楚自己的船在哪；新主人的队里再没有“关于它的接触”
    void Turned(int j)
    {
        var s = B.Ships[j]; int old = B.Fac[_was[j]].Team, now = B.TeamOf(s), n = _n; _was[j] = s.Own; if (old == now) return; _tm[j] = now;
        for (int r = 0; r < _rows; r++) { int t = r < n ? _tm[r] : B.TeamOf(B.Ships[_carrier[r - n]]); if (t != now) continue; Wipe(ref _own[r * n + j]); Wipe(ref _pend[r * n + j]); Wipe(ref _rep[r * n + j]); _key[r * n + j] = None; if (r < n) Wipe(ref _got[r * n + j]); }
        for (int k = 0; k < n; k++) { int i = j * n + k; Wipe(ref _own[i]); Wipe(ref _pend[i]); Wipe(ref _rep[i]); Wipe(ref _got[i]); _key[i] = None; } _sent[j] = false;
        B.Of(now, j) = new Contact { At = Never, First = Never, EyeAt = Never }; _lost[now * n + j] = false; ref var c = ref B.Of(old, j); int first = c.First < 0 ? B.Tick : c.First; c = new Contact { X = s.P.X, Z = s.P.Z, Dir = s.P.Dir, V = s.Way.V, Err = 5, At = B.Tick, First = first, EyeAt = B.Tick, By = By.Eye, Known = 3 }; _lost[old * n + j] = false;
    }
    static void Wipe(ref Fix k) => k = new Fix { At = Never, Since = Never, EyeAt = Never, First = Never };
}
