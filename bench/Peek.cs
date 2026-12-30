using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Io;

namespace Era.Bench;

// 看一个数据包里有什么：JSON 的结构（每个数组只看第一项）和各数据块大小
static class Peek
{
    public static int Run(string f, int depth, string path)
    {
        JsonElement e; if (f.EndsWith(".json")) e = JsonDocument.Parse(File.ReadAllBytes(f)).RootElement; else { var p = Pak.Read(File.ReadAllBytes(f)); e = p.Json; Console.WriteLine("块: " + string.Join(" ", p.Names)); }
        if (path != null) foreach (var s in path.Split('/')) e = int.TryParse(s, out int i) && e.ValueKind == JsonValueKind.Array ? e[i] : e.GetProperty(s);
        Show(e, 0, depth); return 0;
    }
    static void Show(JsonElement e, int d, int max)
    {
        var pad = new string(' ', d * 2);
        if (e.ValueKind == JsonValueKind.Object) { if (d >= max) { Console.WriteLine(pad + Cut(e.GetRawText())); return; } int n = 0; foreach (var p in e.EnumerateObject()) { if (n++ > 60) { Console.WriteLine(pad + "…共 " + e.EnumerateObject().Count()); break; } if (p.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array && d + 1 < max) { Console.WriteLine($"{pad}{p.Name}{(p.Value.ValueKind == JsonValueKind.Array ? "[" + p.Value.GetArrayLength() + "]" : "")}:"); Show(p.Value, d + 1, max); } else Console.WriteLine($"{pad}{p.Name}: {(p.Value.ValueKind == JsonValueKind.Array ? "[" + p.Value.GetArrayLength() + "] " : "")}{Cut(p.Value.GetRawText())}"); } }
        else if (e.ValueKind == JsonValueKind.Array) { if (e.GetArrayLength() > 0) Show(e[0], d + 1, max); }
        else Console.WriteLine(pad + Cut(e.GetRawText()));
    }
    static string Cut(string s) => s.Length > 170 ? s[..170] + "…" : s;
}
