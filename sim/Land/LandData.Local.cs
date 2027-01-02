using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static System.MathF;

namespace Era.Sim;

// 各地各年代的房子。地图文件里的房子只分十几种样式，一种样式要管上千年、好几个地方；
// 这里按地图的年份和地区定下每座该是什么样（House.Look，画面照着搭）、墙是什么料、有几层
public sealed partial class LandData
{
    public float[] Squat = [];                                                                   // 画面用：地图文件里的网格竖着压到几成（上海的断墙原来照五层楼烘的）

    void Local()
    {
        Squat = new float[Houses.Length]; Array.Fill(Squat, 1); var cm = Common(Path.Combine(Paths.Data, "land")); var mt = new Dictionary<string, WallMat>(); WallMat Mt(string k) => mt.TryGetValue(k, out var m) ? m : mt[k] = MatOf(cm, k);
        foreach (var h in Houses)
        {
            if (h.Top != null) continue; if (Zone == "sh" && h.K == "shell") { Lower(h, h.H * .66f); Squat[h.I] = .66f; continue; }
            if (h.Ruined || h.K is "pile" or "shell") continue; h.Look = LookOf(h); if (h.Look == null) continue;
            if (Zone == "sh" && h.Look == "lilong") Storeys(h, 3);
            string k = h.Look switch { "giwa" or "choga" or "yunnan" => "clay", "cottage" => "frame", "rohbau" or "dutch" => "brick", "streck" => h.St == "ger" ? "clay" : null, _ => null }; if (k != null && h.Mat.K != k) { h.Mat = Mt(k); h.Wk = k; }
            if (h.Look == "aegean") h.Pr = 0; else if (h.Look == "dutch") h.Pr = 1.12f; else if (h.Look == "streck") h.Pr = .95f;
        }
    }

    string LookOf(House h)
    {
        int y = Year; string z = Zone, st = h.St ?? ""; bool plain = string.IsNullOrEmpty(h.K); float v = h.V;
        if (h.New && st == "mud" && plain) return "mud";
        if (st == "cn" && plain) return z switch { "ko" => h.I % 5 == 0 ? "giwa" : "choga", "cs" => y > 1400 ? "huizhou" : "jiangnan", "sh" => "jiangnan", "yn" => "yunnan", _ => y > 1950 ? "north80" : "north" };
        if (st == "cnt" && plain) return y > 1950 ? "north80" : y > 1300 ? "north" : y > 0 ? "tang" : "zhou"; if (st == "cnt" && h.K == "flat" && z == "sh") return "lilong";
        if (st == "med" && z == "vh") return h.K == "h1" ? "hue1" : h.K == "h2" ? "hue2" : h.K == "tower" ? "dongba" : null;
        if (Num == 51 && st == "med" && plain) return "dutch"; if (Num is 98 or 101 or 102 or 120 && plain && st is ("ger" or "med")) return "streck"; // 这几张图的文件里是地中海、德国式的房
        if (st == "gre" && plain && y < -650) return "aegean";
        if (st == "eur" && plain && y < 1700 && h.Wk != "stone") return "cottage";
        if (st == "ger" && plain && y > 1950 && (h.I * 7 + (int)(v * 50)) % 10 < 7) return "rohbau";      // 战后新修的占七成，剩下的还是老木架房
        return null;
    }

    // 房子连同它的箱子一起变矮
    void Lower(House h, float to) { float d = h.H - to; if (d <= 0) return; h.H = to; foreach (var b in Boxes) if (b.Hs.Length > 0 && Array.IndexOf(b.Hs, h.I) >= 0) b.H = MathF.Max(.5f, b.H - d); }

    // 去掉上头几层：门窗、房间、楼梯、家具跟着去掉
    void Storeys(House h, int n)
    {
        var p = h.Rooms; if (p == null || p.Fl.Length <= n) return; float top = p.Fl[n]; int At(RoomPlan.Stair s) => p.Rm[s.Raw.GetProperty("r").GetInt32()].F; int ns = p.Stairs.TakeWhile(s => At(s) < n - 1).Count(); if (p.Stairs.Skip(ns).Any(s => At(s) < n - 1)) return; var st = p.Stairs[..ns]; foreach (var r in p.Rm) if (r.F >= n && p.Rm.Any(q => q.F < n && q.Id > r.Id)) return;
        h.Ops = [.. h.Ops.Where(o => o.Y + o.H * .5f < top)]; p.Rm = [.. p.Rm.Where(r => r.F < n)]; int m = p.Rm.Length; foreach (var r in p.Rm) r.Nb = [.. r.Nb.Where(l => l.R < m)];
        p.Wins = [.. p.Wins.Where(w => w.F < n)]; p.Exts = [.. p.Exts.Where(w => w.F < n)]; p.Posts = [.. p.Posts.Where(w => w.F < n)]; p.Stairs = st; p.Doors = [.. p.Doors.Where(d => d.F < n)]; p.Furns = [.. p.Furns.Where(f => f.R < m)]; p.Fl = p.Fl[..n]; p.Top = top; Lower(h, top);
    }
}
