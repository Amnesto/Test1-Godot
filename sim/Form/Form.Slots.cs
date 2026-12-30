using System;
using System.Collections.Generic;

namespace Era.Sim;

// 队形：阵位怎么排、谁站哪个、有人倒下怎么补、过窄处怎么收拢
public sealed partial class FormBrain
{
    float Sx => U.Horse ? 1.55f : U.Cls == Cls.Gen ? 1.5f : .78f; float Sz => U.Horse ? 3.1f : U.Cls == Cls.Gen ? 1.9f : 1.05f;                        // 一个人占的正面、纵深（米）
    int DefFiles(Form f) { int n = Math.Max(1, U.N); if (U.Cls == Cls.Gen) return 5; if (U.Cls == Cls.Cav) return f == Form.Column ? Math.Max(4, (n + 5) / 6) : (n + 1) / 2; return f switch { Form.Column => Math.Clamp((int)MathF.Round(MathF.Sqrt(n * 2.4f)), 6, 24), Form.Skirm => (n + 1) / 2, _ => (int)MathF.Ceiling((float)n / Math.Max(1, K.Ranks)) }; }

    // 按现在的人数、队形、正面排阵位。只算位置，不管谁站哪儿
    void Layout()
    {
        int n = Math.Max(1, U.N); if (S.Length < n) S = new Slot[Math.Max(n, U.N0)]; SN = n; var f = U.Form; float sx = Sx, sz = Sz; if (f == Form.Skirm) { sx = 2.6f; sz = 5; }
        if (f == Form.Square)
        {
            int rk = U.Pike && n >= 60 ? 4 : n >= 90 ? 3 : 2, side = Math.Max(3, (int)MathF.Ceiling(n / (4f * rk) + rk - 1)), c = 0; float h = (side - 1) * .36f + rk * .45f;
            for (int r = 0; r < rk && c < n; r++) { float hh = h - r * .95f; int e = Math.Max(2, (int)MathF.Round(hh * 2 / .72f)); for (int s = 0; s < 4 && c < n; s++) for (int i = 0; i < e && c < n; i++) { float a = -hh + (i + .5f) * (2 * hh / e); S[c++] = s switch { 0 => new Slot { A = a, B = hh, R = (short)r }, 1 => new Slot { A = hh, B = -a, Ang = C.PI / 2, R = (short)r }, 2 => new Slot { A = -a, B = -hh, Ang = C.PI, R = (short)r }, _ => new Slot { A = -hh, B = a, Ang = -C.PI / 2, R = (short)r } }; } }
            for (; c < n; c++) S[c] = new Slot { A = (B.M.Rnd[U.O + c] - .5f) * h, B = (B.M.Rnd[U.O + c] * 7.13f % 1 - .5f) * h, R = 9 }; U.Hw = U.Hd = h + .5f; U.Files = side; U.Ranks = rk; return;
        }
        if (Garr) { var R = B.L.D.Forts[Fort]; U.X = R.X; U.Z = R.Z; U.Dir = 0; for (int i = 0; i < n; i++) { Rooms.Ring(R, i, n, out float x, out float z, out float d); S[i] = new Slot { A = x - U.X, B = z - U.Z, Ang = d }; } U.Hw = (R.X1 - R.X0) / 2; U.Hd = (R.Z1 - R.Z0) / 2; U.Files = n; U.Ranks = 1; return; }
        int F = Math.Clamp(U.Files, Math.Min(n, U.Cls == Cls.Inf ? 4 : 3), n), K2 = (n + F - 1) / F; U.Files = F; U.Ranks = K2; float gap = f == Form.Column ? .55f : 0;
        for (int i = 0; i < n; i++)
        {
            int r = i / F, c = i % F, m = r == K2 - 1 ? n - F * (K2 - 1) : F; float x = ((m < F ? MathF.Floor((c + .5f) * F / m) : c) - (F - 1) / 2f) * sx, z = ((K2 - 1) / 2f - r) * sz - gap * (r / 3 - (K2 - 1) / 3 / 2f) * 2;
            if (f == Form.Skirm) { x += (i * .618034f % 1 - .5f) * 1.5f; z += (i * .754878f % 1 - .5f) * 2.6f; } S[i] = new Slot { A = x, B = z, R = (short)r };
        }
        U.Hw = F * sx / 2; U.Hd = K2 * sz / 2 + gap * (K2 / 3f);
    }

