using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 古怪的开局：没有风、海图极小极大、伸手不见五指、八方全是母舰、几千年混在一起、没有炮没有人的船、开场就沉了的船。不出错、不出 NaN、账都平
public static partial class SeaAirTest
{
    // 冷战的每一张图，四国两两配对各打一刻钟：不出错、不出坏数、账都平、同队的从不互相锁定
    static void MapsT()
    {
        int games = 0, bad = 0, planes = 0, msl = 0, own = 0, early = 0; string why = null; foreach (string era in new[] { "c6", "c8" }) foreach (var m in SeaDb.Get.Maps.Where(q => q.Eras.Contains(era) && (_arg == "" || q.Key == _arg))) for (uint k = 1; k <= (_loud ? 2 : 1); k++)
        {
            SeaParts.Stubs = ""; var nat = SeaDb.Get.Navies.Where(q => q.Era == era).Select(q => q.Nat).ToArray(); int i = (int)(k * 5 + games) % nat.Length, j = (i + 1 + (int)k % Math.Max(1, nat.Length - 1)) % nat.Length; games++; string side = $"{nat[i]}:{era}/1,{nat[j]}:{era}/2,{nat[j]}:{era}/1"; try
            {
                var b = SeaField.Make(side, m.Key, k, false, 60, 0); for (int n = 0; n < 9000 && !b.Over; n++)
                {
                    b.Step(); foreach (var e in b.Events) if (e.T == EvT.MslGo) msl++; b.Events.Clear(); planes = Math.Max(planes, b.Planes.N); if (n % 7 == 0 && why == null && DeckBad(b) is { } q) why = $"{m.Key} {side} 种子{k}：{q}"; if (n % 50 != 0) continue; foreach (ref var c in b.Msls.Span) { if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z)) why ??= $"{m.Name} 导弹坏了"; if (!c.Sam && !c.Fooled && c.Tgt >= 0 && b.TeamOf(b.Ships[c.Tgt]) == b.Fac[c.Fac].Team) own++; }
                    foreach (ref var c in b.Planes.Span) { if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z)) why ??= $"{m.Name} 飞机坏了"; if (c.Ship >= 0 && c.S == PlaneS.Attack && b.TeamOf(b.Ships[c.Ship]) == b.Fac[c.Fac].Team) own++; }
                }
                if (b.Over) early++;
            }
            catch (Exception e) { bad++; why ??= $"{m.Name} {side} {e.Message}{e.StackTrace}"; }
        }
        Say($"冷战 {games} 局（三方两队、最多一刻钟）：出错 {bad}，提前分出胜负 {early}，最多 {planes} 架飞机，放了 {msl} 枚导弹，盯着自己人的 {own}"); Ok(_arg != "" || games >= 20, "冷战的图不够数"); Ok(bad == 0 && why == null, why); Ok(own == 0, "盯着自己人打");
    }
    static void OddT()
    {
        // 船各种各样地“没了”：炮全拆、人全没、断电、沉、降旗、逃走、自沉
        static void Bare(SeaBattle b, SeaShip s) { for (int i = 0; i < s.MN; i++) b.Mounts[s.MO + i].S = MState.Gone; }
        static void Empty(SeaBattle b, SeaShip s) { s.Men.Fit = 0; s.Men.Hurt = 0; }
        static void Dark(SeaBattle b, SeaShip s) { s.W.Power = 0; s.Eye.RadarOn = false; }
        static void State(SeaShip s, SState q) { s.S = q; }
        const string w2 = "xj:w2=xj_sho*1+xj_kag*2,xu:w2=xu_ess*1+xu_fle*2", c8 = "za:c8=za_nim*1+za_tic*1+za_spr*1,zr:c8=zr_kie*1+zr_sov*2", c6 = "va:c6=va_kit*1+va_gea*2,vb:c6=vb_vic*1+vb_dar*2";
        const string deck8 = "xj:w2=xj_sho*2,xu:w2=xu_ess*2,xb:w2=xb_ill*2,va:c6=va_kit*2,vb:c6=vb_ark*2,za:c8=za_nim*2,zr:c8=zr_kie*2,zb:c8=zb_her*2", old = "za:c8=za_nim*1+za_spr*2,ro:rr=ro_5c*6,gb:nap=b74*3,wb:ww=wb_inv*2,vk:em,ay:hm=ay_bat*2";
        var cases = new (string name, string side, float sep, Action<SeaSetup> cfg, Action<SeaBattle> at0, Action<SeaBattle> at60)[]
        {
            ("没有风没有浪，二战", w2, 30000, s => { s.Wind = default; s.SwellH = 0; s.SwellL = 1; }, null, null), ("没有风没有浪，八十年代", c8, 30000, s => { s.Wind = default; s.SwellH = 0; }, null, null), ("大风三十米每秒", c6, 30000, s => { s.Wind = new Vector3(30, 0, 0); s.SwellH = 9; s.SwellL = 220; }, null, null),
            ("半径八百米的海", w2, 900, s => s.R = 800, null, null), ("半径八百米的海，八十年代", c8, 900, s => s.R = 800, null, null), ("半径两百公里的海", c8, 180000, s => s.R = 200000, null, null), ("半径两百公里，二战", w2, 180000, s => s.R = 200000, null, null),
            ("半夜大雾", w2, 20000, s => { s.Hour = 0; s.Vis = 200; s.Sky = Sky.Mist; }, null, null), ("半夜大雾，八十年代", c8, 40000, s => { s.Hour = 0; s.Vis = 200; s.Sky = Sky.Mist; }, null, null), ("能见度给成零", c6, 20000, s => s.Vis = .001f, null, null),
            ("八方全是母舰", deck8, 24000, null, null, null), ("古今混战", old, 12000, null, null, null), ("只有一艘母舰、没有敌人", "za:c8=za_nim*1", 0, null, null, null),
            ("谁都没有炮", w2, 25000, null, b => { foreach (var s in b.Ships) Bare(b, s); }, null), ("谁都没有炮，八十年代", c8, 25000, null, b => { foreach (var s in b.Ships) Bare(b, s); }, null), ("船上一个人也没有", w2, 25000, null, b => { foreach (var s in b.Ships) Empty(b, s); }, null), ("船上一个人也没有，八十年代", c8, 25000, null, b => { foreach (var s in b.Ships) Empty(b, s); }, null), ("全都断了电", c8, 25000, null, b => { foreach (var s in b.Ships) Dark(b, s); }, null),
            ("开场母舰就沉了", w2, 25000, null, b => { foreach (var s in b.Ships) if (s.T.Air.Length > 0) State(s, SState.Sunk); }, null), ("一分钟以后母舰全沉", c8, 25000, null, null, b => { foreach (var s in b.Ships) if (s.T.Air.Length > 2) State(s, SState.Sunk); }), ("一分钟以后护卫全沉", c6, 25000, null, null, b => { foreach (var s in b.Ships) if (s.T.Air.Length < 2) State(s, SState.Sunk); }),
            ("一分钟以后有降旗的、逃走的、自沉的", deck8, 24000, null, null, b => { foreach (var s in b.Ships) State(s, (s.Id % 5) switch { 0 => SState.Struck, 1 => SState.Fled, 2 => SState.Scuttled, 3 => SState.Sinking, _ => s.S }); }),
        };
        foreach (var (name, side, sep, cfg, at0, at60) in cases)
        {
            if (_arg != "" && !name.Contains(_arg)) continue; SeaParts.Stubs = ""; string why = null; int planes = 0, msl = 0, fromAir = 0, lost = 0, steps = 0; try
            {
                var set = SeaSkirmish.Build(SeaField.Opt(side, null, 5, 30, sep)); cfg?.Invoke(set); var b = new SeaBattle(set, true); at0?.Invoke(b); for (int i = 0; i < 3000 && !b.Over; i++)
                {
                    if (i == 600) at60?.Invoke(b); b.Step(); steps++; foreach (var e in b.Events) { if (e.T == EvT.MslGo) { msl++; if (e.A < 0) fromAir++; } if (e.T is EvT.PlaneLost or EvT.Ditch) lost++; if (!float.IsFinite(e.P.X + e.P.Y + e.P.Z)) why ??= $"第 {b.T:0} 秒事件 {e.T} 的位置坏了"; } b.Events.Clear(); planes = Math.Max(planes, b.Planes.N); if (i % 20 != 0) continue; why ??= DeckBad(b);
                    foreach (ref var c in b.Planes.Span) if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z + c.V.X + c.V.Y + c.V.Z + c.Dir + c.Fuel)) why ??= $"第 {b.T:0} 秒 {c.S} 的飞机坏了"; foreach (ref var c in b.Msls.Span) if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z + c.V.X)) why ??= $"第 {b.T:0} 秒的导弹坏了";
                }
            }
            catch (Exception e) { why = e.GetType().Name + " " + e.Message + e.StackTrace; }
            if (name.StartsWith("船上一个人也没有")) Ok(msl == fromAir, $"{name}：没有人的船放了 {msl - fromAir} 枚导弹"); Say($"{name}：{steps / 10} 秒，最多 {planes} 架飞机，{msl} 枚导弹，掉 {lost} 架"); Ok(why == null, name + "：" + why);
        }
    }
}
