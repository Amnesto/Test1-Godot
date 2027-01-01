using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;
using V = System.Numerics.Vector3;
using J = System.Text.Json.Nodes.JsonNode;
using A = System.Text.Json.Nodes.JsonArray;
using static System.Math;

// 独立模型包。网格均在相应骨骼的局部坐标中生成，炮塔、俯仰架、旋翼、断翼不烘到固定车体上。
public sealed partial class ExtraArt
{
    const int steel=0x383c3b, dark=0x242829, tire=0x171b1b, edge=0x565b50, glass=0x325564, blue=0x2e475a,
        light=0xd2ca9a, red=0x972f25, grey=0x737975, sand=0xb39c6e, green=0x49523b, black=0x101416;
    static readonly int[] sides=[-1,1];
    static V P(double x,double y,double z)=>new((float)x,(float)y,(float)z);
    static V Vec(J a)=>P((double)a[0],(double)a[1],(double)a[2]);
    static A Pos(V v)=>new(v.X,v.Y,v.Z);
    static A At(V v)=>new(1,0,0,v.X,0,1,0,v.Y,0,0,1,v.Z);
    static V Origin(J a)=>P((double)a[3],(double)a[7],(double)a[11]);
    // RigMesh 以开方线性值存顶点色，但迷彩遮罩的基色取自 sRGB 字符串。
    static JsonObject Camo(int a,int b,int c,double scale)
    {
        int Srgb(int x)=>(int)Round(255*(1.055*Pow((x&255)/255.0,2/2.4)-.055));
        string key=$"#{Srgb(a>>16):x2}{Srgb(a>>8):x2}{Srgb(a):x2}";
        return new(){["k"]=1,["a"]=key,["b"]=$"#{b:x6}",["c"]=$"#{c:x6}",["s"]=scale,["e"]=-1,["o"]=0};
    }

    readonly List<float> xyz=[];
    readonly List<ushort> normals=[], uv=[];
    readonly List<byte> colors=[];
    readonly List<int> indices=[];
    readonly int paint;
    readonly bool high;
    ExtraArt(int paint,int lod){this.paint=paint; high=lod==0;}
    void Point(V v,V n,int c)
    {
        if(c<0)c=paint;
        xyz.AddRange([v.X,v.Y,v.Z]);
        var (u,w)=MeshTier.Oct(n.X,n.Y,n.Z,10);
        normals.Add(u);normals.Add(w);
        uv.AddRange([0,0,0xbc00,0xbc00,0,0,0,0]);
        colors.AddRange([(byte)(c>>16),(byte)(c>>8),(byte)c,(byte)(c is steel or dark or black ? 1 : 0)]);
    }
    void Face(V a,V b,V c,V d,int color,V normal=default)
    {
        V n=V.Cross(b-a,c-a);
        if(n.LengthSquared()<1e-15f) return;
        bool rev=V.Dot(n,normal)<0;
        if(rev)n=-n;
        int i=xyz.Count/3;
        Point(a,n,color); Point(b,n,color); Point(c,n,color);
        indices.AddRange(rev ? [i,i+2,i+1] : [i,i+1,i+2]);
        if(d!=c){Point(d,n,color);indices.AddRange(rev ? [i,i+3,i+2] : [i,i+2,i+3]);}
    }
    void Plate(V a,V b,V c,V d,V half,int color=-1)
    {
        V[] loop=[a,b,c,d];V mid=(a+b+c+d)*.25f;
        Face(a+half,b+half,c+half,d+half,color,half);
        Face(a-half,b-half,c-half,d-half,color,-half);
        for(int i=0;i<4;i++)
        {
            V e=loop[i],f=loop[(i+1)%4];
            Face(e+half,f+half,f-half,e-half,color,e+f-2*mid);
        }
    }
    void Box(double x,double y,double z,double w,double h,double d,int color=-1,double yaw=0,double pitch=0)
    {
        V c=P(x,y,z),r=P(Cos(yaw),0,-Sin(yaw))*(float)(w*.5),
            f=P(Cos(pitch)*Sin(yaw),Sin(pitch),Cos(pitch)*Cos(yaw))*(float)(d*.5),
            u=P(-Sin(pitch)*Sin(yaw),Cos(pitch),-Sin(pitch)*Cos(yaw))*(float)(h*.5);
        Plate(c-r-f,c+r-f,c+r+f,c-r+f,u,color);
    }
    // 多段椭圆截面沿指定轴放样，司机舱、发动机、炮管和机翼挂架共用。
    void Loft(V at,V x,V y,V axis,int color,int count,params (double z,double y,double r,double h)[] rows)
    {
        V Section(int k,double a,bool center=false)
        {
            var v=rows[k]; V c=at+axis*(float)v.z+y*(float)v.y;
            return center?c:c+x*(float)(v.r*Cos(a))+y*(float)(v.h*Sin(a));
        }
        int e=rows.Length-1;
        for(int i=0;i<count;i++)
        {
            double a=Tau*i/count,b=Tau*(i+1)/count;
            V norm=x*(float)Cos((a+b)*.5)+y*(float)Sin((a+b)*.5);
            for(int k=1;k<rows.Length;k++) Face(Section(k-1,a),Section(k-1,b),Section(k,b),Section(k,a),color,norm);
            V l=Section(0,0,true),r=Section(e,0,true);
            Face(Section(0,a),Section(0,b),l,l,color,-axis);
            Face(Section(e,a),Section(e,b),r,r,color,axis);
        }
    }
    void Tube(V a,V b,double r,int color=-1,double taper=1,int count=0)
    {
        V z=V.Normalize(b-a), x=V.Normalize(V.Cross(Abs(z.Y)>.94?V.UnitZ:V.UnitY,z)), y=V.Cross(z,x);
        Loft(a,x,y,z,color,count>0?count:high?12:7,(0,0,r,r),((b-a).Length(),0,r*taper,r*taper));
    }
    void Up(double x,double y,double z,double r,double h,int color=-1,double taper=1)=>Tube(P(x,y-h/2,z),P(x,y+h/2,z),r,color,taper);
    void Rail(double x,double y,double z,double r,double d,int color=-1,double taper=1)=>Tube(P(x,y,z-d/2),P(x,y,z+d/2),r,color,taper);

