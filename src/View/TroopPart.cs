using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 士兵、马、战象、战车的牲口、手里的家伙、旗帜、倒下的人。一人一份画面状态（Mv），每帧从两份快照里挑动作、摆位置、分档，写进各兵种的批次。
// 挑动作在 Troop/Act.cs（1914 年以前的队列）和 Troop/WAct.cs（以后的小队），炮组在 Troop/Crew.cs，不再动的尸体在 Troop/Still.cs，旗在 Troop/Flags.cs
public sealed partial class TroopPart : IPart
{
    // 别的部件要我画的人和牲口：车长、飞行员、骑在挽马上的驭手、挽马……每帧由它们填，画完清空。
    // M 是脚底（马是四蹄中间）的位姿；Kind 兵种包的名字，“名字@动作组”换一组动作（fr_art@drv）；Phase 是循环动作的相位 0..1，Secs 为真时是从动作开头算起的秒数
    public struct Extra(Transform3D m, string kind, string clip, float phase)
    {
        public Transform3D M = m; public string Kind = kind, Clip = clip; public float Phase = phase, Look = .5f, Scale = 1; public bool Secs, Dead; public byte Cut; // Look 整数部分是染色号，小数是这个人的随机数；Cut 0 全画 1 坐着只画上半身 2 站着只画上半身
        public int Un = -1;                                                                              // 属于哪个编队；玩家看不见的编队不画。−1 不管
    }
    public readonly List<Extra> Extras = [];

    // 一个兵在画面上的状态。前半是记忆，后半是这一帧画出来的样子（枪口、旗子、尸体都从这里取）
    struct Mv
    {
        public float Sp, Vx, Vz, Old, F, CutT, CutD, Ph, HitT, Sw, ParT, OvT, Go, WaveT, StunT, RgT, Ox, Oz, Od, Hx, Hz, Yv, Tws, Rnd, J1, J2, GunT, IdE;
        public short Clip, Pc, Arm, Raw, Idl; public byte IdS, Ov, Pend, Back, State, Mud, Horse, At; public int Blows;     // Clip Pc 这一段和上一段动作；Ov 临时动作 1 一缩 2 一蹲 3 惊马 4 长鸣；State 0 平常 1 倒下 2 不会再动；At 1 抬枪的人已经抓住枪了；GunT 最后一次用手枪；Idl 闲着的姿势，IdE 演到几时，IdS 什么情形下挑的
        public float X, Y, Z, D, S, Lean, F0, F1, Mix, Prev, PrevW, PrevNext, Tag, Spare; public bool On;
    }
    struct Pick { public int N; public float T, F, Lag, Gx, Gz, Gd, W; }                                         // N 动作；T 一次性动作的秒数；F 循环相位，−1 表示按时间走；G 站位目标；W 上身比脚多转多少（跟着枪转）

    // 一个编队里不变的和全队共用的东西
    sealed class Uv
    {
        public int I, O, N0; public Kind K; public Cls Cls; public string Model; public KindAsset As; public KindView V; public AnimSet An; public bool Cav, Big, Ele, Ww, Ha, Pike, Guns, Gen, Skip, HasB, HasS; public float Bl, Jit; public Vector3 Bore; // Bore：和人一张网格的枪，膛口在武器骨头上的位置；全 0 是不拿枪的
        public int Look, Bear = -1, Band; public string Flag;
        public bool Shown, Cheer, Turn; public float Burst = .6f, Vph, CheerT = -99, OrdX, OrdZ, LastSp, TgtD; public bool WasCharge; public readonly int[] Crew = [-1, -1, -1, -1, -1, -1]; public float StakeX = 1e9f, StakeZ, StakeD;
    }
    readonly struct Job(int u, int a, int b) { public readonly int U = u, A = a, B = b; }

    Stage _s; Snap _A, _B; Mv[] _m = []; Uv[] _u = []; Job[] _job = []; readonly Gang _gang = new(6); Troops _t; HeldLib _hl; readonly List<ArmView> _arms = []; readonly Dictionary<string, short> _armBy = []; readonly List<HeldView> _held = []; HeldView _lo, _pack; string[] _need; readonly Dictionary<string, Task<KindAsset>> _wait = [];
    readonly List<Batch> _dirty = []; Action<int, int> _doMen, _doBox; DirectionalLight3D _sunNode; double _sunT; int[] _un;
    float _now, _al, _dtS, _g, _last; Vector3 _eye, _fwd, _sunDir; float _l0, _l1, _l2, _h0, _h1, _r0 = 26, _r1 = 78, _r2 = 218, _rf = 520, _k = 1, _budget = 1, _shLen;
    public (int Men, int Still, long Tris, float Scale) Stat { get { var (t, n) = _t.Count(); return (n, _stillN, t + _pileTris, _budget); } }

