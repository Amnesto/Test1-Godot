using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 直升机：停、起飞、贴着地形飞、悬停、找平地落、装人卸人、回去加油。机身往哪边倾就往哪边加速；速度、高度、转向都有惯性
public sealed partial class Aircraft
{
    readonly Dictionary<int, (float x, float z)> _base = [];                                              // 开战时停在哪：卸完人自己回这儿
    void Park(AirBrain b) { var u = b.U; var T = b.T; _base[u.Id] = (u.X, u.Z); int n = b.A.Planes.Count; for (int i = 0; i < n; i++) { var p = b.A.Planes[i]; float o = (i - (n - 1) / 2f) * T.Rr * 2.7f, x = u.X + MathF.Cos(u.Dir) * o, z = u.Z - MathF.Sin(u.Dir) * o; Zone(b, p, x, z, out p.X, out p.Z); p.Gx = p.X; p.Gz = p.Z; p.H = u.Dir; p.Gear = true; p.Rpm = p.Rotor = .8f; p.RampA = 1; p.St = HelSt.Gnd; p.Y = G(p.X, p.Z); Lie(p); p.Frame(); } b.A.H = HelSt.Gnd; b.A.Gx = u.X; b.A.Gz = u.Z; b.A.BkX = u.X; b.A.BkZ = u.Z; }

