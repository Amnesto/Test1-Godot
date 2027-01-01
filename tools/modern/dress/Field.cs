using static System.MathF;

sealed partial class Model
{
    void Infantry() {
        bool radio=role=="hq" || operatorKit && role!="crw";
        foreach(int s in sides) {
            Shoulder(s,web,plates?48:32);
            if(fine){
                Box(s*111,1007,147,17,52,12,edge,1);
                Box(s*111,1004,155,23,11,5,metal,1,0);
                Bag(s*150,941,66,73,101,77,web,0);
            }
        }
        if(plates) Armour(); else BeltOrder();
        if(lod>=3)return;
        if(role!="crw"){
            int center=plates?-180:-150;
            if(!radio || operatorKit) {
                int w=role=="ran"?175:200;
                Bag(0,1197,center,w,221,85,web,2,-1);
                if(fine){
                    Bag(0,1176,center-53,w-37,116,33,Tone(web,.88f),2,-1);
                    foreach(int s in sides)Line(14,7,edge,2,3,P(67*s,1290,center-37),P(65*s,1091,center-45));
                }
            }
        }
        if(radio) {
            int x=operatorKit?114:59;
            int z=operatorKit?-147:-145;
            Box(x,1223,z,84,185,80,edge);
            Bag(x,1207,z-16,90,155,67,web,2,-1);
            if(fine){
                Box(x-18,1311,z,32,18,30,black,2,2);
                Box(x+17,1329,z,10,35,11,black,2,2);
                Line(4,4,black,2,2,P(x+17,1346,z),P(x+23,1475,z-10),P(x+25,role=="hq"?1650:1536,z-25));
                Line(5,5,black,2,2,P(x,1301,z-5),P(109,1393,-60),P(112,1423,14),P(107,1367,119),P(102,1291,162));
                Box(106,1286,166,37,55,25,black,2,2);
                for(int a=0;a<4;a++)Box(106,1278+6*a,179,25,2,2,metal,2,2);
            }
        }
        if(!fine)return;
        foreach(int s in sides) {
            byte leg=(byte)(s>0?13:16);
            Bag(s*166,684,41,53,133,112,Tone(fabric,.89f),leg);
            Box(s*192,722,41,9,37,100,Tone(fabric,1.1f),leg);
            if(guard)Box(s*197,705,44,8,8,8,edge,leg,2);
        }
        Bag(guard?-138:139,1022,-101,78,138,95,web,1,-1);
        if(operatorKit || role=="ran"){
            // 护膝随小腿弯曲，护板只包住膝前。
            foreach(int s in sides) {
                byte shin=(byte)(s>0?14:17);
                float x=s*147;
                Lathe(14,edge,shin,2,(x+6*s,392,78,36,12),(x,422,85,55,24),
                    (x-4*s,471,85,58,22),(x-9*s,492,80,43,12));
                for(int i=0;i<3;i++)Box(x-i*3*s,427+i*16,107,65,6,6,web,shin,2);
            }
        }
    }
    void Armour() {
        bool heavy=nat is "ua" or "ub" or "ur" or "yr" or "uf" or "yp" || role=="mar";
        int width=heavy?161:148;
        int front=heavy?205:198;
        int bottom=heavy?1012:1053;
        // 椭圆护腰及前后插板沿胸廓收口，不再是一块悬空的方板。
        Lathe(lod<2?28:12,web,2,3,(0,bottom,39,width-3,140),(0,bottom+29,39,width+11,151),
            (0,1170,35,width+20,163),(0,1240,34,width+18,159),(0,1300,30,width-8,136),
            (0,1345,25,108,100));
        foreach(int s in sides) {
            float z=s>0?front:-139;
            Box(0,1163,z-23*s,247,238,48,web);
            Box(0,1294,z-42*s,198,70,42,web);
            Line(233,19,web,2,3,P(0,1250,z-6*s),P(0,1321,z-29*s));
            if(fine){
                Line(8,6,edge,2,3,P(s*125,bottom+37,front-4),P(s*122,1247,front+3),P(s*96,1325,front-20));
                Box(s*150,1145,64,35,125,176,edge);
                for(int a=0;a<4;a++)Box(s*168,1100+a*31,74,8,17,133,web);
            }
        }
        int n=role=="crw" || role=="hq"?2:nat is "yr" or "yc" or "uc" or "ur"?4:3;
        float step=n==4?60:76;
        for(int i=0;i<n;i++) {
            float x=(i-(n-1)*.5f)*step;
            bool open=(operatorKit || role=="ran") && nat is "ya" or "yb" or "yk";
            Bag(x,1128,front+21,step-3,open?108:145,47,Tone(web,1+(i%2)*.055f));
            if(open && fine){
                Box(x,1193,front+25,60,36,21,edge,2,2);
                Line(5,4,black,2,2,P(x-20,1160,front+46),P(x,1217,front+31),P(x+16,1159,front+45));
            }
        }
        if(fine) {
            for(int r=0;r<3;r++) {
                int z=front+4-6*r;
                Box(0,1223+22*r,z,225-8*r,14,6,Tone(web,1.11f));
                for(int x=-87;x<=87;x+=29)Box(x,1223+22*r,z+4,2,14,2,Tone(web,.72f));
            }
            Box(0,1272,front-2,97,34,9,Tone(web,.8f),2,2);
            Box(0,1273,front+3,77,15,3,Tone(web,1.21f));
            if(heavy){
                // 早期大面积软护甲有外置颈部及下腹防片，后期轻型插板背心收短。
                if(!operatorKit && role!="ran"){
                    Lathe(18,web,2,3,(0,1310,27,110,108),(0,1362,26,101,91),(0,1394,26,92,86));
                    Box(0,1348,128,84,62,22,edge);
                    Box(0,1353,140,67,48,8,web);
                    Lathe(14,web,1,3,(0,891,168,62,12),(0,957,172,103,15),(0,1025,170,116,16));
                }
                Line(46,25,web,2,3,P(-92,1334,92),P(-78,1372,26),P(-83,1341,-62));
                Line(46,25,web,2,3,P(92,1334,92),P(78,1372,26),P(83,1341,-62));
            }
        }
    }
    void BeltOrder() {
        bool iraq=nat is "zi" or "uq";
        if(iraq){
            Box(0,1132,176,270,154,22,web);
            for(int i=-1;i<=1;i++)Bag(i*80,1133,204,75,153,53,web);
            if(fine) foreach(int s in sides)Bag(136*s,1119,163,42,112,46,edge);
        } else foreach(int s in sides){
            int z=role=="crw"?168:178;
            Bag(s*97,1042,z,86,role=="crw"?91:143,59,web);
            if(fine && nat=="vf") {
                Box(s*97,1042,z+26,10,128,6,hide,2,2);
                Box(s*97,1021,z+31,15,14,4,metal,2,0);
            }
        }
        if(fine){
            if(!iraq)foreach(int s in sides) {
                Pocket(s,fabric);
                if(nat=="zf")Box(75*s,1264,165,71,16,7,edge);
            }
            Box(0,1002,167,51,37,7,metal,1,0);
            Box(0,1002,171,38,25,4,edge,1);
            Bag(-106,1018,-102,102,119,62,web,1,-1);
        }
    }
}
