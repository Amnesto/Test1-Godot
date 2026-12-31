using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.View;

// 动作号
static class Q
{
    static int I(string s) => An.Id(s);
    public static readonly int step = I("step"), march = I("march"), jog = I("jog"), run = I("run"), charge = I("charge"), flee = I("flee"), fleeN = I("fleeN"), turn = I("turn"), idle = I("idle"), idle2 = I("idle2"), order = I("order"), order2 = I("order2"), ready = I("ready"), aim = I("aim"), fire = I("fire"), aimK = I("aimK"), fireK = I("fireK"), reload = I("reload"), span = I("span"), guard = I("guard"), thrust = I("thrust"), thrustH = I("thrustH"), butt = I("butt"), parry = I("parry"), parryB = I("parryB"), kneel = I("kneel"), flinch = I("flinch"), duck = I("duck"), cheer = I("cheer"), cheer2 = I("cheer2"), throw_ = I("throw");
    public static readonly int dieF = I("dieF"), dieB = I("dieB"), dieS = I("dieS"), dieK = I("dieK"), dieT = I("dieT"), dieX = I("dieX"), hurt = I("hurt"), die = I("die"), dieR = I("dieR"), bmarch = I("bmarch"), brun = I("brun"), bidle = I("bidle"), idleS = I("idleS"), gidle = I("gidle"), gpush = I("gpush"), gwalk = I("gwalk"), gram = I("gram"), gstaff = I("gstaff"), gload = I("gload"), gvent = I("gvent"), ghold = I("ghold"), gtouch = I("gtouch"), gaim = I("gaim"), gheave = I("gheave"), gcover = I("gcover");
    public static readonly int walk = I("walk"), trot = I("trot"), canter = I("canter"), gallop = I("gallop"), lgallop = I("lgallop"), lwalk = I("lwalk"), graze = I("graze"), cutR = I("cutR"), cutL = I("cutL"), stab = I("stab"), rear = I("rear"), gcutR = I("gcutR"), gcutL = I("gcutL"), gshoot = I("gshoot"), gshootB = I("gshootB"), shoot = I("shoot"), wshoot = I("wshoot"), mad = I("mad"), goreL = I("goreL"), goreR = I("goreR"), stomp = I("stomp"), trumpet = I("trumpet");
    // side[k]：k 0 肩枪 1 端枪 2 旗手；左、右、后
    public static readonly int[] sideL = [I("sideL"), I("sideLP"), I("sideLB")], sideR = [I("sideR"), I("sideRP"), I("sideRB")], back = [I("back"), I("backP"), I("backB")];
    // 1914 年以后
    public static readonly int auto = I("auto"), cidle = I("cidle"), caim = I("caim"), cfire = I("cfire"), cauto = I("cauto"), creload = I("creload"), cduck = I("cduck"), cwalk = I("cwalk"), crun = I("crun"), pidle = I("pidle"), paim = I("paim"), pfire = I("pfire"), pauto = I("pauto"), preload = I("preload"), pduck = I("pduck"), crawl = I("crawl"), down = I("down"), up = I("up"), pdie = I("pdie"), cthrow = I("cthrow"), rgren = I("rgren"), sidle = I("sidle"), saim = I("saim"), sfire = I("sfire"), kidle = I("kidle"), kaim = I("kaim"), kfire = I("kfire"), swalk = I("swalk"), srun = I("srun"), scrun = I("scrun"), swaim = I("swaim"), sraim = I("sraim"), haim = I("haim"), hauto = I("hauto"), hkaim = I("hkaim"), hkauto = I("hkauto"), whip = I("whip"), jhip = I("jhip"), rhip = I("rhip"), waim = I("waim");
    public static readonly int mgG = I("mgG"), mgF = I("mgF"), mgL = I("mgL"), mgS = I("mgS"), mgSF = I("mgSF"), mgT = I("mgT"), carry = I("carry"), moL = I("moL"), moI = I("moI"), gsit = I("gsit"), gbr = I("gbr"), gsh = I("gsh"), bino = I("bino"), cbino = I("cbino"), wave = I("wave"), cdieF = I("cdieF"), cdieB = I("cdieB");
    // 炮组：cy 两个人抬枪（R 枪左边的人用右手，L 反过来；w 走 j 小跑 c 猫腰 u 从地上提起来），sh 一个人扛（U 抱起来放到肩上），cwN 空着手猫腰走；mg…R 换弹带，mgLF mgTF 副射手送弹；moW moG gbrW gshW 等着的时候
    public static readonly int cyRw = I("cyRw"), cyLw = I("cyLw"), cyRj = I("cyRj"), cyLj = I("cyLj"), cyRc = I("cyRc"), cyLc = I("cyLc"), cyRu = I("cyRu"), cyLu = I("cyLu"), shw = I("shw"), shj = I("shj"), shU = I("shU"), cwN = I("cwN"), mgR = I("mgR"), mgSR = I("mgSR"), mgLF = I("mgLF"), mgLR = I("mgLR"), mgTF = I("mgTF"), mgTR = I("mgTR"), moW = I("moW"), moG = I("moG"), gbrW = I("gbrW"), gshW = I("gshW");
    // 带手枪的人手枪收着、两手空着：跪着歇 fkA fkM、坐在脚跟上 fkH fhM、理弹药箱 fkB、手搭凉棚 fkS、按着钢盔低头 fdk fdM、蹲着 fsq fqM、站着歇 fst fsM、手在皮带扣前 fbl、紧钢盔带子 fhs、趴着 fpr（M、第二个字母是 h q s 的带 M 的都是左右反过来）；走 fwk 小跑 fjg 跑 frn 猫腰跑 fcr 横着倒着挪 fsL fsR fbk；挥手 fwv；手枪还没收 fiS fiK
    public static readonly int fkA = I("fkA"), fkM = I("fkM"), fkH = I("fkH"), fhM = I("fhM"), fkB = I("fkB"), fkS = I("fkS"), fdk = I("fdk"), fdM = I("fdM"), fsq = I("fsq"), fqM = I("fqM"), fst = I("fst"), fsM = I("fsM"), fbl = I("fbl"), fhs = I("fhs"), fpr = I("fpr"), fwk = I("fwk"), fjg = I("fjg"), frn = I("frn"), fcr = I("fcr"), fsL = I("fsL"), fsR = I("fsR"), fbk = I("fbk"), fwv = I("fwv"), fiS = I("fiS"), fiK = I("fiK");
    public static readonly int[] RestS = [fst, fbl, fsM, fsq, fst, fbl, fqM, fsM], RestSD = [fst, fsM, fbl, fsM], RestK = [fkA, fkH, fsq, fkM, fhM, fqM], RestKD = [fkA, fsq, fkM, fhM, fqM], RestU = [fdk, fsq, fdM, fqM, fdk, fqM]; // 站着没事、站着有敌情、跪着没事、跪着有敌情、挨打

