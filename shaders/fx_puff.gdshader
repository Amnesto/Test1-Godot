shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;
// 烟、尘、土、水、火、火星。运动全在这里按时间算；每粒 16 个数：出生点+时刻，初速+寿命，起始大小+最终大小+转角+种类，浓度+随机数+被别的烟挡掉多少太阳+扬起高度
// 种类：0 白烟 1 土块 2 湿土 3 尘 4 灰烟 5 黄绿烟 6 水 7 火苗 8 土柱 9 黑烟 10 血雾 11 火星 12 火球 13 飘着的余烬 14 碎屑
#include "res://shaders/globals.gdshaderinc"
uniform sampler2D sa : filter_linear_mipmap, repeat_disable;
uniform sampler2D sb : filter_linear_mipmap, repeat_disable;
uniform sampler2D sd : filter_linear_mipmap, repeat_disable;
uniform sampler2D dep : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 wind; uniform vec3 dst; uniform vec3 soi; uniform vec4 lp[8]; uniform vec4 lc[8]; uniform int ln;
varying vec2 vu; varying vec2 vl; varying flat vec4 vk; varying flat vec3 vp; varying flat vec3 vq; varying flat vec3 cs; varying flat vec3 ca; varying flat vec3 fe; varying flat vec3 fc; varying flat float vs;

vec3 albedo(int k, float seed) {
	if (k == 0) return vec3(.86, .86, .88);
	if (k == 1 || k == 2) return soi;
	if (k == 3) return dst;
	if (k == 4) return vec3(.30, .27, .24);
	if (k == 5) return vec3(.58, .52, .20);
	if (k == 6) return vec3(.86, .93, .97);
	if (k == 8) return mix(soi, vec3(.13, .105, .08), .55) * (.55 + .55 * seed);
	if (k == 9 || k == 12) return vec3(.085, .080, .075);
	if (k == 10) return vec3(.20, .012, .008);
	if (k == 14) return mix(vec3(.20, .15, .10), vec3(.42, .36, .28), seed);
	return vec3(.5);
}

