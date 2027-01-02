using System;
using System.Collections.Generic;

namespace Era.Sim;

// 掩体位置从哪儿来：战壕、弹坑、沙袋、石墙树篱路堤、房屋的窗口屋角、废墟、残骸、树干石头、碉堡、院墙。
// 改动（Gone Hole Wreck Fence Sync）只在串行阶段调用；位置只会作废和追加，号码不变
public sealed partial class Cover
{
    // 位置是什么东西给的。Ref 是那样东西的号：房屋、碉堡、残骸、院子、树干（D.Trunk 第几棵）、石头（D.Rocks）、沙袋（D.Bags）、线（D.Lines）、弹坑（L.Craters）、战壕
    public enum Src : byte { Trench, Hole, Bag, Line, House, Pill, Tree, Rock, Wreck, Fort, Fence }
    const int GN = 242; const float GS = 8, GO = -968; readonly int[] _head = new int[GN * GN]; int[] _next = []; Src[] _src = []; float[] _rad = [];  // _rad：树干、石头的半径
    int[] _w0, _w1; bool[] _razed; bool[][] _down; readonly HashSet<long> _holes = []; int _nh, _wrecks, _ver = -1; readonly List<int> _fence = [], _hulk = []; bool[] _pill;
    public Src From(int i) => _src[i];
    // 这座房子的窗口和岗位：[a,b)
    public (int a, int b) Berths(int house) => (_w0[house], _w1[house]);

