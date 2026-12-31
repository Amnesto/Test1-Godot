using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 给船和机群下命令。几条船怎么分工由 SeaOrders.Split 定，这里管按钮、点目标、说一句为什么不行
public sealed partial class SeaPlay
{
    readonly List<int> _mine = []; readonly List<SeaOrder> _give = []; readonly List<SeaShip> _selS = []; public (float x, float z, double t, bool foe) Mark_ = (0, 0, -9, false);
    // 选中的船按卡片的次序排。每帧排一次；同一帧里刚改了选择就下令，下令前再排一次
    void Row() { SelL.Clear(); if (!Obs) foreach (var i in Groups.Order) if (Sel.Contains(i)) SelL.Add(i); foreach (int i in Sel) if (!SelL.Contains(i)) SelL.Add(i); }
    public IReadOnlyList<SeaShip> SelShips() { if (SelL.Count != Sel.Count || !SelL.TrueForAll(Sel.Contains)) Row(); _selS.Clear(); foreach (int i in SelL) if (Obs || Mine(i)) _selS.Add(S.Ships[i]); if (_selS.Count == 0) foreach (int i in Sel) if (Obs || Mine(i)) _selS.Add(S.Ships[i]); return _selS; }
    public void Give(SeaOrder o) => Give(o, null);
    void Give(SeaOrder o, Func<SeaShip, bool> ok) { _mine.Clear(); _give.Clear(); foreach (var s in SelShips()) if (Mine(s.Id) && (ok == null || ok(s))) _mine.Add(s.Id); if (_mine.Count == 0) return; SeaOrders.Split(S.B, S.Ships, S.Map, (byte)Me, _mine, o, _give); foreach (var q in _give) S.Host.Order(q); }
    void Ping(float x, float z, bool foe) => Mark_ = (x, z, Now, foe);

    public void Sail(Vector3 p, bool hasDir, float dir)
    {
        if (Sel.Count == 0) return; if (S.Map.Depth(p.X, p.Z) <= 0) { Once("land", 4, "那里是陆地", ' '); return; } var o = new SeaOrder { C = SeaCmd.Go, Tgt = -1, Wing = -1, X = p.X, Z = p.Z, HasDir = hasDir, Dir = dir }; Give(o); Did("order"); Ping(p.X, p.Z, false); float dr = 0; foreach (var s in SelShips()) dr = MathF.Max(dr, s.T.Dr); if (S.Map.Depth(p.X, p.Z) < dr + 1) Once("shal", 6, $"那里水浅（{S.Map.Depth(p.X, p.Z):0} 米），吃水深的船只能停在外面", ' ');
    }
    // 右键打：潜在水下打不着的、知道打不动的先说一声，命令照下
    public void Attack(int u) { Give(new SeaOrder { C = SeaCmd.Attack, Tgt = u, Wing = -1 }); Did("order"); ref var c = ref Know(u); if (Spot(u, out float x, out float z)) Ping(x, z, true); if (c.Sub && !SelShips().Any(s => s.T.Charges > 0 || s.T.Torp != null || s.T.Air.Length > 0)) Once("sub", 8, "它潜在水下，选中的船没有能打它的家伙", 'b'); }
    void Aim(SeaBtn b, int u)
    {
        if (Spot(u, out float x, out float z)) Ping(x, z, true); Did("order"); switch (b)
        {
            case SeaBtn.Board: Give(new SeaOrder { C = SeaCmd.Board, Tgt = u, Wing = -1 }); break; case SeaBtn.Ram: Give(new SeaOrder { C = SeaCmd.Ram, Tgt = u, Wing = -1 }); break;
            case SeaBtn.TorpGo: Give(new SeaOrder { C = SeaCmd.Torp, Arg = 0, Tgt = u, Wing = -1 }, s => SeaBtns.Can(SeaBtn.TorpGo, s.T, s.K)); break;
        }
    }
    public void Do(SeaBtn b)
    {
        if (b == SeaBtn.Under) { UnderKey(); Hud.Dirty(); return; } var L = SelShips(); if (Obs || L.Count == 0 || !SeaBtns.Shown(b, L, Rig.Under)) return; Hud.Dirty(); switch (b)
        {
            case SeaBtn.Board: case SeaBtn.Ram: case SeaBtn.TorpGo: Mode = Mode == b ? null : b; if (Mode != null) Once("aim" + b, 4, b == SeaBtn.Board ? "再点一条敌舰，靠上去夺" : b == SeaBtn.Ram ? "再点一条敌舰，撞过去" : "再点一条敌舰，朝它放鱼雷", ' '); return;
            case SeaBtn.Line: Column(); return;
            case SeaBtn.Recall: foreach (var s in L) if (s.T.Air.Length > 0) S.Host.Order(new SeaOrder { C = SeaCmd.Recall, Fac = (byte)Me, Ship = s.Id, Tgt = -1, Wing = -1 }); break;
            case SeaBtn.Free: case SeaBtn.Stop: case SeaBtn.Flee: case SeaBtn.Sail: Give(SeaBtns.Next(b, L, S.B)); break; default: Give(SeaBtns.Next(b, L, S.B), s => SeaBtns.Can(b, s.T, s.K)); break;
        }
        Did("order"); Mode = null;
    }
    // 排成纵队：第一条照旧，后面一条跟一条。都在一个队里按卡片次序，不然按平均航向谁在前面谁领头
    void Column()
    {
        var L = SelShips().Where(s => Mine(s.Id)).Select(s => s.Id).ToList(); if (L.Count < 2) { Once("line", 3, "多选几条船，才排得成纵队", ' '); return; } var g = Groups.Of(L[0]); if (g == null || !L.All(g.Ids.Contains)) { float sx = 0, sz = 0; foreach (int i in L) { var (s, c) = MathF.SinCos(S.B.S[i].P.Dir); sx += s; sz += c; } L = [.. L.OrderByDescending(i => S.B.S[i].P.X * sx + S.B.S[i].P.Z * sz)]; }
        for (int i = 1; i < L.Count; i++) S.Host.Order(new SeaOrder { C = SeaCmd.Follow, Fac = (byte)Me, Ship = L[i], Tgt = L[i - 1], Wing = -1 }); Did("order"); Msg($"{L.Count} 条船排成纵队，{SeaTxt.Nm(S.Ships[L[0]])} 领头", ' ', L[0]);
    }

