using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 这六图没有网页版抽样。地形、通行和模型查成品包，选兵查发布用的登记表。
static class PowderMapsTest
{
    internal static readonly (int Num, string Name, string Era, int Year, string South, string North, int Attack, string Point)[] Maps = [
        (147,"萨尔浒","tyw",1619,"tm","tq",1,"萨尔浒山营地"),
        (148,"特尔恰纳","tyw",1629,"pl","sw",-1,null),
        (149,"库讷斯多夫","syw",1759,"px","sr",0,"俄军主高地"),
        (150,"维拉韦利亚","syw",1762,"ge","ss",0,"河岸炮位"),
        (151,"塔博尔山","nap",1799,"fr","no",-1,null),
        (152,"阿萨耶","nap",1803,"gb","ni",-1,null)
    ];

    internal static void Terrain(LandData d)
    {
        void Check(bool ok, string msg) { if(!ok) throw new InvalidDataException($"{d.Id} {msg}"); }
        var s = new LandState(d);
        Check(d.Hgt.All(float.IsFinite) && d.Trees.Length > 1000 && d.Trunk.Length == d.Trees.Length*3, "地面与植被");
        Check(d.Lakes.Length==0 && d.Forts.Length==0 && d.Sea==null && d.Roads.Length>=3, "地貌残留或道路缺失");
        foreach (var h in d.Houses)
        {
            Check(d.Boxes[h.I].Has(h.X,h.Z) && Math.Abs(d.Bare(h.X,h.Z)-h.By)<2 && !s.Wet(h.X,h.Z), $"房屋 {h.I} 地基");
            for(int i=0; i<4; i++)
            {
                h.World((i%2==0?-.5f:.5f)*h.W,(i<2?-.5f:.5f)*h.D,out var x,out var z);
                Check(!s.Wet(x,z) && Math.Abs(d.Bare(x,z)-h.By)<2, $"房屋 {h.I} 墙角 {i}");
            }
        }
        Check(d.Rivers.Length==(d.Id=="阿萨耶"?2:1), "河道数量");
        foreach (var r in d.Rivers)
            for(float t=0; t<r.L.Len; t+=3)
            {
                var (x,z,_,_) = r.L.Pt(t);
                if(Math.Max(Math.Abs(x),Math.Abs(z))>=d.Radius) continue;
                Check(s.At(x,z) is 3 or 4 && s.Y(x,z)<d.Level(x,z), $"河床断开 {x:f0},{z:f0}");
                if (!d.Fords.Any(f=>Math.Abs(x-f.X)+Math.Abs(z-f.Z)<f.W))
                    Check(s.Wet(x,z)==r.Deep,$"河深与通行不符 {x:f0},{z:f0}");
            }
        foreach(var f in d.Fords)
            Check(s.At(f.X,f.Z)==3 && !s.Wet(f.X,f.Z),"渡口无法涉水");
        foreach(var side in new[]{"ps","pn"})
        {
            var p=d.Desc.GetProperty(side);
            Check(!s.Wet(p[0].GetSingle(),p[1].GetSingle()),"据点落在深水里");
        }
        Check(d.Id switch
        {
            "萨尔浒" => d.Bare(-53,313)>26 && d.Bare(427,69)>40 && d.Fords.Length==1 && d.Rivers[0].Deep,
            "特尔恰纳" => d.Bare(-262,66)>11 && d.Bare(0,95)<6 && !d.Rivers[0].Deep,
            "库讷斯多夫" => d.Houses.Count(h=>h.K=="windmill")==1 && d.Bare(-114,-296)>15 && d.Bare(195,-188)>12 && d.Bare(36,-264)<6,
            "维拉韦利亚" => d.Rivers[0].Deep && d.Fords.Length==1 && d.Bare(-97,-264)>16 && d.Bare(198,-217)>20,
            "塔博尔山" => d.Bare(466,-429)>60 && d.Bare(0,0)<5 && !d.Rivers[0].Deep,
            "阿萨耶" => d.Fords.Length==1 && d.Rivers[0].Deep && !d.Rivers[1].Deep && d.Rivers[0].L.X.All(x=>x<0) && d.Rivers[1].L.X.All(x=>x>0),
            _ => false
        }, "战例地标");
    }

