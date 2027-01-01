using static System.MathF;
sealed partial class Model
{
    void Navy() {
        bool officer=role=="noff";
        if(historic || officer) {
            if(officer){
                foreach(int s in sides){
                    Line(19,6,web,2,3,P(s*94,1329,123),P(s*89,1382,98),P(s*91,1410,39));
                    if(fine)for(int i=0;i<3;i++)
                        Box(s*94,1341+8*i,122-i*4,20,5,5,brass);
                }
                Bag(75,998,168,89,88,47,hide,1);
            } else {
                // 软领、后背方领边线、领结，工作衫不加水手领。
                foreach(int s in sides) {
                    bool work=nat=="xu";
                    if(!work) {
                        Line(26,8,web,2,3,P(s*112,1393,54),P(s*83,1350,119),P(s*22,1238,178),P(0,1202,182));
                        if(fine) Line(4,3,0xc3c1af,2,3,P(s*108,1395,58),P(s*82,1352,125),P(s*21,1238,184));
                        Line(25,7,web,2,3,P(s*114,1398,40),P(s*130,1380,-70),P(s*128,1300,-112),P(s*123,1176,-106));
                    }
                    if(work && s>0)Pocket(s,0x708597);
                }
                if(nat!="xu"){
                    if(fine && nat is "wr" or "xr" or "wf" or "xf"){
                        for(int a=0;a<5;a++)Box(0,1271+14*a,164-5*a,70-7*a,6,7,0x344a6a);
                    }
                    Box(0,1194,185,23,29,13,black);
                    foreach(int s in sides)Bar(P(0,1183,185),P(16*s,1110,176),21,7,black);
                    if(fine)for(int i=0;i<2;i++)Box(0,1177+10*i,-110,251,4,5,0xc8c5b3);
                }
            }
            return;
        }
        foreach(int s in sides) {
            Shoulder(s,web,52);
            Bag(72*s,1225,173,102,169,62,web);
            if(fine) {
                Box(s*81,1276,207,54,28,4,0xaaa98f);
                Box(s*81,1266,210,53,3,2,Tone(web,.62f));
                Box(s*141,1178,68,30,70,143,edge);
            }
        }
        Box(0,1197,-111,252,238,49,web);
        Box(0,1155,202,233,25,7,edge);
        if(fine) {
            Box(0,1154,208,37,27,10,black,2,2);
            Box(0,1154,214,26,15,4,metal,2,0);
            for(int i=0;i<2;i++)Box(0,1241+i*29,-137,184,17,4,0xb0b4aa);
            Bag(-103,1015,156,67,118,40,edge,1);
        }
    }
    void Crew() {
        if(vehicle){
            // 连体工作服胸袋及拉链，车内不带大背囊。
            Pocket(-1,web);Pocket(1,web);
            if(!fine)return;
            Line(8,6,edge,2,2,P(0,1032,162),P(0,1198,180),P(0,1329,135));
            Box(0,1316,147,11,17,4,metal,2,0);
            if(!historic){
                Line(6,6,black,2,2,P(-85,1383,96),P(-138,1310,125),P(-133,1240,166));
                Box(-126,1244,162,33,44,23,black,2,2);
                Box(-131,1248,175,15,17,4,metal,2,0);
            }
            return;
        }
        foreach(int s in sides) {
            // 飞行服的救生背带和快速解脱扣。保留原有风镜、氧气面罩或旋翼机耳罩。
            Line(32,10,web,2,3,P(s*116,1395,76),P(s*110,1349,123),P(s*90,1260,183),P(s*72,1122,176),P(s*45,1052,169));
            if(fine){
                Box(s*84,1224,193,43,38,9,metal,2,0);
                Box(s*84,1224,200,30,19,6,edge);
                Box(s*84,1225,205,37,6,6,metal,2,0);
                Box(s*43,1059,176,30,20,12,metal,1,0);
            }
        }
        if(historic && fresh) {
            Bag(-103,1014,157,83,117,54,web,1);
            if(fine){
                Box(0,1116,183,65,51,16,edge,2,2);
                Box(0,1116,192,45,31,7,metal,2,0);
                foreach(int s in sides)Box(19*s,1116,197,7,27,4,brass,2,0);
            }
        }
        if(!historic)Bag(-96,957,161,73,97,45,web,1);
        if(fine && !historic && role=="plt") {
            Line(5,5,black,4,2,P(-109,1532,59),P(-83,1481,144),P(-21,1477,170));
            Box(-21,1477,173,28,12,14,black,4,2);
        }
    }
    void Pocket(int side,int color,float shift=0) {
        float x=side*62;
        Line(80,10,color,2,3,P(x,1120,168+shift),P(x,1194,179+shift),P(x,1231,176+shift));
        Box(x,1217,185+shift,83,32,6,Tone(color,1.09f));
        if(!fine)return;
        Box(x,1211,190+shift,8,8,4,edge,2,2);
        Box(x,1202,189+shift,78,2,2,Tone(color,.7f));
        Bar(P(x,1126,175+shift),P(x,1199,186+shift),11,3,Tone(color,.89f));
    }
    void Legacy() {
        bool british=nat is "wb" or "wu";
        bool gun=role=="crw", officer=role=="hq";
        if(officer){
            // 有斜肩带的军官补地图包，不在胸前勋章上再叠一套弹药具。
            Bag(-131,941,131,116,147,51,web,0);
            Line(22,8,web,2,2,P(-116,1012,145),P(-127,1103,153),P(-136,1225,164),P(-115,1367,110),P(-111,1409,39));
            if(fine) {
                Box(-132,944,161,55,31,6,edge,0,2);
                Box(-134,945,165,39,15,3,0xbda47c,0);
            }
            return;
        }
        if(gun) {
            Bag(108,1026,166,96,93,58,web,1);
            if(fine){
                Box(104,1021,197,60,14,6,edge,1);
                Box(107,1020,201,34,5,4,metal,1,0);
                if(!british)Pocket(-1,fabric);
            }
            return;
        }
        if(british){
            // 08 织带装具的两排多格弹袋和胸前防毒面具包。
            foreach(int s in sides) {
                for(int i=0;i<3;i++)
                    Bag(s*(62+i*39),1015,187-12*i,37,87,44,web,1);
                if(lod<3)for(int i=0;i<2;i++)
                    Bag(s*(86+39*i),1092,184-11*i,37,72,38,web);
                if(fine)Box(47*s,1248,232,17,4,4,0x705e42);
            }
        } else if(nat=="xb") {
            foreach(int s in sides) {
                Bag(s*99,1062,178,96,168,74,web);
                if(fine){
                    Box(s*99,1065,218,19,122,5,Tone(web,.89f));
                    Box(s*99,1048,222,18,12,3,brass,2,0);
                }
            }
        } else if(nat=="xu"){
            foreach(int s in sides) {
                Pocket(s,fabric);
                for(int i=0;i<3;i++)Bag(s*(51+i*43),1010,171-i*12,44,95,48,web,1);
            }
        } else if(historic){
            bool german=nat is "wd" or "xd" or "wa";
            foreach(int s in sides) {
                int n=german?3:2;
                for(int i=0;i<n;i++)
                    Bag(s*(64+37*i),1017,166-10*i,n==3?37:48,86,55,web,1);
                if(nat is "xd" or "xi" or "xj" or "xc")Pocket(s,fabric);
            }
            if(german || nat=="wf"){
                // 肋条式面具筒贴腰后，略向右偏，短绑带随骨盆活动。
                float x=99,z=-189;
                Lathe(fine?14:8,edge,0,3,(x,827,z,41,40),(x,1030,z,42,41));
                if(fine) {
                    for(int i=0;i<7;i++){
                        float y=841+i*28;
                        Lathe(14,web,0,3,(x,y,z,45,44),(x,y+6,z,45,44));
                    }
                    Box(x,1010,z-46,22,28,6,metal,0,0);
                }
            }
        } else if(nat=="vc" || nat=="zc" || nat=="vn") {
            // 既有胸挂保留，补两侧小袋与帆布水壶套。
            foreach(int s in sides)Bag(135*s,1116,165,42,104,47,web);
            Bag(139,978,-93,84,134,81,web,1,-1);
            if(fine)Box(139,1055,-93,32,22,30,edge,1,2);
        } else {
            bool heavy=nat is "za" or "zr";
            foreach(int s in sides) {
                if(nat is "vr" or "vb" or "va")Shoulder(s,web);
                Bag(s*97,1054,heavy?204:179,85,127,57,web);
                if(heavy && fine) {
                    Bag(s*76,1189,197,79,102,26,web);
                    Box(s*62,1278,193,76,21,7,edge);
                }
            }
            if(nat=="zb" && fine)Pocket(-1,web);
        }
    }
}
