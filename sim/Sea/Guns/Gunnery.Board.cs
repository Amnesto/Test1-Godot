using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 钩船、搭吊桥、跳帮、夺船、夺回来、押船、火船。全在逐个做的 Touch、Fly 里，可以改两边的账。
// 跳过去的永远是船自己原来的船员（Men.Fit），所以他们都算 Ships[来的船].Fac 那一方的人；一条甲板上几方都有时，按队把力量加起来比
public sealed partial class Gunnery
{
    [StructLayout(LayoutKind.Auto)] struct Pair { public int A, B, Until; }                        // 刚砍断绳子的两条船，一阵子不再钩
    Pair[] _pairs; int _pairN;
    const int Beat = 10;                                                                            // 一秒算一轮

    // 船上能拿起武器的有几个：兵全算，水手炮手算八成，桨手按船型写的那几成（自由民能打，奴隶不能）
    static int Fighters(ShipType t, int fit) { if (t.Crew <= 0 || fit <= 0) return 0; int sail = Math.Max(0, t.Crew - t.Marines - t.Rowers); return (int)(fit * MathF.Min(1, (t.Marines + .8f * sail + t.RowerK * t.Rowers) / t.Crew) + .5f); }
    int Party(SeaShip s) => s.Own == s.Fac ? Fighters(s.T, s.Men.Fit) : 0;
    // 一个人顶几个：斗志、手艺、家伙、眼下的士气
    float Worth(SeaShip s) => (.55f + .45f * MathF.Min(1.6f, s.K.N.Will)) * (1 + s.K.N.Fist - MathF.Min(.4f, .12f * s.Men.Stress)) * (.62f + .5f * s.K.Skill) * _kit[s.Id].Edge;
    // 从 a 往 b 爬：对面高就吃力，从高处往下跳占便宜；吊桥搭上去是平着走过去的
    static float High(SeaShip a, SeaShip b, bool bridge) { float k = Math.Clamp(1 - .15f * (b.T.BoardH - a.T.BoardH), .3f, 1.3f); return bridge ? MathF.Max(1.15f, k) : k; }
    // 守船的有多大劲：船主那一队所有的人
    float Defence(SeaShip b) { Span<float> v = stackalloc float[SeaC.MaxFac]; Weigh(b, v); return v[B.TeamOf(b)]; }
    // 一条甲板上各队的劲。原来的船员算原来那一方的；别船来的按来的那条船的手艺；跨着船舷往上打的吃亏
    float Weigh(SeaShip s, Span<float> v)
    {
        v.Clear(); int own = s.S == SState.Struck ? 0 : Fighters(s.T, s.Men.Fit); v[B.Fac[s.Fac].Team] += own * Worth(s); for (int f = 0; f < B.Fac.Length; f++) { int m = s.Deck.Men[f]; if (m == 0) continue; int c = s.Deck.From[f]; var a = (uint)c < B.Ships.Length ? B.Ships[c] : s; v[B.Fac[f].Team] += m * Worth(a) * (f == s.Own || a == s ? 1 : M0.Mix(High(a, s, a.Gun.OnBridge == s.Id), 1, M0.Clamp01(1 - s.Deck.On) * .7f)); } float sum = 0; foreach (float x in v) sum += x; return sum;
    }

