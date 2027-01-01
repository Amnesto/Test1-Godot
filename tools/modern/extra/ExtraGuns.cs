using System;
using System.Text.Json.Nodes;
using System.Linq;
using V = System.Numerics.Vector3;

public sealed partial class ExtraArt
{
    static void Artillery(string src,string dest,string id)
    {
        bool heavy=id=="zf_trf", mg=id=="vf_aa52";
        string orig=heavy?"za_m198":mg?"vb_gpm":"vb_l5";
        var (js,ms)=Read(src,"gun_"+orig);var build=new Builder();
        foreach(var part in js["parts"].AsArray())
        {
            string k=(string)part["k"];int lod=(int)part["q"];
            var a=new ExtraArt(green,lod);
            if(mg && k=="top")a.Aa52();
            else
            {
                a.Import(ms[(int)part["m"]],V.One,GearTint);
                if(!mg)a.Cannon(k,heavy);
            }
            build.Add(k,lod,a);
        }
        build.Save(dest,"gun",id,js);
    }
    void Aa52()
    {
        Box(0,.018,.043,.102,.136,.492,dark);
        Box(0,.098,.061,.115,.039,.296,steel);
        Box(0,-.001,-.263,.074,.096,.228,steel);
        Box(0,-.013,-.387,.089,.144,.028,tire);
        Box(0,-.103,-.066,.051,.162,.069,tire,0,.146);
        Box(-.157,-.095,.089,.199,.196,.178,edge);
        Box(-.157,.013,.089,.213,.026,.189);
        Rail(0,.031,.516,.022,.566,steel);
        Rail(0,.031,.351,.034,.164,dark);
        Rail(0,.031,.773,.032,.054,dark);
        Box(0,.086,.691,.021,.076,.036,dark);
        foreach(int s in sides)Tube(P(s*.024,.021,.644),P(s*.044,-.036,.237),.011,steel);
        if(!high)return;
        for(int j=0;j<7;j++)Rail(-.068-j*.015,.054-j*.007,.119,.007,.073,0xa68a52);
        Tube(P(-.046,.062,.228),P(-.071,.146,.244),.011,steel);
        Rail(-.071,.146,.188,.019,.139,tire);
    }
    void Cannon(string part,bool heavy)
    {
        if(heavy)
        {
            if(part is "base" or "bcl")
            {
                // TRF1 辅助动力组、侧控台、转向手轮和平台踏板。
                Box(-.694,.875,.26,.541,.712,.953);
                Grate(-.695,1.242,.26,.486,.774);
                Box(-.708,.843,.726,.41,.382,.07,dark);
                if(high)for(int i=0;i<8;i++)Box(-.708,.694+i*.045,.772,.355,.018,.031,edge);
                Box(.686,.601,.196,.565,.057,.802,steel);
                Box(.717,.883,.136,.342,.117,.413,tire);
                Box(.714,1.094,-.072,.334,.435,.069,tire);
                Up(.691,.85,.501,.026,.492,steel);
                Up(.691,1.124,.501,.161,.035,dark);
            }
            if(part=="top")
            {
                Box(-.322,.108,-.41,.318,.27,1.372,edge);
                foreach(int s in sides)Rail(s*.225,.191,.454,.091,1.656,edge);
                Box(.281,.33,-.23,.148,.214,.27,glass);
            }
            if(part=="tube")
            {
                Rail(0,0,4.774,.176,.422,steel);
                for(int i=0;i<2;i++)foreach(int s in sides)Box(.169*s,0,4.699+i*.152,.033,.135,.089,black);
            }
        }
        else
        {
            if(part=="base")
            {
                // 105 mle 1950 三脚炮架的前方支撑臂随展开底座收放。
                Box(0,.332,.919,.188,.183,1.823,-1,0,-.28);
                Box(0,.091,1.746,.373,.133,.232,steel);
                Up(0,.177,1.699,.079,.271,edge);
            }
            if(part is "base" or "bcl")
                foreach(int s in sides)
                {
                    Box(s*.508,1.123,.203,.634,.653,.052,-1,s*.136);
                    Box(s*.511,1.478,.199,.605,.092,.049,edge,s*.136);
                    if(high)for(int i=0;i<4;i++)Rail(s*(.258+i*.152),1.34,.254,.014,.067,steel);
                }
            if(part=="tube") Rail(0,0,1.396,.113,.251,steel);
            if(part=="top")
            {
                Rail(0,.165,.245,.083,.956);
                Box(-.208,.307,-.076,.149,.193,.242,edge);
            }
        }
    }
}
