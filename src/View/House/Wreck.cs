using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 一块正在飞的碎块。连成一片倒下的共用一个 Gang：先绕墙脚整片转，碰地或转过头才散开
    sealed class Body { public Wreck W; public Piece P; public Vector3 X, V, Om; public Quaternion Q; public float Dl, T, Sl, Loose; public Gang G; public bool Hit; public byte Tip; public float Bump; public Vector3 At; }
    sealed class Gang { public Vector3 Pv, Ax; public float Th, W, L; public int N; }

    // 一座打坏了的房子、院子或一段木栅
    sealed class Wreck
    {
        public House H; public Fort F; public Town.Rec[] Recs; public Job J; public Shards S; public List<Piece> P; public Vector3 C; public float R, By; public readonly HousePart Hp; readonly Wrecks _m;
        Rid _mesh, _in, _tx, _txr, _mat, _liner, _lin, _mound, _min, _core, _cin; float[] _d; int _rows; public bool Up, Dirty; float _dt, _mt; bool _md, _lined; public Vector3 Push; public bool Late; Aabb _box; float[] _dist = []; static readonly Holder _hold = new();
        readonly float[][] _k = new float[4][]; float _roof = 1, _burnT; public bool Down, Bare; public float Fire, Core = 1; float[] _a, _b; public int Fly;  // 画面已经演到哪一步，和 Ground 里的比
        float[] _hp; int _hr, _hn; const float HC = .6f; Vector3 _mc; float _mv = 1e-6f, _soot; readonly List<(Vector3 c, Vector3 n, float r, float t, float ph)> _holes = []; readonly Vector4[] _hu = new Vector4[MaxHole], _hv = new Vector4[MaxHole]; const int MaxHole = 24;
        struct Deck { public float Y; public int X0, Z0, Nx, Nz; public int[] Id; public float[] Load; } Deck[] _deck = [];

        public Wreck(HousePart hp, Wrecks m) { Hp = hp; _m = m; }
        Vector3 Wor(float x, float y, float z) => J.Wor(x, y, z);
        static float Hs(int i, float s) => H2(i, 3, s);

        // ---- 上屏 ----
        public void Show(Rid sc)
        {
            P = S.P; C = V3(J.X, J.Y, J.Z); int n = P.Count; _rows = (n + 63) / 64; _d = new float[_rows * 64 * 3 * 4]; for (int i = 1; i < n; i++) { var p = P[i]; int k = At(i); _d[k] = _d[k + 4] = p.C.X; _d[k + 1] = _d[k + 5] = p.C.Y; _d[k + 2] = _d[k + 6] = p.C.Z; _d[k + 7] = p.St == 3 ? 0 : 1; _d[k + 11] = 1; if (p.St < 3) R = MathF.Max(R, MathF.Max(MathF.Abs(p.C.X - J.X), MathF.Abs(p.C.Z - J.Z))); }
            _tx = RenderingServer.Texture2DCreate(Image.CreateFromData(192, _rows, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(_d.AsSpan()).ToArray())); _txr = RenderingServer.TextureGetRdTexture(_tx); _mat = Hp._skin.Mat("PIECE"); RenderingServer.MaterialSetParam(_mat, "pt", _tx); RenderingServer.MaterialSetParam(_mat, "litw", 0f);
            _mesh = S.Mesh; _box = S.Box; _in = Put(_mesh, _mat, sc, _box.Grow(9)); foreach (var r in Recs) Hp._town.Set(r, true, 0, false);
            _hr = (int)MathF.Ceiling((R + 6) / HC); _hn = _hr * 2 + 1; _hp = new float[_hn * _hn]; Panels(); if (H?.Cored == true) { _a = new float[Ground.A.Length]; _b = new float[_a.Length]; Array.Fill(_a, 1); Array.Fill(_b, 1); _bk = Blocks(H); if (H.K == "gate") _gh = LandState.GapH(H); Lean(); _dist = Need(); _hold.Run(P, _dist); for (int i = 1; i < n; i++) P[i].C0 = MathF.Min(_dist[i], 1e6f); Fill(); }
            Decks();
        }
        HouseHurt Ground => Hp._s.Ground.Hurt(H.I);
        Rid Put(Rid mesh, Rid mat, Rid sc, Aabb box) { var i = RenderingServer.InstanceCreate2(mesh, sc); RenderingServer.InstanceGeometrySetMaterialOverride(i, mat); if (box.Size.X > 0) RenderingServer.InstanceSetCustomAabb(i, box); return i; }
        static int At(int i) => ((i >> 6) * 192 + (i & 63) * 3) * 4;
        public void Set(Piece p, Vector3 x, Quaternion q, float st = 2) { int k = At(p.Id); _d[k + 3] = p.Char; _d[k + 4] = x.X; _d[k + 5] = x.Y; _d[k + 6] = x.Z; _d[k + 7] = st; _d[k + 8] = q.X; _d[k + 9] = q.Y; _d[k + 10] = q.Z; _d[k + 11] = q.W; Up = true; }
        void Hide(Piece p) { p.St = 3; _d[At(p.Id) + 7] = 0; Up = true; }
        float[] Need() { if (_dist.Length < P.Count) _dist = new float[P.Count]; return _dist; }

        // 每块属于哪面墙的哪块板；楼板登记成格子，掉下来的东西先落在楼板上
        void Panels()
        {
            var K = H != null ? Ground.K : F != null ? Hp._s.Ground.HurtF(F.I).K : null; if (K == null) return; float hw = (H?.W ?? F.X1 - F.X0) / 2, hd = (H?.D ?? F.Z1 - F.Z0) / 2; for (int s = 0; s < 4; s++) { _k[s] = new float[K[s].Length]; Array.Fill(_k[s], 1); }
            for (int i = 1; i < P.Count; i++)
            {
                var p = P[i]; if (p.St == 3) continue; var l = J.Loc(p.C); int s = p.Side; if (F != null) { s = -1; float b = 1.7f + F.T; if (l.Y < J.Y + 3.4f && !p.Roof) { if (hd - MathF.Abs(l.Z) < b) s = l.Z > 0 ? 0 : 2; else if (hw - MathF.Abs(l.X) < b) s = l.X > 0 ? 1 : 3; } }
                else if (!p.In && !p.Roof && (s < 0 || Off_(s) > .9f)) { float ez = hd - MathF.Abs(l.Z), ex = hw - MathF.Abs(l.X); s = MathF.Min(ex, ez) < .6f ? ez < ex ? l.Z > 0 ? 0 : 2 : l.X > 0 ? 1 : 3 : -1; } /* 空壳房子的墙里面那层皮朝里、窗洞的侧壁朝旁边：按位置归到挨着的那面墙 */ float Off_(int k) => MathF.Abs((k & 1) == 0 ? hd - (k == 0 ? l.Z : -l.Z) : hw - (k == 1 ? l.X : -l.X)); if (p.In || p.Roof || H != null && s >= 0 && Off_(s) > .9f) s = -1; p.Side = (sbyte)s; if (s < 0) continue;
                float L = (s & 1) == 0 ? hw * 2 : hd * 2, u = (s & 1) == 0 ? l.X : l.Z; p.Panel = (short)Math.Clamp((int)((u / L + .5f) * K[s].Length), 0, K[s].Length - 1);
            }
        }
        void Decks()
        {
            if (H?.Rooms == null || J.Inner == null) return; int nf = 0; for (int i = 1; i < P.Count; i++) nf = Math.Max(nf, P[i].Floor + 1); if (nf == 0) return; _deck = new Deck[nf]; int nx = (int)MathF.Ceiling(H.W) + 1, nz = (int)MathF.Ceiling(H.D) + 1; for (int f = 0; f < nf; f++) _deck[f] = new Deck { Y = -1e9f, X0 = -nx / 2, Z0 = -nz / 2, Nx = nx + 1, Nz = nz + 1, Id = new int[(nx + 1) * (nz + 1)], Load = new float[P.Count] };
            for (int i = 1; i < P.Count; i++) { var p = P[i]; if (p.Floor < 0) continue; ref var d = ref _deck[p.Floor]; d.Y = MathF.Max(d.Y, p.B.Y); for (int z = (int)MathF.Floor(p.A.Z + .5f); z <= p.B.Z + .5f; z++) for (int x = (int)MathF.Floor(p.A.X + .5f); x <= p.B.X + .5f; x++) { int a = x - d.X0, b = z - d.Z0; if (a >= 0 && b >= 0 && a < d.Nx && b < d.Nz) d.Id[b * d.Nx + a] = i; } }
        }
        // 这一点脚下是什么：最近的还在的楼板，没有就是地面。on 是楼板块号
        public float Floor(Vector3 x, out int on)
        {
            on = 0; if (_deck.Length > 0) { var l = J.Loc(x); int a = (int)MathF.Floor(l.X + .5f), b = (int)MathF.Floor(l.Z + .5f); for (int f = _deck.Length - 1; f >= 0; f--) { ref var d = ref _deck[f]; if (d.Y > x.Y + .12f) continue; int i = a - d.X0, j = b - d.Z0; if (i < 0 || j < 0 || i >= d.Nx || j >= d.Nz) break; int k = d.Id[j * d.Nx + i]; if (k > 0 && P[k].St == 0) { on = k; return d.Y; } } }
            return Hp._s.Ground.Y(x.X, x.Z);
        }
        public float Heap(float x, float z) { int i = (int)MathF.Floor((x - J.X) / HC + .5f) + _hr, j = (int)MathF.Floor((z - J.Z) / HC + .5f) + _hr; return i < 0 || j < 0 || i >= _hn || j >= _hn ? 0 : _hp[j * _hn + i]; }

        // ---- 对照 Ground：坏得更厉害了就接着演。inst 直接摆成结果（开局就坏的） ----
        public void Sync(bool inst, Vector3 push)
        {
            var g = Hp._s.Ground; if (Down) return;
            if (H != null)
            {
                var u = Ground; if (_a != null) Sink(u.A, u.B, inst);
                if (H.Cored) { } // 厚墙的皮跟着芯子走，不按板倒
                else for (int s = 0; s < 4; s++) for (int i = 0; i < _k[s].Length; i++) { float k = u.K[s][i], o = _k[s][i]; if (k >= o - .001f) continue; _k[s][i] = k; if (k <= 0) Panel(s, i, inst, push); else Crack(s, i, o, k, inst); }
                if (u.Roof < _roof - .004f && !u.RoofGone) { Tear(_roof, u.Roof, inst); _roof = u.Roof; } if (u.RoofGone && !Bare) { Bare = true; RenderingServer.MaterialSetParam(_mat, "dim", .85f); Roof(inst); Hp.Stop(H.X, H.Z, R + 1, true); } if (u.Razed) { Raze(inst, push); return; }
                Fire = MathF.Max(Fire, u.Fire); if (inst && Fire > 0) Burn(99, true);
            }
            else if (F != null)
            {
                var u = g.HurtF(F.I); for (int s = 0; s < 4; s++) for (int i = 0; i < _k[s].Length; i++) { float k = u.K[s][i], o = _k[s][i]; if (k >= o - .001f) continue; _k[s][i] = k; if (k <= 0) Panel(s, i, inst, push); else Crack(s, i, o, k, inst); }
                float c = MathF.Min(u.Core, 1 - u.Ruin * .8f); if (c < Core - .02f) { float a = Core; Core = c; for (int i = 1; i < P.Count; i++) { var p = P[i]; if (p.St != 0 || p.Side >= 0) continue; var q = p.C / 2.4f; float h = H2(MathF.Floor(q.X), MathF.Floor(q.Z), 4) * .75f + .25f * (1 - Math.Clamp((p.C.Y - J.Y) / 6, 0, 1)); if (h > c) Off(p, V3(Rn(), 0, Rn()), _m.Rnd.F() * .8f, null, inst); } Puff(C + Vector3.Up * 2, 3, inst ? 0 : 10); } Fire = MathF.Max(Fire, u.Fire); if (inst && Fire > 0) Burn(99, true);
            }
            if (inst) { for (int i = 0; i < 8 && Dirty; i++) Prop(true); }
        }
        float Rn() => _m.Rnd.S();
        Vector3 OutN(int s) { var v = s == 0 ? V3(J.S, 0, J.C) : s == 2 ? V3(-J.S, 0, -J.C) : s == 1 ? V3(J.C, 0, -J.S) : V3(-J.C, 0, J.S); return v; }

        // 一块墙板倒下：矮墙整片绕墙脚往外（少数往里）翻；高墙从下往上垮，往外泻
        void Panel(int s, int i, bool inst, Vector3 push)
        {
            var n = OutN(s); float top = J.Y; int c = 0; for (int q = 1; q < P.Count; q++) { var p = P[q]; if (p.St == 0 && p.Side == s && p.Panel == i) { top = MathF.Max(top, p.C.Y); c++; } } if (c == 0) return; float hh = top - J.Y; bool outw = push.LengthSquared() > 1e-4f ? push.Dot(n) > -.2f || _m.Rnd.F() < .35f : _m.Rnd.F() < .8f; float sg = outw ? 1 : -1; float L = (s & 1) == 0 ? H?.W ?? F.X1 - F.X0 : H?.D ?? F.Z1 - F.Z0, uc = ((i + .5f) / _k[s].Length - .5f) * L, hd = ((s & 1) == 0 ? H?.D ?? F.Z1 - F.Z0 : H?.W ?? F.X1 - F.X0) / 2;
            var b0 = (s & 1) == 0 ? Wor(uc, J.Y, s == 0 ? hd : -hd) : Wor(s == 1 ? hd : -hd, J.Y, uc); Gang g = null; if (hh < 6.5f && !inst) g = new Gang { Pv = b0 + V3(0, .25f + .3f * _m.Rnd.F(), 0), Ax = Vector3.Up.Cross(n * sg).Normalized(), W = .18f + .35f * _m.Rnd.F(), L = MathF.Max(1, hh) };
            for (int q = 1; q < P.Count; q++)
            {
                var p = P[q]; if (p.St != 0 || p.Side != s || p.Panel != i) continue; float y = p.C.Y - J.Y; if (y < .15f + .5f * Hs(q, 2) && p.Anc && H != null) continue; // 墙脚留一截茬
                if (g != null && y > .3f) { var b = Off(p, Vector3.Zero, 0, g, false); if (b != null && !Bare && F == null) b.Loose = y > hh - .8f ? 0 : MathF.Min(b.Loose, .5f / y); continue; } /* 屋檐还在：顶上的直着掉，下头的倒不远就散，免得穿过屋面 */
                float v = (.3f + 1.4f * _m.Rnd.F()) * (.5f + .12f * y); Off(p, n * (v * sg) + V3(Rn() * .6f, 0, Rn() * .6f), y * .05f + _m.Rnd.F() * .25f, null, inst);
            }
            if (!inst) Puff(b0 + Vector3.Up * MathF.Min(hh * .5f, 3), 1.8f, 7); _lined = false;
        }
        // 还没倒、但伤得不轻：砖松了、掉几块
        void Crack(int s, int i, float from, float to, bool inst) { for (int q = 1; q < P.Count; q++) { var p = P[q]; if (p.St != 0 || p.Side != s || p.Panel != i || p.M.Gl) continue; float h = Hs(q, 6); if (h < (1 - to) * .22f && h >= (1 - from) * .22f && p.C.Y > J.Y + .8f) Off(p, OutN(s) * (.4f + _m.Rnd.F()), _m.Rnd.F() * .2f, null, inst); else if (h > .45f + to * .5f) Shake(p, OutN(s), (1 - to) * .8f); } }
        // 屋顶掉了几成：一窟窿一窟窿地掉
        void Tear(float from, float to, bool inst) { int n = 0; for (int q = 1; q < P.Count; q++) { var p = P[q]; if (p.St != 0 || !p.Roof) continue; float h = H2(MathF.Floor(p.C.X / 1.7f), MathF.Floor(p.C.Z / 1.7f), 8) * .85f + .15f * Hs(q, 4); if (h > to && (!p.Beam || h > to + .25f)) { Off(p, V3(Rn(), -.3f, Rn()), _m.Rnd.F() * .35f, null, inst); n++; } } if (n > 0 && !inst) Puff(C + Vector3.Up * ((H?.H ?? 3) + 1), 2, 5); }
        void Roof(bool inst) { var K = new Dictionary<(int, int, int), (Vector3 c, float d, Vector3 v, Vector3 w)>(); for (int q = 1; q < P.Count; q++) { var p = P[q]; if (p.St == 0 && p.Roof && (!p.Beam || _m.Rnd.F() < .6f)) Clus(K, p, 2.6f, .6f, 0, inst, default); } if (!inst) Puff(C + Vector3.Up * ((H?.H ?? 3) + .5f), 3, 12); }
        // 整座塌：上头的一片一片往下砸，下头晚一点散，留下参差的墙茬
        public void Raze(bool inst, Vector3 push)
        {
            Down = true; Bare = true; RenderingServer.MaterialSetParam(_mat, "dim", .85f); var K = new Dictionary<(int, int, int), (Vector3, float, Vector3, Vector3)>(); float hh = H?.H ?? 4; push.Y = 0; push = push.LengthSquared() > 1e-4f ? push.Normalized() * .9f : default;
            for (int q = 1; q < P.Count; q++) { var p = P[q]; if (p.St != 0) continue; float y = p.C.Y - J.Y, st = p.M.K is "thatch" or "cloth" || p.Roof || p.In ? 0 : (.15f + 1.35f * H2(MathF.Floor(p.C.X / 1.4f), MathF.Floor(p.C.Z / 1.4f), 3)) * (hh > 8 ? 1.7f : 1); if (y < st && (p.Anc || y > .5f) && _a == null) continue; if (p.In && p.C.Y < J.Y + .9f && _m.Rnd.F() < .4f) continue; Clus(K, p, 2.8f, .55f, hh > 8 ? y * .022f : MathF.Max(0, 3 - y) * .08f, inst, push); }
            if (!inst) { int n = Math.Min(46, 10 + (int)(R * 2.4f)); for (int i = 0; i < n; i++) { float a = _m.Rnd.F() * MathF.Tau, r = MathF.Sqrt(_m.Rnd.F()) * R; Puff(C + V3(MathF.Cos(a) * r, _m.Rnd.F() * MathF.Min(hh, 6), MathF.Sin(a) * r), 2.6f + _m.Rnd.F() * 2, 1, 1.4f); } }
            Hp.Stop(J.X, J.Z, R + 1, true); Dirty = true; _lined = false; if (inst) for (int i = 0; i < 6 && Dirty; i++) Prop(true);
        }
        // 塌的时候先一片一片掉，着了地才散：同一片的碎块给同一个转动中心
        void Clus(Dictionary<(int, int, int), (Vector3 c, float d, Vector3 v, Vector3 w)> K, Piece p, float s, float d, float late, bool inst, Vector3 push)
        {
            var c = p.C; var k = ((int)MathF.Floor(c.X / s + .35f * MathF.Sin(c.Z * 1.9f)), (int)MathF.Floor(c.Y / s), (int)MathF.Floor(c.Z / s + .35f * MathF.Sin(c.X * 1.9f))); if (!K.TryGetValue(k, out var e)) { var o = V3(c.X - J.X, 0, c.Z - J.Z); float l = MathF.Max(1, o.Length()), v = (_m.Rnd.F() - .65f) * 1.5f; K[k] = e = (c, _m.Rnd.F() * d, o / l * v + push + V3(Rn() * .5f, -_m.Rnd.F() * .4f, Rn() * .5f), V3(Rn() * 1.5f, Rn() * .6f, Rn() * 1.5f)); }
            var b = Off(p, e.v + e.w.Cross(c - e.c) + V3(Rn() * .12f, 0, Rn() * .12f), e.d + late + _m.Rnd.F() * .03f, null, inst); if (b != null) b.Om = e.w + V3(Rn(), Rn(), Rn()) * .25f;
        }
        void Shake(Piece p, Vector3 d, float k) { if (p.St != 0) return; if (H != null && !Bare && !p.Roof && p.B.Y > J.Y + H.H - .4f) return; p.Of = d * (.05f * k) + V3(Rn() * .03f, -.012f * k, Rn() * .03f); Set(p, p.C + p.Of, new Quaternion(Rn() * .09f * k, Rn() * .07f * k, Rn() * .09f * k, 1).Normalized(), 1); }

        // ---- 炮弹洞 ----  c 世界坐标，d 炮弹飞行方向。小洞只挖穿，大洞把碎块带走
        public void Hole(Vector3 c, float r, Vector3 d, bool inst)
        {
            if (r <= 0) return; var l = J.Loc(c); float hw = (H?.W ?? F.X1 - F.X0) / 2, hd = (H?.D ?? F.Z1 - F.Z0) / 2; float ez = MathF.Abs(MathF.Abs(l.Z) - hd), ex = MathF.Abs(MathF.Abs(l.X) - hw); int s = ez < ex ? l.Z > 0 ? 0 : 2 : l.X > 0 ? 1 : 3; bool roof = H != null && l.Y > J.Y + H.H + .1f || MathF.Min(ex, ez) > .9f; var n = OutN(s); if (d.LengthSquared() < 1e-6f) d = -n; d = d.Normalized();
            Piece near = null; float nd = 1e9f; int cut = 0; float big = r * .95f; foreach (var p in P) { if (p == null || p.St != 0 || p.In && r < .5f) continue; float D = p.C.DistanceTo(c); if (D < nd && !p.Beam) { nd = D; near = p; } if (r >= .28f && D < big + p.R * .12f) { float v = Math.Clamp(3.5f + 2.5f / (p.R + .2f), 2, 11) * (.45f + .8f * _m.Rnd.F()); Off(p, d * v + V3(Rn(), Rn() + .15f, Rn()) * (v * .5f), 0, null, inst); cut++; } else if (D < r * 1.5f + p.R * .6f) { if (p.M.Gl) Off(p, d, 0, null, inst); else if (!p.In) Shake(p, d, .5f); } p.Char = MathF.Max(p.Char, r > .4f ? .5f * Math.Clamp(1.3f - D / (r * 2.4f), 0, 1) : 0); }
            if (roof || near == null || nd > 2.5f) { if (cut == 0 && near != null && nd < 2.5f && r > .12f) Off(near, d * 4, 0, null, inst); Dirty = true; if (!inst) Puff(c, .8f + r, 5); return; }
            // 门窗洞、已经塌掉的地方不用再挖
            float T = Math.Clamp(J.T, .10f, .55f); var cp = c; if ((s & 1) == 0) cp = Wor(l.X, c.Y, s == 0 ? hd : -hd); else cp = Wor(s == 1 ? hd : -hd, c.Y, l.Z); if (_holes.Count >= MaxHole) _holes.RemoveAt(0); _holes.Add((cp, n, MathF.Max(.07f, r), T, H2(c.X, c.Z, 2) * 6.28f)); _lined = false; Dirty = true;
            if (inst) return; var m = near.M; for (int i = 0; i < 6 + (int)(r * 24); i++) { bool thru = _m.Rnd.F() < .6f; float k = (thru ? 6 : 2.2f) * (.4f + _m.Rnd.F() * 1.2f); _m.Crumb(c + V3(Rn(), Rn(), Rn()) * (r * .8f), (thru ? d : -d) * k + V3(Rn() * 3, _m.Rnd.F() * 3.2f, Rn() * 3), m.Fl ? .05f + _m.Rnd.F() * .06f : .04f + _m.Rnd.F() * (.08f + r * .1f), m.Own ? near.Col : m.Cc, m.Fl ? 5 : 1); } Puff(c - d * .4f, m.Fl ? .7f : 1 + r * .5f, m.Fl ? 3 : 6);
        }
        static float Ragged(float th, float r, float ph) => r * (1 + .15f * MathF.Sin(3 * th + ph) + .10f * MathF.Sin(5 * th + 2.1f * ph) + .08f * MathF.Sin(9 * th + .7f * ph) + .05f * MathF.Sin(16 * th + 1.3f * ph));
        // 洞的内壁：外口大、里头毛糙。只在旁边还有墙的地方画；着色器按同一条曲线挖洞
        void Line()
        {
            _lined = true; for (int i = 0; i < MaxHole; i++) if (i < _holes.Count) { var h = _holes[i]; _hu[i] = new Vector4(h.c.X, h.c.Y, h.c.Z, h.r); _hv[i] = new Vector4(MathF.Atan2(h.n.X, h.n.Z), h.t, h.ph, 0); } RenderingServer.MaterialSetParam(_mat, "hu", _hu); RenderingServer.MaterialSetParam(_mat, "hv", _hv); RenderingServer.MaterialSetParam(_mat, "hc", _holes.Count);
            var g = new Geo(Hp._skin) { Snow = 0 }; const int N = 48; var wall = new List<Piece>(); foreach (var h in _holes)
            {
                var t = V3(h.n.Z, 0, -h.n.X); wall.Clear(); foreach (var p in P) if (p is { St: 0 } && !p.In && !p.Beam && MathF.Abs(p.F2.Dot(h.n)) > .9f && MathF.Abs((p.C - h.c).Dot(h.n)) < h.t + .25f && p.C.DistanceTo(h.c) < h.r * 1.5f + p.R + .2f) wall.Add(p); if (wall.Count == 0) continue; var m = wall[0].M; int lay = m.Ck < 0 ? 0 : m.Ck; byte ly = g.Lay(Skin.Keys[lay]); uint C0 = Pk(m.Cc * .95f, .85f), C1 = Pk(m.Cc * .7f, .55f), C2 = Pk(m.Cc * .8f, .7f); float sc = 1 / Skin.Sc[lay];
                bool Ok(float a) { float R = Ragged(a, h.r, h.ph); var q = h.c + t * (MathF.Cos(a) * (R * 1.12f + .05f)) + Vector3.Up * (MathF.Sin(a) * (R * 1.12f + .05f)); foreach (var p in wall) { var e = q - p.C; if (MathF.Abs(e.Dot(p.F0)) < (p.Hi.X - p.Lo.X) / 2 + .02f && MathF.Abs(e.Dot(p.F1)) < (p.Hi.Y - p.Lo.Y) / 2 + .02f) return true; } return false; }
                float fr = 1.08f + .3f * MathF.Min(.6f, .5f * h.t / h.r); Vector3 Pt(int i, int k) { float a = i * MathF.Tau / N, R = Ragged(a, h.r, h.ph), rr = k == 0 ? R * fr * 1.05f : k == 1 ? R * (.95f + .16f * H2(i % N, h.ph, 1)) : k == 2 ? R * (.94f + .16f * H2(i % N, h.ph, 2)) : R * 1.16f; float dp = k == 0 ? .012f : k == 1 ? h.t * (.25f + .2f * H2(i % N, h.ph, 3)) : k == 2 ? h.t * (.6f + .2f * H2(i % N, h.ph, 4)) : h.t - .01f; return h.c + t * (MathF.Cos(a) * rr) + Vector3.Up * (MathF.Sin(a) * rr) - h.n * dp; }
                for (int i = 0; i < N; i++) { float a = i * MathF.Tau / N, b = (i + 1) * MathF.Tau / N; if (!Ok(a) || !Ok(b)) continue; for (int k = 0; k < 3; k++) { var p0 = Pt(i, k); var p1 = Pt(i + 1, k); var p2 = Pt(i + 1, k + 1); var p3 = Pt(i, k + 1); var nn = (p1 - p0).Cross(p3 - p0).Normalized(); int o = g.V.Count; uint ca = k == 0 ? C0 : C1, cb = k == 0 ? C1 : k == 1 ? C1 : C2; float v0 = k * h.t * .45f * sc, v1 = (k + 1) * h.t * .45f * sc; g.Add(p0, nn, new Vector2(a * h.r * sc, v0), ca, ly); g.Add(p1, nn, new Vector2(b * h.r * sc, v0), ca, ly); g.Add(p2, nn, new Vector2(b * h.r * sc, v1), cb, ly); g.Add(p3, nn, new Vector2(a * h.r * sc, v1), cb, ly); g.Tri(o, o + 1, o + 2); g.Tri(o, o + 2, o + 3); } }
            }
            Swap(ref _liner, ref _lin, g);
        }
        void Swap(ref Rid mesh, ref Rid ins, Geo g) { var m = g.Mesh(out var box); Swap(ref mesh, ref ins, m, box); }
        void Swap(ref Rid mesh, ref Rid ins, Rid m, Aabb box) { if (ins.IsValid) RenderingServer.FreeRid(ins); if (mesh.IsValid) RenderingServer.FreeRid(mesh); mesh = m; ins = m.IsValid ? Put(m, Hp._wrecks.Plain, Hp._s.Scenario, box) : default; }

        // 炸药在旁边炸：近的推出去，稍远的震松、熏黑
        public void Blast(Vector3 e, float kg)
        {
            float r = 1.15f * MathF.Cbrt(MathF.Max(.05f, kg)) + .4f; int n = 0; if (e.DistanceTo(C) > R + r * 2 + 4) return; Stuff m = null; Scorch(e, r * 1.1f);
            foreach (var p in P) { if (p == null || p.St is 1 or 3) continue; var v = p.C - e; float D = v.Length(); if (D > r * 1.6f) continue; p.Char = MathF.Max(p.Char, .6f * Math.Clamp(1.3f - D / (r * 1.3f), 0, 1)); if (p.St != 0) { _d[At(p.Id) + 3] = p.Char; Up = true; continue; } if (p.M.Gl) { Off(p, v / (D + .1f) * 3, 0, null, false); continue; } if (p.In && D < r * .6f || p.Beam && D < r * .5f) { Off(p, v / (D + .1f) * MathF.Min(9, 5 * r / (D + .5f)) + V3(0, 1.5f, 0), 0, null, false); n++; m = p.M; } else Shake(p, v / (D + .1f), 1 - D / r / 1.6f); }
            if (n > 0) for (int i = 0; i < MathF.Min(22, 6 + r * 5); i++) { float a = _m.Rnd.F() * MathF.Tau, k = 3 + _m.Rnd.F() * 8; _m.Crumb(e + V3(Rn() * r * .5f, _m.Rnd.F() * .6f, Rn() * r * .5f), V3(MathF.Cos(a) * k, 1 + _m.Rnd.F() * 6, MathF.Sin(a) * k), .05f + _m.Rnd.F() * .10f, m.Own ? V3(.3f, .24f, .15f) : m.Cc, m.Fl ? 4.5f : 1); }
        }
        void Puff(Vector3 p, float s, int n, float a = 1) => Hp.Dust(p, s, n, a, FxPart.MatOf(H?.Mat.K ?? F?.Mat).c);

        // ---- 断开、落定 ----
        public Body Off(Piece p, Vector3 v, float dl, Gang g, bool inst)
        {
            if (p.St != 0) return null; p.St = 1; Dirty = true; if (p.M.Gl) { Hide(p); if (!inst) for (int i = 0; i < 6; i++) _m.Crumb(p.C + V3(Rn() * .6f, Rn() * .8f, Rn() * .6f), v + V3(Rn() * 2, _m.Rnd.F() * 1.5f, Rn() * 2), .03f + _m.Rnd.F() * .05f, V3(.25f, .30f, .32f), 1.6f); return null; }
            if (p.Floor >= 0) _m.Wake(this, p.Id); float k = MathF.Min(6, .8f + v.Length() * .6f) / (p.R + .35f); var b = new Body { W = this, P = p, X = p.C + p.Of, V = v, Om = V3(Rn() * k, Rn() * k * .6f, Rn() * k), Q = Quaternion.Identity, Dl = dl, G = g, Loose = .6f + _m.Rnd.F() * .9f }; if (g != null) g.N++; if (inst) { Rest(b); return null; } Fly++; if (_m.Fly(b)) return b; var x0 = b.X; Pose(b); _m.Soft(b, x0); return null;
        }
        public void Again(Piece p, Vector3 x, Quaternion q) { if (p.St != 2) return; p.St = 1; var b = new Body { W = this, P = p, X = x, Q = q, V = V3(Rn() * .4f, 0, Rn() * .4f), Om = V3(Rn(), Rn(), Rn()), Dl = _m.Rnd.F() * .1f }; if (!_m.Fly(b)) Rest(b); else Fly++; }
        // 直接摆到地上：最薄的那面朝下。Sl 里记不算碎料堆时的高度
        public void Rest(Body b) { Pose(b); Done(b, 0); }
        void Pose(Body b)
        {
            var p = b.P; var g = b.G; float h = p.C.Y - J.Y; if (g != null) { var n = g.Ax.Cross(Vector3.Up); b.X = V3(p.C.X, 0, p.C.Z) + n * (h * (.75f + .3f * _m.Rnd.F())); } else { float t = .4f + _m.Rnd.F() * .4f; var o = V3(p.C.X - J.X, 0, p.C.Z - J.Z); b.X += V3(b.V.X, 0, b.V.Z) * t + o * (_m.Rnd.F() * .10f) + V3(Rn(), 0, Rn()) * MathF.Min(2.2f, .3f + h * .25f); }
            float e0 = p.H0.LengthSquared(), e1 = p.H1.LengthSquared(), e2 = p.H2.LengthSquared(); var a = (e0 < e1 && e0 < e2 ? p.H0 : e1 < e2 ? p.H1 : p.H2); float mn = a.Length(); a /= MathF.Max(1e-4f, mn); var u = V3(Rn() * .5f, 1, Rn() * .5f).Normalized(); if (a.Dot(u) < 0) a = -a; var c = a.Cross(u); var q = new Quaternion(c.X, c.Y, c.Z, 1 + a.Dot(u)).Normalized(); float yw = _m.Rnd.F() * 3.14f; b.Q = new Quaternion(0, MathF.Sin(yw), 0, MathF.Cos(yw)) * q; b.Sl = Hp._s.Ground.Y(b.X.X, b.X.Z) + mn * .8f; b.X.Y = b.Sl + Heap(b.X.X, b.X.Z);
        }
        public void Put(Body b) => Set(b.P, b.X, b.Q);
        public void Gone(Body b) { Pile(b.X, b.P.Vol * 1.5f, b.P.M.Cc.LengthSquared() > 0 && !b.P.Roof ? b.P.M.Cc : b.P.Col, b.P.Vol); Hide(b.P); }
        public readonly List<(int on, Piece p, Vector3 x, Quaternion q)> OnDeck = [];
        public void Done(Body b, int on)
        {
            var p = b.P; if (p.St == 3) return; p.St = 2; _wood |= p.M.Fl; Set(p, b.X, b.Q); if (on > 0) { OnDeck.Add((on, p, b.X, b.Q)); var fl = P[on]; ref var d = ref _deck[fl.Floor]; d.Load[on] += p.Mass; if (d.Load[on] > 700 && fl.St == 0) Off(fl, Vector3.Zero, .2f + _m.Rnd.F() * .5f, null, false); return; } Pile(b.X, p.Vol * 1.5f, p.M.Cc.LengthSquared() > 0 && !p.Roof ? p.M.Cc : p.Col, p.Vol);
        }
        // 碎料堆高：半米多一格记高度，越高越往四周摊
        void Pile(Vector3 x, float v, Vector3 col, float w) { int i = (int)MathF.Floor((x.X - J.X) / HC + .5f) + _hr, j = (int)MathF.Floor((x.Z - J.Z) / HC + .5f) + _hr; float mx = MathF.Min(2.1f, .5f + R * .16f), h = v / (HC * HC); for (int q = 0; q < 5; q++) { int a = i + (q == 1 ? 1 : q == 2 ? -1 : 0), b = j + (q == 3 ? 1 : q == 4 ? -1 : 0); if (a < 0 || b < 0 || a >= _hn || b >= _hn) continue; ref float k = ref _hp[b * _hn + a]; k = MathF.Min(mx, k + h * (q == 0 ? .36f : .16f) * (1 - k / mx * .7f)); } _mc += col * w; _mv += w; _md = true; } bool _wood;
        // 大楼的碎料堆要算二十几毫秒，放后台；高度抄一份给它，主线程接着往上堆
        Task<(Rid m, Aabb b)> _mj; void Heave() { var h = (float[])_hp.Clone(); var c = _mc / _mv; float so = _soot; bool wd = _wood; _mj = Task.Run(() => { var g = Mound(h, c, so, wd); var m = g.Mesh(out var b); return (m, b); }); }
        void Heaved() { var t = _mj; _mj = null; if (t.Exception != null) { GD.PrintErr("碎料堆：" + t.Exception.InnerException); return; } Swap(ref _mound, ref _min, t.Result.m, t.Result.b); }
        Geo Mound(float[] hp, Vector3 c, float soot, bool wood)
        {
            int n = _hn; var g = new Geo(Hp._skin) { Snow = 32 }; var s = Hp._s.Ground; var H_ = new float[n * n]; byte ly = g.Lay("stony"); for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float v = 0, w = 0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { int a = i + x, b = j + y; if (a < 0 || b < 0 || a >= n || b >= n) continue; float q = (x != 0 ? 1 : 2) * (y != 0 ? 1 : 2); v += hp[b * n + a] * q; w += q; } H_[j * n + i] = v / w; }
            var id = new int[n * n]; Array.Fill(id, -1); int Vt(int i, int j) { int k = j * n + i; if (id[k] >= 0) return id[k]; float x = J.X + (i - _hr + (H2(i, j, 1) - .5f) * .6f) * HC, z = J.Z + (j - _hr + (H2(i, j, 2) - .5f) * .6f) * HC, h = H_[k] * (.72f + .42f * H2(i, j, 3)); float q = (.44f + .36f * H2(i, j, 4)) * (1 - .6f * MathF.Min(1, soot)); return id[k] = g.Add(V3(x, s.Y(x, z) + (h > .05f ? h * .95f - .03f : -.22f), z), Vector3.Zero, new Vector2(x / 1.7f, z / 1.7f), Pk(c * q, .9f), ly, 240); }
            for (int j = 0; j + 1 < n; j++) for (int i = 0; i + 1 < n; i++) { int k = j * n + i; if (H_[k] < .03f && H_[k + 1] < .03f && H_[k + n] < .03f && H_[k + n + 1] < .03f) continue; int a = Vt(i, j), b = Vt(i + 1, j), d = Vt(i, j + 1), e = Vt(i + 1, j + 1); if (((i + j) & 1) != 0) { g.Tri(a, d, b); g.Tri(b, d, e); } else { g.Tri(a, d, e); g.Tri(a, e, b); } }
            var vs = CollectionsMarshal.AsSpan(g.V); for (int i = 0; i < g.I.Count; i += 3) { ref var a = ref vs[g.I[i]]; ref var b = ref vs[g.I[i + 1]]; ref var d = ref vs[g.I[i + 2]]; var q = (b.P - a.P).Cross(d.P - a.P); a.N += q; b.N += q; d.N += q; } foreach (ref var v in vs) v.N = v.N.Normalized();
            // 堆上半埋着的碎块和木条：位置只看格子号，堆长高它们跟着升
            float so = 1 - .7f * MathF.Min(1, soot); Span<Vector3> q8 = stackalloc Vector3[8]; for (int j = 1; j + 1 < n; j++) for (int i = 1; i + 1 < n; i++) { float h = H_[j * n + i]; if (h < .05f) continue; int m = h > .35f ? 3 : 2; for (int k = 0; k < m; k++) { float a = H2(i, j, 20 + k), b = H2(j, i, 30 + k), e = H2(i + k * 7, j, 40); if (e > .82f) continue; float x = J.X + (i - _hr + a - .5f) * HC, z = J.Z + (j - _hr + b - .5f) * HC, y = s.Y(x, z) + h * .9f; bool pal = H == null && F == null, wd = wood && e < (pal ? .30f : .10f); if (pal && !wd) continue; float sz = wd ? .35f + .5f * a : .05f + .20f * e * e + .05f * b, yw = b * 6.28f; if (wd) { var d = V3(MathF.Cos(yw), .25f * (a - .3f), MathF.Sin(yw)) * sz; g.Beam("plank", V3(x, y + .04f, z) - d, V3(x, y + .04f, z) + d, .07f + .05f * b, .05f + .05f * a, V3(.20f, .145f, .09f) * so, .85f); continue; } Lumpy(g, V3(x, y, z), sz, yw, (a - .5f) * 1.1f, H2(i, j, 50 + k) < .3f ? c * (.9f * so) : c * ((.55f + .9f * b) * so), ly, i * 31 + j * 17 + k, q8); } }
            return g;
        }

        // 断了支撑的往下掉
        void Prop(bool inst)
        {
            Dirty = false; if (_a != null) Lean(); _dist = Need(); _hold.Run(P, _dist); int n = 0; Piece last = null; float lim = _a != null ? .42f : 1; // 城墙的皮离了芯子撑不远，缺口的样子才和列高对得上
             for (int i = 1; i < P.Count; i++) { var p = P[i]; if (p.St == 0 && _dist[i] > p.C0 + lim) { Off(p, V3(Rn() * .5f, 0, Rn() * .5f), _m.Rnd.F() * .22f, null, inst); n++; last = p; } } if (n > 12 && !inst) Puff(last.C, 2, 6); if (n == 0) { Dirty = false; if (!_lined && _holes.Count > 0) Line(); } else _lined = false;
        }

        // ---- 火 ----  烧过的发黑；草顶、椽子烧断了就掉
        void Burn(float dt, bool inst)
        {
            if ((_burnT -= dt) > 0 && !inst) return; _burnT = .5f; float f = Fire; RenderingServer.MaterialSetParam(_mat, "fire", f); if (!_plume && H != null) Plume(); _soot = MathF.Max(_soot, MathF.Min(1, f)); if (_mv > .001f && f < 1.3f) _md = true;
            for (int i = 1; i < P.Count; i++) { var p = P[i]; if (p.St == 3) continue; bool w = p.M.Fl || p.Roof; float c = Math.Clamp(f * 1.5f - Hs(i, 1) * .75f, 0, 1) * (w ? 1 : .62f); if (c > p.Char + .02f) { p.Char = c; if (p.St == 2) { _d[At(i) + 3] = c; Up = true; } } if (p.St == 0 && p.M.Gl && f > .12f + .3f * Hs(i, 5)) { Hide(p); continue; } if (p.St == 0 && w && !(p.M.K == "wood" && !p.Roof && f < .7f) && f > .34f + .7f * Hs(i, 2)) { if (p.M.Dr > 0 && _m.Rnd.F() < .6f) { Hide(p); Dirty = true; } else Off(p, V3(Rn() * .4f, 0, Rn() * .4f), _m.Rnd.F() * .5f, null, inst); } }
        }
        bool _plume; readonly Vector4[] _bu = new Vector4[16]; int _bn;
        void Plume() { _plume = true; var a = new Vector4[MaxHole]; var b = new Vector4[MaxHole]; int n = 0; foreach (var o in H.Ops) { if (n >= MaxHole) break; float hw = H.W / 2, hd = H.D / 2; var p = (o.Side & 1) == 0 ? Wor(o.U, H.By + o.Y + o.H, o.Side == 0 ? hd : -hd) : Wor(o.Side == 1 ? hw : -hw, H.By + o.Y + o.H, o.U); var q = OutN(o.Side); a[n] = new Vector4(p.X, p.Y, p.Z, o.W / 2); b[n++] = new Vector4(MathF.Atan2(q.X, q.Z), 0, 0, 0); } RenderingServer.MaterialSetParam(_mat, "wu", a); RenderingServer.MaterialSetParam(_mat, "wv", b); RenderingServer.MaterialSetParam(_mat, "wc", n); }
        void Scorch(Vector3 p, float r) { _bu[_bn++ & 15] = new Vector4(p.X, p.Y, p.Z, r); RenderingServer.MaterialSetParam(_mat, "bu", _bu); RenderingServer.MaterialSetParam(_mat, "bc", Math.Min(16, _bn)); }
        // 一处正在烧的木料，给火苗用
        public bool Ember(ref Rand r, out Vector3 p) { for (int i = 0; i < 14; i++) { var q = P[1 + (int)(r.F() * (P.Count - 1))]; if (q.St == 0 && (q.Roof || q.M.Fl || i > 8)) { p = q.C; return true; } } p = C; return false; }

        // ---- 厚墙的芯子 ----  外皮贴在芯子上；芯子还剩多高由 A（外半边 +z）B（里半边）定，这里照着堆出来，塌下去的土石落在墙脚
        struct Block { public float X0, X1, Z0, Z1, Y0, Y1, Y2; public bool Sp, Fr; public readonly float Yt(float x) => Y1 + (Y2 - Y1) * Math.Clamp((x - X0) / MathF.Max(.01f, X1 - X0), 0, 1); } Block[] _bk; float _gh = 5.6f; // Y1、Y2 左右两头的顶高
        static Block[] Blocks(House h)
        {
            const float e = .62f; float w = h.W / 2, d = h.D / 2; var L = new List<Block>(); var t = h.Top; void Put(float x0, float x1, float z0, float z1, float y0, float a, float b, bool sp = false, bool fr = false) => L.Add(new Block { X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Y0 = y0, Y1 = a, Y2 = b, Sp = sp, Fr = fr });
            if (h.K == "gate") { float g = LandState.GapW(h) / 2, y = h.H - .3f, gh = MathF.Min(LandState.GapH(h) + .5f, y - .2f); Put(-w + e, -g - .3f, -d + e, d - e, 0, y, y); Put(g + .3f, w - e, -d + e, d - e, 0, y, y); Put(-g - .3f, g + .3f, -d + e, d - e, gh, y, y, true); }
            else if (t != null)
            {   // 能上人的墙：芯子跟着走道的坡走，墩台和台阶各有各的芯子
                float q = MathF.Min(e, d * .45f); Put(-w, w, -d + q, d - q, 0, t.Y0 - .2f, t.Y1 - .2f); if (t.Bz > 0) Put(-WallTop.BW + .5f, WallTop.BW - .5f, d - q - .1f, d + t.Bz - .5f, 0, t.Y(0) - .2f, t.Y(0) - .2f, false, true);
                foreach (var s in t.St) { bool up = s.U1 > s.U0; float y = t.Y(s.U1) - .35f; Put(MathF.Min(s.U0, s.U1) + .2f, MathF.Max(s.U0, s.U1) - .25f, -d - s.W + .3f, -d + q + .1f, 0, up ? .1f : y, up ? y : .1f); }
            }
            else { float q = MathF.Min(e, d * .45f); Put(-w, w, -d + q, d - q, 0, h.H - .3f, h.H - .3f); } return [.. L];
        }
        // 这一点的墙芯还剩几成。两段之间过渡一米来宽，前后两半之间也是
        float Left(float x, float z) { int n = _a.Length; float w = H.W / n, u = (x + H.W / 2) / w; int i = Math.Clamp((int)u, 0, n - 1); float m = u - i - .5f; int j = Math.Clamp(m < 0 ? i - 1 : i + 1, 0, n - 1); float k = Math.Clamp((MathF.Abs(m) - .18f) / .64f, 0, .5f), t = Math.Clamp(z / H.D * 1.1f + .5f, 0, 1); float F(int q) => _b[q] + (_a[q] - _b[q]) * t; return F(i) * (1 - k) + F(j) * k; }
        float Top(float x, float z, float pad) { float t = 0; foreach (var q in _bk) { if (x < q.X0 - pad || x > q.X1 + pad || z < q.Z0 - pad || z > q.Z1 + pad) continue; float k = Left(Math.Clamp(x, q.X0 + .01f, q.X1 - .01f), q.Fr ? H.D / 2 : Math.Clamp(z, q.Z0, q.Z1)); if (q.Sp && k * H.H < _gh + .6f) continue; t = MathF.Max(t, q.Yt(Math.Clamp(x, q.X0, q.X1)) * k); } return t; }
        void Lean() { for (int i = 1; i < P.Count; i++) { var p = P[i]; if (p.St != 0) continue; var l = J.Loc(p.C); float t = Top(l.X, l.Z, .95f), e = p.A.Y - J.Y, m = p.C.Y - J.Y; bool full = t > (H.Top?.Y(l.X) ?? H.H) - .6f; p.Anc = t > .3f && e < t + (full ? .48f : .02f) && m < t + (full ? H.Top != null ? 1.3f : .8f : .3f); } } // 芯子矮下去以后，原来搁在顶上的就悬了
        Vector3 FillC => H.Mat.K == "earth" ? V3(.30f, .225f, .135f) : H.Mat.K == "brick" ? V3(.235f, .185f, .12f) : V3(.27f, .232f, .17f);
        void Sink(float[] A, float[] B, bool inst)
        {
            bool ch = false; float w = H.W / _a.Length; for (int i = 0; i < _a.Length; i++) for (int q = 0; q < 2; q++)
                {
                    float o = q == 0 ? _a[i] : _b[i], k = q == 0 ? A[i] : B[i], d = o - k; if (d < .004f) continue; ch = true; if (q == 0) _a[i] = k; else _b[i] = k; float V = d * w * H.D / 2 * H.H, sg = q == 0 ? 1 : -1, X = -H.W / 2 + (i + .5f) * w, y = o * H.H, V2 = V * .42f; int N = Math.Max(8, (int)(V2 * 5)); var cc = FillC;
                    for (int j = 0; j < N; j++) { var a = Wor(X + (_m.Rnd.F() + _m.Rnd.F() - 1) * (w * .6f + .5f), 0, sg * (H.D / 2 - .6f + _m.Rnd.F() * _m.Rnd.F() * 3.6f)); Pile(a, V2 / N, cc, V2 / N); } if (inst) continue;
                    for (int j = 0; j < Math.Min(22, 3 + (int)(V * 1.5f)); j++) { var a = Wor(X + Rn() * w, J.Y + y * (.25f + .75f * _m.Rnd.F()), sg * (H.D / 2 - .4f - _m.Rnd.F() * 1.2f)); _m.Crumb(a, V3(J.S, 0, J.C) * (sg * (1 + _m.Rnd.F() * 2.5f)) + V3(Rn(), _m.Rnd.F() * 1.5f, Rn()), .08f + _m.Rnd.F() * _m.Rnd.F() * .42f, cc * (.7f + .6f * _m.Rnd.F()), 1); } Puff(Wor(X, J.Y + y * .5f, sg * H.D / 2), 1.2f + MathF.Min(2.4f, V * .12f), 4 + Math.Min(14, (int)V));
                }
            if (ch) { Fill(); Dirty = true; _dt = 0; }
        }
        // 芯子的网格：顶面按剩余高度起伏，侧面坑坑洼洼
        void Fill()
        {
            var g = new Geo(Hp._skin); g.At(V3(H.X, J.Y, H.Z), H.A); var C = FillC; float sd = (H.X * 3 + H.Z * 7) % 53, hh = H.H; byte ly = g.Lay("rubble"); float N3(Vector3 p) => H2(MathF.Round(p.X * 3.1f + sd), MathF.Round(p.Y * 2.7f + p.Z * 5.3f), 11) - .5f;
            int Vx(Vector3 p, Vector3 n, float a) => g.Add(p, n, MathF.Abs(n.Y) > .6f ? new Vector2(p.X / 2.1f, p.Z / 2.1f) : new Vector2((MathF.Abs(n.X) > .5f ? p.Z : p.X) / 2.1f, -p.Y / 2.1f), Pk(C * ((.72f + .5f * H2(MathF.Round(p.X * 1.3f + sd), MathF.Round(p.Z * 1.3f + p.Y * 2.1f), 5)) * a), a), ly, 242);
            void Qd(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float s, float t) { int i = Vx(a, n, s), j = Vx(b, n, s), k = Vx(c, n, t), l = Vx(d, n, t); g.Tri(i, j, k); g.Tri(i, k, l); }
            foreach (var q in _bk)
            {
                float w = q.X1 - q.X0, d = q.Z1 - q.Z0; int nx = Math.Max(2, (int)MathF.Ceiling(w / .7f)), nz = Math.Max(2, (int)MathF.Ceiling(d / .7f)); var T = new float[(nx + 1) * (nz + 1)]; bool any = false;
                for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) { float x = q.X0 + w * i / nx, z = q.Z0 + d * j / nz, k = Left(x, q.Fr ? H.D / 2 : z), yt = q.Yt(x), t = yt * k + N3(V3(x, 1, z)) * MathF.Min(1, (1 - k) * 7); if (q.Sp) t = k * hh < _gh + .6f ? q.Y0 : MathF.Max(q.Y0, t); t = MathF.Max(q.Y0, MathF.Min(yt, t)); any |= t > q.Y0 + .02f; T[j * (nx + 1) + i] = t; } if (!any) continue; Vector3 At(int i, int j) => V3(q.X0 + w * i / nx, T[j * (nx + 1) + i], q.Z0 + d * j / nz);
                for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { var a = At(i, j + 1); var b = At(i + 1, j + 1); var c = At(i + 1, j); var e = At(i, j); if (MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, e.Y)) < q.Y0 + .02f) continue; var n = (b - e).Cross(a - c).Normalized(); if (n.Y < 0) n = -n; Qd(a, b, c, e, n, .9f, .9f); }
                void Side(Func<int, Vector3> f, int m, Vector3 n) { for (int i = 0; i < m; i++) { var a = f(i); var e = f(i + 1); float t = MathF.Max(a.Y, e.Y); if (t < q.Y0 + .02f) continue; int r = Math.Max(1, (int)MathF.Ceiling(t - q.Y0)); Vector3 G(Vector3 p, float h) { float y = q.Y0 + (p.Y - q.Y0) * h, k = h <= 0 || h >= 1 ? 0 : MathF.Max(0, N3(V3(p.X, y, p.Z)) + .1f) * .32f; return V3(p.X - n.X * k, y, p.Z - n.Z * k); } for (int v = 0; v < r; v++) { float h0 = (float)v / r, h1 = (v + 1f) / r; Qd(G(a, h0), G(e, h0), G(e, h1), G(a, h1), n, .6f + .35f * h0, .6f + .35f * h1); } } }
                Side(i => At(i, nz), nx, Vector3.Back); Side(i => At(nx - i, 0), nx, Vector3.Forward); Side(j => At(nx, nz - j), nz, Vector3.Right); Side(j => At(0, j), nz, Vector3.Left); if (q.Sp) g.Face("rubble", [V3(q.X0, q.Y0, q.Z0), V3(q.X1, q.Y0, q.Z0), V3(q.X1, q.Y0, q.Z1), V3(q.X0, q.Y0, q.Z1)], C * .6f);
            }
            Swap(ref _core, ref _cin, g);
        }

        public void Frame(float dt)
        {
            if (_mj is { IsCompleted: true }) Heaved(); if (dt > 0) { if (Dirty && (_dt -= dt) <= 0) { _dt = .12f; Prop(false); } else if (!Dirty && !_lined && _holes.Count > 0) Line(); if (Fire is > 0 and < 1.9f && !Down) Burn(dt, false); if (_md && (_mt -= dt) <= 0 && _mj == null && _m.Mounds-- > 0) { _md = false; _mt = .22f; Heave(); } }
        }
        // 剖开看屋里：高过 y 的、还立在原处的碎块不画，里层的衬面整个收起来
        float _cutY = float.PositiveInfinity; public void Cut(float y) { bool on = !float.IsInfinity(y); if (_cutY != y) { _cutY = y; RenderingServer.MaterialSetParam(_mat, "cut", on ? y : 1e6f); } if (_lin.IsValid) RenderingServer.InstanceSetVisible(_lin, !on); }
        public void Flush(RenderingDevice dev) { if (!Up) return; Up = false; dev.TextureUpdate(_txr, 0, MemoryMarshal.AsBytes(_d.AsSpan())); }
        public void Settle() { if (_md && _mj == null) { _md = false; Heave(); } if (!_lined && _holes.Count > 0) Line(); }
        public bool Busy => _mj != null;
        public void Free() { if (_mj is { } t) { if (!Assets.Join(t)) GD.PrintErr(t.Exception?.InnerException); else if (t.Result.m.IsValid) RenderingServer.FreeRid(t.Result.m); _mj = null; } foreach (var r in new[] { _in, _lin, _min, _cin, _mesh, _liner, _mound, _core, _tx }) if (r.IsValid) RenderingServer.FreeRid(r); if (_mat.IsValid) Hp._skin.Drop(_mat); }
    }

    void Dust(Vector3 p, float s, int n, float a = 1, int c = 0) { for (int i = 0; i < n && Puffs.Count < 600; i++) Puffs.Add(new Puff { P = p + V3(_rnd.S() * s * .8f, _rnd.S() * s * .6f, _rnd.S() * s * .8f), V = V3(_rnd.S() * 2.2f * s, .25f + _rnd.F(), _rnd.S() * 2.2f * s), Life = 3.5f + _rnd.F() * 4.5f, S0 = .28f * s, S1 = 1.7f * s, K = _rnd.F() < .7f ? (byte)3 : (byte)0, A = (.18f + .14f * _rnd.F()) * a, C = c }); }
}
