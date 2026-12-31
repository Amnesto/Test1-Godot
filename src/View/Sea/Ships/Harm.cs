using System;
using System.Collections.Generic;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 船被打坏的样子：弹真打在哪里洞就开在哪里（事件里是船坐标），塌掉的上层建筑拆掉，断成两截的各自翘起来沉，沉没以后接着往海底落
public sealed partial class SeaFleetView
{
    const int Seg = 32, Per = 12; // 各船段单独记录，未修复飞行甲板洞不受这个上限限制。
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
            case EvT.DeckHit:
                {
                    // 每个破口只有一个当前状态。入射弹孔随后可被爆炸扩大，也可被抢修队补上。
                    int slot = e.C < 0 ? int.MaxValue : e.C + 1;
                    var p = SeaStage.G(e.P);
                    for (int j = v.Holes.Count - 1; j >= 0; j--)
                    {
                        var old = v.Holes[j];
                        if (e.C >= 0 && old.Deck == slot && !old.Patch ||
                            old.Deck == 0 && old.Asp == 0 && MathF.Abs(old.V.Y) > .1f && old.P.DistanceSquaredTo(p) < .09f)
                            v.Holes.RemoveAt(j);
                    }
                    v.Holes.Add(new Hole { P = p, V = Vector3.Down, R = e.F, Burn = MathF.Abs(e.G), Deck = slot, Patch = e.G < 0 });
                    if (e.G > 0 && e.F > .4f) Blow(v, h, p, e.F * 1.25f);
                    if (v.Holes.Count > 420) Thin(v);
                    v.Dirty = true;
                    break;
                }
            case EvT.ShipHole:
                {
                    float cal = e.F * .001f, kg = MathF.Max(0, e.G), r = e.C < 0 ? cal * .5f : MathF.Max(.05f, cal * .62f); if (r < .03f) return; if (e.C < 0 && v.K.Wood && v.Holes.Count > 0 && v.Holes[^1].Asp > 0 && (v.Holes[^1].P - SeaStage.G(e.P)).LengthSquared() < .12f) break; var d = SeaStage.G(e.V); d = d.LengthSquared() > 1e-6f ? d.Normalized() : new Vector3(-MathF.Sign(e.P.X), 0, 0); v.Holes.Add(new Hole { P = SeaStage.G(e.P), V = d, R = MathF.Min(r, 9), Soot = kg > .3f ? .95f : v.K.Wood ? .12f : .3f }); if (v.Holes.Count > 420) Thin(v); v.Dirty = true;
                    if (r > .9f) Blow(v, h, SeaStage.G(e.P), r * 1.5f);
                } break;
            case EvT.Magazine: v.Holes.Add(new Hole { P = e.B >= 0 && e.B < h.Comps.Length ? new((h.Comps[e.B].X0 + h.Comps[e.B].X1) * .5f, h.DeckY((h.Comps[e.B].Z0 + h.Comps[e.B].Z1) * .5f), (h.Comps[e.B].Z0 + h.Comps[e.B].Z1) * .5f) : SeaStage.G(e.P), V = Vector3.Down, R = MathF.Min(h.B * .6f, .5f * MathF.Cbrt(MathF.Max(1, e.F))), Soot = 1 }); v.Dirty = true; Blow(v, h, v.Holes[^1].P, v.Holes[^1].R * 1.8f); break;
            case EvT.Breakup or EvT.Split: if (v.CutN >= 3 || v.CutN > 0 && e.T == EvT.Breakup) break; if (v.CutN == 0) v.BrokeAt = e.Time; v.CutT[v.CutN] = e.Time; v.Cuts[v.CutN++] = Math.Clamp(e.F, -.92f, .92f) * h.L * .5f; v.Dirty = true; break;
            case EvT.Planks:
                TornBoard(v, h, e);
                break;
            case EvT.OarShear: if (e.B >= 0) v.BrkL = MathF.Min(1, v.BrkL + e.F * (1 - v.BrkL)); else v.BrkR = MathF.Min(1, v.BrkR + e.F * (1 - v.BrkR)); break;
            case EvT.Signal: if (past || !s.Show(e)) break; v.HoistAt = e.Time; v.HoistKey = 0; if (e.S != null) foreach (char c in e.S) v.HoistKey = (v.HoistKey * 31 + c) % 9973; v.HoistSide = v.At.Basis.X.Dot(s.Wind) < 0 ? -1 : 1; break;
            case EvT.Sunk: v.SunkAt = e.Time; break; case EvT.Taken: v.Prize = SeaTex.Get?.Ensign(s.Setup.Fleets[Math.Clamp((int)e.Fac, 0, s.Setup.Fleets.Count - 1)].Nation); break;
        }
    }
    // F/G 是整片受力的范围，含未断的裂纹。用实际漏口面积估算缺失的木料。
    // 弹孔保留过板的高度，沿纹收短。塌板和爆炸在两个方向上一起收，另留破边。
    static void TornBoard(Vis v, HullDef h, in Ev e)
    {
        var p = SeaStage.G(e.P);
        bool shot = e.PlankKind is PlankKind.Shot or PlankKind.None;
        float width = MathF.Max(.05f, e.F), height = MathF.Max(.05f, e.G);
        float rect = e.PlankArea * (4 / MathF.PI);
        if (shot)
        {
            width = rect > 0 ? MathF.Min(MathF.Max(width, height), rect / height) : .5f * (width + height);
        }
        else if (rect > 0)
        {
            float scale = MathF.Min(1, MathF.Sqrt(rect / (width * height)));
            width *= scale; height *= scale;
        }

        // 只替换同一点的入射痕迹。紧接的爆压或成片脱落是独立的损伤。
        int at = -1;
        if (shot)
        {
            for (int k = v.Holes.Count - 1, m = Math.Max(0, k - 40); k >= m; k--)
            {
                var old = v.Holes[k];
                if (old.Deck == 0 && old.Asp == 0 && old.R < .5f && old.P.DistanceSquaredTo(p) < .0025f) { at = k; break; }
            }
        }
        float gauge = Timber.Of(h).Thickness(p.Z, p.Y);
        var q = new Hole {
            P = p, V = SeaStage.G(e.V).Normalized(), R = height * .5f, Asp = Math.Clamp(width / height, .12f, 12),
            Gauge = gauge, Split = Math.Clamp(.5f * (e.F - width), 0, .7f), Ribs = e.C, Kind = e.PlankKind, Soot = e.PlankKind == PlankKind.Blast ? .86f : .08f
        };
        if (at >= 0) v.Holes[at] = q;
        else v.Holes.Add(q);
        if (v.Holes.Count > 420) Thin(v);
        v.Dirty = true;
    }

    // 完整保留未修复的飞行甲板通道，再按破口面积排。避免长而细的裂纹挤掉整片脱落的船板。
    static float Extent(Hole q) => q.Deck > 0 ? q.Burn : q.R * MathF.Max(1, q.Asp);
    static int CompareHoles(Hole a, Hole b)
    {
        static int Priority(Hole q) => OpenDeck(q) ? 2 : q.Deck == 0 && q.R > .15f ? 1 : 0;
        int order = Priority(b).CompareTo(Priority(a));
        return order != 0 ? order : (Extent(b) * b.R).CompareTo(Extent(a) * a.R);
    }
    static void Thin(Vis v)
    {
        v.Holes.Sort(CompareHoles);
        if (v.Holes.Count > 320) v.Holes.RemoveRange(320, v.Holes.Count - 320);
    }
    // 没有归进上层建筑的小零件（小艇、通风筒、栏杆）离炸点近的直接炸没
    static void Blow(Vis v, HullDef h, Vector3 p, float r) { for (int k = 1; k < h.Pieces.Length; k++) { ref readonly var q = ref h.Pieces[k]; if (q.Def >= 0 || q.Mount >= 0 || q.Mast >= 0 || MathF.Max(q.Half.X, MathF.Max(q.Half.Y, q.Half.Z)) > r * 1.6f) continue; if ((SeaStage.G(q.C) - p).LengthSquared() < r * r) v.Lost.Add(k); } }

    static int Sig(SeaStage s, int i) { int n = 17, a = s.B.PartAt[i], q = s.Ships[i].MO; var h = s.Ships[i].H; for (int k = 0; k < h.Parts.Length; k++) n = n * 31 + s.B.Parts[a + k].Down; for (int k = 0; k < h.Mounts.Length; k++) n = n * 31 + (int)s.B.M[q + k].S; for (int k = 0; k < h.Masts.Length; k++) n = n * 31 + s.B.Masts[s.B.MastAt[i] + k].Down; return n; }
    // 零件的状态：0 好 .x 烤黑 2 没了；破洞分到各段
    static void Broken(SeaStage s, Vis v, int i)
    {
        var h = s.Ships[i].H; int a = s.B.PartAt[i], mo = s.Ships[i].MO; v.Sig = Sig(s, i);
        Buckle(s, v, h, a);
        float State(int def) => s.B.Parts[a + def].Down switch
        {
            1 => .42f,
            2 => 4096 + v.K.OF + 3 + v.BendAt[def],
            _ => 0
        };
        for (int k = 1; k < h.Pieces.Length; k++)
        {
            ref readonly var q = ref h.Pieces[k]; float x = 0; if (q.Def >= 0) x = State(q.Def);
            else if (v.K.Under[k] is <= -2 and var um) { int m2 = -2 - um, mp = v.K.MastOn[m2]; if (s.B.Masts[s.B.MastAt[i] + m2].Down == 2 || mp >= 0 && s.B.Parts[a + mp].Down == 2) x = 2; }
            else if (v.K.Under[k] is >= 0 and var un) x = State(un);
            if (q.Mount >= 0 && q.Mount < h.ByGroup.Length && h.ByGroup[q.Mount] is >= 0 and var m) { if (s.B.M[mo + m].S == MState.Gone) x = q.Ring ? MathF.Max(x, .95f) : 2; else if (h.Mounts[m].On is >= 0 and var mu && s.B.Parts[a + mu].Down == 2) x = q.Ring ? State(mu) : 2; }
            if (q.Mast >= 0 && q.Mast < h.Masts.Length && q.Hang && s.B.Masts[s.B.MastAt[i] + q.Mast].Down == 2) x = 2; if (v.Lost.Contains(k)) x = 2; v.Part[k >> 2][k & 3] = x;
        }

    }
    // 舰楼、烟囱和装在上面的零件。只有支座确实垮了才一起倒，受损尚能支撑时只留下熏痕。
    static void Buckle(SeaStage s, Vis v, HullDef h, int a)
    {
        v.Fall = false;
        v.BendN = 0;
        if (v.BendAt != null) Array.Fill(v.BendAt, -1);
        for (int i = 0; i < h.Parts.Length; i++)
        {
            if (s.B.Parts[a + i].Down != 2) continue;
            if (v.BendAt == null)
            {
                v.BendAt = new int[h.Parts.Length];
                Array.Fill(v.BendAt, -1);
                v.Bent = new Vector4[4 * h.Parts.Length];
            }
            // 同一击连带塌下来的烟帽、格栅、排气管都用同一个变换。先前已折倒的则保留姿态再随支座下沉。
            int d = i;
            for (int k = 0; k < h.Parts.Length && h.Parts[d].On is >= 0 and var j; k++)
            {
                ref var parent = ref s.B.Parts[a + j];
                if (parent.Down != 2 || parent.At != s.B.Parts[a + d].At) break;
                d = j;
            }
            if (v.BendAt[d] >= 0) { v.BendAt[i] = v.BendAt[d]; continue; }
            int o = v.BendN;
            v.BendAt[i] = v.BendAt[d] = o;
            v.BendN += 4;
            Transform3D at = Transform3D.Identity;
            float floor = 0, soot = 0;
            for (int k = 0; k < h.Parts.Length && d >= 0 && s.B.Parts[a + d].Down == 2; k++, d = h.Parts[d].On)
            {
                ref readonly var p = ref h.Parts[d];
                int tick = s.B.Parts[a + d].At;
                if (p.On >= 0 && s.B.Parts[a + p.On].Down == 2 && s.B.Parts[a + p.On].At == tick) continue;
                bool stack = p.K == 3;
                float t = Math.Clamp((s.T - tick * SeaC.DT) / (1.05f + .64f * MathF.Sqrt(p.Half.Y)), 0, 1);
                if (t < 1) v.Fall = true;
                t = t * t * (2 - t);
                float f = SeaWreckRand(v.Seed * 7 + d * 3), side = MathF.Abs(p.C.X) > .15f ? MathF.Sign(p.C.X) : f > 0 ? 1 : -1;
                var dir = new Vector3(side, 0, .34f * f).Normalized();
                // 高烟囱沿底边折弯，低矮舱室主要是立柱屈曲。倾角受底座宽度限制，避免把一整层甲板翻起来。
                float width = MathF.Abs(dir.X) * p.Half.X + MathF.Abs(dir.Z) * p.Half.Z;
                float tilt = t * MathF.Atan2(p.Half.Y, MathF.Max(.05f, width)) * (stack ? .81f : .32f);
                var basis = new Basis(Vector3.Up.Cross(dir), tilt);
                basis.Y *= 1 - t * (stack ? .21f : .61f);
                var c = SeaStage.G(p.C) - Vector3.Up * p.Half.Y;
                at = new Transform3D(basis, c - basis * c) * at;
                floor = c.Y;
                soot = MathF.Max(soot, .34f + .36f * t);
            }
            v.Bent[o] = new(at.Basis.X.X, at.Basis.X.Y, at.Basis.X.Z, floor);
            v.Bent[o + 1] = new(at.Basis.Y.X, at.Basis.Y.Y, at.Basis.Y.Z, soot);
            v.Bent[o + 2] = new(at.Basis.Z.X, at.Basis.Z.Y, at.Basis.Z.Z, 0);
            v.Bent[o + 3] = new(at.Origin.X, at.Origin.Y, at.Origin.Z, 0);
        }
    }

    // 与 sea_ship.gdshaderinc 共用同一变换，排烟口随筒身移动。
    internal static Vector3 Outlet(Vis v, int part, Vector3 p)
    {
        if (v?.BendAt == null || v.BendAt[part] < 0) return p;
        int o = v.BendAt[part];
        var q = v.Bent[o] * p.X + v.Bent[o + 1] * p.Y + v.Bent[o + 2] * p.Z + v.Bent[o + 3];
        return new(q.X, MathF.Max(v.Bent[o].W, q.Y), q.Z);
    }
    // 断成几截：每一截从船长哪里到哪里、现在在哪。一处一处按先后算，后断的接着前面的样子往下动，不会跳。
    // 钢船断口往下折，船头船尾各自翘起来；木头船的几截都浮着，慢慢漂开、歪向一边
    internal struct Bit { public Transform3D T; public float Lo, Hi; }
    internal int PiecesOf(SeaStage s, Vis v, int i, ref ShipSnap b, Span<Bit> P)
    {
        if (v.CutN == 0) return 0; var h = s.Ships[i].H; bool wood = v.K.Wood; float L = h.L;
        // 裂口处的碎板已经脱离，不能在两个断面上各画一份。小船的断口随船宽缩小。
        float gap = CutGap(h);
        Span<float> z = stackalloc float[3]; for (int k = 0; k < v.CutN; k++) z[k] = v.Cuts[k]; z = z[..v.CutN]; z.Sort(); for (int n = 0; n <= v.CutN; n++)
        {
            ref var p = ref P[n]; float yaw = 0, tip = 0, lean = 0; var go = Vector3.Zero; p.Lo = n == 0 ? -9000 : z[n - 1] + gap; p.Hi = n == v.CutN ? 9000 : z[n] - gap; var T = v.At; float mid = (MathF.Max(p.Lo, -L * .5f) + MathF.Min(p.Hi, L * .5f)) * .5f; for (int k = 0; k < v.CutN; k++)
            {
                float c = v.Cuts[k], t = MathF.Max(0, s.T - v.CutT[k]), x = 1 - MathF.Exp(-t / 14), fl = (L * .5f - c) / L; int e = mid > c ? 1 : -1; float r1 = SeaWreckRand(v.Seed + k * 5 + e * 3), r2 = SeaWreckRand(v.Seed * 3 + k * 7 + e), a = .05f * x + .62f * MathF.Min(1, b.Sink * 1.35f) * x, g = e > 0 ? -a * (1.25f - fl * .5f) : a * (1.25f - (1 - fl) * .5f);
                // 断开先释放弯曲应力，再随水漂开。短端惯量小，偏航、横倾都快些。
                float spring = 1 - MathF.Exp(-t / Math.Clamp(.06f * h.B, .45f, 2.4f));
                float kick = gap * spring * .75f;
                if (wood)
                {
                    float w = 1 - MathF.Exp(-t / 45), end = e > 0 ? fl : 1 - fl;
                    float sway = spring * Math.Clamp(.16f / MathF.Max(.08f, end), .16f, 1);
                    yaw += r2 * (.36f * w + .20f * sway);
                    lean += r1 * (.26f * w + .55f * sway);
                    tip -= e * (.035f + .04f * MathF.Abs(r1)) * (.6f * spring + .4f * x);
                    go += new Vector3(.05f * L * r1 * w + kick * r2, -h.Dr * .19f * sway, e * (kick + MathF.Min(.10f * L, t * .2f)));
                    continue;
                }
                var o = new Vector3(0, -h.Dr, c); var R = new Basis(Vector3.Right, g); var push = new Vector3(0, -MathF.Abs(MathF.Sin(g)) * L * .06f, e * (kick + MathF.Min(.03f * L, t * .12f))); T *= new Transform3D(R, o - R * o + push);
            }
            if (wood) // 每一截各自平浮在水面，断头那边稍微沉一点，不再跟着整条船一起翘
            {
                float x = 1 - MathF.Exp(-MathF.Max(0, s.T - v.CutT[0]) / 9); var C = T * new Vector3(0, 0, mid); C.Y = Mathf.Lerp(C.Y, T.Origin.Y, x); C += T.Basis * go; var Z = T.Basis.Z; Z.Y *= 1 - .8f * x; Z = Z.Normalized(); var X = Vector3.Up.Cross(Z).Normalized(); var Q = T.Basis.Orthonormalized().GetRotationQuaternion().Slerp(new Basis(X, Z.Cross(X), Z).GetRotationQuaternion(), x); var R = new Basis(Q) * new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, tip) * new Basis(Vector3.Back, lean); T = new Transform3D(R, C - R * new Vector3(0, 0, mid));
            }
            p.T = T;
        }
        return v.CutN + 1;
    }
    static float SeaWreckRand(float n) { float q = MathF.Sin(n * 127.1f + 3.7f) * 43758.547f; return (q - MathF.Floor(q)) * 2 - 1; }
    Transform3D Aft(SeaStage s, Vis v, int i, ref ShipSnap b) { Span<Bit> P = stackalloc Bit[4]; return PiecesOf(s, v, i, ref b, P) > 0 ? P[0].T : v.At; }
    // 沉没以后接着落到海底。返回还用不用画：深了从上面看不见，下水去看才有
    bool Below(SeaStage s, Vis v, int i, ref Transform3D at, bool under)
    {
        var h = s.Ships[i].H; float t = MathF.Max(0, s.T - (v.SunkAt < 0 ? s.T - 600 : (float)v.SunkAt)), bed = -s.Map.Depth(at.Origin.X, at.Origin.Z), v0 = Math.Clamp(1.2f + h.L * .02f, 1.5f, 6), down = v0 * t * MathF.Min(1, .3f + t / 25), y = at.Origin.Y - down; var b = s.B.S[i]; float lie = h.Dr * (MathF.Abs(b.List) > 1.6f ? -.2f : .72f);
        // 摔到底以后歪着躺住
        float floor = bed + lie, k = 0; if (y < floor) { k = Math.Clamp((floor - y) / 6, 0, 1); y = floor; } if (!under && y + h.Top * .6f < -45) return false; if (under && (s.Eye - at.Origin with { Y = y }).Length() > 700 + h.L) return false; var e = at.Basis.GetEuler(); float nose = v.Seed % 2 == 0 ? .30f : -.26f, q = MathF.Min(1, t / 20) * (1 - k); at = new Transform3D(at.Basis * new Basis(Vector3.Right, nose * q), at.Origin with { Y = y }); return true;
    }
}
