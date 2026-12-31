using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View.Sea;

// 岸上的树。地图太大，不全种下：镜头走到哪，哪附近一块一块（256 米见方）现种，位置由坐标定，走开再回来还是那几棵。
// 一公里半以外换成地形上抬起来的一层林冠；几百米以内的换成真的网格，太阳下有影子
public sealed partial class SeaCoast
{
    const float TileM = 256; sealed class Tile { public int X, Z; public PInst[][] D; public Rid[] Mm, Ins; public bool Near, Dead; public Vector3 C; public float R; }
    float _canopy = 11, _treeFar = 1500, _tall = 12; Species[] _kind = []; bool _open; ImageTexture _bark; Rid _tq; PBatch[][] _tb, _ts; readonly Dictionary<long, Tile> _tile = []; readonly ConcurrentQueue<Tile> _made = new(); int _busy; readonly List<long> _far = []; public int TreeN;

    void Woods(SeaStage s)
    {
        if (_bio.Trees <= 0 && _bio.Kinds.Length == 0) return; Trees.Open(); _open = true; var k = _bio.Kinds.Distinct().ToArray(); _kind = new Species[k.Length]; Parallel.For(0, k.Length, i => _kind[i] = new Species(k[i])); float h = 0; foreach (var n in _bio.Kinds) h += _kind[Array.IndexOf(k, n)].H; _tall = h / _bio.Kinds.Length; _canopy = Math.Clamp(_tall * .78f, 2, 18);
        _treeFar = s.Q.Level switch { 0 => 700, 1 => 1100, 2 => 1700, _ => 2600 }; _spc = new int[_bio.Kinds.Length]; for (int i = 0; i < _spc.Length; i++) _spc[i] = Array.IndexOf(k, _bio.Kinds[i]); _first = true;
    }
    int[] _spc = [];
    static long Key(int x, int z) => (long)(x + 4096) << 32 | (uint)(z + 4096);
    bool _first;
    IEnumerable<long> Want(SeaStage s, float r) { float ex = s.Eye.X, ez = s.Eye.Z; int n = (int)(r / TileM) + 1, x0 = (int)MathF.Floor(ex / TileM), z0 = (int)MathF.Floor(ez / TileM); for (int j = -n; j <= n; j++) for (int i = -n; i <= n; i++) { float cx = (x0 + i + .5f) * TileM, cz = (z0 + j + .5f) * TileM; if (MathF.Abs(cx) > _r.W * .93f || MathF.Abs(cz) > _r.W * .93f || (cx - ex) * (cx - ex) + (cz - ez) * (cz - ez) > (r + 180) * (r + 180)) continue; yield return Key(x0 + i, z0 + j); } }