    public void Prepare(Stage s)
    {
        var need = new HashSet<string>(); foreach (var u in s.Units) { foreach (var k in Models(u.K)) need.Add(k); } _need = need.ToArray();
        var arms = new HashSet<string>(); foreach (var u in s.Units) { var nat = HeldLib.Nat(u.Kind); foreach (var a in ArmsOf(u.K)) Want(a); if (u.K.Modern) { Want("pst"); } void Want(string a) { if (a == null) return; arms.Add(HeldLib.MeshKey(a, nat)); if (HeldLib.BayKey(a) is { } b) arms.Add(b); } }
        for (int i = 0; i < s.B.Arm.Length; i++) if (KeyOf(s.B.Arm[i]) is { } a) { var nat = HeldLib.Nat(s.Units[UnitOf(s, i)].Kind); arms.Add(HeldLib.MeshKey(a, nat)); if (HeldLib.BayKey(a) is { } b) arms.Add(b); }
        _hl = new HeldLib(); foreach (var u in s.Units) if (Musketeer(u.K)) _bore.TryAdd(u.K.Model, Task.Run(() => Bores.Of(u.K.Model))); bool ww = s.Units.Any(u => u.K.Modern); var t1 = Task.Run(() => { if (ww) _hl.Load(arms); }); FlagLib.Read(); Task.WaitAll(need.Select(k => (Task)Assets.Hold(k)).Append(t1).ToArray());
    }
    readonly Dictionary<string, Task<Vector3>> _bore = []; static bool Musketeer(Kind k) => !k.Modern && k.Cls is Cls.Inf or Cls.Cav && k.Big == BigK.No && k.Range > 0 && k.Proj == null && Assets.Has(k.Model); // 1914 年以前拿火枪的
    static IEnumerable<string> Models(Kind k) { if (Assets.Has(k.Model)) yield return k.Model; if (k.Crew != null && Assets.Has(k.Crew)) yield return k.Crew; if (k.Pilot != null && Assets.Has(k.Pilot)) yield return k.Pilot; foreach (var m in RigPart.Men(k)) if (Assets.Has(m)) yield return m; }
    static IEnumerable<string> ArmsOf(Kind k) => k.Modern ? k.Arms.Append(k.ArmKey).Where(a => a != null) : [];
    static string KeyOf(short raw) { var w = PhysDb.Get.Weapons; return raw < 0 || raw >= w.Length || w[raw] == null ? null : GameDb.Get.Arm.ContainsKey(w[raw].Key) ? w[raw].Key : null; }
    static int UnitOf(Stage s, int man) { int a = 0, b = s.Units.Length - 1; while (a < b) { int m = (a + b + 1) / 2; if (s.Units[m].O <= man) a = m; else b = m - 1; } return a; }

    public void Load(Stage s)
    {
        _s = s; _hp = s.Part<HousePart>(); _A = s.A; _B = s.B; _last = s.T; int n = s.B.X.Length; _m = new Mv[n]; _un = new int[n]; _t = new Troops(s.Scenario); _doMen = DoMen; _doBox = (a, b) => { for (int i = a; i < b; i++) _dirty[i].Bound(); }; var jobs = new List<Job>(); var cnt = new Dictionary<KindView, int>();
        foreach (var k in _need) { var a = Assets.Kind(k).Result; _t.Add(a); }
        if (_hl.A.Count > 0) { foreach (var a in _hl.A.Values) _held.Add(new HeldView(a, s.Scenario)); _lo = _held.First(h => h.A.Key == "lo"); _pack = _held.First(h => h.A.Key == "pack"); }
        bool clash = Clash(s); var rnd = s.Host.Battle.M.Rnd; _u = new Uv[s.Units.Length]; // Rnd 开战以后不会变，可以直接读
        for (int q = 0; q < _u.Length; q++)
        {
            var U = s.Units[q]; var k = U.K; var mod = Models(k).FirstOrDefault(); var u = _u[q] = new Uv { I = q, O = U.O, N0 = U.N0, K = k, Cls = U.Cls, Model = mod, Skip = mod == null, Gen = U.Cls == Cls.Gen, Pike = k.Pike, Guns = k.GunKey != null, Look = J.I(k.Raw, "look"), Vph = rnd.Length > U.O ? rnd[U.O] : 0, Band = clash ? U.Fac % 8 + 1 : 0 }; for (int i = 0; i < U.N0; i++) _un[U.O + i] = q;
            if (u.Skip) continue; u.As = Assets.Kind(mod).Result; u.V = _t.Add(u.As); u.An = u.As.Anim; u.Big = u.As.Big; u.Ele = U.Big == BigK.Elephant; u.Cav = u.As.Cav; u.Ww = u.An.Name == "wwi"; u.Ha = U.Cls == Cls.Cav && k.Range > 0 && !u.Big; if (!u.Ww && _bore.TryGetValue(mod, out var bore)) u.Bore = bore.Result; u.HasB = u.An.Has(Q.bmarch); u.HasS = u.An.Has(Q.idleS); u.Flag = FlagOf(s, U);
            u.Bl = !u.Big ? u.Cav ? 1.55f : 1 : u.An.Name switch { "elt" => 2.2f, "elj" => 2.1f, "chs" or "chq" => 1.75f, "chh" or "cht" => 1.72f, "chn" => 1.8f, _ => 1.7f }; u.Jit = u.Big || u.Gen || u.Ww ? 0 : u.Cav ? .42f : .21f; cnt[u.V] = cnt.GetValueOrDefault(u.V) + U.N0; for (int a = 0; a < U.N0; a += 96) jobs.Add(new Job(q, U.O + a, U.O + Math.Min(U.N0, a + 96)));
            for (int i = U.O; i < U.O + U.N0; i++) { ref var m = ref _m[i]; float r = rnd[i]; m.Rnd = r; m.J1 = Fr(r * 91.7f) - .5f; m.J2 = Fr(r * 53.1f) - .5f; m.Clip = m.Pc = -1; m.Ph = r; m.CutT = m.HitT = m.ParT = m.OvT = m.WaveT = m.RgT = m.StunT = m.GunT = m.IdE = -99; m.Idl = -1; m.CutD = .2f; m.Raw = -2; m.Arm = -1; m.Yv = float.NaN; m.HitT = _B.HitT[i]; m.Sw = _B.Sw[i]; if (u.Ww) ArmFor(u, i, ref m); }
        }
        foreach (var (v, c) in cnt) v.Reserve(c + 48); foreach (var v in _t.All) v.Reserve(16); int all = _u.Where(u => u.Ww).Sum(u => u.N0) + 16; foreach (var h in _held) h.Reserve(h == _lo ? all : 64); foreach (var g in _m.Where(m => m.Arm >= 0).GroupBy(m => m.Arm)) { _arms[g.Key].V?.Reserve(g.Count() + 16); _arms[g.Key].Bay?.Reserve(g.Count() + 16); }
        _job = jobs.ToArray(); StillInit(); FlagInit(); GunInit(); Params(true);
    }

