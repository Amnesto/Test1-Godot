// 天空部件的 globals.gdshaderinc 不在时用的替补：同名同义，数值是晴天正午。开发小场景只开植物时靠它
global uniform sampler2D g_noise : filter_linear_mipmap, repeat_enable;
#define g_time TIME
const vec4 g_wind = vec4(2.2, 0., .8, .3); const vec4 g_sun = vec4(-.576, .628, .523, 39.); const vec4 g_suncol = vec4(3.05, 2.78, 2.35, 0.);
const float g_night = 0.; const float g_wet = 0.; const float g_snow = 0.; const vec4 g_zen = vec4(.34, .45, .68, 0.); const vec4 g_hor = vec4(.52, .56, .62, 0.); const vec4 g_gnd = vec4(.17, .155, .115, 0.);

vec3 g_amb(vec3 n) {
	vec3 c = n.y > 0. ? mix(g_hor.rgb, g_zen.rgb, n.y * .62) : mix(g_hor.rgb, g_gnd.rgb, -n.y); return c + g_hor.rgb * .10 * max(dot(n, normalize(vec3(g_sun.x, 0., g_sun.z))), 0.);
}
float g_cloud(vec2 p) {
	float n = textureLod(g_noise, p / 2600. + TIME * vec2(.0011, .0006), 0.).r * .65 + textureLod(g_noise, p / 900. + vec2(TIME * .002, 0.), 0.).g * .35; return mix(.38, 1., 1. - smoothstep(.44, .62, n));
}
vec4 g_haze(vec3 w, vec3 cam, inout vec3 alb) {
	vec3 v = w - cam; float d = max(length(v), .001); v /= d; float h = max(cam.y + w.y, 0.) * .5, k = min(1. - exp(-d * .000145 * exp(-max(h - 20., 0.) * .004) - d * d * 6e-9), .94);
	vec3 f = mix(vec3(.545, .61, .69), vec3(1.05, .96, .80), pow(max(dot(v, g_sun.xyz), 0.), 6.) * .55), k3 = 1. - pow(vec3(1. - k), vec3(.74, .96, 1.42)), e = 1. - k3, c = f * mix(vec3(1.), vec3(.95, .99, 1.05), k) * k3;
	float a = 1. - max(e.r, max(e.g, e.b)); alb *= e / max(1. - a, 1e-3); return vec4(c / max(a, 1e-4), a);
}
