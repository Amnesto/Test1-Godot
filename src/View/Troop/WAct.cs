using System;
using Era.Sim;
using Godot;

namespace Era.View;

// 1914 年以后的人：没有队形，每个人按自己的姿势（站、蹲、趴）、手里的家伙和这一刻在干什么来挑动作
public sealed partial class TroopPart
{
    static readonly ArmView NoArm = new() { Key = "", D = new ArmDef { Key = "", T = "rif", R = 300 }, Fam = 'r', Rif = true };

    void StepWw(Uv u, int i, ref Mv m)
    {
        if (m.State == 2) return; var st = _B.St[i]; bool dead = _B.Alive[i] == 0; if (st == Do.Off || _B.Mnt[i] == Mount.Riding || dead && _B.DeadT[i] < 0) { m.On = false; m.Clip = -1; m.Yv = float.NaN; return; } if (dead && _B.DeadT[i] > _now) dead = false; if (!dead && !u.Shown || Above(i)) { m.On = false; m.Clip = -1; m.Ox = m.Oz = 0; m.Yv = float.NaN; return; }
        ArmFor(u, i, ref m); Speed(i, ref m, out float x, out float ys, out float z, out float d); float x0 = x, z0 = z; Pick p = default; p.F = -1; p.N = -1; ref var b = ref _B.U[u.I]; bool inside = _B.In[i] >= 0; int own = 0; float s = .955f + .085f * m.Rnd, lean = 0, hop = 0, age = 0; var a = m.Arm >= 0 ? _arms[m.Arm] : NoArm; bool prone = _B.Sta[i] == Pose.Prone;
        if (dead) { age = _now - _B.DeadT[i]; d += m.J2 * 1.3f * MathF.Min(1, age * 1.1f) + m.Od; x += m.Ox; z += m.Oz; DeadWw(u, i, ref m, ref p, age); Down(i, age, .95f, ref x, ref z, out hop, ref p, true); }
        else
        {
            if (_B.Stun[i] <= _now && u.Guns && b.GunN > 0 && b.State == UState.Ok) { if (Porter(u, i, ref m, ref p, x, z)) own = 3; else if (WCrew(u, i, ref m, ref p)) own = 1; else { p.N = -1; p.F = -1; p.W = 0; } } if (own != 3) m.At = 0;
            if (own != 3 && _B.Stun[i] <= _now && (own == 1 || m.Ox != 0 || m.Oz != 0)) // 炮手的站位跟模拟里的位子不完全一样：走过去，不瞬移
            {
                float wx = own == 1 ? p.Gx - x : 0, wz = own == 1 ? p.Gz - z : 0, ex = wx - m.Ox, ez = wz - m.Oz, q = Hyp(ex, ez), go = _snap || !m.On ? q : MathF.Min(q, _g * (own == 1 ? 1.4f : 2.4f)); if (q > .004f) { m.Ox += ex / q * go; m.Oz += ez / q * go; if (own == 1 && q > .16f) { Scoot(u, ref m, ref p, go); p.W = 0; p.Gd = MathF.Atan2(ex, ez); } } else if (own == 0) m.Ox = m.Oz = 0;
            }
            if (own != 0) { float tw = Wrap(Wrap(p.Gd - d) - m.Od); m.Od += _snap || !m.On ? tw : Cl(tw, -_g * 6, _g * 6); } else if (m.Od != 0) { m.Od *= MathF.Exp(-_g * 5); if (MathF.Abs(m.Od) < .01f) m.Od = 0; } d += m.Od; x += m.Ox; z += m.Oz; if (p.N < 0) ManWw(u, i, ref m, ref p, a);
            if (prone && m.Sp > .15f && m.Mud < 7 && Fr(_now * 3.1f + m.Rnd) < _g * .3f) m.Mud++; // 爬得越久身上越脏
        }
        Play(u.An, i, ref m, ref p); Turn(i, ref m, a, d, dead, p.W);
        // 脚下的高度：壕壁是直的，上下都要花点时间；屋里的人踩的是楼板、楼梯
        float dx = x - _eye.X, dz = z - _eye.Z, dy = ys - _eye.Y, dd = MathF.Sqrt(dx * dx + dy * dy + dz * dz); float y = ys; if (!inside && (dead || MathF.Abs(x - x0) + MathF.Abs(z - z0) > .02f) && dd < 400 * _k) y = dead ? _s.Ground.Y(x, z) : y + _s.Ground.Y(x, z) - _s.Ground.Y(x0, z0);
        float depth = !inside && _B.T <= 0 && _s.Land.TrenchId != null ? _s.Ground.Deep(x, z) : _B.Deep[i]; // 暂停布阵时第一刻还没写 Deep
        if (!inside && !dead && dd < 180 * _k && depth > .4f)
        {
            TrenchFeet(ref x, ref z, ref y);
            if (_g <= 0) m.Yv = y; // 暂停时也能把镜头从远处拉到壕内，不能沿用远景的插值高度
        }
        float yv = m.Yv; if (!(MathF.Abs(y - yv) < 3.6f) || _g <= 0) yv = float.IsNaN(yv) || MathF.Abs(y - yv) >= 3.6f ? y : yv; else { float q = y - yv; yv += inside ? Cl(q, -_g * 3.4f, _g * 3.0f) : Cl(q, -_g * 4.2f, _g * (q > .5f ? 2.0f : 3.4f)); if (MathF.Abs(q) < .02f) yv = y; } m.Yv = yv; y = yv + hop;
        if (!inside && hop <= 0 && dd < 90 * _k && (dead || depth < .4f)) { float h = dead || prone ? .8f : .45f; var (sn, cs) = MathF.SinCos(d); float f = _s.Ground.Y(x + sn * h, z + cs * h), r = _s.Ground.Y(x - sn * h, z - cs * h); lean = Cl((f - r) / (2 * h), -.6f, .6f); if (dead || prone) y = MathF.Max(y, (f + r) * .5f - .05f); }
        m.X = x; m.Y = y; m.Z = z; m.D = d; m.S = s; m.Lean = lean; Emit(u, i, ref m, dead); if (dead) Settle(u, i, ref m, age);
    }