void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]), B = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]), C = vec4(MODEL_MATRIX[0][2], MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], MODEL_MATRIX[3][2]), D = INSTANCE_CUSTOM;
	int kd = int(C.w + .5); float t = max(g_time - A.w, 0.), k = t / B.w, seed = D.y; vec3 cam = CAMERA_POSITION_WORLD, p, vel = B.xyz;
	bool sm = kd == 0 || kd == 3 || kd == 4 || kd == 5 || kd == 9;
	if (kd == 8) p = A.xyz + B.xyz * (1. - exp(-t * .85)) / .85 + vec3(0., -3.9 * t * t, 0.) + wind * t * .35;
	else if (kd == 1 || kd == 2 || kd == 10 || kd == 14) p = A.xyz + B.xyz * t + vec3(0., -4.9 * t * t, 0.);
	else if (kd == 6) p = A.xyz + B.xyz * t + vec3(0., -4. * t * t, 0.) + wind * t * .5;
	else if (kd == 11) { float e = (1. - exp(-t * .9)) / .9; p = A.xyz + B.xyz * e + vec3(0., -4.2 * t * t, 0.); vel = B.xyz * exp(-t * .9) + vec3(0., -8.4 * t, 0.); }
	else if (kd == 13) { p = A.xyz + B.xyz * (1. - exp(-t * .5)) / .5 + wind * t * .8; float w = min(t, 2.) * .35; p += vec3(sin(t * 2.3 + seed * 50.), sin(t * 3.1 + seed * 90.) * .5, cos(t * 2.7 + seed * 70.)) * w; }
	else {
		p = A.xyz + B.xyz * (1. - exp(-t * 1.6)) / 1.6;
		if (sm) { // 烟尘跟着风走；离地越高风越大，小涡把整片烟搅得不齐
			p += wind * (t - (1. - exp(-t * .8)) / .8) * (.75 + .5 * seed); float w = min(t * .12, 1.) * (kd == 0 ? .75 : .45);
			if (kd == 4 || kd == 9) p.y += clamp(B.y - 1., 0., 3.5) * 6. * (1. - exp(-t / 12.));
			p += w * vec3(sin(t * .41 + seed * 61.) + sin(p.z * .21 + t * .2), .45 * sin(t * .33 + seed * 37.) + .35 * sin(p.x * .17 + t * .23), cos(t * .37 + seed * 53.) + sin(p.x * .19 - t * .21));
		} else p += wind * t * .4;
	}
	float s = mix(C.x, C.y, 1. - exp(-k * 3.2)); if (sm) s *= 1. + k * .55; if (sm || kd == 8) p.y += (s - C.x) * (kd == 3 || kd == 4 || kd == 8 ? .50 : kd == 0 ? .20 : .35); // 贴地的一团胀大时只能往上胀
	float r = C.z + t * .05 * (seed - .5) * (sm ? 1.6 : 1.); vec3 V = normalize(cam - p), rt = normalize(cross(vec3(0., 1., 0.), V)), up = cross(V, rt); float c = cos(r), sn = sin(r); vec2 q = VERTEX.xy; vl = q;
	if (kd == 7) { c = 1.; sn = (seed - .5) * .5; s *= 1. - .45 * k; q *= vec2(.72, 1.35); }
	vec3 w; if (kd == 8) { vel = B.xyz * exp(-t * .85) - vec3(0., 7.8 * t, 0.); vec2 vv = vec2(dot(vel, rt), dot(vel, up)); float vl2 = length(vv) + .01; c = vv.y / vl2; sn = vv.x / vl2; q.y *= 1. + min(vl2 * .045, .8); q.x *= 1. - min(vl2 * .012, .25); } // 喷着的土顺着去的方向拉长
	vec2 g = mat2(vec2(c, -sn), vec2(sn, c)) * q; float dist = length(cam - p);
	if (kd == 11) { vec3 ax = normalize(vel + vec3(0., 1e-3, 0.)), sd2 = normalize(cross(ax, V)); w = p + ax * q.y * (s + length(vel) * .012) + sd2 * q.x * (s * .5 + dist * .0006); }
	else { if (kd == 13) s += dist * .0009; w = p + (rt * g.x + up * g.y) * s; }
	float a = D.x * smoothstep(0., kd == 2 ? .02 : .05, k + 1e-4) * pow(max(1. - k, 0.), kd == 8 ? .75 : kd == 12 ? .9 : 1.35); if (kd == 13) a = D.x * smoothstep(0., .1, k) * (1. - smoothstep(.6, 1., k)) * (.55 + .45 * sin(t * 17. + seed * 80.));
	if (kd != 11 && kd != 13) a *= smoothstep(s * .35, s * 1.4 + 1.5, dist); // 贴着镜头的淡掉，免得糊满屏幕
	vk = vec4(a, float(kd), k, seed); vs = s; float id = floor(seed * 15.99); vu = (vec2(mod(id, 4.), floor(id / 4.)) + vec2(VERTEX.x * .5 + .5, .5 - VERTEX.y * .5)) / 4.;
	vec3 L = vec3(dot(g_sun.xyz, rt), dot(g_sun.xyz, up), dot(g_sun.xyz, V)); L.xy = mat2(vec2(c, sn), vec2(-sn, c)) * L.xy; vp = max(L, 0.); vq = max(-L, 0.); vp *= vp; vq *= vq;
	vec3 alb = albedo(kd, seed); if (D.w > 0.) { vec3 q = floor(mod(vec3(D.w / 65536., D.w / 256., D.w), 256.)) / 255.; alb = q * q; } float sh = 1. - D.z, hg = pow(max(dot(-V, g_sun.xyz), 0.), 5.) * .5;
	cs = alb * g_suncol.rgb * g_cloud(p.xz) * mix(.10, 1., sh) * (.42 + hg); vec3 am = mix(g_hor.rgb, g_zen.rgb, .30); ca = alb * mix(am, vec3(dot(am, vec3(.3, .5, .2))), .45) * mix(.62, 1., sh); // 多次散射以后蓝味淡了
	vec3 lm = vec3(0.); for (int i = 0; i < ln; i++) { vec3 e = lp[i].xyz - p; float d2 = dot(e, e), qq = d2 / (lp[i].w * lp[i].w); if (qq < 1.) lm += lc[i].rgb * (1. - qq) * (1. - qq) / (1. + 22. * qq); } ca += alb * lm * .8;
	vec3 xc, xe; g_fog(w, cam, xc, xe); fc = xc; fe = xe; if (k >= 1. || g_time < A.w || a < .003) w = vec3(0., -1e6, 0.);
	VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz;
}

