using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 从运行时读回兵表、物理和配兵。在阵形 AI 的真实交战中追踪同一骑手的前后两种武器。
static class PowderTest
{
    static readonly (string Era, string Nat, int Count)[] New = [
        ("tyw","pl",7), ("tyw","tq",6), ("tyw","tm",7), ("syw","sr",8), ("syw","ss",8), ("nap","no",9), ("nap","ni",9)];
    static readonly Dictionary<string,string> Batteries = new() {
        ["pl_art"]="g17", ["tq_art"]="g17", ["tm_art"]="gfol", ["tm_big"]="g17",
        ["sr_art"]="g12", ["sr_ein"]="gein", ["ss_art"]="g12",
        ["no_art"]="g12", ["no_light"]="g8", ["ni_art"]="g12", ["ni_light"]="g8"
    };

    public static int Run(string[] args)
    {
        int fail=0, armies=0;
        void Check(bool ok, string msg) { if (!ok) { fail++; Console.WriteLine("不符  "+msg); } }
        var db=GameDb.Get; var ph=PhysDb.Get;
        foreach(var (era,nat,count) in New)
        {
            var n=db.Nat[nat]; var k=Skirmish.Kinds(nat,era).ToArray();
            Check(Skirmish.Nations(era).Any(t=>t.Key==nat) && n.Eras.SequenceEqual([era]) && k.Length==count,nat+" 时代与兵表");
            Check(k.Any(u=>u.Cls==Cls.Inf) && k.Any(u=>u.Cls==Cls.Cav) && k.Any(u=>u.Cls==Cls.Art),nat+" 步骑炮");
            Check(n.Gens[0]==nat+"_gen" && n.Gens.Length>=3 && n.Gens.Distinct().Count()==n.Gens.Length,nat+" 将领");
            foreach(var u in k.Append(db.Kind[n.Gens[0]]))
            {
                var p=ph.Of(u);
                Check(u.Model==u.Id && u.Nat==nat && p.Melee>=0,u.Id+" 模型与近战");
                if(u.Cls==Cls.Gen) continue;
                Check(u.Cost>0 && u.Men>0 && n.Names(u.Id).Distinct().Count()>=16 && !string.IsNullOrWhiteSpace(u.Tip),u.Id+" 番号与造价");
                if(u.Cls!=Cls.Art)
                {
                    Check((p.Weapon>=0)==(u.Range>0 || u.Pil>0),u.Id+" 手持武器");
                    continue;
                }
                var gun=ph.GunOf(u);
                Check(gun?.Gun?.Key==Batteries[u.Id] && gun[Rd.Ball]!=null && gun[Rd.Can]!=null,u.Id+" 火炮与霰弹");
                if(u.Id=="sr_ein")
                    Check(u.Mix.shell==.65f && gun[Rd.Shell]?.Ammo.Burst>=0,u.Id+" 爆炸弹");
                else Check(u.Mix.ball==1 && gun[Rd.Ball].Ammo.Burst<0,u.Id+" 实心弹");
                if(gun.Gun.Key=="g17")
                    Check(MathF.Abs(gun.Gun.Cal-.11f)<1e-6f && gun[Rd.Ball].Ammo.M==4.4f && gun[Rd.Ball].Ammo.V0==393 &&
                        gun[Rd.Shell]==null && ph.Bursts[gun[Rd.Can].Ammo.Burst].BallN==90,u.Id+" 十七世纪野战炮");
            }
            var stock=k.ToDictionary(t=>t.Id,_=>0);
            int[] bal=new int[3];
            foreach(var (preset,_) in Skirmish.Presets(nat))
                for(uint seed=1;seed<=24;seed++)
                {
                    var a=Skirmish.OpenArmy(nat,era,10000,preset,seed);
                    Check(a.Keys.All(n.Kinds.Contains) && Skirmish.CostOf(a)<=10000 && Skirmish.CountOf(a) is >0 and <=16,nat+" "+preset+" 配兵"); armies++;
                    foreach(var (key,value) in a)
                    {
                        stock[key]+=value;
                        if(preset=="bal") bal[db.Kind[key].Cls switch { Cls.Inf=>0, Cls.Cav=>1, _=>2 }]+=value;
                    }
                }
            Check(stock.Values.All(i=>i>0),nat+" 预设选兵");
            Console.WriteLine($"{era} {n.Short} 均衡预设步骑炮均值 "+string.Join("/",bal.Select(b=>(b/24f).ToString("0.0")))+"  "+string.Join(" ",stock.Select(z=>$"{z.Key}×{z.Value}")));
        }
        string Weapon(string id) => ph.Weapons[ph.Of(db.Kind[id]).Weapon].Key;
        string Melee(string id) => ph.Melees[ph.Of(db.Kind[id]).Melee].Key;
        Check(Weapon("tq_ha")=="bow_hq" && Weapon("tq_bow")=="bow_qing","八旗骑弓与步弓");
        Check(Weapon("tm_san")=="hgon3" && Weapon("tm_shot")=="arq_c" && Weapon("tq_shot")=="arq_c","三眼铳与鸟铳");
        Check(Weapon("no_jan")=="mus18" && Melee("no_jan")=="sabre" && Weapon("no_new")=="mus18" && Melee("no_new")=="bayo","奥斯曼耶尼切里与新军");
        Check(new[]{"ni_line","ni_gren"}.All(id=>Weapon(id)=="mus18" && Melee(id)=="bayo" && ph.Bodies[ph.Of(db.Kind[id]).Body].Man.Key=="cloth") && Weapon("ni_shot")=="arq_c","马拉塔欧训步兵与火绳枪手");
        var mix=new Skirmish.Options { Map=Skirmish.Map("特尔恰纳") };
        foreach(var (era,nat,_) in New)
            mix.Sides.Add(new Skirmish.Side{Nation=nat,Era=era,Army=db.Nat[nat].Kinds.ToDictionary(k=>k,_=>1)});
        var game=Skirmish.Build(mix);
        Check(game.Rule==Rule.Brawl && game.Factions.Count==7 && game.Factions.All(f=>db.Nat[f.Nation].Kinds.All(k=>f.Units.Any(u=>u.Kind==k)) && f.Units.All(u=>!string.IsNullOrWhiteSpace(u.Name))),"七军混战与自选全兵表");

        var hus=db.Kind["pl_hus"]; var p1=ph.Of(hus); var lance=ph.Melees[p1.Melee2];
        Check(hus.Lance && Melee(hus.Id)=="sabre" && lance.Key=="kopiaC" && lance.Charge && lance.FullReach && lance.Reach==3.95f,"翼骑兵长骑枪、马刀");
        Check(new[]{"lanceC","lanceLC","spHC","kontosC"}.All(id=>!ph.MeleeBy[id].FullReach),"旧骑枪保留既有出手距离");
        var duel=Skirmish.OpenBattle(Skirmish.Battles("tyw").Single(f=>f.Name=="特尔恰纳"),23,10000);
        duel.Sides[0].Army=new(){["pl_hus"]=2}; duel.Sides[1].Army=new(){["sw_cav"]=2};
        if(args.Contains("mixed")) { duel.Sides[0].Army["pl_musk"]=1; duel.Sides[1].Army["sw_musk"]=1; }
        var battle=new Battle(Skirmish.Build(duel)){ Serial=true };
        var riders=battle.Units.Where(u=>u.Kind==hus.Id).ToArray();
        HashSet<int> charged=[], switched=[]; float first=0, later=0;
        while(!battle.Over && battle.T<600 && switched.Count<10)
        {
            battle.Step(); battle.Events.Clear();
            foreach(var u in riders) foreach(var hit in u.Out.Blows)
            {
                if(hit.Foe<0) continue;
                var m=battle.M;
                float d=M0.Hyp(m.Px[hit.Man]-m.Px[hit.Foe],m.Pz[hit.Man]-m.Pz[hit.Foe]);
                if(hit.Mel==p1.Melee2 && hit.VClose>0) { charged.Add(hit.Man); first=MathF.Max(first,d); }
                if(hit.Mel==p1.Melee && charged.Contains(hit.Man)) { switched.Add(hit.Man); later=MathF.Max(later,d); }
            }
        }
        Check(switched.Count>0 && first>3.4f && first<=lance.Reach && later<=2.7f,"翼骑兵首次出枪及同一骑手换刀距离");
        Console.WriteLine($"翼骑兵交战 {battle.T:F1} 秒，{charged.Count} 人出枪，{switched.Count} 人随后换刀，最远 {first:F3} 米、{later:F3} 米");
        Console.WriteLine($"火药时代七国陆战，{armies} 次配兵，{fail} 项不符"); return fail>0?1:0;
    }
}
