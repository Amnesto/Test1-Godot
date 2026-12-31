using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public static partial class Registry { static partial void Squad() { Battle.Brains.Add((b, u) => u.K.Modern && u.Cls is Cls.Inf or Cls.Gen or Cls.Art && u.K.Modern ? new SquadBrain(b, u) : null); Battle.Mods.Add(b => new GunSys(b)); } }

// 1914 年以后的班：没有队形，每个人自己找掩体、自己瞄准。规矩照 docs/spec/sim_modern.md；谁中弹、谁炸死由物理引擎决定，这里只管人怎么想、怎么动。
// 分工：Squad.cs 状态和命令，Plan 找位置和走法，Think 每刻的判断、士气、溃散，Move 走位和姿势，Fire 开火、投弹、白刃，House 屋里；机枪组、炮组多出来的事在 Gun（架炮、挪炮、分工）、GunFire（挑目标、开炮）、Tow（套马、挂车）
// 时序：Think 串行；Men、Act 并行，只写自己班的人。Men 里不许看别人的姿势和房间号（那一刻正在改），要看的都放到 Act
public sealed partial class SquadBrain : Brain
{
    // 米每秒，满负荷的步兵
    const float Walk = 1.55f, Jog = 2.7f, Rush = 4.1f, Stoop = 2, Crawl = .62f, Climb = .9f, InWalk = 1.25f, InGo = 2.3f, DT = C.DT;
    enum Arms : byte { Rifle, Lmg, Smg, Pistol, Flame, Launcher, Tube }                        // Launcher：榴弹发射器、掷弹筒、小迫击炮（手里另有一把手枪）；Tube：火箭筒、肩扛导弹
    sealed class Gear { public WeaponDef W; public ArmDef A; public Arms T; public int Gap = 2, Rpm = 600; public bool Guided, Sky, Heavy; }   // Gap 连发时隔几刻一颗；Sky 只打飞机；Heavy 反坦克枪
    static Gear[] _gear; static readonly object _gl = new();
    static Gear[] Gears(PhysDb p) { lock (_gl) { if (_gear != null) return _gear; var g = new Gear[p.Weapons.Length]; foreach (var w in p.Weapons) { int d = w.Key.IndexOf('.'); if (!GameDb.Get.Arm.TryGetValue(d < 0 ? w.Key : w.Key[..d], out var a)) continue; g[w.Id] = new Gear { W = w, A = a, T = a.T switch { "lmg" => Arms.Lmg, "smg" => Arms.Smg, "pst" => Arms.Pistol, "flm" => Arms.Flame, "kn" => Arms.Launcher, "atl" => Arms.Tube, _ => Arms.Rifle }, Gap = w.Per >= 6 ? 1 : 2, Rpm = w.Rpm > 0 ? (int)w.Rpm : w.Per >= 6 ? 1200 : 600, Guided = w.Ammo.Guide != Guide.None, Sky = a.Aam != null || w.Ammo.Guide != Guide.None && w.Ammo.Fuze == 4, Heavy = a.Ap >= 12 && a.T == "rif" }; } return _gear = g; } }

