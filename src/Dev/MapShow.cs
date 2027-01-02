using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 给地图拍照，不画兵：dev=MapShow maps=m014,m025 views=all,bridge,gate,wall,town,house out=目录 [hour=10 sky=Clear] [limit=每类最多几张] [gap=每张等几帧]
//   all 从南边高处看全图；bridge 每座桥侧面和桥头各一张；gate 城门；wall 城墙；town 房子最密的地方；house 每种房子一张
//   plan 正上方往下的平面图，存成 mNNN.webp（选图界面用的俯视图 data/land/plan 就是这么拍的；窗口要正方形）
//   也可以自己给机位：views=x:z:方位度:距离:俯角[:视野]
public sealed class MapShow : IDev
{
    Main _m; Queue<string> _maps; string _map; readonly List<(string n, Vector3 e, Vector3 l, float fov)> _v = []; int _i, _f, _due;
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // dev=MapShow sheet=目录 out=图.png：把目录里的 webp 平面图拼成一张大图看
    static void Sheet(string dir, string to)
    {
        var f = System.IO.Directory.GetFiles(dir, "*.webp").OrderBy(q => q).ToArray(); const int W = 16, D = 160; using var o = Image.CreateEmpty(W * D, (f.Length + W - 1) / W * D, false, Image.Format.Rgb8); for (int i = 0; i < f.Length; i++) { using var p = new Image(); p.LoadWebpFromBuffer(System.IO.File.ReadAllBytes(f[i])); p.Convert(Image.Format.Rgb8); p.Resize(D - 2, D - 2, Image.Interpolation.Lanczos); o.BlitRect(p, new(0, 0, D - 2, D - 2), new(i % W * D, i / W * D)); } o.SavePng(to);
    }
    public void Start(Main m) { _m = m; if (m.Args.TryGetValue("sheet", out var sd)) { Sheet(sd, m.Arg("out", "sheet.png")); _maps = []; m.GetTree().Quit(); return; } m.Args["shot"] = ""; m.Args["wait"] = "999999999"; m.Args["pause"] = "1"; m.Args["cam"] = "0,50,0"; if (!m.Args.ContainsKey("parts")) m.Args["parts"] = "Sky,Terrain,Water,Plant,House"; _maps = new(m.Arg("maps", "m000").Split(',')); Next(); }
    void Next()
    {
        if (_m.Stage != null) { _m.Stage.Close(); _m.Stage = null; GC.Collect(); } if (_maps.Count == 0) { _m.GetTree().Quit(); return; } _map = _maps.Dequeue(); _m.Args["map"] = _map; _m.Begin(_m.FromArgs()); _v.Clear(); _i = _f = 0; _due = 34; Plan(); Aim();
    }
    void Aim() { if (_i >= _v.Count) return; var q = _v[_i]; _m.Cam.Fov = q.fov; if (q.n == "plan") { _m.Cam.Far = MathF.Max(_m.Cam.Far, 3000); _m.Cam.LookAtFromPosition(q.e, q.l, Vector3.Forward); } else _m.Cam.LookAtFromPosition(q.e, q.l); }
    void Add(string n, float x, float z, float yaw, float dist, float el, float fov = 40, float up = 1.5f)
    {
        var g = _m.Stage.Ground; var l = new Vector3(x, g.Y(x, z) + up, z); float e = Mathf.DegToRad(el), a = Mathf.DegToRad(yaw); var p = l + new Vector3(MathF.Sin(a) * MathF.Cos(e), MathF.Sin(e), MathF.Cos(a) * MathF.Cos(e)) * dist; p.Y = MathF.Max(p.Y, g.Bare(p.X, p.Z) + 1.7f); _v.Add((n, p, l, fov));
    }
    static float Deg(float x, float z) => Mathf.RadToDeg(MathF.Atan2(x, z));
    void Plan()
    {
        var d = _m.Stage.Land; int lim = (int)_m.Num("limit", 3);
        foreach (var w in _m.Arg("views", "all,bridge,gate,wall,town").Split(','))
        {
            if (w.Contains(':')) { var q = w.Split(':').Select(F).ToArray(); Add($"at{_v.Count}", q[0], q[1], q[2], q[3], q[4], q.Length > 5 ? q[5] : 40); continue; }
            switch (w)
            {
                case "plan": { float y = _m.Num("high", 1500); _v.Add(("plan", new Vector3(0, y, 0), Vector3.Zero, 2 * Mathf.RadToDeg(MathF.Atan(Era.Ui.Plans.M / 2 / y)))); break; }
                case "all": Add("all", 0, 40, 0, 900, 38, 50); break;
                case "low": Add("low", 0, 0, 20, 420, 14, 50); break;
                case "bridge": foreach (var (b, i) in d.Bridges.Select((b, i) => (b, i)).Take(lim)) { float a = Deg(b.Nx, b.Nz); Add($"br{i}a", b.X, b.Z, a + 62, b.L * 2.1f + 16, 22); Add($"br{i}b", b.X + b.Nx * b.L * .6f, b.Z + b.Nz * b.L * .6f, a + 8, b.L + 15, 17); } break;
                case "gate": foreach (var (h, i) in d.Houses.Where(h => h.K == "gate").Select((h, i) => (h, i)).Take(lim)) { float a = Deg(h.S, h.C); Add($"gate{i}a", h.X, h.Z, a + 32, 46, 14, 42, 4); Add($"gate{i}b", h.X, h.Z, a + 180 + 30, 46, 26, 42, 4); } break;
                case "stair": foreach (var (h, i) in d.Houses.Where(h => h.Top is { St.Length: > 0 }).Select((h, i) => (h, i)).Take(lim)) { h.World(h.Top.St[0].U0, -h.D / 2 - 1, out float x, out float z); Add($"stair{i}", x, z, Deg(h.S, h.C) + 180 + 38, 15, 16, 55, h.H * .45f); h.World(0, 0, out x, out z); Add($"walk{i}", x, z, Deg(h.S, h.C) + 76, 11, 13, 60, h.H + 1); Add($"face{i}", x, z, Deg(h.S, h.C) + 20, 14, 6, 50, h.H * .5f); } break;
                case "wall": { var W = d.Houses.Where(h => h.K == "cwall").ToArray(); for (int i = 0; i < Math.Min(lim, W.Length); i++) { var h = W[(int)((i + .5f) * W.Length / Math.Min(lim, W.Length))]; Add($"wall{i}", h.X, h.Z, Deg(h.S, h.C) + 30 + i * 150, 42, 20, 45, 4); } break; }
                case "town":
                    { var H = d.Houses.Where(h => h.K is not ("cwall" or "gate" or "hog")).ToList(); for (int i = 0; i < lim && H.Count > 0; i++) { var c = H.MaxBy(h => H.Count(q => MathF.Abs(q.X - h.X) + MathF.Abs(q.Z - h.Z) < 70)); Add($"town{i}", c.X, c.Z, Deg(c.S, c.C) + 24, 72, 20, 42, 2); H.RemoveAll(q => MathF.Abs(q.X - c.X) + MathF.Abs(q.Z - c.Z) < 150); } break; }
                case "look": foreach (var g in d.Houses.Where(h => h.Look != null).GroupBy(h => h.Look)) { int n = 0; foreach (var h in g.OrderBy(q => d.Trees.Count(t => MathF.Abs(t.X - q.X) + MathF.Abs(t.Z - q.Z) < q.R + 9)).ThenBy(q => q.V).Take((int)_m.Num("looks", 3))) Add($"l_{g.Key}_{n++}", h.X, h.Z, Deg(h.S, h.C) + (n == 2 ? 205 : 28), h.R * 1.9f + 7, 14, 42, h.H * .5f); } break; // 现搭的房子，每种样子几座
                case "house": foreach (var g in d.Houses.GroupBy(h => (h.St, h.K)).Take((int)_m.Num("kinds", 12))) { var h = g.OrderBy(q => -q.R + MathF.Abs(q.X) * .001f).First(); Add($"h_{h.St}_{h.K ?? "x"}", h.X, h.Z, Deg(h.S, h.C) + 30, h.R * 2.3f + 9, 15, 42, h.H * .5f); } break;
                case "fort": foreach (var f in d.Forts.Take(lim)) Add($"fort{f.I}_{f.K}", f.X, f.Z, 28, MathF.Max(f.W, f.D) * 1.1f + 20, 24, 44, 2); break;
            }
        }
    }
    // 平面图提亮一点，山坡加上明暗（光从西北来），水描成蓝的，路和桥描浅
    void Ink(Image im)
    {
        im.Convert(Image.Format.Rgb8); var d = _m.Stage.Land; int S = Era.Ui.Plans.S; float q = Era.Ui.Plans.M / S; var p = im.GetData(); double sum = 0; foreach (byte b in p) sum += b; float k = Math.Clamp(118f / (float)(sum / p.Length), .9f, 1.5f); for (int j = 0; j < S; j++) for (int i = 0; i < S; i++)
            {
                float x = (i + .5f) * q - Era.Ui.Plans.M / 2, z = (j + .5f) * q - Era.Ui.Plans.M / 2; int o = (j * S + i) * 3; float r = p[o] * k, g = p[o + 1] * k, b = p[o + 2] * k; float sl = 1 + Math.Clamp((d.Bare(x + 5, z + 5) - d.Bare(x - 5, z - 5)) * .07f, -.3f, .22f); r *= sl; g *= sl; b *= sl; void Mix(float a, float R, float G, float B) { r += (R - r) * a; g += (G - g) * a; b += (B - b) * a; }
                bool on = false; foreach (var t in d.Bridges) { float u = (x - t.X) * t.Nx + (z - t.Z) * t.Nz, v = (x - t.X) * t.Nz - (z - t.Z) * t.Nx; if (MathF.Abs(u) < t.L + 3 && MathF.Abs(v) < MathF.Max(1.8f, t.W / 2)) on = true; } float w = on ? 9 : d.Shore(x, z); if (w < 1) Mix(.55f * Math.Clamp(1 - w, 0, 1), 62, 104, 128); float e = 9; foreach (var t in d.Roads) e = MathF.Min(e, t.L.At(x, z).D - MathF.Max(t.W, 1.6f)); if (on || e < 1.2f && w > 0) Mix(.5f * (on ? 1 : Math.Clamp(1.2f - e, 0, 1)), 214, 200, 170);
                p[o] = (byte)Math.Clamp(r, 0, 255); p[o + 1] = (byte)Math.Clamp(g, 0, 255); p[o + 2] = (byte)Math.Clamp(b, 0, 255);
            }
        im.SetData(S, S, false, Image.Format.Rgb8, p);
    }
    public void Frame(double dt)
    {
        if (_m.Stage == null) return; _f++; if (_i >= _v.Count) { Next(); return; } Aim(); if (_f < _due) return; if (_v[_i].n == "plan") { using var im = _m.GetViewport().GetTexture().GetImage(); im.Resize(Era.Ui.Plans.S, Era.Ui.Plans.S, Image.Interpolation.Lanczos); Ink(im); im.SaveWebp(System.IO.Path.Combine(_m.Arg("out", "shots"), _map + ".webp"), true, .88f); if (_m.Args.ContainsKey("old")) { using var o = Image.CreateFromData(Era.Ui.Plans.S, Era.Ui.Plans.S, false, Image.Format.Rgba8, Era.Ui.Plans.Raw(_map).Result); o.SavePng(System.IO.Path.Combine(_m.Arg("out", "shots"), _map + "_old.png")); im.SavePng(System.IO.Path.Combine(_m.Arg("out", "shots"), _map + "_new.png")); } _due = _f + 2; _i++; return; } _m.GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_m.Arg("out", "shots"), $"{_map}_{_v[_i].n}.jpg"), .92f); _due = _f + (int)_m.Num("gap", 14); _i++;
    }
}
