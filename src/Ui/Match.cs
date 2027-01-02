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

// 俯视图：data/land/plan 里有现拍的就用现拍的（dev=MapShow views=plan，路、桥、房子都是改正过的），没有就从 .view 文件里只取 PLAN 那一块（496×496，WebP 或原始 RGBA，盖住 ±620 米），不解别的
public static class Plans
{
    public const int S = 496; public const float M = 1240;
    public static float Span(bool wide) => wide ? 2 * (LandData.WideRadius + 20) : M;
    static readonly Dictionary<string, Task<byte[]>> _extended = [];
    // 图中央保留原来的村庄、道路和地名。外围按实际导航格、坡向和原图色调绘制。
    static async Task<byte[]> Outside(string file)
    {
        var src = await Raw(file).ConfigureAwait(false);
        return await Task.Run(() =>
        {
            var d = LandData.Load(Skirmish.Map(file).Path, true);
            int n = (int)(S * Span(true) / M), pad = (n - S) / 2;
            var dest = new byte[4 * n * n];
            // 地类相同的农田还要按作物分色，避免扩展区在地图上只剩下一块底色。
            int Paint(int cell) => d.Crop[cell] > 0 && d.Code[cell] is 0 or 2 or 10 or 14
                ? 256 + d.Crop[cell] : d.Code[cell];
            var color = new int[512, 4];
            for (int i = 0; i < S * S; i++)
            {
                int g = Paint(d.Index((i % S + .5f) * 2.5f - 620, (i / S + .5f) * 2.5f - 620));
                for (int k = 0; k < 3; k++) color[g,k] += src[i * 4 + k];
                color[g,3]++;
            }
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int o = 4 * (j * n + i);
                if (i >= pad && j >= pad && i < pad + S && j < pad + S)
                {
                    int q = 4 * ((j - pad) * S + i - pad);
                    for (int k = 0; k < 4; k++) dest[o+k] = src[q+k];
                    continue;
                }
                float x = (i + .5f - n / 2) * 2.5f, z = (j + .5f - n / 2) * 2.5f;
                int cell = d.Index(x, z), c = Paint(cell);
                if (color[c,3] == 0) c = d.Code[cell];
                if (color[c,3] == 0) c = 0;
                float slope = d.Bare(x + 4, z + 4) - d.Bare(x - 4, z - 4);
                float light = 1 + Math.Clamp(slope * .075f, -.25f, .25f) + .018f * MathF.Sin(i * 67 + j * 19);
                int a = Math.Clamp(i - pad, 0, S - 1), b = Math.Clamp(j - pad, 0, S - 1);
                float seam = Math.Clamp(1 - Math.Max(Math.Abs(i - pad - a), Math.Abs(j - pad - b)) / 13f, 0, 1);
                if (seam > 0 && Paint(d.Index((a + .5f) * 2.5f - 620, (b + .5f) * 2.5f - 620)) != c) seam = 0;
                for (int k = 0; k < 3; k++)
                {
                    float shade = light * color[c,k] / Math.Max(1, color[c,3]);
                    dest[o+k] = (byte)Math.Clamp(shade + seam * (src[4 * (b * S + a) + k] - shade), 0, 255);
                }
                dest[o+3] = 255;
            }
            return dest;
        }).ConfigureAwait(false);
    }
    public static ImageTexture Big(string file, bool wide)
    {
        if (!wide) return Big(file);
        string key = file + "/wide";
        if (_big.TryGetValue(key, out var tex)) return tex;
        if (!_extended.TryGetValue(file, out var task)) task = _extended[file] = Outside(file);
        if (!task.IsCompleted) return null;
        _extended.Remove(file);
        if (task.IsFaulted) { GD.PushError(task.Exception!.GetBaseException().Message); return _big[key] = null; }
        int n = (int)(S * Span(true) / M);
        using var img = Image.CreateFromData(n, n, false, Image.Format.Rgba8, task.Result);
        img.GenerateMipmaps();
        return _big[key] = ImageTexture.CreateFromImage(img);
    }
    static readonly ConcurrentDictionary<string, Task<byte[]>> _raw = new(); static readonly Dictionary<string, ImageTexture> _big = [], _small = []; static readonly System.Threading.SemaphoreSlim _gate = new(4);
    public static Task<byte[]> Raw(string file) => _raw.GetOrAdd(file, f => Task.Run(async () => { await _gate.WaitAsync(); try { var s = Path.Combine(Paths.Data, "land", "plan", f + ".webp"); return File.Exists(s) ? Webp(File.ReadAllBytes(s), s) : Read(Path.Combine(Paths.Data, "land", f + ".view")); } finally { _gate.Release(); } }));
    static byte[] Read(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERC1") throw new InvalidDataException("不是数据包 " + path); r.ReadInt32(); int z = r.ReadInt32(); r.BaseStream.Position += z; int n = r.ReadInt32(); long off = 0, at = -1; int len = 0, raw = 0, flt = 0;
        for (int i = 0; i < n; i++) { var k = r.ReadString(); int a = r.ReadInt32(), b = r.ReadInt32(); int f = r.ReadByte(); r.ReadInt32(); if (k == "PLAN") { at = off; len = b; raw = a; flt = f; } off += b; }
        if (at < 0) throw new InvalidDataException("没有俯视图 " + path); if (flt != 0) throw new InvalidDataException($"俯视图格式不对 {path} {flt}"); r.BaseStream.Position += at; var c = r.ReadBytes(len); var o = new byte[raw]; if (!BrotliDecoder.TryDecompress(c, o, out int w) || w != raw) throw new InvalidDataException("俯视图解不开 " + path); return raw == S * S * 4 ? o : Webp(o, path);
    }
    static byte[] Webp(byte[] o, string path)
    {
        int raw = o.Length;
        if (raw < 16 || o[8] != 'W' || o[9] != 'E' || o[10] != 'B' || o[11] != 'P') throw new InvalidDataException($"俯视图格式不对 {path} {raw}"); using var im = new Image(); var e = im.LoadWebpFromBuffer(o); if (e != Error.Ok) throw new InvalidDataException($"俯视图解不开 {path} {e}"); im.Convert(Image.Format.Rgba8); if (im.GetWidth() != S || im.GetHeight() != S) im.Resize(S, S, Image.Interpolation.Lanczos); return im.GetData();
    }
    // 还没读好返回 null，过一会儿再来要
    public static ImageTexture Big(string file) { if (_big.TryGetValue(file, out var t)) return t; var q = Raw(file); if (!q.IsCompletedSuccessfully) { if (q.IsFaulted) { GD.PushError(q.Exception!.GetBaseException().Message); _big[file] = null; } return null; } var im = Image.CreateFromData(S, S, false, Image.Format.Rgba8, q.Result); im.GenerateMipmaps(); return _big[file] = ImageTexture.CreateFromImage(im); }
    public static ImageTexture Small(string file) { if (_small.TryGetValue(file, out var t)) return t; var q = Raw(file); if (!q.IsCompletedSuccessfully) { if (q.IsFaulted) { GD.PushError(q.Exception!.GetBaseException().Message); _small[file] = null; } return null; } var im = Image.CreateFromData(S, S, false, Image.Format.Rgba8, q.Result); im.Resize(248, 248, Image.Interpolation.Lanczos); im.GenerateMipmaps(); if (!_big.ContainsKey(file)) _raw.TryRemove(file, out _); return _small[file] = ImageTexture.CreateFromImage(im); }
    public static bool Failed(string file) => _big.TryGetValue(file, out var t) && t == null || _small.TryGetValue(file, out t) && t == null;
}

