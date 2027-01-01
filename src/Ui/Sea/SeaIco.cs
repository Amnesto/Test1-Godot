using System;
using Era.Sim;
using Godot;
using System.Collections.Generic;

namespace Era.Ui.Sea;

// 海战的图标。船型和命令按钮的路径从网页版 nv_set.js 的 IC、nv_ui.js 的 OI 搬来，网页版没有的（鱼雷、布雷、雷达、声呐、机种）另画。24×24，n_ 是船型，n_c_ 是命令。写法同 Ico
// 小按钮的底子：和主题里的 Pane 一个颜色，边距自己定。节点还没进场景时取不到主题，所以不从主题里拷
public static partial class SeaBox
{
    public static Button Slim(Button b, float x, float y) { foreach (var (s, c) in new[] { ("normal", Look.Pan), ("hover", Look.Btn), ("pressed", Look.Ink), ("hover_pressed", Look.Ink), ("disabled", Look.Pan with { A = .5f }) }) b.AddThemeStyleboxOverride(s, Look.Box(c, x, y, x, y)); return b; }
    // 一行字的小控件：写不下先缩小再压扁，战报的表格用
    public sealed partial class Line : Control
    {
        public readonly string S; readonly int _z; readonly Color _c; public Line(string s, float w, int z, Color c) { S = s; _z = z; _c = c; CustomMinimumSize = new Vector2(w, MathF.Ceiling(Look.Sans.GetHeight(z))); MouseFilter = MouseFilterEnum.Ignore; } public override void _Notification(int n) { if (n == NotificationResized) QueueRedraw(); }
        public bool Cut => Look.Sans.GetStringSize(Lang.T(S), HorizontalAlignment.Left, -1, Math.Min(_z, 10)).X * .7f > Size.X + .5f; public override void _Draw() => Fit(this, Look.Sans, S, 0, (Size.Y - Look.Sans.GetHeight(_z)) / 2 + Look.Sans.GetAscent(_z), Size.X, _z, _c);
    }
    // 写在 w 宽里的一行字：先缩小到 min 号，再横着压扁到七成，实在放不下才截
    public static void Fit(CanvasItem c, Font f, string s, float x, float y, float w, int z, Color col, bool right = false, int min = 10)
    {
        if (w < 8 || s == "") return; s = Lang.T(s); float W(string t) => f.GetStringSize(t, HorizontalAlignment.Left, -1, z).X; float n = W(s); while (z > min && n > w) { z--; n = W(s); } float k = n > w ? MathF.Max(.7f, w / n) : 1; if (n * k > w + .5f) { while (s.Length > 1 && W(s + "…") * k > w) s = s[..^1]; s += "…"; n = W(s); }
        if (right) x += w - n * k; if (k == 1) { c.DrawString(f, new Vector2(x, y), s, HorizontalAlignment.Left, -1, z, col); return; } c.DrawSetTransform(new Vector2(x, y), 0, new Vector2(k, 1)); c.DrawString(f, Vector2.Zero, s, HorizontalAlignment.Left, -1, z, col); c.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
public static class SeaIco
{
    public static readonly Dictionary<string, string> P = new()
    {
        ["n_cv"] = "<path d='M1 14h22l-2.5 5H4zM13 8.5h2V7h3v1.5h1.5V13H13zM16 3h1v4h-1zM3 9.2l3.2.9 1.2-2 .9.1-.3 2.3 2.3.6v.9l-2.5-.1L6 13.5l-.8-.1.5-1.6-2.8-1.6z'/>",
        ["n_bb"] = "<path d='M1 14.5h22L20.5 19H3.5zM4 11h4.5v2.7H4zM15 11h4.5v2.7H15zM1.5 11.7H4v.9H1.5zM19.5 11.7H22v.9h-2.5zM10 4.5h1.5V2h1v2.5H14v9.2h-4z'/>",
        ["n_sail"] = "<path d='M11 1.5h1.5V18H11zM4 4h6.3v5.5H3.5zM13.2 4H19l.6 5.5h-6.4zM2.5 10.5h7.8V16H2zM13.2 10.5h7l.8 5.5h-7.8zM1.5 18.5h21L20 23H4z'/>",
        ["n_oar"] = "<path d='M1 13h22l-3 5H4zM6 18.5 4.2 23H3l1.5-4.5zM11 18.5 9.7 23H8.5l1.2-4.5zM16 18.5 14.7 23h-1.2l1.2-4.5zM11.2 2h1.4v10.2h-1.4zM13.3 3c3.5 2 5 5 5 8.5h-5z'/>",
        ["n_can"] = "<path d='M1 12c6 3 16 3 22 0-1 5-5 6.5-11 6.5S2 17 1 12zM7 6.5a1.7 1.7 0 1 1 3.4 0 1.7 1.7 0 0 1-3.4 0M13.6 6.5a1.7 1.7 0 1 1 3.4 0 1.7 1.7 0 0 1-3.4 0M6.7 9h4v3.5h-4zM13.3 9h4v3.5h-4z'/>",
        ["n_steam"] = "<path d='M1 15h22l-2.5 6H3.5zM5 10.5h4V14H5zM15 10.5h4V14h-4zM10.5 5h3v9h-3zM2 11.5h3v1.2H2zM19 11.5h3v1.2h-3zM11 1.5c2.5-1 5 1 8-.2-1.5 3-5 3.2-8 2.2z'/>",
        ["n_tb"] = "<path d='M1 15.5 23 14l-1.5 4.5H3zM8 10.5h3.5V15H8zM13.5 9h2v6h-2zM2 21h9l2 1-2 1H2z'/>",
        ["n_dd"] = "<path d='M1 14.5 23 12.5l-1.2 5H3zM15 8h3.5v4.7H15zM11.5 6.5h2.2v6.5h-2.2zM7.8 6.5H10V13H7.8zM17 2.5h.9V8H17zM3 11h3.5v1.1H3z'/>",
        ["n_sub"] = "<path d='M1 15.5c4-2 17-2 22 0-3 3-19 3-22 0zM9.5 8.5h5v5.3h-5zM12.5 3h1v5.5h-1zM13.5 3h2v1h-2z'/>",
        ["n_c_mfp"] = "<path d='M20.5 2.5c-4 .2-7 1.7-9.4 4.2L5.7 12.3l-3.2.7 2 2 3.5.5.5 3.5 2 2 .7-3.2 5.6-5.4c2.5-2.4 3.5-5.9 3.7-9.9zM4.2 17 2 22l5-2.2z'/>",
        ["n_c_fly"] = "<path d='M10.7 2.5c.5-1.3 2.1-1.3 2.6 0l.5 5.5 8.7 3.3v2.5l-8.7-1-.5 5 2.7 2v1.7L12 20.7l-4 .8v-1.7l2.7-2-.5-5-8.7 1v-2.5L10.2 8z'/>",
        ["n_c_recall"] = "<path d='M2 18.5h20V21H2zM13 3.5 7 9h4v2.5c0 2.5 2 4.5 4.5 4.5H20v-2.5h-4.5a2 2 0 0 1-2-2V9h5z'/>",
        ["n_c_under"] = "<path d='M1 7c3-2 5 2 8 0s5 2 8 0 4 1 6 0v2c-2 1-3-2-6 0s-5-2-8 0-5-2-8 0z'/><path d='M12 11c4 0 7 2.5 8.5 5-1.5 2.5-4.5 5-8.5 5s-7-2.5-8.5-5C5 13.5 8 11 12 11zm0 2.2a2.8 2.8 0 1 0 0 5.6 2.8 2.8 0 0 0 0-5.6z'/>",
        ["n_c_free"] = "<path d='M12 2 14 10l8 2-8 2-2 8-2-8-8-2 8-2z'/>",
        ["n_c_line"] = "<path d='M10.5 1h3l1 3-1 3h-3l-1-3zM10.5 9h3l1 3-1 3h-3l-1-3zM10.5 17h3l1 3-1 3h-3l-1-3z'/>",
        ["n_c_stop"] = "<path d='M5 5h14v14H5z'/>",
        ["n_c_board"] = "<path d='M3 21 17 7l-1.5-1.5L22 2l-3.5 6.5L17 7l1.3 1.3L5 22z'/><path d='m12 8 5 5-1.4 1.4-5-5z'/>",
        ["n_c_ram"] = "<path d='M2 9h9l3-5 8 8-8 8-3-5H2z'/>",
        ["n_c_flee"] = "<path d='M11 4 3 12l8 8v-5h10V9H11z'/>",
        ["n_c_dive"] = "<path d='M10 2h4v9h5l-7 8-7-8h5zM2 20c3-1.6 5 1.6 8 0s5 1.6 8 0l4 0v1.6H2z'/>",
        ["n_c_smoke"] = "<path d='M2 19h20v2H2zM4 17a3.5 3.5 0 0 1 .5-7A5 5 0 0 1 14 8.5 4 4 0 0 1 20.5 12 2.8 2.8 0 0 1 20 17z'/>",
        ["n_c_sail"] = "<path d='M11.2 1h1.6v22h-1.6zM4 3c5 1.6 11 1.6 16 0-1.4 4-1.4 6 0 9-5 1.6-11 1.6-16 0 1.4-3 1.4-5 0-9M3 14c6 1.6 12 1.6 18 0-1 2.5-1 4 0 6-6 1.5-12 1.5-18 0 1-2 1-3.5 0-6'/>",
        ["n_c_speed"] = "<path d='M12 4.5A10 10 0 0 0 2 14.5h2.3a7.7 7.7 0 0 1 15.4 0H22a10 10 0 0 0-10-10zM17 9l-6.2 3.7a2.3 2.3 0 1 0 2.9 2.9zM2 17h5v2H2zM17 17h5v2h-5z'/>",
        ["n_c_fire"] = "<path d='M2 9h12v6H2zM15.5 10.5l6-3-3 4.5 3 4.5-6-3z'/>",
        ["n_c_shot"] = "<path d='M12 4a8 8 0 1 0 .01 0M8.5 8.5a5 5 0 0 1 4-1.5l-.3 1.5a3.5 3.5 0 0 0-2.6 1z' fill-rule='evenodd'/>",
        ["n_c_aim"] = "<path fill-rule='evenodd' d='M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18m0 2.2a6.8 6.8 0 1 0 0 13.6 6.8 6.8 0 0 0 0-13.6'/><path d='M11 1h2v7h-2zM11 16h2v7h-2zM1 11h7v2H1zM16 11h7v2h-7z'/>",
        ["n_c_guard"] = "<path d='M12 1.5 21 4.5v7c0 5.5-3.8 9.3-9 11.5-5.2-2.2-9-6-9-11.5v-7z'/>",
        ["n_c_circle"] = "<path fill-rule='evenodd' d='M12 3a9 9 0 0 1 9 9h2.5l-3.7 4.5L16 12h2.6A6.6 6.6 0 1 0 12 18.6V21a9 9 0 1 1 0-18'/>",
        ["n_c_torp"] = "<path d='M2 10.2h12.5c3 0 5 .9 6.5 1.8-1.5.9-3.5 1.8-6.5 1.8H2z'/><path d='M1 7.5h2.2v9H1zM4.5 8.2h1.8v7.6H4.5z'/><path d='M8 17.5h8v1.6H8zM11 20.2h8v1.6h-8z'/>",
        ["n_c_torpgo"] = "<path d='M9 10.2h8c2.5 0 4.3.9 5.7 1.8-1.4.9-3.2 1.8-5.7 1.8H9z'/><path d='M1 6h6v2H1zM1 11h6v2H1zM1 16h6v2H1z'/>",
        ["n_c_mine"] = "<path d='M12 6a6.5 6.5 0 1 1 0 13 6.5 6.5 0 0 1 0-13'/><path d='M11 1.5h2v4h-2zM11 19.5h2v3h-2zM1.5 11.5h4v2h-4zM18.5 11.5h4v2h-4zM4.3 4l1.4-1.4 3 3L7.3 7zM19.7 4l-1.4-1.4-3 3L16.7 7z'/>",
        ["n_c_radar"] = "<path fill-rule='evenodd' d='M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20m0 2a8 8 0 1 0 0 16 8 8 0 0 0 0-16'/><path d='M12 12 18.5 6.5A8.5 8.5 0 0 1 20.5 12z'/><circle cx='8.5' cy='9' r='1.5'/><circle cx='9.5' cy='15.5' r='1.2'/>",
        ["n_c_sonar"] = "<path d='M2 3h20v2.2H2z'/><path d='M10.5 7h3v3h-3z'/><path d='M6.5 11.2 8 10a5.5 5.5 0 0 0 8 0l1.5 1.2a7.6 7.6 0 0 1-11 0M3.8 14l1.5-1.3a9.5 9.5 0 0 0 13.4 0l1.5 1.3a11.6 11.6 0 0 1-16.4 0M1.5 17l1.5-1.3c5 5 13 5 18 0l1.5 1.3c-6 6-15 6-21 0'/>",
        ["n_c_follow"] = "<path fill-rule='evenodd' d='M12 5c5 0 8.5 3.5 10.5 7-2 3.5-5.5 7-10.5 7S3.5 15.5 1.5 12C3.5 8.5 7 5 12 5m0 2.6a4.4 4.4 0 1 0 0 8.8 4.4 4.4 0 0 0 0-8.8'/><circle cx='12' cy='12' r='2.3'/>",
        ["n_c_wind"] = "<path d='M12 1 18 14l-4.5-1.6V23h-3V12.4L6 14z'/>",
        ["n_c_star"] = "<path d='m12 2 2.9 6.6 7.1.7-5.4 4.7 1.6 7L12 17.3 5.8 21l1.6-7L2 9.3l7.1-.7z'/>",
        ["n_c_all"] = "<path d='M1 7h9l-1.5 3h-6zM14 7h9l-1.5 3h-6zM7 15h10l-1.7 3.5H8.7z'/><path d='M4.5 2.5H6V6H4.5zM17.5 2.5H19V6h-1.5zM11 9.5h1.8V14H11z'/>",
        ["n_c_plane_f"] = "<path d='M11 1.5h2l.7 4H22v4h-8.3l-.7 8.5h3.5V21h-9v-3H11l-.7-8.5H2v-4h8.3z'/>",
        ["n_c_plane_d"] = "<path d='M11 1h2l.6 3H23v3.6h-9.3L13 15h4v2.5H7V15h4l-.7-7.4H1V4h9.4z'/><circle cx='12' cy='21' r='2'/>",
        ["n_c_plane_t"] = "<path d='M11 1h2l.6 3H23v3.6h-9.3L13 13h4v2.5H7V13h4l-.7-5.4H1V4h9.4z'/><path d='M5 18.5h11l3 1.5-3 1.5H5z'/>",
        ["n_c_plane_h"] = "<path d='M1 4h22v1.7H13v2.6h1.5c3 0 5 2.2 5 4.9 0 1.7-1.3 2.8-3 2.8H9.5c-1.7 0-2.9-1.2-3.2-2.8L6 11.5 2.5 10.8V7h1.6l.9 1.8 6 .2V5.7H1z'/><path d='M7 18.5h12v1.7H7z'/>",
    };
}
