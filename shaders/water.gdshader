shader_type spatial;
// 河、湖、海。算法照抄网页版 terra.js 的 water，加上屏幕里的倒影、雨点和落水的圈。
// UV 水流方向，UV2.x 深水，UV2.y 离岸（负的在水里），COLOR.r 种类：0 河 .5 湖 1 海
render_mode blend_premul_alpha, depth_draw_never, cull_disabled, ambient_light_disabled, fog_disabled, specular_schlick_ggx;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sky.gdshaderinc"
uniform sampler2D ht : filter_nearest, repeat_disable; uniform vec3 wd; uniform vec3 wt; uniform float turb; uniform float ssr; uniform vec4 ring[24]; // 圈：xz、什么时候、多大
uniform sampler2D scr : hint_screen_texture, repeat_disable, filter_linear; uniform sampler2D dpt : hint_depth_texture, repeat_disable, filter_nearest;
varying vec3 vP; varying vec4 vA; varying float vB; varying vec3 lb; varying float lg; varying float cs;

float hgt(vec2 p) {
	vec2 u = clamp((p + 600.) / 3., 0., 399.999); ivec2 i = ivec2(u); vec2 f = u - vec2(i); float a = texelFetch(ht, i, 0).r, b = texelFetch(ht, i + ivec2(1, 0), 0).r, c = texelFetch(ht, i + ivec2(0, 1), 0).r, d = texelFetch(ht, i + ivec2(1, 1), 0).r; return f.x + f.y < 1. ? a + (b - a) * f.x + (c - a) * f.y : d + (c - d) * (1. - f.x) + (b - d) * (1. - f.y);
}
// 波纹的坡度。lp：一个像素盖住多少米，按它挑贴图的级数，不然远处的水面会闪
vec2 rip(vec2 p, float s, vec2 o, float lp) { vec2 u = p / s + o; float z = float(textureSize(g_noise, 0).x), l = max(log2(lp / s * z), 0.), e = max(.012, exp2(l) / z), k = .06 / e * smoothstep(5.5, 3., l); if (k <= 0.) return vec2(0.); float a = textureLod(g_noise, u, l).g, b = textureLod(g_noise, u + vec2(e, 0.), l).g, c = textureLod(g_noise, u + vec2(0., e), l).g; return vec2(a - b, a - c) * k; }
void vertex() { vP = VERTEX; vA = vec4(UV, UV2); vB = COLOR.r * 2.; }

// 屏幕里的倒影：沿反射方向走十几步，碰到比它近的东西就取那里的颜色
vec4 mirror(vec3 v, vec3 r, mat4 P, mat4 iP, float jit) {
	float t = .4, st = .5; vec3 a = v; for (int i = 0; i < 18; i++) {
		vec3 b = v + r * (t + st * jit); vec4 c = P * vec4(b, 1.); vec2 u = c.xy / c.w * .5 + .5; if (c.w <= 0. || any(lessThan(u, vec2(0.))) || any(greaterThan(u, vec2(1.)))) break; float z = textureLod(dpt, u, 0.).r; vec4 w = iP * vec4(u * 2. - 1., z, 1.); float dz = w.z / w.w - b.z;
		if (z > 0. && dz > 0. && dz < st * 1.6 + 1.) { vec3 lo = a, hi = b; for (int k = 0; k < 4; k++) { vec3 m = (lo + hi) * .5; vec4 e = P * vec4(m, 1.); vec2 x = e.xy / e.w * .5 + .5; vec4 y = iP * vec4(x * 2. - 1., textureLod(dpt, x, 0.).r, 1.); if (y.z / y.w > m.z) { hi = m; u = x; } else lo = m; } vec2 g = smoothstep(vec2(0.), vec2(.08), u) * smoothstep(vec2(1.), vec2(.92), u); return vec4(min(textureLod(scr, u, 0.).rgb, vec3(4.)), g.x * g.y); }
		a = b; t += st; st *= 1.34;
	} return vec4(0.);
}

