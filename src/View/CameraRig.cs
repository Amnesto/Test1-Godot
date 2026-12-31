using System;
using Era.Sim;
using Godot;

namespace Era.View;

// 战场镜头：绕着地面上一点转。规则同网页版 view.js、input.js，见 docs/spec/ai_ui.md 第 9 节
// 朝向 yaw：看向 (sin yaw, cos yaw)，和编队朝向同一套；pitch 往下看的角度
public sealed class CameraRig
{
    public const float Near = 5, Far = 620, Low = .03f, High = 1.35f; const float Tan = .36397023f; // tan 20°
    public readonly Camera3D Cam; public LandState Ground; public Vector2 Size = new(1600, 900);     // Size：界面坐标里的窗口大小
    public float X, Z, D = 200, Yaw, Pitch = .5f, Up; public float Tx, Tz, Td = 200, Tyaw, Tpitch = .5f, Tup;  // 现在的、要去的；Up 是抬头看天的角度
    public Vector3 Pos, Look; Basis _b = Basis.Identity; float _lift, _fly, _fy; bool _flying;
    public int Follow = -1; public Vector3 FollowAt; public bool FollowAir, Moved; public float FollowSpan = 12, FollowHead; bool _fnew;
    public bool Free = true;                                                                   // 关掉后不受地图边界限制（主菜单）

    public CameraRig(Camera3D c) { Cam = c; }
    float Radius => Ground?.D.Radius ?? 600;
    public float H(float x, float z) => Ground?.Y(Math.Clamp(x, -2000, 2000), Math.Clamp(z, -2000, 2000)) ?? 0;

    public void Jump(float x, float z, float d, float yaw, float pitch) { X = Tx = x; Z = Tz = z; D = Td = d; Yaw = Tyaw = yaw; Pitch = Tpitch = pitch; Up = Tup = 0; Unfollow(); _lift = 0; _wall = 2.5f; _jp = true; } bool _jp; // _jp：刚刚换了地方，这一帧不算速度
    public void Go(float x, float z, float d, float yaw, float pitch) { Tx = x; Tz = z; Td = d; Tyaw = Yaw + M0.Wrap(yaw - Yaw); Tpitch = pitch; Tup = 0; Unfollow(); }
    public void Focus(float x, float z, float max = 130) { Unfollow(); Tx = x; Tz = z; if (Td > max) Td = max; Tup = 0; Tilt(); }

    // 跟着一支部队走；飞机要升到它那么高
    public void Track(int unit, bool air, Vector3 at, float span, float head)
    {
        if (Follow == unit) return; Follow = unit; FollowAir = air; FollowAt = at; FollowSpan = span; FollowHead = head; _fnew = true; Tup = 0; if (air) { Td = Math.Clamp(span * 3.6f, 38, 130); Tyaw = Yaw + M0.Wrap(head + .55f - Yaw); Tpitch = .2f; } else { if (Td > 110) Td = 110; Tilt(); }
    }
    public void Unfollow() { if (Follow < 0) return; Follow = -1; if (FollowAir) { Td = MathF.Max(Td, 170); Tpitch = MathF.Max(Tpitch, .12f); } FollowAir = false; }