    // 换队形、换正面宽度
    void Reform(Form f, int files = 0)
    {
        if (!Legal(f)) return; bool ch = f != U.Form; if (ch && f == Form.Square) SqT = B.T; U.Form = f; if (ch) { U.Files = files > 0 ? files : DefFiles(f); U.Still = 0; } else if (files > 0) U.Files = files; if (f != Form.Square && U.Cls != Cls.Gen && files > 0) U.Files = Math.Clamp(U.Files, Math.Min(U.N, 3), U.N); Layout(); _asg |= 4 | 1; U.Dis = _dis = MathF.Max(U.Dis, 1.5f);
    }
    // 换正面：新阵位直接落在地上，方框从不自己转。每个人转身走向自己的新位置，远的小跑
    void Face(float d) { U.Dir = _ld = M0.Wrap(d); _asg |= 2 | 4; _tc = 3; U.Still = MathF.Min(U.Still, .2f); U.Dis = _dis = MathF.Max(U.Dis, 1); }
    // 口令从军官身边一伙一伙传开
    void Call()
    {
        float t = B.T; int f = Math.Max(1, U.Files), hs = U.Horse ? 4 : 7; for (int i = 0; i < U.N0; i++) { int m = U.O + i; if (B.M.Alive[m] != 1) continue; int q = F[i].S, g = q % f / hs * 3 + (U.Ranks > 4 ? q / f / 4 : 0); var r = new Rand(B.Seed, B.Tick, U.Id * 1024 + g, Use.Think, 1); F[i].Dl = t + .12f + .75f * r.F() + .5f * B.M.Rnd[m] + (q < SN ? MathF.Min(1.2f, MathF.Abs(S[q].A) * .018f) : 0); }
    }