    // 两支敌对的队伍穿一样的军服时给他们戴上阵营颜色的臂章
    static bool Clash(Stage s) { var by = new Dictionary<string, int>(); foreach (var u in s.Units) { var f = s.Setup.Factions[u.Fac]; int team = f.Team < 0 ? 100 + u.Fac : f.Team; var model = u.K.Modern && u.K.Cls is Cls.Inf or Cls.Gen or Cls.Art ? u.K.Model : u.K.Id; var key = model[..Math.Min(2, model.Length)]; if (by.TryGetValue(key, out int t) && t != team) return true; by[key] = team; } return false; }

    // 这个人手里现在拿的是什么。物理表没有写明时按编制表轮着发
    void ArmFor(Uv u, int i, ref Mv m)
    {
        short raw = _B.Arm[i]; if (raw == m.Raw) return; m.Raw = raw; var key = KeyOf(raw); if (key == null) { if (m.Arm >= 0) return; var L = u.K.Arms; key = L.Length > 0 ? L[(i - u.O) % L.Length] : u.K.ArmKey; if (key == null) { m.Arm = -1; return; } }
        var nat = HeldLib.Nat(u.K.Id); var id = key + "|" + nat; lock (_armBy)
        {
            if (!_armBy.TryGetValue(id, out short a))
            {
                var d = GameDb.Get.Arm.GetValueOrDefault(key) ?? new ArmDef { Key = key, T = "rif", R = 300 }; var mk = HeldLib.MeshKey(key, nat); var bk = HeldLib.BayKey(key); var sn = d.Snd ?? ""; var v = new ArmView { Key = key, D = d, V = _held.FirstOrDefault(h => h.A.Key == mk), Bay = bk == null ? null : _held.FirstOrDefault(h => h.A.Key == bk), Fam = d.T == "pst" ? 'p' : d.T == "flm" || sn == "vil" ? 'h' : 'r', Lmg = d.T == "lmg", Smg = d.T == "smg", Rif = d.T == "rif", Flm = d.T == "flm", Atl = d.T == "atl", Rg = d.T == "kn", Dao = key == "dao", Gar = sn == "gar" };
                if (J.E(GameDb.Get.Raw, "BURST") is var bu && J.Fs(bu, sn) is { Length: > 1 } b) { v.Burst = Math.Max(1, (int)b[0]); v.Gap = b[1]; } v.Kick = v.Smg ? .5f : v.Lmg ? .75f : 1; a = (short)_arms.Count; _arms.Add(v); _armBy[id] = a;
            }
            m.Arm = a;
        }
    }

    static float Fr(float x) => x - MathF.Floor(x); static float Cl(float x, float a, float b) => x < a ? a : x > b ? b : x; static float Wrap(float a) => M0.Wrap(a); static float Sm(float x) { x = Cl(x, 0, 1); return x * x * (3 - 2 * x); } static float Hyp(float a, float b) => MathF.Sqrt(a * a + b * b);

    public void Frame(Stage s)
    {
        _A = s.A; _B = s.B; _al = s.Al; _now = s.T; _dtS = MathF.Max(0, _B.T - _A.T); _g = Cl(_now - _last, 0, .25f); _last = _now; _rig = s.Part<RigPart>(); _eye = s.Eye; _fwd = -s.Cam.GlobalBasis.Z; _sunDir = s.Sun; _t.Begin(); foreach (var h in _held) h.Begin(); foreach (var e in s.Events) OnEvent(e); Scale(s); Params(false); _snap = _fr0 < 3 || !_asked && _fr0 < 30; _fr0++; AskGuns();
        for (int q = 0; q < _u.Length; q++) if (!_u[q].Skip) UnitStep(_u[q]);
        StillStep(); _gang.Run(_job.Length, 1, _doMen); foreach (var v in _t.All) if (v.A.FineUsed < 0) Assets.WantFine(v.A); Horses(); Riders(); DrawExtras(); Flags(); _dirty.Clear(); foreach (var v in _t.All) { for (int i = 0; i < 6; i++) if (v.View[i] != null) _dirty.Add(v.View[i]); foreach (var b in v.Shade) _dirty.Add(b); } foreach (var h in _held) { foreach (var b in h.View) if (b != null) _dirty.Add(b); _dirty.Add(h.Shade); }
        _gang.Run(_dirty.Count, 8, _doBox); foreach (var b in _dirty) b.Push(); Budget();
    }

