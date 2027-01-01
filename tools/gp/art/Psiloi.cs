using Era.Io;
using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 轻兵仍用母本的动作和装备。衣褶在绑定姿势做，裙缘和衬里共用一个位移场。
    void LightKit(MeshTier t)
    {
        bool helot = id == "gs_jav", boeotian = id == "gt_pel";
        bool archer = id.EndsWith("_arc"), peltast = helot || boeotian || id == "gk_pel";
        int lod = t.Name switch { "k1"=>0, "k0"=>1, "l0"=>2, "l1"=>3, "l2"=>4, _=>5 };
        var kit = new Kit(t);

        // 色雷斯人的皮帽包括帽顶、垂下的护耳与细毛边，后两件也有绑在肩骨上的顶点。
        if (helot || boeotian) {
            if (lod == 5) {
                // 远景的帽子只有五边形柱体，直接改变轮廓和平均色。
                for (int i=0; i<t.Verts; i++) {
                    var q = kit.P[i];
                    if (kit.Bone(i)!=4 || !(q.Y is >1.56f and <1.58f or >1.74f)) continue;
                    bool top = q.Y>1.68f;
                    float f = top ? .58f : helot ? .87f : 1.25f;
                    kit.P[i] = new(q.X*f,top ? 1.69f : 1.575f,.05f+(q.Z-.05f)*f);
                    int tint=helot ? 0x654531 : 0xae8f5b;
                    for (int j=0;j<3;j++) kit.C[4*i+j]=(byte)(tint>>(16-8*j));
                }
            } else {
                kit.Drop(i => kit.P[i].Y>1.34f && ((kit.U[2*i]>.81f*65535 && kit.U[2*i+1]>.31f*65535) ||
                    (kit.M[4*i+3]==35 && kit.Bone(i)==4)));
                TravelHat(kit,lod,boeotian);
            }
        }

        // 只动胸腹、短袖及衣摆，避开腰带、箭囊的斜带与持械的手。
        if (lod<=3) {
            for (int i=0; i<t.Verts; i++) {
                if (t.M[i*4+3]!=255 || t.C[i*4+3]<128) continue;
                float u=t.U[2*i]/65535f, v=t.U[2*i+1]/65535f;
                var q=kit.P[i];
                bool skirt=u is >=.5f and <.7f && v is >.59f and <.75f && q.Y<1.01f;
                if (!skirt && !(v<.37f && q.Y>1.02f && (u<.5f || v<.11f))) continue;
                float sleeve = u<.5f ? 1 : 1-Gather(.098f,.108f,v);
                var n=kit.N[i];
                // 沿两个切向求位移后的法线，纹理缝两边保持同样的斜率。
                var a=V.Normalize(V.Cross(n,Abs(n.Y)<.9f ? V.UnitY : V.UnitZ));
                var b=V.Cross(n,a);
                V Drape(V p) => Linen(p,skirt,sleeve,archer,lod);
                kit.P[i]=Drape(q);
                var dx=Drape(q+a*.001f)-Drape(q-a*.001f);
                var dy=Drape(q+b*.001f)-Drape(q-b*.001f);
                kit.N[i]=V.Normalize(V.Cross(dx,dy));
            }
        }
        if (peltast && lod<=2) BootBands(kit,lod,helot ? 0x573a2a : boeotian ? 0x392d28 : 0x67401e);
        kit.Finish();
    }

    static float Gather(float lo,float hi,float v)
    {
        float a=Math.Clamp((v-lo)/(hi-lo),0,1);
        return a*a*(3-2*a);
    }

    static V Linen(V p,bool skirt,float sleeve,bool archer,int lod)
    {
        float x=p.X, y=p.Y, z=p.Z-.031f, ax=Abs(x), a=Atan2(z*1.26f,x);
        float fine=lod switch {0=>1,1=>.9f,2=>.63f,_=>.26f};
        if (skirt) {
            float hem=1-Gather(.71f,.981f,y);
            // 两侧衣缝有狭长三角，沿缝减弱褶皱，避免行走摆腿时翻面。
            float pleat=fine*(.16f+.84f*Gather(.26f,.72f,Abs(Sin(a))));
            float fold=Sin(13*a+.9f*Sin(3*a)+(y-.65f)*4.4f)+.5f*Sin(19*a+1.4f*Cos(4*a)-y*3);
            float scale=hem*(.026f*pleat*fold-.033f);
            return p+new V(x*scale,hem*(.009f*Sin(5*a)+.0035f*pleat*fold),z*scale);
        }
        float waist=Gather(1.025f,1.064f,y)*(1-Gather(1.30f,1.40f,y));
        float belt=1-Gather(1.04f,1.14f,y);
        float strap=archer ? Gather(.032f,.074f,Abs(x-(y-1.26f)*.60f)) : 1;
        float crease=Sin(9*a+1.7f*Sin(3*a)+7*y)+.38f*Cos(17*a-14*y);
        float bunch=Cos((y-1.064f)*74 + 1.7f*Sin(a*3+.2f));
        float radial=(.048f+.051f*belt+fine*(.021f*crease+.027f*bunch*belt))*waist*strap;
        var body=new V(x*radial,-.009f*waist*belt*strap,z*radial);
        float side=Gather(.17f,.245f,ax);
        float cuff=Gather(.18f,.294f,ax)*sleeve;
        float flare=(.12f+.04f*fine*Sin(70*ax-11*z))*cuff;
        float v=y-1.322f+(ax-.19f)*1.02f;
        var arm=new V(Sign(x)*v*flare,-.019f*cuff+v*flare,(p.Z-.018f)*flare*1.6f);
        return p+V.Lerp(body,arm,side);
    }

    static void TravelHat(Kit m,int lod,bool brim)
    {
        // 黑劳士的低软帽和维奥蒂亚投枪手的宽边毡帽。帽口朝额头升高，额角留出视野。
        int n=lod switch{ 0=>36, 1=>24, 2=>16, 3=>10, _=>7 };
        int cloth=brim ? 0x966535 : 0x764c30, band=brim ? 0x624024 : 0x53311d;
        int prev=-1;
        void Ring(float r,float y,float normalY,int color)
        {
            int row=m.P.Count;
            for (int i=0;i<n;i++) {
                float a=i*Tau/n, c=Cos(a), s=Sin(a), l=Math.Clamp(r/.094f,0,1);
                float edge=brim?Gather(.096f,.155f,r):0;
                float wave=brim ? (.008f*Cos(2*a)+.005f*Sin(3*a))*edge : .002f*l*Cos(5*a);
                float h=y+wave+l*(brim ? .018f : .023f)*s;
                float z=.047f+s*(brim?1.14f:1.16f)*r;
                float shift=brim?0:.010f*Gather(1.608f,1.681f,y);
                var q=new V(c*r+shift,h,z);
                var normal=V.Normalize(new V(c-.28f*edge*c*normalY,normalY,.89f*s+.35f*edge*s*normalY));
                m.Add(q,normal,color,35,4);
            }
            if(prev>=0) for(int i=0;i<n;i++){
                int j=(i+1)%n;
                m.Quad(prev+i,prev+j,row+j,row+i);
            }
            prev=row;
        }
        if (brim) {
            if (lod<4) Ring(.076f,1.570f,-10,0x734425);
            Ring(.156f,1.560f,-8,0x734425);
            if (lod<3) Ring(.157f,1.564f,.1f,0x573621);
            Ring(.153f,1.567f,8,cloth);
            Ring(.096f,1.589f,3,cloth);
        } else {
            Ring(.079f,1.553f,-4,band);
            Ring(.096f,1.556f,-.5f,band);
        }
        if(lod<4) {
            Ring(.097f,brim?1.590f:1.561f,0,band);
            Ring(.096f,brim?1.596f:1.575f,.12f,band);
            Ring(.094f,brim?1.598f:1.578f,.1f,cloth);
        }
        Ring(.092f,brim?1.611f:1.594f,.25f,cloth);
        Ring(.080f,1.638f,.53f,cloth);
        if (lod<3) Ring(.055f,1.663f,1.4f,cloth);
        Ring(.029f,brim ? 1.672f : 1.690f,2.9f,cloth);
        int pole=m.Add(new V(brim ? 0 : .010f,brim ? 1.675f : 1.699f,.047f),V.UnitY,cloth,35,4);
        for(int i=0;i<n;i++) m.Tri(prev+i,prev+(i+1)%n,pole);
    }

    static void BootBands(Kit m,int lod,int color)
    {
        // 靴筒处的皮带绑小腿，不改脚踝与足部动作。
        int n=lod switch{0=>24,1=>16,_=>10};
        foreach(int side in new[]{-1,1}) {
            byte shin=side==1 ? (byte)14 : (byte)17;
            int start=m.P.Count;
            foreach((float y,float r,float ny) in new (float,float,float)[]{
                (.318f,.052f,-1.4f),(.321f,.066f,-.25f),(.335f,.067f,.15f),(.338f,.052f,1.4f)}) {
                int row=m.P.Count;
                for(int i=0;i<n;i++) {
                    float a=i*Tau/n,c=Cos(a),s=Sin(a);
                    m.Add(new V(side*(.166f-.12f*(y-.32f))+r*c*.94f,y+.005f*s,.001f+r*s),
                        V.Normalize(new V(c,ny,s)),color,34,shin);
                }
                if(row>start) for(int i=0;i<n;i++) {
                    int j=(i+1)%n;
                    m.Quad(row-n+i,row-n+j,row+j,row+i);
                }
            }
        }
    }
}
