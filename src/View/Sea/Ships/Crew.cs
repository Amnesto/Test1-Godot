using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 甲板上的人。站位按船型排好（Posts.cs），人跟着画出来的那条船走；模型、动作、分档都用陆战士兵那一套。
// 谁在干什么都从快照里来：炮装到哪一步、桨划到哪、舵打没打、哪边有敌人、哪里着火、谁家的人跳过来了、船是不是要沉了
public sealed partial class SeaCrew : ISeaPart
{
    // 国家 → 水手兼炮手、士兵、军官。没有专门水兵的年代用同一国的士兵
    static readonly Dictionary<string, (string tar, string[] men, string off)> NK = Table(); static Dictionary<string, (string, string[], string)> Table()
    {
        var o = new Dictionary<string, (string, string[], string)>(); void A(string s) { foreach (var q in s.Split(';', StringSplitOptions.RemoveEmptyEntries)) { var a = q.Trim().Split(':'); var b = a[1].Split('|'); foreach (var n in a[0].Split(',')) o[n] = (b[0], b[1].Split(','), b.Length > 2 ? b[2] : null); } }
        A("eg:rw_egy|eg_arc,eg_spr,eg_shd;ht:rw_med|ht_arc,ht_spr;my:rw_med|my_war,my_swd;nv:rw_med|nv_arc,nv_spr;el:rw_lev|el_arc,el_spr;cu:rw_chn|cu_arc,cu_gdn,cu_jit;gw:rw_chn|gw_arc,gw_gou,gw_mao;qi:rw_chn|qi_arc,qi_gdn,qi_jit;ia:rw_lev|el_arc,el_spr;gp:rw_chn|qn_xb,qn_ji");
        A("gs:rw_med|gs_spa,gs_hop,gs_arc;gt:rw_med|gt_hop,gt_arc;gc:rw_chn|gc_dun,gc_ji,gc_xb;gv:rw_chn|gv_wu,gv_ji,gv_xb;gq:rw_chn|gq_jiang,gq_xb,gq_arc;gm:rw_lev|gm_swd,gm_spr,gm_arc");
        A("rc:rw_chn|rc_zi,rc_ji,rc_arc;rh:rw_chn|rh_dun,rh_ji,rh_xb");
        A("rw:rw_chn|rw_ji,rw_dao,rw_xb;rl:rw_chn|rl_bai,rl_ji,rl_xb;rd:rw_chn|rd_jie,rd_ji,rd_arc");
        A("eb:rw_med|eb_spr,eb_axe,eb_bow;hj:rw_chn|hj_dao,hj_pi,hj_xb;hk:rw_chn|hk_nag,hk_spr,hk_bow;lv:rw_med|lv_bill,lv_maa,lv_xb");
        A("pl:pl_art|pl_musk,pl_pike;tq:tq_art|tq_shot,tq_bow;tm:tm_art|tm_shot,tm_pike");
        A("sr:sm_jack|sr_line,sr_gren|sm_off;ss:sm_jack|ss_line,ss_gren|sm_off;no:no_art|no_jan,no_new;ni:ni_art|ni_line,ni_shot");
        A("gk:rw_med|gk_hop,gk_arc;mk:rw_med|mk_hyp,gk_arc,mk_agr;pe:rw_med|pe_arc,pe_imm;qn:rw_chn|qn_xb,qn_ji;ro:rw_med|ro_has,ro_pri,ro_vel,gk_arc;ca:rw_med|ca_lib,ca_jav;se:rw_med|se_arg,se_tho,se_arc;ri:rw_med|ri_leg,ri_arc,ri_aux;ga:rw_nor|ga_sw,ga_sp,ga_jav;de:rw_nor|de_fra,de_jav;ha:rw_chn|ha_xb,ha_dao,ha_ji");
        A("mf:rw_nor|mf_spear,mf_bow;um:rw_lev|um_sword,um_bow;vk:rw_nor|vk_shield,vk_axe,vk_bow;ag:rw_nor|ag_fyrd,ag_husc,ag_bow;nm:rw_nor|nm_spear,nm_bow,nm_xbow;tg:rw_chn|tg_tiao,tg_bow,tg_spear;cr:rw_nor|cr_xbow,cr_spear;ay:rw_lev|ay_bow,ay_spear;mo:rw_chn|mo_xb,mo_inf;sg:rw_chn|sg_xbow,sg_dao,sg_spear;en:rw_nor|en_long,en_bill;fq:rw_nor|fq_xbow,fq_maa;ot:rw_lev|ot_jan,ot_azb;mg:rw_chn|mg_bow,mg_dao,mg_gun");
        A("es:es_art|es_arq,es_sword;fv:fv_art|fv_arq,fv_halb;az:az_war|az_bow,az_eag,az_jag;pt:pt_art|pt_esp,pt_rod;te:te_art|te_shot,te_bow,te_bill;jn:jn_noda|jn_tepp,jn_yumi,jn_sam;mi:mi_art|mi_shot,mi_teng,mi_spear;ic:ic_axe|ic_sling,ic_bow,ic_mace;sw:sw_art|sw_musk;hr:hr_art|hr_musk;sp:sp_art|sp_musk,sp_arq;fb:fb_art|fb_musk;ec:ec_art|ec_musk;nd:nd_art|nd_musk");
        A("px:sm_jack|px_line|sm_off;au:sm_jack|au_line|sm_off;fk:sm_jack|fk_line|sm_off;ge:sm_jack|ge_line|sm_off;pr:sm_jack|pr_line|sm_off;gb:sm_jack|sm_mar|sm_off;fr:sm_jack|sm_fus|sm_off;ep:sm_jack|sm_sp|sm_off;ao:sm_jack|ao_line|sm_off;ru:sm_jack|ru_line|sm_off;am:sm_jack|am_mar|sm_off;us:sm_jack|us_inf|sm_off;cs:sm_jack|cs_inf|sm_off;pk:sm_jack|pk_line|sm_off;fi:sm_jack|fi_line|sm_off;ah:sm_jack|ah_line|sm_off;bc:sm_jack|bc_line|sm_off;rs:sm_jack|rs_line|sm_off;qb:qb_art|qb_niao,qb_teng;bk:bk_art|bk_tepp,bk_sam");
        A("bx,bw:sm_jack|bx_nav|sm_off;qg:qg_art|qg_mao;jp:sm_jack|jp_inf|sm_off;fz:sm_jack|fz_mar|sm_off;gz:sm_jack|gz_sea|sm_off;uz:sm_jack|uz_inf|sm_off");
        // 两次世界大战、冷战和现代分开取甲板勤务服。军官在同一时期共用模型。
        void Navy(string officer, params string[] groups)
        {
            foreach (var group in groups)
            {
                var nations = group.Split(',');
                string rating = nations[0] + "_tar";
                foreach (var nation in nations) o[nation] = (rating, [rating], officer);
            }
        }
        Navy("ww_noff", "wb", "wi", "wr", "wa", "wd", "wf", "wu", "xb", "xd", "xf", "xu", "xi", "xr", "xj", "xc");
        Navy("va_noff", "va,za", "vb,zb", "vf,zf", "vr,zr", "vc,zc", "vn", "zi");
        Navy("ua_noff", "ua,ya", "ub,yb", "uf", "ur,yr", "uc,yc", "uq", "yk", "yp");
        return o;
    }
    static (string tar, string[] men, string off) Of(string nat) => NK.TryGetValue(nat, out var q) ? q : NK["gb"];
    internal static bool OldLine(ShipType t) => !t.Raw.TryGetProperty("fam", out _);

    struct Man { public Post P; public short Kind; public float S, X, Y, Z, A, F, T0, Fade, Die, GoAt, Ph; public short Clip; public int F0, Prev; public byte St; public bool Alt, On, Shoot, Melee, Rl; public Vector3 R; public float Cl; } // St 0 在岗 1 倒下 2 往船边跑 3 跳下去 4 没了
    sealed class Deck { public Man[] M; public string Tar; public string[] Men; public float Side, SideT, Mus = -99, Cheer = -99, ShockT = -99, Duck, Alive = 1, Gone = -1, Gone0 = 1, Last = -99; public int N0, Live; public Vector3 Shock; public bool Ww, Paddle; public float Fold; }
    readonly List<string> _names = []; readonly List<KindView> _kv = []; readonly List<KindView> _alt = []; readonly List<Task<KindAsset>> _wait2 = []; readonly List<Task<KindAsset>> _wait = []; Troops _t; Deck[] _d; SeaFleetView _ships; float _last = -1, _rf, _r0, _r1, _r2, _l0, _l1, _l2, _h0, _h1, _k; DirectionalLight3D _sun; Vector3 _eye, _fwd; public int Drawn; float _scale = 1; int _me; readonly List<Cross> _cross = []; SeaStage _s;
    struct Cross { public int A, B, N; public float T0; public short Kind; public Vector3 Pa, Pb; }

