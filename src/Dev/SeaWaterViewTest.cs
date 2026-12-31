using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;
using Rd = Era.View.Rd;

namespace Era.Dev;

// 海、天、海岸、水下、镜头的自检：dev=SeaWaterViewTest [only=高,镜头,看不见,开关,画质,白浪,远处,怪局,海图]，全对最后打印“海面自检通过”。后四项在 SeaWaterViewMore.cs；风都写成节，和海图、参数一样
//   高    把画出来的水面从深度图里读回来，和模拟算的水面高比：船边三十米内差不许过五厘米（离镜头远的地方不许过一个像素），许可千分之五的浪尖例外
//   镜头  俯仰曲线的三个定值；几张图上乱拨镜头几千步，不许进浪、进山、进海底
//   看不见 我方看不见的船没有尾迹、没有水下的声响和气泡
//   开关  反复开关二十次，显存、节点、资源回到原样
//   画质  四档来回换，走过的航迹还在，水面图里没有坏数
public sealed partial class SeaWaterViewTest : IDev
{
    Main _m; IEnumerator<int> _it; int _bad, _good, _wait; float _ms; Rnd _r = new(5); float C() => _r.F() * 2 - 1;
    void Ok(bool b, string t) { if (b) _good++; else _bad++; GD.Print((b ? "对  " : "不对  ") + t); }
    public void Start(Main m) { _m = m; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); m.GetWindow().Size = new Vector2I(1600, 900); _it = Run(m.Arg("only", "高,镜头,看不见,开关,画质,白浪,远处,怪局,海图").Split(',')); }
    public void Frame(double dt)
    {
        if (_ms > 0) { _ms -= (float)dt * 1000; return; } if (_wait-- > 0) return; try { if (_it.MoveNext()) { _wait = _it.Current; if (_wait < 0) { _ms = -_wait; _wait = 0; } return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; }
        GD.Print(_bad == 0 ? $"海面自检通过：{_good} 项" : $"海面自检有 {_bad} 处不对（{_good} 项对）"); _wait = 1 << 30; _m.GetTree().Quit(_bad > 0 ? 1 : 0);
    }
    SeaStage Begin(string sea, string side, string wind, string t, params string[] more)
    {
        _m.Sea?.Close(); _m.Sea = null; foreach (var k in (string[])["sea", "side", "wind", "t", "sky", "hour", "fog", "parts", "q", "ship", "pause", "sep"]) _m.Args.Remove(k); _m.Args["sea"] = sea; _m.Args["side"] = side; if (wind != "") _m.Args["wind"] = wind; _m.Args["t"] = t; foreach (var a in more) { int i = a.IndexOf('='); _m.Args[i < 0 ? a : a[..i]] = i < 0 ? "1" : a[(i + 1)..]; }
        _m.BeginSea(_m.SeaArgs()); return _m.Sea;
    }
    IEnumerator<int> Run(string[] w)
    {
        foreach (var (k, f) in (ReadOnlySpan<(string, Func<IEnumerable<int>>)>)[("高", Heights), ("镜头", Cams), ("看不见", Unseen), ("开关", Again), ("画质", Levels), ("白浪", Caps), ("远处", Far), ("怪局", Odd), ("海图", Maps)]) if (w.Contains(k)) _todo.Add(f);
        foreach (var f in _todo) foreach (int n in f()) yield return n; _m.Sea?.Close(); _m.Sea = null;
    }
    readonly List<Func<IEnumerable<int>>> _todo = [];

    // ---- 水面高 ----
    sealed partial class Probe : CompositorEffect
    {
        public const int Nx = 200, Ny = 112, St = 8; Rid _sh, _p, _smp, _set, _z; public Rid Buf; public int Done;
        public void Init() { EffectCallbackType = EffectCallbackTypeEnum.PostTransparent; AccessResolvedDepth = true; _sh = Rd.Compute("sea_water_probe"); _p = Rd.D.ComputePipelineCreate(_sh); _smp = Rd.Sampler(false); Buf = Rd.D.StorageBufferCreate(Nx * Ny * 4); }
        public override void _RenderCallback(int type, RenderData d) { if (d.GetRenderSceneBuffers() is not RenderSceneBuffersRD rb || !_p.IsValid) return; var z = rb.GetDepthLayer(0, false); if (z != _z || !Rd.D.UniformSetIsValid(_set)) { _z = z; _set = Rd.Set(_sh, Rd.Smp(0, _smp, z), Rd.Buf(1, Buf)); } Span<int> n = [Nx, Ny, St, 0]; Rd.Run(_p, _set, Nx, Ny, 8, Rd.B<int>(n)); Done++; }
        public void Drop() { if (_set.IsValid && Rd.D.UniformSetIsValid(_set)) Rd.D.FreeRid(_set); Rd.Free(ref _p); Rd.Free(ref _sh); Rd.Free(ref _smp); Rd.Free(ref Buf); }
    }
    IEnumerable<int> Heights()
    {
        var pr = new Probe(); pr.Init(); var co = new Compositor { CompositorEffects = [pr] };
        foreach (var (sea, side, wind) in ((string, string, string)[])[("open_0", "xb:w2=xb_kgv*2,xd:w2=xd_z*2", "6"), ("open_0", "xb:w2=xb_kgv*2,xd:w2=xd_z*2", "15"), ("open_0", "xb:w2=xb_kgv*2,xd:w2=xd_z*2", "26"), ("open_2", "xb:w2=xb_kgv*2,xd:w2=xd_z*2", "34"), ("open_2", "xb:w2=xb_kgv*2,xd:w2=xd_z*2", "45"), ("gp_0", "gk:gp,pe:gp", "8"), ("open_0", "fr:nap,gb:nap", "18")])
            foreach (var (dist, pitch) in ((float, float)[])[(60, .12f), (120, .2f), (320, .3f)])
            {
                var s = Begin(sea, side, wind, "30", "pause", "parts=SeaSky,SeaWater,SeaCoast", $"ship=0,{dist},.9,{pitch * 57.3f:F1}"); _m.Cam.Compositor = co; yield return 6;
                var z = MemoryMarshal.Cast<byte, float>(Rd.D.BufferGetData(pr.Buf)).ToArray(); var cam = _m.Cam; float n = cam.Near, f = cam.Far, big = 0; double sum = 0; int cnt = 0; var fw = -cam.GlobalBasis.Z; var at = s.At[0]; var h = s.Ships[0].H; var vs = _m.GetViewport().GetVisibleRect().Size; int over = 0; float pix = 2 * MathF.Tan(Mathf.DegToRad(cam.Fov) * .5f) / 900;
                for (int j = 0; j < Probe.Ny; j++) for (int i = 0; i < Probe.Nx; i++)
                    {
                        float d = z[j * Probe.Nx + i]; if (d <= 0) continue; var px = new Vector2(i * Probe.St + Probe.St / 2 + .5f, j * Probe.St + Probe.St / 2 + .5f) * vs / new Vector2(1600, 900); float vz = n * f / (n + d * (f - n)); var ray = cam.ProjectRayNormal(px); var p = cam.GlobalPosition + ray * (vz / ray.Dot(fw)); var q = at.AffineInverse() * p;
                        float ox = MathF.Max(0, MathF.Abs(q.X) - h.B * .5f), oz = MathF.Max(0, MathF.Abs(q.Z) - h.L * .5f), far = MathF.Sqrt(ox * ox + oz * oz); if (far > 30 || s.Map.Depth(p.X, p.Z) < 3) continue; float e = MathF.Abs(p.Y - s.WaterY(p.X, p.Z)); sum += e; cnt++; if (e > big) big = e; if (e > MathF.Max(.05f, vz * pix)) over++;
                    }
                Ok(cnt > 60 && over * 200 <= cnt, $"水面高 {sea} 风 {wind} 节、浪高 {s.Env.Waves.Hs:F1} 米，镜头 {dist} 米：{cnt} 处，平均差 {sum / Math.Max(1, cnt) * 100:F2} 厘米，最大 {big * 100:F1} 厘米，超过五厘米又超过一个像素的 {over} 处");
            }
        _m.Cam.Compositor = null; co.Dispose(); pr.Drop(); pr.Dispose();
    }

    // ---- 镜头 ----
    IEnumerable<int> Cams()
    {
        float T(float d) => SeaCam.Tilt(d); Ok(MathF.Abs(T(230) - .181f) < .003f && MathF.Abs(T(5200) - .958f) < .006f && MathF.Abs(T(26000) - 1.1f) < .001f, $"俯仰曲线 230 米 {T(230):F3}，5200 米 {T(5200):F3}，26000 米 {T(26000):F3}");
        foreach (var (sea, side, wind) in ((string, string, string)[])[("open_0", "xb:w2,xd:w2", "26"), ("open_2", "xb:w2,xd:w2", "45"), ("w2_2", "xb:w2=xb_jk*3,xd:w2=xd_z*3", "12"), ("ww_3", "wb:ww,wd:ww", "14"), ("dis_8", "jn:dis,mi:dis", "9")])
        {
            SeaStage s; s = Begin(sea, side, wind, "20", "pause"); yield return 3; var rig = s.Rig; var rel = SeaRelief.Of(s.Map); float air = 1e9f, land = 1e9f, wet = 1e9f, bed = 1e9f, jump = 0, slip = 0; int steps = 0; float still = 0; var last = _m.Cam.GlobalPosition; int hold = 0;
            for (int k = 0; k < 6000; k++)
            {
                if (k % 60 == 0) switch (_r.I(9)) { case 0: rig.Focus(_r.I(s.Ships.Length), true); rig.Wheel(-120, new(800, 450)); rig.Wheel(-120, new(800, 450)); break; case 1: rig.Focus(_r.I(s.Ships.Length)); break; case 2: rig.Dive(_r.I(s.Ships.Length)); break; case 3: rig.Rise(); break; case 4: { float R = s.Host.Battle.R; rig.Go(C() * R, C() * R, 30 + 600 * _r.F(), C() * 3, .03f + _r.F()); break; } case 5: rig.Jump(C() * 3000, C() * 3000, 30 + 300 * _r.F(), 0, .02f); hold = 1; break; case 6: rig.Wheel(-120, new(800, 450)); break; case 7: rig.Wheel(120, new(800, 450)); break; default: rig.Unfollow(); break; }
                if (_r.F() < .3f) { float g0 = rig.Under ? 4 : 30; rig.Orbit(C() * 30, C() * g0 - (rig.Under ? .6f : 0)); } if (!rig.Under && _r.F() < .1f) rig.Pan(C() * 40, C() * 40); rig.Step(1 / 30f); var p = _m.Cam.GlobalPosition; float w = s.WaterY(p.X, p.Z), g = rel?.Y(p.X, p.Z) ?? -1000; steps++; if (!float.IsFinite(p.X + p.Y + p.Z)) { air = -1e9f; break; }
                still = rig.Under ? still + 1 : 0; if (!rig.Under && Dry(rig)) { air = MathF.Min(air, p.Y - w); if (g > 0) land = MathF.Min(land, p.Y - g); } else if (still > 30) { wet = MathF.Min(wet, w - p.Y); if (rig.Follow >= 0 && -g > 4) bed = MathF.Min(bed, p.Y - g); }
                if (hold > 0) { hold = 0; last = p; continue; } jump = MathF.Max(jump, 0); slip = MathF.Max(slip, (p - last).Length() / MathF.Max(1, rig.D)); last = p;
            }
            Ok(air > 2.15f && (land > 1.5f || land > 1e8f), $"镜头 {sea}：{steps} 步，离浪最近 {air:F2} 米，离山最近 {(land > 1e8f ? "没到岸上" : land.ToString("F2") + " 米")}"); Ok(wet > .9f && bed > .8f, $"镜头 {sea}：水下离水面最近 {(wet > 1e8f ? "没下水" : wet.ToString("F2"))}，离海底最近 {(bed > 1e8f ? "没碰着" : bed.ToString("F2"))}");
        }
        { // 跟着鱼雷走
            var s = Begin("open_0", "xb:w2=xb_jk*4,xd:w2=xd_z*4", "7", "0", "sep=3000"); int got = -1; for (int k = 0; k < 40 && got < 0; k++) { s.Host.Speed = 10; yield return 20; for (int i = 0; i < s.B.Torps.N; i++) if (!s.B.Torps[i].Dead) { got = s.B.Torps[i].Id; break; } }
            if (got < 0) GD.Print("    这一场没有人放鱼雷，跟鱼雷没试"); else { s.Host.Speed = 1; s.Rig.FollowTorp(got); yield return -1800; Ok(s.Rig.Under && s.Rig.Torp == got && _m.Cam.GlobalPosition.Y < 1, $"跟着鱼雷 {got} 走，镜头高 {_m.Cam.GlobalPosition.Y:F1} 米"); s.Rig.Rise(); yield return -1800; Ok(!s.Rig.Under && s.Rig.Torp < 0 && _m.Cam.GlobalPosition.Y > 2, "从鱼雷旁边出水"); }
        }
    }
    static bool Dry(SeaCam r) => r.Wet <= 0;

    // ---- 看不见的 ----
    IEnumerable<int> Unseen()
    {
        var s = Begin("open_0", "xb:w2,xd:w2", "8", "60", "fog", "sky=Mist", "sep=22000"); yield return 10; int hid = s.Seen.Count(x => !x), leak = 0; for (int k = 0; k < 20; k++) { leak += s.Part<SeaWake>().Leaks(s); yield return 3; } Ok(hid > 0 && leak == 0, $"{hid} 条看不见的船，尾迹漏出 {leak} 次");
    }

    // ---- 反复开关 ----
    IEnumerable<int> Again()
    {
        (double v, double n, double r, double o) First = default, now = default; foreach (var sea in (string[])["w2_2", "open_0"])
        {
            for (int k = 0; k < 20; k++) { Begin(sea, "xb:w2=xb_jk*2,xd:w2=xd_z*2", "8", "20", [.. _m.Args.TryGetValue("cut", out var cut) ? new[] { "parts=" + cut } : []]); yield return 2; _m.Sea.Close(); _m.Sea = null; yield return 3; GC.Collect(); GC.WaitForPendingFinalizers(); yield return 1; now = (RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6, Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount), Performance.GetMonitor(Performance.Monitor.ObjectCount)); if (k == 9) First = now; /* 前几趟引擎自己的池子还会长大一次 */ }
            Ok(now.v - First.v < 6 && now.n - First.n <= 0 && now.r - First.r <= 2 && now.o - First.o <= 8, $"{sea} 开关二十次，后十次：显存 {First.v:F1} → {now.v:F1} MB，节点 {First.n} → {now.n}，资源 {First.r} → {now.r}，对象 {First.o} → {now.o}");
        }
    }

    // ---- 换画质 ----
    IEnumerable<int> Levels()
    {
        var s = Begin("dis_8", "xb:w2=xb_jk*2,xd:w2=xd_z*2", "10", "120"); s.Host.Speed = 4; yield return 120; s.Host.Paused = true; yield return 4;
        foreach (int q in (int[])[1, 0, 3, 2])
        {
            int a = s.Part<SeaWake>().Points; var n = _m.MakeSea(); n.Q.Level = q; n.SeeAll = true; n.Open(s.Host, s); n.Prepare(); n.LoadAll(); n.Follow(s); _m.Sea = null; var rig = s.Rig; s.Close(); s = _m.Sea = n; rig.S = n; n.Rig = rig; n.Lens(); yield return 6; int b = n.Part<SeaWake>().Points, bad = n.Part<SeaWake>().Bad(); Ok(a == b && a > 40 && bad == 0, $"换到第 {q} 档：航迹 {a} → {b} 点，坏数 {bad}");
        }
        s.Host.Paused = false; s.Host.Speed = 10; yield return 200; Ok(s.Part<SeaWake>().Bad() == 0, "换完接着打，水面图里没有坏数");
    }
    public void Close() { }
}
