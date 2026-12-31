using System;
using System.Collections.Generic;
using System.IO;
using Era.Io;
using Era.Sim;
using Godot;
using V4 = System.Numerics.Vector4;

namespace Era.View;

// 飞着的东西：全部照 Snap.Fly 的位置画，不另算弹道。插住的箭、标枪留一阵子
public sealed partial class FxPart
{
    // 一种样子：网格、缩放、插进去以后中心离尖多远；K 0 不画 1 画网格 2 只画曳光 3 网格加曳光
    sealed class Look { public int Mesh = -1; public float Scale = 1, Half, Thick; public byte K; public bool Motor; public Vector3 Tr = new(5, 2.6f, .9f); public float Cal; public bool Spin, Every, Lit; }                // Every 小口径的子弹，是不是曳光要看谁打的；Lit 弹本身带曳光剂
    struct Stk { public Vector3 P, D; public float T0, Life, Roll; public short Look; public int Man; }
    struct Trk { public int Id; public Vector3 P; public float T; }
    Look[] _look = []; readonly Dictionary<string, int> _mesh = []; readonly List<(Vector3[] v, Vector3[] n, Color[] c, int[] i)> _raw = []; Row16<Row>[] _proj = []; Rid[] _pm = []; Rid _pmat; Shader _psh; Stk[] _stk; int _sh, _sn; readonly Trk[] _trk = new Trk[96]; readonly ulong[] _has = new ulong[65536]; int _tick = -1; int _nBase;
    // 弹药键、画面模型名 → 网格名。先认键，再认 Look；导弹的网格名写在 game.json 的 MSL 里
    static readonly Dictionary<string, string> Alias = Map("mills hg_iron hg_mk2 grenade|f1 hg_f1|stk hg_stk hg_cn stick|rg14 hg_rg14|oto hg_it|t97 hg_t97|m67 hg_m67 hg_t82|l2 hg_l2|rgd hg_rgd5|gam vt_gam vt_pas|hhl vt_hhl|rgt vt_m9|rpg vt_rpg43|t99 vt_t99|bnd vt_bnd vt_bnd6|rkg vt_rkg vt_cn|rg rg_mills rg_vb rg_de rg_ber rg_dya rg_ah rg_de2 rg_m17|g40 rg_m406 rg_vog mk19 ags17|mor mortar rg_t89 rg_t27|rk0 baz|rk1 pzs|rk2 piat|fst pzf|hea cg84|pg2 rpg2|pg7 rpg7 rpg69|rkL law72 law72a3 law80 rpg18|r107 rk107|rkA rk_rp3 rk_hvar rk_rs82|s5 rk_57 rk_68 rk_76 rk_80|ffar rk_70 rocket|tow missile|bomb napalm");
    static Dictionary<string, string> Map(string s) { var d = new Dictionary<string, string>(); foreach (var g in s.Split('|')) { var w = g.Split(' '); for (int i = 1; i < w.Length; i++) d[w[i]] = w[0]; } return d; }

