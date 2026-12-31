using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 一次开机连拍很多张海：每张可以换海图、天气、时刻、风、机位，拼成一张大图。
// dev=SeaWaterView list=清单.json [out=目录] [name=图名] [cell=960x540] [cols=2] [gap=30 每张等几帧] [hull=1 摆真的船壳，不用方块船] [say=1 打印风浪和船速]
// 清单一项：{"n":"名字","sea":"1","side":"fr:nap,gb:nap","wind":"20","hour":"12","sky":"Sun","t":"60","q":"2","ship":"0,320,.7,12"}，或 "cam":"x,y,z","look":"x,y,z"（世界坐标；look 写 "@号" 就是对着那条船，cam 写 "@号,左,上,前" 是船坐标），"fov":"40"，"under":"1" 水下，"plane":"1" 跟飞机，"run":"5" 拍之前先真的走几秒，"shore":"第几座镇子,镜头高,离岸(负的在海上),往旁边挪" 看岸
public sealed class SeaWaterView : IDev
{
    Main _m; List<Dictionary<string, string>> _q; int _at = -1, _due, _n, _cols, _cw, _ch, _gap, _page; string _out, _name; Image _sheet; readonly List<Image> _im = [];
    static readonly string[] Keys = ["sea", "side", "wind", "hour", "sky", "seed", "t", "q", "min", "sep", "speed", "pause", "vstub", "stub", "parts", "fog"];
    public void Start(Main m)
    {
        _m = m; if (m.Args.TryGetValue("foamtex", out var ft)) { using var fi = SeaFoam.Sheet(); fi.SaveJpg(ft, .93f); m.GetTree().Quit(); _q = []; return; } _q = [.. JsonDocument.Parse(File.ReadAllBytes(m.Arg("list", ""))).RootElement.EnumerateArray().Select(e => e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.GetRawText()))]; if (m.Args.TryGetValue("only", out var o)) { var w = o.Split(','); _q = [.. _q.Where(x => w.Contains(x["n"]))]; }
        var c = m.Arg("cell", "960x540").Split('x'); _cw = int.Parse(c[0]); _ch = int.Parse(c[1]); _cols = (int)m.Num("cols", 2); _gap = (int)m.Num("gap", 30); _out = m.Arg("out", "shots"); _name = m.Arg("name", "sea"); Directory.CreateDirectory(_out); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); m.GetWindow().Size = new Vector2I(_cw, _ch); Next();
    }
    static string Key(Dictionary<string, string> d) => string.Join("|", Keys.Select(k => d.GetValueOrDefault(k, "")));
    void Next()
    {
        var old = _at >= 0 ? _q[_at] : null; if (++_at >= _q.Count) { Sheet(); _m.GetTree().Quit(); return; } var q = _q[_at]; _due = _n + _gap;
        if (old == null || Key(old) != Key(q)) { _m.Sea?.Close(); foreach (var k in Keys) if (q.TryGetValue(k, out var v)) _m.Args[k] = v; else if (k != "vstub" && k != "parts") _m.Args.Remove(k); _m.Args["shot"] = "x"; _m.BeginSea(_m.SeaArgs()); _m.Args.Remove("shot"); if (_m.Args.ContainsKey("hull")) SeaWaterHulls.Put(_m.Sea); }
        var s = _m.Sea; s.Host.Speed = _m.Num("speed", 1); _m.Cam.Fov = float.Parse(q.GetValueOrDefault("fov", "40"), CultureInfo.InvariantCulture); if (q.TryGetValue("run", out var rs)) _due = _n + (int)(float.Parse(rs, CultureInfo.InvariantCulture) * 60);
        if (q.TryGetValue("shore", out var sh)) { s.Rig = null; var v = sh.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); if (!Shore(s, (int)v[0], out var p, out float az)) { GD.Print(q["n"] + " 没有岸"); return; } var o = new Vector3(MathF.Sin(az), 0, -MathF.Cos(az)); var side = new Vector3(-o.Z, 0, o.X); var c = p + o * v[2] + side * (v.Length > 3 ? v[3] : 0); c.Y = MathF.Max(v[1], (SeaRelief.Of(s.Map)?.Y(c.X, c.Z) ?? 0) + 2); _m.Cam.Near = .3f; _m.Cam.LookAtFromPosition(c, p + o * 60 + Vector3.Up * 4); return; }
        if (q.ContainsKey("cam")) { s.Rig = null; Aim(q); return; }
        var rig = s.Rig = new SeaCam(_m.Cam); rig.Open(s); var a = q.GetValueOrDefault("ship", "0,320,.7,12").Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); int id = Math.Clamp((int)a[0], 0, s.Ships.Length - 1); s.Host.Paused = true; s.Frame(0); s.Host.Paused = q.ContainsKey("pause"); var at = s.At[id].Origin;
        if (q.ContainsKey("under")) { rig.Jump(at.X, at.Z, a[1], s.Ships[id].P.Dir + a[2], a[3] * MathF.PI / 180); rig.Dive(id); rig.Td = a[1]; rig.Tpitch = a[3] * MathF.PI / 180; } else { rig.Jump(at.X, at.Z, a[1], s.Ships[id].P.Dir + a[2], a[3] * MathF.PI / 180); rig.Follow = id; }
        if (q.ContainsKey("plane") && s.B.Planes.N > 0) rig.FollowPlane(s.B.Planes[0].Id);
    }
    // 岸：第 k 座镇子那个方位；没有镇子就转着找第 k 块地
    static bool Shore(SeaStage s, int k, out Vector3 p, out float az)
    {
        p = default; az = 0; var r = SeaRelief.Of(s.Map); if (r == null) return false; var raw = s.Map.Def.Raw; if (raw.ValueKind == JsonValueKind.Object && raw.TryGetProperty("tw", out var tw) && tw.GetArrayLength() > k && k >= 0) { az = Mathf.DegToRad(tw[k][0].GetSingle()); if (r.Shore(tw[k][0].GetSingle(), 0, out p)) return true; }
        int n = 0; for (int b = 0; b < 360; b += 15) if (r.Shore(b, 0, out p) && n++ >= Math.Abs(k)) { az = Mathf.DegToRad(b); return true; } return false;
    }
    void Aim(Dictionary<string, string> q)
    {
        var s = _m.Sea; float[] F(string[] w, int i) => [.. w.Skip(i).Select(x => float.Parse(x, CultureInfo.InvariantCulture))]; var c = q["cam"].Split(','); Vector3 at, to; if (c[0][0] == '@') { var v = F(c, 1); at = s.At[int.Parse(c[0][1..])] * new Vector3(v[0], v[1], v[2]); } else { var v = F(c, 0); at = new(v[0], v[1], v[2]); }
        var l = q.GetValueOrDefault("look", "0,0,0").Split(','); if (l[0][0] == '@') { var v = l.Length > 1 ? F(l, 1) : [0, 5, 0]; to = s.At[int.Parse(l[0][1..])] * new Vector3(v[0], v[1], v[2]); } else { var v = F(l, 0); to = new(v[0], v[1], v[2]); }
        if (q.ContainsKey("ride")) at.Y += s.WaterY(at.X, at.Z); _m.Cam.LookAtFromPosition(at, to); _m.Cam.Near = .3f;
    }
    public void Frame(double dt)
    {
        _n++; if (_at < 0 || _at >= _q.Count) return; var q = _q[_at]; if (q.ContainsKey("cam") && _m.Sea != null && _m.Sea.At.Length > 0) Aim(q); if (_n < _due) return;
        if (_m.Args.ContainsKey("check")) GD.Print(q["n"] + " " + _m.Sea.Part<SeaWake>()?.Check()); if (_m.Args.ContainsKey("say")) GD.Print($"{q["n"]} 风 {MathF.Sqrt(_m.Sea.Env.Wind.X * _m.Sea.Env.Wind.X + _m.Sea.Env.Wind.Z * _m.Sea.Env.Wind.Z):F1} 浪高 {_m.Sea.Env.Waves.Hs:F2} 能见 {_m.Sea.Env.Vis:F0} 天 {_m.Sea.Sky} {_m.Sea.Hour:F1} 点；船速 " + string.Join(" ", _m.Sea.B.S.Take(6).Select(b => b.V.ToString("F1")))); var im = _m.GetViewport().GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); if (q.ContainsKey("cover")) GD.Print($"{q["n"]} 白沫盖住 {White(im) * 100:F2}%，该有 {SeaWater.Caps(MathF.Sqrt(_m.Sea.Env.Wind.X * _m.Sea.Env.Wind.X + _m.Sea.Env.Wind.Z * _m.Sea.Env.Wind.Z)) * 100:F2}%"); if (_m.Args.ContainsKey("each")) im.SaveJpg(Path.Combine(_out, q["n"] + ".jpg"), .93f); if (im.GetWidth() != _cw) im.Resize(_cw, _ch, Image.Interpolation.Lanczos); _im.Add(im); if (_im.Count == (int)_m.Num("per", 4)) Sheet(); Next();
    }
    // 正往下看时一张画里白的占几成：比水面的中位数亮出一截的算白，亮得半半拉拉的算半个
    public static float White(Image im) { var d = im.GetData(); int n = d.Length / 3; var h = new int[256]; for (int i = 0; i < n; i++) h[d[i * 3 + 1]]++; int med = 0; for (int c = 0; c < n * 3 / 10; med++) c += h[med]; float w = 0; for (int v = 0; v < 256; v++) w += h[v] * Math.Clamp((v - med - 14) / 70f, 0, 1); return w / n; }
    void Sheet()
    {
        if (_im.Count == 0) return; int c = Math.Min(_cols, _im.Count), r = (_im.Count + c - 1) / c; _sheet = Image.CreateEmpty(c * _cw, r * _ch, false, Image.Format.Rgb8); for (int i = 0; i < _im.Count; i++) { _sheet.BlitRect(_im[i], new Rect2I(0, 0, _cw, _ch), new Vector2I(i % c * _cw, i / c * _ch)); _im[i].Dispose(); }
        _im.Clear(); var f = Path.Combine(_out, $"{_name}{_page++}.jpg"); _sheet.SaveJpg(f, .92f); _sheet.Dispose(); GD.Print("存好 " + f);
    }
    public void Close() { }
}
