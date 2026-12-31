using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 船上的人：各岗位几个人、炮手怎么分、累不累、怕不怕、降不降、修炮
public sealed partial class Gunnery
{
    static readonly float[] EngineMen = [0, 0, 0, .22f, .2f, .15f, .14f];                           // 按推进方式（Prop 的次序）：机舱、锅炉舱占船员几成
    // 满员时各岗位几个人。加起来正好是全船的人；不够分时炮手、帆缆手一起减，剩下的人都算损管和杂务
    void Posts0(SeaShip s)
    {
        var T = s.T; var f = s.PostFull; Array.Clear(f); int all = T.Crew; if (all <= 0) return; float area = 0; foreach (ref readonly var m in s.H.Masts.AsSpan()) area += m.Sail; int row = Math.Min(T.Rowers, all), left = all - row; int I(float x) => (int)(x + .5f);
        f[(int)Post.Oars] = row; Span<float> w = stackalloc float[(int)Post.Count]; w.Clear(); w[(int)Post.Marines] = T.Marines; w[(int)Post.Helm] = Math.Clamp(all * .012f, 1, 8); w[(int)Post.Command] = Math.Clamp(all * .03f, 1, 60); w[(int)Post.Guns] = s.Gun.GunNeed; w[(int)Post.Sail] = area / 24; w[(int)Post.Engine] = all * EngineMen[(int)T.Prop]; bool black = false; foreach (ref readonly var b in s.Gun.Bats.AsSpan()) black |= B.Db.Guns[b.Gun].Black; w[(int)Post.Magazine] = s.Gun.GunNeed * (black ? .12f : .18f); w[(int)Post.Air] = T.Carrier ? all * .35f : T.Air.Length > 0 ? all * .05f : 0; w[(int)Post.Repair] = all * .04f;
        float sum = 0; foreach (float x in w) sum += x; float k = sum > left ? left / sum : 1; int used = 0; for (int i = 0; i < w.Length; i++) { if (i == (int)Post.Oars || i == (int)Post.Repair) continue; int n = Math.Min(left - used, I(w[i] * k)); f[i] = n; used += n; } f[(int)Post.Repair] = left - used;
    }

    // 现在这些人站哪：舵和指挥先占满；押船的少，先顾开船；跳帮去了的先从陆战队里扣
    void Muster(SeaShip s, bool now)
    {
        var f = s.PostFull; var p = s.Posts; int hands = Math.Max(0, s.Hands), left = hands, sum = 0; Array.Clear(p); int Take(Post q, float k) { int n = Math.Min(left, (int)(f[(int)q] * k + .5f)); p[(int)q] = n; left -= n; return n; }
        Take(Post.Helm, 1); Take(Post.Command, hands < s.Men.All / 3 ? .4f : 1); bool prize = s.Own != s.Fac; if (prize) { Take(Post.Sail, 1); Take(Post.Engine, 1); Take(Post.Oars, 1); }
        for (int i = 0; i < p.Length; i++) if (p[i] == 0) sum += f[i]; if (sum > 0 && left > 0) { float k = MathF.Min(1, left / (float)sum), gone = prize ? 0 : s.Men.Away; for (int i = 0; i < p.Length; i++) { if (p[i] != 0 || f[i] == 0) continue; float want = f[i] * k; if (i == (int)Post.Marines) want = MathF.Max(0, want - gone * .5f); int n = Math.Min(left, (int)want); p[i] = n; left -= n; } } p[(int)Post.Repair] += left;
    }

    // 炮手分到各座炮：正在打的那一舷先配满，剩下的去另一舷。两舷同时打就两边都只有半数
    void Serve(SeaShip s, bool all)
    {
        var g = s.Gun; int have = s.Posts[(int)Post.Guns]; if (s.PostFull[(int)Post.Guns] == 0) return; var ms = s.Mounts; bool hl = B.Tick - g.HotL < 1500, hr = B.Tick - g.HotR < 1500; foreach (ref readonly var b in g.Bats.AsSpan()) if (b.Tgt >= 0 && b.Side != 0) { if (b.Side > 0) hl = true; else hr = true; } if (!hl && !hr) hl = hr = true;
        float scale = g.GunNeed / (float)s.PostFull[(int)Post.Guns], men = have * scale; int n1 = 0, n2 = 0; for (int i = 0; i < ms.Length; i++) { ref readonly var d = ref s.H.Mounts[i]; if (d.Gun < 0 || ms[i].S is MState.Out or MState.Gone or MState.Flooded) continue; if (First(d)) n1 += ms[i].Full; else n2 += ms[i].Full; }            // 编制定不满时，一个人顶几个位置，满员那一刻就算配齐
        float a = n1 > 0 ? MathF.Min(1, men / n1) : 0, c = n2 > 0 ? M0.Clamp01((men - n1) / n2) : 0; for (int i = 0; i < ms.Length; i++) { ref readonly var d = ref s.H.Mounts[i]; if (d.Gun < 0) continue; ref var m = ref ms[i]; m.Crew = m.S is MState.Out or MState.Gone or MState.Flooded ? (short)0 : (short)(m.Full * (First(d) ? a : c) + .5f); }
        bool First(in MountDef d) => d.K != MountK.Port || (d.Side > 0 ? hl : hr);
    }

