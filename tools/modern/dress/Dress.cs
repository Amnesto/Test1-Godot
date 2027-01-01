using System.Text.Json;
using System.Text.Json.Nodes;
using System.Numerics;
using Era.Io;

// 按作战时期和岗位选装，舰员、机组、装甲兵不套步兵装具。
sealed partial class Model
{
    readonly string key,nat,role;
    readonly bool historic,modern,deck,flight,vehicle,fresh,guard,helmet,plates,operatorKit,issued;
    readonly int web,edge,fabric,shell;
    readonly float block;
    readonly int[] colors;
    static readonly int[] sides=[-1,1];
    public Model(string name,JsonNode head) {
        key=name; nat=name[..2]; role=name[3..];
        historic=nat[0] is 'w' or 'x';
        modern=nat[0] is 'u' or 'y';
        deck=role is "tar" or "noff";
        flight=role is "plt" or "jet";
        vehicle=role=="tnk";
        fresh=deck && nat is "wi" or "wr" or "wa" or "xb" or "xf" or "xd" or "xi" or "xr" or "xc" || modern || key is "xf_plt" or "xi_plt" or "xc_plt" || nat is "vf" or "zf" or "zi" || (deck && !historic);
        guard=role is "par" or "grd" or "ran" or "mar";
        helmet=fresh && !(deck && historic) && !flight && !vehicle && role!="noff";
        plates=modern && !deck && !vehicle && !flight && nat!="uq";
        operatorKit=plates && nat[0]=='y' && nat!="yp";
        issued=fresh && !deck && !vehicle && !flight;
        (string pattern,block,web)=Scheme();
        edge=Tone(web,.65f);
        colors=pattern.Split().Select(s=>Convert.ToInt32(s,16)).ToArray();
        fabric=colors[1]; shell=nat switch{
            "vf"=>0x555338,"zf"=>0x555739,"zi"=>0x706944,"uq"=>0x9a895c,
            _ when deck=>Tone(fabric,.76f),_=>fabric
        };
        head["k"]=key;
        var meta=head["meta"];
        meta["name"]=key;
        meta["outfit"]=JsonSerializer.SerializeToNode(new {nation=nat,role,cut=Cut(),revision=1});
        if(fresh)meta["field"]=JsonSerializer.SerializeToNode(new{block,colors=pattern.Split()});
        if(nat is "zi" or "uq")meta["sk"]=JsonNode.Parse("[0.448,0.235,0.131]");
        if(nat[1]=='c' && fresh)meta["sk"]=JsonNode.Parse("[0.504,0.305,0.197]");
        if(nat=="yp")meta["sk"]=JsonNode.Parse("[0.489,0.265,0.171]");
    }
    string Cut() => deck ? historic?"sailor":"watch" : flight ? "harness" : vehicle ? "coverall" :
        plates ? operatorKit ? "carrier" : "armour" : issued ? "harness" :
        role=="hq"?"officer" : role=="crw"?"battery" : historic?"marching":"webbing";
    (string,float,int) Scheme() {
        (string,float,int) Plain(string v,int w) => ($"{v} {v} {v} {v}",0f,w);
        if(deck) return (nat,role) switch {
            (_,"noff")=>Plain("263347",0x3a465a),
            ("wi" or "xi",_)=>Plain("29374b",0x384b68),
            ("wr" or "xr",_)=>Plain("222b38",0x415775),
            ("wa",_)=>Plain("31384a",0x414f68),
            ("xb",_)=>Plain("273349",0x405877),
            ("xf",_)=>Plain("253247",0x364d6d),
            ("xd",_)=>Plain("303647",0x46576a),
            ("xc",_)=>Plain("455364",0x35495c),
            ("va",_)=>Plain("617b92",0x947442),
            ("vb",_)=>Plain("556c80",0x706446),
            ("vf",_)=>Plain("485d72",0x966839),
            ("vn",_)=>Plain("4a5965",0x725d3c),
            ("vr" or "vc" or "zi",_)=>Plain("414f5d",0x9d713a),
            ("ua",_)=>Plain("34465a",0x4a5a66),
            ("ub",_)=>Plain("415568",0x353e4a),
            ("uf",_)=>Plain("2b3b53",0x495466),
            ("ur" or "uc" or "uq" or "yk" or "yp",_)=>Plain("394a5c",0x364555),
            ("xu",_)=>Plain("73879c",0x83765b),
            ("xj",_)=>Plain("ccc8b6",0x847653),
            _=>Plain("293244",0x3e4658)
        };
        if(flight||vehicle) {
            if(vehicle) return nat[1] switch {
                'r' or 'i' or 'q' or 'k'=>Plain("363b32",0x4d5140),
                'c'=>Plain("485637",0x48503c),
                _=>Plain("595d45",0x525642)
            };
            if(historic)return nat switch {
                "xf"=>Plain("475365",0x927757), "xi"=>Plain("665e48",0x7d6647),
                "xc"=>Plain("626248",0x8a8062), _=>Plain("604939",0x816546)
            };
            return nat[1] switch {
                'r' or 'i' or 'q' or 'k'=>Plain("42566b",0x5d635b),
                _=>Plain("5c6651",0x494e3c)
            };
        }
        return nat switch {
            "vf" when guard=>("302c22 4e5732 826046 a79465",-.002f,0x71684b),
            "vf"=>Plain("666648",0x60543b), "zf"=>Plain("565d3e",0x565837),
            "uf"=>("24231f 485332 7b573e 9d946e",.0001f,0x515638),
            "zi" or "uq" when guard=>("35352a 5c6340 846344 ada375",.0001f,0x545939),
            "zi"=>Plain("777451",0x565d39), "uq"=>Plain("9a8961",0x646341),
            "ua" when role=="mar"=>("211f18 464c2a 58422b 868463",.007f,0x855e3c),
            "ua" when role=="ran"=>("393d29 54583c 877650 b3ac86",.0001f,0x646246),
            "ua"=>("4d554c 717967 919681 b0af95",.006f,0x6b725d),
            "ub"=>("22201c 3e512f 6d4b35 968558",.0001f,0x636547),
            "ur"=>("202822 455239 655439 88835c",-.003f,0x595b3c),
            "uc"=>("28352f 505e43 838569 acaa89",.008f,0x556047),
            "ya" when role=="mar"=>("211f17 434c29 5b432b 8e845b",.007f,0x85613e),
            "ya"=>("343524 5e6341 867452 b7b187",.0001f,role=="ran"?0x726243:0x7a714e),
            "yb"=>("2f3021 565936 7b6a48 b1a277",.0001f,0x7b724d),
            "yr"=>("18221a 34432a 505935 7d774d",.005f,0x445033),
            "yc"=>("252921 4d5342 6d7057 a8a287",.006f,0x595c43),
            "yk"=>("41402b 676041 8c845f b6ac86",.011f,0x58573a),
            "yp"=>("55402a 886948 a58966 d4ba91",.009f,0x806343),
            "wb" or "wu"=>Plain("726447",0x96825c),
            "wf"=>Plain("778898",0x634535),"xf"=>Plain("72664a",0x5d4131),
            "wd" or "xd"=>Plain("51574b",0x39342b),
            "wr" or "xr" or "xj"=>Plain("746c4c",0x624835),
            "wi" or "xi"=>Plain("565d4f",0x494733),"wa"=>Plain("65717a",0x593d2e),
            "xb"=>Plain("705e42",0x8c7d56),"xu"=>Plain("74704d",0x8b845a),
            "xc"=>Plain("667384",0x55503d),
            "vr" or "zr"=>Plain("877850",0x726943),
            "vc" or "zc" or "vn"=>Plain("5f6741",0x6e7044),
            "va" or "za"=>Plain("565738",0x555839),
            _=>Plain("585a3f",0x585b42)
        };
    }
    void FitBase(){
        if(helmet && lod<4) m.Drop(i=>{
            if(m.Bone(i)!=4)return false;
            int k=m.M[4*i+3];
            if(k!=255)return k<32;
            float u=m.U[2*i]/65535f;
            var v=m.P[i];
            return u>.805f || (u>.80f && (v.Y>1.6f||MathF.Abs(v.X)>.086f));
        });
        for(int i=0;i<m.P.Count;i++){
            int mat=m.M[4*i+3]; byte j=m.Bone(i); var v=m.P[i];
            bool boot=j is 15 or 18;
            bool hand=j is 8 or 12;
            float u=m.U[2*i]/65535f, t=m.U[2*i+1]/65535f;
            bool ankle=(j is 14 or 17) && v.Y<.266f && !deck;
            // 旧美式裤腿在靴口上方突然外鼓，按胫骨中心线渐收，保留膝窝及靴口褶皱。
            if(!historic && (issued || nat[1]!='c') && !deck && (j is 14 or 17 or 13 or 16) && v.Y is >.218f and <.50f){
                float k=Math.Clamp((v.Y-.218f)*23,0,1)*Math.Clamp((.50f-v.Y)*7,0,1);
                float x=MathF.CopySign(.207f-.135f*v.Y,v.X);
                m.P[i]=new(x+(v.X-x)*(1-.23f*k),v.Y,.019f+(v.Z-.019f)*(1-.20f*k));
            }
            if(!fresh) continue;
            // 衣料材质码独立于 UV，避免臂章、枪套、氧气面罩、手指和脸被染成迷彩。
            bool face=u is >.515f and <.808f && t is >.30f and <.58f && v.Y>1.337f;
            bool cloth=mat==255 && !boot && !hand && !face && j!=4 && v.Y>.118f && v.Y<1.444f && !ankle;
            bool head=j==4 && v.Y>1.586f && helmet;
            if(lod<5 && cloth)m.M[4*i+3]=(byte)(deck && v.Y<.990f?224:228);
            if(ankle && mat==255 && lod<5)m.M[4*i+3]=(byte)(modern && nat[1] is 'a' or 'b' or 'k' ? 218 : 221);
            if(boot && mat==2 && modern && nat[1] is 'a' or 'b' or 'k') Tint(i,0x766447);
            if(issued && j is 1 or 2 && mat==0 && MathF.Abs(v.X)>.048f && v.Y is >1.18f and <1.24f)
                Tint(i,edge);
            if(!historic && lod<4 && j==4 && !helmet && mat is 0 or 3 && v.Y>1.61f && flight && v.Z<.161f)
                Tint(i,Tone(fabric,1.38f));
            if(hand && (plates || (flight && historic)) && mat==4){m.M[4*i+3]=2; Tint(i,edge);}
            if(lod>=4 && (cloth||head))Tint(i,head?shell:fabric);
            if(mat==255 && u is >.5f and <.702f && t is >=.596f and <.75f && v.Y is >.74f and <.975f && MathF.Abs(v.X)<.265f) {
                float q=Math.Clamp((.977f-v.Y)*5.25f,0,1);
                m.P[i]=new Vector3(v.X*(1-.136f*q),v.Y+.080f*q,v.Z*(1-.074f*q));
            }
        }
    }
    void Tint(int i,int color){
        for(int a=0;a<3;a++)m.C[i*4+a]=(byte)(color>>(16-8*a));
    }
    public void Fit(MeshTier t){
        m=new Kit(t);
        lod=Array.IndexOf(new[]{"k1","k0","l0","l1","l2","l3"},t.Name);
        FitBase();
        if(lod<4) {
            if(helmet) Helmet();
            if(deck) Navy();
            else if(flight || vehicle) Crew();
            else if(issued) Infantry();
            else Legacy();
        }
        if(lod==4 && (plates || deck && !historic)) {
            Box(0,1190,170,252,261,49,web);
            Box(0,1180,-109,238,279,60,web);
        }
        m.Finish();
    }
}
