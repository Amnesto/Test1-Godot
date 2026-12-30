using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static class FormTest
{
    public static int Run(string[] a)
    {
        var db = GameDb.Get; var ph = PhysDb.Get; string W(short i) => i < 0 ? "-" : ph.Weapons[i].Key; string Me(short i) => i < 0 ? "-" : ph.Melees[i].Key;
        foreach (var k in db.Kind.Values.Where(k => !k.Modern && k.Cls is Cls.Inf or Cls.Cav or Cls.Gen && !k.Modern)) { var p = ph.Of(k); Console.WriteLine($"{k.Id} {k.Label} {k.Cls} n{k.Men} r{k.Ranks} fd{k.Fd} sk{k.Skirm} pil{k.Pil} jn{k.Jn} R{k.Range} rl{k.Reload} acc{k.Acc} a{k.Atk} d{k.Def} m{k.Mor} sp{k.Spd} pk{(k.Pike ? 1 : 0)}{(k.Sar ? 1 : 0)}{(k.Spear ? 1 : 0)}{(k.Lance ? 1 : 0)} wall{k.Wall} fury{k.Fury} st{k.Stake} nosq{k.NoSq} acav{k.Acav} pr{k.Proj} big{k.Big} | {W(p.Weapon)} {W(p.Side)} {Me(p.Melee)} {Me(p.Melee2)} A{p.SkA:0.00} D{p.SkD:0.00} pa{p.PaK:0.00} rk{p.ReloadK:0.00} body {ph.Bodies[p.Body].Key} sh {ph.Bodies[p.Body].Shield?.Key}"); }
        return 0;
    }
}
