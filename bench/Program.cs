using System;
using Era.Bench;

string A(int i, string d = null) => args.Length > i ? args[i] : d;
if (args.Length == 0) { Console.WriteLine("用法：pack <网页版的 game 目录> <data 目录>\n      units <导出目录> <网页版的 game 目录> <data 目录> [压缩级别 0-11] [只处理这个前缀]\n      land <导出目录> <data 目录> [压缩级别] [地图编号]\n      proc <导出目录> <data 目录> [压缩级别]\n      peek <文件> [深度] [路径]\n      landtest <data 目录>"); return 1; }
return args[0] switch
{
    "pack" => Pack.Run(args[1], args[2]),
    "bakestat" => Baked.Stat(args[1]),
    "units" => UnitPack.Run(args[1], args[2], args[3], int.Parse(A(4, "9")), A(5)),
    "land" => LandPack.Run(args[1], args[2], int.Parse(A(3, "9")), A(4)),
    "proc" => ProcPack.Run(args[1], args[2], int.Parse(A(3, "9"))),
    "peek" => Peek.Run(args[1], int.Parse(A(2, "2")), A(3)),
    "landtest" => LandTest.Run(A(1) ?? Era.Sim.Paths.Data),
    _ => Other(args)
};
// 其余命令按类名找：Era.Bench.<名字>.Run(string[])，不分大小写
static int Other(string[] a)
{
    foreach (var t in typeof(Pack).Assembly.GetTypes()) if (t.Namespace == "Era.Bench" && string.Equals(t.Name, a[0], StringComparison.OrdinalIgnoreCase) && t.GetMethod("Run", [typeof(string[])]) is { IsStatic: true } m) return m.Invoke(null, [a[1..]]) is int r ? r : 0;
    Console.WriteLine("没有这个命令：" + a[0]); return 1;
}
