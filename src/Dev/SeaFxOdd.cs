using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 怪输入自检：dev=SeaFxView test=1 only=怪输入。每个年代把各国能选的船型各摆一条（没有炮的、没有桅的、没有上层建筑的、潜艇、筏子都在里头），换着风、海图、时刻，
// 往每条船上发一遍全部海战事件，再掺上编号越界、方向为零、数值极大极小的坏事件。画面和声音都不许抛错，烟、沫、灯的位置不许算出非数
public sealed partial class SeaFxView
{
    IEnumerable<bool> Odd()
    {
        var db = SeaDb.Get; float fxm = 0; int types = 0, sent = 0, fight = 0; var w = System.Diagnostics.Stopwatch.StartNew(); float[] wind = [0, 6, 25, 50], hour = [12, 0, 6, 19];
        foreach (var g in db.Navies.GroupBy(n => n.Era))
        {
            var sides = g.Where(n => db.ShipsOf(n.Nat, n.Era).Any()).Take(8).Select(n => (n, T: db.ShipsOf(n.Nat, n.Era).Select(t => t.Key).ToArray())).ToArray(); if (sides.Length == 0) continue; if (sides.Length == 1) sides = [sides[0], sides[0]];
            var o = Opt(string.Join(',', sides.Select(s => $"{s.n.Nat}:{s.n.Era}={string.Join('+', s.T)}")), (uint)(7 + fight), 700); o.Map = db.Maps[fight % db.Maps.Length]; o.WindKt = wind[fight % 4]; o.Hour = hour[fight / 2 % 4]; _why = null; S = Open(o, 0); Ear1(); string bad = null; int n = S.Ships.Length; types += sides.Sum(s => s.T.Length); long w1 = w.ElapsedMilliseconds; w.Restart();
            for (int i = 0; i < n && bad == null; i++)
            {
                var q = S.Ships[i]; var c = S.At[i].Origin; var fwd = S.At[i].Basis.Z; Look(c, 120); void Say(EvT t, int b = 0, int cc = 0, float f = 1, float gg = 0, Vector3? at = null) { Put(t, at ?? c + new Vector3(0, 3, 0), fwd * 200, i, b, cc, f, gg); sent++; }
                int f0 = i; Action<SeaStage> hurt = s => { foreach (var x in new[] { s.A, s.B }) { ref var b = ref x.S[f0]; b.Fire = (f0 % 3) * .5f; b.Smoking = f0 % 2 == 0; b.S = (f0 % 5) switch { 0 => SState.Sinking, 1 => SState.Scuttled, 2 => SState.Struck, 3 => SState.Prize, _ => SState.Ok }; b.Sink = f0 % 5 < 2 ? .4f : 0; for (int k = 0; k < q.H.Comps.Length; k++) x.C[q.CO + k].Fire = (f0 % 3) * .5f; } }; _poke = hurt;
                Say(EvT.Broadside, 1, -1, 9); Say(EvT.Broadside, -1, -1, 0); for (int m = 0; m < q.H.Mounts.Length; m += 1 + q.H.Mounts.Length / 6) { int gun = q.H.Mounts[m].Gun, am = gun >= 0 ? S.Db.Guns[gun].Shells[0] : -1; Say(EvT.Gun, m, am, 1); Say(EvT.Ciws, m, am, 30, 900); Say(EvT.MountOut, m, (int)MState.Gone, 5000); Say(EvT.MountOut, m, 0, 0); }
                for (int m = 0; m <= q.H.Masts.Length; m++) Say(EvT.MastFall, m); for (int p = 0; p < q.H.Parts.Length; p += 1 + q.H.Parts.Length / 5) Say(EvT.ShipHurt, p, 2); for (var t = EvT.Broadside; t < EvT.SeaEnd; t++) if (t is not (EvT.Over)) { Say(t, i, 0, 5, 5); if (i % 4 == 0) { Say(t, -1, -1, 0, 0, Vector3.Zero); Say(t, 99999, 99999, 1e7f, 1e4f); Put(t, new Vector3(4e5f, -900, -4e5f), default, -1, -1, 99999, -5, -5); Put(t, c, default, 99999, 7, 1, .001f, 200); } }
                Inject(); for (int k = 0; k < 4; k++) { Step(k == 3 ? .5f : 1 / 60f); fxm = Math.Max(fxm, Fx.Ms); } _poke = null; bad = Fx.Smoke.Broken() ?? (_why != null ? "抛错" : null); if (bad != null) Ok(false, $"{g.Key} {q.T.Key} {q.T.Name}：{bad}"); yield return true;
            }
            for (int k = 0; k < 40; k++) { Look(S.At[k % n].Origin, 300); Step(.1f); if (k % 4 == 0) yield return true; } bad = Fx.Smoke.Broken(); Ok(bad == null, $"{g.Key} 收尾：{bad}"); S.Close(); S = null; fight++; GD.Print($"   {g.Key}：{sides.Length} 国 {n} 条船，{o.Map.Name}，风 {o.WindKt} 节，开场 {w1} ms，挨打 {w.ElapsedMilliseconds} ms"); w.Restart(); yield return true;
        }
        GD.Print($"   {fight} 场，{types} 种船各挨一遍，发了 {sent} 件事（含越界的）；一帧里挨一百多件，特效最多花 {fxm:F1} ms"); Ok(fxm < 60, $"一帧里特效花了 {fxm:F0} ms");
    }
}
