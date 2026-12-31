using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 机群：谁一起飞、去干什么。自动派机全在这里：护着舰队的巡逻、够数了就放一波攻击、直升机搜潜。玩家的命令也变成同样的机群任务。
// 编队由领头的带，别人跟着自己的位置；领头的没了，编号最小的接着带
public sealed partial class SeaSky
{
    public enum Job : byte { Patrol, Hit, Guard, Air, Home, Hunt, Scout }                              // 巡逻、打船、护着谁（船或另一队飞机）、拦飞机、返航、搜潜、侦察（飞到 X Z 看一眼就回来）
    public sealed class SkyWing
    {
        internal int LeaderId, Flying, Climbing, Joining;
        internal float LastLaunch, Gap, HeightGap, Slow, Waiting, Formed, TurnRate;
        internal Vector3 Rally, Target;
        internal bool Regroup, Strike, Attacking, Opening;
        public int Id, Home, Tgt = -1, Foe = -1, Mate = -1, N, Ask, Up, Load, Lead = -1, Grp; public byte Fac, Role; public Job Do; public short Def; public bool Live, Own, Go, Heli, Hold; public float X, Z, Alt, Born, First, R; public Vector3 P, V; public bool Fixed;    // N 一共几架（含还在甲板上的）；Ask 还差几架没从机库出来；Up 飞起来的；Own 玩家点过名，自动的不改它；Go 集合好了；Fixed 守在 X Z，不跟着母舰走
    }
    readonly List<SkyWing> _w = []; int[] _onP = new int[256]; float[] _cap; float[] _hel, _strike; readonly float[] _scout = new float[SeaC.MaxFac]; public IReadOnlyList<SkyWing> WingList => _w;

    void WingStart()
    {
        for (int i = 0; i < 64; i++) _w.Add(new SkyWing { Id = i }); _cap = new float[_n]; _hel = new float[_n]; _strike = new float[_n]; foreach (int i in _decks) Open0(_dk[i]);
    }
    SkyWing Want(SkyDeck k, int grp, int n, Job job)
    {
        SkyWing w = null; foreach (var q in _w) if (!q.Live && B.T - q.Born > 20 || !q.Live && q.Born == 0) { w = q; break; } if (w == null) { w = new SkyWing { Id = _w.Count }; _w.Add(w); } ref var g = ref k.G[grp]; var d = B.Db.Planes[g.Def];
        w.Home = k.S.Id; w.Fac = k.S.Own; w.Role = g.Role; w.Def = g.Def; w.Grp = grp; w.Do = job; w.Tgt = w.Foe = w.Mate = -1; w.N = w.Up = w.Load = 0; w.Ask = n; w.Lead = -1; w.Live = true; w.Own = w.Go = w.Hold = w.Fixed = false; w.Heli = d.Heli; w.Born = MathF.Max(.1f, B.T); w.First = w.LastLaunch = w.Waiting = w.Formed = w.Slow = 0;
        w.LeaderId = -1; w.Strike = w.Attacking = w.Regroup = w.Opening = false; w.X = k.S.P.X; w.Z = k.S.P.Z; w.P = k.S.A.O;
        w.Alt = d.Heli ? 120 : d.Jet ? g.Role == 0 ? 5000 : _pf[g.Def].Asm >= 0 ? 150 : 90 : g.Role == 0 ? 4200 : g.Role == 1 ? 3900 : 900; w.Alt = MathF.Min(w.Alt, d.Ceil * .7f); w.R = d.Heli ? 900 : d.Jet ? 5200 : 2600;
        for (int j = 0; j < B.Planes.N && w.Ask > 0; j++) { ref var c = ref B.Planes.A[j]; if (c.Dead || c.Home != w.Home || c.S != PlaneS.Deck || c.Wing >= 0 || c.Leg == 7 || c.Grp != grp) continue; c.Wing = (short)w.Id; w.Ask--; w.N++; } return w;
    }
    // 机库里该推哪一种上来；没有备好的就不等了
    int AskGrp(SkyDeck k) { foreach (var w in _w) if (w.Live && w.Ask > 0 && w.Home == k.S.Id) { if (k.G[w.Grp].Ready > 0) return w.Grp; k.Ask -= w.Ask; w.Ask = 0; } return -1; }
    void Asked(SkyDeck k, ref Craft c) { foreach (var w in _w) if (w.Live && w.Ask > 0 && w.Home == k.S.Id && w.Grp == c.Grp) { w.Ask--; k.Ask--; w.N++; c.Wing = (short)w.Id; return; } }

