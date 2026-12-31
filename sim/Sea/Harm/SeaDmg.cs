using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 一条船坏在哪里的细账。大家看得到的在 Float Works Comp MastS PartS 里，这里是算它们要用、别人不用管的
public sealed class SeaDmg
{
    public readonly FlightDamage Flight;
    // 露天钢甲板的破口与舷侧分开，避免把高处爆破面积并入水线上的小孔。
    public struct Breach { public Vector3 P; public float Radius; public int Comp; }
    public readonly Breach[] Roof;
    public int RoofN;
    public bool Missing(Vector3 p)
    {
        for (int i = 0; i < RoofN; i++)
        {
            ref readonly var h = ref Roof[i];
            float dx = p.X - h.P.X, dz = p.Z - h.P.Z;
            if (MathF.Abs(p.Y - h.P.Y) < .82f && dx * dx + dz * dz < h.Radius * h.Radius) return true;
        }
        return false;
    }
    // 保存舷侧和船底已彻底打通的孔。它和正在进水的有效面积分开，堵漏不会把装甲和骨架修好。
    // 只追踪足够大的独立破口，满时保留大的。逐发查询不分配内存。
    public readonly Breach[] Skin = new Breach[48];
    public int SkinN;
    public bool ClearPath(Vector3 p, float radius)
    {
        for (int i = 0; i < SkinN; i++)
        {
            ref readonly var b = ref Skin[i];
            float margin = b.Radius - radius;
            if (margin >= 0 && Vector3.DistanceSquared(p, b.P) <= margin * margin) return true;
        }
        return false;
    }
    public float OpenSkin(Vector3 p, float area, int comp)
    {
        if (area < .002f) return area;
        float r = MathF.Sqrt(area / MathF.PI);
        int slot = SkinN, least = 0;
        float old = 0;
        for (int i = 0; i < SkinN; i++)
        {
            ref readonly var b = ref Skin[i];
            if (b.Radius < Skin[least].Radius) least = i;
            float d = Vector3.Distance(p, b.P);
            if (d + r <= b.Radius) return 0;
            if (d + b.Radius <= r) { slot = i; old = MathF.PI * b.Radius * b.Radius; break; }
        }
        if (slot == Skin.Length)
        {
            if (Skin[least].Radius >= r) return area;
            slot = least;
        }
        else if (slot == SkinN) SkinN++;
        Skin[slot] = new Breach { P = p, Radius = r, Comp = comp };
        return MathF.Max(0, area - old);
    }
    public struct Leak { public float A, N, X, Y, Z; public bool Big; }                           // 一处破口（挨得近的几个洞并在一起）：共几平方米、几个洞、在哪；Big 几平方米的大口子，木塞堵不上
    public const int PerComp = 4, Bins = 21;
    public readonly Leak[] L; public readonly float[] Fore, Up, Side, Valve, Fuel, Flam, Share, Hot, In1, Hatch, Port; public readonly bool[] Said, Lit; // 按舱：和前舱、上舱、旁舱之间开着几平方米；海底门开着几平方米；还剩几成烧的；多容易烧；船上的人几成在这里；弹药库烤热了几成（−1 已经炸了）；上一轮每秒进几吨；甲板上的舱口、每舷的炮门几平方米；报没报过进水、起火
    public readonly float[] Cut = new float[Bins];                                                // 船身从尾到头二十一段，每段的骨架断了几成
    public readonly Planking Shell;                                                                 // 木船、苇船的船板和肋骨各坏成什么样；铁船、钢船是 null，用上面的 Cut
    public readonly bool Wood, Open; public readonly float Open0, PortY, BurnT, Spare;            // 木船；敞口的小船；船上的人几成在露天甲板；最低的炮门离水多高（没有是 99）；一个舱烧光要几秒；各舱一共装得下几吨水
    public readonly float[] Mid, Lop;                                                            // 宽舱中间的纵隔壁上开着几平方米（没有隔壁是 −1）；左半边比右半边多几吨水
    public readonly bool Afloat;                                                                 // 木头比铁和压舱石多：灌满了也只是没到甲板，沉不下去
    public bool Live, LitTop, Told, Blown; public float Top, TopFuel = 1, Shut, Steer = 1, Screw = 1, Flue = 1, Elec = 1, Head = 1, Gears = 1, Rise, EngSaid = 1, RudSaid = 1, Burnt; // Live 有事要每步管；Blown 弹药库炸过；Top 露天甲板的火；Shut 下层炮门关上了几成；Steer 操舵机构；Screw 螺旋桨；Flue 烟囱；Elec 供电；Head 指挥；Gears 主机本身；Rise 每秒往下沉几米；Burnt 攒着还没结算的烧伤
    public double In, Out; public int ListSaid, IdleAt = -1, ScuttleAt = -1, AwashAt = -1, JamAt = -1, SmokeAt = -9999, BurnAt = -1;          // In Out 开打以来进来、抽出去的水（吨）
    public float D, Slope, Heel, Net, DraftV, ListV, TrimV; public bool Set, Counter;             // 正浮时的吃水、纵倾的正切；这几秒平均的横倾（算上风压和转弯）；水每秒净增几吨；吃水、横倾、纵倾每秒变多少；正在往高的一侧灌水扶正
    public float BlastKg; public Vector3 BlastAt; public int BlastBy = -1, SunkBy = -1; public byte BlastFac;                                // 弹药库炸了：下一步开头逐个段里去伤旁边的船

