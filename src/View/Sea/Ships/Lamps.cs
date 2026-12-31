using System;
using Era.Io;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

public sealed partial class ShipKind
{
    public Vector4[] Glow = [];                                                              // 船尾的灯笼在哪（船坐标）、多大
    // 灯笼就在船模里（玻璃那种材质）：船尾高出甲板的玻璃，挨着的归成一盏
    static Vector4[] SternLamps(HullDef h, RMesh m)
    {
        if (m == null) return []; var L = new System.Collections.Generic.List<(Vector3 lo, Vector3 hi)>(); int nv = m.B.Length / m.NB; for (int i = 0; i < nv; i++)
        {
            if (m.B[i * m.NB + ShipPack.Mat] != 10) continue; m.Pos(i, out float x, out float y, out float z); if (z > -h.L * .36f || y < h.DeckY(Math.Max(z, -h.L * .49f)) + .3f) continue; var p = new Vector3(x, y, z); int k = L.FindIndex(q => p.X > q.lo.X - .35f && p.X < q.hi.X + .35f && p.Y > q.lo.Y - .5f && p.Y < q.hi.Y + .5f && p.Z > q.lo.Z - .35f && p.Z < q.hi.Z + .35f);
            if (k < 0) L.Add((p, p)); else L[k] = (L[k].lo.Min(p), L[k].hi.Max(p));
        }
        L.RemoveAll(q => q.lo.Y < h.DeckY(Math.Max(q.lo.Z, -h.L * .49f)) + .9f && q.lo.Z > -h.L * .475f || q.hi.X - q.lo.X > 1.6f || q.hi.Y - q.lo.Y > 2.2f); if (L.Count > 5) return []; var o = new Vector4[L.Count]; for (int i = 0; i < o.Length; i++) { var c = (L[i].lo + L[i].hi) * .5f; o[i] = new(c.X, c.Y, c.Z, Math.Clamp((L[i].hi.Y - L[i].lo.Y) * .5f, .08f, .5f)); } return o;
    }
}

// 夜里船上的灯。木船挂尾灯笼、桅灯；蒸汽船亮桅灯、左红右绿的舷灯、尾灯，一开战就熄
public sealed partial class SeaFleetView
{
    Row16<ShipInst> _lamp; Rid _lampM, _lampQ;
    void LampLoad(SeaStage s) { _lampM = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_lampM, Assets.Gd("sea_ship_lamp").GetRid()); _lampQ = FxMesh.Quad(.5f); _lamp = new Row16<ShipInst>(_lampQ, _lampM, s.Scenario, 64, Big); }
    void LampFree() { _lamp?.Free(); _lamp = null; Rd.FreeRs(ref _lampQ); Rd.FreeRs(ref _lampM); }
    void Lamps(SeaStage s, Vis v, int i, ref ShipSnap b)
    {
        if (s.Night < .2f || v.BrokeAt >= 0 || b.Depth > 1 || b.S is SState.Sunk) return; var k = v.K; var h = s.Ships[i].H; float a = 2.6f * s.Night * MathF.Min(1, .25f + v.Lit * 1.4f); var at = v.At; if (b.S is SState.Sinking) a *= MathF.Max(0, 1 - b.Sink * 2.5f); if (a < .03f) return; void Put(Vector3 p, Vector3 c, float r) { var w = at * p; if (w.Y < s.WaterY(w.X, w.Z)) return; _lamp.Add() = new ShipInst(new Transform3D(Basis.Identity, w), new(c.X * a, c.Y * a, c.Z * a, r)); }
        bool wood = k.Wood; float L = h.L, fl = .86f + .14f * MathF.Sin(s.Clock * 9.1f + i * 2.3f) * MathF.Sin(s.Clock * 5.7f + i); var oil = new Vector3(1.9f, 1.05f, .38f) * fl; if (wood)
        {
            foreach (var g in k.Glow) Put(new(g.X, g.Y, g.Z), oil * .5f, g.W * .5f); if (k.Glow.Length == 0 && L > 14) { float z = -L * .46f; Put(new(0, h.DeckY(z) + MathF.Min(2.4f, L * .05f), z), oil, .12f); }
            if (h.Masts.Length > 0 && L > 28) { int m = h.Masts.Length - 1; if (s.B.Masts[s.B.MastAt[i] + m].Down == 0) { ref readonly var q = ref h.Masts[m]; Put(new(.5f, q.P.Y + q.H * .36f, k.Masts[m].Zt(q.P.Y + q.H * .36f)), oil * .7f, .09f); } } return;
        }
        if (b.FiredAt > 0) return; var white = new Vector3(1.7f, 1.6f, 1.35f); var br = h.Bridge; float w = MathF.Max(1, h.ShapeAt(br.Z, h.DeckY(br.Z)) * .8f), by = MathF.Max(h.DeckY(br.Z) + 2, br.Y - 1); Put(new(w, by, br.Z), new(2.2f, .10f, .06f), .10f); Put(new(-w, by, br.Z), new(.08f, 1.9f, .55f), .10f); Put(new(0, h.DeckY(-L * .48f) + 1.6f, -L * .485f), white * .8f, .09f);
        for (int m = 0; m < Math.Min(2, h.Masts.Length); m++) if (s.B.Masts[s.B.MastAt[i] + m].Down == 0) { ref readonly var q = ref h.Masts[m]; float y = q.P.Y + q.H * (m == 0 ? .78f : .92f); Put(new(0, y, k.Masts[m].Zt(y) + .3f), white, .11f); }
    }
}
