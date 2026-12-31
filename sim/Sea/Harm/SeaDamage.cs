using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 船的损伤。没有血条：一条船坏成什么样，就是哪些舱进了多少水、烧成什么样、哪些炮、机器、舵、桅、零件坏了、死伤几个人、骨架断了几成。
// 这个文件：爆炸（空中的、水下的）怎么分到附近的船上、船况怎么算。别的几个文件：SeaSettle 一步里挨的伤害、SeaWater 进水和稳性、SeaBlaze 火和弹药库、SeaMend 抢修和各部分还剩几成
public sealed partial class SeaDamage : SeaHarm
{
    // 主线程那一份先留够地方：一枚大炸弹一下子写出上百条，打起来再长大就要分配内存
    readonly BurstDef _mag = new() { Key = "mag", FragEff = .6f, Set = 2, Fire = .8f };                                                                // 弹药库炸开的爆炸表：只在逐个段里用，用一次填一次
    public override void Start() { B.Par(B.Ships.Length, i => SeaStab.Of(B.Ships[i].H)); if (B.Main.Harm.A.Length < 1024) Array.Resize(ref B.Main.Harm.A, 1024); if (B.Main.Ev.A.Length < 512) Array.Resize(ref B.Main.Ev.A, 512); }
    public override void Begin()
    {
        foreach (var s in B.Ships)
        {
            var d = s.Dmg; if (d.SunkBy >= 0) { var k = B.Ships[d.SunkBy]; if (B.Foe(k, s)) k.Tally.Sunk++; d.SunkBy = -1; } if (d.Owed) { d.Owed = false; for (int i = 0; i < d.ById.Length; i++) { if (d.ById[i] >= 0) { var k = B.Ships[d.ById[i]]; if (B.Foe(k, s)) k.Tally.Killed += d.ByN[i]; } d.ById[i] = -1; d.ByN[i] = 0; } } if (d.BlastKg <= 0) continue; float kg = d.BlastKg; d.BlastKg = 0; var w = _mag; w.W = kg; w.NFrag = MathF.Min(20000, 60 * MathF.Pow(kg, .5f)); // 弹药库炸了，旁边的船也遭殃
            Spread(d.BlastAt, w, d.BlastBy, d.BlastFac, Weap.Magazine, B.Main, s.Id); Shake(d.BlastAt - new Vector3(0, 3, 0), kg * .3f, d.BlastBy, d.BlastFac, Weap.Magazine, B.Main, s.Id);
        }
    }

    // ---- 几个公用的数 ----
    // 冲击波在封闭舱室里撑起来的压强（巴）：Weibull 1968 的式子，w 千克 TNT 在 v 立方米里
    public static float Room(float w, float v) => 22.5f * MathF.Pow(MathF.Max(1e-6f, w) / MathF.Max(5, v), .72f);
    // 水下爆炸的“冲击因数”（磅、英尺制）：.1 以下没事，.2 机器出毛病，.5 以上船多半没救
    public static float Shock(float w, float r) => .4526f * MathF.Sqrt(w) / MathF.Max(.5f, r);
    // 贴着船壳炸开的口子半径（米）。凯尔的式子 R ∝ √(药量/板厚)，肋骨桁材摊进板厚里；系数按二战鱼雷的破口核对（北卡罗来纳号 5.5×9.8 米，驱逐舰、巡洋舰十来米宽）。木板按三十分之一的钢板算
    public static float Tear(float w, float thick, bool wood) => .055f * MathF.Sqrt(MathF.Max(0, w) / MathF.Max(.008f, wood ? thick * .03f : thick * 2));
    static float Box(in PartDef q, Vector3 p) { var g = Vector3.Max(Vector3.Abs(p - q.C) - q.Half, default); return g.Length(); }
    // 最近的舱
    public static int Near(HullDef H, Vector3 p) { int best = 0; float bd = 1e18f; for (int i = 0; i < H.Comps.Length; i++) { ref readonly var c = ref H.Comps[i]; float x = MathF.Max(0, MathF.Max(c.X0 - p.X, p.X - c.X1)), y = MathF.Max(0, MathF.Max(c.Y0 - p.Y, p.Y - c.Y1)), z = MathF.Max(0, MathF.Max(c.Z0 - p.Z, p.Z - c.Z1)), d = x * x + y * y + z * z; if (d < bd) { bd = d; best = i; } } return best; }
    static int Comp(SeaShip s, int c, Vector3 p) => (uint)c < s.CN ? c : Near(s.H, p);
    // 这一点上船壳有多厚（毫米，折成均质钢；木船是木头的厚度）
    float ShellMm(SeaShip s, Vector3 p, bool deck)
    {
        var H = s.H;
        if (deck && H.Fly != null && p.Y >= H.Fly.Y - .85f)
        {
            var f = SeaHulls.FlightPlate(H, p, true);
            return f.Mm * (f.Steel < 0 ? 1 : B.Db.Steels[f.Steel].S);
        }
        // 和 Plank 一样按位置选择外板。厚度表已包含这一带的外板，不再叠加一次全舰默认厚度。
        float skin = H.Skin * (deck && !s.Dmg.Wood ? 800 : 1000);
        foreach (ref readonly var q in H.Plates.AsSpan())
        {
            if (p.Z < q.Z0 || p.Z > q.Z1) continue;
            if (deck ? q.Place != ArmourAt.Deck || q.Y1 < H.DeckY(p.Z) - 1.3f
                     : q.Place is not (ArmourAt.Side or ArmourAt.Upper or ArmourAt.Steering) || p.Y < q.Y0 || p.Y > q.Y1) continue;
            if (!s.Dmg.Wood && !deck && q.Mm + q.Back < skin) continue;
            var mat = q.Steel < 0 ? null : B.Db.Steels[q.Steel];
            if (mat?.Wood == true) return q.Mm;
            float mm = q.Mm * (mat?.S ?? 1) + q.Back * .03f;
            return s.Dmg.Wood ? mm / .03f : mm;
        }
        return skin;
    }

