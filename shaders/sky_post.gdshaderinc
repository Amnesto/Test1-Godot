// 后期：环境遮蔽、泛光、锐化、暗角、调色、AgX。算法和系数照抄网页版 fx.js 的 Post；SkyPost.cs 用宏挑一段编译
#ifdef COMPUTE
layout(local_size_x = 8, local_size_y = 8) in;
#endif
#if defined(AO) || defined(AOMUL)
layout(push_constant) uniform Q { vec4 pj; vec2 nf; vec2 pad; }; // 视角的半宽半高、强度；近远平面
// 深度是反的：近处 1 远处 0
float lz(float d) { return nf.x * nf.y / (nf.x + d * (nf.y - nf.x)); }
#endif

#ifdef AO
layout(set = 0, binding = 0) uniform sampler2D zt;
layout(set = 0, binding = 1, rg16f) uniform restrict writeonly image2D o;
#define Z(u) lz(textureLod(zt, u, 0.).r)
vec3 P(vec2 u) { float d = Z(u); return vec3((u * 2. - 1.) * pj.xy * d, d); }
void main() {
	ivec2 c = ivec2(gl_GlobalInvocationID.xy), S = imageSize(o); if (c.x >= S.x || c.y >= S.y) return; vec2 rs = vec2(S), e = 1. / rs, u0 = (vec2(c) + .5) * e; float d0 = Z(u0), dn = min(d0 / 900., 1.); if (d0 > 520.) { imageStore(o, c, vec4(1., dn, 0., 1.)); return; }
	vec3 p = P(u0), l = p - P(u0 - vec2(e.x, 0.)), r = P(u0 + vec2(e.x, 0.)) - p, b = p - P(u0 - vec2(0., e.y)), u = P(u0 + vec2(0., e.y)) - p, dx = abs(l.z) < abs(r.z) ? l : r, dy = abs(b.z) < abs(u.z) ? b : u, n = normalize(cross(dy, dx)); if (dot(n, p) > 0.) n = -n;
	float R = clamp(d0 * .030, .55, 4.5), pr = min(R / (d0 * pj.y) * rs.y * .5, rs.y * .16); if (pr < 1.2) { imageStore(o, c, vec4(1., dn, 0., 1.)); return; }
	float g = fract(52.9829189 * fract(dot(vec2(c) + .5, vec2(.06711056, .00583715)))), s = 0.;
	for (int i = 0; i < AO; i++) { float f = (float(i) + g) / float(AO), a = float(i) * 2.399963 + g * 6.2832; vec2 q = u0 + vec2(cos(a), sin(a)) * max(pr * mix(.04, 1., f * sqrt(f)), 1.) * e; vec3 v = P(q) - p; float vv = dot(v, v), vn = dot(v, n), w = max(1. - vv / (R * R), 0.); s += w * w * max(vn - (.012 * R + d0 * .0011), 0.) / sqrt(vv + 1e-4); }
	float k = 1. - clamp(s * 2.7 / float(AO), 0., 1.); imageStore(o, c, vec4(mix(k, 1., smoothstep(260., 520., d0)), dn, 0., 1.));
}
#endif

#ifdef AOBLUR
layout(set = 0, binding = 0, rg16f) uniform restrict readonly image2D a;
layout(set = 0, binding = 1, rg16f) uniform restrict writeonly image2D o;
layout(push_constant) uniform Q { ivec2 dir; ivec2 pad; };
void main() {
	ivec2 p = ivec2(gl_GlobalInvocationID.xy), S = imageSize(o); if (p.x >= S.x || p.y >= S.y) return; vec2 c = imageLoad(a, p).rg; float s = c.r, w = 1., k = 60. / max(c.g, .02);
	for (int i = 1; i <= 3; i++) for (int m = -1; m < 2; m += 2) { vec2 q = imageLoad(a, clamp(p + dir * i * m, ivec2(0), S - 1)).rg; float e = exp(-abs(q.g - c.g) * k) * (1. - float(i) * .2); s += q.r * e; w += e; } imageStore(o, p, vec4(s / w, c.g, 0., 1.));
}
#endif