// 一方的配置（大乱斗的一方，或者遭遇战的一边）
public sealed class SideCfg { public string Nat, Era, Pre = "bal"; public int Team = -1, Funds = 10000, Color; public bool Human; public float Skill = 1; public Dictionary<string, int> Army; }
public sealed class SkirmishCfg
{
    public string Era = "nap", Map = "", Rule = "open", Sky = "Clear";
    public int Me, Funds = 10000, Minutes = 20;
    public float Size = 1, Hour = 12, Skill = 1;
    public bool Any;
    // 旧存档的 Nat、Army 继续存两队主国。盟国各有独立的编队。
    public string[] Nat = ["fr", "gb"];
    public Dictionary<string, int>[] Army = [null, null];
    public List<SideCfg>[] Allies = [[], []];
    public void ClearAllies() => Allies = [[], []];
}
// Att：只有两队时哪一队进攻（名单里先出现的是 0），−1 遭遇战；North：先出现的那一队在北边
public sealed class BrawlCfg { public string Map = "", Sky = "Clear"; public int Minutes = 20, Att = -1; public float Hour = 12, Size = 1; public bool North; public List<SideCfg> Sides = []; }

// 要开的一仗：设置、玩家是第几方（−1 观战）、颜色
public sealed class Match
{
    // 两家的标记颜色：灰扑扑的国色提鲜一点；两家看着差不多，对面就换成红的（我方本来偏红就换成蓝的），不然旗标和小地图上分不出敌我
    public static Color[] Pair(Color a, Color b) { a = Viv(a); b = Viv(b); Color red = new("b23c2c"), blue = new("3a62bd"); return [a, Gap(a, b) > .17f ? b : Gap(a, red) > .17f ? red : blue]; }
    static Color Viv(Color c) { c.ToHsv(out float h, out float s, out float v); return Color.FromHsv(h, s < .08f ? s : MathF.Max(s, .42f), Math.Clamp(v, .5f, .85f)); }
    // 看上去差多少：OKLab 里的距离，明暗只算一半
    static float Gap(Color a, Color b) { static Vector3 L(Color c) { c = c.SrgbToLinear(); float l = MathF.Cbrt(.4122f * c.R + .5363f * c.G + .0515f * c.B), m = MathF.Cbrt(.2119f * c.R + .6807f * c.G + .1074f * c.B), s = MathF.Cbrt(.0883f * c.R + .2817f * c.G + .6300f * c.B); return new Vector3(.5f * (.2105f * l + .7936f * m - .0041f * s), 1.978f * l - 2.4286f * m + .4506f * s, .0259f * l + .7828f * m - .8087f * s); } return L(a).DistanceTo(L(b)); }
    public Skirmish.Options O; public int Me; public Color[] Cols; public string Title, Goal; public bool Brawl; public float EnemyMorale;
    public static readonly (float v, string t)[] Hours = [(6, "清晨"), (12, "中午"), (18.6f, "黄昏"), (22.5f, "夜晚")]; public static readonly (string v, string t)[] Skies = [("Sun", "晴天"), ("Clear", "晴间多云"), ("Dull", "阴天"), ("Mist", "薄雾"), ("Rain", "下雨"), ("Snow", "下雪")]; public static readonly (float v, string t)[] Skills = [(.55f, "从容"), (1, "标准"), (1.35f, "严酷")]; public static readonly (int v, string t)[] Times = [(12, "12 分钟"), (20, "20 分钟"), (30, "30 分钟")], FundsL = [(5000, "5,000"), (6000, "6,000"), (8000, "8,000"), (10000, "10,000"), (14000, "14,000"), (20000, "20,000")]; public static readonly (float v, string t)[] Sizes = [(.6f, "精简"), (1, "标准"), (1.4f, "加强")]; public static readonly string[] Teams = ["不结盟", "甲队", "乙队", "丙队", "丁队"];
    public static string HourName(float h) => Hours.MinBy(q => MathF.Abs(q.v - h)).t; public static string SkyName(string s) => Skies.FirstOrDefault(q => q.v == s).t ?? s;
    public static int MaxOf(string era) => Skirmish.MaxUnits(GameDb.Get.Era[era]);

