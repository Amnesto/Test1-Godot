using System;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 船被打坏的样子：弹真打在哪里洞就开在哪里（事件里是船坐标），塌掉的上层建筑拆掉，断成两截的各自翘起来沉，沉没以后接着往海底落
public sealed partial class SeaFleetView
{
    public const int Seg = 32, Per = 8, Bin = 1 + Seg * (1 + Per * 2); // 破洞按船长分几段、每段最多记几个；和 sea_ship.gdshaderinc 的 holes 一致
    // 自检用：第 i 条船身上的伤（洞、打没的零件、断没断），换画质前后要一样；画出来的位姿里有没有坏数；看不见的船有没有画出来
    public (int holes, int lost, bool cut, int parts) Wounds(SeaStage s, int i) { var v = V[i]; int p = 0; if (s.Ships[i].H.Parts is { } P) for (int k = 0; k < P.Length; k++) p += s.B.Parts[s.B.PartAt[i] + k].Down; return (v.Holes.Count, v.Lost.Count, v.BrokeAt >= 0, p); }
    public int Bad() { int n = 0; foreach (var q in _sets.Values) foreach (var r in q.All()) for (int i = 0; i < r.N; i++) { ref var d = ref r.D[i]; if (!float.IsFinite(d.A.Dot(d.A) + d.B.Dot(d.B) + d.C.Dot(d.C) + d.K.Dot(d.K))) n++; } return n; }
    public int Leaks(SeaStage s) { int n = 0; for (int i = 0; i < V.Length; i++) if (V[i].K != null && V[i].Draw && !s.Seen[i]) n++; return n; }
    public string Tale(int i) { if ((uint)i >= (uint)V.Length || V[i].K == null) return "不是船"; var v = V[i]; var h = v.K.H; return $"洞 {v.Holes.Count} 最大 {v.MaxR:F2}；大洞 " + string.Join(" ", v.Holes.FindAll(q => q.R > .5f).ConvertAll(q => $"({q.P.X:F1},{q.P.Y:F1},{q.P.Z:F1} r{q.R:F2})")) + "；没了的 " + string.Join(" ", System.Linq.Enumerable.Select(v.Lost, k => $"{k}@({h.Pieces[k].C.X:F1},{h.Pieces[k].C.Y:F1},{h.Pieces[k].C.Z:F1})±({h.Pieces[k].Half.X:F1},{h.Pieces[k].Half.Y:F1},{h.Pieces[k].Half.Z:F1})")); }
    public int HoleCount { get { int n = 0; foreach (var v in V) n += v.Holes.Count; return n; } }

