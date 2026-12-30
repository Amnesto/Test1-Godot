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
    Trees _trees; Soil _soil; Grass _grass; Wear _wear; Rocks _rocks; ImageTexture _bark; Pak _view; bool _open; internal Soil Ground => _soil;

    public void Prepare(Stage s)
    {
        Trees.Open(); _open = true; var f = Path.ChangeExtension(s.Setup.MapFile, ".view"); _view = File.Exists(f) ? Pak.Read(File.ReadAllBytes(f)) : null; _bark = Assets.Tex("tex/bark.webp"); _trees = new Trees(); _soil = new Soil(); _grass = new Grass(); _wear = new Wear(); _rocks = new Rocks();
        Parallel.Invoke(() => _trees.Prepare(s, _view), () => _soil.Prepare(s, _view), () => _grass.Prepare(s), () => _wear.Prepare(s), () => _rocks.Prepare(s)); _view = null;
    }
    public void Load(Stage s)
    {
        _soil.Load(); _wear.Load(); _grass.Load(s, _soil, _wear); _trees.Load(s, _bark); _rocks.Load(s); _hot = new bool[s.Ground.Houses.Length];
        // 开场以前就倒了的树、炸过烧过的地方。换画质时草的那张图整份拷过来
        bool copy = s.Old?.Part<PlantPart>()?._wear is { } w && _wear.From(w); foreach (var (k, t, dx, dz) in s.Ground.Felled) _trees.Topple(s, k, dx, dz, t); foreach (var e in s.Past) Mark(s, e, !copy); Burnt(s, !copy, s.T - 60);
    }

    public void Frame(Stage s) { foreach (var e in s.Events) { if (e.T == EvT.TreeFall) _trees.Topple(s, e.A, e.V.X, e.V.Z, e.Time); Mark(s, e, true); } Burnt(s, true, s.T); _trees.Frame(s); _wear.Frame(s); _grass.Frame(s); _rocks.Frame(s); }
    // 一次爆炸、一处火对草木的影响。grass 假：草已经拷过来了，只管树
    void Mark(Stage s, in Ev e, bool grass)
    {
        switch (e.T)
        {
            case EvT.Crater: _trees.Hurt(e.P.X, e.P.Z, 4 + e.F * 3, .7f, false); if (grass) _wear.Crater(e.P.X, e.P.Z, e.F); break;
            case EvT.Boom: if (grass && e.C != 1 && e.C != 3) _wear.Boom(e.P.X, e.P.Z, e.F); break;
            case EvT.Fire: { var p = e.P; if (e.V.LengthSquared() > 4) p += e.V; float r = MathF.Max(.5f, e.F); _trees.Hurt(p.X, p.Z, 2 + r * 1.4f, .8f, true); if (grass) _wear.Ignite(p.X, p.Z, r * 1.5f, e.Time); break; } // 喷火器的火落在 P+V
        }
    }
    // 房子烧旺了，旁边的树烤焦，墙根的草烧光
    bool[] _hot = []; void Burnt(Stage s, bool grass, float t0) { var H = s.Ground.Houses; for (int i = 0; i < _hot.Length; i++) { if (_hot[i] || H[i] is not { Fire: > .5f } h) continue; _hot[i] = true; float r = h.H.R; _trees.Hurt(h.H.X, h.H.Z, r + 5, 1, true); if (grass) _wear.Ignite(h.H.X, h.H.Z, r + 1.5f, t0); } }
    public string Stat() => _trees.Stat() + "  " + _grass.Stat() + "  " + _rocks.Stat(); public int ForceLod { set => _trees.Force = value; }
    public void Unload(Stage s) { if (!_open) return; _open = false; _trees?.Free(); _grass?.Free(); _wear?.Free(); _soil?.Free(); _rocks?.Free(); _rocks = null; _trees = null; _grass = null; _wear = null; _soil = null; _bark?.Dispose(); _bark = null; Trees.Close(); }
}