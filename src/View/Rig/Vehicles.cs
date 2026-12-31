using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 坦克、装甲车、自行火炮：车身贴地、悬挂起伏、履带、轮子、炮塔、后坐、车长和敞篷车上的人、残骸
public sealed partial class RigPart
{
    sealed class VehState
    {
        public RigView V; public VehDef D; public string Nat, Crew; public float Seed, Y, P, R, X, Z, A, St, V0, Sp, Sr, Vp, Vr, Burn, Mud = .5f, Hatch = 1, Look, Rec0 = -99; public bool Init, Left, Tossed; public M34 M, T0, T1; public float TossH, TossD; public JsonElement Sv; public (float x, float y, float z, float r, int k)? Hat; public bool HatTur; public readonly List<Scar> Marks = []; public (bool big, float rec)[] Gun; public float[] Seen = new float[8];
    }

    VehState MakeVeh(int un, string key)
    {
        var u = _s.Units[un]; string nat = Nat(u.K), full = $"v/{key}/{PaintOf(key, nat)}"; var v = View(full); if (v == null) return null; var st = new VehState { V = v, D = _s.Db.Veh[key], Nat = nat, Crew = u.K.Crew, Seed = Fr(un * .137f + .11f) }; if (v.M.Json.TryGetProperty("SV", out var sv)) st.Sv = sv;
        // 车长的舱口：先找指挥塔，再找圆盖、方盖
        var ht = RigLib.Tables.GetProperty("HT"); st.HatTur = v.M.Find(Bone.Tur) >= 0; if (ht.TryGetProperty(key + (st.HatTur ? "/tur" : "/hull"), out var L)) foreach (var h in L.EnumerateArray()) { int k = h[4].GetInt32(); if (!st.HatTur && k != 2) continue; if (st.Hat == null || k == 2 && st.Hat.Value.k != 2) st.Hat = (h[0].GetSingle(), h[1].GetSingle(), h[2].GetSingle(), h[3].GetSingle(), k); }
        st.Gun = st.D.W.Select(w => (w.K == 'g' && (w.Gun?.Cal ?? w.Cal) >= 37, w.K == 'g' ? Math.Clamp((w.Gun?.Cal ?? MathF.Max(w.Cal, 20)) * .0036f, .05f, .34f) : 0)).ToArray(); return st;
    }

    // 车身架在地面上：两条履带各取七个点的上包络，壕沟窄就架过去。返回高度、俯仰、侧倾
    (float y, float p, float r) Ride(float x, float z, float a, float len, float wid)
    {
        const int N = 7; float sa = MathF.Sin(a), ca = MathF.Cos(a); Span<float> f = stackalloc float[N], h = stackalloc float[N]; float yl = 0, kl = 0, yr = 0, kr = 0;
        for (int q = 0; q < 2; q++)
        {
            float o = (q == 0 ? 1 : -1) * wid * .42f; for (int i = 0; i < N; i++) { f[i] = (i / (N - 1f) - .5f) * len * .8f; h[i] = Y(x + sa * f[i] + ca * o, z + ca * f[i] - sa * o); } float b = -1e9f, s = 0;
            for (int i = 0; i <= 3; i++) for (int j = 3; j < N; j++) { if (i == j) { if (h[i] > b) { b = h[i]; s = 0; } continue; } float k = (h[j] - h[i]) / (f[j] - f[i]), y = h[i] - f[i] * k; if (y > b) { b = y; s = k; } } if (q == 0) { yl = b; kl = s; } else { yr = b; kr = s; }
        }
        return ((yl + yr) / 2, MathF.Atan((kl + kr) / 2), MathF.Atan((yl - yr) / (wid * .84f)));
    }

    void Vehicles()
    {
        var A = CollectionsMarshal.AsSpan(_s.A.Vehs); var B = CollectionsMarshal.AsSpan(_s.B.Vehs); for (int i = 0; i < B.Length; i++)
        {
            ref var b = ref B[i]; ref var a = ref (i < A.Length && A[i].Un == b.Un ? ref A[i] : ref b); if (b.Key == null || !_s.Shown(b.Un)) continue; var st = _veh[b.Un] ??= MakeVeh(b.Un, b.Key); if (st == null) continue;
            if (b.Dead && _now >= b.DeadT) Wreck(st, b); else Drive(st, a, b);
        }
    }

