// 使用基准包的骨骼和贴图，给近现代步兵另做作战装具。运行时无需生成。
// Add-Type -Path sim/Io/UnitFile.cs,sim/Io/MeshCodec.cs,tools/modern/TroopBake.cs
// [ModernTroopBake]::Run("$PWD/data")
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;
using V = System.Numerics.Vector3;

public sealed class ModernTroopBake
{
    record Kit(string Id,string Pattern,float Block,int Cloth,int Web,int Edge);
    static readonly Kit[] Kits = {
        new("ua_ran","363428 6e7155 949475 bbb592",.007f,0x50523f,0x696952,0x343b2b),
        new("ua_mar","201f19 49452b 56613b 8a805d",.008f,0x735236,0x946e48,0x493826),
        new("ya_ran","343323 666641 8a7e54 bca475",.0001f,0x635940,0x897851,0x403b2c),
        new("ya_mar","221f17 53432b 495b31 938051",.008f,0x7e6145,0xa07b54,0x503b27),
        new("ya_rif","3d3728 656842 8c825c c8b183",.0001f,0x736143,0x97815a,0x55482e),
        new("yb_rif","2c2c21 525136 75724d b8996b",.0001f,0x685e42,0x88805c,0x3f422f),
        new("yr_rif","18221a 34432a 505935 7d774d",.006f,0x3f482d,0x5a613d,0x2c351f),
        new("yc_rif","242921 4a513e 6a7056 a6a081",.007f,0x525441,0x747456,0x39392d),
        new("yk_rif","41402b 686143 8c8a65 b9ac83",.012f,0x54533a,0x746b44,0x3a3d27),
        new("yp_rif","55402a 836448 a48c65 d4be97",.009f,0x7a5d42,0x9e805b,0x4f3f2a)
    };
    readonly List<V> pos = new();
    readonly List<ushort> norm, uv;
    readonly List<byte> color, material, joints, weights;
    readonly List<int> index;
    readonly int lod, web, cloth, edge;
    readonly bool ranger, marine, modern, armyUa, armyIr;
    const int rubber=0x1b1b16, steel=0x363932;
    byte bone;
    ModernTroopBake(Kit kit,MeshTier m)
    {
        lod=Array.IndexOf(new[]{"k1","k0","l0","l1","l2","l3"},m.Name);
        ranger=kit.Id.EndsWith("_ran"); marine=kit.Id.EndsWith("_mar"); modern=kit.Id[0]=='y' && kit.Id!="yp_rif";
        armyUa=kit.Id=="yk_rif"; armyIr=kit.Id=="yp_rif";
        web=kit.Web; cloth=kit.Cloth; edge=kit.Edge;
        norm=new(m.N); uv=new(m.U); color=new(m.C); material=new(m.M);
        joints=new(m.J); weights=new(m.W); index=new(m.I);
        float X(int i,int k) => m.Min[k]+m.P[3*i+k]*m.Ext[k]/65535f;
        for (int i=0;i<m.Verts;i++)
        {
            int j=m.J[4*i];
            float x=X(i,0),y=X(i,1),z=X(i,2);
            // 收掉原来的宽帽檐，耳侧留出耳机的空间。
            if(j==4 && y>1.58f && z>.16f)z=.16f+(z-.16f)*.46f;
            if(j==4 && Math.Abs(x)>.086f && y<1.61f && (modern || ranger))x*=.92f;
            // 收短下摆，让腰包显露出来。
            if(j<=1 && y<.942f && y>.77f) { float q=Math.Clamp((.94f-y)*6,0,1); x*=1-q*.075f; y+=q*.023f; }
            // 插板背心比旧的背带薄，原来的胸前、背后弹袋移入背心内侧。
            if(j<=2 && y>1.025f) {
                if(z>.124f) z=.124f+(z-.124f)*.55f;
                if(z<-.10f)z=-.10f+(z+.10f)*.42f;
            }
            if((j==8 || j==12) && m.M[i*4+3]==4) {
                color[i*4]=(byte)(edge>>16);color[i*4+1]=(byte)(edge>>8);color[i*4+2]=(byte)edge;
                material[i*4+3]=2;
            }
            pos.Add(new(x,y,z));
        }
        if(lod<=3){Helmet();Vest();}
        Store(m);
    }

