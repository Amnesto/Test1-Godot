using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 房屋、院子、城墙、桥、栅栏、战壕里的木料、铁丝网、碉堡，以及它们被打坏的样子。
// 完好的房子是大网格（Town）；挨了打的那一座在后台切成几百块带厚度的碎块（Shatter），换上去当刚体算（Wreck）。
// 损坏程度只看 Stage.Ground（模拟定的）；事件只用来决定碎块往哪飞
public sealed partial class HousePart : IPart
{
    // ---- 给特效、声音部件用的 ----
    public struct Smoke { public Vector3 P; public float Q; public bool Camp, On; }                      // 烟囱口（Camp 假）和营火（Camp 真）。Q 烟的浓淡 0.7–1.3；On 假就别冒了
    public Smoke[] Smokes = [];
    public struct Puff { public Vector3 P, V; public float Life, S0, S1, A; public byte K; public int C; }              // 一团：出生位置、速度、活几秒、大小从 S0 长到 S1（米）、不透明度。K 0 灰白烟 3 尘土 4 黑烟 7 火苗；C 颜色 0xRRGGBB（开方存），0 用种类自己的
    public readonly List<Puff> Puffs = [];                                                               // 每帧开头清空，本帧新出的放进来；特效部件排在后面，当帧取走

    // 剖开看屋里（界面的 H 键）：键是房子编号，值是看到第几层，0 是底层。这一层的墙只留半截，上面的楼层和屋顶都不画；从表里去掉就合上。没有房间布局的房子不管
    public readonly Dictionary<int, int> Peel = [];
    // 从多高往上不画（世界高度）；没剖开是正无穷。屋里站得比它高的人也别画
    public float CutY(int house) => Peel.Count > 0 && Peel.TryGetValue(house, out int f) && _s.Land.Houses[house].Rooms is { Hull: false } r ? _s.Land.Houses[house].By + r.Fl[Math.Clamp(f, 0, r.Fl.Length - 1)] + 1.35f : float.PositiveInfinity;

    readonly Skin _skin = new(); readonly Town _town = new(); Wrecks _wrecks; Field _field; Mills _mills; Rooms _rooms; Spans _spans; Scales _scales; Stage _s; Rand _rnd = new(77);

    public void Prepare(Stage s)
    {
        _s = s; var d = s.Land; var pk = Town.Open(s.Setup.MapFile); _town.Read(pk, d); var ramp = new Ramparts(_town, d); ramp.Build(); var homes = new Homes(_town, d); homes.Build(); _skin.Load(_town.Keys.Concat(ramp.Used).Concat(homes.Used).Concat(["rubble", "plank", "brick", "plaster", "dark", "clay", "stony"]).Concat(d.Bridges.Length > 0 ? ["pale", "ashlar"] : []));
        Parallel.Invoke(() => _town.Build(_skin, d), () => { _field = new Field(_skin, s); _field.Build(); }, () => { _spans = new Spans(_skin, d, s.Setup.MapFile); _spans.Build(); });
        var j = _town.Js; var L = new List<Smoke>(); void Pts(string k, bool camp) { if (!j.TryGetProperty(k, out var e) || e.ValueKind != JsonValueKind.Array) return; foreach (var q in e.EnumerateArray()) { var p = V3(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle()); p += Went(d, p.X, p.Z); if (camp || H2(p.X, p.Z, 3) < .62f) L.Add(new Smoke { P = p, Q = .7f + H2(p.Z, p.X, 5) * .6f, Camp = camp, On = true }); } } // 六成的烟囱生着火
        Pts("smoke", false); Pts("camp", true); Smokes = L.ToArray(); _mills = new Mills(j, _skin, d); _rooms = new Rooms(this); _wrecks = new Wrecks(this);
    }

