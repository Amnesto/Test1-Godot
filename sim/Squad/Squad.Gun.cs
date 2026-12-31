using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 架着打的家伙：重机枪、榴弹发射器、迫击炮、步兵炮、野炮、榴弹炮、反坦克炮、无后坐力炮、高射炮、导弹架、火箭炮。
// 轻的两个人抬着走，重的推着走（远了套马，见 Squad.Tow.cs）；到了地方架起来，各就各位；炮手倒了后头的补上去；人跑光了炮留在原地，自己人回来接着用，别的班也能接过去打。
// 规矩照网页版 w1_sim.js 51-61、254-265。这里管炮放哪儿、怎么挪、谁干什么；挑目标和开火在 Squad.GunFire.cs
public sealed partial class SquadBrain
{
    public sealed class Arty
    {
        public readonly GunPiece P = new(); public readonly Kind K; public readonly Fit F; public readonly KindPhys Kp; public readonly SquadBrain Own; public SquadBrain User; // User 现在归谁使，没人管是 null
        public readonly bool Mg, Mo, Lob, Msl, Ags, Aag, Heavy, Nest; public readonly float Range, Near, Turn, Setup, Pack, Walk, Run; public readonly Team T;       // Heavy 抬不动，要推；Nest 能架在胸墙、窗台、碉堡里。Turn 弧度每秒；Setup 架好要几秒，Pack 收起来要几秒
        public float Rounds, Gx, Gz, Nx, Nz = 1; public int Slot = -1; public bool Broken, Dug;                                        // G 要放的地方，N 朝哪边；Slot 炮手占的掩体；Dug 挖了炮位
        public List<Vector2> Road; public int Wi, Tries; public bool Back, Ask, Swing; public float Best = 1e9f, BestT, SwingA;            // 推炮走的路；Back 尾巴朝前拖着走；Ask 走不动了要重新找路；Swing 目标在射界外，要重新架
        public Unit Tgt; public float TgtD; public bool Seen; public int J = -1; public Vector3 Aim; public bool Has;                    // Seen 自己看得见（不然是别人报的）；J 瞄着的兵；Aim 这一发打哪儿
        public float Lx = float.NaN, Lz, Er, El; public int Adj, Hot, Bn, Bj = -1, Sv; public float SvT, Az; public WeaponDef Bw; public Vector3 Bp;    // 上一发瞄的点、弹着偏了多少（远近、左右，米）；校了几发；打了几梭子；这一梭子还剩几颗；火箭还剩几管
        internal float Series = float.PositiveInfinity; // 本轮曲射首发的出膛时刻，换炮组或重新架炮时失效
        internal readonly MountArc Mount;
        internal Vector3 SightPoint = new(float.NaN);
        internal float SightPitch;
        internal bool HighArc;
        internal void ResetAim() { Lx = SightPoint.X = float.NaN; Series = float.PositiveInfinity; Adj = 0; }
        // 对地、对空和接管别人的机枪都从同一件武器取弹。保留有限初值，战斗快照无需存储无穷大。
        public void Spend(float n) { if (!F.InfiniteBelts) Rounds = MathF.Max(0, Rounds - n); }
        public Arty(SquadBrain own, Kind k, PhysDb db)
        {
            Mount = MountArc.For(k);
            if (Mount.Tube > 0) P.Pitch = .34f;
            Own = own; K = k; F = db.GunOf(k); Kp = db.Of(k); P.Model = k.GunKey ?? k.Model; Ags = k.Ags; Aag = k.Aag; Mg = k.Mg && !Aag; Mo = k.Mo; Lob = k.Lob || Mo; Msl = k.Msl != null; Heavy = Aag || !k.Mg && !Mo && !k.Hand; Nest = Mg || Msl; Range = Msl && F?.Msl != null ? F.Msl.R1 * 1.02f : k.Range; Near = Msl && F?.Msl != null ? F.Msl.R0 : k.Near;
            Turn = Mg ? 1.1f : Mo ? .5f : k.Hand ? .6f : .28f; Setup = Mg ? 2.2f : Mo ? 3 : 3.5f; Pack = Mg ? 1.2f : Mo ? 1.8f : 2; Walk = Mg ? 1.5f : Mo ? 1.6f : k.Lob ? .85f : 1.05f; Run = Mg ? 2.3f : Mo ? 2.4f : k.Hand ? 1.5f : Walk * 1.3f; Rounds = k.Mn > 0 ? k.Mn : k.Rk > 0 ? 6 : Ags ? 50 : Mg || Aag ? 160 : Mo ? 60 : 48; P.Light = !Heavy; if (Heavy) P.Team = T = Team.Of(k, F);
        }
    }
    Arty A; int _g0 = -1, _g1 = -1; float _packT;                                                // 炮手、副炮手（兵的编号）
    bool Armed => A != null && A.User == this; bool Mine => Armed && A.Own == this; public Arty Piece => A;
    internal int FlakMan => Armed && !A.Broken && A.P.Set && !A.P.Moving && !A.P.Limbered && There(_g0) && M.Here(_g0) && M.Up[_g0] != 0 ? _g0 : -1;
    // 炮手各站哪儿：炮的坐标里 (左, 前) 米
    static readonly (float a, float b)[] SMg = [(0, -.75f), (-.72f, -.35f), (1.3f, -1.6f), (-1.6f, -1.7f), (.3f, -3.2f), (-1.2f, -3.6f)], SMo = [(-.75f, -.25f), (.78f, -.1f), (1.6f, -1.4f), (-1.7f, -1.5f), (.6f, -2.8f), (-1.1f, -3)], SGun = [(-.75f, -1.05f), (.85f, -1.15f), (1.1f, -2.6f), (-1.2f, -2.9f), (2, -3.9f), (-.1f, -4.4f)], SPush = [(.45f, -2.35f), (-.45f, -2.35f), (1.15f, -.35f), (-1.15f, -.35f), (1.75f, -1.5f), (-1.75f, -1.5f)];