    // 开打时的样子：螺旋桨的在甲板上排好；喷气的有几架已经在天上；直升机多的船放一架在外面
    void Open0(SkyDeck k)
    {
        var s = k.S; var r = B.Rng(s.Id, Use.SeaPlane, 1); s.Air.Busy = 5 + 15 * r.F(); _strike[s.Id] = 10; _hel[s.Id] = 20 + 40 * r.F(); if (k.Pad) { for (int g = 0; g < k.G.Length; g++) if (k.G[g].All > 1 && s.Plan.Fly && Flyable(k.G[g].Def)) { Aloft(k, g, 1, Job.Hunt); break; } return; } if (!s.Plan.Fly) return;
        int at = 0; for (int pass = 0; pass < 3; pass++) for (int g = 0; g < k.G.Length; g++)
            {
                ref var q = ref k.G[g]; var d = B.Db.Planes[q.Def]; if (q.Role != pass && !(pass == 2 && q.Role == 3) || !Flyable(q.Def)) continue; if (d.Heli) { if (q.All > 1) Aloft(k, g, 1, Job.Hunt); continue; }
                if (d.Jet) { bool heavy = _pf[q.Def].Asm >= 0; int n = q.Role == 0 ? Math.Clamp(q.All / 4, 2, 4) : heavy ? Math.Min(4, (int)MathF.Round(.4f * q.All)) : Math.Min(8, (int)MathF.Round(.32f * q.All)); if (q.Role == 0) Aloft(k, g, n, Job.Patrol); else Aloft(k, g, n, Job.Hit); }
                int cells = 0; foreach (ref var z in k.C.AsSpan()) if (z.Aft) cells++; int put = d.Jet ? Math.Min(q.Role == 0 ? 4 : 6, cells * 7 / 10 - at) : q.Role == 0 ? Math.Min(Math.Max(4, cells * 2 / 5), q.All) : q.Role == 1 && k.G.Length > 2 ? Math.Min(cells * 3 / 10, q.All) : Math.Min(12, q.All); for (int j = 0; j < put && k.G[g].Ready > 0; j++) { while (at < k.C.Length && (!k.C[at].Aft || k.C[at].Who != 0)) at++; if (at >= k.C.Length) break; Bring(k, g, at, new Vector3(k.C[at].X, k.Y, k.C[at].Z), k.C[at].D); }
            }
    }
    // 天黑、大雾里飞得了吗
    bool Flyable(int def) { var d = B.Db.Planes[def]; return (d.Night || B.Env.Night < .6f) && (B.Env.Vis > 3000 || d.Radar > 0 && B.Env.Vis > 1500) && B.Env.Waves.Hs < 6.5f; }
    // 开场就在天上的一队
    void Aloft(SkyDeck k, int grp, int n, Job job)
    {
        if (k.G[grp].Ready <= 0) return; var s = k.S; var d = B.Db.Planes[k.G[grp].Def]; var r = B.Rng(s.Id, Use.SeaPlane, 10 + grp); float a = s.P.Dir + (r.F() - .5f) * 2, far = d.Heli ? 1800 : 3000 + 1500 * grp; Fling(k, grp, n, job, new Vector3(s.P.X + MathF.Sin(a) * far, d.Heli ? 120 : job == Job.Patrol ? 1400 : 500, s.P.Z + MathF.Cos(a) * far), a);
    }
    // 一队飞机直接放在天上某处（开场、自检用），机库里照样扣掉
    public SkyWing Fling(SkyDeck k, int grp, int n, Job job, Vector3 at, float a)
    {
        n = Math.Min(n, k.G[grp].Ready); var s = k.S; var d = B.Db.Planes[k.G[grp].Def]; var r = B.Rng(s.Id, Use.SeaPlane, 20 + grp); var w = Want(k, grp, 0, job); w.Go = true; w.First = .1f;
        for (int i = 0; i < n; i++)
        {
            ref var c = ref Bring(k, grp, -1, default, 0); k.OnN--; var off = Spot(i, d); var h = Heading(a); c.P = at + new Vector3(h.Z * off.X + h.X * off.Z, off.Y, -h.X * off.X + h.Z * off.Z); c.Dir = a; c.V = h * (d.Heli ? 30 : d.V); c.S = PlaneS.Cruise; c.Wing = (short)w.Id; c.Slot = (byte)i; c.Cell = -1; c.Fuel = d.Fuel * (.75f + .2f * r.F()); w.N++; s.Tally.Sorties++;
        }
        return w;
    }
    // 编队里第几号站在哪：三架一个小队，小队一个跟一个
    static Vector3 Spot(int i, PlaneDef d) { int v = i / 3, k = i % 3; float g = d.Heli ? 200 : d.Jet ? 60 : d.Span * 2.2f + 8; return new Vector3(k == 0 ? 0 : k == 1 ? g : -g, v * 5, -v * g * 2.4f - (k > 0 ? g * .8f : 0)); }

