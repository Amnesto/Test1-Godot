// 地面。GEO 0：整齐的网格（没有壕沟弹坑的格子，近处有垄沟和车辙的起伏） 1：六个顶点一个方块（有壕沟弹坑的，按坡切对角线） 2：地图外面的地
// 高度和模拟用的完全一样：3 米格切成两个三角（对角线 b–c），再加半米一格的细节。颜色算法照抄网页版 terra.js 的 groundMat
#include "res://shaders/globals.gdshaderinc"
#define GAL .84
#define TS 15.
#if GEO < 2
uniform sampler2D ht : filter_nearest, repeat_disable; // 401²：高度、法线 xz
#endif
uniform sampler2D td : filter_nearest, repeat_disable; // 2400²：壕沟、弹坑、胸墙比地面高多少米
uniform sampler2D ta : filter_linear_mipmap_anisotropic, repeat_disable; // 顶点往旁边挪多少（±.6 米）、细节的法线
uniform sampler2D tb : filter_linear_mipmap_anisotropic, repeat_disable; // 采光、翻土、积水
uniform float det; // 这张地图有没有细节高度
uniform float near_r; // 小起伏画到多远，米
#ifndef SHADE
uniform sampler2D gc : filter_linear_mipmap_anisotropic, repeat_disable; uniform sampler2D gm : filter_linear_mipmap_anisotropic, repeat_disable; uniform sampler2D gl : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D fc : filter_linear_mipmap_anisotropic, repeat_disable; uniform sampler2D tr : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2DArray lc : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray ln : filter_linear_mipmap_anisotropic, repeat_enable; uniform vec3 mn[7]; uniform vec3 so; uniform float snw; uniform float sand;
#endif
uniform sampler2D gr : filter_linear, repeat_disable; // 离路边、路中多远，石板路
uniform sampler2D gmv : filter_linear, repeat_disable; // 顶点里用的 gm

varying vec3 vP; varying vec3 vN; varying vec2 vG; varying float cs; varying float vD; // vD：细节比 3 米格的地面高多少

#if GEO < 2
float hgt(vec2 p) {
	vec2 q = clamp((p + 600.) / 3., 0., 399.999); ivec2 i = ivec2(q); vec2 f = q - vec2(i); float a = texelFetch(ht, i, 0).r, b = texelFetch(ht, i + ivec2(1, 0), 0).r, c = texelFetch(ht, i + ivec2(0, 1), 0).r, d = texelFetch(ht, i + ivec2(1, 1), 0).r; return f.x + f.y < 1. ? a + (b - a) * f.x + (c - a) * f.y : d + (c - d) * (1. - f.x) + (b - d) * (1. - f.y);
}
#endif
vec2 fuv(vec2 p) { return vec2(p.x * .9928 + p.y * .1197 + 9. * sin(p.y / 210.), -p.x * .1197 + p.y * .9928 + 10. * sin(p.x / 260. + 1.)); }
// 几何、明暗和积水共用垄沟的相位与车辙的走向。
vec2 furrow(vec2 p, float rs) {
    vec2 q = fuv(p);
    vec2 bend = textureLod(g_noise, p / 83., 0.).rg - .5;
    float along = rs > 0. ? q.x : q.y;
    float phase = (rs > 0. ? q.y : q.x) * 4.6 + 3.5 * bend.x + .46 * textureLod(g_noise, p / 14., 0.).r;
    phase += 1.38 * sin(along * .19 + bend.y * 2.) + .46 * sin(along * .44 + bend.x);
    return vec2(phase, .27 + .73 * smoothstep(-.23, .16, bend.y));
}
vec3 wheel(vec2 p) {
    vec3 n = textureLod(g_noise, p / 36., 0.).rgb;
    return vec3(.82 + .34 * (n.r - .5), .20 + .18 * n.b, smoothstep(.29, .62, n.g));
}
// 垄沟和车辙的高低，米
float relief(vec2 p, float d) {
	float k = 1. - smoothstep(near_r * .45, near_r * .9, d); if (k <= 0.) return 0.; vec2 u = (p + 700.) / 1400.; float rs = textureLod(gmv, u, 0.).a * 2. - 1., ra = abs(rs), h = 0.; if (ra > .06) { vec2 f = furrow(p, rs); h = sin(f.x) * .055 * smoothstep(.06, .5, ra) * f.y; }
    vec4 L = textureLod(gr, u, 0.);
    if (L.r > .985) {
        vec3 track = wheel(p); float s = ((1. - L.g) * 4. - track.x) / track.y;
        h = h * .2 + (.024 * exp(-pow(abs(abs(s) - 1.75) / .96, 2.)) - .063 * exp(-s * s)) * track.z * (1. - L.a);
    }
    return h * k;
}

