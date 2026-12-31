// 与 vehicles.ps1 的 Detail 一起编译。坐标按部件的静止姿势给出，单位为米。
public sealed partial class Detail
{
    static bool NewPiece(string id, string part) => id switch
    {
        "m1126" or "strdv" or "zbl08" or "btr4e" => true,
        "b82a" or "pgz09" or "ztq15" or "boragh" => part is "tur" or "gun",
        "bmp2m" => part=="launcher",
        "t90m" => part=="tur",
        "zbd04a" => part!="hull",
        _ => false
    };

    void Screen(double x,double y,double z,double w,double h,int n)
    {
        Box(x,y,z,w,h,.065,edge);
        if(!high) return;
        for(int j=0;j<n;j++) Box(x,y+h*((j+.5)/n-.5),z+.038,w-.022,.022,.034,steel);
    }
    void Rail(double x,double y,double z,double w,double h,int n)
    {
        for(int j=0;j<=n;j++) Box(x+w*((double)j/n-.5),y,z,.031,h,.038,steel);
        for(int j=0;j<=(high?8:4);j++) Box(x,y+h*((double)j/(high?8:4)-.5),z,w,.019,.032,edge);
    }
    void Aerial(double x,double y,double z,double length)
    {
        Tube(x,y+.09,z,.059,.225,steel,Math.PI/2);
        Tube(x,y+.16+length*.5,z,.012,length,steel,Math.PI/2);
    }
    void Ring(double x,double y,double z,double r)
    {
        Tube(x,y,z,r,.083,steel,Math.PI/2);
        Tube(x,y+.056,z,r*.91,.073,-1,Math.PI/2);
        Box(x,y+.111,z-r*.6,.156,.035,.041,edge);
    }
    void Blocks(double x,double y,double z,double n,double h,double len)
    {
        foreach(int side in new[]{-1,1})
            for(int k=0;k<n;k++)
            {
                double f=z+len*((k+.5)/n-.5),d=len/n-.031;
                Box(side*x,y,f,.187,h,d,-1,0,0,.94);
                if(!high)continue;
                foreach(int j in new[]{-1,1})
                {
                    Box(side*(x+.097),y+.33*h,f+j*.36*d,.03,.056,.059,edge);
                    Box(side*(x+.097),y-.28*h,f+j*.36*d,.026,.056,.059,edge);
                }
            }
    }
    // 两端纵向截面不同的装甲棱台。上体前缘后收，给发动机舱盖、驾驶舱留出斜面。
    void Slab(double y0,double w0,double z0,double f0,double y1,double w1,double z1,double f1,int color=-1)
    {
        V a=P(-w0,y0,z0), b=P(w0,y0,z0), c=P(w0,y0,f0), d=P(-w0,y0,f0);
        V e=P(-w1,y1,z1), f=P(w1,y1,z1), g=P(w1,y1,f1), h=P(-w1,y1,f1);
        Face(a,b,c,d,color); Face(e,h,g,f,color);
        Face(a,e,f,b,color);Face(b,f,g,c,color);
        Face(d,c,g,h,color);Face(a,d,h,e,color);
    }

