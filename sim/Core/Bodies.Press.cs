using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Threading.Tasks;

namespace Era.Sim;

// 身体之间的碰撞。每刻走位以后做一次：
//  1 每人本来想去的地方，先扣掉弹坑里走得慢、马不肯往枪尖上冲、躲闪大家伙  2 大象、战车、车辆、停在地上的飞机、炮先互相让开
//  3 按 1.6 米的格子排好序，找出每人身边的人  4 迭代 4 次，每次只读上一次的位置（双缓冲），所以和线程多少、先后顺序无关
//  5 挤出房屋、树干、石头、水、院墙，屋里的人关在自己那间  6 串行结算撞倒、踩踏，车辆压坏东西
// 人是圆（半径 .265），马是胶囊（半长 .80，半径 .40），别的是长方形。敌人之间是硬的，自己人之间是软的
public sealed partial class Bodies
{
    const float CELL = 1.6f, RF = .265f, RH = .40f, HH = .80f; const int HB = (1 << 15) + 1280, NB = 20, CH = 384, ITER = 4;
    const MethodImplOptions FAST = MethodImplOptions.AggressiveOptimization;               // 一上来就编译成最快的：否则开场二十来秒跑的是带统计的慢代码，每刻多花半毫秒到一毫秒
    public float[] Sup;                                                                   // 身后顶着几排人（0..6）：决定撞不撞得倒
    float[] _dep, _dp1, _v0,                                                              // _dep 身后一共几排（0..16），上一刻的；_dp1 这一刻新数的：决定推不推得动
         _act, _ext, _okX, _okZ; int[] _okV; readonly List<Action<int>> _pass = [];
    // 按格子排好序的副本，下标 0.._n
    int _n; int[] _id, _tk, _ti; readonly int[] _bk = new int[HB + 1], _bc = new int[HB]; float[] _x, _z, _nx, _nz, _x0, _z0, _px, _pz, _s, _c, _h, _r, _m, _v; byte[] _tm, _fl; short[] _un, _in; int[] _nb; byte[] _nc;
    int[] _imp; float[] _impV;                                                             // 按人号：这一刻被谁撞得最重（−1 没有；人号，或者 −2−大家伙号），多快
    byte[] _uTeam = [], _uForm = []; const byte F_HORSE = 1, F_DOWN = 2, F_FORMED = 4, F_STILL = 8, F_BIG = 16;

    partial void Init()
    {
        int n = B.M.N; Sup = new float[n]; _dep = new float[n]; _dp1 = new float[n]; _v0 = new float[n]; _act = new float[n]; Array.Fill(_act, 99); _ext = new float[n]; _okX = new float[n]; _okZ = new float[n]; _okV = new int[n]; Array.Fill(_okV, -1); _id = new int[n]; _tk = new int[n]; _ti = new int[n]; _x = new float[n]; _z = new float[n]; _nx = new float[n]; _nz = new float[n]; _x0 = new float[n]; _z0 = new float[n]; _px = new float[n]; _pz = new float[n]; _s = new float[n]; _c = new float[n]; _h = new float[n]; _r = new float[n]; _m = new float[n]; _v = new float[n]; _tm = new byte[n]; _fl = new byte[n]; _un = new short[n]; _in = new short[n]; _nb = new int[n * NB]; _nc = new byte[n]; _imp = new int[n]; _impV = new float[n];
        InitHit(); InitWorld(); _pass.Add(Want); _pass.Add(Load); _pass.Add(Find); _pass.Add(Solve);
    }
    void Go(int pass, int count) { int k = (count + CH - 1) / CH; var f = _pass[pass]; if (B.Serial || k < 3) for (int i = 0; i < k; i++) f(i); else Parallel.For(0, k, f); }