    static T[] Tab<T>(T d, params (string n, T v)[] a) { var o = new T[An.Max]; Array.Fill(o, d); foreach (var (n, v) in a) o[I(n)] = v; return o; }
    static bool[] Set(string s) { var o = new bool[An.Max]; foreach (var n in s.Split(' ')) o[I(n)] = true; return o; }
    // 换到这个动作时的过渡时间（秒）
    public static readonly float[] Fade = Tab(.24f, ("aim", .14f), ("aimK", .2f), ("fire", .05f), ("fireK", .05f), ("thrust", .10f), ("thrustH", .10f), ("butt", .10f), ("parry", .08f), ("parryB", .08f), ("cutR", .12f), ("cutL", .12f), ("stab", .12f), ("flinch", .08f), ("duck", .12f), ("order", .7f), ("order2", .7f), ("hurt", .9f), ("rear", .16f), ("dieF", .10f), ("dieB", .09f), ("dieS", .10f), ("dieK", .12f), ("dieT", .08f), ("dieX", .05f), ("die", .10f), ("dieR", .10f), ("throw", .22f), ("idle", .4f), ("ready", .32f), ("guard", .24f), ("gidle", .3f), ("gstaff", .3f), ("graze", .8f), ("mgG", .3f), ("mgS", .3f), ("mgL", .35f), ("mgT", .35f), ("mgF", .12f), ("mgSF", .12f), ("mgLF", .22f), ("mgTF", .22f), ("mgR", .25f), ("mgSR", .25f), ("mgLR", .28f), ("mgTR", .28f), ("moW", .35f), ("moI", .35f), ("moG", .22f), ("gbrW", .35f), ("gshW", .35f), ("gsit", .35f), ("cwN", .2f), ("shU", .2f), ("cyRu", .2f), ("cyLu", .2f), ("fkA", .55f), ("fkM", .55f), ("fkH", .55f), ("fhM", .55f), ("fkB", .55f), ("fkS", .55f), ("fdk", .4f), ("fdM", .4f), ("fsq", .55f), ("fqM", .55f), ("fst", .55f), ("fsM", .55f), ("fbl", .55f), ("fhs", .55f), ("fpr", .55f), ("fwk", .3f), ("fjg", .3f), ("frn", .3f), ("fcr", .3f), ("fsL", .3f), ("fsR", .3f), ("fbk", .3f), ("fwv", .35f), ("fiS", .45f), ("fiK", .45f));
    // 各招式命中的时刻（秒），对准模拟里出手的那一刻
    public static readonly float[] Hit = Tab(.42f, ("thrust", .41f), ("thrustH", .43f), ("butt", .45f));
    public static readonly bool[] Shoots = Set("gshoot gshootB wshoot");                                  // 六步一轮的骑射：过渡时按步子接
    public static readonly bool[] Bare = Set("mgG mgF mgL mgS mgSF mgT carry moL moI gidle gwalk gpush gheave gcover gsit gbr gsh bino cbino cyRw cyLw cyRj cyLj cyRc cyLc cyRu cyLu shw shj shU cwN mgR mgSR mgLF mgLR mgTF mgTR moW moG gbrW gshW fkA fkM fkH fhM fkB fkS fdk fdM fsq fqM fst fsM fbl fhs fpr fwk fjg frn fcr fsL fsR fbk fwv"); // 双手都占着，不画枪
    public static readonly bool[] Twist = Set("waim whip jhip rhip swaim sraim aim saim haim"), Hip = Set("whip jhip rhip haim"); // 端着枪走：上半身可以单独转向目标
    // 投枪扔掉、拔出剑以后换的那套
    public static readonly int[] Sword = MakeSword(); static int[] MakeSword() { var o = new int[An.Max]; Array.Fill(o, -1); foreach (var n in "idle order ready step march jog run".Split(' ')) o[I(n)] = I(n + "S"); return o; }
}