    // 各档用到多远。Stage.Q 的距离是按 1000 行像素、40 度视角定的；1440 行时一个 230 米外的人只有 15 个像素高，用不着三千个三角，所以中间两档收近一些
    void Scale(Stage s)
    {
        var q = s.Q; float vh = s.Root.GetViewport().GetVisibleRect().Size.Y; _k = s.Fovk * Cl(vh / 1000, .75f, 1.7f); float b = _k * _budget; _l0 = q.Lod0 * .62f * b; _l1 = q.Lod1 * .40f * b; _l2 = q.Lod2 * .62f * b; _h0 = q.Hero * s.Fovk * MathF.Sqrt(_budget); _h1 = _h0 * .42f;
        if (s.Real - _sunT > 1 || _sunNode == null) { _sunT = s.Real; _sunNode = s.Part<SkyPart>()?.Lamp ?? s.Root.GetNodeOrNull<DirectionalLight3D>("Sun"); if (_sunNode is { } l) { _rf = l.DirectionalShadowMaxDistance; _r0 = l.DirectionalShadowSplit1 * _rf; _r1 = l.DirectionalShadowSplit2 * _rf; _r2 = l.DirectionalShadowSplit3 * _rf; } else { _rf = q.ShadowFar; _r0 = _rf * .05f; _r1 = _rf * .15f; _r2 = _rf * .42f; } }
        _shLen = 2.2f * Cl(Hyp(_sunDir.X, _sunDir.Z) / MathF.Max(.08f, _sunDir.Y), 0, 7);
    }
    // 三角太多就把各档距离往回收，人少了再慢慢放开。目标按画质定
    void Budget() { long t = _pileTris; foreach (var v in _t.All) { for (int i = 0; i < 6; i++) if (v.View[i] != null) t += (long)v.View[i].N * v.A.Tris[i]; } float cap = _s.Q.Level switch { 0 => 1.6e6f, 1 => 3e6f, 2 => 5e6f, _ => 14e6f } * Cl(_s.Q.Far, .5f, 2), w = Cl(MathF.Sqrt(cap / MathF.Max(t, 1)) * _budget, .35f, 1); if (w < _budget - .02f || w > _budget + .04f) _budget += (w - _budget) * Math.Min(1, _s.Dt * 3); }

    float _wet = -1, _snow; // 天气变了才改材质参数
    void Params(bool all)
    {
        float wet = MathF.Max(_s.Rain, 0), snow = _s.Snow; if (!all && MathF.Abs(wet - _wet) < .02f && MathF.Abs(snow - _snow) < .02f) return; _wet = wet; _snow = snow; var fac = new Vector3[8]; for (int i = 0; i < 8 && i < _s.Setup.Factions.Count; i++) { var c = _s.FacCol((byte)i).SrgbToLinear(); fac[i] = new Vector3(c.R, c.G, c.B); }
        foreach (var v in _t.All) foreach (var m in new[] { v.A.MatNear, v.A.MatMid, v.A.MatFar }) { RenderingServer.MaterialSetParam(m, "wet", wet); RenderingServer.MaterialSetParam(m, "snow", snow); if (all) RenderingServer.MaterialSetParam(m, "fac", fac); } _hl.Param("wet", wet); _hl.Param("snow", snow); if (_fm[0].IsValid) RenderingServer.MaterialSetParam(_fm[0], "wet", wet);
    }

    // ---- 每队每帧一次：公共步点、旗手、欢呼 ----
    void UnitStep(Uv u)
    {
        ref var b = ref _B.U[u.I]; u.Shown = _s.Shown(u.I); var g = u.An; float v = b.Speed; if (v > .1f && u.Cls == Cls.Inf && !u.Ww) { ref readonly var K = ref g.By[v > 1.25f ? Q.march : Q.step]; if (K.N > 0) u.Vph = Fr(u.Vph + _g * Cl(v / K.V, .5f, 1.5f) / K.T); }
        u.Cheer = b.State == UState.Ok && (_now - u.CheerT < 6 || _B.Over && _B.Winner == b.Fac && u.Cls is not Cls.Veh and not Cls.Air); u.TgtD = b.Tgt >= 0 && b.Tgt < _B.U.Length ? Hyp(_B.U[b.Tgt].X - b.X, _B.U[b.Tgt].Z - b.Z) : 99; u.Turn = _dtS > 0 && MathF.Abs(Wrap(b.Dir - _A.U[u.I].Dir)) / _dtS > .1f;
        // 骑兵冲到枪阵、方阵跟前忽然停住：前排的马受惊立起来
        if (u.Cav && !u.Gen) { if (u.WasCharge && !b.Charge && u.LastSp > 3.5f && b.Tgt >= 0 && u.TgtD < 26 && (_B.U[b.Tgt].Form == Form.Square || _u[b.Tgt].K.Pike || _u[b.Tgt].K.Spear)) for (int i = u.O; i < u.O + u.N0; i++) { ref var m = ref _m[i]; if (_B.Alive[i] != 0 && Fr(m.Rnd * 57.3f + _now) < .6f && Row(u, i) == 0) { m.Ov = 3; m.OvT = _now + Fr(m.Rnd * 9.1f) * .25f; m.Hx = m.X; m.Hz = m.Z; m.Od = m.D; } } u.WasCharge = b.Charge; u.LastSp += (v - u.LastSp) * MathF.Min(1, _g * 2.5f); }
        // 近现代：下了新命令，班长挥一下手
        if (u.Ww && (b.OrdX != u.OrdX || b.OrdZ != u.OrdZ)) { if (u.OrdX != 0 || u.OrdZ != 0) for (int i = u.O; i < u.O + u.N0; i++) if (_B.Alive[i] != 0) { if (_B.Sta[i] == Pose.Stand && _m[i].Sp < .3f) _m[i].WaveT = _now; break; } u.OrdX = b.OrdX; u.OrdZ = b.OrdZ; }
        // 炮组里谁管哪样活照模拟里派的来；照本子演的场景没派活，就按活着的头几个人排
        if (u.Guns && u.Ww) { int c = 0; Array.Fill(u.Crew, -1); if (b.GunN > 0 && _B.Guns[b.GunO] is var gn) for (int j = 0; j < 6; j++) if ((u.Crew[j] = gn.Hand[j] - 1) >= 0) c = 6; for (int i = u.O; i < u.O + u.N0 && c < 6; i++) if (_B.Alive[i] != 0 && _B.St[i] != Do.Off) u.Crew[c++] = i; }
        // 旗手：离队伍中心最近的一个活人，倒下、震晕了换一个接着打
        if (u.Flag != null && b.N > 0 && (u.Bear < 0 || _B.Alive[u.Bear] == 0 || _B.Stun[u.Bear] > _now)) { u.Bear = -1; float bd = 1e9f; for (int i = u.O; i < u.O + u.N0; i++) if (_B.Alive[i] != 0 && _B.St[i] != Do.Off && _B.Stun[i] <= _now) { float d = Hyp(_B.X[i] - b.X, _B.Z[i] - b.Z); if (d < bd) { bd = d; u.Bear = i; } } }
        else if (b.N <= 0) u.Bear = -1;
    }
    // 站在第几排：按离队伍正面的深浅估
    int Row(Uv u, int i) { ref var b = ref _B.U[u.I]; if (b.Files <= 0 || b.Hd < .4f) return 0; int ranks = Math.Max(1, (b.N + b.Files - 1) / b.Files); if (ranks < 2) return 0; float q = (_B.X[i] - b.X) * MathF.Sin(b.Dir) + (_B.Z[i] - b.Z) * MathF.Cos(b.Dir); return Math.Clamp((int)MathF.Round((b.Hd - q) / (2 * b.Hd) * (ranks - 1)), 0, ranks - 1); }

