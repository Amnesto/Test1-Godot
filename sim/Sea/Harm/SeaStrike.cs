using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 弹打中船以后：沿着弹道一层一层走，板挡、木头挡、跳开、引信起动、走多远炸，穿过的舱里打着人、炮、机器。
// 这里只定“打到了什么、剩多少劲、在哪炸”，后果写成一条条 Harm，由 SeaDamage 在这条船自己的那一段里结算
public partial struct Harm { public short To; public float D; public byte Flag; }               // To 隔壁那一头的舱号 + 1（打穿舱壁时，0 没有）；D 弹径或洞径（米）；Flag 见 HarmF
public static class HarmF { public const byte Inner = 1, Exit = 2, Outside = 4, Path = 8, Lodged = 16, Flight = 32; }    // 舱壁上的洞；从里往外的洞；在船壳外面炸的；弹自己走过的一段路（不是破片）；嵌在船壳里炸的

public sealed partial class SeaRounds
{
    const float Pi4 = C.PI / 4;
    ref Harm Hurt(SeaShip o, HarmK k, in SeaShot s, float a, float b, Vector3 p, Vector3 dir, int comp) { ref var h = ref B.Main.Hurt(o.Id, k, s.Arm, s.Ship, s.Fac, a, b); h.ByPlane = s.Plane; h.P = p; h.V = dir; h.Comp = (short)comp; h.Ammo = s.Ammo; h.Time = s.Wait; h.D = B.Db.AmmoOf(s.Ammo).Dc; return ref h; }

    // 一层：挡住、跳开、穿过。eff 折成均质钢多少毫米，引信看它起不起动。木头用庞赛莱，钢板用 Terminal.Plate。木船船尾是窗户和薄板，船头上半截也薄，所以怕人从两头纵射
    Layer Through(ref Threat t, AmmoDef a, SeaShip o, in ShipHit h, float cos, ref Rand r, out float eff, out bool wood)
    {
        var st = h.Steel >= 0 ? B.Db.Steels[h.Steel] : null; wood = st != null ? st.Wood : h.K != HitK.Part && h.K != HitK.Mount && WoodHull(o.T); float mm = h.Mm > 0 ? h.Mm : o.H.Skin * 1000; if (st == null && h.K == HitK.Deck) mm = MathF.Min(mm, wood ? 110 : 12); if (wood && h.K == HitK.Skin && MathF.Abs(h.N.Z) > .72f && o.H.L > 20) { if (h.N.Z < 0 && h.P.Y > .25f * o.H.Fb) mm = MathF.Min(mm, 90); else if (h.P.Y > .6f * o.H.Fb) mm = MathF.Min(mm, 180); } eff = wood ? mm * .05f : mm * (st?.S ?? PlateS(o.H)); if (mm < .5f) return Layer.Through;
        Layer y; if (wood)
        {
            if (t.Kind is Contact2.Ball or Contact2.Shot && cos < .26f && r.F() < (15 - MathF.Asin(cos) * 57.29578f) * .1f) { t.E *= .45f; t.V *= .67f; return Layer.Ricochet; }                       // 擦着木船壳划开一道，弹走
            var q = Oak(h.Steel); if (t.Kind is Contact2.Jet or Contact2.Rod) y = Terminal.Plate(ref t, mm * .12f, 1, cos, false, ref r); else { float k = Terminal.Pass(t.M, t.Dc, t.V, q.a, q.b, mm * .001f / MathF.Max(.25f, cos)); t.V *= k; t.E *= k * k; y = k > 0 ? Layer.Through : Layer.Stopped; }
        }
        else y = Terminal.Plate(ref t, mm, st?.S ?? PlateS(o.H), cos, false, ref r);
        if (y == Layer.Through && h.Back > 0 && t.Kind is not (Contact2.Jet or Contact2.Rod)) { float k = Terminal.Pass(t.M, t.Dc, t.V, _oak.a, _oak.b, h.Back * .001f / MathF.Max(.25f, cos)); t.V *= k; t.E *= k * k; if (k <= 0) y = Layer.Stopped; }
        if (y == Layer.Through) t.V = MathF.Sqrt(2 * t.E / t.M); return y;
    }

