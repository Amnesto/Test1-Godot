using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Era.Sim;

// 弹道碰到人、马、象、战车、盾牌的几何。局部坐标 +x 左 +y 上 +z 前，见 docs/spec/physics.md 第 3 节
public sealed partial class Phys
{
    const byte Stand = 0, Crouch = 1, Flat = 2, Rider = 3, Ele = 4, Car = 5;                          // Flat：趴着或者倒地
    const byte PMan = 0, PBeast = 1, PNeck = 2, PLeg = 3, PCrew = 4, PCar = 5;                        // 打中的是哪一块：人、牲口身子、头颈、腿、象背和战车上的人、车身

    // 每刻按格子顺序排好的一份身体，连续内存，查起来快。X Z 是这一刻开始时的位置，Dx Dz 是这一刻里走的路
    struct Bod { public float X, Z, Dx, Dz, Y, Top, Rad, Sn, Cs; public int I; public short Un; public byte Fac, K, Sh; }
    Bod[] _bod = []; float _radMax = 1; Action<int> _bodJob; const int BP = 1024;
    void BuildBod()
    {
        var g = B.Grid; if (_bod.Length < g.Count) _bod = new Bod[Math.Max(1024, B.M.N)]; if (B.Tick % 32 == 1 || _radMax <= 1) { float r = 1.05f; var m = B.M.Mnt; for (int i = 0; i < m.Length; i++) r = MathF.Max(r, m[i] switch { Mount.Horse => 1.5f, Mount.Elephant => 2.4f, Mount.Chariot => 2.8f, _ => 1.05f }); _radMax = r; }
        int n = (g.Count + BP - 1) / BP; if (B.Serial || n < 3) for (int c = 0; c < n; c++) _bodJob(c); else Parallel.For(0, n, _bodJob);
    }
    void BodPart(int c)
    {
        var M = B.M; var it = B.Grid.Items; int e = Math.Min(B.Grid.Count, (c + 1) * BP); float t = B.T;
        for (int k = c * BP; k < e; k++)
        {
            int i = it[k]; ref var b = ref _bod[k]; b.I = i; if (!M.Here(i)) { b.Rad = -1; continue; }
            b.X = M.Px[i]; b.Z = M.Pz[i]; b.Dx = M.X[i] - b.X; b.Dz = M.Z[i] - b.Z; if (b.Dx * b.Dx + b.Dz * b.Dz > 4) { b.X = M.X[i]; b.Z = M.Z[i]; b.Dx = b.Dz = 0; }
            (b.Sn, b.Cs) = MathF.SinCos(M.Dir[i]); b.Y = M.Y[i]; b.Un = M.Un[i]; b.Fac = B.Units[b.Un].Fac; var d = Db.Bodies[M.Body[i]]; float s = d.Scale * d.Height; b.Sh = (byte)(d.Shield != null && M.Shield[i] > .05f ? 1 : 0);
            b.K = M.Mnt[i] switch { Mount.Horse => Rider, Mount.Elephant => Ele, Mount.Chariot => Car, _ => M.Stun[i] > t || M.Sta[i] == Pose.Prone ? Flat : M.Sta[i] == Pose.Crouch ? Crouch : Stand };
            (b.Top, b.Rad) = b.K switch { Stand => (s, .34f), Crouch => (M.Up[i] != 0 ? s * .83f : s * .61f, .42f), Flat => (.35f, .92f), Rider => (1.35f + s * .58f, 1.4f), Ele => (4, 2.35f), _ => (2.3f, 2.7f) }; if (b.Sh != 0) b.Rad = MathF.Max(b.Rad, .72f); // 蹲在掩体后探身：露到胸口高
        }
    }