    void DoMen(int a, int b) { for (int j = a; j < b; j++) { var q = _job[j]; var u = _u[q.U]; if (u.Ww) for (int i = q.A; i < q.B; i++) StepWw(u, i, ref _m[i]); else for (int i = q.A; i < q.B; i++) Step(u, i, ref _m[i]); } }

    // 画面上真实的移动速度：两份快照之间走了多远。脚步按它走，不会打滑
    void Speed(int i, ref Mv m, out float x, out float y, out float z, out float d)
    {
        float ax = _A.X[i], az = _A.Z[i], ay = _A.Y[i], bx = _B.X[i], bz = _B.Z[i], by = _B.Y[i], dx = bx - ax, dz = bz - az; if (dx * dx + dz * dz > 16) { ax = bx; az = bz; ay = by; dx = dz = 0; }
        x = ax + dx * _al; z = az + dz * _al; y = ay + (by - ay) * _al; float da = _A.Dir[i]; d = da + Wrap(_B.Dir[i] - da) * _al; if (_g > 0 && _dtS > 0) { float k = MathF.Min(1, _g * 11); m.Vx += (dx / _dtS - m.Vx) * k; m.Vz += (dz / _dtS - m.Vz) * k; m.Sp = Hyp(m.Vx, m.Vz); }
    }

    // 站在剖开看的那一层以上的人：楼板都拿掉了，人也别画
    bool Above(int i) => _hp is { Peel.Count: > 0 } && _B.In[i] >= 0 && _B.Y[i] > _hp.CutY(_B.In[i]); HousePart _hp;