    void Issue() { if (U.Cls != Cls.Art || Db.GunOf(K) == null) return; A = new Arty(this, K, Db) { User = this }; U.Guns = [A.P]; U.Ammo = A.Rounds; _fst = _vt = 0; }

    // ---- 放哪儿（串行）----
    // keep：已经架在差不多的地方、朝向也差不多，就不拆了重来。look：下令时指定了朝向
    void PostGun(float x, float z, float dir, bool init, bool look, bool keep)
    {
        var a = A; float tx, tz; if (look) { tx = MathF.Sin(dir); tz = MathF.Cos(dir); } else Threat(x, z, dir, out tx, out tz); _gate = null; _gT = -9; for (int i = O; i < O + N0; i++) M.Foe[i] = -1;
        if (keep && a.P.Set && M0.Hyp(a.P.X - x, a.P.Z - z) < 7 && a.Nx * tx + a.Nz * tz > (a.Mg ? .5f : .8f)) { Face = MathF.Atan2(a.Nx, a.Nz); Places(false); return; }
        for (int i = O; i < O + N0; i++) { Cv.Release(i); S[i - O].Slot = -1; } _hin = -1; _pick.Clear(); a.Slot = -1; a.Dug = false; float gx = x, gz = z, nx = tx, nz = tz; if (a.Nest)
        {
            Plan(x, z, tx, tz, U.N, 17, true, out _hin, true); if (_pick.Count > 0) { int c = _pick[0]; if (Cv.S[c].K == CovK.Post) { _hin = -1; _pick.Clear(); } else { a.Slot = c; Cv.Pos(c, tx, tz, out gx, out gz, out nx, out nz); if (nx == 0 && nz == 0) { nx = tx; nz = tz; } float o = Cv.S[c].K == CovK.Win ? .2f : .62f; gx += nx * o; gz += nz * o; } }
            if (a.Slot < 0) { gx = x; gz = z; B.Nav.Snap(NavC.Foot, ref gx, ref gz); }
        }
        else if (!a.Mo || !Pit(ref gx, ref gz)) { B.Nav.Snap(Nc, ref gx, ref gz); Spread(ref gx, ref gz, tx, tz); }
        a.Gx = gx; a.Gz = gz; a.Nx = nx; a.Nz = nz; Face = MathF.Atan2(nx, nz); if (init) U.Dir = Face; bool same = !init && a.P.Set && M0.Hyp(gx - a.P.X, gz - a.P.Z) < .3f; if (!same) { a.P.Set = false; a.Road = null; a.J = -1; a.Has = false; a.Bn = 0; a.Sv = 0; } Places(true); if (!init) return;
        // 网页 sim.js 的 art 开局已架好，还要准备 4～12 秒。转移后重新架设另计。
        var g = a.P; g.X = g.Px = gx; g.Z = g.Pz = gz; g.Dir = g.Pdir = Face; g.Set = true; g.Moving = false; g.Tm = B.Rng(U.Id, Use.Crew).R(4, 12); g.Y = g.Py = Rest(); g.Crew = U.N; if (a.T is { } T) { Park(T, gx, gz, Face); T.Set(T.Kx, T.Kz, Face); Show(g, T); }
    }
    // 迫击炮先找弹坑：直径 4 米上下、没积水、没别的炮占着
    bool Pit(ref float x, ref float z) { int b = -1; float bs = -.6f; for (int i = 0; i < L.Craters.Count; i++) { var c = L.Craters[i]; if (c.R < 1.9f || c.Wet) continue; float d = M0.Hyp(c.X - x, c.Z - z); if (d > 15) continue; float s = c.R * .4f - d * .12f; foreach (var u in B.Units) if (u != U && u.Guns != null && u.N > 0 && M0.Hyp(u.Guns[0].X - c.X, u.Guns[0].Z - c.Z) < 3) s -= 9; if (s > bs) { bs = s; b = i; } } if (b < 0) return false; x = L.Craters[b].X; z = L.Craters[b].Z; return true; }
    // 两门炮别架在一起：往两边、往后让出 4 米半
    void Spread(ref float x, ref float z, float tx, float tz)
    {
        for (int k = 0; k < 11; k++) { float s = k == 0 ? 0 : (k + 1) / 2 * 4.5f * (k % 2 == 1 ? 1 : -1), b = k > 6 ? -5 : 0; if (k > 6) s = (k - 9) * 4.5f; float X = x + tz * s + tx * b, Z = z - tx * s + tz * b; bool bad = k > 0 && B.Nav.Cost(Nc, X, Z) > 20; if (!bad) foreach (var u in B.Units) if (u != U && u.Brain is SquadBrain { A: { } q } && (q.User != null || q.P.Set) && M0.Hyp(q.Gx - X, q.Gz - Z) < 4) { bad = true; break; } if (!bad) { x = X; z = Z; return; } }
    }
    // 炮身搁多高：地上就是地面；胸墙、窗台、碉堡里按炮手的眼睛算（枪口也是），握把正好在手边，枪管在炮身上方 .62 米
    float Rest() { var a = A; if (a.Slot < 0) return L.Y(a.P.X, a.P.Z); if (There(_g0)) return B.Sight.EyeY(_g0) - .94f; ref var c = ref Cv.S[a.Slot]; float f = Cv.From(a.Slot) == Cover.Src.House && c.K is CovK.Win or CovK.Post && c.Ref >= 0 && L.D.Houses[c.Ref] is { } h ? h.By + Cv.Floor(a.Slot) : L.Y(a.P.X - a.Nx * .62f, a.P.Z - a.Nz * .62f); return f + (Tall(a.Slot) ? .64f : .26f); }
    bool Tall(int slot) => Cover.Kinds[(int)Cv.S[slot].K].Shoot == Pose.Stand;

