using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 冲撞、踩踏、马不肯冲枪阵、躲开大家伙、车辆压坏东西。公式见 docs/spec/physics.md 第 10 节：
//  人被撞出去的速度 dv = 1.2·v·M/(M+m)，m = 80·(1+.8·身后顶着的排数)；倒地 1/(1+e^(−(dv−3)/.8))；撞死 1/(1+e^(6.9−.09·dv 公里/时))；撞人的那个慢成 v·M/(M+.8m)
public sealed partial class Bodies
{
    public enum BigT : byte { Elephant, Chariot, Track, Wheel, Plane, Gun }
    public struct Big { public BigT T; public int Id, Man, Unit; public byte Team; public float X, Z, S, C, Hw, Hl, V, Mass, Pinc, Blade; public bool Mad; } // Man −1 不是士兵表里的；Pinc 躺在底下被碾过去一次伤亡的机会（大象：踩中 .75 × 落脚盖得住一半多点）；Blade 刀轮伸出多远
    public Big[] Bigs_ = new Big[64]; public int BigN => _bigN; int _bigN; bool[] _bigHit; int[] _bigHead; int[] _bnBig = new int[256], _bnNext = new int[256], _bnCell = new int[256]; int _bn;
    float[] _hitT, _dgT, _dgTry, _dgX, _dgZ, _refNext, _asT, _asS; int[] _hitS, _asB; short[] _refU; public float[] RefT;                          // RefT：这匹马到什么时候为止不肯往前
    bool[] _shy = []; public int Downs, Crushed, Refused, Went;                                                           // 统计：撞倒、踩死撞死、不肯冲的马、照样冲进去的马
    public bool Refusing(int i) => RefT[i] > B.T;

    void InitHit() { _bigHead = new int[B.Grid.W * B.Grid.W]; int n = B.M.N; _bigHit = new bool[n]; _hitT = new float[n]; _hitS = new int[n]; _dgT = new float[n]; _dgTry = new float[n]; _dgX = new float[n]; _dgZ = new float[n]; _refNext = new float[n]; _refU = new short[n]; _asT = new float[n]; _asS = new float[n]; _asB = new int[n]; Array.Fill(_asT, -9); RefT = new float[n]; Array.Fill(_hitT, -9); Array.Fill(_dgT, -9); Array.Fill(_dgTry, -9); Array.Fill(_refNext, -9); Array.Fill(_refU, (short)-1); Array.Fill(RefT, -9); Array.Fill(_bigHead, -1); }

