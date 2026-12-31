shader_type spatial;
// 镇子、炮台、码头。UV 是米；UV2：墙上开什么 + 材料 ×16、随机数；COLOR 是颜色
render_mode cull_back, specular_schlick_ggx;
#include "res://shaders/shade.gdshaderinc"
uniform sampler2DArray mats : filter_linear_mipmap_anisotropic, repeat_enable; uniform float lamps; uniform float dim; uniform bool glass;
varying vec3 vP; varying flat vec2 vK; varying vec3 vN;
const float SC[10] = float[10](3.1, 2.2, 3.0, 2.8, 2.6, 2.4, 2.6, 2.8, 2.4, 3.3);
void vertex() { vK = UV2; if (mod(UV2.x + .5, 16.) >= 6. && mod(UV2.x + .5, 16.) < 7.) VERTEX.y += sin(g_time * 1.1 + UV2.y) * .10 + sin(g_time * .7 + UV2.y * 3.) * .07; vP = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz; vN = NORMAL; }
float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void fragment() {
	int m = int(vK.x / 16. + .01), k = int(mod(vK.x + .01, 16.)); vec4 t = texture(mats, vec3(UV / SC[m], float(m))); vec3 c = COLOR.rgb; float fw = max(fwidth(UV.x), fwidth(UV.y)), near = clamp(1.6 - fw / .06, 0., 1.); vec3 n = normalize(vN), em = vec3(0.); float rough = .92, sp = .22;
	c *= mix(1., clamp(t.r * 3., .25, 2.2), m == 9 ? .35 : .85) * vec3(1. + (t.a - .5) * .5, 1., 1. - (t.a - .5) * .5); float st = texture(g_noise, vec2(vP.x + vP.z, vP.y * .35) / 9.).r, bl = texture(g_noise, vP.xz / 41. + vP.y / 60.).g; c *= .82 + .22 * st + .16 * bl;
	vec3 T = normalize(dFdx(vP) * dFdy(UV.y) - dFdy(vP) * dFdx(UV.y) + vec3(1e-6)), B = cross(n, T); vec2 bp = (t.gb - .5) * near * (m == 9 ? .3 : 1.1);
	bool wall = abs(n.y) < .3; if (wall) c *= mix(.62, 1., smoothstep(-.2, .9, UV.y)); // 墙根返潮发暗
	if (wall && k >= 1 && k <= 4) {
		vec2 ce = k == 1 ? vec2(3.1, 2.9) : k == 2 ? vec2(2.35, 2.9) : k == 3 ? vec2(1.9, 2.8) : vec2(3.4, 5.4); vec2 q = vec2(UV.x, UV.y - .15) / ce, id = floor(q), f = (fract(q) - .5) * ce; float r = h1(id + floor(UV.x / 50.) * 7. + vK.y), r2 = fract(r * 17.7); vec2 hs = k == 1 ? vec2(.30, .42) : k == 2 ? vec2(.46, .68) : k == 3 ? vec2(.80, .80) : vec2(.55, 1.5); vec2 o = vec2(0., k == 1 ? .25 : k == 4 ? .3 : .05); bool door = id.y < .5 && r > .80 && k != 4; if (door) { hs = vec2(.55, 1.05); o.y = -.32; }
		float have = step(k == 1 ? .48 : k == 2 ? .14 : k == 3 ? .22 : .10, r) * step(0., UV.y); vec2 d = abs(f - o) - hs; float ed = max(d.x, d.y), a = max(fw, .02), in_ = smoothstep(a, -a, ed) * have, fr = smoothstep(a, -a, abs(ed - .06) - .06) * have * (k == 1 ? .4 : 1.);
		c = mix(c, k == 3 ? c * .55 : mix(c, vec3(.42, .39, .33), .55), fr * near); vec3 gl;
		if (door) gl = vec3(.075, .055, .038) * (.7 + .6 * r2); else if (k == 3) { float lt = step(.5, fract(f.x * 4.)) * .35 + .65; gl = vec3(.36, .33, .26) * lt; } else { float mu = glass ? smoothstep(.03 + a, .03, min(abs(f.x - o.x), abs(abs(f.y - o.y) - .24))) : 0.; vec3 sk = g_hor.rgb * (.10 + .55 * pow(1. - max(dot(normalize(CAMERA_POSITION_WORLD - vP), n), 0.), 3.)); gl = mix(vec3(.020, .019, .018) + (glass ? sk * .5 : vec3(0.)), vec3(.30, .28, .24), mu * near); if (k == 2 && fract(r * 5.3) < .5) { float sh = smoothstep(a, -a, abs(abs(f.x - o.x) - hs.x - .24) - .2) * step(abs(f.y - o.y), hs.y) * have; c = mix(c, vec3(.06, .11, .075) * (.7 + r2), sh * near); } } // 百叶窗
		c = mix(c, gl, in_); rough = mix(rough, glass && !door && k != 3 ? .15 : .8, in_); float on = step(1. - .55 * dim, r2) * step(.5, float(!door)); em = vec3(1., .56, .22) * in_ * on * lamps * smoothstep(.35, .9, g_night) * .55; bp *= 1. - in_;
	}
	if (k == 5) { em = COLOR.rgb * mix(.25, 5., g_night) * (.85 + .15 * sin(g_time * 9. + vP.x)); c = vec3(.1); }
	if (n.y > .4) { float sn = g_snow * smoothstep(.35, .6, st + .1); c = mix(c, vec3(.72, .76, .82), clamp(sn * 1.4, 0., 1.)); } c *= 1. - .25 * g_wet; rough -= .3 * g_wet * step(.4, n.y); c = mix(c, vec3(dot(c, vec3(.30, .59, .11))), g_night * .6);
	vec3 N = normalize(n + T * bp.x - B * bp.y); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ALBEDO = c; ROUGHNESS = rough; SPECULAR = sp; IRRADIANCE = vec4(g_amb(N) * (wall ? .85 : 1.), 1.); EMISSION = em; vec3 fc, fe; g_fog(vP, CAMERA_POSITION_WORLD, fc, fe); EMISSION *= fe; SHADE
}
