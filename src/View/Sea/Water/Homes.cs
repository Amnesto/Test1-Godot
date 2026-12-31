using System;
using System.Collections.Generic;
using System.Text.Json;
using Era.Sim;
using Godot;
using M = Era.View.Sea.Mason.M;
using F = Era.View.Sea.Mason.F;

namespace Era.View.Sea;

// 海边的镇子、炮台、码头、灯塔、神庙。海图说明里 tw 一项：方位、房子数、半径、样式、离岸多远；ft 炮台：方位、多大、样式、离岸。
// 样式 w 白墙红瓦 a 土坯平顶 s 石头平顶 j 黑瓦大檐 b 砖房 v 茅草 g 灰石板；城堡、棱堡还是混凝土炮位，栈桥还是起重机，看海图是哪一年
public sealed partial class SeaCoast
{
    static readonly string[] HomeTex = ["ground/plaster", "ground/brick", "ground/adobe", "ground/ashlar", "ground/rubble", "ground/plank", "ground/tile", "ground/slate", "ground/thatch", "ground/clay"];
    sealed record Style(int Wall, Vector3 W, int Roof, Vector3 R, float Pitch, int Win, int Sock);
    static Style St(string s) => s switch
    {
        "a" => new(Mason.Adobe, new(.36f, .25f, .15f), Mason.Adobe, new(.33f, .24f, .15f), 0, 1, Mason.Rubble), "s" => new(Mason.Plaster, new(.60f, .56f, .47f), Mason.Adobe, new(.50f, .45f, .36f), 0, 1, Mason.Ashlar), "j" => new(Mason.Plank, new(.20f, .155f, .11f), Mason.Slate, new(.060f, .064f, .068f), .62f, 3, Mason.Rubble),
        "b" => new(Mason.Brick, new(.26f, .135f, .085f), Mason.Tile, new(.17f, .085f, .060f), 1.05f, 2, Mason.Ashlar), "v" => new(Mason.Plaster, new(.27f, .20f, .12f), Mason.Thatch, new(.20f, .15f, .085f), 1.1f, 1, Mason.Plank), "g" => new(Mason.Rubble, new(.30f, .285f, .25f), Mason.Slate, new(.10f, .11f, .12f), .9f, 2, Mason.Rubble), _ => new(Mason.Plaster, new(.58f, .53f, .43f), Mason.Tile, new(.26f, .105f, .058f), .62f, 2, Mason.Ashlar)
    };
    readonly List<Mason> _town = []; readonly Dictionary<long, List<Vector3>> _taken = []; Image[] _homeTex; Rid _hMat, _hArr; readonly List<Rid> _hMesh = [], _hIns = []; public readonly List<Vector3> Lights = []; int _year;
    static long Cell(float x, float z) => (long)((int)MathF.Floor(x / 32) + 65536) << 32 | (uint)((int)MathF.Floor(z / 32) + 65536);
    void Take(float x, float z, float r) { var k = Cell(x, z); if (!_taken.TryGetValue(k, out var l)) _taken[k] = l = []; l.Add(new(x, z, r)); }
    bool Taken(float x, float z, float r) { for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (_taken.TryGetValue(Cell(x + i * 32, z + j * 32), out var l)) foreach (var q in l) if ((q.X - x) * (q.X - x) + (q.Y - z) * (q.Y - z) < (q.Z + r) * (q.Z + r)) return true; return false; }

    void Homes(SeaStage s)
    {
        var d = s.Map.Def; if (d == null || d.Raw.ValueKind != JsonValueKind.Object) return; _year = d.Year; var r = new Rnd((uint)(Math.Abs(d.Year) * 31 + 7)); static float Num(JsonElement e, int i, float v) => e.GetArrayLength() > i && e[i].ValueKind == JsonValueKind.Number ? e[i].GetSingle() : v; static string Str(JsonElement e, int i, string v) => e.GetArrayLength() > i && e[i].ValueKind == JsonValueKind.String ? e[i].GetString() : v;
        if (d.Raw.TryGetProperty("ft", out var ft) && ft.ValueKind == JsonValueKind.Array) foreach (var e in ft.EnumerateArray()) { var b = new Mason(); Fort(b, ref r, Num(e, 0, 0), Num(e, 1, 50), Str(e, 2, "g"), Num(e, 3, 0)); if (b.P.Count > 0) _town.Add(b); }
        if (d.Raw.TryGetProperty("py", out var py) && py.ValueKind == JsonValueKind.Array && py.GetArrayLength() > 1) { var b = new Mason(); Temple(b, py[0].GetSingle(), py[1].GetSingle()); _town.Add(b); }
        if (d.Raw.TryGetProperty("tw", out var tw) && tw.ValueKind == JsonValueKind.Array) foreach (var e in tw.EnumerateArray()) { var b = new Mason(); Town(b, ref r, Num(e, 0, 0), (int)Num(e, 1, 16), Num(e, 2, 260), Str(e, 3, "w"), Num(e, 4, 0)); if (b.P.Count > 0) _town.Add(b); }
        if (_town.Count > 0) _homeTex = Textures(s.Q.Level, HomeTex);
    }
    // 岸边一点的朝向：往陆地上走最陡的方向
    float Inland(float x, float z, float def) { float e = 40, a = _r.Y(x + e, z) - _r.Y(x - e, z), b = _r.Y(x, z + e) - _r.Y(x, z - e); return a * a + b * b < .3f ? def : MathF.Atan2(a, b); }
    float Low(float x, float z, float r) { float y = 1e9f; for (int i = 0; i < 8; i++) { var (s, c) = MathF.SinCos(i * MathF.PI / 4); y = MathF.Min(y, _r.Y(x + s * r, z + c * r)); } return y; }

