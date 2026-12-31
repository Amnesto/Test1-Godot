using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Era.Sim;
using Era.Sim.Sea;
using Contact = Era.Sim.Sea.Contact;

namespace Era.Bench;

// 飞机、防空、导弹自检：seaairtest [哪几组…]。数和规格（rules_ww.md 13、rules_cold.md 16）、公开资料对
public static partial class SeaAirTest
{
    static int _n, _bad, _min; static bool _loud; static string _arg = ""; static float _sep, _who, _from, _to;
    static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("    不对：" + what); } else if (_loud) Console.WriteLine("    对：" + what); }
    static void Say(string s) => Console.WriteLine("    " + s);
    static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static int Run(string[] a)
    {
        _loud = a.Contains("all"); if (a.Contains("list")) { List0(); return 0; }
        _arg = SeaField.Arg(a, "kind", ""); _sep = SeaField.Num(a, "sep", 60000); _min = (int)SeaField.Num(a, "min", 15); (string, Action)[] all = [("fall", FallT), ("bomb", BombT), ("torp", TorpT), ("flak", FlakT), ("dog", DogT), ("land", LandT), ("ciws", CiwsT), ("dec", DecT), ("sam", SamT), ("spec", SpecT), ("sat", SatT), ("chan", ChanT), ("dud", DudT), ("end", EndT), ("rule", RuleT), ("heli", HeliT), ("cmd", CmdT), ("wing", WingT), ("surface", SurfaceT), ("burn", BurnT), ("carrier", CarrierT), ("isle", IsleT), ("odd", OddT), ("maps", MapsT), ("many", ManyT), ("same", SameT), ("cost", CostT)]; _who = SeaField.Num(a, "who", 0); _from = SeaField.Num(a, "from", 0); _to = SeaField.Num(a, "to", 60); if (a.Contains("msls")) { MslList(); return 0; } if (a.Contains("probe")) { Probe(); return _bad; } if (a.Contains("bvr")) { Bvr(); return _bad; } if (a.Contains("bias")) { Bias(); return _bad; } if (a.Contains("plan")) { Plan0(); return _bad; } if (a.Contains("deck")) { DeckLog(); return _bad; } var pick = a.Where(q => !q.Contains((char)61) && q != "all").ToArray();
        foreach (var (k, f) in all) { if (pick.Length > 0 && !pick.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); try { f(); } catch (Exception e) { _bad++; Console.WriteLine("    出错：" + e); } finally { SeaParts.Stubs = ""; SeaDb.Drop(); } Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    // 资料一览：哪些船有飞机、导弹、近防，哪些炮打得了飞机
    static void List0()
    {
        var db = SeaDb.Get; string St(Store q) => $"{q.Key}×{q.Mounts}座/{q.Rounds}枚/齐{q.Salvo}/道{q.Channels}";
        foreach (var t in db.Ships) if (t.Air.Length + t.Sam.Length + t.Ssm.Length + t.Ciw.Length > 0 || t.Mounts.Any(m => (db.Gun[m.Gun].Roles & Role.Air) != 0)) { var h = SeaParts.Make().Hulls.Of(t); Console.WriteLine($"{t.Key} {t.Name} [{string.Join(',', t.Eras)}|{string.Join(',', t.Nats)}] {t.L:0}米 {(h.Real ? "真" : "盒")}{(h.Fly != null ? "甲板" : "")} 机[{string.Join(' ', t.Air.Select(g => $"{g.Plane}*{g.N}r{g.Role}"))}] 舰[{string.Join(' ', t.Ssm.Select(St))}] 空[{string.Join(' ', t.Sam.Select(St))}] 近[{string.Join(' ', t.Ciw.Select(St))}] 箔{t.Chaff} ecm{t.Ecm} 高炮[{string.Join(' ', t.Mounts.Where(m => (db.Gun[m.Gun].Roles & Role.Air) != 0).Select(m => $"{m.Gun}×{m.N}×{m.At.Length * (m.Mirror ? 2 : 1)}"))}] 感[{string.Join(' ', t.Sensors)}]"); }
        foreach (var g in db.Guns) if ((g.Roles & (Role.Air | Role.Msl)) != 0) Console.WriteLine($"炮 {g.Key} {g.Name} {g.Cal}mm Rl{g.Reload} rpm{g.Rpm} 连{g.Burst} 发{g.Rounds} 散{g.Disp} v0散{g.V0Err} 转{g.Turn} 仰{g.ElMax:0.00} 弹[{string.Join(' ', g.Shells.Select(i => { var q = db.AmmoOf(i); return $"{q.Key}:{db.ShellOf(i)}:{q.V0}m/s:{q.M}kg:TNT{(q.Burst < 0 ? 0 : db.BurstOf(q.Burst).W)}:引{q.Fuze}"; }))}]");
    }
}