    // 在后台线程调用
    public Battle Make()
    {
        var set = Skirmish.Build(O); for (int i = 0; i < set.Factions.Count; i++) { var f = set.Factions[i]; if (Cols != null) { f.R = Cols[i].R; f.G = Cols[i].G; f.B = Cols[i].B; } f.Human = i == Me; } var b = new Battle(set); Tune(b); return b;
    }
    // 对手“从容”：开局士气低一些
    public void Tune(Battle b) { if (EnemyMorale != 0 && Me >= 0) foreach (var u in b.Units) if (b.Foe(u.Fac, (byte)Me)) u.Morale = MathF.Max(20, u.Morale + EnemyMorale); }
}

// 布阵区和据点（历史战役没有布阵区，画开场时各部队站的地方，Men）：Skirmish 按设置算出来的，开局前就画给人看。要读整张地图、绕圈摆还要建路网，所以放在后台，算过的记着
public sealed class Plot
{
    public Zone[] Z; public Skirmish.Strong? Point; public int[] Team; public (float x, float z, float dir, float w, float d, int fac)[] Men; static readonly Dictionary<string, Task<Plot>> _all = [];
    public static string Key(Skirmish.Options o) => $"{o.Story}|{o.Map.File}|{Skirmish.Wide(o)}|{Skirmish.Defender(o)}|{Skirmish.SightOf(o.Sky, o.Hour < 5.5f || o.Hour > 19.5f)}|{o.Sides.Any(s => GameDb.Get.Era[s.Era].Modern)}|{string.Join(",", Skirmish.TeamOf(o.Sides))}";
    public static Task<Plot> Get(Skirmish.Options o) { var k = Key(o); if (_all.TryGetValue(k, out var t)) return t; if (_all.Count > 200) _all.Clear(); return _all[k] = Task.Run(() => Of(o)); }
    static Plot Of(Skirmish.Options o)
    {
        if (o.Story != null) { var s = Skirmish.Build(o); var q = s.Point is { } a ? new Skirmish.Strong(a.x, a.z, a.r, a.name, -1) : (Skirmish.Strong?)null; return new Plot { Team = Skirmish.TeamOf(o.Sides), Z = [], Point = q, Men = [.. s.Factions.SelectMany((f, i) => f.Units.Where(u => !u.Wait).Select(u => { bool col = u.Form is Form.Column or Form.Garrison or Form.Skirm, gun = u.Form == Form.Battery; return (u.X, u.Z, u.Dir, col ? 7f : gun ? 20f : Math.Clamp(u.Men * .14f, 4, 20), col ? 11f : gun ? 3f : 5f, i); }))] }; }
        var p = new Plot { Team = Skirmish.TeamOf(o.Sides), Z = Skirmish.Zones(o).Select(a => new Zone(a.P)).ToArray() }; int d = Skirmish.Defender(o); if (p.Team.Max() > 1) p.Point = Skirmish.Middle(Skirmish.Field.Of(o.Map.Path, Skirmish.Wide(o))); else if (d >= 0) p.Point = Skirmish.PointOf(LandData.Load(o.Map.Path, Skirmish.Wide(o)), d); return p;
    }
}