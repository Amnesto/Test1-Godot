using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 飞机、直升机、飞着的弹。PSnap.R 是坡度，向左压为正（和模拟里转弯的方向一致）；Rotor 是转速，1 为正常
public sealed partial class RigPart
{
    sealed class Plane1 { public bool Init; public float Spin, Ramp, Seed, Burn; public uint Cut; public Vector3 At, Vel; }
    sealed class AirState { public string Key, Crew; public RigView V, X; public AirDef D; public readonly List<Plane1> P = []; public (string s, Vector3 p, float k)[] Racks; }
    struct Piece1 { public RigView V; public int Bone; public Vector3 P, V0; public Quaternion Q; public Vector3 W, C; public float Vt, T0, Burn, Seed, Ref; public bool Rest; }
    readonly List<Piece1> _pieces = [];

    // 机翼下火箭弹的位置（两边对称）；炸弹架的位置在 tables.json 的 RACK
    static readonly Dictionary<string, float[][]> Rkp = new() { ["typ"] = [[3.0f, -.62f, .5f], [3.4f, -.58f, .5f], [3.8f, -.54f, .5f], [4.2f, -.50f, .5f]], ["p47"] = [[4.3f, -.36f, .5f], [4.65f, -.33f, .5f], [5.0f, -.30f, .5f]], ["il2"] = [[3.5f, -.60f, .6f], [3.8f, -.57f, .6f], [4.1f, -.54f, .6f], [4.4f, -.51f, .6f]] };
    static IEnumerable<string> Stores(string ac) { var r = GameDb.Get.Air[ac].Raw; if (r.TryGetProperty("bomb", out var b) && b.ValueKind == JsonValueKind.Array) yield return "bomb"; if (Rkp.ContainsKey(J.S(r, "rackModel") ?? ac)) yield return "rkA"; foreach (var n in new[] { "msl", "aam", "agm" }) if (r.TryGetProperty(n, out var m) && m.ValueKind == JsonValueKind.Array && GameDb.Get.Msl.TryGetValue(m[0].GetString(), out var q) && RigLib.IsShell(q.S)) yield return q.S; }

    AirState MakeAir(int un, string key)
    {
        var v = View("a/" + key); if (v == null) return null; var u = _s.Units[un]; var st = new AirState { Key = key, V = v, D = _s.Db.Air[key], Crew = u.K.Pilot ?? u.K.Crew }; if (_wait.ContainsKey("x/" + key)) st.X = View("x/" + key); var R = new List<(string, Vector3, float)>();
        var rack = J.S(st.D.Raw, "rackModel") ?? key;
        int count = J.I(st.D.Raw, "external");
        for (int i = 0; i < count; i++) R.Add(("s/bomb", Stage.G(AirType.Store(i)), 1.25f));
        if (st.D.Raw.TryGetProperty("bomb", out var b) && b.ValueKind == JsonValueKind.Array && !J.B(st.D.Raw, "bay"))
        {
            float sc = Math.Clamp(MathF.Pow(b[0].GetSingle() / 11, .33f) * .62f, .5f, 1.25f);
            // 采用机体包中与翼面和挂架同坐标的挂点。早期模型沿用共用表。
            if (v.M.Json.TryGetProperty("rack", out var rk) || RigLib.Tables.GetProperty("RACK").TryGetProperty(rack, out rk))
                foreach (var q in rk.EnumerateArray()) for (int s = 1; s >= -1; s -= 2)
                    R.Add(("s/bomb", new Vector3(q[0].GetSingle() * s, q[1].GetSingle(), q[2].GetSingle()), sc));
            else if (!st.D.W2) foreach (float x in new[] { 1.4f, 1.0f }) for (int s = 1; s >= -1; s -= 2)
                R.Add(("s/bomb", new Vector3(x * s, -.66f, .5f), sc));
        }
        if (Rkp.TryGetValue(rack, out var kp)) foreach (var q in kp) for (int s = 1; s >= -1; s -= 2) R.Add(("s/rkA", new Vector3(q[0] * s, q[1], q[2]), 1)); st.Racks = R.ToArray(); return st;
    }