    // ---- 谁站哪个阵位（并行阶段里做，只碰自己的人）----
    int[] _ia = [], _ib = []; float[] _ka = [], _kb = [], _px = [], _pz = [], _cost = []; int[] _occ = [];
    void Need(int n) { if (_ia.Length >= n) return; _ia = new int[n]; _ib = new int[n]; _ka = new float[n]; _kb = new float[n]; _px = new float[n]; _pz = new float[n]; _cost = new float[n]; _occ = new int[n]; }
    void Assign(bool flow)
    {
        Need(Math.Max(U.N0, SN)); var M = B.M; int n = 0; var (s, c) = MathF.SinCos(U.Dir); for (int i = 0; i < U.N0; i++) { int m = U.O + i; if (M.Alive[m] != 1) continue; float dx = M.X[m] - U.X, dz = M.Z[m] - U.Z; _px[i] = c * dx - s * dz; _pz[i] = s * dx + c * dz; _ia[n++] = i; } n = Math.Min(n, SN); if (n == 0) return;
        if (U.Form is Form.Square or Form.Garrison)
        {
            for (int a = 0; a < n; a++) _ka[a] = MathF.Atan2(_px[_ia[a]], _pz[_ia[a]]); Array.Sort(_ka, _ia, 0, n); for (int a = 0; a < n; a++) { _ib[a] = a; _kb[a] = MathF.Atan2(S[a].A, S[a].B); } Array.Sort(_kb, _ib, 0, n); for (int a = 0; a < n; a++) F[_ia[a]].S = (short)_ib[a];
        }
        else
        {
            // 前头的人站前排，每排里左右次序不变，所以没人横穿全队
            for (int a = 0; a < n; a++) _ka[a] = -_pz[_ia[a]]; Array.Sort(_ka, _ia, 0, n); for (int a = 0; a < n; a++) { _ib[a] = a; _kb[a] = S[a].R * 10000f + S[a].A; } Array.Sort(_kb, _ib, 0, n);
            for (int a = 0; a < n;) { int b = a; short r = S[_ib[a]].R; while (b < n && S[_ib[b]].R == r) b++; for (int k = a; k < b; k++) _ka[k] = _px[_ia[k]]; Array.Sort(_ka, _ia, a, b - a); for (int k = a; k < b; k++) F[_ia[k]].S = (short)_ib[k]; a = b; }
        }
        Tidy(n, flow);
    }
    // 两两比较：换个位置两人都少走路就换。代价取开方，宁可一个人多走几步，也不要整排人一起挪
    void Tidy(int n, bool flow)
    {
        if (n > 260) return; float D(int i, int q) { float x = S[q].A - _px[i], z = S[q].B - _pz[i], d = MathF.Sqrt(x * x + z * z); return flow ? d : MathF.Sqrt(d); }
        for (int a = 0; a < n; a++) _cost[a] = D(_ia[a], F[_ia[a]].S); bool w = true; for (int k = 0; k < 4 && w; k++) { w = false; for (int a = 0; a < n; a++) for (int b = a + 1; b < n; b++) { float o = _cost[a] + _cost[b]; if (o < .9f) continue; int i = _ia[a], j = _ia[b]; float x = D(i, F[j].S); if (x >= o) continue; float y = D(j, F[i].S); if (x + y < o - .02f) { (F[i].S, F[j].S) = (F[j].S, F[i].S); _cost[a] = x; _cost[b] = y; w = true; } } }
    }
    // 有人倒下：身后最近的人上前补，空位一路让到最后一排，其余人不动。前排实在补不上了，两翼的人才往里靠
    void CloseUp()
    {
        if (U.N < 1) return; if (Garr) { if (SN - U.N >= 2) _relay = true; return; } Need(Math.Max(U.N0, SN)); int n = SN; Array.Fill(_occ, -1, 0, n); var M = B.M; for (int i = 0; i < U.N0; i++) if (M.Alive[U.O + i] == 1 && F[i].S < n) _occ[F[i].S] = i;
        float R = U.Cls == Cls.Cav ? 5 : U.Form == Form.Skirm ? 4.2f : 2.3f; R *= R; int h0 = 0, h1 = 0, gone = 0, front = 0, top = 0; for (int q = 0; q < n; q++) top = Math.Max(top, S[q].R); for (int q = 0; q < n; q++) if (S[q].R == 0) front++; for (int r = 0; r <= top; r++) for (int q = 0; q < n; q++) if (S[q].R == r && _occ[q] < 0) _ib[h1++] = q; // 空位按排排好
        for (; h0 < h1 && h0 < 400; h0++)
        {
            int h = _ib[h0]; ref var p = ref S[h]; int b = -1; float bd = R; for (int q = 0; q < n; q++) { if (_occ[q] < 0 || S[q].R <= p.R || S[q].Ang != p.Ang) continue; float x = (S[q].A - p.A) * 1.5f, z = S[q].B - p.B, d = x * x + z * z + (S[q].R - p.R - 1) * .8f; if (d < bd) { bd = d; b = q; } }
            if (b < 0) { if (p.R == 0) gone++; continue; } int i = _occ[b]; F[i].S = (short)h; _occ[h] = i; _occ[b] = -1; if (h1 < _ib.Length) _ib[h1++] = b;
        }
        var f = U.Form; if (f is Form.Line or Form.Skirm) { if (gone >= MathF.Max(2, front * .07f)) _shrink = Math.Max(3, U.Files - (gone >> 1) * 2); } else if (f == Form.Column) { if (U.Speed > .3f && n - U.N > U.Files * 2) _relay = true; } else if (f == Form.Square && U.N < n * .7f) _relay = true;
    }

