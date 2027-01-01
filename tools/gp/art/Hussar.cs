using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    static void Rod(Kit m,V a,V b,float r0,float r1,int color,byte mat,byte bone,int sides=8)
    {
        V axis=V.Normalize(b-a);
        V e=V.Normalize(V.Cross(axis,Abs(axis.Z)<.95f?V.UnitZ:V.UnitX)),f=V.Cross(axis,e);
        for(int i=0;i<=sides;i++) {
            var (s,c)=SinCos(Tau*i/sides);
            V n=e*c+f*s;
            m.Add(a+n*r0,n,color,mat,bone);
            int k=m.Add(b+n*r1,n,color,mat,bone);
            if(i>0) m.Quad(k-3,k-2,k,k-1);
        }
    }

    // 22~44 号骨驱动马匹与鞍具。整套换成未披甲的坐骑，右半图集的颜色和法线同时替换。
    static void Remount(Kit m,Kit source)
    {
        m.Drop(i=>m.Bone(i)>=22);
        var index=new int[source.P.Count];
        int Copy(int i) {
            if(index[i]>0) return index[i];
            int k=m.Add(source.P[i],source.N[i],0,0,22);
            for(int j=0;j<4;j++) {
                m.J[4*k+j]=source.J[4*i+j];
                m.W[4*k+j]=source.W[4*i+j];
                m.C[4*k+j]=source.C[4*i+j];
                m.M[4*k+j]=source.M[4*i+j];
                if(j<2) m.U[2*k+j]=source.U[2*i+j];
            }
            return index[i]=k;
        }
        for(int i=0;i<source.I.Count;i+=3) {
            int a=source.I[i],b=source.I[i+1],c=source.I[i+2];
            if(source.Bone(a)>=22 && source.Bone(b)>=22 && source.Bone(c)>=22)
                m.I.AddRange([Copy(a),Copy(b),Copy(c)]);
        }
    }

    void Hussar(Kit m,int lod)
    {
        // 枪尾、握球、枪杆与枪尖分段处理，护手和握点不能随长枪一起缩放。
        var lance=Enumerable.Range(0,m.P.Count).Where(i=>m.Bone(i)==19).ToArray();
        float hi=lance.Max(i=>m.P[i].Y),lo=lance.Min(i=>m.P[i].Y);
        foreach(int i in lance) {
            V v=m.P[i];
            float y=v.Y;
            if (y>.20f) y+=Min((y-.20f)/(hi-.63f),1)*(3.95f-hi);
            if (y<-.18f) y+=(y+.18f)/(lo+.18f)*(-.85f-lo);
            m.P[i]=v with {Y=y};
        }
        // 战斗用单翼。木架靠后腰，羽片由下向上逐渐拉长，尾羽朝外，避免与持枪臂相交。
        int count=lod switch {0=>18,1=>16,2=>13,3=>10,4=>7,_=>4};
        int sides=lod<2?9:4;
        V Rack(float t)=>new(-.138f-.076f*t,1.009f+1.04f*t,-.115f-.22f*t+.163f*t*t*t*t);
        int parts=lod<3?9:4;
        for(int j=0;j<parts;j++){
            V a=Rack((float)j/parts),b=Rack((j+1f)/parts);
            Rod(m,a,b,.021f,.021f,0x65261d,1,2,sides);
            if(lod<3) Rod(m,a,V.Lerp(a,b,.17f),.023f,.023f,0xc3994e,0,2,sides);
        }
        for(int j=0;j<count;j++) {
            float t=.19f+.81f*j/(count-1);
            V start=Rack(t);
            float length=.173f+.15f*t+.023f*Sin(j*5.91f);
            V dir=V.Normalize(new V(-.31f,.16f+.45f*t+.88f*Pow(t,6),-.97f));
            V side=V.Normalize(V.Cross(dir,V.UnitX)),normal=V.Normalize(V.Cross(dir,side));
            int seg=lod<2?7:lod<4?4:2;
            if(lod<3) Rod(m,start,start+dir*(length*.84f),.004f,.001f,0xd1b886,7,2,4);
            for(int layer=-1;layer<=1;layer+=2) {
                for(int k=0;k<=seg;k++) {
                    float f=(float)k/seg;
                    V center=start+dir*(length*f)+new V(-.022f*f*f,-.039f*f*f,0);
                    float w=(.03f+.009f*t)*Pow(Max(.001f,Sin(f*PI)),.58f)*(lod>3?1.55f:1);
                    int ink=f>.84f?0xe5d8b9:j%3==1?0x443a31:0x211f21;
                    for(int col=-1;col<=1;col++) {
                        V pos=center+side*w*col+normal*(col==0?.004f:0)*layer;
                        V face=V.Normalize(normal*layer+side*(.29f*col));
                        int i=m.Add(pos,face,col==0&&f<.84f?0x615548:ink,7,2);
                        if(k>0&&col>-1) m.Quad(i-4,i-3,i,i-1);
                    }
                }
            }
        }
    }
}