    // 记一件事。past：晚打开画面，照以前留下的痕迹补
    void Take(SeaStage s, in Ev e, bool past)
    {
        if ((uint)e.A >= (uint)V.Length) return; var v = V[e.A]; if (v.K == null) return; var h = s.Ships[e.A].H; switch (e.T)
        {
            case EvT.ShipHole:
                {
                    float cal = e.F * .001f, kg = MathF.Max(0, e.G), r = e.C < 0 ? cal * .5f : MathF.Max(.05f, cal * .62f); if (r < .03f) return; var d = SeaStage.G(e.V); d = d.LengthSquared() > 1e-6f ? d.Normalized() : new Vector3(-MathF.Sign(e.P.X), 0, 0); v.Holes.Add(new Hole { P = SeaStage.G(e.P), V = d, R = MathF.Min(r, 9), Soot = kg > .3f ? .95f : v.K.Wood ? .12f : .3f }); if (v.Holes.Count > 420) Thin(v); v.Dirty = true;
                    if (r > .9f) Blow(v, h, SeaStage.G(e.P), r * 1.5f);
                } break;
            case EvT.Magazine: v.Holes.Add(new Hole { P = e.B >= 0 && e.B < h.Comps.Length ? new((h.Comps[e.B].X0 + h.Comps[e.B].X1) * .5f, h.DeckY((h.Comps[e.B].Z0 + h.Comps[e.B].Z1) * .5f), (h.Comps[e.B].Z0 + h.Comps[e.B].Z1) * .5f) : SeaStage.G(e.P), V = Vector3.Down, R = MathF.Min(h.B * .6f, .5f * MathF.Cbrt(MathF.Max(1, e.F))), Soot = 1 }); v.Dirty = true; Blow(v, h, v.Holes[^1].P, v.Holes[^1].R * 1.8f); break;
            case EvT.Breakup: v.BrokeAt = e.Time; v.Cut = Math.Clamp(e.F, -.92f, .92f) * h.L * .5f; v.Dirty = true; break;
            case EvT.OarShear: if (e.B >= 0) v.BrkL = MathF.Min(1, v.BrkL + e.F * (1 - v.BrkL)); else v.BrkR = MathF.Min(1, v.BrkR + e.F * (1 - v.BrkR)); break;
            case EvT.Signal: if (past || !s.Show(e)) break; v.HoistAt = e.Time; v.HoistKey = 0; if (e.S != null) foreach (char c in e.S) v.HoistKey = (v.HoistKey * 31 + c) % 9973; v.HoistSide = v.At.Basis.X.Dot(s.Wind) < 0 ? -1 : 1; break;
            case EvT.Sunk: v.SunkAt = e.Time; break; case EvT.Taken: v.Prize = SeaTex.Get?.Ensign(s.Setup.Fleets[Math.Clamp((int)e.Fac, 0, s.Setup.Fleets.Count - 1)].Nation); break;
        }
    }
    // 太多了：小的弹孔隔一个丢一个，大的一个不丢
    static void Thin(Vis v) { var c = new List<float>(); foreach (var q in v.Holes) c.Add(q.R); c.Sort(); float mid = c[c.Count / 2]; int n = 0; v.Holes.RemoveAll(q => q.R <= mid && (n++ & 1) == 1); }
    // 没有归进上层建筑的小零件（小艇、通风筒、栏杆）离炸点近的直接炸没
    static void Blow(Vis v, HullDef h, Vector3 p, float r) { for (int k = 1; k < h.Pieces.Length; k++) { ref readonly var q = ref h.Pieces[k]; if (q.Def >= 0 || q.Mount >= 0 || q.Mast >= 0 || MathF.Max(q.Half.X, MathF.Max(q.Half.Y, q.Half.Z)) > r * 1.6f) continue; if ((SeaStage.G(q.C) - p).LengthSquared() < r * r) v.Lost.Add(k); } }

