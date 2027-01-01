using Era.Io;
using V = System.Numerics.Vector3;

sealed partial class Model
{
    // 离线改件。所有接点都用原骨架的绑定姿势，最后把未引用的旧件剔除。
    public sealed class Kit
    {
        readonly MeshTier t;
        public readonly List<V> P = [], N = [];
        public readonly List<byte> C, J, W, M;
        public readonly List<ushort> U;
        public readonly List<int> I;
        public Kit(MeshTier mesh)
        {
            t = mesh;
            C = new(t.C); J = new(t.J); W = new(t.W); M = new(t.M); U = new(t.U); I = new(t.I);
            for (int i = 0; i < t.Verts; ++i) {
                float F(int a) => t.Min[a] + t.P[3*i+a]*t.Ext[a]/65535f;
                P.Add(new(F(0), F(1), F(2)));
                var (x,y,z) = MeshTier.UnOct(t.N[2*i], t.N[2*i+1], MeshCodec.NB);
                N.Add(new(x,y,z));
            }
        }
        public byte Bone(int i) {
            int off = i*4, b = off;
            for (int j = off+1; j<off+4; j++) if (W[j]>W[b]) b = j;
            return J[b];
        }
        public void Drop(Func<int,bool> omit) {
            bool[] remove = new bool[P.Count];
            for (int i=0; i<P.Count; ++i) remove[i]=omit(i);
            int dst=0;
            for (int i=0; i<I.Count; i+=3) {
                if (remove[I[i]] || remove[I[i+1]] || remove[I[i+2]]) continue;
                for (int j=0; j<3; ++j) I[dst++]=I[i+j];
            }
            I.RemoveRange(dst, I.Count-dst);
        }
        public int Add(V pos, V normal, int rgb, byte mat, byte bone, byte bone2=0, float blend=0) {
            int i=P.Count;
            P.Add(pos); N.Add(normal);
            U.Add(0); U.Add(0);
            J.AddRange([bone,bone2,0,0]);
            byte b = (byte)Math.Clamp(MathF.Round(blend*255),0,255);
            W.AddRange([(byte)(255-b),b,0,0]);
            C.AddRange([(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255]);
            M.AddRange([0,(byte)(mat%32==0 ? 215 : 0),(byte)(mat%32==0 ? 88 : mat%32==2 ? 142 : 190),
                (byte)(t.Name is "l2" or "l3" ? 64+mat : mat)]);
            return i;
        }
        public void Tri(int a, int b, int c) {
            V n = V.Cross(P[b]-P[a],P[c]-P[a]);
            if (n.LengthSquared()<1e-20f) return;
            if (V.Dot(n,N[a]+N[b]+N[c])<0) (b,c)=(c,b);
            I.Add(a); I.Add(b); I.Add(c);
        }
        public void Quad(int a,int b,int c,int d) { Tri(a,b,c); Tri(c,d,a); }
        public void Finish() {
            t.I=I.ToArray(); t.Verts=P.Count; t.P=new ushort[P.Count*3]; t.N=new ushort[P.Count*2];
            t.C=C.ToArray(); t.J=J.ToArray(); t.W=W.ToArray(); t.M=M.ToArray(); t.U=U.ToArray();
            for (int j=0; j<3; j++) {
                float lo=P.Min(v=>v[j]), hi=P.Max(v=>v[j]);
                t.Min[j]=lo; t.Ext[j]=hi-lo;
                for (int i=0; i<P.Count; i++) t.P[i*3+j]=(ushort)Math.Clamp(MathF.Round((P[i][j]-lo)*65535/(hi-lo)),0,65535);
            }
            for (int i=0; i<P.Count; i++) {
                V n=N[i];
                if (!float.IsFinite(P[i].LengthSquared()+n.LengthSquared())) throw new InvalidDataException($"Bad vertex {t.Name}/{i}");
                (t.N[2*i],t.N[2*i+1])=MeshTier.Oct(n.X,n.Y,n.Z,MeshCodec.NB);
            }
            MeshCodec.Weld(t);
        }
    }
}
