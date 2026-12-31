using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 眼睛和电波。
// 眼睛：目标和背景的反差隔着空气按 e^(−3.912 d/能见度) 变淡（气象能见度的定义，剩百分之二）；要分辨的反差随目标的张角变小而变大（布莱克韦尔的试验，小目标反差 × 面积是常数）。
//   资料里只写“对一条标准驱逐舰、好天气最远能看多远”，系数由它反推。海平线挡住的那一截不算面积。
// 雷达：资料里是对标准驱逐舰的距离。空中的东西按回波的四次方根；海面上直射波和水面反射波互相抵消，越远掉得越快，到后来是距离的八次方，所以大船按八次方根、小艇折中按六次方根（真的 SG 雷达：战列舰 22 海里，驱逐舰 15 海里）；潜望镜贴着水面，浪一起就混在杂波里，两三公里。上限是电波的海平线（比光弯得多一点）。电子侦察只要对方开着雷达、在电波海平线以内，知道方向，不知道远近
public sealed partial class SeaWatch
{
    public const float Peri = 16;                                                                  // 潜望镜、通气管够得着水面的最深处（Sub.Depth，比浮在水面时低多少米）
    const float Ext = 3.912f, Dark0 = 40, Clear = 40000, Std = 900, StdRcs = 25700, Fighter = 5, Big = 300;   // Dark0 反差 .8 除以刚能看出的 .02；资料里的距离按能见度 40 公里定；标准目标：侧影 900 平方米、回波 25700 平方米的驱逐舰；对空的按 5 平方米的战斗机。Big：测距仪、指挥仪的视场小，盯大船、盯已经找到的行；这么小（平方米）的东西要靠瞭望哨的眼睛去搜
    float[] _kk, _kf, _optE, _bad, _radR, _radE, _radB, _esmR, _esmB, _airR, _rt, _plume; bool[] _on; float _ext, _sunX, _sunZ, _glare, _glow;

    void EyeStart()
    {
        int n = _n; _kk = new float[n]; _kf = new float[n]; _optE = new float[n]; _bad = new float[n]; _radR = new float[n]; _radE = new float[n]; _radB = new float[n]; _esmR = new float[n]; _esmB = new float[n]; _airR = new float[n]; _rt = new float[n]; _plume = new float[n]; _on = new bool[n];
        _ext = Ext / B.Env.Vis; SunAt(B.Env.Hour, out float az, out float el); float a = SeaM.Compass(az), fine = B.Env.Sky is Sky.Sun or Sky.Clear ? 1 : B.Env.Sky == Sky.Dull ? .3f : 0; _sunX = MathF.Sin(a); _sunZ = MathF.Cos(a); _glare = el > 0 && el < 20 ? fine * (1 - el / 20) : 0; _glow = el <= 0 && el > -12 ? fine * (1 + el / 12) : 0;
    }
    // 太阳的方位和高度，和天空那张表（SkyMood）同样的几个钟点
    static readonly float[] Hr = [0, 5, 6.2f, 8, 10, 12, 14, 16, 17.4f, 18.4f, 19.5f, 20.5f, 24], Ele = [-30, -5, 9, 25, 37, 39, 38, 27, 16, 8, -1, -8, -30], Azi = [20, 96, 106.7f, 150, 195, 227.7f, 236, 245, 251, 255.4f, 262, 268, 300];
    public static void SunAt(float hour, out float az, out float el) { hour = (hour % 24 + 24) % 24; int i = 1; while (i < Hr.Length - 1 && Hr[i] < hour) i++; float k = (hour - Hr[i - 1]) / (Hr[i] - Hr[i - 1]); az = M0.Mix(Azi[i - 1], Azi[i], k); el = M0.Mix(Ele[i - 1], Ele[i], k); }

    // 对标准目标能看 r 米的眼睛，分辨力那一项的系数
    static float Res(float r) => MathF.Max(.05f, Dark0 * MathF.Exp(-Ext * r / Clear) - 1) * Std / MathF.Max(1, r * r);