    void Planes()
    {
        var A = CollectionsMarshal.AsSpan(_s.A.Planes); var B = CollectionsMarshal.AsSpan(_s.B.Planes); for (int i = 0; i < B.Length; i++) { ref var b = ref B[i]; ref var a = ref (i < A.Length && A[i].Un == b.Un && A[i].I == b.I ? ref A[i] : ref b); if (b.Key == null || b.Gone || !_s.Shown(b.Un)) continue; var st = _air[b.Un] ??= MakeAir(b.Un, b.Key); if (st == null) continue; while (st.P.Count <= b.I) st.P.Add(new Plane1 { Seed = Fr(b.Un * .173f + st.P.Count * .37f + .21f) }); if (st.X == null && _wait.ContainsKey("x/" + b.Key)) st.X = View("x/" + b.Key); Fly(st, st.P[b.I], a, b); }
        Fall();
    }

    void Fly(AirState st, Plane1 p, in PSnap a, in PSnap b)
    {
        float dt = _dt; var D = st.D; float x = Lerp(a.X, b.X), y = Lerp(a.Y, b.Y), z = Lerp(a.Z, b.Z), g = Y(x, z), h = y - g; bool dead = b.Dead && _now >= b.DeadT, down = dead && h < 1.5f; var at = new Vector3(x, y, z); if (!p.Init) { p.Init = true; p.At = at; p.Cut = b.Cut; p.Ramp = h < 2 ? 1 : 0; } if (dt > 0) p.Vel += ((at - p.At) / dt - p.Vel) * MathF.Min(1, dt * 12); p.At = at;
        float bob = dead || h < 3 ? 0 : D.Hel ? .06f : .16f; var m = M34.Pose(x, y + bob * MathF.Sin(_now * .9f + p.Seed * 40), z, LerpA(a.H, b.H) + bob * .05f * MathF.Sin(_now * .53f + p.Seed * 17), LerpA(a.P, b.P) + bob * .06f * MathF.Sin(_now * .71f + p.Seed * 9), -LerpA(a.R, b.R) + bob * .12f * MathF.Sin(_now * .61f + p.Seed * 23));
        float want = dead ? b.Burning ? MathF.Min(1, .35f + (_now - b.DeadT) * .02f) : .30f : b.Burning ? .28f : 0; p.Burn += (want - p.Burn) * MathF.Min(1, dt * 1.2f); float rpm = D.Hel ? Lerp(a.Rotor, b.Rotor) : dead ? down ? 0 : .12f : h < .8f && b.V < 2 ? b.Rotor : 1; p.Spin += dt * rpm; p.Ramp = Math.Clamp(p.Ramp + (h < 2.2f ? dt : -dt) * .7f, 0, 1);
        uint nw = b.Cut & ~p.Cut; if (nw != 0) { p.Cut = b.Cut; if (st.X != null) foreach (var (bit, k) in new[] { (1u, Bone.WingL), (2u, Bone.WingR), (4u, Bone.Tail) }) if ((nw & bit) != 0) Drop(st, st.X, k, m, p); if (st.V.M.Find(Bone.Rotor) >= 0) { if ((nw & 8) != 0) Drop(st, st.V, Bone.Rotor, m, p, 0); if ((nw & 16) != 0) Drop(st, st.V, Bone.Rotor, m, p, 1); } }
        bool cut = (b.Cut & 7) != 0 && st.X != null; var v = cut ? st.X : st.V; var M = v.M; float dist = at.DistanceTo(_s.Eye); if (!Put(v, m, p.Burn, 0, p.Seed, 0, 0, 0, out var bo)) return; int pn = 0; bool heli = D.Hel;
        for (int q = 0; q < bo.Length; q++)
        {
            ref var B = ref M.Bones[q]; switch (B.K)
            {
                case Bone.WingL: bo[q] = (b.Cut & 1) != 0 ? default : M34.Id; break;
                case Bone.WingR: bo[q] = (b.Cut & 2) != 0 ? default : M34.Id; break;
                case Bone.Tail: bo[q] = (b.Cut & 4) != 0 ? default : M34.Id; break;
                case Bone.Prop: { pn++; bool fast = rpm > .5f && !dead; float a0 = p.Spin * MathF.Tau * (fast ? 19 : 9) + p.Seed * 9 + B.I; if (Off(B, b.Cut, st)) { bo[q] = default; break; } bo[q] = fast ? default : B.Rest * M34.Pose(0, 0, 0, 0, 0, a0); if (fast && dist < 1800 * _s.Fovk) { int bl = M.Blades; _dc.Put(m * B.Rest * M34.At(0, 0, .06f), B.R, .30f, bl, a0 * .13f, 0); } break; }
                case Bone.Rotor:
                    {
                        if ((b.Cut & (B.I == 0 ? 8u : 16u)) != 0 || B.I > 0 && (b.Cut & 4) != 0) { bo[q] = default; break; } var r = M.Json.GetProperty("rot")[B.I]; float a0 = p.Spin * r[7].GetSingle() * MathF.Tau * r[8].GetSingle() + p.Seed * 9; bo[q] = B.Rest * (B.Side != 0 ? M34.Pose(0, 0, 0, 0, a0) : M34.Pose(0, 0, 0, a0) * M34.Id);
                        if (rpm > .2f && dist < 1800 * _s.Fovk) { int bl = (int)r[5].GetSingle(); var ax = B.Side != 0 ? new M34 { Zx = 1, Xz = 1, Yy = 1 } : new M34 { Xx = 1, Zy = 1, Yz = 1 }; _dc.Put(m * B.Rest * ax, B.R, (B.Side != 0 ? .45f : .16f) * rpm, bl, a0, 1); } break;
                    }
                case Bone.Ramp: { var q0 = M.Json.GetProperty("rmp"); float up = q0.GetProperty("up").GetSingle(), dn = q0.GetProperty("dn").GetSingle(); bo[q] = M34.At(B.Rest.Ox, B.Rest.Oy, B.Rest.Oz) * M34.Pose(0, 0, 0, 0, up + (dn - up) * Sm(p.Ramp)); break; }
                case Bone.ClamL or Bone.ClamR: { float an = Sm(p.Ramp) * M.Json.GetProperty("rmp").GetProperty("a").GetSingle(); bo[q] = (b.Cut & 4) != 0 ? default : B.Rest * M34.Pose(0, 0, 0, B.K == Bone.ClamL ? -an : an); break; }
                case Bone.Gear: bo[q] = b.Gear || h < 30 ? M34.Id : default; break;
                default: bo[q] = M34.Id; break;
            }
        }
        if (!dead && dist < 700 * _s.Fovk && _s.Sees(at, M.R)) { int n = 0, bombs = b.Bombs, rk = b.Rockets; foreach (var (s, q, k) in st.Racks) { bool bm = s == "s/bomb"; if (bm ? bombs-- <= 0 : rk-- <= 0) continue; if ((b.Cut & 1) != 0 && q.X > D.Span * .2f || (b.Cut & 2) != 0 && q.X < -D.Span * .2f) continue; One(s, (m * M34.At(q.X, q.Y, q.Z)).Scaled(k), .2f + n++ * .01f, 0, 0, 500); } }
        if (dist < 330 * _s.Q.Far * _s.Fovk && _s.Sees(at, M.R) && st.Crew != null && !b.Gone && (!dead || down)) if (heli) Heli(st, p, b, m, h, dead); else foreach (var q in Seats1(M)) { float sd = Fr(p.Seed * 7 + q.x * .3f + q.z * .17f), sc = .955f + .085f * sd; Man(m * M34.Pose(q.x, q.y - (q.open ? 1.70f : 1.29f) * sc, q.z, q.h), st.Crew, q.open ? _now - b.ShotT < .5f ? "mgSF" : "mgS" : "gsit", _now + sd * 7, sd, b.Un, (byte)(q.open ? 2 : 1)); }
    }
    // 桨跟着断掉的那半边机翼一起没了
    static bool Off(in RBone B, uint cut, AirState st) { if ((cut & 3) == 0) return false; float c = st.V.M.Json.TryGetProperty("ab", out var ab) && ab.TryGetProperty("c", out var q) ? q[0].GetSingle() : 1e9f; return (cut & 1) != 0 && B.Rest.Ox > c || (cut & 2) != 0 && B.Rest.Ox < -c; }
    static readonly Dictionary<string, (float x, float y, float z, float h, bool open)[]> _seats = [];
    static (float x, float y, float z, float h, bool open)[] Seats1(RigModel M) { var k = M.Key[2..]; if (!_seats.TryGetValue(k, out var s)) _seats[k] = s = M.Json.TryGetProperty("seats", out var e) ? e.EnumerateArray().Select(q => (q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q.GetArrayLength() > 4 && q[4].ValueKind == JsonValueKind.Number && q[4].GetInt32() != 0 && MathF.Cos(q[3].GetSingle()) < 0)).ToArray() : []; return s; }