    // ---- 各就各位 ----
    // fresh：换了地方，连机枪组的闲人都重新找位置
    void Places(bool fresh)
    {
        int need = A.Own == this ? N0 : A.Mg ? 2 : A.Mo || A.K.Hand ? 3 : 4; if (A.Own != this) need = Math.Min(need, Math.Max(2, U.N - 2)); int q = 0; if (_g0 >= 0 && !Up(_g0)) _g0 = -1; if (_g1 >= 0 && !Up(_g1)) _g1 = -1; foreach (var s in S) if (s.Job > 1 || A.Own == this || fresh) s.Job = -1; if (_g0 >= 0) S[_g0 - O].Job = 0; if (_g1 >= 0) S[_g1 - O].Job = 1;
        for (; q < need; q++) { if (q == 0 && _g0 >= 0 || q == 1 && _g1 >= 0) continue; int i = Spare(); if (i < 0) break; S[i - O].Job = (sbyte)q; if (q == 0) _g0 = i; else if (q == 1) _g1 = i; }
        for (q = 0; q < N0; q++) { int i = Seat(q); if (i >= 0 && (fresh || !S[i - O].On || A.Slot < 0 && M0.Hyp(S[i - O].Gx - M.X[i], S[i - O].Gz - M.Z[i]) > .6f)) Sit(i, q); } Roster(A.P);
    }
    NavC Nc => !A.Heavy ? NavC.Foot : A.T != null ? NavC.Gun : NavC.Push;                            // 要拉过去的地方得让车队到得了
    int Seat(int job) { for (int j = 0; j < N0; j++) if (S[j].Job == job && Up(O + j)) return O + j; return -1; }
    // 还没派活的里头挑离炮最近的。接别人的炮，先用步枪手
    int Spare(int from = -1) { int b = -1; float bd = 1e9f; for (int j = 0; j < N0; j++) { int i = O + j; if (!Up(i) || S[j].Job >= 0 && (from < 0 || S[j].Job < from)) continue; float d = A.Own == this && from < 0 ? j : M0.Hyp(M.X[i] - A.P.X, M.Z[i] - A.P.Z) + (S[j].G?.T is Arms.Rifle or Arms.Pistol or null ? 0 : 40) + (M.Stunned(i, B.T) ? 20 : 0); if (d < bd) { bd = d; b = i; } } return b; }
    void Sit(int i, int q)
    {
        var a = A; var s = S[i - O]; s.On = false; s.Mp = null; s.Stk = 0; s.Try = 0; s.Best = 1e9f; if (a.Slot >= 0 && (q == 0 || _pick.Count > 0))                          // 有掩体：炮手占正位，副炮手挨着他，其余的各占一个
        {
            int c = q == 0 ? a.Slot : -1; if (q == 1) { float bd = 2.4f; foreach (int k in _pick) if (k != a.Slot && Cv.S[k].Up == Cv.S[a.Slot].Up && Cv.Free(k, O, N0)) { float d = M0.Hyp(Cv.S[k].X - Cv.S[a.Slot].X, Cv.S[k].Z - Cv.S[a.Slot].Z); if (d < bd) { bd = d; c = k; } } } else if (q > 1) foreach (int k in _pick) if (k != a.Slot && Cv.S[k].Owner < 0) { c = k; break; }
            if (c >= 0 && Cv.Free(c, O, N0)) { if (Cv.S[c].Owner is >= 0 and var w && w != i) S[w - O].Slot = -1; Claim(i, c, a.Nx, a.Nz); if (q == 0) { s.Fx = a.Nx; s.Fz = a.Nz; } return; }
        }
        Cv.Release(i); s.Slot = -1; var t = a.Mg || a.Ags ? SMg : a.Mo ? SMo : SGun; var (l, f) = t[Math.Min(q, 5)]; if (_hin >= 0) f -= 3; At(l, f, out s.Gx, out s.Gz); if (_hin < 0 && (!B.Nav.Stand(s.Gx, s.Gz) || B.Nav.Wall(a.Gx, a.Gz, s.Gx, s.Gz))) At(l * .3f, -.8f - q * .35f, out s.Gx, out s.Gz); s.Fx = a.Nx; s.Fz = a.Nz; void At(float l, float f, out float x, out float z) { x = a.Gx + a.Nz * l + a.Nx * f; z = a.Gz - a.Nx * l + a.Nz * f; }
    }
    // 炮手、副炮手倒了：副的顶正的，后头最近的补上来。要跑过去，中间炮是哑的
    void Fill()
    {
        if (_g0 >= 0 && !Up(_g0)) _g0 = -1; if (_g1 >= 0 && !Up(_g1)) _g1 = -1; if (_g0 >= 0 && _g1 >= 0 || U.N < 1) return; if (_g0 < 0 && _g1 >= 0) { Take(_g1, 0); _g1 = -1; } if (_g0 < 0) { int i = Spare(2); if (i < 0) return; Take(i, 0); } if (_g1 < 0 && Spare(2) is >= 0 and var k) Take(k, 1);
        void Take(int i, int q) { var s = S[i - O]; s.Job = (sbyte)q; if (q == 0) _g0 = i; else _g1 = i; s.Ab = B.T + .3f + .5f * B.Rng(i, Use.Crew).F(); if (q == 0 && A.Slot >= 0 && Cv.Free(A.Slot, O, N0)) { Claim(i, A.Slot, A.Nx, A.Nz); s.Fx = A.Nx; s.Fz = A.Nz; s.Mp = null; } else if (!(q == 1 && A.Slot >= 0 && s.Slot >= 0)) Sit(i, q); A.P.Tm = MathF.Max(A.P.Tm, .8f); A.Bn = 0; }
    }