#if GEO < 2
vec3 node(vec2 w, vec3 cam) {
	float d = 0.; vec2 g = w;
#if GEO == 1
	ivec2 k = clamp(ivec2(round((w + 600.) * 2.)), ivec2(0), ivec2(2399)); d = texelFetch(td, k, 0).r; vec4 a = texelFetch(ta, k, 0); w += (a.xy - 128. / 255.) * 1.2; float soil = texelFetch(tb, k, 0).g;
#endif
	float y = hgt(w) + d;
#ifndef SHADE
#if GEO == 1
	y += relief(g, distance(cam, vec3(w.x, y, w.y))) * (1. - soil);
#else
	y += relief(g, distance(cam, vec3(w.x, y, w.y)));
#endif
#endif
	return vec3(w.x, y, w.y);
}
void vertex() {
	vec2 o = MODEL_MATRIX[3].xz, g = VERTEX.xz; vec4 C = INSTANCE_CUSTOM; vec3 cam = CAMERA_POSITION_WORLD;
#if GEO == 1
	// 方块按坡切：高差小的那条对角线留着，沟边才平直
	int v = int(VERTEX.y + .5); ivec2 k = ivec2(round((o + g + 600.) * 2.)), e = ivec2(int(STEP * 2.)); ivec2 M = ivec2(2399); float a = texelFetch(td, min(k, M), 0).r, b = texelFetch(td, min(k + ivec2(e.x, 0), M), 0).r, c = texelFetch(td, min(k + ivec2(0, e.y), M), 0).r, d = texelFetch(td, min(k + e, M), 0).r; int i;
	if (abs(a - d) < abs(b - c)) i = v == 0 ? 0 : v == 1 ? 3 : v == 2 ? 2 : v == 3 ? 0 : v == 4 ? 1 : 3; else i = v == 0 ? 0 : v == 1 ? 1 : v == 2 ? 2 : v == 3 ? 1 : v == 4 ? 3 : 2; g += vec2(float(i & 1), float(i >> 1)) * STEP;
#endif
	// 边上挨着粗一档的格子：顶点落到人家的边线上，不留缝
	float s = 0.; bool alongz = false; if (g.x < .01) { s = C.x; alongz = true; } else if (g.x > TS - .01) { s = C.y; alongz = true; } if (s < .01) { if (g.y < .01) { s = C.z; alongz = false; } else if (g.y > TS - .01) { s = C.w; alongz = false; } }
	vec3 p; if (s > .01) {
		float t = alongz ? g.y : g.x, q = floor(t / s + 1e-3) * s, f = (t - q) / s; vec2 g0 = alongz ? vec2(g.x, q) : vec2(q, g.y), g1 = alongz ? vec2(g.x, min(q + s, TS)) : vec2(min(q + s, TS), g.y);
		if (s > 2.) { p = vec3(o.x + g.x, hgt(o + g), o.y + g.y); } else p = f < .01 ? node(o + g0, cam) : mix(node(o + g0, cam), node(o + g1, cam), f);
	} else p = node(o + g, cam);
	vP = p; vG = o + g; vD = p.y - hgt(p.xz); vec2 q = clamp((p.xz + 600.) / 3., 0., 399.999); ivec2 j = ivec2(q); vec2 f = q - vec2(j); vec2 n = mix(mix(texelFetch(ht, j, 0).gb, texelFetch(ht, j + ivec2(1, 0), 0).gb, f.x), mix(texelFetch(ht, j + ivec2(0, 1), 0).gb, texelFetch(ht, j + ivec2(1, 1), 0).gb, f.x), f.y); vN = vec3(n.x, sqrt(max(1. - dot(n, n), .01)), n.y); NORMAL = vN; VERTEX = p - MODEL_MATRIX[3].xyz;
#ifdef SHADE
	VERTEX.y -= .05;
#endif
}
#else
void vertex() { vP = VERTEX; vN = NORMAL; vG = VERTEX.xz; }
#endif

