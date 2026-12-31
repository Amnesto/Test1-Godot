using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 海战特效和声音的自检：dev=SeaFxView test=1。不对就打印“不对”，退出码是不对的条数。test=cost 在另一处量每帧花多少（要 -Solo）
public sealed partial class SeaFxView
{
    int _bad; readonly List<(string K, Vector3 P, float A, float T)> _tap = []; readonly float[] _l = new float[Mixer.BL], _rr = new float[Mixer.BL]; string _why;
    void Ok(bool b, string s) { if (b) return; _bad++; GD.Print("  不对：" + s); }
    static readonly HashSet<string> Always = ["n_sea", "wind", "rain", "n_bub", "n_gull"];                              // 不跟着哪条船的底噪
    void Step(float dt = 1 / 60f) { try { S.Frame(dt); } catch (Exception e) { if (_why == null) { _why = e.ToString(); Ok(false, "画面抛错：" + _why.Split('\n')[0] + _why.Split('\n').Skip(1).FirstOrDefault()); } } Snd?.E?.Mix.Block(_l, _rr); }
    SeaSound Snd => S.Part<SeaSound>(); void Ear1() { Snd.Tap = (k, p, a) => _tap.Add((k, p, a, S.T)); }
    SeaSkirmish.Options Opt(string side, uint seed = 3, float sep = 0) { var db = SeaDb.Get; var o = new SeaSkirmish.Options { Map = db.Maps[0], Seed = seed, Minutes = 60, Hour = 12, Sep = sep }; o.Sides.AddRange(SeaSkirmish.Parse(side)); return o; }
    void Look(Vector3 at, float d) { M.Cam.Near = .3f; M.Cam.LookAtFromPosition(at + new Vector3(d * .8f, d * .25f + 3, d * .55f), at); }

    IEnumerable<bool> Tests()
    {
        if (M.Arg("test", "1") == "cost") { foreach (var x in Cost()) yield return x; yield break; } SeaSound.Offline = true; Bank.Start().Wait(); string only = M.Arg("only", "");
        foreach (var (n, f) in ((string, Func<IEnumerable<bool>>)[])[("公式和波形", Laws), ("每种事件", Kinds), ("怪输入", Odd), ("八方混战", Eight), ("看不见的不漏", Leak), ("换画质", Swap1), ("反复开关", Cycle)])
        {
            if (only != "" && !n.Contains(only)) continue; int b = _bad; _why = null; GD.Print("—— " + n); foreach (var x in f()) yield return x; GD.Print($"   {n}：{(_bad == b ? "都对" : $"{_bad - b} 处不对")}");
        }
        GD.Print(_bad == 0 ? "海战特效和声音：都对" : $"海战特效和声音：{_bad} 处不对");
    }

