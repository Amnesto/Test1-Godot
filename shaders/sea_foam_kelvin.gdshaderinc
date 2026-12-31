// 船行波的花样（开尔文尾波），开战前显卡算一次（不是 Godot 的着色器语言）：横坐标离船首几个波长，纵坐标偏开中线几个波长，波长 = 2πV²/g。
// 对每个方向的波积分，积分式见 Lamb《流体动力学》256 节；四层是船有多胖（胖的船激不起短波）。存 高、顺航向的坡、横着的坡
#ifdef COMPUTE
layout(local_size_x = 8, local_size_y = 8) in;
layout(push_constant) uniform P { vec4 span; vec4 fat; };   // span 两个方向的范围（几个波长）、第几级；fat 四层的粗细（几成波长）
layout(set = 0, binding = 0, rgba16f) uniform writeonly image2DArray o;
void main() {
	ivec3 p = ivec3(gl_GlobalInvocationID); ivec2 z = imageSize(o).xy; if (p.x >= z.x || p.y >= z.y) return; vec2 q = (vec2(p.xy) + .5) / vec2(z) * span.xy, px = span.xy / vec2(z); float d = fat[p.z], h = 0., hx = 0., hy = 0.; const int M = 900;
	for (int i = 0; i < M; i++) {
		float t = ((float(i) + .5) / float(M) - .5) * 3.05, c = cos(t), s = sin(t), k = 6.2831853 / (c * c), a = exp(-.5 * k * k * d * d - .16 * k * k * (px.x * px.x * c * c + px.y * px.y * s * s)); if (a < 1e-4) continue; a /= c; // 一格装不下的短波收掉
		// 左右两边各来一次；离得太近、角度太斜时相位转得比取样还快的那部分也收掉
		float f = k * (q.x * c + q.y * s), g = abs(k * (q.y * c - q.x * s) + 2. * f * s / c) * 3.05 / float(M); a *= 1. - smoothstep(1.2, 2.6, g); float S = sin(f), C = cos(f); h += a * S; hx += a * C * k * c; hy += a * C * k * s;
	}
	float n = 3.05 / float(M) * smoothstep(0., .22, q.x) * (1. - smoothstep(.80, .99, q.x / span.x)); imageStore(o, p, vec4(h, hx, hy, 0.) * n);
}
#endif
