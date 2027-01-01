// 法军手持装备。保留骨架原点，沿局部 Y 向前，Z 向上。与 ../ArmBake.cs 一起编译。
using System;
using System.IO;
using Era.Io;

public static partial class ModernArmBake
{
    public static void RunFrench(string dir) => Bake(dir,"mx",[
        ("slr","mas49"),("stl","mat49"),("l7","aa52"),("l96","frf1"),("l96","frf2"),
        ("l85","famas"),("rpg2","apx73"),("cg","apx89"),("cg","apilas"),("stn","mistral")
    ],(m,key,i)=>new Model(i,m,key).Build());

    sealed partial class Model
    {
        public Model(int level,RMesh mesh,string key)
        {
            lod=level;sides=level==0?16:level==1?10:6;
            if(mesh.NX!=8||mesh.NB!=4)throw new InvalidDataException(key);
            const int wood=0x79472f, hard=0x262e26;
            for(int i=0;i<mesh.Verts;i++){
                mesh.Pos(i,out float u,out float v,out float w);
                int h=i*4,color=mesh.B[h]<<16|mesh.B[h+1]<<8|mesh.B[h+2];
                byte mat=mesh.B[h+3];
                switch(key){
                    case "mas49":
                        if(v>.22f)v=.22f+(v-.22f)*.79f;
                        if(v<-.08f||v>.172f&&v<.473f&&w<.054f)color=wood;
                        if(v<.19f&&w>.053f)w=.053f+(w-.053f)*.18f;
                        if(v>.02f&&v<.18f&&w<-.04f)w=-.04f+(w+.04f)*.5f;
                        break;
                    case "mat49":
                        // 换直下弹匣和伸缩金属托，压回原型侧置的弹匣。
                        if(u<-.031f)u=-.031f+(u+.031f)*.04f;
                        if(v<-.11f){u*=.68f;w*=.5f;}
                        if(v>.12f)v=.12f+(v-.12f)*1.06f;
                        if(mat!=4)color=steel;
                        break;
                    case "aa52":
                        if(v<-.11f)color=hard;
                        if(v>.12f&&v<.44f&&w<.028f)color=steel;
                        if(v>.39f)v=.39f+(v-.39f)*.96f;
                        break;
                    case "frf1": case "frf2":
                        if(w<.052f&&v<.41f&&mat!=4&&mat!=7)color=key=="frf1"?wood:hard;
                        if(v>.37f)v=.37f+(v-.37f)*.92f;
                        break;
                    case "famas":
                        // 去掉原型的光学瞄具，换高提把和折叠两脚架。
                        if(w>.049f)w=.049f+(w-.049f)*.045f;
                        if(v<-.10f&&w<-.055f)w=-.055f+(w+.055f)*.78f;
                        if(v<.33f&&mat!=4)color=polymer;
                        if(v>.23f)v=.23f+(v-.23f)*.94f;
                        break;
                    case "apx73":
                        if(v>.18f){u=.13f+(u-.13f)*.83f;w=.077f+(w-.077f)*.83f;}
                        if(mat!=4)color=olive;
                        break;
                    case "apx89": case "apilas":
                        v*=key=="apilas"?1.13f:1.045f;
                        if(mat!=4&&mat!=6)color=key=="apilas"?green:olive;
                        break;
                    case "mistral":
                        v*=1.20f;
                        if(mat!=4&&mat!=6)color=hard;
                        break;
                }
                p.Add(u);p.Add(v);p.Add(w);Color(color,mat);
            }
            n.AddRange(mesh.N);x.AddRange(mesh.X);t.AddRange(mesh.I);
            switch(key){
                case "mas49":
                    Box(0,.33f,.022f,.046f,.315f,.049f,wood,15);
                    Round(0,.478f,.033f,.026f,.02f,dark);
                    if(lod<2) { Box(.032f,.01f,.045f,.018f,.024f,.024f,steel);Box(0,.47f,.07f,.011f,.06f,.014f,steel); }
                    break;
                case "mat49":
                    Box(0,.102f,-.061f,.027f,.043f,.206f,dark);
                    Box(0,.102f,.001f,.041f,.059f,.094f,steel);
                    foreach(float s in new[]{-1f,1f})Round(s*.018f,-.212f,.026f,.0046f,.278f,dark);
                    Bar(new(0,-.347f,.025f),new(0,-.347f,-.063f),.041f,.012f,dark);
                    break;
                case "aa52":
                    Bar(new(.018f,.18f,.054f),new(.018f,.252f,.104f),.013f,.012f,steel);
                    Round(.018f,.304f,.104f,.013f,.116f,hard,15);
                    Box(0,.191f,.041f,.069f,.173f,.057f,steel);
                    break;
                case "frf1": case "frf2":
                    if(key=="frf2")Round(0,.527f,.036f,.022f,.36f,polymer,15);
                    Box(0,-.238f,.049f,.052f,.164f,.034f,polymer,15);
                    Round(0,.353f,.028f,.031f,.024f,steel);
                    break;
                case "famas":
                    Box(0,.041f,.10f,.032f,.345f,.026f,polymer,15);
                    foreach(float y in new[]{-.114f,.19f})Box(0,y,.072f,.032f,.04f,.064f,dark,15);
                    foreach(float s in new[]{-1f,1f}){
                        Bar(new(s*.035f,.236f,.049f),new(s*.033f,-.05f,.045f),.007f,.01f,steel);
                        Round(s*.032f,.238f,.044f,.013f,.013f,black,1,true);
                        if(lod<2)for(int i=0;i<7;i++)Box(s*.024f,.081f+i*.019f,.019f,.005f,.009f,.024f,steel);
                    }
                    if(lod==0)foreach(float y in new[]{.30f,.32f,.34f,.36f})Round(0,y,.033f,.014f,.008f,dark);
                    break;
                case "apx73":
                    Round(.104f,.175f,.074f,.037f,.43f,olive,15);Round(.104f,.38f,.074f,.043f,.029f,black);
                    break;
                case "apx89": case "apilas":
                    float r=key=="apilas"?.063f:.05f;
                    Round(.13f,.029f,.114f,r,.808f,green,15);
                    foreach(float y in new[]{-.359f,.408f})Round(.13f,y,.114f,r+.008f,.045f,dark);
                    if(key=="apilas")Box(.014f,.027f,.082f,.024f,.046f,.211f,olive,15);
                    break;
                case "mistral":
                    Round(.099f,.047f,.104f,.057f,1.286f,green,15);
                    Round(.099f,.683f,.104f,.061f,.045f,dark);
                    Box(.018f,.058f,.041f,.092f,.202f,.095f,olive,15);
                    break;
            }
        }
    }
}
