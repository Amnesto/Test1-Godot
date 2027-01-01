using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    void Clothing(MeshTier t)
    {
        var m=new Kit(t);
        int lod=t.Name switch {"k1"=>0,"k0"=>1,"l0"=>2,"l1"=>3,"l2"=>4,_=>5};
        // 用原衣料的 UV 岛定位，不动腰甲、皮带和持械的手。厚甲下面只露出袖口和短袍下摆。
        if (lod<=3) for (int i=0; i<t.Verts; ++i) {
            if (t.M[4*i+3]!=255 || t.C[4*i+3]<128) continue;
            V p=m.P[i]; float u=t.U[2*i]/65535f,v=t.U[2*i+1]/65535f;
            bool hem=u is >=.5f and <.7f && v is >.59f and <.75f && p.Y<1.01f;
            // 肩与袖沿两边的 UV 不连续。按位置给共边顶点相同位移，臂弯处收回。
            bool sleeve=p.Y>1.10f && p.Y<1.41f && Abs(p.X)>.186f && Abs(p.X)<.37f && Abs(p.Z)<.16f && m.Bone(i) is 2 or 5 or 6 or 7 or 9 or 10 or 11;
            if (!hem && !sleeve) continue;
            V Cloth(V v0) {
                float ax=Abs(v0.X);
                float f0=Gather(.186f,.255f,ax)*(1-Gather(.291f,.363f,ax))*Gather(1.10f,1.17f,v0.Y)*(1-Gather(1.32f,1.41f,v0.Y));
                V q=hem ? Linen(v0,true,0,false,lod) : V.Lerp(v0,Linen(v0,false,1,false,lod),f0);
                if (!hem || id!="gs_spa") return q;
                // 短袍腰间束紧，下摆留跨步的余量。
                float a=Atan2(q.X,q.Z), f=1-Gather(.63f,.92f,q.Y);
                float drape=1+f*(.032f*Sin(a*22+q.Y*4+Sin(a*3))-.052f);
                return new(q.X*drape,q.Y+.028f*f,q.Z*drape);
            }
            var n=m.N[i]; var a=V.Normalize(V.Cross(n,Abs(n.Y)<.9f ? V.UnitY : V.UnitZ)); var b=V.Cross(n,a);
            m.P[i]=Cloth(p);
            m.N[i]=V.Normalize(V.Cross(Cloth(p+a*.001f)-Cloth(p-a*.001f),Cloth(p+b*.001f)-Cloth(p-b*.001f)));
        }
        if (id=="gs_spa") {
            var cloak=new Mantle(m,lod);
            cloak.Back();
            if (lod<5) cloak.Shoulders();
            if (lod<4) cloak.Strap();
        }
        m.Finish();
    }

    // 披风沿肩膀绕到胸前，后幅从肩胛过渡到骨盆。褶谷、收边与别针都有厚度或明暗。
    sealed class Mantle(Kit m, int lod)
    {
        const int Red=0x90161b, Cord=0x5d1418, Gold=0xd4a456;
        static int Tone(int rgb,float k) {
            int F(int n) => Math.Clamp((int)(n*k),0,255);
            return F(rgb>>16)<<16 | F(rgb>>8&255)<<8 | F(rgb&255);
        }
        // 表面是两个参数的连续函数，切平面由表面导数得到，外侧朝 hint 指定的方向。
        void Patch(int cols,int rows, Func<float,float,V> pos, Func<float,float,int> tint,
            V hint, byte mat=3, bool back=false)
        {
            for (int j=0;j<=rows;j++) for (int i=0;i<=cols;i++) {
                float u=(float)i/cols,v=(float)j/rows;
                V p=pos(u,v),dx=pos(u+.0005f,v)-pos(u-.0005f,v),dy=pos(u,v+.0005f)-pos(u,v-.0005f);
                V n=V.Cross(dx,dy);
                if (n.LengthSquared()<1e-24f) n=hint;
                else { n=V.Normalize(n); if (V.Dot(n,hint)<0) n=-n; }
                byte b=back?(byte)0:(byte)1;
                float w=back?Ease(.79f,1.375f,p.Y):BronzeUpper(p.Y);
                int a=m.Add(p,n,tint(u,v),back ? (byte)15 : mat,b,2,w);
                if (j>0 && i>0) m.Quad(a-cols-2,a-cols-1,a,a-1);
            }
        }
        public void Back()
        {
            int cols=lod switch {0=>72,1=>44,2=>24,3=>12,4=>6,_=>3},rows=lod switch {0=>24,1=>17,2=>10,3=>6,4=>4,_=>2};
            float Fold(float a,float v)=>Sin(17*a+1.2f*Sin(6*a)+.85f*Sin(5*v+a))+.44f*Cos(29*a-3*v+Sin(7*a));
            V Drape(float u,float v) {
                float a=u*2-1,c=Abs(a),g=Fold(a,v);
                float y=1.402f-.052f*c-v*(1.176f-.058f*c)+v*v*(.034f*Sin(5*a)+.013f*Sin(a*9)+.033f*g);
                float x=a*(.178f+.095f*Ease(.17f,.52f,v)+.072f*v)+.026f*v*Sin(v*3+a);
                float z=-.142f+.047f*(1-Ease(0,.055f,v))-.031f*Ease(.0f,.095f,v)-.14f*Ease(.23f,.63f,v)-.114f*v*v
                    +.047f*a*a*Ease(.14f,.34f,v)+.092f*a*a*v+.025f*c*c*c*(1-Ease(.08f,.16f,v))
                    +(.010f+.023f*Ease(0,.6f,v))*g;
                return new(x,y,z);
            }
            Patch(cols,rows,Drape,(u,v)=>Tone(u<.012f || u>.988f || v>.98f ? Cord:Red,
                .93f-.115f*Fold(u*2-1,v)+.06f*Sin(7*u+5*v)),-V.UnitZ,3,true);
            if (lod<=2) {
                foreach (float y0 in new[]{.963f,.978f}) Patch(cols,1,
                    (u,v)=>Drape(u,y0+v*.006f)-V.UnitZ*.002f,
                    (u,v)=>Tone(0xc05c36,1-.12f*Fold(u*2-1,1)), -V.UnitZ,3,true);
            }
        }
        public void Shoulders()
        {
            int cols=lod switch {0=>96,1=>64,2=>48,3=>28,_=>16},rows=lod switch {0=>26,1=>19,2=>12,3=>7,_=>4};
            V Wrap(float u,float v) {
                float a=u*Tau, c=Cos(a), s=Sin(a);
                float fold=Sin(v*24+.8f*Sin(a*6)+a*2);
                float x=(.080f+.202f*v)*s;
                float rear=.020f-.027f*v;
                float z=rear+c*(.076f+.109f*v+.010f*Sin(v*PI))+.027f*v*Max(c,0);
                float y=1.429f-.099f*v*v-.018f*Pow(Abs(s),4)*v-.024f*c-.010f*Sin(a*2)*v+.036f*Sin(PI*v)*s*s+.019f*s*s*v
                      +.007f*fold-.010f*Sin(3*a+v*7);
                return new(x,y,z);
            }
            Patch(cols,rows,Wrap,(u,v)=>Tone(v>.966f ? Cord : Red,1+.112f*Sin(v*24+.8f*Sin(u*Tau*6)+u*Tau*2)),V.UnitY);
            if (lod>=3) return;
            // 右肩一枚凸起的铜扣，外圈有压花。
            V pin=new(-.114f,1.347f,.179f);
            V axis=V.Normalize(new(-.39f,.39f,1)),side=V.Normalize(V.Cross(V.UnitY,axis)),up=V.Cross(axis,side);
            int seg=lod==0?32:16,prev=-1;
            foreach(var (radius,depth,color) in new (float,float,int)[]{
                (.036f,-.013f,0x71472a),(.036f,.003f,Gold),(.032f,.007f,Gold),
                (.029f,.004f,0x784722),(.025f,.007f,0xc48c48),(.014f,.013f,Gold),(.001f,.016f,0xeac783)}) {
                int start=m.P.Count;
                for (int j=0;j<seg;j++) {
                    float a=Tau*j/seg;
                    V d=side*Cos(a)+up*Sin(a);
                    float z=depth + (radius==.032f ? .0015f*Cos(12*a):0);
                    m.Add(pin+d*radius+axis*z,V.Normalize(axis*.8f+d*radius*21),color,0,2);
                }
                if (prev>=0) for (int j=0;j<seg;j++) {
                    int k=(j+1)%seg;
                    m.Quad(prev+j,prev+k,start+k,start+j);
                }
                prev=start;
            }
        }
        public void Strap()
        {
            int rows=lod switch {0=>36,1=>23,2=>15,_=>9};
            V Baldric(float u,float v) {
                float e=(u-.5f)*.039f,x=-.126f+v*.312f+.84f*e,y=1.346f-.402f*v+.53f*e;
                float z=BronzeZ(x,y)+.012f-.003f*Abs(2*u-1);
                if (v>.86f) z=Max(z,.13f-(v-.86f)*.56f);
                return new(x,y,z);
            }
            Patch(lod<=1?8:4,rows,Baldric,(u,v)=>u<.126f || u>.874f?0x392116:0x633420,V.UnitZ,2);
            if (lod>=2) return;
            foreach (float band in new[]{.20f,.25f,.77f}) Patch(6,2,
                (u,v)=>Baldric(u,band+.016f*v)+V.UnitZ*.0025f,(u,v)=>Gold,V.UnitZ,0);
        }
    }
}