    // 高度图把壕壁插值成坡，画出来却有垂直的板墙。照 House/Field 的壕底和两级踏板落脚，脚尖给板墙让一让。
    void TrenchFeet(ref float x, ref float z, ref float y)
    {
        var land = _s.Land; var ids = land.TrenchId; if (ids == null) return;
        int n = land.Radius / 2; int a = (int)((x + land.Radius) / 4), b = (int)((z + land.Radius) / 4), last = -1; Trench t = null; Polyline.Near hit = default;
        for (int j = b - 1; j <= b + 1; j++) for (int i = a - 1; i <= a + 1; i++)
        {
            if ((uint)i >= n || (uint)j >= n) continue; int k = ids[j * n + i]; if (k < 0 || k == last) continue; last = k;
            var l = land.Trenches[k]; var p = l.L.At(x, z); if (l.Dug < .5f || p.D > l.Hw || t != null && hit.D <= p.D) continue; t = l; hit = p;
        }
        if (t == null) return;
        var line = t.L; int seg = hit.I; float len = line.S[seg + 1] - line.S[seg]; if (len < .001f) return;
        float dx = (line.X[seg + 1] - line.X[seg]) / len, dz = (line.Z[seg + 1] - line.Z[seg]) / len;
        // Field 每 75 厘米装一截板。按这截的中点检查土桥与战后弹坑，浅壕也有完整的踏板。
        int count = Math.Max(1, (int)MathF.Round(len / .75f)); float s = (Math.Min(count - 1, (int)(hit.T * count)) + .5f) * len / count;
        float cx = line.X[seg] + s * dx, cz = line.Z[seg] + s * dz; var g = _s.Ground;
        foreach (var c in land.Causeways) { float u = cx - c.x, v = cz - c.z; if (MathF.Abs(u * c.dx + v * c.dz) < 9 && MathF.Abs(u * c.dz - v * c.dx) < 3.15f) return; }
        int dn = land.Detail;
        int cell = Math.Clamp((int)MathF.Round((cz + land.Radius) * 2), 0, dn - 1) * dn + Math.Clamp((int)MathF.Round((cx + land.Radius) * 2), 0, dn - 1);
        if (Math.Abs(g.Det[cell] - land.Det[cell]) > 22) return;
        float side = dx * t.To < 0 ? -1 : 1, nx = -dz * side, nz = dx * side, w = t.Hw, dep = t.K == "c" ? 1.8f : 1.95f;
        float h = MathF.Max(-dep + .055f, -dep * t.Dug), o = (x - cx) * nx + (z - cz) * nz;
        bool step = t.K != "c" && MathF.Abs(dx * t.To) > .45f;
        if (step && o > w - .66f) h = -.99f;
        else if (step && o < .50f - w) h = -1.09f;
        float shift = Cl(o, .31f - w, w - .35f) - o;
        x += nx * shift; z += nz * shift; y = g.Bare(x, z) + h;
    }

