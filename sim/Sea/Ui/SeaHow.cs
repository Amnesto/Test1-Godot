using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim.Sea;

// “怎么操作”和开场的引导：场上有什么船就说什么。话在 text_ui.json，这里只管什么时候说
public static class SeaHow
{
    public static readonly (string k, string v)[] Keys = [("左键", "选船，拖动框选，Shift 或 Ctrl 加减选，双击镜头跟着它走"), ("右键", "点海面航行，点敌舰去打；按住拖动能定到了以后船头朝哪"), ("空格", "暂停和继续。停着照样能下令"), ("+ −", "快一档、慢一档：1、5、10、20、30 倍"), ("W A S D", "移动镜头，按住 Shift 快些"), ("Q E", "转镜头"), ("滚轮、PageUp PageDown", "拉近拉远"), ("按住中键", "自由转动镜头"), ("Tab", "看下一条船，Shift+Tab 上一条"), ("Ctrl+A", "选中全舰队"), ("1 到 9", "选第几队，连按两下镜头过去；Shift+数字也行"), ("Ctrl+1 到 9", "把选中的船编进第几队，没有就新编一队"), ("Esc", "取消点目标；松开跟随；清空选择"), ("F1、F10", "这一页、设置")];
    public static readonly (string k, string v)[] Orders = [.. SeaBtns.All.Select(d => (d.Hot, $"{d.Name}：{d.Tip}"))]; public static readonly (string k, string v)[] Wings = [.. SeaBtns.Wing.Select(d => (d.Hot, $"{d.Name}：{d.Tip}"))];
    // 和陆战不一样的键，单独说一遍
    public const string Differ = "和陆战不同的键：Y 是放烟幕（陆战是跟随），H 是下潜和上浮（陆战是看屋里），数字键直接选编队，倍速是 1、5、10、20、30。选中机群时 F X G J 归机群用。";