    // 船自己的样子和设备的好坏，一秒算一次：多高、多大、多亮，雷达开没开、测距仪还在不在
    public override void Move(SeaShip s, SeaOut o)
    {
        ref var e = ref s.Eye; float ago = (B.Tick - s.FiredAt) * SeaC.DT; e.Flash = ago < 9 ? 1 - ago / 9 : 0; if (B.Due(s.Id, SeaC.LookEvery)) Looks(s);
    }
    void Looks(SeaShip s)
    {
        int i = s.Id; ref var e = ref s.Eye; var H = s.H; var T = s.T; float dp = s.Sub.Depth, night = B.Env.Night; bool under = dp > 1;
        // 桅还立着多高；帆挂着几成，远处先看见的是帆
        float mast = 0, sail = 0; for (int m = 0; m < H.Masts.Length; m++) { ref readonly var d = ref H.Masts[m]; ref readonly var q = ref s.Masts[m]; if (q.Down < 2) mast = MathF.Max(mast, d.P.Y + d.H * (q.Down == 1 ? .55f : 1)); sail += d.Sail * (q.Down == 0 ? q.SailK : q.Down == 1 ? q.SailK * .4f : 0); }
        float spread = M0.Clamp01(s.Way.Sail * 1.5f), top, upper = H.Bridge.Y + 2, dish = 0; bool eyes = false, anyEye = false, anyRad = false, radUp = false, up = !under || dp <= Peri;
        for (int p = 0; p < H.Parts.Length; p++) { ref readonly var d = ref H.Parts[p]; bool ok = s.Parts[p].Down == 0; if (s.Parts[p].Down < 2) upper = MathF.Max(upper, d.C.Y + d.Half.Y); if (d.Eye || d.K is 5 or 7) { anyEye = true; eyes |= ok; } if (d.Radar || d.K == 6) { anyRad = true; radUp |= ok; if (ok && d.K == 6) dish = MathF.Max(dish, d.C.Y + d.Half.Y); } }
        if (H.Masts.Length > 0) top = MathF.Max(H.Fb + 3, M0.Mix(mast * .45f, mast * .95f, sail > 0 ? spread : .4f)); else top = MathF.Max(upper, H.Top * .85f);
        e.High = MathF.Max(1.5f, H.Masts.Length > 0 ? MathF.Max(H.Bridge.Y + 1.7f, mast * .8f) : upper); e.RadarHigh = dish > 0 ? dish : H.Top * .9f; float side = (T.Sub ? MathF.Min(MathF.Max(H.Wind, T.L * H.Fb), T.L * H.Fb + 40) : MathF.Max(H.Wind, T.L * H.Fb)) + sail * spread * .8f, front = T.B * (H.Fb + top * .35f) + sail * spread * .5f;
        if (under) { float left = top - dp; if (left > .5f) { side *= left / top * .3f; front *= left / top * .3f; top = left; } else if (dp <= Peri) { top = s.Sub.Snort ? 1.5f : .8f; side = front = s.Sub.Snort ? 6 : MathF.Abs(s.Way.V) > 2.5f ? 2.5f : .8f; float calm = top / (top + .5f + .6f * B.Env.Waves.Hs); side *= calm; front *= calm; } else top = side = front = 0; }   // 潜望镜本身很小，走快了拖出一道白浪；浪一大就混在浪花里
        _top[i] = top; _rt[i] = MathF.Sqrt(top); _side[i] = e.Size = side; _front[i] = front;
        // 雷达回波：海面上的船大约是 52·√频率（兆赫）·排水量（千吨）的 1.5 次方（斯科尔尼克的经验式，按三厘米波段）；木船小得多
        float kt = MathF.Max(.0005f, T.Disp * .001f); e.Rcs = under ? top > .5f ? 3 : 0 : 5000 * kt * MathF.Sqrt(kt) * (T.Hull <= Hull0.Composite ? .1f : 1) * (T.Sub ? .2f : 1); { float rel = e.Rcs / StdRcs; _rq[i] = under ? MathF.Sqrt(MathF.Sqrt(rel)) / (1 + .4f * B.Env.Waves.Hs) : MathF.Pow(rel, rel > 1 ? 1 / 8f : 1 / 6f); }
        // 多显眼：夜里开过炮的、着火的老远就看得见；白天火和煤烟的烟柱比船高得多，船身还在海平线下面就先露出来
        float fire = s.W.Fire, vis = 1; if (night > .3f) { vis += .6f * e.Flash * night; if (fire > .12f) vis = MathF.Max(vis, 1 + 1.4f * night); } else vis += .1f * e.Flash; e.Vis = _bright[i] = under ? 1 : vis; e.FlashAt = s.FiredAt;
        _plume[i] = under ? 0 : (T.Prop == Prop.Steam ? 25 + 45 * M0.Clamp01(s.Way.Power) : 0) + 120 * M0.Clamp01(s.W.Smoke); e.Heat = kt > 0 ? (.15f + .85f * M0.Clamp01(s.Way.Power)) * (T.Prop >= Prop.Steam ? MathF.Sqrt(kt / 3) : 0) + fire * 2 : 0;                   // Heat 红外：1 是三千吨的船全速，火另加
        // 设备：测距仪塌了只能目测；雷达要有电、天线没坏、舰长让开
        float see = 0, far = 0, opt = 1, rad = 0, re = 1, rb = .01f, esm = 0, eb = .05f, air = 0; bool has = false; bool eOk = !anyEye || eyes, rOk = (!anyRad || radUp) && s.W.Power > .1f && up;
        foreach (var q in s.K.Sensors) switch (q.K)
            {
                case SenseK.Eye: see = MathF.Max(see, q.Range); break;
                case SenseK.Optic: has = true; if (eOk) { far = MathF.Max(far, q.Range); opt = MathF.Min(opt, q.Err); } break;
                case SenseK.Radar or SenseK.FireRadar: if (!rOk) break; if (q.Sea || !q.Air) { if (q.Range > rad) { rad = q.Range; rb = q.Bear; } re = MathF.Min(re, q.Err); } if (q.AirRange > 0) air = MathF.Max(air, q.AirRange); else if (q.Air) air = MathF.Max(air, q.Sea ? q.Range * .6f : q.Range); else air = MathF.Max(air, q.Range * .5f); break;    // 只管对海的雷达也看得见飞机，近得多
                case SenseK.Esm: if (rOk) { esm = MathF.Max(esm, q.Range); eb = q.Bear; } break;
            }
        if (see <= 0) see = 16000; float dim = MathF.Pow(Dark(s), night * night * MathF.Sqrt(night)) * (under ? .7f : 1); _kf[i] = Res(see * dim); _kk[i] = Res(MathF.Max(see, far) * dim); _optE[i] = opt; _bad[i] = has && !eOk ? .08f : 0; e.RadarOn = s.Plan.Radar && rad + air > 0; _on[i] = e.RadarOn; _radR[i] = rad; _radE[i] = re; _radB[i] = rb; _esmR[i] = esm; _esmB[i] = eb; _airR[i] = air; Ears(s);
    }