    // 直升机：驾驶员、舱门机枪手、坐在舱里的步兵
    void Heli(AirState st, Plane1 p, in PSnap b, in M34 m, float h, bool dead)
    {
        var js = st.V.M.Json; int i = 0; foreach (var q in js.GetProperty("crw").EnumerateArray()) { float sd = Fr(p.Seed * 5 + i++ * .29f); Man(m * M34.Pose(q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[4].GetSingle()), st.Crew, q[0].GetString(), _now + sd * 7, sd, b.Un); }
        if (js.TryGetProperty("dg", out var dg)) foreach (var q in dg.EnumerateArray()) if (q[4].GetString() is { } g) One(g is "pkm" or "gpm" ? "h/" + g : "h/m60", m * M34.Pose(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), -.10f), .3f, p.Burn, 0, 260);
        if (dead) return; int left = 0, per = Math.Max(1, _s.B.U[b.Un].AirN); Kind rk = null; int ru = 0; for (int u = 0; u < _s.B.U.Length; u++) if (_s.B.U[u].RideIn == b.Un) { left += _s.B.U[u].N; rk = _s.Units[u].K; ru = u; } if (rk == null) return; left = (left + per - 1 - b.I) / per; foreach (var q in js.GetProperty("pax").EnumerateArray()) { if (left-- <= 0) break; float sd = Fr(p.Seed * 3 + i++ * .31f); Man(m * M34.Pose(q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[4].GetSingle()), rk.Model, q[0].GetString(), _now + sd * 7, sd, ru); }
    }

    // ---------- 掉下来的部件 ----------
    void Drop(AirState st, RigView v, Bone k, in M34 m, Plane1 p, int i = 0)
    {
        int b = v.M.Find(k, 0, i); if (b < 0) return; var c = (v.M.Lo2[b] + v.M.Hi2[b]) / 2; float s = p.Seed * 9 + b; var w = m * v.M.Bones[b].Rest; if (_pieces.Count > 60) _pieces.RemoveAt(0);
        _pieces.Add(new Piece1 { V = v, Bone = b, C = c, P = w.Pt(c), V0 = p.Vel + new Vector3((H1(s) - .5f) * 8, 2 + 3 * H1(s + 1), (H1(s + 2) - .5f) * 8), Q = new Basis(new Vector3(w.Xx, w.Xy, w.Xz), new Vector3(w.Yx, w.Yy, w.Yz), new Vector3(w.Zx, w.Zy, w.Zz)).Orthonormalized().GetRotationQuaternion(), W = new Vector3((H1(s + 3) - .5f) * 5, (H1(s + 4) - .5f) * 4, (H1(s + 5) - .5f) * 7) * (k == Bone.Rotor ? 2.5f : 1), Vt = k == Bone.Tail ? 34 : k == Bone.Rotor ? 20 : 26, T0 = _now, Burn = p.Burn, Seed = p.Seed, Ref = MathF.Min(v.M.Hi2[b].Y - v.M.Lo2[b].Y, 1.2f) * .5f });
    }
    void Fall()
    {
        var L = CollectionsMarshal.AsSpan(_pieces); for (int i = 0; i < L.Length; i++)
        {
            ref var q = ref L[i]; float r = _dt; if (!q.Rest) while (r > 0) { float e = MathF.Min(r, .02f); r -= e; float v = q.V0.Length(); q.V0 += (Vector3.Down * 9.81f - q.V0 * (9.81f * v / (q.Vt * q.Vt))) * e; q.P += q.V0 * e; float w = q.W.Length(); if (w > .01f) q.Q = (new Quaternion(q.W / w, w * e) * q.Q).Normalized(); float g = Y(q.P.X, q.P.Z) + q.Ref * .6f; if (q.P.Y < g) { q.P.Y = g; if (q.V0.Length() < 4) { q.Rest = true; q.Q = new Quaternion(Vector3.Up, new Basis(q.Q).GetEuler().Y) * new Quaternion(Vector3.Back, .10f); break; } q.V0 = new Vector3(q.V0.X * .35f, -q.V0.Y * .12f, q.V0.Z * .35f); q.W *= .35f; } }
            var B = new Basis(q.Q); var rest = q.V.M.Bones[q.Bone].Rest; var o = q.P - B * q.C; var m = new M34 { Xx = B.X.X, Xy = B.X.Y, Xz = B.X.Z, Yx = B.Y.X, Yy = B.Y.Y, Yz = B.Y.Z, Zx = B.Z.X, Zy = B.Z.Y, Zz = B.Z.Z, Ox = o.X, Oy = o.Y, Oz = o.Z }; if (Put(q.V, m, q.Burn, 0, q.Seed, 0, 0, 0, out var bo)) { bo.Clear(); bo[q.Bone] = M34.Id; }
        }
    }

    // ---------- 飞着的导弹、火箭、炸弹、迫击炮弹、手榴弹 ----------
    void Shells()
    {
        var am = _s.Host.Battle.Ph.Ammo; var F = _s.B.Fly; for (int i = 0; i < _s.B.NFly; i++)
        {
            ref var f = ref F[i]; if (f.State is 0 or 4 || f.Ammo < 0 || f.Ammo >= am.Length) continue; var a = am[f.Ammo]; if (a == null || !RigLib.IsShell(a.Look)) continue; var p = Stage.G(f.Pp + (f.P - f.Pp) * _s.Al); var v = f.V; float hv = MathF.Sqrt(v.X * v.X + v.Z * v.Z), sd = Fr(f.Id * .37f); bool drop = a.Look is "bomb" or "mor", hand = v.LengthSquared() < 30 * 30 && !drop && a.Guide == Guide.None && a.Thrust <= 0;
            var m = M34.Pose(p.X, p.Y, p.Z, MathF.Atan2(v.X, v.Z), hand ? -8.5f * (_now - f.T0) : MathF.Atan2(v.Y, hv), a.Guide != Guide.None ? _now * 6 : 0); if (drop) m = m.Scaled(Math.Clamp(MathF.Pow(MathF.Max(a.M, 1) / 11, .33f) * .62f, .5f, 1.25f)); One("s/" + a.Look, m, sd, 0, 0, 900);
        }
    }
}
