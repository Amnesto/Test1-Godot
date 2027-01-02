using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

static class RrMapsTest
{
    // 楚汉与三国的地图从本地素材生成，没有网页样本。用实物位置与河道几何独立核对地面。
    public static void Terrain(LandData d)
    {
        void Require(bool ok, string what) { if (!ok) throw new InvalidDataException($"{d.Id} {what}"); }
        Require(d.Hgt.All(float.IsFinite) && d.Trees.Length>1000 && d.Trunk.Length==d.Trees.Length*3, "地面或植被缺失");
        foreach (var h in d.Houses)
            Require(d.Boxes[h.I].Has(h.X,h.Z) && Math.Abs(d.Bare(h.X,h.Z)-h.By)<2, $"房屋 {h.I} 地基或碰撞盒错位");
        var r=d.Rivers.Single(); var s=new LandState(d);
        Require(d.Id switch
        {
            "彭城" => d.Fords.Length==1 && r.Deep,
            "垓下" => d.Forts.Single().Name=="楚军营垒" && !r.Deep,
            "夷陵" => d.Forts.Single().Name=="蜀军前营" && r.Deep && d.Fords.Length==0,
            "街亭" => d.Forts.Length==0 && !r.Deep && d.Bare(54,271)>38,
            _ => false
        }, "营垒与河道");
        foreach (var ford in d.Fords) Require(s.At(ford.X,ford.Z)==3 && !s.Wet(ford.X,ford.Z),"浅滩无法通过");
        for (float t=0;t<r.L.Len;t+=3)
        {
            var (x,z,_,_)=r.L.Pt(t); if (Math.Max(Math.Abs(x),Math.Abs(z))>=d.Radius) continue;
            Require(s.At(x,z) is 3 or 4 && s.Y(x,z)<d.Level(x,z),$"河床断开 {x:f0},{z:f0}");
            if (!d.Fords.Any(f=>Math.Abs(x-f.X)+Math.Abs(z-f.Z)<f.W))
                Require(s.Wet(x,z)==r.Deep,$"水深与通行不符 {x:f0},{z:f0}");
        }
    }
    public static int Run(string[] args)
    {
        int fail=0, armies=0;
        void Check(bool ok, string msg) { if (!ok) { fail++; Console.WriteLine("不符  " + msg); } }
        var db=GameDb.Get;
        Check(db.Era["re"].Name=="罗马帝国" && db.Nat["ha"].Eras.Contains("re"), "汉朝与年代名");
        foreach (string nat in new[]{"rc","rh"})
        {
            var n=db.Nat[nat]; var k=Skirmish.Kinds(nat,"rr").ToArray();
            Check(n.Eras.SequenceEqual(["rr"]) && k.Length==7 && k.Count(q=>q.Cls==Cls.Cav)==2,nat+" 兵表");
            foreach(var u in k.Append(db.Kind[n.Gens[0]]))
            {
                var p=PhysDb.Get.Of(u);
                Check(u.Model==u.Id && u.Id.StartsWith(nat+"_") && p.Melee>=0 && (p.Weapon>=0)==(u.Range>0),u.Id+" 装备");
                if (u.Cls!=Cls.Gen) Check(u.Cost>0 && n.Names(u.Id).Length>=16,u.Id+" 番号与造价");
            }
        }
        foreach (string name in new[]{"彭城","垓下"})
        {
            bool camp=name=="垓下";
            var f=Skirmish.Battles("rr").Single(q=>q.Name==name); var m=f.Map; var d=LandData.Load(m.Path);
            var view=Pak.Read(File.ReadAllBytes(Path.ChangeExtension(m.Path,".view")));
            Check(f.Year==(camp?-202:-205) && f.Nat.SequenceEqual(["rc","rh"]) && !f.Hyp,name+" 年代与对阵");
            Check(d.N==m.I && d.Id==name && view.Json.GetProperty("id").GetString()==name && view.Get("PLAN").Length==496*496*4,name+" 登记与预览");
            Terrain(d);
            Check(d.Houses.Length==m.Houses && m.Houses>0,name+" 村舍数量");
            foreach(int q in new[]{0,1})
            {
                var mesh=RMesh.Split(view.Get("H"+q)); var parts=view.Json.GetProperty("parts"+q);
                Check(mesh.Length==parts.GetArrayLength() && mesh.All(p=>p.Tris>0),name+" 网格");
                var by=parts.EnumerateArray().Select((p,i)=>(id:p[0].GetInt32(),m:mesh[i])).ToDictionary(p=>p.id,p=>p.m);
                Check(d.Houses.All(h=>by.TryGetValue(h.Rec,out var t) && Math.Abs(t.Min[0]+t.Ext[0]/2-h.X+d.Moved[h.I].X)<4 && Math.Abs(t.Min[2]+t.Ext[2]/2-h.Z+d.Moved[h.I].Z)<4),name+" 村舍位置");
            }
            var o=Skirmish.OpenBattle(f,23,10000); var b=Skirmish.Build(o);
            Check(b.Rule==(camp?Rule.Hold:Rule.Meet) && b.Point?.name==(camp?"楚军营垒":null) && b.Factions[1].Attacker==camp,name+" 攻守");
            for(int side=0;side<2;side++)
            {
                var fac=b.Factions[side]; string nat=f.Nat[side];
                Check(fac.Nation==nat && fac.Units.Single(u=>u.Kind==nat+"_gen").Name==f.Gens[side] && fac.Units.All(u=>!string.IsNullOrEmpty(u.Name)),name+" 将领与番号");
                Console.WriteLine($"{m.File} {name} {f.Gens[side]}  {fac.Units.Count-1} 队，{fac.Units.Sum(u=>u.Men)} 人，花费 {Skirmish.CostOf(o.Sides[side].Army)}");
                foreach(var (preset,_) in Skirmish.Presets(nat))
                    for(uint seed=1;seed<=12;seed++)
                    {
                        var old=Skirmish.HistoricArmy(f,side,seed,10000,preset);
                        Check(old.Keys.All(k=>!f.No.Contains(k)) && f.Must[side].All(k=>old.TryGetValue(k.Key,out int n) && n>=k.Value), name+" 史实编成");
                        foreach(var a in new[]{old,Skirmish.OpenArmy(nat,"rr",10000,preset,seed)})
                        {
                            Check(a.Keys.All(k=>db.Nat[nat].Kinds.Contains(k)) && Skirmish.CostOf(a)<=10000 && Skirmish.CountOf(a) is >0 and <=16,name+" "+preset+" 配兵");
                            armies++;
                        }
                    }
            }
        }
        var mix=new Skirmish.Options { Map=Skirmish.Map("彭城") };
        foreach (string n in new[]{"rc","rh","ha"}) mix.Sides.Add(new Skirmish.Side{ Nation=n,Era=n=="ha"?"re":"rr" });
        var game=Skirmish.Build(mix);
        Check(game.Rule==Rule.Brawl && game.Factions.Count==3 && game.Factions.All(f=>f.Units.All(u=>u.Kind.StartsWith(f.Nation+"_"))),"三军混战");
        Console.WriteLine($"楚汉陆战 2 张地图，{armies} 次配兵，{fail} 项不符"); return fail>0?1:0;
    }
}
