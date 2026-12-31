using System;
using System.Collections.Generic;

namespace Era.Sim;

public static partial class Skirmish
{
    // 摆阵用的一张干净地图：地形、路网、掩体，外加网页版 tac.js 那张 8 米一格的过路费图（同年代的阵地要和网页版对得上，只能用同一张图）。
    // 路网和掩体要用才建。最近两张图留着，界面反复预览不用重来。建好以后只读，可以多线程用
    public sealed class Field
    {
        public readonly LandData D; public readonly LandState L; readonly object _lk = new(); Nav _nav; Cover _cov; readonly float[][] _c = new float[6][]; int[] _cs; float[] _cx, _cz, _cw;
        readonly int NW, CN; readonly float NO, CO; public const float Inf = 1e9f;
        Field(string file, bool wide)
        {
            D = LandData.Load(file, wide); L = new LandState(D);
            NW = (D.Border + 4) / 4; NO = -4 * NW;
            CN = (D.Radius + 8) / 4; CO = -4 * CN;
        }
        public Nav Nav { get { lock (_lk) return _nav ??= new Nav(L); } }
        public Cover Cover { get { lock (_lk) { _nav ??= new Nav(L); return _cov ??= new Cover(L); } } }

        static readonly Field[] _keep = new Field[2]; static readonly string[] _key = new string[2];
        public static Field Of(string file, bool wide = false)
        {
            lock (_keep) { for (int i = 0; i < 2; i++) if (_key[i] == file && (_keep[i].D.Radius > C.Half) == wide) { if (i == 1) { (_keep[0], _keep[1]) = (_keep[1], _keep[0]); (_key[0], _key[1]) = (_key[1], _key[0]); } return _keep[0]; } }
            var f = new Field(file, wide); lock (_keep) { _keep[1] = _keep[0]; _key[1] = _key[0]; _keep[0] = f; _key[0] = file; } return f;
        }

