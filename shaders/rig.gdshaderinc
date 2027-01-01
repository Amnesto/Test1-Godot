// 车、炮、飞机、弹：一台机器一个实例，零件的矩阵在 bones 贴图里（第 0 号单位矩阵，第 1 号放天气）。
// 实例：INSTANCE_CUSTOM = 骨头起点、烧毁程度、泥、随机数；COLOR = 左右履带走过几块板、履带抖动、备用
// 顶点：CUSTOM0 颜色（开方）+ 材质号；CUSTOM1 板面坐标 u v w h（w>0 四边有铆钉，0 大板缝，−1 没有，−9 也没有，带贴花就是单独贴的字，h=−7 倒角）；CUSTOM2 贴花 du dv 半径 哪一种，履带时是走一块板的位移；CUSTOM3 骨头、迷彩、泥
#ifdef BLEND
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;
#else
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
#endif
#ifdef NEAR_AIR
#define SHADE_BACK
#endif
#include "res://shaders/shade.gdshaderinc"
uniform sampler2D bones : filter_nearest, repeat_disable;
uniform sampler2D nz : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 ca; uniform vec3 cb; uniform vec3 cc; uniform vec4 cm;      // 迷彩底色、两种色块；cm = 种类 大小 黑边 错开
global uniform vec4 g_soil; global uniform vec4 g_dust;

varying vec3 vL; varying vec3 vM; varying vec3 vC; varying vec4 vU; varying vec4 vD; varying float vH; varying float vUp;
varying flat vec4 vS; varying flat vec4 vE; varying flat ivec2 vT;     // vS = 随机数 烧 泥 迷彩；vE = 湿 雪 倍率；vT = 材质 贴花

void vertex() {
	int k = int(INSTANCE_CUSTOM.x + .5) + int(CUSTOM3.x * 255. + .5), m = int(CUSTOM0.a * 255. + .5); ivec2 t = ivec2((k & 511) * 3, k >> 9);
	vec4 r0 = texelFetch(bones, t, 0), r1 = texelFetch(bones, t + ivec2(1, 0), 0), r2 = texelFetch(bones, t + ivec2(2, 0), 0); vec3 p = VERTEX, n = NORMAL; vD = CUSTOM2;
	if (m == 2) { if (vD.w > .5) { p += vD.xyz * fract(p.x > 0. ? COLOR.x : COLOR.y); if (vD.z * COLOR.z > 0.) p.y += COLOR.z * abs(vD.z) / length(vD.xyz) * sin(p.z * 5.3 + COLOR.w); /* 上面那段履带抖 */ } vD = vec4(0.); }
	vL = p; vM = n; vC = CUSTOM0.rgb * CUSTOM0.rgb; vU = CUSTOM1; vec4 q = vec4(p, 1.); VERTEX = vec3(dot(r0, q), dot(r1, q), dot(r2, q)); NORMAL = normalize(vec3(dot(r0.xyz, n), dot(r1.xyz, n), dot(r2.xyz, n)) + vec3(0., 1e-9, 0.));
	vH = VERTEX.y; vUp = (MODEL_NORMAL_MATRIX * NORMAL).y; vS = vec4(INSTANCE_CUSTOM.w, INSTANCE_CUSTOM.y, INSTANCE_CUSTOM.z * CUSTOM3.z * 1.275, CUSTOM3.y); vE = texelFetch(bones, ivec2(3, 0), 0); vT = ivec2(m, int(vD.w + .5));
}

float tri(vec3 q, vec3 n) { n *= n; return texture(nz, q.zy).g * n.x + texture(nz, q.xz).g * n.y + texture(nz, q.xy).g * n.z; }
vec3 grain(vec3 N, vec3 p, float h) { vec3 a = dFdx(p), b = dFdy(p), r = cross(b, N), q = cross(N, a); float d = dot(a, r); vec3 g = sign(d) * (dFdx(h) * r + dFdy(h) * q); return normalize(abs(d) * N - g); }
float h2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float star(vec2 p) { float t = atan(p.x, p.y), m = 6.28318 / 5.; t = abs(mod(t + m * .5, m) - m * .5); p = length(p) * vec2(sin(t), cos(t)); return dot(p - vec2(0., 1.), vec2(.951, .309)); }
// 德国五色菱形蒙布
vec3 loz(vec2 p) { p *= vec2(5.2, 3.3); p.x += p.y * .32; vec2 r = vec2(1., 1.732), a = mod(p, r) - r * .5, b = mod(p - r * .5, r) - r * .5, g = dot(a, a) < dot(b, b) ? a : b, id = p - g; int k = int(h2(floor(id * 3. + .5)) * 4.999); return k == 0 ? vec3(.052, .060, .105) : k == 1 ? vec3(.155, .115, .060) : k == 2 ? vec3(.050, .080, .055) : k == 3 ? vec3(.120, .075, .095) : vec3(.062, .092, .115); }
float seg(vec2 q, vec2 o, vec2 z) { vec2 u = abs(q - o) - z; return max(u.x, u.y); }
float ov(float a, float w, float x) { return 1. - smoothstep(a - w, a, x); } // x 小于 a 的部分