    void Town(Mason b, ref Rnd r, float bearing, int n, float rad, string style, float off)
    {
        if (!_r.Shore(bearing, 60 + off, out var c)) return; var S = St(style); float a = Mathf.DegToRad(bearing), ix = MathF.Sin(a), iz = -MathF.Cos(a), ax = MathF.Cos(a), az = MathF.Sin(a); _c.Clear.Add((c.X + ix * rad * .25f, c.Z + iz * rad * .25f, rad)); bool east = style == "j"; int want = (int)(n * 2.4f), k = 0, tall = 0;
        if (n >= 16 && off < 40) Harbour(b, ref r, bearing, n, style, S);
        // 临海一条街先排满，再往坡上散
        for (int t = 0; t < want * 40 && k < want; t++)
        {
            bool front = k < want * .30f; float u = (r.F() + r.F() - 1) * rad * (front ? 1.25f : 1), v = front ? -26 + r.F() * 16 : -12 + r.F() * r.F() * rad * .8f, x = c.X + ax * u + ix * v, z = c.Z + az * u + iz * v; float h = _r.Y(x, z); if (h < 2.0f || h > 60 || _r.Slope(x, z) > .34f) continue;
            bool big = r.F() < .06f; float w = big ? 15 + r.F() * 6 : 8 + r.F() * 6, l = big ? 11 + r.F() * 4 : 6.4f + r.F() * 3, R = w * .56f; if (Taken(x, z, R + 1.2f)) continue; float yaw = Inland(x, z, MathF.Atan2(ix, iz)) + (front || r.F() < .6f ? 0 : MathF.PI / 2) + (r.F() - .5f) * .22f; Take(x, z, R); k++; float lo = Low(x, z, R); House(b, ref r, new F(new(x, h, z), yaw), S, style, w, l, big, h - lo + .8f, ref tall, k);
        }
    }
    void House(Mason b, ref Rnd r, in F f, Style S, string style, float w, float l, bool big, float below, ref int tall, int k)
    {
        float t = .78f + r.F() * .42f, sd = r.F() * 97; var tint = S.W * t; if (style is "w" or "s" && r.F() < .28f) tint *= r.F() < .5f ? new Vector3(1.05f, .86f, .62f) : new Vector3(1.02f, .92f, .80f); int wallM = style == "b" && r.F() < .25f ? Mason.Plaster : S.Wall; if (wallM != S.Wall) tint = new Vector3(.50f, .46f, .38f) * t; var wall = new M(wallM, tint, sd, S.Win); var roof = new M(S.Roof, S.R * (.8f + r.F() * .4f), sd); int fl = style == "v" ? 1 : big ? 2 + (r.F() < .4f ? 1 : 0) : r.F() < .55f ? 2 : 1; float h = fl * 2.9f + .3f;
        switch (style)
        {
            case "a" or "s":
            {
                float x = w / 2, z = l / 2; b.Box(f, -x, x, -below, h, -z, z, wall, roof); var pr = wall.Bare; b.Box(f, -x, x, h, h + .55f, z - .3f, z, pr, pr); b.Box(f, -x, x, h, h + .55f, -z, -z + .3f, pr, pr); b.Box(f, -x, -x + .3f, h, h + .55f, -z, z, pr, pr); b.Box(f, x - .3f, x, h, h + .55f, -z, z, pr, pr);
                if (r.F() < .42f) { float a = r.F() < .5f ? -1 : 1; b.Box(f, a > 0 ? 0 : -x + .3f, a > 0 ? x - .3f : 0, h, h + 2.7f, -z + .3f, z * .3f, wall, roof); } // 屋顶上再搭半层
                if (r.F() < .55f) { float x1 = x + 2.8f + r.F() * 2; b.Box(f, x, x1, -below, 2.6f, -z, z * .4f, wall.Of(.92f), roof); }
                if (_year > 640 && style == "s" && big && tall++ < 2) { b.Drum(f, l * .36f, l * .36f, h, h + 1.6f, 14, wall.Bare, false); b.Dome(f, l * .37f, h + 1.6f, .85f, 14, new M(Mason.Plaster, new Vector3(.55f, .52f, .45f), sd)); b.Drum(f, 1.5f, 1.25f, -below, 21, 10, wall.Bare, true, x + 2.2f, z - 1); b.Drum(f, 1.7f, 0, 21, 25, 10, wall.Bare, false, x + 2.2f, z - 1); }
                break;
            }
            case "j":
            {
                var pl = new M(Mason.Plaster, new Vector3(.44f, .41f, .35f) * t, sd, 3); var ww = r.F() < .4f ? pl : wall; if (big && tall++ < 2 && k > 4) { float y = 0, W = w * .8f, L = w * .72f; int nn = tall == 1 ? 3 : 2; b.Box(f, -W * .62f, W * .62f, -below, .8f, -L * .62f, L * .62f, new M(Mason.Rubble, new(.24f, .23f, .21f), sd), new M(Mason.Rubble, new(.24f, .23f, .21f), sd)); for (int i = 0; i < nn; i++) { b.Hip(f.Shift(0, .8f + y, 0), W, L, 3.4f, i == nn - 1 ? 3.6f : 2.2f, 1.9f, new M(Mason.Plank, new(.23f, .085f, .05f), sd, 3), roof, 1.25f, .35f, 0); y += 4.4f; W *= .78f; L *= .78f; } break; } // 寺、天守一类的楼
                if (r.F() < .45f) b.Hip(f, w, l, h - .5f, l * .42f, 1.2f, ww, roof, 1.15f, .12f, below); else b.Gable(f, w, l, h - .5f, l * .32f, 1.1f, ww, roof, below); if (fl == 2) b.Hip(f.Shift(0, 0, 0), w + .2f, l + .2f, 2.7f, .5f, 1.1f, ww, roof, 1, 0, 0, false); break;
            }
            case "v":
                if (_year > 0 && r.F() < .5f || r.F() < .4f) b.Gable(f, w * .8f, l * .8f, 2.3f, l * .46f, .7f, wall, roof, below); else b.Hip(f, w * .75f, l * .8f, 2.2f, l * .46f, .8f, wall, roof, 1, 0, below); break;
            default:
            {
                float rh = l * .5f * S.Pitch; if (big && k > 3 && _year > 400 && tall++ < 1) { Church(b, ref r, f, S, wall, roof, w, l, below); break; }
                if (r.F() < .22f) b.Hip(f, w, l, h, rh * .85f, .4f, wall, roof, 1, 0, below); else b.Gable(f, w, l, h, rh, .35f, wall, roof, below); if (r.F() < .8f) for (int i = r.F() < .3f ? 0 : 1; i < 2; i++) { float x = (i == 0 ? -1 : 1) * w * .36f; b.Box(f, x - .42f, x + .42f, h * .8f, h + rh + .9f, -.45f, .45f, new M(Mason.Brick, new(.20f, .11f, .075f), sd), new M(Mason.Plain, new(.03f, .028f, .026f), sd)); }
                if (r.F() < .4f) { float side = r.F() < .5f ? -1 : 1; b.Gable(f.Shift(side * (w * .5f + 1.7f), 0, -l * .1f), 3.4f, l * .7f, 2.3f, l * .35f * S.Pitch, .25f, wall.Of(.93f), roof.Of(.9f), below); } break;
            }
        }
    }
    void Church(Mason b, ref Rnd r, in F f, Style S, in M wall, in M roof, float w, float l, float below)
    {
        var st = new M(S.Wall == Mason.Plaster ? Mason.Plaster : Mason.Ashlar, S.Wall == Mason.Plaster ? wall.Tint : new Vector3(.36f, .34f, .29f), wall.Seed, 4); float W = w * 1.35f, L = l * .95f, h = 7.5f; b.Gable(f, W, L, h, L * .55f, .3f, st, roof, below); float q = L * .30f, x = -W / 2 - q + .3f, H = 19 + r.F() * 6; b.Box(f, x - q, x + q, -below, H, -q, q, st, roof);
        if (S.Pitch > .8f) { var a = f.Shift(x, H, 0); var v = roof; for (int i = 0; i < 4; i++) { var g = new F(a.O, a.Yaw + i * MathF.PI / 2); b.Tri(g.At(-q * 1.05f, 0, q * 1.05f), g.At(q * 1.05f, 0, q * 1.05f), g.At(0, 11, 0), v, new(0, 0), new(2 * q, 0), new(q, 11)); } } else b.Hip(f.Shift(x, H, 0), 2 * q, 2 * q, 0, 2.6f, .3f, st, roof, 1, 0, 0, false);
    }

