using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Era.Sim.Sea;

// 海战资料库，全程序一份，第一次用时载入，载完不再变。
// 真的读取由数据那一组写在 sim/Sea/Data/（实现下面几个 partial）；没有数据文件时用 sim/Sea/Stub/StubDb.cs 里的几条样船，谁都能开工
public sealed partial class SeaDb
{
    static SeaDb _g; static readonly object _k = new(); public static SeaDb Get { get { if (_g != null) return _g; lock (_k) return _g ??= Make(); } }
    public static void Drop() { lock (_k) _g = null; }                                            // 测试用：换了数据目录以后重读
    public static bool ForceStub, NeedReal;                                                      // ForceStub 测试用：有真数据也用样船；NeedReal 发布版用：没有真数据就报错，不许悄悄拿样船开仗
    public static void Fake(Action<SeaDb> f) { lock (_k) { var d = new SeaDb(); Stub.Fill(d); f(d); d.Index(); _g = d; } }   // 测试用：样船资料改几处当作全程序的资料，用完叫 Drop
    public bool Real;                                                                            // 用的是真数据，不是样船

    public ShipType[] Ships = []; public SeaGun[] Guns = []; public AmmoDef[] Ammo = []; public BurstDef[] Bursts = []; public TorpDef[] Torps = []; public MineDef[] Mines = []; public ChargeDef[] Charges = []; public SeaMsl[] Msls = []; public PlaneDef[] Planes = []; public SensorDef[] Sensors = []; public SteelDef[] Steels = []; public Navy[] Navies = []; public SeaMapDef[] Maps = [];
    public readonly Dictionary<string, ShipType> Ship = []; public readonly Dictionary<string, SeaGun> Gun = []; public readonly Dictionary<string, AmmoDef> AmmoBy = []; public readonly Dictionary<string, BurstDef> Burst = []; public readonly Dictionary<string, TorpDef> Torp = []; public readonly Dictionary<string, MineDef> Mine = []; public readonly Dictionary<string, ChargeDef> Charge = []; public readonly Dictionary<string, SeaMsl> Msl = []; public readonly Dictionary<string, PlaneDef> Plane = []; public readonly Dictionary<string, SensorDef> Sensor = []; public readonly Dictionary<string, SteelDef> Steel = []; public readonly Dictionary<string, SeaMapDef> Map = []; readonly Dictionary<(string, string), Navy> _navy = [];

    // 文字：键 → 一句话。data/sea/text.json 是船型、海图的说明，text_ui.json 是界面的提示、按钮、战报评语；同一个键后读的盖前面的。没有真数据也读，写界面的不用等
    public readonly Dictionary<string, string> Text = []; public string Word(string key, string alt = "") => Text.GetValueOrDefault(key, alt);

    // 弹种编号全程序一套：小于 AmmoBase 是陆战弹药表的（弓箭、弩、火枪、弩炮直接用），往上是海战自己的。爆炸编号同样
    public AmmoDef AmmoOf(int id) => id >= SeaC.AmmoBase ? Ammo[id - SeaC.AmmoBase] : PhysDb.Get.Ammo[id];
    public BurstDef BurstOf(int id) => id >= SeaC.AmmoBase ? Bursts[id - SeaC.AmmoBase] : PhysDb.Get.Bursts[id];
    // 木料的两个阻力系数（庞赛莱公式，喂给 Terminal.Pass）。steel 是钢种编号，−1 或者表里没写就是橡木
    public (float a, float b) WoodOf(int steel) => steel >= 0 && Steels[steel] is { OakA: > 0 } q ? (q.OakA, q.OakB) : Terminal.Oak;
    // 这国这年代的海军；没有就返回空——调用的人要处理“这国这年代没有海军”
    public Navy NavyOf(string nat, string era) => _navy.GetValueOrDefault((nat, era));
    public IEnumerable<ShipType> ShipsOf(string nat, string era) { foreach (var s in Ships) if (Array.IndexOf(s.Nats, nat) >= 0 && Array.IndexOf(s.Eras, era) >= 0) yield return s; }
    // 一条船的年代参数：船型的设备、国家的人、年代的手段合成一份
    public ShipKit KitOf(ShipType t, string nat, string era, float skill) { ShipKit k = null; MakeKit(t, nat, era, skill, ref k); return k ?? Stub.Kit(this, t, nat, era, skill); }
    partial void MakeKit(ShipType t, string nat, string era, float skill, ref ShipKit k);