public sealed partial class TroopPart
{
    static int SwordOf(int n) => n >= 0 ? Q.Sword[n] : -1;

    // ---- 事件：旁人中弹、炮弹落近、敌军溃退、战象挨疼 ----
    void OnEvent(in Ev e)
    {
        switch (e.T)
        {
            case EvT.Fall: if (e.B >= 0 && e.B < _m.Length) { FlockAt(e.B); OnFall(e.B); } break;
            case EvT.HitMan or EvT.HitShield: if (e.B >= 0 && e.B < _m.Length) { ref var m = ref _m[e.B]; var u = _u[_un[e.B]]; if (e.T == EvT.HitShield) { if (_now - m.ParT > .9f) m.ParT = _now; } else if (u.Ele) { if (R(e.B, 3) < .16f && _now - m.OvT > 5) { m.Ov = 4; m.OvT = _now; } } else if (!u.Cav && _now - m.OvT > 1) { m.Ov = 1; m.OvT = _now; } } break;
            case EvT.Trumpet: { int i = e.B >= 0 && e.B < _m.Length && _u[_un[e.B]].Ele ? e.B : e.A >= 0 && e.A < _u.Length && _u[e.A].Ele ? _u[e.A].O : -1; if (i >= 0) { _m[i].Ov = 4; _m[i].OvT = _now; } break; }
            case EvT.Impact: Scare(e.P, 2.5f, .35f); break;
            case EvT.Boom or EvT.Airburst: Scare(e.P, MathF.Min(24, 6 + MathF.Cbrt(MathF.Max(e.F, 0)) * 5), .5f); break;
            case EvT.Launch: if (e.B >= 0 && e.B < _m.Length && PhysDb.Get.Ammo[e.C].Key != "msl_fpv") _m[e.B].RgT = _now; break;
            case EvT.Break: if (e.A >= 0 && e.A < _u.Length) { ref var b = ref _B.U[e.A]; foreach (var u in _u) if (!u.Skip && u.Cls == Cls.Inf && _B.U[u.I].State == UState.Ok && Foes(_B.U[u.I].Fac, b.Fac) && Hyp(_B.U[u.I].X - b.X, _B.U[u.I].Z - b.Z) < 150) u.CheerT = _now; } break;
            case EvT.Cheer: if (e.A >= 0 && e.A < _u.Length) _u[e.A].CheerT = _now; break;
            case EvT.Crater: Resettle(e.P, e.F + 1.5f); break;
            case EvT.Raze: Raze(e.A); break;
        }
    }
    bool Foes(byte a, byte b) { if (a == b) return false; int x = _s.Setup.Factions[a].Team, y = _s.Setup.Factions[b].Team; return x < 0 || y < 0 || x != y; }
    float R(int i, int k) => Fr(MathF.Sin(i * 12.9898f + k * 78.233f + _now * 3.7f) * 43758.5453f);
    // 站着没事的人被旁边的事惊到：o 1 一缩 2 一蹲
    void Dodge(int j, byte o) { ref var m = ref _m[j]; if (_now - m.OvT > 1.4f && _B.Alive[j] != 0 && _B.St[j] is Do.Idle or Do.Ready or Do.Guard) { m.Ov = o; m.OvT = _now + R(j, 1) * .14f; } }
    void FlockAt(int i) { var u = _u[_un[i]]; if (u.Skip || u.Cav || u.Big) return; bool ball = _B.DeadBy[i] == Cause.Ball; float r = ball ? 3.4f : u.Ww ? 2.2f : 1.9f, pr = ball ? .55f : u.Ww ? .3f : .42f; for (int j = u.O; j < u.O + u.N0; j++) if (j != i && Hyp(_B.X[j] - _B.X[i], _B.Z[j] - _B.Z[i]) < r && R(j, 2) < pr) Dodge(j, (byte)(ball && R(j, 4) < .5f ? 2 : 1)); }
    void Scare(System.Numerics.Vector3 p, float r, float pr) { foreach (var u in _u) { if (u.Skip || u.Cav || u.Big) continue; ref var b = ref _B.U[u.I]; if (b.N <= 0 || Hyp(b.X - p.X, b.Z - p.Z) > r + b.Hw + b.Hd + 6) continue; for (int j = u.O; j < u.O + u.N0; j++) if (Hyp(_B.X[j] - p.X, _B.Z[j] - p.Z) < r && R(j, 5) < pr) Dodge(j, 2); } }