    // ---- 机群 ----
    SeaOrder W(SeaCmd c, int wing, int tgt = -1) => new() { C = c, Fac = (byte)Me, Wing = wing, Ship = -1, Tgt = tgt }; void Nope(string k, string alt) => Once("nope" + k, 3, SeaTxt.W("NOPE." + k, alt), 'b');
    public void Do(WingBtn b)
    {
        if (Obs) return; if (SelH.Count > 0) { foreach (var (s, _) in SelH) S.Host.Order(b == WingBtn.Free ? new SeaOrder { C = SeaCmd.Fly, Fac = (byte)Me, Ship = s, Arg = 1, Tgt = -1, Wing = -1 } : new SeaOrder { C = SeaCmd.Fly, Fac = (byte)Me, Ship = s, Arg = 0, Tgt = -1, Wing = -1 }); return; }
        foreach (int w in SelW) { int k = FindWing(Me, w); if (k < 0) continue; ref var q = ref Wings[k]; if (b == WingBtn.Guard) S.Host.Order(W(SeaCmd.WingGuard, w, q.Home)); else S.Host.Order(W(b switch { WingBtn.Hold => SeaCmd.WingHold, WingBtn.Home => SeaCmd.WingHome, _ => SeaCmd.WingFree }, w)); } Did("order"); Hud.Dirty();
    }
    // 机群右键：foe 点着的船，fw 点着的机群，p 海面上的点。机库里待命的立刻起飞
    void WingTo(int ship, int fw, Vector3? p)
    {
        bool foe = ship >= 0 && Enemy(ship), sub = foe && Know(ship).Sub && (S.B.S[ship].Depth > 5 || !S.Seen[ship]); bool any = false, night = S.Env.Night > .7f; Vector3 at = ship >= 0 && Spot(ship, out float sx, out float sz) ? new Vector3(sx, 0, sz) : fw >= 0 ? Wings[fw].C : p ?? default; if (ship < 0 && fw < 0 && p == null) return;
        foreach (int w in SelW)
        {
            int k = FindWing(Me, w); if (k < 0) continue; ref var q = ref Wings[k]; if (q.S is PlaneS.Land or PlaneS.Circle) { Nope("land", "这一队正在降落"); continue; } if (q.S == PlaneS.Home && q.Fuel < 600) { Nope("fuel", "油快用完了，得先回舰"); continue; }
            if (fw >= 0 && Wings[fw].Fac != Me && !S.Mate(Wings[fw].Fac)) { if (q.Role != 0) { Nope("bomber", "轰炸机、鱼雷机打不了天上的飞机，派战斗机去"); continue; } if (q.Ammo <= 0) { Nope("dry", "子弹打光了，先让它们回舰补充"); continue; } S.Host.Order(W(SeaCmd.WingAir, w, Wings[fw].Lead)); any = true; }
            else if (foe) { if (q.Role == 0) { var o = W(SeaCmd.WingPatrol, w); o.X = at.X; o.Z = at.Z; S.Host.Order(o); any = true; continue; } if (sub && q.Role != 3) { Nope("sub", "潜艇潜在水下，飞机打不着"); continue; } if (q.Load <= 0) { Nope("empty", "弹已经投完了，先让它们回舰装弹"); continue; } S.Host.Order(W(SeaCmd.WingHit, w, ship)); any = true; }
            else if (ship >= 0) { S.Host.Order(W(SeaCmd.WingGuard, w, ship)); any = true; } else { var o = W(SeaCmd.WingPatrol, w); o.X = at.X; o.Z = at.Z; S.Host.Order(o); any = true; }
        }
        foreach (var (s, role) in SelH)
        {
            var T = S.Ships[s].T; if (!Mine(s)) continue; if (S.B.S[s].DeckHurt > .95f) { Nope("deck", "飞行甲板坏了，飞不起来"); continue; } int def = T.Air.Where(a => a.Role == role).Select(a => S.Db.Plane[a.Plane].Id).FirstOrDefault(-1); if (def < 0) continue; if (night && !S.Db.Planes[def].Night && !S.Db.Planes[def].Heli) { Nope("night", "夜里这种飞机起降不了"); continue; } Hangar.TryGetValue((s, role), out var h); if (h.ready <= 0) { Nope("none", "机库里没有装好弹的"); continue; } if (foe && sub && role != 3) { Nope("sub", "潜艇潜在水下，飞机打不着"); continue; }
            S.Host.Order(new SeaOrder { C = SeaCmd.Launch, Fac = (byte)Me, Ship = s, Wing = role, Arg = (byte)Math.Min(h.ready, 255), Tgt = foe && role != 0 ? ship : -1, X = at.X, Z = at.Z }); any = true;
        }
        if (any) { Did("order"); Did("wing"); Ping(at.X, at.Z, foe); }
    }
}
