using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 引水：舰长说想往哪走、多快（Plan.Dir、Plan.Speed），这里改成走得通的（Helm）。每条船两秒一次：
// 帆船走不进风里就抢风、掉头时先看能不能顶风转过去；前面有岸、有浅水、有船就绕；跟队的补位置；搁浅、撞完人就倒车。
// 自己这会儿看得见的船按真位置躲（引水员就站在船头），队友报来的按报的位置躲，不知道在哪的敌船不躲
public sealed partial class Motion
{
    struct Ob
    {
        public int Mate; // 友舰编号，敌舰为 -1。并行引水只读友舰上一步的 Wish 和 WishV。
        public float X, Z, Vx, Vz, Dir, L, B, Turn, Till, Near, Give, Ease, Margin;
    }

    public override void Think(SeaShip s, SeaOut o)
    {
        if (!B.Due(s.Id, SeaC.CaptainEvery)) return; ref var h = ref s.Helm; ref readonly var p = ref s.Plan; h.Block = false; if (!s.Fights || s.T.Fixed || s.Hands < 2 && s.Men.All > 8) { h.Dir = s.P.Dir; h.Speed = 0; s.SailTo = 0; return; }
        var k = s.Keel; if (s.Way.Aground) { Unstick(s); return; } if (s.BackTill > B.Tick) { h.Dir = s.P.Dir; h.Speed = -.4f * MathF.Max(k.Vm, k.VSail); return; }
        if (B.Tick - s.OffAt < 900 && !s.Under && B.Map.Depth(s.P.X, s.P.Z) < 1.6f * s.F.Draft + 1) { var to = B.Map.Deeper(s.P.X, s.P.Z); float away = MathF.Atan2(to.X, to.Y); if (s.T.Prop == Prop.Sail) away = Course(s, away); h.Dir = away; h.Speed = .5f * MathF.Max(k.Vm, k.VSail); if (s.T.Prop == Prop.Sail) s.SailTo = .6f; return; }   // 刚脱浅：先往深水里走一段，别又顶回原来的地方
        float dir = p.Dir, v = p.Pace == SpeedP.Full && p.Speed > .05f ? 99 : p.Speed; if (p.Act == Act.Follow && p.Range > 0 && p.Mate >= 0 && p.Mate != s.Id && B.Ships[p.Mate].Fights && !p.HasGo) Wake(s, B.Ships[p.Mate], p.Range, out dir, out v);
        if (p.Pace == SpeedP.Stop) v = 0; else if (p.Pace == SpeedP.Battle) v = MathF.Min(v, .7f * MathF.Max(k.Vm, k.VSail)); if (k.Oar && !Hurry(s)) v = MathF.Min(v, k.Vm * .68f);                                       // 桨手不到要紧的时候不许拼命
        // 浪大了自己收油：再急也不能把船头砸坏，说能走多快（Top）和真走多快要一致
        if (s.Under && s.Sub.Snort) v = MathF.Min(v, 4.2f); dir = Bend(s, Rim(s, dir), v); if (s.T.Prop == Prop.Sail) dir = Course(s, dir); else if (!k.Oar && !p.HasGo && v > .05f) { float was = dir; dir = Room(s, dir, v, out bool tight); if (dir != was || tight) v = MathF.Min(v, (tight ? .4f : .6f) * k.Vm); } if (k.Vm > 0) v = MathF.Min(v, MathF.Max(k.Vm, k.VSail) * Sea(s, dir)); Steer(s, dir, v, out h.Dir, out h.Speed, out h.Block); Canvass(s, h.Speed, dir);
    }

