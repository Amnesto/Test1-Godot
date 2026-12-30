using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 战场上留下的痕迹：踩踏、翻土、血、焦痕。攒一帧，一次画进 Worn 贴图
public sealed partial class TerrainPart
{
    const int Cap = 2048; readonly float[] _st = new float[Cap * 8]; int _nst, _tick, _dx0, _dy0, _dx1 = -1, _dy1; Rid _stBuf, _stSet, _stPipe, _stSh, _stFb; byte[] _gone; Vector3[] _veh = [];

    // 在地上留一块痕迹。strength 0..1，重复画会加深；边缘由着色器用噪声打碎
    public void Stain(Vector3 pos, float radius, Mark kind, float strength)
    {
        if (!_stBuf.IsValid || strength <= 0 || Math.Abs(pos.X) > 699 || Math.Abs(pos.Z) > 699) return; if (_nst == Cap) Flush(); float px = 1400f / _ws; radius = MathF.Max(radius, px * 1.3f); int o = _nst++ * 8; _st[o] = pos.X; _st[o + 1] = pos.Z; _st[o + 2] = radius; _st[o + 3] = 0; _st[o + 4] = _st[o + 5] = _st[o + 6] = _st[o + 7] = 0; _st[o + 4 + (int)kind] = strength;
        int a = (int)((pos.X - radius + 700) / px) - 1, b = (int)((pos.Z - radius + 700) / px) - 1, c = (int)((pos.X + radius + 700) / px) + 2, d = (int)((pos.Z + radius + 700) / px) + 2; if (_dx1 < 0) { _dx0 = a; _dy0 = b; _dx1 = c; _dy1 = d; } else { _dx0 = Math.Min(_dx0, a); _dy0 = Math.Min(_dy0, b); _dx1 = Math.Max(_dx1, c); _dy1 = Math.Max(_dy1, d); }
    }
    // 踩踏
    public void Wear(Vector3 pos, float radius, float strength) => Stain(pos, radius, Mark.Trample, strength);
    // 从 a 到 b 压出一条印子，宽 w 米
    public void Track(Vector3 a, Vector3 b, float w, float strength) { float l = a.DistanceTo(b); int n = Math.Clamp((int)(l / MathF.Max(w * .6f, .3f)) + 1, 1, 64); for (int i = 0; i < n; i++) Stain(a.Lerp(b, (i + .5f) / n), w * .75f, Mark.Trample, strength); }

    void Stamps()
    {
        var D = Rd.D; int m = Rd.Mips(_ws); _tr = Rd.Tex(_ws, _ws, RenderingDevice.DataFormat.R8G8B8A8Unorm, m, true); D.TextureClear(_tr, new Color(0, 0, 0, 0), 0, (uint)m, 0, 1); _mTr = new MipChain(_tr, _ws, m); _stFb = D.FramebufferCreate([_mTr.Top]); _stSh = Rd.Draw("ground_paint", "#define STAMP"); _stPipe = Raster(_stSh, D.FramebufferGetFormat(_stFb), RenderingDevice.BlendOperation.Add, true, RenderingDevice.RenderPrimitive.TriangleStrips); _stBuf = D.StorageBufferCreate(Cap * 32); _stSet = Rd.Set(_stSh, Rd.Buf(0, _stBuf)); _nst = 0; _dx1 = -1; _gone = null; _veh = [];
    }
    void FreeStamps() { Rd.Free(ref _stSet); Rd.Free(ref _stBuf); Rd.Free(ref _stPipe); Rd.Free(ref _stFb); Rd.Free(ref _stSh); _mTr?.Free(); _mTr = null; }
    void Flush()
    {
        if (_nst == 0) return; var D = Rd.D; D.BufferUpdate(_stBuf, 0, (uint)_nst * 32, Rd.B<float>(_st.AsSpan(0, _nst * 8))); ReadOnlySpan<float> q = [1 / 700f, 0, 0, 0]; long l = D.DrawListBegin(_stFb, RenderingDevice.DrawFlags.DefaultAll, ReadOnlySpan<Color>.Empty, 1f, 0u, (Rect2?)null, 0u); D.DrawListBindRenderPipeline(l, _stPipe); D.DrawListBindUniformSet(l, _stSet, 0); D.DrawListSetPushConstant(l, Rd.B(q), 16); D.DrawListDraw(l, false, (uint)_nst, 4); D.DrawListEnd(); _nst = 0;
    }

