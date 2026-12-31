using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 一条船在这一步里挨的全部伤害，一次结算。只写这条船自己的块
public sealed partial class SeaDamage
{
    static int Poisson(float x, ref Rand r) { if (x <= 0) return 0; if (x > 24) return Math.Max(0, (int)(x + r.Gauss() * MathF.Sqrt(x) + .5f)); float l = MathF.Exp(-x), p = r.F(); int k = 0; while (p > l && k < 200) { k++; p *= r.F(); } return k; }
    // 一个舱里、露天甲板上现在有几个人；楼板多大
    static float Inside(SeaShip s, int c) => s.Men.Fit * (1 - s.Dmg.Open0) * s.Dmg.Share[c]; static float Outside(SeaShip s) => s.Men.Fit * s.Dmg.Open0 + s.Deck.Sum();
    static float Floor(in CompDef c) => MathF.Max(4, c.Vol / MathF.Max(1.5f, MathF.Min(2.4f, c.Y1 - c.Y0)));

    // 舱里离水 y 米高的那一层，一平方米站几个人。木帆船一个舱从舱底通到顶，开打以后八成五的人在水线以上的几层炮甲板上，底舱只有搬弹药的、伤兵
    static float Crowd(SeaShip s, int c, float y)
    {
        ref readonly var q = ref s.H.Comps[c]; float men = Inside(s, c); if (!s.Dmg.Wood || s.Dmg.Open || s.T.Bulk || q.Y1 < 1.5f) return men / Floor(q); float a = MathF.Max(4, .85f * (q.X1 - q.X0) * (q.Z1 - q.Z0)); return y > -.1f * s.H.Dr ? .85f * men / (a * MathF.Max(1, SeaStab.Of(s.H).Roof((q.Z0 + q.Z1) * .5f) / 2.1f)) : .15f * men / (a * MathF.Max(1, -q.Y0 / 2.4f));
    }

    // 打倒 x 个人（平均数，抽签），die 成当场死。船上有好几方的人时按人数摊；甲板上别船来的只减人、记在 Lost 里，来源船的账由船员那一组下一步补
    void Kill(SeaShip s, float x, float die, ref Rand r, int comp = -1, int post = -1)
    {
        int deck = s.Deck.Sum(), all = s.Men.Fit + deck, n = Math.Min(all, Poisson(x, ref r)); if (n <= 0) return; int own = comp >= 0 ? Math.Min(n, s.Men.Fit) : Math.Min(s.Men.Fit, (int)(n * (float)s.Men.Fit / all + r.F())), left = n - own;
        if (left > 0 && deck > 0) for (int f = 0; f < SeaC.MaxFac; f++) { int m = s.Deck.Men[f]; if (m == 0) continue; int k = Math.Min(m, (int)(left * (float)m / deck + r.F())); s.Deck.Men[f] = m - k; s.Deck.Lost[f] += k; }
        if (own <= 0) return; int dead = Math.Clamp((int)(own * die + r.F()), 0, own); s.Dmg.Credit(dead); s.Men.Fit -= own; s.Men.Dead += dead; s.Men.Hurt += own - dead; s.Tally.Lost += dead; int p = post >= 0 ? post : comp < 0 ? -1 : (int)(s.H.Comps[comp].K switch { CompK.Engine or CompK.Boiler => Post.Engine, CompK.Magazine => Post.Magazine, CompK.Steering => Post.Helm, CompK.Hangar => Post.Air, _ => Post.Count });
        if ((uint)p < s.Posts.Length) { int k = Math.Min(s.Posts[p], own); s.Posts[p] -= k; own -= k; } if (own > 0) { int sum = 0; foreach (int q in s.Posts) sum += q; if (sum > 0) for (int i = 0; i < s.Posts.Length && own > 0; i++) { int k = Math.Min(Math.Min(own, s.Posts[i]), (int)(own * (float)s.Posts[i] / sum + r.F())); s.Posts[i] -= k; own -= k; sum -= k; } }
    }
    // 点着：舱 c（−1 露天）添上 f 成火
    void Ignite(SeaShip s, int c, float f, SeaOut o)
    {
        if (f <= .002f) return; var d = s.Dmg; d.Live = true; if (c < 0) { d.Top = MathF.Min(1, d.Top + f * d.TopFuel); if (!d.LitTop && d.Top > .04f) { d.LitTop = true; o.Say(EvT.Fire, s.World(new Vector3(0, s.H.Fb + 1, 0)), s.Id, -1, f: d.Top); } return; }
        ref var q = ref s.Comps[c]; q.Fire = MathF.Min(1, q.Fire + f * MathF.Min(1, d.Flam[c]) * d.Fuel[c] * (1 - Wet(s, c))); if (!d.Lit[c] && q.Fire > .04f) { d.Lit[c] = true; o.Say(EvT.Fire, s.World(Mid(s.H.Comps[c])), s.Id, c, f: q.Fire); }
    }
    static Vector3 Mid(in CompDef c) => new((c.X0 + c.X1) * .5f, (c.Y0 + c.Y1) * .5f, (c.Z0 + c.Z1) * .5f);
    public static float Cap(in CompDef c) => MathF.Max(.01f, c.Vol * c.Perm * SeaC.Water); static float Wet(SeaShip s, int c) => Math.Clamp(s.Comps[c].Water / Cap(s.H.Comps[c]), 0, 1);

