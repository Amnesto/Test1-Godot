using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 深弹、抛射炮、刺猬弹、火箭深弹、反潜导弹，和水雷。深弹要开到潜艇头顶上去扔；往前抛的一类隔着一段就能打。瞄的都是声呐报的位置，按落水、下沉要的时间算提前量
public sealed partial class SeaBelow
{
    struct Drop { public int N, Shot, Tgt, NextAt; public float X, Z, Set, Ex, Ez; }                       // 正在扔的一组：几枚、扔了几枚、打谁、下一枚什么时候；X Z 瞄着哪里，Set 定深；Ex Ez 这一组人为的误差
    Drop[] _drop; int[] _subs, _asTorp; float[] _layX, _layZ; Action<int> _mineDo; int[] _mw = new int[256];
    void ChargeStart()
    {
        _drop = new Drop[B.Mounts.Length]; _layX = new float[_n]; _layZ = new float[_n]; Array.Fill(_layX, 1e9f); _mineDo = Mine1; int m = 0; foreach (var s in B.Ships) if (s.T.Sub) m++; _subs = new int[m]; m = 0; foreach (var s in B.Ships) if (s.T.Sub) _subs[m++] = s.Id;
        _asTorp = new int[B.Db.Charges.Length]; for (int i = 0; i < _asTorp.Length; i++) _asTorp[i] = B.Db.Charges[i].Torp is string k ? B.Db.Torp[k].Id : -1;
    }

    void Hunt(SeaShip s, SeaOut o)
    {
        if (!s.Fights || s.Under) return; int me = s.Id; var ms = s.Mounts; float hands = s.Men.All > 0 ? M0.Clamp01(s.Hands / (s.Men.All * .6f)) : 1; bool due = B.Due(me, 3) && _subs.Length > 0 && s.Plan.Fire != FireP.Hold;
        for (int i = 0; i < ms.Length; i++)
        {
            ref readonly var g = ref s.H.Mounts[i]; if (g.Def < 0 || g.K is not (MountK.Charge or MountK.Hedgehog or MountK.Rocket)) continue; ref var m = ref ms[i]; ref var q = ref _drop[s.MO + i]; var d = B.Db.Charges[g.Def]; if (m.S != MState.Ok) { q.N = 0; continue; }
            if (q.N > 0) { if (g.K == MountK.Charge) Roll(s, o, g, ref m, ref q, d); else Lob(s, o, i, g, ref m, ref q, d); continue; }
            if (m.Left <= 0) { m.Load = 0; continue; } { var r = new Rand(B.Seed, m.Left, s.MO + i, Use.SeaCharge, 31); float e = Conn(s) * (g.K == MountK.Charge ? Blind : 1); q.Ex = r.Gauss() * e; q.Ez = r.Gauss() * e; } if (m.Load < 1) { m.Load = MathF.Min(1, m.Load + SeaC.DT / MathF.Max(g.K == MountK.Charge ? 24 : 2, d.Reload) * hands); if (m.Load < 1) continue; }
            if (!due) continue; if (g.K == MountK.Charge) Over(s, g, ref m, ref q, d); else Ahead(s, g, ref m, ref q, d);
        }
    }

