using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim.Sea;

// 特拉法加：1805 年 10 月 21 日 11:45 到 17:00。船、舰长、手艺、斗志、站位照 data/sea/db.json 的 TRAF；谁冲哪条船照下面的表。只有这个剧本不归一般的司令管
// 剧本里这条船这会儿照哪句话做：Line 保持战列；Col 跟着前船；Break 从那条船的船尾后面穿过去；Close 穿过去以后贴着它打；Wear 掉头回援；Slip 掉头溜走；Watch 守在旗舰旁边看信号
public enum Part : byte { None, Line, Col, Break, Close, Wear, Slip, Watch }
public sealed partial class ShipSetup { public Part Part; public short Aim = -1, Lead = -1; public float Volley, Off; public bool Van, Sly, Chief; }   // Aim 冲敌方第几条（那一方里的次序）；Lead 跟着本方第几条；Volley 火枪手多得出名的几倍；Off 从船尾后面多远穿；Van 前卫；Sly 当年溜走的那几条；Chief 接过指挥发撤退信号的那条
public static partial class SeaSkirmish
{
    // 英国 27 条各冲联合舰队第几条（从北往南数，0 起），跟着谁。先是上风纵队，再是下风纵队
    static readonly (string who, int aim, string lead)[] Attack = [("Victory", 11, null), ("Temeraire", 14, "Victory"), ("Neptune", 11, "Temeraire"), ("Leviathan", 10, "Neptune"), ("Conqueror", 11, "Leviathan"), ("Britannia", 10, "Conqueror"), ("Agamemnon", 10, "Britannia"), ("Ajax", 9, "Agamemnon"), ("Orion", 2, "Ajax"), ("Minotaur", 8, "Orion"), ("Spartiate", 8, "Minotaur"),
        ("Royal Sovereign", 17, null), ("Belleisle", 18, "Royal Sovereign"), ("Mars", 19, "Belleisle"), ("Tonnant", 20, "Mars"), ("Bellerophon", 21, "Tonnant"), ("Colossus", 23, "Bellerophon"), ("Achille", 25, "Colossus"), ("Dreadnought", 29, "Achille"), ("Polyphemus", 28, "Dreadnought"), ("Revenge", 30, "Polyphemus"), ("Swiftsure", 27, "Revenge"), ("Defiance", 29, "Swiftsure"), ("Thunderer", 31, "Defiance"), ("Defence", 30, "Thunderer"), ("Prince", 31, "Defence")];
    static readonly string[] Slipped = ["Formidable", "Scipion", "Duguay-Trouin", "Mont-Blanc"], Turned = ["San Agustín", "Héros"];
    const float Shift = -3500;                                                                     // 整个战场往西挪：海图上的岸离中间只有五公里，当年离岸有二十公里，别让伤船一个下午就漂上岸

