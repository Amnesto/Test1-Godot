using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Io;

namespace Era.Sim.Sea;

// 船艉彩绘和旗的图（data/sea/tex/，tools/sea/bake/tex.mjs 画的）。这里不碰 Godot：图给 WebP 原文，画面自己解；船名在解开的像素上写
// 船艉图贴在材质 4 的三角上，贴图坐标取 (u, 1−v)；左边 72% 是船艉，右边 28% 是侧廊；窗玻璃那里 A 是 .4–.5，别处是 1
public sealed class SeaTex
{
    public sealed class Pic { public string File; public int W, H; public float X, Y, MaxH, MaxW, MinH; public byte R, G, B; }   // X Y 名字的中心，MaxH 字号，MaxW 最宽，MinH 最小字号（都是占图宽、图高的几分之几）；R G B 名字的金色，sRGB
    readonly Pak _s, _f; readonly Dictionary<string, Dictionary<string, Pic>> _ship = []; readonly Dictionary<string, (int w, int h, float zi)> _flag = []; readonly Dictionary<string, string> _ens = [];
    readonly byte[] _a; readonly int _aw, _ah, _gh, _gb; readonly float _em, _mid; readonly Dictionary<char, (int x, int y, float w)> _g = [];

    static readonly Lazy<SeaTex> _get = new(() => { string d = Path.Combine(Paths.Data, "sea", "tex"), a = Path.Combine(d, "stern.prc"), b = Path.Combine(d, "flags.prc"); return File.Exists(a) && File.Exists(b) ? new SeaTex(Pak.Read(File.ReadAllBytes(a)), Pak.Read(File.ReadAllBytes(b))) : null; });
    // 没有这两个包返回空
    public static SeaTex Get => _get.Value;

    SeaTex(Pak s, Pak f)
    {
        _s = s; _f = f; var P = new Dictionary<string, Pic>(); static byte Hx(string c, int i) => Convert.ToByte(c.Substring(i, 2), 16);
        foreach (var e in s.Json.GetProperty("pic").EnumerateObject()) { var n = e.Value.GetProperty("name"); var c = e.Value.GetProperty("g").GetString(); P[e.Name] = new Pic { File = e.Name, W = e.Value.GetProperty("w").GetInt32(), H = e.Value.GetProperty("h").GetInt32(), X = n[0].GetSingle(), Y = n[1].GetSingle(), MaxH = n[2].GetSingle(), MaxW = n[3].GetSingle(), MinH = n[4].GetSingle(), R = Hx(c, 1), G = Hx(c, 3), B = Hx(c, 5) }; }
        foreach (var e in s.Json.GetProperty("ship").EnumerateObject()) _ship[e.Name] = e.Value.EnumerateObject().ToDictionary(q => q.Name, q => P[q.Value.GetString()]);
        // 与旧战列舰同型的船共享空白船尾，船名在绘制时按各国名册填写。
        foreach (var t in SeaDb.Get.Ships)
            if (t.Raw.ValueKind == JsonValueKind.Object && t.Raw.TryGetProperty("sternBase", out var src))
                _ship[t.Key] = _ship[src.GetString()];
        // em 是字体里一个全身的大小，和古典时代的键同名而已；用 nameof 取，免得自检当成规则里写了年代
        var L = s.Json.GetProperty("letters"); _a = s.Get("letters"); _aw = L.GetProperty("w").GetInt32(); _ah = L.GetProperty("rows").GetInt32(); _gh = L.GetProperty("h").GetInt32(); _gb = L.GetProperty("base").GetInt32(); float em = L.GetProperty(nameof(em)).GetSingle(); _em = em; _mid = L.GetProperty("mid").GetSingle(); var C = L.GetProperty("chars").GetString(); int k = 0; foreach (var e in L.GetProperty("at").EnumerateArray()) _g[C[k++]] = (e[0].GetInt32(), e[1].GetInt32(), e[2].GetSingle());
        foreach (var e in f.Json.GetProperty("flag").EnumerateObject()) _flag[e.Name] = (e.Value[0].GetInt32(), e.Value[1].GetInt32(), e.Value[2].GetSingle());
        foreach (var p in Directory.GetFiles(Path.Combine(Paths.Data, "sea", "tex"), "*.png"))
        {
            var key = Path.GetFileNameWithoutExtension(p);
            // 长方海旗上的斜十字等跨越整幅，不作局部翻字。
            _flag[key] = (768, 448, key is "srE" or "ssE" or "noE" or "ziE" ? 0 : key == "uqE" ? 1 : .84f);
        }
        _flag["ukr"] = (144, 96, 0); _flag["irn"] = (168, 96, 0);
        foreach (var e in f.Json.GetProperty("ens").EnumerateObject()) if (e.Value.GetString() is { } v && v != "-") _ens[e.Name] = v;
    }

    // 这种船有没有船艉图；paint 是漆的名字（db.json 的 PAINT：gb vic fy fr2…），没有这种漆就用第一张。只有十六世纪以后的木帆船有，别的船材质 4 的三角按素色画
    public Pic Stern(string ship, string paint = "") => !_ship.TryGetValue(ship, out var d) ? null : paint != null && d.TryGetValue(paint, out var p) ? p : d.Values.First();
    public IEnumerable<string> SternShips => _ship.Keys; public IEnumerable<string> Paints(string ship) => _ship.TryGetValue(ship, out var d) ? d.Keys : [];
    public byte[] Webp(Pic p) => _s.Get(p.File);