    // 上沿靠外斜着装的装甲带（大和、衣阿华）：从上面落下来的弹碰得更斜。船体的面是照船壳形状做的，斜角在装甲表里
    static float Lean(ShipType t, in ShipHit h, Vector3 u, float cos)
    {
        if (h.Mm < 50 || h.Place is not (ArmourAt.Side or ArmourAt.Upper)) return cos; float tilt = 0; foreach (ref readonly var p in t.Armour.AsSpan()) if (p.Tilt != 0 && p.Place == h.Place && h.P.Z >= p.Z0 && h.P.Z <= p.Z1 && h.P.Y >= p.Y0 - .3f && h.P.Y <= p.Y1 + .3f) { tilt = p.Tilt; break; }
        if (tilt == 0) return cos; float x = MathF.Sqrt(MathF.Max(0, 1 - u.Y * u.Y)), side = x > .01f ? MathF.Min(1, MathF.Abs(Vector3.Dot(new Vector3(u.X, 0, u.Z), Vector3.Normalize(new Vector3(h.N.X, 0, h.N.Z + 1e-5f)))) / x) : 0; return MathF.Max(.02f, x * side * MathF.Cos(tilt) + u.Y * MathF.Sin(tilt));
    }

    // 装甲炮房（弗吉尼亚号、铁甲炮舰）高出甲板一大截，求交把它当成普通的上层建筑薄板：照装甲表补上铁甲和背后的木头
    static void Clad(HullDef H, ref ShipHit h)
    {
                bool hole = h.Mm <= 0; if (h.K != HitK.Skin || h.Idx != -1 || !hole && (h.Comp >= 0 || h.P.Y < H.Fb - .05f) || MathF.Abs(h.N.Y) > .92f || hole && MathF.Abs(h.N.X) < .7f) return; // Mm 0 是 Window 补的那一层
        foreach (ref readonly var p in H.Plates.AsSpan()) { if (p.Place is not (ArmourAt.Side or ArmourAt.Upper) || !hole && p.Y1 < H.Fb + .3f || h.P.Z < p.Z0 || h.P.Z > p.Z1 || h.P.Y > p.Y1 + .1f || p.Mm + p.Back <= h.Mm) continue; h.Mm = p.Mm; h.Back = p.Back; h.Steel = p.Steel; h.Place = p.Place; return; }
    }

    // 这一点在哪个舱。没有水密隔壁的船，分舱只画到上甲板（H.Fb）；它上面、露天甲板下面还有一截（战列舰的上层炮甲板、艉楼、艏楼），算在底下那个舱里
    int Room(HullDef H, Vector3 p) { var L = B.Sys.Hulls; int c = L.CompAt(H, p); return c >= 0 || H.T.Bulk || p.Y < H.Fb - .05f || p.Y > SeaStab.Of(H).Roof(p.Z) ? c : L.CompAt(H, new Vector3(p.X, H.Fb - .05f, p.Z)); }
    // 求交没碰到面、却从船身里穿过去了：模型在那儿敞着口
    bool Gapped(HullDef H, Vector3 a, Vector3 b, out ShipHit x)
    {
        x = default; var d = b - a; if (MathF.Abs(d.Z) < 1e-3f) return false; float u = (-.5f * H.L - a.Z) / d.Z, v = (.5f * H.L - a.Z) / d.Z; if (u > v) (u, v) = (v, u); u = MathF.Max(0, u); v = MathF.Min(1, v); if (v <= u) return false; float len = d.Length(); int n = Math.Clamp((int)((v - u) * len / 6) + 1, 1, 12);
        for (int i = 0; i < n; i++) { float t = u + (v - u) * (i + .5f) / n; var p = a + d * t; if (p.Y > H.Top || p.Y < -H.Dr || Room(H, p) < 0 || Room(H, p + new Vector3(0, .4f, 0)) < 0) continue; x = new ShipHit { K = HitK.Skin, Place = ArmourAt.Upper, Idx = -2, Comp = -1, Steel = -1, T = t, P = p, N = -d / len, Cos = 1 }; return true; } return false; // Idx −2：没碰到面，只是人在里面
    }