void fragment() {
	int kd = int(vk.y + .5); float k = vk.z, a;
	if (kd == 11 || kd == 13) {
		float r = kd == 11 ? (1. - abs(vl.x)) * (1. - vl.y * vl.y) : clamp(1. - dot(vl, vl), 0., 1.); a = r * vk.x; vec3 e = mix(vec3(9., 2.2, .35), vec3(14., 8., 3.), clamp(1.2 - k * 1.8, 0., 1.)); if (a < .01) discard; ALBEDO = e * a * (1. - .75 * k); ALPHA = 0.;
	} else {
		// 贴图只有 16 种云团，放大了是一个个圆疙瘩：用两层噪声扭一扭、再从边上啃，烟才有絮
		bool hot = kd == 7 || kd == 12; vec2 q = hot ? vl * vec2(.23, .16) + vec2(vk.w * 7.3, g_time * (kd == 7 ? .55 : .12) + vk.w * 3.1) : vl * .17 + vec2(vk.w * 7.3, vk.w * 3.1) + vec2(g_time * .011, -g_time * .017);
		vec4 n1 = texture(g_noise, q); float n = n1.g; vec2 cell = floor(vu * 4.), wv = clamp(vu * 4. - cell + (n1.rg - .5) * (hot ? .10 : .26) * (1. - vl * vl), .01, .99), uv = (cell + wv) * .25; n = n * .62 + texture(g_noise, q * 3.7 + n1.gr * .15).r * .38; float raw = texture(sd, uv).r;
		float lo = k * .25 + (n - .5) * (kd == 7 ? .62 : kd == 12 ? .55 : .85) * smoothstep(0., .15, k + .05); a = smoothstep(lo, 1., raw) * vk.x * (1. - smoothstep(.70, 1., length(vl)));
		if (a < .004) discard;
		float z = texture(dep, SCREEN_UV).r; float zs = (INV_PROJECTION_MATRIX[2][2] * z + INV_PROJECTION_MATRIX[3][2]) / (INV_PROJECTION_MATRIX[2][3] * z + INV_PROJECTION_MATRIX[3][3]); float soft = kd == 1 || kd == 6 || kd == 10 || kd == 14 ? .08 : clamp(vs * .5, .12, 2.6); a *= clamp((VERTEX.z - zs) / soft, 0., 1.);
		if (a < .004) discard;
		vec3 c;
		if (kd == 7) { // 火苗：里头亮黄，往外橙红，烧到头发暗
			float h = clamp(a * 1.5 - k * .55, 0., 1.), o = smoothstep(.30, .85, k) * (1. - h); vec3 f = mix(mix(vec3(.62, .09, .012), vec3(1., .27, .03), smoothstep(0., .40, h)), vec3(1., .62, .18), smoothstep(.4, 1., h));
			ALBEDO = mix(f * (1.3 + 3.4 * h), vec3(.10, .075, .06), o) * a; ALPHA = a * mix(.62, .88, o);
		} else {
			vec3 X = texture(sa, uv).rgb, Y = texture(sb, uv).rgb; float s = (dot(vp, X) + dot(vq, Y)) * (.72 + .56 * n); c = cs * s + ca * (.45 + .5 * mix(Y.y, X.y, .6));
			if (kd == 12) { // 火球：先白热，边滚边冷成裹着红光的黑烟
				float h = clamp((1.15 - k * 2.1) + (raw - .6) * .8 + (n - .5) * 1.1, 0., 1.); vec3 f = mix(mix(vec3(.45, .05, .01), vec3(1., .24, .03), smoothstep(.12, .55, h)), vec3(1., .68, .26), smoothstep(.55, 1., h)); c = c * (1. - h) + f * h * (.5 + 5.2 * h);
			} else if (kd == 6) c += g_suncol.rgb * .10;
			c = c * fe + fc; ALBEDO = c * a; ALPHA = a;
		}
	}
}
