using System;
using System.Collections.Generic;

namespace Era.Sim;

// 敌情图：看见了谁、跟谁打、正面朝哪边、离得多近、谁最要命
public sealed partial class Chief
{
    [Flags] enum Q { None = 0, Ok = 1, NoGen = 2, Foot = 4, NoCav = 8, NoGar = 16, NoArt = 32, Art = 64, Cav = 128, Big = 256, NoVeh = 512, Fight = Ok | NoGen, Body = Ok | NoGen | NoCav | NoGar }
    static bool Is(Unit e, Q f) => ((f & Q.Ok) == 0 || Ok(e)) && ((f & Q.NoGen) == 0 || e.Cls != Cls.Gen) && ((f & Q.Foot) == 0 || e.Cls == Cls.Inf) && ((f & Q.NoCav) == 0 || e.Cls != Cls.Cav) && ((f & Q.NoGar) == 0 || e.Form != Form.Garrison) && ((f & Q.NoArt) == 0 || e.Cls != Cls.Art) && ((f & Q.Art) == 0 || e.Cls == Cls.Art) && ((f & Q.Cav) == 0 || e.Cls == Cls.Cav) && ((f & Q.Big) == 0 || e.Big != BigK.No) && ((f & Q.NoVeh) == 0 || e.Cls != Cls.Veh);
    static Unit Nr(List<Unit> l, float x, float z, Q f, out float d, Unit not = null) { Unit b = null; float bd = 1e18f; foreach (var e in l) { float dx = e.X - x, dz = e.Z - z, q = dx * dx + dz * dz; if (q >= bd || e == not || !Is(e, f)) continue; bd = q; b = e; } d = b == null ? 1e9f : MathF.Sqrt(bd); return b; }
    Unit Foe1(Unit u, Q f, out float d) => Nr(E, u.X, u.Z, f, out d); static bool Any(List<Unit> l, float x, float z, float r, Q f, Unit not = null) { foreach (var e in l) { float dx = e.X - x, dz = e.Z - z; if (dx * dx + dz * dz < r * r && e != not && Is(e, f)) return true; } return false; }
    static int Count(List<Unit> l, float x, float z, float r, Q f, Unit not = null) { int n = 0; foreach (var e in l) { float dx = e.X - x, dz = e.Z - z; if (dx * dx + dz * dz < r * r && e != not && Is(e, f)) n++; } return n; }
    // 有多少自己的队伍已经奔着它去了
    int Claims(Unit e, Unit not) { int n = 0; foreach (var m in M) if (m != not && m.Order.T == Ord.Attack && m.Order.Target == e.Id) n++; return n; }

    readonly int[] _hs, _hsT;
    // 四成以上的人在同一座房子里，就算这支队伍在那座房子里
    int House(Unit u)
    {
        if (_hsT[u.Id] == _st) return _hs[u.Id]; int h = -1, n = 0, c = 0, s = Math.Max(1, u.N0 / 10); if (Foot(u) || u.K.Mg || u.Cls == Cls.Gen) for (int i = u.O; i < u.O + u.N0; i += s) if (B.M.Here(i)) { c++; int q = B.M.In[i]; if (q < 0) continue; if (h < 0) h = q; if (q == h) n++; }
        _hsT[u.Id] = _st; return _hs[u.Id] = n > 0 && n * 5 >= c * 2 ? h : -1;
    }

    bool HasAir;
    void Look()
    {
        M.Clear(); I.Clear(); E.Clear(); Steel.Clear(); Pals.Clear(); Planes.Clear(); HasAir = false; bool first = _t < 3; foreach (var u in B.Units)
        {
            if (!u.Here) continue; if (B.Same(u.Fac, F.I))
            {
                bool own = u.Fac == F.I; if (own) Note1(u); if (u.Cls == Cls.Air) { HasAir |= own; continue; } if (u.RideIn >= 0 || u.N < 1 || u.Veh?.Dead == true) continue; Pals.Add(u); if (own && Ok(u) && !Hands[u.Id]) { M.Add(u); if (Foot(u) && !HasFpv(u)) I.Add(u); } continue;
            }
            float kn = B.Sight.Known(F.I, u); ref float f = ref _first[u.Id]; if (kn > 10) { if (kn > 40) f = -1; continue; } if (f < 0) f = first ? -99 : _t; if (_t - f < _lag) continue;                      // 刚冒出来的敌人要过一会儿才反应过来
            if (u.Cls == Cls.Air) Planes.Add(u); else if (u.RideIn < 0 && u.N > 0 && u.Veh?.Dead != true) (_old && u.Cls == Cls.Veh ? Steel : E).Add(u);
        }
    }

