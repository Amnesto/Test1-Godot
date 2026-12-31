using System;
using Godot;

namespace Era.View;

// 后期的两步：画透明东西之前算环境遮蔽、乘到画面上；全部画完以后泛光、锐化、调色。引擎自己的色调映射设成线性，只负责转 sRGB 和 SMAA
public sealed partial class SkyPost : CompositorEffect
{
    const int L = 5; bool _ao; int _ns, _w, _h; long _fmt; Rid _near, _lin, _shAo, _shBl, _shMul, _shDn, _shUp, _shFin, _shCp, _pAo, _pBl, _pMul, _pDn, _pUp, _pFin, _pCp, _a, _b, _out, _sAo, _sB0, _sB1, _sMul, _fb, _sFin, _sCp, _zt, _ct; readonly Rid[] _t = new Rid[L], _sDn = new Rid[L], _sUp = new Rid[L]; readonly float[] _p = new float[8];
    public float Strength = .80f, Exposure = 1.26f, Sharp = .16f, Bloom = .16f, Night; public bool On = true, StableDither; // Strength 环境遮蔽乘几成

    // ns 环境遮蔽每个像素取几个点；0 是调色那一步
    public void Init(int ns)
    {
        _ao = ns > 0; _ns = ns; EffectCallbackType = _ao ? EffectCallbackTypeEnum.PreTransparent : EffectCallbackTypeEnum.PostTransparent; AccessResolvedDepth = _ao; _near = Rd.Sampler(false); _lin = Rd.Sampler(true);
        Rid Pipe(Rid s) => Rd.D.ComputePipelineCreate(s);
        if (_ao) { _shAo = Rd.Compute("sky_post", "#define AO " + ns); _pAo = Pipe(_shAo); _shBl = Rd.Compute("sky_post", "#define AOBLUR"); _pBl = Pipe(_shBl); _shMul = Rd.Draw("sky_post", "#define AOMUL"); }
        else { _shDn = Rd.Compute("sky_post", "#define DOWN"); _pDn = Pipe(_shDn); _shUp = Rd.Compute("sky_post", "#define UP"); _pUp = Pipe(_shUp); _shFin = Rd.Compute("sky_post", "#define FIN"); _pFin = Pipe(_shFin); _shCp = Rd.Compute("sky_post", "#define COPY"); _pCp = Pipe(_shCp); }
    }

    // 引用着引擎贴图的那几组参数，窗口大小变了会自动失效
    void DropSets() { foreach (var r in new[] { _sAo, _sB0, _sB1, _sMul, _sFin, _sCp }) if (r.IsValid && Rd.D.UniformSetIsValid(r)) Rd.D.FreeRid(r); foreach (var a in new[] { _sDn, _sUp }) for (int i = 0; i < L; i++) { if (a[i].IsValid && Rd.D.UniformSetIsValid(a[i])) Rd.D.FreeRid(a[i]); a[i] = default; } if (_fb.IsValid && Rd.D.FramebufferIsValid(_fb)) Rd.D.FreeRid(_fb); _sAo = _sB0 = _sB1 = _sMul = _sFin = _sCp = _fb = default; }
    void DropTex() { DropSets(); Rd.Free(ref _a); Rd.Free(ref _b); Rd.Free(ref _out); for (int i = 0; i < L; i++) Rd.Free(ref _t[i]); _w = _h = 0; }
    public void Drop() { DropTex(); foreach (var r in new[] { _pAo, _pBl, _pMul, _pDn, _pUp, _pFin, _pCp, _shAo, _shBl, _shMul, _shDn, _shUp, _shFin, _shCp, _near, _lin }) if (r.IsValid) Rd.D.FreeRid(r); _pAo = _pBl = _pMul = _pDn = _pUp = _pFin = _pCp = _shAo = _shBl = _shMul = _shDn = _shUp = _shFin = _shCp = _near = _lin = default; On = false; }

    public override void _RenderCallback(int type, RenderData data)
    {
        if (!On || data.GetRenderSceneBuffers() is not RenderSceneBuffersRD rb) return; var s = rb.GetInternalSize(); if (s.X < 16 || s.Y < 16) return; if (_ao) Occlude(rb, data.GetRenderSceneData(), s.X, s.Y); else Grade(rb, s.X, s.Y);
    }