    public override void Settle(SeaShip s, ReadOnlySpan<Harm> hs, SeaOut o)
    {
        if (!s.Here) return; var H = s.H; var d = s.Dmg; var cs = s.Comps; var r = B.Rng(s.Id, Use.SeaHarm, 1 << 20); d.Live = true; bool wood = d.Wood; foreach (ref readonly var h in hs)
        {
            if (h.Arm is not (Weap.Fire or Weap.Self) && (h.By >= 0 || h.ByPlane >= 0)) s.HurtAt = B.Tick; if (h.Arm != Weap.None && h.Arm != Weap.Fire && h.By != s.Id && (h.By >= 0 || h.ByPlane >= 0 || s.Tally.By == Weap.None)) { s.Tally.By = h.Arm; s.Tally.ByShip = h.By; }
            d.Who = h.By != s.Id ? h.By : -1; switch (h.K)
            {
                case HarmK.Hole:
                    {
                        if (DeckPierced(s, h, o)) { s.Tally.Holes += h.A; break; }
                        int c = Comp(s, h.Comp, h.P); if ((h.Flag & HarmF.Inner) != 0) { int to = h.To - 1; if ((uint)to < s.CN) Pierce(s, c, to, h.A); break; }
                        float hole = Board(s, h, c, o);
                        if (d.Shell == null && h.Ammo >= 0)
                        {
                            // 同一块金属外板的开口只算一次。局部缺口的横向尺寸占承力截面的比例决定削弱程度。
                            // 弹束总面积分布在一片区域里，不能让小口径连射凭空形成一个大通孔。
                            float diameter = 2 * MathF.Sqrt(hole / C.PI);
                            if (diameter <= 3 * h.D) hole = d.OpenSkin(h.P, hole, c);
                            if (hole > 0)
                            {
                                float span = MathF.Max(.15f, MathF.Min(1, .06f * H.Dep));
                                Weaken(s, h.P.Z, MathF.Min(diameter, hole / span));
                            }
                        }
                        if (hole <= 0) break;
                        s.Tally.Holes += hole;
                        Leak(s, c, h.P, hole, 1, hole > .3f);
                        if (h.Ammo < 0 && h.A > .3f)
                        {
                            // 碰撞才传入破口半高，弹丸的 C 是过板速度。
                            if (d.Shell != null)
                            {
                                float tall = h.C > 0 ? h.C : MathF.Sqrt(h.A) * .5f;
                                Smash(s, h.P, h.A / (4 * tall), tall, o, h.Fac, h.V);
                            }
                            else Weaken(s, h.P.Z, 1.2f * MathF.Sqrt(h.A));
                        }
                        if (h.Ammo < 0) { ref var e = ref o.Say(EvT.ShipHole, h.P, s.Id, c, -1, 2000 * MathF.Sqrt(h.A / C.PI)); e.V = h.V.LengthSquared() > 1e-4f ? Vector3.Normalize(h.V) : new Vector3(-MathF.Sign(h.P.X), 0, 0); e.Fac = h.Fac; } break;
                    }
                case HarmK.Frag: Frags(s, h, ref r); break;
                case HarmK.Blast: Blasted(s, h, ref r, o); break;
                case HarmK.Mount: if ((uint)h.Idx < s.MN) Gun(s, h, ref r, o); break;
                case HarmK.Part: if ((uint)h.Idx < s.Parts.Length) Tower(s, h, ref r, o); break;
                case HarmK.Mast: if ((uint)h.Idx < s.Masts.Length) Mast(s, h, ref r, o); break;
                case HarmK.Sail: if ((uint)h.Idx < s.Masts.Length) { ref var m = ref s.Masts[h.Idx]; if (m.Down == 2) break; float f = MathF.Min(m.SailK, h.A); m.SailK -= f; m.K = MathF.Max(.05f, m.K - MathF.Min(.1f, MathF.Sqrt(h.A))); if (m.Down == 0 && m.K < Strain(s, m)) Fell(s, h.Idx, 2, h.P, ref r, o); if (f > .004f) o.Say(EvT.SailTear, s.World(h.P), s.Id, h.Idx, f: f); } break;
                case HarmK.Oars: { float f = MathF.Abs(h.A); ref float k = ref h.A > 0 ? ref s.W.OarL : ref s.W.OarR; float was = k; k = MathF.Max(0, k - f); if (was - k > .01f) o.Say(EvT.OarShear, s.World(new Vector3(MathF.Sign(h.A) * H.B * .6f, 0, h.P.Z)), s.Id, h.A > 0 ? 1 : -1, h.By, was - k); Kill(s, (was - k) * s.T.Rowers * .5f * .12f, .25f, ref r, -1, (int)Post.Oars); break; }
                case HarmK.Engine: Machine(s, h.Comp, h.A, h.B, ref r); break;
                case HarmK.Rudder: Helm(s, h.A, h.B, ref r); break;
                case HarmK.Magazine: { int c = Comp(s, h.Comp, h.P); float p = h.Arm == Weap.Fire ? 1 : h.B > 0 ? .75f * (1 - MathF.Exp(-h.B / 2)) : wood ? .012f : MathF.Min(.12f, h.A * 6e-10f); if (r.P(p * (1 - Damp(s, c)))) Boom(s, c, h, ref r, o); else if (h.A > 1e4f) Ignite(s, c, .05f * p, o); break; }
                case HarmK.Command: d.Head = MathF.Max(0, d.Head - MathF.Min(.8f, .1f * MathF.Pow(h.A * 1e-6f, .4f) + .08f * MathF.Sqrt(h.B))); Kill(s, 2 + h.B, .5f, ref r, -1, (int)Post.Command); break;
                case HarmK.Heat: { int c = h.Comp; float f = MathF.Min(.5f, .16f * MathF.Pow(h.A / 4e5f, .6f)) * s.K.N.Burn * (wood ? 1 : .35f); if (c < 0) { Ignite(s, -1, f, o); if (s.Masts.Length > 0 && r.P(f)) { ref var m = ref s.Masts[r.I(s.Masts.Length)]; m.SailK = MathF.Max(0, m.SailK - f); } } else Ignite(s, c, f, o); break; }
                case HarmK.Men: Kill(s, h.A, .36f, ref r, -1, h.Idx); break;
                case HarmK.Water: Quake(s, h, ref r, o); break;
                case HarmK.Shock: {
                    if (d.Flight != null && h.Arm == Weap.Bomb && h.P.Y >= H.Fly.Y - .25f)
                        d.Flight.Entry(h.P, h.V, h.D * .5f);
                    if (h.Arm == Weap.Self) { d.Flight?.Mend(s, h.B, o); break; } float e = h.A / MathF.Max(1, s.F.Mass); if ((h.Flag & HarmF.Lodged) != 0)
                    {
                        // 实心弹停在木板里。只压坏着弹一侧的纤维，未贯通时不直接制造进水孔或全船震伤。
                        if (d.Shell is { } wall && h.D > .02f && h.B > 0)
                        {
                            int side = h.P.X >= 0 ? 0 : 1, i = wall.K.At(h.P.Z);
                            float gauge = wall.K.Thickness(h.P.Z, h.P.Y);
                            float crush = MathF.Min(.5f, .5f * h.D / gauge) * MathF.Abs(h.V.X);
                            wall.Tear(h.P.Z, h.P.Y, side, .5f * h.D, .5f * h.D, crush);
                            float push = MathF.Sqrt(2000 * h.A * h.B) * crush;
                            wall.Impact(i, side, push, h.A * 1000 * crush, h.D + 2 * gauge, gauge, 0);
                        }
                        break;
                    }
                    if (e > 1.5f) { float p = Terminal.Ramp(e, 1.5f, 40); d.Gears = MathF.Max(0, d.Gears - p * .3f * r.F()); Kill(s, p * s.Men.Fit * .02f, .1f, ref r); for (int i = 0; i < s.MN; i++) if (s.Mounts[i].S == MState.Ok && r.P(p * .05f)) Out(s, i, MState.Jam, o); for (int i = 0; i < s.Masts.Length; i++) if (s.Masts[i].Down < 2 && r.P(p * .25f)) Fell(s, i, r.P(.6f) ? (byte)1 : (byte)2, h.P, ref r, o); } break; }
                case HarmK.Break: if (h.Flag == 0) { Weaken(s, h.A * H.L * .5f, 9e9f); Snap(s, h.A, s.F.Why == Fate.Magazine ? Fate.Magazine : Fate.Break, o); } break;
            }
        }
        d.Who = -1; Sum(s, o); s.W.Fire = Flames(s);
    }