    static bool Broken(byte t) => t >= 2;

    void Drive(VehState st, in VSnap a, in VSnap b)
    {
        float X = Lerp(a.X, b.X), Z = Lerp(a.Z, b.Z), A = LerpA(a.Dir, b.Dir), dt = _dt, k = 1 - MathF.Exp(-dt * 7); var D = st.D; var M = st.V.M; var h = Ride(X, Z, A, D.Len, D.Wid); float sy = Lerp(a.Y, b.Y); if (sy - h.y > 1.2f || h.y - sy > 2.5f) h = (sy, Lerp(a.Pitch, b.Pitch), Lerp(a.Roll, b.Roll)); // 在桥上、船上、半空：听模拟的
        if (!st.Init || MathF.Abs(X - st.X) + MathF.Abs(Z - st.Z) > 6 || MathF.Abs(h.y - st.Y) > 4) { st.Init = true; (st.Y, st.P, st.R) = h; st.X = X; st.Z = Z; st.A = A; st.V0 = b.Sp; } st.Y += (h.y - st.Y) * k; st.P += Wrap(h.p - st.P) * k * .8f; st.R += Wrap(h.r - st.R) * k * .8f;
        float mv = (X - st.X) * MathF.Sin(A) + (Z - st.Z) * MathF.Cos(A), da = Wrap(A - st.A); if (dt > 0) { float w = MathF.Abs(mv) > .0005f ? Math.Clamp(MathF.Atan2(da * D.Len * .62f * MathF.Sign(mv), MathF.Abs(mv)), -.5f, .5f) : st.St; st.St += (w - st.St) * MathF.Min(1, dt * 5); } st.X = X; st.Z = Z; st.A = A;
        bool bl = Broken(b.TrackL), br = Broken(b.TrackR), whl = D.Whl && !D.Trk; float sink = whl && (bl || br) ? 1 : 0, speed = Lerp(a.Sp, b.Sp);
        // 悬挂：刹车点头、起步抬头、开炮往后坐，都是一根弹簧
        if (dt > 0)
        {
            float acc = Math.Clamp((speed - st.V0) / dt, -5, 5); st.V0 = speed; float soft = D.W2 || D.Cw ? 1 : .35f; for (int w = 0; w < st.Gun.Length && w < 8; w++) { float t = _now >= b.ShotT[w] ? b.ShotT[w] : a.ShotT[w]; if (t > st.Seen[w] && _now - t < .3f && st.Gun[w].big) { float g = Wrap(a.Tur[w]), q = st.Gun[w].rec * soft * Math.Clamp(26 / MathF.Max(6, D.Wt), .5f, 1.6f); st.Vp += MathF.Cos(g) * q * 2.1f; st.Vr += -MathF.Sin(g) * q * 2.6f; } st.Seen[w] = MathF.Max(st.Seen[w], t); }
            for (float r = dt; r > 0; r -= .01f) { float e = MathF.Min(r, .01f); st.Vp += (-60 * (st.Sp - acc * .0055f * soft) - 7 * st.Vp) * e; st.Vr += (-60 * st.Sr - 7 * st.Vr) * e; st.Sp += st.Vp * e; st.Sr += st.Vr * e; } st.Sp = Math.Clamp(st.Sp, -.06f, .06f); st.Sr = Math.Clamp(st.Sr, -.06f, .06f);
        }
        float jl = b.Immobile && MathF.Abs(speed) < .05f && b.Hp < .5f ? 0 : (.0025f + .004f * MathF.Min(1, MathF.Abs(speed) * .3f)) * MathF.Sin(_now * 41 + b.Un), soot = Math.Clamp(MathF.Max((1 - b.Hp) * .22f, b.Soot * .4f), 0, .25f) + (b.Burning ? .3f : 0); st.Burn += (soot - st.Burn) * MathF.Min(1, dt * .8f);
        var m = M34.Pose(X, st.Y - M.Foot - .025f - sink * .05f, Z, A, st.P - sink * .025f, st.R + sink * ((bl ? -1 : 0) + (br ? 1 : 0)) * .075f); st.M = m; var H = M34.At(0, .7f, 0) * M34.Pose(0, jl, 0, 0, st.Sp, st.Sr) * M34.At(0, -.7f, 0); float ang0 = Wrap(a.Tur[0]) + Wrap(b.Tur[0] - a.Tur[0]) * _s.Al; var tm = H; int ti = M.Find(Bone.Tur); if (ti >= 0) tm = H * M.Bones[ti].Rest * M34.Pose(0, 0, 0, ang0);
        float ol = Lerp(a.OdoL, b.OdoL), or = Lerp(a.OdoR, b.OdoR), ps = M.PlateSign; if (Put(st.V, m, st.Burn, st.Mud + (_s.Rain > 0 ? .25f : 0), st.Seed, ps * ol / M.Step, ps * or / M.Step, ps * MathF.Min(.012f, MathF.Abs(speed) * .003f), out var bo))
        {
            for (int q = 0; q < bo.Length; q++)
            {
                ref var B = ref M.Bones[q]; switch (B.K)
                {
                    case Bone.Hull: bo[q] = H; break;
                    case Bone.TrackL: bo[q] = bl ? default : M34.Id; break;
                    case Bone.TrackR: bo[q] = br ? default : M34.Id; break;
                    case Bone.BrokenL: bo[q] = bl ? M34.Id : default; break;
                    case Bone.BrokenR: bo[q] = br ? M34.Id : default; break;
                    case Bone.Axle: bo[q] = B.Rest * M34.Pose(0, 0, 0, 0, -(B.Side > 0 ? ol : or) / B.R); break;
                    case Bone.Tyre: Tyre(ref bo[q], B, m, B.Side > 0 ? ol : or, st.St, B.I == 0 && (B.Side > 0 ? bl : br)); break;
                    case Bone.Tur: { float t = ang0; if (B.I > 0) for (int g = 0; g < M.Bones.Length; g++) if (M.Bones[g].K == Bone.Gun && M.Bones[g].On == B.I) { int w = M.Bones[g].I; t = Wrap(a.Tur[w]) + Wrap(b.Tur[w] - a.Tur[w]) * _s.Al; break; } bo[q] = H * B.Rest * M34.Pose(0, 0, 0, t); break; }
                    case Bone.Gun:
                        {
                            int w = B.I; float t = B.On >= 0 ? 0 : Wrap(a.Tur[w]) + Wrap(b.Tur[w] - a.Tur[w]) * _s.Al, el = Lerp(a.El[w], b.El[w]), sh = _now >= b.ShotT[w] ? b.ShotT[w] : a.ShotT[w], e = _now - sh, rec = 0, jx = 0; if (e >= 0 && w < st.Gun.Length) { if (st.Gun[w].rec > 0) rec = e < .05f ? st.Gun[w].rec * e / .05f : e < .6f ? st.Gun[w].rec * (1 - Sm((e - .05f) / .55f)) : 0; else if (e < .25f) { rec = .012f * (.5f + .5f * MathF.Sin(_now * 97)); jx = .004f * MathF.Sin(_now * 83); } }
                            var par = B.On >= 0 ? (B.On == 0 ? tm : H * M.Bones[M.Find(Bone.Tur, 0, B.On)].Rest * M34.Pose(0, 0, 0, Wrap(b.Tur[w]))) : H; bo[q] = par * B.Loc * M34.Pose(jx, 0, 0, t, el) * M34.At(0, 0, -rec); break;
                        }
                }
            }
            DrawMarks(st, m, M, bo);
        }
        float dist = m.O.DistanceTo(_s.Eye); if (dist < 420 * _s.Q.Far * _s.Fovk && _s.Sees(m.O, D.Len)) Crew(st, a, b, m, m * H, m * tm, ti >= 0, A, ang0, dt);
    }

