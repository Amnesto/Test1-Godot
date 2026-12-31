// GLSL 450。STAMP：把人踩、车压、炸、烧记进半米一格的图；SOW：镜头里每一格地该长哪一丛草；ROW：成行的庄稼，近处中处两种网格
// 每格一个字：0-7 位踩倒 8-15 位没了 16-23 位烧过，都是连着的几个 1，合并取大用“或”就行；24-31 位是壕沟弹坑比地面高低多少（2 厘米一档）
#define FIELD_R (float(DN) * .25)
#ifdef STAMP
layout(local_size_x = 32) in;
struct S { vec4 a, b; }; // 从哪到哪；半径 踩 没 烧
layout(set = 0, binding = 0, std430) restrict buffer W { uint w[]; }; layout(set = 0, binding = 1, std430) restrict readonly buffer Q { S s[]; }; layout(push_constant) uniform P { uint n, x_, y_, z_; };
float h21(vec2 p) { vec3 q = fract(vec3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
uint th(float v) { return (1u << uint(clamp(v, 0., 1.) * 8. + .5)) - 1u; }
void main() {
	uint i = gl_GlobalInvocationID.x; if (i >= n) return; S q = s[i]; float r = q.b.x; ivec2 a = clamp(ivec2(floor((min(q.a.xy, q.a.zw) - r + FIELD_R) * 2.)), ivec2(0), ivec2(DN - 1)), b = clamp(ivec2(ceil((max(q.a.xy, q.a.zw) + r + FIELD_R) * 2.)), ivec2(0), ivec2(DN - 1)); b = min(b, a + 95); vec2 e = q.a.zw - q.a.xy; float l = max(dot(e, e), 1e-6);
	for (int y = a.y; y <= b.y; y++) for (int x = a.x; x <= b.x; x++) { vec2 p = vec2(x, y) * .5 - FIELD_R, v = p - q.a.xy; float d = length(v - e * clamp(dot(v, e) / l, 0., 1.)) * (.82 + .36 * h21(vec2(x, y))), f = 1. - smoothstep(r * .62, r + .12, d); if (f <= .06) continue; vec3 k = q.b.yzw * f; atomicOr(w[y * DN + x], th(k.x) | th(k.y) << 8 | th(k.z) << 16); }
}
#else
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0, std430) restrict readonly buffer W { uint w[]; }; layout(set = 0, binding = 1) uniform sampler2D uC; layout(set = 0, binding = 2) uniform sampler2D uM; layout(set = 0, binding = 3) uniform sampler2D uT; layout(set = 0, binding = 4) uniform sampler2D uH; layout(set = 0, binding = 5) uniform sampler2D uN;
layout(set = 1, binding = 0, std430) restrict writeonly buffer O { float o[]; }; layout(set = 1, binding = 1, std430) restrict buffer C { uint c[]; };
#ifdef ROW
layout(set = 1, binding = 2, std430) restrict writeonly buffer O2 { float o2[]; }; layout(set = 1, binding = 3, std430) restrict buffer C2 { uint c2[]; };
#endif
layout(push_constant) uniform P { vec4 f[4]; vec4 eye /* w 格子边长 */, R /* 里圈渐入 起止，外圈渐出 起止 */; ivec4 g /* 起点格 最多几丛 标志：1 只要庄稼 2 雪地 4 白垩土 */; vec4 k /* ROW：种类 行距 株距 近处多远；SOW：x 近处成行的庄稼用网格画到多远 */; };
float h21(vec2 p) { vec3 q = fract(vec3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
vec2 h22(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return fract((q.xx + q.yz) * q.zy); }
float ss(float a, float b, float x) { float t = clamp((x - a) / (b - a), 0., 1.); return t * t * (3. - 2. * t); }
vec4 nz(vec2 p) { return textureLod(uN, p, 0.); }
// 高度和坡度：3 米格，沿固定对角线切成两个三角形，和地形网格一样
vec3 hgt(vec2 p) { vec2 u = clamp((p + FIELD_R) / 3., vec2(0.), vec2((FIELD_R * 2. / 3. - .001))), i = floor(u), f = u - i; ivec2 k = ivec2(i); float a = texelFetch(uH, k, 0).r, b = texelFetch(uH, k + ivec2(1, 0), 0).r, c_ = texelFetch(uH, k + ivec2(0, 1), 0).r, d = texelFetch(uH, k + ivec2(1, 1), 0).r; if (f.x + f.y < 1.) return vec3(a + (b - a) * f.x + (c_ - a) * f.y, (b - a) / 3., (c_ - a) / 3.); return vec3(d + (c_ - d) * (1. - f.x) + (b - d) * (1. - f.y), (d - c_) / 3., (d - b) / 3.); }
vec4 un(uint v) { return vec4(bitCount(v & 255u) / 8., bitCount(v >> 8 & 255u) / 8., bitCount(v >> 16 & 255u) / 8., float(int(v) >> 24) * .02); }
vec4 wear(vec2 p) { vec2 u = clamp((p + FIELD_R) * 2., vec2(0.), vec2(DN - 1.001)), i = floor(u), f = u - i; int k = int(i.y) * DN + int(i.x); return mix(mix(un(w[k]), un(w[k + 1]), f.x), mix(un(w[k + DN]), un(w[k + DN + 1]), f.x), f.y); }
bool sees(vec3 p, float r) { for (int i = 0; i < 4; i++) if (dot(f[i].xyz, p) - f[i].w > r) return false; return true; }
vec2 fuv(vec2 p) { return vec2(p.x * .9928 + p.y * .1197 + 9. * sin(p.y / 210.), -p.x * .1197 + p.y * .9928 + 10. * sin(p.x / 260. + 1.)); }
#define PUT(o, i, A, a, B, b, D, d) { uint z = (i) * 12u; o[z] = A.x; o[z + 1u] = A.y; o[z + 2u] = A.z; o[z + 3u] = a; o[z + 4u] = B.x; o[z + 5u] = B.y; o[z + 6u] = B.z; o[z + 7u] = b; o[z + 8u] = D.x; o[z + 9u] = D.y; o[z + 10u] = D.z; o[z + 11u] = d; }
vec3 burn(vec3 mc, float k) { return mix(mc, vec3(.030, .026, .022), k * .92); }

#ifdef SOW
void main() {
	vec2 cell = vec2(g.xy + ivec2(gl_GlobalInvocationID.xy)); float cc = eye.w; vec2 r = h22(cell + 31.7), p = (cell + .5 + (r - .5) * 1.1) * cc; if (max(abs(p.x), abs(p.y)) > (FIELD_R - 2.)) return; vec3 H = hgt(p); float d = length(vec3(p.x, H.x, p.y) - eye.xyz); if (d > R.w || d < R.x || !sees(vec3(p.x, H.x + .4, p.y), .9 + cc)) return;
	vec2 gu = (p + (FIELD_R + 100.)) / (2. * FIELD_R + 200.); vec4 m = textureLod(uM, gu, 0.); int t = int(texelFetch(uT, ivec2(gu * 2048.), 0).r * 255. + .5); float h = m.x * 1.8, dt = m.y; vec4 q = wear(p); if (h < .03 || m.z > .3 || q.y > .5) return; vec2 r2 = h22(cell * 1.7 + 5.3); if (q.y > 0. && r2.x < q.y * 2.) return;
	bool row = t == 6 || t == 10 || t == 11 || t == 14 || t == 16 || t == 17 || t == 100, wh = !row && t != 0 && h > .36; int cls = 0; float L, fo = 1. - ss(R.z, R.w, d), fi = R.y > 0. ? ss(R.x, R.y, d) : 1., n1 = nz(p / 27.).g, n2 = nz(p / 6.7 + .3).r; bool snow = (g.w & 2) != 0;
	if (t == 8) { cls = 3; L = h * 1.5 * (.7 + .6 * r2.x); if (dt > .6 && r2.y > .6) return; }
	else if (t == 14 && d < k.x * .86) { if ((g.w & 1) != 0 || r2.y > .44) return; L = .11 + .16 * r2.x; }
	else if (row) { // 远处才用叶片代替成行的植株，近处交给网格
		fi = min(fi, ss(k.x * .86, k.x, d)); if (fi <= 0.) return; cls = t == 100 ? 8 : t == 10 || t == 11 ? 6 : 7; L = h * (.74 + .46 * r2.x); }
	else if (wh) { if (dt > .6) return; cls = t == 9 ? 2 : t == 13 ? 4 : t == 12 ? 5 : 1; float rw = m.w * 2. - 1.; if (abs(rw) > .1 && cc < .8) { vec2 u = fuv(p); float s = sin((rw > 0. ? u.y : u.x) * 4.6 + nz(p / 14.).r * 1.6); h *= 1. - .22 * smoothstep(-.5, -.95, s) * min(1., abs(rw) * 2.); } L = h * (.76 + .40 * r2.x) * mix(.93, 1.07, n2); }
	else { if (t == 12) cls = 5; else { if ((g.w & 1) != 0 || dt > .6 || r2.y > .82 + h * 1.2 || r2.y * .9 < dt * .8) return; if (snow && r.x > .24) return; }
		L = (.13 + h * .75) * (.55 + .9 * r2.x) * mix(1.65, 1.05, ss(.03, .34, h)) * mix(.55, 1.45, ss(.2, .8, n2)) * mix(.8, 1.2, n1); }
	float fd = min(fo, fi); if (fd <= 0.) return;
	vec4 gc = textureLod(uC, gu, wh || row ? 0. : 3.); vec3 mc = gc.rgb * gc.rgb; if ((g.w & 4) != 0) { float lu = dot(mc, vec3(.3, .6, .1)); mc = mix(mc, lu * vec3(.84, 1.06, .44), .62) * mix(1., .72, ss(.10, .30, lu)); }
	if (wh || row) mc *= mix(.86, 1.12, n1); else { if (snow || gc.a > .18) mc = mix(mc, vec3(.45, .42, .36), .60); mc *= mix(.74, 1.18, n1) * mix(.84, 1.14, n2) * vec3(.95, .98, .88); mc = mix(mc, dot(mc, vec3(.3, .6, .1)) * vec3(1.45, 1.14, .50), ss(.52, .78, n1) * .26); }
	if (gc.a > .1) mc = mix(mc,vec3(.57,.58,.58),.55 * gc.a);
	L *= 1. - .72 * q.z; mc = burn(mc, q.z); if (abs(q.w) > .7) return;
	uint i = atomicAdd(c[1], 1u); if (i >= uint(g.z)) { atomicMin(c[1], uint(g.z)); return; } PUT(o, i, mc, p.x, vec3(L, H.yz), H.x + q.w, vec3(float(cls * 16) + floor(q.x * 15.), fd, r.x * .5 + r2.y * .5), p.y)
}
#endif
#ifdef ROW
// 垄线坐标 → 地面坐标：fuv 的反函数，迭代几次就准到毫米
vec2 inv(vec2 q) { vec2 p = q; for (int i = 0; i < 4; i++) { vec2 s = q - vec2(9. * sin(p.y / 210.), 10. * sin(p.x / 260. + 1.)); p = vec2(s.x * .9928 - s.y * .1197, s.x * .1197 + s.y * .9928); } return p; }
void main() {
	bool A_ = k.x < 0., ln = k.x < 99.; float s_ = A_ ? 91. : 0.; vec2 cell = vec2(g.xy + ivec2(gl_GlobalInvocationID.xy)), r = h22(cell + 17.3 + s_), r2 = h22(cell * 1.3 + 7.7 + s_); // 种类是负的：垄沿另一个方向
	vec2 q0 = ln ? vec2((cell.x + .5 + (r.x - .5) * .5) * k.z, (cell.y + .5) * k.y) : (cell + r) * vec2(k.z, k.y), p = inv(A_ ? q0.yx : q0); if (ln) { q0.y += (1.5708 - nz(p / 14.).r * 1.6) / 4.6 + (r.y - .5) * .10; p = inv(A_ ? q0.yx : q0); }
	if (max(abs(p.x), abs(p.y)) > (FIELD_R - 2.)) return; vec3 H = hgt(p); float d = length(vec3(p.x, H.x, p.y) - eye.xyz); if (d > R.w || !sees(vec3(p.x, H.x + .8, p.y), 1.6)) return; vec2 gu = (p + (FIELD_R + 100.)) / (2. * FIELD_R + 200.); if (int(texelFetch(uT, ivec2(gu * 2048.), 0).r * 255. + .5) != int(abs(k.x))) return;
	vec4 m = textureLod(uM, gu, 0.); if (ln && A_ == (m.w >= .5)) return; vec4 q = wear(p); float h = m.x * 1.8; if (h < .12 || q.y > .3 || r2.y > .94 && k.y < 2. || abs(q.w) > .7) return; if (r2.x > 1.02 - ss(R.z, R.w, d)) return; if (abs(k.x) == 16.) h = max(h * 2.4, .85); // 龙舌兰比地块记的高
	vec4 gc = textureLod(uC, gu, 0.); vec3 mc = burn(gc.rgb * gc.rgb * mix(.86, 1.12, nz(p / 27.).g) * (.84 + .32 * r.y), q.z), A = vec3(h * (abs(k.x) == 14. ? .90 + .18 * r2.x : .80 + .36 * r2.x) * (1. - .6 * q.z), H.yz), D = vec3(floor(q.x * 15.) + (A_ ? 16. : 0.), d, r.x * .5 + r2.y * .5);
	if (d + r.y * 4. < k.w) { uint i = atomicAdd(c[1], 1u); if (i >= uint(g.z)) { atomicMin(c[1], uint(g.z)); return; } PUT(o, i, mc, p.x, A, H.x + q.w, D, p.y) }
	else { uint i = atomicAdd(c2[1], 1u); if (i >= uint(g.w)) { atomicMin(c2[1], uint(g.w)); return; } PUT(o2, i, mc, p.x, A, H.x + q.w, D, p.y) }
}
#endif
#endif