    void DeadWw(Uv u, int i, ref Mv m, ref Pick p, float age)
    {
        p.T = age; int f = _B.Fall[i]; var sta = _B.Sta[i]; if (sta == Pose.Prone) { p.N = Q.pdie; return; } if (sta == Pose.Crouch) { p.N = f == 1 ? Q.cdieB : Q.cdieF; return; } DeadPre(u, i, ref m, ref p, age);
    }

    // 边走边打：上半身单独转向目标，加上后坐，塞进骨骼行号的小数里（soldier.gdshaderinc 的 twist）
    void Turn(int i, ref Mv m, ArmView a, float d, bool dead, float gun)
    {
        bool on = !dead && _B.WalkT[i] >= 0 && Q.Twist[m.Clip]; float w = on ? Cl(Wrap(_B.WalkA[i] - d), -1.1f, 1.4f) : Cl(gun, -.6f, .6f), q = m.Tws; if (!on && w != 0) q += Cl(w - q, -_g * 8, _g * 8); else q += Cl((w - q) * MathF.Min(1, _g * 9), -_g * 4.5f, _g * 4.5f); if (!on && w == 0 && MathF.Abs(q) < .02f) q = 0; m.Tws = q; if (MathF.Abs(q) > .012f) m.F0 += Cl(q / 3.4f + .5f, .02f, .98f);
        float t = _now - _B.ShotT[i]; if (on && t >= 0 && t < 1.2f) { int j = Math.Min(a.Burst - 1, (int)(t / a.Gap)); float r = t - j * a.Gap, k = a.Kick * (r < .03f ? r / .03f : MathF.Exp(-(r - .03f) * (a.Burst > 1 ? 16 : 9))); if (k > .02f) m.Prev = MathF.Floor(m.Prev) + MathF.Min(k, .98f); }
    }