    int Add(CovK k, Src s, float x, float z, float nx, float nz, int rf, int up = 0, float r = 0)
    {
        if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) > L.D.Radius - 4) return -1; if (N == S.Length) { int n = Math.Max(1024, N * 2); Array.Resize(ref S, n); Array.Resize(ref _next, n); Array.Resize(ref _src, n); Array.Resize(ref _rad, n); }
        S[N] = new CovSlot { X = x, Z = z, Nx = nx, Nz = nz, K = k, Owner = -1, Ref = rf, Up = (sbyte)up, Side = -1, Room = -1 }; _src[N] = s; _rad[N] = r; int c = Bin(x, z); _next[N] = _head[c]; _head[c] = N; return N++;
    }
    static int Bin(float x, float z) => Math.Clamp((int)((z - GO) / GS), 0, GN - 1) * GN + Math.Clamp((int)((x - GO) / GS), 0, GN - 1);
    bool Dry(float x, float z) { int c = L.At(x, z); return c != 4 && c != 3 && c != 7; }
    // 屋外的位置：不在别的房子、墙、碉堡里头，人也走得到
    int Out(CovK k, Src s, float x, float z, float nx, float nz, int rf, bool dry = true) { if (dry ? !Dry(x, z) : L.At(x, z) == 4) return -1; if (Inside(x, z, .1f) || !_live && !Near(x, z)) return -1; return Add(k, s, x, z, nx, nz, rf); }
    bool Inside(float x, float z, float e) { foreach (int i in L.BoxesAt(x, z)) { var b = L.Boxes[i]; if (b.Lo > 0 || !b.Has(x, z, e)) continue; bool ru = b.Hs.Length > 0; foreach (int h in b.Hs) if (h >= 0 && !Fallen(h)) { ru = false; break; } if (!ru) return true; } return false; }
    bool Near(float x, float z) { var n = L.Nav; if (n == null) return true; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (n.Open(NavC.Foot, Math.Clamp(x + i * 4, -L.D.Radius - 40, L.D.Radius + 40), Math.Clamp(z + j * 4, -L.D.Radius - 40, L.D.Radius + 40))) return true; return false; }
    bool Fallen(int h) => L.D.Houses[h].Ruined || L.Houses[h]?.Razed == true;

    partial void Init()
    {
        var D = L.D; L.Cover ??= this; Array.Fill(_head, -1); _w0 = new int[D.Houses.Length]; _w1 = new int[D.Houses.Length]; _razed = new bool[D.Houses.Length]; _down = new bool[D.Houses.Length][]; _pill = new bool[D.Pills.Length];
        // 战壕：踏台每 1.7 米一个位置，前后两面都能用；交通壕每 3.4 米一个，只能躲
        for (int q = 0; q < D.Trenches.Length; q++)
        {
            var l = D.Trenches[q]; if (l.Dug < .5f) continue; var p = l.L; for (int n = 1; n < p.N; n++)
            {
                float ax = p.X[n - 1], az = p.Z[n - 1], dx = p.X[n] - ax, dz = p.Z[n] - az, len = MathF.Max(1e-3f, M0.Hyp(dx, dz)), ux = dx / len, uz = dz / len, nx = -uz, nz = ux; int fa = l.K == "c" ? 0 : nz * l.To > .45f ? 1 : nz * l.To < -.45f ? -1 : 0;
                if (fa != 0) { for (float s = .85f; s < len - .4f; s += 1.7f) for (int e = 1; e >= -1; e -= 2) { float o = (e > 0 ? l.Hw - .30f : l.Hw - .24f) * fa * e, x = ax + ux * s + nx * o, z = az + uz * s + nz * o; if (Dry(x, z) && L.Dt(x, z) < -.6f) Add(CovK.Step, Src.Trench, x, z, nx * fa * e, nz * fa * e, q); } }
                else if (l.K == "c") for (float s = 1.5f; s < len; s += 3.4f) { float x = ax + ux * s, z = az + uz * s; if (Dry(x, z) && L.Dt(x, z) < -1) Add(CovK.Comm, Src.Trench, x, z, 0, l.To == 0 ? 1 : l.To, q); }
            }
        }
        for (; _nh < L.Craters.Count; _nh++) Hole(L.Craters[_nh], _nh);
        for (int q = 0; q < D.Bags.Length; q++) { var g = D.Bags[q]; float c = MathF.Cos(g.A), s = MathF.Sin(g.A); int n = Math.Max(1, (int)(g.L / 1.5f)); for (int i = 0; i < n; i++) for (int e = 1; e >= -1; e -= 2) { float u = (i + .5f) / n * g.L - g.L / 2, o = .72f * e; Out(g.K == "rock" ? CovK.Wall : g.K == "hog" ? CovK.Hog : CovK.Bag, Src.Bag, g.X + c * u + s * o, g.Z - s * u + c * o, -s * e, -c * e, q, false); } }
        // 石墙、树篱、路堤：两边都能趴。木栅栏挡得住人看不见打不着，只能躲
        for (int q = 0; q < D.Lines.Length; q++)
        {
            var l = D.Lines[q]; CovK k; float o; switch (l.K) { case "w": k = CovK.Wall; o = .75f; break; case "h": k = CovK.Hedge; o = 1; break; case "r" or "y" or "t": k = CovK.Bank; o = (l.W > 0 ? l.W : l.K == "y" ? 3.2f : 2.4f) + .5f; break; case "p": k = CovK.Back; o = .75f; break; default: continue; }
            for (float s = 1; s < l.L.Len; s += 2) { var p = l.L.Pt(s); if (l.K == "p" && L.InBox(p.x, p.z, .3f, true) < 0) continue; for (int e = 1; e >= -1; e -= 2) { int i = Out(k, l.K == "p" ? Src.Fence : Src.Line, p.x - p.dz * o * e, p.z + p.dx * o * e, p.dz * e, -p.dx * e, q); if (i >= 0 && l.K == "p") _fence.Add(i); } }
        }
        foreach (var h in D.Houses) House(h); foreach (var f in D.Forts) Yard(f);
        for (int q = 0; q < D.Pills.Length; q++) { var p = D.Pills[q]; float c = MathF.Cos(p.A), s = MathF.Sin(p.A); void P(float x, float z, float nx, float nz) => Add(CovK.Pill, Src.Pill, p.X + c * x + s * z, p.Z - s * x + c * z, c * nx + s * nz, -s * nx + c * nz, q); for (int e = 1; e >= -1; e -= 2) for (int i = -1; i <= 1; i++) P(i * MathF.Min(2.2f, p.W / 2 - .7f), e * (p.D / 2 - .7f), 0, e); P(p.W / 2 - .7f, 0, 1, 0); P(-p.W / 2 + .7f, 0, -1, 0); }
        var t = D.Trunk; for (int i = 0; i < t.Length / 3; i++) if (t[i * 3 + 2] >= .2f && MathF.Max(MathF.Abs(t[i * 3]), MathF.Abs(t[i * 3 + 1])) < L.D.Radius - 40) Add(CovK.Tree, Src.Tree, t[i * 3], t[i * 3 + 1], 0, 0, i, 0, t[i * 3 + 2]);
        for (int i = 0; i < D.Rocks.Length; i++) { var k = D.Rocks[i]; if (k.R > .72f && MathF.Max(MathF.Abs(k.X), MathF.Abs(k.Z)) < L.D.Radius - 40) Add(CovK.Rock, Src.Rock, k.X, k.Z, 0, 0, i, 0, k.R * .85f); }
        Sync(); _live = true;
    }

    // 房子：完好的从窗口打、从屋角探头打；废墟趴在断墙后面
    void House(House h)
    {
        float hw = h.W / 2, hd = h.D / 2; int P(CovK k, float a, float b, float nx, float nz) { h.World(a, b, out float x, out float z); return Out(k, Src.House, x, z, h.C * nx + h.S * nz, -h.S * nx + h.C * nz, h.I, false); }
        _w0[h.I] = _w1[h.I] = N; if (h.K is "wreck" or "rock") return; if (h.K == "pile") { for (int q = -1; q <= 1; q += 2) for (float u = -hw + .8f; u < hw - .4f; u += 1.5f) P(CovK.Rub, u, q * (hd + .45f), 0, -q); return; }
        if (!Fallen(h.I))
        {
            for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) { P(CovK.Corner, a * (hw + .5f), b * (hd - .45f), -.55f * a, .835f * b); P(CovK.Corner, a * (hw - .45f), b * (hd + .5f), .835f * a, -.55f * b); }
            for (int q = -1; q <= 1; q += 2) { for (float u = -hw + 2.2f; u < hw - 2; u += 2) P(CovK.Back, u, q * (hd + .6f), 0, -q); for (float u = -hd + 2.2f; u < hd - 2; u += 2) P(CovK.Back, q * (hw + .6f), u, -q, 0); }
            _w0[h.I] = N; if (h.Top is { } W)
            {   // 城墙顶上：里外两道矮墙后头，两米一个
                for (int e = 1; e >= -1; e -= 2) for (float u = -hw + 1.1f; u < hw - .9f; u += 2)
                    {
                        if (e > 0 && W.Bz > 0 && MathF.Abs(u) < WallTop.BW || e < 0 && W.St.Length > 0 && MathF.Abs(u - W.St[0].U1) < 1.5f || !W.Free(u, e > 0 ? W.Zo - .38f : W.Zi + .38f)) continue; h.World(u, e > 0 ? W.Zo - .38f : W.Zi + .38f, out float x, out float z); int i = Add(CovK.Win, Src.House, x, z, h.S * e, h.C * e, h.I); if (i < 0) continue; S[i].Side = (sbyte)(e > 0 ? 0 : 2); S[i].Room = 0; S[i].Yy = W.Y(u) - h.H;
                    }
                if (W.Bz > 0) for (float u = -1.1f; u < 1.5f; u += 2.2f) { h.World(u, hd + W.Bz - .88f, out float x, out float z); int i = Add(CovK.Win, Src.House, x, z, h.S, h.C, h.I); if (i >= 0) { S[i].Side = 0; S[i].Room = 0; S[i].Yy = W.Y(u) - h.H; } }
            }
            else if (h.Rooms is { } R)
            {   // 每个窗口一个位置；门后、楼梯口有人看着；各间再留几个预备的
                foreach (var w in R.Wins) { h.World(w.X, w.Z, out float x, out float z); int i = Add(CovK.Win, Src.House, x, z, h.C * w.Nx + h.S * w.Nz, -h.S * w.Nx + h.C * w.Nz, h.I, w.F); if (i >= 0) { S[i].Side = (sbyte)w.S; S[i].Room = (short)w.R; S[i].Yy = MathF.Max(0, w.Y - R.Fl[w.F] - 1.12f); } } // 窗台高就垫个箱子
                foreach (var o in R.Posts) { h.World(o.X, o.Z, out float x, out float z); int i = Add(CovK.Post, Src.House, x, z, h.C * o.Nx + h.S * o.Nz, -h.S * o.Nx + h.C * o.Nz, h.I, o.F); if (i >= 0) { S[i].Side = (sbyte)(o.E == -2 ? -2 : -1); S[i].Room = (short)o.R; } }
            }
            _w1[h.I] = N; return;
        }
        if (h.Cored) { for (int q = -1; q <= 1; q += 2) for (float u = -hw + .8f; u < hw - .4f; u += 1.5f) P(CovK.Rub, u, q * (hd + .45f), 0, -q); return; }   // 厚墙塌成一道土堆
        bool gone = !h.Ruined; var kd = gone ? CovK.Rub : CovK.Ruin; float off = gone ? .2f : .85f; // 正对着断墙的豁口
        for (int s = 0; s < 2; s++) { float len = s == 0 ? h.W : h.D; int n = Math.Max(2, (int)MathF.Round((len - .6f) / 2)); for (int i = 0; i < n; i++) { float u = ((i + .5f) / n - .5f) * (len - .6f); for (int q = -1; q <= 1; q += 2) if (s == 0) P(kd, u, q * (hd - off), 0, q); else if (MathF.Abs(u) < hd - 1.5f) P(kd, q * (hw - off), u, q, 0); } }
    }
    // 院墙里外两面。门在南北两边当中，留出来。Side 是哪一边，Room 是第几块墙板
    void Yard(Fort f)
    {
        float o = f.T / 2 + .55f; for (int s = 0; s < 4; s++)
        {
            bool xs = (s & 1) == 0; float a0 = xs ? f.X0 : f.Z0, a1 = xs ? f.X1 : f.Z1, len = a1 - a0, w = s switch { 0 => f.Z1, 1 => f.X1, 2 => f.Z0, _ => f.X0 }; int e = s < 2 ? 1 : -1, n = Math.Max(1, (int)MathF.Floor(len / 3 + .5f));
            for (float u = 1.3f; u < len - 1; u += 2) { if (xs && MathF.Abs(a0 + u - f.X) < 2.6f) continue; for (int q = 1; q >= -1; q -= 2) { float v = w - e * q * (q > 0 ? MathF.Max(1, o) : o); int i = Out(CovK.Wall, Src.Fort, xs ? a0 + u : v, xs ? v : a0 + u, xs ? 0 : e * q, xs ? e * q : 0, f.I, false); if (i >= 0) { S[i].Side = (sbyte)s; S[i].Room = (short)Math.Min(n - 1, (int)(u / len * n)); } } } // q>0 院里朝外
        }
    }

    // ---- 打仗时的改动 ----
    void Kill(int i) { if (S[i].Dead) return; S[i].Dead = true; int m = S[i].Owner; S[i].Owner = -1; if (m >= 0 && m < _of.Length && _of[m] == i) _of[m] = -1; }
    void KillAll(Src s, int rf) { for (int i = 0; i < N; i++) if (_src[i] == s && S[i].Ref == rf) Kill(i); }
    // 房子塌了：窗口、屋角作废，换成瓦砾堆
    public void Gone(int house) { if (_razed[house]) return; _razed[house] = true; KillAll(Src.House, house); House(L.D.Houses[house]); }
    // 新弹坑：小坑不够趴；坑里位置朝外。登记进 L.Craters 之前、之后调用都行
    public void Hole(in Crater c) { int id = L.Craters.Count; for (int i = id - 1; i >= _nh; i--) if (L.Craters[i].X == c.X && L.Craters[i].Z == c.Z) { id = i; break; } Hole(c, id); }
    void Hole(in Crater c, int id)
    {
        if (c.R < 1.25f || !_holes.Add((long)(c.X * 8) * 100003 + (long)(c.Z * 8))) return; int n = c.R > 3 ? 7 : c.R > 2 ? 5 : 3; float a0 = (c.X * 3.1f + c.Z * 7.7f) % 6.28f; for (int i = 0; i < n; i++) { float a = a0 + (float)i / n * 6.2831853f, s = MathF.Sin(a), q = MathF.Cos(a), x = c.X + s * c.R * .66f, z = c.Z + q * c.R * .66f; if (L.At(x, z) != 4 && !Inside(x, z, .05f)) Add(CovK.Hole, Src.Hole, x, z, s, q, id); }
    }
    // 毁掉的车：四面都能躲。len、wid 全长全宽，h 高（米）；矮的只能趴在后头。返回残骸号
    public int Wreck(float x, float z, float dir, float len, float wid, float h)
    {
        float c = MathF.Cos(dir), s = MathF.Sin(dir), hw = wid / 2 + .55f, hd = len / 2 + .55f; int id = _wrecks++; var k = h < 1.1f ? CovK.Rub : CovK.Wreck; void P(float a, float b, float nx, float nz) => Out(k, Src.Wreck, x + c * a + s * b, z - s * a + c * b, c * nx + s * nz, -s * nx + c * nz, id, false);
        for (int q = -1; q <= 1; q += 2) { for (float u = -hd + 1; u < hd - .6f; u += 1.5f) P(q * hw, u, -q, 0); for (float u = -hw + 1.1f; u < hw - .8f; u += 1.3f) P(u, q * hd, 0, -q); }
        _hulk.Add(L.Nav?.Wreck(x, z, dir, len, wid) ?? -1); return id;
    }
    public void Unwreck(int id) { KillAll(Src.Wreck, id); if (_hulk[id] >= 0) { L.Nav.Unwreck(_hulk[id]); _hulk[id] = -1; } }   // 残骸拖走、炸散了：路也通了

    // 对照 LandState 现在的样子补上漏掉的改动：塌了的房子、倒了的墙板、城墙缺口、碉堡、院墙、弹坑、倒下的树、木栅栏。可以随便多调几次；视野每半秒调一次
    public void Sync()
    {
        for (; _nh < L.Craters.Count; _nh++) Hole(L.Craters[_nh], _nh); var H = L.Houses;
        for (int i = 0; i < H.Length; i++)
        {
            var u = H[i]; if (u == null || _razed[i]) continue; if (u.Razed) { Gone(i); continue; } var h = L.D.Houses[i]; if (h.Ruined) continue;
            if (u.A != null) { var d = _down[i] ??= new bool[u.A.Length]; for (int c = 0; c < d.Length; c++) if (!d[c] && MathF.Max(u.A[c], u.B[c]) * h.H <= 1.5f) { d[c] = true; float a = ((c + .5f) / d.Length - .5f) * h.W, w = h.W / d.Length * .55f; Slide(i, a, w); for (int q = -1; q <= 1; q += 2) { h.World(a, q * (h.D / 2 + .45f), out float x, out float z); Out(CovK.Rub, Src.House, x, z, -q * h.S, -q * h.C, i, false); } } continue; } // 缺口两边的瓦砾坡
            int tot = 0; foreach (var k in u.K) tot += k.Length; var e = _down[i] ??= new bool[tot]; for (int s = 0, o = 0; s < 4; o += u.K[s].Length, s++) for (int p = 0; p < u.K[s].Length; p++) if (!e[o + p] && u.K[s][p] <= 0) { e[o + p] = true; Panel(h, s, p, u.K[s].Length); }
        }
        for (int i = 0; i < L.PillHp.Length; i++) if (L.PillHp[i] <= 0 && !_pill[i]) { _pill[i] = true; KillAll(Src.Pill, i); } foreach (var f in L.Forts) if (f != null) for (int i = 0; i < N; i++) if (_src[i] == Src.Fort && !S[i].Dead && S[i].Ref == f.F.I && f.K[S[i].Side][Math.Min((int)S[i].Room, f.K[S[i].Side].Length - 1)] <= 0) Kill(i);
        for (; _fell < L.Felled.Count; _fell++) KillAll(Src.Tree, L.Felled[_fell].trunk); if (_ver == L.Version) return; _ver = L.Version; foreach (int i in _fence) if (!S[i].Dead && L.InBox(S[i].X + S[i].Nx * .75f, S[i].Z + S[i].Nz * .75f, .4f, true) < 0) Kill(i);
    }
    int _fell; bool _live;                                                                  // _live：开打以后路网可能还没重算，不拿它挑
    // 城墙这一段塌了：贴墙躲的位置没了
    void Slide(int house, float a, float w) { var h = L.D.Houses[house]; if (h.Top != null) for (int i = _w0[house]; i < _w1[house]; i++) Kill(i); for (int i = 0; i < N; i++) if (_src[i] == Src.House && S[i].Ref == house && !S[i].Dead && S[i].K is CovK.Back or CovK.Corner) { h.Local(S[i].X, S[i].Z, out float x, out _); if (MathF.Abs(x - a) < w) Kill(i); } }
    // 墙板倒了：那扇窗连墙一起没了，屋外贴着这块墙躲的也没了
    void Panel(House h, int s, int p, int n)
    {
        float len = HouseHurt.Len(h, s), u = ((p + .5f) / n - .5f) * len, w = len / n * .55f; for (int i = 0; i < N; i++)
        {
            if (_src[i] != Src.House || S[i].Ref != h.I || S[i].Dead) continue; h.Local(S[i].X, S[i].Z, out float x, out float z); float v = (s & 1) == 0 ? x : z; if (MathF.Abs(v - u) >= w) continue; if (S[i].K == CovK.Win) { if (S[i].Side == s && S[i].Up == 0) Kill(i); continue; }
            if (S[i].K == CovK.Back && (s switch { 0 => z > h.D / 2, 1 => x > h.W / 2, 2 => z < -h.D / 2, _ => x < -h.W / 2 })) Kill(i);
        }
    }
}