        // ---- 8 米一格的过路费：0 步兵 1 散兵 2 骑兵 3 火炮 4 战象 5 战车；Inf 过不去 ----
        static readonly float[] Tv = [1, 1, 1, 1, 1, 1, .74f, .92f, .5f, .42f, .72f, .3f, .9f, 1, .84f, .7f, 1, .6f, .5f, .55f, .55f, .35f, .75f, .35f, 0, 0, 0, 0, 0, 0, .5f, .6f, .34f, .2f, .4f, .18f, 1.06f, 1.06f, 1.05f, 1.3f, 1, 1.15f, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, .5f, .7f, .45f, .25f, .85f, .15f, .66f, .85f, .42f, .25f, .5f, .2f, 1, 1, 1, 1, 1, 1, .8f, .85f, .65f, .6f, .5f, .5f, .68f, .75f, .5f, .3f, .7f, .25f, .95f, 1, .8f, .5f, .95f, .5f, .3f, .4f, .15f, .12f, .5f, .1f]; // 每个地形码六个数：走多快
        int Ci(double x, double z) => Math.Clamp((int)Math.Floor((z - NO) / 8), 0, NW - 1) * NW + Math.Clamp((int)Math.Floor((x - NO) / 8), 0, NW - 1);
        float[] Costs(int k)
        {
            lock (_c)
            {
                if (_c[k] != null) return _c[k]; var C = new float[NW * NW]; Array.Fill(C, Inf); var g = D.Code; int G = D.Grid;
                for (int j = 0; j < NW; j++) for (int i = 0; i < NW; i++)
                    {
                        float x = NO + 8 * i + 4, z = NO + 8 * j + 4; if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) > D.Radius + 46) continue; double s = 0; int n = 0, bad = 0; bool rd = false;
                        for (int b = 2 * j - 1; b <= 2 * j; b++) for (int a = 2 * i - 1; a <= 2 * i; a++) { if (a < 0 || b < 0 || a >= G || b >= G) continue; int c = g[b * G + a]; float v = Tv[c * 6 + k]; if (c == 6 || c == 7 && !L.Wet(2 - D.Border + 4 * a, 2 - D.Border + 4 * b)) rd = true; if (v == 0) bad++; else { s += 1.0 / v; n++; } }
                        if (bad > 0 && !rd || n == 0) continue; double sx = D.Bare(x + 5, z) - D.Bare(x - 5, z), sz = D.Bare(x, z + 5) - D.Bare(x, z - 5), sl = Math.Sqrt(sx * sx + sz * sz) / 10; C[j * NW + i] = (float)((rd && bad > 0 ? 1.1 : s / n) * (1 + Math.Max(0, sl - .12) * 3));
                    }
                var C0 = (float[])C.Clone();
                foreach (var q in D.Boxes) { float e = q.Bar ? 3.2f : k > 2 ? 3 : 1.5f, r = q.R + e + 6; for (int j = Math.Max(0, Fl(q.Z - r)); j <= Math.Min(NW - 1, Fl(q.Z + r)); j++) for (int i = Math.Max(0, Fl(q.X - r)); i <= Math.Min(NW - 1, Fl(q.X + r)); i++) { float x = NO + 8 * i + 4 - q.X, z = NO + 8 * j + 4 - q.Z, a = MathF.Abs(q.C * x - q.S * z) - q.W, b = MathF.Abs(q.S * x + q.C * z) - q.D; if (MathF.Max(a, b) < e) C[j * NW + i] = q.Bar || k > 2 ? Inf : C[j * NW + i] + 2.5f; } }
                foreach (var f in D.Forts) for (int j = Math.Max(0, Fl(f.Z - f.D)); j <= Math.Min(NW - 1, Fl(f.Z + f.D)); j++) for (int i = Math.Max(0, Fl(f.X - f.W)); i <= Math.Min(NW - 1, Fl(f.X + f.W)); i++) if (MathF.Max(MathF.Abs(NO + 8 * i + 4 - f.X) - f.W / 2, MathF.Abs(NO + 8 * j + 4 - f.Z) - f.D / 2) < 3) C[j * NW + i] = Inf;
                foreach (var p in D.Passages) if (p.K == "门") for (float t = -p.L; t <= p.L; t += 2) for (float v = -MathF.Min(p.W / 2 - 1, 30); v <= p.W / 2 - 1 && v <= 30; v += 2) { int q = Ci(p.X + p.Nx * t + p.Nz * v, p.Z + p.Nz * t - p.Nx * v); if (C[q] >= Inf && C0[q] < Inf) C[q] = C0[q] * 1.2f; }         // 门洞比一格还窄：沿着中线把路打通
                var W = (float[])C.Clone(); for (int j = 1; j < NW - 1; j++) for (int i = 1; i < NW - 1; i++) { int q = j * NW + i; if (W[q] >= Inf) continue; int b = (W[q - 1] >= Inf ? 1 : 0) + (W[q + 1] >= Inf ? 1 : 0) + (W[q - NW] >= Inf ? 1 : 0) + (W[q + NW] >= Inf ? 1 : 0); if (b is 1 or 2) C[q] *= 1.35f; }
                return _c[k] = C;
            }
        }
        int Fl(float v) => (int)MathF.Floor((v - NO) / 8);
        public float Price(double x, double z, int k) => Costs(k)[Ci(x, z)];
        // 离得最近的能站的格子
        public (double x, double z) Snap(double x, double z, int k)
        {
            var C = Costs(k); if (C[Ci(x, z)] < Inf) return (x, z); double bd = 1e9; (double x, double z) b = (x, z); int i0 = (int)Math.Floor((x - NO) / 8), j0 = (int)Math.Floor((z - NO) / 8);
            for (int r = 1; r <= 26; r++) { for (int j = j0 - r; j <= j0 + r; j++) for (int i = i0 - r; i <= i0 + r; i++) { if (Math.Max(Math.Abs(i - i0), Math.Abs(j - j0)) != r || i < 0 || j < 0 || i >= NW || j >= NW || C[j * NW + i] >= Inf) continue; double X = Math.Clamp(x, NO + 8 * i + 1, NO + 8 * i + 7), Z = Math.Clamp(z, NO + 8 * j + 1, NO + 8 * j + 7), d = Math.Sqrt((X - x) * (X - x) + (Z - z) * (Z - z)); if (d < bd) { bd = d; b = (X, Z); } } if (bd <= r * 8) return b; }
            return b;
        }
        // 从一点出发步兵走得到的格子
        public Func<double, double, bool> Reach(double x, double z)
        {
            var C = Costs(0); var M = new bool[NW * NW]; var (a, b) = Snap(x, z, 0); var Q = new Stack<int>(); int s = Ci(a, b); M[s] = true; Q.Push(s); Span<int> nb = [-1, 1, -NW, NW];
            while (Q.TryPop(out int q)) foreach (int d in nb) { int o = q + d; if (o < 0 || o >= NW * NW || M[o] || C[o] >= Inf) continue; M[o] = true; Q.Push(o); } return (X, Z) => M[Ci(X, Z)];
        }
        // 站在这儿看得见那儿吗。近现代地图用战壕版的规则，其余照网页版 land.js：树高 10 米，44 米厚的林子才挡死
        public bool Los(double X0, double Z0, float e0, double X1, double Z1, float e1)
        {
            float x0 = (float)X0, z0 = (float)Z0, x1 = (float)X1, z1 = (float)Z1; if (D.Ww) return L.Los(x0, z0, e0, x1, z1, e1); float d = M0.Hyp(x1 - x0, z1 - z0), a = L.Y(x0, z0) + e0, b = L.Y(x1, z1) + e1, w = 0, o = 0; int n = Math.Max(2, Math.Min(60, (int)(d / 8))), last = -1; float st = d / n;
            for (int i = 1; i < n; i++)
            {
                float t = (float)i / n, x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t, y = a + (b - a) * t, h = D.Bare(x, z); if (h > y) return false; int c = L.At(x, z); if (c == 1 && y < h + 10) { if ((w += st) > 44) return false; } else if (c == 14 && y < h + 5) { if ((o += st) > 130) return false; }
                int g = (int)MathF.Floor(x / 16) * 1024 + (int)MathF.Floor(z / 16); if (g == last) continue; last = g; foreach (int p in L.BoxesAt(x, z)) { var q = L.Boxes[p]; if (!q.Thin && y < q.Y + q.H && !(q.Lo > 0 && y < q.Y + q.Lo) && q.Slab(x0, z0, x1, z1) && M0.Hyp(q.X - x0, q.Z - z0) > q.R + 1 && M0.Hyp(q.X - x1, q.Z - z1) > q.R + 1) return false; }
            }
            return true;
        }
        // 周围 r 米里掩体的分量加起来，够 max 就不再数
        public float Shelter(double X, double Z, float r, float max)
        {
            var C = Cover; lock (_c) if (_cs == null) { var s = new int[CN * CN + 1]; int m = 0; for (int i = 0; i < C.N; i++) if (!C.S[i].Dead) { s[Bin(C.S[i].X, C.S[i].Z) + 1]++; m++; } for (int i = 0; i < CN * CN; i++) s[i + 1] += s[i]; var at = (int[])s.Clone(); _cx = new float[m]; _cz = new float[m]; _cw = new float[m]; for (int i = 0; i < C.N; i++) if (!C.S[i].Dead) { int q = at[Bin(C.S[i].X, C.S[i].Z)]++; _cx[q] = C.S[i].X; _cz[q] = C.S[i].Z; _cw[q] = Cover.Kinds[(int)C.S[i].K].W; } _cs = s; }
            float x = (float)X, z = (float)Z, v = 0; int a0 = Math.Max(0, (int)((x - r - CO) / 8)), a1 = Math.Min(CN - 1, (int)((x + r - CO) / 8)), b0 = Math.Max(0, (int)((z - r - CO) / 8)), b1 = Math.Min(CN - 1, (int)((z + r - CO) / 8)); for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) for (int i = _cs[b * CN + a]; i < _cs[b * CN + a + 1]; i++) { float dx = _cx[i] - x, dz = _cz[i] - z; if (dx * dx + dz * dz <= r * r && (v += _cw[i]) >= max) return max; }
            return v;
        }
        int Bin(float x, float z) => Math.Clamp((int)((z - CO) / 8), 0, CN - 1) * CN + Math.Clamp((int)((x - CO) / 8), 0, CN - 1);

        // 这个点站不得：1 出了战场 2 深水 3 房子、墙、碉堡里 4 大石头上 5 院子里（只有进驻的能站）0 没事。e 离墙留多宽
        public int Bad(float x, float z, float e = .4f, bool yard = false)
        {
            if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) > D.Radius - 15) return 1; if (L.Wet(x, z)) return 2; foreach (int i in L.BoxesAt(x, z)) { var b = L.Boxes[i]; if (b.Lo <= 0 && b.Has(x, z, e) && !Low(b)) return 3; } if (OnRock(x, z, e)) return 4;
            if (!yard) foreach (var f in D.Forts) if (x > f.X0 - e - 1 && x < f.X1 + e + 1 && z > f.Z0 - e - 1 && z < f.Z1 + e + 1) return 5; return 0;
        }
        bool Low(Box b) { if (b.Hs == null || b.Hs.Length == 0) return false; foreach (int h in b.Hs) if (h < 0 || !D.Houses[h].Ruined) return false; return true; }                             // 开战前就是废墟的，人爬得进去
        int[] _rh, _rn; bool OnRock(float x, float z, float e)
        {
            lock (_c) if (_rh == null) { var rh = new int[CN * CN]; Array.Fill(rh, -1); _rn = new int[D.Rocks.Length]; for (int i = 0; i < _rn.Length; i++) if (D.Rocks[i].R > .72f) { int c = Bin(D.Rocks[i].X, D.Rocks[i].Z); _rn[i] = rh[c]; rh[c] = i; } _rh = rh; } // 小石头人跨得过去
            int a = (int)((x - CO) / 8), b = (int)((z - CO) / 8); for (int j = Math.Max(0, b - 1); j <= Math.Min(CN - 1, b + 1); j++) for (int i = Math.Max(0, a - 1); i <= Math.Min(CN - 1, a + 1); i++) for (int k = _rh[j * CN + i]; k >= 0; k = _rn[k]) { var r = D.Rocks[k]; if (M0.Hyp(r.X - x, r.Z - z) < r.R * .85f + e * .5f) return true; } return false;
        }
    }
}
