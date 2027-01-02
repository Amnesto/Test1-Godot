using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 每张图一行：年代、地区、房子样式、工事、城墙、路和水。对照史实时看：maplist [地图…]
static class MapList
{
    static string Cnt(IEnumerable<string> q) => string.Join(" ", q.GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => g.Key + "×" + g.Count()));
    public static void Run(string[] a)
    {
        foreach (var e in Skirmish.Maps.Where(e => a.Length == 0 || a.Contains(e.File)))
        {
            var d = LandData.Load(e.Path); var H = d.Houses.Where(h => h.Top == null).ToArray();
            Console.WriteLine($"{System.IO.Path.GetFileNameWithoutExtension(e.Path)} {e.Text} {d.Year} {d.Zone}｜房 {Cnt(H.Where(h => !h.Ruined).Select(h => (h.Look ?? h.St) + "/" + (string.IsNullOrEmpty(h.K) ? "-" : h.K)))}｜废 {Cnt(H.Where(h => h.Ruined).Select(h => (h.St ?? "") + "/" + h.K))}｜院 {Cnt(d.Forts.Select(f => f.K + ":" + f.Name))}｜墙 {Cnt(d.Houses.Where(h => h.Top != null).Select(h => h.K ?? "墙"))}｜矮 {Cnt(d.Low.Select(q => q.K ?? ""))}｜桥 {d.Bridges?.Length ?? 0}");
        }
    }
}
