using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 火炮和人。分几个文件：这里是开场准备和别人来问的几句话；Aim 挑目标、测距、校射；Fire 装填、瞄准、开火；Small 弓弩火枪；Board 钩船、跳帮、夺船；Crew 岗位、疲劳、士气、弃船；Sea 弃船、落水和救人。
// 全部按（船自己的设备、炮、人）算，不看年代：手摇的老炮和带雷达的炮塔走同一条路，差别都在 ShipKit、SeaGun、Navy 的数里
public sealed partial class Gunnery : SeaGuns
{
    // 一支海军手里的家伙：用同国同年代陆军步兵、弓手的武器做底（decisions.md 3）
    sealed class Kit { public WeaponDef Bow, Gun, Dart; public float Edge = 1; }                    // 弓弩；火枪、步枪；投枪；近身时枪弹占的便宜（倍数）
    Kit[] _kit; short[] _pellet;                                            // 每条船的家伙；葡萄弹里一颗弹丸按哪种弹飞（按弹种编号查，−1 不是）
    public override void Start()
    {
        var db = B.Db; int n = B.Ships.Length; _kit = new Kit[n]; var seen = new Dictionary<(string, string), Kit>(); foreach (var s in B.Ships) { var key = (s.K.N.Nat, s.K.Era); if (!seen.TryGetValue(key, out var k)) seen[key] = k = Arms(key.Item1, key.Item2); _kit[s.Id] = k; }
        _pellet = new short[db.Ammo.Length]; Array.Fill(_pellet, (short)-1); for (int i = 0; i < _pellet.Length; i++) if (Gunnery.Sort(db, i + SeaC.AmmoBase) == ShellK.Grape && db.Ammo[i].Burst >= 0) _pellet[i] = Pellet(db.BurstOf(db.Ammo[i].Burst).BallM);
        _pairs = new Pair[256];
        _rescueReach = 0;
        foreach (var s in B.Ships)
        {
            // 落水者只会漂流，不必搜索几千米外能划去投靠的船。
            _rescueReach = MathF.Max(_rescueReach, 90 + s.H.L * .35f);
            Posts0(s); Muster(s, true); Serve(s, true);
        }
    }
    // 哪一类弹。样船资料没有写弹类，按炸不炸猜
    public static ShellK Sort(SeaDb db, int ammo) { int i = ammo - SeaC.AmmoBase; return i < 0 ? ShellK.Bolt : i < db.Shells.Length ? db.Shells[i] : db.Ammo[i].Burst >= 0 ? ShellK.Shell : db.Ammo[i].Kind == Contact2.Ball ? ShellK.Ball : ShellK.Ap; }
    ShellK Sort(int ammo) => Sort(B.Db, ammo);
    // 一颗葡萄弹弹丸：和它一样重的小圆弹，两张弹药表里挑最接近的
    short Pellet(float kg)
    {
        int best = -1; float bd = 1e9f; var land = PhysDb.Get.Ammo; for (int i = 0; i < land.Length; i++) { var a = land[i]; if (a.Shape != DragShape.Sphere || a.Burst >= 0 || a.M < .02f) continue; float d = MathF.Abs(MathF.Log(a.M / kg)); if (d < bd) { bd = d; best = i; } } var sea = B.Db.Ammo; for (int i = 0; i < sea.Length; i++) { var a = sea[i]; if (Sort(i + SeaC.AmmoBase) != ShellK.Ball || a.Burst >= 0) continue; float d = MathF.Abs(MathF.Log(a.M / kg)); if (d < bd) { bd = d; best = i + SeaC.AmmoBase; } } return (short)best;
    }
    static Kit Arms(string nat, string era)
    {
        var g = GameDb.Get; var ph = PhysDb.Get; var k = new Kit(); if (g.Nat.TryGetValue(nat, out var who) && who.Kinds != null) foreach (string id in who.Kinds) { if (!g.Kind.TryGetValue(id, out var q) || q.Cls != Cls.Inf || q.Snp || q.Mg || q.Eras is { Length: > 0 } && Array.IndexOf(q.Eras, era) < 0) continue; Take(ph.Of(q).Weapon); Take(ph.Of(q).Side); if (ph.Of(q).Squad != null) foreach (short w in ph.Of(q).Squad) Take(w); }
        if (k.Gun == null && k.Bow == null) k.Bow = Array.Find(ph.Weapons, w => w.Key == "bow_self");       // 陆军步兵不使弓的，船上也总有几张
        if (k.Gun != null) { float shots = k.Gun.Rpm > 0 ? k.Gun.Rpm / 60 * .3f : k.Gun.MagN / MathF.Max(.5f, k.Gun.MagN * k.Gun.Cycle + k.Gun.Reload); k.Edge = 1 + MathF.Min(4, 3.5f * shots); } return k;
        void Take(short i) { if (i < 0) return; var w = ph.Weapons[i]; if (w.Ammo == null || w.Ammo.Burst >= 0) return; if (w.Clip == "throw") k.Dart ??= w; else if (w.Clip is "bow" or "xbow" or "sling") k.Bow ??= w; else if (w.Ammo.Kind == Contact2.Ball && w.Range > 60) k.Gun ??= w; }
    }

