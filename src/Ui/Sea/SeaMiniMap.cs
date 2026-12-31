using System;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 小地图：海图打底，船按船形画，只知道大概的画虚圈。左键移镜头，右键下令
public sealed partial class SeaMiniMap : Control
{
    readonly SeaPlay P; double _t; bool _drag; readonly Vector2[] _cam = new Vector2[5]; bool _ok; readonly float _span; Vector2[] _pt = new Vector2[4096]; Color[] _pc = new Color[4096]; int[] _ix = new int[8192]; int _n, _m;
    static Task<byte[]> _run; static Texture2D _tex; static object _of; static Vector2I _px; readonly Vector2I _want;                      // 海图颜色每仗每种大小只算一次，界面重搭时接着用
    public SeaMiniMap(SeaPlay p, Vector2 s)
    {
        P = p; CustomMinimumSize = Size = s; ClipContents = true; MouseFilter = MouseFilterEnum.Stop; float R = p.S.Host.Battle.R, x = 0, z = 0; foreach (var f in p.S.Setup.Fleets) foreach (var q in f.Ships) { x = MathF.Max(x, MathF.Abs(q.X)); z = MathF.Max(z, MathF.Abs(q.Z)); } _span = MathF.Max(SeaMini.Span(R), MathF.Max(2.3f * z, 2.3f * x * s.Y / s.X)); _want = new Vector2I((int)(s.X * Look.Scale), (int)(s.Y * Look.Scale)); if (_of != (object)p.S.Host || _px != _want) { _of = p.S.Host; _px = _want; _tex = null; var map = p.S.Map; int w = _want.X, h = _want.Y; float sp = _span; _run = Task.Run(() => SeaMini.Chart(map, w, h, 0, 0, sp * w / h, sp)); }
    }
    public float K => Size.Y / _span; Vector2 Px(float x, float z) => Size / 2 + new Vector2(x, z) * K; void At(Vector2 m, out float x, out float z) { var q = (m - Size / 2) / K; x = q.X; z = q.Y; }
    public void Step() { if (_run is { IsCompleted: true }) { if (_run.IsFaulted) GD.PushError("小地图的海图没画出来：" + _run.Exception!.GetBaseException()); else _tex = ImageTexture.CreateFromImage(Image.CreateFromData(_px.X, _px.Y, false, Image.Format.Rgba8, _run.Result)); _run = null; } if (P.Now < _t) return; _t = P.Now + .1; Fan(); QueueRedraw(); }
    // 画面四角落在海面上的位置
    void Fan() { var R = P.Rig; if (R.Cam == null || !R.Cam.IsInsideTree()) return; float far = P.S.Host.Battle.R * .7f; _ok = !R.Under; for (int i = 0; i < 4; i++) { var m = new Vector2(i is 0 or 3 ? 0 : R.Size.X, i < 2 ? 0 : R.Size.Y); var o = R.Cam.ProjectRayOrigin(m); var d = R.Cam.ProjectRayNormal(m); float h = MathF.Max(.05f, MathF.Sqrt(d.X * d.X + d.Z * d.Z)), t = MathF.Min(d.Y < -.002f ? -o.Y / d.Y : 1e9f, far / h); _cam[i] = Px(o.X + d.X * t, o.Z + d.Z * t); } _cam[4] = _cam[0]; }
    void V(Vector2 p, Color c) { _pt[_n] = p; _pc[_n++] = c; } bool Room(int v, int i) { if (_n + v > _pt.Length) { Array.Resize(ref _pt, _pt.Length * 2); Array.Resize(ref _pc, _pc.Length * 2); } if (_m + i > _ix.Length) Array.Resize(ref _ix, _ix.Length * 2); return true; }
    // 尖头朝着航向的小船
    void Boat(Vector2 p, float dir, float len, Color c, Color? edge) { for (int k = edge != null ? 0 : 1; k < 2; k++) { Room(5, 9); float a = len / 2, b = MathF.Max(1.2f, len * .2f), g = k == 0 ? 1.5f : 0; var (s, q) = MathF.SinCos(dir); var d = new Vector2(s, q); var n = new Vector2(-q, s); int o = _n; var t = k == 0 ? edge.Value : c; V(p + d * (a + g * 1.4f), t); V(p + d * a * .3f + n * (b + g), t); V(p - d * (a + g) + n * (b * .75f + g), t); V(p - d * (a + g) - n * (b * .75f + g), t); V(p + d * a * .3f - n * (b + g), t); foreach (int i in Tri) _ix[_m++] = o + i; } }
    static readonly int[] Tri = [0, 1, 4, 1, 2, 3, 1, 3, 4]; void Bar(Vector2 p, float dir, float w, float l, Color c) { Room(4, 6); var (s, q) = MathF.SinCos(dir); var d = new Vector2(s, q) * l / 2; var n = new Vector2(-q, s) * w / 2; int o = _n; V(p + d + n, c); V(p - d + n, c); V(p - d - n, c); V(p + d - n, c); _ix[_m++] = o; _ix[_m++] = o + 1; _ix[_m++] = o + 2; _ix[_m++] = o; _ix[_m++] = o + 2; _ix[_m++] = o + 3; }
    public override void _Draw()
    {
        var S = P.S; var all = new Rect2(Vector2.Zero, Size); DrawRect(all, new Color("1b2f3c")); if (_tex != null) DrawTextureRect(_tex, all, false); float R = S.Host.Battle.R, g = SeaMini.Grid(R), hx = Size.X / 2 / K, hz = _span / 2; for (float x = MathF.Ceiling(-hx / g) * g; x < hx; x += g) { float u = Px(x, 0).X; DrawLine(new Vector2(u, 0), new Vector2(u, Size.Y), new Color(1, 1, 1, .07f), 1); } for (float z = MathF.Ceiling(-hz / g) * g; z < hz; z += g) { float u = Px(0, z).Y; DrawLine(new Vector2(0, u), new Vector2(Size.X, u), new Color(1, 1, 1, .07f), 1); } DrawArc(Size / 2, R * K, 0, MathF.Tau, 72, new Color(1, .85f, .6f, .22f), 1, true);
        _n = _m = 0; var dark = new Color(.03f, .04f, .05f, .9f); int tick = S.B.Tick; for (int pass = 0; pass < 2; pass++) for (int i = 0; i < S.Ships.Length; i++)
            {
                bool sel = P.Sel.Contains(i); if (sel != (pass == 1)) continue; ref var q = ref S.B.S[i]; if (q.S is SState.Sunk or SState.Fled or SState.Scuttled || !S.Seen[i] && !S.SeeAll && !P.Friend(i)) continue; var o = S.At[i].Origin; var c = P.Col(q.Own).Lerp(Colors.White, .16f); if (q.S != SState.Ok) c = new Color(.55f, .55f, .53f, .8f); float len = SeaMini.Mark(S.Ships[i].T.L) * (Size.Y > 260 ? 1.2f : 1); Boat(Px(o.X, o.Z), q.P.Dir, len, c, sel ? Colors.White : dark); if (tick - q.FiredAt < 14 * SeaC.HZ && q.FiredAt > 0) Bar(Px(o.X, o.Z), 0, 2, 2, new Color(1, .95f, .7f));
            }
        // 鱼雷、导弹、飞机
        int me = 1 << S.TeamOf(S.Me); bool See(byte fac, byte seen) => S.SeeAll || S.Mate(fac) || (seen & me) != 0; var T = S.B.Torps; for (int i = 0; i < T.N; i++) { ref var q = ref T[i]; if (!q.Dead && See(q.Fac, q.Seen)) Bar(Px(q.P.X, q.P.Z), q.Dir, 1.4f, 4.5f, new Color(.95f, .97f, 1, .9f)); } var M = S.B.Msls; for (int i = 0; i < M.N; i++) { ref var q = ref M[i]; if (!q.Dead && !q.Sam && See(q.Fac, q.Seen)) Bar(Px(q.P.X, q.P.Z), MathF.Atan2(q.V.X, q.V.Z), 1.6f, 6, P.Col(q.Fac).Lerp(Colors.White, .5f)); }
        for (int k = 0; k < P.WingN; k++) { ref var w = ref P.Wings[k]; if (!w.Air) continue; var c = P.Col(w.Fac).Lerp(Colors.White, .45f); if (w.Wide > 1500) { for (int i = 0; i < S.B.Planes.N; i++) { ref var a = ref S.B.Planes[i]; if (!a.Dead && a.Wing == w.Id && a.Fac == w.Fac) Bar(Px(a.P.X, a.P.Z), a.Dir, 2, 2, c); } continue; } int j = S.B.Planes.Find(w.Lead); float d = j >= 0 ? S.B.Planes[j].Dir : 0; var p = Px(w.C.X, w.C.Z); if (w.Fac == P.Me && P.SelW.Contains(w.Id)) DrawArc(p, 6, 0, MathF.Tau, 16, Colors.White, 1); if (w.Heli) { Bar(p, .785f, 1.4f, 7, c); Bar(p, 2.356f, 1.4f, 7, c); } else { Bar(p, d, 1.6f, 7, c); Bar(p + new Vector2(MathF.Sin(d), MathF.Cos(d)), d + 1.571f, 1.6f, 7, c); } }
        if (_m > 0) RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _ix.AsSpan(0, _m).ToArray(), _pt.AsSpan(0, _n).ToArray(), _pc.AsSpan(0, _n).ToArray());
        // 没亲眼看见的敌船：圈是误差，圈里的记号是消息从哪来的
        for (int i = 0; i < S.Ships.Length; i++) { if (!P.Ghost(i)) continue; ref var c = ref P.Know(i); float a = .9f * (1 - P.KnowAge(i) / SeaPlay.KeepKnow); var p = Px(c.X, c.Z); var k = c.Known >= 3 ? P.Col(S.B.S[i].Own).Lerp(Colors.White, .3f) : new Color(.85f, .87f, .9f); k.A = a; float r = Math.Clamp(c.Err * K, 5, Size.X * .4f); for (int j = 0; j < 8; j++) DrawArc(p, r, j * .785f, j * .785f + .45f, 4, k, 1.2f, true); SeaTags.Src(GetCanvasItem(), p, SeaTxt.Src(c.By), Size.Y > 260 ? 2.8f : 2.3f, k); if (c.Known >= 2 && c.V > 1) DrawLine(p, p + new Vector2(MathF.Sin(c.Dir), MathF.Cos(c.Dir)) * (r + 3), k, 1.2f, true); }
        var m = P.Mark_; if (P.Now - m.t < 1.2) DrawArc(Px(m.x, m.z), 4 + (float)(P.Now - m.t) * 9, 0, MathF.Tau, 20, new Color(m.foe ? Look.StX : Colors.White, 1 - (float)(P.Now - m.t) / 1.2f), 1.5f); if (_ok) { DrawPolyline(_cam, new Color(0, 0, 0, .45f), 3, true); DrawPolyline(_cam, new Color(1, 1, 1, .9f), 1.3f, true); }
        Txt_("北", new Vector2(Size.X - 16, 14)); float gp = g * K; var b = new Vector2(8, Size.Y - 9); DrawLine(b, b + new Vector2(gp, 0), Look.Ink, 2); DrawLine(b + new Vector2(0, -3), b + new Vector2(0, 3), Look.Ink, 1); DrawLine(b + new Vector2(gp, -3), b + new Vector2(gp, 3), Look.Ink, 1); Txt_(SeaTxt.Far(g), b + new Vector2(0, -6)); DrawRect(all, Look.Line, false, 1);
    }
    void Txt_(string s, Vector2 p) { DrawStringOutline(Look.Bold, p, s, HorizontalAlignment.Left, -1, 11, 4, new Color(0, 0, 0, .7f)); DrawString(Look.Bold, p, s, HorizontalAlignment.Left, -1, 11, Look.Ink); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b) { if (b.ButtonIndex == MouseButton.Left) { _drag = b.Pressed; if (b.Pressed) Go(b.Position); AcceptEvent(); } else if (b.ButtonIndex == MouseButton.Right && b.Pressed) { At(b.Position, out float x, out float z); P.MapOrder(x, z); AcceptEvent(); } else if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && b.Pressed) { P.Rig.Wheel(b.ButtonIndex == MouseButton.WheelUp ? -100 : 100, P.Rig.Size / 2); AcceptEvent(); } } else if (e is InputEventMouseMotion m && _drag) Go(m.Position);
    }
    void Go(Vector2 m) { At(m, out float x, out float z); P.Rig.Unfollow(); P.Rig.Tx = x; P.Rig.Tz = z; _t = 0; }
}
