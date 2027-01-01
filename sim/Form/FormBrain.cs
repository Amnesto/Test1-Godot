using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public static partial class Registry
{
    static partial void Form() => Battle.Brains.Add((b, u) =>
        u.K.Modern ? null : u.Big != BigK.No ? new BigBrain(b, u) :
        u.Cls == Cls.Art ? new BatteryBrain(b, u) :
        u.Cls is Cls.Inf or Cls.Cav or Cls.Gen ? new FormBrain(b, u) : null);
}

// 全场共用的：哪里有墙有水（16 米一格），各方溃兵往哪儿跑
public sealed partial class Battle { internal FormField FormF => _formF ??= new FormField(this); FormField _formF; }
sealed class FormField
{
    const int N = 136; const float Org = 1088; /* 格子从 -1088 米铺起；算格号和算格心都用它，别再写死数字 */ readonly Battle B; readonly byte[] _hz = new byte[N * N]; int _ver = -1, _tick = -1; float _t = -9; readonly NavFlow[] _flee; readonly float[] _fleeT; bool _busy; readonly float[] _dg = new float[N * N]; public readonly Unit[] FortU; public readonly bool[] Ele; public readonly short[] In;   // FortU 谁守着哪座院子；Ele 哪一方有大象（自家的马闻惯了，不怕）；In 这一刻开始时每人在哪座房子里（并行阶段只许看这一份）
    const int FlowKinds = 3; // 步兵、骑马、战车的可通行地面不同
    public FormField(Battle b) { B = b; _flee = new NavFlow[b.Fac.Count * FlowKinds]; _fleeT = new float[_flee.Length]; Array.Fill(_fleeT, -99); FortU = new Unit[b.L.D.Forts.Length]; In = new short[b.M.N]; Ele = new bool[b.Fac.Count]; foreach (var f in b.Fac) foreach (var u in f.Units) if (u.Big == BigK.Elephant) Ele[f.I] = true; Mark(); }
    static int C(float v) => Math.Clamp((int)((v + Org) * .0625f), 0, N - 1);
    void Disc(float x, float z, float r) { for (int j = C(z - r); j <= C(z + r); j++) for (int i = C(x - r); i <= C(x + r); i++) _hz[j * N + i] = 1; }
    // 20 米以内有没有挡路的东西。没有就不用查
    public bool Hz(float x, float z) => _hz[C(z) * N + C(x)] != 0;
    void Mark()
    {
        Array.Clear(_hz); var L = B.L; _ver = B.Nav.Version; _t = B.T; foreach (var q in L.Boxes) if (!q.Gone && q.Lo <= 0) Disc(q.X, q.Z, q.R + 20); foreach (var f in L.D.Forts) for (int j = C(f.Z0 - 24); j <= C(f.Z1 + 24); j++) for (int i = C(f.X0 - 24); i <= C(f.X1 + 24); i++) _hz[j * N + i] = 1;
        for (float z = 2 - L.D.Border; z < L.D.Border; z += 8) for (float x = 2 - L.D.Border; x < L.D.Border; x += 8) if (L.Wet(x, z)) Disc(x, z, 26); foreach (var u in B.Units) if (u.Cls == Cls.Veh && u.Here) Disc(u.X, u.Z, 24);
    }
    // 每刻一次，串行：第一支想事情的队伍来叫
    public void Step() { if (_tick == B.Tick) return; _tick = B.Tick; _busy = false; Array.Copy(B.M.In, In, In.Length); if (_ver != B.Nav.Version && B.T - _t > 2 || B.T - _t > 20) Mark(); }
    // 往家跑的方向图：敌人扎堆的地方绕开。每刻最多算一张，20 秒以后重算
    public NavFlow Flee(Unit u)
    {
        int kind = u.Big == BigK.Chariot ? 2 : u.Horse ? 1 : 0;
        int k = u.Fac * FlowKinds + kind; if (_flee[k] != null && B.T - _fleeT[k] < 20 || _busy) return _flee[k]; _busy = true; _fleeT[k] = B.T; Array.Clear(_dg);
        foreach (var e in B.Units) { if (!B.Foe(u, e) || e.State != UState.Ok || !e.Here || e.Cls is Cls.Air or Cls.Gen) continue; float w = MathF.Min(1, e.N / 50f + (e.Veh != null || e.Big != BigK.No ? 1 : 0)); for (int j = C(e.Z - 90); j <= C(e.Z + 90); j++) for (int i = C(e.X - 90); i <= C(e.X + 90); i++) { float d = M0.Hyp(i * 16 + 8 - Org - e.X, j * 16 + 8 - Org - e.Z); if (d < 90) _dg[j * N + i] = MathF.Min(6, _dg[j * N + i] + w * 4 * (1 - d / 90)); } }
        var f = B.Fac[u.Fac]; return _flee[k] = B.Nav.Flee(kind == 2 ? NavC.Chariot : kind == 1 ? NavC.Horse : NavC.Foot, f.HomeX, f.HomeZ, q => 1 + _dg[C(B.Nav.Cz(q)) * N + C(B.Nav.Cx(q))]);
    }
}

