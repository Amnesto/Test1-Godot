using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 天上那一组：飞机、甲板、高炮、近防炮、舰空和反舰导弹、干扰、直升机。规则不看年代，只看船上有什么、弹有多快、人有多熟。
//   SeaSky.cs      天上有些什么（每步抄一份挤在一起，防空的都看它）、一步的次序、大家问的
//   SkyFlak.cs     高炮和近防炮：瞄准、弹飞过去要几秒、到了那儿目标还在不在、破片和直接命中
//   SkySam.cs      舰空导弹：挑目标、通道、反应时间、真飞、近炸
//   SkySsm.cs      反舰导弹：打谁打几枚、助推巡航末段、导引头、箔条和干扰、撞上船
//   SkyDeck.cs     飞行甲板和机库：停机、升降机、滑行、弹射滑跑垂直起飞、着舰、整备
//   SkyWing.cs     机群：巡逻、攻击波、派谁打谁、玩家的命令
//   SkyFly.cs      飞机怎么飞：马力和阻力、转弯、编队、返航、着舰航线
//   SkyHit.cs      俯冲投弹、投雷、发射导弹、空战、直升机
// 并行段（Arm）只管自己这条船的炮、发射架、箔条；飞机和导弹都在 Fly 里逐个走
public sealed partial class SeaSky : SeaAir
{
    // 天上的一件东西，防空的眼里只有这些：在哪、多快、多大、多经打
    [StructLayout(LayoutKind.Auto)] public struct Fl { public Vector3 P, V; public float Front, Side, Top, Hp, Threat; public int Id, Idx, Ship; public short Def; public byte Fac, Team, Seen, Eyed; public bool Msl, Heli; }                             // Seen 船看见的（哪几队）；Eyed 别的飞机看见的：只有战斗机用，船上的炮听不到
    Fl[] _f = new Fl[256]; int _fn, _n; int[] _on = new int[256]; float[] _wayN; uint _teamsUp;                    // _on 每件东西身上正追着几枚防空弹；_way[队 × 船数 + 船] 正飞向它的反舰弹

    public override void Start()
    {
        _n = B.Ships.Length; _wayN = new float[B.Teams * _n]; FlakStart(); SamStart(); SsmStart(); FlyStart(); DeckStart(); WingStart();
    }

