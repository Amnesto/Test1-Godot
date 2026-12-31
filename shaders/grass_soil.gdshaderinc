// GLSL 450，由 Soil.cs 编译。地里长什么：底色、庄稼高矮、哪里是土、垄的方向、是什么庄稼。公式和地形烘焙相同（网页版 terra.js），这样草和脚下的地颜色对得上
#ifdef VERT
// 路、墙、沟画成带子
layout(location = 0) in vec2 pos; layout(location = 1) in vec4 dat; layout(location = 0) out vec4 v; void main() { v = dat; gl_Position = vec4(pos, 0.0, 1.0); }
#endif
#ifdef FRAG
layout(location = 0) in vec4 v; layout(location = 0) out vec4 o;
void main() { float d = abs(v.x); if (v.w > 1.5) { o = vec4(1.0); return; } bool k = v.w > 0.0; o = vec4(k ? 0.0 : clamp(1.0 - (d - v.y) / 8.0, 0.0, 1.0), k ? 0.0 : clamp(1.0 - d / 4.0, 0.0, 1.0), k ? clamp(1.0 - d / 8.0, 0.0, 1.0) * v.w : 0.0, !k && v.z > 0.5 ? clamp(1.0 - (d - v.y) / 3.0, 0.0, 1.0) : 0.0); }
#endif
#ifdef COMPUTE
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0) uniform sampler2D uA; /* 离水 离林 离院 灌木 */ layout(set = 0, binding = 1) uniform sampler2D uB; /* 沼泽 石坡 冰 水田 */ layout(set = 0, binding = 2) uniform sampler2D uC; /* 翻土 */ layout(set = 0, binding = 3) uniform sampler2D uL;
layout(set = 0, binding = 4, rgba8) uniform writeonly image2D oC; layout(set = 0, binding = 5, rgba8) uniform writeonly image2D oM; layout(set = 0, binding = 6, r8) uniform writeonly image2D oT;
layout(set = 0, binding = 7, std140) uniform P { vec4 g1 /* w 盐田 */, g2, cd /* w 枯 */, cs /* w 雪 */, cr /* w 林子多少 */, ck /* w 水田种类 */, cl /* w 积水 */, cb, uSo, uWt, uNf[2], uCr[8], uCk[8] /* 垄深 种类 */, a /* 种子 田块大小 耕地比例 草高 */, b /* 几种庄稼 有没有翻土 */; };
uint uh(uint c, uint k) { uint h = c * 374761393u + k * 668265263u; h = (h ^ (h >> 13u)) * 1274126177u; return h ^ (h >> 16u); }
float uf(uint c, uint k) { return float(uh(c, k) & 0xffffu) / 65536.0; }
float hs(ivec2 p, int s) { uint h = uint(p.x) * 374761393u + uint(p.y) * 668265263u + uint(s) * 144269u; h = (h ^ (h >> 13u)) * 1274126177u; h = (h ^ (h >> 16u)) * 2246822519u; return float((h ^ (h >> 15u)) & 0xffffffu) / 16777216.0; }
float ns(vec2 p, int s) { ivec2 i = ivec2(floor(p)); vec2 f = p - vec2(i), u = f * f * (3.0 - 2.0 * f); return mix(mix(hs(i, s), hs(i + ivec2(1, 0), s), u.x), mix(hs(i + ivec2(0, 1), s), hs(i + ivec2(1, 1), s), u.x), u.y); }
float fb(vec2 p, int o, int s) { float a = 0.5, t = 0.0, q = 0.0; for (int k = 0; k < o; k++) { t += a * ns(p, s + k * 17); q += a; a *= 0.5; p = vec2(p.x * 2.03 + 11.7, p.y * 2.03 + 5.3); } return t / q; }
float ss(float e0, float e1, float x) { float t = clamp((x - e0) / (e1 - e0), 0.0, 1.0); return t * t * (3.0 - 2.0 * t); }
vec2 fuv(vec2 p) { return vec2(p.x * 0.9928 + p.y * 0.1197 + 9.0 * sin(p.y / 210.0), -p.x * 0.1197 + p.y * 0.9928 + 10.0 * sin(p.x / 260.0 + 1.0)); }
// 田块切分：x 到田边距离 y 选庄稼 z 随机 w 垄的方向
vec4 fcell(vec2 q, uint sd, float fs) {
	vec2 a = vec2(-6800.0), b = vec2(6800.0); uint c = 1u + sd; float d = 1e9;
	for (int i = 0; i < 18; i++) { vec2 w = b - a; float r = uf(c, 1u), l = (r < 0.33 ? 84.0 : r < 0.66 ? 120.0 : 170.0) * fs; if (max(w.x, w.y) < l * 1.5 || w.x * w.y < l * l * 0.9) break; float f = 0.36 + 0.28 * uf(c, 3u);
		if (w.x * (0.75 + 0.55 * uf(c, 2u)) > w.y) { float m = a.x + w.x * f; d = min(d, abs(q.x - m)); if (q.x < m) { b.x = m; c = c * 2u; } else { a.x = m; c = c * 2u + 1u; } } else { float m = a.y + w.y * f; d = min(d, abs(q.y - m)); if (q.y < m) { b.y = m; c = c * 2u; } else { a.y = m; c = c * 2u + 1u; } } }
	vec2 w = b - a; return vec4(d, uf(c, 5u), uf(c, 6u), w.x > w.y ? 1.0 : -1.0);
}
void main() {
	ivec2 px = ivec2(gl_GlobalInvocationID.xy); vec2 vU = (vec2(px) + 0.5) / vec2(imageSize(oC)), p = (vU - .5) * (float(textureSize(uA, 0).x) * 4.); vec4 A = textureLod(uA, vU, 0.0), B = textureLod(uB, vU, 0.0), L = textureLod(uL, vU, 0.0); float wa = A.x, wd = A.y, yd = A.z, bu = A.w, bg = B.x, rk = B.y;
	int S = int(a.x); float uGh = a.w, uSn = cs.w, uDn = cd.w, uPd = ck.w, n1 = fb(p / 61.0, 4, S + 3), n2 = fb(p / 9.0, 3, S + 5), n3 = ns(p / 2.3, S + 9), nb = fb(p / 240.0, 3, S + 7); wd += (n2 - 0.5) * 7.0; wa += (n2 - 0.5) * 2.2;
	vec3 gr = mix(g1.rgb, g2.rgb, ss(0.30, 0.70, nb * 0.55 + n1 * 0.45)); gr = mix(gr, cd.rgb, ss(1.0 - uDn * 0.9, 1.25 - uDn * 0.5, n1 * 0.5 + n2 * 0.5 + (nb - 0.5) * 0.4) * 0.75); gr = mix(gr, mix(g1.rgb, g2.rgb, 0.2) * vec3(0.78, 1.02, 0.72), (1.0 - ss(2.0, 16.0, wa)) * 0.6 * (1.0 - uSn));
	vec3 c = gr; float h = uGh * (0.6 + 0.8 * ns(p / 33.0, S)), dt = 0.0, row = 0.0, cob = 0.0, tp = 0.0;
	// 庄稼
	vec2 q = fuv(p); vec4 f = fcell(q, uint(S), a.y); bool off = false; for (int i = 0; i < 2; i++) { vec2 e = (p - uNf[i].xy) / uNf[i].zw; if (dot(e, e) < 1.0) off = true; }
	float rd = (1.0 - L.r) * 8.0; bool fl = f.y < a.z && !off; vec4 cp = uCr[0]; vec2 kk = vec2(0.0); int nc = int(b.x); if (fl) { int i = min(nc - 1, int(f.y / a.z * float(nc))); cp = uCr[i]; kk = uCk[i].xy; }
	float mg = ss(0.7, 2.8, f.x + (n3 - 0.5) * 0.9); if (fl) { vec3 cc = cp.rgb * (0.84 + 0.32 * f.z) * (0.86 + 0.28 * n1); cc = mix(cc, mix(cc, gr, 0.55), ss(0.62, 0.80, n2) * 0.5); c = mix(mix(gr, cd.rgb, 0.28 + uDn * 0.27), cc, mg); h = mix(uGh * 1.3, cp.w, mg); row = kk.x * mg * f.w; dt = kk.x > 0.9 ? 0.95 * mg : cp.w < 0.05 ? 0.9 * mg : kk.x > 0.3 ? 0.38 * mg : 0.0; if (mg > 0.5) tp = kk.y;
		if (tp == 14.0) { h = mix(h, 1.20, mg); c = mix(c, vec3(.115,.163,.046), mg * .78); } }
	// 灌木、树林
	float bk = ss(0.25, 0.8, bu + (n2 - 0.5) * 0.35); c = mix(c, mix(gr, cl.rgb, 0.45) * 0.82, bk * 0.75 * (1.0 - uSn * 0.7)); h = mix(h, uGh * 1.25, bk); row *= 1.0 - bk; dt *= 1.0 - bk; if (bk > 0.4) tp = 0.0;
	float wo = 1.0 - ss(-2.5, 2.5, wd); float fern = ss(.43,.77,.58*n3 + .42*n2);
	vec3 litter = mix(cl.rgb, cd.rgb, .36*n3) * (.78 + .53*n2);
	c = mix(c, mix(litter, gr * .90, fern), wo); h = mix(h, .025 + .31 * fern, wo); row *= 1.0 - wo; dt *= 1.0 - wo; c *= 1.0 - 0.28 * (1.0 - ss(0.0, 7.0, wd)) * (1.0 - wo) * (1.0 - uSn); if (wo > 0.4) tp = 0.0;
	// 石坡
	float ro = ss(0.30, 0.85, rk + (n2 - 0.5) * 0.5); c = mix(c, ck.rgb * (0.75 + 0.5 * n1), ro); h *= 1.0 - ro; row *= 1.0 - ro; dt = max(dt * (1.0 - ro), ro * 0.8);
	// 沼泽、水田
	bool frozen = false;
	float pq = B.w + (n3 - 0.5) * 1.4;
	if (pq < 0.0) { vec2 k = q / vec2(31.0, 19.0); float od = mod(floor(k.y), 2.0) * 0.37; k.x += od; vec2 e = (0.5 - abs(fract(k) - 0.5)) * vec2(31.0, 19.0); float bd = min(e.x, e.y) + (n3 - 0.5) * 0.3, w = ss(0.55, 1.1, min(bd, -pq * 0.5)); float id = hs(ivec2(floor(k)), S + 40), on = step(0.32, id) * (1.0 - g1.w); vec3 rc = uPd > 0.5 && uPd < 1.5 ? vec3(0.42, 0.42, 0.43) : mix(uWt.rgb * 0.8, vec3(0.10, 0.165, 0.036), on * 0.85); c = mix(gr * 0.95, rc, w); h = mix(uGh * 1.2, on * (uPd > 0.5 ? 0.0 : 0.42), w); dt = w * 0.4 * (1.0 - on); row = w * 0.6 * on; tp = w > 0.5 && on > 0.5 ? 12.0 : 0.0; if (w > 0.5 && on < 0.5) h = 0.0; frozen = w > .32 && (uPd > .5 || g1.w > .5); }
	else { float m = 1.0 - ss(-5.0, 4.0, bg + (n2 - 0.5) * 9.0); if (uPd > 1.5) { c = mix(c, cs.rgb * 0.62 * (0.8 + 0.4 * n2), m); dt = mix(dt, 1.0, m); row *= 1.0 - m * 0.4; h *= 1.0 - m; } else { float pl = ss(.58, .69, n2 * .4 + n1 * .3 + n3 * .3); c = mix(c, mix(mix(gr * vec3(.82,.78,.55), cd.rgb, n3*.66), uWt.rgb * 0.62, pl), m); h = mix(h, mix(mix(.20 + .24*n3, 1.68, ss(.46,.61,n1*.6 + .4*n3)), 0.0, pl), m); dt = mix(dt, 0.45 * pl, m); row *= 1.0 - m; if (m > 0.4) tp = h > 0.8 ? 100.0 : 0.0; } }
	// 院子、工事旁的翻土、路
	float yw = 1.0 - ss(1.0, 6.5, yd + (n2 - 0.5) * 7.0); c = mix(c, mix(cr.rgb, cs.rgb, 0.45) * (0.82 + 0.36 * n2), yw * 0.92); dt = mix(dt, 1.0, yw); h *= 1.0 - yw; row *= 1.0 - yw;
	if (uSn > .1 && yd > .15 && yw > .24 && n3 > .48) { h = max(h,.17+.14*n2); dt *= .35; tp = 0.; }
	float wk = ss(0.45, 0.95, L.b + (n2 - 0.5) * 0.35); c = mix(c, cs.rgb * (0.8 + 0.4 * n2), wk * 0.8); dt = max(dt, wk * 0.9); h *= 1.0 - wk; row *= 1.0 - wk;
	float ce = (1.0 - L.g) * 4.0, r_ = 1.0 - ss(-0.5, 1.1, rd + (n3 - 0.5) * 1.1 + (n2 - 0.5) * 1.3), ru = exp(-pow((ce - 0.82) / 0.34, 2.0)) * (1.0 - L.a), md = (1.0 - ss(0.0, 0.45, ce)) * (1.0 - L.a) * ss(0.40, 0.62, n2);
	vec3 rc = cr.rgb * (0.84 + 0.32 * n2) * (1.0 - 0.26 * ru); rc = mix(rc, gr * 0.9, md * 0.6); if (L.a > 0.01) rc = mix(rc, ck.rgb * 0.92, ss(0.4, 0.8, L.a)); c = mix(c, rc, r_); dt = mix(dt, 1.0 - md * 0.6, r_); h = mix(h, md * 0.10, r_); row *= 1.0 - r_; cob = r_ * ss(0.35, 0.75, L.a); if (r_ > 0.4) tp = 0.0;
	h = mix(h, uGh * 0.9, (1.0 - ss(1.0, 4.0, rd)) * (1.0 - r_) * step(0.4, h)); if (h < uGh * 1.1 && tp != 100.0 && cp.w > 0.4) tp = 0.0;
	if (b.y > 0.5) { float cu = ss(0.10, 0.75, textureLod(uC, vU, 0.0).r * 1.12 + (n2 - 0.5) * 0.55 + (n3 - 0.5) * 0.25); c = mix(c, mix(uSo.rgb * (0.62 + 0.6 * n2), gr * 0.7, ss(0.55, 0.78, n1) * 0.35), cu * 0.94); dt = mix(dt, 1.0, cu); h *= 1.0 - ss(0.12, 0.5, cu); row *= 1.0 - cu; }
	// 岸
	float bw = (1.0 - ss(0.1, 1.9, wa + (n3 - 0.5) * 1.2)) * step(uSn, 0.9); c = mix(c, cb.rgb * (0.8 + 0.4 * n2), bw); h = mix(h, 0.0, bw); float re = (1.0 - ss(3.0, 5.5, wa)) * ss(1.2, 2.4, wa) * (1.0 - uSn) * (1.0 - .65 * ss(.55,.94,uDn)) * (1.0 - r_) * (1.0 - yw); h = mix(h, mix(.18 + .27*n3,1.68,ss(.36,.57,.42*n1+.58*n3)), re); c = mix(c, mix(vec3(.104,.126,.046),cd.rgb,n3*.55),re*.7); if (re > 0.35) tp = h > 0.7 ? 100.0 : 0.0; dt *= 1.0 - bw; row *= 1.0 - bw; if (wa < 0.3) h = 0.0;
	if (B.z > 0.5) { c = mix(vec3(0.46, 0.52, 0.60), vec3(0.70, 0.74, 0.80), ss(0.35, 0.60, n1 * 0.6 + n2 * 0.4)); h = 0.0; dt = 0.0; row = 0.0; tp = 0.0; }
	// 桥面、硬铺路面、冻结水田、沼泽冰面最后清场，岸边芦苇不能盖回去。
	if (L.a > .86 || frozen || (uPd > .5 && bg < -.2)) { h = 0.; tp = 0.; row = 0.; cob = 1.; }
	// 雪
	float sn = 0.0; if (uSn > 0.01) { float k = uSn > 0.9 ? 1.0 : ss(1.02 - uSn, 1.16 - uSn, nb * 0.5 + n1 * 0.5 + (n2 - 0.5) * 0.25); k *= 1.0 - 0.62 * wo; sn = k; vec3 sc = vec3(0.66, 0.69, 0.75) * (0.9 + 0.2 * n1); float bare = ss(0.56, 0.70, n2 * 0.45 + n3 * 0.25 + nb * 0.3) * (uSn > 0.9 ? 0.55 : 0.6); if (uSn > 0.9) bare = max(bare, max((1.0 - ss(0.8, 2.6, f.x + (n3 - 0.5) * 1.6)) * 0.5, bk * 0.55)); c = mix(c, sc, k * (1.0 - bare) * 0.92); }
	imageStore(oC, px, vec4(sqrt(max(c, vec3(0.0))), sn)); imageStore(oM, px, vec4(clamp(h / 1.8, 0.0, 1.0), clamp(dt, 0.0, 1.0), cob, 0.5 + 0.5 * clamp(row, -1.0, 1.0))); imageStore(oT, px, vec4(tp / 255.0));
}
#endif
