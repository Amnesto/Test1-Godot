using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Era.Bench;

// 把网页版的兵种包（JSON 里套 base64）转成二进制，省掉三分之一体积，读起来也不用解码
//   .unit = "UNT1" + 四段：参数 JSON、网格、颜色贴图 webp、法线贴图 webp（每段前面四字节长度，没有就是 0）
//   .anim = "ANM1" + 两段：动作表 JSON、骨骼矩阵（半精度浮点）
public static class Pack
{
    static void Seg(BinaryWriter w, ReadOnlySpan<byte> b) { w.Write(b.Length); w.Write(b); }

    static byte[] B64(JsonElement e) => e.ValueKind == JsonValueKind.String && e.GetString().Length > 0 ? e.GetBytesFromBase64() : [];

    public static int Run(string web, string data)
    {
        var units = Path.Combine(web, "units"); var assets = Path.Combine(web, "assets");
        var ou = Directory.CreateDirectory(Path.Combine(data, "units")).FullName; var oa = Directory.CreateDirectory(Path.Combine(data, "anim")).FullName;
        var err = new ConcurrentBag<string>(); long nIn = 0, nOut = 0; int n = 0;
        var files = Directory.GetFiles(units, "*.json");
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 6 }, f =>
        {
            try
            {
                using var d = JsonDocument.Parse(File.ReadAllBytes(f)); var r = d.RootElement;
                int sn = r.GetArrayLength(); if (sn is not (2 or 4)) throw new Exception("段数 " + sn); // 火炮没有贴图，只有前两段
                var to = Path.Combine(ou, Path.GetFileNameWithoutExtension(f) + ".unit");
                using (var w = new BinaryWriter(File.Create(to)))
                {
                    w.Write(Encoding.ASCII.GetBytes("UNT1")); Seg(w, Encoding.UTF8.GetBytes(r[0].GetRawText())); for (int i = 1; i < 4; i++) Seg(w, i < sn ? B64(r[i]) : []);
                }
                System.Threading.Interlocked.Add(ref nIn, new FileInfo(f).Length); System.Threading.Interlocked.Add(ref nOut, new FileInfo(to).Length); System.Threading.Interlocked.Increment(ref n);
            }
            catch (Exception e) { err.Add(Path.GetFileName(f) + ": " + e.Message); }
        });
        Console.WriteLine($"units {n}/{files.Length}  {nIn / 1e6:F0} MB -> {nOut / 1e6:F0} MB");
        n = 0; nOut = 0;
        foreach (var f in Directory.GetFiles(assets, "anim*.b64.json"))
        {
            var k = Path.GetFileName(f)[..^".b64.json".Length]; var meta = Path.Combine(assets, k + ".json");
            if (!File.Exists(meta)) { err.Add(k + ": 没有动作表"); continue; }
            using var d = JsonDocument.Parse(File.ReadAllBytes(f)); var to = Path.Combine(oa, k + ".anim");
            using (var w = new BinaryWriter(File.Create(to))) { w.Write(Encoding.ASCII.GetBytes("ANM1")); Seg(w, File.ReadAllBytes(meta)); Seg(w, d.RootElement[0].GetBytesFromBase64()); }
            n++; nOut += new FileInfo(to).Length;
        }
        Console.WriteLine($"anims {n}  {nOut / 1e6:F0} MB");
        foreach (var e in err.Take(20)) Console.WriteLine("ERR " + e);
        return err.IsEmpty ? 0 : 1;
    }
}