    static bool Any(IReadOnlyList<SeaShip> L, Func<ShipType, bool> f) { foreach (var s in L) if (f(s.T)) return true; return false; }
    static bool Kit(IReadOnlyList<SeaShip> L, Func<SeaShip, bool> f) { foreach (var s in L) if (f(s)) return true; return false; }
    // 有指挥仪、还没有高炮的炮舰；高炮和雷达炮瞄都有、还没有导弹的；导弹贴着海面飞的；防空导弹够得着低处的
    static bool Big(SeaShip s) => s.K.Director && !SeaShop.Ww2(s.T); static bool Mid(SeaShip s) => SeaShop.Ww2(s.T) && !SeaShop.Cold(s.T); static bool Skim(ShipType t) => t.Ssm.Any(m => SeaDb.Get.Msl[m.Key].Cruise < 40); static bool LowSam(ShipType t) => t.Sam.Any(m => SeaDb.Get.Msl[m.Key].FloorY < 30);
    // 说明分成几节，每节几段（标题，正文）。跨年代同场时会很长，所以界面能折起来
    public static List<(string sec, List<(string t, string s)> p)> Help(IReadOnlyList<SeaShip> L, bool many)
    {
        var o = new List<(string, List<(string, string)>)>(); List<(string, string)> P = null; void Sec(string n) { P = []; o.Add((n, P)); } void Put(string title, string key) { string s = SeaTxt.W(key); if (s != "") P.Add((title, s)); }
        bool old = Any(L, SeaShop.Old), gun = Any(L, t => SeaShop.Guns(t) > 0), ww = Kit(L, Big), w2 = Kit(L, Mid), cold = Any(L, SeaShop.Cold);
        Sec("先看这些"); Put("倍速", "how.倍速"); Put("你不管的船", "how.你不管的船"); Put("误差圈", "how.误差圈"); Put("夜里", "how.夜里"); Put("浅水", "how.浅水"); Put("损管", "how.损管"); if (many) Put("几个年代同场", "how.跨年代");
        if (gun || cold) { Sec("火炮和炮战"); if (gun) { Put("白色扇面", "how.白色扇面"); if (Any(L, t => t.Bats.Length > 0)) Put("瞄哪里、打什么弹", "how.瞄哪里"); if (Any(L, t => t.Armour.Any(p => !SeaDb.Get.Steels[p.Steel].Wood))) Put("装甲", "how.装甲"); if (Kit(L, s => Big(s) && SeaShop.Guns(s.T) > 0)) Put("炮战", "how.炮战.ww"); if (w2) Put("炮战", "how.炮战.w2"); if (cold && Any(L, t => SeaShop.Cold(t) && SeaShop.Guns(t) > 0)) Put("舰炮", "how.舰炮"); } if (P.Count == 0) o.RemoveAt(o.Count - 1); }
        if (old)
        {
            Sec("没有火炮的船"); Put("弓弩", "how.弓弩"); if (Any(L, t => SeaShop.Old(t) && t.RamK > 0)) Put("撞角", "how.撞角.old"); if (Any(L, t => t.Corvus)) Put("乌鸦吊桥", "how.乌鸦吊桥"); Put("跳帮", "how.跳帮"); if (Any(L, t => SeaShop.Old(t) && t.Mounts.Length > 0)) Put("弩炮和抛机", "how.弩炮和抛机"); if (Any(L, t => t.FireShip)) Put("火船", "how.火船"); Put("着火", "how.着火"); if (Any(L, t => SeaShop.Old(t) && SeaShop.Oars(t))) Put("桨船", "how.桨船.old"); if (Any(L, t => SeaShop.Old(t) && SeaShop.Sails(t))) Put("帆船", "how.帆船"); if (Any(L, t => SeaShop.Old(t) && t.High)) Put("橡木厚壳船", "how.橡木厚壳船"); Put("投降", "how.投降.old");
        }
        bool sail = Any(L, t => !SeaShop.Old(t) && SeaShop.Sails(t)), oar = Any(L, t => !SeaShop.Old(t) && SeaShop.Oars(t)); if (sail || oar)
        {
            Sec("风帆和桨"); if (sail) Put("风帆船", "how.风帆船"); if (Any(L, t => !SeaShop.Old(t) && SeaShop.Oars(t) && t.L >= 20)) Put("桨船", "how.桨船.gun"); if (Any(L, t => !SeaShop.Old(t) && SeaShop.Oars(t) && t.L < 20)) Put("独木舟和小早", "how.独木舟和小早"); Put("接舷", "how.接舷"); Put("投降", "how.投降.gun");
        }
        if (Any(L, t => SeaShop.Powered(t) && !SeaShop.Cold(t))) { Sec("蒸汽和轮机"); Put("蒸汽船", "how.蒸汽船"); if (Any(L, t => t.RamK > 0 && SeaShop.Powered(t))) Put("撞角", "how.撞角.gun"); if (Any(L, t => t.Dd && !SeaShop.Cold(t))) Put("驱逐舰", "how.驱逐舰"); if (Any(L, t => SeaShop.TorpBoat(t) && !SeaShop.Cold(t) && t.L >= 20) && (ww || w2)) Put("鱼雷快艇", "how.鱼雷快艇"); if (Any(L, t => SeaShop.TorpBoat(t) && !SeaShop.Cold(t) && t.L < 20) && (ww || w2)) Put("MAS 快艇", "how.MAS 快艇"); if (ww || w2 || cold) Put("不降旗", w2 ? "how.不降旗.w2" : ww ? "how.不降旗.ww" : "how.不降旗.c6"); }
        if (Any(L, t => t.Torp != null && t.Torps > 0) || Any(L, t => t.Sub)) { Sec("鱼雷和潜艇"); if (Any(L, t => t.Torp != null)) Put("鱼雷", w2 ? "how.鱼雷.w2" : ww ? "how.鱼雷.ww" : cold ? "how.鱼雷.c6" : "how.鱼雷.gun"); if (Any(L, t => t.Sub && !SeaShop.Cold(t))) Put("潜艇", "how.潜艇.ww"); if (Any(L, t => t.Sub && SeaShop.Cold(t))) Put("核潜艇", Any(L, t => t.Sub && t.Nuke && t.Noise < 1) ? "how.潜艇.c8" : "how.潜艇.c6"); if (Any(L, t => t.Sub)) Put("反潜", cold ? "how.反潜.c6" : w2 ? "how.反潜.w2" : "how.反潜.ww"); }
        if (Any(L, t => t.Air.Length > 0)) { Sec("舰载机"); Put("航空母舰", Any(L, t => t.Carrier && SeaShop.Cold(t)) ? "how.航空母舰.c6" : "how.航空母舰.ww"); Put("机群单独指挥", "how.机群单独指挥"); if (w2) { Put("飞机", "how.飞机"); Put("防空", "how.防空"); } }
        if (Any(L, SeaShop.Missile)) { Sec("导弹"); if (Any(L, t => t.Ssm.Length > 0)) Put("反舰导弹", Any(L, Skim) ? "how.反舰导弹.c8" : "how.反舰导弹.c6"); if (Any(L, t => t.Sam.Length > 0)) Put("舰空导弹", Any(L, LowSam) ? "how.舰空导弹.c8" : "how.舰空导弹.c6"); if (Any(L, t => t.Ciw.Length > 0 || t.Chaff > 0)) Put("最后一关", "how.最后一关"); }
        return o;
    }

