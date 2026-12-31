using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

[Flags] public enum By : byte { None = 0, Eye = 1, Radar = 2, Esm = 4, Sonar = 8, Air = 16, Mate = 32 }   // 怎么知道的；Mate 队友报来的
// 对一条船知道什么：估计的位置、航向、航速，误差多大（米，一个标准差）；At 最后一次知道它在哪是哪一步（−99999 从没见过）；Known 0 没有 1 有个东西 2 看出大小和类型 3 认出是谁。
// EyeAt 最后一次亲眼看到（眼睛、光学，飞机上看到也算）是哪一步：画面只在这时画真船，光靠声呐、电子侦察、超视距雷达知道的只画标记和误差圈。Sub 知道它在水下，Depth DepthErr 估计多深：能不能用炮打看这里，不看敌船的 Under
[StructLayout(LayoutKind.Auto)] public partial struct Contact { public float X, Z, Dir, V, Err, Depth, DepthErr; public int At, First, EyeAt; public By By; public byte Known; public bool Sub; }

// 一场海战。只排次序，不写规则；规则都在九个子系统里（SeaParts）。这个文件只有接口负责人能改
public sealed partial class SeaBattle
{
    public readonly SeaSetup Setup; public readonly SeaDb Db; public readonly SeaMap Map; public readonly SeaEnv Env; public readonly SeaParts Sys; public readonly SeaFac[] Fac; public readonly int Teams; public readonly SeaShip[] Ships; public readonly uint Seed; public readonly float R;
    public int Tick; public float T => Tick * SeaC.DT; public bool Serial;                         // Serial 全部单线程跑，用来核对
    public Vector3 Wind; public readonly float[] Ph = new float[Waves.N];                          // 这一步的风；这一步每道浪的相位，配 Env.Waves 用

    // 大块的状态。每条船的炮座、分舱是其中连着的一段
    public readonly Mnt[] Mounts; public readonly Comp[] Comps; public readonly Contact[] Know;    // Know[队 × 船数 + 船]
    public readonly Pool<SeaShot> Shots = new(8192); public readonly Pool<Torp> Torps = new(256); public readonly Pool<Msl> Msls = new(512); public readonly Pool<Craft> Planes = new(512); public readonly Pool<Mine> Mines = new(256); public readonly Pool<Charge> Charges = new(256); public readonly Pool<Cloud> Clouds = new(512); public readonly Pool<Raft> Rafts = new(256);
    public readonly Lot<Touch> Hits = new(64);                                                     // 这一步碰上的船：航行那一组在 Touch 里填，接舷、撞击照着用
    public readonly List<Ev> Events = new(1024);                                                  // 给画面的事件，快照拿走以后清掉
    public readonly List<SeaOrder> Log = []; readonly Queue<SeaOrder> _cmd = new(); int _replay;   // 执行过的命令（带步号），重放用

    public readonly SeaOut Main = new(); readonly SeaOut[] _out; Lot<Harm> _harm = new(256), _harmB = new(256); Harm[] _sort = new Harm[256]; readonly int[] _cnt; readonly SeaSys[] _sys; readonly SeaGang _gang; readonly Action<int> _look, _think, _arm, _move, _settle, _after;
    public bool Over; public int Winner = -2; public string Why; public int LastHarm;              // Winner 赢的队，−1 平局，−2 还没打完；LastHarm 上一次有人被敌人打伤是哪一步（自己着火、触礁不算）

