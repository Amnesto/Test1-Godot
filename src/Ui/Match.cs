using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 历史上的一仗：来自 game.json 的 FAME 表
public sealed class Fame
{
    public string N, Map, Field, Rule, Att, Wx; public int Y, Me; public string[] Nat, G, Sn, No; public Dictionary<string, int>[] Add = [[], []]; public float Ax = 1;
    static Dictionary<string, Fame[]> _all;
    public static Fame[] Of(string era) { _all ??= Load(); return _all.GetValueOrDefault(era) ?? []; }
    static Dictionary<string, Fame[]> Load()
    {
        var r = new Dictionary<string, Fame[]>(); foreach (var p in J.E(GameDb.Get.Raw, "FAME").EnumerateObject()) r[p.Name] = p.Value.EnumerateArray().Select(e =>
        {
            string[] Pair(string k) { var o = new string[2]; var v = J.E(e, k); if (v.ValueKind == JsonValueKind.Array) for (int i = 0; i < 2 && i < v.GetArrayLength(); i++) if (v[i].ValueKind == JsonValueKind.String) o[i] = v[i].GetString(); return o; }
            var f = new Fame { N = J.S(e, "n"), Map = J.S(e, "mapId") ?? J.S(e, "n"), Y = J.I(e, "y"), Me = J.I(e, "me"), Field = J.S(e, "field"), Rule = J.S(e, "rule") ?? "open", Att = J.S(e, "att") ?? "me", Wx = J.S(e, "wx") ?? "clear", Nat = Pair("nat"), G = Pair("g"), Sn = Pair("sn"), No = J.Ss(e, "no"), Ax = J.F(e, "ax", 1) };
            var a = J.E(e, "add"); if (a.ValueKind == JsonValueKind.Array) for (int i = 0; i < 2 && i < a.GetArrayLength(); i++) if (a[i].ValueKind == JsonValueKind.Object) foreach (var q in a[i].EnumerateObject()) f.Add[i][q.Name] = q.Value.GetInt32(); return f;
        }).ToArray(); return r;
    }
    public string Year => Y < 0 ? "前 " + -Y + " 年" : Y + " 年";
}

// 俯视图：从 .view 文件里只取 PLAN 那一块（496×496，WebP 或原始 RGBA，盖住 ±620 米），不解别的
public static class Plans
{
    public const int S = 496; public const float M = 1240; static readonly ConcurrentDictionary<string, Task<byte[]>> _raw = new(); static readonly Dictionary<string, ImageTexture> _big = [], _small = []; static readonly System.Threading.SemaphoreSlim _gate = new(4);
    public static Task<byte[]> Raw(string file) => _raw.GetOrAdd(file, f => Task.Run(async () => { await _gate.WaitAsync(); try { return Read(Path.Combine(Paths.Data, "land", f + ".view")); } finally { _gate.Release(); } }));
    static byte[] Read(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERC1") throw new InvalidDataException("不是数据包 " + path); r.ReadInt32(); int z = r.ReadInt32(); r.BaseStream.Position += z; int n = r.ReadInt32(); long off = 0, at = -1; int len = 0, raw = 0, flt = 0;
        for (int i = 0; i < n; i++) { var k = r.ReadString(); int a = r.ReadInt32(), b = r.ReadInt32(); int f = r.ReadByte(); r.ReadInt32(); if (k == "PLAN") { at = off; len = b; raw = a; flt = f; } off += b; }
        if (at < 0) throw new InvalidDataException("没有俯视图 " + path); if (flt != 0) throw new InvalidDataException($"俯视图格式不对 {path} {flt}"); r.BaseStream.Position += at; var c = r.ReadBytes(len); var o = new byte[raw]; if (!BrotliDecoder.TryDecompress(c, o, out int w) || w != raw) throw new InvalidDataException("俯视图解不开 " + path); if (raw == S * S * 4) return o;
        if (raw < 16 || o[8] != 'W' || o[9] != 'E' || o[10] != 'B' || o[11] != 'P') throw new InvalidDataException($"俯视图格式不对 {path} {raw}"); using var im = new Image(); var e = im.LoadWebpFromBuffer(o); if (e != Error.Ok) throw new InvalidDataException($"俯视图解不开 {path} {e}"); im.Convert(Image.Format.Rgba8); if (im.GetWidth() != S || im.GetHeight() != S) im.Resize(S, S, Image.Interpolation.Lanczos); return im.GetData();
    }
    // 还没读好返回 null，过一会儿再来要
    public static ImageTexture Big(string file) { if (_big.TryGetValue(file, out var t)) return t; var q = Raw(file); if (!q.IsCompletedSuccessfully) { if (q.IsFaulted) { GD.PushError(q.Exception!.GetBaseException().Message); _big[file] = null; } return null; } var im = Image.CreateFromData(S, S, false, Image.Format.Rgba8, q.Result); im.GenerateMipmaps(); return _big[file] = ImageTexture.CreateFromImage(im); }
    public static ImageTexture Small(string file) { if (_small.TryGetValue(file, out var t)) return t; var q = Raw(file); if (!q.IsCompletedSuccessfully) { if (q.IsFaulted) { GD.PushError(q.Exception!.GetBaseException().Message); _small[file] = null; } return null; } var im = Image.CreateFromData(S, S, false, Image.Format.Rgba8, q.Result); im.Resize(248, 248, Image.Interpolation.Lanczos); im.GenerateMipmaps(); if (!_big.ContainsKey(file)) _raw.TryRemove(file, out _); return _small[file] = ImageTexture.CreateFromImage(im); }
    public static bool Failed(string file) => _big.TryGetValue(file, out var t) && t == null || _small.TryGetValue(file, out t) && t == null;
}