    // 一个兵自己的打算
    sealed class Sol
    {
        public float Gx, Gz, Fx, Fz, Lo, Ab, Stk, Best = 1e9f, BestT, Q; public int Wi, Mi, Slot = -1, Try, Ph, Pb = -1; public bool On = true, Trn, Ask; public List<Vector2> Mp; // G 要去的点，F 到了朝哪边，Lo 走在路线左右几米，Ab 什么时候动身，Slot 占的掩体，On 到位了，Mp 自己绕的路，Ask 要一条，Ph 进出碉堡走到第几步，Pb 刚从哪座出来
        public Gear G; public int Gr, Rg; public float RgT;                                    // 手榴弹、枪榴弹还有几颗
        public byte Th; public float ThT, ThD; public Vector3 ThP, ThV; public WeaponDef ThW; public int ThH = -1; // 正在扔：1 手榴弹 2 反坦克手雷；从什么时候起；落点；ThH ≥0 是扔进这栋房子
        public int Bn; public float Bs; public Vector3 Bv; public bool Exp;                // 这次点射还剩几颗、每颗的压制、瞄准解；Exp 探出身子可以打了
        public RoomWalk W; public byte Pass, Jump; public bool Door; public RoomGate Gate; public int Team, Seat, Hf = -1, Eye = -1, Spot = -1; public bool Same, Drop; public float Wait; // Pass 1 正在进门 2 正在出门；Seat 组里第几个；Hf 屋里盯着的敌人；Same 敌人和我同一间；Eye 隔壁哪间有敌人；Spot 已经分到哪间的站位；Drop 位子作废；Wait 堵在路上多久
        public float Hd, Rest, HeldT, HeldAt, Sx, Sz, SideT, SideEnd, Hx, Hz, DrT, Dr; public bool Aside, Sided; public int Want = -1; public Vector3 Bto;  // Hd 正往哪边走，Rest 放下枪跑到什么时候；HeldT 从什么时候起让自己人挡住、HeldAt 上一次挡住；Aside 正往 S 挪几步、到 SideEnd 不成就算了、SideT 以前不再挪、Sided 刚挪完还没打；H 本来分给他的位置；DrT 以前边跑边往 Dr 那边偏；Want 想换过去的掩体；Bto 这次点射瞄的地方
        public int Veh = -1;                                                                   // 自己找到的战车（编队号）
        public sbyte Job = -1; public bool Ride;                                                                 // 炮组里干什么：0 炮手 1 副炮手 2 以后的帮手，−1 不管炮；Ride 坐在炮车、马背、汽车上
    }

    readonly Men M; readonly LandState L; readonly Cover Cv; readonly PhysDb Db; readonly KindPhys Kp; readonly Kind K; readonly int O, N0; readonly Sol[] S; readonly Func<int, bool> _free; readonly bool _hq, _flm;
    readonly WeaponDef _hg, _vtW, _rgW, _tube; readonly float _hgR; int _fst, _vt, _at;          // 手榴弹杀伤半径；班里共用的：一次性火箭筒、反坦克手雷、火箭弹还有几发
    public int Mode, FloorPref; public float Face;                                              // Mode 0 自己看着办 1 站 2 蹲 3 趴；FloorPref 0 整栋 1 楼上 2 底层
    List<Vector2> _path; List<float> _pw; bool _trp; int _mv;                      // 班的路线、每个拐点有多宽、是不是沿着战壕走；还有几个人没到位
    int _bd; float _bdT, _atT, _fcT, _tnT, _pinT, _meT, _hgT, _shell, _shX, _shZ, _shT, _mp; bool _halfTr, _rush; Unit _rushBy;
    int _hin = -1, _gH = -1; RoomGate _gate; float _gT;                                         // 打算进哪栋房子、走哪个口子
    float _rx, _rz, _hot = -99, _area = -99, _ax, _az, _ay; readonly List<int> _pick = [], _ord = []; readonly List<Vector2> _spots = [];
    float _nx, _nz, _nt = -9;                                                                  // 刚扔出去的手榴弹落在哪儿、什么时候：别的班看这个，免得都往一处扔

