using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    void Helmet(MeshTier t)
    {
        if (id is not ("gs_spa" or "gt_sac" or "gk_hop" or "gs_hop" or "gt_hop")) return;
        var m = new Kit(t);
        int lod = t.Name switch { "k1" => 0, "k0" => 1, "l0" => 2, "l1" => 3, "l2" => 4, _ => 5 };
        // 原头盔在近景由独立金属件和系带组成，中景用帽子那块贴图，极远景是头顶上的单独柱体。
        bool open = id is "gs_spa" or "gt_sac";
        m.Drop(i => m.Bone(i) == 4 && lod switch {
            <2 => m.M[4*i+3] is 32 or 34 || (!open && m.M[4*i+3] == 39),
            5 => m.P[i].Y > 1.68f,
            _ => m.U[2*i] > .81f*65535
        });
        var helm = new Corinthian(m, id, lod);
        helm.Shell();
        helm.Plume();
        if (id == "gs_spa" && lod <= 3) helm.Locks();
        m.Finish();
    }

    // 头部件局部尺寸用毫米。以额心向两侧展开，冠、盔壳和脸一起由第 4 号骨驱动。
    sealed partial class Corinthian(Kit m, string kind, int lod)
    {
        readonly bool sparta = kind == "gs_spa", band = kind == "gt_sac";
        const int Brass = 0xdcb772, Bronze = 0xbc8b49, Shade = 0x704124;

        int Count(int a,int b,int c,int d,int e,int f) => lod switch {0=>a,1=>b,2=>c,3=>d,4=>e,_=>f};
        static int Value(int rgb,float k) {
            int Ch(int x) => Math.Clamp((int)Round((x&255)*k), 0, 255);
            return (Ch(rgb>>16)<<16)|(Ch(rgb>>8)<<8)|Ch(rgb);
        }
        int Add(V p,V n,int rgb,byte mat=0) => m.Add(p*.001f,n,rgb,mat,4);

        // 一个曲面网片。按外向参考法线校正左右两片的朝向，布线密度由当前档决定。
        void Patch(int w,int h,Func<float,float,V> at,Func<float,float,V> outward,
            Func<float,float,int> colour,byte mat=0)
        {
            for (int j=0;j<=h;j++)
            for (int i=0;i<=w;i++) {
                float x=(float)i/w, y=(float)j/h;
                V p=at(x,y), reference=outward(x,y);
                V dx=at(Min(1,x+.004f),y)-at(Max(0,x-.004f),y);
                V dy=at(x,Min(1,y+.004f))-at(x,Max(0,y-.004f));
                V n=V.Cross(dx,dy);
                if (n.LengthSquared()<1e-10f) n=reference;
                if (V.Dot(n,reference)<0) n=-n;
                int a=Add(p,V.Normalize(n),colour(x,y),mat);
                if (i>0 && j>0) m.Quad(a-w-2,a-w-1,a,a-1);
            }
        }
        static float Mix(float a,float b,float t) => a+(b-a)*t;

        public void Shell()
        {
            if (lod >= 4) {
                // 盾墙远景只保留盔壳总体弧度，冠座和马鬃仍能认出来。
                Patch(lod==4?8:5, lod==4?3:2, (u,v)=>{
                    float a=Tau*u, r=v==1?0:v<.4f?.98f:1;
                    return new(100*r*Sin(a), 1465+230*v, 48+122*r*Cos(a));
                }, (u,v)=>new(Sin(u*Tau),v*v,Cos(u*Tau)), (u,v)=>Value(Bronze,.8f+.24f*v));
                return;
            }

            int eyes=Count(18,12,7,4,0,0), rear=Count(42,22,12,7,0,0);
            int cols=eyes+rear;
            float edge=(float)eyes/cols;
            const float start=.105f,end=.738f;
            float Angle(float u) => u<edge ? Mix(start,end,u/edge) : Mix(end,PI,(u-edge)/(1-edge));
            // 眼窝内角略低，外角上扬。眼缝前的凸轮廓给鼻梁留足空间。
            float Eye(float a,float height) {
                float k=Math.Clamp((a-start)/(end-start),0,1);
                return 1544+10*k+height*Pow(Max(0,Sin(k*PI)),.72f);
            }
            float Bottom(float a) => 1430+42*Sin(Min(1,a/1.8f)*PI*.5f)+12*Exp(-Pow((a-1.94f)/.19f,2))-7*Max(0,-Cos(a));
            V Wall(int side,float a,float y) {
                float t=Math.Clamp((1575-y)/145,0,1), front=Max(0,Cos(a));
                float flare=Max(0,-Cos(a))*Pow(t,3)*21;
                float x=side*(97-11*t*t+flare*.5f)*Sin(a);
                float z=49+(125-9*t+flare)*Cos(a)+3*t*front;
                z+=3*Sin(PI*t)*Sin(3*a)*front;
                return new(x,y,z);
            }
            foreach (int side in new[]{-1,1}) {
                V Radial(float u,float v) => new(side*Sin(Angle(u)),0,Cos(Angle(u)));
                V Lower(float u,float v) {
                    float a=Angle(u); return Wall(side,a,Mix(Bottom(a),Eye(a,-14),v));
                }
                V Upper(float u,float v) {
                    float a=Angle(u); return Wall(side,a,Mix(Eye(a,12),1586,v));
                }
                Patch(cols,Count(8,5,3,2,0,0), Lower,Radial,(u,v)=>Value(Bronze,.88f+.13f*v));
                Patch(cols,Count(5,3,2,1,0,0), Upper,Radial,(u,v)=>Value(Bronze,1+.04f*v));
                if (lod>=3) continue;
                // 滚边和折回的暗色内缘。
                void Rim(int n,Func<float,V> line,float width,V toward) {
                    V Point(float u,float v) {
                        V p=line(u);
                        V radial=V.Normalize(new V(p.X,0,p.Z-49));
                        return p+width*(v==0 ? toward : v<.51f ? radial*.8f : -radial);
                    }
                    Patch(n,2,Point,(u,v)=>V.Normalize(new V(line(u).X,0,line(u).Z-49)),
                        (u,v)=>v==0?Bronze:v<.51f?Brass:Shade);
                }
                Rim(cols,u=>Lower(u,0),2.2f,V.UnitY);
                Rim(eyes,u=>Lower(u*edge,1),2.2f,-V.UnitY);
                Rim(eyes,u=>Upper(u*edge,0),2.5f,V.UnitY);
                Rim(5,u=>Lower(0,u),2.2f,V.UnitX*side);
                // 由鼻根向太阳穴延伸的眉棱，末端收在盔的侧面。
                Patch(eyes*2,4,(u,v)=>{
                    float a=1.57f*u;
                    float y=1565+13*Sin(PI*Pow(u,.78f))+(11-10*u)*v;
                    V n=new(side*Sin(a),0,Cos(a));
                    return Wall(side,a,y)+n*(4.8f*Sin(v*PI)*(1-u)+.5f);
                },(u,v)=>new(side*Sin(1.57f*u),.2f,Cos(1.57f*u)),(u,v)=>v<.18f?Shade:Brass);
                if (lod>1) continue;
                if (Strategos(kind)) Cheek(side,Wall);
                // 铜片边缘的压线，底边与颊侧跟着盔壳轮廓走。
                Patch(cols,2,(u,v)=>{
                    float a=Angle(u);
                    return Wall(side,a,Bottom(a)+6+2.5f*v)+Radial(u,v)*(.4f+Sin(PI*v));
                },Radial,(u,v)=>v==0?Shade:Brass);
                Patch(2,8,(u,v)=>{
                    float a=start+.061f+u*.02f;
                    return Wall(side,a,Mix(Bottom(a)+6,Eye(a,-14)-7,v))+Radial(0,v)*(.55f+Sin(PI*u));
                },(u,v)=>Radial(0,v),(u,v)=>u==0?Shade:Brass);
            }

            // 盔顶与面罩的接缝微微外翻，盔顶是上下略扁的半椭球。
            Patch(cols*2,Count(15,9,5,3,0,0),(u,v)=>{
                float a=u*Tau, b=v*PI*.5f, r=Max(0,Cos(b));
                float lip=3*Exp(-v*17);
                return new((97*r+lip)*Sin(a),1586+112*Sin(b),49+(125*r+lip)*Cos(a));
            },(u,v)=>new(Sin(u*Tau),v,Cos(u*Tau)),(u,v)=>v<.04f?Brass:Bronze);
            // 护鼻从眉心下延，中央有一道坚硬折脊，末端略放宽。
            Patch(lod<2?8:4,lod<2?8:3,(u,v)=>{
                float x=2*u-1, y=1586-91*v+3*x*x*v;
                float w=11+5*Pow(1-v,5)+.9f*v;
                float ridge=1-Abs(x);
                return new(x*w,y,173+12*v+ridge*(3+8*v)-11*Pow(v,12));
            },(u,v)=>V.UnitZ,(u,v)=>v>.95f?Shade:Bronze);
            foreach (int s in new[]{-1,1})
                Patch(1,8,(u,v)=>{
                    float y=1586-88*v, w=11+5*Pow(1-v,5)+.9f*v;
                    V nose=new V(s*w,y,173+12*v-11*Pow(v,12));
                    V rim=Wall(s,start,y)-V.UnitZ*3;
                    return V.Lerp(nose,rim,u);
                },(u,v)=>V.UnitX*s,(u,v)=>u==1?Shade:Bronze);
        }
        public void Plume()
        {
            // 黄铜弧形鬃座顺着盔顶，前高后低。尾端的鬃毛向后掠，梢部参差收束。
            int n=Count(74,40,23,13,6,3);
            float height=sparta ? 155 : band ? 142 : kind=="gs_hop" ? 123 : 111;
            V Core(float u,float v) {
                float b=Mix(-.89f,1.89f,u);
                float tip=Max(0,(u-.65f)/.35f);
                float reach=height*(1-.42f*u)-18*tip;
                return new V(0,1586+Cos(b)*(112+reach*v)-tip*tip*v*32,
                    49-Sin(b)*(125+v*(45+34*u))+v*(10-8*u)-23*v*v);
            }
            V Across(float u,float v) => V.UnitX;
            int Hair(float u) {
                int c=band ? (u<.14f || u>.78f ? 0x282239 : 0xdeceaa)
                    : kind=="gt_hop"?0x30253e:kind=="gs_hop"?0x5c2119:0x211d1c;
                return Value(c,1+.16f*Sin(271*u)+.13f*Sin(59*u));
            }
            float fan=sparta?25:21;
            float Base(float u) => .105f+.050f*u;
            V Point(float u,float v,int side) => Core(u,v)+side*V.UnitX*(10+v*(fan-10))*(1-.59f*u*u);
            if(lod>=4) {
                Patch(n,1,(u,v)=>Core(u,v),Across,(u,v)=>Hair(u),7);
                if (lod==4) Patch(2,1,(u,v)=>Core(.2f+.6f*u,v)+V.UnitX*fan*(2*u-1), (u,v)=>V.UnitZ,(u,v)=>Hair(u),7);
                return;
            }
            foreach (int side in new[]{-1,1}) {
                V Normal(float u,float v) => V.UnitX*side;
                Patch(n,1,(u,v)=>Point(u,Mix(-.06f,Base(u),v),side),Normal,(u,v)=>v==0?Shade:Brass);
                // 同色底层保证远处不漏天光，近景额外铺上薄片发束。
                Patch(n,lod<2?4:1,(u,v)=>Point(u,Mix(Base(u)*.95f,.965f,v),side),
                    Normal,(u,v)=>Value(Hair(u),.65f+.4f*v),7);
                if (lod<=1) {
                    Patch(n,2,(u,v)=>Point(u,Base(u)+.023f*(v-1),side)+V.UnitX*(side*(v==.5f?3:0)),
                        Normal,(u,v)=>v==.5f?Brass:Bronze);
                }
            }
            Patch(n,1,(u,v)=>V.Lerp(Point(u,.965f,-1),Point(u,.965f,1),v),
                (u,v)=>Core(u,1)-Core(u,0),(u,v)=>Hair(u),7);
            foreach(int end in new[]{0,1}) {
                V Edge(float u,float v) {
                    float f=Mix(Base(end)*.92f,.965f,v);
                    return V.Lerp(Point(end,f,-1),Point(end,f,1),u)
                        +V.UnitZ*((1-2*end)*(4+8*f)*Sin(u*PI));
                }
                V Out(float u,float v) => V.UnitZ*(1-2*end);
                Patch(2,2,(u,v)=>V.Lerp(Point(end,Mix(-.06f,Base(end),v),-1),
                    Point(end,Mix(-.06f,Base(end),v),1),u)+Out(u,v)*5,Out,(u,v)=>v==0?Shade:Brass);
                Patch(Count(18,10,6,3,0,0),4,Edge,Out,(u,v)=>Value(Hair(end),.7f+.32f*u+.17f*Sin(u*47)),7);
                int tufts=Count(32,14,6,0,0,0);
                for (int i=0;i<tufts;i++) {
                    float x=(i+.5f)/tufts;
                    Patch(1,3,(u,v)=>{
                        float y=v*(1.09f+.06f*Sin(i*23.72f));
                        float a=x+(.5f-u)*(2.1f-1.88f*v)/tufts+.028f*Sin(23*i+v*3)*v;
                        return Edge(a,y)+Out(u,v)*(.8f+2*v*Sin(i*8f));
                    },Out,(u,v)=>Value(Hair(end),1+.28f*Sin(3*i)),7);
                }
            }
            if (lod>=3) return;

            var rng=new Random(7793);
            float Rand()=>rng.NextSingle()-.5f;
            int strands=Count(198,88,32,0,0,0);
            foreach(int side in new[]{-1,1}) {
                for(int i=0;i<strands;i++) {
                    float u=(i+.5f+Rand()*.7f)/strands;
                    float len=1.005f+.128f*Rand(), lean=.03f*Rand(), spread=1.068f+Rand()*.23f;
                    float width=(1+.64f*Rand())/strands;
                    int colour=Value(Hair(u),1+Rand()*.58f);
                    Patch(1,lod==0?3:2,(s,v)=>{
                        float f=Mix(Base(u),len,v), a=u+f*lean+(s-.5f)*width*(1.22f-1.11f*f);
                        V p=Point(a,f,side);
                        p.X*=Mix(1.035f,spread,f);
                        return p;
                    },(s,v)=>V.UnitX*side,(s,v)=>Value(colour,.76f+v*.37f),7);
                }
            }
        }

        public void Locks()
        {
            int count=Count(28,20,14,9,0,0);
            int segments=Count(10,7,4,3,0,0);
            for (int i=0;i<count;i++) {
                float a=(i+.5f)/count*2-1, side=Abs(a);
                float length=143-38*side+16*Sin(2.29f*i);
                int colour=Value(0x3d291e,1+.19f*Sin(29*i));
                // 贴在后颈、再顺着披风散开，末梢轻微卷曲。
                Patch(lod<=1?4:2,segments,(u,v)=>{
                    float w=1.61f*(1-Pow(v,4)*.92f);
                    float f=a+(2*u-1)*w/count;
                    float x=(85+24*v)*f+(3+4*v)*Sin(8*v+7*i);
                    float z=-72+66*side*side-104*Pow(v,.75f)+6*Cos(7*v+7*i)-6*Sin(u*PI);
                    return new(x,1490-v*length,z);
                },(u,v)=>new V(a,0,-1),(u,v)=>Value(colour,.66f+.4f*Sin(u*PI)),7);
            }
        }
    }
}