    // 拉近时自动放平，拉远时自动俯视
    public void Tilt() { Tpitch = Math.Clamp(.10f + .40f * MathF.Pow(Td / 260, .62f), .10f, 1f); }
    // dy 同网页滚轮：往前滚是负的，一格 100。拉近时鼠标指着的那块地留在鼠标底下（贴近时放平了视线，留不住就让它离画面中心不远）；接着滚的几格认同一块地
    Vector3 _an; Vector2 _am; float _at = -9, _clk;
    public void Wheel(float dy, Vector2 mouse)
    {
        float f = MathF.Exp(Math.Clamp(dy, -120, 120) * .0016f), d0 = Td; Td = Math.Clamp(Td * f, Near, Far * Radius / 600); f = Td / d0; if (f > 1 || Tup <= 0) Tup = MathF.Max(0, f > 1 ? Tup - .2f : Tup); if (!FollowAir) Tilt(); Moved = true; if (f > 1) _at = -9; if (f >= 1 || Follow >= 0) return;
        if (_clk - _at > .7f || _am.DistanceTo(mouse) > 6) { if (!Pick(mouse, out _an)) { _at = -9; return; } } _at = _clk; _am = mouse; float ox = _an.X - Tx, oz = _an.Z - Tz; if (Under(mouse, Td, Tpitch, Tyaw, out float ux, out float uz)) { ox = ux; oz = uz; } float l = MathF.Sqrt(ox * ox + oz * oz), m = .42f * Td; if (l > m) { ox *= m / l; oz *= m / l; } Tx = _an.X - ox; Tz = _an.Z - oz;
    }
    // 镜头停在这个距离、俯角、朝向时，鼠标指着的地面离注视点多远（当地面是平的）；指到天边返回 false
    bool Under(Vector2 m, float d, float pitch, float yaw, out float x, out float z)
    {
        var (sp, cp) = MathF.SinCos(pitch); var (sy, cy) = MathF.SinCos(yaw); var c = new Vector3(-sy * cp * d, 1.3f + MathF.Min(1.2f, .02f * d) + sp * d, -cy * cp * d); var b = Basis.LookingAt(new Vector3(sy * cp, -sp, cy * cp), Vector3.Up); float u = (m.X / Size.X * 2 - 1) * Tan * Size.X / Size.Y, v = (1 - m.Y / Size.Y * 2) * Tan; var r = b.X * u + b.Y * v - b.Z; x = z = 0; if (r.Y > -.02f) return false; float t = -c.Y / r.Y; x = c.X + r.X * t; z = c.Z + r.Z * t; return true;
    }
    public void Orbit(float dx, float dy)
    {
        Tyaw -= dx * .005f; float p = Tpitch + dy * .004f; if (Tup > 0) { Tup -= dy * .004f; if (Tup < 0) { p = Low - Tup; Tup = 0; } else p = Low; } else if (p < Low) { Tup = MathF.Min(1.25f, Low - p); p = Low; } Tpitch = Math.Clamp(p, Low, High); Moved = true;
    }
    public void Turn(float a) { Tyaw += a; Moved = true; }
    // 沿屏幕方向平移：r 向右、f 向前，米
    public void Pan(float r, float f) { if (r == 0 && f == 0) return; if (Follow >= 0) Unfollow(); var (s, c) = MathF.SinCos(Yaw); Tx += -c * r + s * f; Tz += s * r + c * f; Moved = true; }
    public float PanStep => MathF.Max(14, .85f * D);

    public void Step(float dt)
    {
        _clk += dt; if (Free) { Tx = Math.Clamp(Tx, 40 - Radius, Radius - 40); Tz = Math.Clamp(Tz, 20 - Radius, Radius); } Tpitch = Math.Clamp(Tpitch, Low, High); Td = Math.Clamp(Td, Near, Far * Radius / 600); Tup = Math.Clamp(Tup, 0, 1.25f);
        if (Follow >= 0)
        {
            if (_fnew) { _fnew = false; _fy = FollowAt.Y; } float k = 1 - MathF.Exp(-dt * 5); Tx = FollowAt.X; Tz = FollowAt.Z; _fy += (FollowAt.Y - _fy) * k; if (FollowAir) { X += (Tx - X) * (1 - MathF.Exp(-dt * 14)); Z += (Tz - Z) * (1 - MathF.Exp(-dt * 14)); }
        }
        _flying = Follow >= 0 && FollowAir; _fly += ((_flying ? 1 : 0) - _fly) * (1 - MathF.Exp(-dt * 4)); if (_fly < .001f) _fly = 0;
        float q = 1 - MathF.Exp(-dt * 9); X += (Tx - X) * q; Z += (Tz - Z) * q; D += (Td - D) * q; Yaw += (Tyaw - Yaw) * q; Pitch += (Tpitch - Pitch) * q; Up += (Tup - Up) * q; if (MathF.Abs(Yaw) > 20) { float w = M0.Wrap(Yaw) - Yaw; Yaw += w; Tyaw += w; }
        float gy = H(X, Z) + 1.3f + MathF.Min(1.2f, .02f * D); float ly = gy + (_fy - gy) * _fly; Look = new Vector3(X, ly, Z); var (sp, cp) = MathF.SinCos(Pitch); var (sy, cy) = MathF.SinCos(Yaw); var o = new Vector3(X - sy * cp * D, ly + sp * D, Z - cy * cp * D);
        // 不钻地、不进屋。抬高的那一截慢慢变，绕着房子转时不跳
        float need = H(o.X, o.Z) + 1.25f + (Ground?.CropAt(o.X, o.Z) ?? 0) * .6f; float roof = Roof(o.X, o.Z, ref need); float lift = MathF.Max(0, need - o.Y); _lift = lift > _lift ? _lift + (lift - _lift) * (1 - MathF.Exp(-dt * 22)) : _lift + (lift - _lift) * (1 - MathF.Exp(-dt * 3.5f)); { float sp1 = _jp ? 0 : MathF.Sqrt((o.X - Pos.X) * (o.X - Pos.X) + (o.Z - Pos.Z) * (o.Z - Pos.Z)) / MathF.Max(dt, .001f), w = Math.Clamp(2.5f + sp1 * .45f, 2.5f, 22); _wall += (w - _wall) * (1 - MathF.Exp(-dt * (w > _wall ? 20 : 2))); _jp = false; } o.Y = MathF.Max(o.Y + _lift, MathF.Max(H(o.X, o.Z) + .9f, roof)); Pos = o;
        var v = (Look - o).Normalized(); if (Up > 0) { float a = MathF.Asin(Math.Clamp(v.Y, -1, 1)) + Up; v = new Vector3(sy * MathF.Cos(a), MathF.Sin(a), cy * MathF.Cos(a)); } _b = Basis.LookingAt(v, Vector3.Up); Cam.GlobalTransform = new Transform3D(_b, o); Cam.Near = Math.Clamp(D * .02f, .12f, 3); Cam.Far = 14000; Cam.Fov = 40;
    }

