using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 搁浅。船底压到海底，托着船的水就少一份，那一份重量落在海底上，摩擦拖住船。冲得越快上得越高，越难下来：
// 倒车、压帆拉得动就下来；小船的人跳下水去推；老式大船放锚艇、绞锚，几分钟以后才使得上劲；重的就一直搁着
public sealed partial class Motion
{
    void Ground(SeaShip s, float m, ref float v, ref float sd, SeaOut o)
    {
        var map = B.Map; ref var w = ref s.Way; ref var p = ref s.P; float draft = s.F.Draft; if (map.Max < -1.7f * draft - 4) { if (w.Aground) Off(s, o); return; }
        var (sh, ch) = MathF.SinCos(p.Dir); float z = .42f * s.H.L, bow = map.Y(p.X + sh * z, p.Z + ch * z), mid = map.Y(p.X, p.Z), aft = map.Y(p.X - sh * z, p.Z - ch * z);
        if (s.Under) { if (MathF.Max(bow, mid) > -s.Sub.Depth - s.H.Dr) { v *= .98f; if (bow > -s.Sub.Depth - s.H.Dr + 2) v = MathF.Min(v, .5f); } if (w.Aground) Off(s, o); return; }
        float sink = MathF.Tan(s.F.Trim) * z, over = MathF.Max(0, bow + draft + sink) + MathF.Max(0, mid + draft) + MathF.Max(0, aft + draft - sink); if (over > 0 && B.Env.Waves.Hs > .3f) { float up = .5f * B.WaterY(p.X, p.Z); over = MathF.Max(0, over - up * (over > 0 ? 1 : 0)); }
        if (over <= 0) { s.Support = MathF.Max(0, s.Support - H * .02f); if (w.Aground && s.Support <= 0) Off(s, o); return; }
        float sup = Math.Clamp(SeaC.Water * s.H.At(s.H.Area, draft) * over / 3 / MathF.Max(1, s.F.Mass), 0, 1), speed = MathF.Sqrt(v * v + sd * sd); s.Support = MathF.Max(sup, .01f);
        if (!w.Aground && (sup > .012f || speed < .5f)) { w.Aground = true; w.StuckAt = B.Tick; if (B.Tick - s.OffAt < 1200) goto same; ref var e = ref o.Say(EvT.Aground, s.A.O, s.Id, -1, -1, speed); e.Fac = s.Own; }
        same:                                                                                       // 蹭一下没停住的不算搁浅；刚脱浅两分钟里又碰上的算同一次，不再报
        // 往深处拉的力：坡把船往下滑，水手推船，绞锚
        float since = (B.Tick - w.StuckAt) * H; var deep = map.Deeper(p.X, p.Z); float pull = s.Hands * (draft < 1.7f ? 230 * M0.Ss(10, 25, since) : s.K.Radio ? 60 * M0.Ss(300, 900, since) : 420 * M0.Ss(180, 420, since)); if (draft >= 1.7f) pull = MathF.Min(pull, 4e5f); float slope = MathF.Abs(bow - aft) / (2 * z), a = (s.S == SState.Sinking ? 0 : pull / m) + G * sup * MathF.Min(.2f, slope);
        v += (deep.X * sh + deep.Y * ch) * a * H; sd += (deep.X * ch - deep.Y * sh) * a * H;
        // 摩擦：沙泥 .35，石头 .5。站住了就要先胜过它才动得了
        bool rock = slope > .065f; float f = G * sup * (rock ? .5f : .35f) * H, q = MathF.Sqrt(v * v + sd * sd); if (q <= f) v = sd = 0; else { v -= v / q * f; sd -= sd / q * f; } float t = f * 4 / s.H.L; w.Turn = MathF.Abs(w.Turn) <= t ? 0 : w.Turn - MathF.Sign(w.Turn) * t;
        // 石头底会把船底划开：磨掉的动能有一部分撕了船板
        if (rock && speed > 1) s.Grind += f / H * m * speed * H * .25f; if (s.Grind > 0 && B.Due(s.Id, SeaC.JudgeEvery)) { float hole = MathF.Min(.03f * s.H.L, s.Grind / s.Keel.Tough); if (hole > .02f) { var r = B.Rng(s.Id, Use.SeaRam); var at = new Vector3((r.F() - .5f) * s.H.B * .5f, -s.H.Dr * .95f, (v >= 0 ? 1 : -1) * r.R(.15f, .40f) * s.H.L); ref var h = ref o.Hurt(s.Id, HarmK.Hole, Weap.Sea, -1, s.Own, hole); h.P = at; h.V = new Vector3(0, 1, 0); h.Comp = (short)B.Sys.Hulls.CompAt(s.H, at with { X = 0 }); s.Grind = 0; } else if (speed < .3f) s.Grind = 0; }
    }
    void Off(SeaShip s, SeaOut o) { s.Way.Aground = false; s.Support = 0; bool again = B.Tick - s.OffAt < 1200; s.OffAt = B.Tick; if (again) return; ref var e = ref o.Say(EvT.Afloat, s.A.O, s.Id, -1, -1, MathF.Abs(s.Way.V)); e.Fac = s.Own; }
}