    // ---- 站定以后：落在水里、墙里、树干上的位置挪到后排空地上 ----
    float _fx = float.NaN, _fz, _fd; int _fs; bool Clean(float x, float z, float r) { if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) > 640 || !B.Nav.Stand(x, z, r)) return false; if (Rooms.YardAt(B.L, x, z, r) >= 0) return false; return !Barred(U.X, U.Z, x, z); }
    void Fit()
    {
        int key = SN * 64 + (int)U.Form + U.Files * 4096; if (_fx == U.X && _fz == U.Z && _fd == U.Dir && _fs == key) return; _fx = U.X; _fz = U.Z; _fd = U.Dir; _fs = key; if (U.Form is Form.Garrison or Form.Square || SN == 0) return; float r = U.Horse ? .8f : .42f; var (s, c) = MathF.SinCos(U.Dir);
        if (Q.Hz(U.X, U.Z) || U.Hw > 14)
        {
            int bad = 0; Need(Math.Max(U.N0, SN)); for (int q = 0; q < SN; q++) { float x = U.X + c * S[q].A + s * S[q].B, z = U.Z - s * S[q].A + c * S[q].B; _occ[q] = Clean(x, z, r) ? 0 : 1; bad += _occ[q]; }
            if (bad > 0 && bad < SN * .97f)
            {
                float sx = U.Form == Form.Skirm ? 2.6f : Sx, sz = U.Form == Form.Skirm ? 4 : Sz, zb = 0; short lim = 0; for (int q = 0; q < SN; q++) { zb = MathF.Min(zb, S[q].B); lim = Math.Max(lim, S[q].R); } int w = (int)MathF.Ceiling(U.Hw / sx), k = 0; Span<float> ax = stackalloc float[Math.Min(512, bad + bad / 3 + 2)], az = stackalloc float[ax.Length];
                for (int e = 0; e < 16 && k < bad * 1.2f && k < ax.Length; e++) for (int q = -w; q <= w && k < ax.Length; q++) { float a = q * sx, b = zb - (e + 1) * sz; if (Clean(U.X + c * a + s * b, U.Z - s * a + c * b, r)) { ax[k] = a; az[k++] = b; } }
                for (int q = 0; q < SN; q++) { if (_occ[q] == 0) continue; int b = -1; float bd = 1e9f; for (int j = 0; j < k; j++) { if (float.IsNaN(ax[j])) continue; float d = M0.Hyp(ax[j] - S[q].A, (az[j] - S[q].B) * .8f); if (d < bd) { bd = d; b = j; } } if (b < 0) { S[q].A *= .2f; S[q].B = S[q].B * .2f - 2; } else { S[q].A = ax[b]; S[q].B = az[b]; ax[b] = float.NaN; } S[q].R = (short)(lim + 1); }
                _asg |= 1; _bent = true;
            }
        }
        if (_gc is 1 or 14 || _wood) { var D = B.L.D; float R = U.Horse ? .75f : .56f; for (int q = 0; q < SN; q++) { float x = U.X + c * S[q].A + s * S[q].B, z = U.Z - s * S[q].A + c * S[q].B, x0 = x, z0 = z; int c0 = LandData.Cell(x, z); if (c0 < 0) continue; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int cc = c0 + j * LandData.NN + i; if (cc < 0 || cc >= D.TrunkHead.Length) continue; for (int k = D.TrunkHead[cc]; k >= 0; k = D.TrunkNext[k]) { if (B.L.Down(k)) continue; float dx = x - D.Trunk[k * 3], dz = z - D.Trunk[k * 3 + 1], e = D.Trunk[k * 3 + 2] + R, d2 = dx * dx + dz * dz; if (d2 < e * e) { float l = MathF.Max(.01f, MathF.Sqrt(d2)); x += dx / l * (e - l); z += dz / l * (e - l); } } } float X = x - x0, Z = z - z0; if (X != 0 || Z != 0) { S[q].A += c * X - s * Z; S[q].B += s * X + c * Z; } } }
    }

    // ---- 过桥、过门、过渡口：先收成窄纵队，过完了再展开 ----
    NavPass _sqz; Form _sqzF; int _sqzN; bool _wood, _bent;
    void Narrow(List<NavWay> P, int i)
    {
        NavPass p = null; if (P != null && i < P.Count) { if (P[i].G != null) p = P[i].G; else if (i + 1 < P.Count && P[i + 1].G != null && P[i + 1].End == 1 && M0.Hyp(P[i].X - U.X, P[i].Z - U.Z) < 25) p = P[i + 1].G; }
        if (p != null && _sqz == null && M0.Hyp(p.X - U.X, p.Z - U.Z) < p.L + 34 + U.Hd && U.Cls != Cls.Gen && !Garr && U.Engaged <= 0) { int F = Math.Max(3, p.Files(Sx)); if (U.Hw * 2 > MathF.Min(p.Gap, p.W) - .5f) { if (!_thin) { _sqzF = U.Form; _sqzN = U.Files; } _sqz = p; U.Form = Form.Column; U.Files = U.Cls == Cls.Inf ? Math.Min(F, DefFiles(Form.Column)) : Math.Min(F, Math.Max(3, _sqzN)); U.Still = 0; Layout(); _asg |= 5; } }
        if (_sqz != null && p != _sqz)
        {
            var z = _sqz; float s = MathF.Abs(z.Along(U.X, U.Z)); if (p == null && (s > z.L + U.Hd + 3 || P == null && (U.Still > 3 || U.Engaged > 0) && s > z.L - 3)) { _sqz = null; if (_thin) { U.Files = Math.Min(_thinN, DefFiles(Form.Column)); Layout(); _asg |= 5; return; } U.Form = _sqzF is Form.Square or Form.Garrison ? Form.Line : _sqzF; U.Files = Math.Min(_sqzN, Math.Max(3, U.N)); Layout(); _asg |= 5; U.Dis = _dis = MathF.Max(U.Dis, 1); } else if (p != null) _sqz = p; // 一座桥接着一道门：不用展开
        }
    }

    // 村子里、林间路上，横队两边都是墙：行军的时候先收成纵队，走到宽处再展开。眼前有敌人就不收
    bool _thin; int _thinN;
    void Thin(bool march, float foe)
    {
        if (!_thin && (!march || U.Form != Form.Line || U.Cls == Cls.Gen || _sqz != null || foe < 130 || B.Tick % 10 != U.Id % 10)) return; if (_thin && _sqz != null) return; float full = _thin ? _sqzN * Sx : U.Hw * 2, w = 99; bool open = !march || foe < 110 || U.Engaged > 0;
        if (!open) { if (B.Tick % 10 != U.Id % 10) return; for (int i = _thin ? -2 : 1; i <= 4; i++) { At(i >= 0, MathF.Abs(i) * 9, out float x, out float z); w = MathF.Min(w, B.Nav.Width(Cl, x, z)); } open = _thin && w > MathF.Min(40, full * .8f); if (!_thin && w > full * .55f) return; }
        if (_thin) { if (!open) return; _thin = false; U.Form = _sqzF is Form.Square or Form.Garrison ? Form.Line : _sqzF; U.Files = Math.Min(_sqzN, Math.Max(3, U.N)); }
        else { _thin = true; _sqzF = U.Form; _sqzN = U.Files; U.Form = Form.Column; U.Files = _thinN = Math.Clamp((int)(w * .8f / Sx), 4, DefFiles(Form.Column)); }
        U.Still = 0; Layout(); _asg |= 5; U.Dis = _dis = MathF.Max(U.Dis, 1);
    }

    // ---- 脚下是什么：正面五处取样 ----
    static readonly float[] TvF = [1, .74f, .9f, .5f, 0, .5f, 1.06f, 1, 0, .5f, .66f, 1, .8f, .68f, .95f, .3f], TvS = [1, .92f, 1, .55f, 0, .6f, 1.06f, 1, 0, .7f, .85f, 1, .85f, .75f, 1, .4f], TvH = [1, .5f, .84f, .55f, 0, .34f, 1.05f, 1, 0, .45f, .42f, 1, .65f, .5f, .8f, .15f];
    float[] Tv => U.Horse ? TvH : U.Form == Form.Skirm ? TvS : TvF; static readonly float[] Five = [-.85f, -.42f, 0, .42f, .85f];
    void Ground()
    {
        var L = B.L; var tv = Tv; var (s, c) = MathF.SinCos(U.Dir); float h = U.Form == Form.Column || U.Cls == Cls.Gen ? MathF.Min(U.Hw, 5) : U.Hw, a = 0; int m0 = L.At(U.X, U.Z); Span<int> n = stackalloc int[16]; n.Clear(); foreach (float q in Five) { int g = L.At(U.X + c * h * q, U.Z - s * h * q); if (g is 4 or 8) g = m0; n[g]++; a += 1 / MathF.Max(.1f, tv[g]); } // 两翼悬在河面上：人其实都在桥上走
        _gv = 5 / a; int b = 0; for (int i = 1; i < 16; i++) if (n[i] > n[b]) b = i; _gc = n[1] >= 3 ? 1 : b; _g0 = m0; _wood = n[1] > 0 || n[14] > 0;
    }
}
