using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static class SeaRr
{
    static readonly string[] Nations = ["rc", "rh"];
    static readonly string Root = Path.GetDirectoryName(Paths.Data);
    static readonly string Standards = Path.Combine(Root, "shaders", "flags.prc");
    static void Check(bool test, string message) { if (!test) throw new InvalidDataException(message); }

    static bool Png(byte[] png, int w, int h) => png is { Length: > 26 } && png[0] == 137 &&
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == w && BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == h &&
        png[24] == 8 && png[25] == 6;

    // 陆战一整包旗共享同一个贴图数组。只换指定的几面，先核对其余旗逐字节不变。
    internal static int Flags(string dir, string[] nations, Func<string, float> flipWidth = null)
    {
        string temp = Path.Combine(Root, "shots", "inspect", dir), file = Path.Combine(temp, "flags.prc");
        var old = Pak.Read(File.ReadAllBytes(Standards));
        var meta = JsonNode.Parse(old.Json.GetRawText());
        var list = old.Names.Where(k => !nations.Contains(k)).Select(k => new Pak.Seg(k, old.Get(k))).ToList();
        foreach (var k in nations)
        {
            var data = File.ReadAllBytes(Path.Combine(temp, k + ".png"));
            Check(Png(data, (int)meta["w"], (int)meta["h"]), k + " 旗面大小或格式");
            list.Add(new(k, data));
            if (flipWidth == null) meta["zib"][k] = new JsonArray(.5, .285);
            else if (flipWidth(k) > 0) meta["zib"][k] = new JsonArray(.5, flipWidth(k));
            else meta["zib"].AsObject().Remove(k);
        }
        Pak.Write(file, Encoding.UTF8.GetBytes(meta.ToJsonString()), list, 9);
        var check = Pak.Read(File.ReadAllBytes(file));
        foreach (var item in list) Check(item.Data.SequenceEqual(check.Get(item.Name)), item.Name + " 旗包损坏");
        File.Copy(file, Standards, true);
        Console.WriteLine($"陆战 {list.Count} 面旗，更新 {nations.Length} 面，其余 {list.Count - nations.Length} 面原图保持不变");
        return 0;
    }

    internal static void Fleets(string era, int total, params (string key, int types)[] fleets)
    {
        var db = SeaDb.Get; var tx = SeaTex.Get;
        string local = Path.Combine(Paths.Data, "tex", "flags.prc");
        var flags = Pak.Read(File.ReadAllBytes(File.Exists(local) ? local : Standards));
        Check(db.Navies.Count(n => n.Era == era) == total, era + " 船队数量");
        foreach (var (k, types) in fleets)
        {
            var n = db.NavyOf(k, era); var ships = SeaShop.Pool(k, era, false);
            Check(ships.Length == types, $"{k} 应有 {types} 种，实有 {ships.Length}");
            Check(n.Flag == k + "E" && tx.Ensign(k) == n.Flag, $"{k} 舰队旗 {n.Flag} 船模旗 {tx.Ensign(k)}");
            float flip = k is "sr" or "ss" or "no" ? 0 : .84f;
            Check(tx.Flag(n.Flag) == (768,448,flip) && Png(tx.FlagPng(n.Flag),768,448), "海旗 " + k);
            var mask = flags.Json.GetProperty("zib").GetProperty(k);
            Check(Png(flags.Get(k),512,448) && mask[0].GetSingle() == .5f && mask[1].GetSingle() == .285f, "陆旗 " + k);
            foreach (var t in ships)
            {
                Check(t.Eras is [var e] && e == era && t.Nats is [var nat] && nat == k && SeaShop.About(t).Length > 8, t.Key);
                var p = ShipPack.Open(t);
                var view = p.J.GetProperty("view");
                if (t.Raw.TryGetProperty("livery", out var livery))
                {
                    Check(tx.Paints(t.Key).Contains(livery.GetString()) && tx.Stern(t.Key) != null, t.Name + " 船艉彩绘");
                    var peak = view.GetProperty("pk");
                    Check(peak.GetProperty("i").GetInt32() >= 0 && peak.GetProperty("p").GetArrayLength() == 3, t.Name + " 后桅旗位置");
                }
                else Check(view.GetProperty("en").GetArrayLength() == 4, t.Name + " 船旗位置");
            }
            Console.WriteLine($"{n.Name} {n.Flag}  " + string.Join("、", ships.Select(t => t.Name)));
        }
    }

    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "build") return NewNat.AddFleets("tools/rr/sea.json", "rr", "mk_lem", "se", 4);
        if (args.FirstOrDefault() == "flags") return Flags("rrsea", Nations);
        Registry.Init();
        var db = SeaDb.Get;
        Fleets("rr", 6, ("rc",4), ("rh",4));
        Check(db.NavyOf("rc","rr").Grab > db.NavyOf("rh","rr").Grab && db.Ship["rh_lou"].Mounts.Any(m => m.Gun == "bed"), "接舷与床弩");
        var m = db.Map["rr_4"];
        Check(SeaOpt.Drill(m) && m.Nats.SequenceEqual(Nations) && m.Year == -204, "敖仓推演");
        for (int me = 0; me < 2; me++)
        {
            var c = new SeaMeet { Era = "rr", Map = m.Key, Me = me };
            c.Nat = c.Duo(); c.Fix(31);
            Check(c.Nat[0] == m.Nats[me] && c.Why() == "", "换边 " + c.Why());
        }
        var b = SeaField.Make("rc:rr,rh:rr", m.Key, 31, true, 20);
        Check(b.Ships.Select(s => s.T.Key).Distinct().Count() == 8, "预设配舰应有双方全部八种船型");
        var log = new List<Ev>();
        SeaField.Run(b, 1210, keep:log);
        int shots = log.Count(e => e.T == EvT.HullHit), boards = log.Count(e => e.T == EvT.BoardGo);
        Check(b.Over && shots > 0 && boards > 0, "敖仓交战未结算或未接战");
        Console.WriteLine($"{m.Name} 船身命中 {shots}，接舷 {boards}，" + SeaField.Line(b));
        var sides = string.Join(',', Nations.Select(k => k + ":rr=" + string.Join('+', db.ShipsOf(k,"rr").Select(t => t.Key + "*1"))));
        var all = SeaField.Make(sides + ",ro:rr=ro_5*1,ha:re=ha_lou*1", seed:31, serial:true, min:15);
        Check(all.Ships.Select(s => s.T.Key).Distinct().Count() == 10, "自由配舰与跨代混战");
        SeaField.Run(all, 910);
        Check(all.Over && all.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), "混战未结算");
        Console.WriteLine("跨代四方 " + SeaField.Line(all));
        return 0;
    }
}