    // ---- 大家伙：先列出来，象和战车互相让开、挤出房屋，再登记到 4 米格子里 ----
    void Bigs()
    {
        for (int k = 0; k < _bn; k++) _bigHead[_bnCell[k]] = -1; _bn = 0; _bigN = 0; var M = B.M; var L = B.L; foreach (var u in B.Units)
        {
            if (u.State == UState.Wait) continue; byte tm = _uTeam[u.Id]; if (u.Big != BigK.No) for (int i = u.O; i < u.O + u.N0; i++) { if (!M.Here(i) || M.Mnt[i] is not (Mount.Elephant or Mount.Chariot)) continue; bool el = M.Mnt[i] == Mount.Elephant; var q = B.Ph.Bodies[M.Body[i] < B.Ph.Bodies.Length ? M.Body[i] : 0]; Add(new Big { T = el ? BigT.Elephant : BigT.Chariot, Id = i, Man = i, Unit = u.Id, Team = tm, X = M.X[i], Z = M.Z[i], S = MathF.Sin(M.Dir[i]), C = MathF.Cos(M.Dir[i]), Hw = el ? .95f : 1.15f, Hl = el ? 2.2f : 2.7f, V = M.V[i], Mass = q.Mount == M.Mnt[i] && q.Mass > 300 ? q.Mass : el ? 4000 : 900, Pinc = el ? .40f : .35f, Blade = u.K.Scy ? .9f : 0, Mad = M.Alive[i] == 2 }); }
            if (u.Veh is { } v && v.Hw > 0) { bool tr = B.Db.Veh.TryGetValue(v.Key ?? "", out var d) && d.Trk; float vx = (v.X - v.Px) / C.DT, vz = (v.Z - v.Pz) / C.DT, s = MathF.Sin(v.Dir), c = MathF.Cos(v.Dir); Add(new Big { T = tr ? BigT.Track : BigT.Wheel, Id = 1000000 + u.Id * 64, Man = -1, Unit = u.Id, Team = tm, X = v.X, Z = v.Z, S = s, C = c, Hw = v.Hw, Hl = v.Hl, V = v.Dead ? 0 : vx * s + vz * c, Mass = MathF.Max(500, v.Mass), Pinc = tr ? .97f : .6f }); }
            if (u.Air != null) for (int p = 0; p < u.Air.Planes.Count; p++) { var a = u.Air.Planes[p]; if (a.Gone || a.V > 15 || a.Y - L.Y(a.X, a.Z) > 1.5f) continue; float len = B.Db.Air.TryGetValue(u.Air.Key ?? "", out var d) && d.Len > 0 ? d.Len : 14; Add(new Big { T = BigT.Plane, Id = 1000000 + u.Id * 64 + 1 + p, Man = -1, Unit = u.Id, Team = tm, X = a.X, Z = a.Z, S = MathF.Sin(a.H), C = MathF.Cos(a.H), Hw = 1.2f, Hl = len * .45f, V = M0.Hyp(a.X - a.Px, a.Z - a.Pz) / C.DT, Mass = 5000, Pinc = .6f }); }
            if (u.Guns != null) for (int g = 0; g < u.Guns.Length; g++) { var a = u.Guns[g]; if (a.Dead && a.Crew < 0 || a.Light) continue; if (a.X != a.Px || a.Z != a.Pz) Keep(u.O, a.Px, a.Pz, ref a.X, ref a.Z, 1.1f); Add(new Big { T = BigT.Gun, Id = 1000000 + u.Id * 64 + 32 + g, Man = -1, Unit = u.Id, Team = tm, X = a.X, Z = a.Z, S = MathF.Sin(a.Dir), C = MathF.Cos(a.Dir), Hw = .6f, Hl = .8f, Mass = 1000 }); }
        }
        if (_bigN == 0) return; for (int k = 0; k < 2; k++) for (int a = 0; a < _bigN; a++)
            {
                ref var p = ref Bigs_[a]; if (p.Man < 0) continue; float sx = 0, sz = 0; for (int b = 0; b < _bigN; b++)
                {
                    if (a == b) continue; ref var q = ref Bigs_[b]; float dx = p.X - q.X, dz = p.Z - q.Z, R = Rad(p.T) + (q.Man < 0 ? MathF.Max(q.Hw, .6f) : Rad(q.T)); if (q.Man < 0 && q.Hl > q.Hw) { float t = Math.Clamp(dx * q.S + dz * q.C, -(q.Hl - q.Hw), q.Hl - q.Hw); dx -= t * q.S; dz -= t * q.C; } float d2 = dx * dx + dz * dz; if (d2 >= R * R) continue; float d = MathF.Sqrt(d2); if (d < .01f) { dx = p.Id < q.Id ? 1 : -1; dz = 0; d = 1; } float w = q.Man < 0 ? 1 : q.Mass / (p.Mass + q.Mass) * (p.Team == q.Team ? .5f : 1); sx += dx / d * (R - d) * w; sz += dz / d * (R - d) * w;
                }
                float l = M0.Hyp(sx, sz); if (l < 1e-4f) continue; if (l > .15f) { sx *= .15f / l; sz *= .15f / l; } p.X += sx; p.Z += sz; if (k == 0 && sx * p.S + sz * p.C < -.02f) M.V[p.Man] *= .9f;
            }
        for (int a = 0; a < _bigN; a++)
        {
            ref var p = ref Bigs_[a]; if (p.Man >= 0) { int i = p.Man; if (p.X != _okX[i] || p.Z != _okZ[i] || _okV[i] != L.Version) { float ox = p.X, oz = p.Z; Keep(i, M.Px[i], M.Pz[i], ref p.X, ref p.Z, p.T == BigT.Elephant ? 1.7f : 1.9f); if (M0.Hyp(p.X - ox, p.Z - oz) > .05f) M.V[i] *= .8f; _okX[i] = p.X; _okZ[i] = p.Z; _okV[i] = L.Version; } M.X[i] = p.X; M.Z[i] = p.Z; _v0[i] = M.V[i]; }
            float r = p.Hl + p.Hw + 1.3f; int i0 = Math.Clamp((int)((p.X - r - B.Grid.O) / 4), 0, B.Grid.W - 1), i1 = Math.Clamp((int)((p.X + r - B.Grid.O) / 4), 0, B.Grid.W - 1), j1 = Math.Clamp((int)((p.Z + r - B.Grid.O) / 4), 0, B.Grid.W - 1); for (int j = Math.Clamp((int)((p.Z - r - B.Grid.O) / 4), 0, B.Grid.W - 1); j <= j1; j++) for (int i = i0; i <= i1; i++) { if (_bn == _bnBig.Length) { Array.Resize(ref _bnBig, _bn * 2); Array.Resize(ref _bnNext, _bn * 2); Array.Resize(ref _bnCell, _bn * 2); } int c = j * B.Grid.W + i; _bnBig[_bn] = a; _bnNext[_bn] = _bigHead[c]; _bnCell[_bn] = c; _bigHead[c] = _bn++; }
            if (MathF.Abs(p.V) > 1.2f && p.T <= BigT.Plane) Dodge(p);
        }
    }
    static float Rad(BigT t) => t == BigT.Elephant ? 1.7f : 1.6f;
    void Add(in Big b) { if (_bigN == Bigs_.Length) Array.Resize(ref Bigs_, _bigN * 2); Bigs_[_bigN++] = b; }

