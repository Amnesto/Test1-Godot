// 烘整张地面：把路、林、沼、田这些矢量层变成底色、庄稼、泥土、石头各占几成。算法照抄网页版 terra.js 的 bake。
// FAR 是地图外面 ±6000 米的远景颜色
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0) uniform sampler2D uA; // 离水、林、院子多远（米，里面是负的），灌木多密
layout(set = 0, binding = 1) uniform sampler2D uB; // 沼泽、石坡、冰、水田
layout(set = 0, binding = 2) uniform sampler2D uC; // 炮火翻过的地
layout(set = 0, binding = 3) uniform sampler2D uL; // 路边、路中、墙沟、石板路
layout(set = 0, binding = 4, std430) restrict readonly buffer K { vec4 g1, g2, cd, cs, cr, ck, cl, cb, uSea, uWt, uSo, m0, m1, uNf0, uNf1; vec4 uCr[8]; vec4 uCk[8]; };
layout(set = 0, binding = 5, rgba8) uniform restrict writeonly image2D oC; // 底色开方，a 积水
#ifndef FAR
layout(set = 0, binding = 6, rgba8) uniform restrict writeonly image2D oM; // 庄稼高 /1.8、泥土、石板、垄
layout(set = 0, binding = 7, rgba8) uniform restrict writeonly image2D oL; // 落叶、岩、岸、特别的一层
#endif
#define uDn m0.x
#define uSn m0.y
#define uFs m0.z
#define uDen m0.w
#define uGh m1.x
#define uFw m1.y
#define uPd m1.z
#define uCw m1.w
#define uSd int(uSo.w)
#define uNc int(uWt.w)
#define HASCH (uSea.w > .5)
uint uh(uint c, uint k) { uint h = c * 374761393u + k * 668265263u; h = (h ^ (h >> 13u)) * 1274126177u; return h ^ (h >> 16u); }
float uf(uint c, uint k) { return float(uh(c, k) & 0xffffu) / 65536.; }
float hs(ivec2 p, int s) { uint h = uint(p.x) * 374761393u + uint(p.y) * 668265263u + uint(s) * 144269u; h = (h ^ (h >> 13u)) * 1274126177u; h = (h ^ (h >> 16u)) * 2246822519u; return float((h ^ (h >> 15u)) & 0xffffffu) / 16777216.; }
float ns(vec2 p, int s) { ivec2 i = ivec2(floor(p)); vec2 f = p - vec2(i), u = f * f * (3. - 2. * f); return mix(mix(hs(i, s), hs(i + ivec2(1, 0), s), u.x), mix(hs(i + ivec2(0, 1), s), hs(i + ivec2(1, 1), s), u.x), u.y); }
float fb(vec2 p, int o, int s) { float a = .5, t = 0., q = 0.; for (int k = 0; k < o; k++) { t += a * ns(p, s + k * 17); q += a; a *= .5; p = vec2(p.x * 2.03 + 11.7, p.y * 2.03 + 5.3); } return t / q; }
vec2 fuv(vec2 p) { return vec2(p.x * .9928 + p.y * .1197 + 9. * sin(p.y / 210.), -p.x * .1197 + p.y * .9928 + 10. * sin(p.x / 260. + 1.)); }
// 田块切分，和 land.js 的 fcell 一致：x 到田边距离 y 选庄稼 z 随机 w 垄的方向
vec4 fcell(vec2 q, uint sd, float fs) {
	vec2 a = vec2(-6800.), b = vec2(6800.); uint c = 1u + sd; float d = 1e9;
	for (int i = 0; i < 18; i++) {
		vec2 w = b - a; float r = uf(c, 1u), l = (r < .33 ? 84. : r < .66 ? 120. : 170.) * fs; if (max(w.x, w.y) < l * 1.5 || w.x * w.y < l * l * .9) break; float f = .36 + .28 * uf(c, 3u);
		if (w.x * (.75 + .55 * uf(c, 2u)) > w.y) { float m = a.x + w.x * f; d = min(d, abs(q.x - m)); if (q.x < m) { b.x = m; c = c * 2u; } else { a.x = m; c = c * 2u + 1u; } }
		else { float m = a.y + w.y * f; d = min(d, abs(q.y - m)); if (q.y < m) { b.y = m; c = c * 2u; } else { a.y = m; c = c * 2u + 1u; } }
	}
	vec2 w = b - a; return vec4(d, uf(c, 5u), uf(c, 6u), w.x > w.y ? 1. : -1.);
}