    // ---- 挪炮（串行的部分）----
    // 出发。返回 false：抬着走的，路线照步兵的来
    bool GoGun(float x, float z, float dir, bool look)
    {
        var a = A; bool was = a.P.Set, near = M0.Hyp(x - a.P.X, z - a.P.Z) < 2.5f; PostGun(x, z, dir, false, look, near && !look); if (a.P.Set) { _path = [new(U.X, U.Z)]; _pw = null; _trp = false; Start(.3f); return true; }
        float t = B.T + (was ? a.Pack : 0); if (!a.Heavy) { _packT = t; return false; }
        if (!Hitch()) Trundle(); _path = a.Road != null ? new(a.Road) : [new(a.Gx, a.Gz)]; _pw = null; _trp = false; Start(.4f); foreach (var s in S) { s.Ab = MathF.Max(s.Ab, t); s.On = false; s.Wi = 9999; } return true;
    }
    // 重炮推着走：找一条炮能过的路。去的地方就在炮口前面、又不远，就炮口朝前推；不然掉过头拖着走
    void Trundle()
    {
        var a = A; var g = a.P; var w = B.Nav.Route(NavC.Push, g.X, g.Z, a.Gx, a.Gz, 0, null, false); a.Road = new(w.Count); foreach (var q in w) a.Road.Add(new(q.X, q.Z)); if (a.Road.Count == 0) a.Road.Add(new(a.Gx, a.Gz)); a.Wi = 0; a.Best = 1e9f; a.BestT = B.T; float len = Nav.Length(w, g.X, g.Z), h = MathF.Atan2(a.Road[0].X - g.X, a.Road[0].Y - g.Z), n = MathF.Atan2(a.Nx, a.Nz); a.Back = len > 15 ? MathF.Abs(M0.Wrap(h - g.Dir)) > .8f || len > 40 : MathF.Abs(M0.Wrap(h - n)) > 1.5f;
    }
    // 每刻一次：补炮手、换路、重新架、挖炮位
    void GunThink()
    {
        var a = A; var g = a.P; Fill(); U.Ammo = a.Rounds; U.Spent = a.Rounds <= 0; if (a.Ask) { a.Ask = false; float d = M0.Hyp(a.Gx - g.X, a.Gz - g.Z); if (++a.Tries > 5 || d < 3) { a.Gx = g.X; a.Gz = g.Z; a.Road = null; a.Tries = 0; Places(true); } else Trundle(); }
        if (a.Swing) { a.Swing = false; if (_mv == 0 && U.Still > 6 && U.Order.T != Ord.Bomb && !U.Pinned) { U.Still = 0; Go(g.X, g.Z, a.SwingA, false, false, true); } }
    }
    void GunOrders(float t)
    {
        var a = A; var g = a.P; ref var o = ref U.Order; switch (o.T)
        {
            case Ord.Attack: var q = B.Units[o.Target]; if (q.N < 1 && q.Cls != Cls.Veh || q.Veh?.Dead == true || !q.Here || q.State == UState.Rout && M0.Hyp(q.X - U.X, q.Z - U.Z) > a.Range) { o = Order.Of(Ord.Hold); U.Charge = false; } else if (q.Cls != Cls.Air && (_atT -= DT) <= 0) { _atT = 3; if (_mv == 0 && _team == null) CloseGun(q, false); } break;
            case Ord.Bomb: if (_mv == 0) _path = null; if (o.House >= 0 && L.D.Houses[o.House].Ruined | L.Houses[o.House] is { Razed: true }) { Tell($"{U.Name}：目标已经轰塌"); o = Order.Of(Ord.Hold); _area = -99; } else if (a.Rounds <= 0) { o = Order.Of(Ord.Hold); _area = -99; } break;
            case Ord.Hold:
                if (_mv > 0 || _team != null || !g.Set) break; if (_shell > 150 && t > _shT && !U.Pinned && !a.Heavy && (a.Mo || a.Slot < 0)) { _shT = t + 25; Displace(); break; }              // 被炮盯上了：轻的挪个窝
                if (!a.Dug && a.Slot < 0 && U.Still > 75 && !U.Danger && (a.Heavy || a.Mo) && L.Deep(g.X, g.Z) < .3f && _hin < 0) { a.Dug = true; L.Dig(B, g.X, g.Z, a.Mo ? 1.7f : 2.3f, .45f); g.Y = L.Y(g.X, g.Z); }  // 站住一分多钟没事干：挖个半米深的炮位，土堆在四周
                break;
        }
    }
    // 往后、往两边挪四十来米，挑敌人不好看见的地方
    void Displace()
    {
        var g = A.P; Threat(g.X, g.Z, Face, out float tx, out float tz); float bs = -1e9f, bx = 0, bz = 0; for (int k = 0; k < 7; k++) { float a = MathF.Atan2(-tx, -tz) + (k - 3) * .5f, x = g.X + MathF.Sin(a) * 42, z = g.Z + MathF.Cos(a) * 42; if (MathF.Abs(x) > B.Edge || MathF.Abs(z) > B.Edge || B.Nav.Cost(NavC.Foot, x, z) > 9) continue; float s = -MathF.Abs(k - 3) * .4f + (A.Lob && !L.Los(x, z, 1.2f, x + tx * 170, z + tz * 170, 1.6f) ? 5 : 0) + L.Deep(x, z) * 2; if (s > bs) { bs = s; bx = x; bz = z; } }
        if (bs > -1e8f) { _shell = 0; Go(bx, bz, Face, true); }
    }
    // 攻击命令：走到打得着、看得见的地方架起来。曲射的只要够得着
    void CloseGun(Unit e, bool first)
    {
        var a = A; var g = a.P; float d = M0.Hyp(e.X - g.X, e.Z - g.Z), R = a.Lob ? a.Range * .95f : a.Range * .8f; bool l = Sees(e); if (d <= R && d >= a.Near && (l || a.Lob)) { if (first && _path != null) PostGun(g.X, g.Z, MathF.Atan2(e.X - g.X, e.Z - g.Z), false, true, false); return; }
        FirePos(e.X, e.Z, d < a.Near ? a.Near * 1.25f : l || a.Lob ? R * .92f : MathF.Max(a.Near + 20, MathF.Min(R, d - 30)), out float x, out float z); Go(x, z, MathF.Atan2(e.X - x, e.Z - z), U.Order.Run, false, true);
    }
    // 离目标 r 米上下、炮上得去、看得见目标的地方，要走得少
    void FirePos(float ex, float ez, float r, out float x, out float z)
    {
        var g = A.P; float a0 = MathF.Atan2(g.X - ex, g.Z - ez), bs = -1e9f; x = ex + MathF.Sin(a0) * r; z = ez + MathF.Cos(a0) * r; for (int k = 0; k < 15; k++)
        {
            float a = a0 + (k % 5 + 1) / 2 * .22f * (k % 5 % 2 == 1 ? 1 : -1), q = r * (1 - k / 5 * .16f); if (q < A.Near) break; float X = ex + MathF.Sin(a) * q, Z = ez + MathF.Cos(a) * q; if (MathF.Abs(X) > B.Edge || MathF.Abs(Z) > B.Edge || B.Nav.Cost(Nc, X, Z) > 20) continue; float s = -M0.Hyp(X - g.X, Z - g.Z) / 60 + (A.Lob || L.Los(X, Z, 1.1f, ex, ez, 1.1f) ? 6 : 0); if (s > bs) { bs = s; x = X; z = Z; }
        }
    }