    // 读图时房子挪了多少；不在房子上就看地面升了多少
    static Vector3 Went(LandData d, float x, float z) { foreach (var h in d.Houses) { var q = d.Moved.Length > h.I ? d.Moved[h.I] : default; if (MathF.Abs(h.X - q.X - x) < h.R && MathF.Abs(h.Z - q.Z - z) < h.R) return V3(q.X, q.Y, q.Z); } return V3(0, d.Rise(x, z), 0); }

    public void Load(Stage s)
    {
        _town.Show(_skin, s.Scenario); _scales = new Scales(_skin); _scales.Show(s.Scenario); _spans.Show(s.Scenario, _town.Mat); _town.LitShare(s.Land.Ww ? .05f : .34f); _field.Show(s.Scenario); _field.Smash = (p, w) => { Dust(p, 3.2f, 26); for (int i = 0; i < 90; i++) _wrecks.Crumb(p + V3(_rnd.S() * w, _rnd.F() * 1.2f, _rnd.S() * w), V3(_rnd.S() * 16, 2 + _rnd.F() * 9, _rnd.S() * 16), .06f + .26f * _rnd.F() * _rnd.F(), V3(.262f, .25f, .205f) * (.6f + .6f * _rnd.F()), 1); }; _mills.Show(s.Scenario); _wrecks.Load(s.Q); _skin.Weather(MapSnow(s.Land), 0, 0);
    }
    // 地图本身就有积雪的：地图指定色系优先，没指定时回到风格默认值
    static float MapSnow(LandData d)
    {
        var c = LandData.Common(System.IO.Path.Combine(Paths.Data, "land")); if (!c.TryGetProperty("PAL", out var P)) return 0;
        string gp = null;
        if (d.Desc.TryGetProperty("gp", out var g) && g.ValueKind == JsonValueKind.String) gp = g.GetString();
        else if (d.Desc.TryGetProperty("st", out var st) && c.TryGetProperty("STY", out var S) && S.TryGetProperty(st.GetString(), out var q) && q.TryGetProperty("gp", out g)) gp = g.GetString();
        return gp != null && P.TryGetProperty(gp, out var p) && p.TryGetProperty("sn", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : 0;
    }
    float _snow = -1;

    public void Frame(Stage s)
    {
        Puffs.Clear(); if (_snow < 0) _snow = MapSnow(s.Land); _skin.Weather(MathF.Max(_snow, s.Snow), s.Rain, s.Night);
        _town.Frame(s); _field.Frame(s); _mills.Frame(s); _wrecks.Frame(s); _rooms.Frame(s); _scales.Frame(s);
    }

    public void Unload(Stage s) { _wrecks?.Free(); _rooms?.Free(); _mills?.Free(); _field?.Free(); _spans?.Free(); _scales?.Free(); _town.Free(); _skin.Free(); }

    // 房子塌了、烧了：烟囱不冒烟，风车的翼没了
    void Stop(float x, float z, float r, bool mill) { for (int i = 0; i < Smokes.Length; i++) { ref var q = ref Smokes[i]; if (!q.Camp && MathF.Abs(q.P.X - x) < r && MathF.Abs(q.P.Z - z) < r) q.On = false; } if (mill) _mills.Stop(x, z, r); }

    public bool Idle => _wrecks.Idle && _rooms.Idle;                                                                  // 没有房子正在后台切。开发场景拍照前等它
    public string Kinds => string.Join(" ", _town.Recs.GroupBy(r => r.K).Select(g => $"{g.Key}×{g.Count()}"));
    public string Info => $"近 {_town.Tris0 / 1e6:F2} M 三角 远 {_town.Tris1 / 1e6:F2} M 顶点 {_town.Verts / 1e6:F2} M  {_wrecks.Info} 开着看得见屋里的 {_rooms.N}";

    // 只管画面的随机数，和模拟无关
    struct Rand(uint s) { uint _s = s; public float F() { _s = _s * 1664525u + 1013904223u; return (_s >> 8) * (1f / 16777216f); } public float S() => F() - .5f; }
}
