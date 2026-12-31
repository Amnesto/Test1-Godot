using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 替身画面：真的浪、方块船、最简单的烟和水柱。各部件做好一件换掉一件，全换完就删

// 海面：以镜头脚下为中心的一圈圈网格，越远越稀
public sealed class StubWater : ISeaPart
{
    Rid _mesh, _ins, _mat; Shader _sh;
    // 任何要跟浪走的材质（海面、尾迹、漂浮物）都用这两个填参数，见 shaders/sea_wave.gdshaderinc
    public static void Feed(Rid mat, SeaStage s) { var w = s.Env.Waves; var a = new Vector4[Waves.N]; var d = new Vector4[Waves.N]; for (int i = 0; i < Waves.N; i++) { a[i] = new(w.A[i], w.Kx[i], w.Kz[i], MathF.Tau / w.K[i]); d[i] = new(w.Dx[i], w.Dz[i], w.K[i], 0); } RenderingServer.MaterialSetParam(mat, "wa", a); RenderingServer.MaterialSetParam(mat, "wd", d); RenderingServer.MaterialSetParam(mat, "ws", w.S); }
    public static void Tick(Rid mat, SeaStage s) { RenderingServer.MaterialSetParam(mat, "wp", s.PhEye); RenderingServer.MaterialSetParam(mat, "mid", s.Mid); }
    Vector3[] _p; int[] _ix;
    public void Prepare(SeaStage s)
    {
        int nr = 210, ns = s.Q.Level > 1 ? 224 : 144; float r1 = s.Far * 1.4f, r0 = 1.5f, g = MathF.Pow(r1 / r0, 1f / (nr - 1)); var p = new Vector3[nr * ns + 1]; var ix = new List<int>(); p[^1] = default; for (int i = 0; i < nr; i++) for (int j = 0; j < ns; j++) { float a = (j + (i & 1) * .5f) * MathF.Tau / ns, r = r0 * MathF.Pow(g, i); p[i * ns + j] = new(MathF.Sin(a) * r, 0, MathF.Cos(a) * r); }
        for (int j = 0; j < ns; j++) { ix.Add(p.Length - 1); ix.Add(j); ix.Add((j + 1) % ns); } for (int i = 0; i + 1 < nr; i++) for (int j = 0; j < ns; j++) { int a = i * ns + j, b = i * ns + (j + 1) % ns, c = a + ns, d = b + ns; ix.AddRange([a, c, b, b, c, d]); } _p = p; _ix = [.. ix];
    }
    public void Load(SeaStage s)
    {
        _mesh = FxMesh.Make(_p, _ix); _p = null; _ix = null; _sh = Assets.Gd("sea_stub_water"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); Feed(_mat, s); s.Any<SeaSky>()?.Sky.FeedSky(_mat); RenderingServer.MeshSurfaceSetMaterial(_mesh, 0, _mat);
        _ins = RenderingServer.InstanceCreate2(_mesh, s.Scenario); RenderingServer.InstanceSetIgnoreCulling(_ins, true); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off);
    }
    public void Frame(SeaStage s) => Tick(_mat, s);
    public void Unload(SeaStage s) { Rd.FreeRs(ref _ins); Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); }
}

// 一个方块实例：3×4 矩阵（按行）加颜色
[StructLayout(LayoutKind.Sequential)] public struct Box0
{
    public System.Numerics.Vector4 A, B, C, Col;
    public Box0(in Transform3D t, Vector3 size, Color c, float a = 1) { var b = t.Basis; A = new(b.X.X * size.X, b.Y.X * size.Y, b.Z.X * size.Z, t.Origin.X); B = new(b.X.Y * size.X, b.Y.Y * size.Y, b.Z.Y * size.Z, t.Origin.Y); C = new(b.X.Z * size.X, b.Y.Z * size.Y, b.Z.Z * size.Z, t.Origin.Z); Col = new(c.R, c.G, c.B, a); }
    public static Rid Cube() { var v = new Vector3[24]; var n = new Vector3[24]; var ix = new int[36]; for (int f = 0; f < 6; f++) { int ax = f >> 1; float s = (f & 1) * 2 - 1; Vector3 N = default, U = default, W = default; N[ax] = s; U[(ax + 1) % 3] = 1; W[(ax + 2) % 3] = s; for (int k = 0; k < 4; k++) { v[f * 4 + k] = (N + U * ((k & 1) * 2 - 1) + W * ((k >> 1) * 2 - 1)) * .5f; n[f * 4 + k] = N; } int o = f * 4, q = f * 6; ix[q] = o; ix[q + 1] = o + 2; ix[q + 2] = o + 1; ix[q + 3] = o + 1; ix[q + 4] = o + 2; ix[q + 5] = o + 3; } return FxMesh.Make(v, ix, n: n); }
}

