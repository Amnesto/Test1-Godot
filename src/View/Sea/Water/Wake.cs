using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 尾迹。每条船记着自己走过的路（只在我方看得见的时候记），每帧把尾流、船行波、船壳四周的浪花、水花落下的沫画进四层跟着镜头走的方图，海面拿它当自己的一部分：
// 尾迹永远贴在浪上，一起映天、起雾、看不清时糊开。航速用船真正的速度 V。鱼雷的气泡线也在这里
public sealed class SeaWake : ISeaPart
{
    public const int Lv = 4, Pt = 128, Ring = 126, TorpN = 96, DecN = 384; static readonly float[] Half = [84, 420, 2100, 10500];
    [StructLayout(LayoutKind.Sequential)] struct P8 { public float X, Z, Dx, Dz, S, T, K, W; }
    [StructLayout(LayoutKind.Sequential)] struct Ship { public float S, L, B, V, La, H, Prop, Life, Fat, K, Turn, Kind, C0, C1, C2, C3; }
    [StructLayout(LayoutKind.Sequential)] struct Seg0 { public int Head, N; public float Odo, Vk, Lx, Lz; public bool On; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct Dec { public float X, Z, R, T, K, Life, Kind, Pad; }

    int _n, _size; P8[] _pt; Ship[] _sh; Seg0[] _tr; bool[] _dirty; readonly Dec[] _dec = new Dec[DecN]; int _dh; bool _decDirty; uint[] _seg = new uint[4096]; Vector4[] _hv = new Vector4[8192]; int _hn; readonly Dictionary<int, int> _torp = []; readonly List<int> _gone = [];
    Rid _ta, _tb, _va, _vb, _kel, _smp, _bp, _bs, _bg, _bd, _bh, _shT, _shK, _shD, _shH, _pT, _pK, _pD, _pH, _uT, _uK, _uD, _uH; readonly Rid[] _la = new Rid[Lv], _lb = new Rid[Lv], _fb = new Rid[Lv]; int _segCap, _hvCap; readonly Vector4[] _cen = new Vector4[5]; readonly bool[] _skip = new bool[Lv]; int _beat, _warm; /* 外面两层粗，隔几帧画一次就够 */ readonly List<Rid> _kv = [];
    float _lastT = -1; Rnd _r = new(91); readonly float[] _bub = new float[512];

    public void Prepare(SeaStage s)
    {
        _n = s.Ships.Length + TorpN; _size = s.Q.Level < 2 ? 640 : 1024; _pt = new P8[_n * Pt]; _sh = new Ship[_n]; _tr = new Seg0[_n]; _dirty = new bool[_n]; for (int i = 0; i < _n; i++) _tr[i].Id = -1; for (int i = 0; i < DecN; i++) _dec[i].T = -1e6f;
        for (int i = 0; i < s.Ships.Length; i++) { var h = s.Ships[i].H; ref var q = ref _sh[i]; q.L = h.L; q.B = h.B; q.Prop = s.Ships[i].T.Prop is Prop.Oar or Prop.OarSail ? .12f : s.Ships[i].T.Prop == Prop.Sail ? 0 : 1; q.Life = q.Prop > .5f ? Math.Clamp(120 + h.L * 1.6f, 140, 480) : Math.Clamp(40 + h.L * 1.2f, 45, 130); }
        var old = s.Old?.Part<SeaWake>(); if (old != null && old._n == _n) { Array.Copy(old._pt, _pt, _pt.Length); Array.Copy(old._tr, _tr, _n); Array.Copy(old._sh, _sh, _n); Array.Copy(old._dec, _dec, DecN); _dh = old._dh; foreach (var (k, v) in old._torp) _torp[k] = v; _lastT = old._lastT; } else Guess(s);
    }
    // 开场时船已经在走，身后早有航迹：照现在的航向、转弯快慢往回推，补出走过的路。仗打了一会儿才打开画面也靠它
    void Guess(SeaStage s)
    {
        const int M = 116; Span<P8> tmp = stackalloc P8[M]; for (int i = 0; i < s.Ships.Length; i++)
        {
            ref var b = ref s.B.S[i]; if (!s.Seen[i] || MathF.Abs(b.V) < .6f || b.S is SState.Sunk or SState.Fled) continue; ref var q = ref _tr[i]; var o = s.At[i].Origin; float back = _sh[i].Life * 2.5f, ago = 0, dir = b.P.Dir, x = o.X, z = o.Z, v = b.V; q.Vk = MathF.Abs(v);
            for (int k = 0; k < M; k++) { tmp[k] = new P8 { X = x, Z = z, Dx = MathF.Sin(dir), Dz = MathF.Cos(dir), S = -ago * MathF.Abs(v), T = s.T - ago, K = Str(s, i), W = Width(i) }; float step = back * MathF.Pow((k + 1) / (M - 1f), 1.5f) - ago; x -= MathF.Sin(dir) * v * step; z -= MathF.Cos(dir) * v * step; dir -= b.Turn * step * MathF.Exp(-ago / 40); ago += step; } // 近处密、远处稀，一直补到看不见为止
            for (int k = 0; k < M; k++) _pt[i * Pt + k] = tmp[M - 1 - k]; q.Head = M; q.N = M; q.Odo = 0; q.Lx = o.X; q.Lz = o.Z; q.On = true;
        }
    }
    float Str(SeaStage s, int i) { ref var b = ref s.B.S[i]; float v = MathF.Abs(b.V), p = _sh[i].Prop, d = b.Depth; return M0.Ss(.6f, 11 - 3 * p, v) * (.55f + .45f * p) * (1 - M0.Ss(1, 14, d)); }
    float Width(int i) => _sh[i].B * (_sh[i].Prop > .5f ? .55f : .42f);
    static Rid Buf(int bytes) => Rd.D.StorageBufferCreate((uint)bytes);

    Rid Layered(RenderingDevice.DataFormat f)
    {
        using var t = new RDTextureFormat { Width = (uint)_size, Height = (uint)_size, Depth = 1, ArrayLayers = Lv, TextureType = RenderingDevice.TextureType.Type2DArray, Format = f, Mipmaps = 1, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.ColorAttachmentBit | RenderingDevice.TextureUsageBits.CanCopyToBit | RenderingDevice.TextureUsageBits.CanCopyFromBit }; using var v = new RDTextureView(); return Rd.D.TextureCreate(t, v);
    }
    public void Load(SeaStage s)
    {
        foreach (var p in s.Parts) if (p.GetType().Name == "SeaFx") _fx = true; var D = Rd.D; _ta = Layered(RenderingDevice.DataFormat.R16G16B16A16Sfloat); _tb = Layered(RenderingDevice.DataFormat.R8G8B8A8Unorm); D.TextureClear(_ta, new Color(0, 0, 0, 0), 0, 1, 0, Lv); D.TextureClear(_tb, new Color(0, 0, 0, 1), 0, 1, 0, Lv);
        for (int i = 0; i < Lv; i++) { using var v = new RDTextureView(); _la[i] = D.TextureCreateSharedFromSlice(v, _ta, (uint)i, 0); _lb[i] = D.TextureCreateSharedFromSlice(v, _tb, (uint)i, 0); _fb[i] = D.FramebufferCreate([_la[i], _lb[i]]); }
        _va = RenderingServer.TextureRdCreate(_ta, RenderingServer.TextureLayeredType.Layered2DArray); _vb = RenderingServer.TextureRdCreate(_tb, RenderingServer.TextureLayeredType.Layered2DArray); Kelvin();
        using (var ss = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear, MipFilter = RenderingDevice.SamplerFilter.Linear, RepeatU = RenderingDevice.SamplerRepeatMode.ClampToEdge, RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge }) _smp = D.SamplerCreate(ss);
        _bp = Buf(_n * Pt * 32); _bs = Buf(_n * 64); _segCap = 8192; _bg = Buf(_segCap * 4); _bd = Buf(DecN * 32); _hvCap = 16384; _bh = Buf(_hvCap * 16); D.BufferUpdate(_bp, 0, (uint)(_pt.Length * 32), Rd.B<P8>(_pt)); _decDirty = true;
        (_shT, _pT) = Pipe(0); (_shK, _pK) = Pipe(1); (_shD, _pD) = Pipe(2); (_shH, _pH) = Pipe(3); Sets();
        if (s.Part<SeaWater>() is { } w) { RenderingServer.MaterialSetParam(w.Mat, "wka", _va); RenderingServer.MaterialSetParam(w.Mat, "wkb", _vb); }
    }
    void Sets() { foreach (var u in (Rid[])[_uT, _uK, _uD, _uH]) if (u.IsValid && Rd.D.UniformSetIsValid(u)) Rd.D.FreeRid(u); Rid S(Rid sh) => Rd.Set(sh, Rd.Buf(0, _bp), Rd.Buf(1, _bs), Rd.Buf(2, _bg), Rd.Buf(3, _bd), Rd.Buf(4, _bh), Rd.Smp(5, _smp, _kel)); _uT = S(_shT); _uK = S(_shK); _uD = S(_shD); _uH = S(_shH); }
    (Rid, Rid) Pipe(int mode)
    {
        var D = Rd.D; var sh = Rd.Draw("sea_foam_map", "#define MODE " + mode); using var ras = new RDPipelineRasterizationState(); using var ms = new RDPipelineMultisampleState(); using var ds = new RDPipelineDepthStencilState();
        RDPipelineColorBlendStateAttachment At(RenderingDevice.BlendOperation c, RenderingDevice.BlendOperation a) => new() { EnableBlend = true, SrcColorBlendFactor = RenderingDevice.BlendFactor.One, DstColorBlendFactor = RenderingDevice.BlendFactor.One, SrcAlphaBlendFactor = RenderingDevice.BlendFactor.One, DstAlphaBlendFactor = RenderingDevice.BlendFactor.One, ColorBlendOp = c, AlphaBlendOp = a };
        using var bl = new RDPipelineColorBlendState { Attachments = [At(RenderingDevice.BlendOperation.Add, RenderingDevice.BlendOperation.Maximum), At(RenderingDevice.BlendOperation.Maximum, RenderingDevice.BlendOperation.Minimum)] };
        var p = D.RenderPipelineCreate(sh, D.FramebufferGetFormat(_fb[0]), -1, RenderingDevice.RenderPrimitive.Triangles, ras, ms, ds, bl); if (!p.IsValid) throw new Exception("尾迹的画法建不出来"); return (sh, p);
    }
    void Kelvin()
    {
        var D = Rd.D; const int W = 1024, H = 384, M = 6; using (var t = new RDTextureFormat { Width = W, Height = H, Depth = 1, ArrayLayers = 4, TextureType = RenderingDevice.TextureType.Type2DArray, Format = RenderingDevice.DataFormat.R16G16B16A16Sfloat, Mipmaps = M, UsageBits = Rd.Use }) using (var v = new RDTextureView()) _kel = D.TextureCreate(t, v);
        var sh = Rd.Compute("sea_foam_kelvin"); var p = D.ComputePipelineCreate(sh); var kill = new List<Rid>(); for (int m = 0; m < M; m++) { using var v = new RDTextureView(); var im = D.TextureCreateSharedFromSlice(v, _kel, 0, (uint)m, 1, RenderingDevice.TextureSliceType.Slice2DArray); var u = Rd.Set(sh, Rd.Img(0, im)); Span<float> pc = [12, 4.6f, m, 0, .025f, .055f, .11f, .22f]; var l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, p); D.ComputeListBindUniformSet(l, u, 0); D.ComputeListSetPushConstant(l, Rd.B<float>(pc), 32); D.ComputeListDispatch(l, (uint)(((W >> m) + 7) / 8), (uint)(((H >> m) + 7) / 8), 4); D.ComputeListEnd(); kill.Add(u); kill.Add(im); }
        foreach (var r in kill) D.FreeRid(r); D.FreeRid(p); D.FreeRid(sh);
    }

    // 往水面上添一摊：r 半径，k 多浓，life 留多久（画面秒）。kind 0 水花（带一圈圈浪）1 浮油 2 冒上来的气泡。特效那一组也可以调
    public void Patch(Vector3 p, float r, float k, float life, int kind = 0, float delay = 0) { ref var d = ref _dec[_dh]; _dh = (_dh + 1) % DecN; d = new Dec { X = p.X, Z = p.Z, R = r, T = _clock + delay, K = k, Life = life, Kind = kind }; _decDirty = true; }
    float _clock; bool _fx; // 特效那一组画着沫和鱼雷的气泡线时，这里只画水花外面的一圈圈浪，免得画两遍
    void Ripple(Vector3 p, float r, float k, float life, float delay = 0) => Patch(p, r, k, life, _fx ? 3 : 0, delay);

    void Lay(SeaStage s, int i, Vector3 o, float dir, float v, float k, float w, float gap, float t)
    {
        ref var q = ref _tr[i]; int b = i * Pt; float dx = o.X - q.Lx, dz = o.Z - q.Lz, d = MathF.Sqrt(dx * dx + dz * dz); if (q.On && d > 400 + MathF.Abs(v) * 30) q.On = false; float fx = MathF.Sin(dir), fz = MathF.Cos(dir);
        if (!q.On) { q.Lx = o.X; q.Lz = o.Z; q.On = true; Put(0, 0); return; }
        ref var last = ref _pt[b + (q.Head + Ring - 1) % Ring]; float turn = 1 - (last.Dx * fx + last.Dz * fz); if (d > gap || d > gap * .22f && turn > .006f) { q.Odo += d; q.Lx = o.X; q.Lz = o.Z; Put(k, w); d = 0; }
        ref var h = ref _pt[b + 126]; h = new P8 { X = o.X, Z = o.Z, Dx = fx, Dz = fz, S = q.Odo + d, T = t, K = k, W = w }; float L = _sh[i].L * .5f; _pt[b + 127] = h with { X = o.X + fx * L, Z = o.Z + fz * L, S = q.Odo + d + L }; _dirty[i] = true;
        void Put(float kk, float ww) { ref var z = ref _tr[i]; _pt[b + z.Head] = new P8 { X = o.X, Z = o.Z, Dx = fx, Dz = fz, S = z.Odo, T = t, K = kk, W = ww }; z.Head = (z.Head + 1) % Ring; z.N = Math.Min(z.N + 1, Ring); }
    }

    public void Frame(SeaStage s)
    {
        _clock = s.Clock; float dt = _lastT < 0 ? 0 : Math.Clamp(s.T - _lastT, 0, 3); _lastT = s.T; int ns = s.Ships.Length;
        for (int i = 0; i < ns; i++)
        {
            ref var b = ref s.B.S[i]; ref var q = ref _tr[i]; ref var h = ref _sh[i]; bool on = s.Seen[i] && b.S is not (SState.Sunk or SState.Fled); if (!on) { q.On = false; h.K = 0; continue; }
            float v = MathF.Abs(b.V); if (q.Vk <= 0) q.Vk = v; q.Vk += (v - q.Vk) * (1 - MathF.Exp(-dt / 9)); float dir = MathF.Atan2(s.At[i].Basis.Z.X, s.At[i].Basis.Z.Z), k = Str(s, i); if (b.S == SState.Sinking) k *= .3f; Lay(s, i, s.At[i].Origin, dir, b.V, k, Width(i), Math.Clamp(h.L * .32f, 5, 46), s.T);
            float V2 = q.Vk * q.Vk / 9.81f, F = q.Vk / MathF.Sqrt(9.81f * MathF.Max(1, h.B * .35f)), al = Math.Clamp(1.9f * h.B / h.L, .08f, .7f); h.S = _pt[i * Pt + 126].S; h.V = q.Vk; h.La = MathF.Max(.5f, MathF.Tau * V2); h.H = MathF.Min(MathF.Min(V2 * 2.2f / (1 + F) * al, V2 * .5f), h.B * .32f) * .55f; h.K = b.V < 0 ? 0 : 1 - M0.Ss(0, 10, b.Depth); h.Kind = 0;
            float fat = h.B * .13f / h.La; h.Fat = Math.Clamp(MathF.Log2(MathF.Max(fat, .02f) / .025f) * .95f, 0, 3); h.Fat = MathF.Round(h.Fat); float w = MathF.Abs(b.Turn); h.Turn = w > .0015f ? MathF.Max(h.B, v / w) : 1e5f;
            if (!_fx && (b.S == SState.Sinking || b.Flood > .3f && b.Sink > .2f)) { ref float t = ref _bub[i & 511]; t -= s.Dt; if (t <= 0 && !s.Paused) { t = .5f + _r.F(); var p = s.At[i] * new Vector3((_r.F() - .5f) * h.B, 0, (_r.F() - .5f) * h.L); Patch(p, 2 + h.B * .25f * _r.F(), .8f, 14, 2); } }
        }
        if (!_fx) Torps(s); Splashes(s); Draw(s);
    }
    // 鱼雷的气泡线：看得见的才画，跑完了线还留着慢慢散
    void Torps(SeaStage s)
    {
        int me = 1 << s.TeamOf(s.Me), ns = s.Ships.Length; _gone.Clear(); foreach (var (id, i) in _torp) if (s.B.Torps.Find(id) < 0) { _tr[i].On = false; ref var l = ref _pt[i * Pt + (_tr[i].Head + Ring - 1) % Ring]; if (s.T - l.T > 170) _gone.Add(id); } foreach (int id in _gone) { _tr[_torp[id]] = new Seg0 { Id = -1 }; _torp.Remove(id); }
        for (int k = 0; k < s.B.Torps.N; k++)
        {
            ref var p = ref s.B.Torps[k]; if (p.Dead || !p.Wake || !s.SeeAll && (p.Seen & me) == 0 && !s.Mate(p.Fac)) { if (_torp.TryGetValue(p.Id, out int j)) _tr[j].On = false; continue; }
            if (!_torp.TryGetValue(p.Id, out int i)) { i = -1; for (int j = ns; j < _n; j++) if (_tr[j].Id < 0) { i = j; break; } if (i < 0) continue; _torp[p.Id] = i; _tr[i] = new Seg0 { Id = p.Id }; _sh[i] = new Ship { L = 6, B = .5f, Life = 75, Prop = 1, Kind = 1, La = 1, Turn = 1e5f }; }
            int a = s.A.Torps.Find(p.Id); var o = SeaStage.G(p.P); if (a >= 0) o = SeaStage.G(s.A.Torps[a].P).Lerp(o, s.Al); Lay(s, i, o, p.Dir, p.Speed, .95f, .55f, MathF.Max(9, p.Speed * 1.4f), s.T); _sh[i].S = _pt[i * Pt + 126].S; _sh[i].V = p.Speed;
        }
    }
    void Splashes(SeaStage s)
    {
        foreach (var e in s.Events)
        {
            if (e.T is not (EvT.Splash or EvT.UnderBoom or EvT.ChargeBlow or EvT.MineBlow or EvT.TorpHit or EvT.Bomb or EvT.Ditch or EvT.PlaneLost or EvT.Sunk or EvT.Boom) || !s.Show(e)) continue; var p = s.Where(e); float w = MathF.Max(.5f, e.F);
            switch (e.T)
            {
                case EvT.Splash: Ripple(p, Math.Clamp(.42f * MathF.Pow(w, .46f), .5f, 16), .95f, Math.Clamp(5 + MathF.Pow(w, .4f) * 1.6f, 6, 40), .5f); break;
                case EvT.Bomb: Ripple(p, Math.Clamp(1.3f * MathF.Pow(w, .42f), 3, 22), 1, 30, .6f); break;
                case EvT.UnderBoom or EvT.ChargeBlow or EvT.MineBlow or EvT.TorpHit: Ripple(p, Math.Clamp(3.2f * MathF.Pow(w, 1 / 3f), 3, 34) / (1 + e.G * .008f * (e.T is EvT.ChargeBlow or EvT.UnderBoom ? 1 : 0)), 1, 55, .4f); break;
                case EvT.Boom: if (p.Y < 4) Ripple(p, Math.Clamp(1.6f * MathF.Pow(w, 1 / 3f), 1, 12), .6f, 14); break;
                case EvT.Ditch or EvT.PlaneLost: if (p.Y < 6) { Ripple(p, 9, 1, 30); Patch(p, 16, .8f, 240, 1); } break;
                case EvT.Sunk: if ((uint)e.A < (uint)s.Ships.Length) { var h = s.Ships[e.A].H; var o = s.At[e.A].Origin; Ripple(o, h.L * .42f, .12f, 70); Patch(o, h.L * .8f, .95f, _sh[e.A].Prop > .5f ? 900 : 120, 1); } break;
            }
        }
    }

    void Draw(SeaStage s)
    {
        var D = Rd.D; int ns = 0, nk = 0; float T = s.T; var eye = s.Eye; int nsh = s.Ships.Length; for (int i = 0; i < _n; i++) if (_dirty[i]) { D.BufferUpdate(_bp, (uint)(i * Pt * 32), Pt * 32, Rd.B<P8>(_pt.AsSpan(i * Pt, Pt))); _dirty[i] = false; }
        // 各层的中心：朝镜头看的方向挪，近处那层套在看的地方
        var f = -s.Cam.GlobalBasis.Z; float fl = MathF.Sqrt(f.X * f.X + f.Z * f.Z), gd = f.Y < -.02f ? MathF.Abs(eye.Y) / -f.Y * fl : 1e5f; var fd = fl > .01f ? new Vector2(f.X / fl, f.Z / fl) : Vector2.Zero; _beat++; _warm++; for (int l = 0; l < Lv; l++) { _skip[l] = _warm > 8 && (l == 2 && (_beat & 1) != 0 || l == 3 && (_beat & 3) != 2) && MathF.Abs(_cen[l].X - eye.X) + MathF.Abs(_cen[l].Y - eye.Z) < Half[l]; if (_skip[l]) continue; float h = Half[l], px = 2 * h / _size, off = MathF.Min(gd, h * .72f); _cen[l] = new(MathF.Round((eye.X + fd.X * off) / px) * px, MathF.Round((eye.Z + fd.Y * off) / px) * px, h, px); }
        // 看得着的段：尾迹带子在前，船行波在后
        int total = 0; for (int i = 0; i < _n; i++) total += _tr[i].N + 2; if (_seg.Length < total * 2) _seg = new uint[total * 2]; float reach = Half[Lv - 1] * 1.8f;
        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 1) nk = ns; for (int i = 0; i < _n; i++)
            {
                ref var q = ref _tr[i]; if (q.N < 1) continue; ref var h = ref _sh[i]; if (pass == 1 && (h.K <= 0 || h.V < .9f || !q.On || i >= nsh)) continue; int b = i * Pt; float life = h.Life * 2.6f, far = pass == 1 ? h.La * 12.2f + h.L : 1e9f, head = _pt[b + 126].S; ref var o = ref _pt[b + (q.Head + Ring - 1) % Ring]; if (MathF.Abs(o.X - eye.X) > reach + 8000 || MathF.Abs(o.Z - eye.Z) > reach + 8000) continue;
                int prev = -1; for (int k = 0; k < q.N; k++) { int j = (q.Head + Ring - q.N + k) % Ring; ref var p = ref _pt[b + j]; if (T - p.T > life || pass == 1 && head - p.S > far) { prev = -1; continue; } if (prev >= 0 && p.K > 0 && _pt[b + prev].S < p.S) _seg[ns++] = (uint)(i << 16 | prev << 8 | j); prev = j; }
                if (q.On && prev >= 0) { _seg[ns++] = (uint)(i << 16 | prev << 8 | 126); if (pass == 1) _seg[ns++] = (uint)(i << 16 | 126 << 8 | 127); }
            }
        }
        Hulls(s); bool redo = false; if (ns > _segCap) { D.FreeRid(_bg); _segCap = ns * 2; _bg = Buf(_segCap * 4); redo = true; } if (_hn * 2 > _hvCap) { D.FreeRid(_bh); _hvCap = _hn * 4; _bh = Buf(_hvCap * 16); redo = true; } if (redo) Sets();
        D.BufferUpdate(_bs, 0, (uint)(_n * 64), Rd.B<Ship>(_sh)); if (ns > 0) D.BufferUpdate(_bg, 0, (uint)(ns * 4), Rd.B<uint>(_seg.AsSpan(0, ns))); if (_hn > 0) D.BufferUpdate(_bh, 0, (uint)(_hn * 32), Rd.B<Vector4>(_hv.AsSpan(0, _hn * 2))); if (_decDirty) { D.BufferUpdate(_bd, 0, DecN * 32, Rd.B<Dec>(_dec)); _decDirty = false; }
        bool dec = false; foreach (ref var d in _dec.AsSpan()) if (_clock - d.T < d.Life * 3) { dec = true; break; } Span<float> pc = stackalloc float[8]; Color[] clear = _clr;
        for (int l = 0; l < Lv; l++)
        {
            if (_skip[l]) continue; pc[0] = _cen[l].X; pc[1] = _cen[l].Y; pc[2] = _cen[l].Z; pc[3] = _cen[l].W; pc[4] = T; pc[5] = _clock; pc[6] = 0; pc[7] = 0; long dl = D.DrawListBegin(_fb[l], RenderingDevice.DrawFlags.ClearAll, clear, 1, 0);
            void Go(Rid pipe, Rid set, int first, int inst, int verts, Span<float> c) { c[6] = first; D.DrawListBindRenderPipeline(dl, pipe); D.DrawListBindUniformSet(dl, set, 0); D.DrawListSetPushConstant(dl, Rd.B<float>(c), 32); D.DrawListDraw(dl, false, (uint)inst, (uint)verts); }
            if (nk > 0) Go(_pT, _uT, 0, nk, 6, pc); if (ns > nk) Go(_pK, _uK, nk, ns - nk, 6, pc); if (dec && l < 3) Go(_pD, _uD, 0, DecN, 6, pc); if (_hn > 0 && l < 3) Go(_pH, _uH, 0, 1, _hn, pc); D.DrawListEnd();
        }
        if (s.Part<SeaWater>() is { } w) { var c = new Vector4[5]; for (int l = 0; l < Lv; l++) c[l] = new(_cen[l].X - s.Mid.X, _cen[l].Y - s.Mid.Y, _cen[l].Z, 0); c[4] = new(0, 0, 1e-3f, 0); RenderingServer.MaterialSetParam(w.Mat, "wkc", c); RenderingServer.MaterialSetParam(w.Mat, "wkon", 1f); }
    }
    // 查错：各层里有没有坏数，最大的坡
    public int Points => Sum(); int Sum() { int n = 0; for (int i = 0; i < _n; i++) n += _tr[i].N; return n; } // 记着的路一共几个点；看不见的船有没有还在记（自检用）
    public int Leaks(SeaStage s) { int n = 0; for (int i = 0; i < s.Ships.Length; i++) if (!s.Seen[i] && (_tr[i].On || _sh[i].K > 0)) n++; return n; }
    public int Bad() { int bad = 0; for (int l = 0; l < Lv; l++) { var b = MemoryMarshal.Cast<byte, System.Half>(Rd.D.TextureGetData(_ta, (uint)l)); for (int i = 0; i < b.Length; i++) if (!System.Half.IsFinite(b[i])) bad++; } return bad; }
    // 坏数在哪：第几层、什么位置、离哪条船多远
    public string Where(SeaStage s) { for (int l = 0; l < Lv; l++) { var b = MemoryMarshal.Cast<byte, System.Half>(Rd.D.TextureGetData(_ta, (uint)l)); for (int i = 0; i < b.Length; i += 4) for (int c = 0; c < 4; c++) if (!System.Half.IsFinite(b[i + c])) { int px = i / 4 % _size, py = i / 4 / _size; float x = _cen[l].X + ((px + .5f) / _size * 2 - 1) * _cen[l].Z, z = _cen[l].Y + ((py + .5f) / _size * 2 - 1) * _cen[l].Z; int best = -1; float bd = 1e9f; for (int k = 0; k < s.Ships.Length; k++) { float dx = s.At[k].Origin.X - x, dz = s.At[k].Origin.Z - z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < bd) { bd = d; best = k; } } var q = s.At[best].AffineInverse() * new Vector3(x, 0, z); ref var h = ref _sh[best]; string dec = ""; foreach (var t in _dec) if (_clock - t.T < t.Life * 3 && MathF.Abs(t.X - x) + MathF.Abs(t.Z - z) < t.R * 12 + 40) dec += $"[摊 r{t.R} k{t.K} 龄{_clock - t.T:F2} 命{t.Life} 类{t.Kind} 差{x - t.X:F2},{z - t.Z:F2}]"; return $"第 {l} 层 ({px},{py}) 通道 {c} 值 {b[i]} {b[i + 1]} {b[i + 2]} {b[i + 3]}，最近的船 {best} {s.Ships[best].T.Key} 船坐标 {q}，V {h.V} La {h.La} H {h.H} K {h.K} Turn {h.Turn} Fat {h.Fat} 状态 {s.B.S[best].S} {dec}"; } } return "没有坏数"; }
    public string Check(){ var D = Rd.D; var o = ""; for (int l = 0; l < Lv; l++) { var b = MemoryMarshal.Cast<byte, System.Half>(D.TextureGetData(_ta, (uint)l)); int bad = 0; float mx = 0, my = 0; int bx = 0; float mz = 0; for (int i = 0; i < b.Length; i += 4) { if (!System.Half.IsFinite(b[i])) bx++; for (int c = 0; c < 4; c++) if (!System.Half.IsFinite(b[i + c])) bad++; mx = MathF.Max(mx, MathF.Abs((float)b[i])); my = MathF.Max(my, MathF.Abs((float)b[i + 2])); mz = MathF.Max(mz, MathF.Abs((float)b[i + 1])); } o += $"[{l}] 坏 {bad} {bx} 坡 {mx:F2} 高 {my:F2} 竖 {mz:F2} "; } for (int l = 0; l < 4; l++) { var b = MemoryMarshal.Cast<byte, System.Half>(D.TextureGetData(_kel, (uint)l)); int bad = 0; float mx = 0; for (int i = 0; i < b.Length; i++) { if (!System.Half.IsFinite(b[i])) bad++; else mx = MathF.Max(mx, MathF.Abs((float)b[i])); } o += $"花样{l} 坏 {bad} 最大 {mx:F1} 长 {b.Length} "; } return o; }
    static readonly Color[] _clr = [new(0, 0, 0, 0), new(0, 0, 0, 1)];

    // 船壳四周一圈：水线在哪、船里面、船首的浪。水面跟着浪走，船歪了水线也歪
    void Hulls(SeaStage s)
    {
        _hn = 0; const int M = 21; Span<Vector4> a = stackalloc Vector4[M * 2 * 4]; Span<Vector4> c = stackalloc Vector4[M * 2 * 4]; // 每站每舷四点：中线、船壳、外两圈
        for (int i = 0; i < s.Ships.Length; i++)
        {
            ref var b = ref s.B.S[i]; if (!s.Seen[i] || b.S is SState.Sunk or SState.Fled || b.Depth > 14) continue; var t = s.At[i]; float ex = t.Origin.X - s.Eye.X, ez = t.Origin.Z - s.Eye.Z, dist = MathF.Sqrt(ex * ex + ez * ez + s.Eye.Y * s.Eye.Y); if (dist > 5200) continue; var h = s.Ships[i].H; ref var q = ref _sh[i]; int m = dist < 900 ? M : 9; bool fine = dist < 1500; float wide = MathF.Max(3, h.B * .75f), V = q.V, foam = M0.Ss(.7f, 9, V) * q.K * (b.V < 0 ? .4f : 1), H = q.H * q.K; var bx = t.Basis;
            for (int k = 0; k < m; k++)
            {
                float u = k / (m - 1f), z = (u - .5f) * h.L * .998f; var ax = t * new Vector3(0, 0, z); float wy = fine ? s.WaterY(ax.X, ax.Z) : 0, up = MathF.Max(.3f, bx.Y.Y);
                for (int sd = 0; sd < 2; sd++)
                {
                    float g = sd == 0 ? 1 : -1, y = (wy - ax.Y) / up, half = 0; for (int it = 0; it < 2; it++) { float hy = Math.Clamp(y, -h.Dr, h.Dep - h.Dr); half = h.HalfAt(z, hy) * M0.Ss(h.Dep - h.Dr + .15f, h.Dep - h.Dr - .10f, y) * M0.Ss(-h.Dr - .1f, -h.Dr + .3f, y); y = (wy - ax.Y - bx.X.Y * g * half) / up; }
                    if (b.Broken) half = 0; int o = (k * 2 + sd) * 4; var p1 = t * new Vector3(g * half, y, z); var nx = bx.X * g; float nl = MathF.Sqrt(nx.X * nx.X + nx.Z * nx.Z) + 1e-4f, ox = nx.X / nl, oz = nx.Z / nl; float tt = u * 2 - 1; var ctr = t * new Vector3(0, y, z); Vector4 e = new(H, foam, h.B, 0); float fw = k == m - 1 ? .15f : 0, bk = k == 0 ? -MathF.Max(1, h.L * .10f / wide) : 0, ta = k == 0 ? -1.22f : tt; var zx = bx.Z; // 船尾那一圈往后拖一截，淡进尾流里；船头只多出一点点
                    a[o] = new(ctr.X, ctr.Z, -half, tt); a[o + 1] = new(p1.X, p1.Z, 0, tt); a[o + 2] = new(p1.X + ox * 1.2f + zx.X * (fw + bk), p1.Z + oz * 1.2f + zx.Z * (fw + bk), 1.2f, tt - (tt - ta) * .2f); a[o + 3] = new(p1.X + (ox + zx.X * (fw + bk)) * wide, p1.Z + (oz + zx.Z * (fw + bk)) * wide, wide, ta); for (int r = 0; r < 4; r++) c[o + r] = e;
                }
            }
            if (_hv.Length < (_hn + m * 36 + 72) * 2) Array.Resize(ref _hv, _hv.Length * 2 + m * 80);
            for (int k = 0; k + 1 < m; k++) for (int sd = 0; sd < 2; sd++) for (int r = 0; r < 3; r++) { int p = (k * 2 + sd) * 4 + r, n = p + 8; V6(a, c, p, p + 1, n, n + 1); }
            for (int e = 0; e < 2; e++) { int k = e == 0 ? 0 : m - 1; for (int r = 0; r < 3; r++) { int p = k * 8 + r; V6(a, c, p, p + 1, p + 4, p + 5); } } // 首尾两头接上左右两舷
        }
    }
    void V6(Span<Vector4> a, Span<Vector4> c, int p0, int p1, int p2, int p3) { void A(Span<Vector4> a, Span<Vector4> c, int i) { _hv[_hn * 2] = a[i]; _hv[_hn * 2 + 1] = c[i]; _hn++; } A(a, c, p0); A(a, c, p1); A(a, c, p2); A(a, c, p2); A(a, c, p1); A(a, c, p3); }

    public void Unload(SeaStage s)
    {
        if (s.Part<SeaWater>() is { } w && w.Mat.IsValid) RenderingServer.MaterialSetParam(w.Mat, "wkon", 0f); Rd.FreeRs(ref _va); Rd.FreeRs(ref _vb); foreach (var u in (Rid[])[_uT, _uK, _uD, _uH]) if (u.IsValid && Rd.D.UniformSetIsValid(u)) Rd.D.FreeRid(u); _uT = _uK = _uD = _uH = default;
        Rd.Free(ref _pT); Rd.Free(ref _pK); Rd.Free(ref _pD); Rd.Free(ref _pH); Rd.Free(ref _shT); Rd.Free(ref _shK); Rd.Free(ref _shD); Rd.Free(ref _shH); Rd.Free(ref _bp); Rd.Free(ref _bs); Rd.Free(ref _bg); Rd.Free(ref _bd); Rd.Free(ref _bh); Rd.Free(ref _smp); Rd.Free(ref _kel); for (int i = 0; i < Lv; i++) { Rd.Free(ref _fb[i]); Rd.Free(ref _la[i]); Rd.Free(ref _lb[i]); } Rd.Free(ref _ta); Rd.Free(ref _tb);
    }
}