    static partial void ScenarioX(Options o, ref SeaSetup s)
    {
        if (o.Scenario != "trafalgar" || !SeaDb.Get.Real) return; JsonElement T; using (var j = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Paths.Data, "sea", "db.json")))) T = j.RootElement.GetProperty("TRAF").Clone();
        var w = J.E(T, "wind"); var sw = J.E(T, "swell"); float wd = SeaM.Compass(J.F(w, "from")) + C.PI, wv = J.F(w, "kn") * SeaC.Knot; var map = SeaDb.Get.Maps.First(m => m.Year == 1805 && Array.IndexOf(m.Eras, "nap") >= 0); var b = new SeaSetup { Map = map.Key, Title = J.S(T, "title"), Seed = o.Seed, R = 12500, Hour = J.F(T, "t0") / 3600, Limit = J.F(T, "t1") - J.F(T, "t0"), Sky = map.Sky, Vis = map.Vis, Wind = new Vector3(MathF.Sin(wd) * wv, 0, MathF.Cos(wd) * wv), SwellH = J.F(sw, "h"), SwellL = J.F(sw, "L"), SwellDir = SeaM.Compass(J.F(sw, "from")) + C.PI, Scenario = true };
        var sides = o.Sides.Count == 2 ? o.Sides : [new Side { Nation = "gb", Era = "nap" }, new Side { Nation = "fr", Era = "nap" }]; int gb = sides[0].Nation == "gb" ? 0 : 1; var all = T.GetProperty("ships").EnumerateArray().ToList(); var tell = T.GetProperty("sides").EnumerateArray().ToList();
        for (int i = 0; i < 2; i++)
        {
            bool uk = i == gb; var S = sides[i]; var c = Skirmish.Palette[i % 8]; float home = SeaM.Compass(uk ? 265 : 12); var f = new SeaFleet { Nation = uk ? "gb" : "fr", Era = "nap", Name = S.Name ?? J.S(tell[uk ? 1 : 0], "name"), Form = uk ? SeaForm.Two : SeaForm.Line, Team = S.Team, Human = S.Human, Skill = S.Skill, R = c.r, G = c.g, B = c.b, HomeX = MathF.Sin(home) * b.R, HomeZ = MathF.Cos(home) * b.R, HomeDir = SeaM.Compass(uk ? 85 : 4), Groups = [.. J.Ss(tell[uk ? 1 : 0], "div"), "巡防舰"] }; b.Fleets.Add(f);
            var mine = all.Where(q => J.I(q, "side") == (uk ? 1 : 0)).OrderBy(q => J.S(q, "k") == "frig" ? 1 : 0).ThenBy(q => J.I(q, "div")).ThenBy(q => J.I(q, "li")).ToList(); int At(string en) => mine.FindIndex(q => J.S(q, "en") == en);
            for (int k = 0; k < mine.Count; k++)
            {
                var q = mine[k]; string en = J.S(q, "en"), kind = J.S(q, "k"); bool frig = kind == "frig"; var u = new ShipSetup { Type = J.S(q, "cls"), Name = J.S(q, "zh"), X = J.F(q, "x") + Shift, Z = J.F(q, "z") + 400, Dir = SeaM.Compass(J.F(q, "b")), V = uk ? .9f : .4f, Group = frig ? f.Groups.Length - 1 : J.I(q, "div"), Seat = (short)k, Job = frig ? Job.Light : Job.Line, Skill = J.F(q, "sk"), Will = J.F(q, "will"), Volley = J.F(q, "mus"), Fight = J.F(q, "brd") > 0 ? .9f : 0, As = J.S(q, "n") == "s" ? "ep" : null, Flag = en is "Victory" or "Bucentaure", Chief = en == "Príncipe de Asturias" };
                if (frig) u.Part = Part.Watch; else if (!uk) { u.Part = Part.Line; u.Lead = (short)(k - 1); u.Van = J.I(q, "div") == 0 || Turned.Contains(en); u.Sly = Slipped.Contains(en); }
                else if (kind == "solo") { u.Part = Part.Break; u.Aim = 10; u.Off = -160; } else { var p = Array.Find(Attack, a => a.who == en); u.Aim = (short)p.aim; u.Part = p.lead == null ? Part.Break : Part.Col; if (p.lead != null) u.Lead = (short)At(p.lead); } f.Ships.Add(u);
            }
        }
        s = b;
    }
}

public sealed partial class Minds
{
    struct Act1 { public Part Part; public int Aim, Lead, At; public float X, Z; }                     // At 到哪一步以后各自为战（0 还没定）；X Z 掉头去哪
    Act1[] _play; float[] _shy; bool _joined, _van, _home;                               // _shy 这条船接到战斗打响的消息以后还要愣多少秒

    // 开场照剧本派活。只在剧本里有
    void Cast()
    {
        if (!B.Setup.Scenario) return; _play = new Act1[_n]; _was = new Part[_n]; _shy = new float[_n]; foreach (var s in B.Ships) { var foe = B.Fac[s.Fac].Ships; foreach (var f in B.Fac) if (f.Team != B.Fac[s.Fac].Team) { foe = f.Ships; break; } var own = B.Fac[s.Fac].Ships; _play[s.Id] = new Act1 { Part = s.Set.Part, Aim = s.Set.Aim >= 0 ? foe[s.Set.Aim] : -1, Lead = s.Set.Lead >= 0 ? own[s.Set.Lead] : -1 }; _shy[s.Id] = s.Set.Part != Part.Line || s.Set.Van ? -1 : 480 + 840 * new Rand(B.Seed, 0, s.Id, Use.SeaMind, 6).F() * (1.6f - s.Set.Will); if (s.Set.Volley > 0) s.K.N.Volley *= s.Set.Volley; }
        foreach (var s in B.Ships) { ref var a = ref _play[s.Id]; int l = a.Part == Part.Watch ? B.Fac[s.Fac].Flag : a.Lead; if (l < 0) continue; var L = B.Ships[l]; float sn = MathF.Sin(L.P.Dir), cs = MathF.Cos(L.P.Dir), dx = s.P.X - L.P.X, dz = s.P.Z - L.P.Z; s.M.U = dx * cs - dz * sn; s.M.V = dx * sn + dz * cs; }
    }