// 船：船壳照半宽表放样，炮、桅、帆、上层零件都是方块。用来核对规则用的几何和正式模型对不对得上（正式模型装上以后 stub=ships 还能叫出来）
public sealed class StubShips : ISeaPart
{
    readonly Dictionary<HullDef, Rid> _hull = []; Rid[] _ins, _mats; bool[] _vis; Rid _cube, _mat; Shader _sh; Row16<Box0> _box; readonly Dictionary<HullDef, (Vector3[], int[], Vector3[])> _raw = [];
    public void Prepare(SeaStage s) { foreach (var q in s.Ships) if (!_raw.ContainsKey(q.H)) _raw[q.H] = Loft(q.H); }
    static (Vector3[], int[], Vector3[]) Loft(HullDef h)
    {
        var P = new List<Vector3>(); var N = new List<Vector3>(); var I = new List<int>(); int nz = HullDef.NZ, ny = HullDef.NY; Vector3 V(int i, int j, int sd) => new(sd * h.Half[i * ny + j], -h.Dr + j / (ny - 1f) * h.Dep, (i / (nz - 1f) - .5f) * h.L);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { var n = (b - a).Cross(c - a) + (c - d).Cross(b - d); if (n.LengthSquared() < 1e-9f) return; n = n.Normalized(); int o = P.Count; P.Add(a); P.Add(b); P.Add(c); P.Add(d); for (int k = 0; k < 4; k++) N.Add(n); I.AddRange([o, o + 2, o + 1, o + 1, o + 2, o + 3]); }
        for (int i = 0; i + 1 < nz; i++) { for (int j = 0; j + 1 < ny; j++) { Quad(V(i, j, 1), V(i, j + 1, 1), V(i + 1, j, 1), V(i + 1, j + 1, 1)); Quad(V(i, j, -1), V(i + 1, j, -1), V(i, j + 1, -1), V(i + 1, j + 1, -1)); } Quad(V(i, ny - 1, 1), V(i, ny - 1, -1), V(i + 1, ny - 1, 1), V(i + 1, ny - 1, -1)); Quad(V(i, 0, 1), V(i + 1, 0, 1), V(i, 0, -1), V(i + 1, 0, -1)); }
        for (int j = 0; j + 1 < ny; j++) { Quad(V(0, j, 1), V(0, j, -1), V(0, j + 1, 1), V(0, j + 1, -1)); Quad(V(nz - 1, j, 1), V(nz - 1, j + 1, 1), V(nz - 1, j, -1), V(nz - 1, j + 1, -1)); } return ([.. P], [.. I], [.. N]);
    }
    public void Load(SeaStage s)
    {
        _sh = Assets.Gd("sea_stub_box"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); _cube = Box0.Cube(); _box = new Row16<Box0>(_cube, _mat, s.Scenario, 4096, new Aabb(-60000, -200, -60000, 120000, 500, 120000)); RenderingServer.InstanceGeometrySetCastShadowsSetting(_box.Ins, RenderingServer.ShadowCastingSetting.On); foreach (var (h, r) in _raw) _hull[h] = FxMesh.Make(r.Item1, r.Item2, n: r.Item3); _raw.Clear();
        int nf = s.Setup.Fleets.Count; _mats = new Rid[nf]; for (int f = 0; f < nf; f++) { _mats[f] = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mats[f], _sh.GetRid()); var c = s.FacCol(f).Lerp(new Color(.45f, .43f, .40f), .55f); RenderingServer.MaterialSetParam(_mats[f], "tint", new Vector4(c.R, c.G, c.B, 1)); }
        _ins = new Rid[s.Ships.Length]; _vis = new bool[_ins.Length]; for (int i = 0; i < _ins.Length; i++) { _ins[i] = RenderingServer.InstanceCreate2(_hull[s.Ships[i].H], s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins[i], _mats[s.Ships[i].Fac]); RenderingServer.InstanceSetVisible(_ins[i], false); }
    }
    public void Frame(SeaStage s)
    {
        _box.N = 0; for (int i = 0; i < _ins.Length; i++)
        {
            ref var b = ref s.B.S[i]; var q = s.Ships[i]; bool on = s.Seen[i] && b.S is not (SState.Sunk or SState.Fled); if (on != _vis[i]) { _vis[i] = on; RenderingServer.InstanceSetVisible(_ins[i], on); } if (!on) continue; var t = s.At[i]; RenderingServer.InstanceSetTransform(_ins[i], t); var h = q.H; if (!s.Sees(t.Origin, h.Rad + h.Top)) continue; float d = s.Eye.DistanceTo(t.Origin) / s.Fovk; var c = s.FacCol(b.Own); var grey = new Color(.50f, .50f, .48f); var wood = new Color(.55f, .42f, .28f);
            for (int k = 0; k < h.Parts.Length; k++) if (s.B.Parts[s.B.PartAt[i] + k].Down < 2) { ref readonly var p = ref h.Parts[k]; _box.Add() = new Box0(t.TranslatedLocal(SeaStage.G(p.C)), SeaStage.G(p.Half) * 2, s.B.Parts[s.B.PartAt[i] + k].Down == 0 ? grey : grey * .5f); }
            for (int m = 0; m < h.Masts.Length; m++)
            {
                ref readonly var e = ref h.Masts[m]; ref var st = ref s.B.Masts[s.B.MastAt[i] + m]; if (st.Down == 2) continue; var w = t.TranslatedLocal(SeaStage.G(e.P) + new Vector3(0, e.H * .5f, 0)); _box.Add() = new Box0(w, new Vector3(e.Dia, e.H * (st.Down == 1 ? .5f : 1), e.Dia), wood);
                if (e.Sail > 0 && b.Sail > .05f && st.Down == 0) { float W = MathF.Sqrt(e.Sail) * 1.1f; _box.Add() = new Box0(w.RotatedLocal(Vector3.Up, b.Brace), new Vector3(W, e.H * .75f * b.Sail, .3f), new Color(.93f, .90f, .80f).Lerp(c, .15f)); }
            }
            _box.Add() = new Box0(t.TranslatedLocal(new Vector3(0, h.Top + 2, -h.L * .1f)), new Vector3(.2f, 2.4f, 4f) * MathF.Max(1, h.L / 60), c); if (d > 3500) continue;
            for (int m = 0; m < h.Mounts.Length; m++)
            {
                ref readonly var g = ref h.Mounts[m]; ref var ms = ref s.B.M[q.MO + m]; if (ms.S == MState.Gone || g.K == MountK.Port && d > 900) continue; s.Mount(q.MO + m, out float yaw, out float el); var o = t.TranslatedLocal(SeaStage.G(g.P)).RotatedLocal(Vector3.Up, yaw); float cal = g.Gun >= 0 ? s.Db.Guns[g.Gun].Cal * .001f : .3f; var col = ms.S == MState.Ok ? new Color(.30f, .31f, .32f) : new Color(.12f, .09f, .08f);
                if (g.K is MountK.Turret) _box.Add() = new Box0(o, new Vector3(g.Barrels * MathF.Max(g.Gap, cal * 3) + cal * 4, cal * 9, g.Len * .55f), grey); var u = o.RotatedLocal(Vector3.Right, -el); for (int k = 0; k < g.Barrels; k++) _box.Add() = new Box0(u.TranslatedLocal(new Vector3((k - (g.Barrels - 1) * .5f) * MathF.Max(g.Gap, cal * 2), 0, g.Len * .5f)), new Vector3(cal * 1.7f, cal * 1.7f, g.Len), col);
            }
        }
        _box.Flush();
    }
    public void Unload(SeaStage s) { if (_ins != null) for (int i = 0; i < _ins.Length; i++) Rd.FreeRs(ref _ins[i]); _box?.Free(); foreach (var r in _hull.Values) RenderingServer.FreeRid(r); _hull.Clear(); if (_mats != null) for (int i = 0; i < _mats.Length; i++) Rd.FreeRs(ref _mats[i]); Rd.FreeRs(ref _cube); Rd.FreeRs(ref _mat); _ins = null; _mats = null; _box = null; }
}