    // ---- 1914 年以前 ----
    void Step(Uv u, int i, ref Mv m)
    {
        if (m.State == 2) return; var st = _B.St[i]; bool dead = _B.Alive[i] == 0; if (st == Do.Off || _B.Mnt[i] == Mount.Riding || dead && _B.DeadT[i] < 0) { m.On = false; m.Clip = -1; return; } if (dead && _B.DeadT[i] > _now) dead = false; if (!dead && !u.Shown || Above(i)) { m.On = false; m.Clip = -1; m.Ox = m.Oz = 0; return; }
        Speed(i, ref m, out float x, out float ys, out float z, out float d); float x0 = x, z0 = z; Pick p = default; p.F = -1; p.N = -1; ref var b = ref _B.U[u.I]; bool inside = _B.In[i] >= 0, bear = i == u.Bear && u.HasB; int own = 0; float s = u.Big ? .955f + .09f * m.Rnd : u.Cav ? .97f + .06f * m.Rnd : .955f + .085f * m.Rnd, lean = 0;
        if (dead)
        {
            float age = _now - _B.DeadT[i]; DeadPre(u, i, ref m, ref p, age); Down(i, age, u.Cav ? .55f : 1, ref x, ref z, out float hop, ref p, !u.Cav && !u.Big); d += m.J2 * (u.Big ? .2f : u.Cav ? m.Horse == 0 ? 1.7f : .5f : 1.5f) * MathF.Min(1, age * 1.1f); x += m.J1 * u.Jit + (u.Guns ? m.Ox : 0); z += m.J2 * u.Jit + (u.Guns ? m.Oz : 0); Play(u.An, i, ref m, ref p); if (!inside) ys = _s.Ground.Y(x, z); m.Y = ys + hop; if (!inside) lean = Slope(x, z, d, u.Big ? 2 : u.Cav ? 1 : .8f, ref m.Y, u.Cav || u.Big); if (hop > 0) lean = 0; m.X = x; m.Z = z; m.D = d; m.S = s; m.Lean = lean; Emit(u, i, ref m, true); Settle(u, i, ref m, age); return;
        }
        if (_B.Stun[i] <= _now && u.Guns && b.GunN > 0 && b.State == UState.Ok && b.Speed < .15f && !b.Engaged && Gunner(u, i, ref m, ref p)) own = 1; else if (u.Cav && m.Ov == 3 && _now >= m.OvT && _now - m.OvT < 2) { m.Ox = m.Hx - x; m.Oz = m.Hz - z; own = 2; }
        if (own != 2 && _B.Stun[i] <= _now && (own == 1 || m.Ox != 0 || m.Oz != 0)) // 炮手走到自己的站位，惊马停步以后追上来：走过去，不瞬移
        {
            float wx = own == 1 ? p.Gx - x : 0, wz = own == 1 ? p.Gz - z : 0, ex = wx - m.Ox, ez = wz - m.Oz, q = Hyp(ex, ez); if (q > .004f) { float go = _snap || !m.On ? q : MathF.Min(q, _g * (u.Cav ? MathF.Min(5, 1 + q * 1.6f) : own == 1 ? MathF.Min(1.5f, .35f + q * 2.2f) : 2.4f)); m.Ox += ex / q * go; m.Oz += ez / q * go; if (u.Cav) p.Lag = _g > 0 ? go / _g * .8f : 0; if (own == 1 && q > .28f) { p.N = (i - u.O) % 6 == 0 && !u.K.Bl ? Q.step : Q.gwalk; ref readonly var K = ref u.An.By[p.N]; m.Ph = Fr(m.Ph + go / MathF.Max(.1f, K.V * K.T)); p.F = m.Ph; p.Gd = MathF.Atan2(ex, ez); } } else if (own == 0) m.Ox = m.Oz = 0;
        }
        if (own == 1) { float tw = Wrap(Wrap(p.Gd - d) - m.Od); m.Od += _snap || !m.On ? tw : Cl(tw, -_g * 5, _g * 5); } else if (own == 2) d = m.Od; else if (!u.Cav && m.Od != 0) { m.Od *= MathF.Exp(-_g * 5); if (MathF.Abs(m.Od) < .01f) m.Od = 0; } if (!u.Cav) d += m.Od; x += m.Ox; z += m.Oz;
        if (p.N < 0) { float lag = p.Lag; if (u.Big) BigMan(u, i, ref m, ref p); else Man(u, i, ref m, ref p, bear, lag); } if (b.Spent && u.HasS) { int q = SwordOf(p.N); if (q >= 0) p.N = q; }
        if (own != 1 && !inside && b.Form != Form.Garrison) { float j = u.Jit * (b.Form == Form.Skirm && !u.Cav ? 0 : 1); x += m.J1 * j; z += m.J2 * j; } if (!u.Big) d += m.J1 * (own == 1 ? 0 : u.Cav ? .12f : .17f); Play(u.An, i, ref m, ref p);
        float dx = x - _eye.X, dz = z - _eye.Z, dy = ys - _eye.Y, dd = MathF.Sqrt(dx * dx + dy * dy + dz * dz); m.Y = ys; if (!inside && dd < 90 * _k * u.Bl) { if (MathF.Abs(x - x0) + MathF.Abs(z - z0) > .02f) m.Y += _s.Ground.Y(x, z) - _s.Ground.Y(x0, z0); if (dd < 60 * _k * u.Bl && b.Form != Form.Garrison) lean = Slope(x, z, d, u.Big ? 2 : u.Cav ? 1 : .45f, ref m.Y, u.Cav || u.Big); }
        m.X = x; m.Z = z; m.D = d; m.S = s; m.Lean = lean; Emit(u, i, ref m, false);
    }

    // 脚下的坡：前后各取 h 米远的高度，身子顺着坡切斜。四条腿的直接站在两头高度的中间
    float Slope(float x, float z, float d, float h, ref float y, bool four) { var (sn, cs) = MathF.SinCos(d); float a = _s.Ground.Y(x - sn * h, z - cs * h), b = _s.Ground.Y(x + sn * h, z + cs * h); if (four) y = (a + b) * .5f; return Cl((b - a) / (2 * h), -.6f, .6f); }

    // 倒下时被推出去：速度按 e^(−3.4t) 衰减；被炮弹、爆炸掀起来的先飞一段
    // 抛飞只用于已经失去战斗能力的人。用同一个滞空时长控制位移和姿势，
    // 避免落地后一边滑行一边继续原来两秒多的站立、跪倒动作。
    void Down(int i, float age, float k, ref float x, ref float z, out float hop, ref Pick p, bool onFoot)
    {
        float kx = _B.Kx[i], kz = _B.Kz[i], v = Hyp(kx, kz);
        float run = FallMotion(v, age, k, out hop, out float phase);
        x += kx * run;
        z += kz * run;
        if (onFoot && phase >= 0) p.F = phase;
    }

    internal static float FallMotion(float v, float age, float k, out float hop, out float phase)
    {
        hop = 0;
        phase = -1;
        if (v < .05f) return 0;
        if (v <= 3.5f) return (1 - MathF.Exp(-age * 3.4f)) / 3.4f;
        float vy = MathF.Min(4.5f, v * .55f) * k, air = 2 * vy / 9.8f;
        if (age < air) hop = MathF.Max(0, vy * age - 4.9f * age * age);
        phase = MathF.Min(1, age / air);
        float run = age < air ? age : air + (1 - MathF.Exp(-(age - air) * 5)) / 5;
        return MathF.Min(v, 9) / v * run * k;
    }

    // ---- 挑档位、写实例 ----
    void Emit(Uv u, int i, ref Mv m, bool dead)
    {
        m.On = true; bool burnt = dead && _B.DeadBy[i] == Cause.Fire; m.Tag = u.Look + (burnt ? 4 : 0) + m.Rnd * .98f; m.Spare = Inst.Mark(m.Mud, dead, u.Band); Put(u.V, u.Bl, ref m, dead, u.Ww ? i : -1, u);
    }

