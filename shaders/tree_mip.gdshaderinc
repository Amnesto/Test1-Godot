// 计算着色器（GLSL 450，由 Gpu.cs 编译）：把一级贴图缩成下一级
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0, rgba8) uniform readonly image2D a;
layout(set = 0, binding = 1, rgba8) uniform writeonly image2D b;
void main() {
	ivec2 p = ivec2(gl_GlobalInvocationID.xy), s = imageSize(b); if (p.x >= s.x || p.y >= s.y) { return; }
	ivec2 q = p * 2; imageStore(b, p, (imageLoad(a, q) + imageLoad(a, q + ivec2(1, 0)) + imageLoad(a, q + ivec2(0, 1)) + imageLoad(a, q + ivec2(1, 1))) * 0.25);
}