    // 夜里眼睛还剩几成。K.Night 含着雷达和人的训练，雷达这里另算，所以只取人的那一份；平方是因为光少了瞳孔、望远镜都补不回来。没练过的两公里，一般的四公里，日本瞭望员近十公里
    static float Dark(SeaShip s) { float k = MathF.Min(s.K.Night, .3f * s.K.N.NightK); return Math.Clamp(1.4f * k * k, .01f, 1); }

    // 看得有多清楚：1 是刚能从背景里分出来。area 是露在海平线上面的那一截的侧影
    [MethodImpl(MethodImplOptions.AggressiveInlining)] float Seen(float d, float kk, float area) => Dark0 * MathF.Exp(-_ext * d) / (1 + kk * d * d / area);
    float Area(int j, float d, float dx, float dz, float re, out bool up)
    {
        up = false; float top = _top[j]; if (top <= 0) return 0; float h = d > re ? (d - re) / 3570 : 0, k = 1 - h * h / top; if (k <= 0) return 0; up = true; float iv = 1 / MathF.Max(1, d); return (_side[j] * MathF.Abs(dx * _fz[j] - dz * _fx[j]) * iv + _front[j] * MathF.Abs(dx * _fx[j] + dz * _fz[j]) * iv) * k * MathF.Sqrt(k);
    }
    // 迎着低太阳看不清；日落以后，西边还亮着的时候，东边的人看西边的船是黑影，反过来看不见（科罗内尔）
    float Light(float d, float dx, float dz, ref float e) { if (_glare <= 0 && _glow <= 0) return 1; float c = (dx * _sunX + dz * _sunZ) / MathF.Max(1, d); if (_glow > 0) { if (c > .6f) e /= 1 + .7f * _glow * (c - .6f) * 2.5f; return 1; } return c > .85f ? 1 - .7f * _glare * (c - .85f) / .15f : 1; }

