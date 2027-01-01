using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    public static bool Strategos(string key) => key is "gk_gen" or "gs_gen" or "gt_gen";
    public void OfficerHelm(MeshTier t)
    {
        var m = new Kit(t);
        int lod = t.Name switch { "k1"=>0, "k0"=>1, "l0"=>2, "l1"=>3, "l2"=>4, _=>5 };
        // 骑手占图集左半边。39 同时用于胡须和旧盔缨，只删头顶的鬃毛。
        m.Drop(i => m.Bone(i)==4 && lod switch {
            <2 => m.M[4*i+3]==32 || m.M[4*i+3]==39 && m.P[i].Y>1.57f,
            5 => m.P[i].Y>1.68f,
            _ => m.U[2*i]>.405f*65535
        });
        var helm = new Corinthian(m,id,lod);
        helm.Shell();
        helm.CommandCrest();
        m.Finish();
    }

    sealed partial class Corinthian
    {
        // 颊侧的棕榈叶浮雕沿盔壁弯曲，横向展开，不占眼孔。
        void Cheek(int side,Func<int,float,float,V> wall)
        {
            float center=.99f;
            V Normal(float a) => new(side*Sin(a),0,Cos(a));
            void Relief(int n,int h,Func<float,float,(float x,float y,float rise)> shape,int color)
            {
                Patch(n,h,(u,v)=>{
                    var (x,y,r)=shape(u,v);
                    float a=center+x/112;
                    return wall(side,a,1490+y)+Normal(a)*r;
                },(u,v)=>Normal(center),(u,v)=>v==0?Shade:color);
            }
            for(int i=-3;i<=3;i++) {
                float a=i*.403f, len=37-3*Abs(i);
                Relief(lod==0?10:6,2,(u,v)=>{
                    float r=4+u*len, w=(2*v-1)*4.1f*Sin(u*PI);
                    return (r*Sin(a)+w*Cos(a),r*Cos(a)-w*Sin(a),.7f+Sin(v*PI)*1.9f);
                },Brass);
            }
            foreach(int s in new[]{-1,1}) {
                Relief(lod==0?32:18,2,(u,v)=>{
                    float a=9.2f*u-1.57f, r=(14-11*u)+(v-.5f)*2.6f;
                    return (s*(14+r*Sin(a)),r*Cos(a),.85f+Sin(v*PI)*1.45f);
                },Brass);
            }
        }

        public void CommandCrest()
        {
            bool cross=kind=="gs_gen", athens=kind=="gk_gen";
            V axis=cross?V.UnitX:-V.UnitZ, normal=cross?V.UnitZ:V.UnitX;
            V Center(float u,float v) {
                float a=cross?(u-.5f)*2.25f:Mix(-1.04f,1.84f,u);
                float tail=cross?0:Max(0,(u-.57f)/.43f);
                float height=(cross?159:athens?180:164)*(1-.18f*tail);
                float run=Sin(a)*((cross?132:155)+v*(cross?105:87))+tail*tail*v*39;
                return axis*run+new V(0,1590+Cos(a)*(159+height*v)-tail*tail*v*59,49);
            }
            float Width(float u,float v) => (13+v*(cross?15:20))*(cross?1:1-.47f*u*u);
            V Edge(float u,float v,float s) => Center(u,v)+normal*(s*Width(u,v));
            int ColorAt(float u) {
                float d=Abs(u-.5f);
                int c=cross ? (d>.395f || d<.056f ? 0x281d1a : 0xb42416)
                    : athens ? (u<.115f||u>.71f ? 0x352620 : 0xe6ce9e)
                    : (u is >.135f and <.207f or >.605f and <.67f ? 0xf3daa0 : 0x372a55);
                return Value(c,1+.13f*Sin(u*257)+.08f*Cos(u*77));
            }
            int n=Count(96,60,28,17,9,5);
            if(lod>=4) {
                Patch(n,1,(u,v)=>Center(u,v), (u,v)=>normal,(u,v)=>ColorAt(u),7);
                Patch(2,1,(u,v)=>Edge(cross?.5f:.33f,v,2*u-1),(u,v)=>axis,(u,v)=>ColorAt(.31f),7);
                return;
            }
            // 三枚有束腰的铜托，底部钻入盔壳，顶部嵌进弧形鬃座。
            foreach(float x in new[]{-.48f,0,.48f}) {
                float u=cross?.5f+x/2.25f:(1.04f+x)/2.88f;
                V p=new V(0,1586+Cos(x)*100,49)+axis*(Sin(x)*(cross?80:109));
                V q=Center(u,.06f);
                V Ring(float a) => normal*Cos(Tau*a)+axis*Sin(Tau*a);
                Patch(Count(14,10,8,5,0,0),4,(a,b)=>V.Lerp(p,q,b)+Ring(a)*(14-6*Sin(b*PI)),
                    (a,b)=>Ring(a),(a,b)=>b==.5f?Shade:Brass);
            }
            foreach(int s in new[]{-1,1}) {
                Patch(n,4,(u,v)=>Edge(u,v*.12f,s)+normal*(s*2*Cos(Tau*v)),
                    (u,v)=>normal*s,(u,v)=>v is 0 or 1 ? Brass : Shade);
                Patch(n,lod<2?5:2,(u,v)=>Edge(u,.114f+v*.854f,s),
                    (u,v)=>normal*s,(u,v)=>Value(ColorAt(u),.55f+.52f*v),7);
            }
            Patch(n,1,(u,v)=>Edge(u,0,2*v-1),(u,v)=>Center(u,0)-Center(u,1),(u,v)=>Shade);
            Patch(n,2,(u,v)=>Edge(u,.966f+.018f*Sin(PI*v),2*v-1),(u,v)=>Center(u,1)-Center(u,0),(u,v)=>ColorAt(u),7);
            foreach(int e in new[]{0,1}) {
                V Out(float u,float v)=>(2*e-1)*axis;
                Patch(2,1,(u,v)=>Edge(e,.12f*v,2*u-1),Out,(u,v)=>Brass);
                V Fringe(float u,float v) => Edge(e,.115f+.854f*v,2*u-1)+Out(u,v)*(3+v*7)*Sin(PI*u);
                Patch(Count(24,14,8,4,0,0),4,Fringe,Out,(u,v)=>Value(ColorAt(e),.64f+.34f*v+.2f*Sin(63*u)),7);
                int tufts=Count(52,30,10,0,0,0);
                for (int j=0;j<tufts;j++) {
                    float center=(j+.5f)/tufts, len=1.066f+.06f*Sin(j*21.34f);
                    Patch(1,4,(u,v)=>{
                        float t=center+(u-.5f)*(2.8f-2.7f*v)/tufts+.027f*v*Sin(j*3+v);
                        return Fringe(t,v*len)+Out(t,v)*(.8f+v*(5+4*Cos(j*3.7f)));
                    },Out,(u,v)=>Value(ColorAt(e),1+.3f*Sin(j*2.42f)),7);
                }
            }
            // 每根发束略有参差，马鬃收束在鬃座里，正面和侧面都留出细丝。
            int count=Count(242,107,36,0,0,0);
            var random=new Random(672);
            float Rand()=>random.NextSingle()-.5f;
            foreach(int s in new[]{-1,1})
                for(int i=0;i<count;i++) {
                    float a=(i+.5f+Rand()*.77f)/count;
                    float tip=1.017f+.091f*Rand(), lean=Rand()*.026f, fan=1.075f+Rand()*.162f;
                    int col=Value(ColorAt(a),1+.55f*Rand());
                    Patch(1,lod==0?4:2,(u,v)=>{
                        float y=Mix(.112f,tip,v);
                        return Edge(a+lean*v+(u-.5f)*(2.05f-1.93f*v)/count,y,s*Mix(.93f,fan,v));
                    },(u,v)=>normal*s,(u,v)=>Value(col,.65f+.45f*v),7);
                }
        }
    }
}
