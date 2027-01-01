using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    static void Band(Kit m,int n,float y,float r,float z,float h,float slope,int color,byte mat=0)
    {
        for(int k=0;k<=1;k++)
        for(int i=0;i<=n;i++) {
            var (s,c)=SinCos(Tau*i/n);
            var v=new V((r-slope*k)*s,y+k*h,.047f+(z-slope*k)*c);
            int j=m.Add(v,V.Normalize(new V(s,slope/Max(.0001f,h),c)),color,mat,4);
            if(i>0 && k==1) m.Quad(j-n-2,j-n-1,j,j-1);
        }
    }

    void Headgear(Kit m,int lod)
    {
        bool helm=horse || id=="hj_dao";
        int n=lod switch {0=>40,1=>24,2=>16,3=>11,_=>6};
        // 先取下母本头巾或毛帽，脸、鬓角以及头发使用不同的材质或 UV 区。
        m.Drop(i=>m.Bone(i)==4 && lod switch {
            <2=>m.M[4*i+3]==35 || m.M[4*i+3]==39 && m.J[i*4]==0 && m.P[i].Y>1.56f,
            5=>m.P[i].Y>1.68f,
            _=>m.U[2*i]>(horse?.402f:.804f)*65535
        });
        bool brim=nat=="et" && helm;
        int cloth=helm?(nat=="hj"?0x454143:0x5b5d64):p.Main;
        float h=brim?.194f:helm?.166f:.133f;
        float r=.103f,w=.126f;
        int steps=lod<2?9:lod<4?5:3;
        for(int j=0;j<steps;j++){
            float v=(float)j/steps;
            float Radius(float x)=>1-Pow(x,brim?1.43f:1.84f);
            float q=Radius(v),b=Radius((j+1f)/steps);
            Band(m,n,1.575f+h*v,r*q,w*q,h/steps,r*(q-b),
                 helm && j==steps-1?p.Edge:cloth,helm?(byte)0:(byte)3);
        }
        Band(m,n,1.565f,.108f,.131f,.025f,.002f,brim?0x503425:helm?p.Edge:p.Dark,brim?(byte)7:(byte)0);
        if(lod<3) Band(m,n,1.586f,.107f,.13f,.006f,.002f,p.Edge);
    }

    void Detail(Kit m,int lod,bool steppe)
    {
        float y=steppe ? 1.572f : 1.583f;
        int n=lod<2?36:lod<4?16:7;
        if (id is not ("lv_gen" or "lv_kn" or "lt_gen")) {
            Band(m,n,y,.107f,.131f,.012f,.001f,p.Edge);
            Band(m,n,y+.012f,.106f,.13f,.008f,.002f,p.Main,3);
        }
        if (id is "et_gen" or "hj_gen") {
            if (nat=="et") Band(m,n,1.56f,.122f,.139f,.054f,.007f,0x432f26,7);
            else Band(m,n,1.6f,.109f,.129f,.026f,.004f,0x8c3026,3);
            return;
        }
        if (!steppe && !officer && nat!="lv") return;
        if(steppe) {
            // 札甲骑兵的护颈沿两侧及脑后向外展开，正面保持开放。
            int bands=lod<2?5:lod<4?3:1;
            for(int b=0;b<bands;b++)
            for(int k=0;k<=1;k++)
            for(int i=0;i<=n;i++){
                float u=(float)i/n, v=(b+1.09f*k)/bands;
                var (s,c)=SinCos(.70f+u*(Tau-1.40f));
                float r=.111f+.03f*v+.004f*k;
                V pos=new(r*s,1.58f-v*(.151f+.057f*Sin(PI*u)),.041f+c*(r+.029f));
                int col=k==1 && b==bands-1?p.Edge:k==1?0x474248:0x24232b;
                int j=m.Add(pos,V.Normalize(new(s,.15f,c)),col,0,4);
                if(k==1 && i>0)m.Quad(j-n-2,j-n-1,j,j-1);
            }
            if(nat!="lt") return;
            // 帖木儿亲骑与枪骑用绕盔缠带。
            for(int b=0;b<3;b++) Band(m,n,y+.014f*b,.117f-.004f*b,.14f-.004f*b,.021f,.004f,
                 b==1?0xc7ab7b:0xe2d3ac,3);
            return;
        }
        float h=id=="lt_gen"?1.713f:1.744f;
        Band(m,n,h,.022f,.023f,.043f,.008f,p.Edge);
        int count=lod<2?21:lod<4?10:4;
        for(int j=0;j<count;j++) {
            float a=j*2.4f; var (s,c)=SinCos(a);
            int steps=lod<2?10:4;
            for(int k=0;k<=steps;k++) {
                float v=(float)k/steps, spread=.009f+.055f*Sin(2.75f*v);
                V mid=new(s*spread,h+.033f+v*(officer?.288f:.192f)*(1.2f+.18f*c-.34f*v),.047f+spread*c-.206f*v*v);
                float w=.018f*(1-.93f*Pow(v,5));
                for(int side=-1;side<=1;side+=2){
                    int idx=m.Add(mid+new V(c,0,-s)*w*side,V.Normalize(new(s,.4f,c)),j%4==0?0xefe4ce:p.Main,7,4);
                    if(side==1 && k>0) m.Quad(idx-3,idx-2,idx,idx-1);
                }
            }
        }
    }
}
