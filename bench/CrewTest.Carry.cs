using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class CrewTest
{
    // 抬着走的时候两个人什么样：隔多远、走多快、什么姿势、停多久；架着的时候枪比脚高多少；顺便核对快照里记的人和班里派的活。crewtest carry map=索姆河 side=… to=120 [k=wb_vic] [list=30] [un=队号 from=秒：每半秒记一次枪和两个人在哪儿] [house=1]
    static int CarryT()
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(G("map", "索姆河")), Seed = (uint)Gi("seed", 1), Minutes = 20, Hour = 12, Sky = Sky.Clear }; foreach (var s in Gs("side", "wb:ww:40000,wd:ww:40000")) { var p = s.Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = p.Length > 2 ? int.Parse(p[2]) : 10000, Human = false }); }
        Registry.Init(); var b = new Battle(Skirmish.Build(o)); float to = Gi("to", 120); int mv = 0, one = 0, st = 0, bad = 0, all = 0, list = Gi("list", 0); var dist = new int[12]; var spd = new int[10]; var pose = new int[3]; int un = Gi("un", -1); bool thru = Gi("house", 0) == 1; var thr = new int[2]; var far = new int[10]; int inn = 0, wall = 0; var hi = new SortedDictionary<string, int[]>(); var L = new List<string>(); var was = new Dictionary<int, int>(); string only = G("k", null);
        while (b.T < to)
        {
            b.Step(); b.Events.Clear(); if (thru) foreach (var u in b.Units) for (int i = u.O; i < u.O + u.N0; i++) if (b.M.Here(i) && b.M.In[i] < 0 && b.M.Mnt[i] == Mount.Foot && b.M.V[i] > .3f) foreach (int k in b.L.BoxesAt(b.M.X[i], b.M.Z[i])) { var B = b.L.Boxes[k]; if (B.Hs == null || !B.Has(b.M.X[i], b.M.Z[i], -.6f)) continue; thr[u.Guns != null ? 0 : 1]++; break; }
            foreach (var u in b.Units)
            {
                if (!u.K.Modern || u.Guns == null || u.State != UState.Ok || only != null && u.K.Id != only) continue; var g = u.Guns[0]; int h0 = g.Hand[0] - 1, h1 = g.Hand[1] - 1; all++; if (g.Crew > 0 && u.N > 0 && h0 < 0) bad++; bool m = !g.Set && g.Moving && !g.Limbered; int now = (g.Set ? 1 : m ? 2 : 0) + 4 * (h0 + 1) + 40000 * (h1 + 1) + (h0 < 0 ? 0 : 1000000000 * (int)b.M.Sta[h0]);
                if (g.Light && L.Count < list && (!was.TryGetValue(u.Id, out int w) || w != now)) { was[u.Id] = now; L.Add($"{b.T:0.0} 队{u.Id} {u.K.Id} {(g.Set ? "架着" : m ? "抬着走" : "放着")} 人 {u.N} 炮手 {(h0 < 0 ? -1 : h0 - u.O)} 副 {(h1 < 0 ? -1 : h1 - u.O)} 在 {g.X:0},{g.Z:0}{(h0 < 0 || b.M.Sta[h0] == Pose.Stand ? "" : b.M.Sta[h0] == Pose.Crouch ? " 蹲" : " 趴")}{(u.Danger ? " 有敌情" : "")}{(u.Pinned ? " 抬不起头" : "")}"); }
                if (u.Id == un && b.T >= Gi("from", 0) && b.Tick % 10 == 0) { string Who(int i) => i < 0 ? "没有" : $"{b.M.X[i]:0.0},{b.M.Z[i]:0.0} 高{b.M.Y[i]:0.0} 屋{b.M.In[i]} 速{b.M.V[i]:0.0}"; Console.WriteLine($"{b.T:0.0} 枪 {g.X:0.0},{g.Z:0.0} 高{g.Y:0.0} 地{b.L.Y(g.X, g.Z):0.0} 向{g.Dir:0.00}{(g.Moving ? " 动" : "")}{(g.Set ? " 架" : "")} | 炮手 {Who(h0)} | 副 {Who(h1)}"); }
                if (u.K.Mg && g.Set && h0 >= 0 && b.M.Alive[h0] != 0 && b.M.V[h0] < .3f && M0.Hyp(b.M.X[h0] - g.X, b.M.Z[h0] - g.Z) < 1.6f) { int c = b.L.Cover.Of(h0); string kn = c < 0 ? "空地" : b.L.Cover.S[c].K.ToString(); if (!hi.TryGetValue(kn, out var q)) hi[kn] = q = new int[14]; q[Math.Clamp((int)MathF.Floor((g.Y - b.M.Y[h0]) * 10) + 1, 0, 13)]++; }
                if (!g.Light || g.Set || h0 < 0) continue; if (!m) { st++; continue; } { var P = b.M; int hs = -1; for (int q = 0; q < b.L.D.Houses.Length; q++) { var H = b.L.D.Houses[q]; if (M0.Hyp(H.X - g.X, H.Z - g.Z) < 14 && b.L.InBox(g.X, g.Z) >= 0) { hs = q; break; } } far[Math.Min(9, (int)(M0.Hyp(P.X[h0] - g.X, P.Z[h0] - g.Z) * 4))]++; if (P.In[h0] >= 0) inn++; else if (hs >= 0) wall++; } mv++; spd[Math.Min(9, (int)(b.M.V[h0] * 2))]++; pose[(int)b.M.Sta[h0]]++; if (h1 < 0) { one++; continue; } dist[Math.Min(11, (int)(M0.Hyp(b.M.X[h0] - b.M.X[h1], b.M.Z[h0] - b.M.Z[h1]) * 2))]++;
            }
        }
        Console.WriteLine($"抬着走 {mv} 刻，停着 {st} 刻；没有副炮手 {one}；有人却没记炮手 {bad}/{all}"); Console.WriteLine("两人隔多远（每格半米）：" + string.Join(" ", dist.Select(v => $"{100f * v / Math.Max(1, dist.Sum()):0}%"))); Console.WriteLine("多快（每格 0.5 米每秒）：" + string.Join(" ", spd.Select(v => $"{100f * v / Math.Max(1, mv):0}%"))); Console.WriteLine($"站 {pose[0]} 蹲 {pose[1]} 趴 {pose[2]}"); Console.WriteLine($"炮手离枪多远（每格 0.25 米）：{string.Join(" ", far.Select(v => $"{100f * v / Math.Max(1, mv):0}%"))}；在屋里抬 {inn} 刻，枪在墙里、人在屋外 {wall} 刻"); Console.WriteLine("架着的机枪比射手的脚高多少（头一格是低于脚，往后每格 0.1 米）"); foreach (var (kn, q) in hi) Console.WriteLine($"  {kn} {string.Join(" ", q)}"); if (thru) Console.WriteLine($"算在屋外、人却在房子里头走着：炮组的兵 {thr[0]} 刻，别的兵 {thr[1]} 刻"); foreach (var l in L) Console.WriteLine(l); return 0;
    }
}