    static int Sig(SeaStage s, int i) { int n = 17, a = s.B.PartAt[i], q = s.Ships[i].MO; var h = s.Ships[i].H; for (int k = 0; k < h.Parts.Length; k++) n = n * 31 + s.B.Parts[a + k].Down; for (int k = 0; k < h.Mounts.Length; k++) n = n * 31 + (int)s.B.M[q + k].S; for (int k = 0; k < h.Masts.Length; k++) n = n * 31 + s.B.Masts[s.B.MastAt[i] + k].Down; return n; }
    // 零件的状态：0 好 .x 烤黑 2 没了；破洞分到各段
    static void Broken(SeaStage s, Vis v, int i)
    {
        var h = s.Ships[i].H; int a = s.B.PartAt[i], mo = s.Ships[i].MO; v.Sig = Sig(s, i); for (int k = 1; k < h.Pieces.Length; k++)
        {
            ref readonly var q = ref h.Pieces[k]; float x = 0; if (q.Def >= 0) { ref var u = ref s.B.Parts[a + q.Def]; if (u.Down == 1) x = .9f; else if (u.Down == 2) x = Heap(s, v, h, a, q.Def, u.At); } else if (v.K.Under[k] is <= -2 and var um) { int m2 = -2 - um, mp = v.K.MastOn[m2]; if (s.B.Masts[s.B.MastAt[i] + m2].Down == 2 || mp >= 0 && s.B.Parts[a + mp].Down == 2) x = 2; } else if (v.K.Under[k] is >= 0 and var un) { ref var u = ref s.B.Parts[a + un]; if (u.Down == 1) x = .9f; else if (u.Down == 2) x = Heap(s, v, h, a, un, u.At); } if (q.Mount >= 0 && q.Mount < h.ByGroup.Length && h.ByGroup[q.Mount] is >= 0 and var m) { if (s.B.M[mo + m].S == MState.Gone) x = q.Ring ? MathF.Max(x, .95f) : 2; else if (h.Mounts[m].On is >= 0 and var mu && s.B.Parts[a + mu].Down == 2) x = q.Ring ? Heap(s, v, h, a, mu, s.B.Parts[a + mu].At) : 2; }
            if (q.Mast >= 0 && q.Mast < h.Masts.Length && q.Hang && s.B.Masts[s.B.MastAt[i] + q.Mast].Down == 2) x = 2; if (v.Lost.Contains(k)) x = 2; v.Part[k >> 2][k & 3] = x;
        }
        if (v.Dirty)
        {
            v.Dirty = false; var B = v.Bins ??= new Vector4[Bin]; Array.Clear(B); if (v.Holes.Count > 0) { B[0] = new(1, h.L * .55f, 0, 0); v.MaxR = 0; v.Holes.Sort((x, y) => y.R.CompareTo(x.R)); foreach (var q in v.Holes) { v.MaxR = MathF.Max(v.MaxR, q.R); float z = q.P.Z / B[0].Y * .5f + .5f, w = (q.R * 3 + .3f) / B[0].Y * .5f; for (int b = Math.Clamp((int)((z - w) * Seg), 0, Seg - 1), e = Math.Clamp((int)((z + w) * Seg), 0, Seg - 1); b <= e; b++) { int o = 1 + b * (1 + Per * 2), n = (int)B[o].X; if (n >= Per) continue; B[o].X = n + 1; B[o + 1 + n * 2] = new(q.P.X, q.P.Y, q.P.Z, q.R); B[o + 2 + n * 2] = new(q.V.X, q.V.Y, q.V.Z, q.Soot); } } }
        }
    }
    // 塌了几成、堆在多高的地方：底下那件也塌了就一路落到它的底下
    static float Heap(SeaStage s, Vis v, HullDef h, int a, int def, int at) { int d = def; for (int k = 0; k < 8 && h.Parts[d].On >= 0 && s.B.Parts[a + h.Parts[d].On].Down == 2; k++) d = h.Parts[d].On; float y = h.Parts[d].C.Y - h.Parts[d].Half.Y, t0 = at * SeaC.DT, t = Math.Clamp((s.T - t0) / 2.6f, 0, 1); if (t < 1) v.Fall = MathF.Max(v.Fall, t0 + 2.8f); return 1000 + MathF.Round((Math.Clamp(y, -40, 80) + 50) * 10) + t * .99f; }
    // 断成两截：断口往下折，船头船尾各自翘起来
    (Transform3D fore, Transform3D aft, float z) CutOf(SeaStage s, Vis v, int i, ref ShipSnap b)
    {
        if (v.BrokeAt < 0) return default; var h = s.Ships[i].H; float t = MathF.Max(0, s.T - v.BrokeAt), x = 1 - MathF.Exp(-t / 14), a = .05f * x + .62f * MathF.Min(1, b.Sink * 1.35f) * x, z = v.Cut; var at = v.At; var c = new Vector3(0, -h.Dr, z); float gap = MathF.Min(.03f * h.L, t * .12f); float fl = (h.L * .5f - z) / h.L, fa = 1 - fl;
        // 短的那截翘得高
        Transform3D Half(float g, float push) { var r = new Basis(Vector3.Right, g); return at * new Transform3D(r, c - r * c + new Vector3(0, -MathF.Abs(MathF.Sin(g)) * h.L * .06f, push)); } return (Half(-a * (1.25f - fl * .5f), gap), Half(a * (1.25f - fa * .5f), -gap), z);
    }
    // 沉没以后接着落到海底。返回还用不用画：深了从上面看不见，下水去看才有
    bool Below(SeaStage s, Vis v, int i, ref Transform3D at, bool under)
    {
        var h = s.Ships[i].H; float t = MathF.Max(0, s.T - (v.SunkAt < 0 ? s.T - 600 : (float)v.SunkAt)), bed = -s.Map.Depth(at.Origin.X, at.Origin.Z), v0 = Math.Clamp(1.2f + h.L * .02f, 1.5f, 6), down = v0 * t * MathF.Min(1, .3f + t / 25), y = at.Origin.Y - down; var b = s.B.S[i]; float lie = h.Dr * (MathF.Abs(b.List) > 1.6f ? -.2f : .72f);
        // 摔到底以后歪着躺住
        float floor = bed + lie, k = 0; if (y < floor) { k = Math.Clamp((floor - y) / 6, 0, 1); y = floor; } if (!under && y + h.Top * .6f < -45) return false; if (under && (s.Eye - at.Origin with { Y = y }).Length() > 700 + h.L) return false; var e = at.Basis.GetEuler(); float nose = v.Seed % 2 == 0 ? .30f : -.26f, q = MathF.Min(1, t / 20) * (1 - k); at = new Transform3D(at.Basis * new Basis(Vector3.Right, nose * q), at.Origin with { Y = y }); return true;
    }
}