    void EightWheel(string id)
    {
        bool china=id=="zbl08", heavy=id=="strdv";
        double z=china?-3.64:-3.36, f=china?3.61:3.43, top=china?1.99:2.16, w=china?1.43:1.33;
        if(heavy)
        {
            foreach(int s in new[]{-1,1}) Box(.43*s,.594,-.22,.84,.17,5.58,steel,0,0,.72);
            Slab(.526,.47,z+.19,f-.86,1.16,.89,z,f,steel);
        }
        else Slab(.52,.76,z+.29,f-.84,1.16,.874,z,f,steel);
        Slab(1.14,w-.14,z+.08,f-.28,1.35,w,z,f);
        Slab(1.345,w,z,f,top,w-.227,z+.058,f-1.51);
        // 后板是一扇方形跳板，车顶有两个矩形乘员舱口。
        Box(0,1.381,z,1.63,1.322,.084,steel);
        Box(0,1.381,z-.045,1.484,1.254,.072);
        Box(-.225,1.41,z-.096,.832,1.078,.057,edge);
        Box(-.225,1.41,z-.13,.755,1.012,.036);
        Box(-.486,1.492,z-.171,.057,.197,.052,steel);
        Box(0,top+.009,z+1.489,1.72,.08,1.86,edge);
        Ring(.66,top+.048,f-1.8,.345);
        // 前斜面检修盖、拖钩座和车顶检修口。
        double slope=-Math.Atan2(top-1.35,1.51),nose=(top+1.35)*.5;
        Box(-.442,nose+.021,f-.755,1.059,.044,1.224,edge,0,slope);
        Box(-.442,nose+.037,f-.741,.998,.056,1.154,-1,0,slope);
        Box(0,1.346,f-.012,1.57,.117,.124,edge);
        if(!china){
            Box(.058,top+.042,-.384,1.688,.091,.317,edge);
            Box(.478,top+.062,.318,.733,.157,.803,-1,0,0,.91);
            Ring(.464,top+.143,.328,.298);
        }
        if(high){
            for(int i=0;i<6;i++)Box(-.692+i*.256,1.35,f+.058,.047,.069,.031,rubber);
            for(int j=0;j<5;j++)Box(-.44,nose+.118+j*.038,f-.767-j*.071,.784,.031,.033,steel,0,slope);
            Box(.598,nose+.077,f-.797,.302,.082,.069,edge,0,slope);
            if(!china)for(int j=0;j<8;j++)Box(.182+j*.084,top+.122,-.377,.049,.068,.213,rubber);
        }
        foreach(int s in new[]{-1,1})
        {
            Box(.397*s,top+.062,z+1.489,.733,.061,1.744);
            Box(.37*s,top+.111,z+1.7,.173,.047,.073,steel);
            Box(.866*s,1,z+.128,.214,.842,.514);
            Box(.909*s,1.21,z-.154,.164,.117,.078,0x8b3226);
            Box(.906*s,1.419,z-.154,.159,.098,.077,0xca8826);
            Aerial(.93*s,top-.01,z+.55,s==1?1.83:1.54);
            Tube(.933*s,top+.119,z+1.534,.134,1.388,0x676443);
            foreach(int k in new[]{-1,1}){
                Tube(.933*s,top+.119,z+1.534+.429*k,.145,.043,0x3d3d31);
                Box(.993*s,top+.064,z+1.534+.429*k,.084,.141,.045,edge);
                Box(.599*s,top+.111,z+1.489+.774*k,.183,.047,.089,steel);
            }
            Box(1.011*s,1.458,f-.31,.368,.276,.24,-1,0,0,.82);
            Tube(1.013*s,1.492,f-.166,.118,.128,steel);
            Tube(1.013*s,1.492,f-.094,.083,.043,0xe7d391);
            Box(.841*s,1.074,f-.055,.332,.175,.175,edge);
            Box(.847*s,1.192,f-.205,.265,.233,.356,edge);
            Box(1.03*s,1.618,f-.223,.397,.047,.344,edge);
            Box(1.19*s,1.498,f-.223,.051,.278,.344,edge);
            Box(1.218*s,1.519,f-.173,.017,.093,.139,0xca832d);
            Box(.286*s,1.439,f-.328,.097,.124,.346,steel,0,slope);
            for(int i=0;i<6;i++)
            {
                double t=z+.493+i*.856;
                Box(s*(w-.108),1.71,t,.078,.647,.833,-1,0,0,.99);
                Box(s*(w-.113),2.015,t,.124,.045,.813,edge);
                if(high)for(int h=-1;h<=1;h+=2)
                {
                    Box(s*(w-.061),1.925,t+h*.336,.027,.054,.052,steel);
                    Box(s*(w-.035),1.506,t+h*.336,.042,.056,.052,steel);
                }
            }
            for(int i=0;i<2;i++)
            {
                Box(s*(w+.017),1.674,z+.704+i*.93,.282,.546,.822,heavy?0x595f44:0x515338,0,0,.94);
                if(high)for(int a=-1;a<=1;a+=2)Box(s*(w+.169),1.682,z+.704+i*.93+a*.269,.03,.54,.046,rubber);
            }
            // 轮轴保持独立转动，轮罩与车身一同俯仰。
            foreach(double tire in (china?new[]{2.42,1.1,-.52,-1.88}:new[]{2.24,.87,-.78,-2.15}))
            {
                Box(s*1.103,1.184,tire,.504,.096,1.32,edge);
                Box(s*1.084,.908,tire-.63,.434,.54,.058,rubber,0,.12);
                Box(s*.918,.62,tire,.348,.218,.239,steel);
            }
            if(high)
            {
                Box(s*1.278,2.02,f-1.72,.4,.045,.057,steel);
                Box(s*1.447,2.171,f-1.721,.138,.29,.055,steel);
                for(int j=0;j<3;j++)Box(s*(.866+j*.113),1.5,f-.06,.019,.23,.028,edge);
                for(int j=0;j<2;j++)Box(s*1.017,1.443+.082*j,f-.053,.355,.013,.017,rubber);
                Box(s*(w-.013),1.815,z+3.317,.053,.196,.486,edge);
                Box(s*(w+.019),1.812,z+3.317,.022,.116,.365,steel);
                for(int k=-1;k<=1;k++)Box(s*(w+.041),1.816,z+3.317+k*.103,.028,.072,.034,0xd6ccad);
            }
        }
        Box(-.537,top+.02,f-2.025,.916,.116,.795,steel);
        for(int i=0;i<10;i++) Box(-.537,top+.095,f-2.365+i*.074,.84,.041,.044,edge);
        for(int i=-1;i<=1;i++){
            Box(.678+.184*i,top+.09,f-1.54,.169,.109,.18,steel);
            Box(.678+.184*i,top+.1,f-1.438,.134,.071,.019,glass);
        }
        if(heavy){
            Blocks(1.313,1.594,.932,4,.423,2.84);
            Screen(0,1.331,f+.033,1.24,.268,4);
            foreach(int s in new[]{-1,1}) Box(.871*s,top+.18,-.41,.277,.362,.492,edge,0,0,.814);
        }
        if(china)Screen(0,1.319,3.609,1.32,.31,3);
    }

