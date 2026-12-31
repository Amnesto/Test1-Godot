using System;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 舰长和司令。舰长两秒想一次，只用这条船自己知道的敌情，只写自己的 Plan；司令十秒想一次，管队形、出击、撤退。规则只看船的设备和人，不看年代和国家
// 次序：玩家的命令 → 躲鱼雷 → 奉命撤退 → 跟着队形 → 按行当各打各的
public sealed partial class Minds : SeaMind
{
    const int G = SeaC.Groups; const float DT = SeaC.DT;
    [StructLayout(LayoutKind.Auto)] struct Corps { public float X, Z, Dist, Mine, Foes; public int SeenAt, NextStrike, QuitAt, FlagShip; public bool Quit, Told; } // 敌人的主力大概在哪（SeenAt 哪一步知道的，−1 从来不知道）；离我方旗舰多远；两边剩下的分量
    [StructLayout(LayoutKind.Auto)] struct Troop { public int Lead, TouchAt, FarAt; public bool Melee, Was; public sbyte Side; public float D; }                    // 一个分队：谁领头；几时接上战（−1 没有）；散开各自为战；拿哪一舷；最近的敌船多远
    int _n; int[] _tgt; Act[] _act; float[] _on; Corps[] _c; Troop[] _t; int[][] _row; Motion _mo;    // 上一步各船打谁、在干什么（抄一份，舰长们并行想的时候互相看这一份）；[队 × 船数 + 船] 已经盯着它的分量；各方的船按分队、座次排好

    public override void Start()
    {
        _n = B.Ships.Length; _tgt = new int[_n]; _act = new Act[_n]; _on = new float[B.Teams * _n]; _c = new Corps[B.Fac.Length]; _t = new Troop[B.Fac.Length * G]; _row = new int[B.Fac.Length][]; _mo = B.Sys.Motion as Motion; Array.Fill(_tgt, -1); foreach (var s in B.Ships) Meet(s);
        foreach (var f in B.Fac)
        {
            var r = _row[f.I] = (int[])f.Ships.Clone(); Array.Sort(r, (a, b) => { ref var x = ref B.Ships[a].M; ref var y = ref B.Ships[b].M; return x.Div != y.Div ? x.Div.CompareTo(y.Div) : x.Seat != y.Seat ? x.Seat.CompareTo(y.Seat) : a.CompareTo(b); }); _c[f.I].SeenAt = -1; _c[f.I].FlagShip = f.Flag; _c[f.I].NextStrike = -1;
            for (int g = 0; g < G; g++) { ref var t = ref _t[f.I * G + g]; t.Lead = t.TouchAt = -1; t.D = 1e9f; foreach (int i in r) if (B.Ships[i].M.Div == g) { var s = B.Ships[i]; if (t.Lead < 0) t.Lead = i; var l = B.Ships[t.Lead]; float dx = s.P.X - l.P.X, dz = s.P.Z - l.P.Z, sn = MathF.Sin(l.P.Dir), cs = MathF.Cos(l.P.Dir); s.M.U = dx * cs - dz * sn; s.M.V = dx * sn + dz * cs; } }
        }
        Cast(); foreach (var f in B.Fac) { Scout(f); if (_play == null) Troops(f); } foreach (var s in B.Ships) Open(s); Copy();
    }

    // 开场的第一口令：照队形走。别的系统这时还没建好，不能问它们
    void Open(SeaShip s) { ref var p = ref s.Plan; ref var m = ref s.M; p.Dir = s.P.Dir; p.Speed = m.Mode == 0 ? .5f * m.Quick : m.Pace; if (m.Mode == 2) { p.Act = Act.Follow; p.Mate = m.Lead; p.Range = m.Gap; } else if (m.Mode == 1) p.Act = Act.Go; if (s.T.Sub) { p.Depth = s.T.Nuke ? 60 : 12; p.Speed = .5f * MathF.Max(1, s.Keel.VSub); } }