    // 离船壳最近的一点（船坐标）。y 最低到龙骨，最高到上甲板
    static Vector3 Touch(HullDef H, Vector3 l, float top) { float z = Math.Clamp(l.Z, -H.L * .5f, H.L * .5f), y = Math.Clamp(l.Y, -H.Dr, top), hx = H.HalfAt(z, y); return new Vector3(Math.Clamp(l.X, -hx, hx), y, z); }

    // ---- 空中、水面、甲板上炸开：冲击波、破片、火分给附近的船 ----
    public override void Burst(Vector3 p, BurstDef w, int by, byte fac, Weap arm, SeaOut o) => Spread(p, w, by, fac, arm, o, -1);
    internal void Spread(Vector3 p, BurstDef w, int by, byte fac, Weap arm, SeaOut o, int skip, float scale = 1)
    {
        if (w == null || scale <= 0) return;
        float charge = w.W * scale;
        float cb = MathF.Cbrt(MathF.Max(.001f, charge)), frag = w.NFrag * scale * (w.FragEff > 0 ? w.FragEff : .3f), far = MathF.Max(frag > 0 ? 90 : 15, 14 * cb), sea = B.WaterY(p.X, p.Z); Span<int> id = stackalloc int[200]; int n = B.Near(p.X, p.Z, B.RadMax + far, id);
        for (int k = 0; k < n; k++)
        {
            var s = B.Ships[id[k]]; if (s.Id == skip || !s.Here || s.Sub.Depth > 3) continue; var H = s.H; var l = s.A.Local(p); var q = Touch(H, l, H.Fb); bool flight = FlightTouch(s, l, ref q); float r = Vector3.Distance(l, q); if (r > far) continue; bool deck = l.Y > H.Fb - .2f;
            if (charge > .02f && r < (s.Dmg.Shell != null ? 3 * cb : 1.45f * cb + .3f)) { ref var h = ref o.Hurt(s.Id, HarmK.Blast, arm, by, fac, charge); h.P = q; h.V = l - q; h.Comp = (short)Near(H, q); h.Flag = flight ? (byte)(HarmF.Outside | HarmF.Flight) : HarmF.Outside; h.D = deck || flight ? 1 : 0; h.C = r; }
            if (charge > .05f) for (int i = 0; i < H.Parts.Length; i++) { if (s.Parts[i].Down == 2) continue;
                ref readonly var part = ref H.Parts[i];
                float g = Box(part, l);
                if (g > 10 * cb) continue;
                // 远处的弱冲击不撕裂结构。以部件到爆心的最近距离计算，压力越低，能传给它的功越少。
                float coupling = Terminal.Ramp(Terminal.Kpa(charge, MathF.Max(.4f, g)), 35, 300);
                float kg = charge * MathF.Min(1, .5f * cb * cb / MathF.Max(.3f, g * g)) * coupling;
                if (kg < .03f) continue;
                ref var h = ref o.Hurt(s.Id, HarmK.Part, arm, by, fac, 0, kg); h.Idx = (short)i; h.P = l; h.Flag = HarmF.Outside; }
            if (charge > .05f || frag > 0) for (int i = 0; i < H.Mounts.Length; i++) { ref readonly var m = ref H.Mounts[i]; if (m.Mate < 0 || m.K is MountK.Port or MountK.Casemate or MountK.Vls || s.Mounts[i].S >= MState.Out) continue; float g = Vector3.Distance(m.P, l); if (g > 5 * cb + (frag > 0 ? 6 : 0)) continue; float bits = frag / (4 * C.PI * MathF.Max(1, g * g)); if (bits < .04f && Terminal.Kpa(charge, MathF.Max(.4f, g)) < 160) continue; ref var h = ref o.Hurt(s.Id, HarmK.Mount, arm, by, fac, 0, charge, MathF.Max(.4f, g)); h.Idx = (short)i; h.P = m.P; h.Flag = HarmF.Outside; h.D = bits; }
            if (frag > 0) { float see = MathF.Min(.45f, H.L * (H.Fb + 2) / (4 * C.PI * MathF.Max(4, r * r))); var t = Terminal.Frag(w.Set, charge < .06f && w.Set == 0, MathF.Max(1, r), .45f); if (t.E > 30) { ref var h = ref o.Hurt(s.Id, HarmK.Frag, arm, by, fac, t.E, frag * see); h.P = q; h.Flag = HarmF.Outside; h.D = t.Dc; h.C = r; } }
            if (w.Fire > 0 && r < (w.Fire > 1 ? MathF.Sqrt(w.Fire) + 1 : 1.5f + 1.5f * cb)) { ref var h = ref o.Hurt(s.Id, HarmK.Heat, arm, by, fac, scale * (w.Fire > 1 ? w.Fire * 1.2e5f : w.Fire * (3e4f + 2e4f * MathF.Min(50, charge)))); h.P = q; }
        }
        if (charge > 4 && p.Y - sea < .6f * cb && B.Map.Depth(p.X, p.Z) > 1) Shake(new Vector3(p.X, sea - .4f * cb, p.Z), charge * .4f, by, fac, arm, o, skip);
    }