    public SeaBattle(SeaSetup s, bool serial = false)
    {
        Setup = s; Serial = serial; Db = SeaDb.Get; Seed = s.Seed; R = s.R; Env = new SeaEnv(s); Wind = Env.Wind; Map = SeaMap.Get(Db.Map.GetValueOrDefault(s.Map) ?? Db.Maps[0], R); Sys = SeaParts.Make(); _sys = Sys.All; _gang = new SeaGang(); foreach (var q in _sys) q.B = this;
        int nf = s.Fleets.Count; if (nf < 1 || nf > SeaC.MaxFac) throw new Exception($"海战要 1 到 {SeaC.MaxFac} 方，来了 {nf} 方"); Fac = new SeaFac[nf]; var seen = new List<int>();
        for (int i = 0; i < nf; i++) { var f = s.Fleets[i]; int key = f.Team < 0 ? 1000 + i : f.Team, t = seen.IndexOf(key); if (t < 0) { t = seen.Count; seen.Add(key); } Fac[i] = new SeaFac { I = (byte)i, Team = (byte)t, Nation = f.Nation, Era = f.Era, Name = f.Name, Human = f.Human, Skill = f.Skill, HomeX = f.HomeX, HomeZ = f.HomeZ, HomeDir = f.HomeDir, R = f.R, G = f.G, B = f.B, Navy = Db.NavyOf(f.Nation, f.Era), Groups = f.Groups, Form = f.Form }; }
        Teams = seen.Count; int n = 0, nm = 0, nc = 0; foreach (var f in s.Fleets) foreach (var u in f.Ships) { var h = Sys.Hulls.Of(Db.Ship[u.Type]); n++; nm += h.Mounts.Length; nc += h.Comps.Length; }
        if (n > SeaC.MaxShips) throw new Exception($"船太多：{n}，最多 {SeaC.MaxShips}"); Ships = new SeaShip[n]; Mounts = new Mnt[nm]; Comps = new Comp[nc]; Know = new Contact[Math.Max(1, Teams * n)]; for (int i = 0; i < Know.Length; i++) Know[i] = new Contact { At = -99999, First = -99999, EyeAt = -99999 };
        _out = new SeaOut[n]; _cnt = new int[n + 1]; Env.Waves.Phase(0, Ph); n = nm = nc = 0;
        for (int i = 0; i < nf; i++) { var L = new List<int>(); foreach (var u in s.Fleets[i].Ships) { var q = new SeaShip(this, n, (byte)i, u, nm, nc); _out[n] = new SeaOut(); Ships[n] = q; if (u.Flag || Fac[i].Flag < 0) Fac[i].Flag = n; L.Add(n++); nm += q.MN; nc += q.CN; Fac[i].Str0 += q.Cost; } Fac[i].Ships = [.. L]; }
        _look = i => { var q = Ships[i]; if (!q.Alive) return; foreach (var y in _sys) y.Look(q, _out[i]); }; _think = i => { var q = Ships[i]; if (!q.Alive) return; foreach (var y in _sys) y.Think(q, _out[i]); }; _arm = i => { var q = Ships[i]; if (!q.Alive) return; foreach (var y in _sys) y.Arm(q, _out[i]); }; _move = i => { var q = Ships[i]; if (!q.Here) return; foreach (var y in _sys) y.Move(q, _out[i]); q.A = new Axes(q.P); };
        _settle = i => { int a = _cnt[i], b = _cnt[i + 1]; if (b > a) Sys.Harm.Settle(Ships[i], _sort.AsSpan(a, b - a), _out[i]); }; _after = i => { var q = Ships[i]; if (!q.Here) return; foreach (var y in _sys) y.After(q, _out[i]); };
        Build(); foreach (var y in _sys) y.Start(); Merge();
    }

