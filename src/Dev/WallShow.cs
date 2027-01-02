using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 攻城的样子：dev=WallShow map=m001 def=守方兵种,… att=攻方兵种,… at=40,90,160（战场秒数，每个时刻拍四张） out=目录
//   守方排在城里，攻方从城外二百米走过来，都由电脑指挥
public sealed class WallShow : IDev
{
    Main _m; readonly Queue<float> _at = new(); House _w; int _i = -1, _due, _f; float _t; string _map;
    public void Start(Main m)
    {
        _m = m; m.Args["shot"] = ""; m.Args["wait"] = "999999999"; m.Args["speed"] = m.Arg("speed", "6"); m.Args["cam"] = "0,50,0"; _map = m.Arg("map", "m001"); foreach (var q in m.Arg("at", "40,90,160").Split(',')) _at.Enqueue(float.Parse(q, CultureInfo.InvariantCulture)); var file = Skirmish.Map(_map).Path; var d = LandData.Load(file); var nv = new Nav(new LandState(d)); float bs = -1e9f;
        foreach (var h in d.Houses) { if (h.Top == null || h.K != "cwall" || h.Top.Run.H.Length < 3 || MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) > 430) continue; float s = h.Top.St.Length * 4 - M0.Hyp(h.X, h.Z) * .01f; for (float k = -45; k <= 75; k += 6) { h.World(0, k, out float x, out float z); if (MathF.Abs(k) > h.D / 2 + 3 && nv.Stand(x, z)) s += 1; } if (s > bs) { bs = s; _w = h; } }
        var T = _w; var set = new BattleSetup { MapFile = file, Seed = 21, TimeLimit = 3600, Rule = Rule.Hold, Point = (T.X - T.S * 30, T.Z - T.C * 30, 40, "城里") }; for (int i = 0; i < 2; i++)
        {
            var K = m.Arg(i == 0 ? "def" : "att", "").Split(',').Select(q => GameDb.Get.Kind[q]).ToArray(); float o = i == 0 ? -26 : m.Num("far", 190); T.World(0, o, out float x, out float z); float dir = i == 0 ? MathF.Atan2(T.S, T.C) : MathF.Atan2(-T.S, -T.C); var f = new FactionSetup { Nation = PhysDb.NatOf(K[0]), Era = K[0].Eras?.FirstOrDefault() ?? GameDb.Get.Nat[PhysDb.NatOf(K[0])].Eras?.FirstOrDefault() ?? GameDb.Get.Eras[0].Key, HomeX = x, HomeZ = z, HomeDir = dir, Team = i, Attacker = i == 1 };
            for (int c = 0; c < 4; c++) { T.World((c % 2 - .5f) * 42, o + (c > 1 ? i == 0 ? -14 : 16 : 0), out x, out z); var k = K[c % K.Length]; f.Units.Add(new UnitSetup { Kind = k.Id, Men = k.Modern ? 0 : i == 0 ? 80 : 130, X = x, Z = z, Dir = dir, Tag = c, Form = Form.Line, House = -1 }); } set.Factions.Add(f);
        }
        m.Begin(set);
    }
    public void Frame(double dt)
    {
        var s = _m.Stage; if (s == null) return; _f++; if (_i < 0) { Aim(0); if (_at.Count == 0) { _m.GetTree().Quit(); return; } if (s.T < _at.Peek()) return; s.Host.Paused = true; _t = _at.Dequeue(); _i = 0; _due = _f + 24; return; }
        Aim(_i); if (_f < _due) return; _m.GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_m.Arg("out", "shots"), $"{_map}_t{_t:000}_{_i}.jpg"), .92f); _due = _f + 12; if (++_i > 3) { _i = -1; s.Host.Paused = false; }
    }
    void Aim(int i)
    {
        var g = _m.Stage.Ground; var h = _w; float y = h.By + h.H; void At(float a, float b, float up, float la, float lb, float lu, float fov) { h.World(a, b, out float x, out float z); h.World(la, lb, out float X, out float Z); _m.Cam.Fov = fov; _m.Cam.LookAtFromPosition(new Vector3(x, MathF.Max(y + up, g.Bare(x, z) + 1.7f), z), new Vector3(X, y + lu, Z)); }
        switch (i) { case 0: At(26, 34, 12, 0, 4, -1, 48); break; case 1: At(13, -2, 3.2f, 0, .3f, .8f, 55); break; case 2: At(-22, -22, 7, 0, 0, -1, 48); break; default: At(-9, 14, -1, 0, 3, -1.5f, 55); break; }
    }
}
