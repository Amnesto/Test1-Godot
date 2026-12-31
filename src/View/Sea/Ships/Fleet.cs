using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 船：每种船型四档船壳各一批，同型的船一次画完；炮塔、桨、桅、帆、舵、打坏的零件都在着色器里动，数从 ShipPool 里取。
// 事情先后：Frame 里先把事件记进各船的伤（Harm.cs），再挑要画的船、选档、填活动部分，最后一起交给显卡
public sealed partial class SeaFleetView : ISeaPart
{
    // 一条船画面自己记的东西
    public sealed class Vis
    {
        internal List<Rib> Ribs; internal bool RibsReady;
        public ShipKind K; public Set Of; public int Paint, Art, Seed; public Vector4[] Part; public int Sig = -1; public float InL, InR, Oar, Screw, Radar, Lit, Scorch; public Transform3D At; public bool Draw; public float Dist, Ppm; public int Lod; // At 画在哪（沉下去以后画面自己接着往下送）；Ppm 一米占几个像素
        public readonly List<Hole> Holes = []; public Vector4[] Bins; public int BinN; public ushort[] InBin; public bool[] NoOar; public float[] Unseated; public bool Dirty; public float MaxR; public HashSet<int> Lost = []; public double SunkAt = -1; public bool Fall; public Vector4[] Bent; public int[] BendAt; public int BendN; public float BrokeAt = -1, Rud,  BrkL, BrkR, Corvus; public string Flag, Prize, Adm, Pen; public float HoistAt = -1, HoistSide = 1; public int HoistKey; public float[] SailK = new float[8]; public bool SailInit; public int CutN; public readonly float[] Cuts = new float[3], CutT = new float[3]; // 断了几处、各断在哪（米）、什么时候断的，按先后排
    }
    public struct Hole { public Vector3 P, V; public float R, Soot, Asp, Burn, Gauge, Split; public int Deck, Ribs; public PlankKind Kind; public bool Patch; } // 木舷破口半高 R，半长 R × Asp，板厚 Gauge。Asp 为 0 表示普通弹孔。
    // 一种船型的几批
    public sealed class Set
    {
        public ShipKind K; public Rid Mat, Hurt, Sail; public Rid Art; public readonly Row16<ShipInst>[] B = new Row16<ShipInst>[4], H = new Row16<ShipInst>[4], Sh = new Row16<ShipInst>[4], Sa = new Row16<ShipInst>[2], SaSh = new Row16<ShipInst>[2], Rg = new Row16<ShipInst>[2]; public Row16<ShipInst> In; public readonly List<string> Names = [];
        Row16<ShipInst>[] _all; public Row16<ShipInst>[] All() => _all ??= [.. Each()];                      // 每帧要走三遍，建好以后就不变，只排一次
        IEnumerable<Row16<ShipInst>> Each() { foreach (var a in new[] { B, H, Sh, Sa, SaSh, Rg }) foreach (var q in a) if (q != null) yield return q; if (In != null) yield return In; }
    }
    public Vis[] V; readonly Dictionary<ShipType, ShipKind> _kinds = []; readonly Dictionary<ShipKind, Set> _sets = []; ShipPool _pool; Rid _paints, _rig, _shadow; readonly Dictionary<(ShipKind, string), int> _pi = []; readonly List<Vector4> _pd = []; float _lastT = -1; SeaStage _s; int _drawn; public int Drawn => _drawn; public Vis this[int i] => V[i]; StubShips _stub; readonly List<Rid> _tex = [];
    static readonly Aabb Big = new(-90000, -4000, -90000, 180000, 8000, 180000);