    // 骑兵倒下：一半是人被打下马，空马跑掉；一半是连人带马
    struct Loose { public Uv U; public float X, Z, D, V, T, Ph, W, H, S, Tag, Hold, OldF; public int N, Old; }
    readonly List<Loose> _loose = [];
    void OnFall(int i)
    {
        var u = _u[_un[i]]; if (!u.Cav || u.Skip) return; ref var m = ref _m[i]; bool shot = Fr(m.Rnd * 37) < .5f && _B.DeadBy[i] is not (Cause.Ball or Cause.Blast or Cause.Trample or Cause.Collapse); int cap = _s.Q.Level switch { 0 => 12, 1 => 22, _ => 36 }; m.Horse = 1; if (!shot || _loose.Count >= cap || !u.An.Has(Q.lgallop)) return; m.Horse = 0;
        _loose.Add(new Loose { U = u, X = m.On ? m.X : _B.X[i], Z = m.On ? m.Z : _B.Z[i], D = _B.Dir[i], V = MathF.Max(1.5f, m.Sp), Ph = Fr(m.Ph), W = (m.Rnd - .5f) * 1.2f, H = _s.Setup.Factions[_B.U[u.I].Fac].HomeDir + MathF.PI, S = .97f + .06f * m.Rnd, Tag = u.Look + m.Rnd * .98f, N = -1, Old = -1 });
    }
    // 空马：先惊跑，再走，最后低头站着
    void Horses()
    {
        for (int q = 0; q < _loose.Count; q++)
        {
            var h = _loose[q]; float g = _g; h.T += g; float go = h.T < 11 + h.W * 4 ? 7.2f : h.T < 24 + h.W * 6 ? 1.35f : 0; h.V += (go - h.V) * MathF.Min(1, g * (go < h.V ? .55f : 1.4f)); float a = h.H + h.W + MathF.Sin(h.T * .35f + h.W * 9) * .5f; int box = _s.Ground.InBox(h.X + MathF.Sin(h.D) * 7, h.Z + MathF.Cos(h.D) * 7, 1.5f); if (box >= 0) { var bx = _s.Ground.Boxes[box]; a = MathF.Atan2(h.X - bx.X, h.Z - bx.Z); }
            h.D = Wrap(h.D + Cl(Wrap(a - h.D), -1.5f * g, 1.5f * g) * (h.V > .3f ? 1 : 0)); float nx = h.X + MathF.Sin(h.D) * h.V * g, nz = h.Z + MathF.Cos(h.D) * h.V * g; if (MathF.Abs(nx) < 620 && MathF.Abs(nz) < 640 && !_s.Ground.Wet(nx, nz)) { h.X = nx; h.Z = nz; } else h.V = 0;
            int n = h.V > 4 ? Q.lgallop : h.V > .35f ? Q.lwalk : Q.graze; var an = h.U.An; if (n != h.N) { h.Old = h.N; h.OldF = h.Ph; h.N = n; h.Hold = 0; } h.Hold += g / .5f; ref readonly var K = ref an.By[n]; h.Ph = Fr(h.Ph + g * (K.V > 0 ? Cl(h.V / K.V, .5f, 1.4f) : 1) / K.T); float f = h.Ph * K.N; int fi = Math.Min((int)f, K.N - 1); _loose[q] = h;
            Mv m = default; m.X = h.X; m.Z = h.Z; m.D = h.D; m.S = h.S; m.Y = 0; m.Lean = Slope(h.X, h.Z, h.D, 1, ref m.Y, true); m.F0 = K.S + fi; m.F1 = K.S + (fi + 1) % K.N; m.Mix = f - fi; m.Tag = h.Tag; m.Spare = 0; m.Prev = m.F0; if (h.Old >= 0 && h.Hold < 1) { ref readonly var O = ref an.By[h.Old]; m.Prev = O.S + Math.Min(O.N - 1, (int)(h.OldF * O.N)); m.PrevW = 1 - Sm(h.Hold); } Put(h.U.V, 1.55f, ref m, false, -1, h.U);
        }
    }

    // ---- 倒下 ----
    void DeadPre(Uv u, int i, ref Mv m, ref Pick p, float age)
    {
        p.T = age; if (u.Big) { p.N = Q.die; return; } if (u.Cav) { if (m.Horse == 0 && m.State == 0 && m.Clip < 0) m.Horse = (byte)(Fr(m.Rnd * 37) < .5f ? 0 : 1); p.N = m.Horse == 1 ? Q.die : Q.dieR; return; }
        float q = Fr(m.Rnd * 23); int f = _B.Fall[i]; bool hard = _B.DeadBy[i] is Cause.Ball or Cause.Blast or Cause.Frag or Cause.Crash || Hyp(_B.Kx[i], _B.Kz[i]) > 3.5f; int n = hard && f == 1 && q < .8f ? Q.dieX : f == 1 ? q < .62f ? Q.dieB : Q.dieT : f == 0 ? q < .55f ? Q.dieF : Q.dieK : q < .6f ? Q.dieS : Q.dieK;
        if (!hard && n == Q.dieB && Fr(m.Rnd * 71) < .16f && age > 1.3f && age < 12 + m.Rnd * 30 && u.An.Has(Q.hurt)) { p.F = Fr((age - 1.3f) / u.An.By[Q.hurt].T); n = Q.hurt; } p.N = n; // 有的人仰面倒下以后还在地上挣扎
    }
    // 震晕者仍存活。旧式步兵压低身体，近现代步兵按姿态卧倒护头，绝不倒播死亡动作。
    bool Stunned(Uv u, int i, ref Mv m, ref Pick p)
    {
        float left = _B.Stun[i] - _now;
        if (left <= 0) { m.StunT = -99; return false; }
        if (m.StunT < 0) m.StunT = _now;
        float elapsed = _now - m.StunT;
        if (u.Ww && _B.Sta[i] == Pose.Prone && u.An.Has(Q.pduck))
        {
            // 已经趴着时不重复播放从站姿卧倒的前半段。
            float t = _now - _B.StT[i];
            if (_B.StP[i] != Pose.Prone && t >= 0 && u.An.Has(Q.down) && t + .09f < u.An.By[Q.down].T)
            {
                p.N = Q.down; p.T = t + .09f;
            }
            else p.N = Q.pduck;
            return true;
        }
        if (u.Ww && _B.Sta[i] == Pose.Crouch && u.An.Has(Q.cduck)) { p.N = Q.cduck; return true; }
        if (!u.An.Has(Q.duck)) return false;
        p.N = Q.duck;
        p.F = BracePhase(elapsed, left, u.An.By[Q.duck].T);
        return true;
    }