    // 两个舱之间打穿了
    static void Pierce(SeaShip s, int a, int b, float area) { var d = s.Dmg; ref readonly var p = ref s.H.Comps[a]; ref readonly var q = ref s.H.Comps[b]; if (p.Up == b) d.Up[a] += area; else if (q.Up == a) d.Up[b] += area; else if (p.Fore == b) d.Fore[a] += area; else if (q.Fore == a) d.Fore[b] += area; else if (p.Side == b) d.Side[a] += area; else if (q.Side == a) d.Side[b] += area; }
    // 船身骨架在 z 这一段少了宽 w 米的一条
    static void Weaken(SeaShip s, float z, float w) { var d = s.Dmg; if (d.Shell is { } b) { b.Loose(z, MathF.Min(1, w / (2 * s.H.Dep + s.H.B))); return; } int i = Math.Clamp((int)((z / s.H.L + .5f) * SeaDmg.Bins), 0, SeaDmg.Bins - 1); d.Cut[i] = 1 - (1 - d.Cut[i]) * (1 - MathF.Min(1, w / (2 * s.H.Dep + s.H.B))); }

    // 破片、木片、弹丸扫过
    void Frags(SeaShip s, in Harm h, ref Rand r)
    {
        var H = s.H; bool open = h.Comp < 0 || (h.Flag & HarmF.Outside) != 0; int c = open ? -1 : Comp(s, h.Comp, h.P); float men = open ? Outside(s) : 0, dens = open ? men / MathF.Max(6, H.Deck * .8f) : Crowd(s, c, h.P.Y), hit = Terminal.PInc(MathF.Min(h.A, 5e4f), Zone.Abdomen);
        if ((h.Flag & HarmF.Path) != 0) { float l = h.V.Length(); if (s.Dmg.Open && s.T.Rowers > 0 && s.Dmg.Shell != null) { Kill(s, h.B * l * Benches(s, h.P, h.V, h.D) * hit, h.A > 5000 ? .5f : .3f, ref r); return; } if (open && (uint)h.Comp < s.CN) { Kill(s, h.B * Crowd(s, h.Comp, h.P.Y) * l * (.35f + h.D) * .45f * hit, h.A > 5000 ? .5f : .3f, ref r, h.Comp); l *= .5f; } Kill(s, h.B * dens * l * (open ? .4f : .35f + h.D) * (open ? .85f : .45f) * hit, h.A > 5000 ? .5f : .3f, ref r, c); return; }
        if (!open) { Kill(s, h.B * dens * 4.5f * (s.Dmg.Wood ? .12f : .16f) * hit, .3f, ref r, c); return; }
        // 外面飞来的：人、天线、帆、薄船壳
        float face = H.L * (H.Fb + 2); Kill(s, h.B * .45f * men / face * hit, .3f, ref r); float e = h.B * h.A; for (int i = 0; i < H.Parts.Length; i++) if ((H.Parts[i].Eye || H.Parts[i].Radar) && s.Parts[i].Down == 0 && h.C < 40 && r.P(Terminal.Ramp(e, 3e4f, 6e6f) * .35f)) { s.Parts[i].Down = 1; s.Parts[i].At = B.Tick; s.Parts[i].K = MathF.Min(s.Parts[i].K, .6f); }
        for (int i = 0; i < s.Masts.Length; i++) if (s.Masts[i].Down < 2) s.Masts[i].SailK = MathF.Max(0, s.Masts[i].SailK - h.B * 2e-4f / s.Masts.Length);
        if (!s.Dmg.Wood && h.P.Y <= 1.4f && h.D > 0 && h.A > Terminal.EReq(3, h.D, H.Skin * 1000, Terminal.Mild, .8f)) { float k = h.B * .3f; Leak(s, Near(H, h.P), new Vector3(h.P.X, h.P.Y + r.R(-.5f, 1), h.P.Z), k * C.PI * .25f * h.D * h.D * 1.5f, k); }
    }