    // 一件武器的分量：一分钟打出去多少千克弹（炮），雷和导弹按战斗部折算。用来算战力还剩几成
    public static float Heft(SeaDb db, in MountDef m, int barrels)
    {
        if (m.Gun >= 0) { var g = db.Guns[m.Gun]; float kg = g.Shells.Length > 0 ? db.AmmoOf(g.Shells[0]).M : 1; return barrels * kg * 60 / MathF.Max(.5f, g.Rpm > 0 ? 180 / g.Rpm : g.Reload) * (g.Old ? 3 : 1); }
        if (m.Def < 0) return 0; return m.K switch { MountK.Tube => barrels * db.Torps[m.Def].W * .25f, MountK.Rail or MountK.Vls or MountK.Sam => barrels * (30 + db.Msls[m.Def].W) * .5f, MountK.Charge or MountK.Hedgehog or MountK.Rocket => 20, _ => 0 };
    }

    // ---- 别人来问的 ----
    public override float Reach(SeaShip s, float bearing, bool good)
    {
        float r = 0; var g = s.Gun; var ms = s.Mounts; foreach (ref readonly var b in g.Bats.AsSpan()) { if (b.Far <= r || b.Auto && r > 0) continue; for (int k = b.At; k < b.At + b.N; k++) { int i = g.List[k]; ref readonly var d = ref s.H.Mounts[i]; if (ms[i].S != MState.Ok || ms[i].Left <= 0 || !d.Can(bearing)) continue; r = b.Far; break; } }
        if (r <= 0 && !g.Armed) { var q = _kit[s.Id]; r = MathF.Max(q.Gun?.Range ?? 0, q.Bow?.Range ?? 0); } return good ? MathF.Min(r, s.K.EffRange) : r;
    }
    public override int Bears(SeaShip s, SeaShip t, out int ready, out float p)
    {
        int n = 0; ready = 0; p = 0; float d = s.To(t), br = s.Bearing(t.P.X, t.P.Z), w = 0, half = MathF.Atan2(.4f * t.H.L * MathF.Abs(MathF.Sin(t.P.Dir - SeaM.Head(s.P.X, s.P.Z, t.P.X, t.P.Z))), MathF.Max(1, d)); var g = s.Gun; var ms = s.Mounts; foreach (ref readonly var b in g.Bats.AsSpan())
        {
            if (d > b.Far || b.Shell < 0) continue; int c = 0; for (int k = b.At; k < b.At + b.N; k++) { int i = g.List[k]; ref readonly var q = ref s.H.Mounts[i]; if (ms[i].S != MState.Ok || ms[i].Left <= 0 || !q.Can(br, half * .7f)) continue; c++; if (ms[i].Load >= 1) ready++; }
            if (c == 0) continue; n += c; if (b.Auto) continue; float v = c * MathF.Sqrt(b.Kg); w += v; p += v * Odds(s, B.Db.Guns[b.Gun], B.Db.AmmoOf(b.Shell), t, d, br, b.Tgt == t.Id ? b.Falls : 0);
        }
        p = w > 0 ? p / w : 0; return n;
    }
    public override float Power(SeaShip s)
    {
        var g = s.Gun; if (g.Weight <= 0) { int f0 = Fighters(s.T, s.T.Crew); return f0 > 0 ? Math.Clamp(Fighters(s.T, s.Men.Fit) / (float)f0, 0, 1) : 1; }                // 没有炮的船，兵就是火力
        float ok = 0; var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) if (ms[i].S is MState.Ok or MState.Jam && ms[i].Left > 0) ok += Heft(B.Db, s.H.Mounts[i], ms[i].Barrels) * (ms[i].S == MState.Jam ? .5f : 1) * (s.H.Mounts[i].Gun >= 0 ? Lit(s, B.Db.Guns[s.H.Mounts[i].Gun]) : MathF.Min(1, s.W.Power * 3) * MathF.Min(1, .15f + 1.4f * s.W.Command));      // 导弹、鱼雷架全靠电，还要有人在指挥室里算诸元
        float men = s.PostFull[(int)Post.Guns] > 0 ? MathF.Min(1, .15f + 1.4f * s.Hands / Math.Max(1, s.Men.All)) : 1; return Math.Clamp(ok / g.Weight * men, 0, 1);
    }
    // a 全力跳上 b 去，双方白刃力量之比
    public override float BoardOdds(SeaShip a, SeaShip b) => (Party(a) + a.Men.Away) * Worth(a) * High(a, b, false) / MathF.Max(.5f, Defence(b));

    // ---- 一步 ----
    public override void Begin() { foreach (var s in B.Ships) if (s.S == SState.Sunk && !s.Gun.Closed) Gone(s); }
    public override void Arm(SeaShip s, SeaOut o) { if (!s.Fights || s.Under) { Idle(s); return; } if (B.Due(s.Id, 10) || B.Tick < 3) Scan(s); Guns(s, o); Small(s, o); }
    public override void Touch() { Hook(); Cross(); }
    public override void Fly() { Foul(); Rafts(); }
    public override void After(SeaShip s, SeaOut o) => Men(s, o);
}