    // 码头：岸墙、栈桥、货栈、吊车、灯塔，按年代
    void Harbour(Mason b, ref Rnd r, float bearing, int n, string style, Style S)
    {
        float a = Mathf.DegToRad(bearing), ix = MathF.Sin(a), iz = -MathF.Cos(a), ax = MathF.Cos(a), az = MathF.Sin(a); if (!Edge(ix, iz, 0, 0, out float d0)) return; bool iron = _year >= 1890, stone = n >= 24 && style is not ("v" or "a"); float yaw = MathF.Atan2(-ix, -iz); /* 面朝海 */ var wood = new M(Mason.Plank, new(.125f, .098f, .072f), 3); var st = new M(Mason.Ashlar, style is "s" or "w" ? new(.42f, .38f, .30f) : new(.27f, .26f, .235f), 5);
        float half = stone ? Math.Clamp(n * 2.1f, 40, 150) : 0;
        if (stone) // 岸墙：一段段跟着岸线走，顶上一样平
        {
            const float seg = 16; int m = (int)(half * 2 / seg); for (int i = 0; i < m; i++) { float u0 = -half + i * seg, u1 = u0 + seg; if (!Edge(ix, iz, ax * u0, az * u0, out float da) || !Edge(ix, iz, ax * u1, az * u1, out float d) || MathF.Abs(d - d0) > 70 || MathF.Abs(d - da) > 14) continue; float xa = ax * u0 + ix * (da - 3), za = az * u0 + iz * (da - 3), xb = ax * u1 + ix * (d - 3), zb = az * u1 + iz * (d - 3), x = (xa + xb) / 2, z = (za + zb) / 2, hw = MathF.Sqrt((xb - xa) * (xb - xa) + (zb - za) * (zb - za)) / 2 + .9f, low = MathF.Min(_r.Y(x - ix * 6, z - iz * 6), -1.2f), ty = MathF.Atan2(zb - za, -(xb - xa)); if (MathF.Cos(ty - yaw) < 0) ty += MathF.PI; var f = new F(new(x, 0, z), ty); b.Box(f, -hw, hw, low - 1.5f, 2.3f, -16, 6, st, new M(Mason.Rubble, new Vector3(.23f, .215f, .185f), 7)); Take(x + ix * 5, z + iz * 5, 9); if (i % 2 == 0) for (int e = -1; e < 2; e += 2) b.Drum(f, .22f, .26f, 2.3f, 2.95f, 6, new M(Mason.Plain, new(.05f, .045f, .04f), 1), true, e * 4, 5.2f); }
        }
        int piers = stone ? 2 + n / 40 : 1 + (n >= 24 ? 1 : 0); for (int p = 0; p < piers; p++) // 栈桥
        {
            float u = piers == 1 ? 0 : -half * .8f - (half == 0 ? 34 : 0) + (half * 1.6f + (half == 0 ? 68 : 0)) * p / (piers - 1); if (!Edge(ix, iz, ax * u, az * u, out float d)) continue; float len = 8; while (len < (iron ? 150 : 85) && _r.Y(ax * u + ix * (d - len), az * u + iz * (d - len)) > (iron ? -6 : -2.6f)) len += 4; float w = iron ? 5 : 2.4f, top = 1.9f + (iron ? .6f : 0); var f = new F(new(ax * u + ix * (d + 6), 0, az * u + iz * (d + 6)), yaw);
            if (stone && p == 0) { float low = 0; for (float q = 0; q < len + 6; q += 12) low = MathF.Min(low, _r.Y(f.At(0, 0, q).X, f.At(0, 0, q).Z)); b.Box(f, -5, 5, low - 1.5f, top + .5f, 0, len + 14, st, new M(Mason.Rubble, new Vector3(.24f, .225f, .195f), 9), .4f); b.Box(f, -5, -3.9f, top + .5f, top + 1.5f, 0, len + 13, st, st); Light(b, ref r, f.Shift(0, top + .5f, len + 8), _year, S); }
            else { b.Box(f, -w, w, top - .35f, top, 0, len + 6, wood, wood); b.Quad(f.At(w, top - .35f, 0), f.At(-w, top - .35f, 0), f.At(-w, top - .35f, len + 6), f.At(w, top - .35f, len + 6), wood.Of(.4f), 0, 2 * w, 0, len); for (float q = 3; q < len + 6; q += 4.5f) for (int e = -1; e < 2; e += 2) { var o = f.At(e * (w - .3f), 0, q); b.Beam(new(o.X, _r.Y(o.X, o.Z) - 1, o.Z), new(o.X, top + (q % 9 < 4.5f ? .8f : 0), o.Z), iron ? .3f : .17f, wood.Of(.8f)); } }
            // 靠在边上的小船
            for (float q = 12; q < len - 6; q += 14 + r.F() * 14) if (r.F() < .7f) { float side = r.F() < .5f ? -1 : 1; var o = f.At(side * (w + (stone && p == 0 ? 4.6f : 1.9f)), 0, q); if (_r.Y(o.X, o.Z) < -.9f) Boat(b, ref r, new F(o, f.Yaw + (r.F() < .5f ? 0 : MathF.PI) + (r.F() - .5f) * .1f), 6.5f + r.F() * 4, true); }
        }
        if (!stone) for (int i = 0; i < 3 + n / 8; i++) { float u = (r.F() - .5f) * 170; if (!Edge(ix, iz, ax * u, az * u, out float d)) continue; float x = ax * u + ix * (d + 7 + r.F() * 9), z = az * u + iz * (d + 7 + r.F() * 9), y = _r.Y(x, z); if (y > .8f && y < 4 && !Taken(x, z, 3)) { Take(x, z, 3); Boat(b, ref r, new F(new(x, y + .25f, z), yaw + (r.F() - .5f) * .9f), 5 + r.F() * 4, false); } } // 拖上沙滩的渔船
        if (stone) // 货栈
        {
            var wl = iron ? new M(Mason.Brick, new(.22f, .115f, .08f), 11, 4) : new M(S.Wall == Mason.Plank ? Mason.Plank : Mason.Rubble, S.Wall == Mason.Plank ? new(.21f, .165f, .12f) : new(.31f, .285f, .235f), 12, 4); var rf = iron ? new M(Mason.Slate, new(.10f, .105f, .11f), 3) : new M(S.Roof, S.R, 3); int m = Math.Min(6, 1 + n / 14); for (int i = 0; i < m; i++) { float u = -half + (i + .5f) * 2 * half / m + (r.F() - .5f) * 8; if (!Edge(ix, iz, ax * u, az * u, out float d) || MathF.Abs(d - d0) > 70) continue; float x = ax * u + ix * (d + 17), z = az * u + iz * (d + 17), y = MathF.Max(_r.Y(x, z), 2.2f), W = iron ? 34 : 17, L = iron ? 14 : 9; if (y > 9 || Taken(x, z, W * .4f)) continue; for (float q = -W / 2; q <= W / 2; q += 8) Take(x + ax * q, z + az * q, L * .6f); b.Gable(new F(new(x, y, z), yaw), W, L, iron ? 6.5f : 4.6f, L * (S.Pitch > 0 ? .28f : .16f), .4f, wl, rf, y - Low(x, z, W * .5f) + 1.5f); }
            if (iron) { for (int i = 0; i < 2 + n / 20; i++) { float u = -half * .85f + r.F() * half * 1.7f; if (Edge(ix, iz, ax * u, az * u, out float d) && MathF.Abs(d - d0) < 70) Crane(b, new F(new(ax * u + ix * (d - 4), 2.3f, az * u + iz * (d - 4)), yaw), .85f + r.F() * .5f, _year); } }
            if (_year >= 1912) for (int i = 0; i < 4; i++) { float u = half + 34 + (i & 1) * 26, v = 34 + (i >> 1) * 26; if (!Edge(ix, iz, ax * u, az * u, out float d)) continue; float x = ax * u + ix * (d + v), z = az * u + iz * (d + v), y = _r.Y(x, z); if (y < 2 || y > 26 || _r.Slope(x, z) > .3f || Taken(x, z, 11)) continue; Take(x, z, 12); var g = new F(new(x, y, z), 0); b.Drum(g, 10.5f, 10.5f, Low(x, z, 11) - y - 1, 8.5f, 24, new M(Mason.Plain, new(.42f, .42f, .40f), i), false); b.Drum(g, 10.6f, 0, 8.5f, 9.7f, 24, new M(Mason.Plain, new(.40f, .40f, .38f), i), false); }
            if (_year >= 1850 && _year < 1990) for (int i = 0; i < 1 + n / 30; i++) { float u = (r.F() - .5f) * half * 2, v = 70 + r.F() * 60; if (!Edge(ix, iz, ax * u, az * u, out float d)) continue; float x = ax * u + ix * (d + v), z = az * u + iz * (d + v), y = _r.Y(x, z); if (y < 2 || y > 40 || Taken(x, z, 4)) continue; Take(x, z, 5); b.Drum(new F(new(x, y, z), 0), 1.9f, 1.15f, -3, 26 + r.F() * 12, 12, new M(Mason.Brick, new(.21f, .11f, .08f), 1)); } // 烟囱
        }
    }
    // 从场子中间那边走过来，岸线在哪（离原点多远）
    bool Edge(float ix, float iz, float ox, float oz, out float d) { float w = _r.W * .9f; for (d = 300; d < w; d += 6) if (_r.Y(ox + ix * d, oz + iz * d) > .3f) { while (d > 300 && _r.Y(ox + ix * (d - 1), oz + iz * (d - 1)) > .3f) d -= 1; return true; } return false; }

