using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 一种样子一个画法。名字和 LandData.LookOf 对应
    sealed partial class Hut
    {
        static readonly Vector3 White = V3(.50f, .475f, .42f), Lime = V3(.43f, .40f, .33f), Mudc = V3(.27f, .20f, .125f), GBrick = V3(.165f, .17f, .172f), RBrick = V3(.27f, .115f, .075f), GTile = V3(.118f, .115f, .11f), Wood = V3(.115f, .075f, .045f), Grey = V3(.20f, .165f, .13f), Lacq = V3(.17f, .035f, .022f), Straw0 = V3(.30f, .235f, .125f), StrawO = V3(.20f, .17f, .125f), Stone = V3(.26f, .245f, .215f), PaperC = V3(.50f, .44f, .31f), Iron = V3(.20f, .195f, .185f);
        Vector3 Hay(int k) => Mix(Straw0, StrawO, R(k)) * (.85f + .3f * R(k + 1));

        public void Make()
        {
            switch (h.Look)
            {
                case "cottage": Cottage(); break; case "rohbau": Postwar(); break; case "aegean": Flat(true); break; case "mud": Flat(false); break;
                case "zhou": Earth(false); break; case "tang": Earth(true); break; case "north": North(); break; case "north80": North80(); break;
                case "jiangnan": South(false); break; case "huizhou": South(true); break; case "yunnan": Yunnan(); break; case "giwa": Korea(true); break; case "choga": Korea(false); break;
                case "hue1": Hue1(); break; case "hue2": Hue2(); break; case "lilong": Lilong(); break; case "dutch": Dutch(); break; case "streck": Streck(); break; case "dongba": Gatehouse(); break; default: throw new Exception("没有这种房子的画法：" + h.Look);
            }
        }

        // ---- 欧洲，十五到十七世纪：木架填泥，草顶或者泥瓦顶，窗子小 ----
        void Cottage()
        {
            bool straw = Roll(1, land.Year < 1500 ? .72f : .42f); var inf = Roll(2, .35f) ? Tone(Lime, 3) : Mix(V3(.36f, .29f, .19f), Lime, R(3) * .7f); var wd = Mix(Wood, Grey, R(4) * .8f); var ro = Mix(V3(.16f, .085f, .055f), V3(.20f, .10f, .06f), R(5)); const float pl = .48f;
            Walls("clay", inf, 0, H); Gable("clay", inf); Band(Lo, pl, .07f, "rubble", Tone(Stone, 6)); bool two = h.Ops.Any(q => q.Y > 2.3f); float mid = two ? h.Ops.Where(q => q.Y > 2.3f).Min(q => q.Y) - .22f : H;
            for (int s = 0; s < 4; s++)
            {
                float e = L(s); var c = new List<float> { -e + .1f }; foreach (var b in h.Ops.Where(q => q.Side == s).GroupBy(q => MathF.Round(q.U * 2)).Select(q => (q.First().U, q.Max(v => v.W))).OrderBy(q => q.U)) { c.Add(b.U - b.Item2 / 2 - .08f); c.Add(b.U + b.Item2 / 2 + .08f); } c.Add(e - .1f);
                for (int i = 0; i < c.Count; i++) { Bar(s, c[i], pl, c[i], H, i == 0 || i == c.Count - 1 ? .2f : .15f, .035f, "plank", wd); if (i + 1 < c.Count && c[i + 1] - c[i] > 2.1f) { float m = (c[i] + c[i + 1]) / 2; Bar(s, m, pl, m, H, .15f, .034f, "plank", wd); } }
                Beam(s, pl + .08f, .17f); Beam(s, H - .1f, .2f); if (two) Beam(s, mid, .2f); if (far) continue;
                for (int i = 0; i + 1 < c.Count; i++) { float a = c[i] + .06f, b = c[i + 1] - .06f; bool hole = OpAt(s, (a + b) / 2) != null; if (hole) { foreach (var q in h.Ops) if (q.Side == s && q.U > a && q.U < b && !q.Door) { Bar(s, a, q.Y - .08f, b, q.Y - .08f, .12f, .033f, "plank", wd); Bar(s, a, q.Y + q.H + .07f, b, q.Y + q.H + .07f, .12f, .033f, "plank", wd); } continue; } if (b - a < .7f) continue; if (b - a > 2) b = (a + b) / 2 - .05f; bool first = i == 0; if (first || i + 2 == c.Count) { float u0 = first ? a : b, u1 = first ? b : a; Bar(s, u0, mid - .12f, u1, pl + .2f, .14f, .03f, "plank", wd); if (two) Bar(s, u0, H - .2f, u1, mid + .12f, .14f, .03f, "plank", wd); } else Bar(s, a, (pl + mid) / 2, b, (pl + mid) / 2, .12f, .03f, "plank", wd); }
                void Beam(int s, float y, float w) { float u = -e; foreach (var q in h.Ops.Where(q => q.Side == s && q.Y < y + w / 2 && q.Y + q.H > y - w / 2).OrderBy(q => q.U)) { Bar(s, u, y, q.U - q.W / 2 - .02f, y, w, .04f, "plank", wd); u = q.U + q.W / 2 + .02f; } Bar(s, u, y, e, y, w, .04f, "plank", wd); }
            }
            for (int s = 1; s < 4; s += 2) // 山墙尖上的架子
            {
                float y1 = H + (Rg - H) * .45f, z1 = D2 * .55f, y2 = H + (Rg - H) * .74f; Bar(s, -z1, y1, z1, y1, .16f, .035f, "plank", wd); Bar(s, 0, H, 0, Rg - .1f, .16f, .036f, "plank", wd); for (int e = -1; e <= 1; e += 2) { Bar(s, e * D2 * .55f, H, e * D2 * .55f, y1, .14f, .034f, "plank", wd); if (!far) Bar(s, e * D2 * .5f, H + .1f, e * .1f, y1 - .06f, .13f, .03f, "plank", wd); } if (!far && y2 - y1 > .6f && Roll(20 + s, .6f)) { Q(s, .15f, .65f, y1 + .15f, y1 + .7f, .02f, "plank", wd * .6f); }
            }
            bool poor = land.Year < 1500; foreach (var q in h.Ops) { if (q.Door) { Door(q, Tone(Grey, 7), wd); continue; } float u = H2(q.U, q.Y, q.Side + h.I); if (poor && u < .55f) { Q(q.Side, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, .02f, "plank", Grey * (.7f + .4f * u)); if (!far) { Bar(q.Side, q.U - q.W / 2 + .04f, q.Y + .2f, q.U + q.W / 2 - .04f, q.Y + .2f, .08f, .03f, "plank", wd, .02f); Bar(q.Side, q.U - q.W / 2 + .04f, q.Y + q.H - .2f, q.U + q.W / 2 - .04f, q.Y + q.H - .2f, .08f, .03f, "plank", wd, .02f); } } else { Pane(q, wd, 2, 4, .05f); if (u > .72f) Shut(q, Grey, false); } }
            if (straw) Straw(Hay(8), .48f, .34f, .30f); else Pitch("tile", ro, .36f, .22f, .1f, wd, ro * .9f, .2f); Steps("rubble", Stone); Stack(land.Year > 1500 && Roll(9, .6f) ? "brick" : "rubble", land.Year > 1500 && Roll(9, .6f) ? RBrick * .8f : Stone, .95f, .7f, false);
        }

        // ---- 德国，战后：抹灰墙、红瓦或深色瓦的陡顶、白窗框、卷帘 ----
        void Postwar()
        {
            bool late = land.Year > 1995; Vector3[] W = [V3(.56f, .55f, .51f), V3(.53f, .47f, .34f), V3(.50f, .43f, .25f), V3(.46f, .45f, .42f), V3(.50f, .36f, .25f), V3(.42f, .46f, .42f)]; var wc = Tone(W[(int)(R(1) * W.Length)], 2, .15f); bool br = Roll(3, .12f); if (br) wc = RBrick * .9f; var fr = Roll(4, .78f) ? V3(.58f, .58f, .56f) : V3(.12f, .07f, .035f); var tl = Roll(5, .55f) ? V3(.25f, .075f, .04f) : Roll(6, .5f) ? V3(.14f, .06f, .04f) : V3(.07f, .072f, .078f); var ba = V3(.24f, .235f, .225f); string wk = br ? "brick" : "plaster";
            Walls(wk, wc, 0, H); bool wood = Roll(7, .3f); Gable(wood ? "plank" : wk, wood ? V3(.13f, .08f, .045f) : wc); Band(Lo, .42f, .03f, "stony", ba); if (!far && Roll(8, .4f)) Band(H - .16f, H, .02f, null, V3(.5f, .49f, .46f), false);
            foreach (var q in h.Ops)
            {
                int s = q.Side; float u = H2(q.U, q.Y * 3, s + h.I); if (q.Door) { Door(q, Roll(9, .5f) ? V3(.14f, .085f, .045f) : V3(.47f, .47f, .45f), fr, 1, null); if (!far) { Q(s, q.U - .18f, q.U + .18f, q.Y + 1.05f, q.Y + 1.75f, .03f, null, Dark, 1, .8f, Gl); var p = P(s, q.U, q.Y + q.H + .28f, .55f); bool z = (s & 1) == 0; g.Box(late ? null : "tile", p.X, p.Y, p.Z, z ? q.W + .9f : 1.1f, .07f, z ? 1.1f : q.W + .9f, late ? V3(.1f, .11f, .12f) : tl, 1, true); } continue; }
                Pane(q, fr, 2, 1, .07f, br ? 0 : .09f, V3(.56f, .55f, .52f), null); if (far) continue; Bar(s, q.U - q.W / 2, q.Y + q.H - .06f, q.U + q.W / 2, q.Y + q.H - .06f, .12f, .05f, null, V3(.45f, .45f, .43f)); if (u < .3f) { float d = .2f + .7f * H2(u * 9, h.I, 1); Q(s, q.U - q.W / 2 + .03f, q.U + q.W / 2 - .03f, q.Y + q.H * (1 - d), q.Y + q.H - .1f, .028f, null, V3(.40f, .39f, .36f)); for (float y = q.Y + q.H * (1 - d) + .06f; y < q.Y + q.H - .14f; y += .09f) Q(s, q.U - q.W / 2 + .03f, q.U + q.W / 2 - .03f, y, y + .012f, .032f, null, V3(.2f, .2f, .19f)); }
                if (q.Y < 1.6f && u > .78f) { var b = P(s, q.U, q.Y - .22f, .16f); bool z = (s & 1) == 0; g.Box(null, b.X, b.Y, b.Z, z ? q.W : .2f, .16f, z ? .2f : q.W, V3(.16f, .07f, .03f)); for (int i = 0; i < 6; i++) { var f = P(s, q.U + q.W * (i / 5f - .5f) * .86f, q.Y - .06f, .16f); g.Box(null, f.X, f.Y, f.Z, .15f, .13f, .15f, i % 2 == 0 ? V3(.36f, .035f, .03f) : V3(.05f, .11f, .03f)); } } // 窗台花箱
            }
            for (int s = 1; s < 4; s += 2) if (Rg - H > 3) { var q = new Opening(false, s, -.55f, H + .9f, .8f, 1.1f); Pane(q, fr, 2, 1, .07f, .08f, V3(.56f, .55f, .52f)); Pane(q with { U = .55f }, fr, 2, 1, .07f, .08f, V3(.56f, .55f, .52f)); } // 阁楼窗
            float e0 = .55f, t = .12f; Pitch("tile", tl, e0, .4f, t, V3(.50f, .49f, .46f) * (Roll(10, .5f) ? 1 : .25f), tl * .9f, .2f, null); float up = t * MathF.Sqrt(1 + h.Pr * h.Pr), ye = H - e0 * h.Pr + up, x = W2 + .4f; if (!far) for (int s = -1; s <= 1; s += 2) { float z = s * (D2 + e0 + .07f); g.Beam(null, V3(-x, ye - .03f, z), V3(x, ye - .03f, z), .15f, .11f, V3(.22f, .225f, .23f)); foreach (int e in stackalloc int[] { -1, 1 }) g.Beam(null, V3(e * (W2 - .12f), Lo + .3f, s * (D2 + .07f)), V3(e * (W2 - .12f), ye - .1f, s * (D2 + .07f)), .09f, .09f, V3(.22f, .225f, .23f)); }
            Vector3 Up(float u, float v, int s, float o) => V3(u, H + v * (Rg - H) + up + o * .65f, s * (D2 * (1 - v) + o * .75f)); void Roofy(float u, float w, float v0, float v1, int s, float o, string k, Vector3 c, byte r = 235) { if (s > 0) g.Face(k, [Up(u - w, v0, s, o), Up(u + w, v0, s, o), Up(u + w, v1, s, o), Up(u - w, v1, s, o)], c, default, 0, r); else g.Face(k, [Up(u + w, v0, s, o), Up(u - w, v0, s, o), Up(u - w, v1, s, o), Up(u + w, v1, s, o)], c, default, 0, r); }
            for (int i = 0; i < 2; i++) if (Roll(11 + i, .5f)) { int s = i == 0 ? 1 : -1; for (int k = 0; k < 2; k++) { float u = W2 * (.15f + .45f * k) * (R(13 + i) < .5f ? 1 : -1); Roofy(u, .45f, .38f, .56f, s, .05f, null, V3(.16f, .16f, .165f)); Roofy(u, .36f, .40f, .54f, s, .07f, null, Dark, Gl); } } // 斜屋顶上的天窗
            if (late && Roll(14, .38f)) { int s = MathF.Cos(h.A) > 0 ? 1 : -1; int n = (int)((W2 * 2 - 2) / 1.05f); for (int i = 0; i < n; i++) for (int j = 0; j < 2; j++) Roofy(-W2 + 1.5f + i * 1.05f, .49f, .25f + j * .27f, .5f + j * .27f, s, .1f, null, V3(.012f, .02f, .05f), 100); } // 太阳能板
            Stack("brick", RBrick * .8f, .62f, .62f, false); Steps("stony", ba, .7f); if (far) return;
            if (!late) { float y = Rg + .3f; g.Beam(null, V3(W2 * .5f, y - .4f, 0), V3(W2 * .5f, y + 1.9f, 0), .04f, .04f, V3(.3f, .3f, .3f)); for (int i = 0; i < 6; i++) g.Beam(null, V3(W2 * .5f - .35f + .03f * i, y + 1.75f, -.5f + i * .2f), V3(W2 * .5f + .35f - .03f * i, y + 1.75f, -.5f + i * .2f), .015f, .015f, V3(.3f, .3f, .3f)); g.Beam(null, V3(W2 * .5f, y + 1.75f, -.55f), V3(W2 * .5f, y + 1.75f, .6f), .02f, .02f, V3(.3f, .3f, .3f)); } // 鱼骨天线
            else { var c = P(1, D2 * .5f, H - .3f, .35f); for (int i = 0; i < 10; i++) { float a = i * MathF.Tau / 10, b = (i + 1) * MathF.Tau / 10; g.Face(null, [c, c + V3(.1f, MathF.Sin(a) * .36f, -MathF.Cos(a) * .36f), c + V3(.1f, MathF.Sin(b) * .36f, -MathF.Cos(b) * .36f)], V3(.45f, .45f, .44f)); } g.Beam(null, P(1, D2 * .5f, H - .4f, 0), c, .05f, .05f, V3(.3f, .3f, .3f)); }
        }

        // ---- 平顶土坯房：爱琴海（石头墙脚、木筋）和两河、叙利亚 ----
        void Flat(bool sea)
        {
            var wc = sea ? Mix(V3(.40f, .33f, .22f), V3(.47f, .43f, .34f), R(1)) : Mix(V3(.34f, .255f, .155f), V3(.40f, .32f, .215f), R(1)); var wd = Mix(Wood, Grey, R(2)); float pr = .32f + .2f * R(3), top = H + pr; Walls("clay", wc, 0, top); if (sea) Band(Lo, .75f + .3f * R(4), .08f, "rubble", Stone * 1.1f); else Band(Lo, .3f, .05f, "clay", wc * .8f);
            for (int s = 0; s < 4; s++) { Q(s, L(s), -L(s), H, top, -.3f, "clay", wc * .85f); F4(s, "clay", P(s, -L(s), top, 0), P(s, L(s), top, 0), P(s, L(s) - .3f, top, -.3f), P(s, -L(s) + .3f, top, -.3f), wc * 1.1f); }
            g.Face("clay", [V3(-W2, H, D2), V3(W2, H, D2), V3(W2, H, -D2), V3(-W2, H, -D2)], wc * .9f);
            if (!far)
            {
                int n = (int)(W2 * 2 / .85f); for (int i = 0; i < n; i++) { float x = -W2 + (i + .5f) * 2 * W2 / n; for (int s = -1; s <= 1; s += 2) g.Beam("plank", V3(x, H - .18f, s * (D2 - .05f)), V3(x, H - .18f, s * (D2 + .34f)), .13f, .13f, wd); } if (sea) for (int s = 0; s < 4; s++) Line(s, 1.45f); // 墙里夹的木筋
                void Line(int s, float y) { float u = -L(s); foreach (var q in h.Ops.Where(q => q.Side == s && q.Y < y + .1f && q.Y + q.H > y - .1f).OrderBy(q => q.U)) { Bar(s, u, y, q.U - q.W / 2 - .02f, y, .15f, .02f, "plank", wd); u = q.U + q.W / 2 + .02f; } Bar(s, u, y, L(s), y, .15f, .02f, "plank", wd); }
                if (Roll(5, .6f)) { float lx = W2 * .55f, lz = D2 + .75f; for (int e = -1; e <= 1; e += 2) g.Beam("plank", V3(lx + e * .22f, Lo + .2f, lz), V3(lx + e * .22f, top + .7f, D2 + .08f), .07f, .07f, wd); for (float k = .12f; k < .95f; k += .09f) { var a = V3(lx, Lo + .2f + k * (top + .5f - Lo), lz + k * (.08f - .75f)); g.Beam("plank", a - V3(.22f, 0, 0), a + V3(.22f, 0, 0), .05f, .05f, wd); } } // 上房顶的梯子
                for (int i = 0; i < 4; i++) if (Roll(6 + i, .5f)) { float x = (R(10 + i) - .5f) * (W2 * 2 - 1.6f), z = (R(14 + i) - .5f) * (D2 * 2 - 1.6f); if (i < 2) { Joinery.Post(g, "clay", x, H, z, .5f, .19f, V3(.33f, .17f, .09f), false, .6f); Joinery.Post(g, "clay", x, H + .5f, z, .08f, .14f, V3(.3f, .15f, .08f), false, 1.1f); } else g.Box("thatch", x, H, z, 1.3f, .25f, .9f, Straw0); } // 房顶上晾的东西、坛子
            }
            if (Roll(18, .45f) && W2 > 3.5f) { float w = W2 * .8f, d = MathF.Min(D2 * 1.2f, 3.6f), x = W2 - w / 2 - .02f, z = -D2 + d / 2 + .02f; g.Box("clay", x, H, z, w, 2.1f, d, wc * .97f); g.Box("clay", x, H + 2.1f, z, w + .12f, .12f, d + .12f, wc * .85f); if (!far) g.Face("plank", [V3(x - .4f, H + .05f, z + d / 2 + .02f), V3(x + .4f, H + .05f, z + d / 2 + .02f), V3(x + .4f, H + 1.75f, z + d / 2 + .02f), V3(x - .4f, H + 1.75f, z + d / 2 + .02f)], wd * .6f); } // 房顶上搭的小屋
            foreach (var q in h.Ops) { if (q.Door) { Door(q, Tone(Grey, 20) * .8f, wd, 1, "plank", false, .14f); continue; } Q(q.Side, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, .012f, null, V3(.02f, .017f, .014f)); if (far) continue; Bar(q.Side, q.U - q.W / 2 - .18f, q.Y + q.H + .06f, q.U + q.W / 2 + .18f, q.Y + q.H + .06f, .13f, .04f, "plank", wd); for (int i = 1; i < 4; i++) { float u = q.U - q.W / 2 + q.W * i / 4; Bar(q.Side, u, q.Y, u, q.Y + q.H, .045f, .03f, "plank", wd); } if (H2(q.U, q.Side, h.I) < .35f) Shut(q, Grey, false, q.W * .9f); }
            foreach (var q in h.Ops) if (q.Door && Roll(19, .55f)) { float w = q.W + 2.2f, y = q.Y + q.H + .25f, d = 1.9f; if ((q.Side & 1) != 0) continue; int s = q.Side == 0 ? 1 : -1; for (int e = -1; e <= 1; e += 2) Post(q.U + e * (w / 2 - .12f), s * (D2 + d - .15f), Lo, y - .1f, .075f, wd); var p = V3(q.U, y - .1f, s * (D2 + d / 2)); g.Box("reed", p.X, p.Y, p.Z, w, .16f, d, V3(.27f, .215f, .125f), 1, true); } // 门口的凉棚
            Steps("rubble", Stone);
        }

        // ---- 中国，唐宋以前：夯土墙、方柱、直棂窗，草顶为主 ----
        void Earth(bool tang)
        {
            bool tile = Roll(1, tang ? .5f : land.Year > -400 ? .16f : 0); var wc = tang && Roll(2, .5f) ? Tone(White, 3) * .85f : Tone(Mudc, 3); var wd = tang ? Mix(Lacq, Wood, R(4) * .9f) : Mix(Wood, Grey, R(4)); Walls("clay", wc, 0, H); if (!tang && !far) for (int s = 0; s < 4; s++) for (float y = .5f; y < H - .1f; y += .36f) { float u = -L(s); foreach (var q in h.Ops.Where(q => q.Side == s && q.Y < y && q.Y + q.H > y).OrderBy(q => q.U)) { Q(s, u, q.U - q.W / 2 - .05f, y, y + .025f, .006f, null, wc * .55f); u = q.U + q.W / 2 + .05f; } Q(s, u, L(s), y, y + .025f, .006f, null, wc * .55f); } // 一版一版夯的痕迹
            Band(Lo, .12f, .55f, "clay", Mudc * .9f); for (int s = 0; s < 4; s++) { var c = Cols(s, .12f); foreach (float u in c) Bar(s, u, .1f, u, H, .19f, .05f, "plank", wd); Bar(s, -L(s), H - .12f, L(s), H - .12f, .2f, .055f, "plank", wd); if (tang) { float u0 = -L(s); foreach (var q in h.Ops.Where(q => q.Side == s && q.Door).OrderBy(q => q.U)) { Bar(s, u0, .72f, q.U - q.W / 2 - .05f, .72f, .12f, .045f, "plank", wd); u0 = q.U + q.W / 2 + .05f; } Bar(s, u0, .72f, L(s), .72f, .12f, .045f, "plank", wd); } }
            foreach (var q in h.Ops) { if (q.Door) { Door(q, tang ? wd * 1.2f : Grey, wd, 2); continue; } Bars(q.Side, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, wd); }
            if (h.Ops.All(q => q.Door)) foreach (float u in Bays(0)) if (OpAt(0, u) == null) Bars(0, u - .6f, u + .6f, 1, 1.95f, wd);
            if (tile) { var (yE, rise, hd) = Eaves(.95f); float hw = W2 + .7f; Gable("clay", wc, z => yE + rise * Prof(1 - MathF.Abs(z) / hd) - .1f); Joinery.Roof(g, 0, 0, yE, hw, hd, rise, hw, 0, "barrel", GTile, GTile * 1.2f, .12f, far, .14f, null, null, .7f); Ends(hw, yE, rise, hd, wd); } else { Gable("clay", wc); Straw(Hay(6), .75f, .5f, .28f); }
        }
        // 直棂窗
        void Bars(int s, float a, float b, float c, float d, Vector3 wd) { Q(s, a, b, c, d, .008f, null, V3(.03f, .025f, .02f)); Bar(s, a - .05f, c - .05f, b + .05f, c - .05f, .1f, .06f, "plank", wd); Bar(s, a - .05f, d + .05f, b + .05f, d + .05f, .1f, .06f, "plank", wd); Bar(s, a - .03f, c, a - .03f, d, .09f, .06f, "plank", wd); Bar(s, b + .03f, c, b + .03f, d, .09f, .06f, "plank", wd); if (far) return; int n = (int)((b - a) / .13f); for (int i = 1; i < n; i++) { float u = a + (b - a) * i / n; Bar(s, u, c, u, d, .05f, .035f, null, wd); } }

        // ---- 弯屋面的公用部分 ----
        static float Prof(float v) => v * .68f + v * v * .32f;
        // 檐口多高、起多高：屋面正好从墙头上面过。vs 是山面的坡在墙面处走到几成
        (float yE, float rise, float hd) Eaves(float e, float vs = 1) { float hd = D2 + e, v = Prof(MathF.Min(vs, e / hd)), r = Rg + .14f, y = (H + .16f - r * v) / (1 - v); return (y, r - y, hd); }
        // 悬山挑出来的那截：檩头和博风板
        void Ends(float hw, float yE, float rise, float hd, Vector3 wd) { if (far) return; for (int s = -1; s <= 1; s += 2) { for (int e = -1; e <= 1; e += 2) for (int i = 0; i < 4; i++) { float v0 = i / 4f, v1 = (i + 1) / 4f, y0 = yE + rise * Prof(v0) - .13f, y1 = yE + rise * Prof(v1) - .13f, z0 = e * hd * (1 - v0), z1 = e * hd * (1 - v1); Vector3 a = V3(s * hw, y0, z0), b = V3(s * hw, y1, z1), c = V3(s * (W2 - .05f), y1, z1), d = V3(s * (W2 - .05f), y0, z0); if (s * e > 0) g.Face("plank", [d, c, b, a], wd * .6f); else g.Face("plank", [a, b, c, d], wd * .6f); } for (int e = -1; e <= 1; e += 2) for (int i = 0; i < 3; i++) { float v0 = i / 3f, v1 = (i + 1) / 3f; g.Beam("plank", V3(s * (hw - .03f), yE + rise * Prof(v0) - .13f, e * hd * (1 - v0)), V3(s * (hw - .03f), yE + rise * Prof(v1) - .13f, e * hd * (1 - v1)), .05f, .22f, wd); } foreach (float v in stackalloc float[] { .28f, .62f, 1 }) for (int e = -1; e <= 1; e += 2) { float z = e * hd * (1 - v), y = yE + rise * Prof(v) - .3f; g.Beam("plank", V3(s * (W2 - .05f), y, z), V3(s * (hw - .04f), y, z), .15f, .15f, wd); if (v == 1) break; } } }
        // 檐下的椽子头
        void Rafters(float yE, float rise, float hd, Vector3 c, int only = 0) { if (far) return; int n = (int)(W2 * 2 / .42f); float v = (hd - D2) / hd; for (int s = 1; s >= -1; s -= 2) { if (only != 0 && s != only) continue; for (int i = 0; i <= n; i++) { float x = -W2 + .06f + (W2 * 2 - .12f) * i / n; g.Beam(null, V3(x, yE + rise * Prof(v) - .21f, s * (D2 - .02f)), V3(x, yE - .19f, s * (hd - .05f)), .07f, .07f, c, 1, false); } } }
        // 一排中式窗扇、槅扇：上头密棂糊纸，下头裙板。lo 裙板占几成
        void Leaves(int s, float a, float b, float y0, float y1, Vector3 wd, float lo = .24f)
        {
            var pa = PaperC * .62f; int n = Math.Max(1, (int)MathF.Round((b - a) / .58f)); float w = (b - a) / n, ys = y0 + (y1 - y0) * lo; Q(s, a, b, y0, ys, .025f, "plank", wd); Q(s, a, b, ys, y1, .012f, null, far ? Mix(pa, wd, .45f) : pa, 1, .75f); for (int i = 0; i <= n; i++) Bar(s, a + w * i, y0, a + w * i, y1, .1f, .055f, "plank", wd); Bar(s, a, ys, b, ys, .09f, .05f, "plank", wd); Bar(s, a, y1 - .04f, b, y1 - .04f, .09f, .05f, "plank", wd); if (far) return;
            for (int i = 0; i < n; i++) { float u0 = a + w * i + .05f, u1 = u0 + w - .1f; for (int k = 1; k < 7; k++) { float u = u0 + (u1 - u0) * k / 7; Q(s, u - .012f, u + .012f, ys, y1, .026f, null, wd); } foreach (float t in stackalloc float[] { .12f, .2f, .46f, .54f, .8f, .88f }) { float y = ys + (y1 - ys) * t; Q(s, u0, u1, y - .012f, y + .012f, .028f, null, wd); } }
        }
        // 门上的横披、两侧的槅扇；没有门的间是槛墙加大窗
        void Front(Vector3 wd, Vector3 leaf, string sk, Vector3 sc, float sill, bool posts, float top)
        {
            var c = Cols(0, .1f); for (int i = 0; i + 1 < c.Length; i++)
            {
                float a = c[i] + .1f, b = c[i + 1] - .1f, m = (a + b) / 2; if (OpAt(0, m) is { } q && q.Door || h.Ops.FirstOrDefault(o => o.Side == 0 && o.Door && o.U > a && o.U < b) is { W: > 0 } && (q = h.Ops.First(o => o.Side == 0 && o.Door && o.U > a && o.U < b)) != default)
                {
                    Door(q, leaf, wd, 2, "plank", true); float y = q.Y + q.H + .12f; if (top - y > .2f) Paper(0, q.U - q.W / 2, q.U + q.W / 2, y, top, wd, PaperC, 8, 2, .05f); foreach (var (u0, u1) in stackalloc (float, float)[] { (a, q.U - q.W / 2 - .1f), (q.U + q.W / 2 + .1f, b) }) if (u1 - u0 > .3f) Leaves(0, u0, u1, .12f, top, wd, .36f); continue;
                }
                Q(0, a, b, .1f, sill, .03f, sk, sc, .85f); Bar(0, a, sill + .04f, b, sill + .04f, .09f, .1f, "plank", wd); Leaves(0, a, b, sill + .08f, top, wd, .0f);
            }
            if (posts) foreach (float u in c) Post(u, D2 + .05f, .05f, H, .12f, wd); Bar(0, -W2, top + .1f, W2, top + .1f, .22f, .1f, "plank", wd); if (H - top > .3f) Q(0, -W2, W2, top + .2f, H, .04f, "plank", wd * .8f, 1, .7f);
        }

        // ---- 华北，明清到民国：砖或土坯墙，硬山；有的瓦顶、有的草顶 ----
        void North()
        {
            bool mud = h.Mat.K == "clay", tile = Roll(1, mud ? .42f : .9f); var wc = mud ? Tone(Mudc, 2) : Tone(GBrick, 2, .2f); string wk = mud ? "clay" : "brick"; var wd = Mix(Wood, Roll(3, .35f) ? Lacq : Grey, R(4) * .8f); Walls(wk, wc, 0, H); Band(Lo, mud ? .5f : .3f, .04f, mud ? "rubble" : "ashlar", mud ? Stone * .9f : Stone * .8f);
            if (mud) for (int s = 0; s < 4; s++) for (int e = -1; e <= 1; e += 2) if (tile) Q(s, e > 0 ? L(s) - .42f : -L(s), e > 0 ? L(s) : -L(s) + .42f, .4f, H, .012f, "brick", GBrick); // 砖包四角
            bool win = h.Ops.Any(q => q.Side == 0 && !q.Door); if (win)
            {
                foreach (var q in h.Ops) { if (q.Door) { Door(q, wd * 1.1f, wd, 2, "plank", true); float y = q.Y + q.H + .12f; if (H - .25f - y > .15f) Paper(q.Side, q.U - q.W / 2, q.U + q.W / 2, y, MathF.Min(H - .2f, y + .35f), wd, PaperC, 8, 1, .05f); } else { Paper(q.Side, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, wd, PaperC, 9, 6); Bar(q.Side, q.U - q.W / 2 - .1f, q.Y - .06f, q.U + q.W / 2 + .1f, q.Y - .06f, .1f, .09f, tile ? "brick" : "plank", tile ? GBrick : wd); if (!far) Bar(q.Side, q.U - q.W / 2 - .15f, q.Y + q.H + .07f, q.U + q.W / 2 + .15f, q.Y + q.H + .07f, .14f, .05f, "plank", wd); } }
            }
            else Front(wd, wd * 1.2f, "brick", GBrick, .95f, true, H - .38f);
            if (!far && Roll(5, .55f)) foreach (var q in h.Ops) if (q.Door) { var red = V3(.30f, .03f, .02f) * (.6f + .4f * R(6)); for (int e = -1; e <= 1; e += 2) Q(q.Side, q.U + e * (q.W / 2 + .19f) - .08f, q.U + e * (q.W / 2 + .19f) + .08f, q.Y + .55f, q.Y + 1.85f, win ? .03f : .055f, null, red); } // 春联
            if (tile)
            {
                var (yE, rise, hd) = Eaves(.6f); float hw = W2 + .12f; Gable(wk, wc, z => yE + rise * Prof(1 - MathF.Abs(z) / hd) - .03f); Joinery.Roof(g, 0, 0, yE, hw, hd, rise, hw, 0, "barrel", Tone(GTile, 7), GTile * 1.25f, .03f, far, .13f, null, null, .62f); Rafters(yE, rise, hd, wd);
                for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) { for (int i = 0; i < (far ? 1 : 3); i++) { int n = far ? 1 : 3; float v0 = (float)i / n, v1 = (i + 1f) / n; g.Beam("brick", V3(s * (W2 + .06f), yE + rise * Prof(v0) - .1f, e * hd * (1 - v0)), V3(s * (W2 + .06f), yE + rise * Prof(v1) - .1f, e * hd * (1 - v1)), .16f, .2f, GBrick * .85f); } if (!far) g.Box("brick", s * (W2 - .17f), H - .75f, e * (D2 + .16f), .36f, .8f, .34f, GBrick); } // 山墙的砖檐、墀头
            }
            else { Gable(wk, wc); Straw(Hay(8), .6f, .28f, .24f); }
            if (Roll(9, .7f)) { float x = (Roll(10, .5f) ? 1 : -1) * (W2 - .45f), z = -D2 * .35f, y = H + (D2 - MathF.Abs(z)) * h.Pr; g.Box(mud ? "clay" : "brick", x, y - .4f, z, .42f, 1.25f, .42f, mud ? Mudc * .8f : GBrick * .8f); if (!far) g.Box(null, x, y + .86f, z, .26f, .05f, .26f, V3(.02f, .02f, .02f)); } // 炕的烟囱
            Steps("ashlar", Stone * .9f, .4f);
        }

        // ---- 华北，一九八〇年前后：红砖、机瓦、刷漆的大玻璃窗 ----
        void North80()
        {
            bool red = Roll(1, .62f); var wc = red ? Tone(RBrick, 2, .2f) : Tone(GBrick, 2, .2f); var fr = Roll(3, .6f) ? V3(.09f, .19f, .15f) : V3(.10f, .16f, .25f); Walls("brick", wc, 0, H); Gable("brick", wc); Band(Lo, .35f, .05f, "rubble", Stone * .9f); Band(H - .2f, H, .05f, "stony", V3(.27f, .265f, .25f)); if (Roll(4, .5f)) { foreach (var (u0, u1) in Gaps(0)) Q(0, u0, u1, .35f, .85f, .012f, "plaster", V3(.46f, .46f, .44f)); }
            bool win = h.Ops.Any(q => q.Side == 0 && !q.Door); foreach (var q in h.Ops) { if (q.Door) { Door(q, fr, fr, 2, null); if (!far) for (int e = -1; e <= 1; e += 2) Q(q.Side, q.U + e * q.W / 4 - .22f, q.U + e * q.W / 4 + .22f, q.Y + 1, q.Y + q.H - .2f, .03f, null, Dark, 1, .8f, Gl); } else Pane(q, fr, 4, 2, .06f); } if (!win) foreach (float u in Bays(0)) if (OpAt(0, u) == null) Pane(new Opening(false, 0, u, .95f, 1.7f, 1.35f), fr, 4, 2, .06f);
            Pitch("tile", red || Roll(5, .5f) ? V3(.24f, .085f, .05f) : V3(.14f, .14f, .14f), .45f, .18f, .09f, V3(.2f, .18f, .15f), V3(.2f, .09f, .06f), .2f); { float x = (Roll(10, .5f) ? 1 : -1) * (W2 - .5f); g.Box("brick", x, H, -D2 * .3f, .45f, (D2 * .7f) * h.Pr + .9f, .45f, wc * .8f); } if (!far && Roll(6, .5f)) { Bar(1, 0, H, 0, Rg + 2.2f, .06f, .06f, null, V3(.25f, .24f, .22f)); for (int i = 0; i < 4; i++) Bar(1, -.4f, Rg + 1.5f + i * .17f, .4f, Rg + 1.5f + i * .17f, .02f, .03f, null, V3(.3f, .3f, .3f), .05f); } Steps("stony", V3(.27f, .265f, .25f), .5f);
        }
        List<(float, float)> Gaps(int s) { var o = new List<(float, float)>(); float u = -L(s); foreach (var q in h.Ops.Where(q => q.Side == s && q.Door).OrderBy(q => q.U)) { o.Add((u, q.U - q.W / 2 - .05f)); u = q.U + q.W / 2 + .05f; } o.Add((u, L(s))); return o; }

        // ---- 江南：白墙黛瓦，木板壁；明代以后有马头墙 ----
        void South(bool horse)
        {
            bool mt = horse && Roll(1, .6f); var wc = Tone(White, 2, .15f) * (Roll(3, .3f) ? .8f : 1); var wd = Mix(Wood, Grey, R(4) * .7f); Walls("plaster", wc, 0, H); Band(Lo, .4f, .04f, "ashlar", Stone * .8f); Front(wd, wd * .9f, "plank", wd * 1.25f, .9f, true, H - .36f);
            var (yE, rise, hd) = Eaves(.85f); float hw = W2 + (mt ? .02f : .5f); float Y(float z) => yE + rise * Prof(1 - MathF.Abs(z) / hd) - .08f; Gable("plaster", wc, Y); Joinery.Roof(g, 0, 0, yE, hw, hd, rise, hw, 0, "barrel", Tone(GTile, 7) * .8f, GTile * .9f, mt ? .02f : .2f, far, .13f, null, null, .6f); Rafters(yE, rise, hd, wd, 1);
            if (mt) for (int s = -1; s <= 1; s += 2) // 马头墙：一级一级高过屋面
                {
                    float[] z = [D2 + .25f, D2 * .62f, D2 * .26f]; for (int i = 0; i < 3; i++) { float za = z[i], zb = i < 2 ? z[i + 1] : -z[2], y = Y(i < 2 ? zb : 0) + .42f; for (int e = -1; e <= 1; e += 2) { if (i == 2 && e < 0) break; float cz = e * (za + zb) / 2, l = MathF.Abs(za - zb); float b = i == 0 ? H - .9f : H - .1f; g.Box("plaster", s * (W2 + .02f), b, cz, .36f, y - b, l, wc, 1, true); g.Box("barrel", s * (W2 + .02f), y, cz, .58f, .12f, l + .14f, GTile * .8f, 1, true); if (!far) { g.Box(null, s * (W2 + .02f), y + .12f, cz, .2f, .14f, l, GTile); g.Box(null, s * (W2 + .02f), y + .16f, e * (za - .04f), .2f, .26f, .2f, GTile); } } }
                }
            else
            {
                if (!far) for (int s = 1; s < 4; s += 2) { Bar(s, -D2, H - .1f, D2, H - .1f, .16f, .035f, "plank", wd); foreach (float k in stackalloc float[] { -.66f, -.33f, 0, .33f, .66f }) Bar(s, k * D2, .4f, k * D2, Y(k * D2) - .1f, .15f, .035f, "plank", wd); Bar(s, -D2 * .62f, H + .75f, D2 * .62f, H + .75f, .13f, .035f, "plank", wd); Bar(s, -D2, 1.25f, D2, 1.25f, .12f, .034f, "plank", wd); } Ends(hw, yE, rise, hd, wd);
            }
            if (!far) { foreach (float u in Bays(2)) if (Roll(30 + (int)(u * 3), .5f)) { Bars(2, u - .35f, u + .35f, 1.4f, 2, wd); } if (horse) foreach (float u in Bays(0)) if (Roll(40 + (int)(u * 3), .3f) && OpAt(0, u) == null) { var c = V3(u, H - .55f, D2 + .55f); Joinery.Post(g, null, c.X, c.Y, c.Z, .28f, .12f, V3(.34f, .04f, .025f), false); } } Steps("ashlar", Stone, .5f);
        }

        // ---- 滇西：石脚土坯墙，筒板瓦 ----
        void Yunnan()
        {
            var wc = Tone(V3(.31f, .225f, .135f), 2); var wd = Mix(Wood, Grey, R(4)); Walls("adobe", wc, 0, H); Band(Lo, .85f, .06f, "rubble", Stone); Front(wd, wd, "plank", wd * 1.2f, .9f, true, H - .36f); var (yE, rise, hd) = Eaves(.9f); float hw = W2 + .55f; Gable("adobe", wc, z => yE + rise * Prof(1 - MathF.Abs(z) / hd) - .1f); Joinery.Roof(g, 0, 0, yE, hw, hd, rise, hw, 0, "barrel", Tone(GTile, 7) * 1.1f, GTile * 1.2f, .26f, far, .14f, null, null, .6f); Rafters(yE, rise, hd, wd, 1); Ends(hw, yE, rise, hd, wd); Steps("rubble", Stone, .5f);
        }

        // ---- 朝鲜：瓦房（歇山顶，翘檐）和草房（圆草顶） ----
        void Korea(bool tile)
        {
            var wd = Mix(Wood, Grey, R(1) * (tile ? .4f : .9f)); var wc = tile ? Tone(White, 2, .15f) : Roll(3, .5f) ? Tone(Mudc, 2) * 1.15f : Mix(Mudc, White, .55f); float top = H - .22f; Walls(tile ? "plaster" : "clay", wc, 0, H); Band(Lo, .14f, tile ? .75f : .5f, "rubble", Stone * 1.05f); Band(.1f, .68f, .05f, "rubble", Mix(Stone, Mudc, .35f), true);
            for (int s = 0; s < 4; s++)
            {
                var c = Cols(s, .1f); foreach (float u in c) Bar(s, u, .12f, u, H, .18f, .07f, "plank", wd); Bar(s, -L(s), top, L(s), top, .2f, .075f, "plank", wd); if (far) continue; for (int i = 0; i + 1 < c.Length; i++) { float a = c[i] + .1f, b = c[i + 1] - .1f, m = (a + b) / 2; var q = h.Ops.FirstOrDefault(o => o.Side == s && o.U > a && o.U < b); if (q.W > 0) { if (q.Door) { float l = q.W / 2; Paper(s, q.U - l, q.U, q.Y, q.Y + q.H, wd, PaperC * 1.05f, 5, 9); Paper(s, q.U, q.U + l, q.Y, q.Y + q.H, wd, PaperC * 1.05f, 5, 9); } else Paper(s, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, wd, PaperC, 5, 5); continue; } Bar(s, a, .74f, b, .74f, .12f, .055f, "plank", wd); Bar(s, a, 1.75f, b, 1.75f, .1f, .05f, "plank", wd); float r = H2(i, s, h.I); if (s == 0 || r < .3f) Paper(s, m - .42f, m + .42f, .82f, 1.7f, wd, PaperC * 1.05f, 5, 6); else { Bar(s, m, .74f, m, top, .11f, .05f, "plank", wd); } }
            }
            if (tile) { float e = 1.15f, gab = W2 * .74f, hw = W2 + e; var (yE, rise, hd) = Eaves(e, .42f * e / (hw - gab)); Joinery.Roof(g, 0, 0, yE, hw, hd, rise, gab, .42f, "barrel", GTile * 1.05f, GTile * 1.4f, .34f, far, .15f, "plaster", wc * .8f, .75f); Rafters(yE + .06f, rise, hd, wd); }
            else Dome(Hay(5), .72f, .3f, MathF.Min(1.75f, D2 * .58f));
            // 敞廊的木地板，房后的矮烟囱
            foreach (var q in h.Ops) if (q.Door) { var p = P(q.Side, q.U, .02f, .38f); bool z = (q.Side & 1) == 0; float w = MathF.Min(3.2f, L(q.Side)); g.Box("plank", p.X, .3f, p.Z, z ? w : .7f, .09f, z ? .7f : w, Grey, 1, true); if (!far) for (int i = -1; i <= 1; i += 2) { var b = P(q.Side, q.U + i * (w / 2 - .15f), 0, .6f); g.Box("rubble", b.X, Lo, b.Z, .2f, .3f - Lo, .2f, Stone); } }
            { float x = (Roll(6, .5f) ? 1 : -1) * W2 * .7f, z = -D2 - .95f; g.Box(tile ? "brick" : "rubble", x, Lo, z, .6f, 1.9f - Lo, .6f, tile ? GBrick : Stone); g.Box(tile ? "barrel" : "clay", x, 1.9f, z, .8f, .16f, .8f, tile ? GTile : Mudc * .7f); }
        }

        // ---- 顺化，一九六〇年代：粉刷墙、百叶窗、红瓦或瓦楞铁顶 ----
        static readonly Vector3[] Paint = [V3(.52f, .41f, .20f), V3(.55f, .52f, .44f), V3(.50f, .46f, .33f), V3(.36f, .45f, .46f), V3(.50f, .36f, .27f), V3(.42f, .47f, .38f)], Blind = [V3(.06f, .16f, .11f), V3(.07f, .15f, .22f), V3(.14f, .08f, .045f), V3(.10f, .20f, .17f)];
        void Mildew(float y0, float y1, float d) { if (far) return; for (int s = 0; s < 4; s++) foreach (var (a, b) in Gaps(s)) Q(s, a, b, y0, y1, .005f, "plaster", V3(.20f, .20f, .165f) * d); }
        void Hue1()
        {
            var wc = Tone(Paint[(int)(R(1) * Paint.Length)], 2, .2f); var bl = Blind[(int)(R(3) * Blind.Length)]; bool iron = Roll(4, .4f), old = !iron && Roll(5, .5f); Walls("plaster", wc, 0, H); Band(Lo, .28f, .05f, "stony", V3(.24f, .235f, .22f)); Mildew(.28f, .62f, 1); var rt = V3(.21f, .085f, .052f) * (.8f + .4f * R(6)); var wd = Wood;
            foreach (var q in h.Ops) { if (q.Door) { Door(q, bl, bl, 2, null); if (!far) for (float y = q.Y + .5f; y < q.Y + q.H - .15f; y += .12f) Q(q.Side, q.U - q.W / 2 + .1f, q.U + q.W / 2 - .1f, y, y + .03f, .022f, null, bl * .45f); continue; } Pane(q, V3(.45f, .44f, .40f), 2, 2, .05f); Shut(q, bl, true); }
            if (iron) { Gable("plaster", wc); Pitch("iron", Iron * (.75f + .4f * R(7)), .6f, .3f, .03f, V3(.2f, .2f, .2f), Iron, .16f, null); }
            else if (old) { Gable("plaster", wc, z => Ey(z)); var (yE, rise, hd) = Eaves(.7f); float Ey(float z) { var e = Eaves(.7f); return e.yE + e.rise * Prof(1 - MathF.Abs(z) / e.hd) - .06f; } float hw = W2 + .3f; Joinery.Roof(g, 0, 0, yE, hw, hd, rise, hw, 0, "barrel", rt, rt * 1.1f, .05f, far, .12f, null, null, .55f); Rafters(yE, rise, hd, wd, 1); }
            else Hip("barrel", rt, .6f, .1f, V3(.16f, .13f, .1f), rt);
            // 正面的敞廊：细柱子撑一溜披檐
            if (Roll(8, .7f)) { float y1 = H - .28f, y0 = H - .75f, d = 1.9f; int n = Math.Max(3, (int)(W2 * 2 / 2.9f)); string k = iron || Roll(9, .4f) ? "iron" : "barrel"; var c = k == "iron" ? Iron * .8f : rt; var A = V3(-W2, y0, D2 + d); var B = V3(W2, y0, D2 + d); var C = V3(W2, y1, D2); var D = V3(-W2, y1, D2); g.Face(k, [A, B, C, D], c); var t = V3(0, -.07f, 0); g.Face("plank", [B + t, A + t, D + t, C + t], wd * .8f); g.Face(null, [A + t, B + t, B, A], wd); g.Face(null, [B + t, C + t, C, B], wd); g.Face(null, [D + t, A + t, A, D], wd); for (int i = 0; i <= n; i++) { float x = -W2 + .15f + (W2 * 2 - .3f) * i / n; if (iron) Post(x, D2 + d - .15f, Lo, y0, .06f, wd); else g.Box("plaster", x, Lo, D2 + d - .17f, .2f, y0 - Lo, .2f, wc * .95f); } Band(Lo, .06f, d, "stony", V3(.26f, .25f, .23f), true, 0); }
            else Steps("stony", V3(.27f, .26f, .24f), .6f);
        }

        // ---- 顺化，二层铺面：一户一间，底下店、上头阳台 ----
        void Hue2()
        {
            var b = Bays(0); int n = b.Length; var c = Cols(0, 0); int per = 2; float fl = h.Ops.Where(q => q.Y > 2.3f).Select(q => q.Y).DefaultIfEmpty(H * .6f).Min() - .9f; var rt = V3(.21f, .085f, .052f) * (.8f + .4f * R(6)); var back = Tone(Paint[1], 2, .2f) * .85f; Walls("plaster", back, 0, H); Band(Lo, .25f, .05f, "stony", V3(.24f, .235f, .22f)); Mildew(.25f, .6f, 1); Gable("plaster", back); var dk = V3(.28f, .275f, .26f);
            for (int i = 0; i < n; i += per)
            {
                int k = 60 + i * 5; float a = c[i], e = c[Math.Min(n, i + per)], m = (a + e) / 2; var wc = Tone(Paint[(int)(R(k) * Paint.Length)], k + 1, .2f); var bl = Blind[(int)(R(k + 2) * Blind.Length)]; foreach (var (s, flip) in stackalloc (int, bool)[] { (0, false) }) { float u = a; foreach (var q in h.Ops.Where(q => q.Side == 0 && q.Y < 2.3f && q.U > a && q.U < e).OrderBy(q => q.U)) { Q(0, u, q.U - q.W / 2, .25f, H, .012f, "plaster", wc); Q(0, q.U - q.W / 2, q.U + q.W / 2, q.Y + q.H, h.Ops.Where(o => o.Side == 0 && o.Y > 2.3f && MathF.Abs(o.U - q.U) < .4f).Select(o => o.Y).DefaultIfEmpty(H).Min(), .012f, "plaster", wc); if (!q.Door) Q(0, q.U - q.W / 2, q.U + q.W / 2, .25f, q.Y, .012f, "plaster", wc); var up = h.Ops.FirstOrDefault(o => o.Side == 0 && o.Y > 2.3f && MathF.Abs(o.U - q.U) < .4f); if (up.W > 0) Q(0, q.U - q.W / 2, q.U + q.W / 2, up.Y + up.H, H, .012f, "plaster", wc); u = q.U + q.W / 2; } Q(0, u, e, .25f, H, .012f, "plaster", wc); }
                Bar(0, a, Lo + .3f, a, H + .75f, .26f, .12f, "plaster", wc * .9f); Q(0, a, e, H, H + .7f, .06f, "plaster", wc); Bar(0, a, H + .72f, e, H + .72f, .14f, .16f, null, wc * 1.05f); g.Face("plaster", [V3(e, H, D2 - .12f), V3(a, H, D2 - .12f), V3(a, H + .7f, D2 - .12f), V3(e, H + .7f, D2 - .12f)], wc * .8f); g.Face(null, [V3(a, H + .7f, D2 + .06f), V3(e, H + .7f, D2 + .06f), V3(e, H + .7f, D2 - .12f), V3(a, H + .7f, D2 - .12f)], wc);
                if (Roll(k + 3, .75f)) { float y = fl - .05f; g.Box("stony", m, y - .14f, D2 + .5f, e - a - .3f, .14f, 1, dk, 1, true); if (!far) { for (float u = a + .22f; u < e - .15f; u += .17f) g.Beam(null, V3(u, y, D2 + .96f), V3(u, y + .88f, D2 + .96f), .022f, .022f, bl * .8f, 1, false); for (int s = -1; s <= 1; s += 2) for (float z = .15f; z < .95f; z += .17f) g.Beam(null, V3(m + s * ((e - a) / 2 - .18f), y, D2 + z), V3(m + s * ((e - a) / 2 - .18f), y + .88f, D2 + z), .022f, .022f, bl * .8f, 1, false); } g.Beam(null, V3(a + .16f, y + .9f, D2 + .96f), V3(e - .16f, y + .9f, D2 + .96f), .05f, .05f, bl); }
                if (Roll(k + 4, .6f)) { float y1 = fl - .32f, y0 = y1 - .55f, d = 1.5f; var ac = Roll(k + 5, .5f) ? Iron * .8f : V3(.30f, .25f, .16f); var A = V3(a + .1f, y0, D2 + d); var B = V3(e - .1f, y0, D2 + d); var C = V3(e - .1f, y1, D2 + .02f); var D = V3(a + .1f, y1, D2 + .02f); g.Face("iron", [A, B, C, D], ac); g.Face(null, [B, A, D, C], ac * .4f); if (!far) for (int s = 0; s < 2; s++) { float x = s == 0 ? a + .15f : e - .15f; g.Beam(null, V3(x, y0, D2 + d - .05f), V3(x, y0 - .35f, D2 + .05f), .035f, .035f, V3(.1f, .1f, .1f)); } } // 雨篷
                if (!far && Roll(k + 6, .55f)) { Vector3[] sg = [V3(.34f, .05f, .03f), V3(.05f, .12f, .28f), V3(.45f, .36f, .08f), V3(.48f, .47f, .42f)]; Bar(0, a + .35f, fl + .28f + .62f, e - .35f, fl + .28f + .62f, .0f, .0f, null, sg[0]); Q(0, a + .3f, e - .3f, H + .12f, H + .58f, .08f, null, sg[(int)(R(k + 7) * sg.Length)] * .7f); }
                foreach (var q in h.Ops) if (q.Side == 0 && q.U > a && q.U < e) One(q, bl);
            }
            foreach (var q in h.Ops) if (q.Side != 0) One(q, Blind[(int)(R(5) * Blind.Length)]);
            void One(Opening q, Vector3 bl) { if (q.Door) Door(q, bl, bl, 4, null); else { Pane(q, V3(.45f, .44f, .40f), 2, 2, .05f, 0, default, null); Shut(q, bl, true); } }
            Pitch(Roll(7, .35f) ? "iron" : "barrel", Roll(7, .35f) ? Iron * .75f : rt, .0f, .05f, .08f, V3(.16f, .13f, .1f), rt, .18f); Steps("stony", dk, .6f);
        }

        // ---- 上海闸北，石库门里弄：青砖墙夹红砖带，石条门框黑漆门，户间封火墙，坡顶老虎窗 ----
        void Lilong()
        {
            bool red = Roll(1, .3f); var wc = Tone(red ? RBrick : GBrick * 1.15f, 2, .2f); var bc = red ? GBrick * 1.1f : RBrick; var st = V3(.33f, .315f, .28f); var bk = V3(.016f, .015f, .014f); var fr = V3(.16f, .075f, .04f); Walls("brick", wc, 0, H); Band(Lo, .4f, .05f, "ashlar", st * .8f); var fls = h.Rooms?.Fl ?? [0]; foreach (float y in fls) if (y > 1) Band(y - .12f, y + .14f, .035f, "brick", bc); Band(H - .22f, H + .02f, .09f, "brick", bc);
            for (int s = 0; s < 4; s += 2) { var b = Bays(s); var d0 = h.Ops.FirstOrDefault(q => q.Side == s && q.Door); int k0 = d0.W > 0 ? Array.FindIndex(b, u => MathF.Abs(u - d0.U) < .5f) : 0; for (int i = 0; i < b.Length; i++) if (((i - k0) & 1) == 0) Gate(s, b[i], MathF.Abs(b[i] - d0.U) < .5f && d0.W > 0 ? d0 : new Opening(true, s, b[i], .12f, 1.5f, 2.45f)); }
            void Gate(int s, float u, Opening q)
            {
                float a = u - q.W / 2, b = u + q.W / 2, d = q.Y + q.H; Q(s, a, b, q.Y, d, .05f, "plank", bk, .8f, 1); Q(s, a, b, Lo + .2f, q.Y, .05f, "ashlar", st); Bar(s, a - .11f, Lo + .2f, a - .11f, d, .22f, .12f, "ashlar", st); Bar(s, b + .11f, Lo + .2f, b + .11f, d, .22f, .12f, "ashlar", st); Bar(s, a - .22f, d + .13f, b + .22f, d + .13f, .26f, .13f, "ashlar", st); if (far) return; Q(s, u - .012f, u + .012f, q.Y, d, .055f, null, V3(.06f, .055f, .05f)); for (int e = -1; e <= 1; e += 2) Bar(s, u + e * .14f, q.Y + 1.05f, u + e * .14f, q.Y + 1.2f, .07f, .09f, null, V3(.24f, .16f, .05f));
                int n = 8; float r = q.W / 2 + .2f, y = d + .27f; for (int i = 0; i < n; i++) { float t0 = MathF.PI * i / n, t1 = MathF.PI * (i + 1) / n; Vector3 A(float t, float k) => P(s, u - MathF.Cos(t) * r * k, y + MathF.Sin(t) * r * .55f * k, .08f); var p0 = A(t0, 1); var p1 = A(t1, 1); var c = P(s, u, y, .08f); F4(s, "plaster", c, p1, p0, c, st * .85f); Bar(s, u - MathF.Cos(t0) * r, y + MathF.Sin(t0) * r * .55f, u - MathF.Cos(t1) * r, y + MathF.Sin(t1) * r * .55f, .12f, .14f, null, st * 1.1f); } // 门头上的半圆山花
            }
            foreach (var q in h.Ops) { if (q.Door || q.Y < 2 && OverGate(q)) continue; Pane(q, fr, 2, 3, .06f, 0, default, null, false); if (far) continue; Bar(q.Side, q.U - q.W / 2 - .12f, q.Y - .06f, q.U + q.W / 2 + .12f, q.Y - .06f, .12f, .1f, "ashlar", st); Bar(q.Side, q.U - q.W / 2 - .12f, q.Y + q.H + .1f, q.U + q.W / 2 + .12f, q.Y + q.H + .1f, .2f, .05f, "brick", bc); if (q.Y > 2 && H2(q.U, q.Y, h.I) < .13f) { int z = q.Side == 0 ? 1 : -1; if ((q.Side & 1) == 0) { g.Beam(null, V3(q.U, q.Y + .2f, z * D2), V3(q.U, q.Y + .35f, z * (D2 + 1.7f)), .04f, .04f, V3(.22f, .17f, .08f)); for (int i = 0; i < 3; i++) { float w = .22f + .18f * H2(i, q.U, 2), zz = z * (D2 + .45f + i * .45f); var cc = H2(i, q.U, 5) < .5f ? V3(.10f, .13f, .20f) : V3(.45f, .44f, .40f); g.Face(null, [V3(q.U, q.Y + .25f, zz - w / 2), V3(q.U, q.Y + .25f, zz + w / 2), V3(q.U, q.Y - .55f, zz + w / 2), V3(q.U, q.Y - .55f, zz - w / 2)], cc); g.Face(null, [V3(q.U, q.Y + .25f, zz + w / 2), V3(q.U, q.Y + .25f, zz - w / 2), V3(q.U, q.Y - .55f, zz - w / 2), V3(q.U, q.Y - .55f, zz + w / 2)], cc); } } } } // 晾衣竿
            bool OverGate(Opening q) { var b = Bays(q.Side); var d0 = h.Ops.FirstOrDefault(o => o.Side == q.Side && o.Door); int k0 = d0.W > 0 ? Array.FindIndex(b, u => MathF.Abs(u - d0.U) < .5f) : 0, i = Array.FindIndex(b, u => MathF.Abs(u - q.U) < .5f); return (q.Side & 1) == 0 && i >= 0 && ((i - k0) & 1) == 0; }
            // 前楼坡顶，后面亭子间上是晒台
            float zr = D2 * .22f, zb = -D2 * .42f, rise = 2.35f, yR = H + rise, yB = H + .15f; var tl = Tone(GTile, 8) * .95f; float e0 = .3f; Vector3 T(float x, float z, float y) => V3(x, y, z); float Yf(float z) => z > zr ? H + (D2 - z) / (D2 - zr) * rise : z > zb ? yB + (z - zb) / (zr - zb) * (yR - yB) : H; g.Face("barrel", [T(-W2, D2 + e0, H - .1f), T(W2, D2 + e0, H - .1f), T(W2, zr, yR), T(-W2, zr, yR)], tl); g.Face("barrel", [T(W2, zb, yB), T(-W2, zb, yB), T(-W2, zr, yR), T(W2, zr, yR)], tl); g.Face(null, [T(-W2, D2 + e0, H - .2f), T(W2, D2 + e0, H - .2f), T(W2, D2 + e0, H - .1f), T(-W2, D2 + e0, H - .1f)], fr); g.Face("stony", [T(-W2, zb, H), T(W2, zb, H), T(W2, -D2, H), T(-W2, -D2, H)], V3(.24f, .235f, .22f)); g.Face("brick", [T(W2, zb, H), T(-W2, zb, H), T(-W2, zb, yB), T(W2, zb, yB)], wc); g.Beam("brick", T(-W2, zr, yR + .08f), T(W2, zr, yR + .08f), .3f, .26f, GBrick);
            var cs = Cols(0, 0); for (int i = 0; i < cs.Length; i += i == 0 || cs.Length - 1 - i > 2 ? 2 : Math.Max(1, cs.Length - 1 - i)) Fire(cs[i], i == 0 ? .17f : i == cs.Length - 1 ? -.17f : 0);
            void Fire(float x, float o) { x += o; float[] z = [D2 + .1f, D2 * .62f, zr, zb * .2f, zb, -D2]; for (int i = 0; i + 1 < z.Length; i++) { float ya = Yf(z[i]) + .5f, yb = Yf(z[i + 1]) + .5f; if (i >= 4) ya = yb = H + 1.05f; float w = .17f; Vector3 A = T(x + w, z[i], H - .1f), B = T(x + w, z[i + 1], H - .1f), C = T(x + w, z[i + 1], yb), E = T(x + w, z[i], ya), k = V3(-2 * w, 0, 0); g.Face("brick", [A, B, C, E], wc); g.Face("brick", [B + k, A + k, E + k, C + k], wc); g.Face("barrel", [E, C, C + k, E + k], tl * .9f); if (i == 0) g.Face("brick", [A + k, A, E, E + k], wc); if (i == z.Length - 2) g.Face("brick", [B, B + k, C + k, C], wc); } } // 户间的封火墙
            Q(2, -W2, W2, H, H + 1.05f, 0, "brick", wc); Q(2, W2, -W2, H, H + 1.05f, -.2f, "brick", wc * .8f); g.Face("ashlar", [T(W2, -D2, H + 1.05f), T(-W2, -D2, H + 1.05f), T(-W2, -D2 + .2f, H + 1.05f), T(W2, -D2 + .2f, H + 1.05f)], st);
            var bs = Bays(0); for (int i = 0; i < bs.Length; i++) { if ((i & 1) != 0 || !Roll(50 + i, .7f)) continue; float x = bs[i], z1 = D2 * .68f, yb = Yf(z1) - .1f, yt = yb + 1.35f, zi = zr + .25f, w = .75f; g.Face("plank", [T(x - w, z1, yb), T(x + w, z1, yb), T(x + w, z1, yt), T(x - w, z1, yt)], fr); g.Face("plank", [T(x + w, z1, yb), T(x + w, zi, yb), T(x + w, zi, yt + .3f), T(x + w, z1, yt)], fr * .8f); g.Face("plank", [T(x - w, zi, yb), T(x - w, z1, yb), T(x - w, z1, yt), T(x - w, zi, yt + .3f)], fr * .8f); g.Face("barrel", [T(x - w - .15f, z1 + .2f, yt + .02f), T(x + w + .15f, z1 + .2f, yt + .02f), T(x + w + .15f, zi, yt + .42f), T(x - w - .15f, zi, yt + .42f)], tl); for (int e = -1; e <= 1; e += 2) { float q = x + e * .36f; g.Face(null, [T(q - .3f, z1 + .02f, yb + .5f), T(q + .3f, z1 + .02f, yb + .5f), T(q + .3f, z1 + .02f, yt - .12f), T(q - .3f, z1 + .02f, yt - .12f)], Dark, default, 0, Gl); } } // 老虎窗
        }
    }
}