    // ---- 每步：各队现在几架、谁领头；隔一会儿想想该干什么 ----
    void Wings()
    {
        if (_decks.Length == 0) return;
        if (_onP.Length < B.Planes.N) _onP = new int[B.Planes.A.Length];
        Array.Clear(_onP);
        foreach (var w in _w) if (w.Live)
        {
            w.N = w.Up = w.Load = w.Flying = w.Climbing = w.Joining = 0;
            w.Gap = w.HeightGap = 0; w.Attacking = w.Strike = false;
            w.Lead = -1;
        }
        for (int i = 0; i < B.Planes.N; i++)
        {
            ref var c = ref B.Planes.A[i]; c.Lead = false;
            if (c.Dead || c.S == PlaneS.Fall) continue;
            if (c.Foe > 0) { int j = B.Planes.Find(c.Foe); if (j >= 0) _onP[j]++; }
            if (c.Wing < 0) continue;
            var w = _w[c.Wing];
            if (!w.Live) { c.Wing = -1; continue; }
            w.N++; w.Load += c.Load;
            if (c.S is PlaneS.Deck or PlaneS.Taxi) continue;
            w.Up++;
            if (w.First == 0) w.First = B.T;
            if (c.S == PlaneS.Climb) { w.Climbing++; w.LastLaunch = B.T; continue; }
            if (c.S == PlaneS.Attack && !w.Attacking)
            {
                // 开始攻击后仍给护航机留一个跟随点。
                w.Attacking = true; w.P = c.P; w.V = c.V;
            }
            if (c.S != PlaneS.Cruise && !w.Heli) continue;
            if (c.S is PlaneS.Home or PlaneS.Land or PlaneS.Circle) continue;
            // 保留先起飞的领机。对象池压缩、后起飞机的编号靠前，都不应把领机换回母舰边。
            if (w.Lead < 0 || c.Id == w.LeaderId ||
                B.Planes.A[w.Lead].Id != w.LeaderId && c.Id < B.Planes.A[w.Lead].Id) w.Lead = i;
            w.Flying++;
        }
        foreach (var w in _w) if (w.Live && w.Lead >= 0)
        {
            ref var l = ref B.Planes.A[w.Lead];
            l.Lead = true; l.Slot = 0;
            w.LeaderId = l.Id; w.P = l.P; w.V = l.V;
            w.TurnRate = C.Grav * MathF.Tan(l.Bank) / MathF.Max(1, Flat(l.V));
        }
        // 只给正在编队的飞机编号，跳过甲板、爬升、脱离、返航的飞机。全部用这一步起点的领机姿态。
        for (int i = 0; i < B.Planes.N; i++)
        {
            ref var c = ref B.Planes.A[i];
            if (c.Wing < 0 || c.Lead || c.Dead || c.S != PlaneS.Cruise) continue;
            var w = _w[c.Wing];
            c.Slot = (byte)Math.Min(250, ++w.Joining);
            if (w.Heli || w.Lead < 0) continue;
            var error = Station(w, c, B.Db.Planes[c.Def]) - c.P;
            w.Gap = MathF.Max(w.Gap, Flat(error));
            w.HeightGap = MathF.Max(w.HeightGap, MathF.Abs(error.Y));
        }
        foreach (int i in _decks) _dk[i].Ask = 0;
        foreach (var w in _w) if (w.Live)
        {
            if (w.N == 0 && w.Ask == 0) { w.Live = false; w.Born = B.T; continue; }
            var k = _dk[w.Home];
            if (w.Ask > 0 && !k.Ok && B.T > 5) w.Ask = 0;
            if (!w.Heli) Assemble(w);
            if (w.Ask > 0) k.Ask += w.Ask;
            if (Turn(w.Id + 1000000, 10)) Mind(w);
            if (!w.Heli && w.Go && !w.Regroup && w.Do == Job.Hit && w.Load > 0 && w.Lead >= 0 &&
                Where(B.Planes.A[w.Lead], w.Tgt, out w.Target, out _))
            {
                ref var g = ref _pf[w.Def];
                float near = g.Asm >= 0 ? MathF.Min(.88f * B.Db.Msls[g.Asm].Range, 27000)
                    : g.Jet ? 12500 : g.Torp >= 0 && w.Role == 2 ? 9500 : w.P.Y * .5f + 4500;
                float x = SeaM.Dist(w.P.X, w.P.Z, w.Target.X, w.Target.Z);
                if (g.Asm < 0) w.Strike = x < near && x > 1500;
                else
                {
                    // 机群离船太近时先一起拉开，转回目标后再散开攻击。给齐射间隔和一次平飞转弯留出距离。
                    var m = B.Db.Msls[g.Asm];
                    int load = B.Planes.A[w.Lead].Load;
                    float run = g.Vc * (1 + Math.Max(0, load - 1) * AsmInterval(m));
                    float turn = g.Vc * g.Vc / (C.Grav * MathF.Sqrt(2.5f * 2.5f - 1));
                    float min = MathF.Min(m.Min + run, (m.Min + near) * .5f);
                    w.Opening = x < (w.Opening ? min + turn : min);
                    float forward = (w.Target.X - w.P.X) * w.V.X + (w.Target.Z - w.P.Z) * w.V.Z;
                    w.Strike = !w.Opening && x < near && forward > .94f * x * Flat(w.V);
                }
            }
        }
        foreach (int i in _decks) if (B.Due(i, 20) && _dk[i].Ok) { var s = B.Ships[i]; if (s.Plan.Fly) { if (!_dk[i].Pad) Ops(_dk[i]); Helis(_dk[i]); } }
    }
    // 沿最后一次水面报告搜索的期限。临发前再查一次敌我和报告，不能等下一轮机群决策。
    const float SurfaceAge = 900;
    bool SurfaceTarget(byte fac, int ship, float age)
    {
        if ((uint)ship >= _n || !B.Ships[ship].Fights || !B.Foe(fac, B.Ships[ship].Own)) return false;
        ref var c = ref B.Of(B.Fac[fac].Team, ship);
        return c.At >= 0 && c.Known != 0 && !c.Sub && B.Fresh(c, age);
    }
    // 一队飞机的主意：集合好了没、目标还在不在
    void Mind(SkyWing w)
    {
        int t = B.Fac[w.Fac].Team; var d = B.Db.Planes[w.Def];
        if (w.Heli && w.Up > 0 && (w.Ask == 0 && w.Up >= w.N && w.Lead >= 0 || B.T - w.First > 540)) w.Go = true;
        if (w.Do == Job.Hit)
        {
            bool lost = _pf[w.Def].Asm >= 0 ? !SurfaceTarget(w.Fac, w.Tgt, SurfaceAge)
                : w.Tgt < 0 || !B.Ships[w.Tgt].Fights || !B.Foe(w.Fac, B.Ships[w.Tgt].Own) || B.Of(t, w.Tgt).At < 0 || !B.Fresh(t, w.Tgt, 1500);
            if (lost)
            {
                w.Opening = false;
                w.Tgt = Mark(w.Fac, w.P, w.Role, d, w.Home, w.Heli);
                if (w.Tgt < 0 && (w.Own || w.Go && B.T - w.First > 900)) w.Do = Job.Home;
            }
            if (w.Go && w.Load == 0 && w.Role != 0 && w.Up > 0 && !w.Heli) w.Do = Job.Home;
        }
        if (w.Do == Job.Guard && w.Mate >= 0 && (!_w[w.Mate].Live || _w[w.Mate].Do == Job.Home)) w.Do = Job.Home; if (w.Do == Job.Guard && w.Mate < 0 && (w.Tgt < 0 || !B.Ships[w.Tgt].Alive)) w.Do = Job.Patrol;
        if (w.Do == Job.Scout && w.Lead >= 0 && w.Go) { ref var c = ref B.Planes.A[w.Lead]; if (SeaM.Dist(c.P.X, c.P.Z, w.X, w.Z) < 1500) w.Do = Job.Home; } if (w.Do == Job.Air) { int j = B.Planes.Find(w.Foe); if (j < 0 || B.Planes.A[j].Dead || B.Planes.A[j].S == PlaneS.Fall) { w.Do = Job.Patrol; w.Foe = -1; } } if (!w.Fixed && w.Do == Job.Patrol) { var s = B.Ships[w.Home]; if (s.Here) { w.X = s.P.X + MathF.Sin(s.P.Dir) * 600; w.Z = s.P.Z + MathF.Cos(s.P.Dir) * 600; } }
    }
    // 打谁：航母、战列舰值钱；受了伤的好打；远的、已经有人去打的往后放
    int Mark(byte fac, Vector3 from, byte role, PlaneDef d, int home, bool heli)
    {
        int t = B.Fac[fac].Team, best = -1; float bs = 0, max = .36f * d.V * d.Fuel; for (int j = 0; j < _n; j++)
        {
            if (!SurfaceTarget(fac, j, SurfaceAge)) continue;
            var o = B.Ships[j]; ref var c = ref B.Of(t, j); float x = SeaM.Dist(from.X, from.Z, c.X, c.Z), x0 = SeaM.Dist(B.Ships[home].P.X, B.Ships[home].P.Z, c.X, c.Z); bool what = c.Known >= 2; if (x0 > max || heli && (x0 > 42000 || !what || o.T.L > 100)) continue;                    // 只看见一个影子的时候不知道是多大的船，按中不溜的算
            int oth = 0; foreach (var w in _w) if (w.Live && w.Do == Job.Hit && w.Tgt == j && B.Fac[w.Fac].Team == t) oth += w.N; float v = (!what ? .6f : o.T.Carrier ? 3.2f : o.T.Cost > 900 || o.T.Disp > 24000 ? 1.7f : o.T.L > 150 ? .95f : .3f) * (what && o.Str < .7f ? 1.25f : 1) / (1 + x / 26000) / (1 + .3f * oth / 6); if (what && o.T.L < 60 && !heli) v *= .3f; if (B.Fac[fac].Ships.Length > 0 && B.Ships[home].Plan is { ByPlayer: false } p && p.Tgt == j) v *= 1.15f; if (v > bs) { bs = v; best = j; }
        }
        return best;
    }
    int Avail(SkyDeck k, int g) { int n = k.G[g].Ready; for (int j = 0; j < k.OnN; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (!c.Dead && c.Grp == g && c.Wing < 0 && c.S == PlaneS.Deck && c.Leg != 7) n++; } foreach (var w in _w) if (w.Live && w.Home == k.S.Id && w.Grp == g) n -= w.Ask; return Math.Max(0, n); }
    // 母舰的飞行长：巡逻的够不够、攒够一波没有
    void Ops(SkyDeck k)
    {
        var s = k.S; int fight = 0, cap = 0; bool jet = false; for (int g = 0; g < k.G.Length; g++) if (k.G[g].Role == 0) { fight += k.G[g].All - k.G[g].Lost - k.G[g].Moved; jet |= B.Db.Planes[k.G[g].Def].Jet; } foreach (var w in _w) if (w.Live && w.Home == s.Id && w.Role == 0 && w.Do is Job.Patrol or Job.Air) cap += w.Ask + w.N; int want = fight == 0 ? 0 : jet ? Math.Clamp(fight / 4, 2, 4) : Math.Min(8, (int)MathF.Round(.34f * fight));
        if (cap * 2 < want + 1 && B.T >= _cap[s.Id]) for (int g = 0; g < k.G.Length; g++) { if (k.G[g].Role != 0 || !Flyable(k.G[g].Def)) continue; int n = Math.Min(want - cap, Avail(k, g)); if (n <= 0) continue; Want(k, g, n, Job.Patrol); _cap[s.Id] = B.T + 120; break; }
        // 攻击波：几种攻击机一起放，战斗机跟着护航
        if (B.T < _strike[s.Id]) return; foreach (var w in _w) if (w.Live && w.Home == s.Id && w.Role is 1 or 2 && w.Do == Job.Hit && !w.Go) return;
        int all = 0, can = 0, fs = -1;
        for (int g = 0; g < k.G.Length; g++)
        {
            ref var group = ref k.G[g];
            if (group.Role is not (1 or 2) || B.Db.Planes[group.Def].Heli) continue;
            all += group.All - group.Lost - group.Moved;
            if (!Flyable(group.Def)) continue;
            int n = Avail(k, g);
            if (n > 0 && fs < 0) fs = g;
            can += n;
        }
        if (all == 0) { _strike[s.Id] = B.T + 30; return; }
        if (fs < 0) return;
        var d0 = B.Db.Planes[k.G[fs].Def]; int tgt = Mark(s.Own, s.A.O, k.G[fs].Role, d0, s.Id, false); if (tgt < 0) { _strike[s.Id] = B.T + 6; Look(k, fs, d0); return; }
        // 开场已升空的攻击机也要靠侦察机找船。等齐整波飞机的门槛只用于增派攻击波。
        if (can < Math.Min(12, MathF.Max(1, .55f * all))) return;
        SkyWing first = null; for (int g = 0; g < k.G.Length; g++) { ref var q = ref k.G[g]; if (q.Role is not (1 or 2) || B.Db.Planes[q.Def].Heli || !Flyable(q.Def)) continue; int n = Math.Min(d0.Jet ? 8 : 12, Avail(k, g)); if (n <= 0) continue; var w = Want(k, g, n, Job.Hit); w.Tgt = tgt; first ??= w; }
        if (first != null) for (int g = 0; g < k.G.Length; g++) { if (k.G[g].Role != 0 || !Flyable(k.G[g].Def)) continue; int n = Math.Min(8, Avail(k, g) - want / 2); if (n < 2) continue; var w = Want(k, g, n, Job.Guard); w.Mate = first.Id; w.Tgt = tgt; w.Alt = MathF.Min(first.Alt + 500, B.Db.Planes[w.Def].Ceil * .7f); if (B.Db.Planes[w.Def].Jet) w.Alt = 3000; break; } _strike[s.Id] = B.T + 90;
    }
    // 不知道敌人在哪：放两三架单机扇面搜。朝哪边搜只看海图：往海区中间、往对面去；有旧情报就朝那儿去
    void Look(SkyDeck k, int grp, PlaneDef d)
    {
        var s = k.S; int t = B.TeamOf(s), have = 0; foreach (var w in _w) if (w.Live && w.Do == Job.Scout && B.Fac[w.Fac].Team == t) have++; if (have >= 3 || B.T < _scout[t]) return; float a = MathF.Atan2(-s.P.X, -s.P.Z), far = MathF.Min(.3f * d.V * d.Fuel, MathF.Sqrt(s.P.X * s.P.X + s.P.Z * s.P.Z) + .8f * B.R); if (SeaM.Dist(0, 0, s.P.X, s.P.Z) < 3000) a = s.P.Dir; int old = -1; for (int j = 0; j < _n; j++) if (B.Foe(s.Own, B.Ships[j].Own) && B.Ships[j].Fights) { ref var c = ref B.Of(t, j); if (c.At >= 0 && !c.Sub && (old < 0 || c.At > B.Of(t, old).At)) old = j; } if (old >= 0) { ref var c = ref B.Of(t, old); a = MathF.Atan2(c.X - s.P.X, c.Z - s.P.Z); }
        int n = Math.Min(3 - have, Avail(k, grp)); _scout[t] = B.T + 240; for (int i = 0; i < n; i++) { var w = Want(k, grp, 1, Job.Scout); float b = a + (i == 0 ? 0 : i == 1 ? .45f : -.45f); w.X = s.P.X + MathF.Sin(b) * far; w.Z = s.P.Z + MathF.Cos(b) * far; w.Fixed = true; w.Alt = d.Jet ? 3500 : 1600; }
    }
    // 直升机：听见潜艇就去；有小艇就带着小导弹去打；都没有就在前面转着当眼睛
    void Helis(SkyDeck k)
    {
        var s = k.S; if (B.T < _hel[s.Id] || MathF.Abs(s.F.List) > .1f || s.W.Fire > .4f) return; int up = 0, all = 0, grp = -1; for (int g = 0; g < k.G.Length; g++) if (B.Db.Planes[k.G[g].Def].Heli) { all += k.G[g].All - k.G[g].Lost - k.G[g].Moved; if (grp < 0 && Avail(k, g) > 0 && Flyable(k.G[g].Def)) grp = g; } if (grp < 0) return; foreach (var w in _w) if (w.Live && w.Home == s.Id && w.Heli) up += w.N + w.Ask; if (up >= (all >= 8 ? 3 : all >= 3 ? 2 : 1)) return; _hel[s.Id] = B.T + 45;
        int t = B.TeamOf(s); var d = B.Db.Planes[k.G[grp].Def]; int sub = SubNear(t, s.A.O, d.V > 58 ? 16000 : 9000), hit = sub < 0 && d.Asm != null ? Mark(s.Own, s.A.O, 3, d, s.Id, true) : -1; var q = Want(k, grp, 1, hit >= 0 ? Job.Hit : Job.Hunt); q.Tgt = hit >= 0 ? hit : sub;
    }
    int SubNear(int t, Vector3 p, float far) { int best = -1; float bs = far; for (int j = 0; j < _n; j++) { var o = B.Ships[j]; ref var c = ref B.Of(t, j); if (!o.Fights || B.TeamOf(o) == t || !c.Sub || !B.Fresh(c, 260)) continue; float x = SeaM.Dist(p.X, p.Z, c.X, c.Z); if (x < bs) { bs = x; best = j; } } return best; }

