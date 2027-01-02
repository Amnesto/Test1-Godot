using System;
using System.Linq;
using System.Text;
using Era.Sim;

namespace Era.Bench;

// 一张图的历史会战：开场时两边站在哪儿、有没有人站进房子里，再打几分钟看队伍走不走得动。deploypeek m001 [t=180]
static class DeployPeek
{
    public static void Run(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); float end = a.FirstOrDefault(q => q.StartsWith("t=")) is { } q0 ? float.Parse(q0[2..]) : 0;
        foreach (var m in a.Where(q => q[0] == 'm')) foreach (var f in Skirmish.Battles(Skirmish.Map(m)))
            {
                var s = Skirmish.Build(Skirmish.Historic(f, 1)); var b = new Battle(s); Console.Write($"{m} {f.Name} {s.Rule} {s.Point?.name} {s.Point?.x:F0},{s.Point?.z:F0}");
                foreach (var g in b.Units.GroupBy(u => u.Fac)) Console.Write($"｜{g.Key} 边 {g.Count()} 队 x {g.Min(u => u.X):F0}..{g.Max(u => u.X):F0} z {g.Min(u => u.Z):F0}..{g.Max(u => u.Z):F0}"); int inn = 0, al = 0; for (int i = 0; i < b.M.N; i++) if (b.M.Alive[i] == 1) { al++; if (b.M.In[i] < 0 && b.L.InBox(b.M.X[i], b.M.Z[i]) >= 0) inn++; }
                Console.WriteLine($"｜站进房子的 {inn}/{al}"); if (end <= 0) continue; var p = b.Units.Select(u => (u.X, u.Z)).ToArray(); int n0 = b.Units.Count, lad = 0; int[] men = [.. b.Units.GroupBy(u => u.Fac).OrderBy(g => g.Key).Select(g => g.Sum(u => u.N))]; while (b.T < end && !b.Over) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Ladder) lad++; b.Events.Clear(); }
                int still = 0; for (int i = 0; i < n0; i++) { var u = b.Units[i]; if (u.Here && M0.Hyp(u.X - p[i].X, u.Z - p[i].Z) < 8) still++; } int[] now = [.. b.Units.GroupBy(u => u.Fac).OrderBy(g => g.Key).Select(g => g.Sum(u => u.N))]; Console.WriteLine($"   {b.T:F0} 秒：{string.Join("，", men.Zip(now, (x, y) => $"{x}→{y}"))} 人，没挪窝的队 {still}/{n0}，云梯 {lad}，在墙上 {Enumerable.Range(0, b.M.N).Count(i => b.M.Alive[i] == 1 && b.M.In[i] >= 0 && b.L.Top(b.M.In[i]))} 人{(b.Over ? "，分出胜负" : "")}");
            }
    }
}