    // ---- 大家问的 ----
    public bool Foe(int fa, int fb) => Fac[fa].Team != Fac[fb].Team;                                // 敌友只问这一处
    public bool Foe(SeaShip a, SeaShip b) => Fac[a.Own].Team != Fac[b.Own].Team;
    public int TeamOf(SeaShip s) => Fac[s.Own].Team;
    public ref Contact Of(int team, int ship) => ref Know[team * Ships.Length + ship];             // 全队的汇总，只有侦察那一组写，只给司令、快照、小地图看。舰长、火控、鱼雷、导弹问 Sys.Sense.Knows
    public bool Fresh(in Contact c, float sec = 3) => (Tick - c.At) * SeaC.DT <= sec;              // 几秒以内刚知道
    public bool Fresh(int team, int ship, float sec = 3) => Fresh(Of(team, ship), sec);
    public bool Eyed(int team, int ship, float sec = 3) => (Tick - Of(team, ship).EyeAt) * SeaC.DT <= sec; // 这一队这会儿亲眼看得见它：画面画不画真船看这个
    public Rand Rng(int id, Use u, int n = 0) => new(Seed, Tick, id, u, n);
    public bool Due(int id, int every) => (Tick + id) % every == 0;                               // 轮到没有：按编号错开
    public float WaterY(float x, float z) { float d = Map.Depth(x, z); return d <= 0 ? 0 : Env.Waves.Y(x, z, Ph) * Waves.Shoal(d); }
    // 并行跑 n 件活，活里只许写自己那一件的数据。f 要是存好的委托，别在每步里现写 lambda（会分配内存）
    public void Par(int n, Action<int> f, int step = 1) { if (Serial) for (int i = 0; i < n; i++) f(i); else _gang.Run(n, f, step); }
    public void Say(EvT t, Vector3 p, int a = -1, int b = -1, int c = -1, float f = 0, float g = 0, string s = null, byte fac = 255) => Events.Add(new Ev { T = t, Time = T, P = p, A = a, B = b, C = c, F = f, G = g, S = s, Fac = fac });
    public void Order(in SeaOrder o) => _cmd.Enqueue(o);                                           // 下一步开头执行
    // 执行排着队的命令。暂停时宿主也叫它，下完命令马上看得到。这时先走到下一步的开头再执行，做完退回来：重放时命令正是在那里生效的，抽的随机数、Due、Fresh、Near 都要和那时一样
    public void Obey(bool now = true)
    {
        if (_cmd.Count == 0) return; if (now) { Tick++; Open(); } try { while (_cmd.Count > 0) { var o = _cmd.Dequeue(); o.Tick = Tick; Log.Add(o); Do(o); } } finally { if (now) { Tick--; Env.Waves.Phase(Tick * (double)SeaC.DT, Ph); } }
    }
    void Do(in SeaOrder o) { if (o.C >= SeaCmd.Launch) Sys.Air.Wing(o); else Sys.Mind.Command(o); }   // 机群的命令归航空，别的归指挥。司令自己下令直接调这两个，不走 Order：不然重放会执行两遍
    public void End(int team, string why) { if (Over) return; Over = true; Winner = team; Why = why; Say(EvT.Over, default, team, s: why); }
    // 一条船退出这场仗：沉了、降了、跑了、被夺了。s.S 由管这件事的那一组先改好，再叫这里记时刻
    public void Leave(SeaShip s) { if (s.OutAt < 0) s.OutAt = Tick; }