    partial void StepX()
    {
        var M = B.M; int U = B.Units.Count; if (_uTeam.Length < U) { _uTeam = new byte[U]; _uForm = new byte[U]; } for (int i = 0; i < U; i++) { var u = B.Units[i]; _uTeam[i] = (byte)B.Fac[u.Fac].Team; _uForm[i] = (byte)(u.State == UState.Ok && u.Dis < 1.8f && u.Form is Form.Line or Form.Column or Form.Square && u.Cls == Cls.Inf ? 1 : 0); }
        Shy(); Go(0, M.N); Bigs(); Sort(); Go(1, _n); Go(2, _n); for (int k = 0; k < ITER; k++) { _iter = k; Go(3, _n); (_x, _nx) = (_nx, _x); (_z, _nz) = (_nz, _z); }
        (_dep, _dp1) = (_dp1, _dep); Strike(); Crush();
    }
    int _iter;

    // ---- 1 想去哪儿 ----
    [MethodImpl(FAST)] void Want(int ch)
    {
        var M = B.M; var L = B.L; float t = B.T; int e = Math.Min(M.N, (ch + 1) * CH); for (int i = ch * CH; i < e; i++)
        {
            _imp[i] = -1; _dp1[i] = Sup[i] = 0; if (!M.Here(i)) continue; if (!float.IsFinite(M.X[i] + M.Z[i] + M.V[i] + M.Dir[i])) Mend(i); if (M.Mnt[i] is Mount.Horse or Mount.Chariot or Mount.Elephant) Rein(i, t); if (M.In[i] >= 0) continue;
            float dx = M.X[i] - M.Px[i], dz = M.Z[i] - M.Pz[i]; if (t < _dgT[i] && M.Mnt[i] == Mount.Foot && M.Stun[i] <= t) { dx = dx * .3f + _dgX[i] * 2.6f * C.DT; dz = dz * .3f + _dgZ[i] * 2.6f * C.DT; M.X[i] = M.Px[i] + dx; M.Z[i] = M.Pz[i] + dz; } // 往旁边闪：2.6 米/秒
            if (dx == 0 && dz == 0) continue; float k = L.Going(M.Px[i], M.Pz[i], M.X[i], M.Z[i]); if (_act[i] < 90) { var (s, c) = MathF.SinCos(M.Dir[i]); float f = dx * s + dz * c, cap = (_act[i] + .35f * _ext[i]) * C.DT; if (f > cap) k = MathF.Min(k, cap / f); } // 上一刻往前走被挡住的人，这一刻最多比实际走出去的快 .35 米/秒，前头的自己人已经贴得很紧就一点也不加：后排不会硬往前排身子里走。往旁边、往后退不受限
            if (k < 1) { M.X[i] = M.Px[i] + dx * k; M.Z[i] = M.Pz[i] + dz * k; }
        }
    }

    // 坐标坏了（NaN）：放回上一刻的地方，不然整仗都会崩。Bad 不是 0 就说明走位那边有错，要去查
    public int Bad; void Mend(int i) { var M = B.M; if (!float.IsFinite(M.Px[i] + M.Pz[i])) { bool k = _okV[i] >= 0; M.Px[i] = k ? _okX[i] : 0; M.Pz[i] = k ? _okZ[i] : 0; } M.X[i] = M.Px[i]; M.Z[i] = M.Pz[i]; M.V[i] = 0; if (!float.IsFinite(M.Dir[i])) M.Dir[i] = float.IsFinite(M.Pdir[i]) ? M.Pdir[i] : 0; System.Threading.Interlocked.Increment(ref Bad); }

