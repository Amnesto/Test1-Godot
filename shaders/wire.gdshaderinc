// 铁丝网。LINE 线（朝镜头的细条），不带是桩子。一个实例 4 米一截：
//   变换三列 = 长向（整截）、竖直、横向（乘好了宽），原点在起头；COLOR.rgb 起中末三处的横坡，a 剪断没有；INSTANCE_CUSTOM 中、末比起头高多少，随机数
#ifdef LINE
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;
uniform float wire_fade = 1.0;
varying float va;
#else
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
varying vec3 vb;
#endif
#include "res://shaders/shade.gdshaderinc"

float hh(float x, float r) { return fract(sin(x * 78.23 + r * 41.0) * 4375.85); }

// 模板坐标 (沿 0..1, 横向, 高) → 世界。横向的整数部分是另外偏几厘米（蛇腹的圈）
vec3 place(vec3 q, mat4 M, vec4 col, vec4 cus) {
	float o = floor(q.y / 10.0 + 0.5), v = q.y - o * 10.0, r = cus.z; o *= 0.01; v += (hh(v * 7.0 + floor(q.x * 2.0), r) - 0.5) * 0.05;
	float t = q.x, a = 2.0 * (cus.y - 2.0 * cus.x), b = 4.0 * cus.x - cus.y, h = a * t * t + b * t; float s = t < 0.5 ? mix(col.x, col.y, t * 2.0) : mix(col.y, col.z, t * 2.0 - 1.0); h += s * v / 0.84;
	vec3 d = normalize(M[0].xyz), n = normalize(M[2].xyz), p = M[3].xyz + M[0].xyz * t + M[2].xyz * v + n * o; float y = q.z * (0.85 + 0.3 * hh(q.x * 3.0 + v, r));
	if (col.a > 0.5) { float k = hh(q.x * 13.0 + v * 5.0, r); p += n * ((k - 0.5) * 1.6) + d * ((hh(v * 3.0, r) - 0.5) * 1.4); y *= 0.12 + 0.30 * k * k; }
	p.y += h + y; return p;
}

void vertex() {
	#ifdef LINE
	vec3 e = CUSTOM0.xyz; float kind = floor(e.z / 10.0 + 0.001); e.z -= kind * 10.0; vec3 a = place(VERTEX, MODEL_MATRIX, COLOR, INSTANCE_CUSTOM), b = place(e, MODEL_MATRIX, COLOR, INSTANCE_CUSTOM); vec3 C = CAMERA_POSITION_WORLD; float D = distance(C, a);
	vec3 p = mix(a, b, UV.x), t = normalize(b - a), s = normalize(cross(t, p - C)); float px = 2.0 * D / (VIEWPORT_SIZE.y * abs(PROJECTION_MATRIX[1][1])), w = max(0.0052, px * 0.62); p += s * UV.y * w * 0.5;
	va = clamp(0.0052 / w, 0.0, 1.0) * (kind > 1.5 ? 0.85 : 1.0) * (1.0 - smoothstep(380.0 * wire_fade, 520.0 * wire_fade, D)) * mix(1.0, 3.4, smoothstep(22.0, 110.0, D)); if (kind > 1.5) { va *= 1.0 - smoothstep(220.0 * wire_fade, 300.0 * wire_fade, D); } // 远了线太细，按密度补成一条暗带
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(p, 1.0); VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz; NORMAL = vec3(0.0, 1.0, 0.0);
	#else
	vec3 q = place(vec3(UV.x, UV.y, 0.0), MODEL_MATRIX, COLOR, INSTANCE_CUSTOM); float r = hh(UV.x * 9.0 + UV.y * 17.0, INSTANCE_CUSTOM.z), rd = r < 0.55 ? 0.018 : 0.045; bool cut = COLOR.a > 0.5; vec2 tl = (vec2(hh(UV.y * 5.0, INSTANCE_CUSTOM.z), hh(UV.x * 4.0 + UV.y, INSTANCE_CUSTOM.z)) - 0.5) * (cut ? 1.8 : 0.22); float y = VERTEX.y * (0.85 + 0.3 * r); if (cut && r > 0.45) { y *= 0.35; } // 螺旋铁桩和木桩
	vec3 p = q + vec3(VERTEX.x * rd + tl.x * y, y - 0.1, VERTEX.z * rd + tl.y * y); vb = p; mat3 I = transpose(mat3(MODEL_MATRIX)); VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz; NORMAL = normalize(I * NORMAL);
	#endif
}

void fragment() {
	#ifdef LINE
	ALBEDO = vec3(0.060, 0.043, 0.033); ALPHA = clamp(va, 0.0, 1.0); ROUGHNESS = 1.0;
	#else
	ALBEDO = vec3(0.095, 0.070, 0.050) * (0.6 + 0.8 * texture(g_noise, vb.xz * 3.0 + vb.y).g); ROUGHNESS = 0.85;
	#endif
	IRRADIANCE = vec4(g_amb(mat3(INV_VIEW_MATRIX) * NORMAL), 1.);
	SHADE
}
