using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    int PaintedShield(float x,float y,float r,float a)
    {
        float u=Abs(x),v=Abs(y);
        if (nat=="eb") {
            // 风筝盾的下端比盾钉低。中轴与四臂末端逐渐加宽。
            v=Abs(y+.185f);
            float lo=Min(u,v*1.28f),hi=Max(u,v*1.28f);
            if (u<.745f && y is >-.792f and <.681f && lo<.078f+.226f*hi*hi)
                return lo<.044f+.217f*hi*hi ? p.Edge : 0xffe9b6;
            float disk=(u-.401f)*(u-.401f)+(v-.317f)*(v-.317f);
            if (disk<.005f) return disk<.002f?p.Edge:0xf7d698;
            return id=="eb_spr" ? 0x841c31 : p.Main;
        }
        if(nat=="hj"){
            float d=Max(u,v);
            if(d>.905f || u<.035f || Abs(v+.63f*u-.65f)<.041f) return p.Edge;
            return (int)(6.4f*v+4*u)%2==0 ? p.Dark : 0x72301a;
        }
        if(r>.855f || r is >.69f and <.73f || r<.183f) return p.Edge;
        if(r>.72f || r<.224f) return p.Dark;
        if(nat=="et") return Abs(v+.82f*u-.52f)<.065f || u<.051f ? 0xf3ebd1 : p.Main;
        return r<.46f+.179f*Cos(8*a) ? p.Edge:p.Main;
    }

    // 舍弃母本中与新阵营无关的纹章。头、手、鞍具、马毛在图集中各有自己的区域。
    void Heraldry(byte[] c,int i,float x,float y,int high)
    {
        if (x>1) {
            if (id=="lv_gen" && y>.739f && x<1.51f) {
                float u=Abs((x-1)*9%1-.5f),v=Abs(y*12%1-.5f);
                Set(c,i,y>.955f || v+u<.185f || u<.034f ? p.Edge:p.Main,.89f+.08f*Cos(317*x));
            } else if (id is "lv_kn" or "lv_gen" && y>.563f && x<1.515f && c[i+2]>c[i+1]*1.25f) {
                bool band = y>.943f || y<.604f || Abs((x*9)%1-.5f)<.03f;
                Set(c,i,band?p.Edge:p.Main,.42f+high/161f);
            } else if (y>.635f && x<1.3f && (c[i]>c[i+1]*1.64f || c[i+2]>c[i]*1.34f))
                Set(c,i,p.Main,.15f+high/163f);
            return;
        }
        if (y>.303f && y<.578f && x>.50f && x<.813f) return;
        if (dye && Abs(c[i+3]-200)>26 && !(id is "lv_cav" or "lv_pi" or "lv_kn" && x<.493f && y is >.12f and <.31f)) return;
        bool red=c[i]>c[i+1]*1.51f && c[i]>c[i+2]*1.56f;
        bool blue=c[i+2]>c[i]*1.35f && c[i+2]>c[i+1]*1.13f;
        bool green=c[i+1]>c[i]*1.4f && c[i+1]>c[i+2]*1.27f;
        if (nat=="lv") {
            // 战袍前胸使用圣马可翼狮。
            if (id is "lv_maa" or "lv_gen" or "lv_kn" or "lv_bill" or "lv_cav" or "lv_pi" &&
                    x<.495f && y>.128f && y<.303f) {
                float u=(x-.243f)*11, v=(y-.204f)*11;
                float hem=Abs(y-.294f);
                bool white=id=="lv_bill";
                int sign=white?p.Main:p.Edge;
                int ground=white?0xe0cfad:p.Main;
                int col=hem<.006f || Lion(u,v) ? sign : ground;
                Set(c,i,col,.89f+.05f*Sin(x*422)+.04f*Cos(y*733));
                if(dye) c[i+3]=200;
                return;
            }
            if (id=="lv_gen" && x<.5f && y<.369f && c[i]>c[i+2]*1.45f)
                Set(c,i,p.Main,.88f);
            if (blue||green||red) Set(c,i,p.Main,.15f+high/164f);
            return;
        }
        if (nat=="hk") {
            if ((x<.493f && y<.289f || x>.5f && y>.575f && y<.737f) && (red||blue)) {
                float row=(y*48)%1;
                int col=row<.095f?p.Dark:row is >.44f and <.56f && (x*180)%1<.5f?0xd7bb87:p.Main;
                Set(c,i,col,.19f+high/143f);
            }
            return;
        }
        // 各支甲骑的甲片仍沿用细部明暗与磨损，缀绳和镶边分开设色。
        if (id is "eb_cat" or "et_lan" or "hj_lan" or "lt_lan" or "hj_gen" or "et_gen" && x<.49f && y<.303f) {
            int col=id switch { "eb_cat"=>0x8e7970, "et_lan"=>0x686979, "hj_lan"=>0x514645,
                "lt_lan"=>0x476368, "hj_gen"=>0x8e734e,_=>0x6e777f};
            Set(c,i,red?p.Main:col,.08f+high/139f);
            return;
        }
        if ((red || green || blue) && (y<.308f || x>.818f || x<.485f && y<.65f ||
            x>.5f && x<.703f && y>.575f && y<.738f)) Set(c,i,p.Main,.14f+high/150f);
    }

    // 翼、鬃、头、四足和尾尖的剪影。以战袍前胸的 UV 为原点。
    static bool Lion(float x,float y)
    {
        static bool Oval(float x,float y,float w,float h) => x*x/(w*w)+y*y/(h*h)<1;
        float a=x+.285f, b=y+.041f;
        if (Oval(a,b,.16f,.18f) || Oval(a+.12f,b-.011f,.108f,.059f))
            return !Oval(a+.063f,b+.030f,.024f,.019f);
        if (Oval(a,b,.223f,.236f) && !Oval(a,b,.201f,.209f) && b<.06f) return true;
        if (Oval(x,y-.095f,.32f,.106f) || Oval(x-.25f,y-.135f,.107f,.115f)) return true;
        if(x>-.2f && x<.42f && y<.1f && y>-.21f-.44f*x && y<.05f-.30f*x)
            return x<.036f || (y+.48f+x*.35f)*12%1>.23f;
        if(x>.3f && x<.49f && Abs(x-.405f+.066f*Cos(y*22))<.024f && y>-.14f && y<.15f) return true;
        if(y<.112f || y>.331f) return false;
        return Abs(a+.17f*(y-.13f))<.04f || Abs(x+.125f)<.036f ||
               Abs(x-.11f)<.033f || Abs(x-.26f-.33f*(y-.11f))<.046f;
    }

    public void Medieval(MeshTier t,MeshTier bow)
    {
        int lod=t.Name switch {"k1"=>0,"k0"=>1,"l0"=>2,"l1"=>3,"l2"=>4,_=>5};
        bool steppe=id is "eb_cat" or "et_gd" or "et_lan" or "hj_lan" or "lt_lan" or "lt_gd" or "et_gen" or "hj_gen";
        var m=new Kit(t);
        if (nat=="hk") Kamakura(m,lod,bow);
        if (steppe) {
            // 亮铜包边、缨与札甲各自分区，不染马鬃。
            int dark=nat switch {"eb"=>0x695856,"hj"=>0x303033,"et"=>0x575b62,_=>0x4f585b};
            for(int i=0;i<t.Verts;i++){
                int j=i*4, mat=t.M[j+3];
                if(m.Bone(i)==4 && mat is 39 or 35 && m.P[i].Y>1.696f)
                    Set(t.C,j,nat=="hj"?0x8c2c1c:officer?p.Edge:p.Main,.33f+t.C[j]/248f);
                if(m.Bone(i)==4 && mat==32 && m.P[i].Y>1.565f)
                    Set(t.C,j,officer || m.P[i].Y<1.593f?p.Edge:dark,.4f+t.C[j]/205f);
            }
        }
        if (id is "hj_dao" or "et_bow" or "eb_bow" or "et_ha" or "eb_ha" or "hj_ha" or "lt_ha")
            Headgear(m,lod);
        if(steppe || id is "eb_gen" or "eb_axe" or "eb_cav" or "lv_gen" or "lv_kn" or "lt_gen")
            Detail(m,lod,steppe);
        m.Finish();
    }
}
