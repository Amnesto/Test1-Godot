using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 中世纪三组阵营。突厥、帖木儿只制陆旗，不编入海军。
public static class SeaMed
{
    static readonly string[] Standards = ["eb","et","hj","hk","lt","lv"];
    static void Check(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }

    static void Engage(string name, string sides, string map = null)
    {
        var battle = SeaField.Make(sides, map, 31, true, 20);
        var log = new List<Ev>();
        SeaField.Run(battle, 1210, keep:log);
        int hits = log.Count(e => e.T == EvT.HullHit), boarding = log.Count(e => e.T == EvT.BoardGo);
        Check(battle.Over && hits > 0 && boarding > 0, name + " 接战与结算");
        Console.WriteLine($"{name} 命中 {hits}，接舷 {boarding}，" + SeaField.Line(battle));
    }

    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "flags") return SeaRr.Flags("medsea", Standards);
        if (args.FirstOrDefault() == "build")
        {
            const string spec = "tools/medieval/sea.json";
            NewNat.AddFleets(spec, "em", "tg_zou", "tg", 5);
            NewNat.AddFleets(spec, "hm", "sg_fir", "sg", 4);
            return NewNat.AddFleets(spec, "lm", "mg_fir", "mg", 4);
        }
        Registry.Init();
        var db = SeaDb.Get;
        SeaRr.Fleets("em",7,("eb",4));
        SeaRr.Fleets("hm",6,("hj",3),("hk",3));
        SeaRr.Fleets("lm",5,("lv",4));
        string root = Path.GetDirectoryName(Paths.Data);
        var land = Pak.Read(File.ReadAllBytes(Path.Combine(root, "shaders","flags.prc")));
        foreach (var (nat,era) in new[] { ("et","em"), ("lt","lm") })
        {
            Check(land.Has(nat) && land.Json.GetProperty("zib").GetProperty(nat)[0].GetSingle() == .5f, nat + " 陆旗");
            Check(!SeaShop.Has(nat,era) && !db.ShipsOf(nat,era).Any() && SeaTex.Get.Ensign(nat) == null &&
                  SeaShop.NoFleet(nat,era).Contains("只收录"), nat + " 仅陆军");
        }
        Check(db.Ship["eb_dro"].Mounts.Any(m => m.Gun == "pot") && db.Ship["hj_fan"].Marines == 50 &&
              db.ShipsOf("hk","hm").All(t => t.L <= 16 && SeaShop.Oars(t) && SeaShop.Old(t)) &&
              SeaShop.Sails(db.Ship["lv_nef"]), "拜占庭火罐、金军渡船、镰仓小舟和威尼斯大帆船");
        foreach (var (map, year, a, b) in new[] { ("em_1",655,"um","eb"), ("hm_0",1161,"sg","hj"), ("lm_4",1416,"lv","ot") })
        {
            var m = db.Map[map]; string era = map[..2];
            Check(m.Year == year && m.Nats.SequenceEqual([a,b]) && !SeaOpt.Drill(m), m.Name + " 年份和双方");
            foreach (int me in new[] { 0,1 })
            {
                var c = new SeaMeet { Era = era, Map = map, Me = me };
                c.Preset(31,false); c.Fix(31);
                Check(c.Nat[0] == m.Nats[me] && c.Why() == "", m.Name + " 换边 " + c.Why());
                foreach (string preset in new[] { "bal","big","lite" })
                    for (int i = 0; i < 2; i++)
                    {
                        var fleet = c.Fill(i,preset,31);
                        var skip = (i == me ? m.No0 : m.No1).Split(',');
                        Check(fleet.Count > 0 && fleet.Keys.All(k => db.Ship[k].Nats.Contains(c.Nat[i]) && !skip.Contains(k)),
                            m.Name + " 配舰 " + preset);
                    }
            }
            Engage(m.Name, $"{a}:{era},{b}:{era}", map);
        }
        Engage("镰仓日本对元朝，自由海战", "hk:hm,mo:hm");
        var sides = string.Join(',',new[] { ("eb","em"), ("hj","hm"), ("hk","hm"), ("lv","lm") }
            .Select(x => x.Item1 + ":" + x.Item2 + "=" +
                string.Join('+',db.ShipsOf(x.Item1,x.Item2).Select(t => t.Key + "*1"))));
        var all = SeaField.Make(sides, seed:31, serial:true, min:15);
        Check(all.Ships.Select(s => s.T.Key).Distinct().Count() == 14, "自选十四型船");
        SeaField.Run(all, 910);
        Check(all.Over && all.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), "四方混战结算");
        Console.WriteLine("四方混战 " + SeaField.Line(all));
        return 0;
    }
}
