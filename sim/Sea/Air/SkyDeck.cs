using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 飞行甲板。每架飞机在甲板上占一块真的地方：停机位、升降机、弹射器、跑道都不许两架叠在一起，挪动要先找一条碰不着别人的路。
// 直通甲板：放飞的时候后半截排着队、前半截空出来滑跑；收飞机的时候后半截空出来，落下来的停到阻拦网前面，再从前面的升降机送下去。两件事不能一起干，要先腾甲板。
// 斜角甲板：跑道单独一条，停机位在外面，弹射和回收互不耽误。直升机、垂直起降的在哪个空位都能起落。小船只有后面一块平台。
// 坐标都是船坐标（x 左舷为正，z 船头为正）。Craft.Cell：≥0 停机位；−1 在跑道或平台上；−2−i 第 i 部升降机上；−20−i 第 i 部弹射器上
public sealed partial class SeaSky
{
    [StructLayout(LayoutKind.Auto)] public struct Kind { public short Def; public byte Role; public int All, Ready, Lost, Moved, RestN; public float[] Rest; }                       // 一种飞机：机库里备好的 Ready，整备的每架几时好；All = Ready + RestN + 在外面的（甲板、天上）+ Lost + Moved
    [StructLayout(LayoutKind.Auto)] public struct Cell { public float X, Z, D; public bool Aft, Fore; public int Who; }
    [StructLayout(LayoutKind.Auto)] public struct Lift { public float Y, T; public byte St; public int Who; }                                                                      // Y 低下去几米；St 0 在上面空着 1 送飞机下去 2 在下面 3 上来 4 空着下去；T 在下面还要等几秒
    [StructLayout(LayoutKind.Auto)] public struct Cata { public float Next; public int Who; public CatDef D; }
    public sealed class SkyDeck
    {
        public SeaShip S; public DeckDef D; public Kind[] G; public Cell[] C = []; public Lift[] L = []; public Cata[] K = []; public Vector3[] Spots = []; public readonly int[] On = new int[128]; public int OnN; public bool Pad, Angled, Vert, Swap;
        public int Mov, MovN, MovCell; public float MovS; public readonly float[] Px = new float[256], Pz = new float[256], Pd = new float[256]; public byte Then; public bool Hot;    // 正在挪的那一架和它的路；Then 到了以后：0 停下 1 滑跑 2 上弹射器 3 上升降机 4 垂直起飞；Hot 这条路要横过跑道
        public float RunX, HalfW, HalfL, Y, Z0, Z1, Front, Barrier, LandDir, Stop, TryAt, LandNext, Stuck, LineAt, LaneAt, TrapAt = -99, SlotAt, Wait4, Wide, StripW = 7.5f; public Vector3 Touch; public int Circ, Fin, Ask, Guest; public byte Mode; public bool Ok, Jets;
    }
    public SkyDeck[] _dk; int[] _decks = []; const float LaneW = 3;

