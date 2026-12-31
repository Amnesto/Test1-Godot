using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 装填、转炮、抬炮、开火
public sealed partial class Gunnery
{
    const float TwinV = .77f;                                                                       // 膛里塞两颗弹，初速只剩这么多
    // 装一发要几秒（现在这几个炮手、累成这样、挨着打）
    float Slow(SeaShip s, SeaGun G, in Mnt m)
    {
        float f = m.Full > 0 ? M0.Clamp01((float)m.Crew / m.Full) : 1, hand = G.Black || G.Old ? 1 : G.Auto ? 0 : .35f, tired = 1 + (MathF.Max(1, s.K.N.Tire) - 1) * M0.Clamp01(s.Men.Tired) * hand, shut = f < .12f ? 0 : MathF.Pow(f, .7f / MathF.Max(.3f, s.K.N.Serve)); if (shut <= 0) return 1e9f;
        return G.Reload * s.K.N.Reload * tired * (1 + .25f * M0.Clamp01(s.Men.Stress)) * (m.Twin ? 1.25f : 1) / (Lit(s, G) * shut);
    }
    // 没电了还剩几成射速：弹药机、扬弹机停了，用人扛。老式炮不用电；五十七毫米以上的自动炮从供弹到转动全靠电，没电就是哑的，二十、四十毫米的手也摇得动
    static float Lit(SeaShip s, SeaGun G) => G.Black || G.Old || s.W.Power > .3f ? 1 : G.Auto && G.Cal >= 57 ? .02f : .55f;