    // ---- 引导：一步一句。Until 是哪件事做了就过；没有的过一阵子自己过（仗里的秒数） ----
    public enum Until : byte { Pick, Order, Start, Time }
    public static List<(string s, Until u, float t)> Coach(IReadOnlyList<SeaShip> mine, IReadOnlyList<SeaShip> foes, bool scene)
    {
        var L = new List<(string, Until, float)>(); void T(string key, float t = 480) { string s = SeaTxt.W(key); if (s != "") L.Add((s, Until.Time, t)); }
        L.Add((SeaTxt.W(scene ? "TUT.0" : "tut.pick"), Until.Pick, 0)); L.Add((SeaTxt.W(scene ? "TUT.1" : "tut.order"), Until.Order, 480)); L.Add((SeaTxt.W(scene ? "TUT.2" : "tut.start"), Until.Start, 0)); if (scene) { T("TUT.3"); T("TUT.4", 600); T("TUT.5", 600); return L; }
        bool Me(Func<ShipType, bool> f) => Any(mine, f); bool Him(Func<ShipType, bool> f) => Any(foes, f); bool ww = Kit(mine, s => s.K.Director) || Any(mine, SeaShop.Ww2);
        if (Me(SeaBtns.Arrows)) T("tut.bow"); if (Me(t => SeaShop.Old(t) && t.RamK > 0)) T("tut.ram"); if (Me(t => t.FireShip)) T("tut.fireship"); if (Me(t => t.Corvus)) T("tut.corvus"); if (Me(t => SeaShop.Old(t) && t.Marines > 0 && t.RamK <= 0)) T("tut.board");
        if (Me(t => SeaShop.Guns(t) > 0 && !SeaShop.Cold(t))) T("tut.guns"); if (Me(t => !SeaShop.Old(t) && SeaShop.Oars(t) && t.L < 20)) T("tut.boat"); else if (Me(t => !SeaShop.Old(t) && SeaShop.Oars(t))) T("tut.oar"); if (Me(SeaShop.Sails)) T("tut.sail"); if (Me(t => t.RamK > 0 && SeaShop.Powered(t) && !ww)) T("tut.steamram");
        if (Me(t => t.Carrier)) { T("tut.carrier"); T("tut.wing"); if (Me(t => t.Carrier && SeaShop.Cold(t))) T("tut.jet"); } if (Me(t => SeaShop.Ww2(t) && !SeaShop.Cold(t) && t.Aa > 0) && Him(t => t.Carrier)) T("tut.aa"); if (Me(t => SeaShop.TorpBoat(t) && !SeaShop.Cold(t) && !ww)) T("tut.torpboat"); if (Me(t => t.Disp > 15000 && t.Armour.Length > 0 && SeaShop.Guns(t) > 0 && ww && !SeaShop.Cold(t))) T(Kit(mine, Mid) ? "tut.armour2" : "tut.armour");
        if (Me(t => t.Dd && !SeaShop.Cold(t))) T("tut.destroyer"); if (Me(t => t.Sub && !SeaShop.Cold(t))) T("tut.sub"); if (Me(t => t.Charges > 0 && !SeaShop.Cold(t)) && Him(t => t.Sub)) T("tut.antisub"); if (Me(t => t.Ssm.Length > 0)) T("tut.ssm"); if (Him(t => t.Ssm.Length > 0)) T(Me(t => t.Sam.Length > 0) ? "tut.sam" : "tut.nosam"); if (Me(t => t.Air.Any(a => a.Role == 3))) T("tut.heli"); if (Me(t => t.Sub && SeaShop.Cold(t))) T("tut.nuke"); if (Me(SeaShop.Cold) && Him(t => t.Sub)) T("tut.asw"); if (Me(t => SeaShop.Cold(t) && SeaShop.TorpBoat(t))) T("tut.fast"); return L;
    }
}
