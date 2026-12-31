using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 一条船给画面和界面的那一份。画面在前后两份之间插值；名字、船型、颜色这些不变的从 SeaStage.Ships 里取
[StructLayout(LayoutKind.Auto)] public partial struct ShipSnap
{
    public Plan Plan; public Boarders Deck; public int Grp;                                       // Plan 整份命令：按钮写哪一档、画到哪去的线都看它，暂停时下完命令一两帧就到；Deck 甲板上各方几个人；Grp 第几分队（SeaShip.Grp 会变，界面看这里）
    public readonly Act Act => Plan.Act; public readonly bool ByPlayer => Plan.ByPlayer; public readonly int Tgt => Plan.Tgt;
    public SeaPose P; public Vector3 Vel; public SState S; public byte Own, SeenBy; public bool Aground, Jam, Broken, RadarOn, Smoking; // SeenBy 哪几队这会儿亲眼看得见它，按队号一位一个。为 0 而 Know 里还新鲜的，按 By Known Err 画标记和误差圈
    public float V, Turn, Rudder, Power, Sail, Brace, OarL, OarR, Draft, List, Trim, Flood, Sink, Break, Fire, Smoke, Hot, Engine, RudderK, SailK, Heart, Tired, Str, Depth, Battery, OnDeck, DeckHurt, DeckGap; public bool DeckClosed; // OarL OarR 桨还剩几成 × 在划几成
    public int Men, Hurt, Dead, Sea, Away, FoeDeck, FiredAt, HurtAt, OutAt, Torps, Ssm, Sam, Charges; public Fate Why; public byte DeckMode; // Men 现在能干活的（SeaShip.Hands）；FoeDeck 甲板上敌对各方合计；后四个是还剩几条鱼雷、几枚反舰导弹、几枚防空导弹、几枚深弹，按炮座的种类数
}
[StructLayout(LayoutKind.Auto)] public partial struct MountSnap { public float Yaw, El, Load; public int FiredAt, Left; public MState S; public byte Barrels; public short Ammo; }

public sealed partial class SeaSnap
{
    public float T; public int Tick, Winner; public bool Over; public string Why; public Vector3 Wind;
    public ShipSnap[] S = []; public MountSnap[] M = []; public Comp[] C = []; public MastS[] Masts = []; public int[] MastAt = []; public PartS[] Parts = []; public int[] PartAt = []; public Contact[] Know = []; public float[] Str = []; public bool[] Out = [], Auto = []; public SeaForm[] Form = []; // MastAt PartAt[船] 是它在 Masts、Parts 里从第几个起；Str Out Auto Form 按方：战力、退出了没、交没交给副官、什么队形
    public readonly Pack<SeaShot> Shots = new(); public readonly Pack<Torp> Torps = new(); public readonly Pack<Msl> Msls = new(); public readonly Pack<Craft> Planes = new(); public readonly Pack<Mine> Mines = new(); public readonly Pack<Charge> Charges = new(); public readonly Pack<Cloud> Clouds = new(); public readonly Pack<Raft> Rafts = new(); public Link[] Links = new Link[64]; public int LinkN;
    public readonly List<Ev> Events = new(256);

    public sealed class Pack<X> where X : struct, IItem
    {
        public X[] A = new X[64]; public int N; public ref X this[int i] => ref A[i]; public Span<X> Span => A.AsSpan(0, N);
        public void Take(Pool<X> p) { if (A.Length < p.N) A = new X[Math.Max(p.N, A.Length * 2)]; Array.Copy(p.A, A, p.N); N = p.N; }
        public int Find(int id) { int a = 0, b = N - 1; while (a <= b) { int m = (a + b) >> 1, v = A[m].Id; if (v == id) return m; if (v < id) a = m + 1; else b = m - 1; } return -1; }
    }