    // 水柱的钟、声音的长短和远近
    IEnumerable<bool> Laws()
    {
        Ok(MathF.Abs(SeaFx.Rise(29, true) - 1.265f) < .003f && MathF.Abs(SeaFx.Total(29, true) - 3.29f) < .01f, $"旧公式 29 米：到顶 {SeaFx.Rise(29, true):F3} 秒（应 1.265），总长 {SeaFx.Total(29, true):F2}（应 3.29）"); Ok(MathF.Abs(SeaFx.Rise(29) - 2.433f) < .003f, "真重力 29 米到顶应 2.433 秒");
        foreach (var (mm, lo, hi) in ((float, float, float)[])[(305, 40, 60), (380, 58, 74), (460, 74, 92), (127, 14, 26)]) { var a = S0(mm); float H = SeaFx.Tall(a); GD.Print($"   {a.Name} {a.M:F0} 千克：水柱 {H:F0} 米，{SeaFx.Rise(H):F1} 秒到顶"); Ok(H >= lo && H <= hi, $"{mm} 毫米水柱应在 {lo}–{hi} 米"); }
        (string k, int n, float sec, float rms, float pk)[] T = [("n_sea", 1, 9, .16f, 0), ("n_wash", 1, 6.1f, .15f, 0), ("n_creak", 5, 0, 0, .8f), ("splash", 3, 2.2f, 0, .9f), ("smash", 3, .95f, 0, .9f), ("n_smash", 1, .95f, 0, .9f), ("n_crack", 2, 4.2f, 0, .9f), ("n_pipe", 1, 2.7f, 0, .6f), ("fire", 2, 4.6f, .16f, 0), ("n_broad", 3, 3.6f, 0, .9f), ("n_row", 4, 1.25f, 0, .7f), ("n_beat", 2, .9f, 0, .8f), ("n_aulos", 3, .55f, 0, .5f)]; int vars = 0;
        foreach (var t in T) { int id = Bank.Id(t.k); Ok(id >= 0 && Syn.List[id].N == t.n, t.k + " 份数"); vars += t.n; for (int i = 0; i < t.n; i++) { var a = Bank.Make(id, i); var b = Bank.Make(id, i); Ok(a.D.AsSpan().SequenceEqual(b.D), $"{t.k} 同一个种子两次不一样"); Ok(t.sec > 0 ? MathF.Abs(a.Sec - t.sec) < .02f : a.Sec is > .65f and < 1.55f, $"{t.k} 长 {a.Sec:F2} 秒"); double s = 0; int m = 0; foreach (short q in a.D) { s += (double)q * q; m = Math.Max(m, Math.Abs((int)q)); } float r = (float)Math.Sqrt(s / a.D.Length) / 32768, p = m / 32768f; Ok(t.rms > 0 ? MathF.Abs(r - t.rms) < .02f : MathF.Abs(p - t.pk) < .01f, $"{t.k} 电平 {r:F3} 峰 {p:F2}"); } } GD.Print($"   网页版的十二种 {vars} 个变体（火声陆战多备了一份），同种子逐样本相同");
        S = Open(Opt("fr:nap,gb:nap"), 0); Ear1(); for (int i = 0; i < 3; i++) { Look(S.At[0].Origin + new Vector3(0, 30, 2600), 0.01f); Step(); yield return true; }
        _tap.Clear(); var o = S.At[0].Origin; M.Cam.Position = o + new Vector3(0, 30, 2600); float t0 = S.T; Put(EvT.Broadside, o, default, 0, 1, -1, 14); Inject(); int guard = 0; while (!_tap.Any(t => t.K == "n_broad") && guard++ < 900) { M.Cam.Position = o + new Vector3(0, 30, 2600); Step(); yield return true; } var hit = _tap.FirstOrDefault(t => t.K == "n_broad"); float want = 2600 / 340f; GD.Print($"   2600 米外一舷炮：{hit.T - t0:F2} 秒后听见（应 {want:F2}），音量 {hit.A / 1.05f:F4}（应 .0909），音色上限 {16000 / (1 + 2600 / 85f):F0} 赫兹"); Ok(hit.K != null && MathF.Abs(hit.T - t0 - want) < .06f && MathF.Abs(hit.A / 1.05f - .0909f) < .002f, "远处齐放的延迟、音量");
        // 同一次爆炸规则会报两件（命中、炸开的口子）：只画一遍、只响一遍；单独报的口子（甲板上自己的炸弹殉爆）照样要画、要响
        { _poke = Calm; for (int i = 0; i < 60; i++) { Look(S.At[0].Origin, 160); Step(); if (i % 10 == 0) yield return true; } int sh = Ammo(a => a.Shape != DragShape.Sphere && !a.Smoke && a.Burst >= 0, 127); var hp = new Vector3(S.Ships[0].H.HalfAt(4, 1.5f), 1.5f, 4); (int d, int s) Shot(params int[] c) { int s0 = Snd.Said; foreach (int k in c) Put(EvT.ShipHole, hp, new Vector3(-300, 0, 0), 0, 0, k, k < 0 ? 600 : 127, 5); Inject(); Look(S.At[0].Origin, 160); Step(); return (Fx.ByEv, Snd.Said - s0); } void Wait1() { for (int i = 0; i < 45; i++) { Look(S.At[0].Origin, 160); Step(); } } var one = Shot(sh); Wait1(); yield return true; var two = Shot(sh, -1); Wait1(); yield return true; var lone = Shot(-1); GD.Print($"   一发炸弹：画 {one.d} 响 {one.s}；带上炸开的口子：画 {two.d} 响 {two.s}；只报口子：画 {lone.d} 响 {lone.s}"); Ok(two.d < one.d * 1.5f && two.s <= one.s + 1, "同一次爆炸画了两遍"); Ok(lone.d > one.d * .4f && lone.s > 0, "只报了口子的爆炸没有画面或者没有声音"); _poke = null; }
        int al = Fx.Smoke.Alive; for (int i = 0; i < 400; i++) Fx.Smoke.Spout(o + new Vector3(i, 0, 0), 20, 2, 2, S.Clock); Step(); Ok(Fx.Smoke.Alive >= 400, $"同时 400 根水柱，只剩 {Fx.Smoke.Alive}"); S.Close(); S = null; yield return true;
        static AmmoDef S0(float mm) { AmmoDef r = null; float bd = 1e9f; foreach (var a in SeaDb.Get.Ammo) { if (a.Shape == DragShape.Sphere || a.Smoke || a.V0 < 600) continue; float d = MathF.Abs((a.Dc > 0 ? a.Dc : a.DRef) * 1000 - mm); if (d < bd) { bd = d; r = a; } } return r; }
    }
    // 事件要在 S.Frame 清空以后、部件走帧以前放进去：借排在最前头的那个部件
    void Inject() { var L = S.Events.ToArray(); S.Events.Clear(); var was = _poke; _poke = s => { was?.Invoke(s); s.Events.AddRange(L); _poke = was; }; }
    // 除了要看的那件事，别的都静下来：锅炉熄火、天上水里没有东西、规则里发生的事一概不听
    static void Calm(SeaStage s) { s.Events.Clear(); foreach (var x in new[] { s.A, s.B }) { for (int i = 0; i < x.S.Length; i++) { ref var b = ref x.S[i]; b.Power = b.Fire = b.OarL = b.OarR = 0; b.Smoking = false; } x.Shots.N = x.Planes.N = x.Msls.N = x.Torps.N = x.Clouds.N = x.Charges.N = 0; for (int c = 0; c < x.C.Length; c++) x.C[c].Fire = 0; } }

