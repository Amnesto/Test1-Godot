using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 盔、帽或缠巾的一圈。以人物头骨为中心，向脸的方向是 +Z。
    static void HatRing(Kit m,int n,float y0,float r0,float y1,float r1,int rgb,byte mat,
                        float tilt=0,float dip=0,float depth=1.17f)
    {
        float dy=y1-y0,dr=r1-r0;
        for(int k=0;k<=1;k++)
        for(int i=0;i<n;i++) {
            var (s,c)=SinCos(Tau*i/n);
            float r=(k==0?r0:r1);
            V p=new(s*r,(k==0?y0:y1)+tilt*s-dip*c,.048f+c*depth*r);
            V normal=V.Normalize(new(s*dy,-dr,c*dy/depth));
            int j=m.Add(p,normal,rgb,mat,4);
            if(k==1) {
                if(i>0) m.Quad(j-n-1,j-n,j,j-1);
                if(i==n-1) m.Quad(j-n,j-2*n+1,j-n+1,j);
            }
        }
    }

    void PowderHat(Kit m,int lod)
    {
        // 人脸在图集 0.52~0.803，头饰从 0.81 开始。高模另有独立的金属、毛皮及布料件。
        float right=(horse?.404f:.808f)*65535;
        m.Drop(i=>m.Bone(i)==4 && (lod==5 ? m.P[i].Y>1.606f :
            m.U[2*i]>right || lod<2 && m.J[4*i]==0 && m.P[i].Y>1.3f));
        int n=lod switch {0=>40,1=>24,2=>16,3=>10,4=>7,_=>5};
        bool high=lod<3;
        void Ring(float y,float r,float top,float end,int rgb,byte mat=3,float tilt=0,float dip=0)
            =>HatRing(m,n,y,r,top,end,rgb,mat,tilt,dip);
        bool east=nat is "tm" or "tq", polish=id=="pl_hus";
        if(east || polish) {
            bool iron=id is not ("tq_art" or "tq_shot");
            int metal=polish?0x898985:iron?0x444446:0x343841;
            byte mat=iron?(byte)0:(byte)3;
            bool broad=nat=="tm" || !iron;
            if(broad) {
                float brim=iron?.173f:.155f;
                Ring(1.577f,brim,1.588f,brim-.001f,0x37241c,2);
                Ring(1.588f,brim-.001f,1.626f,.101f,metal,mat);
            }
            float y=broad?1.626f:1.58f;
            Ring(y,.104f,1.676f,.086f,metal,mat);
            Ring(1.676f,.086f,polish?1.716f:1.746f,.022f,metal,mat);
            Ring(polish?1.716f:1.746f,.022f,polish?1.72f:1.755f,0,p.Edge,0);
            if(!broad) {
                Ring(1.57f,.108f,1.591f,.107f,polish?0x43322a:p.Dark,2);
                if(high) Ring(1.59f,.108f,1.597f,.107f,p.Edge,0);
                NeckGuard(m,n,lod,polish);
            }
            if (polish) {
                if(high) {
                    Rod(m,new(0,1.562f,.195f),new(0,1.68f,.182f),.008f,.01f,0xad8a46,0,4);
                    Rod(m,new(0,1.559f,.195f),new(0,1.50f,.199f),.008f,.005f,metal,0,4);
                }
                return;
            }
            if(lod<4) {
                Ring(1.721f,.028f,1.767f,.019f,0xb49a54,0);
                Ring(1.765f,.018f,officer?1.89f:1.826f,.009f,p.Edge,0);
                Ring(1.68f,.089f,1.754f,.028f,0x98261a,7);
                if(high) for(int l=0;l<14;l++) {
                    var (s,c)=SinCos(Tau*l/14);
                    Rod(m,new(s*.036f,1.748f,.048f+c*.042f),
                        new(s*.098f,1.644f+.013f*c,.048f+c*.116f),.009f,.004f,l%3==0?0xb33521:0x78201a,7,4,4);
                }
            }
            return;
        }
        if (nat=="pl") {
            int crown=officer?0x8f1d26:id=="pl_musk"?0x34516a:0x742431;
            Ring(1.579f,.105f,1.69f,.11f,crown);
            Ring(1.69f,.11f,1.73f,.043f,crown);
            Ring(1.73f,.043f,1.738f,0,crown);
            Ring(1.563f,.118f,1.629f,.116f,officer?0x5e3d29:0x382e26,7,.012f);
            if(high) Ring(1.627f,.117f,1.634f,.114f,p.Edge,0,.012f);
            if(officer && lod<4) for(int l=-1;l<=1;l++)
                Rod(m,new(.108f,1.61f,.116f),new(.154f+l*.024f,1.882f-l*l*.043f,-.06f),.021f,.006f,0xd5c49b,7,4);
            return;
        }

        // 塞利姆三世的新军与散兵使用不同帽形。其余头巾用交错斜绕的布带。
        bool indian=nat=="ni", cap=id=="no_new";
        int cloth=id switch {
            "no_alb" or "ni_shot" or "ni_sk" or "ni_sil"=>0xe3d6b7,
            "ni_barg" or "ni_gen"=>0xe99725,"ni_gren"=>0xb33317,
            "ni_line"=>0xe2bd76, "ni_pin"=>0xc66525,"no_mam"=>0xeee1bd,
            _=>indian?0xce7c2c:0xd8d1b9
        };
        if(cap) {
            // 莱文德新军的蓝色软帽。用低矮的折沿，和戴白色垂帽的耶尼切里区分。
            Ring(1.565f,.108f,1.611f,.109f,0x1c2e48);
            Ring(1.601f,.106f,1.656f,.132f,0x254570,3,.012f);
            Ring(1.656f,.132f,1.714f,.086f,0x254570,3,.012f);
            Ring(1.714f,.086f,1.721f,0,0x254570,3,.012f);
            if(high) Ring(1.598f,.11f,1.605f,.112f,0x992a23);
            return;
        }
        int top=indian?cloth:0x8c2419;
        float h=officer?1.80f:1.751f;
        Ring(1.57f,.104f,1.673f,.10f,top);
        Ring(1.673f,.10f,h-.025f,.07f,top);
        Ring(h-.025f,.07f,h,.001f,top);
        int bands=lod<2?6:lod<4?4:2;
        float height=officer?.164f:indian?.142f:.11f;
        for (int j=0;j<bands;j++) {
            float f=(float)j/bands, y=1.561f+height*f;
            float r=.117f+(officer?.043f:.024f)*Sin(PI*(f+.08f));
            float tilt=(j>bands/2?-.021f:.019f)*(indian?1:.75f),s=height/bands;
            int color=j==bands-1 && officer?0x992b22:cloth;
            Ring(y,r-.012f,y+s*.32f,r,color,3,tilt,.007f);
            Ring(y+s*.32f,r,y+s+.01f,r-.007f,color,3,tilt,.007f);
        }
        if(lod<3 && indian) {
            Rod(m,new(.089f,1.607f,.122f),new(.139f,1.694f,.088f),.027f,.012f,cloth,3,4);
            if (officer) {
                Rod(m,new(0,1.633f,.214f),new(0,1.688f,.215f),.017f,.011f,p.Edge,0,4);
                Rod(m,new(0,1.677f,.209f),new(.055f,1.934f,.071f),.019f,.002f,0xe9dcc5,7,4);
            }
        }
    }

    void NeckGuard(Kit m,int n,int lod,bool polish)
    {
        // 后颈披片、护耳，正面留出整张脸和眼睛。
        int rows=lod<3?4:2,sections=Math.Max(5,n*2/3);
        for(int j=0;j<rows;j++) {
            for(int k=0;k<=1;k++)
            for(int i=0;i<=sections;i++) {
                float a=1.08f+(Tau-2.16f)*i/sections, t=(j+k)/(float)rows;
                var (s,c)=SinCos(a);
                float r=.105f+.018f*t+.006f*k;
                var pos=new V(r*s,1.581f-(polish?.15f:.205f)*t+.025f*s*s,.048f+r*c*(1.21f+.14f*t));
                var norm=V.Normalize(new(s,.18f,c));
                int color=polish?0x696969:j==rows-1?p.Dark:id=="tq_bow"?0x78201c:id=="tq_pike"?0x344868:0x997224;
                int idx=m.Add(pos,norm,color,polish?(byte)0:(byte)3,4);
                if(k==1 && i>0) m.Quad(idx-sections-2,idx-sections-1,idx,idx-1);
            }
        }
        if(lod>=4) return;
        for(int i=-n/6;i<=n/6;i++) {
            var (s,c)=SinCos(Tau*i/n);
            for(int k=0;k<2;k++){
                int a=m.Add(new(s*.102f,1.589f-k*.009f,.048f+c*(.121f+k*.054f)),new(0,1,.15f),0x555353,0,4);
                if(k==1 && i>-n/6) m.Quad(a-3,a-2,a,a-1);
            }
        }
    }
}
