using System;
using System.Collections.Generic;
using Era.Sim;
using Era.View;
using Godot;
using Unit = Era.Sim.Unit;

namespace Era.Ui;

// 一支部队要去的地方。House、Fort 是进驻的房屋和院子；Exact 原样放，不检查
public struct Goal { public int U, Files, House, Fort; public float X, Z, Dir; public bool HasDir, Face, Exact, Bad; public Form? Form; public Goal() { House = Fort = -1; } }

// 几支部队一起走、沿线排开的几何；公式见 docs/spec/ai_ui.md 10.2
public sealed partial class Play
{
    public static NavC NavOf(Kind K) => K.Cls switch { Cls.Veh => GameDb.Get.Veh[K.Vh] is { } v ? v.Whl && !v.Trk ? NavC.Wheel : v.Wid > 3.2f ? NavC.TankBig : NavC.Tank : NavC.Tank, Cls.Art => K.Mg || K.Mo || K.Msl != null ? NavC.Foot : K.Modern ? NavC.Push : NavC.Gun, _ => K.Big switch { BigK.Elephant => NavC.Elephant, BigK.Chariot => NavC.Chariot, _ => K.Horse || K.Cls == Cls.Cav ? NavC.Horse : K.Skirm > 0 ? NavC.Skirm : NavC.Foot } };
    public static bool Plane(Kind K) => K.Cls == Cls.Air && !K.Hel; public static bool OnFoot(Kind K) => K.Cls is Cls.Inf or Cls.Gen || K.Cls == Cls.Art && (K.Mg || K.Mo || K.Msl != null);
    // 坐在车里、车也选中了的班，跟着车走，不单独下令
    readonly List<int> _g = []; public List<int> Ground_(bool all = false) { _g.Clear(); foreach (var i in Sel) { if (!Mine(i) || !Live(i) || S.B.U[i].State != UState.Ok || Plane(U[i].K)) continue; int r = S.B.U[i].RideIn; if (!all && r >= 0 && Sel.Contains(r)) continue; _g.Add(i); } _g.Sort(); return _g; }
    static float Gap(Kind K, Form f) => K.Cls == Cls.Cav ? 1.55f : f == Form.Skirm ? 2.6f : .78f;