    // ---- 跟谁打 ----
    struct Rival { public float X, Z, W, Near, Val, Tx, Tz, Seen, Busy, Press; public int N; }          // 重心、多宽、离我最近的、看得见的值多少；Tx Tz 上次看见时的重心；Busy 它有几成人正和别家纠缠；Press 贴到我跟前的有几支
    readonly Rival[] _rv = new Rival[8]; int _foe = -1; float _mX, _mZ, _sweep = -1; bool _seen;
    // 开战前就知道的：它在哪片布阵
    void Camp(int g, out float x, out float z) { var s = B.Setup.Factions[g]; if (s.Zone is { Length: > 2 } p) { x = z = 0; foreach (var q in p) { x += q.X / p.Length; z += q.Y / p.Length; } } else { x = s.HomeX * .55f; z = s.HomeZ * .55f; } }
    // 只有看见两边，才知道对手正和别人交战。
    bool Busy(Unit e, List<Unit> seen)
    {
        if (B.Sight.Hidden(e, F.I)) return false;
        foreach (var o in seen) if (!B.Sight.Hidden(o, F.I) && B.Foe(o, e) && o.Fights && D(o, e) < 120) return true;
        return false;
    }
    void Rivals()
    {
        float n = 0; _mX = _mZ = 0; foreach (var u in M) if (u.Cls != Cls.Cav) { _mX += u.X; _mZ += u.Z; n++; } if (n == 0) foreach (var u in M) { _mX += u.X; _mZ += u.Z; n++; } if (n > 0) { _mX /= n; _mZ /= n; }
        for (int g = 0; g < B.Fac.Count && g < 8; g++) { ref var r = ref _rv[g]; r.X = r.Z = r.W = r.Val = r.Busy = r.Press = 0; r.Near = 1e9f; r.N = 0; }
        for (int pass = 0; pass < 2; pass++) for (int s = 0; s < 2; s++) foreach (var e in s == 0 ? E : Steel)
                {
                    if (e.Fac > 7 || !Is(e, Q.Fight | Q.NoGar)) continue; ref var r = ref _rv[e.Fac]; bool cav = e.Cls == Cls.Cav; if (pass == 0) { r.Val += Lore.Worth(e); if (!cav) { r.X += e.X; r.Z += e.Z; r.N++; } } // 先看步兵和炮，只看得见骑兵才按骑兵算
                    else
                    {
                        if (r.N <= 0) { if (!cav) continue; r.X += e.X; r.Z += e.Z; r.N--; }
                        float d = 1e9f; foreach (var m in M) d = MathF.Min(d, D(m, e)); r.Near = MathF.Min(r.Near, d);
                        if (d < 130) r.Press++;
                        if (B.Fac.Count > 2 && (Busy(e, E) || Busy(e, Steel))) r.Busy++;
                    }
                }
        for (int g = 0; g < B.Fac.Count && g < 8; g++)
        {
            ref var r = ref _rv[g]; if (!B.Foe(F.I, (byte)g)) continue; int k = Math.Abs(r.N); if (k > 0) { r.X /= k; r.Z /= k; r.N = k; r.Tx = r.X; r.Tz = r.Z; r.Seen = _t; float la = La(r.X, r.Z); foreach (var e in E) if (e.Fac == g && Is(e, Q.Fight | Q.NoGar)) r.W = MathF.Max(r.W, MathF.Abs(La(e) - la)); r.Busy /= k; }
            else if (r.Seen > 0 && _t - r.Seen < 90) { r.X = r.Tx; r.Z = r.Tz; r.W = 90; } else { Camp(g, out r.X, out r.Z); r.W = 120; }
        }
        _seen = false; foreach (var e in E) if (Is(e, Q.Fight)) { _seen = true; break; } if (Steel.Count > 0) _seen = true; if (_foe < 0 || B.Fac[_foe].Out || _st % 5 == F.I % 5) Pick();
    }
    // 用本队已发现的敌人判断盟友是否需要帮忙，玩家亲自指挥时也能得到支援。
    bool Pressed(Faction ally, byte enemy)
    {
        int n = 0;
        for (int pass = 0; pass < 2; pass++)
            foreach (var e in pass == 0 ? E : Steel)
            {
                if (e.Fac != enemy || !Is(e, Q.Fight | Q.NoGar)) continue;
                foreach (var v in Pals)
                    if (v.Fac == ally.I && v.Fights && D(v, e) < 130)
                    {
                        if (++n >= 3) return true;
                        break;
                    }
            }
        return false;
    }
    void Pick()
    {
        int b = -1; float bs = 1e9f; float my = MathF.Max(.05f, F.Str * F.Str0); foreach (var g in B.Fac)
        {
            if (!B.Foe(F.I, g.I) || g.Out || g.I > 7) continue; ref var r = ref _rv[g.I]; float dc = M0.Hyp(r.X - _mX, r.Z - _mZ), s = .6f * dc + .6f * MathF.Min(r.N > 0 ? r.Near : dc, 420); if (B.Fac.Count == 2) { b = g.I; break; }
            s += 150 * Cl(g.Str * g.Str0 / my - 1, -.6f, 1) - 60 * MathF.Min(3, r.Press) - 90 * r.Busy; if (B.Brawl && _pt != null && B.Same(_pt.Owner, g.I)) s -= _pt.Hold > 40 ? 260 : _pt.Hold > 12 ? 120 : 40; // 先打近的、弱的、正压着我打的、顾着别处的；占着正中央快赢了的非打不可
            foreach (var o in B.Fac)
            {
                if (o == F || o.Team != F.Team || o.Out) continue;
                // 受压一路优先增援。有人接应后，其余盟友仍可分头进攻。
                if (o.Str < F.Str - .08f && Pressed(o, g.I)) s -= 110;
                else if (o.Cmd is Chief { Auto: true } c && c._foe == g.I) s += 130;
            }

            if (g.I == _foe) s -= 60 + .15f * MathF.Abs(s); s = Off(s); if (s < bs) { bs = s; b = g.I; }
        }
        if (_foe >= 0 && b != _foe && b >= 0 && !B.Fac[_foe].Out && _rv[_foe].Near < 130 && _rv[b].Near > _rv[_foe].Near + 50) return; // 不把背露给贴在跟前的敌人
        if (b != _foe) _dash = _mow = _go = false;
        _foe = b;
    }

