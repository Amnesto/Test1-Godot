using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.View;
using Godot;

namespace Era.Dev;

// 只看士兵模型和绘制速度：dev=TroopTest kinds=fr_line,br_line n=8000 clip=march gap=.9 frame=12 cam=.. look=..
public sealed class TroopTest : IDev
{
    Main _m; Troops _t; readonly List<(KindView v, float x, float z, int f, int n, float ph, float tag)> _men = []; double _time;

    public void Start(Main m)
    {
        _m = m; m.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-new Vector3(-.55f, .60f, .50f)), LightEnergy = .923f * 3.05f, LightColor = new Color(1, .94f, .84f), ShadowEnabled = true, DirectionalShadowMaxDistance = 400, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, LightAngularDistance = 0 });
        m.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = new ProceduralSkyMaterial() }, TonemapMode = Godot.Environment.ToneMapper.Agx, SsaoEnabled = true, AmbientLightSource = Godot.Environment.AmbientSource.Sky } });
        m.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(2000, 2000) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.30f, .33f, .18f), Roughness = 1 } });
        var ks = m.Arg("kinds", "fr_line,br_line").Split(','); foreach (var k in ks) if (!Assets.Has(k)) { GD.PrintErr("没有这个兵种 " + k); m.GetTree().Quit(2); return; } _t = new Troops(m.GetWorld3D().Scenario); m.TreeExiting += _t.Free; /* 先放批次，网格在根节点离场时才放 */ var T = ks.Select(Assets.Kind).ToArray(); Task.WaitAll(T);
        int n = (int)m.Num("n", 8000), per = Math.Max(1, n / ks.Length); var rnd = new Random(5); var clip = m.Arg("clip", "march"); float gx = m.Num("gap", .9f);
        for (int q = 0; q < ks.Length; q++)
        {
            var v = _t.Add(T[q].Result); foreach (var b in v.View.Concat(v.Shade)) b?.Reserve(per + 1); if (!v.A.Anim.Clips.TryGetValue(clip, out var c)) c = v.A.Anim.Clips.Values.First();
            if (n <= ks.Length) { _men.Add((v, (q - (ks.Length - 1) / 2f) * gx, 0, c.S, c.N, 0, .37f + q * .11f)); continue; }
            for (int i = 0; i < per; i++) { int blk = i / 120, r = i % 120; _men.Add((v, (r % 24 - 12) * gx + (blk % 12 - 6) * 26 + q * 2, -(r / 24) * 1.4f - (blk / 12) * 14 - q * 60, c.S, c.N, rnd.NextSingle(), rnd.NextSingle())); }
        }
    }

    public void Frame(double dt)
    {
        if (_t == null) return; _time += dt; _t.Begin(); var cp = _m.Cam.Position; float yaw = _m.Num("yaw", 0), t = (float)_time; bool hold = _m.Args.ContainsKey("frame"); int fr = (int)_m.Num("frame", 0);
        Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, _men.Count, 512), (rg, _) =>
        {
            for (int i = rg.Item1; i < rg.Item2; i++)
            {
                var m = _men[i]; float dx = m.x - cp.X, dz = m.z - cp.Z, d = MathF.Sqrt(dx * dx + dz * dz + cp.Y * cp.Y); int l = d < 9 ? 0 : d < 24 ? 1 : d < 60 ? 2 : d < 140 ? 3 : d < 340 ? 4 : 5; float f = hold ? fr : (t * 21 + m.ph * m.n) % m.n; int f0 = (int)f, f1 = (f0 + 1) % m.n;
                void Put(Batch b) { ref var q = ref b.Add(); q.Place(m.x, 0, m.z, yaw, 1); q.Prev = 0; q.PrevW = 0; q.Cut = 0; q.Spare = 0; q.F0 = m.f + f0; q.F1 = m.f + f1; q.Mix = f - f0; q.Tag = m.tag; }
                Put(m.v.View[m.v.A.Pick(l)]); if (d < 420) Put(m.v.Shade[d < 28 ? 0 : d < 85 ? 1 : d < 230 ? 2 : 3]);
            }
        });
        _t.Flush();
    }
}
