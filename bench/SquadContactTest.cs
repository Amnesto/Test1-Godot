using System;
using System.Linq;
using Era.Sim;
using static Era.Bench.VehTest;

namespace Era.Bench;

// 同目标强攻。关掉自由射击，避免只测到远距离射击而没有真正接触。
static class SquadContactTest
{
    static int Probe(string kind, string enemy, int count)
    {
        var w = Enumerable.Range(0,count).Select(i=>new Who(kind,0,450+16*(i-(count-1)*.5f),20,0))
            .Append(new Who(enemy,1,450,60,C.PI)).ToArray();
        var b = Mk("阿拉曼",7,w);
        foreach (var u in b.Units) u.Will=false;
        for (int i=0;i<count;i++) if (!b.Cmd(b.Units[i], Order.Attack(count,true,true))) return 1;
        int near=0, high=0, peak=0, total=0, contact=0;
        while (!b.Over && b.T<24)
        {
            b.Step(); b.Events.Clear();
            if (b.Tick%5!=0 || b.T < 8) continue;
            var m=b.M;
            for (int i=0;i<m.N;i++)
            {
                if (!m.Here(i) || m.Stun[i]>b.T) continue;
                int other=0; float d=99;
                foreach (int j in b.Grid.Around(m.X[i],m.Z[i],1.0f))
                {
                    if (i==j || !m.Here(j) || m.Stun[j]>b.T) continue;
                    float dx=m.X[i]-m.X[j], dz=m.Z[i]-m.Z[j], dd=dx*dx+dz*dz;
                    if (dd<1) other++;
                    d=MathF.Min(d,dd);
                }
                if (d<.45f*.45f) near++;
                if (other>=6) high++;
                if (m.Foe[i]>=0) contact++;
                peak=Math.Max(peak,other); total++;
            }
        }
        Console.WriteLine($"{kind} {count}对1，样本 {total}，过近 {near*100f/total:f1}%，密集 {high*100f/total:f1}%，峰值 {peak}，交手 {contact}，敌剩 {b.Units[count].N} 人");
        return total>0 && near*10<total && high*100<total && (contact>0 || b.Units[count].N==0) ? 0 : 1;
    }

    public static int Run(string[] args)
    {
        int bad=0;
        foreach (var (a,b) in new[]{("wb_rif","wd_rif"),("xu_rif","xd_rif"),("za_rif","zr_rif"),("ua_rif","ur_rif"),("ya_rif","yr_rif")})
            foreach (int count in new[]{1,3}) bad+=Probe(a,b,count);
        return bad;
    }
}