    // 旗：k 是旗号（gbE jpN…，"p:gbE" 是长旒，"pen penF penS" 是老帆船的英法西长旒，"a:gbE" 将旗和国旗同一张）。zi 不是 0 的旗上有字，字块左右的中线在图宽的这个位置，从背面看要绕它翻回来
    public string Ensign(string nation) => _ens.GetValueOrDefault(nation) ?? (nation switch
    {
        "ua" or "ya" => "us50", "ub" or "yb" => "gbE", "ur" or "yr" => "ruE", "uc" or "yc" => "cnP",
        "gs" => "gsR", "gt" => "gtR", "gc" => "cuE", "gv" => "gvE", "gm" => "gmR",
        "rc" => "rcE", "rh" => "rhE",
        "rw" => "rwE", "rl" => "rlE", "rd" => "rdE",
        "eb" => "ebE", "hj" => "hjE", "hk" => "hkE", "lv" => "lvE",
        "pl" => "plE", "tq" => "tqE", "tm" => "tmE", "sr" => "srE", "ss" => "ssE",
        "no" => "noE", "ni" => "niE",
        "vf" or "zf" or "uf" => "frC", "zi" => "ziE", "uq" => "uqE",
        "gw" => "wuE", "qi" or "gq" => "qiE", "yk" => "ukr", "yp" => "irn", _ => null
    });   // 哪个国家挂哪面；空是不挂旗
    string Real(string k) => k.StartsWith("a:") ? _flag.ContainsKey(k[2..]) ? k[2..] : "burgE" : k;
    public bool HasFlag(string k) => _flag.ContainsKey(Real(k)); public IEnumerable<string> Flags => _flag.Keys;
    public (int w, int h, float zi) Flag(string k) => _flag[Real(k)];
    public byte[] FlagWebp(string k) => _f.Get(Real(k));

    // 单独一张 PNG 的旗；在包里的返回空
    public byte[] FlagPng(string k) { var f = Path.Combine(Paths.Data, "sea", "tex", Real(k) + ".png"); return File.Exists(f) ? File.ReadAllBytes(f) : null; }

    // "胜利|Victory" 取后一半；没有拉丁字母的名字不写（东方的船艉上不写名字）
    public static string Latin(string name) { if (name == null) return ""; var s = name[(name.LastIndexOf('|') + 1)..].ToUpperInvariant(); return s.Any(c => c is >= 'A' and <= 'Z') ? s : ""; }

    // 把船名写到解开的图上：px 是 RGBA 一字节一个，w h 可以是缩小过的图
    public void Name(byte[] px, int w, int h, Pic p, string name)
    {
        name = Latin(name); float em = 0; foreach (var c in name) if (_g.TryGetValue(c, out var g)) em += g.w / _em; if (em <= 0) return;
        float f = MathF.Max(p.MinH * h, MathF.Min(p.MaxH * h, p.MaxW * w / em)), k = _em / f, x = p.X * w - em * f / 2, y0 = p.Y * h + _mid / k - _gb / k; int n = k > 1.4f ? 4 : 3;
        foreach (var c in name)
        {
            if (!_g.TryGetValue(c, out var g)) continue; int a = Math.Max(0, (int)MathF.Floor(x - 4 / k)), b = Math.Min(w - 1, (int)MathF.Ceiling(x + (g.w + 4) / k)), t = Math.Max(0, (int)MathF.Floor(y0)), d = Math.Min(h - 1, (int)MathF.Ceiling(y0 + _gh / k));
            for (int v = t; v <= d; v++) for (int u = a; u <= b; u++)
            {
                float s = 0; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) s += At(g.x, g.y, g.w, (u + (i + .5f) / n - x) * k, (v + (j + .5f) / n - y0) * k); s /= n * n * 255f; if (s <= 0) continue;
                int o = (v * w + u) * 4; px[o] = Mix(px[o], p.R, s); px[o + 1] = Mix(px[o + 1], p.G, s); px[o + 2] = Mix(px[o + 2], p.B, s); px[o + 3] = Mix(px[o + 3], 255, s);
            }
            x += g.w / k;
        }
    }
    static byte Mix(byte a, byte b, float t) => (byte)MathF.Round(a + (b - a) * t);
    // 字模里 (gx,gy) 那个字、离字左边 x 离格子上边 y 的浓淡
    float At(int gx, int gy, float gw, float x, float y)
    {
        if (x < -5 || x > gw + 5 || y < 0 || y >= _gh - 1) return 0; x -= .5f; y -= .5f; int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float fx = x - i, fy = y - j; float P(int a, int b) { a += gx; b += gy; return b < gy || b >= gy + _gh || a < 0 || a >= _aw || b >= _ah ? 0 : _a[b * _aw + a]; }
        return (P(i, j) * (1 - fx) + P(i + 1, j) * fx) * (1 - fy) + (P(i, j + 1) * (1 - fx) + P(i + 1, j + 1) * fx) * fy;
    }
}