    // 自己搭的网格：箭、弩箭、标枪、重标枪、镖、床弩箭、球、炮弹。z 向前，米
    sealed class MB
    {
        public readonly List<Vector3> V = [], N = []; public readonly List<Color> C = []; public readonly List<int> I = [];
        static Color Sq(float r, float g, float b, float m) => new(MathF.Sqrt(r), MathF.Sqrt(g), MathF.Sqrt(b), m);
        public MB Tube(float z0, float r0, float z1, float r1, int n, (float r, float g, float b, float m) c) { int o = V.Count; float sl = (r0 - r1) / MathF.Max(1e-4f, z1 - z0); for (int i = 0; i <= n; i++) { float a = i * 2 * MathF.PI / n, x = MathF.Cos(a), y = MathF.Sin(a); V.Add(new(x * r0, y * r0, z0)); V.Add(new(x * r1, y * r1, z1)); var q = new Vector3(x, y, sl).Normalized(); N.Add(q); N.Add(q); C.Add(Sq(c.r, c.g, c.b, c.m)); C.Add(Sq(c.r, c.g, c.b, c.m)); if (i < n) I.AddRange([o + i * 2, o + i * 2 + 1, o + i * 2 + 2, o + i * 2 + 1, o + i * 2 + 3, o + i * 2 + 2]); } return this; }
        public MB Fins(float z0, float z1, float r, int n, (float r, float g, float b, float m) c, float cut = .35f) { for (int k = 0; k < n; k++) { float a = k * 2 * MathF.PI / n + .5f; var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0); int o = V.Count; V.Add(new(0, 0, z0)); V.Add(d * r + new Vector3(0, 0, z0 - .01f)); V.Add(d * r * .8f + new Vector3(0, 0, z1 - (z1 - z0) * cut)); V.Add(new(0, 0, z1)); var nn = new Vector3(-d.Y, d.X, 0); for (int i = 0; i < 4; i++) { N.Add(nn); C.Add(Sq(c.r, c.g, c.b, c.m)); } I.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]); } return this; }
        public MB Ball(float r, int n, (float r, float g, float b, float m) c) { int o = V.Count; for (int j = 0; j <= n; j++) for (int i = 0; i <= n * 2; i++) { float a = i * MathF.PI / n, b = j * MathF.PI / n; var q = new Vector3(MathF.Sin(b) * MathF.Cos(a), MathF.Cos(b), MathF.Sin(b) * MathF.Sin(a)); V.Add(q * r); N.Add(q); C.Add(Sq(c.r, c.g, c.b, c.m)); } int w = n * 2 + 1; for (int j = 0; j < n; j++) for (int i = 0; i < n * 2; i++) { int p = o + j * w + i; I.AddRange([p, p + w, p + 1, p + 1, p + w, p + w + 1]); } return this; }
    }
    void Own(string k, MB b) { _mesh[k] = _raw.Count; _raw.Add((b.V.ToArray(), b.N.ToArray(), b.C.ToArray(), b.I.ToArray())); }

    void PrepProj()
    {
        (float, float, float, float) wood = (.22f, .14f, .07f, 0), ash = (.34f, .23f, .12f, 0), iron = (.16f, .16f, .17f, 1), fea = (.56f, .52f, .45f, 0), red = (.32f, .07f, .05f, 0), lead = (.10f, .10f, .105f, .4f), cast = (.045f, .043f, .042f, .5f), stone = (.36f, .33f, .28f, 0), brass = (.42f, .30f, .12f, 1), paint = (.11f, .12f, .08f, 0);
        Own("arrow", new MB().Tube(-.38f, .0046f, .33f, .0046f, 5, wood).Fins(-.36f, -.20f, .024f, 3, fea).Tube(-.19f, .006f, -.16f, .006f, 5, red).Tube(.32f, .0075f, .37f, .009f, 5, iron).Tube(.37f, .009f, .43f, .0005f, 5, iron));
        Own("bolt", new MB().Tube(-.20f, .0065f, .13f, .0075f, 6, wood).Fins(-.18f, -.07f, .024f, 2, ash).Tube(.13f, .010f, .16f, .011f, 6, iron).Tube(.16f, .011f, .22f, .0005f, 6, iron)); Own("dart", new MB().Tube(-.25f, .006f, .10f, .006f, 5, wood).Fins(-.24f, -.12f, .028f, 4, fea).Tube(.05f, .012f, .10f, .020f, 6, lead).Tube(.10f, .020f, .14f, .006f, 6, lead).Tube(.14f, .004f, .25f, .0005f, 5, iron));
        Own("jav", new MB().Tube(-.70f, .008f, 0, .011f, 6, ash).Tube(0, .011f, .55f, .010f, 6, ash).Tube(.54f, .013f, .60f, .015f, 6, iron).Tube(.60f, .018f, .75f, .0008f, 4, iron)); Own("pil", new MB().Tube(-1.0f, .012f, .15f, .014f, 6, ash).Tube(.12f, .028f, .24f, .022f, 4, wood).Tube(.24f, .0055f, .82f, .0045f, 5, iron).Tube(.82f, .010f, .90f, .0006f, 4, iron)); Own("bal", new MB().Tube(-.34f, .017f, .16f, .019f, 7, wood).Fins(-.33f, -.10f, .060f, 3, ash).Tube(.15f, .023f, .20f, .025f, 7, iron).Tube(.20f, .025f, .36f, .001f, 4, iron));
        { var b = new MB(); for (int i = 0; i < 3; i++) { float x = MathF.Cos(i * 2.0944f) * .26f, y = MathF.Sin(i * 2.0944f) * .26f; int o = b.V.Count; b.Ball(.045f, 5, stone); for (int k = o; k < b.V.Count; k++) b.V[k] += new Vector3(x, y, 0); o = b.V.Count; b.Tube(0, .006f, .26f, .006f, 4, wood); for (int k = o; k < b.V.Count; k++) { var q = b.V[k]; b.V[k] = new Vector3(x, y, 0).Normalized() * q.Z + new Vector3(-y, x, 0).Normalized() * q.X + new Vector3(0, 0, q.Y); } } Own("bola", b); }   // 流星索：三个石球用绳子连着，飞起来打转
        Own("ball", new MB().Ball(1, 7, cast)); Own("lead", new MB().Ball(1, 5, lead)); Own("stone", new MB().Ball(1, 6, stone)); Own("shell", new MB().Tube(-1.9f, .42f, -1.7f, .5f, 10, paint).Tube(-1.7f, .5f, -1.35f, .5f, 10, paint).Tube(-1.35f, .515f, -1.22f, .515f, 10, brass).Tube(-1.22f, .5f, .6f, .5f, 10, paint).Tube(.6f, .5f, 1.5f, .30f, 10, paint).Tube(1.5f, .30f, 2.2f, .06f, 10, iron)); Own("rod", new MB().Tube(-3.2f, .12f, 3, .12f, 6, iron).Tube(3, .12f, 3.4f, .01f, 6, iron).Fins(-3.2f, -2.4f, .5f, 6, iron, .1f));
        Own("fpv", FpvMesh()); _fpv = _mesh["fpv"];
        _nBase = _raw.Count; var f = Assets.D("proc/shell.prc"); if (!File.Exists(f)) return; var pk = Pak.Read(File.ReadAllBytes(f)); var M = RMesh.Split(pk.Get("M"));
        foreach (var e in pk.Json.GetProperty("parts").EnumerateArray())
        {
            if (e.GetProperty("q").GetInt32() != 1) continue; var m = M[e.GetProperty("m").GetInt32()]; var v = new Vector3[m.Verts]; var n = new Vector3[m.Verts]; var c = new Color[m.Verts];
            for (int i = 0; i < m.Verts; i++) { m.Pos(i, out float x, out float y, out float z); v[i] = new(x, y, z); var (a, b, d) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], MeshCodec.NB); n[i] = new(a, b, d); int mt = m.B[i * m.NB + 3]; c[i] = new Color(m.B[i * m.NB] / 255f, m.B[i * m.NB + 1] / 255f, m.B[i * m.NB + 2] / 255f, mt is 1 or 7 or 11 ? 1 : 0); }
            _mesh[e.GetProperty("k").GetString()] = _raw.Count; _raw.Add((v, n, c, m.I));
        }
    }

    // 弹种 → 样子。先认 Look、Key 里的名字，认不出来就看物理量
    Look Of(AmmoDef a)
    {
        string k = a.Look ?? "", key = a.Key ?? ""; var L = new Look { Cal = MathF.Max(a.DRef, .004f), Motor = a.Thrust > 0 || a.Guide != Guide.None }; Look Me(string n, float scale, float half, float thick) { L.Mesh = _mesh[n]; L.Scale = scale; L.Half = half; L.Thick = thick; L.K = 1; return L; }
        if (key == "msl_fpv") { L.Motor = false; return Me("fpv", 1, 0, 0); }
        if (k is "none" or "flame") return L;                                    // 霰弹出膛就散成弹丸了；火焰由 Jet 画
        if (k == "bola") { L.Spin = true; return Me("bola", 1, 0, -.0011f); }
        string z = Alias.TryGetValue(key, out var z0) ? z0 : key.StartsWith("msl_") && _s.Db.Msl.TryGetValue(key[4..], out var ms) && ms.S != null ? ms.S : _mesh.TryGetValue(key, out int q0) && q0 >= _nBase ? key : Alias.GetValueOrDefault(k, k);
        if (_mesh.TryGetValue(z, out int q) && q >= _nBase) { L.Mesh = q; L.K = 1; L.Thick = -.0011f; L.Spin = a.Guide != Guide.None || a.Fuze == 3 && a.V0 < 45; L.Scale = z == "bomb" ? Math.Clamp(MathF.Pow(MathF.Max(a.M, 5) / 50, .33f), .6f, 2.4f) : z == "mor" ? a.DRef / .081f : 1; return L; }
        bool H(string s) => k.Contains(s) || key.StartsWith(s);
        if (a.Sticks) { if (H("pil")) return Me("pil", 1, .9f, .018f); if (H("dart") || H("plumb")) return Me("dart", 1, .25f, .04f); if (H("bal") && !H("ball")) return Me("bal", 1, .36f, .02f); if (H("bolt") || H("xbow")) return Me("bolt", 1, .22f, .05f); if (H("jav") || a.M > .25f) return Me("jav", 1, .75f, .018f); return Me("arrow", 1, .43f, .055f); }
        if (L.Motor) { if (a.DRef > .11f) return Me("rod", a.DRef, 0, 0); L.Mesh = _mesh.GetValueOrDefault(a.DRef > .09f ? "tow" : a.DRef > .065f ? "ffar" : "rk0", _mesh["shell"]); L.K = 1; L.Scale = 1; L.Thick = -.0011f; return L; }
        if (a.Shape == DragShape.Sphere) { bool st = H("stone") || H("sling_st") || H("treb") || H("bal_st") || a.M > 0 && a.DRef > .02f && a.M / (a.DRef * a.DRef * a.DRef * .5236f) < 4500; if (a.DRef < .025f && a.V0 > 150) { return L; } return Me(st ? "stone" : a.DRef < .03f ? "lead" : "ball", a.DRef * .5f, 0, -.0013f); }
        if (a.V0 < 15 && a.M > 8 || H("bomb")) { L.Mesh = _mesh.GetValueOrDefault("bomb", _mesh["shell"]); L.K = 1; L.Scale = Math.Clamp(MathF.Pow(MathF.Max(a.M, 5) / 50, .33f), .6f, 2.4f); L.Thick = -.0011f; return L; } if (a.V0 < 45 && a.M < 2) { L.Mesh = _mesh.GetValueOrDefault("mills", _mesh["lead"]); L.K = 1; L.Thick = -.0006f; L.Spin = true; return L; }
        if (a.DRef < .0148f) { L.K = (byte)(a.Tracer || a.V0 > 550 && !a.Smoke ? 2 : 0); L.Every = true; L.Lit = a.Tracer; return L; } if (k == "" && a.V0 < 340 && a.DRef is > .045f and < .13f && a.Burst >= 0) { L.Mesh = _mesh.GetValueOrDefault("mor", _mesh["shell"]); L.K = 1; L.Scale = a.DRef / .081f; L.Thick = -.0011f; return L; }
        Me(a.Kind == Contact2.Rod && a.DRef < .045f ? "rod" : "shell", a.DRef, 0, -.0009f); if (a.Tracer) L.K = 3; return L;
    }
    // 检查用：这种弹画成什么
    public string LookName(int id) { var l = _look[id]; string n = "-"; foreach (var (k, m) in _mesh) if (m == l.Mesh) { n = k; break; } return $"{PhysDb.Get.Ammo[id].Key}={(l.K == 0 ? "不画" : l.K == 2 ? l.Lit ? "曳光" : "机枪曳光" : n + (l.K == 3 ? "+曳光" : ""))}×{l.Scale:0.##}"; }
    void LoadProj(Stage s)
    {
        var A = PhysDb.Get.Ammo; _look = new Look[A.Length]; for (int i = 0; i < A.Length; i++) _look[i] = Of(A[i]); _psh = Assets.Gd("fx_proj"); _pmat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_pmat, _psh.GetRid()); _pm = new Rid[_raw.Count]; _proj = new Row16<Row>[_raw.Count]; foreach (var l in _look) if (l.Mesh >= 0) Need(l.Mesh);
        LoadFpv(s);
        int n = Lv(1200, 3000, 6000, 12000); _stk = new Stk[n]; _sh = _sn = 0; for (int i = 0; i < _trk.Length; i++) _trk[i].Id = -1;
    }
    void Need(int m) { if (_proj[m] != null) return; var (v, n, c, i) = _raw[m]; _pm[m] = FxMesh.Make(v, i, null, n, c); _proj[m] = new Row16<Row>(_pm[m], _pmat, _s.Scenario, 64); RenderingServer.InstanceGeometrySetCastShadowsSetting(_proj[m].Ins, _raw[m].i.Length > 300 ? RenderingServer.ShadowCastingSetting.Off : RenderingServer.ShadowCastingSetting.On); }
    void FreeProj() { FreeFpv(); for (int i = 0; i < _proj.Length; i++) if (_proj[i] != null) { _proj[i].Free(); RenderingServer.FreeRid(_pm[i]); _proj[i] = null; } RenderingServer.FreeRid(_pmat); }

    void Draw(Look l, Vector3 p, Vector3 d, float roll, float scale = 1) { ref var q = ref _proj[l.Mesh].Add(); q.A = new V4(p.X, p.Y, p.Z, l.Scale * scale); q.B = new V4(d.X, d.Y, d.Z, roll); q.C = new V4(1, 1, 1, l.Thick); q.D = default; }

    // 只给当前快照中仍在飞行的导弹标记，位置跟随弹体插值和出膛修正。
    internal readonly List<(Vector3 P, byte Fac)> MissileMarks = [];
    void Fly(Stage s)
    {
        MissileMarks.Clear(); if (_rotors != null) _rotors.N = 0;
        foreach (var b in _proj) if (b != null) b.N = 0; float T = s.T, u = (T - (s.B.T - Era.Sim.C.DT)) / Era.Sim.C.DT; var F = s.B.Fly; int n = s.B.NFly;
        if (s.B.Tick != _tick) { _tick = s.B.Tick; for (int i = 0; i < n; i++) _has[F[i].Id & 65535] = (ulong)(uint)_tick << 32 | (uint)F[i].Id; }
        for (int i = 0; i < n; i++) { ref var f = ref F[i]; if (f.State == 0 || f.T0 > T || (uint)f.Ammo >= _look.Length) continue; Vector3 p = f.State == 4 ? Stage.G(f.P) : u >= 0 ? Stage.G(f.Pp).Lerp(Stage.G(f.P), Math.Min(u, 1)) : Stage.G(f.Pp) + Stage.G(f.V) * (u * Era.Sim.C.DT); One(s, f, p, T, true); }
        var G = s.A.Fly; ulong now = (ulong)(uint)_tick << 32; float da = T - s.A.T;                                           // 上一份快照里还有、这一份已经没了的：接着飞到撞上为止
        if (s.A.Tick != _tick) for (int i = 0; i < s.A.NFly; i++) { ref var f = ref G[i]; if (f.State is 0 or 4 || (uint)f.Ammo >= _look.Length || _has[f.Id & 65535] == (now | (uint)f.Id)) continue; var p = Stage.G(f.P) + Stage.G(f.V) * da; if (p.Y < s.Ground.Y(p.X, p.Z)) continue; if (da > .03f && s.Ground.InBox(p.X, p.Z) >= 0) continue; One(s, f, p, T, false); }
        for (int i = 0; i < _sn; i++) Stuck(s, ref _stk[i], T);
        foreach (var b in _proj) b?.Flush(); _rotors?.Flush();
    }
    void One(Stage s, in Flying f, Vector3 p, float T, bool current)
    {
        var l = _look[f.Ammo]; if (l.K == 0) return; var a = PhysDb.Get.Ammo[f.Ammo]; var V = Stage.G(f.V); float v = V.Length(); var d = v > .1f ? V / v : Vector3.Forward; if (f.State == 4 && a.Sticks) { Stick(p, V, a, -1); return; }
        float age = T - f.T0;
        if (l.Mesh == _fpv)
        {
            if (!current || f.State != 1 || !s.Sees(p, 1)) return;
            if ((uint)f.Un < s.Units.Length && s.Shown(f.Un)) MissileMarks.Add((p, f.Fac));
            Quad(l, p, V, f.Id, age); return;
        }
        bool rocket = a.Look is "rocket" or "missile" or "shell"; var k = Vector3.Zero; float q = 99; if (f.Man >= 0 && age < .6f && f.State == 1 && v > 40 && (rocket || l.K == 2)) k = Join(f, p, d, rocket, out q);
        if ((l.K & 2) != 0 && f.State == 1 && v > 60 && (!l.Every || Traced(s, f, l))) { float L = MathF.Min(l.Cal > .03f ? 14 : 9, v * age * .8f + .5f); if (q < L) L = MathF.Max(q, 0); if (L > .05f && s.Sees(p, 12)) Lamps.Streak(p + k, k * (L / MathF.Max(30 - q, 1)) - d * L, l.Cal > .03f ? .06f : l.Cal > .0145f ? .035f : .018f, l.Cal > .0145f ? 1.5f : 1, l.Tr); }
        p += k; if (l.Motor) Motor(s, f, p, d, age, a); if ((l.K & 1) == 0 || !s.Sees(p, 2)) return;
        if (current && a.Guide != Guide.None && f.State == 1 && (uint)f.Un < s.Units.Length && s.Shown(f.Un))
            MissileMarks.Add((p, f.Fac));
        Draw(l, p, d, l.Spin ? age * 5 : f.Id * 2.4f);
        if (f.State == 3 && l.Cal > .04f && R() < _g * 9 && Eye(p) < 400) Dust(p, 1, .4f);
    }
    // 子弹里哪些是曳光：机枪、车载、机载的隔一发一颗，班里的自动枪四发一颗，单发的枪只有本来就是曳光弹才亮
    bool Traced(Stage s, in Flying f, Look l)
    {
        if ((uint)f.Un < (uint)s.Units.Length && s.Units[f.Un] is { } u && (u.Cls is Cls.Veh or Cls.Air || u.K.Mg)) return (f.Id & 1) == 0; var W = PhysDb.Get.Weapons; int w = (uint)f.Man < (uint)s.B.Arm.Length ? s.B.Arm[f.Man] : -1; if ((uint)w < (uint)W.Length && W[w] is { Auto: true }) return (f.Id & 3) == 0; return l.Lit;
    }
    // 发动机点着的时候：尾焰、灯、一路留下的烟
    void Motor(Stage s, in Flying f, Vector3 p, Vector3 d, float age, AmmoDef a)
    {
        bool burn = a.Thrust <= 0 ? age < 12 : age < MathF.Max(a.BurnT, .1f); if (!burn) return; float q = Math.Clamp(a.DRef / .07f, .6f, 2); int e = -1, free = -1; for (int i = 0; i < _trk.Length; i++) { if (_trk[i].Id == f.Id) { e = i; break; } if (free < 0 && (_trk[i].Id < 0 || _t - _trk[i].T > 1)) free = i; }
        if (e < 0) { if (free < 0) return; e = free; _trk[e] = new Trk { Id = f.Id, P = p }; } ref var k = ref _trk[e]; k.T = _t; var o = p - k.P; float L = o.Length(), st = .75f * q * (Eye(p) > 250 ? 2 : 1); if (L > 120) { k.P = p; return; }
        if (L > st) { int n = Math.Min(40, (int)(L / st)); for (int i = 0; i < n; i++) { var x = k.P + o * ((i + R()) / n) - d * .6f; Smoke.Add(x, -d * (2 + 3 * R()) + Rv(.8f), 1.8f + R() * 2.8f * q, .16f * q, (.62f + .6f * R()) * q * (st > 1.2f * q ? 1.4f : 1), Puffs.White, .34f, _t); } k.P = p; }
        if (!s.Sees(p, 3)) return; Lamps.Dot(p - d * .5f * q, .45f * q, 9, new Vector3(1, .72f, .38f)); Lamps.Streak(p - d * .4f * q, -d * (1.2f + R()) * q, .07f * q, 1.6f, new Vector3(5, 2.6f, .9f)); Lamps.Hold(800000 + (f.Id & 0xffff), p, 2.2f, 26, new Vector3(1, .7f, .4f), _t);
    }

    // 插住：man −1 在地上、树上、墙上；否则跟着那个人走，人倒下也跟着倒
    void Stick(Vector3 p, Vector3 V, AmmoDef a, int man)
    {
        int id = a.Id < _look.Length && PhysDb.Get.Ammo[a.Id] == a ? a.Id : Array.IndexOf(PhysDb.Get.Ammo, a); if (id < 0 || _look[id].K != 1 || _stk.Length == 0) return; var l = _look[id]; var d = V.LengthSquared() > .01f ? V.Normalized() : new Vector3(0, -.7f, .7f);
        for (int i = 1, m = Math.Min(64, _sn); i <= m; i++) { ref var o = ref _stk[(_sh - i + _stk.Length) % _stk.Length]; if (_t - o.T0 > .4f) break; if (o.Man == man && man < 0 && (o.P + o.D * l.Half).DistanceSquaredTo(p) < .06f) return; }
        d = (d + Rv(.22f)).Normalized(); var c = p - d * (l.Half - (man < 0 ? .10f + .10f * R() : .07f)); if (man >= 0 && man < _s.B.X.Length) { var m = _s.Man(man); float h = _s.ManDir(man); c -= m; c = Turn(c, -h); d = Turn(d, -h); c.X = Math.Clamp(c.X, -.9f, .9f); c.Z = Math.Clamp(c.Z, -1.1f, 1.1f); c.Y = Math.Clamp(c.Y, .3f, 2.4f); } else man = -1;
        _stk[_sh] = new Stk { P = c, D = d, T0 = _t, Life = man >= 0 ? 60 + 60 * R() : 70 + 110 * R(), Roll = R() * 6.28f, Look = (short)id, Man = man }; _sh = (_sh + 1) % _stk.Length; if (_sn < _stk.Length) _sn++;
    }
    static Vector3 Turn(Vector3 v, float a) { float s = MathF.Sin(a), c = MathF.Cos(a); return new(v.X * c + v.Z * s, v.Y, v.Z * c - v.X * s); }
    void Stuck(Stage s, ref Stk q, float T)
    {
        float a = T - q.T0; if (a < 0 || a > q.Life) return; var p = q.P; var d = q.D; var l = _look[q.Look];
        if (q.Man >= 0)
        {
            int m = q.Man; if (s.B.St[m] == Do.Off || s.B.Mnt[m] == Mount.Riding) return; if (s.B.Alive[m] == 0 && s.B.DeadT[m] >= 0) { float k = Math.Clamp((T - s.B.DeadT[m]) / .85f, 0, 1); k = k * k * 1.5f; float sn = MathF.Sin(k), cs = MathF.Cos(k); switch (s.B.Fall[m]) { case 0: p = new(p.X, p.Y * cs - p.Z * sn + .15f * k, p.Z * cs + p.Y * sn); d = new(d.X, d.Y * cs - d.Z * sn, d.Z * cs + d.Y * sn); break; case 1: p = new(p.X, p.Y * cs + p.Z * sn + .15f * k, p.Z * cs - p.Y * sn); d = new(d.X, d.Y * cs + d.Z * sn, d.Z * cs - d.Y * sn); break; default: p = new(p.X * cs + p.Y * sn, p.Y * cs - p.X * sn + .15f * k, p.Z); d = new(d.X * cs + d.Y * sn, d.Y * cs - d.X * sn, d.Z); break; } }
            float h = s.ManDir(m); p = Turn(p, h) + s.Man(m); d = Turn(d, h);
        }
        if (!s.Sees(p, 1) || p.DistanceTo(s.Eye) > 420 * _far) return; Draw(l, p, d, q.Roll, 1 - Math.Clamp((a - q.Life + 2) / 2, 0, 1) * .999f);
    }
    void Chunk(Vector3 p, Vector3 v, float size, int mat) => Chunks.Add(_s, p, v, size, mat, _t, ref _r);
}