void main() {
	ivec2 px = ivec2(gl_GlobalInvocationID.xy), sz = imageSize(oC); if (px.x >= sz.x || px.y >= sz.y) return; vec2 vU = (vec2(px) + .5) / vec2(sz); int S = uSd;
#ifdef FAR
	vec2 p = vU * 12000. - 6000.; float wa = 40., wd = (fb(p / 330. + vec2(float(uSd), 0.), 3, uSd + 50) - (1. - uFw * .86)) * -90., yd = 40., bu = 0., bg = 40., rk = 0.; vec4 L = vec4(0.);
#else
	vec2 p = (vU - .5) * (float(textureSize(uA, 0).x) * 4.); vec4 a = textureLod(uA, vU, 0.), b = textureLod(uB, vU, 0.), L = textureLod(uL, vU, 0.); float wa = a.x, wd = a.y, yd = a.z, bu = a.w, bg = b.x, rk = b.y;
#endif
	float n1 = fb(p / 61., 4, S + 3), n2 = fb(p / 9., 3, S + 5), n3 = ns(p / 2.3, S + 9), nb = fb(p / 240., 3, S + 7); wd += (n2 - .5) * 7.; wa += (n2 - .5) * 2.2;
	vec3 gr = mix(g1.rgb, g2.rgb, smoothstep(.30, .70, nb * .55 + n1 * .45)); gr = mix(gr, cd.rgb, smoothstep(1. - uDn * .9, 1.25 - uDn * .5, n1 * .5 + n2 * .5 + (nb - .5) * .4) * .75); gr = mix(gr, mix(g1.rgb, g2.rgb, .2) * vec3(.78, 1.02, .72), smoothstep(16., 2., wa) * .6 * (1. - uSn));
	vec3 c = gr; float h = uGh * (.6 + .8 * ns(p / 33., S)), dt = 0., row = 0., lf = 0., ro = 0., sh = 0., sp = 0., wet = 0., cob = 0.;
	// 庄稼
	vec2 q = fuv(p); vec4 f = fcell(q, uint(S), uFs); vec2 e0 = (p - uNf0.xy) / uNf0.zw, e1 = (p - uNf1.xy) / uNf1.zw; bool off = dot(e0, e0) < 1. || dot(e1, e1) < 1.;
	float rd = (1. - L.r) * 8.; bool fl = f.y < uDen && !off; vec4 cp = uCr[0]; float ck_ = 0.; if (fl) { int i = min(uNc - 1, int(f.y / uDen * float(uNc))); cp = uCr[i]; ck_ = uCk[i].x; }
	float mg = smoothstep(1.2, 2.2, f.x + (n3 - .5) * .9);
	if (fl) { vec3 cc = cp.rgb * (.84 + .32 * f.z) * (.86 + .28 * n1); cc = mix(cc, mix(cc, gr, .55), smoothstep(.62, .80, n2) * .5); c = mix(gr * vec3(.88, .98, .8), cc, mg); h = mix(uGh * 1.3, cp.w, mg); row = ck_ * mg * f.w * smoothstep(1.7, 7.5, f.x + (n2 - .5) * 3.); dt = ck_ > .9 ? .95 * mg : cp.w < .05 ? .9 * mg : ck_ > .3 ? .38 * mg : 0.; }
#ifdef FAR
	else if (f.x < 2.6) c *= .72;
	if (f.x < 3.5 && !off && uDen > .3) c *= .74;
#endif
	// 灌木、树林
	float bk = smoothstep(.25, .8, bu + (n2 - .5) * .35); c = mix(c, mix(gr, cl.rgb, .45) * .82, bk * .75 * (1. - uSn * .7)); h = mix(h, uGh * 1.25, bk); row *= 1. - bk; dt *= 1. - bk;
	float wo = smoothstep(2.5, -2.5, wd); c = mix(c, mix(cl.rgb, gr * .5, smoothstep(.62, .80, n2) * .55), wo); lf = wo * (1. - .5 * smoothstep(.62, .80, n2)); h = mix(h, .05, wo); row *= 1. - wo; dt *= 1. - wo; c *= 1. - .28 * smoothstep(7., 0., wd) * (1. - wo) * (1. - uSn);
#ifdef FAR
	c = mix(c, cl.rgb * .5 + g1.rgb * .16, wo * .75);
#endif
	// 石坡
	ro = smoothstep(.30, .85, rk + (n2 - .5) * .5); c = mix(c, ck.rgb * (.75 + .5 * n1), ro); h *= 1. - ro; row *= 1. - ro; dt *= 1. - ro; lf *= 1. - ro; sp = smoothstep(.12, .40, rk) * (1. - ro) * .7;
#ifndef FAR
	// 沼泽、水田
	float pq = b.w + (n3 - .5) * 1.4;
	if (pq < 0.) {
		vec2 k = q / vec2(31., 19.); float od = mod(floor(k.y), 2.) * .37; k.x += od; vec2 e = (.5 - abs(fract(k) - .5)) * vec2(31., 19.); float bd = min(e.x, e.y) + (n3 - .5) * .3, w = smoothstep(.55, 1.1, min(bd, -pq * .5)), id = hs(ivec2(floor(k)), S + 40);
        // 盐田没有稻苗，田水下保留浑浊的泥底。田埂的湿度到边缘平滑降为零。
        float stalk = g1.w < .5 && uPd < .5 ? step(.32, id) : 0.;
        vec3 bed = mix(uWt.rgb * .59, vec3(.092, .079, .052), .52) * (.72 + .48 * n2);
        if (g1.w > .5) bed += vec3(.046, .044, .042) * (.42 + n2);
        vec3 rc = uPd > .5 && uPd < 1.5 ? vec3(.26, .30, .33) : mix(bed, vec3(.075, .105, .034), stalk * .42);
        c = mix(gr * .92, rc, w); wet = w * (uPd > .5 && uPd < 1.5 ? .55 : .95);
        h = mix(uGh * 1.2, stalk * .34, w); dt = w * .45; row = w * .34 * stalk; sh = 0.;
	} else {
		float m = smoothstep(4., -5., bg + (n2 - .5) * 9.);
		if (uPd > 1.5) { c = mix(c, cs.rgb * .62 * (.8 + .4 * n2), m); dt = mix(dt, 1., m); row *= 1. - m * .4; wet = m * (.45 + .55 * smoothstep(.52, .66, n2)); h *= 1. - m; }
        else {
            float thicket = smoothstep(.40, .57, n1 + (n3 - .5) * .25);
            float pl = smoothstep(.51, .64, n2 * .55 + n1 * .30 + n3 * .15);
            vec3 sedge = mix(vec3(.088, .072, .033), gr * vec3(.74, .80, .51), thicket);
            c = mix(c, mix(sedge, uWt.rgb * .54, pl) * (.84 + .28 * n2), m);
            wet = m * mix(.38, .91, pl); h = mix(h, mix(.23 + .22 * n3, 1.68, thicket) * (1. - pl), m);
            dt = mix(dt, .45 * pl, m); row *= 1. - m;
        }
	}
	// 院子、村里踩实的土
	float yw = smoothstep(6.5, 1., yd + (n2 - .5) * 7.); c = mix(c, mix(cr.rgb, cs.rgb, .45) * (.82 + .36 * n2), yw * .92); dt = mix(dt, 1., yw); h *= 1. - yw; row *= 1. - yw; lf *= 1. - yw;
	// 墙、沟、工事旁的翻土
	float wk = smoothstep(.45, .95, min(1., L.b / .75) + (n2 - .5) * .35); c = mix(c, cs.rgb * (.8 + .4 * n2), wk * .8); dt = max(dt, wk * .9); h *= 1. - wk; row *= 1. - wk;
	// 路：两道车辙，当中留点草
	float ce = (1. - L.g) * 4., r_ = smoothstep(1.1, -.5, rd + (n3 - .5) * 1.1 + (n2 - .5) * 1.3), md = smoothstep(.45, .0, ce) * (1. - L.a) * smoothstep(.40, .62, n2);
	vec3 rc = cr.rgb * (.84 + .32 * n2); rc = mix(rc, gr * .9, md * .6); if (L.a > .01) rc = mix(rc, ck.rgb * .92, smoothstep(.4, .8, L.a)); c = mix(c, rc, r_); dt = mix(dt, 1. - md * .6, r_); h = mix(h, md * .10, r_); row *= 1. - r_; lf *= 1. - r_; ro *= 1. - r_; sp *= 1. - r_; cob = r_ * smoothstep(.35, .75, L.a); wet *= 1. - r_; // 车辙留到地面片元里画，远景不烘进两条黑线。
	h = mix(h, uGh * .9, smoothstep(4., 1., rd) * (1. - r_) * step(.4, h));
	// 炮火翻过的地
	if (HASCH) { float cu = smoothstep(.10, .75, textureLod(uC, vU, 0.).r * 1.12 + (n2 - .5) * .55 + (n3 - .5) * .25); c = mix(c, mix(uSo.rgb * (.62 + .6 * n2), gr * .7, smoothstep(.55, .78, n1) * .35), cu * .94); dt = mix(dt, 1., cu); h *= 1. - smoothstep(.12, .5, cu); row *= 1. - cu; lf *= 1. - cu * .8; ro *= 1. - cu * .5; cob *= 1. - cu * .6; wet = max(wet, cu * smoothstep(.60, .80, n2 * .6 + n1 * .4) * uCw); }
	// 岸
	float bw = smoothstep(1.9, .1, wa + (n3 - .5) * 1.2) * step(uSn, .9); c = mix(c, cb.rgb * (.8 + .4 * n2), bw); sh = bw; h = mix(h, 0., bw); h = mix(h, 1.68 * step(.55, n1), smoothstep(5.5, 3., wa) * smoothstep(1.2, 2.4, wa) * (1. - uSn) * step(uDn, .55) * (1. - r_) * (1. - yw)); dt *= 1. - bw; row *= 1. - bw; lf *= 1. - bw; wet = mix(wet, .6, smoothstep(.9, -.2, wa));
    float verge = max(smoothstep(5., .4, rd) * (1. - r_), smoothstep(6., 1.5, wa) * (1. - bw)) * (1. - wo);
    c = mix(c, mix(cd.rgb, cr.rgb, .29) * (.71 + n2 * .42), verge * .46);
    float ditch = smoothstep(.765, .955, L.b);
    c = mix(c, vec3(.050, .045, .026) * (.77 + .4 * n2), ditch); wet = max(wet, ditch * .84);
	// 冰面
    float lake = smoothstep(.32, .64, b.z);
    if (lake > 0.) {
        vec3 ice = mix(vec3(.100, .148, .180), vec3(.235, .30, .355), smoothstep(.27, .7, n1 * .53 + n2 * .47));
        c = mix(c, ice, lake); h *= 1. - lake; wet *= 1. - lake; dt *= 1. - lake;
        row *= 1. - lake; lf *= 1. - lake; ro *= 1. - lake;
        if (uSn > .9) sh = lake; // 常年积雪的地图没有沙岸，岸边通道可记录冰面
    }
#endif
	// 雪
	float sn = 0.; if (uSn > .01) {
		float k = uSn > .9 ? 1. : smoothstep(1.02 - uSn, 1.16 - uSn, nb * .5 + n1 * .5 + (n2 - .5) * .25); k *= 1. - .75 * max(dt * step(.5, 1. - uSn), 0.); k *= 1. - .62 * wo;
#ifndef FAR
        k *= 1. - lake * (.96 - .24 * smoothstep(.53, .75, n1 + (n2 - .5) * .36));
#endif
        sn = k; vec3 sc = vec3(.66, .69, .75) * (.9 + .2 * n1);
		float bare = smoothstep(.56, .70, n2 * .45 + n3 * .25 + nb * .3) * (uSn > .9 ? .55 : .6); if (uSn > .9) bare = max(bare, max(smoothstep(2.6, .8, f.x + (n3 - .5) * 1.6) * .5, bk * .55)); c = mix(c, sc, k * (1. - bare) * .92);
	}
#ifndef FAR
	if (uSn > .9) c = mix(c, vec3(.36, .33, .31) * (.8 + .4 * n2), max(r_ * .62, yw * .45) * smoothstep(.25, .6, n2 + .12)); sp = max(sp, sn) * (1. - lake);
	imageStore(oM, px, vec4(clamp(h / 1.8, 0., 1.), clamp(dt, 0., 1.), cob, .5 + .5 * clamp(row, -1., 1.))); imageStore(oL, px, vec4(clamp(lf, 0., 1.), clamp(ro, 0., 1.), clamp(sh, 0., 1.), clamp(sp, 0., 1.)));
#else
	float sea = dot(p, uSea.xy) - uSea.z; if (sea > 0.) c = vec3(.10, .16, .20); c *= .92 + .16 * n2;
#endif
	imageStore(oC, px, vec4(sqrt(clamp(c, 0., 1.)), clamp(wet, 0., 1.)));
}
