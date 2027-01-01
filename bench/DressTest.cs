using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 对实际选兵表和座位所指的资源做全档检查，防止现代兵种仍借用上一代炮手、乘员或飞行员。
public static class DressTest
{
    static void Verify(bool ok,string id) { if(!ok)throw new InvalidDataException(id); }
    public static int Run(string[] args)
    {
        Registry.Init();
        var db=GameDb.Get;
        HashSet<string> land=[],sea=[];
        int armies=0;
        foreach(var era in new[]{"ww","w2","c6","c8","m0","m2"})
        foreach(var nation in db.Nations(era)){
            armies++;
            string nat=nation.Key;
            foreach(var id in nation.Kinds.Append(nat+"_hq")){
                var k=db.Kind[id];
                foreach(string key in new[]{k.Vh==null && k.Ac==null ? k.Model : null,k.Crew,k.Pilot}) {
                    if(string.IsNullOrEmpty(key))continue;
                    Verify(key.StartsWith(nat+"_") || era=="ww" && key=="ww_plt",id+" -> "+key);
                    land.Add(key);
                }
            }
            string prefix=nat switch {
                "za" or "zb" or "zr" or "zc" or "zf"=>"v"+nat[1],
                "ya" or "yb" or "yr" or "yc"=>"u"+nat[1],_=>nat
            };
            sea.Add(prefix+"_tar");
            sea.Add(era is "ww" or "w2"?"ww_noff":era is "c6" or "c8"?"va_noff":"ua_noff");
        }
        Verify(armies==39 && land.Count==261 && sea.Count==33,$"清单 {armies}/{land.Count}/{sea.Count}");
        int tiers=0;
        foreach(string id in land.Concat(sea).Order()){
            byte[] Read(string dir)=>File.ReadAllBytes(Path.Combine(Paths.Data,dir,id+".u"));
            var u=UnitFile.Read(Read("units"));
            Verify(!u.Tiers.ContainsKey("k1"),id);
            UnitFile.Read(Read("fine"),u);
            var meta=u.Meta.GetProperty("outfit");
            Verify(u.K==id && u.Set=="wwi" && u.Bones==22 && u.Tiers.Count==6 && u.Color.Length>0 && u.Normal.Length>0,id);
            Verify(meta.GetProperty("nation").GetString()==id[..2] && meta.GetProperty("role").GetString()==id[3..],id+" 岗位");
            bool field=u.Meta.TryGetProperty("field",out var cloth);
            if(field)Verify(cloth.GetProperty("colors").GetArrayLength()==4,id+" 色表");
            if(id[0] is 'y' or 'u' || id[..2] is "vf" or "zf" or "zi")Verify(field,id+" 作训服");
            foreach(string name in new[]{"k1","k0","l0","l1","l2","l3"}){
                var t=u.Tiers[name];
                Verify(t.Tris>0 && t.I.Length%3==0 && t.I.All(i=>i>=0 && i<t.Verts),id+" "+name);
                Verify(t.Ext.All(float.IsFinite) && t.Ext[1] is >1.5f and <2.35f && t.J.All(j=>j<u.Bones),id+" 骨骼或尺寸 "+name);
                for(int i=0;i<t.Verts*4;i+=4)if((t.W[i]|t.W[i+1]|t.W[i+2]|t.W[i+3])==0)throw new InvalidDataException(id+" 未绑定 "+name);
                if(field && name!="l3") Verify(Enumerable.Range(0,t.Verts).Any(i=>t.M[4*i+3]==228),id+" 衣料缺失 "+name);
                tiers++;
            }
        }
        Console.WriteLine($"军服通过。{armies} 套陆军，陆上及空勤 {land.Count}，海军 {sea.Count}，共 {tiers} 档。");
        return 0;
    }
}
