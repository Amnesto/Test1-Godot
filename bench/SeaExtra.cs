using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static class SeaExtra
{
    static readonly string[] Nations = ["vf","zf","zi","uf","uq"];
    static void Check(bool ok, string why) { if (!ok) throw new InvalidDataException(why); }

    public static int Run(string[] args)
    {
        if (args.FirstOrDefault() == "flags") return SeaRr.Flags("navextra", Nations, k => k == "uq" ? .46f : 0);
        Registry.Init();
        var db = SeaDb.Get;
        var flags = Pak.Read(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Paths.Data), "shaders", "flags.prc")));
        foreach (var k in Nations)
        {
            var n = db.Navies.Single(t => t.Nat == k);
            var ships = SeaShop.Pool(k, n.Era, false);
            Check(ships.Length == (k == "uq" ? 1 : 2), k + " 船型数");
            Check(n.Flag == (k.EndsWith('f') ? "frC" : k + "E") && SeaTex.Get.Ensign(k) == n.Flag && SeaTex.Get.HasFlag(n.Flag), k + " 船旗");
            Check(flags.Get(k).Length > 100 && flags.Json.GetProperty("zib").TryGetProperty(k, out _) == (k == "uq"), k + " 陆战旗");
            Check(ships.All(t => ShipPack.Open(t).J.GetProperty("view").GetProperty("en").GetArrayLength() == 4), k + " 旗位");
            Console.WriteLine(n.Name + " " + n.Flag + " " + string.Join("、", ships.Select(t => t.Name)));
        }
        foreach (var unit in "wb_tar wd_tar wf_tar wu_tar xu_tar xj_tar ww_noff va_tar vb_tar vf_tar vr_tar vc_tar zi_tar va_noff ua_tar ub_tar uf_tar ur_tar uc_tar uq_tar yk_tar yp_tar ua_noff".Split())
            Check(new FileInfo(Path.Combine(Paths.Data, "units", unit + ".u")).Length > 0, unit + " 甲板水兵资源");
        Check(db.Plane["lynxf"].Look == "lynxf" && ShipPack.Open(ShipPack.AirPath("lynxf")).J.GetProperty("air").GetProperty("marks")
            .EnumerateArray().Any(j => j.GetInt32() == 103), "法国山猫海军机徽");
        Check(db.Ship["zi_osa"].Ssm.Single().Rounds == 4, "黄蜂 II 导弹");
        Check(db.Ship["uq_pb"].Ssm.Length == 0 && db.Ship["uq_pb"].Sam.Length == 0 && db.Ship["uq_pb"].Max == 4, "伊拉克 2003 舰队边界");
        foreach (var (ship, models) in new[] { ("vf_cle", "f8fn etd4"), ("zf_cle", "f8fn sue sue"), ("uf_cdg", "rafm sem sem") })
        {
            var cv = db.Ship[ship];
            Check(cv.Carrier && cv.Air.Select(q => db.Plane[q.Plane].Look).SequenceEqual(models.Split()), ship + " 舰载机");
            foreach (string look in models.Split().Distinct())
            {
                var jet = AirModel.Of(look);
                Check(jet.Jet && jet.HasGear && jet.Folds == (look != "rafm"), look + " 起落架、折翼");
                Check(ShipPack.Open(ShipPack.AirPath(look)).J.GetProperty("air").GetProperty("marks").EnumerateArray().Any(j => j.GetInt32() == 103), look + " 海军三色锚徽");
            }
            SeaAirTest.FrenchDeck(cv);
        }
        foreach (var (key,a,b) in new[] { ("c6_8","vf","vr"), ("c8_10","zf","zi"), ("m0_6","uf","uq") })
        {
            var map = db.Map[key];
            Check(SeaOpt.Drill(map) && map.Nats.SequenceEqual([a,b]), key + " 海图");
            foreach (int side in new[]{0,1}) foreach (var (dist,label) in SeaOpt.Dist)
            {
                var m = new SeaMeet { Map = key, Era = key[..2], Me = side, Dist = dist };
                m.Fix(23);
                Check(m.Why() == "", key + label + " " + m.Why());
                var result = SeaSkirmish.Build(m.Opt(9));
                Check(result.Fleets.All(f => f.Ships.Count > 0), key + " 编成");
            }
            var battle = SeaField.Make(a + ":" + key[..2] + "," + b + ":" + key[..2], key, 47, true, 10);
            SeaField.Run(battle, 610);
            Check(battle.Over && battle.Ships.All(s => float.IsFinite(s.P.X+s.P.Z+s.Str)), key + " 海战未结算");
            Console.WriteLine(key + " " + SeaField.Line(battle));
        }
        return 0;
    }
}

public static partial class SeaAirTest
{
    internal static void FrenchDeck(ShipType carrier)
    {
        var battle = NoGuns(Lay(carrier.Eras[0], null, new At(0,carrier.Key,0,-30000,0,12), new At(1,carrier.Key,0,30000,MathF.PI,12)));
        foreach (var s in battle.Ships) { s.Plan.Fly = true; s.Plan.Act = Act.Launch; s.Plan.Dir = s.P.Dir; s.Plan.Speed = 14; }
        string issue = null;
        Step(battle, 600, b => issue ??= DeckBad(b));
        if (issue != null || battle.Ships.Any(s => s.Air.Launch == 0)) throw new InvalidDataException(carrier.Key + " 起飞检查 " + issue);
        Console.WriteLine(carrier.Key + " 双舰起飞 " + string.Join("/",battle.Ships.Select(s => s.Air.Launch)));
    }
}
