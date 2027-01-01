using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Era.Io;
using V = System.Numerics.Vector3;
using J = System.Text.Json.Nodes.JsonNode;
using A = System.Text.Json.Nodes.JsonArray;
using static System.Math;

public sealed partial class ExtraArt
{
    // 前后坡度独立的车身横截面。w 为半宽，b 和 f 是纵向坐标。
    void Block(double y,double w,double b,double f,double yy,double ww,double bb,double ff,int color=-1)
    {
        V a=P(-w,y,b),c=P(w,y,b),d=P(w,y,f),e=P(-w,y,f);
        V k=P(-ww,yy,bb),l=P(ww,yy,bb),m=P(ww,yy,ff),n=P(-ww,yy,ff);
        Face(a,c,d,e,color);Face(k,n,m,l,color);Face(a,k,l,c,color);
        Face(e,d,m,n,color);Face(a,e,n,k,color);Face(c,l,m,d,color);
    }
    void Hatch(double x,double y,double z,double r)
    {
        Up(x,y+.021,z,r,.055,steel);
        Up(x,y+.062,z,r*.92,.045);
        if(!high)return;
        Box(x,y+.10,z-.47*r,.15,.035,.041,steel);
        for(int i=-2;i<=2;i++)
        {
            double a=i*.62, u=x+.88*r*Sin(a),v=z+.88*r*Cos(a);
            Box(u,y+.071,v,.119,.09,.062,edge,a);
            Box(u+.03*Sin(a),y+.081,v+.03*Cos(a),.096,.041,.018,blue,a);
        }
    }
    void Aerial(double x,double y,double z)
    {
        Up(x,y+.11,z,.046,.22,steel);
        Up(x,y+.89,z,.011,1.41,dark,.52);
    }
    void Stripe(double x,double y,double z,double n,bool iraq)
    {
        for(int i=-1;i<=1;i++)
        {
            if(iraq) Box(x,y-i*n*.19,z,.015,n*.191,n,i==0?0xe3dcd0:i<0?red:black);
            else Box(x,y,z-i*n/3,.015,n*.62,n/3,i==0?0xe0dcc8:i<0?0x284570:red);
        }
    }
    void Grate(double x,double y,double z,double width,double d)
    {
        Box(x,y+.022,z,width,.049,d,steel);
        int n=high?12:5;
        for(int i=0;i<n;i++)Box(x,y+.053,z+((i+.5)/n-.5)*d,width-.061,.037,d*.46/n,edge);
    }
    void Hull(string id,double w,double len,double h,double floor)
    {
        bool apc=id is "amxvci" or "vab" or "amx10p", wheels=id is "vab" or "aml90" or "amx10rc",
            compact=id is "amx13" or "amxdca" || apc, tank=id is "amx30" or "amx30b2" or "leclerc", box=id=="vab";
        double b=-len*.5, f=-b, front=f-(box?.6:len*(apc?.21:tank?.22:.185)),
            lower=w*(wheels?.68:.55),belt=wheels?h*.73:h*.76, cap=w*(tank?.93:box?.91:.86);
        Block(floor,lower,b+.25,f-.71,belt,w*(wheels?.73:.59),b+.045,f-.13,edge);
        Block(belt-.12,w*.76,b+.094,f-.16,belt,w,b,f);
        Block(belt,w,b,f,h,cap,b+.11,front);
        // VAB 前部双窗，AMX 系列斜首板。乘员舱从后部开双扇门或尾跳板。
        if(box)
        {
            double a=-Atan2(h-belt,f-front);
            foreach(int s in sides)
            {
                Box(s*.48,(belt+h)*.5+.021,(front+f)*.5,.89,.056,.64,steel,0,a);
                Box(s*.48,(belt+h)*.5+.045,(front+f)*.5+.023,.79,.048,.51,glass,0,a);
                Box(s*(cap+.039),h-.21,front-.42,.055,.363,.633,glass);
                Box(s*(cap-.035),h+.097,front-.345,.11,.095,.71,steel);
            }
        }
        else
        {
            Hatch(w*.35,h,front-.318,Min(.302,w*.218));
            Box(-.08,belt+.06,f-.072,w*1.19,.075,.102,edge);
            if(high)for(int i=-1;i<=1;i++) Box(w*.35+i*.108,h+.085,front-.038,.085,.083,.126,blue);
        }
        if(apc)
        {
            double mid=(floor+h)/2, dw=w*.57, dh=h-floor-.075;
            Box(0,mid,b+.021,dw*2.08,dh,.135,steel);
            foreach(int s in sides)
            {
                Box(s*dw*.50,mid,b-.046,dw*.952,dh-.064,.065);
                Box(s*dw*.52,mid+.225,b-.083,.227,.124,.037,blue);
                if(high)Box(s*.086,mid-.05,b-.099,.047,.21,.033,steel);
                Box(s*cap*.4,h+.036,b+.615,w*.684,.085,.878,edge);
                Box(s*cap*.4,h+.082,b+.615,w*.628,.065,.815);
            }
        }
        if(compact&&!box) Grate(-.38*w,h,front-.43,w*.59,.71);
        else if(!box) Grate(0,h,b+.51,w*1.34,.687);
        else Grate(-.5*w,h,-.215,.52,.72);
        foreach(int s in sides)
        {
            double x=s*w;
            Box(x*.82,belt-.032,0,w*.373,.075,len-.21,edge);
            if(!wheels)
            {
                // 负重轮后面的扭杆支臂和内侧衬板，把行走机构连到车身下部。
                Box(x*.548,(floor+belt)*.5,.014,w*.118,belt-floor+.084,len*.775,steel);
                int n=id=="leclerc"?6:5;
                for(int i=0;i<n;i++)
                {
                    double z=len*(.277-.555*i/(n-1));
                    Tube(P(x*.694,floor+.037,z),P(x*.567,floor+.245,z+.263),.094,edge,1,7);
                }
            }
            if(box)
            {
                // VAB 4×4 两侧观察窗的装甲遮板、门锁和踏步。
                for(int i=0;i<3;i++)
                {
                    double z=-.331-i*.731;
                    Box(x*.95,h-.308,z,.125,.349,.576,edge);
                    Box(x*1.003,h-.308,z,.042,.296,.498,steel);
                    Box(x*1.027,h-.312,z,.033,.231,.431,blue);
                    Box(x*1.038,h-.101,z,.112,.046,.568);
                    if(high)for(int j=-1;j<=1;j+=2)Box(x*1.052,h-.139,z+j*.193,.073,.11,.065,dark);
                }
                Box(x*.957,h-.205,front-.427,.16,.426,.746,steel);
                Box(x*1.012,h-.208,front-.427,.064,.354,.666,glass);
                Box(x*.81,1.217,front-.348,.243,.749,.834);
                Box(x*.885,1.329,front-.604,.137,.062,.173,dark);
                Box(x*.935,.652,.315,.151,.064,1.424,edge);
                foreach(int end in sides)Box(x*.802,.692,.331+end*.624,.344,.074,.105,steel);
                Box(x*.786,.985,.051,.25,.418,1.122);
                Box(x*.896,.998,.058,.049,.312,1.013,edge);
            }
            if(apc && !box)
            {
                for(int i=0;i<3;i++)
                {
                    double z=-.693-i*.562;
                    Box(x*.93,h-.206,z,.09,.173,.278,edge);
                    Box(x*.958,h-.193,z,.065,.087,.201,blue);
                }
                Box(x*.879,belt+.128,.77,.259,.236,1.519,edge);
                Box(x*.906,belt+.143,.78,.242,.182,1.401);
                if(high)for(int i=-1;i<=1;i+=2)Box(x*.917,belt+.155,.776+i*.421,.246,.196,.053,steel);
            }
            else if(!tank && !box)
            {
                Box(x*.879,belt+.113,b+.604,.287,.249,.916,edge);
                Box(x*.911,belt+.13,b+.603,.245,.205,.852);
                if(id=="aml90")
                {
                    Box(x*.744,.675,.018,.154,.512,.829);
                    Box(x*.791,.667,.026,.126,.436,.719,edge);
                    Box(x*.865,.685,.007,.036,.061,.222,steel);
                }
            }
            if(tank)
            {
                int n=id=="leclerc"?6:4;
                for(int i=0;i<n;i++)
                {
                    double z=(len-.35)*((i+.5)/n-.5);
                    if(id=="leclerc") Box(x*.966,belt-.174,z,.126,.614,(len-.35)/n-.024,i<3?paint:edge);
                    else Box(x*.827,belt+.138,z,w*.317,.274,(len-.35)/n-.036);
                    if(high) Box(x*.974,belt+.065,z,.058,.052,.245,steel);
                }
            }
            if(!tank&&!wheels) Box(x*.811,belt+.11,-.66,.39,.223,len*.39);
            if(id is "amx30" or "amx30b2")
            {
                Rail(x*.871,belt+.135,b+.561,.172,1.057,steel);
                Rail(x*.871,belt+.135,b+.036,.14,.04,black);
            }
            if(id=="leclerc")Box(x*.691,h+.08,b+.31,.42,.19,.56,steel);
            Rail(x*.695,belt+.015,f-.04,.115,.185,steel);
            Rail(x*.695,belt+.015,f+.054,.079,.016,light);
            Box(x*.726,belt,b-.02,.162,.091,.062,red);
            if(!high)continue;
            Box(x*.945,belt+.086,f-.431,.036,.041,.693,steel);
            foreach(int j in sides)Box(x*.945,belt+.053,f-.431+j*.318,.056,.123,.052,edge);
            for(int i=-1;i<=1;i+=2)
            {
                double z=i*(f-.21);
                Box(x*.66,belt-.116,z,.117,.145,.133,steel);
                Box(x*.641,belt-.171,z+.068*i,.174,.056,.115,edge);
            }
            for(int i=0;i<6;i++)Box(x*.966,belt+.012,b+.43+i*(len-.86)/5,.06,.078,.046,steel);
        }
        Box(0,belt-.116,f-.12,.42,.148,.046,dark);
        if(high)for(int i=-2;i<=2;i++)Box(i*.058,belt-.116,f-.094,.036,.069,.012,light);
    }
    void Turret(string id,double w,double h,double b,double f,V gp)
    {
        bool rc=id is "amx10rc" or "aml90",dca=id=="amxdca", mbt=id is "amx30" or "amx30b2", modern=id=="leclerc";
        Up(0,.039,0,w*.81,.114,steel);
        if(id is "amxvci" or "vab")
        {
            Up(0,.107,0,w*.869,.203);
            foreach(int s in sides)Box(s*.246,gp.Y*.58,.16,.059,gp.Y*.91,.502);
            Box(0,gp.Y*.51,.24,.505,.126,.11,steel); Aerial(-.32,.164,-.308);
            return;
        }
        // FL-10 的下部转盘与上部摆动体分开造型，后部装弹鼓、折叠防尘套。
        if(id=="amx13")
        {
            Up(0,.18,0,w*.836,.27,-1,.816);
            Block(.219,w*.71,b+.24,f-.146,.345,w*.79,b+.099,f-.043,steel);
            Block(.324,w*.775,b-.325,f-.042,h,w*.543,b-.293,f-.30);
            foreach(int s in sides)
            {
                Rail(s*.303,h-.12,b-.113,.206,.63);
                Rail(s*.303,h-.12,b-.426,.153,.054,edge);
                if(high)for(int i=0;i<4;i++)Box(s*.83*w,.21+i*.026,.151,.045,.013,.774,dark);
            }
        }
        else if(mbt)
        {
            Loft(V.Zero,V.UnitX,V.UnitZ,V.UnitY,-1,high?20:11,(.019,0,w*.78,f*.843),(.172,-.037,w,f),
                (.474*h,-.054,w*.979,f*.929),(.882*h,-.109,w*.724,f*.73),(h,-.172,w*.531,f*.592));
            Box(0,h*.52,b-.113,w*1.365,h*.64,.63);
            foreach(int s in sides)
            {
                Box(s*w*.921,.406,.03,.194,.205,.49,edge);
                Box(s*w*.924,.411,.272,.126,.102,.032,glass);
                if(high)for(int i=0;i<5;i++)Box(s*w*.788,.245+.066*i,b-.105,.036,.026,.694,steel);
            }
            if(id=="amx30b2")
            {
                Box(-.485,h+.117,.326,.353,.239,.283);
                Box(-.485,h+.128,.47,.244,.122,.024,blue);
            }
            else Rail(-.551,h*.686,f-.265,.23,.297,steel);
        }
        else if(modern)
        {
            Block(.052,w*.724,b+.138,f-.191,.333,w*.926,b,f);
            Block(.319,w*.911,b,f,h,w*.721,b+.17,f-.643);
            foreach(int s in sides)
            {
                Box(s*w*.59,.401,f-.53,w*.722,.576,.669,-1,s*.376);
                Box(s*w*.859,.407,-.495,.351,.51,1.84);
                for(int i=0;i<4;i++)Box(s*w*.903,.68,-1.215+i*.384,.264,.081,.341,edge);
            }
            Box(0,h*.565,b-.18,w*1.56,h*.735,.518);
            Up(-.376,h+.206,.12,.21,.401);
            Box(-.376,h+.272,.314,.29,.161,.04,glass);
            Box(.643,.617,f-.383,.326,.271,.323,black);
            Box(.643,.635,f-.213,.272,.115,.029,glass);
        }
        else if(dca)
        {
            Block(.025,w*.84,b+.17,f-.154,.45,w,b,f-.017);
            Block(.42,w,b,f-.017,h,w*.804,b+.115,f-.447);
            Box(0,h+.153,b+.36,.25,.568,.181,steel);
            Tube(P(0,h+.497,b+.326),P(0,h+.61,b+.6),.222,edge,2.45);
            Tube(P(0,h+.617,b+.624),P(0,h+.678,b+.748),.036,steel);
            foreach(int s in sides)Box(s*w*.617,.662,f-.381,.264,.57,.411,edge);
        }
        else
        {
            Block(.03,w*.712,b+.094,f-.186,.238,w,b,f);
            Block(.232,w,b,f,h,w*(rc?.604:.69),b+.21,f-.255);
            Box(0,h*.424,b+.032,w*1.05,h*.49,.31,edge);
            if(id=="amx10rc")Box(-.527,h+.121,.064,.295,.25,.284);
        }
        if(!dca) Box(0,gp.Y,gp.Z-.103,Min(.644,w*.723),.385,.49,edge);
        double cx=w*.341;
        Hatch(cx,h,-.278,Min(.282,w*.25));
        if(mbt||modern)
        {
            if(mbt) Up(cx,h+.141,-.278,.363,.258,-1,.838);
            Hatch(cx,h+(mbt?.27:.105),-.278,.26);
            Hatch(-cx,h,-.322,.254);
        }
        Aerial(-w*.55,h*.89,b+.292);
        foreach(int s in sides)
        {
            if(id!="amx13")for(int i=0;i<(rc?2:3);i++)
            {
                double x=s*w*.844,z=.188-.145*i;
                Tube(P(x,.221,z),P(x+s*.123,.506,z+.083),.054,steel);
            }
            if(!high)continue;
            double sign=w*(modern?1.023:mbt?.775:dca?1.033:1.006);
            double zMark=b+(mbt?.237:.492);
            Box(s*(sign-.186),.283,zMark,.381,.266,.436,edge);
            Stripe(s*(sign+.012),.287,zMark,.324,false);
        }
    }
    static (double cal,double end) MainGun(string id)=>id switch
    {
        "amx13"=>(.09,3.22),"aml90"=>(.09,3.425),"amx10rc"=>(.105,6.013),
        "amx30" or "amx30b2"=>(.105,6.185),"leclerc"=>(.120,6.44),
        "amxdca"=>(.03,2.941),"amx10p"=>(.02,3.537),_=>(.0127,0)
    };
    void Barrel(string id,int index,double length,double cal)
    {
        bool cannon=cal>.03;
        double r=cannon?cal*.903:cal>.018?.046:.027;
        foreach(int s in id=="amxdca"?sides:new[]{0})
        {
            double x=.246*s;
            Box(x,0,-.024,r*3.61,r*3.18,.365,steel);
            Rail(x,0,length*.5-.048,r,length-.096,cal>.03?paint:steel,.746);
            Rail(x,0,length-.068,r*.938,.136,edge);
            Rail(x,0,length-.002,r*.61,.007,black);
            if(!cannon)
            {
                Box(x,0,.208,.139,.093,.48,steel);
                if(index==0 && id is "amxvci" or "vab")Box(x-.176,0,.014,.211,.2,.297,edge);
                Rail(x,0,.375,r*1.385,.342,steel);
                continue;
            }
            Rail(x,0,.272,r*1.276,.541);
            if(id is "amx13" or "aml90" or "amx10rc")
            {
                Rail(x,0,length-.164,r*1.296,.252,steel);
                foreach(int j in sides)for(int i=0;i<2;i++)Box(x+j*r*1.272,0,length-.208+i*.115,.017,.112,.078,black);
            }
            if(id=="leclerc")
            {
                Rail(.0,0,length*.446,r*1.201,length*.722,edge);
                Box(.0,.117,length-.12,.116,.079,.173,dark);
            }
            for(int i=1;i<=4;i++)Rail(0,0,length*i*.19,r*(id=="leclerc"?1.278:1.068),.039,steel);
        }
    }
}