    void Guns(SeaShip s, SeaOut o)
    {
        var g = s.Gun; var ms = s.Mounts; var H = s.H; int tick = B.Tick; const float dt = SeaC.DT; int nl = 0, nr = 0; float busy = 0; var up = s.A;
        for (int k = 0; k < g.Bats.Length; k++)
        {
            ref var b = ref g.Bats[k]; if (b.Shell < 0) continue; var G = B.Db.Guns[b.Gun]; if (b.SeeAt >= 0 && tick >= b.SeeAt) Spot(s, k); if (b.Tgt >= 0 && (tick - b.SolvedAt >= (b.D < 1500 ? 10 : 20) || !b.Good && tick - b.SolvedAt >= 10)) Solve(s, k);
            bool aim = b.Tgt >= 0 && b.Good, fire = aim && !b.Blocked && s.Plan.Fire != FireP.Hold && b.Cover < .93f; float age = (tick - b.SolvedAt) * dt; var to = b.To + b.V * age; var ax = b.Ax; SeaShip t = b.Tgt >= 0 ? B.Ships[b.Tgt] : null; float shut = b.Port ? Shut(s, b) : 0; int ready = 0, can = 0;
            for (int q = b.At; q < b.At + b.N; q++)
            {
                int i = g.List[q]; ref var m = ref ms[i]; if (m.S != MState.Ok || m.Duty != 0 || H.Mounts[i].Mate < 0 && ms[i - 1].S != MState.Ok) { g.Due[i] = -1; continue; } ref readonly var d = ref H.Mounts[i]; if (m.Load < 1 && m.Left > 0) { float slow = Slow(s, G, m); m.Load = MathF.Min(1, m.Load + dt / slow); if (m.Load < 1) busy += m.Full; } if (b.Port && aim && m.Load < .95f && m.Tgt == b.Tgt) { if (d.Can(m.YawWant)) can++; g.Due[i] = -1; continue; }
                if (!aim) { if (m.Tgt >= 0 || MathF.Abs(m.Yaw - d.Dir) > .001f) { m.Tgt = -1; m.YawWant = d.Dir; m.ElWant = d.Rest; m.Yaw = M0.To(m.Yaw, d.Dir, G.Turn * dt); m.El = M0.To(m.El, d.Rest, G.Elev * dt); } g.Due[i] = -1; continue; }
                // 三百米以内每门炮瞄目标身上离自己最近的那一段，排炮不会全挤在正中间；远了看过去只有那么一点大，都瞄船中间
                var p0 = up.World(d.P); float along = b.Near != 0 ? 0 : Math.Clamp(Vector3.Dot(p0 - up.O, ax), -.3f * t.H.L, .3f * t.H.L) * M0.Clamp01(1.5f - b.D / 600); var at = to + ax * along; if (m.Rig && t.H.Masts.Length > 0) at.Y = .45f * t.H.Top; float dx = at.X - p0.X, dz = at.Z - p0.Z, D = MathF.Sqrt(dx * dx + dz * dz), sup = b.Lob ? b.Sup : b.Sup * D / b.D; if (!b.Lob && (m.Ammo != b.Loaded || m.Twin)) sup *= Drop(b, m, D);
                float yw = MathF.Atan2(dx, dz) + b.Side1, el = MathF.Atan2(at.Y - p0.Y, D) + sup; var (se, ce) = MathF.SinCos(el); var (sy, cy) = MathF.SinCos(yw); var dir = up.UnRot(new Vector3(sy * ce, se, cy * ce)); m.YawWant = MathF.Atan2(dir.X, dir.Z); m.ElWant = MathF.Asin(Math.Clamp(dir.Y, -1, 1)); float off = M0.Wrap(m.YawWant - d.Dir); bool bears = d.Can(m.YawWant);
                // 同塔两管可各自装填、抬炮，水平转向只有一套。第一管没有目标时第二管也可以带着炮塔转。
                bool follow = d.Mate < 0 && ms[i - 1].Tgt >= 0;
                float yt = d.Dir + Math.Clamp(off, -d.Arc, d.Arc), room = d.Arc < 3.1f ? d.Dir + Math.Clamp(M0.Wrap(m.Yaw - d.Dir) + Math.Clamp(M0.Wrap(yt - d.Dir) - M0.Wrap(m.Yaw - d.Dir), -G.Turn * dt, G.Turn * dt), -d.Arc, d.Arc) : M0.To(m.Yaw, yt, G.Turn * dt); m.Yaw = M0.Wrap(room);
                if (d.Mate < 0)
                {
                    ref var first = ref ms[i - 1];
                    if (follow)
                    {
                        m.Yaw = first.Yaw;
                        bears &= first.Tgt == b.Tgt && MathF.Abs(M0.Wrap(m.YawWant - first.YawWant)) < .01f + b.Sig;
                        m.YawWant = first.YawWant;
                    }
                    else first.Yaw = m.Yaw;
                }
                float et = Math.Clamp(m.ElWant, d.ElMin, d.ElMax); m.El += Math.Clamp(et - m.El, -G.Elev * dt, G.Elev * dt); m.Tgt = b.Tgt; if (!bears || m.Left <= 0) { g.Due[i] = -1; continue; }
                can++; if (m.Load < 1) continue; if (MathF.Abs(M0.Wrap(m.Yaw - m.YawWant)) > .01f + b.Sig || MathF.Abs(m.ElWant - m.El) > .004f + b.Sig || shut > 0 && Closed(shut, i)) { if (g.Due[i] >= 0 && g.Due[i] <= tick) g.Due[i] = tick + 1 + (i * 29 + tick & 15); continue; } ready++;
            }
            if (!fire || can == 0) { b.WaitAt = -1; if (!aim) b.Held = true; continue; } if (ready > 0) Go(s, k, G, ready, can, ref nl, ref nr, o);
        }
        if (nl > 0) Wide(s, 1, nl, g.WideL, o); if (nr > 0) Wide(s, -1, nr, g.WideR, o); g.Work = g.GunNeed > 0 ? M0.Clamp01(busy / g.GunNeed) : 0; Puff(s, o);
    }
    // 换了弹种或者装了两颗，弹道更弯：下坠按飞行时间的平方比
    float Drop(in Battery b, in Mnt m, float D)
    {
        var a = B.Db.AmmoOf(Flies(m.Ammo)); var n = B.Db.AmmoOf(m.Ammo); float v = n.V0 * (m.Twin ? TwinV : 1); B.Sys.Shots.At(a, v, D, out _, out _, out float t); B.Sys.Shots.At(B.Db.AmmoOf(b.Loaded), b.V0, D, out _, out _, out float t0); return t0 > .01f && t > 0 ? Math.Clamp(t * t / (t0 * t0), .3f, 4) : 1;
    }
    short Flies(short ammo) { int i = ammo - SeaC.AmmoBase; return i >= 0 && i < _pellet.Length && _pellet[i] >= 0 ? _pellet[i] : ammo; }
    // 最低一层炮门关着几成：浪要灌进来就得关（损伤那一组算 Shut）。上面几层照打
    float Shut(SeaShip s, in Battery b) => s.H.Mounts[s.Gun.List[b.At]].PortY < s.Dmg.PortY + .9f ? s.Dmg.Shut : 0;
    bool Closed(float shut, int i) => shut > .05f && (i * 37 & 63) < shut * 64;

