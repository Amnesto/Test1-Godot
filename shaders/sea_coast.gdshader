shader_type spatial;
// 岸上的地和海底。网格 32×32 格一块，实例第一行是 左上角 x z、一格几米、换粗细的距离；高从贴图里取，远处一点点并成粗格子
render_mode skip_vertex_transform, cull_back, specular_schlick_ggx;
#include "res://shaders/globals.gdshaderinc"
#include "res://shaders/sea_coast_land.gdshaderinc"
uniform sampler2DArray mats : filter_linear_mipmap_anisotropic, repeat_enable; // 草 岩 沙 砾石 土 泥：明暗（/3）、法线 x z、偏色
uniform vec3 cG; uniform vec3 cF; uniform vec3 cR; uniform vec3 cS; uniform vec4 bk; // 草地 林木 岩 沙的颜色；林木、田的多少，树冠多高，是不是白垩崖
uniform float runup; uniform float treed; uniform vec2 alp;  // 浪能爬多高；近处单棵的树画到多远
varying vec3 vP; varying float vC; varying float vT; // 林冠抬了几成
void vertex() {
	vec4 A = vec4(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0], MODEL_MATRIX[3][0]); vec3 cam = CAMERA_POSITION_WORLD; vec2 g = VERTEX.xz, w = A.xy + g * A.z; float y = land_y(w), d = distance(vec3(w.x, y, w.y), cam), k = clamp((d / A.w - .64) / .32, 0., 1.);
	vec2 odd = mod(g, 2.); g -= odd * k * vec2(1.); w = A.xy + g * A.z; y = land_y(w); float fo = land_cov(w, 0.).r, t = smoothstep(treed * .72, treed, d); vT = t; vC = fo * t * step(1., y);
	if (vC > 0.) { float n = textureLod(g_noise, w / 53., 0.).r * .6 + textureLod(g_noise, w / 19., 0.).g * .4, f = smoothstep(14., 5., A.z); y += bk.z * smoothstep(.15, .6, vC) * (.72 + (n - .5) * .9 * f); }
	vP = vec3(w.x, y, w.y); VERTEX = (VIEW_MATRIX * vec4(vP, 1.)).xyz; vec4 c = PROJECTION_MATRIX * vec4(VERTEX, 1.); c.z = max(c.z, c.w * 1e-7); POSITION = c; NORMAL = vec3(0., 1., 0.);
}
varying float vL; varying float vB;
// 分支里取杂点：自己给粗细，用引擎现算的导数会出坏数
vec4 nz(vec2 u, float g) { return textureLod(g_noise, u, max(log2(g * 256.), 0.)); }
void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD; vec2 p = vP.xz, dx = dFdx(p), dy = dFdy(p), dyx = vec2(dFdx(vP.y), dFdy(vP.y)); float D = length(vP - cam), lp = max(max(length(dx), length(dy)), max(abs(dyx.x), abs(dyx.y))), e = max(mix(hfw.y, hww.y, smoothstep(.93, .995, max(abs(p.x), abs(p.y)) / hfw.x)), lp * .8), h = land_y(p); vec2 gr = vec2(land_y(p + vec2(e, 0.)) - land_y(p - vec2(e, 0.)), land_y(p + vec2(0., e)) - land_y(p - vec2(0., e))) / (2. * e);
	float lc = max(log2(lp / (covw.x * 2. / covw.y)), 0.); vec4 co = land_cov(p, lc), li = land_two(lit, lit2, p, lc); vec3 N = normalize(vec3(-gr.x, 1., -gr.y)); float sl = 1. - N.y;
	vec4 n1 = texture(g_noise, p / 2300.), n2 = texture(g_noise, p * mat2(vec2(.8, .6), vec2(-.6, .8)) / 610.), n3 = texture(g_noise, p / 133.), n4 = texture(g_noise, p.yx / 31.), n5 = texture(g_noise, p / 9.);
	float near = clamp(1.5 - lp / .35, 0., 1.), mid = clamp(1.4 - lp / 3., 0., 1.); vec3 T = normalize(vec3(1., gr.x, 0.)), B = normalize(vec3(0., gr.y, 1.)); vec2 bump = vec2(0.); float rough = .95, wet = 0.; vec3 c = cS;
	vec2 rp = p * mat2(vec2(.82, .57), vec2(-.57, .82));