    // 敞口的桨船，桨手的肩膀和头露在船舷上面：弹贴着船舷上沿飞过去，碰不到船板，碰得到人。Idx −3，Mm 借来记弹在人堆里走了几米
    static bool Heads(HullDef H, Timber wood, Vector3 a, Vector3 b, out ShipHit x)
    {
        x = default; var d = b - a; float t0 = -9, t1 = 9; for (int k = 0; k < 2; k++) { float p = k == 0 ? a.X : a.Z, v = k == 0 ? d.X : d.Z, h = k == 0 ? H.B * .45f : H.L * .4f; if (MathF.Abs(v) < 1e-4f) { if (MathF.Abs(p) > h) return false; continue; } float u = (-h - p) / v, w = (h - p) / v; if (u > w) (u, w) = (w, u); t0 = MathF.Max(t0, u); t1 = MathF.Min(t1, w); }
        if (t0 < 0 || t0 > 1 || t1 <= t0) return false; var m = a + d * ((t0 + t1) * .5f); if (m.Y < H.DeckY(m.Z) || m.Y > wood.Tall) return false; float len = d.Length(); x = new ShipHit { K = HitK.Skin, Place = ArmourAt.Upper, Idx = -3, Comp = -1, Steel = -1, T = t0, P = a + d * t0, N = -d / len, Cos = 1, Mm = (t1 - t0) * len }; return true;
    }
    // 模型上有的船尾是敞开的（一排窗户，没有面），弹从那里进来碰不到东西，头一下碰到的已经是船头的里面。从外面往里找到从哪里进的船，补一层薄板
    int Window(SeaShip o, Vector3 dir, in ShipHit first, ref Vector3 p0, ref float len, Span<ShipHit> hs)
    {
        var L = B.Sys.Hulls; var H = o.H; float step = Math.Clamp(.03f * H.L, .5f, 3); float a = 2.2f * H.Rad, b = a, deep = first.Idx == -2 ? 0 : MathF.Max(1.5f, 2 * step); bool mast = first.K == HitK.Mast; if (first.K is not (HitK.Skin or HitK.Deck or HitK.Bottom) && !mast || (mast || first.Comp >= 0) && (o.T.Bulk || Room(H, first.P - dir * deep) < 0)) return 0; while (a > deep && Room(H, first.P - dir * a) < 0) { b = a; a -= step; } if (first.Idx == -2 && a <= 0) a = 0; else if (a <= deep || b == a) return 0; for (int i = 0; i < 6; i++) { float q = (a + b) / 2; if (Room(H, first.P - dir * q) >= 0) a = q; else b = q; }
        var at = first.P - dir * a; p0 = at + dir * .05f; len = MathF.Min(len, 2.2f * H.Rad + 10); var n = MathF.Abs(dir.Z) > MathF.Abs(dir.X) ? new Vector3(0, 0, -MathF.Sign(dir.Z)) : new Vector3(-MathF.Sign(dir.X), 0, 0); hs[0] = new ShipHit { K = HitK.Skin, Place = ArmourAt.Upper, Idx = -1, Comp = (short)Room(H, p0), Steel = -1, P = at, N = n, Cos = MathF.Abs(Vector3.Dot(n, dir)) };
        return 1 + L.Walk(o, p0, p0 + dir * len, hs[1..]);
    }