    // 每步开头：天上的敌我抄一份，数一数每枚防空弹追着谁、每条船占着几个通道
    public override void Begin()
    {
        int np = B.Planes.N, nm = B.Msls.N, n = 0; _teamsUp = 0; if (np + nm == 0) { _fn = 0; if (_wayDirty) { Array.Clear(_wayN); SamCount(); _wayDirty = false; } return; }
        if (_f.Length < np + nm) { int c = Math.Max(np + nm, _f.Length * 2); _f = new Fl[c]; _on = new int[c]; } Array.Clear(_on, 0, np + nm); int now = B.Tick;
        for (int i = 0; i < np; i++)
        {
            ref var c = ref B.Planes.A[i]; if (c.Dead || c.S is PlaneS.Deck or PlaneS.Taxi or PlaneS.Fall) continue; Mark(ref c.Since, c.Seen, now); var d = B.Db.Planes[c.Def]; ref readonly var g = ref _pf[c.Def];
            _f[n++] = new Fl { P = c.P, V = c.V, Front = g.Area * .16f, Side = g.Area * .35f, Top = g.Area, Hp = d.Hp, Threat = c.Load > 0 && c.Role != 0 ? c.S is PlaneS.Attack ? 1 : 1.6f : d.Heli ? 4 : 2.6f, Id = c.Id, Idx = i, Ship = c.Load > 0 ? c.Ship : -1, Def = c.Def, Fac = c.Fac, Team = B.Fac[c.Fac].Team, Seen = c.Seen, Eyed = c.Eyed, Heli = d.Heli }; _teamsUp |= 1u << B.Fac[c.Fac].Team;
        }
        _planeN = n; for (int i = 0; i < n; i++) if (Turn(_f[i].Id, 10)) B.Planes.A[_f[i].Idx].Eyed = _f[i].Eyed = Eyes(i); for (int i = 0; i < nm; i++)
        {
            ref var c = ref B.Msls.A[i]; if (c.Dead || c.Sam) continue; Mark(ref c.Since, c.Seen, now); var d = B.Db.Msls[c.Def]; float a = C.PI * .25f * d.Dia * d.Dia;
            _f[n++] = new Fl { P = c.P, V = c.V, Front = a * 1.6f, Side = d.Dia * d.Dia * 12, Top = d.Dia * d.Dia * 12, Hp = d.Hp, Threat = 1, Id = c.Id, Idx = i, Ship = c.Tgt, Def = c.Def, Fac = c.Fac, Team = B.Fac[c.Fac].Team, Seen = c.Seen, Msl = true }; _teamsUp |= 1u << B.Fac[c.Fac].Team;
        }
        _fn = n; Array.Clear(_wayN); _wayDirty = true;
        for (int i = 0; i < nm; i++) { ref var c = ref B.Msls.A[i]; if (c.Dead) continue; if (!c.Sam) { if (c.Tgt >= 0 && !c.Fooled) { int k = B.Fac[c.Fac].Team * _n + c.Tgt; _wayN[k]++; } } else { int k = c.TgtMsl > 0 ? FindF(c.TgtMsl, true) : c.TgtPlane > 0 ? FindF(c.TgtPlane, false) : -1; if (k >= 0) _on[k]++; else if (c.Tgt >= 0) _wayN[B.Fac[c.Fac].Team * _n + c.Tgt]++; } }
        SamCount();
    }
    // 轮到这架没有：每一轮重新抽是第几步，不按编号排死，免得哪一方总是先看见、先挑目标
    // 每架的“一轮”从哪一步算起也各不相同：都从整十步算起的话，和观察那边按编号排的钟点一凑，编号小的那一方老是先动手
    bool Turn(int id, int every) { int t = B.Tick + new Rand(B.Seed, 0, id, Use.SeaPlane, 79).I(every); return new Rand(B.Seed, t / every, id, Use.SeaPlane, 78).I(every) == t % every; }
    bool _wayDirty; int _planeN;
    void Mark(ref PerFac<int> a, byte seen, int now) { for (int t = 0; t < B.Teams; t++) if ((seen >> t & 1) == 0) a[t] = 0; else if (a[t] == 0) a[t] = now; }
    // 天上互相看：大白天八九公里能看见一架战斗机，大飞机、有机载雷达的看得更远；雷达往下看有海面杂波，低飞的不容易抓住
    byte Eyes(int i)
    {
        ref var f = ref _f[i]; byte m = 0; float eye = 2600 * MathF.Sqrt(MathF.Max(2, f.Side)) * (1 - .8f * B.Env.Night); eye = MathF.Min(eye, B.Env.Vis); float rcs = MathF.Pow(MathF.Max(.01f, B.Db.Planes[f.Def].Rcs) / 5, .25f); for (int j = 0; j < _planeN; j++)
        {
            ref var o = ref _f[j]; if (o.Team == f.Team || (m >> o.Team & 1) != 0) continue; var e = f.P - o.P; float x = e.LengthSquared(), r = B.Db.Planes[o.Def].Radar * rcs * (f.P.Y < 300 && o.P.Y > 600 ? .45f : 1); if (r > eye && x < r * r && Vector3.Dot(e, o.V) > .4f * MathF.Sqrt(x) * o.V.Length() || x < eye * eye * (Vector3.Dot(e, o.V) > 0 ? 1 : .35f)) m |= (byte)(1 << o.Team);
        }
        return m;
    }
    // 编号找在 _f 里第几个：飞机在前一段、导弹在后一段，各自按编号排着
    int FindF(int id, bool msl) { int a = msl ? _planeN : 0, b = (msl ? _fn : _planeN) - 1; while (a <= b) { int m = (a + b) >> 1, v = _f[m].Id; if (v == id) return m; if (v < id) a = m + 1; else b = m - 1; } return -1; }
    // 从 u 方向（单位向量，弹飞过去的方向）看过去，露出多大面积
    static float Area(in Fl f, Vector3 u) { float v = f.V.Length(); if (v < 1) return f.Side; float c = MathF.Abs(Vector3.Dot(f.V, u)) / v, s = MathF.Sqrt(MathF.Max(0, 1 - c * c)); return f.Front * c + (f.Msl ? f.Side : f.Side * MathF.Sqrt(MathF.Max(0, 1 - u.Y * u.Y)) + f.Top * MathF.Abs(u.Y)) * s; }