    void Men(SeaShip s, SeaOut o)
    {
        if (!s.Alive) return; bool sec = B.Due(s.Id, 10); if (!sec) return; var g = s.Gun; ref var c = ref s.Men; int post = 0; foreach (int n in s.Posts) post += n; if (B.Due(s.Id, 50) || post > s.Hands) Muster(s, false); Serve(s, false);
        // 累：炮手连着打八十分钟才累透；桨手全速划二十五分钟就不行了。歇着慢慢缓过来
        float oar = s.T.Rowers > 0 ? (s.Way.OarL + s.Way.OarR) * .5f * MathF.Pow(M0.Clamp01(MathF.Abs(s.Way.V) / MathF.Max(1, s.T.KtOar * SeaC.Knot)), 3) : 0, load = MathF.Max(g.Work / 4800, oar / 1500); if (B.Tick - c.FightAt < 30) load += 1f / 1800; c.Tired = Math.Clamp(c.Tired + load - (load < 1e-4f ? 1f / 3600 : 0), 0, 1);
        // 卡住的炮：清膛、换零件、接电、把座圈切开。越重越难修：小炮两分钟，七吨的六寸炮一刻钟，百吨一管的大炮塔平均一个半小时（估：没查到成套的史料）
        var ms = s.Mounts; if (s.Fights) { float fix = M0.Clamp01(2f * s.Hands / Math.Max(1, c.All)) * s.K.N.Repair; int once = 0; for (int i = 0; i < ms.Length && once < 3; i++) { ref var m = ref ms[i]; if (m.S != MState.Jam || s.H.Mounts[i].Gun < 0) continue; once++; float tons = B.Db.Guns[s.H.Mounts[i].Gun].Mass * .001f; if (B.Rng(s.Id * 256 + i, Use.SeaJam, 5000).P(fix / MathF.Max(120, 240 * MathF.Pow(tons, .7f)))) { m.S = MState.Ok; m.Load = 0; m.Hurt = MathF.Min(m.Hurt, .3f); g.Due[i] = -1; } } }
        g.Shook *= .9976f; int down = c.Hurt + c.Dead; if (down > g.Down0) { g.Shook = MathF.Min(1.2f, g.Shook + .6f * (down - g.Down0) / Math.Max(1, c.All)); g.Down0 = down; } int lost = 0; for (int i = 0; i < s.Masts.Length; i++) lost += s.Masts[i].Down; if (lost > g.LostMasts) { g.Shook += .05f * (lost - g.LostMasts); g.LostMasts = lost; } c.Shock = M0.Clamp01(g.Shook); if (!B.Due(s.Id, 20)) return;
        float will = MathF.Max(.2f, s.K.N.Will * s.K.N.Heart); c.Stress = Strain(s); c.Heart = M0.Clamp01(1 - c.Stress / (1.25f * will));
    }