    public static int Run(string[] args)
    {
        int armies=0, failures=0;
        var db=GameDb.Get;
        foreach(var (num,name,era,year,south,north,attack,point) in Maps)
        {
            void Check(bool ok,string msg) { if(!ok) { failures++; Console.WriteLine($"{name} {msg}"); } }
            var d=LandData.Load(Paths.Map(num)); Terrain(d);
            var v=Pak.Read(File.ReadAllBytes(Path.ChangeExtension(Paths.Map(num),".view")));
            Check(d.Id==name && d.N==num && v.Json.GetProperty("id").GetString()==name && v.Get("PLAN").Length==496*496*4,"登记与预览");
            Check(d.Houses.Length>0 && v.Json.GetProperty("recs").GetArrayLength()==d.Houses.Length,"村舍数量");
            foreach(int lod in new[]{0,1})
            {
                var meshes=RMesh.Split(v.Get("H"+lod)); var parts=v.Json.GetProperty("parts"+lod);
                Check(meshes.Length==parts.GetArrayLength() && meshes.All(m=>m.Tris>0),"建筑网格");
                var by=parts.EnumerateArray().Select((p,i)=>(id:p[0].GetInt32(),m:meshes[i])).ToDictionary(p=>p.id,p=>p.m);
                Check(d.Houses.All(h=>by.TryGetValue(h.Rec,out var m) && Math.Abs(m.Min[0]+m.Ext[0]/2-h.X+d.Moved[h.I].X)<4 && Math.Abs(m.Min[2]+m.Ext[2]/2-h.Z+d.Moved[h.I].Z)<4),"建筑模型错位");
            }
            if(args.Contains("terrain")) continue;
            var f=Skirmish.Battles(era).Single(t=>t.Name==name);
            Check(f.Map.I==num && f.Map.Houses==d.Houses.Length && f.Year==year && f.Nat.SequenceEqual([south,north]) && !f.Hyp && !string.IsNullOrWhiteSpace(f.Brief),"历史对阵");
            if(num==148)
            {
                // 旧战术在没有步兵时把两边的骑兵都送回己方地图边缘。查双方主动靠近且实际接战，不约束胜负。
                var sim=new Battle(Skirmish.Build(Skirmish.Historic(f,23))){Serial=true};
                float Center(int team)=>sim.Fac[team].Units.Where(u=>u.Cls==Cls.Cav).Average(u=>u.Z);
                bool Contact()=>sim.Units.Any(u=>u.Cls==Cls.Cav && u.N<u.N0);
                float s0=Center(0), n0=Center(1);
                while(!sim.Over && sim.T<210 && !Contact()) { sim.Step(); sim.Events.Clear(); }
                Check(s0-Center(0)>50 && Center(1)-n0>50 && Contact(),"纯骑兵双方未主动接战");
                Console.WriteLine($"特尔恰纳骑兵首次伤亡 {sim.T:F1} 秒，南北推进 {s0-Center(0):F0}、{Center(1)-n0:F0} 米");
            }
            var game=Skirmish.OpenBattle(f,23,10000);
            foreach(var side in game.Sides) side.Army=db.Nat[side.Nation].Kinds.ToDictionary(k=>k,_=>1);
            var battle=Skirmish.Build(game);
            Check(attack<0 ? battle.Rule==Rule.Meet : battle.Rule==Rule.Hold && battle.Point?.name==point && battle.Factions[attack].Attacker,"攻守目标");
            for(int i=0; i<2; i++)
            {
                string key=f.Nat[i]; var nat=db.Nat[key]; var side=battle.Factions[i];
                Check(side.Nation==key && side.Units.Single(t=>t.Kind==nat.Gens[0]).Name==f.Gens[i],"主将");
                Check(nat.Kinds.All(k=>side.Units.Any(t=>t.Kind==k)),"开放手选缺少兵种");
                foreach(var (preset,_) in Skirmish.Presets(key))
                    for(uint seed=1; seed<=12; seed++)
                    {
                        var hist=Skirmish.HistoricArmy(f,i,seed,10000,preset);
                        Check(hist.Keys.All(k=>nat.Kinds.Contains(k) && !f.No.Contains(k)) && f.Must[i].All(p=>hist.GetValueOrDefault(p.Key)>=p.Value),"历史配兵");
                        if(num==148) Check(hist.Keys.All(k=>db.Kind[k].Cls==Cls.Cav),"特尔恰纳追击战后段只含骑兵");
                        armies++;
                    }
            }
            Console.WriteLine($"m{num} {year} {name}  {south} {f.Gens[0]} 对 {north} {f.Gens[1]}  村舍 {d.Houses.Length}");
        }
        Console.WriteLine($"六张地图，{armies} 次历史配兵，{failures} 项不符"); return failures==0?0:1;
    }
}