    void Protector(bool hull,bool tur,bool heavy)
    {
        if(hull){EightWheel(heavy?"strdv":"m1126");return;}
        if(tur)
        {
            Ring(0,.029,0,.39);
            Box(0,.263,0,.369,.378,.376,-1,0,0,.83);
            Box(0,.402,0,.548,.127,.348,steel);
            Box(-.282,.496,0,.235,.315,.399);
            Box(-.282,.492,.221,.197,.249,.093,steel);
            Tube(-.282,.532,.285,.078,.071,glass);
            Tube(-.282,.404,.274,.046,.078,glass);
            Box(.271,.397,0,.242,.343,.411,edge);
            Box(.271,.573,0,.252,.067,.441);
            foreach(int s in new[]{-1,1})for(int j=0;j<2;j++)
                Tube(s*(.258+j*.119),.223,.189,.049,.215,steel,.64);
            return;
        }
        Box(0,0,-.062,.141,.172,.624,steel);
        Box(0,.099,.01,.146,.045,.373,rubber);
        Tube(0,0,.374,.062,.287,steel);
        Tube(0,0,.79,.033,.693,steel);
        Tube(0,0,1.102,.046,.09,rubber);
        if(high)for(int i=0;i<5;i++)Tube(0,0,.266+.044*i,.066,.018,edge);
    }

