using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 给导弹模块的口子。导弹在这里就是一发普通弹丸：照样撞地、撞墙、撞人、撞车，带着射流。
// 用法：登记 ISystem，在 After() 里读 Born 认领新导弹；以后每刻在 After() 或 Act() 里 Steer 一次，那一刻就按给的速度直飞，不算重力和阻力；
// 哪一刻不 Steer，它就成了没人管的弹，自己掉下去。Find 返回 −1 表示已经炸了或者飞丢了
public sealed partial class Phys
{
    public readonly List<(int Id, Shot S)> Born = [];                                                  // 这一刻出膛的有制导的弹（AmmoDef.Guide 不是 None）
    public int Find(int id) { var s = Fl; int a = 0, b = s.Length - 1; while (a <= b) { int m = (a + b) >> 1; int k = s[m].Id; if (k == id) return s[m].State is 0 or 4 ? -1 : m; if (k < id) a = m + 1; else b = m - 1; } return -1; }     // Live 按编号从小到大
    public bool Steer(int id, Vector3 v) { int i = Find(id); if (i < 0) return false; Fl[i].V = v; _ax[i].Steer = true; return true; }
    public bool Aimed(int id, int tgt) { int i = Find(id); if (i < 0) return false; Fl[i].Tgt = tgt; return true; }                                                                   // 换目标：近炸引信认的是 Tgt
    public bool Detonate(int id) { int i = Find(id); if (i < 0) return false; Fl[i].Fuse = MathF.Max(1e-4f, B.T - Fl[i].T0); return true; }                                           // 下一刻一开始就炸
    public bool Drop(int id) { int i = Find(id); if (i < 0) return false; Fl[i].State = 0; return true; }                                                                            // 哑弹：直接消失
}
