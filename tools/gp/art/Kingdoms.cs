using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 纹样与缨色仅作辨认，不改变护甲。尺寸按原骨架的头心和盔顶。
    void Elite(MeshTier t,int lod)
    {
        var m=new Kit(t);
        int n=lod switch {0=>48,1=>32,2=>18,3=>12,4=>8,_=>5};
        void Ring(float x,float y,float z,float rise,int rgb,bool link,byte mat=0)
        {
            for(int i=0;i<=n;i++) {
                var (s,c)=SinCos(Tau*i/n);
                V norm=V.Normalize(new V(s,rise,c));
                int j=m.Add(new(x*s,y,.049f+z*c),norm,rgb,mat,4);
                if(i>0 && link) m.Quad(j-n-2,j-n-1,j,j-1);
            }
        }
        if(id=="rw_cav") {
            // 以铁盔、缀片护颈和铜缘区分虎豹骑与头戴帻巾的骑手。
            m.Drop(i=>m.Bone(i)==4 && lod switch {
                <2 => m.M[4*i+3] is 32 or 35 or 37,
                5 => m.P[i].Y>1.665f,
                _ => m.U[2*i]>.405f*65535
            });
            Ring(.104f,1.572f,.125f,-.22f,0x54331b,false);
            Ring(.105f,1.581f,.126f,0,0xc2954d,true);
            int levels=lod<2?9:lod<4?5:2;
            for (int j=0;j<=levels;j++) {
                float a=1.53f*j/levels;
                Ring(.102f*Cos(a),1.583f+.134f*Sin(a),.124f*Cos(a),Tan(a),j%2==0?0x34383f:0x434750,true);
            }
            // 两侧与后颈错层覆片，下缘外撇，正面留开。
            int bands=lod<3?4:1;
            for(int j=0;j<bands;j++)
            for(int k=0;k<=1;k++)
            for(int i=0;i<=n;i++) {
                float u=(float)i/n, v=(j+k*1.15f)/bands;
                float a=.736f+u*(Tau-1.472f);
                var (s,c)=SinCos(a);
                float r=.102f+.008f*v+k*.004f;
                int col=k==1 && j==bands-1?0x97703a:k==1?0x464548:0x282a30;
                int idx=m.Add(new(r*s,1.58f-v*(.144f+.049f*Sin(PI*u)),.044f+c*(r+.024f)),
                    V.Normalize(new V(s,.14f,c)),col,0,4);
                if (k>0 && i>0) m.Quad(idx-n-2,idx-n-1,idx,idx-1);
            }
        }
        // 缨座和随重力回落的成束穗毛。白毦用本色，解烦兵用暗赤，魏骑用靛黑。
        bool white=id=="rl_bai", rider=id=="rw_cav";
        float high=rider?.164f:white?.11f:.08f;
        int tint=white?0xeee2c2:rider?0x202239:0x8c3021;
        Ring(.028f,1.694f,.028f,0,0x4f321a,false);
        Ring(.021f,1.729f,.021f,.28f,0xc29a5e,true);
        Ring(.015f,1.741f,.015f,.72f,0x835e2e,true);
        int strands=lod switch {0=>60,1=>40,2=>24,3=>14,4=>7,_=>4};
        int steps=lod<2?7:lod<4?4:2;
        for(int j=0;j<strands;j++) {
            float a=Tau*j*.618034f, spread=.5f+.5f*Sin(j*13.61f);
            var (s,c)=SinCos(a);
            float scale=.76f+.23f*Cos(13.4f*j);
            int shade=((int)((tint>>16)*scale)<<16)|((int)((tint>>8&255)*scale)<<8)|(int)((tint&255)*scale);
            for(int k=0;k<=steps;k++) {
                float v=(float)k/steps, r=.011f+(.022f+spread*.023f)*v;
                float y=1.729f+high*(1.61f*v-v*v*(.55f+.64f*spread));
                V mid=new(s*r,y,.049f+c*r-v*v*high*.86f);
                float half=(lod<2?.009f:lod<4?.015f:.024f)*(1-.88f*Pow(v,4));
                V normal=V.Normalize(new(s,v,c));
                foreach(int side in new[]{-1,1}) {
                    int idx=m.Add(mid+new V(c,0,-s)*half*side,normal,shade,7,4);
                    if(side==1 && k>0) m.Quad(idx-3,idx-2,idx,idx-1);
                }
            }
        }
        m.Finish();
    }
}
