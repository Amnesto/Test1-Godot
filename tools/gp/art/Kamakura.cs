using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    void Kamakura(Kit m,int lod,MeshTier bow)
    {
        // 卸掉战国兵模背后的指物、旗杆和将领背负的母衣，保留马鞍和太刀。
        m.Drop(i=>m.Bone(i)==2 && (m.P[i].Z<-.15f && m.P[i].Y>(officer?.90f:1.01f) || officer && m.U[2*i]>.425f*65535 && m.U[2*i+1]>.60f*65535 || m.P[i].Y>1.54f));
        if(bow!=null) TransferBow(m,bow,lod);
        if(id is "hk_bow" or "hk_nag") return;
        int lacquer=id=="hk_cav"?0x6e2019:0x232333;
        int cord=id=="hk_ha"?0xc44e25:id=="hk_gen"?0xe6b155:0xccc6a0;
        // 去掉夸张的高前立。盔钵与多层护颈保留，另补两侧外翻的吹返。
        m.Drop(i=>m.Bone(i)==4 && (m.P[i].Y>1.748f || m.P[i].Y>1.60f && m.P[i].Z>.121f && (lod<2 ? m.M[i*4+3]==32 && m.C[4*i]>153 && m.C[4*i+1]>86 : m.U[2*i+1]>.485f*65535)));
        for(int i=0;i<m.P.Count;i++) {
            int j=4*i;
            if(m.Bone(i)!=4) continue;
            byte mat=m.M[j+3];
            if(mat==32 && m.C[j]>m.C[j+1]*1.7f)
                { m.C[j]=(byte)(lacquer>>16); m.C[j+1]=(byte)(lacquer>>8); m.C[j+2]=(byte)lacquer; }
            if(mat==37 || mat==39 && m.P[i].Z<0) {
                m.C[j]=(byte)(cord>>16); m.C[j+1]=(byte)(cord>>8); m.C[j+2]=(byte)cord;
            }
            if(lod>=4 && m.P[i].Z>.105f && m.P[i].Y is >1.43f and <1.55f && m.C[j]>m.C[j+1]*1.9f)
                { m.C[j]=185; m.C[j+1]=131; m.C[j+2]=97; }
        }
        if(lod>3) return;
        int n=lod<2?16:7;
        float radius=officer?.038f:.026f;
        for(int ring=0;ring<=4;ring++)
        for(int i=0;i<=n;i++){
            var (sn,cs)=SinCos(Tau*i/n);
            float r=.25f*ring;
            var pos=new V(radius*sn*r,1.635f+radius*cs*r,.168f-.012f*r*r-.013f*r*cs);
            int j=m.Add(pos,V.Normalize(new(sn*r*.4f,.45f+.35f*cs*r,1)),ring==3?0x86351d:0xdeb866,0,4);
            if(i>0 && ring>0)m.Quad(j-n-2,j-n-1,j,j-1);
        }
        foreach(int s in new[]{1,-1}) {
            for(int band=0;band<5;band++)
            for(int k=0;k<2;k++)
            for(int i=0;i<=n;i++) {
                float u=(float)i/n, v=(band+k)/5f;
                V norm=V.Normalize(new V(s*(.87f-u*1.56f),.12f,.51f+Sin(PI*u)));
                V pos=new V(s*(.091f+u*.071f+.021f*v),1.586f-.091f*v+.028f*u,.123f+.013f*Sin(u*PI)-.008f*v);
                int rgb=band switch {0 or 4=>p.Edge, 2=>cord, _=>lacquer};
                int j=m.Add(pos,norm,rgb,(byte)(band is 0 or 4?0:3),4);
                if(i>0 && k==1) m.Quad(j-n-2,j-n-1,j,j-1);
            }
            if(!horse) continue;
            // 大袖沿上臂垂下，最外层札板逐排下压。保持手、弓和缰绳的骨骼不变。
            byte b=(byte)(s>0?6:10);
            int rows=lod<2?7:4, cols=lod<2?22:9;
            for(int r=0;r<rows;r++)
            for(int k=0;k<2;k++)
            for(int i=0;i<=cols;i++) {
                float u=2f*i/cols-1, v=(r+1.00f*k)/rows;
                var norm=V.Normalize(new V(s*.555f, .82f, .5f*u));
                V pos=new V(s*(.189f+.218f*v),1.445f-.25f*v-.064f*u*u,.029f+.136f*u);
                int color=r==rows-1?0x702119:k==0?lacquer:i%3==0?cord:0x383543;
                int j=m.Add(pos,norm,color,3,b,2,.35f*(1-v));
                if(i>0 && k==1) m.Quad(j-cols-2,j-cols-1,j,j-1);
            }
            // 袖板的内侧用深漆衬里，避免从背面看到悬空的边条。
            for(int k=0;k<=rows;k++)
            for(int i=0;i<=cols;i++){
                float u=2f*i/cols-1,v=(float)k/rows;
                V pos=new(s*(.185f+.218f*v),1.441f-.25f*v-.064f*u*u,.029f+.136f*u);
                int j=m.Add(pos,-V.Normalize(new V(s*.555f,.82f,.5f*u)),0x2b1820,3,b,2,.35f*(1-v));
                if(i>0 && k>0) m.Quad(j-cols-2,j-cols-1,j,j-1);
            }
        }
    }

    // 同一套骑兵骨架将 19 留给持械点，箭尾多用第 45 号骨。
    // 步射和弓的握把就在原点，保留弓弦两端的混合权重，让弦随拉弓手移动。
    static void TransferBow(Kit m,MeshTier src,int lod)
    {
        var q=new Kit(src);
        m.Drop(i=>m.Bone(i)==19);
        int[] map=new int[q.P.Count];
        int Vertex(int i) {
            if (map[i]!=0) return map[i];
            int j=i*4, type=q.M[j+3];
            int col=type==255 && lod<4 ? 0x946633 : q.C[j]<<16 | q.C[j+1]<<8 | q.C[j+2];
            int dst=m.Add(q.P[i],q.N[i],col,(byte)(type==255?1:type%32),19);
            for(int a=0;a<4;a++){
                int bone=q.J[j+a];
                m.J[dst*4+a]=(byte)(bone==22?45:bone);
                m.W[dst*4+a]=q.W[j+a];
                if(type!=255) m.M[dst*4+a]=q.M[j+a];
            }
            return map[i]=dst;
        }
        int before=m.I.Count;
        for(int i=0;i<q.I.Count;i+=3) {
            int a=q.I[i],b=q.I[i+1],c=q.I[i+2];
            if(q.Bone(a) is not (19 or 22) || q.Bone(b) is not (19 or 22) || q.Bone(c) is not (19 or 22)) continue;
            m.I.Add(Vertex(a)); m.I.Add(Vertex(b)); m.I.Add(Vertex(c));
        }
        if(m.I.Count==before || map.Where(i=>i!=0).Max(i=>m.P[i].Y)<1.2f) throw new InvalidDataException("和弓缺失");
    }
}