    // 直立的身体：在 u 的范围里取几点，看落在哪个部位。t：0 站 1 蹲 2 骑着。返回线段比例，没打中 −1
    static readonly float[][] Lv = [[.47f, .63f, .82f, .87f], [.30f, .50f, .72f, .79f], [-1, .38f, .72f, .78f]];
    static float Upright(float lx, float oy, float lz, float vx, float vy, float vz, float hw, float hl, float H, int t, float lim, out Zone z, out float cos)
    {
        z = Zone.Thorax; cos = 1; float hd = MathF.Max(1e-4f, MathF.Sqrt(vx * vx + vz * vz)), ca = MathF.Abs(vz) / hd, sa = MathF.Abs(vx) / hd, w = ca * hw + sa * hl, c = ca * hl + sa * hw, s = MathF.Abs(lx * vz - lz * vx) / hd; if (s > w) return -1;
        float p0 = (lx * vx + lz * vz) / hd, u0 = (-c - p0) / hd, u1 = (c - p0) / hd; if (MathF.Abs(vy) > 1e-6f) { float a = -oy / vy, b = (H - oy) / vy; if (a > b) (a, b) = (b, a); u0 = MathF.Max(u0, a); u1 = MathF.Min(u1, b); } else if (oy < 0 || oy > H) return -1; if (u0 > u1) return -1;
        var L = Lv[t]; bool flat = MathF.Abs(vy) * c < .05f * hd; int n = flat ? 1 : 5;
        for (int k = 0; k < n; k++)
        {
            float u = flat ? Math.Clamp(-p0 / hd, u0, u1) : u0 + (u1 - u0) * (k + .02f) / 4.04f; if (u < 0 || u > lim) continue; float y = oy + vy * u, f = y / H, l = p0 + u * hd; if (f < 0 || f > 1) continue;
            if (f > L[3]) { if (s * s + l * l < .0105f) { z = Zone.Head; cos = MathF.Sqrt(MathF.Max(.12f, 1 - s * s / .0105f)); return u; } continue; }
            if (f > L[2]) { if (s * s + l * l < .0055f) { z = Zone.Neck; return u; } continue; }
            if (f > L[0]) { z = s > w * .667f ? Zone.Arms : f > L[1] ? Zone.Thorax : Zone.Abdomen; cos = MathF.Sqrt(MathF.Max(.12f, 1 - .75f * s * s / (w * w))); return u; }
            if (t == 1 ? s < w : s > .02f * ca && s < .16f * ca + .11f * sa) { z = Zone.Legs; cos = .9f; return u; }
        }
        return -1;
    }
    // 局部坐标里的盒子。只认从外面打进来的，返回线段比例或 −1；face 0 侧面 1 前后 2 上下
    static float Slab(float ox, float oy, float oz, float vx, float vy, float vz, float x, float y0, float y1, float z0, float z1, float lim, out int face)
    {
        float t0 = 0, t1 = lim; face = -1; return Ax(ox, vx, -x, x, 0, ref t0, ref t1, ref face) && Ax(oz, vz, z0, z1, 1, ref t0, ref t1, ref face) && Ax(oy, vy, y0, y1, 2, ref t0, ref t1, ref face) && face >= 0 ? t0 : -1;
        static bool Ax(float o, float v, float lo, float hi, int id, ref float t0, ref float t1, ref int f) { if (MathF.Abs(v) < 1e-9f) return o >= lo && o <= hi; float m = (lo - o) / v, n = (hi - o) / v; if (m > n) (m, n) = (n, m); if (m > t0) { t0 = m; f = id; } if (n < t1) t1 = n; return t0 <= t1; }
    }
    // 盾：身前 .35 米的一块板。left 剩几成宽。返回比例或 −1
    static float ShieldHit(ShieldDef d, ShieldAt at, float left, float baseY, float top, float lx, float oy, float lz, float vx, float vy, float vz, float lim, out float cos)
    {
        cos = 1; float w = d.W * .5f * left, h = d.H * .5f, u, x, y; bool round = MathF.Abs(d.W - d.H) < .02f; float len = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
        if (at == ShieldAt.Over) { if (vy >= 0) return -1; u = (baseY + top + .08f - oy) / vy; if (u < 0 || u > lim) return -1; x = lx + vx * u; y = lz + vz * u; if (MathF.Abs(x) > w || MathF.Abs(y) > h) return -1; cos = -vy / len; return u; }
        float cx = .06f; if (at == ShieldAt.Locked) w *= 1.3f; else if (at == ShieldAt.Away) { w *= .55f; cx = .28f; }
        float zp = at == ShieldAt.Slung ? -.22f : .35f; if (at == ShieldAt.Slung ? vz <= 0 : vz >= 0) return -1; u = (zp - lz) / vz; if (u < 0 || u > lim) return -1;
        x = lx + vx * u - cx; y = oy + vy * u - baseY - MathF.Max(h, top * .825f - h); if (round ? x * x / (w * w) + y * y / (h * h) > 1 : MathF.Abs(x) > w || MathF.Abs(y) > h) return -1; cos = MathF.Abs(vz) / len; return u;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] float Dice(int id, int man, int n) => new Rand(B.Seed, n, id, Use.Hit, man).F();   // 同一发对同一个人每次都一样，和线程、刻数无关
    static readonly float[] Cov = [1, 1, .86f, 1, 1, 1, 1, 1, 1, 1, .72f, .9f, 1, .95f, 1, 1];                                                  // 没有几何的掩护：灌木、乱石、院落、水田。乘在露出的面积上