    // 舰长照剧本做；返回假就是这会儿没有吩咐，自己打。只写自己这条船的段
    bool Script(SeaShip s, ref View e)
    {
        ref var a = ref _play[s.Id]; ref var p = ref s.Plan; ref var m = ref s.M; if (a.Part == Part.None) return false; bool tied = s.Gun.Hooks > 0; p.Tgt = e.Tgt; p.Mate = -1;
        if (s.Set.Will < 1 && a.Part <= Part.Line && s.Men.Stress > .72f * s.K.N.Will * s.K.N.Heart && e.ND > 90 && !tied && B.Rng(s.Id, Use.SeaMind, 7).P(.0125f)) { m.Quit = true; return false; } // 斗志差的，被打怕了自己走
        switch (a.Part)
        {
            case Part.Line:
                {
                    if (a.At > 0 && B.Tick > a.At || s.Str < .8f && e.ND < 350 || tied) { a.Part = Part.None; return false; } if (e.Near >= 0 && e.ND < (s.Set.Van ? 190 : 150)) { e.Tgt = p.Tgt = e.Near; e.TD = e.ND; e.TC = e.NC; Broadside(s, ref e); return true; }
                    var L = a.Lead >= 0 ? B.Ships[a.Lead] : null; if (L != null && L.Fights && s.To(L) < 1500) { Stay(s, L, m.U, m.V); p.Act = Act.Follow; } else Go(ref p, Act.Fight, SeaM.Compass(3), .3f * m.Quick); return true;
                }
            case Part.Col:
                {
                    var L = B.Ships[a.Lead]; if (!L.Fights || L.Gun.Hooks > 0 || e.ND < 520 || _was[a.Lead] is not (Part.Break or Part.Col)) { a.Part = e.ND > 260 && B.Ships[a.Aim].Fights ? Part.Break : Part.None; if (a.Part == Part.None) return false; goto case Part.Break; }
                    p.Act = Act.Follow; p.Mate = a.Lead; p.Range = 130; p.Speed = m.Quick; p.Dir = L.P.Dir; return true;
                }
            case Part.Break:
                {
                    var q = B.Ships[a.Aim]; if (!q.Fights || tied && e.ND < 60 || !B.Sys.Sense.Knows(s, a.Aim, out var c)) { a.Part = Part.None; return false; } Push(ref c); float sn = MathF.Sin(c.Dir), cs = MathF.Cos(c.Dir), dx = s.P.X - c.X, dz = s.P.Z - c.Z, left = dx * cs - dz * sn; if (left < -34) { a.Part = Part.Close; a.At = B.Tick + 9000; goto case Part.Close; } // 从敌线的左边（上风）来，过到右边就算穿过去了
                    float back = s.Set.Off != 0 ? s.Set.Off : q.H.L * .5f + 66, d = M0.Hyp(dx, dz), t = Math.Clamp(d / MathF.Max(.5f, s.Way.V), 0, 1500) * .9f, x = c.X + sn * (c.V * t - back) - cs * (d > 420 ? -70 : 20), z = c.Z + cs * (c.V * t - back) + sn * (d > 420 ? -70 : 20); Go(ref p, Act.Fight, SeaM.Head(s.P.X, s.P.Z, x, z), d > 650 ? 99 : .7f * m.Quick); p.Tgt = d < 700 ? a.Aim : e.Tgt; return true;
                }
            case Part.Close: { var q = B.Ships[a.Aim]; if (!q.Fights || B.Tick > a.At || !B.Sys.Sense.Knows(s, a.Aim, out var c)) { a.Part = Part.None; return false; } Push(ref c); float d = SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z); if (d > 700) { a.Part = Part.None; return false; } e.Tgt = p.Tgt = a.Aim; e.TC = c; e.TD = d; Broadside(s, ref e); return true; }
            case Part.Wear: case Part.Slip: if (a.Part == Part.Slip && a.At > 0) { Go(ref p, Act.Flee, SeaM.Compass(205), 99); return true; } if (SeaM.Dist(s.P.X, s.P.Z, a.X, a.Z) < 500 || e.ND < 330) { if (a.Part == Part.Slip) a.At = B.Tick; else a.Part = Part.None; } Go(ref p, Act.Go, SeaM.Head(s.P.X, s.P.Z, a.X, a.Z), 99); return true;
            default:
                {
                    int g = B.Fac[s.Own].Flag; if (g < 0 || g == s.Id) { if (e.Near >= 0) { Away(s, ref e); p.Act = Act.Go; } return true; } if (e.ND < 900) { Go(ref p, Act.Go, SeaM.Head(e.NC.X, e.NC.Z, s.P.X, s.P.Z), 99); return true; } if (e.ND > 1500 && s.Str > .6f && Rescue(s)) return true; Stay(s, B.Ships[g], m.U, m.V); p.Tgt = -1; return true;
                }
        }
    }
    Part[] _was;                                                                                 // 上一次大家各在演哪一段（并行想的时候看前船用）

    // 两边的司令：法西的战线被贴上以后各舰陆续接战；13:33 前卫掉头；丢了十三条，或者 16:06 以后丢了五条多，余下的撤往加的斯
    void Script(SeaFac f)
    {
        foreach (var q in B.Fac) if (!q.Out) { if (q != f) return; break; } var A = B.Fac[0].Ships.Length > 0 && B.Ships[B.Fac[0].Ships[0]].Set.Part == Part.Line ? B.Fac[0] : B.Fac[1]; float clock = B.Setup.Hour + B.T / 3600; bool mine = !A.Human || A.Auto;
        if (!_joined) foreach (int i in A.Ships) { var s = B.Ships[i]; if (!s.Fights || s.Set.Part != Part.Line) continue; for (int j = 0; j < _n && !_joined; j++) { var q = B.Ships[j]; if (q.Fights && B.Foe(s, q) && s.To(q) < 220) { _joined = true; foreach (int k in A.Ships) if (_shy[k] >= 0) _play[k].At = B.Tick + (int)(_shy[k] * SeaC.HZ); } } }
        if (!_van && clock > 13.55f && mine)
        {
            _van = true; int n = 0; var T = B.Ships[A.Flag >= 0 ? A.Flag : A.Ships[11]]; int say = -1; foreach (int i in A.Ships) { var s = B.Ships[i]; if (!s.Set.Van) continue; n++; ref var a = ref _play[i]; if (!s.Fights || s.Plan.ByPlayer || a.Part != Part.Line) continue; if (say < 0 || s.Set.Sly) say = i; bool sly = s.Set.Sly && B.Rng(i, Use.SeaMind, 8).P(.85f); a.Part = sly ? Part.Slip : Part.Wear; a.X = T.P.X + (sly ? -900 - n * 60 : (n - 4) * 60); a.Z = T.P.Z - (sly ? 900 : 450); a.At = 0; } if (say >= 0) B.Say(EvT.Signal, B.Ships[say].A.O, say, s: "联合舰队前卫开始掉头", fac: A.I);
        }
        int lost = 0; foreach (int i in A.Ships) { var s = B.Ships[i]; if (s.Set.Part != Part.Watch && s.S is not (SState.Ok or SState.Fled)) lost++; } if (_home || !mine || !(lost >= 13 || clock > 16.1f && lost > 5)) return; _home = true; int who = -1; foreach (int i in A.Ships) { var s = B.Ships[i]; if (!Mine(A, s)) continue; if (s.Set.Chief || who < 0) who = i; if (!s.Plan.ByPlayer && Going(s) > .3f && s.Gun.Hooks == 0) { s.M.Quit = true; _play[i].Part = Part.None; } }
        _c[A.I].Quit = true; if (who >= 0) B.Say(EvT.Signal, B.Ships[who].A.O, who, s: B.Ships[who].Set.Chief ? "格拉维纳升起信号：能动的船跟他撤往加的斯" : "联合舰队余下的船各自撤往加的斯", fac: A.I);
    }
    // 剧本自己收场：开打三小时以后，五十分钟谁也没伤到谁就散了。返回真：一般的“一刻钟没动静”不算数
    bool Curtain() { if (B.T > 10800 && (B.Tick - B.LastHarm) * DT > 3000) Finish(Ahead(.12f), "入暮，两边都收了炮"); return true; }
}
