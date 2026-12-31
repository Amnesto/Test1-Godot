// 自检用：把画完水以后的深度隔几个像素抄一份出来，好和模拟算的水面高对一对
#ifdef COMPUTE
layout(local_size_x = 8, local_size_y = 8) in;
layout(set = 0, binding = 0) uniform sampler2D z;
layout(set = 0, binding = 1, std430) restrict writeonly buffer O { float o[]; };
layout(push_constant, std430) uniform P { ivec4 n; }; // 横几个、竖几个、隔几个像素
void main() { ivec2 p = ivec2(gl_GlobalInvocationID.xy); if (p.x >= n.x || p.y >= n.y) return; o[p.y * n.x + p.x] = texelFetch(z, p * n.z + n.z / 2, 0).r; }
#endif