// 机徽、车徽、号码。返回颜色和覆盖。d 是离中心多远（米），R 半径
vec4 badge(vec2 d, float R, int k, float sd) {
	vec2 q = d / R, a = abs(q); float r = length(q), w = fwidth(r) + .012, f = w; const vec3 r_ = vec3(.36, .018, .020), w_ = vec3(.66, .64, .58), b_ = vec3(.016, .040, .17), g_ = vec3(.02, .12, .045), n_ = vec3(.010);
	if (k <= 6) { // 一战三色圆
		vec3 A, B, C; float s1 = .667, s2 = .333; if (k == 1) { A = b_; B = w_; C = r_; } else if (k == 2) { A = r_; B = w_; C = b_; s1 = .72; } else if (k == 3) { A = r_; B = b_; C = w_; } else if (k == 4) { A = r_; B = w_; C = g_; } else if (k == 5) { A = r_; B = b_; C = w_; s1 = .80; s2 = .60; } else { A = g_; B = w_; C = r_; }
		vec3 c = mix(C, B, smoothstep(s2 - w * .5, s2 + w * .5, r)); return vec4(mix(c, A, smoothstep(s1 - w * .5, s1 + w * .5, r)), ov(1., w, r));
	}
	float x = min(a.x, a.y), y = max(a.x, a.y);
	if (k == 7) return vec4(mix(w_, n_, ov(.17, f, x)), ov(.27, f, x) * ov(1., f, y));                                                                    // 1918 直十字
	if (k == 8) { float t = .13 + .30 * y * y; return vec4(mix(w_, n_, ov(t, f, x) * ov(1., f, y)), ov(t + .09, f, x) * ov(1.09, f, y)); }                  // 铁十字
	if (k == 9) return vec4(a.x < .33 ? r_ : w_, step(a.y, 1.) * step(a.x, .99));                                                                        // 英国坦克白红白竖条
	if (k == 10) return vec4(q.x < -.33 ? b_ : q.x < .33 ? w_ : r_, 1.);
	if (k == 11) return vec4(q.x < -.33 ? g_ : q.x < .33 ? w_ : r_, 1.);
	if (k == 12) return vec4(q.x < -.33 ? r_ : q.x < .33 ? w_ : b_, 1.);
	if (k == 13) return vec4(q.x < -.33 ? w_ : q.x < .33 ? b_ : r_, step(a.y, 1.) * step(a.x, 1.));
	const vec3 y_ = vec3(.52, .30, .022), rb = vec3(.012, .032, .115), rr = vec3(.24, .020, .016);
	if (k == 14) return vec4(mix(w_, n_, ov(.15, f, x)), ov(.29, f, x) * ov(1., f, y));
	if (k == 15) return vec4(w_, 1. - smoothstep(-w * .6, w * .6, star(q)));
	if (k == 17) return vec4(y_, 1. - smoothstep(-w * .6, w * .6, star(q)));
	if (k == 16) { float s = star(q); return vec4(mix(vec3(.42, .012, .010), w_, smoothstep(-.10 - w, -.10, s)), 1. - smoothstep(-w * .6, w * .6, s)); }
	if (k == 25) return vec4(w_, max(1. - smoothstep(-w * .6, w * .6, star(q / .80)), smoothstep(.86 - w, .86, r) * ov(1., w, r)));
	if (k == 18) { float t = atan(q.x, q.y), m = 6.28318 / 12., z = abs(mod(t + m * .5, m) - m * .5), yy = r * cos(z), xx = r * sin(z), ray = step(.46, r) * (1. - smoothstep(-w, w, xx - (.86 - yy) * .33)); return vec4(mix(vec3(.018, .050, .24), w_ * 1.15, max(ov(.42, w, r), ray)), ov(1., w, r)); } // 青天白日
	if (k == 19) { vec2 z = q + vec2(0., .15); float t = max(abs(z.x) * .866 + z.y * .5, -z.y); return vec4(y_, ov(.55, w, t) * smoothstep(.36 - w, .36, t)); }
	if (k == 20) return vec4(r < .36 ? rr : r < .45 ? w_ : r < .88 ? rb : y_, ov(1., w, r));
	if (k == 21) return vec4(r < .40 ? rr : rb, ov(1., w, r));
	if (k == 22) return vec4(r < .37 ? rr : r < .50 ? w_ : rb, ov(1., w, r));
	if (k == 23 || k == 39) { // 美国：蓝圆白星两边白条；39 是 1947 年起中间加一道红
		float ds = ov(.52, w, r), bo = ov(1., f, a.x) * ov(.17, f, a.y), bi = step(a.x, .965) * step(a.y, .13); const vec3 bl = vec3(.010, .022, .075); vec3 c = mix(bl, w_ * 1.1, bi); if (k == 39) c = mix(c, vec3(.36, .030, .030), bi * step(a.y, .045)); c = mix(c, bl, ds); return vec4(mix(c, w_ * 1.1, 1. - smoothstep(-w * .6, w * .6, star(q / .47))), max(ds, bo));
	}
	if (k == 24) return vec4(mix(vec3(.44, .012, .012), w_, smoothstep(.88 - w, .88, r)), ov(1., w, r));
	if (k == 26) { float xx = a.x, z = min(xx, abs(xx - .42)), b = ov(.10, w, z) * step(a.y, .62) * step(xx, .60); b = max(b, step(.88, r)); float hx = mod(q.x + .21, .42) - .21; b = max(b, step(.30, q.y) * step(q.y, .52) * step(0., hx) * step(hx, .20) * step(xx, .64)); return vec4(mix(w_, n_, b), ov(1., w, r)); } // 意大利三束法西斯
	if (k == 29) return vec4(q.x < -.33 ? rr : q.x < .33 ? w_ : rb, step(a.x, 1.) * step(a.y, 1.));
	if (k == 30) return vec4(q.x < -.33 ? b_ : q.x < .33 ? w_ : r_, step(a.x, 1.));
	if (k == 27) return vec4(w_ * 1.1, ov(.22, f, x) * step(y, 1.));
	if (k == 28) { float bo = ov(1., f, a.x) * ov(.19, f, a.y), bi = step(a.x, .955) * step(a.y, .135), ds = ov(.52, w, r); const vec3 bl = vec3(.012, .030, .105); vec3 c = mix(mix(bl, w_ * 1.1, bi), bl, ds); return vec4(mix(c, w_ * 1.1, ov(.22, w, r)), max(ds, bo)); }
	const vec3 yc = vec3(.60, .36, .022), rc = vec3(.34, .014, .012); float s = star(q); // 冷战
	if (k == 32) return vec4(mix(rc, yc, smoothstep(-.13 - w, -.13, s)), 1. - smoothstep(-w * .6, w * .6, s));
	if (k == 31) { float bo = step(a.x, 1.) * step(a.y, .20) * step(.40, a.x), yl = step(.155, a.y) + step(.955, a.x), t = star(q / .56), e = 1. - smoothstep(-w, w, t); vec3 c = mix(rc, yc, clamp(yl, 0., 1.)); return vec4(mix(c, mix(rc, yc, smoothstep(-.16 - w, -.16, t)), e), max(bo, e)); }
	if (k == 34) return vec4(mix(rc, yc * 1.1, 1. - smoothstep(-w, w, star(q / .80))), ov(1., w, r));
	if (k == 33) { float bo = step(a.x, 1.) * step(a.y, .20) * step(.40, a.x), yl = step(.15, a.y) + step(.95, a.x), e = ov(.52, w, r); vec3 c = mix(rc, yc, clamp(yl, 0., 1.)); return vec4(mix(c, mix(mix(rc, yc * 1.1, 1. - smoothstep(-w, w, star(q / .42))), yc, smoothstep(.47 - w, .47, r)), e), max(bo, e)); }
	if (k == 35) return vec4(s > -.045 ? rc : s > -.17 ? w_ : rc, 1. - smoothstep(-w * .6, w * .6, s));
	if (k == 36) { float ds = ov(.52, w, r), bo = ov(1., f, a.x) * ov(.17, f, a.y), bi = step(a.x, .955) * step(a.y, .125); return vec4(vec3(.035, .038, .042), max(ds * smoothstep(-w * .6, w * .6, star(q / .47)), bo * (1. - bi) * (1. - ds))); }
	if (k == 37) return vec4(r < .5 ? vec3(.20, .030, .026) : vec3(.022, .040, .10), ov(1., w, r));
	if (k == 101) return vec4(mix(vec3(.014, .093, .32), yc, ov(.62, w, r)), ov(1., w, r)); // 乌克兰蓝黄机徽
	if (k == 102) { // 伊拉克空军三角机徽，红色阿拉伯字母 ج 和白点
		float outline = max(-q.y - .54, a.x * .866 + q.y * .5 - .46);
		float band = max(abs(q.y - .04), a.x - .28);
		float hook = max(abs(length(q - vec2(.03,-.15)) - .205), min(q.x - .03, q.y + .22));
		vec3 ink = mix(g_, r_, ov(.065, w, min(band,hook)));
		return vec4(mix(ink,w_,ov(.053,w,length(q-vec2(.05,-.15)))),ov(0.,w,outline));
	}
	if (k == 103) { // 法国海军航空兵，三色圆徽叠黑锚
		vec3 disc = mix(mix(b_, w_, smoothstep(.32 - w, .32 + w, r)), r_, smoothstep(.68 - w, .68 + w, r));
		float ring = abs(length(q - vec2(0., .69)) - .11);
		float shaft = max(a.x, abs(q.y + .055) - .63);
		float stock = max(a.x - .29, abs(q.y - .4));
		float arms = max(abs(length(q + vec2(0., .04)) - .65), q.y + .34);
		float tip = max(abs(a.x - .54) - .05, abs(q.y + .36) - .14 + abs(a.x - .54));
		float ink = ov(.055, w, min(min(ring, shaft), min(stock, min(arms, tip))));
		return vec4(mix(disc, vec3(.007), ink), ov(1., w, r));
	}
	if (k == 100) return vec4(q.x < 0. ? vec3(.20, .030, .026) : vec3(.022, .040, .10), step(a.x, 1.) * step(a.y, 1.));
	if (k == 38) return vec4(w_, ov(.20, f, abs(q.y + .35 - a.x * .9)) * step(a.x, .85));
	if (k >= 40 && k < 100) { // 号码：个位是数字，十位是颜色：4 白 5 红 6 黑 7 黄 8 蓝 9 红字白边。每辆车换一套数字，两边一样
		int o = (k - 40) % 10, g = (k - 40) / 10, sq = int(sd * 40.), mu = sq & 3, D = (o * (mu == 0 ? 1 : mu == 1 ? 3 : mu == 2 ? 7 : 9) + sq / 4) % 10; float e = 9.; const float t = .12, X = .62;
		if (D != 1 && D != 4) e = min(e, seg(q, vec2(0., 1. - t), vec2(X, t))); if (D != 1 && D != 4 && D != 7) e = min(e, seg(q, vec2(0., t - 1.), vec2(X, t))); if (D > 1 && D != 7) e = min(e, seg(q, vec2(0.), vec2(X, t)));
		if (D != 5 && D != 6) e = min(e, seg(q, vec2(X - t, .5), vec2(t, .5))); if (D != 2) e = min(e, seg(q, vec2(X - t, -.5), vec2(t, .5))); if (D != 1 && D != 2 && D != 3 && D != 7) e = min(e, seg(q, vec2(t - X, .5), vec2(t, .5))); if (D == 0 || D == 2 || D == 6 || D == 8) e = min(e, seg(q, vec2(t - X, -.5), vec2(t, .5)));
		vec3 c = g == 1 || g == 5 ? vec3(.45, .016, .012) : g == 2 ? vec3(.026) : g == 3 ? vec3(.66, .42, .040) : g == 4 ? vec3(.014, .078, .33) : w_ * 1.1; if (g == 5) { c = mix(c, w_ * 1.1, smoothstep(-w * .5, w * .5, e)); e -= .10; } return vec4(c, 1. - smoothstep(-w * .5, w * .5, e));
	}
	return vec4(0.);
}

