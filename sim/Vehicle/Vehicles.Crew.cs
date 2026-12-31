using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 弃了车、在地上跑的车组。不占士兵编号，画面从 Vehicles.Bail 读
public sealed class Bailer { public float X, Y, Z, Px, Py, Pz, Dir, Pdir, V, T, H, Rn, Ox, Oz, ShotT = -99; public int Un, Man, Pi, St = -1, N; public byte Fac; public bool Hurt; public float Blk; public List<Vector2> P; } // St：−1 还没钻出来 0 跑 1 蹲着 2 3 倒下（朝前、朝后）；H 从多高的地方跳下来；Man 是第几个乘员；T 进入这个状态的时间

// 车组：谁顶谁的班、着火、弃车、修履带；车毁；残骸烧着、炮弹在里头响；弃车的人往回跑，跑不掉的拔手枪。规格 4.5 到 4.8 节
public sealed partial class Vehicles
{
    public readonly List<Bailer> Bail = [];

    // ---------- 一下打完以后收拾后果 ----------
    void After(VehRec v, ref Harm H, bool ok, bool big, float ca, bool jet, ref Rand r)
    {
        if (v.Dead) return; float t = B.T; int n = v.Alive_, N = v.Cs.Length; var V = v.Ty.V; if ((H.Parts & PEng) != 0 && v.Eng > 1) Halt(v, "发动机打坏了"); else if ((H.Parts & PTrn) != 0 && v.Trn > 1) Halt(v, "传动打坏了");
        if (H.Amm && V.Blow) { H.Amm = false; int g = v.Ty.Gun; if (g >= 0 && !v.Wp[g].Ko) { v.Wp[g].Ko = true; B.Say(new Ev { T = EvT.Cookoff, P = v.World(new(0, v.Ty.Top, -v.Hl * .4f)), A = v.U.Id, B = 1, F = 5, Fac = v.U.Fac }); Msg(v, "弹药舱中弹，泄爆板喷了出去，车组没事"); } }     // 弹药和车组隔开，顶上有泄爆板：炮弹烧光了，人没事
        if (H.Amm && r.P(.26f)) { for (int i = 0; i < N; i++) if (v.Cs[i] > 0 && r.P(.93f)) Man(v, i, true, ref H, ref r); Die(v, 3); return; }
        if (H.Amm) H.Fire = 3; if (H.Fire > 0 && v.FirT < 0) { v.FirT = v.FireT = t; v.FirS = H.Fire; v.FirQ = false; v.Burning = true; v.OutT = t + (H.Fire == 3 ? .8f : 1.6f) + r.F() * 2.2f; B.Say(new Ev { T = EvT.Fire, P = v.World(new(0, v.Hh, v.Ty.Eng.On ? (v.Ty.Eng.Z0 + v.Ty.Eng.Z1) / 2 : 0)), A = v.U.Id, F = 1, Fac = v.U.Fac }); }
        if (H.Dead > 0) Fill(v, ref r); v.Cond(); if (n < 1) { Die(v, (byte)(H.Fire > 0 ? 2 : 1)); return; } if ((big || H.Dead > 0 || H.Fire > 0) && (H.Parts | H.Dead | H.Fire) != 0) Tell(v, H);
        // 要不要弃车：穿了几回、死了几个、还动不动得了、炮还能不能打。冷战的车挨一发火箭筒多半还能接着打：射流细，只伤正对的那一处
        if (v.OutT >= 0) return; float lost = 1 - (float)n / N; bool sm = V.Cw && jet && ca < 100, gun = true; for (int i = 0; i < v.Wp.Length; i++) if (!v.Wp[i].Ko && (v.Ty.Cal <= 0 || V.W[i].K == 'g')) gun = false;
        float p = ok && big ? (sm ? .06f : .24f) + (sm ? .12f : .20f) * MathF.Max(0, v.Pen - 1) + .55f * lost + (v.Immobile ? .14f : 0) + (gun && v.Wp.Length > 0 ? .22f : 0) : (H.Dead > 0 ? .55f * MathF.Pow(lost, 1.4f) + (v.Immobile ? .12f : 0) : 0) + (ok ? .05f * v.Pen : 0); if (n == 1 && N > 2) p = MathF.Max(p, .9f); if (H.Big) p = .95f; if (p > 0 && r.P(p)) v.OutT = t + 1.2f + r.F() * 2.5f;
    }
    void Msg(VehRec v, string s) => ((VehBrain)v.U.Brain).Msg(s);
    void Tell(VehRec v, in Harm H)
    {
        var s = new System.Text.StringBuilder(); void Add(string q) { if (s.Length > 0) s.Append('，'); s.Append(q); } bool w = v.Ty.V.Whl; if ((H.Parts & PGun) != 0) Add(v.Ty.Cal > 0 ? "主炮打坏" : "武器打坏"); if ((H.Parts & PRing) != 0) Add("炮塔卡死"); if ((H.Parts & PEng) != 0) Add(v.Eng > 1 ? "发动机打坏" : "发动机受损"); if ((H.Parts & PTrn) != 0) Add(v.Trn > 1 ? "变速箱打坏" : "变速箱受损");
        if ((H.Parts & PL) != 0) Add(w ? v.TrackL > 1 ? "左轮被打掉" : "左轮漏气" : v.TrackL > 1 ? "左履带被打断" : "左履带受损"); if ((H.Parts & PR) != 0) Add(w ? v.TrackR > 1 ? "右轮被打掉" : "右轮漏气" : v.TrackR > 1 ? "右履带被打断" : "右履带受损"); if ((H.Parts & POpt) != 0) Add("瞄准镜碎了");
        if (H.Dead > 2) Add(H.Dead + " 名乘员阵亡"); else if (H.Dead > 0) for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] == 0 && v.CsT[i] == B.T) Add(v.Ty.S[i].Name + "阵亡"); if (H.Fire > 0) Add("起火"); if (s.Length > 0) B.Say(new Ev { T = EvT.Msg, S = v.U.Name + "：" + s, A = v.U.Id, Fac = v.U.Fac, P = v.Pos });
    }

    // 顶班：要紧的座位先补，从最不要紧的座位上抽人。在车里爬过去要 5 到 10 秒，车身和炮塔之间更慢
    void Fill(VehRec v, ref Rand r)
    {
        var T = v.Ty; int n = v.Hd.Length; for (int k = 0; k <= 12; k++) for (int s = 0; s < n; s++)
            {
                if (T.S[s].K != k || !T.Needed[s] || v.Hd[s] >= 0 && v.Cs[v.Hd[s]] > 0) continue; if (!T.S[s].Drv && !T.S[s].Cmd) { bool use = false; for (int i = 0; i < v.Wp.Length; i++) if ((T.SeatOf[i] == s || T.Loader[i] == s) && !v.Wp[i].Ko) use = true; if (!use) continue; }
                int b = -1; for (int q = 0; q < n; q++) { int c = v.Hd[q]; if (q == s || c < 0 || v.Cs[c] == 0 || T.S[q].K <= k) continue; if (b < 0 || T.S[q].K > T.S[b].K) b = q; } if (b < 0) continue; int m = v.Hd[b]; v.Hd[b] = -1; v.Hd[s] = (sbyte)m; v.At[m] = (sbyte)s; v.Rdy[s] = B.T + (T.S[b].Tu >= 0 == T.S[s].Tu >= 0 ? 5 : 9) + r.F() * 5;
            }
    }

    // ---------- 每刻：着火、弃车、修履带 ----------
    public void Crew(VehBrain b)
    {
        var v = b.R; var u = b.U; float t = B.T; if (v.FirT >= 0) { v.Soot = MathF.Min(1, v.Soot + C.DT * .05f); if (v.FirS == 2 && !v.FirQ && t - v.FirT > .8f) { v.FirQ = true; if (B.Rng(u.Id, Use.Crew).P(.22f)) { v.FirT = v.FireT = v.OutT = -1; v.Burning = false; v.Eng = 2; Halt(v, "发动机报废"); v.Cond(); b.Msg("的火扑灭了，发动机报废"); B.Say(new Ev { T = EvT.FireOut, A = -1, C = u.Id, P = v.Pos, Fac = u.Fac }); return; } } }     // 发动机的小火有时压得住
        if (v.OutT >= 0 && t > v.OutT) { bool f = v.FirT >= 0; var r = B.Rng(u.Id, Use.Crew, 1); if (f) { var H = new Harm(); for (int i = 0; i < v.Cs.Length; i++) if (v.Cs[i] > 0 && r.P((v.FirS == 3 ? .20f : .09f) * (v.Cs[i] == 1 ? 1.8f : 1))) Man(v, i, true, ref H, ref r); } Die(v, (byte)(f ? 2 : 4)); return; }                       // 从火里爬出来，有人出不来
        if ((B.Tick + u.Id) % 30 != 0) return; int n = v.Alive_; bool no = v.Wp.Length > 0, hard = v.Immobile && (v.Eng > 1 || v.Trn > 1), near = false, close = false, inf = false; foreach (var p in v.Wp) if (!p.Ko) no = false; foreach (var c in u.Near) { if (c.D > 150) break; if (!c.L) continue; close |= c.D < 70; near |= c.D < 140; inf |= c.E.Veh == null; }
        // 没有能打的武器又动不了，或者人手太少：撑一会儿就走
        if (v.OutT < 0 && (no && (v.Immobile || n < 2) || n == 1 && v.Cs.Length > 2 || hard && close && v.Pen >= 1)) { v.Abn += .5f; if (v.Abn > (no ? 6 : 14)) v.OutT = t + .5f; } else v.Abn = 0;
        // 履带断了：没人盯着打就下去接，要两分钟上下
        if (v.Immobile && !hard && (v.TrackL > 1 || v.TrackR > 1)) { bool safe = t - v.HitT > 12 && !near && n >= 2; v.Fixing = safe && v.Rep > 4; if (safe) { v.Rep += .5f * (n > 3 ? 1.25f : 1); if (v.Rep > (v.Ty.V.Whl ? 60 : 85) * (v.TrackL > 1 && v.TrackR > 1 ? 1.8f : 1)) { if (v.TrackL > 1) v.TrackL = 0; if (v.TrackR > 1) v.TrackR = 0; v.Immobile = false; v.Halt = null; v.Rep = 0; v.Fixing = false; v.Cond(); b.Msg(v.Ty.V.Whl ? "换好了轮子，又能动了" : "接好了履带，又能动了"); } } } else v.Fixing = false;
        v.Btn = inf || t - v.HitT < 14 || t - v.NearT < 10 || u.Sup > 25; if (v.Pried && !inf) v.Pried = false;                                                                       // 车长探不探头；没人了就把舱盖合上
    }

    // ---------- 车毁 ----------
    void Die(VehRec v, byte why)
    {
        if (v.Dead) return; var u = v.U; float t = B.T; var r = B.Rng(u.Id, Use.Crew, 2); bool amm = why == 3, fire = why is 2 or 3 || why == 1 && r.P(.25f); v.Dead = true; v.DeadT = t; v.Why = why; v.Immobile = true; v.Sp = 0; v.OutT = -1; v.Way = null; v.Mob = 0; v.Hp = 0; v.Yaw = 0; _bm = v.ByMan; _bu = v.ByUnit; _bf = v.ByFac; _bx = v.FromX; _bz = v.FromZ; _bc = why == 2 ? Cause.Fire : amm ? Cause.Blast : Cause.Ball;
        v.Burning = fire; if (fire) { if (v.FireT < 0) v.FireT = t; v.FireEnd = t + 90 + r.F() * 120; v.Soot = MathF.Max(v.Soot, .4f); if (!amm && v.Ty.Cal >= 37 && r.P(.38f)) v.CookT = t + 5 + r.F() * 40; } else v.FireT = -1; B.Say(new Ev { T = EvT.HullDead, P = v.Pos, A = u.Id, B = v.ByUnit, C = why, F = v.Ty.Cal, G = fire ? 1 : -1, Fac = v.ByFac });
        if (amm) Cook(v, true); Spill(v, amm ? .92f : why == 2 ? .34f : why == 4 ? .04f : .22f); if (!amm) Leave(v, ref r); foreach (var f in B.Units) if (f != u && !B.Foe(u, f) && f.State == UState.Ok && f.Veh == null && f.Air == null && M0.Hyp(f.X - v.X, f.Z - v.Z) < 70) f.Dm(Why.Tank, 4);
        v.WreckId = B.Cover.Wreck(v.X, v.Z, v.Dir, v.Ty.V.Len, v.Ty.V.Wid, v.Ty.Top); for (int i = u.O; i < u.O + u.N0; i++) B.Hurt(i, Outcome.Dead, _bc, v.ByMan, v.ByUnit, v.ByFac, v.FromX, v.FromZ);
    }
    // 弹药殉爆：炮塔掀飞，旁边的人遭殃。这一下不算谁打的
    void Cook(VehRec v, bool all)
    {
        string k = all ? "heat_xl" : "at_big"; if (!B.Ph.BurstBy.TryGetValue(k, out var d)) throw new InvalidOperationException($"bursts.json 里没有 {k}"); var p = v.World(new(0, v.Ty.Top * .6f, 0)); B.Phys.Explode(new Boom { P = p, V = Vector3.UnitY, Burst = (short)d.Id, Man = -1, Un = -1, In = -1, Fac = 255 }); if (v.Ty.U.Length > 0 && v.TossT < 0) v.TossT = B.T; v.Soot = 1; B.Say(new Ev { T = EvT.Cookoff, P = p, A = v.U.Id, F = all ? 25 : 9, G = v.TossT == B.T ? 1 : 0, Fac = v.U.Fac });
    }
    void Hulk(VehBrain b)
    {
        var v = b.R; if (!v.Burning) return; float t = B.T; if (v.CookT >= 0 && t > v.CookT) { v.CookT = -1; Cook(v, false); } v.Soot = MathF.Min(1, v.Soot + C.DT * .02f); if (t > v.FireEnd) { v.Burning = false; B.Say(new Ev { T = EvT.FireOut, A = -1, C = v.U.Id, P = v.Pos, Fac = v.U.Fac }); }
    }

    // ---------- 弃车的人 ----------
    void Leave(VehRec v, ref Rand r)
    {
        var T = v.Ty; int n = 0; List<Vector2> way = null; float x0 = v.X, z0 = v.Z; for (int i = 0; i < v.Cs.Length; i++)
        {
            if (v.Cs[i] == 0) continue; int sd = n % 2 == 1 ? 1 : -1; bool back = n % 3 == 2; float lx = back ? r.F() - .5f : sd * (T.V.Wid / 2 + .55f), lz = back ? -T.V.Len / 2 - .6f : (r.F() - .6f) * T.V.Len * .45f; var w = v.World(new(lx, 0, lz));
            if (way == null) { var F = B.Fac[v.U.Fac]; float dx = F.HomeX - v.X, dz = F.HomeZ - v.Z, l = MathF.Max(1, M0.Hyp(dx, dz)), q = MathF.Min(l, 70 + r.F() * 70); way = B.Nav.Path(NavC.Foot, w.X, w.Z, Math.Clamp(v.X + dx / l * q, 25 - B.Half, B.Half - 25), Math.Clamp(v.Z + dz / l * q, 25 - B.Half, B.Half - 25)); }
            float a = MathF.Atan2(w.X - v.X, w.Z - v.Z); Bail.Add(new Bailer { X = w.X, Z = w.Z, Px = w.X, Pz = w.Z, Y = B.L.Y(w.X, w.Z), Py = B.L.Y(w.X, w.Z), Dir = a, Pdir = a, T = B.T + .4f + n * (.55f + r.F() * .5f), H = back ? .5f : T.V.Hgt * .62f, Rn = r.F(), Ox = r.F() - .5f, Oz = r.F() - .5f, Un = v.U.Id, Man = i, Fac = v.U.Fac, Hurt = v.Cs[i] == 1, P = way }); n++;
        }
        if (n > 0) B.Say(new Ev { T = EvT.Bail, P = v.Pos, A = v.U.Id, B = n, Fac = v.U.Fac });
    }
    // 飞机上下来的人：迫降的、跳伞落地的。x z 是站的地方，过 delay 秒开始往自家那边跑
    public void Eject(Unit u, int man, float x, float z, float dir, bool hurt, float delay)
    {
        var F = B.Fac[u.Fac]; var r = B.Rng(u.O + man, Use.Crew, 21); float dx = F.HomeX - x, dz = F.HomeZ - z, l = MathF.Max(1, M0.Hyp(dx, dz)), q = MathF.Min(l, 70 + r.F() * 70), y = B.L.Y(x, z); var way = B.Nav.Path(NavC.Foot, x, z, Math.Clamp(x + dx / l * q, 25 - B.Half, B.Half - 25), Math.Clamp(z + dz / l * q, 25 - B.Half, B.Half - 25)); Bail.Add(new Bailer { X = x, Z = z, Px = x, Pz = z, Y = y, Py = y, Dir = dir, Pdir = dir, T = B.T + delay, H = .6f, Rn = r.F(), Ox = r.F() - .5f, Oz = r.F() - .5f, Un = u.Id, Man = man, Fac = u.Fac, Hurt = hurt, P = way });
    }
    void Runners()
    {
        float t = B.T; for (int q = 0; q < Bail.Count; q++)
        {
            var o = Bail[q]; o.Px = o.X; o.Py = o.Y; o.Pz = o.Z; o.Pdir = o.Dir; if (o.St < 0) { if (t >= o.T) { o.St = 0; o.T = t; } continue; } if (o.St > 1) continue; bool gun = t - o.ShotT < 1.2f;
            if (o.St == 0 && !gun)
            {
                if (o.Pi >= o.P.Count || t - o.T > 45) { o.St = 1; o.T = t; o.V = 0; } else
                {
                    var p = o.P[o.Pi]; float k = o.Pi == o.P.Count - 1 ? 50 : 6, dx = p.X + o.Ox * k - o.X, dz = p.Y + o.Oz * k - o.Z; if (dx * dx + dz * dz < 2.6f) o.Pi++; else
                    {
                        o.Dir = M0.Wrap(M0.To(o.Dir, MathF.Atan2(dx, dz), 5 * C.DT)); o.V += Math.Clamp((o.Hurt ? 2.1f : 3.5f + .5f * o.Rn) - o.V, -4 * C.DT, 3 * C.DT); float nx = o.X + MathF.Sin(o.Dir) * o.V * C.DT, nz = o.Z + MathF.Cos(o.Dir) * o.V * C.DT; int box = B.L.InBox(nx, nz, .3f); if (box >= 0 && B.L.Boxes[box].Lo > 1 || B.L.Wet(nx, nz)) box = B.L.Wet(nx, nz) ? 0 : -1;
                        if (box >= 0) { o.Dir = M0.Wrap(o.Dir + .9f * C.DT * (o.Rn < .5f ? -6 : 6)); if ((o.Blk += C.DT) > 6) { o.St = 1; o.T = t; o.V = 0; } } else { o.X = nx; o.Z = nz; o.Y = B.L.Y(nx, nz); }
                    }
                }
            }
            if ((B.Tick + q) % 20 == 0) Hunted(o, q);
        }
    }
    // 每秒一次：跑在空地上照样会被打倒；追到跟前的一刀砍了；有枪的人被逼急了会还手
    void Hunted(Bailer o, int q)
    {
        var r = B.Rng(q, Use.Crew, 7); int c = -1; float cd = 30 * 30; foreach (int i in B.Grid.Around(o.X, o.Z, 30)) { if (!B.Foe(o.Fac, B.Units[B.M.Un[i]].Fac) || B.M.In[i] >= 0) continue; float dx = B.M.X[i] - o.X, dz = B.M.Z[i] - o.Z, d = dx * dx + dz * dz; if (d < cd) { cd = d; c = i; } }
        if (c >= 0) { cd = MathF.Sqrt(cd); if (cd < 1.8f && r.P(.55f)) { Drop(o, ref r); return; } if (o.N < 14 && (o.St == 1 || o.Rn < .45f || cd < 5) && Pistol(o) is { } w) { var from = new Vector3(o.X, o.Y + (o.St == 1 ? 1 : 1.4f), o.Z); var to = new Vector3(B.M.X[c], B.M.Y[c] + 1.1f, B.M.Z[c]); if (B.L.LosY(from.X, from.Z, from.Y, to.X, to.Z, to.Y) && B.Phys.Aim(w.Ammo, from, to, default, false, out var v, out _)) { float s = r.P(w.Pa * .8f) ? w.Sa : w.Su, sp = v.Length(); v = Vector3.Normalize(v) + new Vector3(r.Gauss(), r.Gauss(), r.Gauss()) * s; v = Vector3.Normalize(v) * sp; B.Phys.Fire(new Shot { P = from + Vector3.Normalize(v) * .6f, V = v, Ammo = (short)w.Ammo.Id, Man = -1, Un = o.Un, Tgt = B.M.Un[c], Fac = o.Fac, SkipVeh = o.Un, SkipBox = -1 }); o.ShotT = B.T; o.N++; o.V = 0; o.Dir = MathF.Atan2(to.X - o.X, to.Z - o.Z); B.Say(new Ev { T = EvT.Shot, P = from, V = v, A = o.Un, B = -100 - q, C = w.Ammo.Id, Fac = o.Fac }); } } }
        foreach (var e in B.Units) { if (!B.Foe(o.Fac, e.Fac) || !e.Fights || e.Cls is Cls.Air or Cls.Gen || e.Guns != null && !e.K.Mg || e.Sup > 70 || !e.Will || e.RideIn >= 0 || e.K.Range <= 0) continue; float d = M0.Hyp(e.X - o.X, e.Z - o.Z); if (d > MathF.Min(200, e.K.Range)) continue; if (r.P(.022f * MathF.Exp(-d / 75) * (e.K.Mg ? 2.2f : 1) * (o.St == 1 ? .35f : 1) * (e.Cover > .3f || d < 120 ? 1 : .7f)) && B.L.LosY(e.X, e.Z, B.L.Y(e.X, e.Z) + 1.4f, o.X, o.Z, o.Y + 1)) { Drop(o, ref r); return; } }
    }
    readonly WeaponDef[] _pst = new WeaponDef[256]; readonly bool[] _pstQ = new bool[256];
    WeaponDef Pistol(Bailer o) { int f = o.Fac; if (!_pstQ[f]) { _pstQ[f] = true; _pst[f] = B.Ph.ArmWeapon("pst", B.Units[o.Un].K.Nat ?? PhysDb.NatOf(B.Units[o.Un].K)); } return _pst[f]; }
    void Drop(Bailer o, ref Rand r) { if (o.St > 1) return; o.St = r.P(.5f) ? 2 : 3; o.T = B.T; o.V = 0; B.Say(new Ev { T = EvT.Scream, P = new(o.X, o.Y, o.Z), A = o.Un, Fac = o.Fac }); }
    void Shake(Vector3 p, float R, float w) { for (int q = 0; q < Bail.Count; q++) { var o = Bail[q]; if (o.St is not (0 or 1)) continue; float d = M0.Hyp(o.X - p.X, o.Z - p.Z); if (d >= R) continue; var r = B.Rng(q, Use.Crew, 11); if (r.P(.7f * (1 - d / R))) Drop(o, ref r); } }
}