    // duck 自带前倾和复起。延长中间段，醒来之前才播放后半段。
    internal static float BracePhase(float elapsed, float left, float duration)
    {
        float hold = MathF.Max(0, elapsed + left - duration);
        float start = .28f * duration, end = .46f * duration;
        if (elapsed < start) return elapsed / duration;
        if (elapsed > end + hold) return 1 - left / duration;
        return .28f + .18f * (elapsed - start) / (end - start + hold);
    }

    // ---- 步态：各档相位一致，按真实速度走，落脚不打滑；换档留一点回差 ----
    int Gait(Uv u, int i, ref Mv m, float v, bool bear, Do st)
    {
        ref var b = ref _B.U[u.I]; int cur = m.Clip; bool rout = b.State == UState.Rout; if (u.Cls == Cls.Art) return rout ? Q.fleeN : u.Guns && st == Do.Push && u.An.Has(Q.gpush) ? Q.gpush : u.An.Has(Q.gwalk) ? Q.gwalk : Q.march; if (bear) return v > 2.55f + (cur == Q.bmarch ? .2f : 0) ? Q.brun : Q.bmarch; if (rout && v > 1.6f) return Fr(m.Rnd * 17) < .45f ? Q.fleeN : Q.flee;
        if ((st == Do.Charge || b.Charge && b.Run && v > 2.4f) && !(u.Pike && Row(u, i) > 3)) return Q.charge; if (v > 2.8f + (cur == Q.jog ? .15f : 0) - (cur == Q.run ? .15f : 0)) return Q.run; if (v > 2.12f + (cur == Q.march ? .12f : 0) - (cur == Q.jog ? .12f : 0)) return Q.jog; return v > 1.2f + (cur == Q.step ? .1f : 0) - (cur == Q.march ? .1f : 0) ? Q.march : Q.step;
    }
    static int HGait(float v, bool charge, int cur)
    {
        if (v > 7.4f + (cur == Q.canter ? .3f : 0) - (cur == Q.gallop || cur == Q.charge ? .3f : 0)) return charge ? Q.charge : Q.gallop; if (v > 4.7f + (cur == Q.trot ? .25f : 0) - (cur == Q.canter ? .25f : 0)) return charge ? Q.charge : Q.canter; return v > 2.3f + (cur == Q.walk ? .2f : 0) - (cur == Q.trot ? .2f : 0) ? Q.trot : Q.walk;
    }

    // 一刻以内的状态：快照 B 比画面早到，还没开始的动作先按 A 演
    Do State(int i, out float t0) { t0 = _B.T0[i]; if (t0 > _now + .001f) { t0 = _A.T0[i]; return _A.St[i]; } return _B.St[i]; }

