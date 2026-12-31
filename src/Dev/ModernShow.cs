using System;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// dev=ModernShow k=ya_155 d=1100 out=炮.png 或 k=ya_fpv out=飞行.png。
// 以实际射击帧的快照摆相机，侧面检查仰角和出膛位置，近看飞行中的四旋翼。
public sealed class ModernShow : IDev
{
    Main _m; int _frames;
    public void Start(Main m)
    {
        _m = m;
        string id = m.Arg("k", "ya_155");
        bool gun = GameDb.Get.Kind[id].Cls == Cls.Art;
        float d = m.Num("d", gun ? 1100 : 160), x = m.Num("x", 450);
        var set = new BattleSetup { MapFile = Skirmish.Map(m.Arg("map", "阿拉曼")).Path, Seed = 53, Hour = 12 };
        for (int i = 0; i < 2; i++)
        {
            var k = GameDb.Get.Kind[i == 0 ? id : "yr_rif"];
            var fac = new FactionSetup { Nation = k.Nat, Era = GameDb.Get.Nat[k.Nat].Eras[0], HomeZ = i == 0 ? -680 : 680 };
            fac.Units.Add(new UnitSetup { Kind = k.Id, Men = k.Men, X = x, Z = (i - .5f) * d, Dir = i * MathF.PI,
                Form = k.Cls == Cls.Art ? Form.Battery : Form.Loose });
            set.Factions.Add(fac);
        }
        var b = new Battle(set) { Serial = true };
        foreach (var f in b.Fac) f.Cmd = null;
        var u = b.Units[0]; b.Units[1].Will = false;
        if (gun)
        {
            var o = Order.Of(Ord.Bomb); o.X = x; o.Z = d / 2; o.R = 0;
            if (!b.Cmd(u, o)) throw new Exception("未接受炮击命令");
        }
        bool Fired() => gun ? u.ShotT > 0 : u.Brain is SquadBrain { FpvBusy: true };
        while (!Fired() && b.T < 90 && !b.Over) b.Step();
        if (!Fired()) throw new Exception("未开火");
        if (!gun) for (int i = 0; i < 2 * C.HZ; i++) b.Step();
        var h = new SimHost(b) { Paused = true };
        var s = m.Stage = m.MakeStage();
        s.SeeAll = true; s.Shot = true; s.Q.Level = 3;
        s.Open(h); s.Prepare(); s.LoadAll();
        Vector3 at, offset;
        if (gun)
        {
            var g = u.Guns[0];
            at = new(g.X, g.Y + 2.35f, g.Z + 1.25f);
            offset = new(12f, 1.7f, 0);
            GD.Print($"{id} 距离 {d:F0} 米，射击时仰角 {Mathf.RadToDeg(g.Pitch):F2}°");
        }
        else
        {
            var drone = b.Phys.Live.Single(f => b.Ph.Ammo[f.Ammo].Key == "msl_fpv");
            at = Stage.G(drone.P); offset = new(.65f, .92f, .62f);
            GD.Print($"{id} 飞行中，离地 {at.Y - b.L.Y(at.X, at.Z):F2} 米");
        }
        m.Cam.LookAtFromPosition(at + offset, at);
    }
    public void Frame(double dt)
    {
        if (++_frames != 48) return;
        using var picture = _m.GetViewport().GetTexture().GetImage();
        var result = picture.SavePng(_m.Arg("out", "shots/modern.png"));
        _m.GetTree().Quit(result == Error.Ok ? 0 : 1);
    }
}
