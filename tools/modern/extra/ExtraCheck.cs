using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Era.Io;
using V = System.Numerics.Vector3;
using J = System.Text.Json.Nodes.JsonNode;
using A = System.Text.Json.Nodes.JsonArray;
using static System.Math;

public sealed partial class ExtraArt
{
    const string FrenchArmor="amx13 amxvci aml90 amx30 vab amx10p amx10rc amx30b2 amxdca leclerc";
    const string IraqiArmor="t72m1 t55iq t62iq t69iq b60iq bmp1iq bmp2iq z4iq";
    const string Guns="vf_aa52 vf_105 zf_trf";
    const string Aircraft="mir3 mirf1 mirf1iq mir2k mir2kd jag alou3 gazhot puma mi8iq mi24iq m21iq su25iq";
    static void Check(string dir,string name,J db=null)
    {
        var (js,mesh)=Read(dir,name);
        void Test(bool ok,string context){if(!ok)throw new InvalidDataException(name+" "+context);}
        var parts=new Dictionary<(string,int),RMesh>();
        var badges=new HashSet<int>();
        string id=(string)js["k"];
        Test(name.EndsWith("_"+id) && js["parts"].AsArray().Count==mesh.Length,"索引");
        foreach(var p in js["parts"].AsArray())
        {
            string key=(string)p["k"];int q=(int)p["q"];var m=mesh[(int)p["m"]];
            Test(q is 0 or 1 && parts.TryAdd((key,q),m),"网格重复 "+key);
            Test(m.NB==4 && m.NX==8 && m.Tris>0 && m.Verts>0 && (int)p["tris"]==m.Tris,"网格缺失 "+key);
            Test(m.I.All(i=>i>=0&&i<m.Verts)&&m.N.All(u=>u<=1023),"顶点越界 "+key);
            for(int j=0;j<m.Verts;j++)
            {
                if(m.B[j*4+3]==2)continue; // 履带占用同一通道的第四分量记录相位。
                int badge=(int)BitConverter.UInt16BitsToHalf(m.X[j*8+7]);
                if(badge>0)badges.Add(badge);
            }
            for(int j=0;j<3;j++)Test(m.Ext[j]>0 && Abs(m.Min[j]-(double)p["bb"][j])<.001 &&
                Abs(m.Min[j]+m.Ext[j]-(double)p["bb"][j+3])<.001 && Abs(m.Min[j])+m.Ext[j]<150,"包围盒 "+key);
        }
        RMesh Piece(string key,int lod=0)
        {
            Test(parts.TryGetValue((key,lod),out var m),$"缺少 {key} / {lod}");return m;
        }
        if(name.StartsWith("veh_"))
        {
            Test(!badges.Overlaps(new[]{31,32,35,36,39}),"母本标志残留");
            var rig=js["rig"].AsObject().First().Value;
            int barrels=0;
            foreach(var r in js["rig"].AsObject())
                foreach(var line in r.Value["parts"].AsArray())
                {
                    string key=(string)line[0];Piece(key);Piece(key,1);
                    if(r.Value==rig && (key.StartsWith("mg/")||key.Contains("/gun/")))barrels++;
                }
            if(db!=null)
            {
                J v=db["VEH"][id];
                Test(barrels==v["w"].AsArray().Count,"炮架与武器数量");
                if(FrenchArmor.Split().Contains(id))
                {
                    var tur=Vec(js["V2"]["tur"]);
                    Test((tur-Vec(db["BOX"][id]["u"][0])).Length()<.001,"炮塔轴");
                    for(int i=0;i<barrels;i++)
                    {
                        V pivot=tur+Vec(js["V2"]["lay"][i][1]);
                        Test((pivot-Vec(v["w"][i]["p"])).Length()<.001,"武器挂点 "+i);
                        J line=rig["parts"].AsArray().Where(r=>((string)r[0]).Contains("/gun/")||((string)r[0]).StartsWith("mg/")).ElementAt(i);
                        Test((Origin(line[1])-pivot).Length()<.001,"俯仰轴 "+i);
                        double reach=Vec(rig["mz"][i]).Z-pivot.Z;
                        for(int q=0;q<2;q++)
                        {
                            var piece=Piece((string)line[0],q);
                            Test(reach>.2 && Abs(piece.Min[2]+piece.Ext[2]-reach)<.034,"炮口 "+i);
                        }
                    }
                    if(id is "aml90" or "vab" or "amx10rc")
                        Test(js["V2"]["wh"].AsArray().Count==(id=="amx10rc"?3:2),"轮轴数");
                    else Test(js["V2"]["T"]["rz"].AsArray().Count==(id=="leclerc"?6:5),"负重轮");
                }
            }
        }
        if(name.StartsWith("gun_"))
            foreach(J bit in js["meta"]["parts"].AsArray()){Piece((string)bit); Piece((string)bit,1);}
        if(name.StartsWith("air_"))
        {
            if(db!=null)Test(J.DeepEquals(db["AB"][id],js["ab"]),"飞机部位参数");
            Test(!badges.Overlaps(new[]{31,32,35,36,39}),"母本机徽残留");
            if(id is not ("puma" or "alou3"))Test(badges.Contains(id.EndsWith("iq")?102:2),"机徽");
            foreach(int q in new[]{0,1})
            {
                var main=Piece("body",q);
                if(js["rot"] is A r)
                {
                    foreach(var row in r)
                    {
                        var rotor=Piece(id+"@"+(string)row[0]+"/body",q);double radius=0;
                        for(int i=0;i<rotor.Verts;i++)
                        {
                            rotor.Pos(i,out var x,out var y,out var z);double u=(string)row[0]=="m"?x:y;
                            radius=Max(radius,Sqrt(u*u+z*z));
                        }
                        Test(Abs(radius-(double)row[4])<.12,"旋翼半径");
                    }
                }
                else
                {
                    foreach(string p in new[]{"core","cut1","cut2","cut4"})Piece(p,1);
                    if(db!=null && id is not ("m21iq" or "su25iq"))
                    {
                        Test(Abs(main.Ext[0]-(double)db["AIR"][id]["span"])<.22 && Abs(main.Ext[2]-(double)db["AIR"][id]["len"])<.37,"翼展或机长");
                        Test(js["rack"].AsArray().Count*2==(int)db["AIR"][id]["bomb"][1],"挂架数");
                        foreach(J row in js["rack"].AsArray())
                            foreach(int s in sides)
                            {
                                V expected=Vec(row)*P(s,1,1);bool found=false;
                                for(int i=0;i<main.Verts && !found;i++)
                                {
                                    main.Pos(i,out float x,out float y,out float z);
                                    found=Abs(x-expected.X)<.1 && Abs(y-expected.Y-.1)<.02 && Abs(z-expected.Z)<.32;
                                }
                                Test(found,"挂架悬空");
                            }
                    }
                }
            }
        }
    }
    public static void Run(string root,string dbPath,string dest,string mode,bool write)
    {
        var db=J.Parse(File.ReadAllText(dbPath));
        int count=0;
        foreach(var (group,prefix,list) in new[]{("fr","veh",FrenchArmor),("iq","veh",IraqiArmor),("guns","gun",Guns),("air","air",Aircraft)})
        {
            if(mode!="all" && mode!=group)continue;
            foreach(string id in list.Split())
            {
                if(write)
                {
                    if(group=="fr")French(root,dest,id,db);
                    if(group=="iq")IraqiGround(root,dest,id);
                    if(group=="guns")Artillery(root,dest,id);
                    if(group=="air")AircraftPack(root,dest,id,db);
                }
                Check(dest,prefix+"_"+id,db);count++;
            }
        }
        Console.WriteLine($"车辆、火炮和飞机 {count} 包，网格和装配通过");
    }
}
