using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.View;

// 特效用的光、天色、雾、风、土色。特效是不受光照的材质，自己算光，所以每帧把这些数填进各个材质。
// 天气表和早晚夜的乘数照抄网页版 view.js、tod.js；场景里有平行光时太阳颜色以它为准，免得和天空部件对不上
public sealed class FxEnv
{
    public Vector3 Sun, SunC, Zen, Hor, Gnd = new(.17f, .155f, .115f), FgC, Glo = new(1.05f, .96f, .80f), Wind, Dst = new(.62f, .52f, .40f), Soi = new(.225f, .162f, .099f); public Vector4 Fg; // Wind 是贴近地面、人这么高处的风：气象上说的风在十米高，近地只有六成；热烟带一点上升
    public float Dry = .2f, Time; public string Region = "eu";
    static readonly Dictionary<string, float> DryOf = new() { ["des"] = 1, ["dry"] = 1, ["med"] = .75f, ["mes"] = .8f, ["loe"] = .85f, ["veld"] = .8f, ["step"] = .6f, ["mx"] = .7f, ["and"] = .6f, ["cri"] = .6f, ["nch"] = .5f, ["snow"] = .4f, ["eu"] = .22f, ["aut"] = .10f, ["win"] = .12f, ["eng"] = .10f, ["hol"] = .08f, ["sch"] = .12f, ["jp"] = .12f };
    DirectionalLight3D _dl; Node _root; int _look; readonly List<Rid> _mats = [];
    static readonly StringName NTm = "tm", NSun = "sun", NSunc = "sunc", NZen = "zen", NHor = "hor", NGnd = "gnd", NFgc = "fgc", NGlo = "glo", NFg = "fg";

    static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Open(Stage s)
    {
        _root = s.Root; var d = s.Land.Desc; string gp = Str(d, "gp") ?? Str(d, "st") ?? "eu"; Region = gp; Dry = DryOf.GetValueOrDefault(gp, .2f); if (s.Setup.Sky == Sky.Rain) Dry = 0; else if (s.Setup.Sky == Sky.Snow) Dry *= .3f;
        // 土色和尘色照这个地区的配色表（data/land/common.json），和地面、天空部件同一个来源
        var cm = LandData.Common(System.IO.Path.GetDirectoryName(s.Setup.MapFile)); var pal = cm.GetProperty("PAL").TryGetProperty(gp, out var e) ? e : cm.GetProperty("P0"); var so = Arr(d, "so") ?? Arr(pal, "so") ?? Arr(pal, "s"); if (so != null) Soi = V(so[0], so[1], so[2]) * 1.5f; if (Arr(pal, "r") is { } r) Dst = (V(r[0], r[1], r[2]) * 2.25f).Clamp(Vector3.Zero, V(.88f, .88f, .88f));
        (Fg, SunC, Zen, Hor, FgC) = s.Setup.Sky switch
        {
            Sky.Sun => (new Vector4(.45f, .30f, 0, 1), V(3.75f, 3.36f, 2.76f), V(.25f, .42f, .80f), V(.50f, .60f, .74f), V(.52f, .67f, .86f)),
            Sky.Clear => (new Vector4(1, 1, 0, 1), V(3.05f, 2.78f, 2.35f), V(.34f, .45f, .68f), V(.52f, .56f, .62f), V(.545f, .61f, .69f)),
            Sky.Mist => (new Vector4(17, 26, .93f, 0), V(1.10f, 1.04f, .94f), V(.62f, .65f, .69f), V(.62f, .635f, .64f), V(.66f, .675f, .68f)),
            Sky.Rain => (new Vector4(5, 5, .9f, 0), V(.72f, .73f, .74f), V(.44f, .48f, .54f), V(.44f, .47f, .50f), V(.44f, .47f, .50f)),
            Sky.Snow => (new Vector4(7, 8, .9f, 0), V(.95f, .97f, 1.0f), V(.58f, .62f, .69f), V(.60f, .63f, .67f), V(.60f, .63f, .67f)),
            _ => (new Vector4(2.2f, 1.4f, .82f, 0), V(1.02f, 1.02f, 1.0f), V(.56f, .60f, .66f), V(.56f, .58f, .60f), V(.54f, .57f, .60f))
        };
        float h = s.Setup.Hour, dawn = M0.Clamp01(1 - MathF.Abs(h - 6.2f) / 1.4f), dusk = M0.Clamp01(1 - MathF.Abs(h - 18.4f) / 1.5f), night = h < 5 || h > 20 ? 1 : h < 6 ? 6 - h : h > 19 ? h - 19 : 0; night = M0.Clamp01(night); dawn *= 1 - night; dusk *= 1 - night;
        void Mul(ref Vector3 c, Vector3 a, Vector3 b, Vector3 n) { c *= V(1, 1, 1).Lerp(a, dawn).Lerp(b, dusk).Lerp(n, night); }
        Mul(ref SunC, V(1, .74f, .55f), V(1.14f, .54f, .23f), V(.118f, .150f, .245f)); Mul(ref Zen, V(.70f, .74f, .86f), V(.58f, .56f, .65f), V(.135f, .150f, .165f)); Mul(ref Hor, V(.98f, .88f, .88f), V(1.06f, .66f, .50f), V(.098f, .120f, .155f)); Mul(ref FgC, V(1.02f, .90f, .84f), V(1.04f, .66f, .48f), V(.060f, .075f, .104f)); Mul(ref Gnd, V(.66f, .66f, .72f), V(.60f, .52f, .50f), V(.11f, .12f, .14f)); Mul(ref Glo, V(1.16f, .86f, .64f), V(1.28f, .58f, .22f), V(.064f, .078f, .108f));
    }
    static float[] Arr(System.Text.Json.JsonElement e, string k) => e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Array && v.GetArrayLength() >= 3 ? [v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()] : null;
    static string Str(System.Text.Json.JsonElement e, string k) => e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;

    public void Use(Rid mat) => _mats.Add(mat);
    static DirectionalLight3D Find(Node n) { if (n is DirectionalLight3D d) return d; foreach (var c in n.GetChildren()) if (Find(c) is { } r) return r; return null; }

    public void Frame(Stage s, float time)
    {
        Time = time; Sun = s.Sun; Wind = s.Wind * .62f + new Vector3(0, .08f, 0); if (_dl != null && !GodotObject.IsInstanceValid(_dl)) _dl = null; if (_dl == null && _look < 90 && _look++ % 15 == 0) _dl = Find(_root);
        if (_dl != null) { var c = _dl.LightColor.SrgbToLinear(); float e = _dl.Visible ? _dl.LightEnergy * 1.083f : 0; SunC = new Vector3(c.R, c.G, c.B) * e; Sun = _dl.GlobalBasis.Z; }
        foreach (var m in _mats) { RenderingServer.MaterialSetParam(m, NTm, time); RenderingServer.MaterialSetParam(m, NSun, Sun); RenderingServer.MaterialSetParam(m, NSunc, SunC); RenderingServer.MaterialSetParam(m, NZen, Zen); RenderingServer.MaterialSetParam(m, NHor, Hor); RenderingServer.MaterialSetParam(m, NGnd, Gnd); RenderingServer.MaterialSetParam(m, NFgc, FgC); RenderingServer.MaterialSetParam(m, NGlo, Glo); RenderingServer.MaterialSetParam(m, NFg, Fg); }
    }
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
