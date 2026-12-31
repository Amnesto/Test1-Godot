using System;
using System.Collections.Generic;

namespace Era.Sim;

// 水平高低。难度只改这里和 _lag（多久才反应过来）、Dull（顾不过来）、_err（看走眼多少），不改任何伤害和兵力。
// 高手：盯着对面薄的一翼收窄正面压过去；几支队伍一起打快撑不住的；白刃先掂量再上；打残的撤下来喘口气；挑路的时候算算要挨多少。
// 新手：各走各的，不留预备队，看不出该不该拼刺刀，掩体挑得马虎
public sealed partial class Chief
{
    static readonly string AB = Environment.GetEnvironmentVariable("AB") ?? ""; static bool X(char c) => !AB.Contains(c); bool Hard => _k > 1.2f; bool Easy => _k < .8f; float _ob, _obT = -99;
    // 新手顾不过来：一支队伍有时好几秒没人管
    bool Dull(Unit u) { if (!Easy) return false; var a = _a[u.Id]; if (a.Deaf > 0) { a.Deaf--; return true; } if (u.Engaged > 0 || R01() > .08f) return false; a.Deaf = 4 + (int)(R01() * 9); return true; }
    void Green() { if (Easy) foreach (var u in M) { var a = _a[u.Id]; a.Lane += (R01() - .5f) * 110; a.Late = R01() * 110; if (a.J == Job.Reserve && R01() < .6f) a.J = Job.Line; } }
    // 对面哪一翼薄，就往哪一翼偏。二十秒看一次，快碰上了就不再改
    void Oblique()
    {
        if (!Hard || !X('o') || _role == Role.Def || !_seen || _dash) { _ob = 0; return; } if (_t - _obT < 20 || _ob != 0 && _gap < 150) return; _obT = _t; float l = 0, r = 0; foreach (var e in E) if (e.Fac == _foe && Is(e, Q.Fight | Q.NoGar)) { float w = Lore.Worth(e), x = La(e) - _eL; if (x < -12) l += w; else if (x > 12) r += w; }
        if (l + r <= 0) return; float q = (r - l) / (l + r); if (MathF.Abs(q) < .1f && _ob != 0) return; float s = MathF.Abs(q) < .1f ? R01() < .5f ? -1 : 1 : q > 0 ? -1 : 1; _ob = s * Cl(.4f * _eW + 15, 30, 100);
    }
    // 白刃的把握：1 是势均力敌
    float Edge(Unit u, Unit e)
    {
        float fl = MathF.Abs(M0.Wrap(To(e, u) - e.Dir)), me = Lore.Might(u) * (.5f + .5f * M0.Clamp01(u.Morale / 70)) * (fl > 1.9f ? 1.4f : 1) * (1 + .5f * Math.Min(2, Claims(e, u))), it = Lore.Might(e) * (.5f + .5f * M0.Clamp01(e.Morale / 70)); if (u.Horse && Ok(e)) it *= e.Form == Form.Square ? 6 : fl < 1.1f && e.Pike ? 4 : fl < 1.1f && e.Spear ? 2 : 1; if (e.State == UState.Rout) it *= .3f; return me / MathF.Max(1, it);
    }
    // 高手的集火：射程里、正面这一带，挑打得动、快垮的、友邻也在打的
    void Focus(Unit u)
    {
        if (!Hard || !X('f') || u.Order.T != Ord.Hold && !(u.Order.T == Ord.Attack && !u.Charge) || (_st + u.Id) % 5 != 0 || !(u.K.Range > 0)) return; Unit b = null; float bs = 0; foreach (var c in u.Near)
        {
            if (c.D > u.K.Range * .72f) break; if (!c.L || !Is(c.E, Q.Fight | Q.NoGar) || MathF.Abs(M0.Wrap(To(u, c.E) - u.Dir)) > .75f) continue; int n = 0; foreach (var m in M) if (m != u && (m.Order.T == Ord.Attack ? m.Order.Target == c.E.Id : m.Tgt == c.E)) n++; float s = Lo.Rate(u, c.E, c.D) * (1 + (100 - c.E.Morale) * .012f + .3f * Math.Min(3, n)) * (u.Tgt == c.E ? 1.2f : 1); if (s > bs) { bs = s; b = c.E; }
        }
        if (b != null && b != u.Tgt) Shoot(u, b);
    }
    // 打残了、还没溃的：撤到后面喘口气。返回 true 表示这一拍归这里管
    bool Save(Unit u)
    {
        var a = _a[u.Id]; if (!Hard || !X('s') || u.Engaged > 0 || Late > 0) return false; if (a.Rest > 0) { a.Rest--; if (u.Morale > MathF.Min(60, u.MoraleMax * .7f)) a.Rest = 0; return a.Rest > 0; } if (u.Morale > (u.K.Modern ? 32 : 30) && u.N > u.N0 * .3f || u.N < u.N0 * .15f || _role == Role.Def && _pt != null && D(u, _pt.X, _pt.Z) < _pt.R + 15) return false;
        var e = Foe1(u, Q.Fight, out float d); if (e == null || d > 200 || d < 25 || e.Horse && d < 120) return false; float w = To(e, u), l = 100, x = u.X + MathF.Sin(w) * l, z = u.Z + MathF.Cos(w) * l; if (MathF.Abs(x) > B.Half - 40 || MathF.Abs(z) > B.Half - 40) return false; a.Rest = 40; if (u.K.Modern) { if (Next(u, x, z, 70, out float nx, out float nz, out int h)) Mv(u, nx, nz, h, true); } else Go(u, x, z, w + C.PI, true); return true;
    }
}