    // ---- 队列里的人和骑兵 ----
    void Man(Uv u, int i, ref Mv m, ref Pick p, bool bear, float lag)
    {
        ref var b = ref _B.U[u.I]; var S = State(i, out float t0); float age = MathF.Max(0, _now - t0), v = m.Sp, rn = m.Rnd; bool cav = u.Cav; p.T = age; var C = u.An; if (!cav && Stunned(u, i, ref m, ref p)) return;
        if (S == Do.Throw && C.Has(Q.throw_)) { p.N = Q.throw_; return; }
        // 不转身的挪步：看移动方向和脸朝的方向差多少
        int mo = 0; if (!cav && u.Cls != Cls.Art && v > .12f && v < 1.35f && b.State == UState.Ok) { float rel = Wrap(MathF.Atan2(m.Vx, m.Vz) - _B.Dir[i]); float ar = MathF.Abs(rel); mo = ar < .75f ? 0 : ar > 2.4f ? 5 : rel > 0 ? 3 : 4; }
        if (S == Do.Melee) { if (mo > 0 && !bear && m.Pend == 0 && _B.Sw[i] > .5f && _B.Sw[i] <= m.Sw + .3f) { m.Sw = _B.Sw[i]; Side(u, ref m, ref p, mo, v, 1); return; } Fight(u, i, ref m, ref p, cav, v); return; }
        if (mo > 0) { Side(u, ref m, ref p, mo, v, bear ? 2 : S is Do.Idle or Do.March ? 0 : 1); return; }
        if (cav && m.Ov == 3 && _now >= m.OvT && _now - m.OvT < 2 && C.Has(Q.rear)) { p.T = _now - m.OvT; p.N = Q.rear; return; }
        // 骑射：飞驰中拉弓放箭，目标在身后就回身射。放箭的一刻（第 2.3 秒）对准模拟，马腿接着原来的步点
        if (u.Ha && v > 3.6f && S is Do.Aim or Do.Fire && C.Has(Q.gshoot))
        {
            ref readonly var K = ref C.By[Q.gshoot]; float per = K.T / 6; bool on = m.Clip == Q.gshoot || m.Clip == Q.gshootB; float c = S == Do.Aim ? MathF.Max(.95f, 2.3f - MathF.Max(0, _B.Tm[i] + _B.T - _now)) : 2.3f + age;
            if (!on) { float d = Fr(m.Ph - c / per); if (d > .5f) d -= 1; m.Go = d * per; m.Back = (byte)(b.Tgt >= 0 && MathF.Abs(Wrap(MathF.Atan2(_B.U[b.Tgt].X - _B.X[i], _B.U[b.Tgt].Z - _B.Z[i]) - _B.Dir[i])) > 1.5f ? 1 : 0); }
            c = Cl(c + m.Go, 0, K.T - .02f); m.Ph = Fr(c / per); p.F = c / K.T; p.N = m.Back == 1 ? Q.gshootB : Q.gshoot; return;
        }
        if (v > .25f)
        {
            int n = cav ? HGait(v + lag, b.Charge && !u.Gen, m.Clip) : Gait(u, i, ref m, v, bear, S); if (!C.Has(n)) n = cav ? Q.walk : Q.march; ref readonly var K = ref C.By[n]; float q = m.Ph + _g * Cl((v + lag) / MathF.Max(.1f, K.V), .32f, 1.5f) / K.T;
            if ((n == Q.march || n == Q.step || n == Q.bmarch) && b.State == UState.Ok && b.Form != Form.Skirm && u.Cls == Cls.Inf) { float d = Fr(u.Vph + (rn - .5f) * (b.Form == Form.Line ? .26f : .34f) - q); if (d > .5f) d -= 1; q += d * MathF.Min(1, _g * 1.1f); } m.Ph = Fr(q); p.F = m.Ph; p.N = n; return;
        }
        if (cav)
        {
            if (u.Ha && !b.Engaged) { if (S == Do.Aim) { p.N = Q.aim; return; } if (S == Do.Fire) { p.N = Q.fire; return; } if (S == Do.Reload && C.Has(Q.reload)) { float T = C.By[Q.reload].T, q = _B.Tm[i] - (_B.T - _now), w = C.Name is "hjv" or "hgn" ? 0 : u.K.Reload * .86f - T; if (q > w && q - w < T) { p.T = q - w; p.N = Q.reload; return; } p.N = Q.idle; return; } }
            p.N = b.Engaged && u.Cls == Cls.Cav ? Q.guard : b.Still < 1.5f || rn < .7f || !C.Has(Q.idle2) ? Q.idle : Q.idle2; return;
        }
        float od = _now - m.OvT; if (u.Cls == Cls.Art) { p.N = C.Has(Q.gidle) ? Q.gidle : Q.idle; return; } if (bear) { p.N = Q.bidle; return; }
        if (m.Ov == 1 && od >= 0 && od < .85f && S != Do.Kneel) { p.T = od; p.N = Q.flinch; return; } if (m.Ov == 2 && od >= 0 && od < 1.35f && S is Do.Idle or Do.Ready) { p.T = od; p.N = Q.duck; return; }
        bool low = b.Form == Form.Skirm && rn < .6f || u.K.Fd > 2 && (S is Do.Aim or Do.Fire) && Row(u, i) == 0;
        switch (S)
        {
            case Do.Aim: p.N = low && C.Has(Q.aimK) ? Q.aimK : Q.aim; if (C.Has(p.N)) return; break;
            case Do.Fire: p.N = low && C.Has(Q.fireK) ? Q.fireK : Q.fire; if (C.Has(p.N)) return; break;
            case Do.Reload when C.Has(u.K.Bolt ? Q.span : Q.reload):
                {
                    float need = u.K.Reload * (.86f + .28f * rn) * (1 + .35f * b.Fat), w = _B.Tm[i] - (b.Engaged ? 0 : _B.T - _now), q = Cl(w / MathF.Max(.1f, need), 0, .998f); if (u.K.Bolt) { p.T = Span(q); p.N = Q.span; return; } float T = C.By[Q.reload].T; p.N = Q.reload;
                    if (C.Name is "rif" or "jav" or "slg") { if (w >= T) p.N = Q.ready; else p.T = MathF.Max(0, w); return; } if (C.Name == "bow") { if (q < .38f) p.N = Q.ready; else p.T = (q - .38f) / .62f * T; return; } p.T = q * T; return;
                }
            case Do.Ready or Do.Aim or Do.Fire or Do.Reload: p.N = u.Cheer && rn < .75f ? Q.cheer : Q.ready; return;
            case Do.Guard: p.N = u.Pike && b.Form != Form.Square && Row(u, i) > 3 ? Q.ready : Q.guard; return;
            case Do.Kneel: p.N = Q.kneel; return;
            case Do.Cheer: p.N = rn < .5f ? Q.cheer : Q.cheer2; return;
        }
        if (S is Do.Aim or Do.Fire or Do.Reload) { p.N = Q.ready; return; }
        if (u.Cheer && rn < .85f) { p.N = rn < .5f ? Q.cheer : Q.cheer2; return; } bool gar = b.Form == Form.Garrison || _B.In[i] >= 0; if (!gar && _dtS > 0 && (MathF.Abs(Wrap(_B.Dir[i] - _A.Dir[i])) / _dtS > .35f || v > .1f)) { p.N = Q.turn; return; }
        p.N = b.Still > 5 + rn * 2.5f && !gar ? Q.order : Q.idle;
    }

