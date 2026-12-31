using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 真实的数有没有写错：射程、穿深、排水量、船员、航速；还有把公开的射程和穿深反推成弹道、穿甲系数的工具
public static partial class SeaDataTest
{
    struct Hit { public float R, V, Fall, T, Top; }                                                 // 射程米、落速、落角（弧度）、飞几秒、最高点
    // 海面高度发射，真空风速，标准大气
    static Hit Fly(AmmoDef a, float deg, float f = 0, float y0 = 0)
    {
        float e = deg * C.PI / 180, kb = Drag.Kb(a) * (f > 0 ? f / a.F : 1), t = 0, top = 0; Vector3 p = new(0, y0, 0), v = new(MathF.Cos(e) * a.V0, MathF.Sin(e) * a.V0, 0), q = p, w; do { q = p; w = v; float h = p.Y > 200 && v.Y > 50 ? .05f : .02f; Drag.Air(p.Y, out float ro, out float sn); Drag.Step(ref p, ref v, a.Shape, kb, default, 0, h, ro, sn); t += h; top = MathF.Max(top, p.Y); } while ((p.Y > 0 || v.Y > 0) && t < 400);
        float k = q.Y > 0 && p.Y < q.Y ? q.Y / (q.Y - p.Y) : 1; var x = q + (p - q) * k; return new Hit { R = x.X, V = v.Length(), Fall = MathF.Atan2(-v.Y, v.X), T = t, Top = top };
    }
    // 打到 r 米要抬多高（低伸那一支）；够不着返回负数
    static float ElevFor(AmmoDef a, float r, float f = 0) { float lo = 0, hi = 45; if (Fly(a, hi, f).R < r) return -1; for (int i = 0; i < 24; i++) { float m = (lo + hi) / 2; if (Fly(a, m, f).R < r) lo = m; else hi = m; } return (lo + hi) / 2; }
    // 在 r 米远处能打穿多厚的 s 类钢板。垂直的舷侧板按落角斜着打，deck 是水平板
    static float Pen(AmmoDef a, float r, float s, bool deck = false)
    {
        float v = a.V0, fall = 0; if (r > 5) { float e = ElevFor(a, r); if (e < 0) return 0; var h = Fly(a, e); v = h.V; fall = h.Fall; } float cos = deck ? MathF.Sin(fall) : MathF.Cos(fall), n = a.Nx > 0 ? a.Nx : Terminal.Nx(a.Kind), lo = a.CosMin > 0 ? a.CosMin : .17f; return Terminal.Thick(.5f * a.M * v * v * MathF.Pow(MathF.Max(lo, cos), n), Terminal.QOf(a), a.Dc, s);
    }