    // 在船里、嵌在船壳里、贴着外壳炸了
    void Blasted(SeaShip s, in Harm h, ref Rand r, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; int c = Comp(s, h.Comp, h.P); ref readonly var q = ref H.Comps[c]; ref var m = ref s.Comps[c]; float kg = h.A, cb = MathF.Cbrt(kg); bool outside = (h.Flag & HarmF.Outside) != 0, lodged = (h.Flag & HarmF.Lodged) != 0; var a = h.Ammo >= 0 ? B.Db.AmmoOf(h.Ammo) : null; var w = a != null && a.Burst >= 0 ? B.Db.BurstOf(a.Burst) : null;
        bool held = H.Fly != null ? DeckBlast(s, h, outside, o, out float escaped)
                                  : WeatherDeck(s, h, c, outside, o, out escaped);
        // 船壳上开多大的口子：炸的地方离船壳越远越小
        float hx = H.HalfAt(h.P.Z, h.P.Y), side = outside || lodged ? 0 : MathF.Min(MathF.Abs(hx - MathF.Abs(h.P.X)), MathF.Max(0, h.P.Y + H.Dr) + 1), mm = ShellMm(s, h.P, outside && h.D > 0), rad = Tear(kg, mm * .001f, d.Wood) * (outside ? .5f : lodged ? 1 : .6f) * MathF.Max(0, 1 - (outside ? h.C : side) / (1.2f * cb + .3f)); bool deck = outside && h.D > 0; float vol = MathF.Max(8, q.Vol * MathF.Max(.3f, q.Perm) * (1 - Wet(s, c))) * (q.Tight ? 1 : 1.5f), vent = outside || q.K == CompK.Hangar ? 0 : .4f * cb * cb * Terminal.Ramp(Room(kg, vol), 1.2f, 9) * MathF.Min(1, 14 / MathF.Max(1, d.Wood ? mm * .03f : mm)); bool panels = BlastBoards(s, h, o, cb, outside, deck);
        if (!panels && !deck && (rad > (d.Wood ? .05f : mm * .002f) || vent > .02f))
        {
            float area = .6f * C.PI * rad * rad + vent;
            var at = new Vector3(MathF.Sign(h.P.X == 0 ? 1 : h.P.X) * hx, h.P.Y, h.P.Z);
            if (d.Shell == null) area = d.OpenSkin(at, area, c);
            if (area > 0)
            {
                Leak(s, c, at, area, 1, area > .3f);
                s.Tally.Holes += area;
                float opening = MathF.Sqrt(area / (.6f * C.PI));
                Weaken(s, h.P.Z, 1.2f * opening);
                if (area > .03f)
                {
                    ref var ev = ref o.Say(EvT.ShipHole, at, s.Id, c, -1, opening * 2000, kg);
                    ev.V = new Vector3(-MathF.Sign(at.X), 0, 0);
                    ev.Fac = h.Fac;
                }
            }
        }
        if (outside)
        {
            // 外爆的逸散随距离增大，远处飞片另算。扩大的查找半径不意味着全量装药进了舱。
            float contact = 1 - Terminal.Ramp(h.C / cb, .35f, 1.45f);
            Kill(s, contact * Outside(s) / MathF.Max(6, H.Deck) * C.PI * 9 * cb * cb * (deck ? .5f : .12f), .4f, ref r);
            if (contact <= 0 || held || !panels && rad <= (d.Wood ? .05f : mm * .002f)) return;
            // 贴着厚板炸出小孔，只有通过开口的冲击能进舱。外爆不能当作弹已穿过装甲、在弹药库内起爆。
            float passage = panels || deck ? 1 : MathF.Min(1, rad * rad / (.25f * cb * cb));
            kg *= .3f * contact * passage;
            cb = MathF.Cbrt(kg);
        }
        if (q.K == CompK.Hangar) d.Flight?.Hangar(q, 2.2f * MathF.Cbrt(kg), 1 - escaped);
        float bar = Room(kg * (1 - escaped), vol), n = w != null ? w.NFrag * (w.FragEff > 0 ? w.FragEff : .3f) : 30 * MathF.Sqrt(kg), men = Inside(s, c), skin = 6 * MathF.Pow(vol, .667f), cover = 1 - MathF.Exp(-n * .5f * .6f / skin);
        float down = MathF.Max(Terminal.Ramp(bar * 100, 50, 400), cover); Kill(s, men * down, .45f, ref r, c); float hurt = 1 - MathF.Exp(-bar / 2.5f); m.Hurt = 1 - (1 - m.Hurt) * (1 - hurt); if (!panels) Weaken(s, h.P.Z, .6f * cb);
        // 舱壁、甲板撑不住就塌：普通舱壁扛半个到三个大气压
        float open = Terminal.Ramp(bar, .5f, 3); if (open > 0 || n > 0) for (int k = 0; k < 5; k++) { int t = k switch { 0 => q.Fore, 1 => q.Aft, 2 => q.Up, 3 => q.Side, _ => DirectlyBelow(H, c, h.P) }; if ((uint)t >= s.CN) continue; float gap = r.F() < open ? r.R(.3f, 1) * MathF.Min(8, .4f * cb * cb) : 0; gap += MathF.Min(.1f, n * 2e-5f * r.F()); if (gap > 0) Pierce(s, c, t, gap); if (gap > .3f) {
                if (t == H.Hang && t == q.Up)
                {
                    float dz = MathF.Max(.5f, H.Comps[t].Y0 - h.P.Y);
                    float share = gap / (gap + C.PI * dz * dz);
                    d.Flight?.Hangar(H.Comps[t], 2.2f * cb, share);
                }
                ref var z = ref s.Comps[t]; z.Hurt = 1 - (1 - z.Hurt) * (1 - hurt * .4f); Kill(s, Inside(s, t) * down * .3f, .4f, ref r, t); if (!outside && H.Comps[t].K == CompK.Magazine && r.P(.5f * (1 - MathF.Exp(-kg / 40)) * (1 - Damp(s, t)) * Low(s, t, h.P.Y, kg, cb))) Boom(s, t, h, ref r, o); } }
        for (int i = 0; i < s.MN; i++) { ref readonly var g = ref H.Mounts[i]; if (g.Mate < 0 || g.Comp != c || s.Mounts[i].S >= MState.Out) continue; bool shut = g.K is MountK.Port or MountK.Casemate; float l = Vector3.Distance(shut ? g.P : new Vector3(g.P.X, MathF.Min(g.P.Y, h.P.Y + 2), g.P.Z), h.P), kpa = Terminal.Kpa(kg * (shut ? 1.6f : 1), MathF.Max(.5f, l)), p = Terminal.Ramp(kpa, 200, 1600) * (shut ? 1 : g.Plate > 60 ? .2f : .6f); if (r.P(p)) Out(s, i, kpa > 2500 && shut ? MState.Gone : r.P(.45f) ? MState.Jam : MState.Out, o); }
        for (int i = 0; i < s.Masts.Length; i++) if (s.Masts[i].Down < 2 && MathF.Abs(H.Masts[i].P.Z - h.P.Z) < 1.2f * cb + H.Masts[i].Dia) { s.Masts[i].K -= .35f * kg / (kg + 3); if (s.Masts[i].K < .3f) Fell(s, i, 2, H.Masts[i].P, ref r, o); }
        if (q.K is CompK.Engine or CompK.Boiler) d.Gears = MathF.Max(0, d.Gears - hurt * .12f); if (q.K == CompK.Steering && r.P(hurt + .1f)) Helm(s, 0, kg, ref r); d.Elec = MathF.Max(.05f, d.Elec - hurt * (.25f * r.F() + MathF.Min(1, kg / (.008f * MathF.Max(60, s.Mass0))) * r.R(.2f, .8f))); if (d.Mid[c] >= 0 && r.F() < Terminal.Ramp(bar, .5f, 3)) d.Mid[c] += r.R(.3f, 1) * MathF.Min(8, .4f * cb * cb); // 药量和船比，小船挨一下全船断电
        float spark = MathF.Min(1, (.22f * MathF.Sqrt(kg) + (w?.Fire ?? 0) * .5f) * s.K.N.Burn); if (r.P(spark)) Ignite(s, c, (1 - escaped) * (.03f + .1f * r.F()) * (1 + (w is { Fire: > 1 } ? 2 : 0) + MathF.Min(1, kg * .012f)), o); if (!outside && q.K == CompK.Magazine && r.P(.8f * (1 - MathF.Exp(-kg / 1.5f)) * (1 - .9f * Damp(s, c)) * Low(s, c, h.P.Y, kg, cb))) Boom(s, c, h, ref r, o); // 炸在弹药库上面几层的，火要顺着舱口、扬弹井下去才行
    }
    // 在弹药库那一段炸了，够不够得着弹药。炸在库里：弹药只占舱里一块（每立方米约 250 公斤，连架子带过道），离它一个药量立方根以内才引得爆，照体积比算。
    // 炸在上面几层：火要顺着扬弹井下去，大弹才有几分可能（日德兰的英国船约百分之几），中小口径的很少（定远、镇远各挨一两百发没炸）
    float Low(SeaShip s, int c, float y, float kg, float cb)
    {
        ref readonly var q = ref s.H.Comps[c]; float top = SeaRounds.MagTop(s.H, q); if (y >= top + .3f * cb) return .06f * kg / (kg + 25);
        float a = MathF.Cbrt(Stock(s, c) / 250) + cb, vol = q.Vol * Math.Clamp((top - q.Y0) / MathF.Max(.1f, q.Y1 - q.Y0), .1f, 1); return MathF.Min(1, a * a * a / MathF.Max(1, vol));
    }
    static int Below(HullDef H, int c) { for (int i = 0; i < H.Comps.Length; i++) if (H.Comps[i].Up == c) return i; return -1; }