    public SquadBrain(Battle b, Unit u) : base(b, u)
    {
        M = b.M; L = b.L; Cv = b.Cover; Db = b.Ph; K = u.K; Kp = Db.Of(K); O = u.O; N0 = u.N0; S = new Sol[N0]; _hq = u.Cls == Cls.Gen; for (int j = 0; j < N0; j++) S[j] = new Sol(); _free = Open; var g = Gears(Db); string nat = K.Nat ?? PhysDb.NatOf(K);
        _hg = Db.Grenade(nat); _vtW = Db.AtGrenade(nat); _rgW = Db.RifleGrenade(nat); _tube = Db.Tube(nat); string key = Db.ThrowKey(nat); var raw = GameDb.Get.Raw; _hgR = key == null ? 5 : MathF.Max(3, J.F(J.E(J.E(raw, "HG"), key), "R", 5)); _fst = K.Fst; _vt = _vtW != null && !_hq ? K.Sto || K.FoeV ? 4 : 2 : 0;
        bool tube = false, msl = false; foreach (string a in K.Arms) if (GameDb.Get.Arm.TryGetValue(a, out var d)) { tube |= d.T == "atl" && d.Aam == null; msl |= d.Msl != null; _flm |= d.T == "flm"; } _at = K.Gen is Gen.Ww1 or Gen.Ww2 ? 99 : tube ? msl ? 4 : K.FoeV ? 9 : 6 : 0;  // 二战的火箭筒组有弹药手跟着，网页版不限
        int rg = key == null ? 0 : J.I(J.E(J.E(raw, "RG"), key), "m", 3), left = K.Rg; for (int j = 0; j < N0; j++) { var s = S[j]; s.Q = M.Rnd[O + j] * 13.7f % 1; int wid = Kp.Squad.Length > 0 ? Kp.Squad[j % Kp.Squad.Length] : Kp.Weapon; s.G = wid >= 0 ? g[wid] : null; }
        for (int w = 0; w < 2; w++) for (int j = N0 - 1; j >= 0 && left > 0; j--) if (S[j].Rg == 0 && S[j].G != null && _rgW != null && (w == 0 ? S[j].G.T == Arms.Launcher : S[j].G.T == Arms.Rifle)) { S[j].Rg = rg; left--; }                       // 榴弹先给扛发射器的，剩下的给排在后面的步枪手
        foreach (var s in S) s.Gr = _hg == null ? 0 : Math.Min(K.Gr, s.G?.T is Arms.Lmg or Arms.Tube ? 1 : 99);                             // 扛机枪、火箭筒的手里腾不开，少带
        Issue(); FpvStock = FpvMax = J.I(K.Raw, "fpv");
    }
    bool Up(int i) => M.Alive[i] == 1; WeaponDef Wp(int i) => M.Arm[i] >= 0 ? Db.Weapons[M.Arm[i]] : null;
    bool Open(int c)                                                                             // 这个位置能不能占：别人占着、碉堡里有敌人都不行
    {
        if (!Cv.Free(c, O, N0)) return false; if (Cv.S[c].K == CovK.Pill) foreach (int j in B.Grid.Around(Cv.S[c].X, Cv.S[c].Z, 3)) if (M.Alive[j] == 1 && B.Foe(U, B.Units[M.Un[j]]) && B.Units[M.Un[j]].Cls != Cls.Air) return false; return true;
    }

    public override void Deploy()
    {
        Face = U.Dir; U.Form = Form.Loose; U.Files = N0; U.Ranks = 1; U.Order = Order.Of(Ord.Hold); for (int j = 0; j < N0; j++) { int i = O + j; var r = B.Rng(i, Use.Spawn, 5); M.X[i] = U.X; M.Z[i] = U.Z; M.Tm[i] = r.F() * 2; S[j].Gx = U.X; S[j].Gz = U.Z; S[j].Fx = MathF.Sin(U.Dir); S[j].Fz = MathF.Cos(U.Dir); }
        var spec = B.Setup.Factions[U.Fac].Units[U.Id - B.Fac[U.Fac].Units[0].Id];
        if (U.Cls == Cls.Inf && (uint)spec.Fort < (uint)L.D.Forts.Length) GuardYard(L.D.Forts[spec.Fort]);
        else Post(U.X, U.Z, U.Dir, true);
        Mid();
    }
    // 部署时沿院墙内侧驻防，避免按普通散兵选到院外的掩体。
    void GuardYard(Fort f)
    {
        U.Form = Form.Garrison; _hin = -1; _gate = null;
        for (int i = O; i < O + N0; i++) { Cv.Release(i); M.In[i] = -1; M.Rm[i] = -1; M.Fl[i] = 0; M.Foe[i] = -1; S[i - O].Slot = -1; }
        _pick.Clear();
        for (int k = 0; k < Cv.N; k++)
        {
            ref var c = ref Cv.S[k];
            if (!c.Dead && c.Owner < 0 && c.Ref == f.I && Cv.From(k) == Cover.Src.Fort && Rooms.InYard(f, c.X, c.Z)) _pick.Add(k);
        }
        for (int j = 0; j < N0; j++)
        {
            var s = S[j]; Rooms.Ring(f, j, N0, out s.Gx, out s.Gz, out float dir); (s.Fx, s.Fz) = MathF.SinCos(dir);
            int best = -1; float d = 9;
            foreach (int k in _pick) { ref var c = ref Cv.S[k]; if (c.Owner >= 0) continue; float r = M0.Hyp(c.X - s.Gx, c.Z - s.Gz); if (r < d) { best = k; d = r; } }
            if (best >= 0) Claim(O + j, best, s.Fx, s.Fz);
        }
        _pick.Clear(); Stood();
    }
    // 直接摆到 (x,z)：开战前拖动部署、下车落地都用它
    public void Put(float x, float z, float dir) { U.Form = Form.Loose; U.X = x; U.Z = z; Face = U.Dir = dir; _path = null; _as = null; U.Order = Order.Of(Ord.Hold); for (int j = 0; j < N0; j++) { M.X[O + j] = x; M.Z[O + j] = z; M.In[O + j] = -1; M.Rm[O + j] = -1; M.Fl[O + j] = 0; S[j].Pass = 0; S[j].W?.Clear(-1); S[j].Hf = -1; } Post(x, z, dir, true); for (int i = O; i < O + N0; i++) { M.Px[i] = M.X[i]; M.Pz[i] = M.Z[i]; M.Y[i] = M.Py[i] = L.Y(M.X[i], M.Z[i]) + M.Fl[i]; M.Pdir[i] = M.Dir[i]; } Mid(); }

