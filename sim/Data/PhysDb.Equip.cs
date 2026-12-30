using System;

namespace Era.Sim;

// 开战时给编队里每个人发家伙。旗手、军官和别人一样，不特殊
public sealed partial class PhysDb
{
    partial void EquipX(Battle b, Unit u)
    {
        var k = u.K; if (k == null) throw new InvalidOperationException($"编队 {u.Id} 没有兵种，发不了装备"); var p = Of(k); var M = b.M; var body = Bodies[p.Body]; float sh = body.Shield != null ? 1 : 0;
        // 炮组、机枪组手里只有自己的手枪（近现代）或者什么都没有，炮是大家一起操作的，看 GunOf；车和飞机的武器看 VehGuns、AirOf
        bool each = p.Squad is { Length: > 0 }; short one = k.Cls is Cls.Art or Cls.Veh or Cls.Air ? (short)-1 : p.Weapon;
        for (int j = 0; j < u.N0; j++)
        {
            int i = u.O + j; short w = each ? p.Squad[j % p.Squad.Length] : one; M.Body[i] = p.Body; M.Mnt[i] = body.Mount; M.Shield[i] = sh; M.ShAt[i] = ShieldAt.Front; M.Hp[i] = 1; M.Mel[i] = p.Melee; M.Arm[i] = w; M.Load[i] = 1;
            M.Mag[i] = w < 0 ? (short)0 : (short)(!k.Modern && k.Pil > 0 ? k.Pil : Weapons[w].MagN);                                                                                 // 重标枪扔完就没有了，数目按兵种算
        }
    }
}
