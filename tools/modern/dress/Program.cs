using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;

var sources = Directory.GetFiles(Path.Combine(args[0],"units"), "*.u")
    .Select(Path.GetFileNameWithoutExtension).ToDictionary(s => s);
foreach (string nat in "vf zf zi uf uq ua ub ur uc ya yb yr yc yk yp".Split()) {
    bool east = nat[1] is 'r' or 'c' or 'i' or 'q' or 'p' or 'k';
    string suit = east ? "zr" : "za";
    foreach (string role in "rif hq crw tnk plt jet".Split()) {
        string src = role switch {
            "rif" or "hq" or "crw" => "za_crw",
            "tnk" when nat[1] is 'f' or 'b' => "zb_tnk",
            "tnk" when nat[1] == 'c' => "zc_tnk",
            "plt" => "za_plt",
            _ => suit+"_"+role
        };
        sources[nat+"_"+role]=src;
    }
    if(nat[1]=='f') sources[nat+"_par"]="za_crw";
    if(nat is "zi" or "uq") sources[nat+"_grd"]="za_crw";
}
foreach(string k in "ya_ran ya_mar ua_ran ua_mar".Split()) sources[k]="za_crw";
foreach(string nat in "va vb vf vr vc zi ua ub uf ur uc uq yk yp".Split())
    sources[nat+"_tar"]="xu_tar";
sources["va_noff"]=sources["ua_noff"]="ww_noff";
sources["xf_plt"]="xb_plt";
sources["xi_plt"]="xj_plt";
sources["xc_plt"]="xu_plt";
foreach (string n in "wi wr wa xb xf xd xi xr xc vn".Split())
    sources[n+"_tar"]=n switch {
        "xf"=>"wf_tar","wr" or "wa" or "xr" or "xd"=>"wd_tar",
        "vn"=>"xu_tar",_=>"wb_tar"
    };
if (sources.Count!=294) throw new InvalidDataException("服装清单 " + sources.Count);
var jobs = args.Length>1 ? args.Skip(1).Distinct() : sources.Keys;
Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=5}, key => {
    string src=sources[key];
    byte[] Read(string dir) => File.ReadAllBytes(Path.Combine(args[0],dir,src+".u"));
    var raw=Read("units");
    var h=JsonNode.Parse(raw.AsSpan(8,BitConverter.ToInt32(raw,4)));
    var u=UnitFile.Read(raw);
    UnitFile.Read(Read("fine"),u);
    var dress = new Model(key,h);
    foreach(var t in u.Tiers.Values) dress.Fit(t);
    if (u.Tiers.Count!=6 || u.Set!="wwi" || u.Bones!=22) throw new Exception(key);
    string dest=Path.Combine(Path.GetDirectoryName(args[0]),"..","tmp");
    Directory.CreateDirectory(dest);
    foreach(string dir in new[]{"units","fine"}) {
        var segs=new List<(string,byte[])>();
        foreach(var (k,t) in u.Tiers.Where(a=>(dir=="fine")==(a.Key=="k1"))) {
            if(t.I.Any(i=>i<0||i>=t.Verts)||t.J.Any(j=>j>=u.Bones)) throw new Exception(key+" "+k);
            segs.Add((k,MeshCodec.Encode(t,6)));
        }
        if(dir=="units") { segs.Add(("c",u.Color)); segs.Add(("n",u.Normal)); }
        string temp=Path.Combine(dest,key+".u");
        UnitFile.Write(temp,JsonSerializer.SerializeToUtf8Bytes(h),segs);
        File.Move(temp,Path.Combine("data",dir,key+".u"),true);
    }
    Console.WriteLine(key+" "+string.Join(" ", u.Tiers.Select(x=>x.Key+"="+x.Value.Tris)));
});
