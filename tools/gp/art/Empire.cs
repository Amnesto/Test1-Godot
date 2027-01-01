using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 两种军团兵的躯干 UV 同源。禁卫军保留原腰牌、白短衣、蓝盾，以锁甲覆盖旧鳞甲。
    public static void Mail(byte[] dst, byte[] src, int width)
    {
        if (src.Length!=dst.Length || width!=1024) throw new InvalidDataException("锁甲图集尺寸不一致");
        foreach (var (x,y,w,h) in new[] { (0,0,505,319),(0,350,505,80),(505,611,210,73) })
            for (int j=y; j<y+h; j++) {
                int a=4*(j*width+x);
                Array.Copy(src,a,dst,a,w*4);
                for (int i=a+3;i<a+w*4;i+=4) dst[i]=255;
            }
    }

    static void HelmetTint(byte[] c,int i,float x,float y)
    {
        if (x<.81f || y<.326f || y>.487f) return;
        // 近处的铁盔另有网格。中景图集里保留铜镶边与压花。
        if (c[i]>c[i+1]*1.16f && c[i+1]>c[i+2]*1.23f)
            Set(c,i,0xa1a6a9,c[i]/183f);
    }

    public void Empire(MeshTier t)
    {
        int lod=t.Name switch {"k1"=>0,"k0"=>1,"l0"=>2,"l1"=>3,"l2"=>4,_=>5};
        if (nat!="ri") {
            if (id is "rw_cav" or "rl_bai" or "rd_jie") Elite(t,lod);
            // 羽冠的冠带有独立材质，改色时避开脸、胡须和马鬃。
            if (officer && lod<2) {
                var cap=new Kit(t);
                for(int i=0;i<t.Verts;i++) {
                    int j=4*i;
                    if (cap.Bone(i)==4 && cap.P[i].Y>1.56f && t.M[j+3] is 35 or 3)
                        Set(t.C,j,p.Main,.35f+t.C[j]/200f);
                }
            }
            return;
        }
        var m=new Kit(t);
        if (id=="ri_mar") {
            // 共和国晚期军团兵保留铜盔的顶钮，不沿用布匿战争壮年兵的长羽。
            m.Drop(i=>m.Bone(i)==4 && (m.P[i].Y>1.74f ||
                lod<2 && m.P[i].Y>1.70f && m.M[4*i+3] is 38 or 39));
        } else {
            for(int i=0;i<t.Verts;i++) {
                int j=4*i;
                if (m.Bone(i)!=4) continue;
                V q=m.P[i];
                if(lod<2 && m.M[j+3]==32 && q.Y>1.44f) {
                    bool brass = q.Y is >1.578f and <1.585f || q.Y is >1.603f and <1.609f;
                    int c=brass ? 0xe6bb71 : 0xa6aaae;
                    float value=Math.Clamp((m.C[j]+m.C[j+1]*.3f)/219f,.32f,1.13f);
                    if(id=="ri_eq" && !brass) continue;
                    m.C[j]=(byte)Min(255,(c>>16)*value);
                    m.C[j+1]=(byte)Min(255,((c>>8)&255)*value);
                    m.C[j+2]=(byte)Min(255,(c&255)*value);
                }
                if(lod>=4 && q.Y>1.53f && m.C[j]>m.C[j+1]*1.18f && m.C[j+1]>m.C[j+2]*1.28f) {
                    byte v=(byte)Min(255,m.C[j]*.93f);
                    m.C[j]=m.C[j+1]=m.C[j+2]=v;
                }
            }
            if (id=="ri_arc" && lod<=3) Wrist(m,lod);
        }
        m.Finish();
    }

    // 持弓臂的皮护腕。沿原网格每个方向的最外点贴合袖口，始终随前臂骨运动。
    static void Wrist(Kit m,int lod)
    {
        V a=new(.35f,1.138f,.022f), b=new(.481f,1.008f,.205f);
        V axis=V.Normalize(b-a), e=V.Normalize(V.Cross(axis,V.UnitY)), f=V.Cross(axis,e);
        var arm=Enumerable.Range(0,m.P.Count).Where(i=>m.Bone(i)==7).Select(i=>m.P[i]-a).ToArray();
        int n=lod switch {0=>28,1=>18,2=>12,_=>8};
        void Loop(float t,float rise,int color,bool connect,byte material=2)
        {
            for(int j=0;j<=n;j++) {
                var (s,c)=SinCos(Tau*j/n); V normal=e*c+f*s;
                float r=.041f;
                foreach (V p in arm) {
                    float d=Abs(V.Dot(axis,p)-t);
                    if (d<.025f) r=Max(r,V.Dot(normal,p)-d*.20f);
                }
                int i=m.Add(a+axis*t+normal*(r+rise),normal,color,material,7);
                if(connect && j>0) m.Quad(i-n-2,i-n-1,i,i-1);
            }
        }
        for (int i=0;i<=6;i++) Loop(.106f+i*.018f,.003f,i is 0 or 6?0x3a2114:0x743c25,i>0);
        if(lod>2)return;
        foreach (float start in new[]{.111f,.155f,.198f}) {
            Loop(start,.005f,0x3a2117,false);
            Loop(start+.004f,.008f,0xad7846,true);
            Loop(start+.011f,.007f,0x73472b,true);
            Loop(start+.013f,.004f,0x372316,true);
        }
    }
}