    // 认识自己的船：什么行当、哪个舷角火力最足、想在多远上打
    void Meet(SeaShip s)
    {
        ref var m = ref s.M; var T = s.T; var db = B.Db; m.Div = (byte)Math.Clamp(s.Grp, 0, G - 1); m.Seat = s.Set.Seat; m.Heft = MathF.Max(1, T.Disp); m.Quick = MathF.Max(.5f, MathF.Max(s.Keel.Vm, s.Keel.VSail)); m.HowAt = m.RunAt = m.Rest = -9999; m.Pace = m.Quick; Span<float> w = stackalloc float[31]; float top = 0, far = 0;
        foreach (ref readonly var d in s.H.Mounts.AsSpan()) { if (d.K is MountK.Charge or MountK.Hedgehog or MountK.Rocket) m.Asw = true; if (d.Gun < 0) continue; var g = db.Guns[d.Gun]; if (g.Auto || (g.Roles & Role.Ship) == 0) continue; if (!g.Old) m.Powder = true; float k = d.Barrels * MathF.Pow(g.Cal, 2.1f) / MathF.Max(.02f, g.Reload); for (int i = 0; i < 31; i++) if (d.Can(i * .10472f)) w[i] += k; } foreach (var q in T.Asw) if (q.Rounds > 0) { m.Asw = true; foreach (var c in db.Charges) if (c.Key == q.Key) m.AswR = MathF.Max(m.AswR, c.Range); }
        foreach (float x in w) top = MathF.Max(top, x); if (top > 0) for (int i = 0; i < 31; i++) if (w[i] >= .9f * top) { m.Best = i * .10472f + .05f; break; } m.Beam = top > 0 && w[15] >= .9f * top && w[0] < .5f * top; // 正横火力充足，船首朝敌时大半火炮不能开火
        far = s.Gun.Far; bool oar = T.Prop is Prop.Oar or Prop.OarSail, small = T.Prop >= Prop.Steam && !T.Dd && (T.Small || T.Torp != null && T.L < 65 && T.Disp < 700);
        m.Trade = T.FireShip ? Trade.Fire : T.Sub ? Trade.Sub : T.Carrier ? Trade.Cv : small || T.Dd && !s.K.Radio ? Trade.Boat : T.Ssm.Length > 0 ? Trade.Msl : T.Dd ? Trade.Dd : T.Prop >= Prop.Steam ? Trade.Steam : m.Powder && !(oar && m.Best < .6f) ? Trade.Sail : Trade.Row; if (s.Set.Job != Job.None) m.Job = s.Set.Job; else m.Job = m.Trade switch { Trade.Fire => Job.Fire, Trade.Sub => Job.Sub, Trade.Cv => Job.Cv, Trade.Boat => Job.Boat, Trade.Dd => Job.Dd, _ => Job.Line };
        var N = s.K.N; m.Near = (m.Trade switch { Trade.Sub => 1200, Trade.Boat => s.K.Radio ? 600 : 230, Trade.Dd when s.K.Radio => 2400, _ => s.K.Radio ? MathF.Min(N.Gap, MathF.Max(2500, .6f * far)) : MathF.Max(12, N.Gap) }) * N.Near; m.Gap = MathF.Max(20, .75f * T.L + 34);
    }

    // 每步开头抄一份大家的主意，免得并行想的时候读到别人正在改的
    void Copy() { Array.Clear(_on); foreach (var s in B.Ships) { int t = _tgt[s.Id] = s.Fights ? s.Plan.Tgt : -1; _act[s.Id] = s.Plan.Act; if (t >= 0) _on[B.TeamOf(s) * _n + t] += s.M.Heft; } if (_play != null) for (int i = 0; i < _n; i++) _was[i] = _play[i].Part; }
    public override void Begin() { if (B.Tick % 5 == 0) Copy(); }