void fragment() {
	int m = vT.x; vec3 N = normalize(NORMAL), ml = normalize(vM); float D = length(VERTEX);
#ifdef BLEND
	if (m == 21) { // 能看穿的玻璃：正看透，斜看映天光；烧过的发黑
		float f = pow(1. - abs(dot(N, normalize(VIEW))), 3.), n = texture(nz, vL.xy * .7 + vL.zx * .5 + vS.x).g, soot = smoothstep(.5, .9, vS.y);
		ALBEDO = mix(vec3(.022, .028, .028), vec3(.008, .009, .010), soot);
		ROUGHNESS = mix(.07, .92, soot); SPECULAR = mix(.6, .16, soot);
		ALPHA = mix(clamp(.17 + .62 * f + .10 * smoothstep(.55, .75, n) + vS.y * .5, 0., .92), .95, soot);
	} else { vec4 b = badge(vD.xy, vD.z, vT.y, vS.x); float mid = tri(vL * .9 + vS.x * 3., ml), z = vS.y > 0. ? smoothstep(.75 - vS.y, 1.05 - vS.y * .9, mid + .15) * min(1., vS.y * 1.3) : 0.; ALBEDO = mix(b.rgb * (.72 + .5 * mid), vec3(.02), z); ROUGHNESS = .6; ALPHA = b.a * (1. - .97 * z); }
	NORMAL = N;
#else
	vec3 c = vC; float ro = .7, me = 0., h = 0., mud = 0., big = tri(vL * .17 + vS.x, ml), mid = tri(vL * .9 + vS.x * 3., ml), sp = .5;
#ifdef FAR
	float fin = .5; const float k1 = 0., k2 = 0.;
#else
	float fin = tri(vL * 6.1, ml), k1 = 1. - smoothstep(10., 55., D), k2 = 1. - smoothstep(3., 16., D);
#endif
	if (cm.x > .5 && vU.z > -1.5) {
		if (cm.x < 1.5) { if (vS.w > .5 && (m == 0 || ml.y > -.35)) { // k 的小数管第三种颜色占多少
			float n = tri(vL * cm.y + 7.3 + cm.w, ml) * .9 + mid * .1, n1 = tri(vL * cm.y * 1.13 + vec3(3.1, 9.7, 5.) + cm.w, ml) * .9 + mid * .1, t3 = .55 - (cm.x - 1.) * .2; c = mix(c, cb, smoothstep(.47, .48, n)); c = mix(c, cc, smoothstep(t3, t3 + .01, n1)); float e = min(abs(n - .475), n < .47 ? abs(n1 - t3 - .005) : 9.); c = mix(c, vec3(.008), clamp(cm.z, 0., 1.) * (1. - smoothstep(.004, .009, e))); } }
		else if (cm.x < 2.5 && m == 4 && c.b > c.r * .7 && c.r < .4) c = mix(loz(vU.xy), vec3(.090, .090, .082), .30 + .45 * smoothstep(30., 160., D)) * .95;
	}
	switch (m) {
	case 0: { // 刷漆的铁皮：铆钉、板缝、倒角先磨掉、锈、雨痕
		ro = .70; sp = .35; float e = 9., rv = 9.;
#ifndef FAR
		if (vU.z > 0.) { vec2 q = min(vU.xy, vU.zw - vU.xy); e = min(q.x, q.y); vec2 t = q.x < q.y ? vec2(q.x - .032, vU.y) : vec2(q.y - .032, vU.x); rv = length(vec2(t.x, (fract(t.y / .078) - .5) * .078)); }
		else if (vU.z > -.5) { vec2 q = abs(fract(vU.xy / vec2(1.04, 1.6) + .5) - .5) * vec2(1.04, 1.6); e = min(q.x, q.y); vec2 t = q.x < q.y ? vec2(abs(q.x) - .034, vU.y) : vec2(abs(q.y) - .034, vU.x); rv = length(vec2(t.x, (fract(t.y / .078) - .5) * .078)); }
		if (vU.z > -.5) { float dome = 1. - smoothstep(.006, .013, rv); h += dome * .004; c *= 1. + .22 * dome * k1 - .35 * k1 * (1. - smoothstep(.013, .022, rv)) * (1. - dome); c *= 1. - .45 * (1. - smoothstep(0., .006, e)) * k1; }
#endif
		float wr = smoothstep(.56, .70, fin * .6 + mid * .4 + (1. - smoothstep(0., .03, e)) * .13), met = min(1., vS.z * 3.); if (vU.w < -6.5) { wr = max(wr, smoothstep(.40, .62, fin * .55 + mid * .45) * .95); c *= 1.10; ro = .56; }
		c = mix(c, vec3(.10, .095, .088), wr * .6 * k1); me = wr * .5 * k1; c *= .80 + .42 * mid; c = mix(c, vec3(.13, .058, .026), smoothstep(.60, .76, big * .45 + fin * .55) * .55 * met); c *= 1. - mix(.08, .22, met) * smoothstep(.55, .75, texture(nz, vec2(vL.x + vL.z, vL.y * .13) * 1.7).g) * (1. - abs(ml.y)); mud = 1.;
		if (cm.x > 2.5 && max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)) < .05 && c.g > .14) { float pn = h2(floor(vU.xy / vec2(1.04, 1.6) + .5) + 3.); c *= .84 + .30 * pn; ro = .36 + .16 * fin + .10 * pn; me = .55; } // 不刷漆的铝皮
		break; }
	case 1: ro = .36 + .25 * fin; me = .85; c *= .75 + .6 * mid; break;
	case 2: { ro = .55; me = .45; c = mix(c, vec3(.30, .28, .26), smoothstep(.55, .72, fin) * .5); mud = 1.6; vec2 q = abs(fract(vU.xy * vec2(1. / max(.05, vU.z), 1.)) - .5); c *= 1. - .4 * smoothstep(.40, .49, q.x); break; }
	case 3: { float g = texture(nz, vec2(vL.x * 9. + vL.y * 7., vL.z * .7 + vL.y * .3)).g, f = texture(nz, vec2(vL.x * 40. + vL.y * 31., vL.z * 1.9)).g; c *= .62 + .5 * g + .35 * f; c = mix(vec3(dot(c, vec3(.3, .59, .11))), c, .72) * .74; ro = .55; h += f * .0006; mud = .35; break; }
	case 4: { ro = .82; float s = max(.05, abs(vU.z)), x = (fract(vU.x / s + .5) - .5) * s, rb = exp(-x * x / .0011); h += rb * .006; c *= .90 + .18 * mid + .05 * fin; c *= 1. + .10 * rb * k1; mud = .12; sp = .3; break; }
	case 5: ro = .92; c *= .8 + .5 * fin; mud = 1.3; sp = .3; break;
	case 6: ro = .10; break;
	case 7: ro = .38 + .2 * fin; me = .8; c *= .7 + .6 * mid; break;
	case 23: { // 老式青铜炮，铸纹里的暗锈与擦亮的凸面
		float stain = smoothstep(.57, .76, .7 * mid + .3 * fin);
		c = mix(c * vec3(1.12, 1.18, 1.08), vec3(.075, .066, .038), stain * .45);
		me = .91 - .17 * stain; ro = .25 + .09 * fin + .16 * stain; break;
	}
	case 8: ro = .80; c *= .75 + .5 * fin; h += fin * .0008; break;
	case 9: { vec2 q = vL.xz * 90. + vL.y * 70.; c *= .72 + .5 * mid + .22 * sin(q.x) * sin(q.y) * k2; ro = .95; h += fin * .004; mud = .6; sp = .2; break; }
	case 10: ro = 1.; sp = .1; break;
	case 11: ro = .62; me = .6; c *= .7 + .6 * mid; c = mix(c, vec3(.15, .065, .03), smoothstep(.5, .7, fin) * .5); mud = 1.; break;
	case 12: { float g = texture(nz, vec2(vL.y * 5. + vL.x * 5., vL.z * .5)).g; c *= .68 + .62 * g; ro = .36; c = mix(vec3(dot(c, vec3(.3, .59, .11))), c, .85); break; }
	case 13: c = g_soil.rgb * (.55 + .8 * mid); ro = .98; h += fin * .01; break;
	case 14: ro = .6; break;
	case 18: c *= .62 + .7 * mid; c *= .85 + .3 * fin; ro = .9; h += fin * .012; mud = .3; break;
	case 19: { c *= (.62 + .55 * mid) * (.9 + .2 * fin); c *= 1. - .45 * smoothstep(.55, .85, texture(nz, vec2(vL.x + vL.z, vL.y * .14) * .37).g) * (1. - abs(ml.y)); c = mix(c, vec3(.085, .105, .045), smoothstep(.56, .72, big * .5 + fin * .5) * .5 * max(ml.y, 0.)); ro = .93; h += fin * .006; mud = .7; break; }
	case 22: { float g = texture(nz, vec2(vL.x * 9. + vL.y * 7., vL.z * .7 + vL.y * .3)).g; c *= .74 + .26 * mid + .22 * g; c = mix(c, vec3(.11, .075, .045), smoothstep(.60, .72, fin * .6 + mid * .4) * .5 * k1); ro = .55 + .2 * fin; mud = .7; break; } // 上过漆的木头，磨破处露出木色
	case 20: c = mix(g_soil.rgb * .10, vec3(.020, .020, .014), .4); ro = .06; break;
	}
	if (vT.y > 0) { vec4 b = badge(vD.xy, vD.z, vT.y, vS.x); c = mix(c, b.rgb * (.72 + .5 * mid), b.a * (1. - .25 * smoothstep(.55, .75, fin))); }
	{ float lo = smoothstep(1.5, .1, vH) * .55 + smoothstep(.55, 0., vH) * .5, z = clamp((lo + (big - .5) * 1.2 + (fin - .5) * .6) * mud * vS.z, 0., .93); c = mix(c, mix(g_soil.rgb * .42, g_dust.rgb * .42, .35) * (.7 + .6 * fin), z); ro = mix(ro, .95, z); me *= 1. - z; } // 泥和土：越低越多
	if (vE.x > 0.) { float z = vE.x * (1. - .5 * step(.9, ro)); c *= 1. - .30 * z; ro = mix(ro, ro * .45, z * (.5 + .5 * max(vUp, 0.))); }
	if (vE.y > 0. && m != 2) { float z = vE.y * smoothstep(.55, .85, vUp + (fin - .5) * .5 + (mid - .5) * .4) * (1. - min(1., vS.y * 1.5)); c = mix(c, vec3(.72, .75, .80), z); ro = mix(ro, .9, z); me *= 1. - z; } // 朝上的面积雪
	if (vS.y > 0.) {
		// 用零件本地坐标的同一组噪声，炮塔抛出后烧痕仍贴着表面。下部保留些泥土和旧漆。
		float z = smoothstep(.75 - vS.y, 1.05 - vS.y * .9, big * .4 + mid * .6 + .25) * min(1., vS.y * 1.3);
		float heat = smoothstep(.55, 1., vS.y), low = (m == 2 || m == 5) ? 1. - smoothstep(.25, 1.35, vH) : 0.;
		z *= 1. - (.10 + .16 * low) * (1. - heat) - .12 * low * heat;
		vec3 soot = mix(vec3(.008, .009, .010), vec3(.037, .036, .034), smoothstep(.32, .69, big * .67 + mid * .33));
		// 裸露棱角轻微反光，金属氧化斑和哑光积炭分开。橡胶、木头和织物只炭化。
		float steel = (m == 0 || m == 1 || m == 2 || m == 7 || m == 11) ? 1. : 0.;
		float chip = steel * k1 * smoothstep(.56, .75, mid * .46 + fin * .54 + (vU.w < -6.5 ? .13 : 0.));
		float oxide = steel * smoothstep(.53, .69, big * .52 + mid * .25 + fin * .23);
		soot = mix(soot, vec3(.093, .038, .015), oxide * .78);
		soot = mix(soot, vec3(.11, .104, .094), smoothstep(.51, .69, mid * .68 + fin * .32) * smoothstep(.3, .85, vUp) * .72);
		soot = mix(soot, vec3(.098, .096, .092), chip * .58);
		c = mix(c, soot * (.68 + .64 * fin), z);
		ro = mix(ro, .96 - .29 * chip, z); me = mix(me, chip * .5, z); sp = mix(sp, .19 + .14 * chip, z);
	}
#ifndef FAR
	if (k1 > .01 && h > 0.) N = normalize(mix(N, grain(N, VERTEX, h), k1 * .9));
#endif
#ifdef NEAR_AIR
	if (m == 4) BACKLIGHT = c * .30; // 蒙布透光
#endif
	ALBEDO = c; ROUGHNESS = max(ro, mix(.1, .45, smoothstep(8., 60., D))); METALLIC = me; SPECULAR = sp; NORMAL = N;
#endif
	SHADE
}