    // 不出声、没有画面的事件：只给规则、界面用，或者画面归别的组
    static readonly HashSet<EvT> Mute = [EvT.Afloat, EvT.Withdrew, EvT.Contact, EvT.Lost, EvT.Jam, EvT.Lock, EvT.Rescue, EvT.Strike];
    // 只有声音的：画面归别的组（帆破归船模组，接舷、登船、降旗归船模和界面组），或者本来就看不见。漏画一件会在这里报出来
    static readonly HashSet<EvT> Blind = [EvT.Flood, EvT.List, EvT.SailTear, EvT.RudderOut, EvT.EngineOut, EvT.Grapple, EvT.Ungrapple, EvT.BoardGo, EvT.Taken, EvT.Sinking, EvT.Sunk, EvT.Bomb, EvT.Ping, EvT.Signal, EvT.Smoke, EvT.Trap, EvT.Over, EvT.Msg];
    IEnumerable<bool> Kinds()
    {
        foreach (string side in (string[])["fr:nap,gb:nap", "us:w2x,jp:w2x", "za:c8,zr:c8"])
        {
            string sd = side == "us:w2x,jp:w2x" ? "xu:w2,xj:w2" : side; S = Open(Opt(sd), 0); Ear1(); _poke = Calm; int foe = Array.FindIndex(S.Ships, q => q.Fac == 1); for (int i = 0; i < 6; i++) { Look(S.At[0].Origin, 160); Step(); yield return true; } List<string> quiet = [], dim = []; int n = 0;
            EvT[] late = [EvT.Fire, EvT.EngineOut, EvT.Magazine, EvT.Breakup, EvT.Sinking, EvT.Sunk, EvT.Over]; for (var t = EvT.Broadside; t < EvT.SeaEnd; t++) if (!late.Contains(t)) foreach (var x in One(t)) yield return x; foreach (var t in (EvT[])[EvT.Gun, EvT.Volley, EvT.Arrow, EvT.Splash, EvT.Ricochet, EvT.Impact, EvT.Boom, EvT.Airburst, EvT.FireOut, EvT.HullHit, EvT.Bomb, .. late]) if (n < 90) foreach (var x in One(t)) yield return x; GD.Print($"   {sd}：{n} 种事件各发一遍；只有画面的：{string.Join(' ', quiet.Except(dim))}；只有声音的：{string.Join(' ', dim.Except(quiet))}；两样都没有的：{string.Join(' ', dim.Intersect(quiet))}"); S.Close(); S = null; yield return true;
            IEnumerable<bool> One(EvT t)
            {
                Look(S.At[0].Origin, 160); Step(); int s0 = Snd.Said; Sample(t, foe); Inject(); n++; Look(S.At[0].Origin, 160); Step(); bool seen = Fx.ByEv != 0, sound = Snd.Said > s0; for (int i = 0; i < 8; i++) { Look(S.At[0].Origin, 160); Step(); }
                if (!seen) dim.Add(t.ToString()); if (!sound) quiet.Add(t.ToString()); if (!seen && !sound) Ok(Mute.Contains(t), $"{t} 既没画面也没声音"); else if (!seen) Ok(Mute.Contains(t) || Blind.Contains(t) || t == EvT.Broadside && !Array.Exists(S.Ships[0].H.Mounts, m => m.K == MountK.Port), $"{t} 有声音没有画面"); yield return true;
            }
        }
    }
    // 照事件表填好一条，地点就在 0 号船上或者船边
    void Sample(EvT t, int foe)
    {
        var H = S.Ships[0].H; var c = S.At[0].Origin; var side = On(0, H.B * .5f + 25, 0, 10); side.Y = S.WaterY(side.X, side.Z); var hull = new Vector3(H.HalfAt(4, 1.5f), 1.5f, 4); int sh = Ammo(a => a.Shape != DragShape.Sphere && !a.Smoke && a.Burst >= 0, 127), ball = Ammo(a => a.Shape == DragShape.Sphere, 130), port = Array.FindIndex(H.Mounts, m => m.K == MountK.Port), gun = Array.FindIndex(H.Mounts, m => m.Gun >= 0 && m.K != MountK.Port), aa = Array.FindIndex(H.Mounts, m => m.Gun >= 0 && S.Db.Guns[m.Gun].Auto); bool old = S.Ships[0].K.EraI < 12; int am = old ? ball : sh; var v = S.At[0].Basis * new Vector3(300, 20, 0);
        switch (t)
        {
            case EvT.Broadside: Put(t, c, default, 0, 1, -1, 12); break; case EvT.Gun: Put(t, side + new Vector3(0, 6, 0), v, 0, Math.Max(0, gun), gun >= 0 ? S.Db.Guns[H.Mounts[gun].Gun].Shells[0] : am, 2); break; case EvT.Ciws: Put(t, side + new Vector3(0, 8, 0), v, 0, Math.Max(0, aa), aa >= 0 ? S.Db.Guns[H.Mounts[aa].Gun].Shells[0] : am, 40, 900); break;
            case EvT.Volley: Put(t, side + new Vector3(0, 6, 0), v, 0, 1, Array.FindIndex(PhysDb.Get.Ammo, a => a.Smoke && a.DRef < .02f), 40); break; case EvT.Arrow: Put(t, side + new Vector3(0, 6, 0), v, 0, 1, Array.FindIndex(PhysDb.Get.Ammo, a => a.Sticks && a.V0 > 30), 40); break;
            case EvT.Planks: Put(t, hull, new Vector3(-300, 0, 0), 0, 0, 1, 2.4f, .25f); break; case EvT.ShipHole or EvT.HullHit: Put(t, hull, new Vector3(-300, 0, 0), 0, 0, am, S.Db.AmmoOf(am).DRef * 1000, old ? 0 : 3); break; case EvT.Splash: Put(t, side, default, 0, 0, am, S.Db.AmmoOf(am).M); break; case EvT.Ricochet: Put(t, side, v, 0, 2, am); break; case EvT.Impact: Put(t, side, v, 0, 0, am, 50); break; case EvT.Boom or EvT.Airburst: Put(t, side + new Vector3(0, t == EvT.Airburst ? 60 : 1, 0), default, sh, 0, 0, 5); break;
            case EvT.TorpHit or EvT.MineBlow: Put(t, On(0, H.HalfAt(0, -2), -2, 0), default, 0, 0, 0, 200, 1); break; case EvT.ChargeBlow or EvT.UnderBoom: Put(t, side - new Vector3(0, 18, 0), default, 0, 0, 0, 120, 18); break; case EvT.Magazine: Put(t, c, default, 0, 0, foe, 900); break; case EvT.MastFall: Put(t, c + new Vector3(0, 12, 0), default, 0, 0, 0, 1.2f); break; case EvT.MountOut: Put(t, c + new Vector3(0, 6, 0), default, 0, 0, (int)MState.Gone, 9000); break; case EvT.ShipHurt: Put(t, c + new Vector3(0, 8, 0), default, 0, 0, 2, 0); break;
            case EvT.MslGo: Put(t, c + new Vector3(0, 8, 0), v, 0, 1, Array.FindIndex(S.Db.Msls, m => m != null && !m.Sam), 0); break; case EvT.MslHit: Put(t, On(0, H.HalfAt(0, 3), 3, 0), v, 0, 1, 0, 100, -1); break; case EvT.TorpGo: Put(t, side, v, 0, 1, 0); break; case EvT.ChargeGo: Put(t, c + new Vector3(0, 5, 0), v, 0, 1, Math.Max(0, Array.FindIndex(S.Db.Charges, q => q.Range > 20)), 2); break;
            case EvT.Ram or EvT.Bump: Put(t, On(0, H.B * .5f, 1, 0), v * .01f, foe, 0, 0, 4, 2); break; case EvT.Taken: Put(t, c, default, 0, foe, 0); break; case EvT.Ping: Put(t, c, default, 0, foe, -1, 1); break; case EvT.Over: Put(t, c, default, S.TeamOf(S.Me)); break; case EvT.EngineOut: Put(t, c, default, 0, 0, 0, .2f); break; case EvT.Smoke: Put(t, c, default, 0, 1); break; case EvT.Bomb: Put(t, c + new Vector3(0, 300, 0), v, 0, 1, sh, 225); break; case EvT.CatShot or EvT.Trap or EvT.PlaneLost or EvT.Ditch: Put(t, side + new Vector3(0, 5, 0), v * .2f, 0, 1, 0, t == EvT.CatShot ? 1 : 0); break;
            default: Put(t, c + new Vector3(0, 4, 0), v * .1f, 0, 1, 0, .5f, .5f); break;
        }
    }