    // 装好了的炮什么时候放。第一轮等大家都装好，从先对上的那一头起一门接一门放过去；指挥仪管的炮塔一齐放，校射时一半一半放；别的装好就放
    void Go(SeaShip s, int k, SeaGun G, int ready, int can, ref int nl, ref int nr, SeaOut o)
    {
        var g = s.Gun; ref var b = ref g.Bats[k]; var ms = s.Mounts; var H = s.H; int tick = B.Tick; if (b.Auto) { if (B.Due(s.Id + k, 10)) Stream(s, k, G, o); return; }
        bool roll = b.Port && b.N > 3; var r = B.Rng(s.Id, Use.SeaShot, k); if (b.Aim1)
        {
            bool half = b.Falls < 3 && can >= 4; int need = half ? (can + 1) / 2 : can; bool join = b.Falls < 6; float wait = Slow(s, G, ms[g.List[b.At]]) * (half ? .2f : join ? 1.05f : .55f); if (b.WaitAt < 0) b.WaitAt = tick; if (ready < need && (tick - b.WaitAt) * SeaC.DT < MathF.Min(!half && join ? 45 : 25, wait)) return; if (half && b.SeeAt >= 0 && tick - b.LastAt < b.Tof * 10 && b.Falls < 2) return;                   // 头两次等看见水柱再放。刚校准的几轮（join）多等一等，把错开的两半炮塔凑到一起，以后就一直齐放
            int n = 0; float cy = r.Gauss() * b.Sig * .75f, ce = r.Gauss() * b.SigE * .75f; for (int q = b.At; q < b.At + b.N && n < need; q++) { int i = g.List[q]; if (!Ready(ref ms[i], H.Mounts[i], b)) continue; Shoot(s, i, ref b, G, cy, ce, .66f, r.F() * .15f, o); n++; } b.WaitAt = -1; if (n > 0) After1(ref b); return;
        }
        if (roll && b.Held)
        {
            if (b.WaitAt < 0) b.WaitAt = tick; if (ready < can * .8f && tick - b.WaitAt < 200) return; b.Held = false; float span = r.R(40, 70); bool fore = Vector3.Dot(s.A.Z, b.To - s.A.O) > 0; for (int q = b.At; q < b.At + b.N; q++) { int i = g.List[q]; float z = H.Mounts[i].P.Z / H.L + .5f; g.Due[i] = tick + (int)(span * (fore ? 1 - z : z)) + r.I(4); }      // 从先对上敌人的那一头往后滚
        }
        else b.Held = false;
        for (int q = b.At; q < b.At + b.N; q++)
        {
            int i = g.List[q]; ref var m = ref ms[i]; if (!Ready(ref m, H.Mounts[i], b)) continue; if (b.Port && Closed(Shut(s, b), i)) continue; if (g.Due[i] < 0) { g.Due[i] = tick + (int)(r.F() * MathF.Min(40, G.Reload * (b.Port ? .8f : .25f))); } if (g.Due[i] > tick) continue;
            short shell = m.Ammo; Shoot(s, i, ref b, G, 0, 0, 1, r.F() * SeaC.DT, o); g.Due[i] = -1; After1(ref b); if (b.Port) { if (H.Mounts[i].Side > 0) { g.WideL = nl++ == 0 || g.WideL == shell ? shell : (short)-1; } else g.WideR = nr++ == 0 || g.WideR == shell ? shell : (short)-1; }
        }
    }
    bool Ready(ref Mnt m, in MountDef d, in Battery b) => m.S == MState.Ok && m.Duty == 0 && m.Crew * 8 >= m.Full && m.Load >= 1 && m.Left > 0 && m.Tgt == b.Tgt && d.Can(m.YawWant) && MathF.Abs(M0.Wrap(m.Yaw - m.YawWant)) <= .01f + b.Sig && MathF.Abs(m.ElWant - m.El) <= .004f + b.Sig;
    void After1(ref Battery b) { b.LastAt = B.Tick; if (b.SeeAt < 0) b.SeeAt = B.Tick + (int)(b.Tof * 10) + 15; }