    // 单发打中一条船。返回 true：从船里穿出去了，或者弹开了，接着飞
    // mult 这一下代表几颗；line 弹束里的第几条线（抽签各抽各的）
    bool Strike(ref SeaShot s, AmmoDef a, SeaShip o, in ShipHit first, float mult = 1, int line = 0)
    {
        var rel = s.V - o.Vel; float spd = rel.Length(); if (spd < 1) return false; var r = B.Rng(s.Id, Use.SeaHarm, o.Id * 16 + line); var dir = o.A.UnRot(rel / spd); float len = MathF.Min(2.2f * o.H.Rad + 10, MathF.Max(3, spd * .25f)); if (first.Idx == -3) { Hurt(o, HarmK.Frag, s, .5f * a.M * spd * spd, mult, first.P + dir * first.Mm * .5f, dir * first.Mm, -1).Flag = HarmF.Path; if (s.Past == 0 && (uint)s.Ship < B.Ships.Length) B.Ships[s.Ship].Tally.Hits += (int)mult; s.Past = o.Id + 1; s.P = o.World(first.P + dir * (first.Mm + .1f)); s.Wait += first.Mm / spd; return true; } Vector3 p0 = first.P - dir * 1.5f, p1 = p0 + dir * len; Span<ShipHit> hs = stackalloc ShipHit[48]; int n = Window(o, dir, first, ref p0, ref len, hs); if (n == 0) n = B.Sys.Hulls.Walk(o, p0, p1, hs); if (n == 0) { hs[0] = first; hs[0].T = 1.5f / len; n = 1; }
        if ((uint)s.Ship < B.Ships.Length && s.Past == 0) B.Ships[s.Ship].Tally.Hits += (int)mult; var w = Load(s, a); float row = .5f, kg = w?.W ?? 0, fuse = s.Fuse > 0 ? s.Fuse : 1e9f, at = 0, sum = 0; int cur = -1, tell = -1; var t = Hit(a, spd); var pos = p0; bool wet = s.Wet, gone = false; var u = dir;

        for (int j = 0; j < n; j++)
        {
            ref var h = ref hs[j]; Clad(o.H, ref h); float seg = MathF.Max(0, h.T * len - at); if (fuse < 1e8f && w != null) { float d = fuse * t.V; if (d <= seg) { if (cur >= 0) cur = Along(ref s, a, o, cur, pos, pos + u * d, t, mult, ref row, ref r); Blow(ref s, a, w, o, pos + u * d, cur, false, mult, ref r, tell); gone = true; break; } fuse -= seg / MathF.Max(1, t.V); }
            if (cur >= 0 && seg > .2f) cur = Along(ref s, a, o, cur, pos, h.P, t, mult, ref row, ref r); pos = h.P; at = h.T * len; float cos = Lean(o.T, h, u, h.Cos > 0 ? h.Cos : MathF.Abs(Vector3.Dot(u, h.N))), e0 = t.E; int next = h.Comp; if (next < 0 && cur == -1 && h.K is HitK.Skin or HitK.Deck or HitK.Bottom && Vector3.Dot(u, h.N) < 0) next = SeaDamage.Near(o.H, h.P + u * .3f); // 正好打在两头的端面上，求交分不清是哪个舱
            if (cur >= 0 && !o.T.Bulk && h.K is HitK.Skin or HitK.Deck) { if (next < 0) next = Room(o.H, h.P + u * .6f); if (next >= 0 && MathF.Abs(h.N.Y) > .7f && cos < .26f) { cur = next; continue; } } // 艏楼、艉楼的前后壁不是船壳，穿过去还在船里；贴着一层甲板平着飞过去，没有板要穿
            switch (h.K)
            {
                case HitK.Sail: { float area = o.H.Masts[h.Idx].Sail; Hurt(o, HarmK.Sail, s, mult * MathF.Min(.2f, (a.Cut > 1 ? 12 : 3) * a.Dc * a.Dc / MathF.Max(4, area)), t.E, h.P, u, -1).Idx = h.Idx; continue; }
                case HitK.Mast: { Hurt(o, HarmK.Mast, s, t.E, mult, h.P, u, -1).Idx = h.Idx; float k = Terminal.Pass(a.M, a.Dc, t.V, _oak.a * .6f, _oak.b, o.H.Masts[h.Idx].Dia * .8f); t.V *= k; t.E *= k * k; if (a.Fuze == 1 && fuse > 1e8f) fuse = .002f; if (k <= 0) { j = n; cur = -2; } break; }
                case HitK.Oar: { int side = h.P.X >= 0 ? 1 : -1; float all = 0; foreach (float q in o.T.Oars) all += q; Hurt(o, HarmK.Oars, s, side * MathF.Min(1, mult * 1.5f / MathF.Max(4, all)), t.E, h.P, u, -1); // 桨杆按薄木材算阻力，不能按固定百分比抽掉巨弹动能。
                    float k = Terminal.Pass(t.M, t.Dc, t.V, _oak.a, _oak.b, .06f);
                    t.E *= k * k; t.V *= k;
                    if (k <= 0) { gone = true; j = n; }
                    break; }
                case HitK.Rudder: Hurt(o, HarmK.Rudder, s, t.E, kg, h.P, u, o.H.Rudder); t.E *= .6f; t.V *= .77f; if (a.Fuze is 1 or 2 && fuse > 1e8f) fuse = a.FuzeT > 0 ? a.FuzeT : .002f; break;
                case HitK.Screw: Hurt(o, HarmK.Engine, s, t.E, kg, h.P, u, -1); t.E *= .5f; t.V *= .7f; break;
                case HitK.Part or HitK.Mount:
                    {
                        bool part = h.K == HitK.Part; var y = Through(ref t, a, o, h, cos, ref r, out float eff, out _); sum += eff; bool stop = y == Layer.Stopped; if (a.Fuze == 1 && fuse > 1e8f) fuse = a.FuzeT > 0 ? a.FuzeT : .0015f; else if (a.Fuze == 2 && fuse > 1e8f && (eff >= a.FuzeMm || sum >= 1.6f * a.FuzeMm)) fuse = a.FuzeT > 0 ? a.FuzeT : .02f;
                        ref var ev = ref B.Main.Say(EvT.HullHit, h.P, o.Id, -1, s.Ammo, a.Dc * 1000); ev.V = u; ev.Fac = s.Fac; tell = B.Main.Ev.N - 1; if (y == Layer.Ricochet) { Bounce(ref u, h.N, ref t, ref r); ref var g = ref Hurt(o, part ? HarmK.Part : HarmK.Mount, s, (e0 - t.E) * .1f, 0, h.P, u, -1); g.Idx = h.Idx; cur = -2; j = n; break; }
                        // 炮塔里挤满了东西：弹进去以后多半就停在里面炸
                        bool armed = w != null && fuse < 1e8f;
                        bool inside = !stop && armed && a.Fuze is 1 or 2 && fuse * t.V < (part ? 2 * MathF.Max(1, o.H.Parts[h.Idx].Half.X) : 1e9f);
                        // 薄壁上层建筑不能扣整发炮弹的动能。弹穿出后剩余的能量还要沿弹道继续走。
                        float transferred = stop ? e0 * .25f : inside ? e0 : MathF.Max(0, e0 - t.E) + (part ? 0 : .1f * t.E);
                        ref var k = ref Hurt(o, part ? HarmK.Part : HarmK.Mount, s, transferred * mult, inside || stop && armed && !part ? kg * mult : 0, h.P, u, part ? o.H.Parts[h.Idx].Comp : o.H.Mounts[h.Idx].Comp); k.Idx = h.Idx; if (stop) k.Flag = HarmF.Outside; else if (part) k.Flag = HarmF.Path;
                        if (inside) { ev.G = kg; gone = true; j = n; break; } if (stop) { if (armed) { ev.G = kg; var q = o.World(h.P + h.N * .3f); B.Sys.Harm.Burst(q, w, s.Ship, s.Fac, s.Arm, B.Main); } gone = true; j = n; } break;
                    }
                default: // 外板、甲板、舱壁、船底
                    {
                        bool shell = cur < 0 || next < 0;
                        // 穿过已经敞开的舷侧破口，舱内路程仍要走，不会重新启动引信或重复报告破板。
                        if (shell && h.K is HitK.Skin or HitK.Bottom && o.Dmg.ClearPath(h.P, a.Dc * .5f))
                        { cur = next; break; }
                        var y = Through(ref t, a, o, h, cos, ref r, out float eff, out bool wood); sum += eff; if (w != null && fuse > 1e8f && y != Layer.Ricochet) { if (a.Fuze == 1) fuse = a.FuzeT > 0 ? a.FuzeT : .0015f; else if (a.Fuze == 2 && (eff >= a.FuzeMm || sum >= 1.6f * a.FuzeMm)) fuse = a.FuzeT > 0 ? a.FuzeT : .02f; else if (a.Fuze == 3) fuse = .3f; }
                        float area = Pi4 * a.Dc * a.Dc * (t.Kind == Contact2.Jet ? .15f : 1); int room = next >= 0 ? next : cur; bool gash = y == Layer.Ricochet && !wood && h.Mm < 90 * a.Dc && cos > .1f && cur < 0; float lost = MathF.Max(0, e0 - t.E) * 1e-6f; if (shell && (cur < 0 || y == Layer.Through)) { ref var ev = ref B.Main.Say(y == Layer.Through || gash ? EvT.ShipHole : EvT.HullHit, h.P, o.Id, room, s.Ammo, a.Dc * 1000); ev.V = u; ev.Fac = s.Fac; if (cur < 0 || tell < 0) tell = B.Main.Ev.N - 1; }
                        if (y == Layer.Ricochet) { if (gash) Hurt(o, HarmK.Hole, s, mult * area * .5f, 0, h.P, u, room); Bounce(ref u, h.N, ref t, ref r); cur = -2; j = n; break; }
                        if (y == Layer.Stopped)
                        {
                            if (w != null && fuse < 1e8f) { bool broke = !wood && h.Mm * .001f > a.TBreak * a.Dc; Blow(ref s, a, w, o, h.P, wood ? room : cur, shell, mult * (broke ? .4f : 1), ref r, tell); } else if (t.Kind != Contact2.Jet && a.M > 2) { ref var k = ref Hurt(o, HarmK.Shock, s, e0 * .001f, 0, h.P, u, room); if (wood && cur < 0) { k.Flag = HarmF.Lodged; k.B = t.M; } } gone = true; j = n; break;
                        }
                        // 铁弹穿过橡木，木头会合拢一大半；钢板上的洞是弹径大小，斜着打拉长；导弹带着翅膀和发动机一起进去，薄板上撕得更开
                        { ref var k = ref Hurt(o, HarmK.Hole, s, mult * area * (wood ? next < 0 ? .5f : .25f : 1.15f / MathF.Max(.35f, cos)) * (s.Arm == Weap.Missile && !wood ? 1 + 2 * Math.Clamp(1 - eff / (a.Dc * 200), 0, 1) : 1), lost * 1e6f, h.P, u, room); k.C = .5f * (MathF.Sqrt(2 * e0 / t.M) + t.V); if (!shell) { k.Flag = HarmF.Inner; k.Comp = (short)cur; k.To = (short)(next + 1); } else if (next < 0) k.Flag = HarmF.Exit; }
                        if (room >= 0 && lost > .002f && next >= 0) Hurt(o, HarmK.Frag, s, wood ? 220 : 420, mult * (wood ? 5 : 9) * MathF.Sqrt(lost), h.P, u, room); cur = next; break;
                    }
            }
        }
        // 后面没有板了，人还在船里：走到出船为止（模型敞着口的地方没有面），引信先到就在船里炸，劲用完了就停在船里
        if (!gone && cur >= 0) { float left = MathF.Max(0, len - at), go = Leave(o.H, pos, u, left), pop = w != null && fuse < 1e8f ? fuse * t.V : 1e9f, l = MathF.Min(go, pop); var end = pos + u * l; cur = Along(ref s, a, o, cur, pos, end, t, mult, ref row, ref r); if (pop <= go) { Blow(ref s, a, w, o, end, cur, false, mult, ref r, tell); gone = true; } else if (go >= left) gone = true; else { at += l; pos = end; if (fuse < 1e8f) fuse -= l / MathF.Max(1, t.V); } }
        if (gone || mult > 1 || t.V < 20) return false; s.Past = o.Id + 1; s.P = o.World(pos + u * .15f); s.V = o.A.Rot(u) * t.V + o.Vel; s.Wait += at / spd; if (fuse < 1e8f) s.Fuse = MathF.Max(.001f, fuse); s.Wet = s.P.Y < B.WaterY(s.P.X, s.P.Z) - .1f; return true;
    }
    // 从船里的 p 往 u 走，几米以后出船；max 米以内出不去就返回 max
    float Leave(HullDef H, Vector3 p, Vector3 u, float max) { float a = 0; while (a < max && Room(H, p + u * MathF.Min(max, a + 1)) >= 0) a += 1; if (a >= max) return max; float b = MathF.Min(max, a + 1); for (int i = 0; i < 4; i++) { float m = (a + b) * .5f; if (Room(H, p + u * m) >= 0) a = m; else b = m; } return b; }
    // 弹开：法线方向上只剩两三成速度
    static void Bounce(ref Vector3 u, Vector3 n, ref Threat t, ref Rand r) { if (Vector3.Dot(u, n) > 0) n = -n; var v = u - n * ((1 + r.R(.15f, .4f)) * Vector3.Dot(u, n)); v += new Vector3(r.R(-.04f, .04f), r.R(0, .05f), r.R(-.04f, .04f)); u = Vector3.Normalize(v); t.V = MathF.Sqrt(MathF.Max(1, 2 * t.E / t.M)); }