    // 报读声呐、把舵、按秒表喊放，一环一环的误差合起来偏几米。美国作战研究组战时统计：刺猬弹一组的正中平均偏 41 码，扣掉声呐和潜艇拐弯的，剩下的就是它；从头顶上开过去扔的，最后一分钟听不见，全凭估，偏 90 到 100 码（同一批统计，海上机动的潜艇偏到 170 码），人为的那份再乘 Blind。有了火控计算机少一半多
    const float Blind = 2.6f;
    static float Conn(SeaShip s) => s.K.N.DropErr * (s.K.Computer ? 13 : 28) * (1.6f - Math.Clamp(s.K.Skill, .2f, 1)) / .85f;
    // 船艉滚下去、两舷抛出去的：算好沉到那么深要几秒，潜艇那时候到哪，开到那里前半组的地方开始扔
    void Over(SeaShip s, in MountDef g, ref Mnt m, ref Drop q, ChargeDef d)
    {
        float v = s.Way.V; if (v < 2.5f) return; var (fx, fz) = MathF.SinCos(s.P.Dir); float sx = s.P.X - fx * s.T.L * .5f, sz = s.P.Z - fz * s.T.L * .5f; int n = Math.Min(d.Salvo, m.Left); float half = v * d.Gap * ((n + Row(d) - 1) / Row(d) - 1) * .5f; foreach (int j in _subs)
        {
            var t = B.Ships[j]; if (!t.Here || !B.Foe(s, t) || !B.Sys.Sense.Knows(s, j, out var c) || !c.Sub || !B.Fresh(c, 90) || c.Err > 220) continue; float fall = .8f + c.Depth / d.Sink, wait = fall + half / v, px = c.X + MathF.Sin(c.Dir) * c.V * wait - sx + q.Ex, pz = c.Z + MathF.Cos(c.Dir) * c.V * wait - sz + q.Ez, u = px * fx + pz * fz, w = px * fz - pz * fx;
            if (u > half + v || u < -half - v || MathF.Abs(w) > 45 + d.Range * .4f + c.Err * .5f || c.Depth > d.MaxDepth * 1.6f || Ours(s, px + sx, pz + sz, 70)) continue; q = new Drop { N = n, Tgt = j, NextAt = B.Tick, Set = c.Depth }; return;
        }
    }
    bool Ours(SeaShip s, float x, float z, float r) { Span<int> id = stackalloc int[64]; int n = B.Near(x, z, r, id); for (int i = 0; i < n; i++) if (id[i] != s.Id && !B.Foe(s, B.Ships[id[i]]) && B.Ships[id[i]].Here) return true; return false; }
    static int Row(ChargeDef d) => d.Range > 0 ? 3 : 1;                                            // 一排几枚：有抛射炮的，船艉滚一枚、两舷各抛一枚；没有的只滚
    void Roll(SeaShip s, SeaOut o, in MountDef g, ref Mnt m, ref Drop q, ChargeDef d)
    {
        if (B.Tick < q.NextAt) return; for (int k = 0, n = Row(d); k < n && q.N > 0; k++)
        {
            var r = B.Rng(s.Id, Use.SeaCharge, 64 + q.Shot); float side = k == 0 ? 0 : k == 1 ? d.Range : -d.Range; var p = s.World(new Vector3(MathF.Sign(side) * s.T.B * .45f, g.P.Y, -s.T.L * .48f)); float up = side == 0 ? 0 : 8.5f, air = side == 0 ? 1 : (up + MathF.Sqrt(up * up + 2 * C.Grav * MathF.Max(.5f, p.Y))) / C.Grav, thrown = side / air * (1 + .06f * r.Gauss()); var v = new Vector3(s.A.X.X * thrown, up, s.A.X.Z * thrown) + s.Vel;
            float set = Set(q.Set + (d.Layer > 0 ? (q.Shot / Row(d) % 2 == 0 ? -.5f : .5f) * d.Layer : 0), p.X, p.Z, d); Put(s, o, g, ref m, ref q, d, p, v, set * (1 + .05f * r.Gauss()), false);
        }
        q.NextAt = B.Tick + Math.Max(1, (int)(d.Gap * SeaC.HZ + .5f));
    }
    // 定深：不超过引信能定的，也不能比海图上的水还深（定深了沉到海底水压不够，不响）；最浅九米，再浅的水里就别指望它响
    float Set(float want, float x, float z, ChargeDef d) => MathF.Max(9, MathF.Min(MathF.Min(want, d.MaxDepth), B.Map.Depth(x, z) * .88f - 1));
    void Put(SeaShip s, SeaOut o, in MountDef g, ref Mnt m, ref Drop q, ChargeDef d, Vector3 p, Vector3 v, float set, bool cruise)
    {
        o.Charge.Add(new Charge { P = p, V = v, Def = g.Def, Fac = s.Own, Ship = s.Id, Tgt = q.Tgt, Set = set, Contact = d.Contact, Cruise = cruise, To = new Vector3(q.X, 0, q.Z) }); if (q.Shot == 0) { ref var e = ref o.Go(EvT.ChargeGo, PoolK.Charge, p, s.Id, d.Id, q.N); e.V = v; e.Fac = s.Own; }
        m.FiredAt = B.Tick; m.Load = 0; if (--m.Left <= 0 || ++q.Shot >= q.N) q.N = 0;
    }