    // 放一座炮。cy ce 是这一次齐射共同的偏差，own 自己再偏几成。船在摇，转得慢的炮老差一点跟不上；炮手是等准星正好扫过目标那一下才放，所以弹从要瞄的方向出去，早一点晚一点的误差算在 Rolls 里
    void Shoot(SeaShip s, int i, ref Battery b, SeaGun G, float cy, float ce, float own, float wait, SeaOut o)
    {
        ref var m = ref s.Mounts[i]; ref readonly var d = ref s.H.Mounts[i]; var r = B.Rng(s.Id * 256 + i, Use.SeaShot, 5000); var a = B.Db.AmmoOf(m.Ammo); short fly = Flies(m.Ammo); bool grape = fly != m.Ammo; int balls = grape ? (int)MathF.Max(2, B.Db.BurstOf(a.Burst).BallN) : 1, copies = m.Twin ? 2 : 1; float roll = Rolls(s, 1), sd = own * b.Sig, se0 = own * b.SigE, v0 = b.Lob ? b.V0 : a.V0 * (m.Twin ? TwinV : 1), cone = grape ? B.Db.BurstOf(a.Burst).Cone : 0; Vector3 mouth = default, shown = default;
        for (int k = 0; k < m.Barrels && m.Left > 0; k++)
        {
            m.Left--; s.Tally.Shots++; float late = wait + k * (G.Black || G.Old ? .25f : .12f); var p = s.A.World(s.H.Muzzle(i, m.Yaw, m.El, k)); mouth += p;
            for (int c = 0; c < copies; c++)
            {
                float yaw = m.YawWant + cy + r.Gauss() * sd + r.Gauss() * G.Disp * (m.Twin ? 1.8f : 1), el = m.ElWant + ce + r.Gauss() * se0 + r.Gauss() * G.Disp * (m.Twin ? 1.8f : 1) + r.Gauss() * roll, v = v0 * (1 + r.Gauss() * G.V0Err); var (se, cs) = MathF.SinCos(el); var (sy, cy2) = MathF.SinCos(yaw); var w = s.A.Rot(new Vector3(sy * cs, se, cy2 * cs)) * v; shown = w;
                o.Shot.Add(new SeaShot { P = p, P0 = p, V = w + s.Vel, Ammo = fly, Mount = (short)i, Fac = s.Own, Arm = G.Old ? Weap.Ballista : Weap.Gun, Ship = s.Id, Tgt = b.Tgt, Plane = -1, N = balls, Spread = cone, Wait = late });
            }
        }
        m.Load = 0; m.FiredAt = s.FiredAt = B.Tick; float kg = a.M * m.Barrels * (m.Twin ? 1.5f : 1); if (G.Black) { float side = MathF.Sin(m.Yaw); mouth /= m.Barrels; if (side >= 0) { s.Gun.PuffL += kg * .33f; s.Gun.PuffPL += mouth * kg * .33f; } else { s.Gun.PuffR += kg * .33f; s.Gun.PuffPR += mouth * kg * .33f; } } else mouth /= m.Barrels;
        if (d.K != MountK.Port) { ref var ev = ref o.Say(EvT.Gun, mouth, s.Id, i, m.Ammo, m.Barrels); ev.V = shown; ev.Fac = s.Own; } if (MathF.Sin(m.Yaw) >= 0) s.Gun.HotL = B.Tick; else s.Gun.HotR = B.Tick;
        Ram(s, i, ref m, b);
    }