    void DeckStart()
    {
        _dk = new SkyDeck[_n]; var L = new List<int>(); foreach (var s in B.Ships)
        {
            if (s.T.Air.Length == 0) continue; var f = s.H.Fly; var k = new SkyDeck { S = s, D = f, Pad = f == null || f.Helo, G = new Kind[s.T.Air.Length] }; for (int i = 0; i < k.G.Length; i++) { var a = s.T.Air[i]; k.G[i] = new Kind { Def = (short)B.Db.Plane[a.Plane].Id, Role = a.Role, All = a.N, Ready = a.N, Rest = new float[a.N + 32] }; }
            if (k.Pad) PadStart(k); else CarrierStart(k); _dk[s.Id] = k; L.Add(s.Id);
        }
        _decks = [.. L]; PushStart();
    }
    void PadStart(SkyDeck k)
    {
        var s = k.S; k.Y = k.D?.Y ?? s.H.Fb; k.Spots = k.D is { Spots.Length: > 0 } ? k.D.Spots : [new Vector3(0, k.Y, -s.H.L * .43f)]; k.C = new Cell[k.Spots.Length]; for (int i = 0; i < k.C.Length; i++) k.C[i] = new Cell { X = k.Spots[i].X, Z = k.Spots[i].Z, Aft = true, Fore = true }; k.Vert = true;
    }
    void CarrierStart(SkyDeck k)
    {
        var s = k.S; var f = k.D; float hl = 4, hw = 3, span = 8; bool jet = false, fixedW = false; float rotor = 0; foreach (ref var g in k.G.AsSpan()) { ref var p = ref _pf[g.Def]; var d = B.Db.Planes[g.Def]; hl = MathF.Max(hl, p.Len * .5f); hw = MathF.Max(hw, p.Fold * .5f); if (!d.Heli) span = MathF.Max(span, d.Span); else rotor = MathF.Max(rotor, d.Span * .5f + .5f); jet |= d.Jet && !d.Vtol; fixedW |= !d.Heli && !(d.Vtol && d.Climb < 100); }
        k.Y = f.Y; k.Z0 = f.Z0; k.Z1 = f.Z1; k.HalfL = hl; k.HalfW = hw; k.Front = f.Front; k.Barrier = f.Barrier; k.LandDir = f.LandDir; k.Stop = MathF.Max(25, f.Stop); k.Touch = f.Touch; k.Angled = MathF.Abs(f.LandDir) > .03f; k.Vert = !fixedW;
        k.Jets = jet; k.StripW = f.Strip.Length > 4 ? MathF.Max(f.Strip[4], span * .5f + 1) : span * .5f + (k.Angled ? 2 : 1);      // 跑道半宽：至少让最宽的那种飞机展着翅膀落下来
        k.L = new Lift[f.Lifts.Length]; float len = f.Z1 - f.Z0, w = f.Left(0) + f.Right(0); var cats = f.Cats; if (cats.Length == 0 && jet) cats = w > 34 ? [new CatDef { P = new Vector3(w * .22f, f.Y, f.Z1 - 82), Len = 76 }, new CatDef { P = new Vector3(-w * .22f, f.Y, f.Z1 - 82), Len = 76 }] : [new CatDef { P = new Vector3(0, f.Y, f.Z1 - 82), Len = 76 }];   // 图上没画弹射器、又带着非弹射不可的喷气机：按船头两部算
        k.K = new Cata[cats.Length]; for (int i = 0; i < cats.Length; i++) k.K[i].D = cats[i];
        // 滑跑、直通甲板着舰的那条线：离中线最近、翼尖碰不着舰岛的
        float best = 1e9f; for (float x = -8; x <= 8; x += .5f) { bool ok = true; foreach (ref readonly var b in f.Blocks.AsSpan()) if (b.Z1 > k.Z0 + 1 && b.Z0 < k.Z1 - 1 && x + span * .5f + 1 > b.X0 && x - span * .5f - 1 < b.X1) ok = false; if (x + LaneW > f.Left(0) || x - LaneW < -f.Right(0)) ok = false; if (ok && MathF.Abs(x) < MathF.Abs(best)) best = x; } k.RunX = best > 100 ? 0 : best; if (!k.Angled) k.Touch.X = k.RunX;
        // 停机位：一排排摆，避开舰岛、升降机、斜角跑道和弹射器
        var C = new List<Cell>(); float step = 2 * hl + 1.4f, side = 2 * hw + 1; bool Can(float x, float z, float dir = 0)
        {
            foreach (ref readonly var q in f.Blocks.AsSpan()) if (Box(x, z, dir, hl + .5f, hw + .5f, (q.X0 + q.X1) * .5f, (q.Z0 + q.Z1) * .5f, 0, (q.Z1 - q.Z0) * .5f, (q.X1 - q.X0) * .5f)) return false; foreach (ref readonly var q in f.Lifts.AsSpan()) if (Box(x, z, dir, hl + .3f, hw + .3f, q.X, q.Z, 0, MathF.Max(q.HalfZ, hl), MathF.Max(q.HalfX, hw))) return false; return true;
        }
        // 斜角甲板的跑道、弹射器前头的那一条
        bool OnRun(float x, float z, float dir) { return StripBox(k, x, z, dir, hl, hw); }
        bool OnCat(float x, float z, float dir) { foreach (ref var q in k.K.AsSpan()) { var (s1, c1) = MathF.SinCos(q.D.Dir); if (Box(x, z, dir, hl, hw, q.D.P.X + s1 * q.D.Len * .5f, q.D.P.Z + c1 * q.D.Len * .5f, q.D.Dir, q.D.Len * .5f + hl + .5f, span * .5f + .5f)) return true; } return false; }
        bool OnSpot(float x, float z, float dir) { foreach (var p in k.Spots) if (Box(x, z, dir, hl, hw, p.X, p.Z, 0, span * .5f + 1, span * .5f + 1)) return true; return false; }
        bool Inside(float x, float z, float dir) { var (sn, cs) = MathF.SinCos(dir); for (int i = 0; i < 4; i++) { float a = (i & 1) == 0 ? hl : -hl, b = (i & 2) == 0 ? hw : -hw, px = x + a * sn + b * cs, pz = z + a * cs - b * sn; if (pz < k.Z0 + .8f || pz > k.Z1 - .8f || px > f.Left(pz) - .3f || px < -f.Right(pz) + .3f) return false; } return true; }
        void Row(float z)
        {
            float a = -MathF.Min(f.Right(z - hl), f.Right(z + hl)) + hw + .4f, b = MathF.Min(f.Left(z - hl), f.Left(z + hl)) - hw - .4f; int n = b < a ? 0 : (int)((b - a) / side) + 1; for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? (a + b) * .5f : a + (b - a) * i / (n - 1); if (Can(x, z)) C.Add(new Cell { X = x, Z = z, Aft = z + hl <= k.Front, Fore = z - hl >= k.Barrier + 3 });
            }
        }
        // 斜角甲板、全是垂直起降的甲板：沿边斜着停（机头朝里），一格一格细细地摆。turn 斜多少；kind 0 哪儿都不碍事 1 占着跑道，只有放飞的时候能停 2 占着船头的弹射器，只有收飞机的时候能停
        List<Cell> Pack(List<Cell> had, float turn, int kind)
        {
            var o = new List<Cell>(had); for (float z = f.Z1 - hw - 1; z > f.Z0 + hw; z -= 1) for (float x = MathF.Floor(f.Left(z)); x > -f.Right(z); x -= 1)
                {
                    float dir = x < k.RunX ? turn : -turn; if (!Inside(x, z, dir) || !Can(x, z, dir)) continue; bool run = !k.Vert && OnRun(x, z, dir), cat = OnCat(x, z, dir); if (k.Vert ? kind != 0 || OnSpot(x, z, dir) : kind == 0 ? run || cat : kind == 1 ? !run || cat : run || !cat) continue; bool free = true; foreach (var q in o) if (Box(x, z, dir, hl + .5f, hw + .4f, q.X, q.Z, q.D, hl + .5f, hw + .4f)) { free = false; break; } if (free) o.Add(new Cell { X = x, Z = z, D = dir, Aft = kind != 2, Fore = kind != 1 });
                }
            return o;
        }
        k.Spots = f.Spots.Length > 0 ? f.Spots : [new Vector3(k.RunX, f.Y, f.Z0 + len * .16f), new Vector3(k.RunX, f.Y, f.Z0 + len * .34f), new Vector3(k.RunX, f.Y, f.Z0 + len * .55f), new Vector3(k.RunX, f.Y, f.Z0 + len * .74f)];
        if (k.Angled || k.Vert)
        {
            foreach (float turn in (ReadOnlySpan<float>)[0, .8f, 1.2f]) { var o = Pack([], turn, 0); if (turn > 0) o = Pack(o, 0, 0); if (o.Count > C.Count) C = o; }
            if (!k.Vert && C.Count < 14) { k.Swap = true; C = Pack(C, 0, 1); C = Pack(C, 0, 2); }                          // 英国那几条改装的航母地方小：放飞前停在跑道后头，收飞机时停到船头去，两件事不能一起干
        }
        else for (float z = f.Z1 - hl - 2; z - hl > f.Z0 + 1; z -= step) Row(z);
        if (rotor > 0 && !k.Vert) { int least = 999; Vector3 keep = default; foreach (var p in k.Spots) { int n = 0; foreach (var q in C) if (Box(q.X, q.Z, q.D, hl, hw, p.X, p.Z, 0, rotor, rotor)) n++; if (n < least) { least = n; keep = p; } } if (least is > 0 and < 999) C.RemoveAll(q => Box(q.X, q.Z, q.D, hl, hw, keep.X, keep.Z, 0, rotor, rotor)); }      // 带着直升机的，留一块起降点不停飞机
        C.Sort((p, q) => p.Z != q.Z ? q.Z.CompareTo(p.Z) : p.X.CompareTo(q.X)); k.C = [.. C];
    }
    // 放飞和收飞机要轮着来的甲板：直通的，和地方太小的斜角甲板
    static bool Clears(SkyDeck k) => !k.Vert && (!k.Angled || k.Swap);

    // 两个转过角度的长方形叠不叠
    public static bool Box(float ax, float az, float ad, float al, float aw, float bx, float bz, float bd, float bl, float bw)
    {
        float dx = bx - ax, dz = bz - az, r = al + aw + bl + bw; if (dx * dx + dz * dz > r * r) return false; var (as_, ac) = MathF.SinCos(ad); var (bs, bc) = MathF.SinCos(bd); float c = MathF.Abs(as_ * bs + ac * bc), s = MathF.Abs(as_ * bc - ac * bs);
        if (MathF.Abs(dx * as_ + dz * ac) > al + bl * c + bw * s || MathF.Abs(dx * ac - dz * as_) > aw + bl * s + bw * c) return false; return MathF.Abs(dx * bs + dz * bc) <= bl + al * c + aw * s && MathF.Abs(dx * bc - dz * bs) <= bw + al * s + aw * c;
    }
    // 甲板上这一架现在占多宽：要起飞、刚落下的机翼是展开的
    public float Len(int def) => _pf[def].Len;
    public float HalfOf(in Craft c) { ref var g = ref _pf[c.Def]; return c.S == PlaneS.Taxi && c.Leg is 1 or 2 or 3 or 9 ? g.Heli ? g.Fold * .5f : B.Db.Planes[c.Def].Span * .5f : g.Fold * .5f; }
    bool FreeAt(SkyDeck k, int self, float x, float z, float dir, float hl, float hw, float gap = .4f)
    {
        if (k.S.Dmg.Flight?.Gap(x, z, .85f) == true) return false;
        for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (o.Id == self || o.Dead) continue; if (Box(x, z, dir, hl + gap, hw + gap, o.DeckP.X, o.DeckP.Z, o.DeckDir, _pf[o.Def].Len * .5f, HalfOf(o))) return false; }
        if (k.D == null) return true; foreach (ref readonly var b in k.D.Blocks.AsSpan()) if (Box(x, z, dir, hl + gap, hw + gap, (b.X0 + b.X1) * .5f, (b.Z0 + b.Z1) * .5f, 0, (b.Z1 - b.Z0) * .5f, (b.X1 - b.X0) * .5f)) return false; for (int i = 0; i < k.L.Length; i++) { if (k.L[i].Y < .05f && k.L[i].St == 0) continue; ref readonly var q = ref k.D.Lifts[i]; if (k.L[i].Who != self && Box(x, z, dir, hl, 2.6f, q.X, q.Z, 0, q.HalfZ, q.HalfX)) return false; } return true;
    }
    // 从现在的地方挪到 (x1,z1,d1)，一路碰不着别人的走法。先横着让到一条过道上，顺着过道走，再横着进位；几条过道挨个试。找到了就记在 k 里
    bool Route(SkyDeck k, ref Craft c, float x1, float z1, float d1, float wide = 0)
    {
        ref var g = ref _pf[c.Def]; float hl = g.Len * .5f, hw = g.Fold * .5f, x0 = c.DeckP.X, z0 = c.DeckP.Z, dz = z1 - z0; if (!FreeAt(k, c.Id, x1, z1, d1, hl, MathF.Max(hw, wide))) return false; Span<float> lane = stackalloc float[9]; int nl = 0; lane[nl++] = x1; lane[nl++] = x0; lane[nl++] = k.RunX; float wl = k.D.Left((z0 + z1) * .5f), wr = k.D.Right((z0 + z1) * .5f); for (int i = 1; i <= 5; i++) lane[nl++] = -wr + hw + (wl + wr - 2 * hw) * i / 6f;
        // 斜着停的位子：顺着机头方向推出来，退着进去。tight：左右挤得紧，先直着推出这一排再横过去，进位也直着进，机身不转（地勤推着、小车拖着走）
        float d0 = c.DeckDir; for (int tight = 0; tight < 2; tight++) for (int q = 0; q < nl; q++)
        {
            float ax = x0, az = z0, bx = x1, bz = z1, go = hl + hw + 2, s0 = MathF.Abs(d0) > .2f ? 1 : MathF.Sign(dz), s1 = MathF.Abs(d1) > .2f ? 1 : -MathF.Sign(dz); bool out0 = c.Cell >= 0 && (tight > 0 || MathF.Abs(d0) > .2f), in1 = tight > 0 || MathF.Abs(d1) > .2f; if (out0) { ax += MathF.Sin(d0) * go * s0; az += MathF.Cos(d0) * go * s0; } if (in1) { bx += MathF.Sin(d1) * go * s1; bz += MathF.Cos(d1) * go * s1; } if (q == 0) lane[0] = bx; if (q == 1) lane[1] = ax;
            int n = 0; float x = x0, z = z0, d = c.DeckDir, dab = bz - az; bool ok = true, hot = false; for (int leg = -1; leg < 4 && ok; leg++)
            {
                if (leg == -1 && !out0 || leg == 3 && !in1) continue; float back = tight > 0 ? 0 : MathF.Min(hl * 1.6f, MathF.Abs(dab) * .4f) * MathF.Sign(dab), tx = leg == -1 ? ax : leg == 3 ? x1 : leg == 2 ? bx : lane[q], tz = leg == -1 ? az : leg == 0 ? az + back : leg == 1 ? bz - back : leg == 2 ? bz : z1, ex = tx - x, ez = tz - z, l = MathF.Sqrt(ex * ex + ez * ez); if (l < .05f) continue; int m = Math.Max(1, (int)MathF.Ceiling(l / 1.5f)); float head = leg == 3 ? d1 : leg == -1 || tight > 0 ? d0 : MathF.Atan2(ex, ez), a = M0.Wrap(head - d); if (leg is >= 0 and < 3 && tight == 0 && MathF.Abs(a) > 1.9f) head = M0.Wrap(head + C.PI);
                for (int i = 0; i < m; i++) { if (n >= k.Px.Length - 14) { ok = false; break; } if (!FreeAt(k, c.Id, x + ex / m * .5f, z + ez / m * .5f, d, hl, hw, .15f)) { ok = false; break; } x += ex / m; z += ez / m; if (l > 5) d = M0.Wrap(d + Cl(M0.Wrap(head - d), -.3f, .3f)); if (x > k.D.Left(z) - 1.6f || x < -k.D.Right(z) + 1.6f || z < k.Z0 + 1 || z > k.Z1 - 1 || !FreeAt(k, c.Id, x, z, d, hl, hw)) { ok = false; break; } hot |= OnStrip(k, x, z, Across(k, d, hl, hw)); k.Px[n] = x; k.Pz[n] = z; k.Pd[n++] = d; }
            }
            while (ok && MathF.Abs(M0.Wrap(d1 - d)) > .01f && n < k.Px.Length) { d = M0.Wrap(d + Cl(M0.Wrap(d1 - d), -.3f, .3f)); if (!FreeAt(k, c.Id, x1, z1, d, hl, hw, .1f)) { ok = false; break; } k.Px[n] = x1; k.Pz[n] = z1; k.Pd[n++] = d; }
            if (!ok || n == 0) continue; k.MovN = n; k.MovS = 0; k.Hot = hot || OnStrip(k, x0, z0, Across(k, c.DeckDir, hl, hw)); return true;
        }
        return Push(k, ref c, x1, z1, d1, d0) || MathF.Abs(M0.Wrap(d1 - d0)) > .1f && Push(k, ref c, x1, z1, d1, d1);
    }
    // 这么大一块地方碰不碰着舰的跑道（斜角甲板的）
    static bool StripBox(SkyDeck k, float x, float z, float dir, float hl, float hw) { float l = k.Stop + 70; var (sn, cs) = MathF.SinCos(k.LandDir); return Box(x, z, dir, hl, hw, k.Touch.X + sn * (l * .5f - 45), k.Touch.Z + cs * (l * .5f - 45), k.LandDir, l * .5f + 45, k.StripW); }
    // 有人就要落下来了（不到五百米），或者刚落下还在往前冲，而弹射道和着舰跑道是叠着的：这一下先不放
    bool Crowded(SkyDeck k, in Craft c, float len)
    {
        if (k.Vert) return false; var h = Heading(c.DeckDir) * (len * .5f); if (!StripBox(k, c.DeckP.X + h.X, c.DeckP.Z + h.Z, c.DeckDir, len * .5f + _pf[c.Def].Len * .5f, HalfOf(c))) return false;
        for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (!o.Dead && o.S == PlaneS.Taxi && o.Leg == 9) return true; } if (k.Fin == 0) return false; for (int i = 0; i < B.Planes.N; i++) { ref var o = ref B.Planes.A[i]; if (!o.Dead && o.S == PlaneS.Land && o.Home == k.S.Id && !o.Heli && SeaM.Dist(o.P.X, o.P.Z, k.S.P.X, k.S.P.Z) < 500) return true; } return false;
    }
    // 斜着停、斜着走的飞机，横着着舰跑道量占多宽（一半）
    static float Across(SkyDeck k, float dir, float hl, float hw) { var (s, c) = MathF.SinCos(dir - k.LandDir); return MathF.Abs(s) * hl + MathF.Abs(c) * hw; }
    // 在不在着舰的跑道上
    public bool OnStrip(SkyDeck k, float x, float z, float hw)
    {
        if (k.Vert) return false; float dx = x - k.Touch.X, dz = z - k.Touch.Z; var (sn, cs) = MathF.SinCos(k.LandDir); float al = dx * sn + dz * cs, la = MathF.Abs(dx * cs - dz * sn), w = k.StripW; return al > -60 && al < (k.Angled ? k.Stop + 45 : k.Barrier - k.Touch.Z) && la < w + hw;
    }
    // 正在挪的那一架还要经过这儿吗
    bool OnWay(SkyDeck k, float x, float z, float hl, float hw)
    {
        if (k.Mov == 0) return false; int j = B.Planes.Find(k.Mov); if (j < 0) return false; ref var g = ref _pf[B.Planes.A[j].Def]; for (int i = Math.Max(0, (int)k.MovS); i < k.MovN; i += 2) if (Box(x, z, 0, hl + 1, hw + 1, k.Px[i], k.Pz[i], k.Pd[i], g.Len * .5f, g.Fold * .5f)) return true; return false;
    }
    void Go(SkyDeck k, ref Craft c, int cell, byte then) { Leave(k, ref c); k.Mov = c.Id; k.Then = then; k.MovCell = cell; c.S = PlaneS.Taxi; c.Leg = (byte)(then is 1 or 2 or 4 ? 6 : c.Leg == 7 ? 7 : 0); if (cell >= 0) k.C[cell].Who = c.Id; else if (cell <= -20) k.K[-20 - cell].Who = c.Id; else if (cell <= -2) k.L[-2 - cell].Who = c.Id; }
    static void Leave(SkyDeck k, ref Craft c) { if (c.Cell >= 0 && c.Cell < k.C.Length && k.C[c.Cell].Who == c.Id) k.C[c.Cell].Who = 0; for (int i = 0; i < k.L.Length; i++) if (k.L[i].Who == c.Id) k.L[i].Who = 0; for (int i = 0; i < k.K.Length; i++) if (k.K[i].Who == c.Id) k.K[i].Who = 0; c.Cell = -1; }
    void Off(ref Craft c) { var k = c.Home >= 0 ? _dk[c.Home] : null; if (k == null) return; Leave(k, ref c); for (int i = 0; i < k.C.Length; i++) if (k.C[i].Who == c.Id) k.C[i].Who = 0; if (k.Mov == c.Id) k.Mov = 0; }

    // 起飞要多快：空速到失速的 1.12 倍，船速和迎头风白送
    float NeedV(SkyDeck k, in Pf g, float dir) { var w = Heading(k.S.P.Dir + dir); return MathF.Max(6, 1.12f * g.Vs - Vector3.Dot(k.S.Vel - B.Wind, w)); }

    // ---- 每步 ----
    void Decks()
    {
        if (_decks.Length == 0) return; foreach (int i in _decks) { var k = _dk[i]; k.OnN = k.Circ = k.Fin = 0; } for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (c.Dead || c.Home < 0) continue; var k = _dk[c.Home]; if (c.S is PlaneS.Deck or PlaneS.Taxi) { if (k.OnN < k.On.Length) k.On[k.OnN++] = i; } else if (c.S == PlaneS.Circle) k.Circ++; else if (c.S == PlaneS.Land) k.Fin++; }
        foreach (int i in _decks)
        {
            var k = _dk[i]; var s = k.S; if (!s.Alive || s.S == SState.Sinking || !s.Here) { if (k.Ok || k.OnN > 0 || B.Tick < 3) Gone(k); continue; }
            if (s.Dmg.Flight is { Pending: true } blast) { Blown(k, blast); blast.Clear(); }
            if (s.Dmg.Flight?.Closed == true || s.Air.Hurt >= .55f) k.Ok = false;
            Haul(k); if (B.Due(i, 5)) { k.Ok = s.Fights && !s.Under && Crewed(s) >= .1f && s.Air.Hurt < .55f && s.Dmg.Flight?.Closed != true && MathF.Abs(s.F.List) < .16f && s.W.Fire < .55f && s.Own == s.Fac; Serve(k); if (k.Ok) Boss(k); s.Air.Mode = k.Mode; }
        }
    }
    void Gone(SkyDeck k) { k.Ok = false; for (int j = 0; j < k.OnN; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead) continue; k.G[c.Grp].Lost++; c.Dead = true; } k.OnN = 0; k.Mov = 0; foreach (ref var g in k.G.AsSpan()) { g.Lost += g.Ready + g.RestN; g.Ready = g.RestN = 0; } k.S.Air.Mode = 0; }
    // 整备好了的算备好；机库里着火会烧掉飞机
    void Serve(SkyDeck k)
    {
        var s = k.S; foreach (ref var g in k.G.AsSpan()) for (int j = 0; j < g.RestN; j++) if (g.Rest[j] <= B.T) { g.Rest[j--] = g.Rest[--g.RestN]; g.Ready++; } if (B.Tick % 50 >= 5) return; var cs = s.Comps; for (int i = 0; i < cs.Length; i++)
        {
            if (s.H.Comps[i].K != CompK.Hangar || cs[i].Fire < .15f) continue; var r = B.Rng(s.Id, Use.SeaDeck, 40 + i); s.Air.Fire = true; if (!r.P(cs[i].Fire * .5f)) continue; int g = r.I(k.G.Length); ref var q = ref k.G[g]; if (q.Ready + q.RestN == 0) continue; bool armed = q.RestN > 0; if (armed) q.RestN--; else q.Ready--; q.Lost++; s.Air.Lost++; ref readonly var h = ref s.H.Comps[i]; var p = new Vector3(0, (h.Y0 + h.Y1) * .5f, (h.Z0 + h.Z1) * .5f);   // 正在加油挂弹的最怕
            ref var a = ref B.Main.Hurt(s.Id, HarmK.Heat, Weap.Self, -1, 255, 9e4f); a.Comp = (short)i; a.P = p; if (armed && r.P(.35f)) { ref var b = ref B.Main.Hurt(s.Id, HarmK.Blast, Weap.Self, -1, 255, MathF.Max(40, B.Db.Planes[q.Def].Bomb * .35f)); b.Comp = (short)i; b.P = p; B.Say(EvT.Boom, s.World(p), -1, f: b.A, fac: s.Own); }
        }
        if (s.W.Fire < .05f) s.Air.Fire = false;
    }
    // 甲板挨了炸：停在上面的飞机被掀翻、点着，挂着弹的会跟着炸
    void Blown(SkyDeck k, FlightDamage blast)
    {
        var s = k.S;
        if (blast.HangarRisk > 0)
        {
            var dice = B.Rng(s.Id, Use.SeaDeck, 320);
            int lost = 0;
            foreach (ref var group in k.G.AsSpan())
            {
                int ready = group.Ready, servicing = group.RestN;
                for (int i = 0; i < ready + servicing; i++)
                {
                    if (!dice.P(blast.HangarRisk)) continue;
                    if (i < ready) group.Ready--; else group.RestN--;
                    group.Lost++; s.Air.Lost++; lost++;
                }
            }
            if (lost > 0)
            {
                ref var fire = ref B.Main.Hurt(s.Id, HarmK.Heat, Weap.Self, -1, 255, lost * 5e4f);
                fire.Comp = s.H.Hang;
                s.Air.Fire = true;
            }
        }
        for (int j = k.OnN - 1; j >= 0; j--)
        {
            ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead) continue; var r = B.Rng(c.Id, Use.SeaDeck, 3); if (!blast.Struck(c.DeckP, c.DeckDir, _pf[c.Def].Len, HalfOf(c)) && !r.P(blast.Exposure(c.DeckP))) continue; var p = c.DeckP; bool load = c.Load > 0; float kg = MathF.Max(60, B.Db.Planes[c.Def].Bomb * .4f); Lose(ref c, -1, EvT.PlaneLost); s.Air.Fire = true; ref var a = ref B.Main.Hurt(s.Id, HarmK.Heat, Weap.Self, -1, 255, load ? 9e4f : 5e4f); a.P = p; if (load && r.P(.3f)) { var q = s.World(p + new Vector3(0, .8f, 0)); B.Say(EvT.Boom, q, -1, f: kg, fac: s.Own); ref var b = ref B.Main.Hurt(s.Id, HarmK.Blast, Weap.Self, -1, 255, kg); b.P = p; b.Comp = (short)B.Sys.Hulls.CompAt(s.H, p + new Vector3(0, -3, 0)); if (k.D != null && p.Y >= k.D.Y - .2f) { b.Flag = HarmF.Flight | HarmF.Outside; b.D = 1; } }
        }
    }

    // 甲板上在动的：滑行的走一段、升降机走一段、弹射滑跑的冲一段
    void Haul(SkyDeck k)
    {
        const float dt = SeaC.DT; var s = k.S; float pace = Pace(k); for (int i = 0; i < k.L.Length; i++)
        {
            ref var l = ref k.L[i]; float down = k.D.Lifts[i].Down; switch (l.St)
            {
                case 1: l.Y += .8f * dt; if (l.Y >= down) { l.Y = down; l.St = 2; l.T = 9; int j = l.Who > 0 ? B.Planes.Find(l.Who) : -1; l.Who = 0; if (j >= 0 && !B.Planes.A[j].Dead) Store(k, ref B.Planes.A[j]); } break;
                case 4: l.Y += .9f * dt; if (l.Y >= down) { l.Y = down; l.St = 2; l.T = 8; } break;
                case 2: l.T -= dt * pace; break;
                case 3: l.Y -= .8f * dt; if (l.Y <= 0) { l.Y = 0; l.St = 0; } break;
            }
            s.Dmg.Flight.Drop[i] = l.Y;
        }
        for (int j = 0; j < k.OnN; j++)
        {
            ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead) continue; if (c.Cell is <= -2 and > -20) { c.DeckP.Y = k.Y - k.L[-2 - c.Cell].Y; } else c.DeckP.Y = k.Y; Vector3 rel = default;
            bool takeoff = false;
            if (c.S == PlaneS.Taxi)
            {
                ref var g = ref _pf[c.Def]; if (k.Mov == c.Id)
                {
                    float was = k.MovS; k.MovS += (k.Pad ? 1.2f : c.Leg == 7 && k.Hot ? 6.5f : 3.2f) * pace * dt / 1.5f; { int nx = Math.Min(k.MovN - 1, (int)k.MovS + 1); if (!k.Pad && nx > (int)was && c.S == PlaneS.Taxi && (!FreeAt(k, c.Id, k.Px[nx], k.Pz[nx], k.Pd[nx], g.Len * .5f, g.Fold * .5f, .05f) || Cuts(k, c, k.Px[nx], k.Pz[nx], k.Pd[nx], g))) { k.MovS = was; k.Wait4 += dt; if (k.Wait4 > 40) { k.Wait4 = 0; k.Mov = 0; Leave(k, ref c); c.S = PlaneS.Deck; continue; } } else k.Wait4 = 0; }     // 前头冒出东西来了就停下等，等久了不走这条路，重新找
                    int q = Math.Min(k.MovN - 1, (int)k.MovS); if (k.MovN > 0) { float u = Cl(k.MovS - q, 0, 1); int p = Math.Max(0, q - 1); c.DeckP.X = M0.Mix(k.Px[p], k.Px[q], q == p ? 1 : u); c.DeckP.Z = M0.Mix(k.Pz[p], k.Pz[q], q == p ? 1 : u); c.DeckDir = M0.Wrap(k.Pd[p] + M0.Wrap(k.Pd[q] - k.Pd[p]) * (q == p ? 1 : u)); if (k.MovS >= k.MovN) { c.DeckP.X = k.Px[k.MovN - 1]; c.DeckP.Z = k.Pz[k.MovN - 1]; c.DeckDir = k.Pd[k.MovN - 1]; } }
                    // 到位前用折翼宽度滑行，展翼的瞬间再核对整条正在使用的弹射道。
                    if (!k.Pad && k.MovS >= k.MovN && k.Then is 1 or 2 or 4 && !g.Heli &&
                        Cuts(k, c, c.DeckP.X, c.DeckP.Z, c.DeckDir, g, B.Db.Planes[c.Def].Span * .5f))
                        k.MovS = k.MovN - .001f;
                    if (k.MovS >= k.MovN) { k.Mov = 0; c.Cell = k.MovCell; switch (k.Then) { case 0: c.S = PlaneS.Deck; break; case 1: c.Leg = 1; c.Wait = 3 / pace; break; case 2: c.Leg = 1; c.Wait = 11 / pace; break; case 3: c.S = PlaneS.Deck; k.L[-2 - k.MovCell].St = 1; break; case 4: c.Leg = 3; c.Wait = g.Heli ? 5 : 8; break; } }
                }
                else if (c.Leg == 1 && k.Ok && s.Air.Busy <= 20) { c.Wait -= dt; if (c.Wait <= 0) { if (c.Cell <= -20 && k.K[-20 - c.Cell].D.Len is var run && (!Lane(k, c, run) || Crowded(k, c, run))) c.Wait = .5f; else Shoot(k, ref c, g); } }
                else if (c.Leg == 2) { float v = MathF.Min(c.Look, c.Aim.Y + c.Aim.X * dt); c.Aim.Y = v; var h = Heading(c.DeckDir); c.DeckP += h * (v * dt); rel = h * v; c.Gun -= v * dt; takeoff = c.Gun <= 0 || c.Cell > -20 && v >= c.Look || !Over(k, c.DeckP); }
                else if (c.Leg == 3 && k.Ok && s.Air.Busy <= 20) { c.Wait -= dt; if (c.Wait <= 0) { B.Say(EvT.CatShot, c.P, s.Id, c.Id, c.Def, 2, fac: c.Fac); Airborne(k, ref c, g, new Vector3(0, 1.5f, 0)); j--; continue; } }
                else if (c.Leg == 9) { float v = MathF.Max(0, c.Look - c.Aim.X * dt); c.Look = v; var h = Heading(c.DeckDir); c.DeckP += h * (v * dt); rel = h * v; if (v <= 0) { c.Leg = 7; c.S = PlaneS.Deck; c.Cell = -1; } }
            }
            // 先沿坡面推进到本帧位置，再离舰，最后一帧也要带着坡顶高度和上扬速度。
            float pitch = 0;
            if (k.D is { Ski: true } ramp && c.Cell is not (<= -2 and > -20))
            {
                c.DeckP.Y += ramp.RampRise(c.DeckP.X, c.DeckP.Z, out float slope);
                if (slope > 0) { rel.Y = rel.Z * slope; pitch = MathF.Atan(slope * MathF.Cos(c.DeckDir)); }
            }
            if (takeoff) { Airborne(k, ref c, _pf[c.Def], rel); j--; continue; }
            c.P = s.A.World(c.DeckP); c.V = s.Vel + s.A.Rot(rel); c.Dir = M0.Wrap(s.P.Dir + c.DeckDir); c.Pitch = pitch - s.P.Pitch; c.Bank = -s.P.Roll;
        }
    }
    // 弹射道上干不干净：从弹射器上的飞机往前一直到放飞的地方，张开翅膀那么宽，不许有别的飞机
    bool Lane(SkyDeck k, in Craft c, float len) { var h = Heading(c.DeckDir) * (len * .5f); float hl = len * .5f + _pf[c.Def].Len * .5f, hw = HalfOf(c); for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (!o.Dead && o.Id != c.Id && Box(c.DeckP.X + h.X, c.DeckP.Z + h.Z, c.DeckDir, hl, hw, o.DeckP.X, o.DeckP.Z, o.DeckDir, _pf[o.Def].Len * .5f, HalfOf(o))) return false; } return true; }
    // 挪动的飞机下一步会不会走进正在弹射、滑跑、刚落下还在往前冲的那架前头去
    bool Cuts(SkyDeck k, in Craft c, float x, float z, float dir, in Pf g, float expanded = 0) { for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (o.Dead || o.Id == c.Id || o.S != PlaneS.Taxi || o.Leg is not (2 or 9)) continue; float len = o.Leg == 2 ? MathF.Max(0, o.Gun) : o.Look * o.Look / (2 * MathF.Max(1, o.Aim.X)); var h = Heading(o.DeckDir) * (len * .5f); if (Box(x, z, dir, g.Len * .5f, MathF.Max(expanded, g.Fold * .5f), o.DeckP.X + h.X, o.DeckP.Z + h.Z, o.DeckDir, len * .5f + _pf[o.Def].Len * .5f, HalfOf(o))) return true; } return false; }
    static bool Over(SkyDeck k, Vector3 p) => p.Z < k.Z1 && p.Z > k.Z0 && p.X < k.D.Left(p.Z) + 1 && p.X > -k.D.Right(p.Z) - 1;
    // 松开：弹射器或者自己滑跑。Aim.X 加速度，Aim.Y 现在多快，Look 要到多快，Gun 还剩多长（借这几格用，飞起来以后重填）
    void Shoot(SkyDeck k, ref Craft c, in Pf g)
    {
        float v = NeedV(k, g, c.DeckDir), len; bool cat = c.Cell <= -20; if (cat) { ref var q = ref k.K[-20 - c.Cell]; len = q.D.Len; v = MathF.Max(v, 25); q.Next = B.T + 45 / Pace(k); c.Aim = new Vector3(v * v / (2 * MathF.Max(20, len - 4)), 0, 0); } else { len = MathF.Max(10, k.Z1 - c.DeckP.Z); c.Aim = new Vector3(MathF.Max(g.Jet ? 7.5f : 3.3f, v * v / (2 * MathF.Max(20, len - 2))), 0, 0); } c.Look = v; c.Gun = len; c.Leg = 2; c.Run = 0; k.S.Air.Busy = 6; B.Say(EvT.CatShot, c.P, k.S.Id, c.Id, c.Def, cat ? 0 : 1, fac: c.Fac);
    }
    void Airborne(SkyDeck k, ref Craft c, in Pf g, Vector3 rel)
    {
        var s = k.S; int at = -1; for (int i = 0; i < k.OnN; i++) if (k.On[i] >= 0 && B.Planes.A[k.On[i]].Id == c.Id) at = i; Off(ref c); c.P = s.A.World(c.DeckP + new Vector3(0, 1.8f, 0)); c.V = s.Vel + s.A.Rot(rel);
        if (!g.Heli && !(B.Db.Planes[c.Def].Vtol && B.Db.Planes[c.Def].Climb < 100))
        {
            var h = Norm(new Vector3(c.V.X, 0, c.V.Z)); float v = MathF.Max(Flat(c.V), 1.05f * g.Vs - 3);
            float rise = k.D is { Ski: true } && rel.Y > 0 ? c.V.Y : 0;
            c.V = h * v;
            if (rise != 0) { c.V.Y = rise; c.Pitch = MathF.Atan2(rise, v); }
        }
        else if (!g.Heli) c.V = Heading(M0.Wrap(s.P.Dir + c.DeckDir)) * (1.1f * g.Vs) + new Vector3(0, 6, 0);
        c.S = PlaneS.Climb; c.Leg = 0; c.T = 0; c.Wait = c.Look = 0; c.Gun = GunSec(c.Def); s.Air.Launch++; s.Tally.Sorties++; if (at >= 0) { k.On[at] = k.On[--k.OnN]; }
    }
    float GunSec(int def) { ref var g = ref _pf[def]; return g.Gun == null ? 0 : MathF.Max(g.Sec, g.Sec2); }

    // 进机库整备：放完弹回来的要加油挂弹，没出去的只要几分钟
    void Store(SkyDeck k, ref Craft c) { Leave(k, ref c); ref var g = ref k.G[c.Grp]; float t = c.Leg == 7 ? B.Db.Planes[c.Def].Rearm / Pace(k) * (1 + .5f * c.Hurt) : 90; if (g.RestN < g.Rest.Length) g.Rest[g.RestN++] = B.T + t; else g.Ready++; c.Dead = true; }
    // 从机库推一架出来：在升降机上，或者直接在小船的平台上
    ref Craft Bring(SkyDeck k, int grp, int cell, Vector3 p, float dir)
    {
        ref var g = ref k.G[grp]; g.Ready--; var d = B.Db.Planes[g.Def]; ref var f = ref _pf[g.Def]; var s = k.S; B.Planes.Add(new Craft { Def = g.Def, Role = g.Role, Grp = (byte)grp, Fac = s.Own, Home = s.Id, Heli = d.Heli, S = PlaneS.Deck, DeckP = p, DeckDir = dir, Cell = cell, Spot = (short)cell, Ship = -1, Foe = -1, Wing = -1, Fuel = d.Fuel, Hp = d.Hp, P = s.A.World(p), V = s.Vel, Dir = M0.Wrap(s.P.Dir + dir), Seen = 0 }); ref var c = ref B.Planes.A[B.Planes.N - 1];
        Arms(ref c, d, f); if (cell >= 0) k.C[cell].Who = c.Id; else if (cell <= -2) k.L[-2 - cell].Who = c.Id; if (k.OnN < k.On.Length) k.On[k.OnN++] = B.Planes.N - 1; return ref c;
    }
    void Arms(ref Craft c, PlaneDef d, in Pf f) { c.A1 = (byte)(f.M1 >= 0 ? d.NAam : 0); c.A2 = (byte)(f.M2 >= 0 ? d.NAam2 : 0); c.Load = (c.Role & 3) == 0 && !d.Heli ? 0 : f.Asm >= 0 ? d.NAsm : f.Torp >= 0 && (d.Heli || c.Role == 2) ? d.NTorp : d.BombAmmo >= 0 ? d.Bombs : 0; if (d.Heli && f.Torp >= 0) { c.Load = d.NTorp; c.A1 = (byte)(f.Asm >= 0 ? d.NAsm : 0); } c.Gun = GunSec(c.Def); c.Ammo = (int)(c.Gun * 10) + c.A1 + c.A2; c.Fuel = d.Fuel; }

    // ---- 甲板上谁先动：半秒一次 ----
    void Boss(SkyDeck k)
    {
        var s = k.S; int free = 0, back = 0, lined = 0, aft = 0, fore = 0; for (int j = 0; j < k.OnN; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead) continue; if (c.Leg == 7) back++; else if (c.Wing >= 0) lined++; else free++; if (c.Cell >= 0) { if (!k.C[c.Cell].Fore) aft++; if (!k.C[c.Cell].Aft) fore++; } else aft++; }
        bool land = k.Circ + k.Fin > 0, go = lined > 0 || k.Ask > 0; if (k.Pad) { k.Mode = (byte)(land ? 2 : go ? 1 : 0); PadBoss(k); return; }
        bool clear = Clears(k); if (!clear) k.Mode = (byte)(land ? 2 : go ? 1 : 0); else if (k.Mode == 2) { if (!land && back == 0) k.Mode = (byte)(go ? 1 : 0); } else if (land && (!go || k.LineAt > 0 && B.T > k.LineAt)) { k.Mode = 2; k.LineAt = 0; } else if (go) { k.Mode = 1; if (land && k.LineAt <= 0) k.LineAt = B.T + 420; } else k.Mode = 0;              // 放飞到一半有飞机要回来：最多再放七分钟
        if (s.Air.Busy > 20) return; if (B.T < k.TryAt) return; bool did = false; if (k.Mov == 0)
        {
            // 1 跑道上刚停下的先让开 2 升降机上的推走 3 要起飞的往前 4 挡着道的挪开 5 回来的送下去
            for (int j = 0; j < k.OnN && !did; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (!c.Dead && c.S == PlaneS.Deck && c.Cell == -1) did = clear && land ? ToLift(k, ref c, k.Barrier) || ToCell(k, ref c, 1, true) || ToLift(k, ref c) : ToLift(k, ref c) || ToCell(k, ref c, clear ? 1 : 2, true); }
            for (int i = 0; i < k.L.Length && !did; i++) { ref var l = ref k.L[i]; if (l.Who == 0 || l.St != 0 || l.Y > 0) continue; int j = B.Planes.Find(l.Who); if (j < 0) { l.Who = 0; continue; } ref var c = ref B.Planes.A[j]; if (c.S == PlaneS.Deck && c.Leg != 7) did = ToCell(k, ref c, clear ? k.Mode == 2 ? 1 : 0 : 2, false); }
            if (!did && s.Air.Busy <= 0 && (k.Mode != 2 || !clear))
            {
                // 最靠前的先走，它走不了看下一架；升降机上刚上来的也算
                Span<int> no = stackalloc int[6]; int nn = 0; while (!did && nn < no.Length) { int at = -1; float bz = -1e9f; for (int j = 0; j < k.OnN; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead || c.S != PlaneS.Deck || c.Leg == 7 || c.Wing < 0 || !(c.Cell >= 0 || OnTop(k, c)) || no[..nn].Contains(k.On[j])) continue; float z = c.DeckP.Z - .01f * MathF.Abs(c.DeckP.X); if (z > bz) { bz = z; at = k.On[j]; } } if (at < 0) break; did = Start(k, ref B.Planes.A[at], nn == 0); no[nn++] = at; }
                if (did || nn == 0) k.LaneAt = 0; else if (k.LaneAt <= 0) k.LaneAt = B.T; else if (B.T - k.LaneAt > 12)
                {
                    // 走不动了：没派活的停在前面挡着，送下去；还不行就把升降机上的、最后头的送回机库，这一队少去一架
                    float z = k.Angled || k.Vert ? -1e9f : B.Planes.A[no[0]].DeckP.Z - 2 * k.HalfL; for (int j = 0; j < k.OnN && !did; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (!c.Dead && c.S == PlaneS.Deck && c.Wing < 0 && c.Cell >= 0 && c.DeckP.Z > z) did = ToLift(k, ref c); }
                    if (!did && B.T - k.LaneAt > 60) { for (int i = 0; i < k.L.Length && !did; i++) if (k.L[i].Who != 0 && k.L[i].St == 0 && k.L[i].Y <= 0) { k.L[i].St = 1; did = true; } for (int q = nn - 1; q >= 0 && !did; q--) if (B.Planes.A[no[q]].Cell >= 0) did = ToLift(k, ref B.Planes.A[no[q]]); if (did) k.LaneAt = B.T - 30; }
                }
            }
            if (!did) { bool fwd = clear && k.Mode == 1; for (int j = 0; j < k.OnN && !did; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead || c.S != PlaneS.Deck || c.Cell < 0) continue; bool bad = clear && (k.Mode == 2 ? !k.C[c.Cell].Fore : fwd && !k.C[c.Cell].Aft); if (c.Leg == 7) did = ToLift(k, ref c, clear && land ? k.Barrier : -1e9f) || bad && ToCell(k, ref c, fwd ? 0 : 1, false); else if (bad) did = ToCell(k, ref c, fwd ? 0 : 1, false) || c.Wing < 0 && ToLift(k, ref c); } }
            if (!did) k.TryAt = B.T + 1.5f;
        }
        // 升降机：要用的飞机不在甲板上，就到机库去接；没事的回到上面，平着才能过人过飞机
        float tail = 1e9f; if (clear && !k.Angled) for (int j = 0; j < k.OnN; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (!c.Dead && (c.Wing >= 0 && c.Cell >= 0 && c.S == PlaneS.Deck || c.S == PlaneS.Taxi && c.Leg is 1 or 2 or 6)) tail = MathF.Min(tail, c.DeckP.Z - k.HalfL); }     // 直通甲板排着队放飞的时候，升降机不许在滑跑的路上开口子
        int room = 0, all = 0; foreach (ref var c in k.C.AsSpan()) if (!clear || c.Aft) { all++; if (c.Who == 0) room++; } if (k.Angled || k.Vert) room -= all / 4; for (int i = 0; i < k.L.Length; i++)
        {
            ref var l = ref k.L[i]; int g = k.Ask > 0 && room > 0 && !(clear && k.Mode == 2) ? AskGrp(k) : -1;
            if (g >= 0 && (!k.D.FitsLift(i, B.Db.Planes[k.G[g].Def].Look) || s.Dmg.Flight.LiftBlocked(i))) g = -1;
            if (l.St == 2 && l.T <= 0) { if (g >= 0) { ref readonly var q = ref k.D.Lifts[i]; l.St = 3; ref var c = ref Bring(k, g, -2 - i, new Vector3(q.X, k.Y - l.Y, q.Z), 0); Asked(k, ref c); room--; } else l.St = 3; }
            else if (l.St == 0 && l.Who == 0 && g >= 0 && back == 0) { ref readonly var q = ref k.D.Lifts[i]; bool on = q.Z + q.HalfZ > tail; for (int j = 0; j < k.OnN && !on; j++) { ref var c = ref B.Planes.A[k.On[j]]; if (!c.Dead && Box(c.DeckP.X, c.DeckP.Z, c.DeckDir, _pf[c.Def].Len * .5f, HalfOf(c), q.X, q.Z, 0, q.HalfZ, q.HalfX)) on = true; } if (!on && k.Mov == 0) l.St = 4; }
        }
        // 叫一架下来
        if (k.Circ > 0 && B.T >= k.LandNext && (k.Mode == 2 || !clear)) { bool wait = clear && aft > back + k.Fin && k.Fin > 0; if (!wait && (!clear || aft - back <= 0 || k.Fin == 0)) CallIn(k); }
    }
    bool ToCell(SkyDeck k, ref Craft c, int zone, bool near)                                        // zone 0 后面排队的 1 前面 2 哪都行
    {
        int tries = 0; Span<int> no = stackalloc int[8]; while (tries < 8) { int best = -1; float bs = 1e9f; for (int i = 0; i < k.C.Length; i++) { ref var q = ref k.C[i]; if (q.Who != 0 || i == c.Cell || zone == 0 && !q.Aft || zone == 1 && !q.Fore || no[..tries].Contains(i)) continue; float w = !Clears(k) ? MathF.Abs(q.X - c.DeckP.X) + MathF.Abs(q.Z - c.DeckP.Z) : zone == 0 ? q.Z : -q.Z; if (w < bs) { bs = w; best = i; } } if (best < 0) return false; no[tries++] = best; if (Route(k, ref c, k.C[best].X, k.C[best].Z, k.C[best].D)) { Go(k, ref c, best, 0); return true; } } return false;
    }
    bool ToLift(SkyDeck k, ref Craft c, float from = -1e9f)                                        // from：只用这条线以前的升降机（后面还有要落的，后头那部开了口子就落不下来）
    {
        string look = B.Db.Planes[c.Def].Look;
        for (int t = 0; t < k.L.Length; t++)
        {
            int best = -1; float bs = 1e9f;
            for (int i = 0; i < k.L.Length; i++)
            {
                ref var l = ref k.L[i]; ref readonly var q = ref k.D.Lifts[i];
                if (l.St != 0 || l.Who != 0 || l.Y > 0 || q.Z - q.HalfZ < from || !k.D.FitsLift(i, look) || k.S.Dmg.Flight.LiftBlocked(i)) continue;
                float w = MathF.Abs(q.X - c.DeckP.X) + MathF.Abs(q.Z - c.DeckP.Z) + (t > 0 && i % 2 == t % 2 ? 1000 : 0);
                if (w < bs) { bs = w; best = i; }
            }
            if (best < 0) return false;
            if (Route(k, ref c, k.D.Lifts[best].X, k.D.Lifts[best].Z, 0)) { Go(k, ref c, -2 - best, 3); return true; }
        }
        return false;
    }
    static bool OnTop(SkyDeck k, in Craft c) => c.Cell is <= -2 and > -20 && k.L[-2 - c.Cell] is { St: 0, Y: <= 0 };
    // 送去起飞的地方：弹射器、滑跑起点，或者垂直起飞的一块空地
    bool Start(SkyDeck k, ref Craft c, bool first)
    {
        ref var g = ref _pf[c.Def]; var d = B.Db.Planes[c.Def]; float span = d.Span * .5f, hl = g.Len * .5f; if (g.Heli || d.Vtol && d.Climb < 100) { foreach (var p in k.Spots) if (FreeAt(k, c.Id, p.X, p.Z, 0, span, span) && !(OnStrip(k, p.X, p.Z, 0) && k.Fin > 0) && Route(k, ref c, p.X, p.Z, 0)) { Go(k, ref c, -1, 4); return true; } return false; }
        if (k.K.Length > 0 && !d.Vtol)
        {
            for (int i = 0; i < k.K.Length; i++) { ref var q = ref k.K[i]; if (q.Who != 0 || B.T < q.Next) continue; var h = Heading(q.D.Dir); var e = q.D.P + h * q.D.Len; if (k.Fin > 0 && StripBox(k, (q.D.P.X + e.X) * .5f, (q.D.P.Z + e.Z) * .5f, q.D.Dir, q.D.Len * .5f, span)) continue; var m = q.D.P + h * (q.D.Len * .5f + hl); if (!FreeAt(k, c.Id, m.X, m.Z, q.D.Dir, q.D.Len * .5f, span) || !Route(k, ref c, q.D.P.X, q.D.P.Z, q.D.Dir, span)) continue; Go(k, ref c, -20 - i, 2); return true; }
            return false;
        }
        for (int j = 0; j < k.OnN; j++) { ref var o = ref B.Planes.A[k.On[j]]; if (!o.Dead && o.S == PlaneS.Taxi && (o.Leg is 1 or 2)) return false; }                        // 前一架正要滑跑：等它走，别绕过去
        float v = NeedV(k, g, 0), a = g.Jet ? 7.5f : 3.3f, need = v * v / (2 * a) + 3, x = k.RunX; float room = k.Z1 - MathF.Max(k.Z0 + hl + 1, c.DeckP.Z) - 1; if (room < need) { if (k.Stuck <= 0) k.Stuck = B.T; if (B.T - k.Stuck < 40) return false; need = MathF.Max(MathF.Min(room - 2 * hl - 2, need), need * .5f); if (need > k.Z1 - k.Z0 - 2 * hl - 2) return false; } else if (first) k.Stuck = 0;                   // 船不顶风、前面不够长：先等舰长转过去；等够四十秒就少带点油硬飞
        Span<float> zs = [c.DeckP.Z + 1, c.DeckP.Z + 2 * hl + 1.5f, k.Z1 - need]; foreach (float z in zs) { float z0 = Cl(z, k.Z0 + hl + 1, k.Z1 - need); if (!FreeAt(k, c.Id, x, (z0 + k.Z1) * .5f, 0, (k.Z1 - z0) * .5f, span) || !Route(k, ref c, x, z0, 0, span)) continue; Go(k, ref c, -1, 1); return true; }
        return false;
    }
    // 小船的平台：推出来、转起旋翼、飞走；落下来推回去
    void PadBoss(SkyDeck k)
    {
        for (int j = 0; j < k.OnN; j++)
        {
            ref var c = ref B.Planes.A[k.On[j]]; if (c.Dead || k.Mov != 0) continue; float z = k.C[Math.Max(0, c.Cell)].Z, x = k.C[Math.Max(0, c.Cell)].X; if (c.S != PlaneS.Deck) continue; if (c.Leg == 7) { c.Wait -= .5f; if (c.Wait > -8) continue; Store(k, ref c); return; } if (c.Wing >= 0 && k.S.Air.Busy <= 0) { k.MovN = 1; k.Px[0] = x; k.Pz[0] = z; k.Pd[0] = 0; k.MovS = 0; int cell = c.Cell; Go(k, ref c, cell, 4); return; }
        }
        if (k.Ask > 0) for (int i = 0; i < k.C.Length; i++) if (k.C[i].Who == 0 && k.Mov == 0 && k.Fin == 0) { int g = AskGrp(k); if (g < 0) return; ref var c = ref Bring(k, g, i, new Vector3(k.C[i].X, k.Y, k.C[i].Z + 7), 0); Asked(k, ref c); for (int m = 0; m < 6; m++) { k.Px[m] = k.C[i].X; k.Pz[m] = k.C[i].Z + 7 - 7 * (m + 1) / 6f; k.Pd[m] = 0; } k.MovN = 6; k.MovS = 0; Go(k, ref c, i, 0); return; }
        if (k.Circ > 0 && B.T >= k.LandNext) foreach (ref var q in k.C.AsSpan()) if (q.Who == 0) { CallIn(k); return; }
    }

    // ---- 大家问的 ----
    public override int Ready(SeaShip s, byte role, out int hangar) { hangar = 0; int n = 0; var k = _dk[s.Id]; if (k == null) return 0; for (int i = 0; i < k.G.Length; i++) if (k.G[i].Role == role) { n += k.G[i].Ready; hangar += k.G[i].RestN; } for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (c.Home == s.Id && !c.Dead && c.S == PlaneS.Deck && c.Role == role && c.Wing < 0) { if (c.Leg == 7) hangar++; else n++; } } return n; }
    public void Show(SeaSnap w)
    {
        int sumL = 0, sumG = 0; foreach (int i in _decks) { sumL += _dk[i].L.Length; sumG += _dk[i].G.Length; } if (w.Airs.Length != _n) w.Airs = new AirSnap[_n]; if (w.Lifts.Length != sumL) w.Lifts = new float[sumL]; if (w.Hangar.Length != sumG) w.Hangar = new HangarSnap[sumG];      // 母舰没了、飞机改投别的船：那条船上会多出一种飞机来
        int nl = 0, nk = 0; for (int i = 0; i < _n; i++)
        {
            ref var q = ref w.Airs[i]; q = new AirSnap { Chaff = B.Ships[i].ChaffLeft, Lift = nl, Kind = nk }; var k = _dk[i]; if (k == null) continue; foreach (ref var l in k.L.AsSpan()) w.Lifts[nl++] = l.Y; q.LiftN = k.L.Length; q.KindN = k.G.Length; foreach (ref var g in k.G.AsSpan()) w.Hangar[nk++] = new HangarSnap { Def = g.Def, Role = g.Role, Ready = g.Ready, Rest = g.RestN, Lost = g.Lost, All = g.All };
        }
        for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (c.Dead || c.Home < 0 || c.S == PlaneS.Fall) continue; ref var q = ref w.Airs[c.Home]; if (q.KindN == 0) continue; ref var h = ref w.Hangar[q.Kind + c.Grp]; if (c.S is PlaneS.Deck or PlaneS.Taxi) { if (c.Leg == 7) h.Rest++; else h.Ready++; } else { h.Up++; q.Up++; } }
    }
}