// 会落地的碎块：发射时就算好落地时刻，之后显卡自己放
public sealed class Chunks
{
    readonly Row16<Row>[] _b = new Row16<Row>[1]; readonly int _cap; int _h, _n; Rid _mesh, _mat; Shader _sh; bool _dirty; float _last; public Chunks(int cap) { _cap = cap; }
    static readonly V4[] Col = [new(.26f, .185f, .115f, 0), new(.36f, .17f, .11f, 0), new(.42f, .40f, .37f, 0), new(.27f, .185f, .11f, 0), new(.07f, .07f, .07f, 0)];
    public void Load(Rid sc)
    {
        _sh = Assets.Gd("fx_chunk"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); var v = new Vector3[24]; var n = new Vector3[24]; var ix = new int[36]; var q = new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward }; var r = new Rnd(3); var jit = new Vector3[8]; for (int i = 0; i < 8; i++) jit[i] = new Vector3(r.C(), r.C(), r.C()) * .34f;
        for (int f = 0; f < 6; f++) { var a = q[f]; var b = MathF.Abs(a.Y) > .5f ? Vector3.Right : Vector3.Up; var c = a.Cross(b); for (int k = 0; k < 4; k++) { var w = a + b * (k is 0 or 3 ? -1 : 1) + c * (k < 2 ? -1 : 1); int id = (w.X > 0 ? 1 : 0) + (w.Y > 0 ? 2 : 0) + (w.Z > 0 ? 4 : 0); v[f * 4 + k] = w * .5f + jit[id]; n[f * 4 + k] = a; } int o = f * 4; new[] { o, o + 1, o + 2, o, o + 2, o + 3 }.CopyTo(ix, f * 6); }
        _mesh = FxMesh.Make(v, ix, null, n); _b[0] = new Row16<Row>(_mesh, _mat, sc, _cap); RenderingServer.InstanceGeometrySetCastShadowsSetting(_b[0].Ins, RenderingServer.ShadowCastingSetting.On);
    }
    public void Add(Stage s, Vector3 p, Vector3 v, float size, int mat, float t, ref Rnd r)
    {
        float T = MathF.Max(.05f, (v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 19.6f * MathF.Max(0, p.Y - s.Ground.Y(p.X, p.Z))))) / 9.8f); for (int i = 0; i < 3; i++) { float g = s.Ground.Y(p.X + v.X * T, p.Z + v.Z * T); float D = v.Y * v.Y + 19.6f * (p.Y - g); if (D < 0) { T *= .6f; continue; } T = (v.Y + MathF.Sqrt(D)) / 9.8f; } T = Math.Clamp(T, .03f, 8);
        ref var q = ref _b[0].D[_h]; _h = (_h + 1) % _cap; if (_n < _cap) _n++; q.A = new V4(p.X, p.Y, p.Z, t); q.B = new V4(v.X, v.Y, v.Z, T); q.C = mat switch { 1 => new V4(size * 1.1f, size * .55f, size * .6f, r.F()), 3 => new V4(size * .28f, size * .22f, size * (1.6f + 1.6f * r.F()), r.F()), 4 => new V4(size * 1.2f, size * .12f, size, r.F()), _ => new V4(size * (.7f + .6f * r.F()), size * (.55f + .4f * r.F()), size * (.7f + .6f * r.F()), r.F()) }; var c = Col[mat] * (.7f + .55f * r.F()); q.D = new V4(MathF.Sqrt(c.X), MathF.Sqrt(c.Y), MathF.Sqrt(c.Z), T + (mat == 0 ? 7 + 8 * r.F() : 25 + 45 * r.F())); _dirty = true; _last = t;
    }
    public void Frame(float t, Stage s) { if (_n == 0) return; if (t - _last > 85) { _n = _h = 0; _b[0].N = 0; _b[0].Flush(); return; } RenderingServer.MaterialSetParam(_mat, "tm", t); if (_dirty) { _dirty = false; _b[0].N = _n; _b[0].Flush(); } }
    public void Free() { _b[0].Free(); RenderingServer.FreeRid(_mesh); RenderingServer.FreeRid(_mat); }
}
