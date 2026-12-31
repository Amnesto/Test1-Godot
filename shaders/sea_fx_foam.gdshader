shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 贴着浪面的一片：水柱底下的白沫、炮口风压在水面上吹出来的白道、鱼雷的气泡航迹、水下爆炸的白圈、沉船冒的气泡、油膜
// A 中心 x z、出生时刻、寿命；B 半长从几米到几米、半宽从几米到几米；C 转角、种类、浓度、随机数；D 时间用哪个钟（1 战场时间）、别的数
// 种类：0 白沫 1 炮口吹的 2 航迹 3 翻滚的气泡 4 油膜 5 水下爆炸的白圈
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_wave.gdshaderinc"
uniform float btime; uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D ftex : filter_linear_mipmap_anisotropic, repeat_enable; uniform float fon = 0.; // 海面自己用的那张白沫花纹：水花、气泡线和浪尖、尾迹上的沫看着是一种东西
varying vec2 vl; varying vec3 vP; varying vec4 vk; varying flat vec4 vs; varying vec3 vn; varying flat vec3 vt;
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]);
	float now = INSTANCE_CUSTOM.x > .5 ? btime : g_time, t = max(now - A.z, 0.), k = C.y > 1.5 && C.y < 2.5 ? (t - (VERTEX.y * .5 + .5) * INSTANCE_CUSTOM.z) / A.w : clamp(t / A.w, 0., 1.), e = C.y < 1.5 || C.y > 4.5 ? 1. - exp(-k * 4.) : sqrt(max(k, 0.)), a = mix(B.x, B.y, e), b = mix(B.z, B.w, e), c = cos(C.x), s = sin(C.x); vec2 l = VERTEX.xy, q = vec2(l.x * b, l.y * a); q = vec2(q.x * c + q.y * s, -q.x * s + q.y * c) + A.xy;
	vec2 r = q - mid; vec3 n, o = sea_wave(r, max(length(r) * .03, .6), n); vl = l; vn = n; vP = vec3(q.x, 0., q.y) + o; vk = vec4(k, C.y, C.z, C.w); vt = vec3(1.); if (INSTANCE_CUSTOM.y > 0.) { vec3 g = floor(mod(vec3(INSTANCE_CUSTOM.y / 65536., INSTANCE_CUSTOM.y / 256., INSTANCE_CUSTOM.y), 256.)) / 255.; vt = mix(vec3(1.), g * g, .45); } vs = vec4(a, b, t, INSTANCE_CUSTOM.w);
	vec3 v = (VIEW_MATRIX * vec4(vP, 1.)).xyz; float D = length(v); VERTEX = v; vec4 p = PROJECTION_MATRIX * vec4(v, 1.), z = PROJECTION_MATRIX * vec4(v * (1. - (1.2 + D * .015) / max(D, 1.)), 1.); p.z = z.z / z.w * p.w; POSITION = p; // 往镜头这边让一点：海面上还有几十厘米的碎浪，远处网格又粗，不让就会一截一截被盖住；船挡没挡住在下面另查
}
// 和 sea_water.gdshader 的 foamy 同一条式子：c 是盖住几成
float web(vec2 w, float s, float ph, float c, float soft) { vec4 t = texture(ftex, w / s + ph); float f = min(length(vec2(length(dFdx(w)), length(dFdy(w)))) / s * 14., .4) + soft, e = clamp((t.r + (t.g - .5) * .12 - 1. + c + f * .5) / (f * 2.6), 0., 1.); return e * (2. - e) * smoothstep(0., .06, c); }
// 两张转开的叠着，离远了换成大一号的：铺开几十米也看不出是同一块花纹在重复
float web2(vec2 w, float s, float ph, float c, float soft) { vec2 r = mat2(vec2(.62, .785), vec2(-.785, .62)) * w; c *= .66; float g = smoothstep(.006, .026, sqrt(length(dFdx(w)) * length(dFdy(w))) / s), a = max(web(w, s, ph, c, soft), web(r, s * 1.61, ph + .37, c, soft)), b = max(web(w, s * 2.3, ph + .2, c, soft + .03), web(r, s * 3.7, ph, c, soft + .03)); return mix(a, b, g); }
void fragment() {
	float z0 = texture(dpt, SCREEN_UV).r; if (z0 > 0.) { vec4 o = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2. - 1., z0, 1.); if (o.z / o.w > VERTEX.z + .3) discard; } // 船和岸在前头
	int kd = int(vk.y + .5); float k = vk.x, sd = vk.w, r = length(vl), a = 0., lp = max(length(dFdx(vP.xz)), length(dFdy(vP.xz))); vec2 p = vP.xz, p1 = p + (texture(g_noise, p / 61. + sd).rg - .5) * 7., p2 = mat2(vec2(.819, .574), vec2(-.574, .819)) * p1, p3 = mat2(vec2(.292, .956), vec2(-.956, .292)) * p1; float n1 = texture(g_noise, p1 / 23. + sd).g, n2 = mix(texture(g_noise, p2 / 9.7 + sd * 3.).r, texture(g_noise, p3 / 4.1 + sd * 5.).g, .42), n = n1 * .58 + n2 * .42; vec3 c, am = g_amb(vec3(0., 1., 0.)), su = .923 * g_suncol.rgb * max(dot(vn, g_sun.xyz), 0.) * g_cloud(p); c = vt * .80 * (su + am) * mix(.45, 1., smoothstep(.02, .30, dot(am + g_suncol.rgb * .25, vec3(.33))));
	if (kd == 0) { // 起初一片翻白，几秒后破成一圈圈的沫丝，最后只剩零星几道
		float n3 = mix(texture(g_noise, p3 / 6.3 + sd * 7.).g, texture(g_noise, p2 / 2.3 + n1).r, .4), e = 1. - smoothstep(.30, 1.05, r + (n1 - .5) * 1.1 + (n2 - .5) * .35), web = 1. - abs(2. * (n2 * .55 + n3 * .45) - 1.), w = smoothstep(.02, .30, k); if (fon > .5) a = web2(p, 6.1, sd, e * mix(1.35, .95 - .75 * k, w), .07) * pow(1. - k, .6) * (.72 + .45 * n3); else a = e * mix(smoothstep(.10, .42, n + .18 * (1. - r)), smoothstep(.62 + k * .24, .92, web) * .8 + smoothstep(.52 + k * .3, .70 + k * .3, n) * .5, w) * pow(1. - k, .9) * (.70 + .5 * n3);
	}
	else if (kd == 1) { // 从炮口底下往外扫的一片：近处一片白，外头是一道道
		float an = atan(vl.x, vl.y), st = texture(g_noise, vec2(an * 1.3 + sd * 5., r * .35 - vs.z * .5)).r, f = 1. - smoothstep(.45, 1., r + (n1 - .5) * .4); a = f * smoothstep(.34 + k * .40, .68 + k * .30, st * .55 + n2 * .45 + (1. - r) * .22) * pow(1. - k, 1.3) * .9;
	} else if (kd == 2) { float x = abs(vl.x) + (n1 - .5) * .7, f = 1. - smoothstep(.35, 1., x); if (k <= 0.) discard; if (fon > .5) a = web2(p, 3.9, sd, f * (1.25 - 1.0 * k), .08) * pow(1. - k, .7) * smoothstep(0., .02, k) * (vs.w > .5 ? smoothstep(-1., .4, vl.y) : 1.); else a = f * smoothstep(.10 + k * .55, .42 + k * .52, n + .12) * pow(1. - k, 1.1); }
	else if (kd == 3) { float w = texture(g_noise, p2 / 11. + vec2(btime * .04, sd)).g, w2 = texture(g_noise, p3 / 5.3 - vec2(sd, btime * .07)).r; if (fon > .5) a = web2(p + (vec2(w, w2) - .5) * 1.6, 4.3, sd, (1. - smoothstep(.10, 1., r + (w - .5) * .9)) * mix(1.25, .55, k) * smoothstep(.22, .60, w * .5 + w2 * .5), .09) * smoothstep(0., .06, k) * (1. - k); else a = (1. - smoothstep(.35, 1., r + (w - .5) * .6)) * smoothstep(.38, .62, w * .55 + w2 * .45 + .10 * (1. - r)) * smoothstep(0., .06, k) * (1. - k); }
	else if (kd == 4) { // 油：压平小浪，暗，天光里带一点彩
		float f = 1. - smoothstep(.50, 1., r + (texture(g_noise, p / 60. + sd).g - .5) * .9); a = f * smoothstep(0., .1, k) * (1. - smoothstep(.6, 1., k)) * .72; vec3 V = normalize(CAMERA_POSITION_WORLD - vP); float F = pow(1. - max(V.y, 0.), 4.); c = vec3(.016, .014, .012) * (su + am) + mix(g_zen.rgb, g_hor.rgb, .6) * (.05 + .35 * F) * (1. + .10 * cos(vec3(0., 2.1, 4.2) + texture(g_noise, p / 22.).r * 16.));
	} else { float g = smoothstep(.0, .85, r) * (1. - smoothstep(.86, 1., r)); float q = mix(1. - smoothstep(.75, 1., r), g, .55) * (1. - k); a = fon > .5 ? web2(p, 3.7, sd, q * (.35 + .55 * n1), .14) * (1. - k) * .8 : q * (1. - k) * (.10 + .5 * smoothstep(.35, .7, n)); }
	if (kd != 2) a *= 1. - smoothstep(.84, 1., r); a = clamp(a, 0., 1.) * vk.z; if (a < .004) discard; vec3 h, ex; g_fog(vP, CAMERA_POSITION_WORLD, h, ex); ALBEDO = (c * ex + h) * a; ALPHA = a;
}
