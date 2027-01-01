using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 覆盖冷战和 2000 年代补充兵表，包括自动配兵不一定选到的车辆、直升机和固定翼机。
public static class ModernExtraTest
{
    static readonly (string Nat,string Era,int Count)[] New = [
        ("vf","c6",17),("zf","c8",18),("zi","c8",23),("uf","m0",18),("uq","m0",22)];
    public static readonly (int Index,string Map,int Base,string Era,string A,string B)[] Sites = [
        (153,"运河西岸",91,"c6","vf","vr"),(154,"装甲走廊",92,"c8","zf","zr"),(155,"沙丘遭遇",19,"c8","zi","za"),
        (156,"北方林道",93,"m0","uf","ur"),(157,"沙漠公路",75,"m0","ua","uq"),(158,"城郊交火",94,"m0","ub","uq")];
    static void Check(bool ok,string why) {if(!ok)throw new InvalidDataException(why);}

    public static int Run(string[] args)
    {
        Registry.Init();
        var db=GameDb.Get;var ph=PhysDb.Get;
        int auto=0,hist=0,total=0;
        foreach(var (nat,era,count) in New)
        {
            var n=db.Nat[nat];var kinds=Skirmish.Kinds(nat,era).ToArray();
            Check(db.Nations(era).Any(z=>z.Key==nat) && n.Eras.SequenceEqual([era]) && n.Gens[0]==nat+"_hq" && !string.IsNullOrWhiteSpace(n.Short),nat+" 国家");
            Check(kinds.Length==count && kinds.Select(k=>k.Cls).Distinct().Count()==4 && kinds.Any(k=>k.Hel) && kinds.Any(k=>k.Cls==Cls.Air&&!k.Hel),nat+" 兵表");
            var stock=kinds.ToDictionary(k=>k.Id,_=>0);
            foreach(var k in kinds)
            {
                Check(k.Nat==nat && k.Gen==db.Era[era].Gen && !string.IsNullOrWhiteSpace(k.Tip) && n.Names(k.Id).Distinct().Count()>=16,k.Id+" 年代与说明");
                if(k.Cls==Cls.Inf)
                    Check(k.Arms.Length==k.Men && k.Arms.All(a=>ph.ArmWeapon(a,nat)!=null) && ph.Grenade(nat)!=null,k.Id+" 班组");
                if(k.Cls==Cls.Art)Check(ph.GunOf(k)?.Main!=null && k.Model==nat+"_crw",k.Id+" 炮组");
                if(k.Cls==Cls.Veh)
                {
                    var v=db.Veh[k.Vh];var kit=ph.VehGuns(v.Key);
                    var seats=v.Lay.GetProperty("S");var station=v.Lay.GetProperty("C").GetProperty("w");
                    Check(seats.GetArrayLength()==v.Crew && station.GetArrayLength()==v.W.Length && k.Crew==nat+"_tnk" &&
                        station.EnumerateArray().All(i=>i.GetInt32()>=0 && i.GetInt32()<v.Crew),k.Id+" 乘员位置");
                    Check(kit.Length==v.W.Length && kit.All(f=>f.Main!=null),k.Id+" 车载武器");
                }
                if(k.Cls==Cls.Air)
                {
                    var a=db.Air[k.Ac];
                    Check(ph.AirOf(k.Ac)!=null && a.Hel==k.Hel && k.Pilot==nat+(k.Hel?"_plt":"_jet") &&
                        a.Box.GetProperty("s").GetArrayLength()==a.Lay.GetProperty("S").GetArrayLength(),k.Id+" 飞行员");
                }
            }
            foreach(int funds in new[]{10000,20000})foreach(var (preset,_) in Skirmish.Presets(nat))for(uint seed=1;seed<=24;seed++)
            {
                var a=Skirmish.OpenArmy(nat,era,funds,preset,seed);
                Check(a.Keys.All(stock.ContainsKey) && Skirmish.CostOf(a)<=funds && Skirmish.CountOf(a) is >0 and <=26,nat+" "+preset);
                if(preset is "bal" or "veh")Check(a.Keys.Any(id=>J.B(db.Kind[id].Raw,"mbt")),nat+" 主战坦克");
                foreach(var (key,m) in a)stock[key]+=m;
                auto++;
            }
            var force=stock.Keys.Append(n.Gens[0]).ToArray();
            var b=VehTest.Mk("阿拉曼",37,force.Select((k,i)=>new VehTest.Who(k,0,-320+72*(i%9),200+68*(i/9),3,
                    Form:db.Kind[k].Cls==Cls.Art?Form.Battery:Form.Loose))
                .Append(new VehTest.Who("zr_72",1,0,-360,0)).ToArray());
            for(int i=0;i<3*C.HZ;i++)b.Step();
            Check(force.All(id=>b.Units.Any(u=>u.Kind==id && float.IsFinite(u.X+u.Z))),nat+" 全兵种部署");
            total+=force.Length;
            Check(stock.Values.All(v=>v>0),nat+" 预设漏买 "+string.Join(' ',stock.Where(v=>v.Value==0).Select(v=>v.Key)));
            Console.WriteLine($"{era} {nat} 全部 {force.Length} 队部署，预设买到 {stock.Values.Count(v=>v>0)}/{stock.Count}");
        }
        foreach(var (index,name,source,era,aNat,bNat) in Sites)
        {
            var map=Skirmish.Map(name);var f=Skirmish.Battles(map).Single();
            var d=LandData.Load(map.Path);var original=LandData.Load(Paths.Map(source));
            var view=Pak.Read(File.ReadAllBytes(Path.ChangeExtension(map.Path,".view")));
            var plan=view.Get("PLAN");
            Check(f.Era==era && f.MapId==name && f.Name==name && f.Nat.SequenceEqual([aNat,bNat]),name+" 推演双方");
            Check(map.I==index && d.Id==name && d.N==index && J.S(d.Desc,"n")==name && J.S(d.Desc,"t")==map.Text &&
                J.S(view.Json,"id")==name && plan.Length>32 && plan.AsSpan(8,4).SequenceEqual("WEBP"u8),name+" 地形与预览索引");
            Check(d.Seed==original.Seed && d.Hgt.SequenceEqual(original.Hgt) && d.Code.SequenceEqual(original.Code) &&
                d.Houses.Length==original.Houses.Length && d.Trees.SequenceEqual(original.Trees),name+" 地貌与碰撞");
            var sides=Skirmish.OpenBattle(f,37,10000).Sides;
            Check(sides.Select(s=>s.Nation).SequenceEqual([aNat,bNat]),name+" 推演选兵");
            Check(f.Hyp && !string.IsNullOrWhiteSpace(f.Brief) && f.Map!=null,f.Name+" 复用地图的假想推演");
            if(f.Nat.Contains("uq"))Check(f.Year==2003 && f.Nat[0] is "ua" or "ub" &&
                db.Nat["uq"].Kinds.Where(id=>db.Kind[id].Cls==Cls.Air).All(f.No.Contains),f.Name+" 伊军年代与留场限制");
            for(int q=0;q<2;q++)foreach(var (preset,_) in Skirmish.Presets(f.Nat[q]))for(uint seed=1;seed<=12;seed++)
            {
                var a=Skirmish.HistoricArmy(f,q,seed,10000,preset);
                Check(a.Count>0 && !a.Keys.Intersect(f.No).Any(),f.Name+" 年份装备");hist++;
            }
        }
        Check(hist==1008,"六场推演");
        foreach(var nat in new[]{"xf","xi","xc"})
            Check(db.Nat[nat].Kinds.Select(id=>db.Kind[id]).Where(k=>k.Cls==Cls.Air).All(k=>k.Pilot==nat+"_plt"),nat+" 二战空勤");
        foreach(var nat in new[]{"ua","ub","ur","uc","ya","yb","yr","yc","yk","yp"})
            foreach(var id in db.Nat[nat].Kinds.Append(nat+"_hq"))
            {
                var k=db.Kind[id];
                string suffix=k.Cls switch {Cls.Art=>"_crw",Cls.Gen=>"_hq",Cls.Veh=>"_tnk",Cls.Air=>k.Hel?"_plt":"_jet",_=>"_rif"};
                string file=k.Cls switch {Cls.Veh=>k.Crew,Cls.Air=>k.Pilot,_=>k.Model};
                Check(file==(id is "ua_mar" or "ua_ran" or "ya_mar" or "ya_ran"?id:nat+suffix),id+" 本时代军服");
            }
        Check(ph.VehAa("amxdca")!=null && db.Veh["leclerc"].Crew==3 && db.Veh["amx10p"].Cap==8,"法军车辆");
        Check(ph.Gun("cn90f3")[Rd.Ht]!=null && ph.Gun("cn120")[Rd.Ap]!=null && ph.Gun("cn105fl")[Rd.Ap]!=null,"法军弹药");
        Check(db.Veh["t72m1"].Arm[0]<db.Veh["t72"].Arm[0] && db.Veh["t72m1"].Nv==1 && db.Nat["uq"].Kinds.All(id=>!id.Contains("fpv")),"伊军旧装备");
        Check(ph.ArmWeapon("mas49").Ammo.Key=="c75f" && ph.ArmWeapon("famas").Ammo.Key=="m193" &&
            ph.ArmWeapon("anf1").Ammo.Key=="m80" && ph.ArmWeapon("aa52").Ammo.Key=="c75f","法军步机枪弹药");
        Check(db.Air["mir3b"].Model=="mir3" && ph.AirOf("mir2kd").Guns.Length==0 && ph.AirOf("mir2kd").NBomb==4,"法军攻击机挂载");
        var proc=Path.Combine(Paths.Data,"proc");var pack=Pak.Read(File.ReadAllBytes(Path.Combine(proc,"arm_mx.prc")));
        var meshes=RMesh.Split(pack.Get("M"));var parts=pack.Json.GetProperty("parts").EnumerateArray().ToDictionary(
            e=>(J.S(e,"k"),J.I(e,"q")),e=>meshes[J.I(e,"m")]);
        using var json=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(proc,"arm.json")));
        var alias=json.RootElement.GetProperty("ALIAS");
        foreach(var key in new[]{"mas49","mat49","aa52","anf1","frf1","frf2","famas","apx73","apx89","apilas","mistral"})
        {
            string k=J.S(alias,key);
            Check(k.StartsWith("mx_") && parts[("h_"+k,0)].Tris>parts[(k,0)].Tris && parts[(k,0)].Tris>parts[(k,1)].Tris && parts[(k,1)].Tris>0,key+" 三档手持模型");
        }
        Console.WriteLine($"五套兵表共 {total} 支，开放配兵 {auto} 次，推演配兵 {hist} 次，手持武器 {parts.Count} 档");
        return 0;
    }
}