// 1914 年以前成队列打仗的步兵、骑兵和将领。规则照网页版 sim.js、tac.js 移植，每秒 10 次改成 20 次；打没打中、伤不伤人由物理引擎说了算。
// Think 串行：命令、走到哪、朝哪、士气；Men 并行：每个人走自己的位置；Act 并行：放枪、掷、砍
public sealed partial class FormBrain : Brain
{
    // 每个兵的队列数据，下标是 人号 − U.O。Mo：0 站定 1 迈步走 2 小步向前 3 左侧步 4 右侧步 5 后退
    struct Fm { public short S; public byte Mo, Vk, Hit, Chg, Own; public float Wt, Tw, Ng, Dl, Jx, Jz, Spd, Vx, Vz, Bk, Bx, Bz; public int Vt; }
    struct Slot { public float A, B, Ang; public short R; }                              // 阵位：左 A 前 B，朝向相对全队，第几排
    readonly Fm[] F; Slot[] S = []; int SN; readonly KindPhys P; readonly Kind K; readonly WeaponDef W, Th; readonly FormField Q; readonly bool Bow, Gun, Jav;   // W 远射武器 Th 冲锋前掷的重标枪；Bow 弓弩（能抛射）Gun 火药枪 Jav 投枪
    readonly float Cas; readonly short _sab = -1;                                                       // _sab 枪骑兵贴身以后拔出来的刀
    internal float ChT, SqT = -99, Kite, PinT = -99, Mt, Scare, Sn; internal int _bola; Unit _bolaE; internal int PinN, PinU = -1, Fort = -1, House = -1;                                             // ChT 冲锋的劲头还剩几秒；SqT 什么时候结成方阵；Kite 骑射手拉开的时间；PinT 被标枪钉住到什么时候；Mt 萨里沙阵绞杀了多久；Scare 被马队吓着还剩几秒；Sn 马腿被流星索缠住几成；_bola 这一刻自己有几发缠上了 _bolaE
    float _dis, _eng, _lx = float.NaN, _lz, _ld, _wx, _wz, _tc, _gv = 1, _goT, _fa, _kT, _kd, _ndT = -99, _mp = float.NaN, _arrT = -99; bool _going, _mov, _needForm, _snake, _close, _can, _busy, _relay; int _asg, _shrink, _gc, _g0, _shocked = -1, _darts; float _gx = float.NaN, _gz;

