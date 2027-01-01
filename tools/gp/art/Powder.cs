using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 服装图集左上是躯干，右上为袖口，下方为裤腿和衣摆。右半马匹及皮革另用原材质。
    void Uniform(byte[] c,int i,float x,float y,int hi)
    {
        if (x>1 || hi<26 || (x==0 && y==0) || hi==255 && c[i+1]==255 && c[i+2]==255) return;
        if(nat=="ni" && (x is >.517f and <.807f && y is >.331f and <.534f ||
            x is >.16f and <.32f && y is >.714f and <.87f)) {
            Complexion(c,i);
            return;
        }
        bool body=x<.494f && y<.369f, arm=x>=.494f && y<.29f;
        bool skirt=x is >.502f and <.698f && y is >.58f and <.739f;
        bool legs=x<.49f && y is >.38f and <.697f;
        if(!body && !arm && !skirt && !legs) return;
        float r=c[i],g=c[i+1],b=c[i+2];
        bool red=r>g*1.56f && r>b*1.38f, blue=b>r*1.27f && b>g*1.08f;
        bool green=g>r*1.22f && g>b*1.09f, pale=hi>87 && Max(r,Max(g,b))-Min(r,Min(g,b))<hi*.22f;
        bool gold=r>g*1.04f && g>b*1.42f && r>147 && !red;
        if(gold && nat!="tq") return;
        float shade=Math.Clamp(hi/(pale?203f:red?146f:blue?105f:136f),.36f,1.19f);
        bool facing=arm && y>.18f || body && y<.046f;
        if (nat=="sr") {
            if (id=="sr_cos") { if(blue || red) Set(c,i,red?0x9d3323:0x304b63,shade); return; }
            if (id=="sr_hus") { if (blue||red) Set(c,i,blue?0x397674:0x922635,shade); return; }
            if (legs && pale && y<.53f && id is "sr_line" or "sr_gren") Set(c,i,p.Dark,shade);
            if (legs || !(blue||red||green)) return;
            bool gun=id is "sr_art" or "sr_ein";
            int coat=id switch {"sr_cuir"=>0xe5d9ba, "sr_drag"=>0x335e85, _=>p.Main};
            Set(c,i,(red || facing) ^ gun ? p.Dark : coat,shade);
        }
        if (nat=="ss") {
            bool bluecoat=id is "ss_guard" or "ss_hg" or "ss_gen";
            if (legs) return;
            int collar=id=="ss_light"?0x284c58:p.Dark;
            if (blue||red||green) {
                int coat=id switch {"ss_drag"=>0xcaa447, "ss_light"=>0x51695a, "ss_art"=>0x243e68, _=>p.Main};
                Set(c,i,facing||red?collar:bluecoat?0x1e3b63:coat,shade);
            }
            if (id is "ss_line" or "ss_gren" && pale && !skirt) Set(c,i,p.Main,shade);
        }
        if(nat=="pl" && !legs && (red||blue||green)) {
            int shadeCoat=id switch { "pl_drag"=>0x304969, "pl_art"=>0x39616a, "pl_light"=>0x8d3d26, _=>p.Main };
            Set(c,i,facing?p.Dark:shadeCoat,shade);
        }
        if (nat=="tm" && !legs && (red||blue||green))
            Set(c,i,id=="tm_big"?0x344863:p.Main,shade);
        if (nat=="tq" && !legs) {
            bool armour=id is not ("tq_art" or "tq_shot");
            if (body && y<.315f && id is "tq_shot" or "tq_pike" or "tq_gen") {
                // 去掉晚清号衣前后胸的圆形补子。
                float d=Min(Abs(x-.246f),Min(x,.494f-x));
                if(d*d+(y-.209f)*(y-.209f)<.0072f) {
                    Set(c,i,id=="tq_pike"?0x284b74:armour?p.Main:p.Dark,.88f+.04f*Cos(y*145));return;
                }
            }
            if (blue||red||green||gold) Set(c,i,id switch {
                "tq_ha" or "tq_lan" or "tq_gen"=>p.Main, "tq_bow"=>0x872725,
                "tq_pike"=>0x284b74, _=>p.Dark
            },shade);
            if (armour && (body && y<.282f || arm && y<.174f)) {
                float u=Abs(x*33-Round(x*33)),v=Abs(y*31-Round(y*31));
                if(u*u+v*v<.009f) Set(c,i,v<.054f?p.Edge:0x583e28,.97f);
            }
        }
        if (nat=="no" || nat=="ni") {
            if (legs) {
                if (pale && id=="no_new") Set(c,i,0x952422,shade);
                if (id=="no_alb" && hi>50) Set(c,i,0xd6c6a4,Math.Clamp(hi/94f,.55f,1.13f));
                return;
            }
            int coat=id switch {
                "no_new"=>0xa42823, "no_jan"=>0x8f2a20, "no_mam"=>0x387569, "no_del"=>0x632c22,
                "no_light" or "no_art"=>0x273d57, "no_gen"=>0x205346,
                "ni_line"=>0x854127, "ni_gren"=>0x285377, "ni_gen"=>0xe4ce9a, "ni_barg"=>0x922721,
                "ni_shot"=>0xceb482, "ni_light" or "ni_art"=>0x81322c, "ni_pin"=>0x96451b, _=>p.Main
            };
            if(red||blue||green) Set(c,i,facing && id!="no_new" ? p.Dark:coat,shade);
            if (id=="ni_shot" && body && y<.32f)
                Set(c,i,Abs(x-.246f)<.004f?p.Dark:coat,.86f+.045f*Cos(y*162)+.06f*Sin(x*78));
        }
    }

    // 与兵模元数据 sk 的线性色值对应，保留眉眼、胡须和帽带的深色像素。
    static void Complexion(byte[] c,int i)
    {
        int r=c[i],g=c[i+1],b=c[i+2];
        if(r<=g || g<b || r<84 || r>g*1.85f) return;
        c[i]=(byte)(r*.81f); c[i+1]=(byte)(g*.72f); c[i+2]=(byte)(b*.65f);
    }

    public void Powder(MeshTier t,MeshTier gun)
    {
        int lod=t.Name switch {"k1"=>0,"k0"=>1,"l0"=>2,"l1"=>3,"l2"=>4,_=>5};
        if(nat=="ni") for(int i=0;i<t.Verts;i++) {
            int j=i*4;
            if(t.M[j+3]%32==4 || lod>=4 && t.J[j] is 4 or 8 or 12 && t.M[j+3]==255 && t.U[i*2]==0)
                Complexion(t.C,j);
        }
        var m=new Kit(t);
        if(id=="pl_hus") {
            Remount(m,new Kit(gun));
            Hussar(m,lod);
        }
        if(nat=="tq" && id is not ("tq_art" or "tq_shot")) Pauldrons(m,lod);
        if (nat=="ni" || nat=="no" && id is not ("no_del" or "no_jan" or "no_gen")
            || nat=="tq" || id is "tm_shot" or "pl_musk" or "pl_drag" or "pl_hus" or "pl_gen")
            PowderHat(m,lod);
        if (id=="no_alb") Fustanella(m,lod);
        if (id=="no_jan") Flintlock(m,new Kit(gun),lod);
        if(id is "no_alb" or "no_lev" or "ni_sk" or "no_jan") {
            // 去掉通用火枪的套筒刺刀。远景的枪管和枪刺合并过，保留管口。
            if(lod<2) m.Drop(i=>m.Bone(i)==19 && m.P[i].Y>1.118f);
            else for(int i=0;i<m.P.Count;i++)
                if(m.Bone(i)==19 && m.P[i].Y>1.105f) m.P[i]=m.P[i] with {Y=1.105f};
        }
        m.Finish();
    }

    // 阿尔巴尼亚散兵的褶裙。腰边跟骨盆，前后襟分摊左右腿的权重，避免形成两片硬板。
    static void Fustanella(Kit m,int lod)
    {
        int n=lod switch {0=>96,1=>72,2=>48,3=>26,4=>14,_=>8};
        int steps=lod<3?6:3;
        for(int j=0;j<=steps;j++)
        for(int i=0;i<=n;i++) {
            float t=j/(float)steps;
            var (s,c)=SinCos(Tau*i/n);
            float hip=Sin(PI*Min(1,t*1.64f));
            float r=.176f+.154f*t+.04f*hip,fold=(i%2==0?.015f:-.007f)*t;
            V at=new(s*(r+fold),.989f-t*(.44f+.006f*Sin(8*(i%n))),.003f+c*(.145f+t*.115f+.063f*hip+fold));
            V norm=V.Normalize(new(s,.3f,c));
            int k=m.Add(at,norm,i%2==0?0xece2cc:0xc4b79d,3,0);
            int w=(int)(t*224),right=(int)(w*Math.Clamp(.5f+s*1.41f,0,1));
            m.J[k*4+1]=13; m.J[k*4+2]=16;
            m.W[k*4]=(byte)(255-w); m.W[k*4+1]=(byte)right; m.W[k*4+2]=(byte)(w-right);
            if(j>0 && i>0) m.Quad(k-n-2,k-n-1,k,k-1);
        }
    }

    void Pauldrons(Kit m,int lod)
    {
        if(lod>=4) return;
        // 披膊顶缘贴肩，外侧随上臂，根部混入胸骨的权重。
        int cloth=id=="tq_bow"?0x8f3527:id=="tq_pike"?0x344a62:0xa47724;
        int steps=lod<2?12:5;
        foreach(int s in new[]{-1,1}) {
            byte arm=(byte)(s>0?6:10);
            for(int row=0;row<=5;row++) {
                float t=row switch {0=>0,1=>.108f,2=>.17f,3=>.88f,4=>.926f,_=>1};
                for(int i=0;i<=steps;i++) {
                    float a=(i*2f/steps-1)*1.73f;
                    var (sin,cos)=SinCos(a);
                    V pos=new(s*(.139f+.186f*t+.037f*cos),1.365f-.166f*t*t+.071f*cos,.033f+.132f*sin);
                    V normal=V.Normalize(new(s*cos*(.16f+1.15f*t),cos,sin));
                    int col=row is 1 or 4 ? p.Edge : row is 0 or 5 || i==0 || i==steps ? 0x39232a:cloth;
                    int q=m.Add(pos,normal,col,3,arm,2,.68f*(1-t));
                    if(i>0 && row>0) m.Quad(q-steps-2,q-steps-1,q,q-1);
                }
            }
        }
    }

    // 手持点 19 与通条 22 共用步兵的局部坐标。保留耶尼切里的衣袍和刀具。
    static void Flintlock(Kit m,Kit donor,int lod)
    {
        m.Drop(i=>m.Bone(i) is 19 or 22);
        int[] map=new int[donor.P.Count];
        int Copy(int i) {
            if(map[i]>0) return map[i];
            int j=i*4,mat=donor.M[j+3];
            bool wood=donor.P[i].Y<.94f && donor.P[i].Z<.017f;
            int color=mat==255 && lod<4 ? (wood?0x6e452c:0x85817a) :
                donor.C[j]<<16 | donor.C[j+1]<<8 | donor.C[j+2];
            int b=m.Add(donor.P[i],donor.N[i],color,(byte)(mat==255 ? wood?1:0 : mat%32),donor.Bone(i));
            if(mat!=255) for(int k=0;k<4;k++) m.M[4*b+k]=donor.M[j+k];
            return map[i]=b;
        }
        for(int i=0;i<donor.I.Count;i+=3) {
            int a=donor.I[i],b=donor.I[i+1],c=donor.I[i+2];
            if(donor.Bone(a) is 19 or 22 && donor.Bone(b) is 19 or 22 && donor.Bone(c) is 19 or 22)
                m.I.AddRange([Copy(a),Copy(b),Copy(c)]);
        }
    }
}
