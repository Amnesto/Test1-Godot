using System;
using System.Linq;
using System.Text.Json.Nodes;
using J=System.Text.Json.Nodes.JsonNode;
using A=System.Text.Json.Nodes.JsonArray;
using V=System.Numerics.Vector3;
using static System.Math;
public sealed partial class ExtraArt
{
    static void AircraftPack(string src,string dest,string id,J db)
    {
        bool jet=id is "mir3" or "mirf1" or "mirf1iq" or "mir2k" or "mir2kd" or "jag";
        bool iq=id.EndsWith("iq"),puma=id=="puma",alou=id=="alou3";
        string model=jet?"f16":puma?"wes":alou?"sco":iq?id[..^2]:"gz";
        var (source,mesh)=Read(src,"air_"+model);
        J js=J.Parse(source.ToJsonString().Replace(model+"@",id+"@"));
        J ab=db["AB"][id];js["ab"]=ab.DeepClone();
        int color=iq?sand:id switch
        {
            "mir3"=>0x929894,"mirf1"=>0x707e88,"mir2k"=>0x7c8e9f,"mir2kd" or "jag"=>0x636868,_=>green
        };
        js["camo"]=iq?Camo(color,0x826342,0x96825b,.097):id switch
        {
            "mir3" or "mirf1" or "alou3"=>new JsonObject(),
            "mir2k"=>Camo(color,0xa7acac,0x758aa0,.079),
            "mir2kd" or "jag"=>Camo(color,0x3d4938,0x666965,.081),
            _=>Camo(color,0x6a513d,0x272d29,.127)
        };
        var build=new Builder();
        if(jet)
        {
            js["f"]=ab["h"].DeepClone();
            js["seats"]=ab["s"].DeepClone();
            var stations=Racks(id);js["rack"]=stations;
            foreach(string part in new[]{"body","core","cut1","cut2","cut4"})
                for(int q=part=="body"?0:1;q<2;q++)
                {
                    var a=new ExtraArt(color,q);
                    a.Jet(id,part,ab,stations);build.Add(part,q,a);
                }
        }
        else
        {
            if(puma||alou)
            {
                var rows=new A();var pose=new A();
                foreach(bool tail in new[]{false,true})
                {
                    string code=tail?"t":"m";
                    V center=tail?puma?P(.309,3.643,-9.064):P(.251,1.972,-6.353):P(0,puma?4.094:2.927,0);
                    double r=tail?puma?1.518:.961:puma?7.5:5.51;
                    int n=puma?(tail?5:4):3;
                    var row=new A(code,center.X,center.Y,center.Z,r,n,tail?.162:puma?.434:.319,tail?22.3:puma?4.41:5.89,1);
                    if(tail)row.Add(1);
                    rows.Add(row);pose.Add(new A(id+"@"+code+"/body",At(center)));
                }
                js["rot"]=rows;js["pose"]=pose;
                var crew=new A();
                foreach(var seat in ab["s"].AsArray())
                    crew.Add(new A((string)seat[5],(double)seat[0],(double)seat[1],(double)seat[2],(double)seat[3],(string)seat[4]));
                js["crw"]=crew;
            }
            foreach(J p in js["parts"].AsArray())
            {
                string key=(string)p["k"];int q=(int)p["q"];var a=new ExtraArt(color,q);
                if(puma||alou)
                {
                    if(key=="body")a.Helicopter(puma);
                    else a.Rotor(js["rot"][key.Contains("@t/")?1:0]);
                }
                else
                {
                    var m=mesh[(int)p["m"]];
                    a.Import(m,V.One,iq?Desert:GearTint,iq?102:2);
                    if(key=="body" && id=="gazhot")
                    {
                        a.Box(.312,2.4,.819,.271,.239,.41,edge);
                        a.Box(.312,2.412,1.031,.216,.148,.021,blue);
                        a.Box(.312,2.261,.807,.152,.202,.151,steel);
                    }
                }
                build.Add(key,q,a);
            }
        }
        build.Save(dest,"air",id,js);
    }
    // 机徽写在翼面 UV 上。不在机翼外另铺贴花面，避免远距离闪烁。
    void Insignia(int first,double x,double z,double scale,int code)
    {
        for(int i=first;i<xyz.Count/3;i++)
        {
            ushort H(double n)=>BitConverter.HalfToUInt16Bits((Half)n);
            uv[i*8+4]=H(xyz[i*3]-x);uv[i*8+5]=H(xyz[i*3+2]-z);
            uv[i*8+6]=H(scale);uv[i*8+7]=H(code);
        }
    }
    void Fuselage(double x,int c,params (double z,double y,double r,double h)[] rings)=>
        Loft(P(x,0,0),V.UnitX,V.UnitY,V.UnitZ,c,high?20:12,rings);