// 炮口烟、火光、水柱、飞着的弹。粒子和灯就是陆战那一套，粒子的钟用 SeaStage.Clock
public sealed class StubFx : ISeaPart
{
    public Puffs Smoke; public readonly Lamps Lamps = new(); public readonly FxEnv Env = new(); Rid _cube, _mat; Shader _sh; Row16<Box0> _box; Rnd _r = new(11); float _t; bool _open;
    public void Prepare(SeaStage s) => Smoke = new Puffs(s.Q.Smoke);
    public void Load(SeaStage s)
    {
        var box = new Aabb(-60000, -500, -60000, 120000, 20000, 120000); Smoke.Grid(16, 12, 40000, box); Env.Open(s.Any<SeaSky>().Mood, new Vector3(.2f, .2f, .2f), new Vector3(.8f, .85f, .88f)); Smoke.Load3D(s.Scenario, Env); Lamps.Load(s.Scenario, Env, Smoke.Mat, s.Q.Level, box);
        _sh = Assets.Gd("sea_stub_box"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); _cube = Box0.Cube(); _box = new Row16<Box0>(_cube, _mat, s.Scenario, 1024, box); _open = true;
    }
    public void Frame(SeaStage s)
    {
        _t = s.Clock; Env.Frame(s, _t); Lamps.Begin(Env, _t); foreach (var e in s.Events) On(s, e);
        // 弹丸：按编号在前后两份快照里对上，插值；这一份里新冒出来的从出膛的地方量
        _box.N = 0; var A = s.A.Shots.Span; var B = s.B.Shots.Span; int j = 0; for (int i = 0; i < B.Length; i++) { ref var b = ref B[i]; while (j < A.Length && A[j].Id < b.Id) j++; var p = SeaStage.G(j < A.Length && A[j].Id == b.Id ? A[j].P : b.P0).Lerp(SeaStage.G(b.P), s.Al); float d = p.DistanceTo(s.Eye); if (d > 6000 || !s.Sees(p, 5)) continue; float w = MathF.Max(s.Db.AmmoOf(b.Ammo).Dc, d * .0012f); _box.Add() = new Box0(new Transform3D(Basis.Identity, p), new Vector3(w, w, w), new Color(.10f, .10f, .11f)); }
        foreach (ref var q in s.B.Torps.Span) _box.Add() = new Box0(new Transform3D(new Basis(Vector3.Up, q.Dir), SeaStage.G(q.P)), new Vector3(.6f, .6f, 6), new Color(.8f, .9f, .9f)); foreach (ref var q in s.B.Planes.Span) _box.Add() = new Box0(q.S is PlaneS.Deck or PlaneS.Taxi && q.Home >= 0 ? s.At[q.Home] * new Transform3D(new Basis(Vector3.Up, q.DeckDir), SeaStage.G(q.DeckP)) : new Transform3D(Basis.FromEuler(new Vector3(-q.Pitch, q.Dir, -q.Bank)), SeaStage.G(q.P)), new Vector3(12, 1.2f, 9), s.FacCol(q.Fac)); foreach (ref var q in s.B.Msls.Span) _box.Add() = new Box0(new Transform3D(new Basis(Vector3.Up, q.Dir), SeaStage.G(q.P)), new Vector3(.5f, .5f, 5), Colors.White);
        _box.Flush(); Smoke.Frame(s, Env, _t); Lamps.End(s);
    }
    void On(SeaStage s, in Ev e)
    {
        var P = s.Where(e); if (P.DistanceTo(s.Eye) > 15000 || !s.Show(e)) return; float R() => _r.F(); float C() => _r.C(); Vector3 Rv(float k) => new(C() * k, C() * k, C() * k);
        switch (e.T)
        {
            case EvT.Gun: { var a = s.Db.AmmoOf(e.C); float k = MathF.Pow(MathF.Max(.5f, a.M), .33f); var d = SeaStage.G(e.V).Normalized(); Lamps.Flash(P, d, k * 2.2f, 6 + k, _t); for (int i = 0; i < 5; i++) Smoke.Add(P + d * (k * R() * 2), d * (k * (2 + 5 * R())) + Rv(k), 3 + 4 * R(), k * .5f, k * (2 + 2 * R()), Puffs.Grey, .5f, _t); break; }
            case EvT.Broadside: { if (e.A < 0) return; var t = s.At[e.A]; var H = s.Ships[e.A].H; int n = Math.Min(40, (int)e.F); for (int i = 0; i < n; i++) { float z = (R() - .5f) * H.L * .8f, dt = R() * .5f; var p = t * new Vector3(e.B * H.B * .5f, H.Fb * (.3f + .5f * R()), z); var d = t.Basis * new Vector3(e.B, .05f, 0); Lamps.Flash(p, d, 1.6f, 7, _t + dt); for (int k = 0; k < 2; k++) Smoke.Add(p + d * 2 * R(), d * (5 + 9 * R()) + Rv(2), 8 + 9 * R(), 1.4f, 6 + 5 * R(), Puffs.White, .6f, _t + dt); } break; }
            case EvT.Splash: { float h = MathF.Pow(MathF.Max(1, e.F), .42f) * 2.6f; int n = 3 + (int)(h * .25f); for (int i = 0; i < n; i++) Smoke.Add(P + new Vector3(C() * h * .1f, 0, C() * h * .1f), new Vector3(C() * h * .15f, MathF.Sqrt(19.6f * h) * (.4f + .6f * R()), C() * h * .15f), 1.5f + MathF.Sqrt(h) * .35f, h * .10f, h * .35f, Puffs.Water, .7f, _t); break; }
            case EvT.ShipHole or EvT.HullHit: { Lamps.Flash(P, Vector3.Up, 1 + e.F * .01f, 5, _t); for (int i = 0; i < 4; i++) Smoke.Add(P, Rv(6), 2 + 3 * R(), 1, 3 + e.F * .02f, e.G > 0 ? Puffs.Black : Puffs.Dust, .5f, _t); break; }
        }
    }
    public void Unload(SeaStage s) { if (!_open) return; _open = false; _box.Free(); Rd.FreeRs(ref _cube); Rd.FreeRs(ref _mat); Lamps.Free(); Smoke.Free(); }
}
