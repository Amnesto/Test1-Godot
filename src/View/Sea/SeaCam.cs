using System;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 海战镜头：绕着海面上一点转，能跟着船、飞机、鱼雷走，能到水下。对外的字段和方法是合同，界面照着用；里面怎么动归画面组
public sealed partial class SeaCam
{
    public const float Near = 16; public float Max = 5200, R = 5000; const float Low = .015f, High = 1.4f, Tan = .36397023f, WetFar = 340;       // Max 最远拉多远，R 看点不许出战场多少，都由 Open 按战场定
    public readonly Camera3D Cam; public SeaStage S; public Vector2 Size = new(1600, 900); public float X, Z, D = 400, Yaw, Pitch = .3f, Tx, Tz, Td = 400, Tyaw, Tpitch = .3f; public int Follow = -1; Vector3 _last; bool _fresh; public float Shake; Rnd _r = new(3);
    float _y = 14, _g, _wet, _slow, _push, _hold, _ldir, _py; bool _own, _jump; SeaRelief _rel;                                               // 看点现在多高；脚下的地多高；下水几成；开场慢慢推近还剩几秒；往下压了多少；鱼雷没了以后停几秒；俯仰是不是自己拨过
    public SeaCam(Camera3D c) { Cam = c; }
    public void Open(SeaStage s) { S = s; R = s.Host.Battle.R * 1.2f; Max = Math.Clamp(s.Host.Battle.R * 1.6f, 5200, 26000); _rel = null; }
    public void Jump(float x, float z, float d, float yaw, float pitch) { X = Tx = x; Z = Tz = z; D = Td = d; Yaw = Tyaw = yaw; Pitch = Tpitch = pitch; Unfollow(); _y = Land(x, z) + Lift; _g = 0; _wet = 0; _slow = 0; _own = false; _jump = true; }
    public void Go(float x, float z, float d, float yaw, float pitch) { Tx = x; Tz = z; Td = d; Tyaw = Yaw + M0.Wrap(yaw - Yaw); Tpitch = pitch; Unfollow(); _own = false; if (_jump) _slow = 3.2f; }           // 紧跟在 Jump 后面的是开场镜头，慢慢推
    public void Focus(int ship, bool follow = false, float max = 0) { var o = S.At[ship].Origin; Tx = o.X; Tz = o.Z; float L = S.Ships[ship].T.L; Td = MathF.Min(Td, max > 0 ? max : MathF.Max(120, L * 4)); Unfollow(); if (!_own) Tpitch = Tilt(Td); Tpitch = Math.Clamp(Tpitch, Low, High); Follow = follow ? ship : -1; _fresh = true; _slow = 0; }
    public void Unfollow() { if (Under || Torp >= 0) Up(); Follow = Plane = Torp = -1; Under = false; _fresh = true; _push = 0; }                                  // _fresh：下回跟上谁都从它当时的位置算起，不然第一帧会凭空挪一大段
    // 水下视角（按键 U）、跟着飞机走（双击机群）、跟着鱼雷走。Plane、Torp 是快照里的编号，没了就停在原处
    public bool Under { get; private set; } public int Plane { get; private set; } = -1; public int Torp { get; private set; } = -1;
    public void Dive(int ship)
    {
        float td = Td; Focus(ship, true); Under = true; var h = S.Ships[ship].H; Td = MathF.Min(WetFar, MathF.Max(40, MathF.Min(td, 1.5f * h.L))); float fy = S.At[ship].Origin.Y - h.Dr * Belly(ship); Tpitch = Math.Clamp(MathF.Asin(Math.Clamp((-fy - 4) / Td, -1, 1)), -.13f, .16f); _own = false;
    }
    public void Rise() { if (!Under) return; if (Torp >= 0) { Unfollow(); return; } Up(); Under = false; }
    void Up() { Tpitch = MathF.Max(Tpitch, .22f); float L = Follow >= 0 ? S.Ships[Follow].H.L : 50; Td = MathF.Max(Td, 2.2f * L); }
    public void FollowPlane(int craft) { Unfollow(); Plane = craft; Td = MathF.Min(Td, 250); _fresh = true; _slow = 0; }
    // 跟着一条鱼雷走：贴在它后上方的水里，它拐弯镜头跟着拐；炸了或跑完停一会儿再浮上来
    public void FollowTorp(int id) { Unfollow(); int i = S.B.Torps.Find(id); if (i < 0) return; Torp = id; Under = true; _hold = 0; Td = 20; ref var t = ref S.B.Torps[i]; Tyaw = Yaw + M0.Wrap(t.Dir + .35f - Yaw); _ldir = t.Dir; Tpitch = .07f; _fresh = true; _slow = 0; }
    bool Ours(int fac, int seen) => S.SeeAll || S.Mate(fac) || (seen >> S.TeamOf(S.Me) & 1) != 0;                                                    // 敌方的飞机、鱼雷看丢了就不许再跟
    bool PlaneAt(out Vector3 p) { p = default; int i = S.B.Planes.Find(Plane); if (i < 0) return false; ref var b = ref S.B.Planes[i]; if (!Ours(b.Fac, b.Seen)) return false; if (b.S is PlaneS.Deck or PlaneS.Taxi && b.Home >= 0) { p = S.At[b.Home] * SeaStage.G(b.DeckP); return true; } p = SeaStage.G(b.P); int j = S.A.Planes.Find(Plane); if (j >= 0) p = SeaStage.G(S.A.Planes[j].P).Lerp(p, S.Al); return true; }
    bool TorpAt(out Vector3 p) { p = _last; int i = S.B.Torps.Find(Torp); if (i < 0 || S.B.Torps[i].Dead || !Ours(S.B.Torps[i].Fac, S.B.Torps[i].Seen)) return false; ref var b = ref S.B.Torps[i]; p = SeaStage.G(b.P); int j = S.A.Torps.Find(Torp); if (j >= 0) p = SeaStage.G(S.A.Torps[j].P).Lerp(p, S.Al); float t = M0.Wrap(b.Dir - _ldir); _ldir = b.Dir; Tyaw += t; return true; }
    float Belly(int i) => S.Ships[i].T.Sub ? .25f : .55f;
    public static float Tilt(float d) => Math.Clamp(.05f + .42f * MathF.Pow(d / 1500, .62f), .05f, 1.1f);
    // 自己拨过俯仰以后，滚轮不再改它，直到换个地方看
    public void Wheel(float dy, Vector2 mouse) { float f = MathF.Exp(Math.Clamp(dy, -120, 120) * .0016f), d0 = Td; bool on = Pick(mouse, out var a); Td = Math.Clamp(Td * f, Torp >= 0 ? 5 : Near, Under ? WetFar : Max); f = Td / d0; _slow = 0; if (!_own && !Under && Plane < 0) Tpitch = Tilt(Td); if (f < 1 && on && Follow < 0 && !Under) { Tx = a.X + (Tx - a.X) * f; Tz = a.Z + (Tz - a.Z) * f; } }
    float Min => Under ? -1.25f : Plane >= 0 ? _py > 25 ? -.45f : -.05f : Low;
    public void Orbit(float dx, float dy)
    {
        Tyaw -= dx * .005f; float p = Tpitch + dy * .004f; _own = true; _slow = 0; Tpitch = Math.Clamp(p, Min, High);
        if (!Under && Follow >= 0 && Td < 700) { _push = p < Low ? _push + Low - p : 0; if (_push > .22f) { _push = 0; Dive(Follow); } }                              // 跟着船时一直往下压，就钻进水里
    }
    public void Turn(float a) { Tyaw += a; _slow = 0; }
    public void Pan(float r, float f) { if (r == 0 && f == 0) return; Unfollow(); _slow = 0; var (s, c) = MathF.SinCos(Yaw); Tx += -c * r + s * f; Tz += s * r + c * f; } public float PanStep => MathF.Max(20, D * .9f);
    // 鼠标指着海面上哪一点（按平的水面算）；指到天上返回 false
    public bool Pick(Vector2 m, out Vector3 p) { var o = Cam.ProjectRayOrigin(m); var d = Cam.ProjectRayNormal(m); p = default; if (d.Y > -1e-4f) return false; p = o - d * (o.Y / d.Y); return o.Y > 0 && o.DistanceTo(p) < S.Far; }
    // 鼠标指着哪条船：按屏幕上的大小挑，远处的小船也点得中。看不见的不算
    public int Hit(Vector2 m, float slack = 14)
    {
        int best = -1; float bd = 1e9f; for (int i = 0; i < S.Ships.Length; i++) { if (!S.Seen[i] || S.B.S[i].S is SState.Sunk or SState.Fled) continue; var t = S.At[i]; var H = S.Ships[i].H; if (Cam.IsPositionBehind(t.Origin)) continue; var a = Cam.UnprojectPosition(t * new Vector3(0, H.Fb, H.L * .5f)); var b = Cam.UnprojectPosition(t * new Vector3(0, H.Fb, -H.L * .5f)); var ab = b - a; float k = ab.LengthSquared() > 1 ? Math.Clamp((m - a).Dot(ab) / ab.LengthSquared(), 0, 1) : 0, d = m.DistanceTo(a + ab * k), px = H.B / MathF.Max(1, Cam.GlobalPosition.DistanceTo(t.Origin)) * Size.Y / (2 * Tan) * .6f; if (d < px + slack && d - px < bd) { bd = d - px; best = i; } } return best;
    }
    public float Wet => _wet;                                                                                                                  // 下水几成：0 全在水上，1 全在水下
    float Lift => MathF.Min(14, 4 + .06f * D);
    // 脚下的地有多高（海面算 0）；画出来的地形比模拟的细，按画的算
    float Land(float x, float z) { if (S == null || !S.Map.Any) return 0; if (_rel == null && S.Part<SeaCoast>() != null) _rel = SeaRelief.Of(S.Map); return MathF.Max(0, _rel != null ? _rel.Y(x, z) : S.Map.Y(x, z)); }
    public void Step(float dt)
    {
        Vector3 o = default; bool on = false; float ty = -1e9f; _jump = false;
        if (Follow >= 0) { if (S.B.S[Follow].S is SState.Sunk or SState.Fled || !S.Seen[Follow]) Unfollow(); else { o = S.At[Follow].Origin; on = true; if (Under) ty = o.Y - S.Ships[Follow].H.Dr * Belly(Follow); } }
        else if (Plane >= 0) { if (PlaneAt(out o)) { on = true; ty = _py = o.Y; } else Unfollow(); }
        else if (Torp >= 0) { if (TorpAt(out o)) { on = true; ty = o.Y; } else { ty = _y; _hold += dt; if (_hold > 2.6f) { Unfollow(); ty = -1e9f; } } }
        if (on) { if (!_fresh) { X += o.X - _last.X; Z += o.Z - _last.Z; if (Plane >= 0 || Under) _y += o.Y - _last.Y; } Tx = o.X; Tz = o.Z; _last = o; _fresh = false; }
        if (Under && Tpitch > .05f && ty > -1e8f && ty + MathF.Sin(Tpitch) * Td > 2.5f) { if (Torp >= 0) Tpitch = MathF.Asin(Math.Clamp((2.5f - ty) / Td, 0, 1)); else Rise(); }                                                                                      // 抬得够高就出水
        if (_slow > 0) _slow -= dt; float l = MathF.Sqrt(Tx * Tx + Tz * Tz); if (l > R) { Tx *= R / l; Tz *= R / l; } float k = 1 - MathF.Exp((_slow > 0 ? -1.5f : -9) * dt); X += (Tx - X) * k; Z += (Tz - Z) * k; D += (Td - D) * k; Yaw += (Tyaw - Yaw) * k; Tpitch = MathF.Max(Tpitch, Min); Pitch += (Tpitch - Pitch) * k; Shake *= MathF.Exp(-5 * dt);
        if (ty < -1e8f) ty = Land(X, Z) + Lift; _y += (ty - _y) * (1 - MathF.Exp((on && !_fresh ? -6 : -3) * dt)); _wet = Math.Clamp(_wet + (Under ? dt : -dt) / .7f, 0, 1);
        var (sp, cp) = MathF.SinCos(Pitch); var (sy, cy) = MathF.SinCos(Yaw); var at = new Vector3(X, _y - (Under ? D * .05f * _wet : 0), Z); var p = at + new Vector3(-sy * cp, sp, -cy * cp) * D; float w = S.WaterY(p.X, p.Z), g = Land(p.X, p.Z); g = g > 0 ? g + 4 : 0; _g = g > _g ? MathF.Max(g - 2, _g + (g - _g) * (1 - MathF.Exp(-8 * dt))) : _g + (g - _g) * (1 - MathF.Exp(-2.5f * dt));
        // 镜头不许钻进浪里、山里，也不许卡在水面上；下水时离海底、离浪底都留一点
        float over = MathF.Max(p.Y, MathF.Max(w + 2.2f, _g)), top = w - 1.1f, bed = _rel != null ? _rel.Y(p.X, p.Z) : -S.Map.Depth(p.X, p.Z), wet = MathF.Max(MathF.Min(p.Y, top), MathF.Min(bed + 1.4f, top - .3f)); p.Y = _wet <= 0 ? over : _wet >= 1 ? wet : Mathf.Lerp(over, wet, M0.Ss(0, 1, _wet));
        if (Shake > .001f) p += new Vector3(_r.C(), _r.C(), _r.C()) * Shake; if (p.DistanceSquaredTo(at) < .01f) p.Y += .2f; Cam.LookAtFromPosition(p, at); Cam.Near = Under ? .15f : D < 3000 ? Math.Clamp(.03f * D, .3f, 6) : Mathf.Lerp(6, 24, M0.Ss(3000, 9000, D)) ;
    }
}