#ifdef AOMUL
// 乘到还没画透明东西的画面上：烟、水不会被后面的遮蔽弄脏。半幅放大到整幅时按深度挑同一个面上的点，轮廓外不留光晕
#ifdef VERT
void main() { gl_Position = vec4(gl_VertexIndex == 1 ? 3. : -1., gl_VertexIndex == 2 ? 3. : -1., .5, 1.); }
#else
layout(set = 0, binding = 0) uniform sampler2D zt;
layout(set = 0, binding = 1) uniform sampler2D ot;
layout(location = 0) out vec4 oC;
void main() {
	vec2 s = vec2(textureSize(ot, 0)); ivec2 px = ivec2(gl_FragCoord.xy); float d = min(lz(texelFetch(zt, px, 0).r) / 900., 1.); if (d > .578) discard; vec2 p = (vec2(px) + .5) / vec2(textureSize(zt, 0)) * s - .5, i = floor(p), f = p - i; float a = 0., w = 0.;
	for (int k = 0; k < 4; k++) { ivec2 q = ivec2(k & 1, k >> 1); vec2 t = texelFetch(ot, clamp(ivec2(i) + q, ivec2(0), ivec2(s) - 1), 0).rg; float b = ((q.x == 1 ? f.x : 1. - f.x) * (q.y == 1 ? f.y : 1. - f.y) + .02) * (exp(-abs(t.g - d) * (45. / max(d, .0015))) + 1e-3); a += t.r * b; w += b; }
	a /= w; if (a > .995) discard; oC = vec4(mix(vec3(1.), mix(vec3(a * 1.04, a, a * .96), vec3(1.), a), pj.z), 1.);
}
#endif
#endif

#ifdef DOWN
layout(set = 0, binding = 0) uniform sampler2D a;
layout(set = 0, binding = 1, rgba16f) uniform restrict writeonly image2D o;
layout(push_constant) uniform Q { vec4 f; };
void main() {
	ivec2 c = ivec2(gl_GlobalInvocationID.xy), S = imageSize(o); if (c.x >= S.x || c.y >= S.y) return; vec2 u = (vec2(c) + .5) / vec2(S), p = 1. / vec2(textureSize(a, 0));
	vec3 q = textureLod(a, u, 0.).rgb * 4. + textureLod(a, u + p, 0.).rgb + textureLod(a, u - p, 0.).rgb + textureLod(a, u + vec2(p.x, -p.y), 0.).rgb + textureLod(a, u + vec2(-p.x, p.y), 0.).rgb; q /= 8.;
	if (f.x > .5) { q = min(q, vec3(24.)); float l = max(q.r, max(q.g, q.b)); q *= max(l - 1.05, 0.) / max(l, .001); if (any(isnan(q))) q = vec3(0.); } imageStore(o, c, vec4(q, 1.));
}
#endif

#ifdef UP
layout(set = 0, binding = 0) uniform sampler2D a;
layout(set = 0, binding = 1, rgba16f) uniform restrict image2D o;
void main() {
	ivec2 c = ivec2(gl_GlobalInvocationID.xy), S = imageSize(o); if (c.x >= S.x || c.y >= S.y) return; vec2 u = (vec2(c) + .5) / vec2(S), p = 1. / vec2(textureSize(a, 0)), x = vec2(p.x, 0.), y = vec2(0., p.y), e = p * .7, h = vec2(e.x, -e.y);
	vec3 q = textureLod(a, u + x, 0.).rgb + textureLod(a, u - x, 0.).rgb + textureLod(a, u + y, 0.).rgb + textureLod(a, u - y, 0.).rgb + textureLod(a, u + e, 0.).rgb + textureLod(a, u - e, 0.).rgb + textureLod(a, u + h, 0.).rgb + textureLod(a, u - h, 0.).rgb;
	imageStore(o, c, vec4(imageLoad(o, c).rgb + q * .1, 1.));
}
#endif

