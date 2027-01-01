using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 胸甲和剑带都在绑定姿势上取同一条曲线，腰部跟腰椎，上端跟胸椎。
    static float BronzeUpper(float y) => Ease(.956f,1.258f,y);
    static float Ease(float a,float b,float y)
    {
        float t=Math.Clamp((y-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }
    static float Bell(float x,float r) => Exp(-x*x/(r*r));

    static (float width,float front,float back) BronzeProfile(float y) {
        float d=y-1.165f;
        float w=.167f+.019f*Bell(y-1.19f,.1f)-.013f*Bell(y-1.04f,.076f)-.031f*Ease(1.26f,1.39f,y);
        float f=.203f-(d<0?1.4f:2.20f)*d*d-.021f*Bell(y-1.41f,.046f)-.020f*Bell(y-1.07f,.105f);
        return (w,f,-.094f-.030f*Bell(y-1.25f,.115f));
    }

    static float BronzeZ(float x,float y)
    {
        var (w,f,b)=BronzeProfile(y);
        float u=Min(1,Abs(x)/w), z=(f+b+(f-b)*Sqrt(Max(0,1-u*u*u*u)))*.5f;
        return z+Relief(x,y)*(1-Ease(.78f,.996f,u));
    }

    // 把两侧胸肌、肋弓、腹直肌和髂嵴锤进整片铜板，内凹处自然接光。
    static float Relief(float x,float y)
    {
        float a=Abs(x), p=a-.075f;
        float l=.019f*Bell(p,.085f)*Bell(y-1.247f-2*p*p,.073f);
        l-=.006f*Bell(y-1.188f-2.3f*p*p,.014f)*Bell(p,.071f);
        l+=.006f*Bell(y-1.329f-.23f*a,.011f)*Bell(p,.061f);
        l-=.004f*Bell(a,.009f)*Bell(y-1.176f,.148f);
        float ab=a-.038f;
        l+=Bell(ab,.037f)*(.016f*Bell(y-1.154f+.18f*a,.026f)
            + .018f*Bell(y-1.092f+.09f*a,.027f)+.013f*Bell(y-1.031f,.029f));
        l+=.012f*Bell(a-.118f+.40f*(y-1.08f),.033f)*Bell(y-1.105f,.061f);
        l+=.008f*Bell(y-.954f-.79f*a,.013f)*Bell(a-.109f,.045f);
        l-=.005f*Bell(a,.009f)*Bell(y-1.018f,.009f);
        return l;
    }

    void Armour(MeshTier t)
    {
        bool bronze=id is "gs_spa" or "gt_sac";
        if(!bronze && id is not ("gk_hop" or "gs_hop" or "gt_hop")) return;
        // 后两档沿用母本简模，那里没有零件材质。
        int lod=t.Name switch {"k1"=>0,"k0"=>1,"l0"=>2,"l1"=>3,_=>4};
        if(lod>3) return;
        var m=new Kit(t);
        var plate=bronze ? OldPlate(m) : null;
        m.Drop(i=>{
            if (m.M[i*4+3]!=255) return false;
            float u=m.U[2*i]/65535f,v=m.U[2*i+1]/65535f;
            return (plate!=null && plate[i])
                || (u is >.32f and <.45f && v is >.725f and <.84f && m.P[i].Y<.56f)
                || (!bronze && u is >.82f and <.93f && v is >.86f and <.95f && m.P[i].Y>1.29f);
        });
        var smith=new Smith(m,lod);
        if(bronze) smith.Corselet();
        foreach(int side in new[]{-1,1}) {
            // 斯巴达的甲上由披风和铜扣包住两肩。
            if(id!="gs_spa") smith.Shoulder(side,id=="gt_hop"?0x343459:0x8b3020,bronze);
            smith.Greave(side);
        }
        m.Finish();
    }

    // 原肌肉甲和衬衣共用贴图分区。由下沿向连通三角形扩展，只删甲片，保留内衣和袖子。
    static bool[] OldPlate(Kit m)
    {
        var links=Enumerable.Range(0,m.P.Count).ToArray();
        int Find(int i) {
            while (links[i]!=i) i=links[i]=links[links[i]];
            return i;
        }
        void Union(int a,int b)=>links[Find(a)]=Find(b);
        var seams=new Dictionary<V,int>();
        for(int i=0;i<m.I.Count;i+=3) {
            int a=m.I[i];
            if(m.M[4*a+3]!=255 || m.P[a].Y is <.945f or >1.43f || m.U[2*a]>32767) continue;
            for(int k=0;k<3;k++) {
                int b=m.I[i+k];
                Union(a,b);
                if(!seams.TryAdd(m.P[b],b)) Union(a,seams[m.P[b]]);
            }
        }
        var shell=new HashSet<int>();
        foreach(int i in seams.Values)
            if(m.P[i].Y<.99f && m.U[2*i+1]/65535f is >.32f and <.36f) shell.Add(Find(i));
        if(shell.Count==0) throw new InvalidDataException("找不到旧胸甲");
        return links.Select(i=>shell.Contains(Find(i))).ToArray();
    }

    sealed class Smith(Kit m,int lod)
    {
        const int Copper=0xd8a960, Rim=0xf1c778, Patina=0x79522a;
        int L(int a,int b,int c,int d) => lod switch {0=>a,1=>b,2=>c,_=>d};
        int Body(V p,V n,int color,byte mat=32) => m.Add(p,n,color,mat,1,2,BronzeUpper(p.Y));
        static int Shade(int c,float f) =>
            Math.Min(255,(int)((c>>16)*f))<<16 | Math.Min(255,(int)((c>>8&255)*f))<<8 | Math.Min(255,(int)((c&255)*f));

        // 截面随高度变化。对曲面求导，保留锤出的脊和沟；两端加一圈细窄的卷边。
        void Shell(int sides,int steps,Func<float,float,V> surface, Func<V,V,int,int> emit)
        {
            int prev=-1;
            void Ring(float v,float ridge,int color) {
                int start=m.P.Count;
                for(int i=0;i<sides;i++) {
                    float a=i*Tau/sides;
                    V p=surface(a,v);
                    V da=surface(a+.002f,v)-surface(a-.002f,v);
                    V dv=surface(a,Min(1,v+.001f))-surface(a,Max(0,v-.001f));
                    V n=V.Normalize(V.Cross(da,dv));
                    float relief=.95f+Min(.035f,.04f*n.Y)+.022f*Sin(17*a+2*v);
                    emit(p+n*ridge,n,Shade(color,relief));
                }
                if(prev>=0) for(int i=0;i<sides;i++) {
                    int j=(i+1)%sides;
                    m.Quad(prev+i,prev+j,start+j,start+i);
                }
                prev=start;
            }
            if(lod<3) {Ring(0,-.008f,Patina); Ring(.002f,.002f,Rim); Ring(.014f,.003f,Rim);}
            Ring(.02f,0,Patina);
            for(int i=1;i<steps;i++) Ring(.02f+.96f*i/steps,0,Copper);
            Ring(.98f,0,Patina);
            if(lod<3) {Ring(.986f,.003f,Rim); Ring(.998f,.002f,Rim); Ring(1,-.008f,Patina);}
        }

        public void Corselet()
        {
            V Shape(float a,float t) {
                float s=Sin(a),c=Cos(a), r=Abs(s);
                float low=.966f+.027f*s*s-.007f*Bell(r,.30f);
                float top=1.358f+.038f*s*s+.017f*Max(0,-c);
                float y=low+t*(top-low);
                var (w,f,b)=BronzeProfile(y);
                float x=w*s;
                float z=(f+b+(f-b)*c*Sqrt(1+s*s))*.5f;
                if(c>0) z+=Relief(x,y)*(1-Ease(.78f,.996f,r));
                else z-=.008f*Bell(r-.5f,.32f)*Bell(y-1.27f,.07f);
                return new(x,y,z);
            }
            int Finish(V p,V n,int c) {
                // 腹肌沟的氧化比外凸表面更深，不用原贴图中的黑色线条。
                float a=Abs(p.X),y=p.Y;
                float joints=Bell(y-1.119f+.11f*a,.010f)+Bell(y-1.060f+.05f*a,.010f);
                float shade=.18f*Bell(a,.010f)*Bell(y-1.134f,.125f)
                    +.18f*Bell(a-.035f,.038f)*joints
                    +.19f*Bell(y-1.188f-2.3f*(a-.075f)*(a-.075f),.010f)*Bell(a-.074f,.077f)
                    +.17f*Bell(a-.073f,.013f)*Bell(y-1.09f,.065f);
                return Body(p,n,Shade(c,1-shade*Ease(.10f,.15f,p.Z)));
            }
            Shell(L(84,52,28,16),L(48,32,15,8),Shape,Finish);
            if(lod>1) return;
            foreach(int side in new[]{-1,1}) {
                foreach(float y in new[]{1.042f,1.129f,1.212f}) {
                    var (w,f,b)=BronzeProfile(y);
                    V center=new(side*(w+.003f),y,(f+b)*.5f);
                    V axis=V.UnitX*side;
                    Boss(center,axis,.015f,Patina);
                    Boss(center+axis*.004f,axis,.009f,Rim);
                }
            }
        }

        public void Greave(int side)
        {
            V Shape(float a,float t) {
                float s=Sin(a), c=Cos(a);
                float lo=.097f+.009f*Max(c,0), top=.506f+.045f*c;
                float y=lo+t*(top-lo);
                float x=.205f-.111f*y-.128f*Max(0,y-.399f);
                float z=.002f+.017f*Bell(y-.526f,.085f)+.010f*Bell(y-.11f,.08f);
                float h=.040f+.027f*Bell(y-.35f,.119f)+.018f*Bell(y-.525f,.058f);
                float k=.052f+.018f*Bell(y-.354f,.118f)+.011f*Bell(y-.505f,.078f);
                // 胫骨前缘渐细，膝盖凸起，腘窝留出弯腿空间。
                float knee=.025f*Bell(y-.493f,.046f)*Bell(s,.66f);
                float tibia=.013f*Bell(s,.253f)*Bell(y-.283f,.147f);
                float relief=c>0?knee+tibia:0;
                return new(x*side+h*s,y,z+k*c+relief);
            }
            byte shin=(byte)(side>0?14:17);
            int Leg(V p,V n,int c) {
                bool foot=p.Y<.25f;
                float mix=foot? .43f*(1-Ease(.09f,.25f,p.Y)) : Ease(.302f,.552f,p.Y);
                return m.Add(p,n,c,32,shin,(byte)(shin+(foot?1:-1)),mix);
            }
            Shell(L(32,20,12,8),L(26,14,7,5),Shape,Leg);
        }

        // 让肩襻顺着肩膀落到甲面，端部压在铆扣之下。红蓝为织带，黄铜铆钉另转一圈。
        public void Shoulder(int side,int trim,bool bronze)
        {
            (float x,float y,float z)[] spine=[
                (.077f,1.278f,-.107f),(.079f,1.296f,-.114f),(.088f,1.349f,-.099f),(.105f,1.389f,-.081f),
                (.111f,1.409f,-.060f),(.113f,1.418f,-.018f),(.111f,1.418f,.014f),
                (.110f,1.409f,.055f),(.104f,1.387f,.096f),(.098f,1.355f,.132f),
                (.089f,1.329f,.153f),(.081f,1.306f,.168f),(.074f,1.287f,.182f)];
            V At(int i) {
                var (x,y,z)=spine[i];
                if(bronze) {
                    if(i==1) z=-.120f;
                    if(i>=9) z=BronzeZ(x,y)+.003f;
                    if(i==8) z+=.011f;
                    if(i==9) z+=.006f;
                }
                return new(side*x,y,z);
            }
            float[] edges=lod<2?[-1,-.96f,-.85f,-.81f,0,.81f,.85f,.96f,1]:[-1,-.83f,.83f,1];
            int prev=-1;
            for(int i=0;i<spine.Length;i++) {
                V p=At(i);
                V tangent=V.Normalize(At(Math.Min(i+1,spine.Length-1))-At(Math.Max(i-1,0)));
                V n=V.Normalize(V.Cross(tangent,V.UnitX));
                int start=m.P.Count;
                foreach(float k in edges) {
                    float w=Abs(k);
                    V d=p+V.UnitX*(k*.030f)+n*(.006f-.005f*w*w);
                    if(i==spine.Length-1)d-=tangent*(.01f*w*w);
                    if(bronze) Body(d,n,w>.83f?0x9c6635:0x693b21,34);
                    else Body(d,n,w>.83f?trim:0xe9dcc2,35);
                }
                if(prev>=0) for(int j=1;j<edges.Length;j++) m.Quad(prev+j-1,prev+j,start+j,start+j-1);
                prev=start;
            }
            if(lod==3)return;
            V normal=V.Normalize(new V(.14f*side,.6f,.8f));
            V boss=At(spine.Length-2)+normal*.006f;
            Boss(boss,normal,.016f,Patina);
            Boss(boss+normal*.002f,normal,.0135f,Rim);
            Boss(boss+normal*.005f,normal,.008f,Copper);
            Boss(At(1)-V.UnitZ*.008f,-V.UnitZ,.012f,Copper);
        }

        void Boss(V center,V axis,float radius,int color)
        {
            V x=V.Normalize(V.Cross(V.UnitY,axis)),y=V.Cross(axis,x);
            int count=L(12,9,6,4);
            int crown=Body(center+axis*.005f,axis,color);
            for(int j=0;j<count;j++) {
                float a=Tau*j/count;
                V d=x*Cos(a)+y*Sin(a);
                Body(center+radius*d,V.Normalize(axis+d*.65f),color);
                Body(center+radius*d-axis*.005f,d,Patina);
            }
            for(int j=0;j<count;j++) {
                int i=crown+1+j*2,k=crown+1+((j+1)%count)*2;
                m.Tri(crown,i,k);
                m.Quad(i,k,k+1,i+1);
            }
        }
    }
}
