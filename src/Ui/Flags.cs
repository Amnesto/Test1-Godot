using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 自定义编队：每支部队只在一个队里，队里的次序就是卡片的次序。规则同网页版 grp.js
public sealed class Groups
{
    public sealed class G { public string Name; public readonly List<int> Ids = []; public bool Own; } static readonly string[] Cn = ["一", "二", "三", "四", "五", "六", "七", "八", "九", "十", "十一", "十二", "十三", "十四", "十五", "十六"];
    readonly Play P; public readonly List<G> L = []; readonly List<G> _base = []; public int Ver; int _lp = -1; double _lt; public Groups(Play p) { P = p; if (p.Obs) return; var F = p.S.Setup.Factions[p.Me].Units; int o = p.U.First(u => u.Fac == p.Me).Id; string By(Unit u) => p.Tale != null ? F[u.Id - o].Group ?? "" : Txt.ClassName(u.K); foreach (var g in p.U.Where(u => u.Fac == p.Me).GroupBy(By).OrderBy(g => p.Tale != null ? g.Key == "将领" ? 1 : 0 : g.Min(u => Txt.ClassRank(u.K)))) { var q = new G { Name = g.Key }; q.Ids.AddRange(g.Select(u => u.Id)); _base.Add(q); } Reset(); }
    G Copy(G g) { var q = new G { Name = g.Name, Own = g.Own }; q.Ids.AddRange(g.Ids); return q; }
    public void Reset() { L.Clear(); foreach (var g in _base) L.Add(Copy(g)); Ver++; } public IEnumerable<int> Order => L.SelectMany(g => g.Ids);
    void Changed() { L.RemoveAll(g => g.Ids.Count == 0); Ver++; } void Out(List<int> ids) { foreach (var g in L) g.Ids.RemoveAll(ids.Contains); } List<int> Sorted() => Order.Where(P.Sel.Contains).ToList();
    public void Create() { var ids = Sorted(); if (ids.Count == 0) { P.Msg("先选中要编在一起的部队", ' '); return; } int n = 0; while (n < 15 && L.Any(g => g.Name == "编队" + Cn[n])) n++; Out(ids); var q = new G { Name = "编队" + Cn[n], Own = true }; q.Ids.AddRange(ids); L.Add(q); Changed(); int i = L.IndexOf(q); P.Msg($"{ids.Count} 支编成「{q.Name}」" + (i < 9 ? $"，按 Shift+{i + 1} 选回来" : ""), 'g'); }
    // Ctrl 加数字：编进第 d 队；没有这一队就新编一队
    public void Put(int d) { var ids = Sorted(); if (ids.Count == 0) return; if (d > L.Count) { Create(); return; } var g = L[d - 1]; var add = ids.Where(i => !g.Ids.Contains(i)).ToList(); if (add.Count == 0) return; Out(add); g.Ids.AddRange(add); string n = g.Name; Changed(); P.Msg($"{add.Count} 支编入「{n}」", 'g'); }
    public void Take(int d) { if (d > L.Count) return; Pick(L[d - 1]); }
    // 选整队；0.38 秒内连按两下镜头过去
    public void Pick(G g) { int i = L.IndexOf(g); var live = g.Ids.FindAll(P.Live); if (_lp == i && P.Now - _lt < .38 && live.Count > 0) P.Focus(live[0]); _lp = i; _lt = P.Now; P.Sel.Clear(); foreach (var k in live) P.Sel.Add(k); P.Did("sel"); P.Hud.Dirty(); }
    public void Free(G g) { var ids = new List<int>(g.Ids); g.Ids.Clear(); foreach (var b in _base) { var m = ids.Where(b.Ids.Contains).ToList(); if (m.Count == 0) continue; var t = L.Find(q => !q.Own && q.Name == b.Name); if (t == null) L.Add(t = new G { Name = b.Name }); t.Ids.AddRange(m); t.Ids.Sort((x, y) => b.Ids.IndexOf(x) - b.Ids.IndexOf(y)); } Changed(); }
    public void Name(G g, string n) { n = n.Trim(); if (n.Length > 10) n = n[..10]; if (n != "") { g.Name = n; g.Own = true; } Ver++; }
    // 拖卡片：放进 g 的第 at 位；g 为空就单独成一队
    public void Drop(List<int> ids, G g, int at) { if (g == null) { P.Sel.Clear(); foreach (var i in ids) P.Sel.Add(i); Create(); return; } int before = g.Ids.Take(Math.Clamp(at, 0, g.Ids.Count)).Count(i => !ids.Contains(i)); Out(ids); g.Ids.InsertRange(Math.Min(before, g.Ids.Count), ids); Changed(); }
    public G Of(int u) => L.Find(g => g.Ids.Contains(u)); public bool Whole(G g) { if (P.Sel.Count == 0) return false; int n = 0; foreach (var i in g.Ids) if (P.Live(i)) { if (!P.Sel.Contains(i)) return false; n++; } return n > 0 && n == P.Sel.Count; }
}