    void ManWw(Uv u, int i, ref Mv m, ref Pick p, ArmView a)
    {
        ref var b = ref _B.U[u.I]; var S = State(i, out float t0); var C = u.An; float age = MathF.Max(0, _now - t0), v = m.Sp, rn = m.Rnd; int cur = m.Clip; p.T = age; var sta = _B.Sta[i]; char fm = a.Fam; bool pi = fm == 'p', low = sta != Pose.Stand; int P(int s, int c, int l) => sta == Pose.Prone ? l : sta == Pose.Crouch ? c : s;
        if (Stunned(u, i, ref m, ref p)) return; if (S == Do.Throw) { p.T = .48f + age; p.N = low ? Q.cthrow : Q.throw_; return; } if (S == Do.Melee) { m.GunT = _now; ClashWw(u, i, ref m, ref p, a); return; }
        if (S == Do.Push && u.Guns) { p.N = Q.gpush; ref readonly var G = ref C.By[p.N]; m.Ph = Fr(m.Ph + _g * MathF.Min(v / MathF.Max(.1f, G.V), 1.55f) / MathF.Max(.1f, G.T)); p.F = m.Ph; return; } // 推炮：只有手搭在炮上的四个人
        // 卧倒、爬起
        float q = _now - _B.StT[i]; var was = _B.StP[i]; if (q >= 0) { if (q < .86f && sta == Pose.Prone && was != Pose.Prone) { p.T = q + .09f; p.N = Q.down; return; } if (q < .74f && low == false && was == Pose.Prone || q < .74f && sta == Pose.Crouch && was == Pose.Prone) { p.T = q * (low ? 1 : 1.35f); p.N = Q.up; return; } }
        if (pi && (S is Do.Aim or Do.Fire || S is Do.Ready or Do.Reload && u.TgtD < 80 || _B.WalkT[i] >= 0 || _now - _B.ShotT[i] is >= 0 and < .8f)) m.GunT = _now; bool free = pi && !Drawn(ref m); bool wf = _B.WalkT[i] >= 0 && sta == Pose.Stand && S is Do.Run or Do.March && b.State == UState.Ok; if (wf && v <= .22f) { p.N = pi ? Q.saim : fm == 'h' ? Q.haim : Q.aim; return; }
        if (v > .22f)
        {
            int n; bool H(int c) => cur == c; if (_rig == null && u.Guns && (u.K.Mg || u.K.Mo) && (i == u.Crew[0] || i == u.Crew[1]) && b.State == UState.Ok && b.GunN > 0 && !_B.Guns[b.GunO].Set) n = Q.carry;
            else if (sta == Pose.Prone) n = Q.crawl; else if (sta == Pose.Crouch) n = pi && !free ? Q.scrun : free ? v > 1.75f + (H(Q.cwN) ? .15f : -.15f) ? Q.fcr : Q.cwN : v > 1.75f + (H(Q.cwalk) ? .15f : -.15f) ? Q.crun : Q.cwalk; else if (b.State == UState.Rout) n = v > 2 ? Q.flee : free ? Q.fwk : Q.walk;
            else if (wf) n = pi ? v > 2.3f + (H(Q.swaim) ? .15f : 0) - (H(Q.sraim) ? .15f : 0) ? Q.sraim : Q.swaim : v > 3.15f + (H(Q.jhip) ? .15f : 0) - (H(Q.rhip) ? .15f : 0) ? Q.rhip : v > 1.95f + (H(Q.waim) || H(Q.whip) ? .15f : 0) - (H(Q.jhip) ? .15f : 0) ? Q.jhip : fm == 'h' || a.Lmg || a.Rif && Fr(rn * 37) < .7f && a.D.R > 300 ? Q.whip : Q.waim; // 端着枪边走边打：短的抵肩，长的夹在腋下
            else if (b.Charge && v > 2.7f && fm == 'r') n = Q.charge; else { n = v > 3.05f + (H(Q.jog) || H(Q.fjg) ? .15f : 0) - (H(Q.run) || H(Q.frn) ? .15f : 0) ? Q.run : v > 1.95f + (H(Q.walk) || H(Q.fwk) ? .15f : 0) - (H(Q.jog) || H(Q.fjg) ? .15f : 0) ? Q.jog : Q.walk; if (free) n = n == Q.walk ? Q.fwk : n == Q.jog ? Q.fjg : Q.frn; else if (pi) n = n == Q.walk ? Q.swalk : Q.srun; }
            // 面朝敌人横着、倒着挪几步
            if (sta == Pose.Stand && !wf && v < 1.35f && b.State == UState.Ok) { float rel = Wrap(MathF.Atan2(m.Vx, m.Vz) - _B.Dir[i]), ar = MathF.Abs(rel); int sd = ar < 1 ? -1 : ar > 2.4f ? Q.back[0] : rel > 0 ? Q.sideL[0] : Q.sideR[0]; if (sd >= 0 && C.Has(sd)) n = !free ? sd : sd == Q.back[0] ? Q.fbk : sd == Q.sideL[0] ? Q.fsL : Q.fsR; }
            if (!C.Has(n)) n = Q.walk; ref readonly var K = ref C.By[n]; m.Ph = Fr(m.Ph + _g * Cl(v / MathF.Max(.1f, K.V), .4f, 1.55f) / K.T); p.F = m.Ph; p.N = n; return;
        }
        // 开火：枪栓拉完才换别的动作
        float ft = _now - _B.ShotT[i]; if (ft >= 0 && S != Do.Reload)
        {
            if (a.Rg || MathF.Abs(m.RgT - _B.ShotT[i]) < .15f && !a.Atl) { if (ft < .86f) { p.T = 1.38f + ft; p.N = Q.rgren; return; } } else if (fm == 'h') { if (ft < (a.Flm ? 1.15f : .5f)) { p.N = low ? Q.hkauto : Q.hauto; return; } } else if (pi) { if (ft < .8f) { p.T = ft; p.N = low ? Q.kfire : Q.sfire; return; } }
            else if (a.Auto) { if (ft < MathF.Max(.42f, a.Burst * a.Gap)) { p.N = P(Q.auto, Q.cauto, Q.pauto); return; } } else if (ft < (a.Gar || a.Atl ? .5f : 1.35f)) { p.T = ft; p.N = P(Q.fire, Q.cfire, Q.pfire); return; }
        }
        if (u.Cheer && rn < .8f && !low) { if (pi) { p.T = Fr(_now / 2.6f + rn * 5) * 2.6f; p.N = Q.fwv; } else p.N = Q.cheer; return; } float wv = _now - m.WaveT; if (wv >= 0 && wv < 1.8f && !low) { p.T = wv; p.N = pi ? Q.fwv : Q.wave; return; }
        if (u.Gen && i < u.O + 2 && !b.Danger && (free || !pi)) { float k = (_now + rn * 60) / 8, z = MathF.Floor(k), h = Fr(z * .618f + rn * 7); if (h < .42f) { p.N = low ? Q.cbino : Q.bino; return; } if (h < .55f && !low && (k - z) * 8 < 1.8f) { p.T = (k - z) * 8; p.N = pi ? Q.fwv : Q.wave; return; } } // 军官：举望远镜看，朝人挥手
        switch (S)
        {
            case Do.Aim or Do.Fire or Do.Ready when !free: if (a.Rg && u.TgtD > 45) { p.T = 1.36f; p.N = Q.rgren; return; } p.N = pi ? low ? Q.kaim : Q.saim : fm == 'h' ? low ? Q.hkaim : Q.haim : P(Q.aim, Q.caim, Q.paim); return;
            case Do.Reload when !free: { if (pi) { p.N = P(Q.fiS, Q.fiK, Q.pidle); return; } if (fm == 'h') { p.N = low ? Q.hkaim : Q.haim; return; } float T = age + MathF.Max(0, _B.Tm[i]), per = T / MathF.Max(1, MathF.Round(T / 3.3f)); p.T = per > .01f ? age % per / per * 3.2f : 0; p.N = P(Q.reload, Q.creload, Q.preload); return; }
            case Do.Cheer when !low: if (pi) { p.T = Fr(_now / 2.6f + rn * 5) * 2.6f; p.N = Q.fwv; } else p.N = Q.cheer; return;
        }
        if ((_B.Dk[i] > 0 || b.Sup > 34) && _B.Up[i] == 0 && low && (!free || sta == Pose.Prone)) { p.N = sta == Pose.Prone ? Q.pduck : Q.cduck; return; } float od = _now - m.OvT; if (m.Ov == 1 && od >= 0 && od < .85f && !low && !pi) { p.T = od; p.N = Q.flinch; return; } if (m.Ov == 2 && od >= 0 && od < 1.35f && !low && !pi && C.Has(Q.duck)) { p.T = od; p.N = Q.duck; return; }
        if (sta == Pose.Prone) { p.N = free ? Q.fpr : Q.pidle; return; } if (sta == Pose.Crouch) { p.N = free ? Rest(u, i, ref m, true) : pi ? Q.fiK : Q.cidle; return; } if (_dtS > 0 && MathF.Abs(Wrap(_B.Dir[i] - _A.Dir[i])) / _dtS > .6f) { p.N = free ? Q.fwk : pi ? Q.swalk : Q.turn; return; }
        // 倒提姿势会把长枪管、两脚架或发射筒插进地面。重武器、喷火器和消声枪保持双手低持。
        p.N = free ? Rest(u, i, ref m, false) : pi ? Q.fiS : b.Danger || rn >= .34f || a.Lmg || a.Atl || a.Flm || a.D.Snd is "m4sd" or "m250sd" ? Q.idle : Q.idle2;
    }