    void Boat(Mason b, ref Rnd r, in F f, float L, bool afloat)
    {
        var m = new M(Mason.Plank, new Vector3(.17f, .13f, .09f) * (.7f + r.F() * .7f), r.F() * 50, afloat ? 6 : 0); if (r.F() < .35f) m.Tint = new Vector3[] { new(.10f, .16f, .20f), new(.22f, .07f, .045f), new(.30f, .28f, .23f) }[(int)(r.F() * 2.99f)]; const int N = 7; Span<Vector3> k = stackalloc Vector3[N], g0 = stackalloc Vector3[N], g1 = stackalloc Vector3[N]; for (int i = 0; i < N; i++) { float t = i / (N - 1f) * 2 - 1, w = L * .16f * MathF.Pow(1 - MathF.Pow(MathF.Abs(t), 2.6f), .7f) + .03f, sh = .55f + .35f * t * t; k[i] = f.At(0, -.45f + .30f * t * t * t * t, t * L / 2 * .94f); g0[i] = f.At(-w, sh, t * L / 2); g1[i] = f.At(w, sh, t * L / 2); }
        for (int i = 0; i + 1 < N; i++) { b.Quad(g0[i], k[i], k[i + 1], g0[i + 1], m, i, i + 1, 0, 1); b.Quad(k[i], g1[i], g1[i + 1], k[i + 1], m, i, i + 1, 0, 1); var o = m.Of(.55f); b.Quad(k[i] + Vector3.Up * .1f, g0[i], g0[i + 1], k[i + 1] + Vector3.Up * .1f, o, i, i + 1, 0, 1); b.Quad(g1[i], k[i] + Vector3.Up * .1f, k[i + 1] + Vector3.Up * .1f, g1[i + 1], o, i, i + 1, 0, 1); } for (int i = 2; i < 5; i++) b.Quad(g0[i] - Vector3.Up * .15f, g1[i] - Vector3.Up * .15f, g1[i].Lerp(g1[i + 1], .22f) - Vector3.Up * .15f, g0[i].Lerp(g0[i + 1], .22f) - Vector3.Up * .15f, m.Of(1.2f), 0, 1, 0, .3f);
        if (r.F() < .6f) { b.Beam(f.At(0, -.3f, L * .08f), f.At(0, L * .85f, L * .02f), .07f, m.Of(1.1f)); b.Beam(f.At(-.1f, L * .30f, L * .1f), f.At(.2f, L * .42f, -L * .42f), .11f, new M(Mason.Plaster, new Vector3(.36f, .31f, .23f), m.Seed, m.Kind)); } // 桅杆和卷起来的帆
    }
    // 灯塔：古时候是石墩子上一盆火，后来是白塔
    void Light(Mason b, ref Rnd r, in F f, int year, Style S)
    {
        var st = new M(Mason.Ashlar, new(.40f, .37f, .31f), 2); float h; if (year < 1650) { if (year > -330 && S.Pitch < .7f || year > 1300) { b.Box(f, -3.4f, 3.4f, -4, 6, -3.4f, 3.4f, st, st, .5f); b.Box(f, -2.2f, 2.2f, 6, 11, -2.2f, 2.2f, st, st, .3f); b.Drum(f, 1.1f, 1.3f, 11, 11.8f, 8, st); h = 12.2f; b.Drum(f, .7f, 0, 11.8f, 13.4f, 6, new M(Mason.Plain, new(1, .52f, .16f), 0, 5), false); } else return; }
        else { var wh = new M(Mason.Plaster, new(.62f, .60f, .55f), 1); float H = year > 1800 ? 15 : 11; b.Drum(f, 2.6f, 1.7f, -4, H, 16, wh, false); if (year > 1850) b.Drum(f, 2.27f, 1.98f, H * .42f, H * .70f, 16, new M(Mason.Plaster, new(.34f, .05f, .035f), 1), false); b.Drum(f, 2.3f, 2.3f, H, H + .3f, 16, st); b.Drum(f, 1.05f, 1.05f, H + .3f, H + 2.1f, 10, new M(Mason.Plain, new(1, .86f, .58f), 0, 5), false); b.Drum(f, 1.4f, 0, H + 2.1f, H + 3.2f, 10, new M(Mason.Plain, new(.06f, .06f, .06f), 1), false); h = H + 1.2f; }
        Lights.Add(f.At(0, h, 0));
    }
    // 门座起重机
    void Crane(Mason b, in F f, float k, int year) { var m = new M(Mason.Plain, year > 1950 ? new(.36f, .20f, .05f) : new(.13f, .14f, .135f), 4); float w = 3.2f * k, h = 9 * k; for (int e = 0; e < 4; e++) b.Beam(f.At((e & 1) == 0 ? -w : w, 0, (e & 2) == 0 ? -w : w), f.At((e & 1) == 0 ? -w * .7f : w * .7f, h, (e & 2) == 0 ? -w * .7f : w * .7f), .28f, m); b.Box(f, -w * .8f, w * .8f, h, h + .6f, -w * .8f, w * .8f, m, m); b.Box(f.Shift(0, h + .6f, 0, .5f), -1.6f, 1.6f, 0, 3, -2.8f, 1.6f, m.Of(1.3f), m); var g = f.Shift(0, h + 2.4f, 0, .5f); Vector3 tip = g.At(0, 13 * k, 15 * k); for (int e = -1; e < 2; e += 2) b.Beam(g.At(e * 1.1f, 0, 1.2f), tip, .2f, m); for (int i = 1; i < 7; i++) { float t = i / 7f; b.Beam(g.At(-1.1f, 0, 1.2f).Lerp(tip, t), g.At(1.1f, 0, 1.2f).Lerp(tip, t - .07f), .08f, m); } b.Beam(g.At(0, 3.5f * k, -2.4f), tip, .07f, m); b.Beam(g.At(0, .5f, -2.4f), g.At(0, 3.5f * k, -2.4f), .15f, m); b.Beam(tip, tip - Vector3.Up * 9 * k, .05f, m); }