    static SeaDb Make()
    {
        var d = new SeaDb(); if (!ForceStub) d.Load(ref d.Real); if (!d.Real) { if (NeedReal) throw new FileNotFoundException("没有海战资料（data/sea、phys/sea），这一版打不了海战"); Stub.Fill(d); } d.Index(); if (ForceStub) return d;
        JsonElement? Doc(string dir, string f) { string p = Path.Combine(dir, "sea", f); if (!File.Exists(p)) return null; using var j = JsonDocument.Parse(File.ReadAllBytes(p)); return j.RootElement.Clone(); }
        if (Doc(Paths.Phys, "people.json") is { } a) d.People(a); if (Doc(Paths.Phys, "fit.json") is { } b) d.Fit(b); if (Doc(Paths.Data, "text.json") is { } t) d.Words(t); if (Doc(Paths.Data, "text_ui.json") is { } u) d.Words(u); return d;
    }
    partial void Load(ref bool done);                                                            // 数据那一组实现：读到了就填满上面的数组并置真；目录不在就什么都不动。people.json、fit.json、两份文字不用它管，上面统一读

    // 三份盖上去的表，都在 Index 以后。键写错了、没有这个字段都报错；用样船时键对不上的跳过（真数据来以前就能先写）
    // people.json：{年代:{国家或 "*":{字段:数}}}，字段名就是 Navy 的字段名。先盖 "*"，再盖国家自己的
    public void People(JsonElement e)
    {
        foreach (var era in e.EnumerateObject()) if (era.Name != "src") for (int pass = 0; pass < 2; pass++) foreach (var nat in era.Value.EnumerateObject())
                    {
                        if (nat.Name == "src" || nat.Name == "*" != (pass == 0)) continue; int n = 0; foreach (var q in Navies) if (q.Era == era.Name && (pass == 0 || q.Nat == nat.Name)) { Set(q, nat.Value, $"people.json {era.Name} {nat.Name}"); n++; } if (n == 0 && Real) throw new Exception($"people.json：没有这支海军 {era.Name} {nat.Name}");
                    }
    }
    // fit.json：{"ammo":{弹种:{F Nx CosMin Graze TBreak Dive}},"steel":{钢种:{S OakA OakB}}}。按试验数据拟合出来的数，归损伤那一组；ammo.json、steel.json 里的是资料，归数据那一组
    public void Fit(JsonElement e)
    {
        void All<T>(string what, Dictionary<string, T> by, params string[] only) { if (e.TryGetProperty(what, out var t)) foreach (var p in t.EnumerateObject()) { if (p.Name == "src") continue; if (by.TryGetValue(p.Name, out var q)) Set(q, p.Value, "fit.json " + p.Name, only); else if (Real) throw new Exception($"fit.json {what}：没有 {p.Name}"); } }
        All("ammo", AmmoBy, "F", "Nx", "CosMin", "Graze", "TBreak", "Dive"); All("steel", Steel, "S", "OakA", "OakB");
    }
    public void Words(JsonElement e) { foreach (var p in e.EnumerateObject()) Text[p.Name] = p.Value.GetString(); }
    // 按字段名把数填进去。only 不空就只许这几个
    static void Set(object o, JsonElement e, string who, params string[] only)
    {
        foreach (var p in e.EnumerateObject()) { if (p.Name == "src") continue; var f = only.Length > 0 && Array.IndexOf(only, p.Name) < 0 ? null : o.GetType().GetField(p.Name); if (f == null) throw new Exception($"{who}：没有字段 {p.Name}"); f.SetValue(o, f.FieldType == typeof(bool) ? p.Value.GetBoolean() : f.FieldType == typeof(int) ? p.Value.GetInt32() : f.FieldType == typeof(float) ? p.Value.GetSingle() : throw new Exception($"{who}：{p.Name} 不是数")); }
    }