    // 右键点一下：保持相对位置过去。走得远才跟着转向，绝不背对敌人
    public List<Goal> Move(float x, float z, List<int> G, int house = -1, int fort = -1)
    {
        var L = new List<Goal>(); int n = G.Count; if (n == 0) return L; float cx = 0, cz = 0; int cl = 0; foreach (var i in G) { cx += S.B.U[i].X; cz += S.B.U[i].Z; if (!U[i].K.Modern) cl++; } cx /= n; cz /= n;
        if (house >= 0) { House(L, G, house); return L; } if (fort >= 0) { Fort(L, G, fort, x, z); return L; }
        float d = M0.Hyp(x - cx, z - cz), d0 = S.B.U[G[0]].Dir, home = Obs ? 0 : S.Setup.Factions[Me].HomeDir, nd = d > 25 ? MathF.Atan2(x - cx, z - cz) : d0, rot = M0.Wrap(nd - d0); bool back = MathF.Abs(M0.Wrap(nd - home)) > 2.2f; if (n > 1 && MathF.Abs(rot) < .7f || back) rot = 0; var (s, c) = MathF.SinCos(rot); float R = 1; foreach (var i in G) R = MathF.Max(R, M0.Hyp(S.B.U[i].X - cx, S.B.U[i].Z - cz)); float k = cl == n ? 1 : MathF.Min(1, (14 + 27.2f * MathF.Sqrt(n)) / R); // 小队离得太开就收拢些
        foreach (var i in G) { ref var q = ref S.B.U[i]; float a = (q.X - cx) * k, b = (q.Z - cz) * k; bool mod = U[i].K.Modern; if (mod) { L.Add(new Goal { U = i, X = Cl(x + a), Z = Cl(z + b), Dir = q.Dir }); continue; } L.Add(new Goal { U = i, X = Cl(x + a * c + b * s), Z = Cl(z - a * s + b * c), Dir = n == 1 ? back ? q.Dir : nd : q.Dir + rot, HasDir = true }); } return L;
    }
    float Cl(float v) => Math.Clamp(v, 15 - S.Land.Radius, S.Land.Radius - 15);
    // 点的是房子：装得下几个班就进几个，其余围在外头
    void House(List<Goal> L, List<int> G, int h)
    {
        var H = S.Land.Houses[h]; int cap = Room(h), ins = 0; var O = new List<int>(G); O.Sort((a, b) => D(a).CompareTo(D(b))); float D(int i) => (OnFoot(U[i].K) ? 0 : 1e6f) + M0.Hyp(S.B.U[i].X - H.X, S.B.U[i].Z - H.Z); var rest = new List<int>(); foreach (var i in O) { if (CanIn(i, h) && H.Rooms != null && (cap >= S.B.U[i].N * .6f || ins == 0)) { cap -= S.B.U[i].N; ins++; L.Add(new Goal { U = i, X = H.X, Z = H.Z, House = h, Dir = S.B.U[i].Dir }); } else rest.Add(i); }
        for (int q = 0; q < rest.Count; q++) { int i = rest[q]; float a = MathF.Atan2(S.B.U[i].X - H.X, S.B.U[i].Z - H.Z) + (q - (rest.Count - 1) / 2f) * .6f, r = H.R + 9 + (U[i].K.Modern ? 0 : S.B.U[i].Hw * .6f); L.Add(new Goal { U = i, X = Cl(H.X + MathF.Sin(a) * r), Z = Cl(H.Z + MathF.Cos(a) * r), Dir = S.B.U[i].Dir }); }
    }
    // 屋里还站得下几个人：窗口、门后各一个，房间里再加几个；已经在里头的算占着（自己选中的不算）
    public int Room(int h) { var P = S.Land.Houses[h].Rooms; if (P == null) return 0; if (OnTop(h)) { int f = Walls.Fit(S.Ground, h); var H = S.Land.Houses[h]; for (int i = 0; i < S.B.In.Length; i++) if (S.B.In[i] >= 0 && S.B.Alive[i] != 0 && M0.Hyp(S.B.X[i] - H.X, S.B.Z[i] - H.Z) < 62 && S.Ground.Same(S.B.In[i], h) && !Sel.Contains(OwnerOf(i))) f--; return Math.Max(0, f); } int n = (P.Wins?.Length ?? 0) + (P.Posts?.Length ?? 0) + (P.Rm?.Length ?? 0); for (int i = 0; i < S.B.In.Length; i++) if (S.B.In[i] == h && S.B.Alive[i] != 0) { int u = OwnerOf(i); if (!Sel.Contains(u)) n--; } return Math.Max(0, n); }
    bool OnTop(int h) => h >= 0 && S.Ground.Top(h);                                                                // 能上人的城墙
    bool Upon(int man, int h) { int q = S.B.In[man]; if (q < 0 || !S.Ground.Same(q, h)) return false; var H = S.Land.Houses[h]; return M0.Hyp(S.B.X[man] - H.X, S.B.Z[man] - H.Z) < H.W / 2 + 2; }   // 站在这一段墙上
    bool CanIn(int i, int h) => OnFoot(U[i].K) && (U[i].K.Modern || U[i].Cls == Cls.Inf && OnTop(h));
    int OwnerOf(int man) { int a = 0, b = U.Length - 1; while (a < b) { int m = (a + b + 1) / 2; if (S.B.U[m].O <= man) a = m; else b = m - 1; } return a; }
    // 农庄、院子：最近的一支步兵进去，别的在外头
    void Fort(List<Goal> L, List<int> G, int f, float x, float z)
    {
        var F = S.Land.Forts[f]; int best = -1; float bd = 1e9f; foreach (var i in G) if (U[i].Cls == Cls.Inf) { float d = M0.Hyp(S.B.U[i].X - F.X, S.B.U[i].Z - F.Z); if (d < bd) { bd = d; best = i; } } var rest = new List<int>(G); if (best >= 0) { rest.Remove(best); L.Add(new Goal { U = best, X = F.X, Z = F.Z, Fort = f, Dir = S.B.U[best].Dir }); } if (rest.Count > 0) { var o = Move(x, z, rest); float R = MathF.Max(F.W, F.D) / 2 + 26; for (int k = 0; k < o.Count; k++) { var g = o[k]; float a = MathF.Atan2(S.B.U[g.U].X - F.X, S.B.U[g.U].Z - F.Z); if (M0.Hyp(g.X - F.X, g.Z - F.Z) < R) { g.X = F.X + MathF.Sin(a) * R; g.Z = F.Z + MathF.Cos(a) * R; } L.Add(g); } }
    }
    // 右键拖一条线：按需要分宽度，面朝线的前方（从右往左拖是朝后）。纵队拉得够宽、排得成横队，就变横队
    readonly List<int> _so = [];
    public List<Goal> Line(Vector3 a, Vector3 b, List<int> G)
    {
        var L = new List<Goal>(); int n = G.Count; float len = M0.Hyp(b.X - a.X, b.Z - a.Z); if (n == 0 || len < .1f) return L; float rx = (a.X - b.X) / len, rz = (a.Z - b.Z) / len, dir = MathF.Atan2(-rz, rx); _so.Clear(); _so.AddRange(G); _so.Sort((p, q) => Key(p).CompareTo(Key(q))); float Key(int i) => (S.B.U[i].X - a.X) * -rx + (S.B.U[i].Z - a.Z) * -rz;
        bool allMod = true; float need = 0, fix = 0; foreach (var i in _so) { var K = U[i].K; if (!K.Modern) allMod = false; float w = Need(i, out bool f); if (f) fix += w; else need += w; } if (allMod) { for (int k = 0; k < n; k++) { float t = len * (k + .5f) / n; L.Add(new Goal { U = _so[k], X = Cl(a.X - rx * t), Z = Cl(a.Z - rz * t), Dir = dir, HasDir = true, Face = true }); } return L; }
        float free = MathF.Max(1, len - fix - 5 * (n - 1)), pos = 0, sum = 0; foreach (var i in _so) sum += Need(i, out bool f2) is var w && f2 ? w : free * w / MathF.Max(.01f, need); float slack = MathF.Max(0, len - sum - 5 * (n - 1)) / n;
        foreach (var i in _so) { var K = U[i].K; ref var q = ref S.B.U[i]; float w = Need(i, out bool f); if (!f) w = free * w / MathF.Max(.01f, need); float t = pos + (w + slack) / 2; pos += w + slack + 5; int files = 0; Form? nf = null; if (!K.Modern && K.Cls is Cls.Inf or Cls.Cav && K.Big == BigK.No) { if (q.Form == Form.Column && K.Cls == Cls.Inf && w / Gap(K, Form.Line) >= q.N / (Math.Max(1, K.Ranks) + 1.5f)) nf = Form.Line; int hi = q.Form == Form.Column && nf == null ? Math.Max(2, q.N / 3) : q.N; files = Math.Clamp((int)(w / Gap(K, q.Form)), Math.Min(hi, K.Cls == Cls.Cav ? 4 : 6), Math.Max(1, hi)); } L.Add(new Goal { U = i, X = Cl(a.X - rx * t), Z = Cl(a.Z - rz * t), Dir = dir, HasDir = true, Face = true, Files = files, Form = nf }); } return L;
    }
    float Need(int i, out bool fix) { var K = U[i].K; ref var q = ref S.B.U[i]; fix = K.Cls is Cls.Art or Cls.Gen or Cls.Veh; if (K.Modern) { fix = true; return 16; } return K.Cls switch { Cls.Art => 13 * MathF.Max(1, q.GunN > 0 ? q.GunN : q.N0 / 6), Cls.Gen => 8, Cls.Cav => .75f * q.N * (K.Big != BigK.No ? 4 : 1), _ => .3f * q.N * (q.Form == Form.Skirm ? 3 : 1) }; }
    // 落点的样子：半宽、半深
    public void Shape(in Goal g, out float hw, out float hd)
    {
        var K = U[g.U].K; ref var q = ref S.B.U[g.U]; hw = q.Hw; hd = q.Hd; if (K.Modern || K.Big != BigK.No || K.Cls is Cls.Art or Cls.Gen) { hw = MathF.Max(hw, 2); hd = MathF.Max(hd, 2); return; } var f = g.Form ?? q.Form; int n = Math.Max(1, q.N), files = g.Files > 0 ? g.Files : f == q.Form && q.Files > 0 ? q.Files : f == Form.Column ? Math.Max(2, n / 12) : Math.Max(4, n / Math.Max(1, K.Ranks)); if (f == Form.Square) { hw = hd = MathF.Max(4, n * .78f / 8 + 2); return; } hw = files * Gap(K, f) / 2; hd = MathF.Max(1, MathF.Ceiling((float)n / files) * (K.Cls == Cls.Cav ? 3.1f : f == Form.Skirm ? 3.1f : 1.05f) / 2);
    }
}