    void Occlude(RenderSceneBuffersRD rb, RenderSceneData sd, int w, int h)
    {
        var D = Rd.D; bool ms = rb.GetMsaa3D() != RenderingServer.ViewportMsaa.Disabled; var z = rb.GetDepthLayer(0, false); var c = rb.GetColorLayer(0, ms); int hw = w / 2, hh = h / 2;
        if (w != _w || h != _h || z != _zt || c != _ct || !D.FramebufferIsValid(_fb) || !D.UniformSetIsValid(_sMul))
        {
            DropTex(); _w = w; _h = h; _zt = z; _ct = c; _a = Rd.Tex(hw, hh, RenderingDevice.DataFormat.R16G16Sfloat); _b = Rd.Tex(hw, hh, RenderingDevice.DataFormat.R16G16Sfloat); _sAo = Rd.Set(_shAo, Rd.Smp(0, _near, z), Rd.Img(1, _a)); _sB0 = Rd.Set(_shBl, Rd.Img(0, _a), Rd.Img(1, _b)); _sB1 = Rd.Set(_shBl, Rd.Img(0, _b), Rd.Img(1, _a)); _sMul = Rd.Set(_shMul, Rd.Smp(0, _near, z), Rd.Smp(1, _near, _a));
            _fb = D.FramebufferCreate([c]); long f = D.FramebufferGetFormat(_fb); if (f != _fmt || !_pMul.IsValid)
            {
                _fmt = f; Rd.Free(ref _pMul); using var ra = new RDPipelineRasterizationState(); using var mu = new RDPipelineMultisampleState { SampleCount = D.FramebufferFormatGetTextureSamples(f) }; using var ds = new RDPipelineDepthStencilState(); using var at = new RDPipelineColorBlendStateAttachment { EnableBlend = true, SrcColorBlendFactor = RenderingDevice.BlendFactor.Zero, DstColorBlendFactor = RenderingDevice.BlendFactor.SrcColor, SrcAlphaBlendFactor = RenderingDevice.BlendFactor.Zero, DstAlphaBlendFactor = RenderingDevice.BlendFactor.One, ColorBlendOp = RenderingDevice.BlendOperation.Add, AlphaBlendOp = RenderingDevice.BlendOperation.Add }; using var bl = new RDPipelineColorBlendState { Attachments = [at] };
                _pMul = D.RenderPipelineCreate(_shMul, f, -1, RenderingDevice.RenderPrimitive.Triangles, ra, mu, ds, bl);
            }
        }
        var pr = sd.GetCamProjection(); _p[0] = 1 / pr.X.X; _p[1] = 1 / Math.Abs(pr.Y.Y); _p[2] = Strength; _p[3] = 0; _p[4] = pr.GetZNear(); _p[5] = pr.GetZFar(); _p[6] = _p[7] = 0; var pb = Rd.B<float>(_p); Span<int> d = stackalloc int[4];
        Rd.Run(_pAo, _sAo, hw, hh, 8, pb); d[0] = 1; d[1] = 0; d[2] = d[3] = 0; Rd.Run(_pBl, _sB0, hw, hh, 8, Rd.B<int>(d)); d[0] = 0; d[1] = 1; Rd.Run(_pBl, _sB1, hw, hh, 8, Rd.B<int>(d));
        long l = D.DrawListBegin(_fb, RenderingDevice.DrawFlags.DefaultAll, ReadOnlySpan<Color>.Empty, 1f, 0u, (Rect2?)null, 0u); D.DrawListBindRenderPipeline(l, _pMul); D.DrawListBindUniformSet(l, _sMul, 0); D.DrawListSetPushConstant(l, pb, (uint)pb.Length); D.DrawListDraw(l, false, 1, 3); D.DrawListEnd();
    }

    void Grade(RenderSceneBuffersRD rb, int w, int h)
    {
        var c = rb.GetColorLayer(0, false); int n = 0; for (int i = 0; i < L && Math.Min(w, h) >> i + 1 > 4; i++) n++;
        if (w != _w || h != _h || c != _ct || !Rd.D.UniformSetIsValid(_sFin))
        {
            DropTex(); _w = w; _h = h; _ct = c; const RenderingDevice.DataFormat F = RenderingDevice.DataFormat.R16G16B16A16Sfloat; _out = Rd.Tex(w, h, F); for (int i = 0; i < n; i++) _t[i] = Rd.Tex(w >> i + 1, h >> i + 1, F);
            for (int i = 0; i < n; i++) { _sDn[i] = Rd.Set(_shDn, Rd.Smp(0, _lin, i == 0 ? c : _t[i - 1]), Rd.Img(1, _t[i])); if (i > 0) _sUp[i] = Rd.Set(_shUp, Rd.Smp(0, _lin, _t[i]), Rd.Img(1, _t[i - 1])); }
            _sFin = Rd.Set(_shFin, Rd.Smp(0, _near, c), Rd.Smp(1, _lin, _t[0]), Rd.Img(2, _out)); _sCp = Rd.Set(_shCp, Rd.Img(0, _out), Rd.Img(1, c));
        }
        Array.Clear(_p); for (int i = 0; i < n; i++) { _p[0] = i == 0 ? 1 : 0; Rd.Run(_pDn, _sDn[i], w >> i + 1, h >> i + 1, 8, Rd.B<float>(_p.AsSpan(0, 4))); } for (int i = n - 1; i > 0; i--) Rd.Run(_pUp, _sUp[i], w >> i, h >> i, 8);
        _p[0] = Sharp; _p[1] = Exposure; _p[2] = StableDither ? -1f : Time.GetTicksMsec() % 997; _p[3] = Bloom; _p[4] = Night; Rd.Run(_pFin, _sFin, w, h, 8, Rd.B<float>(_p)); Rd.Run(_pCp, _sCp, w, h, 8);
    }
}