using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 甲板和机群：不叠、不丢、放得出收得回
public static partial class SeaAirTest
{
    record struct At(int F, string T, float X, float Z, float Dir = 0, float V = 0);
    // 这条船本来是哪国哪个年代的：人的本事（高炮、飞行员、电子战、导弹保养）按它自己那国的来，随便填一个国家全是 1，量出来的不作数
    static (string, string) Home(string ship, string era) { var db = SeaDb.Get; var t = db.Ship[ship]; foreach (string e in t.Eras.Contains(era) ? [era] : t.Eras) foreach (string n in t.Nats) if (db.NavyOf(n, e) != null) return (n, e); throw new Exception(ship + " 找不到国家"); }
    static SeaBattle Lay(string era, Action<SeaSetup> cfg, params At[] at)
    {
        var s = new SeaSetup { Map = SeaDb.Get.Maps[0].Key, Title = "自检", R = 60000, Wind = new Vector3(0, 0, -6), SwellH = .5f, Sky = Sky.Sun, Seed = 7 }; int nf = at.Max(q => q.F) + 1; for (int i = 0; i < nf; i++) { var (nat, own) = Home(at.First(q => q.F == i).T, era); s.Fleets.Add(new SeaFleet { Nation = nat, Era = own, Name = "第" + i }); } foreach (var q in at) s.Fleets[q.F].Ships.Add(new ShipSetup { Type = q.T, X = q.X, Z = q.Z, Dir = q.Dir, V = q.V }); cfg?.Invoke(s);
        var b = new SeaBattle(s); foreach (var f in b.Fac) f.Navy = Copy(f.Navy); foreach (var q in b.Ships) { q.Way.V = q.Set.V; if (q.K.N.Nat == b.Fac[q.Own].Navy.Nat) q.K.N = b.Fac[q.Own].Navy; } return b;      // 每盘用自己的一份国家表：有的项目要把人的本事改成 1，不能改到全局的资料上
    }
    static Navy Copy(Navy n) => (Navy)typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(n, null);
    // 只留这几组：别的不走，免得混进来
    static SeaBattle Only(SeaBattle b, params SeaSys[] q) { typeof(SeaBattle).GetField("_sys", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(b, q); return b; }
    static SeaBattle NoGuns(SeaBattle b) { foreach (var q in b.Ships) q.Plan.Act = Act.Hold; return Only(b, b.Sys.Sense, b.Sys.Air, b.Sys.Under, b.Sys.Motion, b.Sys.Shots, b.Sys.Harm); }
    // 开场自动摆好的飞机全收回机库，从空甲板开始量
    static SeaBattle Clean(SeaBattle b) { var sk = Sk(b); foreach (ref var c in b.Planes.Span) { ref var g = ref sk._dk[c.Home].G[c.Grp]; g.Ready++; c.Dead = true; } b.Planes.Sweep(); foreach (var w in sk.WingList) w.Live = false; foreach (var k in sk._dk) if (k != null) { for (int i = 0; i < k.C.Length; i++) k.C[i].Who = 0; k.Mov = 0; } foreach (var s in b.Ships) s.Plan.Fly = false; return b; }
    static SeaSky Sk(SeaBattle b) => (SeaSky)b.Sys.Air;
    static void Step(SeaBattle b, float sec, Action<SeaBattle> see = null, List<Ev> keep = null) { int n = (int)MathF.Round(sec * SeaC.HZ); for (int i = 0; i < n && !b.Over; i++) { b.Step(); see?.Invoke(b); keep?.AddRange(b.Events); b.Events.Clear(); } }

    // 甲板上谁和谁叠了、谁出了边；每种飞机的账平不平
    static string DeckBad(SeaBattle b)
    {
        var sk = Sk(b); foreach (var k in sk._dk) if (k != null) { for (int g = 0; g < k.G.Length; g++) { ref var q = ref k.G[g]; int up = 0; for (int i = 0; i < b.Planes.N; i++) { ref var c = ref b.Planes.A[i]; if (!c.Dead && c.S != PlaneS.Fall && c.Home == k.S.Id && c.Grp == g) up++; } int sum = q.Ready + q.RestN + up + q.Lost + q.Moved; if (sum != q.All || q.Ready < 0) return $"{k.S.Name} 第{g}种 一共{q.All} 备{q.Ready} 整{q.RestN} 外{up} 没了{q.Lost} 转走{q.Moved}"; } }
        for (int i = 0; i < b.Planes.N; i++)
        {
            ref var c = ref b.Planes.A[i]; if (c.Dead || c.S is not (PlaneS.Deck or PlaneS.Taxi)) continue; var k = sk._dk[c.Home]; if (k == null) return "停在没有甲板的船上"; if (c.Leg == 9 && (k.Vert || b.Db.Planes[c.Def].Jet && !k.Jets)) return $"{b.Db.Planes[c.Def].Name} 滑着落在收不了它的 {k.S.Name} 上"; float hl = sk.Len(c.Def) * .5f, hw = sk.HalfOf(c); if (!float.IsFinite(c.P.X + c.P.Y + c.P.Z)) return "位置坏了"; for (int j = i + 1; j < b.Planes.N; j++) { ref var o = ref b.Planes.A[j]; if (o.Dead || o.Home != c.Home || o.S is not (PlaneS.Deck or PlaneS.Taxi)) continue; if (MathF.Abs(o.DeckP.Y - c.DeckP.Y) > 3) continue; if (SeaSky.Box(c.DeckP.X, c.DeckP.Z, c.DeckDir, hl, hw, o.DeckP.X, o.DeckP.Z, o.DeckDir, sk.Len(o.Def) * .5f, sk.HalfOf(o))) return $"{k.S.Name} 第{b.T:0.0}秒 {c.Id}({c.S}/{c.Leg}/格{c.Cell} {c.DeckP.X:0.0},{c.DeckP.Z:0.0}) 和 {o.Id}({o.S}/{o.Leg}/格{o.Cell} {o.DeckP.X:0.0},{o.DeckP.Z:0.0}) 叠了，正在挪 {k.Mov}→{k.Then}/{k.MovCell} 走到 {k.MovS:0.0}/{k.MovN}，朝向 {c.DeckDir:0.00} {o.DeckDir:0.00} 半宽 {hw:0.0} {sk.HalfOf(o):0.0}"; }
        }
        return null;
    }

    // 盯着一条船的甲板看：seaairtest deck kind= from= to= who=
    static void DeckLog()
    {
        // recover 几架：先清空，再让一队回来落下
        var b = Duel(); if (_who >= 10) { _who -= 10; Clean(b); var k0 = Sk(b)._dk[(int)_who]; var s0 = b.Ships[(int)_who]; Sk(b).Fling(k0, 0, 8, SeaSky.Job.Home, new Vector3(s0.P.X + 3000, 1500, s0.P.Z - 6000), 0); } int who = (int)_who; if (_min == 4) { Clean(b); b.Sys.Air.Wing(new SeaOrder { C = SeaCmd.Launch, Ship = who, Wing = 0, Arg = 4, Tgt = -1, X = 3000, Z = -8000, Fac = b.Ships[who].Fac }); } Step(b, _from); string last = ""; Step(b, _to - _from, q => { var k = Sk(q)._dk[who]; var m = k.Mov > 0 && q.Planes.Find(k.Mov) is >= 0 and var i ? q.Planes.A[i] : default; string now = $"模式{k.Mode} 挪{k.Mov}→{k.Then}/{k.MovCell} " + string.Join(' ', Enumerable.Range(0, q.Planes.N).Where(j => q.Planes.A[j].Home == who && !q.Planes.A[j].Dead && q.Planes.A[j].S == PlaneS.Taxi).Select(j => $"{q.Planes.A[j].Id}:{q.Planes.A[j].Leg}")) + " 梯" + string.Join(',', k.L.Select(l => l.St)); if (now != last) Say($"{q.T:0.0} {now}  步{k.MovN} 位{m.DeckP.X:0},{m.DeckP.Z:0} 忙{q.Ships[who].Air.Busy:0} 速 {q.Ships[who].Vel.Length():0.0}"); last = now; }); for (int j = 0; j < b.Planes.N; j++) { ref var c = ref b.Planes.A[j]; if (c.Home == who && c.S is PlaneS.Deck or PlaneS.Taxi) Say($"{c.Id} {b.Db.Planes[c.Def].Name} {c.S}/{c.Leg} 格{c.Cell} 队{c.Wing} {c.DeckP.X:0.0},{c.DeckP.Z:0.0}"); }
    }
    // 把甲板画出来（字符图，船头朝右）：seaairtest plan kind=za_nim。# 舰岛 L 升降机 ~ 着舰跑道 c 弹射器 数字 停机位
    static void Plan0()
    {
        foreach (string key in _arg.Split(','))
        {
            SeaParts.Stubs = ""; var t = SeaDb.Get.Ship[key]; string era = t.Eras[0]; var b = Clean(Lay(era, null, new At(0, key, 0, 0), new At(1, key, 0, 60000))); var sk = Sk(b); var k = sk._dk[0]; var f = k.D; Say($"{t.Name} 甲板 {k.Z0:0}..{k.Z1:0} 前线{k.Front:0} 阻拦{k.Barrier:0} 停机位 {k.C.Length}（后 {k.C.Count(q => q.Aft)} 前 {k.C.Count(q => q.Fore)}）跑道 {k.RunX:0.0} 斜 {k.LandDir:0.00} 着舰 {k.Touch.X:0.0},{k.Touch.Z:0} 停 {k.Stop:0} 条 [{string.Join(' ', f.Strip.Select(q => q.ToString("0.0")))}] 半长 {k.HalfL:0.0} 半宽 {k.HalfW:0.0}");
            foreach (var l in f.Lifts) Say($"  升降机 {l.X:0.0},{l.Z:0.0} 半 {l.HalfX:0.0}×{l.HalfZ:0.0}"); foreach (var c in k.K) Say($"  弹射器 {c.D.P.X:0.0},{c.D.P.Z:0.0} 朝 {c.D.Dir:0.00} 长 {c.D.Len:0}"); foreach (var r in f.Blocks) Say($"  挡 x {r.X0:0.0}..{r.X1:0.0} z {r.Z0:0.0}..{r.Z1:0.0}");
            for (float x = 42; x >= -42; x -= 2.5f) { var line = new System.Text.StringBuilder(); bool any = false; for (float z = k.Z0; z <= k.Z1; z += 1.6f) { char ch = ' '; if (x < f.Left(z) && x > -f.Right(z)) { ch = '.'; any = true; if (sk.OnStrip(k, x, z, 0)) ch = '~'; foreach (var c in k.K) if (SeaSky.Box(x, z, 0, .1f, .1f, c.D.P.X + MathF.Sin(c.D.Dir) * c.D.Len * .5f, c.D.P.Z + MathF.Cos(c.D.Dir) * c.D.Len * .5f, c.D.Dir, c.D.Len * .5f, 1.3f)) ch = 'c'; foreach (var l in f.Lifts) if (MathF.Abs(x - l.X) < l.HalfX && MathF.Abs(z - l.Z) < l.HalfZ) ch = 'L'; for (int i = 0; i < k.C.Length; i++) if (SeaSky.Box(x, z, 0, .1f, .1f, k.C[i].X, k.C[i].Z, k.C[i].D, k.HalfL, k.HalfW)) ch = (char)('0' + i % 10); foreach (var r in f.Blocks) if (x > r.X0 && x < r.X1 && z > r.Z0 && z < r.Z1) ch = '#'; } line.Append(ch); } if (any) Say("|" + line); }
        }
    }
    static SeaBattle Duel()
    {
        var (a0, a1, era) = _arg switch { "c6" => ("va_kit", "vb_ark", "c6"), "c8" => ("za_nim", "zr_kie", "c8"), "h" => ("zb_inv", "zb_her", "c8"), _ when _arg != null && _arg.Contains('/') => (_arg.Split('/')[0], _arg.Split('/')[1], SeaDb.Get.Ship[_arg.Split('/')[0]].Eras[0]), _ => ("xj_sho", "xu_yor", "w2") }; SeaParts.Stubs = ""; var b = NoGuns(Lay(era, null, new At(0, a0, 0, -_sep / 2, 0, 12), new At(1, a1, 0, _sep / 2, C.PI, 12))); foreach (var s in b.Ships) { s.Plan.Fly = true; s.Plan.Act = Act.Launch; s.Plan.Dir = s.P.Dir; s.Plan.Speed = 14; } return b;
    }
    static void Probe()
    {
        var b = Duel(); var ev = new SortedDictionary<EvT, int>(); var keep = new List<Ev>(); var sw = Stopwatch.StartNew(); string bad = null; double most = 0; var one = new Stopwatch();
        foreach (var k in Sk(b)._dk) if (k != null) Say($"{k.S.Name} 甲板 {k.Z0:0}..{k.Z1:0} 前线{k.Front:0} 阻拦{k.Barrier:0} 停机位 {k.C.Length}（后 {k.C.Count(q => q.Aft)} 前 {k.C.Count(q => q.Fore)}）升降机 {k.L.Length} 弹射器 {k.K.Length} 跑道偏 {k.RunX:0.0} 斜 {k.LandDir:0.00} 半长 {k.HalfL:0.0} 半宽 {k.HalfW:0.0} 着舰 {k.Touch.X:0},{k.Touch.Z:0} 停 {k.Stop:0}");
        for (int m = 0; m < _min; m++)
        {
            keep.Clear(); Step(b, 60, q => bad ??= DeckBad(q), keep); foreach (var e in keep) { ev[e.T] = ev.GetValueOrDefault(e.T) + 1; if (e.T is EvT.Msg) Say($"{e.Time:0} {e.S}"); } string L(int i) { var k = Sk(b)._dk[i]; var st = new SortedDictionary<PlaneS, int>(); for (int j = 0; j < b.Planes.N; j++) { ref var c = ref b.Planes.A[j]; if (!c.Dead && c.Home == i) st[c.S] = st.GetValueOrDefault(c.S) + 1; } return $"{b.Ships[i].Name} 模式{k.Mode} 叫{k.Ask} [{string.Join(' ', k.G.Select(g => $"备{g.Ready}整{g.RestN}没{g.Lost}"))}] {string.Join(' ', st.Select(q => $"{q.Key}{q.Value}"))} 战力{b.Ships[i].Str:0.00} 甲板伤{b.Ships[i].Air.Hurt:0.00}"; }
            Say($"{b.T / 60:0}分 {L(0)}"); Say($"     {L(1)}"); if (b.Over) break;
        }
        Say(string.Join(' ', ev.Select(q => $"{q.Key}:{q.Value}"))); Say($"每步 {sw.Elapsed.TotalMilliseconds / b.Tick:0.000} 毫秒"); foreach (var s in b.Ships) Say($"{s.Name} 放 {s.Air.Launch} 收 {s.Air.Land} 没了 {s.Air.Lost} 横倾 {s.F.List:0.00} 火 {s.W.Fire:0.00}"); foreach (var w in Sk(b).WingList) if (w.Live) Say($"队{w.Id} 家{w.Home} {b.Db.Planes[w.Def].Name} {w.Do} 架{w.N} 天上{w.Up} 等{w.Ask} 弹{w.Load} 走{w.Go} 目标{w.Tgt}"); Ok(bad == null, bad); _ = most; _ = one;
    }
}