    void Cannon30()
    {
        Box(0,0,.035,.162,.146,.43,steel);
        Tube(0,0,.411,.092,.358);
        Tube(0,0,1.288,.046,1.738,steel);
        Tube(0,0,2.11,.061,.188,rubber);
        if(high)for(int j=0;j<5;j++) Tube(0,0,.449+.116*j,.06,.062,edge);
    }
    void MissilePair(double x,double y,double z,bool twin)
    {
        int n=twin?2:1;
        Box(x,y-.116,z,.409,.1,1.12,steel);
        for(int j=0;j<n;j++){
            double a=x+(j-(n-1)*.5)*.218;
            Tube(a,y,z,.099,1.364);
            Tube(a,y,z+.68,.095,.035,steel);
            Tube(a,y,z+.7,.079,.022,rubber);
            Tube(a,y,z-.68,.093,.036,steel);
        }
        if(high)foreach(int s in new[]{1,-1})Box(x,y,z+s*.395,n*.216,.228,.061,edge);
    }
    void Carrier(string id,string part)
    {
        bool wheeled=id=="zbl08", russian=id=="b82a", br=id=="bmp2m";
        if(part=="hull"){
            if(wheeled)EightWheel(id);
            if(id=="zbd04a"){
                Skirts(6,1.539,.977,5.97,.433);
                Blocks(1.493,1.33,-.172,7,.35,5.7);
                Box(0,1.482,-2.41,2.53,.088,1.44);
            }
        }
        if(part=="tur"){
            if(br) {
                Sensor(-.439,.555,.492,.286);
                Sensor(.51,.627,-.474,.321,true);
                Box(0,.476,-.996,.735,.375,.42);
                foreach(int s in new[]{-1,1})Box(s*.914,.377,-.06,.519,.255,.521);
            } else if(russian){
                Ring(0,.004,0,.708);
                Box(0,.278,-.039,1.031,.479,1.293,-1,0,0,.713);
                Box(.059,.429,.381,.362,.274,.892,-1,0,0,.81);
                Box(.547,.417,.231,.159,.196,.81);
                Sensor(-.253,.472,-.146,.258);
                Aerial(.29,.474,-.499,1.103);
            } else {
                Ring(0,.037,0,1.027);
                Slab(.092,1.066,-1.09,.954,.663,.839,-.918,.727);
                Box(0,.376,.875,.782,.549,.448,-1,0,0,.829);
                Box(0,.359,-1.104,1.683,.53,.26);
                Sensor(.414,.656,.36,.302);
                Aerial(-.674,.64,-.681,1.39);
                Ring(-.46,.695,-.104,.284);
                foreach(int s in new[]{-1,1}){
                    if(wheeled){
                        Box(s*.97,.417,.02,.346,.138,.21,steel);
                        MissilePair(s*1.097,.489,.021,false);
                    }
                    if(high)for(int k=0;k<3;k++) Tube(.88*s,.487,.626-k*.136,.047,.243,steel,.944);
                }
            }
        }
        if(part=="launcher"){
            MissilePair(.012,0,0,true);
            MissilePair(-2.132,0,0,true);
        }
        if(part=="coax"||part=="gun"&&(wheeled||russian))Cannon30();
        if(part=="gun"&&id=="zbd04a"){
            Tube(0,0,.209,.134,.862);
            Tube(0,0,1.574,.087,2.214,steel);
            Tube(0,0,2.636,.095,.094,edge);
            foreach(double z in new[]{.742,1.638,2.016}) Box(.111,0,z,.373,.212,.066,edge);
        }
    }