    // ---- 水下炸开 ----
    public override void Under(Vector3 p, float kg, int by, byte fac, Weap arm, SeaOut o) => Shake(p, kg, by, fac, arm, o, -1);
    void Shake(Vector3 p, float kg, int by, byte fac, Weap arm, SeaOut o, int skip)
    {
        if (kg <= .05f) return; float far = MathF.Min(200, 9 * MathF.Sqrt(kg) + 2); Span<int> id = stackalloc int[200]; int n = B.Near(p.X, p.Z, B.RadMax + far, id); for (int k = 0; k < n; k++)
        {
            var s = B.Ships[id[k]]; if (s.Id == skip || !s.Here) continue; var H = s.H; var l = s.A.Local(p); var q = Touch(H, l, s.Sub.Depth > 1 ? H.Fb : MathF.Max(-H.Dr + .1f, s.F.Draft - H.Dr)); float r = Vector3.Distance(l, q); if (Shock(kg, r) < .05f) continue; bool under = l.Y < -H.Dr - .1f && MathF.Abs(l.X) < H.HalfAt(q.Z, -H.Dr * .3f);
            ref var h = ref o.Hurt(s.Id, HarmK.Water, arm, by, fac, kg, r, under ? -H.Dr - l.Y : -MathF.Max(.01f, MathF.Abs(l.X - q.X))); h.P = q; h.V = l - q; h.Comp = (short)Near(H, q * .98f);
        }
    }

    // ---- 船况 ----
    public override Cond Condition(SeaShip s)
    {
        var d = s.Dmg; var st = SeaStab.Of(s.H); float hurt = 0, vol = 0; var cs = s.Comps; for (int i = 0; i < cs.Length; i++) { hurt += cs[i].Hurt * s.H.Comps[i].Vol; vol += s.H.Comps[i].Vol; } float cut = d.Shell != null ? 1 - d.Shell.Worst : 0; foreach (float q in d.Cut) cut = MathF.Max(cut, q);
        var c = new Cond { Hull = Math.Clamp(1 - .8f * hurt / MathF.Max(1, vol) - .5f * cut * cut, 0, 1) * (1 - Math.Clamp(s.F.Sink, 0, 1)), Fire = Math.Clamp(s.W.Fire, 0, 1), Guns = Math.Clamp(B.Sys.Guns.Power(s), 0, 1), Crew = Math.Clamp(s.Hands / (float)Math.Max(1, s.Men.All), 0, 1), Command = Math.Clamp(s.W.Command, 0, 1) };
        float spare = MathF.Max(1, st.Vmax * SeaC.Water - s.Mass0); c.Flood = Math.Clamp(MathF.Max(s.F.Flood / (s.T.Sub ? spare : spare * .8f), MathF.Max(MathF.Abs(s.F.List) / .7f, MathF.Abs(s.F.Trim) * s.H.L * .5f / MathF.Max(1, s.H.Fb) * .6f)), 0, 1);
        c.Move = s.T.Prop switch { Prop.Sail => s.W.SailK, Prop.Oar => (s.W.OarL + s.W.OarR) * .5f, Prop.OarSail => MathF.Max((s.W.OarL + s.W.OarR) * .5f, .7f * s.W.SailK), _ => s.W.Engine } * (.6f + .4f * s.W.Rudder); c.Move = Math.Clamp(c.Move, 0, 1);
        c.All = !s.Fights ? 0 : Math.Clamp((.42f * c.Guns + .2f * c.Move + .28f * MathF.Min(1, c.Crew * 1.15f) + .1f * c.Command) * (1 - c.Flood * MathF.Sqrt(c.Flood)) * (1 - .6f * c.Fire) * (.4f + .6f * c.Hull), 0, 1); return c;
    }

