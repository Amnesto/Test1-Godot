using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 船头顶的名牌：每条船一个画布项，内容变了才重画，每帧只挪位置。远处的只留一小截色条。另有一项每帧重画：鱼雷导弹的小三角、射界上的字
public sealed class SeaTags
{
    struct F { public Rid I; public int Key; public bool On, Full, Want; public byte Rank; public float Off, X, Y, W, Cx, Cy; } readonly SeaPlay P; readonly SeaHud H; readonly F[] _f; F[] _w = new F[24]; readonly F[] _g; readonly Rid _root, _over; readonly string[] _n; readonly float[] _nw; readonly List<(float x, float y, int i)> _l = []; readonly List<(float x, float y, float w)> _put = []; public int Shown;
    Vector2[] _tp = new Vector2[300]; Color[] _tc = new Color[300]; int[] _ti = new int[300]; const float Th = 17, Bh = 3;
    public SeaTags(SeaPlay p, SeaHud host)
    {
        P = p; H = host; int n = p.S.Ships.Length; _f = new F[n]; _g = new F[n]; _n = new string[n]; _nw = new float[n]; _kn = new byte[n]; _root = RenderingServer.CanvasItemCreate(); RenderingServer.CanvasItemSetParent(_root, host.GetCanvasItem()); RenderingServer.CanvasItemSetDrawBehindParent(_root, true); RenderingServer.CanvasItemSetZIndex(_root, -4); for (int i = 0; i < n; i++) { _f[i].I = Item(); _g[i].I = Item(); _f[i].Key = _g[i].Key = -1; _kn[i] = 255; Named(i); } for (int i = 0; i < _w.Length; i++) { _w[i].I = Item(); _w[i].Key = -1; } _over = Item(); RenderingServer.CanvasItemSetVisible(_over, true); RenderingServer.CanvasItemSetZIndex(_over, 1);
    }
    Rid Item() { var r = RenderingServer.CanvasItemCreate(); RenderingServer.CanvasItemSetParent(r, _root); RenderingServer.CanvasItemSetVisible(r, false); return r; }
    public void Free() { foreach (var f in _f.Concat(_g).Concat(_w)) RenderingServer.FreeRid(f.I); RenderingServer.FreeRid(_over); RenderingServer.FreeRid(_root); } public void Visible(bool on) => RenderingServer.CanvasItemSetVisible(_root, on);
    // 鼠标点在哪块牌子上。听来的、雷达上的点得中那块小灰牌和圈心，下令追的就是这个消息；真船在哪不说
    public void At(Vector2 m, out int ship, out int wing)
    {
        ship = wing = -1; float bd = 1e9f; for (int i = 0; i < _f.Length; i++) { ref var f = ref _f[i]; if (!f.On || m.X < f.X - f.W / 2 - 1 || m.X > f.X + f.W / 2 + 1 || m.Y < f.Y - (f.Full ? Th + Bh + 2 : 9) || m.Y > f.Y + 3) continue; float d = MathF.Abs(m.X - f.X) + MathF.Abs(m.Y - f.Y + 9); if (d < bd) { bd = d; ship = i; } }
        for (int i = 0; i < _g.Length; i++) { ref var g = ref _g[i]; if (!g.On) continue; bool plate = g.Full && MathF.Abs(m.X - g.X) < g.W / 2 + 1 && m.Y > g.Y - 26 && m.Y < g.Y - 7; if (!plate && m.DistanceTo(new Vector2(g.Cx, g.Cy)) > 9) continue; float d = 4 + MathF.Abs(m.X - g.X) + MathF.Abs(m.Y - g.Y + 16); if (d < bd) { bd = d; ship = i; } }
        for (int i = 0; i < _w.Length && i < P.WingN; i++) { ref var f = ref _w[i]; if (!f.On || m.X < f.X - f.W / 2 || m.X > f.X + f.W / 2 || m.Y < f.Y - Th - 2 || m.Y > f.Y + 2) continue; float d = MathF.Abs(m.X - f.X) + MathF.Abs(m.Y - f.Y + 9); if (d < bd) { bd = d; ship = -1; wing = i; } }
    }
    bool Proj(Vector3 p, out Vector2 s) { var c = P.Rig.Cam; s = default; if (c.IsPositionBehind(p)) return false; s = c.UnprojectPosition(p); return s.X > -60 && s.Y > -30 && s.X < P.Rig.Size.X + 60 && s.Y < P.Rig.Size.Y + 40; }

