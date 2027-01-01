using System;
using System.Linq;
using Godot;

namespace Era.Dev;

// 拍历史战役页上的配图：真开这一仗，在后台走到 t 秒，再照正常速度放 run 秒让烟起来，停住，一个机位一张
//   dev=CardShot story=waterloo map=滑铁卢 hour=14 sky=Dull t=200 run=8 at="a:34,14,2.6,6,35;b:…" out=目录 [ext=webp size=2560x1440] [viewport=3840x2160] [list=1]
//   dev=CardShot story=trafalgar sea=nap_2 t=2700 run=12 …
//   机位：名字:第几队（海战是第几条船）,距离,方位（弧度，0 是正对着它的脸或船头）,俯角（度）,视角[,看的点抬高几米[,镜头往右挪几米]]。list=1 顺带列出各队、各船在哪、在干什么
public sealed class CardShot : IDev
{
    Main _m; (string n, int id, float[] v)[] _at; int _f, _stop = -1, _due; float _t0; bool _sea;
    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    public void Start(Main m)
    {
        _m = m; _sea = m.Args.ContainsKey("sea"); m.Args["shot"] = ""; m.Args["wait"] = "999999999"; m.Args["pause"] = "1"; m.Args["cam"] = "0,50,0"; // shot 在：画面按拍照的细节准备；真正存图在这里做
        if (m.Args.TryGetValue("viewport", out var vp)) { var q = vp.Split('x'); var w = m.GetWindow(); w.Borderless = true; w.Size = new Vector2I(int.Parse(q[0]), int.Parse(q[1])); w.Position = DisplayServer.ScreenGetPosition(w.CurrentScreen); }
        _at = [.. m.Arg("at", "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => { int i = s.IndexOf(':'); var q = s[(i + 1)..].Split(','); return (s[..i], int.Parse(q[0]), q.Skip(1).Select(F).ToArray()); })]; m.Args.Remove("at");
        if (_sea) m.BeginSea(m.SeaArgs()); else m.Begin(m.FromArgs()); _t0 = _sea ? m.Sea.T : m.Stage.T;
    }
    public void Frame(double dt)
    {
        if (++_f < 30) { Aim(0); return; } bool go = _f == 30; float T = _sea ? _m.Sea.T : _m.Stage.T; if (go) { if (_sea) _m.Sea.Host.Paused = false; else _m.Stage.Host.Paused = false; }
        if (_stop < 0) { Aim(0); if (T < _t0 + _m.Num("run", 8)) return; if (_sea) _m.Sea.Host.Paused = true; else _m.Stage.Host.Paused = true; if (_m.Args.ContainsKey("list")) List(); _stop = 0; _due = _f + 40; return; }
        if (_stop >= _at.Length) return; Aim(_stop); if (_f < _due) return;
        var im = _m.GetViewport().GetTexture().GetImage(); string was = $"{im.GetWidth()}×{im.GetHeight()}", ext = _m.Arg("ext", "png"), file = System.IO.Path.Combine(_m.Arg("out", "shots"), _at[_stop].n + "." + ext);
        if (_m.Args.TryGetValue("size", out var sz)) { var q = sz.Split('x'); im.Resize(int.Parse(q[0]), int.Parse(q[1]), Image.Interpolation.Lanczos); }
        if (ext == "webp") im.SaveWebp(file, true, _m.Num("quality", .92f)); else im.SavePng(file); GD.Print($"{_at[_stop].n} 画面 {was} 存成 {im.GetWidth()}×{im.GetHeight()} {new System.IO.FileInfo(file).Length / 1024} KB"); _due = _f + 40; if (++_stop >= _at.Length) _m.GetTree().Quit();
    }
    void Aim(int i)
    {
        if (i >= _at.Length) return; var (_, id, v) = _at[i]; float D(int k, float d) => v.Length > k ? v[k] : d; Vector3 to; float dir;
        if (_sea) { to = _m.Sea.At[id].Origin; dir = _m.Sea.B.S[id].P.Dir; to.Y = D(4, 12); } else { ref var u = ref _m.Stage.B.U[id]; dir = u.Dir; to = new Vector3(u.X, _m.Stage.Ground.Y(u.X, u.Z) + D(4, 1.2f), u.Z); }
        float r = D(0, 20), yaw = dir + D(1, .7f), el = D(2, 8) * MathF.PI / 180; var p = to + new Vector3(MathF.Sin(yaw) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(yaw) * MathF.Cos(el)) * r; if (!_sea) p.Y = MathF.Max(p.Y, _m.Stage.Ground.Y(p.X, p.Z) + 1.5f); var side = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw)) * D(5, 0); p += side; to += side; _m.Cam.Fov = D(3, 35); _m.Cam.LookAtFromPosition(p, to);
    }
    void List()
    {
        if (_sea) { var S = _m.Sea; for (int i = 0; i < S.Ships.Length; i++) { ref var q = ref S.B.S[i]; var p = S.At[i].Origin; int hot = 0; for (int k = S.Ships[i].MO; k < S.Ships[i].MO + S.Ships[i].MN; k++) if (S.B.Tick - S.B.M[k].FiredAt < 80) hot++; GD.Print($"{i} {S.Ships[i].Name} 方{S.Ships[i].Fac} {p.X:0},{p.Z:0} 朝{q.P.Dir:0.00} 炮{hot} {q.S}"); } }
        else { var S = _m.Stage; for (int i = 0; i < S.Units.Length; i++) { ref var q = ref S.B.U[i]; if (q.State == Sim.UState.Wait || q.N < 1) continue; GD.Print($"{i} {S.Units[i].Name} {q.N}人 {q.X:0},{q.Z:0} 朝{q.Dir:0.00} 速{q.Speed:0.0} {q.Form} {q.State} {(q.Charge ? "冲 " : "")}{(q.Engaged ? "拼 " : "")}{(S.T - q.ShotT < 6 ? "打" : "")}"); } }
    }
}