    // 弹在船里（comp ≥ 0）、嵌在木船壳里（lodged）、贴着外壳炸了
    void Blow(ref SeaShot s, AmmoDef a, BurstDef w, SeaShip o, Vector3 p, int comp, bool lodged, float k, ref Rand r, int tell)
    {
        if (tell >= 0) B.Main.Ev[tell].G = w.W * k; if (comp >= 0) { ref var h = ref Hurt(o, HarmK.Blast, s, w.W * k, (a.M - w.W) * k, p, default, comp); if (lodged) h.Flag = HarmF.Lodged; return; }
        var q = o.World(p); if (q.Y < B.WaterY(q.X, q.Z) - .3f) { B.Say(EvT.UnderBoom, q, -1, f: w.W * k, g: -q.Y, fac: s.Fac); B.Sys.Harm.Under(q, w.W * k, s.Ship, s.Fac, s.Arm, B.Main); }
        else if (k != 1 && B.Sys.Harm is SeaDamage damage) damage.Spread(q, w, s.Ship, s.Fac, s.Arm, B.Main, -1, k);
        else B.Sys.Harm.Burst(q, w, s.Ship, s.Fac, s.Arm, B.Main);
    }

    // 弹在船里走过的一段。没有水密隔壁的船，中间没有东西隔开，按走过了哪几个舱拆开算；返回停在哪个舱
    int Along(ref SeaShot s, AmmoDef a, SeaShip o, int comp, Vector3 p, Vector3 q, in Threat t, float mult, ref float row, ref Rand r)
    {
        if (o.T.Bulk) { Inside(ref s, a, o, comp, p, q, t, mult, ref row, ref r); return comp; } var cs = o.H.Comps; var d = q - p; int last = comp; float far = -1; for (int i = 0; i < cs.Length; i++)
        {
            ref readonly var c = ref cs[i]; if (c.K == CompK.Hangar) continue; float t0 = 0, t1 = 1; if (MathF.Abs(d.Z) < 1e-4f) { if (p.Z < c.Z0 || p.Z >= c.Z1) continue; } else { float u = (c.Z0 - p.Z) / d.Z, v = (c.Z1 - p.Z) / d.Z; if (u > v) (u, v) = (v, u); t0 = MathF.Max(t0, u); t1 = MathF.Min(t1, v); } if (t1 <= t0) continue; Inside(ref s, a, o, i, p + d * t0, p + d * t1, t, mult, ref row, ref r); if (t1 > far) { far = t1; last = i; }
        }
        return last;
    }
    // 弹药库在水线以下：打得比这高的，碰到的是上面几层甲板
    public static float MagTop(HullDef H, in CompDef c) => MathF.Min(c.Y1, -.1f * H.Dr);