    void Fort(Mason b, ref Rnd r, float bearing, float sz, string style, float off)
    {
        if (!_r.Shore(bearing, 35 + off, out var c)) return; float a = Mathf.DegToRad(bearing), yaw = MathF.Atan2(-MathF.Sin(a), MathF.Cos(a)), h = sz * .5f, top = -99, low = 1e9f; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { float y = _r.Y(c.X + i * h * .5f, c.Z + j * h * .5f); top = MathF.Max(top, y); low = MathF.Min(low, y); } top = MathF.Min(MathF.Max(top, 2.5f), low + 14); var f = new F(new(c.X, top, c.Z), yaw); float dn = low - top - 3; _c.Clear.Add((c.X, c.Z, sz)); for (float x = -h; x <= h; x += 12) for (float z = -h; z <= h; z += 12) { var p = f.At(x, 0, z); Take(p.X, p.Z, 10); }
        var S = St(style); var st = new M(style == "b" ? Mason.Brick : Mason.Ashlar, style == "b" ? new(.23f, .13f, .09f) : style == "s" ? new(.45f, .40f, .30f) : new(.30f, .285f, .25f), 6); var ea = new M(Mason.Rubble, new Vector3(.21f, .19f, .15f), 2); var gr = new M(Mason.Plain, new Vector3(_bio.G.X, _bio.G.Y, _bio.G.Z) * .9f, 2);
        if (_year < 1500)
        {   // 石头城堡：幕墙、圆塔、主楼、垛口
            float H = 9, th = 2.2f; for (int i = 0; i < 4; i++) { var g = f.Shift(0, 0, 0, i * MathF.PI / 2); b.Box(g, -h, h, dn, H, h - th, h, st, ea); b.Merlon(g, -h + 4, h - 4, H, h - .35f, .35f, st); b.Quad(g.At(h, 0, h - th), g.At(-h, 0, h - th), g.At(-h, H, h - th), g.At(h, H, h - th), st.Of(.8f), 0, sz, 0, H); var t = g.Shift(h - .5f, 0, h - .5f); b.Drum(t, 4.6f, 4.1f, dn, H + 4, 14, st); for (int k = 0; k < 7; k++) { var (sn, cs) = MathF.SinCos(k * MathF.Tau / 7); b.Box(t.Shift(sn * 3.7f, H + 4, cs * 3.7f, k * MathF.Tau / 7), -.8f, .8f, 0, 1.1f, -.35f, .35f, st, st); } }
            b.Quad(f.At(-h, .1f, h), f.At(h, .1f, h), f.At(h, .1f, -h), f.At(-h, .1f, -h), ea, 0, sz, 0, sz); float k0 = Math.Clamp(sz * .16f, 6, 13); var kw = st; kw.Kind = 1; b.Box(f, -k0, k0, 0, 19, -k0 * .8f - 4, k0 * .8f - 4, kw, ea); for (int i = 0; i < 2; i++) { b.Merlon(f, -k0, k0, 19, (i == 0 ? 1 : -1) * k0 * .8f - 4 - (i == 0 ? .35f : -.35f), .35f, st); }
        }
        else if (_year < 1875)
        {   // 棱堡：四角尖出来的矮厚墙，顶上是土，炮从垛口伸出来
            float H = 6.5f, R = h * .72f, tip = h * 1.42f; Span<Vector2> o = stackalloc Vector2[20]; int n = 0; for (int i = 0; i < 4; i++) { float t = i * MathF.PI / 2 + MathF.PI / 4; var (s0, c0) = MathF.SinCos(t); Vector2 d = new(s0, c0), e = new(c0, -s0); o[n++] = d * R * 1.02f - e * h * .20f - d * h * .10f; o[n++] = d * h * .98f - e * h * .34f; o[n++] = d * tip; o[n++] = d * h * .98f + e * h * .34f; o[n++] = d * R * 1.02f + e * h * .20f - d * h * .10f; }
            var cen = f.At(0, H - .4f, 0); for (int i = 0; i < n; i++) { Vector2 p = o[i], q = o[(i + 1) % n]; float len = p.DistanceTo(q); Vector2 pi = p * .985f, qi = q * .985f; b.Quad(f.At(q.X * 1.03f, dn, q.Y * 1.03f), f.At(p.X * 1.03f, dn, p.Y * 1.03f), f.At(pi.X, H, pi.Y), f.At(qi.X, H, qi.Y), st, 0, len, dn, H); Vector2 p2 = p * .90f, q2 = q * .90f; b.Quad(f.At(qi.X, H, qi.Y), f.At(pi.X, H, pi.Y), f.At(p2.X, H + .15f, p2.Y), f.At(q2.X, H + .15f, q2.Y), gr, 0, len, 0, 5); b.Quad(f.At(q2.X, H + .15f, q2.Y), f.At(p2.X, H + .15f, p2.Y), f.At(p2.X * .98f, H - 1.6f, p2.Y * .98f), f.At(q2.X * .98f, H - 1.6f, q2.Y * .98f), st.Of(.75f), 0, len, 0, 1.8f); b.Tri(f.At(q2.X, H - 1.6f, q2.Y), f.At(p2.X, H - 1.6f, p2.Y), cen - Vector3.Up * 1.2f, ea, new(0, 0), new(len, 0), new(len / 2, 9));
                for (float t = 6; t < len - 4; t += 7) { var m = p.Lerp(q, t / len) * .955f; var dd = p.Lerp(q, t / len).Normalized(); var g = f.At(m.X, H + .55f, m.Y); var u = f.At(m.X + dd.X * 2.2f, H + .75f, m.Y + dd.Y * 2.2f); b.Beam(g, u, .22f, new M(Mason.Plain, new(.035f, .035f, .037f), 1)); } }
            var bk = new M(S.Wall, S.W, 8, 2); b.Gable(f.Shift(0, H - 1.6f, -h * .18f), sz * .36f, 7, 5.6f, 3, .3f, bk, new M(S.Roof, S.R, 1), 1); b.Gable(f.Shift(-h * .30f, H - 1.6f, h * .12f, MathF.PI / 2), sz * .24f, 6, 4, 2.6f, .3f, bk, new M(S.Roof, S.R, 1), 1); b.Beam(f.At(h * .2f, H - 1.6f, h * .2f), f.At(h * .2f, H + 15, h * .2f), .12f, new M(Mason.Plank, new(.4f, .37f, .3f), 1));
        }
        else
        {   // 混凝土炮位：土坡里露出来的矮墙、圆形炮座、指挥塔
            var co = new M(Mason.Plaster, new(.30f, .295f, .27f), 3); int k = Math.Clamp((int)(sz / 22), 2, 5); float W = sz * 1.3f; b.Box(f, -W / 2, W / 2, dn, 3.2f, -9, 9, gr, gr, 3); for (int i = 0; i < k; i++) { var g = f.Shift(-W / 2 + (i + .5f) * W / k, 3.2f, 1); b.Drum(g, 6, 5.4f, -1, 1.1f, 18, co); b.Drum(g, 3.1f, 2.6f, 1.1f, 3.3f, 14, new M(Mason.Plain, new(.14f, .15f, .14f), 1)); for (int e = -1; e < 2; e += 2) b.Beam(g.At(e * .55f, 2.4f, 1.5f), g.At(e * .55f, 3.6f, 10.5f), .17f, new M(Mason.Plain, new(.11f, .12f, .11f), 1)); } var bl = co; bl.Kind = 4; b.Box(f.Shift(0, 3.2f, -8), -5, 5, -4, 6.5f, -3, 3, bl, co); b.Box(f.Shift(0, 9.7f, -8), -5.6f, 5.6f, 0, .5f, -3.6f, 3.6f, co, co); b.Beam(f.At(3, 10, -8), f.At(3, 19, -8), .1f, new M(Mason.Plain, new(.12f, .12f, .12f), 1));
        }
    }
    // 特诺奇蒂特兰的大神庙：五层台，上面两座小庙
    void Temple(Mason b, float x, float z)
    {
        float y = _r.Y(x, z); var f = new F(new(x, y, z), .1f); var st = new M(Mason.Plaster, new(.42f, .36f, .27f), 1); _c.Clear.Add((x, z, 75)); for (float i = -36; i <= 36; i += 12) for (float j = -36; j <= 36; j += 12) Take(x + i, z + j, 10); for (int i = 0; i < 5; i++) { float w = 33 - i * 5.5f, l = 29 - i * 5; b.Box(f, -w, w, -2 + i * 7, 5.4f + i * 7, -l, l, st.Of(i % 2 == 0 ? 1 : .92f), st, 1.1f); }
        for (int e = -1; e < 2; e += 2) { for (int i = 0; i < 26; i++) b.Box(f, e * 5.4f - 4, e * 5.4f + 4, i * 1.3f, i * 1.3f + 1.3f, 30 - i * .92f - .95f, 30 - i * .92f, st.Of(1.1f), st); b.Box(f.Shift(e * 6, 33.4f, -1), -4, 4, 0, 6, -3.5f, 3.5f, new M(Mason.Plaster, e > 0 ? new(.42f, .11f, .065f) : new(.13f, .26f, .32f), 1), st, .5f); b.Box(f.Shift(e * 6, 39.4f, -1), -3.6f, 3.6f, 0, 4.5f, -2, 2, new M(Mason.Plaster, new(.44f, .38f, .28f), 1), st, 1); }
    }