    // 往前抛的：够得着、方向转得到、声呐这几秒正抓着它才打。带鱼雷的一次一枚，同一条潜艇天上水里有一枚就等着
    void Ahead(SeaShip s, in MountDef g, ref Mnt m, ref Drop q, ChargeDef d)
    {
        int best = -1; float bd = d.Range; bool torp = _asTorp[g.Def] >= 0; Vector2 to = default; float set = 0; foreach (int j in _subs)
        {
            var t = B.Ships[j]; if (!t.Here || !B.Foe(s, t) || !B.Sys.Sense.Knows(s, j, out var c) || !c.Sub || !B.Fresh(c, torp ? 20 : 6) || c.Err > (torp ? 700 : 30 + .05f * d.Range) || c.Depth > d.MaxDepth * 1.1f) continue; if (torp && Chased(B.TeamOf(s), j) > 0) continue;
            float wait = 5, x = 0, z = 0, r = 0; for (int k = 0; k < 4; k++) { x = c.X + MathF.Sin(c.Dir) * c.V * wait; z = c.Z + MathF.Cos(c.Dir) * c.V * wait; r = SeaM.Dist(s.P.X, s.P.Z, x, z); wait = Air(d, r) + (torp ? 0 : c.Depth / MathF.Max(1, d.Sink)); }
            if (r >= bd || r < d.Min || !Swing(s, g, x, z, out _) || Ours(s, x, z, torp ? 300 : 90)) continue; bd = r; best = j; to = new Vector2(x, z); set = c.Depth;
        }
        if (best < 0) { if (m.Yaw != g.Dir) { m.YawWant = g.Dir; m.Yaw = M0.To(m.Yaw, g.Dir, .3f * SeaC.DT); } return; } q = new Drop { N = Math.Min(torp ? 1 : d.Salvo, m.Left), Tgt = best, NextAt = B.Tick + 60, X = to.X, Z = to.Y, Set = set, Ex = q.Ex, Ez = q.Ez };
    }
    static bool Swing(SeaShip s, in MountDef g, float x, float z, out float yaw) { float br = s.Bearing(x, z), off = M0.Wrap(br - g.Dir); yaw = g.Dir + Math.Clamp(off, -g.Arc, g.Arc); return MathF.Abs(off) <= g.Arc + .1f; }
    const float High = 350, Tan = 1.19f;                                               // 带翼的一秒飞多远、多高；抛射的仰角五十度的正切
    static bool Winged(ChargeDef d) => d.V > 0 && d.Range > 12000;                                            // 火箭直接抛不到这么远：远的都是带翼的
    static float Air(ChargeDef d, float r) => Winged(d) ? r / d.V + 4 : MathF.Sqrt(2 * (r * Tan + 6) / C.Grav);
    void Lob(SeaShip s, SeaOut o, int at, in MountDef g, ref Mnt m, ref Drop q, ChargeDef d)
    {
        bool ok = Swing(s, g, q.X, q.Z, out float yaw); m.YawWant = yaw; m.Yaw = M0.To(m.Yaw, yaw, .6f * SeaC.DT); m.El = M0.To(m.El, .87f, .5f * SeaC.DT); if (q.Shot == 0) { if (B.Tick > q.NextAt || !ok) { q.N = 0; return; } if (MathF.Abs(M0.Wrap(m.Yaw - yaw)) > .04f) return; } else if (B.Tick < q.NextAt) return;   // 六秒还转不到就重新算
        if (q.Shot == 0 && B.Sys.Sense.Knows(s, q.Tgt, out var c) && c.Sub) { float wait = 5; for (int k = 0; k < 4; k++) { q.X = c.X + MathF.Sin(c.Dir) * c.V * wait; q.Z = c.Z + MathF.Cos(c.Dir) * c.V * wait; wait = Air(d, SeaM.Dist(s.P.X, s.P.Z, q.X, q.Z)) + (_asTorp[g.Def] >= 0 ? 0 : c.Depth / MathF.Max(1, d.Sink)); } q.X += q.Ex; q.Z += q.Ez; q.Set = c.Depth; }
        int n = Math.Max(1, (int)(SeaC.DT / MathF.Max(.02f, d.Gap) + .5f)); for (int k = 0; k < n && q.N > 0; k++)                                                                                                            // 一枚接一枚，隔不到一步的一步里打几枚
        {
            var r = B.Rng(s.Id, Use.SeaCharge, 128 + at * 64 + q.Shot); var p = s.World(g.P); float a = q.Shot * 2.39996f, ring = q.N < 2 ? 0 : d.Ring * (d.Contact ? .85f + .15f * r.F() : MathF.Sqrt((q.Shot + .5f) / q.N)), e = .006f * SeaM.Dist(p.X, p.Z, q.X, q.Z), x = q.X + MathF.Sin(a) * ring + e * r.Gauss(), z = q.Z + MathF.Cos(a) * ring + e * r.Gauss(), dx = x - p.X, dz = z - p.Z, far = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); bool wing = Winged(d); Vector3 v; if (wing) v = new Vector3(dx / far * 60, 70, dz / far * 60); else { float t = MathF.Sqrt(2 * (far * Tan + p.Y) / C.Grav), h = far / t; v = new Vector3(dx / far * h, h * Tan, dz / far * h); }
            float set = _asTorp[g.Def] >= 0 ? MathF.Max(20, q.Set) : Set(q.Set, x, z, d) * (1 + .04f * r.Gauss()); Put(s, o, g, ref m, ref q, d, p, v, set, wing);
        }
        q.NextAt = B.Tick + Math.Max(1, (int)(d.Gap * SeaC.HZ + .5f));
    }

    // ---- 天上和水里 ----
    void FlyCharges()
    {
        const float h = SeaC.DT; var L = B.Charges; for (int i = 0; i < L.N; i++)
        {
            ref var q = ref L.A[i]; if (q.Dead) continue; var d = B.Db.Charges[q.Def]; q.T += h; var p = q.P; if (!q.Wet)
            {
                if (q.Cruise) { float dx = q.To.X - q.P.X, dz = q.To.Z - q.P.Z, r = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)), v = MathF.Min(d.V, 60 + q.T * 60); q.V = new Vector3(dx / r * v, Math.Clamp((High - q.P.Y) * .3f, -30, 70), dz / r * v); q.P += q.V * h; if (r < v * h * 1.5f) { q.Cruise = false; q.V = new Vector3(0, -30, 0); } continue; }   // 飞到头顶上，弹翼甩掉，鱼雷打开降落伞往下掉
                if (d.Torp != null && q.V.Y < 0 && q.P.Y < 40 + 1.07f * MathF.Sqrt(q.V.X * q.V.X + q.V.Z * q.V.Z)) { q.V.X *= .9f; q.V.Z *= .9f; q.V.Y += (-30 - q.V.Y) * .1f; q.P += q.V * h; } else { q.V.Y -= C.Grav * h; q.P += (q.V + new Vector3(0, C.Grav * h * .5f, 0)) * h; }                                       // 带鱼雷的快落水时开伞，横着的速度也刹住
                 if (q.P.Y > B.WaterY(q.P.X, q.P.Z)) continue; if (B.Map.Depth(q.P.X, q.P.Z) <= 0) { q.Dead = true; continue; } if (_asTorp[q.Def] >= 0) { Release(ref q, _asTorp[q.Def]); q.Dead = true; continue; } q.Wet = true; q.V = new Vector3(q.V.X * .12f, -d.Sink, q.V.Z * .12f); continue;
            }
            q.V.X *= .85f; q.V.Z *= .85f; q.P += q.V * h; if (q.Contact)
            {
                int who = -1; float bt = 2; foreach (int j in _subs) { var o = B.Ships[j]; if (!o.Here) continue; float dx = o.P.X - q.P.X, dz = o.P.Z - q.P.Z; if (dx * dx + dz * dz > (o.H.Rad + 9) * (o.H.Rad + 9)) continue; if (B.Sys.Hulls.Ray(o, o.A0.Local(p), o.A.Local(q.P), out var x) && x.T < bt) { bt = x.T; who = j; } }
                if (who >= 0) { q.P = Vector3.Lerp(p, q.P, bt); Bang(ref q, d); } else if (B.Map.Depth(q.P.X, q.P.Z) < -q.P.Y) Bang(ref q, d); continue;                                                                       // 碰上才炸：没碰着的一直沉到海底才响
            }
            if (-q.P.Y >= q.Set) Bang(ref q, d); else if (B.Map.Depth(q.P.X, q.P.Z) < -q.P.Y) q.Dead = true;                                                                                                              // 定深比海底还深，水压不够，不响
        }
    }
    void Bang(ref Charge q, ChargeDef d) { q.Dead = true; ref var e = ref B.Main.Say(EvT.ChargeBlow, q.P, q.Ship, q.Id, d.Id, d.W, -q.P.Y); e.Fac = q.Fac; Blow(q.P, d.W, q.Ship, q.Fac, Weap.Charge); }
    void Release(ref Charge q, int def)   // 反潜导弹落水，里面的鱼雷自己开始找
    {
        var d = B.Db.Torps[def]; float dir = MathF.Atan2(q.V.X, q.V.Z); if (MathF.Abs(q.V.X) + MathF.Abs(q.V.Z) < .1f) dir = MathF.Atan2(q.P.X - B.Ships[q.Ship].P.X, q.P.Z - B.Ships[q.Ship].P.Z); var p = new Vector3(q.P.X, -2, q.P.Z); var v = new Vector3(0, -4, 0);
        B.Main.Torp.Add(new Torp { Made = true, Wet = true, P = p, V = v, Def = (short)def, Fac = q.Fac, Ship = q.Ship, Tgt = q.Tgt, Dir = dir, Want = dir, Speed = 4, Top = d.V, Max = d.Run, Depth = q.Set, Wake = d.Wake, Homing = d.Homing && B.Rng(q.Id, Use.SeaTorp, 5).P(MathF.Min(1, 1.7f * (B.Fac[q.Fac].Navy?.Homing ?? 0))), N = 1, LostAt = B.Tick - 100 }); ref var e = ref B.Main.Go(EvT.TorpGo, PoolK.Torp, p, q.Ship, def); e.V = v; e.Fac = q.Fac; if ((uint)q.Ship < _n) B.Ships[q.Ship].Tally.TorpGo++;
    }

    // ---- 水雷 ----
    void LayMine(SeaShip s, SeaOut o)
    {
        if (!s.Fights || s.T.Mine == null || MathF.Abs(s.Way.V) < 1) return; int me = s.Id; float x = s.P.X, z = s.P.Z, dx = x - _layX[me], dz = z - _layZ[me]; if (dx * dx + dz * dz < 60 * 60) return; var d = B.Db.Mine[s.T.Mine]; var p = s.World(new Vector3(0, 0, -s.T.L * .5f - 6)); float deep = B.Map.Depth(p.X, p.Z); if (deep < d.Depth + 2 || deep > 300) return;   // 太浅锚雷露出来，太深雷索不够长
        _layX[me] = x; _layZ[me] = z; s.MinesLeft--; p.Y = d.Bottom ? -deep : -d.Depth; o.Mine.Add(new Mine { P = p, Def = (short)d.Id, Fac = s.Own, Ship = me, Bad = !B.Rng(me, Use.SeaMine).P(d.Reli) }); ref var e = ref o.Go(EvT.MineLay, PoolK.Mine, p, me, d.Id, d.W); e.Fac = s.Own;
    }
    // 触角雷要船壳真碰上；磁性的只认铁船钢船；音响的只认开着机器的。后两种等船身走到正上方才响。布雷的人自己碰上也一样炸
    void Mine1(int i)
    {
        ref var q = ref B.Mines.A[i]; _mw[i] = -1; if (q.Dead) return; q.T += SeaC.DT; var d = B.Db.Mines[q.Def]; if (q.Bad || q.T < d.Arm) return; Span<int> id = stackalloc int[64]; int n = B.Near(q.P.X, q.P.Z, B.RadMax + d.Reach + 6, id); for (int k = 0; k < n; k++)
        {
            var o = B.Ships[id[k]]; if (!o.Here || _mw[i] >= 0 && _mw[i] < o.Id) continue; var a = o.A0.Local(q.P); var b = o.A.Local(q.P); if (MathF.Abs(b.Z) > o.T.L * .5f + 1 || b.Y > 0 && o.Under) continue; float half = o.H.HalfAt(b.Z, MathF.Max(-o.H.Dr, MathF.Min(b.Y, o.H.Fb)));
            if (d.Fuze <= 1) { if (b.Y > -o.H.Dr - .3f && b.Y < o.H.Fb && (MathF.Abs(b.X) < half + d.Reach || a.X * b.X < 0)) _mw[i] = o.Id; continue; }
            if (d.Fuze == 2 ? o.T.Hull is not (Hull0.Iron or Hull0.Steel) : o.Loud < .05f) continue; float ax = MathF.Max(0, MathF.Abs(b.X) - half), ay = MathF.Max(0, -o.H.Dr - b.Y); if (ax * ax + ay * ay < d.Reach * d.Reach && MathF.Abs(b.Z) < o.T.L * .3f) _mw[i] = o.Id;
        }
    }
    void FlyMines()
    {
        var L = B.Mines; int n = L.N; if (_mw.Length < n) _mw = new int[L.A.Length]; B.Par(n, _mineDo, 16); for (int i = 0; i < n; i++) { int w = _mw[i]; if (w < 0) continue; ref var q = ref L.A[i]; var d = B.Db.Mines[q.Def]; q.Dead = true; ref var e = ref B.Main.Say(EvT.MineBlow, q.P, w, q.Id, d.Id, d.W); e.Fac = q.Fac; Blow(q.P, d.W, q.Ship, q.Fac, Weap.Mine); }
    }
}
