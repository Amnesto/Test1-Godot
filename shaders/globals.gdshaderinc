// 全场共用的天光、雾和云影。值由 src/View/Globals.cs 每帧填。
// 颜色都是线性的，亮度单位和网页版一样：漫反射 = 反照率 ×（.923·太阳·NdotL + 天光）
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
global uniform float g_time;   // 战场时间，秒；暂停时不走
global uniform vec4 g_wind;    // xyz 米每秒，w 风力 0..1
global uniform vec4 g_sun;     // xyz 指向太阳（夜里是月亮），w 现在的高度，度
global uniform vec4 g_suncol;  // 直射光颜色，w 晴朗程度（1 没有大团云影）
global uniform float g_night;  // 0 白天 1 夜里
global uniform float g_wet;    // 地面淋湿的程度 0..1
global uniform float g_snow;   // 落雪盖住的程度 0..1
global uniform vec4 g_zen;     // 天顶光
global uniform vec4 g_hor;     // 天边光
global uniform vec4 g_gnd;     // 地面反上来的光
global uniform vec4 g_fgc;     // 远处的雾色
global uniform vec4 g_glo;     // 朝太阳那边的雾色
global uniform vec4 g_fg;      // 雾：近处浓度倍数、远处浓度倍数、天幕遮蔽、日晕与云影

// 朝 n 的面收到的天光
vec3 g_amb(vec3 n) {
	vec3 c = n.y > 0. ? mix(g_hor.rgb, g_zen.rgb, n.y * .62) : mix(g_hor.rgb, g_gnd.rgb, -n.y);
	return c + g_hor.rgb * .10 * max(dot(n, normalize(vec3(g_sun.x, 0., g_sun.z))), 0.);
}

// 云影：1 全亮。乘在太阳光上
float g_cloud(vec2 p) {
	float n = textureLod(g_noise, p / 2600. + g_time * vec2(.0011, .0006), 0.).r * .65 + textureLod(g_noise, p / 900. + vec2(g_time * .002, 0.), 0.).g * .35;
	return mix(mix(mix(.86, .38, g_fg.w), 1., g_suncol.w * .93), 1., smoothstep(.62, .44, n));
}

// 雾：结果 = 颜色 * ex + col。空气先把蓝光散开，越远越蓝
void g_fog(vec3 w, vec3 cam, out vec3 col, out vec3 ex) {
	vec3 v = w - cam; float d = max(length(v), .001); v /= d; float h = max(cam.y + w.y, 0.) * .5;
	float k = 1. - exp(-d * .000145 * g_fg.x * exp(-max(h - 20., 0.) * .004) - d * d * 6e-9 * g_fg.y); k = min(k, mix(.94, .995, g_fg.z));
	vec3 f = mix(g_fgc.rgb, g_glo.rgb, pow(max(dot(v, g_sun.xyz), 0.), 6.) * .55 * g_fg.w);
	vec3 k3 = 1. - pow(vec3(1. - k), mix(vec3(.74, .96, 1.42), vec3(1.), g_fg.z)); ex = 1. - k3; col = f * mix(vec3(1.), vec3(.95, .99, 1.05), k * (1. - g_fg.z)) * k3;
}

// 给不透明材质用：把雾写进 FOG。引擎的 FOG 三个颜色只有一个浓度，多出来的那点差别先乘在 alb 上
vec4 g_haze(vec3 w, vec3 cam, inout vec3 alb) { vec3 c, e; g_fog(w, cam, c, e); float a = 1. - max(e.r, max(e.g, e.b)); alb *= e / max(1. - a, 1e-3); return vec4(c / max(a, 1e-4), a); }