    // 要不要拼命划：撞、靠帮、逃、躲，玩家要全速，或者敌人已经很近
    bool Hurry(SeaShip s) { ref readonly var p = ref s.Plan; if (p.Pace == SpeedP.Full || p.Act is Act.Ram or Act.Board or Act.Flee or Act.Dodge or Act.Fire) return s.Way.Puff > .02f; return p.Act == Act.Fight && p.Tgt >= 0 && B.Sys.Sense.Knows(s, p.Tgt, out var c) && SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z) < 9 * s.H.L && s.Way.Puff > .35f; }

    // 出了战场的七成二就慢慢往回拨。撤退的、玩家自己开的、司令给了去处的不管
    float Rim(SeaShip s, float dir) { ref readonly var p = ref s.Plan; if (p.ByPlayer || p.Act == Act.Flee || p.HasGo) return dir; float r = M0.Hyp(s.P.X, s.P.Z), k = M0.Ss(.72f * B.R, B.R, r); if (k <= 0) return dir; float back = MathF.Atan2(-s.P.X, -s.P.Z), a = M0.Wrap(back - dir); return MathF.Abs(a) < .9f ? dir : M0.Wrap(dir + a * k); }

    // 舰长只管说往那边去，照直走却要开上浅滩：问水道图怎么绕。有去处的不管（舰长已经照水道图走）；冲着敌人去的绕到敌人那里，别的绕到前面几分钟的地方。绕的方向差得太多（等于叫他回头）就不替他改，交给下面慢下来、停下来
    float Bend(SeaShip s, float dir, float v)
    {
        if (s.Under || v < .05f || s.Plan.HasGo || s.Roads is not { Open: false } r) return dir; ref readonly var p = ref s.Plan; float l = s.H.L, far = Math.Clamp(MathF.Min(v, Top(s, dir)) * 300, 8 * l, 6000), room = .3f * l + .5f * s.H.B, x = s.P.X, z = s.P.Z; if (r.Far(x, z) > far) return dir; var (sn, cs) = MathF.SinCos(dir); float bx = x + sn * far, bz = z + cs * far;
        if (!p.ByPlayer && p.Tgt >= 0 && B.Sys.Sense.Knows(s, p.Tgt, out var c)) { float d = SeaM.Dist(x, z, c.X, c.Z); if (d < far * 2 && MathF.Abs(M0.Wrap(SeaM.Head(x, z, c.X, c.Z) - dir)) < .35f) { bx = c.X; bz = c.Z; } }
        if (r.Clear(x, z, bx, bz, room) || !r.Path(x, z, bx, bz, room, out float to, out float left)) return dir; return MathF.Abs(M0.Wrap(to - dir)) > 2 || left > 4 * far + 10 * l ? dir : to;
    }

    // 帆船：走不进风里，就贴着风走，选定一舷，目标偏到另一侧三十几度才换舷
    float Course(SeaShip s, float dir)
    {
        float eye = Eye(), off = M0.Wrap(dir - eye), lim = MathF.Max(.7f, s.NoGo); if (s.Canvas < .6f) lim = MathF.Min(1.75f, lim + .5f * (.6f - s.Canvas) + .15f); if (s.Tack == 0) s.Tack = (sbyte)(M0.Wrap(s.P.Dir - eye) >= 0 ? 1 : -1); if (MathF.Abs(off) >= lim) s.Tack = (sbyte)(off >= 0 ? 1 : -1); else { if (off * s.Tack < -.6f) s.Tack = (sbyte)-s.Tack; dir = M0.Wrap(eye + s.Tack * lim); }
        float to = Lee(s, dir, eye, lim); if (to != dir) { dir = to; s.Tack = (sbyte)(M0.Wrap(to - eye) >= 0 ? 1 : -1); } return Round(s, dir, eye);
    }
    // 下风岸：帆船逆不了风，等到了滩边才想起来掉头，哪一舷都出不去。照这个方向连走带漂，前面留不下掉头的地方就趁早换一个走得开的，换了就守住一会儿，别跟着舰长的主意来回摆
    // 兜圈掉头要往下风让出两个转弯半径，下风没地方就不许兜。lim 是能走到离风口多近
    float Lee(SeaShip s, float dir, float eye, float lim)
    {
        if (s.Under || s.Roads is not { Open: false } r) return dir; float x = s.P.X, z = s.P.Z, l = s.H.L, go = MathF.Max(1, MathF.Abs(s.Way.V)), turn = TurnR(s, go), need = 2.4f * turn + 3 * l + 90 * go, far = r.Far(x, z); if (far > need) { s.LeeTill = 0; return dir; }
        float cur = M0.Wrap(s.P.Dir - eye), away = 2 * turn + 2 * l; bool stays = Stays(s, MathF.Abs(cur)), room = stays || Run(r, x, z, eye + C.PI, away) >= away, inside = far < .5f * l; if (inside) need = 8 * l;
        if (B.Tick < s.LeeTill && Fits(s.LeeDir) && MathF.Abs(M0.Wrap(s.LeeDir - eye)) >= lim - .05f && Drift(s.LeeDir) >= .6f * need) return s.LeeDir; if (Fits(dir) && Drift(dir) >= need) { s.LeeTill = 0; return dir; }
        float best = 1e9f, to = dir; for (int i = -1; i < 24; i++) { float a = i < 0 ? dir : M0.Wrap(eye + i * (C.TAU / 24)); if (i >= 0 && MathF.Abs(M0.Wrap(a - eye)) < lim) continue; float cost = (inside ? .3f : 1) * MathF.Abs(M0.Wrap(a - dir)) + .5f * MathF.Abs(M0.Wrap(a - s.P.Dir)) + (Fits(a) ? 0 : 5); if (cost >= best) continue; float run = Drift(a); if (run < need) cost += 3 + 5 * (need - run) / need; if (cost < best) { best = cost; to = a; } }
        if (to != dir) { s.LeeDir = to; s.LeeTill = B.Tick + 900; } return to;
        bool Fits(float a) => room || Up(a);
        float Drift(float a) { float down = M0.Wrap(eye + C.PI - a); float slip = a + MathF.Sign(down) * MathF.Min(MathF.Abs(down), .2f); if (inside) return Out(s, r, x, z, slip, need); float h = s.P.Dir, d = M0.Wrap(a - h); if (!Up(a)) d -= MathF.Sign(d) * C.TAU; float mx = x, mz = z; for (int i = 1; i <= 3; i++) { float q = h + d * i / 3, g = MathF.Sign(d) * turn; mx = x + g * (MathF.Cos(h) - MathF.Cos(q)); mz = z + g * (MathF.Sin(q) - MathF.Sin(h)); if (MathF.Abs(d) > .1f && r.Far(mx, mz) < .5f * l) return 0; } return Run(r, mx, mz, slip, need); }   // 从转完弯的地方量起；抢风走要往下风漂十来度
        bool Up(float a) { float q = M0.Wrap(a - eye); return stays || cur * q >= 0 || MathF.Abs(cur) + MathF.Abs(q) >= C.PI; }                              // 不用兜圈就转得过去
    }
    // 机器船一样要留余地：大船停也停不住、转也转不开。把转过去的那段弧真推演一遍，转完以后前面还得够再转一次。得改方向的时候也减速：狭窄水道里一队船一起急转，开全速就撞在一起。tight 哪边都不够宽：慢慢走
    float Room(SeaShip s, float dir, float v, out bool tight)
    {
        tight = false; if (s.Under || s.Roads is not { Open: false } r) return dir; var k = s.Keel; float l = s.H.L, now = MathF.Abs(s.Way.V), to = MathF.Max(1, MathF.Max(now, MathF.Min(v, k.Vm))), turn = TurnR(s, to), need = 1.3f * turn + l, far = r.Far(s.P.X, s.P.Z); if (far > 2.6f * turn + 2 * l + 25 * to) { s.LeeTill = 0; return dir; }
        bool inside = far < .3f * l; if (inside) need = 8 * l; float slow = (k.R(now) + .3f * MathF.Max(k.Push, k.R(k.VSail))) / (s.F.Mass * 1050), best = 1e9f, go = dir; Span<float> ts = stackalloc float[NT]; Span<Vector3> my = stackalloc Vector3[NT];
        if (B.Tick < s.LeeTill && Sweep(s, r, s.LeeDir, now, to, turn, slow, need, inside, ts, my) >= .7f * need) return s.LeeDir;
        for (int i = -1; i < 24; i++) { float a = i < 0 ? dir : M0.Wrap(dir + (i + 1) / 2 * (i % 2 == 0 ? .26f : -.26f)), cost = (inside ? .3f : 1) * MathF.Abs(M0.Wrap(a - dir)) + .4f * MathF.Abs(M0.Wrap(a - s.P.Dir)); if (cost >= best) continue; float run = Sweep(s, r, a, now, to, turn, slow, need, inside, ts, my); if (run < need) cost += 3 + 5 * (need - run) / need; else if (i < 0) { s.LeeTill = 0; return dir; } if (cost < best) { best = cost; go = a; } }
        tight = best > 3; if (go != dir) { s.LeeDir = go; s.LeeTill = B.Tick + 600; } return go;
    }
    // 转到 a 再直走，转完以后还走得了几米（最多 need）。转弯半路上就要擦滩的算负的
    float Sweep(SeaShip s, SeaRoads r, float a, float now, float to, float turn, float slow, float need, bool inside, Span<float> ts, Span<Vector3> my)
    {
        if (inside) return Out(s, r, s.P.X, s.P.Z, a, need); float d = M0.Wrap(a - s.P.Dir), bend = MathF.Abs(d) * turn + 30 * now, all = bend + need, hor = all / MathF.Max(.5f * (now + to), 1), gone = 0, edge = .5f * s.H.B + 5; for (int i = 0; i < NT; i++) ts[i] = hor * i / (NT - 1); Ahead(s, d, now, to, slow, ts, my, true);
        for (int i = 1; i < NT; i++) { float dx = my[i].X - my[i - 1].X, dz = my[i].Z - my[i - 1].Z, st = MathF.Sqrt(dx * dx + dz * dz); for (int j = 1; j <= 2; j++) if (r.Far(my[i - 1].X + dx * .5f * j, my[i - 1].Z + dz * .5f * j) < edge) return gone + st * .5f * (j - 1) - bend; gone += st; } return need;
    }
    // 已经在浅滩边上：朝 dir 走，越快走到宽处越好（返回 max 减去要走的米数），路上要擦底的不行
    float Out(SeaShip s, SeaRoads r, float x, float z, float dir, float max) { var (sn, cs) = MathF.SinCos(dir); float st = .5f * s.H.L, need = 1.15f * s.F.Draft + .3f; for (float go = st; go < max; go += st) { float px = x + sn * go, pz = z + cs * go; if (B.Map.Depth(px, pz) < need) return 0; if (r.Far(px, pz) > 1.2f * s.H.L) return max; if (go > .5f * max) return max - go; } return 0; }
    // 从 (x,z) 朝 dir 直走，几米以后碰到浅滩，最多看 max 米
    static float Run(SeaRoads r, float x, float z, float dir, float max) { var (sn, cs) = MathF.SinCos(dir); float go = 0; while (go < max) { float f = r.Far(x + sn * go, z + cs * go); if (f < 5) return go; go += MathF.Max(.9f * f, 12); } return max; }
    // 近路要让船头穿过风口：速度够就顶风掉头，不够就先往下风转，兜一圈（网页版一律兜）
    float Round(SeaShip s, float dir, float eye)
    {
        float cur = M0.Wrap(s.P.Dir - eye), to = M0.Wrap(dir - eye); bool cross = cur * to < 0 && MathF.Abs(cur) + MathF.Abs(to) < C.PI && MathF.Abs(M0.Wrap(dir - s.P.Dir)) > .25f; if (!cross) { s.Wear = 0; return dir; } sbyte up = (sbyte)(cur > 0 ? -1 : 1);
        if (s.Wear == 0) { bool can = MathF.Abs(cur) < .35f || Stays(s, MathF.Abs(cur)); s.Wear = can ? up : (sbyte)-up; s.WearTo = B.Tick; }
        else if (s.Wear == up && MathF.Abs(cur) > .3f && (B.Tick - s.WearTo) * H > 60 + s.H.L && MathF.Abs(s.Way.Turn) < .004f) s.Wear = (sbyte)-up;                 // 没转过去，停在风口里了：掉回来，改兜圈
        return s.Wear == up ? dir : M0.Wrap(s.P.Dir + s.Wear * 1.2f);
    }
    // 凭这股冲劲转不转得过风口：一路上水和背风的帆拖住的功，要比现在的动能小
    public bool CanTack(SeaShip s, float cur) => Stays(s, cur);
    bool Stays(SeaShip s, float cur) { var k = s.Keel; if (s.Canvas < .75f || s.W.Rudder < .6f || s.W.RudderJam) return false; float v = s.Way.V, u = Blow() + .6f * v, f = k.R(v) * .55f + .5f * Keel.Air * u * u * .22f * M0.Mix(.5f, .15f, k.Late) * k.Sails * s.Canvas * MathF.Max(.3f, s.Way.Sail) * Reef(s, u), way = k.Circle(v, s.TurnK) * (cur + .7f * s.NoGo); return .5f * s.F.Mass * 1000 * v * v > 1.6f * f * way; }

    // 跟在前船的航迹上，隔 gap 米（船头船尾之间）
    // 前船走过的航迹是一串点（自己在 Move 里记），从它船身往回数。先找自己在航迹上哪儿、偏了多远，再瞄着前面一段航迹走，所以前船拐弯，后面的船到了同一个地方才依次拐
    public void Wake(SeaShip s, SeaShip lead, float gap, out float dir, out float v)
    {
        float back = gap + (s.H.L + lead.H.L) * .5f, px = lead.P.X, pz = lead.P.Z, sum = 0, near = 1e9f, me = 0, tx = px, tz = pz; const int n = SeaShip.TrailLen; var T = lead.Trail; bool got = false;
        for (int i = 0; i < n; i++) { var q = T[(lead.TrailN - 1 - i) & n - 1]; float dx = q.X - px, dz = q.Y - pz, l = MathF.Sqrt(dx * dx + dz * dz); if (l > .01f) { float u = Math.Clamp(((s.P.X - px) * dx + (s.P.Z - pz) * dz) / (l * l), 0, 1), d = M0.Hyp(px + dx * u - s.P.X, pz + dz * u - s.P.Z); if (d < near) { near = d; me = sum + l * u; } if (!got && sum + l >= back) { float k = (back - sum) / l; tx = px + dx * k; tz = pz + dz * k; got = true; } } sum += l; px = q.X; pz = q.Y; if (sum > back + 6 * s.H.L && sum > me + 8 * s.H.L) break; }
        if (!got) { tx = px; tz = pz; } if (near > 3 * s.H.L || me > back + 5 * s.H.L) { Keep(s, lead, tx, tz, out dir, out v); return; }
        // 瞄着前面多远：船转得起来要走一段，朝一段弧的末端看过去又只看到一半的弯，合起来两倍
        var k0 = s.Keel; float late = (k0.Oar ? .62f : .9f) * k0.Lag * s.H.L + k0.RudMax / k0.RudRate * .5f * MathF.Abs(s.Way.V), aim = MathF.Max(0, me - 1.9f * late - .8f * near); sum = 0; px = lead.P.X; pz = lead.P.Z; float ax = px, az = pz; for (int i = 0; i < n && aim > 0; i++) { var q = T[(lead.TrailN - 1 - i) & n - 1]; float dx = q.X - px, dz = q.Y - pz, l = MathF.Sqrt(dx * dx + dz * dz); if (l > .01f && sum + l >= aim) { float k = (aim - sum) / l; ax = px + dx * k; az = pz + dz * k; break; } sum += l; px = ax = q.X; pz = az = q.Y; }
        float lv = MathF.Max(0, lead.Way.V); dir = me < .6f * s.H.L ? lead.P.Dir : MathF.Atan2(ax - s.P.X, az - s.P.Z); v = Math.Clamp(lv + (me - back) / (14 + .25f * s.H.L), 0, 99); if (lv < .1f && me - back < .25f * s.H.L) v = 0;
    }
    // 保持一个跟着 lead 一起走的位置 (x,z)。远了就抄近路赶过去，近了就看着前船的方向和快慢补。司令排横队、护航也能用它
    public void Keep(SeaShip s, SeaShip lead, float x, float z, out float dir, out float v)
    {
        float ld = lead.P.Dir, lv = MathF.Max(0, lead.Way.V), sn = MathF.Sin(ld), cs = MathF.Cos(ld), dx = x - s.P.X, dz = z - s.P.Z, d = M0.Hyp(dx, dz), top = Top(s, s.P.Dir), along = dx * sn + dz * cs, near = 5 * s.H.L;
        if (d > near) { float t = MathF.Min(300, d / MathF.Max(1, top)); dir = MathF.Atan2(dx + sn * lv * t * .7f, dz + cs * lv * t * .7f); v = 99; return; }
        float ahead = 2.2f * s.H.L + .6f * MathF.Abs(dx * cs - dz * sn); dir = lv < .3f && d < s.H.L ? ld : MathF.Atan2(dx + sn * ahead, dz + cs * ahead); if (along < 0 && MathF.Abs(M0.Wrap(dir - ld)) > 1.2f) dir = ld; v = Math.Clamp(lv + along / (14 + .25f * s.H.L), 0, 99); if (d < .25f * s.H.L && lv < .1f) v = 0;
    }

    // 搁浅了：哪头水深往哪头使劲
    void Unstick(SeaShip s) { ref var h = ref s.Helm; var d = B.Map.Deeper(s.P.X, s.P.Z); float to = MathF.Atan2(d.X, d.Y); bool fore = MathF.Abs(M0.Wrap(to - s.P.Dir)) < 1.35f; h.Dir = fore ? to : M0.Wrap(to + C.PI); h.Speed = (fore ? 1 : -1) * .9f * MathF.Max(s.Keel.Vm, s.Keel.VSail); h.Block = true; s.SailTo = s.T.Prop == Prop.Sail ? .6f : 0; s.BackTill = fore ? B.Tick : B.Tick + 150; }

    // 挂多少帆：满帆、战斗帆（上桅帆和艏帆）、剩几面稳住船。换一次要一两分钟，所以别来回改。桨船打仗收帆，除非划得比驶帆慢得多（火船上只有几个人，靠风吹过去）
    void Canvass(SeaShip s, float v, float dir)
    {
        var k = s.Keel; if (k.Sails <= 0) return; float to; if (s.T.Prop == Prop.Steam) { s.SailTo = s.W.Engine < .15f && v > .1f ? 1 : 0; return; }
        if (k.Oar) { float off = MathF.Abs(M0.Wrap(dir - Eye())); ref readonly var p = ref s.Plan; bool calm = k.VSail > 1.6f * k.Vm || p.Act is Act.Go or Act.Follow or Act.Loose or Act.Flee or Act.Hold && (p.Act == Act.Flee || p.Tgt < 0 || !B.Sys.Sense.Knows(s, p.Tgt, out var c) || SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z) > 900); to = calm && v > .5f && off > (s.SailTo > 0 ? 1.3f : 1.6f) ? 1 : 0; }
        else { float top = MathF.Max(.3f, Top(s, s.P.Dir)), r = v / top; to = v < .05f ? .25f : s.Plan.Pace == SpeedP.Battle ? .6f : s.Plan.Pace == SpeedP.Full || r > .82f ? 1 : r > .72f ? s.SailTo > .8f ? 1 : .6f : r > .35f ? .6f : .4f; }
        if (to != s.SailTo && (B.Tick - s.SailAt) * H > 25 | s.Plan.ByPlayer) { s.SailTo = to; s.SailAt = B.Tick; }
    }

    // ---- 绕开东西 ----
    // 十几个方向、三档快慢各推演一遍：把自己往后一两分钟（大船四分钟）走的弧线和别的船大概会走的路放在同一串时刻上，看哪一段靠得太近、哪一段水太浅
    static readonly float[] Fan = [0, -.18f, .18f, -.38f, .38f, -.62f, .62f, -.92f, .92f, -1.3f, 1.3f, -1.75f, 1.75f, -2.3f, 2.3f, 3.14f];
    const int NT = 11;                                                                              // 推演几个时刻，近的密、远的疏
    void Steer(SeaShip s, float want, float speed, out float dir, out float v, out bool block)
    {
        var k = s.Keel; dir = want; v = speed; block = false; float now = MathF.Abs(s.Way.V), go = MathF.Max(now, MathF.Min(MathF.Max(0, speed), 1.05f * MathF.Max(MathF.Max(k.Vm, k.VSail), k.VSub))); float hor = MathF.Min(240, 30 + 6 * k.L / MathF.Max(1, go)), look = MathF.Min(4200, go * hor * 1.8f + 2.2f * k.L + 60);
        Span<int> id = stackalloc int[SeaC.MaxShips]; Span<Ob> obs = stackalloc Ob[16]; int n = B.Near(s.P.X, s.P.Z, look, id), m = 0; bool company = false, grip = s.Plan.Act is Act.Ram or Act.Board; for (int i = 0; i < n; i++)
        {
            var q = B.Ships[id[i]]; if (q == s || !q.Here || q.F.Sink > .45f || grip && q.Id == s.Plan.Tgt || Tied(s.Id, q.Id)) continue; bool mate = B.TeamOf(q) == B.TeamOf(s); Contact c = default; bool sees = mate || B.Sys.Sense.Sees(s, q.Id); if (!sees && !(B.Sys.Sense.Knows(s, q.Id, out c) && B.Fresh(c, 10))) continue; if (MathF.Abs(q.Sub.Depth - s.Sub.Depth) > MathF.Max(q.H.Dr, s.H.Dr) + 4) continue;
            float px = sees ? q.P.X : c.X, pz = sees ? q.P.Z : c.Z, d = SeaM.Dist(s.P.X, s.P.Z, px, pz), close = (d - (k.L + q.H.L) * .5f) / (go + MathF.Abs(q.Way.V) + .1f); if (close > hor) continue; int at = m; if (m == obs.Length) { at = 0; for (int j = 1; j < m; j++) if (obs[j].Near > obs[at].Near) at = j; if (obs[at].Near <= close) continue; } else m++;
            // 跟队也要按相对位置和操纵能力分出谁先让。给动力舰留出下次下令之前还会逼近的距离。
            company |= mate; float side = M0.Wrap(SeaM.Head(s.P.X, s.P.Z, px, pz) - s.P.Dir);
            obs[at] = new Ob { X = px, Z = pz, Vx = sees ? q.Vel.X : MathF.Sin(c.Dir) * c.V, Vz = sees ? q.Vel.Z : MathF.Cos(c.Dir) * c.V, Dir = sees ? q.P.Dir : c.Dir, L = q.H.L, B = q.H.B + 2 * q.Keel.Reach, Mate = mate ? q.Id : -1,
                Margin = mate && s.T.Prop >= Prop.Steam ? SeaC.CaptainEvery * H * MathF.Max(0, ((s.Vel.X - q.Vel.X) * (px - s.P.X) + (s.Vel.Z - q.Vel.Z) * (pz - s.P.Z)) / MathF.Max(1, d)) : 0, Give = !mate ? 1 : Yield(s, q, side), Turn = sees ? q.Way.Turn : 0, Till = MathF.Min(35, .6f / MathF.Max(.004f, MathF.Abs(q.Way.Turn))), Near = close };
            if (mate && q.T.Prop < Prop.Steam) { float rest = M0.Wrap(q.Wish - q.P.Dir), rate = MathF.Max(MathF.Abs(q.Way.Turn), .7f * MathF.Abs(q.Way.V) / TurnR(q, q.Way.V)); obs[at].Ease = q.WishV < 90 ? Math.Clamp(q.WishV / MathF.Max(1, MathF.Abs(q.Way.V)), .2f, 1.6f) - 1 : 0; obs[at].Turn = MathF.Sign(rest) * rate; obs[at].Till = MathF.Abs(rest) < .04f || rate < .001f ? 0 : MathF.Min(90, MathF.Abs(rest) / rate); }   // 自己人打旗语、看得见他打的舵：知道他要转到哪个方向为止
        }
        bool shore = !s.Under && s.Roads is { Open: false } && s.Roads.Far(s.P.X, s.P.Z) < go * hor + 5 * k.L; if (m == 0 && !shore) return;
        Span<float> ts = stackalloc float[NT]; for (int i = 0; i < NT; i++) ts[i] = hor * MathF.Pow(i / (NT - 1f), 1.35f); Span<Vector3> his = stackalloc Vector3[m * NT], my = stackalloc Vector3[NT];
        for (int j = 0; j < m; j++)
        {
            var friend = obs[j].Mate < 0 ? null : B.Ships[obs[j].Mate];
            if (friend == null || friend.T.Prop < Prop.Steam || friend.Way.V < 0 || friend.T.Fixed || !friend.Fights)
            {
                for (int i = 0; i < NT; i++) his[j * NT + i] = Later(obs[j], ts[i]);
                continue;
            }
            var fk = friend.Keel;
            Powered(friend, friend.Wish, MathF.Min(friend.WishV, MathF.Max(fk.Vm, MathF.Max(fk.VSub, fk.VSail))), ts, his.Slice(j * NT, NT));
        }
        float slow = (k.R(now) + .3f * MathF.Max(k.Push, k.R(k.VSail))) / (s.F.Mass * 1050), had = s.Helm.Dir, best = 1e9f, eye = s.T.Prop == Prop.Sail ? Eye() : 0; for (int g = 0; g < 3; g++)
        {
            float vk = g == 0 ? 1 : g == 1 ? .45f : 0, vc = MathF.Max(speed, 0) * vk;
            // 友舰交会时，减速可能比绕行更合适。只有本档最小代价都不占优才跳过。
            if (g > 0 && ((company ? best <= (1 - vk) * .9f : best < .9f) || speed <= .05f)) break;
            for (int q = 0; q < Fan.Length + 4; q++)
            {
                float a = q < Fan.Length ? Fan[q] : M0.Wrap((q - Fan.Length) switch { 0 => s.P.Dir, 1 => s.P.Dir - .5f, 2 => s.P.Dir + .5f, _ => had } - want), c = M0.Wrap(want + a), turn = M0.Wrap(c - s.P.Dir), cost = MathF.Abs(a) * .55f + .10f * MathF.Abs(turn) + .24f * MathF.Abs(M0.Wrap(c - had)) + (a > 0 ? .12f : 0) + (1 - vk) * .9f; if (cost >= best) continue;                 // 正对着来的，两条船都往右让
                if (s.T.Prop == Prop.Sail && a != 0 && MathF.Abs(M0.Wrap(c - eye)) < s.NoGo * .93f) cost += 2.5f;
                if (company && s.T.Prop >= Prop.Steam && s.Way.V >= 0) Powered(s, c, vc, ts, my); else Ahead(s, turn, now, vc, slow, ts, my);
                cost += Danger(s, obs[..m], his, my, ts, hor); if (shore && cost < best) cost += Shoals(s, my, ts, hor);
                if (cost < best) { best = cost; dir = c; v = g == 0 ? speed : vc; } if (a == 0 && g == 0 && cost < .5f) return;
            }
        }
        block = best > 2.2f; if (block && v > 0) v = MathF.Min(v, .4f * go);
        // 有机器、有桨的：照这样走还是要上滩就停；光停车滑过去也要上滩，就倒车
        if (block && shore && s.T.Prop != Prop.Sail && s.Way.V > -.5f) { Ahead(s, M0.Wrap(dir - s.P.Dir), now, MathF.Max(0, v), slow, ts, my); if (Shoals(s, my, ts, hor) > 1) { v = 0; Ahead(s, 0, now, 0, slow, ts, my); if (now < 1.5f || Shoals(s, my, ts, hor) > .6f) { v = -.5f * k.Vm; dir = s.P.Dir; } } }
        else if (block && shore && s.T.Prop == Prop.Sail && speed > .05f && Offing(s, obs[..m], his, my, ts, hor, now, slow, had, eye, out float off)) { dir = off; v = MathF.Max(v, .5f * MathF.Max(k.Vm, k.VSail)); }
    }
    // 哪边都不好走，又挨着浅滩：趁舵还听使唤，往四周水最深的那边开出去。停下来不动，帆船就被风一点一点推上滩了
    bool Offing(SeaShip s, ReadOnlySpan<Ob> obs, ReadOnlySpan<Vector3> his, Span<Vector3> my, ReadOnlySpan<float> ts, float hor, float now, float slow, float had, float eye, out float dir)
    {
        var m = B.Map; float need = 1.7f * s.F.Draft + 1, l = s.H.L, best = -1e9f, here = MathF.Min(m.Depth(s.P.X, s.P.Z), need), to = .5f * MathF.Max(s.Keel.Vm, s.Keel.VSail); dir = had; if (here >= need && s.Roads.Far(s.P.X, s.P.Z) > 3 * l) return false;
        for (int i = 0; i < 24; i++)
        {
            float a = M0.Wrap(i * (C.TAU / 24)); if (s.T.Prop == Prop.Sail && MathF.Abs(M0.Wrap(a - eye)) < s.NoGo * .95f) continue; var (sn, cs) = MathF.SinCos(a); float sum = 0; for (int j = 0; j < 5; j++) { float r = l * (1 + j * 1.4f); sum += MathF.Min(m.Depth(s.P.X + sn * r, s.P.Z + cs * r), need) / need; }
            sum -= .25f * MathF.Abs(M0.Wrap(a - s.P.Dir)) + .15f * MathF.Abs(M0.Wrap(a - had)); if (sum <= best) continue; if (obs.Length > 0) { Ahead(s, M0.Wrap(a - s.P.Dir), now, to, slow, ts, my); sum -= .5f * Danger(s, obs, his, my, ts, hor); } if (sum > best) { best = sum; dir = a; }
        }
        return best > -1e8f;
    }
    bool Tied(int a, int b) { var g = B.Sys.Guns; for (int i = 0; i < g.LinkN; i++) { ref readonly var l = ref g.Links[i]; if (!l.Dead && (l.A == a && l.B == b || l.A == b && l.B == a)) return true; } return false; }
    // 自己人之间谁让谁：小船让大船（大四倍以上），后面的让前面的，差不多大的按左右（它在我左舷，它让）。该让的早早就让开，不该让的照走，两边才不会一起犹豫到撞上
    static float Yield(SeaShip s, SeaShip q, float side)
    {
        float big = q.Mass0 / MathF.Max(.1f, s.Mass0), a = MathF.Abs(side); if (q.S != SState.Ok || q.Way.Aground) return 1.3f; if (big > 4) return 1.3f; if (big < .25f) return .2f; return a > 2.1f ? .3f : side > .08f ? .6f : 1.3f;
    }
    static float Half(float line, float dir, float l, float b) { var (sn, cs) = MathF.SinCos(line - dir); return .5f * MathF.Sqrt(l * l * cs * cs + b * b * sn * sn); }
    // 舵打过去、船转起来要多少秒：这一段船还照原来的方向走。已经在往那边转的就短，正往反方向转的更长
    float Wait(SeaShip s, float v, float r, float turn) { if (MathF.Abs(turn) < .05f) return 0; var k = s.Keel; float w = v / MathF.Max(1, r), lag = Math.Clamp(k.Lag * k.L / MathF.Max(v, .3f * MathF.Sqrt(k.L)), 1.5f, 60) * .9f + k.RudMax / k.RudRate * .5f; return lag * Math.Clamp(1 - MathF.Sign(turn) * s.Way.Turn / MathF.Max(.002f, w), .1f, 1.7f) * MathF.Min(1, MathF.Abs(turn) * 3); }
    // 自己照这个舵令走，各个时刻在哪（x、z、朝向）。航速先按现在的，慢慢变成要的；舵打过去那几十秒船照直走：start 按时间算（正在加速的话这一段会很长，挨着浅滩要算准），不然按现在的航速折成米
    void Ahead(SeaShip s, float turn, float now, float to, float slow, ReadOnlySpan<float> ts, Span<Vector3> at, bool start = false)
    {
        float v = MathF.Max(now, .3f), r = TurnR(s, MathF.Max(v, to)) * (s.Keel.Oar ? .7f : 1), left = Wait(s, v, r, turn), a = MathF.Abs(turn), sg = MathF.Sign(turn), h = s.P.Dir, x = s.P.X, z = s.P.Z, sx = MathF.Cos(h) * s.Way.Side, sz = -MathF.Sin(h) * s.Way.Side; at[0] = new Vector3(x, h, z);
        for (int i = 1; i < NT; i++)
        {
            float dt = ts[i] - ts[i - 1]; x += sx * dt; z += sz * dt; float v1 = to < v ? MathF.Max(to, v - slow * dt) : MathF.Min(to, v + slow * dt), d = (v + v1) * .5f * dt; v = v1; if (left > 0) { float w = MathF.Min(left, dt), e = start ? d * w / dt : MathF.Min(d, w * MathF.Max(MathF.Abs(s.Way.V), .3f)); if (!start) w = e / MathF.Max(MathF.Abs(s.Way.V), .3f); x += MathF.Sin(h) * e; z += MathF.Cos(h) * e; left -= w; d -= e; }
            if (d > 0) { float w = MathF.Min(a, d / r), e = w * r; a -= w; var (sn, cs) = MathF.SinCos(h + sg * w * .5f); x += sn * e; z += cs * e; h += sg * w; d -= e; if (d > 0) { x += MathF.Sin(h) * d; z += MathF.Cos(h) * d; } } at[i] = new Vector3(x, h, z);
        }
    }
    // 机器船收到减速令后仍会冲出去一段。用较大的时间步推演换车、压舵与横漂，只读上一步船况。
    void Powered(SeaShip s, float dir, float to, ReadOnlySpan<float> ts, Span<Vector3> at)
    {
        var k = s.Keel; ref readonly var w = ref s.Way;
        float x = s.P.X, z = s.P.Z, h = s.P.Dir, v = w.V, side = w.Side, power = w.Power, rud = w.Rudder, turn = w.Turn;
        float mass = MathF.Max(1, s.F.Mass) * 1000, push = (s.Under ? k.PushSub : k.Push) * Alive(s), back = push * Back(s);
        float change = EngineSeconds(s);
        float hold = .5f * WaterRho * k.Lat * (s.F.Draft / MathF.Max(.1f, k.Dr)) / (1.8f * mass), vm = MathF.Max(.1f, s.Under ? k.VSub : k.Vm);
        at[0] = new Vector3(x, h, z);
        for (int i = 1; i < NT; i++)
        {
            float span = ts[i] - ts[i - 1]; int n = 1 + (int)(span / 4); float dt = span / n;
            for (int j = 0; j < n; j++)
            {
                float drag = s.Under ? k.RSub(v) : k.R(v), full = push * Kick(v / vm), need = drag + mass * 1.05f * (to - v) / (3 + .05f * k.L);
                float set = Math.Clamp(need / MathF.Max(1, need < 0 ? back : full), -1, 1), dp = Math.Clamp(set - power, -dt / change, dt / change);
                float avg = power + .5f * dp, force = avg >= 0 ? avg * full : avg * back - .12f * k.Push * MathF.Min(1, v * v / (vm * vm)); power += dp;
                float next = Math.Clamp(v + (force - drag + 1.3f * mass * side * turn) * dt / (1.05f * mass), 0, 1.35f * vm), speed = .5f * (v + next); v = next;
                float lag = Math.Clamp(k.Lag * k.L / MathF.Max(speed, .3f * MathF.Sqrt(k.L)), 1.5f, 60);
                float cmd = s.W.RudderJam ? s.W.RudderAt : RudderCommand(k, M0.Wrap(dir - h), turn, lag, rud);
                float dr = Math.Clamp(cmd - rud, -k.RudRate * dt, k.RudRate * dt);
                float r = speed / k.Circle(speed, s.TurnK) * ((rud + .5f * dr) / k.RudMax) * (s.W.RudderJam ? 1 : s.W.Rudder); rud += dr;
                float dw = (r - turn) * dt / (lag + .5f * dt), yaw = turn + .5f * dw; turn += dw;
                float drift = (side - dt * speed * yaw * (1.05f / 1.8f)) / (1 + dt * hold * (k.C1 * speed + k.C2 * MathF.Abs(side)));
                float across = .5f * (side + drift); side = drift;
                var (sn, cs) = MathF.SinCos(h + .5f * yaw * dt); h += yaw * dt;
                x += (sn * speed + cs * across) * dt; z += (cs * speed - sn * across) * dt;
            }
            at[i] = new Vector3(x, h, z);
        }
    }
    // 别的船 t 秒以后在哪：正在转的接着转一会儿，再直走
    static Vector3 Later(in Ob q, float t)
    {
        t *= 1 + q.Ease * MathF.Min(.7f, t / 160); float bend = MathF.Min(t, q.Till), a = q.Turn * bend, rest = t - bend, k = MathF.Abs(a) > .02f ? MathF.Sin(a * .5f) / (a * .5f) : 1; var (s1, c1) = MathF.SinCos(a); var (s2, c2) = MathF.SinCos(a * .5f);
        return new Vector3(q.X + (q.Vx * c2 + q.Vz * s2) * bend * k + (q.Vx * c1 + q.Vz * s1) * rest, q.Dir + a, q.Z + (q.Vz * c2 - q.Vx * s2) * bend * k + (q.Vz * c1 - q.Vx * s1) * rest);
    }
    // 和谁靠得太近：相邻两个时刻之间按直线走，算这一段里最近的一点。返回 0 到几，越早越近越大
    static float Danger(SeaShip s, ReadOnlySpan<Ob> obs, ReadOnlySpan<Vector3> his, ReadOnlySpan<Vector3> my, ReadOnlySpan<float> ts, float hor)
    {
        float wide = s.Keel.B + 2 * s.Keel.Reach, l = s.Keel.L, sum = 0; for (int j = 0; j < obs.Length; j++)
        {
            ref readonly var q = ref obs[j]; float room = MathF.Min(60, 4 + .16f * (l + q.L)) + q.Margin, far = (l + q.L) * .5f + room + .05f * l, bad = 0; for (int i = 1; i < NT; i++)
            {
                var a = his[j * NT + i - 1] - my[i - 1]; var b = his[j * NT + i] - my[i]; float dx = b.X - a.X, dz = b.Z - a.Z, dd = dx * dx + dz * dz, u = dd < 1e-3f ? 0 : Math.Clamp(-(a.X * dx + a.Z * dz) / dd, 0, 1), x = a.X + dx * u, z = a.Z + dz * u, d = x * x + z * z; float t = ts[i - 1] + (ts[i] - ts[i - 1]) * u, w = 1.35f - t / hor, grow = 1 + .35f * t / hor; if (d > far * far * grow * grow) continue;
                d = MathF.Sqrt(d); float line = MathF.Atan2(x, z), safe = (Half(line, my[i - 1].Y + (my[i].Y - my[i - 1].Y) * u, l, wide) + Half(line, q.Mate < 0 ? his[j * NT + i - 1].Y : M0.Mix(his[j * NT + i - 1].Y, his[j * NT + i].Y, u), q.L, q.B) + room) * grow; if (d < safe) bad = MathF.Max(bad, (.5f + 2.6f * (safe - d) / safe) * w * M0.Mix(1.15f, q.Give, M0.Clamp01((t / hor - .2f) / .6f)));      // 该它让的，也只在还早的时候放宽；快碰上了谁都得躲
            }
            sum += bad;
        }
        return sum * 1.5f;
    }
    // 这一路水够不够深。越近的越要紧，离龙骨越近越要紧。本来就停在浅处的（港里、滩边），只要不比脚下更浅
    float Shoals(SeaShip s, ReadOnlySpan<Vector3> my, ReadOnlySpan<float> ts, float hor)
    {
        var m = B.Map; float dr = s.F.Draft, need = 1.5f * dr + .6f, here = m.Depth(s.P.X, s.P.Z), sum = 0, l = s.H.L * .55f; if (here < need) need = MathF.Max(dr * 1.1f, here); float span = 1 / MathF.Max(.05f * dr, need - dr);
        for (int i = 1; i < NT; i++) { var (sn, cs) = MathF.SinCos(my[i].Y); float d = MathF.Min(m.Depth(my[i].X + sn * l, my[i].Z + cs * l), m.Depth((my[i].X + my[i - 1].X) * .5f, (my[i].Z + my[i - 1].Z) * .5f)); if (d < need) sum += (1.15f - ts[i] / hor) * (.15f + 1.6f * MathF.Min(1.4f, (need - d) * span)); } { var (sn, cs) = MathF.SinCos(my[NT - 1].Y); float d = m.Depth(my[NT - 1].X + sn * l * 5, my[NT - 1].Z + cs * l * 5); if (d < need) sum += .3f; } return sum;
    }
}