    // ---------- 哪儿能落 ----------
    // 这块地能不能放下半径 r 的旋翼：没有树、水、房子、残骸，也别太斜。返回高差，−1 不行
    float Clear(float x, float z, float r)
    {
        if (MathF.Abs(x) > B.Half - 26 || MathF.Abs(z) > B.Half - 26) return -1; var L = B.L; float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 9; i++) { float a = i * C.TAU / 8, q = i == 8 ? 0 : r * .92f, px = x + MathF.Sin(a) * q, pz = z + MathF.Cos(a) * q; int c = L.At(px, pz); if (c is 1 or 4 or 14 || L.Wet(px, pz) || L.InBox(px, pz, r * .42f) >= 0) return -1; float y = L.Y(px, pz); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); } if (hi - lo > .34f * r) return -1;
        foreach (var o in All) foreach (var p in o.A.Planes) if (p.Dead && p.Down && !p.Gone && M0.Hyp(p.X - x, p.Z - z) < r + o.T.D.Len * .5f) return -1; foreach (var v in Vs.All) if (v.R.Dead && M0.Hyp(v.R.X - x, v.R.Z - z) < r + v.R.Hl) return -1; return Trees(x, z, r + 1.9f) ? -1 : hi - lo;
    }
    bool Trees(float x, float z, float r) { var D = B.L.D; if (D.TrunkHead == null) return false; int i0 = D.Index(x - r, z - r), i1 = D.Index(x + r, z + r); if (i0 < 0 || i1 < 0) return true; int N = D.Grid, xa = i0 % N, xb = i1 % N, za = i0 / N, zb = i1 / N; for (int j = za; j <= zb; j++) for (int i = xa; i <= xb; i++) for (int k = D.TrunkHead[j * N + i]; k >= 0; k = D.TrunkNext[k]) { if (B.L.Down(k)) continue; if (M0.Hyp(D.Trunk[k * 3] - x, D.Trunk[k * 3 + 1] - z) < r) return true; } return false; }
    // 在 (x,z) 附近给这一架找个地方，躲开别的直升机和它们要落的地方
    bool Zone(AirBrain b, AirRec.Plane p, float x, float z, out float ox, out float oz)
    {
        float r = b.T.Rr + (b.T.D.Big || b.T.Tandem ? 3.2f : .8f), best = 1e9f; ox = Lim(x, 30 - B.Half, B.Half - 30); oz = Lim(z, 30 - B.Half, B.Half - 30); bool ok = false; for (int q = 0; q < 330; q++)
        {
            float a = q * 2.4f, d = MathF.Sqrt(q) * 6.4f; if (d >= best) break; float px = Lim(x + MathF.Sin(a) * d, 30 - B.Half, B.Half - 30), pz = Lim(z + MathF.Cos(a) * d, 30 - B.Half, B.Half - 30); float c = Clear(px, pz, r); if (c < 0) continue; bool bad = false; foreach (var o in All) { if (!o.T.D.Hel || bad) continue; foreach (var e in o.A.Planes) { if (e == p || !e.On) continue; float s = o == b ? 2.25f * b.T.Rr : r + o.T.Rr + 2; bool land = e.St is HelSt.Land or HelSt.Gnd; if (land && M0.Hyp(e.Gx - px, e.Gz - pz) < s || e.Gear && M0.Hyp(e.X - px, e.Z - pz) < s) { bad = true; break; } } } if (bad) continue; float sc = d + 7 * c; if (sc < best) { best = sc; ox = px; oz = pz; ok = true; }
        }
        return ok;
    }
    void Lie(AirRec.Plane p) { var (s, c) = MathF.SinCos(p.H); const float l = 4.8f, w = 2.6f; float f = G(p.X + s * l * .5f, p.Z + c * l * .5f) - G(p.X - s * l * .5f, p.Z - c * l * .5f), k = G(p.X + c * w * .5f, p.Z - s * w * .5f) - G(p.X - c * w * .5f, p.Z + s * w * .5f); p.P = Lim(f / l, -.2f, .2f); p.R = Lim(-k / w, -.2f, .2f); }

    // ---------- 命令 ----------
    static bool Armed(AirBrain b) { var f = b.T.Fit; return f.Rocket != null || f.Nose != null || f.Miss.Length > 0 || b.T.Doors.Length > 0; }
    bool Gunship(AirBrain b) => b.T.Atk || b.T.Fit.Rocket != null || b.T.Fit.Nose != null;
    public bool HelCmd(AirBrain b, in Order o)
    {
        var a = b.A; var u = b.U; var T = b.T; if (a.Left == 0) return false; bool rid = u.Riders is { Count: > 0 }, ship = T.D.Cap > 0 && !T.Atk; float x = Lim(o.X, 25 - B.Half, B.Half - 25), z = Lim(o.Z, 25 - B.Half, B.Half - 25); if (a.H == HelSt.Ret && o.T is not (Ord.Home or Ord.Hold) && a.Up == 0) { a.BkX = x; a.BkZ = z; }
        switch (o.T)
        {
            case Ord.Hold: case Ord.Halt: a.Unl = false; if (AllDown(a)) a.H = HelSt.Gnd; else HovAt(b, u.X, u.Z, o.HasDir ? o.Dir : float.NaN); break;
            case Ord.Home: a.H = HelSt.Ret; a.BkX = _base[u.Id].x; a.BkZ = _base[u.Id].z; break;
            case Ord.Lift: if (!AllDown(a)) return false; HovAt(b, u.X, u.Z, float.NaN); break;
            case Ord.Land: LandAt(b, x, z, o.HasDir ? o.Dir : float.NaN, o.V == 1 && rid); break;
            case Ord.Unload: if (!rid) return false; if (AllDown(a)) { Vs.Drop(u, false); a.UnlT = B.T; } else LandAt(b, u.X, u.Z, float.NaN, true); break;
            case Ord.Pick: { if (T.D.Cap <= 0 || (uint)o.Target >= (uint)B.Units.Count) return false; var e = B.Units[o.Target]; if (e.Fac != u.Fac || !Vs.Fits(e, u)) return false; return Vs.Seat(e, u); }
            case Ord.Move: case Ord.Garrison: case Ord.Call: case Ord.Cap: if (ship) LandAt(b, x, z, o.HasDir ? o.Dir : float.NaN, rid); else HovAt(b, x, z, o.HasDir ? o.Dir : float.NaN); break;
            case Ord.Attack: { if (!Armed(b) || (uint)o.Target >= (uint)B.Units.Count) return false; var e = B.Units[o.Target]; if (!e.Here || !B.Foe(u, e)) return false; a.H = HelSt.Atk; a.Tgt = e.Id; a.Mx = e.X; a.Mz = e.Z; a.Sx = float.NaN; a.CapT = -1; foreach (var p in a.Planes) p.Leg = 0; break; }
            case Ord.Bomb: if (!Gunship(b)) return false; a.H = HelSt.Atk; a.Tgt = -1; a.Mx = x; a.Mz = z; a.Sx = float.NaN; a.CapT = B.T + 40; foreach (var p in a.Planes) p.Leg = 0; break;
            default: return false;
        }
        a.Job = o; u.Order = o; return true;
    }
    static bool AllDown(AirRec a) { foreach (var p in a.Planes) if (p.On && !p.Gear) return false; return a.Up > 0; }
    void HovAt(AirBrain b, float x, float z, float dir) { var a = b.A; a.H = HelSt.Hov; a.Gx = x; a.Gz = z; a.Gdir = dir; float h = float.IsNaN(dir) ? MathF.Atan2(x - b.U.X, z - b.U.Z) : dir; int n = a.Planes.Count; for (int i = 0; i < n; i++) { var p = a.Planes[i]; float o = (i - (n - 1) / 2f) * b.T.Rr * 2.9f; p.Gx = x + MathF.Cos(h) * o; p.Gz = z - MathF.Sin(h) * o; if (p.On) p.St = HelSt.Hov; } }
    void LandAt(AirBrain b, float x, float z, float dir, bool unl) { var a = b.A; a.H = HelSt.Land; a.Unl = unl; a.Auto = false; a.UnlT = -99; float h = float.IsNaN(dir) ? MathF.Atan2(x - b.U.X, z - b.U.Z) : dir; a.Gdir = dir; int n = a.Planes.Count; for (int i = 0; i < n; i++) { var p = a.Planes[i]; if (!p.On) continue; float o = (i - (n - 1) / 2f) * b.T.Rr * 2.7f; p.St = HelSt.Go; Zone(b, p, x + MathF.Cos(h) * o, z - MathF.Sin(h) * o, out p.Gx, out p.Gz); p.St = HelSt.Land; } a.Gx = x; a.Gz = z; }
    // 有个班要上来：停在近处就等着，远了就飞过去落在他们旁边
    public void Fetch(Unit heli, Unit e) { var b = (AirBrain)heli.Brain; var a = b.A; float d = M0.Hyp(heli.X - e.X, heli.Z - e.Z); if (AllDown(a) && d < 160) { a.H = HelSt.Gnd; a.HoldT = B.T + 2; return; } float r = b.T.Rr + 9, dx = heli.X - e.X, dz = heli.Z - e.Z, l = MathF.Max(1, d); LandAt(b, e.X + dx / l * r, e.Z + dz / l * r, float.NaN, false); heli.Order = Order.Of(Ord.Pick); heli.Order.Target = e.Id; }
    // 坐着的人要下来：就近落地
    public void SetDown(Unit heli) { var b = (AirBrain)heli.Brain; if (b.A.H != HelSt.Land) LandAt(b, heli.X, heli.Z, float.NaN, false); }

    // ---------- 飞 ----------
    // 往 (tx,tz) 飞，离地 ha 米，机头朝 hd（NaN 随便），最快 vm。ha 是负的就是往地上落
    void HelTo(AirBrain b, AirRec.Plane p, float tx, float tz, float ha, float hd, float vm)
    {
        const float dt = C.DT; var T = b.T; bool big = T.D.Big; float A = (big ? 2.5f : 3.6f) * p.Kt, V = T.D.V, dx = tx - p.X, dz = tz - p.Z, d = M0.Hyp(dx, dz), wv = MathF.Min(vm * p.Kv, MathF.Sqrt(1.24f * A * MathF.Max(0, d - .4f))), wx = d > .01f ? dx / d * wv : 0, wz = d > .01f ? dz / d * wv : 0; foreach (var o in All)
        {
            if (!o.T.D.Hel) continue; foreach (var q in o.A.Planes) { if (q == p || !q.On || q.Gear && p.Agl(B.L) > 12) continue; float R = (T.Rr + o.T.Rr) * 1.25f, ex = p.X - q.X, ez = p.Z - q.Z, l = M0.Hyp(ex, ez); if (l < R && l > .1f && MathF.Abs(p.Y - q.Y) < 12) { float f = 9 * (1 - l / R); wx += ex / l * f; wz += ez / l * f; } }
        }
        float ax = wx - p.Vx, az = wz - p.Vz, al = M0.Hyp(ax, az); if (al > 1e-4f) { float k = MathF.Min(A, 1.1f * al) / al; ax *= k; az *= k; } p.Vx += ax * dt; p.Vz += az * dt; float sp = M0.Hyp(p.Vx, p.Vz); var (s, c) = MathF.SinCos(p.H); float fa = ax * s + az * c, sa = ax * c - az * s, fs = p.Vx * s + p.Vz * c;
        float want = float.IsNaN(hd) ? d > 12 ? MathF.Atan2(dx, dz) : p.H : hd, e = M0.Wrap(want - p.H), turn = T.D.Turn * p.Kt * (sp > 14 ? .7f : .95f), wh = Lim(1.5f * e, -turn, turn); if (p.PilT > B.T) wh *= .3f; p.Wh += Lim(wh - p.Wh, -1.6f * dt, 1.6f * dt); p.H = M0.Wrap(p.H + p.Wh * dt); p.Yaw = p.Wh;
        float pt = Lim(-fa / C.Grav * .95f - fs / V * .13f, -.42f, .36f), rt = Lim(sa / C.Grav * 1.05f + p.Wh * fs * .028f, -.55f, .55f); p.P += Lim(2.2f * (pt - p.P), -.7f, .7f) * dt; p.R += Lim(2.4f * (rt - p.R), -.9f, .9f) * dt;
        // 高度：看着前头八十来米的地面、树林和房子
        float g = G(p.X, p.Z), h = p.Y - g, top = g + ha; if (ha > 2.5f || sp > 5) { float ux = sp > 2 ? p.Vx / sp : s, uz = sp > 2 ? p.Vz / sp : c; for (int k = 0; k < 4; k++) { float q = k == 0 ? 0 : k == 1 ? 22 : k == 2 ? 48 : 85, x = p.X + ux * q, z = p.Z + uz * q, ob = 0; if (sp < 2 && k > 0) break; int at = B.L.At(x, z); if (at is 1 or 14) ob = 11; int bi = B.L.InBox(x, z, 2); if (bi >= 0) ob = MathF.Max(ob, B.L.Boxes[bi].H + 3); top = MathF.Max(top, G(x, z) + MathF.Max(ob > 0 ? ob + 4 : 0, MathF.Min(MathF.Max(0, ha), 8 + .1f * q))); } }
        float vy = Lim(.62f * (top - p.Y), -MathF.Min(7.5f, .55f + .34f * MathF.Max(0, h)), (big ? 6.5f : 8) * p.Kv); p.Vy += Lim(vy - p.Vy, -4.2f * dt, 4.6f * dt); p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Z += p.Vz * dt; g = G(p.X, p.Z); if (p.Y < g) { p.Y = g; p.Vy = MathF.Max(0, p.Vy); } p.V = sp; p.Rpm = MathF.Min(1, p.Rpm + .14f * dt); p.Rotor = p.Rpm; p.RotA += p.Rpm * 32 * dt; p.RampA = MathF.Max(T.Ramp && h < 6 && ha < 3 ? .3f : 0, p.RampA - .55f * dt); p.Vel = new(p.Vx, p.Vy, p.Vz); p.Gear = false;
    }
    // 落在 p.Gx,Gz
    void Touch(AirBrain b, AirRec.Plane p)
    {
        float d = M0.Hyp(p.Gx - p.X, p.Gz - p.Z), cr = b.T.Cruise, ha = d > MathF.Max(60, 1.5f * cr) ? cr : d > 3.2f ? MathF.Max(2.4f, MathF.Min(cr, .52f * d)) : -1.5f; if (d < 60 && B.Tick % 20 == 0 && Clear(p.Gx, p.Gz, b.T.Rr * .8f) < 0) Zone(b, p, p.Gx, p.Gz, out p.Gx, out p.Gz); HelTo(b, p, p.Gx, p.Gz, ha, d < 40 ? b.A.Gdir : float.NaN, d < 120 ? MathF.Max(7, .62f * b.T.D.V) : b.T.D.V); float h = p.Y - G(p.X, p.Z); if (d < 3.4f && h < .16f && M0.Hyp(p.Vx, p.Vz) < 2.2f) { p.Gear = true; p.Vx = p.Vy = p.Vz = p.V = 0; p.Vel = default; p.St = HelSt.Gnd; p.Wh = 0; }
    }
    // 停在地上：旋翼怠速、尾门放下；要走就先收尾门、把转速提上去
    void Ground(AirBrain b, AirRec.Plane p, bool go)
    {
        const float dt = C.DT; p.Y = G(p.X, p.Z); Lie(p); p.V = 0; p.Vel = default; if (go) p.Rpm = MathF.Min(1, p.Rpm + .14f * dt); else p.Rpm += Lim(.84f - p.Rpm, -.10f * dt, .14f * dt); p.Rotor = p.Rpm; p.RotA += p.Rpm * 32 * dt; p.RampA = Lim(p.RampA + (go ? -.55f : .55f) * dt, 0, 1); if (go && p.Rpm > .97f && p.RampA < .55f) { p.Gear = false; p.Vy = .4f; p.Y += .05f; if (p.St == HelSt.Gnd) p.St = HelSt.Go; }
    }

    // ---------- 每刻 ----------
    void Hover(AirBrain b)
    {
        var a = b.A; var u = b.U; var T = b.T; float t = B.T; if (a.Left == 0) return; var f = B.Fac[u.Fac]; float hs = MathF.Sin(f.HomeDir), hc = MathF.Cos(f.HomeDir); bool rid = u.Riders is { Count: > 0 }, busy = Vs.Busy(u); int n = a.Planes.Count;
        // 目标、弹药、回家
        if ((B.Tick + u.Id * 3) % 20 == 0) { if (Armed(b)) HelTgt(b); if (a.H is HelSt.Atk or HelSt.Hov && Gunship(b) && a.Up > 0 && Dry(b)) { a.BkX = u.X; a.BkZ = u.Z; a.H = HelSt.Ret; Msg(u, u.Name + " 弹药打光了，回去补充", new(u.X, 0, u.Z)); } if (a.H == HelSt.Atk && a.CapT > 0 && t > a.CapT) HovAt(b, u.X, u.Z, float.NaN); }
        bool allDown = AllDown(a); if (allDown && a.H == HelSt.Land)
        {
            bool there = true; foreach (var p in a.Planes) if (p.On && M0.Hyp(p.X - p.Gx, p.Z - p.Gz) > 4) there = false; if (there) { a.H = HelSt.Gnd; a.LandT = t; if (a.Unl && rid) { a.Unl = false; a.UnlT = t; Vs.Drop(u, false); Msg(u, u.Name + " 着陆，步兵下机", new(u.X, G(u.X, u.Z), u.Z)); } u.Order = Order.Of(Ord.Hold); }
        }
        if (a.H == HelSt.Gnd && a.UnlT > 0 && t - a.UnlT > 2.2f && !busy && !rid) { a.UnlT = -99; var (bx, bz) = _base[u.Id]; if (M0.Hyp(bx - u.X, bz - u.Z) > 130) LandAt(b, bx, bz, float.NaN, false); }
        for (int i = 0; i < n; i++)
        {
            var p = a.Planes[i]; if (p.Dead) continue; if (p.Gone)
            {
                // 回后方加油装弹的：到点从自家边缘飞回来
                if (t < p.StepT) continue; p.Arm(); p.Fix(); p.Gone = false; p.Gear = false; float l = Lim(a.BkX * hc - a.BkZ * hs, 80 - B.Half, B.Half - 80) + (i - (n - 1) / 2f) * T.Rr * 3; p.X = l * hc - (B.Half + 135) * hs; p.Z = -l * hs - (B.Half + 135) * hc; p.Y = G(Lim(p.X, -B.Half - 40, B.Half + 40), Lim(p.Z, -B.Half - 40, B.Half + 40)) + T.Cruise; p.H = f.HomeDir; float v = T.D.V * .6f; p.Vx = hs * v; p.Vz = hc * v; p.Vy = 0; p.P = p.R = 0; p.Rpm = 1; p.St = HelSt.Hov; p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; if (a.H == HelSt.Ret) { HovAt(b, a.BkX, a.BkZ, float.NaN); u.Order = Order.Of(Ord.Hold); Msg(u, u.Name + " 补好弹药回来了", p.Pos); } else { p.Gx = a.Gx + (i - (n - 1) / 2f) * T.Rr * 2.9f * hc; p.Gz = a.Gz - (i - (n - 1) / 2f) * T.Rr * 2.9f * hs; if (a.H is HelSt.Land or HelSt.Gnd) { Zone(b, p, p.Gx, p.Gz, out p.Gx, out p.Gz); p.St = HelSt.Land; } } p.Frame(); continue;
            }
            // 伤重了：坐着人的就近落地放人，空的回家
            if (p.Bad && p.St != HelSt.Ret && a.H != HelSt.Ret) { if (rid) { if (!a.Auto) { if (!(p.Gear || a.H == HelSt.Land && M0.Hyp(p.Gx - p.X, p.Gz - p.Z) < 150)) LandAt(b, p.X + p.Vx * 2, p.Z + p.Vz * 2, float.NaN, true); a.Unl = true; a.Auto = true; if (p.Gear) { Vs.Drop(u, true); a.Unl = false; } } } else if (!busy) p.St = HelSt.Ret; }
            bool ret = p.St == HelSt.Ret || a.H == HelSt.Ret && !rid; if (p.Gear) { bool go = !busy && a.HoldT < t && (ret || a.H is HelSt.Hov or HelSt.Atk || a.H == HelSt.Land && M0.Hyp(p.X - p.Gx, p.Z - p.Gz) > 4); Ground(b, p, go); }
            else if (ret) { float l = Lim(p.X * hc - p.Z * hs, 40 - B.Half, B.Half - 40); HelTo(b, p, l * hc - (B.Half + 190) * hs, -l * hs - (B.Half + 190) * hc, T.Cruise, float.NaN, MathF.Max(T.D.V, 44)); if (p.X * hs + p.Z * hc < -B.Half - 122) { p.Gone = true; p.V = 0; p.StepT = t + T.Rear * (p.Hp < .5f ? 1.4f : 1) * B.Rng(u.O + i, Use.Fly, 3).R(.92f, 1.08f); } }
            else if (a.H == HelSt.Atk) Assault(b, p, i, n); else if (a.H == HelSt.Hov) Hang(b, p); else Touch(b, p);
            if (p.Gone) continue; p.Frame(); if (Armed(b)) { HelGuns(b, p); if (!p.Gear && (B.Tick + i * 3 + u.Id) % 4 == 0) HelShoot(b, p); }
        }
        if (a.H == HelSt.Ret && rid) { a.H = HelSt.Land; var (bx, bz) = _base[u.Id]; LandAt(b, bx, bz, float.NaN, false); }
    }
    // 悬停在一处：刚挨了打就左右闪
    void Hang(AirBrain b, AirRec.Plane p) { var a = b.A; float x = p.Gx, z = p.Gz, d = M0.Hyp(x - p.X, z - p.Z), hd = a.Gdir; if (d < 60 && B.T - p.HitT < 2.5f) { float j = 26 * MathF.Sin(.5f * B.T + p.I); x += MathF.Cos(p.H) * j; z -= MathF.Sin(p.H) * j; } if (a.Tgt >= 0 && d < 80 && Gunship(b)) { var e = B.Units[a.Tgt]; hd = MathF.Atan2(e.X - p.X, e.Z - p.Z); } HelTo(b, p, x, z, b.T.Cruise, hd, b.T.D.V); }
    bool Dry(AirBrain b) { foreach (var p in b.A.Planes) if (p.On) { if (p.Rk > 0 || p.NoseN > 0) return false; for (int i = 0; i < 3; i++) if (p.Ms[i] > 0 && b.T.Fit.Miss[i].M.Pk == null) return false; } return true; }
}