    public void Take(SeaBattle b)
    {
        T = b.T; Tick = b.Tick; Over = b.Over; Winner = b.Winner; Why = b.Why; Wind = b.Wind; int n = b.Ships.Length; if (S.Length != n) { S = new ShipSnap[n]; M = new MountSnap[b.Mounts.Length]; C = new Comp[b.Comps.Length]; Know = new Contact[b.Know.Length]; MastAt = new int[n]; PartAt = new int[n]; int k = 0, q = 0; for (int i = 0; i < n; i++) { MastAt[i] = k; k += b.Ships[i].Masts.Length; PartAt[i] = q; q += b.Ships[i].Parts.Length; } Masts = new MastS[k]; Parts = new PartS[q]; Str = new float[b.Fac.Length]; Out = new bool[b.Fac.Length]; Auto = new bool[b.Fac.Length]; Form = new SeaForm[b.Fac.Length]; }
        for (int i = 0; i < n; i++)
        {
            var s = b.Ships[i]; byte see = 0; for (int t = 0; t < b.Teams; t++) if (t == b.TeamOf(s) || b.Eyed(t, i)) see |= (byte)(1 << t); int torp = 0, ssm = 0, sam = 0, dc = 0, foe = 0; var ms = s.Mounts;
            for (int j = 0; j < ms.Length; j++) if (ms[j].S != MState.Gone) { ref readonly var d = ref s.H.Mounts[j]; int left = ms[j].Left; switch (d.K) { case MountK.Tube: torp += left; break; case MountK.Charge or MountK.Hedgehog or MountK.Rocket: dc += left; break; case MountK.Rail or MountK.Vls or MountK.Sam: if (d.Def >= 0 && b.Db.Msls[d.Def].Sam) sam += left; else ssm += left; break; } }
            for (int f = 0; f < b.Fac.Length; f++) if (b.Foe(f, s.Own)) foe += s.Deck.Men[f];
            S[i] = new ShipSnap { Plan = s.Plan, Deck = s.Deck, Grp = s.Grp, P = s.P, Vel = s.Vel, S = s.S, Own = s.Own, SeenBy = see, Aground = s.Way.Aground, Jam = s.W.RudderJam, Broken = s.F.Broken, RadarOn = s.Eye.RadarOn, Smoking = s.Eye.Smoke, V = s.Way.V, Turn = s.Way.Turn, Rudder = s.Way.Rudder, Power = s.Way.Power, Sail = s.Way.Sail, Brace = s.Way.Brace, OarL = s.W.OarL * s.Way.OarL, OarR = s.W.OarR * s.Way.OarR, Draft = s.F.Draft, List = s.F.List, Trim = s.F.Trim, Flood = s.F.Flood / MathF.Max(1, s.Mass0), Sink = s.F.Sink, Break = s.F.Break, Fire = s.W.Fire, Smoke = s.W.Smoke, Hot = s.W.Hot, Engine = s.W.Engine, RudderK = s.W.Rudder, SailK = s.W.SailK, Heart = s.Men.Heart, Tired = s.Men.Tired, Str = s.Str, Depth = s.Sub.Depth, Battery = s.Sub.Battery, OnDeck = s.Deck.On, FoeDeck = foe, DeckHurt = s.Air.Hurt, DeckClosed = s.Dmg.Flight?.Closed == true, DeckGap = s.Dmg.Flight?.Open ?? 0, DeckMode = s.Air.Mode, Men = s.Hands, Hurt = s.Men.Hurt, Dead = s.Men.Dead, Sea = s.Men.Sea, Away = s.Men.Away, FiredAt = s.FiredAt, HurtAt = s.HurtAt, OutAt = s.OutAt, Torps = torp, Ssm = ssm, Sam = sam, Charges = dc, Why = s.F.Why };
            s.Masts.CopyTo(Masts, MastAt[i]); s.Parts.CopyTo(Parts, PartAt[i]);
        }
        for (int i = 0; i < M.Length; i++) { ref readonly var m = ref b.Mounts[i]; M[i] = new MountSnap { Yaw = m.Yaw, El = m.El, Load = m.Load, FiredAt = m.FiredAt, Left = m.Left, S = m.S, Barrels = m.Barrels, Ammo = m.Ammo }; }
        Array.Copy(b.Comps, C, C.Length); Array.Copy(b.Know, Know, Know.Length); for (int i = 0; i < Str.Length; i++) { var f = b.Fac[i]; Str[i] = f.Str; Out[i] = f.Out; Auto[i] = f.Auto; Form[i] = f.Form; }
        Shots.Take(b.Shots); Torps.Take(b.Torps); Msls.Take(b.Msls); Planes.Take(b.Planes); Mines.Take(b.Mines); Charges.Take(b.Charges); Clouds.Take(b.Clouds); Rafts.Take(b.Rafts); LinkN = b.Sys.Guns.LinkN; if (Links.Length < LinkN) Links = new Link[LinkN * 2]; Array.Copy(b.Sys.Guns.Links, Links, LinkN);
        Events.AddRange(b.Events); b.Events.Clear(); TakeData(b); TakeHull(b); TakeHarm(b); TakeMove(b); TakeGuns(b); TakeUnder(b); TakeAir(b); TakeMind(b);
    }
    // 暂停时下的命令：只把命令和分队抄过来，位姿、时间、弹丸都不动，画面不会跳
    public void Orders(SeaSnap s) { for (int i = 0; i < S.Length; i++) { S[i].Plan = s.S[i].Plan; S[i].Grp = s.S[i].Grp; } s.Auto.CopyTo(Auto, 0); s.Form.CopyTo(Form, 0); }
    // 各组要给画面多带的东西：在自己的目录里写 partial class SeaSnap 加数组，在这里抄。数组要重用，不许每次新建
    partial void TakeData(SeaBattle b); partial void TakeHull(SeaBattle b); partial void TakeHarm(SeaBattle b); partial void TakeMove(SeaBattle b); partial void TakeGuns(SeaBattle b); partial void TakeUnder(SeaBattle b); partial void TakeAir(SeaBattle b); partial void TakeMind(SeaBattle b);
}
