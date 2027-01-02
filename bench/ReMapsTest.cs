using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

static class ReMapsTest
{
    public static int Run(string[] args)
    {
        int fail=0, armies=0;
        void Check(bool ok, string msg) { if (!ok) { fail++; Console.WriteLine("不符  " + msg); } }
        var db=GameDb.Get; var ph=PhysDb.Get;
        var nations=Skirmish.Nations("re").Select(q=>q.Key).ToArray();
        Check(db.Era["re"].Name=="罗马帝国" && new[]{"ri","ha","pa","de","xn","ga","rw","rl","rd"}.All(nations.Contains),"新旧国家");
        Check(Skirmish.Battles("re").Take(5).Select(q=>q.Name).SequenceEqual(["漠北之战","卡莱","阿莱西亚","条顿堡森林","伊狄斯塔维索"]),"旧战例编号");
        foreach (string nat in new[]{"rw","rl","rd","ri"})
        {
            var n=db.Nat[nat]; var k=Skirmish.Kinds(nat,"re").ToArray();
            Check(n.Eras.SequenceEqual(["re"]) && k.Length==7 && k.Any(q=>q.Cls==Cls.Cav),nat+" 兵表");
            foreach (var u in k.Append(db.Kind[n.Gens[0]]))
            {
                var p=ph.Of(u);
                Check(u.Model==u.Id && u.Nat==nat && p.Melee>=0 && (p.Weapon>=0)==(u.Range>0 || u.Pil>0),u.Id+" 装备");
                if (u.Cls!=Cls.Gen) Check(u.Cost>0 && n.Names(u.Id).Length>0,u.Id+" 番号与造价");
            }
            foreach (var (preset,_) in Skirmish.Presets(nat))
                for(uint seed=1;seed<=12;seed++)
                {
                    var a=Skirmish.OpenArmy(nat,"re",10000,preset,seed);
                    Check(a.Keys.All(n.Kinds.Contains) && Skirmish.CostOf(a)<=10000 && Skirmish.CountOf(a) is >0 and <=16,nat+" "+preset+" 配兵"); armies++;
                }
        }
        var eq=db.Kind["ri_eq"]; var aux=db.Kind["ri_cav"]; var me=ph.Of(eq); var ma=ph.Of(aux);
        Check(eq.Men==30 && aux.Men==54 && me.Body==ma.Body && me.Melee==ma.Melee && me.Melee2==ma.Melee2,"军团骑兵与辅助骑兵");
        Check(db.Kind["ro_pri"].Model=="ro_pri" && !db.Kind["ri_mar"].Raw.TryGetProperty("model",out _),"共和末年军团兵独立模型");
        foreach (var (key,arm) in new[]{("ri_mar","hamat"),("ri_pra","hamatF"),("ri_arc","hamatF")})
        {
            var p=ph.Of(db.Kind[key]);
            Check(ph.Bodies[p.Body].Man.Key==arm && ph.Weapons[p.Weapon].Key==(key=="ri_arc"?"bow_comp":"pilum"),key+" 护甲与武器");
        }
        foreach (var f in Skirmish.Battles("re").Where(f=>f.Nat.Contains("ri")))
        {
            var o=Skirmish.OpenBattle(f,23,10000); var r=o.Sides.Single(s=>s.Nation=="ri");
            // 旧对照编成的 no 不得影响手选兵表。
            r.Army=db.Nat["ri"].Kinds.ToDictionary(k=>k,_=>1);
            var army=Skirmish.Build(o).Factions.Single(s=>s.Nation=="ri").Units;
            Check(army.Single(u=>u.Kind=="ri_eq").Men==30 && army.Single(u=>u.Kind=="ri_cav").Men==54 && army.Count==8, f.Name+" 自选罗马军");
        }

        foreach (string name in new[]{"夷陵","街亭"})
        {
            bool river=name=="夷陵";
            var f=Skirmish.Battles("re").Single(q=>q.Name==name); var m=f.Map; var d=LandData.Load(m.Path);
            var view=Pak.Read(File.ReadAllBytes(Path.ChangeExtension(m.Path,".view")));
            Check(f.Year==(river?222:228) && f.Nat.SequenceEqual(["rl",river?"rd":"rw"]) && !f.Hyp,name+" 年代与对阵");
            Check(d.N==m.I && d.Id==name && view.Json.GetProperty("id").GetString()==name && view.Get("PLAN").Length==496*496*4,name+" 登记与预览");
            RrMapsTest.Terrain(d);
            Check(d.Houses.Length==m.Houses && m.Houses>0,name+" 村舍数量");
            foreach(int q in new[]{0,1})
            {
                var mesh=RMesh.Split(view.Get("H"+q)); var parts=view.Json.GetProperty("parts"+q);
                Check(mesh.Length==parts.GetArrayLength() && mesh.All(p=>p.Tris>0),name+" 网格");
                var by=parts.EnumerateArray().Select((p,i)=>(id:p[0].GetInt32(),m:mesh[i])).ToDictionary(p=>p.id,p=>p.m);
                Check(d.Houses.All(h=>by.TryGetValue(h.Rec,out var t) && Math.Abs(t.Min[0]+t.Ext[0]/2-h.X+d.Moved[h.I].X)<4 && Math.Abs(t.Min[2]+t.Ext[2]/2-h.Z+d.Moved[h.I].Z)<4),name+" 村舍位置");
            }
            var o=Skirmish.OpenBattle(f,23,10000); var b=Skirmish.Build(o);
            Check(b.Rule==Rule.Hold && b.Point?.name==(river?"蜀军前营":"南山阵地") && b.Factions[1].Attacker,name+" 攻守");
            for (int side=0;side<2;side++)
            {
                var fac=b.Factions[side]; string nat=f.Nat[side];
                Check(fac.Nation==nat && fac.Units.Single(u=>u.Kind==nat+"_gen").Name==f.Gens[side] && fac.Units.All(u=>!string.IsNullOrEmpty(u.Name)),name+" 将领与番号");
                Console.WriteLine($"{m.File} {name} {f.Gens[side]}  {fac.Units.Count-1} 队，{fac.Units.Sum(u=>u.Men)} 人，花费 {Skirmish.CostOf(o.Sides[side].Army)}");
                foreach(var (preset,_) in Skirmish.Presets(nat))
                    for(uint seed=1;seed<=12;seed++)
                    {
                        var old=Skirmish.HistoricArmy(f,side,seed,10000,preset);
                        Check(old.Keys.All(k=>!f.No.Contains(k)) && f.Must[side].All(k=>old.TryGetValue(k.Key,out int n) && n>=k.Value), name+" 史实编成"); armies++;
                    }
            }
        }
        var mix=new Skirmish.Options { Map=Skirmish.Map("街亭") };
        foreach(string n in new[]{"rw","rl","rd","gv","gw","rs"}) mix.Sides.Add(new Skirmish.Side{Nation=n,Era=db.Nat[n].Eras[0]});
        var game=Skirmish.Build(mix);
        Check(game.Rule==Rule.Brawl && game.Factions.Count==6 && game.Factions.All(f=>f.Units.All(u=>u.Kind.StartsWith(f.Nation+"_"))),"六军混战");
        Console.WriteLine($"三国与罗马陆战 2 张新图，{armies} 次配兵，{fail} 项不符"); return fail>0?1:0;
    }
}
