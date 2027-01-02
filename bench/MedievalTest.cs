using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 兵表、装备、对阵和地图都从打包后的实物读取。
static class MedievalTest
{
    static readonly (string Era, string Nation, int Count)[] New = [
        ("em","eb",6), ("em","et",5), ("hm","hj",6), ("hm","hk",5), ("lm","lt",6), ("lm","lv",6)];
    public static readonly (int Num, string Name, string Era, int Year, string South, string North, string Point)[] Maps = [
        (142,"突袭阴山","em",630,"tg","et","颉利牙帐"), (143,"雅尔穆克","em",636,"um","eb",null),
        (144,"郾城","hm",1140,"sg","hj",null), (145,"博多湾","hm",1274,"hk","mo","祖原山"),
        (146,"安卡拉","lm",1402,"ot","lt",null)];

    // 新作战场无网页采样，独立核验地基、可通行区、河床连续性和关键地貌。
    public static void Terrain(LandData d)
    {
        void Must(bool ok, string what) { if(!ok) throw new InvalidDataException($"{d.Id} {what}"); }
        var s=new LandState(d);
        Must(d.Hgt.All(float.IsFinite) && d.Trees.Length>1000 && d.Trunk.Length==d.Trees.Length*3 && d.Forts.Length==0,"地面、植被和工事");
        foreach(var h in d.Houses) Must(d.Boxes[h.I].Has(h.X,h.Z) && Math.Abs(d.Bare(h.X,h.Z)-h.By)<2 && !s.Wet(h.X,h.Z),$"地基 {h.I}");
        var r=d.Rivers.Single();
        for(float t=0;t<r.L.Len;t+=3)
        {
            var (x,z,_,_)=r.L.Pt(t);
            if(Math.Max(Math.Abs(x),Math.Abs(z))>=d.Radius) continue;
            Must(s.At(x,z) is 3 or 4 && s.Y(x,z)<d.Level(x,z),$"河床 {x:f0},{z:f0}");
            if(d.Sea==null || z>-465) Must(s.Wet(x,z)==r.Deep,$"涉渡 {x:f0},{z:f0}");
        }
        Must(d.Id switch {
            "突袭阴山"=>d.Bare(-428,96)>42 && d.Bare(269,200)>38 && !r.Deep,
            "雅尔穆克"=>r.Deep && d.Bare(-240,29)>25,
            "郾城"=>!r.Deep && d.Bare(0,0)<5,
            "博多湾"=>d.Sea.HasValue && d.Bare(64,-217)>24 && s.Wet(0,-551) && d.Level(0,-551)==0 && !s.Wet(0,-425),
            "安卡拉"=>!r.Deep && d.Bare(-90,367)>18 && d.Bare(0,0)<5,
            _=>false
        },"战场地貌");
    }