    public override void Arm(SeaShip s, SeaOut o)
    {
        s.Air.Busy = MathF.Max(0, s.Air.Busy - SeaC.DT); if (!s.Fights) return; int t = B.TeamOf(s); bool up = (_teamsUp & ~(1u << t)) != 0;
        if (_aa[s.Id] != null) Flak(s, _aa[s.Id], t, up, o); if (_sam[s.Id] != null) Sams(s, _sam[s.Id], t, up, o); if (_ssm[s.Id] != null) Ssms(s, _ssm[s.Id], t, o); if (up && s.T.Chaff > 0) Chaffs(s, t, o);
    }

    public override void Fly()
    {
        FlakDone(); if (B.Msls.N > 0) Missiles(); Wings(); Decks(); if (B.Planes.N > 0) { Planes(); Struck(); }
    }

    // ---- 大家问的 ----
    // 自检用：这条船不许还手（1 炮、2 防空弹、4 箔条和干扰、8 反舰弹，加起来）；凭空放一枚反舰弹
    public void Quiet(int ship, int what = 3) { if ((what & 1) != 0) _aa[ship] = null; if ((what & 2) != 0) _sam[ship] = null; if ((what & 4) != 0) { _bare ??= new bool[_n]; _bare[ship] = true; B.Ships[ship].ChaffLeft = 0; } if ((what & 8) != 0) _ssm[ship] = null; if ((what & 16) != 0 && _aa[ship] is { } k) k.M = Array.FindAll(k.M, a => a.Radar); }     // 16：只留近防炮
    bool[] _bare; public int Toss(string key, byte fac, int from, int tgt, Vector3 p) { var d = B.Db.Msl[key]; var w = B.Ships[tgt]; float x = SeaM.Dist(p.X, p.Z, w.P.X, w.P.Z), l = x / d.V; var aim = new Vector3(w.P.X + w.Vel.X * l, 0, w.P.Z + w.Vel.Z * l); float a = MathF.Atan2(aim.X - p.X, aim.Z - p.Z); ref var q = ref B.Msls.Add(Make(d, (short)d.Id, p, Heading(a) * d.V * .9f, a, aim, fac, from, -1, 0, tgt, B.Rng(B.Msls.N + 7, Use.SeaMsl, 9), x, B.Ships[from].K.N.MslOk)); B.Say(EvT.MslGo, p, from, q.Id, q.Def, fac: fac); return q.Id; }
    public override float SamReach(SeaShip s) { float r = 0; if (_sam[s.Id] is { } a) foreach (var q in a.S) if (Left(s, q.M) > 0) r = MathF.Max(r, q.D.Range); if (_aa[s.Id] is { } k) foreach (ref readonly var m in k.M.AsSpan()) if (B.Mounts[s.MO + m.I].S == MState.Ok && B.Mounts[s.MO + m.I].Left > 0) r = MathF.Max(r, m.Reach); return r; }
    public override float MslReach(SeaShip s, out int left) { left = 0; float r = 0; if (_ssm[s.Id] is { } a) foreach (var q in a.S) { int n = Left(s, q.M); left += n; if (n > 0) r = MathF.Max(r, q.D.Range); } return r; }
    int Left(SeaShip s, short[] m) { int n = 0; foreach (short i in m) { ref var q = ref B.Mounts[s.MO + i]; if (q.S == MState.Ok) n += q.Left; } return n; }
    // 雷达和电子战用不用得上：有电、天线没坏
    bool RadarOk(SeaShip s) => s.Eye.RadarOn && s.W.Power > .1f;
    // 人手够不够：值更的一半人在就全开，再少就慢；一成也没有的，导弹没人按、甲板没人推。资料里没写船员的船当它够
    static float Crewed(SeaShip s) => s.T.Crew <= 0 ? 1 : Cl(s.Hands / (.5f * s.T.Crew), 0, 1);
    static float Pace(SkyDeck k) => k.S.K.N.Deck * MathF.Max(.2f, Crewed(k.S));
    static Vector3 Norm(Vector3 v) { float l = v.Length(); return l > 1e-5f ? v / l : new Vector3(0, 0, 1); }
    static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
    static float Cl(float x, float a, float b) => x < a ? a : x > b ? b : x;
    static Vector3 Heading(float dir) => new(MathF.Sin(dir), 0, MathF.Cos(dir));
}