    // 八方各一支不同年代的小舰队，挤在一起真打；镜头每两秒换一条船看
    IEnumerable<bool> Eight()
    {
        S = Open(Opt("eg:bz:400,gk:gp:400,mg:lm:900,gb:nap:2500,us:in:2500,wb:ww:4000,xj:w2:5000,zr:c8:6000", 5, 900), M.Num("t", 20)); Ear1(); S.Host.Speed = 5; int n = S.Ships.Length, peak = 0, foam = 0, lamp = 0; var had = new HashSet<EvT>(); var snd = new HashSet<string>(); double ms = 0; for (int f = 0; f < 1800 && S.B.Winner < 0 && !S.B.Over; f++) { int i = f / 120 * 7 % n; Look(S.At[i].Origin, 220); Step(); foreach (var e in S.Events) had.Add(e.T); peak = Math.Max(peak, Fx.Smoke.Alive); foam = Math.Max(foam, Fx.Foam.Drawn); lamp = Math.Max(lamp, Fx.Lamps.Lit); ms = Math.Max(ms, Snd.Ms); yield return true; } foreach (var t in _tap) snd.Add(t.K);
        GD.Print($"   {n} 条船打到 {S.T:F0} 秒：粒子最多 {peak}，白沫 {foam}，灯 {lamp}；声音每帧最多 {ms:F2} ms；碰上 {had.Count} 种事件（{string.Join(' ', had)}），放过 {snd.Count} 种声音（{string.Join(' ', snd)}）"); Ok(had.Contains(EvT.Splash) && peak > 200, "八方混战没打起来"); S.Close(); S = null; yield return true;
    }

