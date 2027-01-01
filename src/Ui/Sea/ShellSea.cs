using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.Ui.Sea;
using Era.View;
using Godot;

namespace Era.Ui;

// Shell 里海战的那一半：配置页 → 载入 → 战斗 → 战报。St 不加新状态，OnSea 说明现在这一页是海战的
public partial class Shell
{
    public bool OnSea; public SeaPlay SeaPlay; public SeaLoader SeaLoad; SeaMatch _sq; Meter _sb; Label _st;
    // 海战的两个配置页。brawl：大乱斗页的海战那一格，不然是遭遇战
    public void SeaSetup(bool brawl) { try { _ = SeaDb.Get; } catch (Exception e) { GD.PushError(e.ToString()); Say(e.Message, 8); return; } OnSea = true; Dim(.80f); Swap(brawl ? new SeaBrawl(this) : new SeaPage(this), brawl ? St.Brawl : St.Skirmish); }
    // ---- 大乱斗页顶上的陆战、海战两格 ---- 几方、怎么分队、谁指挥、多难、什么颜色跟着过去，国家和配兵各存各的
    public sealed class BrawlAt { public bool Sea; } List<SeaMelee.Seat> _seats; public List<SeaMelee.Seat> TakeSeats() { var q = _seats; _seats = null; return q; }
    public Control LandSea(bool sea, Func<List<SeaMelee.Seat>> seats) { var r = Look.Seg<bool>([(false, "陆战"), (true, "海战")], sea, to => { if (to == sea) return; _seats = seats(); Prefs.SaveLast("brawl_at", new BrawlAt { Sea = to }); if (to) SeaSetup(true); else Brawl(); if (OnSea != to) _seats = null; }); r.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return r; }
    // ---- 遭遇战页顶上也是这两格 ---- 年代、双方国家、难度跟着过去；那边没有这个年代或者这两家没有船，就照那边上次的
    public sealed class MeetAt { public bool Sea; }
    public Control LandSeaMeet(bool sea, Func<(string era, string[] nat, float skill)> now)
    {
        var r = Look.Seg<bool>([(false, "陆战"), (true, "海战")], sea, to =>
        {
            if (to == sea) return; var (era, nat, skill) = now(); Prefs.SaveLast("meet_at", new MeetAt { Sea = to });
            if (to) { var c = Prefs.LoadLast<SeaMeet>("sea_meet"); bool ok = false; try { ok = nat.All(n => SeaShop.Has(n, era)); } catch (Exception e) { GD.PushError(e.ToString()); } c.Skill = skill; if (ok && (c.Era != era || !nat.SequenceEqual(c.Nat ?? []))) { if (c.Era != era) c.Map = ""; c.Era = era; c.Scene = ""; c.Nat = [.. nat]; c.ClearAllies(); c.Army = [null, null]; c.Form = [0, 0]; } Prefs.SaveLast("sea_meet", c); SeaSetup(false); }
            else { var c = Prefs.LoadLast<SkirmishCfg>("skirmish"); var N = GameDb.Get.Nat; c.Skill = skill; if (nat.All(n => N.TryGetValue(n, out var q) && q.Eras.Contains(era)) && (c.Era != era || !nat.SequenceEqual(c.Nat ?? []))) { c.Era = era; c.Nat = [.. nat]; c.ClearAllies(); c.Map = ""; c.Rule = "open"; c.Army = new Dictionary<string, int>[2]; } Prefs.SaveLast("skirmish", c); Skirm(); }
        });
        r.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return r;
    }
    // 主菜单进遭遇战、大乱斗：上次在哪一格就开哪一格
    public void SkirmLast() { if (Prefs.LoadLast<MeetAt>("meet_at").Sea) SeaSetup(false); else Skirm(); }
    public void BrawlLast() { if (Prefs.LoadLast<BrawlAt>("brawl_at").Sea) SeaSetup(true); else Brawl(); }
    public void BeginSea(SeaMatch q)
    {
        _sq = q; Quit3D(); OnSea = true; SeaLoad = new SeaLoader(M, q); SeaLoading();
    }
    void SeaLoading()
    {
        Dim(.90f); _cover.Texture = null; var s = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; var v = s.Add(new CenterContainer()).Full().Add(Look.Col(12)); float h = MathF.Min(460, Rig.Size.Y - 330); v.AddChild(Mid(Look.Text(_sq.Title, 38, null, Look.Black))); v.AddChild(Mid(Look.Text(_sq.Info(), 15, Look.Dim))); var m = v.Add(new SeaView()).Min(MathF.Min(h * 1.6f, Rig.Size.X - 80), h); m.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; m.Show(_sq.O, _sq.Cols, _sq.Scene ? _sq.Me == 0 ? ["我军", "敌军"] : ["敌军", "我军"] : [.. _sq.O.Sides.Select(q => q.Name ?? SeaShop.Short(q.Nation, q.Era))], _sq.Me);
        var g = v.Add(Mid(Look.Text(_sq.Goal, 15, Look.Body, null, true))); g.CustomMinimumSize = new Vector2(560, 0); _sb = v.Add(new Meter(3) { Col = Look.Ink }); _sb.CustomMinimumSize = new Vector2(560, 3); _sb.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _st = v.Add(Mid(Look.Text("", 13, Look.Dim))); v.AddChild(Mid(Look.Text(SeaTips[(int)(_sq.O.Seed % (uint)SeaTips.Length)], 13, Look.Note))); Swap(s, St.Loading);
    }
    static readonly string[] SeaTips = ["停着的时候照样能下命令。", "赶路用 20 倍、30 倍，打起来调慢看。", "数字键直接选第几队，连按两下镜头过去。", "右键按住拖一下，能定到了以后船头朝哪。", "双击一条船，镜头跟着它走。", "鼠标停在敌舰上，会写明哪几门炮打得着、大概几成把握。", "不下命令的船由各自的舰长打，不会傻站着。", "小地图上发亮的是浅滩，大船别往那边去。", "虚圈是只听到、只在雷达上看见的船：圈越小越准。", "船头正对着敌人的侧面，它的一舷炮都打得着你；反过来占到它的船头船尾，它几乎还不了手。"];
    // 载入时每帧叫；返回 true 表示这一帧归它管
    bool StepSea(double dt)
    {
        if (State != St.Loading || SeaLoad == null) return false; if (_drop.Count == 0) SeaLoad.Step(14); _sb.Value = SeaLoad.P; _st.Text = SeaLoad.What; if (SeaLoad.Err != null) { Say("这一仗没能打起来：" + SeaLoad.Err.Message, 8); _drop.Add(SeaLoad); SeaLoad = null; LeaveSea(false); return true; }
        if (SeaLoad.Ready) { var l = SeaLoad; SeaLoad = null; M.Sea = l.Stage; l.Stage.Lens(); Dim(0); SeaPlay = new SeaPlay(this, l); Swap(SeaPlay.Hud, St.Battle); SeaPlay.Open(); } return true;
    }
    void RebuildSea() { switch (State) { case St.Skirmish: SeaSetup(false); break; case St.Brawl: SeaSetup(true); break; case St.Loading: SeaLoading(); break; default: SeaPlay?.Rebuild(); break; } }
    void QuitSea() { if (SeaPlay != null) { SeaPlay.Close(); SeaPlay = null; } if (SeaLoad != null) { _drop.Add(SeaLoad); SeaLoad = null; } }
    void LeaveSea(bool menu) { bool br = _sq?.Brawl ?? false; Quit3D(); if (menu) Menu(); else if (_sq?.Scene == true) Hist(); else SeaSetup(br); }
    void AgainSea() { _sq.O.Seed = _sq.O.Seed * 7 + 13; BeginSea(_sq); }
    public void DropLater(ILoad l) => _drop.Add(l);
}
