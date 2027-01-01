using V = System.Numerics.Vector3;
using static System.MathF;

// 尺寸一律用毫米，+Z 为正前方。近景圆角、缝线、包扣，退到 l0/l1 只留影响轮廓的部分。
sealed partial class Model
{
    Kit m;
    int lod;
    bool fine => lod < 2;
    const int black=0x23241f, metal=0x555548, brass=0xac9059, hide=0x503629;
    static V P(float x,float y,float z) => new(x,y,z);
    static int Tone(int c,float scale) {
        int Byte(int n)=>Math.Clamp((int)(((c>>n)&255)*scale+.5f),0,255)<<n;
        return Byte(16)|Byte(8)|Byte(0);
    }
    int Point(V v,V n,int c,byte j,byte mat) {
        float blend=j==2 ? Math.Clamp((1165-v.Y)/122f,0,1) : 0;
        return m.Add(v*.001f,n,c,mat,j,1,blend);
    }
    void Quad(V a,V b,V c,V d,int rgb,byte bone=2,byte mat=3) {
        V cross=V.Cross(b-a,c-a);
        if(cross.LengthSquared()<.001f)return;
        V norm=V.Normalize(cross);
        int i=Point(a,norm,rgb,bone,mat);
        foreach(V p in new[]{b,c,d})Point(p,norm,rgb,bone,mat);
        m.Quad(i,i+1,i+2,i+3);
    }
    void Bar(V a,V b,float width,float depth,int c,byte j=2,byte mat=3) {
        var d=V.Normalize(b-a);
        V u=V.Normalize(V.Cross(d,Abs(d.Z)>.96f?V.UnitY:V.UnitZ))*(width*.5f);
        V v=V.Normalize(V.Cross(u,d))*(depth*.5f);
        V[] rim=[u+v,-u+v,-u-v,u-v];
        for(int i=0;i<4;i++){
            var x=rim[i]; var y=rim[(i+1)%4];
            Quad(a+x,b+x,b+y,a+y,c,j,mat);
        }
        Quad(a+rim[0],a+rim[1],a+rim[2],a+rim[3],c,j,mat);
        Quad(b+rim[3],b+rim[2],b+rim[1],b+rim[0],c,j,mat);
    }
    void Box(float x,float y,float z,float w,float h,float d,int c,byte j=2,byte mat=3) =>
        Bar(P(x,y-h*.5f,z),P(x,y+h*.5f,z),w,d,c,j,mat);
    void Line(float w,float d,int c,byte j,byte mat,params V[] path) {
        for(int i=1;i<path.Length;i++)Bar(path[i-1],path[i],w,d,c,j,mat);
    }
    // 旋转截面，适合盔沿、护具、绑腿、水壶。各截面从下至上排列。
    void Lathe(int sides,int rgb,byte bone,byte mat,params (float x,float y,float z,float rx,float rz)[] levels) {
        int first=m.P.Count;
        for(int l=0;l<levels.Length;l++){
            var a=levels[l];
            var prev=levels[Math.Max(l-1,0)]; var next=levels[Math.Min(l+1,levels.Length-1)];
            for(int i=0;i<sides;i++){
                float s=Sin(i*Tau/sides),c=Cos(i*Tau/sides);
                V tangent=P(a.rx*c,0,-a.rz*s);
                V rise=P(next.x-prev.x+(next.rx-prev.rx)*s,next.y-prev.y,next.z-prev.z+(next.rz-prev.rz)*c);
                var n=V.Normalize(V.Cross(tangent,rise));
                int p=Point(P(a.x+s*a.rx,a.y,a.z+c*a.rz),n,rgb,bone,mat);
                if(l==0)continue;
                int q=i==sides-1 ? p-sides+1 : p+1;
                if(i==sides-1)m.Quad(p-sides,q-sides,q,p);
                else if(i>0)m.Quad(p-sides-1,p-sides,p,p-1);
                if(i==sides-1)m.Quad(p-sides-1,p-sides,p,p-1);
            }
        }
        for(int i=1;i<sides-1;i++) {
            int last=m.P.Count-sides;
            m.Tri(first,first+i+1,first+i);
            m.Tri(last,last+i,last+i+1);
        }
    }
    void Bag(float x,float y,float z,float w,float h,float depth,int c,byte j=2,int dir=1,bool snap=true) {
        float front=z+dir*depth*.5f;
        if(lod>=2) { Box(x,y,z,w,h,depth,c,j);return; }
        float a=w*.5f,b=depth*.5f;
        int count=lod==0?12:8;
        Lathe(count,c,j,3,(x,y-h*.5f,z,a*.80f,b*.7f),(x,y-h*.42f,z,a,b),
            (x,y+h*.39f,z,a,b),(x,y+h*.49f,z,a*.9f,b*.88f));
        Box(x,y+h*.30f,front-dir*.8f,w*.9f,h*.30f,5,Tone(c,1.12f),j);
        Box(x,y+h*.15f,front+dir*1.6f,w*.85f,2,2,Tone(c,.65f),j);
        Box(x,y+h*.067f,front+dir*2,Min(18,w*.24f),h*.38f,4,Tone(c,.85f),j);
        if(snap)Box(x,y-h*.05f,front+dir*4,8,7,3,modern?black:metal,j,0);
        if(lod==0) {
            Box(x,y+h*.19f,front+dir*2.1f,w*.82f,1.3f,1,Tone(c,1.38f),j);
            for(int s=-1;s<=1;s+=2)Box(x+s*w*.39f,y,front-dir*depth*.15f,2,h*.78f,3,Tone(c,.73f),j);
        }
    }
    void Shoulder(int s,int color,float width=33,float shift=0) {
        float x=s*(103+shift);
        Line(width,11,color,2,3,P(x,1130,171),P(x,1220,176),P(x,1300,141),P(x,1370,105),
            P(x,1412,38),P(x,1407,-24),P(x,1370,-83),P(x,1290,-110),P(x,1180,-104));
        if(fine){
            Box(x,1320,137,width+4,18,7,metal,2,0);
            Box(x,1320,142,width-4,11,5,color);
            Line(2,3,Tone(color,1.25f),2,3,P(x+width*.37f,1210,182),P(x+width*.37f,1300,147),P(x+width*.37f,1370,111));
        }
    }
}
