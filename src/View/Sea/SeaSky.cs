using System;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 天空、太阳、雾、后期：就是陆战那个部件，换一套海上的天光。画面组可以改这个文件
public sealed class SeaSky : ISeaPart
{
    public readonly SkyPart Sky = new(); public Mood Mood => Sky.Mood; Vector4 _air;
    public void Prepare(SeaStage s) => Sky.Prepare(s); public void Load(SeaStage s) { Sky.Load(s); _air = Mood.Fg; }
    public void Frame(SeaStage s) { Sky.Frame(s); var a = Air(s); if (MathF.Abs(a.Y - _air.Y) < _air.Y * .02f || s.Part<SeaDeep>() is { On: true }) return; _air = a; RenderingServer.GlobalShaderParameterSet("g_fg", a); }
    // 霾贴着海面，约一千五百米厚：镜头升高以后，视线只有一小截在霾里，远处那一项跟着变淡。不然站在战区上空往下看只有一片灰
    public Vector4 Air(SeaStage s) { float h = MathF.Max(s.Eye.Y, 1) / 1500, k = (1 - MathF.Exp(-h)) / h; var f = Mood.Fg; return new(f.X, f.Y * k * k, f.Z, f.W); }
    public void Unload(SeaStage s) => Sky.Unload(s);
}

// 海上各种天气的底子（view.md 第 12 节）。雾按能见度算：看得见的最远处剩一成
public static class SeaLight
{
    static Vector3 V(float a, float b, float c) => new(a, b, c);
    public static Mood.Base Of(SeaStage s)
    {
        float vis = MathF.Max(500, s.Env.Vis), x = 11000 / vis, y = 1.0e8f / vis / vis; var sea = V(.05f, .085f, .105f);
        // 夜里提亮些：海上没有别的东西反光，照陆战的夜色船和水都糊成一片黑；阴天的夜更要多补
        float h = ((s.Hour % 24) + 24) % 24, nt = MathF.Max(Sim.M0.Ss(18.9f, 20.4f, h), Sim.M0.Ss(5.6f, 4.3f, h)); bool fine = s.Sky is Sim.Sky.Sun or Sim.Sky.Clear; var o = Day(s, x, y, sea); if (nt > 0) { float a = Mathf.Lerp(1, fine ? 1.7f : 2.6f, nt), b = Mathf.Lerp(1, fine ? 1.6f : 1.45f, nt); o = o with { Sun = o.Sun * a, Zen = o.Zen * b, Hor = o.Hor * b, Haze = o.Haze * b }; } return o;
    }
    static Mood.Base Day(SeaStage s, float x, float y, Vector3 sea)
    {
        float vis = s.Env.Vis; return s.Sky switch
        {
            Sim.Sky.Sun => new(new Vector4(x, y, 0, 1), V(3.75f, 3.36f, 2.72f), V(.24f, .41f, .80f), V(.50f, .60f, .74f), V(.52f, .67f, .86f), sea),
            Sim.Sky.Clear => new(new Vector4(x, y, 0, .9f), V(3.35f, 3.00f, 2.45f), V(.27f, .40f, .70f), V(.52f, .57f, .64f), V(.545f, .62f, .72f), sea),
            Sim.Sky.Mist when vis > 9000 => new(new Vector4(x, y, .86f, 0), V(1.45f, 1.36f, 1.20f), V(.43f, .475f, .54f), V(.56f, .59f, .61f), V(.60f, .63f, .65f), sea * 1.2f),                             // 北海的薄霾：天是灰的，但看得远
            Sim.Sky.Mist => new(new Vector4(x, y, .93f, 0), V(1.05f, 1, .92f), V(.58f, .61f, .65f), V(.60f, .62f, .63f), V(.64f, .66f, .67f), sea * 1.4f),
            Sim.Sky.Rain => new(new Vector4(x, y, .9f, 0), V(.72f, .73f, .74f), V(.44f, .48f, .54f), V(.44f, .47f, .50f), V(.44f, .47f, .50f), sea),
            Sim.Sky.Snow => new(new Vector4(x, y, .9f, 0), V(.95f, .97f, 1), V(.58f, .62f, .69f), V(.60f, .63f, .67f), V(.60f, .63f, .67f), sea * 1.3f),
            _ => new(new Vector4(x, y, .80f, 0), V(.95f, .96f, .96f), V(.50f, .54f, .60f), V(.52f, .55f, .58f), V(.51f, .55f, .59f), sea)
        };
    }
}