    // 上弩：俯身踩镫，来回绞几把，再搭箭
    static float Span(float x) => x < .10f ? x * 7 : x < .60f ? .7f + .95f * (.5f - .5f * MathF.Cos((x - .10f) / .50f * 2 * MathF.PI * 5)) : x < .70f ? .7f + 1.7f * Sm((x - .60f) / .10f) : x < .84f ? 2.4f + .6f * (x - .70f) / .14f : 3 + 1.2f * (x - .84f) / .16f;

    void Side(Uv u, ref Mv m, ref Pick p, int mo, float v, int k) { int n = (mo == 3 ? Q.sideL : mo == 4 ? Q.sideR : Q.back)[k]; if (!u.An.Has(n)) n = u.An.Has(Q.step) ? Q.step : Q.walk; ref readonly var K = ref u.An.By[n]; m.Ph = Fr(m.Ph + _g * Cl(v / MathF.Max(.1f, K.V), .32f, 2.2f) / K.T); p.F = m.Ph; p.N = n; }

    // 出手的时间：新的一击在快照里出现时记下。返回离上一击多久、离下一击还有多久
    void Blow(int i, ref Mv m, out float since, out float left)
    {
        float sw = _B.Sw[i]; if (_B.HitT[i] > m.HitT + .05f && _B.HitT[i] > _now - 1) { m.HitT = _B.HitT[i]; m.Pend = 1; } else if (sw > m.Sw + .3f && _B.T - m.HitT > .5f) { m.HitT = _B.T; m.Pend = 1; } m.Sw = sw; since = _now - m.HitT; left = sw + _B.T - _now; if (m.Pend == 1 && since > .62f) { m.Pend = 0; m.Blows++; }
    }
    // 对手正要打到我身上，我就招架
    bool Parrying(int i, ref Mv m) { int f = _B.Foe[i]; if (f >= 0 && f < _m.Length && _B.Alive[f] != 0 && _B.Foe[f] == i && _B.St[f] == Do.Melee && _B.Sw[f] + _B.T - _now < .26f && _B.Sw[i] > .5f && _now - m.ParT > .9f) m.ParT = _now; float p = _now - m.ParT; return p >= 0 && p < .7f; }

    // 白刃：出招提前量对准命中时刻
    void Fight(Uv u, int i, ref Mv m, ref Pick p, bool cav, float v)
    {
        Blow(i, ref m, out float a, out float w); float h = Fr(m.Rnd * 13.7f + m.Blows * .618f); int f = _B.Foe[i]; bool lf = cav && f >= 0 && f < _m.Length ? Wrap(MathF.Atan2(_B.X[f] - _B.X[i], _B.Z[f] - _B.Z[i]) - _B.Dir[i]) > 0 : h > .62f; var C = u.An;
        if (cav && v > 3.4f && C.Has(Q.gcutL)) { int g = lf ? Q.gcutL : Q.gcutR; ref readonly var K = ref C.By[g]; m.Ph = Fr(m.Ph + _g * Cl(v / K.V, .55f, 1.4f) / K.T); p.F = m.Ph; p.N = g; return; }
        bool nb = u.K.NoSq && u.K.Range > 0 && C.Name == "inf"; int n = cav ? h > .8f ? Q.stab : lf ? Q.cutL : Q.cutR : nb ? h < .22f ? Q.thrust : Q.butt : h < .52f ? Q.thrust : h < .82f ? Q.thrustH : Q.butt; float H = Q.Hit[n]; p.N = n;
        if (m.Pend == 1) { p.T = MathF.Max(0, H + a); return; } if (f >= 0 && w < H) { p.T = MathF.Max(0, H - w); return; } if (!cav && Parrying(i, ref m)) { p.T = _now - m.ParT; p.N = h < .5f ? Q.parry : Q.parryB; return; } p.N = Q.guard;
    }

