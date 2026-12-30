// GLSL 450，由 Gpu.cs 编译。烘替身：一个实例是一个角度，全部角度一次画完。
// 0 号图：颜色开方、覆盖率；1 号图：法线（长短是冠内明暗）、离中心面多远。都乘过覆盖率，好直接缩小
layout(push_constant) uniform PC { vec4 bd; /* 中心高 半宽 半高 一边几格 */ vec4 tint; float leaf, rad, p0, p1; } u;
vec3 octD(vec2 e) { vec2 f = e * 2.0 - 1.0, t = vec2(f.x + f.y, f.x - f.y) * 0.5; return normalize(vec3(t.x, 1.0 - abs(t.x) - abs(t.y), t.y)); }
void ax(vec3 d, out vec3 r, out vec3 v) { r = d.y > 0.9995 ? vec3(1.0, 0.0, 0.0) : normalize(vec3(d.z, 0.0, -d.x)); v = cross(d, r); }
#ifdef VERT
layout(location = 0) in vec3 pos; layout(location = 1) in vec4 nor; layout(location = 2) in vec2 uv; layout(location = 3) in vec4 col;
layout(location = 0) out vec2 vU; layout(location = 1) out vec3 vN; layout(location = 2) out vec4 vC; layout(location = 3) out vec2 vY;
void main() {
	float n = u.bd.w, i = float(gl_InstanceIndex); vec2 f = vec2(mod(i, n), floor(i / n)); vec3 d = octD(f / (n - 1.0)), r, v; ax(d, r, v); vec3 q = pos - vec3(0.0, u.bd.x, 0.0); vec2 p = vec2(dot(q, r) / u.bd.y, dot(q, v) / u.bd.z) * 0.5 + 0.5;
	vU = uv; vN = nor.xyz; vC = col; float h = dot(q, d) / u.rad; vY = vec2(pos.y, clamp(h * 0.5 + 0.5, 0.0, 1.0)); gl_Position = vec4((f + clamp(p, 0.0, 1.0)) / n * 2.0 - 1.0, 0.5 - h * 0.3, 1.0);
}
#else
layout(location = 0) in vec2 vU; layout(location = 1) in vec3 vN; layout(location = 2) in vec4 vC; layout(location = 3) in vec2 vY;
layout(location = 0) out vec4 oC; layout(location = 1) out vec4 oN;
layout(set = 0, binding = 0) uniform sampler2D leafT; layout(set = 0, binding = 1) uniform sampler2D barkT;
void main() {
	if (vY.x < -0.05) { discard; } vec3 al; float a = 1.0;
	if (u.leaf > 0.5) {
		vec4 t = texture(leafT, vU, -0.6); a = clamp((t.a - 0.46) / max(fwidth(t.a), 0.02) + 0.5, 0.0, 1.0); if (a < 0.1) { discard; }
		al = t.rgb * (0.80 + 0.40 * vC.g); if (vC.a < 0.5) { al = mix(al, dot(al, vec3(0.33)) * vec3(2.1, 1.45, 0.80), 0.85); }
	} else { vec3 b = texture(barkT, vU).rgb; float l = dot(b, vec3(0.3, 0.55, 0.15)); al = mix(b * 0.8, u.tint.rgb * (0.42 + 4.0 * l), u.tint.a) * 0.55; }
	oC = vec4(sqrt(al), 1.0) * a; oN = vec4(normalize(vN) * (0.12 + 0.88 * vC.r) * 0.5 + 0.5, vY.y) * a;
}
#endif