    // ---- 3 排序：一行格子（东西向）在桶里是连着的，各行错开散列；撞在一起的远处的人靠距离剔掉 ----
    // 大地图边长 1920 米，溃兵还要走出界 40 米。散列后横向留足 1280 格和相邻格的余量。
    float _bias;
    static int Row(int cz) => cz * 977 & 32767; int Cx(float v) => (int)((v + _bias) / CELL);
    void Sort()
    {
        _bias = MathF.Max(800, B.Half + 64); float span = MathF.Max(780, B.Half + 48);
        var M = B.M; Array.Clear(_bc); int n = 0; for (int i = 0; i < M.N; i++) { if (!M.Here(i) || M.Mnt[i] is Mount.Elephant or Mount.Chariot) continue; M.X[i] = Math.Clamp(M.X[i], -span, span); M.Z[i] = Math.Clamp(M.Z[i], -span, span); int h = Row(Cx(M.Z[i])) + Cx(M.X[i]); _tk[n] = h; _ti[n++] = i; _bc[h]++; }
        _n = n; int s = 0; for (int i = 0; i < HB; i++) { _bk[i] = s; s += _bc[i]; _bc[i] = _bk[i]; } _bk[HB] = s; for (int i = 0; i < n; i++) _id[_bc[_tk[i]]++] = _ti[i];
    }
    // 在哪一层：地面 0，城头、台子上 1，屋里每层各算各的。不同层的人碰不着
    int Level(int i) { int h = B.M.In[i]; float f = B.M.Fl[i]; if (B.L.Top(h)) return B.M.Rm[i] < 0 || B.M.V[i] > .6f ? 1 << 30 | i : 8 + B.L.Key(h) * 8; /* 墙顶窄，走动的人侧身就过去了；台阶、梯子上不挤 */ return h < 0 ? f > .8f ? 1 : 0 : 8 + h * 8 + Math.Clamp((int)(f / 1.6f + .1f), 0, 7); }
    [MethodImpl(FAST)] void Load(int ch)
    {
        var M = B.M; var P = B.Ph.Bodies; float t = B.T; int e = Math.Min(_n, (ch + 1) * CH); for (int p = ch * CH; p < e; p++)
        {
            int i = _id[p]; _x[p] = _x0[p] = M.X[i]; _z[p] = _z0[p] = M.Z[i]; _px[p] = M.Px[i]; _pz[p] = M.Pz[i]; var (s, c) = MathF.SinCos(M.Dir[i]); _s[p] = s; _c[p] = c; bool horse = M.Mnt[i] == Mount.Horse; int u = M.Un[i]; var b = P[M.Body[i] < P.Length ? M.Body[i] : 0]; _h[p] = horse ? HH : 0; _r[p] = horse ? RH : RF; float v = M.V[i]; _v[p] = v;
            float mass = horse ? MathF.Max(450, b.Mount == Mount.Horse ? b.Mass : 550) : Math.Clamp(b.Mount == Mount.Foot ? b.Mass : 80, 60, 140); if (!horse) { float q = _dep[i]; mass *= 1 + (.8f * MathF.Min(6, q) + .25f * MathF.Max(0, q - 6)) * (M.ShAt[i] == ShieldAt.Locked ? 1.25f : 1); } _m[p] = mass; _tm[p] = _uTeam[u]; _un[p] = (short)u; _in[p] = (short)Level(i); // 第七排往后还使得上劲，只是一排不如一排
            _fl[p] = (byte)((horse ? F_HORSE : 0) | (M.Stun[i] > t ? F_DOWN : 0) | (_uForm[u] != 0 && !horse ? F_FORMED : 0) | (v < .12f && MathF.Abs(M.X[i] - M.Px[i]) + MathF.Abs(M.Z[i] - M.Pz[i]) < .004f ? F_STILL : 0));
        }
    }

