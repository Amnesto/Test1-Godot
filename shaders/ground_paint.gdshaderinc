// 往地面贴图上画。数据都从缓冲里按编号取，不用顶点格式：
// LINE 路和沟的带子（重叠处取大的） STAMP 踩踏、弹坑、血、焦痕（圆斑，往上加） FLAT 远景图上的河
layout(push_constant) uniform Q { vec4 q; }; // x：米换成 −1..1
#ifdef VERT
layout(set = 0, binding = 0, std430) restrict readonly buffer D { vec4 d[]; };
layout(location = 0) out vec4 vA;
layout(location = 1) out vec2 vU;
void main() {
	vec4 a, b; vec2 p;
#ifdef STAMP
	a = d[gl_InstanceIndex * 2]; b = d[gl_InstanceIndex * 2 + 1]; vec2 c = vec2(gl_VertexIndex & 1, gl_VertexIndex >> 1) * 2. - 1.; float s = sin(a.w), k = cos(a.w); vU = c; p = a.xy + mat2(k, s, -s, k) * c * a.z;
#else
	a = d[gl_VertexIndex * 2]; b = d[gl_VertexIndex * 2 + 1]; vU = vec2(0.); p = a.xy;
#endif
	vA = b; gl_Position = vec4(p * q.x, .5, 1.);
}
#endif
#ifdef FRAG
layout(location = 0) in vec4 vA;
layout(location = 1) in vec2 vU;
layout(location = 0) out vec4 o;
void main() {
#ifdef STAMP
	float r = dot(vU, vU); if (r >= 1.) discard; o = vA * (1. - r) * (1. - r) * 1.6;
#elif defined(LINE)
	float e = abs(vA.x); bool k = vA.w > 0.;
	// 蓝通道前 3/4 留给翻土强度，只有湿渠中心三米使用余下范围。
	float soil = .75 * clamp(1. - e / 8., 0., 1.) * vA.w;
	if (k && vA.z > .5 && e < 1.5) soil = .75 + .25 * (1. - e / 1.5);
	o = vec4(k ? 0. : clamp(1. - (e - vA.y) / 8., 0., 1.), k ? 0. : clamp(1. - e / 4., 0., 1.), soil, !k && vA.z > .5 ? clamp(1. - (e - vA.y) / 3., 0., 1.) : 0.);
#else
	o = vA;
#endif
}
#endif
