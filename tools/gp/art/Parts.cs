using Era.Io;
using V = System.Numerics.Vector3;

sealed partial class Model
{
    public void Paint(MeshTier t)
    {
        bool wrap = nat=="gm";
        for (int i=0;i<t.Verts;i++) {
            int j=i*4, mat=t.M[j+3];
            // 象楼两侧各给弓手留出约一掌半的余地，仍窄于象身。
            if(id=="gm_ele" && t.J[j]==47) {
                float x=(t.Min[0]+t.Ext[0]*t.P[3*i]/65535f)*1.185f;
                t.P[3*i]=(ushort)Math.Clamp(MathF.Round((x-t.Min[0])*65535/t.Ext[0]),0,65535);
            }
            if (mat==255) {
                Tint(t.C,j,t.U[i*2]/65535f,t.U[i*2+1]/65535f);
            } else if (mat%32 is 3 or 7 && t.C[j] > 1.65f*t.C[j+1]) {
                // 头盔的缨饰和马鬃分开处理，不能把坐骑也改成旗色。
                if (t.J[j]==4 || t.J[j+1]==4) Set(t.C,j,p.Main,.13f+t.C[j]/165f);
            }
        }
        if(!wrap || t.Name is "l2" or "l3") return;
        // 象队、战车把几个乘员拼在同一幅图集上。每人的旧头饰在其子图最右的 19%。
        (byte joint,float start,float width)[] heads = id switch {
            "gm_ele" => [(4,2f/3,1f/3),(52,2f/3,1f/6),(74,2f/3,1f/6),(96,5f/6,1f/6),(119,5f/6,1f/6)],
            "gm_ch" => [(4,0,1f/3),(121,0,1f/3),(144,1f/3,1f/3)],
            _ => [(4,0,horse?.5f:1f)]
        };
        var m = new Cloth(t,heads,horse);
        foreach(var h in heads) m.Turban(h.joint,officer,p.Main,p.Edge,id is "gm_swd" or "gm_cav" || h.joint is 52 or 74 or 121);
        m.Finish();
    }