    // 看见大家伙冲过来往两边躲：散兵多半躲得掉，挤成一团的躲不开，长枪阵站着不动；对车辆人人都躲
    void Dodge(in Big b)
    {
        var M = B.M; float t = B.T, V = MathF.Abs(b.V), sg = b.V < 0 ? -1 : 1, S = b.S * sg, C = b.C * sg, reach = V * 1f + .6f, r = b.Hl + reach; foreach (int i in B.Grid.Around(b.X + S * r * .5f, b.Z + C * r * .5f, r * .5f + 1)) // 倒车的，车尾就是前头
        {
            if (!M.Here(i) || M.Mnt[i] != Mount.Foot || M.In[i] >= 0 || _dgTry[i] > t || M.Stun[i] > t || M.Alive[i] == 0) continue; float dx = M.X[i] - b.X, dz = M.Z[i] - b.Z, w = dx * S + dz * C, u = dx * C - dz * S; if (w < b.Hl * .5f || w > b.Hl + reach || MathF.Abs(u) > b.Hw + b.Blade + .5f) continue;
            var e = B.Units[M.Un[i]]; bool formed = _uForm[e.Id] != 0; float p = _uTeam[e.Id] == b.Team && !b.Mad ? .95f : b.T >= BigT.Track ? .9f : e.Pike && formed ? 0 : e.Form is Form.Skirm or Form.Loose ? .8f : !formed ? .35f : e.Form == Form.Line && e.Still > 2.5f && e.Morale > 52 && e.MoraleMax >= 90 ? .55f : .05f; _dgTry[i] = t + 1.5f; var q = B.Rng(i, Use.Trample, 77); if (!q.P(p)) continue;
            float s = u == 0 ? M.Rnd[i] < .5f ? 1 : -1 : MathF.Sign(u); _dgT[i] = t + .5f + .2f * q.F(); _dgX[i] = C * s; _dgZ[i] = -S * s;
        }
    }