    void Defence(string part)
    {
        if(part=="tur"){
            Ring(0,.053,0,1.016);
            Slab(.115,.982,-1.471,1.077,1.183,.771,-1.283,.925);
            Box(0,.537,0,2.444,.345,.711,steel);
            Sensor(.102,1.122,.26,.44,true);
            Box(0,1.392,-.987,.255,.729,.272,edge);
            Box(0,1.83,-1.089,1.722,.737,.231,-1,0,.162);
            Box(0,1.846,-.953,1.578,.625,.086,0x39413c,0,.162);
            Ring(0,.711,1.024,.253);
            Tube(0,.763,1.137,.368,.384,edge);
            Tube(0,.763,1.298,.323,.092);
            foreach(int s in new[]{-1,1}){
                Box(.821*s,.654,-.961,.416,.691,.805,-1,0,0,.858);
                if(high)for(int k=0;k<4;k++)Tube(.742*s,.976,.736-k*.14,.056,.313,steel,1.15);
            }
        } else if(part=="gun"){
            foreach(int s in new[]{-1,1}){
                double x=s*1.13;
                Box(x,0,-.4,.445,.825,2.126);
                Box(x,.073,-1.317,.414,.574,.582,edge);
                Tube(x,0,.754,.151,.683);
                Tube(x,0,1.996,.073,2.529,steel);
                Tube(x,0,3.286,.099,.363,rubber);
                if(high)for(int j=0;j<8;j++) Tube(x,0,1.121+.061*j,.119,.037,edge);
            }
        }
    }
    void Western(string id,string part)
    {
        bool v3=id=="m1v3";
        if(part=="hull"){
            switch(id) {
                case "m2a4":
                    Blocks(1.693,1.401,-.196,7,.886,5.37);
                    Box(0,1.159,2.866,2.455,.252,.918,-1,0,-.64);
                    break;
                case "warup":
                    Blocks(1.578,1.426,-.296,6,.839,5.174);
                    Box(0,1.288,2.736,2.714,.226,1,-1,0,-.72);
                    break;
                case "bulldog":
                    Blocks(1.441,1.438,-.051,6,.71,4.846);
                    Box(0,1.15,2.456,2.554,.36,.814,-1,0,-.8);
                    if(high)Rail(0,1.411,-2.906,2.496,1.041,11);
                    break;
                case "ch2tes":
                    Blocks(1.929,1.106,-.167,7,.837,6.755);
                    Box(0,1.242,3.385,2.694,.221,.815,-1,0,-.679);
                    Rail(0,1.121,-4.137,3.65,.86,15);
                    foreach(int s in new[]{-1,1}) Box(s*1.426,1.029,-3.926,.069,.074,.498,steel);
                    break;
                case "m1v3":
                    Blocks(1.916,1.051,1.471,4,.645,3.472);
                    Box(0,1.04,3.493,2.519,.243,1.005,-1,0,-.694);
                    break;
            }
        }
        if(part=="tur"){
            switch(id) {
                case "bulldog":
                    Box(0,.241,0,.764,.439,.556,-1,0,0,.82);
                    Sensor(-.198,.414,.147,.229);
                    foreach(int s in new[]{-1,1})for(int i=0;i<3;i++)
                        Tube(s*(.232+i*.095),.258,.349,.046,.205,steel,.827);
                    break;
                case "warup":
                    Sensor(.458,.83,.206,.334);
                    Blocks(.984,.428,-.198,3,.409,1.32);
                    break;
                case "ch2tes":
                    Blocks(1.733,.434,-.916,5,.672,2.647);
                    Box(.611,1.045,-1.661,.487,.588,.521);
                    Box(.611,1.368,-1.661,.592,.069,.646,steel);
                    Aerial(.61,1.423,-1.652,1.04);
                    Rail(0,.411,-2.835,3.23,.82,16);
                    foreach(int s in new[]{-1,1})Box(s*1.312,.4,-2.511,.078,.069,.694,steel);
                    break;
                case "m2a4":
                    Box(.369,.643,-1.052,.79,.412,.516,-1,0,0,.91);
                    foreach(int s in new[]{-1,1})Box(.367+s*.254,.867,-1.02,.124,.062,.469,edge);
                    break;
                case "m1v2":
                case "m1v3":
                    Box(-.523,1.057,.091,.738,.262,.635,-1,0,0,.84);
                    Box(-.842,1.211,.136,.246,.338,.422,edge);
                    Sensor(-.285,v3?1.058:1.251,.299,.284);
                    foreach(int s in new[]{-1,1}){
                        Box(1.312*s,.519,-2.575,.663,.461,.477);
                        Box(1.313*s,.786,-2.575,.716,.084,.517,edge);
                        if(v3)Box(1.678*s,.507,-.588,.239,.568,1.812,-1,0,0,.907);
                    }
                    break;
            }
        }
    }
    void Eastern(string id,string part)
    {
        bool ru=id.StartsWith("t"), m=id=="t90m", light=id=="ztq15";
        if(part=="hull"){
            if(ru){
                Blocks(1.786,.934,.173,6,.589,5.874);
                foreach(int s in new[]{-1,1})for(int i=0;i<4;i++)
                    Box(s*(.213+i*.36),1.328,2.441,.338,.146,1.108,-1,0,-.31);
                if(id!="t72b3"){
                    Rail(0,1.122,-3.916,3.517,.664,16);
                    foreach(int s in new[]{-1,1})Box(s*1.486,1.12,-3.689,.069,.069,.494,steel);
                }
            } else {
                if(!light)Blocks(1.846,1.031,1.114,4,.489,3.269);
                if(id=="ztz99a"){
                    Box(0,1.436,2.33,2.811,.101,1.19,-1,0,-.316);
                    for(int j=-3;j<=3;j++)Box(j*.4,1.508,2.35,.377,.047,1.134,-1,0,-.316);
                }
            }
        }
        if(part=="tur"){
            if(m || light){
                LowTurret(false);
                Slab(.051,light?1.367:1.533,-1.813,1.242,.652,light?1.189:1.386,-1.731,1.009);
                Box(0,.426,-1.619,2.483,.548,m?.946:.69,-1,0,0,.959);
                foreach(int s in new[]{-1,1}){
                    Box(.904*s,.375,1.013,1.222,.563,.587,-1,.523*s,0,.81);
                    if(m)for(int j=0;j<4;j++)
                        Box(s*(.521+j*.291),.391,1.576-j*.159,.321,.475,.188,-1,s*.5,-.35);
                    if(m)for(int j=0;j<4;j++)
                        Box(s*1.517,.422,.613-j*.447,.248,.521,.431,-1,0,0,.857);
                    if(high)for(int i=0;i<4;i++) Tube(s*1.35,.727,-.12-i*.137,.058,.259,steel,1.012);
                }
                Sensor(-.702,.685,-.713,m?.442:.368,true);
                Sensor(.711,.676,.587,.334);
                if(m){
                    Box(.491,1.049,-.193,.389,.31,.421,-1,0,0,.81);
                    Sensor(.302,1.114,-.139,.223);
                    if(high) Rail(0,.394,-2.194,2.647,.566,14);
                }
            } else if(ru){
                Sensor(.819,.692,.623,.297);
                foreach(int s in new[]{-1,1}){
                    for(int k=0;k<4;k++){
                        double z=1.568-.167*k;
                        Box(s*(.538+k*.31),.393,z,.341,.361,.211,-1,s*.537,-.459);
                    }
                    if(id=="t80bvm")for(int k=0;k<4;k++) Box(s*1.468,.391,.538-k*.414,.186,.395,.394,-1,0,0,.834);
                }
            } else if(id=="ztz99a"){
                foreach(int s in new[]{-1,1}){
                    Box(s*1.57,.418,-.191,.256,.601,1.387,-1,0,0,.866);
                    for(int j=0;j<4;j++){
                        double x=.559+j*.29,z=1.727-j*.163;
                        Box(s*x,.479,z,.335,.252,.578,-1,s*.525,-.582);
                        Box(s*x,.197,z,.335,.252,.578,-1,s*.525,.582);
                    }
                }
                Sensor(1.068,.738,-.928,.4);
                Aerial(-1.168,.701,-1.299,1.395);
            }
        }
        if(part=="gun"&&light){
            Tube(0,0,2.022,.092,4.321);
            Tube(0,0,3.022,.129,.477,edge);
            Tube(0,0,4.246,.108,.296,steel);
            foreach(double at in new[]{.71,1.323,2.06,3.74})Tube(0,0,at,.102,.044,steel);
        }
    }
    void Parus(string part)
    {
        if(part=="gun"){Cannon30();return;}
        if(part=="tur"){
            Ring(0,.032,0,.769);
            Slab(.106,.815,-.858,.61,.748,.613,-.741,.536);
            Box(0,.496,.736,.453,.516,.361,-1,0,0,.776);
            Box(.677,.393,0,.511,.218,.67);
            MissilePair(.894,.619,-.022,true);
            Box(-.711,.507,-.166,.324,.361,.956,edge);
            Tube(-.708,.514,.398,.089,.326,steel);
            Sensor(-.329,.74,-.114,.345,true);
            Aerial(.559,.706,-.612,1.114);
            if(high)for(int j=-2;j<3;j++)Tube(-.624+j*.104,.272,.668,.043,.267,steel,.699);
            return;
        }
        Slab(.504,.791,-3.551,2.887,1.179,.913,-3.703,3.618,steel);
        Slab(1.132,1.294,-3.701,3.521,1.316,1.398,-3.711,3.62);
        Slab(1.31,1.399,-3.71,3.62,1.99,1.153,-3.697,3.108);
        Box(0,1.601,3.344,2.336,.133,.436,-1,0,-.671);
        Box(0,1.207,3.636,1.612,.307,.127,edge);
        Box(0,1.989,.902,1.983,.116,1.334);
        for(int j=0;j<12;j++) Box(.148,2.058,.493+.078*j,1.314,.038,.043,steel);
        Box(0,1.278,-3.698,1.751,1.35,.086,edge);
        foreach(int s in new[]{-1,1}){
            Box(s*.417,1.32,-3.762,.792,1.192,.081);
            Box(s*.421,1.641,-3.812,.384,.198,.041,steel);
            Box(s*.417,1.624,-3.838,.341,.111,.024,glass);
            Box(s*.156,1.279,-3.837,.08,.168,.066,steel);
            Box(s*.597,1.967,2.67,1.195,.527,.832,-1,0,0,.88);
            Box(s*.566,1.991,3.082,.99,.371,.069,steel,0,-.117);
            Box(s*.566,1.987,3.118,.893,.29,.041,glass,0,-.117);
            Box(s*.573,2.208,3.155,1.041,.069,.305,-1,0,.178);
            Ring(s*.61,2.232,2.571,.289);
            Ring(s*.47,2.021,-2.7,.386);
            Box(s*1.212,1.654,2.526,.121,.849,.916);
            Box(s*1.279,1.935,2.526,.034,.224,.56,steel);
            Box(s*1.31,1.934,2.526,.038,.177,.476,glass);
            Tube(s*1.024,1.422,3.528,.14,.147,steel);
            Tube(s*1.024,1.422,3.617,.089,.056,0xe4d5ac);
            Box(s*1.269,1.626,.625,.168,.695,2.293,-1,0,0,.9);
            if(high)for(int k=0;k<10;k++)Box(s*1.347,1.565,.319+k*.135,.047,.434,.043,steel);
            Box(s*1.206,1.624,-2.311,.276,.711,2.574,-1,0,0,.891);
            for(int j=0;j<3;j++){
                Box(s*1.351,1.647,-1.537-j*.783,.045,.503,.653,edge);
                Box(s*1.379,1.643,-1.537-j*.783,.032,.454,.597);
            }
            Box(s*1.088,1.372,-3.728,.198,.142,.071,0x8c372a);
            foreach(double z in new[]{2.42,1.1,-.52,-1.88}){
                Box(s*1.076,1.172,z,.479,.081,1.28,edge);
                Box(s*1.04,.859,z-.63,.431,.597,.047,rubber,0,.139);
                Box(s*.889,.594,z,.303,.191,.264,steel);
            }
            if(high)Aerial(s*1.066,1.999,-3.332,1.743);
        }
    }
    void Partner(string id,string part)
    {
        bool hull=part=="hull",tur=part=="tur";
        switch(id){
            case "t64bv17":
                if(hull){
                    Skirts(7,1.759,.814,5.898,.564);
                    foreach(int s in new[]{-1,1})for(int i=0;i<6;i++){
                        Box(s*(.144+.238*i),1.304,2.493,.219,.139,1.109,-1,0,-.281);
                        Box(s*1.761,1.194,2.19-.728*i,.154,.236,.688);
                    }
                }
                if(tur){
                    Sensor(.627,.746,.664,.298);
                    foreach(int s in new[]{-1,1})for(int j=0;j<5;j++){
                        double a=.33+j*.244;
                        foreach(int k in new[]{-1,1})Box(s*1.614*Math.Sin(a),.365+k*.126,1.629*Math.Cos(a),.361,.239,.168,-1,s*a,-k*.269);
                    }
                }
                break;
            case "m2ods":
                if(hull){
                    Skirts(6,1.608,1.027,5.526,.576);
                    Blocks(1.657,1.58,-.317,6,.712,4.967);
                    Sensor(.502,1.811,1.774,.194);
                }
                if(tur)Box(-.927,.293,-.175,.327,.463,1.313,-1,0,0,.848);
                break;
            case "m1sa":
                if(hull){
                    Skirts(7,1.844,1.012,6.501,.613);
                    Blocks(1.841,1.268,1.367,5,.479,3.997);
                }
                if(tur){
                    Sensor(-1.084,.815,.832,.317);
                    Screen(1.277,.476,-2.531,.637,.394,5);
                    foreach(int s in new[]{-1,1})Box(s*1.576,.366,-1.674,.226,.398,1.636);
                }
                break;
            case "boragh":
                if(hull){
                    Box(0,1.501,-.832,2.352,.333,3.711,-1,0,0,.923);
                    foreach(int s in new[]{-1,1}){
                        Box(.576*s,1.697,-1.934,.811,.089,1.143);
                        Box(.578*s,1.772,-1.794,.189,.062,.061,edge);
                        Aerial(.992*s,1.611,-2.471,1.556);
                    }
                }
                if(tur){
                    Ring(0,.237,0,.464);
                    Box(0,.413,0,.557,.356,.397,-1,0,0,.849);
                    Box(0,.452,.296,.743,.379,.086,-1,0,-.282);
                    foreach(int s in new[]{-1,1}) Box(.344*s,.486,.012,.064,.453,.664,-1,0,0,.867);
                }
                if(part=="gun"){
                    Box(0,0,-.037,.163,.146,.586,steel);
                    Box(.176,-.019,-.078,.183,.268,.223,edge);
                    Tube(0,0,.606,.036,.931,steel);
                    Tube(0,0,1.066,.06,.129,rubber);
                    if(high)for(int i=0;i<7;i++)Tube(0,0,.292+.033*i,.053,.016,rubber);
                }
                break;
            case "t72s":
                if(hull)Skirts(6,1.735,.877,5.638,.538);
                if(tur)foreach(int s in new[]{-1,1}) for(int i=0;i<4;i++) Box(s*(.612+.294*i),.391,1.55-.186*i,.316,.304,.189,-1,.529*s,-.313);
                break;
            case "m60ir":
                if(tur)foreach(int s in new[]{-1,1})Box(s*1.296,.456,-.937,.254,.476,1.117,-1,0,0,.869);
                break;
        }
    }
    void Recent(string id,string part)
    {
        switch(id){
            case "m1126":case "strdv": Protector(part=="hull",part=="tur",id=="strdv");break;
            case "zbl08":case "b82a":case "bmp2m":case "zbd04a":Carrier(id,part);break;
            case "pgz09":Defence(part);break;
            case "btr4e":Parus(part);break;
            case "m1sa":case "m2ods":case "t64bv17":case "boragh":case "t72s":case "m60ir":Partner(id,part);break;
            case "m2a4":case "m1v2":case "m1v3":case "warup":case "bulldog":case "ch2tes":Western(id,part);break;
            case "t90m":case "t72b3":case "t80bvm":case "ztz96a":case "ztz99a":case "ztq15":Eastern(id,part);break;
        }
    }
}
