// 细浪：三层不同大小的方块贴图，每帧用快速傅里叶变换算出真的水波（显卡直接跑，不是 Godot 的着色器语言）。由 src/View/Sea/Water/Fft.cs 编译。
// STEP 0 谱随时间转、横着变换；STEP 1 竖着变换，拼出坡度、位移、白浪；STEP 2 一次缩小五级
#ifdef COMPUTE
#define N 512
layout(push_constant) uniform P { vec4 t; vec4 size; vec4 foam; vec4 rot; };   // t 三层的时刻；size 三层多大（米）；foam x 翻卷门槛、y 增益、z 三层衰减倍数、w 横移；rot 没用

#if STEP < 2
shared vec4 A[N]; shared vec4 B[N];
vec4 cm(vec2 w, vec4 a) { return vec4(a.x * w.x - a.y * w.y, a.x * w.y + a.y * w.x, a.z * w.x - a.w * w.y, a.z * w.y + a.w * w.x); }
uint rev(uint i) { return bitfieldReverse(i) >> 23; }
void fft() {
	uint b = gl_LocalInvocationID.x;
	for (uint s = 0u; s < 9u; s++) {
		barrier(); uint h = 1u << s, j = b & (h - 1u), k = ((b >> s) << (s + 1u)) + j, l = k + h; float a = 3.14159265 * float(j) / float(h); vec2 w = vec2(cos(a), sin(a));
		vec4 u = A[k], v = cm(w, A[l]); A[k] = u + v; A[l] = u - v; u = B[k]; v = cm(w, B[l]); B[k] = u + v; B[l] = u - v;
	}
	barrier();
}
#endif

#if STEP == 0
layout(local_size_x = 256) in;
layout(set = 0, binding = 0, rgba32f) uniform readonly image2DArray h0;   // 每个波数：正向、反向的初相幅
layout(set = 0, binding = 1, rgba32f) uniform writeonly image2DArray oA;
layout(set = 0, binding = 2, rgba32f) uniform writeonly image2DArray oB;
vec2 mul(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }
void put(uint x, ivec2 yz) {
	vec4 q = imageLoad(h0, ivec3(int(x), yz)); ivec2 n = ivec2(int(x), yz.x); n -= ivec2(greaterThanEqual(n, ivec2(N / 2))) * N; vec2 k = vec2(n) * 6.2831853 / size[yz.y]; float K = max(length(k), 1e-5), w = sqrt(9.81 * K + 7.4e-5 * K * K * K), a = w * t[yz.y]; a -= floor(a / 6.2831853) * 6.2831853;
	vec2 e = vec2(cos(a), -sin(a)), h = mul(q.xy, e) + mul(q.zw, vec2(e.x, -e.y)), ih = vec2(-h.y, h.x), d = k / K;
	// 两个实数场拼一个复数：X + iY
	uint r = rev(x); vec2 sx = ih * k.x, sz = ih * k.y, dx = ih * d.x, dz = ih * d.y, xx = -h * k.x * d.x, zz = -h * k.y * d.y, xz = -h * k.x * d.y;
	A[r] = vec4(sx.x - sz.y, sx.y + sz.x, dx.x - dz.y, dx.y + dz.x); B[r] = vec4(h.x - xz.y, h.y + xz.x, xx.x - zz.y, xx.y + zz.x);
}
void main() {
	ivec2 yz = ivec2(gl_WorkGroupID.yz); uint i = gl_LocalInvocationID.x; put(i, yz); put(i + 256u, yz); fft();
	for (uint q = i; q < 512u; q += 256u) { imageStore(oA, ivec3(int(q), yz), A[q]); imageStore(oB, ivec3(int(q), yz), B[q]); }
}
#elif STEP == 1
layout(local_size_x = 256) in;
layout(set = 0, binding = 0, rgba32f) uniform readonly image2DArray iA;
layout(set = 0, binding = 1, rgba32f) uniform readonly image2DArray iB;
layout(set = 0, binding = 2, rgba16f) uniform image2DArray oS;              // 坡度 x z、坡度平方和、白沫
layout(set = 0, binding = 3, rgba16f) uniform writeonly image2DArray oD;    // 位移 x y z
void main() {
	int x = int(gl_WorkGroupID.x), l = int(gl_WorkGroupID.z); uint i = gl_LocalInvocationID.x;
	for (uint q = i; q < 512u; q += 256u) { uint r = rev(q); A[r] = imageLoad(iA, ivec3(x, int(q), l)); B[r] = imageLoad(iB, ivec3(x, int(q), l)); } fft();
	for (uint q = i; q < 512u; q += 256u) {
		ivec3 p = ivec3(x, int(q), l); vec4 a = A[q], b = B[q]; float s = foam.w, J = (1. + s * b.z) * (1. + s * b.w) - s * s * b.y * b.y;
		float old = imageLoad(oS, p).w * (l == 0 ? pow(foam.z, .35) : l == 1 ? foam.z : foam.z * foam.z), f = clamp(max(old, (foam.x - J) * foam.y), 0., 1.);
		imageStore(oS, p, vec4(a.xy, dot(a.xy, a.xy), f)); imageStore(oD, p, vec4(a.z * s, b.x, a.w * s, 0.));
	}
}
#endif
#if STEP == 2
layout(local_size_x = 16, local_size_y = 16) in;
layout(set = 0, binding = 0, rgba16f) uniform readonly image2DArray src;
layout(set = 0, binding = 1, rgba16f) uniform writeonly image2DArray d1;
layout(set = 0, binding = 2, rgba16f) uniform writeonly image2DArray d2;
layout(set = 0, binding = 3, rgba16f) uniform writeonly image2DArray d3;
layout(set = 0, binding = 4, rgba16f) uniform writeonly image2DArray d4;
layout(set = 0, binding = 5, rgba16f) uniform writeonly image2DArray d5;
shared vec4 m[256];
void main() {
	ivec2 g = ivec2(gl_LocalInvocationID.xy), p = ivec2(gl_GlobalInvocationID.xy); int l = int(gl_WorkGroupID.z), w = imageSize(src).x;
	vec4 v = (imageLoad(src, ivec3(p * 2, l)) + imageLoad(src, ivec3(p * 2 + ivec2(1, 0), l)) + imageLoad(src, ivec3(p * 2 + ivec2(0, 1), l)) + imageLoad(src, ivec3(p * 2 + 1, l))) * .25; imageStore(d1, ivec3(p, l), v); m[g.y * 16 + g.x] = v;
	for (int s = 1; s < 5; s++) {
		barrier(); int st = 1 << s, hf = st >> 1; if ((g.x & (st - 1)) != 0 || (g.y & (st - 1)) != 0 || (w >> (s + 1)) < 1) continue;
		int i = g.y * 16 + g.x; v = (m[i] + m[i + hf] + m[i + hf * 16] + m[i + hf * 17]) * .25; m[i] = v; ivec3 o = ivec3(p >> s, l); if (s == 1) imageStore(d2, o, v); else if (s == 2) imageStore(d3, o, v); else if (s == 3) imageStore(d4, o, v); else imageStore(d5, o, v);
	}
}
#endif
#endif