// 一方的配置（大乱斗的一行，或者遭遇战的一边）
public sealed class SideCfg { public string Nat, Era, Pre = "bal"; public int Team = -1, Funds = 10000, Color; public bool Human; public float Skill = 1; public Dictionary<string, int> Army; }
public sealed class SkirmishCfg { public string Era = "nap", Map = "", Rule = "open", Sky = "Clear"; public int Me, Funds = 10000, Minutes = 20; public float Size = 1, Hour = 12, Skill = 1; public bool Any; public string[] Nat = ["fr", "gb"]; public Dictionary<string, int>[] Army = [null, null]; }
public sealed class BrawlCfg { public string Map = "", Sky = "Clear"; public int Minutes = 20; public float Hour = 12, Size = 1; public List<SideCfg> Sides = []; }

// 要开的一仗：设置、玩家是第几方（−1 观战）、主将名字、颜色
public sealed class Match
{
    public Skirmish.Options O; public int Me; public string[] Gens, Names; public Color[] Cols; public string Title, Goal; public bool Brawl; public float EnemyMorale;
    public static readonly Dictionary<string, string[]> Duo = new() { ["bz"] = ["eg", "ht"], ["ia"] = ["ji", "cu"], ["gp"] = ["gk", "pe"], ["rr"] = ["ro", "ca"], ["re"] = ["ri", "de"], ["dis"] = ["es", "az"], ["tyw"] = ["sw", "hr"], ["syw"] = ["px", "au"], ["nap"] = ["fr", "gb"], ["em"] = ["nm", "ag"], ["hm"] = ["cr", "ay"], ["lm"] = ["en", "fq"], ["in"] = ["us", "cs"], ["bx"] = ["bx", "zu"], ["ww"] = ["wb", "wd"], ["w2"] = ["xb", "xd"], ["c6"] = ["va", "vn"], ["c8"] = ["za", "zr"] };
    public static readonly (float v, string t)[] Hours = [(6, "清晨"), (12, "中午"), (18.6f, "黄昏"), (22.5f, "夜晚")]; public static readonly (string v, string t)[] Skies = [("Sun", "晴天"), ("Clear", "晴间多云"), ("Dull", "阴天"), ("Mist", "薄雾"), ("Rain", "下雨"), ("Snow", "下雪")]; public static readonly (float v, string t)[] Skills = [(.55f, "从容"), (1, "标准"), (1.35f, "严酷")]; public static readonly (int v, string t)[] Times = [(12, "12 分钟"), (20, "20 分钟"), (30, "30 分钟")], FundsL = [(5000, "5,000"), (6000, "6,000"), (8000, "8,000"), (10000, "10,000"), (14000, "14,000"), (20000, "20,000")]; public static readonly (float v, string t)[] Sizes = [(.6f, "精简"), (1, "标准"), (1.4f, "加强")]; public static readonly string[] Teams = ["不结盟", "甲队", "乙队", "丙队", "丁队"];
    public static string HourName(float h) => Hours.MinBy(q => MathF.Abs(q.v - h)).t; public static string SkyName(string s) => Skies.FirstOrDefault(q => q.v == s).t ?? s;
    public static string SkyKey(string web) => web switch { "sun" => "Sun", "dull" => "Dull", "mist" => "Mist", "rain" => "Rain", "snow" => "Snow", _ => "Clear" };