    public FormBrain(Battle b, Unit u) : base(b, u)
    {
        K = u.K; P = b.Ph.Of(K); F = new Fm[u.N0]; Q = b.FormF; var w = P.Weapon >= 0 ? b.Ph.Weapons[P.Weapon] : null; if (K.Range > 0) W = w; else if (K.Pil > 0) Th = w; Jav = K.Jn > 0; Bow = W != null && !Jav && W.Ammo.V0 < 150; Gun = W != null && W.Ammo.V0 >= 150; Cas = P.CasK; _darts = (int)K.Jn * u.N0; if (u.Horse && P.Melee >= 0 && b.Ph.Melees[P.Melee].ReachMin > 0 && b.Ph.MeleeBy.TryGetValue("sabre", out var sb)) _sab = (short)sb.Id;
        for (int i = 0; i < u.N0; i++) { var r = new Rand(b.Seed, 0, u.O + i, Use.Setup); ref var f = ref F[i]; f.Jx = r.F() - .5f; f.Jz = r.F() - .5f; f.Spd = 1; f.S = (short)i; }
    }
    NavC Cl => U.Horse ? NavC.Horse : U.Form == Form.Skirm ? NavC.Skirm : NavC.Foot;
    bool Garr => Fort >= 0 && U.Form == Form.Garrison;

    public override void Deploy()
    {
        var s = Spec(); bool lodge = false; if (U.Cls == Cls.Inf) { if (s.Fort >= 0 && s.Fort < B.L.D.Forts.Length) { Fort = s.Fort; lodge = true; } else if (U.Form == Form.Garrison && (Fort = Rooms.YardAt(B.L, U.X, U.Z, 6)) >= 0) lodge = true; }
        U.Form = lodge ? Form.Garrison : Legal(U.Form) ? U.Form : Form.Line; if (!lodge) { B.Nav.Snap(Cl, ref U.X, ref U.Z); }
        U.Files = DefFiles(U.Form); _path = null; _sqz = null; Layout(); if (!lodge) { Ground(); Fit(); }
        for (int i = 0; i < U.N0; i++) { F[i].S = (short)i; ref var p = ref S[Math.Min(i, SN - 1)]; U.Spot(p.A, p.B, out float x, out float z); int m = U.O + i; B.M.X[m] = x; B.M.Z[m] = z; B.M.Dir[m] = M0.Wrap(U.Dir + p.Ang); if (U.Horse) B.M.Mnt[m] = Mount.Horse; if (!lodge) B.Bodies.DeployTrunks(m); }
        if (Fort >= 0) FortIn(); U.Want = U.Dir; U.Still = 9; _lx = U.X; _lz = U.Z; _ld = U.Dir; if (s.House >= 0 && U.Cls == Cls.Inf) Lodge(s.House, true);
    }
    UnitSetup Spec() { var f = B.Fac[U.Fac].Units; for (int i = 0; i < f.Count; i++) if (f[i] == U) return B.Setup.Factions[U.Fac].Units[i]; return new UnitSetup(); }
    bool Legal(Form f) => f switch { Form.Line or Form.Column => true, Form.Square => U.Cls == Cls.Inf && !K.NoSq, Form.Skirm => U.Cls == Cls.Inf && K.Skirm > 0, _ => false };

    // 每个人离自己的阵位多远（米）：平均、最大。给测试和画面用
    public (float mean, float max) SlotErr() { float s = 0, x = 0; int n = 0; var (sn, cs) = MathF.SinCos(U.Dir); for (int i = 0; i < U.N0; i++) { int m = U.O + i, q = F[i].S; if (B.M.Alive[m] != 1 || q >= SN) continue; float d = M0.Hyp(U.X + cs * S[q].A + sn * S[q].B - B.M.X[m], U.Z - sn * S[q].A + cs * S[q].B - B.M.Z[m]); s += d; x = MathF.Max(x, d); n++; } return n > 0 ? (s / n, x) : (0, 0); }