    // 只有头巾替换旧头饰。用原头骨驱动，弓、标枪、骑手姿势不变。
    sealed class Cloth
    {
        readonly MeshTier t;
        readonly int sides;
        readonly List<V> pos = [];
        readonly List<ushort> normals,uv;
        readonly List<byte> color,joints,weights,material;
        readonly List<int> triangles=[];
        byte bone; readonly bool horse;
        public Cloth(MeshTier m,(byte joint,float start,float width)[] heads,bool riding) {
            horse=riding;
            t=m;
            sides=t.Name switch {"k1"=>24,"k0"=>16,"l0"=>12,"l1"=>8,_=>6};
            normals=new(m.N);uv=new(m.U);color=new(m.C);material=new(m.M);joints=new(m.J);weights=new(m.W);

            float[] cutoff = new float[256];
            Array.Fill(cutoff,float.PositiveInfinity);
            foreach(var h in heads) cutoff[h.joint] = 65535*(h.start+h.width*.81f);
            bool[] omit=new bool[m.Verts];
            for(int i=0;i<m.Verts;i++) {
                int j=i*4;
                float F(int k) => m.Min[k]+m.Ext[k]*m.P[i*3+k]/65535f;
                pos.Add(new(F(0),F(1),F(2)));
                omit[i]=(m.J[j]==0 && m.J[j+1]==4 && m.W[j+1]==255 && m.M[j+3]<128) ||
                        m.U[i*2]>cutoff[m.J[j]];
            }
            for(int i=0;i<m.I.Length;i+=3) {
                int a=m.I[i],b=m.I[i+1],c=m.I[i+2];
                if(!omit[a] && !omit[b] && !omit[c]) triangles.AddRange([a,b,c]);
            }
        }
        void Vertex(V point,V normal,int c,byte m)
        {
            pos.Add(point); var nn=MeshTier.Oct(normal.X,normal.Y,normal.Z,MeshCodec.NB);
            normals.Add(nn.x); normals.Add(nn.y); uv.Add(0); uv.Add(0);
            joints.AddRange([bone,0,0,0]); weights.AddRange([255,0,0,0]);
            color.AddRange([(byte)(c>>16),(byte)(c>>8),(byte)c,255]);
            material.AddRange([0,(byte)(m==0?198:0),(byte)(m==0?96:190),m]);
        }
        void Join(int prev,int now) {
            for(int i=0;i<sides;i++){
                int j=(i+1)%sides;
                triangles.AddRange([prev+i,now+i,prev+j,prev+j,now+i,now+j]);
            }
        }
        // 横向椭圆截面，层叠的布沿斜向缠绕。发际线在面部上方，后脑包到耳后。
        void Band(float rx,float rz,float height,float rise,float tilt,int cloth,byte materialId=3,float z=.056f)
        {
            int prev=-1;
            int count=sides>=16?8:sides>=10?6:4;
            for(int h=0;h<=count;h++) {
                float f=h*MathF.Tau/count,cs=MathF.Cos(f),sn=MathF.Sin(f);
                float x=rx + .006f*cs, d=rz+.006f*cs;
                int now=pos.Count;
                for (int i=0;i<sides;i++) {
                    float a=i*MathF.Tau/sides,ca=MathF.Cos(a),sa=MathF.Sin(a);
                    Vertex(new(x*ca,height+rise*sn+tilt*ca+.020f*sa,z+d*sa),V.Normalize(new(ca*cs,sn,sa*cs)),cloth,materialId);
                }
                if(prev>=0) Join(prev,now);
                prev=now;
            }
        }
        public void Turban(byte joint,bool royal,int teal,int gold,bool green)
        {
            bone=joint;
            int cloth=royal?0x135751:green?teal:0xe4d4b0;
            int edge=royal?gold:green?0xd4b579:teal;
            int prev=-1;
            foreach(var (y,w,h) in new (float,float,float)[]{(1.545f,.070f,-.6f),(1.577f,.103f,-.1f),(1.63f,.106f,.1f),(1.673f,.081f,.54f),(1.692f,.04f,.89f),(1.694f,0,1)}) {
                int layer=pos.Count;
                for(int i=0;i<sides;i++) {
                    float a=i*MathF.Tau/sides,ca=MathF.Cos(a),sa=MathF.Sin(a);
                    Vertex(new(w*ca, y+.020f*sa*(w/.106f), .056f+w*1.045f*sa),V.Normalize(new(ca*(1-h*h),h,sa*(1-h*h))),cloth,3);
                }
                if(prev>=0) Join(prev,layer);
                prev=layer;
            }
            if(sides<8) return;
            Band(.104f,.110f,1.579f,.016f,.009f,cloth);
            Band(.107f,.113f,1.602f,.015f,-.013f,edge);
            Band(.107f,.113f,1.624f,.018f,.017f,cloth);
            if(sides>=12) {
                Band(.101f,.108f,1.644f,.015f,-.011f,cloth);
                Band(.094f,.101f,1.661f,.010f,-.011f,cloth);
                Band(.109f,.116f,1.592f,.0035f,-.013f,gold,0);
                if(royal) Band(.106f,.114f,1.65f,.004f,-.011f,gold,0);
            }
        }
        public void Finish()
        {
            t.I=triangles.ToArray();t.Verts=pos.Count;t.P=new ushort[pos.Count*3];
            t.N=normals.ToArray();t.U=uv.ToArray();t.C=color.ToArray();t.M=material.ToArray();
            t.J=joints.ToArray();t.W=weights.ToArray();
            for(int j=0;j<3;j++) {
                float lo=pos.Min(v=>v[j]),hi=pos.Max(v=>v[j]);t.Min[j]=lo;t.Ext[j]=hi-lo;
                for(int i=0;i<pos.Count;i++)t.P[i*3+j]=(ushort)Math.Clamp(MathF.Round((pos[i][j]-lo)*65535/(hi-lo)),0,65535);
            }
            MeshCodec.Weld(t);
        }
    }
}
