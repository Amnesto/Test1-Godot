using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static class SeaRe
{
    static readonly string[] Nations = ["rw", "rl", "rd"];
    static void Check(bool ok, string what) { if (!ok) throw new InvalidDataException(what); }

    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "build") return NewNat.AddFleets("tools/re/sea.json", "re", "ha_fir", "ha", 4);
        if (args.FirstOrDefault() == "flags") return SeaRr.Flags("resea", Nations);
        Registry.Init();
        var db = SeaDb.Get;
        SeaRr.Fleets("re", 7, ("rw",4), ("rl",4), ("rd",5));
        Check(db.Ship["rw_lou"].Mounts.Any(m => m.Gun == "tre") &&
              db.Ship["rl_lou"].Mounts.Any(m => m.Gun == "bed") &&
              db.Ship["rd_fir"].FireShip, "魏抛石、蜀床弩、吴火船");
        var chi = db.Map["re_3"];
        Check(chi.Year == 208 && chi.Nats is ["ha","ha"] && chi.Flags is ["suE","caoE"], "赤壁双方和旗号");
        Check(db.NavyOf("rs","in").Flag == "ruE" && db.ShipsOf("rs","in").Count() == 4, "俄国舰队");
        foreach (var (map, year, first) in new[] { ("re_4",223,"rw"), ("re_5",222,"rl") })
        {
            var m = db.Map[map];
            Check(m.Year == year && m.Nats.SequenceEqual([first,"rd"]) && SeaOpt.Drill(m) &&
                  SeaOpt.When(m).Contains("假想推演"), m.Name + " 推演双方与年份");
            foreach (int me in new[] {0,1})
            {
                var c = new SeaMeet { Era = "re", Map = map, Me = me };
                c.Nat = c.Duo(); c.Fix(22);
                Check(c.Nat[0] == m.Nats[me] && c.Why() == "", m.Name + " 换边 " + c.Why());
                foreach (string pre in new[] {"bal","big","lite"})
                    for (int side = 0; side < 2; side++)
                    {
                        var fleet = c.Fill(side, pre, 22);
                        Check(fleet.Count > 0 && fleet.Keys.All(k => db.Ship[k].Nats.Contains(c.Nat[side])), m.Name + " 配舰 " + pre);
                    }
            }
            var b = SeaField.Make(first + ":re,rd:re", map, 22, true, 20);
            Check(b.Ships.Select(s => s.T.Key).Distinct().Count() == 9, m.Name + " 均衡配舰");
            var log = new List<Ev>();
            SeaField.Run(b, 1210, keep:log);
            int hits = log.Count(e => e.T == EvT.HullHit), boarding = log.Count(e => e.T == EvT.BoardGo);
            Check(b.Over && hits > 0 && boarding > 0, m.Name + " 接战与结算");
            Console.WriteLine($"{m.Name} 命中 {hits}，接舷 {boarding}，" + SeaField.Line(b));
        }
        string sides = string.Join(',', Nations.Select(n => n + ":re=" +
            string.Join('+',db.ShipsOf(n,"re").Select(t => t.Key + "*1"))));
        var all = SeaField.Make(sides + ",ha:re=ha_dou*1", seed:22, serial:true, min:15);
        Check(all.Ships.Select(s => s.T.Key).Distinct().Count() == 14, "汉与魏蜀吴自由配舰");
        SeaField.Run(all, 910);
        Check(all.Over && all.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), "四方混战结算");
        Console.WriteLine("四方混战 " + SeaField.Line(all));
        return 0;
    }
}
