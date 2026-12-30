using System;
using Era.Sim;
using Era.View;

namespace Era.Ui;

// 看屋里（H 键）：选中的部队在屋里，或者鼠标在一座房子上停一会儿，屋顶和上面的楼层就拿掉，看得见里头的人。画面由 HousePart.Peel 做
public sealed partial class Play
{
    int _pl = Peel0; const int Peel0 = -2; int _ph = -1; double _phT; static readonly string[] FloorN = ["底层", "二层", "三层", "四层", "五层"]; // _pl：−2 自动挑一层，−1 合上，0 起是第几层；_ph 鼠标停着的房子
    HousePart Hp => S.Part<HousePart>(); bool Roomy(int h) => h >= 0 && S.Land.Houses[h] is { Rooms.Hull: false, Ruined: false } && !(S.Ground.Houses[h]?.Razed ?? false);
    public bool Peeling => _pl != -1 && Hp is { Peel.Count: > 0 };
    void PeelStep()
    {
        if (Hp is not { } hp) return; int hv = !OverGui && !_on && Mode == Md.No && Roomy(HovHouse) && (Enters() || Seen(HovHouse) >= 0) ? HovHouse : -1; if (hv != _ph) { _ph = hv; _phT = Now; } hp.Peel.Clear(); if (_pl == -1 || Ended && Sh.State == Shell.St.Result) return;
        int c = 0; foreach (var i in Sel) { if (++c > 8) break; if (i < _p.Length) Add(_p[i].InH); } if (_ph >= 0 && Now - _phT > .26) Add(_ph); void Add(int h) { if (Roomy(h) && !hp.Peel.ContainsKey(h)) hp.Peel[h] = Math.Clamp(_pl >= 0 ? _pl : Seen(h) is >= 0 and var f ? f : Top(h), 0, Top(h)); }
    }
    int Top(int h) => S.Land.Houses[h].Rooms.Fl.Length - 1;
    bool Enters() { foreach (var i in Sel) if (Mine(i) && Live(i) && U[i].K.Modern && OnFoot(U[i].K)) return true; return false; }
    // 看得见的人里，站得最高的在第几层；里头没人 −1
    int Seen(int h) { var H = S.Land.Houses[h]; var Fl = H.Rooms.Fl; float top = -1e9f; for (int u = 0; u < U.Length; u++) { ref var q = ref S.B.U[u]; if (q.N < 1 || !S.Shown(u) || M0.Hyp(q.X - H.X, q.Z - H.Z) > 90) continue; for (int i = q.O; i < q.O + q.N0; i++) if (S.B.In[i] == h && S.B.Alive[i] != 0) top = MathF.Max(top, S.B.Y[i]); } if (top < -1e8f) return -1; int f = Fl.Length - 1; while (f > 0 && H.By + Fl[f] > top + .6f) f--; return f; }
    // 按一次看顶上一层，再按往下一层，看完合上，再按回到自动
    void PeelKey()
    {
        if (_pl == -1) { _pl = Peel0; Msg("自动剖开：选中屋里的部队，或把鼠标停在房子上", ' '); return; } int h = _ph; if (h < 0 && Hp is { } hp) foreach (var k in hp.Peel.Keys) { h = k; break; } if (h < 0) { _pl = -1; Msg("房子不再剖开，再按 H 恢复", ' '); return; }
        int f = _pl >= 0 ? _pl : Hp is { } p && p.Peel.TryGetValue(h, out int now) ? now : Top(h) + 1; if (f > 0) { _pl = Math.Min(f - 1, Top(h)); Msg($"看{(S.Land.Houses[h].K switch { "flat" => "公寓楼", "church" or "chapel" => "教堂", "barn" => "谷仓", _ => "这座房子" })}的{FloorN[Math.Min(_pl, FloorN.Length - 1)]}。再按 H 往下看，看完就合上", ' '); } else { _pl = -1; Msg("合上了，再按 H 恢复", ' '); }
    }
    // 这个人被剖掉了吗：标记也别悬在半空
    bool Cut(int man) { int h = S.B.In[man]; return h >= 0 && Hp is { Peel.Count: > 0 } hp && S.B.Y[man] > hp.CutY(h); }
}