    void Put(KindView V, float bl, ref Mv m, bool dead, int arm, Uv u)
    {
        float dx = m.X - _eye.X, dy = m.Y + 1 - _eye.Y, dz = m.Z - _eye.Z, d = MathF.Sqrt(dx * dx + dy * dy + dz * dz), rad = V.A.Big ? 5.2f : 1.7f * bl + (dead ? .9f : 0); var c = new Vector3(m.X, m.Y + .9f, m.Z); bool see = _s.Sees(c, rad); float dep = dx * _fwd.X + dy * _fwd.Y + dz * _fwd.Z; bool sh = dep < _rf && (see || d < 12 || _s.Sees(c - new Vector3(_sunDir.X, 0, _sunDir.Z).Normalized() * (_shLen * .5f * bl), rad + _shLen * .5f * bl)); if (!see && !sh) return;
        Inst q = default; q.Place(m.X, m.Y, m.Z, m.D, m.S, m.Lean); q.Prev = m.Prev; q.PrevW = m.PrevW; q.Cut = -m.PrevNext; q.Spare = m.Spare; q.F0 = m.F0; q.F1 = m.F1; q.Mix = m.Mix; q.Tag = m.Tag; if (d > 130 * _k) q.Mix = 0; // 远处按 20 赫兹的原始帧放，少取一半贴图
        float e = d / bl * (.92f + .16f * m.Rnd); if (see) // 换档的远近按人错开，队伍里看不出一条线
        { int l = e < _l0 ? 2 : e < _l1 ? 3 : e < _l2 ? 4 : 5; if (l == 2) Fine(V, d, in q); else V.At(l).Add() = q; } int ring = dep < _r0 ? 0 : dep < _r1 ? 1 : dep < _r2 ? 2 : 3; if (sh) { if (ring == 0 && e > 45 * _k) ring = 1; V.Shade[ring].Add() = q; }
        if (arm >= 0 && m.Arm >= 0) Hold(u, ref m, in q, d, see, sh ? ring : 9, dead, arm);
    }
    // 凑到跟前的几百人换精细网格
    void Fine(KindView V, float d, in Inst q)
    {
        float r = V.A.Big ? 2.4f : V.A.Cav || V.A.U.Gun ? 1.5f : 1, r0 = _h0 * r, r1 = _h1 * r; if (d < r1 * 2.2f) V.A.FineUsed = -1; // 快走到跟前了：主线程看见 −1 就去读最精细那档
        if (d < r1 && V.View[0] is { } a && Cap(a, 160, in q)) return; if (d < r0 && V.View[1] is { } b && Cap(b, 420, in q)) return; V.At(2).Add() = q;
    }
    static bool Cap(Batch b, int cap, in Inst q) { if (b.N >= cap) return false; int k = System.Threading.Interlocked.Increment(ref b.N) - 1; if (k >= Math.Min(cap, b.D.Length)) { System.Threading.Interlocked.Decrement(ref b.N); return false; } b.D[k] = q; return true; }

    // ---- 倒下以后不再动的转给静态批次 ----
    void Settle(Uv u, int i, ref Mv m, float age) { m.State = 1; if (_now - m.CutT > 1.2f && age > (u.Big ? 6 : 4) && m.Clip != Q.hurt && !(m.Clip == Q.dieB && age < 14 + m.Rnd * 30 && Fr(m.Rnd * 71) < .16f)) lock (_settle) _settle.Add(i); }

    public void Unload(Stage s)
    {
        if (_need == null) return; foreach (var k in _need) Assets.Release(k); _need = null; StillFree(); FlagFree(); foreach (var h in _held) h.Free(); _held.Clear(); _hl?.Free(); _hl = null; _t?.Free(); _t = null; _arms.Clear(); _armBy.Clear(); _dirty.Clear(); _bore.Clear(); _wait.Clear(); Extras.Clear(); _loose.Clear(); _m = []; _u = []; _job = []; _sunNode = null; _lo = _pack = null; _s = null; Assets.Sweep();
    }

    // ---- 给特效和声音用 ----
    // 武器骨头这一帧的位姿。At 把枪上的一点搬到世界里，次序和 held.gdshaderinc、soldier.gdshaderinc 的 vertex() 一步一步相同：混帧、后坐、边走边打的转身、放大切斜朝向
    readonly struct Grip
    {
        readonly Vector3 _x, _y, _z, _o, _at; readonly float _kick, _c, _s, _cs, _sn, _k, _lean;
        public Grip(in Mv m, float[] W, bool blend)
        {
            Span<float> r = stackalloc float[12]; int a = (int)m.F0 * 12, b = (int)m.F1 * 12, c = (int)m.Prev * 12; float mx = blend ? m.Mix : 0;
            int next = (int)m.PrevNext; float oldMix = m.PrevNext - next;
            for (int k = 0; k < 12; k++)
            {
                float v = W[a + k] + (W[b + k] - W[a + k]) * mx, old = W[c + k];
                if (oldMix > 0) old += (W[next * 12 + k] - old) * oldMix;
                r[k] = v + (old - v) * m.PrevW;
            }
            _x = new(r[0], r[4], r[8]); _y = new(r[1], r[5], r[9]); _z = new(r[2], r[6], r[10]); _o = new(r[3], r[7], r[11]); _at = new(m.X, m.Y, m.Z); _k = m.S; _lean = m.Lean; (_sn, _cs) = MathF.SinCos(m.D);
            _kick = m.Prev - MathF.Floor(m.Prev); float t = m.F0 - MathF.Floor(m.F0); (_s, _c) = t > 0 ? MathF.SinCos((t - .5f) * 3.4f) : (0, 1);
        }
        public Vector3 At(Vector3 v)
        {
            var p = _x * v.X + _y * v.Y + _z * v.Z + _o; p.Y += _kick * .055f * MathF.Max(p.Z - .05f, 0); p.Z -= _kick * .034f; float x = _c * p.X + _s * p.Z, z = _c * p.Z - _s * p.X;
            return new Vector3(_at.X + _k * (_cs * x + _sn * z), _at.Y + _k * (p.Y + _lean * z), _at.Z + _k * (_cs * z - _sn * x));
        }
    }