    // ---- 丢炮、接炮 ----
    void Abandon() { if (!Armed) return; var a = A; if (_team is { } T) Loose(T); a.User = null; a.P.Crew = 0; a.P.Hand = default; a.P.Moving = false; a.Bn = a.Sv = 0; a.Tgt = null; a.J = -1; a.Has = false; if (!a.P.Set) { a.Slot = -1; a.P.Y = L.Y(a.P.X, a.P.Z); } _g0 = _g1 = -1; foreach (var s in S) s.Job = -1; if (a.Own == this) return; A = null; U.Guns = null; if (a.Own.A == a) a.Own.U.Guns = [a.P]; }
    // 每秒看一眼（没在干别的时候）：自己的炮丢在那儿、没人占，就回去；步兵班旁边有没人管的炮，就分几个人去使
    void Salvage()
    {
        if (U.State != UState.Ok || _hq || Armed || U.RideIn >= 0 || U.Engaged > 0 || _as != null) return; if (A != null)
        {
            var g = A.P; if (A.User != null || A.Broken) return; float d = M0.Hyp(g.X - U.X, g.Z - U.Z); if (d < 9) { Man(A); return; } if (_mv > 0 || U.Order.T != Ord.Hold || d > 320 || U.Still < 3 || FoeBy(g.X, g.Z, 45)) return; Go(g.X, g.Z, g.Dir, true, false, false, 6, false); return;
        }
        if (U.Cls != Cls.Inf || K.Snp || U.N < 5 || _mv > 0 || U.Order.T != Ord.Hold || HomeOf(U) >= 0) return; foreach (var u in B.Units) if (u != U && u.Brain is SquadBrain { A: { User: null, Broken: false, P.Dead: false, Rounds: > 0 } a } q && M0.Hyp(a.P.X - U.X, a.P.Z - U.Z) < 9 && !(u.N > 0 && u.State == UState.Ok && !B.Foe(U, u))) { q.U.Guns = null; A = a; U.Guns = [a.P]; Man(a); Tell($"{U.Name} 接过了{a.K.Label}"); return; }
    }
    bool FoeBy(float x, float z, float r) { foreach (int j in B.Grid.Around(x, z, r)) if (M.Alive[j] == 1 && B.Foe(U, B.Units[M.Un[j]]) && M0.Hyp(M.X[j] - x, M.Z[j] - z) < r) return true; return false; }
    // 上炮。别人的炮朝着老地方，转过来对着现在的敌人
    void Man(Arty a)
    {
        a.User = this; a.ResetAim(); _g0 = _g1 = -1; foreach (var s in S) s.Job = -1; var g = a.P; Threat(g.X, g.Z, U.Danger ? float.NaN : a.Own == this ? Face : float.NaN, out float tx, out float tz); a.Gx = g.X; a.Gz = g.Z; bool slot = a.Slot >= 0 && g.Set && !Cv.S[a.Slot].Dead && Cv.Free(a.Slot, O, N0) && a.Nx * tx + a.Nz * tz > .3f; if (!slot) { a.Slot = -1; a.Nx = tx; a.Nz = tz; } if (g.Set && a.Nx * MathF.Sin(g.Dir) + a.Nz * MathF.Cos(g.Dir) < .7f) g.Set = false; a.Road = null; a.Wi = 0;
        if (a.Own == this) { _hin = -1; Face = MathF.Atan2(a.Nx, a.Nz); } _pick.Clear(); if (slot) Cv.Find(Cv.S[a.Slot].X, Cv.S[a.Slot].Z, a.Nx, a.Nz, U.N, 9, _free, _pick); Places(true); g.Tm = MathF.Max(g.Tm, 1); _path = null; Start(.4f);
    }