    // 敌船看不见时：镜头就停在它旁边，它开炮、着火、沉没、放烟，画面和声音里都不许有它
    IEnumerable<bool> Leak()
    {
        foreach (string side in (string[])["fr:nap,gb:nap", "xu:w2,xj:w2", "gk:gp,pe:gp"])
        {
            S = Open(Opt(side, 3, 6000), 0); S.SeeAll = false; S.Me = 0; Ear1(); int foe = Array.FindIndex(S.Ships, q => q.Fac == 1); var q = S.Ships[foe]; List<Ev> add = []; bool dark = true; void Hide(SeaStage s) { Calm(s); for (int i = 0; i < s.Ships.Length; i++) if (s.Ships[i].Fac == 1) { s.Seen[i] = !dark; foreach (var x in new[] { s.A, s.B }) { ref var b = ref x.S[i]; b.SeenBy = (byte)(dark ? 2 : 3); b.Fire = .6f; b.Smoking = true; b.Power = 1; b.OarL = b.OarR = 1; } } foreach (var x in new[] { s.A, s.B }) for (int c = 0; c < q.H.Comps.Length; c++) x.C[q.CO + c].Fire = .5f; s.Events.AddRange(add); add.Clear(); }
            _poke = Hide; for (int pass = 0; pass < 2; pass++)
            {
                dark = pass == 0; for (int i = 0; i < 30; i++) { Look(S.At[foe].Origin, 150); Step(); if (i % 10 == 0) yield return true; } _tap.Clear(); int a0 = Fx.Smoke.Alive, f0 = Fx.Foam.Drawn; foreach (var t in (EvT[])[EvT.Broadside, EvT.Gun, EvT.Volley, EvT.Arrow, EvT.Ciws, EvT.ShipHole, EvT.HullHit, EvT.MountOut, EvT.MastFall, EvT.Fire, EvT.Magazine, EvT.Breakup, EvT.Sinking, EvT.Sunk, EvT.Smoke, EvT.Chaff, EvT.ChargeGo, EvT.TorpGo, EvT.MslGo, EvT.Dive, EvT.Ping, EvT.Signal]) { Sample(t, 0); var e = S.Events[^1]; S.Events.Clear(); e.A = foe; if (t is not (EvT.ShipHole or EvT.HullHit)) e.P = SeaStage.N(S.At[foe].Origin + new Vector3(0, 5, 0)); add.Add(e); }
                int lit = 0, most = 0, foam = 0; for (int i = 0; i < 150; i++) { Look(S.At[foe].Origin, 150); Step(); lit = Math.Max(lit, Fx.Lamps.Lit); most = Math.Max(most, Fx.Smoke.Count(S.At[foe].Origin, 900)); foam = Math.Max(foam, Fx.Foam.Drawn); if (i % 10 == 0) yield return true; } var ks = _tap.Where(t => !Always.Contains(t.K)).Select(t => t.K).Distinct().ToArray(); if (dark) { GD.Print($"   {side} 看不见时：粒子 {most} 白沫 {foam} 灯 {lit} 声音 {ks.Length} 种"); Ok(most == 0 && foam == 0 && lit == 0 && ks.Length == 0, "漏了：" + string.Join(' ', ks)); } else { GD.Print($"   {side} 看得见时：粒子 {most} 白沫 {foam} 灯 {lit} 声音 {ks.Length} 种"); Ok(most > 100 && ks.Length > 8, "看得见的反而没有"); }
            }
            _poke = null; S.Close(); S = null; yield return true;
        }
    }