    // ---- 正面 ----
    float _zf, _mx, _cx, _gap = 9e9f, _close = 9e9f, _eA, _eL, _eW = 120, _eX, _eZ, _lead;                 // 前沿纵深、横向中心、一开始的横向中心；离正面敌人多远；任意两支之间最近多远；对手重心（纵、横、半宽、地图坐标）；比对手强多少
    readonly List<float> _srt = []; readonly List<Unit> _able = [];                                       // 还走得动的步兵：吓瘫了的不算在前沿里，不然全队都等着他们
    float Mid(List<Unit> l, float q, Q f = Q.None) { _srt.Clear(); foreach (var u in l) if (Is(u, f)) _srt.Add(-Al(u)); if (_srt.Count == 0) return 0; _srt.Sort(); return -_srt[Math.Min(_srt.Count - 1, (int)(_srt.Count * q))]; }
    void Front()
    {
        if (_foe < 0) return; ref var r = ref _rv[_foe]; float gx = r.X, gz = r.Z; if (!_seen && _sweep >= 0) Sweep(ref gx, ref gz); int hot = 0; foreach (var u in M) if (u.Engaged > 0 || u.Near.Count > 0 && u.Near[0].D < 80) hot++;
        float want = MathF.Atan2(gx - _mX, gz - _mZ), off = MathF.Abs(M0.Wrap(want - _fd)), lim = _role == Role.Def ? .95f : B.Teams == 2 ? .62f : .35f; if (M0.Hyp(gx - _mX, gz - _mZ) > 60 && off > lim && (hot * 4 < M.Count || off > 1.2f) && _st % 4 == 0)
        {
            Turn(MathF.Sin(want), MathF.Cos(want)); _cx = 0; foreach (var u in M) { var a = _a[u.Id]; a.Lane = La(u); _cx += a.Lane / M.Count; if (_role != Role.Def) { a.Hx = u.X; a.Hz = u.Z; a.Hd = _fd; } }
        }
        Lines(); _eX = gx; _eZ = gz; _eA = Al(gx, gz); _eL = La(gx, gz); _eW = Cl(r.W, 40, 320); _gap = _close = 9e9f; foreach (var e in E) if (Is(e, Q.Fight | Q.NoGar)) { float near = 1e9f; foreach (var m in M) near = MathF.Min(near, D(m, e)); _close = MathF.Min(_close, near); float p = Al(e) - _zf; if (p > -60) _gap = MathF.Min(_gap, p); }
        _lead = (B.Teams == 2 ? B.TeamStr(F.Team) - B.TeamStr(B.Fac[_foe].Team) : F.Str - B.Fac[_foe].Str);
    }
    // 谁都看不见：先去对手的阵地，再去据点，再把战场兜一圈，免得两边干站到天黑
    void Sweep(ref float x, ref float z)
    {
        int k = (int)_sweep; if (k > 0) { if (k == 1) { x = _pt?.X ?? 0; z = _pt?.Z ?? 0; } else { float a = (k - 2) * 2.1f + F.I; x = MathF.Sin(a) * 330; z = MathF.Cos(a) * 330; } } if (M0.Hyp(_mX - x, _mZ - z) < 110 || _t - _swT > 150) { _sweep++; _swT = _t; }
    }
    float _swT, _idleT; int _lostN = -1, _killN = -1; bool _bored;
    // 是不是闷得太久了：一分半钟双方谁也没掉人，就必须动一动
    void Lead()
    {
        int l = F.Lost, k = F.Kills; if (l != _lostN || k != _killN) { _lostN = l; _killN = k; _idleT = _t; _bored = false; } else if (_t - MathF.Max(_idleT, _t0) > 75) _bored = true; if (_seen) _sweep = -1; else if (_sweep < 0 && T > 45) { _sweep = 0; _swT = _t; }
    }
    void Lines()
    {
        if (_old) { int F0 = 0; foreach (var u in I) if (u.Form != Form.Garrison && _a[u.Id].J is Job.Line or Job.Skirm) F0++; _zf = F0 > 0 ? MidOf(1) : MidOf(I.Count > 0 ? 2 : 3); }
        else { _able.Clear(); foreach (var u in I) if (u.Morale >= 36 && !u.K.Snp && !u.K.FoeV) _able.Add(u); if (_able.Count == 0) foreach (var u in I.Count > 0 ? I : M) if (I.Count > 0 || u.K.Mg || u.Cls == Cls.Veh) _able.Add(u); var l = _able.Count > 0 ? _able : M; _zf = Mid(l, .3f); _zm = Mid(l, .5f); }
    }
    // 前沿：正在前头的步兵的中位数；同时算横向的平均。how 1 前线和散兵 2 全部步兵 3 全部
    float MidOf(int how) { _srt.Clear(); float s = 0; foreach (var u in how == 3 ? M : I) { if (u.Form == Form.Garrison && how != 3 || how == 1 && _a[u.Id].J is not (Job.Line or Job.Skirm)) continue; _srt.Add(-Al(u)); s += La(u); } if (_srt.Count == 0) return _zf; _mx = s / _srt.Count; _srt.Sort(); return -_srt[_srt.Count >> 1]; }
    // 仗快打完了：0 平常 1 最后关头。落后的一方早点拼命，赢着的不急
    float Late => M0.Clamp01((_t / B.Setup.TimeLimit - (_lead < 0 ? .55f : .72f)) / .2f);

