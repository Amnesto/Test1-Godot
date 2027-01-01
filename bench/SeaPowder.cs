using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static class SeaPowder
{
    static readonly (string era, string nation)[] New = [
        ("tyw","pl"), ("tyw","tq"), ("tyw","tm"), ("syw","sr"), ("syw","ss"), ("nap","no"), ("nap","ni")
    ];

    static void Check(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }
    static void Fight(string label, string sides, string map = null)
    {
        var b = SeaField.Make(sides, map, 31, true, 20);
        var log = new List<Ev>();
        SeaField.Run(b, 1210, keep:log);
        int hits = log.Count(e => e.T == EvT.HullHit);
        Check(b.Over && hits > 0 && b.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), label + " 海战未接敌或未结算");
        Console.WriteLine($"{label} 船身命中 {hits}，" + SeaField.Line(b));
    }

    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "flags") return SeaRr.Flags("powdersea", New.Select(q => q.nation).ToArray());
        if (args.FirstOrDefault() == "build")
        {
            const string spec = "tools/powder/sea.json";
            NewNat.AddFleets(spec, "tyw", "nd_mer", "nd", 2);
            NewNat.AddFleets(spec, "syw", "ge_32", "ge", 3);
            return NewNat.AddFleets(spec, "nap", "am_gun", "am", 9);
        }
        Registry.Init();
        var db = SeaDb.Get;
        SeaRr.Fleets("tyw",9,("pl",3),("tq",3),("tm",5));
        SeaRr.Fleets("syw",6,("sr",4),("ss",4));
        SeaRr.Fleets("nap",9,("no",5),("ni",3));
        Check(db.Ship["tm_fir"].FireShip && db.Ship["tq_sha"].Dr < 1.5f && db.Ship["pl_gal"].Bats.Length > 0, "明军火船、清军沙船、波兰盖伦");
        Check(db.ShipsOf("ni","nap").All(t => t.L <= 28) && db.Ship["no_80"].Bats.Sum(t => 2*t.N) == 80, "马拉塔沿海船和奥斯曼主力舰");
        Check(db.Map["nap_2"].Nats is ["gb","fr"] && db.Map["tyw_1"].Nats is ["sw",""] && db.Map["syw_2"].Nats is ["px",""], "特拉法加、丹麦和瑞典的旧预设");
        var traf = new SeaMeet { Era = "nap", Map = "nap_2" };
        traf.Preset(31,false);
        Check(traf.Members(1).SequenceEqual(["fr","ep"]), "特拉法加沿用拿破仑时代的西班牙舰队");
        foreach (var (map, year, a, b) in new[] { ("tyw_2",1627,"pl","sw"), ("tyw_3",1633,"tm","nd"),
            ("syw_3",1762,"ss","ge"), ("nap_3",1807,"ru","no") })
        {
            var m = db.Map[map]; string era = m.Eras.Single();
            Check(m.Year == year && m.Nats.SequenceEqual([a,b]) && SeaOpt.Drill(m) == (map == "syw_3"), m.Name + " 年份和双方");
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
            Fight(m.Name, $"{a}:{era},{b}:{era}", map);
        }
        Fight("清军对明军", "tq:tyw,tm:tyw");
        Fight("俄国对普鲁士", "sr:syw,px:syw");
        Fight("印度对英国轻舰", "ni:nap,gb:nap=b_brg*3+bf*2");
        var sides = string.Join(',', New.Select(q => q.nation + ":" + q.era + "=" +
            string.Join('+',db.ShipsOf(q.nation,q.era).Select(t => t.Key + "*1"))));
        var all = SeaField.Make(sides, seed:31, serial:true, min:15);
        Check(all.Ships.Select(s => s.T.Key).Distinct().Count() == 27, "自选二十七型船");
        SeaField.Run(all, 910);
        Check(all.Over && all.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), "七方混战结算");
        Console.WriteLine("七方混战 " + SeaField.Line(all));
        return 0;
    }
}
