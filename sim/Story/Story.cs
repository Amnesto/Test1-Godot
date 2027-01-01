using System;

namespace Era.Sim;

// 历史战役的剧本：当年的序列和位置、几点谁到、怎么算赢。一场仗一个，由 BattleSetup.Story 带着。
// 时刻表（Clock、Next）只看经过的秒数，界面可以直接问；其余的只在模拟里用
public abstract class Story
{
    public static readonly string[] Keys = ["waterloo"];
    public static Story Of(string key) => key switch { "waterloo" => new Waterloo(), _ => throw new ArgumentException("没有这场历史战役：" + key) };

    protected Battle B;
    public abstract string Key { get; }
    public abstract BattleSetup Build(Skirmish.Options o);
    public virtual void Start(Battle b) => B = b;                           // 部队摆好以后，指挥官上任之前
    public virtual void Second() { }                                        // 每秒一次，在判胜负之前
    public abstract float Clock(float t);                                   // 打了 t 秒，当年是几点：从零点算起的分钟
    public abstract (string name, float left) Next(float t);                // 下一件大事，还有几秒；没有了 name 是 null
    public virtual float Due(int unit) => 0;                                // 这支部队几秒到场，0 是一开始就在
    public abstract string Past(bool won, int me, float t);                 // 战报上那一句：当年怎么样，这一仗怎么样。won 是 me 这一方赢了
    public virtual float Hold => 60;                                        // 攻方占住据点要守几秒
    public virtual bool Holds => true;                                      // 别的条件够不够，不够就不读秒
    public abstract string Held { get; }                                    // 攻方守满了，怎么说
    public abstract string Dark { get; }                                    // 打到时限，怎么说
    public static string Hm(float min) { int v = (int)(min + .05f); return $"{v / 60}:{v % 60:00}"; } // 差几秒到整分的算到了，天黑收兵写 20:15 而不是 20:14

    protected void Tell(string s, int fac = 255, int unit = -1, bool big = false) => B.Say(new Ev { T = EvT.Msg, S = s, Fac = (byte)fac, A = unit, F = big ? 1 : 0 });
}