void fragment() {
	vec2 p = vP.xz; vec3 cam = CAMERA_POSITION_WORLD; bool in_ = max(abs(p.x), abs(p.y)) <= 597.; float dep = in_ ? vP.y - hgt(p) : max(0., -vA.w * .10); if (dep < -.02) discard; float D = length(cam - vP); vec3 V = (cam - vP) / D; vec2 fl = vA.xy; float t = g_time, lx = length(dFdx(p)), ly = length(dFdy(p)), lp = sqrt(max(lx, ly) * min(lx, ly)) * 1.3 + max(lx, ly) * .12, near = 1. - smoothstep(60., 420., D), sp = vB < .5 ? mix(1.15, .65, vA.z) : 0.; vec2 n;
	if (vB < .5) { float f0 = fract(t * .16), f1 = fract(t * .16 + .5), k = abs(f0 * 2. - 1.); vec2 a = rip(p - fl * sp * f0 * 6.2, 5.2, vec2(0.), lp) + rip(p - fl * sp * f0 * 6.2, 1.9, vec2(.3), lp) * .55, b = rip(p - fl * sp * f1 * 6.2, 5.2, vec2(.41, .17), lp) + rip(p - fl * sp * f1 * 6.2, 1.9, vec2(.7), lp) * .55; n = mix(a, b, k) * mix(.62, .40, vA.z); }
	else if (vB < 1.5) n = (rip(p, 6., t * vec2(.020, .011), lp) + rip(p, 2.3, -t * vec2(.031, .022), lp) * .6) * .30;
	else n = rip(p, 24., t * vec2(.020, .014) - fl * t * .02, lp) * 1.4 + rip(p, 8., -t * vec2(.026, .019), lp) * .9 + rip(p, 2.6, t * vec2(.05, .04), lp) * .5;
	n *= mix(.16, 1., near) * (1. - .75 * smoothstep(300., 1600., D));
	float rf = 0.; if (D < 320.) for (int i = 0; i < 24; i++) { float a = t - ring[i].z; if (a < 0. || a > 5. || ring[i].w <= 0.) continue; vec2 v = p - ring[i].xy; float d = length(v), r = a * 2.1, w = (d - r) / (.35 + a * .22); if (abs(w) < 3.) n += v / max(d, .05) * sin(w * 3.2) * exp(-w * w) * ring[i].w * (1. - a / 5.) * .95; rf += (exp(-w * w * 1.5) * .35 + exp(-d * d / (ring[i].w * 2.2))) * max(1. - a / 2.6, 0.) * min(ring[i].w, 1.); }
	if (g_wet > .05 && D < 45.) for (int i = 0; i < 3; i++) { vec2 u = p * 4.4 + float(i) * vec2(3.7, 9.1), c = floor(u), f = fract(u) - .5; float r = fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453), a = fract(t * 1.2 + r * 7.), d = length(f - (fract(r * vec2(17.3, 41.7)) - .5) * .4); n += f / max(d, .01) * sin(clamp((d - a * .45) * 60., -3.14, 3.14)) * (1. - a) * .25 * g_wet * (1. - smoothstep(20., 45., D)); }
	vec3 N = normalize(vec3(n.x, 1., n.y)); float nv = max(dot(N, V), .03), F = min(.02 + .98 * pow(1. - nv, 5.), .86);
	vec3 R = reflect(-V, N); R.y = abs(R.y); float cl; vec3 sk = sky_col(normalize(R + vec3(0., .02, 0.)), 2.2, cl); float lo = smoothstep(.22, .02, R.y) * (vB > 1.5 ? 0. : .72);
	vec4 m = ssr > .5 && F > .035 && D < 700. ? mirror(VERTEX, normalize((VIEW_MATRIX * vec4(normalize(reflect(-V, normalize(vec3(n.x * .45, 1., n.y * .45)))), 0.)).xyz), PROJECTION_MATRIX, INV_PROJECTION_MATRIX, fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(.06711056, .00583715))))) : vec4(0.); sk = mix(mix(sk, g_gnd.rgb * .55 + vec3(.012, .018, .008), lo * (1. - ssr * .55)), m.rgb, m.a);
	cs = g_cloud(p); vec3 am = g_amb(vec3(0., 1., 0.)) * .9; float al = 1. - exp(-dep * turb * 1.9); vec3 body = mix(wt, wd, smoothstep(.15, 2.2, dep) * (1. - min(turb * .34, .7)));
	// 白沫：贴岸、浅滩急流、海浪
	float fn = textureLod(g_noise, p / 2.4 - fl * t * .10 * sp, 0.).g * .6 + textureLod(g_noise, p / .9 + fl * t * .05, 0.).r * .4, fo = smoothstep(.10, .0, dep) * .42 * smoothstep(.40, .62, fn); if (vB < .5) fo += smoothstep(.62, .80, fn) * smoothstep(.62, .18, dep) * (1. - vA.z * .6) * .55;
	if (vB > 1.5) { float w = sin(dep * 3.4 + t * .75 + textureLod(g_noise, p / 43., 0.).r * 5.); fo += smoothstep(.55, .98, w) * smoothstep(1.5, .05, dep) * smoothstep(.34, .60, fn) * .95; fo += smoothstep(.72, .86, textureLod(g_noise, p / 31. + t * .008, 0.).g * .6 + fn * .4) * .22 * near; }
	fo = clamp(fo + rf * (.35 + .65 * smoothstep(.35, .62, fn)), 0., .92); float ed = (vB < .5 ? 1. - smoothstep(720., 860., max(abs(p.x), abs(p.y))) : 1.) * smoothstep(-.02, .05, dep), a = mix(al * (1. - F) + F, 1., fo) * ed; vec3 fc = vec3(.78, .80, .80), bt = mix(body * al * (1. - F), fc, fo) * ed, hz, ex; g_fog(vP, cam, hz, ex);
	EMISSION = (bt * am + sk * F * (1. - fo) * ed) * ex + hz * a; lb = bt * ex; lg = F * 2.2 * (1. - fo) * ed; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ALBEDO = vec3(1.); ROUGHNESS = 1.; SPECULAR = 0.; ALPHA = a;
}
void light() {
	vec3 S = LIGHT_COLOR / 2.9 * ATTENUATION; if (LIGHT_IS_DIRECTIONAL) S *= cs; vec3 L = (INV_VIEW_MATRIX * vec4(LIGHT, 0.)).xyz, H = normalize(LIGHT + VIEW); float h = max(dot(NORMAL, H), 0.); DIFFUSE_LIGHT += lb * S * max(L.y, 0.) * .42; SPECULAR_LIGHT += S * (pow(h, 420.) * 7. + pow(h, 60.) * .18) * lg;
}