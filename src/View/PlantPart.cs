using System;
using System.IO;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 草、庄稼、树、灌木、石头
public sealed partial class PlantPart : IPart
{
    Trees _trees; Soil _soil; ImageTexture _bark; Pak _view; internal Soil Ground => _soil;

    public void Prepare(Stage s)
    {
        var f = Path.ChangeExtension(s.Setup.MapFile, ".view"); _view = File.Exists(f) ? Pak.Read(File.ReadAllBytes(f)) : null; _bark = Assets.Tex("tex/bark.webp"); _trees = new Trees(); _soil = new Soil(); System.Threading.Tasks.Parallel.Invoke(() => _trees.Prepare(s, _view), () => _soil.Prepare(s, _view));
    }
    public void Load(Stage s) { _soil.Load(); _trees.Load(s, _bark); }

    public void Frame(Stage s)
    {
        foreach (var e in s.Events) switch (e.T)
            {
                case EvT.TreeFall: _trees.Topple(s, e.A, e.V.X, e.V.Z, e.Time); break;
                case EvT.Crater: _trees.Hurt(e.P.X, e.P.Z, 4 + e.F * 3, .7f, false); break;
                case EvT.Ignite when e.A < 0: _trees.Hurt(e.P.X, e.P.Z, 5 + e.F * 2, 1, true); break;
            }
        _trees.Frame(s);
    }
    public string Stat() => _trees.Stat(); public int ForceLod { set => _trees.Force = value; }
    public void Unload(Stage s) { _trees?.Free(); _trees = null; _soil?.Free(); _soil = null; _view = null; _bark = null; }
}
