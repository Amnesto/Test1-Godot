using System;
using System.Collections.Generic;
using Godot;

namespace Era.Ui;

// 界面的样子：颜色、字体、控件。照网页版 index.html 的样式：深色半透明面板，直角，没有边框，标题宋体
public static class Look
{
    public static readonly Color Ink = new("efe9da"), Dim = new("b9b2a0"), Body = new("ddd6c5"), Pan = Rgba(24, 23, 19, .82f), Deep = Rgba(24, 23, 19, .94f), Solid = new("181713"), Bg = new("14130f"), Line = Rgba(239, 233, 218, .16f), Btn = new("3a372e"), BtnHi = new("4a4539"), Field = new("2a2822"), Dark = new("1a1915"), Hover = Rgba(255, 255, 255, .09f), Faint = Rgba(255, 255, 255, .12f),
        Ok = new("8fae5d"), Good = new("b4d684"), Note = new("e6cf9a"), Bad = new("e0573f"), BadT = new("f0917b"), Warn = new("d3a63c"), Hot = new("d4553a"), Orange = new("ff9e38"), Up = new("a9c97a"), Down = new("ef8a73"), CardOn = new("f1ebdc"), StX = new("ef7a63"), StW = new("f0c56a"), Blue = Rgba(38, 62, 128, .93f), Red = Rgba(142, 37, 30, .93f), Earth = Rgba(74, 69, 57, .95f);
    static Color Rgba(int r, int g, int b, float a) => new(r / 255f, g / 255f, b / 255f, a);
    public static float Scale = 1;                                                            // 界面缩放：一个界面单位是几个像素
    public static Font Sans, Bold, Serif, Black; public static Theme Theme;
    static readonly string[] SansN = ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans SC", "Noto Sans CJK SC", "Source Han Sans SC", "PingFang SC", "WenQuanYi Micro Hei", "sans-serif"], SerifN = ["Noto Serif SC", "Source Han Serif SC", "Noto Serif CJK SC", "STZhongsong", "Songti SC", "NSimSun", "SimSun", "serif"];

    // 英文界面换成西文字体打头，中文字体垫后（雅黑里的弯引号占一整个汉字宽）
    static readonly string[] SansE = ["Segoe UI", "Noto Sans", "Helvetica Neue", "Arial", .. SansN], SerifE = ["Palatino Linotype", "Book Antiqua", "Noto Serif", "Palatino", "Georgia", .. SerifN];
    public static void Fonts(bool en) { foreach (var f in new[] { Sans, Bold }) ((SystemFont)f).FontNames = en ? SansE : SansN; foreach (var f in new[] { Serif, Black }) ((SystemFont)f).FontNames = en ? SerifE : SerifN; }
    public static string North => Era.Sim.Lang.On ? "N" : "北";
    static SystemFont Sys(string[] names, int w) => new() { FontNames = names, FontWeight = w, Hinting = TextServer.Hinting.Light, SubpixelPositioning = TextServer.SubpixelPositioning.Auto, Antialiasing = TextServer.FontAntialiasing.Gray, DisableEmbeddedBitmaps = true };
    public static StyleBoxFlat Box(Color c, float l = 0, float t = 0, float r = 0, float b = 0) => new() { BgColor = c, ContentMarginLeft = l, ContentMarginTop = t, ContentMarginRight = r, ContentMarginBottom = b, AntiAliasing = false };
    static StyleBoxFlat Left(StyleBoxFlat s, Color c, int w) { s.BorderWidthLeft = w; s.BorderColor = c; return s; }
    static StyleBoxFlat Ring(StyleBoxFlat s, Color c, int w) { s.SetBorderWidthAll(w); s.BorderColor = c; return s; }