    public static int Run(string[] args)
    {
        int fail=0, armies=0;
        void Check(bool ok, string msg) { if (!ok) { fail++; Console.WriteLine("不符  " + msg); } }
        var db=GameDb.Get; var ph=PhysDb.Get;
        foreach(var (era,nat,count) in New)
        {
            var n=db.Nat[nat]; var k=Skirmish.Kinds(nat,era).ToArray();
            Check(Skirmish.Nations(era).Any(t=>t.Key==nat) && n.Eras.SequenceEqual([era]) && k.Length==count && k.Any(q=>q.Cls==Cls.Cav),nat+" 年代与兵表");
            Check(n.Gens[0]==nat+"_gen" && n.Gens.Length>=3 && n.Gens.Distinct().Count()==n.Gens.Length,nat+" 将领");
            foreach (var u in k.Append(db.Kind[n.Gens[0]]))
            {
                var p=ph.Of(u);
                Check(u.Model==u.Id && u.Nat==nat && p.Melee>=0 && (p.Weapon>=0)==(u.Range>0),u.Id+" 装备");
                if(u.Cls==Cls.Gen) continue;
                var names=n.Names(u.Id);
                Check(u.Cost>0 && u.Men>0 && names.Distinct().Count()>=16 && !string.IsNullOrWhiteSpace(u.Tip),u.Id+" 番号与造价");
            }
            var stock=k.ToDictionary(t=>t.Id,_=>0);
            foreach (var (preset,_) in Skirmish.Presets(nat))
                for(uint seed=1;seed<=24;seed++)
                {
                    var a=Skirmish.OpenArmy(nat,era,10000,preset,seed);
                    if(preset=="bal" && nat is "et" or "lt")
                        Check(a.Sum(k=>db.Kind[k.Key].Cls==Cls.Cav?k.Value*db.Kind[k.Key].Cost:0)>6000,nat+" 均衡预设以骑兵为主");
                    Check(a.Keys.All(n.Kinds.Contains) && Skirmish.CostOf(a)<=10000 && Skirmish.CountOf(a) is >0 and <=16,nat+" "+preset+" 配兵"); armies++;
                    foreach(var pair in a) stock[pair.Key]+=pair.Value;
                }
            Check(stock.Values.All(i=>i>0),nat+" 预设选兵");
            Console.WriteLine($"{era} {n.Short} "+string.Join(" ",stock.Select(k=>$"{k.Key}×{k.Value}")));
        }
        foreach (string key in new[]{"hk_ha","hk_bow"})
        {
            bool rider=key=="hk_ha"; var u=db.Kind[key]; var p=ph.Of(u); var w=ph.Weapons[p.Weapon];
            Check(w.Key==(rider?"bow_hy":"bow_yumi") && w.Ammo.Key=="bow_yumi" && w.Clip=="bow" && u.Set==(rider?"hbw":"bow"),key+" 和弓武器、箭矢与动作");
            Check(w.MuzzleY==(rider?2:1.4f) && ph.Melees[p.Melee].Key=="kata",key+" 出箭高度与佩刀");
        }
        Check(ph.Melees[ph.Of(db.Kind["hk_nag"]).Melee].Key=="nagi" && ph.Melees[ph.Of(db.Kind["hk_spr"]).Melee].Key=="sp2","镰仓薙刀和长矛");
        var mix=new Skirmish.Options { Map=Skirmish.Map("图尔") };
        foreach(var (era,nat,_) in New) mix.Sides.Add(new Skirmish.Side{Nation=nat,Era=era});
        var game=Skirmish.Build(mix);
        Check(game.Rule==Rule.Brawl && game.Factions.Count==6 && game.Factions.All(f=>f.Units.All(u=>u.Kind.StartsWith(f.Nation+"_") && !string.IsNullOrWhiteSpace(u.Name))),"六军混战");
        foreach(var (num,name,era,year,south,north,point) in Maps)
        {
            var f=Skirmish.Battles(era).Single(x=>x.Name==name); var m=f.Map;
            var d=LandData.Load(m.Path); var view=Pak.Read(File.ReadAllBytes(Path.ChangeExtension(m.Path,".view")));
            Check(f.Year==year && f.Nat.SequenceEqual([south,north]) && !f.Hyp && !string.IsNullOrWhiteSpace(f.Brief),name+" 史实对阵");
            Check(d.Id==name && d.N==num && m.I==num && view.Json.GetProperty("id").GetString()==name && view.Get("PLAN").Length==496*496*4,name+" 登记与预览");
            Terrain(d);
            Check(d.Houses.Length==m.Houses && m.Houses>0 && view.Json.GetProperty("recs").GetArrayLength()==m.Houses,name+" 村舍");
            foreach(int lod in new[]{0,1})
            {
                var meshes=RMesh.Split(view.Get("H"+lod)); var parts=view.Json.GetProperty("parts"+lod);
                Check(meshes.Length==parts.GetArrayLength() && meshes.All(t=>t.Tris>0),name+" 网格");
                var by=parts.EnumerateArray().Select((p,i)=>(id:p[0].GetInt32(),mesh:meshes[i])).ToDictionary(p=>p.id,p=>p.mesh);
                Check(d.Houses.All(h=>by.TryGetValue(h.Rec,out var t) && Math.Abs(t.Min[0]+t.Ext[0]/2-h.X+d.Moved[h.I].X)<4 && Math.Abs(t.Min[2]+t.Ext[2]/2-h.Z+d.Moved[h.I].Z)<4),name+" 村舍位置");
            }
            var o=Skirmish.OpenBattle(f,23,10000);
            foreach(var side in o.Sides) side.Army=db.Nat[side.Nation].Kinds.ToDictionary(k=>k,_=>1);
            var b=Skirmish.Build(o);
            Check(point==null ? b.Rule==Rule.Meet : b.Rule==Rule.Hold && b.Point?.name==point && b.Factions[0].Attacker,name+" 攻守");
            for(int q=0;q<2;q++)
            {
                var side=b.Factions[q]; string nat=f.Nat[q];
                Check(side.Nation==nat && side.Units.Single(u=>u.Kind==nat+"_gen").Name==f.Gens[q] && side.Units.All(u=>!string.IsNullOrWhiteSpace(u.Name)),name+" 将领与番号");
                Check(db.Nat[nat].Kinds.All(k=>side.Units.Any(t=>t.Kind==k)),name+" 自选全兵表");
                foreach (var (preset,_) in Skirmish.Presets(nat))
                    for(uint seed=1;seed<=12;seed++)
                    {
                        var a=Skirmish.HistoricArmy(f,q,seed,10000,preset);
                        Check(a.Keys.All(k=>!f.No.Contains(k)) && f.Must[q].All(k=>a.TryGetValue(k.Key,out int n) && n>=k.Value),name+" 历史回归编成"); armies++;
                    }
            }
            Console.WriteLine($"{m.File} {year} {name} {f.Gens[0]} 对 {f.Gens[1]}  {d.Houses.Length} 处村舍");
        }
        Console.WriteLine($"中世纪六国陆战，{armies} 次配兵，{fail} 项不符"); return fail>0?1:0;
    }
}
