using System;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 东方的木构：翘角大屋顶、檐下的柱子和槅扇。城门楼、庙、民居都用这一套
    static class Joinery
    {
        // 歇山顶（cut=1、gab 很小就是攒尖，cut=0 是硬山、悬山）。hw hd 檐口半长半深，rise 檐到脊多高，gab 正脊半长，cut 山面斜坡占多高，lift 角上翘多少。(x,z) 中心，y 檐口高
        public static void Roof(Geo g, float x, float z, float y, float hw, float hd, float rise, float gab, float cut, string k, Vector3 col, Vector3 rid, float lift, bool far, float thick = .14f, string gable = "plaster", Vector3? gcol = null, float ridge = 1)
        {
            int nu = far ? 4 : Math.Clamp((int)(hw * 1.3f), 6, 14), nv = far ? 2 : 5; var vs = new float[nv + 1]; for (int i = 0; i <= nv; i++) vs[i] = (float)i / nv; if (cut > .05f && cut < .95f) { int b = 1; for (int i = 1; i < nv; i++) if (MathF.Abs(vs[i] - cut) < MathF.Abs(vs[b] - cut)) b = i; vs[b] = cut; }
            float H(float v) => rise * (v * .68f + v * v * .32f); float A(float v) => v < cut ? hw + (gab - hw) * v / cut : gab; float L(float w, float v) => lift * MathF.Pow(MathF.Abs(w), 5) * (1 - v) * (1 - v); Vector3 F(float u, float v, int s) => V3(x + u * A(v), y + H(v) + L(u, v), z + s * hd * (1 - v)); Vector3 S(float w, float v, int s) => V3(x + s * A(v), y + H(v) + L(w, v), z + w * hd * (1 - v));
            void Q(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 cl) { if ((a - d).LengthSquared() < 1e-6f) g.Face(m, [a, b, c], cl); else if ((c - d).LengthSquared() < 1e-6f) g.Face(m, [a, b, c], cl); else g.Face(m, [a, b, c, d], cl); }
            var dark = V3(.10f, .035f, .025f); float inn = MathF.Min(.45f, 1.5f / hd); for (int s = -1; s <= 1; s += 2) for (int i = 0; i < nu; i++)
                {
                    float u0 = -1 + 2f * i / nu, u1 = -1 + 2f * (i + 1) / nu; for (int j = 0; j < nv; j++) { var a = F(u0, vs[j], s); var b = F(u1, vs[j], s); var c = F(u1, vs[j + 1], s); var d = F(u0, vs[j + 1], s); if (s > 0) Q(k, a, b, c, d, col); else Q(k, b, a, d, c, col); }
                    var p = F(u0, 0, s); var q = F(u1, 0, s); var dn = V3(0, -thick, 0); if (s > 0) Q(null, p + dn, q + dn, q, p, rid * .9f); else Q(null, q + dn, p + dn, p, q, rid * .9f); if (far) continue; var p2 = V3(x + (p.X - x) * (1 - inn * .8f), y + H(inn) - thick - .1f, z + s * hd * (1 - inn)); var q2 = V3(x + (q.X - x) * (1 - inn * .8f), p2.Y, p2.Z); if (s > 0) Q("plank", q + dn, p + dn, p2, q2, dark); else Q("plank", p + dn, q + dn, q2, p2, dark);
                }
            if (cut > .05f) for (int s = -1; s <= 1; s += 2) { int m = Math.Max(3, nu / 2); for (int i = 0; i < m; i++) { float w0 = -1 + 2f * i / m, w1 = -1 + 2f * (i + 1) / m; for (int j = 0; j < nv && vs[j] < cut - .01f; j++) { var a = S(w0, vs[j], s); var b = S(w1, vs[j], s); var c = S(w1, vs[j + 1], s); var d = S(w0, vs[j + 1], s); if (s > 0) Q(k, b, a, d, c, col); else Q(k, a, b, c, d, col); } var p = S(w0, 0, s); var q = S(w1, 0, s); var dn = V3(0, -thick, 0); if (s > 0) Q(null, q + dn, p + dn, p, q, rid * .9f); else Q(null, p + dn, q + dn, q, p, rid * .9f); if (far) continue; var p2 = V3(x + s * (hw - 1.3f), y + H(inn) - thick - .1f, z + (p.Z - z) * (1 - inn * .8f)); var q2 = V3(p2.X, p2.Y, z + (q.Z - z) * (1 - inn * .8f)); if (s > 0) Q("plank", p + dn, q + dn, q2, p2, dark); else Q("plank", q + dn, p + dn, p2, q2, dark); } }
            if (cut < .95f && gable != null) for (int s = -1; s <= 1; s += 2) { float zc = hd * (1 - cut), yc = y + H(cut), ym = y + H((1 + cut) / 2), zm = zc / 2, xx = x + s * (gab - .12f); var gc = gcol ?? V3(.33f, .07f, .045f); if (s > 0) g.Face(gable, [V3(xx, yc, z + zc), V3(xx, yc, z - zc), V3(xx, ym, z - zm), V3(xx, y + rise, z), V3(xx, ym, z + zm)], gc); else g.Face(gable, [V3(xx, yc, z - zc), V3(xx, yc, z + zc), V3(xx, ym, z + zm), V3(xx, y + rise, z), V3(xx, ym, z - zm)], gc); }
            if (cut is > .05f and < .95f) for (int s = -1; s <= 1; s += 2) { float zc = hd * (1 - cut), yc = y + H(cut); var a = V3(x + s * (gab - .14f), yc - .02f, z + zc); var b = V3(x + s * (gab + .03f), yc - .02f, z + zc); var d = V3(0, 0, -2 * zc); if (s > 0) g.Face(null, [a, b, b + d, a + d], rid * .8f); else g.Face(null, [b, a, a + d, b + d], rid * .8f); } // 山花往里收的那一条，堵上不漏光
            // 正脊、垂脊、戗脊、脊兽
            float rw = .26f * ridge, rh = .42f * ridge; if (ridge <= 0) return; if (gab > .3f) { g.Beam(null, V3(x - gab, y + rise + rh * .3f, z), V3(x + gab, y + rise + rh * .3f, z), rw, rh, rid); if (!far) for (int s = -1; s <= 1; s += 2) { g.Box(null, x + s * (gab - .12f), y + rise + rh * .5f, z, .34f * ridge, .62f * ridge, rw * 1.15f, rid * .9f); g.Box(null, x + s * (gab - .3f), y + rise + rh * .5f + .5f * ridge, z, .3f * ridge, .26f * ridge, rw, rid * .9f); } } else g.Box(null, x, y + rise - .05f, z, .34f, .6f, .34f, rid);
            for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2)
                {
                    if (cut < .95f) { var a = F(s, 1, e) + V3(-s * .06f, .05f, 0); var b = F(s, cut, e) + V3(-s * .06f, .06f, 0); g.Beam(null, b, a, rw * .8f, rh * .55f, rid); }
                    if (cut > .05f) { int n = far ? 1 : 3; for (int i = 0; i < n; i++) g.Beam(null, F(s, cut * i / n, e) + V3(0, .06f, 0), F(s, cut * (i + 1) / n, e) + V3(0, .06f, 0), rw * .8f, rh * .5f, rid); }
                }
        }
        // 腰檐：一圈坡檐，里口贴着上层的墙
        public static void Skirt(Geo g, float y, float hw, float hd, float iw, float id, float rise, string k, Vector3 col, Vector3 rid, float lift, bool far)
        {
            int nu = far ? 3 : 8; for (int side = 0; side < 4; side++) for (int i = 0; i < nu; i++)
                {
                    float u0 = -1 + 2f * i / nu, u1 = -1 + 2f * (i + 1) / nu; Vector3 P(float u, bool o) { float l = o ? lift * MathF.Pow(MathF.Abs(u), 5) : rise; return side switch { 0 => V3(u * (o ? hw : iw), y + l, o ? hd : id), 1 => V3(o ? hw : iw, y + l, -u * (o ? hd : id)), 2 => V3(-u * (o ? hw : iw), y + l, -(o ? hd : id)), _ => V3(-(o ? hw : iw), y + l, u * (o ? hd : id)) }; }
                    var a = P(u0, true); var b = P(u1, true); var c = P(u1, false); var d = P(u0, false); g.Face(k, [a, b, c, d], col); var n = V3(0, -.14f, 0); g.Face(null, [a + n, b + n, b, a], rid * .9f); if (!far) g.Face("plank", [b + n, a + n, d - V3(0, rise * .6f, 0), c - V3(0, rise * .6f, 0)], V3(.10f, .035f, .025f));
                }
            for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) g.Beam(null, V3(s * hw, y + lift + .05f, e * hd), V3(s * iw, y + rise + .05f, e * id), .2f, .22f, rid);
        }
        public static void Post(Geo g, string k, float x, float y, float z, float h, float r, Vector3 col, bool far, float top = 1)
        {
            if (far) { g.Box(k, x, y, z, r * 1.8f, h, r * 1.8f, col, 1, false, 0, 235, false); return; } const int n = 9; byte ly = g.Lay(k); int ki = Skin.K(k ?? ""); float sc = 1 / (ki >= 0 ? Skin.Sc[ki] : 1); int o = g.V.Count; for (int i = 0; i <= n; i++) { var (s, c) = MathF.SinCos(i * MathF.Tau / n); var m = V3(s, 0, c); g.Add(V3(x + s * r, y, z + c * r), m, new Vector2(y * sc, i * .12f), Pk(col, .8f), ly); g.Add(V3(x + s * r * top, y + h, z + c * r * top), m, new Vector2((y + h) * sc, i * .12f), Pk(col, .9f), ly); } for (int i = 0; i < n; i++) { g.Tri(o + i * 2, o + i * 2 + 2, o + i * 2 + 3); g.Tri(o + i * 2, o + i * 2 + 3, o + i * 2 + 1); }
        }
        // 一面槅扇：下头裙板，上头棂条糊纸。(x0..x1) 在 z 平面上，s=1 朝 +z
        public static void Lattice(Geo g, float x0, float x1, float y, float h, float z, int s, Vector3 wood, bool far, int leaves = 4)
        {
            var paper = V3(.46f, .40f, .29f); float sk = h * .34f; void Q(float a, float b, float c, float d, float o, Vector3 cl, string k) { float zz = z + s * o; if (s > 0) g.Face(k, [V3(a, c, zz), V3(b, c, zz), V3(b, d, zz), V3(a, d, zz)], cl); else g.Face(k, [V3(b, c, zz), V3(a, c, zz), V3(a, d, zz), V3(b, d, zz)], cl); }
            Q(x0, x1, y, y + sk, .02f, wood, "plank"); Q(x0, x1, y + sk, y + h, 0, paper, null); if (far) return; for (int i = 0; i <= leaves; i++) { float x = x0 + (x1 - x0) * i / leaves; Q(x - .05f, x + .05f, y, y + h, .05f, wood, null); } Q(x0, x1, y + sk - .05f, y + sk + .05f, .055f, wood, null); Q(x0, x1, y + h - .1f, y + h, .055f, wood, null);
            int bars = leaves * 3; for (int i = 0; i < bars; i++) { float x = x0 + (x1 - x0) * (i + .5f) / bars; Q(x - .014f, x + .014f, y + sk, y + h, .03f, wood * .8f, null); } for (int i = 1; i < 6; i++) { float yy = y + sk + (h - sk) * i / 6; Q(x0, x1, yy - .014f, yy + .014f, .032f, wood * .8f, null); }
        }
    }
}
