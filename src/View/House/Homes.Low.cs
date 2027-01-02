using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    sealed partial class Hut
    {
        // ---- 低地国家，十七世纪（马斯特里赫特）：红砖夹白泥灰岩横带，台阶形山墙，陡瓦顶，十字窗，下半扇有木板窗 ----
        void Dutch()
        {
            Vector3 ms = Tone(V3(.43f, .385f, .285f), 3, .15f); bool marl = Roll(1, .2f); var bk = marl ? ms * .95f : Tone(V3(.25f, .10f, .065f), 2, .2f); string wk = marl ? "ashlar" : "brick"; bool step = Roll(5, .74f); var ro = Roll(6, .25f) ? V3(.085f, .09f, .1f) : Mix(V3(.235f, .085f, .05f), V3(.16f, .075f, .05f), R(7)); string rk = ro.X < .1f ? "slate" : "tile"; var oak = Mix(Wood, Grey, R(8) * .7f); var iron = V3(.045f, .042f, .04f); float p = h.Pr; var sh = Roll(9, .5f) ? V3(.13f, .03f, .022f) : V3(.035f, .075f, .045f);
            Walls(wk, bk, 0, H); Band(Lo, .5f, .05f, "rubble", Tone(Stone, 4)); var ys = new List<float>(); if (!marl) for (float y = 1.3f; y < Rg - .7f; y += .78f) ys.Add(y); foreach (float y in ys) if (y < H - .2f) Band(y, y + .13f, .012f, null, ms, false); Band(H - .14f, H, .07f, marl ? "ashlar" : "brick", bk * 1.08f);
            int n = Math.Clamp((int)MathF.Round(D2 / .8f), 3, 6); float Half(float y) { if (!step) return MathF.Max(0, D2 - (y - H) / p); for (int i = 0; i < n; i++) if (y < H + D2 * (i + 1) / n * p + .32f) return D2 * (1 - i / (float)n); return 0; }
            if (!step) Gable(wk, bk); else for (int s = -1; s <= 1; s += 2) for (int i = 0; i < n; i++)
                    {
                        float a = D2 * (1 - i / (float)n), b = D2 * (1 - (i + 1) / (float)n), y0 = H + D2 * i / n * p + (i == 0 ? 0 : .32f), y1 = H + D2 * (i + 1) / n * p + .32f, x = s * (W2 - .17f); g.Box(wk, x, y0, 0, .34f, y1 - y0, 2 * a, bk); if (i == n - 1) g.Box("stony", x, y1, 0, .46f, .09f, 2 * a + .1f, ms); else for (int e = -1; e <= 1; e += 2) g.Box("stony", x, y1, e * (a + b) / 2, .46f, .09f, a - b + .1f, ms);
                    }
            for (int s = 1; s < 4; s += 2)
            {
                foreach (float y in ys) if (y > H && Half(y + .13f) > .35f) { float w = Half(y + .13f) - (step ? 0 : .12f); Q(s, -w, w, y, y + .13f, .012f, null, ms); }
                if (Rg - H > 2.6f) { var q = new Opening(false, s, 0, H + .45f, .8f, 1.05f); Cross(q, false); } if (Rg - H > 3.9f) { var q = new Opening(false, s, 0, H + 2.15f, .6f, .75f); Q(s, -.3f, .3f, H + 2.15f, H + 2.9f, .02f, "plank", oak * .8f); if (!far) Bar(s, -.4f, q.Y - .06f, .4f, q.Y - .06f, .12f, .06f, "stony", ms); }
                if (!far) foreach (float z in new[] { -.55f, .55f }) { Tie(s, z * D2, H - .5f); if (Half(H + 1.7f) > D2 * .5f) Tie(s, z * D2 * .8f, H + 1.15f); } // 拉墙的铁锚
            }
            void Tie(int s, float u, float y) { Bar(s, u - .09f, y, u + .09f, y + .5f, .045f, .03f, null, iron); }
            foreach (var q in h.Ops) { if (q.Door) { Door(q, sh, ms, 1, "plank", false, .14f); if (!far) { Bar(q.Side, q.U - q.W / 2 - .2f, q.Y + q.H + .2f, q.U + q.W / 2 + .2f, q.Y + q.H + .2f, .14f, .09f, "stony", ms); } continue; } Cross(q, q.Side is 0 or 2); }
            void Cross(Opening q, bool shut) { Pane(q, oak, 2, 4, .055f, .1f, ms, "stony"); if (!far) { Bar(q.Side, q.U - q.W / 2, q.Y + q.H * .5f, q.U + q.W / 2, q.Y + q.H * .5f, .08f, .035f, "stony", ms); Bar(q.Side, q.U, q.Y, q.U, q.Y + q.H, .07f, .034f, "stony", ms); } if (shut) Shut(q with { H = q.H * .5f }, sh, false); }
            Pitch(rk, ro, .24f, step ? -.3f : .03f, .09f, oak, rk == "slate" ? V3(.16f, .16f, .165f) : ro * 1.1f, .2f); Steps("stony", ms * .7f); Stack("brick", RBrick * .85f, .9f, .62f, false);
        }

        // ---- 奥地利、摩拉维亚、波希米亚的长条农舍：白灰或者赭黄的厚墙，陡顶（草、木瓦，后来是瓦），小窗，木板山墙；1866 年波希米亚还有一半是原木房 ----
        void Streck()
        {
            int yr = land.Year; bool log = yr > 1850 && Roll(1, .45f), barn = !log && Roll(2, .12f); Vector3[] W = [V3(.52f, .50f, .44f), V3(.54f, .525f, .48f), V3(.47f, .37f, .19f), V3(.50f, .43f, .29f), V3(.48f, .47f, .42f)]; var wc = Tone(W[(int)(R(3) * W.Length)], 4, .12f); var wd = Mix(Wood, Grey, R(5) * .9f); var lime = Tone(V3(.50f, .48f, .42f), 6, .1f); var trim = V3(.54f, .53f, .49f);
            if (log)
            {
                var lc = Mix(V3(.10f, .065f, .04f), V3(.15f, .12f, .09f), R(7)); Walls("plank", lc, 0, H); int i = 0; for (float y = .46f; y < H - .1f; y += .36f, i++) { Band(y, y + .075f, .012f, null, lime, false); if (far) continue; for (int c = 0; c < 4; c++) { float sx = c < 2 ? 1 : -1, sz = (c & 1) == 0 ? 1 : -1; if (i % 2 == 0) g.Box("plank", sx * (W2 + .09f), y + .09f, sz * (D2 - .13f), .2f, .25f, .24f, lc * 1.1f); else g.Box("plank", sx * (W2 - .13f), y + .09f, sz * (D2 + .09f), .24f, .25f, .2f, lc * 1.1f); } } // 原木中间抹白灰的缝、墙角出头
                Band(Lo, .46f, .1f, "rubble", lime * .85f);
            }
            else { Walls("plaster", wc, 0, H); var bl = Roll(8, .3f) ? V3(.15f, .19f, .24f) : Roll(8, .6f) ? V3(.22f, .21f, .195f) : V3(.20f, .15f, .11f); Band(Lo, .48f, .03f, "plaster", bl, false); if (!far && Roll(9, .45f)) Band(H - .3f, H - .14f, .03f, null, trim); }
            bool board = log || Roll(10, .6f); var gb = Mix(V3(.13f, .085f, .05f), Grey, R(11)); Gable(board ? "plank" : "plaster", board ? gb : wc); for (int s = 1; s < 4; s += 2)
            {
                float y1 = H + (Rg - H) * .38f; if (board && !far) { Bar(s, -D2, H + .05f, D2, H + .05f, .2f, .07f, "plank", wd); float w = D2 - .4f / h.Pr; for (float z = -w; z <= w; z += .42f) Bar(s, z, H + .1f, z, H + (D2 - MathF.Abs(z)) * h.Pr - .06f, .05f, .03f, "plank", gb * .75f); }
                for (int e = -1; e <= 1; e += 2) { Q(s, e * .75f - .17f, e * .75f + .17f, y1, y1 + .5f, .035f, null, Dark * .6f); if (!far) { Bar(s, e * .75f - .22f, y1 - .03f, e * .75f + .22f, y1 - .03f, .06f, .06f, null, trim); Bar(s, e * .75f - .22f, y1 + .53f, e * .75f + .22f, y1 + .53f, .06f, .06f, null, trim); } }
            }
            var fr = Roll(12, .6f) ? V3(.50f, .49f, .46f) : V3(.05f, .10f, .055f); var dr = Roll(13, .4f) ? V3(.05f, .10f, .055f) : Roll(13, .7f) ? V3(.16f, .09f, .045f) : Grey; bool sh = Roll(14, .4f); foreach (var q in h.Ops) { if (q.Door) { Door(q, dr, log ? wd : trim, 1); continue; } Pane(q, fr, 2, 3, .05f, .09f, log ? lime : trim); if (sh && q.Side != 2) Shut(q, V3(.05f, .09f, .05f), false); }
            float u = R(15); if (u < (yr > 1850 ? .3f : .5f)) Straw(Hay(16), .5f, .36f, .3f); else if (u < (yr > 1850 ? .62f : .84f)) { var sc = Mix(V3(.17f, .145f, .12f), V3(.12f, .09f, .065f), R(17)); Pitch("shingle", sc, .48f, .34f, .09f, wd, sc * .9f, .16f); } else { var ro = Mix(V3(.20f, .085f, .05f), V3(.15f, .075f, .05f), R(18)); Pitch("tile", ro, .42f, .26f, .1f, wd, ro * .95f, .2f); }
            Steps("rubble", Stone); Stack(Roll(19, .6f) ? "plaster" : "brick", Roll(19, .6f) ? lime * .9f : RBrick * .9f, .8f, .62f, false); if (far || barn) return;
            foreach (var q in h.Ops) if (q is { Side: 0, Door: true }) { float x = q.U + (q.U > 0 ? -1 : 1) * 1.55f; if (OpAt(0, x) is { Door: true }) break; g.Box("plank", x, .38f, D2 + .28f, 1.5f, .06f, .34f, wd); for (int e = -1; e <= 1; e += 2) g.Box("plank", x + e * .6f, Lo, D2 + .28f, .1f, .38f - Lo, .3f, wd * .8f); break; } // 门口的长凳
        }

        // ---- 顺化皇城的东波门：老砖城台，当中一个拱门洞，上头两层朱柱瓦顶的楼 ----
        void Gatehouse()
        {
            const float T = 6.4f; var bk = V3(.235f, .175f, .135f); var gy = V3(.27f, .255f, .225f); var red = V3(.23f, .055f, .035f); var tl = V3(.17f, .12f, .085f); var rd = V3(.34f, .32f, .28f); Walls("brick", bk, 0, T); Band(Lo, .9f, .08f, "rubble", gy); Band(T - .5f, T - .32f, .09f, "plaster", gy); Band(T - .16f, T + .02f, .16f, "plaster", gy);
            g.Face("stony", [V3(-W2, T, D2), V3(W2, T, D2), V3(W2, T, -D2), V3(-W2, T, -D2)], V3(.2f, .19f, .175f)); for (int s = 0; s < 4; s++) { Bar(s, -L(s), T + .45f, L(s), T + .45f, .9f, .12f, "brick", bk * 1.05f); float e = L(s); F4(s, "brick", P(s, e, T, -.3f), P(s, -e, T, -.3f), P(s, -e, T + .9f, -.3f), P(s, e, T + .9f, -.3f), bk * .9f); F4(s, "plaster", P(s, -e, T + .9f, .12f), P(s, e, T + .9f, .12f), P(s, e, T + .9f, -.3f), P(s, -e, T + .9f, -.3f), gy); }
            for (int s = 0; s < 4; s += 2) // 前后都看得出门洞；能进的是前头那扇
            {
                const float r = 1.55f, y0 = 2.5f; int n = far ? 6 : 14; var v = new List<Vector3> { P(s, -r, .05f, .02f), P(s, r, .05f, .02f) }; for (int i = 0; i <= n; i++) { float a = MathF.PI * i / n; v.Add(P(s, r * MathF.Cos(a), y0 + r * MathF.Sin(a), .02f)); } g.Face(null, v.ToArray(), V3(.03f, .026f, .022f)); for (int i = 0; i < n; i++) { float a = MathF.PI * i / n, b = MathF.PI * (i + 1) / n; Bar(s, (r + .16f) * MathF.Cos(b), y0 + (r + .16f) * MathF.Sin(b), (r + .16f) * MathF.Cos(a), y0 + (r + .16f) * MathF.Sin(a), .32f, .07f, "stony", gy); } for (int e = -1; e <= 1; e += 2) Bar(s, e * (r + .16f), .9f, e * (r + .16f), y0, .32f, .07f, "stony", gy);
                if (s == 2 || far) { Q(s, -r + .1f, r - .1f, .06f, y0, .03f, "plank", red * .5f); continue; } for (int e = -1; e <= 1; e += 2) { float a = e < 0 ? -r + .05f : .62f; Q(s, a, a + r - .67f, .06f, y0 + .3f, .035f, "plank", red * .6f); } Bar(s, -r + .05f, y0 + .1f, r - .05f, y0 + .1f, .2f, .05f, "plank", red * .5f);
            }
            foreach (var q in h.Ops) if (!q.Door && !(q.Side == 2 && MathF.Abs(q.U) < 1.9f)) { Q(q.Side, q.U - q.W / 2, q.U + q.W / 2, q.Y, q.Y + q.H, .012f, null, Dark * .5f); if (!far) { Bar(q.Side, q.U - q.W / 2 - .06f, q.Y + q.H + .05f, q.U + q.W / 2 + .06f, q.Y + q.H + .05f, .12f, .06f, "stony", gy); Bar(q.Side, q.U - q.W / 2 - .06f, q.Y - .05f, q.U + q.W / 2 + .06f, q.Y - .05f, .1f, .06f, "stony", gy); } }
            Deck(T, W2 - 1.1f, D2 - 1.1f, 3, 2.7f); float y2 = T + 3.3f; Joinery.Skirt(g, T + 2.55f, W2 + .1f, D2 + .1f, W2 - 2.1f, D2 - 2, 1.5f, "barrel", tl, rd, .32f, far); Deck(y2 + .55f, W2 - 2.1f, D2 - 2, 3, 2.1f); Joinery.Roof(g, 0, 0, y2 + 2.55f, W2 - .9f, D2 - .8f, 2.3f, W2 - 2.5f, .42f, "barrel", tl, rd, .36f, far); g.Box("stony", 0, Lo, D2 + .35f, 3.4f, .04f - Lo, .8f, gy * .8f);
            void Deck(float y, float hw, float hd, int n, float ht) { g.Box("plaster", 0, y, 0, 2 * hw - .5f, ht, 2 * hd - .5f, V3(.36f, .30f, .17f)); for (int j = -1; j <= 1; j += 2) for (int i = 0; i <= n; i++) Post(-hw + 2 * hw * i / n, j * hd, y, y + ht, .13f, red); for (int i = -1; i <= 1; i += 2) Post(i * hw, 0, y, y + ht, .13f, red); for (int j = -1; j <= 1; j += 2) { g.Beam("plank", V3(-hw, y + ht - .15f, j * hd), V3(hw, y + ht - .15f, j * hd), .14f, .28f, red * .8f); g.Beam("plank", V3(j * hw, y + ht - .15f, -hd), V3(j * hw, y + ht - .15f, hd), .14f, .28f, red * .8f); if (!far) for (int i = 0; i < n; i++) Joinery.Lattice(g, -hw + 2 * hw * i / n + .15f, -hw + 2 * hw * (i + 1) / n - .15f, y + .1f, ht - .5f, j * (hd - .22f), j, red * .9f, far); } }
        }
    }
}