    // 画面上这个人手里那支枪：p 膛口，d 枪管指的方向，tail 肩扛的筒子的后口（别的枪等于 p）。
    // 没画出来的人、双手占着没画枪的动作、手里不是枪的，返回 false。只读这一帧算好的姿势，要在 Frame 之后叫
    public bool Barrel(int man, out Vector3 p, out Vector3 d, out Vector3 tail)
    {
        p = d = tail = default; if (_s == null || (uint)man >= (uint)_m.Length) return false; ref var m = ref _m[man]; var u = _u[_un[man]]; if (!m.On || m.State == 2 || m.Clip < 0 || u.Big || u.An?.Wp is not { } W) return false;
        float far = _eye.DistanceTo(new Vector3(m.X, m.Y + 1, m.Z)); var v = u.Bore; HeldAsset g = null; bool tube = false;
        if (u.Ww)
        {
            if (m.Arm < 0 || Q.Bare[m.Clip]) return false; var a = _arms[m.Arm]; if (a.V == null || a.Dao) return false; tube = a.Atl; g = a.V.A;
            if (far > 95 * _k && a.Fam != 'p' && _lo != null) g = _lo.A; v = g.Bore[g.Pick(g == _lo?.A ? 2 : far < _h0 * 1.06f ? 0 : far < _l0 ? 1 : 2)]; // 和 Hold 挑的是同一档：远处的长枪都画成一根一样长的棍子
        }
        else if (v == default) return false;
        var q = new Grip(m, W, far <= 130 * _k); p = q.At(v); d = (p - q.At(new Vector3(v.X, v.Y - .4f, v.Z))).Normalized(); tail = tube ? q.At(new Vector3(v.X, g.Tail, v.Z)) : p; return true;
    }
    // 队里哪个人正端着火焰喷射器站在 p 跟前（纵火的事件里只有队号）。没有返回 −1
    public int Flamer(int un, Vector3 p)
    {
        if ((uint)un >= (uint)_u.Length) return -1; var u = _u[un]; int o = -1; float best = 4; for (int i = u.O; i < u.O + u.N0; i++) { ref var m = ref _m[i]; if (!m.On || m.Arm < 0 || !_arms[m.Arm].Flm || _B.Alive[i] == 0) continue; float dx = m.X - p.X, dz = m.Z - p.Z, d = dx * dx + dz * dz; if (d < best) { best = d; o = i; } } return o;
    }
    // 这个人手里那件家伙的头现在在哪里、朝哪边（枪是膛口，矛是尖端，弓是握弓的手和箭的方向）。没在画面上的人、象背和战车上的人按姿势估
    public (Vector3 P, Vector3 D) Muzzle(int man)
    {
        if (_s == null || man < 0 || man >= _m.Length) return default; if (Barrel(man, out var gp, out var gd, out _)) return (gp, gd); ref var m = ref _m[man]; var u = _u[_un[man]];
        if (!m.On || m.Clip < 0 || u.Big || u.An?.Wp is not { } W) { float d = _s.ManDir(man), y = _B.Sta[man] switch { Pose.Prone => .34f, Pose.Crouch => 1.0f, _ => u.Ele ? 3.1f : u.Cav || u.Big ? 2.3f : 1.42f }; var f = new Vector3(MathF.Sin(d), 0, MathF.Cos(d)); return (_s.Man(man) + f * .9f + Vector3.Up * y, f); }
        var q = new Grip(m, W, true); bool bow = u.K.Proj == "arrow" && !u.Ww; var tip = bow ? Vector3.Zero : new Vector3(0, u.Ww ? .8f : u.As?.Tip ?? 1.1f, 0); var p = q.At(tip); var g = q.At(tip + (bow ? Vector3.Back : Vector3.Up) * .2f) - p; return (p, g.LengthSquared() < 1e-6f ? new Vector3(MathF.Sin(m.D), 0, MathF.Cos(m.D)) : g.Normalized());
    }
    // 画面上这个人站在哪里（和模拟位置差几十厘米：队列里的错落、炮手的站位、倒地时滑出去的一段）
    public Vector3 Spot(int man) => _s != null && man >= 0 && man < _m.Length && _m[man].On ? new Vector3(_m[man].X, _m[man].Y, _m[man].Z) : _s.Man(man);
    // 这个人正在演的动作和演到第几秒：声音部件对脚步、通条、扳机声
    public (string Clip, float T) Doing(int man) { if (_s == null || man < 0 || man >= _m.Length || !_m[man].On || _m[man].Clip < 0) return ("", 0); ref var m = ref _m[man]; ref readonly var K = ref _u[_un[man]].An.By[m.Clip]; return (An.Name(m.Clip), m.F * K.T / Math.Max(1, K.Loop ? K.N : K.N - 1)); }
}
