using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 看一张图的画面文件里有哪些零件：viewpeek m091
static class ViewPeek
{
    public static void Run(string[] a)
    {
        foreach (var m in a)
        {
            var p = Pak.Read(File.ReadAllBytes(Path.ChangeExtension(Skirmish.Map(m).Path, ".view"))); var d = LandData.Load(Skirmish.Map(m).Path); var j = p.Json; Console.WriteLine($"{m} " + string.Join(" ", j.EnumerateObject().Select(e => e.Name + (e.Value.ValueKind == System.Text.Json.JsonValueKind.Array ? "×" + e.Value.GetArrayLength() : ""))));
            var R = j.GetProperty("recs").EnumerateArray().ToArray(); Console.WriteLine("  记录 " + string.Join(" ", R.GroupBy(r => r[0].GetString()).Select(g => g.Key + "×" + g.Count())) + "；没有归到记录里的件 " + j.GetProperty("parts0").EnumerateArray().Count(r => r[0].GetInt32() < 0));
            var hr = d.Houses.Where(h => h.Rec >= 0).Select(h => h.Rec).ToHashSet(); int n = 0; for (int i = 0; i < R.Length && n < 12; i++) if (!hr.Contains(i)) { n++; Console.WriteLine($"  记录{i} {string.Join(",", R[i].EnumerateArray().Select(q => q.ToString()))}"); }
        }
    }
}