    // ================ 下面是并行的，只写自己的人和炮 ================
    bool There(int i) => i >= 0 && Up(i) && S[i - O].On && !M.Stunned(i, B.T) && M.Foe[i] < 0;
    // 谁在干哪样活，画面照着摆人
    void Roster(GunPiece g) { Hand6 h = default; for (int j = 0; j < N0; j++) if (S[j].Job is >= 0 and < 6 and var q && Up(O + j)) h[q] = O + j + 1; g.Hand = h; }
    // 炮自己这一刻怎么动
    void Haul()
    {
        var a = A; var g = a.P; float t = B.T; Roster(g); if ((B.Tick + U.Id) % 10 == 0) { int n = 0; for (int j = 0; j < N0; j++) if (S[j].Job >= 0 && Up(O + j)) n++; g.Crew = n; } g.Roll = MathF.Max(0, g.Roll - DT * .5f); if (g.Set || _team != null) { if (g.Set) g.Moving = false; return; }
        if (a.Heavy)
        {
            float X = a.Gx, Z = a.Gz; bool last = true; if (a.Road != null && a.Wi < a.Road.Count - 1) { X = a.Road[a.Wi].X; Z = a.Road[a.Wi].Y; last = false; } float dx = X - g.X, dz = Z - g.Z, d = MathF.Max(1e-4f, M0.Hyp(dx, dz)); if (!last && d < 1.4f) { a.Wi++; a.Best = 1e9f; return; } if (d > .12f)
            {
                int hands = 0; for (int j = 0; j < N0; j++) if (S[j].Job >= 0 && Up(O + j) && !M.Stunned(O + j, t) && M0.Hyp(M.X[O + j] - g.X, M.Z[O + j] - g.Z) < 3.6f && t >= S[j].Ab) hands++; float h = MathF.Atan2(dx, dz), face = a.Back ? h + C.PI : h, off = MathF.Abs(M0.Wrap(face - g.Dir)); g.Moving = false; if (hands < 2 || U.Pinned || _rush) return; if (d > .5f) g.Dir = M0.Wrap(M0.To(g.Dir, face, 1.1f * DT)); else off = 0;
                float ux = dx / d, uz = dz / d, sl = (L.D.Bare(g.X + ux * 2, g.Z + uz * 2) - L.D.Bare(g.X, g.Z)) * .5f, v = (U.Run ? a.Run : a.Walk) * MathF.Min(1, .35f + .17f * hands) * (off > .5f ? .3f : 1) / (1 + 3 * MathF.Max(0, sl)) * L.At(g.X, g.Z) switch { 1 => .8f, 2 => .75f, 3 or 5 => .55f, 10 => a.K.Hill ? .9f : .6f, _ => 1 }, st = MathF.Min(d, v * DT); g.X += ux * st; g.Z += uz * st; g.Odo += a.Back ? -st : st; g.Y = L.Y(g.X, g.Z); g.Moving = true; if (d < a.Best - .3f) { a.Best = d; a.BestT = t; } else if (t - a.BestT > 5) { a.Ask = true; a.BestT = t; } return;
            }
            g.X = X; g.Z = Z;
        }
        else if (There(_g0) && (_g1 < 0 || There(_g1)))                                         // 人到了：把枪放到位子上
        {
            float dx = a.Gx - g.X, dz = a.Gz - g.Z, d = M0.Hyp(dx, dz), y = Rest(); if (d > .02f) { float st = MathF.Min(1, 1.6f * DT / d); g.X += dx * st; g.Z += dz * st; g.Y += (y - g.Y) * st; g.Moving = d > .1f; if (d > .05f) return; } g.X = a.Gx; g.Z = a.Gz; g.Y = y;
        }
        else if (_g0 >= 0)
        {
            int p = _g0, q = _g1; float X = M.X[p], Z = M.Z[p], y = M.Y[p]; if (q >= 0 && M.In[p] == M.In[q] && M0.Hyp(M.X[q] - X, M.Z[q] - Z) < 2.6f) { X = (X + M.X[q]) / 2; Z = (Z + M.Z[q]) / 2; } if (t < S[p - O].Ab) return; float dx = X - g.X, dz = Z - g.Z, d = M0.Hyp(dx, dz), st = d > 6 ? 1 : MathF.Min(1, 4 * DT / MathF.Max(.01f, d)); g.X += dx * st; g.Z += dz * st; g.Y += (y - g.Y) * .3f; g.Dir = M0.Wrap(M0.To(g.Dir, M.Dir[p], 4 * DT)); g.Moving = M.V[p] > .1f; return;
        }
        g.Moving = false; if (!There(_g0) || _g1 >= 0 && !There(_g1)) return; float n1 = MathF.Atan2(a.Nx, a.Nz); g.Dir = M0.Wrap(M0.To(g.Dir, n1, (a.Heavy ? .7f : 2.5f) * DT)); if (MathF.Abs(M0.Wrap(n1 - g.Dir)) > .03f) return; g.Dir = n1; g.Set = true; g.Tm = a.Setup * (.85f + .3f * B.Rng(U.Id, Use.Crew, 1).F()); g.Y = Rest(); a.J = -1; a.Has = false; a.ResetAim(); U.Still = 0;
    }
    bool Rolling => A.Heavy && !A.P.Set && _team == null && M0.Hyp(A.Gx - A.P.X, A.Gz - A.P.Z) > .13f;
    // 推炮的人跟着炮走：两个扶架尾，两个扳轮子，其余的在旁边
    void Shove(int i, Sol s)
    {
        var g = A.P; s.On = false; if (B.T < s.Ab) { M.V[i] = 0; Pos(i, Pose.Crouch); Act(i, Do.Ready); return; } var (l, f) = SPush[Math.Min((int)s.Job, 5)]; float c = MathF.Cos(g.Dir), n = MathF.Sin(g.Dir), X = g.X + c * l + n * f, Z = g.Z - n * l + c * f, dx = X - M.X[i], dz = Z - M.Z[i], d = M0.Hyp(dx, dz); M.Up[i] = 0; M.WalkT[i] = -1;
        if (d > 8) { float gx = s.Gx, gz = s.Gz; s.Gx = X; s.Gz = Z; Advance(i, s, false, M.Deep[i]); s.On = false; s.Gx = gx; s.Gz = gz; return; }
        if (U.Pinned || _rush) { M.V[i] = 0; Pos(i, U.Pinned ? Pose.Prone : Pose.Crouch); Act(i, Do.Ready); return; } Pos(i, Pose.Stand); if (Shifting(i)) { M.V[i] = 0; return; } float v = d < .06f ? 0 : MathF.Min(Jog, d * 3.2f), st = MathF.Min(d, v * DT); if (st > 0) { M.X[i] += dx / d * st; M.Z[i] += dz / d * st; } M.V[i] = v; Face2(i, d > 1.5f ? MathF.Atan2(dx, dz) : A.Back ? g.Dir + C.PI : g.Dir, 6); Act(i, g.Moving && s.Job < 4 ? Do.Push : v > 2.2f ? Do.Run : v > .15f ? Do.March : Do.Ready);
    }
    // 到位以后干什么。返回 false：这个人不管炮，照普通兵的规矩来（机枪组的弹药手、贴得很近时拔手枪的）
    bool Serve(int i, Sol s)
    {
        var a = A; var g = a.P; int q = s.Job; float t = B.T; if (q < 0 || a.Mg && q > 1 || !g.Set && q > 1) return false; if (q > 1 && U.Tgt != null && U.TgtD < 38 && U.Tgt.Cls != Cls.Veh && M.Mag[i] > 0) return false; s.Exp = false; M.WalkT[i] = -1; M.V[i] = 0; M.Dk[i] = 0; bool kv = s.Slot >= 0; if (!g.Set) { M.Up[i] = 0; Pos(i, kv && Tall(s.Slot) && U.Sup < 40 ? Pose.Stand : Pose.Crouch); Act(i, Do.Reload); Face2(i, MathF.Atan2(a.Nx, a.Nz), 4); return true; }
        Face2(i, q == 0 ? g.Dir : q == 1 ? g.Dir - (a.Mg ? .5f : .2f) : MathF.Atan2(s.Fx, s.Fz), 5); bool dn = U.Sup > 66 && (M.Rnd[i] * 7 + t * .31f) % 1 < (U.Sup - 50) / 60; M.Up[i] = (byte)(dn ? 0 : 1); var K = kv ? Cover.Kinds[(int)Cv.S[s.Slot].K] : default; Pos(i, dn ? kv && K.Hide != Pose.Prone ? Pose.Crouch : Pose.Prone : kv ? K.Shoot == Pose.Stand ? Pose.Stand : Pose.Crouch : a.Mg || a.Mo || q < 2 || U.Danger ? Pose.Crouch : Pose.Stand); Act(i, dn ? Do.Ready : q == 0 ? t - g.T0 < 1.2f ? Do.Fire : Do.Aim : t - g.T0 is > .6f and < 3 && !a.Mg ? Do.Reload : Do.Guard); return true;
    }
}