    // 轮式车的轮子：前轮转向，右边的转了半圈；打掉的那只躺在旁边
    void Tyre(ref M34 o, in RBone B, in M34 m, float odo, float st, bool off)
    {
        if (off) { o = M34.Pose(B.Side * (MathF.Abs(B.Rest.Ox) + .62f), .13f, B.Rest.Oz + .35f, .4f, 0, MathF.PI / 2 * B.Side); return; }
        var w = m.Pt(B.Rest.Ox, 0, B.Rest.Oz); float dy = Math.Clamp(Y(w.X, w.Z) - w.Y, -.09f, .09f); o = M34.Pose(B.Rest.Ox, B.Rest.Oy + dy, B.Rest.Oz, (B.I == 0 ? st : 0) + (B.Side < 0 ? MathF.PI : 0)) * M34.Pose(0, 0, 0, 0, -B.Side * odo / B.R);
    }

    // ---------- 残骸：烧黑、下沉、掀掉的炮塔 ----------
    void Wreck(VehState st, in VSnap b)
    {
        float age = _now - b.DeadT; var D = st.D; var M = st.V.M;
        // 抛塔只认模拟记录的时刻。换画质、晚看到和刚掀飞时都能复原，泄爆板单独喷火不会抛塔。
        bool blown = b.TossT >= 0 && _now >= b.TossT;
        if (!st.Init)
        {
            st.Init = true; var h = Ride(b.X, b.Z, b.Dir, D.Len, D.Wid);
            (st.Y, st.P, st.R) = b.Y - h.y > 1.2f || h.y - b.Y > 2.5f ? (b.Y, b.Pitch, b.Roll) : h;
        }
        float set = Sm(age / 1.2f), sg = (b.Un & 1) == 0 ? .05f : -.05f; var m = M34.Pose(b.X, st.Y - M.Foot - .025f - .08f * set, b.Z, b.Dir, st.P + .03f * set, st.R + sg * set); st.M = m; st.X = b.X; st.Z = b.Z;
        // 烧毁后熄火仍保留 FireT 和积炭。普通弃车、车组阵亡仅保留命中留下的轻度污痕。
        st.Burn = blown ? 1 : b.Burning || b.FireT >= 0 ? .70f + b.Soot * .30f : b.Soot * .4f;
        int ti = M.Find(Bone.Tur); M34 tw = default; bool own = false;
        if (blown && ti >= 0) { tw = Toss(st, b, m, ti); own = true; }
        if (!Put(st.V, m, st.Burn, st.Mud, st.Seed, M.PlateSign * b.OdoL / M.Step, M.PlateSign * b.OdoR / M.Step, 0, out var bo, pad: own ? tw.O.DistanceTo(m.O) : 0)) return; var inv = m.Inv();
        for (int q = 0; q < bo.Length; q++)
        {
            ref var B = ref M.Bones[q]; bool bl = Broken(b.TrackL), br = Broken(b.TrackR); switch (B.K)
            {
                case Bone.Hull: bo[q] = M34.Id; break;
                case Bone.TrackL: bo[q] = bl ? default : M34.Id; break;
                case Bone.TrackR: bo[q] = br ? default : M34.Id; break;
                case Bone.BrokenL: bo[q] = bl ? M34.Id : default; break;
                case Bone.BrokenR: bo[q] = br ? M34.Id : default; break;
                case Bone.Axle: bo[q] = B.Rest * M34.Pose(0, 0, 0, 0, -(B.Side > 0 ? b.OdoL : b.OdoR) / B.R); break;
                case Bone.Tyre: Tyre(ref bo[q], B, m, B.Side > 0 ? b.OdoL : b.OdoR, .2f, B.I == 0 && (B.Side > 0 ? bl : br)); break;
                case Bone.Tur: bo[q] = own && B.I == 0 ? inv * tw : B.Rest * M34.Pose(0, 0, 0, b.Tur[0]); break;
                case Bone.Gun: { float el = blown ? 0 : -.05f - .06f * Sm(age); var par = B.On >= 0 ? own && B.On == 0 ? inv * tw : M.Bones[M.Find(Bone.Tur, 0, B.On)].Rest * M34.Pose(0, 0, 0, b.Tur[B.I]) : M34.Id; bo[q] = par * B.Loc * M34.Pose(0, 0, 0, B.On >= 0 ? 0 : b.Tur[B.I], el); break; }
            }
        }
        if (own) { var r = M.Bones[ti].Rest; One("p/rng/", m * M34.At(r.Ox, r.Oy + .012f, r.Oz).Scaled(MathF.Max(.4f, M.TurR * .78f)), .2f, st.Burn, 0); } DrawMarks(st, m, M, bo);
    }
    // 弹药殉爆：炮塔翻着跟头飞出去，多半底朝天落在车旁
    M34 Toss(VehState st, in VSnap b, in M34 m, int ti)
    {
        var M = st.V.M; float rn = Fr(b.Un * .731f + .13f), r2 = Fr(b.Un * .417f + .6f); if (!st.Tossed)
        {
            st.Tossed = true; st.T0 = m * M.Bones[ti].Rest * M34.Pose(0, 0, 0, b.Tur[0]); float o = (r2 < .5f ? 1 : -1) * (1.1f + rn * 1.6f), q = b.Dir + o, tr = M.TurR, d = MathF.Min((st.D.Wid / 2 + tr) / MathF.Max(.01f, MathF.Abs(MathF.Sin(o))), (st.D.Len / 2 + tr) / MathF.Max(.01f, MathF.Abs(MathF.Cos(o)))) + .15f + rn * 1.6f, x = b.X + MathF.Sin(q) * d, z = b.Z + MathF.Cos(q) * d; bool up = r2 > .35f;
            // 倒扣时由炮塔装甲顶支撑，不能让天线、舱顶机枪的最高点把整个炮塔撑在空中。
            var towers = VehType.Of(st.D.Key).U;
            float roof = towers.Length > 0 ? MathF.Min(M.TurH, towers[0].Box.Y1) : M.TurH;
            float yaw = q + (Fr(rn * 7.3f + .2f) - .5f) * 2.6f, pitch = up ? .10f * (rn - .5f) : .16f;
            float roll = up ? MathF.PI * (.97f + .05f * rn) : .22f * (rn < .5f ? 1 : -1);
            var rot = M34.Pose(x, 0, z, yaw, pitch, roll);
            float height = -1e9f, radius = (towers.Length > 0 ? towers[0].Hw : tr) * .55f;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
            {
                var p = rot.Pt(i * radius, up ? roof : 0, j * radius);
                height = MathF.Max(height, Y(p.X, p.Z) - p.Y);
            }
            st.T1 = new M34 { Ox = x, Oz = z, Oy = height - .03f, Xx = yaw, Yx = pitch, Zx = roll }; st.TossH = 3.2f + rn * 4.2f; st.TossD = 1.5f + rn * .6f; // T1 里 Xx Yx Zx 存的是落地时的航向、俯仰、侧倾
        }
        float f = Math.Clamp((_now - b.TossT) / st.TossD, 0, 1), h0 = st.T0.Yaw, s = MathF.Sin(f * MathF.PI); return M34.Pose(st.T0.Ox + (st.T1.Ox - st.T0.Ox) * f, st.T0.Oy + (st.T1.Oy - st.T0.Oy) * f + st.TossH * 4 * f * (1 - f), st.T0.Oz + (st.T1.Oz - st.T0.Oz) * f, h0 + (st.T1.Xx - h0) * f, st.T1.Yx * f + s * .7f, st.T1.Zx * f);
    }