    // ---------- 命令 ----------
    public override void Command(in SeaOrder o)
    {
        if (o.C == SeaCmd.Auto) { if (o.Fac >= B.Fac.Length) return; var f = B.Fac[o.Fac]; f.Auto = o.Arg != 0; if (f.Auto) foreach (int i in f.Ships) if (B.Ships[i].Own == f.I && B.Ships[i].Fights) Free(B.Ships[i], false); foreach (var s0 in B.Ships) if (f.Auto && s0.Own == f.I && s0.Fac != f.I && s0.Fights) Free(s0, false); return; }
        if ((uint)o.Ship >= (uint)_n) return; var s = B.Ships[o.Ship]; if (s.Own != o.Fac || !s.Fights) return; ref var p = ref s.Plan; ref var m = ref s.M; int t = (uint)o.Tgt < (uint)_n && o.Tgt != s.Id ? o.Tgt : -1; bool foe = t >= 0 && B.Foe(s, B.Ships[t]);
        void Mine(Act a) { ref var q = ref s.Plan; q.ByPlayer = true; q.Act = a; q.HasGo = q.HasFinal = false; q.Range = 0; if (a != Act.Follow) q.Mate = -1; s.M.Told = a; s.M.Mode = 0; s.M.Quit = s.M.Strike = s.M.Run = false; }
        switch (o.C)
        {
            case SeaCmd.Free: Free(s, true); break;
            case SeaCmd.Go: Mine(Act.Go); p.HasGo = true; p.X = o.X; p.Z = o.Z; p.HasFinal = o.HasDir; p.FinalDir = o.Dir; break;
            case SeaCmd.Follow: if (t < 0 || foe) break; Mine(Act.Follow); p.Mate = t; p.Range = .45f * (s.H.L + B.Ships[t].H.L) + 32; break;
            case SeaCmd.Attack: if (!foe) break; Mine(Act.Fight); p.Tgt = t; m.How = Way2.None; m.HowOf = -1; break;
            case SeaCmd.Board: if (!foe) break; Mine(s.K.Grapples ? Act.Board : Act.Fight); p.Tgt = t; break;
            case SeaCmd.Ram: if (!foe) break; Mine(s.T.FireShip ? Act.Fire : SeaOrders.Rams(s) ? Act.Ram : Act.Fight); p.Tgt = t; m.Rest = -9999; m.How = Way2.None; m.HowOf = -1; break; // 没撞角的帆船撞不了人：当成打这一条
            case SeaCmd.Stop: Mine(Act.Hold); p.Dir = s.P.Dir; p.Speed = 0; break;
            case SeaCmd.Flee: Mine(Act.Flee); break;
            case SeaCmd.Pace: p.Pace = (SpeedP)Math.Min(o.Arg, (byte)3); break; case SeaCmd.Fire: p.Fire = (FireP)Math.Min(o.Arg, (byte)2); break; case SeaCmd.Shell: p.Shell = (ShellP)Math.Min(o.Arg, (byte)7); break; case SeaCmd.Aim: p.Aim = (AimP)Math.Min(o.Arg, (byte)3); break; case SeaCmd.Msl: p.Msl = (MslP)Math.Min(o.Arg, (byte)2); if (p.Msl == MslP.Named && foe) p.Tgt = t; break;
            case SeaCmd.Torp: if (o.Arg == 0) { p.TorpAt = o.Tick; p.TorpTgt = foe ? t : -1; } else p.Torp = (TorpP)Math.Min(o.Arg - 1, 2); break; case SeaCmd.Mine: p.Lay = o.Arg != 0; break; case SeaCmd.Smoke: p.Smoke = o.Arg != 0; m.Smoke = false; break; case SeaCmd.Fly: p.Fly = o.Arg != 0; break; case SeaCmd.Radar: p.Radar = o.Arg != 0; break; case SeaCmd.Sonar: p.Sonar = o.Arg != 0; break;
            case SeaCmd.Dive: if (s.T.Sub) { m.Deep = true; p.Depth = o.Arg == 0 ? 0 : o.Arg == 1 ? 12 : MathF.Min(80, s.T.Deep > 0 ? s.T.Deep * .8f : 60); } break; case SeaCmd.Group: s.Grp = o.Arg; break;
        }
    }
    // 交还给舰长自己作主。Loose：玩家点的“自主作战”，不再归队形
    void Free(SeaShip s, bool loose) { ref var p = ref s.Plan; p.ByPlayer = p.HasGo = p.HasFinal = false; p.Act = Act.Loose; p.Mate = -1; p.Range = 0; p.Pace = SpeedP.Auto; p.Tgt = -1; if (s.T.Carrier) p.Fly = true; s.M.Loose = loose; if (loose && _play != null) _play[s.Id].Part = Part.None; s.M.Mode = 0; s.M.Deep = false; s.M.Quit = false; }
}
