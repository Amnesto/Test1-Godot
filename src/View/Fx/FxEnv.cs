using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.View;

// 特效用的风、土色、尘色、太阳。光、天色、雾和别的材质同一份（shaders/globals.gdshaderinc，天空部件填）
public sealed class FxEnv
{
    public Vector3 Sun, SunC, Wind, Dst = new(.62f, .52f, .40f), Soi = new(.225f, .162f, .099f); // Wind 是贴近地面、人这么高处的风：气象上说的风在十米高，近地只有六成；热烟带一点上升
    public float Dry = .2f; public string Region = "eu"; bool _own;
    static readonly Dictionary<string, float> DryOf = new() { ["des"] = 1, ["dry"] = 1, ["med"] = .75f, ["mes"] = .8f, ["loe"] = .85f, ["veld"] = .8f, ["step"] = .6f, ["mx"] = .7f, ["and"] = .6f, ["cri"] = .6f, ["nch"] = .5f, ["snow"] = .4f, ["eu"] = .22f, ["aut"] = .10f, ["win"] = .12f, ["eng"] = .10f, ["hol"] = .08f, ["sch"] = .12f, ["jp"] = .12f };

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Open(Stage s)
    {
        var d = s.Land.Desc; string gp = Str(d, "gp") ?? Str(d, "st") ?? "eu"; Region = gp; Dry = DryOf.GetValueOrDefault(gp, .2f); if (s.Setup.Sky == Sky.Rain) Dry = 0; else if (s.Setup.Sky == Sky.Snow) Dry *= .3f;
        // 土色和尘色照这个地区的配色表（data/land/common.json），和地面、天空部件同一个来源
        var cm = LandData.Common(System.IO.Path.GetDirectoryName(s.Setup.MapFile)); var pal = cm.GetProperty("PAL").TryGetProperty(gp, out var e) ? e : cm.GetProperty("P0"); var so = Arr(d, "so") ?? Arr(pal, "so") ?? Arr(pal, "s"); if (so != null) Soi = V(so[0], so[1], so[2]) * 1.5f; if (Arr(pal, "r") is { } r) Dst = (V(r[0], r[1], r[2]) * 2.25f).Clamp(Vector3.Zero, V(.88f, .88f, .88f));
        // 开发小场景可能没有天空部件：自己把全局参数填上
        var sky = s.Part<SkyPart>(); var m = sky?.Mood ?? new Mood(s.Setup.Sky, s.Setup.Hour, SkyPart.Palette(s.Land)); _own = sky == null; if (_own) { Globals.Init(); Globals.Light(m, s.Wind); s.Sun = m.Sun; } Sun = m.Sun; SunC = m.SunC;
    }
    // 不从陆地图来的场面（海战）：天光和两种颜色直接给
    public void Open(in Mood m, Vector3 soil, Vector3 dust, float dry = 0) { Sun = m.Sun; SunC = m.SunC; Soi = soil; Dst = dust; Dry = dry; _own = false; }
    static float[] Arr(System.Text.Json.JsonElement e, string k) => e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Array && v.GetArrayLength() >= 3 ? [v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()] : null;
    static string Str(System.Text.Json.JsonElement e, string k) => e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;

    public void Frame(IScene s, float time) { Wind = s.Wind * .62f + new Vector3(0, .08f, 0); if (_own) Globals.Tick(time); }
}

// 小而快的随机数，只给画面和声音用
public struct Rnd
{
    uint _s; public Rnd(uint s) { _s = s * 747796405u + 2891336453u; if (_s == 0) _s = 1; }
    public float F() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s >> 8) * (1f / 16777216); }
    public float N() => F() * 2 - 1;                 // −1..1
    public float C() => F() - .5f;                   // −.5...5
    public float R(float a, float b) => a + (b - a) * F();
    public int I(int n) => (int)(F() * n);
}