    // ---------- 反推 F 和 P0 ----------
    static void Fit()
    {
        string path = Path.Combine(Paths.Phys, "sea", "ammo.json"); var d = SeaDb.Get; var lines = File.ReadAllLines(path); int nf = 0, np = 0, odd = 0; bool rows = false; var sb = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            string s = lines[i]; if (s.StartsWith("\"rows\"")) rows = true; var m = rows ? Regex.Match(s, "^\"([^\"]+)\": (\\{.*\\})(,?)$") : Match.Empty; if (!m.Success) { sb.Append(s).Append('\n'); continue; }
            string key = m.Groups[1].Value, body = Regex.Replace(m.Groups[2].Value, "\"(F|P0)\":[-0-9.eE]+,", ""); using var j = JsonDocument.Parse(body); var e = j.RootElement; var a = d.AmmoBy[key]; float f = a.F; string add = ""; bool tplF = !e.TryGetProperty("r", out var r);
            if (!tplF)
            { // 射程：在这个仰角正好打这么远。大于 45 度的点也认
                float el = r[0].GetSingle(), want = r[1].GetSingle(), lo = .2f, hi = 6; if (Fly(a, el, lo).R < want) { Console.WriteLine($"  {key}：F 取到 {lo} 也打不到 {want} 米（算出来 {Fly(a, el, lo).R:0}）"); f = lo; odd++; } else { for (int k = 0; k < 40; k++) { float q = (lo + hi) / 2; if (Fly(a, el, q).R > want) lo = q; else hi = q; } f = (lo + hi) / 2; } nf++; add += $"\"F\":{f.ToString("0.####", CultureInfo.InvariantCulture)},"; if (f < .7f || f > 2.6f) { Console.WriteLine($"  {key} {a.Name}：F={f:0.00} 不寻常（{el} 度 {want} 米，弹重 {a.M} 初速 {a.V0}）"); odd++; }
            }
            if (e.TryGetProperty("p", out var pn))
            {
                float T = pn[0].GetSingle(), at = pn.GetArrayLength() > 2 ? pn[2].GetSingle() : 0; var st = d.Steel[pn[1].GetString()]; float old = a.F; a.F = f; float v = a.V0, cos = 1; if (at > 5) { float el = ElevFor(a, at); if (el < 0) Console.WriteLine($"  {key}：打不到穿深表的 {at} 米"); else { var h = Fly(a, el); v = h.V; cos = MathF.Cos(h.Fall); } } a.F = old;
                float q = .5f * a.M * v * v / Terminal.EReq(1, a.Dc, T, st.S, cos, a.Nx > 0 ? a.Nx : Terminal.Nx(a.Kind), a.CosMin > 0 ? a.CosMin : .17f), p0 = Terminal.Thick(.5f * a.M * a.V0 * a.V0, q, a.Dc, 1); np++; add += $"\"P0\":{p0.ToString("0.#", CultureInfo.InvariantCulture)},"; if (q < .7f || q > 4) { Console.WriteLine($"  {key} {a.Name}：形状系数 {q:0.00} 不寻常（{T} 毫米 {st.Name}，{at} 米，算出 P0 {p0:0}）"); odd++; }
            }
            int c = body.LastIndexOf("\"src\"", StringComparison.Ordinal); sb.Append('"').Append(key).Append("\": ").Append(body[..c]).Append(add).Append(body[c..]).Append(m.Groups[3].Value).Append('\n');
        }
        File.WriteAllText(path, sb.ToString()); Console.WriteLine($"反推了 {nf} 个阻力系数、{np} 个穿深，{odd} 个不寻常");
    }

    static void Table(SeaDb d, string key, bool brief = false)
    {
        var g = d.Gun[key]; float top = g.ElMax * 180 / C.PI; Console.WriteLine($"{g.Key} {g.Name}：口径 {g.Cal} 身管 {g.Len} 米 重 {g.Mass / 1000:0.##} 吨 装填 {g.Reload:0.#} 秒 仰角 {g.ElMin * 57.3f:0}～{top:0}　{g.Src}");
        foreach (short id in g.Shells) { var a = d.AmmoOf(id); var m = Fly(a, MathF.Min(45, top)); string s = $"  {a.Key,-10} {a.Name}　{a.M} 千克 {a.V0} 米每秒 F {a.F:0.00} q {Terminal.QOf(a):0.00} 最远 {m.R:0}"; if (!brief || a.Kind == Contact2.Shot) s += " 穿轧制钢 " + string.Join(" ", new[] { 0f, 1000, 5000, 10000, 20000 }.Where(r => r < m.R).Select(r => $"{r / 1000:0}km {Pen(a, r, 1):0}")); Console.WriteLine(s); if (!brief) for (float el = 1; el <= MathF.Min(45, top); el += el < 5 ? 2 : 5) { var h = Fly(a, el); Console.WriteLine($"      {el,4:0} 度 {h.R,7:0} 米 {h.T,6:0.0} 秒 落速 {h.V,5:0} 落角 {h.Fall * 57.3f,5:0.0}　侧 {Pen(a, h.R, 1):0} 甲板 {Pen(a, h.R, 1, true):0}"); } }
    }
    static void Print(SeaDb d, string key)
    {
        var t = d.Ship[key]; Console.WriteLine($"{t.Key} {t.Name} {string.Join(" ", t.Eras)} {string.Join(" ", t.Nats)}　{t.L}×{t.B}×{t.Dr} 米 {t.Disp} 吨 方形系数 {t.Disp / (t.L * t.B * t.Dr * 1.025f):0.00}　{t.Prop} {t.Kt}/{t.KtOar}/{t.KtSub} 节　船员 {t.Crew}（兵 {t.Marines} 桨手 {t.Rowers}）　造价 {t.Cost}×{t.Pack}　壳 {t.Skin} 毫米\n  {t.Src}");
        foreach (var p in t.Armour) Console.WriteLine($"  甲 {p.Place} {p.Mm} 毫米 {d.Steels[p.Steel].Name} 垫木 {p.Back} z {p.Z0:0.0}～{p.Z1:0.0} y {p.Y0:0.0}～{p.Y1:0.0} 斜 {p.Tilt * 57.3f:0}{(p.For > 0 ? " 只护 " + d.Guns[p.For - 1].Name : "")}"); foreach (var m in t.Mounts) Console.WriteLine($"  炮 {m.Style} {m.Gun}×{m.N} {(m.Mirror ? "两舷" : "")} {string.Join(" ", m.At.Select(q => $"({q.z:0.0},{q.x:0.0})"))} 朝 {m.Dir * 57.3f:0} 射界 {m.Arc * 57.3f:0} 耳轴高 {m.Y:0.0} 炮门 {m.PortY:0.0}"); foreach (var b in t.Bats) Console.WriteLine($"  舷炮 {b.N} 门 {b.Lb} 磅 {(b.Carr ? "卡隆" : "")} 第 {b.Deck} 层 {b.Gun}");
        if (t.Torp != null) Console.WriteLine($"  鱼雷 {d.Torp[t.Torp].Name} {t.Tubes} 管 {t.Torps} 条 重装 {t.TorpReload} 秒"); if (t.Charge != null) Console.WriteLine($"  深弹 {d.Charge[t.Charge].Name} {t.Charges}"); if (t.Mine != null) Console.WriteLine($"  水雷 {d.Mine[t.Mine].Name} {t.Mines}"); foreach (var (n, S) in new[] { ("反舰", t.Ssm), ("防空", t.Sam), ("近防", t.Ciw), ("反潜", t.Asw) }) foreach (var q in S) Console.WriteLine($"  {n} {q.Key} {q.Mounts} 座 共 {q.Rounds} 一次 {q.Salvo} 通道 {q.Channels}"); foreach (var q in t.Air) Console.WriteLine($"  飞机 {d.Plane[q.Plane].Name} {q.N} 架"); Console.WriteLine("  传感器 " + string.Join("、", t.Sensors.Select(s => d.Sensor[s].Name)));
        foreach (string nat in t.Nats) foreach (string e in t.Eras) { var k = d.KitOf(t, nat, e, 1); Console.WriteLine($"  {nat} {e}：测距误差 {k.RangeErr:0.000} 瞄准 {k.AimErr * 1000:0.0} 毫弧度 开火 {k.OpenFire:0} 有把握 {k.EffRange:0} 夜 {k.Night:0.00} 抽水 {k.Pump:0} 吨每小时 指挥仪 {k.Director} 计算机 {k.Computer} 干扰 {k.Ecm:0.0} 声呐 {k.SonarK:0.00} 防空 {k.AaK:0.0}"); }
    }

    // ---------- 船 ----------
    static readonly string[] Paddle = ["us_cit", "rs_vla", "qb_bao", "bk_kko"], One = ["bx_sha", "fz_tri"];   // 明轮船没有螺旋桨；沙阿号、凯旋级真的只有一根轴
    static void Ships(SeaDb d)
    {
        foreach (var t in d.Ships)
        {
            // 三体舰的总宽含两片水道。按外包尺寸的方形系数受空隙影响，单体船的速度区间不适用。
            bool trimaran = J.I(t.Raw, "hullCount") == 3;
            float cb = t.Disp / (t.L * t.B * t.Dr * 1.025f); bool boat = t.Fam is Fam.Raft or Fam.Tower or Fam.Fang; var (lo, hi) = trimaran ? (.14f, .30f) : t.Sub ? (.34f, .95f) : boat ? (.4f, .85f) : t.Fam is Fam.Long || t.Small ? (.15f, .85f) : t.Prop == Prop.Steam && t.Kt < 8 ? (.3f, .92f) : t.Prop is Prop.Diesel && t.Disp < 400 ? (.28f, .85f) : (.28f, .82f); Ok(cb > lo && cb < hi, $"{t.Key} {t.Name} 方形系数 {cb:0.00}（{t.Disp} 吨，{t.L}×{t.B}×{t.Dr}）"); int i = t.Eras.Length > 0 ? GameDb.Get.Era[t.Eras[0]].I : 11;
            if (i >= 14 && !t.Sub && t.Disp > 600 && !t.Scenario) { float fn = t.Kt * .5144f / MathF.Sqrt(9.81f * t.L); float top = fn > .45f ? .62f : fn > .33f ? .68f : .78f; float lower = trimaran ? .14f : .4f; if (trimaran) top = .30f; Ok(cb > lower && cb < top, $"{t.Key} {t.Name} 跑到弗劳德数 {fn:0.00} 的船方形系数 {cb:0.00}，该在 {lower:0.00}～{top:0.00}"); }
            Ok(t.Kt > 0 || t.Prop == Prop.Oar, t.Key + " 没有航速"); string reference = t.Eras is ["m0" or "m2"] ? "舰型表" : "网页版"; float vk = J.F(t.Raw, "vk"); if (vk > 0) Ok(t.Kt >= vk * .85f && t.Kt <= vk * 1.45f, $"{t.Key} 真实航速 {t.Kt}，{reference} {vk}"); float vs = J.F(t.Raw, "vs"); if (vs > 0) Ok(t.KtSub >= vs * .85f && t.KtSub <= vs * 1.3f, $"{t.Key} 水下 {t.KtSub}，{reference} {vs}"); if (i >= 12 && t.Prop >= Prop.Steam) { float fn = t.Kt * SeaC.Knot / MathF.Sqrt(9.81f * t.L); Ok(fn > .08f && (fn < (t.Dd || t.Disp < 1500 ? .74f : .62f) || t.Small || t.L < 60), $"{t.Key} 傅汝德数 {fn:0.00}"); }
            // 885M 的 64 人编制有单独的公开资料，直接核对，保留其他舰型的经验检查。
            float per = t.Crew / MathF.Pow(t.Disp, .67f); Ok(t.Key == "yr_885" ? t.Crew == 64 : per > .15f && per < 24, $"{t.Key} 船员 {t.Crew}，{t.Disp} 吨"); Ok(t.Marines + t.Rowers <= t.Crew, $"{t.Key} 兵 {t.Marines} 加桨手 {t.Rowers} 比船员 {t.Crew} 多"); Ok(t.Prop is not (Prop.Oar or Prop.OarSail) || t.Rowers > 0 && t.KtOar > 0 && (t.Oars.Length > 0 || t.Wheels > 0), t.Key + " 是桨船却没有桨手、桨或桨速"); Ok(i >= 8 || t.Marines > 0 || t.FireShip, t.Key + " 没有兵");
            Ok(!t.Sub || t.KtSub > 0 && t.Deep > 0 && t.Skin > 5 && t.DispSub >= t.Disp && t.Tubes > 0, t.Key + " 潜艇缺水下航速、潜深、耐压壳或鱼雷管"); Ok(t.Prop < Prop.Steam || (t.Screws is >= 1 and <= 4) || Paddle.Contains(t.Key) && t.Screws == 0, $"{t.Key} 螺旋桨 {t.Screws} 个"); if (t.Prop >= Prop.Steam && t.Disp > 2500 && i == 13) Ok(t.Screws >= 2 || One.Contains(t.Key), t.Key + " 这么大的铁甲舰、巡洋舰应当至少两根轴"); Ok(t.Hull is not (Hull0.Wood or Hull0.Reed) || t.Small && i >= 13 || t.Armour.Any(p => d.Steels[p.Steel].Wood), t.Key + " 木船没有船板"); if (i is 13 or 14 && t.Prop >= Prop.Steam && t.Disp > 2000 && t.Armour.Any(p => p.Place == ArmourAt.Deck && p.Mm > 20)) Ok(t.Armour.Any(p => p.Place == ArmourAt.Side && !d.Steels[p.Steel].Wood), t.Key + " 有装甲甲板却没有侧甲也没有穹甲斜坡：水线上平射进来的弹直接进机舱"); foreach (var p in t.Armour) if (p.Tilt < 0) Ok(p.Place == ArmourAt.Side && p.Y0 < -.9f && p.Y1 < 1 && t.Armour.Where(q => q.Place == ArmourAt.Deck).Min(q => q.Mm) <= p.Mm, t.Key + " 穹甲斜坡的位置，或者比平的那块还薄"); foreach (var p in t.Armour) { bool w = d.Steels[p.Steel].Wood; Ok(p.Mm > 0 && (w || p.Mm <= 700), $"{t.Key} 装甲 {p.Mm}"); if (p.Place is ArmourAt.Side or ArmourAt.Upper or ArmourAt.Deck or ArmourAt.Bulk) Ok(p.Z0 >= -t.L / 2 - .1f && p.Z1 <= t.L / 2 + .1f && p.Y0 >= -t.Dr - .1f && p.Y1 <= t.Fb + (t.Carrier ? 14 : 4) && p.Y0 <= p.Y1, $"{t.Key} 装甲位置 z {p.Z0:0.0}～{p.Z1:0.0} y {p.Y0:0.0}～{p.Y1:0.0}"); }
            Ok((t.Tubes > 0) == (t.Torp != null) && (t.Torps >= t.Tubes || t.Tubes == 0), t.Key + " 鱼雷管和鱼雷对不上"); Ok((t.Charges > 0) == (t.Charge != null) && (t.Mines > 0) == (t.Mine != null), t.Key + " 深弹水雷"); int web = J.I(t.Raw, "tor"); Ok(web == 0 || t.Tubes > 0 && t.Tubes >= web * .5f && t.Tubes <= Math.Max(web * 3, web + 4), $"{t.Key} 鱼雷管 {t.Tubes}，{reference} {web}"); if (i >= 16 && t.Charge != null && !t.Small && t.Disp > 300 && t.Key != "vc_nan" || t.Asw.Length > 0) Ok(t.SonarK > 0, t.Key + " 有反潜武器却没有声呐");
            Ok(t.Mounts.Length + t.Bats.Length + t.Ssm.Length + t.Tubes + t.Air.Length + t.Marines + t.RamK > 0 || t.FireShip, t.Key + " 什么武器都没有"); foreach (var m in t.Mounts) foreach (var (z, x) in m.At) Ok(MathF.Abs(z) <= t.L * .56f && MathF.Abs(x) <= t.B * .75f + 1, $"{t.Key} 炮位 {m.Gun} ({z},{x}) 在船外"); foreach (var q in t.Sam) Ok(q.Channels > 0 && q.Rounds > 0 && d.Msl[q.Key].Sam, t.Key + " 防空导弹 " + q.Key); foreach (var q in t.Ssm) Ok(q.Rounds > 0 && !d.Msl[q.Key].Sam, t.Key + " 反舰导弹 " + q.Key); if (t.Prop == Prop.Nuclear != t.Nuke) Ok(false, t.Key + " 核动力标记");
            // 炮重占排水量：写错一位小数就露馅
            float guns = t.Mounts.Sum(m => d.Gun[m.Gun].Mass * m.N * m.At.Length * (m.Mirror ? 2 : 1)) + t.Bats.Sum(b => d.Gun[b.Gun].Mass * b.N * 2); Ok(guns / 1000 < t.Disp * .16f, $"{t.Key} 光炮管就重 {guns / 1000:0.#} 吨，全船 {t.Disp} 吨");
        }
    }

    // ---------- 炮 ----------
    static void GunsT(SeaDb d)
    {
        foreach (var g in d.Guns)
        {
            string w = g.Key + " " + g.Name; if (g.Old) continue; float cal = g.Len * 1000 / g.Cal; Ok(cal is > 3 and < 105, $"{w} 身管 {cal:0.0} 倍径"); float m3 = g.Mass / (MathF.Pow(g.Cal * .001f, 3) * 1000); Ok(m3 > (g.Kind == "lm" ? 40 : 60) && m3 < (g.Cal < 15 ? 18000 : g.Auto ? 14000 : 5200), $"{w} 炮重 {g.Mass} 千克对口径不像"); float top = 0;
            foreach (short id in g.Shells)
            {
                var a = d.AmmoOf(id); var k = d.ShellOf(id); string s = w + " 的 " + a.Name; float dens = a.M / MathF.Pow(g.Cal * .001f, 3) / 1000; if (k is ShellK.Ap or ShellK.Sap or ShellK.He or ShellK.Shell or ShellK.Bolt or ShellK.Aa) Ok(dens > (g.Rifled ? 3.2f : 2) && dens < 28 || a.Name.Contains("脱壳"), $"{s} 弹重 {a.M} 千克，比重数 {dens:0.0}"); else if (k == ShellK.Ball && g.Kind != "lm") Ok(dens is > 2.4f and < 4.6f, $"{s} 圆弹 {a.M} 千克，比重数 {dens:0.00}"); Ok(a.V0 is > 90 and < 1500, $"{s} 初速 {a.V0}"); float e0 = .5f * a.M * a.V0 * a.V0 / g.Mass; Ok(e0 < (g.Kind == "cw" ? 6500 : 4200) && e0 > 15, $"{s} 每千克炮重 {e0:0} 焦"); top = MathF.Max(top, Fly(a, MathF.Min(45, g.ElMax * 57.29578f)).R); float q = Terminal.QOf(a); if (a.Kind == Contact2.Shot) Ok(q is > .7f and < 4.6f, $"{s} 形状系数 {q:0.00}");
            }
            float web = J.F(J.E(J.E(WebDb.GetProperty("web"), "GUN"), g.Key), "rg"); if (web > 0) Ok(top > web * .75f, $"{w} 最远 {top:0} 米，比网页版的 {web} 还近");
        }
    }
    static JsonElement _web; static JsonElement WebDb => _web.ValueKind == JsonValueKind.Undefined ? _web = Doc(Paths.Data, "db.json") : _web;

    // ---------- 公开的数对一对（反推用的点不算，对的是别的点） ----------
    static void Known(SeaDb d)
    {
        void R(string k, float el, float want, float tol, string src) { var h = Fly(d.AmmoBy[k], el); bool ok = MathF.Abs(h.R / want - 1) <= tol; Ok(ok, $"{k} {el} 度射程 {h.R:0}，应为 {want}（{src}）"); Console.WriteLine($"    {(ok ? "  " : "× ")}{d.AmmoBy[k].Name} {el} 度 {h.R:0} 米，公开的 {want}（{(h.R / want - 1) * 100:+0.0;-0.0}%）"); }
        void P(string k, float r, float want, string st, float tol, string src, bool deck = false) { float p = Pen(d.AmmoBy[k], r, d.Steel[st].S, deck); bool ok = MathF.Abs(p / want - 1) <= tol; Ok(ok, $"{k} 在 {r} 米打 {d.Steel[st].Name}{(deck ? "甲板" : "")} {p:0}，应为 {want}（{src}）"); Console.WriteLine($"    {(ok ? "  " : "× ")}{d.AmmoBy[k].Name} {r / 1000:0.#} 公里 {d.Steel[st].Name}{(deck ? "甲板" : "")} {p:0} 毫米，公开的 {want}（{(p / want - 1) * 100:+0;-0}%）"); }
        foreach (var q in Points) { if (!d.AmmoBy.ContainsKey(q.k)) { Ok(false, "没有这种弹 " + q.k); continue; } if (q.st == null) R(q.k, q.x, q.want, q.tol, q.src); else P(q.k, q.x, q.want, q.st, q.tol, q.src, q.deck); }
        // 木船：24 磅实心弹一百米内穿 1.2～1.5 米橡木；铁甲舰：出膛穿熟铁大约一倍口径
        var b24 = d.AmmoBy["sb24_ball"]; float e1 = ElevFor(b24, 100), v = Fly(b24, e1).V, dep = Terminal.Depth(b24.M, b24.Dc, v, Terminal.Oak.a, Terminal.Oak.b); Ok(dep is > 1 and < 1.6f, $"24 磅弹一百米钻橡木 {dep:0.00} 米"); Console.WriteLine($"      24 磅弹一百米钻橡木 {dep:0.00} 米"); foreach (var g in d.Guns.Where(g => g.Kind is "in" or "bx" && g.Rifled && g.Cal > 170)) { float best = g.Shells.Max(i => Pen(d.AmmoOf(i), 0, d.Steel["wrought"].S)), k = best / g.Cal; Ok(g.Kind == "in" ? k is > .55f and < 1.5f : k is > .7f and < 3.2f, $"{g.Key} {g.Name} 出膛穿熟铁 {best:0} 毫米，{k:0.00} 倍口径"); }
    }

    static void UnderT(SeaDb d)
    {
        foreach (var t in d.Torps) { string w = t.Key + " " + t.Name; Ok(t.W is > 20 and < 800 && t.Dia is > .3f and < .66f, $"{w} 装药 {t.W} 直径 {t.Dia}"); Ok(t.V is > 9 and < 36 && t.Run is > 300 and < 51000, $"{w} {t.V} 米每秒 {t.Run} 米"); Ok(t.V2 == 0 || (t.V2 < t.V) == (t.Run2 > t.Run) || t.Roles.HasFlag(Role.Sub), $"{w} 慢档比快档还快或者还近"); Ok(t.Reli is > .4f and <= 1, w + " 可靠率"); Ok(!t.Homing || t.Seek > 0, w + " 自导却没有听多远"); } foreach (var m in d.Mines) Ok(m.W is > 50 and < 500, m.Name); foreach (var c in d.Charges) { Ok(c.Torp != null || c.W > 10, c.Name + " 装药"); Ok(c.Sink > 1 && c.Reload > 0 && c.Range >= c.Min, c.Name + " 沉速、间隔、射程"); }
        foreach (var t in d.Ships.Where(t => t.Torp != null)) { int i = GameDb.Get.Era[t.Eras[0]].I; var q = d.Torp[t.Torp]; Ok(i > 13 || q.Run < 1200, $"{t.Key} 的鱼雷跑得太远"); Ok(i >= 16 || !q.Homing, $"{t.Key} 太早就有自导鱼雷"); }
        foreach (var q in d.Msls) { string w = q.Key + " " + q.Name; Ok(q.V is > 180 and < 1400 && q.Range > q.Min && q.Mass > 50 && q.W > 1, $"{w} 速度、射程、重量、装药"); Ok(q.Sam || q.Ammo >= 0 && q.Hit > 50 && q.Hit < q.Mass, w + " 撞船那一份"); Ok(!q.Sam || q.CeilY > q.FloorY + 1000, w + " 高度范围"); var wb = J.E(J.E(WebDb.GetProperty("web"), q.Sam ? "SAM" : "SSM"), q.Key); if (wb.ValueKind == JsonValueKind.Object) { Ok(q.Range >= J.F(wb, "rg") * .82f, $"{w} 射程 {q.Range:0}，网页版 {J.F(wb, "rg")}"); Ok(MathF.Abs(q.V / J.F(wb, "v") - 1) < .35f, $"{w} 弹速 {q.V:0}，网页版 {J.F(wb, "v")}"); } }
    }
    static void AirT(SeaDb d)
    {
        foreach (var q in d.Planes) { string w = q.Key + " " + q.Name; Ok(q.VMax > q.V && (q.Heli || q.V > q.VStall) && q.Fuel > 1500 && q.Mass > 1500 && q.Span > 6 && q.Ceil > 2000, w + " 速度、留空、重量"); Ok(q.Bomb < q.Mass * .4f, w + " 炸弹太重"); Ok(q.Roles != 0 && ((q.Roles & 2) == 0 || q.Bomb > 0) && ((q.Roles & 4) == 0 || q.Torp != null || q.Asm != null) && ((q.Roles & 8) == 0 || q.Torp != null), w + " 任务和武器对不上"); if (q.Mass > 0 && q.Jet) Ok(q.VMax > 230, w + " 喷气机这么慢"); float wl = q.Mass / (q.Span * q.Span); Ok(q.Heli || wl is > 8 and < 200, $"{w} 翼展载荷 {wl:0}"); }
        foreach (var t in d.Ships) foreach (var g in t.Air) { var p = d.Plane[g.Plane]; Ok(g.N > 0 && (g.Role == 3) == p.Heli, $"{t.Key} 的 {g.Plane}"); }
    }
    static void TextT(SeaDb d)
    {
        foreach (var t in d.Ships) Ok(t.Scenario || d.Word("ship." + t.Key).Length >= 6, t.Key + " 没有说明"); foreach (var n in d.Navies) if (d.ShipsOf(n.Nat, n.Era).Any()) Ok(d.Word($"nat.{n.Nat}.{n.Era}").Length > 20, $"{n.Era} {n.Nat} 没有说明"); foreach (var m in d.Maps) Ok(d.Word("map." + m.Key.Replace('_', '.')).Length > 8, m.Key + " 没有说明"); foreach (var (k, s) in d.Text) Ok(!s.Contains("undefined") && !s.Contains('\ufffd') && s.Trim().Length > 0, k + " 文字坏了");
        // 界面直接写这些名字：一个都不许空，同一张表里也不许两行同名（炮例外：各国都有 12 寸 45 倍径炮，只要不在同一条船上）
        void N(string tab, IEnumerable<(string k, string n)> q, bool dup = false) { var L = q.ToArray(); foreach (var (k, n) in L) Ok(!string.IsNullOrWhiteSpace(n) && n.Any(c => c > 0x2e80) && !n.Any(c => c is >= (char)0x400 and < (char)0x500), $"{tab} {k} 没有中文名，或者混进了俄文字母：{n}"); if (!dup) foreach (var g in L.GroupBy(x => x.n).Where(g => g.Count() > 1)) Ok(false, $"{tab} 有同名的：{g.Key}（{string.Join(" ", g.Select(x => x.k))}）"); }
        N("炮", d.Guns.Select(q => (q.Key, q.Name)), true); foreach (var t in d.Ships) foreach (var g in t.Mounts.Select(m => m.Gun).Concat(t.Bats.Select(b => b.Gun)).Distinct().GroupBy(k => d.Gun[k].Name).Where(g => g.Count() > 1)) Ok(false, $"{t.Key} 船上两种炮同名：{g.Key}（{string.Join(" ", g)}）"); N("鱼雷", d.Torps.Select(q => (q.Key, q.Name))); N("水雷", d.Mines.Select(q => (q.Key, q.Name))); N("深弹", d.Charges.Select(q => (q.Key, q.Name))); N("导弹", d.Msls.Select(q => (q.Key, q.Name))); N("飞机", d.Planes.Select(q => (q.Key, q.Name))); N("传感器", d.Sensors.Select(q => (q.Key, q.Name))); N("钢和木料", d.Steels.Select(q => (q.Key, q.Name)));
    }
    // ---------- 每个数有出处 ----------
    static void SrcT(SeaDb d)
    {
        int ok = 0, com = 0, est = 0; void One(string who, string s) { if (string.IsNullOrEmpty(s)) { Ok(false, who + " 没写出处"); return; } _n++; if (s.Contains("查过")) ok++; else if (s.StartsWith("估")) est++; else com++; Ok(s.Contains("查过") || s.StartsWith("估") || s.Contains("未逐条核对") || s.Contains("公式"), $"{who} 的出处写得不明白：{s}"); }
        foreach (var q in d.Steels) One(q.Key, q.Src); foreach (var q in d.Guns) One(q.Key, q.Src); foreach (var q in d.Torps) One(q.Key, q.Src); foreach (var q in d.Mines) One(q.Key, q.Src); foreach (var q in d.Charges) One(q.Key, q.Src); foreach (var q in d.Msls) One(q.Key, q.Src); foreach (var q in d.Planes) One(q.Key, q.Src); foreach (var q in d.Sensors) One(q.Key, q.Src); foreach (var q in d.Ships) One(q.Key, q.RealSrc); int am = 0, amOk = 0; foreach (var p in Doc(Paths.Phys, "ammo.json").GetProperty("rows").EnumerateObject()) { am++; Ok(!string.IsNullOrEmpty(J.S(p.Value, "src")), p.Name + " 没写出处"); if (J.B(p.Value, "ok") || (J.S(p.Value, "src") ?? "").Contains("查过")) amOk++; } Console.WriteLine($"    打开出处核对过 {ok}，通行资料未逐条核对 {com}，估 {est}；弹 {am} 种里核对过 {amOk}");
    }

    // 公开的射程、穿深（不是反推用的那一点）。st 空是射程：x 是仰角；否则 x 是距离，st 钢种
    static readonly (string k, float x, float want, string st, float tol, bool deck, string src)[] Points = [
        ("sb24_ball", 5, 1550, null, .08f, false, "霍华德·道格拉斯的射表量级"), ("sb24_ball", 10, 2230, null, .1f, false, "同上"),
        ("B15_ap", 5.71f, 9144, null, .04f, false, "WNBR_15-42_mk1"), ("B15_ap", 9.68f, 13716, null, .04f, false, "WNBR_15-42_mk1"), ("B15_ap", 14.62f, 18288, null, .04f, false, "WNBR_15-42_mk1"), ("B15_ap", 30.03f, 28440, null, .05f, false, "WNBR_15-42_mk1"), ("B15_ap", 0, 457, "kca", .2f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 9.33f, 13716, null, .04f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 20.01f, 23500, null, .04f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 30.55f, 29720, null, .05f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 18288, 297, "bca", .1f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 27430, 229, "bca", .18f, false, "WNBR_15-42_mk1"), ("Wb15_ap", 18288, 79, "homog", .25f, true, "WNBR_15-42_mk1"), ("Wb15_ap", 27430, 145, "homog", .25f, true, "WNBR_15-42_mk1"),
        ("Wj46_ap", 8.6f, 15000, null, .04f, false, "WNJAP_18-45_t94"), ("Wj46_ap", 17.2f, 25000, null, .04f, false, "WNJAP_18-45_t94"), ("Wj46_ap", 30, 35830, null, .04f, false, "WNJAP_18-45_t94"), ("Wj46_ap", 45, 42030, null, .05f, false, "WNJAP_18-45_t94"), ("Wj46_ap", 20000, 494, "vh", .15f, false, "WNJAP_18-45_t94"), ("Wj46_ap", 30000, 360, "vh", .15f, false, "WNJAP_18-45_t94"),
        ("B135_ap", 5.61f, 9140, null, .04f, false, "WNBR_135-45_mk5"), ("B135_ap", 14.75f, 18290, null, .04f, false, "WNBR_135-45_mk5"),
        ("B12_ap", 5.98f, 9140, null, .05f, false, "WNBR_12-45_mk10"), ("B12_ap", 11.55f, 13720, null, .05f, false, "WNBR_12-45_mk10"), ("B12_ap", 6950, 305, "kca", .12f, false, "WNBR_12-45_mk10"),
        ("u13_apu", 9.5f, 9140, null, .12f, false, "WNUS_13-35_mk1"), ("u13_apu", 10920, 231, "harvey", .15f, false, "WNUS_13-35_mk1"),
        ("u6_apu", 30.2f, 16460, null, .35f, false, "WNUS_6-30_mk1"),
        ("Wu16_ap", 5.1f, 9140, null, .04f, false, "WNUS_16-50_mk7"), ("Wu16_ap", 11.8f, 18290, null, .04f, false, "WNUS_16-50_mk7"), ("Wu16_ap", 21.1f, 27430, null, .04f, false, "WNUS_16-50_mk7"), ("Wu16_ap", 9144, 664, "usa", .1f, false, "WNUS_16-50_mk7"), ("Wu16_ap", 18290, 509, "usa", .12f, false, "WNUS_16-50_mk7"), ("Wu16_ap", 27430, 380, "usa", .15f, false, "WNUS_16-50_mk7"),
        ("Wu165_ap", 5.99f, 9140, null, .04f, false, "WNUS_16-45_mk6"), ("Wu165_ap", 14.16f, 18290, null, .04f, false, "WNUS_16-45_mk6"), ("Wu165_ap", 26.23f, 27430, null, .04f, false, "WNUS_16-45_mk6"), ("Wu165_ap", 18288, 448, "usa", .12f, false, "WNUS_16-45_mk6"), ("Wu165_ap", 18288, 109, "homog", .3f, true, "WNUS_16-45_mk6"),
        ("Wu16o_ap", 5.11f, 9144, null, .04f, false, "WNUS_16-45_mk5"), ("Wu16o_ap", 12.3f, 18290, null, .04f, false, "WNUS_16-45_mk5"), ("Wu16o_ap", 18288, 412, "usa", .12f, false, "WNUS_16-45_mk5"), ("Wu16o_ap", 18288, 90, "homog", .3f, true, "WNUS_16-45_mk5"),
        ("Wu14_ap", 4.62f, 9140, null, .04f, false, "WNUS_14-50_mk11"), ("Wu14_ap", 11.31f, 18290, null, .04f, false, "WNUS_14-50_mk11"), ("Wu14_ap", 21, 27430, null, .04f, false, "WNUS_14-50_mk11"), ("Wu14_ap", 13716, 426, "usa", .12f, false, "WNUS_14-50_mk11"),
        ("U14_ap", 5.08f, 9144, null, .05f, false, "WNUS_14-45_mk1"), ("U14_ap", 9.44f, 14630, null, .05f, false, "WNUS_14-45_mk1"), ("U14_ap", 14630, 226, "kca", .2f, false, "WNUS_14-45_mk1"),
        ("U12_ap", 4.28f, 9144, null, .05f, false, "WNUS_12-50_mk7"), ("U12_ap", 8.12f, 14630, null, .05f, false, "WNUS_12-50_mk7"),
        ("U12a_ap", 10920, 274, "harvey", .15f, false, "WNUS_12-45_mk5"),
        ("Wu8_ap", 5.81f, 9140, null, .04f, false, "WNUS_8-55_mk12-15"), ("Wu8_ap", 16.45f, 18290, null, .04f, false, "WNUS_8-55_mk12-15"), ("Wu8_ap", 14080, 203, "usa", .15f, false, "WNUS_8-55_mk12-15"), ("Wu8_ap", 26150, 102, "usa", .35f, false, "WNUS_8-55_mk12-15"),
        ("Wu8o_ap", 4.78f, 9144, null, .04f, false, "WNUS_8-55_mk9"), ("Wu8o_ap", 14.23f, 18288, null, .05f, false, "WNUS_8-55_mk9"), ("Wu8o_ap", 14630, 152, "usa", .15f, false, "WNUS_8-55_mk9"),
        ("Wu6_ap", 6.26f, 9140, null, .05f, false, "WNUS_6-47_mk16"), ("Wu6_ap", 22.33f, 18290, null, .05f, false, "WNUS_6-47_mk16"),
        ("Wu5_he", 9.8f, 9144, null, .06f, false, "WNUS_5-38_mk12"), ("Wu5_he", 20.1f, 12802, null, .06f, false, "WNUS_5-38_mk12"), ("Wu5_he", 27.5f, 14630, null, .06f, false, "WNUS_5-38_mk12"), ("Wu5_sap", 6770, 76, "homog", .2f, false, "WNUS_5-38_mk12"),
        ("Wu525_he", 15.83f, 9140, null, .06f, false, "WNUS_5-25_mk10"), ("Wu525_he", 33.22f, 12802, null, .06f, false, "WNUS_5-25_mk10"),
        ("U5_sap", 6.44f, 9140, null, .06f, false, "WNUS_5-51_mk7"), ("U5_sap", 17.26f, 14630, null, .06f, false, "WNUS_5-51_mk7"), ("U5_sap", 7320, 51, "homog", .25f, false, "WNUS_5-51_mk7"),
        ("Xu54_he", 6.29f, 9144, null, .05f, false, "WNUS_5-54_mk42"), ("Xu54_he", 22.62f, 18288, null, .05f, false, "WNUS_5-54_mk42"),
        ("Wd38_ap", 4.9f, 10000, null, .04f, false, "WNGER_15-52_skc34"), ("Wd38_ap", 12.1f, 20000, null, .04f, false, "WNGER_15-52_skc34"), ("Wd38_ap", 18000, 419, "kcn", .12f, false, "WNGER_15-52_skc34"), ("Wd38_ap", 27000, 304, "kcn", .15f, false, "WNGER_15-52_skc34"), ("Wd38_ap", 27000, 126, "homog", .35f, true, "WNGER_15-52_skc34"),
        ("Wd28_ap", 4.3f, 10000, null, .04f, false, "WNGER_11-545_skc34"), ("Wd28_ap", 11.3f, 20000, null, .04f, false, "WNGER_11-545_skc34"), ("Wd28_ap", 15100, 335, "kcn", .12f, false, "WNGER_11-545_skc34"), ("Wd28_ap", 27432, 205, "kcn", .2f, false, "WNGER_11-545_skc34"),
        ("Wd28p_ap", 4.5f, 10000, null, .04f, false, "WNGER_11-52_skc28"), ("Wd28p_ap", 12.5f, 20000, null, .04f, false, "WNGER_11-52_skc28"),
        ("Wd20_ap", 4.4f, 10000, null, .04f, false, "WNGER_8-60_skc34"), ("Wd20_ap", 13.3f, 20000, null, .04f, false, "WNGER_8-60_skc34"), ("Wd20_ap", 18300, 100, "kcn", .4f, false, "WNGER_8-60_skc34"),
        ("Wd15c_ap", 5.3f, 10000, null, .05f, false, "WNGER_59-60_skc25"), ("Wd15c_ap", 21.4f, 20000, null, .05f, false, "WNGER_59-60_skc25"),
        ("Wd15_ap", 40, 23000, null, .05f, false, "WNGER_59-55_skc28"),
        ("Wd128_he", 45, 19500, null, .05f, false, "WNGER_5-45_skc34"),
        ("Wi38_ap", 4.3f, 10000, null, .06f, false, "WNIT_15-50_m1934"), ("Wi38_ap", 10.6f, 20000, null, .04f, false, "WNIT_15-50_m1934"), ("Wi38_ap", 18000, 510, "kci", .15f, false, "WNIT_15-50_m1934"), ("Wi38_ap", 28000, 380, "kci", .15f, false, "WNIT_15-50_m1934"),
        ("Wi152_ap", 14000, 86, "homog", .3f, false, "WNIT_6-55_m1936"), ("Wi152_ap", 18000, 65, "homog", .35f, false, "WNIT_6-55_m1936"),
        ("G28_ap", 13.5f, 18100, null, .04f, false, "WNGER_11-50_skc09"), ("G28_ap", 22.5f, 21700, null, .05f, false, "WNGER_11-50_skc09"),
        ("G38_ap", 16, 20400, null, .04f, false, "WNGER_15-45_skc13"), ("G38_ap", 20000, 265, "kca", .2f, false, "WNGER_15-45_skc13"),
        ("G305_ap", 15000, 229, "kca", .15f, false, "WNGER_12-50_skc12"),
        ("G21_ap", 16, 12400, null, .05f, false, "WNGER_827-40_skc95"),
        ("G15_ap", 30, 17600, null, .08f, false, "WNGER_59-45_skc16"),
        ("s68_ball", 5, 1750, null, .1f, false, "通行资料"),
        ("F34_ap", 18, 18000, null, .08f, false, "WNFR_134-45_m1912"),
        ("F305_ap", 23, 20600, null, .1f, false, "WNFR_12-45_m1906"), ("F305_ap", 11000, 279, "harvey", .15f, false, "WNFR_12-45_m1906"),
        ("F240_ap", 45, 23812, null, .12f, false, "WNFR_94-50_m1902"),
        ("F138_sap", 25, 16100, null, .06f, false, "WNFR_55-55_m1910"),
        ("Wf38_ap", 4.4f, 10000, null, .07f, false, "WNFR_15-45_m1935"), ("Wf38_ap", 10.9f, 20000, null, .04f, false, "WNFR_15-45_m1935"), ("Wf38_ap", 22000, 393, "kcn", .12f, false, "WNFR_15-45_m1935"), ("Wf38_ap", 27000, 331, "kcn", .15f, false, "WNFR_15-45_m1935"), ("Wf38_ap", 27000, 138, "homog", .35f, true, "WNFR_15-45_m1935"),
        ("Wf33_ap", 4.3f, 10000, null, .05f, false, "WNFR_13-50_m1931"), ("Wf33_ap", 10.2f, 20000, null, .05f, false, "WNFR_13-50_m1931"), ("Wf33_ap", 23000, 342, "kcn", .15f, false, "WNFR_13-50_m1931"),
        ("Wf203_sap", 30, 28000, null, .06f, false, "WNFR_8-50_m1924"),
        ("Wf152_ap", 9970, 122, "homog", .35f, false, "WNFR_6-55_m1930"),
        ("Wj41_ap", 5.7f, 10000, null, .06f, false, "WNJAP_161-45_3ns"), ("Wj41_ap", 13.5f, 20000, null, .04f, false, "WNJAP_161-45_3ns"), ("Wj41_ap", 30000, 203, "usa11", .15f, false, "WNJAP_161-45_3ns"),
        ("Wj36_ap", 6.1f, 10000, null, .07f, false, "WNJAP_14-45_t41"), ("Wj36_ap", 14.4f, 20000, null, .04f, false, "WNJAP_14-45_t41"),
        ("Wj155_ap", 5.4f, 10000, null, .05f, false, "WNJAP_61-60_3ns"), ("Wj155_ap", 20, 20000, null, .05f, false, "WNJAP_61-60_3ns"),
        ("Wj20_ap", 5.3f, 10000, null, .05f, false, "WNJAP_8-50_3ns"), ("Wj20_ap", 18, 20000, null, .05f, false, "WNJAP_8-50_3ns"), ("Wj20_ap", 18000, 120, "vh", .2f, false, "WNJAP_8-50_3ns"),
        ("Wj14_ap", 20, 15800, null, .06f, false, "WNJAP_55-50_3ns"),
        ("Wj127_he", 10, 10190, null, .06f, false, "WNJAP_5-50_3ns"), ("Wj127_he", 20, 14068, null, .06f, false, "WNJAP_5-50_3ns"),
        ("Wj15_he", 8, 10000, null, .06f, false, "WNJAP_6-50_t41"),
        ("R305_ap", 6.43f, 10000, null, .05f, false, "WNRussian_12-52_m1907"), ("R305_ap", 15.46f, 18000, null, .05f, false, "WNRussian_12-52_m1907"), ("R305_ap", 18290, 207, "kca", .15f, false, "WNRussian_12-52_m1907"), ("Wr30_ap", 27430, 127, "kca", .25f, false, "WNRussian_12-52_m1907"),
        ("R30_ap", 10, 10980, null, .06f, false, "WNRussian_12-40_m1895"), ("R30_ap", 5490, 201, "kca", .15f, false, "WNRussian_12-40_m1895"), ("R30_ap", 9140, 129, "kca", .2f, false, "WNRussian_12-40_m1895"),
        ("R203_ap", 32, 20130, null, .1f, false, "WNRussian_8-50_m1905"),
        ("R15_ap", 2000, 99, "kca", .15f, false, "WNRussian_6-45_m1892"), ("R15_ap", 6000, 43, "kca", .3f, false, "WNRussian_6-45_m1892"),
        ("R13_sap", 30, 22315, null, .08f, false, "WNRussian_51-55_m1913"),
        ("R12_sap", 25, 15364, null, .06f, false, "WNRussian_47-50_m1905"),
        ("R75_sap", 13, 6405, null, .06f, false, "WNRussian_29-50_m1891"),
        ("Wb16_ap", 5.1f, 9140, null, .04f, false, "WNBR_16-45_mk1"), ("Wb16_ap", 12.5f, 18290, null, .04f, false, "WNBR_16-45_mk1"), ("Wb16_ap", 22860, 261, "bca", .12f, false, "WNBR_16-45_mk1"), ("Wb16_ap", 32004, 193, "bca", .2f, false, "WNBR_16-45_mk1"), ("Wb16_ap", 27432, 130, "homog", .25f, true, "WNBR_16-45_mk1"),
        ("Wb14_ap", 5.5f, 9140, null, .04f, false, "WNBR_14-45_mk7"), ("Wb14_ap", 13.75f, 18290, null, .04f, false, "WNBR_14-45_mk7"), ("Wb14_ap", 0, 668, "bca", .2f, false, "WNBR_14-45_mk7"), ("Wb14_ap", 18288, 285, "bca", .12f, false, "WNBR_14-45_mk7"), ("Wb14_ap", 18288, 73, "homog", .3f, true, "WNBR_14-45_mk7"),
        ("Wb8_sap", 5.2f, 9140, null, .05f, false, "WNBR_8-50_mk8"), ("Wb8_sap", 16.5f, 18290, null, .05f, false, "WNBR_8-50_mk8"),
        ("Wb6_ap", 6.2f, 9140, null, .05f, false, "WNBR_6-50_mk23"), ("Wb6_ap", 24.1f, 18290, null, .05f, false, "WNBR_6-50_mk23"),
        ("Wb6o_he", 15, 12344, null, .05f, false, "WNBR_6-45_mk12"), ("Wb6o_he", 30, 17145, null, .06f, false, "WNBR_6-45_mk12"),
        ("Wb525_sap", 11900, 64, "homog", .25f, false, "WNBR_525-50_mk1"),
        ("Wb47_he", 40, 15545, null, .06f, false, "WNBR_47-45_mk9"),
        ("A305_ap", 16, 16300, null, .06f, false, "WNAust_12-45"),
        ("U10_ap", 5.17f, 9140, null, .05f, false, "WNUS_10-40_mk3"), ("U10_ap", 10920, 198, "harvey", .15f, false, "WNUS_10-40_mk3"),
        ("U8_ap", 5.43f, 9144, null, .06f, false, "WNUS_8-45_mk6"), ("U8_ap", 10.16f, 13716, null, .06f, false, "WNUS_8-45_mk6"), ("U8_ap", 10920, 127, "harvey", .15f, false, "WNUS_8-45_mk6"),
        ("U7_ap", 4.1f, 6860, null, .06f, false, "WNUS_7-45_mk2"), ("U7_ap", 10920, 81, "harvey", .2f, false, "WNUS_7-45_mk2"),
        ("U6_ap", 6.26f, 9140, null, .06f, false, "WNUS_6-50_mk8"), ("U6_ap", 10970, 69, "harvey", .3f, false, "WNUS_6-50_mk8"),
        ("U4_sap", 8.6f, 9140, null, .06f, false, "WNUS_4-50_mk9"), ("U4_sap", 39.9f, 17920, null, .06f, false, "WNUS_4-50_mk9"), ("U4_sap", 5760, 51, "homog", .25f, false, "WNUS_4-50_mk9"),
        ("Wu3_he", 13.92f, 9144, null, .08f, false, "WNUS_3-50_mk10-22"), ("Wu3_he", 33.1f, 12802, null, .06f, false, "WNUS_3-50_mk10-22"),
        ("aa_bof_aa", 3.53f, 3658, null, .12f, false, "WNUS_4cm-56_mk12"), ("aa_bof_aa", 1.05f, 1839, null, .12f, false, "WNUS_4cm-56_mk12"),
        ("aa_oer_aa", 2.77f, 1839, null, .1f, false, "WNUS_2cm-70_mk234"),
    ];
}
