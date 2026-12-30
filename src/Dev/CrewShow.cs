using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Dev;

// 盯着一个炮组连拍：真开一仗，走到 t 秒，然后照正常速度往下放，镜头跟着那门炮，隔一会儿拍一张，拼成一张大图。看抬枪、架枪、打、补人这些要看前后的动作用
//   dev=CrewShow map=阿尼 side=xu:w2:40000,xd:w2:40000 un=队号（或 k=兵种 nth=第几队） t=30 for=6 n=12 cam=5,.8,12（距离 方位 俯角） cols=4 crop=480x400 [go=右,下[,run] 开拍时下令走这么多米] [kill=秒:哪样活;… 到时候打死干这样活的人，0 炮手 1 副炮手] out=D:\…\a.png
//   find=aim 从 t 秒起等到有人真的举着手枪打，镜头跟着他；find=sup 等到有一个炮组被压制
// 什么时候在抬、什么时候换了人，先用 crewtest carry list=60 查
public sealed class CrewShow : IDev
{
    Main _m; string _find; int _man = -1, _un = -1, _n, _cols, _w, _h, _f; float _t0, _for, _off, _d0 = float.NaN; Vector3 _at; readonly List<(Image i, float t)> _shots = []; readonly List<(float t, int job)> _kill = []; readonly List<string> _hi = [];
    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    public void Start(Main m)
    {
        _m = m; m.Args["shot_"] = "1"; m.Begin(m.FromArgs()); _t0 = m.Num("t", 0); _for = m.Num("for", 6); _n = (int)m.Num("n", 12); _cols = (int)m.Num("cols", 4); var c = m.Arg("crop", "480x400").Split('x'); _w = int.Parse(c[0]); _h = int.Parse(c[1]); m.Stage.SeeAll = true; _un = (int)m.Num("un", -1);
        _find = m.Arg("find", null); if (_find != null) { m.Stage.Host.Paused = true; return; }
        if (_un < 0) { var q = m.Stage.Units.Where(u => u.Kind == m.Arg("k", "")).ToArray(); if (q.Length == 0) { GD.PrintErr("没有这个兵种"); m.GetTree().Quit(1); return; } _un = q[Math.Min(q.Length - 1, (int)m.Num("nth", 0))].Id; } m.Stage.Host.Paused = true; int me = _un;
        if (m.Args.TryGetValue("go", out var g)) { var q = g.Split(','); float x = F(q[0]), z = F(q[1]); bool run = q.Length > 2 && q[2] == "run"; m.Stage.Host.Post(b => b.Cmd(b.Units[me], Order.Move(b.Units[me].X + x, b.Units[me].Z + z, run))); }
        if (m.Args.TryGetValue("kill", out var kl)) foreach (var s in kl.Split(';')) { var q = s.Split(':'); _kill.Add((F(q[0]), int.Parse(q[1]))); }
    }
    public void Frame(double dt)
    {
        var s = _m.Stage; if (s?.B == null || _un < 0 && _find == null) return; if (++_f == 40) s.Host.Paused = false; if (_un < 0) { if (_f > 40 && s.T >= _t0) Find(s); if (_un < 0) { if (s.T > _t0 + 400) _m.GetTree().Quit(1); return; } _t0 = s.T + .4f; } ref var u = ref s.B.U[_un]; float x = u.X, z = u.Z, d = u.Dir, y; for (int k = _kill.Count - 1; k >= 0; k--) if (_f > 40 && s.T >= _t0 + _kill[k].t) { int me = _un, job = _kill[k].job; _kill.RemoveAt(k); s.Host.Post(b => { var U = b.Units[me]; int i = U.Guns[0].Hand[job] - 1; if (i >= 0) b.Hurt(i, Outcome.Dead, Cause.Bullet, -1, -1, 255, b.M.X[i] + 1, b.M.Z[i]); }); } if (u.GunN > 0) { var g = s.B.Guns[u.GunO]; x = g.X; z = g.Z; d = g.Dir; if (s.Part<Era.View.RigPart>()?.Porter(u.GunO) is { Act: true } pc) { x = pc.X; z = pc.Z; } } if (_man >= 0) { x = s.B.X[_man]; z = s.B.Z[_man]; d = s.B.Dir[_man]; } float fl = s.Ground.Y(x, z); if (u.GunN > 0 && s.Part<Era.View.TroopPart>() is { } tq && tq.Foot(s.B.Guns[u.GunO].Hand[0] - 1) is var ft && MathF.Abs(ft - fl) < 12) fl = ft; var to = new Vector3(x, fl + _m.Num("eye", .8f), z); if (float.IsNaN(_d0)) { _d0 = d; _at = to; } _at = _at.Lerp(to, Math.Min(1, (float)dt * 5)); if ((_at - to).Length() > 6) _at = to;
        // 镜头被墙挡住就换个方位
        var c = _m.Arg("cam", "5,.8,12").Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); float a = _d0 + c[1] + _off, e = c[2] * MathF.PI / 180; Vector3 At(float w) => _at + new Vector3(MathF.Sin(w) * MathF.Cos(e), MathF.Sin(e), MathF.Cos(w) * MathF.Cos(e)) * c[0]; var p = At(a); var L = s.Host.Battle.L; bool See(Vector3 q) => L.LosY(q.X, q.Z, q.Y, _at.X, _at.Z, _at.Y + .3f); if (!See(p)) for (int k = 1; k < 9; k++) { float w = (k + 1) / 2 * .7f * (k % 2 == 1 ? 1 : -1); if (See(At(a + w))) { _off += w; p = At(a + w); break; } } y = MathF.Max(s.Ground.Y(p.X, p.Z) + .4f, fl > s.Ground.Y(x, z) + 1 ? fl + .3f : -99); if (p.Y < y) p.Y = y; _m.Cam.LookAtFromPosition(p, _at);
        if (_f > 40 && s.T >= _t0 + _for * _shots.Count / _n) { var im = _m.GetViewport().GetTexture().GetImage(); int w = im.GetWidth(), h = im.GetHeight(); im = im.GetRegion(new Rect2I(Math.Max(0, (w - _w) / 2), Math.Max(0, (h - _h) / 2), Math.Min(_w, w), Math.Min(_h, h))); _shots.Add((im, s.T)); if (u.GunN > 0 && s.Part<Era.View.TroopPart>() is { } tp) { var g = s.B.Guns[u.GunO]; var c1 = s.Part<Era.View.RigPart>()?.Porter(u.GunO); _hi.Add($"{g.Y - tp.Foot(g.Hand[0] - 1):0.00}{(c1 == null ? "" : $"({c1.Rise:0.00})")}"); } if (_shots.Count >= _n) Save(); }
    }
    void Find(Era.View.Stage s)
    {
        for (int k = 0; k < s.B.U.Length && _un < 0; k++) { ref var u = ref s.B.U[k]; if (_find == "sup") { if (u.GunN > 0 && u.N >= 5 && u.Sup > 34 && s.Units[k].K.Modern) _un = k; continue; } for (int i = u.O; i < u.O + u.N0; i++) if (s.B.Alive[i] != 0 && s.B.In[i] < 0 && (u.GunN == 0 || i != s.B.Guns[u.GunO].Hand[0] - 1 && i != s.B.Guns[u.GunO].Hand[1] - 1) && s.T - s.B.ShotT[i] is >= 0 and < .4f && s.B.Arm[i] is >= 0 and var a && PhysDb.Get.Weapons[a]?.Key is { } wk && wk.StartsWith("pst")) { _un = k; _man = i; break; } }
        if (_un >= 0) GD.Print($"{s.T:0.0} 秒：{s.Units[_un].Kind} 第 {_un} 队");
    }
    void Save()
    {
        int rows = (_shots.Count + _cols - 1) / _cols; var o = Image.CreateEmpty(_cols * _w, rows * _h, false, _shots[0].i.GetFormat()); for (int k = 0; k < _shots.Count; k++) o.BlitRect(_shots[k].i, new Rect2I(0, 0, _w - 2, _h - 2), new Vector2I(k % _cols * _w, k / _cols * _h)); o.SavePng(_m.Arg("out", "shots/crew.png")); GD.Print("拍的时刻 " + string.Join(" ", _shots.Select(q => q.t.ToString("0.0"))) + "；枪比炮手的脚高（画的时候又挪了多少） " + string.Join(" ", _hi)); _un = -1; _m.GetTree().Quit();
    }
    public void Close() { }
}