    // 某人和身边的大家伙：在前头就撞上，在旁边就挤开，躺着就碾过去
    void Under(int p, int i, ref float x, ref float z, bool first, bool down)
    {
        if (first) _bigHit[i] = false; if (_in[p] != 0) return; int c = B.Grid.Cell(x, z); for (int k = _bigHead[c]; k >= 0; k = _bnNext[k])
        {
            int bi = _bnBig[k]; ref var b = ref Bigs_[bi]; if (b.T == BigT.Gun && (b.Unit == _un[p] || down)) continue; bool horse = (_fl[p] & F_HORSE) != 0, foe = b.Team != _tm[p] || b.Mad; float dx = x - b.X, dz = z - b.Z, w = dx * b.S + dz * b.C, u = dx * b.C - dz * b.S, r = horse ? .60f : RF, hw = b.Hw + r, hl = b.Hl + r, V = MathF.Abs(b.V), wf = b.V < 0 ? -w : w, bl = V > 3 && foe ? b.Blade : 0, au = MathF.Abs(u), aw = MathF.Abs(w); if (au >= hw + bl || aw >= hl) continue;
            if (b.T is BigT.Track or BigT.Wheel && B.M.Deep[i] > 1.1f) continue;                                                                       // 蹲在深壕里，车从头上过去
            if (first && (down ? V > .8f && wf <= 0 && wf + V * C.DT > 0 && (foe || b.Man < 0) && Tread(b, au) : V > 2 && foe && wf > 0 && Fresh(i, b.Id))) { _imp[i] = -2 - bi; _impV[i] = V; } // wf：往车走的方向数
            if (down || au >= hw) continue; _bigHit[i] = true; float du = hw - au, dw = hl - aw, su = u == 0 ? (i & 1) == 0 ? 1 : -1 : MathF.Sign(u); if (V > 1 && wf > 0 && du > .1f) { x += b.C * su * MathF.Min(du, .10f); z -= b.S * su * MathF.Min(du, .10f); if (dw < .8f) { float q = w < 0 ? -dw : dw; x += b.S * q; z += b.C * q; } } else if (du <= dw) { x += b.C * su * du; z -= b.S * su * du; } else { float sw = w >= 0 ? 1 : -1, sl = first ? Aside(i, b, su, _x0[p] - _px[p], _z0[p] - _pz[p]) : 0; x += b.S * sw * dw + b.C * sl; z += b.C * sw * dw - b.S * sl; }
        }
    }
    // 正面顶住了，往一边绕：挑本来就在往那儿走的一边，没有偏向就挑近的；挑定了一直绕到过去为止，不然碰上斜停着的车会来回蹭、永远过不去。返回这一刻往旁边让多少米：横着至少走到步子的六成
    float Aside(int i, in Big b, float su, float mx, float mz) { float t = B.T, l = M0.Hyp(mx, mz), q = mx * b.C - mz * b.S; if (_asT[i] < t - .5f || _asB[i] != b.Id) { _asB[i] = b.Id; _asS[i] = MathF.Abs(q) > .3f * l ? MathF.Sign(q) : su; } _asT[i] = t; float s = _asS[i]; return s * MathF.Max(0, .6f * l - q * s); }
    // 躺着的人（横竖不定，平均占半米到一米宽）会不会正在轮子、履带底下；大象的脚另按落脚的稀密折算
    static bool Tread(in Big b, float au) => b.T switch { BigT.Elephant => au < b.Hw, BigT.Chariot => au > .25f && au < b.Hw + .15f, BigT.Plane => true, _ => au > b.Hw - .95f };
    // 同一个撞人的，一秒之内对同一个站着的人只算一次；不同的至少隔 .25 秒
    bool Fresh(int i, int striker) { float d = B.T - _hitT[i]; return d >= 1 || d >= .25f && _hitS[i] != striker; }

    // ---- 6 撞上了会怎样，按人号串行算 ----
    void Strike()
    {
        var M = B.M; float t = B.T; for (int i = 0; i < M.N; i++)
        {
            if (_refNext[i] == t + 5 && RefT[i] > t && M.Rnd[i] < .4f) B.Say(new Ev { T = EvT.Neigh, A = M.Un[i], B = i, P = new(M.X[i], M.Y[i] + 1.8f, M.Z[i]) }); int k = _imp[i]; if (k == -1 || M.Alive[i] == 0) continue; float v = _impV[i], mass, pinc, blade = 0; int man, un, id; bool foot = false; if (k >= 0) { man = id = k; un = M.Un[k]; bool h = M.Mnt[k] == Mount.Horse; foot = !h; mass = h ? 550 : 80 * (1 + .8f * Sup[k]); pinc = h ? .12f : 0; } else { ref var b = ref Bigs_[-2 - k]; man = b.Man; un = b.Unit; id = b.Id; mass = b.Mass; pinc = b.Pinc; blade = b.Blade; }
            bool down = M.Stun[i] > t, prone = M.Sta[i] == Pose.Prone && M.Mnt[i] == Mount.Foot, mh = M.Mnt[i] == Mount.Horse; _hitT[i] = t; _hitS[i] = id; byte fac = B.Units[un].Fac; float fx = man >= 0 ? M.X[man] : Bigs_[-2 - k].X, fz = man >= 0 ? M.Z[man] : Bigs_[-2 - k].Z; var r = B.Rng(i, Use.Trample, id & 0xffff);
            if (down || prone) { if (r.P(pinc * MathF.Min(1, .4f + v / 5))) { Crushed++; B.Hurt(i, r.P(.45f) ? Outcome.Dead : Outcome.Disabled, Cause.Trample, man, un, fac, fx, fz, Zone.Thorax, v * .2f); } continue; }
            float m = (mh ? 550 : 80) * (1 + .8f * (mh ? 0 : Sup[i])), dv = 1.2f * v * mass / (mass + m), pd = 1 / (1 + MathF.Exp(6.9f - .09f * 3.6f * dv)), pf = mh ? 1 / (1 + MathF.Exp(-(dv - 9) / 1.2f)) : 1 / (1 + MathF.Exp(-(dv - 3) / .8f)); if (foot) pf *= .25f; if (blade > 0 && v > 3) pd = MathF.Max(pd, .5f);                         // 人撞人多半只是踉跄；刀轮割着就是重伤
            float q = r.F(); if (q < pd) { Crushed++; B.Hurt(i, r.P(.4f) ? Outcome.Dead : Outcome.Disabled, Cause.Trample, man, un, fac, fx, fz, Zone.Thorax, dv * .5f); } else if (q < pf) { Downs++; B.Hurt(i, Outcome.Stunned, Cause.Trample, man, un, fac, fx, fz, Zone.Legs, dv * .5f); }
            if (man >= 0) M.V[man] = _v0[man] = M.V[man] * mass / (mass + .8f * m);
        }
    }