    // ---- 站在哪儿要挨多少 ----
    readonly List<Unit> _hot = []; readonly List<float> _hotV = [];
    // 挑出对我这支队伍最要命的几个（按两百来米上的火力），后面看地形只看它们
    void Danger(Unit u, int max = 10)
    {
        _hot.Clear(); _hotV.Clear(); for (int s = 0; s < 2; s++) foreach (var e in s == 0 ? E : Steel)
            {
                if (!Is(e, Q.Fight)) continue; float d = D(u, e), v = Lo.Rate(e, u, MathF.Min(d, 200)) / (1 + d * .003f); if (v < 2e-5f) continue; int i = _hotV.Count; while (i > 0 && _hotV[i - 1] < v) i--; if (i >= max) continue; _hot.Insert(i, e); _hotV.Insert(i, v); if (_hot.Count > max) { _hot.RemoveAt(max); _hotV.RemoveAt(max); }
            }
    }
    // u 站在 (x,z)，_hot 里的敌人每秒能放倒它几成。看不见的只算一点点；林子里打个对折
    float Heat(Unit u, float x, float z, float tall = 1.4f)
    {
        // 还没看见敌人：估计他们就在自己的阵地上，望得见那一带的地方不保险
        float s = 0, y = L.D.Bare(x, z) + tall; if (!_seen) for (int i = -1; i <= 1; i++) { float gx = _eX + Rx * _eW * .7f * i, gz = _eZ + Rz * _eW * .7f * i; if (M0.Hyp(gx - x, gz - z) < 700 && L.LosY(gx, gz, L.D.Bare(gx, gz) + 1.6f, x, z, y)) s += 5e-4f; }
        foreach (var e in _hot) { float d = MathF.Max(12, D(e, x, z)), r = Lo.Rate(e, u, d); if (r < 1e-5f) continue; if (d > 40 && !L.LosY(e.X, e.Z, L.D.Bare(e.X, e.Z) + (e.Cls == Cls.Veh ? 2.2f : 1.4f), x, z, y)) r *= .05f; s += r; } int c = L.At(x, z); return c == 1 ? s * .4f : c is 2 or 11 or 15 ? s * .7f : s;
    }
    NavC Nc(Unit u) => u.Cls == Cls.Veh ? u.K.Vh != null && B.Db.Veh.TryGetValue(u.K.Vh, out var v) ? v.Whl ? NavC.Wheel : v.Tr > 2.6f ? NavC.TankBig : NavC.Tank : NavC.Tank : u.Big == BigK.Elephant ? NavC.Elephant : u.Big == BigK.Chariot ? NavC.Chariot : u.Horse ? NavC.Horse : u.Cls == Cls.Art && !(u.K.Mg || u.K.Mo) ? u.K.Modern ? NavC.Push : NavC.Gun : u.Form is Form.Skirm or Form.Loose ? NavC.Skirm : NavC.Foot;
    // 自己人挡着枪口：从 (x,z) 打 e，中间有没有自己这一队的人
    bool Blocked(Unit u, float x, float z, Unit e, float d)
    {
        float dx = (e.X - x) / d, dz = (e.Z - z) / d; foreach (var f in Pals) { if (f == u || f.Form == Form.Garrison) continue; float rx = f.X - x, rz = f.Z - z, t = rx * dx + rz * dz; if (t < 6 || t > d - 4) continue; if (MathF.Abs(rx * dz - rz * dx) > f.Hw * .75f) continue; if (u.K.Jn > 0 && u.K.Proj != null && t < u.Hd + f.Hd + 11) continue; return true; } return false; // 投枪从前排头顶掷过去
    }
    bool Friends(Unit u, float x, float z, float r) { foreach (var f in Pals) if (f != u && D(f, x, z) < r + f.Hw * .6f) return true; return false; }
}