    // 剖开看屋里时，那座房子只剩到多高（没剖开是正无穷）；由界面填
    public Func<int, float> Cut;
    // 离墙三米以内就开始抬，到墙边时已经高过屋檐：街心里照样能贴着地走；镜头跑得快就提前抬，不会一下子蹿上去。返回硬性的下限，真在屋子范围里才有
    float _wall = 2.5f;
    float Roof(float x, float z, ref float need)
    {
        float hard = -1e9f; if (Ground == null) return hard; float g = H(x, z); foreach (var b in Ground.Boxes)
        {
            if (b.Gone || b.Thin || b.Lo > 0) continue; float p = x - b.X, q = z - b.Z, r = b.W + b.D + _wall + .5f; if (p * p + q * q > r * r) continue; float u = MathF.Max(0, MathF.Abs(b.C * p - b.S * q) - b.W), v = MathF.Max(0, MathF.Abs(b.S * p + b.C * q) - b.D), d = MathF.Sqrt(u * u + v * v); if (d > _wall + .5f) continue; float top = b.Y + b.H; if (Cut != null && b.Hs is { Length: > 0 }) { float c = -1e9f; foreach (int h in b.Hs) c = MathF.Max(c, Cut(h)); top = MathF.Min(top, c); }
            float k = Math.Clamp((_wall + .5f - d) / _wall, 0, 1); k = k * k * (3 - 2 * k); need = MathF.Max(need, g + (top + .9f - g) * k); if (d < .15f) hard = MathF.Max(hard, top + .25f);
        }
        return hard;
    }

    // ---- 屏幕和地面互换 ----
    public Vector3 Ray(Vector2 m) { float x = (m.X / Size.X * 2 - 1) * Tan * Size.X / Size.Y, y = (1 - m.Y / Size.Y * 2) * Tan; return (_b.X * x + _b.Y * y - _b.Z).Normalized(); }
    // 射线走到地面。步子随离地高度变，最后二分
    public bool Pick(Vector2 m, out Vector3 p, float max = 3000)
    {
        var d = Ray(m); var o = Pos; float t = .5f, pt = 0; p = default; for (int i = 0; i < 600 && t < max; i++)
        {
            float h = o.Y + d.Y * t - H(o.X + d.X * t, o.Z + d.Z * t); if (h < 0) { float a = pt, b = t; for (int k = 0; k < 14; k++) { float c = (a + b) / 2; if (o.Y + d.Y * c - H(o.X + d.X * c, o.Z + d.Z * c) < 0) b = c; else a = c; } p = o + d * b; return true; } if (d.Y > 0 && h > 400) return false; pt = t; t += MathF.Max(.6f, h * .45f);
        }
        return false;
    }
    // 世界 → 屏幕；Z 是深度（米），≤0 在镜头后面
    public Vector3 Proj(Vector3 w) { var v = w - Pos; float z = -_b.Z.Dot(v); if (z < .05f) return new Vector3(0, 0, -1); float k = 1 / (z * Tan); return new Vector3((_b.X.Dot(v) * k * Size.Y / Size.X * .5f + .5f) * Size.X, (.5f - _b.Y.Dot(v) * k * .5f) * Size.Y, z); }
    // 离开画面时：贴在边上，返回位置和指向（弧度，0 朝上，顺时针）；在画面里返回 false
    public bool Edge(Vector3 w, float l, float t, float r, float b, out Vector2 at, out float ang)
    {
        var v = w - Pos; float f = -_b.Z.Dot(v), x = _b.X.Dot(v) / (Tan * Size.X / Size.Y), y = _b.Y.Dot(v) / Tan; at = default; ang = 0; if (f > 0 && MathF.Abs(x) < f && MathF.Abs(y) < f) return false;
        float k = 1 / MathF.Max(MathF.Max(MathF.Abs(x), MathF.Abs(y)), 1e-6f), X = x * k * Size.X / 2, Y = y * k * Size.Y / 2; at = new Vector2(Math.Clamp(Size.X / 2 + X, l, Size.X - r), Math.Clamp(Size.Y / 2 - Y, t, Size.Y - b)); ang = MathF.Atan2(X, Y); return true;
    }
    public float PxPerM(float dist) => Size.Y / (2 * Tan * MathF.Max(.1f, dist));
}