    // 弹在一个舱里走过的一段：打着人（结算时按这个舱里有多少人算）、炮、机器、弹药、舵机
    void Inside(ref SeaShot s, AmmoDef a, SeaShip o, int comp, Vector3 p, Vector3 q, in Threat t, float mult, ref float row, ref Rand r)
    {
        var d = q - p; float l = d.Length(); if (l < .2f || t.E < 200) return; ref var f = ref Hurt(o, HarmK.Frag, s, t.E, mult, (p + q) * .5f, d, comp); var H = o.H; f.Flag = !o.T.Bulk && (p.Y + q.Y) * .5f > H.Fb ? (byte)(HarmF.Path | HarmF.Outside) : HarmF.Path; var ms = o.Mounts; // row 弹撞过几门炮以后还剩几成劲：顺着一排炮扫过去，撞上一门慢一大截，两三门就停了
        for (int i = 0; i < H.Mounts.Length; i++) { ref readonly var m = ref H.Mounts[i]; if (row < .05f) break; if (m.K is not (MountK.Port or MountK.Casemate) || ms[i].S is MState.Gone) continue; var g = new Vector3(MathF.Sin(m.Dir), 0, MathF.Cos(m.Dir)); float cal = m.Gun >= 0 ? B.Db.Guns[m.Gun].Cal * .001f : .1f; if (Gap(p, q, m.P - g * MathF.Min(1.5f, m.Len * .4f), m.P + g * m.Len * .4f) < .3f + cal * 1.1f + a.Dc * .5f) { ref var h = ref Hurt(o, HarmK.Mount, s, t.E * row, 0, m.P, d, comp); h.Idx = (short)i; h.D = row * 2; row *= .45f; } }
        float big = 1 + t.E * 2e-8f; switch (H.Comps[comp].K) { case CompK.Engine or CompK.Boiler: if (MathF.Min(p.Y, q.Y) < H.Comps[comp].Y1 + .3f && r.F() < 1 - MathF.Exp(-l / 4)) Hurt(o, HarmK.Engine, s, t.E * mult, 0, (p + q) * .5f, d, comp); break; case CompK.Magazine: if (MathF.Min(p.Y, q.Y) < MagTop(H, H.Comps[comp])) Hurt(o, HarmK.Magazine, s, t.E * mult, 0, (p + q) * .5f, d, comp); break; case CompK.Steering: if (r.F() < 1 - MathF.Exp(-l * big / 9)) Hurt(o, HarmK.Rudder, s, t.E * mult, 0, (p + q) * .5f, d, comp); break; }
    }
    // 两条线段最近隔多远
    static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 u = b - a, v = d - c, w = a - c; float A = Vector3.Dot(u, u), B1 = Vector3.Dot(u, v), C1 = Vector3.Dot(v, v), D = Vector3.Dot(u, w), E = Vector3.Dot(v, w), k = A * C1 - B1 * B1, s = k > 1e-9f ? Math.Clamp((B1 * E - C1 * D) / k, 0, 1) : 0, t = C1 > 1e-9f ? Math.Clamp((B1 * s + E) / C1, 0, 1) : 0; if (A > 1e-9f) s = Math.Clamp((B1 * t - D) / A, 0, 1); return (w + u * s - v * t).Length();
    }

    // 一段线在船上坐人站人的那一块上空的部分（长八成、宽九成，和 Timber.Seats 的算法同一块）
    static bool Over(HullDef H, ref Vector3 a, ref Vector3 b)
    {
        var d = b - a; float t0 = 0, t1 = 1; for (int k = 0; k < 2; k++) { float p = k == 0 ? a.X : a.Z, v = k == 0 ? d.X : d.Z, h = k == 0 ? H.B * .45f : H.L * .4f; if (MathF.Abs(v) < 1e-4f) { if (MathF.Abs(p) > h) return false; continue; } float u = (-h - p) / v, w = (h - p) / v; if (u > w) (u, w) = (w, u); t0 = MathF.Max(t0, u); t1 = MathF.Min(t1, w); }
        if (t1 <= t0) return false; b = a + d * t1; a += d * t0; return true;
    }
    // 一束小弹丸到了一条船跟前：抽几条线，每条代表几颗；从甲板上人高的地方扫过去的打人，打在船壳、帆、桨上的照单发算
    bool Bundle(ref SeaShot s, AmmoDef a, SeaShip o)
    {
        var rel = s.V - o.Vel; float spd = rel.Length(), sd = Wide(s, s.P); if (spd < 5) return false; var dir = rel / spd; var r = B.Rng(s.Id, Use.SeaHit, o.Id); var right = Vector3.Normalize(Vector3.Cross(dir, MathF.Abs(dir.Y) > .95f ? Vector3.UnitX : Vector3.UnitY)); var up = Vector3.Cross(right, dir); int ns = Math.Min(s.N, 14), hit = 0; float each = s.N / (float)ns, mid = Vector3.Dot(o.A.O - s.P, dir), far = o.H.Rad * 1.1f + 2; var u = o.A.UnRot(dir); float e = .5f * a.M * spd * spd;
        for (int k = 0; k < ns; k++)
        {
            var c = s.P + right * (r.Gauss() * sd) + up * (r.Gauss() * sd); int m = (int)(each + r.F()); if (m == 0) continue; Vector3 la = o.A.Local(c + dir * (mid - far)), lb = o.A.Local(c + dir * (mid + far)); bool on = B.Sys.Hulls.Ray(o, la, lb, out var x); if (on) { var g = o.World(x.P); if (g.Y < B.WaterY(g.X, g.Z)) on = false; }
            // 露天甲板上：从人高到船舷墙顶的那一段
            float y0 = o.H.Fb + .3f, y1 = o.H.Fb + 1.75f; Vector3 pa = la, pb = on ? x.P : lb; if (o.Dmg.Open && o.T.Rowers > 0 && o.Dmg.Shell != null) { if (Over(o.H, ref pa, ref pb) && Vector3.Distance(pa, pb) > .1f) Hurt(o, HarmK.Frag, s, e, m, (pa + pb) * .5f, pb - pa, -1).Flag = HarmF.Path | HarmF.Outside; } else { Clip(ref pa, ref pb, y0, y1); var mm = (pa + pb) * .5f; float l = Vector3.Distance(pa, pb); if (l > .1f && MathF.Abs(mm.Z) < o.H.L * .5f) { float hw = o.H.HalfAt(mm.Z, o.H.Fb), w = MathF.Abs(u.X) > .05f ? MathF.Min(l, 2 * hw / MathF.Abs(u.X)) : MathF.Abs(mm.X) < hw ? l : 0; if (w > .1f) { ref var f = ref Hurt(o, HarmK.Frag, s, e, m, mm, u * w, -1); f.Flag = HarmF.Path | HarmF.Outside; } } }
            if (!on) continue; hit += m; if (a.M < .04f && a.Burst < 0) continue; var q = s; q.N = 1; q.P = o.World(x.P); q.Past = 0; Strike(ref q, a, o, x, m, k + 1);
        }
        if ((uint)s.Ship < B.Ships.Length && a.M < .04f) B.Ships[s.Ship].Tally.Hits += hit; s.N -= hit; s.Past = o.Id + 1; return s.N > 0;
    }
    static void Clip(ref Vector3 a, ref Vector3 b, float y0, float y1) { var d = b - a; if (MathF.Abs(d.Y) < 1e-5f) { if (a.Y < y0 || a.Y > y1) b = a; return; } float t0 = (y0 - a.Y) / d.Y, t1 = (y1 - a.Y) / d.Y; if (t0 > t1) (t0, t1) = (t1, t0); t0 = Math.Clamp(t0, 0, 1); t1 = Math.Clamp(t1, 0, 1); var p = a; a = p + d * t0; b = p + d * t1; }
}
