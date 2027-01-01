using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 一块凸多边形的布阵区
public sealed class Zone
{
    public Vector2[] P; public Vector2 C;
    public Zone(IEnumerable<System.Numerics.Vector2> p) : this(p.Select(q => new Vector2(q.X, q.Y))) { }
    public Zone(IEnumerable<Vector2> p) { P = p.ToArray(); foreach (var q in P) C += q / P.Length; float a = 0; for (int i = 0; i < P.Length; i++) { var u = P[i]; var v = P[(i + 1) % P.Length]; a += u.X * v.Y - v.X * u.Y; } if (a < 0) Array.Reverse(P); }
    // 离每条边多远（正的在里面），取最小
    public float In(float x, float z) { float m = 1e9f; for (int i = 0; i < P.Length; i++) { var a = P[i]; var b = P[(i + 1) % P.Length]; float dx = b.X - a.X, dz = b.Y - a.Y, l = MathF.Sqrt(dx * dx + dz * dz); if (l < .01f) continue; m = MathF.Min(m, (dx * (z - a.Y) - dz * (x - a.X)) / l); } return m; }
    // 挪到区里，离边至少 e 米
    public Vector2 Clamp(float x, float z, float e) { for (int k = 0; k < 6; k++) { bool ok = true; for (int i = 0; i < P.Length; i++) { var a = P[i]; var b = P[(i + 1) % P.Length]; float dx = b.X - a.X, dz = b.Y - a.Y, l = MathF.Sqrt(dx * dx + dz * dz); if (l < .01f) continue; float d = (dx * (z - a.Y) - dz * (x - a.X)) / l - e; if (d < -.001f) { x += dz / l * d; z -= dx / l * d; ok = false; } } if (ok) break; } return new Vector2(x, z); }
}

