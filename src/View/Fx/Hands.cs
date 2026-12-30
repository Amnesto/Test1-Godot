using System;
using Era.Sim;
using Godot;

namespace Era.View;

// 拿在手里的家伙：火光、硝烟、灯、曳光的头一段、火箭筒前后的焰，都从画面上那支枪的膛口出来，顺着画面上的枪管走。
// 模拟给的枪口是照姿势估的，和画出来的枪能差半米多。TroopPart 排在 FxPart 前面，这里取到的就是这一帧的姿势
public sealed partial class FxPart
{
    const float Reach = 450;                                                     // 折算距离，米。再远半米只剩一个像素，用模拟给的枪口就行
    const float Cv = .8660254f, Sv = .5f;                                        // 枪管最多偏离弹道 30 度：上身还没转到位、动作正在过渡时，火舌不能冲着天或旁边的人去
    TroopPart _tp; bool _past; static readonly bool Dots = Array.IndexOf(OS.GetCmdlineUserArgs(), "tipdots=1") >= 0; // _past：正在补打开画面以前的烟，那时人不站在这儿

    // 枪管方向 b 离弹道 aim 太远时，停在离弹道 30 度的地方
    public static Vector3 Along(Vector3 b, Vector3 aim) { float c = b.Dot(aim); if (c >= Cv) return b; var q = b - aim * c; float l = q.Length(); return l < 1e-3f ? aim : aim * Cv + q * (Sv / l); }

    // 这件事是哪个兵用手里的家伙干的。车、飞机打的，架子上的枪炮打的（事件里写的是射手，他手里可能还有一支步枪）返回 −1
    int By(in Ev e) { if ((uint)e.A >= (uint)_s.Units.Length) return -1; var u = _s.Units[e.A]; return u.Cls is Cls.Veh or Cls.Air || e.B < u.O || e.B >= u.O + u.N0 || Crew(u.K) && !Own(e, e.B) ? -1 : e.B; }

    static bool Crew(Kind k) => k.Mg || k.GunKey != null;                        // 几个人伺候一件架着的家伙

    // 他手里那支枪的膛口 p、枪管方向 d、筒子后口 tail；没画出来、太远就返回 false，p d 照旧是给进来的
    bool Held(int man, Vector3 at, Vector3 aim, out Vector3 p, out Vector3 d, out Vector3 tail)
    {
        if (man >= 0 && !_past && _tp != null && Eye(at) < Reach && _tp.Barrel(man, out p, out d, out tail)) { d = Along(d, aim); return true; } p = tail = at; d = aim; return false;
    }
    // 他打的是不是自己手里那支枪：机枪组里别的人也有枪，架着的机枪另算（枪口问 RigPart）
    bool Own(in Ev e, int man) { var W = PhysDb.Get.Weapons; int w = man >= 0 && man < _s.B.Arm.Length ? _s.B.Arm[man] : -1; return (uint)w < (uint)W.Length && W[w] is { Ammo: { } a } k && a.Id == e.C && k.Per == (int)e.F; }

    // 飞着的子弹、火箭刚离膛的一段：弹道是从模拟的枪口算的，画的时候从画面上的膛口接过去，30 米以内并回弹道。
    // 返回 p 该挪多少；s 是 p 离膛口多远（顺着弹道量）
    Vector3 Join(in Flying f, Vector3 p, Vector3 d, bool tube, out float s)
    {
        s = 99; if ((uint)f.Un < (uint)_s.Units.Length && Crew(_s.Units[f.Un].K) || !Held(f.Man, _s.Man(f.Man), d, out var g, out _, out var tail) || tube && tail == g) return default; var q = p - g; float x = q.Dot(d); if (x >= 30) return default; s = x; return (d * x - q) * (1 - MathF.Max(x, 0) / 30);
    }

    // 调试：tipdots=1 在每个人的膛口画一个小亮点，顺着枪管画一根细线
    void TipDots(Stage s)
    {
        if (_tp == null) return; for (int i = 0; i < s.B.X.Length; i++) { var c = s.Man(i); if (Eye(c) > 120 || !s.Sees(c, 2) || !_tp.Barrel(i, out var p, out var d, out var tail)) continue; Lamps.Dot(p, .02f, 5, new Vector3(.1f, 3, .3f)); Lamps.Streak(p + d * .5f, -d * .5f, .003f, 1.2f, new Vector3(3, .1f, .1f)); if (tail != p) Lamps.Dot(tail, .02f, 5, new Vector3(.2f, .5f, 4)); }
    }
}