    public void Prepare(SeaStage s)
    {
        var types = s.Ships.Select(q => (q.T, q.H)).DistinctBy(q => q.T).ToArray(); var got = new ShipKind[types.Length]; Parallel.For(0, types.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => got[i] = ShipKind.Hold(types[i].T, types[i].H)); for (int i = 0; i < got.Length; i++) if (got[i] != null) _kinds[types[i].T] = got[i];
        V = new Vis[s.Ships.Length]; Span<Vector4> row = stackalloc Vector4[ShipPaint.W]; for (int i = 0; i < V.Length; i++)
        {
            var q = s.Ships[i]; var v = V[i] = new Vis { Seed = i, K = _kinds.GetValueOrDefault(q.T), At = Transform3D.Identity }; if (v.K == null) continue; var fl = s.Setup.Fleets[q.Fac]; string latin = Latin(q), pt = ShipPaint.Of(q.T, fl.Nation, fl.Era, latin, i); if (!_pi.TryGetValue((v.K, pt), out v.Paint)) { row.Clear(); ShipPaint.Fill(v.K, pt, row); v.Paint = _pi[(v.K, pt)] = _pi.Count; _pd.AddRange(row); }
            v.Part = new Vector4[(v.K.NPart + 3) / 4]; v.Flag = SeaTex.Get?.Ensign(fl.Nation); v.Pen = "p:" + v.Flag; v.Radar = i * 1.7f; v.Oar = i * .9f;
        }
        Sterns(s); foreach (var e in s.Past) Take(s, e, true);
    }
    static string Latin(SeaShip q) { int k = Array.IndexOf(q.T.Names, q.Name); return k >= 0 && k < q.T.Origs.Length ? "|" + q.T.Origs[k] : q.Name; }

