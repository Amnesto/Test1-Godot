using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public static partial class Registry
{
    static partial void Vehicle() { Battle.Brains.Add((b, u) => u.Cls == Cls.Veh ? new VehBrain(b, u) : null); Battle.Mods.Add(b => new Vehicles(b)); }
}

// 全部车辆：移动、残骸、弃车的人、坐车、导弹，还有挨打的外壳（IHulls，在 Vehicles.Hull.cs）。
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
        if (All.Count == 0) return; foreach (var v in All) { var r = v.R; r.Px = r.X; r.Py = r.Y; r.Pz = r.Z; r.Pdir = r.Dir; r.Ppitch = r.Pitch; r.Proll = r.Roll; for (int i = 0; i < r.Wp.Length; i++) r.TurP[i] = r.Tur[i]; if (r.Dead) Hulk(v); } Runners(); if (B.Tick % C.HZ == 0) foreach (var v in All) if (!v.R.Dead && v.U.State == UState.Ok) Auto(v);
    }
    public void Move() { if (All.Count == 0) return; foreach (var v in All) if (!v.R.Dead && v.U.Here) v.Drive(); Cargo(); Bin(); }
    public void Act() { }
    public void After() { if (All.Count > 0) Fly(); }

    // ---------- 64 米格子：弹丸只查附近的车 ----------
    const int CN = 22; readonly int[] _cs = new int[CN * CN + 1], _cw = new int[CN * CN]; VehRec[] _cv = []; float _top = -1e9f; int _nv;
    static int Cc(float v) => Math.Clamp((int)((v + 704) / 64), 0, CN - 1);
    void Bin()
    {
        Array.Clear(_cs); _top = -1e9f; _nv = 0; int n = 0; foreach (var b in All) { var v = b.R; if (b.U.State == UState.Wait) continue; _nv++; float e = v.Ty.R; _top = MathF.Max(_top, v.Y + v.Ty.Top + 1); int i1 = Cc(v.X + e), j1 = Cc(v.Z + e); for (int j = Cc(v.Z - e); j <= j1; j++) for (int i = Cc(v.X - e); i <= i1; i++) { _cs[j * CN + i]++; n++; } }
        if (_cv.Length < n) _cv = new VehRec[n * 2 + 8]; int s = 0; for (int c = 0; c < CN * CN; c++) { int k = _cs[c]; _cs[c] = _cw[c] = s; s += k; } _cs[CN * CN] = s;
        foreach (var b in All) { var v = b.R; if (b.U.State == UState.Wait) continue; float e = v.Ty.R; int i1 = Cc(v.X + e), j1 = Cc(v.Z + e); for (int j = Cc(v.Z - e); j <= j1; j++) for (int i = Cc(v.X - e); i <= i1; i++) _cv[_cw[j * CN + i]++] = v; }
    }

    // ---------- 车载导弹：手柄或者瞄着就跟着走的，车一动、看不见目标就丢 ----------
    sealed class Bird { public int Id, Un, Arm, Tgt; public float T0, Off, OffY, Lost, V; public bool Wild; public Guide G; }
    readonly List<Bird> _birds = [];
    public bool Flying(int un, int arm) { foreach (var b in _birds) if (b.Un == un && b.Arm == arm) return true; return false; }
    void Fly()
    {
        foreach (var (id, s) in B.Phys.Born) if (s.Un >= 0 && B.Units[s.Un].Brain is VehBrain v && B.Ph.VehAa(v.T.Key)?.Main.Ammo.Id != s.Ammo) for (int i = 0; i < v.V.W.Length; i++) if (v.V.W[i].K == 'r' && v.R.Wp[i].Left > 0 && !Flying(s.Un, i))
                    {
                        var m = v.T.Fits[i].Msl; var r = B.Rng(id, Use.Missile); float sg = m.Sg * (1.25f - .25f * v.R.Man(v.T.SeatOf[i], B.T)); _birds.Add(new Bird { Id = id, Un = s.Un, Arm = i, Tgt = s.Tgt, T0 = B.T, Off = r.Gauss() * sg * .6f, OffY = r.Gauss() * sg * .35f, V = m.V, G = B.Ph.Ammo[s.Ammo].Guide, Wild = r.P(m.F) }); break;
                    }
        for (int k = _birds.Count - 1; k >= 0; k--)
        {
            var b = _birds[k]; int i = B.Phys.Find(b.Id); var u = B.Units[b.Un]; var v = (VehBrain)u.Brain; if (i < 0 || B.T - b.T0 > 30) { _birds.RemoveAt(k); if (v.R.Wp[b.Arm].Left > 0) v.R.Wp[b.Arm].Left = 0; continue; }
            var f = B.Phys.Live[i]; var e = b.Tgt >= 0 ? B.Units[b.Tgt] : null; bool eye = !v.R.Dead && v.R.OutT < 0 && u.Speed < .6f && e?.Veh != null; if (eye && (B.Tick + b.Id) % 6 == 0) eye = B.L.LosY(v.R.X, v.R.Z, v.R.Y + v.T.Top, e.Veh.X, e.Veh.Z, e.Veh.Y + 1.6f); else if (!eye) eye = false; b.Lost = eye ? MathF.Max(0, b.Lost - C.DT) : b.Lost + C.DT * (u.Speed < .6f && !v.R.Dead ? 6 : 1); if (b.Lost > (b.G == Guide.Mclos ? .7f : 1.1f)) b.Wild = true; if (b.Wild || e?.Veh == null) continue;     // 没人管了：自己掉下去
            var q = e.Veh; var to = new Vector3(q.X, q.Y + q.Hh, q.Z); var d = to - f.P; float l = d.Length(), t = B.T - b.T0; var lead = new Vector3(q.X - q.Px, 0, q.Z - q.Pz) / C.DT * (l / b.V); var side = Vector3.Normalize(new Vector3(d.Z, 0, -d.X)); float wob = MathF.Min(1, l / 120), sag = b.G == Guide.Mclos ? .5f * MathF.Sin(t * 2.3f + b.Id) * wob : 0; to += lead + side * (b.Off + sag) + new Vector3(0, b.OffY + MathF.Min(2.2f, l * .012f) * (l > 60 ? 1 : l / 60), 0); d = Vector3.Normalize(to - f.P);
            var h = Vector3.Normalize(f.V); float max = (t < .5f ? .5f : .9f) * C.DT * 3, c = Math.Clamp(Vector3.Dot(h, d), -1, 1), a = MathF.Acos(c); if (a > max) { var ax = d - h * c; d = h * MathF.Cos(max) + Vector3.Normalize(ax) * MathF.Sin(max); } B.Phys.Steer(b.Id, d * b.V);
        }
    }
}
