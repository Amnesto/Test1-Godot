using System;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class GunTest
{
    static void DudCases()
    {
        var b = VehTest.Mk("阿拉曼", 73, new VehTest.Who("fr_line", 0, 0, -400, 0, 12), new VehTest.Who("ru_line", 1, 0, 400, C.PI, 12));
        foreach (var u in b.Units) u.Will = false;
        var gun = b.Ph.Gun("g12n");

        // 同种弹同一刻发射，左边哑火，右边正常。哑弹应继续飞到地面，不影响右边的引信。
        void Pair(string name, AmmoDef a, float z, float fuse = 0, bool bounce = false)
        {
            b.Events.Clear();
            for (int i = 0; i < 2; i++)
            {
                float x = 430 + i * 40;
                var p = new Vector3(x, b.L.Y(x, z) + (bounce ? 3 : 32), z);
                b.Phys.Fire(new Shot { P = p, V = new(0, bounce ? -12 : -100, 0), Ammo = (short)a.Id, Dud = i == 0, Fuse = fuse, Man = -1, Un = 0, Tgt = -1, SkipVeh = -1, SkipBox = -1 });
            }
            b.Step();
            var left = b.Phys.Live.FirstOrDefault(f => f.Ammo == a.Id && f.Dud);
            Check(left.State == 1 && left.Fuse == 0 && !b.Phys.Detonate(left.Id), $"{name} 哑弹在飞，不能手动引爆");
            for (int i = 1; i < C.HZ; i++) b.Step();
            var blast = b.Events.Where(e => e.T is EvT.Boom or EvT.Airburst).ToArray();
            var hit = bounce ? EvT.Ricochet : EvT.Impact;
            Check(b.Events.Any(e => e.T == hit && e.C == a.Id && MathF.Abs(e.P.X - 430) < 3), $"{name} 哑弹{(bounce ? "弹跳" : "落地")}");
            Check(blast.Length == 1 && blast[0].T == (fuse > 0 ? EvT.Airburst : EvT.Boom) && MathF.Abs(blast[0].P.X - 470) < 3, $"{name} 只有右边正常弹引爆，实际爆炸 {blast.Length} 次");
        }

        Pair("碰炸弹", gun[Rd.Shell], 120);
        Pair("定时榴霰弹", gun[Rd.Shr], 150, .14f);
        Pair("延期穿甲弹", b.Ph.Gun("fzis")[Rd.Ap], 180);
        Pair("低速碰炸弹", gun[Rd.Shell], 210, bounce: true);
    }
}
