using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public static partial class Registry
{
    static partial void Vehicle() { Battle.Brains.Add((b, u) => u.Cls == Cls.Veh ? new VehBrain(b, u) : null); Battle.Mods.Add(b => new Vehicles(b)); }
}

// 全部车辆：移动、残骸、弃车的人、坐车，还有挨打的外壳（IHulls，在 Vehicles.Hull.cs）。
// 别的模块用 Vehicles.Of(battle) 找到它：Room、Seat、Drop 管上下车，Bail 是弃了车在地上跑的人（画面要画）
public sealed partial class Vehicles : ISystem, IHulls
{
    public readonly Battle B; public readonly List<VehBrain> All = []; public int[] RockHead, RockNext = []; public short[] RockId = [];
    public Vehicles(Battle b) { B = b; b.Hulls.Add(this); b.Carriers.Add(this); }
    public static Vehicles Of(Battle b) { foreach (var s in b.Systems) if (s is Vehicles v) return v; return null; }
    public void Add(VehBrain v) { if (RockHead == null) Rocks(); All.Add(v); }

    // 4 米格子里的大石头：车撞不动
    void Rocks()
    {
        var D = B.L.D; RockHead = new int[LandData.NN * LandData.NN]; Array.Fill(RockHead, -1); var nx = new List<int>(); var id = new List<short>(); static int Cl(float v) => Math.Clamp((int)((v + 700) / 4), 0, LandData.NN - 1);
        for (int k = 0; k < D.Rocks.Length; k++) { var q = D.Rocks[k]; if (q.R < .7f) continue; int i1 = Cl(q.X + q.R), j1 = Cl(q.Z + q.R); for (int j = Cl(q.Z - q.R); j <= j1; j++) for (int i = Cl(q.X - q.R); i <= i1; i++) { int c = j * LandData.NN + i; id.Add((short)k); nx.Add(RockHead[c]); RockHead[c] = nx.Count - 1; } } RockNext = nx.ToArray(); RockId = id.ToArray();
    }

    public void Start() { foreach (var v in All) v.R.Frame(); Bin(); }
    public void Think()
    {
        foreach (var v in All) { var r = v.R; r.Px = r.X; r.Py = r.Y; r.Pz = r.Z; r.Pdir = r.Dir; r.Ppitch = r.Pitch; r.Proll = r.Roll; for (int i = 0; i < r.Wp.Length; i++) r.TurP[i] = r.Tur[i]; if (r.Dead) Hulk(v); } if (Bail.Count > 0) Runners(); if (B.Tick % C.HZ == 0) foreach (var v in All) if (!v.R.Dead && v.U.State == UState.Ok) Auto(v);
    }
    public void Move() { foreach (var v in All) if (!v.R.Dead && v.U.Here) v.Drive(); if (_lifts.Count > 0) Cargo(); if (All.Count > 0) Bin(); }
    public void Act() { }
    public void After() { }
    Missiles _ms; public bool Flying(int un, int arm) => (_ms ??= Missiles.Of(B)).Flying(un, arm);                         // 这件武器打出去的导弹还在飞吗

    // ---------- 64 米格子：弹丸只查附近的车 ----------
    const int CN = 22; readonly int[] _cs = new int[CN * CN + 1], _cw = new int[CN * CN]; VehRec[] _cv = []; float _top = -1e9f; int _nv;
    static int Cc(float v) => Math.Clamp((int)((v + 704) / 64), 0, CN - 1);
    void Bin()
    {
        Array.Clear(_cs); _top = -1e9f; _nv = 0; int n = 0; foreach (var b in All) { var v = b.R; if (b.U.State == UState.Wait) continue; _nv++; float e = v.Ty.R; _top = MathF.Max(_top, v.Y + v.Ty.Top + 1); int i1 = Cc(v.X + e), j1 = Cc(v.Z + e); for (int j = Cc(v.Z - e); j <= j1; j++) for (int i = Cc(v.X - e); i <= i1; i++) { _cs[j * CN + i]++; n++; } }
        if (_cv.Length < n) _cv = new VehRec[n * 2 + 8]; int s = 0; for (int c = 0; c < CN * CN; c++) { int k = _cs[c]; _cs[c] = _cw[c] = s; s += k; } _cs[CN * CN] = s;
        foreach (var b in All) { var v = b.R; if (b.U.State == UState.Wait) continue; float e = v.Ty.R; int i1 = Cc(v.X + e), j1 = Cc(v.Z + e); for (int j = Cc(v.Z - e); j <= j1; j++) for (int i = Cc(v.X - e); i <= i1; i++) _cv[_cw[j * CN + i]++] = v; }
    }
}
