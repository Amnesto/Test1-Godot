using System;
using System.Collections.Generic;
using System.Text.Json;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Ui;

// 玩家的设置，存在 user://settings.cfg；上次的配兵存在 user://last.json
public static class Prefs
{
    public static int Quality = 2, Window, UiScale, FpsCap, Keep; public static float Far, Res; public static bool Vsync = true, Fps = true, Banners = true, Edge = true, Coach = true, CoachW = true, CoachS = true, Backdrop = true; public static float Vol = .8f, VolSfx = 1, VolMus = .7f, PanSpeed = 1, RotSpeed = 1;
    public static string Speak = ""; // 界面语言，空的是还没定
    // Quality 0..3；Window 0 窗口 1 无边框全屏 2 独占全屏；UiScale 百分数，0 自动；Far 0 自动，否则细节距离倍数；Res 0 自动，否则 3D 分辨率比例；Keep 自动档力保的帧数，0 按屏幕
    public static event Action Changed; const string F = "user://settings.cfg"; static bool _loaded; public static bool Frozen; // Frozen：测试时不往 user:// 写

    public static void Load()
    {
        if (_loaded) return; _loaded = true; var c = new ConfigFile(); var e = c.Load(F); Speak = c.GetValue("ui", "lang", "").AsString(); if (!Array.Exists(Lang.All, q => q.k == Speak)) Speak = e == Error.Ok || OS.GetLocaleLanguage() is "zh" or "ja" ? Lang.Zh : "en"; // 没选过：玩过的还是中文，头一回开看系统是什么语言
        if (e != Error.Ok) { if (e != Error.FileNotFound) GD.PushWarning("设置读不出来，用默认值：" + e); return; }
        int I(string s, string k, int d) => c.GetValue(s, k, d).AsInt32(); float N(string s, string k, float d) { float v = c.GetValue(s, k, d).AsSingle(); return float.IsFinite(v) ? v : d; } bool B(string s, string k, bool d) => c.GetValue(s, k, d).AsBool();
        Quality = Math.Clamp(I("video", "quality", 2), 0, 3); Far = Math.Clamp(N("video", "far", 0), 0, 4); Res = Math.Clamp(N("video", "res", 0), 0, 1); Vsync = B("video", "vsync", true); Window = Math.Clamp(I("video", "window", 0), 0, 2); FpsCap = Math.Clamp(I("video", "cap", 0), 0, 500); Keep = Math.Clamp(I("video", "keep", 0), 0, 240); UiScale = Math.Clamp(I("ui", "scale", 0), 0, 300); Fps = B("ui", "fps", true); Banners = B("ui", "banners", true); Coach = B("ui", "coach", true); CoachW = B("ui", "coach_w", true); CoachS = B("ui", "coach_s", true); Backdrop = B("ui", "backdrop", true);
        Edge = B("input", "edge", true); PanSpeed = Math.Clamp(N("input", "pan", 1), .3f, 3); RotSpeed = Math.Clamp(N("input", "rot", 1), .3f, 3); Vol = Math.Clamp(N("audio", "all", .8f), 0, 1); VolSfx = Math.Clamp(N("audio", "sfx", 1), 0, 1); VolMus = Math.Clamp(N("audio", "music", .7f), 0, 1);
    }
    public static void Save()
    {
        if (Frozen) { Changed?.Invoke(); return; } var c = new ConfigFile(); c.SetValue("video", "quality", Quality); c.SetValue("video", "far", Far); c.SetValue("video", "res", Res); c.SetValue("video", "vsync", Vsync); c.SetValue("video", "window", Window); c.SetValue("video", "cap", FpsCap); c.SetValue("video", "keep", Keep); c.SetValue("ui", "lang", Speak); c.SetValue("ui", "scale", UiScale); c.SetValue("ui", "fps", Fps); c.SetValue("ui", "banners", Banners); c.SetValue("ui", "coach", Coach); c.SetValue("ui", "coach_w", CoachW); c.SetValue("ui", "coach_s", CoachS); c.SetValue("ui", "backdrop", Backdrop);
        c.SetValue("input", "edge", Edge); c.SetValue("input", "pan", PanSpeed); c.SetValue("input", "rot", RotSpeed); c.SetValue("audio", "all", Vol); c.SetValue("audio", "sfx", VolSfx); c.SetValue("audio", "music", VolMus); var e = c.Save(F); if (e != Error.Ok) GD.PushError("设置存不下来：" + e); Changed?.Invoke();
    }

