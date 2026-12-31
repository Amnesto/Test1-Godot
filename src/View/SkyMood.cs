using System;
using System.Text.Json;
using Era.Sim;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.View;

// 某种天气、某个时刻的天光。颜色线性。数值照抄网页版 view.js 的天气表和 tod.js 的早晚夜倍数，中间的时刻连续过渡；傍晚的太阳没有网页版那么红，不然田地像火星
public readonly struct Mood
{
    public readonly Vector3 Sun, SunC, Zen, Hor, Gnd, FgC, Glo, Disc, TwA, TwB; public readonly Vector4 Fg; public readonly float Clear, El, Twi, Night, Turn; public readonly string Photo; // El 太阳或月亮的高度，度；Twi 霞光几成；Turn 天空照片转多少圈
    static readonly Vector3 Noon = new Vector3(-.55f, .60f, .50f).Normalized();     // 天空照片里太阳的方向，离地 39 度
    readonly record struct Tone(Vector3 C, Vector3 Z, Vector3 H, Vector3 F, Vector3 G, Vector3 Gl, Vector3 Di, Vector3 A, Vector3 B, float Fog);
    static Vector3 V(float a, float b, float c) => new(a, b, c); static readonly Vector3 One = new(1, 1, 1);
    static readonly Tone Day = new(One, One, One, One, One, V(1.05f, .96f, .80f), V(1, .9f, .72f), default, default, 1);
    static readonly Tone Dawn = new(V(1.00f, .74f, .55f), V(.70f, .74f, .86f), V(.98f, .88f, .88f), V(1.02f, .90f, .84f), V(.66f, .66f, .72f), V(1.16f, .86f, .64f), V(1, .70f, .46f), V(.88f, .57f, .42f), V(.50f, .45f, .56f), 2.1f);
    static readonly Tone Dusk = new(V(1.10f, .62f, .36f), V(.58f, .56f, .65f), V(1.06f, .66f, .50f), V(1.04f, .66f, .48f), V(.60f, .52f, .50f), V(1.28f, .58f, .22f), V(1, .40f, .12f), V(1.0f, .40f, .11f), V(.68f, .33f, .27f), 1.15f);
    static readonly Tone Dark = new(V(.118f, .150f, .245f), V(.135f, .150f, .165f), V(.098f, .120f, .155f), V(.060f, .075f, .104f), V(.11f, .12f, .14f), V(.064f, .078f, .108f), V(.135f, .140f, .145f), default, default, 1);
    static readonly float[] Hour = [0, 5, 6.2f, 8, 10, 12, 14, 16, 17.4f, 18.4f, 19.5f, 20.5f, 24], Elev = [-30, -5, 9, 25, 37, 38.99f, 38, 27, 16, 8, -1, -8, -30], Azim = [20, 96, 106.7f, 150, 195, 227.7f, 236, 245, 251, 255.4f, 262, 268, 300];

    static float Key(float[] v, float h) { int i = 1; while (i < Hour.Length - 1 && Hour[i] < h) i++; float t = Math.Clamp((h - Hour[i - 1]) / (Hour[i] - Hour[i - 1]), 0, 1); return Mathf.Lerp(v[i - 1], v[i], t); }
    static Tone Mix(in Tone a, in Tone b, float t) => new(a.C.Lerp(b.C, t), a.Z.Lerp(b.Z, t), a.H.Lerp(b.H, t), a.F.Lerp(b.F, t), a.G.Lerp(b.G, t), a.Gl.Lerp(b.Gl, t), a.Di.Lerp(b.Di, t), t > 0 ? b.A : a.A, t > 0 ? b.B : a.B, Mathf.Lerp(a.Fog, b.Fog, t));

    // 一种天气的底子：雾（近处浓度、远处浓度、天幕遮蔽、日晕与云影）、太阳、天顶、天边、雾色、地面或水面反上来的光。海上的由 SeaLight 给
    public readonly record struct Base(Vector4 Fg, Vector3 Sun, Vector3 Zen, Vector3 Hor, Vector3 Haze, Vector3 Gnd);

    // pal 是地貌配色（common.json 的 PAL），里面的 l 是当地晴天的天光；给了 sea 就全用它的，不看 pal
    public Mood(Sky sky, float hour, JsonElement pal, Base? sea = null)
    {
        (Fg, SunC, Zen, Hor, FgC) = sky switch
        {
            Sky.Sun => (new Vector4(.45f, .30f, 0, 1), V(3.75f, 3.36f, 2.76f), V(.25f, .42f, .80f), V(.50f, .60f, .74f), V(.52f, .67f, .86f)),
            Sky.Clear => (new Vector4(1, 1, 0, 1), V(3.05f, 2.78f, 2.35f), V(.34f, .45f, .68f), V(.52f, .56f, .62f), V(.545f, .61f, .69f)),
            Sky.Mist => (new Vector4(17, 26, .93f, 0), V(1.10f, 1.04f, .94f), V(.62f, .65f, .69f), V(.62f, .635f, .64f), V(.66f, .675f, .68f)),
            Sky.Rain => (new Vector4(5, 5, .9f, 0), V(.72f, .73f, .74f), V(.44f, .48f, .54f), V(.44f, .47f, .50f), V(.44f, .47f, .50f)),
            Sky.Snow => (new Vector4(7, 8, .9f, 0), V(.95f, .97f, 1.0f), V(.58f, .62f, .69f), V(.60f, .63f, .67f), V(.60f, .63f, .67f)),
            _ => (new Vector4(2.2f, 1.4f, .82f, 0), V(1.02f, 1.02f, 1.0f), V(.56f, .60f, .66f), V(.56f, .58f, .60f), V(.54f, .57f, .60f))
        };
        bool fine = sky is Sky.Sun or Sky.Clear; Clear = sky == Sky.Sun ? 1 : 0; Photo = sky == Sky.Sun ? "sunny" : sky == Sky.Clear ? "broken" : "over";
        if (sea is { } B) { Fg = B.Fg; SunC = B.Sun; Zen = B.Zen; Hor = B.Hor; FgC = B.Haze; } else if (fine && pal.TryGetProperty("l", out var l)) { SunC = Vec(l[0]); Zen = Vec(l[1]); Hor = Vec(l[2]); FgC = Vec(l[3]); }
        hour = ((hour % 24) + 24) % 24; float el = Key(Elev, hour), az = Mathf.DegToRad(Key(Azim, hour)); Twi = Mathf.SmoothStep(0, 1, Math.Clamp((24 - el) / 14, 0, 1)); Night = Mathf.SmoothStep(0, 1, Math.Clamp((3.5f - el) / 8, 0, 1));
        var tw = hour < 12 ? Dawn : Dusk; var q = Mix(Mix(Day, tw, Twi), Dark, Night); float ov = fine ? 1 : Mathf.Lerp(Mathf.Lerp(1, .75f, Twi), .55f, Night);
        bool moon = Night > .5f; El = moon ? 39 : Math.Max(el, 1.5f); if (moon) Sun = Noon; else { float e = Mathf.DegToRad(El); Sun = new Vector3(MathF.Sin(az) * MathF.Cos(e), MathF.Sin(e), -MathF.Cos(az) * MathF.Cos(e)); } Turn = (MathF.Atan2(Noon.X, -Noon.Z) - MathF.Atan2(Sun.X, -Sun.Z)) / MathF.Tau;
        // 太阳落下去的时候变暗，月亮再亮起来。月光在各种天气底子上统一成一个冷色
        if (moon) { float b = SunC.Z * Dark.C.Z * ov * Mathf.SmoothStep(.5f, 1, Night); SunC = new Vector3(b * .72f, b * .84f, b); } else SunC = SunC * q.C * ov * Mathf.SmoothStep(-2, 5, el);
        Zen *= q.Z; Hor *= q.H; FgC *= q.F; Gnd = (sea?.Gnd ?? V(.17f, .155f, .115f)) * q.G; Glo = q.Gl; Disc = q.Di; TwA = tw.A; TwB = tw.B; Twi *= 1 - Night; Fg = new Vector4(Fg.X * q.Fog, Fg.Y * q.Fog, Fg.Z, Fg.W);
    }
    static Vector3 Vec(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    public Vector3 Amb(Vector3 n) { var c = n.Y > 0 ? Hor.Lerp(Zen, n.Y * .62f) : Hor.Lerp(Gnd, -n.Y); return c + Hor * .10f * Math.Max(n.Dot(new Vector3(Sun.X, 0, Sun.Z).Normalized()), 0); }

    // ---- 和 sky.gdshader 里 sky_col 同一套算法，只为了算照片的低频部分 ----
    static float S(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static Vector3 Mx(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
    Vector3 Sample(byte[] px, int w, int h, Vector3 d)
    {
        float el = Mathf.RadToDeg(MathF.Asin(Math.Clamp(d.Y, -1, 1))), az = MathF.Atan2(d.X, -d.Z) / MathF.Tau + Turn; if (el > 0) el = el < El ? el * 39 / El : Mathf.Lerp(39, 90, (el - El) / (90 - El)); az -= MathF.Floor(az); int i = Math.Min(w - 1, (int)(az * w)), j = Math.Clamp((int)((90 - el) / 94 * h), 0, h - 1), k = (j * w + i) * 3;
        var p = new Vector3(px[k], px[k + 1], px[k + 2]) / 255; var c = p * p * 1.8f; float L = c.Dot(V(.3f, .5f, .2f)), cl = S(.58f, .90f, c.X / Math.Max(c.Z, 1e-3f)), e = Math.Max(d.Y, 0), s = Math.Max(d.Dot(Sun), 0);
        if (Twi > 0)
        {
            float a = new Vector2(d.X + 1e-4f, d.Z + 1e-4f).Normalized().Dot(new Vector2(Sun.X, Sun.Z).Normalized()) * .5f + .5f; var lo = Mx(V(.25f, .23f, .30f), TwA, a * a * a); var mi = Mx(V(.24f, .26f, .36f), TwB, a * a); var sk = Mx(lo, mi, S(0, .20f, e)); sk = Mx(sk, V(.12f, .17f, .30f), S(.10f, .72f, e));
            var cc = Mx(Mx(V(.15f, .145f, .19f), V(.36f, .29f, .33f), S(.15f, 1.2f, L)), Mx(TwB * .42f, TwA * 1.25f + V(.10f, .10f, .10f), S(.12f, 1.1f, L)), a * a * (1 - .45f * S(.2f, .9f, e))); c = Mx(c, Mx(sk, cc, cl * .95f) + Glo * MathF.Pow(s, 14) * .22f, Twi);
        }
        if (Night > 0) { var sk = Mx(V(.014f, .020f, .036f), V(.0045f, .0075f, .018f), S(0, .7f, e)) + Disc * MathF.Pow(s, 18) * .10f; var cc = V(.026f, .031f, .043f) * (.25f + L) + Disc * L * MathF.Pow(s, 10) * .16f; c = Mx(c, Mx(sk, cc, cl * .92f), Night); }
        return Mx(c, FgC * (1.12f + .16f * (p.Z - .6f)), S(.80f, .93f, Fg.Z) * .93f);
    }

    // 反射贴图最粗的一级是余弦加权平均。让它正好等于 Amb：先求照片自己的零、一、二阶分量，再换成 Amb 反推出来的分量
    public void Fit(byte[] px, int w, int h, out Vector3 c0, out Vector3 cx, out Vector3 cy, out Vector3 cz, out Vector3 c2)
    {
        c0 = cx = cy = cz = c2 = default; const int NE = 32, NA = 64;
        for (int j = 0; j < NE; j++) for (int i = 0; i < NA; i++) { float y = 1 - (j + .5f) * 2 / NE, r = MathF.Sqrt(1 - y * y), a = (i + .5f) * MathF.Tau / NA; var d = new Vector3(r * MathF.Sin(a), y, -r * MathF.Cos(a)); var c = y > 0 ? Sample(px, w, h, d) : Gnd * 1.2f; c0 += c; cx += c * d.X * 3; cy += c * y * 3; cz += c * d.Z * 3; c2 += c * (y * y * 1.5f - .5f) * 5; }
        float k = 1f / (NE * NA); c0 *= k; cx *= k; cy *= k; cz *= k; c2 *= k;
        // Amb(n) = Hor + B·y + E·|y| + 朝太阳那边多一点；|y| ≈ 1/2 + 5/8·P2(y)。余弦加权把一阶乘 2/3、二阶乘 1/4
        var B = (Hor.Lerp(Zen, .62f) - Gnd) * .5f; var E = (Hor.Lerp(Zen, .62f) + Gnd) * .5f - Hor; var sh = new Vector3(Sun.X, 0, Sun.Z).Normalized();
        c0 = Hor * 1.025f + E * .5f - c0; cy = B * 1.5f - cy; c2 = E * 2.5f - c2; cx = Hor * .075f * sh.X - cx; cz = Hor * .075f * sh.Z - cz;
    }
}
