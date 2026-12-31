using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHarmTest
{
    // 区分贯穿、开裂、失去浮力、局部结构倒塌，不能只看最后谁赢。
    static void Impact()
    {
        var db = SeaDb.Get;
        var t = new Tub("xu_fle");
        var a = db.AmmoBy["B12_ap"];
        var pos = new Vector3(0, .32f * t.S.H.Fb, .124f * t.S.H.L);
        t.Shoot(a, 300, pos);
        t.Go(1);
        var s = t.S;
        Ok(s.Dmg.SkinN > 0 && s.Dmg.Cut.Max() > 0 && !s.F.Broken, "大口径穿薄钢板应留局部结构缺口");
        if (s.Dmg.SkinN > 0)
        {
            var b = s.Dmg.Skin[0];
            Ok(s.Dmg.ClearPath(b.P, b.Radius * .5f) && !s.Dmg.ClearPath(b.P, b.Radius * 2),
                "小弹可穿旧孔，超过旧孔直径仍要撞板");
            Ok(s.Dmg.OpenSkin(b.P, .5f * C.PI * b.Radius * b.Radius, b.Comp) == 0, "同一破口不能反复增加进水面积");
        }

        s = t.New().S;
        s.Dmg.Cut[0] = 1;
        t.Hurt(HarmK.Shock, 0);
        t.Step();
        Ok(!s.F.Broken, "仅端部失效，弯矩不足以折断船中");
        s.Dmg.Cut[SeaDmg.Bins / 2] = .99f;
        t.Hurt(HarmK.Shock, 0);
        t.Step();
        Ok(s.F.Broken, "船中截面已断，端部更大的缺口不能掩盖它");

        var wood = new Tub("b100");
        var w = wood.S;
        var p = new Vector3(w.H.HalfAt(0, 1), 1, 0);
        ref var stop = ref wood.Hurt(HarmK.Shock, 34, 12);
        stop.Flag = HarmF.Lodged; stop.D = .14f; stop.P = p; stop.V = -Vector3.UnitX;
        wood.Step();
        Ok(w.Dmg.Shell.Any && w.Tally.Holes == 0 && !w.F.Broken, "嵌入厚木会伤板，不能凭空造成通孔");

        var ship = new Tub("za_spr");
        s = ship.S;
        int[] stacks = Enumerable.Range(0, s.H.Parts.Length)
            .Where(i => s.H.Parts[i].K == 3).OrderByDescending(i => s.H.Parts[i].Half.Y).ToArray();
        Ok(stacks.Length >= 2, "受损烟囱对照需要两座烟囱");
        if (stacks.Length < 2) return;
        var front = stacks[0]; var rear = stacks[1];
        var blast = db.BurstOf(db.AmmoBy["bm_250j"].Burst);
        ship.D.Burst(s.World(new Vector3(0, s.H.Fb, s.H.L * .43f)), blast, -1, 255, Weap.Bomb, ship.B.Main);
        ship.Step();
        Ok(stacks.All(i => s.Parts[i].Down == 0), "舰首爆炸不应把远处两座烟囱一起压塌");
        ref var hit = ref ship.Hurt(HarmK.Part, 0, blast.W);
        hit.Idx = (short)front;
        hit.P = s.H.Parts[front].C;
        ship.Step();
        Ok(s.Parts[front].Down == 2 && s.Parts[rear].Down == 0, "直接摧毁一座烟囱，另一座仍应完好");
    }

    // seaharmtest audit out=shots/impact.tsv。每行一条新船，水面在 y=0。靶心错开桅杆和船体中线。
    static void Audit(string[] args)
    {
        var db = SeaDb.Get;
        string file = SeaField.Arg(args, "out", "");
        using var log = file.Length == 0 ? null : new StreamWriter(file, false, new System.Text.UTF8Encoding(true));
        log?.WriteLine("set\tship\tname\tmaterial\ttons\ttype\tammo\thullEvents\tperforations\tblast\tplanks\tbreak\twoodRemaining\tcut\tarea\tflood\tdeck\tlost\tstate");
        int runs = 0, misses = 0;
        void Check(Tub t, string set, string k, Weap w)
        {
            t.Go(1);
            var s = t.S;
            int hit = t.Count(EvT.HullHit) + t.Count(EvT.ShipHole) + t.Count(EvT.DeckHit);
            float cut = s.Dmg.Cut.Max();
            Ok(float.IsFinite(s.F.Draft + s.F.List + s.F.Trim + s.F.Flood + t.Water + cut + s.Tally.Holes)
                && t.Water >= 0 && s.Tally.Holes >= 0 && s.Men.Fit >= 0 && s.Men.Fit <= s.Men.All
                && cut >= 0 && cut <= 1.001f, $"{s.T.Key} {k} {t.Line}");
            if (hit == 0 && set == "fleet") misses++;
            Ok(hit != 0 || t.Count(EvT.Planks) > 0, $"{s.T.Key} {k} 无碰撞和结构事件");
            runs++;
            log?.WriteLine($"{set}\t{s.T.Key}\t{s.T.Name}\t{s.T.Hull}\t{s.T.Disp}\t{w}\t{k}\t{hit}\t{t.Ev.Count(e => e.T == EvT.ShipHole && e.C >= 0)}\t{t.Blasts}\t{t.Count(EvT.Planks)}\t{(s.F.Broken ? 1 : 0)}\t{s.Dmg.Shell?.Worst:0.####}\t{cut:0.#####}\t{s.Tally.Holes:0.#####}\t{t.Water:0.####}\t{t.Count(EvT.DeckHit)}\t{s.Men.All - s.Men.Fit}\t{s.S}");
        }
        void ShotAt(Tub t, AmmoDef a, string set, Weap w)
        {
            var s = t.New().S;
            float z = s.H.L * .124f;
            if (w == Weap.Bomb)
                t.Fire(a, new Vector3(.16f * s.H.B, s.H.DeckY(z), z), -Vector3.UnitY, 145, w);
            else
            {
                var at = new Vector3(0, .32f * s.H.Fb, z);
                if (set == "fleet") t.Shoot(a, 300, at);
                else t.Fire(a, at + Vector3.UnitX * s.H.HalfAt(z, at.Y), -Vector3.UnitX, a.V0, w);
            }
            Check(t, set, a.Key, w);
        }
        foreach (var def in db.Ships)
        {
            var t = new Tub(def.Key);
            Ok(t.S.T == def && t.S.CN > 0 && t.S.H.L > 0 && t.S.H.B > 0 && t.S.H.Dep > 0, def.Key + " 船体或分舱");
            foreach (string k in new[] { "sb24_ball", "s68_ball", "a110_bolt", "a110_rsh", "B12_ap", "B15_he", "bm_250j" })
                ShotAt(t, db.AmmoBy[k], "fleet", k.StartsWith("bm_") ? Weap.Bomb : Weap.Gun);
            t.New();
            t.Under(new Vector3(0, -t.S.H.Dr - .5f, 0), 100);
            Check(t, "fleet", "under", Weap.Torp);
        }
        Console.WriteLine($"全船表 {db.Ships.Length} 型，共 {runs} 场，未记录外板或甲板事件 {misses} 场（含水下爆炸）");
        var guns = db.Guns.SelectMany(q => q.Shells).ToHashSet();
        var missiles = db.Msls.Select(q => q.Ammo).ToHashSet();
        var ammo = db.Ammo.Concat(guns.Select(i => db.AmmoOf(i))).DistinctBy(q => q.Id).ToArray();
        foreach (var g in db.Ships.GroupBy(s => s.Hull))
        {
            var h = g.OrderBy(s => s.Disp).ElementAt(g.Count() / 2);
            var t = new Tub(h.Key);
            foreach (var a in ammo)
            {
                var w = a.Key.StartsWith("bm_") ? Weap.Bomb : missiles.Contains((short)a.Id) ? Weap.Missile : Weap.Gun;
                if (w == Weap.Bomb || a.V0 > 0) ShotAt(t, a, "material", w);
                else if (a.Burst >= 0)
                {
                    var s = t.New().S;
                    t.D.Burst(s.World(new Vector3(s.H.HalfAt(0, .4f), .4f, 0)), db.BurstOf(a.Burst), -1, 255, w, t.B.Main);
                    Check(t, "burst", a.Key, w);
                }
                else Ok(false, a.Key + " 缺少速度和爆炸定义");
            }
            void DeepAt(string k, float kg, Weap w)
            {
                t.New();
                var s = t.S;
                t.Under(new Vector3(s.H.HalfAt(0, -.5f * s.H.Dr), -.5f * s.H.Dr, 0), kg, w);
                Check(t, "material", k, w);
            }
            foreach (var a in db.Torps) DeepAt(a.Key, a.W, Weap.Torp);
            foreach (var a in db.Mines) DeepAt(a.Key, a.W, Weap.Mine);
            foreach (var a in db.Charges) DeepAt(a.Key, a.Torp != null ? db.Torp[a.Torp].W : a.W, Weap.Charge);
            Console.WriteLine($"  {g.Key} {g.Count()} 型，代表船 {h.Key} {h.Name}");
        }
        Console.WriteLine($"{db.Guns.Length} 种炮、{guns.Count} 种炮弹，合并航空弹药等 {ammo.Length} 种，水下 {db.Torps.Length + db.Mines.Length + db.Charges.Length} 种。共 {runs} 场，{_bad} 项不对");
    }
}