    // 打着打着换画质：烟、白沫、已经沉了几成、还在路上的声音都接得上，用的还是同一个混音器
    IEnumerable<bool> Swap1()
    {
        S = Open(Opt("fr:nap,gb:nap", 3, 500), 260); S.Host.Speed = 4; Ear1(); for (int i = 0; i < 400; i++) { Look(S.At[0].Origin, 200); Step(); if (i % 4 == 0) yield return true; }
        foreach (int q in (int[])[0, 1, 3, 2, 0, 2])
        {
            var old = S; int al = Fx.Smoke.Alive, cap = 0, past = old.Past.Count; var mix = Snd.E; old.Host.Paused = true; Step(); var n = M.MakeSea(); n.Parts.Insert(0, new Hand(this)); n.Shot = true; n.SeeAll = true; n.Q.Level = q; n.Open(old.Host, old); n.Prepare(); n.LoadAll(); n.Follow(old); Fx = n.Part<SeaFx>(); S = n; var nf = n.Host; old.Close(); Look(S.At[0].Origin, 200); Step(0); cap = Math.Max(3000, n.Q.Smoke); GD.Print($"   换到 {q} 档：烟 {al} → {Fx.Smoke.Alive}（这一档最多 {cap}），痕迹 {past} → {n.Past.Count}"); Ok(Fx.Smoke.Alive >= Math.Min(al, cap) * .6f, "换档以后烟少了一大截"); Ok(ReferenceEquals(Snd.E, mix), "换档以后混音器换了"); Ok(n.Past.Count == past, "痕迹丢了"); nf.Paused = false; Ear1(); for (int i = 0; i < 40; i++) { Look(S.At[0].Origin, 200); Step(); if (i % 8 == 0) yield return true; }
        }
        S.Close(); S = null; yield return true;
    }