    // ---- 沉 ----
    // 从这一刻起救不回来了：船开始往下沉。人怎么离船归船员那一组
    void Sink(SeaShip s, Fate why, SeaOut o)
    {
        if (s.S is SState.Sinking or SState.Sunk or SState.Fled) return; if (s.F.Why == Fate.None || s.F.Why != Fate.Scuttle) s.F.Why = why; s.F.SinkAt = B.Tick; s.S = SState.Sinking; B.Leave(s); s.Dmg.Live = true; if ((uint)s.Tally.ByShip < B.Ships.Length && s.Tally.By != Weap.None && s.Tally.ByShip != s.Id) s.Dmg.SunkBy = s.Tally.ByShip;
        ref var e = ref o.Say(EvT.Sinking, s.A.O, s.Id, s.Tally.By == Weap.None ? -1 : s.Tally.ByShip, (int)s.F.Why); e.Fac = s.Own;
    }
    // 断成两截。z 是船长几成（−1 船尾 1 船头）
    void Snap(SeaShip s, float z, Fate why, SeaOut o)
    {
        z = Math.Clamp(z, -.92f, .92f); if (s.Dmg.Shell is { } w) { if (w.Breaks >= 3 || !w.Free(z)) return; w.At[w.Breaks++] = z; w.Worst = MathF.Min(w.Worst, .25f); if (s.F.Broken) { o.Say(EvT.Split, s.World(new Vector3(0, 0, z * s.H.L * .5f)), s.Id, w.Breaks, -1, z).Fac = s.Own; return; } } if (s.F.Broken) return; s.F.Broken = true; s.F.Break = z; float at = z * s.H.L * .5f; int n = 0; for (int i = 0; i < s.CN; i++) { ref readonly var c = ref s.H.Comps[i]; if (at < c.Z0 - s.H.L * .02f || at > c.Z1 + s.H.L * .02f) continue; n++; s.Dmg.Fore[i] += 20; if (s.Dmg.Mid[i] >= 0) s.Dmg.Mid[i] += 20; s.Comps[i].Hurt = 1; float mid = -s.H.Dr * .5f; Leak(s, i, new Vector3(0, mid, at), MathF.Min(120, s.H.B * s.H.Dep * .5f) / MathF.Max(1, s.H.Comps.Length > 20 ? 4 : 1), 1, true); }
        o.Say(EvT.Breakup, s.World(new Vector3(0, 0, at)), s.Id, s.Tally.By == Weap.None ? -1 : s.Tally.ByShip, -1, z); Sink(s, why, o);
    }

    // 多了一处破口。同一个舱里挨得近的并在一起，四格都占满了就并进最近的
    public static void Leak(SeaShip s, int c, Vector3 p, float area, float n = 1, bool big = false)
    {
        if (area <= 1e-5f || (uint)c >= s.CN || p.Y > s.H.Fb + .5f) return; var d = s.Dmg; d.Live = true; int at = -1, free = -1; float bd = 1e9f; for (int k = 0; k < SeaDmg.PerComp; k++) { ref var q = ref d.L[c * SeaDmg.PerComp + k]; if (q.A <= 0) { if (free < 0) free = k; continue; } float g = MathF.Abs(q.Y - p.Y) * 2 + (q.X * p.X < 0 ? 4 : 0) + MathF.Abs(q.Z - p.Z) * .1f + (q.Big != big ? 6 : 0); if (g < bd) { bd = g; at = k; } }
        if (free >= 0 && (at < 0 || bd > .8f)) { d.L[c * SeaDmg.PerComp + free] = new SeaDmg.Leak { A = area, N = n, X = p.X, Y = p.Y, Z = p.Z, Big = big }; return; } ref var o = ref d.L[c * SeaDmg.PerComp + at]; float w = area / (o.A + area); o.X += (p.X - o.X) * w; o.Y += (p.Y - o.Y) * w; o.Z += (p.Z - o.Z) * w; o.A += area; o.N += n; o.Big |= big;
    }
}
