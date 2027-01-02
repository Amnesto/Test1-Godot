using System;

namespace Era.Sim;

// 成列打仗的军队怎么用城墙：弓弩、火枪上墙守，刀矛架梯子往上攻
public sealed partial class Chief
{
    bool OnWall(Unit u) => House(u) is var h && h >= 0 && L.Top(h);
    // 附近有没有朝着敌人那面、没人占、站得下的一段墙。站住等的时候才用
    bool Man(Unit u)
    {
        var a = _a[u.Id]; if (u.Order.T == Ord.Garrison && u.Order.House >= 0 && u.Engaged <= 0) return true; if (_role == Role.Meet && _wait < T + 50) return false; if (_mode != Mode.Hold || _role == Role.Att || !(u.K.Range > 0) || u.Spent || u.Engaged > 0 || u.Charge || u.Order.T == Ord.Garrison || a.Cd > 0 || (_st + u.Id) % 8 != 0) return false; int b = -1; float bs = 78, foe = _seen ? _gap : 1e9f;
        foreach (var r in L.D.Runs) foreach (int h in r.H)
            {
                var H = L.D.Houses[h]; float d = D(u, H.X, H.Z), f = H.S * Fx + H.C * Fz; if (MathF.Abs(f) < .3f || d > bs || d > foe * .55f || Al(H.X, H.Z) - Al(u) > 55 || !Rooms.Livable(L, h)) continue; float s = d + (f < 0 ? 14 : 0) + MathF.Abs(La(H.X, H.Z) - La(a.Hx, a.Hz)) * .3f; if (s >= bs) continue;
                bool held = false; foreach (var e in E) if (House(e) is var q && q >= 0 && L.Same(q, h)) { held = true; break; } if (held || Walls.Man(B, u, h, Fx, Fz, 0, null) < u.N) continue; foreach (var m in Pals) if (m != u && m.Order.T == Ord.Garrison && m.Order.House >= 0 && L.Same(m.Order.House, h) && M0.Hyp(L.D.Houses[m.Order.House].X - H.X, L.D.Houses[m.Order.House].Z - H.Z) < 40) { held = true; break; } if (held) continue; bs = s; b = h;
            }
        if (b < 0) return false; var o = Order.Of(Ord.Garrison); o.House = b; o.X = L.D.Houses[b].X; o.Z = L.D.Houses[b].Z; o.Run = true; if (!Send(u, o)) { a.Cd = 30; return false; } a.Cd = 20; return true;
    }
    // 已经在墙上的：要往前推了、眼前又没人，就下墙跟上
    void Wall(Unit u)
    {
        var a = _a[u.Id]; if (_mode != Mode.Adv || _role == Role.Def || a.Cd > 0 || u.Engaged > 0 || u.Order.T == Ord.Move) return; if (See(u, true, out float d) != null && d < MathF.Max(70, u.K.Range * 1.1f)) return; a.J = Job.Line; a.Cd = 25; float z = Al(u) + 40, l = La(u); Go(u, Px(z, l), Pz(z, l), _fd, false);
    }
    // 敌人守在墙上：刀矛架梯子上，枪弩在射程里先压，压久了有刺刀的也上
    bool Scale(Unit u, bool mel, Unit v, float vd)
    {
        var a = _a[u.Id]; if (L.D.Runs.Length == 0 || u.Engaged > 0) return false; if (_mode == Mode.Hold && _role == Role.Def) return false; Unit e = null; float ed = mel ? 130 : MathF.Max(70, u.K.Range * .86f); foreach (var q in E) { if (q.Form != Form.Garrison || !Ok(q) || D(q, u) is var d && d >= ed || !OnWall(q)) continue; e = q; ed = D(q, u); } if (e == null) return false; if (v != null && vd < ed * .7f) return false;
        if (mel || !u.K.NoSq && a.St > 90 && u.Morale > 52) { if (a.Cd > 0) return u.Order.T == Ord.Attack; if (u.Morale < 40) return false; Hit(u, e); a.Cd = 60; a.St = 30; return true; }
        a.St++; if (u.Form == Form.Column) { Halt(u); Shape(u, Form.Line); u.Want = To(u, e); return true; } if (u.Order.T == Ord.Move) Halt(u); Shoot(u, e); return true;
    }
}