    void Import(RMesh m,V scale,Func<int,byte,int> tint=null,int emblem=0)
    {
        if(m.NB!=4||m.NX!=8)throw new InvalidDataException();
        int o=xyz.Count/3;
        for(int i=0;i<m.Verts;i++)
        {
            m.Pos(i,out float x,out float y,out float z);
            xyz.AddRange([x*scale.X,y*scale.Y,z*scale.Z]);
            var (nx,ny,nz)=MeshTier.UnOct(m.N[2*i],m.N[2*i+1],10);
            var (u,w)=MeshTier.Oct(nx/scale.X,ny/scale.Y,nz/scale.Z,10);
            normals.Add(u);normals.Add(w);
            int k=i*4, c=m.B[k]<<16|m.B[k+1]<<8|m.B[k+2];byte mat=m.B[k+3];
            if(tint!=null)c=tint(c,mat);
            colors.AddRange([(byte)(c>>16),(byte)(c>>8),(byte)c,mat]);
            int badge=(int)BitConverter.UInt16BitsToHalf(m.X[8*i+7]);
            for(int j=0;j<8;j++)
            {
                ushort value=m.X[8*i+j];
                if(j==7 && emblem!=0 && badge is 31 or 35 or 36 or 39)value=BitConverter.HalfToUInt16Bits((Half)emblem);
                if(j is 4 or 5 or 6 && mat==2)
                    value=BitConverter.HalfToUInt16Bits((Half)((float)BitConverter.UInt16BitsToHalf(value)*scale[j-4]));
                uv.Add(value);
            }
        }
        for(int i=0;i<m.I.Length;i+=3)
        {
            int h=8*m.I[i];
            // 伊军 69-II 车体母本上的五角星是独立贴花面。整面剔除，避免留下白色底片。
            if(paint==sand && (float)BitConverter.UInt16BitsToHalf(m.X[h+2])<-8 &&
                (int)BitConverter.UInt16BitsToHalf(m.X[h+7])==32)continue;
            indices.AddRange([o+m.I[i],o+m.I[i+1],o+m.I[i+2]]);
        }
    }
    RMesh Finish()
    {
        var m=new RMesh{NX=8,NB=4,X=uv.ToArray(),B=colors.ToArray(),N=normals.ToArray(),I=indices.ToArray()};
        m.SetPos(xyz.ToArray()); m.Weld();
        if(m.Tris==0) throw new InvalidDataException("没有网格");
        return m;
    }
    static (J js,RMesh[] mesh) Read(string root,string name)
    {
        var p=Pak.Read(File.ReadAllBytes(Path.Combine(root,name+".prc")));
        return (J.Parse(p.Json.GetRawText()),RMesh.Split(p.Get("M")));
    }
    sealed class Builder
    {
        public readonly A parts=new();
        readonly List<RMesh> ms=[];
        public void Add(string key,int lod,ExtraArt shape)
        {
            var m=shape.Finish();
            var bb=new A();
            foreach(float a in m.Min)bb.Add(a);
            for(int i=0;i<3;i++)bb.Add(m.Min[i]+m.Ext[i]);
            parts.Add(new JsonObject{["k"]=key,["q"]=lod,["m"]=ms.Count,["bb"]=bb,["tris"]=m.Tris});
            ms.Add(m);
        }
        public void Save(string dir,string prefix,string id,J js)
        {
            js["parts"]=parts;js["k"]=id;
            string name=prefix+"_"+id;
            Pak.Write(Path.Combine(dir,name+".prc"),JsonSerializer.SerializeToUtf8Bytes(js),[new Pak.Seg("M",RMesh.Join(ms))],7);
            Check(dir,name);
        }
    }
}
