using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    // 每种机枪、航炮口径取表内一款主弹，同一架喷火，同样的八组弹着序列。只算打中左翼的发数。
    static void Calibre()
    {
        var guns = GameDb.Get.Kinds.Where(k => k.Cls == Cls.Air).SelectMany(k => Ty(k.Id).Fit.Guns.Select(g => (k.Id, A: g.Ap.Ammo)))
            .GroupBy(x => MathF.Round(1000 * x.A.DRef, 2)).OrderBy(g => g.Key);
        int count = 0;
        foreach (var g in guns)
        {
            var (id, ammo) = g.First(); int[] hits = new int[8]; bool ok = true;
            for (int i = 0; i < hits.Length; i++)
            {
                var b = Mk((uint)i + 3, W("xb_spi", 0, 0, -500), W(id, 1, 0, 500)); var u = b.Units[0]; var p = u.Air.Planes[0];
                var air = Aircraft.Of(b); var ty = u.Air.Ty; ok &= b.Cmd(u, Order.Of(Ord.Cap)); Steps(b, 30, stop: () => MathF.Abs(p.Z) < 260);
                var aim = b.Rng(i, Use.Fire);
                while (p.On && hits[i] < 400)
                {
                    var at = p.World(new Vector3(ty.Half * aim.R(.4f, .85f), ty.Y0, (ty.Zr + ty.Zf) * .5f)); var from = at + p.Ay * 5;
                    if (!air.Ray(from, at - p.Ay * 5, -1, out var h) || h.Un != u.Id || h.Plane != 0 || h.Part != 3) break;
                    var t = Terminal.Of(ammo, ammo.V0); var r = b.Rng(hits[i]++, Use.Fire);
                    air.Hit(h, ref t, new Shot { Un = 1, Man = -1, Fac = 1, V = -p.Ay * ammo.V0, P = from, Ammo = (short)ammo.Id }, ref r);
                }
                ok &= p.Dead && p.Why == 1 && u.N == u.N0 - 1 && hits[i] > 0 && b.Events.Count(e => e.T == EvT.AirDead) == 1;
            }
            count++; Ok(ok, $"{id} {ammo.Name}（弹径 {g.Key:0.##} 毫米），八架喷火平均中弹 {hits.Average():0.0} 发击落，范围 {hits.Min()} 至 {hits.Max()} 发");
        }
        Ok(count >= 12, $"覆盖 {count} 种机载枪炮口径");
    }

    // 网页版 w3_msl.js 的 fireM。悬停直升机背向来弹，喷气机迎头直飞，均不放热焰弹，无压制。
    // Pk 是发射时咬住的概率，途中仍会失效。只推进弹道和制导，保留近炸引信，不让前一发击毁后续的靶机。
    static void Pk()
    {
        // 另存网页 w3_arms.js 的两栏基准，不能拿被测代码读出的同一张表自证。
        var pk = new Dictionary<string, (float Hel, float Jet)>
        {
            ["sa7"] = (.42f, .16f), ["hn5"] = (.40f, .16f), ["stn"] = (.72f, .46f), ["igl"] = (.58f, .36f),
            ["blpm"] = (.10f, .03f), ["jvl"] = (.40f, .24f), ["rapm"] = (.62f, .42f), ["aim9"] = (.30f, .18f),
            ["aim9l"] = (.72f, .62f), ["aa2"] = (.22f, .11f), ["r60"] = (.46f, .34f), ["r73"] = (.64f, .54f), ["pl2"] = (.22f, .11f),
            // m0 在原版之后新增。记录初版模拟基准，检验射程、角度、近炸与失效，不能当作实弹命中率。
            ["hvm"] = (.65f, .43f), ["pl8"] = (.72f, .62f),
            ["aim9x"] = (.72f, .62f), ["asraam"] = (.72f, .62f), ["pl10"] = (.72f, .62f), ["hn6"] = (.58f, .36f), ["misagh2"] = (.58f, .36f),
            // 冷战到 2000 年代法军和伊拉克军补充的三种，按数据表初版数值记录。
            ["magic1"] = (.46f, .33f), ["magic2"] = (.72f, .62f), ["mistral"] = (.75f, .50f)
        };
        const int n = 256; uint seed = 17; int rows = 0;
        var dir = Vector3.Normalize(new Vector3(1, 0, 1));
        foreach (var m in GameDb.Get.Msl.Values.Where(m => m.Pk != null))
        foreach (bool jet in new[] { false, true })
        foreach (float d in new[] { m.R0 + 25, (m.R0 + m.R1) / 2, m.R1 * .9f })
        {
            var b = Mk(seed++, W("za_stn", 0, -450, -450), W(jet ? "va_f4" : "va_uh1", 1, 300, 300));
            b.Serial = true; b.Hulls.Remove(Aircraft.Of(b)); var ms = Missiles.Of(b); var u = b.Units[0]; var e = b.Units[1]; var p = e.Air.Planes[0];
            var from = new Vector3(0, 180, 0) - dir * (d / 2); var at = from + dir * d;
            p.X = at.X; p.Y = at.Y; p.Z = at.Z; p.H = C.PI * (jet ? 1.25f : .25f); p.Gear = p.Gone = false; p.Flr = 0; p.Frame();
            p.Vel = jet ? -dir * e.Air.Ty.D.V : Vector3.Zero;
            float aspect = m.G != "ir" ? 1 : m.Asp ? (jet ? .55f : 1.1f) : (jet ? .55f : 1.05f);
            if (!pk.TryGetValue(m.Key, out var basis)) { Ok(false, $"{m.Key} 缺独立基准"); continue; }
            float web = (jet ? basis.Jet : basis.Hel) * (1 - .35f * d * d / (m.R1 * m.R1)) * aspect;
            float chance = Missiles.Chance(m, e.Air.Ty, p, from, u.Sup);
            var ammo = b.Ph.Missile(m.Key); if (ammo == null) { Ok(false, $"{m.Key} 无对应弹药"); continue; }
            for (int i = 0; i < n; i++) ms.Shoot(u, -1, m, ammo, from, dir, 0, e.Id, 0);
            int locked = 0, failed = 0;
            for (int i = 0; i < 12 * C.HZ; i++)
            {
                b.Phys.Step(); ms.After(); b.Events.Clear();
                if (i == 0) { locked = ms.Live.Count(r => r.Hit); failed = ms.Live.Count(r => r.Hit && !r.Ok); }
                if (ms.Live.Count == 0) break;
                p.X += p.Vel.X * C.DT; p.Z += p.Vel.Z * C.DT; p.Frame(); b.Tick++; b.T = b.Tick * C.DT;
            }
            var tally = ms.Tally.GetValueOrDefault(m.Key);
            float tol = 4 * MathF.Sqrt(n * web * (1 - web)) + 1;
            bool ok = MathF.Abs(chance - web) < 1e-5f && tally.Shot == n && MathF.Abs(locked - n * web) <= tol && tally.Hit >= locked - failed && tally.Hit <= locked;
            rows++; Ok(ok, $"{m.Key} {(jet ? "喷气" : "直升")} {d:0} 米，基准 Pk {web:P1}，咬住 {locked}/{n}，其中可能失效 {failed}，近炸命中 {tally.Hit}/{tally.Shot} ({tally.Hit / (float)n:P1})");
        }
        Ok(rows == pk.Count * 6, $"对空导弹共测 {rows} 组，每组 {n} 发");
    }
}
