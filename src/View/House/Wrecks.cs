using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 管所有打坏的房子：谁该换成碎块、在后台切、把飞着的碎块当刚体算、碎渣
    sealed class Wrecks
    {
        readonly HousePart _h; Wreck[] _ho, _fo; readonly List<Wreck> _all = []; readonly List<(Wreck w, Task<Shards> t, bool fresh, Vector3 push)> _jobs = []; readonly HashSet<int> _req = [], _reqF = []; public Rand Rnd = new(4321); public Rid Plain; public int Mounds; int _cap, _max; float _dn; readonly List<Body> _act = []; Stage _s; float _scan; double _ms;
        public Wrecks(HousePart h) { _h = h; }
        public bool Idle => _jobs.Count == 0 && _req.Count == 0 && _reqF.Count == 0 && !_all.Exists(w => w.Busy);
        public string Info => $"碎房 {_all.Count} 座 {_all.Sum(w => w.P?.Count ?? 0)} 块 正在飞 {_act.Count}+{_soft.Count} 碎渣 {_cn} 每帧 {_ms:F2} ms";
        public Wreck Of(int house) => house >= 0 && house < _ho.Length ? _ho[house] : null;

        public void Load(Quality q)
        {
            _s = _h._s; _ho = new Wreck[_s.Land.Houses.Length]; _fo = new Wreck[_s.Land.Forts.Length]; _cap = q.Debris; int l = Math.Clamp(q.Level, 0, 3); _dn = l switch { 0 => .6f, 1 => .9f, 2 => 1.25f, _ => 1.5f }; _max = l switch { 0 => 24, 1 => 48, 2 => 96, _ => 160 }; Plain = _h._skin.Mat("TWO"); RenderingServer.MaterialSetParam(Plain, "litw", 0f); Crumbs(l switch { 0 => 450, 1 => 1100, 2 => 2600, _ => 4200 });
            for (int i = 0; i < _ho.Length; i++) if (Bad(i)) _req.Add(i); for (int i = 0; i < _fo.Length; i++) if (BadF(i)) _reqF.Add(i); // 开局就坏的
            // 画面打开以前就倒了的木栅、开了口子的矮墙：直接摆成倒好的样子，不再倒一遍
            var B = _s.Land.Boxes; for (int i = 0; i < B.Length; i++) if (_s.Ground.Stake[i] <= 0) Stakes(B[i], default, false); foreach (var (x, z, r) in _s.Ground.Gaps) Gap(V3(x, _s.Land.Bare(x, z), z), default, r, false);
        }
        bool Bad(int i) { var u = _s.Ground.Houses[i]; if (u == null) return false; if (_s.Land.Houses[i].Top != null) { if (u.Razed || u.Holes.Count > 0) return true; for (int k = 0; k < u.A.Length; k++) if (u.A[k] < .985f || u.B[k] < .985f) return true; foreach (var q in u.K) foreach (float v in q) if (v <= .34f) return true; return false; } /* 城墙没有屋顶，挨几箭几枪不换成碎块 */ if (u.Razed || u.RoofGone || u.Holes.Count > 0 || u.Roof < .97f || u.Fire > .3f) return true; foreach (var k in u.K) foreach (float v in k) if (v < .97f) return true; if (u.A != null) for (int k = 0; k < u.A.Length; k++) if (u.A[k] < .995f || u.B[k] < .995f) return true; return false; }
        bool BadF(int i) { var u = _s.Ground.Forts[i]; if (u == null) return false; if (u.Core < .97f || u.Ruin > .03f || u.Fire > .3f) return true; foreach (var k in u.K) foreach (float v in k) if (v < .97f) return true; return false; }

        // ---- 开工 ----
        Town.Rec Rec(char k, int id) => Array.Find(_h._town.Recs, r => r.K == k && (k == 'h' ? r.House : r.Fort) == id);
        void Open(House H, Fort F, bool fresh, Vector3 push)
        {
            var g = _s.Ground; var r = H != null ? Rec('h', H.I) : Rec('f', F.I); if (r == null || r.P0.Count == 0) return; float x = H?.X ?? F.X, z = H?.Z ?? F.Z, d = new Vector2(x - _s.Eye.X, z - _s.Eye.Z).Length(), far = d > 420 * _s.Q.Detail ? .3f : d > 200 * _s.Q.Detail ? .6f : 1; // 远处的切粗一点
            var j = new Job { X = x, Z = z, H = H, Fo = F }; var ab = _h._town.Box(r);
            if (H != null)
            {
                j.C = H.C; j.S = H.S; j.M = Stuff.Has(H.Mat.K) || H.Mat.K == "frame" ? H.Mat.K : "brick"; j.T = H.Ruined && H.K != "ruin" || H.Rooms is { Hull: true } ? H.Mat.T * .5f - .01f : H.Mat.T; /* 只剩空壳的里外两面都有皮 */ j.Grey = H.Look is "north" or "tang" or "jiangnan" or "huizhou" or "yunnan"; j.Solid = H.Mat.Solid; j.Core = H.Cored; j.Heap = r.Heap; j.Y = H.By; j.N = (int)((H.K != null ? 820 : 460) * _dn * far); j.Max = (H.K != null ? 1.35f : .8f / MathF.Sqrt(_dn)) / MathF.Sqrt(far); bool round = H.K == null && H.St is "zulu" or "yurt" or "celt" or "tent";
                if (!H.Mat.Solid && !H.Ruined && !round && !H.Cored) { if (H.Rooms is { Hull: false } && far > .5f) { j.Inner = Interior.Build(H, _h._town.Keys, out var wc); j.Wall = wc; } else if (H.Rooms is null or { Hull: false } && H.K is not ("windmill" or "wagon" or "tentb" or "wreck" or "rock" or "pile" or "tomb" or "ship" or "hog" or "termite")) /* 架空的、圆的、没有屋里的东西不配一块方地板 */ j.Fl = (H.W, H.D, H.H); }
            }
            else { j.M = Stuff.Has(F.Mat) ? F.Mat : "stone"; j.T = F.T * .5f - .01f; /* 院墙里外两层皮各切各的 */ j.Y = g.Y(x, z) + .02f; j.N = (int)(1250 * _dn * far); j.Max = 1.35f; }
            float rr = MathF.Max(6, MathF.Max(MathF.Max(ab.End.X - x, x - ab.Position.X), MathF.Max(ab.End.Z - z, z - ab.Position.Z))); j.Gn = 20; j.Gd = rr * 2 / 19; j.Gx = x - rr; j.Gz = z - rr; j.Gh = new float[400]; for (int b = 0; b < 20; b++) for (int a = 0; a < 20; a++) j.Gh[b * 20 + a] = g.Bare(j.Gx + a * j.Gd, j.Gz + b * j.Gd);
            var w = new Wreck(_h, this) { H = H, F = F, Recs = [r], J = j, By = j.Y }; var sk = _h._skin; var tw = _h._town; _jobs.Add((w, Task.Run(() => new Shards(tw.Polys(r), j, sk)), fresh, push));
        }

        // 一段木栅倒了：盒子范围里的木桩整根切成几节倒下去；名额满了就直接藏掉
        void Stakes(Box b, Vector3 dir, bool fresh)
        {
            var L = new List<Town.Rec>(); foreach (var r in _h._town.Recs) if (r.K == 'p' && r.Hide == 0) { float x = r.X - b.X, z = r.Z - b.Z; if (MathF.Abs(b.C * x - b.S * z) < b.W + .12f && MathF.Abs(b.S * x + b.C * z) < b.D + .25f) L.Add(r); } if (L.Count == 0) return; if (_all.Count >= _max) { foreach (var r in L) _h._town.Set(r, true, 0, false); if (fresh) _h.Dust(V3(b.X, b.Y + 1, b.Z), 1.5f, 5); return; }
            var j = new Job { X = b.X, Z = b.Z, Y = _s.Ground.Bare(b.X, b.Z), C = b.C, S = b.S, M = "wood", T = .2f, N = 60, Heap = true }; float rr = MathF.Max(b.W, b.D) + 3; j.Gn = 6; j.Gd = rr * 2 / 5; j.Gx = b.X - rr; j.Gz = b.Z - rr; j.Gh = new float[36]; for (int v = 0; v < 6; v++) for (int u = 0; u < 6; u++) j.Gh[v * 6 + u] = _s.Ground.Bare(j.Gx + u * j.Gd, j.Gz + v * j.Gd);
            var w = new Wreck(_h, this) { Recs = [.. L], J = j, By = j.Y }; var tw = _h._town; var sk = _h._skin; _jobs.Add((w, Task.Run(() => { var P = new List<Poly>(); foreach (var r in L) P.AddRange(tw.Polys(r)); return new Shards(P, j, sk); }), fresh, dir));
        }
        // 矮墙、栅栏开了口子：那一截网格拿掉，换成一地碎石、断木
        void Gap(Vector3 p, Vector3 dir, float r, bool fresh)
        {
            r = MathF.Max(.8f, r); _h._town.Gap(p.X, p.Z, r); Line best = null; float bd = 3; foreach (var l in _s.Land.Low) { float d = l.L.At(p.X, p.Z).D; if (d < bd) { bd = d; best = l; } } bool wood = best == null || best.K == "f"; float hh = best?.H > 0 ? best.H : 1; int n = wood ? 14 : Math.Min(70, (int)(r * 26)); for (int i = 0; i < n; i++) { float a = Rnd.F() * MathF.Tau, q = MathF.Sqrt(Rnd.F()) * r; var x = p + V3(MathF.Cos(a) * q, 0, MathF.Sin(a) * q); x.Y = _s.Ground.Bare(x.X, x.Z) + (fresh ? Rnd.F() * hh : .05f); Crumb(x, dir * (.5f + 1.5f * Rnd.F()) + V3(Rnd.S(), Rnd.F(), Rnd.S()), wood ? .05f + .05f * Rnd.F() : .07f + .16f * Rnd.F(), wood ? V3(.17f, .13f, .085f) : V3(.27f, .245f, .20f) * (.6f + .7f * Rnd.F()), wood ? 9 : 1); } if (fresh) _h.Dust(p + Vector3.Up * .5f, 1.2f, wood ? 3 : 7);
        }

        // ---- 每帧 ----
        readonly Dictionary<int, Vector3> _push = [];
        public void Frame(Stage s)
        {
            var sw = System.Diagnostics.Stopwatch.GetTimestamp(); _s = s; float dt = s.Dt; _push.Clear(); Mounds = 2; foreach (var e in s.Events) { switch (e.T) { case EvT.WallHit: case EvT.PanelFall: case EvT.Raze: case EvT.RoofFall: case EvT.Core: case EvT.Ignite: if (e.A >= 0 && e.A < _ho.Length) { var v = Stage.G(e.V); if (e.T == EvT.WallHit || !_push.ContainsKey(e.A)) _push[e.A] = v.LengthSquared() > 1e-6f ? v.Normalized() : default; if (_ho[e.A] == null && (s.Land.Houses[e.A].Top == null || Bad(e.A))) _req.Add(e.A); } break; case EvT.FortWall: if (e.A >= 0 && e.A < _fo.Length) { _push[-1 - e.A] = Stage.G(e.V); if (_fo[e.A] == null) _reqF.Add(e.A); } break; } }
            foreach (var e in s.Events) if (e.T == EvT.WallCut) { if (e.A >= 0) { if (e.G <= 0 && e.A < s.Land.Boxes.Length) Stakes(s.Land.Boxes[e.A], Stage.G(e.V), true); } else Gap(Stage.G(e.P), Stage.G(e.V), e.F, true); }
            if ((_scan -= dt) <= 0) { _scan = .5f; for (int i = 0; i < _ho.Length; i++) if (_ho[i] == null && s.Ground.Houses[i] != null && Bad(i)) _req.Add(i); for (int i = 0; i < _fo.Length; i++) if (_fo[i] == null && s.Ground.Forts[i] != null && BadF(i)) _reqF.Add(i); }
            // 熏黑、着火但还没塌的：先在大网格上染色
            for (int i = 0; i < _ho.Length; i++) if (_ho[i] == null && s.Ground.Houses[i] is { Fire: > 0 } u) { int r = s.Land.Houses[i].Rec; if (r >= 0) _h._town.Set(_h._town.Recs[r], false, MathF.Min(1, u.Fire * 1.2f), true); }
            while (_jobs.Count < 3 && (_req.Count > 0 || _reqF.Count > 0))
            {
                int best = -1; float bd = 1e9f; foreach (int i in _req) { var h = s.Land.Houses[i]; float d = new Vector2(h.X - s.Eye.X, h.Z - s.Eye.Z).Length(); if (d < bd) { bd = d; best = i; } } int bf = -1; foreach (int i in _reqF) { var f = s.Land.Forts[i]; float d = new Vector2(f.X - s.Eye.X, f.Z - s.Eye.Z).Length(); if (d < bd) { bd = d; bf = i; best = -1; } }
                if (_all.Count >= _max) { Drop(bd); if (_all.Count >= _max) { _req.Clear(); _reqF.Clear(); break; } }
                if (best >= 0) { _req.Remove(best); if (_ho[best] == null && !_jobs.Exists(q => q.w.H != null && q.w.H.I == best)) Open(s.Land.Houses[best], null, _push.ContainsKey(best), _push.GetValueOrDefault(best)); } else { _reqF.Remove(bf); if (_fo[bf] == null && !_jobs.Exists(q => q.w.F != null && q.w.F.I == bf)) Open(null, s.Land.Forts[bf], _push.ContainsKey(-1 - bf), _push.GetValueOrDefault(-1 - bf)); }
            }
            for (int i = _jobs.Count - 1; i >= 0; i--)
            {
                var (w, t, fresh, push) = _jobs[i]; if (!t.IsCompleted) continue; _jobs.RemoveAt(i); if (t.Exception != null) { GD.PrintErr("切房子：" + t.Exception.InnerException); continue; } w.S = t.Result; w.Show(s.Scenario); _all.Add(w); w.Push = push; w.Late = fresh; if (w.H == null && w.F == null) { w.Raze(!fresh, push); if (!fresh) w.Settle(); continue; } if (w.H != null) _ho[w.H.I] = w; else _fo[w.F.I] = w;
                if (w.H != null) { var L = s.Ground.Houses[w.H.I].Holes; for (int k = 0; k < L.Count; k++) { w.H.World(L[k].X, L[k].Z, out float x, out float z); w.Hole(V3(x, w.H.By + L[k].Y, z), L[k].W, push, !fresh || k < L.Count - 1); } } if (!fresh) { w.Sync(true, push); w.Settle(); } if (_h._rooms != null && w.H != null) _h._rooms.Close(w.H.I);
            }
            foreach (var e in s.Events) if (e.T == EvT.WallHit && Of(e.A) is { } w && e.F > 0) w.Hole(Stage.G(e.P), e.F, Stage.G(e.V), false); else if (e.T == EvT.Boom && e.F > .02f) foreach (var q in _all) q.Blast(Stage.G(e.P), e.F);
            foreach (var w in _all) { if (w.Late) { w.Late = false; continue; } /* 刚换上屏的下一帧再开始垮，两件重活错开 */ if (w.H != null || w.F != null) { if (_push.TryGetValue(w.H != null ? w.H.I : -1 - w.F.I, out var v)) w.Push = v; w.Sync(false, w.Push); w.Push = default; } w.Frame(dt); }
            if (dt > 0) { int n = Math.Clamp((int)MathF.Ceiling(dt / .024f), 1, 5); for (int i = 0; i < n && _act.Count > 0; i++) Phys(dt / n); if (_soft.Count > 0) Glide(dt); if (_ca > 0) Fall(dt); } var dev = RenderingServer.GetRenderingDevice(); foreach (var w in _all) w.Flush(dev); if (_cup) Send(dev); _ms += ((System.Diagnostics.Stopwatch.GetTimestamp() - sw) * 1000.0 / System.Diagnostics.Stopwatch.Frequency - _ms) * .05;
        }
        // 名额满了：把最远的一座（比新来的还远）换回大网格上熏黑的样子
        void Drop(float near) { Wreck b = null; float bd = near * 1.2f; foreach (var w in _all) { if (w.Fly > 0 || w.Down || w.H == null && w.F == null) continue; float d = new Vector2(w.J.X - _s.Eye.X, w.J.Z - _s.Eye.Z).Length(); if (d > bd) { bd = d; b = w; } } if (b == null) return; _all.Remove(b); if (b.H != null) _ho[b.H.I] = null; else if (b.F != null) _fo[b.F.I] = null; foreach (var r in b.Recs) _h._town.Set(r, false, .4f, true); b.Free(); }

        // ---- 刚体 ----  八个角碰地，冲量按质量和转动惯量分给平动和转动
        public bool Fly(Body b) { if (_act.Count >= _cap) return false; _act.Add(b); return true; }
        // 刚体名额满了的：不算碰撞，自由落到摆好的位置，边落边转到躺平
        readonly List<Body> _soft = []; public void Soft(Body b, Vector3 from) { b.At = from; b.T = -b.Dl; _soft.Add(b); }
        void Glide(float h)
        {
            if (_soft.Count > 600) Parallel.For(0, _soft.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => One(_soft[i], h)); else foreach (var b in _soft) One(b, h);
            for (int k = _soft.Count - 1; k >= 0; k--) { var b = _soft[k]; if (!b.Hit) continue; _soft[k] = _soft[^1]; _soft.RemoveAt(_soft.Count - 1); b.W.Fly--; b.W.Done(b, 0); if (Rnd.F() < .04f) _h.Dust(b.X, 1 + b.P.R * .7f, 1); }
            static void One(Body b, float h) { b.T += h; if (b.T <= 0) return; float y1 = b.Sl + b.W.Heap(b.X.X, b.X.Z), dy = 4.905f * b.T * b.T, y = b.At.Y - dy, u = Math.Clamp(dy / MathF.Max(.05f, b.At.Y - y1), 0, 1); if (y <= y1) { b.X.Y = y1; b.Hit = true; return; } b.W.Set(b.P, V3(b.At.X + (b.X.X - b.At.X) * u, y, b.At.Z + (b.X.Z - b.At.Z) * u), Quaternion.Identity.Slerp(b.Q, u)); }
        }
        readonly HashSet<Gang> _gangs = [];
        void Phys(float h)
        {
            _gangs.Clear(); foreach (var b in _act) if (b.G != null && b.Dl <= 0) _gangs.Add(b.G); foreach (var g in _gangs) { g.W += 1.5f * 9.81f / g.L * MathF.Sin(MathF.Max(.05f, g.Th)) * h; g.Th += g.W * h; }
            if (_act.Count > 160) Parallel.For(0, _act.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => Step(_act[i], h)); else foreach (var b in _act) Step(b, h);
            for (int k = _act.Count - 1; k >= 0; k--)
            {
                var b = _act[k]; if (b.P.St == 3) { Out(k); continue; } if (b.Bump > 0) { float v = b.Bump; b.Bump = 0; if (Smash(b, v)) { Out(k); continue; } } if (b.Sl > .15f && b.T < 6 && b.Tip < 5 && Tall(b)) { b.Tip++; b.Sl = 0; b.Om += V3(Rnd.S(), 0, Rnd.S()).Normalized() * 1.5f; continue; } if (b.Sl > .15f || b.T > 7) { b.W.Floor(b.X + V3(0, .4f, 0), out int on); b.W.Done(b, on); Out(k); }
            }
            void Out(int k) { _act[k].W.Fly--; _act[k] = _act[^1]; _act.RemoveAt(_act.Count - 1); }
        }
        static bool Tall(Body b) { var p = b.P; float y = MathF.Abs((b.Q * p.H0).Y) + MathF.Abs((b.Q * p.H1).Y) + MathF.Abs((b.Q * p.H2).Y); return y > .22f && y > 1.9f * MathF.Min(p.H0.Length(), MathF.Min(p.H1.Length(), p.H2.Length())) + .05f && y > .6f * p.R; } // 薄片、长条竖着立住了：推一把让它倒
        void Step(Body b, float h)
        {
            if (b.Dl > 0) { b.Dl -= h; return; } var p = b.P;
            if (b.G is { } g)
            {
                var r0 = p.C + p.Of - g.Pv; var q0 = new Quaternion(g.Ax, g.Th); b.X = g.Pv + q0 * r0; b.Q = q0; float gy = b.W.Floor(b.X, out _); if (g.Th < b.Loose && b.X.Y > gy + p.R * .5f && g.Th < 1.45f) { b.W.Put(b); return; }
                b.G = null; b.Om = g.Ax * g.W; b.V = b.Om.Cross(b.X - g.Pv); b.T = 0;
            }
            b.T += h; b.V.Y -= 9.81f * h; if (p.M.Dr > 0) b.V *= MathF.Exp(-h * p.M.Dr * .8f); b.X += b.V * h; var w = b.Om * (.5f * h); var q = b.Q; q = new Quaternion(q.X + w.X * q.W + w.Y * q.Z - w.Z * q.Y, q.Y + w.Y * q.W + w.Z * q.X - w.X * q.Z, q.Z + w.Z * q.W + w.X * q.Y - w.Y * q.X, q.W - w.X * q.X - w.Y * q.Y - w.Z * q.Z).Normalized(); b.Q = q;
            float G = b.W.Floor(b.X + V3(0, .25f, 0), out int on); int ct = 0; if (b.X.Y - p.R < G + 2.2f)
            {
                var E = q * p.H0; var F = q * p.H1; var K = q * p.H2; float iI = 1 / (p.R * p.R * .36f + .01f), dp = 0; for (int i = 0; i < 8; i++)
                {
                    var r = E * ((i & 1) != 0 ? 1 : -1) + F * ((i & 2) != 0 ? 1 : -1) + K * ((i & 4) != 0 ? 1 : -1); float gr = on > 0 ? G : G + b.W.Heap(b.X.X + r.X, b.X.Z + r.Z), e = gr - b.X.Y - r.Y; if (e <= 0) continue; ct++; dp = MathF.Max(dp, e); float vn = b.V.Y + b.Om.Z * r.X - b.Om.X * r.Z; if (vn >= 0) continue; if (!b.Hit && vn < -3.2f) { b.Hit = true; b.Bump = -vn; b.At = r; }
                    float j = -(1 + (vn < -1.4f ? .16f : 0)) * vn / (1 + (r.X * r.X + r.Z * r.Z) * iI); b.V.Y += j; b.Om.X -= iI * j * r.Z; b.Om.Z += iI * j * r.X; float tx = b.V.X + b.Om.Y * r.Z - b.Om.Z * r.Y, tz = b.V.Z + b.Om.X * r.Y - b.Om.Y * r.X, vt = MathF.Sqrt(tx * tx + tz * tz); if (vt < 1e-4f) continue; float f = MathF.Min(.62f * j, vt / (1 + p.R * p.R * iI * .7f)) / vt, X = -tx * f, Z = -tz * f; b.V.X += X; b.V.Z += Z; b.Om.X += iI * r.Y * Z; b.Om.Y += iI * (r.Z * X - r.X * Z); b.Om.Z -= iI * r.Y * X;
                }
                if (dp > 0) { b.X.Y += dp * .45f; b.Om *= 1 - MathF.Min(.5f, 3 * h); float f = 1 - 1.2f * h; b.V.X *= f; b.V.Z *= f; }
            }
            if (ct > 0 && b.V.Length() < .4f && b.Om.Length() < .7f) b.Sl += h; else b.Sl = MathF.Max(0, b.Sl - h); b.W.Put(b);
        }
        // 头一下砸到地上：砖石可能整块摔散成一把碎料，不散的磕掉些渣，扬起灰
        bool Smash(Body b, float v)
        {
            var p = b.P; var m = p.M; float R = Rnd.F(); bool gone = m.Dr > 0 ? m.Dr < 2 && R < .72f : !m.Fl && R < MathF.Min(.62f, .10f + v * .07f) * (b.T < .05f ? .7f : 1);
            if (gone)
            {
                int n = m.Dr > 0 ? 4 : Math.Min(11, 4 + (int)(p.R * 8)); var c = p.Roof ? p.Col : Rnd.F() < .5f ? p.Col : m.Own ? p.Col : m.Cc; for (int i = 0; i < n; i++) Crumb(b.X + V3(Rnd.S() * p.R, Rnd.F() * p.R * .5f, Rnd.S() * p.R), b.V * .5f + V3(Rnd.S() * v * .6f, Rnd.F() * v * .3f, Rnd.S() * v * .6f), m.Dr > 0 ? .05f + Rnd.F() * .05f : MathF.Min(.30f, p.R * (.12f + .24f * Rnd.F())), c * (m.Dr > 0 ? .8f : .55f) * (1 - p.Char * .8f), m.Dr > 0 ? 7 : m.K == "tile" ? -2.4f : 1);
                if (Rnd.F() < .5f) _h.Dust(b.X, .9f + p.R * .7f, 1); b.W.Gone(b); return true;
            }
            int k = m.Fl ? 1 : Math.Min(3, (int)(p.R * 3 * Rnd.F() + v * .12f)); var a = b.X + b.At + V3(0, .08f, 0); for (int i = 0; i < k; i++) Crumb(a, V3(Rnd.S() * v * .7f, Rnd.F() * v * .35f, Rnd.S() * v * .7f), .03f + Rnd.F() * .08f, m.Own ? p.Col : m.Cc, m.Fl ? 5 : 1); if (Rnd.F() < .30f) _h.Dust(a, .8f + p.R * .5f, 1); return false;
        }
        // 楼板掉了：搁在上头的东西跟着往下落
        public void Wake(Wreck w, int on) { for (int i = w.OnDeck.Count - 1; i >= 0; i--) if (w.OnDeck[i].on == on) { var (_, p, x, q) = w.OnDeck[i]; w.OnDeck.RemoveAt(i); w.Again(p, x, q); } }

        // ---- 碎渣 ----  一池子小石子、木刺、碎瓦，满了从最老的开始换
        [StructLayout(LayoutKind.Sequential)] struct Bit { public float Xx, Yx, Zx, Ox, Xy, Yy, Zy, Oy, Xz, Yz, Zz, Oz; public float R, G, B, L; public float S, A, U0, U1; }
        struct Mote { public Vector3 V, W, X; public Quaternion Q; public float S; public byte N; public bool On; } Bit[] _cb; Mote[] _cm; int[] _ci; int _ca, _cn, _ch; Rid _cmm, _cin, _cme, _cmt, _crd; bool _cup;
        void Crumbs(int n)
        {
            _cb = new Bit[n]; _cm = new Mote[n]; _ci = new int[n]; ReadOnlySpan<Vector3> v = [new(-1.05f, -.55f, -.6f), new(.8f, -1, -.75f), new(1.05f, -.7f, .6f), new(-.55f, -.95f, 1), new(-.6f, .7f, -.95f), new(.95f, .6f, -.4f), new(.5f, 1, .85f), new(-.95f, .55f, .5f)]; int[] q = [0, 1, 2, 3, 7, 6, 5, 4, 4, 5, 1, 0, 5, 6, 2, 1, 6, 7, 3, 2, 7, 4, 0, 3]; var P = new List<Vector3>(); var N = new List<Vector3>();
            for (int f = 0; f < 6; f++) { Vector3 a = v[q[f * 4]] / 2, b = v[q[f * 4 + 1]] / 2, c = v[q[f * 4 + 2]] / 2, d = v[q[f * 4 + 3]] / 2; var nn = (b - a).Cross(c - a).Normalized(); if (nn.Dot(a + b + c + d) < 0) { nn = -nn; (b, d) = (d, b); } foreach (var x in new[] { a, c, b, a, d, c }) { P.Add(x); N.Add(nn); } }
            var A = new Godot.Collections.Array(); A.Resize((int)Mesh.ArrayType.Max); A[(int)Mesh.ArrayType.Vertex] = P.ToArray(); A[(int)Mesh.ArrayType.Normal] = N.ToArray(); _cme = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(_cme, A);
            _cmt = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_cmt, Assets.Code("shader_type spatial;\n#include \"res://shaders/debris.gdshaderinc\"\n").GetRid()); _cmm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_cmm, _cme); RenderingServer.MultimeshAllocateData(_cmm, n, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); RenderingServer.MultimeshSetVisibleInstances(_cmm, 0); _crd = RenderingServer.MultimeshGetBufferRdRid(_cmm);
            _cin = RenderingServer.InstanceCreate2(_cmm, _h._s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_cin, _cmt); RenderingServer.InstanceSetCustomAabb(_cin, new Aabb(-700, -200, -700, 1400, 900, 1400)); RenderingServer.InstanceSetVisible(_cin, false);
        }
        // len 形状：1 石子 >2 木刺 <0 碎瓦
        public void Crumb(Vector3 x, Vector3 v, float s, Vector3 c, float len)
        {
            int i = _ch; _ch = (_ch + 1) % _cb.Length; _cn = Math.Min(_cb.Length, _cn + 1); ref var m = ref _cm[i]; if (!m.On) _ci[_ca++] = i; m = new Mote { X = x, V = v, S = s, W = V3(Rnd.S(), Rnd.S(), Rnd.S()) * 16, Q = new Quaternion(Rnd.S(), Rnd.S(), Rnd.S(), Rnd.S() + .01f).Normalized(), On = true }; float k = .7f + .6f * Rnd.F(); ref var b = ref _cb[i]; b.R = c.X * k; b.G = c.Y * k; b.B = c.Z * k; b.L = len != 1 ? len * (.6f + .8f * Rnd.F()) : 1; b.S = Rnd.F(); Write(ref m, ref b); _cup = true;
        }
        static void Write(ref Mote m, ref Bit b) { var q = m.Q; float s = m.S, lx = MathF.Abs(b.L), ly = b.L > 2 ? .42f : b.L < 0 ? .28f : 1, lz = b.L > 2 ? .42f : 1; float x2 = q.X * q.X, y2 = q.Y * q.Y, z2 = q.Z * q.Z; b.Xx = (1 - 2 * (y2 + z2)) * s * lx; b.Yx = 2 * (q.X * q.Y - q.Z * q.W) * s * ly; b.Zx = 2 * (q.X * q.Z + q.Y * q.W) * s * lz; b.Xy = 2 * (q.X * q.Y + q.Z * q.W) * s * lx; b.Yy = (1 - 2 * (x2 + z2)) * s * ly; b.Zy = 2 * (q.Y * q.Z - q.X * q.W) * s * lz; b.Xz = 2 * (q.X * q.Z - q.Y * q.W) * s * lx; b.Yz = 2 * (q.Y * q.Z + q.X * q.W) * s * ly; b.Zz = (1 - 2 * (x2 + y2)) * s * lz; b.Ox = m.X.X; b.Oy = m.X.Y; b.Oz = m.X.Z; }
        void Fall(float h)
        {
            var g = _s.Ground; for (int k = _ca - 1; k >= 0; k--)
            {
                int i = _ci[k]; ref var m = ref _cm[i]; m.V.Y -= 9.81f * h; m.X += m.V * h; var w = m.W * (h * .5f); var q = m.Q; m.Q = new Quaternion(q.X + w.X * q.W + w.Y * q.Z - w.Z * q.Y, q.Y + w.Y * q.W + w.Z * q.X - w.X * q.Z, q.Z + w.Z * q.W + w.X * q.Y - w.Y * q.X, q.W - w.X * q.X - w.Y * q.Y - w.Z * q.Z).Normalized();
                float y = g.Y(m.X.X, m.X.Z) + m.S * .3f; if (m.X.Y < y) { m.X.Y = y; if (m.N++ > 1 || MathF.Abs(m.V.Y) < 1.2f) { m.On = false; Write(ref m, ref _cb[i]); _ci[k] = _ci[--_ca]; continue; } m.V = V3(m.V.X * .45f, m.V.Y * -.28f, m.V.Z * .45f); m.W *= .5f; } Write(ref m, ref _cb[i]);
            }
            _cup = true;
        }
        void Send(RenderingDevice dev) { _cup = _ca > 0; RenderingServer.InstanceSetVisible(_cin, _cn > 0); RenderingServer.MultimeshSetVisibleInstances(_cmm, _cn); dev.BufferUpdate(_crd, 0, (uint)(_cn * 80), MemoryMarshal.AsBytes(_cb.AsSpan(0, _cn))); }

        public void Free() { foreach (var q in _jobs) if (!Assets.Join(q.t)) GD.PrintErr(q.t.Exception?.InnerException); else if (q.t.Result.Mesh.IsValid) RenderingServer.FreeRid(q.t.Result.Mesh); _jobs.Clear(); foreach (var w in _all) w.Free(); _all.Clear(); foreach (var r in new[] { _cin, _cmm, _cme, _cmt }) if (r.IsValid) RenderingServer.FreeRid(r); }
    }
}
