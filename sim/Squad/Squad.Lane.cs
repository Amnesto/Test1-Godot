using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 开枪不伤自己人（并行，Act 里；挪步在 Men 里）。险不险由 Phys.Risk 算；让自己人挡住了依次想三个办法：换个打得着的人 → 往旁边挪几步 → 等一等
public sealed partial class SquadBrain
{
    // 数数用：扣扳机前让自己人挡住多少回、挡的人多远（5、15、40、80 米内、更远）、怎么解决的。只写自己班的
    public sealed class LaneStat { public int Held, Swap, Ask, Side, SideShot, SideOut, Cut, WaitN; public readonly int[] By = new int[5]; public float Len, BlockT, WaitT, SideWait; }
    public readonly LaneStat Lane = new(); Unit _shun; float _shunT; int _laneT, _laneN, _mgHeld; readonly List<int> _near = [];       // 老让自己人挡着的目标，这会儿先别打它；这一刻替几个人想过办法；掩体候选

    // 靶子露出来多高
    float Shows(int j) => M.Mnt[j] != Mount.Foot ? 1.8f : Dug(j) ? .35f : M.Sta[j] switch { Pose.Prone => .35f, Pose.Crouch => 1.05f, _ => 1.7f };
    // 一梭子还没打完，自己人走进来了：松开扳机
    bool Crossed(int i, Sol s)
    {
        if (s.Bn < 2 || (B.Tick + i) % 2 != 0 || _bp == null || s.G == null) return false; float a = MathF.Atan2(s.Bv.X, s.Bv.Z), d = M0.Hyp(s.Bto.X - M.X[i], s.Bto.Z - M.Z[i]); var w = s.G.W; var p = Muzzle(i, a, w.MuzzleF); if (!B.Phys.Risk(i, p, new(p.X + MathF.Sin(a) * d, s.Bto.Y, p.Z + MathF.Cos(a) * d), w, _bp[i - O], w.Sa * Kp.SaK).Bad) return false; Lane.Cut++; return true;
    }
    void Fired(int i, Sol s) { if (s.HeldT > 0) { if (s.Sided) Lane.SideWait += B.T - s.HeldT; Lane.WaitN++; Lane.WaitT += B.T - s.HeldT; s.HeldT = 0; } if (s.Sided) { s.Sided = false; Lane.SideShot++; } }
    // 架着的机枪：照着扫出去的每一颗来估；连着几回都让人挡着，换个目标
    bool Risky(WeaponDef w, Vector3 to, float d, Unit e)
    {
        Out1(w, to, out var p, out _); var f = B.Phys.Risk(_g0, p, to, w, MathF.Min(1, w.Pa * A.Kp.PaK * (Mg0 + d * Mg1)), w.Sa * A.Kp.SaK, A.J >= 0 ? Shows(A.J) : 1, .5f); if (!f.Bad) { _mgHeld = 0; return false; }
        Count(f); Lane.BlockT += .3f; if (e != null && ++_mgHeld > 3) { _shun = e; _shunT = B.T + 4; _mgHeld = 0; } return true;
    }
    void Count(in Phys.Fear f) { Lane.Held++; Lane.By[f.At < 5 ? 0 : f.At < 15 ? 1 : f.At < 40 ? 2 : f.At < 80 ? 3 : 4]++; }
    // 大半个班都让自己人挡着：换个目标（串行，每半秒）
    void Masked() { if (U.Tgt == null || _shun == U.Tgt && B.T < _shunT) return; int n = 0, k = 0; for (int j = 0; j < N0; j++) if (Up(O + j) && S[j].G != null) { if (B.T - S[j].HeldAt < .8f && S[j].HeldT > 0) n++; if (S[j].Exp) k++; } if (n > 2 && n * 2 >= k) { _shun = U.Tgt; _shunT = B.T + 3.5f; } }

    // 让自己人挡住了。how 同 Trigger
    void Held(int i, Sol s, int j, Vector3 to, float pa, in Phys.Fear f, int how, ref Rand r)
    {
        float t = B.T; if (s.HeldT <= 0 || t - s.HeldAt > 2) s.HeldT = t; s.HeldAt = t; Count(f); float wait = .25f + .2f * r.F(); M.Tm[i] = wait; Lane.BlockT += wait; if (how is 1 or 3) { M.Aim[i] = -1; return; } if (_laneT != B.Tick) { _laneT = B.Tick; _laneN = 0; } if (++_laneN > 2) return;      // 一个班一刻只替两个人想办法
        var w = s.G.W; float sa = s.G.T == Arms.Tube ? MathF.Max(.02f, w.Sa) : w.Sa * Kp.SaK; bool tube = s.G.T == Arms.Tube; if (!tube && s.Veh < 0) for (int q = 0; q < 3; q++)
            {
                int k = Pick(i, B.Units[M.Un[j]], w.Range, ref r); if (k < 0) break; if (k == j || how == 2 && !Ahead(i, s, k) || s.On && s.Slot >= 0 && !Cv.Bears(s.Slot, (M.X[k] - M.X[i]) / MathF.Max(1, Far(i, k)), (M.Z[k] - M.Z[i]) / MathF.Max(1, Far(i, k)))) continue; var at = Spot(k); if (B.Phys.Risk(i, Muzzle(i, MathF.Atan2(at.X - M.X[i], at.Z - M.Z[i]), w.MuzzleF), at, w, pa, sa, Shows(k)).Bad) continue;
                M.Aim[i] = k; M.Tm[i] = .1f; Lane.Swap++; return;
            }
        if (how == 2) { s.Dr = f.Side > 0 ? -1 : 1; s.DrT = t + .7f; return; }                          // 跑着的：顺势往旁边偏一点
        if (t > s.SideT && t - s.HeldT > .15f + .45f * M.Rnd[i] && (f.V < .8f || t - s.HeldT > 1.6f) && Aside(i, s, to, pa, sa, f.Side > 0 ? -1 : 1, Shows(j), !tube)) return; M.Aim[i] = -1;       // 挡着的人自己正走开，就等他过去
    }