// 俯视图：底图、布阵区、据点、各方的旗子。配兵页、载入页用。换了设置就调 Show，布阵区在后台算，算好以前先画着旧的
public partial class MapView : Control
{
    bool _wide; float Span => Plans.Span(_wide);
    public string File; public Plot Now; public Color[] Cols = []; public string[] Names = []; public int Me = -1; public Action Loaded; Task<Plot> _t; string _key; ImageTexture _tex; bool _stale;
    public MapView() { ClipContents = true; MouseFilter = MouseFilterEnum.Pass; }
    public void Show(Skirmish.Options o, Color[] cols, string[] names, int me)
    {
        Cols = cols; Names = names; Me = me; if (File != o.Map.File || _wide != Skirmish.Wide(o)) { _wide = Skirmish.Wide(o); File = o.Map.File; _tex = null; Now = null; } if (Skirmish.WrongSides(o.Sides) != null) { Now = null; _t = null; _key = null; QueueRedraw(); return; } var k = Plot.Key(o); if (k != _key) { _key = k; _t = Plot.Get(o); _stale = true; Take(); } QueueRedraw();
    }
    void Take() { if (_t is not { IsCompleted: true }) return; var t = _t; _t = null; if (!t.IsCompletedSuccessfully) { GD.PushError(t.Exception!.GetBaseException().ToString()); return; } Now = t.Result; _stale = false; QueueRedraw(); }
    public override void _Process(double dt) { if (File == null) return; if (_tex == null && !Plans.Failed(File)) { _tex = Plans.Big(File, _wide); if (_tex != null) QueueRedraw(); } if (_t is { IsCompleted: true }) { Take(); Loaded?.Invoke(); } }
    Rect2 Box { get { float s = MathF.Min(Size.X, Size.Y); return new Rect2((Size - new Vector2(s, s)) / 2, new Vector2(s, s)); } }
    public Vector2 Px(float x, float z) { var b = Box; return b.Position + new Vector2(x + Span / 2, z + Span / 2) * (b.Size.X / Span); }
    public override void _Draw()
    {
        var b = Box; float k = b.Size.X / Span; DrawRect(b, new Color(0, 0, 0, .35f)); if (_tex != null) DrawTextureRect(_tex, b, false); else DrawString(Look.Sans, b.GetCenter() + new Vector2(-40, 5), Lang.T(Plans.Failed(File ?? "") ? "没有这张图" : "正在读地图"), HorizontalAlignment.Left, -1, 14, Look.Dim);
        if (Now is { } Q && Q.Z.Length == Cols.Length)
        {
            float fa = _stale ? .16f : .34f; for (int i = 0; i < Q.Z.Length; i++) { var c = Cols[i]; var p = Q.Z[i].P.Select(v => Px(v.X, v.Y)).ToArray(); DrawColoredPolygon(p, new Color(c, fa)); DrawPolyline([.. p, p[0]], new Color(0, 0, 0, .45f), 3.5f, true); DrawPolyline([.. p, p[0]], new Color(c.Lerp(Colors.White, .35f), .95f), i == Me ? 2.5f : 1.5f, true); }
            if (Q.Point is { } q) { var c = Px(q.X, q.Z); float r = MathF.Max(9, q.R * k); DrawArc(c, r, 0, MathF.Tau, 48, new Color(0, 0, 0, .6f), 4, true); DrawArc(c, r, 0, MathF.Tau, 48, new Color("ffe9a8"), 2, true); Tag(c + new Vector2(0, r + 13), q.Name, new Color("ffe9a8"), 13); }
            for (int i = 0; i < Q.Z.Length && i < Names.Length; i++) if (Names[i] != null) { var m = Px(Q.Z[i].C.X, Q.Z[i].C.Y); if (Q.Point is { } g) { var c = Px(g.X, g.Z); float r = MathF.Max(9, g.R * k); if (MathF.Abs(m.X - c.X) < r + 60 && m.Y > c.Y - r - 14 && m.Y < c.Y + r + 36) { float up = Px(0, Q.Z[i].P.Min(v => v.Y)).Y, dn = Px(0, Q.Z[i].P.Max(v => v.Y)).Y; m.Y = dn - c.Y - r - 36 > 14 ? MathF.Max(m.Y, c.Y + r + 38) : c.Y - r - 14 - up > 14 ? c.Y - r - 16 : m.Y; if (m.Y > c.Y - r - 14 && m.Y < c.Y + r + 36) m.X = c.X + r + 50; } } Tag(m, Names[i], Cols[i].Lerp(Colors.White, .55f), i == Me ? 16 : 14, i == Me); }
        }
        if (Now is { Men: { } T })
        {
            foreach (var u in T) { var c = Px(u.x, u.z); var (s, q) = MathF.SinCos(u.dir); var r = new Vector2(q, -s) * u.w * k; var f = new Vector2(s, q) * u.d * k; Vector2[] P = [c - r - f, c + r - f, c + r + f, c - r + f]; DrawColoredPolygon(P, Cols[u.fac].Lerp(Colors.White, .12f)); DrawPolyline([.. P, P[0]], new Color(0, 0, 0, .7f), 1, true); }
            if (Now.Point is { } g) { var c = Px(g.X, g.Z); float r = g.R * k; DrawArc(c, r, 0, MathF.Tau, 48, new Color(0, 0, 0, .6f), 4, true); DrawArc(c, r, 0, MathF.Tau, 48, new Color("ffe9a8"), 2, true); Tag(c + new Vector2(0, -r - 12), g.Name, new Color("ffe9a8"), 13); }
            for (int i = 0; i < Cols.Length && i < Names.Length; i++) { var L = T.Where(u => u.fac == i).ToArray(); if (L.Length == 0) continue; float z = i == 0 ? L.Max(u => u.z) + 60 : L.Min(u => u.z) - 50; Tag(Px(L.Average(u => u.x), z), Names[i], Cols[i].Lerp(Colors.White, .55f), i == Me ? 16 : 14, i == Me); }
        }
        var o = b.Position + new Vector2(b.Size.X - 18, 30); DrawStringOutline(Look.Bold, o + new Vector2(-6, 10), Look.North, HorizontalAlignment.Left, -1, 12, 4, new Color(0, 0, 0, .7f)); DrawPolyline([o + new Vector2(0, -20), o + new Vector2(6, -4), o + new Vector2(0, -8), o + new Vector2(-6, -4), o + new Vector2(0, -20)], new Color(0, 0, 0, .6f), 3, true); DrawColoredPolygon([o + new Vector2(0, -20), o + new Vector2(6, -4), o + new Vector2(0, -8), o + new Vector2(-6, -4)], Look.Ink); DrawString(Look.Bold, o + new Vector2(-6, 10), Look.North, HorizontalAlignment.Left, -1, 12, Look.Ink);
    }
    void Tag(Vector2 c, string s, Color col, int size, bool me = false) { var f = Look.Bold; float w = f.GetStringSize(Lang.T(s), HorizontalAlignment.Left, -1, size).X; var r = new Rect2(c.X - w / 2 - 6, c.Y - size * .8f, w + 12, size * 1.5f); r.Position = new Vector2(Math.Clamp(r.Position.X, Box.Position.X + 2, Box.End.X - r.Size.X - 2), Math.Clamp(r.Position.Y, Box.Position.Y + 2, Box.End.Y - r.Size.Y - 2)); DrawRect(r, new Color(.08f, .075f, .06f, .78f)); if (me) DrawRect(new Rect2(r.Position, new Vector2(3, r.Size.Y)), Colors.White); DrawString(f, new Vector2(r.Position.X + 6, r.Position.Y + size * 1.08f), Lang.T(s), HorizontalAlignment.Left, -1, size, col); }
}