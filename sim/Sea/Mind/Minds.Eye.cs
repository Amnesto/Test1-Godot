using System;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 舰长看局面：知道哪些敌船、挑谁打
public sealed partial class Minds
{
    // 最近的、最近的大船、要打的、最近的潜艇：编号、多远、报来的情况（位置按航向航速往前推过）；N 贴得很近的有几条
    [StructLayout(LayoutKind.Auto)] struct View { public int Near, Big, Tgt, Sub, N; public float ND, BD, TD, SD, Hunter; public Contact NC, BC, TC, SC; }

    // 报来的位置有点旧了：按当时的航向航速往前推，最多推一分钟
    void Push(ref Contact c) { float t = MathF.Min(60, (B.Tick - c.At) * DT); if (t > .5f) { c.X += MathF.Sin(c.Dir) * c.V * t; c.Z += MathF.Cos(c.Dir) * c.V * t; } }

    void Look(SeaShip s, out View e)
    {
        e = default; e.Near = e.Big = e.Tgt = e.Sub = -1; e.ND = e.BD = e.TD = e.SD = e.Hunter = 1e9f; ref var p = ref s.Plan; ref var m = ref s.M; int team = B.TeamOf(s); float dd = MathF.Max(120, m.Near), best = 1e9f, age = s.K.Radio ? 240 : 90, x = s.P.X, z = s.P.Z; var eye = B.Sys.Sense; bool wants = p.ByPlayer && m.Told is Act.Fight or Act.Board or Act.Ram or Act.Fire;
        bool sail = m.Trade == Trade.Sail, hit = m.Trade is Trade.Dd or Trade.Boat or Trade.Sub, row = m.Trade == Trade.Row; float wind = MathF.Atan2(-B.Wind.X, -B.Wind.Z); bool windy = s.T.Prop == Prop.Sail;
        for (int j = 0; j < _n; j++)
        {
            var q = B.Ships[j]; if (!q.Fights || B.TeamOf(q) == team) continue; bool named = wants && p.Tgt == j; if (!eye.Knows(s, j, out var c)) { if (!named || B.Of(team, j).Known == 0) continue; c = B.Of(team, j); }   // 自己还没得到消息，可命令里点了名：下命令的人知道它在哪，位置跟着命令一起来
            float old = (B.Tick - c.At) * DT; if (old > (named ? 900 : age)) continue; Push(ref c); float d = SeaM.Dist(x, z, c.X, c.Z); if (named) { e.Tgt = j; e.TD = d; e.TC = c; best = -1e9f; }
            if (c.Sub) { if (d < e.SD) { e.SD = d; e.Sub = j; e.SC = c; } continue; }
            if (d < e.ND) { e.ND = d; e.Near = j; e.NC = c; } bool small = q.T.Small || q.T.Dd; if (!small && d < e.BD) { e.BD = d; e.Big = j; e.BC = c; } if (d < 1.5f * dd) e.N++; if (q.M.Asw && d < e.Hunter) e.Hunter = d;
            if (s.Under && p.Tgt != j && small && !named && q.T.Disp < 900) continue; float w = q.M.Heft, on = (_on[team * _n + j] - (_tgt[s.Id] == j ? m.Heft : 0)) / w, v = d, to = SeaM.Head(x, z, c.X, c.Z); bool away = c.V > .55f * m.Quick && MathF.Abs(M0.Wrap(c.Dir - to)) < .7f;
            if (away && d > 1.5f * MathF.Max(s.K.EffRange, dd) && c.V > .9f * m.Quick) v += 3 * dd + d; else if (away && m.Powder) v += .7f * dd;
            if (sail) { v += MathF.Min(6, on) * (q.T.Decks > 1 ? 190 : 300) * s.K.N.Crowd; if (q.M.Job == Job.Light && !(m.Job == Job.Light)) v += 900; if (windy && MathF.Abs(M0.Wrap(to - wind)) < 1.22f) v += .8f * d; if (j == p.Tgt) v -= 260; }
            else
            {
                float r = w / m.Heft; v += .9f * dd * MathF.Max(0, on - .6f) * s.K.N.Crowd; if (r > 1.4f && !hit) v += .45f * dd * MathF.Min(1.5f, r - 1); if (small && !hit && !row) v += d < s.K.CloseIn ? -.3f * dd : 1.5f * dd; if (j == p.Tgt) v -= .25f * dd;
                if (row && q.M.Powder && q.H.L > 34 && c.V > 1.5f) v += 300; if (row && d < 500) v += 55 * Off(s, to); if (row && s.T.RamK > 0 && d < 500) { float open = MathF.Abs(M0.Wrap(to + C.PI - c.Dir)); v += open < .7f ? 100 : -60; if (q.Gun.Hooks > 0 || c.V < .8f) v -= 120; } if (row && (q.F.Sink > .3f || q.W.Fire > .3f)) v += 220; if (hit) { v += small ? .6f * d + 1500 : 0; if (r > 1) v -= MathF.Min(.25f * d, 90 * MathF.Sqrt(w)); if (c.V < 2) v -= .2f * d; }
            }
            if (q.S == SState.Prize) v += MathF.Max(500, 2 * dd); if (q.Str < .35f) v -= .2f * dd; if (v < best) { best = v; e.Tgt = j; e.TD = d; e.TC = c; }
        }
    }