#ifndef SHADE
// 一层贴图：两个尺度叠起来打散重复，凑近了再叠一层更细的。FD 远近，FN 贴近，CH 底色越灰杂色压得越狠（不然草叶间的泥点会泛紫）
vec3 det3(int l, vec2 p, float s, vec2 w, float sat, vec2 PX, vec2 PY, float FD, float FN, float FB, float CH, float BL) {
	const mat2 R = mat2(vec2(.799, .602), vec2(-.602, .799)); vec3 a = textureGrad(lc, vec3(p / s + w, float(l)), PX / s, PY / s).rgb / mn[l]; float s2 = s * 3.7, bl = BL / s2; vec3 b = textureGrad(lc, vec3(R * p / s2 + w * .6 + .37, float(l)), R * PX * bl, R * PY * bl).rgb / mn[l], d = mix(b, a * .62 + b * .38, FD); // 大的一层只在眼前糊掉，不然是一米长的草叶；中距离的颗粒全靠它
	if (FN > .01) { float s3 = s / 4.3; vec3 e = textureGrad(lc, vec3(vec2(p.y, -p.x) / s3 + .19, float(l)), vec2(PX.y, -PX.x) / s3, vec2(PY.y, -PY.x) / s3).rgb / mn[l]; d *= mix(vec3(1.), .45 + .55 * clamp(e, .2, 2.2), FN); }
	else { vec3 e = textureLod(lc, vec3(R * p.yx / (s * 13.) + .61, float(l)), 5.2).rgb / mn[l]; d *= mix(1., clamp(1. + (dot(e, vec3(.333)) - 1.) * .65, .7, 1.4), FB); } // 远处看得出三米一格的重复，叠一层糊掉的大块明暗盖住
	return mix(vec3(dot(d, vec3(.333))), d, sat * CH);
}
vec2 nrm(int l, vec2 p, float s, vec2 w, vec2 PX, vec2 PY, float FN) {
	vec2 n = textureGrad(ln, vec3(p / s + w, float(l)), PX / s, PY / s).xy * 2. - 1.; if (FN > .01) { vec2 e = textureGrad(ln, vec3(vec2(p.y, -p.x) * 4.3 / s + .19, float(l)), vec2(PX.y, -PX.x) * 4.3 / s, vec2(PY.y, -PY.x) * 4.3 / s).xy * 2. - 1.; n += vec2(-e.y, e.x) * .7 * FN; } return n;
}
float lum(vec3 c) { return dot(c, vec3(.333)); }
#define DET(l, p, s, w, sat) det3(l, p, s, w, sat, PX, PY, FD, FN, FB, CH, BL)
#define NRM(l, p, s, w) nrm(l, p, s, w, PX, PY, FN)