#ifdef FIN
layout(set = 0, binding = 0) uniform sampler2D a;
layout(set = 0, binding = 1) uniform sampler2D b;
layout(set = 0, binding = 2, rgba16f) uniform restrict writeonly image2D o;
layout(push_constant) uniform Q { vec4 f; vec4 nite; }; // 锐化、曝光、颗粒种子（负值为固定抖动）、泛光；夜里几成
vec3 agx(vec3 v) {
	const mat3 m = mat3(.842479062253094, .0423282422610123, .0423756549057051, .0784335999999992, .878468636469772, .0784336, .0792237451477643, .0791661274605434, .879142973793104);
	v = m * v; v = clamp(log2(max(v, 1e-10)), -12.47393, 4.026069); v = (v + 12.47393) / 16.5; vec3 x2 = v * v, x4 = x2 * x2; v = 15.5 * x4 * x2 - 40.14 * x4 * v + 31.96 * x4 - 6.868 * x2 * v + .4298 * x2 + .1191 * v - .00232;
	v = pow(max(v, 0.), vec3(1.36)); v = mix(vec3(dot(v, vec3(.2126, .7152, .0722))), v, 1.16);
	const mat3 n = mat3(1.19687900512017, -.0528968517574562, -.0529716355144438, -.0980208811401368, 1.15190312990417, -.0980434501171241, -.0990297440797205, -.0989611768448433, 1.15107367264116); return clamp(n * v, 0., 1.);
}
void main() {
	ivec2 p = ivec2(gl_GlobalInvocationID.xy), S = textureSize(a, 0); if (p.x >= S.x || p.y >= S.y) return; vec2 u = (vec2(p) + .5) / vec2(S);
	#define A(x, y) texelFetch(a, clamp(p + ivec2(x, y), ivec2(0), S - 1), 0).rgb
	vec3 c = A(0, 0), n = A(1, 0) + A(-1, 0) + A(0, 1) + A(0, -1); c = max(c + (c - n * .25) * f.x * min(1., 1.5 / (1. + max(c.r, c.g))), c * .5);
	c += textureLod(b, u, 0.).rgb * f.w; vec2 q = u - .5; c *= 1. - dot(q, q) * .34; c *= vec3(1.03, 1., .955); if (nite.x > 0.) { float l = dot(c, vec3(.10, .55, .35)); c = mix(c, l * vec3(.80, .96, 1.30), nite.x * .62 * (1. - smoothstep(.04, .40, l))); } /* 夜里眼睛分不出颜色，暗处发灰发蓝，火光不变 */ c = agx(c * f.y);
	// 陆战的远景有大量低对比度地表。只在量化前加一个灰阶以内的固定抖动，静止时不换图样。
	float grain = f.z < 0.
		? (fract(52.9829189 * fract(dot(vec2(p) + .5, vec2(.06711056, .00583715)))) - .5) / 255.
		: (fract(sin(dot(vec2(p) + f.z, vec2(12.9898, 78.233))) * 43758.5453) - .5) * .011;
	c = clamp(c + grain, 0., 1.);
	imageStore(o, p, vec4(mix(c / 12.92, pow((c + .055) / 1.055, vec3(2.4)), step(.04045, c)), 1.)); // 引擎最后还要转一次 sRGB，先转回线性
}
#endif

#ifdef COPY
layout(set = 0, binding = 0, rgba16f) uniform restrict readonly image2D a;
layout(set = 0, binding = 1, rgba16f) uniform restrict writeonly image2D o;
void main() { ivec2 p = ivec2(gl_GlobalInvocationID.xy), S = imageSize(o); if (p.x < S.x && p.y < S.y) imageStore(o, p, imageLoad(a, p)); }
#endif