// 部队头顶的旗标：每支一个画布项，内容变了才重画，每帧只挪位置
public sealed class Flags
{
    struct F { public Rid I; public int Key; public bool On; public float Off, X, Y, W; public int Chip; public string ChipS; public float ChipT; }
    readonly Play P; readonly F[] _f; Rid _root; readonly List<(float x, float y, int i, float d)> _l = []; readonly List<(float x, float y, float w)> _put = []; public int Shown; static readonly Comparison<(float x, float y, int i, float d)> ByY = (a, b) => b.y.CompareTo(a.y);
    public Flags(Play p, Control host) { P = p; _f = new F[p.U.Length]; _root = RenderingServer.CanvasItemCreate(); RenderingServer.CanvasItemSetParent(_root, host.GetCanvasItem()); RenderingServer.CanvasItemSetDrawBehindParent(_root, true); for (int i = 0; i < _f.Length; i++) { ref var f = ref _f[i]; f.I = RenderingServer.CanvasItemCreate(); RenderingServer.CanvasItemSetParent(f.I, _root); RenderingServer.CanvasItemSetVisible(f.I, false); f.Key = -1; } }
    public void Free() { foreach (var f in _f) RenderingServer.FreeRid(f.I); RenderingServer.FreeRid(_root); }
    public void Chip(int u, string t) { ref var f = ref _f[u]; f.ChipS = t; f.ChipT = (float)P.Now + 2.6f; f.Chip = f.Chip % 63 + 1; }
    public void Visible(bool on) => RenderingServer.CanvasItemSetVisible(_root, on);
    // 点在哪支部队的旗标上
    public int At(Vector2 m) { int best = -1; float bd = 1e9f; for (int i = 0; i < _f.Length; i++) { ref var f = ref _f[i]; if (!f.On || m.X < f.X - f.W / 2 - 1 || m.X > f.X + f.W / 2 + 1 || m.Y < f.Y - 26 || m.Y > f.Y + 2) continue; float d = MathF.Abs(m.X - f.X) + MathF.Abs(m.Y - f.Y + 12); if (d < bd) { bd = d; best = i; } } return best; }

    readonly ProjectileMarks _missiles = new();
    internal int MissileCount => _missiles.Count;
    void Missiles()
    {
        if (_missiles.Count != 0) { RenderingServer.CanvasItemClear(_root); _missiles.Clear(); }
        var fx = P.S.Part<Era.View.FxPart>();
        if (fx == null) return;
        var r = P.Rig;
        foreach (var (pos, fac) in fx.MissileMarks)
        {
            var p = r.Proj(pos);
            if (p.Z <= 0 || p.X < 0 || p.X > r.Size.X || p.Y < 0 || p.Y > r.Size.Y) continue;
            _missiles.Add(new Vector2(p.X, p.Y - 4), 5.5f, P.Col(fac));
        }
        _missiles.Draw(_root);
    }