    // ---- 马不肯往密集的枪尖上冲 ----
    void Shy()
    {
        int n = B.Units.Count; if (_shy.Length < n) _shy = new bool[n]; if (B.Tick % 5 != 1) return; for (int a = 0; a < n; a++) { var u = B.Units[a]; _shy[a] = false; if (!u.Horse && u.Big == BigK.No || !u.Here) continue; for (int b = 0; b < n; b++) { var e = B.Units[b]; if (e.Horse || !e.Here || e.Cls != Cls.Inf || _uTeam[a] == _uTeam[b]) continue; float dx = u.X - e.X, dz = u.Z - e.Z, r = u.Hw + u.Hd + e.Hw + e.Hd + 16; if (dx * dx + dz * dz < r * r) { _shy[a] = true; break; } } }
    }
    void Rein(int i, float t)
    {
        var M = B.M; if (!_shy[M.Un[i]] || M.Alive[i] != 1) return; bool el = M.Mnt[i] == Mount.Elephant; float px = M.Px[i], pz = M.Pz[i]; if (t < RefT[i]) { float v = el ? MathF.Max(.25f, _v0[i] - 4 * C.DT) : MathF.Max(0, _v0[i] - 9 * C.DT), o = M.V[i]; if (o > v) { float k = o > .01f ? v / o : 0; M.X[i] = px + (M.X[i] - px) * k; M.Z[i] = pz + (M.Z[i] - pz) * k; M.V[i] = v; } return; } // 马 9 米/秒² 勒住；大象离枪阵 5.6 米（从身子中间算 7.8 米）就收步，4 米/秒²，慢到 .25 米/秒往前蹭
        if (M.V[i] < (el ? .3f : 2.5f) || (B.Tick + i) % 3 != 0) return; var (s, c) = MathF.SinCos(M.Pdir[i]); Span<float> f = stackalloc float[48]; Span<int> w = stackalloc int[48]; int n = 0; float near = 99; foreach (int j in B.Grid.Around(px + s * 4.5f, pz + c * 4.5f, 4.5f)) { if (M.Alive[j] != 1 || M.Mnt[j] != Mount.Foot || _uTeam[M.Un[j]] == _uTeam[M.Un[i]] || M.In[j] >= 0 || M.Stun[j] > t) continue; float dx = M.Px[j] - px, dz = M.Pz[j] - pz, a = dx * s + dz * c; if (a < .5f || a > 8.5f || MathF.Abs(dx * c - dz * s) > 2 || n == 48) continue; f[n] = a; w[n++] = j; near = MathF.Min(near, a); }
        if (n < 4) return; int cnt = 0, pike = 0, spear = 0, bay = 0, un = -1; float bf = 99; for (int k = 0; k < n; k++) { if (f[k] > near + 2) continue; cnt++; int j = w[k]; var e = B.Units[M.Un[j]]; float reach = 0; int ml = M.Mel[j]; if (ml >= 0 && ml < B.Ph.Melees.Length) { var q = B.Ph.Melees[ml]; reach = q.Kind == Contact2.Point ? q.Reach : 0; } if (e.Pike || reach >= 3) pike++; else if (e.Spear || reach >= 2.2f) spear++; else if (reach >= 2) bay++; if (f[k] < bf) { bf = f[k]; un = e.Id; } }
        if (el) { if (pike >= 4 && near < 7.8f && _uForm[un] != 0 && B.Units[un].Morale > 34) RefT[i] = t + .3f; return; } if (cnt < 1.4f * 4 || un < 0) return; if (_refU[i] == un && t < _refNext[i]) return; var E = B.Units[un]; if (_uForm[un] == 0 || E.Morale <= 40 || E.Dis >= 1.6f || E.Form != Form.Square && MathF.Abs(M0.Wrap(M.Pdir[i] + C.PI - E.Dir)) > 1.05f) return;                          // 队形散了、士气垮了、从侧后来的，马照冲
        int pts = pike + spear + bay; float p = pts < 4 ? .2f : pike * 2 >= pts || E.Form == Form.Square ? .85f : spear * 2 >= pts ? .6f : .5f; var r = B.Rng(i, Use.Move, 31); _refU[i] = (short)un; _refNext[i] = t + 5; if (r.P(p)) { RefT[i] = t + 2 + r.F(); System.Threading.Interlocked.Increment(ref Refused); } else System.Threading.Interlocked.Increment(ref Went);
    }