    public static int Cost(Dictionary<string, int> a) { var db = GameDb.Get; int s = 0; foreach (var (k, n) in a) s += db.Kind[k].Cost * n; return s; }
    public static int Count(Dictionary<string, int> a) { int s = 0; foreach (var n in a.Values) s += n; return s; }
    public static int Heads(Dictionary<string, int> a, float size) { var db = GameDb.Get; int s = 0; foreach (var (k, n) in a) { var K = db.Kind[k]; if (K.Cls is not (Cls.Veh or Cls.Air)) s += Skirmish.MenOf(K, size) * n; } return s; }
    public static int MaxOf(string era) => Skirmish.MaxUnits(GameDb.Get.Era[era]);
    public static int Def(int n) => n <= 3 ? 10000 : n <= 5 ? 8000 : 6000;

    // 自动买兵。fame：照当年的规矩，去掉当年没有的，补上当年一定在场的
    public static Dictionary<string, int> Fill(SideCfg s, IReadOnlyList<Skirmish.Side> all, int me, uint seed, float size, Fame f = null, int fi = 0)
    {
        var q = all[me]; q.Preset = s.Pre; q.Army = null; var a = new Dictionary<string, int>(Skirmish.Fill(q, all, seed)); if (f == null) return a; var db = GameDb.Get; int max = MaxOf(s.Era); foreach (var k in f.No) a.Remove(k); var must = f.Add[fi]; foreach (var (k, n) in must) if (db.Kind.ContainsKey(k)) a[k] = Math.Max(a.GetValueOrDefault(k), n);
        while (Cost(a) > s.Funds || Count(a) > max) { string w = null; int b = 0; foreach (var (k, n) in a) { int v = (n - must.GetValueOrDefault(k)) * db.Kind[k].Cost; if (v > b) { b = v; w = k; } } if (w == null) break; if (--a[w] == 0) a.Remove(w); }
        var ks = db.KindsOf(s.Nat, s.Era, f.Nat[1 - fi]).Where(k => !f.No.Contains(k.Id) && k.Cls is Cls.Inf or Cls.Cav && k.Cost > 0).ToArray(); for (int i = 0; i < 30 && Count(a) < max; i++) { int left = s.Funds - Cost(a); var k = ks.Where(k => k.Cost <= left).OrderBy(k => a.GetValueOrDefault(k.Id) * (k.Cls == Cls.Cav ? 2 : 1)).FirstOrDefault(); if (k == null) break; a[k.Id] = a.GetValueOrDefault(k.Id) + 1; } return a;
    }

    // 在后台线程调用
    public Battle Make()
    {
        var set = Skirmish.Build(O); var db = GameDb.Get; for (int i = 0; i < set.Factions.Count; i++)
        {
            var f = set.Factions[i]; if (Cols != null) { f.R = Cols[i].R; f.G = Cols[i].G; f.B = Cols[i].B; } if (Names?[i] != null) f.Name = Names[i]; f.Human = i == Me; var g = db.Nat[f.Nation].Gens; if (Gens?[i] != null && g.Length > 0) { var u = f.Units.Find(u => u.Kind == g[0]); if (u != null) u.Name = Gens[i]; }
        }
        var b = new Battle(set); Tune(b); return b;
    }
    // 对手“从容”：开局士气低一些
    public void Tune(Battle b) { if (EnemyMorale != 0 && Me >= 0) foreach (var u in b.Units) if (b.Foe(u.Fac, (byte)Me)) u.Morale = MathF.Max(20, u.Morale + EnemyMorale); }
}