    // ---- 炮座 ----
    float Tons(in MountDef g) => (g.Gun >= 0 ? B.Db.Guns[g.Gun].Mass * .001f * Math.Max(1, (int)g.Barrels) * 1.8f : 3) + g.Plate * .02f;
    void Out(SeaShip s, int i, MState to, SeaOut o)
    {
        ref var m = ref s.Mounts[i]; if (m.S >= to && m.S != MState.Flooded) return; m.S = to; m.Load = 0; m.Hurt = to switch { MState.Jam => .5f, MState.Out => .8f, _ => 1 }; o.Say(EvT.MountOut, s.World(s.H.Mounts[i].P), s.Id, i, (int)to, Tons(s.H.Mounts[i]) * 1000);
        if (s.H.Mounts[i].Mate > 0 && to is MState.Out or MState.Gone)
        {
            // 炮塔整个报废时第二管也不能再放。只有一个网格和一条炮塔飞走的事件。
            ref var other = ref s.Mounts[i + 1];
            if (other.S < to || other.S == MState.Flooded) { other.S = to; other.Load = 0; other.Hurt = m.Hurt; }
        }
    }
    void Gun(SeaShip s, in Harm h, ref Rand r, SeaOut o)
    {
        int i = h.Idx; ref readonly var g = ref s.H.Mounts[i]; ref var m = ref s.Mounts[i]; if (m.S == MState.Gone) return; if (h.Arm is Weap.Fire or Weap.Self) { if (h.Arm == Weap.Fire) Out(s, i, h.B > 0 ? MState.Gone : MState.Out, o); else if (h.A < 0) { if (m.S == MState.Flooded) m.S = MState.Jam; } else if (m.S is MState.Ok or MState.Jam) Out(s, i, MState.Flooded, o); return; } float t = MathF.Max(.05f, Tons(g)); void Men(SeaShip q, float share, ref Rand k) // 编制表上每门炮都站满了人，真的在炮位上的没那么多（两舷的炮只够一舷用）：打倒几个照真的算
        {
            int was = Math.Max(0, (int)q.Mounts[i].Crew), n = Math.Min(was, Poisson(was * share, ref k)); if (n <= 0) return; q.Mounts[i].Crew = (short)(was - n); int sum = 0, posted = (int)Post.Guns < q.Posts.Length ? q.Posts[(int)Post.Guns] : 0; foreach (ref readonly var z in q.Mounts) sum += Math.Max(0, (int)z.Crew); Kill(q, n * (posted > 0 ? MathF.Min(1, posted / (float)Math.Max(1, sum + n)) : 1), .5f, ref k, -1, (int)Post.Guns);
        }
        if ((h.Flag & HarmF.Outside) != 0)
        {
            if (h.C > 0) // 附近炸的：冲击波和破片
            {
                float kpa = Terminal.Kpa(h.B, h.C); bool shield = g.K == MountK.Turret && g.Plate > 20; float p = Terminal.Ramp(kpa, shield ? 600 : 160, shield ? 5000 : 1500), hit = 1 - MathF.Exp(-h.D * (shield ? .01f : .6f)); if (r.P(p)) Out(s, i, kpa > 3500 && !shield ? MState.Gone : r.P(.5f) ? MState.Jam : MState.Out, o); else if (r.P(hit * (shield ? .1f : .12f))) Out(s, i, MState.Jam, o); Men(s, MathF.Max(p, hit * .7f), ref r); return;
            }
            float e = h.A / (1e6f + 3.2e6f * MathF.Sqrt(t)); m.Hurt = MathF.Min(1, m.Hurt + .1f); if (r.P(MathF.Min(.35f, e))) Out(s, i, MState.Jam, o); if (h.B > 0) Men(s, .1f, ref r); return;             // 没打穿也会震坏座圈、卡住：十五六寸弹正中千吨的炮塔，三回里有一回（俾斯麦、让·巴尔、沙恩霍斯特都是这么哑的）
        }
        if (h.B > 0) // 在炮位里炸了
        {
            bool gone = h.B > 6 + t * .4f; Out(s, i, gone ? MState.Gone : r.P(.85f) || h.B > 3 ? MState.Out : MState.Jam, o); Men(s, MathF.Min(.95f, .5f + .1f * h.B), ref r); Weaken(s, g.P.Z, .4f * MathF.Cbrt(h.B)); int c = g.Mag; if (g.Comp >= 0) Ignite(s, Comp(s, g.Comp, g.P), .05f + .08f * r.F(), o);
            if ((uint)c < s.CN && m.Left > 0 && g.K is MountK.Turret or MountK.Casemate && r.P((s.Dmg.Wood ? .02f : .035f) * s.K.N.Flash * (1 - Damp(s, c)))) Boom(s, c, h, ref r, o); return;                    // 火顺着扬弹井窜下去
        }
        float k = h.A / (1.1e5f * t); if (r.P(MathF.Min(.9f, k))) { if (m.Barrels > 1 && r.P(.4f)) { m.Barrels--; m.Hurt += .2f; } else Out(s, i, k > 25 && g.K != MountK.Turret ? MState.Gone : r.P(.35f) ? MState.Jam : MState.Out, o); } Men(s, .25f * (h.D > 0 && h.B <= 0 && g.K is MountK.Port or MountK.Casemate ? MathF.Min(1, h.D) : 1), ref r);
    }

    // ---- 上层建筑零件 ----
    void Tower(SeaShip s, in Harm h, ref Rand r, SeaOut o)
    {
        int i = h.Idx;
        ref var u = ref s.Parts[i];
        ref readonly var q = ref s.H.Parts[i];
        if (u.Down == 2) return;
        var d = s.Dmg;
        float vol = MathF.Max(1, 8 * q.Half.X * q.Half.Y * q.Half.Z), hard = q.K == 2 ? 8 : 1 + q.Mm * .02f;
        bool near = (h.Flag & HarmF.Outside) != 0;
        float loss = (h.B * 4.2e6f * (near ? .5f : 1) + h.A * .3f) / (vol * 1.6e5f * hard);
        if ((h.Flag & HarmF.Path) != 0 && h.D > 0)
        {
            // 空心构件靠外壁支撑。横穿时两道缺口切断纵向传力，击穿小筒、支柱比擦过大块舱壁影响更大。
            // 横向来弹穿过左右两壁，纵向来弹穿过前后两壁，按各自受力面宽度折算。
            float torn = .5f * h.D * (MathF.Abs(h.V.X) / q.Half.Z + MathF.Abs(h.V.Z) / q.Half.X);
            float baseLoad = 1 - Terminal.Ramp(h.P.Y - q.C.Y, -q.Half.Y, q.Half.Y);
            loss = MathF.Max(loss, torn * (.5f + baseLoad));
        }
        u.K = MathF.Max(0, u.K - loss);
        // 缺损达到受力壁的三分之一就报受损，支撑完全丧失时才连带压在上面的部件倒下。
        float damaged = (h.Flag & HarmF.Path) != 0 ? 2f / 3 : .45f;
        byte now = u.K <= 0 ? (byte)2 : u.K < damaged ? (byte)1 : (byte)0;
        if (now == 0 && (q.Eye || q.Radar) && u.Down == 0 && r.P(MathF.Min(.7f, (near ? .06f : .15f) * MathF.Sqrt(h.B) + h.A * 3e-9f))) now = 1; if (now > u.Down) Drop(s, i, now, o, true);
        float dens = Outside(s) / MathF.Max(6, s.H.Deck); if (q.K is 1 or 2) { float p = near ? .15f * MathF.Min(1, h.B) : 1, hit = p * (.06f * MathF.Sqrt(h.B) + .05f * MathF.Pow(h.A * 1e-6f, .35f)) / (q.K == 2 ? 1 : MathF.Max(1, vol / 900)); d.Head = MathF.Max(0, d.Head - hit * r.R(.5f, 1.8f)); Kill(s, p * MathF.Min(25, 1.5f + h.B), .5f, ref r, -1, (int)Post.Command); if (!near && r.P(.12f + .02f * h.B)) d.Steer = MathF.Min(d.Steer, .6f); } else if (h.B > .5f && !near) Kill(s, dens * 9 * MathF.Pow(h.B, .667f) + .5f, .4f, ref r);
        if (q.K == 3) d.Flue = MathF.Max(.4f, d.Flue - (now == 2 ? .35f : .04f * MathF.Sqrt(h.B))); if (h.B > .1f && !near && (q.Fire || r.P(.3f))) { if (r.P(MathF.Min(.6f, .15f * MathF.Sqrt(h.B)) * s.K.N.Burn)) Ignite(s, q.Comp, (.03f + .06f * r.F()) * (q.Comp < 0 && !d.Wood ? .7f : 1), o); }
    }