    public static void Init()
    {
        if (Theme != null) return; Sans = Sys(SansN, 400); Bold = Sys(SansN, 700); Serif = Sys(SerifN, 600); Black = Sys(SerifN, 900); var t = Theme = new Theme { DefaultFont = Sans, DefaultFontSize = 14 };
        t.SetColor("font_color", "Label", Ink); var no = new StyleBoxEmpty(); var foc = Ring(new StyleBoxFlat { DrawCenter = false }, new Color(1, 1, 1, .55f), 1);
        void B(string v, StyleBox n, StyleBox h, StyleBox on, StyleBox dis, Color f, Color fh, Color fo, Font font = null, int size = 14)
        {
            if (v != "Button") { t.AddType(v); t.SetTypeVariation(v, "Button"); } t.SetStylebox("normal", v, n); t.SetStylebox("hover", v, h); t.SetStylebox("pressed", v, on); t.SetStylebox("hover_pressed", v, on); t.SetStylebox("disabled", v, dis); t.SetStylebox("focus", v, no); t.SetColor("font_color", v, f); t.SetColor("font_hover_color", v, fh); t.SetColor("font_pressed_color", v, fo); t.SetColor("font_hover_pressed_color", v, fo); t.SetColor("font_focus_color", v, f); t.SetColor("font_disabled_color", v, new Color(f, .35f));
            t.SetColor("icon_normal_color", v, f); t.SetColor("icon_hover_color", v, fh); t.SetColor("icon_pressed_color", v, fo); t.SetColor("icon_hover_pressed_color", v, fo); t.SetColor("icon_focus_color", v, f); t.SetColor("icon_disabled_color", v, new Color(f, .35f)); if (font != null) t.SetFont("font", v, font); t.SetFontSize("font_size", v, size);
        }
        B("Button", Box(Btn, 12, 6, 12, 6), Box(BtnHi, 12, 6, 12, 6), Box(Ink, 12, 6, 12, 6), Box(new Color(Btn, .5f), 12, 6, 12, 6), Ink, Ink, Dark);
        B("Go", Box(Ink, 30, 10, 30, 10), Box(Colors.White, 30, 10, 30, 10), Box(Colors.White, 30, 10, 30, 10), Box(new Color(Ink, .35f), 30, 10, 30, 10), Dark, Dark, Dark, Serif, 20); t.SetColor("font_disabled_color", "Go", new Color(Dark, .8f));
        B("Seg", Box(new Color(0, 0, 0, .28f), 11, 7, 11, 7), Box(Hover, 11, 7, 11, 7), Box(Ink, 11, 7, 11, 7), Box(new Color(0, 0, 0, .28f), 11, 7, 11, 7), Ink, Ink, Dark);
        B("Pane", Box(Pan, 10, 6, 10, 6), Box(Btn, 10, 6, 10, 6), Box(Ink, 10, 6, 10, 6), Box(new Color(Pan, .5f), 10, 6, 10, 6), Ink, Ink, Dark, null, 13);
        B("Bare", Box(Colors.Transparent, 8, 4, 8, 4), Box(Hover, 8, 4, 8, 4), Box(Hover, 8, 4, 8, 4), Box(Colors.Transparent, 8, 4, 8, 4), Ink, Colors.White, Colors.White);
        B("Link", Box(Colors.Transparent, 4, 6, 4, 6), Box(Hover, 4, 6, 4, 6), Box(Hover, 4, 6, 4, 6), Box(Colors.Transparent, 4, 6, 4, 6), Ink, Colors.White, Colors.White);
        foreach (var (v, c) in new[] { ("CardBlue", Blue), ("CardRed", Red), ("CardEarth", Earth) }) B(v, Box(c, 22, 18, 22, 20), Box(c.Lightened(.10f), 22, 18, 22, 20), Box(c.Lightened(.14f), 22, 18, 22, 20), Box(new Color(c, .5f), 22, 18, 22, 20), Colors.White, Colors.White, Colors.White);
        t.SetStylebox("panel", "PanelContainer", Box(Pan, 12, 7, 12, 8)); t.SetStylebox("panel", "Panel", Box(Pan)); t.SetStylebox("panel", "PopupPanel", Box(Solid, 12, 10, 12, 10)); t.SetStylebox("panel", "TooltipPanel", Box(Rgba(24, 23, 19, .96f), 10, 5, 10, 6)); t.SetColor("font_color", "TooltipLabel", Ink); t.SetFontSize("font_size", "TooltipLabel", 13);
        t.SetStylebox("panel", "PopupMenu", Box(Solid, 4, 6, 4, 6)); t.SetStylebox("hover", "PopupMenu", Box(BtnHi)); t.SetColor("font_color", "PopupMenu", Ink); t.SetColor("font_hover_color", "PopupMenu", Colors.White); t.SetConstant("v_separation", "PopupMenu", 8); t.SetFontSize("font_size", "PopupMenu", 14);
        t.SetStylebox("normal", "LineEdit", Box(Field, 9, 6, 9, 6)); t.SetStylebox("focus", "LineEdit", Ring(new StyleBoxFlat { DrawCenter = false }, Warn, 1)); t.SetColor("font_color", "LineEdit", Ink); t.SetColor("font_placeholder_color", "LineEdit", new Color(Dim, .7f)); t.SetColor("caret_color", "LineEdit", Ink);
        t.SetStylebox("normal", "OptionButton", Box(Field, 10, 6, 10, 6)); t.SetStylebox("hover", "OptionButton", Box(Btn, 10, 6, 10, 6)); t.SetStylebox("pressed", "OptionButton", Box(Btn, 10, 6, 10, 6)); t.SetStylebox("disabled", "OptionButton", Box(new Color(Field, .5f), 10, 6, 10, 6)); t.SetStylebox("focus", "OptionButton", foc); t.SetColor("font_color", "OptionButton", Ink); t.SetColor("font_hover_color", "OptionButton", Colors.White); t.SetColor("font_pressed_color", "OptionButton", Ink); t.SetColor("font_focus_color", "OptionButton", Ink);
        t.SetStylebox("focus", "CheckButton", no); t.SetStylebox("focus", "CheckBox", no); foreach (var c in new[] { "CheckButton", "CheckBox" }) foreach (var q in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) t.SetStylebox(q, c, no);
        t.SetStylebox("slider", "HSlider", new StyleBoxFlat { BgColor = Faint, ContentMarginTop = 2, ContentMarginBottom = 2, AntiAliasing = false }); t.SetStylebox("grabber_area", "HSlider", new StyleBoxFlat { BgColor = Dim, ContentMarginTop = 2, ContentMarginBottom = 2, AntiAliasing = false }); t.SetStylebox("grabber_area_highlight", "HSlider", new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 2, ContentMarginBottom = 2, AntiAliasing = false });
        foreach (var c in new[] { "VScrollBar", "HScrollBar" }) { t.SetStylebox("scroll", c, Box(Colors.Transparent, 4, 4, 4, 4)); t.SetStylebox("scroll_focus", c, Box(Colors.Transparent, 4, 4, 4, 4)); t.SetStylebox("grabber", c, Box(new Color("5a5547"))); t.SetStylebox("grabber_highlight", c, Box(new Color("7a7462"))); t.SetStylebox("grabber_pressed", c, Box(new Color("9a937e"))); }
        t.SetColor("default_color", "RichTextLabel", Ink); foreach (var (k, f) in new[] { ("normal_font", Sans), ("bold_font", Bold), ("italics_font", Serif) }) t.SetFont(k, "RichTextLabel", f); foreach (var k in new[] { "normal_font_size", "bold_font_size" }) t.SetFontSize(k, "RichTextLabel", 13); t.SetFontSize("italics_font_size", "RichTextLabel", 15); t.SetStylebox("normal", "RichTextLabel", no); t.SetStylebox("focus", "RichTextLabel", no); t.SetStylebox("panel", "ScrollContainer", no);
    }

    // ---- 小工具：建控件 ----
    public static T Add<T>(this Node p, T c) where T : Node { p.AddChild(c); return c; }
    public static T Full<T>(this T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }
    public static T Fill<T>(this T c, bool h = true, bool v = false) where T : Control { if (h) c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; if (v) c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; return c; }
    public static T Pass<T>(this T c) where T : Control { c.MouseFilter = Control.MouseFilterEnum.Ignore; return c; }
    public static T Min<T>(this T c, float w, float h) where T : Control { c.CustomMinimumSize = new Vector2(w, h); return c; }
    public static Label Text(string s, int size = 14, Color? c = null, Font f = null, bool wrap = false) { var l = new Label { Text = s, MouseFilter = Control.MouseFilterEnum.Ignore }; if (size != 14) l.AddThemeFontSizeOverride("font_size", size); if (c is { } q) l.AddThemeColorOverride("font_color", q); if (f != null) l.AddThemeFontOverride("font", f); if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; } return l; }
    public static Button Push(string s, Action act, string kind = null, string tip = null, string icon = null, int isz = 18) { var b = new Button { Text = s, FocusMode = Control.FocusModeEnum.None }; if (kind != null) b.ThemeTypeVariation = kind; if (tip != null) b.TooltipText = tip; if (icon != null) { b.Icon = Ico.Get(icon, isz); if (Scale != 1) { b.AddThemeConstantOverride("icon_max_width", isz); } } if (act != null) b.Pressed += act; return b; }
    public static HBoxContainer Row(int gap = 8) { var b = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    public static VBoxContainer Col(int gap = 8) { var b = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    public static HFlowContainer Flow(int h = 8, int v = 8) { var b = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("h_separation", h); b.AddThemeConstantOverride("v_separation", v); return b; }
    public static MarginContainer Margin(float l, float t, float r, float b) { var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_left", (int)l); m.AddThemeConstantOverride("margin_top", (int)t); m.AddThemeConstantOverride("margin_right", (int)r); m.AddThemeConstantOverride("margin_bottom", (int)b); return m; }
    public static PanelContainer Panel(Color c, float l = 12, float t = 8, float r = 12, float b = 8, Color? edge = null, int ew = 4) { var p = new PanelContainer(); var s = Box(c, l, t, r, b); if (edge is { } e) Left(s, e, ew); p.AddThemeStyleboxOverride("panel", s); return p; }
    public static ScrollContainer Scroll(bool h = false) => new() { HorizontalScrollMode = h ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = h ? ScrollContainer.ScrollMode.Disabled : ScrollContainer.ScrollMode.Auto, FocusMode = Control.FocusModeEnum.None };
    public static RichTextLabel Rich(float w = 0, int size = 13) { var r = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart }; if (w > 0) r.CustomMinimumSize = new Vector2(w, 0); if (size != 13) { r.AddThemeFontSizeOverride("normal_font_size", size); r.AddThemeFontSizeOverride("bold_font_size", size); } return r; }
    public static Control Gap(float w = 0, float h = 0) => new() { CustomMinimumSize = new Vector2(w, h), MouseFilter = Control.MouseFilterEnum.Ignore };
    public static Control Push() => new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };

    // 一排互斥按钮
    public static HBoxContainer Seg<TV>(IReadOnlyList<(TV v, string t)> L, TV cur, Action<TV> on, List<(Button b, TV v)> keep = null)
    {
        var r = Row(2); var g = new ButtonGroup(); foreach (var (v, t) in L) { var b = Push(t, null, "Seg"); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = EqualityComparer<TV>.Default.Equals(v, cur); b.Pressed += () => on(v); r.AddChild(b); keep?.Add((b, v)); } return r;
    }
    public static OptionButton Pick<TV>(IReadOnlyList<(TV v, string t)> L, TV cur, Action<TV> on) { var o = new OptionButton { FocusMode = Control.FocusModeEnum.None, FitToLongestItem = false }; int s = 0; for (int i = 0; i < L.Count; i++) { o.AddItem(L[i].t); if (EqualityComparer<TV>.Default.Equals(L[i].v, cur)) s = i; } o.Selected = s; o.ItemSelected += i => on(L[(int)i].v); return o; }

    public static string Num(double v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
    public static string Clock(float s) { int v = (int)MathF.Max(0, MathF.Ceiling(s)); return $"{v / 60}:{v % 60:00}"; }
    public static string Hex(Color c) => "#" + c.ToHtml(false);
    public static string C(string s, Color c) => $"[color={Hex(c)}]{s}[/color]";
    public static string Esc(string s) => s.Replace("[", "[lb]");
    public static Color Morale(float m) => m > 62 ? Ok : m > 34 ? Warn : Hot;
    // 阵营色上写什么颜色的字看得清
    public static Color On(Color c) => c.R * .30f + c.G * .59f + c.B * .11f > .62f ? Dark : Colors.White;
}