    short Kind(string k) { if (k == null) return -1; int i = _names.IndexOf(k); if (i >= 0) return (short)i; if (!Assets.Has(k)) return -1; _names.Add(k); return (short)(_names.Count - 1); }
    public void Prepare(SeaStage s)
    {
        foreach (var q in s.Ships) { var (t, m, o) = Of(s.Setup.Fleets[q.Fac].Nation); if (OldLine(q.T)) { Kind("sm_tar"); Kind("sm_jack"); Kind("sm_off"); } Kind(t); foreach (var k in m) Kind(k); Kind(o); } foreach (var k in _names) _wait.Add(Assets.Kind(k)); try { Task.WaitAll([.. _wait]); for (int i = 0; i < _names.Count; i++) _wait2.Add(_wait[i].Result.Anim.Name != "wwi" && Assets.Anims.ContainsKey("wwi") ? Assets.Kind(_names[i] + "@wwi") : null); Task.WaitAll([.. _wait2.Where(q => q != null)]); } catch (Exception e) { GD.PrintErr("船员模型没读进来：" + e.GetBaseException().Message); }
    }
    // 手里拉的绳子、搭在敌船上的钩绳：一根一米长的细棱柱，按两头拉长
    Row16<ShipInst> _rope; Rid _ropeMesh, _ropeMat;
    void RopeLoad(SeaStage s) { var P = new Vector3[8]; var N = new Vector3[8]; var C = new Color[8]; var I = new List<int>(); for (int i = 0; i < 4; i++) { var (sn, cs) = MathF.SinCos(i * MathF.PI / 2); for (int e = 0; e < 2; e++) { P[i * 2 + e] = new(cs, sn, e); N[i * 2 + e] = new(cs, sn, 0); C[i * 2 + e] = new(.27f, .21f, .13f, .95f); } int a = i * 2, b = (i + 1) % 4 * 2; I.AddRange([a, a + 1, b, b, a + 1, b + 1]); } _ropeMesh = FxMesh.Make(P, [.. I], null, N, C); _ropeMat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_ropeMat, Assets.Gd("sea_ship_wreck").GetRid()); _rope = new Row16<ShipInst>(_ropeMesh, _ropeMat, s.Scenario, 64, new Aabb(-90000, -4000, -90000, 180000, 8000, 180000)); }
    public int Ropes => _rope?.N ?? 0; public Vector3 RopeAt(int k) { ref var q = ref _rope.D[k < 0 ? Math.Max(0, _rope.N + k) : k % _rope.N]; return new(q.A.W + q.A.Z * .5f, q.B.W + q.B.Z * .5f, q.C.W + q.C.Z * .5f); } // 看图用：第几根绳子的中间在哪
    void Rope(Vector3 a, Vector3 b, float r, float dark = 0) { var z = b - a; if (z.LengthSquared() < .01f) return; var x = z.Cross(Vector3.Up); x = x.LengthSquared() < 1e-4f ? Vector3.Right : x.Normalized(); var y = x.Cross(z).Normalized(); _rope.Add() = new ShipInst(new Transform3D(new Basis(x * r, y * r, z), a), new(.4f, dark, 0, 0)); }
    // 离得最近、还立着、在同一层甲板上的桅；没有就不拉绳
    static int MastBy(SeaStage s, int i, ShipKind k, Vector3 p) { int o = -1; float b = 9; for (int m = 0; m < k.Masts.Length && m < s.Ships[i].H.Masts.Length; m++) { ref var e = ref k.Masts[m]; if (s.B.Masts[s.B.MastAt[i] + m].Down == 2 || MathF.Abs(e.Dk - p.Y) > 1.6f) continue; float q = MathF.Abs(e.X - p.X) + MathF.Abs(e.Z - p.Z); if (q > 1.3f && q < b) { b = q; o = m; } } return o; }
    // 两条船靠在一起：船舷到船舷搭着几根钩绳
    // 触发水雷漂在水里全靠一根钢丝雷索拴着海底的雷锚，钢丝发黑，不是麻绳的颜色；沉底的那种没有。只有镜头在水下才看得见，在水面上不画
    void Moorings(SeaStage s)
    {
        if (_eye.Y > s.WaterY(_eye.X, _eye.Z)) return; int me = 1 << s.TeamOf(s.Me); for (int i = 0; i < s.B.Mines.N; i++) { ref var q = ref s.B.Mines[i]; if (q.Dead || s.Db.Mines[q.Def].Fuze != 1 || !s.SeeAll && !s.Mate(q.Fac) && (q.Seen & me) == 0) continue; var p = SeaStage.G(q.P); if (p.DistanceTo(_eye) > 160) continue; float bed = -s.Map.Depth(p.X, p.Z); if (p.Y - bed > 2) Rope(p - new Vector3(0, .4f, 0), new Vector3(p.X, bed, p.Z), .016f, .7f); }
    }
    void Grapnels(SeaStage s)
    {
        for (int k = 0; k < s.B.LinkN; k++)
        {
            ref var l = ref s.B.Links[k]; if (l.Dead || l.Corvus || !_ships[l.A].Draw || !_ships[l.B].Draw || _ships[l.A].Dist > 600) continue; var (ha, hb) = (s.Ships[l.A].H, s.Ships[l.B].H); int n = Math.Clamp((int)(MathF.Min(ha.L, hb.L) / 9), 2, 5); for (int j = 0; j < n; j++) { float u = (j - (n - 1) * .5f) * MathF.Min(ha.L, hb.L) * .13f; var a = Rail(s, l.A, ha, l.Pa, u); var q = s.At[l.B].AffineInverse() * a; var b = RailAt(s, l.B, hb, l.Pb.X, q.Z); if (a.DistanceTo(b) is > .3f and < 14) Rope(a, b, .022f); }
        }
        Vector3 Rail(SeaStage s, int i, HullDef h, in System.Numerics.Vector3 p, float u) => RailAt(s, i, h, p.X, p.Z + u);
    }
    static Vector3 RailAt(SeaStage s, int i, HullDef h, float x, float z) { z = Math.Clamp(z, -h.L * .42f, h.L * .42f); float y = h.DeckY(z); return s.At[i] * new Vector3((x >= 0 ? 1 : -1) * h.ShapeAt(z, y), y + .8f, z); }
    public void Load(SeaStage s) { RopeLoad(s); _s = s; _t = new Troops(s.Scenario); foreach (var w in _wait) _kv.Add(w.IsCompletedSuccessfully ? _t.Add(w.Result) : null); for (int i = 0; i < _kv.Count; i++) _alt.Add(i < _wait2.Count && _wait2[i] is { IsCompletedSuccessfully: true } w ? _t.Add(w.Result) : null); _d = new Deck[s.Ships.Length]; _ships = s.Part<SeaFleetView>(); }
    // 自检用：看不见的船上有没有画出人来；人离自己的船有没有跑到船外面去（跳海的不算）
    public (int leak, int off, int men) Test(SeaStage s) { int a = 0, o = 0, n = 0; for (int i = 0; i < _d.Length; i++) { if (_d[i] is not { } d || d.Last != s.T) continue; if (!s.Seen[i]) a++; var h = s.Ships[i].H; foreach (var m in d.M) { if (!m.On || m.St >= 3) continue; n++; float x = m.St == 2 ? m.X : m.P.P.X, z = m.St == 2 ? m.Z : m.P.P.Z; if (!(MathF.Abs(x) < MathF.Max(h.B * .5f + 3.2f, h.Hi.X + .5f)) || !(MathF.Abs(z) < h.L * .62f)) o++; } } return (a, o, n); }
    // 看人用：第 i 条船第 j 个站位上的人这会儿在哪（船坐标），还没派人就是 null
    public string Seen(int i) { if ((uint)i >= (uint)_d.Length || _d[i] is not { } d) return "没有人"; Span<int> n = stackalloc int[5]; foreach (ref readonly var m in d.M.AsSpan()) n[Math.Min((int)m.St, 4)]++; return $"在岗 {n[0]} 倒下 {n[1]} 往船边跑 {n[2]} 正跳 {n[3]} 走了 {n[4]}"; }
    public Vector3? Spot(int i, int j) => (uint)i < (uint)_d.Length && _d[i] is { } d && j < d.M.Length && d.M[j].On ? new Vector3(d.M[j].X, d.M[j].Y, d.M[j].Z) : null;
    public void Unload(SeaStage s) { _t?.Free(); _rope?.Free(); if (_ropeMesh.IsValid) RenderingServer.FreeRid(_ropeMesh); if (_ropeMat.IsValid) RenderingServer.FreeRid(_ropeMat); }

    static float H1(float n) { float x = MathF.Sin(n * 127.1f + 3.7f) * 43758.547f; return x - MathF.Floor(x); }
    static float Fr(float x) => x - MathF.Floor(x);

    // 第一次走近时才给这条船派人
    Deck Man1(SeaStage s, int i)
    {
        var ship = s.Ships[i]; var ps = _ships[i].K?.Posts; if (ps == null) return null; var d = new Deck { Ww = false }; bool old = OldLine(ship.T); string nat = s.Setup.Fleets[ship.Fac].Nation; var (tar, men, off) = Of(nat); d.Tar = tar; d.Men = men; d.Ww = tar.EndsWith("_tar") && tar != "sm_tar"; d.Paddle = ship.T.Fam is Fam.Canoe or Fam.Reed; string mar = men[0]; int shoot = 0; d.M = new Man[ps.Length];
        for (int j = 0; j < ps.Length; j++)
        {
            ref var p = ref ps[j]; string k = p.K switch { Job.Gun => old ? "sm_tar" : tar, Job.Officer => old ? "sm_off" : off ?? men[^1], Job.Marine => d.Ww ? tar : men[old ? 0 : shoot++ % men.Length], Job.Helm or Job.Hand => old ? "sm_jack" : tar, _ => tar }; int ki = Kind(k); if (ki < 0 || ki >= _kv.Count || _kv[ki] == null) ki = Kind(tar); ref var m = ref d.M[j]; m = new Man { P = p, Kind = (short)ki, S = Fr(i * .618f + p.R * 7.1f + j * .137f), X = p.P.X, Y = p.P.Y, Z = p.P.Z, A = p.A, Die = -99, Clip = -1, Prev = -1, T0 = -99 };
            bool pj = GameDb.Get.Kind.TryGetValue(k, out var gk) && gk.Range > 15; m.Melee = !pj && !(old || k.Contains("line") || k.EndsWith("mar") || k.EndsWith("fus")); m.Shoot = p.K == Job.Marine && !d.Ww && !m.Melee;
        }
        d.N0 = d.M.Length; d.Live = d.N0; return d;
    }

    // 灯和分档距离
    void Scale(SeaStage s)
    {
        var q = s.Q; float vh = s.Cam.GetViewport().GetVisibleRect().Size.Y; _k = s.Fovk * Math.Clamp(vh / 1000, .75f, 1.7f); float b = _k * _scale; _l0 = q.Lod0 * .62f * b; _l1 = q.Lod1 * .40f * b; _l2 = q.Lod2 * .62f * b; _h0 = q.Hero * s.Fovk * MathF.Sqrt(_scale); _h1 = _h0 * .42f; if (_sun != null && !(GodotObject.IsInstanceValid(_sun) && !_sun.IsQueuedForDeletion())) _sun = null; _sun ??= s.Root.FindChildren("*", "DirectionalLight3D", true, false).LastOrDefault(l => !l.IsQueuedForDeletion()) as DirectionalLight3D; // 换场面、换画质时旧的那盏灯可能还没拆完，别抓错
        if (_sun != null) { _rf = MathF.Min(_sun.DirectionalShadowMaxDistance, 420); float m = _sun.DirectionalShadowMaxDistance; _r0 = _sun.DirectionalShadowSplit1 * m; _r1 = _sun.DirectionalShadowSplit2 * m; _r2 = _sun.DirectionalShadowSplit3 * m; } else { _rf = q.ShadowFar; _r0 = _rf * .05f; _r1 = _rf * .15f; _r2 = _rf * .42f; }
        float wet = MathF.Max(s.Rain, 0); foreach (var v in _t.All) foreach (var m in new[] { v.A.MatNear, v.A.MatMid, v.A.MatFar }) { RenderingServer.MaterialSetParam(m, "wet", wet); RenderingServer.MaterialSetParam(m, "snow", s.Snow); }
    }
    int _tickP;
    public void Frame(SeaStage s)
    {
        float dt = _last < 0 ? 0 : Math.Clamp(s.T - _last, 0, .5f); _last = s.T; _t.Begin(); _rope.N = 0; _eye = s.Eye; _fwd = -s.Cam.GlobalBasis.Z; Drawn = 0; _me = 1 << s.TeamOf(s.Me); if (_tickP++ % 30 == 0 || _k == 0) Scale(s); if (_ships == null) { _t.Flush(); return; }
        foreach (var e in s.Events) Hear(s, e); float far = s.Q.Level switch { 0 => 420, 1 => 820, 2 => 1500, _ => 2400 } * MathF.Max(.6f, MathF.Min(1.6f, s.Q.Far)) * s.Fovk;
        for (int i = 0; i < s.B.Shots.N; i++) { ref var q = ref s.B.Shots[i]; if (q.Arm is Weap.Arrow or Weap.Small && (uint)q.Ship < (uint)_d.Length && _d[q.Ship] is { } o) o.Mus = s.T; }
        for (int i = 0; i < _d.Length; i++)
        {
            var v = _ships[i]; if (!v.Draw || v.K == null || v.Dist > far + s.Ships[i].H.L * .5f) continue; ref var b = ref s.B.S[i]; if (b.S is SState.Sunk or SState.Fled || b.Depth > 1.5f || v.BrokeAt >= 0 && (!v.K.Wood || v.CutN == 0)) continue; float up = v.At.Basis.Y.Y; if (up < .45f || b.Sink > .6f) continue; var d = _d[i] ??= Man1(s, i); if (d == null) continue; Work(s, i, v, d, ref b, dt);
        }
        Crossing(s); Grapnels(s); Moorings(s); Afloat(s); _rope.Flush(); long t = _t.Count().tris; float cap = s.Q.Level switch { 0 => 1.2e6f, 1 => 2.4e6f, 2 => 4e6f, _ => 11e6f }, want = Math.Clamp(MathF.Sqrt(cap / MathF.Max(t, 1)) * _scale, .35f, 1); if (want < _scale - .02f || want > _scale + .04f) { _scale += (want - _scale) * MathF.Min(1, s.Dt * 3); _tickP = 0; } _t.Flush();
    }
    void Hear(SeaStage s, in Ev e)
    {
        Deck D(int i) => (uint)i < (uint)_d.Length ? _d[i] : null; switch (e.T)
        {
            case EvT.ShipHole or EvT.HullHit when D(e.A) is { } d: if (s.T - d.ShockT > .4f || e.F > 200) { d.Shock = SeaStage.G(e.P); d.ShockT = s.T; d.Duck = MathF.Min(9, 2.5f + e.G * .4f + e.F * .008f); } break;
            case EvT.Taken when D(e.A) is { } d: d.Cheer = s.T; break;
            case EvT.Sunk or EvT.Strike when (uint)e.A < (uint)_d.Length: for (int i = 0; i < _d.Length; i++) if (_d[i] is { } q && i != e.A && s.TeamOf(s.B.S[i].Own) != s.TeamOf(s.Ships[e.A].Fac) && s.At[i].Origin.DistanceTo(s.At[e.A].Origin) < 900) q.Cheer = s.T + H1(i) * 2; break;
            case EvT.BoardGo when (uint)e.A < (uint)_d.Length && (uint)e.B < (uint)_d.Length && s.Show(e): { var (pa, pb) = Hook(s, e.A, e.B); if (_cross.Count < 40) _cross.Add(new Cross { A = e.A, B = e.B, N = Math.Clamp((int)(e.F * .5f), 2, 12), T0 = s.T, Kind = Kind(Of(s.Setup.Fleets[s.Ships[e.A].Fac].Nation).men[0]), Pa = pa, Pb = pb }); break; }
        }
    }
    // 两条船钩在哪：各自的船坐标，站在甲板边上
    (Vector3, Vector3) Hook(SeaStage s, int a, int b)
    {
        Vector3 pa = default, pb = default; for (int k = 0; k < s.B.LinkN; k++) { ref var l = ref s.B.Links[k]; if (l.A == a && l.B == b) { pa = SeaStage.G(l.Pa); pb = SeaStage.G(l.Pb); break; } if (l.A == b && l.B == a) { pa = SeaStage.G(l.Pb); pb = SeaStage.G(l.Pa); break; } }
        Vector3 On(int i, Vector3 p, int o) { var h = s.Ships[i].H; if (p == default) { var q = s.At[i].AffineInverse() * s.At[o].Origin; p = new(MathF.CopySign(h.B * .45f, q.X), 0, Math.Clamp(q.Z, -h.L * .35f, h.L * .35f)); } float y = h.DeckY(p.Z), w = MathF.Max(.5f, h.ShapeAt(p.Z, y - .3f) - .5f); return new(MathF.CopySign(w, p.X), y, p.Z); }
        return (On(a, pa, b), On(b, pb, a));
    }

    // 一条船上的人各干各的
    void Work(SeaStage s, int i, SeaFleetView.Vis v, Deck d, ref ShipSnap b, float dt)
    {
        var ship = s.Ships[i]; var h = ship.H; float now = s.T; var at = v.At; bool fresh = now - d.Last > 1.5f; d.Last = now; int f0 = Math.Max(1, ship.T.Crew);
        // 人少了几成：最近挨打的地方先倒人；刚走近的按现在的数直接少掉
        float alive = Math.Clamp(b.Men / (float)f0 * 1.02f, 0, 1); int want = (int)MathF.Ceiling(alive * d.N0); bool aban = b.S is SState.Sinking or SState.Scuttled || b.Sink > .1f || at.Basis.Y.Y < .80f; if (aban && d.Gone < 0) { d.Gone = now; d.Gone0 = MathF.Max(.01f, alive); } else if (!aban) d.Gone = -1; if (d.Gone == now) { Muster(v.K.Rail, h, d, at); if (fresh) d.Gone = now - 12; } float stay = d.Gone < 0 ? 1 : fresh ? alive : alive / d.Gone0;                                      // 弃船以后人少了是跳下去的，不是倒在甲板上的：账上走了几成，画面就跳几成
        int kill = d.Live - want; if (kill > 0 && d.Gone >= 0) { d.Live = want; if (fresh) { d.Gone0 = 1; for (int j = 0; j < d.M.Length; j++) if (d.M[j].St == 0 && 1 - d.M[j].S > alive) d.M[j].St = 4; } } else if (kill > 0) Kill(d, Math.Min(kill, fresh ? 9999 : 3), fresh, now); if (b.S is SState.Struck) d.Cheer = -99;
        // 敌人在哪一舷
        int foe = b.Tgt >= 0 && b.Tgt < _d.Length && s.Seen[b.Tgt] ? b.Tgt : -1; float fd = 1e9f, fa = 0; if (foe >= 0) { var q = s.At[foe].Origin - at.Origin; fd = q.Length(); var l = at.Basis.Inverse() * q; fa = MathF.Atan2(l.X, l.Z); float side = l.X >= 0 ? 1 : -1; if (MathF.Abs(MathF.Sin(fa)) > .3f && fd < 1600 && side != d.Side) { d.SideT += d.Side == 0 ? 99 : dt; if (d.SideT > 5) { d.Side = side; d.SideT = 0; } } else d.SideT = 0; } if (d.Side == 0) d.Side = 1;
        bool struck = b.S is SState.Struck, near = fd < 260, mus = now - d.Mus < 5, cheer = now - d.Cheer is >= 0 and < 7 && !struck, fight = b.FoeDeck > 0 && !struck, live = !struck; float roll = now - d.ShockT; Vector3 hook = default; int hs = 0; for (int k = 0; k < s.B.LinkN; k++) { ref var l = ref s.B.Links[k]; if (l.Dead || l.A != i && l.B != i) continue; var p = SeaStage.G(l.A == i ? l.Pa : l.Pb); hook = p; hs = p.X >= 0 ? 1 : -1; } if (fight && hs == 0) { hook = new(d.Side * h.B * .4f, 0, 0); hs = (int)d.Side; }
        // 着火的舱上面
        int fire = -1; float hot = .06f; for (int c = 0; c < ship.CN; c++) { float q = s.B.C[ship.CO + c].Fire; if (q > hot) { hot = q; fire = c; } } Vector3 fp = default; if (fire >= 0) { ref readonly var c = ref h.Comps[fire]; fp = new((c.X0 + c.X1) * .5f, (c.Y0 + c.Y1) * .5f, (c.Z0 + c.Z1) * .5f); }
        // 人站直的方向：船歪的时候身子往回找平
        var Y = at.Basis.Y.Lerp(Vector3.Up, .55f).Normalized(); var Zf = at.Basis.Z; Zf = (Zf - Y * Zf.Dot(Y)).Normalized(); var B0 = new Basis(Y.Cross(Zf), Y, Zf); bool big = v.Dist < h.L * 1.6f; int fighters = 0; var oar = v.Oar / MathF.Tau;
        Span<SeaFleetView.Bit> pieces = stackalloc SeaFleetView.Bit[4];
        int splits = v.CutN > 0 ? _ships.PiecesOf(s, v, i, ref b, pieces) : 0;
        for (int j = 0; j < d.M.Length; j++)
        {
            ref var m = ref d.M[j]; if (m.St >= 4) continue; ref var p = ref m.P; var kv = _kv[m.Kind]; if (kv == null) continue; var An = kv.A.Anim; float x = p.P.X, y = p.P.Y, z = p.P.Z, a = p.A, f = -1, sp = 1; int n = Q.gidle; bool walk = false, fol = false; Vector3 pin = default; bool pull = false;
            if (p.On >= 0 && m.St == 0 && s.B.Parts[s.B.PartAt[i] + p.On].Down == 2) { d.Live--; if (fresh) { m.St = 4; continue; } m.St = 1; m.Die = now; } // 镜头刚到、那座台子早塌了的，人早没了，不要现掉下来
            if (splits > 0)
            {
                // 木船折断后，甲板幸存者跟着各自的船段漂。断口、塌落的平台和桨座上不再站人。
                if (m.St == 1 || p.K == Job.Row) continue;
                int piece = 0;
                while (piece + 1 < splits && m.Z > pieces[piece].Hi) piece++;
                ref readonly var bit = ref pieces[piece];
                if (bit.T.Basis.Y.Y < .65f || m.Z < bit.Lo + 1 || m.Z > bit.Hi - 1) continue;
                if (m.Rl && (m.R.Z < bit.Lo + 1 || m.R.Z > bit.Hi - 1)) m.Rl = false;
                if (m.St >= 2 || d.Gone >= 0 && now - d.Gone > 4 + m.S * 6 && 1 - m.S > stay)
                {
                    if (!Leap(s, h, ref m, An, bit.T, now, dt, out x, out y, out z, out a, out n, out f)) continue;
                }
                else { x = m.X; y = m.Y; z = m.Z; a = m.A; n = Rest(d.Ww, m.S, now, out f); }
                var feet = bit.T * new Vector3(x, y, z);
                if (m.St < 3 && (feet.Y < s.WaterY(feet.X, feet.Z) || !SeaFleetView.WoodAt(v, x, y, z, .25f))) continue;
                m.On = true;
                Put(ref m, kv, new Transform3D(bit.T.Basis * new Basis(Vector3.Up, a), feet), n, f, 1, now, false);
                continue;
            }
            if (m.St == 1) { if (now - m.Die > 45) { m.St = 4; continue; } Fallen(ref m, An, now, out n, out f); x = m.X; y = m.Y; z = m.Z; a = m.A; if (p.On >= 0 && s.B.Parts[s.B.PartAt[i] + p.On].Down == 2) { float g = MathF.Min(now - m.Die, 1.1f); y = MathF.Max(h.DeckY(z), y - 4.9f * g * g); } goto Draw; }
            // 弃船：往船边跑，翻过舷墙跳下去
            if (d.Gone >= 0 && (now - d.Gone > 4 + m.S * 6 && 1 - m.S > stay || now - d.Gone > 400) || m.St >= 2) { if (Leap(s, h, ref m, An, at, now, dt, out x, out y, out z, out a, out n, out f)) goto Draw; continue; }
            bool rail = d.Gone >= 0 && m.Rl && now - d.Gone > 1.5f + m.S * 7; if (rail && !fresh && m.On && Climb(ref m, An, dt, out n, out f)) { x = m.X; y = m.Y; z = m.Z; a = m.A; goto Draw; }
            if (rail) { x = m.R.X; y = m.R.Y; z = m.R.Z; a = MathF.CopySign(MathF.PI / 2, x) + (m.S - .5f) * 1.3f; n = Rest(d.Ww, m.S, now, out f); fol = true; goto Move; } // 听到弃船：到舷边等着，轮到了再下水
            if (roll is >= 0 and < 1.5f && MathF.Abs(m.X - d.Shock.X) + MathF.Abs(m.Z - d.Shock.Z) < d.Duck + 2 * m.S) { n = An.Has(Q.gcover) && p.K != Job.Marine ? Q.gcover : Q.duck; f = Math.Clamp((roll - m.S * .2f) / 1.5f, 0, 1); x = m.X; z = m.Z; y = m.Y; a = m.A; goto Draw; }
            switch (p.K)
            {
                case Job.Gun: GunMan(s, ship, d, ref m, struck, now, out x, out y, out z, out a, out n, out f); fol = true; if (n == Qs.ghaul) { ref readonly var gm = ref h.Mounts[d.Side < 0 && p.I2 >= 0 ? p.I2 : p.I]; pull = true; pin = new(gm.P.X, y + .8f, gm.P.Z + (z > gm.P.Z ? .6f : -.6f)); } break;
                case Job.Mount: Mounted(s, ship, d, ref m, struck, now, An, out x, out y, out z, out a, out n, out f); fol = true; break;
                case Job.Row:
                    {
                        bool left = p.P.X >= 0; float go = MathF.Abs(left ? b.OarL : b.OarR), brk = left ? v.BrkL : v.BrkR; bool sit = MathF.Abs(a) > 1.6f; bool on = go > .03f && live && H1(p.I * 3.1f) > brk && (left ? v.InL : v.InR) < .1f; n = d.Paddle ? left ? Qs.gpadL : Qs.gpadR : sit ? Qs.grow : on ? Qs.ghaul : Q.gidle; if (!An.Has(n)) n = An.Has(Qs.grow) ? Qs.grow : Q.gidle; float ph = p.I < h.OarP.Length ? h.OarP[p.I].Phase : 0; if (n != Q.gidle) f = on ? Fr(oar + ph + (n == Qs.grow ? .05f : n == Qs.ghaul ? -.20f : 0) + m.S * .012f) : Fr(.92f + m.S * .05f); break;
                    }
                case Job.Aa:
                    {
                        // 高炮：有飞机或者正在打的时候忙，平时守着炮歇着
                        bool on = now - d.Mus < 0 || Busy(s, ship, p.P, now); bool g = m.S < .4f; if (on) { n = g ? Q.mgSF : m.S < .7f ? Q.gsh : Q.gbr; if (!g) f = Fr(now / 2.6f + m.S * 5); a += .2f * MathF.Sin(m.S * 40); } else { n = Rest(m.S, now, out f); a += (m.S - .5f) * 2.4f; } break;
                    }
                case Job.Helm: { bool turn = MathF.Abs(b.Turn) > .003f && live; if (OldLine(ship.T) && MathF.Abs(x) > .6f) a = -MathF.Sign(x) * 1.25f; if (An.Has(Qs.ghaul)) { n = Qs.ghaul; if (!turn) f = .22f + .05f * MathF.Sin(now * (.4f + .3f * m.S) + m.S * 20); } else n = An.Has(Q.gbrW) ? Q.gbrW : Q.gidle; sp = turn ? .8f : 1; if (!An.Has(n)) n = Q.gidle; break; }
                case Job.Officer:
                    if (p.Pace && live && !near && !fight) { const float T0 = 26, Tw = 6.4f; float e = (now + m.S * 52) % (T0 * 2), c = e % T0, g = Math.Clamp(c / Tw, 0, 1); int back = e >= T0 ? 1 : 0; float q = g - .05f * MathF.Sin(MathF.Tau * g); z = p.P.Z + ((back == 1 ? 1 - q : q) - .5f) * 7; a = back == 1 ? MathF.PI : 0; if (c < Tw) { n = Q.fwk; walk = true; } else { n = Rest(d.Ww, m.S, now, out f); a += (back == 1 ? -1 : 1) * 1.3f; } }
                    else { n = d.Ww && live && m.S < .5f ? Q.bino : Rest(d.Ww, m.S, now, out f); if (foe >= 0 && fd < 20000) a = fa; } break;
                case Job.Hand:
                    if (fire >= 0 && live && m.S < .45f && MathF.Abs(p.P.Z - fp.Z) < h.L * .4f) { float an = m.S * 14 + j; x = Math.Clamp(fp.X + MathF.Sin(an) * 2.2f, -h.B * .4f, h.B * .4f); z = fp.Z + (p.P.Z > fp.Z ? 1 : -1) * ((h.Comps[fire].Z1 - h.Comps[fire].Z0) * .3f + 1.2f + m.S * 5); y = On(h, x, z, p.P.Y); a = MathF.Atan2(fp.X - x, fp.Z - z); n = d.Ww ? m.S < .2f ? Q.gpush : Q.gsh : Q.gload; if (n == Q.gsh || n == Q.gload) f = Fr(now / 3.1f + m.S * 9); fol = true; if (!An.Has(n)) n = Q.gheave; } // 救火：老船递水桶，铁船架水龙
                    else if (fight && m.S < .7f) { Brawl(s, h, d, ref m, An, hook, hs, fighters++, now, false, out x, out y, out z, out a, out n, out f); fol = true; }
                    else { bool brace = MathF.Abs(b.Brace - d.Fold) > .02f, work = live && !near && ship.H.Sails.Length > 0 && (brace || m.S < .8f && Fr(now * .031f + m.S * 3) < .3f); if (p.Pace && live && !near && Fr(now * .02f + m.S * 7) < .5f) { float e = Fr(now * .02f + m.S * 7) * 2, q = e < .5f ? e * 2 : 2 - e * 2; z += (q - .5f) * 6; a = e < .5f ? 0 : MathF.PI; n = Q.fwk; walk = true; } else if (cheer && m.S > .3f) n = Q.cheer; else if (work && An.Has(Qs.ghaul) && MastBy(s, i, v.K, p.P) is >= 0 and var mb) { ref var e = ref v.K.Masts[mb]; pull = true; n = Qs.ghaul; pin = new(e.X + (x > e.X ? .5f : -.5f), y + .95f, e.Z + (z > e.Z ? .2f : -.2f)); a = MathF.Atan2(pin.X - x, pin.Z - z); f = Fr(now * .43f + m.S); } else { n = Rest(d.Ww, m.S, now, out f); if (near) a = fa; } } break;
                case Job.Marine:
                    {
                        if (p.Rail && !d.Ww) { x = MathF.Abs(p.P.X) * (OldLine(ship.T) ? d.Side : MathF.Sign(p.P.X)); a = x > 0 ? MathF.PI / 2 : -MathF.PI / 2; } bool face = foe >= 0 && fd < 900 && (!p.Rail || MathF.Sin(fa) * x > 0); if (face && (near || mus)) a = fa;
                        if (fight) { Brawl(s, h, d, ref m, An, hook, hs, fighters++, now, false, out x, out y, out z, out a, out n, out f); fol = true; } else if (d.Ww) n = Rest(true, m.S, now, out f); else if (cheer) n = m.S < .5f ? Q.cheer2 : Q.cheer; else if (struck) n = Q.order; else if (mus && m.Shoot && face) Shoot(An, m.S, now, out n, out f); else if (near) n = m.Melee && m.S > .85f ? Q.cheer2 : Q.ready; else n = m.S < .55f ? Q.order : Q.idle; if (OldLine(ship.T)) fol = true; break;
                    }
            }
            // 站位挪远了就走过去，不瞬移；转身也有个过程
        Move: bool haste = near || fight || rail && m.S > .35f;
            if (fresh || !m.On) { m.X = x; m.Z = z; m.Y = y; m.A = a; } else if (fol)
            {
                float dx = x - m.X, dz = z - m.Z, L = MathF.Sqrt(dx * dx + dz * dz); if (L > (m.Ph < 0 ? .4f : .05f)) { if (m.Ph < 0) m.Ph = 0; float st = MathF.Min(L, dt * (haste ? 2.6f : 1.5f)); m.X += dx / L * st; m.Z += dz / L * st; m.Y = rail ? m.Y + (y - m.Y) * st / L : On(h, m.X, m.Z, y); n = haste ? d.Ww ? Q.fjg : Q.jog : Q.fwk; a = MathF.Atan2(dx, dz); ref readonly var K = ref (An.Has(n) ? An : _alt[m.Kind]?.A.Anim ?? An).By[n]; m.Ph = Fr(m.Ph + st / MathF.Max(.2f, K.V * K.T)); f = m.Ph; } else { m.Ph = -1; m.Y = y; }
                m.A += Math.Clamp(M0.Wrap(a - m.A), -dt * 5, dt * 5);
            }
            else { if (walk) { ref readonly var K = ref (An.Has(n) ? An : _alt[m.Kind]?.A.Anim ?? An).By[n]; m.Ph = Fr(MathF.Max(0, m.Ph) + MathF.Min(.4f, MathF.Abs(z - m.Z)) / MathF.Max(.2f, K.V * K.T)); f = m.Ph; } m.X = x; m.Y = y; m.Z = z; m.A += Math.Clamp(M0.Wrap(a - m.A), -dt * 4, dt * 4); } x = m.X; y = m.Y; z = m.Z; a = m.A;
        Draw:
            if (m.St < 3 && !SeaFleetView.WoodAt(v, x, y, z, .09f)) { m.On = false; continue; }
            m.On = true; var o = at * new Vector3(x, y, z); if (d.Gone >= 0) { if (o.Y + .9f < s.WaterY(o.X, o.Z)) { m.St = 4; continue; } if (at.Basis.Y.Y < .62f && m.St == 0) { m.St = 3; m.GoAt = now; m.X = x; m.Y = y; m.Z = z; } } if (big && !s.Sees(o + Vector3.Up, 1.8f) && o.DistanceTo(_eye) > 40) continue; if (pull && n == Qs.ghaul && v.Dist < 260 + h.L * .5f && MathF.Abs(M0.Wrap(MathF.Atan2(pin.X - x, pin.Z - z) - a)) < .7f) { var (sn, cs) = MathF.SinCos(a); var hand = at * new Vector3(x + sn * .36f, y + 1.12f, z + cs * .36f); Rope(hand, at * pin, .016f); if (p.K == Job.Hand) Rope(hand, at * new Vector3(x - sn * .55f + cs * .2f, y + .03f, z - cs * .55f - sn * .2f), .016f); } Put(ref m, kv, new Transform3D(B0 * new Basis(Vector3.Up, a), o), n, f, sp, now, m.St == 1);
        }
        d.Fold += (b.Brace - d.Fold) * MathF.Min(1, dt * .25f); if (fight && splits == 0) Foes(s, i, h, d, ref b, at, B0, hook, hs, now);
    }
    static float On(HullDef h, float x, float z, float y) { float q = h.DeckY(z); return MathF.Abs(q - y) < 1.2f ? q : y; }
    static void Kill(Deck d, int n, bool quiet, float now)
    {
        for (; n > 0; n--) { int at = -1; float b = 1e9f; bool hit = now - d.ShockT < 6; for (int j = 0; j < d.M.Length; j++) { ref var m = ref d.M[j]; if (m.St != 0) continue; float q = quiet || !hit ? m.S * 100 : MathF.Abs(m.X - d.Shock.X) + MathF.Abs(m.Z - d.Shock.Z) + MathF.Abs(m.Y - d.Shock.Y) + m.S * 4; if (q < b) { b = q; at = j; } } if (at < 0) return; d.M[at].St = (byte)(quiet ? 4 : 1); d.M[at].Die = now + d.M[at].S * .4f; d.Live--; }
    }
    static readonly int[] DieN = [Q.dieB, Q.dieF, Q.dieS, Q.dieT, Q.dieK]; static void Fallen(ref Man m, AnimSet An, float now, out int n, out float f) { n = DieN[(int)(m.S * 97) % 5]; if (!An.Has(n)) n = Q.dieB; f = Math.Clamp((now - m.Die) / An.By[n].T, 0, 1); }
    // 歇着的样子：各人不同，隔一阵换一种
    static readonly int[] RestW = [Q.fst, Q.fbl, Q.fsM, Q.fst, Q.fsM, Q.fbl, Q.fst, Q.fsq]; static int Rest(float s, float now, out float f) { f = -1; return RestW[(int)(s * 53 + MathF.Floor((now + s * 90) / (38 + 30 * s))) & 7]; }
    static int Rest(bool ww, float s, float now, out float f) { int n = Rest(s, now, out f); return ww || n != Q.fsq ? n : Q.fst; }

    // 炮门炮五个人：一人洗膛捣实，一人递药塞弹，一人按火门，一人瞄准点火，大家一起拉回去
    void GunMan(SeaStage s, SeaShip ship, Deck d, ref Man m, bool struck, float now, out float x, out float y, out float z, out float a, out int n, out float f)
    {
        ref var p = ref m.P; bool flip = d.Side < 0 && p.I2 >= 0; int g = flip ? p.I2 : p.I; ref readonly var q = ref ship.H.Mounts[g]; ref var e = ref s.B.M[ship.MO + g]; float S = q.P.X >= 0 ? 1 : -1, dir = q.Dir, nx = MathF.Sin(dir), nz = MathF.Cos(dir), ft = now - e.FiredAt * SeaC.DT, k = e.Load, u = p.U, w = p.V; n = Q.gidle; f = -1; bool idle = struck || e.S is not MState.Ok; if (e.FiredAt == 0) ft = 99;
        if (!idle) { if (ft < 1.5f) { n = Q.gcover; f = MathF.Min(1, (1.2f + ft) / 2.6f); } else if (k >= .995f) n = p.J == 4 ? Q.gaim : p.J == 0 ? Q.gstaff : p.J == 2 ? Q.ghold : Q.gidle; else if (k < .12f) n = p.J is 1 or 3 ? Qs.ghaul : Q.gidle; else if (k < .42f) n = p.J == 0 ? Q.gram : p.J == 2 ? Q.gvent : Q.gidle; else if (k < .6f) n = p.J == 1 ? Q.gload : p.J == 0 ? Q.gstaff : Q.gidle; else if (k < .78f) n = p.J == 0 ? Q.gram : p.J == 2 ? Q.gvent : Q.gidle; else n = p.J == 4 ? Q.gaim : p.J == 2 ? Q.gvent : Qs.ghaul; } if (n is var z0 && (z0 == Q.gram || z0 == Q.gload)) f = Fr(now / 3.4f + m.S);
        x = q.P.X + nx * u - nz * w; z = q.P.Z + nz * u + MathF.Abs(nx) * w; a = MathF.Atan2(nx, nz); if (p.J == 2) a += S * .9f; float hw = ship.H.ShapeAt(z, p.P.Y + .5f) - .5f; x = Math.Clamp(x, -hw, hw); y = p.P.Y;
    }
    // 露天炮座的炮手跟着炮转
    void Mounted(SeaStage s, SeaShip ship, Deck d, ref Man m, bool struck, float now, AnimSet An, out float x, out float y, out float z, out float a, out int n, out float f)
    {
        ref var p = ref m.P; ref readonly var q = ref ship.H.Mounts[p.I]; ref var e = ref s.B.M[ship.MO + p.I]; s.Mount(ship.MO + p.I, out float yaw, out _); var (sn, cs) = MathF.SinCos(yaw); x = q.P.X + cs * p.U + sn * p.V; z = q.P.Z + cs * p.V - sn * p.U; y = p.P.Y; a = yaw + (p.V > 0 ? MathF.PI : 0); f = -1; float ft = e.FiredAt > 0 ? now - e.FiredAt * SeaC.DT : 99, k = e.Load; bool act = !struck && e.S == MState.Ok && ft < 40;
        if (d.Ww) { if (!act) { n = Rest(m.S, now, out f); a += (m.S - .5f) * 2; } else switch (p.J) { case 0: n = q.K == MountK.AaGun ? ft < 1 ? Q.mgSF : Q.mgS : Q.gsit; if (n == Q.gsit) y += .02f; break; case 1: n = ft < 2.2f ? Q.gbr : Q.gbrW; if (n == Q.gbr) f = ft / 2.2f; break; case 2: n = k < .95f ? Q.gsh : Q.gshW; if (n == Q.gsh) f = Math.Clamp(k, 0, 1); break; default: n = p.J == 3 ? Q.gshW : Q.moI; a += p.J == 3 ? .4f : -.5f; break; } }
        else if (struck || !act) { n = Rest(false, m.S, now, out f); } else if (ft < 1.5f) { n = Q.gcover; f = MathF.Min(1, (1.2f + ft) / 2.6f); } else if (k < .3f) n = Qs.ghaul; else if (k < .7f) { n = p.V > 0 || p.J == 0 ? Q.gram : Q.gload; f = Fr(now / 3.4f + m.S); } else n = p.J == 4 || p.J == 0 ? Q.gaim : p.J == 1 ? Q.gvent : Q.gidle;
        if (!An.Has(n)) { n = Q.gidle; f = -1; } float w = MathF.Max(.3f, ship.H.ShapeAt(z, ship.H.DeckY(z) - .2f) - .45f); if (MathF.Abs(y - ship.H.DeckY(z)) < 1.2f) x = Math.Clamp(x, -w, w);
    }
    bool Busy(SeaStage s, SeaShip ship, Vector3 p, float now) { for (int k = 0; k < ship.MN; k++) { ref readonly var d = ref ship.H.Mounts[k]; if (d.K is MountK.AaGun or MountK.Open && MathF.Abs(d.P.X - p.X) + MathF.Abs(d.P.Z - p.Z) < 5 && s.B.M[ship.MO + k].FiredAt > 0 && now - s.B.M[ship.MO + k].FiredAt * SeaC.DT < 6) return true; } return false; }
    // 瞄、放、装，一轮一轮来
    static void Shoot(AnimSet An, float s, float now, out int n, out float f) { float a = An.By[Q.aim].T, b = An.By[Q.fire].T, c = An.By[Q.reload].T, cy = a + b + c + 1.2f, e = (now + s * cy) % cy; if (e < a) { n = Q.aim; f = e / a; } else if ((e -= a) < b) { n = Q.fire; f = e / b; } else if ((e -= b) < c) { n = Q.reload; f = e / c; } else { n = Q.ready; f = -1; } }
    // 接舷：两边的人挤在钩住的那一段，一对一对地拼
    void Brawl(SeaStage s, HullDef h, Deck d, ref Man m, AnimSet An, Vector3 hook, int side, int k, float now, bool foe, out float x, out float y, out float z, out float a, out int n, out float f)
    {
        float row = k / 9, col = k % 9 - 4, L = MathF.Min(h.L * .3f, 14); z = Math.Clamp(hook.Z + col * L / 9 * 1.15f + (H1(k * 3.3f) - .5f) * .6f, -h.L * .42f, h.L * .42f); float w = MathF.Max(.6f, h.ShapeAt(z, h.DeckY(z) - .3f) - .6f), step = .15f * MathF.Sin(now * .5f + k * 2.1f), push = foe ? .55f : -.55f; x = side * MathF.Max(-w, w * .35f + push + (foe ? row : -row) * 1.05f) + step; x = Math.Clamp(x, -w, w); y = h.DeckY(z); a = foe ? -side * MathF.PI / 2 : side * MathF.PI / 2; a += (H1(k * 7.7f) - .5f) * .5f;
        if (row > 0) { n = m.S < .3f ? Q.cheer2 : Q.guard; f = -1; if (!An.Has(n)) n = Q.guard; return; } float T = An.Has(Q.thrust) ? An.By[Q.thrust].T : 1, cy = T + 1.1f + H1(k + 5f) * 1.6f, e = (now + H1(k + (foe ? 50 : 0)) * 31) % cy; if (e < T) { n = (int)(H1(k + MathF.Floor(now / cy)) * 3) switch { 0 when An.Has(Q.thrustH) => Q.thrustH, 1 when An.Has(Q.butt) => Q.butt, _ => Q.thrust }; f = e / T; } else if (e < T + .7f && An.Has(Q.parry)) { n = Q.parry; f = (e - T) / .7f; } else { n = Q.guard; f = -1; } if (!An.Has(n)) { n = An.Has(Q.guard) ? Q.guard : Q.gheave; f = -1; }
    }
    // 跳过来的敌人：几个就画几个，挤不下的不画
    readonly Man[] _fm = new Man[64]; void Foes(SeaStage s, int i, HullDef h, Deck d, ref ShipSnap b, in Transform3D at, in Basis B0, Vector3 hook, int side, float now)
    {
        int k = 0; for (int fc = 0; fc < s.Setup.Fleets.Count; fc++) { if (s.TeamOf(fc) == s.TeamOf(b.Own)) continue; int n = Math.Min(b.Deck.Men[fc], 27 - k); if (n <= 0) continue; var men = Of(s.Setup.Fleets[fc].Nation).men; for (int j = 0; j < n; j++, k++) { int ki = Kind(men[j % men.Length]); if (ki < 0 || ki >= _kv.Count || _kv[ki] == null) continue; ref var m = ref _fm[(i * 7 + k) & 63]; m = default; m.Kind = (short)ki; m.Prev = -1; m.Clip = -1; m.S = H1(i * 3.1f + k * 1.7f); var An = _kv[ki].A.Anim; Brawl(s, h, d, ref m, An, hook, side, k, now, true, out float x, out float y, out float z, out float a, out int c, out float f); Put(ref m, _kv[ki], new Transform3D(B0 * new Basis(Vector3.Up, a), at * new Vector3(x, y, z)), c, f, 1, now, false); } }
    }
    // 正在跳帮的一拨人：从这边船舷跑过去，踏着两船挨着的地方跳到对面
    void Crossing(SeaStage s)
    {
        for (int i = _cross.Count - 1; i >= 0; i--)
        {
            var c = _cross[i]; float t = s.T - c.T0; if (t > 6 || t < 0) { _cross.RemoveAt(i); continue; } if (c.Kind < 0 || !s.Seen[c.A] && !s.Seen[c.B] || c.Kind >= _kv.Count || _kv[c.Kind] == null) continue; var va = _ships[c.A]; var vb = _ships[c.B]; if (va.K == null || vb.K == null || !va.Draw && !vb.Draw || va.Dist > 1500) continue; var kv = _kv[c.Kind]; var An = kv.A.Anim;
            for (int j = 0; j < c.N; j++) { float e = (t - H1(j + c.T0) * 3) / 2.2f; if (e is < 0 or > 1) continue; float dz = (j - c.N * .5f) * .9f; var a = va.At * (c.Pa + new Vector3(-MathF.Sign(c.Pa.X) * 1.5f, .1f, dz)); var b = vb.At * (c.Pb + new Vector3(-MathF.Sign(c.Pb.X) * 1.5f, .1f, dz)); var p = a.Lerp(b, e) + Vector3.Up * (4 * e * (1 - e) * .9f); var dir = b - a; ref var m = ref _fm[63 - (j & 15)]; m = default; m.Kind = c.Kind; m.Prev = -1; m.Clip = -1; m.S = H1(j * 1.9f + c.A); int n = An.Has(Q.charge) ? Q.charge : Q.jog; Put(ref m, kv, new Transform3D(new Basis(Vector3.Up, MathF.Atan2(dir.X, dir.Z)), p), n, Fr(t / An.By[n].T + m.S), 1, s.T, false); }
        }
    }
    // 弃船。返回假：这个人已经在水里了，归救生那边画
    // 弃船的命令一到，每人在离自己最近的舷边认一个空位；船歪得厉害就都去低的那一舷。舱里的人不认（从舱口上来直接走）
    static void Muster(Vector3[] rail, HullDef h, Deck d, in Transform3D at)
    {
        if (rail == null) return; float tilt = at.Basis.X.Y; int low = tilt > .2f ? -1 : tilt < -.2f ? 1 : 0; var used = new bool[rail.Length]; for (int j = 0; j < d.M.Length; j++)
        {
            ref var m = ref d.M[j]; m.Rl = false; m.Cl = 0; if (m.St != 0 || m.P.K == Job.Row) continue; float x = m.On ? m.X : m.P.P.X, y = m.On ? m.Y : m.P.P.Y, z = m.On ? m.Z : m.P.P.Z; int side = low != 0 ? low : MathF.Abs(x) > .4f ? MathF.Sign(x) : m.S < .5f ? 1 : -1, best = -1; float bc = 22; for (int k = 0; k < rail.Length; k++) { if (used[k] || rail[k].X * side <= 0 || rail[k].Y > y + 1.2f) continue; float c = MathF.Abs(rail[k].Z - z) + .4f * MathF.Abs(MathF.Abs(rail[k].X) - MathF.Abs(x)) + m.S * (k & 3); if (c < bc) { bc = c; best = k; } }
            if (best < 0) continue; used[best] = true; m.R = rail[best]; m.Rl = true;
        }
    }
    // 站在高处（舰桥、高炮台）的人：先翻出去，再顺梯子一把一把下到甲板
    static bool Climb(ref Man m, AnimSet An, float dt, out int n, out float f)
    {
        n = Q.fwk; f = -1; if (m.Cl <= 0 && m.Y < m.R.Y + 1.2f || m.Y < m.R.Y + .06f) return false; float side = MathF.Sign(m.R.X), a = m.Cl < 1.7f ? side * MathF.PI / 2 : -side * MathF.PI / 2; m.A += Math.Clamp(M0.Wrap(a - m.A), -dt * 6, dt * 6); if (m.Cl < 1.7f) { m.Cl += dt * .9f; m.X += side * dt * .9f; if (!An.Has(n)) n = Q.gwalk; f = Fr(m.Cl * .75f); return true; }
        m.Y = MathF.Max(m.R.Y, m.Y - dt * (1.2f + .12f * (m.Y - m.R.Y))); n = An.Has(Qs.ghaul) ? Qs.ghaul : An.Has(Q.gsh) ? Q.gsh : Q.gheave; f = Fr(m.Y * .9f); return true;
    }
    bool Leap(SeaStage s, HullDef h, ref Man m, AnimSet An, in Transform3D at, float now, float dt, out float x, out float y, out float z, out float a, out int n, out float f)
    {
        if (m.St == 0) { m.St = 2; m.GoAt = now; if (!m.On) { m.X = m.P.P.X; m.Y = m.P.P.Y; m.Z = m.P.P.Z; } } x = m.X; y = m.Y; z = m.Z; a = 0; n = Q.jog; f = -1; if (m.St == 2 && !m.Rl && m.Y < h.DeckY(m.Z) - 1.2f) { m.St = 4; return false; } if (m.St == 2 && m.Rl && Climb(ref m, An, dt, out n, out f)) { m.GoAt = now; x = m.X; y = m.Y; a = m.A; return true; } n = Q.jog; f = -1; float side = m.Rl ? MathF.Sign(m.R.X) : at.Basis.X.Y > .12f ? -1 : at.Basis.X.Y < -.12f ? 1 : MathF.Abs(m.X) > .4f ? MathF.Sign(m.X) : m.S < .5f ? 1 : -1; a = side * MathF.PI / 2; if (!An.Has(n)) n = Q.gwalk;                       // 往低的那一舷跑
        if (m.St == 2) { float w = h.ShapeAt(z, h.DeckY(z) - .3f) + .25f; if (m.Rl && MathF.Abs(m.Z - m.R.Z) > .3f) { float k = Math.Clamp((m.R.Z - m.Z) / MathF.Max(.5f, MathF.Abs(m.R.X - m.X)), -1.5f, 1.5f), l = 1 / MathF.Sqrt(1 + k * k); m.X += (MathF.Abs(m.X) < MathF.Abs(m.R.X) || m.X * side < 0 ? side : 0) * dt * 2.6f * l; m.Z += MathF.Sign(m.R.Z - m.Z) * MathF.Min(MathF.Abs(m.R.Z - m.Z), dt * 2.6f * MathF.Max(MathF.Abs(k) * l, .3f)); a = MathF.Atan2(side, k); } else m.X += side * dt * 2.6f; m.Y = m.Rl ? m.Y + Math.Clamp(m.R.Y - m.Y, -dt * 1.5f, dt * 1.5f) : On(h, m.X, m.Z, m.Y); x = m.X; y = m.Y; m.A += Math.Clamp(M0.Wrap(a - m.A), -dt * 6, dt * 6); a = m.A; ref readonly var K = ref An.By[n]; m.Ph = Fr(MathF.Max(0, m.Ph) + dt * 2.6f / MathF.Max(.2f, K.V * K.T)); f = m.Ph; if (MathF.Abs(m.X) >= w || now - m.GoAt > 12) { m.St = 3; m.GoAt = now; } return true; }
        float t = now - m.GoAt; x = m.X + side * (1.7f + 1.1f * MathF.Max(0, h.B * .5f - MathF.Abs(m.X))) * t; /* 船帮往外鼓的，得蹬远些 */ y = m.Y + .9f + 1.6f * t - 4.9f * t * t - .9f * MathF.Max(0, 1 - t * 4); var q = at * new Vector3(x, y, z); if (q.Y < s.WaterY(q.X, q.Z) - 1.2f) { m.St = 4; return false; } n = An.Has(Q.gcover) ? Q.gcover : Q.duck; f = .35f; return true;
    }

    // 人数由规则逐船结算。显示按距离和画质分配，避免大型编队弃船时同时绘制几千个骨骼动画。
    readonly List<(int Index, Vector3 Point, float Dist, int Want)> _swimmers = [];
    void Afloat(SeaStage s)
    {
        _swimmers.Clear();
        float now = s.T, far = (s.Q.Level switch { 0 => 260, 1 => 480, 2 => 800, _ => 1300 }) * s.Fovk;
        int total = 0, budget = (int)((s.Q.Level switch { 0 => 128, 1 => 256, 2 => 480, _ => 720 }) * _scale);
        for (int i = 0; i < s.B.Rafts.N; i++)
        {
            ref var q = ref s.B.Rafts[i];
            if (q.Men <= 0 || q.K != 0) continue;
            int at = s.A.Rafts.Find(q.Id);
            var p = SeaStage.G(at >= 0 ? System.Numerics.Vector3.Lerp(s.A.Rafts[at].P, q.P, s.Al) : q.P);
            float dist = p.DistanceTo(_eye);
            if (dist > far || !s.Sees(p, 40)) continue;
            int want = Math.Min(q.Men, dist < 160 ? 60 : dist < 400 ? 40 : 24);
            _swimmers.Add((i, p, dist, want));
            total += want;
        }
        if (total > budget) _swimmers.Sort(static (a, b) => a.Dist.CompareTo(b.Dist));
        foreach (var (i, P, _, want) in _swimmers)
        {
            if (budget <= 0) break;
            int show = total <= budget ? want : (want * budget + total - 1) / total;
            total -= want;
            budget -= show;
            ref var q = ref s.B.Rafts[i];
            var ship = s.Ships[q.Ship]; bool old = OldLine(ship.T);
            var of = Of(s.Setup.Fleets[Math.Min(q.Fac, s.Setup.Fleets.Count - 1)].Nation);
            int ki = Kind(old ? "sm_jack" : of.tar);
            if (ki < 0 || ki >= _kv.Count || _kv[ki] == null) continue;
            var kv = _kv[ki]; var An = kv.A.Anim;
            int kj = ki, kt = old ? Kind("sm_tar") : -1; if (kt >= _kv.Count || kt >= 0 && _kv[kt] == null) kt = -1;
            bool help = q.By >= 0;
            for (int m = 0; m < show; m++)
            {
                if (old && kt >= 0) { ki = m % 7 < 4 ? kt : kj; kv = _kv[ki]; An = kv.A.Anim; } float S = H1(q.Id * 5.3f + m), S2 = H1(q.Id * 2.9f + m * 1.7f); int g = m * 2 / 7, e = m - (g * 7 + 1) / 2; /* 三四个人一堆，堆和堆之间疏密不一，越漂越散 */ float ga = g * 2.39996f + q.Id + H1(q.Id + g * 3.3f), gr = (.8f + .012f * MathF.Min(q.T, 400)) * MathF.Sqrt(g + .25f) * (1.7f + 2.6f * H1(q.Id * 1.3f + g * 5.1f)), ma = e * 1.75f + S * 1.1f + g, mr = .75f + 1.2f * S2; var p = new Vector3(P.X + MathF.Sin(ga) * gr + MathF.Sin(ma) * mr, 0, P.Z + MathF.Cos(ga) * gr + MathF.Cos(ma) * mr); float a = MathF.Atan2(p.X - P.X, p.Z - P.Z); float y = s.WaterY(p.X, p.Z), bob = .07f * MathF.Sin(now * (1.3f + S) + S * 30); int mode = S < (help ? .6f : .22f) ? 2 : S < .55f ? 1 : 0; float yaw = mode == 1 ? help ? MathF.Atan2(-MathF.Sin(a), -MathF.Cos(a)) : a + .4f * MathF.Sin(now * .1f + S * 9) : S * 40 + .3f * MathF.Sin(now * .2f + S * 20); int c; Basis b; Vector3 o; float f = -1;
                if (mode == 1 && An.Has(Q.crawl)) { c = Q.crawl; b = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -.16f); o = new(p.X, y - .30f + bob * .5f, p.Z); }                                        // 两次大战的人有匍匐动作，放在水面上就是自由泳
                else if (mode == 1) { c = An.Has(Qs.ghaul) ? Qs.ghaul : Q.gheave; f = Fr(now * (.38f + .2f * S2) + S * 7); /* 两手轮流往前划 */ b = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, .95f); o = new(p.X - MathF.Sin(yaw) * 1.1f, y - .86f + bob, p.Z - MathF.Cos(yaw) * 1.1f); }
                else { c = mode == 2 ? Any(ki, Q.fwv) ? Q.fwv : Q.gvent : An.Has(Q.gheave) ? Q.gheave : Q.gidle; if (mode == 2) f = Fr(now / (c == Q.fwv ? 1.9f : 2.6f) + S * 7); b = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -.12f - .2f * S); o = new(p.X, y - (mode == 2 ? 1.38f : 1.44f) + bob, p.Z); }
                Loose(ref _lm[m & 63], S, kv, new Transform3D(b, o), c, f, now);
            }
        }
    }
    bool Any(int k, int clip) => _kv[k].A.Anim.Has(clip) || _alt[k] is { } w && w.A.Anim.Has(clip);
    readonly Man[] _lm = new Man[64]; void Loose(ref Man m, float S, KindView kv, in Transform3D t, int c, float f, float now) { m = default; m.Kind = (short)_names.IndexOf(kv.A.Key); m.Prev = -1; m.Clip = -1; m.S = S; Put(ref m, kv, t, c, f, .8f + .4f * S, now, false); }

    // 送进批次：过渡、分档、影子
    void Put(ref Man m, KindView v, in Transform3D t, int n, float f, float sp, float now, bool dead)
    {
        var An = v.A.Anim; bool alt = false; if (!An.Has(n)) { if (_alt[m.Kind] is { } w && w.A.Anim.Has(n)) { v = w; An = w.A.Anim; alt = true; } else { n = An.Has(Q.gidle) ? Q.gidle : Q.idle; f = -1; if (!An.Has(n)) return; } } if (n == Q.gidle && f < 0) f = .25f + .22f * MathF.Sin(now * (.35f + .3f * m.S) + m.S * 40); if (alt != m.Alt) { m.Alt = alt; m.Prev = -1; m.Clip = -1; } ref readonly var K = ref An.By[n]; float fr; if (K.Loop) fr = f >= 0 ? Fr(f) * K.N : Fr(now * sp * (.90f + .2f * m.S) / K.T + m.S * 7.3f) * K.N; else fr = (f >= 0 ? MathF.Min(f, 1) : MathF.Min(1, (now + m.S * 9) % (K.T + 2.5f) / K.T)) * (K.N - 1); int a = Math.Min((int)fr, K.N - 1); if (m.Clip != n) { if (m.Clip >= 0) { m.Prev = m.F0; m.T0 = now; m.Fade = Q.Fade[n]; } m.Clip = (short)n; }
        float pw = m.Prev >= 0 ? MathF.Max(0, 1 - (now - m.T0) / MathF.Max(.05f, m.Fade)) : 0; Inst q = default; q.Place(t, .955f + .085f * Fr(m.S * 13.7f)); q.F0 = m.F0 = K.S + a; q.F1 = K.S + (K.Loop ? (a + 1) % K.N : Math.Min(a + 1, K.N - 1)); q.Mix = fr - a; q.Prev = pw > 0 ? m.Prev : q.F0; q.PrevW = pw; q.Tag = m.S * .98f; q.Spare = Inst.Mark(0, dead, 0);
        var o = t.Origin; float d = (o + Vector3.Up - _eye).Length(), dep = (o - _eye).Dot(_fwd); Drawn++; if (d < _h1 * 2.2f) Assets.WantFine(v.A); if (d >= _h0 || !(d < _h1 && v.View[0] is { } h && Cap(h, 120, q) || v.View[1] is { } g && Cap(g, 320, q))) v.At(d < _l0 ? 2 : d < _l1 ? 3 : d < _l2 ? 4 : 5).Grow() = q; if (dep < _rf && d < 300) v.Shade[dep < _r0 ? 0 : dep < _r1 ? 1 : dep < _r2 ? 2 : 3].Grow() = q;
    }
    static bool Cap(Batch b, int n, in Inst q) { if (b.N >= n) return false; b.Grow() = q; return true; }
}

// 船上才用到的几个动作
static class Qs { public static readonly int ghaul = An.Id("ghaul"), grow = An.Id("grow"), gpadL = An.Id("gpadL"), gpadR = An.Id("gpadR"); }
