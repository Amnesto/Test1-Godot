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
    static int GearTint(int c,byte mat)=>mat==0 && (c>>8&255)>(c>>16)-3 && (c>>8&255)>(c&255)+2 ? green:c;
    static void French(string src,string dest,string id,J db)
    {
        J v=db["VEH"][id],hit=db["BOX"][id],tower=hit["u"][0];
        double l=(double)v["len"], w=(double)v["wid"], top=(double)hit["h"][2], floor=(double)hit["h"][1];
        V t=Vec(tower),gp=Vec(v["w"][0]["p"])-t;
        bool nato=id is "leclerc" or "vab" or "amx10rc" or "amx10p" or "amx30b2";
        string nat=id switch{"amx13" or "amx30" or "amxvci" or "aml90"=>"vf","leclerc"=>"uf",_=>"zf"};
        string Name(string p)=>id+"/"+p+"/"+nat;
        var obj=new JsonObject(); var parts=new A();var camo=new JsonObject();
        var v2=new JsonObject{["tur"]=Pos(t),["lay"]=new A(),["mg"]=new A(),["mgk"]=new A()};
        var muzzle=new A();
        var rig=new JsonObject{["parts"]=parts,["t"]=At(t),["mz"]=muzzle};
        var rigs=new JsonObject{[nat]=rig};
        var build=new Builder();int coat=nato?0x4b573f:0x555940;
        void Add(string name,V origin,Action<ExtraArt> draw)
        {
            parts.Add(new A(name,At(origin),0,name.Contains("/hull/")?1:.12));
            if(nato)camo[name]=Camo(coat,0x72513b,0x292e2b,.145);
            for(int q=0;q<2;q++){var a=new ExtraArt(coat,q);draw(a);build.Add(name,q,a);}
        }
        Add(Name("hull"),V.Zero,a=>a.Hull(id,w/2,l,top,floor));
        var ex=Pos(P(-w*.349,top-.16,id is "amx13" or "amxvci" or "amxdca" or "amx10p" ? l*.204 : -l*.489));
        obj["EX"]=ex;v2["ex"]=ex.DeepClone();
        if(id is "aml90" or "vab" or "amx10rc")
        {
            // AML、VAB 为两轴，AMX-10 RC 为三轴。按母本轮辋的局部 X 轴布置轮胎。
            var (wheels,ms)=Read(src,"veh_sal");
            double radius=id=="aml90"?.438:id=="vab"?.552:.55, x=w*.5-.158;
            double[] ax=id=="vab"?[1.47,-1.47]:id=="aml90"?[1.25,-1.25]:[1.69,0,-1.69];
            var wh=new A();v2["wh"]=wh;
            for(int i=0;i<ax.Length;i++)
            {
                string name=Name("whl")+"/"+i;
                wh.Add(new A(x,ax[i],radius,.32));
                foreach(int s in sides)
                {
                    var m=At(P(s*x,radius,ax[i]));m[0]=s;m[10]=s;
                    parts.Add(new A(name,m,0,1));
                }
                for(int q=0;q<2;q++)
                {
                    var a=new ExtraArt(coat,q);
                    var wheel=wheels["parts"].AsArray().First(p=>((string)p["k"]).EndsWith("/0") && (int)p["q"]==q);
                    a.Import(ms[(int)wheel["m"]],P(1,radius/.53,radius/.53),GearTint);
                    build.Add(name,q,a);
                }
            }
        }
        else
        {
            // AMX 系列五对负重轮，勒克莱尔六对。保留履带节、轮轴、断带及其贴图相位。
            bool six=id=="leclerc";string chassis=six?"ch2":"f432";
            var (baseJs,ms)=Read(src,"veh_"+chassis);
            double sx=w/(six?3.52:2.8),sz=l/(six?7.68:5.25);
            V scale=P(sx,sz,sz);
            string skin=baseJs["rig"].AsObject().First().Key;
            var tr=baseJs["V2"]["T"].DeepClone();
            foreach(string k in new[]{"x","w","th","rr","rly","rlr","ww","ti","st"})
                if(tr[k]!=null)tr[k]=(double)tr[k]*(k is "x" or "w" or "ww"?sx:sz);
            foreach(string k in new[]{"sp","id","rz","rl"})
                if(tr[k] is A arr)for(int i=0;i<arr.Count;i++)arr[i]=(double)arr[i]*sz;
            v2["T"]=tr;
            var done=new HashSet<string>();
            foreach(string suffix in new[]{"","|b"})
            {
                var set=suffix==""?parts:new A();
                if(suffix!="")rigs[nat+suffix]=new JsonObject{["parts"]=set};
                foreach(var line in baseJs["rig"][skin+suffix]["parts"].AsArray())
                {
                    string old=(string)line[0],bit=old.Split('/')[1];
                    if(bit is not ("trk" or "tbl" or "tbr" or "rw" or "sp" or "id" or "rl"))continue;
                    string name=Name(bit);set.Add(new A(name,At(Origin(line[1])*scale),0,1));
                    if(!done.Add(name))continue;
                    for(int q=0;q<2;q++)
                    {
                        J match=baseJs["parts"].AsArray().Single(p=>(string)p["k"]==old && (int)p["q"]==q);
                        var a=new ExtraArt(coat,q);
                        a.Import(ms[(int)match["m"]],scale,GearTint);
                        build.Add(name,q,a);
                    }
                }
            }
        }
        Add(Name("tur"),t,a=>a.Turret(id,(double)tower[3],Min((double)tower[5],1.07),(double)tower[6],(double)tower[7],gp));
        int iGun=0;
        foreach(J gun in v["w"].AsArray())
        {
            V axis=Vec(gun["p"]),local=axis-t;
            var (cal,end)=MainGun(id);
            double length=end-axis.Z;
            if(iGun>0 || end==0)
            {
                cal=iGun==0 || (id is "amx30" or "leclerc" && iGun==1)?.0127:id=="amx30b2" && iGun==1?.02:.00762;
                length=cal>=.02?1.268:cal>=.012?.892:.681;
                v2["mg"].AsArray().Add(new A(local.X,local.Y,local.Z,0));
                v2["mgk"].AsArray().Add("m"+iGun);
            }
            else
            {
                v2["gp"]=Pos(local);v2["gun"]=new A(cal,length,new JsonObject());
                if(id=="amxdca")v2["bz"]=new A(new A(.246,0),new A(-.246,0));
            }
            string bit=iGun==0 && end!=0?"gun":"mg/m"+iGun;
            v2["lay"].AsArray().Add(new A(bit,Pos(local),1));
            Add(bit=="gun"?Name(bit):bit+"/"+nat,axis,a=>a.Barrel(id,iGun,length,cal));
            muzzle.Add(Pos(axis+P(0,0,length)));
            iGun++;
        }
        obj["V2"]=v2;obj["camo"]=camo;obj["rig"]=rigs;
        build.Save(dest,"veh",id,obj);
    }

    static int Desert(int c,byte mat)
    {
        if(mat!=0)return c;
        int r=c>>16,g=c>>8&255,b=c&255;
        if(Max(Max(r,g),b)<45 || (r>g*1.44 && g>b*1.45) || g>r*1.58 || b>g*1.33)return c;
        if(g>=r-4 && g>b-7 && g<144)return sand;
        if(Min(Min(r,g),b)>128 && Max(Max(r,g),b)-Min(Min(r,g),b)<49)return sand;
        int y=Clamp((r+2*g+b)/4,40,104);
        return (y+98)<<16|(y+75)<<8|(y+31);
    }
    static void IraqiGround(string src,string dest,string id)
    {
        string model=id=="t72m1"?"t72":id[..^2];
        var (obj,ms)=Read(src,"veh_"+model);
        var build=new Builder();var rigs=new JsonObject();var camo=new JsonObject();
        string skin=obj["rig"].AsObject().First().Key;
        string Name(string old)=>old.Replace(model+"/",id+"/").Replace("/"+skin,"/iq");
        var done=new HashSet<string>();
        foreach(string suffix in new[]{"","|b"})
        {
            var rig=obj["rig"][skin+suffix].DeepClone();rigs["iq"+suffix]=rig;
            foreach(var row in rig["parts"].AsArray())
            {
                string key=(string)row[0],name=Name(key),piece=key.Split('/')[1];
                row[0]=name;
                if(!done.Add(key))continue;
                if(piece is "hull" or "tur" or "gun")camo[name]=Camo(sand,0x927548,0x756746,.106);
                foreach(var p in obj["parts"].AsArray().Where(p=>(string)p["k"]==key))
                {
                    var a=new ExtraArt(sand,(int)p["q"]);var m=ms[(int)p["m"]];
                    a.Import(m,V.One,Desert);
                    if(piece=="hull")
                    {
                        // 后甲板帆布包。出口型 T-72M1 首上加焊板，保留原铸造炮塔。
                        double w=m.Ext[0]*.5,back=m.Min[2],top=id switch{"bmp1iq" or "bmp2iq"=>1.461,"b60iq"=>1.996,"t72m1"=>1.35,"z4iq"=>1.425,_=>1.377};
                        if(id=="t72m1")a.Box(0,1.154,2.451,2.23,.08,1.54,sand,0,-.406);
                        foreach(int s in sides)
                        {
                            a.Box(s*w*.673,top-.18,back+.575,.45,.242,.802,0x756445);
                            for(int j=0;j<2;j++)a.Box(s*w*.673,top-.176,back+.36+j*.412,.455,.251,.042,dark);
                        }
                    }
                    build.Add(name,(int)p["q"],a);
                }
            }
        }
        obj["rig"]=rigs;obj["camo"]=camo;build.Save(dest,"veh",id,obj);
    }
}