    // 数组填好以后编号、建索引、查引用。引用断了直接报错，不留到开打
    void Index()
    {
        void Ix<T>(T[] a, Dictionary<string, T> by, Func<T, string> key, Action<T, int> id, string what) { by.Clear(); for (int i = 0; i < a.Length; i++) { id(a[i], i); if (!by.TryAdd(key(a[i]), a[i])) throw new Exception($"{what} 重复：{key(a[i])}"); } }
        Ix(Steels, Steel, q => q.Key, (q, i) => q.Id = i, "钢种"); Ix(Bursts, Burst, q => q.Key, (q, i) => q.Id = SeaC.AmmoBase + i, "爆炸"); Ix(Ammo, AmmoBy, q => q.Key, (q, i) => q.Id = SeaC.AmmoBase + i, "弹种"); Ix(Guns, Gun, q => q.Key, (q, i) => q.Id = i, "炮"); Ix(Torps, Torp, q => q.Key, (q, i) => q.Id = i, "鱼雷"); Ix(Mines, Mine, q => q.Key, (q, i) => q.Id = i, "水雷"); Ix(Charges, Charge, q => q.Key, (q, i) => q.Id = i, "深弹"); Ix(Msls, Msl, q => q.Key, (q, i) => q.Id = i, "导弹"); Ix(Planes, Plane, q => q.Key, (q, i) => q.Id = i, "飞机"); Ix(Sensors, Sensor, q => q.Key, (q, i) => q.Id = i, "传感器"); Ix(Ships, Ship, q => q.Key, (q, i) => q.Id = i, "船型"); Ix(Maps, Map, q => q.Key, (q, i) => q.I = i, "海图");
        _navy.Clear(); for (int i = 0; i < Navies.Length; i++) { Navies[i].I = i; _navy[(Navies[i].Nat, Navies[i].Era)] = Navies[i]; }
        var bad = new List<string>(); void Has<T>(Dictionary<string, T> by, string k, string who) { if (!string.IsNullOrEmpty(k) && !by.ContainsKey(k)) bad.Add(who + " → " + k); }
        void Sh(int a, string who) { if (a < 0 || a >= SeaC.AmmoBase + Ammo.Length || a < SeaC.AmmoBase && a >= PhysDb.Get.Ammo.Length) bad.Add(who + " 弹种 " + a); } foreach (var q in Ammo) if (q.Burst != -1 && (q.Burst < SeaC.AmmoBase || q.Burst >= SeaC.AmmoBase + Bursts.Length)) bad.Add($"{q.Key} 爆炸 {q.Burst}（海战弹只能用海战的爆炸表，编号从 {SeaC.AmmoBase} 起）"); foreach (var g in Guns) foreach (int a in g.Shells) Sh(a, g.Key); foreach (var q in Msls) if (!q.Sam) Sh(q.Ammo, q.Key); foreach (var q in Planes) { if (q.Bomb > 0) Sh(q.BombAmmo, q.Key); Has(Gun, q.Gun, q.Key); Has(Torp, q.Torp, q.Key); Has(Msl, q.Asm, q.Key); Has(Msl, q.Aam, q.Key); }
        foreach (var s in Ships) { foreach (var m in s.Mounts) { Has(Gun, m.Gun, s.Key); Has(Gun, m.Gun2, s.Key); } foreach (var b in s.Bats) Has(Gun, b.Gun, s.Key); Has(Torp, s.Torp, s.Key); Has(Mine, s.Mine, s.Key); Has(Charge, s.Charge, s.Key); foreach (var q in s.Ssm) Has(Msl, q.Key, s.Key); foreach (var q in s.Sam) Has(Msl, q.Key, s.Key); foreach (var q in s.Ciw) Has(Gun, q.Key, s.Key); foreach (var q in s.Asw) Has(Charge, q.Key, s.Key); foreach (var q in s.Air) Has(Plane, q.Plane, s.Key); foreach (var q in s.Sensors) Has(Sensor, q, s.Key); foreach (var p in s.Armour) if ((uint)p.Steel >= Steels.Length) bad.Add(s.Key + " 钢种 " + p.Steel); }
        if (bad.Count > 0) throw new Exception("海战资料里有断掉的引用：" + string.Join("，", bad.Take(20)));
    }
}