    public void Step(float dt)
    {
        // 选了一大片时不给每条都写名字，白边色条已经看得出选了谁
        var S = P.S; var R = P.Rig; bool all = Prefs.Banners, few = P.Sel.Count <= 12; _l.Clear(); _put.Clear(); Shown = 0; float D = R.D; var eye = R.Cam.GlobalPosition; bool far = false; int vis = 0; for (int i = 0; i < _f.Length; i++) if (S.Seen[i] && P.Afloat(i)) vis++; far = vis < 26;
        for (int i = 0; i < _f.Length; i++)
        {
            bool want = false; ref var f = ref _f[i]; bool sel = P.Sel.Contains(i), hov = P.Hov == i, on = (all || sel || hov) && P.Afloat(i) && S.Seen[i] && !(S.B.S[i].S == SState.Scuttled && S.B.S[i].Sink > .9f); Vector2 p = default; if (on) { var s = S.Ships[i]; var a = S.At[i].Origin; a.Y += MathF.Min(s.H.Top, 60) + 2 + D * .010f; if (R.Under) a.Y = S.At[i].Origin.Y + s.H.Fb + 2; on = Proj(a, out p); if (on) { Named(i); float d = eye.DistanceTo(a), L = s.T.L; bool full = sel && few || hov || L >= 20 && _kn[i] >= 3 && S.Host.Battle.Fac[P.Own0[i]].Flag == i && d < 9000 || d < (L < 20 ? 260 : L > 125 ? 9000 : 900) || far && d < 2600; want = full; } }
            if (!on) { if (f.On) { f.On = false; f.Off = 0; RenderingServer.CanvasItemSetVisible(f.I, false); } continue; } f.Want = want; f.Rank = (byte)(hov ? 0 : _kn[i] >= 3 && S.Host.Battle.Fac[P.Own0[i]].Flag == i ? 1 : 2); _l.Add((p.X, p.Y, i));
        }
        // 叠在一起的往上让，指着的原地不动（一动就从鼠标底下跑开，来回闪），旗舰其次，别的从屏幕下面的开始排。要让出三四层还没地方的，先缩成一截色条，镜头近了再写名字
        // 上一刻写着名字的先挑，镜头微微动一下不会互相抢位子
        _l.Sort(_ord ??= Ord); for (int pass = 0; pass < 3; pass++) foreach (var (x, y0, i) in _l)
        {
            ref var f = ref _f[i]; if (f.Rank != pass) continue; float y = pass == 0 && f.On ? y0 + f.Off : y0, w0 = _nw[i] + 16 + (S.B.S[i].Fire > .15f ? 17 : 0); if (f.Want) { float step = Th + Bh + 2, top = step * (pass == 1 ? 9 : f.Full ? 4.2f : 3.2f); bool hit = pass > 0; for (int k = 0; k < 12 && hit && y0 - y <= top; k++) { hit = false; foreach (var o in _put) if (MathF.Abs(o.x - x) < (o.w + w0) / 2 + 2 && MathF.Abs(o.y - y) < step) { y = o.y - step - .05f; hit = true; break; } } f.Full = pass < 2 || !hit && y0 - y <= top; if (f.Full) _put.Add((x, y, w0)); else y = y0; } else f.Full = false; Draw(ref f, i, P.Sel.Contains(i), P.Hov == i);
            if (Hidden(x, y, f.W, f.Full)) { if (f.On) { f.On = false; f.Off = 0; RenderingServer.CanvasItemSetVisible(f.I, false); } continue; } float off = y - y0; f.Off = f.On ? f.Off + (off - f.Off) * (1 - MathF.Exp(-dt * 14)) : off; Place(ref f, x, y0 + f.Off, !f.Full ? 0 : P.Hov == i ? 3 : P.Sel.Contains(i) ? 2 : 1); Shown++;
        }
        Ghosts(dt); Wings(all); Over(eye);
    }
    Comparison<(float x, float y, int i)> _ord; int Ord((float x, float y, int i) a, (float x, float y, int i) b) { bool p = _f[a.i].On && _f[a.i].Full, q = _f[b.i].On && _f[b.i].Full; if (p != q) return p ? -1 : 1; int c = p ? (b.y + _f[b.i].Off).CompareTo(a.y + _f[a.i].Off) : b.y.CompareTo(a.y); return c != 0 ? c : a.i.CompareTo(b.i); }
    // 整层压在最底下（−4），里面再分先后：弹出来的窗口、面板永远盖得住牌子
    // 自检用：现在有几对写着字的牌子压在一起
    public int Clash() { int n = 0; bool Hit(in F a, float ah, float ab, in F b, float bh, float bb) => MathF.Abs(a.X - b.X) < (a.W + b.W) / 2 - 1 && a.Y - ah < b.Y - bb - 1 && b.Y - bh < a.Y - ab - 1; for (int i = 0; i < _f.Length; i++) for (int j = 0; j < _f.Length; j++) { if (i < j && _f[i].On && _f[i].Full && _f[j].On && _f[j].Full && Hit(_f[i], Th + Bh, 0, _f[j], Th + Bh, 0)) n++; if (i < j && _g[i].On && _g[i].Full && _g[j].On && _g[j].Full && Hit(_g[i], 25, 8, _g[j], 25, 8)) n++; if (_f[i].On && _f[i].Full && _g[j].On && _g[j].Full && Hit(_f[i], Th + Bh, 0, _g[j], 25, 8)) n++; } return n; }
    bool Hidden(float x, float y, float w, bool full) => H.Under(new Rect2(x - w / 2 + 3, y - (full ? 17 : 6), w - 6, full ? 15 : 4));
    void Place(ref F f, float x, float y, int z) { float k = Look.Scale; f.X = MathF.Round(x * k) / k; f.Y = MathF.Round(y * k) / k; if (!f.On) { f.On = true; RenderingServer.CanvasItemSetVisible(f.I, true); } RenderingServer.CanvasItemSetTransform(f.I, new Transform2D(0, new Vector2(f.X, f.Y))); RenderingServer.CanvasItemSetZIndex(f.I, z); }
    // 牌子上写什么：认出是哪一条才写船名、标旗舰，只认出是哪一型就写哪一型
    readonly byte[] _kn; void Named(int i) { byte k = P.S.SeeAll || P.Friend(i) ? (byte)3 : (byte)Math.Min((int)P.Know(i).Known, 3); if (k == _kn[i]) return; _kn[i] = k; _f[i].Key = -1; _n[i] = k >= 3 ? (P.S.Host.Battle.Fac[P.Own0[i]].Flag == i ? "★" : "") + SeaTxt.Short(P.S.Ships[i].Name) : P.ShipName(i); _nw[i] = MathF.Ceiling(Look.Bold.GetStringSize(_n[i], HorizontalAlignment.Left, -1, 12).X); }
    static void Rect(Rid ci, float a, float b, float c, float d, Color e) => RenderingServer.CanvasItemAddRect(ci, new Rect2(a, b, c, d), e);
    void Draw(ref F f, int i, bool sel, bool hov)
    {
        ref var q = ref P.S.B.S[i]; bool dead = q.S != SState.Ok, fire = q.Fire > .15f; int key = (sel ? 1 : 0) + (hov ? 2 : 0) + (dead ? 4 : 0) + (fire ? 8 : 0) + (f.Full ? 16 : 0) + (q.Own << 6) + ((int)(Math.Clamp(q.Heart, 0, 1) * 24) << 10); if (key == f.Key) return; f.Key = key; var ci = f.I; RenderingServer.CanvasItemClear(ci); var col = P.Col(q.Own); float h = Math.Clamp(q.Heart, 0, 1); var hc = h > .55f ? Look.Ok : h > .2f ? Look.Warn : Look.Hot;
        if (!f.Full) { f.W = 22; var c = dead ? new Color(.45f, .45f, .43f, .6f) : new Color(col.Lerp(Colors.White, .12f), .95f); Rect(ci, -12, -7, 24, 8, sel ? Colors.White : new Color(.06f, .06f, .05f, dead ? .35f : .8f)); Rect(ci, -11, -6, 22, 4, c); if (!dead) Rect(ci, -11, -2, 22 * h, 2, hc); if (fire && !dead) Rect(ci, 7, -6, 4, 4, Look.Orange); return; }
        string name = _n[i]; float w = _nw[i] + 12 + (fire && !dead ? 17 : 0), x = -MathF.Round(w / 2), y = -(Th + Bh); f.W = w; var bg = dead ? new Color(.30f, .30f, .28f, .62f) : col.Lerp(new Color("14130f"), .24f) with { A = .93f }; var ink = dead ? new Color(.85f, .83f, .78f, .7f) : Look.On(bg); if (sel) Rect(ci, x - 2, y - 2, w + 4, Th + Bh + 4, Colors.White); else if (hov) Rect(ci, x - 1, y - 1, w + 2, Th + Bh + 2, new Color(1, 1, 1, .7f)); Rect(ci, x, y, w, Th, bg); Rect(ci, x, y + Th, w, Bh, new Color(.07f, .065f, .05f, .95f)); if (!dead) Rect(ci, x, y + Th, w * h, Bh, hc); Look.Bold.DrawString(ci, new Vector2(x + 6, y + 13), name, HorizontalAlignment.Left, -1, 12, ink); if (fire && !dead) { Rect(ci, x + w - 17, y, 17, Th, new Color("a83a16")); Look.Bold.DrawString(ci, new Vector2(x + w - 14, y + 13), "火", HorizontalAlignment.Left, -1, 11, new Color("ffe2b0")); }
    }
    // 消息从哪来的，一种一个记号（编号见 SeaTxt.Src）：方块看见过，三角飞机，菱形雷达，圆圈听音，叉电波，十字友舰。牌子和小地图用同一套
    static readonly Vector2[] Q3 = new Vector2[3], Q4 = new Vector2[4]; static readonly Color[] C1 = new Color[1];
    public static void Src(Rid ci, Vector2 p, int src, float s, Color c)
    {
        void L(float x0, float y0, float x1, float y1) => RenderingServer.CanvasItemAddLine(ci, p + new Vector2(x0, y0) * s, p + new Vector2(x1, y1) * s, c, MathF.Max(1.2f, s * .4f), true); C1[0] = c; switch (src)
        {
            case 1: Q3[0] = p + new Vector2(0, -s); Q3[1] = p + new Vector2(s, s * .8f); Q3[2] = p + new Vector2(-s, s * .8f); RenderingServer.CanvasItemAddPolygon(ci, Q3, C1); break;
            case 2: Q4[0] = p + new Vector2(0, -s * 1.15f); Q4[1] = p + new Vector2(s * 1.15f, 0); Q4[2] = p + new Vector2(0, s * 1.15f); Q4[3] = p + new Vector2(-s * 1.15f, 0); RenderingServer.CanvasItemAddPolygon(ci, Q4, C1); break;
            case 3: for (int i = 0; i < 10; i++) { var (a, b) = MathF.SinCos(i * .628319f); var (d, e) = MathF.SinCos((i + 1) * .628319f); L(a * .9f, b * .9f, d * .9f, e * .9f); } break;
            case 4: L(-.9f, -.9f, .9f, .9f); L(-.9f, .9f, .9f, -.9f); break; case 5: L(-1.1f, 0, 1.1f, 0); L(0, -1.1f, 0, 1.1f); break; default: RenderingServer.CanvasItemAddRect(ci, new Rect2(p - new Vector2(s, s) * .8f, new Vector2(s, s) * 1.6f), c); break;
        }
    }
    // 只有消息的敌船：灰底小牌，写怎么知道的、多久以前。压着别的牌子就往上让，让不开的只留地上的圈
    void Ghosts(float dt)
    {
        var S = P.S; for (int i = 0; i < _g.Length; i++)
        {
            ref var g = ref _g[i]; bool on = P.Ghost(i); if (on) { ref var c = ref P.Know(i); on = Proj(new Vector3(c.X, 3, c.Z), out var p) && !Hidden(p.X, p.Y - 8, 90, true); if (on) { float age = P.KnowAge(i); int m = age < 25 ? 0 : (int)(age / 30) + 1; string t = P.ShipName(i) + "　" + SeaTxt.Seen(c.By) + (m == 0 ? "" : m <= 1 ? "，半分钟前" : $"，{m / 2f:0.#} 分钟前"); int src = SeaTxt.Src(c.By), key = t.GetHashCode() * 8 + src; if (key != g.Key) { g.Key = key; float w = MathF.Ceiling(Look.Sans.GetStringSize(t, HorizontalAlignment.Left, -1, 11).X) + 24; g.W = w; RenderingServer.CanvasItemClear(g.I); Rect(g.I, -w / 2, -25, w, 16, new Color(.09f, .10f, .11f, .78f)); Rect(g.I, -w / 2, -9, w, 1, c.Known >= 3 ? P.Col(S.B.S[i].Own) : new Color(.7f, .72f, .75f, .8f)); Src(g.I, new Vector2(-w / 2 + 9.5f, -17), src, 4, new Color("e8e2cf")); Look.Sans.DrawString(g.I, new Vector2(-w / 2 + 19, -13), t, HorizontalAlignment.Left, -1, 11, new Color("cfd6da")); } g.Cx = p.X; g.Cy = p.Y; float y = p.Y; bool hit = true; for (int k = 0; k < 8 && hit; k++) { hit = false; foreach (var o in _put) if (MathF.Abs(o.x - p.X) < (o.w + g.W) / 2 + 2 && y - 25 < o.y + 1 && o.y - Th - Bh < y - 7) { y = o.y - Th - Bh + 6; hit = true; break; } } bool full = !hit && p.Y - y <= 90; if (full != g.Full || !g.On) { g.Full = full; g.On = true; RenderingServer.CanvasItemSetVisible(g.I, full); g.Off = y - p.Y; } if (full) { _put.Add((p.X, y - 8, g.W)); g.Off += (y - p.Y - g.Off) * (1 - MathF.Exp(-dt * 14)); Place(ref g, p.X, p.Y + g.Off, 0); RenderingServer.CanvasItemSetModulate(g.I, new Color(1, 1, 1, 1 - .7f * age / SeaPlay.KeepKnow)); } } }
            if (!on && g.On) { g.On = false; g.Off = 0; RenderingServer.CanvasItemSetVisible(g.I, false); }
        }
    }
    void Wings(bool all)
    {
        if (P.WingN > _w.Length) { int o = _w.Length; Array.Resize(ref _w, P.WingN + 8); for (int i = o; i < _w.Length; i++) { _w[i].I = Item(); _w[i].Key = -1; } }
        for (int k = 0; k < _w.Length; k++)
        {
            ref var f = ref _w[k]; bool on = k < P.WingN; Vector2 p = default; if (on) { ref var w = ref P.Wings[k]; bool sel = w.Fac == P.Me && P.SelW.Contains(w.Id), hov = P.HovW == k; on = w.Air && (all || sel || hov) && Proj(w.C + Vector3.Up * (6 + P.Rig.D * .012f), out p); if (on) { int key = w.N * 64 + w.Role * 8 + (sel ? 1 : 0) + (hov ? 2 : 0) + (w.Heli ? 4 : 0) + (w.Fac + 1) * 100003; if (key != f.Key) { f.Key = key; RenderingServer.CanvasItemClear(f.I); string t = w.N.ToString(); float tw = Look.Bold.GetStringSize(t, HorizontalAlignment.Left, -1, 12).X, W = MathF.Ceiling(24 + tw), x = -W / 2; f.W = W; var bg = P.Col(w.Fac).Lerp(new Color("14130f"), .30f) with { A = .9f }; if (sel || hov) Rect(f.I, x - 1.5f, -Th - 1.5f, W + 3, Th + 3, sel ? Colors.White : new Color(1, 1, 1, .7f)); Rect(f.I, x, -Th, W, Th, bg); var ink = Look.On(bg); Ico.Get(SeaPlay.RoleIcon(w.Role, w.Heli), 14).DrawRect(f.I, new Rect2(x + 3, -Th + 1.5f, 14, 14), false, ink); Look.Bold.DrawString(f.I, new Vector2(x + 20, -4), t, HorizontalAlignment.Left, -1, 12, ink); } on = !Hidden(p.X, p.Y, f.W, true); } }
            if (on) Place(ref f, p.X, p.Y, 1); else if (f.On) { f.On = false; RenderingServer.CanvasItemSetVisible(f.I, false); }
        }
    }
    // 小三角标鱼雷、反舰导弹、直升机，颜色是放的那一方；射界边上写多远
    int _tn; void Tri(Vector2 p, float s, Color c) { if (_tn + 6 > 2400) return; if (_tn + 6 > _tp.Length) { Array.Resize(ref _tp, _tp.Length * 2); Array.Resize(ref _tc, _tc.Length * 2); Array.Resize(ref _ti, _ti.Length * 2); } void V(float x, float y, Color k) { _tp[_tn] = p + new Vector2(x, y); _tc[_tn] = k; _ti[_tn] = _tn++; } var d = new Color(.05f, .05f, .04f, .85f); V(-s - 1.6f, -s * 1.5f - 1.2f, d); V(s + 1.6f, -s * 1.5f - 1.2f, d); V(0, 2.2f, d); V(-s, -s * 1.5f, c); V(s, -s * 1.5f, c); V(0, 0, c); }
    void Over(Vector3 eye)
    {
        RenderingServer.CanvasItemClear(_over); _tn = 0; var S = P.S; int me = 1 << S.TeamOf(S.Me); bool See(byte fac, byte seen) => S.SeeAll || S.Mate(fac) || (seen & me) != 0; Vector3 L(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => SeaStage.G(a).Lerp(SeaStage.G(b), S.Al);
        var T = S.B.Torps; for (int i = 0; i < T.N; i++) { ref var q = ref T[i]; if (q.Dead || !See(q.Fac, q.Seen)) continue; int j = S.A.Torps.Find(q.Id); var p = j >= 0 ? L(S.A.Torps[j].P, q.P) : SeaStage.G(q.P); p.Y = S.WaterY(p.X, p.Z) + 2; if (Proj(p, out var s)) Tri(s, 5, P.Col(q.Fac).Lerp(Colors.White, .25f)); }
        var M = S.B.Msls; for (int i = 0; i < M.N; i++) { ref var q = ref M[i]; if (q.Dead || q.Sam || !See(q.Fac, q.Seen)) continue; int j = S.A.Msls.Find(q.Id); var p = j >= 0 ? L(S.A.Msls[j].P, q.P) : SeaStage.G(q.P); p.Y += 4; if (Proj(p, out var s)) Tri(s, 5.5f, P.Col(q.Fac).Lerp(Colors.White, .25f)); }
        if (_tn > 0) RenderingServer.CanvasItemAddTriangleArray(_over, _ti.AsSpan(0, _tn).ToArray(), _tp.AsSpan(0, _tn).ToArray(), _tc.AsSpan(0, _tn).ToArray()); if (P.Arcs.Length != 1 || !P.Mine(P.Arcs[0].Ship) || P.Rig.Under) return;
        var A = P.Arcs[0]; var o = S.At[A.Ship].Origin; float dir = S.At[A.Ship].Basis.GetEuler().Y; if (A.Max > 1) { Lab(o, dir, A.Far, A.Fire == FireP.Hold ? "停火中" : (A.Old ? "箭能射到 " : "最远 ") + SeaTxt.Far(A.Max), Look.Ink); if (A.GoodMax > 1 && A.GoodMax < A.Max * .97f && A.Fire != FireP.Hold) Lab(o, dir, A.Good, "打得准 " + SeaTxt.Far(A.GoodMax), Look.Good); } if (A.Msl > 1 && A.MslLeft > 0 && A.MslP != MslP.Hold) { var d = P.Rig.Cam.GlobalBasis.X; Put(o + new Vector3(d.X, 0, d.Z).Normalized() * A.Msl, $"{S.Ships[A.Ship].T.Ssm.Select(q => S.Db.Msl.TryGetValue(q.Key, out var k) ? k.Name : "").FirstOrDefault(n => n != "") ?? "反舰导弹"} 最远 {SeaTxt.Far(A.Msl)}", Look.Orange); }
    }
    // 写在这一圈里屏幕上最好认的一处：往镜头右边、下边找
    void Lab(Vector3 o, float dir, float[] r, string t, Color c) { float best = -1e9f; Vector2 at = default; var z = P.Rig.Size; for (int i = 0; i < SeaFan.N; i += 2) { if (r[i] < 1) continue; var (s, k) = MathF.SinCos(dir + SeaFan.Dir(i)); if (!Proj(o + new Vector3(s * r[i], 0, k * r[i]), out var p) || p.X < 60 || p.X > z.X - 60 || p.Y < 60 || p.Y > z.Y - 60 || H.Under(new Rect2(p - new Vector2(44, 9), new Vector2(88, 18)))) continue; float q = p.Y * .4f + p.X * .6f; if (q > best) { best = q; at = p; } } if (best > -1e8f) Str(at, t, c); }
    void Put(Vector3 w, string t, Color c) { if (Proj(w, out var p) && !H.Under(new Rect2(p - new Vector2(50, 9), new Vector2(100, 18)))) Str(p, t, c); }
    void Str(Vector2 p, string t, Color c) { float w = Look.Sans.GetStringSize(t, HorizontalAlignment.Left, -1, 12).X; Rect(_over, p.X - w / 2 - 5, p.Y - 9, w + 10, 17, new Color(.07f, .07f, .055f, .72f)); Look.Sans.DrawString(_over, new Vector2(p.X - w / 2, p.Y + 4), t, HorizontalAlignment.Left, -1, 12, c); }
}
