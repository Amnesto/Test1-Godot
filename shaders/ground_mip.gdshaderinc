// 上一级 2×2 的平均
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0, rgba8) uniform restrict readonly image2D a;
layout(set = 0, binding = 1, rgba8) uniform restrict writeonly image2D b;
layout(push_constant) uniform P { ivec2 o; ivec2 pad; };
void main() {
	ivec2 p = ivec2(gl_GlobalInvocationID.xy) + o, s = imageSize(b); if (p.x >= s.x || p.y >= s.y) return;
	ivec2 q = p * 2; imageStore(b, p, (imageLoad(a, q) + imageLoad(a, q + ivec2(1, 0)) + imageLoad(a, q + ivec2(0, 1)) + imageLoad(a, q + ivec2(1, 1))) * .25);
}
