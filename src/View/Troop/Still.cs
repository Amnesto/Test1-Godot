using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 倒下以后不再动的人：按兵种和 40 米的地块归成堆，实例数据只在添人、地面变了的时候传一次，平时每帧不花力气。
// 跟前的堆拆开来，像活人一样一个个挑网格档
public sealed partial class TroopPart
{
    sealed class Pile { public Uv U; public KindView V; public Batch B, S, W; public readonly List<int> Men = []; public Vector3 C; public float R; public int Tier = -1; public bool Dirty, Near; } // B 看得见的，S 只投影子的（最粗那档），W 掉在地上的枪
    const float Cell = 40; readonly Dictionary<(KindView, int, int), Pile> _pile = []; readonly List<Pile> _piles = [], _close = []; readonly List<int> _settle = []; readonly Queue<int> _order = new(); int _stillN; long _pileTris; Action<int, int> _doPile;

    void StillInit() { _stillN = 0; _doPile = (a, b) => { for (int j = a; j < b; j++) { var p = _close[j]; foreach (int i in p.Men) { ref var m = ref _m[i]; Put(p.V, p.U.Bl, ref m, true, p.U.Ww ? i : -1, _u[_un[i]]); } } }; }
    static (int, int) At(float x, float z) => ((int)MathF.Floor(x / Cell), (int)MathF.Floor(z / Cell));

    void StillStep()
    {
        foreach (int i in _settle)
        {
            ref var m = ref _m[i]; if (m.State == 2) continue; m.State = 2; m.Mix = m.Mix > .5f ? 1 : 0; if (m.Mix > 0) m.F0 = m.F1; m.Mix = 0; m.Prev = m.F0; m.PrevW = 0; var u = _u[_un[i]]; var (a, b) = At(m.X, m.Z); var key = (u.V, a, b);
            if (!_pile.TryGetValue(key, out var p)) { _pile[key] = p = new Pile { U = u, V = u.V }; _piles.Add(p); } p.Men.Add(i); p.Dirty = true; _stillN++; _order.Enqueue(i);
        }
        _settle.Clear(); Thin(); _close.Clear(); _pileTris = 0; float near = _l0 * .9f;
        foreach (var p in _piles)
        {
            if (p.Dirty) Refill(p); if (p.Men.Count == 0) { Hide(p); continue; } float d = MathF.Max(0, (p.C - _eye).Length() - p.R), e = d / p.U.Bl; p.Near = e < near + (p.Near ? 4 : 0); if (p.Near) { Hide(p); if (_s.Sees(p.C, p.R + 14)) _close.Add(p); continue; }
            int t = p.Tier; int want = e < _l1 * (t == 3 ? .50f : .46f) ? 3 : e < _l2 * (t is 3 or 4 ? .39f : .36f) ? 4 : 5; bool sh = d < (p.S != null ? 118 : 110); if (p.B == null || sh && p.S == null) { var A = p.V.A; if (p.B == null) { p.B = new Batch(A.Mesh[A.Pick(want)], A.Mat(want), _s.Scenario, false, A.R); p.Tier = t = want; } if (sh) p.S ??= new Batch(A.Mesh[A.Pick(5)], A.Mat(5), _s.Scenario, true, A.R); Refill(p); } // 躺着的人矮，影子短，用不着站着的人那么细
            if (want != t) { p.Tier = want; p.B.Swap(p.V.A.Mesh[p.V.A.Pick(want)], p.V.A.Mat(want), false); } p.B.Show(true); p.S?.Show(sh); if (_s.Sees(p.C, p.R)) _pileTris += (long)p.Men.Count * p.V.A.Tris[p.V.A.Pick(want)]; if (p.W != null) p.W.Show(d < 140 * _k);
        }
        _gang.Run(_close.Count, 1, _doPile);
    }
    static void Hide(Pile p) { p.B?.Show(false); p.S?.Show(false); p.W?.Show(false); }

    void Refill(Pile p)
    {
        p.Dirty = false; var c = Vector3.Zero; foreach (int i in p.Men) c += new Vector3(_m[i].X, _m[i].Y, _m[i].Z); if (p.Men.Count > 0) c /= p.Men.Count; float r = 0; foreach (int i in p.Men) r = MathF.Max(r, (new Vector3(_m[i].X, _m[i].Y, _m[i].Z) - c).Length()); p.C = c; p.R = r + 2; if (p.B == null) return;
        foreach (var b in new[] { p.B, p.S }) if (b != null) { b.N = 0; foreach (int i in p.Men) b.Grow() = Lying(i); b.Flush(); } if (!p.U.Ww || _lo == null) return; p.W ??= new Batch(_lo.A.Mesh[_lo.A.Pick(2)], _lo.A.Mat, _s.Scenario, false, 2.5f); p.W.N = 0; foreach (int i in p.Men) if (_m[i].Arm >= 0 && _arms[_m[i].Arm].V != null && !Q.Bare[_m[i].Clip]) p.W.Grow() = Lying(i); p.W.Flush();
    }
    Inst Lying(int i) { ref var m = ref _m[i]; Inst q = default; q.Place(m.X, m.Y, m.Z, m.D, m.S, m.Lean); q.F0 = q.F1 = q.Prev = m.F0; q.Tag = m.Tag; q.Spare = m.Spare; return q; }

    // 画质档限了尸体数量时，把最早倒下、又离镜头远的收走
    void Thin()
    {
        int cap = _s.Q.Corpses; for (int k = 0; k < 64 && _stillN > cap && _order.Count > 0; k++) { int i = _order.Dequeue(); ref var m = ref _m[i]; if (Hyp(m.X - _eye.X, m.Z - _eye.Z) < 60) { _order.Enqueue(i); continue; } if (PileOf(i) is { } p && p.Men.Remove(i)) { p.Dirty = true; _stillN--; m.On = false; } }
    }
    Pile PileOf(int i) { var (a, b) = At(_m[i].X, _m[i].Z); return _pile.GetValueOrDefault((_u[_un[i]].V, a, b)); }

    // 地面炸出了坑、房子塌了：上面的尸体跟着落下去
    void Resettle(System.Numerics.Vector3 c, float r) { foreach (var p in _piles) { if (Hyp(p.C.X - c.X, p.C.Z - c.Z) > p.R + r) continue; foreach (int i in p.Men) { ref var m = ref _m[i]; if (Hyp(m.X - c.X, m.Z - c.Z) < r) Drop(i, ref m); } p.Dirty = true; } }
    void Raze(int house) { for (int i = 0; i < _m.Length; i++) if (_B.In[i] == house && _m[i].State == 2) { Drop(i, ref _m[i]); if (PileOf(i) is { } p) p.Dirty = true; } }
    void Drop(int i, ref Mv m) { m.Y = MathF.Min(m.Y, _s.Ground.Y(m.X, m.Z)); m.Lean = Slope(m.X, m.Z, m.D, .8f, ref m.Y, false); }

    void StillFree() { foreach (var p in _piles) { p.B?.Free(); p.S?.Free(); p.W?.Free(); } _piles.Clear(); _pile.Clear(); _close.Clear(); _settle.Clear(); _order.Clear(); _stillN = 0; }
}