    // 最近一次敌情：敌人的主力在哪一带。没见过就往敌人来的那边想
    void Where(SeaShip s, out float x, out float z)
    {
        ref var c = ref _c[s.Own]; if (c.SeenAt >= 0) { x = c.X; z = c.Z; return; } var f = B.Fac[s.Own]; float best = 1e9f; x = z = 0; foreach (var q in B.Fac) { if (q.Team == f.Team || q.Out) continue; float d = SeaM.Dist(f.HomeX, f.HomeZ, q.HomeX, q.HomeZ); if (d < best) { best = d; x = q.HomeX * .4f; z = q.HomeZ * .4f; } }
    }
    float Off(SeaShip s, float dir) => MathF.Abs(M0.Wrap(dir - s.P.Dir));
    bool Upwind(SeaShip s, float dir) => s.T.Prop == Prop.Sail && MathF.Abs(M0.Wrap(dir - MathF.Atan2(-B.Wind.X, -B.Wind.Z))) < 1.25f;

    // ---- 角度：离得多远，船头和目标该夹多少 ----
    // 主力领头的：远了直奔过去，到了想打的距离横过来，太近就往外撇
    public static float LeadOff(float d, float dd) { float k = Math.Clamp((d - dd) / (1.1f * dd), -.8f, 1); return k > 0 ? 1.42f - 1.3f * k : 1.42f - .9f * k; }
    // 单打：b 是火力最足的舷角
    public static float Duel(float d, float dd, float b) => d > 2.4f * dd ? MathF.Min(b, .25f) : d > dd ? b * (1 - .55f * (d - dd) / (1.4f * dd)) : d > .6f * dd ? b : b + (MathF.Max(b, .72f * C.PI) - b) * Math.Clamp((.6f * dd - d) / (.4f * dd), 0, 1);
    // 拿哪一舷对着敌人：挑转得少的，别顶风，敌人在走就顺着它走；选定了守一阵。返回该朝的方向
    float Sided(SeaShip s, float to, float off, in Contact c, float weigh, float hold)
    {
        ref var m = ref s.M; if (m.Side == 0 || B.Tick >= m.SideTill) { float a = M0.Wrap(to - off), b = M0.Wrap(to + off), va = Off(s, a), vb = Off(s, b); if (Upwind(s, a)) va += 2; if (Upwind(s, b)) vb += 2; if (c.V > 1) { va += weigh * MathF.Abs(M0.Wrap(a - c.Dir)); vb += weigh * MathF.Abs(M0.Wrap(b - c.Dir)); } if (B.Map.Any || B.Map.Max > -2 * s.H.Dr) { float l = MathF.Max(300, 4 * s.H.L); if (B.Map.Depth(s.P.X + MathF.Sin(a) * l, s.P.Z + MathF.Cos(a) * l) < 1.5f * s.F.Draft + 1) va += 2; if (B.Map.Depth(s.P.X + MathF.Sin(b) * l, s.P.Z + MathF.Cos(b) * l) < 1.5f * s.F.Draft + 1) vb += 2; } m.Side = (sbyte)(va <= vb ? 1 : -1); m.SideTill = B.Tick + (int)(hold * SeaC.HZ); }
        return M0.Wrap(to - m.Side * off);
    }
    // 迎上去的方向：目标在走，瞄它前面
    static float Meet(float x, float z, in Contact c, float v) { float d = SeaM.Dist(x, z, c.X, c.Z), t = d / MathF.Max(1, v); for (int i = 0; i < 3; i++) t = SeaM.Dist(x, z, c.X + MathF.Sin(c.Dir) * c.V * t, c.Z + MathF.Cos(c.Dir) * c.V * t) / MathF.Max(1, v); t = MathF.Min(t, 900); return SeaM.Head(x, z, c.X + MathF.Sin(c.Dir) * c.V * t, c.Z + MathF.Cos(c.Dir) * c.V * t); }
}
