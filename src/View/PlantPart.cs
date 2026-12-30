using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 草、庄稼、树、灌木、石头
public sealed partial class PlantPart : IPart
{
    Trees _trees; Soil _soil; Grass _grass; Wear _wear; Rocks _rocks; ImageTexture _bark; Pak _view; internal Soil Ground => _soil;

    public void Prepare(Stage s)
    {
        var f = Path.ChangeExtension(s.Setup.MapFile, ".view"); _view = File.Exists(f) ? Pak.Read(File.ReadAllBytes(f)) : null; _bark = Assets.Tex("tex/bark.webp"); _trees = new Trees(); _soil = new Soil(); _grass = new Grass(); _wear = new Wear(); _rocks = new Rocks();
        Parallel.Invoke(() => _trees.Prepare(s, _view), () => _soil.Prepare(s, _view), () => _grass.Prepare(s), () => _wear.Prepare(s), () => _rocks.Prepare(s)); _view = null;
    }
    public void Load(Stage s) { _soil.Load(); _wear.Load(); _grass.Load(s, _soil, _wear); _trees.Load(s, _bark); _rocks.Load(s); }

    public void Frame(Stage s)
    {
        foreach (var e in s.Events) switch (e.T)
            {
                case EvT.TreeFall: _trees.Topple(s, e.A, e.V.X, e.V.Z, e.Time); break;
                case EvT.Crater: _trees.Hurt(e.P.X, e.P.Z, 4 + e.F * 3, .7f, false); _wear.Crater(e.P.X, e.P.Z, e.F); break;
                case EvT.Boom: _wear.Boom(e.P.X, e.P.Z, e.F); break;
                case EvT.Ignite when e.A < 0: _trees.Hurt(e.P.X, e.P.Z, 5 + e.F * 2, 1, true); _wear.Ignite(e.P.X, e.P.Z, 3 + e.F * 2, e.Time); break;
            }
        _trees.Frame(s); _wear.Frame(s); _grass.Frame(s); _rocks.Frame(s);
    }
    // 读档、预演完接着看：开场以前就倒了的树、炸出来的坑，在 Load 之后补上。t 是倒下的时刻
    public void Restore(Stage s, IEnumerable<(int trunk, float t, float dx, float dz)> felled, IEnumerable<(float x, float z, float r)> craters)
    {
        foreach (var (k, t, dx, dz) in felled) _trees.Topple(s, k, dx, dz, t); foreach (var (x, z, r) in craters) { _trees.Hurt(x, z, 4 + r * 3, .7f, false); _wear.Crater(x, z, r); }
    }
    public string Stat() => _trees.Stat() + "  " + _grass.Stat() + "  " + _rocks.Stat(); public int ForceLod { set => _trees.Force = value; }
    public void Unload(Stage s) { _trees?.Free(); _grass?.Free(); _wear?.Free(); _soil?.Free(); _rocks?.Free(); _rocks = null; _trees = null; _grass = null; _wear = null; _soil = null; _bark = null; }
}