    // 线段 a→a+d 打不打得中这个身体，比 lim 更近才算。tau 是这一刻走到几成
    bool Test(in Bod b, int id, Vector3 a, Vector3 d, float tau, float lim, ref Hit h)
    {
        var M = B.M; int i = b.I; if (M.Alive[i] == 0) return false; float dx = a.X - b.X - b.Dx * tau, dz = a.Z - b.Z - b.Dz * tau, oy = a.Y - b.Y, lx = b.Cs * dx - b.Sn * dz, lz = b.Sn * dx + b.Cs * dz, vx = b.Cs * d.X - b.Sn * d.Z, vz = b.Sn * d.X + b.Cs * d.Z, vy = d.Y, u = -1, cos = 1; var z = Zone.Thorax; byte part = PMan; int f;
        void Take(ref float u, float q, byte p, Zone zn, ref byte part, ref Zone z, ref float cos) { if (q >= 0 && (u < 0 || q < u)) { u = q; part = p; z = zn; cos = .9f; } }
        switch (b.K)
        {
            case Stand: u = Upright(lx, oy, lz, vx, vy, vz, .24f, .15f, b.Top, 0, lim, out z, out cos); break;
            case Crouch: u = Upright(lx, oy, lz, vx, vy, vz, .26f, .30f, b.Top, 1, lim, out z, out cos); break;
            case Flat:                                                                                        // 趴着，头朝前。从正面看：头 45%、臂 35%、胸 20%
                u = Slab(lx, oy, lz, vx, vy, vz, .25f, 0, .32f, -.85f, .85f, lim, out f); if (u < 0) break; { float x = MathF.Abs(lx + vx * u), w = lz + vz * u, y = oy + vy * u; if (y > (w > .5f ? .32f : w > -.1f ? .27f : .19f)) { u = -1; break; } z = f == 1 && vz < 0 || w > .5f ? x < .115f ? Zone.Head : x < .165f ? Zone.Thorax : Zone.Arms : w > .1f ? x > .18f ? Zone.Arms : Zone.Thorax : w > -.15f ? Zone.Abdomen : Zone.Legs; cos = .8f; }
                break;
            case Rider:
                u = Upright(lx, oy - 1.35f, lz + .05f, vx, vy, vz, .24f, .18f, b.Top - 1.35f, 2, lim, out z, out cos);
                Take(ref u, Slab(lx, oy, lz, vx, vy, vz, .275f, .75f, 1.50f, -.775f, .775f, lim, out _), PBeast, Zone.Thorax, ref part, ref z, ref cos); Take(ref u, Slab(lx, oy, lz, vx, vy, vz, .13f, 1.3f, 2.1f, .65f, 1.35f, lim, out _), PNeck, Zone.Neck, ref part, ref z, ref cos);
                { float q = Slab(lx, oy, lz, vx, vy, vz, .25f, 0, .75f, -.75f, .75f, lim, out _); if (q >= 0 && Dice(id, i, 1) < .35f) Take(ref u, q, PLeg, Zone.Legs, ref part, ref z, ref cos); q = Slab(lx, oy, lz, vx, vy, vz, .40f, .85f, 1.40f, -.12f, .18f, lim, out _); Take(ref u, q, PMan, Zone.Legs, ref part, ref z, ref cos); }
                break;
            case Ele:
                Take(ref u, Slab(lx, oy, lz, vx, vy, vz, .75f, 1, 2.8f, -1.3f, 1.3f, lim, out _), PBeast, Zone.Thorax, ref part, ref z, ref cos); Take(ref u, Slab(lx, oy, lz, vx, vy, vz, .45f, 1.7f, 2.9f, 1.3f, 2.2f, lim, out _), PNeck, Zone.Head, ref part, ref z, ref cos);
                { float q = Slab(lx, oy, lz, vx, vy, vz, .65f, 0, 1, -1.1f, 1.1f, lim, out _); if (q >= 0 && Dice(id, i, 1) < .5f) Take(ref u, q, PLeg, Zone.Legs, ref part, ref z, ref cos); q = Slab(lx, oy, lz, vx, vy, vz, .7f, 2.8f, 4, -.8f, .8f, lim, out _); if (q >= 0 && Dice(id, i, 2) < .5f) Take(ref u, q, PCrew, Zone.Thorax, ref part, ref z, ref cos); }
                break;
            default:                                                                                          // 战车：前面两匹马，后面车厢站着人
                { float q = Slab(lx, oy, lz, vx, vy, vz, .75f, .75f, 1.5f, .5f, 2.1f, lim, out _); if (q >= 0 && Dice(id, i, 1) < .8f) Take(ref u, q, PBeast, Zone.Thorax, ref part, ref z, ref cos); q = Slab(lx, oy, lz, vx, vy, vz, .6f, 1.3f, 2.1f, 2.0f, 2.6f, lim, out _); if (q >= 0 && Dice(id, i, 2) < .4f) Take(ref u, q, PNeck, Zone.Neck, ref part, ref z, ref cos); q = Slab(lx, oy, lz, vx, vy, vz, .7f, 0, .75f, .5f, 2.1f, lim, out _); if (q >= 0 && Dice(id, i, 3) < .35f) Take(ref u, q, PLeg, Zone.Legs, ref part, ref z, ref cos); }
                { float q = Slab(lx, oy, lz, vx, vy, vz, .45f, 1.1f, 2.3f, -1.2f, -.1f, lim, out _); if (q >= 0 && Dice(id, i, 4) < .75f) Take(ref u, q, PCrew, oy + vy * q > 2.05f ? Zone.Head : Zone.Thorax, ref part, ref z, ref cos); Take(ref u, Slab(lx, oy, lz, vx, vy, vz, .6f, .4f, 1.1f, -1.2f, -.1f, lim, out _), PCar, Zone.Abdomen, ref part, ref z, ref cos); }
                break;
        }
        bool sh = false; float c2 = 1; if (b.Sh != 0 && b.K <= Rider) { float s = ShieldHit(Db.Bodies[M.Body[i]].Shield, M.ShAt[i], M.Shield[i], b.K == Rider ? 1.05f : 0, b.K == Rider ? 1.35f : b.K == Flat ? .4f : b.Top, lx, oy, lz, vx, vy, vz, lim, out c2); if (s >= 0 && (u < 0 || s <= u)) { sh = true; if (u < 0) part = 255; u = s; } }
        if (u < 0) return false; if (M.In[i] < 0) { float c = Cov[B.L.At(b.X, b.Z) & 15]; if (c < 1 && b.K < Ele && Dice(id, i, 5) > c) return false; }
        h.What = WMan; h.S = u; h.Id = i; h.Part = part; h.Z = z; h.Cos = cos; h.Cos2 = c2; h.Shield = sh; h.Rear = vz > 0; h.P = a + d * u; return true;
    }