#define TX(l, u, s) textureGrad(mats, vec3((u) / (s), l), dx / (s), dy / (s))
	// 岩石只在陡的地方，坡度的门槛让杂点咬得参差
	float cliff = smoothstep(.20, .40, sl + (n4.g - .5) * .16 * mid + (n3.r - .5) * .06), shore = smoothstep(4.4, 1.5, h + (n4.g - .5) * 2.2 * mid + (n3.g - .5) * 1.2) * (1. - cliff), under = smoothstep(.15, -.35, h);
	float gravel = shore * smoothstep(.10, .22, sl + (n3.r - .5) * .12); // 陡一点的滩是砾石
	if (under < 1.) {
		c = cG * (.62 + .5 * n1.r + .35 * n3.r); c = mix(c, cG * vec3(1.35, 1.18, .85), smoothstep(.45, .75, n2.g) * .5); c *= mix(1., .72 + .56 * n4.g, mid);
		// 田：一块一块，边上是树篱或者田埂
		float fk = co.g; if (fk > .01) {
			vec2 q0 = p + (vec2(n2.r, n1.g) - .5) * 70., q = q0 * mat2(vec2(.93, .37), vec2(-.37, .93)) / vec2(150., 105.); q.x += floor(q.y) * .37; vec2 f = floor(q), ed = abs(fract(q) - .5); float r = fract(sin(dot(f, vec2(12.9, 78.2))) * 43758.5), r2 = fract(r * 7.3), r3 = fract(r * 31.7);
			vec3 fc = r2 < .30 ? cG * vec3(1.9, 1.62, 1.02) : r2 < .5 ? mix(cS, cG, .55) * vec3(.62, .52, .42) : r2 < .8 ? cG * vec3(.80, 1.08, .72) : cG * vec3(1.35, 1.38, .8); vec2 cr = r3 < .5 ? q : q.yx * vec2(.7, 1.43); float row = sin(cr.x * 150. * 6.2832 / 2.4 * .8); fc *= .86 + .28 * n4.r * mid + .10 * row * near + .10 * (n5.g - .5) * mid;
			float on = fk * smoothstep(.02, .10, fk) * step(r, .93); c = mix(c, fc, on * .9); float hd = smoothstep(.458 - lp * .003, .478, max(ed.x, ed.y + .012)); c = mix(c, cF * (.8 + .5 * n5.r), hd * on * .85); }
		if (near > 0.) { vec4 a = TX(0., rp, 4.7), b = TX(0., p, 13.); float l = a.r * b.r * 9.; c *= mix(vec3(1.), vec3(clamp(l, .35, 2.2)) * vec3(1. + (a.a - .5) * .5, 1., 1. - (a.a - .5) * .5), near * .85); bump += (a.gb - .5) * .9 * near; }
		// 树线以上：碎石坡，再上面有雪
		{ float up = smoothstep(alp.x * .8, alp.x * 1.25, h + (n2.r - .5) * alp.x * .9 + (n3.g - .5) * 60. + sl * 160.); c = mix(c, cR * (.62 + .5 * n4.g + .3 * n5.r) * mix(vec3(1.), vec3(.92, 1., .98), n2.g), up * .85); float sw = smoothstep(alp.y * .9, alp.y * 1.25, h + (n2.g - .5) * alp.y * .5 + (n3.r - .5) * 130.) * smoothstep(.42, .26, sl + (n4.g - .5) * .12); c = mix(c, vec3(.70, .74, .80), sw); }
		// 镇子里踩秃了的地
		float tn = co.b * smoothstep(.42, .66, n3.g * .5 + n4.r * .5 + co.b * .22 - .12); c = mix(c, mix(cS, cR, .5) * vec3(.62, .56, .48) * (.75 + .5 * n5.r), tn * .48);
		// 林子：近处是树底下的暗地，远处是树冠连成的一片
		float fo = smoothstep(.12, .45, co.r); if (fo > 0.) { float g1 = n5.r * .55 + n4.g * .45, far = vT; vec3 fc = cF * (.50 + .95 * mix(.5, n5.g, clamp(1.4 - lp / .9, 0., 1.)) * .6 + .55 * mix(n3.r, n4.r, clamp(1.5 - lp / 1.6, 0., 1.))); vec3 fl = mix(cF * .55, cG * .5, .4) * (.7 + .5 * n5.r); float gc = lp / 23., gk = clamp(1.6 - lp / 1.4, 0., 1.); vec2 pq = (mat2(vec2(.6, .8), vec2(-.8, .6)) * p + (n2.rg - .5) * 60.) / 173., cg = vec2(0.); float gq = lp / 173.; // 花纹二十来米就重一遍：离远了换成大一号、转开、揉弯的那张，不然远处的林子是一格一格的点子
			if (gk > 0.) cg = vec2(nz((p + vec2(2.5, 0.)) / 23., gc).r - nz((p - vec2(2.5, 0.)) / 23., gc).r, nz((p + vec2(0., 2.5)) / 23., gc).r - nz((p - vec2(0., 2.5)) / 23., gc).r) * gk; if (gk < 1.) cg += vec2(nz(pq + vec2(.02, 0.), gq).g - nz(pq - vec2(.02, 0.), gq).g, nz(pq + vec2(0., .02), gq).g - nz(pq - vec2(0., .02), gq).g) * (1. - gk) * .8; 
			c = mix(c, mix(fl, fc, far), fo); bump += cg * -2.6 * far * fo * clamp(1.6 - lp / 9., 0., 1.); }
	}
	// 沙和砾石：越靠水越湿越暗
	if (shore > 0. || under > 0.) { vec3 sc = cS * (.80 + .35 * n5.r * mid + .10 * (n3.g - .5)); if (near > 0.) { vec4 a = TX(2., rp, 3.1), b = TX(3., p, 2.6); sc *= mix(1., clamp(mix(a.r * 3., b.r * 3., gravel), .3, 2.), near * .9); bump = mix(bump, (mix(a.gb, b.gb, gravel) - .5) * mix(.7, 1.6, gravel) * near, max(shore, under)); } sc = mix(sc, mix(cR, vec3(dot(cR, vec3(.33))), .5) * (.7 + .6 * n4.g), gravel * .7); c = mix(c, sc, max(shore, under)); }
	if (cliff > 0. && under < 1.) { // 岩壁：横的层理、竖的水沟
		float st = nz(vec2(h / 26. + n3.r * .6, n2.g * .4), lp / 26.).r, st2 = nz(vec2(h / 7. + n4.r * .5, p.x / 90.), lp / 7.).g, rib = nz(vec2(dot(p, vec2(gr.y, -gr.x)) / max(length(gr), .05) / 21., h / 160.), lp / 21.).r; vec3 rc = cR * (.62 + .34 * n4.g + .30 * n5.r) * (.78 + .30 * smoothstep(.35, .65, st)) * (.86 + .28 * st2) * (.74 + .5 * rib);
		if (bk.w > .5) rc = mix(rc, cR * (.86 + .22 * rib), .6); else rc = mix(rc, cG * .8, smoothstep(.55, .75, n3.g + (N.y - .6) * .7) * .5); // 石缝里长草
		if (near > 0.) { vec3 an = abs(N); vec2 ux = vec2(vP.z, vP.y), uz = vec2(vP.x, vP.y); vec4 a = textureGrad(mats, vec3(ux / 7.3, 1.), vec2(dx.y, dyx.x) / 7.3, vec2(dy.y, dyx.y) / 7.3), b = textureGrad(mats, vec3(uz / 7.3, 1.), vec2(dx.x, dyx.x) / 7.3, vec2(dy.x, dyx.y) / 7.3); float kx = an.x / (an.x + an.z + .001); vec4 m = mix(b, a, kx); rc *= mix(1., clamp(m.r * 3., .25, 2.2), near); bump = mix(bump, (m.gb - .5) * 1.5 * near, cliff); }
		bump += vec2(rib - .5, st2 - .5) * .9 * mid * cliff; c = mix(c, rc, cliff); }
	wet = smoothstep(runup + .7, runup - .5, h + (n5.g - .5) * .5) * (1. - under); c *= mix(1., mix(.50, .66, cliff), wet); rough = mix(rough, .42, wet * (1. - cliff)); c = mix(c, mix(c, vec3(.030, .036, .014), .65), cliff * smoothstep(1.4, .3, h + (n4.r - .5) * .9)); // 礁石上的海草带
	if (under > 0.) { // 海底：沙、暗的草和礁石，浅处有水面聚出来的光纹
		float wd = smoothstep(.52, .66, n3.r * .5 + n2.r * .5 + (n4.g - .5) * .25) * smoothstep(-1.2, -4., h), rk = smoothstep(.16, .34, sl); vec3 b = c * mix(1., .62, smoothstep(-2., -14., h)); b = mix(b, vec3(.030, .042, .018) * (.7 + .8 * n5.r), wd * .8); b = mix(b, cR * .45 * (.6 + .7 * n5.g), rk);
		float d = max(-h, 0.), a = smoothstep(.0, .8, d) * exp(-d * .13) * clamp(1.5 - lp / .5, 0., 1.); if (a > .01) { vec2 u = p + g_sun.xz * d * .5; float q1 = nz(u / 11. + g_time * vec2(.021, .013), lp / 11.).r, q2 = nz(u.yx / 8.3 - g_time * vec2(.017, .023), lp / 8.3).g, q = 1. - abs(q1 + q2 - 1.) * 3.2; b *= 1. + a * (pow(max(q, 0.), 5.) * 1.9 - .30) * g_suncol.w; }
		c = mix(c, b, under); }
	{ float gl = .09 * clamp(sl * 5., 0., 1.) * (1. - under) * clamp(1.6 - lp / 12., 0., 1.); if (gl > .002) { vec2 q = p * mat2(vec2(.8, .6), vec2(-.6, .8)); float g = lp / 310.; bump += vec2(nz((q + vec2(7., 0.)) / 310., g).r - nz((q - vec2(7., 0.)) / 310., g).r, nz((q + vec2(0., 7.)) / 310., g).r - nz((q - vec2(0., 7.)) / 310., g).r) * gl * 40.; } } // 山坡上的小沟小坎
	N = normalize(N + (T * bump.x + B * bump.y) * mix(1., .55, under)); float sn = g_snow * smoothstep(.55, .80, N.y + (n4.g - .5) * .3) * (1. - under) * (1. - wet); c = mix(c, vec3(.72, .76, .82) * (.85 + .15 * n5.r), clamp(sn * 1.3, 0., 1.)); c *= 1. - .28 * g_wet * (1. - under); rough -= .25 * g_wet; c = mix(c, vec3(dot(c, vec3(.30, .59, .11))), g_night * .8);
	vL = li.r * mix(1., g_cloud(p), 1.); vB = smoothstep(.12, .45, co.r) * vT; FOG = g_haze(vP, cam, c); ALBEDO = c; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz); ROUGHNESS = rough; SPECULAR = .25; AO = 1.; IRRADIANCE = vec4(g_amb(N) * mix(.35, 1., li.g) * mix(1., .80, smoothstep(.12, .45, co.r)), 1.);
}
void light() { float s = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? vL : 1.), nl = dot(NORMAL, LIGHT); DIFFUSE_LIGHT += LIGHT_COLOR / PI * s * mix(max(nl, 0.), clamp((nl + .25) / 1.25, 0., 1.) * .80, vB); vec3 H = normalize(VIEW + LIGHT); float a = ROUGHNESS * ROUGHNESS, nh = max(dot(NORMAL, H), 0.), k = nh * nh * (a * a - 1.) + 1.; SPECULAR_LIGHT += LIGHT_COLOR * s * max(nl, 0.) * a * a / (PI * k * k) * .02 * SPECULAR_AMOUNT; }
