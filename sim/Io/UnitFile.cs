using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Era.Io;

// 兵种包：参数 + 几档网格 + 两张贴图（webp）。最精细那档单独放一个文件，没有也能玩
public sealed class UnitFile
{
    public string K, Set; public bool Cav, Big, Gun; public float View; public int Bones, Rod; public float[] Skin; public JsonElement Meta;
    public readonly Dictionary<string, MeshTier> Tiers = []; public byte[] Color, Normal; public int Size; public float[] Plate;

    public static void Write(string f, byte[] json, IReadOnlyList<(string name, byte[] data)> segs)
    {
        using var w = new BinaryWriter(File.Create(f)); w.Write(Encoding.ASCII.GetBytes("ERU1")); w.Write(json.Length); w.Write(json); w.Write(segs.Count);
        foreach (var (n, d) in segs) { w.Write(n); w.Write(d.Length); w.Write(d); }
    }

    public static UnitFile Read(byte[] b, UnitFile into = null)
    {
        using var r = new BinaryReader(new MemoryStream(b)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERU1") throw new Exception("不是兵种包");
        var h = JsonDocument.Parse(r.ReadBytes(r.ReadInt32())).RootElement; var u = into ?? new UnitFile();
        if (into == null)
        {
            u.K = h.GetProperty("k").GetString(); u.Set = h.GetProperty("set").GetString(); u.Cav = h.GetProperty("cav").GetInt32() == 1; u.Big = h.GetProperty("big").GetInt32() == 1; u.Gun = h.GetProperty("gun").GetInt32() == 1; u.View = h.GetProperty("view").GetSingle();
            u.Meta = h.GetProperty("meta"); u.Bones = u.Meta.GetProperty("bones").GetInt32(); u.Rod = u.Meta.TryGetProperty("rod", out var q) ? q.GetInt32() : 0; u.Skin = u.Meta.TryGetProperty("sk", out q) ? Arr(q) : null; u.Size = h.TryGetProperty("size", out q) ? q[0].GetInt32() : 0; u.Plate = h.TryGetProperty("pl", out q) && q.ValueKind == JsonValueKind.Array ? Arr(q) : null;
        }
        int n = r.ReadInt32(); for (int i = 0; i < n; i++) { var name = r.ReadString(); var d = r.ReadBytes(r.ReadInt32()); if (name == "c") u.Color = d; else if (name == "n") u.Normal = d; else u.Tiers[name] = MeshCodec.Decode(d, name); }
        return u;
    }
    public static float[] Arr(JsonElement e) { var o = new float[e.GetArrayLength()]; for (int i = 0; i < o.Length; i++) o[i] = e[i].GetSingle(); return o; }
}