    // 开仗、收场二十次：节点、显存回到原样
    IEnumerable<bool> Cycle()
    {
        double obj = 0, tex = 0, buf = 0; for (int k = 0; k < 20; k++)
        {
            S = Open(Opt(k % 2 == 0 ? "xu:w2,xj:w2" : "fr:nap,gb:nap", 3, 700), 0); for (int i = 0; i < 12; i++) { if (i == 2) { Sample(EvT.Magazine, 1); Sample(EvT.Broadside, 1); Sample(EvT.MslGo, 1); Sample(EvT.TorpHit, 1); Inject(); } Look(S.At[0].Origin, 200); Step(); yield return true; } S.Close(); S = null; for (int i = 0; i < 6; i++) yield return true; if (k % 2 == 1) { GC.Collect(); GC.WaitForPendingFinalizers(); for (int i = 0; i < 4; i++) yield return true; }
            double o = Performance.GetMonitor(Performance.Monitor.ObjectCount), t = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) / 1e6, b = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) / 1e6; if (k == 3) { obj = o; tex = t; buf = b; } if (k is 3 or 19) GD.Print($"   第 {k + 1} 次以后：对象 {o:F0}，贴图 {t:F1} MB，缓冲 {b:F1} MB"); if (k == 19) Ok(o - obj <= 4 && t - tex < .5 && b - buf < .5, "反复开关以后东西越来越多");
        }
    }

    // 每帧花多少。side= t= speed= cam= q= viewport= 照给；加 parts=SeaSky,StubWater,StubShips 再跑一遍就是没有特效和声音的底数，两遍相减
    IEnumerable<bool> Cost()
    {
        SeaSound.Offline = true; Bank.Start().Wait(); var vp = M.GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(vp, true); if (M.Args.TryGetValue("viewport", out var z)) { var w = z.Split('x'); M.GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Disabled; DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true); DisplayServer.WindowSetSize(new Vector2I(int.Parse(w[0]), int.Parse(w[1]))); }
        S = Open(M.SeaArgs(), M.Num("t", 200)); var c = M.Arg("cam", "0,300,.8,14").Split(',').Select(Fl).ToArray(); _cam = ((int)c[0], c[1], c[2], c[3], 0); if (M.Args.TryGetValue("storm", out var st)) Storm(Fl(st)); for (int i = 0; i < 300; i++) { Aim(); Step(); yield return true; } double gpu = 0, cpu = 0, all = 0, fx = 0, sn = 0, worst = 0, wfx = 0; int n = 0, alive = 0, drawn = 0, foam = 0, trail = 0; ulong t0 = Time.GetTicksUsec(), last = t0; var tm = new List<double>(40000); long al0 = GC.GetTotalAllocatedBytes(), am0 = GC.GetAllocatedBytesForCurrentThread();
        // 帧长照真的走，和正式游戏一样
        while (Time.GetTicksUsec() - t0 < M.Num("secs", 10) * 1e6) { Aim(); ulong a = Time.GetTicksUsec(); var gp = GC.GetTotalPauseDuration(); Step((float)Math.Min(.05, (a - last) / 1e6)); last = a; double stp = (Time.GetTicksUsec() - a) / 1000.0; yield return true; double d = (Time.GetTicksUsec() - a) / 1000.0; if (d > 8) GD.Print($"  慢的一帧：第 {n} 帧 T={S.T:F1} 共 {d:F1} ms，其中部件 {stp:F1}、特效 {Fx?.Ms ?? 0:F2}、停下来收垃圾 {(GC.GetTotalPauseDuration() - gp).TotalMilliseconds:F1}"); tm.Add(d); all += d; worst = Math.Max(worst, d); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp); cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp); n++; if (Fx == null || Snd == null) continue; fx += Fx.Ms; wfx = Math.Max(wfx, Fx.Ms); sn += Snd.Ms; alive = Math.Max(alive, Fx.Smoke.Alive); drawn = Math.Max(drawn, Fx.Smoke.Drawn); foam = Math.Max(foam, Fx.Foam.Drawn); trail = Math.Max(trail, Fx.Trails.Drawn); }
        int at = tm.IndexOf(worst); tm.Sort(); GD.Print($"{S.Ships.Length} 条船 T={S.T:F0} 画面 {DisplayServer.WindowGetSize()} 画质 {S.Q.Level}{(Fx == null ? "，没有特效" : "")}：每帧 {all / n:F2} ms 中位 {tm[n / 2]:F2} P99 {tm[n * 99 / 100]:F2} 最慢 {worst:F1}（第 {at} 帧）  显卡 {gpu / n:F2}  引擎 {cpu / n:F2}  特效 C# {fx / n:F2}（最多 {wfx:F2}）  声音 C# {sn / n:F3}  {n} 帧"); double sec = (Time.GetTicksUsec() - t0) / 1e6; GD.Print($"每秒新分配：所有线程 {(GC.GetTotalAllocatedBytes() - al0) / sec / 1e6:F2} MB，主线程 {(GC.GetAllocatedBytesForCurrentThread() - am0) / sec / 1e6:F2} MB；主线程每帧 {(GC.GetAllocatedBytesForCurrentThread() - am0) / n} 字节"); if (Fx != null && Snd != null) GD.Print($"最多同时：粒子 {alive} 画 {drawn} 白沫 {foam} 尾烟 {trail}；混音一块 {Snd.E.Mix.Ms:F2} ms，在响 {Snd.E.Mix.Live}"); S.Close(); S = null; yield return true;
    }
}