    // 这条船上的人是谁打死的：结算在并行段里，不能去写别人的账，先记在这里，下一步开头逐个段里再记到打人的船头上
    public int Who = -1; public readonly int[] ById = [-1, -1, -1, -1, -1, -1]; public readonly int[] ByN = new int[6]; public bool Owed;
    public void Credit(int dead) { if (Who < 0 || dead <= 0) return; Owed = true; int k = 0; while (k < ById.Length - 1 && ById[k] >= 0 && ById[k] != Who) k++; if (ById[k] < 0) ById[k] = Who; ByN[k] += dead; }

    // 扶正用得上的舱：两舷的空舱、油舱；一个都没有的船用分成左右两半的货舱
    public bool Ballast(HullDef H, int i) => H.Comps[i].K is CompK.Void or CompK.Tank || !_wings && Mid[i] >= 0 && H.Comps[i].K == CompK.Hold; bool _wings;
    public SeaDmg(SeaShip s)
    {
        var H = s.H; var T = s.T; if (H.Fly != null) Flight = new FlightDamage(H.Fly); int n = H.Comps.Length; L = new Leak[n * PerComp]; Fore = new float[n]; Up = new float[n]; Side = new float[n]; Valve = new float[n]; Fuel = new float[n]; Flam = new float[n]; Share = new float[n]; Hot = new float[n]; In1 = new float[n]; Hatch = new float[n]; Port = new float[n]; Mid = new float[n]; Lop = new float[n]; Said = new bool[n]; Lit = new bool[n]; Wood = SeaRounds.WoodHull(T); if (H.Real && (!Wood || T.Hull == Hull0.Composite) && !T.Sub && H.Fly == null) Roof = new Breach[24]; Open = (Wood || T.Hull == Hull0.Reed) && T.Fb < 2.4f; if (T.Hull is Hull0.Wood or Hull0.Reed && !T.Fixed) Shell = new Planking(Timber.Of(H)); float sum = 0, len = 0;
        for (int i = 0; i < n; i++) if (H.Comps[i].K is CompK.Void or CompK.Tank && MathF.Abs(H.Comps[i].X0 + H.Comps[i].X1) > 1) _wings = true;
        for (int i = 0; i < n; i++)
        {
            ref readonly var c = ref H.Comps[i]; Fuel[i] = 1; Spare += SeaDamage.Cap(c); Flam[i] = Wood ? 1 : c.K switch { CompK.Hangar => 1.05f, CompK.Crew => .85f, CompK.Engine or CompK.Boiler => .9f, CompK.Hold => .6f, CompK.Tank => .5f, CompK.Magazine => .7f, CompK.Steering => .3f, _ => .02f };
            Share[i] = c.Vol * c.K switch { CompK.Crew => 3, CompK.Engine => 1, CompK.Boiler => .8f, CompK.Hold => Wood ? 1 : .5f, CompK.Magazine => .6f, CompK.Steering => .8f, CompK.Hangar => .8f, _ => .02f };
            Mid[i] = c.Tight && c.X1 - c.X0 > 20 && (_wings || H.L < 150) && c.K is CompK.Engine or CompK.Boiler or CompK.Magazine or CompK.Hold ? 2e-5f * (c.Z1 - c.Z0) * (c.Y1 - c.Y0) : -1;    // 锅炉、主机一座只有六七米宽，舱宽过二十米就是左右并排的几间，中间隔着。一百五十米以上又没有两舷防雷舱的是垫底用的盒子船，别拿它分
            float area = MathF.Max(1, (c.X1 - c.X0) * (c.Z1 - c.Z0)), wall = MathF.Max(1, (c.X1 - c.X0) * (c.Y1 - c.Y0)); bool own = c.Tight; bool T1(int k) => own || H.Comps[k].Tight;                          // 水密隔壁也不是一滴不漏：门缝、电缆孔
            if (c.Fore >= 0) Fore[i] = T1(c.Fore) ? 2e-5f * wall : MathF.Min(3, .1f * wall); if (c.Up >= 0) Up[i] = Wood ? .012f * area : c.Tight || T.Bulk ? 1e-5f * area : .004f * area; if (c.Side >= 0) Side[i] = T1(c.Side) ? 1e-5f * wall : .05f * wall; if (c.Up < 0 && c.K is not (CompK.Tank or CompK.Void)) len += c.Z1 - c.Z0;
        }
        for (int i = 0; i < n; i++) { ref readonly var c = ref H.Comps[i]; if (c.Up < 0 && c.K is not (CompK.Tank or CompK.Void) && len > 0) Hatch[i] = H.L * H.B * (Open ? .35f : Wood ? .01f : .0012f) * (c.Z1 - c.Z0) / len; }
        PortY = 99; foreach (ref readonly var m in H.Mounts.AsSpan()) if (m.K == MountK.Port && m.PortY > -5 && MathF.Abs(m.P.X) > .3f) PortY = MathF.Min(PortY, m.PortY);
        foreach (ref readonly var m in H.Mounts.AsSpan()) { if ((uint)m.Comp >= n) continue; if (m.K is MountK.Port or MountK.Casemate or MountK.Turret) Share[m.Comp] += H.Comps[m.Comp].Vol * .05f; if (m.K == MountK.Port && m.PortY < PortY + .5f) Port[m.Comp] += .4f; } for (int i = 0; i < n; i++) sum += Share[i]; if (sum > 0) for (int i = 0; i < n; i++) Share[i] /= sum;
        Open0 = Math.Clamp((Open ? .75f : Wood ? .35f : T.Disp < 400 ? .5f : .2f) * T.Cover, 0, .95f); float iron = 0; foreach (ref readonly var m in H.Mounts.AsSpan()) if (m.Gun >= 0) iron += s.B.Db.Guns[m.Gun].Mass * .001f * m.Barrels * 1.6f; Afloat = T.Hull == Hull0.Reed || T.Hull == Hull0.Wood && .18f * s.Mass0 > iron + (T.Prop == Prop.Sail ? .16f : .04f) * s.Mass0; BurnT = Wood ? 5400 * MathF.Sqrt(MathF.Max(.05f, H.Skin) / .5f) : 2400; D = H.Dr;
    }
}