    // ---- 往旁边挪几步再打 ----
    // 沿着和射线垂直的方向，先挑离挡路的人远的那边，1、2、3、4 米挨个看：站得住、看得见、不挡别人的枪、误伤的机会明显小了，就过去。占着掩体的只在同一道战壕、同一堵墙后头换位子
    bool Aside(int i, Sol s, Vector3 to, float pa, float sa, int away, float tall, bool rule4)
    {
        if (U.Pinned || U.Charge || _rush || s.Job >= 0 && Armed || M.In[i] >= 0 || s.Pass != 0 || s.Th != 0 || s.Want != -1 || M.Foe[i] >= 0 || Shifting(i)) return false; float x = M.X[i], z = M.Z[i], dx = to.X - x, dz = to.Z - z, d = M0.Hyp(dx, dz), t = B.T; if (d < 4) return false; Lane.Ask++; float px = dz / d, pz = -dx / d, eye = B.Sight.EyeY(i) - L.Y(x, z), dp = L.Deep(x, z), y0 = L.Y(x, z); var w = s.G.W; bool leave = false;
        if (s.On && s.Slot >= 0)
        {
            var c0 = Cv.S[s.Slot]; if (c0.K is CovK.Win or CovK.Post or CovK.Pill) return false; leave = c0.K is not (CovK.Step or CovK.Comm) && dp < .8f && U.Sup < 8 && t - U.LastHit > 8; Cv.Find(x, z, dx / d, dz / d, 8, 4.4f, _free, _near); foreach (int c in _near)
            {
                var q = Cv.S[c]; if (c == s.Slot || q.Owner >= 0 || q.K != c0.K || q.Ref != c0.Ref || Cv.From(c) != Cv.From(s.Slot)) continue; Cv.Pos(c, dx / d, dz / d, out float X, out float Z, out _, out _); float m = M0.Hyp(X - x, Z - z); if (m < .8f || m > 4.4f || MathF.Abs(L.Deep(X, Z) - dp) > .4f || B.Nav.Wall(x, z, X, Z) || !Cv.Bears(c, (to.X - X) / d, (to.Z - Z) / d) || !Good(i, X, Z, L.Y(X, Z) + eye, to, w, pa, sa, tall, rule4)) continue;
                bool taken = false; foreach (var o in S) taken |= o.Want == c; if (taken) continue; s.Want = c; s.SideT = t + 7 + 4 * M.Rnd[i]; s.Sided = true; Lane.Side++; Lane.Len += m; return true;
            }
            if (!leave) { s.SideT = t + 1.2f + M.Rnd[i]; return false; }                                                                                                // 没挨打的时候才肯从树后、弹坑里出来
        }
        float hx = s.On ? s.Hx : x, hz = s.On ? s.Hz : z; for (int k = 1; k <= 8; k++)
        {
            float o = ((k + 1) >> 1) * ((k & 1) == 1 ? away : -away), X = x + px * o, Z = z + pz * o; if (M0.Hyp(X - hx, Z - hz) > 4.3f || !B.Nav.Stand(X, Z) || B.Nav.Cost(NavC.Foot, X, Z) > 9 || B.Nav.Wall(x, z, X, Z) || L.Deep(X, Z) > .4f + dp || !leave && L.Deep(X, Z) < dp - .4f || MathF.Abs(L.Y(X, Z) - y0) > .9f + dp || !Good(i, X, Z, L.Y(X, Z) + eye, to, w, pa, sa, tall, rule4)) continue;
            if (leave) s.Want = -2; s.Sx = X; s.Sz = Z; s.Bto = to; s.Aside = true; s.SideEnd = t + MathF.Abs(o) / .9f + 1.4f; Lane.Side++; Lane.Len += MathF.Abs(o); return true;
        }
        s.SideT = t + 1.2f + M.Rnd[i]; return false;                                                 // 两边都不行，过一会儿再看
    }
    // 站到 (X,Z) 去打 to 行不行。y 是到那儿以后眼睛多高
    bool Good(int i, float X, float Z, float y, Vector3 to, WeaponDef w, float pa, float sa, float tall, bool rule4)
    {
        foreach (int j in B.Grid.Around(X, Z, 8)) { if (j == i || M.Alive[j] != 1) continue; float rx = X - M.Px[j], rz = Z - M.Pz[j], q = rx * rx + rz * rz; if (q < .9f) return false; if (q > 64 || B.Foe(U, B.Units[M.Un[j]])) continue; var (sn, cs) = MathF.SinCos(M.Pdir[j]); if (rx * sn + rz * cs > .3f && MathF.Abs(rx * cs - rz * sn) < .55f) return false; }                    // 有人站着，或者正挡在别人枪口前头
        for (int k = 0; k < N0; k++) { int j = O + k; var s = S[k]; if (j == i || !Up(j)) continue; if (s.Aside && M0.Hyp(s.Sx - X, s.Sz - Z) < 1.2f) return false; int e = M.Aim[j]; if (e < 0 || !s.Exp) continue; float ax = M.X[e] - M.X[j], az = M.Z[e] - M.Z[j], l = MathF.Max(1, M0.Hyp(ax, az)), rx = X - M.X[j], rz = Z - M.Z[j], f = (rx * ax + rz * az) / l; if (f > .3f && f < MathF.Min(l, 30) && MathF.Abs(rx * az - rz * ax) / l < .55f + .02f * f) return false; }
        float a = MathF.Atan2(to.X - X, to.Z - Z); return L.LosY(X, Z, y, to.X, to.Z, to.Y + .1f) && B.Phys.Risk(i, new(X + MathF.Sin(a) * w.MuzzleF, y - .12f, Z + MathF.Cos(a) * w.MuzzleF), to, w, pa, sa, tall, 1, rule4).Calm;
    }
    // Men 里：侧着身子挪过去，脸一直朝着目标；起身挪的蹲着走。轮到他往前冲、给压住了就不挪了
    bool Sidle(int i, Sol s, bool go)
    {
        float t = B.T, x = M.X[i], z = M.Z[i], dx = s.Sx - x, dz = s.Sz - z, d = M0.Hyp(dx, dz); bool ok = d < .12f; if (go || U.Pinned || t > s.SideEnd || M.Dk[i] > .2f || ok) { s.Aside = false; s.Sided = ok; s.SideT = t + (ok ? 5 + 4 * M.Rnd[i] : 3); if (ok) { if (s.On) { s.Gx = x; s.Gz = z; } M.Tm[i] = Math.Clamp(M.Tm[i], .1f, .35f); } else Lane.SideOut++; return false; }
        var p = Mode == 3 ? Pose.Prone : Mode == 2 || U.Low ? Pose.Crouch : Pose.Stand; Pos(i, p); M.Tm[i] -= DT; M.WalkT[i] = -1; if (Shifting(i)) { M.V[i] = 0; Act(i, Do.Ready); return true; }
        dx /= d; dz /= d; foreach (int j in B.Grid.Around(x, z, 1)) { if (j == i || M.Alive[j] != 1) continue; float rx = M.Px[j] - x, rz = M.Pz[j] - z; if (rx * rx + rz * rz < .64f && rx * dx + rz * dz > .15f) { s.SideEnd = 0; break; } }                      // 有人挡着路，算了
        float sp = p == Pose.Prone ? Crawl : 1.25f, st = MathF.Min(d, sp * DT), a = p == Pose.Stand || d < .4f ? MathF.Atan2(s.Bto.X - x, s.Bto.Z - z) : MathF.Atan2(dx, dz); M.X[i] = x + dx * st; M.Z[i] = z + dz * st; M.V[i] = sp; Face2(i, a, 6); M.Up[i] = 1; Act(i, Do.March); return true;
    }
    // 边跑边往旁边偏一点，让开前头的自己人
    void Drift(int i, Sol s, float x, float z, ref float ux, ref float uz) { var (sn, cs) = MathF.SinCos(M.WalkA[i]); float hx = ux + cs * s.Dr * .35f, hz = uz - sn * s.Dr * .35f, l = MathF.Max(.1f, M0.Hyp(hx, hz)); hx /= l; hz /= l; if (!B.Nav.Stand(x + hx, z + hz) || B.Nav.Cost(NavC.Foot, x + hx, z + hz) > 9) return; ux = hx; uz = hz; }
    // 换掩体要占位子，放到 Think 里办
    void Swaps() { for (int j = 0; j < N0; j++) { var s = S[j]; if (s.Want == -1) continue; int c = s.Want; s.Want = -1; if (c < 0) { Cv.Release(O + j); s.Slot = -1; continue; } if (!Up(O + j) || !s.On || s.Slot < 0 || U.Pinned || Cv.S[c].Dead || Cv.S[c].Owner >= 0) { s.Sided = false; Lane.SideOut++; continue; } Claim(O + j, c, MathF.Sin(Face), MathF.Cos(Face)); s.Ab = B.T; s.Best = 1e9f; s.Stk = 0; } }
}