    void LoadHomes(SeaStage s)
    {
        if (_town.Count == 0) return; var sh = Assets.Gd("sea_coast_town"); _hMat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_hMat, sh.GetRid()); var im = new Godot.Collections.Array<Image>(_homeTex); _hArr = RenderingServer.Texture2DLayeredCreate(im, RenderingServer.TextureLayeredType.Layered2DArray); foreach (var i in _homeTex) i.Dispose(); _homeTex = null; RenderingServer.MaterialSetParam(_hMat, "mats", _hArr); RenderingServer.MaterialSetParam(_hMat, "lamps", _year < 1700 ? .16f : _year < 1890 ? .30f : 1); RenderingServer.MaterialSetParam(_hMat, "dim", s.Setup.Hour is > 1 and < 5 ? .3f : 1); RenderingServer.MaterialSetParam(_hMat, "glass", _year > 1450);
        foreach (var b in _town) { var m = RenderingServer.MeshCreate(); Assets.UploadTriangles(m, b.Pack()); RenderingServer.MeshSurfaceSetMaterial(m, 0, _hMat); var i = RenderingServer.InstanceCreate2(m, s.Scenario); _hMesh.Add(m); _hIns.Add(i); } HomeTris = 0; foreach (var b in _town) HomeTris += b.I.Count / 3; _town.Clear();
    }
    public int HomeTris; void FrameHomes(SeaStage s) { }
    void FreeHomes() { foreach (var i in _hIns) RenderingServer.FreeRid(i); foreach (var m in _hMesh) RenderingServer.FreeRid(m); _hIns.Clear(); _hMesh.Clear(); Rd.FreeRs(ref _hMat); Rd.FreeRs(ref _hArr); if (_homeTex != null) foreach (var i in _homeTex) i?.Dispose(); _homeTex = null; _town.Clear(); _taken.Clear(); Lights.Clear(); }
}
