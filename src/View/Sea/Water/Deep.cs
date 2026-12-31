using System;
using System.Runtime.InteropServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 水下：镜头进了水，天上的雾收掉，换成水的颜色和能见度；光柱、海底的光纹、悬浮的颗粒，螺旋桨、鱼雷、炸点、沉船带出来的气泡。浮上来原样还回去
public sealed class SeaDeep : ISeaPart
{
    [StructLayout(LayoutKind.Sequential)] struct Bub { public Vector4 A, B, C, D; }
    const int Pool = 1500; Rid _quad, _bits, _fog, _ray, _bit, _bub, _iFog, _iRay, _iBit; Row16<Bub> _row; readonly Bub[] _b = new Bub[Pool]; int _h; Vector3[] _bp; int[] _bi; Rnd _r = new(77); Vector4 _air; Vector3 _hue; float _clear, _day; public bool On { get; private set; }

    public void Prepare(SeaStage s)
    {
        int n = s.Q.Level switch { 0 => 350, 1 => 700, 2 => 1100, _ => 1700 }; _bp = new Vector3[n * 4]; _bi = new int[n * 6]; for (int i = 0; i < n; i++) { for (int k = 0; k < 4; k++) _bp[i * 4 + k] = new(k & 1, k >> 1, i); int o = i * 4, q = i * 6; _bi[q] = o; _bi[q + 1] = o + 1; _bi[q + 2] = o + 2; _bi[q + 3] = o + 2; _bi[q + 4] = o + 1; _bi[q + 5] = o + 3; }
        // 水色：一半按清水，一半跟着这片海（黄河、长江口是黄绿的，热带是蓝的）
        var t = SeaCoastLook.Water(s); var c = t.Deep * .85f + t.Shoal * .15f; float g = c.Dot(new Vector3(.25f, .55f, .20f)); _hue = (c / g * .125f).Lerp(new Vector3(.012f, .150f, .215f), .45f); _clear = t.Clear; _hue.X *= Mathf.Lerp(1, .42f, M0.Ss(2.5f, 5, t.Clear)); for (int i = 0; i < Pool; i++) _b[i].A.W = -1e6f;
    }
    public void Load(SeaStage s)
    {
        _quad = FxMesh.Quad(1); _bits = FxMesh.Make(_bp, _bi); _bp = null; _bi = null; var big = new Aabb(new Vector3(-1e5f, -1e4f, -1e5f), new Vector3(2e5f, 2e4f, 2e5f));
        Rid Mat(string sh, int pr) { var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Assets.Gd(sh).GetRid()); RenderingServer.MaterialSetRenderPriority(m, pr); return m; } _fog = Mat("sea_deep", -120); _ray = Mat("sea_deep_ray", -90); _bit = Mat("sea_deep_bit", 20); _bub = Mat("sea_deep_bub", 10);
        Rid Ins(Rid mesh, Rid mat) { var i = RenderingServer.InstanceCreate2(mesh, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(i, mat); RenderingServer.InstanceSetIgnoreCulling(i, true); RenderingServer.InstanceSetCustomAabb(i, big); RenderingServer.InstanceGeometrySetCastShadowsSetting(i, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(i, false); return i; } _iFog = Ins(_quad, _fog); _iRay = Ins(_quad, _ray); _iBit = Ins(_bits, _bit);
        _row = new Row16<Bub>(_quad, _bub, s.Scenario, 256, big); RenderingServer.MaterialSetParam(_ray, "steps", s.Q.Level switch { 0 => 10f, 1 => 18f, 2 => 30f, _ => 44f }); var m = s.Any<SeaSky>().Mood; _air = m.Fg; _day = m.SunC.Y;
    }
    public void Frame(SeaStage s)
    {
        bool on = s.Eye.Y < s.WaterY(s.Eye.X, s.Eye.Z); if (on != On) Turn(s, on); if (!on) return;
        var sky = s.Any<SeaSky>().Mood; float dep = MathF.Max(.3f, s.WaterY(s.Eye.X, s.Eye.Z) - s.Eye.Y), l = MathF.Max(sky.Night > .5f ? .17f : .05f, .30f * _day * MathF.Max(.35f, sky.Sun.Y) + .55f * sky.Zen.Y) * MathF.Exp(-dep * .011f), fog = .0078f * MathF.Pow(9 / Math.Clamp(_clear, 2, 12), .55f);
        var col = _hue * l + new Vector3(.003f, .010f, .017f) * MathF.Exp(-dep * .02f); var sr = new Vector3(sky.Sun.X / 1.333f, 0, sky.Sun.Z / 1.333f); sr.Y = MathF.Sqrt(MathF.Max(.1f, 1 - sr.X * sr.X - sr.Z * sr.Z)); Vector4 dw = new(col.X, col.Y, col.Z, fog), dq = new(sr.X, sr.Y, sr.Z, dep);
        foreach (var m in (ReadOnlySpan<Rid>)[_fog, _ray, _bit, _bub]) { RenderingServer.MaterialSetParam(m, "dw", dw); RenderingServer.MaterialSetParam(m, "dq", dq); } s.Part<SeaWater>()?.Below(true, dw, dq, MathF.Exp(-dep * .016f)); RenderingServer.MaterialSetParam(_ray, "amp", (.25f + .75f * sky.Clear) * (1 - sky.Night * .75f) * (sky.Fg.W > .5f ? 1 : .35f));
        if (!s.Paused) Blow(s); _row.N = 0; float now = s.Clock; for (int i = 0; i < Pool; i++) { float k = now - _b[i].A.W; if (k >= 0 && k < _b[i].B.X) _row.Add() = _b[i]; } _row.Flush();
    }
    void Turn(SeaStage s, bool on)
    {
        On = on; foreach (var i in (ReadOnlySpan<Rid>)[_iFog, _iRay, _iBit]) RenderingServer.InstanceSetVisible(i, on); RenderingServer.GlobalShaderParameterSet("g_fg", on ? new Vector4(0, 0, _air.Z, _air.W) : s.Any<SeaSky>()?.Air(s) ?? _air); s.Any<SeaSky>()?.Sky.Falling(!on); if (!on) { s.Part<SeaWater>()?.Below(false, new(.01f, .08f, .1f, .008f), new(0, 1, 0, 5), 1); _row.N = 0; _row.Flush(); }
    }
    void Puff(Vector3 p, float size, float life, float up) { if (p.Y > -.4f) return; ref var b = ref _b[_h]; _h = (_h + 1) % Pool; b.A = new(p.X, p.Y, p.Z, _now); b.B = new(life, size, up, _r.F()); }
    float _now;
    void Blow(SeaStage s)
    {
        _now = s.Clock; float dt = s.Dt; int me = 1 << s.TeamOf(s.Me); int Cnt(float n) { int k = (int)n; return k + (_r.F() < n - k ? 1 : 0); }
        for (int i = 0; i < s.Ships.Length; i++)
        {
            if (!s.Seen[i]) continue; ref var b = ref s.B.S[i]; if (b.S is SState.Fled) continue; var t = s.At[i]; if (t.Origin.DistanceSquaredTo(s.Eye) > 520 * 520) continue; var h = s.Ships[i].H; var T = s.Ships[i].T; float v = MathF.Abs(b.V);
            if (T.Prop is Prop.Steam or Prop.Turbine or Prop.Diesel or Prop.Nuclear && v > .5f && b.S is not (SState.Sunk or SState.Sinking)) for (int n = Cnt(dt * MathF.Min(34, 4 + v * 2.6f) * (b.Depth > 25 ? .35f : 1)); n > 0; n--) Puff(t * new Vector3((h.B > 7 ? _r.F() < .5f ? -1 : 1 : 0) * h.B * .20f + _r.C() * .5f, -h.Dr * .66f + _r.C() * .5f, -h.L * .47f), .22f + _r.F() * .35f, 2 + _r.F() * 3, .25f + _r.F() * .5f);
            else if (T.Prop is Prop.Oar or Prop.OarSail && v > .5f && b.S == SState.Ok) for (int n = Cnt(dt * v * 5); n > 0; n--) Puff(t * new Vector3((_r.F() < .5f ? -1 : 1) * (h.B * .5f + 1.5f + _r.F() * 2), -.5f - _r.F() * .5f, _r.C() * h.L * .36f), .12f + _r.F() * .2f, 1 + _r.F(), .3f); // 桨搅的
            if (b.S == SState.Sinking || b.S == SState.Sunk && b.P.Y > -400) for (int n = Cnt(dt * 60); n > 0; n--) Puff(t * new Vector3(_r.C() * h.B * .4f, (_r.F() - .3f) * h.Dep * .5f, _r.C() * h.L * .42f), .3f + _r.F() * .9f, 3 + _r.F() * 4, 1.3f + _r.F() * 1.5f);
        }
        for (int k = 0; k < s.B.Torps.N; k++) { ref var p = ref s.B.Torps[k]; if (p.Dead || !s.SeeAll && (p.Seen & me) == 0 && !s.Mate(p.Fac)) continue; int a = s.A.Torps.Find(p.Id); var o = SeaStage.G(p.P); if (a >= 0) o = SeaStage.G(s.A.Torps[a].P).Lerp(o, s.Al); if (o.DistanceSquaredTo(s.Eye) > 400 * 400) continue; var f = new Vector3(MathF.Sin(p.Dir), 0, MathF.Cos(p.Dir)); for (int n = Cnt(dt * (p.Wake ? 60 : 14)); n > 0; n--) Puff(o - f * (3.2f + _r.F() * p.Speed * dt) + new Vector3(_r.C(), _r.C(), _r.C()) * .2f, .12f + _r.F() * .16f, 1.6f + _r.F() * 2, .5f + _r.F() * .7f); }
        foreach (var e in s.Events)
        {
            if (e.T is not (EvT.Splash or EvT.UnderBoom or EvT.ChargeBlow or EvT.MineBlow or EvT.TorpHit or EvT.Bomb) || !s.Show(e)) continue; var p = s.Where(e); if (p.DistanceSquaredTo(s.Eye) > 400 * 400) continue; float w = MathF.Max(.5f, e.F), R = Math.Clamp((e.T == EvT.Splash ? .30f : 1.3f) * MathF.Pow(w, .36f), .3f, 14); int n = e.T == EvT.Splash ? Math.Clamp((int)(w * .5f) + 5, 6, 40) : 150; if (e.T == EvT.Splash) p.Y = -.6f;
            for (int i = 0; i < n; i++) { var d = new Vector3(_r.C(), _r.C(), _r.C()); if (e.T == EvT.Splash) d.Y = -_r.F() * 5; Puff(p + d * R, .18f + _r.F() * R * .22f, 1.5f + _r.F() * (3 + R * .4f), .5f + _r.F() * 1.6f); }
        }
    }
    public void Unload(SeaStage s) { if (On) Turn(s, false); _row?.Free(); _row = null; Rd.FreeRs(ref _iFog); Rd.FreeRs(ref _iRay); Rd.FreeRs(ref _iBit); Rd.FreeRs(ref _quad); Rd.FreeRs(ref _bits); Rd.FreeRs(ref _fog); Rd.FreeRs(ref _ray); Rd.FreeRs(ref _bit); Rd.FreeRs(ref _bub); }
}
