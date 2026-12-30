using System;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 看地面和水面在战斗里怎么变：dev=GroundTest map=.. side=.. at=x,z [n=弹坑数] [every=隔几帧一发] [objs 摆几样投影子的东西] [again=重开几次] [fps=限帧数 secs=跑几秒，看自动画质怎么降] parts=Sky,Terrain,Water
// 弹坑、爆炸、落水都走真的事件；血、脚印、车辙直接调公开接口。没有给 every 就在头几帧全炸完
public sealed class GroundTest : IDev, IPart
{
    Main _m; Skirmish.Options _o; int _again, _f, _done; Random _r = new(7); float _x, _z; int _n, _every;

    public void Start(Main m)
    {
        _m = m; var at = m.Arg("at", "0,0").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray(); _x = at[0]; _z = at[1]; _n = (int)m.Num("n", 12); _every = (int)m.Num("every", 0); var o = new Skirmish.Options { Map = Skirmish.Map(m.Arg("map", "m095")), Seed = 1, Minutes = 20, Hour = m.Num("hour", 12), Sky = Enum.Parse<Sim.Sky>(m.Arg("sky", "Clear"), true) };
        foreach (var s in m.Arg("side", "fr:nap,gb:nap").Split(',')) { var p = s.Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = 10000 }); } _o = o; _again = (int)m.Num("again", 0); m.Begin(o); m.Stage.Parts.Insert(0, this); if (m.Args.ContainsKey("objs")) Things(m); Slow(m);
    }
    double _end, _seen; void Slow(Main m) { int n = (int)m.Num("fps", 0); if (n <= 0) return; Engine.MaxFps = n; _end = m.Num("secs", 20); _seen = 1; }
    // again=次数：每二十帧关掉这一仗再开一仗，看东西有没有放干净
    public void Frame(double dt)
    {
        if (_end > 0) { var S = _m.Stage; double k = S.Q.Scale * 100 + S.Q.Far; if (k != _seen) { _seen = k; GD.Print($"{S.Real:F1} 秒 分辨率 {S.Q.Scale:F2} 细节距离 {S.Q.Far:F2}"); } if (S.Real > _end) _m.GetTree().Quit(); }
        if (_again == 0 || _f < 20) return; _again--; _m.Stage.Close(); GD.Print($"关掉以后显存 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB"); _f = _done = 0; _m.Begin(_o); _m.Stage.Parts.Insert(0, this);
    }
    public void Prepare(Stage s) { }
    public void Load(Stage s) { }
    public void Unload(Stage s) { }

    public void Frame(Stage s)
    {
        _f++; var t = s.Part<TerrainPart>(); if (_f == 3 && t != null) Marks(s, t); if (_f < 4) return; if (_every > 0 ? _f % _every != 0 : _done >= _n) return; int c = _every > 0 ? 1 : 3; for (int i = 0; i < c && (_every > 0 || _done < _n); i++, _done++) Shell(s, _x + (_r.NextSingle() - .5f) * 46, _z + (_r.NextSingle() - .5f) * 46, .8f + _r.NextSingle() * 2.6f);
    }

    // 一发炮弹：落在水里起水圈，落在地上炸坑
    static void Shell(Stage s, float x, float z, float r)
    {
        var P = new System.Numerics.Vector3(x, s.Ground.Y(x, z), z); if (s.Ground.Wet(x, z)) { s.Events.Add(new Ev { T = EvT.Splash, Time = s.T, P = P, F = r * 2 }); return; }
        s.Ground.NeedDet(); const int N = LandData.DN; float d = .36f * r + .12f; int i0 = Math.Max(1, (int)((x - r * 2 + 600) * 2)), i1 = Math.Min(N - 2, (int)((x + r * 2 + 600) * 2) + 1), j0 = Math.Max(1, (int)((z - r * 2 + 600) * 2)), j1 = Math.Min(N - 2, (int)((z + r * 2 + 600) * 2) + 1);
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float dx = i * .5f - 600 - x, dz = j * .5f - 600 - z, q = MathF.Sqrt(dx * dx + dz * dz) / r, h = q < 1 ? -d * (1 - q * q) : 0, e = (q - 1.15f) / .28f; h += .24f * d * MathF.Exp(-e * e); int k = j * N + i; s.Ground.Det[k] = (short)Math.Clamp(s.Ground.Det[k] + (int)MathF.Round(h * 100), -300, 200); }
        s.Ground.Remask(i0, j0, i1, j1); s.Events.Add(new Ev { T = EvT.Crater, Time = s.T, P = P, F = r, G = d }); s.Events.Add(new Ev { T = EvT.Boom, Time = s.T, P = P, F = r * 2 });
    }

    // 投影子用的箱子和杆子：一排高低不同的箱子、一片一米八高的细杆（和人差不多粗）、一根二十米的高杆
    void Things(Main m)
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(.62f, .58f, .50f), Roughness = .9f }; void Box(float x, float z, float w, float h, float d) { float y = m.Stage.Ground.Y(x, z); m.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, h, d), Material = mat }, Position = new Vector3(x, y + h / 2, z) }); }
        for (int i = 0; i < 6; i++) Box(_x - 15 + i * 6, _z - 14, 2.5f, .5f + i * .8f, 2.5f); for (int j = 0; j < 5; j++) for (int i = 0; i < 16; i++) Box(_x - 8 + i * .9f, _z + 4 + j * 1.4f, .42f, 1.8f, .28f); Box(_x + 16, _z, .3f, 20, .3f); Box(_x - 24, _z - 4, 9, 6, 7);
    }

    // 一片血迹、一条走出来的路、两条履带印
    void Marks(Stage s, TerrainPart t)
    {
        for (int i = 0; i < 26; i++) t.Stain(new Vector3(_x - 18 + _r.NextSingle() * 12, 0, _z + 24 + _r.NextSingle() * 9), .3f + _r.NextSingle() * .5f, Mark.Blood, .5f + _r.NextSingle() * .5f);
        for (int k = 0; k < 40; k++) for (int i = 0; i < 60; i++) t.Wear(new Vector3(_x - 30 + i, 0, _z + 38 + MathF.Sin(i * .12f) * 3 + (_r.NextSingle() - .5f) * 3), .6f, .05f);
        for (int i = 0; i < 40; i++) { var a = new Vector3(_x + 10 + i, 0, _z + 20 + MathF.Sin(i * .1f) * 5); var b = new Vector3(_x + 11 + i, 0, _z + 20 + MathF.Sin((i + 1) * .1f) * 5); t.Track(a, b, .55f, .34f); t.Track(a + new Vector3(0, 0, 2.4f), b + new Vector3(0, 0, 2.4f), .55f, .34f); }
        t.Stain(new Vector3(_x + 24, 0, _z + 34), 3.5f, Mark.Scorch, .8f);
    }
}