    public string Road() { if (_path == null) return "没有路线"; var s = $"第 {_pi}/{_path.Count} 段："; for (int i = _pi; i < Math.Min(_path.Count, _pi + 3); i++) s += $" ({_path[i].X:0},{_path[i].Z:0}){(_path[i].G != null ? $"[{_path[i].G.K} 宽{_path[i].G.Gap:0} 长{_path[i].G.L:0} {_path[i].End}]" : "")}"; return s + (_sqz != null ? " 收拢" : ""); }
    public string Peek(int i) { ref var f = ref F[i]; int m = U.O + i, q = f.S; if (q >= SN) return ""; var (sn, cs) = MathF.SinCos(U.Dir); float dx = U.X + cs * S[q].A + sn * S[q].B - B.M.X[m], dz = U.Z - sn * S[q].A + cs * S[q].B - B.M.Z[m]; if (_snake && _tn > 0) { ref var k = ref _fr[Math.Min(_fr.Length - 1, q / Math.Max(1, U.Files))]; float o = S[q].B - k.Oz; dx = k.X + k.C * S[q].A + k.S * o - B.M.X[m]; dz = k.Z - k.S * S[q].A + k.C * o - B.M.Z[m]; } return $"{i} 位{q} 排{S[q].R} 位在({S[q].A:0.0},{S[q].B:0.0}) 差右{dx * cs - dz * sn:0.0} 前{dx * sn + dz * cs:0.0} 动{f.Mo} 等{f.Wt:0.0} 歇{f.Ng:0.0} 速{B.M.V[m]:0.0} 朝差{M0.Wrap(B.M.Dir[m] - U.Dir):0.0} {B.M.St[m]} 绕{f.Vk}{(f.Vk != 0 ? $"→({f.Vx - B.M.X[m]:0.0},{f.Vz - B.M.Z[m]:0.0})" : "")} 在({B.M.X[m]:0.0},{B.M.Z[m]:0.0}) 地{B.L.At(B.M.X[m], B.M.Z[m])}{(Q.Hz(B.M.X[m], B.M.Z[m]) ? " 近障碍" : "")} 位在({B.M.X[m] + dx:0},{B.M.Z[m] + dz:0})"; }

    // ---------- 命令 ----------
    public override bool Cmd(in Order o)
    {
        if (U.State != UState.Ok || U.N < 1) return false; switch (o.T)
        {
            case Ord.Move:
                {
                    Leave(); var q = Order.Of(Ord.Move); q.X = Math.Clamp(o.X, 10 - B.Half, B.Half - 10); q.Z = Math.Clamp(o.Z, -B.Half, B.Half); q.Dir = o.HasDir ? M0.Wrap(o.Dir) : M0.Hyp(o.X - U.X, o.Z - U.Z) > 1 ? MathF.Atan2(o.X - U.X, o.Z - U.Z) : U.Dir; q.HasDir = true; q.Face = o.Face; q.Run = o.Run; q.Files = o.Files; U.Order = q; U.Run = o.Run; U.Charge = false; U.Tgt = null; Kite = 0;
                    if (o.Files > 0 && U.Cls != Cls.Gen && U.Form is Form.Line or Form.Skirm or Form.Column) Reform(U.Form, Math.Clamp(o.Files, Math.Min(U.N, U.Cls == Cls.Inf ? 6 : 4), Math.Max(4, (int)MathF.Ceiling(U.N / (U.Form == Form.Column ? 3f : 1))))); if (U.Form == Form.Square) Reform(Form.Column); Plan(); return true;
                }
            case Ord.Attack:
                {
                    if (o.Target < 0 || o.Target >= B.Units.Count) return false; var e = B.Units[o.Target]; if (!e.Here || e.Cls == Cls.Air || !B.Foe(U, e)) return false; if (Garr) { U.Tgt = e; return true; }
                    Leave(); var q = Order.Of(Ord.Attack); q.Target = e.Id; q.Charge = o.Charge; q.Run = o.Run; U.Order = q; U.Charge = o.Charge || U.Cls == Cls.Cav && !Shoots || U.Cls == Cls.Gen || U.Cls == Cls.Inf && !Shoots || Shoots && Useless(e); Kite = 0; U.Run = o.Run || U.Charge && U.Cls != Cls.Inf; _path = null; _ap = null; if (U.Form == Form.Square) Reform(Form.Column); return true;
                }
            case Ord.Halt or Ord.Hold: Stop(); _path = null; U.Want = U.Dir; return true;
            case Ord.Form: if (!Legal(o.Form) || U.Cls == Cls.Gen || Garr) { if (!(Garr && Legal(o.Form))) return false; Leave(); } if (_sqz != null || _thin) { _sqzF = o.Form; _sqzN = o.Files > 0 ? o.Files : DefFiles(o.Form); return true; } if (o.HasDir && U.Order.T == Ord.Hold) U.Want = M0.Wrap(o.Dir); Reform(o.Form, o.Files); return true;
            case Ord.Garrison: return Billet(o);
            case Ord.Stance: if (o.V == (int)Pose.Prone && !U.Horse) { _down = !_down; return true; } return false;
            default: return false;
        }
    }
    bool Shoots => W != null && !U.Spent;
    // 打它几乎没用（装甲车）：别站着放枪，要么不打，要么围上去
    bool Useless(Unit e) => e.Veh != null && W != null && B.Phys.Expect(W, e, 50) < .002f;
    void Stop() { U.Order = Order.Of(Ord.Hold); U.Charge = false; U.Run = false; Kite = 0; }

