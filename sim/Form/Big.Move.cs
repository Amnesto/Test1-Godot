using System;

namespace Era.Sim;

public sealed partial class BigBrain
{
    bool _reverse;
    float Top => (_ele ? U.State == UState.Rout ? 4.3f : U.Charge ? 5.1f : U.Run ? 3.1f : 1.7f
                      : U.State == UState.Rout ? 7.4f : U.Charge ? 9.4f : U.Run ? 6.6f : 2.4f)
                 * (K.Spd > 0 ? K.Spd : 1) * (1 - .3f * U.Fat);

    // 编队中心沿路走，窄处排成纵队。冲锋途中不让中心甩开被枪阵挡下来的大象。
    void March(float x, float z, float face)
    {
        var u = U; float speed = 0; int files = _files;
        if (float.IsFinite(x))
        {
            float d = M0.Hyp(x - u.X, z - u.Z);
            if (_path == null || B.Nav.Version != _version && B.T > _plan + 3 || M0.Hyp(x - _gx, z - _gz) > MathF.Max(10, d * .18f) || u.Order.T == Ord.Attack && B.T > _plan + 7)
            {
                _path = B.Nav.Route(_nav, u.X, u.Z, _gx = x, _gz = z, MathF.Min(16, u.Hw));
                _wp = 0; _version = B.Nav.Version; _plan = B.T;
            }
            while (_wp < _path.Count - 1 && M0.Hyp(_path[_wp].X - u.X, _path[_wp].Z - u.Z) < (_path[_wp].G != null || _path[_wp + 1].G != null ? 2 : 8)) _wp++;
            if (_wp < _path.Count)
            {
                var w = _path[_wp]; bool last = _wp == _path.Count - 1;
                if (!last || u.Order.T == Ord.Move || M0.Hyp(w.X - x, w.Z - z) > 12) { x = w.X; z = w.Z; }
                // 和命令给的宽度比较，不能用已经收窄的队宽，否则每刻都会变一次队形。
                if (w.W < 99) files = Math.Min(files, Math.Max(1, (int)((w.W - .5f) / Span)));
                d = M0.Hyp(x - u.X, z - u.Z);
                if (d <= .6f && last && u.Order.T == Ord.Move)
                {
                    face = u.Order.HasDir ? u.Order.Dir : u.Dir; Stop(); u.Want = face;
                }
                else if (d > .6f)
                {
                    face = MathF.Atan2(x - u.X, z - u.Z);
                    float cost = B.Nav.Cost(_nav, u.X, u.Z);
                    speed = MathF.Min(d / C.DT, Top * .91f / Math.Clamp(cost, 1, 4));
                    if (!_ele)
                    {
                        float pace = u.Charge ? 8.6f : _kite > B.T ? 5.6f : u.Run ? 5.4f : 2.1f;
                        speed = MathF.Min(d / C.DT, pace * (K.Spd > 0 ? K.Spd : 1) * (1 - .35f * u.Fat) / Math.Clamp(cost, 1, 4));
                        speed *= Math.Clamp(1.55f - u.Dis * .2f, .12f, 1);
                        if (u.Charge && u.Engaged > 0) speed *= .75f;
                    }
                    else
                    {
                        if (MathF.Abs(M0.Wrap(face - u.Dir)) > .65f) speed *= .15f;
                        if (u.Charge && u.Engaged > 0 && u.Dis > 2) speed *= .1f;
                        else if (u.Dis > 3) speed *= .6f;
                    }
                }
            }
        }
        // 编队的朝向决定下一组车位。掉头时左右翼互换编号，车辆仍须自己减速、转弯。
        // 若让车位随车轮缓慢转完半圈，翼车会被派到另一侧，回避的几秒都花在横穿队伍上。
        if (!_ele && float.IsFinite(face) && MathF.Abs(M0.Wrap(face - u.Dir)) > C.PI * .5f)
        {
            _reverse = !_reverse; u.Dir = M0.Wrap(face); Layout(files);
        }
        else if (_gaps ? _through <= B.T || files < u.Files : u.Files != Math.Min(files, u.N) || u.Ranks * u.Files < u.N) Layout(files);
        if (float.IsFinite(face)) u.Dir = M0.Wrap(M0.To(u.Dir, face, C.DT * (_ele ? .62f : .72f)));
        u.Speed = speed; u.Still = speed < .15f ? u.Still + C.DT : 0;
        u.X += MathF.Sin(u.Dir) * speed * C.DT; u.Z += MathF.Cos(u.Dir) * speed * C.DT;
    }

