using System;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHarmTest
{
    // 弗莱彻级在静水中。第一发直接炸开露天甲板，原位置第二次投射不能再撞上已消失的钢板。
    static void WeatherDeck()
    {
        var t = new Tub("xu_fle");
        var s = t.S; var h = s.H;
        var p = new Vector3(2.5f, h.DeckY(-40), -40); // 避开舰艉炮座和上层建筑
        bool Plate() => t.B.Sys.Hulls.Ray(s, p + Vector3.UnitY, p - Vector3.UnitY, out var contact) && contact.K == HitK.Deck;
        Ok(Plate(), "试验点应有完整甲板");
        var drop = new Tub("xu_fle");
        DropOnDeck(drop, p);
        drop.Go(.4f);
        Ok(drop.S.Dmg.RoofN > 0 && drop.S.Dmg.Missing(p), "实弹入舱爆炸后应撕开上方甲板");
        void Burst()
        {
            ref var a = ref t.Hurt(HarmK.Blast, 40, w: Weap.Bomb);
            a.P = p; a.Comp = (short)SeaDamage.Near(h, p); a.Flag = HarmF.Outside; a.D = 1;
            t.Step();
        }
        Burst();
        Ok(s.Dmg.RoofN == 1 && t.Ev.Any(e => e.T == EvT.DeckHit && e.F > .35f), "露天钢甲板应有破口与相应画面事件");
        Ok(!Plate() && s.Dmg.Missing(p), "原位置应能穿过破口");
        Burst();
        Ok(s.Dmg.RoofN == 1, "同一破口不能重复进水");
        t.Go(3);
        Ok(t.Water < .01f && s.Dmg.L.All(q => q.A == 0), "高处开口不能在水线处制造漏洞");
        // 水线抬到甲板上。与同吃水的完整船比较，去掉原有舱口进水。
        float Submerge(Tub v)
        {
            v.S.Dmg.Live = true;
            for (int i = 0; i < 10; i++) { v.S.F.Draft = h.Dr + p.Y + .5f; v.Step(); }
            return v.Water;
        }
        var control = new Tub("xu_fle"); control.Go(3.2f);
        float sealedWater = Submerge(control), openWater = Submerge(t);
        Console.WriteLine($"    破口半径 {s.Dmg.Roof[0].Radius:F2} 米，甲板没水后进水 {openWater:F2} 吨，完整舰同吃水 {sealedWater:F2} 吨");
        Ok(openWater > sealedWater + .5f, "破口没水后进水量应大于同吃水完整舰");
    }
}