    // ---------- 每刻一次 ----------
    // 最近的还站着的敌人（飞机不算）
    Contact Nearest() { foreach (var c in U.Near) if (c.E.Here && c.E.Cls != Cls.Air && c.E.RideIn < 0) return c; return default; }
    public override void Think()
    {
        Q.Step(); float dt = C.DT, t = B.T; U.Dis = _dis; U.Engaged = _eng; U.Recent *= .99247f; U.Shock *= .98489f; if (ChT > 0) ChT -= dt; if (_tc > 0) _tc -= dt; Press(); if (B.Tick % 10 == U.Id % 10) Ground();
        if (_shrink > 0) { U.Files = _shrink; _shrink = 0; Layout(); _asg |= 1; } if (_relay) { _relay = false; Layout(); _asg |= 1; }
        if (U.State == UState.Rout) { Flee(); if (U.State == UState.Rout) Morale(); return; }
        SpreadGoals(); var foe = Nearest(); var u = U; var o = u.Order;
        // 骑射手站着也不会傻等：被人扑上来就自己拉开
        if (u.HorseArcher && Shoots && o.T == Ord.Hold && u.Will && foe.E != null && foe.L && foe.E.Cls != Cls.Art && foe.E.State == UState.Ok && u.Engaged <= 0 && foe.D < (BigBrain.FastMount(foe.E) ? 110 : 38) * (Jav ? .55f : 1)) { var q = Order.Of(Ord.Attack); q.Target = foe.E.Id; u.Order = o = q; u.Charge = false; Kite = 0; }
        if (Th != null && (!u.Spent || ThT > 0)) Pilum(foe);
        float gx = float.NaN, gz = 0, gd = float.NaN, stop = 0; bool planned = false; if (o.T == Ord.Attack) Hunt(ref gx, ref gz, ref gd); else if (o.T is Ord.Move or Ord.Garrison && _path != null) { planned = true; March(ref gx, ref gz, ref gd); }
        o = u.Order; if (Garr) { u.Speed = 0; u.Still += dt; Pick(); Morale(); return; } if (HouseThink(ref gx, ref gz, ref gd)) { Pick(); Morale(); return; }
        if (!float.IsNaN(gx)) { Crumb(); if (!planned) { if (Way(gx, gz, out float ax, out float az)) { gx = ax; gz = az; if (M0.Hyp(gx - u.X, gz - u.Z) > 3) gd = MathF.Atan2(gx - u.X, gz - u.Z); } } else Narrow(_path, _pi); } else if (_sqz != null) Narrow(null, 0); if (u.Cls != Cls.Gen) Thin(planned && _path != null, foe.E != null ? foe.D : 999);
        if (u.Low) gx = float.NaN;                                          // 趴下了就走不动
        // 自动迎面：静止的步兵转向威胁
        if (float.IsNaN(gx) && float.IsNaN(gd))
        {
            gd = float.IsNaN(u.Want) ? u.Dir : u.Want; if (u.Will && u.Form != Form.Square && foe.E != null && foe.L && foe.D < (u.Cls == Cls.Inf ? 95 : 30) && u.Engaged <= 0) { float a = MathF.Atan2(foe.E.X - u.X, foe.E.Z - u.Z); if (MathF.Abs(M0.Wrap(a - gd)) > .6f) gd = a; }
            else if (u.Will && u.Cls == Cls.Inf && u.Tgt != null && u.Tgt.N > 0 && u.Form != Form.Square && u.Engaged <= 0) { float a = MathF.Atan2(u.Tgt.X - u.X, u.Tgt.Z - u.Z), d = MathF.Abs(M0.Wrap(a - gd)); if (d > .6f && d < 1.25f) gd = a; }
        }
        float vt = 0; if (!float.IsNaN(gx)) { float d = M0.Hyp(gx - u.X, gz - u.Z) - stop; vt = MathF.Min(MaxV(), MathF.Max(0, d) * 5 + .15f); float dis = u.Dis; vt *= !(u.Charge || Kite > 0) || u.Cls == Cls.Inf ? Math.Clamp(1.45f - dis * .32f, .12f, 1) : Math.Clamp(1.5f - dis * .10f, .4f, 1); if (float.IsNaN(gd)) gd = MathF.Atan2(gx - u.X, gz - u.Z); }
        if (ThT > .35f) vt = 0; if (u.Engaged > 0) vt *= u.Cls == Cls.Inf ? .35f : u.Charge ? .75f : 1;
        float da = M0.Wrap(gd - u.Dir), ad = MathF.Abs(da); bool mv = !float.IsNaN(gx) && vt > .3f, col = u.Form == Form.Column && u.Cls != Cls.Gen;
        if (u.Form == Form.Square) { }                                                  // 方阵四面都是正面，不转
        else if (u.Engaged > 0 || u.Cls == Cls.Gen) { float om = Math.Clamp(1.5f * MathF.Max(vt, 1.2f) / MathF.Max(u.Hw, 4), .10f, .9f) * dt; u.Dir = M0.Wrap(u.Dir + Math.Clamp(da, -om, om)); }
        else if (mv && col && ad < 1.9f) u.Dir = M0.Wrap(u.Dir + Math.Clamp(da, -.11f, .11f)); // 纵队：排头先拐，后面的人踩着前面的脚印跟上
        else if (ad > (mv ? .35f : u.Tgt != null && u.Cls != Cls.Cav ? .45f : .14f)) { if (!(_tc > 0) || ad > 1 && _tc < 1.8f) Face(gd); }
        else if (mv) { float om = .8f * vt / MathF.Max(u.Hw, 4) * dt; u.Dir = M0.Wrap(u.Dir + Math.Clamp(da, -om, om)); } // 横队走着微调：里侧的翼放慢，外侧的翼加快
        if (vt > 0 && !float.IsNaN(gx)) { float dx = gx - u.X, dz = gz - u.Z, d = MathF.Max(.001f, M0.Hyp(dx, dz)), s = MathF.Min(d, vt * dt) / d; u.X += dx * s; u.Z += dz * s; u.Still = 0; } else u.Still += dt;
        _snake = mv && col; if (_bent && mv) { _bent = false; _relay = true; } _gx = gx; _gz = gz; u.Speed += (vt - u.Speed) * .13397f; float work = 1 / Math.Clamp(_gv, .45f, 1) * (u.Cls == Cls.Inf ? u.Run ? .0088f : vt > .2f ? .0006f : 0 : u.Run ? u.Charge ? .010f : .0035f : 0); if (vt < .2f) work = 0; u.Fat = M0.Clamp01(u.Fat + (work + (u.Engaged > 0 ? .007f : 0) - (vt < .2f && u.Engaged <= 0 ? .0045f : 0)) * dt); // 跑着的马队停下来也喘得过来
        Pick(); Morale();
    }
}
