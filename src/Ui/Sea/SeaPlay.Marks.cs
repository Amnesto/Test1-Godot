using System;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 海面上画什么：选中的船、要去哪、打谁、炮打得到哪、只知道个大概的敌船。每帧重画，全是一批实例
public sealed partial class SeaPlay
{
    void Paint(SeaMarks m)
    {
        if (Look_ || Sh.State != Shell.St.Battle) return; float D = Rig.D, t = Math.Clamp(.0021f * D, .22f, 45); foreach (int i in Sel) if (Afloat(i)) Body(m, i, SeaMarks.Cream, .92f, t * 1.15f, D);
        if (Hov >= 0 && !Sel.Contains(Hov) && Afloat(Hov) && S.Seen[Hov]) Body(m, Hov, Enemy(Hov) ? SeaMarks.Red : SeaMarks.Cream, .55f, t, D); if (!Obs && !Rig.Under) { Orders(m, D, t); Fans(m, D, t); } Blips(m, D, t); Fly0(m, D, t);
        if (_dg == Dg.Dir && _on && _g0Ok && GndOk && SelW.Count + SelH.Count == 0 && Sel.Count > 0 && !Obs) { float d = MathF.Atan2(Gnd.X - _g0.X, Gnd.Z - _g0.Z), L = MathF.Max(160, D * .22f); var (s, c) = MathF.SinCos(d); m.Seg(_g0.X, _g0.Z, _g0.X + s * L, _g0.Z + c * L, SeaMarks.Cream, .95f, t * 1.4f); m.Arrow(_g0.X + s * L, _g0.Z + c * L, d, L * .16f, L * .16f, SeaMarks.Cream, .95f); m.Ring(_g0.X, _g0.Z, L * .08f, SeaMarks.Cream, .9f, t * 1.2f); }
        double k = (Now - Mark_.t) / 1.1; if (k < 1) { float r = MathF.Max(20 + 50 * (float)k, D * (.012f + .03f * (float)k)); m.Ring(Mark_.x, Mark_.z, r, Mark_.foe ? SeaMarks.Red : SeaMarks.Cream, .9f * (1 - (float)k), t * 1.5f); }
    }
    // 船脚下的椭圆；拉得再远也看得出是哪条
    void Body(SeaMarks m, int i, Color c, float a, float t, float D) { var o = S.At[i].Origin; var T = S.Ships[i].T; m.Oval(o.X, o.Z, S.At[i].Basis.GetEuler().Y, MathF.Max(.95f * T.B, .0065f * D), MathF.Max(.62f * T.L, .010f * D), c, a, t); }
    // 这条船我方以为在哪：看得见的给真位置，只有消息的给标记的位置，都没有就是不知道
    bool Spot(int i, out float x, out float z) { x = z = 0; if ((uint)i >= (uint)S.Ships.Length) return false; if (S.Seen[i]) { var o = S.At[i].Origin; x = o.X; z = o.Z; return Afloat(i); } if (!Ghost(i)) return false; ref var c = ref Know(i); x = c.X; z = c.Z; return true; }
    void Orders(SeaMarks m, float D, float t)
    {
        float al = Sel.Count > 16 ? .4f : Sel.Count > 6 ? .6f : .85f, flow = (float)(Now * .7 % 1); foreach (int i in Sel)
        {
            if (!Mine(i)) continue; ref var p = ref S.B.S[i].Plan; var o = S.At[i].Origin; float x, z; if (p.Act is Act.Follow && Spot(p.Mate, out x, out z)) { m.Dash(o.X, o.Z, x, z, SeaMarks.Cream, al * .5f, t * .9f, flow); continue; }
            if (p.HasGo && p.Act is Act.Go or Act.Flee) { m.Dash(o.X, o.Z, p.X, p.Z, SeaMarks.Cream, al, t, flow); float r = MathF.Max(8, .009f * D); m.Ring(p.X, p.Z, r, SeaMarks.Cream, al, t); if (p.HasFinal) { var (s, c) = MathF.SinCos(p.FinalDir); m.Arrow(p.X + s * r * 2, p.Z + c * r * 2, p.FinalDir, r * 1.4f, r * 1.4f, SeaMarks.Cream, al); } }
            else if (p.Tgt >= 0 && p.Act is Act.Fight or Act.Board or Act.Ram or Act.Fire or Act.Torp or Act.Hunt or Act.Loose && Spot(p.Tgt, out x, out z)) m.Dash(o.X, o.Z, x, z, p.ByPlayer ? SeaMarks.Red : SeaMarks.Red.Lerp(SeaMarks.Cream, .4f), al * (p.ByPlayer ? 1 : .45f), t, flow);
        }
    }
    // 射界：外沿是打得到的最远处，里圈是打得准的；一段一段照炮的装填变亮。导弹射程是虚线圈
    void Fans(SeaMarks m, float D, float t)
    {
        int n = Arcs.Length; if (n == 0) return; float K = 1 / MathF.Max(1, MathF.Sqrt(n / 2f)) * (1 - .4f * Math.Clamp(S.Night, 0, 1)); int hits = 0; foreach (var a in Arcs)
        {
            if (!Mine(a.Ship)) continue; var o = S.At[a.Ship].Origin; float dir = S.At[a.Ship].Basis.GetEuler().Y; float b0 = a.Fire == FireP.Hold ? .28f : 1; if (a.Max > 1) for (int i = 0; i < SeaFan.N; i++)
                {
                    int j = (i + 1) % SeaFan.N; float ra = a.Far[i], rb = a.Far[j]; var (sa, ca) = MathF.SinCos(dir + SeaFan.Dir(i)); var (sb, cb) = MathF.SinCos(dir + SeaFan.Dir(j)); float x0 = o.X + sa * ra, z0 = o.Z + ca * ra, x1 = o.X + sb * rb, z1 = o.Z + cb * rb, load = (a.Load[i] + a.Load[j]) / 2, al = K * b0 * (.30f + .5f * load);
                    if (ra > 1 && rb > 1 && MathF.Abs(ra - rb) < a.Max * .25f) { m.Seg(x0, z0, x1, z1, SeaMarks.Cream, al, t); if (n <= 4) m.Band(x0, z0, x1, z1, o.X, o.Z, MathF.Min(ra, a.Max) * .16f, SeaMarks.Cream, al * .22f); }
                    else if (ra > 1 || rb > 1) { float lo = MathF.Min(ra, rb), hi = MathF.Max(ra, rb), h0 = S.Ships[a.Ship].T.L * .5f; bool g = ra > rb; float sx = g ? sa : sb, cx = g ? ca : cb; lo = MathF.Max(lo, h0); if (hi > lo) m.Seg(o.X + sx * lo, o.Z + cx * lo, o.X + sx * hi, o.Z + cx * hi, SeaMarks.Cream, al * .7f, t * .85f); }
                    if (n <= 4 && a.Good[i] > 1 && a.Good[j] > 1 && a.GoodMax < a.Max * .97f && MathF.Abs(a.Good[i] - a.Good[j]) < a.Max * .25f && (i & 1) == 0) m.Seg(o.X + sa * a.Good[i], o.Z + ca * a.Good[i], o.X + sb * a.Good[j], o.Z + cb * a.Good[j], SeaMarks.Good, K * b0 * .55f, t * .9f);
                }
            if (n <= 3 && a.Msl > 1 && a.MslLeft > 0 && a.MslP != MslP.Hold) m.Ring(o.X, o.Z, a.Msl, SeaMarks.Msl, .7f * K, t * 1.1f, .45f, 96); if (n <= 3 && a.Sam > 1) m.Ring(o.X, o.Z, a.Sam, SeaMarks.Sky, .4f * K, t * .9f, .6f, 96); if (n <= 3 && a.Torp > 1) m.Ring(o.X, o.Z, a.Torp, SeaMarks.Aim, .35f * K, t * .9f, .7f, 96);
            foreach (int h in a.Hit) if (++hits < 80 && Afloat(h) && S.Seen[h] && _hitT[h] != _hitN) { _hitT[h] = _hitN; Body(m, h, SeaMarks.Aim, .85f, t * 1.2f, D); }
        }
        _hitN++;
    }
    int _hitN = 1; int[] _hitA; int[] _hitT => _hitA ??= new int[S.Ships.Length];
    // 没亲眼看见、只有消息的敌船：误差圈，加一截线写它往哪走
    void Blips(SeaMarks m, float D, float t)
    {
        for (int i = 0; i < S.Ships.Length; i++) { if (!Ghost(i)) continue; ref var c = ref Know(i); float a = .75f * (1 - KnowAge(i) / KeepKnow), r = MathF.Max(c.Err, .006f * D); var col = c.Known >= 3 ? Col(S.B.S[i].Own).SrgbToLinear().Lerp(Colors.White, .25f) : new Color(.75f, .78f, .80f); m.Ring(c.X, c.Z, r, col, a, t, .3f, 40); if (c.V > .5f && c.Known >= 2) { var (s, k) = MathF.SinCos(c.Dir); float L = MathF.Max(r * .7f, .02f * D); m.Seg(c.X + s * r, c.Z + k * r, c.X + s * (r + L), c.Z + k * (r + L), col, a, t); } }
        var M_ = S.B.Mines; int me = 1 << S.TeamOf(S.Me); for (int i = 0; i < M_.N && i < 400; i++) { ref var q = ref M_[i]; if (q.Dead || !S.SeeAll && !S.Mate(q.Fac) && (q.Seen & me) == 0) continue; if (MathF.Abs(q.P.X - Rig.X) + MathF.Abs(q.P.Z - Rig.Z) > D * 4) continue; m.Disc(q.P.X, q.P.Z, MathF.Max(2, .0035f * D), Friendly(q.Fac) ? SeaMarks.Good : SeaMarks.Fire, .8f); }
    }
    bool Friendly(int f) => Obs || S.Mate(f);
    // 选中的机群：到目标的虚线，巡逻的圈
    void Fly0(SeaMarks m, float D, float t)
    {
        foreach (int w in SelW) { int k = FindWing(Me, w); if (k < 0) continue; ref var q = ref Wings[k]; float x, z; if (q.Ship >= 0 && Enemy(q.Ship) && Spot(q.Ship, out x, out z)) m.Dash(q.C.X, q.C.Z, x, z, SeaMarks.Red, .85f, t); else if (q.S is PlaneS.Home or PlaneS.Circle && q.Home >= 0 && Spot(q.Home, out x, out z)) m.Dash(q.C.X, q.C.Z, x, z, SeaMarks.Good, .6f, t); else if (q.Air && (q.To.X != 0 || q.To.Z != 0)) { m.Dash(q.C.X, q.C.Z, q.To.X, q.To.Z, SeaMarks.Sky, .7f, t); m.Ring(q.To.X, q.To.Z, MathF.Max(400, .02f * D), SeaMarks.Sky, .6f, t, .3f); } }
        foreach (var (s, _) in SelH) if (Afloat(s)) Body(m, s, SeaMarks.Sky, .8f, t * 1.1f, D);
    }
}