    // ---- 找身边的人，顺便数身后顶着几排 ----
    const float NEAR = .80f;                                                              // 步兵和步兵隔多远以内记下来：碰得着的距离加上一刻里能动的余地
    [MethodImpl(FAST)] void Find(int ch)
    {
        Span<int> w = stackalloc int[192]; int e = Math.Min(_n, (ch + 1) * CH); var X = _x; var Z = _z; var H = _h; var cn = Vector256.Create(NEAR * NEAR); var cb = Vector256.Create(-1.45f); var cf = Vector256.Create(-.3f); var cl = Vector256.Create(.5f); for (int p = ch * CH; p < e; p++)
        {
            byte f = _fl[p]; int cnt = 0, m = 0; float x = X[p], z = Z[p], s = _s[p], c = _c[p], best = 0, h0 = H[p], rb = _r[p] + .22f; bool horse = h0 > 0, down = (f & F_DOWN) != 0; int un = _un[p], tm = _tm[p], inn = _in[p], o = p * NB;
            float far = (horse ? rb + RH + 2 * HH : rb + RH + HH) + .01f, f2 = far * far; int cw = (int)(far / CELL) + 1, cx = Cx(x), cz = Cx(z); var vx = Vector256.Create(x); var vz = Vector256.Create(z); var v2 = Vector256.Create(f2); var vs = Vector256.Create(s); var vc = Vector256.Create(c); var hm = horse ? Vector256<float>.AllBitsSet : default;
            for (int a = -cw; a <= cw; a++) // 一次八个粗筛：挨着的人、近处的马、紧跟在身后的人
            {
                int h = Row(cz + a) + cx, j = _bk[h - cw], je = _bk[h + cw + 1]; for (; j + 8 <= je && m <= 184; j += 8)
                {
                    var dx = Vector256.LoadUnsafe(ref X[j]) - vx; var dz = Vector256.LoadUnsafe(ref Z[j]) - vz; var d = dx * dx + dz * dz; var fw = dx * vs + dz * vc; var k = Vector256.LessThanOrEqual(d, cn) | Vector256.LessThanOrEqual(d, v2) & (hm | Vector256.GreaterThan(Vector256.LoadUnsafe(ref H[j]), Vector256<float>.Zero)) | Vector256.GreaterThan(fw, cb) & Vector256.LessThan(fw, cf) & Vector256.LessThan(Vector256.Abs(dx * vc - dz * vs), cl);
                    uint q = k.ExtractMostSignificantBits(); while (q != 0) { w[m++] = j + BitOperations.TrailingZeroCount(q); q &= q - 1; }
                }
                for (; j < je && m < 192; j++) { float dx = X[j] - x, dz = Z[j] - z; if (dx * dx + dz * dz <= f2) w[m++] = j; }
            }
            for (int q = 0; q < m; q++)
            {
                int j = w[q]; if (j == p || _in[j] != inn) continue; float dx = X[j] - x, dz = Z[j] - z, d2 = dx * dx + dz * dz, R; byte g = _fl[j]; bool jh = (g & F_HORSE) != 0, same = un == _un[j];
                if (!horse && same && (g & (F_DOWN | F_HORSE)) == 0) { float fw = dx * s + dz * c; if (fw < -.3f && fw > -1.45f && MathF.Abs(dx * c - dz * s) < .5f && _s[j] * s + _c[j] * c > .7f) best = MathF.Max(best, 1 + _dep[_id[j]]); }
                if (horse) { float a1 = Math.Clamp(dx * s + dz * c, -h0, h0), ex = dx - a1 * s, ez = dz - a1 * c; d2 = ex * ex + ez * ez; } R = horse || jh ? rb + _r[j] + H[j] : same ? NEAR - .18f : tm == _tm[j] ? NEAR - .10f : NEAR; if (d2 > R * R || cnt == NB || down != ((g & F_DOWN) != 0) && !horse && !jh) continue; _nb[o + cnt++] = j; // 倒在地上的人，步兵跨过去，马会踩到
            }
            _nc[p] = (byte)cnt; _dp1[_id[p]] = MathF.Min(16, best); Sup[_id[p]] = MathF.Min(6, best); if (_bigN > 0 && inn == 0 && _bigHead[B.Grid.Cell(x, z)] >= 0) _fl[p] |= F_BIG;
        }
    }
    // ---- 4 一次迭代：读 _x _z，写 _nx _nz ----
    [MethodImpl(FAST)] void Solve(int ch)
    {
        int e = Math.Min(_n, (ch + 1) * CH); var X = _x; var Z = _z; bool first = _iter == 0, last = _iter == ITER - 1; for (int p = ch * CH; p < e; p++)
        {
            byte f = _fl[p]; bool big = (f & F_BIG) != 0; if (_nc[p] == 0 && !big) { _nx[p] = X[p]; _nz[p] = Z[p]; _ext[_id[p]] = 1; continue; } float x = X[p], z = Z[p], hx = 0, hz = 0, sx = 0, sz = 0, wh = 0, ws = 0; bool horse = (f & F_HORSE) != 0, down = (f & F_DOWN) != 0; int i = _id[p], o = p * NB, tm = _tm[p], un = _un[p]; float s = _s[p], c = _c[p], h = _h[p], r = _r[p], m = _m[p], bv = 0, ext = 1; int bs = -1; bool tight = false, any = false;
            for (int q = 0; q < _nc[p]; q++)
            {
                int j = _nb[o + q]; byte g = _fl[j]; bool jh = (g & F_HORSE) != 0, foe = tm != _tm[j], jd = (g & F_DOWN) != 0; float dx = x - X[j], dz = z - Z[j];
                if (horse || jh) // 两条线段最近的两点
                {
                    float hj = _h[j], sj = _s[j], cj = _c[j], a = 0, b = Math.Clamp(dx * sj + dz * cj, -hj, hj); if (h > 0) { a = Math.Clamp(-(dx - b * sj) * s - (dz - b * cj) * c, -h, h); if (hj > 0) { b = Math.Clamp((dx + a * s) * sj + (dz + a * c) * cj, -hj, hj); a = Math.Clamp(-(dx - b * sj) * s - (dz - b * cj) * c, -h, h); } } dx += a * s - b * sj; dz += a * c - b * cj;
                }
                float d2 = dx * dx + dz * dz, R = r + _r[j], R0 = R; bool hard = foe; if (foe) R += .12f; else if (un == _un[j] && !horse) R *= .80f; else if (horse == jh) R *= .92f;   // 自己人挤紧些没关系：密集队形间距不到半米；可是再紧也得有三十来厘米（.62），那是胸背的厚度
                bool swap = false; float ox = 0, oz = 0; if (foe && !horse && !jh) { ox = _px[p] - _px[j]; oz = _pz[p] - _pz[j]; swap = dx * ox + dz * oz < 0 && ox * ox + oz * oz is < 9 and > .01f; } // 已经穿到对面去了：按上一刻的左右算
                if (down) R = .42f; if (d2 >= R * R && !swap) continue; float d = MathF.Sqrt(d2), nx, nz, ov; if (swap) { float l = MathF.Sqrt(ox * ox + oz * oz); nx = ox / l; nz = oz / l; ov = R - (dx * nx + dz * nz); } else if (d > 1e-3f) { nx = dx / d; nz = dz / d; ov = R - d; } else { float a = (i < _id[j] ? 0 : C.PI) + (i + _id[j]) % 7; nx = MathF.Sin(a); nz = MathF.Cos(a); ov = R; }
                if (first && down) { if (jh && foe && Over(j, _px[p], _pz[p], .62f, out float jv)) { if (jv * 550 > bv) { bv = jv * 550; bs = _id[j]; _impV[i] = jv; } } }
                else if (first) { float vx = (_x0[j] - _px[j] - _x0[p] + _px[p]) / C.DT, vz = (_z0[j] - _pz[j] - _z0[p] + _pz[p]) / C.DT, vn = vx * nx + vz * nz; float need = horse || jh ? 2.6f : 5f; if (vn > need && (foe || (jh && !horse && vn > 4)) && !jd && vn * _m[j] > bv && Fresh(i, _id[j])) { bv = vn * _m[j]; bs = _id[j]; _impV[i] = vn; } }
                if (down || jd) continue;
                if (foe)
                {
                    // 排好的队伍正面像一堵墙：推力顺着正面的方向，不让人从两个人中间斜着挤过去
                    if ((g & F_FORMED) != 0 && nx * _s[j] + nz * _c[j] > -.45f) { nx += 1.5f * _s[j]; nz += 1.5f * _c[j]; } if ((f & F_FORMED) != 0 && -nx * s - nz * c > -.45f) { nx -= 1.5f * s; nz -= 1.5f * c; } float l = MathF.Sqrt(nx * nx + nz * nz); if (l < .2f) { l = 1; } nx /= l; nz /= l;
                }
                float mj = _m[j], w = mj / (m + mj); if (!foe) { if (last && dx * s + dz * c < -.7f * d) ext = MathF.Min(ext, M0.Clamp01((d / R0 - .68f) / .17f)); if (d < .62f * R0) { float hd = .62f * R0 - d; hx += nx * hd * w; hz += nz * hd * w; wh += 1; tight = true; } bool si = (f & F_STILL) != 0, sj = (g & F_STILL) != 0; if (si && sj) { if (ov < .07f) continue; } else if (si) w *= .5f; else if (sj) w = MathF.Min(1, w * 1.5f); if (ov < .03f) continue; ov -= .02f; }
                if (hard) { hx += nx * ov * w; hz += nz * ov * w; wh += 1; any = true; } else { sx += nx * ov * w; sz += nz * ov * w; ws += 1; }
            }
            if (bs >= 0) _imp[i] = bs; if (wh > 0) { float k = 1 / (1 + .3f * (wh - 1)); x += hx * k; z += hz * k; } if (ws > 0) { float k = .55f / (1 + .3f * (ws - 1)); x += sx * k; z += sz * k; }
            if (big) Under(p, i, ref x, ref z, first, down);
            // 一刻最多被推多远：自己人之间轻轻让，敌人和大家伙硬挤
            float lx = x - _x0[p], lz = z - _z0[p], ll = lx * lx + lz * lz, lim = any || big && _bigHit[i] ? horse ? .40f : .36f : tight ? .12f : _v[p] * C.DT * .7f + (horse ? .05f : .04f); if (ll > lim * lim) { float k = lim / MathF.Sqrt(ll); x = _x0[p] + lx * k; z = _z0[p] + lz * k; }
            _nx[p] = x; _nz[p] = z; if (last) _ext[i] = ext;
        }
        if (_iter == ITER - 1) Put(ch * CH, e);
    }