    public void Step(float dt)
    {
        Missiles();
        var S = P.S; var R = P.Rig; bool all = Prefs.Banners; float D = R.D, W = R.Size.X, H = R.Size.Y; _l.Clear(); Shown = 0; float now = (float)P.Now;
        for (int i = 0; i < _f.Length; i++)
        {
            ref var f = ref _f[i]; bool sel = P.Sel.Contains(i), on = P.Live(i) && S.Shown(i) && (all && (D >= 26 || P.Hov == i) || sel) && P.Anchor(i, out _); bool edge = false; float ang = 0; if (on) { P.Anchor(i, out var a); a.Y += D * .012f; var p = R.Proj(a); bool plane = P.U[i].Cls == Cls.Air && !P.U[i].K.Hel; if (plane && R.Edge(a, 48, 118, 48, 250, out var e, out ang)) { edge = true; p = new Vector3(e.X, e.Y, 1); } on = p.Z > 0 && p.X > -30 && p.X < W + 30 && p.Y > -10 && p.Y < H + 14; if (on && Hidden(p.X, p.Y, f.W)) on = false; if (on) { if (edge) { Place(ref f, i, p.X, p.Y, ang, true, now); continue; } _l.Add((p.X, p.Y, i, p.Z)); } }
            if (!on && f.On) { f.On = false; f.Off = 0; RenderingServer.CanvasItemSetVisible(f.I, false); }
        }
        // 叠在一起的往上让，从屏幕下面的开始排
        _l.Sort(ByY); _put.Clear(); foreach (var (x, y0, i, _) in _l) { ref var f = ref _f[i]; float y = y0, w = MathF.Max(44, f.W); for (int k = 0; k < 9; k++) { bool hit = false; foreach (var o in _put) if (MathF.Abs(o.x - x) < (o.w + w) / 2 + 2 && MathF.Abs(o.y - y) < 27) { y = o.y - 27; hit = true; break; } if (!hit) break; } _put.Add((x, y, w)); if (y != y0 && Hidden(x, y, f.W)) { if (f.On) { f.On = false; f.Off = 0; RenderingServer.CanvasItemSetVisible(f.I, false); } continue; } float off = y - y0; f.Off = f.On ? f.Off + (off - f.Off) * (1 - MathF.Exp(-dt * 14)) : off; Place(ref f, i, x, y0 + f.Off, 0, false, now); }
    }
    bool Hidden(float x, float y, float w) { w = MathF.Max(44, w) - 10; return P.Hud != null && P.Hud.Under(new Rect2(x - w / 2, y - 21, w, 15)); } // 牌子的字有一点压在面板底下就不画，免得和面板上的字搅在一起
    void Place(ref F f, int i, float x, float y, float ang, bool edge, float now)
    {
        Shown++; float k = Look.Scale; f.X = MathF.Round(x * k) / k; f.Y = MathF.Round(y * k) / k; int key = Key(i, ref f, edge ? 1 + (int)(M0.Wrap(ang) / MathF.Tau * 24 + 24.5f) % 24 : 0, now); if (key != f.Key || !f.On) { if (key != f.Key) { f.Key = key; Draw(ref f, i, edge ? ang : float.NaN, now); } if (!f.On) { f.On = true; RenderingServer.CanvasItemSetVisible(f.I, true); } } RenderingServer.CanvasItemSetTransform(f.I, new Transform2D(0, new Vector2(f.X, f.Y))); RenderingServer.CanvasItemSetZIndex(f.I, P.Sel.Contains(i) ? 2 : P.Hov == i ? 3 : 0);
    }
    static char State(Play P, int i) { ref var q = ref P.S.B.U[i]; var K = P.U[i].K; if (q.State == UState.Rout) return 'r'; if (K.Cls == Cls.Air) return ' '; if (q.Veh >= 0) { var v = P.S.B.Vehs[q.Veh]; return v.Burning ? 'f' : v.Immobile ? 'i' : q.Ammo < 6 && q.Low ? 'a' : ' '; } if (q.Engaged) return 'm'; if (q.Pinned) return 'p'; if (q.Low || q.Spent) return 'a'; if (q.Morale < (K.Modern ? 30 : 34)) return 'l'; return !K.Modern && q.Fat > .72f ? 't' : ' '; }
    int Key(int i, ref F f, int dir, float now) { ref var q = ref P.S.B.U[i]; int n = P.U[i].Cls == Cls.Air ? Planes(i) : q.N; bool chip = f.ChipT > now; int k = n; k = k * 31 + (int)(Math.Clamp(q.Morale / MathF.Max(1, q.MoraleMax), 0, 1) * 20); k = k * 31 + State(P, i); k = k * 7 + (P.Sel.Contains(i) ? 1 : 0) + (P.Hov == i ? 2 : 0) + (P.Hit.Length > i && P.Hit[i] ? 4 : 0); k = k * 67 + (chip ? f.Chip : 0); return (k * 31 + dir) & 0x7fffffff; }
    int Planes(int i) { ref var q = ref P.S.B.U[i]; int n = 0; for (int k = q.AirO; k < q.AirO + q.AirN; k++) if (!P.S.B.Planes[k].Dead && !P.S.B.Planes[k].Gone) n++; return n; }
    void Draw(ref F f, int i, float ang, float now)
    {
        var u = P.U[i]; ref var q = ref P.S.B.U[i]; var ci = f.I; RenderingServer.CanvasItemClear(ci); int n = u.Cls == Cls.Air ? Planes(i) : q.N; var t = Txt.Digits(n); bool one = u.Cls is Cls.Veh || u.Cls == Cls.Air && n <= 1, sel = P.Sel.Contains(i), hit = P.Hit.Length > i && P.Hit[i], hov = P.Hov == i; float tw = one ? 0 : MathF.Ceiling(Look.Bold.GetStringSize(Lang.T(t), HorizontalAlignment.Left, -1, 13).X); char st = State(P, i); float w = 26 + (one ? 0 : tw + 5) + (st != ' ' ? 18 : 0), x = -MathF.Round(w / 2), y = -25; f.W = w; bool rout = q.State == UState.Rout; var col = P.Col(u.Fac); var bg = col.Lerp(new Color("14130f"), rout ? .62f : .24f); bg.A = rout ? .72f : .95f; var ink = Look.On(bg);
        void R(float a, float b, float c, float d, Color e) => RenderingServer.CanvasItemAddRect(ci, new Rect2(a, b, c, d), e); if (sel || hit) { var c = sel ? Colors.White : Look.Orange; R(x - 2, y - 2, w + 4, 27, c); } else if (hov) R(x - 1, y - 1, w + 2, 25, new Color(1, 1, 1, .7f)); if (sel && hit) R(x - 2, y + 23, w + 4, 2, Look.Orange);
        R(x, y, w, 18, bg); R(x, y + 18, w, 5, new Color(.07f, .065f, .05f, .95f)); Ico.Get(Ico.Of(u.K), 16).DrawRect(ci, new Rect2(x + 5, y + 1, 16, 16), false, ink); if (!one) Look.Bold.DrawString(ci, new Vector2(x + 25, y + 14), Lang.T(t), HorizontalAlignment.Left, -1, 13, ink);
        if (st != ' ') { R(x + w - 18, y, 18, 18, new Color(.07f, .065f, .05f, .55f)); Ico.Get(st switch { 'r' => "s_rout", 'p' => "s_pin", 'a' => "s_ammo", 'm' => "s_melee", 't' => "s_tired", 'f' => "s_low", _ => "s_low" }, 14).DrawRect(ci, new Rect2(x + w - 16, y + 2, 14, 14), false, st is 'r' or 'f' or 'l' ? Look.StX : st == 't' ? Look.Ink : Look.StW); }
        float str = u.Cls == Cls.Veh && q.Veh >= 0 ? P.S.B.Vehs[q.Veh].Hp : u.Cls == Cls.Air ? 1 : (float)q.N / Math.Max(1, q.N0); R(x, y + 18, w * Math.Clamp(str, 0, 1), 2, new Color(1, 1, 1, .78f)); if (u.Cls is not (Cls.Air or Cls.Veh)) R(x, y + 20, w * Math.Clamp(q.Morale / MathF.Max(1, q.MoraleMax), 0, 1), 3, Look.Morale(q.Morale)); else R(x, y + 20, w, 3, bg);
        if (float.IsFinite(ang)) { var (s, c) = MathF.SinCos(ang); var o = new Vector2(0, y + 11) + new Vector2(s, -c) * (w / 2 + 12); var a = new Vector2(s, -c) * 8; var b = new Vector2(c, s) * 6; RenderingServer.CanvasItemAddTriangleArray(ci, [0, 1, 2], [o + a, o + b - a * .3f, o - b - a * .3f], [Look.Ink, Look.Ink, Look.Ink]); } else RenderingServer.CanvasItemAddTriangleArray(ci, [0, 1, 2], [new Vector2(-4, y + 23), new Vector2(4, y + 23), new Vector2(0, y + 27)], [bg, bg, bg]);
        if (f.ChipT > now) { float cw = MathF.Ceiling(Look.Sans.GetStringSize(Lang.T(f.ChipS), HorizontalAlignment.Left, -1, 12).X); R(-cw / 2 - 5, y - 19, cw + 10, 16, new Color(.35f, .09f, .06f, .92f)); Look.Sans.DrawString(ci, new Vector2(-cw / 2, y - 7), Lang.T(f.ChipS), HorizontalAlignment.Left, -1, 12, new Color("ffd9cc")); }
    }
}