    public override bool Cmd(in Order o)
    {
        if (U.RideIn >= 0) return false;                                                         // 坐在车里：由载具模块处理
        if (o.T is Ord.Move or Ord.Garrison or Ord.Bomb && o.House >= L.D.Houses.Length) return false;
        switch (o.T)
        {
            case Ord.Stance:
                // 再按一次切回自动由界面按选中的整组判断。部署命令开战时会重放，不能在每个班里再切一次。
                if (o.V is < 0 or > 3) return false;
                Mode = o.V; for (int i = O; i < O + N0; i++) M.Dk[i] = 0; return true;
            case Ord.Floor:
                if (FloorPref == o.V) return true; FloorPref = o.V; if (_as != null) return true; int h = _hin >= 0 ? _hin : HomeOf(U); if (h < 0 || !Rooms.Livable(L, h)) return true; var q = L.D.Houses[h]; if (_path != null && U.Order.T == Ord.Move) Go(q.X, q.Z, U.Order.HasDir ? U.Order.Dir : float.NaN, U.Run); else { Post(q.X, q.Z, Face); Start(.8f); } return true;
            case Ord.Hold or Ord.Halt: Quit(); U.Order = Order.Of(Ord.Hold); U.Charge = false; U.Run = false; _area = -99; if (Mine) { _path = null; if (_team != null) return true; PostGun(A.P.X, A.P.Z, Face, false, false, true); Start(.4f); return true; } _path = null; Post(U.X, U.Z, Face, false, 9); Start(.4f); return true;
            case Ord.Attack:
                if (o.Target < 0 || o.Target >= B.Units.Count) return false; var e = B.Units[o.Target]; if (e.N < 1 && e.Cls != Cls.Veh || !B.Foe(U, e) || e.Cls == Cls.Air && !K.Aam) return false; Quit(); U.Order = o; U.Order.Run |= o.Charge; if (Mine) { if (e.Cls == Cls.Air) return false; U.Order.Charge = false; _atT = 3; _area = -99; CloseGun(e, true); return true; } U.Charge = o.Charge && e.Cls != Cls.Air; _atT = 0; _area = -99; U.Tgt = e; U.TgtD = M0.Hyp(e.X - U.X, e.Z - U.Z); if (e.Cls != Cls.Air) Close(e, true); return true;
            case Ord.Move or Ord.Garrison:
                float x = Math.Clamp(o.X, -B.Edge, B.Edge), z = Math.Clamp(o.Z, -B.Edge, B.Edge); int at = o.House >= 0 && Rooms.Livable(L, o.House) ? o.House : Rooms.At(L, x, z, .6f); if (at >= 0 && o.House >= 0) { x = L.D.Houses[at].X; z = L.D.Houses[at].Z; }
                Quit(); _area = -99; if (at >= 0 && !_hq && !Mine && FoesIn(at) > 0 && Storm(at, null)) return true;                                               // 点的房子里有敌人：直接去夺
                U.Order = o; U.Order.T = Ord.Move; U.Order.X = x; U.Order.Z = z; U.Charge = false; U.Tgt = null; Go(x, z, o.HasDir ? o.Dir : float.NaN, o.Run, false, o.Face && o.HasDir); return true;
            case Ord.Bomb:                                                                       // 压住一块地方、一栋房子：走到打得着的地方，照着那儿打
                if (_hq || _hg == null && K.Arms.Length == 0) return false; Quit(); U.Charge = false; U.Order = o; float ox = o.X, oz = o.Z; if (o.House >= 0) { ox = L.D.Houses[o.House].X; oz = L.D.Houses[o.House].Z; } U.Order.X = ox; U.Order.Z = oz; _ax = ox; _az = oz; _ay = L.Y(ox, oz) + (o.House >= 0 ? 1.8f : .5f); _area = B.T + 60; if (Mine) { _area = 1e9f; A.Has = false; float D = M0.Hyp(ox - A.P.X, oz - A.P.Z); if (D > A.Range * .97f || D < A.Near || !A.Lob && !L.LosY(A.P.X, A.P.Z, L.Y(A.P.X, A.P.Z) + 1.2f, ox, oz, _ay + .5f)) { FirePos(ox, oz, D < A.Near ? A.Near * 1.25f : MathF.Min(D, A.Range * .85f), out float gx, out float gz); Go(gx, gz, MathF.Atan2(ox - gx, oz - gz), o.Run, false, true); } return true; }
                float R = MathF.Min(Reach() * .7f, 260), d = M0.Hyp(ox - U.X, oz - U.Z); if (d > R || !L.LosY(U.X, U.Z, L.Y(U.X, U.Z) + 1.2f, ox, oz, _ay)) { float k = MathF.Max(0, 1 - R * .85f / MathF.Max(1, d)); Go(U.X + (ox - U.X) * k, U.Z + (oz - U.Z) * k, MathF.Atan2(ox - U.X, oz - U.Z), o.Run); } else { _path = null; Post(U.X, U.Z, MathF.Atan2(ox - U.X, oz - U.Z), false, 10); Start(.4f); } return true;
        }
        return false;
    }
    void Start(float w) { for (int j = 0; j < N0; j++) { var r = B.Rng(O + j, Use.Move, 3); S[j].Ab = B.T + r.F() * w; S[j].Mp = null; S[j].Stk = 0; S[j].Best = 1e9f; S[j].Try = 0; } }
    // 班里大多数人的枪能打多远
    float Reach() => K.Range > 60 ? K.Range : 60;

    // ---- 别人问的 ----
    public (int hand, int rifle, int tube, int at, int rocket) Stock() { int h = 0, g = 0; for (int j = 0; j < N0; j++) if (Up(O + j)) { h += S[j].Gr; g += S[j].Rg; } return (h, g, _fst, _vt, _at < 99 ? _at : -1); } // 界面：手榴弹、枪榴弹、火箭筒、反坦克手雷、火箭弹还剩几发（−1 不限）
    public bool Moving => _mv > 0; public bool Trenching => _trp; public int Storming => _as?.H ?? -1; public int Lodged => HomeOf(U);     // 正在强攻、正待着的房子
    public IReadOnlyList<Vector2> Route => _path;                                                // 界面画路线用
    // 点在 (x,z) 上下令以后大家会站到哪儿：界面预览用，不占位置
    public int Preview(float x, float z, List<Vector2> o) { Threat(x, z, float.NaN, out float tx, out float tz); Plan(x, z, tx, tz, U.N, -1, true, out _); o.Clear(); foreach (int c in _pick) { Cv.Pos(c, tx, tz, out float X, out float Z, out _, out _); o.Add(new(X, Z)); } return o.Count; }
}