    static uint H3(int x, int z, int k) { unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + k * 1274126177); h = (h ^ h >> 13) * 1103515245u; return h ^ h >> 16; } }
    Tile Plant(long key)
    {
        int tx = (int)(key >> 32) - 4096, tz = (int)(uint)key - 4096; var t = new Tile { X = tx, Z = tz }; float x0 = tx * TileM, z0 = tz * TileM; float hi = -99; for (int j = 0; j <= 4; j++) for (int i = 0; i <= 4; i++) hi = MathF.Max(hi, _r.Y(x0 + i * 64, z0 + j * 64)); if (hi < 2 || _kind.Length == 0) return t;
        const float D = 8.6f; int n = (int)(TileM / D); var o = new List<PInst>[_kind.Length]; for (int i = 0; i < o.Length; i++) o[i] = []; float lo = 1e9f; hi = -1e9f;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            uint a = H3(tx * n + i, tz * n + j, 1), b = H3(tx * n + i, tz * n + j, 2); float r1 = (a & 1023) / 1023f, r2 = (a >> 10 & 1023) / 1023f, r3 = (a >> 20 & 1023) / 1023f, r4 = (b & 1023) / 1023f, r5 = (b >> 10 & 1023) / 1023f, x = x0 + (i + .5f + (r1 - .5f) * .95f) * D, z = z0 + (j + .5f + (r2 - .5f) * .95f) * D, w = _c.Wood(x, z), tw = _c.Town(x, z);
            float p = w > .2f ? .35f + .65f * w : .006f + .035f * _bio.Trees + .05f * MathF.Min(1, tw * 2) * (_bio.Trees + .2f); if (r3 > p) continue; float y = _r.Y(x, z); if (y < 2.6f || _r.Slope(x, z) > .85f) continue; if (tw > .02f && Taken(x, z, 7)) continue;
            // 一片林子里总有一种占多数
            int g = (int)(H3((int)MathF.Floor(x / 130), (int)MathF.Floor(z / 130), 5) % (uint)_spc.Length), sp = _spc[r4 < .62f ? g : (int)(r5 * .999f * _spc.Length)]; var q = _kind[sp]; float sc = (.72f + .5f * r5) * (w > .2f ? .85f + .25f * w : .9f); var e = new PInst { A = r4, B = 1 }; e.Set(new Basis(Vector3.Up, r1 * 6.283f + r2 * 40), new Vector3(x, y - .25f * sc, z), sc); o[sp].Add(e); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y + q.H * sc);
        }
        if (hi < lo) return t; t.D = [.. o.Select(l => l.ToArray())]; t.C = new(x0 + TileM / 2, (lo + hi) / 2, z0 + TileM / 2); t.R = MathF.Sqrt(TileM * TileM * .5f + (hi - lo) * (hi - lo) * .25f) + 8; return t;
    }

    void LoadWoods(SeaStage s)
    {
        if (!_open) return; _bark = Assets.Tex("tex/bark.webp"); _tq = FxMesh.Quad(1); _tb = new PBatch[_kind.Length][]; _ts = new PBatch[_kind.Length][]; float snow = _bio == SeaCoastLook.Of("north") && s.Snow > 0 ? .4f : 0;
        for (int i = 0; i < _kind.Length; i++) { var q = _kind[i]; q.Upload(_bark, Vector3.One, snow); float r = q.Rad * 1.7f; _tb[i] = [new(q.Mesh[1], s.Scenario, false, r), new(q.Mesh[2], s.Scenario, false, r), new(_tq, s.Scenario, false, r, q.ImpMat)]; _ts[i] = [new(q.Mesh[3], s.Scenario, true, r), new(_tq, s.Scenario, true, r, q.ShMat)]; }
    }
    // 一块地上的树一次交给显卡，不用每帧管
    void Put(SeaStage s, Tile t)
    {
        if (t.D == null) return; t.Mm = new Rid[t.D.Length]; t.Ins = new Rid[t.D.Length]; for (int i = 0; i < t.D.Length; i++) { var d = t.D[i]; if (d.Length == 0) continue; TreeN += d.Length; var m = t.Mm[i] = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(m, _tq); RenderingServer.MultimeshAllocateData(m, d.Length, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); Rd.D.BufferUpdate(RenderingServer.MultimeshGetBufferRdRid(m), 0, (uint)(d.Length * 64), Rd.B<PInst>(d)); var n = t.Ins[i] = RenderingServer.InstanceCreate2(m, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(n, _kind[i].ImpMat); RenderingServer.InstanceGeometrySetCastShadowsSetting(n, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(n, new Aabb(t.C - new Vector3(TileM / 2 + 9, t.R, TileM / 2 + 9), new Vector3(TileM + 18, 2 * t.R, TileM + 18))); }
    }
    void Drop(Tile t) { if (t?.Mm == null) return; for (int i = 0; i < t.Mm.Length; i++) { if (t.Mm[i].IsValid) TreeN -= t.D[i].Length; Rd.FreeRs(ref t.Ins[i]); Rd.FreeRs(ref t.Mm[i]); } t.Mm = null; }

    void FrameWoods(SeaStage s)
    {
        if (!_open) return; float far = _treeFar * s.Fovk; if (far > 9000) far = 9000; bool all = s.Shot; if (_first) { _first = false; var mk = Want(s, _treeFar).ToArray(); var t = new Tile[mk.Length]; Parallel.For(0, mk.Length, i => t[i] = Plant(mk[i])); for (int i = 0; i < mk.Length; i++) { _tile[mk[i]] = t[i]; Put(s, t[i]); } } RenderingServer.MaterialSetParam(_mat, "treed", _treeFar);
        while (_made.TryDequeue(out var t)) { _busy--; long k = Key(t.X, t.Z); if (_tile.TryGetValue(k, out var q) && q == null) { _tile[k] = t; Put(s, t); } }
        foreach (long k in Want(s, _treeFar)) { if (_tile.ContainsKey(k)) continue; _tile[k] = null; if (all) { var t = Plant(k); _tile[k] = t; Put(s, t); } else if (_busy < 48) { _busy++; Task.Run(() => _made.Enqueue(Plant(k))); } else { _tile.Remove(k); break; } }
        _far.Clear(); float ex = s.Eye.X, ez = s.Eye.Z; foreach (var (k, t) in _tile) { if (t == null) continue; float dx = (t.X + .5f) * TileM - ex, dz = (t.Z + .5f) * TileM - ez; if (dx * dx + dz * dz > (_treeFar + 900) * (_treeFar + 900)) _far.Add(k); } foreach (long k in _far) { Drop(_tile[k]); _tile.Remove(k); }
        // 眼前的几块：逐棵挑粗细，加影子
        foreach (var a in _tb) foreach (var b in a) b.N = 0; foreach (var a in _ts) foreach (var b in a) b.N = 0; float n0 = 75 * s.Q.Detail / 2.3f * s.Fovk, n1 = 210 * s.Q.Detail / 2.3f * s.Fovk, sh = MathF.Min(s.Q.ShadowFar, 420), nr = MathF.Max(n1, sh);
        foreach (var t in _tile.Values)
        {
            if (t?.Mm == null) continue; float d0 = t.C.DistanceTo(s.Eye) - t.R; bool near = d0 < nr, shell = d0 > _treeFar; if (near != t.Near || shell != t.Dead) { t.Near = near; t.Dead = shell; foreach (var n in t.Ins) if (n.IsValid) RenderingServer.InstanceSetVisible(n, !near && !shell); } if (!near) continue;
            for (int i = 0; i < t.D.Length; i++) { float h = _kind[i].H * .5f, r = _kind[i].Rad * 1.3f; foreach (ref readonly var p in t.D[i].AsSpan()) { var c = new Vector3(p.Ox, p.Oy + h, p.Oz); float d = c.DistanceTo(s.Eye); if (s.Sees(c, r)) { if (d < n1 * 1.08f && d > n1 * .92f) { float k = (d / n1 - .92f) / .16f; ref var a = ref _tb[i][1].Add(); a = p; a.B = -MathF.Max(k, .004f); ref var b = ref _tb[i][2].Add(); b = p; b.B = k; } else { ref var a = ref _tb[i][d < n0 ? 0 : d < n1 ? 1 : 2].Add(); a = p; } } if (d < sh) { ref var a = ref _ts[i][d < 60 ? 0 : 1].Add(); a = p; } } }
        }
        foreach (var a in _tb) foreach (var b in a) b.Flush(); foreach (var a in _ts) foreach (var b in a) b.Flush();
    }
    void FreeWoods()
    {
        if (!_open) return; _open = false; foreach (var t in _tile.Values) Drop(t); _tile.Clear(); if (_tb != null) foreach (var a in _tb.Concat(_ts)) foreach (var b in a) b.Free(); _tb = _ts = null; foreach (var k in _kind) k.Free(); _kind = []; _bark?.Dispose(); _bark = null; Rd.FreeRs(ref _tq); Trees.Close();
    }
}