    // 开火前看一眼：枪口前面 reach 米、张角 spread 弧度里有没有自己人（同一编队 4 米以内的会让开）。并行阶段可以调用；只读上一刻的位置
    public bool Clear(int man, Vector3 from, Vector3 to, float spread = .04f, float reach = 6, bool rule4 = true)
    {
        var M = B.M; int un = M.Un[man]; byte fac = B.Units[un].Fac; float dx = to.X - from.X, dz = to.Z - from.Z, L = MathF.Max(.1f, M0.Hyp(dx, dz)), ex = dx / L, ez = dz / L, sl = (to.Y - from.Y) / L; reach = MathF.Min(reach, L); float mx = from.X + ex * reach * .5f, mz = from.Z + ez * reach * .5f;
        foreach (int j in B.Grid.Around(mx, mz, reach * .5f + 1))
        {
            if (j == man || M.Alive[j] != 1) continue; float rx = M.Px[j] - from.X, rz = M.Pz[j] - from.Z, al = rx * ex + rz * ez; if (al < .1f || al > reach) continue; if (MathF.Abs(rx * ez - rz * ex) > .26f + spread * al) continue; if (B.Foe(fac, B.Units[M.Un[j]].Fac)) continue; if (rule4 && M.Un[j] == un && rx * rx + rz * rz < 16) continue;
            float h = M.Sta[j] switch { Pose.Prone => .35f, Pose.Crouch => 1.05f, _ => M.Mnt[j] == Mount.Foot ? 1.75f : 2.5f }, y = from.Y + sl * al; if (y - spread * al < M.Py[j] + h) return false;
        }
        return true;
    }
}