    // 船艉图：同一型船一叠，写上各自的船名
    readonly Dictionary<ShipKind, (List<Image> im, List<string> key)> _art = [];
    void Sterns(SeaStage s)
    {
        var tx = SeaTex.Get; if (tx == null) return; var L = new List<(Vis v, SeaTex.Pic p, string n, int at)>(); for (int i = 0; i < V.Length; i++) { var v = V[i]; if (v.K == null) continue; var fl = s.Setup.Fleets[s.Ships[i].Fac]; string n = Latin(s.Ships[i]), pt = ShipPaint.Of(v.K.T, fl.Nation, fl.Era, n, i); var p = tx.Stern(v.K.T.Key, pt); if (p == null) continue; if (!_art.TryGetValue(v.K, out var a)) _art[v.K] = a = ([], []); string key = p.File + n; int at = a.key.IndexOf(key); if (at < 0) { if (a.key.Count >= 32) continue; at = a.key.Count; a.key.Add(key); a.im.Add(null); L.Add((v, p, n, at)); } v.Art = at + 1; }
        Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = 6 }, q => { using var im = new Image(); im.LoadWebpFromBuffer(tx.Webp(q.p)); im.Convert(Image.Format.Rgba8); int w = q.p.W, h = q.p.H; var px = im.GetData(); tx.Name(px, w, h, q.p, q.n); var o = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px); if (s.Q.Level < 2) o.Resize(w / 2, h / 2); o.GenerateMipmaps(); _art[q.v.K].im[q.at] = o; });
        // 一叠里大小要一样
        foreach (var (_, a) in _art) { int w = a.im.Max(q => q.GetWidth()), h = a.im.Max(q => q.GetHeight()); foreach (var q in a.im) if (q.GetWidth() != w || q.GetHeight() != h) { q.ClearMipmaps(); q.Resize(w, h); q.GenerateMipmaps(); } }
    }

    Rid Mat(string sh) { var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Assets.Gd(sh).GetRid()); _tex.Add(m); return m; }
    public void Load(SeaStage s)
    {
        _s = s; if (V.Any(v => v.K == null)) { _stub = new StubShips(); _stub.Prepare(s); _stub.Load(s); } _pool = new ShipPool(); var w = ShipPaint.W; var pd = _pd.ToArray(); if (pd.Length > 0) { using var im = Image.CreateFromData(w, pd.Length / w, false, Image.Format.Rgbaf, Rd.B<Vector4>(pd).ToArray()); _paints = RenderingServer.Texture2DCreate(im); }
        _rig = Mat("sea_ship_rig"); _shadow = Mat("sea_ship_shadow"); _pool.Use(_rig); _pool.Use(_shadow); RenderingServer.MaterialSetRenderPriority(_rig, 20);
        if (s.Q.Level > 0 && _kinds.Values.Any(k => k.Wood)) LoadFrames(s);
        foreach (var (t, k) in _kinds)
        {
            k.Load(); var q = new Set { K = k }; _sets[k] = q; string nat = s.Setup.Fleets[s.Ships.First(x => x.T == t).Fac].Nation; if (_art.TryGetValue(k, out var a)) q.Art = RenderingServer.Texture2DLayeredCreate([.. a.im], RenderingServer.TextureLayeredType.Layered2DArray);
            foreach (var (n, hurt) in new[] { ("sea_ship", false), ("sea_ship_hurt", true) }) { var m = Mat(n); if (hurt) q.Hurt = m; else q.Mat = m; _pool.Use(m); RenderingServer.MaterialSetParam(m, "paints", _paints); RenderingServer.MaterialSetParam(m, "pr", k.Rows); RenderingServer.MaterialSetParam(m, "row", k.Row); RenderingServer.MaterialSetParam(m, "thick", k.Thick); if (q.Art.IsValid) RenderingServer.MaterialSetParam(m, "art", q.Art); }
            for (int l = 0; l < 4; l++) { if (!k.Hull[l].IsValid) continue; q.B[l] = new(k.Hull[l], q.Mat, s.Scenario, 8, Big); q.H[l] = new(k.Hull[l], q.Hurt, s.Scenario, 4, Big); if (l > 0) q.Sh[l] = Shadow(new(k.Hull[l], _shadow, s.Scenario, 8, Big)); } if (k.Inner.IsValid) q.In = new(k.Inner, q.Hurt, s.Scenario, 4, Big);
            if (k.Sail[0].IsValid) { q.Sail = Mat("sea_sail"); _pool.Use(q.Sail); var c = ShipPaint.Cloth(k, nat, out var st); RenderingServer.MaterialSetParam(q.Sail, "cloth", new Vector3(MathF.Pow(c.R, 1 / 2.2f), MathF.Pow(c.G, 1 / 2.2f), MathF.Pow(c.B, 1 / 2.2f))); RenderingServer.MaterialSetParam(q.Sail, "stripe", st); RenderingServer.MaterialSetParam(q.Sail, "o_sail", k.OF); RenderingServer.MaterialSetParam(q.Sail, "o_mast", k.OM); }
            for (int l = 0; l < 2; l++) { if (k.Sail[l].IsValid) { q.Sa[l] = new(k.Sail[l], q.Sail, s.Scenario, 8, Big); if (l == 1 || !k.Sail[1].IsValid) q.SaSh[l] = Shadow(new(k.Sail[l], q.Sail, s.Scenario, 8, Big)); } if (k.Rig[l].IsValid) { var m = Mat("sea_ship_rig"); _pool.Use(m); RenderingServer.MaterialSetParam(m, "o_mast", k.OM); RenderingServer.MaterialSetRenderPriority(m, 20); q.Rg[l] = new(k.Rig[l], m, s.Scenario, 8, Big); } }
        }
        _art.Clear(); for (int i = 0; i < V.Length; i++) if (V[i].K != null) V[i].Of = _sets[V[i].K]; FlagLoad(s);
    }
    static Row16<ShipInst> Shadow(Row16<ShipInst> b) { RenderingServer.InstanceGeometrySetCastShadowsSetting(b.Ins, RenderingServer.ShadowCastingSetting.ShadowsOnly); return b; }

    public void Frame(SeaStage s)
    {
        foreach (var r in _frames) r.N = 0;
        _stub?.Frame(s); foreach (var e in s.Events) Take(s, e, false); float dt = _lastT < 0 ? 0 : Math.Clamp(s.T - _lastT, 0, 1); _lastT = s.T; _pool.Begin(); foreach (var q in _sets.Values) foreach (var b in q.All()) b.N = 0; FlagBegin(); _drawn = 0; float vh = s.Cam.GetViewport().GetVisibleRect().Size.Y, pp = vh / (2 * MathF.Tan(Mathf.DegToRad(s.Cam.Fov) / 2)); int ql = s.Q.Level;
        // 一米占几个像素时换下一档：画质越高换得越晚
        float t0 = ql switch { 0 => 13f, 1 => 8.5f, 2 => 5.6f, _ => 3.4f }, t1 = ql switch { 0 => 4.5f, 1 => 3f, 2 => 2.1f, _ => 1.3f }, t2 = ql switch { 0 => 1.3f, 1 => .9f, 2 => .62f, _ => .4f }, fd = ql switch { 0 => 1.5f, 1 => 1.8f, 2 => 2.3f, _ => 3f }, shf = s.ShadowFar; bool under = s.Eye.Y < 0; Span<Bit> bits = stackalloc Bit[4];
        for (int i = 0; i < V.Length; i++)
        {
            var v = V[i]; if (v.K == null) continue; ref var b = ref s.B.S[i]; var ship = s.Ships[i]; var h = ship.H; v.Draw = false; Step(s, v, i, ref b, dt); if (!s.Seen[i] || b.S == SState.Fled) continue; var at = s.At[i]; if (b.S == SState.Sunk && !Below(s, v, i, ref at, under)) continue; v.At = at; float R = MathF.Max(h.Rad, h.Top), d = MathF.Max(1, s.Eye.DistanceTo(at.Origin)); v.Dist = d; v.Ppm = pp / d; var mid = at.Origin + at.Basis.Y * (h.Top * .4f); bool see = s.Sees(mid, R + h.Top * .5f), shade = d < shf + R && at.Origin.Y > -h.Top; if (!see && !shade) continue;
            float ppm = pp / MathF.Max(1, d - h.L * .3f); int l = ppm > t0 ? 0 : ppm > t1 ? 1 : ppm > t2 ? 2 : 3; if (v.Lod == l + 1 && ppm < (l == 0 ? t0 : l == 1 ? t1 : t2) * 1.08f) l = v.Lod; v.Lod = l; v.Draw = see;
            bool changed = v.Dirty;
            if (changed) { PackHoles(v, h, s.T); v.RibsReady = false; }
            if (changed || v.Fall || v.Sig != Sig(s, i)) Broken(s, v, i);
            // 断船每截只画一次，最远一档也不能把整船重复画在各截上。大破口按屏幕尺寸筛选。
            bool hurt = v.CutN > 0 || v.MaxR * ppm > .65f || l < 3 && Falling(s, i);
            int o = Dress(s, v, i, ref b, hurt); var set = v.Of; int pn = PiecesOf(s, v, i, ref b, bits); float id = v.Paint * 256 + v.Art;
            if (see)
            {
                if (_frames.Length > 0 && hurt && v.K.Wood && l < 2 && ppm > 5 && ppm * v.MaxR > 3) DrawFrames(v, bits[..pn]);
                _drawn++; var row = hurt ? set.H : set.B; int g = Top(set, l); if (pn > 0) for (int k = 0; k < pn; k++) { ref var z = ref bits[k]; row[g].Add() = new ShipInst(z.T, new(o, z.Lo, z.Hi, id)); if (l < 2 && set.In != null) set.In.Add() = new ShipInst(z.T, new(o, z.Lo, z.Hi, id)); }
                else { row[g].Add() = new ShipInst(at, new(o, 0, 0, id)); if (hurt && l < 2 && set.In != null) set.In.Add() = new ShipInst(at, new(o, 0, 0, id)); }
                bool fine = ppm > t1 * .8f; int sl = fine || set.Sa[1] == null ? 0 : 1; if (set.Sa[sl] != null) Sails(set.Sa[sl], bits[..pn], at, o);
                int rl = fine || set.Rg[1] == null ? 0 : 1; if (set.Rg[rl] != null && d < 5000 * fd && v.BrokeAt < 0 && b.Depth < 3) set.Rg[rl].Add() = new ShipInst(at, new(o, 0, 0, 0)); Lamps(s, v, i, ref b); if (d < 5200 * fd) Flags(s, v, i, ref b);
            }
            if (shade) { int sl = Math.Max(1, ppm > t0 * 1.4f ? 1 : ppm > t1 ? 2 : 3); while (sl > 1 && set.Sh[sl] == null) sl--; if (set.Sh[sl] != null) { if (pn > 0) for (int k = 0; k < pn; k++) set.Sh[sl].Add() = new ShipInst(bits[k].T, new(o, bits[k].Lo, bits[k].Hi, id)); else set.Sh[sl].Add() = new ShipInst(at, new(o, 0, 0, id)); } int q = set.SaSh[1] != null ? 1 : 0; if (set.SaSh[q] != null && b.Sail > .02f) Sails(set.SaSh[q], bits[..pn], at, o); }
        }
        _pool.Flush(); foreach (var q in _sets.Values) foreach (var b in q.All()) b.Flush(); foreach (var r in _frames) r.Flush(); FlagEnd();
    }
    // 同一张帆只在所属桅脚所在的船段绘制，影子也用该船段的姿态。
    static void Sails(Row16<ShipInst> row, ReadOnlySpan<Bit> bits, in Transform3D at, int o)
    {
        if (bits.IsEmpty) row.Add() = new ShipInst(at, new(o, 0, 0, 0));
        else foreach (ref readonly var b in bits) row.Add() = new ShipInst(b.T, new(o, b.Lo, b.Hi, 0));
    }
    static int Top(Set q, int l) { while (l > 0 && q.B[l] == null) l--; return l; }

    // 每条船都要走的：桨、螺旋桨、雷达、舵的转角，看不看得见都走，再看见时不会跳
    void Step(SeaStage s, Vis v, int i, ref ShipSnap b, float dt)
    {
        var h = s.Ships[i].H; float w = MathF.Abs(b.V), oar = MathF.Max(MathF.Abs(b.OarL), MathF.Abs(b.OarR)); if (oar > .02f) v.Oar = (v.Oar + dt * MathF.Tau * Math.Clamp(.26f + .34f * MathF.Min(1, w / 4.2f), .2f, .72f) * MathF.Min(1, .4f + oar)) % MathF.Tau; float r = h.Screws.Length > 0 ? MathF.Max(.4f, h.Screws[0].R) : 1; v.Screw = (v.Screw + dt * Math.Sign(b.V + b.Power * .01f) * MathF.Tau * (w + MathF.Abs(b.Power) * 1.5f) / (1.75f * r)) % MathF.Tau; if (b.RadarOn) v.Radar = (v.Radar + dt * 1.55f) % MathF.Tau; v.Rud = b.Rudder; if (h.OarP.Length > 0) { float hook = Hooked(s, i, out float hs), st1 = v.Sig < 0 || s.T < 1 ? 9 : dt / 3.5f; v.InL += Math.Clamp((hook > 0 && hs > 0 ? 1 : 0) - v.InL, -st1, st1); v.InR += Math.Clamp((hook > 0 && hs < 0 ? 1 : 0) - v.InR, -st1, st1); } float lit = s.Night > .25f && b.S is (SState.Ok or SState.Prize or SState.Struck) ? s.Night * (!v.K.Wood && b.FiredAt > 0 ? 0 : .35f + .65f * MathF.Min(1, b.Engine + .4f)) : 0; v.Lit += (lit - v.Lit) * MathF.Min(1, dt * .5f + (v.Sig < 0 || s.T < 1 ? 1 : 0)); v.Scorch = Math.Clamp(b.Fire * .5f, v.Scorch, .8f);
        // 帆一张张地挂、一张张地收
        if (v.K.Sail[0].IsValid) { Span<float> want = stackalloc float[8]; float q = b.Sail; for (int k = 0; k < 6; k++) want[k] = Math.Clamp((q - v.K.SailAt[k]) / .22f, 0, 1); want[7] = Math.Clamp(q * 1.6f, 0, 1); want[6] = q > .97f && w > 2 ? 1 : 0; if (b.S == SState.Struck) want.Clear(); float st = v.SailInit ? dt / 14 : 9; v.SailInit = true; for (int k = 0; k < 8; k++) v.SailK[k] += Math.Clamp(want[k] - v.SailK[k], -st * 1.3f, st); }
    }

    // 填这条船的一段
    int Dress(SeaStage s, Vis v, int i, ref ShipSnap b, bool hurt)
    {
        var k = v.K; var q = s.Ships[i]; var h = q.H; int holes = k.Fixed + v.BendN, size = holes + (hurt ? Math.Max(1, v.BinN) : 0); int o = _pool.Take(size); var D = _pool.At(o, size); D[0] = new(o + k.OG, o + k.OM, o + k.OP, o + k.OO); D[1] = new(o + k.OS, o + k.OR, o + k.OA, o + holes);
        bool can = b.S is SState.Ok or SState.Prize; float a = can ? 1 : .35f, l = b.OarL, r = b.OarR; float Am(float x) => MathF.Abs(x) < .02f ? .05f : MathF.CopySign(MathF.Min(1, .35f + .75f * MathF.Abs(x)), x); D[2] = new(v.Oar, Am(l) * a, Am(r) * a, MathF.Round(v.BrkL * 63) * 64 + MathF.Round(v.BrkR * 63)); D[3] = new(v.Scorch, v.Lit, MathF.Round(v.InL * 63) * 64 + MathF.Round(v.InR * 63), s.Ships[i].T.Sub && b.Depth < 1.5f ? .6f : 0);
        // 炮座、发射架
        for (int g = 0; g < k.Groups; g++)
        {
            ref var t = ref k.Tags[g]; int m = g < h.ByGroup.Length ? h.ByGroup[g] : -1; if (m < 0) { D[k.OG + g * 2] = new(t.P.X, t.P.Y, t.P.Z, t.Fwd); D[k.OG + g * 2 + 1] = new(t.Yaw, t.El, 0, 0); continue; }
            ref readonly var d = ref h.Mounts[m]; ref var e = ref s.B.M[q.MO + m]; float yaw = t.Yaw, el = t.El; if (d.K != MountK.Vls) s.Mount(q.MO + m, out yaw, out el); float ago = s.T - e.FiredAt * SeaC.DT, rc = 0, cal = d.Gun >= 0 ? s.Db.Guns[d.Gun].Cal * .001f : 0;
            if (cal > 0 && e.FiredAt > 0 && ago >= 0) { if (d.K is MountK.Port) { float full = MathF.Min(1.5f, 6.5f * cal + .35f), x = ago < .22f ? ago / .22f : e.Load < .86f ? 1 : Math.Clamp((1 - e.Load) / .14f, 0, 1); rc = -full * x; } else { float full = MathF.Min(1.35f, cal * (cal > .12f ? 2.6f : 1.6f)), back = cal > .2f ? 2.2f : cal > .09f ? .8f : .12f; rc = ago < .1f ? full * ago / .1f : full * MathF.Max(0, 1 - (ago - .1f) / back); } }
            float st = e.S == MState.Gone ? 2 : e.S == MState.Out ? .85f : 0; if (st < 2 && d.On >= 0 && s.B.Parts[s.B.PartAt[i] + d.On].Down == 2) st = 2; D[k.OG + g * 2] = new(d.P.X, d.P.Y, d.P.Z, d.Fwd); D[k.OG + g * 2 + 1] = new(yaw, el, rc, st);
        }
        // 桅
        for (int m = 0; m < k.Masts.Length; m++)
        {
            ref var e = ref k.Masts[m]; float low = 0, top = 0, dir = 0, tear = 0, gone = 0, limp = 0; if (m < h.Masts.Length) { ref var w = ref s.B.Masts[s.B.MastAt[i] + m]; dir = w.Fall; tear = 1 - w.SailK; float ago = s.T - w.At * SeaC.DT; if (w.Down > 0) { float at = w.Down == 2 ? e.Stump : e.Cap, len = MathF.Max(2, e.H - at), fin = MathF.PI / 2 + MathF.Asin(Math.Clamp((at + .4f) / len, .02f, .8f)), x = Math.Clamp(ago / (1.4f + .28f * MathF.Sqrt(len) * 2), 0, 1), ang = fin * x * x * (1 + .06f * MathF.Sin(MathF.Min(ago, 12) * 2.2f) * x); if (w.Down == 2) { low = ang; if (ago > HangT) gone = 2; else { tear = .3f; limp = Math.Clamp((ago - 1) / 5, 0, 1); } } else { top = ang; if (ago > HangT) gone = 1; } } }
            if (v.Unseated?[m] is > 0 and var dropped && low == 0)
            {
                float t = MathF.Max(0, s.T - dropped);
                float fall = Math.Clamp(t / (1.2f + .40f * MathF.Sqrt(MathF.Max(e.H - e.Stump, 1))), 0, 1);
                low = 1.72f * fall * fall;
                dir = (m + i) % 2 == 0 ? 1.27f : -1.36f;
                limp = fall; tear = MathF.Max(tear, fall * .6f);
                if (t > HangT) gone = 3;
            }
            if (k.MastOn[m] >= 0 && s.B.Parts[s.B.PartAt[i] + k.MastOn[m]].Down == 2) gone = 3; D[k.OM + m * 3] = new(e.X, e.Z, e.Stump, e.Cap); D[k.OM + m * 3 + 1] = new(low, top, e.Yards || k.Sail[0].IsValid ? b.Brace : 0, gone); D[k.OM + m * 3 + 2] = new(dir, dir, tear, limp);
        }
        if (h.Corvus >= 0) { ref var c = ref k.Corv; float fall = Hooked(s, i, out float side); v.Corvus += Math.Clamp(fall - v.Corvus, -.02f, .04f); D[k.OM + h.Corvus * 3] = new(c.X, c.Y, c.Z, 1e3f); D[k.OM + h.Corvus * 3 + 1] = new(v.Corvus * 1.35f, 0, 0, 0); D[k.OM + h.Corvus * 3 + 2] = new(side * MathF.PI / 2, 0, 0, 0); }
        v.Part.CopyTo(D[k.OP..]); for (int g = 0; g < h.OarP.Length; g++) { ref readonly var e = ref h.OarP[g]; D[k.OO + g] = new(e.P.X, e.P.Y, e.P.Z, v.NoOar?[g] == true ? -1000 : e.Phase); }
        for (int g = 0; g < h.Screws.Length; g++) { ref readonly var e = ref h.Screws[g]; D[k.OS + g] = new(e.P.X, e.P.Y, e.P.Z, v.Screw * (e.Dir == 0 ? 1 : e.Dir)); } for (int g = 0; g < h.Rudders.Length; g++) { var e = h.Rudders[g]; D[k.OR + g] = new(e.X, e.Y, e.Z, -Math.Clamp(v.Rud, -1, 1) * .58f); }
        float aim = k.Main >= 0 ? s.B.M[q.MO + k.Main].Yaw : 0; for (int g = 0; g < h.Radars.Length; g++) { ref readonly var e = ref h.Radars[g]; float st = e.Part >= 0 && e.Part < h.Parts.Length ? s.B.Parts[s.B.PartAt[i] + e.Part].Down : 0; D[k.OA + g * 2] = new(e.P.X, e.P.Y, e.P.Z, e.K == 1 ? st > 0 ? g : v.Radar * (1 - .13f * (g % 3)) + g * 1.3f : aim); D[k.OA + g * 2 + 1] = new(e.Mast, st == 1 ? .8f : st, 0, 0); }
        // 帆：各种挂出几成；横帆、纵帆鼓多少，抖不抖
        var sk = v.SailK; D[k.OF] = new(sk[0], sk[1], sk[2], sk[3]); D[k.OF + 1] = new(sk[4], sk[5], sk[6], sk[7]); float wk = new Vector2(s.Wind.X, s.Wind.Z).Length(), f = M0.Wrap(MathF.Atan2(s.Wind.X, s.Wind.Z) - s.At[i].Basis.GetEuler().Y), fl = MathF.Cos(f - b.Brace), w9 = Math.Clamp(wk / 4.6f, .35f, 1.25f); D[k.OF + 2] = new(Math.Clamp(fl * 2.2f, -.55f, 1) * w9, MathF.Sin(f) * w9, MathF.Abs(fl) < .12f ? 1 : 0, Math.Clamp(wk / 8, .2f, 1.2f));
        if (v.BendN > 0) v.Bent.AsSpan(0, v.BendN).CopyTo(D[(k.OF + 3)..]);
        // 从破洞表的前一格倒着数，每部升降机一格，和飞机共用同一帧的高度。
        if (h.Fly is { } fly) for (int j = 0; j < fly.Lifts.Length; j++) D[holes - 1 - j] = new(LiftDepth(s, i, j), 0, 0, 0);
        if (hurt)
        {
            if (v.BinN == 0) D[holes] = default;
            else v.Bins.AsSpan(0, v.BinN).CopyTo(D[holes..]);
        }
        return o;
    }
    static bool Falling(SeaStage s, int i) { int a = s.B.MastAt[i]; for (int m = 0; m < s.Ships[i].H.Masts.Length; m++) if (s.B.Masts[a + m].Down == 2 && s.T - s.B.Masts[a + m].At * SeaC.DT < HangT) return true; return false; }
    const float HangT = 75; // 倒下的桅拖在船边多久才被砍掉
    static float Hooked(SeaStage s, int i, out float side) { side = 1; for (int k = 0; k < s.B.LinkN; k++) { ref var l = ref s.B.Links[k]; if (l.Dead || l.A != i && l.B != i) continue; float x = l.A == i ? l.Pa.X : l.Pb.X; side = x >= 0 ? 1 : -1; return 1; } return 0; }

    public void Unload(SeaStage s) { _stub?.Unload(s); FlagFree(); FreeFrames(); foreach (var q in _sets.Values) { foreach (var b in q.All()) b.Free(); if (q.Art.IsValid) RenderingServer.FreeRid(q.Art); } _sets.Clear(); foreach (var m in _tex) RenderingServer.FreeRid(m); _tex.Clear(); if (_paints.IsValid) RenderingServer.FreeRid(_paints); _pool?.Free(); foreach (var k in _kinds.Values) k.Release(); _kinds.Clear(); }
}
