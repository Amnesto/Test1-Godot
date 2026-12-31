using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 旗：国旗挂后桅斜桁，桅断了或没有斜桁挂船艉旗杆；桅顶长旒；蒸汽军舰上阵桅顶再升一面。被夺的船胜利者的旗在上、原来的在下。旗舰桅顶不挂长旒，挂将旗。旗舰发号令时升一串信号旗（见 Hoist）。每种旗一批
public sealed partial class SeaFleetView
{
    sealed class Flag { public Row16<ShipInst> B; public Rid Mat, Tex; } readonly Dictionary<string, Flag> _fl = []; Rid _cloth; readonly HashSet<string> _none = [];
    void FlagLoad(SeaStage s)
    {
        LampLoad(s);
        const int nx = 20, ny = 6; var v = new Vector3[(nx + 1) * (ny + 1)]; var ix = new List<int>(); for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) v[j * (nx + 1) + i] = new(i / (float)nx, j / (float)ny - .5f, 0); for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i; ix.AddRange([a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2]); } _cloth = FxMesh.Make(v, [.. ix]);
        foreach (var q in V) if (q.Flag != null) { Need(s, q.Flag); Need(s, q.Pen); }
        for (int i = 0; i < Code.Length; i++) Cloth(s, Code[i], i); Cloth(s, Line, -1); Cloth(s, Red, -2);
        for (int f = 0; f < s.Setup.Fleets.Count; f++) { int g = -1, n = 0; for (int i = 0; i < s.Ships.Length; i++) if (s.Ships[i].Fac == f) { n++; if (s.Ships[i].Set.Flag || g < 0) g = i; } if (n >= 3 && V[g].Flag != null) V[g].Adm = "a:" + V[g].Flag; }
    }
    // 信号旗十四面，样子照通用信号旗：菱形、对半、四格、棋盘、方心、三道、斜十字、正十字。绳子和红布也当旗画
    static readonly string[] Code = [.. Enumerable.Range(0, 14).Select(i => "s:" + i)]; const string Line = "s:l", Red = "s:r";
    void Cloth(SeaStage s, string k, int n)
    {
        const int w = 96, h = 80; var px = new byte[w * h * 3]; ReadOnlySpan<byte> C = [222, 217, 200, 163, 36, 31, 36, 64, 125, 216, 168, 52, 24, 23, 24, 92, 78, 56, 118, 26, 24]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float u = (x + .5f) / w, v = (y + .5f) / h, a = MathF.Abs(u - .5f), b = MathF.Abs(v - .5f); bool q = u < .5f == v < .5f; int c = n switch { -2 => 6, -1 => 5, 0 => a + b < .5f ? 1 : 0, 1 => u < .5f ? 0 : 1, 2 => u < .5f ? 3 : 2, 3 => q ? 3 : 4, 4 => ((int)(u * 4) + (int)(v * 4)) % 2 == 0 ? 2 : 0, 5 => a < .2f && b < .2f ? 0 : 2, 6 => a < .2f && b < .2f ? 2 : 0, 7 => u < .333f ? 1 : u < .667f ? 0 : 2, 8 => q ? 1 : 0, 9 => MathF.Abs(a - b) < .11f ? 1 : 0, 10 => a < .1f || b < .12f ? 2 : 0, 11 => b < .167f ? 0 : 2, 12 => v < .5f ? 2 : 1, _ => 3 };
            C.Slice(c * 3, 3).CopyTo(px.AsSpan((y * w + x) * 3));
        }
        using var im = Image.CreateFromData(w, h, false, Image.Format.Rgb8, px); im.GenerateMipmaps(); var f = new Flag { Tex = RenderingServer.Texture2DCreate(im), Mat = RenderingServer.MaterialCreate() }; RenderingServer.MaterialSetShader(f.Mat, Assets.Gd("sea_ship_flag").GetRid()); RenderingServer.MaterialSetParam(f.Mat, "tex", f.Tex); f.B = new(_cloth, f.Mat, s.Scenario, 8, Big); _fl[k] = f;
    }
    // 绳子和杆子：两条窄片十字交叉，从哪边看都有粗细
    void Rod(SeaStage s, Vector3 p, float w, float h, float dir, Vector3 lean) { for (int j = 0; j < 2; j++) { float d = dir + j * MathF.PI / 2; Put(s, Line, p - new Vector3(MathF.Sin(d), 0, MathF.Cos(d)) * w * .5f, w, h, d, 1, 0, 0, lean); } }
    // 旗号：从桅的高处斜拉一根绳到下风那边的舷边，旗一面挨一面串在绳上，升上去、停一阵、降下来。有船艉图的木帆船和机器船用成套的信号旗，更早的船只升一块红布。
    // 记事件的时候（Harm.cs）先问过 SeaStage.Show：只有自己这一队的号令才升旗，对面的不替他报信
    const float HoistFor = 55; public int Hoists;
    void Hoist(SeaStage s, Vis v, int i, in Transform3D at, int hi, float dir, float wk)
    {
        float t = s.T - v.HoistAt; if (v.HoistAt < 0 || t < 0 || t > HoistFor) return; var k = v.K; var h = s.Ships[i].H; bool mech = s.Ships[i].T.Prop >= Prop.Steam, code = mech || SeaTex.Get.Stern(s.Ships[i].T.Key) != null; float go = MathF.Min(MathF.Min(1, t / 6), MathF.Min(1, (HoistFor - t) / 5)); go = go * go * (3 - 2 * go);
        // 桨船临战放倒了桅：红布绑在长杆上，在船艉凉棚前面从平放举到竖直
        if (hi < 0) { if (code || !k.HasEns) return; float zp = k.Ens.Z + MathF.Max(1.8f, h.L * .13f), a0 = (1 - go) * 1.35f, len = 4.6f; var (sn, cs) = MathF.SinCos(a0); var ax = at.Basis.Z.Normalized(); var ln = new Vector3(ax.X, 0, ax.Z) * (sn / cs); var foot = at * new Vector3(v.HoistSide * .7f, h.DeckY(zp) + .1f, zp); Hoists++; Rod(s, foot + (Vector3.Up + ln) * len * cs * .5f, .06f, len * cs, dir, ln); Put(s, Red, foot + (Vector3.Up + ln) * (len - .65f) * cs, 1.5f, 1.1f * cs, dir, wk, i * .37f % 1, 0, ln); return; }
        int m = hi; if (!mech) for (int j = 0; j < k.Masts.Length && j < h.Masts.Length; j++) if (Up(s, v, i, j) && k.Masts[j].Z < k.Masts[m].Z && k.Masts[j].H > k.Masts[hi].H * .6f) m = j;
        ref var q = ref k.Masts[m]; float side = v.HoistSide, dk = h.DeckY(q.Z), y1 = dk + (q.H - dk) * .84f, z1 = q.Zt(y1) - .3f, z0 = q.Z - (mech ? .04f : .16f) * q.H; if (y1 - dk < 4) return; Vector3 a = at * new Vector3(q.X + side * .3f, y1, z1), b = at * new Vector3(side * h.B * .4f, h.DeckY(z0) + 1, z0), l = b - a; if (l.Y > -3) return;
        float fh = Math.Clamp(q.H * .045f, .9f, 2.4f), drop = -l.Y, step = fh * 1.12f / drop; int n = Math.Min(code ? 3 + v.HoistKey % 2 : 1, (int)(.8f / step)); if (n < 1) return; float low = 1 - n * step; var lean = new Vector3(l.X / l.Y, 0, l.Z / l.Y); Hoists++;
        for (int j = 0; j < n; j++) Put(s, code ? Code[(v.HoistKey * 3 + j * 5) % Code.Length] : Red, a + l * (low * (1 - go) + (j + .5f) * step), fh * 1.2f, fh, dir, wk, (i * .37f + j * .21f) % 1, 0, lean);
        if (v.Ppm * .04f > .3f) Rod(s, (a + b) * .5f, .04f, drop, dir, lean);
    }
    // 旧版旗帜包未包含这两个国家。用与原旗面相同的贴图通道绘制小尺寸国旗。
    static Image FlagImage(SeaTex tx, string key)
    {
        string flag = key.StartsWith("a:") ? key[2..] : key;
        if (flag is not ("ukr" or "irn"))
        {
            var texture = new Image();
            if (tx.FlagPng(key) is { } png) texture.LoadPngFromBuffer(png); else texture.LoadWebpFromBuffer(tx.FlagWebp(key));
            return texture;
        }
        var (w, h, _) = tx.Flag(key);
        var image = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        if (flag == "ukr")
        {
            image.Fill(new Color("ffd700"));
            image.FillRect(new Rect2I(0, 0, w, h/2), new Color("0057b7"));
            return image;
        }
        var red = new Color("da0000");
        image.Fill(Colors.White);
        image.FillRect(new Rect2I(0, 0, w, h/3), new Color("239f40"));
        image.FillRect(new Rect2I(0, 2*h/3, w, h/3), red);
        for (int x = 1; x < w - 3; x += 5)
            foreach (int y in new[]{h/3 - 4, 2*h/3 + 1}) image.FillRect(new Rect2I(x, y, 3, 3), Colors.White);
        // 中间的弯月和剑在远景以剪影显示。
        for (int y = -12; y <= 12; y++) for (int x = -14; x <= 14; x++)
        {
            int u = Math.Abs(x);
            int d = u*u + y*y;
            if (u <= 1 || d is > 103 and <= 157 && y > -9 ||
                (u-1)*(u-1)*2 + y*y < 126 && (u+1)*(u+1)*2 + (y+2)*(y+2) > 107)
                image.SetPixel(x + w/2, y + h/2, red);
        }
        return image;
    }

    Flag Need(SeaStage s, string k)
    {
        if (k == null || _none.Contains(k)) return null; if (_fl.TryGetValue(k, out var f)) return f; var tx = SeaTex.Get; if (tx == null || !tx.HasFlag(k)) { _none.Add(k); return null; } using var im = FlagImage(tx, k); im.GenerateMipmaps(); f = new Flag { Tex = RenderingServer.Texture2DCreate(im), Mat = RenderingServer.MaterialCreate() }; RenderingServer.MaterialSetShader(f.Mat, Assets.Gd("sea_ship_flag").GetRid()); RenderingServer.MaterialSetParam(f.Mat, "tex", f.Tex); RenderingServer.MaterialSetParam(f.Mat, "zi", tx.Flag(k).zi); f.B = new(_cloth, f.Mat, s.Scenario, 8, Big); return _fl[k] = f;
    }
    void FlagBegin() { _lamp.N = 0; Hoists = 0; foreach (var f in _fl.Values) f.B.N = 0; } void FlagEnd() { _lamp.Flush(); foreach (var f in _fl.Values) f.B.Flush(); }
    void Put(SeaStage s, string k, Vector3 p, float L, float h, float dir, float wind, float rnd, float torn, Vector3 lean = default) { if (Need(s, k) is { } f) f.B.Add() = new ShipInst(new Transform3D(new Vector3(L, h, dir), new Vector3(rnd, wind, torn), lean, p), default); }
    // 这根桅还立着（桅脚下的上层建筑也没塌）
    static bool Up(SeaStage s, Vis v, int i, int m) => (uint)m < (uint)s.Ships[i].H.Masts.Length && !(v.Unseated?[m] > 0) && s.B.Masts[s.B.MastAt[i] + m].Down == 0 && !(v.K.MastOn[m] >= 0 && s.B.Parts[s.B.PartAt[i] + v.K.MastOn[m]].Down == 2);
    void Flags(SeaStage s, Vis v, int i, ref ShipSnap b)
    {
        if (v.Flag == null || b.Depth > 1.5f || b.S is SState.Sunk || b.Sink > .75f) return; var k = v.K; var h = s.Ships[i].H; var at = v.At; bool mech = s.Ships[i].T.Prop >= Prop.Steam, prize = b.S == SState.Prize && b.Own != s.Ships[i].Fac; if (b.S is SState.Struck or SState.Scuttled) return;
        // 汽船上的旗按船上感到的风飘。斜桁前面就是后桅纵帆，顺风时旗贴着帆往下风那边让开，不从帆布里穿过去
        var w = s.Wind - (mech ? s.Vel[i] : Vector3.Zero); float dir = MathF.Atan2(w.X, w.Z), wk = Math.Clamp(new Vector2(w.X, w.Z).Length() / 14, 0, 1), rnd = i * .37f % 1, torn = Math.Clamp(1 - b.Str, 0, 1) * .35f; string own = v.Flag, top = prize ? s.Setup.Fleets[b.Own].Nation is var n ? SeaTex.Get.Ensign(n) ?? own : own : own; float L = h.L, H = MathF.Max(h.Top, 6);
        bool pk = k.HasPeak && Up(s, v, i, k.Peak.mast); if (pk || k.HasEns) { bool old = !s.Ships[i].T.Raw.TryGetProperty("fam", out _); float z = old ? 8.4f * H / 62 : mech && pk ? Math.Clamp(L * .044f, 1.5f, 7.4f) : MathF.Max(1.1f, k.Ens.W), fh = z * (old ? .55f : .56f); var p = pk ? k.Peak.p : new Vector3(k.Ens.X, k.Ens.Y, k.Ens.Z); p = at * (p - new Vector3(0, fh * .5f + .15f, .1f)); if (v.BrokeAt >= 0) p = Aft(s, v, i, ref b) * (at.AffineInverse() * p); float ed = dir; if (pk && !mech) { float hd = MathF.Atan2(at.Basis.Z.X, at.Basis.Z.Z), off = M0.Wrap(dir - hd); if (MathF.Abs(off) < .6f) ed = hd + (off < 0 ? -.6f : .6f); } Put(s, top, p, z, fh, ed, wk, rnd, torn); if (prize) Put(s, own, p - at.Basis.Y * fh * 1.15f, z * .8f, fh * .8f, ed, wk, rnd + .3f, torn); }
        int hi = -1; for (int m = 0; m < k.Masts.Length && m < h.Masts.Length; m++) if (Up(s, v, i, m) && (hi < 0 || k.Masts[m].H > k.Masts[hi].H)) hi = m; if (v.BrokeAt >= 0) return; Hoist(s, v, i, at, hi, dir, wk); if (hi < 0) return; ref var a = ref k.Masts[hi]; float pw = MathF.Min(12, H * .24f); if (v.Adm != null && !prize) { float az = pw * .34f, ah = pw * .2f; Put(s, v.Adm, at * new Vector3(a.X, a.H - ah * .5f - .1f, a.Zt(a.H) - .1f), az, ah, dir, wk, rnd, torn); } else Put(s, v.Pen, at * new Vector3(a.X, a.H - .3f, a.Zt(a.H) + .2f), pw, MathF.Min(.5f, pw * .05f), dir, wk, rnd, 0);
        if (mech && !prize) for (int m = 0; m < k.Masts.Length && m < h.Masts.Length; m++) if (m != hi && Up(s, v, i, m) && k.Masts[m].H > 9) { float z = Math.Clamp(L * .034f, 1.4f, 5.6f); ref var q = ref k.Masts[m]; Put(s, own, at * new Vector3(q.X, q.H - z * .28f - .1f, q.Zt(q.H) - .1f), z, z * .56f, dir, wk, rnd + .6f, torn); break; }
    }
    void FlagFree() { LampFree(); foreach (var f in _fl.Values) { f.B.Free(); RenderingServer.FreeRid(f.Mat); RenderingServer.FreeRid(f.Tex); } _fl.Clear(); if (_cloth.IsValid) RenderingServer.FreeRid(_cloth); _cloth = default; }
}