    // ---- 附近有谁：粗格子，每步开头按上一步的位置重建 ----
    const int GN = 64; readonly int[] _gh = new int[GN * GN]; int[] _gn; float _gc, _go; public float RadMax, TopMax;    // RadMax 最大的船半径；TopMax 最高的桅顶：弹丸比它还高时什么都不用查
    void Build() { _gn ??= new int[Ships.Length]; Array.Fill(_gh, -1); float m = R * 1.4f + 2000; _go = -m; _gc = 2 * m / GN; RadMax = TopMax = 0; for (int i = Ships.Length - 1; i >= 0; i--) { var s = Ships[i]; if (!s.Here) continue; int c = Cell(s.P.X, s.P.Z); _gn[i] = _gh[c]; _gh[c] = i; RadMax = MathF.Max(RadMax, s.H.Rad); TopMax = MathF.Max(TopMax, s.H.Top + s.P.Y); } }
    int Cell(float x, float z) => Math.Clamp((int)((z - _go) / _gc), 0, GN - 1) * GN + Math.Clamp((int)((x - _go) / _gc), 0, GN - 1);
    // 离 (x,z) 不到 r 米的船，编号从小到大不保证；返回个数，装不下就截断。哪个线程都能调
    public int Near(float x, float z, float r, Span<int> ids)
    {
        int n = 0, x0 = Math.Clamp((int)((x - r - _go) / _gc), 0, GN - 1), x1 = Math.Clamp((int)((x + r - _go) / _gc), 0, GN - 1), z0 = Math.Clamp((int)((z - r - _go) / _gc), 0, GN - 1), z1 = Math.Clamp((int)((z + r - _go) / _gc), 0, GN - 1);
        for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++) for (int k = _gh[j * GN + i]; k >= 0; k = _gn[k]) { float dx = Ships[k].Q.X - x, dz = Ships[k].Q.Z - z; if (dx * dx + dz * dz <= r * r && n < ids.Length) ids[n++] = k; }
        return n;
    }

    // ---- 一步。次序见 docs/spec/naval/teams.md 第 3 节 ----
    public void Step()
    {
        Tick++; Open();
        if (Setup.Replay != null) while (_replay < Setup.Replay.Count && Setup.Replay[_replay].Tick <= Tick) Do(Setup.Replay[_replay++]);
        Obey(false);
        foreach (var y in _sys) y.Begin(); Merge();
        Par(Ships.Length, _look); Merge(); foreach (var y in _sys) y.Looked();
        foreach (var f in Fac) if (!f.Out && (Tick + f.I * 13) % SeaC.ChiefEvery == 0) foreach (var y in _sys) y.Chief(f);
        Par(Ships.Length, _think); Merge();
        Par(Ships.Length, _arm); Merge();
        Par(Ships.Length, _move); Merge();
        foreach (var y in _sys) y.Touch(); Merge();
        foreach (var y in _sys) y.Fly(); Merge();
        Collect(); Par(Ships.Length, _settle); Merge();
        Par(Ships.Length, _after); Merge();
        Shots.Sweep(); Torps.Sweep(); Msls.Sweep(); Planes.Sweep(); Mines.Sweep(); Charges.Sweep(); Clouds.Sweep(); Rafts.Sweep();
        if (!Over && Tick % SeaC.JudgeEvery == 0) foreach (var y in _sys) y.Judge(); if (!Over && Tick % SeaC.CurveEvery == 0) foreach (var f in Fac) f.Curve.Add(f.Str);
    }
    void Open() { Env.Waves.Phase(Tick * (double)SeaC.DT, Ph); foreach (var s in Ships) { s.Q = s.P; s.A0 = s.A; } Hits.Clear(); Build(); }   // 一步的开头，叫两遍也一样
    // 把各船和主线程的 Out 收拢：主线程的先，再按船号
    void Merge() { Take(Main); foreach (var o in _out) Take(o); }
    void Take(SeaOut o)
    {
        if (!o.Any) return; float t = T; foreach (ref var q in o.New.Span) o.Ev[q.ev].B = q.i + q.k switch { PoolK.Shot => Shots.Next, PoolK.Torp => Torps.Next, PoolK.Msl => Msls.Next, PoolK.Plane => Planes.Next, PoolK.Mine => Mines.Next, PoolK.Charge => Charges.Next, PoolK.Cloud => Clouds.Next, _ => Rafts.Next };   // 这一份里的东西接着往下编号
        foreach (ref var e in o.Ev.Span) { if (e.Time <= 0) e.Time = t; Events.Add(e); } foreach (ref var h in o.Harm.Span) if ((uint)h.Ship < Ships.Length) _harm.Add(h);
        foreach (ref var q in o.Shot.Span) Shots.Add(q); foreach (ref var q in o.Torp.Span) Torps.Add(q); foreach (ref var q in o.Msl.Span) Msls.Add(q); foreach (ref var q in o.Plane.Span) Planes.Add(q); foreach (ref var q in o.Mine.Span) Mines.Add(q); foreach (ref var q in o.Charge.Span) Charges.Add(q); foreach (ref var q in o.Cloud.Span) Clouds.Add(q); foreach (ref var q in o.Raft.Span) Rafts.Add(q);
        o.New.Clear(); o.Ev.Clear(); o.Harm.Clear(); o.Shot.Clear(); o.Torp.Clear(); o.Msl.Clear(); o.Plane.Clear(); o.Mine.Clear(); o.Charge.Clear(); o.Cloud.Clear(); o.Raft.Clear();
    }
    // 伤害按船分堆，堆里保持发生的先后。结算时又冒出来的（殉爆、引燃）进另一个桶，下一步才算：一步里不会连环递归
    void Collect()
    {
        int n = _harm.N, m = Ships.Length; Array.Clear(_cnt); if (_sort.Length < n) _sort = new Harm[Math.Max(n, _sort.Length * 2)]; for (int i = 0; i < n; i++) { ref var h = ref _harm[i]; _cnt[h.Ship]++; if (Struck(h)) LastHarm = Tick; } int a = 0; for (int i = 0; i <= m; i++) { int c = i < m ? _cnt[i] : 0; _cnt[i] = a; a += c; }
        for (int i = 0; i < n; i++) _sort[_cnt[_harm[i].Ship]++] = _harm[i]; for (int i = m; i > 0; i--) _cnt[i] = _cnt[i - 1]; _cnt[0] = 0; (_harm, _harmB) = (_harmB, _harm); _harm.Clear();
    }

    // 是敌人打的才算“有人伤到人”。自己船上接着烧、触礁、殉爆不算，不然一条船闷烧着，“互相打不动就收场”永远等不到
    bool Struck(in Harm h) => (h.By >= 0 || h.ByPlane >= 0) && h.Fac < Fac.Length && Foe(h.Fac, Ships[h.Ship].Own) && h.Arm is not (Weap.Fire or Weap.Magazine or Weap.Sea or Weap.Self);

    // 存盘比对用：全部状态揉成一个数。单线程和多线程、同一个种子两次，必须一样
    public ulong Hash()
    {
        ulong h = 1469598103934665603; void U(uint v) { h = (h ^ v) * 1099511628211; } void F(float v) => U((uint)BitConverter.SingleToInt32Bits(v)); void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
        U((uint)Tick); foreach (var s in Ships) { U((uint)s.S | (uint)s.Own << 8); F(s.P.X); F(s.P.Y); F(s.P.Z); F(s.P.Dir); F(s.P.Pitch); F(s.P.Roll); F(s.Way.V); F(s.F.Flood); F(s.F.List); F(s.W.Fire); F(s.W.Engine);
            if (s.Dmg?.Flight is { } deck)
            {
                F(s.Air.Hurt); F(deck.Open); U(deck.Closed ? 1u : 0u);
                foreach (var y in deck.Drop) F(y);
            }
            if (s.Dmg != null) for (int i = 0; i < s.Dmg.RoofN; i++) { V(s.Dmg.Roof[i].P); F(s.Dmg.Roof[i].Radius); }
            U((uint)s.Men.Fit); F(s.Men.Heart); F(s.Sub.Depth); U((uint)s.Plan.Tgt); foreach (ref readonly var m in s.Mounts) { F(m.Yaw); F(m.El); F(m.Load); U((uint)m.S | (uint)m.Left << 4); } foreach (ref readonly var c in s.Comps) { F(c.Water); F(c.Fire); } foreach (ref readonly var p in s.Parts.AsSpan()) U((uint)BitConverter.SingleToInt32Bits(p.K) ^ p.Down); U((uint)(s.Men.Away | s.Deck.Sum() << 16)); }
        foreach (ref var q in Shots.Span) { U((uint)q.Id); V(q.P); V(q.V); } foreach (ref var q in Torps.Span) { U((uint)q.Id); V(q.P); } foreach (ref var q in Msls.Span) { U((uint)q.Id); V(q.P); } foreach (ref var q in Planes.Span) { U((uint)q.Id); V(q.P); } foreach (ref var q in Mines.Span) U((uint)q.Id); foreach (ref var q in Charges.Span) V(q.P); foreach (ref var q in Clouds.Span) V(q.P); foreach (ref var q in Rafts.Span) U((uint)q.Men); foreach (ref var k in Know.AsSpan()) { F(k.X); F(k.Z); U((uint)k.At); } return h;
    }
}