    // 上层零件坏了、塌了。塌了的话压在它上面的零件、炮座一起没；settle 是在结算那一段（炮座只有那时能改）
    void Drop(SeaShip s, int i, byte how, SeaOut o, bool settle)
    {
        ref var u = ref s.Parts[i]; if (u.Down >= how) return; var H = s.H; u.Down = how; u.At = B.Tick; if (how == 2) u.K = 0; o.Say(EvT.ShipHurt, s.World(H.Parts[i].C), s.Id, i, how, u.K); if (how < 2 || !H.Real) return;
        for (int k = 0; k < H.Parts.Length; k++) if (k != i && H.Parts[k].On == i) Drop(s, k, 2, o, settle); for (int k = 0; k < s.MN; k++) if (H.Mounts[k].On == i && s.Mounts[k].S != MState.Gone) { if (settle) Out(s, k, MState.Gone, o); else { ref var h = ref o.Hurt(s.Id, HarmK.Mount, Weap.Fire, -1, 255, 0); h.Idx = (short)k; h.B = 1; h.P = H.Mounts[k].P; } }
    }

    // ---- 桅：每一发削掉一块，穿过帆的打断几根索具，剩下的撑不住帆就倒 ----
    float Strain(SeaShip s, in MastS m) => .22f + .02f * MathF.Min(12, B.Wind.Length()) * s.Way.Sail * m.SailK;
    void Mast(SeaShip s, in Harm h, ref Rand r, SeaOut o)
    {
        int i = h.Idx; ref var m = ref s.Masts[i]; ref readonly var q = ref s.H.Masts[i]; if (m.Down == 2) return; float u = Math.Clamp((h.P.Y - q.P.Y) / MathF.Max(1, q.H), 0, 1), dia = MathF.Max(.05f, q.Dia * (1 - .6f * u)), cut = MathF.Min(1, .85f * MathF.Min(1, h.D / dia) * MathF.Max(1, h.B)); if (h.A < 2e4f * dia) cut *= .3f; float load = Strain(s, m);
        if (u > .45f && m.Down == 0) { if (r.P(cut * 1.1f)) { Fell(s, i, 1, h.P, ref r, o); return; } m.K -= cut * .35f; } else m.K -= cut; if (m.K < load) Fell(s, i, 2, h.P, ref r, o);
    }
    void Fell(SeaShip s, int i, byte how, Vector3 at, ref Rand r, SeaOut o, bool kill = true)
    {
        ref var m = ref s.Masts[i]; if (m.Down >= how) return; ref readonly var q = ref s.H.Masts[i]; m.Down = how; m.At = B.Tick; var w = s.A.UnRot(B.Wind); m.Fall = r.P(.7f) && (w.X * w.X + w.Z * w.Z) > 1 ? MathF.Atan2(w.X, w.Z) + r.R(-.5f, .5f) : r.R(-C.PI, C.PI); if (how == 2) { m.K = 0; m.SailK = 0; } else m.SailK *= .5f; o.Say(EvT.MastFall, s.World(how == 2 ? new Vector3(q.P.X, MathF.Max(at.Y, q.P.Y), q.P.Z) : q.P + new Vector3(0, q.H * .55f, 0)), s.Id, i, how, m.Fall); if (kill) Kill(s, how == 2 ? 6 * MathF.Min(1, q.H / 45) : 2 * MathF.Min(1, q.H / 45), .35f, ref r);
    }

    // ---- 机器、舵 ----
    void Machine(SeaShip s, int c, float j, float kg, ref Rand r) { var d = s.Dmg; float hit = MathF.Min(.7f, .09f * MathF.Pow(j * 1e-6f, .35f) * MathF.Pow(4000 / MathF.Max(60, s.Mass0), .25f) + .05f * MathF.Sqrt(kg)) * r.R(.4f, 1.6f); if (c < 0) { d.Screw = MathF.Max(0, d.Screw - hit / Math.Max(1, s.T.Screws) * 1.5f); return; } ref var q = ref s.Comps[Math.Min(c, s.CN - 1)]; q.Hurt = MathF.Min(1, q.Hurt + hit); Kill(s, 1.5f * hit * 10, .5f, ref r, c); }
    void Helm(SeaShip s, float j, float kg, ref Rand r)
    {
        var d = s.Dmg; float hit = MathF.Min(1, (.16f * MathF.Pow(MathF.Max(0, j) * 1e-6f, .4f) * MathF.Pow(3000 / MathF.Max(40, s.Mass0), .25f) + .07f * MathF.Sqrt(kg)) * r.R(.4f, 1.8f)); d.Steer = MathF.Max(0, d.Steer - hit); if (r.P(hit * .6f) && !s.W.RudderJam) { s.W.RudderJam = true; s.W.RudderAt = s.Way.Rudder; d.JamAt = B.Tick; }
    }

