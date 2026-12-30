using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;
using Sky = Era.Sim.Sky;
using V4 = System.Numerics.Vector4;

namespace Era.View;

// 雨、雪、落叶、风沙、鸟。雨雪叶是固定的一批实例，位置由着色器绕着镜头循环，CPU 不用管
public sealed partial class FxPart
{
    Row16<Row> _fall, _birds; Rid _fMat, _fMesh, _bMat, _bMesh; Shader _fSh, _bSh; float _sand;

    void LoadAmbient(Stage s)
    {
        var sky = s.Setup.Sky; string gp = Env.Region; bool snowy = gp == "snow"; float am = sky == Sky.Snow ? 1 : snowy ? sky switch { Sky.Sun => 0, Sky.Clear => .10f, Sky.Dull => .75f, _ => 1 } : 1; int kd = sky == Sky.Rain ? 1 : sky == Sky.Snow || snowy ? 0 : gp is "aut" or "win" ? 2 : -1;
        if (kd == 2 && sky == Sky.Mist) am = .4f; if (sky is Sky.Rain or Sky.Snow && (s.Rain > 0 || s.Snow > 0)) kd = -1;   // 天空部件报了雨雪量就是它自己在画，这里不重复
        if (kd >= 0 && am > 0)
        {
            int n = kd switch { 0 => Lv(1300, 3000, 5000, 7000), 1 => Lv(1800, 4500, 8000, 12000), _ => Lv(50, 110, 110, 160) }; _fSh = GD.Load<Shader>("res://shaders/fx_fall.gdshader"); _fMat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_fMat, _fSh.GetRid()); RenderingServer.MaterialSetRenderPriority(_fMat, 22); RenderingServer.MaterialSetParam(_fMat, "kd", kd); RenderingServer.MaterialSetParam(_fMat, "am", am); Env.Use(_fMat);
            _fMesh = FxMesh.Quad(1); _fall = new Row16<Row>(_fMesh, _fMat, s.Scenario, n, new Aabb(-9000, -9000, -9000, 18000, 18000, 18000)); for (int i = 0; i < n; i++) _fall.Add().A = new V4(R(), R(), R(), R()); _fall.Flush();
        }
        Birds(s, gp);
    }

    static readonly Dictionary<string, (Vector3 c, float s, float f, float v)> Kd = new() { ["crow"] = (new(.018f, .018f, .022f), .74f, 4.2f, 9), ["gull"] = (new(.62f, .64f, .66f), .98f, 2.8f, 9), ["kite"] = (new(.085f, .055f, .032f), 1.35f, .35f, 7), ["dove"] = (new(.30f, .31f, .35f), .52f, 6.5f, 13), ["stork"] = (new(.66f, .64f, .60f), 1.5f, 1.5f, 8) };
    void Birds(Stage s, string gp)
    {
        var L = new List<Row>(); int k = 0; var T = s.Land.Trees; void At(string kd, int n, float r, float h)
        {
            if (s.Q.Level == 0) n /= 2; float x = R() * 700 - 350, z = R() * 700 - 350; if (T.Length > 0 && R() < .7f) { var q = T[_r.I(T.Length)]; x = q.X; z = q.Z; } x = Math.Clamp(x, -420, 420); z = Math.Clamp(z, -420, 420); var K = Kd[kd]; float y = s.Land.Bare(x, z) + h, sp = K.v * (R() < .5f ? -1 : 1);
            for (int i = 0; i < n; i++) L.Add(new Row { A = new V4(k, kd == "kite" ? R() : (float)i / n * .16f + R() * .13f, R(), K.s * (.88f + .24f * R())), B = new V4(K.c.X, K.c.Y, K.c.Z, K.f * (.9f + .2f * R())), C = new V4(x, y, z, r), D = new V4(sp, 0, 0, 0) }); k++;
        }
        bool H(string l) => ("," + l + ",").Contains("," + gp + ","); if (s.Setup.Sky is Sky.Rain or Sky.Snow || s.Setup.Hour is < 5.5f or > 19.5f) return;     // 雨雪、夜里没有鸟
        if (s.Land.Sea != null || H("hol")) { At("gull", 16, 70, 30); At("gull", 10, 45, 22); } if (H("des,dry,mes,step,veld,mx,and,med,cri")) { At("kite", 5, 75, 85); At("kite", 3, 60, 70); } if (!H("des")) At(H("med,mes,mx,sch,jp") ? "dove" : "crow", H("snow,win") ? 34 : 22, 58, 34); if (H("eu,aut,win,snow,eng,hol,nch,loe,cri")) At("crow", 18, 80, 48); if (H("sch,jp,hol")) At("stork", 7, 95, 40);
        if (L.Count == 0) return; var P = new List<Vector3>(); var U = new List<Vector2>(); var N = new List<Vector3>(); var I = new List<int>(); void Q(params (float x, float y, float z, float w)[] v) { int o = P.Count; foreach (var a in v) { P.Add(new(a.x, a.y, a.z)); U.Add(new(a.w, 0)); N.Add(Vector3.Up); } for (int i = 2; i < v.Length; i++) I.AddRange([o, o + i - 1, o + i]); }
        Q((0, .01f, .27f, 0), (-.045f, 0, .10f, 0), (-.05f, 0, -.10f, 0), (0, .02f, -.12f, 0), (.05f, 0, -.10f, 0), (.045f, 0, .10f, 0)); Q((0, .01f, -.10f, 0), (-.085f, 0, -.33f, 0), (.085f, 0, -.33f, 0)); foreach (int g in (int[])[1, -1]) { Q((.035f * g, 0, .10f, 0), (.035f * g, 0, -.09f, 0), (.33f * g, 0, -.07f, .5f), (.33f * g, 0, .12f, .5f)); Q((.33f * g, 0, .12f, .5f), (.33f * g, 0, -.07f, .5f), (.68f * g, 0, -.10f, 1.1f), (.60f * g, 0, .03f, 1)); }
        _bMesh = FxMesh.Make(P.ToArray(), I.ToArray(), U.ToArray(), N.ToArray()); _bSh = GD.Load<Shader>("res://shaders/fx_bird.gdshader"); _bMat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_bMat, _bSh.GetRid()); _birds = new Row16<Row>(_bMesh, _bMat, s.Scenario, L.Count); foreach (var r in L) _birds.Add() = r; _birds.Flush();
    }

    void Ambient(Stage s)
    {
        if (_birds != null) RenderingServer.MaterialSetParam(_bMat, "tm", _t); if (_fall != null) RenderingServer.MaterialSetParam(_fMat, "wind", Env.Wind); if (_g <= 0) return; var c = s.Eye; float gy = s.Ground.Y(c.X, c.Z);
        if (s.Setup.Sky == Sky.Rain && c.Y - gy < 40) { float n = _g * 170; for (; n > R(); n--) { float a = R() * 6.283f, r = 2 + 26 * MathF.Sqrt(R()), x = c.X + MathF.Cos(a) * r, z = c.Z + MathF.Sin(a) * r; var p = new Vector3(x, s.Ground.Y(x, z) + .03f, z); if (!s.Sees(p, .3f)) continue; Smoke.Add(p, new Vector3(0, .5f, 0), .16f + R() * .1f, .02f, .07f, Puffs.Water, .35f, _t); } }   // 雨点砸在地上
        if (Env.Region is "des" or "dry" or "mes" && s.Setup.Sky is not (Sky.Rain or Sky.Snow) && c.Y - gy < 120)   // 贴着地皮跑的沙
        {
            float w = MathF.Sqrt(Env.Wind.X * Env.Wind.X + Env.Wind.Z * Env.Wind.Z); if (w < .3f) return; var d = new Vector3(Env.Wind.X, 0, Env.Wind.Z) / w; float gust = .5f + .5f * MathF.Sin(_t * .23f) * MathF.Sin(_t * .11f + 2); _sand += _g * (3 + 16 * gust) * MathF.Min(2, w / 2.3f);
            for (; _sand > 1; _sand--) { float a = R() * 6.283f, r = 20 + 170 * MathF.Sqrt(R()), x = c.X + MathF.Cos(a) * r, z = c.Z + MathF.Sin(a) * r; if (s.Ground.At(x, z) is 1 or 3 or 4 or 8) continue; Smoke.Add(x, s.Ground.Y(x, z) + .3f, z, d.X * (4 + 5 * R()), .1f + .2f * R(), d.Z * (4 + 5 * R()), 3.5f + R() * 2.5f, 1.2f, 3 + 3 * R(), Puffs.Dust, .045f + .05f * gust, _t); }
        }
    }
    void FreeAmbient() { if (_fall != null) { _fall.Free(); RenderingServer.FreeRid(_fMesh); RenderingServer.FreeRid(_fMat); _fall = null; } if (_birds != null) { _birds.Free(); RenderingServer.FreeRid(_bMesh); RenderingServer.FreeRid(_bMat); _birds = null; } }
}