    // 窗口、垂直同步、音量。test：截图和量帧数时不动窗口和垂直同步
    public static void ApplyWindow(Window w, bool test)
    {
        if (!test) { var m = Window switch { 1 => DisplayServer.WindowMode.Fullscreen, 2 => DisplayServer.WindowMode.ExclusiveFullscreen, _ => DisplayServer.WindowMode.Windowed }; var cur = DisplayServer.WindowGetMode(); if (Window == 0 ? cur is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen : cur != m) DisplayServer.WindowSetMode(m); DisplayServer.WindowSetVsyncMode(Vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled); Engine.MaxFps = FpsCap; }
        ApplyScale(w); ApplyVolume();
    }
    // 自动：先按系统缩放，屏幕像素多再放大一点（1440 行是 1.2 倍）
    public static float AutoScale(Vector2I size) { float dpi = Math.Max(1, DisplayServer.ScreenGetDpi() / 96f); if (dpi > 3) dpi = 1; return dpi * Math.Clamp(size.Y / (1200f * dpi), Math.Min(1, size.Y / (820f * dpi)), 1.25f); }
    public static bool ApplyScale(Window w) { float s = UiScale > 0 ? UiScale / 100f : AutoScale(w.Size); s = MathF.Round(Math.Clamp(s, .6f, 3) * 20) / 20; bool ch = MathF.Abs(s - Look.Scale) > .001f; Look.Scale = s; if (MathF.Abs(w.ContentScaleFactor - s) > .001f) w.ContentScaleFactor = s; return ch; }
    public static void ApplyVolume() { Bus("Master", Vol); Bus("Sfx", VolSfx); Bus("Music", VolMus); }
    static void Bus(string n, float v) { int i = AudioServer.GetBusIndex(n); if (i < 0) { i = AudioServer.BusCount; AudioServer.AddBus(); AudioServer.SetBusName(i, n); AudioServer.SetBusSend(i, "Master"); } AudioServer.SetBusMute(i, v <= .001f); AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(MathF.Max(v, .001f))); }

    public static void ApplyView(Viewport v, Quality q) { q.Level = Quality; q.Far = Far > 0 ? Far : 1; q.Scale = Res > 0 ? Res : 1; q.Auto = Far == 0 || Res == 0; Render(v, q); }
    public static void Render(Viewport v, Quality q) { v.Msaa3D = q.Msaa switch { 0 => Viewport.Msaa.Disabled, 8 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Msaa4X }; v.Scaling3DMode = q.Scale < .999f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear; v.Scaling3DScale = q.Scale; }

    // ---- 上次的配兵 ----
    static readonly JsonSerializerOptions Js = new() { IncludeFields = true, WriteIndented = false }; const string L = "user://last.json"; static readonly Dictionary<string, string> _mem = [];
    public static T LoadLast<T>(string key) where T : class, new()
    {
        if (Frozen) return _mem.TryGetValue(key, out var m) ? JsonSerializer.Deserialize<T>(m, Js) : new T(); if (!FileAccess.FileExists(L)) return new T(); try { using var f = FileAccess.Open(L, FileAccess.ModeFlags.Read); using var d = JsonDocument.Parse(f.GetAsText()); return d.RootElement.TryGetProperty(key, out var e) ? JsonSerializer.Deserialize<T>(e.GetRawText(), Js) ?? new T() : new T(); } catch (JsonException e) { GD.PushWarning("上次的配兵读不出来，用默认值：" + e.Message); return new T(); }
    }
    public static void SaveLast(string key, object v)
    {
        if (Frozen) { _mem[key] = JsonSerializer.Serialize(v, v.GetType(), Js); return; } var all = new Dictionary<string, JsonElement>(); if (FileAccess.FileExists(L)) try { using var f = FileAccess.Open(L, FileAccess.ModeFlags.Read); foreach (var p in JsonDocument.Parse(f.GetAsText()).RootElement.EnumerateObject()) all[p.Name] = p.Value.Clone(); } catch (JsonException) { all.Clear(); }
        all[key] = JsonSerializer.SerializeToElement(v, v.GetType(), Js); using var o = FileAccess.Open(L, FileAccess.ModeFlags.Write); if (o == null) { GD.PushError("配兵存不下来：" + FileAccess.GetOpenError()); return; } o.StoreString(JsonSerializer.Serialize(all, Js));
    }
}