    // 压力：死伤、断桅停车、炮哑了、起火、进水、船身毁坏、被围、受惊
    float Strain(SeaShip s)
    {
        ref readonly var c = ref s.Men; var g = s.Gun; bool rows = s.T.Rowers > 0, iron = s.T.Hull is Hull0.Iron or Hull0.Steel, own = s.Own == s.Fac; float n = own ? (c.Fit + c.Away) / (float)Math.Max(1, c.All) : 1, m = 0, men = rows ? (1 - n) + .08f * (2 - s.W.OarL - s.W.OarR) : 2.15f * (1 - n); if (s.Masts.Length > 0 && s.T.Prop is Prop.Sail or Prop.OarSail) { foreach (ref readonly var q in s.Masts.AsSpan()) m += q.Down == 2 ? 1 : q.Down == 1 ? .4f : 0; m /= s.Masts.Length; } if (s.T.Prop >= Prop.Steam) m = .33f * (1 - M0.Clamp01(s.W.Engine * 4)); if (rows) men *= 1.6f;
        return men + (rows ? .2f : .46f) * m + (g.Armed ? .36f * (1 - Power(s)) : 0) + (iron ? .7f : .3f) * MathF.Min(1, s.W.Fire) + g.Iso + .35f * M0.Clamp01(s.F.Flood / MathF.Max(1, .25f * s.Mass0)) + MathF.Min(.35f, g.Shook) + .15f * (1 - B.Sys.Harm.Condition(s).Hull) + (rows ? 0 : .5f * MathF.Abs(s.F.List));
    }

    // 逐个做：四周的敌我多少，顶不住了就降旗
    void Feel()
    {
        Span<int> id = stackalloc int[SeaC.MaxShips]; foreach (var s in B.Ships)
        {
            if (!s.Fights) continue; var g = s.Gun; float E = 0, F = 0, near = s.K.Crowd, all = near * 1.24f; int foe = -1; float bd = MathF.Max(1200, s.K.EffRange * 1.5f); float look = MathF.Max(all, bd); int n = B.Near(s.P.X, s.P.Z, look, id); for (int k = 0; k < n; k++) { var q = B.Ships[id[k]]; if (q == s || !q.Fights || q.Under && B.Foe(s, q)) continue; float d = s.To(q), w = MathF.Min(3, q.Cost / MathF.Max(1, s.Cost)); if (B.Foe(s, q)) { if (d < near && (B.Tick - q.FiredAt < 2400 || d < 60)) E += w; if (d < bd) { bd = d; foe = q.Id; } } else if (d < all) F += w; }
            g.Iso = Math.Clamp(.16f * (E - .7f * F), 0, .42f); if (foe < 0 || s.K.Scuttles || s.T.FireShip) continue; float x = s.Men.Stress - s.K.N.Will * s.K.N.Heart * MathF.Sqrt(MathF.Max(.3f, s.K.Skill / MathF.Max(.1f, s.K.N.Skill))) * (.94f + .12f * new Rand(B.Seed, 0, s.Id, Use.SeaMorale).F()); if (x <= 0) continue; int lost = Broken(s); if (lost < 1 + (s.T.Hull == Hull0.Steel ? 1 : 0)) continue;
            if (!B.Rng(s.Id, Use.SeaMorale).P(MathF.Min(.5f, .02f * s.K.N.Yield * (.4f + x * 2) * (.5f + .3f * lost)))) continue; Strike(s, foe);
        }
    }
    // 还手的本事丢了几样：炮、走不动、进水、火、人
    int Broken(SeaShip s)
    {
        int k = 0; if (Power(s) < .3f) k++; float down = 0; foreach (ref readonly var m in s.Masts.AsSpan()) down += m.Down == 2 ? 1 : m.Down == 1 ? .4f : 0; bool sail = s.T.Prop is Prop.Sail; if (sail ? s.Masts.Length > 0 && down >= MathF.Min(2, s.Masts.Length * .6f) || s.W.SailK < .1f : s.T.Rowers > 0 ? s.W.OarL + s.W.OarR < .5f : s.W.Engine < .12f) k++; if (s.F.Flood > .12f * s.Mass0 || MathF.Abs(s.F.List) > .2f || s.F.Free < .3f * s.H.Fb) k++; if (s.W.Fire > .5f) k++; if (s.Hands < .6f * s.Men.All) k++; return k;
    }
    void Strike(SeaShip s, int to)
    {
        s.S = SState.Struck; s.Gun.StruckAt = B.Tick; s.Gun.TakeBy = -1; B.Leave(s); B.Say(EvT.Strike, s.A.O, s.Id, to, fac: s.Own); foreach (ref var b in s.Gun.Bats.AsSpan()) { b.Tgt = -1; b.Good = false; } Span<int> id = stackalloc int[64]; int n = B.Near(s.P.X, s.P.Z, 900, id); for (int k = 0; k < n; k++) { var q = B.Ships[id[k]]; if (q != s && q.Fights && !B.Foe(s, q)) q.Gun.Shook += .05f; }
    }
}