    // 手枪这会儿在不在手里：瞄着、打着的时候在，用完三秒收起来
    bool Drawn(ref Mv m) => _now - m.GunT is >= 0 and < 3;

    // 手枪收着、没活干的人摆什么姿势。每个姿势 6 到 14 秒（挨打时短些），演完了才换；忽然挨打、站起蹲下马上换。挑的时候避开自己刚才那个和旁边几个人的
    int Rest(Uv u, int i, ref Mv m, bool low)
    {
        ref var b = ref _B.U[u.I]; byte s = (byte)(low && (b.Sup > 24 || _B.Dk[i] > 0) ? 4 : (low ? 2 : 0) + (b.Danger ? 1 : 0)); bool box = s < 4 && s != 1 && u.Guns && b.GunN > 0 && _rig != null && _rig.BoxMan(b.GunO) == i;
        if (m.Idl >= 0 && _now < m.IdE && m.IdE - _now < 15 && (m.IdS >= 2) == low && (s < 4 || m.IdS == 4) && (box || m.Idl != Q.fkB)) return m.Idl;
        var L = s switch { 0 => Q.RestS, 1 => Q.RestSD, 2 => Q.RestK, 3 => Q.RestKD, _ => Q.RestU }; int n = L.Length, h = (int)(R(i, 11) * n), c = L[h % n]; bool Near(int j, int q) => j >= u.O && j < u.O + u.N0 && _m[j].Idl == q;
        for (int k = 0; k < n; k++) { int q = L[(h + k) % n]; if (q == m.Idl || Near(i - 1, q) || Near(i + 1, q) || Near(i - 2, q) || Near(i + 2, q)) continue; c = q; break; }
        if (box && m.Idl != Q.fkB && R(i, 13) < .8f) c = Q.fkB; m.Idl = (short)c; m.IdS = s; m.IdE = _now + (s == 4 ? 4 + 5 * R(i, 12) : 6 + 8 * R(i, 12)); return c;
    }
    // 给弹药箱找人：这个人在不在原地闲着（没趴下、没在走、没在管枪），画在哪儿、朝哪边
    public bool Idler(int i, out float x, out float z, out float d) { x = z = d = 0; if (i < 0 || i >= _m.Length) return false; ref var m = ref _m[i]; x = m.X; z = m.Z; d = m.D; return m.On && m.State == 0 && _B.Alive[i] != 0 && m.Clip >= 0 && Array.IndexOf(Resting, m.Clip) >= 0; }
    static readonly int[] Resting = [Q.fkA, Q.fkM, Q.fkH, Q.fhM, Q.fkB, Q.fdk, Q.fdM, Q.fsq, Q.fqM, Q.fst, Q.fsM, Q.fbl];

