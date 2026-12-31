using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Era.Sim.Sea;

// 鼠标指着一条船时说什么，和选中的船能打到哪。都要问子系统，在模拟的间隙里算（SeaHost.Ask），算完把字和数交回主线程
public sealed class SeaInfo { public int Ship; public string Name = "", Sub = ""; public bool Mine, Ally, Foe, Ghost; public readonly List<(string s, Tone t)> L = []; public void Say(string s, Tone t = Tone.Plain) { if (!string.IsNullOrEmpty(s)) L.Add((s, t)); } }
public static class SeaTip
{
    // me 我是第几方（−1 观战），sel 选中的自己船，all 看全图
    public static SeaInfo Of(SeaBattle b, int me, int ship, IReadOnlyList<int> sel, bool all)
    {
        var s = b.Ships[ship]; var o = new SeaInfo { Ship = ship }; int team = me < 0 ? -1 : b.Fac[me].Team; bool ours = me >= 0 && s.Own == me; o.Mine = ours; o.Ally = !ours && me >= 0 && b.TeamOf(s) == team; o.Foe = me >= 0 && !ours && !o.Ally; bool full = all || me < 0 || ours || o.Ally; var f = b.Fac[s.Own]; var nat = SeaShop.NatName(b.Fac[s.Fac].Nation, b.Fac[s.Fac].Era);
        if (!full && !b.Eyed(team, ship)) { Ghost(b, team, s, sel, o); return o; }
        byte known = full ? (byte)3 : b.Of(team, ship).Known; var T = s.T; bool old = SeaShop.Old(T); int g = SeaShop.Guns(T); o.Name = known >= 3 || full ? SeaTxt.Nm(s) : known == 2 ? SeaShop.Title(SeaShop.Of(T), T) : "看不清是什么船";
        o.Sub = SeaTxt.List([(b.Teams > 2 || b.Fac.Length > 2 ? f.Name : nat), known >= 2 ? SeaShop.Name(T) : "", known >= 2 && g > 0 ? $"{g} 门炮" : "", known >= 3 && b.Fac[s.Fac].Flag == ship ? "旗舰" : "", s.Own != s.Fac ? $"原来是{nat}的" : ""], " · ");
        var st = SeaTxt.Status(T, Snap(b, s), (byte)s.Fac, b.Tick); var c = b.Sys.Harm.Condition(s); if (s.S is SState.Ok or SState.Struck or SState.Prize)
        {
            if (full) o.Say(SeaTxt.List([st.s, old && T.Marines > 0 ? $"能打的 {s.Hands} 人" : $"船员 {s.Hands} / {s.Men.All}", $"船况 {SeaTxt.Pct(c.All)}"], " · "), st.t); else o.Say(SeaTxt.List([st.s, c.All > .85f ? "看着完好" : c.All > .6f ? "有些伤" : c.All > .3f ? "伤得不轻" : "快不行了"], " · "), st.t == Tone.Out ? Tone.Out : Tone.Plain);
            int down = 0; foreach (var m in s.Masts) if (m.Down > 0) down++; o.Say(SeaTxt.List([down > 0 ? $"断桅 {down} 根" : "", full && s.F.Flood > s.Mass0 * .04f ? $"进水 {SeaTxt.Pct(s.F.Flood / MathF.Max(1, s.Mass0))}" : "", MathF.Abs(s.F.List) > .09f ? $"倾斜 {MathF.Abs(s.F.List) * 57.3f:0} 度" : "", s.W.Fire > .15f && st.s != "着火" ? "着火" : "", $"{SeaTxt.Kn(s.Way.V)} 节"], " · "));
        }
        else o.Say(st.s, st.t);
        if (!o.Foe || s.S != SState.Ok || sel.Count == 0) { if (ours && !sel.Contains(ship) && s.Fights) o.Say("点一下选中，双击跟着它走", Tone.Good); return o; }
        SeaShip q = null; float d = 1e9f; foreach (int i in sel) { var k = b.Ships[i]; float e = k.To(s); if (k.Fights && e < d) { d = e; q = k; } } if (q == null) return o; o.Say($"离{SeaTxt.Gap(SeaTxt.Nm(q)).TrimEnd()} {SeaTxt.Far(d)}"); Against(b, team, q, s, d, o); return o;
    }
    // 只有标记、没亲眼看见的
    static void Ghost(SeaBattle b, int team, SeaShip s, IReadOnlyList<int> sel, SeaInfo o)
    {
        ref var c = ref b.Of(team, s.Id); o.Ghost = true; o.Name = c.Known >= 3 ? SeaTxt.Nm(s) : c.Known == 2 ? SeaShop.Title(SeaShop.Of(s.T), s.T) : c.Sub ? "水下的动静" : "不明目标"; o.Sub = SeaTxt.Seen(c.By); float age = (b.Tick - c.At) * SeaC.DT; o.Say($"误差 {SeaTxt.Far(MathF.Max(1, c.Err))}{(c.Sub && c.Depth > 0 ? $"，水下大约 {MathF.Round(c.Depth / 5) * 5:0} 米" : "")}"); if (c.V > .3f && c.Known > 0) o.Say($"往{SeaTxt.Rose8(SeaM.ToCompass(c.Dir))}走，{SeaTxt.Kn(c.V)} 节"); if (age > 5) o.Say($"{(age < 90 ? $"{age:0} 秒" : SeaTxt.Mins(age))}前的消息", Tone.Warn);
        // 距离按消息里的位置算，不许拿真位置
        SeaShip q = null; float d = 1e9f; foreach (int i in sel) { var k = b.Ships[i]; float e = SeaM.Dist(k.X, k.Z, c.X, c.Z); if (k.Fights && e < d) { d = e; q = k; } } if (q == null) return; o.Say($"离{SeaTxt.Gap(SeaTxt.Nm(q)).TrimEnd()}大约 {SeaTxt.Far(d)}"); Planes(q, c.Sub, o); if (c.Sub) o.Say("在水下，炮打不着；要靠深水炸弹、鱼雷", Tone.Warn); Msl(b, q, d, c.Sub, o); Torp(b, q, d, o); o.Say("右键：照这个消息去打它");
    }
    static void Planes(SeaShip q, bool under, SeaInfo o) { if (q.T.Air.Length > 0) o.Say(q.Air.Hurt > .95f ? "飞行甲板毁了，飞不了" : q.Air.Hurt >= .55f || q.Dmg.Flight?.Closed == true ? "正在抢修甲板，暂停起降" : under ? "它在水下，要派反潜的飞机" : "右键：派飞机去打它", q.Air.Hurt >= .55f || q.Dmg.Flight?.Closed == true ? Tone.Bad : under ? Tone.Warn : Tone.Good); }
    static void Msl(SeaBattle b, SeaShip q, float d, bool under, SeaInfo o)
    {
        if (q.T.Ssm.Length == 0) return; float r = b.Sys.Air.MslReach(q, out int left), min = 1e9f; foreach (var m in q.T.Ssm) min = MathF.Min(min, b.Db.Msl[m.Key].Min); if (left <= 0) o.Say("反舰导弹打光了", Tone.Bad); else if (q.Plan.Msl == MslP.Hold) o.Say("导弹已下令不发射", Tone.Bad); else if (under) { } else if (d < min) o.Say("太近，导弹来不及开雷达", Tone.Warn); else o.Say(d <= r ? $"导弹够得着，还有 {left} 枚" : $"导弹最远打 {SeaTxt.Far(r)}", d <= r ? Tone.Good : Tone.Warn);
    }
    static void Torp(SeaBattle b, SeaShip q, float d, SeaInfo o) { if (q.T.Torp == null || q.T.Torps <= 0) return; float r = b.Sys.Under.TorpReach(q); if (r <= 0) o.Say("鱼雷放完了", Tone.Plain); else if (q.Plan.Torp == TorpP.Hold) o.Say("鱼雷已下令不放", Tone.Bad); else o.Say(d <= r ? "鱼雷够得着" : $"鱼雷最远跑 {SeaTxt.Far(r)}", d <= r ? Tone.Good : Tone.Plain); }
    static bool Iron(ShipType t) => t.Hull is Hull0.Iron or Hull0.Steel;
    // 一条船要打得到这个目标，各种本事说一句
    static void Against(SeaBattle b, int team, SeaShip q, SeaShip s, float d, SeaInfo o)
    {
        var G = b.Sys.Guns; float br = q.Bearing(s.X, s.Z), far = G.Reach(q, br, false), any = far; for (int i = 0; i < 24; i++) any = MathF.Max(any, G.Reach(q, i * C.TAU / 24, false)); bool old = SeaShop.Old(q.T), under = b.Of(team, s.Id).Sub, type = b.Of(team, s.Id).Known >= 2; int guns = SeaShop.Guns(q.T); var P = q.Plan;
        if (q.T.FireShip) o.Say("火船：靠近了点火，让它撞上去", Tone.Good);
        Planes(q, under, o); if (under) o.Say("在水下，炮打不着；要靠深水炸弹、鱼雷", Tone.Warn);
        else if (guns > 0 || old && any > 0)
        {
            string arms = old ? SeaBtns.Arrows(q.T) ? "弓箭" : "弩炮" : "炮", side = br > 0 ? "左舷" : "右舷"; int n = G.Bears(q, s, out int ready, out float p);
            if (P.Fire == FireP.Hold) o.Say("已下令停火", Tone.Bad); else if (any <= 0) o.Say(old ? "弩炮都毁了" : "火炮全哑了", Tone.Bad); else if (d > any) o.Say($"太远，{arms}最远打到 {SeaTxt.Far(any)}", Tone.Warn); else if (far <= 0) o.Say(q.T.Bats.Length > 0 ? "不在舷炮射界里，要转过侧面" : $"{arms}转不到这个方向，要掉头", Tone.Bad); else if (d > far) o.Say($"对着它的那几门够不着，只到 {SeaTxt.Far(far)}", Tone.Bad);
            else if (n == 0) o.Say(old ? $"{arms}够得着" : "这会儿打不着，中间有东西挡着", old ? Tone.Good : Tone.Bad);
            else { bool bat = q.T.Bats.Length > 0; o.Say($"{(bat ? side : "")}{(old ? $"{n} 架弩炮" : bat ? $"{n} 门炮" : $"{n} 座炮")}打得着{(ready < n ? $"（装好 {ready}）" : "")}{(p > .003f ? $"，一发大约 {(p < .1f ? (p * 100).ToString("0.#") : (p * 100).ToString("0"))}% 命中" : "，很难打中")}", Tone.Good); if (P.Fire == FireP.Close && d > MathF.Max(q.K.CloseIn, 1)) o.Say($"已下令近了再打，{SeaTxt.Far(q.K.CloseIn)}以内才开火", Tone.Warn); if (type) Pierce(b, q, s, d, o); }
            if (q.T.Bats.Length > 0 && far > 0 && d < MathF.Max(150, q.K.EffRange)) { float r = MathF.Cos(M0.Wrap(s.Dir - SeaM.Head(q.X, q.Z, s.X, s.Z))); if (MathF.Abs(r) > .8f) o.Say($"正对它的{(r > 0 ? "船艉" : "船头")}，可以纵射", Tone.Good); }
        }
        else if (q.T.Air.Length == 0 && !q.T.FireShip && q.T.Ssm.Length == 0 && q.T.Torp == null) o.Say(!old ? "没有火炮，要靠上去" : SeaBtns.Arrows(q.T) ? "只有弓箭，要靠近了射" : "没有弩炮，要靠上去", Tone.Warn);
        if (old && !under && Iron(s.T) && SeaBtns.Arrows(q.T) && d < 1000) o.Say("它是铁壳，箭射不穿，只能伤露在外面的人", Tone.Warn);
        Msl(b, q, d, under, o); Torp(b, q, d, o);
        if (q.T.RamK > 0 && !under && d < 3000) { var l = s.A.Local(new Vector3(q.X, 0, q.Z)); float a = MathF.Atan2(MathF.Abs(l.X), l.Z); if (s.Mass0 > q.Mass0 * 25) o.Say("它比你重太多，撞上去是自己碎", Tone.Bad); else if (Iron(s.T) && !Iron(q.T)) o.Say("它是铁壳，木船的撞角撞不动", Tone.Bad); else if (a > .85f && a < 2.75f) o.Say("在它侧面，正好撞", Tone.Good); else o.Say($"正对它的{(l.Z > 0 ? "船头" : "船艉")}，要绕到侧面再撞", Tone.Warn); }
        if (SeaBtns.CanBoard(q.T, q.K) && !under && d < 3000)
        {
            float k = G.BoardOdds(q, s), up = High(s.T) - High(q.T); if (!float.IsFinite(k)) k = 0; string climb = up > 5 ? "，它的船舷太高，爬不上去" : up > 1.5f ? "，它的船舷高，难爬" : ""; if (up > 5 || type) o.Say(up > 5 ? "跳帮：" + climb[1..] : $"跳帮：{(k > 2 ? "稳赢" : k > 1.15f ? "占上风" : k > .85f ? "五五开" : k > .5f ? "吃亏" : "送死")}{climb}", up > 5 ? Tone.Bad : k > 1.15f ? Tone.Good : k < .85f ? Tone.Bad : Tone.Warn);
        }
    }
    static float High(ShipType t) => t.BoardH > 0 ? t.BoardH : t.Fb;
    // 打不打得穿：拿每种主炮的弹问一遍，全是 0 就直说
    static void Pierce(SeaBattle b, SeaShip q, SeaShip s, float d, SeaInfo o)
    {
        float best = 0; bool any = false; float br = s.Bearing(q.X, q.Z); var ms = q.Mounts; int last = -2; for (int i = 0; i < ms.Length; i++) { if (ms[i].S != MState.Ok || ms[i].Ammo < 0 || q.H.Mounts[i].Gun < 0) continue; int gun = q.H.Mounts[i].Gun; if (gun == last) continue; last = gun; foreach (short a in b.Db.Guns[gun].Shells) { any = true; best = MathF.Max(best, b.Sys.Shots.Effect(b.Db.AmmoOf(a), s, d, br)); } } if (any && best <= 0) o.Say("这个距离打不穿它，只能伤上层", Tone.Bad);
    }
    // 提示里的状态和卡片上的用同一套话，所以把活的船临时抄成快照的样子
    static ShipSnap Snap(SeaBattle b, SeaShip s) { int foe = 0; for (int f = 0; f < b.Fac.Length; f++) if (b.Foe(f, s.Own)) foe += s.Deck.Men[f]; return new ShipSnap { Plan = s.Plan, S = s.S, Own = s.Own, Aground = s.Way.Aground, Smoking = s.Eye.Smoke, V = s.Way.V, List = s.F.List, Flood = s.F.Flood / MathF.Max(1, s.Mass0), Sink = s.F.Sink, Fire = s.W.Fire, Engine = s.W.Engine, Heart = s.Men.Heart, Depth = s.Sub.Depth, FoeDeck = foe, DeckHurt = s.Air.Hurt, DeckClosed = s.Dmg.Flight?.Closed == true, DeckGap = s.Dmg.Flight?.Open ?? 0, DeckMode = s.Air.Mode, FiredAt = s.FiredAt, Why = s.F.Why }; }
}

