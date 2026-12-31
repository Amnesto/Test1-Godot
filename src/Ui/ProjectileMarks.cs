using System;
using Godot;

namespace Era.Ui;

// 海陆共用的弹体标记，尖端对着弹体。每个标记用一只深色外三角和一只阵营色内三角。
sealed class ProjectileMarks
{
    Vector2[] _p = new Vector2[96];
    Color[] _c = new Color[96];
    int[] _i = new int[96];
    int _n;
    public int Count => _n / 6;
    public void Clear() => _n = 0;

    public void Add(Vector2 p, float s, Color team)
    {
        if (_n + 6 > _p.Length)
        {
            Array.Resize(ref _p, _p.Length * 2);
            Array.Resize(ref _c, _p.Length);
            Array.Resize(ref _i, _p.Length);
        }
        void V(float x, float y, Color k) { _p[_n] = p + new Vector2(x, y); _c[_n] = k; _i[_n] = _n; _n++; }
        var d = new Color(.05f, .05f, .04f, .85f);
        var c = team.Lerp(Colors.White, .25f);
        V(-s - 1.6f, -s * 1.5f - 1.2f, d); V(s + 1.6f, -s * 1.5f - 1.2f, d); V(0, 2.2f, d);
        V(-s, -s * 1.5f, c); V(s, -s * 1.5f, c); V(0, 0, c);
    }

    public void Draw(Rid canvas)
    {
        if (_n > 0) RenderingServer.CanvasItemAddTriangleArray(canvas, _i.AsSpan(0, _n), _p.AsSpan(0, _n), _c.AsSpan(0, _n), default, default, default, default, -1);
    }
}