    static A Racks(string id)=>id switch
    {
        "mir3"=>new A(new A(1.912,-.562,-1.53)),
        "mirf1" or "mirf1iq"=>new A(new A(1.996,-.129,-1.11)),
        "jag"=>new A(new A(1.786,-.137,-.906),new A(2.728,-.167,-1.35)),
        "mir2kd"=>new A(new A(1.542,-.574,-1.51),new A(2.476,-.574,-2.167)),
        _=>new A(new A(1.895,-.572,-1.642))
    };
    void Jet(string id,string part,J ab,A rack)
    {
        bool jag=id=="jag", f1=id is "mirf1" or "mirf1iq", delta=!jag&&!f1, modern=id is "mir2k" or "mir2kd",
            twin=id=="mir2kd",whole=part=="body",iq=id.EndsWith("iq");
        double tail=(double)ab["z"][0],nose=(double)ab["z"][1],cut=(double)ab["c"][1],
            width=jag?1.015:modern?.79:f1?.708:.738,span=(double)ab["w"][0],wp=delta?-.126:.314,
            deck=(double)ab["s"][0][2],canopy=twin?2.76:1.951,radome=nose-(jag?1.54:2.19);
        if(whole||part=="core")
        {
            Fuselage(0,-1,(cut,0,width*.93,.692),(-2.58,0,width,.741),(.65,-.023,width,.698),
                (2.54,-.054,width*.788,.65),(deck+.354,-.089,.521,.562),(radome,-.121,.408,.414));
            Fuselage(0,jag?edge:modern?0x646a6b:0x383b3c,(radome,-.121,.41,.416),
                (nose-.82,-.204,.244,.276),(nose-.188,-.264,.061,.083),(nose,-.269,.017,.019));
            Rail(0,-.273,nose-.153,.022,.307,steel);
            // 座舱弧盖和舱框。2000D 的后座向后加长，攻击机保留机鼻测距窗。
            double aft=deck-canopy+.805;
            Fuselage(0,blue,(aft-.355,.508,.276,.208),(aft+.346,.756,.398,.397),
                (deck,.804,.41,.429),(deck+.408,.706,.354,.334),(deck+.951,.436,.18,.082));
            Fuselage(0,-1,(-1.172,.607,.273,.108),(aft,.653,.331,.362),(aft+.223,.662,.342,.307));
            foreach(double z in twin?new[]{deck-.682,deck+.244}:new[]{deck+.244})
                Fuselage(0,steel,(z-.03,.744,.402,.436),(z+.025,.738,.406,.439));
            if(jag)Box(0,-.244,nose-.445,.283,.206,.33,black);
            if(modern)
            {
                Tube(P(-.427,.146,deck+.45),P(-.609,.955,deck+1.403),.052,steel);
                Tube(P(-.609,.955,deck+1.403),P(-.609,1.111,deck+1.981),.042,steel);
            }
            foreach(int s in sides)
            {
                if(jag)
                {
                    Box(s*.768,-.021,.802,.579,1.02,2.53);
                    Box(s*.768,-.025,2.079,.502,.859,.041,black);
                    Box(s*.769,.479,2.005,.579,.063,.216,grey);
                    Rail(s*.52,-.145,(cut+.136)/2,.539,-cut+.136);
                }
                else
                {
                    double x=s*width*.952, front=f1?1.782:2.44;
                    Fuselage(x,-1,(-1.625,0,.134,.379),(.385,-.013,.314,.54),(front,-.023,.28,.509));
                    Fuselage(x,black,(front,-.023,.239,.441),(front+.026,-.023,.239,.441));
                    if(!f1)Rail(s*width*.874,0,front+.201,.149,.475,grey,.071);
                    if(modern)Plate(P(s*.83,.201,1.764),P(s*1.246,.213,1.252),P(s*1.218,.211,1.053),P(s*.83,.209,1.192),P(0,.024,0));
                }
                if(!twin)Rail(s*.364,-.481,1.84,.063,.672,dark);
                if(high)for(int i=0;i<6;i++)Box(s*(width+.021),.333,-.537+i*.108,.046,.154,.046,steel);
            }
        }
        if(whole||part=="cut4")
        {
            double r=jag?.492:width*.816;
            Fuselage(0,-1,(tail+.621,.006,width*.81,.503),(cut,0,width*.93,.692));
            foreach(int s in jag?sides:new[]{0})
            {
                double x=s*.514;
                if(jag)Fuselage(x,-1,(tail+.381,-.144,.449,.421),(cut,-.145,.539,.539));
                Fuselage(x,steel,(tail,-.057,r*.81,r*.81),(tail+.277,-.05,r,r),(tail+.863,-.036,r,r));
                Rail(x,-.054,tail+.017,r*.72,.066,black);
                if(high)for(int i=0;i<12;i++)
                {
                    double a=i*Tau/12;
                    Tube(P(x+r*.819*Sin(a),r*.819*Cos(a)-.053,tail+.037),
                         P(x+r*.999*Sin(a),r*.999*Cos(a)-.046,tail+.29),.017,grey,1,5);
                }
            }
            double top=modern?3.524:jag?2.98:3.132,tip=tail+(jag?.894:.339);
            Plate(P(0,.488,cut+.41),P(0,top,tip+1.153),P(0,top,tip),P(0,.452,tail+.49),P(.076,0,0));
            Rail(0,top,tip+.549,.061,1.201);
            foreach(int s in sides)
            {
                Stripe(s*.078,top-.621,tip+.599,.548,iq);
                if(!delta)Plate(P(s*.36,.004,tail+2.727),P(s*2.54,-.186,tail+1.134),
                    P(s*2.524,-.185,tail+.458),P(s*.374,0,tail+.677),P(0,.061,0));
                if(high)Rail(s*.185,.589,cut-.916,.076,1.017);
            }
        }
        foreach(int s in sides)
        {
            if(!whole && part!=(s==1?"cut1":"cut2"))continue;
            double tipY=delta?wp:wp-.123,front=delta?2.15:1.12,back=delta?-4.97:-3.325,
                tip=delta?-3.88:jag?-1.123:-1.488,te=delta?-4.812:jag?-2.291:-2.626;
            int start=xyz.Count/3;
            V a=P(s*.431,wp,front),b=P(s*span,tipY,tip),c=P(s*span,tipY,te),d=P(s*.431,wp,back);
            Plate(a,b,c,d,P(0,.063,0));
            double sx=.431+(span-.431)*.746;
            Insignia(start,s*sx,((front+back)*.254+(tip+te)*.746)*.5,.386,iq?102:2);
            Tube(b,c,.065,grey);
            if(high)
            {
                Tube(V.Lerp(d,a,.102f)+P(0,.066,0),V.Lerp(c,b,.102f)+P(0,.066,0),.011,steel);
                Tube(V.Lerp(a,d,.05f)+P(0,.066,0),V.Lerp(b,c,.05f)+P(0,.066,0),.008,grey);
                for(int i=1;i<=3;i++)
                {
                    double r=.195*i;
                    Box(s*(.431+(span-.431)*r),wp+(tipY-wp)*r-.083,back+(te-back)*r+.408,.103,.144,.967);
                }
                Box(s*(span-.039),tipY+.026,tip+.002,.112,.058,.137,s==1?red:0x365f46);
            }
            foreach(J station in rack)
            {
                double x=(double)station[0],z=(double)station[2],y=(double)station[1]+.106,h=wp+(tipY-wp)*(x-.431)/(span-.431);
                Box(s*x,(y+h)*.5,z,.116,h-y+.061,.943,grey);
                Box(s*x,y+.032,z,.171,.074,.604,steel);
            }
        }
    }
}