// 自动档：帧数不够就先降分辨率，再降细节距离；宽裕了再往上加。天空部件里也有一套，给不经界面直接开的仗用；从界面开的仗只听这一套（Loader 把 Q.Auto 关掉）
public sealed class Pace
{
    static readonly (float s, float f)[] Lad = [(.5f, .5f), (.58f, .55f), (.68f, .6f), (.78f, .7f), (.88f, .8f), (1, .85f), (1, 1), (1, 1.25f), (1, 1.6f), (1, 2.1f)]; const int Full = 6;
    int _lv = Full, _n = -60, _downs; double _sum, _gpu, _now, _hold, _wait, _upAt, _before, _stuck, _ms; public Pace() => Reset(); // _n 从负数起：头一秒还在编译着色器，不算
    public void Reset() { _lv = Full; _n = -60; _downs = 0; _sum = _gpu = _now = _hold = _stuck = 0; _wait = 12; _upAt = -1e9; _ms = 1000 / Goal; }
    // 力保多少帧。自动：屏幕刷新率的六成，最少 57，最多 90；设了帧数上限就不超过它
    public static float Goal { get { float hz = DisplayServer.ScreenGetRefreshRate(), g = Prefs.Keep > 0 ? Prefs.Keep : Math.Clamp((hz > 0 ? hz : 60) * .62f, 57, 90); if (hz > 0 && Prefs.Vsync) g = MathF.Min(g, hz * .95f); return Prefs.FpsCap > 0 ? MathF.Min(g, Prefs.FpsCap * .95f) : g; } }
    // gpu 毫秒：垂直同步开着时每帧总是一样长，要看显卡真正忙了多久
    public void Step(double dt, double gpu, Viewport v, Quality q)
    {
        _now += dt; if (Prefs.Far > 0 && Prefs.Res > 0 || _now < _stuck || _n++ < 0) return; _sum += Math.Min(200, dt * 1000); _gpu += gpu; if (_n < 60) return; double f = _sum / _n, g = _gpu / _n; _sum = _gpu = 0; _n = 0; int to = _lv;
        if (f > _ms * 1.12)
        {
            // 连着降了五档还快不了多少，说明卡在别处（模拟、别的程序），画质放回去，过两分钟再看
            if (_downs == 0) _before = f; if (_downs >= 5 && f > _before * .94) { to = Full; _downs = 0; _stuck = _now + 120; } else if (_lv > 0) { to = _lv - 1; _downs++; if (_now - _upAt < 20) _wait = Math.Min(240, _wait * 2); _hold = _now + _wait; }
        }
        else { _downs = 0; if (f < _ms * 1.05 && g < _ms * .6 && _now > _hold && _lv < Lad.Length - 1) { to = _lv + 1; _upAt = _now; _hold = _now + 3; } }
        if (to == _lv) return; _lv = to; if (Prefs.Far == 0) q.Far = Lad[to].f; if (Prefs.Res == 0) q.Scale = Lad[to].s; Prefs.Render(v, q); _n = -20;
    }
}