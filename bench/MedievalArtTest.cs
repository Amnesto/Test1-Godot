using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 从发布用的兵模包读回，和运行时使用的兵种、动作核对。
static class MedievalArtTest
{
    public static int Run(string[] args)
    {
        int models=0, tiers=0;
        var db=GameDb.Get;
        // 多套早期骑兵动作打在同一个 anim.anim 中，按头部索引读取。
        var skeletons=new Dictionary<string,int>();
        foreach(string path in Directory.GetFiles(Path.Combine(Paths.Data,"anim"),"*.anim").Order()) {
            using var r=new BinaryReader(File.OpenRead(path));
            r.ReadInt32();
            using var header=JsonDocument.Parse(r.ReadBytes(r.ReadInt32()));
            foreach(var entry in header.RootElement.EnumerateObject())
                skeletons[entry.Name]=entry.Value.GetProperty("bones").GetInt32();
        }
        bool powder=args.Contains("powder");
        string[] nations=powder ? ["pl","tq","tm","sr","ss","no","ni"] : ["eb","et","hj","hk","lt","lv"];
        foreach(string nat in nations)
        {
            var nation=db.Nat[nat];
            foreach(string id in nation.Kinds.Append(nation.Gens[0])) {
                var k=db.Kind[id];
                byte[] Read(string dir)=>File.ReadAllBytes(Path.Combine(Paths.Data,dir,id+".u"));
                var u=UnitFile.Read(Read("units"));
                UnitFile.Read(Read("fine"),u);
                // 没有通条的炮手使用 inf 动作的前 22 根骨骼。
                bool gunner=k.GunKey!=null && u.Set=="inf" && u.Rod==0 && u.Bones==22;
                if(u.K!=id || u.Set!=k.Set || u.Cav!=k.Horse || u.Tiers.Count!=6 ||
                    u.Color.Length<1000 || u.Normal.Length<1000 ||
                    skeletons.GetValueOrDefault(u.Set)!=u.Bones+(gunner?1:0))
                    throw new InvalidDataException($"{id} 动作组 {u.Set}/{k.Set} 或模型引用不一致");
                models++;
                foreach(var t in u.Tiers.Values) {
                    if(t.I.Length%3!=0 || t.Tris==0 || t.I.Any(i=>i<0 || i>=t.Verts) ||
                        t.J.Any(b=>b>=u.Bones) || !t.Ext.All(q=>float.IsFinite(q) && q>0))
                        throw new InvalidDataException($"{id} {t.Name} 顶点、骨骼或尺寸");
                    // 和弓握点以上的弓臂应明显长于以下。骑兵的箭尾由第 45 号骨驱动。
                    if(id is "hk_bow" or "hk_ha") {
                        float lo=0,hi=0;
                        foreach(int i in t.I) {
                            if(t.J[i*4]!=19) continue;
                            float y=t.Min[1]+t.P[i*3+1]*t.Ext[1]/65535;
                            lo=Math.Min(lo,y); hi=Math.Max(hi,y);
                        }
                        if(hi<1.2f || lo>-.65f || lo<-.85f ||
                            (id=="hk_ha" && (u.Bones!=46 || t.Name=="k1" && !t.J.Contains((byte)45))))
                            throw new InvalidDataException($"{id} {t.Name} 和弓或箭尾绑定");
                    }
                    if(id is "pl_hus" or "no_jan" or "no_alb" or "no_lev" or "ni_sk" or "no_new" or "ni_gren" or "ni_line") {
                        float low=float.PositiveInfinity, high=float.NegativeInfinity, wing=0;
                        foreach(int i in t.I) {
                            int j=t.J[i*4];
                            if(j!=19 && j!=2) continue;
                            float y=t.Min[1]+t.P[i*3+1]*t.Ext[1]/65535;
                            if(j==2) { wing=Math.Max(wing,y); continue; }
                            low=Math.Min(low,y);
                            high=Math.Max(high,y);
                        }
                        if(id=="pl_hus") {
                            if(Math.Abs(high-3.95f)>.002f || Math.Abs(low+.85f)>.002f || wing<2.12f)
                                throw new InvalidDataException($"{t.Name} 翼骑兵长枪或单翼丢失 {low} {high} {wing}");
                        }
                        else if(t.Name!="l3" && (high<.93f || (id is "no_new" or "ni_line" or "ni_gren" ? high<1.30f : high>1.12f)))
                            throw new InvalidDataException($"{id} {t.Name} 火枪长度或刺刀不符 {high}");
                    }
                    tiers++;
                }
            }
        }
        if(powder) {
            Console.WriteLine($"三十年战争到拿破仑战争，新增兵模 {models}，网格 {tiers}，羽翼、长枪和刺刀已核对");
            return models==61 && tiers==366?0:1;
        }
        Console.WriteLine($"中世纪兵模 {models}，网格 {tiers}，骑射与步射和弓已核对");
        return models==40 && tiers==240?0:1;
    }
}
