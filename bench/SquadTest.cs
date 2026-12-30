using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 近现代步兵小队的测试。squadtest info 列出兵种和武器
public static class SquadTest
{
    public static int Run(string[] a)
    {
        string w = a.Length > 0 ? a[0] : ""; return w switch { "info" => Info(), _ => 1 };
    }
    static int Info()
    {
        var db = GameDb.Get; var ph = PhysDb.Get; foreach (var k in db.Kinds.Where(k => k.Modern && k.Cls is Cls.Inf or Cls.Gen && k.Modern))
        {
            var p = ph.Of(k); Console.WriteLine($"{k.Id,-10} {k.Label} n{k.Men} ￥{k.Cost} 士气{k.Mor} acc{k.Acc} r{k.Range} gr{k.Gr} rg{k.Rg} fst{k.Fst} {(k.Sto ? "sto " : "")}{(k.Snp ? "snp " : "")}{(k.FoeV ? "foeV " : "")}{(k.Aam ? "aam " : "")}{(k.Hill ? "hill " : "")}run{k.RunK} msl{k.Msl} | {string.Join(' ', k.Arms)} | PaK{p.PaK} SaK{p.SaK} {k.Nat} hg={ph.Grenade(k.Nat)?.Key} vt={ph.AtGrenade(k.Nat)?.Key} rg={ph.RifleGrenade(k.Nat)?.Key} fst={ph.Tube(k.Nat)?.Key} mel={p.Melee}");
        }
        foreach (var x in ph.Weapons.Where(x => x != null && (db.Arm.ContainsKey(x.Key.Split('.')[0]) || x.Key.StartsWith("hg_") || x.Key.StartsWith("rg_") || x.Key.StartsWith("vt_") || x.Key.StartsWith("fst_") || x.Key == "pzf"))) { db.Arm.TryGetValue(x.Key.Split('.')[0], out var A); Console.WriteLine($"{x.Key,-14} {x.Name} t={A?.T} R{x.Range} cyc{x.Cycle:0.##} rl{x.Reload:0.#} mag{x.MagN} per{x.Per} nb{A?.Nb} sp{A?.Sp} wf{x.WalkF} Pa{x.Pa:0.###} Sa{x.Sa * 1000:0.#} Sm{x.Sm * 1000:0.#} v{x.Ammo.V0} fuze{x.Ammo.Fuze} guide{x.Ammo.Guide} hi{x.High} jam{A?.Jam} my{x.MuzzleY} tnt{ph.Tnt(x.Ammo):0.###} sup{x.Ammo.Sup}"); }
        return 0;
    }
}
