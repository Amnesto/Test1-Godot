using System;
using System.Collections.Generic;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

public enum Job : byte { Gun, Mount, Aa, Helm, Officer, Hand, Marine, Row }

// 一个站位（船坐标）。Gun Mount 跟着炮座走：I 第几座（炮门炮是左舷那门，I2 是右舷对着的那门），J 第几个人，U V 相对炮的位置；Row 的 I 是第几支桨；On 站在哪件上层建筑上，它塌了人就没了
public struct Post { public Job K; public Vector3 P; public float A, U, V, R; public short I, I2, On; public byte J; public bool Rail, Pace; }

// 一种船型甲板上谁站在哪。新船型的站位是造船时留下的点；老帆船没有留，照甲板的高低现排
public static class CrewPlan
{
    // 露天甲板的高度图：半米一格，每格最高的那层甲板
    sealed class Map
    {
        readonly float[] _h, _e; readonly int _nx, _nz; readonly float _x0, _z0; const float S = .5f;
        public Map(HullDef h, RMesh m, bool steel = false)
        {
            _nx = (int)(h.B / S) + 6; _nz = (int)(h.L * 1.2f / S) + 4; _x0 = -_nx * S / 2; _z0 = -_nz * S / 2; _h = new float[_nx * _nz]; _e = new float[_nx * _nz]; Array.Fill(_h, -99f); for (int t = 0; t < m.I.Length; t += 3)
            {
                int mt = m.B[m.I[t] * m.NB + ShipPack.Mat]; if (mt != 2 && !(steel && mt is 0 or 12 or 13 or 14 && m.B[m.I[t] * m.NB + ShipPack.Kind] == 0)) continue; m.Pos(m.I[t], out float ax, out float ay, out float az); m.Pos(m.I[t + 1], out float bx, out float by, out float bz); m.Pos(m.I[t + 2], out float cx, out float cy, out float cz); float nx = (by - ay) * (cz - az) - (bz - az) * (cy - ay), ny = (bz - az) * (cx - ax) - (bx - ax) * (cz - az), nz = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax), l = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (l < .02f || MathF.Abs(ny) < .85f * l) continue;
                int i0 = Math.Max(0, (int)((MathF.Min(ax, MathF.Min(bx, cx)) - _x0) / S)), i1 = Math.Min(_nx - 1, (int)((MathF.Max(ax, MathF.Max(bx, cx)) - _x0) / S) + 1), j0 = Math.Max(0, (int)((MathF.Min(az, MathF.Min(bz, cz)) - _z0) / S)), j1 = Math.Min(_nz - 1, (int)((MathF.Max(az, MathF.Max(bz, cz)) - _z0) / S) + 1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float x = _x0 + i * S, z = _z0 + j * S, d = (bx - ax) * (cz - az) - (cx - ax) * (bz - az); if (MathF.Abs(d) < 1e-6f) continue; float u = ((x - ax) * (cz - az) - (cx - ax) * (z - az)) / d, v = ((bx - ax) * (z - az) - (x - ax) * (bz - az)) / d; if (u < -.05f || v < -.05f || u + v > 1.05f) continue; float y = ay + u * (by - ay) + v * (cy - ay); ref float o = ref _h[j * _nx + i]; if (y > o) { o = y; _e[j * _nx + i] = MathF.Max(MathF.Abs(ax), MathF.Max(MathF.Abs(bx), MathF.Abs(cx))); } }
            }
        }
        public float Raw(float x, float z) { int i = (int)MathF.Round((x - _x0) / S), j = (int)MathF.Round((z - _z0) / S); return i < 0 || j < 0 || i >= _nx || j >= _nz ? -99 : _h[j * _nx + i]; }
        // 这一层甲板的边在哪：从中间往外走，走到没有甲板或者忽然高低差很多的地方
        public float Edge(float z) { float y = -99, w = 0; for (float x = 0; x < -_x0; x += S) { float q = Raw(x, z); if (q < -50) { if (y > -50 && x - w > 1.6f) break; continue; } if (y > -50 && MathF.Abs(q - y) > .9f && x > 1.5f) break; y = q; w = MathF.Min(x + .25f, _e[(int)MathF.Round((z - _z0) / S) * _nx + (int)MathF.Round((x - _x0) / S)]); } return w; }
        public float Y(float x, float z) { int i = (int)MathF.Round((x - _x0) / S), j = (int)MathF.Round((z - _z0) / S); if (i < 0 || j < 0 || i >= _nx || j >= _nz) return -99; float a = _h[j * _nx + i]; if (a > -50) return a; for (int r = 1; r <= 2; r++) for (int q = -r; q <= r; q++) for (int p = -r; p <= r; p++) { int c = i + p, d = j + q; if (c >= 0 && d >= 0 && c < _nx && d < _nz) a = MathF.Max(a, _h[d * _nx + c]); } return a; }
    }

    // 每支桨的桨柄头在哪（离中线多远、离水多高）
    static Vector2[] Looms(HullDef h, RMesh m)
    {
        if (m == null || h.OarP.Length == 0) return null; var o = new Vector2[h.OarP.Length]; for (int i = 0; i < o.Length; i++) o[i] = new(MathF.Abs(h.OarP[i].P.X), h.OarP[i].P.Y); int nv = m.B.Length / m.NB; for (int i = 0; i < nv; i++) { int b = i * m.NB; if (m.B[b + ShipPack.Kind] != ShipPack.Oar) continue; int w = m.B[b + ShipPack.Which] | m.B[b + ShipPack.Which + 1] << 8; if (w >= o.Length) continue; m.Pos(i, out float x, out float y, out _); x *= h.OarP[w].Side; if (x < o[w].X) o[w] = new(x, y); } return o;
    }

    public static Post[] Make(ShipType t, HullDef h, (string k, Vector3 p, float dir)[] spots, RMesh m)
    {
        var grip = Looms(h, m); var L = new List<Post>(); uint sd = 7 + (uint)t.Key.Length * 131; foreach (char c in t.Key) sd = sd * 31 + c; float R() { sd = (uint)((ulong)(sd | 1) * 16807 % 2147483647); return sd / 2147483647f; }
        void Put(Job k, Vector3 p, float a, bool rail = false, bool pace = false, int i = 0) => L.Add(new Post { K = k, P = p, A = a, R = R(), Rail = rail, Pace = pace, I = (short)i, I2 = -1, On = -1 });
        bool old = !t.Raw.TryGetProperty("fam", out _); if (old && m != null) Line(t, h, new Map(h, m), L, Put, R);
        else
        {
            bool aa = false; foreach (var (k, p, dir) in spots)
            {
                var K = k switch { "row" => Job.Row, "mar" => Job.Marine, "helm" => Job.Helm, "off" => Job.Officer, "aa" => Job.Aa, _ => Job.Hand }; aa |= K == Job.Aa; int oar = 0; if (K == Job.Row) { float b = 1e9f; for (int i = 0; i < h.OarP.Length; i++) { ref readonly var o = ref h.OarP[i]; if (o.Side * p.X < 0) continue; float d = MathF.Abs(o.P.Z - p.Z - (MathF.Abs(dir) > 1.6f ? .35f : 0)); if (d < b) { b = d; oar = i; } } }
                if (K == Job.Row && grip != null && oar < h.OarP.Length && h.OarP[oar].Side * p.X > 0)
                {
                    // 桨手挪到手够得着桨柄的地方：坐着的面朝船尾，手在身前半米；站着推桨的面朝船头
                    ref readonly var o = ref h.OarP[oar]; bool sit = MathF.Abs(dir) > 1.6f; if (sit || t.Fam is not (Fam.Canoe or Fam.Reed)) { float si = MathF.Sign(p.X), u = MathF.Abs(o.P.X) - MathF.Abs(p.X), hand = sit ? .90f : 1.08f, gl = MathF.Max(.2f, MathF.Abs(o.P.X) - grip[oar].X), sl = (grip[oar].Y - o.P.Y) / gl, dy = o.P.Y + MathF.Min(u, gl) * sl - p.Y - hand, up = Math.Clamp(dy, -.08f, .16f); if (sl > .1f) u -= Math.Clamp((dy - up) / sl, -.3f, .35f); u = MathF.Min(MathF.Max(u, .32f), MathF.Max(.15f, gl - .05f)); float px = MathF.Abs(o.P.X) - u, pz = o.P.Z + (sit ? .50f : -.40f); if (sit) px = MathF.Max(px - .40f, MathF.Min(px, h.ShapeAt(pz - .55f, p.Y + up + .05f) - .46f)); /* 腿脚那一截船壳往里收，膝盖别顶出去 */ Put(K, new(si * px, p.Y + up, pz), dir, false, false, oar); continue; }
                }
                bool edge = K == Job.Marine && MathF.Abs(p.X) > h.ShapeAt(p.Z, MathF.Min(h.DeckY(p.Z), p.Y)) - 1.4f; Put(K, p, dir, edge, K == Job.Officer && L.Count % 2 == 0 && MathF.Abs(p.Y - h.DeckY(p.Z)) < 1.5f, oar);
            }
            // 露天炮座旁边的炮手：炮塔、炮廓里的看不见
            Map floor = null; for (int i = 0; i < h.Mounts.Length; i++)
            {
                ref readonly var d = ref h.Mounts[i]; if (d.K is not (MountK.Pivot or MountK.Open or MountK.Ballista or MountK.AaGun) || aa && d.K == MountK.AaGun) continue; float cal = d.Gun >= 0 ? SeaDb.Get.Guns[d.Gun].Cal * .001f : .1f, s = Math.Clamp(cal * 6.5f, .75f, 1.6f); (float u, float v)[] q = d.K switch { MountK.Pivot => [(-.95f, -.7f), (.95f, -.7f), (-1, .9f), (1, .9f), (0, -2.4f)], MountK.Ballista => [(-.55f, -.9f), (.6f, -.8f)], MountK.AaGun => [(.1f, -.75f), (-.7f, -.35f)], _ => [(-.62f * s, -.55f * s), (.66f * s, -.8f * s), (.05f, -1.75f * s), (-.95f * s, -2.3f * s), (.9f * s, -2.7f * s)] };
                // 脚下是炮座旁边最高的那层甲板；转轴在架子顶上的抛石机、弩炮，人也得站在甲板上
                float foot = d.P.Y - (d.K == MountK.Pivot ? 1.15f * Math.Clamp(cal / .23f, .75f, 1.2f) : d.K == MountK.AaGun ? 1.25f : 1.15f); if (m != null) { floor ??= new Map(h, m, true); float b = -99; var (sn, cs) = MathF.SinCos(d.Dir); foreach (var (u, v) in q) { float y = floor.Raw(d.P.X + cs * u + sn * v, d.P.Z + cs * v - sn * u); if (y > d.P.Y - 6 && y < d.P.Y - .3f && y > b) b = y; } if (b > -50) foot = b; }
                for (int j = 0; j < q.Length; j++) L.Add(new Post { K = Job.Mount, I = (short)i, I2 = -1, J = (byte)j, U = q[j].u, V = q[j].v, P = new(d.P.X, foot, d.P.Z), R = R(), On = -1 });
            }
        }
        if (!old && m != null) Fill(t, h, m, L, Put, R); Space(h, m, L, old, R); var A = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(L); foreach (ref var p in A) { if (p.K == Job.Row) continue; float b = .9f; for (int i = 0; i < h.Parts.Length; i++) { ref readonly var q = ref h.Parts[i]; float g = MathF.Abs(q.C.Y + q.Half.Y - p.P.Y); if (g < b && p.P.Y > h.DeckY(p.P.Z) + .6f && MathF.Abs(q.C.X - p.P.X) < q.Half.X + .4f && MathF.Abs(q.C.Z - p.P.Z) < q.Half.Z + .4f) { b = g; p.On = (short)i; } } } return [.. L];
    }
    // 一个站位的人会站到的地方：炮手、靠舷墙的陆战队跟着敌人换舷，两舷都算；来回走的军官、水手整条路都算
    public static int Spots(HullDef h, in Post p, bool old, Span<Vector3> o)
    {
        if (p.K == Job.Mount) { ref readonly var d = ref h.Mounts[p.I]; var (sn, cs) = MathF.SinCos(d.Dir); o[0] = new(p.P.X + cs * p.U + sn * p.V, p.P.Y, p.P.Z + cs * p.V - sn * p.U); return 1; }
        if (p.K == Job.Gun) { float x = MathF.Abs(p.P.X) + p.U; o[0] = new(x, p.P.Y, p.P.Z + p.V); o[1] = new(-x, p.P.Y, p.P.Z + p.V); return 2; }
        o[0] = p.P; if (p.K == Job.Marine && p.Rail && old) { o[1] = new(-p.P.X, p.P.Y, p.P.Z); return 2; } if (!p.Pace) return 1; for (int i = 0; i < 9; i++) o[i] = p.P + new Vector3(0, 0, (i - 4) * .875f); return 9;
    }
    // 人和人至少隔这么远（米），陆战队肩并肩可以近些；管炮、操桨、掌舵的位置是定死的，别人让他们，让不开的就不站
    const float Gap = .8f, Rank = .55f; static float Apart(Job a, Job b) => a == Job.Marine && b == Job.Marine ? Rank : Gap; static bool Moves(Job k) => k is Job.Officer or Job.Hand or Job.Marine; static readonly Vector2 Deckhouse = new(.12f, 1.75f);
    static void Space(HullDef h, RMesh m, List<Post> L, bool old, Func<float> R)
    {
        var at = new List<(Vector3 p, int who, Job k)>(); Span<Vector3> o = stackalloc Vector3[9]; Map map = null; HashSet<(int, int)> box = null;
        for (int i = 0; i < L.Count; i++) if (!Moves(L[i].K)) { int n = Spots(h, L[i], old, o); for (int k = 0; k < n; k++) at.Add((o[k], i, L[i].K)); }
        bool Free(in Post p, Span<Vector3> o)
        {
            int n = Spots(h, p, old, o);
            for (int k = 0; k < n; k++)
            {
                // 飞行甲板的静态站位也要让开会降下去的台面。
                if (h.Fly is { } d && MathF.Abs(o[k].Y - d.Y) < 1.5f)
                    foreach (var l in d.Lifts) if (MathF.Abs(o[k].X - l.X) < l.HalfX + .65f && MathF.Abs(o[k].Z - l.Z) < l.HalfZ + .65f) return false;
                foreach (var (q, _, j) in at) { float g = Apart(p.K, j); if (MathF.Abs(q.Y - o[k].Y) < 1.5f && (q.X - o[k].X) * (q.X - o[k].X) + (q.Z - o[k].Z) * (q.Z - o[k].Z) < g * g) return false; }
            }
            return true;
        }
        // 挪过去的地方：同一层甲板，走的那条路上没有舱口、天窗、绞盘、桅
        bool Clear(in Post p, Span<Vector3> o) { int n = Spots(h, p, old, o); for (int k = 0; k < n; k++) for (int e = 0; e < 5; e++) { float x = o[k].X + (e == 1 ? .3f : e == 2 ? -.3f : 0), z = o[k].Z + (e == 3 ? .3f : e == 4 ? -.3f : 0); if (MathF.Abs(map.Raw(x, z) - p.P.Y) > .35f || box.Contains(((int)MathF.Floor(x * 2), (int)MathF.Floor(z * 2)))) return false; } return true; }
        void Look() { if (map != null) return; map = new Map(h, m, !old); box = Boxes(m, map); }
        for (int pass = 0; pass < 3; pass++) for (int i = 0; i < L.Count; i++)
            {
                var p = L[i]; if (p.K != (pass == 0 ? Job.Marine : pass == 1 ? Job.Officer : Job.Hand)) continue; bool ok = Free(p, o); if (ok && old && pass > 0 && m != null) { Look(); ok = Clear(p, o); }
                if (!ok && p.Pace) { p.Pace = false; ok = Free(p, o); if (ok && old && m != null) { Look(); ok = Clear(p, o); } }
                if (!ok && !p.Rail && m != null) { Look(); var c = p; float a0 = R() * 6.28f; for (int k = 1; k < 90 && !ok; k++) { float a = a0 + k * 2.4f, r = .45f * MathF.Sqrt(k); c.P = p.P + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r); float y = map.Raw(c.P.X, c.P.Z); if (MathF.Abs(y - p.P.Y) > .35f) continue; c.P.Y = y; ok = Free(c, o) && Clear(c, o); } if (ok) p = c; }
                if (!ok) { L.RemoveAt(i--); for (int k = 0; k < at.Count; k++) if (at[k].who > i) at[k] = (at[k].p, at[k].who - 1, at[k].k); continue; }
                L[i] = p; int n = Spots(h, p, old, o); for (int k = 0; k < n; k++) at.Add((o[k], i, p.K));
            }
    }
    // 弃船时人站过去的地方：两舷舷墙里面一溜，避开炮、艇和上层建筑；里外两排错开
    public static Vector3[] Rail(HullDef h, RMesh m, bool old)
    {
        var o = new List<Vector3>(); if (m == null) return []; var map = new Map(h, m, !old); var box = Boxes(m, map); for (int r = 0; r < 2; r++) for (float z = -h.L * .5f + 2.5f + r * .45f; z < h.L * .5f - 2.5f; z += .95f)
        {
            float dk = h.DeckY(z); for (int k = -1; k <= 1; k += 2)
            {
                // 舷边那一条真正踩得到的甲板：船中间常有高一层的甲板室，量体给的高度是它的顶
                float w = h.ShapeAt(z, dk - .3f) - .55f, y = map.Y(w * k, z); if (y < MathF.Max(.4f, dk - 4) || y > dk + .6f) continue; w = MathF.Min(w, h.ShapeAt(z, y - .3f) - .55f); float x = 0; bool bad = true;
                // 木船的舷墙往里收，从船边往里一步步让，最多让两米多
                for (int g0 = 0; g0 < 7 && bad; g0++) { x = (w - g0 * .35f - r * .85f) * k; if (x * k < .3f) break; bad = MathF.Abs(map.Y(x, z) - y) > .5f; for (int e = 0; e < 5 && !bad; e++) bad = box.Contains(((int)MathF.Floor((x + (e == 1 ? .25f : e == 2 ? -.25f : 0)) * 2), (int)MathF.Floor((z + (e == 3 ? .25f : e == 4 ? -.25f : 0)) * 2))); }
                for (int i = 0; i < h.Mounts.Length && !bad; i++) { ref readonly var d = ref h.Mounts[i]; float cal = d.Gun >= 0 ? SeaDb.Get.Guns[d.Gun].Cal * .001f : .1f, g = d.K == MountK.Turret ? Math.Clamp(cal * 12, 1.2f, 6) : Math.Clamp(cal * 5, .7f, 1.4f); bad = d.P.Y > y - 1 && d.P.Y < y + 4 && MathF.Abs(d.P.Z - z) < g && MathF.Abs(d.P.X - x) < MathF.Max(g, 1.6f); }
                if (!bad) o.Add(new(x, y, z));
            }
        }
        return [.. o];
    }
    // 甲板上脚踝到头顶这么高的地方有东西的格子（半米一格）
    static HashSet<(int, int)> Boxes(RMesh m, Map map)
    {
        var o = new HashSet<(int, int)>(); for (int t = 0; t < m.I.Length; t += 3)
        {
            int k = m.B[m.I[t] * m.NB + ShipPack.Kind]; if (k > 1) continue; m.Pos(m.I[t], out float ax, out float ay, out float az); m.Pos(m.I[t + 1], out float bx, out float by, out float bz); m.Pos(m.I[t + 2], out float cx, out float cy, out float cz); float l = MathF.Max(MathF.Abs(bx - ax) + MathF.Abs(by - ay) + MathF.Abs(bz - az), MathF.Max(MathF.Abs(cx - ax) + MathF.Abs(cy - ay) + MathF.Abs(cz - az), MathF.Abs(cx - bx) + MathF.Abs(cy - by) + MathF.Abs(cz - bz))); int n = Math.Clamp((int)(l / .4f) + 1, 1, 40);
            for (int i = 0; i <= n; i++) for (int j = 0; i + j <= n; j++) { float u = i / (float)n, v = j / (float)n, x = ax + (bx - ax) * u + (cx - ax) * v, y = ay + (by - ay) * u + (cy - ay) * v, z = az + (bz - az) * u + (cz - az) * v, d = y - map.Raw(x, z); if (d > Deckhouse.X && d < Deckhouse.Y) o.Add(((int)MathF.Floor(x * 2), (int)MathF.Floor(z * 2))); }
        }
        return o;
    }
    // 站得太近的有几对（自检用）
    public static int Crowded(HullDef h, Post[] ps, bool old, float slack = .05f)
    {
        Span<Vector3> a = stackalloc Vector3[9], b = stackalloc Vector3[9]; int c = 0; for (int i = 0; i < ps.Length; i++) { if (!Moves(ps[i].K)) continue; int n = Spots(h, ps[i], old, a); for (int j = 0; j < ps.Length; j++) { if (j == i || j < i && Moves(ps[j].K)) continue; float gap = Apart(ps[i].K, ps[j].K) - slack; int q = Spots(h, ps[j], old, b); bool hit = false; for (int x = 0; x < n && !hit; x++) for (int y = 0; y < q && !hit; y++) hit = MathF.Abs(a[x].Y - b[y].Y) < 1.5f && new Vector2(a[x].X - b[y].X, a[x].Z - b[y].Z).Length() < gap; if (hit) c++; } } return c;
    }
    // 造船时没留站位、或者留得太少的船：航母的飞行甲板两边站勤务，别的船在露天甲板两舷找地方站几个水手、一个军官
    static void Fill(ShipType t, HullDef h, RMesh m, List<Post> L, Action<Job, Vector3, float, bool, bool, int> put, Func<float> R)
    {
        bool lead = false; foreach (var p in L) lead |= p.K is Job.Helm or Job.Officer; bool air = h.Fly != null && h.L > 90; if (t.Sub || lead && !air) return; int n = 0, want = h.L > 60 ? 8 : h.L > 25 ? 3 : 0;
        if (air)
        {
            var d = h.Fly; want = Math.Clamp((int)(h.L / 7), 12, 40); for (int i = 0; i < want; i++) { bool left = (i & 1) == 0; float z = d.Z0 + (d.Z1 - d.Z0) * (.05f + .88f * (i + R()) / want), w = left ? d.Left(z) : d.Right(z), x = (left ? 1 : -1) * MathF.Max(1, w - .9f - 1.2f * R()); foreach (var q in d.Blocks) if (x > q.X0 - .5f && x < q.X1 + .5f && z > q.Z0 - .5f && z < q.Z1 + .5f) x = q.X0 + q.X1 > 0 ? q.X0 - 1 : q.X1 + 1; put(i % 9 == 4 ? Job.Officer : Job.Hand, new(x, d.Y, z), (left ? -1.3f : 1.3f) + (R() - .5f) * 1.4f, false, false, 0); }
            if (lead) return;
        }
        var map = new Map(h, m, true); n = 0; want = air ? 0 : want;
        for (int i = 0; i < 40 && n < want; i++) { int e = (i & 1) * 2 - 1; float z = (R() - .5f) * .8f * h.L, d = h.DeckY(z), x = e * MathF.Max(.4f, h.ShapeAt(z, d - .2f) - 1); float y = map.Raw(x, z); if (y < -50 || MathF.Abs(y - d) > .5f) continue; put(Job.Hand, new(x, y, z), e * 1.4f + (R() - .5f), false, false, 0); n++; }
        for (int i = 0; i < 40; i++) { float z = h.L * (-.34f + i * .012f), y = map.Raw(.5f, z), d = h.DeckY(z); if (y > -50 && MathF.Abs(y - d) < (i < 25 ? .5f : 1.6f)) { put(Job.Officer, new(.5f, y, z), .2f, false, false, 0); return; } } float by = map.Raw(.5f, h.Bridge.Z); if (by > -50) put(Job.Officer, new(.5f, by, h.Bridge.Z), .2f, false, false, 0);
    }
    // 风帆战列舰、巡防舰：艉楼上的陆战队和军官，舵轮，桅边拉索的水手，露天甲板上每门炮五个人
    static void Line(ShipType t, HullDef h, Map map, List<Post> L, Action<Job, Vector3, float, bool, bool, int> put, Func<float> R)
    {
        float z0 = -h.L * .46f, zp = -99; float last = map.Y(1, z0); for (float z = z0; z < -h.L * .05f; z += .5f) { float y = map.Y(1, z); if (y < -50) continue; if (last > -50 && last - y > 1.2f) { zp = z; break; } last = y; } bool poop = zp > -90; float Half(float z) { float e = map.Edge(z); return e > .8f ? e : MathF.Max(.8f, h.ShapeAt(z, h.DeckY(z)) - .5f); }
        void P(Job k, float x, float z, float a, bool rail = false, bool pace = false) { float w = Half(z); x = Math.Clamp(x, -w + .55f, w - .55f); float y = map.Y(x, z); if (y > -50) put(k, new(x, y, z), a, rail, pace, 0); }
        // 炮：右舷对着的那门记在一起，人跟着敌人那一舷走
        for (int i = 0; i < h.Mounts.Length; i++)
        {
            ref readonly var d = ref h.Mounts[i]; if (d.K != MountK.Port || d.P.X <= 0) continue; float y = map.Y(d.P.X - 1.6f, d.P.Z); if (y < -50 || d.P.Y < y || d.P.Y > y + 2.2f) continue; int o = -1; float b = 1.2f; for (int j = 0; j < h.Mounts.Length; j++) { ref readonly var e = ref h.Mounts[j]; if (e.K != MountK.Port || e.P.X >= 0) continue; float g = MathF.Abs(e.P.Z - d.P.Z) + MathF.Abs(e.P.Y - d.P.Y); if (g < b) { b = g; o = j; } }
            (float u, float v)[] q = [(-.95f, .80f), (-.95f, -.80f), (-1.9f, .62f), (-1.75f, -1), (-3, .12f)]; for (int j = 0; j < 5; j++) L.Add(new Post { K = Job.Gun, I = (short)i, I2 = (short)o, J = (byte)j, U = q[j].u, V = q[j].v, P = new(d.P.X, y, d.P.Z), R = R(), On = -1 });
        }
        float wh = poop ? zp + 1.7f : -h.L * .30f; P(Job.Helm, 1.25f, wh, 0); P(Job.Helm, -1.25f, wh, 0); if (h.L > 50) P(Job.Helm, 1.25f, wh + .8f, 0); float aft = poop ? (zp - h.L * .5f) * .5f : -h.L * .38f; P(Job.Officer, 1.6f, aft, .3f, false, true); P(Job.Officer, -1.9f, aft + 2.6f, -.5f); P(Job.Officer, -.9f, wh + 3.2f, 2.6f); if (h.L > 45) P(Job.Officer, .8f, h.L * .30f, .2f, false, true);
        foreach (var (s, n) in new[] { (-.22f, 5), (-.06f, 4), (.05f, 6), (.15f, 6), (.21f, 4), (.31f, 5), (.40f, 4) }) for (int i = 0; i < n; i++) { int e = (i & 1) == 1 ? 1 : -1; float z = s * h.L + (R() - .5f) * 2.6f; P(Job.Hand, e * Half(z) * (.30f + .52f * R()), z, e * (R() * 1.2f + .3f), false, i == 3); }
        int N = h.L > 50 ? 24 : h.L > 40 ? 16 : 7; for (int i = 0; i < N; i++) { float k = i / (float)N, z = poop && k < .4f ? -h.L * .46f + k / .4f * (zp + h.L * .46f - .6f) : (poop ? zp + 1.2f : -h.L * .4f) + (poop ? (k - .4f) / .6f : k) * (h.L * .62f); P(Job.Marine, Half(z) - .55f, z, MathF.PI / 2, true); }
    }
}