void fragment() {
	vec2 p = vP.xz, gu = (p + 700.) / 1400.; vec3 cam = CAMERA_POSITION_WORLD, V = normalize(cam - vP); float dist = length(vP - cam); vec3 N = normalize(vN), Dn = vec3(0., 1., 0.); vec4 T = vec4(1., 0., 0., 0.);
#if GEO < 2
	if (det > .5) { vec2 u = (vG + 600.25) / 1200.; T = texture(tb, u); vec2 q = texture(ta, u).ba - 128. / 255.; q *= 2.; q *= step(.012, max(abs(q.x), abs(q.y))); Dn = vec3(q.x, sqrt(max(.02, 1. - dot(q, q))), q.y); N = normalize(vec3(N.xz / N.y + Dn.xz / Dn.y, 1.)).xzy; p -= Dn.xz * vD / (1. + Dn.y); /* 坑壁沟壁上纹理别拉长：按深浅顺着坡铺开，正好等于坡面的长度。不能用海拔算，朝向稍微一变就错开好几米 */ }
#endif
	vec2 PX = dFdx(p), PY = dFdy(p); vec3 qx = dFdx(vP), qy = dFdy(vP); if (max(dot(PX, PX), dot(PY, PY)) > 5. * max(dot(qx, qx), dot(qy, qy))) { PX = qx.xz; PY = qy.xz; }
	float nl = log2(max(pow(max(dot(PX, PX), dot(PY, PY)), .35) * pow(max(min(dot(PX, PX), dot(PY, PY)), 1e-9), .15), 1e-4) * float(textureSize(g_noise, 0).x)); // 杂点贴图该用第几级：远处不糊掉会闪、会看出格子
	#define NO(s) textureLod(g_noise, p / s, max(nl - log2(s), 0.))
	#define NR(s, c, n) textureLod(g_noise, mat2(vec2(c, n), vec2(-(n), c)) * p / s, max(nl - log2(s), 0.)) /* 转一个角度再取，几层叠起来看不出重复 */
    float edge = max(abs(p.x), abs(p.y)), inn = 1., river = 0.;
    vec4 g0 = vec4(0.), m = vec4(0., 0., 0., .5), L = vec4(0.), W = vec4(0.); vec3 mac = vec3(0.);
    if (edge > 458.) {
        float phase = smoothstep(458., 699., edge);
        inn = 1. - smoothstep(0., 1., phase + (NO(185.).g - .5) * phase * (1. - phase) * 1.8);
        vec4 farMap = texture(fc, (p + 6000.) / 12000.);
        mac = farMap.rgb * farMap.rgb; river = (1. - inn) * farMap.a;
    }
	if (inn > 0.) { g0 = texture(gc, gu); mac = mix(mac, g0.rgb * g0.rgb, inn); m = mix(m, texture(gm, gu), inn); L = texture(gl, gu) * inn; W = texture(tr, gu) * inn; }
	// 踩踏、弹坑、血、焦痕：贴图三四十厘米一格，用噪声把边打碎
	float nz = NO(2.1).g; W.r = clamp(W.r + (nz - .5) * .30 * smoothstep(.02, .3, W.r), 0., 1.);
	float wet = g0.a * inn;
#if GEO < 2
	if (T.g > .004) { wet = max(wet * (1. - T.g * .6), T.b); m.r *= 1. - smoothstep(.1, .5, T.g); m.g = max(m.g, T.g); m.b *= 1. - T.g; m.a = mix(m.a, .5, T.g); L.rb *= 1. - T.g; L.a *= 1. - T.g; mac = mix(mac, so * (.78 + .5 * textureLod(g_noise, p / 9.7, 0.).g), T.g * .9); }
#endif
	float dirt = clamp(m.g + W.r * .72 * (1. - snw * .4) + W.g, 0., 1.), cob = smoothstep(.35, .65, m.b), crop = m.r * (1. - W.r);
	float FD = 1. - smoothstep(120., 700., dist), FB = smoothstep(34., 130., dist) * .8, FN = 1. - smoothstep(9., 34., dist), fn = 1. - smoothstep(60., 320., dist); vec2 w = (textureLod(g_noise, p / 60., 4.5).rg - .5) * .8; float big = textureLod(g_noise, p / 210., 0.).g * .5 + textureLod(g_noise, p / 37., 0.).b * .5; mac = mix(vec3(lum(mac)), mac, 1.10) * GAL * (.80 + .40 * big);
	float CH, BL = mix(5., 1., smoothstep(18., 52., dist)); { float hi = max(mac.r, max(mac.g, mac.b)), lo = min(mac.r, min(mac.g, mac.b)); CH = smoothstep(.12, .42, (hi - lo) / max(hi, .001)); }
	int baseLayer = sand > .5 ? 6 : 0; vec3 dg = pow(max(DET(baseLayer, p, 3.1, w, mix(.5, .12, sand)), 0.), vec3(mix(1.55, 1.15, sand))), a = mac * mix(vec3(1.), clamp(dg, .2, 2.6), .85 * FD + .15); vec2 nb = FD > .01 ? NRM(baseLayer, p, 3.1, w) * .9 : vec2(0.); float ro = .93, hg = lum(dg);
	// 翻土、踩踏
	float dk = smoothstep(.25, .75, dirt + (hg - 1.) * -.25 + (big - .5) * .5); if (dk > .004) {
		vec3 dd = DET(1, p, 2.7, w * .5, .6), tm = mix(mac, vec3(.130, .094, .060) * (.7 + .6 * lum(mac) / .13 * .5), clamp(W.r * 1.1 - m.g, 0., 1.) * .8 * (1. - snw * .55)), straw = vec3(.235, .185, .092) * (.55 + .55 * hg) * (.8 + .4 * big); tm = mix(tm, so * (.72 + .5 * nz), W.g * .85);
		vec3 mud = mix(tm * dd, straw, .55 * W.r * smoothstep(.1, .4, m.r) * (1. - m.g) * smoothstep(.25, .62, textureLod(g_noise, p / 5.3, 0.).g + .12)); a = mix(a, mud, dk * .94); nb = mix(nb, NRM(1, p, 2.7, w * .5) * 1.1, dk); ro = mix(ro, .86, dk);
	}
	// 垄沟
    float rs = m.a * 2. - 1., ra = abs(rs), crest = 0., hollow = 0.;
    if (ra > .04) {
        vec2 f = furrow(p, rs);
        float fa = (1. - smoothstep(.7, 2.6, fwidth(f.x))) * ra * (1. - W.r * .7) * f.y;
        float s = sin(f.x);
        crest = smoothstep(-.5, .16, s) * smoothstep(.06, .36, fa);
        hollow = smoothstep(.12, -.78, s) * fa;
        a *= 1. - fa * (.13 - .18 * s);
        vec2 dir = rs > 0. ? vec2(-.1197, .9928) : vec2(.9928, .1197);
        nb -= dir * cos(f.x) * fa * .40;
    }
	if (L.r > .01) { float k = smoothstep(.2, .7, L.r + (lum(dg) - 1.) * .2); a = mix(a, mac * DET(3, p, 2.4, w, .75), k); nb = mix(nb, NRM(3, p, 2.4, w), k); }
	if (L.a > .01) { float k = smoothstep(.15, .75, L.a + (big - .5) * .6), sc = snw > .01 ? 4.2 : 3.0; vec3 ds = DET(6, p, sc, w, .5); a = mix(a, mac * mix(ds, vec3(1.), snw * .55), k); nb = mix(nb, NRM(6, p, sc, w) * mix(1.1, .55, snw), k); ro = mix(ro, mix(.9, .62, snw), k); }
	if (L.g > .01) { vec3 dr = det3(4, p, 5.2, w * .4, .55, PX, PY, FD * (1. - .85 * smoothstep(70., 260., dist)), FN, FB, CH, BL); /* 岩石花纹大，远了最容易看出一格一格 */ float k = smoothstep(.25, .62, L.g + (lum(dr) - 1.) * .35); a = mix(a, mac * dr, k); nb = mix(nb, NRM(4, p, 5.2, w * .4) * 1.5, k); ro = mix(ro, .82, k); dk *= 1. - k; }
	float lakeIce = snw > .9 ? L.b * (1. - T.g) : 0.;
	if (L.b > .01 && snw <= .9) { vec3 dp = DET(5, p, 2.2, w * .5, .7); float k = smoothstep(.2, .6, L.b + (lum(dp) - 1.) * .3); a = mix(a, mac * dp, k); nb = mix(nb, NRM(5, p, 2.2, w * .5) * 1.2, k); ro = mix(ro, .7, k); dk *= 1. - k; }
	if (cob > .01) { vec3 dc = DET(2, p, 2.6, vec2(0.), .7); a = mix(a, mac * dc * mix(.85, 1.1, big), cob); nb = mix(nb, NRM(2, p, 2.6, vec2(0.)) * 1.1, cob); ro = mix(ro, .66, cob); }
	float cg = smoothstep(.12, .5, crop); a *= mix(1., .76, cg * fn);
	// 车辙：离路中 .82 米的两道沟，里面颜色深，边上翻起一点
	float rut = 0.; if (inn > 0. && dist < 132.) { vec4 R = textureLod(gr, gu, 0.); if (R.r > .985 && R.a < .9) { vec3 track = wheel(p); float c = (1. - R.g) * 4., k = (1. - R.a) * (1. - smoothstep(58., 132., dist)) * (1. - T.g) * track.z, e = .35, s = (c - track.x) / track.y; rut = exp(-s * s) * k; vec2 dg2 = vec2(textureLod(gr, gu + vec2(e / 1400., 0.), 0.).g - textureLod(gr, gu - vec2(e / 1400., 0.), 0.).g, textureLod(gr, gu + vec2(0., e / 1400.), 0.).g - textureLod(gr, gu - vec2(0., e / 1400.), 0.).g); float l = length(dg2); if (l > 1e-4) nb += dg2 / l * s * exp(-s * s) * -.62 * k; a *= 1. - .17 * rut * (.6 + .8 * nz); } }
    // 陡岸投向两个立面。只在镜头近处取土层，原有的泥土、岩石和磨损底色不变。
    float slope = (1. - smoothstep(.55, .82, N.y)) * (1. - smoothstep(13., 38., dist));
    if (slope > .01) {
        vec3 ax = abs(N); float xw = ax.x * ax.x / max(.001, ax.x * ax.x + ax.z * ax.z);
        vec3 sx = textureGrad(lc, vec3(vP.zy / 2.7, 1.), qx.zy / 2.7, qy.zy / 2.7).rgb;
        vec3 sz = textureGrad(lc, vec3(vP.xy / 2.7, 1.), qx.xy / 2.7, qy.xy / 2.7).rgb;
        vec3 side = clamp(mix(sz, sx, xw) / mn[1], .20, 2.6);
        a = mix(a, mac * mix(vec3(lum(side)), side, .45), slope);
        nb *= 1. - slope * .75;
    }
    float bare = FN * max(max(max(dk, W.r), max(L.b, L.g)), cob) * (1. - lakeIce);
    a *= 1. + bare * clamp(.075 + .36 * (lum(a) / max(.025, lum(mac)) - 1.), -.24, .38);
    float upFace = N.y;
    N = normalize(N + vec3(nb.x, 0., nb.y) * (.78 + .16 * bare) * FD);
	// 血：先是湿的一滩，渗进土里成暗褐色。焦痕：黑，中间最重
	float bl = 0.; if (W.b > .02) { bl = smoothstep(.20, .62, W.b + (nz - .5) * .50 + (NO(.47).r - .5) * .45 + (hg - 1.) * .12) * (.72 + .28 * smoothstep(.45, .9, W.b)); a = mix(a, vec3(.050, .0052, .0030) * (.45 + .55 * hg), bl * .82); ro = mix(ro, .66, bl); } float sc = smoothstep(.12, .75, W.a + (nz - .5) * .35 * step(.02, W.a)); a = mix(a, vec3(.022, .019, .016) * (.5 + .6 * hg), sc * (.66 + .16 * nz)); ro = mix(ro, .97, sc);
	// 刚落的雪：压在朝上的面上，踩过、挖过的地方露出来
	float ice = snw > .01 ? 1. : 0.; if (g_snow > .01) { float k = smoothstep(1.02 - g_snow, 1.30 - g_snow, big * .5 + nz * .2 + NR(19.7, .80, .60).r * .25 + NR(47.3, .93, -.37).g * .25 + .07) * smoothstep(.55, .85, N.y) * (1. - max(W.r * .85, max(bl, sc))) * (1. - .7 * rut) * (1. - lakeIce * .89) * (1. - smoothstep(.08, .42, T.g)); a = mix(a, vec3(.66, .69, .75) * GAL * (.86 + .2 * hg), k * .93); ro = mix(ro, .62, k); wet *= 1. - k; ice = max(ice, k); }
    // 冰面上的细裂纹只在近景可辨；翻开的弹坑露出湿土，不在壁上结成白斑。
    if (lakeIce > .01) {
        float split = 0.;
        if (dist < 84.) {
            vec2 seam = abs(fract(vec2(dot(p, vec2(.14, -.07)), dot(p, vec2(.055, .19))) +
                NO(33.).rg * .38 + NO(6.1).gb * .047) - .5);
            float width = max(.004, .062 * (length(PX) + length(PY)));
            split = (1. - smoothstep(.001, width + .004, min(seam.x, seam.y))) * .004 / width;
            split *= (1. - smoothstep(28., 84., dist)) * smoothstep(.28, .57, big);
        }
        a = mix(a, vec3(.59, .66, .71), lakeIce * split * .70);
        ro = mix(ro, .33 + .15 * big, lakeIce);
        N = normalize(mix(N, vec3(0., 1., 0.), lakeIce * .78));
    }
    // 下雨时先湿土，水再积到沟底。干路、沙地和刚挖的弹坑不凭踩踏或车辙生水。
    float pud = 0.;
    float rain = smoothstep(.035, .58, g_wet) * FD * (1. - ice);
    if (rain > .01) {
        float basin = NO(23.).r * .60 + NR(8.3, .80, .60).g * .40 + wet * .09 + rut * .16 + hollow * .16;
        float held = rain * (1. - crest) * smoothstep(.91, .993, upFace);
        a *= 1. - .23 * smoothstep(.41, .62, basin) * held;
        pud = smoothstep(.55, .78, basin) * held * mix(.56, .92, dk * (1. - cob));
    }
    if (g0.a > .6 && wet > .6) pud = max(pud, smoothstep(.63, .90, wet) * .66 * (1. - ice) * smoothstep(.89, .96, upFace));
    vec2 rp = vec2(0.);
    if (pud > .004) {
        float fine = 1. - smoothstep(14., 95., dist);
        rp = (textureLod(g_noise, p / 4.9 + g_time * vec2(.026, .011), max(0., nl - 2.29)).rg +
              textureLod(g_noise, p / 2.9 - g_time * vec2(.019, .032), max(0., nl - 1.54)).gb - 1.) * .105 * fine;
        a *= 1. - .44 * pud;
    }
	if (g_wet > .05 && pud > .02 && dist < 40.) { // 雨点砸出来的圈
		for (int i = 0; i < 2; i++) { vec2 q = p * 5.5 + float(i) * vec2(3.7, 9.1), c = floor(q), f = fract(q) - .5; float r = fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453), t = fract(g_time * 1.3 + r * 7.), d = length(f - (fract(r * vec2(17.3, 41.7)) - .5) * .4); rp += f / max(d, .01) * sin(clamp((d - t * .45) * 60., -3.14, 3.14)) * (1. - t) * .22 * g_wet * (1. - smoothstep(20., 40., dist)); }
	}
	N = normalize(mix(N, vec3(rp.x, 1., rp.y), pud * .78)); float dw = min(max(wet, g_wet * .75), .8) * (1. - ice); a *= 1. - .28 * dw - .12 * dk * (1. - snw); ro = mix(ro, ro * .75, g_wet * (1. - ice) * .8);
    float graze = pow(1. - clamp(V.y, 0., 1.), 3.);
    ro = mix(ro, mix(.49, .29, graze), pud);
    if (river > .01) {
        a = mix(a, vec3(.052, .107, .14) * (.83 + .27 * big), river);
        ro = mix(ro, .55, river);
    }
	cs = g_cloud(p); AO = (1. - .35 * cg * fn - .18 * L.r * FD - .25 * W.g) * T.r; AO_LIGHT_AFFECT = 0.; FOG = g_haze(vP, cam, a); ALBEDO = a; ROUGHNESS = ro; METALLIC = 0.; SPECULAR = mix(.5, .14 + .21 * graze, pud); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.)).xyz);
}

void light() {
	float nl = max(dot(NORMAL, LIGHT), 0.); vec3 H = normalize(LIGHT + VIEW); float nh = max(dot(NORMAL, H), 0.), vh = max(dot(VIEW, H), 0.), nv = max(dot(NORMAL, VIEW), .02), a = ROUGHNESS * ROUGHNESS, a2 = a * a, q = nh * nh * (a2 - 1.) + 1., D = a2 / (PI * q * q), k = (ROUGHNESS + 1.) * (ROUGHNESS + 1.) / 8., G = 1. / ((nl * (1. - k) + k) * (nv * (1. - k) + k)), F = .04 + .96 * pow(1. - vh, 5.);
	vec3 l = LIGHT_COLOR * nl * ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cs : 1.); DIFFUSE_LIGHT += l / PI; SPECULAR_LIGHT += l * min(D * G * .25, 24.) * F * SPECULAR_AMOUNT;
}
#endif
