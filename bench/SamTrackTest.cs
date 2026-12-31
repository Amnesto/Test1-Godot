using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// samtracktest：让防空车自行发射，再模拟炮塔损伤。检测下一刻的制导和近炸目标。
public static class SamTrackTest
{
    public static int Run(string[] args)
    {
        int failed = 0;
        foreach (var (id, key) in new[] { ("ub_aa", "hvm"), ("zb_aa", "rapm"), ("ua_aa", "stn") })
        foreach (var fault in new[] { "完好", "发射架损坏", "射手阵亡", "座圈卡死" })
        {
            var b = VehTest.Mk("阿拉曼", 7, new VehTest.Who(id, 0, 450, 0, 0), new VehTest.Who("va_uh1", 1, 450, 350, 0));
            var u = b.Units[0]; var h = b.Units[1]; var v = u.Veh; var ms = Missiles.Of(b);
            b.Cmd(h, Order.Of(Ord.Lift));
            Missiles.Round m = null;
            for (int i = 0; i < 12 * C.HZ && m == null; i++)
            {
                b.Step();
                m = ms.Live.FirstOrDefault(x => x.Un == u.Id && x.Tgt == h.Id && x.M.Key == key);
            }
            bool ok = m != null && !m.Wild;
            if (ok)
            {
                int g = v.Ty.U[0].W, seat = v.Ty.SeatOf[g];
                if (fault == "发射架损坏") v.Wp[g].Ko = true;
                if (fault == "射手阵亡") v.Cs[v.Hd[seat]] = 0;
                if (fault == "座圈卡死") v.Ring = 2;
                b.Step();
                bool lost = key != "stn" && fault != "完好";
                int idx = b.Phys.Find(m.Id);
                ok = idx >= 0 && m.Wild == lost && b.Phys.Live[idx].Tgt == (lost ? -1 : h.Id);
            }
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {key} {fault}，{(m == null ? "未发射" : m.Wild ? "脱锁" : "跟踪")}");
            if (!ok) failed++;
        }
        return failed == 0 ? 0 : 1;
    }
}