    public override void Men()
    {
        var m = B.M; var u = U; bool rout = u.State == UState.Rout;
        float dis = 0; var (s, c) = MathF.SinCos(u.Dir);
        for (int i = u.O; i < u.O + u.N0; i++)
        {
            if (m.Alive[i] != 1) continue;
            if (rout)
            {
                float h = Home(i);
                if (_flee != null && _flee.Ahead(m.X[i], m.Z[i], out float x, out float z)) h = MathF.Atan2(x - m.X[i], z - m.Z[i]);
                Drive(i, h + (m.Rnd[i] - .5f) * .9f, Top * m.Pc[i], 99, false); continue;
            }
            ref var a = ref _men[i - u.O];
            float dx = u.X + c * a.A + s * a.D - m.X[i], dz = u.Z - s * a.A + c * a.D - m.Z[i];
            float d = M0.Hyp(dx, dz); dis += MathF.Min(9, d);
            int j = m.Foe[i] = Nearest(i, _ele ? u.Charge ? 11.5f : 7 : u.Charge ? 7 : 4.4f, out float crowd);
            float h0 = u.Dir, q = 0, fd = 99, aim = 0;
            if (j >= 0)
            {
                float ex = m.Px[j] - m.X[i], ez = m.Pz[j] - m.Z[i];
                aim = MathF.Atan2(ex, ez); fd = M0.Hyp(ex, ez) - (B.Units[m.Un[j]].Big != BigK.No ? 1 : 0);
            }
            if (_ele && fd < (u.Charge ? 11.5f : 5) && MathF.Abs(M0.Wrap(aim - m.Dir[i])) < (u.Charge ? 1.5f : 1.15f))
            {
                h0 = aim; q = fd > 4 ? u.Charge ? Top : MathF.Min(Top, 1.6f) : u.Charge ? .7f : 0;
            }
            else if (u.Charge && u.Speed > .1f)
            {
                float ahead = d > 14 ? 4 : _ele ? 6 : 16;
                h0 = MathF.Atan2(dx + s * ahead, dz + c * ahead); q = Math.Clamp(u.Speed + (dx * s + dz * c) * .4f, 0, Top);
            }
            else if (u.Speed > .25f)
            {
                float vx = s * u.Speed + .35f * dx, vz = c * u.Speed + .35f * dz;
                // 超前不远时收缰等车位追上。反向追车位会让退出接战的车重新驶入人群。
                float forward = vx * s + vz * c;
                if (!_ele && forward < .25f * u.Speed && d < 9) { h0 = u.Dir; q = MathF.Max(0, forward); }
                else { h0 = MathF.Atan2(vx, vz); q = MathF.Min(Top, M0.Hyp(vx, vz)); }
            }
            else if (d > (m.V[i] > .25f ? 1.1f : _ele ? 2.6f : 3.2f))
            {
                h0 = MathF.Atan2(dx, dz); q = MathF.Min(Top, MathF.Max(.9f, d * .45f));
            }
            q /= 1 + crowd * (_ele ? .13f : K.Scy ? .10f : .16f);
            if (_ele && fd < 5.6f && B.Units[m.Un[j]] is { Pike: true, State: UState.Ok, Dis: < 1.8f, Morale: > 34 } e
                && MathF.Abs(M0.Wrap(m.Dir[i] + C.PI - e.Dir)) < 1.05f) q = MathF.Min(q, .25f);
            Drive(i, h0, q, u.Charge ? 99 : d, crowd > 0);
        }
        u.Dis = dis / Math.Max(1, u.N) * .5f;
    }

    int Nearest(int i, float radius, out float crowd)
    {
        var m = B.M; int j = -1; float best = radius * radius; crowd = 0;
        var (s, c) = MathF.SinCos(m.Dir[i]); float width = K.Scy ? 2.65f : 1.6f;
        foreach (int k in B.Grid.Around(m.X[i], m.Z[i], MathF.Max(6, radius)))
        {
            if (k == i || m.Alive[k] == 0 || B.FormF.In[k] >= 0) continue;
            var e = B.Units[m.Un[k]]; if (m.Alive[k] != 2 && !B.Foe(U, e) || e.Form == Form.Garrison) continue;
            float dx = m.Px[k] - m.X[i], dz = m.Pz[k] - m.Z[i], d = dx * dx + dz * dz, fw = dx * s + dz * c;
            if (fw > 1.8f && fw < 5.6f && MathF.Abs(dx * c - dz * s) < width) crowd += e.Big != BigK.No ? 4 : e.Horse ? 2 : 1;
            if (d < best) { j = k; best = d; }
        }
        return j;
    }

    void Drive(int i, float heading, float target, float d, bool crowded)
    {
        var m = B.M; float v = m.V[i], ad = MathF.Abs(M0.Wrap(heading - m.Dir[i]));
        float turn = target < .05f ? _ele ? .55f : .42f : _ele ? v < .6f ? .75f : v < 3 ? .85f : .55f : .38f + MathF.Min(.62f, .13f * v);
        if (_ele && ad > .9f) target = MathF.Min(target, ad > 1.8f ? .35f : 1.1f);
        if (!_ele && ad > .6f) target = MathF.Min(target, ad > 1.5f ? 2.2f : 4.5f);
        if (!_ele && d < 15 && ad > .3f)
        {
            float r = MathF.Min(6, d / (2 * (ad > 1.57f ? 1 : MathF.Sin(ad))));
            target = MathF.Min(target, MathF.Max(.32f, r * .38f / (1 - .13f * r) * .85f));
        }
        if (m.Stunned(i, B.T)) { target = turn = 0; }
        m.Dir[i] = M0.Wrap(M0.To(m.Dir[i], heading, turn * C.DT));
        v += Math.Clamp(target - v, -(_ele ? 2.4f : crowded ? 3.4f : 2.8f) * C.DT, (_ele ? 1.2f : 1.9f) * C.DT);
        m.V[i] = target == 0 && v < .15f ? 0 : v;
        m.X[i] += MathF.Sin(m.Dir[i]) * m.V[i] * C.DT; m.Z[i] += MathF.Cos(m.Dir[i]) * m.V[i] * C.DT;
        if (m.St[i] != Do.Melee || B.T > m.T0[i] + (_men[i - U.O].Stomp ? 1.9f : 1.65f))
            m.Set(i, v > .25f ? Do.March : U.Engaged > 0 ? Do.Guard : Do.Idle, B.T);
    }
}