    // 自动炮：一秒算一束
    void Stream(SeaShip s, int k, SeaGun G, SeaOut o)
    {
        var g = s.Gun; ref var b = ref g.Bats[k]; var ms = s.Mounts; int n = 0, one = -1; var r = B.Rng(s.Id, Use.SeaShot, k + 512); for (int q = b.At; q < b.At + b.N; q++) { int i = g.List[q]; ref var m = ref ms[i]; if (!Ready(ref m, s.H.Mounts[i], b)) continue; int c = Math.Min(m.Left, (int)(m.Barrels * G.Rpm / 60 * .35f * Lit(s, G) * (m.Full > 0 ? M0.Clamp01((float)m.Crew / m.Full) : 1) + r.F())); if (c == 0) continue; m.Left -= c; m.FiredAt = s.FiredAt = B.Tick; n += c; one = one < 0 || r.P(.3f) ? i : one; }                       // 打一阵停一阵，换弹匣
        if (n == 0) return; s.Tally.Shots += n; ref var f = ref ms[one]; var p = s.A.World(s.H.Muzzle(one, f.Yaw, f.El, 0)); var (se, ce) = MathF.SinCos(f.El + r.Gauss() * b.SigE * .7f); var (sy, cy) = MathF.SinCos(f.Yaw + r.Gauss() * b.Sig); var w = s.A.Rot(new Vector3(sy * ce, se, cy * ce)) * B.Db.AmmoOf(b.Shell).V0;
        o.Shot.Add(new SeaShot { P = p, P0 = p, V = w + s.Vel, Ammo = b.Shell, Mount = (short)one, Fac = s.Own, Arm = Weap.Gun, Ship = s.Id, Tgt = b.Tgt, Plane = -1, N = n, Spread = Hyp(Hyp(G.Disp, b.SigE * .7f), Rolls(s, 1)), Wait = r.F() * SeaC.DT }); After1(ref b); ref var ev = ref o.Say(EvT.Gun, p, s.Id, one, b.Shell, n); ev.V = w; ev.Fac = s.Own;
    }

    // 一舷的炮这一步放了几门：一条事件。shell：都是同一种弹就写哪一种，混着放是 −1
    void Wide(SeaShip s, int side, int n, short shell, SeaOut o) { ref var e = ref o.Say(EvT.Broadside, s.World(new Vector3(side * s.H.B * .5f, s.H.Fb * .6f, 0)), s.Id, side, shell, n); e.Fac = s.Own; }

    // 黑火药的烟：攒着，几秒吐一团。一千克黑火药炸完留下半千克多的烟尘，在无风的甲板边上摊成一团几米到几十米的白雾
    void Puff(SeaShip s, SeaOut o) { var g = s.Gun; if (g.PuffL > 0) Out1(ref g.PuffL, ref g.PuffPL, ref g.PuffAtL); if (g.PuffR > 0) Out1(ref g.PuffR, ref g.PuffPR, ref g.PuffAtR);
        void Out1(ref float kg, ref Vector3 sum, ref int at) { if (B.Tick - at > 300) at = B.Tick - 55; if (B.Tick - at < 70 + B.Ships.Length) return; var p = sum / kg; float r = Math.Clamp(5.5f * MathF.Cbrt(kg), 5, 45); o.Cloud.Add(new Cloud { P = new Vector3(p.X, p.Y + 1, p.Z), V = s.Vel * .5f, R = r, H = r * .55f, Den = MathF.Min(.85f, .3f + .05f * MathF.Sqrt(kg)), Life = 45, Fac = s.Own, K = 1, Ship = s.Id }); kg = 0; sum = default; at = B.Tick; } }
}