    // 一件事在地上留下什么
    void Leave(in Ev e)
    {
        var p = Stage.G(e.P); switch (e.T)
        {
            case EvT.Crater: Stain(p, e.F * 1.9f, Mark.Churn, .8f); Stain(p, e.F * 1.1f, Mark.Scorch, .42f); break;
            case EvT.Boom: if (e.C != 1 && e.C != 3) Stain(p, .7f + 1.5f * MathF.Cbrt(MathF.Max(e.F, 0)), Mark.Scorch, .40f); break; // 空炸、水里炸的不熏地
            case EvT.Fire: { var v = Stage.G(e.V); if (v.LengthSquared() > 4) p += v; Stain(p, MathF.Max(.7f, e.F * 1.1f), Mark.Scorch, .35f); break; } // 喷出去的火落在 P+V
            case EvT.HitMan: Stain(p, .28f, Mark.Blood, .30f); break;
        }
    }
    // 画面打开以前留下的：换画质整张拷旧的；预演过的、接着看的照旧事件补一遍（只差脚印）
    void Recall(Stage s)
    {
        if (s.Old?.Part<TerrainPart>() is { } o && o._tr.IsValid && o._ws == _ws) { o.Flush(); Rd.D.TextureCopy(o._tr, _tr, Vector3.Zero, Vector3.Zero, new Vector3(_ws, _ws, 1), 0, 0, 0, 0); _mTr.Run(); _gone = (byte[])o._gone?.Clone(); return; }
        foreach (var e in s.Past) Leave(e); var b = s.B; int n = b.X?.Length ?? 0; _gone = new byte[n]; for (int i = 0; i < n; i++) if (b.Alive[i] == 0 && b.In[i] < 0 && s.T - b.DeadT[i] > .6f) { _gone[i] = 1; Bleed(s, i); }
    }

    void Trace(Stage s)
    {
        foreach (var e in s.Events) { if (e.T == EvT.Crater) Refresh(s, e.P.X, e.P.Z, e.F * 2.3f + 1); Leave(e); }
        var b = s.B; int n = b.X?.Length ?? 0; if (n == 0) { Late(); return; } if (_gone == null || _gone.Length < n) { var g = new byte[n]; _gone?.CopyTo(g, 0); _gone = g; }
        const int Every = 48; for (int i = _tick % Every; i < n; i += Every) // 每个人大约每秒留一次脚印
        {
            if (b.In[i] >= 0) continue; if (b.Alive[i] == 0) { if (_gone[i] == 0 && s.T - b.DeadT[i] > .6f) { _gone[i] = 1; Bleed(s, i); } continue; } if (b.V[i] < .4f || b.Deep[i] > .3f) continue; bool h = b.Mnt[i] is Mount.Horse or Mount.Elephant or Mount.Chariot; Stain(new Vector3(b.X[i], 0, b.Z[i]), h ? .85f : .60f, Mark.Trample, MathF.Min(1, b.V[i] * .4f) * (h ? .085f : .05f));
        }
        if (_veh.Length != b.Vehs.Count) { _veh = new Vector3[b.Vehs.Count]; for (int i = 0; i < _veh.Length; i++) _veh[i] = new Vector3(b.Vehs[i].X, 0, b.Vehs[i].Z); }
        for (int i = 0; i < _veh.Length; i++) { var v = b.Vehs[i]; var p = new Vector3(v.X, 0, v.Z); var d = p - _veh[i]; float q = d.LengthSquared(); if (q < .25f) continue; if (q < 400) { var r = new Vector3(d.Z, 0, -d.X) / MathF.Sqrt(q) * 1.15f; Track(_veh[i] + r, p + r, .55f, .34f); Track(_veh[i] - r, p - r, .55f, .34f); } _veh[i] = p; }
        Late();
    }
    // 倒下的人身下一滩血，旁边溅几点
    void Bleed(Stage s, int i)
    {
        var c = s.B.DeadBy[i]; var p = new Vector3(s.B.X[i], 0, s.B.Z[i]); if (c is Cause.Fire or Cause.Crash) { Stain(p, .7f, Mark.Scorch, .5f); return; } if (c is Cause.None or Cause.Collapse or Cause.Fall) return; uint h = (uint)i * 2654435761u; float F() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h >> 8) / 16777216f; }
        float k = c is Cause.Ball or Cause.Frag or Cause.Blast ? 1.35f : 1; Stain(p + new Vector3(F() - .5f, 0, F() - .5f) * .7f, (.42f + .30f * F()) * k, Mark.Blood, .55f + .35f * F()); for (int q = 0; q < 2; q++) Stain(p + new Vector3(F() - .5f, 0, F() - .5f) * 2.4f * k, .24f + .16f * F(), Mark.Blood, .30f + .3f * F()); Stain(p, .9f, Mark.Trample, .16f);
    }
    // 画进贴图；缩小的几级隔几帧才补一次
    void Late() { _tick++; Flush(); if (_dx1 >= 0 && _tick % 12 == 0) { int a = Math.Clamp(_dx0, 0, _ws - 2), b = Math.Clamp(_dy0, 0, _ws - 2); _mTr.Run(a, b, Math.Clamp(_dx1, a + 1, _ws), Math.Clamp(_dy1, b + 1, _ws)); _dx1 = -1; } }
}