    // ---- 玩家的命令 ----
    void No(in SeaOrder o, string why) => B.Say(EvT.Msg, default, o.Ship, s: why, fac: o.Fac);
    public override void Wing(in SeaOrder o)
    {
        if (o.C is SeaCmd.Launch or SeaCmd.Recall)
        {
            if ((uint)o.Ship >= _n || B.Ships[o.Ship].Own != o.Fac) return; var s = B.Ships[o.Ship]; var k = _dk[o.Ship]; if (k == null) { No(o, $"{s.Name}没有飞机"); return; } if (o.C == SeaCmd.Recall) { foreach (var q in _w) if (q.Live && q.Home == s.Id) { q.Do = Job.Home; q.Own = true; CancelAsk(q); } return; }
            if (!s.Fights || s.Air.Hurt >= .55f || s.Dmg.Flight?.Closed == true || k.G.Length == 0) { No(o, $"{s.Name}的甲板放不了飞机"); return; } if (o.Tgt >= 0 && (o.Tgt >= _n || !B.Ships[o.Tgt].Here)) return; bool foe = o.Tgt >= 0 && B.Foe(o.Fac, B.Ships[o.Tgt].Own); int left = o.Arg == 0 ? 99 : o.Arg, sent = 0; bool dark = false; for (int g = 0; g < k.G.Length && left > 0; g++)
            {
                if (k.G[g].Role != o.Wing) continue; if (!Flyable(k.G[g].Def)) { dark = true; continue; } int n = Math.Min(left, Avail(k, g)); if (n <= 0) continue; if (k.Pad) n = Math.Min(n, 1); var w = Want(k, g, n, foe ? w0(o.Wing) : o.Tgt >= 0 ? Job.Guard : k.G[g].Role == 3 ? Job.Hunt : Job.Patrol); w.Own = true; w.Tgt = o.Tgt; if (o.Tgt < 0) { w.X = o.X; w.Z = o.Z; w.Fixed = true; } sent += n; left -= n;
            }
            if (sent == 0) No(o, dark ? "天黑或者能见度太差，这种飞机飞不了" : "这种飞机没有备好的，都在整备或者还没回来"); static Job w0(int role) => role == 0 ? Job.Hit : Job.Hit; return;
        }
        if ((uint)o.Wing >= _w.Count) return; var a = _w[o.Wing]; if (!a.Live || a.Fac != o.Fac) return; a.Own = true; a.Hold = a.Opening = false; switch (o.C)
        {
            case SeaCmd.WingHit: if ((uint)o.Tgt >= _n || !B.Foe(o.Fac, B.Ships[o.Tgt].Own)) return; if (a.Role != 0 && !a.Heli && a.Up > 0 && a.Load == 0) { No(o, "这队飞机的弹已经扔完了"); return; } a.Do = B.Of(B.Fac[a.Fac].Team, o.Tgt).Sub && a.Heli ? Job.Hunt : Job.Hit; a.Tgt = o.Tgt; Again(a); break;
            case SeaCmd.WingGuard: if ((uint)o.Tgt >= _n) return; a.Do = Job.Guard; a.Mate = -1; a.Tgt = o.Tgt; Again(a); break; case SeaCmd.WingAir: if (a.Role != 0) { No(o, "只有战斗机能打飞机"); return; } if (B.Planes.Find(o.Tgt) is not (>= 0 and var p1) || !B.Foe(o.Fac, B.Planes.A[p1].Fac)) return; a.Do = Job.Air; a.Foe = o.Tgt; Again(a); break;
            case SeaCmd.WingPatrol: a.Do = a.Heli ? Job.Hunt : Job.Patrol; a.X = o.X; a.Z = o.Z; a.Tgt = -1; a.Fixed = true; Again(a); break; case SeaCmd.WingHold: a.Do = Job.Patrol; a.X = a.P.X; a.Z = a.P.Z; a.Fixed = true; Again(a); break; case SeaCmd.WingFree: a.Own = false; a.Fixed = false; a.Do = a.Heli ? Job.Hunt : a.Role == 0 ? Job.Patrol : a.Load > 0 || a.Up == 0 ? Job.Hit : Job.Home; a.Tgt = -1; break; case SeaCmd.WingHome: a.Do = Job.Home; CancelAsk(a); break;
        }
    }
    // 换了任务：正在冲的收回来重新排
    void Again(SkyWing w) { for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (!c.Dead && c.Wing == w.Id && c.S is PlaneS.Attack or PlaneS.Away or PlaneS.Dip or PlaneS.Home) if (c.Wing == w.Id && !c.Dead) { c.S = PlaneS.Cruise; c.Leg = 0; c.Foe = -1; } } }
    void CancelAsk(SkyWing w) { w.Ask = 0; for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (!c.Dead && c.Wing == w.Id && c.S == PlaneS.Deck) c.Wing = -1; } }
}