    // ---- 战象与战车：象按快慢换步子，挑、踩、长鸣各有各的段落；车上放箭跟模拟里的出手时刻对齐 ----
    void BigMan(Uv u, int i, ref Mv m, ref Pick p)
    {
        ref var b = ref _B.U[u.I]; var S = State(i, out float t0); var C = u.An; int cur = m.Clip; bool mad = _B.Alive[i] == 2, turn = _dtS > 0 && MathF.Abs(Wrap(_B.Dir[i] - _A.Dir[i])) / _dtS > .08f; float v = MathF.Max(m.Sp, turn ? u.Ele ? .75f : .6f : 0);
        // 放箭一轮 4.5 秒，箭在第 2 秒离弦。上一次开火之后演完余下的动作，下一次快到时提前抽箭
        float c = -9; bool sh = false; if (b.CanFire && _B.ShotT[i] > -50) { c = _now - _B.ShotT[i]; float per = MathF.Max(4.5f, u.K.Reload); if (c > 2.5f) { c -= per; sh = c > -2 && c < .6f; } else sh = c >= -.1f; } void Shot(ref Mv m, ref Pick p, int n) { p.F = Fr(c / 4.5f + .4445f); m.Ph = p.F; p.N = n; }
        void Run(ref Mv m, ref Pick p, int n) { if (!C.Has(n)) n = C.Has(Q.canter) ? Q.canter : Q.walk; ref readonly var K = ref C.By[n]; m.Ph = Fr(m.Ph + _g * Cl(v / MathF.Max(.1f, K.V), .3f, 1.45f) / K.T); p.F = m.Ph; p.N = n; }
        if (u.Ele)
        {
            float hit = _now - _B.HitT[i]; int kind = (int)(Fr(MathF.Floor(_B.HitT[i] * 7) * .618f + m.Rnd) * 5); bool st = kind == 4; float lead = st ? .8f : .55f, T = st ? 1.95f : 1.65f; if (S == Do.Melee) { float w = _B.Sw[i] + _B.T - _now; if (hit >= -.1f && hit < T - lead) { p.T = lead + hit; p.N = st ? Q.stomp : kind % 2 == 0 ? Q.goreL : Q.goreR; return; } if (_B.HitT[i] < -50 && _now - t0 < 1.65f) { p.T = _now - t0; p.N = m.Rnd < .5f ? Q.goreL : Q.goreR; return; } }
            if (v < 1.3f && m.Ov == 4 && _now - m.OvT < 2.55f) { p.T = MathF.Max(0, _now - m.OvT); p.N = Q.trumpet; return; }
            if (v > .25f) { if (mad && v > 1.5f) { Run(ref m, ref p, Q.mad); return; } if (sh && !turn && v < 2.1f && C.Has(Q.wshoot)) { Shot(ref m, ref p, Q.wshoot); return; } Run(ref m, ref p, v > 3.7f + (cur == Q.trot ? .3f : 0) - (cur == Q.charge ? .3f : 0) ? Q.charge : v > 1.95f + (cur == Q.walk ? .2f : 0) - (cur == Q.trot ? .2f : 0) ? Q.trot : Q.walk); return; }
            if (sh && C.Has(Q.shoot)) { Shot(ref m, ref p, Q.shoot); return; } p.N = b.Engaged ? Q.guard : Fr(m.Rnd * 7.7f) < .55f || !C.Has(Q.idle2) ? Q.idle : Q.idle2; return;
        }
        if (v > .25f) { if (sh && !turn && C.Has(Q.gshoot)) { if (v > 4.3f + (cur == Q.wshoot ? .4f : 0) - (cur == Q.gshoot ? .4f : 0)) { Shot(ref m, ref p, Q.gshoot); return; } if (v > 1) { Shot(ref m, ref p, Q.wshoot); return; } } bool q = b.Charge || !C.Has(Q.gallop); Run(ref m, ref p, v > 7 + (cur == Q.canter ? .4f : 0) - (cur == Q.gallop || cur == Q.charge ? .4f : 0) ? q ? Q.charge : Q.gallop : v > 4.4f + (cur == Q.trot ? .3f : 0) - (cur == Q.canter ? .3f : 0) ? Q.canter : v > 2.3f + (cur == Q.walk ? .2f : 0) - (cur == Q.trot ? .2f : 0) ? Q.trot : Q.walk); return; }
        if (sh && C.Has(Q.shoot)) { Shot(ref m, ref p, Q.shoot); return; } p.N = b.Engaged ? Q.guard : Q.idle;
    }

    // ---- 把动作变成骨骼贴图的行号，并处理与上一段动作的过渡 ----
    void Play(AnimSet g, int i, ref Mv m, ref Pick p)
    {
        int n = p.N; if (!g.Has(n)) n = g.Has(Q.idle) ? Q.idle : g.Has(Q.walk) ? Q.walk : Q.die; ref readonly var K = ref g.By[n];
        if (m.Clip != n)
        {
            int o = m.Clip; float D = Q.Fade[n]; if (o < 0) m.CutT = -99; else { float e = _now - m.CutT; if (m.Pc == n && e < m.CutD) m.CutT = _now - D * (1 - e / m.CutD); else m.CutT = _now; m.Pc = (short)o; m.Old = m.F; m.CutD = n == Q.reload && o == Q.fireK ? .7f : D; } m.Clip = (short)n;
        }
        float f; if (K.Loop) { f = (p.F >= 0 ? MathF.Min(p.F, .99999f) : Fr(_now * (.92f + .16f * m.Rnd) / K.T + m.Rnd * 7.3f)) * K.N; } else f = Cl(p.F >= 0 ? p.F : p.T / K.T, 0, 1) * (K.N - 1); int a = Math.Min((int)f, K.N - 1); m.F0 = K.S + a; m.F1 = K.S + (K.Loop ? (a + 1) % K.N : Math.Min(a + 1, K.N - 1)); m.Mix = f - a; m.F = f;
        m.PrevNext = 0;
        float x = (_now - m.CutT) / m.CutD;
        if (x < 1 && x >= 0 && m.Pc >= 0)
        {
            ref readonly var O = ref g.By[m.Pc];
            float q = Q.Shoots[m.Pc] ? m.Old + (_now - m.CutT) / O.T * O.N : O.Loop && O.V > 0 && p.F >= 0 && K.V > 0 ? (Q.Shoots[n] ? Fr(p.F * 6) : p.F) * O.N : m.Old;
            int old = Math.Clamp((int)q, 0, O.N - 1);
            m.PrevW = 1 - Sm(x); m.Prev = O.S + old;
            // 步兵变速和起停时旧动作也要插帧。Cut 的负值存下一帧和权重，循环末尾接本段开头。
            if (g.Bones is 22 or 23 && (O.V > 0 || K.V > 0 || m.Pc == Q.turn || n == Q.turn))
            {
                int next = old + 1 < O.N ? old + 1 : O.Loop ? 0 : old;
                m.PrevNext = O.S + next + MathF.Min(.9997f, q - old); // 单精度加行号后不能进到下一行
            }
        }
        else { m.PrevW = 0; m.Prev = m.F0; }
    }
}