    // 白刃：刺刀捅、枪托砸；拿手枪的顶着打；大刀抡过头顶往下劈
    void ClashWw(Uv u, int i, ref Mv m, ref Pick p, ArmView r)
    {
        Blow(i, ref m, out float a, out float w); if (r.Dao) { p.N = Q.throw_; if (m.Pend == 1 || a >= 0 && a < .62f) { p.T = 1.08f + MathF.Max(0, a) * 1.25f; return; } if (w < .62f) { p.T = MathF.Max(.46f, 1.08f - w); return; } p.N = Q.sidle; return; } if (r.Fam == 'p') { if (a >= 0 && a < .7f) { p.T = a; p.N = Q.sfire; } else p.N = Q.saim; return; }
        float h = Fr(m.Rnd * 13.7f + m.Blows * .618f); int n = r.Fam == 'h' || !r.Rif || h > .55f ? Q.butt : Q.thrust; float H = Q.Hit[n]; p.N = n; if (m.Pend == 1) { p.T = MathF.Max(0, H + a); return; } if (w < H) { p.T = MathF.Max(0, H - w); return; } if (Parrying(i, ref m)) { p.T = _now - m.ParT; p.N = h < .5f ? Q.parry : Q.parryB; return; } p.N = Q.guard;
    }

    // ---- 手里的枪 ----
    void Hold(Uv u, ref Mv m, in Inst q, float d, bool see, int ring, bool dead, int i)
    {
        var a = _arms[m.Arm]; bool far = d > 95 * _k; if (a.Flm && !far && _pack != null) { if (see) _pack.At(d < _h0 ? 0 : d < _l0 ? 1 : 2).Add() = q; if (ring < 2) _pack.Shade.Add() = q; }
        if (a.V == null || m.Clip >= 0 && Q.Bare[m.Clip] || dead && _now - _B.DeadT[i] > 150 && d > 90) return; if (a.Fam == 'p' && (far || !((dead ? _B.DeadT[i] : _now) - m.GunT is >= 0 and < 3))) return; if (see) { if (far) _lo.At(2).Add() = q; else a.V.At(d < _h0 * 1.06f ? 0 : d < _l0 ? 1 : 2).Add() = q; } if (ring < 2) a.V.Shade.Add() = q; else if (ring == 2 && !far) _lo.Shade.Add() = q;
        if (a.Rif && a.Bay != null && !far && d < _l0 * 3.4f) { ref var b = ref _B.U[u.I]; if (b.Charge || b.Engaged || m.Clip == Q.guard || m.Clip == Q.thrust) { if (see) a.Bay.At(d < _h0 ? 0 : 1).Add() = q; if (ring < 2) a.Bay.Shade.Add() = q; } }
    }
}