    // ---------- 车上的人 ----------
    void Man(in M34 m, string kind, string clip, float t, float seed, int un, byte cut = 0, string set = "wwi") => Seats.Add(new Seat { M = m, Kind = kind, Set = set, Clip = clip, T = t, Look = seed, Scale = .955f + .085f * seed, Un = un, Cut = cut });
    // 只留航向和倾斜，去掉缩放；人站在 (x,y,z)
    static M34 Stand(in M34 m, float x, float y, float z, float h) => m * M34.Pose(x, y, z, h);

    void Crew(VehState st, in VSnap a, in VSnap b, in M34 m, in M34 hull, in M34 tur, bool hasT, float A, float ang0, float dt)
    {
        if (st.Crew == null || st.Left) return; var u = _s.B.U[b.Un]; int n = 0;
        if (st.Sv.ValueKind == JsonValueKind.Array) foreach (var q in st.Sv.EnumerateArray())
            {
                int i = n++; if (q.ValueKind != JsonValueKind.Array) continue; var c = q[0].GetString(); float rn = Fr(b.Un * .377f + i * .619f), t = _now + rn * 7;
                if (c == "mg") { int w = q[1].GetInt32(); int g = st.V.M.Find(Bone.Gun, 0, w); if (g < 0) continue; var L = st.V.M.Bones[g].Loc; float an = LerpA(a.Tur[w], b.Tur[w]); bool f = _now - b.ShotT[w] is >= 0 and < .45f; Man(Stand(hull, L.Ox - MathF.Sin(an) * .66f, L.Oy - 1.12f, L.Oz - MathF.Cos(an) * .66f, an), st.Crew, f ? "mgSF" : "mgS", t, rn, b.Un); continue; }
                bool on = q.GetArrayLength() > 5 && q[5].GetInt32() != 0 && hasT; float x = q[1].GetSingle(), y = q[2].GetSingle(), z = q[3].GetSingle(), h = q[4].GetSingle(); if (c == "ld") { float e = _now - b.ShotT[0]; bool f = e is >= 0 and < 3.6f; c = f ? "gsh" : "mgT"; if (f) t = e; } Man(Stand(on ? tur : hull, x, y, z, h), st.Crew, c, t, rn, b.Un);
            }
        if (st.Hat is not { } H) return; bool want = !(u.Danger || u.Sup > 25 || _now - u.LastHit < 12); st.Hatch = Math.Clamp(st.Hatch + (want ? .9f : -1.6f) * dt, 0, 1); if (st.Hatch <= .02f) return; var T = st.HatTur ? tur : hull;
        One((H.k != 0 ? "p/hch/" : "p/hcq/") + st.Nat, (T * M34.At(H.x, H.y + .002f, H.z)).Scaled(H.r * (H.k == 2 ? .86f : H.k != 0 ? .92f : .9f)), .3f, st.Burn, 0); float wl = .7f * MathF.Sin(_now * .23f + b.Un) * MathF.Sin(_now * .11f + st.Seed * 9);
        if (u.Tgt >= 0 && u.Tgt < _s.B.U.Length) { ref var e = ref _s.B.U[u.Tgt]; wl = Math.Clamp(Wrap(MathF.Atan2(e.X - m.Ox, e.Z - m.Oz) - A - (st.HatTur ? ang0 : 0)), -1, 1); } st.Look += (wl - st.Look) * MathF.Min(1, dt * 1.4f);
        Man(Stand(T, H.x, H.y + .28f - 1.45f - (1 - Sm(st.Hatch)) * .62f, H.z - .02f, st.Look), st.Crew, "mgS", _now + st.Seed * 5, st.Seed, b.Un, 2);
        if ((Broken(b.TrackL) || Broken(b.TrackR)) && MathF.Abs(b.Sp) < .05f && !u.Danger) for (int q = 0; q < 2; q++) { int s = Broken(b.TrackL) ? 1 : -1; float w = st.D.Wid / 2 + .62f; var p = m.Pt(s * w, 0, q == 1 ? -.9f : .75f); Man(M34.Pose(p.X, Y(p.X, p.Z), p.Z, A - s * MathF.PI / 2 + (q == 1 ? .35f : -.25f)), st.Crew, q == 1 ? "gbr" : "mgL", _now + q * 2, Fr(b.Un * .61f + q * .37f), b.Un); } // 下车接履带的两个人
    }

    // 第 i 件武器的炮口在哪、朝哪；给炮口焰和烟用。没画过这辆车时返回 false
    public bool Muzzle(int un, int gun, out Vector3 p, out Vector3 d)
    {
        p = d = default; if (_s == null || un < 0 || un >= _veh.Length || _veh[un] is not { Init: true } st) return false; ref var q = ref _s.B.U[un]; if (q.Veh < 0) return false; var b = _s.B.Vehs[q.Veh]; var M = st.V.M; int g = M.Find(Bone.Gun, 0, gun); if (g < 0 || gun > 7) return false; ref var B = ref M.Bones[g];
        var par = B.On >= 0 ? M.Bones[M.Find(Bone.Tur, 0, B.On)].Rest * M34.Pose(0, 0, 0, b.Tur[B.On == 0 ? 0 : gun]) : M34.Id; var m = st.M * par * B.Loc * M34.Pose(0, 0, 0, B.On >= 0 ? 0 : b.Tur[gun], b.El[gun]); p = m.Pt(0, 0, M.Hi2 == null ? .5f : M.Hi2[g].Z); d = m.Fwd; return true;
    }
}