    int Vertex(V p, V n,int c,byte mat)
    {
        int i=pos.Count;pos.Add(p);
        var a=MeshTier.Oct(n.X,n.Y,n.Z,MeshCodec.NB);norm.Add(a.x);norm.Add(a.y);
        uv.Add(0);uv.Add(0);
        joints.AddRange([bone,0,0,0]);weights.AddRange([255,0,0,0]);
        color.AddRange([(byte)(c>>16),(byte)(c>>8),(byte)c,255]);
        material.AddRange([0,0,(byte)(mat==5?65:209),mat]);
        return i;
    }

    // 立体织带、通讯器材和包具。每段有单独的骨骼绑定，随头、胸和腰运动。
    void Strap(V a,V b,float width,float depth,int tint,byte mat=3)
    {
        V dir=V.Normalize(b-a);
        V side=V.Normalize(V.Cross(dir,MathF.Abs(dir.Z)>.95f?V.UnitY:V.UnitZ));
        V face=V.Cross(side,dir);
        side*=width*.5f;face*=depth*.5f;
        V[] off=[side+face,-side+face,-side-face,side-face];
        void Quad(V p,V q,V r,V s,V n)
        {
            n=V.Normalize(n);
            if(V.Dot(V.Cross(q-p,r-p),n)<0)(q,s)=(s,q);
            int i=Vertex(p,n,tint,mat);
            Vertex(q,n,tint,mat);Vertex(r,n,tint,mat);Vertex(s,n,tint,mat);
            index.AddRange([i,i+1,i+2,i,i+2,i+3]);
        }
        for(int j=0;j<4;j++){
            var l=off[j];var r=off[(j+1)%4];
            Quad(a+l,a+r,b+r,b+l,l+r);
        }
        Quad(a+off[0],a+off[1],a+off[2],a+off[3],-dir);
        Quad(b+off[0],b+off[1],b+off[2],b+off[3],dir);
    }
    void Box(float x,float y,float z,float w,float h,float d,int tint,byte mat=3)
    {
        if (lod>1 || Math.Min(w,h)<.025f) {
            Strap(new(x,y-h*.5f,z),new(x,y+h*.5f,z),w,d,tint,mat);
            return;
        }
        // 缝线包边：削去前后表面四周的直角，边缘略暗。
        float r=Math.Min(Math.Min(w,h)*.16f,.014f);
        float b=Math.Min(d*.18f,r*.75f);
        V point=new(x,y,z);
        V Ring(int i,int level){
            float s=level is 0 or 3 ? b : 0;
            float sx=i is 0 or 1 or 6 or 7 ? 1 : -1;
            float sy=i is 0 or 1 or 2 or 3 ? 1 : -1;
            float tx=i is 0 or 3 or 4 or 7 ? 0 : 1;
            return point+new V(sx*(w*.5f-s-tx*r),sy*(h*.5f-s-(1-tx)*r),level switch {0=>-d*.5f,1=>-d*.5f+b,2=>d*.5f-b,_=>d*.5f});
        }
        void Link(V p,V q,V r0,V r1,int c) {
            V n=V.Normalize(V.Cross(q-p,r0-p));
            if(V.Dot(p-point,n)<0) {n=-n; (q,r1)=(r1,q);}
            int i=Vertex(p,n,c,mat);Vertex(q,n,c,mat);Vertex(r0,n,c,mat);Vertex(r1,n,c,mat);
            index.AddRange([i,i+1,i+2,i,i+2,i+3]);
        }
        for(int k=0;k<8;k++){
            int j=(k+1)%8;
            for(int l=0;l<3;l++)Link(Ring(k,l),Ring(j,l),Ring(j,l+1),Ring(k,l+1),tint);
        }
        foreach(int l in new[]{0,3}){
            V axis=l==3?V.UnitZ:-V.UnitZ;
            int o=Vertex(point+axis*d*.5f,axis,tint,mat);
            for(int i=0;i<8;i++)Vertex(Ring(i,l),axis,tint,mat);
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                if(l==3)index.AddRange([o,o+i+1,o+j+1]);else index.AddRange([o,o+j+1,o+i+1]);
            }
        }
    }
    void Tube(V a,V b,float width,float depth,int tint,byte mat=2)
    {
        V dir=V.Normalize(b-a), u=V.Normalize(V.Cross(dir,V.UnitZ)),v=V.Cross(dir,u);
        int n=lod==2?7:16;
        V Off(int i){float h=MathF.Tau*i/n;return u*(width*MathF.Cos(h))+v*(depth*MathF.Sin(h));}
        for(int i=0;i<n;i++){
            V e=Off(i),f=Off(i+1);
            V p=V.Normalize(e),q=V.Normalize(f);
            int j=Vertex(a+e,p,tint,mat);Vertex(a+f,q,tint,mat);
            Vertex(b+f,q,tint,mat);Vertex(b+e,p,tint,mat);
            index.AddRange([j,j+1,j+2,j,j+2,j+3]);
            index.AddRange([Vertex(b,dir,tint,mat),Vertex(b+e,dir,tint,mat),Vertex(b+f,dir,tint,mat)]);
            index.AddRange([Vertex(a,-dir,tint,mat),Vertex(a+f,-dir,tint,mat),Vertex(a+e,-dir,tint,mat)]);
        }
    }

    void Helmet()
    {
        bone=4;
        if(armyIr) {
            // 宽檐盔外罩沙色盔布，保留正面束带。
            Strap(new(-.067f,1.638f,.162f),new(.067f,1.638f,.162f),.016f,.014f,edge);
            foreach(int sign in new[]{-1,1})
                Strap(new(sign*.061f,1.638f,.163f),new(sign*.105f,1.634f,.084f),.016f,.014f,edge);
            return;
        }
        // 额前夜视仪底座与折起的卡扣。
        Box(0,1.637f,.17f,.071f,.06f,.021f,edge,2);
        Box(0,1.64f,.184f,.039f,.043f,.016f,rubber,0);
        if(lod<3)Box(0,1.64f,.192f,.016f,.019f,.006f,steel,0);
        if(lod>2)return;
        foreach(int sign in new[]{-1,1}){
            if(modern || ranger){
                Box(sign*.106f,1.604f,.037f,.021f,.026f,.119f,edge,2);
                Tube(new(sign*.089f,1.555f,.029f),new(sign*.121f,1.555f,.029f),.043f,.035f,rubber);
                Tube(new(sign*.121f,1.555f,.029f),new(sign*.136f,1.555f,.029f),.039f,.032f,cloth);
                Tube(new(sign*.136f,1.555f,.029f),new(sign*.14f,1.555f,.029f),.029f,.026f,edge);
                if(lod<=1){
                    Box(sign*.14f,1.569f,.026f,.006f,.012f,.029f,web,2);
                    Strap(new(sign*.117f,1.62f,.002f),new(sign*.129f,1.574f,.018f),.008f,.008f,steel,0);
                    Strap(new(sign*.117f,1.62f,.067f),new(sign*.129f,1.574f,.04f),.008f,.008f,steel,0);
                    for(int j=0;j<4;j++)Box(sign*.118f,1.605f,.014f+.017f*j,.004f,.011f,.01f,rubber,0);
                }
            }
            if(ranger && !modern){
                // 老款游骑兵把风镜推至盔顶。
                Strap(new(sign*.008f,1.665f,.17f),new(sign*.083f,1.658f,.121f),.055f,.026f,rubber,2);
                Strap(new(sign*.012f,1.665f,.183f),new(sign*.078f,1.659f,.138f),.037f,.012f,0x343f3d,5);
            }
            if(ranger && modern){
                Box(0,1.653f,.195f,.098f,.025f,.018f,rubber,0);
                V joint=new(sign*.033f,1.636f,.203f),tip=new(sign*.033f,1.725f,.162f);
                V axis=V.Normalize(tip-joint);
                Tube(joint,tip,.018f,.018f,steel,0);
                Tube(joint+axis*.009f,joint+axis*.035f,.021f,.021f,rubber);
                Tube(tip-axis*.03f,tip,.022f,.022f,rubber);
                Tube(tip,tip+axis*.003f,.017f,.017f,0x263f44,5);
            }
        }
        if((modern || ranger) && lod<=1){
            Strap(new(-.126f,1.536f,.058f),new(-.095f,1.499f,.147f),.005f,.006f,rubber,0);
            Strap(new(-.095f,1.499f,.147f),new(-.043f,1.492f,.176f),.005f,.006f,rubber,0);
            Box(-.036f,1.492f,.174f,.028f,.019f,.019f,rubber,2);
            Box(0,1.639f,-.084f,.084f,.045f,.024f,cloth);
            Box(0,1.643f,-.096f,.047f,.02f,.004f,edge);
        }
    }

    void Vest()
    {
        bone=2;
        Box(0,1.225f,.133f,.259f,.263f,.078f,cloth);
        Box(0,1.224f,-.12f,.258f,.31f,.087f,cloth);
        Box(0,1.188f,-.192f,.196f,.29f,.102f,edge);
        foreach(int s in new[]{-1,1}){
            Strap(new(s*.112f,1.24f,.15f),new(s*.08f,1.394f,.107f),.066f,.04f,cloth);
            Strap(new(s*.08f,1.39f,.123f),new(s*.095f,1.382f,-.127f),.051f,.046f,cloth);
        }
        if(lod==3)return;
        foreach(int sign in new[]{-1,1}){
            // 肩带收紧扣、背后水袋束带。
            Box(.102f*sign,1.336f,.155f,.051f,.034f,.018f,edge,0);
            Box(.102f*sign,1.336f,.164f,.035f,.02f,.008f,web);
            Box(.072f*sign,1.197f,-.243f,.022f,.27f,.01f,web);
            if(lod<=1) {
                Strap(new(sign*.12f,1.274f,.166f),new(sign*.097f,1.327f,.154f),.016f,.009f,web);
                Box(sign*.12f,1.25f,.173f,.008f,.039f,.01f,edge);
                for(int j=0;j<3;j++)Box(sign*.075f,1.08f+j*.082f,-.25f,.045f,.02f,.0025f,edge);
            }
        }
        Box(0,1.305f,.175f,.161f,.061f,.008f,cloth);
        if(lod<=1){
            for(int i=0;i<5;i++)Box(-.09f+i*.045f,1.267f,.175f,.038f,.014f,.009f,web);
            for(int i=0;i<3;i++)Box(-.055f+i*.055f,1.335f,.176f,.049f,.012f,.009f,web);
        }
        Box(0,1.302f,.182f,.101f,.022f,.008f,edge);
        if (lod<=1 && armyUa) {
            Box(0,1.311f,.188f,.052f,.015f,.004f,0x2f547f);
            Box(0,1.296f,.188f,.052f,.015f,.004f,0xbc9d37);
        }
        if (lod<=1 && armyIr) {
            Box(0,1.313f,.188f,.053f,.01f,.004f,0x3c634d);
            Box(0,1.303f,.188f,.053f,.01f,.004f,0xb0aa96);
            Box(0,1.293f,.188f,.053f,.01f,.004f,0x7c4736);
        }
        if (lod<=1 && (marine || ranger)){
            // 小号识别贴，把国籍色压低到和战斗服近似的明度。
            for (int j=0;j<5;j++)Box(0,1.292f+j*.005f,.187f,.047f,.004f,.002f,j%2==0?web:edge);
            Box(-.013f,1.307f,.19f,.022f,.013f,.002f,cloth);
        }
        Box(0,1.234f,.173f,.243f,.014f,.006f,web);
        Box(-.139f,1.239f,-.132f,.052f,.161f,.051f,cloth,2);
        Box(-.153f,1.392f,-.132f,.006f,.174f,.007f,rubber,2);
        if(lod<2){
            Box(-.12f,1.267f,.171f,.041f,.06f,.029f,edge,2);
            for(int j=0;j<4;j++)Box(-.12f,1.264f+j*.005f,.186f,.029f,.002f,.002f,rubber,0);
            Box(0,1.25f,-.244f,.174f,.012f,.013f,cloth);
            Box(0,1.16f,-.244f,.174f,.012f,.013f,cloth);
        }
        bone=1;
        for(int j=-1;j<=1;j++) {
            float x=.076f*j,z=.182f-.01f*Math.Abs(j);
            Box(x,1.117f,z,.073f,.141f,.066f,edge);
            Box(x,1.119f,z+.014f,.068f,.135f,.044f,cloth);
            Box(x,1.175f,z+.033f,.065f,.045f,.017f,web);
            if(lod<=1){
                Box(x,1.143f,z+.04f,.017f,.045f,.006f,web);
                Box(x,1.131f,z+.044f,.011f,.008f,.004f,rubber,0);
                for(int n=0;n<2;n++)Box(x,1.06f+n*.029f,z+.037f,.064f,.013f,.004f,web);
            }
        }
    }
    void Store(MeshTier t)
    {
        t.Verts=pos.Count; t.I=index.ToArray();
        t.N=norm.ToArray();t.U=uv.ToArray();t.M=material.ToArray();t.C=color.ToArray();
        t.W=weights.ToArray();t.J=joints.ToArray();t.P=new ushort[t.Verts*3];
        for(int k=0;k<3;k++){
            float lo=pos.Min(v=>v[k]),hi=pos.Max(v=>v[k]); t.Min[k]=lo;t.Ext[k]=hi-lo;
            for(int j=0;j<t.Verts;j++)t.P[j*3+k]=(ushort)Math.Clamp(MathF.Round((pos[j][k]-lo)*65535f/(hi-lo)),0,65535);
        }
        MeshCodec.Weld(t);
    }
    static void Bake(string dir,Kit kit)
    {
        byte[] Read(string folder) => File.ReadAllBytes(Path.Combine(dir,folder,"za_rif.u"));
        var raw=Read("units");var u=UnitFile.Read(raw);
        var h=JsonNode.Parse(Encoding.UTF8.GetString(raw,8,BitConverter.ToInt32(raw,4)));
        h["k"]=kit.Id;
        h["meta"]["name"]=kit.Id;
        h["meta"]["field"]=JsonSerializer.SerializeToNode(new{block=kit.Block,colors=kit.Pattern.Split(' ')});
        UnitFile.Read(Read("fine"),u);
        foreach(var folder in new[]{"units","fine"}) {
            var segs=new List<(string,byte[])>();
            foreach(var (key,m) in u.Tiers)if((folder=="fine")==(key=="k1")){
                new ModernTroopBake(kit,m);
                segs.Add((key,MeshCodec.Encode(m,6)));
            }
            if(folder=="units"){
                segs.Add(("c",u.Color));segs.Add(("n",u.Normal));
            }
            var name=Path.Combine(dir,folder,kit.Id+".u");
            UnitFile.Write(name,JsonSerializer.SerializeToUtf8Bytes(h),segs);
        }
        var check=UnitFile.Read(File.ReadAllBytes(Path.Combine(dir,"units",kit.Id+".u")));
        UnitFile.Read(File.ReadAllBytes(Path.Combine(dir,"fine",kit.Id+".u")),check);
        if(check.Tiers.Count!=6 || check.K!=kit.Id || check.Set!="wwi")throw new InvalidDataException(kit.Id);
        foreach(var m in check.Tiers.Values){
            if(m.I.Any(i=>i<0||i>=m.Verts) || m.J.Any(j=>j>=check.Bones))throw new InvalidDataException(kit.Id+" "+m.Name);
        }
        Console.WriteLine($"{kit.Id}: {string.Join(" ",check.Tiers.Select(k=>k.Key+"="+k.Value.Tris))}");
    }
    public static void Run(string dir) => System.Threading.Tasks.Parallel.ForEach(Kits,
        new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=3},kit=>Bake(dir,kit));
}