    // ---- 水下爆炸：贴着炸是大口子，隔着炸是震，在龙骨底下炸会折断船 ----
    void Quake(SeaShip s, in Harm h, ref Rand r, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; float kg = h.A, gap = h.B, sf = Shock(kg, gap + .3f), deep = MathF.Max(0, -(h.P.Y + h.V.Y)); bool under = h.C > 0; int c = Comp(s, h.Comp, h.P);
        if (s.T.Sub) { float z = Terminal.Ramp(sf, .12f, .8f); s.Sub.Battery = MathF.Max(0, s.Sub.Battery - .3f * z * r.F()); s.Sub.Air = MathF.Max(0, s.Sub.Air - .15f * z * r.F()); float p = Terminal.Ramp(sf, .28f, .85f); if (gap > 1.2f) { if (r.P(p)) { float a = .02f + .5f * p * p * r.F(); Leak(s, c, h.P, a, 1, a > .3f); Tell(s, h, c, a, o); } } else Rip(s, h, c, ref r, o); }
        else { float wide = Tear(kg, Shell(s, h.P, kg), d.Wood); if (gap < wide * .75f) Rip(s, h, c, ref r, o); else if (sf > .35f) { float a = MathF.Min(3, .15f * MathF.Pow(sf, 1.5f)) * r.F(); if (a > .004f) { Leak(s, c, h.P, a, 1 + a * 20); Tell(s, h, c, a, o); } } }
        // 气泡把船中间顶起来又放下：药量、深浅定气泡多大，和船宽比
        float bub = 3.5f * MathF.Cbrt(kg / (deep + 10)), whip = Math.Clamp(sf * (under ? .85f : .3f), 0, 1) * MathF.Min(1, bub / (.8f * H.B)); if (whip > .03f) Weaken(s, h.P.Z, whip * (2 * H.Dep + H.B)); if (under && gap < bub) Weaken(s, h.P.Z, 1.2f * bub);
        // 震坏机器、炮、天线、灯；人被震断腿。机器在船里头，贴着船边炸的小炸药离它还有半个船宽
        float inn = under ? 0 : MathF.Abs(h.P.X), shake = Terminal.Ramp(Shock(kg, gap + .3f + .25f * inn), .12f, 1.1f); if (shake <= 0) return; for (int i = 0; i < s.CN; i++) { if (H.Comps[i].K is not (CompK.Engine or CompK.Boiler)) continue; float l = MathF.Max(0, MathF.Max(H.Comps[i].Z0 - h.P.Z, h.P.Z - H.Comps[i].Z1)), q = Terminal.Ramp(Shock(kg, gap + .3f + l * .6f + .5f * inn), .12f, .7f); s.Comps[i].Hurt = MathF.Min(1, s.Comps[i].Hurt + q * r.R(.35f, .95f)); } d.Gears = MathF.Max(0, d.Gears - .3f * shake * r.F()); float at = MathF.Abs(H.Stern.Z - h.P.Z); if (Shock(kg, gap + at * .7f) is > .4f and var g) { d.Steer = MathF.Max(0, d.Steer - .5f * MathF.Min(1, g) * r.F()); d.Screw = MathF.Max(0, d.Screw - .5f * MathF.Min(1, g) * r.F()); if (r.P(.35f * MathF.Min(1, g)) && !s.W.RudderJam) { s.W.RudderJam = true; s.W.RudderAt = s.Way.Rudder; d.JamAt = B.Tick; } }
        d.Elec = MathF.Max(.05f, d.Elec - .5f * shake * r.F()); for (int i = 0; i < s.MN; i++) if (s.Mounts[i].S == MState.Ok) { float q = Terminal.Ramp(Shock(kg, gap + .3f + .5f * Vector3.Distance(H.Mounts[i].P, h.P)), .1f, .9f); if (r.P(q * .3f)) Out(s, i, MState.Jam, o); } for (int i = 0; i < H.Parts.Length; i++) if ((H.Parts[i].Eye || H.Parts[i].Radar) && s.Parts[i].Down == 0 && r.P(.4f * Terminal.Ramp(Shock(kg, gap + .3f + .4f * Vector3.Distance(H.Parts[i].C, h.P)), .1f, .8f))) { s.Parts[i].Down = 1; s.Parts[i].At = B.Tick; o.Say(EvT.ShipHurt, s.World(H.Parts[i].C), s.Id, i, 1, s.Parts[i].K); }
        Kill(s, s.Men.Fit * .09f * shake * MathF.Min(1, 60 / H.L), .05f, ref r);
    }
    // 水下炸的地方外壳多厚（米）：装甲带一般只到水下两米来深，再往下就是薄壳。炸得越大，越要往下多看一截：炸点在装甲带下沿附近时，底下的薄壳照样撕开
    float Shell(SeaShip s, Vector3 p, float kg) { p.Y -= .2f * MathF.Cbrt(kg); return p.Y > -2.5f && !s.Dmg.Wood ? MathF.Max(s.H.Skin, ShellMm(s, p, false) * .001f) : s.H.Skin; }
    // 撕开的口子：摊到破口够得着的几个外舱；再看炸力穿不穿得过防雷的隔舱
    void Rip(SeaShip s, in Harm h, int c, ref Rand r, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; float kg = h.A; bool under = h.C > 0; int coat = 0; for (int i = 0; i < s.CN; i++) { ref readonly var q = ref H.Comps[i]; if (q.K is CompK.Void or CompK.Tank && q.Side >= 0 && h.P.Z >= q.Z0 && h.P.Z <= q.Z1 && (q.X0 + q.X1) * h.P.X > 0) coat++; } float rad = Tear(kg, Shell(s, h.P, kg), d.Wood) * (coat > 0 ? .8f : 1) * MathF.Max(.3f, 1 - h.B / 12), reach = .27f * MathF.Sqrt(kg), area = .6f * C.PI * rad * rad; rad = MathF.Min(rad, H.L * .3f); area = MathF.Min(area, 2 * rad * H.Dep); float used = 0; bool boom = false;
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < s.CN; i++)
        {
            ref readonly var q = ref H.Comps[i]; float z = MathF.Min(q.Z1, h.P.Z + rad) - MathF.Max(q.Z0, h.P.Z - rad); if (z <= .02f || q.Y0 > h.P.Y + rad || q.Y1 < h.P.Y - rad && !under) continue; float hx = H.HalfAt(Math.Clamp(h.P.Z, q.Z0, q.Z1), h.P.Y), deep = under ? MathF.Max(0, q.Y0 + H.Dr) : MathF.Max(0, h.P.X >= 0 ? hx - q.X1 : q.X0 + hx), full = Cap(q); bool outer = deep < 1.2f; float share = Math.Clamp(z / (2 * rad), 0, 1);
            if (pass == 0) { if (!outer) continue; used += share; float a = area * share; var at = new Vector3(under ? 0 : MathF.Sign(h.P.X) * hx, h.P.Y, Math.Clamp(h.P.Z, q.Z0, q.Z1)); Leak(s, i, at, a, 1, true); s.Tally.Holes += a; }
            else if (!outer) { if (deep > reach * 1.3f) continue; float thru = MathF.Max(0, 1 - deep / reach); thru *= MathF.Sqrt(thru); if (d.Mid[i] >= 0 && thru > .3f) d.Mid[i] += area * share * .1f * thru; float a = area * share * (.35f * thru + .0025f) * r.R(.4f, 1); Leak(s, i, new Vector3(MathF.Sign(h.P.X) * MathF.Max(0, hx - deep), h.P.Y, Math.Clamp(h.P.Z, q.Z0, q.Z1)), a, 1 + a * 5, a > .3f); }
            if (pass == 0 || deep < reach) { float hard = pass == 0 ? 1 : MathF.Sqrt(MathF.Max(0, 1 - deep / reach)); s.Comps[i].Hurt = 1 - (1 - s.Comps[i].Hurt) * (1 - .8f * share * hard); Kill(s, Inside(s, i) * MathF.Min(.8f, share * 1.2f) * hard, .75f, ref r, i); if (s.Dmg.Wood || r.P(.12f)) Ignite(s, i, .06f * r.F(), o); if (q.K == CompK.Magazine && !boom && r.P((d.Wood ? .15f : .05f) * hard * hard)) { boom = true; Boom(s, i, h, ref r, o); } }
            // 没关严的水密门、通风管、震裂的管子：损管练得越好越少
            if (q.Tight) { float ajar = .5f / (s.K.FireMen * s.K.FireMen * s.K.FireMen); if (q.Fore >= 0 && r.P(ajar)) d.Fore[i] += r.R(.02f, .25f); if (q.Aft >= 0 && r.P(ajar)) d.Fore[q.Aft] += r.R(.02f, .25f); if (q.Up >= 0 && r.P(ajar)) d.Up[i] += r.R(.02f, .25f); }
            // 隔壁震裂、铆钉震松
            if (z > 0 && (h.P.Z - rad < q.Z0 + 1 || h.P.Z + rad > q.Z1 - 1)) { if (h.P.Z + rad > q.Z1 - .5f && q.Fore >= 0) d.Fore[i] += share * MathF.Min(3, area * .05f) * r.F(); if (h.P.Z - rad < q.Z0 + .5f && q.Aft >= 0) d.Fore[q.Aft] += share * MathF.Min(3, area * .05f) * r.F(); } if (q.Up >= 0) d.Up[i] += share * MathF.Min(4, area * .06f) * r.F();
        }
        if (used <= 0) { Leak(s, c, h.P, area, 1, true); s.Tally.Holes += area; } Weaken(s, h.P.Z, 2.2f * rad); Tell(s, h, c, area, o); if (MathF.Abs(h.P.Z - H.Stern.Z) < rad + H.L * .06f) { d.Steer = MathF.Max(0, d.Steer - r.R(.3f, 1)); d.Screw = MathF.Max(0, d.Screw - r.R(.2f, 1)); if (r.P(.5f)) { s.W.RudderJam = true; s.W.RudderAt = s.Way.Rudder; d.JamAt = B.Tick; } }
    }
    void Tell(SeaShip s, in Harm h, int c, float area, SeaOut o) { ref var e = ref o.Say(EvT.ShipHole, h.P, s.Id, c, -1, 2000 * MathF.Sqrt(area / C.PI), h.A); e.V = h.V.LengthSquared() > .01f ? -Vector3.Normalize(h.V) : new Vector3(-MathF.Sign(h.P.X), 0, 0); e.Fac = h.Fac; }

    // ---- 弹药库 ----
    // 一座库里还剩多少（千克 TNT）：发射药按炮口动能倒推，效率三成（黑火药打圆弹只有一成半），加上弹里、雷里、导弹里的装药
    public float Stock(SeaShip s, int c)
    {
        float kg = 0; for (int i = 0; i < s.MN; i++) { ref readonly var g = ref s.H.Mounts[i]; if (g.Mag != c) continue; int n = s.Mounts[i].Left; if (n <= 0) continue; if (g.Gun >= 0) { var sh = B.Db.Guns[g.Gun].Shells; if (sh.Length == 0) continue; var a = B.Db.AmmoOf(s.Mounts[i].Ammo >= 0 ? s.Mounts[i].Ammo : sh[0]); if (a.Kind <= Contact2.Blunt) continue; kg += n * (.5f * a.M * a.V0 * a.V0 / ((a.Kind == Contact2.Ball ? .15f : .3f) * 4.2e6f) + (a.Burst >= 0 ? B.Db.BurstOf(a.Burst).W : 0)); } else if (g.Def >= 0) kg += n * g.K switch { MountK.Tube => B.Db.Torps[g.Def].W, MountK.Rail or MountK.Vls or MountK.Sam => B.Db.Msls[g.Def].W * 1.5f, MountK.Charge or MountK.Hedgehog or MountK.Rocket => B.Db.Charges[g.Def].W, _ => 0 }; } return kg;
    }
    void Boom(SeaShip s, int c, in Harm h, ref Rand r, SeaOut o) => Boom(s, c, h.By, h.Fac, ref r, o);
    void Boom(SeaShip s, int c, int by, byte fac, ref Rand r, SeaOut o)
    {
        var d = s.Dmg; var H = s.H; if (d.Hot[c] < 0) return; float kg = Stock(s, c); d.Hot[c] = -1; if (kg < .5f) return; d.Blown = true; var at = Mid(H.Comps[c]); bool all = true; for (int i = 0; i < s.MN; i++) { if (H.Mounts[i].Mag == c) s.Mounts[i].Left = 0; else if (H.Mounts[i].Gun >= 0 && s.Mounts[i].Left > 0) all = false; } if (all) s.W.MagLost = true; float got = kg * r.R(.3f, .9f), cb = MathF.Cbrt(got), size = 8 * H.B * H.Dep; o.Say(EvT.Magazine, s.World(at), s.Id, c, by, got);
        for (int i = 0; i < s.CN; i++) { ref readonly var q = ref H.Comps[i]; float l = MathF.Max(0, MathF.Max(q.Z0 - at.Z, at.Z - q.Z1)), p = got > size ? Math.Clamp(1.25f - l / (H.L * .6f), .85f, 1) : Math.Clamp(1.2f - l / (1.6f * cb), 0, 1); if (p <= 0) continue; s.Comps[i].Hurt = 1 - (1 - s.Comps[i].Hurt) * (1 - p); Kill(s, Inside(s, i) * p * .97f, got > size ? .95f : .85f, ref r, i); if (p > .5f) { d.Fore[i] += 6 * p; d.Up[i] += 6 * p; if (d.Mid[i] >= 0) d.Mid[i] += 6 * p; if (H.Comps[i].Aft >= 0) d.Fore[H.Comps[i].Aft] += 6 * p; } }
        Kill(s, Outside(s) * Math.Clamp(got / size, .05f, .8f), .8f, ref r); for (int i = 0; i < s.MN; i++) { float l = Vector3.Distance(H.Mounts[i].P, at); if (l < 2.2f * cb && s.Mounts[i].S != MState.Gone && r.P(1.3f - l / (2.2f * cb))) Out(s, i, l < 1.2f * cb ? MState.Gone : MState.Out, o); } for (int i = 0; i < s.Parts.Length; i++) { float l = Box(H.Parts[i], at); if (l < 1.5f * cb && s.Parts[i].Down < 2) { s.Parts[i].K = 0; Drop(s, i, 2, o, true); } } for (int i = 0; i < s.Masts.Length; i++) if (s.Masts[i].Down < 2 && MathF.Abs(H.Masts[i].P.Z - at.Z) < 2 * cb) Fell(s, i, 2, H.Masts[i].P, ref r, o);
        d.BlastKg = got; d.BlastAt = s.World(at + new Vector3(0, MathF.Max(1, H.Fb - at.Y), 0)); d.BlastBy = by; d.BlastFac = fac; Leak(s, c, at, MathF.Min(60, .5f * cb * cb), 1, true); Weaken(s, at.Z, got > size ? 9e9f : 3 * cb); d.Gears = MathF.Max(0, d.Gears - Math.Clamp(got / size, 0, 1)); d.Elec = MathF.Min(d.Elec, .4f); Ignite(s, c, .6f, o); if (got > size) { s.F.Why = Fate.Magazine; Snap(s, at.Z / (H.L * .5f), Fate.Magazine, o); }
    }
}
