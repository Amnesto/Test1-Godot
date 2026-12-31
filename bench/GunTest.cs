using System;
using System.Globalization;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 炮兵、马队、战象、战车的测试。guntest [名字…]；不写就全跑
//   guntest kinds      每个炮、象、车兵种的数据
public static partial class GunTest
{
    static int _bad;
    static void Check(bool ok, string text)
    {
        if (!ok) _bad++;
        Console.WriteLine((ok ? "  OK " : "FAIL ") + text);
    }
    static string N(float v, string f = "0.##") => float.IsFinite(v) ? v.ToString(f, CultureInfo.InvariantCulture) : "—"; static string P(float v) => float.IsFinite(v) ? (v * 100).ToString("0", CultureInfo.InvariantCulture) : "—";
    public static int Run(string[] a)
    {
        _bad = 0;
        foreach (var name in a.Length == 0 ? new[] { "gun", "mg", "move", "big", "same" } : a)
            switch (name)
            {
                case "kinds": Kinds(); break;
                case "gun": GunCases(); break;
                case "mg": MgCases(); break;
                case "move": MoveCases(); break;
                case "big": BigCases(); break;
                case "same": SameCases(); break;
                default: Check(false, $"未知测试 {name}"); break;
            }
        if (_bad > 0) Console.Error.WriteLine($"guntest 失败 {_bad} 项");
        return _bad == 0 ? 0 : 1;
    }
    static int Kinds()
    {
        var db = GameDb.Get; var ph = PhysDb.Get; string W(short i) => i < 0 ? "-" : ph.Weapons[i].Key; string Me(short i) => i < 0 ? "-" : ph.Melees[i].Key;
        foreach (var k in db.Kind.Values.Where(k => !k.Modern && (k.Cls == Cls.Art || k.Big != BigK.No)).OrderBy(k => k.Cls))
        {
            var p = ph.Of(k); var f = k.Cls == Cls.Art ? ph.GunOf(k) : null; Console.WriteLine($"{k.Id} {k.Label} {string.Join("/", k.Eras)} n{k.Men} R{k.Range} near{k.Near} rl{k.Reload} acc{k.Acc} a{k.Atk} d{k.Def} m{k.Mor} sp{k.Spd} hp{k.Hp} crew{k.CrewAtk} rel{k.Rel} nsh{k.Nsh} jn{k.Jn} mg{k.Mg} lob{k.Lob} can{k.Can} scy{k.Scy} chis{k.Chis} fe{k.Fe} dud{k.Dud} tf{k.Tf} mix{k.Mix} gun={k.GunKey} tow={k.Tow} set={k.Set} | w={W(p.Weapon)} {Me(p.Melee)}/{Me(p.Melee2)} A{p.SkA:0.00} D{p.SkD:0.00} sa{p.SaK:0.00} pa{p.PaK:0.00} rk{p.ReloadK:0.00} body {ph.Bodies[p.Body].Key} | " + (f == null ? "" : $"main={f.Main?.Key} rl={f.Main?.Reload} cyc={f.Main?.Cycle} per={f.Main?.Per} mag={f.Main?.MagN} canR={f.CanR} mgf={f.Mg} rounds={string.Join(",", Enumerable.Range(0, 7).Where(i => f.By[i] != null).Select(i => (Rd)i))} lob={f.Gun?.Lob}"));
        }
        return 0;
    }
}