    public override float See(SeaShip a, SeaShip b)
    {
        int j = b.Id; float dp = a.Sub.Depth, he = dp > Peri ? 0 : dp > 1 ? 1.2f : a.Eye.High; if (he <= 0 || _top[j] <= 0) return 0; float re = 3570 * MathF.Sqrt(he), kk = _side[j] > Big ? _kk[a.Id] : _kf[a.Id], dx = b.Q.X - a.Q.X, dz = b.Q.Z - a.Q.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)), lo = 0, hi = re + 3570 * _rt[j]; dx /= d; dz /= d;
        for (int i = 0; i < 14; i++) { float m = (lo + hi) * .5f, e = m / _bright[j], q = Light(1, dx, dz, ref e); q *= Seen(e, kk, MathF.Max(.01f, Area(j, m, dx * m, dz * m, re, out bool up))); if (up && q > 1) lo = m; else hi = m; }
        return lo;
    }
    public override float RangeErr(SeaShip s, SeaShip to, float d)
    {
        int i = s.Id; ref var k = ref _own[i * _n + to.Id]; bool now = k.At >= 0 && k.At == _scan[i], eye = now && (k.By & By.Eye) != 0, rad = now && (k.By & By.Radar) != 0; float dark = 1 + .8f * B.Env.Night, e = MathF.Max(s.K.RangeErr, _bad[i]) * dark * d; if (eye) e = MathF.Min(e, _optE[i] * dark * d); if (rad) e = MathF.Min(e, MathF.Max(15, _radE[i] * d));
        return eye || rad ? e : Knows(s, to.Id, out var c) ? MathF.Max(e, c.Err) : e;
    }

    // 两条船之间有没有陆地挡着。岛不动船走得慢，八秒重看一次；同一遍里眼睛、雷达、侧向都要问，只查一回地形（done）
    bool Open(int me, int j, float ha, float hb, ref bool done)
    {
        if (!B.Map.Any) return true; ref byte k = ref _los[me * _n + j]; if ((k & 3) == 0 || !done && (B.Tick / SeaC.LookEvery + j & 7) == 0) k = (byte)(k & 12 | (B.Map.Hit(new Vector3(_x[me], MathF.Max(1, ha), _z[me]), new Vector3(_x[j], MathF.Max(1, hb * .7f), _z[j]), out _) ? 2 : 1)); done = true; return (k & 3) == 1;
    }
    // 水里通不通：声音翻不过岛，贴着水面查。和上面同一格，占另外两位
    bool Wet(int me, int j) { ref byte k = ref _los[me * _n + j]; if (k >> 2 == 0 || (B.Tick / SeaC.LookEvery + j & 7) == 0) k = (byte)(k & 3 | (B.Map.Hit(new Vector3(_x[me], 1, _z[me]), new Vector3(_x[j], 1, _z[j]), out _) ? 8 : 4)); return k >> 2 == 1; }

    void Scan(SeaShip s, bool open)
    {
        int n = _n, me = s.Id, now = B.Tick, last = _scan[me], t = _tm[me]; _scan[me] = now; _pinged[me] = -2; if (!s.Fights) return; float x = _x[me], z = _z[me], dp = s.Sub.Depth, night = B.Env.Night; bool under = dp > 1, up = dp <= Peri, smoke = B.Clouds.N > 0; ref var eye = ref s.Eye;
        float he = !up ? 0 : under ? 1.2f : eye.High, re = 3570 * MathF.Sqrt(he), hr = up ? under ? 2 : eye.RadarHigh : 0, rr = 4120 * MathF.Sqrt(hr), radR = eye.RadarOn ? _radR[me] * (1 - .15f * B.Env.Rain) : 0, esm = up ? _esmR[me] : 0; Ear ear = Listen(s); var from = new Vector3(x, he, z); int found = -1;
        for (int j = 0; j < n; j++)
        {
            if (!_here[j] || _tm[j] == t) continue; float dx = _x[j] - x, dz = _z[j] - z, d2 = dx * dx + dz * dz, d = MathF.Sqrt(d2), top = _top[j]; ref var k = ref _own[me * n + j]; bool was = k.At >= 0 && k.At == last, held = was && (k.By & By.Eye) != 0, track = was && (k.By & By.Radar) != 0, heard = was && (k.By & By.Sonar) != 0, plain = false, asked = false; By by = By.None; float er = 1e9f, eb = 0, ev = 0; int known = 0;
            if (he > 0 && top > 0 && d < re + 3570 * _rt[j])
            {
                float area = Area(j, d, dx, dz, re, out bool peep), kk = held || _side[j] > Big ? _kk[me] : _kf[me]; if (peep)
                {
                    float e = d / _bright[j], q = Light(d, dx, dz, ref e) * Seen(e, kk, area); if (q > (held ? .75f : 1) && Open(me, j, he, top, ref asked))
                    {
                        if (smoke) { float c = B.Sys.Under.Cover(from, new Vector3(_x[j], MathF.Min(3, top * .5f), _z[j]), false); if (c > 0) q *= 1 - MathF.Min(c, B.Sys.Under.Cover(from, new Vector3(_x[j], top * .9f, _z[j]), false)); }   // 船身没被烟挡着就不用再查桅顶
                        if (q > (held ? .75f : 1) && (held || open || B.Rng(me, Use.SeaLook, j).P((.15f + 1.5f * (q - 1)) * (under ? .5f : 1)))) { by = By.Eye; plain = true; er = MathF.Min(_optE[me], MathF.Max(s.K.RangeErr, _bad[me])) * d; eb = .002f * d; float f = kk * d2 / area; known = f < .35f ? 3 : f < 1.6f ? 2 : 1; }
                    }
                }
            }
            if (radR > 0 && top > 0 && d < rr + 4120 * _rt[j]) { float h = d > rr ? (d - rr) / 4120 : 0, v = 1 - h * h / top; if (v > 0 && d < radR * _rq[j] * MathF.Sqrt(MathF.Sqrt(v)) && Open(me, j, hr, top, ref asked) && (track || open || B.Rng(me, Use.SeaLook, j + 256).P(.6f)) && !(smoke && B.Sys.Under.Cover(new Vector3(x, hr, z), new Vector3(_x[j], top * .7f, _z[j]), true) > .7f)) { by |= By.Radar; float e = MathF.Max(15, _radE[me] * d); if (e < er) { er = e; eb = MathF.Max(10, _radB[me] * d); if (!plain) ev = .1f; } known = Math.Max(known, track && now - k.Since > 600 ? 2 : 1); } }
            if (esm > 0 && _on[j] && d < esm && d < rr + 4120 * MathF.Sqrt(B.Ships[j].Eye.RadarHigh) && Open(me, j, hr, top, ref asked)) { by |= By.Esm; if (.35f * d < er) { er = .35f * d; eb = _esmB[me] * d; ev = 1; } known = Math.Max(known, 2); }   // 一听雷达的型号就知道是哪类船
            bool deep = _dp[j] > 3; if (ear.Any && (deep || ear.Sub) && Hears(ear, s, j, d, heard, was, open, out bool ping)) { by |= By.Sonar; float e = ping ? MathF.Max(10, ear.Err * d) : .3f * d; if (e < er) { er = e; eb = MathF.Max(8, ear.Bear * d); ev = ping ? .25f : .5f; } known = Math.Max(known, 2); if (deep && ping) found = j; }
            if (by == By.None && _plume[j] > 0 && he > 0 && night < .5f && d > re && d < re + 3570 * MathF.Sqrt(_plume[j]) && _ext * d < 2.5f && Open(me, j, he, _plume[j], ref asked) && (held || open || B.Rng(me, Use.SeaLook, j + 512).P(.3f))) { by = By.Eye; er = .2f * d; eb = .01f * d; ev = .6f; known = 1; }   // 海平线后面一柱烟：知道那边有船，看不见船
            if (by != By.None) Put(ref k, me, j, d, dx, dz, by, plain, er, eb, ev, known, deep ? ear.Deep(_dp[j]) : 0);
        }
        if (ear.Ping) _pinged[me] = found >= 0 && _own[me * n + found].Since == now ? found : (now / SeaC.LookEvery + me & 3) == 0 ? found : -2;
    }

    // 记下这一次量到的。眼睛、雷达定的位置当真；声呐、侧向、海平线后面的烟只知道个大概：位置加上一个慢慢变的误差，抓住得越久越准（两个钟点之间平滑过渡，不会一跳一跳）
    void Put(ref Fix k, int row, int j, float d, float dx, float dz, By by, bool plain, float er, float eb, float ev, int known, float de)
    {
        int now = B.Tick; var o = B.Ships[j]; if (now - k.At > 150) { k.Since = now; k.Known = 0; } if (k.First < 0) k.First = now; float hold = 1 / (1 + (now - k.Since) * SeaC.DT / 60), v = o.Way.V, dir = o.P.Dir, px = _x[j], pz = _z[j]; bool deep = _dp[j] > 1; float depth = _dp[j];
        if (!plain && (by & By.Radar) == 0)
        {
            er *= .3f + .7f * hold; eb *= .5f + .5f * hold; ev *= .25f + .75f * hold; de *= .5f + .5f * hold; int span = 300, b = now / span; float u = now % span / (float)span, w = 1 / MathF.Sqrt((1 - u) * (1 - u) + u * u); var r0 = new Rand(B.Seed, b, row * 256 + j, Use.SeaSonar); var r1 = new Rand(B.Seed, b + 1, row * 256 + j, Use.SeaSonar); float G(ref Rand a, ref Rand c) => (a.Gauss() * (1 - u) + c.Gauss() * u) * w; float g1 = G(ref r0, ref r1) * er, g2 = G(ref r0, ref r1) * eb; dir += G(ref r0, ref r1) * ev; v *= MathF.Max(0, 1 + G(ref r0, ref r1) * ev); if (deep) depth = MathF.Max(5, depth + G(ref r0, ref r1) * de);
            float iv = 1 / MathF.Max(1, d); dx *= iv; dz *= iv; px += dx * g1 + dz * g2; pz += dz * g1 - dx * g2; if ((by & (By.Sonar | By.Esm)) == By.Esm) v = 0; if (hold > .7f && known == 1) v *= .5f;
        }
        else de = 1; var (sn, cs) = MathF.SinCos(dir); k.X = px; k.Z = pz; k.Dir = dir; k.V = v; k.Vx = sn * v; k.Vz = cs * v; k.Err = MathF.Sqrt((er * er + eb * eb) * .5f); k.Depth = deep ? depth : 0; k.DErr = deep ? de : 0; k.Sub = deep; k.At = now; if (plain) k.EyeAt = now; k.By = by; k.Known = (byte)Math.Max((int)k.Known, known);
    }

    // ---- 飞机上看：站得高，海平线远；吊放声呐、声呐浮标听水下 ----
    void AirRow(int c)
    {
        int n = _n, r = n + c, home = _carrier[c], now = B.Tick; var h = B.Ships[home]; int t = B.TeamOf(h); float night = B.Env.Night, base0 = 30000 * MathF.Pow(MathF.Max(.1f, h.K.Night), night), kk = Res(base0); bool smoke = B.Clouds.N > 0;
        for (int i = 0; i < B.Planes.N; i++)
        {
            ref var p = ref B.Planes.A[i]; if (p.Home != home || p.Dead || p.S is PlaneS.Deck or PlaneS.Taxi || !B.Due(p.Id, SeaC.LookEvery)) continue; var T = B.Db.Planes[p.Def]; float alt = MathF.Max(2, p.P.Y), re = 3570 * MathF.Sqrt(alt), rr = 4120 * MathF.Sqrt(alt); bool dip = T.DipSonar > 0 && (p.S == PlaneS.Dip || !T.Heli), high = alt > 600 || !B.Map.Any;
            for (int j = 0; j < n; j++)
            {
                if (!_here[j] || _tm[j] == t) continue; float dx = _x[j] - p.P.X, dz = _z[j] - p.P.Z, d2 = dx * dx + dz * dz, d = MathF.Sqrt(d2); ref var k = ref _own[r * n + j]; if (k.At == now && (k.By & By.Eye) != 0) continue; bool held = now - k.At <= 12, plain = false, deep = _dp[j] > 3; By by = By.None; float er = 1e9f, eb = 0, ev = 0; int known = 0;
                if (_top[j] > 0 && d < re + 3570 * _rt[j]) { var o = B.Ships[j]; float area = deep ? _side[j] : _side[j] + o.T.L * o.T.B * .8f, e = d / _bright[j], q = Light(d, dx, dz, ref e) * Seen(e, kk, area); if (q > 1 && (high || !B.Map.Hit(p.P, new Vector3(_x[j], _top[j], _z[j]), out _)) && !(smoke && B.Sys.Under.Cover(p.P, new Vector3(_x[j], 3, _z[j]), false) > .8f) && (held || B.Rng(p.Id, Use.SeaLook, j).P(.2f + (q - 1)))) { by = By.Eye | By.Air; plain = true; er = .05f * d; eb = .01f * d; float f = kk * d2 / area; known = f < .2f ? 3 : f < 1 ? 2 : 1; } }
                if (T.Radar > 0 && _rq[j] > 0 && _top[j] > 0) { float R = MathF.Min(T.Radar * MathF.Min(1.5f, _rq[j]), rr + 4120 * _rt[j]); if (d < R && (high || !B.Map.Hit(p.P, new Vector3(_x[j], _top[j], _z[j]), out _))) { by |= By.Radar | By.Air; er = MathF.Min(er, MathF.Max(60, .01f * d)); eb = .01f * d; known = Math.Max(known, 1); } }
                if (deep && dip) { float R = T.DipSonar * MathF.Pow(MathF.Max(.02f, B.Ships[j].Loud), .4f) * (T.Heli ? 1 : .85f) * Murk(_x[j], _z[j]); if (d < R * (held ? 1.1f : 1) && (held || B.Rng(p.Id, Use.SeaSonar, j).P(.15f * (1.25f - d / R)))) { by |= By.Sonar | By.Air; if (.05f * d < er) { er = MathF.Max(15, .05f * d); eb = .03f * d; ev = .2f; } known = Math.Max(known, 2); } }
                if (by == By.None) continue; Put(ref k, r, j, d, dx, dz, by, plain, er, eb, ev, known, deep ? 10 : 0); k.Err += h.K.Link ? 30 : 250;                              // 飞机自己在哪也有误差：没有数据链时报的方位差二三百米
            }
        }
    }

    // ---- 天上水里的东西哪几队看得见 ----
    void PlaneSeen(int i)
    {
        ref var q = ref B.Planes.A[i]; if (q.Dead || !B.Due(q.Id, SeaC.LookEvery)) return; var T = B.Db.Planes[q.Def]; float s = MathF.Max(6, T.Span); q.Seen = Spot(q.P, s * s * .12f * (q.Lead ? 2 : 1), T.Rcs, B.Fac[q.Fac].Team, q.Seen, q.S is PlaneS.Deck or PlaneS.Taxi);
    }
    void MslSeen(int i) { ref var q = ref B.Msls.A[i]; if (q.Dead || !B.Due(q.Id, 5)) return; var T = B.Db.Msls[q.Def]; q.Seen = Spot(q.P, q.Stage == 0 ? 12 : 2.5f, T.Rcs, B.Fac[q.Fac].Team, q.Seen, false); }
    // 小东西：area 侧影平方米，rcs 回波平方米。每队只要有一条船看见就算
    byte Spot(Vector3 p, float area, float rcs, int team, byte was, bool deck)
    {
        int all = (1 << B.Teams) - 1, m = 1 << team; float rt = MathF.Sqrt(MathF.Max(.5f, p.Y)), rq = MathF.Pow(MathF.Max(.001f, rcs) / Fighter, .25f); if (deck) return (byte)m;                                                     // 停在甲板上的跟着船看，不单独算
        for (int j = 0; j < _n && m != all; j++)
        {
            int t = _tm[j]; if (!_here[j] || (m >> t & 1) != 0) continue; var s = B.Ships[j]; if (!s.Fights || s.Sub.Depth > 1) continue; float dx = p.X - _x[j], dz = p.Z - _z[j], d2 = dx * dx + dz * dz, keep = (was >> t & 1) != 0 ? 1.1f : 1, d = MathF.Sqrt(d2) / keep; bool hit = false;
            if (_airR[j] > 0 && s.Eye.RadarOn && d < _airR[j] * rq && d < 4120 * (MathF.Sqrt(s.Eye.RadarHigh) + rt)) hit = true;
            if (!hit && d < 30000 && d < 3570 * (MathF.Sqrt(s.Eye.High) + rt)) { float e = d; hit = Light(d, dx, dz, ref e) * Seen(e, _kf[j], area) > 1.5f; }
            if (hit && (!B.Map.Any || p.Y > B.Map.Max || !B.Map.Hit(new Vector3(_x[j], s.Eye.High, _z[j]), p, out _))) m |= 1 << t;
        }
        return (byte)m;
    }

    // 看不看得见冲过来的鱼雷：每条船对每条雷只有一次机会，看命（人越熟练越容易；眼前刚放出来的来不及；没有气泡的难一半）
    public static float WakeP(SeaShip s, bool wake, float run0) => MathF.Min(.97f, s.K.N.Watch * (run0 < 1000 ? .40f : s.T.Dd ? .9f : .78f) * (.6f + .4f * M0.Clamp01(s.K.Skill)) * (wake ? 1 : .5f));
    float WakeR => 1700 * M0.Mix(1, .35f, B.Env.Night) * M0.Clamp01(B.Env.Vis / 3000);
    bool Notice(SeaShip s, ref Torp q, float d) => !s.Under && d < WakeR && q.P.Y > -9 && new Rand(B.Seed, 0, q.Id, Use.SeaLook, s.Id).P(WakeP(s, q.Wake, q.Far)) || _pas[s.Id] > 0 && d < _pas[s.Id] * .8f * (1 - .6f * Fast(s)) && new Rand(B.Seed, 1, q.Id, Use.SeaLook, s.Id).P(.7f);     // 听音器也听得见雷的螺旋桨，自己跑得快就听不见
    // 自己船有没有危险：看见的雷里，按两边现在的航向航速推，一分多钟内会擦着船身过去的，最早的那一条
    void Warn(SeaShip s)
    {
        s.WarnId = -1; float bt = 80; var a = B.Torps; if (a.N == 0) return; int t = B.TeamOf(s); for (int i = 0; i < a.N; i++)
        {
            ref var q = ref a.A[i]; if (q.Dead || B.Fac[q.Fac].Team == t || q.Speed <= 0) continue; float dx = q.P.X - s.P.X, dz = q.P.Z - s.P.Z, d2 = dx * dx + dz * dz; if (d2 > 3000 * 3000) continue; float d = MathF.Sqrt(d2); if (!Notice(s, ref q, d)) continue;
            float vx = q.V.X - s.Vel.X, vz = q.V.Z - s.Vel.Z, vv = MathF.Max(1, vx * vx + vz * vz), tc = -(dx * vx + dz * vz) / vv; if (tc <= 0 || tc >= bt) continue; float mx = dx + vx * tc, mz = dz + vz * tc, miss = MathF.Sqrt(mx * mx + mz * mz); if (miss > s.T.L * .55f + 70 && !q.Homing) continue; bt = tc; s.WarnId = q.Id; s.WarnDir = q.Dir; s.WarnT = tc; s.WarnMiss = miss;
        }
    }
    // 顺着雷迹往回找：放雷的那条船本来谁也没看见，现在知道它刚才大概在哪。海面上没有船，那就是潜艇
    void Track(SeaShip s, int t, ref Torp q)
    {
        if ((uint)q.Ship >= _n || B.TeamOf(B.Ships[q.Ship]) == t || !B.Ships[q.Ship].Here) return; ref var c = ref B.Of(t, q.Ship); if (c.At >= 0 && B.Tick - c.At < 100) return; ref var k = ref _own[s.Id * _n + q.Ship]; var r = B.Rng(q.Id, Use.SeaLook, 900 + t); float e = 50 + .08f * q.Run; bool deep = B.Ships[q.Ship].Sub.Depth > 3;
        if (k.First < 0) k.First = B.Tick; k.Since = k.At = B.Tick; k.X = q.X0 + e * r.Gauss(); k.Z = q.Z0 + e * r.Gauss(); k.V = k.Vx = k.Vz = 0; k.Dir = q.Dir; k.Err = e + 2 * q.T; k.By = By.Eye; k.Known = Math.Max(k.Known, (byte)1); k.Sub = deep; k.Depth = deep ? 14 : 0; k.DErr = deep ? 20 : 0; Join(s.Id, s.Id, t, q.Ship);
    }
    // 直升机把声呐吊进水里，每四秒响一下：声音从吊着的地方发出来，B 是这一下听到了谁
    void Dips()
    {
        foreach (ref var q in B.Planes.Span)
        {
            if (q.Dead || q.S != PlaneS.Dip || (B.Tick + q.Id * 7) % 40 != 0 || B.Db.Planes[q.Def].DipSonar <= 0) continue; int c = Array.IndexOf(_carrier, q.Home); if (c < 0) continue; int row = (_n + c) * _n, who = -1; float bd = 1e18f; for (int j = 0; j < _n; j++) { ref var k = ref _own[row + j]; if (!k.Sub || (k.By & By.Sonar) == 0 || k.At == Never || B.Tick - k.At > 40) continue; float dx = k.X - q.P.X, dz = k.Z - q.P.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; who = j; } }
            B.Say(EvT.Ping, new Vector3(q.P.X, -30, q.P.Z), q.Home, who, q.Id, 1, fac: q.Fac);
        }
    }
    void Items()
    {
        foreach (ref var q in B.Planes.Span) if (q.Seen == 0) q.Seen = (byte)(1 << B.Fac[q.Fac].Team); foreach (ref var q in B.Msls.Span) if (q.Seen == 0) q.Seen = (byte)(1 << B.Fac[q.Fac].Team); if (B.Planes.N > 0) B.Par(B.Planes.N, _planeDo, 8); if (B.Msls.N > 0) B.Par(B.Msls.N, _mslDo, 8); Span<int> id = stackalloc int[96]; if (_ca > 0) Dips();
        foreach (ref var q in B.Torps.Span)
        {
            int own = B.Fac[q.Fac].Team; q.Seen |= (byte)(1 << own); if (q.Dead || !B.Due(q.Id, SeaC.LookEvery)) continue; int k = B.Near(q.P.X, q.P.Z, 3000, id); for (int i = 0; i < k; i++) { var s = B.Ships[id[i]]; int t = B.TeamOf(s); if ((q.Seen >> t & 1) != 0 || !s.Fights) continue; if (Notice(s, ref q, SeaM.Dist(s.P.X, s.P.Z, q.P.X, q.P.Z))) { q.Seen |= (byte)(1 << t); Track(s, t, ref q); } }
        }
        // 水雷沉在水里几米，走到跟前、风平浪静才看得见；有主动声呐又走得慢的能提前探到
        foreach (ref var q in B.Mines.Span)
        {
            q.Seen |= (byte)(1 << B.Fac[q.Fac].Team); if (q.Dead || !B.Due(q.Id, 20)) continue; int k = B.Near(q.P.X, q.P.Z, 500, id); for (int i = 0; i < k; i++) { var s = B.Ships[id[i]]; int t = B.TeamOf(s); if ((q.Seen >> t & 1) != 0 || !s.Fights) continue; float d = SeaM.Dist(s.P.X, s.P.Z, q.P.X, q.P.Z); if (d < 100 && q.P.Y > -5 && B.Env.Night < .5f && B.Env.Waves.Hs < 1.5f && B.Rng(q.Id, Use.SeaMine, s.Id).P(.15f) || _act[s.Id] > 0 && s.Eye.SonarOn && d < _act[s.Id] * .15f && s.Way.V < 8 && B.Rng(q.Id, Use.SeaMine, s.Id + 256).P(.2f)) q.Seen |= (byte)(1 << t); }
        }
    }
}
