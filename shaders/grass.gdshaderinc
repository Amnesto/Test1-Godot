// 草和细秆庄稼：一根根叶片。每个实例是一丛，矩阵里装的是撒草时算好的数，见 grass_sow
// 列 0：红、高、种类*16+踩倒*15；列 1：绿、坡 x、留几成；列 2：蓝、坡 z、随机数；列 3：位置。种类 0 草 1 麦 2 谷子 3 麦茬 4 亚麻 5 稻 6 远处的玉米高粱 7 远处的矮庄稼 8 芦苇
// RG 第几圈，CC 格子边长，WD 加宽
render_mode skip_vertex_transform, cull_disabled, specular_schlick_ggx;
#ifdef ENVG
#include "res://shaders/globals.gdshaderinc"
#else
#include "res://shaders/tree_env.gdshaderinc"
#endif
// MSAA 的像素中心可能落在细三角形外。固定每根草的两端颜色，只插值有界的穗色和积雪权重。
varying flat vec4 vStem; // 秆色、干湿与倒伏的明暗
varying flat vec3 vTip;
varying vec3 vW; varying vec3 vN; varying vec4 vU; varying flat vec2 vT; // vT：是不是带穗的，离多远
uvec3 pcg(uvec3 v) { v = v * uvec3(1664525u) + uvec3(1013904223u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> uvec3(16u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; return v; }
void vertex() {
	vec3 mc = vec3(MODEL_MATRIX[0].x, MODEL_MATRIX[1].x, MODEL_MATRIX[2].x), p = MODEL_MATRIX[3].xyz; float h = MODEL_MATRIX[0].y, pk = MODEL_MATRIX[0].z, keep = MODEL_MATRIX[1].z, sd = MODEL_MATRIX[2].z; vec2 sl = vec2(MODEL_MATRIX[1].y, MODEL_MATRIX[2].y);
	int cls = int(pk) >> 4; float tr = float(int(pk) & 15) / 15., b = VERTEX.z, t = VERTEX.y, sx = VERTEX.x; uvec3 u = pcg(uvec3(floatBitsToUint(sd), uint(b) + 7u, floatBitsToUint(p.x))); vec3 ha = vec3(u & uvec3(65535u)) / 65535., hb = vec3(u >> uvec3(16u)) / 65535.;
	// 现下的雪与地图固有积雪分开。草丛压低且稀疏，谷物和芦苇仍可认出。
	if (cls == 0 || cls == 3) { keep *= 1. - .54 * g_snow; h *= 1. - .28 * g_snow; }
	if (ha.z >= keep) { VERTEX = vec3(0., 0., 1e6); vTip = vW = vN = vec3(0.); vStem = vU = vec4(0.); vT = vec2(0.); } else {
	float an = hb.y * 6.2832, d = length(p - CAMERA_POSITION_WORLD), wi = (textureLod(g_noise, p.xz / 70. - g_time * g_wind.xz * .016, 0.).r - .5) * .55 + .12 * sin(g_time * 2.1 + p.x * .7 + sd * 6. + b), wk = clamp(length(g_wind.xz) / 2.3, .3, 3.2), L, le, w, drp = 0., lay = smoothstep(.08, .56, tr); vec2 dr = vec2(cos(an), sin(an)), si = vec2(-dr.y, dr.x), wd = normalize(g_wind.xz + vec2(1e-3, 0.)), of = (ha.xy - .5) * CC * 1.7; vec3 c = mc, tip = mc; float head = 0.; vT = vec2(0., d);
	if (cls == 0 || cls == 3 || cls == 5) {
		L = h * (.45 + .85 * hb.x); le = .18 + .75 * ha.x * ha.x; w = min((.0032 + .0034 * ha.y) * (1. + d * .085) * WD, .10) * (1. - t * t * .92); c = mix(c, dot(c, vec3(.3, .6, .1)) * vec3(1.55, 1.18, .52), step(.86, hb.y) * .75) * (.70 + .62 * ha.y);
		if (cls == 3) { L = h * (.8 + .4 * hb.x); le = .06; w = min(.0026 * (1. + d * .07) * WD, .06); wi *= .1; } else if (cls == 5) { L = h * (.72 + .5 * hb.x); le *= .55; of *= .30; }
	} else if (cls >= 6) {
		L = h * (cls != 7 ? .55 + .5 * hb.x : .5 + .55 * hb.x); le = cls != 7 ? .25 + .3 * ha.x : .7 + .5 * ha.x; w = min((cls != 7 ? .02 : .035) * (1. + d * .022) * WD, .24) * (1. - t * t * .8); c *= .62 + .62 * ha.y; wi *= .5;
		tip = cls == 8 && ha.x > .3 ? vec3(.63, .49, .35) : c * (cls != 7 && ha.x > .5 ? vec3(1.35, 1.1, .8) : vec3(1.));
		head = t > .8 ? 1. : 0.;
	} else {
		// 细秆，顶上一截穗；四根里有一根是贴着秆子的枯叶。谷子的穗沉甸甸往下弯
		bool lf = (int(b) & 3) == 3; L = h * (.84 + .28 * hb.x); le = .05 + .16 * ha.x; wi *= .55; vT.x = 1.;
#if RG == 0
		if (lf) { L *= .72; le = .35 + .5 * ha.x; vT.x = 0.; w = (.0046 + .002 * ha.y) * (1. + d * .055) * (1. - t * t * .9); }
		else { t = t < .1 ? 0. : t < .3 ? .45 : t < .5 ? .80 : t < .7 ? .835 : t < .9 ? .95 : 1.; w = (t < .81 ? .0021 : t < .97 ? .0050 + .0016 * ha.x : .0007) * (1. + d * .055); }
#elif RG == 1
		t = t < .1 ? 0. : t < .6 ? .82 : 1.; w = (t < .1 ? .0032 : t < .9 ? .0072 : .001) * (1. + d * .07) * WD;
#else
		w = min(.006 * (1. + d * .085) * WD, .10) * (1. - t * t * .85);
#endif
		if (cls == 2) drp = .30 * smoothstep(.78, 1., t); c *= .50 + .62 * ha.y;
		tip = c * vec3(1.04, .86, .50); c *= vec3(.86, .76, .46); head = t > .81 ? 1. : 0.;
		if (cls == 1) { tip *= vec3(1.16, 1.33, 1.56); c *= vec3(1.09, 1.19, 1.35); }
		if (cls == 4) { c = mc * (.7 + .5 * ha.y) * vec3(.85, 1., .8); tip = ha.x > .35 ? vec3(.16, .22, .48) : c; }
	}
	float fl = 1. - .88 * lay; vec3 q = vec3(0.); q.xz = dr * L * (le + lay * .8) * mix(t, t * t, 1. - lay) + wd * (wi * wk + (wk - 1.) * .10) * t * t * L * .9 * fl + si * sx * w; q.y = L * (t * (1. - .38 * le * t) - drp) * fl; q.xz += dr * L * drp * .6; q.y += lay * .02 * ha.x;
	vec3 W = p + vec3(of.x, dot(of, sl) - .015, of.y) + q; W.y += dot(q.xz, sl) * lay; float s0 = g_snow * (.64 + .27 * ha.x); vTip = tip;
	vStem = vec4(c, (1. - .18 * g_wet) * (1. - .30 * lay * fract(ha.x * 5.3))); // 倒伏的互相压着，明暗更碎
	vW = W; vU = vec4(sx, t, head, s0 * (.76 + .24 * smoothstep(.05, .65, t))); vN = cross(vec3(si.x, 0., si.y), vec3(dr.x * L * le * 2. * t + .001, L * (1. - .76 * le * t), dr.y * L * le * 2. * t)); VERTEX = (VIEW_MATRIX * vec4(W, 1.)).xyz; NORMAL = vec3(0., 1., 0.); }
}
varying vec4 vL; // 叶面朝向，透光
vec3 grass_unit(vec3 v, vec3 backup) {
	float d = dot(v, v);
	return d > 1e-10 && d < 1e10 ? v * inversesqrt(d) : backup;
}
void fragment() {
	vec4 u = clamp(vU, vec4(-1., 0., 0., 0.), vec4(1.));
	vec3 c = mix(mix(vStem.rgb, vTip, u.z), vec3(.62, .66, .72), u.w) * vStem.a;
	vec3 up = vec3(0., 1., 0.);
	float d = vT.y; vec3 V = grass_unit(CAMERA_POSITION_WORLD - vW, up), F = grass_unit(vN, up); if (dot(F, V) < 0.) F = -F; float fr = smoothstep(30., 170., d); vec3 N = grass_unit(mix(F, up, mix(.62, .90, fr)) + grass_unit(cross(F, vec3(0., 1., .01)), vec3(0.)) * u.x * .25, up);
	float rt = smoothstep(0., vT.x < .5 ? .95 : .62, u.y), mid = 1. - .22 * (1. - smoothstep(0., .35, abs(u.x))) * (1. - fr); vec3 al = mix(vec3(dot(c, vec3(.3, .55, .15))), c, .86) * mix(mix(.53, 1.30, rt), .98, fr * .7) * mid * .92 * .84;
	if (vT.x > .5 && u.y > .81) al *= .78 + .40 * abs(sin(u.y * 150. + u.x * 1.6)) * (1. - fr); // 麦粒一排排
	FOG = g_haze(vW, CAMERA_POSITION_WORLD, al); ALBEDO = al; NORMAL = mat3(VIEW_MATRIX) * N; ROUGHNESS = .8; SPECULAR = 0.; IRRADIANCE = vec4(mix(g_amb(N), g_hor.rgb, .23) * mix(mix(.73, 1., rt), .95, fr), 1.); vL = vec4(mat3(VIEW_MATRIX) * F, rt); LIGHT_VERTEX = VERTEX + (VIEW_MATRIX * vec4(g_sun.xyz, 0.)).xyz * .12;
}
void light() {
	float s = ATTENUATION; if (LIGHT_IS_DIRECTIONAL) s *= g_cloud(vW.xz); vec3 L = LIGHT_COLOR / PI / .923 * s; float b = max(dot(-VIEW, LIGHT), 0.), tl = b * b * b;
	DIFFUSE_LIGHT += L * (max(dot(NORMAL, LIGHT), 0.) * .62 + .22 + (.30 + .75 * tl) * vL.w * max(0., .35 - dot(vL.xyz, LIGHT) * .5)); float h = clamp(dot(NORMAL, grass_unit(VIEW + LIGHT, vec3(0.))), 0., 1.); SPECULAR_LIGHT += L * pow(h, 34.) * .045 * vL.w * (1. - smoothstep(30., 170., vT.y));
}
