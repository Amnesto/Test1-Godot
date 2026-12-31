using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 甲板上挤的时候找路：直着、横着那几条走法都不通，就把甲板铺成 1.5 米的格子，从这架飞机往外漫，漫得到的地方就去得了。
// 这么走的时候机身方向不变，是地勤推着、小车拖着一段一段挪，不是自己滑。只有甲板上谁先动的那一步（串行）用得着，几个缓冲区共用。
public sealed partial class SeaSky
{
    const float PushG = 1.5f; byte[] _fg = []; int[] _fq = [], _fp = []; int _fw, _fh, _fWho, _fFrom; long _fAt = -1; float _fDir, _fx, _fz;

    // 开战前按最大的那条甲板把格子备好
    void PushStart() { int most = 0; foreach (int i in _decks) { var k = _dk[i]; if (k.D == null) continue; float a = 0; for (float z = k.Z0; z <= k.Z1; z += 4) a = MathF.Max(a, MathF.Max(k.D.Left(z), k.D.Right(z))); k.Wide = a; most = Math.Max(most, ((int)(2 * a / PushG) + 2) * ((int)((k.Z1 - k.Z0) / PushG) + 2)); } _fg = new byte[most]; _fq = new int[most]; _fp = new int[most]; }
    void Bar(float dir, float hl, float hw, float ox, float oz, float od, float ol, float ow)
    {
        float r = hl + hw + ol + ow; int x0 = Math.Max(0, (int)((ox - r - _fx) / PushG)), x1 = Math.Min(_fw - 1, (int)((ox + r - _fx) / PushG) + 1), z0 = Math.Max(0, (int)((oz - r - _fz) / PushG)), z1 = Math.Min(_fh - 1, (int)((oz + r - _fz) / PushG) + 1); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (_fg[z * _fw + x] == 0 && Box(_fx + x * PushG, _fz + z * PushG, dir, hl, hw, ox, oz, od, ol, ow)) _fg[z * _fw + x] = 1;
    }
    // 漫一遍：0 没到 1 去不了 2..5 从哪边来的 6 起点
    void Flood(SkyDeck k, ref Craft c, float dir)
    {
        if (_fWho == c.Id && _fAt == B.Tick && _fDir == dir) return; _fWho = c.Id; _fAt = B.Tick; _fDir = dir; _fx = -k.Wide; _fz = k.Z0; _fw = (int)(2 * k.Wide / PushG) + 1; _fh = (int)((k.Z1 - k.Z0) / PushG) + 1; ref var g = ref _pf[c.Def]; float hl = g.Len * .5f, hw = g.Fold * .5f;
        for (int z = 0; z < _fh; z++) { float pz = _fz + z * PushG, l = k.D.Left(pz) - 1.6f, r = -k.D.Right(pz) + 1.6f; bool end = pz < k.Z0 + 1 || pz > k.Z1 - 1; for (int x = 0; x < _fw; x++) { float px = _fx + x * PushG; _fg[z * _fw + x] = (byte)(end || px > l || px < r ? 1 : 0); } }
        for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (!o.Dead && o.Id != c.Id) Bar(dir, hl + .3f, hw + .3f, o.DeckP.X, o.DeckP.Z, o.DeckDir, _pf[o.Def].Len * .5f, HalfOf(o)); }
        foreach (ref readonly var b in k.D.Blocks.AsSpan()) Bar(dir, hl + .3f, hw + .3f, (b.X0 + b.X1) * .5f, (b.Z0 + b.Z1) * .5f, 0, (b.Z1 - b.Z0) * .5f, (b.X1 - b.X0) * .5f); for (int i = 0; i < k.L.Length; i++) if ((k.L[i].Y >= .05f || k.L[i].St != 0) && k.L[i].Who != c.Id) { ref readonly var q = ref k.D.Lifts[i]; Bar(dir, hl, 2.6f, q.X, q.Z, 0, q.HalfZ, q.HalfX); }
        _fFrom = Near(c.DeckP.X, c.DeckP.Z, 0); if (_fFrom < 0) return; int a = 0, n = 0; _fq[n++] = _fFrom; _fg[_fFrom] = 6; while (a < n)
        {
            int p = _fq[a++], x = p % _fw; if (x > 0 && _fg[p - 1] == 0) { _fg[p - 1] = 2; _fq[n++] = p - 1; } if (x < _fw - 1 && _fg[p + 1] == 0) { _fg[p + 1] = 3; _fq[n++] = p + 1; } if (p >= _fw && _fg[p - _fw] == 0) { _fg[p - _fw] = 4; _fq[n++] = p - _fw; } if (p + _fw < _fw * _fh && _fg[p + _fw] == 0) { _fg[p + _fw] = 5; _fq[n++] = p + _fw; }
        }
    }
    // 离这儿最近的一格：min 0 找空着的，2 找漫到了的
    int Near(float x, float z, int min) { int cx = (int)MathF.Round((x - _fx) / PushG), cz = (int)MathF.Round((z - _fz) / PushG), best = -1; float bd = 6.5f; for (int j = Math.Max(0, cz - 2); j <= Math.Min(_fh - 1, cz + 2); j++) for (int i = Math.Max(0, cx - 2); i <= Math.Min(_fw - 1, cx + 2); i++) { int v = _fg[j * _fw + i]; if (min == 0 ? v != 0 : v < min) continue; float dx = _fx + i * PushG - x, dz = _fz + j * PushG - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = j * _fw + i; } } return best; }
    // 两格之间拉一条直线，中间有没有去不了的
    bool Straight(int a, int b) { float ax = a % _fw, az = a / _fw, dx = b % _fw - ax, dz = b / _fw - az; int m = (int)(MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) * 2) + 1; for (int i = 1; i < m; i++) { int x = (int)MathF.Round(ax + dx * i / m), z = (int)MathF.Round(az + dz * i / m); if (_fg[z * _fw + x] == 1) return false; } return true; }
    // 推到 (x1,z1,d1)：机身朝 dir 不变，头尾两处原地转
    bool Push(SkyDeck k, ref Craft c, float x1, float z1, float d1, float dir)
    {
        Flood(k, ref c, dir); if (_fFrom < 0) return false; int to = Near(x1, z1, 2); if (to < 0) return false; ref var g = ref _pf[c.Def]; float hl = g.Len * .5f, hw = g.Fold * .5f; int m = 0; for (int p = to; p != _fFrom && m < _fp.Length; p += _fg[p] switch { 2 => 1, 3 => -1, 4 => _fw, _ => -_fw }) _fp[m++] = p; if (m == _fp.Length) return false;
        int n = 0; float x = c.DeckP.X, z = c.DeckP.Z, d = c.DeckDir; bool hot = false; if (!Turn1(k, c.Id, x, z, ref d, dir, hl, hw, ref n)) return false;
        int at = _fFrom, j = m - 1; while (true)
        {
            float tx, tz; if (j < 0) { tx = x1; tz = z1; } else { int q = 0; while (q < j && !Straight(at, _fp[q])) q++; at = _fp[q]; j = q - 1; tx = _fx + at % _fw * PushG; tz = _fz + at / _fw * PushG; if (q == 0) { tx = x1; tz = z1; j = -1; } }
            float ex = tx - x, ez = tz - z, l = MathF.Sqrt(ex * ex + ez * ez); int s = Math.Max(1, (int)MathF.Ceiling(l / 1.5f)); /* 斜着走会切到别人的角，一步里头再查两回 */ for (int i = 0; i < s; i++) { if (n >= k.Px.Length - 14) return false; for (int u = 0; u < 3; u++) { x += ex / s / 3; z += ez / s / 3; if (!FreeAt(k, c.Id, x, z, d, hl, hw, .15f)) return false; } hot |= OnStrip(k, x, z, Across(k, d, hl, hw)); k.Px[n] = x; k.Pz[n] = z; k.Pd[n++] = d; } if (j < 0) break;
        }
        if (!Turn1(k, c.Id, x, z, ref d, d1, hl, hw, ref n)) return false; k.MovN = n; k.MovS = 0; k.Hot = hot || OnStrip(k, c.DeckP.X, c.DeckP.Z, Across(k, c.DeckDir, hl, hw)); return true;
    }
    bool Turn1(SkyDeck k, int id, float x, float z, ref float d, float to, float hl, float hw, ref int n) { while (MathF.Abs(M0.Wrap(to - d)) > .01f) { if (n >= k.Px.Length) return false; d = M0.Wrap(d + Cl(M0.Wrap(to - d), -.3f, .3f)); if (!FreeAt(k, id, x, z, d, hl, hw, .1f)) return false; k.Px[n] = x; k.Pz[n] = z; k.Pd[n++] = d; } return true; }
}
