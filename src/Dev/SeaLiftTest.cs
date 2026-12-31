using System;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.View.Sea
{
    // 与着色器的读法一致，从第一艘船实际上传的数据中取台面高度。
    public sealed partial class SeaFleetView
    {
        internal float TestDrop(int lift) => _pool.At((int)_pool.At(1, 1)[0].W - 1 - lift, 1)[0].X;
    }
    public sealed partial class SeaPlanes
    {
        internal float TestContact(SeaStage s, int plane)
        {
            if (!_one.TryGetValue(plane, out var o) || !o.Vis || !o.Deck) return float.NaN;
            return (Home(s, 0).AffineInverse() * o.At.Origin).Y - Set(s.Db.Planes[o.Def].Look).K.M.SitUp;
        }
    }
}

namespace Era.Dev
{

// dev=SeaLiftTest side=xu:w2=xu_ess,xj:w2=xj_sho out=...png，或 side=za:c8=za_nim,zr:c8=zr_kie。
// 真正调机，跟拍同一架飞机在机库、半高和甲板平齐的三个时刻。只在模拟暂停后拍图。
public sealed class SeaLiftTest : IDev
{
    Main _m; int _lift = -1, _plane, _frame, _pic; Image _sheet; LiftDef _size; float _deck;
    public void Start(Main m)
    {
        _m = m;
        var b = new SeaBattle(SeaSkirmish.Build(m.SeaArgs()));
        var ship = b.Ships[0]; var fly = ship.H.Fly;
        if (fly == null || fly.Lifts.Length == 0) throw new Exception("第一条船没有升降机");
        var k = ((Sim.Sea.SeaSky)b.Sys.Air)._dk[0];
        for (int t = 0; t < 9000 && !b.Over && _lift < 0; t++)
        {
            ship.Plan.Fly = true; ship.Plan.Act = Act.Launch; b.Step();
            for (int j = 0; j < k.L.Length; j++)
                if (k.L[j].St == 3 && k.L[j].Who > 0 && j == (int)m.Num("lift", j))
                {
                    _lift = j; _plane = k.L[j].Who; _size = fly.Lifts[j]; _deck = fly.Y; break;
                }
        }
        if (_lift < 0) throw new Exception("模拟十五分钟内没有调机");
        GD.Print($"{ship.T.Key} 第 {_lift} 部升降机，飞机 {_plane}。");
        var s = m.Sea = m.MakeSea(); s.Shot = true; s.SeeAll = true; s.Q.Level = (int)m.Num("q", 2);
        s.Open(new SeaHost(b) { Paused = true }); s.Prepare(); s.LoadAll();
    }
    public void Frame(double dt)
    {
        var s = _m.Sea; if (s == null || _frame++ == 0) return;
        var p = s.At[0] * new Vector3(_size.X, _deck - .9f, _size.Z);
        float dir = _m.Num("az", _size.X < -10 ? -1.25f : 1.25f), e = Mathf.DegToRad(_m.Num("el", 48));
        _m.Cam.LookAtFromPosition(p + s.At[0].Basis * new Vector3(MathF.Sin(dir) * MathF.Cos(e), MathF.Sin(e), MathF.Cos(dir) * MathF.Cos(e)) * _m.Num("d", _size.HalfZ * 3.1f + 4), p);
        if (_frame < 25) return;
        var b = s.Host.Battle; int i = s.B.Planes.Find(_plane); float y = s.B.Lifts[s.B.Airs[0].Lift + _lift];
        float drop = s.Part<SeaFleetView>().TestDrop(_lift), contact = s.Part<SeaPlanes>().TestContact(s, _plane);
        if (!float.IsFinite(contact + drop) || MathF.Abs(drop - y) > .001f || MathF.Abs(contact - _deck + drop) > .01f || i < 0 || MathF.Abs(s.B.Planes[i].DeckP.Y - _deck + y) > .001f || MathF.Abs(y - _size.Down * (2 - _pic) * .5f) > .1f)
        {
            GD.PushError($"飞机没有随升降机移动：快照 {y}，平台 {drop}，飞机 {contact}"); _m.GetTree().Quit(1); return;
        }
        GD.Print($"第 {_pic} 张，{s.T:F1} 秒，平台低 {y:F2} 米，飞机接地点 {contact:F2} 米，误差 {MathF.Abs(contact - _deck + drop) * 1000:F1} 毫米。");
        if (_m.Args.TryGetValue("out", out string path))
        {
            using var frame = _m.GetViewport().GetTexture().GetImage(); frame.Convert(Image.Format.Rgb8);
            int w = frame.GetWidth(), h = frame.GetHeight(); _sheet ??= Image.CreateEmpty(w, h * 3, false, Image.Format.Rgb8);
            _sheet.BlitRect(frame, new Rect2I(0, 0, w, h), new Vector2I(0, _pic * h));
            if (_pic == 2 && _sheet.SavePng(path) != Error.Ok) { GD.PushError("存图失败"); _m.GetTree().Quit(1); return; }
        }
        if (++_pic == 3) { _sheet?.Dispose(); _m.GetTree().Quit(); return; }
        var k = ((Sim.Sea.SeaSky)b.Sys.Air)._dk[0];
        for (int t = 0; t < 150 && k.L[_lift].Y > _size.Down * (2 - _pic) * .5f; t++) b.Step();
        s.Host.A.Take(b); s.Host.B.Take(b); _frame = 1;
    }
}
}