    // 马 j 这一刻身子中间正好从 (x,z) 躺着的人上头过去：每过一匹只算一次
    bool Over(int j, float x, float z, float half, out float v) { float ax = x - _px[j], az = z - _pz[j], mx = _x0[j] - _px[j], mz = _z0[j] - _pz[j]; v = MathF.Sqrt(mx * mx + mz * mz) / C.DT; if (v < 1.2f) return false; float w0 = ax * _s[j] + az * _c[j], w1 = w0 - mx * _s[j] - mz * _c[j]; return w0 > 0 && w1 <= 0 && MathF.Abs(ax * _c[j] - az * _s[j]) < half; }

    // ---- 5 写回去，再挤出不能站的地方（接在最后一次迭代后面做，只写自己） ----
    [MethodImpl(FAST)] void Put(int from, int e)
    {
        var M = B.M; for (int p = from; p < e; p++)
        {
            int i = _id[p]; float x = _nx[p], z = _nz[p], bx = x - _x0[p], bz = z - _z0[p]; bool held = bx * _s[p] + bz * _c[p] < -.004f, tight = _ext[i] < 1; if (held) M.V[i] *= .894f;                                                     // 被顶回来，步子慢下来（网页版每 .1 秒 ×.8）
            if (M.In[i] >= 0) Indoors(i, M.Px[i], M.Pz[i], ref x, ref z); else if (_in[p] != 0) { if (B.L.Wet(x, z)) { x = M.Px[i]; z = M.Pz[i]; } } else if (!(x == _okX[i] && z == _okZ[i] && _okV[i] == B.L.Version)) { Keep(i, M.Px[i], M.Pz[i], ref x, ref z, (_fl[p] & F_HORSE) != 0 ? .75f : .36f); _okX[i] = x; _okZ[i] = z; _okV[i] = B.L.Version; }
            M.X[i] = x; M.Z[i] = z; _v0[i] = M.V[i]; _act[i] = (held || tight) && !((_fl[p] & F_BIG) != 0 && _bigHit[i]) && ((_fl[p] & F_HORSE) == 0 || M.V[i] < 3) ? MathF.Max(0, (x - _px[p]) * _s[p] + (z - _pz[p]) * _c[p]) / C.DT : 99;
        }
    }
}