// 一条船各个方向打得到多远：画射界用。N 个方向，0 是船头，往左舷转
public sealed class SeaFan
{
    public const int N = 72; public int Ship; public readonly float[] Far = new float[N], Good = new float[N], Load = new float[N]; public float Max, GoodMax, Msl, Sam, Torp; public int MslLeft; public FireP Fire; public MslP MslP; public bool Old; public int[] Hit = []; // Load 这个方向上的炮装好了几成；Hit 现在就打得到的敌船
    public static float Dir(int i) => i * C.TAU / N;
    public static SeaFan[] Of(SeaBattle b, int me, IReadOnlyList<int> sel)
    {
        var R = new SeaFan[Math.Min(sel.Count, 12)]; int team = b.Fac[me].Team; for (int k = 0; k < R.Length; k++)
        {
            var s = b.Ships[sel[k]]; var a = R[k] = new SeaFan { Ship = s.Id, Fire = s.Plan.Fire, MslP = s.Plan.Msl, Old = SeaShop.Old(s.T) }; var G = b.Sys.Guns; var ms = s.Mounts; if (!s.Fights || s.Under) continue; for (int i = 0; i < N; i++) { float d = Dir(i); a.Far[i] = MathF.Max(0, G.Reach(s, d, false)); a.Good[i] = MathF.Min(a.Far[i], MathF.Max(0, G.Reach(s, d, true))); a.Max = MathF.Max(a.Max, a.Far[i]); a.GoodMax = MathF.Max(a.GoodMax, a.Good[i]); float n = 0, up = 0; for (int j = 0; j < ms.Length; j++) { ref readonly var m = ref s.H.Mounts[j]; if (m.Gun < 0 || ms[j].S != MState.Ok || !m.Can(d)) continue; n += m.Barrels; up += m.Barrels * Math.Clamp(ms[j].Load, 0, 1); } a.Load[i] = n > 0 ? up / n : 1; }
            a.Msl = b.Sys.Air.MslReach(s, out a.MslLeft); a.Sam = b.Sys.Air.SamReach(s); a.Torp = s.T.Torp != null ? b.Sys.Under.TorpReach(s) : 0;
            var hit = new List<int>(); foreach (var t in b.Ships) if (t.S == SState.Ok && b.TeamOf(t) != team && !t.Under && b.Eyed(team, t.Id)) { float d = s.To(t); if (d <= a.Max && d <= a.At(s.Bearing(t.X, t.Z)) && G.Bears(s, t, out _, out _) > 0) hit.Add(t.Id); } a.Hit = [.. hit];
        }
        return R;
    }
    public float At(float bearing) { float u = (bearing / C.TAU % 1 + 1) % 1 * N; int i = (int)u % N, j = (i + 1) % N; return MathF.Max(Far[i], Far[j]); }
}