    int Live(int a, int b) { for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; if (!l.Dead && (l.A == a && l.B == b || l.A == b && l.B == a)) return i; } return -1; }
    int Bond(int a, int b) { for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; if (l.A == a && l.B == b || l.A == b && l.B == a) return i; } return -1; }
    int Tie(int a, int b, float za, float zb, bool corvus, bool dead)
    {
        int i = Bond(a, b); var A = B.Ships[a]; var Z = B.Ships[b]; if (i < 0) { if (LinkN == Links.Length) Array.Resize(ref Links, LinkN * 2); i = LinkN++; Links[i] = new Link { A = a, B = b, Dead = true }; } ref var l = ref Links[i]; if (l.A != a) (za, zb) = (zb, za); if (!l.Dead || dead) return i;
        A = B.Ships[l.A]; Z = B.Ships[l.B]; var d = Z.A.O - A.A.O; float sa = Vector3.Dot(d, A.A.X) >= 0 ? 1 : -1, sb = Vector3.Dot(-d, Z.A.X) >= 0 ? 1 : -1; l.Pa = new Vector3(sa * A.H.HalfAt(za, A.H.Fb * .5f), A.H.Fb, za); l.Pb = new Vector3(sb * Z.H.HalfAt(zb, Z.H.Fb * .5f), Z.H.Fb, zb); l.T = 0; l.RestA = l.RestB = 0; l.Hold = 1; l.Corvus = corvus; l.Dead = false; l.GoA = l.GoB = 0; return i;
    }
    bool Resting(int a, int b) { for (int i = 0; i < _pairN; i++) { ref var p = ref _pairs[i]; if (p.Until < B.Tick) { p = _pairs[--_pairN]; i--; continue; } if (p.A == a && p.B == b || p.A == b && p.B == a) return true; } return false; }
    void Part(ref Link l, int rest) { if (l.Dead) return; l.Dead = true; l.GoA = l.GoB = 0; if (_pairN < _pairs.Length) _pairs[_pairN++] = new Pair { A = l.A, B = l.B, Until = B.Tick + rest }; B.Say(EvT.Ungrapple, B.Ships[l.A].World(l.Pa), l.A, l.B); var a = B.Ships[l.A].Gun; var b = B.Ships[l.B].Gun; if (a.OnBridge == l.B) a.OnBridge = -1; if (b.OnBridge == l.A) b.OnBridge = -1; }

    // 舰长下了令，或者船员自己看着打得过：肯不肯跳过去
    bool Keen(SeaShip a, SeaShip b, out bool told)
    {
        told = a.Plan.Act == Act.Board && a.Plan.Tgt == b.Id; if (told) return true; if (a.Plan.Fire == FireP.Hold || a.Plan.Act is Act.Flee or Act.Fire) return false; float x = BoardOdds(a, b); return x > 1.45f || x > .75f && a.K.N.Board >= .6f || x > 1 && a.K.N.Board > .3f;
    }

    // 每步：谁能钩上谁
    void Hook()
    {
        Span<int> id = stackalloc int[64]; foreach (var a in B.Ships)
        {
            var g = a.Gun; if (g.Bridge > 0 || a.T.Corvus) g.Bridge = Math.Clamp(g.Bridge + (g.OnBridge >= 0 ? .11f : -.007f), 0, 1); if (!B.Due(a.Id, Beat) || !a.Fights || !a.K.Grapples || a.Under || a.Own != a.Fac || a.Men.Fit < 4 || g.LitAt >= 0 || a.T.FireShip) continue; int n = B.Near(a.P.X, a.P.Z, a.H.Rad + B.RadMax + 25, id);
            for (int k = 0; k < n; k++)
            {
                var b = B.Ships[id[k]]; if (b == a || !b.Here || b.Under || !B.Foe(a, b) || !(b.Fights || b.S == SState.Struck) || b.Gun.LitAt >= 0 || Live(a.Id, b.Id) >= 0) continue; float gap = Clear(a, a.P, b, b.P, out float za, out float zb); if (gap > 14) continue; var r = B.Rng(a.Id, Use.SeaBoard, b.Id); if (gap < 14 && b.T.High && a.K.N.Sickle > 0 && b.W.SailK > .05f && r.P(.03f * a.K.N.Sickle * a.K.Skill)) { for (int m = 0; m < b.Masts.Length; m++) if (b.Masts[m].Down < 2) { ref var h = ref B.Main.Hurt(b.Id, HarmK.Sail, Weap.Board, a.Id, a.Own, 1); h.Idx = (short)m; h.P = b.H.Masts[m].P; } b.Gun.Shook += .1f; } // 长杆镰刀钩断帆桁索，帆就掉下来
                if (gap > 9 || Resting(a.Id, b.Id) && a.Plan.Act != Act.Board) continue; float slide = (a.Vel - b.Vel).Length(); bool bridge = a.T.Corvus && gap < 6 && slide < 5 && B.Tick - g.BridgeAt > 400 && Vector3.Dot(b.A.O - a.A.O, a.A.Z) > -.3f * a.H.L; if (!Keen(a, b, out bool told) && !(bridge && a.Plan.Fire != FireP.Hold) || b.H.L < 12 && a.H.L > 30 && !told || b.H.L < 6) continue;
                if (bridge) { if (!r.P(.5f)) continue; g.BridgeAt = B.Tick; g.OnBridge = b.Id; } else { if (slide > 3.5f || !r.P(.32f * a.K.N.Hook * (.5f + .6f * a.K.Skill) * (1 - gap / 12) * (1 - slide / 4.5f) / (1 + .25f * B.Env.Waves.Hs))) continue; }
                Tie(a.Id, b.Id, za, zb, bridge, false); B.Say(EvT.Grapple, a.World(new Vector3(0, a.H.Fb, za)), a.Id, b.Id, f: bridge ? 1 : 0, fac: a.Own); a.Tally.Boarded++; break;
            }
        }
    }

    // 每步：先把上一步在别人甲板上倒下的记回各人的船，再过人、打、夺
    void Cross()
    {
        for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; l.T += SeaC.DT; l.GoA = l.GoB = 0; Fell(B.Ships[l.A], B.Ships[l.B], ref l.OnA); Fell(B.Ships[l.B], B.Ships[l.A], ref l.OnB); }
        if (B.Tick % Beat == 3) { for (int i = 0; i < LinkN; i++) Keep(ref Links[i]); foreach (var s in B.Ships) if (s.Here && s.Deck.Sum() > 0) Brawl(s); }
        if (B.Tick % 20 == 7) Feel(); if (B.Tick % Beat == 5) Accept();
        for (int i = 0; i < LinkN; i++) { ref var l = ref Links[i]; if (l.Dead && l.OnA == 0 && l.OnB == 0) { Links[i] = Links[--LinkN]; i--; } }
        if (B.Tick % Beat == 3) { foreach (var s in B.Ships) s.Gun.Hooks = 0; for (int i = 0; i < LinkN; i++) if (!Links[i].Dead) { B.Ships[Links[i].A].Gun.Hooks++; B.Ships[Links[i].B].Gun.Hooks++; } }
    }
    // a 的人在 b 的甲板上被打倒了几个：从离船改记成死伤
    void Fell(SeaShip a, SeaShip b, ref int on) { int k = b.Deck.Lost[a.Fac]; if (k == 0 || on == 0) return; k = Math.Min(k, on); b.Deck.Lost[a.Fac] -= k; on -= k; Down(a, k, b.Id); }
    void Down(SeaShip a, int k, int salt) { var r = B.Rng(a.Id, Use.SeaCrew, salt); int dead = Math.Clamp((int)(k * .4f + r.F()), 0, k); a.Men.Away -= k; a.Men.Dead += dead; a.Men.Hurt += k - dead; a.Tally.Lost += dead; }

    // 一对钩着的船：还拉不拉得住，两边各过去多少人
    void Keep(ref Link l)
    {
        var a = B.Ships[l.A]; var b = B.Ships[l.B]; if (!l.Dead)
        {
            var pa = a.World(l.Pa); var pb = b.World(l.Pb); float d = SeaM.Dist(pa.X, pa.Z, pb.X, pb.Z); bool gone = !a.Here || !b.Here || a.Under || b.Under || a.S == SState.Sinking && a.F.Sink > .5f || b.S == SState.Sinking && b.F.Sink > .5f; if (gone || d > 13) { Part(ref l, 300); return; } if (!B.Foe(a, b) && l.T > 60 && Calm(a) && Calm(b)) { Part(ref l, 600); return; }
            Chop(a, b, ref l, l.OnB); Chop(b, a, ref l, l.OnA); if (l.Hold <= 0) { Part(ref l, 450); return; } if (d < 4.5f || l.Corvus && d < 9) { float wide = Side(a, b); l.GoA = Pass(a, b, wide, l.Corvus && a.Gun.OnBridge == b.Id, ref l.OnA, ref l.RestA); l.GoB = Pass(b, a, wide, l.Corvus && b.Gun.OnBridge == a.Id, ref l.OnB, ref l.RestB); }
        }
        else { if (l.OnA > 0) Strand(a, b, ref l.OnA); if (l.OnB > 0) Strand(b, a, ref l.OnB); }
    }
    bool Calm(SeaShip s) { for (int f = 0; f < B.Fac.Length; f++) if (s.Deck.Men[f] > 0 && B.Foe(f, s.Own)) return false; return true; }
    // 被钩住又不想打的，砍绳子。对方有人守着就难砍
    void Chop(SeaShip s, SeaShip foe, ref Link l, int aboard) { if (!s.Fights || !B.Foe(s, foe) || foe.Gun.OnBridge == s.Id || s.Hands < 4) return; bool out1 = s.Plan.Act is Act.Flee or Act.Dodge || BoardOdds(s, foe) < .6f || foe.Gun.LitAt >= 0; if (!out1 || aboard > s.Hands / 5) return; l.Hold -= .035f * MathF.Min(1.5f, s.Hands / 60f) * (.5f + .6f * s.K.Skill) * (foe.Fights ? 1 : 3); }
    // 两条船贴着的一段有几米
    static float Side(SeaShip a, SeaShip b) { float c = MathF.Abs(MathF.Cos(a.P.Dir - b.P.Dir)); if (c < .7f) return MathF.Min(a.H.B, b.H.B) + 2; var ax = new Vector3(MathF.Sin(a.P.Dir), 0, MathF.Cos(a.P.Dir)); float x = MathF.Abs(Vector3.Dot(b.A.O - a.A.O, ax)), o = MathF.Min(a.H.L, .5f * (a.H.L + b.H.L * c) - x); return Math.Clamp(MathF.Min(o, b.H.L), MathF.Min(a.H.B, b.H.B), 80); }

    int Pass(SeaShip a, SeaShip b, float wide, bool bridge, ref int on, ref int rest)
    {
        bool foe = B.Foe(a, b); int f = a.Fac; float dt = Beat * SeaC.DT; var r = B.Rng(a.Id, Use.SeaBoard, b.Id + 512); float rate = bridge ? 1.6f + wide * .02f : wide * .07f; if (a.Own != a.Fac || !a.Alive && a.S != SState.Sinking) { if (on > 0 && a.S is SState.Struck) Back(a, b, Math.Min(on, 1 + (int)(rate * 2)), ref on); return 0; }
        if (!foe) { int keep = b.Own == f && b.Fac != b.Own ? Guard(a, b) : 0, k = Math.Min(on - keep, 1 + (int)(rate * dt * 1.5f)); if (k > 0 && Calm(b)) Back(a, b, k, ref on); return 0; }                                                       // 船已经是自己人的了：留下押船的，别的回去
        if (on > 0 && (!a.Fights || BoardOdds(a, b) < (a.Plan.Act == Act.Board && a.Plan.Tgt == b.Id ? .4f : .6f) || !Calm(a) && a.Deck.On < .45f)) { Back(a, b, Math.Min(on, 2 + (int)(rate * dt * 2)), ref on); rest = B.Tick + 900; return 0; } if (B.Tick < rest) return 0; bool keen = Keen(a, b, out _) || on > 0 && BoardOdds(a, b) > .8f || bridge; if (!keen || !a.Fights || !b.Here) return 0;
        int all = Fighters(a.T, a.Men.Fit), stay = Math.Max(4, (int)(a.Men.All * (a.Plan.Act == Act.Board ? .12f : .22f))), can = Math.Min(all, a.Men.Fit - stay); if (can <= 0) return 0; int n = Math.Min(can, (int)(rate * dt + r.F())); int crowd = (int)MathF.Max(12, b.H.Deck * .6f); for (int k = 0; k < B.Fac.Length; k++) if (B.Fac[k].Team == B.Fac[f].Team) crowd -= b.Deck.Men[k]; n = Math.Min(n, crowd); if (n <= 0) return 0;                          // 甲板就那么大，一方最多站这么多
        if (on == 0) B.Say(EvT.BoardGo, a.World(new Vector3(0, a.H.Fb, 0)), a.Id, b.Id, f: Math.Max(n, Math.Min(can, 40)), fac: a.Own); a.Men.Fit -= n; a.Men.Away += n; on += n; b.Deck.Men[f] += n; if (b.Deck.From[f] < 0 || b.Deck.Men[f] == n) b.Deck.From[f] = a.Id; a.Men.FightAt = b.Men.FightAt = B.Tick; return n;
    }
    void Back(SeaShip a, SeaShip b, int k, ref int on) { k = Math.Min(k, Math.Min(on, b.Deck.Men[a.Fac])); if (k <= 0) return; on -= k; b.Deck.Men[a.Fac] -= k; a.Men.Away -= k; a.Men.Fit += k; if (b.Deck.Men[a.Fac] == 0) b.Deck.From[a.Fac] = -1; }
    static int Guard(SeaShip a, SeaShip b) => Math.Clamp((int)(.1f * a.Men.All), 6, 45) + (b.Men.Taken - b.Men.Far) / 14;
    // 绳子断了，人还在对面：不在打仗、船又挨得近，就坐小艇回来；押船的留下
    void Strand(SeaShip a, SeaShip b, ref int on) { if (!a.Alive || !b.Here || a.Own != a.Fac) return; bool ours = !B.Foe(a, b); int keep = ours && b.Own == a.Fac && b.Fac != b.Own ? Guard(a, b) : 0; if (on <= keep || !Calm(b) || B.Foe(b, a) || a.To(b) > 400) return; if (B.Tick % 100 == 3) Back(a, b, Math.Min(on - keep, 12), ref on); }

    // 一条甲板上的混战：几方都在就按队算，谁都打所有的外队
    void Brawl(SeaShip s)
    {
        Span<float> v = stackalloc float[SeaC.MaxFac]; float sum = Weigh(s, v); int own = B.TeamOf(s), top = own, teams = 0; for (int t = 0; t < B.Teams; t++) { if (v[t] > 0) teams++; if (v[t] > v[top]) top = t; } s.Deck.Top = Lead(s, top); if (sum <= 0) return;
        if (teams == 1 && v[own] > 0) { if (s.Deck.On < 1) s.Deck.On = MathF.Min(1, s.Deck.On + .02f); return; } bool fresh = B.Tick - s.Gun.WonAt < 300; if (v[own] <= 0 && (!fresh || teams == 0)) { Seize(s, top); return; } if (v[own] <= 0 && teams == 1) return;       // 船主那一队没人了，船就归别人。刚易手的先等半分钟：两边的船都还在往上派人，谁站住了算谁的
        s.Men.FightAt = B.Tick; var r = B.Rng(s.Id, Use.SeaBoard, 5003); float front = MathF.Min(1.6f * s.H.L, 90) * (s.H.L < 18 ? 1.5f : 1), dt = Beat * SeaC.DT; int men = Fighters(s.T, s.S == SState.Struck ? 0 : s.Men.Fit) + s.Deck.Sum(); Span<int> heads = stackalloc int[SeaC.MaxFac]; heads.Clear(); heads[B.Fac[s.Fac].Team] += s.S == SState.Struck ? 0 : Fighters(s.T, s.Men.Fit); for (int f = 0; f < B.Fac.Length; f++) heads[B.Fac[f].Team] += s.Deck.Men[f];
        for (int t = 0; t < B.Teams; t++)                                                           // 每队挨的 = 接触面 × 别队的劲比自己的劲
        {
            if (v[t] <= 0 || heads[t] == 0) continue; float others = sum - v[t], x = others / v[t], ct = MathF.Min(heads[t], MathF.Min(men - heads[t], front)); int hit = Draw(.0013f * ct * dt * Math.Clamp(x, .25f, 2.2f) * MathF.Max(1, _kit[s.Id].Edge * .6f), ref r); hit = Math.Min(hit, heads[t]); if (hit <= 0) continue; int by = -1; byte bf = 255; for (int f = 0; f < B.Fac.Length; f++) if (B.Fac[f].Team != t && s.Deck.Men[f] > 0) { by = s.Deck.From[f]; bf = (byte)f; } if (by < 0) { by = s.Id; bf = s.Own; }
            for (int f = 0; f < B.Fac.Length && hit > 0; f++) { if (B.Fac[f].Team != t || s.Deck.Men[f] == 0) continue; int k = Math.Min(s.Deck.Men[f], (int)(hit * (float)s.Deck.Men[f] / heads[t] + r.F())); s.Deck.Men[f] -= k; s.Deck.Lost[f] += k; hit -= k; if ((uint)by < B.Ships.Length) B.Ships[by].Tally.Killed += k; } if (B.Fac[s.Fac].Team == t && hit > 0) { int k = Math.Min(hit, s.Men.Fit), dead = Math.Clamp((int)(k * .4f + r.F()), 0, k); s.Men.Fit -= k; s.Men.Dead += dead; s.Men.Hurt += k - dead; s.Tally.Lost += dead; if ((uint)by < B.Ships.Length && by != s.Id) B.Ships[by].Tally.Killed += k; }
            if ((uint)by < B.Ships.Length && by != s.Id) B.Main.Hurt(s.Id, HarmK.Men, Weap.Board, by, bf, 0);                                                           // 只为记下“刚打伤过人”
        }
        float q = v[own] / sum; s.Deck.On = Math.Clamp(s.Deck.On + .016f * (2 * q - 1) * dt * MathF.Min(1, 45 / s.H.L + .3f), 0, 1); bool broke = q < .4f && s.Men.Heart < .25f && s.Own == s.Fac && r.P(.02f * (1 - q)); if ((s.Deck.On <= 0 || broke) && !(fresh && v[own] <= 0)) Seize(s, Best(v, own));
    }
    int Best(Span<float> v, int not) { int b = -1; for (int t = 0; t < B.Teams; t++) if (t != not && v[t] > 0 && (b < 0 || v[t] > v[b])) b = t; return b; }
    // 一队里人最多的那一方；原来的船主那一方优先
    byte Lead(SeaShip s, int team) { if (B.Fac[s.Fac].Team == team) return s.Fac; int b = -1; for (int f = 0; f < B.Fac.Length; f++) if (B.Fac[f].Team == team && s.Deck.Men[f] > 0 && (b < 0 || s.Deck.Men[f] > s.Deck.Men[b])) b = f; return b < 0 ? s.Own : (byte)b; }
    static int Draw(float x, ref Rand r) { if (x <= 0) return 0; if (x > 20) return Math.Max(0, (int)(x + MathF.Sqrt(x) * r.Gauss() + .5f)); float l = MathF.Exp(-x), p = 1; int k = 0; do { k++; p *= r.F(); } while (p > l && k < 80); return k - 1; }

    // 夺下来了：船归甲板上最强的那一队里人最多的一方。原来的船员被俘；要是夺船的正是原主那一队，就是夺回来，被俘的又拿起武器
    void Seize(SeaShip s, int team)
    {
        if (team < 0 || team == B.TeamOf(s)) return; byte to = Lead(s, team), old = s.Own; bool home = B.Fac[s.Fac].Team == team; s.Own = to; s.Deck.On = 1; s.Deck.Top = to; int by = s.Deck.From[to]; if (home) { int k = s.Men.Taken - s.Men.Far; s.Men.Taken -= k; s.Men.Fit += k; s.S = SState.Ok; s.OutAt = -1; s.Men.Stress *= .6f; s.Gun.Shook = 0; } else { s.Men.Taken += s.Men.Fit; s.Men.Fit = 0; s.S = SState.Prize; if (s.OutAt < 0) B.Leave(s); else s.OutAt = B.Tick; }
        s.Gun.WonAt = B.Tick; s.Gun.StruckAt = -1; s.Gun.TakeBy = -1; s.Gun.LitAt = -1; s.Men.Stress = MathF.Min(s.Men.Stress, .8f); foreach (ref var b in s.Gun.Bats.AsSpan()) { b.Tgt = -1; b.Good = false; } s.Plan.Tgt = s.Plan.Tgt2 = -1; s.Plan.Act = Act.Loose; s.Plan.ByPlayer = false; if ((uint)by < B.Ships.Length && by != s.Id) B.Ships[by].Tally.Took++; Muster(s, true); B.Say(EvT.Taken, s.A.O, s.Id, by, old, s.Hands, fac: to);
    }

    // ---- 降了的船谁来接收 ----
    void Accept()
    {
        foreach (var s in B.Ships)
        {
            var g = s.Gun; if (s.S != SState.Struck) continue; if (g.TakeBy >= 0) { var q = B.Ships[g.TakeBy]; if (!q.Fights || !B.Foe(q, s) || q.Own != q.Fac || q.To(s) > 1500) { g.TakeBy = -1; continue; } if (B.Tick < g.TakeAt) continue; int n = Math.Min(Math.Clamp((int)(.1f * q.Men.Fit), 5, 45), q.Men.Fit / 2); if (n <= 0) { g.TakeBy = -1; continue; } int i = Tie(q.Id, s.Id, 0, 0, false, true); ref var l = ref Links[i]; q.Men.Fit -= n; q.Men.Away += n; if (l.A == q.Id) l.OnA += n; else l.OnB += n; s.Deck.Men[q.Fac] += n; if (s.Deck.From[q.Fac] < 0) s.Deck.From[q.Fac] = q.Id; B.Say(EvT.BoardGo, q.A.O, q.Id, s.Id, f: n, fac: q.Own); Seize(s, B.TeamOf(q)); continue; }
            if ((B.Tick / Beat + s.Id) % 10 != 0 || B.Tick - g.StruckAt < 600) continue; int best = -1; float bd = 420 + s.H.L * 2; foreach (var q in B.Ships) { if (!q.Fights || q.Own != q.Fac || q.Under || !B.Foe(q, s) || q.Plan.Act == Act.Flee) continue; float d = q.To(s); if (d < bd && q.Men.Fit > MathF.Min(120, .25f * s.Men.Fit + 8)) { bd = d; best = q.Id; } } if (best < 0 || !B.Rng(s.Id, Use.SeaBoard, 5001).P(.35f)) continue; g.TakeBy = best; g.TakeAt = B.Tick + 300 + (int)(bd / 1.4f * SeaC.HZ);         // 放小艇，划过去
        }
        // 押船的太少，被俘的人多：可能反过来夺船
        if (B.Tick % 100 == 5) foreach (var s in B.Ships) { if (s.S != SState.Prize || s.Own == s.Fac) continue; int guard = s.Deck.Men[s.Own], held = s.Men.Taken - s.Men.Far; if (held < 12 || !Calm(s)) continue; float x = held / MathF.Max(1, guard * 9f); if (x < 1 || !B.Rng(s.Id, Use.SeaBoard, 5002).P(.0008f * (x - 1) * s.K.N.Will)) continue; int up = held * 2 / 3; s.Men.Taken -= up; s.Men.Fit += up; s.Deck.On = .8f; B.Say(EvT.Msg, s.A.O, s.Id, s: s.Name + "上的俘虏动手夺船了"); }
    }

    // ---- 火船 ----
    void Foul()
    {
        foreach (var s in B.Ships)
        {
            if (!s.T.FireShip || !s.Here) continue; var g = s.Gun; if (g.LitAt < 0) { if (!s.Fights || s.Plan.Fire == FireP.Hold || !B.Due(s.Id, 5)) continue; int near = -1; float bd = 120; foreach (var q in B.Ships) { if (!q.Fights || !B.Foe(s, q) || q.Under) continue; if (SeaM.Dist(s.P.X, s.P.Z, q.P.X, q.P.Z) > bd + q.H.Rad + s.H.Rad) continue; float c = Clear(s, s.P, q, q.P, out _, out _); float br = MathF.Abs(s.Bearing(q.P.X, q.P.Z)); if (c < bd && (br < .9f || c < 15)) { bd = c; near = q.Id; } } if (near < 0) continue; Light(s, near); }
            else if (B.Due(s.Id, 5)) foreach (var q in B.Ships) { if (q == s || !q.Here || q.Under || SeaM.Dist(s.P.X, s.P.Z, q.P.X, q.P.Z) > 6 + q.H.Rad + s.H.Rad) continue; float c = Clear(s, s.P, q, q.P, out float za, out float zb); if (c > 2.5f) continue; var r = B.Rng(s.Id, Use.SeaBurn, q.Id + 100); if (Live(s.Id, q.Id) < 0 && r.P(.12f)) { Tie(s.Id, q.Id, za, zb, false, false); B.Say(EvT.Grapple, s.A.O, s.Id, q.Id, fac: s.Fac); } ref var h = ref B.Main.Hurt(q.Id, HarmK.Heat, Weap.Board, s.Id, s.Fac, 2.5e5f * MathF.Max(.3f, s.W.Fire)); h.P = new Vector3(0, q.H.Fb, zb); }        // 缠上了：桅、帆、索具一起烧过去
        }
    }
    // 点火：放下小艇，船上的人走
    void Light(SeaShip s, int tgt)
    {
        var g = s.Gun; g.LitAt = B.Tick; for (int k = 0; k < 4; k++) { ref var h = ref B.Main.Hurt(s.Id, HarmK.Heat, Weap.Self, s.Id, s.Fac, 4e6f); h.P = new Vector3(0, s.H.Fb, (k - 1.5f) * .22f * s.H.L); if (k > 1) h.Comp = (short)Math.Min(s.CN - 1, k - 2); } int n = s.Men.Fit; if (n > 0) { s.Men.Fit = 0; s.Men.Sea += n; Muster(s, true); Drop1(s, s.Id, s.Fac, n, 1, s.World(new Vector3(0, 0, -.55f * s.H.L)), -s.A.Z * 1.2f); } B.Say(EvT.Fire, s.A.O, s.Id, tgt, f: 1, fac: s.Fac);
    }
}