    // ---- 车辆压过去：铁丝网、矮墙、木栅、树、房屋的墙 ----
    void Crush()
    {
        var L = B.L; for (int a = 0; a < _bigN; a++)
        {
            ref var b = ref Bigs_[a]; if (b.T is not (BigT.Track or BigT.Wheel) || MathF.Abs(b.V) < .3f) continue; float dir = b.V > 0 ? 1 : -1, fx = b.X + b.S * b.Hl * dir, fz = b.Z + b.C * b.Hl * dir, push = .7f * b.Mass * C.Grav + b.Mass * b.V * b.V / 3; var V = new Vector3(b.S * b.V, 0, b.C * b.V); L.ByMan = -1; L.ByUnit = b.Unit; L.ByFac = B.Units[b.Unit].Fac; // push 牛：附着力加上撞上去一米半内停住的力
            if (b.T == BigT.Track) for (int s = -1; s <= 1; s += 2) L.CutWire(B, fx + b.C * b.Hw * .8f * s, fz - b.S * b.Hw * .8f * s, .7f); if (b.Mass > 6000) L.Flatten(B, fx, fz, b.Hw, b.S * dir, b.C * dir);
            foreach (int id in L.BoxesAt(fx, fz)) { var q = L.Boxes[id]; if (q.Gone || q.Lo > 0) continue; if (q.Thin) { if (q.Has(fx, fz, b.Hw * .7f + .3f)) { L.Shove(B, id, push, V * dir); break; } } else if (b.Mass > 15000 && MathF.Abs(b.V) > 1.5f && q.Hs.Length > 0 && (B.Tick + b.Unit) % 10 == 0 && q.Has(fx, fz, .6f)) { L.Ram(B, id, new(fx, q.Y + 1, fz), V, b.Mass); break; } }
            var T = L.D.Trunk; int i0 = Cl((b.X - b.Hl - 1.5f + B.L.D.Border) / 4), i1 = Cl((b.X + b.Hl + 1.5f + B.L.D.Border) / 4), j1 = Cl((b.Z + b.Hl + 1.5f + B.L.D.Border) / 4); for (int j = Cl((b.Z - b.Hl - 1.5f + B.L.D.Border) / 4); j <= j1; j++) for (int i = i0; i <= i1; i++) for (int k = L.D.TrunkHead[j * L.D.Grid + i]; k >= 0; k = L.D.TrunkNext[k]) { if (L.Down(k)) continue; float dx = T[k * 3] - b.X, dz = T[k * 3 + 1] - b.Z, r = T[k * 3 + 2], w = dx * b.S + dz * b.C, u = dx * b.C - dz * b.S; if (MathF.Abs(u) < b.Hw + r && MathF.Abs(w) < b.Hl + r + .25f && push > 5.4e6f * 8 * r * r * r) L.Fell(B, k, b.S * dir, b.C * dir); } // 推倒直径 D 米的树要 5.4e6·D³ 牛（越野力学里的经验式，保险杠高一米左右；估计值）
        }
    }
}